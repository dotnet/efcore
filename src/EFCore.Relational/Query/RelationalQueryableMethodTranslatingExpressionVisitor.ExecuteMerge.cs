// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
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

        var table = ResolveTargetTable(entityType, nameof(EntityFrameworkQueryableExtensions.ExecuteMerge));

        // TPH with more than one type in the hierarchy isn't supported: the default insert below only covers this type's own (inherited)
        // properties, so it can't populate the discriminator or sibling types' columns correctly.
        if (entityType.FindDiscriminatorProperty() != null)
        {
            throw new InvalidOperationException(RelationalStrings.ExecuteMergeOnTph(entityType.DisplayName()));
        }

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

        var storeObject = StoreObjectIdentifier.Table(table.Name, table.Schema);
        var sourceAlias = _sqlAliasManager.GenerateTableAlias("source");
        var sourceColumns = new MergeSourceColumns(
            this,
            Expression.Parameter(sourceRows.Type.TryGetSequenceType() ?? typeof(object), "s"),
            Expression.Parameter(entityType.ClrType, "t"),
            sourceAlias);

        // Without a Match() call, rows are matched on the primary key, by the same-named source members.
        var matchSetters = new List<ExecuteUpdateSetter>();
        if (matches.Count == 0)
        {
            var primaryKey = entityType.FindPrimaryKey()
                ?? throw new InvalidOperationException(RelationalStrings.ExecuteMergeNoPrimaryKey(entityType.DisplayName()));
            foreach (var property in primaryKey.Properties)
            {
                matchSetters.Add(
                    new ExecuteUpdateSetter(
                        sourceColumns.CreatePropertySelector(property),
                        sourceColumns.ExtractSourceValue(sourceColumns.CreateDefaultSourceValue(property, entityType), property.ClrType)));
            }
        }
        else
        {
            foreach (var explicitMatch in matches)
            {
                IReadOnlyList<Expression> targetKeys = [explicitMatch.TargetKeySelector.Body];
                IReadOnlyList<Expression> sourceKeys = [explicitMatch.SourceKeySelector.Body];

                // A source key that constructs a scalar key value (e.g. new TrackingCode(s.Raw)) isn't split into its arguments.
                if (explicitMatch.TargetKeySelector.Body is NewExpression targetNew
                    && explicitMatch.SourceKeySelector.Body is NewExpression sourceNew)
                {
                    targetKeys = targetNew.Arguments;
                    sourceKeys = sourceNew.Arguments;
                }

                Check.DebugAssert(targetKeys.Count == sourceKeys.Count, "Match target and source key selectors have different arities.");

                for (var i = 0; i < targetKeys.Count; i++)
                {
                    ValidateMatchTargetKey(targetKeys[i]);
                    matchSetters.Add(
                        new ExecuteUpdateSetter(
                            Expression.Lambda(targetKeys[i], explicitMatch.TargetKeySelector.Parameters),
                            sourceColumns.ExtractSourceValue(
                                Expression.Lambda(sourceKeys[i], explicitMatch.SourceKeySelector.Parameters),
                                targetKeys[i].UnwrapTypeConversion(out _).Type)));
                }
            }
        }

        var match = TranslateMergeSetters(matchSetters);
        var matchProperties = new List<IProperty>(match.Count);
        foreach (var setter in match)
        {
            var property = FindMappedProperty(setter.Column, entityType);
            if (matchProperties.Contains(property))
            {
                throw new InvalidOperationException(RelationalStrings.ExecuteMergeDuplicateMatchColumn(setter.Column.Name));
            }

            // Rows are matched on the value the database stores for the row, not the source's match value, so a computed match column
            // would silently match on a different value.
            if (property.GetComputedColumnSql(storeObject) is not null)
            {
                throw new InvalidOperationException(RelationalStrings.ExecuteMergeComputedMatchColumn(property.Name));
            }

            matchProperties.Add(property);
        }

        // Without a WhenNotMatched() call, every property is inserted from the same-named source member, except for those the database
        // generates; match properties are inserted with their match value, so that the inserted row is matched by later merges.
        var conflictProperties = matchProperties.ToHashSet();
        var insertSetters = new List<ExecuteUpdateSetter>();
        if (whenNotMatchedSetters is null)
        {
            foreach (var property in entityType.GetProperties())
            {
                if (table.FindColumn(property) is null || IsGeneratedOnInsert(property, storeObject, conflictProperties))
                {
                    continue;
                }

                var matchIndex = matchProperties.IndexOf(property);
                insertSetters.Add(
                    new ExecuteUpdateSetter(
                        sourceColumns.CreatePropertySelector(property),
                        matchIndex >= 0
                            ? matchSetters[matchIndex].ValueExpression
                            : sourceColumns.ExtractSourceValue(
                                sourceColumns.CreateDefaultSourceValue(property, entityType), property.ClrType)));
            }
        }
        else
        {
            if (whenNotMatchedSetters.Count == 0)
            {
                throw new InvalidOperationException(RelationalStrings.ExecuteMergeEmptyWhenNotMatched);
            }

            foreach (var setter in whenNotMatchedSetters)
            {
                insertSetters.Add(
                    setter.ValueExpression is LambdaExpression valueSelector
                        ? setter with
                        {
                            ValueExpression = sourceColumns.ExtractSourceValue(
                                valueSelector, setter.PropertySelector.Body.UnwrapTypeConversion(out _).Type)
                        }
                        : setter);
            }
        }

        var whenNotMatched = TranslateMergeSetters(insertSetters);
        var insertedProperties = new HashSet<IProperty>();
        foreach (var setter in whenNotMatched)
        {
            var property = FindMappedProperty(setter.Column, entityType);
            if (!insertedProperties.Add(property))
            {
                throw new InvalidOperationException(RelationalStrings.ExecuteMergeDuplicateInsertProperty(property.Name));
            }

            if (IsGeneratedOnInsert(property, storeObject, conflictProperties))
            {
                throw new InvalidOperationException(RelationalStrings.ExecuteMergeGeneratedInsertProperty(property.Name));
            }
        }

        // A WhenMatched without setters leaves matched rows unchanged, as when it's omitted.
        IReadOnlyList<ColumnValueSetter>? whenMatched = null;
        if (whenMatchedSetters is { Count: > 0 })
        {
            whenMatched = TranslateMergeSetters(
                whenMatchedSetters
                    .Select(s => s.ValueExpression is LambdaExpression valueSelector
                        ? s with { ValueExpression = sourceColumns.ExtractSourceMembers(valueSelector) }
                        : s)
                    .ToList());

            var updatedProperties = new HashSet<IProperty>();
            foreach (var setter in whenMatched)
            {
                var property = FindMappedProperty(setter.Column, entityType);
                if (!updatedProperties.Add(property))
                {
                    throw new InvalidOperationException(RelationalStrings.ExecuteMergeDuplicateUpdateProperty(property.Name));
                }
            }
        }

        (match, whenNotMatched, whenMatched) = sourceColumns.SplitConflictingTypeMappings(match, whenNotMatched, whenMatched);

        IReadOnlyList<ProjectionExpression>? returning = null;
        LambdaExpression? returningShaper = null;
        if (returningSelector is not null)
        {
            (returning, returningShaper) = BuildReturning(source, returningSelector, targetTable.Alias, table);
        }

        return new MergeExpression(
            targetTable, sourceColumns.CreateSourceTable(sourceRows.Name), match, whenMatched, whenNotMatched, returning, returningShaper);

        IReadOnlyList<ColumnValueSetter> TranslateMergeSetters(IReadOnlyList<ExecuteUpdateSetter> setters)
        {
            var translated = TranslateSetters(source, setters, out _);
            Check.DebugAssert(translated.Count == setters.Count, "Each scalar setter should translate to a single column setter.");

            var rebinder = new MergeTargetColumnRebinder(table);
            var result = new ColumnValueSetter[translated.Count];
            for (var i = 0; i < translated.Count; i++)
            {
                // A merge can only read the target row and the source row (e.g. not a navigation's table).
                if (!MergeTableReferenceChecker.ReferencesOnly(translated[i].Value, targetTable.Alias, sourceAlias))
                {
                    throw new InvalidOperationException(
                        RelationalStrings.ExecuteMergeUnsupportedExpression(setters[i].ValueExpression.Print()));
                }

                var value = translated[i].Value is SqlUnaryExpression
                    {
                        OperatorType: ExpressionType.Convert,
                        Operand: SqlParameterExpression { TypeMapping: null } boxedParameter
                    }
                    && boxedParameter.Type == typeof(object)
                        ? UnboxParameter(boxedParameter, translated[i].Column)
                        : translated[i].Value;

                result[i] = new ColumnValueSetter(
                    (ColumnExpression)rebinder.Visit(translated[i].Column), (SqlExpression)rebinder.Visit(value));
            }

            return result;
        }

        // A boxed value (e.g. from SetProperty<object>) has no type mapping of its own, so it's written with the column's. It's unboxed to
        // the column's type when the query is executed, so that a value of another type throws instead of being written (or inlined) with
        // a mapping that doesn't fit it.
        SqlParameterExpression UnboxParameter(SqlParameterExpression boxedParameter, ColumnExpression column)
        {
            var valueType = column.Type.MakeNullable();
            var parameterName = GenerateRuntimeParameterName($"unboxed_{boxedParameter.InvariantName}");
            var queryParameter = _queryCompilationContext.RegisterRuntimeParameter(
                parameterName,
                Expression.Lambda(
                    Expression.Convert(
                        Expression.Property(
                            Expression.Property(QueryCompilationContext.QueryContextParameter, QueryContextParametersProperty),
                            "Item",
                            Expression.Constant(boxedParameter.InvariantName)),
                        valueType),
                    QueryCompilationContext.QueryContextParameter));

            return new SqlParameterExpression(
                queryParameter.Name,
                queryParameter.Name,
                valueType,
                boxedParameter.IsNullable,
                boxedParameter.TranslationMode,
                column.TypeMapping);
        }
    }

    /// <summary>
    ///     Creates the table of source rows that a merge reads source values from: one column per source value, each holding the values of
    ///     all source rows in a list parameter. The default implementation combines the lists position by position into the rows of a
    ///     <see cref="ValuesExpression" />.
    /// </summary>
    /// <param name="columnParameters">The parameters containing the list of values of each column.</param>
    /// <param name="columnNames">The names of the columns.</param>
    /// <param name="tableAlias">The alias of the table.</param>
    /// <returns>The table of source rows.</returns>
    [Experimental(EFDiagnostics.ExecuteMergeExperimental)]
    protected virtual TableExpressionBase TranslateMergeSource(
        IReadOnlyList<SqlParameterExpression> columnParameters,
        IReadOnlyList<string> columnNames,
        string tableAlias)
        => new ValuesExpression(tableAlias, columnParameters, columnNames);

    // Rows are matched on the stored column value, so a cast that changes the target key's value (e.g. (byte)t.Id) can't be honored.
    private static void ValidateMatchTargetKey(Expression targetKey)
    {
        while (targetKey is UnaryExpression
            {
                NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked or ExpressionType.TypeAs
            } convert)
        {
            if (convert.Type != typeof(object)
                && !convert.Type.IsAssignableFrom(convert.Operand.Type))
            {
                throw new InvalidOperationException(RelationalStrings.ExecuteMergeUnsupportedExpression(convert.Print()));
            }

            targetKey = convert.Operand;
        }
    }

    private static IProperty FindMappedProperty(ColumnExpression column, IEntityType entityType)
        => column.Column!.PropertyMappings
            .Select(m => m.Property)
            .First(p => p.DeclaringType is IEntityType declaringType && declaringType.IsAssignableFrom(entityType));

    private static readonly MethodInfo MergeSourceColumnValuesMethod =
        typeof(RelationalQueryableMethodTranslatingExpressionVisitor).GetTypeInfo().GetDeclaredMethod(nameof(MergeSourceColumnValues))!;

    // Evaluates a source column's value for each source row. The source is enumerated once per execution: the first column to read it
    // replaces it with a list, which the other columns reuse.
    private static List<TValue> MergeSourceColumnValues<TSource, TValue>(
        QueryContext queryContext,
        string sourceParameterName,
        Func<QueryContext, TSource, TValue> selector)
    {
        if (queryContext.Parameters[sourceParameterName] is not List<TSource> rows)
        {
            rows = queryContext.Parameters[sourceParameterName] switch
            {
                null => throw new InvalidOperationException(RelationalStrings.ExecuteMergeNullSource),
                IEnumerable<TSource> enumerable => enumerable.ToList(),
                var other => ((IEnumerable)other).Cast<TSource>().ToList()
            };
            queryContext.Parameters[sourceParameterName] = rows;
        }

        var values = new List<TValue>(rows.Count);
        foreach (var row in rows)
        {
            values.Add(selector(queryContext, row));
        }

        return values;
    }

    // Tracks the values read from each source row (the source columns), replacing them in the merge's lambdas with references to the
    // columns of the source table.
    private sealed class MergeSourceColumns(
        RelationalQueryableMethodTranslatingExpressionVisitor visitor,
        ParameterExpression sourceParameter,
        ParameterExpression targetParameter,
        string tableAlias)
    {
        private readonly List<Expression> _values = [];

        public LambdaExpression CreatePropertySelector(IProperty property)
            => Expression.Lambda(targetParameter.CreateEFPropertyExpression(property, makeNullable: false), targetParameter);

        // A default value reads the same-named member of the source row (see FindSourceMember).
        public LambdaExpression CreateDefaultSourceValue(IProperty property, IEntityType entityType)
        {
            var member = FindSourceMember(sourceParameter.Type, property.Name, entityType);
            var memberType = member.GetMemberType();
            if (!property.ClrType.IsAssignableFrom(memberType))
            {
                throw new InvalidOperationException(
                    RelationalStrings.ExecuteMergeSourceMemberTypeMismatch(
                        property.Name, memberType.ShortDisplayName(), property.Name, property.ClrType.ShortDisplayName()));
            }

            return Expression.Lambda(Expression.MakeMemberAccess(sourceParameter, member), sourceParameter);
        }

        // A value over the source row only (a match key or an inserted value). When it can be evaluated on the client, it's evaluated for
        // each source row, as a single source column; otherwise only the source members it reads are.
        public LambdaExpression ExtractSourceValue(LambdaExpression valueSelector, Type propertyType)
        {
            var body = ReplacingExpressionVisitor.Replace(valueSelector.Parameters[0], sourceParameter, valueSelector.Body);
            if (body.Type != propertyType)
            {
                body = Expression.Convert(body, propertyType);
            }

            body = IsEvaluatable(body)
                ? GetColumnReference(body)
                : new SourceMemberExtractor(this, valueSelector).Visit(body);

            return Expression.Lambda(body, targetParameter);
        }

        // A value over the target and source rows (a WhenMatched value): only the source members it reads are evaluated for each source
        // row, as source columns; the rest is translated.
        public LambdaExpression ExtractSourceMembers(LambdaExpression valueSelector)
        {
            if (valueSelector.Parameters.Count < 2)
            {
                return valueSelector;
            }

            var body = ReplacingExpressionVisitor.Replace(valueSelector.Parameters[1], sourceParameter, valueSelector.Body);

            return Expression.Lambda(new SourceMemberExtractor(this, valueSelector).Visit(body), valueSelector.Parameters[0]);
        }

        private bool IsEvaluatable(Expression expression)
        {
            var finder = new NonEvaluatableExpressionFinder(
                visitor.RelationalDependencies.EvaluatableExpressionFilter, visitor.RelationalDependencies.Model);
            finder.Visit(expression);

            return !finder.Found;
        }

        private Expression GetColumnReference(Expression value, bool applyDefaultTypeMapping = false)
        {
            var index = _values.FindIndex(v => ExpressionEqualityComparer.Instance.Equals(v, value));
            if (index < 0)
            {
                index = _values.Count;
                _values.Add(value);
            }

            Expression column = CreateColumn(
                index,
                value.Type,
                applyDefaultTypeMapping
                    ? visitor._typeMappingSource.FindMapping(value.Type.UnwrapNullableType(), visitor.QueryCompilationContext.Model)
                    : null);

            // The SQL expression's type is never nullable; restore it so that e.g. .Value can be applied.
            return column.Type == value.Type ? column : Expression.Convert(column, value.Type);
        }

        private ColumnExpression CreateColumn(int index, Type type, RelationalTypeMapping? typeMapping)
            => new($"c{index}", tableAlias, type.UnwrapNullableType(), typeMapping, nullable: type.IsNullableType());

        // A source column can only have one type mapping; when it's used where different mappings are inferred (e.g. inserted into
        // columns with different value converters), each mapping gets its own source column.
        public (IReadOnlyList<ColumnValueSetter>, IReadOnlyList<ColumnValueSetter>, IReadOnlyList<ColumnValueSetter>?)
            SplitConflictingTypeMappings(
                IReadOnlyList<ColumnValueSetter> match,
                IReadOnlyList<ColumnValueSetter> whenNotMatched,
                IReadOnlyList<ColumnValueSetter>? whenMatched)
        {
            var collector = new SourceColumnMappingCollector(tableAlias);
            foreach (var setter in match.Concat(whenNotMatched).Concat(whenMatched ?? []))
            {
                collector.Visit(setter.Value);
            }

            var renames = new Dictionary<(string Name, RelationalTypeMapping TypeMapping), ColumnExpression>();
            foreach (var (name, typeMappings) in collector.TypeMappings)
            {
                for (var i = 1; i < typeMappings.Count; i++)
                {
                    var index = _values.Count;
                    var value = _values[int.Parse(name.AsSpan(1), CultureInfo.InvariantCulture)];
                    _values.Add(value);
                    renames[(name, typeMappings[i])] = CreateColumn(index, value.Type, typeMappings[i]);
                }
            }

            if (renames.Count == 0)
            {
                return (match, whenNotMatched, whenMatched);
            }

            var renamer = new SourceColumnRenamer(tableAlias, renames);

            return (Rename(match), Rename(whenNotMatched), whenMatched is null ? null : Rename(whenMatched));

            IReadOnlyList<ColumnValueSetter> Rename(IReadOnlyList<ColumnValueSetter> setters)
                => setters.Select(s => s with { Value = (SqlExpression)renamer.Visit(s.Value) }).ToList();
        }

        public TableExpressionBase CreateSourceTable(string sourceParameterName)
        {
            // The source table still needs a column when no value reads the source row, to have a row per source row.
            if (_values.Count == 0)
            {
                _values.Add(Expression.Constant(1));
            }

            var columnParameters = new SqlParameterExpression[_values.Count];
            var columnNames = new string[_values.Count];
            var queryContextParameter = Expression.Parameter(typeof(QueryContext), "queryContext");
            for (var i = 0; i < _values.Count; i++)
            {
                var value = new QueryParameterValueReader(visitor, queryContextParameter).Visit(_values[i]);
                var extractor = Expression.Lambda(
                    Expression.Call(
                        MergeSourceColumnValuesMethod.MakeGenericMethod(sourceParameter.Type, value.Type),
                        QueryCompilationContext.QueryContextParameter,
                        Expression.Constant(sourceParameterName),
                        Expression.Lambda(value, queryContextParameter, sourceParameter)),
                    QueryCompilationContext.QueryContextParameter);

                columnNames[i] = $"c{i}";
                var parameterName = visitor.GenerateRuntimeParameterName($"{sourceParameterName}_{columnNames[i]}");
                var queryParameter = visitor._queryCompilationContext.RegisterRuntimeParameter(parameterName, extractor);
                columnParameters[i] = new SqlParameterExpression(
                    parameterName, parameterName, queryParameter.Type, nullable: false, translationMode: null, typeMapping: null);
            }

            return visitor.TranslateMergeSource(columnParameters, columnNames, tableAlias);
        }

        // Replaces each source member chain (s.Name, s.Address.City) with a source column. Only its shortest prefix with a type mapping
        // is read from the source row (s.Name in s.Name.Length), so that the rest is translated and the column can be shared.
        private sealed class SourceMemberExtractor(MergeSourceColumns sourceColumns, LambdaExpression valueSelector) : ExpressionVisitor
        {
            private bool _isMethodInstance;

            [return: NotNullIfNotNull(nameof(node))]
            public override Expression? Visit(Expression? node)
            {
                var isMethodInstance = _isMethodInstance;
                _isMethodInstance = false;

                if (node is MemberExpression member)
                {
                    var chain = new List<MemberExpression>();
                    Expression? current = member;
                    while (current is MemberExpression inner)
                    {
                        chain.Add(inner);
                        current = inner.Expression;
                    }

                    if (current == sourceColumns.SourceParameter)
                    {
                        chain.Reverse();
                        var prefixLength = chain.FindIndex(m => sourceColumns.IsMappable(m.Type)) + 1;
                        if (prefixLength == 0)
                        {
                            prefixLength = chain.Count;
                        }

                        var result = sourceColumns.GetColumnReference(
                            chain[prefixLength - 1], applyDefaultTypeMapping: isMethodInstance && prefixLength == chain.Count);
                        for (var i = prefixLength; i < chain.Count; i++)
                        {
                            result = Expression.MakeMemberAccess(result, chain[i].Member);
                        }

                        return result;
                    }
                }

                return base.Visit(node);
            }

            // Some method translators need their instance's type mapping (e.g. SQLite's Trim), which a source column otherwise only gets
            // from inference once it's translated.
            protected override Expression VisitMethodCall(MethodCallExpression node)
            {
                _isMethodInstance = true;
                var @object = Visit(node.Object);
                _isMethodInstance = false;

                return node.Update(@object, Visit(node.Arguments));
            }

            protected override Expression VisitParameter(ParameterExpression node)
                => node == sourceColumns.SourceParameter
                    ? throw new InvalidOperationException(RelationalStrings.ExecuteMergeUnsupportedExpression(valueSelector.Print()))
                    : node;
        }

        private ParameterExpression SourceParameter
            => sourceParameter;

        private bool IsMappable(Type type)
            => visitor._typeMappingSource.FindMapping(type, visitor.QueryCompilationContext.Model) is not null;

        // Query parameters (e.g. captured variables) in a source value are read from the query context when it's evaluated.
        private sealed class QueryParameterValueReader(
            RelationalQueryableMethodTranslatingExpressionVisitor visitor,
            ParameterExpression queryContextParameter) : ExpressionVisitor
        {
            protected override Expression VisitExtension(Expression node)
                => node is QueryParameterExpression queryParameter
                    ? Expression.Convert(
                        Expression.Property(
                            Expression.Property(queryContextParameter, QueryContextParametersProperty),
                            "Item",
                            Expression.Constant(queryParameter.Name)),
                        queryParameter.Type)
                    : base.VisitExtension(node);

            // As for regular projections, a captured instance (e.g. 'this') would be rooted by the cached query.
            protected override Expression VisitConstant(ConstantExpression node)
                => node.Value is not null && visitor._typeMappingSource.FindMapping(node.Type) is null
                    ? throw new InvalidOperationException(CoreStrings.ClientProjectionCapturingConstantInTree(node.Type.DisplayName()))
                    : node;
        }

        private sealed class NonEvaluatableExpressionFinder(IEvaluatableExpressionFilter filter, IModel model) : ExpressionVisitor
        {
            public bool Found { get; private set; }

            [return: NotNullIfNotNull(nameof(node))]
            public override Expression? Visit(Expression? node)
            {
                if (Found || node is null)
                {
                    return node;
                }

                // Only query parameters can be evaluated among extension nodes (e.g. not a subquery).
                if ((node.NodeType == ExpressionType.Extension && node is not QueryParameterExpression)
                    || !filter.IsEvaluatableExpression(node, model))
                {
                    Found = true;
                    return node;
                }

                return base.Visit(node);
            }

            protected override Expression VisitExtension(Expression node)
                => node;
        }

        private sealed class SourceColumnMappingCollector(string tableAlias) : ExpressionVisitor
        {
            public Dictionary<string, List<RelationalTypeMapping>> TypeMappings { get; } = [];

            protected override Expression VisitExtension(Expression node)
            {
                if (node is ColumnExpression { TypeMapping: { } typeMapping } column && column.TableAlias == tableAlias)
                {
                    var typeMappings = TypeMappings.GetOrAddNew(column.Name);
                    if (!typeMappings.Contains(typeMapping))
                    {
                        typeMappings.Add(typeMapping);
                    }
                }

                return base.VisitExtension(node);
            }
        }

        private sealed class SourceColumnRenamer(
            string tableAlias,
            Dictionary<(string Name, RelationalTypeMapping TypeMapping), ColumnExpression> renames) : ExpressionVisitor
        {
            protected override Expression VisitExtension(Expression node)
                => node is ColumnExpression { TypeMapping: { } typeMapping } column
                    && column.TableAlias == tableAlias
                    && renames.TryGetValue((column.Name, typeMapping), out var renamed)
                        ? renamed
                        : base.VisitExtension(node);
        }
    }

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

        return translation is not null && MergeTableReferenceChecker.ReferencesOnly(translation, targetAlias)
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

    // Values that are only used as function arguments may not get a type mapping inferred from anything, as a query's parameters and
    // constants usually would.
    private SqlExpression ApplyDefaultTypeMappingsToLeaves(SqlExpression expression)
        => (SqlExpression)new MergeDefaultTypeMappingApplier(_sqlExpressionFactory).Visit(expression);

    private sealed class MergeDefaultTypeMappingApplier(ISqlExpressionFactory sqlExpressionFactory) : ExpressionVisitor
    {
        protected override Expression VisitExtension(Expression node)
            => node is SqlParameterExpression { TypeMapping: null } or SqlConstantExpression { TypeMapping: null }
                ? sqlExpressionFactory.ApplyDefaultTypeMapping((SqlExpression)node)
                : base.VisitExtension(node);
    }

    private sealed class MergeTableReferenceChecker(string[] tableAliases) : ExpressionVisitor
    {
        private bool _referencesOtherTables;

        public static bool ReferencesOnly(SqlExpression expression, params string[] tableAliases)
        {
            var checker = new MergeTableReferenceChecker(tableAliases);
            checker.Visit(expression);
            return !checker._referencesOtherTables;
        }

        [return: NotNullIfNotNull(nameof(node))]
        public override Expression? Visit(Expression? node)
        {
            switch (node)
            {
                case ColumnExpression column when !tableAliases.Contains(column.TableAlias):
                case SelectExpression:
                    _referencesOtherTables = true;
                    return node;

                default:
                    return _referencesOtherTables ? node : base.Visit(node);
            }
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
        var queryContextParam = QueryCompilationContext.QueryContextParameter;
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
            if (convert.Parameters.Count == 2)
            {
                value = ReplacingExpressionVisitor.Replace(
                    convert.Parameters[1],
                    Expression.Property(QueryCompilationContext.QueryContextParameter, nameof(QueryContext.Context)),
                    value);
            }

            if (converter.ConvertsNulls)
            {
                nullValue = ReplacingExpressionVisitor.Replace(
                    convert.Parameters[0], Expression.Default(converter.ProviderClrType), convert.Body);
                if (convert.Parameters.Count == 2)
                {
                    nullValue = ReplacingExpressionVisitor.Replace(
                        convert.Parameters[1],
                        Expression.Property(QueryCompilationContext.QueryContextParameter, nameof(QueryContext.Context)),
                        nullValue);
                }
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

    // Computed columns are populated by the database and can't be inserted into; as in SaveChanges, neither are properties ignored before
    // save (e.g. a row version), unless they're match columns, whose values ON CONFLICT needs.
    private static bool IsGeneratedOnInsert(
        IProperty property,
        StoreObjectIdentifier storeObject,
        IReadOnlySet<IProperty> conflictProperties)
        => property.GetComputedColumnSql(storeObject) is not null
            || (property.GetBeforeSaveBehavior() == PropertySaveBehavior.Ignore && !conflictProperties.Contains(property));

    private static MemberInfo FindSourceMember(Type sourceType, string memberName, IEntityType entityType)
    {
        // Public properties are read through their getter, as explicit source values are, so that both share a source column (which
        // e.g. SQLite's WhenMatched needs to find the inserted value).
        if (sourceType.GetProperty(memberName) is { CanRead: true, GetMethod.IsPublic: true } clrProperty)
        {
            return clrProperty;
        }

        // Entity source rows are otherwise read through the model, which also finds non-public properties and backing fields.
        if (entityType.ClrType.IsAssignableFrom(sourceType)
            && entityType.FindProperty(memberName) is { } property
            && !property.IsShadowProperty()
            && !property.IsIndexerProperty())
        {
            return property.GetMemberInfo(forMaterialization: false, forSet: false);
        }

        var member = (MemberInfo?)sourceType.GetField(memberName);
        if (member is null)
        {
            throw new InvalidOperationException(
                RelationalStrings.ExecuteMergePropertyNotFound(memberName, sourceType.DisplayName(fullName: false)));
        }

        return member;
    }
}
