// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore.Internal;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using ExpressionExtensions = Microsoft.EntityFrameworkCore.Infrastructure.ExpressionExtensions;
using InternalExpressionExtensions = Microsoft.EntityFrameworkCore.Internal.ExpressionExtensions;

namespace Microsoft.EntityFrameworkCore.Query.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public partial class NavigationExpandingExpressionVisitor : ExpressionVisitor
{
    private static readonly PropertyInfo QueryContextContextPropertyInfo
        = typeof(QueryContext).GetTypeInfo().GetDeclaredProperty(nameof(QueryContext.Context))!;

    private static readonly Dictionary<MethodInfo, MethodInfo> PredicateLessMethodInfo = new()
    {
        { QueryableMethods.FirstWithPredicate, QueryableMethods.FirstWithoutPredicate },
        { QueryableMethods.FirstOrDefaultWithPredicate, QueryableMethods.FirstOrDefaultWithoutPredicate },
        { QueryableMethods.SingleWithPredicate, QueryableMethods.SingleWithoutPredicate },
        { QueryableMethods.SingleOrDefaultWithPredicate, QueryableMethods.SingleOrDefaultWithoutPredicate },
        { QueryableMethods.LastWithPredicate, QueryableMethods.LastWithoutPredicate },
        { QueryableMethods.LastOrDefaultWithPredicate, QueryableMethods.LastOrDefaultWithoutPredicate }
    };

    private static readonly List<MethodInfo> SupportedFilteredIncludeOperations =
    [
        QueryableMethods.Where,
        QueryableMethods.OrderBy,
        QueryableMethods.OrderByDescending,
        QueryableMethods.ThenBy,
        QueryableMethods.ThenByDescending,
        QueryableMethods.Skip,
        QueryableMethods.Take,
        QueryableMethods.AsQueryable
    ];

    private readonly QueryTranslationPreprocessor _queryTranslationPreprocessor;
    private readonly QueryCompilationContext _queryCompilationContext;
    private readonly PendingSelectorExpandingExpressionVisitor _pendingSelectorExpandingExpressionVisitor;
    private readonly SubqueryMemberPushdownExpressionVisitor _subqueryMemberPushdownExpressionVisitor;
    private readonly NullCheckRemovingExpressionVisitor _nullCheckRemovingExpressionVisitor;
    private readonly ReducingExpressionVisitor _reducingExpressionVisitor;
    private readonly EntityReferenceOptionalMarkingExpressionVisitor _entityReferenceOptionalMarkingExpressionVisitor;
    private readonly RemoveRedundantNavigationComparisonExpressionVisitor _removeRedundantNavigationComparisonExpressionVisitor;
    private readonly HashSet<string> _parameterNames = [];
    private readonly ExpressionTreeFuncletizer _funcletizer;
    private readonly INavigationExpansionExtensibilityHelper _extensibilityHelper;
    private readonly IEvaluatableExpressionFilter _evaluatableExpressionFilter;
    private readonly HashSet<IEntityType> _nonCyclicAutoIncludeEntityTypes;

    private readonly Dictionary<QueryFiltersCacheKey, LambdaExpression> _parameterizedQueryFilterPredicateCache = [];

    private readonly Dictionary<string, object?> _parameters = [];

    // The snapshotted structures (anonymous or member-initialized objects) of trees that can be null, as on the nullable side of a
    // join or after DefaultIfEmpty, kept when the object becomes a member of another one, e.g. h in new { c.CustomerID, h }. A
    // reconstruction of such an object is guarded, as one of a nullable tree is (see NavigationTreeExpression.IsNullable).
    private readonly HashSet<Expression> _nullableStructures = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public NavigationExpandingExpressionVisitor(
        QueryTranslationPreprocessor queryTranslationPreprocessor,
        QueryCompilationContext queryCompilationContext,
        IEvaluatableExpressionFilter evaluatableExpressionFilter,
        INavigationExpansionExtensibilityHelper extensibilityHelper)
    {
        _queryTranslationPreprocessor = queryTranslationPreprocessor;
        _queryCompilationContext = queryCompilationContext;
        _extensibilityHelper = extensibilityHelper;
        _evaluatableExpressionFilter = evaluatableExpressionFilter;
        _pendingSelectorExpandingExpressionVisitor = new PendingSelectorExpandingExpressionVisitor(this, extensibilityHelper);
        _subqueryMemberPushdownExpressionVisitor = new SubqueryMemberPushdownExpressionVisitor(queryCompilationContext.Model);
        _nullCheckRemovingExpressionVisitor = new NullCheckRemovingExpressionVisitor();
        _reducingExpressionVisitor = new ReducingExpressionVisitor();
        _entityReferenceOptionalMarkingExpressionVisitor = new EntityReferenceOptionalMarkingExpressionVisitor();
        _removeRedundantNavigationComparisonExpressionVisitor = new RemoveRedundantNavigationComparisonExpressionVisitor(
            queryCompilationContext.Logger);
        _funcletizer = new ExpressionTreeFuncletizer(
            _queryCompilationContext.Model,
            evaluatableExpressionFilter,
            _queryCompilationContext.ContextType,
            generateContextAccessors: true,
            _queryCompilationContext.Logger);

        _nonCyclicAutoIncludeEntityTypes = !_queryCompilationContext.IgnoreAutoIncludes ? [] : null!;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual Expression Expand(Expression query)
    {
        var result = Visit(query);

        if (result is GroupByNavigationExpansionExpression groupByNavigationExpansionExpression)
        {
            if (!(groupByNavigationExpansionExpression.Source is MethodCallExpression { Method.IsGenericMethod: true } methodCallExpression
                    && methodCallExpression.Method.GetGenericMethodDefinition() == QueryableMethods.GroupByWithKeySelector))
            {
                // If the final operator is not GroupBy in source then GroupBy is not final operator. We throw exception.
                throw new InvalidOperationException(CoreStrings.TranslationFailed(query.Print()));
            }

            var groupingQueryable = groupByNavigationExpansionExpression.GroupingEnumerable.Source;
            var innerEnumerable = new PendingSelectorExpandingExpressionVisitor(this, _extensibilityHelper, applyIncludes: true).Visit(
                groupByNavigationExpansionExpression.GroupingEnumerable);
            innerEnumerable = Reduce(innerEnumerable);

            if (innerEnumerable is MethodCallExpression { Method.IsGenericMethod: true } selectMethodCall
                && selectMethodCall.Method.GetGenericMethodDefinition() == QueryableMethods.Select)
            {
                var elementSelector = selectMethodCall.Arguments[1];
                var elementSelectorLambda = elementSelector.UnwrapLambdaFromQuote();

                // We do have element selector to inject which may have potentially expanded navigations
                var oldKeySelectorLambda = methodCallExpression.Arguments[1].UnwrapLambdaFromQuote();
                var newSource = ReplacingExpressionVisitor.Replace(
                    groupingQueryable, methodCallExpression.Arguments[0], selectMethodCall.Arguments[0]);

                var oldKeySelectorParameterType = oldKeySelectorLambda.Parameters[0].Type;
                var keySelectorParameter = Expression.Parameter(elementSelectorLambda.Parameters[0].Type);
                var keySelectorMemberAccess = (Expression)keySelectorParameter;
                while (keySelectorMemberAccess.Type != oldKeySelectorParameterType)
                {
                    keySelectorMemberAccess = Expression.MakeMemberAccess(
                        keySelectorMemberAccess,
                        keySelectorMemberAccess.Type.GetTypeInfo().GetDeclaredField("Outer")!);
                }

                var keySelectorLambda = Expression.Lambda(
                    ReplacingExpressionVisitor.Replace(
                        oldKeySelectorLambda.Parameters[0], keySelectorMemberAccess, oldKeySelectorLambda.Body),
                    keySelectorParameter);

                result = Expression.Call(
                    QueryableMethods.GroupByWithKeyElementSelector.MakeGenericMethod(
                        newSource.Type.GetSequenceType(),
                        keySelectorLambda.ReturnType,
                        elementSelectorLambda.ReturnType),
                    newSource,
                    Expression.Quote(keySelectorLambda),
                    elementSelector);
            }
            else
            {
                // Pending selector was identity so nothing to apply, we can return source as-is.
                result = groupByNavigationExpansionExpression.Source;
            }
        }
        else
        {
            result = new PendingSelectorExpandingExpressionVisitor(this, _extensibilityHelper, applyIncludes: true).Visit(result);
            result = Reduce(result);
        }

        var dbContextOnQueryContextPropertyAccess =
            Expression.Convert(
                Expression.Property(
                    QueryCompilationContext.QueryContextParameter,
                    QueryContextContextPropertyInfo),
                _queryCompilationContext.ContextType);

        foreach (var (key, value) in _parameters)
        {
            var lambda = (LambdaExpression)value!;
            var remappedLambdaBody = ReplacingExpressionVisitor.Replace(
                lambda.Parameters[0],
                dbContextOnQueryContextPropertyAccess,
                lambda.Body);

            _queryCompilationContext.RegisterRuntimeParameter(
                key,
                Expression.Lambda(
                    remappedLambdaBody.Type.IsValueType
                        ? Expression.Convert(remappedLambdaBody, typeof(object))
                        : remappedLambdaBody,
                    QueryCompilationContext.QueryContextParameter));
        }

        return result;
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
            case EntityQueryRootExpression entityQueryRootExpression:
                var entityType = entityQueryRootExpression.EntityType;
                // TODO: Move to InMemory #21624
                var definingQuery = (LambdaExpression?)entityType["InMemory:DefiningQuery"];
                NavigationExpansionExpression navigationExpansionExpression;
                if (definingQuery != null
                    // Apply defining query only when it is not custom query root
                    && entityQueryRootExpression.GetType() == typeof(EntityQueryRootExpression))
                {
                    // TODO: #33509: merge NRT information (nonNullableReferenceTypeParameters) for parameters introduced by the query
                    // TODO: filter into the QueryCompilationContext.NonNullableReferenceTypeParameters
                    var processedDefiningQueryBody = _funcletizer.ExtractParameters(
                        definingQuery.Body, _parameters, parameterize: false, clearParameterizedValues: false,
                        _queryCompilationContext.IsPrecompiling);
                    processedDefiningQueryBody = _queryTranslationPreprocessor.NormalizeQueryableMethod(processedDefiningQueryBody);
                    processedDefiningQueryBody = _nullCheckRemovingExpressionVisitor.Visit(processedDefiningQueryBody);
                    processedDefiningQueryBody =
                        new SelfReferenceEntityQueryableRewritingExpressionVisitor(this, entityType).Visit(processedDefiningQueryBody);

                    processedDefiningQueryBody = Visit(processedDefiningQueryBody);
                    processedDefiningQueryBody = _pendingSelectorExpandingExpressionVisitor.Visit(processedDefiningQueryBody);
                    processedDefiningQueryBody = Reduce(processedDefiningQueryBody);

                    navigationExpansionExpression = CreateNavigationExpansionExpression(processedDefiningQueryBody, entityType);
                }
                else
                {
                    navigationExpansionExpression = CreateNavigationExpansionExpression(
                        base.VisitExtension(entityQueryRootExpression), entityType);
                }

                return ApplyQueryFilter(entityType, navigationExpansionExpression);

            // Inline query roots can contain arbitrary expressions, including subqueries with navigations; visit inside to process those.
            case InlineQueryRootExpression inlineQueryRootExpression:
            {
                var visited = inlineQueryRootExpression.Update(this.VisitAndConvert(inlineQueryRootExpression.Values));
                var currentTree = new NavigationTreeExpression(Expression.Default(inlineQueryRootExpression.ElementType));
                var parameterName = GetParameterName("e");

                return new NavigationExpansionExpression(visited, currentTree, currentTree, parameterName);
            }

            case QueryRootExpression queryRootExpression:
            {
                var currentTree = new NavigationTreeExpression(Expression.Default(queryRootExpression.ElementType));
                var parameterName = GetParameterName("e");

                return new NavigationExpansionExpression(queryRootExpression, currentTree, currentTree, parameterName);
            }

            case NavigationExpansionExpression:
            case OwnedNavigationReference:
            case ComplexPropertyReference:
                return node;

            default:
                return base.VisitExtension(node);
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitMember(MemberExpression node)
    {
        var innerExpression = Visit(node.Expression);

        // Handler access of a complex collection property over a complex non-collection property
        if (node.Expression is ComplexPropertyReference
            {
                Property: { IsCollection: false } complexProperty
            } complexPropertyReference
            && complexProperty.ComplexType.FindComplexProperty(node.Member) is { } nestedComplexProperty)
        {
            return new ComplexPropertyReference(complexPropertyReference, nestedComplexProperty, node);
        }

        // Convert ICollection<T>.Count to Count<T>()
        if (node.Expression != null
            && innerExpression != null
            && node.Member.Name == nameof(ICollection<>.Count)
            && node.Expression.Type.GetInterfaces().Append(node.Expression.Type)
                .Any(e => e.IsGenericType
                    && e.GetGenericTypeDefinition() is var genericTypeDefinition
                    && (genericTypeDefinition == typeof(ICollection<>)
                        || genericTypeDefinition == typeof(IReadOnlyCollection<>))))
        {
            var innerQueryable = UnwrapCollectionMaterialization(innerExpression);

            if (innerQueryable.Type.TryGetElementType(typeof(IQueryable<>)) != null)
            {
                return Visit(
                    Expression.Call(
                        QueryableMethods.CountWithoutPredicate.MakeGenericMethod(innerQueryable.Type.GetSequenceType()),
                        innerQueryable));
            }
        }

        var updatedExpression = (Expression)node.Update(innerExpression);
        if (innerExpression is NavigationExpansionExpression navigationExpansionExpression
            && navigationExpansionExpression.CardinalityReducingGenericMethodInfo != null)
        {
            // This is FirstOrDefault.Member
            // due to SubqueryMemberPushdown, this may be collection navigation which was not pushed down
            navigationExpansionExpression =
                (NavigationExpansionExpression)_pendingSelectorExpandingExpressionVisitor.Visit(navigationExpansionExpression);
            var expandedExpression =
                new ExpandingExpressionVisitor(this, navigationExpansionExpression, _extensibilityHelper).Visit(updatedExpression);
            if (expandedExpression != updatedExpression)
            {
                updatedExpression = Visit(expandedExpression);
            }
        }

        return updatedExpression;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitMethodCall(MethodCallExpression node)
    {
        var method = node.Method;
        if (method.DeclaringType == typeof(Queryable) || method.DeclaringType == typeof(EntityFrameworkQueryableExtensions))
        {
            var genericMethod = method.IsGenericMethod ? method.GetGenericMethodDefinition() : null;
            // First argument is source
            var firstArgument = Visit(node.Arguments[0]);
            if (firstArgument is NavigationExpansionExpression source)
            {
                if (source.PendingOrderings.Any()
                    && genericMethod != QueryableMethods.ThenBy
                    && genericMethod != QueryableMethods.ThenByDescending)
                {
                    ApplyPendingOrderings(source);
                }

                switch (method.Name)
                {
                    case nameof(Queryable.AsQueryable)
                        when genericMethod == QueryableMethods.AsQueryable:
                        return source;

                    case nameof(Queryable.Any)
                        when genericMethod == QueryableMethods.AnyWithoutPredicate:
                    case nameof(Queryable.Count)
                        when genericMethod == QueryableMethods.CountWithoutPredicate:
                    case nameof(Queryable.LongCount)
                        when genericMethod == QueryableMethods.LongCountWithoutPredicate:
                        return ProcessAllAnyCountLongCount(
                            source,
                            genericMethod,
                            predicate: null);

                    case nameof(Queryable.All)
                        when genericMethod == QueryableMethods.All:
                    case nameof(Queryable.Any)
                        when genericMethod == QueryableMethods.AnyWithPredicate:
                    case nameof(Queryable.Count)
                        when genericMethod == QueryableMethods.CountWithPredicate:
                    case nameof(Queryable.LongCount)
                        when genericMethod == QueryableMethods.LongCountWithPredicate:
                        return ProcessAllAnyCountLongCount(
                            source,
                            genericMethod,
                            node.Arguments[1].UnwrapLambdaFromQuote());

                    case nameof(Queryable.Average)
                        when QueryableMethods.IsAverageWithoutSelector(method):
                    case nameof(Queryable.Max)
                        when genericMethod == QueryableMethods.MaxWithoutSelector:
                    case nameof(Queryable.Min)
                        when genericMethod == QueryableMethods.MinWithoutSelector:
                    case nameof(Queryable.Sum)
                        when QueryableMethods.IsSumWithoutSelector(method):
                        return ProcessAverageMaxMinSum(
                            source,
                            genericMethod ?? method,
                            selector: null);

                    case nameof(Queryable.Average)
                        when QueryableMethods.IsAverageWithSelector(method):
                    case nameof(Queryable.Sum)
                        when QueryableMethods.IsSumWithSelector(method):
                    case nameof(Queryable.Max)
                        when genericMethod == QueryableMethods.MaxWithSelector:
                    case nameof(Queryable.Min)
                        when genericMethod == QueryableMethods.MinWithSelector:
                        return ProcessAverageMaxMinSum(
                            source,
                            genericMethod ?? method,
                            node.Arguments[1].UnwrapLambdaFromQuote());

                    case nameof(Queryable.Distinct)
                        when genericMethod == QueryableMethods.Distinct:
                        return ProcessDistinct(source, genericMethod);

                    case nameof(Queryable.Skip)
                        when genericMethod == QueryableMethods.Skip:
                    case nameof(Queryable.Take)
                        when genericMethod == QueryableMethods.Take:
                        return ProcessSkipTake(
                            source,
                            genericMethod,
                            node.Arguments[1]);

                    case nameof(Queryable.Contains)
                        when genericMethod == QueryableMethods.Contains:
                        return ProcessContains(
                            source,
                            node.Arguments[1]);

                    case nameof(Queryable.First)
                        when genericMethod == QueryableMethods.FirstWithoutPredicate:
                    case nameof(Queryable.FirstOrDefault)
                        when genericMethod == QueryableMethods.FirstOrDefaultWithoutPredicate:
                    case nameof(Queryable.Single)
                        when genericMethod == QueryableMethods.SingleWithoutPredicate:
                    case nameof(Queryable.SingleOrDefault)
                        when genericMethod == QueryableMethods.SingleOrDefaultWithoutPredicate:
                    case nameof(Queryable.Last)
                        when genericMethod == QueryableMethods.LastWithoutPredicate:
                    case nameof(Queryable.LastOrDefault)
                        when genericMethod == QueryableMethods.LastOrDefaultWithoutPredicate:
                        return ProcessFirstSingleLastOrDefault(
                            source,
                            genericMethod,
                            predicate: null,
                            node.Type);

                    case nameof(Queryable.First)
                        when genericMethod == QueryableMethods.FirstWithPredicate:
                    case nameof(Queryable.FirstOrDefault)
                        when genericMethod == QueryableMethods.FirstOrDefaultWithPredicate:
                    case nameof(Queryable.Single)
                        when genericMethod == QueryableMethods.SingleWithPredicate:
                    case nameof(Queryable.SingleOrDefault)
                        when genericMethod == QueryableMethods.SingleOrDefaultWithPredicate:
                    case nameof(Queryable.Last)
                        when genericMethod == QueryableMethods.LastWithPredicate:
                    case nameof(Queryable.LastOrDefault)
                        when genericMethod == QueryableMethods.LastOrDefaultWithPredicate:
                        return ProcessFirstSingleLastOrDefault(
                            source,
                            genericMethod,
                            node.Arguments[1].UnwrapLambdaFromQuote(),
                            node.Type);

                    case nameof(Queryable.ElementAt)
                        when genericMethod == QueryableMethods.ElementAt:
                    case nameof(Queryable.ElementAtOrDefault)
                        when genericMethod == QueryableMethods.ElementAtOrDefault:
                        return ProcessElementAt(
                            source,
                            genericMethod,
                            node.Arguments[1],
                            node.Type);

                    case nameof(Queryable.Join)
                        when genericMethod == QueryableMethods.Join:
                    {
                        var secondArgument = Visit(node.Arguments[1]);
                        secondArgument = UnwrapCollectionMaterialization(secondArgument);
                        if (secondArgument is NavigationExpansionExpression innerSource)
                        {
                            return ProcessJoin(
                                source,
                                innerSource,
                                node.Arguments[2].UnwrapLambdaFromQuote(),
                                node.Arguments[3].UnwrapLambdaFromQuote(),
                                node.Arguments[4].UnwrapLambdaFromQuote(),
                                QueryableMethods.Join);
                        }

                        goto default;
                    }

                    case nameof(Queryable.LeftJoin)
                        when genericMethod == QueryableMethods.LeftJoin:
                    {
                        var secondArgument = Visit(node.Arguments[1]);
                        secondArgument = UnwrapCollectionMaterialization(secondArgument);
                        if (secondArgument is NavigationExpansionExpression innerSource)
                        {
                            return ProcessJoin(
                                source,
                                innerSource,
                                node.Arguments[2].UnwrapLambdaFromQuote(),
                                node.Arguments[3].UnwrapLambdaFromQuote(),
                                node.Arguments[4].UnwrapLambdaFromQuote(),
                                QueryableMethods.LeftJoin);
                        }

                        goto default;
                    }

                    case nameof(Queryable.RightJoin)
                        when genericMethod == QueryableMethods.RightJoin:
                    {
                        var secondArgument = Visit(node.Arguments[1]);
                        secondArgument = UnwrapCollectionMaterialization(secondArgument);
                        if (secondArgument is NavigationExpansionExpression innerSource)
                        {
                            return ProcessJoin(
                                source,
                                innerSource,
                                node.Arguments[2].UnwrapLambdaFromQuote(),
                                node.Arguments[3].UnwrapLambdaFromQuote(),
                                node.Arguments[4].UnwrapLambdaFromQuote(),
                                QueryableMethods.RightJoin);
                        }

                        goto default;
                    }

                    case nameof(Queryable.FullJoin)
                        when genericMethod == QueryableMethods.FullJoin
                        && node.Arguments[5] is ConstantExpression { Value: null }:
                    {
                        var secondArgument = Visit(node.Arguments[1]);
                        secondArgument = UnwrapCollectionMaterialization(secondArgument);
                        if (secondArgument is NavigationExpansionExpression innerSource)
                        {
                            return ProcessJoin(
                                source,
                                innerSource,
                                node.Arguments[2].UnwrapLambdaFromQuote(),
                                node.Arguments[3].UnwrapLambdaFromQuote(),
                                node.Arguments[4].UnwrapLambdaFromQuote(),
                                QueryableMethods.FullJoin);
                        }

                        goto default;
                    }

                    case nameof(Queryable.SelectMany)
                        when genericMethod == QueryableMethods.SelectManyWithoutCollectionSelector:
                        return ProcessSelectMany(
                            source,
                            node.Arguments[1].UnwrapLambdaFromQuote(),
                            null);

                    case nameof(Queryable.SelectMany)
                        when genericMethod == QueryableMethods.SelectManyWithCollectionSelector:
                        return ProcessSelectMany(
                            source,
                            node.Arguments[1].UnwrapLambdaFromQuote(),
                            node.Arguments[2].UnwrapLambdaFromQuote());

                    case nameof(Queryable.Concat)
                        when genericMethod == QueryableMethods.Concat:
                    case nameof(Queryable.Except)
                        when genericMethod == QueryableMethods.Except:
                    case nameof(Queryable.Intersect)
                        when genericMethod == QueryableMethods.Intersect:
                    case nameof(Queryable.Union)
                        when genericMethod == QueryableMethods.Union:
                    {
                        var secondArgument = Visit(node.Arguments[1]);
                        secondArgument = UnwrapCollectionMaterialization(secondArgument);
                        if (secondArgument is NavigationExpansionExpression innerSource)
                        {
                            return ProcessSetOperation(source, genericMethod, innerSource);
                        }

                        goto default;
                    }

                    case nameof(Queryable.Cast)
                        when genericMethod == QueryableMethods.Cast:
                    case nameof(Queryable.OfType)
                        when genericMethod == QueryableMethods.OfType:
                        return ProcessCastOfType(
                            source,
                            genericMethod,
                            node.Type.GetSequenceType());

                    case nameof(EntityFrameworkQueryableExtensions.Include):
                        return ProcessInclude(
                            source,
                            node.Arguments[1],
                            thenInclude: false,
                            setLoaded: true);

                    case nameof(EntityFrameworkQueryableExtensions.ThenInclude):
                        return ProcessInclude(
                            source,
                            node.Arguments[1],
                            thenInclude: true,
                            setLoaded: true);

                    case nameof(EntityFrameworkQueryableExtensions.NotQuiteInclude):
                        return ProcessInclude(
                            source,
                            node.Arguments[1],
                            thenInclude: false,
                            setLoaded: false);

                    // Nothing to do (no arguments), the generic unknown method logic handles the source.
                    case nameof(EntityFrameworkQueryableExtensions.ExecuteDelete)
                        when genericMethod == EntityFrameworkQueryableExtensions.ExecuteDeleteMethodInfo:
                        return ProcessUnknownMethod(node);

                    case nameof(EntityFrameworkQueryableExtensions.ExecuteUpdate)
                        when genericMethod == EntityFrameworkQueryableExtensions.ExecuteUpdateMethodInfo:
                        return ProcessExecuteUpdate(source, genericMethod, node.Arguments[1]);

                    // The source (arg 0) is expanded; the remaining arguments are [NotParameterized] data/selectors handled later
                    // during translation.
                    case nameof(EntityFrameworkQueryableExtensions.ExecuteMerge)
                        when genericMethod == EntityFrameworkQueryableExtensions.ExecuteMergeMethodInfo:
                    case nameof(EntityFrameworkQueryableExtensions.ExecuteMergeReturning)
                        when genericMethod == EntityFrameworkQueryableExtensions.ExecuteMergeReturningMethodInfo:
                        return ProcessUnknownMethod(node);

                    case nameof(Queryable.GroupBy)
                        when genericMethod == QueryableMethods.GroupByWithKeySelector:
                        return ProcessGroupBy(
                            source,
                            node.Arguments[1].UnwrapLambdaFromQuote(),
                            null,
                            null);

                    case nameof(Queryable.GroupBy)
                        when genericMethod == QueryableMethods.GroupByWithKeyElementSelector:
                        return ProcessGroupBy(
                            source,
                            node.Arguments[1].UnwrapLambdaFromQuote(),
                            node.Arguments[2].UnwrapLambdaFromQuote(),
                            null);

                    case nameof(Queryable.GroupBy)
                        when genericMethod == QueryableMethods.GroupByWithKeyElementResultSelector:
                        return ProcessGroupBy(
                            source,
                            node.Arguments[1].UnwrapLambdaFromQuote(),
                            node.Arguments[2].UnwrapLambdaFromQuote(),
                            node.Arguments[3].UnwrapLambdaFromQuote());

                    case nameof(Queryable.GroupBy)
                        when genericMethod == QueryableMethods.GroupByWithKeyResultSelector:
                        return ProcessGroupBy(
                            source,
                            node.Arguments[1].UnwrapLambdaFromQuote(),
                            null,
                            node.Arguments[2].UnwrapLambdaFromQuote());

                    case nameof(Queryable.OrderBy)
                        when genericMethod == QueryableMethods.OrderBy:
                    case nameof(Queryable.OrderByDescending)
                        when genericMethod == QueryableMethods.OrderByDescending:
                        return ProcessOrderByThenBy(
                            source,
                            genericMethod,
                            node.Arguments[1].UnwrapLambdaFromQuote(),
                            thenBy: false);

                    case nameof(Queryable.ThenBy)
                        when genericMethod == QueryableMethods.ThenBy:
                    case nameof(Queryable.ThenByDescending)
                        when genericMethod == QueryableMethods.ThenByDescending:
                        return ProcessOrderByThenBy(
                            source,
                            genericMethod,
                            node.Arguments[1].UnwrapLambdaFromQuote(),
                            thenBy: true);

                    case nameof(Queryable.Reverse)
                        when genericMethod == QueryableMethods.Reverse:
                        return ProcessReverse(source);

                    case nameof(Queryable.Select)
                        when genericMethod == QueryableMethods.Select:
                        return LiftSingleResultSubqueries(
                            ProcessSelect(
                                source,
                                node.Arguments[1].UnwrapLambdaFromQuote()));

                    case nameof(Queryable.Where)
                        when genericMethod == QueryableMethods.Where:
                        return ProcessWhere(
                            source,
                            node.Arguments[1].UnwrapLambdaFromQuote());

                    case nameof(Queryable.DefaultIfEmpty)
                        when genericMethod == QueryableMethods.DefaultIfEmptyWithoutArgument:
                        return ProcessDefaultIfEmpty(source);

                    default:
                        // Aggregate overloads
                        // GroupJoin overloads
                        // Zip
                        // SequenceEqual overloads
                        // ElementAt
                        // ElementAtOrDefault
                        // SkipWhile
                        // TakeWhile
                        // DefaultIfEmpty with argument
                        // Index based lambda overloads of Where, SkipWhile, TakeWhile, Select, SelectMany
                        // IEqualityComparer overloads of Distinct, Contains, Join, Except, Intersect, Union, OrderBy, ThenBy, OrderByDescending, ThenByDescending, GroupBy
                        throw new InvalidOperationException(
                            CoreStrings.TranslationFailed(
                                _reducingExpressionVisitor.Visit(node).Print()));
                }
            }

            if (firstArgument is GroupByNavigationExpansionExpression groupBySource)
            {
                switch (method.Name)
                {
                    case nameof(Queryable.AsQueryable)
                        when genericMethod == QueryableMethods.AsQueryable:
                        return groupBySource;

                    case nameof(Queryable.Any)
                        when genericMethod == QueryableMethods.AnyWithoutPredicate:
                    case nameof(Queryable.Count)
                        when genericMethod == QueryableMethods.CountWithoutPredicate:
                    case nameof(Queryable.LongCount)
                        when genericMethod == QueryableMethods.LongCountWithoutPredicate:
                        return ProcessAllAnyCountLongCount(
                            groupBySource,
                            genericMethod,
                            predicate: null);

                    case nameof(Queryable.All)
                        when genericMethod == QueryableMethods.All:
                    case nameof(Queryable.Any)
                        when genericMethod == QueryableMethods.AnyWithPredicate:
                    case nameof(Queryable.Count)
                        when genericMethod == QueryableMethods.CountWithPredicate:
                    case nameof(Queryable.LongCount)
                        when genericMethod == QueryableMethods.LongCountWithPredicate:
                        return ProcessAllAnyCountLongCount(
                            groupBySource,
                            genericMethod,
                            node.Arguments[1].UnwrapLambdaFromQuote());

                    // case nameof(Queryable.Average)
                    //     when QueryableMethods.IsAverageWithoutSelector(method):
                    // case nameof(Queryable.Max)
                    //     when genericMethod == QueryableMethods.MaxWithoutSelector:
                    // case nameof(Queryable.Min)
                    //     when genericMethod == QueryableMethods.MinWithoutSelector:
                    // case nameof(Queryable.Sum)
                    //     when QueryableMethods.IsSumWithoutSelector(method):
                    //     return ProcessAverageMaxMinSum(
                    //         groupBySource,
                    //         genericMethod ?? method,
                    //         selector: null);

                    // case nameof(Queryable.Average)
                    //     when QueryableMethods.IsAverageWithSelector(method):
                    // case nameof(Queryable.Sum)
                    //     when QueryableMethods.IsSumWithSelector(method):
                    // case nameof(Queryable.Max)
                    //     when genericMethod == QueryableMethods.MaxWithSelector:
                    // case nameof(Queryable.Min)
                    //     when genericMethod == QueryableMethods.MinWithSelector:
                    //     return ProcessAverageMaxMinSum(
                    //         groupBySource,
                    //         genericMethod ?? method,
                    //         methodCallExpression.Arguments[1].UnwrapLambdaFromQuote());

                    case nameof(Queryable.OrderBy)
                        when genericMethod == QueryableMethods.OrderBy:
                    case nameof(Queryable.OrderByDescending)
                        when genericMethod == QueryableMethods.OrderByDescending:
                        return ProcessOrderByThenBy(
                            groupBySource,
                            genericMethod,
                            node.Arguments[1].UnwrapLambdaFromQuote());

                    case nameof(Queryable.ThenBy)
                        when genericMethod == QueryableMethods.ThenBy:
                    case nameof(Queryable.ThenByDescending)
                        when genericMethod == QueryableMethods.ThenByDescending:
                        return ProcessOrderByThenBy(
                            groupBySource,
                            genericMethod,
                            node.Arguments[1].UnwrapLambdaFromQuote());

                    case nameof(Queryable.Select)
                        when genericMethod == QueryableMethods.Select:
                        var result = ProcessSelect(
                            groupBySource,
                            node.Arguments[1].UnwrapLambdaFromQuote());
                        if (result == null)
                        {
                            throw new InvalidOperationException(
                                CoreStrings.TranslationFailedWithDetails(
                                    _reducingExpressionVisitor.Visit(node).Print(),
                                    CoreStrings.QuerySelectContainsGrouping));
                        }

                        return result;

                    case nameof(Queryable.Skip)
                        when genericMethod == QueryableMethods.Skip:
                    case nameof(Queryable.Take)
                        when genericMethod == QueryableMethods.Take:
                        return ProcessSkipTake(
                            groupBySource,
                            genericMethod,
                            node.Arguments[1]);

                    case nameof(Queryable.Where)
                        when genericMethod == QueryableMethods.Where:
                        return ProcessWhere(
                            groupBySource,
                            node.Arguments[1].UnwrapLambdaFromQuote());

                    case nameof(Queryable.SelectMany)
                        when genericMethod == QueryableMethods.SelectManyWithoutCollectionSelector:
                        return ProcessSelectMany(
                            groupBySource,
                            node.Arguments[1].UnwrapLambdaFromQuote(),
                            null);

                    case nameof(Queryable.SelectMany)
                        when genericMethod == QueryableMethods.SelectManyWithCollectionSelector:
                        return ProcessSelectMany(
                            groupBySource,
                            node.Arguments[1].UnwrapLambdaFromQuote(),
                            node.Arguments[2].UnwrapLambdaFromQuote());

                    default:
                        // Average/Max/Min/Sum
                        // Distinct
                        // Contains
                        // First/Single/Last(OrDefault)
                        // Join, LeftJoin, GroupJoin
                        // Concat/Except/Intersect/Union
                        // Cast/OfType
                        // Include/ThenInclude/NotQuiteInclude
                        // GroupBy
                        // Reverse
                        // DefaultIfEmpty
                        throw new InvalidOperationException(
                            CoreStrings.TranslationFailed(
                                _reducingExpressionVisitor.Visit(node).Print()));
                }
            }

            if (genericMethod == QueryableMethods.AsQueryable)
            {
                if (firstArgument is NavigationTreeExpression { Type.IsGenericType: true } navigationTreeExpression
                    && navigationTreeExpression.Type.GetGenericTypeDefinition() == typeof(IGrouping<,>))
                {
                    // This is groupingElement.AsQueryable so we preserve it
                    return Expression.Call(
                        QueryableMethods.AsQueryable.MakeGenericMethod(navigationTreeExpression.Type.GetSequenceType()),
                        navigationTreeExpression);
                }

                return UnwrapCollectionMaterialization(firstArgument);
            }

            if (firstArgument.Type.TryGetElementType(typeof(IQueryable<>)) == null)
            {
                // firstArgument was not an queryable
                var visitedArguments = new[] { firstArgument }
                    .Concat(node.Arguments.Skip(1).Select(e => Visit(e)));

                return ConvertToEnumerable(method, visitedArguments);
            }

            return ProcessUnknownMethod(node);
        }

        // Remove MaterializeCollectionNavigationExpression when applying ToList/ToArray
        if (method.IsGenericMethod
            && (method.GetGenericMethodDefinition() == EnumerableMethods.ToList
                || method.GetGenericMethodDefinition() == EnumerableMethods.ToArray))
        {
            return node.Update(
                null, [UnwrapCollectionMaterialization(Visit(node.Arguments[0]))]);
        }

        // HACK: Nav expansion isn't properly extensible for new queryable operators; so we need to do the following to support
        // SQL Server TVFs. Should be fixed by fully removing nav expansion (#32957).
        if (node is
            {
                Method.Name: "FreeTextTable" or "ContainsTable" or "VectorSearch",
                Method.DeclaringType.Name: "SqlServerQueryableExtensions",
                Method.DeclaringType.Namespace: "Microsoft.EntityFrameworkCore"
            })
        {
            var visited = ProcessUnknownMethod(node);
            var currentTree = new NavigationTreeExpression(Expression.Default(node.Method.ReturnType.GetSequenceType()));
            var parameterName = GetParameterName(node.Method.Name[0].ToString().ToLowerInvariant());

            return new NavigationExpansionExpression(visited, currentTree, currentTree, parameterName);
        }

        return ProcessUnknownMethod(node);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitUnary(UnaryExpression node)
    {
        var operand = Visit(node.Operand);
        // Convert Array.Length to Count()
        if (node.Operand.Type.IsArray
            && node.NodeType == ExpressionType.ArrayLength)
        {
            var innerQueryable = UnwrapCollectionMaterialization(operand);
            // Only if inner is queryable as array properties could also have Length access
            if (innerQueryable.Type.TryGetElementType(typeof(IQueryable<>)) is { } elementType)
            {
                return Visit(Expression.Call(QueryableMethods.CountWithoutPredicate.MakeGenericMethod(elementType), innerQueryable));
            }
        }

        return node.Update(operand);
    }

    private Expression ProcessAllAnyCountLongCount(
        NavigationExpansionExpression source,
        MethodInfo genericMethod,
        LambdaExpression? predicate)
    {
        if (predicate != null)
        {
            predicate = ProcessLambdaExpression(source, predicate);

            return Expression.Call(
                genericMethod.MakeGenericMethod(source.SourceElementType), source.Source, Expression.Quote(predicate));
        }

        return Expression.Call(genericMethod.MakeGenericMethod(source.SourceElementType), source.Source);
    }

    private Expression ProcessAverageMaxMinSum(NavigationExpansionExpression source, MethodInfo method, LambdaExpression? selector)
    {
        if (selector != null)
        {
            source = ProcessSelect(source, selector);
            source = (NavigationExpansionExpression)_pendingSelectorExpandingExpressionVisitor.Visit(source);

            var selectorLambda = GenerateLambda(source.PendingSelector, source.CurrentParameter);
            method = method.GetGenericArguments().Length == 2
                ? method.MakeGenericMethod(source.SourceElementType, selectorLambda.ReturnType)
                : method.MakeGenericMethod(source.SourceElementType);

            return Expression.Call(method, source.Source, selectorLambda);
        }

        source = (NavigationExpansionExpression)_pendingSelectorExpandingExpressionVisitor.Visit(source);
        var queryable = Reduce(source);

        if (method.GetGenericArguments().Length == 1)
        {
            // Min/Max without selector has 1 generic parameters
            method = method.MakeGenericMethod(queryable.Type.GetSequenceType());
        }

        return Expression.Call(method, queryable);
    }

    private NavigationExpansionExpression ProcessCastOfType(
        NavigationExpansionExpression source,
        MethodInfo genericMethod,
        Type castType)
    {
        if (castType.IsAssignableFrom(source.PendingSelector.Type)
            || castType == typeof(object))
        {
            // Casting to base/implementing interface is redundant
            return source;
        }

        source = (NavigationExpansionExpression)_pendingSelectorExpandingExpressionVisitor.Visit(source);
        var newStructure = SnapshotExpression(source.PendingSelector);
        var queryable = Reduce(source);

        var result = Expression.Call(genericMethod.MakeGenericMethod(castType), queryable);

        if (newStructure is EntityReference entityReference
            && entityReference.EntityType.GetAllBaseTypes().Concat(entityReference.EntityType.GetDerivedTypesInclusive())
                .FirstOrDefault(et => et.ClrType == castType) is { } castEntityType)
        {
            var newEntityReference = new EntityReference(castEntityType, entityReference.EntityQueryRootExpression);
            if (entityReference.IsOptional)
            {
                newEntityReference.MarkAsOptional();
            }

            newEntityReference.IncludePaths.Merge(entityReference.IncludePaths);

            // Prune includes for sibling types
            var siblingNavigations = newEntityReference.IncludePaths.Keys
                .Where(n => !castEntityType.IsAssignableFrom(n.DeclaringEntityType)
                    && !n.DeclaringEntityType.IsAssignableFrom(castEntityType));

            foreach (var navigation in siblingNavigations)
            {
                newEntityReference.IncludePaths.Remove(navigation);
            }

            newStructure = newEntityReference;
        }
        else
        {
            newStructure = Expression.Default(castType);
        }

        var navigationTree = new NavigationTreeExpression(newStructure);
        var parameterName = GetParameterName("e");

        return new NavigationExpansionExpression(result, navigationTree, navigationTree, parameterName);
    }

    private Expression ProcessContains(NavigationExpansionExpression source, Expression item)
    {
        source = (NavigationExpansionExpression)_pendingSelectorExpandingExpressionVisitor.Visit(source);
        var queryable = Reduce(source);

        item = Visit(item);

        return Expression.Call(QueryableMethods.Contains.MakeGenericMethod(queryable.Type.GetSequenceType()), queryable, item);
    }

    private NavigationExpansionExpression ProcessDefaultIfEmpty(NavigationExpansionExpression source)
    {
        // Apply any pending selector, since previous Selects can't be moved after DefaultIfEmpty (change of meaning, see #36208).
        // Mark the entity(s) being selected as optional.
        source = (NavigationExpansionExpression)_pendingSelectorExpandingExpressionVisitor.Visit(source);
        var newStructure = SnapshotExpression(source.PendingSelector);
        newStructure = _entityReferenceOptionalMarkingExpressionVisitor.Visit(newStructure);
        var queryable = Reduce(source);

        var result = Expression.Call(
            QueryableMethods.DefaultIfEmptyWithoutArgument.MakeGenericMethod(queryable.Type.GetSequenceType()),
            queryable);

        var navigationTree = new NavigationTreeExpression(newStructure);
        navigationTree.MarkAsNullable();
        var parameterName = GetParameterName("e");

        return new NavigationExpansionExpression(result, navigationTree, navigationTree, parameterName);
    }

    private NavigationExpansionExpression ProcessDistinct(NavigationExpansionExpression source, MethodInfo genericMethod)
    {
        source = (NavigationExpansionExpression)_pendingSelectorExpandingExpressionVisitor.Visit(source);
        var navigationTree = SnapshotNavigationTree(source.PendingSelector);
        var queryable = Reduce(source);

        var result = Expression.Call(genericMethod.MakeGenericMethod(queryable.Type.GetSequenceType()), queryable);

        var parameterName = GetParameterName("e");

        return new NavigationExpansionExpression(result, navigationTree, navigationTree, parameterName);
    }

    private NavigationExpansionExpression ProcessSkipTake(
        NavigationExpansionExpression source,
        MethodInfo genericMethod,
        Expression count)
    {
        count = Visit(count);

        source.UpdateSource(Expression.Call(genericMethod.MakeGenericMethod(source.SourceElementType), source.Source, count));

        return source;
    }

    private NavigationExpansionExpression ProcessFirstSingleLastOrDefault(
        NavigationExpansionExpression source,
        MethodInfo genericMethod,
        LambdaExpression? predicate,
        Type returnType)
    {
        if (predicate != null)
        {
            source = ProcessWhere(source, predicate);
            genericMethod = PredicateLessMethodInfo[genericMethod];
        }

        if (source.PendingSelector.Type != returnType)
        {
            source.ApplySelector(Expression.Convert(source.PendingSelector, returnType));
        }

        source.ConvertToSingleResult(genericMethod);

        return source;
    }

    private NavigationExpansionExpression ProcessElementAt(
        NavigationExpansionExpression source,
        MethodInfo genericMethod,
        Expression index,
        Type returnType)
    {
        if (source.PendingSelector.Type != returnType)
        {
            source.ApplySelector(Expression.Convert(source.PendingSelector, returnType));
        }

        index = Visit(index);

        source.ConvertToSingleResult(genericMethod, index);

        return source;
    }

    private Expression ProcessExecuteUpdate(NavigationExpansionExpression source, MethodInfo method, Expression setters)
    {
        source = (NavigationExpansionExpression)_pendingSelectorExpandingExpressionVisitor.Visit(source);

        // Apply any pending selector before processing the ExecuteUpdate setters; this adds a Select() (if necessary) before
        // ExecuteUpdate, to avoid the pending selector flowing into each setter lambda and making it more complicated.
        // However, only do this when the pending selector produces entity/structural type references (i.e. the snapshot is not just
        // a DefaultExpression). When the pending selector projects only scalar values (e.g. select new { p.Used, n.Qty }),
        // applying it would lose the connection between the projected scalar and the original entity property, breaking
        // ExecuteUpdate's property selector recognition (#37771).
        var newStructure = SnapshotExpression(source.PendingSelector);
        if (newStructure is not DefaultExpression)
        {
            var queryable = Reduce(source);
            var navigationTree = new NavigationTreeExpression(newStructure);
            var parameterName = source.CurrentParameter.Name ?? GetParameterName("e");
            source = new NavigationExpansionExpression(queryable, navigationTree, navigationTree, parameterName);
        }

        NewArrayExpression settersArray;
        switch (setters)
        {
            case NewArrayExpression e:
                settersArray = e;
                break;
            // Empty setters - nothing to do here (we'll throw an error later in the query pipeline)
            case ConstantExpression { Value: ITuple[] { Length: 0 } }:
                return Expression.Call(method.MakeGenericMethod(source.SourceElementType), source.Source, setters);
            default:
                throw new UnreachableException();
        }

        var newSetters = new Expression[settersArray.Expressions.Count];

        for (var i = 0; i < settersArray.Expressions.Count; i++)
        {
            var setter = (NewExpression)settersArray.Expressions[i];

            Check.DebugAssert(setter.Type == typeof(Tuple<Delegate, object>));

            var (propertySelector, valueSelector) = ((LambdaExpression)setter.Arguments[0], setter.Arguments[1]);

            var processedPropertySelector = ProcessLambdaExpression(source, propertySelector);
            var processedValueSelector = valueSelector is LambdaExpression valueSelectorLambda
                ? ProcessLambdaExpression(source, valueSelectorLambda)
                : Visit(valueSelector);

            newSetters[i] = Expression.New(setter.Constructor!, processedPropertySelector, processedValueSelector);
        }

        return Expression.Call(
            method.MakeGenericMethod(source.SourceElementType),
            source.Source,
            Expression.NewArrayInit(typeof(Tuple<Delegate, object>), newSetters));
    }

    // This returns Expression since it can also return a deferred GroupBy operation
    private Expression ProcessGroupBy(
        NavigationExpansionExpression source,
        LambdaExpression keySelector,
        LambdaExpression? elementSelector,
        LambdaExpression? resultSelector)
    {
        var originalKeySelector = keySelector;
        var keySelectorBody = ExpandNavigationsForSource(source, RemapLambdaExpression(source, keySelector));

        // Need to generate lambda after processing element/result selector
        if (elementSelector != null)
        {
            source = ProcessSelect(source, elementSelector);
        }

        keySelector = GenerateLambda(keySelectorBody, source.CurrentParameter);
        var innerParameterName = GetParameterName("e");

        if (resultSelector == null)
        {
            var groupingParameter = Expression.Parameter(
                typeof(IGrouping<,>).MakeGenericType(keySelector.ReturnType, source.SourceElementType),
                GetParameterName("g"));
            var innerSource = Expression.Call(
                QueryableMethods.GroupByWithKeySelector.MakeGenericMethod(source.SourceElementType, keySelector.ReturnType),
                source.Source,
                Expression.Quote(keySelector));

            return new GroupByNavigationExpansionExpression(
                innerSource, groupingParameter, source.CurrentTree, source.PendingSelector, innerParameterName,
                // Lift state — an element selector reshapes the source, so no lift in that case.
                elementSelector == null ? source : null,
                elementSelector == null ? originalKeySelector : null);
        }

        var enumerableParameter = Expression.Parameter(
            typeof(IEnumerable<>).MakeGenericType(source.SourceElementType),
            GetParameterName("g"));
        var groupingEnumerable = new NavigationExpansionExpression(
            Expression.Call(QueryableMethods.AsQueryable.MakeGenericMethod(source.SourceElementType), enumerableParameter),
            source.CurrentTree,
            source.PendingSelector,
            innerParameterName);

        var resultSelectorBody = new GroupingElementReplacingExpressionVisitor(
            resultSelector.Parameters[1], groupingEnumerable).Visit(resultSelector.Body);

        resultSelectorBody = Visit(resultSelectorBody);
        resultSelector = Expression.Lambda(resultSelectorBody, resultSelector.Parameters[0], enumerableParameter);

        var result = Expression.Call(
            QueryableMethods.GroupByWithKeyResultSelector.MakeGenericMethod(
                source.CurrentParameter.Type, keySelector.ReturnType, resultSelector.ReturnType),
            source.Source,
            Expression.Quote(keySelector),
            Expression.Quote(resultSelector));

        var navigationTree = new NavigationTreeExpression(Expression.Default(result.Type.GetSequenceType()));
        var parameterName = GetParameterName("e");

        return new NavigationExpansionExpression(result, navigationTree, navigationTree, parameterName);
    }

    private NavigationExpansionExpression ProcessInclude(
        NavigationExpansionExpression source,
        Expression expression,
        bool thenInclude,
        bool setLoaded)
    {
        if (source.PendingSelector is NavigationTreeExpression { Value: EntityReference entityReference })
        {
            // TODO: Move to InMemory #21624
            if (entityReference.EntityType["InMemory:DefiningQuery"] != null)
            {
                throw new InvalidOperationException(
#pragma warning disable CS0612 // Type or member is obsolete
                    CoreStrings.IncludeOnEntityWithDefiningQueryNotSupported(expression, entityReference.EntityType.DisplayName()));
#pragma warning restore CS0612 // Type or member is obsolete
            }

            if (expression is ConstantExpression { Value: string navigationChain })
            {
                var navigationPaths = navigationChain.Split(["."], StringSplitOptions.None);
                var includeTreeNodes = new Queue<IncludeTreeNode>();
                includeTreeNodes.Enqueue(entityReference.IncludePaths);
                foreach (var navigationName in navigationPaths)
                {
                    var nodesToProcess = includeTreeNodes.Count;
                    while (nodesToProcess-- > 0)
                    {
                        var currentNode = includeTreeNodes.Dequeue();
                        foreach (var navigation in FindNavigations(currentNode.EntityType, navigationName))
                        {
                            var addedNode = currentNode.AddNavigation(navigation, setLoaded);

                            // This is to add eager Loaded navigations when owner type is included.
                            PopulateEagerLoadedNavigations(addedNode);
                            includeTreeNodes.Enqueue(addedNode);
                        }
                    }

                    if (includeTreeNodes.Count == 0)
                    {
                        _queryCompilationContext.Logger.InvalidIncludePathError(navigationChain, navigationName);
                    }
                }
            }
            else
            {
                var currentIncludeTreeNode = thenInclude
                    // LastIncludeTreeNode would be non-null for ThenInclude
                    ? entityReference.LastIncludeTreeNode!
                    : entityReference.IncludePaths;
                var includeLambda = expression.UnwrapLambdaFromQuote();

                var (result, filterExpression) = ExtractIncludeFilter(includeLambda.Body, includeLambda.Body);
                var lastIncludeTree = PopulateIncludeTree(currentIncludeTreeNode, result, setLoaded);
                if (filterExpression != null)
                {
                    if (lastIncludeTree.FilterExpression != null
                        && !ExpressionEqualityComparer.Instance.Equals(filterExpression, lastIncludeTree.FilterExpression))
                    {
                        throw new InvalidOperationException(
                            CoreStrings.MultipleFilteredIncludesOnSameNavigation(
                                FormatFilter(filterExpression.Body).Print(),
                                FormatFilter(lastIncludeTree.FilterExpression.Body).Print()));
                    }

                    lastIncludeTree.ApplyFilter(filterExpression);
                }

                entityReference.SetLastInclude(lastIncludeTree);
            }

            return source;
        }

        throw new InvalidOperationException(CoreStrings.IncludeOnNonEntity(expression.Print()));

        static (Expression Result, LambdaExpression? FilterExpression) ExtractIncludeFilter(
            Expression currentExpression,
            Expression includeExpression)
        {
            if (currentExpression is MemberExpression)
            {
                return (currentExpression, default);
            }

            if (currentExpression is MethodCallExpression methodCallExpression)
            {
                if (methodCallExpression.Method.IsEFPropertyMethod())
                {
                    return (currentExpression, default);
                }

                if (!methodCallExpression.Method.IsGenericMethod
                    || !SupportedFilteredIncludeOperations.Contains(methodCallExpression.Method.GetGenericMethodDefinition()))
                {
                    throw new InvalidOperationException(CoreStrings.InvalidIncludeExpression(includeExpression));
                }

                var (result, filterExpression) = ExtractIncludeFilter(methodCallExpression.Arguments[0], includeExpression);
                if (filterExpression == null)
                {
                    var prm = Expression.Parameter(result.Type);
                    filterExpression = Expression.Lambda(prm, prm);
                }

                var arguments = new List<Expression> { filterExpression.Body };
                arguments.AddRange(methodCallExpression.Arguments.Skip(1));
                filterExpression = Expression.Lambda(
                    methodCallExpression.Update(methodCallExpression.Object, arguments),
                    filterExpression.Parameters);

                return (result, filterExpression);
            }

            throw new InvalidOperationException(CoreStrings.InvalidIncludeExpression(includeExpression));
        }

        static Expression FormatFilter(Expression expression)
        {
            if (expression is MethodCallExpression { Method.IsGenericMethod: true } methodCallExpression
                && SupportedFilteredIncludeOperations.Contains(methodCallExpression.Method.GetGenericMethodDefinition()))
            {
                if (methodCallExpression.Method.GetGenericMethodDefinition() == QueryableMethods.AsQueryable)
                {
                    return Expression.Parameter(expression.Type, "navigation");
                }

                var arguments = new List<Expression>();
                var source = FormatFilter(methodCallExpression.Arguments[0]);
                arguments.Add(source);
                arguments.AddRange(methodCallExpression.Arguments.Skip(1));

                return methodCallExpression.Update(methodCallExpression.Object, arguments);
            }

            return expression;
        }
    }

    private NavigationExpansionExpression ProcessJoin(
        NavigationExpansionExpression outerSource,
        NavigationExpansionExpression innerSource,
        LambdaExpression outerKeySelector,
        LambdaExpression innerKeySelector,
        LambdaExpression resultSelector,
        MethodInfo joinMethod)
    {
        Check.DebugAssert(
            joinMethod == QueryableMethods.Join
            || joinMethod == QueryableMethods.LeftJoin
            || joinMethod == QueryableMethods.RightJoin
            || joinMethod == QueryableMethods.FullJoin,
            "Join method required");

        if (innerSource.PendingOrderings.Any())
        {
            ApplyPendingOrderings(innerSource);
        }

        (outerKeySelector, innerKeySelector) = ProcessJoinConditions(outerSource, innerSource, outerKeySelector, innerKeySelector);

        var transparentIdentifierType = TransparentIdentifierFactory.Create(
            outerSource.SourceElementType, innerSource.SourceElementType);

        var transparentIdentifierOuterMemberInfo = transparentIdentifierType.GetTypeInfo().GetDeclaredField("Outer")!;
        var transparentIdentifierInnerMemberInfo = transparentIdentifierType.GetTypeInfo().GetDeclaredField("Inner")!;

        var newResultSelector = Expression.Lambda(
            Expression.New(
                transparentIdentifierType.GetConstructors().Single(),
                [outerSource.CurrentParameter, innerSource.CurrentParameter],
                transparentIdentifierOuterMemberInfo,
                transparentIdentifierInnerMemberInfo),
            outerSource.CurrentParameter,
            innerSource.CurrentParameter);

        var genericJoinMethod = joinMethod.MakeGenericMethod(
            outerSource.SourceElementType, innerSource.SourceElementType, outerKeySelector.ReturnType,
            newResultSelector.ReturnType);

        // Unlike Join/LeftJoin/RightJoin, Queryable.FullJoin only exposes a single overload taking an
        // (optional) IEqualityComparer<TKey>, so the rebuilt call must supply that trailing argument.
        var source = joinMethod == QueryableMethods.FullJoin
            ? Expression.Call(
                genericJoinMethod,
                outerSource.Source,
                innerSource.Source,
                Expression.Quote(outerKeySelector),
                Expression.Quote(innerKeySelector),
                Expression.Quote(newResultSelector),
                Expression.Constant(null, typeof(IEqualityComparer<>).MakeGenericType(outerKeySelector.ReturnType)))
            : Expression.Call(
                genericJoinMethod,
                outerSource.Source,
                innerSource.Source,
                Expression.Quote(outerKeySelector),
                Expression.Quote(innerKeySelector),
                Expression.Quote(newResultSelector));

        var outerPendingSelector = outerSource.PendingSelector;
        if (joinMethod == QueryableMethods.RightJoin || joinMethod == QueryableMethods.FullJoin)
        {
            outerPendingSelector = _entityReferenceOptionalMarkingExpressionVisitor.Visit(outerPendingSelector);
        }

        var innerPendingSelector = innerSource.PendingSelector;
        if (joinMethod == QueryableMethods.LeftJoin || joinMethod == QueryableMethods.FullJoin)
        {
            innerPendingSelector = _entityReferenceOptionalMarkingExpressionVisitor.Visit(innerPendingSelector);
        }

        var currentTree = new NavigationTreeNode(outerSource.CurrentTree, innerSource.CurrentTree);
        var pendingSelector = new ReplacingExpressionVisitor(
                [resultSelector.Parameters[0], resultSelector.Parameters[1]],
                [outerPendingSelector, innerPendingSelector])
            .Visit(resultSelector.Body);
        var parameterName = GetParameterName("ti");

        return new NavigationExpansionExpression(source, currentTree, pendingSelector, parameterName);
    }

    private NavigationExpansionExpression ProcessOrderByThenBy(
        NavigationExpansionExpression source,
        MethodInfo genericMethod,
        LambdaExpression keySelector,
        bool thenBy)
    {
        var lambdaBody = ReplacingExpressionVisitor.Replace(
            keySelector.Parameters[0],
            source.PendingSelector,
            keySelector.Body);

        lambdaBody = new ExpandingExpressionVisitor(this, source, _extensibilityHelper).Visit(lambdaBody);
        lambdaBody = _subqueryMemberPushdownExpressionVisitor.Visit(lambdaBody);

        if (thenBy)
        {
            source.AppendPendingOrdering(genericMethod, lambdaBody);
        }
        else
        {
            source.AddPendingOrdering(genericMethod, lambdaBody);
        }

        return source;
    }

    private static Expression ProcessReverse(NavigationExpansionExpression source)
    {
        source.UpdateSource(
            Expression.Call(
                QueryableMethods.Reverse.MakeGenericMethod(source.SourceElementType),
                source.Source));

        return source;
    }

    private static NavigationExpansionExpression ProcessSelect(NavigationExpansionExpression source, LambdaExpression selector)
    {
        var selectorBody = ReplacingExpressionVisitor.Replace(
            selector.Parameters[0],
            source.PendingSelector,
            selector.Body);

        selectorBody = new NavigationTreeMemberPruningVisitor().Visit(selectorBody);

        source.ApplySelector(selectorBody);

        return source;
    }

    private NavigationExpansionExpression ProcessSelectMany(
        NavigationExpansionExpression source,
        LambdaExpression collectionSelector,
        LambdaExpression? resultSelector)
    {
        var collectionSelectorBody = ExpandNavigationsForSource(source, RemapLambdaExpression(source, collectionSelector));
        collectionSelectorBody = UnwrapCollectionMaterialization(collectionSelectorBody);

        if (collectionSelectorBody is NavigationExpansionExpression collectionSource)
        {
            collectionSource = (NavigationExpansionExpression)_pendingSelectorExpandingExpressionVisitor.Visit(collectionSource);
            var innerTree = SnapshotNavigationTree(collectionSource.PendingSelector);
            collectionSelector = GenerateLambda(collectionSource, source.CurrentParameter);
            var collectionElementType = collectionSelector.ReturnType.GetSequenceType();

            // Collection selector body is IQueryable, we need to adjust the type to IEnumerable, to match the SelectMany signature
            // therefore the delegate type is specified explicitly
            var collectionSelectorLambdaType = typeof(Func<,>).MakeGenericType(
                source.SourceElementType,
                typeof(IEnumerable<>).MakeGenericType(collectionElementType));

            collectionSelector = Expression.Lambda(
                collectionSelectorLambdaType,
                collectionSelector.Body,
                collectionSelector.Parameters[0]);

            var transparentIdentifierType = TransparentIdentifierFactory.Create(
                source.SourceElementType, collectionElementType);
            var transparentIdentifierOuterMemberInfo = transparentIdentifierType.GetTypeInfo().GetDeclaredField("Outer")!;
            var transparentIdentifierInnerMemberInfo = transparentIdentifierType.GetTypeInfo().GetDeclaredField("Inner")!;
            var collectionElementParameter = Expression.Parameter(collectionElementType, "c");

            var newResultSelector = Expression.Lambda(
                Expression.New(
                    transparentIdentifierType.GetConstructors().Single(),
                    [source.CurrentParameter, collectionElementParameter], transparentIdentifierOuterMemberInfo,
                    transparentIdentifierInnerMemberInfo),
                source.CurrentParameter,
                collectionElementParameter);

            var newSource = Expression.Call(
                QueryableMethods.SelectManyWithCollectionSelector.MakeGenericMethod(
                    source.SourceElementType, collectionElementType, newResultSelector.ReturnType),
                source.Source,
                Expression.Quote(collectionSelector),
                Expression.Quote(newResultSelector));

            var currentTree = new NavigationTreeNode(source.CurrentTree, innerTree);
            var pendingSelector = resultSelector == null
                ? innerTree
                : new ReplacingExpressionVisitor(
                        [resultSelector.Parameters[0], resultSelector.Parameters[1]],
                        [source.PendingSelector, innerTree])
                    .Visit(resultSelector.Body);
            var parameterName = GetParameterName("ti");

            return new NavigationExpansionExpression(newSource, currentTree, pendingSelector, parameterName);
        }

        // TODO: Improve this exception message
        throw new InvalidOperationException(CoreStrings.TranslationFailed(collectionSelector.Print()));
    }

    private NavigationExpansionExpression ProcessSetOperation(
        NavigationExpansionExpression outerSource,
        MethodInfo genericMethod,
        NavigationExpansionExpression innerSource)
    {
        outerSource = (NavigationExpansionExpression)_pendingSelectorExpandingExpressionVisitor.Visit(outerSource);
        var outerTreeStructure = SnapshotExpression(outerSource.PendingSelector);

        innerSource = (NavigationExpansionExpression)_pendingSelectorExpandingExpressionVisitor.Visit(innerSource);
        var innerTreeStructure = SnapshotExpression(innerSource.PendingSelector);

        var outerQueryable = Reduce(outerSource);
        var innerQueryable = Reduce(innerSource);

        var outerType = outerQueryable.Type.GetSequenceType();
        var innerType = innerQueryable.Type.GetSequenceType();
        var useOuter = outerType.IsAssignableFrom(innerType);

        var result = Expression.Call(
            genericMethod.MakeGenericMethod(useOuter ? outerType : innerType),
            outerQueryable,
            innerQueryable);
        var navigationTree = new NavigationTreeExpression(
            useOuter
                ? MergeSetOperationTrees(outerTreeStructure, innerTreeStructure, genericMethod, primaryIsFirst: true)
                : MergeSetOperationTrees(innerTreeStructure, outerTreeStructure, genericMethod, primaryIsFirst: false));
        var parameterName = GetParameterName("e");

        return new NavigationExpansionExpression(result, navigationTree, navigationTree, parameterName);
    }

    private Expression ProcessUnknownMethod(MethodCallExpression methodCallExpression)
    {
        var queryableElementType = methodCallExpression.Type.TryGetElementType(typeof(IQueryable<>));
        if (queryableElementType != null
            && methodCallExpression.Object == null
            && methodCallExpression.Arguments.All(a => a.GetLambdaOrNull() == null)
            && methodCallExpression.Method.IsGenericMethod
            && methodCallExpression.Method.GetGenericArguments().Length == 1
            && methodCallExpression.Method.GetGenericArguments()[0] == queryableElementType
            && methodCallExpression.Arguments.Count > 0
            && methodCallExpression.Arguments.Skip(1).All(e => e.Type.TryGetElementType(typeof(IQueryable<>)) == null))
        {
            var firstArgument = Visit(methodCallExpression.Arguments[0]);
            if (firstArgument is NavigationExpansionExpression source
                && source.Type == methodCallExpression.Type)
            {
                source = (NavigationExpansionExpression)_pendingSelectorExpandingExpressionVisitor.Visit(source);
                var navigationTree = SnapshotNavigationTree(source.PendingSelector);
                var queryable = Reduce(source);

                var result = Expression.Call(
                    methodCallExpression.Method.GetGenericMethodDefinition().MakeGenericMethod(queryableElementType),
                    new[] { queryable }.Concat(methodCallExpression.Arguments.Skip(1).Select(e => Visit(e))));

                var parameterName = GetParameterName("e");

                return new NavigationExpansionExpression(result, navigationTree, navigationTree, parameterName);
            }
        }

        return base.VisitMethodCall(methodCallExpression);
    }

    private NavigationExpansionExpression ProcessWhere(NavigationExpansionExpression source, LambdaExpression predicate)
    {
        predicate = ProcessLambdaExpression(source, predicate);

        source.UpdateSource(
            Expression.Call(
                QueryableMethods.Where.MakeGenericMethod(source.SourceElementType),
                source.Source,
                Expression.Quote(predicate)));

        return source;
    }

    private Expression ProcessAllAnyCountLongCount(
        GroupByNavigationExpansionExpression groupBySource,
        MethodInfo genericMethod,
        LambdaExpression? predicate)
    {
        if (predicate != null)
        {
            predicate = ProcessLambdaExpression(groupBySource, predicate);

            return Expression.Call(
                genericMethod.MakeGenericMethod(groupBySource.SourceElementType), groupBySource.Source, Expression.Quote(predicate));
        }

        return Expression.Call(genericMethod.MakeGenericMethod(groupBySource.SourceElementType), groupBySource.Source);
    }

    private GroupByNavigationExpansionExpression ProcessOrderByThenBy(
        GroupByNavigationExpansionExpression groupBySource,
        MethodInfo genericMethod,
        LambdaExpression keySelector)
    {
        keySelector = ProcessLambdaExpression(groupBySource, keySelector);

        groupBySource.UpdateSource(
            Expression.Call(
                genericMethod.MakeGenericMethod(groupBySource.SourceElementType, keySelector.ReturnType),
                groupBySource.Source,
                Expression.Quote(keySelector)));

        return groupBySource;
    }

    private NavigationExpansionExpression? ProcessSelect(GroupByNavigationExpansionExpression groupBySource, LambdaExpression selector)
    {
        // Lift aggregates over reference navigations into the grouped query instead of a
        // correlated subquery per group (#27933).
        if (_extensibilityHelper.SupportsNavigationExpansionJoins
            && groupBySource is { Parent: NavigationExpansionExpression parent, OriginalKeySelector: LambdaExpression originalKeySelector })
        {
            var lifted = TryLiftAggregatesOverNavigations(parent, originalKeySelector, selector);
            if (lifted != null)
            {
                return lifted;
            }
        }

        var groupingElementReplacingExpressionVisitor =
            new GroupingElementReplacingExpressionVisitor(selector.Parameters[0], groupBySource);
        var selectorBody = groupingElementReplacingExpressionVisitor.Visit(selector.Body);
        if (groupingElementReplacingExpressionVisitor.ContainsGrouping)
        {
            return null;
        }

        selectorBody = Visit(selectorBody);
        selectorBody =
            new PendingSelectorExpandingExpressionVisitor(this, _extensibilityHelper, applyIncludes: true).Visit(selectorBody);

        // Snapshot the structure of the selector result before reducing, so that entity references
        // survive and navigations accessed on the elements afterwards can still be expanded
        // (e.g. GroupBy(k).Select(g => g.First()).OrderBy(e => e.Navigation.Member)).
        var newStructure = SnapshotSelectorStructure(selectorBody);

        selectorBody = Reduce(selectorBody);
        selector = Expression.Lambda(selectorBody, groupBySource.CurrentParameter);

        var newSource = Expression.Call(
            QueryableMethods.Select.MakeGenericMethod(groupBySource.SourceElementType, selector.ReturnType),
            groupBySource.Source,
            Expression.Quote(selector));

        var navigationTree = new NavigationTreeExpression(newStructure);
        var parameterName = GetParameterName("e");

        return new NavigationExpansionExpression(newSource, navigationTree, navigationTree, parameterName);
    }

    private Expression SnapshotSelectorStructure(Expression expression)
        => expression is NavigationExpansionExpression { CardinalityReducingGenericMethodInfo: not null } navigationExpansion
            // A cardinality-reduced subquery yields its pending selector's shape as the element
            // (e.g. the group element entity for g.OrderBy(...).First()), so entity references
            // survive and navigations can still be expanded on the result.
            ? SnapshotExpression(navigationExpansion.PendingSelector)
            : SnapshotExpression(expression);

    /// <summary>
    ///     Rewrites GroupBy(k).Select(g => ...aggregates...) so reference navigations used in aggregate
    ///     selectors expand as joins on the pre-GroupBy source and the aggregates translate into the
    ///     grouped query (#27933). Returns null when the shape does not qualify.
    /// </summary>
    private NavigationExpansionExpression? TryLiftAggregatesOverNavigations(
        NavigationExpansionExpression parent,
        LambdaExpression originalKeySelector,
        LambdaExpression selector)
    {
        var scanner = new GroupingAggregateScanner(selector.Parameters[0]);
        scanner.Visit(selector.Body);
        if (scanner.HasUnsupportedUsage
            || scanner.Aggregates.Count == 0)
        {
            return null;
        }

        // A distinct count over a navigation counts the null of a missing principal as a value in the correlated
        // translation (COUNT(*) over SELECT DISTINCT), but not once lifted (COUNT(DISTINCT ...)), so keep it there.
        // This includes the navigation itself (o.Customer, whose Distinct the lifted translation would drop),
        // EF.Property over it and a navigation reached through a cast (((Derived)o).Navigation.Value).
        foreach (var aggregate in scanner.Aggregates)
        {
            if (aggregate.Chain.Any(c => c.Method.Name == nameof(Enumerable.Distinct))
                && aggregate.ElementLambdas.Any(
                    lambda => lambda != null
                        && ContainsReferenceNavigationAccess(RemapLambdaExpression(parent, lambda), includeNavigationValues: true)))
            {
                return null;
            }
        }

        // Flat-aggregate queries keep the existing translation unchanged.
        var traversesNavigation = false;
        foreach (var aggregate in scanner.Aggregates)
        {
            if (aggregate.ElementLambdas.Any(
                    lambda => lambda != null && ContainsReferenceNavigationAccess(RemapLambdaExpression(parent, lambda))))
            {
                traversesNavigation = true;
                break;
            }
        }

        if (!traversesNavigation)
        {
            return null;
        }

        // Expand every body on the parent first (this applies the joins and may widen the parent's
        // element shape), then generate all lambdas over the final parameter. Re-expanding the key
        // selector is idempotent with respect to joins already applied by ProcessGroupBy.
        var keyBody = ExpandNavigationsForSource(parent, RemapLambdaExpression(parent, originalKeySelector));
        var aggregateBodies = new Expression?[scanner.Aggregates.Count][];

        // Guard bodies are generated into lambdas below, with the selectors, once every expansion has been
        // applied: each join widens the parent's element shape, so a lambda built here would bind to a
        // parameter type that a later aggregate's join invalidates.
        var aggregateGuardBodies = new Expression?[scanner.Aggregates.Count];

        // Shared across the aggregates: a principal relaxed while expanding one of them is joined once, and
        // the others reuse that join and need the same guard.
        var relaxation = new FilteredPrincipalRelaxation();

        // An aggregate reads a column, it doesn't materialize the principal, so a filtered-out principal
        // should make the aggregate empty rather than delete the source row from the grouping (#38965).
        // Expand the aggregate selectors with required navigations to filtered principals joined as outer
        // joins, so no row - and therefore no group - is lost. The key selector keeps the normal join,
        // since grouping by a filtered principal's column has always removed those rows.
        for (var i = 0; i < scanner.Aggregates.Count; i++)
        {
            var elementLambdas = scanner.Aggregates[i].ElementLambdas;
            var bodies = aggregateBodies[i] = new Expression?[elementLambdas.Count];

            relaxation.Recorded.Clear();
            for (var j = 0; j < elementLambdas.Count; j++)
            {
                if (elementLambdas[j] is { } elementLambda)
                {
                    bodies[j] = ExpandNavigationsForSource(parent, RemapLambdaExpression(parent, elementLambda), relaxation);
                }
            }

            var relaxedPrincipals = relaxation.Recorded.ToList();

            // The row an outer join keeps for a filtered-out principal has to be kept away from the
            // aggregate, unless the aggregate cannot observe it anyway: a selector that only reads a column
            // off a relaxed principal reads null there, and every aggregate except All() folds a null away.
            // All() counts the rows whose predicate is not true, and a null predicate is not true. An
            // operator chain before the aggregate (Where, Select, Distinct) can observe the row, so it is
            // always guarded.
            if (relaxedPrincipals.Count > 0
                && (scanner.Aggregates[i].IsAll
                    || scanner.Aggregates[i].Chain.Count > 0
                    || !IsColumnReadOffPrincipal(bodies[^1]!, relaxedPrincipals)))
            {
                aggregateGuardBodies[i] = BuildFilteredPrincipalGuard(relaxedPrincipals);
            }
        }

        var keySelector = GenerateLambda(keyBody, parent.CurrentParameter);
        var elementType = parent.CurrentParameter.Type;
        var groupByCall = Expression.Call(
            QueryableMethods.GroupByWithKeySelector.MakeGenericMethod(elementType, keySelector.ReturnType),
            parent.Source,
            Expression.Quote(keySelector));

        var groupingParameter = Expression.Parameter(groupByCall.Type.GetSequenceType(), GetParameterName("g"));
        var originalElementType = selector.Parameters[0].Type.GetGenericArguments()[1];

        // The aggregates are swapped into the result selector whole, so a g.Key read inside one of their lambdas
        // (g.Where(o => o.Value == g.Key)) is bound to the new grouping here.
        var keyRebinder = new LiftedResultSelectorRebinder(selector.Parameters[0], groupingParameter, []);
        var aggregateReplacements = new Dictionary<Expression, Expression>(ReferenceEqualityComparer.Instance);
        for (var i = 0; i < scanner.Aggregates.Count; i++)
        {
            var aggregate = scanner.Aggregates[i];
            var newLambdas = aggregateBodies[i]
                .Select(body => body == null
                    ? null
                    : (LambdaExpression)keyRebinder.Visit(GenerateLambda(body, parent.CurrentParameter)))
                .ToList();
            var guard = aggregateGuardBodies[i] == null
                ? null
                : GenerateLambda(aggregateGuardBodies[i]!, parent.CurrentParameter);
            aggregateReplacements[aggregate.Call] = RebuildLiftedAggregate(
                aggregate, groupingParameter, originalElementType, elementType, newLambdas, guard);
        }

        var resultBody = new LiftedResultSelectorRebinder(selector.Parameters[0], groupingParameter, aggregateReplacements)
            .Visit(selector.Body);
        var result = Expression.Call(
            QueryableMethods.Select.MakeGenericMethod(groupingParameter.Type, resultBody.Type),
            groupByCall,
            Expression.Quote(Expression.Lambda(resultBody, groupingParameter)));

        var navigationTree = new NavigationTreeExpression(Expression.Default(result.Type.GetSequenceType()));

        return new NavigationExpansionExpression(result, navigationTree, navigationTree, GetParameterName("e"));
    }

    /// <summary>
    ///     Whether the selector is nothing but a column read off one of the filtered principals, modulo
    ///     casts - "e => e.Principal.Value". Anything else may turn the null of an unmatched outer join row
    ///     into a value ("?? 0", "== null") and has to be guarded.
    /// </summary>
    private static bool IsColumnReadOffPrincipal(Expression selectorBody, IReadOnlyList<Expression> relaxedPrincipals)
    {
        while (selectorBody is UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } cast)
        {
            selectorBody = cast.Operand;
        }

        return selectorBody is MemberExpression { Expression: { } instance }
            && relaxedPrincipals.Any(principal => ExpressionEqualityComparer.Instance.Equals(principal, instance));
    }

    /// <summary>
    ///     Builds "every filtered principal this aggregate reaches was matched", the predicate which keeps an
    ///     aggregate from observing the row an outer join keeps for a filtered-out principal.
    /// </summary>
    private static Expression BuildFilteredPrincipalGuard(IReadOnlyList<Expression> relaxedPrincipals)
    {
        Expression? guard = null;
        var seen = new HashSet<Expression>(ExpressionEqualityComparer.Instance);

        foreach (var principal in relaxedPrincipals)
        {
            if (!seen.Add(principal))
            {
                continue;
            }

            // The principal is already expanded, so comparing it to null here reaches the joined side rather
            // than being folded into a test of the required foreign key, which is never null.
            var matched = Expression.NotEqual(principal, Expression.Constant(null, principal.Type));
            guard = guard == null ? matched : Expression.AndAlso(guard, matched);
        }

        return guard!;
    }

    /// <summary>
    ///     Whether this query applies any query filter to <paramref name="entityType" />, so that a join onto
    ///     it can fail to match a row the foreign key guarantees exists.
    /// </summary>
    private bool HasApplicableQueryFilters(IEntityType entityType)
        => GetApplicableQueryFilters(entityType.GetRootType()).Count > 0;

    /// <summary>
    ///     The principals a lifted GroupBy's aggregate expansion outer-joined because their query filter
    ///     could otherwise remove rows, so that the aggregates reading them can exclude the rows those joins
    ///     keep. <see cref="Recorded" /> is per aggregate; <see cref="RelaxedReferences" /> spans the lift,
    ///     since a join made for one aggregate is reused by the rest.
    /// </summary>
    private sealed class FilteredPrincipalRelaxation
    {
        public List<Expression> Recorded { get; } = [];

        public HashSet<EntityReference> RelaxedReferences { get; } = new(ReferenceEqualityComparer.Instance);
    }

    /// <summary>
    ///     Detects member chains rooted at an entity navigation tree node whose first member is a
    ///     non-collection navigation — accesses that would otherwise translate as a correlated subquery.
    ///     With <paramref name="includeNavigationValues" />, the navigation on its own (e.Navigation or
    ///     EF.Property(e, "Navigation")) counts too, not only a member read through it, and so does a cast entity.
    /// </summary>
    private static bool ContainsReferenceNavigationAccess(Expression body, bool includeNavigationValues = false)
    {
        var detector = new ReferenceNavigationAccessDetector(includeNavigationValues);
        detector.Visit(body);
        return detector.Found;
    }

    private sealed class ReferenceNavigationAccessDetector(bool includeNavigationValues) : ExpressionVisitor
    {
        public bool Found { get; private set; }

        protected override Expression VisitMethodCall(MethodCallExpression node)
        {
            if (includeNavigationValues
                && node.TryGetEFPropertyArguments(out var source, out var propertyName)
                && source.UnwrapTypeConversion(out _) is NavigationTreeExpression { Value: EntityReference entityReference }
                && entityReference.EntityType.FindNavigation(propertyName) is { IsCollection: false })
            {
                Found = true;
                return node;
            }

            return base.VisitMethodCall(node);
        }

        protected override Expression VisitUnary(UnaryExpression node)
        {
            // A navigation reached through a cast (((Derived)e).Navigation) may be declared on a derived type, which
            // isn't resolved here, so an entity cast conservatively counts as a navigation too.
            if (includeNavigationValues
                && node.NodeType is ExpressionType.Convert or ExpressionType.ConvertChecked or ExpressionType.TypeAs
                && node.Operand is NavigationTreeExpression { Value: EntityReference })
            {
                Found = true;
                return node;
            }

            return base.VisitUnary(node);
        }

        protected override Expression VisitMember(MemberExpression node)
        {
            var chain = new List<MemberInfo>();
            var current = (Expression?)node;
            while (current is MemberExpression member)
            {
                chain.Insert(0, member.Member);
                current = member.Expression;
            }

            if (current is NavigationTreeExpression { Value: EntityReference entityReference }
                && (chain.Count > 1 || includeNavigationValues))
            {
                var entityType = entityReference.EntityType;

                foreach (var member in chain)
                {
                    if (entityType.FindNavigation(member) is not { IsCollection: false } navigation)
                    {
                        break;
                    }

                    Found = true;
                    entityType = navigation.TargetEntityType;
                }

                if (Found)
                {
                    return node;
                }
            }

            return base.VisitMember(node);
        }
    }

    /// <summary>
    ///     An aggregate over the grouping, optionally applied after a chain of Where, Select and Distinct
    ///     operators (e.g. g.Select(x => x.Value).Distinct().Count()).
    /// </summary>
    private sealed record GroupingAggregateCall(
        MethodCallExpression Call,
        IReadOnlyList<MethodCallExpression> Chain,
        LambdaExpression? Selector,
        bool SourceAsQueryable,
        bool IsAll)
    {
        /// <summary>
        ///     The lambdas over the grouping element: one per chain operator (null for Distinct), followed by
        ///     the aggregate's own selector or predicate.
        /// </summary>
        public IReadOnlyList<LambdaExpression?> ElementLambdas { get; } = [.. Chain.Select(GetLambdaArgument), Selector];
    }

    private static LambdaExpression? GetLambdaArgument(MethodCallExpression methodCallExpression)
        => methodCallExpression.Arguments.Count == 2
            ? methodCallExpression.Arguments[1] switch
            {
                UnaryExpression { NodeType: ExpressionType.Quote, Operand: LambdaExpression quoted } => quoted,
                LambdaExpression lambda => lambda,
                _ => null
            }
            : null;

    private static MethodCallExpression RebuildLiftedAggregate(
        GroupingAggregateCall aggregate,
        ParameterExpression groupingParameter,
        Type originalElementType,
        Type newElementType,
        IReadOnlyList<LambdaExpression?> newLambdas,
        LambdaExpression? guard)
    {
        var method = aggregate.Call.Method;
        var sourceMethod = aggregate.Chain.Count > 0 ? aggregate.Chain[0].Method : method;

        Expression newSource = aggregate.SourceAsQueryable
            ? Expression.Call(QueryableMethods.AsQueryable.MakeGenericMethod(newElementType), groupingParameter)
            : groupingParameter;

        if (guard != null)
        {
            // The outer join keeps a null-extended row where the correlated subquery had no row at all.
            // Filtering it out of this aggregate keeps selectors and predicates which turn null into a value
            // ("?? 0", "== null") from observing a row that should not exist, and leaves All() vacuously true
            // over a group whose principals were all filtered out.
            newSource = sourceMethod.DeclaringType == typeof(Queryable)
                ? Expression.Call(
                    QueryableMethods.Where.MakeGenericMethod(newElementType), newSource, Expression.Quote(guard))
                : Expression.Call(EnumerableMethods.Where.MakeGenericMethod(newElementType), newSource, guard);
        }

        var sourceType = newElementType;
        for (var i = 0; i < aggregate.Chain.Count; i++)
        {
            var chainMethod = aggregate.Chain[i].Method;
            var definition = chainMethod.GetGenericMethodDefinition();
            if (newLambdas[i] is not { } lambda)
            {
                newSource = Expression.Call(definition.MakeGenericMethod(sourceType), newSource);
                continue;
            }

            var isSelect = chainMethod.Name == nameof(Enumerable.Select);
            newSource = Expression.Call(
                isSelect
                    ? definition.MakeGenericMethod(sourceType, lambda.ReturnType)
                    : definition.MakeGenericMethod(sourceType),
                newSource,
                chainMethod.DeclaringType == typeof(Queryable) ? Expression.Quote(lambda) : lambda);

            if (isSelect)
            {
                sourceType = lambda.ReturnType;
            }
        }

        // The numeric overloads without a selector (e.g. Sum(IEnumerable<int>)) are not generic; they are
        // only matched after a Select, which keeps the element type.
        var newMethod = method.IsGenericMethod
            ? method.GetGenericMethodDefinition().MakeGenericMethod(
                method.GetGenericArguments()
                    .Select((t, i) => i == 0 ? sourceType : t == originalElementType ? newElementType : t)
                    .ToArray())
            : method;

        return newLambdas[^1] is { } newSelector
            ? Expression.Call(
                newMethod,
                newSource,
                method.DeclaringType == typeof(Queryable) ? Expression.Quote(newSelector) : newSelector)
            : Expression.Call(newMethod, newSource);
    }

    /// <summary>
    ///     Verifies the grouping parameter is only used as g.Key or as the source of a whitelisted
    ///     aggregate, collecting the aggregates.
    /// </summary>
    private sealed class GroupingAggregateScanner(ParameterExpression groupingParameter) : ExpressionVisitor
    {
        private static readonly string[] SelectorAggregateMethodNames =
            [nameof(Enumerable.Sum), nameof(Enumerable.Min), nameof(Enumerable.Max), nameof(Enumerable.Average)];

        private static readonly string[] PredicateAggregateMethodNames =
            [nameof(Enumerable.Any), nameof(Enumerable.All), nameof(Enumerable.Count), nameof(Enumerable.LongCount)];

        private int _elementLambdaDepth;

        public List<GroupingAggregateCall> Aggregates { get; } = [];
        public bool HasUnsupportedUsage { get; private set; }

        [return: NotNullIfNotNull(nameof(node))]
        public override Expression? Visit(Expression? node)
        {
            if (node == groupingParameter)
            {
                HasUnsupportedUsage = true;
            }

            return base.Visit(node);
        }

        protected override Expression VisitMember(MemberExpression node)
            => node.Expression == groupingParameter
                && node.Member.Name == nameof(IGrouping<object, object>.Key)
                    ? node
                    : base.VisitMember(node);

        protected override Expression VisitMethodCall(MethodCallExpression node)
        {
            if (TryMatchAggregate(node, out var aggregate))
            {
                // An aggregate over the grouping nested in another one's lambda (g.Where(o => o.Id == g.Max(x => x.Id)))
                // would be swapped out of the result selector together with the outer aggregate and keep the old
                // grouping parameter, so such a projection stays on the correlated translation.
                if (_elementLambdaDepth > 0)
                {
                    HasUnsupportedUsage = true;
                    return node;
                }

                Aggregates.Add(aggregate);
                _elementLambdaDepth++;
                foreach (var lambda in aggregate.ElementLambdas)
                {
                    if (lambda != null)
                    {
                        base.Visit(lambda.Body);
                    }
                }

                _elementLambdaDepth--;

                return node;
            }

            return base.VisitMethodCall(node);
        }

        private bool TryMatchAggregate(
            MethodCallExpression methodCallExpression,
            [NotNullWhen(true)] out GroupingAggregateCall? aggregate)
        {
            aggregate = null;
            var method = methodCallExpression.Method;
            if (!method.IsStatic
                || (method.DeclaringType != typeof(Enumerable) && method.DeclaringType != typeof(Queryable))
                || methodCallExpression.Arguments.Count is < 1 or > 2)
            {
                return false;
            }

            // Operators between the grouping and the aggregate: Where over the element, then at most one
            // Select, then Distinct over the projected values. Anything else keeps the whole projection on
            // the correlated translation.
            var chain = new List<MethodCallExpression>();
            var sourceArgument = methodCallExpression.Arguments[0];
            while (sourceArgument is MethodCallExpression chainCall && IsChainOperator(chainCall))
            {
                chain.Insert(0, chainCall);
                sourceArgument = chainCall.Arguments[0];
            }

            var projected = false;
            foreach (var chainCall in chain)
            {
                switch (chainCall.Method.Name)
                {
                    case nameof(Enumerable.Where) when !projected:
                        break;
                    case nameof(Enumerable.Select) when !projected:
                        projected = true;
                        break;
                    case nameof(Enumerable.Distinct) when projected:
                        break;
                    default:
                        return false;
                }
            }

            // The numeric overloads without a selector (e.g. Average(IEnumerable<int>)) are not generic.
            if (!method.IsGenericMethod && !projected)
            {
                return false;
            }

            var sourceAsQueryable = false;
            if (sourceArgument is MethodCallExpression asQueryableCall
                && asQueryableCall.Method.IsGenericMethod
                && asQueryableCall.Method.GetGenericMethodDefinition() == QueryableMethods.AsQueryable
                && asQueryableCall.Arguments[0] == groupingParameter)
            {
                sourceAsQueryable = true;
            }
            else if (sourceArgument != groupingParameter)
            {
                return false;
            }

            var isSelectorAggregate = SelectorAggregateMethodNames.Contains(method.Name);
            var isPredicateAggregate = PredicateAggregateMethodNames.Contains(method.Name);
            if (!isSelectorAggregate && !isPredicateAggregate)
            {
                return false;
            }

            LambdaExpression? selector = null;
            if (methodCallExpression.Arguments.Count == 2)
            {
                // After a Select, a selector or predicate would run over the projected values rather than the
                // element, where navigations are not expanded.
                selector = GetLambdaArgument(methodCallExpression);
                if (selector == null || projected)
                {
                    return false;
                }
            }
            else if (isSelectorAggregate && !projected)
            {
                return false;
            }

            // Count, LongCount and a parameterless Any observe elements, not values, so a trailing Select is
            // dropped without expanding its navigations, as navigation expansion drops such a pending selector.
            // Expanded, it would join a filtered-out principal and guard the element away from the count
            // (g.Select(d => d.Principal.Value).Count()), or count values instead of elements.
            if (chain.Count > 0
                && chain[^1].Method.Name == nameof(Enumerable.Select)
                && methodCallExpression.Arguments.Count == 1
                && method.Name is nameof(Enumerable.Count) or nameof(Enumerable.LongCount) or nameof(Enumerable.Any))
            {
                chain.RemoveAt(chain.Count - 1);
            }

            aggregate = new GroupingAggregateCall(
                methodCallExpression, chain, selector, sourceAsQueryable, method.Name == nameof(Enumerable.All));
            return true;
        }

        private static bool IsChainOperator(MethodCallExpression methodCallExpression)
        {
            var method = methodCallExpression.Method;
            if (!method.IsStatic
                || !method.IsGenericMethod
                || (method.DeclaringType != typeof(Enumerable) && method.DeclaringType != typeof(Queryable)))
            {
                return false;
            }

            return method.Name switch
            {
                nameof(Enumerable.Where) or nameof(Enumerable.Select)
                    => GetLambdaArgument(methodCallExpression) is { Parameters.Count: 1 },
                nameof(Enumerable.Distinct) => methodCallExpression.Arguments.Count == 1,
                _ => false
            };
        }
    }

    private sealed class LiftedResultSelectorRebinder(
        ParameterExpression originalParameter,
        ParameterExpression newParameter,
        Dictionary<Expression, Expression> aggregateReplacements)
        : ExpressionVisitor
    {
        [return: NotNullIfNotNull(nameof(node))]
        public override Expression? Visit(Expression? node)
            => node != null && aggregateReplacements.TryGetValue(node, out var replacement)
                ? replacement
                : base.Visit(node);

        protected override Expression VisitMember(MemberExpression node)
            => node.Expression == originalParameter
                && node.Member.Name == nameof(IGrouping<object, object>.Key)
                    ? Expression.MakeMemberAccess(
                        newParameter, newParameter.Type.GetProperty(nameof(IGrouping<object, object>.Key))!)
                    : base.VisitMember(node);
    }

    private NavigationExpansionExpression ProcessSelectMany(
        GroupByNavigationExpansionExpression groupBySource,
        LambdaExpression collectionSelector,
        LambdaExpression? resultSelector)
    {
        var groupingParameter = collectionSelector.Parameters[0];
        var elementType = collectionSelector.ReturnType.GetSequenceType();

        var collection = collectionSelector.Body.UnwrapTypeConversion(out _) == groupingParameter
            ? Expression.Call(QueryableMethods.AsQueryable.MakeGenericMethod(elementType), groupingParameter)
            : collectionSelector.Body;

        // A result selector is a projection of each element which can also see its grouping, so it's composed over the collection as one.
        // The elements are then all that flows out of the SelectMany, which has no grouping left to reference afterwards.
        if (resultSelector != null)
        {
            var resultSelectorBody = ReplacingExpressionVisitor.Replace(
                resultSelector.Parameters[0], groupingParameter, resultSelector.Body);

            collection = Expression.Call(
                QueryableMethods.Select.MakeGenericMethod(elementType, resultSelector.ReturnType),
                collection.Type.TryGetElementType(typeof(IQueryable<>)) == null
                    ? Expression.Call(QueryableMethods.AsQueryable.MakeGenericMethod(elementType), collection)
                    : collection,
                Expression.Quote(Expression.Lambda(resultSelectorBody, resultSelector.Parameters[1])));
        }

        var groupingElementReplacingExpressionVisitor =
            new GroupingElementReplacingExpressionVisitor(groupingParameter, groupBySource);
        var collectionBody = groupingElementReplacingExpressionVisitor.Visit(collection);
        if (groupingElementReplacingExpressionVisitor.ContainsGrouping
            || UnwrapCollectionMaterialization(Visit(collectionBody)) is not NavigationExpansionExpression collectionSource)
        {
            throw new InvalidOperationException(CoreStrings.TranslationFailed(collectionSelector.Print()));
        }

        collectionSource = (NavigationExpansionExpression)_pendingSelectorExpandingExpressionVisitor.Visit(collectionSource);
        var navigationTree = new NavigationTreeExpression(SnapshotExpression(collectionSource.PendingSelector));
        var resultElementType = collectionSource.PendingSelector.Type;

        // The collection selector body is IQueryable, we need to adjust the type to IEnumerable, to match the SelectMany signature
        // therefore the delegate type is specified explicitly
        var newCollectionSelector = Expression.Lambda(
            typeof(Func<,>).MakeGenericType(
                groupBySource.SourceElementType,
                typeof(IEnumerable<>).MakeGenericType(resultElementType)),
            Reduce(collectionSource),
            groupBySource.CurrentParameter);

        var newSource = Expression.Call(
            QueryableMethods.SelectManyWithoutCollectionSelector.MakeGenericMethod(groupBySource.SourceElementType, resultElementType),
            groupBySource.Source,
            Expression.Quote(newCollectionSelector));

        return new NavigationExpansionExpression(newSource, navigationTree, navigationTree, GetParameterName("e"));
    }

    private GroupByNavigationExpansionExpression ProcessSkipTake(
        GroupByNavigationExpansionExpression groupBySource,
        MethodInfo genericMethod,
        Expression count)
    {
        count = Visit(count);

        groupBySource.UpdateSource(
            Expression.Call(genericMethod.MakeGenericMethod(groupBySource.SourceElementType), groupBySource.Source, count));

        return groupBySource;
    }

    private GroupByNavigationExpansionExpression ProcessWhere(
        GroupByNavigationExpansionExpression groupBySource,
        LambdaExpression predicate)
    {
        predicate = ProcessLambdaExpression(groupBySource, predicate);
        groupBySource.UpdateSource(
            Expression.Call(
                QueryableMethods.Where.MakeGenericMethod(groupBySource.SourceElementType),
                groupBySource.Source,
                Expression.Quote(predicate)));

        return groupBySource;
    }

    private void ApplyPendingOrderings(NavigationExpansionExpression source)
    {
        if (source.PendingOrderings.Any())
        {
            foreach (var (orderingMethod, keySelector) in source.PendingOrderings)
            {
                var lambdaBody = Visit(keySelector);
                lambdaBody = _pendingSelectorExpandingExpressionVisitor.Visit(lambdaBody);

                if (lambdaBody is NavigationTreeExpression { Value: EntityReference entityReference } navigationTreeExpression)
                {
                    var primaryKeyProperties = entityReference.EntityType.FindPrimaryKey()?.Properties;
                    if (primaryKeyProperties != null)
                    {
                        for (var i = 0; i < primaryKeyProperties.Count; i++)
                        {
                            var genericMethod = i > 0
                                ? GetThenByMethod(orderingMethod)
                                : orderingMethod;

                            var keyPropertyLambda = GenerateLambda(
                                InternalExpressionExtensions.CreateEFPropertyExpression(
                                    navigationTreeExpression,
                                    primaryKeyProperties[i],
                                    entityReference.IsOptional,
                                    useComplexPropertyChain: true),
                                source.CurrentParameter);

                            source.UpdateSource(
                                Expression.Call(
                                    genericMethod.MakeGenericMethod(source.SourceElementType, keyPropertyLambda.ReturnType),
                                    source.Source,
                                    keyPropertyLambda));
                        }

                        continue;
                    }
                }

                if (lambdaBody is NavigationExpansionExpression navigationExpansionExpression
                    && navigationExpansionExpression.CardinalityReducingGenericMethodInfo != null
                    && navigationExpansionExpression.PendingSelector is NavigationTreeExpression
                    {
                        Value: EntityReference subqueryEntityReference
                    })
                {
                    var primaryKeyProperties = subqueryEntityReference.EntityType.FindPrimaryKey()?.Properties;
                    if (primaryKeyProperties != null)
                    {
                        for (var i = 0; i < primaryKeyProperties.Count; i++)
                        {
                            var genericMethod = i > 0
                                ? GetThenByMethod(orderingMethod)
                                : orderingMethod;

                            var keyPropertyLambda = GenerateLambda(
                                InternalExpressionExtensions.CreateEFPropertyExpression(
                                    navigationExpansionExpression,
                                    primaryKeyProperties[i],
                                    subqueryEntityReference.IsOptional,
                                    useComplexPropertyChain: true),
                                source.CurrentParameter);

                            source.UpdateSource(
                                Expression.Call(
                                    genericMethod.MakeGenericMethod(source.SourceElementType, keyPropertyLambda.ReturnType),
                                    source.Source,
                                    keyPropertyLambda));
                        }

                        continue;
                    }
                }

                var keySelectorLambda = GenerateLambda(lambdaBody, source.CurrentParameter);

                source.UpdateSource(
                    Expression.Call(
                        orderingMethod.MakeGenericMethod(source.SourceElementType, keySelectorLambda.ReturnType),
                        source.Source,
                        keySelectorLambda));
            }

            source.ClearPendingOrderings();
        }

        static MethodInfo GetThenByMethod(MethodInfo currentGenericMethod)
            => currentGenericMethod == QueryableMethods.OrderBy
                ? QueryableMethods.ThenBy
                : currentGenericMethod == QueryableMethods.OrderByDescending
                    ? QueryableMethods.ThenByDescending
                    : currentGenericMethod;
    }

    private (LambdaExpression OuterKeySelector, LambdaExpression InnerKeySelector) ProcessJoinConditions(
        NavigationExpansionExpression outerSource,
        NavigationExpansionExpression innerSource,
        LambdaExpression outerKeySelector,
        LambdaExpression innerKeySelector)
    {
        var outerKeyLambda = RemapLambdaExpression(outerSource, outerKeySelector);
        var innerKeyLambda = RemapLambdaExpression(innerSource, innerKeySelector);

        var keyComparison = _removeRedundantNavigationComparisonExpressionVisitor
            .Visit(ExpressionExtensions.CreateEqualsExpression(outerKeyLambda, innerKeyLambda));

        Expression left;
        Expression right;
        if (keyComparison is BinaryExpression binaryExpression)
        {
            left = binaryExpression.Left;
            right = binaryExpression.Right;
        }
        else
        {
            // If the visitor didn't modify the tree into BinaryExpression then it is going to the same method call on top level
            var methodCall = (MethodCallExpression)keyComparison;
            left = methodCall.Arguments[0];
            right = methodCall.Arguments[1];
        }

        outerKeySelector = GenerateLambda(ExpandNavigationsForSource(outerSource, left), outerSource.CurrentParameter);
        innerKeySelector = GenerateLambda(ExpandNavigationsForSource(innerSource, right), innerSource.CurrentParameter);

        if (outerKeySelector.ReturnType != innerKeySelector.ReturnType)
        {
            var baseType = outerKeySelector.ReturnType.IsAssignableFrom(innerKeySelector.ReturnType)
                ? outerKeySelector.ReturnType
                : innerKeySelector.ReturnType;

            outerKeySelector = ChangeReturnType(outerKeySelector, baseType);
            innerKeySelector = ChangeReturnType(innerKeySelector, baseType);
        }

        return (outerKeySelector, innerKeySelector);

        static LambdaExpression ChangeReturnType(LambdaExpression lambdaExpression, Type type)
        {
            var delegateType = typeof(Func<,>).MakeGenericType(lambdaExpression.Parameters[0].Type, type);
            return Expression.Lambda(delegateType, lambdaExpression.Body, lambdaExpression.Parameters);
        }
    }

    private IReadOnlyCollection<IQueryFilter> GetApplicableQueryFilters(IEntityType entityType)
        => _queryCompilationContext.IgnoreQueryFilters ? [] : _queryCompilationContext.IgnoredQueryFilters == null ? entityType.GetDeclaredQueryFilters() : [ .. entityType.GetDeclaredQueryFilters() .Where(filter => filter != null && (filter.IsAnonymous || !_queryCompilationContext.IgnoredQueryFilters.Contains(filter.Key))) ];

    private Expression ApplyQueryFilter(IEntityType entityType, NavigationExpansionExpression navigationExpansionExpression)
    {
        var rootEntityType = entityType.GetRootType();
        var queryFilters = GetApplicableQueryFilters(rootEntityType);

        if (queryFilters.Count == 0)
        {
            return navigationExpansionExpression;
        }

        var sequenceType = navigationExpansionExpression.Type.GetSequenceType();
        var cacheKey = new QueryFiltersCacheKey(rootEntityType, queryFilters);

        if (!_parameterizedQueryFilterPredicateCache.TryGetValue(cacheKey, out var filterPredicate))
        {
            var rootExpression = new EntityQueryRootExpression(rootEntityType);
            var commonParameter = Expression.Parameter(rootEntityType.ClrType);
            foreach (RuntimeQueryFilter queryFilter in queryFilters)
            {
                var tempFilterPredicate = queryFilter.Expression;
                // TODO: #33509: merge NRT information (nonNullableReferenceTypeParameters) for parameters introduced by the query
                // TODO: filter into the QueryCompilationContext.NonNullableReferenceTypeParameters
                tempFilterPredicate = (LambdaExpression)_funcletizer.ExtractParameters(
                    tempFilterPredicate, _parameters, parameterize: false, clearParameterizedValues: false,
                    _queryCompilationContext.IsPrecompiling);

                if (queryFilters.Count > 1)
                {
                    tempFilterPredicate = Expression.Lambda(
                        ReplacingExpressionVisitor.Replace(tempFilterPredicate.Parameters[0], commonParameter, tempFilterPredicate.Body));
                }

                tempFilterPredicate = (LambdaExpression)_queryTranslationPreprocessor.NormalizeQueryableMethod(tempFilterPredicate);
                filterPredicate = filterPredicate is null
                    ? tempFilterPredicate
                    : Expression.Lambda(Expression.AndAlso(filterPredicate.Body, tempFilterPredicate.Body), commonParameter);
            }

            // We need to do entity equality, but that requires a full method call on a query root to properly flow the
            // entity information through. Construct a MethodCall wrapper for the predicate with the proper query root.
            var filterWrapper = Expression.Call(
                QueryableMethods.Where.MakeGenericMethod(rootEntityType.ClrType),
                rootExpression,
                filterPredicate!);
            filterPredicate = filterWrapper.Arguments[1].UnwrapLambdaFromQuote();

            _parameterizedQueryFilterPredicateCache[cacheKey] = filterPredicate!;
        }

        filterPredicate =
            (LambdaExpression)new SelfReferenceEntityQueryableRewritingExpressionVisitor(this, entityType).Visit(
                filterPredicate!);

        // if we are constructing EntityQueryable of a derived type, we need to re-map filter predicate to the correct derived type
        var filterPredicateParameter = filterPredicate.Parameters[0];
        if (filterPredicateParameter.Type != sequenceType)
        {
            var newFilterPredicateParameter = Expression.Parameter(sequenceType, filterPredicateParameter.Name);
            var newFilterPredicateBody = ReplacingExpressionVisitor.Replace(
                filterPredicateParameter, newFilterPredicateParameter, filterPredicate.Body);
            filterPredicate = Expression.Lambda(newFilterPredicateBody, newFilterPredicateParameter);
        }

        var filteredResult = Expression.Call(
            QueryableMethods.Where.MakeGenericMethod(sequenceType),
            navigationExpansionExpression,
            filterPredicate);

        return Visit(filteredResult);
    }

    // Checks that the snapshots of a set operation's operands are compatible, and returns the snapshot of the result based on `primary`,
    // the operand whose element type the set operation takes, which is the first operand unless `primaryIsFirst` is false. An entity in
    // the result can be null where it's null in a row the result keeps: Union and Concat keep rows of both operands, so it's optional if
    // it is in either; Except keeps rows of the first, so it's optional as it is there; and Intersect keeps rows found in both, so it's
    // optional only if it is in both. This decides whether its navigations expand as optional, as the shaper's nullability does.
    private Expression MergeSetOperationTrees(Expression primary, Expression other, MethodInfo setOperation, bool primaryIsFirst)
    {
        switch (primary)
        {
            case EntityReference primaryEntityReference when other is EntityReference otherEntityReference:
                if (!primaryEntityReference.IncludePaths.Equals(otherEntityReference.IncludePaths))
                {
                    throw new InvalidOperationException(CoreStrings.SetOperationWithDifferentIncludesInOperands);
                }

                if (!_extensibilityHelper.AreQueryRootsCompatible(
                        primaryEntityReference.EntityQueryRootExpression, otherEntityReference.EntityQueryRootExpression))
                {
                    throw new InvalidOperationException(CoreStrings.IncompatibleSourcesForSetOperation);
                }

                var isOptional = setOperation == QueryableMethods.Except
                    ? (primaryIsFirst ? primaryEntityReference : otherEntityReference).IsOptional
                    : setOperation == QueryableMethods.Intersect
                        ? primaryEntityReference.IsOptional && otherEntityReference.IsOptional
                        : primaryEntityReference.IsOptional || otherEntityReference.IsOptional;

                // The snapshot is the primary operand's own copy, so it can be changed.
                primaryEntityReference.SetIsOptional(isOptional);

                return primaryEntityReference;

            case NewExpression primaryNewExpression when other is NewExpression otherNewExpression:
                if (primaryNewExpression.Arguments.Count != otherNewExpression.Arguments.Count)
                {
                    throw new InvalidOperationException(CoreStrings.SetOperationWithDifferentIncludesInOperands);
                }

                var arguments = new Expression[primaryNewExpression.Arguments.Count];
                for (var i = 0; i < arguments.Length; i++)
                {
                    arguments[i] = MergeSetOperationTrees(
                        primaryNewExpression.Arguments[i], otherNewExpression.Arguments[i], setOperation, primaryIsFirst);
                }

                return primaryNewExpression.Update(arguments);

            case MemberInitExpression primaryMemberInit:
                // The operands may initialize the same members in a different order, which are matched by member, or different
                // members, in which case the projection is opaque, as it is for any other type. The funcletizer has already rejected
                // bindings other than assignments.
                if (other is not MemberInitExpression otherMemberInit
                    || primaryMemberInit.NewExpression.Arguments.Count > 0
                    || otherMemberInit.NewExpression.Arguments.Count > 0
                    || primaryMemberInit.Bindings.Count != otherMemberInit.Bindings.Count)
                {
                    return Expression.Default(primaryMemberInit.Type);
                }

                var bindings = new MemberBinding[primaryMemberInit.Bindings.Count];
                for (var i = 0; i < bindings.Length; i++)
                {
                    var primaryBinding = (MemberAssignment)primaryMemberInit.Bindings[i];
                    if (otherMemberInit.Bindings.FirstOrDefault(b => b.Member == primaryBinding.Member) is not MemberAssignment
                        otherBinding)
                    {
                        return Expression.Default(primaryMemberInit.Type);
                    }

                    bindings[i] = primaryBinding.Update(
                        MergeSetOperationTrees(primaryBinding.Expression, otherBinding.Expression, setOperation, primaryIsFirst));
                }

                return primaryMemberInit.Update(primaryMemberInit.NewExpression, bindings);

            case DefaultExpression primaryDefaultExpression
                when other is DefaultExpression otherDefaultExpression
                && primaryDefaultExpression.Type != otherDefaultExpression.Type:
                throw new InvalidOperationException(CoreStrings.SetOperationWithDifferentIncludesInOperands);

            default:
                return primary;
        }
    }

    private static MethodCallExpression ConvertToEnumerable(MethodInfo queryableMethod, IEnumerable<Expression> arguments)
    {
        var genericTypeArguments = queryableMethod.IsGenericMethod
            ? queryableMethod.GetGenericArguments()
            : [];

        var enumerableArguments = arguments.Select(arg
            => arg is UnaryExpression { NodeType: ExpressionType.Quote, Operand: LambdaExpression } unaryExpression
                ? unaryExpression.Operand
                : arg).ToList();

        if (queryableMethod.Name == nameof(Enumerable.Min))
        {
            if (genericTypeArguments.Length == 1)
            {
                var resultType = genericTypeArguments[0];
                var enumerableMethod = EnumerableMethods.GetMinWithoutSelector(resultType);

                if (!IsNumericType(resultType))
                {
                    enumerableMethod = enumerableMethod.MakeGenericMethod(resultType);
                }

                return Expression.Call(enumerableMethod, enumerableArguments);
            }

            if (genericTypeArguments.Length == 2)
            {
                var resultType = genericTypeArguments[1];
                var enumerableMethod = EnumerableMethods.GetMinWithSelector(resultType);

                enumerableMethod = IsNumericType(resultType)
                    ? enumerableMethod.MakeGenericMethod(genericTypeArguments[0])
                    : enumerableMethod.MakeGenericMethod(genericTypeArguments);

                return Expression.Call(enumerableMethod, enumerableArguments);
            }
        }

        if (queryableMethod.Name == nameof(Enumerable.Max))
        {
            if (genericTypeArguments.Length == 1)
            {
                var resultType = genericTypeArguments[0];
                var enumerableMethod = EnumerableMethods.GetMaxWithoutSelector(resultType);

                if (!IsNumericType(resultType))
                {
                    enumerableMethod = enumerableMethod.MakeGenericMethod(resultType);
                }

                return Expression.Call(enumerableMethod, enumerableArguments);
            }

            if (genericTypeArguments.Length == 2)
            {
                var resultType = genericTypeArguments[1];
                var enumerableMethod = EnumerableMethods.GetMaxWithSelector(resultType);

                enumerableMethod = IsNumericType(resultType)
                    ? enumerableMethod.MakeGenericMethod(genericTypeArguments[0])
                    : enumerableMethod.MakeGenericMethod(genericTypeArguments);

                return Expression.Call(enumerableMethod, enumerableArguments);
            }
        }

        foreach (var method in typeof(Enumerable).GetTypeInfo().GetDeclaredMethods(queryableMethod.Name))
        {
            var enumerableMethod = method;
            if (enumerableMethod.IsGenericMethod)
            {
                if (genericTypeArguments != null
                    && enumerableMethod.GetGenericArguments().Length == genericTypeArguments.Length)
                {
                    enumerableMethod = enumerableMethod.MakeGenericMethod(genericTypeArguments);
                }
                else
                {
                    continue;
                }
            }

            var enumerableMethodParameters = enumerableMethod.GetParameters();
            if (enumerableMethodParameters.Length != enumerableArguments.Count)
            {
                continue;
            }

            var validMapping = true;
            for (var i = 0; i < enumerableMethodParameters.Length; i++)
            {
                if (!enumerableMethodParameters[i].ParameterType.IsAssignableFrom(enumerableArguments[i].Type))
                {
                    validMapping = false;
                    break;
                }
            }

            if (validMapping)
            {
                return Expression.Call(enumerableMethod, enumerableArguments);
            }
        }

        throw new InvalidOperationException(CoreStrings.CannotConvertQueryableToEnumerableMethod);

        static bool IsNumericType(Type type)
        {
            type = type.UnwrapNullableType();

            return type == typeof(int)
                || type == typeof(long)
                || type == typeof(float)
                || type == typeof(double)
                || type == typeof(decimal);
        }
    }

    private NavigationExpansionExpression CreateNavigationExpansionExpression(
        Expression sourceExpression,
        IEntityType entityType)
    {
        // if sourceExpression is not a query root we will throw when trying to construct temporal root expression
        // regular queries don't use the query root so they will still be fine
        var entityReference = new EntityReference(entityType, sourceExpression as EntityQueryRootExpression);
        PopulateEagerLoadedNavigations(entityReference.IncludePaths);

        var currentTree = new NavigationTreeExpression(entityReference);
        var parameterName = GetParameterName(entityType.ShortName()[0].ToString().ToLowerInvariant());

        return new NavigationExpansionExpression(sourceExpression, currentTree, currentTree, parameterName);
    }

    private Expression ExpandNavigationsForSource(
        NavigationExpansionExpression source,
        Expression expression,
        FilteredPrincipalRelaxation? relaxation = null)
    {
        expression = _removeRedundantNavigationComparisonExpressionVisitor.Visit(expression);
        expression = new ExpandingExpressionVisitor(this, source, _extensibilityHelper, relaxation).Visit(expression);
        expression = _subqueryMemberPushdownExpressionVisitor.Visit(expression);
        expression = Visit(expression);
        expression = _pendingSelectorExpandingExpressionVisitor.Visit(expression);

        return expression;
    }

    private static Expression RemapLambdaExpression(NavigationExpansionExpression source, LambdaExpression lambdaExpression)
        => ReplacingExpressionVisitor.Replace(lambdaExpression.Parameters[0], source.PendingSelector, lambdaExpression.Body);

    private LambdaExpression ProcessLambdaExpression(NavigationExpansionExpression source, LambdaExpression lambdaExpression)
        => GenerateLambda(ExpandNavigationsForSource(source, RemapLambdaExpression(source, lambdaExpression)), source.CurrentParameter);

    private LambdaExpression ProcessLambdaExpression(
        GroupByNavigationExpansionExpression groupBySource,
        LambdaExpression lambdaExpression)
        => Expression.Lambda(
            Visit(
                new GroupingElementReplacingExpressionVisitor(lambdaExpression.Parameters[0], groupBySource).Visit(
                    lambdaExpression.Body)),
            groupBySource.CurrentParameter);

    private static IEnumerable<INavigationBase> FindNavigations(IEntityType entityType, string navigationName)
    {
        var navigation = entityType.FindNavigation(navigationName);
        if (navigation != null)
        {
            yield return navigation;
        }
        else
        {
            foreach (var derivedNavigation in entityType.GetDerivedTypes()
                         .Select(et => et.FindDeclaredNavigation(navigationName)))
            {
                if (derivedNavigation != null)
                {
                    yield return derivedNavigation;
                }
            }
        }

        var skipNavigation = entityType.FindSkipNavigation(navigationName);
        if (skipNavigation != null)
        {
            yield return skipNavigation;
        }
        else
        {
            foreach (var derivedSkipNavigation in entityType.GetDerivedTypes()
                         .Select(et => et.FindDeclaredSkipNavigation(navigationName)))
            {
                if (derivedSkipNavigation != null)
                {
                    yield return derivedSkipNavigation;
                }
            }
        }
    }

    private LambdaExpression GenerateLambda(Expression body, ParameterExpression currentParameter)
        => Expression.Lambda(Reduce(body), currentParameter);

    private Expression UnwrapCollectionMaterialization(Expression expression)
    {
        while (expression is MethodCallExpression { Method.IsGenericMethod: true } innerMethodCall
               && innerMethodCall.Method.GetGenericMethodDefinition() is var innerMethod
               && (innerMethod == EnumerableMethods.AsEnumerable
                   || innerMethod == EnumerableMethods.ToList
                   || innerMethod == EnumerableMethods.ToArray))
        {
            expression = innerMethodCall.Arguments[0];
        }

        if (expression is MaterializeCollectionNavigationExpression materializeCollectionNavigationExpression)
        {
            expression = materializeCollectionNavigationExpression.Subquery;
        }

        switch (expression)
        {
            case OwnedNavigationReference { Navigation.IsCollection: true } ownedNavigationReference:
            {
                var currentTree = new NavigationTreeExpression(ownedNavigationReference.EntityReference);

                return new NavigationExpansionExpression(
                    Expression.Call(
                        QueryableMethods.AsQueryable.MakeGenericMethod(ownedNavigationReference.Type.GetSequenceType()),
                        ownedNavigationReference),
                    currentTree,
                    currentTree,
                    GetParameterName("o"));
            }

            case ComplexPropertyReference { Property.IsCollection: true } complexCollectionReference:
            {
                var currentTree = new NavigationTreeExpression(complexCollectionReference.ComplexTypeReference);

                return new NavigationExpansionExpression(
                    Expression.Call(
                        QueryableMethods.AsQueryable.MakeGenericMethod(complexCollectionReference.Type.GetSequenceType()),
                        complexCollectionReference),
                    currentTree,
                    currentTree,
                    GetParameterName("c"));
            }

            case PrimitiveCollectionReference primitiveCollectionReference:
            {
                var currentTree = new NavigationTreeExpression(Expression.Default(primitiveCollectionReference.Type.GetSequenceType()));

                return new NavigationExpansionExpression(
                    Expression.Call(
                        QueryableMethods.AsQueryable.MakeGenericMethod(primitiveCollectionReference.Type.GetSequenceType()),
                        primitiveCollectionReference),
                    currentTree,
                    currentTree,
                    GetParameterName("p"));
            }

            default:
                return expression;
        }
    }

    private string GetParameterName(string prefix)
    {
        var uniqueName = prefix;
        var index = 0;
        while (_parameterNames.Contains(uniqueName))
        {
            uniqueName = $"{prefix}{index++}";
        }

        _parameterNames.Add(uniqueName);
        return uniqueName;
    }

    private void PopulateEagerLoadedNavigations(IncludeTreeNode includeTreeNode)
    {
        var entityType = includeTreeNode.EntityType;

        if (!_queryCompilationContext.IgnoreAutoIncludes
            && !_nonCyclicAutoIncludeEntityTypes.Contains(entityType))
        {
            VerifyNoAutoIncludeCycles(entityType, [], []);
        }

        var outboundNavigations = GetOutgoingEagerLoadedNavigations(entityType);

        if (_queryCompilationContext.IgnoreAutoIncludes)
        {
            outboundNavigations = outboundNavigations.Where(n => n is INavigation { ForeignKey.IsOwnership: true });
        }

        foreach (var navigation in outboundNavigations)
        {
            includeTreeNode.AddNavigation(navigation, includeTreeNode.SetLoaded);
        }
    }

    private void VerifyNoAutoIncludeCycles(
        IEntityType entityType,
        HashSet<IEntityType> visitedEntityTypes,
        List<INavigationBase> navigationChain)
    {
        if (_nonCyclicAutoIncludeEntityTypes.Contains(entityType))
        {
            return;
        }

        if (!visitedEntityTypes.Add(entityType))
        {
            throw new InvalidOperationException(
                CoreStrings.AutoIncludeNavigationCycle(
                    navigationChain.Select(e => $"'{e.DeclaringEntityType.ShortName()}.{e.Name}'").Join()));
        }

        var autoIncludedNavigations = GetOutgoingEagerLoadedNavigations(entityType)
            .Where(n => n is not INavigation { ForeignKey.IsOwnership: true });

        foreach (var navigationBase in autoIncludedNavigations)
        {
            if (navigationChain.Count > 0
                && navigationChain[^1].Inverse == navigationBase
                && navigationBase is INavigation)
            {
                continue;
            }

            navigationChain.Add(navigationBase);
            VerifyNoAutoIncludeCycles(navigationBase.TargetEntityType, visitedEntityTypes, navigationChain);
            navigationChain.Remove(navigationBase);
        }

        _nonCyclicAutoIncludeEntityTypes.Add(entityType);
        visitedEntityTypes.Remove(entityType);
    }

    private static IEnumerable<INavigationBase> GetOutgoingEagerLoadedNavigations(IEntityType entityType)
        => entityType.GetNavigations()
            .Cast<INavigationBase>()
            .Concat(entityType.GetSkipNavigations())
            .Concat(entityType.GetDerivedNavigations())
            .Concat(entityType.GetDerivedSkipNavigations())
            .Where(n => n.IsEagerLoaded);

    private IncludeTreeNode PopulateIncludeTree(IncludeTreeNode includeTreeNode, Expression expression, bool setLoaded)
    {
        switch (expression)
        {
            case ParameterExpression:
                return includeTreeNode;

            case MethodCallExpression methodCallExpression
                when methodCallExpression.TryGetEFPropertyArguments(out var entityExpression, out var propertyName):
                if (TryExtractIncludeTreeNode(entityExpression, propertyName, out var addedEfPropertyNode))
                {
                    return addedEfPropertyNode;
                }

                break;

            case MemberExpression { Expression: not null } memberExpression:
                if (TryExtractIncludeTreeNode(memberExpression.Expression, memberExpression.Member.Name, out var addedNode))
                {
                    return addedNode;
                }

                break;
        }

        throw new InvalidOperationException(CoreStrings.InvalidIncludeExpression(expression));

        bool TryExtractIncludeTreeNode(
            Expression innerExpression,
            string propertyName,
            [NotNullWhen(true)] out IncludeTreeNode? addedNode)
        {
            innerExpression = innerExpression.UnwrapTypeConversion(out var convertedType);
            var innerIncludeTreeNode = PopulateIncludeTree(includeTreeNode, innerExpression, setLoaded);
            var entityType = innerIncludeTreeNode.EntityType;

            if (convertedType != null)
            {
                entityType = entityType.GetAllBaseTypes().Concat(entityType.GetDerivedTypesInclusive())
                    .FirstOrDefault(et => et.ClrType == convertedType);
                if (entityType == null)
                {
                    throw new InvalidOperationException(
                        CoreStrings.InvalidTypeConversionWithInclude(expression, convertedType.ShortDisplayName()));
                }
            }

            var navigation = (INavigationBase?)entityType.FindNavigation(propertyName)
                ?? entityType.FindSkipNavigation(propertyName);

            if (navigation != null)
            {
                addedNode = innerIncludeTreeNode.AddNavigation(navigation, setLoaded);

                // This is to add eager Loaded navigations when owner type is included.
                PopulateEagerLoadedNavigations(addedNode);

                return true;
            }

            addedNode = null;
            return false;
        }
    }

    private Expression Reduce(Expression source)
        => _reducingExpressionVisitor.Visit(source);

    // A new tree over the same elements: an element that can be null (from DefaultIfEmpty or the nullable side of a join) still
    // can be, so its reconstruction stays guarded.
    private NavigationTreeExpression SnapshotNavigationTree(Expression pendingSelector)
    {
        var navigationTree = new NavigationTreeExpression(SnapshotExpression(pendingSelector));
        if (pendingSelector is NavigationTreeExpression { IsNullable: true })
        {
            navigationTree.MarkAsNullable();
        }

        return navigationTree;
    }

    private bool IsNullableStructure(Expression structure)
        => _nullableStructures.Contains(structure);

    private Expression SnapshotExpression(Expression selector)
    {
        var snapshot = SnapshotExpressionCore(selector);
        if (snapshot is NewExpression or MemberInitExpression
            && (selector is NavigationTreeExpression { IsNullable: true } || _nullableStructures.Contains(selector)))
        {
            _nullableStructures.Add(snapshot);
        }

        return snapshot;
    }

    private Expression SnapshotExpressionCore(Expression selector)
    {
        switch (selector)
        {
            case EntityReference entityReference:
                return entityReference.Snapshot();

            case ComplexTypeReference complexTypeReference:
                return complexTypeReference;

            case NavigationTreeExpression navigationTreeExpression:
                return SnapshotExpression(navigationTreeExpression.Value);

            case NewExpression newExpression:
            {
                var allDefault = true;
                var arguments = new Expression[newExpression.Arguments.Count];
                for (var i = 0; i < newExpression.Arguments.Count; i++)
                {
                    arguments[i] = SnapshotExpression(newExpression.Arguments[i]);
                    allDefault &= arguments[i].NodeType == ExpressionType.Default;
                }

                return allDefault
                    ? Expression.Default(newExpression.Type)
                    : newExpression.Update(arguments);
            }

            case MemberInitExpression memberInitExpression
                when memberInitExpression.Bindings.All(b => b is MemberAssignment):
            {
                var newExpression = SnapshotExpression(memberInitExpression.NewExpression);
                var allDefault = newExpression.NodeType == ExpressionType.Default;
                var bindings = new MemberBinding[memberInitExpression.Bindings.Count];
                for (var i = 0; i < bindings.Length; i++)
                {
                    var binding = (MemberAssignment)memberInitExpression.Bindings[i];
                    var expression = SnapshotExpression(binding.Expression);
                    bindings[i] = binding.Update(expression);
                    allDefault &= expression.NodeType == ExpressionType.Default;
                }

                return allDefault
                    ? Expression.Default(memberInitExpression.Type)
                    : memberInitExpression.Update(
                        newExpression as NewExpression ?? memberInitExpression.NewExpression, bindings);
            }

            case OwnedNavigationReference ownedNavigationReference:
                return ownedNavigationReference.EntityReference.Snapshot();

            default:
                return Expression.Default(selector.Type);
        }
    }

    private static EntityReference? UnwrapEntityReference(Expression? expression)
        => UnwrapStructuralTypeReference(expression) as EntityReference;

    private static Expression? UnwrapStructuralTypeReference(Expression? expression)
        => expression switch
        {
            EntityReference entityReference => entityReference,
            ComplexTypeReference complexTypeReference => complexTypeReference,
            ComplexPropertyReference complexPropertyReference => complexPropertyReference.ComplexTypeReference,
            NavigationTreeExpression navigationTreeExpression => UnwrapStructuralTypeReference(navigationTreeExpression.Value),
            NavigationExpansionExpression navigationExpansionExpression
                when navigationExpansionExpression.CardinalityReducingGenericMethodInfo is not null
                => UnwrapStructuralTypeReference(navigationExpansionExpression.PendingSelector),
            OwnedNavigationReference ownedNavigationReference => ownedNavigationReference.EntityReference,
            MemberExpression memberExpression when TryGetSnapshottedMember(memberExpression) is { } snapshottedMember
                => UnwrapStructuralTypeReference(snapshottedMember),

            _ => null,
        };

    // A member of a projection which has been applied to the source, such as e.o where e came out of Select(o => new { o }).Distinct().
    // The snapshot of the projection knows what the member refers to, even though it's now read off the element.
    private static Expression? TryGetSnapshottedMember(MemberExpression memberExpression)
    {
        var projection = memberExpression.Expression switch
        {
            NavigationTreeExpression navigationTreeExpression => navigationTreeExpression.Value,
            MemberExpression innerMemberExpression => TryGetSnapshottedMember(innerMemberExpression),
            _ => null
        };

        switch (projection)
        {
            case NewExpression { Members: { } members } newExpression:
                var index = members.IndexOf(memberExpression.Member);
                return index >= 0 ? newExpression.Arguments[index] : null;

            case MemberInitExpression memberInitExpression:
                return memberInitExpression.Bindings.OfType<MemberAssignment>()
                    .FirstOrDefault(b => b.Member == memberExpression.Member)?.Expression;

            default:
                return null;
        }
    }
}
