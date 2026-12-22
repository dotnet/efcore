// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace Microsoft.EntityFrameworkCore.Query.Internal;

// Computes the aggregates of a grouped query in a subquery when a query nested in it uses one of them where databases don't allow an
// aggregate:
//
//     SELECT o.Key, EXISTS (SELECT 1 FROM c WHERE c.X > MAX(o.Y)) FROM o GROUP BY o.Key
//
// SQL evaluates MAX(o.Y) over the groups of the outer query, since it references only that query's columns. But SQLite doesn't allow it
// in the WHERE of the nested query, and SQL Server doesn't allow it inside another aggregate there. The nested query gets a plain
// column to reference instead:
//
//     SELECT o0.Key, EXISTS (SELECT 1 FROM c WHERE c.X > o0.c) FROM (SELECT o.Key, MAX(o.Y) AS c FROM o GROUP BY o.Key) AS o0
//
// An aggregate in the projection of a nested query, outside any other aggregate, is allowed and left alone.
//
// Runs after GroupingAggregateFoldingExpressionVisitor, once every aggregate is in its final place, and before alias postprocessing,
// while table aliases are still unique across the whole tree.
internal sealed class GroupingAggregatePushdownExpressionVisitor(SqlAliasManager sqlAliasManager) : ExpressionVisitor
{
    public Expression Process(Expression expression)
    {
        var processed = Visit(expression);
        new UnresolvedAggregateVerifyingExpressionVisitor().Visit(processed);

        return processed;
    }

    protected override Expression VisitExtension(Expression node)
    {
        switch (node)
        {
            case ShapedQueryExpression shapedQueryExpression:
                return shapedQueryExpression.Update(
                    Visit(shapedQueryExpression.QueryExpression), Visit(shapedQueryExpression.ShaperExpression));

            case SelectExpression { IsMutable: false } select:
            {
                var visitedSelect = (SelectExpression)base.VisitExtension(select);

                return visitedSelect.GroupBy.Count > 0 && RestrictedAggregateFinder.Find(visitedSelect)
                    ? Pushdown(visitedSelect)
                    : visitedSelect;
            }

            default:
                return base.VisitExtension(node);
        }
    }

    private SelectExpression Pushdown(SelectExpression select)
    {
        var subqueryAlias = sqlAliasManager.GenerateTableAlias(
            select.Tables is [{ } table] && table.UnwrapJoin().Alias is { } tableAlias ? tableAlias : "subquery");
        var lifter = new GroupLiftingExpressionVisitor(select, subqueryAlias);

        // A predicate over the groups stays in the subquery, unless it's the one with the nested query.
        var liftHaving = select.Having is not null && SubqueryFinder.ContainsSubquery(select.Having);
        var predicate = liftHaving ? (SqlExpression?)lifter.Visit(select.Having) : null;
        var projections = select.Projection.Select(p => (ProjectionExpression)lifter.Visit(p)).ToList();
        var orderings = select.Orderings.Select(o => (OrderingExpression)lifter.Visit(o)).ToList();

        // Whatever isn't a grouping key or a known aggregate can't be read from outside the grouped query, for instance an aggregate
        // function that isn't recognized as one. Leave the query as it was.
        if (References(predicate) || projections.Any(References) || orderings.Any(References))
        {
            return select;
        }

        var subquery = new SelectExpression(
            subqueryAlias, select.Tables, select.Predicate, select.GroupBy, liftHaving ? null : select.Having, lifter.Projections,
            distinct: false, orderings: [], offset: null, limit: null, sqlAliasManager);

        return select.Update(
            [subquery], predicate, groupBy: [], having: null, projections, orderings, select.Offset, select.Limit);

        bool References(Expression? expression)
            => expression is not null && ReferencesTableOf(expression, select);
    }

    private static bool ReferencesTableOf(Expression expression, SelectExpression select)
    {
        var aliases = RelationalSqlTranslatingExpressionVisitor.ReferencedTableAliasCollector.Collect(expression);

        return aliases.Count > 0 && select.Tables.Any(t => t.UnwrapJoin().Alias is { } alias && aliases.Contains(alias));
    }

    private static bool IsAggregate(Expression node)
        => GroupingAggregateFoldingExpressionVisitor.IsAggregate(node);

    // Tracks the queries nested in a grouped query, to tell which of them SQL evaluates an aggregate in: the innermost one whose columns
    // it references, or the one it's written in when it references none.
    private abstract class NestedQueryExpressionVisitor(SelectExpression groupedQuery) : ExpressionVisitor
    {
        private readonly HashSet<string> _nestedAliases = [];

        protected SelectExpression GroupedQuery { get; } = groupedQuery;
        protected int Depth { get; private set; }

        protected bool IsEvaluatedInGroupedQuery(Expression aggregate)
        {
            var aliases = RelationalSqlTranslatingExpressionVisitor.ReferencedTableAliasCollector.Collect(aggregate);

            return Depth == 0
                || !aliases.Overlaps(_nestedAliases)
                && GroupedQuery.Tables.Any(t => t.UnwrapJoin().Alias is { } alias && aliases.Contains(alias));
        }

        // An aggregate that also reads columns of a nested query can't be computed outside it, and SQL Server can't compute one over a
        // subquery. The latter doesn't matter where there's an aggregate naming no columns (COUNT(*)): it was read from a projection of
        // the grouped query, which computes it anyway.
        protected bool CanCompute(GroupingAggregateFallbackExpression aggregate)
            => aggregate.IsOwnedBy(GroupedQuery)
                && !RelationalSqlTranslatingExpressionVisitor.ReferencedTableAliasCollector.Collect(aggregate.FoldedAggregate)
                    .Overlaps(_nestedAliases)
                && (GroupingAggregateFoldingExpressionVisitor.ContainsAggregateWithoutColumns(aggregate.FoldedAggregate)
                    || !AggregateOverSubqueryFinder.Find(aggregate.FoldedAggregate));

        protected Expression VisitNestedQuery(SelectExpression select)
        {
            List<string> aliases = select.Tables.Select(t => t.UnwrapJoin().Alias).Where(a => a is not null).ToList()!;
            _nestedAliases.UnionWith(aliases);
            Depth++;
            var visited = VisitNestedQueryClauses(select);
            Depth--;
            _nestedAliases.ExceptWith(aliases);

            return visited;
        }

        protected virtual Expression VisitNestedQueryClauses(SelectExpression select)
            => base.VisitExtension(select);
    }

    // Finds an aggregate over the grouped query that a nested query uses in its WHERE, GROUP BY, joins or paging, or inside an aggregate
    // of its own.
    private sealed class RestrictedAggregateFinder(SelectExpression groupedQuery) : NestedQueryExpressionVisitor(groupedQuery)
    {
        private bool _restricted;
        private bool _inItem;
        private bool _inSubqueryOfIn;
        private bool _found;

        public static bool Find(SelectExpression groupedQuery)
        {
            var finder = new RestrictedAggregateFinder(groupedQuery);
            finder.VisitAll(groupedQuery.Projection, restricted: false);
            finder.Visit(groupedQuery.Having);
            finder.VisitAll(groupedQuery.Orderings, restricted: false);

            return finder._found;
        }

        [return: NotNullIfNotNull(nameof(node))]
        public override Expression? Visit(Expression? node)
            => _found ? node : base.Visit(node);

        protected override Expression VisitExtension(Expression node)
        {
            switch (node)
            {
                case SelectExpression select:
                {
                    var parentInItem = _inItem;
                    _inItem = false;
                    VisitNestedQuery(select);
                    _inItem = parentInItem;

                    return node;
                }

                // Only an aggregate the query using it can't evaluate is left unresolved at this point.
                case GroupingAggregateFallbackExpression aggregate when CanCompute(aggregate):
                    _found = true;
                    return node;

                // SqlNullabilityProcessor can rewrite this to EXISTS, with the item and the projection in the WHERE of the subquery.
                case InExpression { Subquery: { } subquery } inExpression:
                {
                    var parentInItem = _inItem;
                    _inItem = subquery.Projection is not [{ Expression: ColumnExpression { IsNullable: false } }];
                    Visit(inExpression.Item);
                    _inItem = parentInItem;
                    _inSubqueryOfIn = true;
                    Visit(subquery);

                    return node;
                }

#pragma warning disable EF9001 // Window function support is experimental
                case var _ when IsAggregate(node):
                case WindowFunctionExpression or RowNumberExpression:
#pragma warning restore EF9001
                {
                    if ((_inItem || (_restricted && Depth > 0))
                        && IsAggregate(node)
                        && IsEvaluatedInGroupedQuery(node))
                    {
                        _found = true;
                        return node;
                    }

                    var parentRestricted = _restricted;
                    _restricted = true;
                    base.VisitExtension(node);
                    _restricted = parentRestricted;

                    return node;
                }

                default:
                    return base.VisitExtension(node);
            }
        }

        protected override Expression VisitNestedQueryClauses(SelectExpression select)
        {
            var restrictedProjection = _inSubqueryOfIn;
            _inSubqueryOfIn = false;
            VisitAll(select.Tables, restricted: true);
            VisitAll([select.Predicate, select.Offset, select.Limit], restricted: true);
            VisitAll(select.GroupBy, restricted: true);
            VisitAll(select.Projection, restrictedProjection);
            VisitAll([select.Having], restricted: false);
            VisitAll(select.Orderings, restricted: false);

            return select;
        }

        private void VisitAll(IReadOnlyList<Expression?> expressions, bool restricted)
        {
            var parentRestricted = _restricted;
            _restricted = restricted;
            foreach (var expression in expressions)
            {
                Visit(expression);
            }

            _restricted = parentRestricted;
        }
    }

    // Replaces the grouping keys and aggregates of a grouped query, wherever they're read, with columns of the subquery computing them.
    private sealed class GroupLiftingExpressionVisitor(SelectExpression groupedQuery, string subqueryAlias)
        : NestedQueryExpressionVisitor(groupedQuery)
    {
        public List<ProjectionExpression> Projections { get; } = [];

        [return: NotNullIfNotNull(nameof(node))]
        public override Expression? Visit(Expression? node)
            => node switch
            {
                GroupingAggregateFallbackExpression aggregate when CanCompute(aggregate)
                    => Project(aggregate.FoldedAggregate),
                SqlExpression expression when IsAggregate(expression) && IsEvaluatedInGroupedQuery(expression)
                    => Project(expression),
                SqlExpression expression when GroupedQuery.GroupBy.Contains(expression) && ReferencesTableOf(expression, GroupedQuery)
                    => Project(expression),
                _ => base.Visit(node)
            };

        protected override Expression VisitExtension(Expression node)
            => node is SelectExpression select ? VisitNestedQuery(select) : base.VisitExtension(node);

        private ColumnExpression Project(SqlExpression expression)
        {
            var projection = Projections.FirstOrDefault(p => p.Expression.Equals(expression));
            if (projection is null)
            {
                var baseAlias = (expression as ColumnExpression)?.Name
                    ?? GroupedQuery.Projection.FirstOrDefault(p => p.Expression.Equals(expression))?.Alias;
                if (string.IsNullOrEmpty(baseAlias))
                {
                    baseAlias = "c";
                }

                var alias = baseAlias;
                for (var i = 0; Projections.Any(p => string.Equals(p.Alias, alias, StringComparison.OrdinalIgnoreCase)); i++)
                {
                    alias = baseAlias + i;
                }

                projection = new ProjectionExpression(expression, alias);
                Projections.Add(projection);
            }

            return new ColumnExpression(
                projection.Alias,
                subqueryAlias,
                (expression as ColumnExpression)?.Column,
                expression.Type.UnwrapNullableType(),
                expression.TypeMapping,
                expression switch
                {
                    ColumnExpression column => column.IsNullable,
                    AggregateFunctionExpression aggregate => aggregate.IsNullable,
                    SqlFunctionExpression function when IsAggregate(function) => function.IsNullable,
                    _ => true
                });
        }
    }

    private sealed class UnresolvedAggregateVerifyingExpressionVisitor : ExpressionVisitor
    {
        protected override Expression VisitExtension(Expression node)
            => node switch
            {
                ShapedQueryExpression shapedQueryExpression
                    => shapedQueryExpression.Update(
                        Visit(shapedQueryExpression.QueryExpression), Visit(shapedQueryExpression.ShaperExpression)),
                GroupingAggregateFallbackExpression aggregate
                    => throw new InvalidOperationException(CoreStrings.TranslationFailed(aggregate.AggregateCall.Print())),
                _ => base.VisitExtension(node)
            };
    }

    private sealed class AggregateOverSubqueryFinder : ExpressionVisitor
    {
        private bool _found;

        public static bool Find(Expression expression)
        {
            var finder = new AggregateOverSubqueryFinder();
            finder.Visit(expression);

            return finder._found;
        }

        [return: NotNullIfNotNull(nameof(node))]
        public override Expression? Visit(Expression? node)
        {
            if (_found || node is null or SelectExpression)
            {
                return node;
            }

            _found = IsAggregate(node) && SubqueryFinder.ContainsSubquery(node);

            return _found ? node : base.Visit(node);
        }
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
            _found |= node is SelectExpression;

            return _found ? node : base.Visit(node);
        }
    }
}
