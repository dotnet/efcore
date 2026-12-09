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
}
