// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using Microsoft.EntityFrameworkCore.Query.Internal;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace Microsoft.EntityFrameworkCore.Query;

// Contains the parts of RelationalSqlTranslatingExpressionVisitor which handle structural equality,
// i.e. when an entity or complex type is compared to another structural type (as opposed to scalar equality):
// context.Customers.Where(c => c.ShippingAddress == c.BillingAddress)
public partial class RelationalSqlTranslatingExpressionVisitor
{
    private static readonly MethodInfo ParameterValueExtractorMethod =
        typeof(RelationalSqlTranslatingExpressionVisitor).GetTypeInfo().GetDeclaredMethod(nameof(ParameterValueExtractor))!;

    private static readonly MethodInfo ParameterListValueExtractorMethod =
        typeof(RelationalSqlTranslatingExpressionVisitor).GetTypeInfo().GetDeclaredMethod(nameof(ParameterListValueExtractor))!;

    private bool TryRewriteContainsEntity(Expression source, Expression item, [NotNullWhen(true)] out SqlExpression? result)
    {
        result = null;

        if (item is not StructuralTypeReferenceExpression { StructuralType: IEntityType entityType })
        {
            return false;
        }

        var primaryKeyProperties = entityType.FindPrimaryKey()?.Properties;
        if (primaryKeyProperties == null)
        {
            throw new InvalidOperationException(
                CoreStrings.EntityEqualityOnKeylessEntityNotSupported(
                    nameof(Queryable.Contains), entityType.DisplayName()));
        }

        if (primaryKeyProperties.Count > 1)
        {
            throw new InvalidOperationException(
                CoreStrings.EntityEqualityOnCompositeKeyEntitySubqueryNotSupported(
                    nameof(Queryable.Contains), entityType.DisplayName()));
        }

        var property = primaryKeyProperties[0];
        Expression rewrittenSource;
        switch (source)
        {
            case SqlConstantExpression sqlConstantExpression:
                var values = (IEnumerable)sqlConstantExpression.Value!;
                var propertyValueList =
                    (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(property.ClrType.MakeNullable()))!;
                var propertyGetter = property.GetGetter();
                foreach (var value in values)
                {
                    propertyValueList.Add(value is null ? null : propertyGetter.GetClrValueUsingContainingEntity(value));
                }

                rewrittenSource = Expression.Constant(propertyValueList);
                break;

            case SqlParameterExpression sqlParameterExpression:
                var lambda = Expression.Lambda(
                    Expression.Call(
                        ParameterListValueExtractorMethod.MakeGenericMethod(entityType.ClrType, property.ClrType.MakeNullable()),
                        QueryCompilationContext.QueryContextParameter,
                        Expression.Constant(sqlParameterExpression.Name, typeof(string)),
                        Expression.Constant(property, typeof(IProperty))),
                    QueryCompilationContext.QueryContextParameter);

                var newParameterName =
                    $"{RuntimeParameterPrefix}{sqlParameterExpression.Name}_{property.Name}";

                rewrittenSource = _queryCompilationContext.RegisterRuntimeParameter(newParameterName, lambda);
                break;

            default:
                return false;
        }

        result = (SqlExpression)Visit(
            Expression.Call(
                EnumerableMethods.Contains.MakeGenericMethod(property.ClrType.MakeNullable()),
                rewrittenSource,
                CreateKeyPropertyAccessExpression(item, property)));

        return true;
    }

    private SqlExpression CreateJsonNullComparison(ExpressionType nodeType, JsonQueryExpression jsonQueryExpression)
        => CreateJsonNullComparison(nodeType, JsonDocument(jsonQueryExpression));

    // A JSON document is null exactly when the structural type mapped to it is; the document can be bound over a subquery
    private SqlExpression CreateJsonNullComparison(ExpressionType nodeType, SqlExpression jsonDocument)
        => nodeType == ExpressionType.Equal
            ? _sqlExpressionFactory.IsNull(jsonDocument)
            : _sqlExpressionFactory.IsNotNull(jsonDocument);

    private bool TryRewriteStructuralTypeEquality(
        ExpressionType nodeType,
        Expression left,
        Expression right,
        bool equalsMethod,
        [NotNullWhen(true)] out SqlExpression? result)
    {
        switch ((left, right))
        {
            case (StructuralTypeReferenceExpression { StructuralType: IEntityType }, _):
            case (_, StructuralTypeReferenceExpression { StructuralType: IEntityType }):
                return TryRewriteEntityEquality(out result);

            case (StructuralTypeReferenceExpression { StructuralType: IComplexType }, _):
            case (_, StructuralTypeReferenceExpression { StructuralType: IComplexType }):
                return TryRewriteComplexTypeEquality(collection: false, out result);

            case (CollectionResultExpression { StructuralProperty: IComplexProperty }, _):
            case (_, CollectionResultExpression { StructuralProperty: IComplexProperty }):
                return TryRewriteComplexTypeEquality(collection: true, out result);

            // Navigation expansion leaves a comparison of a nullable collection to null for the provider to translate
            case (MaterializeCollectionNavigationExpression
                {
                    Navigation: INavigation { ForeignKey: { IsOwnership: true, IsRequiredDependent: false } }
                } collection, SqlConstantExpression { Value: null }):
                return TryRewriteNullableCollectionNullComparison(collection, out result);

            case (SqlConstantExpression { Value: null }, MaterializeCollectionNavigationExpression
                {
                    Navigation: INavigation { ForeignKey: { IsOwnership: true, IsRequiredDependent: false } }
                } collection):
                return TryRewriteNullableCollectionNullComparison(collection, out result);

            default:
                result = null;
                return false;
        }

        bool TryRewriteNullableCollectionNullComparison(
            MaterializeCollectionNavigationExpression collection,
            [NotNullWhen(true)] out SqlExpression? result)
        {
            var subquery = collection.Subquery;

            // The elements are selected with their owned navigations
            if (subquery is MethodCallExpression { Method.IsGenericMethod: true } select
                && select.Method.GetGenericMethodDefinition() == QueryableMethods.Select)
            {
                subquery = select.Arguments[0];
            }

            if (subquery is MethodCallExpression { Method.IsGenericMethod: true } asQueryable
                && asQueryable.Method.GetGenericMethodDefinition() == QueryableMethods.AsQueryable)
            {
                subquery = asQueryable.Arguments[0];
            }

            if (subquery is not JsonQueryExpression jsonQueryExpression)
            {
                result = null;
                return false;
            }

            result = CreateJsonNullComparison(nodeType, jsonQueryExpression);
            return true;
        }

        bool TryRewriteEntityEquality([NotNullWhen(true)] out SqlExpression? result)
        {
            var leftReference = left as StructuralTypeReferenceExpression;
            var rightReference = right as StructuralTypeReferenceExpression;

            if (left is SqlConstantExpression { Value: null }
                || right is SqlConstantExpression { Value: null })
            {
                var nonNullEntityReference = (left is SqlConstantExpression { Value: null } ? rightReference : leftReference)!;
                var nullComparedEntityType = (IEntityType)nonNullEntityReference.StructuralType;

                SqlExpression? jsonDocument = nonNullEntityReference switch
                {
                    { Parameter.ValueBufferExpression: JsonQueryExpression jsonQueryExpression } => JsonDocument(jsonQueryExpression),

                    // An owned JSON entity on the row of a single-result subquery (see TryBindMember)
                    { Subquery: { } subquery } when GetSubqueryProjection(subquery) is JsonQueryExpression
                        => BindOverSubquery(subquery, (projection, _) => JsonDocument((JsonQueryExpression)projection)),

                    _ => null
                };

                if (jsonDocument != null)
                {
                    result = CreateJsonNullComparison(nodeType, jsonDocument);

                    return true;
                }

                var nullComparedEntityTypePrimaryKeyProperties = nullComparedEntityType.FindPrimaryKey()?.Properties;
                if (nullComparedEntityTypePrimaryKeyProperties == null)
                {
                    throw new InvalidOperationException(
                        CoreStrings.EntityEqualityOnKeylessEntityNotSupported(
                            nodeType == ExpressionType.Equal
                                ? equalsMethod ? nameof(Equals) : "=="
                                : equalsMethod
                                    ? "!" + nameof(Equals)
                                    : "!=",
                            nullComparedEntityType.DisplayName()));
                }

                if (nullComparedEntityType.GetRootType() == nullComparedEntityType
                    && nullComparedEntityType.GetMappingStrategy() != RelationalAnnotationNames.TpcMappingStrategy)
                {
                    // Scope to actually-projected tables when known (entity-splitting).
                    var tableMap = (nonNullEntityReference.Parameter?.ValueBufferExpression as StructuralTypeProjectionExpression)
                        ?.TableMap;
                    var table = nullComparedEntityType.GetProjectedQueryMappings(tableMap) switch
                    {
                        [var singleMapping] => singleMapping.Table,

                        // For entity splitting we get multiple table mappings, but can simply choose the principal table.
                        var multipleMappings when multipleMappings.SingleOrDefault(m => m.IsSplitEntityTypePrincipal is true)
                                is { Table: var principalSplitTable }
                            => principalSplitTable,

                        _ => null
                    };

                    if (table?.IsOptional(nullComparedEntityType) is true)
                    {
                        Expression? condition = null;
                        // Optional dependent sharing table
                        var requiredNonPkProperties = nullComparedEntityType.GetRequiredNonPkProperties();
                        if (requiredNonPkProperties.Count > 0)
                        {
                            condition = requiredNonPkProperties.Select(CreatePropertyNullComparison)
                                .Aggregate((l, r) => nodeType == ExpressionType.Equal ? Expression.OrElse(l, r) : Expression.AndAlso(l, r));
                        }

                        var allNonPrincipalSharedNonPkProperties = nullComparedEntityType.GetNonPrincipalSharedNonPkProperties(table);
                        // We don't need condition for nullable property if there exist at least one required property which is non shared.
                        if (allNonPrincipalSharedNonPkProperties.Count != 0
                            && allNonPrincipalSharedNonPkProperties.All(p => p.IsNullable()))
                        {
                            // if we don't have any required properties to properly check the nullability,
                            // we rely on optional ones (somewhat unreliably)
                            // - if entity is to be null, all the properties must be null
                            // - if the entity is to be not null, at least one property must be not null
                            var optionalPropertiesCondition = allNonPrincipalSharedNonPkProperties
                                .Select(CreatePropertyNullComparison)
                                .Aggregate((l, r) => nodeType == ExpressionType.Equal ? Expression.AndAlso(l, r) : Expression.OrElse(l, r));

                            condition = condition == null
                                ? optionalPropertiesCondition
                                : nodeType == ExpressionType.Equal
                                    ? Expression.OrElse(condition, optionalPropertiesCondition)
                                    : Expression.AndAlso(condition, optionalPropertiesCondition);
                        }

                        if (condition != null)
                        {
                            result = (SqlExpression)Visit(condition);
                            return true;
                        }

                        result = null;
                        return false;

                        Expression CreatePropertyNullComparison(IPropertyBase property)
                            => property is IComplexProperty { IsCollection: true } complexCollection
                                && nonNullEntityReference.Subquery is { } subquery
                                    // A complex collection can't be bound over a subquery (see TryBindMember), but a collection
                                    // identifying the entity is mapped to JSON, and its document is null exactly when it is
                                    ? CreateJsonNullComparison(
                                        nodeType,
                                        BindOverSubquery(
                                            subquery,
                                            (projection, _) => JsonDocument(
                                                BindJsonComplexProperty((StructuralTypeProjectionExpression)projection, complexCollection))))
                                    : Infrastructure.ExpressionExtensions.CreateEqualsExpression(
                                        CreatePropertyAccessExpression(nonNullEntityReference, property),
                                        Expression.Constant(null, property.ClrType.MakeNullable()),
                                        nodeType != ExpressionType.Equal);
                    }
                }

                result = (SqlExpression)Visit(
                    nullComparedEntityTypePrimaryKeyProperties.Select(p => Infrastructure.ExpressionExtensions.CreateEqualsExpression(
                            CreateKeyPropertyAccessExpression(nonNullEntityReference, p),
                            Expression.Constant(null, p.ClrType.MakeNullable()),
                            nodeType != ExpressionType.Equal))
                        .Aggregate((l, r) => nodeType == ExpressionType.Equal ? Expression.OrElse(l, r) : Expression.AndAlso(l, r)));

                return true;
            }

            var leftEntityType = leftReference?.StructuralType as IEntityType;
            var rightEntityType = rightReference?.StructuralType as IEntityType;
            var entityType = leftEntityType ?? rightEntityType;

            Check.DebugAssert(entityType != null, "We checked that at least one side is an entity type before calling this function");

            if (leftEntityType != null
                && rightEntityType != null
                && leftEntityType.GetRootType() != rightEntityType.GetRootType())
            {
                result = _sqlExpressionFactory.Constant(false);
                return true;
            }

            var primaryKeyProperties = entityType.FindPrimaryKey()?.Properties;
            if (primaryKeyProperties == null)
            {
                throw new InvalidOperationException(
                    CoreStrings.EntityEqualityOnKeylessEntityNotSupported(
                        nodeType == ExpressionType.Equal
                            ? equalsMethod ? nameof(object.Equals) : "=="
                            : equalsMethod
                                ? "!" + nameof(object.Equals)
                                : "!=",
                        entityType.DisplayName()));
            }

            if (primaryKeyProperties.Count > 1
                && (leftReference?.Subquery != null
                    || rightReference?.Subquery != null))
            {
                throw new InvalidOperationException(
                    CoreStrings.EntityEqualityOnCompositeKeyEntitySubqueryNotSupported(
                        nodeType == ExpressionType.Equal
                            ? equalsMethod ? nameof(object.Equals) : "=="
                            : equalsMethod
                                ? "!" + nameof(object.Equals)
                                : "!=",
                        entityType.DisplayName()));
            }

            result = (SqlExpression)Visit(
                primaryKeyProperties.Select(p => Infrastructure.ExpressionExtensions.CreateEqualsExpression(
                        CreateKeyPropertyAccessExpression(left, p),
                        CreateKeyPropertyAccessExpression(right, p),
                        nodeType != ExpressionType.Equal))
                    .Aggregate((l, r) => nodeType == ExpressionType.Equal
                        ? Expression.AndAlso(l, r)
                        : Expression.OrElse(l, r)));

            return true;
        }

        bool TryRewriteComplexTypeEquality(bool collection, [NotNullWhen(true)] out SqlExpression? result)
        {
            // A JSON complex type on the row of a single-result subquery compared to null (e.g. a required JSON complex property
            // identifying an optional owned entity compared to null): its document is null exactly when it is, so check the document
            // in a copy of the subquery, as for an owned JSON entity, rather than comparing its properties.
            if ((left, right) switch
                {
                    (StructuralTypeReferenceExpression { Subquery: { } s }, SqlConstantExpression { Value: null }) => s,
                    (SqlConstantExpression { Value: null }, StructuralTypeReferenceExpression { Subquery: { } s }) => s,
                    _ => null
                } is { } nullComparedSubquery
                && GetSubqueryProjection(nullComparedSubquery) is JsonQueryExpression)
            {
                var jsonDocument = BindOverSubquery(
                    nullComparedSubquery, (projection, _) => JsonDocument((JsonQueryExpression)projection));
                result = CreateJsonNullComparison(nodeType, jsonDocument);

                return true;
            }

            var leftComplexType = left switch
            {
                StructuralTypeReferenceExpression { StructuralType: IComplexType type } reference
                    => reference.Subquery is null
                        ? type
                        // If a complex type is the result of a subquery, then comparing its columns would mean duplicating the subquery,
                        // which would be potentially very inefficient.
                        // TODO: Enable this by extracting the subquery out to a common table expressions (WITH), #31237
                        : throw new InvalidOperationException(RelationalStrings.SubqueryOverComplexTypesNotSupported(type.DisplayName())),

                CollectionResultExpression { StructuralProperty: IComplexProperty { ComplexType: var t } } => t,

                _ => null
            };

            var rightComplexType = right switch
            {
                StructuralTypeReferenceExpression { StructuralType: IComplexType type } reference
                    => reference.Subquery is null
                        ? type
                        // See above
                        : throw new InvalidOperationException(RelationalStrings.SubqueryOverComplexTypesNotSupported(type.DisplayName())),

                CollectionResultExpression { StructuralProperty: IComplexProperty { ComplexType: var t } } => t,

                _ => null
            };

            if (leftComplexType is not null
                && rightComplexType is not null
                && leftComplexType.ClrType != rightComplexType.ClrType)
            {
                // Currently only support comparing complex types of the same CLR type.
                // We could allow any case where the complex types have the same properties (some may be shadow).
                result = null;
                return false;
            }

            // Generate an expression that compares each property on the left to the same property on the right; this needs to recursively
            // include all properties in nested complex types.
            var boolTypeMapping = Dependencies.TypeMappingSource.FindMapping(typeof(bool))!;
            SqlExpression? comparisons = null;

            if (!TryGenerateComparisons(leftComplexType, rightComplexType, left, right, ref comparisons, out _))
            {
                result = null;
                return false;
            }

            result = comparisons;
            return true;

            // For table splitting, we simply go over all properties and generate an equality for each one; we recurse
            // into complex properties to generate a flattened list of comparisons.
            // The moment we reach a a complex property that's mapped to JSON, we stop and generate a single comparison
            // for the whole complex type.
            bool TryGenerateComparisons(
                IComplexType? leftComplexType,
                IComplexType? rightComplexType,
                Expression left,
                Expression right,
                [NotNullWhen(true)] ref SqlExpression? comparisons,
                out bool exitImmediately)
            {
                exitImmediately = false;

                var firstComplexType = leftComplexType ?? rightComplexType!;
                var secondComplexType = leftComplexType is null ? null : rightComplexType;

                if (firstComplexType.IsMappedToJson())
                {
                    if (secondComplexType?.IsMappedToJson() is false)
                    {
                        throw new InvalidOperationException(
                            RelationalStrings.CannotCompareJsonComplexTypeToNonJson(firstComplexType, secondComplexType));
                    }

                    // The fact that a type is mapped to JSON doesn't necessary mean that we simply compare its JSON column/value:
                    // a JSON *collection* may have been converted to a relational representation via e.g. OPENJSON, at which point
                    // it behaves just like a table-splitting complex type, where we have to compare column-by-column.
                    // TryProcessJson() attempts to extract a single JSON column/value from both sides: if we succeed, we just compare
                    // both sides. Otherwise, we flow down to the column-by-column flow.
                    if (TryProcessJson(left, out var leftScalar) && TryProcessJson(right, out var rightScalar))
                    {
                        var comparison = _sqlExpressionFactory.MakeBinary(nodeType, leftScalar, rightScalar, boolTypeMapping)!;

                        // A single JSON-mapped complex type requires only a single comparison for the JSON value/column on each side;
                        // but the JSON-mapped complex type may be nested inside a non-JSON (table-split) complex type, in which
                        // case this is just one comparison in several.
                        comparisons = comparisons is null
                            ? comparison
                            : nodeType == ExpressionType.Equal
                                ? _sqlExpressionFactory.AndAlso(comparisons, comparison)
                                : _sqlExpressionFactory.OrElse(comparisons, comparison);

                        return true;
                    }

                    bool TryProcessJson(Expression expression, [NotNullWhen(true)] out SqlExpression? result)
                    {
                        switch (expression)
                        {
                            // When a non-collection JSON column - or a nested complex property within a JSON column - is compared,
                            // we get a StructuralTypeReferenceExpression over a JsonQueryExpression. Convert this to a
                            // JsonScalarExpression, which is our current representation for a complex JSON in the SQL tree
                            // (as opposed to in the shaper) - see #36392.
                            case StructuralTypeReferenceExpression { Parameter.ValueBufferExpression: JsonQueryExpression jsonQuery }:
                                result = new JsonScalarExpression(
                                    jsonQuery.JsonColumn,
                                    jsonQuery.Path,
                                    jsonQuery.Type.UnwrapNullableType(),
                                    jsonQuery.JsonColumn.TypeMapping,
                                    jsonQuery.IsNullable);
                                return true;

                            // As above, but for a complex JSON collection
                            case CollectionResultExpression { QueryExpression: JsonQueryExpression jsonQuery }:
                                result = new JsonScalarExpression(
                                    jsonQuery.JsonColumn,
                                    jsonQuery.Path,
                                    jsonQuery.Type.UnwrapNullableType(),
                                    jsonQuery.JsonColumn.TypeMapping,
                                    jsonQuery.IsNullable);
                                return true;

                            // When an object is instantiated inline (e.g. Where(c => c.ShippingAddress == new Address { ... })), we get a SqlConstantExpression
                            // with the .NET instance. Serialize it to JSON and replace the constant (note that the type mapping will be inferred from the
                            // JSON column on other side above - important for e.g. nvarchar vs. json columns)
                            case SqlConstantExpression constant:
                                result = new SqlConstantExpression(
                                    RelationalJsonUtilities.SerializeComplexTypeToJson(
                                        firstComplexType, constant.Value, collection,
                                        ((RelationalQueryCompilationContext)_queryCompilationContext).Context),
                                    typeof(string),
                                    constant.IsSensitive,
                                    typeMapping: null);
                                return true;

                            case SqlParameterExpression parameter:
                                result = (SqlParameterExpression)Visit(
                                    _queryCompilationContext.RegisterRuntimeParameter(
                                        $"{RuntimeParameterPrefix}{parameter.Name}",
                                        Expression.Lambda(
                                            Expression.Call(
                                                RelationalJsonUtilities.SerializeComplexTypeToJsonMethod,
                                                Expression.Constant(firstComplexType),
                                                Expression.MakeIndex(
                                                    Expression.Property(
                                                        QueryCompilationContext.QueryContextParameter, nameof(QueryContext.Parameters)),
                                                    indexer: typeof(Dictionary<string, object>).GetProperty("Item", [typeof(string)]),
                                                    [Expression.Constant(parameter.Name, typeof(string))]),
                                                Expression.Constant(collection),
                                                Expression.Property(QueryCompilationContext.QueryContextParameter, nameof(QueryContext.Context))),
                                            QueryCompilationContext.QueryContextParameter)));
                                return true;

                            case ParameterBasedComplexPropertyChainExpression chainExpression:
                            {
                                var lastComplexProperty = chainExpression.ComplexPropertyChain.Last();
                                var extractComplexPropertyClrType = Expression.Call(
                                    ParameterValueExtractorMethod.MakeGenericMethod(lastComplexProperty.ClrType.MakeNullable()),
                                    QueryCompilationContext.QueryContextParameter,
                                    Expression.Constant(chainExpression.ParameterExpression.Name, typeof(string)),
                                    Expression.Constant(chainExpression.ComplexPropertyChain, typeof(List<IComplexProperty>)),
                                    Expression.Constant(null, typeof(IProperty)));

                                var lambda =
                                    Expression.Lambda(
                                        Expression.Call(
                                            RelationalJsonUtilities.SerializeComplexTypeToJsonMethod,
                                            Expression.Constant(lastComplexProperty.ComplexType),
                                            extractComplexPropertyClrType,
                                            Expression.Constant(lastComplexProperty.IsCollection),
                                            Expression.Property(QueryCompilationContext.QueryContextParameter, nameof(QueryContext.Context))),
                                        QueryCompilationContext.QueryContextParameter);

                                var parameterNameBuilder = new StringBuilder(RuntimeParameterPrefix)
                                    .Append(chainExpression.ParameterExpression.Name);

                                foreach (var complexProperty in chainExpression.ComplexPropertyChain)
                                {
                                    parameterNameBuilder.Append('_').Append(complexProperty.Name);
                                }

                                result = (SqlParameterExpression)Visit(
                                    _queryCompilationContext.RegisterRuntimeParameter(parameterNameBuilder.ToString(), lambda));

                                return true;
                            }

                            default:
                                result = null;
                                return false;
                        }

                        ;
                    }
                }

                // We handled JSON column comparison above.
                // From here we handle table splitting and JSON types that have been converted to a relational table representation via
                // e.g. OPENJSON.
                // Note that scalar property binding doesn't actually bind or care about the property; we just bind properties from the
                // first complex type on the second expression, which, if it's a column, has a different complex type.
                foreach (var property in firstComplexType.GetProperties())
                {
                    if (!TryTranslatePropertyAccess(left, property, out var leftTranslation)
                        || !TryTranslatePropertyAccess(right, property, out var rightTranslation))
                    {
                        return false;
                    }

                    var comparison = _sqlExpressionFactory.MakeBinary(nodeType, leftTranslation, rightTranslation, boolTypeMapping)!;

                    // If we have a required property and one of the sides is a constant null,
                    // we can use just that property and skip comparing the rest of properties.
                    if (!property.IsNullable
                        && (leftTranslation is SqlConstantExpression { Value: null }
                            || rightTranslation is SqlConstantExpression { Value: null }))
                    {
                        comparisons = comparison;
                        exitImmediately = true;
                        return true;
                    }

                    comparisons = comparisons is null
                        ? comparison
                        : nodeType == ExpressionType.Equal
                            ? _sqlExpressionFactory.AndAlso(comparisons, comparison)
                            : _sqlExpressionFactory.OrElse(comparisons, comparison);
                }

                foreach (var firstComplexProperty in firstComplexType.GetComplexProperties())
                {
                    Expression nestedLeft, nestedRight;
                    IComplexType? nestedLeftType = null, nestedRightType = null;

                    switch (left, right)
                    {
                        case (StructuralTypeReferenceExpression leftReference, not StructuralTypeReferenceExpression):
                            nestedLeft = BindComplexProperty(leftReference, firstComplexProperty);
                            nestedLeftType = firstComplexProperty.ComplexType;
                            nestedRight = CreateComplexPropertyAccessExpression(right, firstComplexProperty);
                            break;

                        case (not StructuralTypeReferenceExpression, StructuralTypeReferenceExpression rightReference):
                            nestedLeft = CreateComplexPropertyAccessExpression(left, firstComplexProperty);
                            nestedRight = BindComplexProperty(rightReference, firstComplexProperty);
                            nestedRightType = firstComplexProperty.ComplexType;
                            break;

                        case (StructuralTypeReferenceExpression leftReference, StructuralTypeReferenceExpression rightReference):
                            nestedLeft = BindComplexProperty(leftReference, firstComplexProperty);
                            nestedLeftType = firstComplexProperty.ComplexType;

                            // Find the corresponding property on the right-side complex type (which is different than the left-side complex type,
                            // despite the two having the same CLR type, e.g. compare ShippingAddress to BillingAddress)
                            var rightComplexProperty = secondComplexType!.FindComplexProperty(firstComplexProperty.Name)
                                ?? throw new InvalidOperationException(
                                    RelationalStrings.IncompatibleComplexTypesInComparison(
                                        firstComplexType.DisplayName(), secondComplexType.DisplayName(), firstComplexProperty.Name));
                            nestedRight = BindComplexProperty(rightReference, rightComplexProperty);
                            nestedRightType = rightComplexProperty.ComplexType;
                            break;

                        default:
                            throw new UnreachableException();
                    }

                    if (!TryGenerateComparisons(
                            nestedLeftType, nestedRightType, nestedLeft, nestedRight, ref comparisons, out exitImmediately))
                    {
                        return false;
                    }

                    if (exitImmediately)
                    {
                        return true;
                    }
                }

                return comparisons is not null;
            }
        }
    }

    // A JSON complex property is bound to a shaper of its JSON query, or for a collection, to a collection result of it
    private static JsonQueryExpression BindJsonComplexProperty(
        StructuralTypeProjectionExpression projection,
        IComplexProperty complexProperty)
        => projection.BindComplexProperty(complexProperty) switch
        {
            StructuralTypeShaperExpression { ValueBufferExpression: JsonQueryExpression jsonQuery } => jsonQuery,
            CollectionResultExpression { QueryExpression: JsonQueryExpression jsonQuery } => jsonQuery,
            _ => throw new UnreachableException()
        };

    // The JSON document of an owned JSON entity or a JSON complex type, which is null exactly when the entity or complex type is
    private static JsonScalarExpression JsonDocument(JsonQueryExpression jsonQueryExpression)
        => new(
            jsonQueryExpression.JsonColumn,
            jsonQueryExpression.Path,
            jsonQueryExpression.JsonColumn.Type,
            jsonQueryExpression.JsonColumn.TypeMapping!,
            jsonQueryExpression.IsNullable);

    private bool TryTranslatePropertyAccess(Expression target, IProperty property, [NotNullWhen(true)] out SqlExpression? translation)
    {
        var expression = CreatePropertyAccessExpression(target, property);

        if (property.GetTypeMapping() is RelationalTypeMapping relationalTypeMapping)
        {
            translation = Translate(expression, applyDefaultTypeMapping: false);
            translation = _sqlExpressionFactory.ApplyTypeMapping(translation, relationalTypeMapping);
        }
        else
        {
            translation = Translate(expression);
        }

        return translation is not null;
    }

    private Expression CreatePropertyAccessExpression(Expression target, IPropertyBase property)
    {
        switch (target)
        {
            // TODO: Cleanup, why do we need both SqlConstantExpression and ConstantExpression
            case SqlConstantExpression sqlConstantExpression:
                return Expression.Constant(
                    sqlConstantExpression.Value is null
                        ? null
                        : property.GetGetter().GetClrValue(sqlConstantExpression.Value),
                    property.ClrType.MakeNullable());

            case ConstantExpression sqlConstantExpression:
                return Expression.Constant(
                    sqlConstantExpression.Value is null
                        ? null
                        : property.GetGetter().GetClrValue(sqlConstantExpression.Value),
                    property.ClrType.MakeNullable());

            case SqlParameterExpression sqlParameterExpression:
            {
                var lambda = Expression.Lambda(
                    Expression.Call(
                        ParameterValueExtractorMethod.MakeGenericMethod(property.ClrType.MakeNullable()),
                        QueryCompilationContext.QueryContextParameter,
                        Expression.Constant(sqlParameterExpression.Name, typeof(string)),
                        Expression.Constant(null, typeof(List<IComplexProperty>)),
                        Expression.Constant(property, typeof(IProperty))),
                    QueryCompilationContext.QueryContextParameter);

                var newParameterName =
                    $"{RuntimeParameterPrefix}{sqlParameterExpression.Name}_{property.Name}";

                return _queryCompilationContext.RegisterRuntimeParameter(
                    $"{RuntimeParameterPrefix}{sqlParameterExpression.Name}_{property.Name}", lambda);
            }

            case ParameterBasedComplexPropertyChainExpression chainExpression:
            {
                var lambda = Expression.Lambda(
                    Expression.Call(
                        ParameterValueExtractorMethod.MakeGenericMethod(property.ClrType.MakeNullable()),
                        QueryCompilationContext.QueryContextParameter,
                        Expression.Constant(chainExpression.ParameterExpression.Name, typeof(string)),
                        Expression.Constant(chainExpression.ComplexPropertyChain, typeof(List<IComplexProperty>)),
                        Expression.Constant(property, typeof(IProperty))),
                    QueryCompilationContext.QueryContextParameter);

                var parameterNameBuilder = new StringBuilder(RuntimeParameterPrefix)
                    .Append(chainExpression.ParameterExpression.Name)
                    .Append('_');

                foreach (var complexProperty in chainExpression.ComplexPropertyChain)
                {
                    parameterNameBuilder.Append(complexProperty.Name).Append('_');
                }

                parameterNameBuilder.Append(property.Name);

                return _queryCompilationContext.RegisterRuntimeParameter(parameterNameBuilder.ToString(), lambda);
            }

            case MemberInitExpression memberInitExpression
                when memberInitExpression.Bindings.SingleOrDefault(mb => mb.Member.Name == property.Name) is MemberAssignment
                    memberAssignment:
                return memberAssignment.Expression;

            default:
                return target.CreateEFPropertyExpression(property);
        }
    }

    // Key properties can be declared on complex types, so access them through the complex property chain
    private Expression CreateKeyPropertyAccessExpression(Expression target, IProperty property)
        => CreatePropertyAccessExpression(
            property.DeclaringType is IComplexType complexType ? CreateComplexTypeAccessExpression(target, complexType) : target,
            property);

    private static Expression CreateComplexTypeAccessExpression(Expression target, IComplexType complexType)
    {
        var declaringTarget = complexType.ComplexProperty.DeclaringType is IComplexType declaringComplexType
            ? CreateComplexTypeAccessExpression(target, declaringComplexType)
            : target;

        // A query-side target stays an EF.Property chain at every level, to be bound when the access is visited
        return target is StructuralTypeReferenceExpression
            ? declaringTarget.CreateEFPropertyExpression(complexType.ComplexProperty)
            : CreateComplexPropertyAccessExpression(declaringTarget, complexType.ComplexProperty);
    }

    private static Expression CreateComplexPropertyAccessExpression(Expression target, IComplexProperty complexProperty)
        => target switch
        {
            SqlConstantExpression constant => Expression.Constant(
                constant.Value is null ? null : complexProperty.GetGetter().GetClrValue(constant.Value),
                complexProperty.ClrType.MakeNullable()),

            ConstantExpression constant => Expression.Constant(
                constant.Value is null ? null : complexProperty.GetGetter().GetClrValue(constant.Value),
                complexProperty.ClrType.MakeNullable()),

            SqlParameterExpression sqlParameterExpression
                => new ParameterBasedComplexPropertyChainExpression(sqlParameterExpression, [complexProperty]),

            ParameterBasedComplexPropertyChainExpression chainExpression
                => new ParameterBasedComplexPropertyChainExpression(
                    chainExpression.ParameterExpression, [.. chainExpression.ComplexPropertyChain, complexProperty]),

            MemberInitExpression memberInitExpression
                when memberInitExpression.Bindings.SingleOrDefault(mb => mb.Member.Name == complexProperty.Name) is MemberAssignment
                    memberAssignment
                => memberAssignment.Expression,

            // For non-constant/parameter complex property accesses, BindComplexProperty is called instead of this method
            // TODO: possibly refactor, folding this method into BindComplexProperty to have it handle the constant/parameter cases as well
            // (but consider the non-complex property case as well)
            _ => throw new UnreachableException()
        };

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public static T? ParameterValueExtractor<T>(
        QueryContext context,
        string baseParameterName,
        List<IComplexProperty>? complexPropertyChain,
        IProperty? property)
    {
        var baseValue = context.Parameters[baseParameterName];

        if (complexPropertyChain is not null)
        {
            foreach (var complexProperty in complexPropertyChain)
            {
                if (baseValue is null)
                {
                    break;
                }

                baseValue = complexProperty.GetGetter().GetClrValue(baseValue);
            }
        }

        return baseValue == null
            ? (T?)(object?)null
            : property is null
                ? (T?)baseValue
                : (T?)property.GetGetter().GetClrValue(baseValue);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public static List<TProperty?>? ParameterListValueExtractor<TEntity, TProperty>(
        QueryContext context,
        string baseParameterName,
        IProperty property)
    {
        if (context.Parameters[baseParameterName] is not IEnumerable<TEntity> baseListParameter)
        {
            return null;
        }

        var getter = property.GetGetter();
        return baseListParameter
            .Select(e => (TProperty?)(e != null ? getter.GetClrValueUsingContainingEntity(e) : null))
            .ToList();
    }

    private sealed class ParameterBasedComplexPropertyChainExpression(
        SqlParameterExpression parameterExpression,
        List<IComplexProperty> complexPropertyChain)
        : Expression
    {
        public SqlParameterExpression ParameterExpression { get; } = parameterExpression;
        public List<IComplexProperty> ComplexPropertyChain { get; } = complexPropertyChain;
    }
}
