// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using Microsoft.EntityFrameworkCore.Query.Internal;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace Microsoft.EntityFrameworkCore.Query;

/// <summary>
///     <para>
///         A class that translates expressions to corresponding SQL representation.
///     </para>
///     <para>
///         This type is typically used by database providers (and other extensions). It is generally
///         not used in application code.
///     </para>
/// </summary>
public partial class RelationalSqlTranslatingExpressionVisitor : ExpressionVisitor
{
    private const string RuntimeParameterPrefix = "entity_equality_";

    private static readonly List<MethodInfo> SingleResultMethodInfos =
    [
        QueryableMethods.FirstWithPredicate,
        QueryableMethods.FirstWithoutPredicate,
        QueryableMethods.FirstOrDefaultWithPredicate,
        QueryableMethods.FirstOrDefaultWithoutPredicate,
        QueryableMethods.SingleWithPredicate,
        QueryableMethods.SingleWithoutPredicate,
        QueryableMethods.SingleOrDefaultWithPredicate,
        QueryableMethods.SingleOrDefaultWithoutPredicate,
        QueryableMethods.LastWithPredicate,
        QueryableMethods.LastWithoutPredicate,
        QueryableMethods.LastOrDefaultWithPredicate,
        QueryableMethods.LastOrDefaultWithoutPredicate,
        QueryableMethods.ElementAt,
        QueryableMethods.ElementAtOrDefault
    ];

    private static readonly MethodInfo StringEqualsWithStringComparison
        = typeof(string).GetRuntimeMethod(nameof(string.Equals), [typeof(string), typeof(StringComparison)])!;

    private static readonly MethodInfo StringEqualsWithStringComparisonStatic
        = typeof(string).GetRuntimeMethod(nameof(string.Equals), [typeof(string), typeof(string), typeof(StringComparison)])!;

    private static readonly MethodInfo GetTypeMethodInfo = typeof(object).GetTypeInfo().GetDeclaredMethod(nameof(GetType))!;

    private readonly QueryCompilationContext _queryCompilationContext;
    private readonly IModel _model;
    private readonly ISqlExpressionFactory _sqlExpressionFactory;
    private readonly QueryableMethodTranslatingExpressionVisitor _queryableMethodTranslatingExpressionVisitor;
    private readonly RelationalQueryableMethodTranslatingExpressionVisitor? _relationalQueryableTranslator;

    // The queries the SQL being translated may end up in, outermost first; see RelationalQueryCompilationContext.TranslationScopes.
    private readonly List<SelectExpression?> _translationScopes;

    // The scope a caller of the scoped overloads passes on to the public virtual entry point they dispatch through.
    private SelectExpression? _pendingTranslationScope;

    private bool _throwForNotTranslatedEfProperty;

    /// <summary>
    ///     Creates a new instance of the <see cref="RelationalSqlTranslatingExpressionVisitor" /> class.
    /// </summary>
    /// <param name="dependencies">Parameter object containing dependencies for this class.</param>
    /// <param name="queryCompilationContext">The query compilation context object to use.</param>
    /// <param name="queryableMethodTranslatingExpressionVisitor">A parent queryable method translating expression visitor to translate subquery.</param>
    public RelationalSqlTranslatingExpressionVisitor(
        RelationalSqlTranslatingExpressionVisitorDependencies dependencies,
        QueryCompilationContext queryCompilationContext,
        QueryableMethodTranslatingExpressionVisitor queryableMethodTranslatingExpressionVisitor)
    {
        Dependencies = dependencies;
        _sqlExpressionFactory = dependencies.SqlExpressionFactory;
        _queryCompilationContext = queryCompilationContext;
        _model = queryCompilationContext.Model;
        _queryableMethodTranslatingExpressionVisitor = queryableMethodTranslatingExpressionVisitor;
        _relationalQueryableTranslator =
            queryableMethodTranslatingExpressionVisitor as RelationalQueryableMethodTranslatingExpressionVisitor;
        _translationScopes = (queryCompilationContext as RelationalQueryCompilationContext)?.TranslationScopes ?? [];
        _throwForNotTranslatedEfProperty = true;
    }

    /// <summary>
    ///     Detailed information about errors encountered during translation.
    /// </summary>
    public virtual string? TranslationErrorDetails { get; private set; }

    /// <summary>
    ///     Adds detailed information about error encountered during translation.
    /// </summary>
    /// <param name="details">Detailed information about error encountered during translation.</param>
    protected virtual void AddTranslationErrorDetails(string details)
    {
        if (TranslationErrorDetails == null)
        {
            TranslationErrorDetails = details;
        }
        else
        {
            TranslationErrorDetails += Environment.NewLine + details;
        }
    }

    /// <summary>
    ///     Relational provider-specific dependencies for this service.
    /// </summary>
    protected virtual RelationalSqlTranslatingExpressionVisitorDependencies Dependencies { get; }

    /// <summary>
    ///     Translates an expression to an equivalent SQL representation.
    /// </summary>
    /// <param name="expression">An expression to translate.</param>
    /// <param name="applyDefaultTypeMapping">
    ///     Whether to apply the default type mapping on the top-most element if it has none. Defaults to <see langword="true" />.
    /// </param>
    /// <returns>A SQL translation of the given expression.</returns>
    public virtual SqlExpression? Translate(Expression expression, bool applyDefaultTypeMapping = true)
    {
        TranslationErrorDetails = null;

        PushTranslationScope(TakePendingTranslationScope());
        try
        {
            return TranslateInternal(expression, applyDefaultTypeMapping) as SqlExpression;
        }
        finally
        {
            PopTranslationScope();
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    /// <remarks>
    ///     Translates an expression whose SQL will be placed into <paramref name="scope" />, or into a query the caller doesn't
    ///     know when it is <see langword="null" />, in which case no aggregate over an enclosing grouping is folded into it.
    ///     Dispatches through <see cref="Translate(Expression, bool)" />, so that a provider override of it still runs.
    /// </remarks>
    [EntityFrameworkInternal]
    public virtual SqlExpression? Translate(Expression expression, SelectExpression? scope, bool applyDefaultTypeMapping = true)
    {
        _pendingTranslationScope = scope;
        try
        {
            return Translate(expression, applyDefaultTypeMapping);
        }
        finally
        {
            _pendingTranslationScope = null;
        }
    }

    // Taken by the first public entry point to run, so that nothing it translates in turn, nor a later unscoped call, sees the scope.
    private SelectExpression? TakePendingTranslationScope()
    {
        var scope = _pendingTranslationScope;
        _pendingTranslationScope = null;

        return scope;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    /// <remarks>
    ///     Records that SQL translated until the matching <see cref="PopTranslationScope" /> is placed into
    ///     <paramref name="scope" />, or into a query the caller doesn't know when it is <see langword="null" />.
    /// </remarks>
    [EntityFrameworkInternal]
    public virtual void PushTranslationScope(SelectExpression? scope)
        => _translationScopes.Add(scope);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public virtual void PopTranslationScope()
        => _translationScopes.RemoveAt(_translationScopes.Count - 1);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public virtual Expression? TranslateProjection(Expression expression, bool applyDefaultTypeMapping = true)
    {
        var scope = TakePendingTranslationScope();
        TranslationErrorDetails = null;

        // Primitive collections are required to be arrays, constructable from List<T> or castable to IList<T>
        if (expression is QueryParameterExpression { Type: { IsGenericType: true, IsArray: false } type }
            && type.TryGetElementType(typeof(IEnumerable<>)) is { } elementType
            && !type.IsAssignableFrom(typeof(List<>).MakeGenericType(elementType))
            && !typeof(IList<>).MakeGenericType(elementType).IsAssignableFrom(type))
        {
            return null;
        }

        Expression? translation;
        PushTranslationScope(scope);
        try
        {
            translation = TranslateInternal(expression, applyDefaultTypeMapping);
        }
        finally
        {
            PopTranslationScope();
        }

        return translation switch
        {
            // This is the case of a structural type getting projected out via Select (possibly also an owned entity one day, if we stop
            // expanding them in pre-visitation)
            StructuralTypeReferenceExpression { Parameter: { } shaper }
                => shaper,

            // Complex JSON collection getting projected out via Select
            CollectionResultExpression c
                => c,

            StructuralTypeReferenceExpression { Subquery: not null }
                => null, // TODO: think about this - probably unsupported (if so, message)

            SqlExpression s => s,

            _ => null
        };
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    /// <remarks>
    ///     Translates a projection whose SQL will be placed into <paramref name="scope" />, or into a query the caller doesn't
    ///     know when it is <see langword="null" />. Dispatches through <see cref="TranslateProjection(Expression, bool)" />, so that
    ///     a provider override of it still runs.
    /// </remarks>
    [EntityFrameworkInternal]
    public virtual Expression? TranslateProjection(Expression expression, SelectExpression? scope, bool applyDefaultTypeMapping = true)
    {
        _pendingTranslationScope = scope;
        try
        {
            return TranslateProjection(expression, applyDefaultTypeMapping);
        }
        finally
        {
            _pendingTranslationScope = null;
        }
    }

    // Translates the selector, predicate or ordering of an aggregate over a grouping element: SQL that ends up in the aggregate's
    // argument, which isn't a query an aggregate over a grouping can be evaluated in. SQL doesn't allow an aggregate inside another
    // aggregate's argument, so with no known scope a nested aggregate over a grouping is refused and falls back to a subquery (#27130).
    // A property that fails to bind doesn't throw either: an owned type in its own table is left unexpanded over a grouping element
    // (see RemapLambda), and the subquery fallback can join it in.
    private Expression? TranslateAggregateArgument(Expression expression)
    {
        var throwForNotTranslatedEfProperty = _throwForNotTranslatedEfProperty;
        _throwForNotTranslatedEfProperty = false;
        PushTranslationScope(null);
        try
        {
            return TranslateInternal(expression);
        }
        finally
        {
            PopTranslationScope();
            _throwForNotTranslatedEfProperty = throwForNotTranslatedEfProperty;
        }
    }

    private Expression? TranslateInternal(Expression expression, bool applyDefaultTypeMapping = true)
    {
        var result = Visit(expression);

        if (result is SqlExpression translation)
        {
            if (translation is SqlUnaryExpression { OperatorType: ExpressionType.Convert } sqlUnaryExpression
                && sqlUnaryExpression.Type == typeof(object))
            {
                translation = sqlUnaryExpression.Operand;
            }

            if (applyDefaultTypeMapping)
            {
                translation = _sqlExpressionFactory.ApplyDefaultTypeMapping(translation);

                if (translation.TypeMapping == null)
                {
                    // The return type is not-mappable hence return null
                    return null;
                }
            }

            return translation;
        }

        return result;
    }

    /// <inheritdoc />
    protected override Expression VisitBinary(BinaryExpression node)
    {
        if (node.Left.Type == typeof(object[])
            && node is { Left: NewArrayExpression, NodeType: ExpressionType.Equal })
        {
            return Visit(ConvertObjectArrayEqualityComparison(node.Left, node.Right));
        }

        if (node.NodeType == ExpressionType.Equal
            || (node.NodeType == ExpressionType.NotEqual
                && node.Left.Type == typeof(Type)))
        {
            if (IsGetTypeMethodCall(node.Left, out var entityReference1)
                && IsTypeConstant(node.Right, out var type1))
            {
                return ProcessGetType(entityReference1!, type1!, node.NodeType == ExpressionType.Equal);
            }

            if (IsGetTypeMethodCall(node.Right, out var entityReference2)
                && IsTypeConstant(node.Left, out var type2))
            {
                return ProcessGetType(entityReference2!, type2!, node.NodeType == ExpressionType.Equal);
            }
        }

        var left = TryRemoveImplicitConvert(node.Left);
        var right = TryRemoveImplicitConvert(node.Right);

        // Remove convert-to-object nodes if both sides have them, or if the other side is null constant
        var isLeftConvertToObject = TryUnwrapConvertToObject(left, out var leftOperand);
        var isRightConvertToObject = TryUnwrapConvertToObject(right, out var rightOperand);
        if (isLeftConvertToObject && isRightConvertToObject)
        {
            left = leftOperand!;
            right = rightOperand!;
        }
        else if (isLeftConvertToObject && right.IsNullConstantExpression())
        {
            left = leftOperand!;
        }
        else if (isRightConvertToObject && left.IsNullConstantExpression())
        {
            right = rightOperand!;
        }

        if (node.NodeType is ExpressionType.Equal or ExpressionType.NotEqual
            && (left.IsNullConstantExpression() || right.IsNullConstantExpression()))
        {
            var nonNullExpression = left.IsNullConstantExpression() ? right : left;
            if (nonNullExpression is MethodCallExpression nonNullMethodCallExpression
                && nonNullMethodCallExpression.Method.DeclaringType == typeof(Queryable)
                && nonNullMethodCallExpression.Method.IsGenericMethod
                && SingleResultMethodInfos.Contains(nonNullMethodCallExpression.Method.GetGenericMethodDefinition()))
            {
                var source = nonNullMethodCallExpression.Arguments[0];
                var genericMethod = nonNullMethodCallExpression.Method.GetGenericMethodDefinition();
                if (genericMethod == QueryableMethods.FirstWithPredicate
                    || genericMethod == QueryableMethods.FirstOrDefaultWithPredicate
                    || genericMethod == QueryableMethods.SingleWithPredicate
                    || genericMethod == QueryableMethods.SingleOrDefaultWithPredicate
                    || genericMethod == QueryableMethods.LastWithPredicate
                    || genericMethod == QueryableMethods.LastOrDefaultWithPredicate)
                {
                    source = Expression.Call(
                        QueryableMethods.Where.MakeGenericMethod(source.Type.GetSequenceType()),
                        source,
                        nonNullMethodCallExpression.Arguments[1]);
                }
                else if ((genericMethod == QueryableMethods.ElementAt || genericMethod == QueryableMethods.ElementAtOrDefault)
                         && nonNullMethodCallExpression.Arguments[1] is not ConstantExpression { Value: 0 })
                {
                    source = Expression.Call(
                        QueryableMethods.Skip.MakeGenericMethod(source.Type.GetSequenceType()),
                        source,
                        nonNullMethodCallExpression.Arguments[1]);
                }

                var translatedSubquery = _queryableMethodTranslatingExpressionVisitor.TranslateSubquery(source);
                if (translatedSubquery != null)
                {
                    var projection = translatedSubquery.ShaperExpression;
                    if (projection is NewExpression
                        || RemoveConvert(projection) is StructuralTypeShaperExpression { IsNullable: false }
                        || RemoveConvert(projection) is CollectionResultExpression)
                    {
                        var anySubquery = Expression.Call(
                            QueryableMethods.AnyWithoutPredicate.MakeGenericMethod(translatedSubquery.Type.GetSequenceType()),
                            translatedSubquery);

                        return Visit(
                            node.NodeType == ExpressionType.Equal
                                ? Expression.Not(anySubquery)
                                : anySubquery);
                    }

                    static Expression RemoveConvert(Expression e)
                        => e is UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } unary
                            ? RemoveConvert(unary.Operand)
                            : e;
                }
            }
        }

        var visitedLeft = Visit(left);
        var visitedRight = Visit(right);

        if (node.NodeType is ExpressionType.Equal or ExpressionType.NotEqual
            // Visited expression could be null, We need to pass MemberInitExpression
            && TryRewriteStructuralTypeEquality(
                node.NodeType,
                visitedLeft == QueryCompilationContext.NotTranslatedExpression ? left : visitedLeft,
                visitedRight == QueryCompilationContext.NotTranslatedExpression ? right : visitedRight,
                equalsMethod: false, out var result))
        {
            return result;
        }

        var isBooleanExpression = node.Type == typeof(bool) || node.Type == typeof(bool?);
        var uncheckedNodeTypeVariant = node.NodeType switch
        {
            ExpressionType.AddChecked => ExpressionType.Add,
            ExpressionType.SubtractChecked => ExpressionType.Subtract,
            ExpressionType.MultiplyChecked => ExpressionType.Multiply,
            ExpressionType.And when isBooleanExpression => ExpressionType.AndAlso,
            ExpressionType.Or when isBooleanExpression => ExpressionType.OrElse,
            _ => node.NodeType
        };

        return TranslationFailed(node.Left, visitedLeft, out var sqlLeft) || TranslationFailed(node.Right, visitedRight, out var sqlRight) ? QueryCompilationContext.NotTranslatedExpression : uncheckedNodeTypeVariant == ExpressionType.Coalesce ? _sqlExpressionFactory.Coalesce(sqlLeft!, sqlRight!) : _sqlExpressionFactory.MakeBinary( uncheckedNodeTypeVariant, sqlLeft!, sqlRight!, typeMapping: null) ?? QueryCompilationContext.NotTranslatedExpression;

        Expression ProcessGetType(StructuralTypeReferenceExpression typeReference, Type comparisonType, bool match)
        {
            if (typeReference.StructuralType is not IEntityType entityType
                || (entityType.BaseType == null
                    && !entityType.GetDirectlyDerivedTypes().Any()))
            {
                // No hierarchy
                return _sqlExpressionFactory.Constant(typeReference.StructuralType.ClrType == comparisonType == match);
            }

            if (entityType.GetAllBaseTypes().Any(e => e.ClrType == comparisonType))
            {
                // EntitySet will never contain a type of base type
                return _sqlExpressionFactory.Constant(!match);
            }

            var derivedType = entityType.GetDerivedTypesInclusive().SingleOrDefault(et => et.ClrType == comparisonType);
            // If no derived type matches then fail the translation
            if (derivedType == null)
            {
                return QueryCompilationContext.NotTranslatedExpression;
            }

            // If the derived type is abstract type then predicate will always be false
            if (derivedType.IsAbstract())
            {
                return _sqlExpressionFactory.Constant(!match);
            }

            // Or add predicate for matching that particular type discriminator value
            var discriminatorProperty = entityType.FindDiscriminatorProperty();
            if (discriminatorProperty == null)
            {
                // TPT or TPC
                var discriminatorValue = (string)derivedType.GetDiscriminatorValue()!;
                if (typeReference.Subquery != null)
                {
                    var (subSelectExpression, projection, _) = CloneSubquery(typeReference.Subquery);

                    return CreateExists(subSelectExpression, GeneratePredicateTpt((StructuralTypeProjectionExpression)projection));
                }

                if (typeReference.Parameter != null)
                {
                    var projection = (StructuralTypeProjectionExpression)Visit(typeReference.Parameter.ValueBufferExpression);
                    return GeneratePredicateTpt(projection);
                }

                SqlExpression GeneratePredicateTpt(StructuralTypeProjectionExpression projection)
                {
                    if (projection.DiscriminatorExpression is CaseExpression caseExpression)
                    {
                        // TPT case
                        // Most root type doesn't have matching case
                        // All derived types needs to be excluded
                        var derivedTypeValues = derivedType.GetDerivedTypes().Where(e => !e.IsAbstract())
                            .Select(e => (string)e.GetDiscriminatorValue()!)
                            .ToList();
                        var predicates = new List<SqlExpression>();
                        foreach (var caseWhenClause in caseExpression.WhenClauses)
                        {
                            var value = (string)((SqlConstantExpression)caseWhenClause.Result).Value!;
                            if (value == discriminatorValue)
                            {
                                predicates.Add(caseWhenClause.Test);
                            }
                            else if (derivedTypeValues.Contains(value))
                            {
                                predicates.Add(_sqlExpressionFactory.Not(caseWhenClause.Test));
                            }
                        }

                        var result = predicates.Aggregate(_sqlExpressionFactory.AndAlso);

                        return match ? result : _sqlExpressionFactory.Not(result);
                    }

                    return match
                        ? _sqlExpressionFactory.Equal(
                            projection.DiscriminatorExpression!,
                            _sqlExpressionFactory.Constant(discriminatorValue))
                        : _sqlExpressionFactory.NotEqual(
                            projection.DiscriminatorExpression!,
                            _sqlExpressionFactory.Constant(discriminatorValue));
                }
            }
            else
            {
                var discriminatorColumn = BindProperty(typeReference, discriminatorProperty);
                return match
                    ? _sqlExpressionFactory.Equal(
                        discriminatorColumn,
                        _sqlExpressionFactory.Constant(derivedType.GetDiscriminatorValue()!))
                    : _sqlExpressionFactory.NotEqual(
                        discriminatorColumn,
                        _sqlExpressionFactory.Constant(derivedType.GetDiscriminatorValue()!));
            }

            return QueryCompilationContext.NotTranslatedExpression;
        }

        bool IsGetTypeMethodCall(Expression expression, out StructuralTypeReferenceExpression? typeReference)
        {
            typeReference = null;
            if (expression is not MethodCallExpression methodCallExpression
                || methodCallExpression.Method != GetTypeMethodInfo)
            {
                return false;
            }

            typeReference = Visit(methodCallExpression.Object) as StructuralTypeReferenceExpression;
            return typeReference != null;
        }

        static bool IsTypeConstant(Expression expression, out Type? type)
        {
            type = null;
            if (expression is not UnaryExpression
                {
                    NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked, Operand: ConstantExpression constantExpression
                })
            {
                return false;
            }

            type = constantExpression.Value as Type;
            return type != null;
        }

        static bool TryUnwrapConvertToObject(Expression expression, [NotNullWhen(true)] out Expression? operand)
        {
            if (expression is UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } convertExpression
                && expression.Type == typeof(object))
            {
                operand = convertExpression.Operand;
                return true;
            }

            operand = null;
            return false;
        }
    }

    /// <inheritdoc />
    protected override Expression VisitConditional(ConditionalExpression node)
    {
        var test = Visit(node.Test);
        var ifTrue = Visit(node.IfTrue);
        var ifFalse = Visit(node.IfFalse);

        return TranslationFailed(node.Test, test, out var sqlTest)
            || TranslationFailed(node.IfTrue, ifTrue, out var sqlIfTrue)
            || TranslationFailed(node.IfFalse, ifFalse, out var sqlIfFalse)
                ? QueryCompilationContext.NotTranslatedExpression
                : _sqlExpressionFactory.Case([new CaseWhenClause(sqlTest!, sqlIfTrue!)], sqlIfFalse);
    }

    /// <inheritdoc />
    protected override Expression VisitConstant(ConstantExpression node)
        => new SqlConstantExpression(node.Value, node.Type, typeMapping: null);

    /// <inheritdoc />
    protected override Expression VisitExtension(Expression node)
    {
        switch (node)
        {
            case StructuralTypeProjectionExpression:
            case StructuralTypeReferenceExpression:
            case SqlExpression:
            case EnumerableExpression:
            case JsonQueryExpression:
                return node;

            case QueryParameterExpression queryParameter:
                // If we're precompiling a query, nullability information about reference type parameters has been extracted by the
                // funcletizer and stored on the query compilation context; use that information when creating the SqlParameterExpression.
                if (queryParameter.IsNonNullableReferenceType)
                {
                    Check.DebugAssert(
                        _queryCompilationContext.IsPrecompiling,
                        "Parameters can only be known to has non-nullable reference types in query precompilation.");
                    return new SqlParameterExpression(
                        invariantName: queryParameter.Name,
                        name: queryParameter.Name,
                        queryParameter.Type,
                        nullable: false,
                        queryParameter.TranslationMode,
                        typeMapping: null);
                }

                return new SqlParameterExpression(
                    invariantName: queryParameter.Name,
                    name: queryParameter.Name,
                    queryParameter.Type,
                    queryParameter.Type.IsNullableType(),
                    queryParameter.TranslationMode,
                    typeMapping: null);

            case StructuralTypeShaperExpression shaper:
                return new StructuralTypeReferenceExpression(shaper);

            case ProjectionBindingExpression projectionBindingExpression:
                return Visit(
                    ((SelectExpression)projectionBindingExpression.QueryExpression)
                    .GetProjection(projectionBindingExpression));

            // This case is for a subquery embedded in a lambda, returning a scalar, e.g. Where(b => b.Posts.Count() > 0).
            // For most cases, generate a scalar subquery (WHERE (SELECT COUNT(*) FROM Posts) > 0).
            case ShapedQueryExpression { ResultCardinality: not ResultCardinality.Enumerable } shapedQueryExpression:
                var shaperExpression = shapedQueryExpression.ShaperExpression;
                ProjectionBindingExpression? mappedProjectionBindingExpression = null;

                var innerExpression = shaperExpression;
                Type? convertedType = null;
                if (shaperExpression is UnaryExpression { NodeType: ExpressionType.Convert } unaryExpression)
                {
                    convertedType = unaryExpression.Type;
                    innerExpression = unaryExpression.Operand;
                }

                // A single-result subquery whose entity has included (e.g. owned) navigations, such as the element of a grouping.
                // The includes are kept aside, so that a reference navigation accessed on the entity can be bound over the subquery
                // (see TryBindMember).
                Dictionary<INavigationBase, Expression>? includedNavigations = null;
                while (innerExpression is IncludeExpression includeExpression)
                {
                    includedNavigations ??= [];
                    includedNavigations[includeExpression.Navigation] = includeExpression.NavigationExpression;
                    innerExpression = includeExpression.EntityExpression;
                }

                if (innerExpression is StructuralTypeShaperExpression ese
                    && (convertedType == null
                        || convertedType.IsAssignableFrom(ese.Type)))
                {
                    return new StructuralTypeReferenceExpression(
                        shapedQueryExpression.UpdateShaperExpression(innerExpression), includedNavigations);
                }

                if (innerExpression is ProjectionBindingExpression pbe
                    && (convertedType == null
                        || convertedType.MakeNullable() == innerExpression.Type))
                {
                    mappedProjectionBindingExpression = pbe;
                }

                if (mappedProjectionBindingExpression == null
                    && shaperExpression is BlockExpression
                    {
                        Expressions: [BinaryExpression { NodeType: ExpressionType.Assign, Right: ProjectionBindingExpression pbe2 }, _]
                    })
                {
                    mappedProjectionBindingExpression = pbe2;
                }

                if (mappedProjectionBindingExpression == null)
                {
                    return QueryCompilationContext.NotTranslatedExpression;
                }

                var subquery = (SelectExpression)shapedQueryExpression.QueryExpression;
                var projection = subquery.GetProjection(mappedProjectionBindingExpression);
                if (projection is not SqlExpression sqlExpression)
                {
                    return QueryCompilationContext.NotTranslatedExpression;
                }

                if (subquery.Tables.Count == 0)
                {
                    return sqlExpression;
                }

                subquery.ReplaceProjection([sqlExpression]);
                subquery.ApplyProjection();

                SqlExpression scalarSubqueryExpression = new ScalarSubqueryExpression(subquery);

                if (shapedQueryExpression.ResultCardinality == ResultCardinality.SingleOrDefault
                    && !shaperExpression.Type.IsNullableType())
                {
                    scalarSubqueryExpression = _sqlExpressionFactory.Coalesce(
                        scalarSubqueryExpression,
                        (SqlExpression)Visit(shaperExpression.Type.GetDefaultValueConstant()));
                }

                return scalarSubqueryExpression;

            // We have e.g. an array parameter inside a Where clause; this is represented as a QueryableParameterQueryRootExpression so
            // that we can translate queryable operators over it (query root in subquery context), but in normal SQL translation context
            // we just unwrap the query root expression to get the parameter out.
            case ParameterQueryRootExpression queryableParameterQueryRootExpression:
                return Visit(queryableParameterQueryRootExpression.QueryParameterExpression);

            default:
                return QueryCompilationContext.NotTranslatedExpression;
        }
    }

    /// <inheritdoc />
    protected override Expression VisitInvocation(InvocationExpression node)
        => QueryCompilationContext.NotTranslatedExpression;

    /// <inheritdoc />
    protected override Expression VisitLambda<T>(Expression<T> node)
        => throw new InvalidOperationException(CoreStrings.TranslationFailed(node.Print()));

    /// <inheritdoc />
    protected override Expression VisitListInit(ListInitExpression node)
        => QueryCompilationContext.NotTranslatedExpression;

    /// <inheritdoc />
    protected override Expression VisitMember(MemberExpression node)
    {
        var member = node.Member;

        switch (node.Expression)
        {
            // Fold member access into conditional, i.e. transform
            // (test ? expr1 : expr2).Member -> (test ? expr1.Member : expr2.Member)
            case ConditionalExpression conditional:
                return Visit(
                    Expression.Condition(
                        conditional.Test,
                        Expression.MakeMemberAccess(conditional.IfTrue, member),
                        Expression.MakeMemberAccess(conditional.IfFalse, member)));

            // Reduce member accesses on new expressions (new { A = 8 }.Select(x => x.A) => 8)
            case NewExpression @new when @new.Members?.IndexOf(member) is int index && index >= 0:
                return Visit(@new.Arguments[index]);
        }

        var inner = Visit(node.Expression);

        // Try binding the member to a property on the structural type
        if (TryBindMember(inner, MemberIdentity.Create(member), out var expression))
        {
            return expression;
        }

        // We handle translations for Nullable<> members here.
        // These can't be handled in regular IMemberTranslators, since those only support scalars (SqlExpressions);
        // but we also need to handle nullable value complex types.
        if (member.DeclaringType?.IsGenericType == true
            && member.DeclaringType.GetGenericTypeDefinition() == typeof(Nullable<>)
            && inner is not null)
        {
            switch (member.Name)
            {
                case nameof(Nullable<>.Value):
                    return inner;
                case nameof(Nullable<>.HasValue) when inner is SqlExpression sqlInner:
                    return _sqlExpressionFactory.IsNotNull(sqlInner);
                case nameof(Nullable<>.HasValue)
                    when inner is StructuralTypeReferenceExpression
                    && TryRewriteStructuralTypeEquality(
                        ExpressionType.NotEqual, inner, new SqlConstantExpression(null, node.Expression!.Type, null),
                        equalsMethod: false, out var result):
                    return result;
            }
        }

        return (TranslationFailed(node.Expression, inner, out var sqlInnerExpression)
                ? QueryCompilationContext.NotTranslatedExpression
                : Dependencies.MemberTranslatorProvider.Translate(
                    sqlInnerExpression, member, node.Type, _queryCompilationContext.Logger))
            ?? QueryCompilationContext.NotTranslatedExpression;
    }

    /// <inheritdoc />
    protected override Expression VisitMemberInit(MemberInitExpression node)
        => TryEvaluateToConstant(node, out var sqlConstantExpression)
            ? sqlConstantExpression
            : QueryCompilationContext.NotTranslatedExpression;

    /// <inheritdoc />
    protected override Expression VisitMethodCall(MethodCallExpression node)
    {
        // EF.Property case
        if (node.TryGetEFPropertyArguments(out var source, out var propertyName))
        {
            if (TryBindMember(Visit(source), MemberIdentity.Create(propertyName), out var result))
            {
                return result;
            }

            var message = CoreStrings.QueryUnableToTranslateEFProperty(node.Print());
            if (_throwForNotTranslatedEfProperty)
            {
                throw new InvalidOperationException(message);
            }

            AddTranslationErrorDetails(message);

            return QueryCompilationContext.NotTranslatedExpression;
        }

        // EF Indexer property
        if (node.TryGetIndexerArguments(_model, out source, out propertyName)
            && TryBindMember(Visit(source), MemberIdentity.Create(propertyName), out var indexerResult))
        {
            return indexerResult;
        }

        var method = node.Method;
        var arguments = node.Arguments;

        EnumerableExpression? enumerableExpression = null;
        SqlExpression? sqlObject = null;
        List<SqlExpression> scalarArguments;

        switch (node)
        {
            case
            {
                Method.Name: nameof(object.Equals),
                Object: not null,
                Arguments.Count: 1
            }:
            {
                var left = Visit(node.Object);
                var right = Visit(RemoveObjectConvert(arguments[0]));

                if (TryRewriteStructuralTypeEquality(
                        ExpressionType.Equal,
                        left == QueryCompilationContext.NotTranslatedExpression ? node.Object : left,
                        right == QueryCompilationContext.NotTranslatedExpression ? arguments[0] : right,
                        equalsMethod: true,
                        out var result))
                {
                    return result;
                }

                if (left is SqlExpression leftSql
                    && right is SqlExpression rightSql)
                {
                    sqlObject = leftSql;
                    scalarArguments = [rightSql];
                }
                else
                {
                    return QueryCompilationContext.NotTranslatedExpression;
                }

                break;
            }

            case
            {
                Method.Name: nameof(object.Equals),
                Object: null,
                Arguments.Count: 2
            }:
            {
                if (arguments[0].Type == typeof(object[])
                    && arguments[0] is NewArrayExpression)
                {
                    return Visit(
                        ConvertObjectArrayEqualityComparison(
                            arguments[0], arguments[1]));
                }

                var left = Visit(RemoveObjectConvert(arguments[0]));
                var right = Visit(RemoveObjectConvert(arguments[1]));

                if (TryRewriteStructuralTypeEquality(
                        ExpressionType.Equal,
                        left == QueryCompilationContext.NotTranslatedExpression ? arguments[0] : left,
                        right == QueryCompilationContext.NotTranslatedExpression ? arguments[1] : right,
                        equalsMethod: true,
                        out var result))
                {
                    return result;
                }

                if (left is SqlExpression leftSql
                    && right is SqlExpression rightSql)
                {
                    scalarArguments = [leftSql, rightSql];
                }
                else
                {
                    return QueryCompilationContext.NotTranslatedExpression;
                }

                break;
            }

            case
            {
                Method:
                {
                    Name: nameof(Enumerable.Contains),
                    IsGenericMethod: true
                }
            } when method.GetGenericMethodDefinition().Equals(EnumerableMethods.Contains):
            {
                var enumerable = Visit(arguments[0]);
                var item = Visit(arguments[1]);

                if (TryRewriteContainsEntity(
                        enumerable,
                        item == QueryCompilationContext.NotTranslatedExpression ? arguments[1] : item, out var result))
                {
                    return result;
                }

                if (enumerable is SqlExpression sqlEnumerable
                    && item is SqlExpression sqlItem)
                {
                    scalarArguments = [sqlEnumerable, sqlItem];
                }
                else
                {
                    return QueryCompilationContext.NotTranslatedExpression;
                }

                break;
            }

            case { Arguments: [var argument] } when method.IsContainsMethod():
            {
                var enumerable = Visit(node.Object);
                var item = Visit(argument);

                if (TryRewriteContainsEntity(
                        enumerable!,
                        item == QueryCompilationContext.NotTranslatedExpression ? argument : item, out var result))
                {
                    return result;
                }

                if (enumerable is SqlExpression sqlEnumerable
                    && item is SqlExpression sqlItem)
                {
                    sqlObject = sqlEnumerable;
                    scalarArguments = [sqlItem];
                }
                else
                {
                    return QueryCompilationContext.NotTranslatedExpression;
                }

                break;
            }

            // Translate EF.Functions.Greatest/Least.
            // These are here rather than in a MethodTranslator since the parameter is an array, and that's not supported in regular
            // translation.
            case
            {
                Method.Name: nameof(RelationalDbFunctionsExtensions.Least) or nameof(RelationalDbFunctionsExtensions.Greatest),
                Arguments: [_, NewArrayExpression newArray]
            } when method.DeclaringType == typeof(RelationalDbFunctionsExtensions):
            {
                var values = newArray.Expressions;
                var translatedValues = new SqlExpression[values.Count];

                for (var i = 0; i < values.Count; i++)
                {
                    var value = values[i];
                    var visitedValue = Visit(value);

                    if (TranslationFailed(value, visitedValue, out var translatedValue))
                    {
                        return QueryCompilationContext.NotTranslatedExpression;
                    }

                    translatedValues[i] = translatedValue!;
                }

                var elementClrType = newArray.Type.GetElementType()!.UnwrapNullableType();

                return method.Name switch
                {
                    nameof(RelationalDbFunctionsExtensions.Greatest) => GenerateGreatest(translatedValues, elementClrType),
                    nameof(RelationalDbFunctionsExtensions.Least) => GenerateLeast(translatedValues, elementClrType),
                    _ => throw new UnreachableException()
                }
                    ?? QueryCompilationContext.NotTranslatedExpression;
            }

            // Translate Math.Max/Min.
            // These are here rather than in a MethodTranslator since we use TranslateGreatest/Least, and since these are very similar to
            // the EF.Functions.Greatest/Least translation just above.
            case
            {
                Method.Name: nameof(Math.Max) or nameof(Math.Min),
                Arguments: [{ } argument1, { } argument2]
            } when method.DeclaringType == typeof(Math):
            {
                var translatedArguments = new List<SqlExpression>();
                var returnType = method.ReturnType.UnwrapNullableType();

                return TryFlattenVisit(argument1)
                    && TryFlattenVisit(argument2)
                    && method.Name switch
                    {
                        nameof(Math.Max) => GenerateGreatest(translatedArguments, returnType),
                        nameof(Math.Min) => GenerateLeast(translatedArguments, returnType),
                        _ => throw new UnreachableException()
                    } is { } translatedFunctionCall
                        ? translatedFunctionCall
                        : QueryCompilationContext.NotTranslatedExpression;

                bool TryFlattenVisit(Expression argument)
                {
                    if (argument is MethodCallExpression nestedCall && nestedCall.Method == method)
                    {
                        return TryFlattenVisit(nestedCall.Arguments[0]) && TryFlattenVisit(nestedCall.Arguments[1]);
                    }

                    if (TranslationFailed(argument, Visit(argument), out var translatedArgument))
                    {
                        return false;
                    }

                    translatedArguments.Add(translatedArgument!);
                    return true;
                }
            }

            // For queryable methods, either we translate the whole aggregate or we go to subquery mode
            // We don't try to translate component-wise it. Providers should implement in subquery translation.
            case { Method.IsStatic: true, Arguments.Count: > 0 }
                when method.DeclaringType == typeof(Queryable)
                || method.DeclaringType == typeof(EntityFrameworkQueryableExtensions)
                || method.DeclaringType == typeof(RelationalQueryableExtensions):
                return TryTranslateAggregateMethodCall(node, out var translatedAggregate)
                    ? translatedAggregate
                    : TranslateAsSubquery(node);

            default:
            {
                scalarArguments = [];
                if (!TryTranslateAsEnumerableExpression(node.Object, out enumerableExpression)
                    && TranslationFailed(node.Object, Visit(node.Object), out sqlObject))
                {
                    return TranslateAsSubquery(node);
                }

                for (var i = 0; i < arguments.Count; i++)
                {
                    var argument = arguments[i];
                    if (TryTranslateAsEnumerableExpression(argument, out var eea))
                    {
                        if (enumerableExpression != null)
                        {
                            return TranslateAsSubquery(node);
                        }

                        enumerableExpression = eea;
                        continue;
                    }

                    var visitedArgument = Visit(argument);
                    if (TranslationFailed(argument, visitedArgument, out var sqlArgument))
                    {
                        return TranslateAsSubquery(node);
                    }

                    scalarArguments.Add(sqlArgument!);
                }

                break;
            }
        }

        RefusedGroupingAggregate? refusedGroupingAggregate = null;
        Expression? translation = enumerableExpression != null
            ? TranslateAggregateMethod(enumerableExpression, method, scalarArguments, out refusedGroupingAggregate)
            : Dependencies.MethodCallTranslatorProvider.Translate(
                _model, sqlObject, method, scalarArguments, _queryCompilationContext.Logger);

        if (translation != null)
        {
            return translation;
        }

        translation = WithRefusedGroupingAggregate(
            TranslateAsSubquery(node), refusedGroupingAggregate, node);
        if (translation != QueryCompilationContext.NotTranslatedExpression)
        {
            return translation;
        }

        if (method == StringEqualsWithStringComparison
            || method == StringEqualsWithStringComparisonStatic)
        {
            AddTranslationErrorDetails(CoreStrings.QueryUnableToTranslateStringEqualsWithStringComparison);
        }
        else
        {
            AddTranslationErrorDetails(
                CoreStrings.QueryUnableToTranslateMethod(
                    method.DeclaringType?.DisplayName(),
                    method.Name));
        }

        return QueryCompilationContext.NotTranslatedExpression;
    }

    private Expression TranslateAsSubquery(Expression expression)
    {
        var subqueryTranslation = _queryableMethodTranslatingExpressionVisitor.TranslateSubquery(expression);

        return subqueryTranslation == null
            ? QueryCompilationContext.NotTranslatedExpression
            : Visit(subqueryTranslation);
    }

    /// <inheritdoc />
    protected override Expression VisitNew(NewExpression node)
        => TryEvaluateToConstant(node, out var sqlConstantExpression)
            ? sqlConstantExpression
            : QueryCompilationContext.NotTranslatedExpression;

    /// <inheritdoc />
    protected override Expression VisitNewArray(NewArrayExpression node)
    {
        if (TryEvaluateToConstant(node, out var sqlConstantExpression))
        {
            return sqlConstantExpression;
        }

        AddTranslationErrorDetails(RelationalStrings.CannotTranslateNonConstantNewArrayExpression(node.Print()));
        return QueryCompilationContext.NotTranslatedExpression;
    }

    /// <inheritdoc />
    protected override Expression VisitParameter(ParameterExpression node)
        => throw new InvalidOperationException(CoreStrings.TranslationFailed(node.Print()));

    /// <inheritdoc />
    protected override Expression VisitTypeBinary(TypeBinaryExpression node)
    {
        var innerExpression = Visit(node.Expression);

        if (node.NodeType != ExpressionType.TypeIs
            || innerExpression is not StructuralTypeReferenceExpression typeReference)
        {
            return QueryCompilationContext.NotTranslatedExpression;
        }

        // A type test is false for a null reference, so a nullable reference (e.g. an optional owned navigation or complex property, or
        // the result of FirstOrDefault, which has no row when nothing matches) must be present. A non-nullable struct is never null:
        // FirstOrDefault or DefaultIfEmpty over an empty source returns its default instead.
        var isNullable = node.Expression.IsNullableThroughConversions()
            && typeReference switch
            {
                { Parameter: { } shaper } => shaper.IsNullable,
                { Subquery: { } subquery } => subquery.ResultCardinality == ResultCardinality.SingleOrDefault
                    || subquery.ShaperExpression is StructuralTypeShaperExpression { IsNullable: true },
                _ => false
            };

        if (typeReference.StructuralType is not IEntityType entityType)
        {
            return typeReference.StructuralType.ClrType != node.TypeOperand
                ? _sqlExpressionFactory.Constant(false)
                : TranslateTypeTestForAnyInstance();
        }

        if (entityType.GetAllBaseTypesInclusive().Any(et => et.ClrType == node.TypeOperand))
        {
            return TranslateTypeTestForAnyInstance();
        }

        var derivedType = entityType.GetDerivedTypes().SingleOrDefault(et => et.ClrType == node.TypeOperand);
        if (derivedType == null)
        {
            return QueryCompilationContext.NotTranslatedExpression;
        }

        var discriminatorProperty = entityType.FindDiscriminatorProperty();
        if (discriminatorProperty == null)
        {
            if (entityType.GetMappingStrategy() == RelationalAnnotationNames.TpcMappingStrategy
                && entityType.GetDerivedTypesInclusive().Count(e => !e.IsAbstract()) == 1)
            {
                return TranslateTypeTestForAnyInstance();
            }

            // TPT or TPC
            var discriminatorValues = derivedType.GetConcreteDerivedTypesInclusive()
                .Select(e => (string)e.GetDiscriminatorValue()!).ToList();
            if (typeReference.Subquery != null)
            {
                var (subSelectExpression, projection, _) = CloneSubquery(typeReference.Subquery);

                return CreateExists(subSelectExpression, GeneratePredicateTpt((StructuralTypeProjectionExpression)projection));
            }

            if (typeReference.Parameter != null)
            {
                var typeProjection = (StructuralTypeProjectionExpression)Visit(typeReference.Parameter.ValueBufferExpression);

                return GeneratePredicateTpt(typeProjection);
            }

            SqlExpression GeneratePredicateTpt(StructuralTypeProjectionExpression entityProjectionExpression)
            {
                if (entityProjectionExpression.DiscriminatorExpression is CaseExpression caseExpression)
                {
                    var matchingCaseWhenClauses = caseExpression.WhenClauses
                        .Where(wc => discriminatorValues.Contains((string)((SqlConstantExpression)wc.Result).Value!))
                        .ToList();

                    return matchingCaseWhenClauses.Count == 1
                        ? matchingCaseWhenClauses[0].Test
                        : matchingCaseWhenClauses.Select(e => e.Test)
                            .Aggregate(_sqlExpressionFactory.OrElse);
                }

                return _sqlExpressionFactory.In(
                    entityProjectionExpression.DiscriminatorExpression!,
                    discriminatorValues.Select(d => _sqlExpressionFactory.Constant(d)).ToArray());
            }
        }
        else
        {
            if (!derivedType.GetRootType().GetIsDiscriminatorMappingComplete()
                || !derivedType.GetAllBaseTypesInclusiveAscending()
                    .All(e => (e == derivedType || e.IsAbstract()) && !HasSiblings(e)))
            {
                var concreteEntityTypes = derivedType.GetConcreteDerivedTypesInclusive().ToList();
                var discriminatorColumn = BindProperty(typeReference, discriminatorProperty);
                return _sqlExpressionFactory.In(
                    discriminatorColumn,
                    concreteEntityTypes
                        .Select(et => _sqlExpressionFactory.Constant(et.GetDiscriminatorValue(), discriminatorColumn.Type))
                        .ToArray());
            }

            return TranslateTypeTestForAnyInstance();
        }

        return QueryCompilationContext.NotTranslatedExpression;

        static bool HasSiblings(IEntityType entityType)
            => entityType.BaseType?.GetDirectlyDerivedTypes().Any(i => i != entityType) == true;

        // The type test holds for any instance there is, so it only needs the instance to be present. The presence of a keyless entity, or of
        // an optional dependent without any property that can identify it, can't be checked, so the instance is taken to be present.
        Expression TranslateTypeTestForAnyInstance()
            => isNullable
                && (typeReference.StructuralType is not IEntityType keyedType || keyedType.FindPrimaryKey() is not null)
                && Visit(Expression.NotEqual(node.Expression, Expression.Constant(null, node.Expression.Type))) is SqlExpression presence
                    ? presence
                    : _sqlExpressionFactory.Constant(true);
    }

    /// <inheritdoc />
    protected override Expression VisitUnary(UnaryExpression node)
    {
        var operand = Visit(node.Operand);

        if (operand is StructuralTypeReferenceExpression typeReference
            && node.NodeType is ExpressionType.Convert or ExpressionType.ConvertChecked or ExpressionType.TypeAs)
        {
            return typeReference.Convert(node.Type);
        }

        if (TranslationFailed(node.Operand, operand, out var sqlOperand))
        {
            return QueryCompilationContext.NotTranslatedExpression;
        }

        switch (node.NodeType)
        {
            case ExpressionType.Not:
                return _sqlExpressionFactory.Not(sqlOperand!);

            case ExpressionType.Negate:
            case ExpressionType.NegateChecked:
                return _sqlExpressionFactory.Negate(sqlOperand!);

            case ExpressionType.Convert:
            case ExpressionType.ConvertChecked:
            case ExpressionType.TypeAs:
                // Object convert needs to be converted to explicit cast when mismatching types
                if ((operand.Type.IsInterface
                        && node.Type.GetInterfaces().Any(e => e == operand.Type))
                    || node.Type.UnwrapNullableType() == operand.Type.UnwrapNullableType()
                    || node.Type.UnwrapNullableType() == typeof(Enum))
                {
                    return sqlOperand!;
                }

                // Introduce explicit cast only if the target type is mapped else we need to client eval
                if (node.Type == typeof(object)
                    || Dependencies.TypeMappingSource.FindMapping(node.Type, Dependencies.Model) != null)
                {
                    sqlOperand = _sqlExpressionFactory.ApplyDefaultTypeMapping(sqlOperand);

                    return _sqlExpressionFactory.Convert(sqlOperand!, node.Type);
                }

                break;

            case ExpressionType.Quote:
                return operand;
        }

        return QueryCompilationContext.NotTranslatedExpression;
    }

    private bool TryBindMember(
        Expression? source,
        MemberIdentity member,
        [NotNullWhen(true)] out Expression? expression)
        => TryBindMember(source, member, out expression, out _);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public virtual bool TryBindMember(
        Expression? source,
        MemberIdentity member,
        [NotNullWhen(true)] out Expression? expression,
        [NotNullWhen(true)] out IPropertyBase? property)
    {
        if (source is not StructuralTypeReferenceExpression typeReference)
        {
            expression = null;
            property = null;
            return false;
        }

        var structuralType = typeReference.StructuralType;

        var regularProperty = member.MemberInfo != null
            ? structuralType.FindProperty(member.MemberInfo)
            : structuralType.FindProperty(member.Name!);

        if (regularProperty != null)
        {
            expression = BindProperty(typeReference, regularProperty);
            property = regularProperty;
            return true;
        }

        var complexProperty = member.MemberInfo != null
            ? structuralType.FindComplexProperty(member.MemberInfo)
            : structuralType.FindComplexProperty(member.Name!);

        if (complexProperty is not null)
        {
            if (complexProperty.IsCollection && typeReference.Subquery is not null)
            {
                // A complex collection can't be bound over a single-result subquery, fail translation
                // so that a projection of the collection can still be evaluated on the client.
                AddTranslationErrorDetails(
                    CoreStrings.QueryUnableToTranslateMember(member.Name, typeReference.StructuralType.DisplayName()));

                expression = null;
                property = null;
                return false;
            }

            expression = BindComplexProperty(typeReference, complexProperty);
            property = complexProperty;
            return true;
        }

        // A reference navigation on an entity produced by a single-result subquery
        if (typeReference is { Subquery: { } subquery }
            && structuralType is IEntityType entityType
            && (member.MemberInfo != null
                ? entityType.FindNavigation(member.MemberInfo)
                : entityType.FindNavigation(member.Name!)) is { IsCollection: false } navigation)
        {
            // The subquery already includes the navigation (e.g. an owned navigation):
            // bind it over the same subquery, projecting the navigation's target instead of the entity.
            if (typeReference.IncludedNavigations?.TryGetValue(navigation, out var navigationExpression) == true
                && Visit(subquery.UpdateShaperExpression(navigationExpression)) is StructuralTypeReferenceExpression navigationReference)
            {
                expression = navigationReference;
                property = navigation;
                return true;
            }

            // The entity is owned and mapped to JSON: the includes of its navigations are pruned, since the JSON document
            // is materialized as a whole, so bind the navigation within the document instead.
            if (!navigation.IsOnDependent
                && GetSubqueryProjection(subquery) is JsonQueryExpression)
            {
                expression = BindStructuralPropertyOverSubquery(typeReference, subquery, navigation);
                property = navigation;
                return true;
            }
        }

        AddTranslationErrorDetails(
            CoreStrings.QueryUnableToTranslateMember(
                member.Name,
                typeReference.StructuralType.DisplayName()));

        expression = null;
        property = null;
        return false;
    }

    private SqlExpression BindProperty(StructuralTypeReferenceExpression typeReference, IProperty property)
    {
        switch (typeReference)
        {
            case { Parameter: { } shaper }:
            {
                var valueBufferExpression = Visit(shaper.ValueBufferExpression);
                if (valueBufferExpression is JsonQueryExpression jsonQueryExpression)
                {
                    return BindJsonProperty(jsonQueryExpression, property);
                }

                var projection = (StructuralTypeProjectionExpression)valueBufferExpression;

                return BindProperty(
                    projection,
                    property,
                    typeReference.OptionalDependentGuard ?? GetOptionalDependentGuard(projection, typeReference.StructuralType, property));
            }

            case { Subquery: { } subquery }:
                return BindOverSubquery(
                    subquery,
                    (projection, subSelectExpression) => projection switch
                    {
                        // An included owned navigation can be an optional dependent sharing its owner's table (see TryBindMember)
                        StructuralTypeProjectionExpression structuralTypeProjection
                            => BindProperty(
                                structuralTypeProjection,
                                property,
                                GetOptionalDependentGuard(typeReference, subSelectExpression, structuralTypeProjection, property)),

                        // A JSON complex type bound over a subquery (see BindComplexProperty)
                        JsonQueryExpression jsonQuery => BindJsonProperty(jsonQuery, property),

                        _ => throw new UnreachableException()
                    });

            default:
                throw new UnreachableException();
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    // The key of an owned JSON entity is read from its owner's columns, which hold values even when an optional JSON entity is absent,
    // so it's read only when the entity's JSON document is present
    [EntityFrameworkInternal]
    protected virtual SqlExpression BindJsonProperty(JsonQueryExpression jsonQueryExpression, IProperty property)
    {
        var propertyAccess = jsonQueryExpression.BindProperty(property);

        return jsonQueryExpression.IsNullable
            && jsonQueryExpression.KeyPropertyMap?.ContainsKey(property) == true
                ? _sqlExpressionFactory.Case(
                    [new CaseWhenClause(_sqlExpressionFactory.IsNotNull(BindJsonDocument(jsonQueryExpression)), propertyAccess)],
                    elseResult: null)
                : propertyAccess;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    // Binds a scalar over the row of a single-result subquery: the scalar is computed from the subquery's projection of the structural
    // type, and projected from a clone of the subquery.
    [EntityFrameworkInternal]
    protected virtual ScalarSubqueryExpression BindOverSubquery(
        ShapedQueryExpression subquery,
        Func<Expression, SelectExpression, SqlExpression> bind)
    {
        var (subSelectExpression, projection, _) = CloneSubquery(subquery);
        subSelectExpression.ReplaceProjection([bind(projection, subSelectExpression)]);
        subSelectExpression.ApplyProjection();

        return new ScalarSubqueryExpression(subSelectExpression);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    // A clone of a single-result subquery, to be changed to project something computed from its row, with its projection of the structural
    // type and the type's shaper
    [EntityFrameworkInternal]
    protected virtual (SelectExpression Select, Expression Projection, StructuralTypeShaperExpression Shaper) CloneSubquery(
        ShapedQueryExpression subquery)
        => GetSubquery(subquery, ((SelectExpression)subquery.QueryExpression).Clone());

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    // The projection of the structural type by a single-result subquery, for inspection
    [EntityFrameworkInternal]
    protected virtual Expression GetSubqueryProjection(ShapedQueryExpression subquery)
        => GetSubquery(subquery, (SelectExpression)subquery.QueryExpression).Projection;

    private static (SelectExpression Select, Expression Projection, StructuralTypeShaperExpression Shaper) GetSubquery(
        ShapedQueryExpression subquery,
        SelectExpression selectExpression)
    {
        var shaper = (StructuralTypeShaperExpression)subquery.ShaperExpression;

        return (selectExpression, selectExpression.GetProjection((ProjectionBindingExpression)shaper.ValueBufferExpression), shaper);
    }

    // Whether a clone of a single-result subquery (see CloneSubquery) has a row matching the predicate
    private SqlExpression CreateExists(SelectExpression subquery, SqlExpression predicate)
    {
        subquery.ApplyPredicate(predicate);
        subquery.ReplaceProjection([]);
        subquery.ApplyProjection();
        if (subquery.Limit == null
            && subquery.Offset == null)
        {
            subquery.ClearOrdering();
        }

        return _sqlExpressionFactory.Exists(subquery);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    // Gets the column of a property that is read only when its optional dependent is present (see BindProperty), for where the column itself
    // is needed, e.g. to update it
    [EntityFrameworkInternal]
    public static bool TryUnwrapGuardedColumn(
        Expression expression,
        [NotNullWhen(true)] out ColumnExpression? column,
        [NotNullWhen(true)] out SqlExpression? condition)
    {
        if (expression is CaseExpression
            {
                Operand: null,
                WhenClauses: [{ Test: var test, Result: ColumnExpression result }],
                ElseResult: null
            })
        {
            (column, condition) = (result, test);
            return true;
        }

        (column, condition) = (null, null);
        return false;
    }

    // A property of a complex type on an optional dependent is guarded by the dependent's presence, carried from where the complex property
    // was bound (see BindComplexProperty).
    private SqlExpression BindProperty(StructuralTypeProjectionExpression projection, IProperty property, OptionalDependentGuard? guard)
    {
        var propertyAccess = projection.BindProperty(property);

        return guard is not null && guard.Guards(property)
            ? _sqlExpressionFactory.Case([new CaseWhenClause(guard.Condition, propertyAccess)], elseResult: null)
            : propertyAccess;
    }

    // Over a single-result subquery, a guard carried from where a complex property was bound follows the copy of the subquery, and
    // otherwise it's computed from the copy's projection of the structural type
    private OptionalDependentGuard? GetOptionalDependentGuard(
        StructuralTypeReferenceExpression typeReference,
        SelectExpression subquery,
        Expression projection,
        IProperty? property = null)
        => typeReference.OptionalDependentGuard?.Resolve(subquery)
            ?? (projection is StructuralTypeProjectionExpression structuralTypeProjection
                ? GetOptionalDependentGuard(structuralTypeProjection, typeReference.StructuralType, property)
                : null);

    // For an optional dependent sharing its principal's table, a column it shares with another instance in the row holds that instance's
    // value when the dependent is absent, so reading it must be conditioned on the dependent being present.
    // When a property is given, the guard is only created if the property needs it, to avoid building the condition otherwise
    private OptionalDependentGuard? GetOptionalDependentGuard(
        StructuralTypeProjectionExpression projection,
        ITypeBase structuralType,
        IProperty? property = null)
    {
        // A dependent with a discriminator isn't owned (an owned type can't have a hierarchy), so it's read from its own select, which is
        // already filtered by the dependent's presence (see CreateSelect), rather than from its principal's
        if (structuralType is not IEntityType entityType
            || entityType.FindDiscriminatorProperty() != null
            || entityType.FindOptionalDependentPresence(projection.TableMap) is not { } presence
            || (property is not null && !OptionalDependentGuard.Guards(entityType, presence.Table, property)))
        {
            return null;
        }

        // if we cannot compute condition then we just use the property access (and hope for the best)
        return presence.CreateCondition(p => HasValue(projection.BindColumn(p)), _sqlExpressionFactory.AndAlso, _sqlExpressionFactory.OrElse)
            is { } condition
            ? new OptionalDependentGuard(entityType, presence.Table, condition)
            : null;

        // A comparison to null rather than IS NOT NULL, so that it's simplified away for a non-nullable column
        SqlExpression HasValue(ColumnExpression column)
            => _sqlExpressionFactory.NotEqual(column, _sqlExpressionFactory.Constant(null, column.Type));
    }

    private Expression BindComplexProperty(StructuralTypeReferenceExpression typeReference, IComplexProperty complexProperty)
    {
        switch (typeReference)
        {
            case { Parameter: { } shaper }:
                switch (Visit(shaper.ValueBufferExpression))
                {
                    case StructuralTypeProjectionExpression structuralTypeProjection:
                        // TODO: Move all this logic into StructuralTypeProjectionExpression, #31376
                        Check.DebugAssert(structuralTypeProjection.IsNullable == shaper.IsNullable, "Nullability mismatch");

                        return structuralTypeProjection.BindComplexProperty(complexProperty) switch
                        {
                            StructuralTypeShaperExpression s => new StructuralTypeReferenceExpression(
                                s,
                                typeReference.OptionalDependentGuard
                                ?? GetOptionalDependentGuard(structuralTypeProjection, typeReference.StructuralType)),
                            CollectionResultExpression c => c,

                            _ => throw new UnreachableException()
                        };

                    case JsonQueryExpression jsonQuery:
                        var nestedJsonQuery = jsonQuery.BindStructuralProperty(complexProperty);

                        return complexProperty.IsCollection
                            ? new CollectionResultExpression(
                                nestedJsonQuery, complexProperty, elementType: complexProperty.ComplexType.ClrType)
                            : new StructuralTypeReferenceExpression(
                                new RelationalStructuralTypeShaperExpression(
                                    complexProperty.ComplexType,
                                    nestedJsonQuery,
                                    nestedJsonQuery.IsNullable));

                    default:
                        throw new UnreachableException();
                }

            case { Subquery: { } subquery }:
                Check.DebugAssert(!complexProperty.IsCollection, "Complex collections over a subquery are rejected in TryBindMember");

                return BindStructuralPropertyOverSubquery(typeReference, subquery, complexProperty);

            default:
                throw new UnreachableException();
        }
    }

    // Binds a complex property, or a navigation within a JSON document, of the structural type on the row of a single-result subquery:
    // the property is bound inside a copy of the subquery, which then projects the property's type instead.
    // Its properties are then bound as scalar subqueries (see BindProperty), and nested structural properties come back here.
    private StructuralTypeReferenceExpression BindStructuralPropertyOverSubquery(
        StructuralTypeReferenceExpression typeReference,
        ShapedQueryExpression subquery,
        IPropertyBase structuralProperty)
    {
        var (subSelectExpression, subqueryProjection, shaper) = CloneSubquery(subquery);

        // A complex property of an optional dependent sharing its principal's table carries the dependent's presence condition
        // (see BindProperty).
        var guard = GetOptionalDependentGuard(typeReference, subSelectExpression, subqueryProjection);

        var (projection, isNullable) = subqueryProjection switch
        {
            StructuralTypeProjectionExpression structuralTypeProjection
                => structuralProperty is IComplexProperty complexProperty
                    && structuralTypeProjection.BindComplexProperty(complexProperty) is StructuralTypeShaperExpression complexShaper
                        ? (complexShaper.ValueBufferExpression, complexShaper.IsNullable)
                        : throw new UnreachableException(),

            JsonQueryExpression jsonQuery
                => jsonQuery.BindStructuralProperty(structuralProperty) is var nestedJsonQuery
                    ? (nestedJsonQuery, nestedJsonQuery.IsNullable)
                    : throw new UnreachableException(),

            _ => throw new UnreachableException()
        };

        var projectionMember = new ProjectionMember();
        var projectionMapping = new Dictionary<ProjectionMember, Expression> { [projectionMember] = projection };
        if (guard is not null)
        {
            // Copies of the subquery re-alias its tables, so the condition is projected by the subquery to follow them (see Resolve)
            projectionMapping[OptionalDependentGuard.ConditionMember] = guard.Condition;
            guard = guard with { IsProjected = true };
        }

        subSelectExpression.ReplaceProjection(projectionMapping);

        var structuralType = structuralProperty switch
        {
            IComplexProperty complexProperty => (ITypeBase)complexProperty.ComplexType,
            INavigation navigation => navigation.TargetEntityType,
            _ => throw new UnreachableException()
        };

        return new StructuralTypeReferenceExpression(
            subquery.Update(
                subSelectExpression,
                new RelationalStructuralTypeShaperExpression(
                    structuralType,
                    new ProjectionBindingExpression(subSelectExpression, projectionMember, typeof(ValueBuffer)),
                    shaper.IsNullable || isNullable)),
            includedNavigations: null,
            guard);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    protected virtual bool TryTranslateAggregateMethodCall(
        MethodCallExpression methodCallExpression,
        [NotNullWhen(true)] out SqlExpression? translation)
    {
        if (methodCallExpression.Method.IsStatic
            && methodCallExpression.Arguments.Count > 0
            && methodCallExpression.Method.DeclaringType == typeof(Queryable))
        {
            var genericMethod = methodCallExpression.Method.IsGenericMethod
                ? methodCallExpression.Method.GetGenericMethodDefinition()
                : methodCallExpression.Method;
            var arguments = methodCallExpression.Arguments;
            var abortTranslation = false;
            RefusedGroupingAggregate? refusedGroupingAggregate = null;
            if (TryTranslateAsEnumerableExpression(arguments[0], out var enumerableExpression))
            {
                switch (genericMethod.Name)
                {
                    case nameof(Queryable.Max)
                        when genericMethod == QueryableMethods.MaxWithoutSelector:
                    case nameof(Queryable.Min)
                        when genericMethod == QueryableMethods.MinWithoutSelector:
                        enumerableExpression = enumerableExpression.SetDistinct(false);
                        break;

                    case nameof(Queryable.Average)
                        when QueryableMethods.IsAverageWithoutSelector(genericMethod):
                    case nameof(Queryable.Sum)
                        when QueryableMethods.IsSumWithoutSelector(genericMethod):
                    case nameof(Queryable.Count)
                        when genericMethod == QueryableMethods.CountWithoutPredicate:
                    case nameof(Queryable.LongCount)
                        when genericMethod == QueryableMethods.LongCountWithoutPredicate:
                        break;

                    case nameof(Queryable.Max)
                        when genericMethod == QueryableMethods.MaxWithSelector:
                    case nameof(Queryable.Min)
                        when genericMethod == QueryableMethods.MinWithSelector:
                        enumerableExpression = enumerableExpression.SetDistinct(false);
                        enumerableExpression = ProcessSelector(enumerableExpression, arguments[1].UnwrapLambdaFromQuote());
                        break;

                    case nameof(Queryable.Average)
                        when QueryableMethods.IsAverageWithSelector(genericMethod):
                    case nameof(Queryable.Sum)
                        when QueryableMethods.IsSumWithSelector(genericMethod):
                        enumerableExpression = ProcessSelector(enumerableExpression, arguments[1].UnwrapLambdaFromQuote());
                        break;

                    case nameof(Queryable.Count)
                        when genericMethod == QueryableMethods.CountWithPredicate:
                    case nameof(Queryable.LongCount)
                        when genericMethod == QueryableMethods.LongCountWithPredicate:
                        var eep = ProcessPredicate(enumerableExpression, arguments[1].UnwrapLambdaFromQuote());
                        if (eep != null)
                        {
                            enumerableExpression = eep;
                        }
                        else
                        {
                            abortTranslation = true;
                        }

                        break;

                    // Any/All over a grouping element are quantifiers rather than aggregates, but over a GROUP BY they can be
                    // computed as one, which avoids a correlated EXISTS that re-derives the whole grouping source.
                    case nameof(Queryable.Any)
                        when genericMethod == QueryableMethods.AnyWithoutPredicate
                        || genericMethod == QueryableMethods.AnyWithPredicate:
                    case nameof(Queryable.All)
                        when genericMethod == QueryableMethods.All:
                        if (TryTranslateQuantifierOverGrouping(
                                genericMethod,
                                enumerableExpression,
                                arguments.Count > 1 ? arguments[1].UnwrapLambdaFromQuote() : null,
                                out translation,
                                out refusedGroupingAggregate))
                        {
                            return true;
                        }

                        abortTranslation = true;
                        break;

                    default:
                        abortTranslation = true;
                        break;
                }

                if (!abortTranslation)
                {
                    translation = TranslateAggregateMethod(
                        enumerableExpression, methodCallExpression.Method, [], out refusedGroupingAggregate);

                    if (translation != null)
                    {
                        return true;
                    }
                }
            }

            // A refused aggregate is a scalar that did translate, so its fallback is a scalar subquery, or nothing when it can't
            // be translated as one. Either way the complete translation is returned here, with the folded aggregate kept for
            // GroupingAggregateFoldingExpressionVisitor.
            if (refusedGroupingAggregate != null
                && WithRefusedGroupingAggregate(
                    TranslateAsSubquery(methodCallExpression), refusedGroupingAggregate, methodCallExpression) is SqlExpression
                    complete)
            {
                translation = complete;
                return true;
            }
        }

        translation = null;
        return false;
    }

    /// <summary>
    ///     Translates <see cref="Queryable.Any{TSource}(IQueryable{TSource})" />,
    ///     <see cref="Queryable.Any{TSource}(IQueryable{TSource}, Expression{Func{TSource, bool}})" /> and
    ///     <see cref="Queryable.All{TSource}(IQueryable{TSource}, Expression{Func{TSource, bool}})" /> over a grouping element
    ///     into an aggregate over the enclosing GROUP BY.
    ///     The fallback translation is a correlated EXISTS, which cannot share the outer query's FROM and so re-derives the
    ///     whole grouping source once per group.
    /// </summary>
    private bool TryTranslateQuantifierOverGrouping(
        MethodInfo genericMethod,
        EnumerableExpression enumerableExpression,
        LambdaExpression? predicateLambda,
        [NotNullWhen(true)] out SqlExpression? translation,
        out RefusedGroupingAggregate? refusedGroupingAggregate)
    {
        translation = null;
        refusedGroupingAggregate = null;

        // DISTINCT cannot change whether any/all rows satisfy a predicate.
        enumerableExpression = enumerableExpression.SetDistinct(false);

        var isAll = genericMethod == QueryableMethods.All;

        if (predicateLambda == null && enumerableExpression.Predicate == null)
        {
            // Any() over an unfiltered grouping element: GROUP BY never produces an empty group.
            translation = _sqlExpressionFactory.Constant(true);
            return true;
        }

        // What each row contributes to the count. Any counts every row its predicates leave, so any non-null marker will do;
        // All counts only the rows that fail its predicate, which the marker itself has to decide.
        var marker = _sqlExpressionFactory.Fragment("*");

        if (predicateLambda != null)
        {
            if (TranslateAggregateArgument(RemapLambda(enumerableExpression, predicateLambda)) is not SqlExpression predicate)
            {
                return false;
            }

            if (isAll)
            {
                // All(p) is "no row fails p". A row fails where p is false or NULL, so the marker is NULL exactly where p
                // holds and the count skips it - NOT p would not do, being NULL wherever p is, which the CASE would read as
                // false and leave the row uncounted, making All wrongly come out true.
                //
                // Deciding it in the marker rather than by counting matches against the size of the group keeps both the
                // grouping element's own filter and p in the SQL once each. Emitted twice, a volatile filter such as
                // Where(o => EF.Functions.Random() > 0.5) is sampled independently per occurrence, and the counts stop
                // describing the same rows.
                marker = _sqlExpressionFactory.Case(
                    [new CaseWhenClause(predicate, _sqlExpressionFactory.Constant(null, typeof(int)))],
                    elseResult: _sqlExpressionFactory.Constant(1));
            }
            else
            {
                enumerableExpression = enumerableExpression.ApplyPredicate(predicate);
            }
        }

        if (!TryTranslateCount(enumerableExpression, marker, out var count, out var refusedCount))
        {
            // The caller's EXISTS fallback replaces the whole quantifier, so what can be folded in its place is the comparison.
            if (refusedCount is { } refused)
            {
                refusedGroupingAggregate = refused with { Aggregate = CompareCount(refused.Aggregate) };
            }

            return false;
        }

        // Any(p) is "at least one row matched"; All(p) is "no row failed". A count is non-nullable, so no null guard is
        // wrapped around either comparison, and both stay correct when the grouping element was already filtered down to no
        // rows: Any is false, All is true.
        translation = CompareCount(count);

        return true;

        SqlExpression CompareCount(SqlExpression count)
            => isAll
                ? _sqlExpressionFactory.Equal(count, _sqlExpressionFactory.Constant(0))
                : _sqlExpressionFactory.GreaterThan(count, _sqlExpressionFactory.Constant(0));

        bool TryTranslateCount(
            EnumerableExpression source,
            SqlExpression selector,
            [NotNullWhen(true)] out SqlExpression? count,
            out RefusedGroupingAggregate? refused)
        {
            // Count the caller's marker rather than the grouping element: a count ignores NULL values, so counting the
            // element would drop every row whose element is NULL - including, for Any, the very rows a predicate such as
            // "x == null" matched. An element selector that isn't a scalar already counts rows rather than values; this
            // makes a scalar one (from a Select over the grouping element) behave the same.
            //
            // LongCount rather than Count: the quantifier returns bool, so nothing in the query asks for a 32-bit counter,
            // and the EXISTS translation this replaces has no cardinality limit of its own.
            source = source.ApplySelector(selector);

            count = TranslateAggregateMethod(
                source,
                QueryableMethods.LongCountWithoutPredicate.MakeGenericMethod(source.Selector.Type),
                [],
                out refused);

            return count != null;
        }
    }

    /// <summary>
    ///     Generates a SQL GREATEST expression over the given expressions.
    /// </summary>
    public virtual SqlExpression? GenerateGreatest(IReadOnlyList<SqlExpression> expressions, Type resultType)
        => null;

    /// <summary>
    ///     Generates a SQL GREATEST expression over the given expressions.
    /// </summary>
    public virtual SqlExpression? GenerateLeast(IReadOnlyList<SqlExpression> expressions, Type resultType)
        => null;

    private bool TryTranslateAsEnumerableExpression(
        Expression? expression,
        [NotNullWhen(true)] out EnumerableExpression? enumerableExpression)
    {
        if (expression is RelationalGroupByShaperExpression relationalGroupByShaperExpression)
        {
            enumerableExpression = new EnumerableExpression(relationalGroupByShaperExpression.ElementSelector)
            {
                GroupingOwner = relationalGroupByShaperExpression.OwningSelectExpression
            };
            return true;
        }

        if (expression is EnumerableExpression ee)
        {
            enumerableExpression = ee;
            return true;
        }

        if (expression is MethodCallExpression { Method.IsStatic: true, Arguments.Count: > 0 } methodCallExpression
            && methodCallExpression.Method.DeclaringType == typeof(Queryable))
        {
            var genericMethod = methodCallExpression.Method.IsGenericMethod
                ? methodCallExpression.Method.GetGenericMethodDefinition()
                : methodCallExpression.Method;
            var arguments = methodCallExpression.Arguments;

            if (TryTranslateAsEnumerableExpression(arguments[0], out var enumerableSource))
            {
                switch (genericMethod.Name)
                {
                    case nameof(Queryable.AsQueryable)
                        when genericMethod == QueryableMethods.AsQueryable:
                        enumerableExpression = enumerableSource;
                        return true;

                    case nameof(Queryable.Distinct)
                        when genericMethod == QueryableMethods.Distinct:
                        if (enumerableSource.Selector is StructuralTypeShaperExpression { StructuralType: IEntityType entityType }
                            && entityType.FindPrimaryKey() != null)
                        {
                            enumerableExpression = enumerableSource;
                            return true;
                        }

                        if (!enumerableSource.IsDistinct)
                        {
                            enumerableExpression = enumerableSource.SetDistinct(true);
                            return true;
                        }

                        break;

                    case nameof(Queryable.OrderBy)
                        when genericMethod == QueryableMethods.OrderBy:
                        enumerableExpression = ProcessOrderByThenBy(
                            enumerableSource, arguments[1].UnwrapLambdaFromQuote(), thenBy: false, ascending: true);
                        return enumerableExpression != null;

                    case nameof(Queryable.OrderByDescending)
                        when genericMethod == QueryableMethods.OrderByDescending:
                        enumerableExpression = ProcessOrderByThenBy(
                            enumerableSource, arguments[1].UnwrapLambdaFromQuote(), thenBy: false, ascending: false);
                        return enumerableExpression != null;

                    case nameof(Queryable.ThenBy)
                        when genericMethod == QueryableMethods.ThenBy:
                        enumerableExpression = ProcessOrderByThenBy(
                            enumerableSource, arguments[1].UnwrapLambdaFromQuote(), thenBy: true, ascending: true);
                        return enumerableExpression != null;

                    case nameof(Queryable.ThenByDescending)
                        when genericMethod == QueryableMethods.ThenByDescending:
                        enumerableExpression = ProcessOrderByThenBy(
                            enumerableSource, arguments[1].UnwrapLambdaFromQuote(), thenBy: true, ascending: false);
                        return enumerableExpression != null;

                    case nameof(Queryable.Select)
                        when genericMethod == QueryableMethods.Select:
                        enumerableExpression = ProcessSelector(enumerableSource, arguments[1].UnwrapLambdaFromQuote());
                        return true;

                    case nameof(Queryable.Where)
                        when genericMethod == QueryableMethods.Where:
                        enumerableExpression = ProcessPredicate(enumerableSource, arguments[1].UnwrapLambdaFromQuote());
                        return enumerableExpression != null;
                }
            }
        }

        enumerableExpression = null;
        return false;
    }

    private SqlExpression? TranslateAggregateMethod(
        EnumerableExpression enumerableExpression,
        MethodInfo method,
        List<SqlExpression> scalarArguments,
        out RefusedGroupingAggregate? refusedGroupingAggregate)
    {
        refusedGroupingAggregate = null;

        var selector = TranslateAggregateArgument(enumerableExpression.Selector);
        if (selector is SqlExpression)
        {
            enumerableExpression = enumerableExpression.ApplySelector(selector);
        }

        if (method.DeclaringType == typeof(Queryable)
            && method.Name is nameof(Queryable.Count) or nameof(Queryable.LongCount)
            && !enumerableExpression.IsDistinct
            && TryGetNullCheckedColumn(enumerableExpression.Predicate) is ColumnExpression nullCheckedColumn
            && IsCountOverNullableColumnSupported(nullCheckedColumn, selector))
        {
            // Counting rows where x isn't null is just COUNT(x), which unlike COUNT(CASE WHEN x IS NOT NULL THEN 1 END) can use
            // an index on x. With DISTINCT applied this would instead count the distinct values of x. The grouping owner is
            // kept, since x can be a column of a query other than the one that owns the grouping (#27130).
            enumerableExpression = new EnumerableExpression(nullCheckedColumn) { GroupingOwner = enumerableExpression.GroupingOwner };
        }

        var translation = Dependencies.AggregateMethodCallTranslatorProvider.Translate(
            _model, method, enumerableExpression, scalarArguments, _queryCompilationContext.Logger);

        if (translation != null
            && method.DeclaringType == typeof(Queryable)
            && method.Name is nameof(Queryable.Count) or nameof(Queryable.LongCount)
            && enumerableExpression is { IsDistinct: true, Selector: SqlExpression distinctSelector }
            && MayBeNull(distinctSelector)
            && !(TryGetNullCheckedColumn(enumerableExpression.Predicate) is ColumnExpression checkedColumn
                && checkedColumn.Equals(distinctSelector)))
        {
            // COUNT(DISTINCT x) skips NULL, but LINQ's Distinct().Count() counts null as one more distinct value. Add one when
            // the rows being counted contain a NULL. That is itself a distinct count, so it is 0 or 1 and never NULL.
            // Null semantics may still find x non-nullable (a parameter, a predicate) and drop the WHEN, so the ELSE is a typed
            // NULL: some databases (SQL Server) reject COUNT over an untyped NULL.
            var isNull = _sqlExpressionFactory.IsNull(distinctSelector);
            var intTypeMapping = Dependencies.TypeMappingSource.FindMapping(typeof(int), Dependencies.Model);
            var nullMarker = _sqlExpressionFactory.Case(
                [
                    new CaseWhenClause(
                        enumerableExpression.Predicate is null
                            ? isNull
                            : _sqlExpressionFactory.AndAlso(enumerableExpression.Predicate, isNull),
                        _sqlExpressionFactory.Constant(1, intTypeMapping))
                ],
                elseResult: _sqlExpressionFactory.Convert(
                    _sqlExpressionFactory.Constant(null, typeof(int?), intTypeMapping), typeof(int), intTypeMapping));
            var nullCount = Dependencies.AggregateMethodCallTranslatorProvider.Translate(
                _model,
                method,
                new EnumerableExpression(nullMarker) { GroupingOwner = enumerableExpression.GroupingOwner }.SetDistinct(true),
                scalarArguments,
                _queryCompilationContext.Logger);

            if (nullCount is null)
            {
                return null;
            }

            translation = _sqlExpressionFactory.Add(translation, nullCount);
        }

        // #27130: SQL evaluates an aggregate in the innermost query whose columns its argument references - or, when it references
        // none (COUNT(*)), in the query it is written in. A grouping from an enclosing query stays in scope inside subqueries, so an
        // aggregate over it isn't necessarily written in the query owning that grouping, and even one that is can name only columns
        // of a query further out (g.Sum(e => outer.Key)). Leave the aggregate folded in only when SQL will evaluate it over the
        // owner's own GROUP BY; otherwise refusing makes the caller fall back to a subquery over the grouping element.
        if (translation is not null
            && enumerableExpression.GroupingOwner is { } groupingOwner
            && !IsEvaluatedIn(translation, groupingOwner))
        {
            // The query this was translated for may not be the one the SQL ends up in, so the folded aggregate goes back to the
            // caller, to keep for GroupingAggregateFoldingExpressionVisitor to use if the final SQL tree shows it would be
            // evaluated over the grouping.
            refusedGroupingAggregate = new RefusedGroupingAggregate(translation, [.. groupingOwner.GroupBy]);
            return null;
        }

        return translation;

        // Only a column: null semantics later reduce a null check over a function or an operator to null checks over its
        // operands, so f(x) IS NOT NULL never evaluates f, while COUNT(f(x)) would evaluate it for every row.
        static ColumnExpression? TryGetNullCheckedColumn(SqlExpression? predicate)
            => predicate switch
            {
                SqlUnaryExpression { OperatorType: ExpressionType.NotEqual, Operand: ColumnExpression column } => column,
                SqlBinaryExpression
                    {
                        OperatorType: ExpressionType.NotEqual,
                        Left: ColumnExpression column,
                        Right: SqlConstantExpression { Value: null }
                    } => column,
                SqlBinaryExpression
                    {
                        OperatorType: ExpressionType.NotEqual,
                        Left: SqlConstantExpression { Value: null },
                        Right: ColumnExpression column
                    } => column,
                _ => null
            };

        // Whether a distinct count's operand can be NULL. Anything not known to be non-nullable is assumed nullable.
        static bool MayBeNull(SqlExpression expression)
            => expression switch
            {
                ColumnExpression column => column.IsNullable,
                SqlConstantExpression constant => constant.Value is null,
                SqlFunctionExpression { IsBuiltIn: true, Name: "COALESCE", Arguments: { } coalesceArguments }
                    => coalesceArguments.All(MayBeNull),
                CaseExpression caseExpression
                    => caseExpression.ElseResult is null
                    || MayBeNull(caseExpression.ElseResult)
                    || caseExpression.WhenClauses.Any(c => MayBeNull(c.Result)),
                SqlFunctionExpression function
                    => function.IsNullable
                    || (function is { Arguments: { } arguments, ArgumentsPropagateNullability: { } propagate }
                        && arguments.Where((argument, i) => propagate[i] && MayBeNull(argument)).Any()),
                SqlUnaryExpression { OperatorType: ExpressionType.Convert or ExpressionType.Negate } unary => MayBeNull(unary.Operand),
                SqlUnaryExpression { OperatorType: ExpressionType.Equal or ExpressionType.NotEqual } => false,
                SqlBinaryExpression
                    {
                        OperatorType: ExpressionType.Add or ExpressionType.Subtract or ExpressionType.Multiply
                        or ExpressionType.Divide or ExpressionType.Modulo
                    } binary
                    => MayBeNull(binary.Left) || MayBeNull(binary.Right),
                _ => true
            };
    }

    // An aggregate TranslateAggregateMethod refused to fold, with the GROUP BY of the query owning its grouping. The caller that owns
    // the aggregate call wraps its subquery fallback in a GroupingAggregateFallbackExpression with it.
    private readonly record struct RefusedGroupingAggregate(SqlExpression Aggregate, IReadOnlyList<SqlExpression> GroupingKeys);

    // The refused aggregate hasn't had a type mapping applied, and nothing will apply one through the marker, so it is given the
    // fallback's; a fallback without one is left on its own. When the aggregate can't be translated as a subquery at all - a provider
    // aggregate such as STDEVP or STRING_AGG - it is kept without a fallback, so that it can still be folded in where that's safe.
    private Expression WithRefusedGroupingAggregate(
        Expression fallback,
        RefusedGroupingAggregate? refusedGroupingAggregate,
        MethodCallExpression aggregateCall)
        => refusedGroupingAggregate is var (aggregate, groupingKeys)
            ? fallback switch
            {
                SqlExpression { TypeMapping: { } typeMapping } sqlFallback
                    => new GroupingAggregateFallbackExpression(
                        sqlFallback, _sqlExpressionFactory.ApplyTypeMapping(aggregate, typeMapping), groupingKeys, aggregateCall),
                _ when fallback == QueryCompilationContext.NotTranslatedExpression
                    => new GroupingAggregateFallbackExpression(
                        fallback: null, _sqlExpressionFactory.ApplyDefaultTypeMapping(aggregate), groupingKeys, aggregateCall),
                _ => fallback
            }
            : fallback;

    // Whether SQL evaluates an aggregate written in the innermost translation scope over the rows of the given query. Unknown scopes
    // (null) and columns from tables of no known scope count against it, so a translation path which doesn't say where its SQL goes
    // can only lose the folded aggregate, never fold it into the wrong query.
    private bool IsEvaluatedIn(SqlExpression aggregate, SelectExpression query)
    {
        var scopes = _translationScopes;
        if (scopes.Count == 0 || scopes[^1] is null)
        {
            return false;
        }

        var evaluatedIn = scopes.Count - 1;
        var referencedAliases = ReferencedTableAliasCollector.Collect(aggregate);
        if (referencedAliases.Count > 0)
        {
            evaluatedIn = -1;
            foreach (var alias in referencedAliases)
            {
                var level = scopes.FindLastIndex(s => s is not null && ContainsTable(s, alias));
                if (level < 0)
                {
                    return false;
                }

                evaluatedIn = Math.Max(evaluatedIn, level);
            }
        }

        // Every scope between the query evaluating it and the one it's written in must be known, or a column of an unknown one could
        // have been missed.
        for (var i = evaluatedIn + 1; i < scopes.Count; i++)
        {
            if (scopes[i] is null)
            {
                return false;
            }
        }

        // An aggregate written in a query nested inside the owner is evaluated over the owner's rows only through its outer
        // references. When its argument contains a subquery, providers don't keep it there: SQL Server can't aggregate over a
        // subquery, and SqlServerAggregateArgumentPostprocessor lifts the subquery to an APPLY on the query the aggregate is written
        // in, so that the aggregate is then evaluated over that query's rows instead. Such an aggregate falls back to a subquery
        // over the grouping element.
        if (evaluatedIn < scopes.Count - 1 && SubqueryFinder.ContainsSubquery(aggregate))
        {
            return false;
        }

        return scopes[evaluatedIn] == query;
    }

    private sealed class SubqueryFinder : ExpressionVisitor
    {
        private bool _found;

        public static bool ContainsSubquery(Expression expression)
        {
            var finder = new SubqueryFinder();
            finder.Visit(expression);

            return finder._found;
        }

        [return: NotNullIfNotNull(nameof(node))]
        public override Expression? Visit(Expression? node)
        {
            if (_found)
            {
                return node;
            }

            if (node is SelectExpression)
            {
                _found = true;
                return node;
            }

            return base.Visit(node);
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    /// <remarks>
    ///     Whether the selector of an aggregate over the given query references columns, but none of the query's own, so that SQL would
    ///     evaluate the aggregate in an enclosing query rather than over this one's rows.
    /// </remarks>
    [EntityFrameworkInternal]
    public static bool ReferencesOnlyOuterColumns(SqlExpression selector, SelectExpression query)
    {
        var referencedAliases = ReferencedTableAliasCollector.Collect(selector);

        return referencedAliases.Count > 0 && !referencedAliases.Any(a => ContainsTable(query, a));
    }

    private static bool ContainsTable(SelectExpression query, string alias)
        => query.Tables.Any(t => t.UnwrapJoin().Alias == alias);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    /// <remarks>
    ///     Collects the aliases of the tables whose columns an expression references, leaving out tables of subqueries nested inside the
    ///     expression. Mirrors how SelectExpressionCorrelationFindingExpressionVisitor and SqlServerAggregateArgumentPostprocessor
    ///     decide whether a subquery is correlated.
    /// </remarks>
    [EntityFrameworkInternal]
    public sealed class ReferencedTableAliasCollector : ExpressionVisitor
    {
        private readonly HashSet<string> _nestedAliases = [];
        private readonly HashSet<string> _referencedAliases = [];

        /// <summary>
        ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
        ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
        ///     any release. You should only use it directly in your code with extreme caution and knowing that
        ///     doing so can result in application failures when updating to a new Entity Framework Core release.
        /// </summary>
        public static HashSet<string> Collect(Expression expression)
        {
            var collector = new ReferencedTableAliasCollector();
            collector.Visit(expression);

            return collector._referencedAliases;
        }

        /// <summary>
        ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
        ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
        ///     any release. You should only use it directly in your code with extreme caution and knowing that
        ///     doing so can result in application failures when updating to a new Entity Framework Core release.
        /// </summary>
        protected override Expression VisitExtension(Expression node)
        {
            switch (node)
            {
                // A nested subquery brings its own tables into scope; without tracking them its columns would look outer.
                case SelectExpression selectExpression:
                {
                    List<string> tableAliases =
                        selectExpression.Tables.Select(t => t.UnwrapJoin().Alias).Where(a => a is not null).ToList()!;
                    _nestedAliases.UnionWith(tableAliases);
                    var visited = base.VisitExtension(selectExpression);
                    _nestedAliases.ExceptWith(tableAliases);

                    return visited;
                }

                case ColumnExpression columnExpression:
                    if (!_nestedAliases.Contains(columnExpression.TableAlias))
                    {
                        _referencedAliases.Add(columnExpression.TableAlias);
                    }

                    return columnExpression;

                default:
                    return base.VisitExtension(node);
            }
        }
    }

    /// <summary>
    ///     Determines whether a count of the rows where <paramref name="column" /> is not null can be translated as a count over
    ///     the column itself.
    /// </summary>
    /// <remarks>
    ///     Only a <paramref name="selector" /> that counts rows can be replaced. A translated selector decides what is counted: for
    ///     example, the count that <c>All</c> over a grouping translates to carries the quantifier's own predicate in its selector.
    /// </remarks>
    /// <param name="column">The column being checked for null.</param>
    /// <param name="selector">The translation of the selector being counted.</param>
    /// <returns><see langword="true" /> if the count can be translated over the column; <see langword="false" /> otherwise.</returns>
    protected virtual bool IsCountOverNullableColumnSupported(ColumnExpression column, Expression? selector)
        => selector is not SqlExpression;

    private Expression RemapLambda(EnumerableExpression enumerableExpression, LambdaExpression lambdaExpression)
    {
        var body = ReplacingExpressionVisitor.Replace(
            lambdaExpression.Parameters[0], enumerableExpression.Selector, lambdaExpression.Body);

        // Lambdas remapped onto a query source get their owned navigations expanded by the queryable translator, but lambdas over a
        // grouping element are remapped here instead, so expand them now. Without this the navigation fails to bind and the aggregate
        // falls back to a correlated subquery, or throws. Grouping has already been applied to the source, so a dependent that would
        // need a join added to it is left unexpanded.
        return _relationalQueryableTranslator is not null
            && FindSourceSelectExpression(enumerableExpression.Selector) is { } selectExpression
                ? _relationalQueryableTranslator.ExpandSharedTypeEntities(selectExpression, body, allowOwnerJoin: false)
                : body;
    }

    // The grouping element is an entity shaper, or a transparent identifier over several of them when navigation expansion added
    // joins to the grouped source. Anything else yields null and the lambda is left unexpanded.
    private static SelectExpression? FindSourceSelectExpression(Expression selector)
    {
        SelectExpression? result = null;
        var conflicting = false;
        Find(selector);
        return conflicting ? null : result;

        void Find(Expression expression)
        {
            switch (expression)
            {
                case StructuralTypeShaperExpression
                {
                    ValueBufferExpression: ProjectionBindingExpression { QueryExpression: SelectExpression selectExpression }
                }:
                    conflicting |= result is not null && !ReferenceEquals(result, selectExpression);
                    result ??= selectExpression;
                    break;

                case NewExpression newExpression:
                    foreach (var argument in newExpression.Arguments)
                    {
                        Find(argument);
                    }

                    break;

                case MemberInitExpression memberInitExpression:
                    Find(memberInitExpression.NewExpression);
                    foreach (var binding in memberInitExpression.Bindings)
                    {
                        if (binding is MemberAssignment memberAssignment)
                        {
                            Find(memberAssignment.Expression);
                        }
                    }

                    break;
            }
        }
    }

    private EnumerableExpression ProcessSelector(EnumerableExpression enumerableExpression, LambdaExpression lambdaExpression)
        => enumerableExpression.ApplySelector(RemapLambda(enumerableExpression, lambdaExpression));

    private EnumerableExpression? ProcessOrderByThenBy(
        EnumerableExpression enumerableExpression,
        LambdaExpression lambdaExpression,
        bool thenBy,
        bool ascending)
    {
        var lambdaBody = RemapLambda(enumerableExpression, lambdaExpression);
        if (TranslateAggregateArgument(lambdaBody) is not SqlExpression keySelector)
        {
            return null;
        }

        var orderingExpression = new OrderingExpression(keySelector, ascending);
        return thenBy
            ? enumerableExpression.AppendOrdering(orderingExpression)
            : enumerableExpression.ApplyOrdering(orderingExpression);
    }

    private EnumerableExpression? ProcessPredicate(EnumerableExpression enumerableExpression, LambdaExpression lambdaExpression)
        => TranslateAggregateArgument(RemapLambda(enumerableExpression, lambdaExpression)) is SqlExpression predicate
            ? enumerableExpression.ApplyPredicate(predicate)
            : null;

    private static Expression TryRemoveImplicitConvert(Expression expression)
    {
        if (expression is UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } unaryExpression)
        {
            var innerType = unaryExpression.Operand.Type.UnwrapNullableType();
            if (innerType.IsEnum)
            {
                innerType = Enum.GetUnderlyingType(innerType);
            }

            var convertedType = expression.Type.UnwrapNullableType();

            if (innerType == convertedType
                || (convertedType == typeof(int)
                    && (innerType == typeof(byte)
                        || innerType == typeof(sbyte)
                        || innerType == typeof(char)
                        || innerType == typeof(short)
                        || innerType == typeof(ushort))))
            {
                return TryRemoveImplicitConvert(unaryExpression.Operand);
            }
        }

        return expression;
    }

    private static Expression RemoveObjectConvert(Expression expression)
        => expression is UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } unaryExpression
            && unaryExpression.Type == typeof(object)
                ? unaryExpression.Operand
                : expression;

    private static Expression ConvertObjectArrayEqualityComparison(Expression left, Expression right)
    {
        var leftExpressions = ((NewArrayExpression)left).Expressions;
        var rightExpressions = ((NewArrayExpression)right).Expressions;

        return leftExpressions.Zip(
                rightExpressions,
                (l, r) => Infrastructure.ExpressionExtensions.CreateEqualsExpression(l, r))
            .Aggregate(Expression.AndAlso);
    }

    private static bool TryEvaluateToConstant(Expression expression, [NotNullWhen(true)] out SqlConstantExpression? sqlConstantExpression)
    {
        if (CanEvaluate(expression))
        {
            sqlConstantExpression = new SqlConstantExpression(
                Expression.Lambda<Func<object>>(Expression.Convert(expression, typeof(object)))
                    .Compile(preferInterpretation: true)
                    .Invoke(),
                expression.Type,
                typeMapping: null);
            return true;
        }

        sqlConstantExpression = null;
        return false;
    }

    private static bool CanEvaluate(Expression expression)
        => expression switch
        {
            ConstantExpression => true,
            UnaryExpression e => CanEvaluate(e.Operand),
            NewExpression e => e.Arguments.All(CanEvaluate),
            NewArrayExpression e => e.Expressions.All(CanEvaluate),
            MemberInitExpression e => CanEvaluate(e.NewExpression)
                && e.Bindings.All(mb => mb is MemberAssignment memberAssignment && CanEvaluate(memberAssignment.Expression)),
            _ => false
        };

    [DebuggerStepThrough]
    private static bool TranslationFailed(Expression? original, Expression? translation, out SqlExpression? castTranslation)
    {
        if (original != null
            && translation is not SqlExpression)
        {
            castTranslation = null;
            return true;
        }

        castTranslation = translation as SqlExpression;
        return false;
    }

    // The presence condition of an optional dependent sharing its principal's table, guarding the columns it shares with other instances
    // in the row
    private sealed record OptionalDependentGuard(
        IEntityType EntityType,
        ITableBase Table,
        SqlExpression Condition,
        bool IsProjected = false)
    {
        // Over a single-result subquery, the condition is projected by the subquery under this member (see IsProjected)
        public static readonly ProjectionMember ConditionMember
            = new ProjectionMember().Append(typeof(OptionalDependentGuard).GetProperty(nameof(Condition))!);

        public bool Guards(IProperty property)
            => Guards(EntityType, Table, property);

        // A column in another table of a split entity is read through a join on the principal's key, so it's guarded too
        public static bool Guards(IEntityType entityType, ITableBase table, IProperty property)
            => table.FindColumn(property) is null
                ? property.DeclaringType is IEntityType
                : entityType.IsSharedOutsideDependentChain(property, table);

        // A copy of the subquery re-aliases its tables, so take the condition as projected by the copy
        public OptionalDependentGuard Resolve(SelectExpression subquery)
            => IsProjected
                ? this with
                {
                    Condition = (SqlExpression)subquery.GetProjection(new ProjectionBindingExpression(subquery, ConditionMember, typeof(bool)))
                }
                : this;
    }

    [DebuggerDisplay("{DebuggerDisplay(),nq}")]
    private sealed class StructuralTypeReferenceExpression : Expression
    {
        public StructuralTypeReferenceExpression(
            StructuralTypeShaperExpression parameter,
            OptionalDependentGuard? optionalDependentGuard = null)
        {
            Parameter = parameter;
            OptionalDependentGuard = optionalDependentGuard;
            StructuralType = parameter.StructuralType;
        }

        public StructuralTypeReferenceExpression(
            ShapedQueryExpression subquery,
            IReadOnlyDictionary<INavigationBase, Expression>? includedNavigations = null,
            OptionalDependentGuard? optionalDependentGuard = null)
        {
            Subquery = subquery;
            IncludedNavigations = includedNavigations;
            OptionalDependentGuard = optionalDependentGuard;
            StructuralType = ((StructuralTypeShaperExpression)subquery.ShaperExpression).StructuralType;
        }

        private StructuralTypeReferenceExpression(StructuralTypeReferenceExpression typeReference, ITypeBase structuralType)
        {
            Parameter = typeReference.Parameter;
            Subquery = typeReference.Subquery;
            IncludedNavigations = typeReference.IncludedNavigations;
            OptionalDependentGuard = typeReference.OptionalDependentGuard;
            StructuralType = structuralType;
        }

        public new StructuralTypeShaperExpression? Parameter { get; }
        public ShapedQueryExpression? Subquery { get; }

        // For a subquery reference: the navigations the subquery includes, with the shapers of their targets.
        public IReadOnlyDictionary<INavigationBase, Expression>? IncludedNavigations { get; }

        // For a reference to a complex type on an optional dependent sharing its principal's table: the dependent's presence condition.
        public OptionalDependentGuard? OptionalDependentGuard { get; }
        public ITypeBase StructuralType { get; }

        public override Type Type
            => StructuralType.ClrType;

        public override ExpressionType NodeType
            => ExpressionType.Extension;

        public Expression Convert(Type type)
            => type == typeof(object) // Ignore object conversion
                || type.IsAssignableFrom(Type)
                    ? this
                    : StructuralType is IEntityType entityType
                    && entityType.GetDerivedTypes().FirstOrDefault(et => et.ClrType == type) is { } derivedEntityType
                        ? new StructuralTypeReferenceExpression(this, derivedEntityType)
                        : QueryCompilationContext.NotTranslatedExpression;

        private string DebuggerDisplay()
            => this switch
            {
                { Parameter: not null } => Parameter.DebuggerDisplay(),
                { Subquery: not null } => ExpressionPrinter.Print(Subquery!),
                _ => throw new UnreachableException()
            };
    }
}
