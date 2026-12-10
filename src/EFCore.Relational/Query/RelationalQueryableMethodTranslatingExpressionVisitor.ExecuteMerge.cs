// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore.Query.Internal;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace Microsoft.EntityFrameworkCore.Query;

public partial class RelationalQueryableMethodTranslatingExpressionVisitor
{
    /// <inheritdoc />
    [Experimental(EFDiagnostics.ExecuteMergeExperimental)]
    protected override Expression TranslateExecuteMerge(
        ShapedQueryExpression source,
        QueryParameterExpression sourceRows,
        IReadOnlyList<ExecuteMergeMatch> matches,
        IReadOnlyList<ExecuteUpdateSetter>? whenMatchedSetters,
        IReadOnlyList<ExecuteUpdateSetter>? whenNotMatchedSetters,
        LambdaExpression? returningSelector)
    {
        if (source.QueryExpression is not SelectExpression
            {
                Tables: [TableExpression targetTable],
                Predicate: null,
                Offset: null,
                Limit: null,
                IsDistinct: false,
                GroupBy: [],
                Having: null,
                Orderings: []
            })
        {
            throw new InvalidOperationException(RelationalStrings.ExecuteMergeOnComplexQuery);
        }

        if (source.ShaperExpression is not StructuralTypeShaperExpression { StructuralType: IEntityType entityType })
        {
            throw new InvalidOperationException(RelationalStrings.ExecuteMergeOnNonEntityType);
        }

        switch (entityType.GetMappingStrategy())
        {
            case RelationalAnnotationNames.TptMappingStrategy:
                throw new InvalidOperationException(
                    RelationalStrings.ExecuteOperationOnTPT(
                        nameof(EntityFrameworkQueryableExtensions.ExecuteMerge), entityType.DisplayName()));

            // Note that we do allow TPC if the target is a leaf type
            case RelationalAnnotationNames.TpcMappingStrategy when entityType.GetDirectlyDerivedTypes().Any():
                throw new InvalidOperationException(
                    RelationalStrings.ExecuteOperationOnTPC(
                        nameof(EntityFrameworkQueryableExtensions.ExecuteMerge), entityType.DisplayName()));
        }

        // TPH with more than one type in the hierarchy isn't supported: entityType.GetProperties() below only returns this type's own
        // (inherited) properties, so a default insert can't populate the discriminator or sibling types' columns correctly.
        if (entityType.FindDiscriminatorProperty() != null)
        {
            throw new InvalidOperationException(RelationalStrings.ExecuteMergeOnTph(entityType.DisplayName()));
        }

        // Find the table model that maps to the entity type; there must be exactly one (e.g. no entity splitting).
        var table = entityType.GetTableMappings().ToList() switch
        {
            [] => throw new InvalidOperationException(
                RelationalStrings.ExecuteUpdateDeleteOnEntityNotMappedToTable(entityType.DisplayName())),
            [var singleTableMapping] => singleTableMapping.Table,
            _ => throw new InvalidOperationException(
                RelationalStrings.ExecuteOperationOnEntitySplitting(
                    nameof(EntityFrameworkQueryableExtensions.ExecuteMerge), entityType.DisplayName()))
        };

        // If the entity is also mapped to a view, the query refers to the view (translation assumes we're querying); target the
        // mutable table instead, as ExecuteDelete does.
        if (targetTable.Table != table)
        {
            targetTable = new TableExpression(targetTable.Alias, table);
        }

        // Table splitting: other, unrelated entity types mapped to the same table would have required columns this merge doesn't know
        // to populate.
        if (AreOtherNonOwnedEntityTypesInTheTable(entityType.GetRootType(), table))
        {
            throw new InvalidOperationException(RelationalStrings.ExecuteMergeOnTableSplitting(table.SchemaQualifiedName));
        }

        // Complex property columns can't be populated by the insert, which only sees the entity type's own properties. (Owned types
        // don't get here: their auto-included navigations fail the single entity type check above.)
        if (entityType.GetComplexProperties().Any())
        {
            throw new InvalidOperationException(RelationalStrings.ExecuteMergeOnComplexProperties(entityType.DisplayName()));
        }

        var sourceType = sourceRows.Type.TryGetSequenceType() ?? typeof(object);
        var storeObject = StoreObjectIdentifier.Table(table.Name, table.Schema);

        // Determine the conflict (match) columns and, for each, the value it's matched on. No Match() call => default to the primary key,
        // matched by the same-named source member. Otherwise the value comes from the source-side selector of the match, so that
        // Match(t => t.Id, s => s.ExternalId) actually matches on ExternalId; it can be any expression over the source row.
        var conflictColumns = new List<string>();
        var conflicts = new List<MergeConflict>();
        if (matches.Count == 0)
        {
            var (pkColumns, pkProperties) = ResolvePrimaryKeyColumnsAndProperties(entityType, table);
            conflictColumns.AddRange(pkColumns);
            conflicts.AddRange(pkProperties.Select(p => new MergeConflict(p, Value: null, p.Name)));
        }
        else
        {
            foreach (var match in matches)
            {
                var (targetColumns, targetProperties) = ResolveColumnNamesAndProperties(match.TargetKeySelector, entityType, table);
                var sourceParam = match.SourceKeySelector.Parameters[0];
                IReadOnlyList<Expression> sourceKeys = match.SourceKeySelector.Body is NewExpression @new
                    ? @new.Arguments
                    : [match.SourceKeySelector.Body];
                Check.DebugAssert(
                    targetColumns.Length == sourceKeys.Count, "Match target and source key selectors have different arities.");

                for (var i = 0; i < targetColumns.Length; i++)
                {
                    if (conflictColumns.Contains(targetColumns[i]))
                    {
                        throw new InvalidOperationException(RelationalStrings.ExecuteMergeDuplicateMatchColumn(targetColumns[i]));
                    }

                    var property = targetProperties[i];
                    var value = TranslateMergeValue(
                        source, sourceKeys[i], targetParam: null, sourceParam, property, table.FindColumn(property)!, entityType,
                        targetTable.Alias, isInsert: true);

                    conflictColumns.Add(targetColumns[i]);
                    conflicts.Add(
                        new MergeConflict(
                            property, value, GetDirectSourceMemberName(sourceKeys[i], sourceParam) ?? sourceKeys[i].Print()));
                }
            }
        }

        // The conflict check compares the value the database computes for the inserted row, not the source's match value, so a computed
        // match column would silently match on a different value.
        foreach (var conflict in conflicts)
        {
            if (conflict.Property.GetComputedColumnSql(storeObject) is not null)
            {
                throw new InvalidOperationException(RelationalStrings.ExecuteMergeComputedMatchColumn(conflict.Property.Name));
            }
        }

        // The source rows are a query parameter, so this builds a template row that's expanded into the actual rows when executed.
        var conflictProperties = conflicts.Select(c => c.Property).ToHashSet();
        var insertProperties = ResolveInsertProperties(entityType, table, storeObject, whenNotMatchedSetters, conflictProperties);
        var insertColumns = new string[insertProperties.Count];
        var insertedColumns = new List<MergeInsertedColumn>(insertProperties.Count);
        for (var i = 0; i < insertProperties.Count; i++)
        {
            var (property, valueExpression) = insertProperties[i];
            var column = table.FindColumn(property)
                ?? throw new InvalidOperationException(RelationalStrings.ExecuteMergePropertyNotMapped(property.Name, table.Name));
            insertColumns[i] = column.Name;

            var (value, sourcePath) = valueExpression switch
            {
                LambdaExpression valueSelector => WithSourcePath(
                    TranslateMergeValue(
                        source, valueSelector.Body, targetParam: null, valueSelector.Parameters[0], property, column, entityType,
                        targetTable.Alias, isInsert: true),
                    entityType),

                // A constant from the SetProperty(property, value) overload, usually funcletized to a query parameter.
                not null => WithSourcePath(
                    TranslateMergeValue(
                        source, valueExpression, targetParam: null, sourceParam: null, property, column, entityType, targetTable.Alias,
                        isInsert: true),
                    entityType),

                null when conflicts.Find(c => c.Property == property) is { Value: { } conflictValue }
                    => WithSourcePath(conflictValue, entityType),

                // Read the same-named member off the source row. The source type may differ from the target entity (e.g. a DTO), so we
                // can't use the target property's getter here — look the member up on the actual source type instead. It may be read
                // through a backing field, so it's identified by the property name.
                null => (CreateDefaultInsertValue(sourceType, property, column, entityType), property.Name)
            };

            insertedColumns.Add(new MergeInsertedColumn(column, property, value, sourcePath));
        }

        // Without its conflict-column values, an inserted row could never be matched by a subsequent merge. The value must also be the
        // match's source value: ON CONFLICT compares the inserted value, so anything else would silently match on a different value.
        if (whenNotMatchedSetters is not null)
        {
            foreach (var conflict in conflicts)
            {
                var inserted = insertedColumns.Find(c => c.Property == conflict.Property);
                if (inserted.Column is null)
                {
                    throw new InvalidOperationException(RelationalStrings.ExecuteMergeMatchColumnNotInserted(conflict.Property.Name));
                }

                if (conflict.Value is null
                        ? inserted.SourcePath != conflict.Property.Name
                        : !inserted.Value.Equals(conflict.Value))
                {
                    throw new InvalidOperationException(
                        RelationalStrings.ExecuteMergeMatchColumnInsertMismatch(conflict.Property.Name, conflict.SourceDescription));
                }
            }
        }

        // WhenMatched value selectors reference the existing target row (and the incoming source row), so they're translated like any
        // other query expression: target references become target columns, and source values are read through the "excluded"
        // pseudo-row. A WhenMatched without setters leaves matched rows unchanged, as when it's omitted.
        IReadOnlyList<MergeColumnSetter>? updateSetters = null;
        if (whenMatchedSetters is { Count: > 0 })
        {
            var setters = new List<MergeColumnSetter>(whenMatchedSetters.Count);
            var setProperties = new HashSet<IProperty>();
            foreach (var setter in whenMatchedSetters)
            {
                var property = ResolveProperty(setter.PropertySelector, entityType);
                if (!setProperties.Add(property))
                {
                    throw new InvalidOperationException(RelationalStrings.ExecuteMergeDuplicateUpdateProperty(property.Name));
                }

                var column = table.FindColumn(property)
                    ?? throw new InvalidOperationException(RelationalStrings.ExecuteMergePropertyNotMapped(property.Name, table.Name));

                SqlExpression value;
                if (setter.ValueExpression is LambdaExpression valueLambda)
                {
                    var sourceParam = valueLambda.Parameters.Count > 1 ? valueLambda.Parameters[1] : null;
                    value = TranslateMergeValue(
                        source, valueLambda.Body, valueLambda.Parameters[0], sourceParam, property, column, entityType, targetTable.Alias,
                        isInsert: false);

                    if (sourceParam is not null)
                    {
                        value = (SqlExpression)new MergeExcludedColumnBinder(
                                sourceParam.Print(), column, property, entityType, insertedColumns)
                            .Visit(value);
                    }
                }
                else
                {
                    value = TranslateMergeValue(
                        source, setter.ValueExpression, targetParam: null, sourceParam: null, property, column, entityType,
                        targetTable.Alias, isInsert: false);
                }

                setters.Add(new MergeColumnSetter(column.Name, value));
            }

            updateSetters = setters;
        }

        IReadOnlyList<ProjectionExpression>? returning = null;
        LambdaExpression? returningShaper = null;
        if (returningSelector is not null)
        {
            (returning, returningShaper) = BuildReturning(source, returningSelector, targetTable.Alias, table);
        }

        return new MergeExpression(
            targetTable, insertColumns, [new RowValueExpression(insertedColumns.Select(c => c.Value).ToArray())], conflictColumns,
            updateSetters, returning, returningShaper, sourceRows.Name);
    }

    // Value is null when matching on the primary key by default, where the value is the same-named source member.
    private sealed record MergeConflict(IProperty Property, SqlExpression? Value, string SourceDescription);

    // SourcePath is set when the column is inserted with a source value unchanged, e.g. "Address.City" for s.Address.City.
    private readonly record struct MergeInsertedColumn(IColumnBase Column, IProperty Property, SqlExpression Value, string? SourcePath);

    // An entity source's member may be read through a backing field, so it's identified by its property name.
    private static string GetSourcePath(MergeSourceMemberExpression sourceMember, IEntityType entityType)
    {
        var first = sourceMember.Members[0];
        var firstName = entityType.GetProperties().FirstOrDefault(p => p.FieldInfo == first)?.Name ?? first.Name;

        return string.Join(".", sourceMember.Members.Skip(1).Select(m => m.Name).Prepend(firstName));
    }

    private static (SqlExpression Value, string? SourcePath) WithSourcePath(SqlExpression value, IEntityType entityType)
        => (value, value is MergeSourceMemberExpression sourceMember ? GetSourcePath(sourceMember, entityType) : null);

    private SqlExpression CreateDefaultInsertValue(Type sourceType, IProperty property, IColumnBase column, IEntityType entityType)
    {
        var member = FindSourceMember(sourceType, property.Name, entityType);

        // The column's type mapping would otherwise coerce a value of another type, or fail only when executed.
        var memberType = member.GetMemberType();
        if (!property.ClrType.IsAssignableFrom(memberType))
        {
            throw new InvalidOperationException(
                RelationalStrings.ExecuteMergeSourceMemberTypeMismatch(
                    property.Name, memberType.ShortDisplayName(), property.Name, property.ClrType.ShortDisplayName()));
        }

        return new MergeSourceMemberExpression(member, property.ClrType, column.StoreTypeMapping);
    }

    // Translates a setter value or match source key through the regular SQL translation pipeline, binding the target row parameter to
    // the target table and the source row parameter to values read from each source row. The result has the column's type mapping.
    private SqlExpression TranslateMergeValue(
        ShapedQueryExpression target,
        Expression valueExpression,
        ParameterExpression? targetParam,
        ParameterExpression? sourceParam,
        IProperty property,
        IColumnBase column,
        IEntityType entityType,
        string targetAlias,
        bool isInsert)
    {
        var value = UnwrapValuePreservingConversions(valueExpression);
        switch (value)
        {
            // Validated against the column when the query is executed, once the parameter value is known.
            case QueryParameterExpression:
                break;

            case ConstantExpression constant:
                if (constant.Value is not null
                    && !property.ClrType.UnwrapNullableType().IsInstanceOfType(constant.Value))
                {
                    throw new InvalidOperationException(RelationalStrings.ExecuteMergeUnsupportedExpression(constant.Print()));
                }

                break;

            // A boxed value (e.g. from SetProperty<object>) would otherwise let a value of one type be written into another column.
            case var _ when !property.ClrType.IsAssignableFrom(value.Type):
                throw new InvalidOperationException(
                    isInsert && sourceParam is not null && GetDirectSourceMemberName(value, sourceParam) is { } sourceMember
                        ? RelationalStrings.ExecuteMergeSourceMemberTypeMismatch(
                            sourceMember, value.Type.ShortDisplayName(), property.Name, property.ClrType.ShortDisplayName())
                        : RelationalStrings.ExecuteMergeUpdateValueTypeMismatch(
                            value.Print(), value.Type.ShortDisplayName(), property.Name, property.ClrType.ShortDisplayName()));
        }

        if (sourceParam is not null)
        {
            value = new MergeSourceMemberBinder(this, sourceParam, entityType, valueExpression).Visit(value);
        }

        var translation = TranslateMergeExpression(target, value, targetParam, targetAlias, column.Table, applyDefaultTypeMapping: false)
            ?? throw new InvalidOperationException(RelationalStrings.ExecuteMergeUnsupportedExpression(valueExpression.Print()));

        // The column's mapping (and converter) is only pushed down to values passed through as-is, not into computed operands.
        translation = (SqlExpression)new MergeComputedValueTypeMappingApplier(_sqlExpressionFactory).Visit(translation);
        translation = ApplyDefaultTypeMappingsToLeaves(_sqlExpressionFactory.ApplyTypeMapping(translation, column.StoreTypeMapping));

        // A value read through another value converter holds that converter's provider value, which would be written to the column as-is.
        // A CASE or COALESCE only carries one branch's mapping, so each branch is checked.
        foreach (var branch in GetResultBranches(translation))
        {
            // A cast is computed in SQL, so a converter inherited from another branch would never be applied to its result.
            if (branch.TypeMapping?.Converter != column.StoreTypeMapping.Converter
                || branch is SqlUnaryExpression { OperatorType: ExpressionType.Convert, TypeMapping.Converter: not null })
            {
                throw new InvalidOperationException(
                    branch is ColumnExpression targetColumn
                    && column.Table.FindColumn(targetColumn.Name)?.PropertyMappings.FirstOrDefault()?.Property is { } targetProperty
                        ? RelationalStrings.ExecuteMergeTargetPropertyConverterMismatch(targetProperty.Name, property.Name)
                        : RelationalStrings.ExecuteMergeValueConverterMismatch(valueExpression.Print(), property.Name));
            }
        }

        return translation;
    }

    private static IEnumerable<SqlExpression> GetResultBranches(SqlExpression expression)
        => expression switch
        {
            CaseExpression caseExpression => caseExpression.WhenClauses.Select(c => c.Result)
                .Concat(caseExpression.ElseResult is { } elseResult ? [elseResult] : [])
                .SelectMany(GetResultBranches),
            SqlFunctionExpression { IsBuiltIn: true, Name: "COALESCE", Arguments: { } arguments } => arguments.SelectMany(GetResultBranches),
            CollateExpression collateExpression => GetResultBranches(collateExpression.Operand),
            _ => [expression]
        };

    // Translates an expression over the target and/or source rows. Returns null when it can't be translated, or when it references
    // anything other than the target row and source values (e.g. a navigation's table), which a merge can't read.
    private SqlExpression? TranslateMergeExpression(
        ShapedQueryExpression target,
        Expression expression,
        ParameterExpression? targetParam,
        string targetAlias,
        ITableBase targetTable,
        bool applyDefaultTypeMapping)
    {
        if (targetParam is not null)
        {
            expression = ReplacingExpressionVisitor.Replace(targetParam, target.ShaperExpression, expression);
        }

        var translation = TranslateExpression(expression, applyDefaultTypeMapping);

        return translation is not null && MergeTargetRowChecker.ReferencesOnlyTargetRow(translation, targetAlias)
            ? (SqlExpression)new MergeTargetColumnRebinder(targetTable).Visit(translation)
            : null;
    }

    // The target shaper may read from a view the entity is also mapped to, whose column names can differ from the table's.
    private sealed class MergeTargetColumnRebinder(ITableBase table) : ExpressionVisitor
    {
        protected override Expression VisitExtension(Expression node)
        {
            if (node is not ColumnExpression { Column: { } column } columnExpression || column.Table == table)
            {
                return base.VisitExtension(node);
            }

            // A view column can be shared by properties of entity types mapped to other tables.
            var tableColumn = column.PropertyMappings.Select(m => table.FindColumn(m.Property)).FirstOrDefault(c => c is not null)
                ?? throw new InvalidOperationException(
                    RelationalStrings.ExecuteMergePropertyNotMapped(column.PropertyMappings[0].Property.Name, table.Name));

            return new ColumnExpression(
                tableColumn.Name, columnExpression.TableAlias, tableColumn, columnExpression.Type, columnExpression.TypeMapping,
                columnExpression.IsNullable);
        }
    }

    // Values that are only used as function arguments (e.g. s.Name in upper(s.Name)) may not get a type mapping inferred from anything,
    // as a query's columns and parameters usually would.
    private SqlExpression ApplyDefaultTypeMappingsToLeaves(SqlExpression expression)
        => (SqlExpression)new MergeDefaultTypeMappingApplier(_sqlExpressionFactory).Visit(expression);

    private sealed class MergeDefaultTypeMappingApplier(ISqlExpressionFactory sqlExpressionFactory) : ExpressionVisitor
    {
        protected override Expression VisitExtension(Expression node)
            => node switch
            {
                MergeSourceMemberExpression { TypeMapping: null } sourceMember
                    => sqlExpressionFactory.ApplyDefaultTypeMapping(sourceMember) is { TypeMapping: not null } mapped
                        ? mapped
                        : throw new InvalidOperationException(RelationalStrings.ExecuteMergeUnsupportedExpression(sourceMember.Print())),
                SqlParameterExpression { TypeMapping: null } or SqlConstantExpression { TypeMapping: null }
                    => sqlExpressionFactory.ApplyDefaultTypeMapping((SqlExpression)node),
                _ => base.VisitExtension(node)
            };
    }

    private sealed class MergeComputedValueTypeMappingApplier(ISqlExpressionFactory sqlExpressionFactory) : ExpressionVisitor
    {
        [return: NotNullIfNotNull(nameof(node))]
        public override Expression? Visit(Expression? node)
            => node switch
            {
                SqlBinaryExpression { TypeMapping: null }
                    or SqlUnaryExpression { TypeMapping: null }
                    or SqlFunctionExpression { TypeMapping: null } and not SqlFunctionExpression { IsBuiltIn: true, Name: "COALESCE" }
                    => sqlExpressionFactory.ApplyDefaultTypeMapping((SqlExpression)node),
                _ => base.Visit(node)
            };
    }

    // Replaces source member chains (s.Name, s.Address.City) with per-row values, leaving members of mapped values (s.Name.Length) to SQL.
    // A value passed through as-is (possibly via a conditional or coalesce) or compared is left unmapped, to take its mapping (and
    // converter) from the column or the other operand; one used in a computation gets its own default mapping, since translators may
    // require one and a CASE could otherwise apply another branch's converter to it.
    private sealed class MergeSourceMemberBinder(
        RelationalQueryableMethodTranslatingExpressionVisitor visitor,
        ParameterExpression sourceParam,
        IEntityType entityType,
        Expression originalExpression) : ExpressionVisitor
    {
        private bool _inferMapping = true;

        [return: NotNullIfNotNull(nameof(node))]
        public override Expression? Visit(Expression? node)
        {
            var inferMapping = _inferMapping;
            try
            {
                switch (node)
                {
                    case MemberExpression member when BindSourceMember(member, inferMapping) is { } bound:
                        return bound;

                    case ConditionalExpression conditional:
                        _inferMapping = false;
                        var test = Visit(conditional.Test);
                        _inferMapping = inferMapping;
                        return conditional.Update(test, Visit(conditional.IfTrue), Visit(conditional.IfFalse));

                    case BinaryExpression { NodeType: ExpressionType.Coalesce }
                        or UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked }:
                        return base.Visit(node);

                    case BinaryExpression
                    {
                        NodeType: ExpressionType.Equal or ExpressionType.NotEqual or ExpressionType.LessThan
                        or ExpressionType.LessThanOrEqual or ExpressionType.GreaterThan or ExpressionType.GreaterThanOrEqual
                    }:
                    case MethodCallExpression
                    {
                        Method.Name: nameof(Equals) or nameof(IComparable.CompareTo), Object: not null, Arguments.Count: 1
                    }:
                    case MethodCallExpression { Method.Name: nameof(Equals) or nameof(string.Compare), Object: null, Arguments.Count: 2 }:
                        _inferMapping = true;
                        return base.Visit(node);

                    default:
                        _inferMapping = false;
                        return base.Visit(node);
                }
            }
            finally
            {
                _inferMapping = inferMapping;
            }
        }

        private Expression? BindSourceMember(MemberExpression node, bool inferMapping)
        {
            var chain = new List<MemberExpression>();
            Expression? current = node;
            while (current is MemberExpression member)
            {
                chain.Add(member);
                current = member.Expression;
            }

            if (current != sourceParam)
            {
                return null;
            }

            chain.Reverse();

            // A type mapped only through a property's value converter has no mapping of its own; the column's is applied later.
            var model = visitor.RelationalDependencies.Model;
            var cut = chain.FindIndex(m => visitor._typeMappingSource.FindMapping(m.Type, model) is not null);
            if (cut < 0)
            {
                cut = chain.Count - 1;
            }

            // Nullable<T>.Value passes the value through, while e.g. string.Length computes over it.
            if (chain.Skip(cut + 1).Any(m => !m.Expression!.Type.IsNullableValueType()))
            {
                inferMapping = false;
            }

            var members = chain.Take(cut + 1).Select(m => m.Member).ToArray();

            // As in the default insert, entity source rows are read through the model (e.g. through a backing field).
            if (entityType.ClrType.IsAssignableFrom(sourceParam.Type)
                && entityType.FindProperty(members[0].Name) is { } property
                && !property.IsShadowProperty()
                && !property.IsIndexerProperty())
            {
                members[0] = property.GetMemberInfo(forMaterialization: false, forSet: false);
            }

            Expression bound = new MergeSourceMemberExpression(
                members, chain[cut].Type, inferMapping ? null : visitor._typeMappingSource.FindMapping(chain[cut].Type, model));

            // The SQL expression's type is never nullable; restore it so that e.g. .Value can be applied.
            if (bound.Type != chain[cut].Type)
            {
                bound = Expression.Convert(bound, chain[cut].Type);
            }

            for (var i = cut + 1; i < chain.Count; i++)
            {
                bound = Expression.MakeMemberAccess(bound, chain[i].Member);
            }

            return bound;
        }

        protected override Expression VisitParameter(ParameterExpression node)
            => node == sourceParam
                ? throw new InvalidOperationException(RelationalStrings.ExecuteMergeUnsupportedExpression(originalExpression.Print()))
                : node;
    }

    private sealed class MergeTargetRowChecker(string targetAlias) : ExpressionVisitor
    {
        private bool _referencesOtherTables;

        public static bool ReferencesOnlyTargetRow(SqlExpression expression, string targetAlias)
        {
            var checker = new MergeTargetRowChecker(targetAlias);
            checker.Visit(expression);
            return !checker._referencesOtherTables;
        }

        [return: NotNullIfNotNull(nameof(node))]
        public override Expression? Visit(Expression? node)
        {
            switch (node)
            {
                case ColumnExpression column when column.TableAlias != targetAlias:
                case SelectExpression:
                    _referencesOtherTables = true;
                    return node;

                default:
                    return _referencesOtherTables ? node : base.Visit(node);
            }
        }
    }

    // In ON CONFLICT DO UPDATE, source values can only be read through the inserted ("excluded") row, so each source value in a
    // WhenMatched setter must be inserted unchanged into some column.
    private sealed class MergeExcludedColumnBinder(
        string sourceParamName,
        IColumnBase column,
        IProperty property,
        IEntityType entityType,
        IReadOnlyList<MergeInsertedColumn> insertedColumns) : ExpressionVisitor
    {
        protected override Expression VisitExtension(Expression node)
        {
            if (node is not MergeSourceMemberExpression sourceMember)
            {
                return base.VisitExtension(node);
            }

            var path = GetSourcePath(sourceMember, entityType);
            var printedMember = $"{sourceParamName}.{path}";
            var candidates = insertedColumns.Where(c => c.SourcePath == path).ToList();
            if (candidates.Count == 0)
            {
                throw new InvalidOperationException(RelationalStrings.ExecuteMergeSourceMemberNotInserted(printedMember));
            }

            // The excluded value has been converted by its own column's value converter, so it can only be used where a value with
            // the same converter is expected; prefer the column being set.
            var (excludedColumn, excludedProperty, _, _) = candidates
                .Where(c => c.Column.StoreTypeMapping.Converter == sourceMember.TypeMapping?.Converter)
                .OrderBy(c => c.Column != column)
                .FirstOrDefault();
            if (excludedColumn is null)
            {
                throw new InvalidOperationException(
                    RelationalStrings.ExecuteMergeSourceMemberConverterMismatch(printedMember, property.Name));
            }

            return new MergeColumnReferenceExpression(
                excludedColumn.Name, fromExcluded: true, excludedProperty.ClrType, excludedColumn.StoreTypeMapping);
        }
    }

    private static readonly MethodInfo IsDbNullMethod =
        typeof(DbDataReader).GetRuntimeMethod(nameof(DbDataReader.IsDBNull), [typeof(int)])!;

    private static readonly PropertyInfo QueryContextParametersProperty =
        typeof(QueryContext).GetProperty(nameof(QueryContext.Parameters))!;

    // As in a regular projection, translatable parts that read the target row are returned by the database; the rest is client-evaluated.
    private (IReadOnlyList<ProjectionExpression> Projections, LambdaExpression Shaper) BuildReturning(
        ShapedQueryExpression target,
        LambdaExpression returningSelector,
        string targetAlias,
        ITableBase targetTable)
    {
        var queryContextParam = Expression.Parameter(typeof(QueryContext), "queryContext");
        var readerParam = Expression.Parameter(typeof(DbDataReader), "dataReader");
        var projections = new List<ProjectionExpression>();

        var rewriter = new MergeReturningShaperRewriter(
            this, target, returningSelector.Parameters[0], queryContextParam, readerParam, targetAlias, targetTable, projections);
        var body = rewriter.Visit(returningSelector.Body);

        // A selector that reads nothing from the target row (e.g. t => 1) would produce an empty RETURNING clause.
        if (projections.Count == 0)
        {
            throw new InvalidOperationException(RelationalStrings.ExecuteMergeReturningUnsupportedSelector(returningSelector.Print()));
        }

        var delegateType = typeof(Func<,,,,>).MakeGenericType(
            typeof(QueryContext), typeof(DbDataReader), typeof(ResultContext), typeof(SingleQueryResultCoordinator),
            returningSelector.ReturnType);

        var shaper = Expression.Lambda(
            delegateType,
            body,
            queryContextParam,
            readerParam,
            Expression.Parameter(typeof(ResultContext), "resultContext"),
            Expression.Parameter(typeof(SingleQueryResultCoordinator), "resultCoordinator"));

        return (projections, shaper);
    }

    private Expression CreateReturningColumnRead(
        ParameterExpression reader,
        int ordinal,
        RelationalTypeMapping typeMapping,
        Type resultType)
    {
        var getMethod = typeMapping.GetDataReaderMethod();

        // When buffering, the reader is a buffered one rather than the provider's, but it returns any column through the DbDataReader
        // methods (see RelationalShapedQueryCompilingExpressionVisitor.CreateMergeReturningReaderColumns).
        Expression value = QueryCompilationContext.IsBuffering
            ? Expression.Call(reader, RelationalTypeMapping.GetDataReaderMethod(getMethod.ReturnType), Expression.Constant(ordinal))
            : Expression.Call(
                getMethod.DeclaringType != typeof(DbDataReader) ? Expression.Convert(reader, getMethod.DeclaringType!) : reader,
                getMethod,
                Expression.Constant(ordinal));

        value = typeMapping.CustomizeDataReaderExpression(value);

        Expression nullValue = Expression.Default(resultType);
        if (typeMapping.Converter is ValueConverter converter)
        {
            if (value.Type != converter.ProviderClrType)
            {
                value = Expression.Convert(value, converter.ProviderClrType);
            }

            var convert = converter.ConvertFromProviderExpression;
            value = ReplacingExpressionVisitor.Replace(convert.Parameters[0], value, convert.Body);

            if (converter.ConvertsNulls)
            {
                nullValue = ReplacingExpressionVisitor.Replace(
                    convert.Parameters[0], Expression.Default(converter.ProviderClrType), convert.Body);
                if (nullValue.Type != resultType)
                {
                    nullValue = Expression.Convert(nullValue, resultType);
                }
            }
        }

        if (value.Type != resultType)
        {
            value = Expression.Convert(value, resultType);
        }

        return Expression.Condition(
            Expression.Call(reader, IsDbNullMethod, Expression.Constant(ordinal)),
            nullValue,
            value);
    }

    private sealed class MergeReturningShaperRewriter(
        RelationalQueryableMethodTranslatingExpressionVisitor visitor,
        ShapedQueryExpression target,
        ParameterExpression targetParam,
        ParameterExpression queryContextParam,
        ParameterExpression readerParam,
        string targetAlias,
        ITableBase targetTable,
        List<ProjectionExpression> projections) : ExpressionVisitor
    {
        private readonly Dictionary<SqlExpression, int> _ordinals = [];

        [return: NotNullIfNotNull(nameof(node))]
        public override Expression? Visit(Expression? node)
        {
            if (node is null)
            {
                return null;
            }

            // Parts that don't read the target row are evaluated client-side.
            if (!ParameterReferenceFinder.References(node, targetParam))
            {
                return node switch
                {
                    QueryParameterExpression queryParameter => Expression.Convert(
                        Expression.Property(
                            Expression.Property(queryContextParam, QueryContextParametersProperty),
                            "Item",
                            Expression.Constant(queryParameter.Name)),
                        queryParameter.Type),

                    // As for regular projections, a captured instance (e.g. 'this') would be rooted by the cached shaper.
                    ConstantExpression { Value: not null } constant when visitor._typeMappingSource.FindMapping(constant.Type) is null
                        => throw new InvalidOperationException(
                            CoreStrings.ClientProjectionCapturingConstantInTree(constant.Type.DisplayName())),

                    _ => base.Visit(node)
                };
            }

            // Object construction is never translated; its arguments are.
            if (node is NewExpression or MemberInitExpression or ListInitExpression or NewArrayExpression)
            {
                return base.Visit(node);
            }

            // Translation drops the unwrapping of a nullable value, which must still throw for null, so it's applied client-side.
            if (!NullableUnwrapFinder.Contains(node)
                && visitor.TranslateMergeExpression(target, node, targetParam, targetAlias, targetTable, applyDefaultTypeMapping: true)
                    is { } translation)
            {
                return ReadValue(visitor.ApplyDefaultTypeMappingsToLeaves(translation), node.Type);
            }

            // The rest of the selector is evaluated client-side over the values that can be translated.
            if (node is MethodCallExpression or UnaryExpression or BinaryExpression or ConditionalExpression or InvocationExpression
                or TypeBinaryExpression or MemberExpression { Expression: not ParameterExpression })
            {
                return base.Visit(node);
            }

            throw new InvalidOperationException(RelationalStrings.ExecuteMergeReturningUnsupportedExpression(node.Print()));
        }

        private Expression ReadValue(SqlExpression translation, Type type)
        {
            if (!_ordinals.TryGetValue(translation, out var ordinal))
            {
                ordinal = projections.Count;
                _ordinals[translation] = ordinal;
                projections.Add(
                    new ProjectionExpression(translation, translation is ColumnExpression column ? column.Name : $"c{ordinal}"));
            }

            // As in regular projections, NULL read into a non-nullable value type throws instead of becoming the default value.
            var read = visitor.CreateReturningColumnRead(readerParam, ordinal, translation.TypeMapping!, type.MakeNullable());
            return read.Type == type ? read : Expression.Convert(read, type);
        }
    }

    private sealed class NullableUnwrapFinder : ExpressionVisitor
    {
        private bool _found;

        public static bool Contains(Expression expression)
        {
            var finder = new NullableUnwrapFinder();
            finder.Visit(expression);
            return finder._found;
        }

        [return: NotNullIfNotNull(nameof(node))]
        public override Expression? Visit(Expression? node)
        {
            _found |= node switch
            {
                UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } convert
                    => convert.Operand.Type.IsNullableValueType() && convert.Type.IsValueType && !convert.Type.IsNullableValueType(),
                MemberExpression { Member.Name: nameof(Nullable<int>.Value), Expression: { } nullable }
                    => nullable.Type.IsNullableValueType(),
                _ => false
            };

            return _found ? node : base.Visit(node);
        }
    }

    private sealed class ParameterReferenceFinder(ParameterExpression parameter) : ExpressionVisitor
    {
        private bool _found;

        public static bool References(Expression expression, ParameterExpression parameter)
        {
            var finder = new ParameterReferenceFinder(parameter);
            finder.Visit(expression);
            return finder._found;
        }

        [return: NotNullIfNotNull(nameof(node))]
        public override Expression? Visit(Expression? node)
            => _found ? node : base.Visit(node);

        protected override Expression VisitParameter(ParameterExpression node)
        {
            _found |= node == parameter;
            return node;
        }
    }

    private static List<(IProperty Property, Expression? ValueExpression)> ResolveInsertProperties(
        IEntityType entityType,
        ITableBase table,
        StoreObjectIdentifier storeObject,
        IReadOnlyList<ExecuteUpdateSetter>? whenNotMatchedSetters,
        IReadOnlySet<IProperty> conflictProperties)
    {
        if (whenNotMatchedSetters is null)
        {
            // Default: insert every property that maps to a column on the target table, except those generated by the database.
            return entityType.GetProperties()
                .Where(p => table.FindColumn(p) is not null && !IsGeneratedOnInsert(p, storeObject, conflictProperties))
                .Select(p => (p, (Expression?)null))
                .ToList();
        }

        if (whenNotMatchedSetters.Count == 0)
        {
            throw new InvalidOperationException(RelationalStrings.ExecuteMergeEmptyWhenNotMatched);
        }

        var result = new List<(IProperty, Expression?)>(whenNotMatchedSetters.Count);
        var setProperties = new HashSet<IProperty>();
        foreach (var setter in whenNotMatchedSetters)
        {
            var property = ResolveProperty(setter.PropertySelector, entityType);
            if (!setProperties.Add(property))
            {
                throw new InvalidOperationException(RelationalStrings.ExecuteMergeDuplicateInsertProperty(property.Name));
            }

            if (IsGeneratedOnInsert(property, storeObject, conflictProperties))
            {
                throw new InvalidOperationException(RelationalStrings.ExecuteMergeGeneratedInsertProperty(property.Name));
            }

            result.Add((property, setter.ValueExpression));
        }

        return result;
    }

    // Computed columns are populated by the database and can't be inserted into; as in SaveChanges, neither are properties ignored before
    // save (e.g. a row version), unless they're match columns, whose values ON CONFLICT needs.
    private static bool IsGeneratedOnInsert(
        IProperty property,
        StoreObjectIdentifier storeObject,
        IReadOnlySet<IProperty> conflictProperties)
        => property.GetComputedColumnSql(storeObject) is not null
            || (property.GetBeforeSaveBehavior() == PropertySaveBehavior.Ignore && !conflictProperties.Contains(property));

    // Casts that lift to nullable, box, or cast to a base type keep the value; others (e.g. narrowing or checked casts) would need
    // translating, which isn't supported yet. A nullable-to-non-nullable cast throws on null, while SQL would just use NULL.
    private static Expression UnwrapValuePreservingConversions(Expression expression)
    {
        while (expression is UnaryExpression
            {
                NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked or ExpressionType.TypeAs
            } convert)
        {
            if (convert.Type != typeof(object)
                && !convert.Type.IsAssignableFrom(convert.Operand.Type))
            {
                throw new InvalidOperationException(RelationalStrings.ExecuteMergeUnsupportedExpression(convert.Print()));
            }

            expression = convert.Operand;
        }

        return expression;
    }

    private static (string[] Columns, IProperty[] Properties) ResolvePrimaryKeyColumnsAndProperties(
        IEntityType entityType,
        ITableBase table)
    {
        var primaryKey = entityType.FindPrimaryKey()
            ?? throw new InvalidOperationException(RelationalStrings.ExecuteMergeNoPrimaryKey(entityType.DisplayName()));

        var properties = primaryKey.Properties.ToArray();
        var columns = properties
            .Select(
                p => (table.FindColumn(p)
                    ?? throw new InvalidOperationException(
                        RelationalStrings.ExecuteMergePropertyNotMapped(p.Name, table.Name))).Name)
            .ToArray();

        return (columns, properties);
    }

    private static (string[] Columns, IProperty[] Properties) ResolveColumnNamesAndProperties(
        LambdaExpression selector,
        IEntityType entityType,
        ITableBase table)
    {
        IReadOnlyList<Expression> members = selector.Body switch
        {
            NewExpression @new => @new.Arguments,
            _ => [selector.Body]
        };

        var names = new string[members.Count];
        var properties = new IProperty[members.Count];
        for (var i = 0; i < members.Count; i++)
        {
            var property = ResolveProperty(members[i], selector.Parameters[0], entityType);
            properties[i] = property;
            names[i] = (table.FindColumn(property)
                ?? throw new InvalidOperationException(
                    RelationalStrings.ExecuteMergePropertyNotMapped(property.Name, table.Name))).Name;
        }

        return (names, properties);
    }

    private static MemberInfo FindSourceMember(Type sourceType, string memberName, IEntityType entityType)
    {
        // Entity source rows are read through the model, which also finds non-public properties and backing fields.
        if (entityType.ClrType.IsAssignableFrom(sourceType)
            && entityType.FindProperty(memberName) is { } property
            && !property.IsShadowProperty()
            && !property.IsIndexerProperty())
        {
            return property.GetMemberInfo(forMaterialization: false, forSet: false);
        }

        var member = (MemberInfo?)sourceType.GetProperty(memberName) ?? sourceType.GetField(memberName);
        if (member is null)
        {
            throw new InvalidOperationException(
                RelationalStrings.ExecuteMergePropertyNotFound(memberName, sourceType.DisplayName(fullName: false)));
        }

        return member;
    }

    private static string? GetDirectSourceMemberName(Expression expression, ParameterExpression sourceParam)
        => UnwrapValuePreservingConversions(expression) is MemberExpression { Member.Name: var name } member
            && member.Expression == sourceParam
                ? name
                : null;

    private static IProperty ResolveProperty(LambdaExpression selector, IEntityType entityType)
        => ResolveProperty(selector.Body, selector.Parameters[0], entityType);

    // Only properties declared directly on the target are supported; a nested member such as t.Owned.Name must not resolve to a
    // same-named property on the target itself.
    private static IProperty ResolveProperty(Expression selector, ParameterExpression? targetParam, IEntityType entityType)
        => TryResolveProperty(UnwrapValuePreservingConversions(selector), targetParam, entityType, out var name) switch
        {
            { } property => property,
            null when name is not null => throw new InvalidOperationException(
                RelationalStrings.ExecuteMergePropertyNotFound(name, entityType.DisplayName())),
            null => throw new InvalidOperationException(RelationalStrings.ExecuteMergeInvalidPropertySelector(selector.Print()))
        };

    // Resolves t.Property, EF.Property(t, "Name") and indexer properties (t["Name"]) on the target row.
    private static IProperty? TryResolveProperty(
        Expression expression,
        ParameterExpression? targetParam,
        IEntityType entityType,
        out string? name)
    {
        name = expression switch
        {
            MemberExpression { Member.Name: var memberName, Expression: { } instance }
                when instance.UnwrapTypeConversion(out _) == targetParam
                => memberName,
            MethodCallExpression { Arguments: [var instance, ConstantExpression { Value: string propertyName }] } methodCall
                when methodCall.Method.IsEFPropertyMethod() && instance.UnwrapTypeConversion(out _) == targetParam
                => propertyName,
            MethodCallExpression methodCall
                when methodCall.TryGetIndexerArguments(entityType.Model, out var instance, out var propertyName)
                && instance.UnwrapTypeConversion(out _) == targetParam
                => propertyName,
            _ => null
        };

        return name is null ? null : entityType.FindProperty(name);
    }
}
