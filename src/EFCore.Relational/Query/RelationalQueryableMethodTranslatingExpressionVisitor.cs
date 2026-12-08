// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore.Query.Internal;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace Microsoft.EntityFrameworkCore.Query;

/// <inheritdoc />
public partial class RelationalQueryableMethodTranslatingExpressionVisitor : QueryableMethodTranslatingExpressionVisitor
{
    private const string SqlQuerySingleColumnAlias = "Value";

    /// <summary>
    ///     The number of aggregates which can be projected alongside a grouping's elements as window functions. The window values ride
    ///     along with the element in a <see cref="ValueTuple" />, whose last type argument is a nested tuple rather than a value of its
    ///     own; a projection with more aggregates than fit keeps the regular GROUP BY translation.
    /// </summary>
    private const int MaxWindowFunctionAggregates = 6;

    private static readonly Type[] ValueTupleTypes =
    [
        typeof(ValueTuple<,>), typeof(ValueTuple<,,>), typeof(ValueTuple<,,,>), typeof(ValueTuple<,,,,>),
        typeof(ValueTuple<,,,,,>), typeof(ValueTuple<,,,,,,>)
    ];

    private readonly RelationalSqlTranslatingExpressionVisitor _sqlTranslator;
    private readonly SharedTypeEntityExpandingExpressionVisitor _sharedTypeEntityExpandingExpressionVisitor;
    private readonly RelationalProjectionBindingExpressionVisitor _projectionBindingExpressionVisitor;
    private readonly RelationalQueryCompilationContext _queryCompilationContext;
    private readonly SqlAliasManager _sqlAliasManager;
    private readonly IRelationalTypeMappingSource _typeMappingSource;
    private readonly ISqlExpressionFactory _sqlExpressionFactory;
    private readonly bool _subquery;
    private readonly ParameterTranslationMode _collectionParameterTranslationMode;

    private Expression? _rootExpression;
    private bool _isRootOperator;

    // The query the next TranslateExpression call's SQL goes into, when its caller knows; see TranslateExpressionInScope.
    private SelectExpression? _translationScope;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public const string ValuesOrderingColumnName = "_ord";

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public const string ValuesValueColumnName = "Value";

    /// <summary>
    ///     Creates a new instance of the <see cref="QueryableMethodTranslatingExpressionVisitor" /> class.
    /// </summary>
    /// <param name="dependencies">Parameter object containing dependencies for this class.</param>
    /// <param name="relationalDependencies">Parameter object containing relational dependencies for this class.</param>
    /// <param name="queryCompilationContext">The query compilation context object to use.</param>
    public RelationalQueryableMethodTranslatingExpressionVisitor(
        QueryableMethodTranslatingExpressionVisitorDependencies dependencies,
        RelationalQueryableMethodTranslatingExpressionVisitorDependencies relationalDependencies,
        RelationalQueryCompilationContext queryCompilationContext)
        : base(dependencies, queryCompilationContext, subquery: false)
    {
        RelationalDependencies = relationalDependencies;

        var sqlExpressionFactory = relationalDependencies.SqlExpressionFactory;
        _queryCompilationContext = queryCompilationContext;
        _sqlAliasManager = queryCompilationContext.SqlAliasManager;
        _sqlTranslator = relationalDependencies.RelationalSqlTranslatingExpressionVisitorFactory.Create(queryCompilationContext, this);
        _sharedTypeEntityExpandingExpressionVisitor = new SharedTypeEntityExpandingExpressionVisitor(this);
        _projectionBindingExpressionVisitor = new RelationalProjectionBindingExpressionVisitor(this, _sqlTranslator);
        _typeMappingSource = relationalDependencies.TypeMappingSource;
        _sqlExpressionFactory = sqlExpressionFactory;
        _subquery = false;
        _collectionParameterTranslationMode =
            RelationalOptionsExtension.Extract(queryCompilationContext.ContextOptions).ParameterizedCollectionMode;
    }

    /// <summary>
    ///     Relational provider-specific dependencies for this service.
    /// </summary>
    protected virtual RelationalQueryableMethodTranslatingExpressionVisitorDependencies RelationalDependencies { get; }

    /// <summary>
    ///     Creates a new instance of the <see cref="QueryableMethodTranslatingExpressionVisitor" /> class.
    /// </summary>
    /// <param name="parentVisitor">A parent visitor to create subquery visitor for.</param>
    protected RelationalQueryableMethodTranslatingExpressionVisitor(
        RelationalQueryableMethodTranslatingExpressionVisitor parentVisitor)
        : base(parentVisitor.Dependencies, parentVisitor.QueryCompilationContext, subquery: true)
    {
        RelationalDependencies = parentVisitor.RelationalDependencies;
        _queryCompilationContext = parentVisitor._queryCompilationContext;
        _sqlAliasManager = _queryCompilationContext.SqlAliasManager;
        _sqlTranslator = RelationalDependencies.RelationalSqlTranslatingExpressionVisitorFactory.Create(
            parentVisitor._queryCompilationContext, parentVisitor);
        _sharedTypeEntityExpandingExpressionVisitor = new SharedTypeEntityExpandingExpressionVisitor(this);
        _projectionBindingExpressionVisitor = new RelationalProjectionBindingExpressionVisitor(this, _sqlTranslator);
        _typeMappingSource = parentVisitor._typeMappingSource;
        _sqlExpressionFactory = parentVisitor._sqlExpressionFactory;
        _subquery = true;
        _collectionParameterTranslationMode = RelationalOptionsExtension.Extract(parentVisitor._queryCompilationContext.ContextOptions)
            .ParameterizedCollectionMode;
    }

    /// <inheritdoc />
    protected override Expression VisitExtension(Expression node)
    {
        switch (node)
        {
            case FromSqlQueryRootExpression fromSqlQueryRootExpression:
            {
                var table = fromSqlQueryRootExpression.EntityType.GetDefaultMappings().Single().Table;
                var alias = _sqlAliasManager.GenerateTableAlias(table);

                return CreateShapedQueryExpression(
                    fromSqlQueryRootExpression.EntityType,
                    CreateSelect(
                        fromSqlQueryRootExpression.EntityType,
                        new FromSqlExpression(alias, table, fromSqlQueryRootExpression.Sql, fromSqlQueryRootExpression.Argument)));
            }

            case TableValuedFunctionQueryRootExpression tableValuedFunctionQueryRootExpression:
            {
                var function = tableValuedFunctionQueryRootExpression.Function;
                var arguments = new List<SqlExpression>();
                foreach (var arg in tableValuedFunctionQueryRootExpression.Arguments)
                {
                    var sqlArgument = TranslateExpression(arg);
                    if (sqlArgument == null)
                    {
                        string call;
                        var methodInfo = function.DbFunctions.Last().MethodInfo;
                        if (methodInfo != null)
                        {
                            var methodCall = Expression.Call(
                                // Declaring types would be derived db context.
                                Expression.Default(methodInfo.DeclaringType!),
                                methodInfo,
                                tableValuedFunctionQueryRootExpression.Arguments);

                            call = methodCall.Print();
                        }
                        else
                        {
                            call = $"{function.DbFunctions.Last().Name}()";
                        }

                        throw new InvalidOperationException(
                            TranslationErrorDetails == null
                                ? CoreStrings.TranslationFailed(call)
                                : CoreStrings.TranslationFailedWithDetails(call, TranslationErrorDetails));
                    }

                    arguments.Add(sqlArgument);
                }

                var entityType = tableValuedFunctionQueryRootExpression.EntityType;
                var alias = _sqlAliasManager.GenerateTableAlias(function);
                var translation = new TableValuedFunctionExpression(alias, function, arguments);
                var queryExpression = CreateSelect(entityType, translation);

                return CreateShapedQueryExpression(entityType, queryExpression);
            }

            case EntityQueryRootExpression entityQueryRootExpression
                when entityQueryRootExpression.GetType() == typeof(EntityQueryRootExpression)
                && entityQueryRootExpression.EntityType.GetSqlQueryMappings().FirstOrDefault(m => m.IsDefaultSqlQueryMapping)?.SqlQuery is
                { } sqlQuery:
            {
                // TODO: Use the SqlQuery directly instead of the default mapping once hierarchy support is implemented.
                // Issue #21660
                var table = entityQueryRootExpression.EntityType.GetDefaultMappings().Single().Table;
                var alias = _sqlAliasManager.GenerateTableAlias(table);

                return CreateShapedQueryExpression(
                    entityQueryRootExpression.EntityType,
                    CreateSelect(
                        entityQueryRootExpression.EntityType,
                        new FromSqlExpression(alias, table, sqlQuery.Sql, Expression.Constant(Array.Empty<object>(), typeof(object[])))));
            }

            case GroupByShaperExpression groupByShaperExpression:
                var groupShapedQueryExpression = groupByShaperExpression.GroupingEnumerable;
                var groupSourceSelectExpression = (SelectExpression)groupShapedQueryExpression.QueryExpression;
                var groupClonedSelectExpression = groupSourceSelectExpression.Clone();

                // #22517/#30915: this clone is (re)translating a grouping-element subquery (e.g.
                // `els.Select(...).FirstOrDefault()`), so any non-entity nullability marker recorded on the source
                // grouping SelectExpression must be carried over the same way ApplyGrouping does it -- otherwise the
                // marker is stranded on groupSourceSelectExpression, which nothing consults once this clone is the
                // one actually translated, and the whole-object null gate never fires for this subquery.
                // RemapGroupingElementShaper rebuilds the shaper and owns that transfer (fail-safe; see its comments).
                // Note: groupSourceSelectExpression here is the clone ApplyGrouping already populated -- this is the
                // second hop of the propagation, not the origin, so the marker binding resolves against it.
                var groupRebuiltShaperExpression = groupSourceSelectExpression.RemapGroupingElementShaper(
                    groupClonedSelectExpression, groupShapedQueryExpression.ShaperExpression);

                return new ShapedQueryExpression(groupClonedSelectExpression, groupRebuiltShaperExpression);

            case ShapedQueryExpression shapedQueryExpression:
                var subquerySourceSelectExpression = (SelectExpression)shapedQueryExpression.QueryExpression;

                // #22517/#30915: unlike the GroupByShaperExpression case above, this non-grouping subquery clone does NOT
                // carry non-entity nullability markers across. It is safe today because a non-grouping subquery is bound to
                // completion -- its markers created and consumed by the projection binder in the same window -- before it is
                // embedded, so no live marker ever reaches this clone (verified: this case is never hit with a live marker
                // across the whole #30915 suite, whereas the grouping sibling is). Clone() deliberately drops markers (see the
                // _nonEntityNullabilityMarkers field comment), so if a future change ever routed a live marker here it would be
                // silently stranded and the whole-object null gate would regress to a throw. Assert the invariant so that
                // regression surfaces loudly in Debug; the fix would be to route through the same marker-aware remap the
                // grouping case uses (SelectExpression.RemapGroupingElementShaper).
                Check.DebugAssert(
                    !subquerySourceSelectExpression.HasNonEntityNullabilityMarkers,
                    "Non-grouping subquery clone carries a live non-entity nullability marker; it would be stranded by Clone(). "
                    + "Route it through a marker-aware remap as the GroupByShaperExpression case does.");

                var clonedSelectExpression = subquerySourceSelectExpression.Clone();
                return new ShapedQueryExpression(
                    clonedSelectExpression,
                    new QueryExpressionReplacingExpressionVisitor(shapedQueryExpression.QueryExpression, clonedSelectExpression)
                        .Visit(shapedQueryExpression.ShaperExpression));

            case SqlQueryRootExpression sqlQueryRootExpression:
            {
                var typeMapping = RelationalDependencies.TypeMappingSource.FindMapping(
                    sqlQueryRootExpression.ElementType, RelationalDependencies.Model);

                if (typeMapping == null)
                {
                    throw new InvalidOperationException(
                        RelationalStrings.SqlQueryUnmappedType(sqlQueryRootExpression.ElementType.DisplayName()));
                }

                var alias = _sqlAliasManager.GenerateTableAlias("sql");
                var selectExpression = new SelectExpression(
                    [new FromSqlExpression(alias, sqlQueryRootExpression.Sql, sqlQueryRootExpression.Argument)],
                    new ColumnExpression(
                        SqlQuerySingleColumnAlias,
                        alias,
                        sqlQueryRootExpression.Type.UnwrapNullableType(),
                        typeMapping,
                        sqlQueryRootExpression.Type.IsNullableType()),
                    identifier: [],
                    _sqlAliasManager);

                Expression shaperExpression = new ProjectionBindingExpression(
                    selectExpression, new ProjectionMember(), sqlQueryRootExpression.ElementType.MakeNullable());

                if (sqlQueryRootExpression.ElementType != shaperExpression.Type)
                {
                    Check.DebugAssert(
                        sqlQueryRootExpression.ElementType.MakeNullable() == shaperExpression.Type,
                        "expression.Type must be nullable of targetType");

                    shaperExpression = Expression.Convert(shaperExpression, sqlQueryRootExpression.ElementType);
                }

                return new ShapedQueryExpression(selectExpression, shaperExpression);
            }

            case JsonQueryExpression jsonQueryExpression:
                return TransformJsonQueryToTable(jsonQueryExpression) ?? base.VisitExtension(node);

            default:
                return base.VisitExtension(node);
        }
    }

    /// <inheritdoc />
    protected override Expression VisitMethodCall(MethodCallExpression node)
    {
        // Operators are translated after their source has been visited, so this needs restoring rather than just clearing: by the time
        // the query's last operator is translated, the ones nested inside it have already had their turn.
        var parentIsRootOperator = _isRootOperator;
        _isRootOperator = ReferenceEquals(node, _rootExpression);

        try
        {
            return VisitMethodCallCore(node);
        }
        finally
        {
            _isRootOperator = parentIsRootOperator;
        }
    }

    /// <summary>
    ///     Whether the database supports <c>GROUP BY GROUPING SETS</c>. When it does, concatenated aggregate queries that group
    ///     the same source by different subsets of a common key are translated to a single query with grouping sets.
    /// </summary>
    /// <remarks>
    ///     The grouping sets must return the rows which the queries would return separately. In particular, a set with no columns
    ///     must not return a row when there are no rows to group; see <see cref="EmptyGroupingSetReturnsRowForEmptySource" />.
    /// </remarks>
    protected virtual bool SupportsGroupingSets
        => false;

    /// <summary>
    ///     Whether a grouping set with no columns returns a row when there are no rows to group, as it does in standard SQL.
    ///     A LINQ grouping has no groups then, so by default such a row is filtered out with <c>HAVING COUNT(*) &gt; 0</c>.
    ///     A provider whose database doesn't return the row can override this to leave the filter out.
    /// </summary>
    protected virtual bool EmptyGroupingSetReturnsRowForEmptySource
        => true;

    /// <summary>
    ///     Creates an expression telling which grouping set a row comes from: an integer with a bit for each of the given
    ///     grouping columns, the first one being the highest, which is set when the row isn't grouped by that column.
    /// </summary>
    /// <param name="columns">The columns of all the grouping sets.</param>
    protected virtual SqlExpression CreateGroupingId(IReadOnlyList<SqlExpression> columns)
        => _sqlExpressionFactory.Function("GROUPING", columns, nullable: false, columns.Select(_ => false), typeof(int));

    private ShapedQueryExpression? TryTranslateGroupingSets(MethodCallExpression setOperation)
    {
        var setOperationMethod = setOperation.Method.GetGenericMethodDefinition();
        var branches =
            new List<(Expression Source, LambdaExpression KeySelector, LambdaExpression? ElementSelector,
                List<LambdaExpression> Predicates, LambdaExpression Selector)>();
        if (!TryCollect(setOperation))
        {
            return null;
        }

        // The branches are evaluated separately, which shows when they contain something that differs between evaluations.
#pragma warning disable EF1001 // Internal EF Core API usage.
        if (GroupingConcatLoweringExpressionVisitor.ContainsVolatileCall(setOperation))
#pragma warning restore EF1001 // Internal EF Core API usage.
        {
            return null;
        }

        // A string aggregate can't always be computed over grouping sets: SQL Server rejects STRING_AGG there.
        var stringAggregateFinder = new ExpressionFindingExpressionVisitor(
            e => e is MethodCallExpression { Method: { Name: nameof(string.Join) or nameof(string.Concat) } method } call
                && method.DeclaringType == typeof(string)
                && call.Arguments.Any(a => a.Type != typeof(string) && a.Type.TryGetSequenceType() is not null));
        stringAggregateFinder.Visit(setOperation);
        if (stringAggregateFinder.Found)
        {
            return null;
        }

        var (firstSource, firstKeySelector, _, firstPredicates, _) = branches[0];
        var element = firstKeySelector.Parameters[0];

        // Every distinct key expression of the branches is a dimension, standing in for the grouping column until that is known.
        var dimensions = new List<(Expression Expression, ParameterExpression Placeholder)>();
        var sets = new List<IReadOnlyList<int>>(branches.Count);
        var keys = new Expression[branches.Count];
        for (var i = 0; i < branches.Count; i++)
        {
            var (source, keySelector, _, predicates, _) = branches[i];
            if (predicates.Count != firstPredicates.Count
                || !AreEqual(source, firstSource))
            {
                return null;
            }

            var set = new List<int>();
            keys[i] = BindKey(ReplacingExpressionVisitor.Replace(keySelector.Parameters[0], element, keySelector.Body), set);
            sets.Add(set);
        }

        // Tuples stand in for the key type, which has to hold the dimensions of all the branches.
        if (dimensions.Count is 0 or > 7)
        {
            return null;
        }

        // The elements of the branches may differ in constants, as long as nothing reads those.
        var elements = branches
            .Select(b => b.ElementSelector is { } selector
                ? ReplacingExpressionVisitor.Replace(selector.Parameters[0], element, selector.Body)
                : element)
            .ToList();
        var differingMembers = new List<MemberInfo>();
        if (!elements.All(e => AreEqual(e, elements[0])))
        {
            if (elements[0] is not NewExpression { Members: { } members } firstElement
                || elements.Any(e => e is not NewExpression other || other.Constructor != firstElement.Constructor))
            {
                return null;
            }

            for (var i = 0; i < members.Count; i++)
            {
                var arguments = elements.Select(e => ((NewExpression)e).Arguments[i]).ToList();
                if (arguments.All(a => AreEqual(a, arguments[0])))
                {
                    continue;
                }

                if (!arguments.All(a => a is ConstantExpression))
                {
                    return null;
                }

                differingMembers.Add(members[i]);
            }
        }

        var keyType = TupleTypes[dimensions.Count - 1].MakeGenericType(dimensions.Select(d => d.Expression.Type).ToArray());
        var grouping = Expression.Parameter(typeof(IGrouping<,>).MakeGenericType(keyType, elements[0].Type), "g");
        var groupingId = Expression.Parameter(typeof(int), "groupingId");
        var groupingKey = Expression.Property(grouping, nameof(IGrouping<,>.Key));

        var predicateBodies = new Expression[firstPredicates.Count];
        for (var i = 0; i < predicateBodies.Length; i++)
        {
            if (Merge(branches.Select((b, j) => Bind(b.Predicates[i], keys[j])).ToList()) is not { } predicate)
            {
                return null;
            }

            predicateBodies[i] = predicate;
        }

        if (Merge(branches.Select((b, j) => Bind(b.Selector, keys[j])).ToList()) is not { } selectorBody)
        {
            return null;
        }

        var placeholderReplacer = new ReplacingExpressionVisitor(
            dimensions.Select(d => d.Placeholder).ToArray(),
            dimensions.Select(Expression (_, n) => Expression.Property(groupingKey, "Item" + (n + 1))).ToArray());
        var lambdas = predicateBodies.Append(selectorBody)
            .Select(b => Expression.Lambda(placeholderReplacer.Visit(b), grouping))
            .ToList();

        // Inside an aggregate a key member is the source column, which unlike the key isn't null for the sets leaving it out.
        if (lambdas.Any(GroupingReferenceFindingExpressionVisitor.IsReferencedInNestedLambda))
        {
            return null;
        }

        if (differingMembers.Count > 0)
        {
            // Only the first branch's elements are kept, which is the same for the others as long as these aren't read.
            var finder = new ExpressionFindingExpressionVisitor(
                e => e is MemberExpression member && differingMembers.Contains(member.Member));
            foreach (var lambda in lambdas)
            {
                finder.Visit(lambda.Body);
            }

            if (finder.Found)
            {
                return null;
            }
        }

        // Translated directly rather than through Visit, so that a failure isn't reported against this synthesized grouping.
        if (Visit(firstSource) is not ShapedQueryExpression translatedSource
            || TranslateGroupBy(
                translatedSource,
                Expression.Lambda(
                    Expression.New(
                        keyType.GetConstructors()[0],
                        dimensions.Select(d => d.Expression),
                        dimensions.Select(MemberInfo (_, n) => keyType.GetProperty("Item" + (n + 1))!)),
                    element),
                elements[0] == element ? null : Expression.Lambda(elements[0], element),
                resultSelector: null)
            is not
            {
                QueryExpression: SelectExpression selectExpression,
                ShaperExpression: RelationalGroupByShaperExpression { ResultSelector: null } groupByShaper
            } translated
            || selectExpression.GroupBy.Count != dimensions.Count)
        {
            return null;
        }

        var columns = selectExpression.GroupBy.ToList();
        if (selectExpression.ApplyGroupingSets(groupByShaper, sets) is not { } groupingSetsShaper)
        {
            return null;
        }

        // The key columns have to be nullable by the time the rest of the query is translated over them.
        translated = translated.UpdateShaperExpression(groupingSetsShaper);

        if (EmptyGroupingSetReturnsRowForEmptySource && sets.Any(s => s.Count == 0))
        {
            selectExpression.ApplyPredicate(
                _sqlExpressionFactory.GreaterThan(
                    _sqlExpressionFactory.Function(
                        "COUNT",
                        [_sqlExpressionFactory.Fragment("*")],
                        nullable: false,
                        argumentsPropagateNullability: [false],
                        typeof(int)),
                    _sqlExpressionFactory.Constant(0)));
        }

        var groupingIdFunction = CreateGroupingId(columns);
        for (var i = 0; i < lambdas.Count; i++)
        {
            lambdas[i] = Expression.Lambda(
                ReplacingExpressionVisitor.Replace(groupingId, groupingIdFunction, lambdas[i].Body), lambdas[i].Parameters);
        }

        foreach (var predicate in lambdas.SkipLast(1))
        {
            if (TranslateWhere(translated, predicate) is not { } filtered)
            {
                return null;
            }

            translated = filtered;
        }

        // Reading the elements of the groups turns the grouping into a partitioning or an ordering, which the sets can't be.
        if (TranslateSelect(translated, lambdas[^1]) is not
            {
                QueryExpression: SelectExpression { GroupBy: [GroupingSetsExpression] } projected,
                ShaperExpression: not RelationalGroupByShaperExpression
            } result
            || projected.ContainsSubqueryOverGroupingSets())
        {
            return null;
        }

        if (setOperationMethod == QueryableMethods.Concat)
        {
            return result;
        }

        if (projected.HasClientProjections)
        {
            return null;
        }

        projected.ApplyDistinctOverGroupingSets();
        return result;

        // The branches come with differently named lambda parameters, which the comparer would take for a difference.
        static bool AreEqual(Expression left, Expression right)
            => ExpressionEqualityComparer.Instance.Equals(
                new ParameterNormalizingExpressionVisitor().Visit(left), new ParameterNormalizingExpressionVisitor().Visit(right));

        // Replaces the parts of a key which are grouped by with the placeholders of their dimensions; constants stay as they are.
        Expression BindKey(Expression key, List<int> set)
        {
            if (key is NewExpression { Members: not null } composite)
            {
                return composite.Update(composite.Arguments.Select(a => BindKey(a, set)));
            }

            if (key.UnwrapTypeConversion(out _) is ConstantExpression)
            {
                return key;
            }

            var index = dimensions.FindIndex(d => AreEqual(d.Expression, key));
            if (index == -1)
            {
                index = dimensions.Count;
                dimensions.Add((key, Expression.Parameter(key.Type, "d" + index)));
            }

            if (!set.Contains(index))
            {
                set.Add(index);
            }

            return dimensions[index].Placeholder;
        }

        // Rewrites the body of a lambda over a grouping of a branch to be over the common grouping.
        Expression? Bind(LambdaExpression lambda, Expression key)
            => new GroupingBindingExpressionVisitor(lambda.Parameters[0], grouping, key).Bind(lambda.Body);

        // The branches have to produce the same thing, except that a dimension may be null where the branch doesn't group by it.
        Expression? Merge(IReadOnlyList<Expression?> expressions)
        {
            if (expressions.Any(e => e is null))
            {
                return null;
            }

            var first = expressions[0]!;
            if (expressions.All(e => AreEqual(e!, first)))
            {
                return first;
            }

            if (MergeDimension(expressions) is { } dimension)
            {
                return dimension;
            }

            if (MergeBySet(expressions) is { } conditional)
            {
                return conditional;
            }

            var decomposed = expressions.Select(e => Decompose(e!)).ToList();
            if (decomposed[0] is not var (shape, children, update)
                || decomposed.Any(d => d is null || !d.Value.Shape.Equals(shape)))
            {
                return null;
            }

            var merged = new Expression?[children.Count];
            for (var i = 0; i < merged.Length; i++)
            {
                var parts = decomposed.Select(d => d!.Value.Children[i]).ToList();
                if (parts.All(p => p is null))
                {
                    continue;
                }

                if (Merge(parts) is not { } part)
                {
                    return null;
                }

                merged[i] = part;
            }

            return update(merged);
        }

        // A dimension has to be produced by exactly the branches that group by it, and be null in the others.
        Expression? MergeDimension(IReadOnlyList<Expression?> expressions)
        {
            Expression? dimension = null;
            var index = -1;
            var grouped = new bool[expressions.Count];
            for (var i = 0; i < grouped.Length; i++)
            {
                var expression = expressions[i]!;
                switch (expression.UnwrapTypeConversion(out _))
                {
                    case ConstantExpression { Value: null }:
                        continue;

                    case ParameterExpression placeholder when dimension is null || AreEqual(dimension, expression):
                        dimension = expression;
                        index = dimensions.FindIndex(d => d.Placeholder == placeholder);
                        grouped[i] = true;
                        continue;

                    default:
                        return null;
                }
            }

            return index != -1
                && expressions.All(e => e!.Type == dimension!.Type)
                && sets.Select((s, i) => s.Contains(index) == grouped[i]).All(e => e)
                    ? dimension
                    : null;
        }

        // Constants and dimensions which differ between the branches are chosen by the set a row comes from.
        Expression? MergeBySet(IReadOnlyList<Expression?> expressions)
        {
            var cases = new List<(int GroupingId, Expression Expression)>();
            for (var i = 0; i < expressions.Count; i++)
            {
                var expression = expressions[i]!;
                var unwrapped = expression.UnwrapTypeConversion(out _);
                if (expression.Type != expressions[0]!.Type
                    || unwrapped is not (ConstantExpression or ParameterExpression)
                    || (unwrapped is ParameterExpression placeholder
                        && !sets[i].Contains(dimensions.FindIndex(d => d.Placeholder == placeholder))))
                {
                    return null;
                }

                // The bit of a dimension is set when a row isn't grouped by it, with the first dimension as the highest bit.
                var id = Enumerable.Range(0, dimensions.Count)
                    .Where(d => !sets[i].Contains(d))
                    .Sum(d => 1 << (dimensions.Count - 1 - d));
                var index = cases.FindIndex(c => c.GroupingId == id);
                if (index == -1)
                {
                    cases.Add((id, expression));
                }
                else if (!AreEqual(cases[index].Expression, expression))
                {
                    // Two branches with the same set can't be told apart.
                    return null;
                }
            }

            var result = cases[^1].Expression;
            for (var i = cases.Count - 2; i >= 0; i--)
            {
                result = Expression.Condition(
                    Expression.Equal(groupingId, Expression.Constant(cases[i].GroupingId)), cases[i].Expression, result);
            }

            return result;
        }

        static ((ExpressionType, object?, Type) Shape, IReadOnlyList<Expression?> Children, Func<Expression?[], Expression> Update)?
            Decompose(Expression expression)
            => expression switch
            {
                NewExpression e => ((e.NodeType, e.Constructor, e.Type), e.Arguments, c => e.Update(c!)),
                UnaryExpression e => ((e.NodeType, e.Method, e.Type), [e.Operand], c => e.Update(c[0]!)),
                BinaryExpression { Conversion: null } e
                    => ((e.NodeType, e.Method, e.Type), [e.Left, e.Right], c => e.Update(c[0]!, null, c[1]!)),
                MethodCallExpression e => ((e.NodeType, e.Method, e.Type), [e.Object, .. e.Arguments], c => e.Update(c[0], c.Skip(1)!)),
                MemberExpression e => ((e.NodeType, e.Member, e.Type), [e.Expression], c => e.Update(c[0])),
                ConditionalExpression e
                    => ((e.NodeType, null, e.Type), [e.Test, e.IfTrue, e.IfFalse], c => e.Update(c[0]!, c[1]!, c[2]!)),
                _ => null
            };

        bool TryCollect(Expression expression)
        {
            switch (expression)
            {
                case MethodCallExpression { Method.IsGenericMethod: true, Arguments: [var first, var second] } call
                    when call.Method.GetGenericMethodDefinition() == setOperationMethod:
                    return TryCollect(first) && TryCollect(second);

                case MethodCallExpression { Method.IsGenericMethod: true, Arguments: [var inner, var selector] } select
                    when select.Method.GetGenericMethodDefinition() == QueryableMethods.Select:
                    var predicates = new List<LambdaExpression>();
                    while (inner is MethodCallExpression { Method.IsGenericMethod: true, Arguments: [var filtered, var predicate] } where
                           && where.Method.GetGenericMethodDefinition() == QueryableMethods.Where)
                    {
                        predicates.Insert(0, predicate.UnwrapLambdaFromQuote());
                        inner = filtered;
                    }

                    if (inner is MethodCallExpression { Method.IsGenericMethod: true } groupBy
                        && groupBy.Method.GetGenericMethodDefinition() is var groupByMethod
                        && (groupByMethod == QueryableMethods.GroupByWithKeySelector
                            || groupByMethod == QueryableMethods.GroupByWithKeyElementSelector))
                    {
                        branches.Add(
                            (groupBy.Arguments[0], groupBy.Arguments[1].UnwrapLambdaFromQuote(),
                                groupBy.Arguments.Count == 3 ? groupBy.Arguments[2].UnwrapLambdaFromQuote() : null, predicates,
                                selector.UnwrapLambdaFromQuote()));
                        return true;
                    }

                    return false;

                default:
                    return false;
            }
        }
    }

    private static readonly Type[] TupleTypes =
    [
        typeof(Tuple<>), typeof(Tuple<,>), typeof(Tuple<,,>), typeof(Tuple<,,,>), typeof(Tuple<,,,,>), typeof(Tuple<,,,,,>),
        typeof(Tuple<,,,,,,>)
    ];

    private sealed class GroupingBindingExpressionVisitor(ParameterExpression source, ParameterExpression target, Expression key)
        : ExpressionVisitor
    {
        private bool _failed;

        public Expression? Bind(Expression body)
        {
            var result = Visit(body);
            return _failed ? null : result;
        }

        protected override Expression VisitMember(MemberExpression node)
        {
            if (node.Expression == source)
            {
                if (node.Member.Name == nameof(IGrouping<,>.Key))
                {
                    return key;
                }

                _failed = true;
                return node;
            }

            var instance = Visit(node.Expression);
            return instance is NewExpression { Members: { } members } @new && members.IndexOf(node.Member) is var index and not -1
                ? @new.Arguments[index]
                : node.Update(instance);
        }

        protected override Expression VisitMethodCall(MethodCallExpression node)
        {
            // The grouping can only stand in where its elements are wanted, since its key is of a different type.
            var parameters = node.Method.GetParameters();
            var arguments = new Expression[node.Arguments.Count];
            for (var i = 0; i < arguments.Length; i++)
            {
                if (node.Arguments[i] != source)
                {
                    arguments[i] = Visit(node.Arguments[i]);
                }
                else if (parameters[i].ParameterType.IsAssignableFrom(target.Type))
                {
                    arguments[i] = target;
                }
                else
                {
                    _failed = true;
                }
            }

            return _failed ? node : node.Update(Visit(node.Object), arguments);
        }

        protected override Expression VisitParameter(ParameterExpression node)
        {
            _failed |= node == source;
            return node;
        }
    }

    private sealed class GroupingReferenceFindingExpressionVisitor(ParameterExpression grouping) : ExpressionVisitor
    {
        private int _depth;
        private bool _found;

        public static bool IsReferencedInNestedLambda(LambdaExpression lambda)
        {
            var visitor = new GroupingReferenceFindingExpressionVisitor(lambda.Parameters[0]);
            visitor.Visit(lambda.Body);
            return visitor._found;
        }

        protected override Expression VisitLambda<T>(Expression<T> node)
        {
            _depth++;
            Visit(node.Body);
            _depth--;
            return node;
        }

        protected override Expression VisitParameter(ParameterExpression node)
        {
            _found |= _depth > 0 && node == grouping;
            return node;
        }
    }

    private sealed class ParameterNormalizingExpressionVisitor : ExpressionVisitor
    {
        private readonly Dictionary<ParameterExpression, ParameterExpression> _parameters = [];

        protected override Expression VisitLambda<T>(Expression<T> node)
        {
            foreach (var parameter in node.Parameters)
            {
                _parameters[parameter] = Expression.Parameter(parameter.Type, "p" + _parameters.Count);
            }

            return Expression.Lambda<T>(Visit(node.Body), node.Parameters.Select(p => _parameters[p]));
        }

        protected override Expression VisitParameter(ParameterExpression node)
            => _parameters.GetValueOrDefault(node, node);
    }

    private Expression VisitMethodCallCore(MethodCallExpression methodCallExpression)
    {
        var method = methodCallExpression.Method;

        if (SupportsGroupingSets
            && method.IsGenericMethod
            && (method.GetGenericMethodDefinition() == QueryableMethods.Concat
                || method.GetGenericMethodDefinition() == QueryableMethods.Union)
            && TryTranslateGroupingSets(methodCallExpression) is { } groupingSets)
        {
            return groupingSets;
        }

        if (method.DeclaringType == typeof(RelationalQueryableMethodTranslatingExpressionVisitor)
            && method.IsGenericMethod
            && method.GetGenericMethodDefinition() == _fakeDefaultIfEmptyMethodInfo.Value
            && Visit(methodCallExpression.Arguments[0]) is ShapedQueryExpression source)
        {
            ((SelectExpression)source.QueryExpression).MakeProjectionNullable(
                _sqlExpressionFactory, source.ShaperExpression.Type.IsNullableType());
            return source.UpdateShaperExpression(MarkShaperNullable(source.ShaperExpression));
        }

        var translated = base.VisitMethodCall(methodCallExpression);

        // For Contains over a collection parameter, if the provider hasn't implemented TranslateCollection (e.g. OPENJSON on SQL
        // Server), we need to fall back to the previous IN translation.
        if (translated == QueryCompilationContext.NotTranslatedExpression
            && method.IsGenericMethod
            && method.GetGenericMethodDefinition() == QueryableMethods.Contains
            && methodCallExpression.Arguments[0] is ParameterQueryRootExpression parameterSource
            && TranslateExpression(methodCallExpression.Arguments[1]) is { } item
            && _sqlTranslator.Visit(parameterSource.QueryParameterExpression) is SqlParameterExpression sqlParameterExpression
            && (parameterSource.QueryParameterExpression.TranslationMode is ParameterTranslationMode.Constant
                or null))
        {
            var inExpression = _sqlExpressionFactory.In(item, sqlParameterExpression);
            var selectExpression = new SelectExpression(inExpression, _sqlAliasManager);
            var shaperExpression = Expression.Convert(
                new ProjectionBindingExpression(selectExpression, new ProjectionMember(), typeof(bool?)), typeof(bool));
            var shapedQueryExpression = new ShapedQueryExpression(selectExpression, shaperExpression)
                .UpdateResultCardinality(ResultCardinality.Single);
            return shapedQueryExpression;
        }

        return translated;
    }

    /// <inheritdoc />
    protected override ShapedQueryExpression? TranslateMemberAccess(Expression source, MemberIdentity member)
    {
        // Attempt to translate access into a primitive or complex collection property (i.e. array column)
        if (_sqlTranslator.TryBindMember(_sqlTranslator.Visit(source), member, out var translatedExpression, out var property))
        {
            switch (property)
            {
                case IProperty { IsPrimitiveCollection: true } scalarProperty
                    when translatedExpression is SqlExpression sqlExpression
                    && TranslatePrimitiveCollection(
                        sqlExpression,
                        scalarProperty,
                        _sqlAliasManager.GenerateTableAlias(GenerateTableAlias(sqlExpression))) is { } primitiveCollectionTranslation:
                {
                    return primitiveCollectionTranslation;
                }

                case IComplexProperty { IsCollection: true, ComplexType: var complexType }:
                    Check.DebugAssert(complexType.IsMappedToJson());

                    if (translatedExpression is not CollectionResultExpression { QueryExpression: JsonQueryExpression jsonQuery })
                    {
                        throw new UnreachableException();
                    }

                    return TransformJsonQueryToTable(jsonQuery);
            }
        }

        return null;

        static string GenerateTableAlias(SqlExpression sqlExpression)
            => sqlExpression switch
            {
                ColumnExpression c => c.Name,
                JsonScalarExpression jsonScalar
                    => jsonScalar.Path.Select(s => s.PropertyName).LastOrDefault()
                    ?? GenerateTableAlias(jsonScalar.Json),
                ScalarSubqueryExpression scalarSubquery => scalarSubquery.Subquery.Projection[0].Alias,

                _ => "collection"
            };
    }

    /// <inheritdoc />
    protected override ShapedQueryExpression? TranslateParameterQueryRoot(ParameterQueryRootExpression parameterQueryRootExpression)
    {
        var queryParameter = parameterQueryRootExpression.QueryParameterExpression;
        var sqlParameterExpression = _sqlTranslator.Visit(queryParameter) as SqlParameterExpression;

        Check.DebugAssert(sqlParameterExpression is not null);

        var tableAlias = _sqlAliasManager.GenerateTableAlias(sqlParameterExpression.Name.TrimStart('_'));

        return (queryParameter.TranslationMode ?? _collectionParameterTranslationMode) switch
        {
            ParameterTranslationMode.Constant or ParameterTranslationMode.MultipleParameters
                => CreateShapedQueryExpressionForValuesExpression(
                    new ValuesExpression(
                        tableAlias,
                        sqlParameterExpression,
                        [ValuesOrderingColumnName, ValuesValueColumnName]),
                    tableAlias,
                    parameterQueryRootExpression.ElementType,
                    sqlParameterExpression.TypeMapping,
                    sqlParameterExpression.IsNullable),

            ParameterTranslationMode.Parameter
                => TranslatePrimitiveCollection(sqlParameterExpression, property: null, tableAlias),

            _ => throw new UnreachableException()
        };
    }

    /// <summary>
    ///     Translates a parameter or column collection of primitive values. Providers can override this to translate e.g. int[] columns or
    ///     parameters to a queryable table (OPENJSON on SQL Server, unnest on PostgreSQL...). The default implementation always returns
    ///     <see langword="null" /> (no translation).
    /// </summary>
    /// <remarks>
    ///     Inline collections aren't passed to this method; see <see cref="TranslateInlineQueryRoot" /> for the translation of inline
    ///     collections.
    /// </remarks>
    /// <param name="sqlExpression">The expression to try to translate as a primitive collection expression.</param>
    /// <param name="property">
    ///     If the primitive collection is a property, contains the <see cref="IProperty" /> for that property. Otherwise, the collection
    ///     represents a parameter, and this contains <see langword="null" />.
    /// </param>
    /// <param name="tableAlias">
    ///     Provides an alias to be used for the table returned from translation, which will represent the collection.
    /// </param>
    /// <returns>A <see cref="ShapedQueryExpression" /> if the translation was successful, otherwise <see langword="null" />.</returns>
    protected virtual ShapedQueryExpression? TranslatePrimitiveCollection(
        SqlExpression sqlExpression,
        IProperty? property,
        string tableAlias)
        => null;

    /// <summary>
    ///     Invoked when LINQ operators are composed over a collection within a JSON document.
    ///     Transforms the provided <see cref="JsonQueryExpression" /> - representing access to the collection - into a provider-specific
    ///     means to expand the JSON array into a relational table/rowset (e.g. SQL Server OPENJSON).
    /// </summary>
    /// <param name="jsonQueryExpression">The <see cref="JsonQueryExpression" /> referencing the JSON array.</param>
    /// <returns>A <see cref="ShapedQueryExpression" /> if the translation was successful, otherwise <see langword="null" />.</returns>
    protected virtual ShapedQueryExpression? TransformJsonQueryToTable(JsonQueryExpression jsonQueryExpression)
    {
        AddTranslationErrorDetails(RelationalStrings.JsonQueryLinqOperatorsNotSupported);
        return null;
    }

    /// <summary>
    ///     Translates an inline collection into a queryable SQL VALUES expression.
    /// </summary>
    /// <param name="inlineQueryRootExpression">The inline collection to be translated.</param>
    /// <returns>A queryable SQL VALUES expression.</returns>
    protected override ShapedQueryExpression? TranslateInlineQueryRoot(InlineQueryRootExpression inlineQueryRootExpression)
    {
        var elementType = inlineQueryRootExpression.ElementType;

        var encounteredNull = false;
        var intTypeMapping = _typeMappingSource.FindMapping(typeof(int), RelationalDependencies.Model);
        RelationalTypeMapping? inferredTypeMaping = null;
        var sqlExpressions = new SqlExpression[inlineQueryRootExpression.Values.Count];

        // Do a first pass, translating the elements and inferring type mappings/nullability.
        for (var i = 0; i < inlineQueryRootExpression.Values.Count; i++)
        {
            // Note that we specifically don't apply the default type mapping to the translation, to allow it to get inferred later based
            // on usage.
            if (TranslateExpression(inlineQueryRootExpression.Values[i], applyDefaultTypeMapping: false)
                is not { } translatedValue)
            {
                return null;
            }

            // Infer the type mapping from the different inline elements, applying the type mapping of a column to constants/parameters, and
            // also to the projection of the VALUES expression as a whole.
            // TODO: This currently picks up the first type mapping; we can do better once we have a type compatibility chart (#15586)
            // TODO: See similarity with SqlExpressionFactory.ApplyTypeMappingOnIn()
            inferredTypeMaping ??= translatedValue.TypeMapping;

            // TODO: Poor man's null semantics: in SqlNullabilityProcessor we don't fully handle the nullability of SelectExpression
            // projections. Whether the SelectExpression's projection is nullable or not is determined here in translation, but at this
            // point we don't know how to properly calculate nullability (and can't look at parameters).
            // So for now, we assume the projected column is nullable if we see anything but non-null constants and non-nullable columns.
            encounteredNull |=
                translatedValue is not SqlConstantExpression { Value: not null } and not ColumnExpression { IsNullable: false };

            sqlExpressions[i] = translatedValue;
        }

        // Second pass: create the VALUES expression's row value expressions.
        var rowExpressions = new RowValueExpression[sqlExpressions.Length];
        for (var i = 0; i < sqlExpressions.Length; i++)
        {
            var sqlExpression = sqlExpressions[i];
            rowExpressions[i] =
                new RowValueExpression(
                [
                    // Since VALUES may not guarantee row ordering, we add an _ord value by which we'll order.
                    _sqlExpressionFactory.Constant(i, intTypeMapping),
                    // If no type mapping was inferred (i.e. no column in the inline collection), it's left null, to allow it to get
                    // inferred later based on usage. Note that for the element in the VALUES expression, we'll also apply an explicit
                    // CONVERT to make sure the database gets the right type (see
                    // RelationalTypeMappingPostprocessor.ApplyTypeMappingsOnValuesExpression)
                    sqlExpression.TypeMapping is null && inferredTypeMaping is not null
                        ? _sqlExpressionFactory.ApplyTypeMapping(sqlExpression, inferredTypeMaping)
                        : sqlExpression
                ]);
        }

        var alias = _sqlAliasManager.GenerateTableAlias("values");
        var valuesExpression = new ValuesExpression(alias, rowExpressions, [ValuesOrderingColumnName, ValuesValueColumnName]);

        return CreateShapedQueryExpressionForValuesExpression(
            valuesExpression,
            alias,
            elementType,
            inferredTypeMaping,
            encounteredNull);
    }

    /// <inheritdoc />
    protected override QueryableMethodTranslatingExpressionVisitor CreateSubqueryVisitor()
        => new RelationalQueryableMethodTranslatingExpressionVisitor(this);

    /// <inheritdoc />
    protected override ShapedQueryExpression CreateShapedQueryExpression(IEntityType entityType)
        => CreateShapedQueryExpression(entityType, CreateSelect(entityType));

    private static ShapedQueryExpression CreateShapedQueryExpression(IEntityType entityType, SelectExpression selectExpression)
        => new(
            selectExpression,
            new RelationalStructuralTypeShaperExpression(
                entityType,
                new ProjectionBindingExpression(
                    selectExpression,
                    new ProjectionMember(),
                    typeof(ValueBuffer)),
                false));

    /// <inheritdoc />
    protected override ShapedQueryExpression? TranslateAll(ShapedQueryExpression source, LambdaExpression predicate)
    {
        var translation = TranslateLambdaExpression(source, predicate);
        if (translation == null)
        {
            return null;
        }

        var subquery = (SelectExpression)source.QueryExpression;

        // Negate the predicate, unless it's already negated, in which case remove that.
        subquery.ApplyPredicate(
            translation is SqlUnaryExpression { OperatorType: ExpressionType.Not, Operand: var nestedOperand }
                ? nestedOperand
                : _sqlExpressionFactory.Not(translation));

        subquery.ReplaceProjection([]);
        subquery.ApplyProjection();
        if (subquery.Limit == null
            && subquery.Offset == null)
        {
            subquery.ClearOrdering();
        }

        subquery.IsDistinct = false;

        translation = _sqlExpressionFactory.Not(_sqlExpressionFactory.Exists(subquery));
        subquery = new SelectExpression(translation, _sqlAliasManager);

        return source.Update(
            subquery,
            Expression.Convert(new ProjectionBindingExpression(subquery, new ProjectionMember(), typeof(bool?)), typeof(bool)));
    }

    /// <inheritdoc />
    protected override ShapedQueryExpression? TranslateAny(ShapedQueryExpression source, LambdaExpression? predicate)
    {
        if (predicate != null)
        {
            var translatedSource = TranslateWhere(source, predicate);
            if (translatedSource == null)
            {
                return null;
            }

            source = translatedSource;
        }

        var subquery = (SelectExpression)source.QueryExpression;
        subquery.ReplaceProjection([]);
        subquery.ApplyProjection();
        if (subquery.Limit == null
            && subquery.Offset == null)
        {
            subquery.ClearOrdering();
        }

        subquery.IsDistinct = false;

        var translation = _sqlExpressionFactory.Exists(subquery);
        var selectExpression = new SelectExpression(translation, _sqlAliasManager);

        return source.Update(
            selectExpression,
            Expression.Convert(new ProjectionBindingExpression(selectExpression, new ProjectionMember(), typeof(bool?)), typeof(bool)));
    }

    /// <inheritdoc />
    protected override ShapedQueryExpression? TranslateAverage(
        ShapedQueryExpression source,
        LambdaExpression? selector,
        Type resultType)
        => TranslateAggregateWithSelector(source, selector, QueryableMethods.GetAverageWithoutSelector, resultType);

    /// <inheritdoc />
    protected override ShapedQueryExpression TranslateCast(ShapedQueryExpression source, Type castType)
        => source.ShaperExpression.Type != castType
            ? source.UpdateShaperExpression(Expression.Convert(source.ShaperExpression, castType))
            : source;

    /// <inheritdoc />
    protected override ShapedQueryExpression TranslateConcat(ShapedQueryExpression source1, ShapedQueryExpression source2)
    {
        source1 = TranslateSetOperationOperand(source1);
        source2 = TranslateSetOperationOperand(source2);

        ((SelectExpression)source1.QueryExpression).ApplyUnion((SelectExpression)source2.QueryExpression, distinct: false);

        return source1.UpdateShaperExpression(
            MatchShaperNullabilityForSetOperation(source1.ShaperExpression, source2.ShaperExpression, makeNullable: true));
    }

    /// <inheritdoc />
    protected override ShapedQueryExpression? TranslateContains(ShapedQueryExpression source, Expression item)
    {
        // Note that we don't apply the default type mapping to the item in order to allow it to be inferred from e.g. the subquery
        // projection on the other side.
        if (TranslateExpression(item, applyDefaultTypeMapping: false) is not { } translatedItem
            || !TryGetProjection(source, out var projection))
        {
            // If the item can't be translated, we can't translate to an IN expression.

            // We do attempt one thing: if this is a contains over an entity type which has a single key property (non-composite key),
            // we can project its key property (entity equality/containment) and translate to InExpression over that.
            if (item is StructuralTypeShaperExpression { StructuralType: IEntityType entityType }
                && entityType.FindPrimaryKey()?.Properties is [var singleKeyProperty])
            {
                var keySelectorParam = Expression.Parameter(source.Type);

                return TranslateContains(
                    TranslateSelect(
                        source,
                        Expression.Lambda(keySelectorParam.CreateEFPropertyExpression(singleKeyProperty), keySelectorParam)),
                    item.CreateEFPropertyExpression(singleKeyProperty));
            }

            // Otherwise, attempt to translate as Any since that passes through Where predicate translation. This will e.g. take care of
            // entity, which e.g. does entity equality/containment for entities with composite keys.
            var anyLambdaParameter = Expression.Parameter(item.Type, "p");
            var anyLambda = Expression.Lambda(
                Infrastructure.ExpressionExtensions.CreateEqualsExpression(anyLambdaParameter, item),
                anyLambdaParameter);

            return TranslateAny(source, anyLambda);
        }

        // Pattern-match Contains over ValuesExpression, translating to simplified 'item IN (1, 2, 3)' with constant elements.
        if (TryExtractBareInlineCollectionValues(source, out var values, out var valuesParameter))
        {
            var inExpression = (values, valuesParameter) switch
            {
                (not null, null) => _sqlExpressionFactory.In(translatedItem, values),
                (null, not null) => _sqlExpressionFactory.In(translatedItem, valuesParameter),
                _ => throw new UnreachableException(),
            };
            return source.Update(new SelectExpression(inExpression, _sqlAliasManager), source.ShaperExpression);
        }

        // Translate to IN with a subquery.
        // Note that because of null semantics, this may get transformed to an EXISTS subquery in SqlNullabilityProcessor.
        var subquery = (SelectExpression)source.QueryExpression;
        if (subquery.Limit == null
            && subquery.Offset == null)
        {
            subquery.ClearOrdering();
        }

        subquery.IsDistinct = false;

        subquery.ReplaceProjection([projection]);
        subquery.ApplyProjection();

        var translation = _sqlExpressionFactory.In(translatedItem, subquery);
        subquery = new SelectExpression(translation, _sqlAliasManager);

        return source.Update(
            subquery,
            Expression.Convert(
                new ProjectionBindingExpression(subquery, new ProjectionMember(), typeof(bool?)), typeof(bool)));
    }

    /// <inheritdoc />
    protected override ShapedQueryExpression? TranslateCount(ShapedQueryExpression source, LambdaExpression? predicate)
        => TranslateAggregateWithPredicate(source, predicate, QueryableMethods.CountWithoutPredicate, liftOrderings: false);

    /// <inheritdoc />
    protected override ShapedQueryExpression? TranslateDefaultIfEmpty(ShapedQueryExpression source, Expression? defaultValue)
    {
        if (defaultValue == null)
        {
            ((SelectExpression)source.QueryExpression).ApplyDefaultIfEmpty(
                _sqlExpressionFactory, source.ShaperExpression.Type.IsNullableType());
            return source.UpdateShaperExpression(MarkShaperNullable(source.ShaperExpression));
        }

        return null;
    }

    /// <inheritdoc />
    protected override ShapedQueryExpression TranslateDistinct(ShapedQueryExpression source)
    {
        var selectExpression = (SelectExpression)source.QueryExpression;

        if (selectExpression is { Orderings.Count: > 0, Limit: null, Offset: null }
            && !IsNaturallyOrdered(selectExpression))
        {
            _queryCompilationContext.Logger.DistinctAfterOrderByWithoutRowLimitingOperatorWarning();
        }

        selectExpression.ApplyDistinct();
        return source;
    }

    /// <inheritdoc />
    protected override ShapedQueryExpression? TranslateElementAtOrDefault(
        ShapedQueryExpression source,
        Expression index,
        bool returnDefault)
    {
        var selectExpression = (SelectExpression)source.QueryExpression;
        var translation = TranslateExpression(index);
        if (translation == null)
        {
            return null;
        }

        if (!IsOrdered(selectExpression))
        {
            _queryCompilationContext.Logger.RowLimitingOperationWithoutOrderByWarning();
        }

        selectExpression.ApplyOffset(translation);
        ApplyLimit(selectExpression, TranslateExpression(Expression.Constant(1))!);

        return source;
    }

    /// <inheritdoc />
    protected override ShapedQueryExpression TranslateExcept(ShapedQueryExpression source1, ShapedQueryExpression source2)
    {
        source1 = TranslateSetOperationOperand(source1);
        source2 = TranslateSetOperationOperand(source2);

        ((SelectExpression)source1.QueryExpression).ApplyExcept((SelectExpression)source2.QueryExpression, distinct: true);

        // Since except has result from source1, we don't need to change shaper
        return source1;
    }

    /// <summary>
    ///     Whether the provider supports looking up the winning nullable MinBy or MaxBy key using INTERSECT.
    /// </summary>
    protected virtual bool SupportsExtremalKeyLookup
        => false;

    /// <inheritdoc />
    protected override ShapedQueryExpression? TranslateFirstOrDefault(
        ShapedQueryExpression source,
        LambdaExpression? predicate,
        Type returnType,
        bool returnDefault)
    {
        if (predicate != null)
        {
            var translatedSource = TranslateWhere(source, predicate);
            if (translatedSource == null)
            {
                return null;
            }

            source = translatedSource;
        }

        var selectExpression = (SelectExpression)source.QueryExpression;
        if (selectExpression.Orderings.Count == 0
            && selectExpression.Having == null
            && (selectExpression.Predicate == null
                || (_subquery && IsFilteredOnlyByForeignKeyCorrelation(selectExpression))))
        {
            _queryCompilationContext.Logger.FirstWithoutOrderByAndFilterWarning();
        }

        var one = TranslateExpression(Expression.Constant(1))!;
        if (SupportsExtremalKeyLookup && _isRootOperator && _queryCompilationContext.IsMinMaxBy == true)
        {
            selectExpression.TryApplyExtremalKeyLookup(_sqlExpressionFactory, one);
        }

        ApplyLimit(selectExpression, one);

        return source.ShaperExpression.Type != returnType
            ? source.UpdateShaperExpression(Expression.Convert(source.ShaperExpression, returnType))
            : source;
    }

    /// <inheritdoc />
    protected override ShapedQueryExpression? TranslateGroupBy(
        ShapedQueryExpression source,
        LambdaExpression keySelector,
        LambdaExpression? elementSelector,
        LambdaExpression? resultSelector)
    {
        var selectExpression = (SelectExpression)source.QueryExpression;
        selectExpression.PrepareForAggregate();

        var remappedKeySelector = RemapLambdaBody(source, keySelector);
        var translatedKey = TranslateGroupingKey(remappedKeySelector);
        switch (translatedKey)
        {
            // Special handling for GroupBy over entity type: get the entity projection expression out.
            // For GroupBy over a complex type, we already get the projection expression out.
            case StructuralTypeShaperExpression { StructuralType: IEntityType } shaper:
                if (shaper.ValueBufferExpression is not ProjectionBindingExpression pbe)
                {
                    // ValueBufferExpression can be JsonQuery, ProjectionBindingExpression, EntityProjection
                    // We only allow ProjectionBindingExpression which represents a regular entity
                    return null;
                }

                translatedKey = shaper.Update(((SelectExpression)pbe.QueryExpression).GetProjection(pbe));
                break;

            case null:
                return null;
        }

        if (elementSelector != null)
        {
            source = TranslateSelect(source, elementSelector);
        }

        var groupByShaper = selectExpression.ApplyGrouping(translatedKey, source.ShaperExpression, _sqlExpressionFactory);
        if (resultSelector == null)
        {
            return source.UpdateShaperExpression(groupByShaper);
        }

        var original1 = resultSelector.Parameters[0];
        var original2 = resultSelector.Parameters[1];

        var newResultSelectorBody = new ReplacingExpressionVisitor(
                [original1, original2],
                [groupByShaper.KeySelector, groupByShaper])
            .Visit(resultSelector.Body);

        newResultSelectorBody = ExpandSharedTypeEntities(selectExpression, newResultSelectorBody);

        if (TryTranslateGroupingElementProjection(source, groupByShaper, newResultSelectorBody) is { } liftedGroupBy)
        {
            return liftedGroupBy;
        }

        if (TryTranslateGroupingElementRead(source, groupByShaper, newResultSelectorBody) is { } elementRead)
        {
            return elementRead;
        }

        return source.UpdateShaperExpression(
            _projectionBindingExpressionVisitor.Translate(selectExpression, newResultSelectorBody));
    }

    /// <summary>
    ///     Attempts to translate a projection over a grouping which doesn't aggregate the grouping, but only enumerates its elements
    ///     (e.g. <c>GroupBy(e => e.Key).Select(g => g.Select(e => e.Id).ToList())</c>).
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Such a projection needs no GROUP BY on the server: the same rows the grouping was computed from are the rows being
    ///         projected. Translating it as a correlated collection over the grouping would instead group on the server and then join the
    ///         source back to itself to get the elements back, reading everything twice (see issue #35991).
    ///     </para>
    ///     <para>
    ///         So instead the element projection is pushed into the grouping's element selector - where it composes over the very same
    ///         rows - and the rest of the projection is recorded as a selector applied on the client to each grouping, once it has been
    ///         materialized. This leaves the shaper a <see cref="RelationalGroupByShaperExpression" />, which makes
    ///         <see
    ///             cref="SelectExpression.ApplyProjection(Expression, ResultCardinality, QuerySplittingBehavior)" />
    ///         stream the source rows in key order rather than aggregate them.
    ///     </para>
    /// </remarks>
    private ShapedQueryExpression? TryTranslateGroupingElementProjection(
        ShapedQueryExpression source,
        RelationalGroupByShaperExpression groupByShaper,
        Expression projection)
    {
        if (groupByShaper.ResultSelector != null)
        {
            // Already projected out of the grouping once; the shaper is a client-side projection which can't be composed over.
            return null;
        }

        if (_subquery || !_isRootOperator)
        {
            // Anything composing over the projection - another operator, or an outer query - would compose over the rows rather than
            // over the groupings, since the GROUP BY is what's being traded away here. So only the query's last operator is lifted.
            return null;
        }

        var selectExpression = (SelectExpression)source.QueryExpression;
        if (selectExpression.Limit != null
            || selectExpression.Offset != null
            || selectExpression.IsDistinct
            || selectExpression.Having != null
            || selectExpression.Orderings.Any(o => !selectExpression.GroupBy.Contains(o.Expression)))
        {
            // Operators between the GroupBy and the projection have already left state on the SelectExpression which counts groups
            // rather than rows: a limit, an offset, a HAVING, an ordering over an aggregate. Dropping the GROUP BY out from under any
            // of those would silently reinterpret them as being about the source rows.
            return null;
        }

#pragma warning disable EF9001 // Window function support is experimental
        var analyzer = new GroupingElementProjectionAnalyzer(groupByShaper, _queryCompilationContext.UseWindowFunctionAggregates);
#pragma warning restore EF9001
        if (!analyzer.Analyze(projection))
        {
            return null;
        }

        var elementType = analyzer.ElementSelector?.ReturnType ?? groupByShaper.ElementSelector.Type;

        // Aggregates projected alongside the elements become window functions over the very same rows: the GROUP BY is dropped just as
        // it is for an elements-only projection, and each aggregate is projected as OVER (PARTITION BY <grouping key>), which repeats
        // it on every row of the partition. The element therefore becomes a tuple of the element proper and those window values, and
        // the client selector reads each value back off the first element of the materialized grouping.
#pragma warning disable EF9001 // Window function support is experimental
        var windowFunctions = Array.Empty<WindowFunctionExpression>();
        if (analyzer.Aggregates.Count > 0)
        {
            if (analyzer.Aggregates.Count > MaxWindowFunctionAggregates)
            {
                return null;
            }

            var partitions = selectExpression.GroupBy.ToArray();
            windowFunctions = new WindowFunctionExpression[analyzer.Aggregates.Count];
            for (var i = 0; i < windowFunctions.Length; i++)
            {
                // SQL applies OVER to the aggregate itself, so only an aggregate which translates to a bare function call can carry a
                // window. An aggregate whose translation wraps the function - Sum and Average over a float become a CAST around it -
                // keeps the regular GROUP BY translation, as does one the provider can't evaluate over a window. The window is
                // evaluated over this query's own rows, so the aggregate is translated in its scope (#27130).
                if (_sqlTranslator.Translate(analyzer.Aggregates[i], selectExpression) is not SqlFunctionExpression aggregate
                    || !CanTranslateAggregateAsWindowFunction(aggregate))
                {
                    return null;
                }

                windowFunctions[i] = new WindowFunctionExpression(aggregate, partitions, orderings: null, typeMapping: null);
            }

            elementType = MakeWindowFunctionElementType(elementType, windowFunctions);
        }
#pragma warning restore EF9001

        // Build the client-side selector before anything gets composed into the SelectExpression: composing mutates it, and there's no
        // way back to the correlated subquery translation afterwards.
        var groupingParameter = Expression.Parameter(
            typeof(IGrouping<,>).MakeGenericType(groupByShaper.KeySelector.Type, elementType), "g");

        var resultSelector = Expression.Lambda(analyzer.Rewrite(projection, groupingParameter), groupingParameter);

        Expression elementShaper;
        if (windowFunctions.Length > 0)
        {
            var elementBody = analyzer.ElementSelector is { } windowElementSelector
                ? RemapLambdaBody(source.UpdateShaperExpression(groupByShaper.ElementSelector), windowElementSelector)
                : groupByShaper.ElementSelector;

            var typeArguments = elementType.GetGenericArguments();
            var arguments = new Expression[typeArguments.Length];
            arguments[0] = elementBody;
            for (var i = 0; i < windowFunctions.Length; i++)
            {
                // The window values are carried in their nullable form: a projection is read back as nullable whatever the aggregate's
                // own type says, and converting a null one to a non-nullable field would throw while materializing.
                arguments[i + 1] = windowFunctions[i].Type == typeArguments[i + 1]
                    ? windowFunctions[i]
                    : Expression.Convert(windowFunctions[i], typeArguments[i + 1]);
            }

            elementShaper = _projectionBindingExpressionVisitor.Translate(
                selectExpression, Expression.New(elementType.GetConstructor(typeArguments)!, arguments));
        }
        else
        {
            elementShaper = analyzer.ElementSelector is { } elementSelector
                ? TranslateSelect(source.UpdateShaperExpression(groupByShaper.ElementSelector), elementSelector).ShaperExpression
                : groupByShaper.ElementSelector;
        }

        // With the GROUP BY gone, the groupings are assembled on the client from rows ordered by the grouping key, starting a new one
        // whenever the key changes. Comparing the key on the client would use CLR equality, which can disagree with the database's: under
        // a case-insensitive collation "Sales" and "sales" are one group to the database, but two to the client. So the database numbers
        // the groups itself, ranking the rows by the very terms it groups them by. The rank orders the rows as the query will - the
        // existing orderings (over grouping terms only, per the check above), then the remaining terms as ApplyProjection appends them -
        // so the database can rank the rows it is already sorting, rather than sorting them a second time.
        var rankOrderings = selectExpression.Orderings.ToList();
        foreach (var groupingTerm in selectExpression.GroupBy)
        {
            if (!rankOrderings.Any(o => o.Expression.Equals(groupingTerm)))
            {
                rankOrderings.Add(new OrderingExpression(groupingTerm, ascending: true));
            }
        }

        selectExpression.ApplyGroupIdentifier(
            new DenseRankExpression(rankOrderings, _typeMappingSource.FindMapping(typeof(long))));

        return source.UpdateShaperExpression(
            new RelationalGroupByShaperExpression(
                groupByShaper.KeySelector, elementShaper, groupByShaper.GroupingEnumerable, resultSelector)
            {
                OwningSelectExpression = groupByShaper.OwningSelectExpression
            });
    }

    /// <summary>
    ///     Translates a projection that reads one element of each group, optionally with the key, e.g.
    ///     <c>GroupBy(e => e.Key).Select(g => g.OrderBy(e => e.Date).First())</c> or <c>MaxBy</c>.
    /// </summary>
    /// <remarks>
    ///     The usual translation groups, then joins each group back on its key to its rows numbered by ROW_NUMBER(); that join drops
    ///     the group with a null key. Every group has a first row, so filtering the numbered source rows gives the same groups
    ///     without the GROUP BY or the join (see issues #36380 and #29240).
    /// </remarks>
    private ShapedQueryExpression? TryTranslateGroupingElementRead(
        ShapedQueryExpression source,
        RelationalGroupByShaperExpression groupByShaper,
        Expression projection)
    {
        if (groupByShaper.ResultSelector != null || _subquery)
        {
            return null;
        }

        var selectExpression = (SelectExpression)source.QueryExpression;
        if (selectExpression.GroupBy.Count == 0
            || selectExpression.Limit != null
            || selectExpression.Offset != null
            || selectExpression.IsDistinct
            || selectExpression.Having != null
            || selectExpression.HasClientProjections
            || !IsOrderedByGroupingTerms(selectExpression))
        {
            // These apply to groups, not rows, so they can't be kept once the GROUP BY is dropped.
            return null;
        }

        var analyzer = new GroupingElementReadAnalyzer(groupByShaper);
        if (!analyzer.Analyze(projection)
            || (analyzer.ContainsIncludes && !_isRootOperator))
        {
            // Included navigations bind to client projections, which later operators such as DefaultIfEmpty can't compose over.
            return null;
        }

        // Translate the orderings before changing the SelectExpression, which can't be undone. Owned types in their own table aren't
        // joined in.
        var orderings = new List<OrderingExpression>();
        foreach (var (orderingKeySelector, ascending) in analyzer.Orderings)
        {
            var translation = _sqlTranslator.Translate(
                ExpandSharedTypeEntities(
                    selectExpression,
                    ReplacingExpressionVisitor.Replace(
                        orderingKeySelector.Parameters[0], groupByShaper.ElementSelector, orderingKeySelector.Body),
                    allowOwnerJoin: false),
                selectExpression);
            if (translation == null)
            {
                return null;
            }

#pragma warning disable EF9001 // Window function support is experimental
            translation = TranslateOrderingKey(translation);
#pragma warning restore EF9001
            if (!orderings.Any(o => o.Expression.Equals(translation)))
            {
                orderings.Add(new OrderingExpression(translation, ascending != analyzer.IsLast));
            }
        }

        if ((analyzer.IsLast && orderings.Count == 0)
            || OuterReferenceFindingExpressionVisitor.ContainsOuterReference(selectExpression, orderings))
        {
            // The usual translation handles Last without OrderBy (it throws) and sources correlated to an outer query, such as the
            // collection selector of a correlated SelectMany.
            return null;
        }

        var elementReadPlaceholder = Expression.Parameter(analyzer.ElementRead!.Type, "element");
        var remappedProjection = selectExpression.ApplyFirstRowPerGroup(
            ReplacingExpressionVisitor.Replace(analyzer.ElementRead, elementReadPlaceholder, projection),
            orderings,
            _sqlExpressionFactory);

        var element = analyzer.ElementSelector is { } elementSelector
            ? RemapLambdaBody(source.UpdateShaperExpression(groupByShaper.ElementSelector), elementSelector)
            : groupByShaper.ElementSelector;
        if (element.Type != elementReadPlaceholder.Type)
        {
            element = Expression.Convert(element, elementReadPlaceholder.Type);
        }

        return source.UpdateShaperExpression(
            _projectionBindingExpressionVisitor.Translate(
                selectExpression, ReplacingExpressionVisitor.Replace(elementReadPlaceholder, element, remappedProjection)));
    }

    /// <summary>
    ///     Translates a <c>SelectMany</c> which flattens a grouping's elements back out, e.g. <c>GroupBy(e => e.Key).SelectMany(g => g)</c>
    ///     or, for the top rows of each group, <c>GroupBy(e => e.Key).SelectMany(g => g.OrderBy(e => e.Date).Take(5))</c>.
    /// </summary>
    /// <remarks>
    ///     The elements of all groups are the source rows, so the query needs no GROUP BY. A <c>Skip</c> or a <c>Take</c> applies to each
    ///     group, so it filters the rows numbered by ROW_NUMBER() within their group (see issue #28002). Since the result is rows rather
    ///     than groups, whatever composes over it needs no special care, unlike the translations which leave a grouping behind.
    /// </remarks>
    private ShapedQueryExpression? TranslateSelectManyOverGrouping(
        ShapedQueryExpression source,
        RelationalGroupByShaperExpression groupByShaper,
        LambdaExpression collectionSelector)
    {
        if (groupByShaper.ResultSelector != null || _subquery)
        {
            return null;
        }

        var selectExpression = (SelectExpression)source.QueryExpression;
        if (selectExpression.GroupBy.Count == 0
            || selectExpression.Limit != null
            || selectExpression.Offset != null
            || selectExpression.IsDistinct
            || selectExpression.Having != null
            || selectExpression.HasClientProjections
            || !IsOrderedByGroupingTerms(selectExpression))
        {
            // These apply to groups, not rows, so they can't be kept once the GROUP BY is dropped.
            return null;
        }

        var analyzer = new GroupingElementsAnalyzer(groupByShaper);
        if (!analyzer.Analyze(RemapLambdaBody(source, collectionSelector)))
        {
            return null;
        }

        SqlExpression? skip = null;
        SqlExpression? take = null;
        if (analyzer.Skip is { } skipExpression
            && (skip = TranslateRowLimit(skipExpression)) == null)
        {
            return null;
        }

        if (analyzer.Take is { } takeExpression
            && (take = TranslateRowLimit(takeExpression)) == null)
        {
            return null;
        }

        var rowPredicate = CreateRowsPerGroupPredicate(skip, take, analyzer.SkipAfterTake);

        // With a limit, the orderings decide which rows of each group are kept. Without one, the order of the rows within each group is
        // only observable when the groups are ordered too, in which case it orders the rows of each group after the grouping terms;
        // otherwise, as for a SelectMany over any other subquery, it's dropped.
        var orderings = new List<OrderingExpression>();
        if (rowPredicate != null || selectExpression.Orderings.Count > 0)
        {
            foreach (var (orderingKeySelector, ascending) in analyzer.Orderings)
            {
                var translation = _sqlTranslator.Translate(
                    ExpandSharedTypeEntities(
                        selectExpression,
                        ReplacingExpressionVisitor.Replace(
                            orderingKeySelector.Parameters[0], groupByShaper.ElementSelector, orderingKeySelector.Body),
                        allowOwnerJoin: false));
                if (translation == null)
                {
                    return null;
                }

#pragma warning disable EF9001 // Window function support is experimental
                translation = TranslateOrderingKey(translation);
#pragma warning restore EF9001
                if (!orderings.Any(o => o.Expression.Equals(translation)))
                {
                    orderings.Add(new OrderingExpression(translation, ascending));
                }
            }

            if (rowPredicate != null && orderings.Count == 0)
            {
                _queryCompilationContext.Logger.RowLimitingOperationWithoutOrderByWarning();
            }
        }

        var remappedElementSelectorBody = analyzer.ElementSelector?.Body;
#pragma warning disable EF9001 // Window function support is experimental
        if (!selectExpression.TryApplyRowsPerGroup(
                ref remappedElementSelectorBody, orderings, rowPredicate, CanTranslateAggregateAsWindowFunction, _sqlExpressionFactory,
                _typeMappingSource))
#pragma warning restore EF9001
        {
            return null;
        }

        // The grouping is gone by now, so owned navigations in the element selector are expanded as in any other Select, joins included.
        var shaper = analyzer.ElementSelector is { } elementSelector
            ? _projectionBindingExpressionVisitor.Translate(
                selectExpression,
                ExpandSharedTypeEntities(
                    selectExpression,
                    ReplacingExpressionVisitor.Replace(
                        elementSelector.Parameters[0], groupByShaper.ElementSelector, remappedElementSelectorBody!)))
            : groupByShaper.ElementSelector;

        return source.UpdateShaperExpression(shaper);
    }

    // Whether the groups are ordered only by their grouping terms, each as given or as the provider orders by it, e.g. collated as
    // EF_DECIMAL for a decimal on SQLite. The provider is only asked about a term the ordering contains, since it can reject a term
    // the groups aren't ordered by, as SQLite does a DateTimeOffset.
    private bool IsOrderedByGroupingTerms(SelectExpression selectExpression)
        => selectExpression.Orderings.All(
            o => selectExpression.GroupBy.Any(
                t => t.Equals(o.Expression)
#pragma warning disable EF9001 // Window function support is experimental
                    || (SqlTermFinder.Contains(o.Expression, t) && TranslateOrderingKey(t).Equals(o.Expression))));
#pragma warning restore EF9001

    private sealed class SqlTermFinder(SqlExpression term) : ExpressionVisitor
    {
        private bool _found;

        public static bool Contains(Expression expression, SqlExpression term)
        {
            var finder = new SqlTermFinder(term);
            finder.Visit(expression);
            return finder._found;
        }

        [return: NotNullIfNotNull(nameof(node))]
        public override Expression? Visit(Expression? node)
        {
            if (_found || node is null)
            {
                return node;
            }

            if (node.Equals(term))
            {
                _found = true;
                return node;
            }

            return base.Visit(node);
        }
    }

    // The count of a Skip or a Take over a grouping is the same for every group, so it can't depend on the group, e.g. g.Take(g.Count()).
    private SqlExpression? TranslateRowLimit(Expression expression)
        => TranslateExpression(expression) is { } translation and (SqlConstantExpression or SqlParameterExpression)
            ? translation
            : null;

    // Builds the filter on a row's ROW_NUMBER() within its group which applies a Skip and/or a Take to each group, or returns null when
    // every row is kept. Skip(2).Take(5) keeps rows 3 to 7 of each group, Take(5).Skip(2) rows 3 to 5.
    private Func<SqlExpression, SqlExpression>? CreateRowsPerGroupPredicate(
        SqlExpression? skip,
        SqlExpression? take,
        bool skipAfterTake)
    {
        // As in LINQ, a negative Skip skips nothing.
        if (skip is SqlConstantExpression { Value: int skipValue and <= 0 })
        {
            skip = null;
        }

        if (skip is null)
        {
            return take is null ? null : row => _sqlExpressionFactory.LessThanOrEqual(row, take);
        }

        if (take is null || skipAfterTake)
        {
            return take is null
                ? row => _sqlExpressionFactory.GreaterThan(row, skip)
                : row => _sqlExpressionFactory.AndAlso(
                    _sqlExpressionFactory.GreaterThan(row, skip),
                    _sqlExpressionFactory.LessThanOrEqual(row, take));
        }

        if (skip is SqlConstantExpression { Value: int constantSkip })
        {
            // Adding the counts gives the last row kept, unless that overflows, e.g. Skip(1).Take(int.MaxValue).
            if (take is SqlConstantExpression { Value: int constantTake }
                && (long)constantSkip + constantTake is var end and <= int.MaxValue)
            {
                return row => _sqlExpressionFactory.AndAlso(
                    _sqlExpressionFactory.GreaterThan(row, skip),
                    _sqlExpressionFactory.LessThanOrEqual(row, _sqlExpressionFactory.Constant((int)end, take.TypeMapping)));
            }

            // Subtract from the row number rather than adding the counts, which could overflow: ROW_NUMBER() is a bigint, so a group can
            // have rows numbered beyond int.MaxValue.
            return row => _sqlExpressionFactory.AndAlso(
                _sqlExpressionFactory.GreaterThan(row, skip),
                _sqlExpressionFactory.LessThanOrEqual(_sqlExpressionFactory.Subtract(row, skip), take));
        }

        // A parameter's value isn't known, so the row number is compared to the Take on its own as well, which ends the rows at the
        // Take for a negative Skip and changes nothing otherwise.
        return row => _sqlExpressionFactory.AndAlso(
            _sqlExpressionFactory.GreaterThan(row, skip),
            _sqlExpressionFactory.OrElse(
                _sqlExpressionFactory.LessThanOrEqual(_sqlExpressionFactory.Subtract(row, skip), take),
                _sqlExpressionFactory.LessThanOrEqual(row, take)));
    }

    /// <summary>
    ///     Checks whether the given aggregate function can be evaluated over a window, i.e. whether the database accepts an <c>OVER</c>
    ///     clause applied to it.
    /// </summary>
    /// <remarks>
    ///     Providers override this to reject aggregates which they translate to functions of their own, e.g. user-defined aggregates
    ///     which the database doesn't allow as window functions.
    /// </remarks>
    /// <param name="function">The translated aggregate function.</param>
    /// <returns><see langword="true" /> if the aggregate can be translated as a window function.</returns>
    [Experimental(EFDiagnostics.ExperimentalApi)]
    protected virtual bool CanTranslateAggregateAsWindowFunction(SqlFunctionExpression function)
        => true;

    /// <summary>
    ///     Translates the key of an ordering which isn't translated through <see cref="TranslateOrderBy" /> or
    ///     <see cref="TranslateThenBy" />, such as the ordering of each group's rows in the <c>OVER</c> clause of a <c>ROW_NUMBER()</c>.
    /// </summary>
    /// <remarks>
    ///     Providers whose <see cref="TranslateOrderBy" /> changes the key, e.g. by applying a collation, override this to change it in the
    ///     same way.
    /// </remarks>
    /// <param name="translation">The translated key.</param>
    /// <returns>The expression to order by.</returns>
    [Experimental(EFDiagnostics.ExperimentalApi)]
    protected virtual SqlExpression TranslateOrderingKey(SqlExpression translation)
        => translation;

    /// <summary>
    ///     Builds the type of a grouping element which carries window function values alongside the element itself.
    /// </summary>
#pragma warning disable EF9001 // Window function support is experimental
    private static Type MakeWindowFunctionElementType(Type elementType, IReadOnlyList<WindowFunctionExpression> windowFunctions)
    {
        var typeArguments = new Type[windowFunctions.Count + 1];
        typeArguments[0] = elementType;
        for (var i = 0; i < windowFunctions.Count; i++)
        {
            typeArguments[i + 1] = windowFunctions[i].Type.MakeNullable();
        }

        return ValueTupleTypes[windowFunctions.Count - 1].MakeGenericType(typeArguments);
    }
#pragma warning restore EF9001

    private Expression? TranslateGroupingKey(Expression expression)
    {
        switch (expression)
        {
            case NewExpression newExpression:
                if (newExpression.Arguments.Count == 0)
                {
                    return newExpression;
                }

                var newArguments = new Expression[newExpression.Arguments.Count];
                for (var i = 0; i < newArguments.Length; i++)
                {
                    var key = TranslateGroupingKey(newExpression.Arguments[i]);
                    if (key == null)
                    {
                        return null;
                    }

                    newArguments[i] = key;
                }

                return newExpression.Update(newArguments);

            case MemberInitExpression memberInitExpression:
                var updatedNewExpression = (NewExpression?)TranslateGroupingKey(memberInitExpression.NewExpression);
                if (updatedNewExpression == null)
                {
                    return null;
                }

                var newBindings = new MemberAssignment[memberInitExpression.Bindings.Count];
                for (var i = 0; i < newBindings.Length; i++)
                {
                    var memberAssignment = (MemberAssignment)memberInitExpression.Bindings[i];
                    var visitedExpression = TranslateGroupingKey(memberAssignment.Expression);
                    if (visitedExpression == null)
                    {
                        return null;
                    }

                    newBindings[i] = memberAssignment.Update(visitedExpression);
                }

                return memberInitExpression.Update(updatedNewExpression, newBindings);

            default:
                var translation = TranslateProjection(expression);
                if (translation == null)
                {
                    return null;
                }

                return translation.Type == expression.Type
                    ? translation
                    : Expression.Convert(translation, expression.Type);
        }
    }

    /// <inheritdoc />
    protected override ShapedQueryExpression? TranslateGroupJoin(
        ShapedQueryExpression outer,
        ShapedQueryExpression inner,
        LambdaExpression outerKeySelector,
        LambdaExpression innerKeySelector,
        LambdaExpression resultSelector)
        => null;

    /// <inheritdoc />
    protected override ShapedQueryExpression TranslateIntersect(ShapedQueryExpression source1, ShapedQueryExpression source2)
    {
        source1 = TranslateSetOperationOperand(source1);
        source2 = TranslateSetOperationOperand(source2);

        ((SelectExpression)source1.QueryExpression).ApplyIntersect((SelectExpression)source2.QueryExpression, distinct: true);

        // For intersect since result comes from both sides, if one of them is non-nullable then both are non-nullable
        return source1.UpdateShaperExpression(
            MatchShaperNullabilityForSetOperation(source1.ShaperExpression, source2.ShaperExpression, makeNullable: false));
    }

    /// <inheritdoc />
    protected override ShapedQueryExpression? TranslateJoin(
        ShapedQueryExpression outer,
        ShapedQueryExpression inner,
        LambdaExpression outerKeySelector,
        LambdaExpression innerKeySelector,
        LambdaExpression resultSelector)
    {
        var joinPredicate = CreateJoinPredicate(outer, outerKeySelector, inner, innerKeySelector);
        if (joinPredicate != null)
        {
            var isToOneJoin = IsToOneJoin(inner, innerKeySelector);
            var isPrunable = isToOneJoin && IsPrunableInnerJoin();

            var outerSelectExpression = (SelectExpression)outer.QueryExpression;
            var outerShaperExpression = outerSelectExpression.AddInnerJoin(
                inner, joinPredicate, outer.ShaperExpression, isToOneJoin, isPrunable);
            outer = outer.UpdateShaperExpression(outerShaperExpression);

            return TranslateTwoParameterSelector(outer, resultSelector);
        }

        return null;

        // An INNER JOIN is safe to prune when every outer row is guaranteed to have exactly one matching inner row.
        // The caller checks IsToOneJoin (at most one match via PK/AK/unique index); this method checks that at least
        // one matching row exists by looking for a required FK between the outer and inner entity types.
        // However, the FK guarantee only holds when the full inner table is available. If the inner query has been
        // filtered (via predicates, limit, offset, etc.), some rows may be missing and the join may filter the outer
        // side; in that case, the join must not be pruned.
        bool IsPrunableInnerJoin()
        {
            if ((SelectExpression)inner.QueryExpression is
                {
                    Predicate: null,
                    Limit: null,
                    Offset: null,
                    Having: null,
                    IsDistinct: false,
                    GroupBy.Count: 0
                }
                && outer.ShaperExpression is StructuralTypeShaperExpression { StructuralType: IEntityType outerEntityType }
                && inner.ShaperExpression is StructuralTypeShaperExpression { StructuralType: IEntityType innerEntityType })
            {
                var outerKeyProperties = ExtractKeyProperties(outerEntityType, outerKeySelector);
                var innerKeyProperties = ExtractKeyProperties(innerEntityType, innerKeySelector);

                if (outerKeyProperties is null || innerKeyProperties is null)
                {
                    return false;
                }

                Debug.Assert(outerKeyProperties.Count == innerKeyProperties.Count);

                // Case 1: Outer is dependent, inner is principal — FK.IsRequired guarantees every dependent has a principal.
                // Case 2: Outer is principal, inner is dependent — a unique FK.IsRequiredDependent guarantees a dependent exists.
                return HasMatchingRequiredForeignKey(
                        outerEntityType, innerEntityType, outerKeyProperties, innerKeyProperties, checkIsRequired: true)
                    || HasMatchingRequiredForeignKey(
                        innerEntityType, outerEntityType, innerKeyProperties, outerKeyProperties, checkIsRequired: false);
            }

            return false;

            // Checks whether the dependent entity type has a required FK to the principal whose properties match the key selectors.
            // When checkIsRequired is true, checks FK.IsRequired (every dependent has a principal);
            // when false, checks FK.IsUnique and FK.IsRequiredDependent (every principal has a dependent).
            // The key selector properties may appear in a different order than the FK properties, so we match positionally:
            // for each (fkProperty[i], principalKeyProperty[i]) pair, both must appear at the same index in the respective key selectors.
            static bool HasMatchingRequiredForeignKey(
                IEntityType dependentEntityType,
                IEntityType principalEntityType,
                IReadOnlyList<IReadOnlyProperty> dependentKeyProperties,
                IReadOnlyList<IReadOnlyProperty> principalKeyProperties,
                bool checkIsRequired)
            {
                foreach (var fk in dependentEntityType.GetForeignKeys())
                {
                    if (fk.PrincipalEntityType == principalEntityType
                        && (checkIsRequired ? fk.IsRequired : fk.IsUnique && fk.IsRequiredDependent)
                        && fk.IsConstrained
                        && fk.Properties.Count == dependentKeyProperties.Count)
                    {
                        for (var i = 0; i < fk.Properties.Count; i++)
                        {
                            var dependentIndex = dependentKeyProperties.IndexOf(fk.Properties[i]);
                            if (dependentIndex == -1
                                || dependentIndex >= principalKeyProperties.Count
                                || principalKeyProperties[dependentIndex] != fk.PrincipalKey.Properties[i])
                            {
                                goto NextForeignKey;
                            }
                        }

                        return true;

                        NextForeignKey:;
                    }
                }

                return false;
            }
        }
    }

    /// <inheritdoc />
    protected override ShapedQueryExpression? TranslateLeftJoin(
        ShapedQueryExpression outer,
        ShapedQueryExpression inner,
        LambdaExpression outerKeySelector,
        LambdaExpression innerKeySelector,
        LambdaExpression resultSelector)
    {
        var joinPredicate = CreateJoinPredicate(outer, outerKeySelector, inner, innerKeySelector);
        if (joinPredicate != null)
        {
            var isToOneJoin = IsToOneJoin(inner, innerKeySelector);
            var outerSelectExpression = (SelectExpression)outer.QueryExpression;
            var outerShaperExpression = outerSelectExpression.AddLeftJoin(
                inner, joinPredicate, outer.ShaperExpression, isToOneJoin, prunableJoin: isToOneJoin);
            outer = outer.UpdateShaperExpression(outerShaperExpression);

            return TranslateTwoParameterSelector(outer, resultSelector);
        }

        return null;
    }

    /// <inheritdoc />
    protected override ShapedQueryExpression? TranslateRightJoin(
        ShapedQueryExpression outer,
        ShapedQueryExpression inner,
        LambdaExpression outerKeySelector,
        LambdaExpression innerKeySelector,
        LambdaExpression resultSelector)
    {
        var joinPredicate = CreateJoinPredicate(outer, outerKeySelector, inner, innerKeySelector);
        if (joinPredicate != null)
        {
            var outerSelectExpression = (SelectExpression)outer.QueryExpression;
            var outerShaperExpression = outerSelectExpression.AddRightJoin(inner, joinPredicate, outer.ShaperExpression);
            outer = outer.UpdateShaperExpression(outerShaperExpression);

            return TranslateTwoParameterSelector(outer, resultSelector);
        }

        return null;
    }

    /// <inheritdoc />
    protected override ShapedQueryExpression? TranslateFullJoin(
        ShapedQueryExpression outer,
        ShapedQueryExpression inner,
        LambdaExpression outerKeySelector,
        LambdaExpression innerKeySelector,
        LambdaExpression resultSelector)
    {
        var joinPredicate = CreateJoinPredicate(outer, outerKeySelector, inner, innerKeySelector);
        if (joinPredicate != null)
        {
            var outerSelectExpression = (SelectExpression)outer.QueryExpression;
            var outerShaperExpression = outerSelectExpression.AddFullJoin(inner, joinPredicate, outer.ShaperExpression);
            outer = outer.UpdateShaperExpression(outerShaperExpression);

            return TranslateTwoParameterSelector(outer, resultSelector);
        }

        return null;
    }

    private SqlExpression? CreateJoinPredicate(
        ShapedQueryExpression outer,
        LambdaExpression outerKeySelector,
        ShapedQueryExpression inner,
        LambdaExpression innerKeySelector)
    {
        var outerKey = RemapLambdaBody(outer, outerKeySelector);
        var innerKey = RemapLambdaBody(inner, innerKeySelector);

        if (outerKey is not NewExpression { Arguments.Count: > 0 } outerNew)
        {
            return CreateJoinPredicate(outerKey, innerKey);
        }

        var innerNew = (NewExpression)innerKey;

        SqlExpression? result = null;
        var comparisonCount = 0;
        if (!TryAddComparisons(outerNew, innerNew))
        {
            return null;
        }

        // In LINQ equijoins, null is not equal null, just like in SQL
        // (https://learn.microsoft.com/dotnet/csharp/language-reference/keywords/join-clause#the-equals-operator)
        // As a result, in SqlNullabilityProcessor.ProcessJoinPredicate(), we have special handling for an equality
        // immediately inside a join predicate - we bypass null compensation for that, to make sure the SQL behavior
        // matches the LINQ behavior.
        // However, when two anonymous types are being compared, the LINQ behavior *does* treat nulls as equal; as a result, in
        // SqlNullabilityProcessor.ProcessJoinPredicate() we differentiate between a single top-level comparison
        // and multiple comparisons with ANDs.
        // Unfortunately, when we have a an anonymous type with a single property (on new { Foo = x } equals new { Foo = y }),
        // we produce the same predicate as the single comparison case (without an anonymous type), bypassing the null
        // compensation and generating incorrect results.
        // To work around this, we add an always-true predicate here, and the AND will cause
        // SqlNullabilityProcessor.ProcessJoinPredicate() to go into the multiple-property anonymous type logic,
        // and not bypass null compensation.
        if (comparisonCount == 1)
        {
            result = _sqlExpressionFactory.AndAlso(
                result!,
                CreateJoinPredicate(Expression.Constant(true), Expression.Constant(true))!);
        }

        return result ?? _sqlExpressionFactory.Constant(true);

        // Anonymous types can be nested in the key selectors; flatten them, since a nested anonymous type can't be translated as a
        // single comparison. Other constructed types (e.g. DateTimeOffset) are compared as a whole, as their equality isn't
        // necessarily member-wise.
        bool TryAddComparisons(NewExpression outer, NewExpression inner)
        {
            for (var i = 0; i < outer.Arguments.Count; i++)
            {
                if (outer.Arguments[i] is NewExpression nestedOuter
                    && nestedOuter.Type.IsAnonymousType()
                    && inner.Arguments[i] is NewExpression nestedInner)
                {
                    if (!TryAddComparisons(nestedOuter, nestedInner))
                    {
                        return false;
                    }

                    continue;
                }

                if (CreateJoinPredicate(outer.Arguments[i], inner.Arguments[i]) is not { } joinPredicate)
                {
                    return false;
                }

                result = result == null
                    ? joinPredicate
                    : _sqlExpressionFactory.AndAlso(result, joinPredicate);
                comparisonCount++;
            }

            return true;
        }

        SqlExpression? CreateJoinPredicate(Expression outerKey, Expression innerKey)
            => TranslateExpression(Infrastructure.ExpressionExtensions.CreateEqualsExpression(outerKey, innerKey));
    }

    /// <inheritdoc />
    protected override ShapedQueryExpression? TranslateLastOrDefault(
        ShapedQueryExpression source,
        LambdaExpression? predicate,
        Type returnType,
        bool returnDefault)
    {
        var selectExpression = (SelectExpression)source.QueryExpression;
        if (selectExpression.Orderings.Count == 0)
        {
            throw new InvalidOperationException(
                RelationalStrings.LastUsedWithoutOrderBy(returnDefault ? nameof(Queryable.LastOrDefault) : nameof(Queryable.Last)));
        }

        if (predicate != null)
        {
            var translatedSource = TranslateWhere(source, predicate);
            if (translatedSource == null)
            {
                return null;
            }

            source = translatedSource;
        }

        selectExpression.ReverseOrderings();
        ApplyLimit(selectExpression, TranslateExpression(Expression.Constant(1))!);

        return source.ShaperExpression.Type != returnType
            ? source.UpdateShaperExpression(Expression.Convert(source.ShaperExpression, returnType))
            : source;
    }

    /// <inheritdoc />
    protected override ShapedQueryExpression? TranslateLongCount(ShapedQueryExpression source, LambdaExpression? predicate)
        => TranslateAggregateWithPredicate(source, predicate, QueryableMethods.LongCountWithoutPredicate, liftOrderings: false);

    /// <inheritdoc />
    protected override ShapedQueryExpression? TranslateMax(ShapedQueryExpression source, LambdaExpression? selector, Type resultType)
    {
        var selectExpression = (SelectExpression)source.QueryExpression;
        selectExpression.IsDistinct = false;

        // For Max() over an inline array, translate to GREATEST() if possible; otherwise use the default translation of aggregate SQL
        // MAX().
        // Note that some providers propagate NULL arguments (SQLite, MySQL), while others only return NULL if all arguments evaluate to
        // NULL (SQL Server, PostgreSQL). If the argument is a nullable value type, don't translate to GREATEST() if it propagates NULLs,
        // to match the .NET behavior.
        return TryExtractBareInlineCollectionValues(source, out var values) && _sqlTranslator.GenerateGreatest(values, resultType.UnwrapNullableType()) is SqlFunctionExpression greatestExpression && (Nullable.GetUnderlyingType(resultType) is null || greatestExpression.ArgumentsPropagateNullability?.All(a => !a) == true) ? source.Update(new SelectExpression(greatestExpression, _sqlAliasManager), source.ShaperExpression) : TranslateAggregateWithSelector( source, selector, t => QueryableMethods.MaxWithoutSelector.MakeGenericMethod(t), resultType);
    }

    /// <inheritdoc />
    protected override ShapedQueryExpression? TranslateMin(ShapedQueryExpression source, LambdaExpression? selector, Type resultType)
    {
        var selectExpression = (SelectExpression)source.QueryExpression;
        selectExpression.IsDistinct = false;

        // See comments above in TranslateMax()
        return TryExtractBareInlineCollectionValues(source, out var values) && _sqlTranslator.GenerateLeast(values, resultType.UnwrapNullableType()) is SqlFunctionExpression leastExpression && (Nullable.GetUnderlyingType(resultType) is null || leastExpression.ArgumentsPropagateNullability?.All(a => !a) == true) ? source.Update(new SelectExpression(leastExpression, _sqlAliasManager), source.ShaperExpression) : TranslateAggregateWithSelector( source, selector, t => QueryableMethods.MinWithoutSelector.MakeGenericMethod(t), resultType);
    }

    /// <inheritdoc />
    protected override ShapedQueryExpression? TranslateOfType(ShapedQueryExpression source, Type resultType)
    {
        if (source.ShaperExpression is StructuralTypeShaperExpression { StructuralType: IEntityType entityType } shaper)
        {
            if (entityType.ClrType == resultType)
            {
                return source;
            }

            var parameterExpression = Expression.Parameter(shaper.Type);
            var predicate = Expression.Lambda(Expression.TypeIs(parameterExpression, resultType), parameterExpression);
            var translation = TranslateLambdaExpression(source, predicate);
            if (translation == null)
            {
                // EntityType is not part of hierarchy
                return null;
            }

            var selectExpression = (SelectExpression)source.QueryExpression;
            if (translation is not SqlConstantExpression { Value: true })
            {
                selectExpression.ApplyPredicate(translation);
            }

            var baseType = entityType.GetAllBaseTypes().SingleOrDefault(et => et.ClrType == resultType);
            if (baseType != null)
            {
                return source.UpdateShaperExpression(shaper.WithType(baseType));
            }

            var derivedType = entityType.GetDerivedTypes().Single(et => et.ClrType == resultType);
            var projectionBindingExpression = (ProjectionBindingExpression)shaper.ValueBufferExpression;

            var projectionMember = projectionBindingExpression.ProjectionMember;
            Check.DebugAssert(new ProjectionMember().Equals(projectionMember), "Invalid ProjectionMember when processing OfType");

            var projection = (StructuralTypeProjectionExpression)selectExpression.GetProjection(projectionBindingExpression);
            selectExpression.ReplaceProjection(
                new Dictionary<ProjectionMember, Expression> { { projectionMember, projection.UpdateEntityType(derivedType) } });

            return source.UpdateShaperExpression(shaper.WithType(derivedType));
        }

        return null;
    }

    /// <inheritdoc />
    protected override ShapedQueryExpression? TranslateOrderBy(
        ShapedQueryExpression source,
        LambdaExpression keySelector,
        bool ascending)
    {
        var translation = TranslateLambdaExpression(source, keySelector);
        if (translation == null)
        {
            return null;
        }

        ((SelectExpression)source.QueryExpression).ApplyOrdering(new OrderingExpression(translation, ascending));

        return source;
    }

    /// <inheritdoc />
    protected override ShapedQueryExpression? TranslateReverse(ShapedQueryExpression source)
    {
        var selectExpression = (SelectExpression)source.QueryExpression;
        if (selectExpression.Orderings.Count == 0)
        {
            AddTranslationErrorDetails(RelationalStrings.MissingOrderingInSelectExpression);
            return null;
        }

        selectExpression.ReverseOrderings();

        return source;
    }

    /// <inheritdoc />
    public override Expression Translate(Expression expression)
    {
        _rootExpression ??= expression;
        return base.Translate(expression);
    }

    /// <inheritdoc />
    protected override ShapedQueryExpression TranslateSelect(ShapedQueryExpression source, LambdaExpression selector)
    {
        if (selector.Body == selector.Parameters[0])
        {
            return source;
        }

        var selectExpression = (SelectExpression)source.QueryExpression;
        if (selectExpression.IsDistinct)
        {
            selectExpression.PushdownIntoSubquery();
        }

        var newSelectorBody = RemapLambdaBody(source, selector);

        if (source.ShaperExpression is RelationalGroupByShaperExpression groupByShaper)
        {
            if (TryTranslateGroupingElementProjection(source, groupByShaper, newSelectorBody) is { } liftedGroupBy)
            {
                return liftedGroupBy;
            }

            if (TryTranslateGroupingElementRead(source, groupByShaper, newSelectorBody) is { } elementRead)
            {
                return elementRead;
            }
        }

        return source.UpdateShaperExpression(_projectionBindingExpressionVisitor.Translate(selectExpression, newSelectorBody));
    }

    /// <inheritdoc />
    protected override ShapedQueryExpression? TranslateSelectMany(
        ShapedQueryExpression source,
        LambdaExpression collectionSelector,
        LambdaExpression resultSelector)
    {
        var select = (SelectExpression)source.QueryExpression;
        var (newCollectionSelector, correlated, defaultIfEmpty)
            = new CorrelationFindingExpressionVisitor().IsCorrelated(collectionSelector);
        if (correlated)
        {
            var collectionSelectorBody = RemapLambdaBody(source, newCollectionSelector);
            if (Visit(collectionSelectorBody) is ShapedQueryExpression inner)
            {
                var shaper = defaultIfEmpty
                    ? select.AddOuterApply(inner, source.ShaperExpression)
                    : select.AddCrossApply(inner, source.ShaperExpression);

                return TranslateTwoParameterSelector(source.UpdateShaperExpression(shaper), resultSelector);
            }
        }
        else
        {
            if (Visit(newCollectionSelector.Body) is ShapedQueryExpression inner)
            {
                if (defaultIfEmpty)
                {
                    var translatedInner = TranslateDefaultIfEmpty(inner, null);
                    if (translatedInner == null)
                    {
                        return null;
                    }

                    inner = translatedInner;
                }

                var shaper = select.AddCrossJoin(inner, source.ShaperExpression);

                return TranslateTwoParameterSelector(source.UpdateShaperExpression(shaper), resultSelector);
            }
        }

        return null;
    }

    /// <summary>
    ///     Recognizes projections which use a grouping only through its key and a single, unfiltered enumeration of its elements, and
    ///     splits them into the element projection (which gets composed into the grouping's element selector, server-side) and the rest
    ///     of the projection (which gets applied on the client to each materialized grouping).
    /// </summary>
    private sealed class GroupingElementProjectionAnalyzer(
        RelationalGroupByShaperExpression groupByShaper,
        bool useWindowFunctionAggregates) : ExpressionVisitor
    {
        private static readonly MethodInfo[] ElementEnumerationMethods =
            [EnumerableMethods.ToList, EnumerableMethods.ToArray, EnumerableMethods.AsEnumerable];

        private List<MethodInfo> _enumerationMethods = [];
        private Expression? _elements;
        private readonly List<Expression> _aggregates = [];
        private ParameterExpression? _groupingParameter;
        private bool _unsupported;

        /// <summary>
        ///     The projection applied to the elements of the grouping, or <see langword="null" /> if they're enumerated as-is.
        /// </summary>
        public LambdaExpression? ElementSelector { get; private set; }

        /// <summary>
        ///     The aggregates projected alongside the elements, in the order of the window values which carry them.
        /// </summary>
        public IReadOnlyList<Expression> Aggregates
            => _aggregates;

        /// <summary>
        ///     Checks whether the given projection over the grouping can be applied on the client, over materialized groupings.
        /// </summary>
        public bool Analyze(Expression projection)
        {
            Visit(projection);

            // Projections which don't enumerate the elements at all (aggregates, or just the key) are better off translated as usual,
            // on the server.
            if (_unsupported || _elements is null)
            {
                return false;
            }

            // The elements are projected as the grouping itself rather than as a sequence of them, so there's no projection to carry
            // the window values on: rewriting the grouping would change the type the query asked for.
            return _aggregates.Count == 0 || !ReferenceEquals(_elements, groupByShaper);
        }

        /// <summary>
        ///     Rewrites the projection into one over a materialized <see cref="IGrouping{TKey,TElement}" />, with the element projection
        ///     taken out of it (it gets applied on the server instead).
        /// </summary>
        public Expression Rewrite(Expression projection, ParameterExpression groupingParameter)
        {
            _groupingParameter = groupingParameter;

            return Visit(projection);
        }

        [return: NotNullIfNotNull(nameof(node))]
        public override Expression? Visit(Expression? node)
        {
            if (node is null || _unsupported)
            {
                return node;
            }

            // g.Key was replaced by the grouping's key selector when the lambda body was remapped; the materialized grouping exposes
            // the same value as its key.
            if (ReferenceEquals(node, groupByShaper.KeySelector))
            {
                return _groupingParameter is null
                    ? node
                    : Expression.MakeMemberAccess(
                        _groupingParameter, _groupingParameter.Type.GetProperty(nameof(IGrouping<object, object>.Key))!);
            }

            if (_elements is null)
            {
                if (TryMatchElements(node, out var elementSelector, out var enumerationMethods))
                {
                    _elements = node;
                    ElementSelector = elementSelector;
                    _enumerationMethods = enumerationMethods;

                    return _groupingParameter is null ? node : RewriteElements();
                }
            }
            else if (ReferenceEquals(node, _elements))
            {
                return _groupingParameter is null ? node : RewriteElements();
            }

            if (useWindowFunctionAggregates)
            {
                // The same aggregate projected more than once is carried by a single window value.
                var aggregateIndex = _aggregates.FindIndex(a => ExpressionEqualityComparer.Instance.Equals(a, node));
                if (aggregateIndex >= 0)
                {
                    return _groupingParameter is null ? node : RewriteAggregate(aggregateIndex);
                }

                // A conversion around the aggregate is part of it, and gets translated with it: on the server it can be a CAST with
                // semantics of its own (a decimal cast rounds), which moving it to the client would lose. If it translates to a CAST
                // around the function, the aggregate can't carry a window and the projection keeps the GROUP BY translation; a conversion
                // the server doesn't need, such as to a nullable type, translates to nothing and the aggregate is windowed as usual.
                if (_groupingParameter is null && IsAggregateOverGrouping(RemoveConversions(node)))
                {
                    _aggregates.Add(node);

                    return node;
                }
            }

            switch (node)
            {
                // Assembling the key and the elements into a result is all the client selector is allowed to do. Anything computed -
                // g.Key.ToUpper(), EF.Functions.DateDiffDay(g.Key, ...), string.Join over the elements - has a server translation which
                // moving it to the client would quietly replace with CLR semantics, or with a FunctionOnClient throw.
                case NewExpression:
                case MemberInitExpression:
                case NewArrayExpression:
                case ConstantExpression:
                case ParameterExpression:
                    return base.Visit(node);

                // A conversion is computed too, unless it leaves the value as it is: (decimal)g.Key over a double key is a CAST on the
                // server, which rounds to the mapped scale, and (int)g.Key over a long key is a CAST which fails on overflow rather than
                // wrapping around. Only wrapping a value in its nullable form (or unwrapping it), boxing it and casting a reference
                // up its hierarchy are the same in either place.
                case UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } convert
                    when IsValuePreservingConversion(convert):
                    return base.Visit(node);

                default:
                    _unsupported = true;
                    return node;
            }
        }

        private static bool IsValuePreservingConversion(UnaryExpression convert)
            => convert.Method is null
                && (convert.Type.UnwrapNullableType() == convert.Operand.Type.UnwrapNullableType()
                    || (!convert.Type.IsValueType && convert.Type.IsAssignableFrom(convert.Operand.Type)));

        private bool TryMatchElements(
            Expression expression,
            out LambdaExpression? elementSelector,
            out List<MethodInfo> enumerationMethods)
        {
            enumerationMethods = [];
            elementSelector = null;
            var current = expression;

            // g.Select(...).ToList()/.ToArray()/.AsEnumerable(), or any of those over the grouping itself. Note that the query has been
            // preprocessed by now, so the enumeration typically reads g.AsQueryable().Select(...) rather than g.Select(...).
            while (current is MethodCallExpression
                   {
                       Object: null, Method.IsGenericMethod: true, Arguments: [var enumerationSource]
                   } enumeration
                   && ElementEnumerationMethods.Contains(enumeration.Method.GetGenericMethodDefinition()))
            {
                enumerationMethods.Add(enumeration.Method.GetGenericMethodDefinition());
                current = enumerationSource;
            }

            if (current is MethodCallExpression
                {
                    Object: null, Method.IsGenericMethod: true, Arguments: [var selectSource, var selectorArgument]
                } select
                && (select.Method.GetGenericMethodDefinition() == EnumerableMethods.Select
                    || select.Method.GetGenericMethodDefinition() == QueryableMethods.Select)
                && (selectorArgument is LambdaExpression
                    or UnaryExpression { NodeType: ExpressionType.Quote, Operand: LambdaExpression })
                && selectorArgument.UnwrapLambdaFromQuote() is { Parameters.Count: 1 } selectorLambda)
            {
                elementSelector = selectorLambda;
                current = selectSource;
            }

            // The AsQueryable the preprocessor introduced is only peeled off as part of an enumeration recognized above; on its own it
            // says nothing about what's being done with the grouping.
            if ((enumerationMethods.Count > 0 || elementSelector != null)
                && current is MethodCallExpression
                {
                    Object: null, Method.IsGenericMethod: true, Arguments: [var queryableSource]
                } asQueryable
                && asQueryable.Method.GetGenericMethodDefinition() == QueryableMethods.AsQueryable)
            {
                current = queryableSource;
            }

            if (!ReferenceEquals(current, groupByShaper)
                || (elementSelector != null && !IsComposableElementSelector(elementSelector)))
            {
                elementSelector = null;
                return false;
            }

            return true;
        }

        private static Expression RemoveConversions(Expression expression)
        {
            while (expression is UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } conversion)
            {
                expression = conversion.Operand;
            }

            return expression;
        }

        /// <summary>
        ///     Checks whether the given expression is an aggregate applied directly to the grouping, e.g. <c>g.Sum(e => e.Value)</c>.
        /// </summary>
        private bool IsAggregateOverGrouping(Expression expression)
        {
            if (expression is not MethodCallExpression { Object: null, Arguments.Count: > 0 } methodCall
                || methodCall.Method.DeclaringType != typeof(Queryable))
            {
                return false;
            }

            var genericMethod = methodCall.Method.IsGenericMethod
                ? methodCall.Method.GetGenericMethodDefinition()
                : methodCall.Method;

            // Only the aggregates SQL evaluates the same way over a window as over a group. Notably absent is anything counting
            // distinct values: COUNT(DISTINCT x) OVER (...) isn't supported by SQL Server.
            if (genericMethod != QueryableMethods.CountWithoutPredicate
                && genericMethod != QueryableMethods.CountWithPredicate
                && genericMethod != QueryableMethods.LongCountWithoutPredicate
                && genericMethod != QueryableMethods.LongCountWithPredicate
                && genericMethod != QueryableMethods.MinWithoutSelector
                && genericMethod != QueryableMethods.MinWithSelector
                && genericMethod != QueryableMethods.MaxWithoutSelector
                && genericMethod != QueryableMethods.MaxWithSelector
                && !QueryableMethods.IsSumWithoutSelector(genericMethod)
                && !QueryableMethods.IsSumWithSelector(genericMethod)
                && !QueryableMethods.IsAverageWithoutSelector(genericMethod)
                && !QueryableMethods.IsAverageWithSelector(genericMethod))
            {
                return false;
            }

            // The aggregate has to be over the grouping itself. Anything in between - a Where, a Distinct, a Select whose result is
            // then aggregated - either changes the rows the aggregate sees or needs a window form SQL doesn't offer.
            var source = methodCall.Arguments[0];
            if (source is MethodCallExpression
                {
                    Object: null, Method.IsGenericMethod: true, Arguments: [var asQueryableSource]
                } asQueryable
                && asQueryable.Method.GetGenericMethodDefinition() == QueryableMethods.AsQueryable)
            {
                source = asQueryableSource;
            }

            return ReferenceEquals(source, groupByShaper);
        }

        /// <summary>
        ///     Rewrites an aggregate into a read of the window value carried by the grouping's elements. Every row of the partition
        ///     carries the same value, so the first materialized element has it.
        /// </summary>
        private Expression RewriteAggregate(int index)
        {
            var elementType = _groupingParameter!.Type.GetGenericArguments()[1];

            Expression value = Expression.Field(
                Expression.Call(EnumerableMethods.FirstWithoutPredicate.MakeGenericMethod(elementType), _groupingParameter),
                "Item" + (index + 2));

            return value.Type == _aggregates[index].Type
                ? value
                : Expression.Convert(value, _aggregates[index].Type);
        }

        private Expression RewriteElements()
        {
            var elementType = _groupingParameter!.Type.GetGenericArguments()[1];
            var elements = (Expression)_groupingParameter;

            if (_aggregates.Count > 0)
            {
                // The element carries the window values alongside the element proper; project the element proper back out of it.
                var innerElementType = elementType.GetGenericArguments()[0];
                var tupleParameter = Expression.Parameter(elementType, "t");

                elements = Expression.Call(
                    EnumerableMethods.Select.MakeGenericMethod(elementType, innerElementType),
                    elements,
                    Expression.Lambda(Expression.Field(tupleParameter, "Item1"), tupleParameter));

                elementType = innerElementType;
            }

            // The elements are enumerated as a queryable (over the grouping) rather than as a plain sequence; keep that type, the
            // enumeration around it may well depend on it.
            if (_elements!.Type.IsGenericType && _elements.Type.GetGenericTypeDefinition() == typeof(IQueryable<>))
            {
                elements = Expression.Call(QueryableMethods.AsQueryable.MakeGenericMethod(elementType), elements);
            }

            // The element projection now happens on the server, so only the materialization (ToList/ToArray/...) is left to do here.
            for (var i = _enumerationMethods.Count - 1; i >= 0; i--)
            {
                elements = Expression.Call(_enumerationMethods[i].MakeGenericMethod(elementType), elements);
            }

            return elements;
        }

        /// <summary>
        ///     Checks whether an element projection can be composed into the grouping's element selector, i.e. whether it's a projection
        ///     of the grouping's own rows and nothing else.
        /// </summary>
        private bool IsComposableElementSelector(LambdaExpression elementSelector)
        {
            var validator = new ElementSelectorValidator(groupByShaper);
            validator.Visit(elementSelector.Body);

            return !validator.Unsupported;
        }

        internal sealed class ElementSelectorValidator(RelationalGroupByShaperExpression groupByShaper, bool allowKey = false)
            : ExpressionVisitor
        {
            public bool Unsupported { get; private set; }

            [return: NotNullIfNotNull(nameof(node))]
            public override Expression? Visit(Expression? node)
            {
                if (node is null || Unsupported)
                {
                    return node;
                }

                if (node is GroupByShaperExpression
                    || (!allowKey && ReferenceEquals(node, groupByShaper.KeySelector))
                    // A collection (navigation, subquery, ...) would be translated as a correlated collection over the element; once the
                    // GROUP BY is dropped, that correlation would be to the grouping rather than to the element.
                    || (node.Type != typeof(string)
                        && node.Type != typeof(byte[])
                        && node.Type.TryGetSequenceType() is not null))
                {
                    Unsupported = true;
                    return node;
                }

                return base.Visit(node);
            }
        }
    }

    /// <summary>
    ///     Matches projections that use the grouping only through its key and one <c>First</c>, <c>FirstOrDefault</c>, <c>Last</c> or
    ///     <c>LastOrDefault</c> without a predicate over its elements, optionally ordered and projected.
    /// </summary>
    private sealed class GroupingElementReadAnalyzer(RelationalGroupByShaperExpression groupByShaper) : ExpressionVisitor
    {
        private bool _unsupported;

        /// <summary>
        ///     The element read in the projection.
        /// </summary>
        public MethodCallExpression? ElementRead { get; private set; }

        /// <summary>
        ///     The orderings of the elements, outermost first.
        /// </summary>
        public List<(LambdaExpression KeySelector, bool Ascending)> Orderings { get; } = [];

        /// <summary>
        ///     The projection applied to the element read, or <see langword="null" /> if it's read as-is.
        /// </summary>
        public LambdaExpression? ElementSelector { get; private set; }

        /// <summary>
        ///     Whether the last element is read, rather than the first.
        /// </summary>
        public bool IsLast { get; private set; }

        /// <summary>
        ///     Whether the element includes navigations, such as the owned navigations of an entity.
        /// </summary>
        public bool ContainsIncludes { get; private set; }

        public bool Analyze(Expression projection)
        {
            if (!IsSupportedKey(groupByShaper.KeySelector))
            {
                return false;
            }

            VisitProjection(projection);

            return !_unsupported && ElementRead != null;
        }

        private void VisitProjection(Expression expression)
        {
            switch (expression)
            {
                case MethodCallExpression methodCallExpression when TryMatchElementRead(methodCallExpression):
                    // Two element reads would need a row number each.
                    _unsupported |= ElementRead != null;
                    ElementRead = methodCallExpression;
                    return;

                case NewExpression newExpression:
                    foreach (var argument in newExpression.Arguments)
                    {
                        VisitProjection(argument);
                    }

                    return;

                case MemberInitExpression memberInitExpression:
                    VisitProjection(memberInitExpression.NewExpression);
                    foreach (var binding in memberInitExpression.Bindings)
                    {
                        if (binding is MemberAssignment memberAssignment)
                        {
                            VisitProjection(memberAssignment.Expression);
                        }
                        else
                        {
                            _unsupported = true;
                        }
                    }

                    return;

                case UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } unaryExpression:
                    VisitProjection(unaryExpression.Operand);
                    return;

                default:
                    // Other nodes may use the key (e.g. g.Key.Length) but not the grouping.
                    Visit(expression);
                    return;
            }
        }

        [return: NotNullIfNotNull(nameof(node))]
        public override Expression? Visit(Expression? node)
        {
            switch (node)
            {
                case null:
                    return node;

                case SqlExpression or QueryParameterExpression:
                    return node;

                // A query root's children, e.g. the values of an inline collection, can use the grouping.
                case QueryRootExpression:
                    return _unsupported ? node : base.Visit(node);

                // Any other use of the grouping, such as an aggregate, or an unknown node that could contain one.
                case GroupByShaperExpression:
                case { NodeType: ExpressionType.Extension }:
                    _unsupported = true;
                    return node;

                default:
                    return _unsupported ? node : base.Visit(node);
            }
        }

        private bool TryMatchElementRead(MethodCallExpression elementRead)
        {
            if (elementRead is not { Object: null, Method.IsGenericMethod: true, Arguments: [var current] })
            {
                return false;
            }

            var isLast = false;
            var method = elementRead.Method.GetGenericMethodDefinition();
            if (method == QueryableMethods.LastWithoutPredicate || method == QueryableMethods.LastOrDefaultWithoutPredicate)
            {
                isLast = true;
            }
            else if (method != QueryableMethods.FirstWithoutPredicate && method != QueryableMethods.FirstOrDefaultWithoutPredicate)
            {
                return false;
            }

            LambdaExpression? elementSelector = null;
            if (TryMatchLambdaOperator(current, QueryableMethods.Select, out var selectSource, out var selector))
            {
                elementSelector = selector;
                current = selectSource;
            }

            var orderings = new List<(LambdaExpression, bool)>();
            while (TryMatchOrdering(current, thenBy: true, out var thenBySource, out var thenBy))
            {
                orderings.Insert(0, thenBy);
                current = thenBySource;
            }

            if (TryMatchOrdering(current, thenBy: false, out var orderBySource, out var orderBy))
            {
                orderings.Insert(0, orderBy);
                current = orderBySource;
            }

            // The query has been preprocessed, so the elements are read through g.AsQueryable().
            if (current is MethodCallExpression { Object: null, Method.IsGenericMethod: true, Arguments: [var queryableSource] } asQueryable
                && asQueryable.Method.GetGenericMethodDefinition() == QueryableMethods.AsQueryable)
            {
                current = queryableSource;
            }

            // g.Key members in the element selector are key columns, which are only remapped outside the element read.
            if (!ReferenceEquals(current, groupByShaper)
                || orderings.Any(o => !IsElementLambda(o.Item1))
                || (elementSelector != null
                    && (!IsElementLambda(elementSelector) || Contains(elementSelector.Body, e => e is SqlExpression)))
                || !IsNonScalarElement(elementSelector))
            {
                return false;
            }

            Orderings.Clear();
            Orderings.AddRange(orderings);
            ElementSelector = elementSelector;
            IsLast = isLast;
            ContainsIncludes = Contains(elementSelector?.Body ?? groupByShaper.ElementSelector, e => e is IncludeExpression);

            return true;
        }

        internal static bool TryMatchOrdering(
            Expression expression,
            bool thenBy,
            [NotNullWhen(true)] out Expression? source,
            out (LambdaExpression KeySelector, bool Ascending) ordering)
        {
            var (ascending, descending) = thenBy
                ? (QueryableMethods.ThenBy, QueryableMethods.ThenByDescending)
                : (QueryableMethods.OrderBy, QueryableMethods.OrderByDescending);

            if (TryMatchLambdaOperator(expression, ascending, out source, out var keySelector))
            {
                ordering = (keySelector, true);
                return true;
            }

            if (TryMatchLambdaOperator(expression, descending, out source, out keySelector))
            {
                ordering = (keySelector, false);
                return true;
            }

            ordering = default;
            return false;
        }

        internal static bool TryMatchLambdaOperator(
            Expression expression,
            MethodInfo method,
            [NotNullWhen(true)] out Expression? source,
            [NotNullWhen(true)] out LambdaExpression? lambda)
        {
            if (expression is MethodCallExpression
                {
                    Object: null, Method.IsGenericMethod: true, Arguments: [var operatorSource, var lambdaArgument]
                } methodCallExpression
                && methodCallExpression.Method.GetGenericMethodDefinition() == method
                && lambdaArgument.UnwrapLambdaFromQuote() is { Parameters.Count: 1 } unwrappedLambda)
            {
                source = operatorSource;
                lambda = unwrappedLambda;
                return true;
            }

            source = null;
            lambda = null;
            return false;
        }

        // Reads only the element's own columns, not the key, the grouping or a collection. Included owned navigations use the same row.
        private bool IsElementLambda(LambdaExpression lambda)
        {
            var validator = new GroupingElementProjectionAnalyzer.ElementSelectorValidator(groupByShaper);
            validator.Visit(UnwrapOwnedIncludes(lambda.Body));

            return !validator.Unsupported;
        }

        internal static bool Contains(Expression expression, Func<Expression, bool> predicate)
        {
            var finder = new ExpressionFindingExpressionVisitor(predicate);
            finder.Visit(expression);

            return finder.Found;
        }

        // A scalar element translates to a scalar subquery, not the join replaced here. An element selected out of a transparent
        // identifier (e.g. when the key is read through a navigation) is folded to that element.
        private bool IsNonScalarElement(LambdaExpression? elementSelector)
        {
            var element = elementSelector is null
                ? groupByShaper.ElementSelector
                : ReplacingExpressionVisitor.Replace(
                    elementSelector.Parameters[0], groupByShaper.ElementSelector, UnwrapOwnedIncludes(elementSelector.Body));

            return element.UnwrapTypeConversion(out _) is NewExpression or MemberInitExpression
                or StructuralTypeShaperExpression { StructuralType: IEntityType, ValueBufferExpression: ProjectionBindingExpression };
        }

        // Navigation expansion includes an entity's owned navigations by selecting the entity with them. Owned collections mapped to
        // JSON come from a column, like owned references; other collections need a join.
        private static Expression UnwrapOwnedIncludes(Expression expression)
        {
            while (expression is IncludeExpression { Navigation: INavigation navigation } includeExpression
                   && navigation.TargetEntityType.IsOwned()
                   && (!navigation.IsCollection || navigation.TargetEntityType.IsMappedToJson())
                   && IsNavigationAccess(UnwrapOwnedIncludes(includeExpression.NavigationExpression)))
            {
                expression = includeExpression.EntityExpression;
            }

            return expression;

            // EF.Property(e, "Navigation"), or for a collection an unfiltered EF.Property(e, "Navigation").AsQueryable(), possibly
            // selecting each element with its own owned navigations.
            static bool IsNavigationAccess(Expression navigationExpression)
            {
                if (navigationExpression is MaterializeCollectionNavigationExpression { Subquery: var subquery })
                {
                    if (TryMatchLambdaOperator(subquery, QueryableMethods.Select, out var selectSource, out var selector)
                        && UnwrapOwnedIncludes(selector.Body) == selector.Parameters[0])
                    {
                        subquery = selectSource;
                    }

                    if (subquery is not MethodCallExpression { Method.IsGenericMethod: true, Arguments: [var property] } asQueryable
                        || asQueryable.Method.GetGenericMethodDefinition() != QueryableMethods.AsQueryable)
                    {
                        return false;
                    }

                    navigationExpression = property;
                }

                return navigationExpression is MethodCallExpression methodCallExpression
                    && methodCallExpression.TryGetEFPropertyArguments(out _, out _);
            }
        }

        // Keys made of SQL expressions, which remap directly to the new columns.
        internal static bool IsSupportedKey(Expression keySelector)
            => keySelector switch
            {
                SqlExpression => true,
                NewExpression newExpression => newExpression.Arguments.All(IsSupportedKey),
                MemberInitExpression memberInitExpression
                    => IsSupportedKey(memberInitExpression.NewExpression)
                    && memberInitExpression.Bindings.All(b => b is MemberAssignment memberAssignment
                        && IsSupportedKey(memberAssignment.Expression)),
                UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } unaryExpression
                    => IsSupportedKey(unaryExpression.Operand),
                _ => false
            };
    }

    /// <summary>
    ///     Matches the collection selector of a <c>SelectMany</c> over a grouping: the grouping's elements, optionally ordered, then limited
    ///     by a Skip and/or a Take, then projected.
    /// </summary>
    private sealed class GroupingElementsAnalyzer(RelationalGroupByShaperExpression groupByShaper)
    {
        /// <summary>
        ///     The orderings of the elements, outermost first.
        /// </summary>
        public List<(LambdaExpression KeySelector, bool Ascending)> Orderings { get; } = [];

        /// <summary>
        ///     The projection of each element, or <see langword="null" /> if the elements are returned as-is.
        /// </summary>
        public LambdaExpression? ElementSelector { get; private set; }

        public Expression? Skip { get; private set; }

        public Expression? Take { get; private set; }

        /// <summary>
        ///     Whether the Skip applies over the Take, rather than the other way around.
        /// </summary>
        public bool SkipAfterTake { get; private set; }

        public bool Analyze(Expression collection)
        {
            var current = collection;

            if (GroupingElementReadAnalyzer.TryMatchLambdaOperator(current, QueryableMethods.Select, out var selectSource, out var selector))
            {
                ElementSelector = selector;
                current = selectSource;
            }

            if (TryMatchLimit(current, QueryableMethods.Skip, out var source, out var count))
            {
                Skip = count;
                current = source;
                SkipAfterTake = TryMatchLimit(current, QueryableMethods.Take, out source, out count);
                if (SkipAfterTake)
                {
                    Take = count;
                    current = source!;
                }
            }
            else if (TryMatchLimit(current, QueryableMethods.Take, out source, out count))
            {
                Take = count;
                current = source;
                if (TryMatchLimit(current, QueryableMethods.Skip, out source, out count))
                {
                    Skip = count;
                    current = source;
                }
            }

            while (GroupingElementReadAnalyzer.TryMatchOrdering(current, thenBy: true, out var thenBySource, out var thenBy))
            {
                Orderings.Insert(0, thenBy);
                current = thenBySource;
            }

            if (GroupingElementReadAnalyzer.TryMatchOrdering(current, thenBy: false, out var orderBySource, out var orderBy))
            {
                Orderings.Insert(0, orderBy);
                current = orderBySource;
            }

            // The query has been preprocessed, so the elements are read through g.AsQueryable().
            if (current is MethodCallExpression { Object: null, Method.IsGenericMethod: true, Arguments: [var queryableSource] } asQueryable
                && asQueryable.Method.GetGenericMethodDefinition() == QueryableMethods.AsQueryable)
            {
                current = queryableSource;
            }

            return ReferenceEquals(current, groupByShaper)
                && Orderings.All(o => IsSupportedLambda(o.KeySelector, allowKey: false))
                && (ElementSelector is null || IsSupportedElementSelector(ElementSelector));
        }

        private bool IsSupportedElementSelector(LambdaExpression elementSelector)
            // The key is read off the same row as the element, as long as it's made of SQL expressions, which can be remapped when the
            // rows move into a subquery.
            => IsSupportedLambda(elementSelector, allowKey: true)
                && (GroupingElementReadAnalyzer.IsSupportedKey(groupByShaper.KeySelector)
                    || !GroupingElementReadAnalyzer.Contains(
                        elementSelector.Body, e => e is SqlExpression || ReferenceEquals(e, groupByShaper.KeySelector)));

        private bool IsSupportedLambda(LambdaExpression lambda, bool allowKey)
        {
            var validator = new GroupingElementProjectionAnalyzer.ElementSelectorValidator(groupByShaper, allowKey);
            validator.Visit(lambda.Body);

            return !validator.Unsupported;
        }

        private static bool TryMatchLimit(
            Expression expression,
            MethodInfo method,
            [NotNullWhen(true)] out Expression? source,
            [NotNullWhen(true)] out Expression? count)
        {
            if (expression is MethodCallExpression
                {
                    Object: null, Method.IsGenericMethod: true, Arguments: [var limitSource, var limitCount]
                } methodCallExpression
                && methodCallExpression.Method.GetGenericMethodDefinition() == method)
            {
                source = limitSource;
                count = limitCount;
                return true;
            }

            source = null;
            count = null;
            return false;
        }
    }

    private sealed class ExpressionFindingExpressionVisitor(Func<Expression, bool> predicate) : ExpressionVisitor
    {
        public bool Found { get; private set; }

        [return: NotNullIfNotNull(nameof(node))]
        public override Expression? Visit(Expression? node)
        {
            if (node is not null && predicate(node))
            {
                Found = true;
            }

            return Found ? node : base.Visit(node);
        }
    }

    // Finds columns that refer to a table outside a SelectExpression, in its tables, predicate and grouping terms, or in orderings
    // translated over it.
    private sealed class OuterReferenceFindingExpressionVisitor : ExpressionVisitor
    {
        private readonly HashSet<string> _tableAliases = [];
        private readonly List<ColumnExpression> _columns = [];

        public static bool ContainsOuterReference(SelectExpression selectExpression, IReadOnlyList<OrderingExpression> orderings)
        {
            // Visiting the mutable SelectExpression itself would rebuild its state.
            var visitor = new OuterReferenceFindingExpressionVisitor();
            foreach (var table in selectExpression.Tables)
            {
                visitor.Visit(table);
            }

            visitor.Visit(selectExpression.Predicate);
            foreach (var expression in selectExpression.GroupBy.Concat(orderings.Select(o => o.Expression)))
            {
                visitor.Visit(expression);
            }

            return visitor._columns.Any(c => !visitor._tableAliases.Contains(c.TableAlias));
        }

        [return: NotNullIfNotNull(nameof(node))]
        public override Expression? Visit(Expression? node)
        {
            switch (node)
            {
                case ColumnExpression columnExpression:
                    _columns.Add(columnExpression);
                    return node;

                case TableExpressionBase { Alias: { } alias }:
                    _tableAliases.Add(alias);
                    break;
            }

            return base.Visit(node);
        }
    }

    private sealed class CorrelationFindingExpressionVisitor : ExpressionVisitor
    {
        private ParameterExpression? _outerParameter;
        private bool _correlated;
        private bool _defaultIfEmpty;
        private bool _canLiftDefaultIfEmpty;

        public (LambdaExpression Lambda, bool Correlated, bool DefaultIfEmpty) IsCorrelated(LambdaExpression lambdaExpression)
        {
            Check.DebugAssert(
                lambdaExpression.Parameters.Count == 1, "Multi-parameter lambda passed to CorrelationFindingExpressionVisitor");

            _correlated = false;
            _defaultIfEmpty = false;
            _canLiftDefaultIfEmpty = true;
            _outerParameter = lambdaExpression.Parameters[0];

            var result = Visit(lambdaExpression.Body);

            return (Expression.Lambda(result, _outerParameter), _correlated, _defaultIfEmpty);
        }

        protected override Expression VisitParameter(ParameterExpression node)
        {
            if (node == _outerParameter)
            {
                _correlated = true;
            }

            return base.VisitParameter(node);
        }

        protected override Expression VisitMethodCall(MethodCallExpression node)
        {
            if (_canLiftDefaultIfEmpty
                && node.Method.IsGenericMethod
                && node.Method.GetGenericMethodDefinition() == QueryableMethods.DefaultIfEmptyWithoutArgument)
            {
                _defaultIfEmpty = true;

                return Expression.Call(
                    _fakeDefaultIfEmptyMethodInfo.Value.MakeGenericMethod(node.Method.GetGenericArguments()[0]),
                    Visit(node.Arguments[0]));
            }

            if (!SupportsLiftingDefaultIfEmpty(node.Method))
            {
                // Set state to indicate that any DefaultIfEmpty encountered below this operator cannot be lifted out, since
                // doing so would change meaning.
                // For example, with blogs.SelectMany(b => b.Posts.DefaultIfEmpty().Select(p => p.Id)) we can lift
                // the DIE out, translating the SelectMany as a LEFT JOIN (or OUTER APPLY).
                // But with blogs.SelectMany(b => b.Posts.DefaultIfEmpty().Where(p => p.Id > 3)), we can't do that since that
                // what result in different results.
                _canLiftDefaultIfEmpty = false;
            }

            if (node.Arguments.Count == 0)
            {
                return base.VisitMethodCall(node);
            }

            // We need to visit the method call as usual, but the first argument - the source (other operators we're composed over) -
            // needs to be handled differently. For the purpose of lifting DefaultIfEmpty, we can only do so for DIE at the top-level
            // operator chain, and not some DIE embedded in e.g. the lambda argument of a Where clause. So we visit the source first,
            // and then set _canLiftDefaultIfEmpty to false to avoid lifting any DIEs encountered there (see e.g. #33343).
            // Note: we assume that the first argument is the source.
            var newObject = Visit(node.Object);

            var arguments = node.Arguments;
            Expression[]? newArguments = null;

            var newSource = Visit(arguments[0]);
            if (!ReferenceEquals(newSource, arguments[0]))
            {
                newArguments = new Expression[arguments.Count];
                newArguments[0] = newSource;
            }

            var previousCanLiftDefaultIfEmpty = _canLiftDefaultIfEmpty;
            _canLiftDefaultIfEmpty = false;

            for (var i = 1; i < arguments.Count; i++)
            {
                var newArgument = Visit(arguments[i]);

                if (newArguments is not null)
                {
                    newArguments[i] = newArgument;
                }
                else if (!ReferenceEquals(newArgument, arguments[i]))
                {
                    newArguments = new Expression[arguments.Count];
                    newArguments[0] = newSource;

                    for (var j = 1; j < i; j++)
                    {
                        newArguments[j] = arguments[j];
                    }

                    newArguments[i] = newArgument;
                }
            }

            _canLiftDefaultIfEmpty = previousCanLiftDefaultIfEmpty;

            return node.Update(newObject, newArguments ?? (IEnumerable<Expression>)arguments);

            static bool SupportsLiftingDefaultIfEmpty(MethodInfo methodInfo)
                => methodInfo.IsGenericMethod
                    && methodInfo.GetGenericMethodDefinition() is var definition
                    && (definition == QueryableMethods.Select
                        || definition == QueryableMethods.OrderBy
                        || definition == QueryableMethods.OrderByDescending
                        || definition == QueryableMethods.Reverse);
        }
    }

    /// <inheritdoc />
    protected override ShapedQueryExpression? TranslateSelectMany(ShapedQueryExpression source, LambdaExpression selector)
    {
        if (source.ShaperExpression is RelationalGroupByShaperExpression groupByShaper)
        {
            return TranslateSelectManyOverGrouping(source, groupByShaper, selector);
        }

        var innerParameter = Expression.Parameter(selector.ReturnType.GetSequenceType(), "i");
        var resultSelector = Expression.Lambda(
            innerParameter, Expression.Parameter(source.Type.GetSequenceType()), innerParameter);

        return TranslateSelectMany(source, selector, resultSelector);
    }

    /// <inheritdoc />
    protected override ShapedQueryExpression? TranslateSingleOrDefault(
        ShapedQueryExpression source,
        LambdaExpression? predicate,
        Type returnType,
        bool returnDefault)
    {
        if (predicate != null)
        {
            var translatedSource = TranslateWhere(source, predicate);
            if (translatedSource == null)
            {
                return null;
            }

            source = translatedSource;
        }

        var selectExpression = (SelectExpression)source.QueryExpression;
        ApplyLimit(selectExpression, TranslateExpression(Expression.Constant(_subquery ? 1 : 2))!);

        return source.ShaperExpression.Type != returnType
            ? source.UpdateShaperExpression(Expression.Convert(source.ShaperExpression, returnType))
            : source;
    }

    /// <inheritdoc />
    protected override ShapedQueryExpression? TranslateSkip(ShapedQueryExpression source, Expression count)
    {
        var selectExpression = (SelectExpression)source.QueryExpression;
        var translation = TranslateExpression(count);
        if (translation == null)
        {
            return null;
        }

        if (!IsOrdered(selectExpression))
        {
            _queryCompilationContext.Logger.RowLimitingOperationWithoutOrderByWarning();
        }

        selectExpression.ApplyOffset(translation);

        return source;
    }

    /// <inheritdoc />
    protected override ShapedQueryExpression? TranslateSkipWhile(ShapedQueryExpression source, LambdaExpression predicate)
        => null;

    /// <inheritdoc />
    protected override ShapedQueryExpression? TranslateSum(ShapedQueryExpression source, LambdaExpression? selector, Type resultType)
        => TranslateAggregateWithSelector(source, selector, QueryableMethods.GetSumWithoutSelector, resultType);

    /// <inheritdoc />
    protected override ShapedQueryExpression? TranslateTake(ShapedQueryExpression source, Expression count)
    {
        var selectExpression = (SelectExpression)source.QueryExpression;
        var translation = TranslateExpression(count);
        if (translation == null)
        {
            return null;
        }

        if (!IsOrdered(selectExpression))
        {
            _queryCompilationContext.Logger.RowLimitingOperationWithoutOrderByWarning();
        }

        ApplyLimit(selectExpression, translation);

        return source;
    }

    private void ApplyLimit(SelectExpression selectExpression, SqlExpression limit)
    {
        var oldLimit = selectExpression.Limit;

        if (oldLimit is null)
        {
            selectExpression.SetLimit(limit);
            return;
        }

        if (oldLimit is SqlConstantExpression { Value: int oldConst } && limit is SqlConstantExpression { Value: int newConst })
        {
            // if both the old and new limit are constants, use the smaller one
            // (aka constant-fold LEAST(constA, constB))
            if (oldConst > newConst)
            {
                selectExpression.SetLimit(limit);
            }

            return;
        }

        if (oldLimit.Equals(limit))
        {
            return;
        }

        // if possible, use LEAST(oldLimit, limit); otherwise, use nested queries
        if (_sqlTranslator.GenerateLeast([oldLimit, limit], limit.Type) is { } newLimit)
        {
            selectExpression.SetLimit(newLimit);
        }
        else
        {
            selectExpression.ApplyLimit(limit);
        }
    }

    /// <inheritdoc />
    protected override ShapedQueryExpression? TranslateTakeWhile(ShapedQueryExpression source, LambdaExpression predicate)
        => null;

    /// <inheritdoc />
    protected override ShapedQueryExpression? TranslateThenBy(
        ShapedQueryExpression source,
        LambdaExpression keySelector,
        bool ascending)
    {
        var translation = TranslateLambdaExpression(source, keySelector);
        if (translation == null)
        {
            return null;
        }

        ((SelectExpression)source.QueryExpression).AppendOrdering(new OrderingExpression(translation, ascending));

        return source;
    }

    /// <inheritdoc />
    protected override ShapedQueryExpression TranslateUnion(ShapedQueryExpression source1, ShapedQueryExpression source2)
    {
        source1 = TranslateSetOperationOperand(source1);
        source2 = TranslateSetOperationOperand(source2);

        ((SelectExpression)source1.QueryExpression).ApplyUnion((SelectExpression)source2.QueryExpression, distinct: true);

        return source1.UpdateShaperExpression(
            MatchShaperNullabilityForSetOperation(source1.ShaperExpression, source2.ShaperExpression, makeNullable: true));
    }

    private ShapedQueryExpression TranslateSetOperationOperand(ShapedQueryExpression source)
    {
        var selectExpression = (SelectExpression)source.QueryExpression;
        return selectExpression.HasClientProjections
            && _projectionBindingExpressionVisitor.TryTranslateToServerProjection(selectExpression, source.ShaperExpression)
            is { } serverShaper
                ? source.UpdateShaperExpression(serverShaper)
                : source;
    }

    /// <inheritdoc />
    protected override ShapedQueryExpression? TranslateWhere(ShapedQueryExpression source, LambdaExpression predicate)
    {
        var translation = TranslateLambdaExpression(source, predicate);
        if (translation == null)
        {
            return null;
        }

        ((SelectExpression)source.QueryExpression).ApplyPredicate(translation);

        return source;
    }

    /// <summary>
    ///     Translates the given expression into equivalent SQL representation.
    /// </summary>
    /// <param name="expression">An expression to translate.</param>
    /// <param name="applyDefaultTypeMapping">
    ///     Whether to apply the default type mapping on the top-most element if it has none. Defaults to <see langword="true" />.
    /// </param>
    /// <returns>A <see cref="SqlExpression" /> which is translation of given expression or <see langword="null" />.</returns>
    protected virtual SqlExpression? TranslateExpression(Expression expression, bool applyDefaultTypeMapping = true)
    {
        // Taken for this translation only, so that nothing translated from within it sees a scope that isn't its own.
        var scope = _translationScope;
        _translationScope = null;

        SqlExpression? translation;
        try
        {
            translation = _sqlTranslator.Translate(expression, scope, applyDefaultTypeMapping);
        }
        finally
        {
            _translationScope = scope;
        }

        if (translation is null)
        {
            if (_sqlTranslator.TranslationErrorDetails != null)
            {
                AddTranslationErrorDetails(_sqlTranslator.TranslationErrorDetails);
            }
        }

        return translation;
    }

    private Expression? TranslateProjection(Expression expression, bool applyDefaultTypeMapping = true)
    {
        var translation = _sqlTranslator.TranslateProjection(expression, applyDefaultTypeMapping);

        if (translation is null)
        {
            if (_sqlTranslator.TranslationErrorDetails != null)
            {
                AddTranslationErrorDetails(_sqlTranslator.TranslationErrorDetails);
            }
        }

        return translation;
    }

    /// <summary>
    ///     Translates the given lambda expression for the <see cref="ShapedQueryExpression" /> source into equivalent SQL representation.
    /// </summary>
    /// <param name="shapedQueryExpression">A <see cref="ShapedQueryExpression" /> on which the lambda expression is being applied.</param>
    /// <param name="lambdaExpression">A <see cref="LambdaExpression" /> to translate into SQL.</param>
    /// <returns>A <see cref="SqlExpression" /> which is translation of given lambda expression or <see langword="null" />.</returns>
    protected virtual SqlExpression? TranslateLambdaExpression(
        ShapedQueryExpression shapedQueryExpression,
        LambdaExpression lambdaExpression)
        => TranslateExpressionInScope(
            RemapLambdaBody(shapedQueryExpression, lambdaExpression),
            shapedQueryExpression.QueryExpression as SelectExpression);

    // Translates through TranslateExpression, telling the SQL translator that the result goes into the given query, so that an
    // aggregate over a grouping can tell whether SQL would evaluate it over that grouping (#27130).
    private SqlExpression? TranslateExpressionInScope(Expression expression, SelectExpression? scope)
    {
        var previous = _translationScope;
        _translationScope = scope;

        try
        {
            return TranslateExpression(expression);
        }
        finally
        {
            _translationScope = previous;
        }
    }

    // Expanding a collection navigation produces a subquery filtered only by the correlation to the outer query, i.e. an equality
    // between the foreign key columns and the principal key columns, optionally with a null check on the principal key. That doesn't
    // determine which of the related rows is returned.
    private static bool IsFilteredOnlyByForeignKeyCorrelation(SelectExpression selectExpression)
    {
        var tableAliases = new HashSet<string>();
        foreach (var table in selectExpression.Tables)
        {
            if (table.UnwrapJoin().Alias is { } alias)
            {
                tableAliases.Add(alias);
            }
        }

        var keyComparisons = new List<(ColumnExpression Outer, ColumnExpression Inner)>();
        var nullChecks = new List<ColumnExpression>();
        if (!IsCorrelation(selectExpression.Predicate!)
            || keyComparisons.Count == 0
            || keyComparisons[0].Inner.Column is not IColumn { Table: var dependentTable }
            // A null check is only a navigation-generated guard if it is on one of the compared principal key columns.
            // Any other one, e.g. c.City != null, is a user filter.
            || nullChecks.Any(n => !keyComparisons.Any(c => c.Outer.TableAlias == n.TableAlias && c.Outer.Name == n.Name)))
        {
            return false;
        }

        // A unique foreign key matches at most one row, so there is nothing arbitrary about the row returned.
        return dependentTable.ForeignKeyConstraints.Any(IsCompared)
            && !dependentTable.UniqueConstraints.Any(c => c.Columns.All(IsComparedColumn))
            && !dependentTable.Indexes.Any(i => i.IsUnique && i.Columns.All(IsComparedColumn));

        bool IsCorrelation(SqlExpression predicate)
        {
            switch (predicate)
            {
                case SqlBinaryExpression { OperatorType: ExpressionType.AndAlso } andAlso:
                    return IsCorrelation(andAlso.Left) && IsCorrelation(andAlso.Right);

                case SqlBinaryExpression
                {
                    OperatorType: ExpressionType.NotEqual, Left: ColumnExpression column, Right: SqlConstantExpression { Value: null }
                }:
                    nullChecks.Add(column);
                    return IsOuter(column);

                case SqlBinaryExpression
                {
                    OperatorType: ExpressionType.Equal, Left: ColumnExpression left, Right: ColumnExpression right
                }:
                    if (IsOuter(left) == IsOuter(right))
                    {
                        return false;
                    }

                    if (IsOuter(left))
                    {
                        keyComparisons.Add((left, right));
                        return true;
                    }

                    keyComparisons.Add((right, left));
                    return true;

                default:
                    return false;
            }
        }

        bool IsOuter(ColumnExpression column)
            => !tableAliases.Contains(column.TableAlias);

        bool IsCompared(IForeignKeyConstraint foreignKey)
        {
            if (foreignKey.Columns.Count != keyComparisons.Count)
            {
                return false;
            }

            for (var i = 0; i < foreignKey.Columns.Count; i++)
            {
                var column = foreignKey.Columns[i];
                var principalColumn = foreignKey.PrincipalColumns[i];

                if (!keyComparisons.Any(c => c.Inner.Column == column && c.Outer.Column == principalColumn))
                {
                    return false;
                }
            }

            return true;
        }

        bool IsComparedColumn(IColumn column)
            => keyComparisons.Any(c => c.Inner.Column == column);
    }

    /// <summary>
    ///     Determines whether the given <see cref="SelectExpression" /> is ordered, typically because orderings have been added to it.
    /// </summary>
    /// <param name="selectExpression">The <see cref="SelectExpression" /> to check for ordering.</param>
    /// <returns>Whether <paramref name="selectExpression" /> is ordered.</returns>
    protected virtual bool IsOrdered(SelectExpression selectExpression)
        => selectExpression.Orderings.Count > 0;

    /// <summary>
    ///     Determines whether the given <see cref="SelectExpression" /> is naturally ordered, meaning that any ordering has been added
    ///     automatically by EF to preserve e.g. the natural ordering of a JSON array, and not because the original LINQ query contained
    ///     an explicit ordering.
    /// </summary>
    /// <param name="selectExpression">The <see cref="SelectExpression" /> to check for ordering.</param>
    /// <returns>Whether <paramref name="selectExpression" /> is ordered.</returns>
    protected virtual bool IsNaturallyOrdered(SelectExpression selectExpression)
        => false;

    private Expression RemapLambdaBody(ShapedQueryExpression shapedQueryExpression, LambdaExpression lambdaExpression)
    {
        var lambdaBody = ReplacingExpressionVisitor.Replace(
            lambdaExpression.Parameters.Single(), shapedQueryExpression.ShaperExpression, lambdaExpression.Body);

        return ExpandSharedTypeEntities((SelectExpression)shapedQueryExpression.QueryExpression, lambdaBody);
    }

    // Mutates selectExpression. When expanding over a grouped SelectExpression, such as an aggregate lambda remapped onto a
    // grouping element, allowOwnerJoin should be false so that a dependent in its own table is left unexpanded rather than
    // appending an owner join and the dependent's key as an identifier.
    // Also called by RelationalSqlTranslatingExpressionVisitor, which remaps aggregate lambdas onto the grouping element itself.
    internal Expression ExpandSharedTypeEntities(
        SelectExpression selectExpression,
        Expression lambdaBody,
        bool allowOwnerJoin = true)
        => _sharedTypeEntityExpandingExpressionVisitor.Expand(selectExpression, lambdaBody, allowOwnerJoin);

    private sealed class IncludePruner : ExpressionVisitor
    {
        protected override Expression VisitExtension(Expression node)
            => node switch
            {
                IncludeExpression i => Visit(i.EntityExpression),
                _ => base.VisitExtension(node)
            };
    }

    private sealed class SharedTypeEntityExpandingExpressionVisitor(
        RelationalQueryableMethodTranslatingExpressionVisitor queryableTranslator)
        : ExpressionVisitor
    {
        private readonly SqlAliasManager _sqlAliasManager = queryableTranslator._sqlAliasManager;
        private SelectExpression _selectExpression = null!;
        private bool _bindComplexProperties;
        private bool _allowOwnerJoin = true;

        public Expression Expand(SelectExpression selectExpression, Expression lambdaBody, bool allowOwnerJoin = true)
        {
            // Expansion can re-enter SQL translation, which can re-enter expansion for a different SelectExpression.
            var (parentSelect, parentAllowOwnerJoin, parentBindComplex) =
                (_selectExpression, _allowOwnerJoin, _bindComplexProperties);
            (_selectExpression, _allowOwnerJoin, _bindComplexProperties) = (selectExpression, allowOwnerJoin, false);

            try
            {
                return Visit(lambdaBody);
            }
            finally
            {
                (_selectExpression, _allowOwnerJoin, _bindComplexProperties) =
                    (parentSelect, parentAllowOwnerJoin, parentBindComplex);
            }
        }

        protected override Expression VisitMember(MemberExpression node)
        {
            var innerExpression = Visit(node.Expression);

            return TryExpand(innerExpression, MemberIdentity.Create(node.Member))
                ?? TryBindPropertyAccess(innerExpression, node.Member.Name)
                ?? node.Update(innerExpression);
        }

        protected override Expression VisitMethodCall(MethodCallExpression node)
        {
            if (node.TryGetEFPropertyArguments(out var source, out var navigationName))
            {
                source = Visit(source);

                return TryExpand(source, MemberIdentity.Create(navigationName))
                    ?? TryBindPropertyAccess(source, navigationName)
                    ?? node.Update(null!, [source, node.Arguments[1]]);
            }

            // The following is a hack.
            // In preprocessing, SubqueryMemberPushdownExpressionVisitor rewrites ElementAt(0).Int to Select(s => s.Int).ElementAt(0),
            // as that's apparently needed for NavigationExpandingExpressionVisitor to work correctly;
            // see https://github.com/dotnet/efcore/issues/30386#issuecomment-1452643142 for more context.
            // Here, we pattern match the resulting Select(s => s.Int).ElementAt(0) over JsonQueryExpression to properly identify the
            // indexing operation and translate it.
            // Note that this happens for both owned and complex JSON-mapped types.
            if (node.Method.IsGenericMethod
                && (node.Method.GetGenericMethodDefinition() == QueryableMethods.ElementAt
                    || node.Method.GetGenericMethodDefinition() == QueryableMethods.ElementAtOrDefault))
            {
                source = node.Arguments[0];
                var selectMethodCallExpression = default(MethodCallExpression);

                if (source is MethodCallExpression { Method.IsGenericMethod: true } sourceMethodCall
                    && sourceMethodCall.Method.GetGenericMethodDefinition() == QueryableMethods.Select)
                {
                    selectMethodCallExpression = sourceMethodCall;
                    source = sourceMethodCall.Arguments[0];
                }

                var asQueryableMethodCallExpression = default(MethodCallExpression);
                if (source is MethodCallExpression { Method.IsGenericMethod: true } maybeAsQueryableMethodCall
                    && maybeAsQueryableMethodCall.Method.GetGenericMethodDefinition() == QueryableMethods.AsQueryable)
                {
                    asQueryableMethodCallExpression = maybeAsQueryableMethodCall;
                    source = maybeAsQueryableMethodCall.Arguments[0];
                }

                // This special visitor normally only handles owned access, and not complex properties; all complex property access
                // is handled in RelationalSqlTranslatingExpressionVisitor as usual.
                // However, indexing over complex JSON-mapped collection is mangled in preprocessing just like it is for owned
                // entities (see comment above). So we very specifically handle complex properties as part of the pattern matching
                // hack here, to make sure indexing works properly.
                // #36335 tracks removing the preprocessing mangling, at which point this should no longer be needed
                var parentBindComplexProperties = _bindComplexProperties;
                _bindComplexProperties = true;
                source = Visit(source);
                _bindComplexProperties = parentBindComplexProperties;

                if (source is JsonQueryExpression jsonQueryExpression)
                {
                    var collectionIndexExpression = queryableTranslator._sqlTranslator.Translate(node.Arguments[1]);
                    if (collectionIndexExpression == null)
                    {
                        // before we return from failed translation
                        // we need to bring back methods we may have trimmed above (AsQueryable/Select)
                        // we translate what we can (source) and rest is the original tree
                        // so that sql translation can fail later (as the tree will be in unexpected shape)
                        return PrepareFailedTranslationResult(
                            source,
                            asQueryableMethodCallExpression,
                            selectMethodCallExpression,
                            node);
                    }

                    var newJsonQuery = jsonQueryExpression.BindCollectionElement(collectionIndexExpression);

                    var entityShaper = new RelationalStructuralTypeShaperExpression(
                        jsonQueryExpression.StructuralType,
                        newJsonQuery,
                        nullable: true);

                    if (selectMethodCallExpression == null)
                    {
                        return entityShaper;
                    }

                    var selectorLambda = selectMethodCallExpression.Arguments[1].UnwrapLambdaFromQuote();

                    // short circuit what we know is wrong without a closer look
                    if (selectorLambda.Body is NewExpression or MemberInitExpression)
                    {
                        return PrepareFailedTranslationResult(
                            source,
                            asQueryableMethodCallExpression,
                            selectMethodCallExpression,
                            node);
                    }

                    var replaced = ReplacingExpressionVisitor.Replace(selectorLambda.Parameters[0], entityShaper, selectorLambda.Body);
                    var result = Visit(replaced);

                    return IsValidSelectorForJsonArrayElementAccess(result, newJsonQuery)
                        ? result
                        : PrepareFailedTranslationResult(
                            source,
                            asQueryableMethodCallExpression,
                            selectMethodCallExpression,
                            node);
                }
            }

            return base.VisitMethodCall(node);

            static Expression PrepareFailedTranslationResult(
                Expression source,
                MethodCallExpression? asQueryable,
                MethodCallExpression? select,
                MethodCallExpression elementAt)
            {
                var result = source;
                if (asQueryable != null)
                {
                    result = asQueryable.Update(null, [result]);
                }

                if (select != null)
                {
                    result = select.Update(null, [result, select.Arguments[1]]);
                }

                return elementAt.Update(null, [result, elementAt.Arguments[1]]);
            }

            static bool IsValidSelectorForJsonArrayElementAccess(Expression expression, JsonQueryExpression baselineJsonQuery)
            {
                switch (expression)
                {
                    // JSON_QUERY($[0]).Property
                    case MemberExpression
                    {
                        Expression: RelationalStructuralTypeShaperExpression { ValueBufferExpression: JsonQueryExpression memberJqe }
                    }
                        when JsonQueryExpressionIsRootedIn(memberJqe, baselineJsonQuery):
                    {
                        return true;
                    }

                    // MCNE(JSON_QUERY($[0].Collection))
                    // MCNE(JSON_QUERY($[0].Collection).AsQueryable())
                    // MCNE(JSON_QUERY($[0].Collection).Select(xx => xx.Includes())
                    // MCNE(JSON_QUERY($[0].Collection).AsQueryable().Select(xx => xx.Includes())
                    case MaterializeCollectionNavigationExpression { Subquery: var subquery }:
                    {
                        if (subquery is MethodCallExpression { Method.IsGenericMethod: true } selectMethodCall
                            && selectMethodCall.Method.GetGenericMethodDefinition() == QueryableMethods.Select
                            && selectMethodCall.Arguments[1].UnwrapLambdaFromQuote() is { } selectorLambda
                            && StripIncludes(selectorLambda.Body) == selectorLambda.Parameters[0])
                        {
                            subquery = selectMethodCall.Arguments[0];
                        }

                        if (subquery is MethodCallExpression { Method.IsGenericMethod: true } asQueryableMethodCall
                            && asQueryableMethodCall.Method.GetGenericMethodDefinition() == QueryableMethods.AsQueryable)
                        {
                            subquery = asQueryableMethodCall.Arguments[0];
                        }

                        if (subquery is JsonQueryExpression subqueryJqe
                            && JsonQueryExpressionIsRootedIn(subqueryJqe, baselineJsonQuery))
                        {
                            return true;
                        }

                        goto default;
                    }

                    default:
                        // JSON_QUERY($[0]).Includes()
                        // JSON_QUERY($[0].Reference).Includes()
                        // JSON_QUERY($[0])
                        // JSON_QUERY($[0].Reference)
                        expression = StripIncludes(expression);
                        return expression is RelationalStructuralTypeShaperExpression { ValueBufferExpression: JsonQueryExpression reseJqe }
                            && JsonQueryExpressionIsRootedIn(reseJqe, baselineJsonQuery);
                }
            }

            static bool JsonQueryExpressionIsRootedIn(JsonQueryExpression expressionToTest, JsonQueryExpression root)
                => expressionToTest.JsonColumn == root.JsonColumn
                    && expressionToTest.Path.Count >= root.Path.Count
                    && expressionToTest.Path.Take(root.Path.Count).SequenceEqual(root.Path);

            static Expression StripIncludes(Expression expression)
            {
                var current = expression;
                while (current is IncludeExpression includeExpression)
                {
                    current = includeExpression.EntityExpression;
                }

                return current;
            }
        }

        protected override Expression VisitExtension(Expression node)
            => node is StructuralTypeShaperExpression or ShapedQueryExpression or GroupByShaperExpression
                ? node
                : base.VisitExtension(node);

        private Expression? TryExpand(Expression? source, MemberIdentity member)
        {
            source = source.UnwrapTypeConversion(out var convertedType);
            if (source is not StructuralTypeShaperExpression shaper)
            {
                return null;
            }

            if (shaper.StructuralType is not IEntityType entityType)
            {
                return null;
            }

            if (convertedType != null)
            {
                var convertedEntityType = entityType.GetRootType().GetDerivedTypesInclusive()
                    .FirstOrDefault(et => et.ClrType == convertedType);

                if (convertedEntityType == null)
                {
                    return null;
                }

                entityType = convertedEntityType;
            }

            var navigation = member.MemberInfo != null
                ? entityType.FindNavigation(member.MemberInfo)
                : entityType.FindNavigation(member.Name!);

            return navigation is { TargetEntityType: var targetEntityType }
                && targetEntityType.IsOwned()
                    ? ExpandOwnedNavigation(navigation)
                    : null;

            Expression? ExpandOwnedNavigation(INavigation navigation)
            {
                var targetEntityType = navigation.TargetEntityType;

                if (TryGetJsonQueryExpression(shaper, out var jsonQueryExpression))
                {
                    var newJsonQueryExpression = jsonQueryExpression.BindStructuralProperty(navigation);

                    Debug.Assert(!navigation.IsOnDependent, "JSON navigations should always be from principal do dependent");

                    return navigation.IsCollection
                        ? newJsonQueryExpression
                        : new RelationalStructuralTypeShaperExpression(
                            navigation.TargetEntityType,
                            newJsonQueryExpression,
                            nullable: shaper.IsNullable || !navigation.ForeignKey.IsRequiredDependent);
                }

                var entityProjectionExpression = GetEntityProjectionExpression(shaper);
                var foreignKey = navigation.ForeignKey;

                if (targetEntityType.IsMappedToJson())
                {
                    var innerShaper = entityProjectionExpression.BindNavigation(navigation)!;

                    return navigation.IsCollection
                        ? (JsonQueryExpression)innerShaper.ValueBufferExpression
                        : innerShaper;
                }

                if (navigation.IsCollection)
                {
                    // just need any column - we use it only to extract the table it originated from
                    var sourceColumn = entityProjectionExpression
                        .BindProperty(
                            navigation.IsOnDependent
                                ? foreignKey.Properties[0]
                                : foreignKey.PrincipalKey.Properties[0]);

                    var sourceTable = FindRootTableExpressionForColumn(_selectExpression, sourceColumn);
                    var innerSelectExpression = queryableTranslator.CreateSelect(targetEntityType);
                    innerSelectExpression = (SelectExpression)new AnnotationApplyingExpressionVisitor(sourceTable.GetAnnotations().ToList())
                        .Visit(innerSelectExpression);

                    var innerShapedQuery = CreateShapedQueryExpression(targetEntityType, innerSelectExpression);

                    var makeNullable = foreignKey.PrincipalKey.Properties
                        .Concat(foreignKey.Properties)
                        .Select(p => p.ClrType)
                        .Any(t => t.IsNullableType());

                    var innerSequenceType = innerShapedQuery.Type.GetSequenceType();
                    var correlationPredicateParameter = Expression.Parameter(innerSequenceType);

                    var outerKey = shaper.CreateKeyValuesExpression(
                        navigation.IsOnDependent
                            ? foreignKey.Properties
                            : foreignKey.PrincipalKey.Properties,
                        makeNullable);
                    var innerKey = correlationPredicateParameter.CreateKeyValuesExpression(
                        navigation.IsOnDependent
                            ? foreignKey.PrincipalKey.Properties
                            : foreignKey.Properties,
                        makeNullable);

                    var keyComparison = Infrastructure.ExpressionExtensions.CreateEqualsExpression(outerKey, innerKey);

                    var predicate = makeNullable
                        ? Expression.AndAlso(
                            outerKey is NewArrayExpression newArrayExpression
                                ? newArrayExpression.Expressions
                                    .Select(e =>
                                    {
                                        var left = (e as UnaryExpression)?.Operand ?? e;

                                        return Expression.NotEqual(left, Expression.Constant(null, left.Type));
                                    })
                                    .Aggregate(Expression.AndAlso)
                                : Expression.NotEqual(outerKey, Expression.Constant(null, outerKey.Type)),
                            keyComparison)
                        : keyComparison;

                    var correlationPredicate = Expression.Lambda(predicate, correlationPredicateParameter);

                    return Expression.Call(
                        QueryableMethods.Where.MakeGenericMethod(innerSequenceType),
                        innerShapedQuery,
                        Expression.Quote(correlationPredicate));
                }

                return entityProjectionExpression.BindNavigation(navigation)
                    ?? _selectExpression.GenerateOwnedReferenceEntityProjectionExpression(
                        entityProjectionExpression, navigation, queryableTranslator._sqlExpressionFactory, _sqlAliasManager,
                        _allowOwnerJoin);
            }

            static TableExpressionBase FindRootTableExpressionForColumn(SelectExpression select, ColumnExpression column)
            {
                var table = select.GetTable(column).UnwrapJoin();

                if (table is SetOperationBase setOperationBase)
                {
                    table = setOperationBase.Source1;
                }

                if (table is SelectExpression innerSelect)
                {
                    var matchingProjection = (ColumnExpression)innerSelect.Projection.Single(p => p.Alias == column.Name).Expression;

                    return FindRootTableExpressionForColumn(innerSelect, matchingProjection);
                }

                return table;
            }
        }

        private Expression? TryBindPropertyAccess(Expression? source, string memberName)
        {
            while (source is IncludeExpression includeExpression)
            {
                source = includeExpression.EntityExpression;
            }

            source = source.UnwrapTypeConversion(out var convertedType);

            var type = source switch
            {
                StructuralTypeShaperExpression shaper => shaper.StructuralType,
                JsonQueryExpression jsonQuery => jsonQuery.StructuralType,
                _ => null
            };

            if (type is null)
            {
                return null;
            }

            if (convertedType != null)
            {
                Check.DebugAssert(
                    type is IEntityType,
                    "A type conversion was unwrapped over a complex type, which does not (yet) support inheritance");

                type = ((IEntityType)type).GetRootType().GetDerivedTypesInclusive()
                    .FirstOrDefault(et => et.ClrType == convertedType);

                if (type == null)
                {
                    return null;
                }
            }

            var property = type.FindProperty(memberName);
            if (property?.IsPrimitiveCollection is true)
            {
                return source!.CreateEFPropertyExpression(property);
            }

            // See comments on indexing-related hacks in VisitMethodCall above
            if (_bindComplexProperties && type.FindComplexProperty(memberName) is IComplexProperty complexProperty)
            {
                Expression? translatedExpression;

                if (source is JsonQueryExpression jsonSource)
                {
                    translatedExpression = jsonSource.BindStructuralProperty(complexProperty);
                }
                else if (!queryableTranslator._sqlTranslator.TryBindMember(
                             queryableTranslator._sqlTranslator.Visit(source), MemberIdentity.Create(memberName),
                             out translatedExpression, out _))
                {
                    return null;
                }

                // Hack: when returning a StructuralTypeShaperExpression, _sqlTranslator returns it wrapped by a
                // StructuralTypeReferenceExpression, which is supposed to be a private wrapper only within the SQL translator.
                // Call TranslateProjection to unwrap it (need to look into getting rid StructuralTypeReferenceExpression altogether).
                if (translatedExpression is not JsonQueryExpression and not CollectionResultExpression)
                {
                    if (queryableTranslator._sqlTranslator.TranslateProjection(translatedExpression) is { } unwrappedTarget)
                    {
                        translatedExpression = unwrappedTarget;
                    }
                    else
                    {
                        return null;
                    }
                }

                return complexProperty switch
                {
                    { IsCollection: false } when translatedExpression is StructuralTypeShaperExpression
                    {
                        ValueBufferExpression: JsonQueryExpression jsonQuery
                    }
                        => jsonQuery,
                    { IsCollection: true } when translatedExpression is CollectionResultExpression
                    {
                        QueryExpression: JsonQueryExpression jsonQuery
                    }
                        => jsonQuery,
                    { IsCollection: true } when translatedExpression is JsonQueryExpression jsonQuery
                        => jsonQuery,
                    _ => null
                };
            }

            return null;
        }

        private sealed class AnnotationApplyingExpressionVisitor(IReadOnlyList<IAnnotation> annotations) : ExpressionVisitor
        {
            [return: NotNullIfNotNull(nameof(node))]
            public override Expression? Visit(Expression? node)
            {
                if (node is TableExpression te)
                {
                    TableExpressionBase ownedTable = te;
                    foreach (var annotation in annotations)
                    {
                        ownedTable = ownedTable.AddAnnotation(annotation.Name, annotation.Value);
                    }

                    return ownedTable;
                }

                return base.Visit(node);
            }
        }

        private bool TryGetJsonQueryExpression(
            StructuralTypeShaperExpression shaper,
            [NotNullWhen(true)] out JsonQueryExpression? jsonQueryExpression)
        {
            switch (shaper.ValueBufferExpression)
            {
                case ProjectionBindingExpression projectionBindingExpression:
                    jsonQueryExpression = _selectExpression.GetProjection(projectionBindingExpression) as JsonQueryExpression;
                    return jsonQueryExpression != null;

                case JsonQueryExpression jqe:
                    jsonQueryExpression = jqe;
                    return true;

                default:
                    jsonQueryExpression = null;
                    return false;
            }
        }

        private StructuralTypeProjectionExpression GetEntityProjectionExpression(StructuralTypeShaperExpression shaper)
            => shaper.ValueBufferExpression switch
            {
                ProjectionBindingExpression projectionBindingExpression
                    => (StructuralTypeProjectionExpression)_selectExpression.GetProjection(projectionBindingExpression),
                StructuralTypeProjectionExpression typeProjection => typeProjection,
                _ => throw new InvalidOperationException()
            };
    }

    private ShapedQueryExpression TranslateTwoParameterSelector(ShapedQueryExpression source, LambdaExpression resultSelector)
    {
        var transparentIdentifierType = source.ShaperExpression.Type;
        var transparentIdentifierParameter = Expression.Parameter(transparentIdentifierType);

        Expression original1 = resultSelector.Parameters[0];
        var replacement1 = AccessField(transparentIdentifierType, transparentIdentifierParameter, "Outer");
        Expression original2 = resultSelector.Parameters[1];
        var replacement2 = AccessField(transparentIdentifierType, transparentIdentifierParameter, "Inner");
        var newResultSelector = Expression.Lambda(
            new ReplacingExpressionVisitor(
                    [original1, original2], [replacement1, replacement2])
                .Visit(resultSelector.Body),
            transparentIdentifierParameter);

        return TranslateSelect(source, newResultSelector);
    }

    private static Expression AccessField(
        Type transparentIdentifierType,
        Expression targetExpression,
        string fieldName)
        => Expression.Field(targetExpression, transparentIdentifierType.GetTypeInfo().GetDeclaredField(fieldName)!);

    private static Expression MatchShaperNullabilityForSetOperation(Expression shaper1, Expression shaper2, bool makeNullable)
    {
        switch (shaper1)
        {
            case StructuralTypeShaperExpression entityShaperExpression1
                when shaper2 is StructuralTypeShaperExpression entityShaperExpression2:
                return entityShaperExpression1.IsNullable != entityShaperExpression2.IsNullable
                    ? entityShaperExpression1.MakeNullable(makeNullable)
                    : entityShaperExpression1;

            case NewExpression newExpression1
                when shaper2 is NewExpression newExpression2:
                var newArguments = new Expression[newExpression1.Arguments.Count];
                for (var i = 0; i < newArguments.Length; i++)
                {
                    newArguments[i] = MatchShaperNullabilityForSetOperation(
                        newExpression1.Arguments[i], newExpression2.Arguments[i], makeNullable);
                }

                return newExpression1.Update(newArguments);

            case MemberInitExpression memberInitExpression1
                when shaper2 is MemberInitExpression memberInitExpression2:
                var newExpression = (NewExpression)MatchShaperNullabilityForSetOperation(
                    memberInitExpression1.NewExpression, memberInitExpression2.NewExpression, makeNullable);

                // The operands can initialize the members in different orders, so each member is paired with the other operand's
                // assignment to the same member rather than the one in the same position.
                var memberBindings = new MemberBinding[memberInitExpression1.Bindings.Count];
                for (var i = 0; i < memberBindings.Length; i++)
                {
                    var memberAssignment = memberInitExpression1.Bindings[i] as MemberAssignment;
                    Check.DebugAssert(memberAssignment != null, "Only member assignment bindings are supported");

                    memberBindings[i] = memberInitExpression2.Bindings.FirstOrDefault(b => b.Member.IsSameAs(memberAssignment.Member))
                        is MemberAssignment memberAssignment2
                            ? memberAssignment.Update(
                                MatchShaperNullabilityForSetOperation(memberAssignment.Expression, memberAssignment2.Expression, makeNullable))
                            : memberAssignment;
                }

                return memberInitExpression1.Update(newExpression, memberBindings);

            default:
                return shaper1;
        }
    }

    private ShapedQueryExpression? TranslateAggregateWithPredicate(
        ShapedQueryExpression source,
        LambdaExpression? predicate,
        MethodInfo predicateLessMethodInfo,
        bool liftOrderings)
    {
        if (predicate != null)
        {
            var translatedSource = TranslateWhere(source, predicate);
            if (translatedSource == null)
            {
                return null;
            }

            source = translatedSource;
        }

        var selectExpression = (SelectExpression)source.QueryExpression;
        if (!selectExpression.IsDistinct)
        {
            selectExpression.ReplaceProjection([]);
        }

        selectExpression.PrepareForAggregate(liftOrderings);
        var selector = _sqlExpressionFactory.Fragment("*");
        var methodCall = Expression.Call(
            predicateLessMethodInfo.MakeGenericMethod(selector.Type),
            Expression.Call(
                QueryableMethods.AsQueryable.MakeGenericMethod(selector.Type), new EnumerableExpression(selector)));
        var translation = TranslateExpression(methodCall);
        if (translation == null)
        {
            return null;
        }

        var projectionMapping = new Dictionary<ProjectionMember, Expression> { { new ProjectionMember(), translation } };

        selectExpression.ClearOrdering();
        selectExpression.ReplaceProjection(projectionMapping);
        var resultType = predicateLessMethodInfo.ReturnType;

        return source.UpdateShaperExpression(
            Expression.Convert(
                new ProjectionBindingExpression(source.QueryExpression, new ProjectionMember(), resultType.MakeNullable()),
                resultType));
    }

    private ShapedQueryExpression? TranslateAggregateWithSelector(
        ShapedQueryExpression source,
        LambdaExpression? selectorLambda,
        Func<Type, MethodInfo> methodGenerator,
        Type resultType)
    {
        var selectExpression = (SelectExpression)source.QueryExpression;
        selectExpression.PrepareForAggregate();

        Expression? selector = null;
        if (selectorLambda == null
            || selectorLambda.Body == selectorLambda.Parameters[0])
        {
            var shaperExpression = source.ShaperExpression;
            if (shaperExpression is UnaryExpression { NodeType: ExpressionType.Convert } unaryExpression)
            {
                shaperExpression = unaryExpression.Operand;
            }

            if (shaperExpression is ProjectionBindingExpression projectionBindingExpression)
            {
                selector = selectExpression.GetProjection(projectionBindingExpression);
            }
        }
        else
        {
            selector = RemapLambdaBody(source, selectorLambda);
        }

        if (selector == null
            || TranslateExpressionInScope(selector, selectExpression) is not { } translatedSelector)
        {
            return null;
        }

        // SQL evaluates an aggregate in the innermost query whose columns its argument references, so over a selector naming only
        // columns of enclosing queries - Sum(e => outer.Value), or the fallback for a grouping aggregate that couldn't be folded -
        // the aggregate would be computed by an enclosing query rather than over this one's rows (#27130). Projecting the selector
        // out of a subquery first gives the aggregate a column of this query to be evaluated over.
        if (RelationalSqlTranslatingExpressionVisitor.ReferencesOnlyOuterColumns(translatedSelector, selectExpression))
        {
            selectExpression.ReplaceProjection(
                new Dictionary<ProjectionMember, Expression> { { new ProjectionMember(), translatedSelector } });
            selectExpression.PushdownIntoSubquery();
            translatedSelector = (SqlExpression)selectExpression.GetProjection(
                new ProjectionBindingExpression(selectExpression, new ProjectionMember(), translatedSelector.Type));
        }

        var methodCall = Expression.Call(
            methodGenerator(translatedSelector.Type),
            Expression.Call(
                QueryableMethods.AsQueryable.MakeGenericMethod(translatedSelector.Type), new EnumerableExpression(translatedSelector)));
        var translation = _sqlTranslator.Translate(methodCall);
        if (translation == null)
        {
            return null;
        }

        selectExpression.ReplaceProjection(
            new Dictionary<ProjectionMember, Expression> { { new ProjectionMember(), translation } });

        selectExpression.ClearOrdering();

        // Sum case. Projection is always non-null. We read nullable value.
        Expression shaper = new ProjectionBindingExpression(
            source.QueryExpression, new ProjectionMember(), translation.Type.MakeNullable());

        if (resultType != shaper.Type)
        {
            shaper = Expression.Convert(shaper, resultType);
        }

        return source.UpdateShaperExpression(shaper);
    }

    private bool TryGetProjection(ShapedQueryExpression shapedQueryExpression, [NotNullWhen(true)] out SqlExpression? projection)
    {
        var shaperExpression = shapedQueryExpression.ShaperExpression;
        // No need to check ConvertChecked since this is convert node which we may have added during projection
        if (shaperExpression is UnaryExpression { NodeType: ExpressionType.Convert } unaryExpression
            && unaryExpression.Operand.Type.IsNullableType()
            && unaryExpression.Operand.Type.UnwrapNullableType() == unaryExpression.Type)
        {
            shaperExpression = unaryExpression.Operand;
        }

        if (shapedQueryExpression.QueryExpression is SelectExpression selectExpression
            && shaperExpression is ProjectionBindingExpression projectionBindingExpression
            && selectExpression.GetProjection(projectionBindingExpression) is SqlExpression sqlExpression)
        {
            projection = sqlExpression;
            return true;
        }

        projection = null;
        return false;
    }

    private bool TryExtractBareInlineCollectionValues(ShapedQueryExpression shapedQuery, [NotNullWhen(true)] out SqlExpression[]? values)
        => TryExtractBareInlineCollectionValues(shapedQuery, out values, out _);

    private bool TryExtractBareInlineCollectionValues(
        ShapedQueryExpression shapedQuery,
        out SqlExpression[]? values,
        out SqlParameterExpression? valuesParameter)
    {
        if (TryGetProjection(shapedQuery, out var projection)
            && shapedQuery.QueryExpression is SelectExpression
            {
                Tables:
                [
                    ValuesExpression { ColumnNames: [ValuesOrderingColumnName, ValuesValueColumnName] } valuesExpression
                ],
                Predicate: null,
                GroupBy: [],
                Having: null,
                IsDistinct: false,
                Limit: null,
                Offset: null,
                // Note that we assume ordering doesn't matter (Contains/Min/Max)
            }
            // Make sure that the source projects the column from the ValuesExpression directly, i.e. no projection out with some expression
            && projection is ColumnExpression { TableAlias: var tableAlias }
            && tableAlias == valuesExpression.Alias)
        {
            switch (valuesExpression)
            {
                case { RowValues: not null }:
                    values = new SqlExpression[valuesExpression.RowValues.Count];

                    for (var i = 0; i < values.Length; i++)
                    {
                        // Skip the first value (_ord) - this function assumes ordering doesn't matter
                        values[i] = valuesExpression.RowValues[i].Values[1];
                    }

                    valuesParameter = null;
                    return true;

                case { ValuesParameter: not null }:
                    valuesParameter = valuesExpression.ValuesParameter;
                    values = null;
                    return true;
            }
        }

        values = null;
        valuesParameter = null;
        return false;
    }

    private ShapedQueryExpression CreateShapedQueryExpressionForValuesExpression(
        ValuesExpression valuesExpression,
        string tableAlias,
        Type elementType,
        RelationalTypeMapping? inferredTypeMapping,
        bool encounteredNull)
    {
        // Note: we leave the element type mapping null, to allow it to get inferred based on queryable operators composed on top.
        var valueColumn = new ColumnExpression(
            ValuesValueColumnName,
            tableAlias,
            elementType.UnwrapNullableType(),
            typeMapping: inferredTypeMapping,
            nullable: encounteredNull);
        var orderingColumn = new ColumnExpression(
            ValuesOrderingColumnName,
            tableAlias,
            typeof(int),
            typeMapping: _typeMappingSource.FindMapping(typeof(int), RelationalDependencies.Model),
            nullable: false);

        var selectExpression = new SelectExpression(
            [valuesExpression],
            valueColumn,
            identifier: [(orderingColumn, orderingColumn.TypeMapping!.Comparer)],
            _sqlAliasManager);

        selectExpression.AppendOrdering(new OrderingExpression(orderingColumn, ascending: true));

        Expression shaperExpression = new ProjectionBindingExpression(
            selectExpression, new ProjectionMember(), encounteredNull ? elementType.MakeNullable() : elementType);

        if (elementType != shaperExpression.Type)
        {
            Check.DebugAssert(
                elementType.MakeNullable() == shaperExpression.Type,
                "expression.Type must be nullable of targetType");

            shaperExpression = Expression.Convert(shaperExpression, elementType);
        }

        return new ShapedQueryExpression(selectExpression, shaperExpression);
    }

    private static IQueryable<TSource?> FakeDefaultIfEmpty<TSource>(IQueryable<TSource> source)
        => throw new UnreachableException();

    private static readonly Lazy<MethodInfo> _fakeDefaultIfEmptyMethodInfo = new(()
        => typeof(RelationalQueryableMethodTranslatingExpressionVisitor)
            .GetMethod(nameof(FakeDefaultIfEmpty), BindingFlags.NonPublic | BindingFlags.Static)!);

    /// <summary>
    ///     Determines whether a join is guaranteed to match at most one inner row per outer row (a "to-one" join).
    ///     This is detected by checking whether the inner key selector's properties form a primary/alternate key
    ///     or are covered by a unique index on the inner entity type.
    /// </summary>
    private static bool IsToOneJoin(ShapedQueryExpression inner, LambdaExpression innerKeySelector)
    {
        if (inner.ShaperExpression is not StructuralTypeShaperExpression { StructuralType: IEntityType entityType })
        {
            return false;
        }

        var keyProperties = ExtractKeyProperties(entityType, innerKeySelector);
        if (keyProperties is null)
        {
            return false;
        }

        // Check if the inner key properties form a primary or alternate key.
        if (entityType.FindKey(keyProperties) is not null)
        {
            return true;
        }

        // Check if the inner key properties are covered by a unique index (e.g. unique FK in a 1:1 relationship).
        foreach (var index in entityType.GetIndexes())
        {
            if (index.IsUnique
                && index.Properties.Count == keyProperties.Count
                && index.Properties.OfType<IProperty>().SequenceEqual(keyProperties))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     Extracts the <see cref="IProperty" /> instances referenced by the inner key selector lambda.
    ///     Returns <see langword="null" /> if properties cannot be determined.
    /// </summary>
    private static IReadOnlyList<IReadOnlyProperty>? ExtractKeyProperties(
        IEntityType entityType,
        LambdaExpression innerKeySelector)
    {
        switch (innerKeySelector.Body.UnwrapTypeConversion(out _))
        {
            // Composite key: new[] { Convert(EF.Property<T>(...)), ... }
            case NewArrayExpression { NodeType: ExpressionType.NewArrayInit } newArray:
            {
                var properties = new IReadOnlyProperty[newArray.Expressions.Count];
                for (var i = 0; i < newArray.Expressions.Count; i++)
                {
                    var property = ExtractSingleKeyProperty(entityType, newArray.Expressions[i].UnwrapTypeConversion(out _));
                    if (property is null)
                    {
                        return null;
                    }

                    properties[i] = property;
                }

                return properties;
            }

            // Single key
            case var e when ExtractSingleKeyProperty(entityType, e) is IProperty singleProperty:
                return [singleProperty];

            default:
                return null;
        }

        static IReadOnlyProperty? ExtractSingleKeyProperty(IEntityType entityType, Expression expression)
        {
            expression = expression.UnwrapTypeConversion(out _);

            return Infrastructure.ExpressionExtensions.IsMemberAccess(expression, entityType.Model, out _, out var memberIdentity)
                && memberIdentity.Name is not null
                    ? entityType.FindProperty(memberIdentity.Name)
                    : null;
        }
    }
}
