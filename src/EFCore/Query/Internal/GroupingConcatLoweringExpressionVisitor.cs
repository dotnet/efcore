// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Query.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public class GroupingConcatLoweringExpressionVisitor : ExpressionVisitor
{
    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitMethodCall(MethodCallExpression node)
    {
        // Concatenated groupings can't be translated as such, but Select and Where distribute over Concat,
        // and each resulting branch is an ordinary GroupBy query.
        if (node.Method.IsGenericMethod
            && node.Method.GetGenericMethodDefinition() is var genericMethod
            && (genericMethod == QueryableMethods.Select || genericMethod == QueryableMethods.Where)
            && node.Method.GetGenericArguments()[0] is { IsGenericType: true } elementType
            && elementType.GetGenericTypeDefinition() == typeof(IGrouping<,>))
        {
            var source = Visit(node.Arguments[0]);
            var operation = Visit(node.Arguments[1]);
            source = TryExpandGroupingLevels(source) ?? source;

            return IsConcat(source)
                ? Distribute(source)
                : node.Update(null, [source, operation]);

            Expression Distribute(Expression operand)
                => IsConcat(operand)
                    ? Expression.Call(
                        QueryableMethods.Concat.MakeGenericMethod(node.Type.GetSequenceType()),
                        Distribute(((MethodCallExpression)operand).Arguments[0]),
                        Distribute(((MethodCallExpression)operand).Arguments[1]))
                    : node.Update(null, [operand, operation]);

            bool IsConcat(Expression expression)
                => expression is MethodCallExpression { Method.IsGenericMethod: true, Arguments: [_, var second] } call
                    && call.Method.GetGenericMethodDefinition() == QueryableMethods.Concat
                    && typeof(IQueryable<>).MakeGenericType(elementType).IsAssignableFrom(second.Type);
        }

        if (node.Method.IsGenericMethod
            && node.Method.GetGenericMethodDefinition() is var selectMany
            && (selectMany == QueryableMethods.SelectManyWithoutCollectionSelector
                || selectMany == QueryableMethods.SelectManyWithCollectionSelector)
            && TryFlattenNestedGroupings(node) is { } flattened)
        {
            return flattened;
        }

        return base.VisitMethodCall(node);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static bool ContainsVolatileCall(Expression expression)
    {
        var finder = new VolatileCallFindingExpressionVisitor();
        finder.Visit(expression);
        return finder.Found;
    }

    // Grouping the elements of each group again is the same as grouping the source once by both keys, as long as the
    // groups themselves are only used for their keys.
    private Expression? TryFlattenNestedGroupings(MethodCallExpression selectMany)
    {
        var first = selectMany;
        while (first.Arguments[0] is MethodCallExpression { Method.IsGenericMethod: true } previous
               && previous.Method.GetGenericMethodDefinition() == QueryableMethods.SelectManyWithCollectionSelector)
        {
            first = previous;
        }

        if (!IsGrouping(first.Arguments[1].UnwrapLambdaFromQuote().Parameters[0].Type))
        {
            return null;
        }

        selectMany = Nest(selectMany);
        var collectionSelector = selectMany.Arguments[1].UnwrapLambdaFromQuote();
        var outer = collectionSelector.Parameters[0];
        if (!IsGrouping(outer.Type))
        {
            return null;
        }

        // The source is repeated for each inner grouping, which shows when it differs between evaluations.
        if (ContainsVolatileCall(selectMany))
        {
            return null;
        }

        var resultSelector = selectMany.Arguments.Count == 3 ? selectMany.Arguments[2].UnwrapLambdaFromQuote() : null;
        if (resultSelector is not null)
        {
            resultSelector = Expression.Lambda(
                ReplacingExpressionVisitor.Replace(resultSelector.Parameters[0], outer, resultSelector.Body),
                outer,
                resultSelector.Parameters[1]);
        }

        var outerBranches = new List<Expression>();
        var innerBranches = new List<Expression>();
        Collect(Visit(selectMany.Arguments[0]), outerBranches);
        Collect(Visit(collectionSelector.Body), innerBranches);

        var elementType = outer.Type.GetGenericArguments()[1];
        var resultType = selectMany.Type.GetSequenceType();
        Expression? result = null;
        foreach (var outerBranch in outerBranches)
        {
            if (outerBranch is not MethodCallExpression { Method.IsGenericMethod: true } outerGroupBy
                || outerGroupBy.Method.GetGenericMethodDefinition() != QueryableMethods.GroupByWithKeySelector)
            {
                return null;
            }

            var outerKeySelector = outerGroupBy.Arguments[1].UnwrapLambdaFromQuote();
            foreach (var innerBranch in innerBranches)
            {
                var operations = new List<(MethodInfo Method, LambdaExpression Lambda)>();
                var current = innerBranch;
                while (current is MethodCallExpression { Method.IsGenericMethod: true, Arguments: [var operand, var argument] } call
                       && call.Method.GetGenericMethodDefinition() is var method
                       && (method == QueryableMethods.Select || method == QueryableMethods.Where))
                {
                    operations.Insert(0, (method, argument.UnwrapLambdaFromQuote()));
                    current = operand;
                }

                // Either the branches are projected, or the result selector does that.
                if (current is not MethodCallExpression { Method.IsGenericMethod: true } innerGroupBy
                    || innerGroupBy.Method.GetGenericMethodDefinition() != QueryableMethods.GroupByWithKeySelector
                    || (innerGroupBy.Arguments[0] != outer
                        && (innerGroupBy.Arguments[0] is not MethodCallExpression
                            {
                                Method.IsGenericMethod: true, Arguments: [var grouping]
                            } asQueryable
                            || asQueryable.Method.GetGenericMethodDefinition() != QueryableMethods.AsQueryable
                            || grouping != outer))
                    || ReplacingExpressionVisitor.Replace(outer, Expression.Default(outer.Type), innerGroupBy.Arguments[1])
                    != innerGroupBy.Arguments[1]
                    || operations.Take(operations.Count - 1).Any(o => o.Method == QueryableMethods.Select)
                    || (operations.Count > 0 && operations[^1].Method == QueryableMethods.Select) == (resultSelector is not null))
                {
                    return null;
                }

                var innerKeySelector = innerGroupBy.Arguments[1].UnwrapLambdaFromQuote();
                var keyType = typeof(Tuple<,>).MakeGenericType(outerKeySelector.ReturnType, innerKeySelector.ReturnType);
                var key = Expression.New(
                    keyType.GetConstructors()[0],
                    [
                        outerKeySelector.Body,
                        ReplacingExpressionVisitor.Replace(
                            innerKeySelector.Parameters[0], outerKeySelector.Parameters[0], innerKeySelector.Body)
                    ],
                    keyType.GetProperty(nameof(Tuple<,>.Item1))!,
                    keyType.GetProperty(nameof(Tuple<,>.Item2))!);
                var flattened = typeof(IGrouping<,>).MakeGenericType(keyType, elementType);
                Expression branch = Expression.Call(
                    QueryableMethods.GroupByWithKeySelector.MakeGenericMethod(elementType, keyType),
                    outerGroupBy.Arguments[0],
                    Expression.Quote(Expression.Lambda(key, outerKeySelector.Parameters[0])));

                if (resultSelector is not null)
                {
                    operations.Add((QueryableMethods.Select, resultSelector));
                }

                foreach (var (method, lambda) in operations)
                {
                    var parameter = Expression.Parameter(flattened, "g");
                    var replacer = new NestedGroupingReplacingExpressionVisitor(outer, lambda.Parameters[^1], parameter);
                    var body = replacer.Visit(lambda.Body);
                    if (replacer.Failed)
                    {
                        return null;
                    }

                    branch = Expression.Call(
                        method == QueryableMethods.Select
                            ? method.MakeGenericMethod(flattened, body.Type)
                            : method.MakeGenericMethod(flattened),
                        branch,
                        Expression.Quote(Expression.Lambda(body, parameter)));
                }

                result = result is null
                    ? branch
                    : Expression.Call(QueryableMethods.Concat.MakeGenericMethod(resultType), result, branch);
            }
        }

        return result;

        static bool IsGrouping(Type type)
            => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IGrouping<,>);

        static void Collect(Expression expression, List<Expression> branches)
        {
            if (expression is MethodCallExpression { Method.IsGenericMethod: true, Arguments: [var first, var second] } concat
                && concat.Method.GetGenericMethodDefinition() == QueryableMethods.Concat)
            {
                Collect(first, branches);
                Collect(second, branches);
            }
            else
            {
                branches.Add(expression);
            }
        }

        // Consecutive from clauses pair up the groups before the next level is reached; the levels are nested instead,
        // so that each one is flattened into the one before.
        static MethodCallExpression Nest(MethodCallExpression selectMany)
        {
            while (selectMany.Arguments[0] is MethodCallExpression { Method.IsGenericMethod: true, Arguments: [var source, _, _] } previous
                   && previous.Method.GetGenericMethodDefinition() == QueryableMethods.SelectManyWithCollectionSelector
                   && previous.Arguments[1].UnwrapLambdaFromQuote() is var previousCollection
                   && previous.Arguments[2].UnwrapLambdaFromQuote() is { Body: NewExpression { Members: not null } } pair
                   && previousCollection.Body.Type.TryGetElementType(typeof(IQueryable<>)) is { } previousElementType
                   && previousElementType == pair.Parameters[1].Type)
            {
                var arguments = selectMany.Arguments.Skip(1)
                    .Select(a => a.UnwrapLambdaFromQuote())
                    .Select(
                        Expression (l) => Expression.Quote(
                            Expression.Lambda(
                                Expression.GetFuncType(
                                    [previousElementType, .. l.Parameters.Skip(1).Select(p => p.Type), l.ReturnType]),
                                ReplacingExpressionVisitor.Replace(l.Parameters[0], pair.Body, l.Body),
                                l.Parameters.Skip(1).Prepend(pair.Parameters[1]))))
                    .Prepend(
                        ReplacingExpressionVisitor.Replace(previousCollection.Parameters[0], pair.Parameters[0], previousCollection.Body));
                var resultType = selectMany.Type.GetSequenceType();
                var inner = Expression.Call(
                    selectMany.Method.GetGenericMethodDefinition()
                        .MakeGenericMethod(selectMany.Method.GetGenericArguments().Skip(1).Prepend(previousElementType).ToArray()),
                    arguments);

                selectMany = Expression.Call(
                    QueryableMethods.SelectManyWithoutCollectionSelector.MakeGenericMethod(pair.Parameters[0].Type, resultType),
                    source,
                    Expression.Quote(
                        Expression.Lambda(
                            typeof(Func<,>).MakeGenericType(
                                pair.Parameters[0].Type, typeof(IEnumerable<>).MakeGenericType(resultType)),
                            inner,
                            pair.Parameters[0])));
            }

            return selectMany;
        }
    }

    private sealed class NestedGroupingReplacingExpressionVisitor(
        ParameterExpression outer,
        ParameterExpression inner,
        ParameterExpression flattened) : ExpressionVisitor
    {
        public bool Failed { get; private set; }

        protected override Expression VisitMember(MemberExpression node)
            => node.Member.Name == nameof(IGrouping<,>.Key) && (node.Expression == outer || node.Expression == inner)
                ? Expression.Property(
                    Expression.Property(flattened, nameof(IGrouping<,>.Key)),
                    node.Expression == outer ? nameof(Tuple<,>.Item1) : nameof(Tuple<,>.Item2))
                : base.VisitMember(node);

        // The elements of the inner group are those of the flattened one.
        protected override Expression VisitMethodCall(MethodCallExpression node)
        {
            var parameters = node.Method.GetParameters();
            var arguments = new Expression[node.Arguments.Count];
            for (var i = 0; i < arguments.Length; i++)
            {
                arguments[i] = node.Arguments[i] == inner && parameters[i].ParameterType.IsAssignableFrom(flattened.Type)
                    ? flattened
                    : Visit(node.Arguments[i]);
            }

            return node.Update(Visit(node.Object), arguments);
        }

        protected override Expression VisitParameter(ParameterExpression node)
        {
            Failed |= node == outer || node == inner;
            return node;
        }
    }

    // Grouping rows which were repeated for each of a fixed list of values, such as the levels of a rollup, is the same as
    // grouping the rows once for each value, as long as the keys of different values can't be equal.
    private static Expression? TryExpandGroupingLevels(Expression source)
    {
        if (source is not MethodCallExpression
            {
                Method.IsGenericMethod: true, Arguments: [MethodCallExpression { Method.IsGenericMethod: true } selectMany, ..]
            } groupBy
            || (groupBy.Method.GetGenericMethodDefinition() != QueryableMethods.GroupByWithKeySelector
                && groupBy.Method.GetGenericMethodDefinition() != QueryableMethods.GroupByWithKeyElementSelector)
            || selectMany.Method.GetGenericMethodDefinition() != QueryableMethods.SelectManyWithCollectionSelector
            || GetValues(selectMany.Arguments[1].UnwrapLambdaFromQuote().Body) is not { Count: > 0 } values
            || values.Distinct().Count() != values.Count
            // The source is repeated for each value, which shows when it differs between evaluations.
            || ContainsVolatileCall(source))
        {
            return null;
        }

        var resultSelector = selectMany.Arguments[2].UnwrapLambdaFromQuote();
        var keySelector = groupBy.Arguments[1].UnwrapLambdaFromQuote();
        var elementSelector = groupBy.Arguments.Count == 3 ? groupBy.Arguments[2].UnwrapLambdaFromQuote() : null;
        var row = resultSelector.Parameters[0];
        var folder = new ConstantFoldingExpressionVisitor();

        var keys = new Expression[values.Count];
        var elements = new Expression[values.Count];
        for (var i = 0; i < values.Count; i++)
        {
            var expanded = ReplacingExpressionVisitor.Replace(
                resultSelector.Parameters[1], Expression.Constant(values[i], resultSelector.Parameters[1].Type), resultSelector.Body);
            keys[i] = folder.Visit(ReplacingExpressionVisitor.Replace(keySelector.Parameters[0], expanded, keySelector.Body));
            elements[i] = elementSelector is null
                ? folder.Visit(expanded)
                : folder.Visit(ReplacingExpressionVisitor.Replace(elementSelector.Parameters[0], expanded, elementSelector.Body));

            for (var j = 0; j < i; j++)
            {
                if (!AreDifferent(keys[i], keys[j]))
                {
                    return null;
                }
            }
        }

        var groupingType = groupBy.Type.GetSequenceType();
        return keys
            .Select(
                Expression (k, i) => elements[i] == row
                    ? Expression.Call(
                        QueryableMethods.GroupByWithKeySelector.MakeGenericMethod(row.Type, k.Type),
                        selectMany.Arguments[0],
                        Expression.Quote(Expression.Lambda(k, row)))
                    : Expression.Call(
                        QueryableMethods.GroupByWithKeyElementSelector.MakeGenericMethod(row.Type, k.Type, elements[i].Type),
                        selectMany.Arguments[0],
                        Expression.Quote(Expression.Lambda(k, row)),
                        Expression.Quote(Expression.Lambda(elements[i], row))))
            .Aggregate((left, right) => Expression.Call(QueryableMethods.Concat.MakeGenericMethod(groupingType), left, right));

        static IReadOnlyList<object?>? GetValues(Expression expression)
            => expression switch
            {
                ConstantExpression { Value: System.Collections.IEnumerable enumerable and not string }
                    => enumerable.Cast<object?>().ToList(),
                NewArrayExpression { NodeType: ExpressionType.NewArrayInit } array when array.Expressions.All(e => e is ConstantExpression)
                    => array.Expressions.Select(e => ((ConstantExpression)e).Value).ToList(),
                _ => null
            };

        // Some member of the keys has to be a different constant in each.
        static bool AreDifferent(Expression left, Expression right)
            => left is NewExpression { Members: not null } leftNew && right is NewExpression { Members: not null } rightNew
                ? leftNew.Constructor == rightNew.Constructor && leftNew.Arguments.Zip(rightNew.Arguments, AreDifferent).Any(d => d)
                : left is ConstantExpression leftConstant
                && right is ConstantExpression rightConstant
                && !Equals(leftConstant.Value, rightConstant.Value);
    }

    private sealed class VolatileCallFindingExpressionVisitor : ExpressionVisitor
    {
        public bool Found { get; private set; }

        protected override Expression VisitMethodCall(MethodCallExpression node)
        {
            Found |= node.Method.DeclaringType == typeof(Random)
                || (node.Method.DeclaringType == typeof(Guid) && node.Method.IsStatic && node.Method.GetParameters().Length == 0)
                || (node.Method.DeclaringType == typeof(DbFunctionsExtensions)
                    && node.Method.Name == nameof(DbFunctionsExtensions.Random));

            return Found ? node : base.VisitMethodCall(node);
        }
    }

    private sealed class ConstantFoldingExpressionVisitor : ExpressionVisitor
    {
        protected override Expression VisitConditional(ConditionalExpression node)
            => Visit(node.Test) is var test && test is ConstantExpression { Value: bool value }
                ? Visit(value ? node.IfTrue : node.IfFalse)
                : node.Update(test, Visit(node.IfTrue), Visit(node.IfFalse));

        protected override Expression VisitBinary(BinaryExpression node)
        {
            var visited = (BinaryExpression)base.VisitBinary(node);
            return visited switch
            {
                { NodeType: ExpressionType.AndAlso, Left: ConstantExpression { Value: bool left }, Method: null }
                    => left ? visited.Right : visited.Left,
                { NodeType: ExpressionType.OrElse, Left: ConstantExpression { Value: bool left }, Method: null }
                    => left ? visited.Left : visited.Right,
                { Left: ConstantExpression, Right: ConstantExpression, Method: null, Conversion: null } => Evaluate(visited),
                _ => visited
            };
        }

        protected override Expression VisitUnary(UnaryExpression node)
        {
            var visited = base.VisitUnary(node);
            return visited is UnaryExpression { Operand: ConstantExpression, Method: null, NodeType: not ExpressionType.Quote }
                ? Evaluate(visited)
                : visited;
        }

        protected override Expression VisitMember(MemberExpression node)
        {
            var visited = base.VisitMember(node);
            return visited is MemberExpression { Expression: ConstantExpression { Value: not null } instance }
                && instance.Type.IsAnonymousType()
                    ? Evaluate(visited)
                    : visited;
        }

        // Only operators and anonymous type members are evaluated, so no user code runs.
        private static Expression Evaluate(Expression expression)
        {
            try
            {
                return Expression.Constant(
                    Expression.Lambda<Func<object?>>(Expression.Convert(expression, typeof(object)))
                        .Compile(preferInterpretation: true)(),
                    expression.Type);
            }
            catch (Exception)
            {
                return expression;
            }
        }
    }
}
