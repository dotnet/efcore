// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using ExpressionExtensions = Microsoft.EntityFrameworkCore.Infrastructure.ExpressionExtensions;

namespace Microsoft.EntityFrameworkCore.Query.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public class QueryableMethodNormalizingExpressionVisitor : ExpressionVisitor
{
    private static readonly bool UseOldBehavior37081 =
        AppContext.TryGetSwitch("Microsoft.EntityFrameworkCore.Issue37081", out var enabled) && enabled;

    private readonly QueryCompilationContext _queryCompilationContext;
    private readonly bool _isEfConstantSupported;
    private readonly SelectManyVerifyingExpressionVisitor _selectManyVerifyingExpressionVisitor = new();
    private readonly GroupJoinConvertingExpressionVisitor _groupJoinConvertingExpressionVisitor = new();

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public QueryableMethodNormalizingExpressionVisitor(QueryCompilationContext queryCompilationContext, bool isEfConstantSupported)
    {
        _queryCompilationContext = queryCompilationContext;
        _isEfConstantSupported = isEfConstantSupported;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual Expression Normalize(Expression expression)
    {
        var result = Visit(expression);

        return _groupJoinConvertingExpressionVisitor.Visit(result);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitBinary(BinaryExpression node)
        => node switch
        {
            // Convert array[x] to array.ElementAt(x)
            { NodeType: ExpressionType.ArrayIndex, Left: var source, Right: var index }
                => VisitMethodCall(
                    Expression.Call(EnumerableMethods.ElementAt.MakeGenericMethod(source.Type.GetSequenceType()), source, index)),

            // Convert x.Count > 0 and x.Count != 0 to x.Any()
            {
                NodeType: ExpressionType.GreaterThan or ExpressionType.NotEqual,
                Left: MemberExpression
                {
                    Member: { Name: nameof(ICollection<>.Count), DeclaringType.IsGenericType: true } member,
                    Expression: { } source
                },
                Right: ConstantExpression { Value: 0 }
            }
                when member.DeclaringType.GetGenericTypeDefinition() is var genericTypeDefinition
                && (genericTypeDefinition == typeof(ICollection<>)
                    || genericTypeDefinition.GetInterfaces()
                        .Any(x => x.IsGenericType && x.GetGenericTypeDefinition() == typeof(ICollection<>)))
                => VisitMethodCall(
                    Expression.Call(
                        EnumerableMethods.AnyWithoutPredicate.MakeGenericMethod(source.Type.GetSequenceType()),
                        source)),

            // Same for arrays: convert x.Length > 0 and x.Length != 0 to x.Any()
            {
                NodeType: ExpressionType.GreaterThan or ExpressionType.NotEqual,
                Left: UnaryExpression
                {
                    NodeType: ExpressionType.ArrayLength,
                    Operand: { } source
                },
                Right: ConstantExpression { Value: 0 }
            }
                => VisitMethodCall(
                    Expression.Call(
                        EnumerableMethods.AnyWithoutPredicate.MakeGenericMethod(source.Type.GetSequenceType()),
                        source)),

            _ => base.VisitBinary(node)
        };

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitMethodCall(MethodCallExpression node)
    {
        var method = node.Method;

        // Extract information from query metadata method and prune them
        if (method.DeclaringType == typeof(EntityFrameworkQueryableExtensions)
            && method.IsGenericMethod
            && ExtractQueryMetadata(node) is { } expression)
        {
            return expression;
        }

        if (method.DeclaringType == typeof(EF))
        {
            switch (method.Name)
            {
                case nameof(EF.Constant):
                {
                    if (!_isEfConstantSupported)
                    {
                        throw new InvalidOperationException(CoreStrings.EFConstantNotSupported);
                    }

                    var queryParameter = (QueryParameterExpression)Visit(node.Arguments[0]);
                    return new QueryParameterExpression(
                        queryParameter.Name, queryParameter.Type, translationMode: ParameterTranslationMode.Constant,
                        queryParameter.IsNonNullableReferenceType);
                }

                case nameof(EF.Parameter):
                {
                    return HandleParameter(node, ParameterTranslationMode.Parameter);
                }
            }
        }

        // EF.MultipleParameters is defined in Relational, hence the hardcoded values here.
        if (method is { Name: "MultipleParameters", DeclaringType.FullName: "Microsoft.EntityFrameworkCore.EFExtensions" })
        {
            return HandleParameter(node, ParameterTranslationMode.MultipleParameters);
        }

        // Normalize list[x] to list.ElementAt(x)
        if (node is
            {
                Method:
                {
                    Name: "get_Item",
                    IsStatic: false,
                    DeclaringType: { } declaringType
                },
                Object: { } indexerSource,
                Arguments: [var index]
            }
            && declaringType.GetInterface("IReadOnlyList`1") is not null)
        {
            return VisitMethodCall(
                Expression.Call(
                    EnumerableMethods.ElementAt.MakeGenericMethod(indexerSource.Type.GetSequenceType()),
                    indexerSource,
                    index));
        }

        if (TryNormalizeGroupByResultSelector(node) is { } groupBySelect)
        {
            return VisitMethodCall(groupBySelect);
        }

        node = MarkQueryableProjections(node);

        Expression? visitedExpression = null;
        if (method.DeclaringType == typeof(Enumerable))
        {
            visitedExpression = TryConvertEnumerableToQueryable(node);
        }

        if (method.Name == nameof(ICollection<>.Contains)
            && method.DeclaringType is { IsGenericType: true }
            && (method.DeclaringType.TryGetElementType(typeof(ICollection<>))
                ?? (!UseOldBehavior37081
                    ? method.DeclaringType.TryGetElementType(typeof(IReadOnlyCollection<>))
                    : null)) is { } elementType
            && method.GetParameters() is [{ ParameterType: var parameterType }]
            && parameterType == elementType)
        {
            visitedExpression = TryConvertCollectionContainsToQueryableContains(node, elementType);
        }

        if (method.Name == nameof(List<>.Exists)
            && method.DeclaringType is { IsGenericType: true } existsDeclaringType
            && existsDeclaringType.GetGenericTypeDefinition() == typeof(List<>))
        {
            visitedExpression = TryConvertExistsToQueryableAny(
                node,
                node.Object!,
                node.Arguments[0],
                existsDeclaringType.GetGenericArguments()[0]);
        }

        if (method.Name == nameof(Array.Exists)
            && method.DeclaringType == typeof(Array)
            && method.IsGenericMethod)
        {
            visitedExpression = TryConvertExistsToQueryableAny(
                node,
                node.Arguments[0],
                node.Arguments[1],
                method.GetGenericArguments()[0]);
        }

        if (method.DeclaringType == typeof(EntityFrameworkQueryableExtensions)
            && method.Name is nameof(EntityFrameworkQueryableExtensions.Include)
                or nameof(EntityFrameworkQueryableExtensions.ThenInclude)
                or nameof(EntityFrameworkQueryableExtensions.NotQuiteInclude)
            && node.Arguments[1].TryGetLambdaExpression(out var includeLambda)
            && includeLambda.ReturnType.IsGenericType
            && includeLambda.ReturnType.GetGenericTypeDefinition() == typeof(IOrderedEnumerable<>))
        {
            var source = Visit(node.Arguments[0]);
            var body = Visit(includeLambda.Body);

            // we have to rewrite the lambda to accommodate for IOrderedEnumerable<> into IOrderedQueryable<> conversion
            var lambda = (Expression)Expression.Lambda(body, includeLambda.Parameters);
            if (node.Arguments[1].NodeType == ExpressionType.Quote)
            {
                lambda = Expression.Quote(lambda);
            }

            var genericArguments = node.Method.GetGenericArguments();

            if (body.Type.IsGenericType
                && body.Type.GetGenericTypeDefinition() == typeof(IOrderedQueryable<>))
            {
                genericArguments[^1] = body.Type;
                var newIncludeMethod = node.Method.GetGenericMethodDefinition()
                    .MakeGenericMethod(genericArguments);

                return Expression.Call(newIncludeMethod, source, lambda);
            }

            return node.Update(null, [source, lambda]);
        }

        if (visitedExpression == null)
        {
            visitedExpression = base.VisitMethodCall(node);
        }

        if (visitedExpression is MethodCallExpression visitedMethodCall
            && visitedMethodCall.Method.DeclaringType == typeof(Queryable)
            && visitedMethodCall.Method.IsGenericMethod)
        {
            visitedMethodCall = TryNormalizeOrderAndOrderDescending(visitedMethodCall);
            visitedMethodCall = TryFlattenGroupJoinSelectMany(visitedMethodCall);
            visitedMethodCall = TryNormalizeMaxByMinBy(visitedMethodCall);
            visitedMethodCall = TryNormalizeCountBy(visitedMethodCall);
            visitedMethodCall = TryNormalizeJoinWithoutResultSelector(visitedMethodCall);
            visitedMethodCall = TryNormalizeAppendPrepend(visitedMethodCall);
            visitedMethodCall = TryNormalizeTakeLastSkipLast(visitedMethodCall);
            visitedMethodCall = TryInlineGroupingTransparentIdentifier(visitedMethodCall);

            return visitedMethodCall;
        }

        return visitedExpression;

        Expression HandleParameter(MethodCallExpression methodCallExpression, ParameterTranslationMode parameterTranslationMode)
        {
            var queryParameter = (QueryParameterExpression)Visit(methodCallExpression.Arguments[0]);
            return new QueryParameterExpression(
                queryParameter.Name, queryParameter.Type, parameterTranslationMode,
                queryParameter.IsNonNullableReferenceType);
        }
    }

    // An IQueryable<T> or IOrderedEnumerable<T> can't be materialized, but it can be projected by a selector if it's composed over later,
    // e.g. by the clauses which follow a 'let'. That's only known once navigation expansion has applied the projection,
    // so mark it here; navigation expansion throws if it's still in the projection by then.
    private static MethodCallExpression MarkQueryableProjections(MethodCallExpression node)
    {
        // FullJoin has a comparer after its result selector
        var selectorIndex = node.Arguments.Count - (node.Method.Name == nameof(Queryable.FullJoin) ? 2 : 1);

        if ((node.Method.DeclaringType != typeof(Queryable) && node.Method.DeclaringType != typeof(Enumerable))
            || node.Method.Name is not (nameof(Queryable.Select)
                or nameof(Queryable.SelectMany)
                or nameof(Queryable.Join)
                or nameof(Queryable.GroupJoin)
                or nameof(Queryable.LeftJoin)
                or nameof(Queryable.RightJoin)
                or nameof(Queryable.FullJoin))
            || !node.Arguments[selectorIndex].TryGetLambdaExpression(out var selector)
            // The result of a collection selector is flattened rather than projected
            || (node.Method.Name == nameof(Queryable.SelectMany) && node.Arguments.Count == 2))
        {
            return node;
        }

        var body = Mark(selector.Body, selector.ReturnType);
        if (body == selector.Body)
        {
            return node;
        }

        Expression newSelector = Expression.Lambda(selector.Type, body, selector.Parameters);
        if (node.Arguments[selectorIndex].NodeType == ExpressionType.Quote)
        {
            newSelector = Expression.Quote(newSelector);
        }

        return node.Update(node.Object, node.Arguments.Select((a, i) => i == selectorIndex ? newSelector : a));

        Expression Mark(Expression expression, Type targetType)
            => expression switch
            {
                NewExpression newExpression
                    => newExpression.Update(
                        newExpression.Arguments.Select(
                            (a, i) => Mark(a, newExpression.Constructor!.GetParameters()[i].ParameterType))),

                MemberInitExpression memberInitExpression
                    => memberInitExpression.Update(
                        (NewExpression)Mark(memberInitExpression.NewExpression, memberInitExpression.Type),
                        memberInitExpression.Bindings.Select(b => b is MemberAssignment memberAssignment
                            ? memberAssignment.Update(Mark(memberAssignment.Expression, memberAssignment.Member.GetMemberType()))
                            : b)),

                ConstantExpression { Value: null } => expression,

                // Mark the branches separately: they keep their type that way, and either can be null
                ConditionalExpression conditionalExpression when GetQueryableElementType(expression.Type) != null
                    => QueryableProjectionExpression.ConvertForAssignment(
                        Expression.Condition(
                            conditionalExpression.Test,
                            Mark(conditionalExpression.IfTrue, expression.Type),
                            Mark(conditionalExpression.IfFalse, expression.Type),
                            expression.Type),
                        targetType),

                _ when GetQueryableElementType(expression.Type) != null
                    => QueryableProjectionExpression.ConvertForAssignment(
                        new QueryableProjectionExpression(expression, selector.Parameters), targetType),

                _ => expression
            };
    }

    private static Type? GetQueryableElementType(Type type)
        => type.TryGetElementType(typeof(IOrderedEnumerable<>)) ?? type.TryGetElementType(typeof(IQueryable<>));

    private Expression? ExtractQueryMetadata(MethodCallExpression methodCallExpression)
    {
        // We visit innerQueryable first so that we can get information in the same order operators are applied.
        var method = methodCallExpression.Method;
        if (method.DeclaringType == typeof(EntityFrameworkQueryableExtensions))
        {
            switch (method.Name)
            {
                case nameof(EntityFrameworkQueryableExtensions.AsTracking):
                {
                    var visitedExpression = Visit(methodCallExpression.Arguments[0]);
                    _queryCompilationContext.QueryTrackingBehavior = QueryTrackingBehavior.TrackAll;
                    return visitedExpression;
                }

                case nameof(EntityFrameworkQueryableExtensions.AsNoTracking):
                {
                    var visitedExpression = Visit(methodCallExpression.Arguments[0]);
                    _queryCompilationContext.QueryTrackingBehavior = QueryTrackingBehavior.NoTracking;
                    return visitedExpression;
                }

                case nameof(EntityFrameworkQueryableExtensions.AsNoTrackingWithIdentityResolution):
                {
                    var visitedExpression = Visit(methodCallExpression.Arguments[0]);
                    _queryCompilationContext.QueryTrackingBehavior = QueryTrackingBehavior.NoTrackingWithIdentityResolution;
                    return visitedExpression;
                }

                case nameof(EntityFrameworkQueryableExtensions.TagWith):
                {
                    var visitedExpression = Visit(methodCallExpression.Arguments[0]);
                    _queryCompilationContext.AddTag(methodCallExpression.Arguments[1].GetConstantValue<string>());
                    return visitedExpression;
                }

                case nameof(EntityFrameworkQueryableExtensions.TagWithCallSite):
                {
                    var visitedExpression = Visit(methodCallExpression.Arguments[0]);
                    var filePath = methodCallExpression.Arguments[1].GetConstantValue<string>();
                    var lineNumber = methodCallExpression.Arguments[2].GetConstantValue<int>();
                    _queryCompilationContext.AddTag($"File: {filePath}:{lineNumber}");
                    return visitedExpression;
                }

                // For named query filters
                case nameof(EntityFrameworkQueryableExtensions.IgnoreQueryFilters)
                    when methodCallExpression.Arguments is
                    [
                        var source,
                        ConstantExpression { Value: IReadOnlyCollection<string> filterKeys }
                    ]:
                {
                    var visitedExpression = Visit(source);
                    if (filterKeys?.Count > 0)
                    {
                        _queryCompilationContext.IgnoredQueryFilters ??= [];
                        _queryCompilationContext.IgnoredQueryFilters.UnionWith(filterKeys);
                    }

                    return visitedExpression;
                }

                // For unnamed query filters
                case nameof(EntityFrameworkQueryableExtensions.IgnoreQueryFilters):
                {
                    var visitedExpression = Visit(methodCallExpression.Arguments[0]);
                    _queryCompilationContext.IgnoredQueryFilters = null;
                    _queryCompilationContext.IgnoreQueryFilters = true;
                    return visitedExpression;
                }

                case nameof(EntityFrameworkQueryableExtensions.IgnoreAutoIncludes):
                {
                    var visitedExpression = Visit(methodCallExpression.Arguments[0]);
                    _queryCompilationContext.IgnoreAutoIncludes = true;
                    return visitedExpression;
                }
            }
        }

        return null;
    }

    private Expression TryConvertEnumerableToQueryable(MethodCallExpression methodCallExpression)
    {
        if (methodCallExpression.Method.Name == nameof(Enumerable.SequenceEqual))
        {
            // SequenceEqual is skipped unconditionally because we don't translate it anyway, and it could be over
            // byte[] or other array properties that must not be converted to IQueryable.
            return base.VisitMethodCall(methodCallExpression);
        }

        if (methodCallExpression.Arguments.Count > 0
            && methodCallExpression.Arguments[0] is MemberInitExpression or NewExpression)
        {
            return base.VisitMethodCall(methodCallExpression);
        }

        var arguments = VisitAndConvert(methodCallExpression.Arguments, nameof(VisitMethodCall)).ToArray();

        var enumerableMethod = methodCallExpression.Method;
        var enumerableParameters = enumerableMethod.GetParameters();
        Type[] genericTypeArguments = [];
        if (enumerableMethod.Name is nameof(Enumerable.Min) or nameof(Enumerable.Max))
        {
            genericTypeArguments = new Type[methodCallExpression.Arguments.Count];

            if (!enumerableMethod.IsGenericMethod)
            {
                genericTypeArguments[0] = enumerableMethod.ReturnType;
            }
            else
            {
                var argumentTypes = enumerableMethod.GetGenericArguments();
                if (argumentTypes.Length == genericTypeArguments.Length)
                {
                    genericTypeArguments = argumentTypes;
                }
                else
                {
                    genericTypeArguments[0] = argumentTypes[0];
                    genericTypeArguments[1] = enumerableMethod.ReturnType;
                }
            }
        }
        else if (enumerableMethod.IsGenericMethod)
        {
            genericTypeArguments = enumerableMethod.GetGenericArguments();
        }

        foreach (var method in typeof(Queryable).GetTypeInfo().GetDeclaredMethods(methodCallExpression.Method.Name))
        {
            var queryableMethod = method;
            if (queryableMethod.IsGenericMethod)
            {
                if (genericTypeArguments != null
                    && queryableMethod.GetGenericArguments().Length == genericTypeArguments.Length)
                {
                    queryableMethod = queryableMethod.MakeGenericMethod(genericTypeArguments);
                }
                else
                {
                    continue;
                }
            }

            var queryableParameters = queryableMethod.GetParameters();
            if (enumerableParameters.Length != queryableParameters.Length)
            {
                continue;
            }

            var validMapping = true;
            for (var i = 0; i < enumerableParameters.Length; i++)
            {
                var enumerableParameterType = enumerableParameters[i].ParameterType;
                var queryableParameterType = queryableParameters[i].ParameterType;

                if (enumerableParameterType == queryableParameterType)
                {
                    continue;
                }

                if (CanConvertEnumerableToQueryable(enumerableParameterType, queryableParameterType))
                {
                    var innerArgument = arguments[i];
                    var genericType = innerArgument.Type.GetSequenceType();

                    // If innerArgument has ToList applied to it then unwrap it.
                    // Also preserve generic argument of ToList is applied to different type
                    if (arguments[i].Type.TryGetElementType(typeof(List<>)) != null
                        && arguments[i] is MethodCallExpression { Method.IsGenericMethod: true } toListMethodCallExpression
                        && toListMethodCallExpression.Method.GetGenericMethodDefinition() == EnumerableMethods.ToList)
                    {
                        genericType = toListMethodCallExpression.Method.GetGenericArguments()[0];
                        innerArgument = toListMethodCallExpression.Arguments[0];
                    }

                    var innerQueryableElementType = innerArgument.Type.TryGetElementType(typeof(IQueryable<>));
                    if (innerQueryableElementType == null
                        || innerQueryableElementType != genericType)
                    {
                        while (innerArgument is UnaryExpression
                            {
                                NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked or ExpressionType.TypeAs
                            } unaryExpression
                               && unaryExpression.Type.TryGetElementType(typeof(IEnumerable<>)) != null)
                        {
                            innerArgument = unaryExpression.Operand;
                        }

                        // ThenBy requires an IOrderedQueryable<T>, e.g. over an IOrderedEnumerable<T> from a 'let'
                        arguments[i] = queryableParameterType.IsGenericType
                            && queryableParameterType.GetGenericTypeDefinition() == typeof(IOrderedQueryable<>)
                                ? Expression.Convert(innerArgument, queryableParameterType)
                                : Expression.Call(
                                    QueryableMethods.AsQueryable.MakeGenericMethod(genericType),
                                    innerArgument);
                    }

                    continue;
                }

                if (queryableParameterType.IsGenericType
                    && queryableParameterType.GetGenericTypeDefinition() == typeof(Expression<>)
                    && queryableParameterType.GetGenericArguments()[0] == enumerableParameterType)
                {
                    continue;
                }

                validMapping = false;
                break;
            }

            if (validMapping)
            {
                return Expression.Call(
                    queryableMethod,
                    arguments.Select(arg => arg is LambdaExpression lambda ? Expression.Quote(lambda) : arg));
            }
        }

        return methodCallExpression.Update(Visit(methodCallExpression.Object), arguments);
    }

    private Expression TryConvertExistsToQueryableAny(
        MethodCallExpression methodCallExpression,
        Expression source,
        Expression predicate,
        Type sourceType)
    {
        if (source is MemberInitExpression or NewExpression)
        {
            return base.VisitMethodCall(methodCallExpression);
        }

        // List<T>.Exists and Array.Exists take a Predicate<T>; rewrite the lambda to Func<T, bool> so it matches
        // Queryable.Any's Expression<Func<T, bool>> parameter.
        if (predicate is not LambdaExpression predicateLambda)
        {
            return base.VisitMethodCall(methodCallExpression);
        }

        var rewrittenPredicate = Expression.Lambda(
            typeof(Func<,>).MakeGenericType(sourceType, typeof(bool)),
            predicateLambda.Body,
            predicateLambda.Parameters);

        return VisitMethodCall(
            Expression.Call(
                QueryableMethods.AnyWithPredicate.MakeGenericMethod(sourceType),
                Expression.Call(
                    QueryableMethods.AsQueryable.MakeGenericMethod(sourceType),
                    source),
                Expression.Quote(rewrittenPredicate)));
    }

    private Expression TryConvertCollectionContainsToQueryableContains(
        MethodCallExpression methodCallExpression,
        Type sourceType)
    {
        if (methodCallExpression.Object is MemberInitExpression or NewExpression)
        {
            return base.VisitMethodCall(methodCallExpression);
        }

        var objectExpression = methodCallExpression.Object!.Type.IsValueType
            ? Expression.Convert(methodCallExpression.Object!, typeof(IEnumerable<>).MakeGenericType(sourceType))
            : methodCallExpression.Object!;

        return VisitMethodCall(
            Expression.Call(
                QueryableMethods.Contains.MakeGenericMethod(sourceType),
                Expression.Call(
                    QueryableMethods.AsQueryable.MakeGenericMethod(sourceType),
                    objectExpression),
                methodCallExpression.Arguments[0]));
    }

    private static bool CanConvertEnumerableToQueryable(Type enumerableType, Type queryableType)
    {
        if (enumerableType == typeof(IEnumerable)
            && queryableType == typeof(IQueryable))
        {
            return true;
        }

        if (!enumerableType.IsGenericType
            || !queryableType.IsGenericType
            || !enumerableType.GetGenericArguments().SequenceEqual(queryableType.GetGenericArguments()))
        {
            return false;
        }

        enumerableType = enumerableType.GetGenericTypeDefinition();
        queryableType = queryableType.GetGenericTypeDefinition();

        return (enumerableType == typeof(IEnumerable<>) && queryableType == typeof(IQueryable<>))
            || (enumerableType == typeof(IOrderedEnumerable<>) && queryableType == typeof(IOrderedQueryable<>));
    }

    private MethodCallExpression TryNormalizeOrderAndOrderDescending(MethodCallExpression methodCallExpression)
    {
        var genericMethod = methodCallExpression.Method.GetGenericMethodDefinition();
        if (genericMethod == QueryableMethods.Order
            || genericMethod == QueryableMethods.OrderDescending)
        {
            var sourceType = methodCallExpression.Method.GetGenericArguments()[0];
            var parameter = Expression.Parameter(sourceType);

            return Expression.Call(
                genericMethod == QueryableMethods.Order
                    ? QueryableMethods.OrderBy.MakeGenericMethod(sourceType, sourceType)
                    : QueryableMethods.OrderByDescending.MakeGenericMethod(sourceType, sourceType),
                methodCallExpression.Arguments[0],
                Expression.Quote(Expression.Lambda(parameter, parameter)));
        }

        return methodCallExpression;
    }

    private MethodCallExpression TryFlattenGroupJoinSelectMany(MethodCallExpression methodCallExpression)
    {
        switch (methodCallExpression)
        {
            case
            {
                Method: { Name: nameof(Queryable.SelectMany), IsGenericMethod: true } selectManyMethod,
                Arguments:
                    [
                        MethodCallExpression
                    {
                        Method: { Name: nameof(QueryableMethods.GroupJoin), IsGenericMethod: true } groupJoinMethod,
                        Arguments: { Count: 5 } groupJoinArguments
                    },
                        _,
                        _
                    ] selectManyArguments
            }
                when selectManyMethod.GetGenericMethodDefinition() == QueryableMethods.SelectManyWithCollectionSelector
                && groupJoinMethod.GetGenericMethodDefinition() == QueryableMethods.GroupJoin:
            {
                var outer = groupJoinArguments[0];
                var inner = groupJoinArguments[1];
                var outerKeySelector = groupJoinArguments[2].UnwrapLambdaFromQuote();
                var innerKeySelector = groupJoinArguments[3].UnwrapLambdaFromQuote();
                var groupJoinResultSelector = groupJoinArguments[4].UnwrapLambdaFromQuote();

                var selectManyCollectionSelector = selectManyArguments[1].UnwrapLambdaFromQuote();
                var selectManyResultSelector = selectManyArguments[2].UnwrapLambdaFromQuote();

                var collectionSelectorBody = selectManyCollectionSelector.Body;
                var defaultIfEmpty = false;

                if (collectionSelectorBody is MethodCallExpression { Method.IsGenericMethod: true } collectionEndingMethod
                    && collectionEndingMethod.Method.GetGenericMethodDefinition() == QueryableMethods.DefaultIfEmptyWithoutArgument)
                {
                    defaultIfEmpty = true;
                    collectionSelectorBody = collectionEndingMethod.Arguments[0];
                }

                collectionSelectorBody = ReplacingExpressionVisitor.Replace(
                    selectManyCollectionSelector.Parameters[0],
                    groupJoinResultSelector.Body,
                    collectionSelectorBody);

                var correlatedCollectionSelector = _selectManyVerifyingExpressionVisitor
                    .VerifyCollectionSelector(
                        collectionSelectorBody, groupJoinResultSelector.Parameters[1]);

                if (!correlatedCollectionSelector)
                {
                    inner = Visit(
                        ReplacingExpressionVisitor.Replace(
                            groupJoinResultSelector.Parameters[1], inner, collectionSelectorBody));

                    if (inner is MethodCallExpression { Method.IsGenericMethod: true } innerMethodCall
                        && innerMethodCall.Method.GetGenericMethodDefinition() == QueryableMethods.AsQueryable
                        && innerMethodCall.Type == innerMethodCall.Arguments[0].Type)
                    {
                        // Remove redundant AsQueryable.
                        // It is fine to leave it in the tree since it is no-op
                        inner = innerMethodCall.Arguments[0];
                    }

                    var resultSelectorBody = ReplacingExpressionVisitor.Replace(
                        selectManyResultSelector.Parameters[0],
                        groupJoinResultSelector.Body,
                        selectManyResultSelector.Body);

                    var resultSelector = Expression.Lambda(
                        resultSelectorBody,
                        groupJoinResultSelector.Parameters[0],
                        selectManyResultSelector.Parameters[1]);
                    var genericArguments = groupJoinMethod.GetGenericArguments();
                    genericArguments[^1] = resultSelector.ReturnType;

                    return Expression.Call(
                        (defaultIfEmpty ? QueryableMethods.LeftJoin : QueryableMethods.Join).MakeGenericMethod(
                            genericArguments),
                        outer, inner, outerKeySelector, innerKeySelector, resultSelector);
                }

                break;
                // TODO: Convert correlated patterns to SelectMany
                //else
                //{
                //    var outerParameter = outerKeySelector.Parameters[0];
                //    var innerParameter = innerKeySelector.Parameters[0];
                //    var correlationPredicate = Expression.Equal(
                //        outerKeySelector.Body,
                //        innerKeySelector.Body);

                //    inner = Expression.Call(
                //        QueryableMethods.Where.MakeGenericMethod(inner.Type.GetSequenceType()),
                //        inner,
                //        Expression.Quote(Expression.Lambda(correlationPredicate, innerParameter)));

                //    inner = ReplacingExpressionVisitor.Replace(
                //        groupJoinResultSelector.Parameters[1],
                //        inner,
                //        collectionSelectorBody);

                //    inner = Expression.Quote(Expression.Lambda(inner, outerParameter));

                //    var resultSelectorBody = ReplacingExpressionVisitor.Replace(
                //        selectManyResultSelector.Parameters[0],
                //        groupJoinResultSelector.Body,
                //        selectManyResultSelector.Body);

                //    var resultSelector = Expression.Lambda(
                //        resultSelectorBody,
                //        groupJoinResultSelector.Parameters[0],
                //        selectManyResultSelector.Parameters[1]);
                //}
            }

            case
            {
                Method: { Name: nameof(Queryable.SelectMany), IsGenericMethod: true } selectManyMethod,
                Arguments:
                    [
                        MethodCallExpression
                    {
                        Method: { Name: nameof(QueryableMethods.GroupJoin), IsGenericMethod: true } groupJoinMethod,
                        Arguments: { Count: 5 } groupJoinArguments
                    },
                        _
                    ] selectManyArguments
            }
                when selectManyMethod.GetGenericMethodDefinition() == QueryableMethods.SelectManyWithoutCollectionSelector
                && groupJoinMethod.GetGenericMethodDefinition() == QueryableMethods.GroupJoin:
            {
                var outer = groupJoinArguments[0];
                var inner = groupJoinArguments[1];
                var outerKeySelector = groupJoinArguments[2].UnwrapLambdaFromQuote();
                var innerKeySelector = groupJoinArguments[3].UnwrapLambdaFromQuote();
                var groupJoinResultSelector = groupJoinArguments[4].UnwrapLambdaFromQuote();

                var selectManyResultSelector = selectManyArguments[1].UnwrapLambdaFromQuote();

                var groupJoinResultSelectorBody = groupJoinResultSelector.Body;
                var defaultIfEmpty = false;

                if (groupJoinResultSelectorBody is MethodCallExpression { Method.IsGenericMethod: true } collectionEndingMethod
                    && collectionEndingMethod.Method.GetGenericMethodDefinition() == QueryableMethods.DefaultIfEmptyWithoutArgument)
                {
                    defaultIfEmpty = true;
                    groupJoinResultSelectorBody = collectionEndingMethod.Arguments[0];
                }

                var correlatedCollectionSelector = _selectManyVerifyingExpressionVisitor
                    .VerifyCollectionSelector(
                        groupJoinResultSelectorBody, groupJoinResultSelector.Parameters[1]);

                if (!correlatedCollectionSelector)
                {
                    inner = ReplacingExpressionVisitor.Replace(
                        groupJoinResultSelector.Parameters[1],
                        inner,
                        groupJoinResultSelectorBody);

                    inner = ReplacingExpressionVisitor.Replace(
                        selectManyResultSelector.Parameters[0],
                        inner,
                        selectManyResultSelector.Body);

                    inner = Visit(inner);

                    var resultSelector = Expression.Lambda(
                        innerKeySelector.Parameters[0],
                        groupJoinResultSelector.Parameters[0],
                        innerKeySelector.Parameters[0]);

                    var genericArguments = groupJoinMethod.GetGenericArguments();
                    genericArguments[^1] = resultSelector.ReturnType;

                    return Expression.Call(
                        (defaultIfEmpty ? QueryableMethods.LeftJoin : QueryableMethods.Join).MakeGenericMethod(
                            genericArguments),
                        outer, inner, outerKeySelector, innerKeySelector, resultSelector);
                }

                break;
            }
        }

        return methodCallExpression;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual MethodCallExpression TryNormalizeMaxByMinBy(MethodCallExpression methodCallExpression)
    {
        /*
            MinBy(x => x.Prop) --> OrderBy(x => x.Prop).First/FirstOrDefault()
            MaxBy(x => x.Prop) --> OrderByDescending(x => x.Prop).First/FirstOrDefault()

            MaxBy/MinBy(x => new { x.Prop, x.Prop2 }) --> OrderBy/Descending(x => x.Prop).ThenBy/Descending(x.Prop2).First/OrDefault()
        */

        var genericMethod = methodCallExpression.Method.GetGenericMethodDefinition();
        if (genericMethod == QueryableMethods.MinBy
            || genericMethod == QueryableMethods.MaxBy)
        {
            var sourceType = methodCallExpression.Method.GetGenericArguments()[0];

            var keySelector = methodCallExpression.Arguments[1].UnwrapLambdaFromQuote();

            // {Min,Max}By return null for empty sets when the source is nullable, and throw for
            // non-nullable (this is the same as the Min/Max behavior).
            // Mimic this by using FirstOrDefault/First.

            var firstMethod = sourceType.IsNullableType()
                ? QueryableMethods.FirstOrDefaultWithoutPredicate
                : QueryableMethods.FirstWithoutPredicate;

            var orderingMethod = genericMethod == QueryableMethods.MinBy
                ? QueryableMethods.OrderBy
                : QueryableMethods.OrderByDescending;

            var source = methodCallExpression.Arguments[0];
            var keyExpression = keySelector.Body;
            if (keyExpression is UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked, Method: null } conversion
                && !conversion.Operand.Type.IsNullableType())
            {
                keyExpression = conversion.Operand;
            }

            var ordered = keyExpression.Type.IsNullableType()
                ? Expression.Call(
                    genericMethod == QueryableMethods.MinBy
                        ? QueryableMethods.ThenBy.MakeGenericMethod(sourceType, keySelector.ReturnType)
                        : QueryableMethods.ThenByDescending.MakeGenericMethod(sourceType, keySelector.ReturnType),
                    Expression.Call(
                        QueryableMethods.OrderBy.MakeGenericMethod(sourceType, typeof(bool)),
                        source,
                        Expression.Quote(Expression.Lambda(
                            Expression.Equal(keySelector.Body, Expression.Constant(null, keySelector.ReturnType)), keySelector.Parameters))),
                    Expression.Quote(keySelector))
                : Expression.Call(orderingMethod.MakeGenericMethod(sourceType, keySelector.ReturnType), source, Expression.Quote(keySelector));

            var sourceOrderings = new Stack<(MethodInfo Method, LambdaExpression KeySelector)>();
            var orderingSource = source;
            while (orderingSource is MethodCallExpression { Method.IsGenericMethod: true } sourceCall)
            {
                var sourceMethod = sourceCall.Method.GetGenericMethodDefinition();
                if (sourceMethod == QueryableMethods.OrderBy
                    || sourceMethod == QueryableMethods.OrderByDescending
                    || sourceMethod == QueryableMethods.ThenBy
                    || sourceMethod == QueryableMethods.ThenByDescending)
                {
                    sourceOrderings.Push(
                        (sourceMethod == QueryableMethods.OrderBy || sourceMethod == QueryableMethods.ThenBy
                            ? QueryableMethods.ThenBy
                            : QueryableMethods.ThenByDescending,
                            sourceCall.Arguments[1].UnwrapLambdaFromQuote()));
                    if (sourceMethod == QueryableMethods.OrderBy || sourceMethod == QueryableMethods.OrderByDescending)
                    {
                        break;
                    }
                }
                else if (sourceMethod != QueryableMethods.Where
                         && sourceMethod != QueryableMethods.Skip
                         && sourceMethod != QueryableMethods.Take)
                {
                    break;
                }

                orderingSource = sourceCall.Arguments[0];
            }

            foreach (var (method, selector) in sourceOrderings)
            {
                ordered = Expression.Call(
                    method.MakeGenericMethod(sourceType, selector.ReturnType), ordered, Expression.Quote(selector));
            }

            return Expression.Call(firstMethod.MakeGenericMethod(sourceType), ordered);
        }

        return methodCallExpression;
    }

    private MethodCallExpression TryNormalizeCountBy(MethodCallExpression methodCallExpression)
    {
        /*
            CountBy(x => x.Prop) --> GroupBy(x => x.Prop).Select(g => new KeyValuePair<TKey, int>(g.Key, g.Count()))
        */

        // A custom key comparer can't be translated, so CountBy is left as is and fails translation (as GroupBy with a comparer does).
        if (methodCallExpression.Method.GetGenericMethodDefinition() == QueryableMethods.CountBy
            && methodCallExpression.Arguments[2] is ConstantExpression { Value: null })
        {
            var genericArguments = methodCallExpression.Method.GetGenericArguments();
            var sourceType = genericArguments[0];
            var keyType = genericArguments[1];

            var groupingType = typeof(IGrouping<,>).MakeGenericType(keyType, sourceType);
            var resultType = typeof(KeyValuePair<,>).MakeGenericType(keyType, typeof(int));

            var groupingParameter = Expression.Parameter(groupingType, "g");

            // Specify the Key and Value members, so that operators composed over the result (e.g. OrderBy(kv => kv.Value)) can be
            // bound to the grouping key and the count. The count is created in its normalized form (g.AsQueryable().Count()), since
            // this visitor doesn't visit the expressions it creates.
            var resultSelector = Expression.Lambda(
                Expression.New(
                    resultType.GetConstructor([keyType, typeof(int)])!,
                    [
                        Expression.Property(groupingParameter, nameof(IGrouping<,>.Key)),
                        Expression.Call(
                            QueryableMethods.CountWithoutPredicate.MakeGenericMethod(sourceType),
                            Expression.Call(QueryableMethods.AsQueryable.MakeGenericMethod(sourceType), groupingParameter))
                    ],
                    resultType.GetProperty(nameof(KeyValuePair<,>.Key))!,
                    resultType.GetProperty(nameof(KeyValuePair<,>.Value))!),
                groupingParameter);

            return Expression.Call(
                QueryableMethods.Select.MakeGenericMethod(groupingType, resultType),
                Expression.Call(
                    QueryableMethods.GroupByWithKeySelector.MakeGenericMethod(sourceType, keyType),
                    methodCallExpression.Arguments[0],
                    methodCallExpression.Arguments[1]),
                Expression.Quote(resultSelector));
        }

        return methodCallExpression;
    }

    private static MethodCallExpression TryInlineGroupingTransparentIdentifier(MethodCallExpression methodCallExpression)
    {
        /*
            A 'let' clause after 'group ... into g' projects the grouping itself into a transparent identifier, which can't be translated:

            GroupBy(...).Select(g => new { g, x = g.Sum(...) }).Where(t => t.x > 0).OrderBy(t => t.g.Key).Select(t => new { t.g.Key, t.x })

            Inline the transparent identifier into the operators which follow it,
            up to the operator which ends them (a Select, or Any/All/Count/LongCount):

            GroupBy(...).Where(g => g.Sum(...) > 0).OrderBy(g => g.Key).Select(g => new { g.Key, x = g.Sum(...) })
        */

        var genericMethod = methodCallExpression.Method.GetGenericMethodDefinition();
        if (genericMethod != QueryableMethods.Select
            && genericMethod != QueryableMethods.AnyWithoutPredicate
            && genericMethod != QueryableMethods.AnyWithPredicate
            && genericMethod != QueryableMethods.All
            && genericMethod != QueryableMethods.CountWithoutPredicate
            && genericMethod != QueryableMethods.CountWithPredicate
            && genericMethod != QueryableMethods.LongCountWithoutPredicate
            && genericMethod != QueryableMethods.LongCountWithPredicate)
        {
            return methodCallExpression;
        }

        // Find the source of the operators which follow the transparent identifier.
        var source = methodCallExpression.Arguments[0];
        while (source is MethodCallExpression sourceCall && IsInlinedOperator(sourceCall.Method))
        {
            source = sourceCall.Arguments[0];
        }

        if (source is not MethodCallExpression { Method.IsGenericMethod: true } transparentIdentifierSelect
            || transparentIdentifierSelect.Method.GetGenericMethodDefinition() != QueryableMethods.Select
            || transparentIdentifierSelect.Arguments[1].UnwrapLambdaFromQuote() is not
            {
                Parameters: [{ Type.IsGenericType: true } groupingParameter],
                Body: NewExpression { Members: not null }
                    or MemberInitExpression { NewExpression.Arguments.Count: 0 }
                    or QueryableProjectionExpression
            } transparentIdentifierSelector
            || groupingParameter.Type.GetGenericTypeDefinition() != typeof(IGrouping<,>)
            || !ProjectionContains(transparentIdentifierSelector.Body, e => e == groupingParameter || IsQueryable(e))
            // An anonymous type with the grouping and without a queryable is inlined over a row limit as well. Issue #39801.
            || (ComposesOverRowLimit(methodCallExpression)
                && (!IsGroupingInAnonymousType(transparentIdentifierSelector.Body)
                    || ProjectionContains(transparentIdentifierSelector.Body, IsQueryable))))
        {
            return methodCallExpression;
        }

        return Inline(methodCallExpression);

        bool IsGroupingInAnonymousType(Expression expression)
            => expression == groupingParameter
                || (expression is NewExpression { Members: not null } newExpression
                    && newExpression.Arguments.Any(IsGroupingInAnonymousType));

        static bool IsInlinedOperator(MethodInfo method)
            => method.IsGenericMethod
                && method.GetGenericMethodDefinition() is var genericMethod
                && (genericMethod == QueryableMethods.Where
                    || genericMethod == QueryableMethods.OrderBy
                    || genericMethod == QueryableMethods.OrderByDescending
                    || genericMethod == QueryableMethods.ThenBy
                    || genericMethod == QueryableMethods.ThenByDescending
                    || genericMethod == QueryableMethods.Skip
                    || genericMethod == QueryableMethods.Take);

        // Whether an operator is applied to the groups which are left by Skip or Take, before or after the transparent identifier.
        // Those are in a subquery then, and an aggregate which is inlined into the operator would be applied to its rows. Issue #39801.
        static bool ComposesOverRowLimit(MethodCallExpression operatorCall)
        {
            // Nothing is inlined into Count(), and a Select is applied before the subquery is needed
            var nextMethod = operatorCall.Arguments.Count == 1
                ? QueryableMethods.Select
                : operatorCall.Method.GetGenericMethodDefinition();
            var current = operatorCall.Arguments[0];
            while (current is MethodCallExpression { Method: { IsGenericMethod: true } method } call
                   && method.GetGenericMethodDefinition() is var currentMethod
                   && (currentMethod == QueryableMethods.Select || IsInlinedOperator(method)))
            {
                current = call.Arguments[0];
                if (currentMethod == QueryableMethods.Select)
                {
                    continue;
                }

                if (nextMethod != QueryableMethods.Select
                    && (currentMethod == QueryableMethods.Take
                        || (currentMethod == QueryableMethods.Skip && nextMethod != QueryableMethods.Take)))
                {
                    return true;
                }

                nextMethod = currentMethod;
            }

            return false;
        }

        // Applies the operator (and the operators before it, up to the transparent identifier)
        // to the groupings instead of the transparent identifiers.
        // Replacing the parameter of a lambda with the transparent identifier reduces the accesses to its members.
        MethodCallExpression Inline(MethodCallExpression operatorCall)
        {
            var genericArguments = operatorCall.Method.GetGenericArguments();
            genericArguments[0] = groupingParameter.Type;

            var arguments = operatorCall.Arguments.ToArray();
            arguments[0] = (arguments[0] == transparentIdentifierSelect)
                ? transparentIdentifierSelect.Arguments[0]
                : Inline((MethodCallExpression)arguments[0]);

            for (var i = 1; i < arguments.Length; i++)
            {
                if (arguments[i] is UnaryExpression { NodeType: ExpressionType.Quote, Operand: LambdaExpression lambda })
                {
                    // Keep the declared return type of the lambda, which may differ from the type of its body
                    // (e.g. a string key for an Expression<Func<T, object>>).
                    arguments[i] = Expression.Quote(
                        Expression.Lambda(
                            Expression.GetFuncType(groupingParameter.Type, lambda.ReturnType),
                            ReplacingExpressionVisitor.Replace(
                                lambda.Parameters[0], transparentIdentifierSelector.Body, lambda.Body),
                            groupingParameter));
                }
            }

            var method = operatorCall.Method.GetGenericMethodDefinition().MakeGenericMethod(genericArguments);
            return Expression.Call(method, arguments);
        }
    }

    // Whether a projection contains an expression, possibly within a nested transparent identifier
    // (as generated by multiple 'let' clauses).
    private static bool ProjectionContains(Expression projection, Func<Expression, bool> predicate)
        => projection switch
        {
            NewExpression { Members: not null } newExpression
                => newExpression.Arguments.Any(a => ProjectionContains(a, predicate)),

            MemberInitExpression { NewExpression.Arguments.Count: 0 } memberInitExpression
                => memberInitExpression.Bindings.Any(
                    b => b is MemberAssignment memberAssignment && ProjectionContains(memberAssignment.Expression, predicate)),

            _ => predicate(projection)
        };

    // The queryable is converted if it's assigned to e.g. an IEnumerable<T> member
    private static bool IsQueryable(Expression expression)
        => GetQueryableElementType(expression.UnwrapTypeConversion(out _).Type) != null;

    // Projects a queryable from a Select instead, where it can be composed over:
    // GroupBy(k, (key, g) => new { key, Ordered = g.OrderBy(...) }) -> GroupBy(k).Select(g => new { g.Key, Ordered = g.OrderBy(...) })
    private static MethodCallExpression? TryNormalizeGroupByResultSelector(MethodCallExpression methodCallExpression)
    {
        if (!methodCallExpression.Method.IsGenericMethod)
        {
            return null;
        }

        var genericMethod = methodCallExpression.Method.GetGenericMethodDefinition();
        var (groupByMethod, selectMethod) =
            genericMethod == QueryableMethods.GroupByWithKeyResultSelector
                ? (QueryableMethods.GroupByWithKeySelector, QueryableMethods.Select)
                : genericMethod == QueryableMethods.GroupByWithKeyElementResultSelector
                    ? (QueryableMethods.GroupByWithKeyElementSelector, QueryableMethods.Select)
                    : genericMethod == EnumerableMethods.GroupByWithKeyResultSelector
                        ? (EnumerableMethods.GroupByWithKeySelector, EnumerableMethods.Select)
                        : genericMethod == EnumerableMethods.GroupByWithKeyElementResultSelector
                            ? (EnumerableMethods.GroupByWithKeyElementSelector, EnumerableMethods.Select)
                            : default;

        if (groupByMethod == null
            || !methodCallExpression.Arguments[^1].TryGetLambdaExpression(out var resultSelector)
            || !ProjectionContains(resultSelector.Body, IsQueryable))
        {
            return null;
        }

        var groupBy = Expression.Call(
            groupByMethod.MakeGenericMethod(methodCallExpression.Method.GetGenericArguments()[..^1]),
            methodCallExpression.Arguments.SkipLast(1));

        var grouping = Expression.Parameter(groupBy.Type.GetSequenceType(), resultSelector.Parameters[1].Name);
        var selectorBody = new ReplacingExpressionVisitor(
                resultSelector.Parameters,
                [Expression.Property(grouping, nameof(IGrouping<,>.Key)), grouping])
            .Visit(resultSelector.Body);

        return Expression.Call(
            selectMethod.MakeGenericMethod(grouping.Type, resultSelector.ReturnType),
            groupBy,
            Expression.Lambda(
                Expression.GetFuncType(grouping.Type, resultSelector.ReturnType), selectorBody, grouping));
    }

    private static MethodCallExpression TryNormalizeJoinWithoutResultSelector(MethodCallExpression methodCallExpression)
    {
        /*
            Join(inner, o => o.Key, i => i.Key) --> Join(inner, o => o.Key, i => i.Key, (o, i) => new ValueTuple<TOuter, TInner>(o, i))

            The same applies to LeftJoin, RightJoin and FullJoin.
        */

        var genericMethod = methodCallExpression.Method.GetGenericMethodDefinition();
        MethodInfo joinMethod;
        if (genericMethod == QueryableMethods.JoinWithoutResultSelector)
        {
            joinMethod = QueryableMethods.Join;
        }
        else if (genericMethod == QueryableMethods.LeftJoinWithoutResultSelector)
        {
            joinMethod = QueryableMethods.LeftJoin;
        }
        else if (genericMethod == QueryableMethods.RightJoinWithoutResultSelector)
        {
            joinMethod = QueryableMethods.RightJoin;
        }
        else if (genericMethod == QueryableMethods.FullJoinWithoutResultSelector)
        {
            joinMethod = QueryableMethods.FullJoin;
        }
        else
        {
            return methodCallExpression;
        }

        // A custom comparer can't be translated; leave the call as-is so that it fails translation.
        var comparer = methodCallExpression.Arguments[4];
        if (comparer is not ConstantExpression { Value: null })
        {
            return methodCallExpression;
        }

        var genericArguments = methodCallExpression.Method.GetGenericArguments();
        var (outerType, innerType, keyType) = (genericArguments[0], genericArguments[1], genericArguments[2]);
        var tupleType = typeof(ValueTuple<,>).MakeGenericType(outerType, innerType);
        var outerParameter = Expression.Parameter(outerType, "outer");
        var innerParameter = Expression.Parameter(innerType, "inner");
        var resultSelector = Expression.Lambda(
            Expression.New(tupleType.GetConstructor([outerType, innerType])!, outerParameter, innerParameter),
            outerParameter,
            innerParameter);

        Expression[] arguments =
        [
            methodCallExpression.Arguments[0],
            methodCallExpression.Arguments[1],
            methodCallExpression.Arguments[2],
            methodCallExpression.Arguments[3],
            Expression.Quote(resultSelector)
        ];

        // Unlike Join/LeftJoin/RightJoin, Queryable.FullJoin only has an overload with a trailing (optional) comparer.
        if (joinMethod == QueryableMethods.FullJoin)
        {
            arguments = [.. arguments, comparer];
        }

        return Expression.Call(joinMethod.MakeGenericMethod(outerType, innerType, keyType, tupleType), arguments);
    }

    private static MethodCallExpression TryNormalizeAppendPrepend(MethodCallExpression methodCallExpression)
    {
        /*
            Append(element) --> Concat(new[] { element })
            Prepend(element) --> new[] { element }.AsQueryable().Concat(source)

            The single-element array is later converted to an inline query root by the query root processor (e.g. VALUES on
            relational databases), so the result gets translated like any other Concat.
        */

        var genericMethod = methodCallExpression.Method.GetGenericMethodDefinition();
        if (genericMethod != QueryableMethods.Append
            && genericMethod != QueryableMethods.Prepend)
        {
            return methodCallExpression;
        }

        var elementType = methodCallExpression.Method.GetGenericArguments()[0];
        var source = methodCallExpression.Arguments[0];
        var elementArray = Expression.NewArrayInit(elementType, methodCallExpression.Arguments[1]);
        var concatMethod = QueryableMethods.Concat.MakeGenericMethod(elementType);

        return genericMethod == QueryableMethods.Append
            ? Expression.Call(concatMethod, source, elementArray)
            : Expression.Call(
                concatMethod,
                Expression.Call(QueryableMethods.AsQueryable.MakeGenericMethod(elementType), elementArray),
                source);
    }

    private static MethodCallExpression TryNormalizeTakeLastSkipLast(MethodCallExpression methodCallExpression)
    {
        /*
            TakeLast(count) --> Reverse().Take(count).Reverse()
            SkipLast(count) --> Reverse().Skip(count).Reverse()

            As with Last, the source must be ordered for providers that translate Reverse by inverting the existing orderings.
        */

        var genericMethod = methodCallExpression.Method.GetGenericMethodDefinition();
        MethodInfo rowLimitingMethod;
        if (genericMethod == QueryableMethods.TakeLast)
        {
            rowLimitingMethod = QueryableMethods.Take;
        }
        else if (genericMethod == QueryableMethods.SkipLast)
        {
            rowLimitingMethod = QueryableMethods.Skip;
        }
        else
        {
            return methodCallExpression;
        }

        var elementType = methodCallExpression.Method.GetGenericArguments()[0];
        var reverseMethod = QueryableMethods.Reverse.MakeGenericMethod(elementType);

        return Expression.Call(
            reverseMethod,
            Expression.Call(
                rowLimitingMethod.MakeGenericMethod(elementType),
                Expression.Call(reverseMethod, methodCallExpression.Arguments[0]),
                methodCallExpression.Arguments[1]));
    }

    private sealed class GroupJoinConvertingExpressionVisitor : ExpressionVisitor
    {
        protected override Expression VisitMethodCall(MethodCallExpression node)
        {
            if (node.Method.DeclaringType == typeof(Queryable)
                && node.Method.IsGenericMethod
                && node.Method.GetGenericMethodDefinition() == QueryableMethods.GroupJoin)
            {
                var genericArguments = node.Method.GetGenericArguments();
                var outerSource = node.Arguments[0];
                var innerSource = node.Arguments[1];
                var outerKeySelector = node.Arguments[2].UnwrapLambdaFromQuote();
                var innerKeySelector = node.Arguments[3].UnwrapLambdaFromQuote();
                var resultSelector = node.Arguments[4].UnwrapLambdaFromQuote();

                if (innerSource.Type.IsGenericType
                    && innerSource.Type.GetGenericTypeDefinition() != typeof(IQueryable<>))
                {
                    // In case of collection navigation it can be of enumerable or other type.
                    innerSource = Expression.Call(
                        QueryableMethods.AsQueryable.MakeGenericMethod(innerSource.Type.GetSequenceType()),
                        innerSource);
                }

                Expression correlationPredicate;
                if (outerKeySelector.Body is NewExpression { Arguments: { } outerArguments }
                    && innerKeySelector.Body is NewExpression { Arguments: { } innerArguments }
                    && outerArguments.Count == innerArguments.Count
                    && outerArguments.Count > 0)
                {
                    Expression? outerNotEqualsNull = null;
                    Expression? outerEqualsInner = null;
                    for (var i = 0; i < outerArguments.Count; i++)
                    {
                        var outerArgumentNotEqualsNull = ExpressionExtensions.CreateEqualsExpression(
                            outerArguments[i], Expression.Constant(null), negated: true);
                        var outerArgumentEqualsInnerArgument =
                            ExpressionExtensions.CreateEqualsExpression(outerArguments[i], innerArguments[i]);

                        if (i == 0)
                        {
                            outerNotEqualsNull = outerArgumentNotEqualsNull;
                            outerEqualsInner = outerArgumentEqualsInnerArgument;
                        }
                        else
                        {
                            outerNotEqualsNull = Expression.AndAlso(outerNotEqualsNull!, outerArgumentNotEqualsNull);
                            outerEqualsInner = Expression.AndAlso(outerEqualsInner!, outerArgumentEqualsInnerArgument);
                        }
                    }

                    correlationPredicate = ReplacingExpressionVisitor.Replace(
                        outerKeySelector.Parameters[0],
                        resultSelector.Parameters[0],
                        Expression.AndAlso(
                            outerNotEqualsNull!,
                            outerEqualsInner!));
                }
                else
                {
                    correlationPredicate = ReplacingExpressionVisitor.Replace(
                        outerKeySelector.Parameters[0],
                        resultSelector.Parameters[0],
                        Expression.AndAlso(
                            ExpressionExtensions.CreateEqualsExpression(
                                outerKeySelector.Body,
                                Expression.Constant(null),
                                negated: true),
                            ExpressionExtensions.CreateEqualsExpression(
                                outerKeySelector.Body,
                                innerKeySelector.Body)));
                }

                innerSource = Expression.Call(
                    QueryableMethods.Where.MakeGenericMethod(genericArguments[1]),
                    innerSource,
                    Expression.Quote(
                        Expression.Lambda(
                            correlationPredicate,
                            innerKeySelector.Parameters)));

                var selector = ReplacingExpressionVisitor.Replace(
                    resultSelector.Parameters[1],
                    innerSource,
                    resultSelector.Body);

                if (genericArguments[3].IsGenericType
                    && genericArguments[3].GetGenericTypeDefinition() == typeof(IEnumerable<>))
                {
                    selector = Expression.Call(
                        EnumerableMethods.AsEnumerable.MakeGenericMethod(genericArguments[3].GetSequenceType()),
                        selector);
                }

                return Expression.Call(
                    QueryableMethods.Select.MakeGenericMethod(genericArguments[0], genericArguments[3]),
                    outerSource,
                    Expression.Quote(
                        Expression.Lambda(
                            selector,
                            resultSelector.Parameters[0])));
            }

            return base.VisitMethodCall(node);
        }
    }

    private sealed class SelectManyVerifyingExpressionVisitor : ExpressionVisitor
    {
        private readonly List<ParameterExpression> _allowedParameters = [];
        private readonly ISet<string> _allowedMethods = new HashSet<string> { nameof(Queryable.Where), nameof(Queryable.AsQueryable) };

        private ParameterExpression? _rootParameter;
        private int _rootParameterCount;
        private bool _correlated;

        public bool VerifyCollectionSelector(Expression body, ParameterExpression rootParameter)
        {
            _correlated = false;
            _rootParameterCount = 0;
            _rootParameter = rootParameter;

            Visit(body);

            if (_rootParameterCount == 1)
            {
                var expression = body;
                while (expression != null)
                {
                    if (expression is MemberExpression memberExpression)
                    {
                        expression = memberExpression.Expression;
                    }
                    else if (expression is MethodCallExpression methodCallExpression
                             && methodCallExpression.Method.DeclaringType == typeof(Queryable))
                    {
                        expression = methodCallExpression.Arguments[0];
                    }
                    else if (expression is ParameterExpression)
                    {
                        if (expression != _rootParameter)
                        {
                            _correlated = true;
                        }

                        break;
                    }
                    else
                    {
                        _correlated = true;
                        break;
                    }
                }
            }

            _rootParameter = null;

            return _correlated;
        }

        protected override Expression VisitLambda<T>(Expression<T> node)
        {
            try
            {
                _allowedParameters.AddRange(node.Parameters);

                return base.VisitLambda(node);
            }
            finally
            {
                foreach (var parameter in node.Parameters)
                {
                    _allowedParameters.Remove(parameter);
                }
            }
        }

        protected override Expression VisitMethodCall(MethodCallExpression node)
        {
            if (_correlated)
            {
                return node;
            }

            if (node.Method.DeclaringType == typeof(Queryable)
                && !_allowedMethods.Contains(node.Method.Name))
            {
                if (node.Method.IsGenericMethod
                    && node.Method.GetGenericMethodDefinition() == QueryableMethods.Select)
                {
                    var selector = node.Arguments[1].UnwrapLambdaFromQuote();
                    if (selector.Body == selector.Parameters[0])
                    {
                        // identity projection is allowed
                        return node;
                    }
                }

                _correlated = true;

                return node;
            }

            return base.VisitMethodCall(node);
        }

        protected override Expression VisitParameter(ParameterExpression node)
        {
            if (_allowedParameters.Contains(node))
            {
                return node;
            }

            if (node == _rootParameter)
            {
                _rootParameterCount++;

                return node;
            }

            _correlated = true;

            return base.VisitParameter(node);
        }

        protected override Expression VisitExtension(Expression node)
            => node is QueryParameterExpression ? node : base.VisitExtension(node);
    }
}
