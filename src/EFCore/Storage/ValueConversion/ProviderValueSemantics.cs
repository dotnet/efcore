// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Diagnostics.CodeAnalysis;

namespace Microsoft.EntityFrameworkCore.Storage.ValueConversion;

/// <summary>
///     Describes how the values written to the store by a <see cref="ValueConverter" /> relate to the model values, so that
///     queries can compare and order by the model values and not by whatever form they happen to be stored in.
/// </summary>
/// <remarks>
///     <para>
///         A converter that supplies none of this is queried against its provider values.
///     </para>
///     <para>
///         This describes the provider values that the converter writes for values that are not <see langword="null" />, as a
///         comparison by ordinal sees them. A database that compares text by a collation that ignores case or accents can
///         see two of them as equal, or sort them differently.
///     </para>
///     <para>
///         See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
///     </para>
/// </remarks>
public class ProviderValueSemantics
{
    private static readonly ConstructorInfo Constructor
        = typeof(ProviderValueSemantics).GetConstructor([typeof(bool), typeof(bool), typeof(ProviderValueFormat)])!;

    /// <summary>
    ///     Creates a new <see cref="ProviderValueSemantics" /> instance.
    /// </summary>
    /// <param name="preservesEquality">
    ///     <see langword="true" /> if two model values are equal exactly when the provider values that the converter writes
    ///     for them are equal, where strings are compared by ordinal and byte arrays byte by byte.
    /// </param>
    /// <param name="preservesOrder">
    ///     <see langword="true" /> if the provider values that the converter writes sort in the order that
    ///     <see cref="Comparer{T}.Default" /> gives the model values, where strings are compared by ordinal and byte arrays byte
    ///     by byte.
    /// </param>
    /// <param name="format">
    ///     A description of the provider values from which a database provider can obtain the unconverted value, or
    ///     <see langword="null" /> if there is none.
    /// </param>
    public ProviderValueSemantics(bool preservesEquality, bool preservesOrder, ProviderValueFormat? format = null)
    {
        PreservesEquality = preservesEquality;
        PreservesOrder = preservesOrder;
        Format = format;
    }

    /// <summary>
    ///     <see langword="true" /> if two model values are equal exactly when the provider values that the converter writes
    ///     for them are equal, where strings are compared by ordinal and byte arrays byte by byte.
    /// </summary>
    public virtual bool PreservesEquality { get; }

    /// <summary>
    ///     <see langword="true" /> if the provider values that the converter writes sort in the order that
    ///     <see cref="Comparer{T}.Default" /> gives the model values, where strings are compared by ordinal and byte arrays byte
    ///     by byte.
    /// </summary>
    public virtual bool PreservesOrder { get; }

    /// <summary>
    ///     A description of the provider values from which a database provider can obtain the unconverted value, or
    ///     <see langword="null" /> if there is none.
    /// </summary>
    public virtual ProviderValueFormat? Format { get; }

    /// <summary>
    ///     Combines the semantics of two conversions applied one after the other.
    /// </summary>
    /// <param name="first">The semantics of the conversion applied to the model value.</param>
    /// <param name="second">The semantics of the conversion applied to the result of the first.</param>
    /// <returns>The combined semantics, or <see langword="null" /> if either conversion supplies none.</returns>
    internal static ProviderValueSemantics? Compose(ProviderValueSemantics? first, ProviderValueSemantics? second)
        => first is null || second is null
            ? null
            : new ProviderValueSemantics(
                first.PreservesEquality && second.PreservesEquality,
                first.PreservesOrder && second.PreservesOrder);

    /// <summary>
    ///     The expression representing construction of this object.
    /// </summary>
    [Experimental(EFDiagnostics.PrecompiledQueryExperimental)]
    public virtual Expression ConstructorExpression
        => Expression.New(
            Constructor,
            Expression.Constant(PreservesEquality),
            Expression.Constant(PreservesOrder),
            Format?.ConstructorExpression ?? Expression.Default(typeof(ProviderValueFormat)));
}
