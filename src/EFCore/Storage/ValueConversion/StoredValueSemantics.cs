// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Storage.ValueConversion;

/// <summary>
///     Describes how the values written to the store by a <see cref="ValueConverter" /> relate to the model values, so that
///     queries can compare and order by the model values and not by whatever form they happen to be stored in.
/// </summary>
/// <remarks>
///     <para>
///         A converter that supplies none of this is queried against its stored values.
///     </para>
///     <para>
///         See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
///     </para>
/// </remarks>
public class StoredValueSemantics
{
    private static readonly ConstructorInfo Constructor
        = typeof(StoredValueSemantics).GetConstructor([typeof(bool), typeof(bool), typeof(StoredValueFormat)])!;

    /// <summary>
    ///     Creates a new <see cref="StoredValueSemantics" /> instance.
    /// </summary>
    /// <param name="preservesEquality">
    ///     <see langword="true" /> if two model values are equal exactly when their stored values are equal.
    /// </param>
    /// <param name="preservesOrder">
    ///     <see langword="true" /> if stored values sort in the same order as the model values, where strings are compared by
    ///     ordinal and byte arrays byte by byte.
    /// </param>
    /// <param name="format">
    ///     A description of the stored values from which a database provider can obtain the natively mapped value, or
    ///     <see langword="null" /> if there is none.
    /// </param>
    public StoredValueSemantics(bool preservesEquality, bool preservesOrder, StoredValueFormat? format = null)
    {
        PreservesEquality = preservesEquality;
        PreservesOrder = preservesOrder;
        Format = format;
    }

    /// <summary>
    ///     <see langword="true" /> if two model values are equal exactly when their stored values are equal.
    /// </summary>
    public virtual bool PreservesEquality { get; }

    /// <summary>
    ///     <see langword="true" /> if stored values sort in the same order as the model values, where strings are compared by
    ///     ordinal and byte arrays byte by byte.
    /// </summary>
    public virtual bool PreservesOrder { get; }

    /// <summary>
    ///     A description of the stored values from which a database provider can obtain the natively mapped value, or
    ///     <see langword="null" /> if there is none.
    /// </summary>
    public virtual StoredValueFormat? Format { get; }

    /// <summary>
    ///     Combines the semantics of two conversions applied one after the other.
    /// </summary>
    /// <param name="first">The semantics of the conversion applied to the model value.</param>
    /// <param name="second">The semantics of the conversion applied to the result of the first.</param>
    /// <returns>The combined semantics, or <see langword="null" /> if either conversion supplies none.</returns>
    public static StoredValueSemantics? Compose(StoredValueSemantics? first, StoredValueSemantics? second)
        => first is null || second is null
            ? null
            : new StoredValueSemantics(
                first.PreservesEquality && second.PreservesEquality,
                first.PreservesOrder && second.PreservesOrder);

    /// <summary>
    ///     An expression that creates an equal instance, for use in a compiled model.
    /// </summary>
    public virtual Expression ConstructorExpression
        => Expression.New(
            Constructor,
            Expression.Constant(PreservesEquality),
            Expression.Constant(PreservesOrder),
            Format?.ConstructorExpression ?? Expression.Default(typeof(StoredValueFormat)));
}
