// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Diagnostics.CodeAnalysis;

// ReSharper disable once CheckNamespace
namespace System.Linq.Expressions;

[DebuggerStepThrough]
internal static class ExpressionExtensions
{
    public static bool IsNullConstantExpression(this Expression expression)
        => RemoveConvert(expression) is ConstantExpression { Value: null };

    public static bool TryGetLambdaExpression(this Expression expression, [NotNullWhen(true)] out LambdaExpression? lambdaExpression)
    {
        lambdaExpression = expression switch
        {
            UnaryExpression { NodeType: ExpressionType.Quote, Operand: LambdaExpression lambda } => lambda,
            LambdaExpression lambda => lambda,
            _ => null
        };

        return lambdaExpression is not null;
    }

    public static LambdaExpression UnwrapLambdaFromQuote(this Expression expression)
        => (LambdaExpression)(expression is UnaryExpression unary && expression.NodeType == ExpressionType.Quote
            ? unary.Operand
            : expression);

    public static BlockExpression NormalizeStructuralTypeInitializerBlock(this Expression expression)
    {
        switch (expression)
        {
            case UnaryExpression
            {
                Operand: BlockExpression innerBlock,
                NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked
            } conversion:
                // Move proxy conversions inside the block so the final expression remains an instance variable.
                var convertedInstance = Expression.Variable(conversion.Type);
                return Expression.Block(
                    [.. innerBlock.Variables, convertedInstance],
                    [
                        .. innerBlock.Expressions.Take(innerBlock.Expressions.Count - 1),
                        Expression.Assign(convertedInstance, conversion.Update(innerBlock.Expressions[^1])),
                        convertedInstance
                    ]);

            case BlockExpression block:
                return block;

            case NewExpression constructor:
                var instance = Expression.Variable(constructor.Type, "instance");
                return Expression.Block([instance], Expression.Assign(instance, constructor), instance);

            default:
                throw new UnreachableException();
        }
    }

    [return: NotNullIfNotNull(nameof(expression))]
    public static Expression? UnwrapTypeConversion(this Expression? expression, out Type? convertedType)
    {
        convertedType = null;
        while (expression is UnaryExpression
            {
                NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked or ExpressionType.TypeAs
            } unaryExpression)
        {
            expression = unaryExpression.Operand;
            if (unaryExpression.Type != typeof(object) // Ignore object conversion
                && !unaryExpression.Type.IsAssignableFrom(expression.Type)) // Ignore casting to base type/interface
            {
                convertedType = unaryExpression.Type;
            }
        }

        return expression;
    }

    // Whether the expression can be null, looking through its conversions. Boxing a nullable struct preserves its nullability, but converting
    // it to the struct itself doesn't.
    public static bool IsNullableThroughConversions(this Expression expression)
        => expression.Type.IsNullableType()
            && (expression is not UnaryExpression
                {
                    NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked or ExpressionType.TypeAs
                } unaryExpression
                || unaryExpression.Operand.IsNullableThroughConversions());

    private static Expression RemoveConvert(Expression expression)
        => expression is UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } unaryExpression
            ? RemoveConvert(unaryExpression.Operand)
            : expression;

    public static T GetConstantValue<T>(this Expression expression)
        => RemoveConvert(expression) switch
        {
            ConstantExpression constantExpression => (T)constantExpression.Value!,
#pragma warning disable EF9100 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.
            LiftableConstantExpression liftableConstantExpression => (T)liftableConstantExpression.OriginalExpression.Value!,
#pragma warning restore EF9100 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.
            _ => throw new InvalidOperationException()
        };

    public static bool TryGetNonNullConstantValue<T>(this Expression expression, [NotNullWhen(true), MaybeNullWhen(false)] out T value)
    {
        switch (expression)
        {
            case ConstantExpression { Value: T typedValue }:
                value = typedValue;
                return true;
#pragma warning disable EF9100 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.
            case LiftableConstantExpression { OriginalExpression.Value: T typedValue }:
#pragma warning restore EF9100 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.
                value = typedValue;
                return true;
            default:
                value = default;
                return false;
        }
    }
}
