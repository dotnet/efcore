// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Diagnostics.CodeAnalysis;

namespace Microsoft.EntityFrameworkCore.Storage.ValueConversion;

/// <summary>
///     Describes the values a <see cref="ValueConverter" /> writes to the store in terms that a database provider can turn
///     back into the unconverted value inside a query.
/// </summary>
/// <remarks>
///     <para>
///         The formats that <see cref="InvariantText" /> and <see cref="Ticks" /> return are single instances, which are compared
///         by reference.
///     </para>
///     <para>
///         See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and
///         examples.
///     </para>
/// </remarks>
public abstract class ProviderValueFormat
{
    /// <summary>
    ///     Creates a new <see cref="ProviderValueFormat" /> instance.
    /// </summary>
    protected ProviderValueFormat()
    {
    }

    private static readonly PropertyInfo TicksProperty
        = typeof(ProviderValueFormat).GetProperty(nameof(Ticks))!;

    private static readonly PropertyInfo InvariantTextProperty
        = typeof(ProviderValueFormat).GetProperty(nameof(InvariantText))!;

    /// <summary>
    ///     The provider value is the text that the value converters of EF Core write for the model value: for a number, its
    ///     digits in the invariant culture as <see cref="NumberToStringConverter{TNumber}" /> writes them, for a
    ///     <see cref="DateTime" />, <c>yyyy-MM-dd HH:mm:ss.FFFFFFF</c> as <see cref="DateTimeToStringConverter" /> writes it,
    ///     for a <see cref="DateTimeOffset" />, <c>yyyy-MM-dd HH:mm:ss.FFFFFFFzzz</c> as
    ///     <see cref="DateTimeOffsetToStringConverter" /> writes it, and for a <see cref="TimeOnly" />, <c>HH:mm:ss</c> with
    ///     seven digits of a fraction of a second where there is one, as <see cref="TimeOnlyToStringConverter" /> writes it.
    /// </summary>
    /// <remarks>
    ///     A database provider converts this text in a query only for the types of model value for which it knows that its
    ///     conversion reads exactly this text.
    /// </remarks>
    public static ProviderValueFormat InvariantText { get; } = new InvariantTextFormat();

    /// <summary>
    ///     The provider value is the number of 100-nanosecond ticks in a date and time, a time of day or a time span, as
    ///     <see cref="DateTime.Ticks" />, <see cref="TimeOnly.Ticks" /> and <see cref="TimeSpan.Ticks" /> give it.
    /// </summary>
    public static ProviderValueFormat Ticks { get; } = new TicksFormat();

    /// <summary>
    ///     The expression representing construction of this object.
    /// </summary>
    [Experimental(EFDiagnostics.PrecompiledQueryExperimental)]
    public abstract Expression ConstructorExpression { get; }

    private sealed class TicksFormat : ProviderValueFormat
    {
        public override Expression ConstructorExpression
            => Expression.Property(null, TicksProperty);
    }

    private sealed class InvariantTextFormat : ProviderValueFormat
    {
        public override Expression ConstructorExpression
            => Expression.Property(null, InvariantTextProperty);
    }
}
