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

        return base.VisitMethodCall(node);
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
            || values.Distinct().Count() != values.Count)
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
                ConstantExpression { Value: System.Collections.IEnumerable enumerable and not string } => enumerable.Cast<object?>().ToList(),
                NewArrayExpression { NodeType: ExpressionType.NewArrayInit } array when array.Expressions.All(e => e is ConstantExpression)
                    => array.Expressions.Select(e => ((ConstantExpression)e).Value).ToList(),
                _ => null
            };

        // Some member of the keys has to be a different constant in each.
        static bool AreDifferent(Expression left, Expression right)
            => left is NewExpression leftNew && right is NewExpression rightNew
                ? leftNew.Arguments.Zip(rightNew.Arguments, AreDifferent).Any(d => d)
                : left is ConstantExpression leftConstant
                && right is ConstantExpression rightConstant
                && !Equals(leftConstant.Value, rightConstant.Value);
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
            return visited is { Left: ConstantExpression, Right: ConstantExpression, Method: null, Conversion: null }
                ? Evaluate(visited)
                : visited;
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
