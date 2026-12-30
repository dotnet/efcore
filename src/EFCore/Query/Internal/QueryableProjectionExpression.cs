// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Query.Internal;

/// <summary>
///     Marks an <see cref="IQueryable{T}" /> or <see cref="IOrderedEnumerable{T}" /> which is projected by a selector.
///     It can't be materialized as that type, so it has to be composed over (e.g. by the clauses which follow a 'let')
///     before the projection is applied.
/// </summary>
/// <remarks>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </remarks>
public class QueryableProjectionExpression : Expression, IPrintableExpression
{
    private readonly Expression _projection;
    private readonly IReadOnlyList<ParameterExpression> _selectorParameters;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public QueryableProjectionExpression(Expression projection, IReadOnlyList<ParameterExpression> selectorParameters)
        : this(projection, projection, selectorParameters)
    {
    }

    private QueryableProjectionExpression(
        Expression operand,
        Expression projection,
        IReadOnlyList<ParameterExpression> selectorParameters)
    {
        Operand = operand;
        _projection = projection;
        _selectorParameters = selectorParameters;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual Expression Operand { get; }

    /// <inheritdoc />
    public sealed override ExpressionType NodeType
        => ExpressionType.Extension;

    /// <inheritdoc />
    // The operand of an IOrderedEnumerable<T> is normalized to IOrderedQueryable<T>, which isn't assignable to it,
    // so preserve the type which the selector expects.
    public override Type Type
        => _projection.Type;

    /// <inheritdoc />
    protected override Expression VisitChildren(ExpressionVisitor visitor)
    {
        var operand = visitor.Visit(Operand);

        return operand != Operand
            ? new QueryableProjectionExpression(operand, _projection, _selectorParameters)
            : this;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    // The queryable can be materialized if it's assigned to e.g. an IEnumerable<T> member
    public static Expression ConvertForAssignment(Expression expression, Type targetType)
    {
        if (expression is ConditionalExpression conditional)
        {
            var ifTrue = ConvertForAssignment(conditional.IfTrue, targetType);
            var ifFalse = ConvertForAssignment(conditional.IfFalse, targetType);

            return ifTrue != conditional.IfTrue || ifFalse != conditional.IfFalse
                ? Condition(conditional.Test, ifTrue, ifFalse, targetType)
                : expression;
        }

        return expression.UnwrapTypeConversion(out _) is QueryableProjectionExpression queryableProjection
            && expression.Type.TryGetElementType(typeof(IEnumerable<>)) is { } elementType
            && typeof(IEnumerable<>).MakeGenericType(elementType) is var enumerableType
            && targetType.IsAssignableFrom(enumerableType)
                ? Convert(queryableProjection, enumerableType)
                : expression;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    // A query which is passed to a client method is materialized as a List<T>, which can't be passed as e.g. an IQueryable<T>.
    // A binding can still have the type of the query, but the value which is read for it is a List<T> too.
    public static void CheckClientMethodArgument(MethodCallExpression methodCall, int index, Expression translatedArgument)
    {
        var parameterType = methodCall.Method.GetParameters()[index].ParameterType;

        if (parameterType.TryGetElementType(typeof(IQueryable<>)) != null
            && (translatedArgument is ProjectionBindingExpression || !parameterType.IsAssignableFrom(translatedArgument.Type)))
        {
            throw new InvalidOperationException(
                CoreStrings.QueryUnableToTranslateMethod(
                    methodCall.Method.DeclaringType?.DisplayName(), methodCall.Method.Name));
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual InvalidOperationException CreateInvalidMaterializationException()
        => new(
            CoreStrings.QueryInvalidMaterializationType(
                new ExpressionPrinter().PrintExpression(Lambda(_projection, _selectorParameters)),
                Type.ShortDisplayName()));

    /// <inheritdoc />
    void IPrintableExpression.Print(ExpressionPrinter expressionPrinter)
        => expressionPrinter.Visit(Operand);

    /// <inheritdoc />
    public override bool Equals(object? obj)
        => obj != null
            && (ReferenceEquals(this, obj)
                || obj is QueryableProjectionExpression other
                && Type == other.Type
                && ExpressionEqualityComparer.Instance.Equals(Operand, other.Operand));

    /// <inheritdoc />
    public override int GetHashCode()
        => HashCode.Combine(Type, ExpressionEqualityComparer.Instance.GetHashCode(Operand));
}
