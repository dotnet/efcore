// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Storage.ValueConversion;

/// <summary>
///     Describes the values a <see cref="ValueConverter" /> writes to the store in terms that a database provider can turn
///     back into the unconverted value inside a query.
/// </summary>
/// <remarks>
///     See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
/// </remarks>
public abstract class ProviderValueFormat
{
    private static readonly PropertyInfo TicksProperty
        = typeof(ProviderValueFormat).GetProperty(nameof(Ticks))!;

    private static readonly PropertyInfo InvariantTextProperty
        = typeof(ProviderValueFormat).GetProperty(nameof(InvariantText))!;

    /// <summary>
    ///     The provider value is the invariant-culture text of the model value.
    /// </summary>
    public static ProviderValueFormat InvariantText { get; } = new InvariantTextFormat();

    /// <summary>
    ///     The provider value is the number of 100-nanosecond ticks in a date and time, a time of day or a time span, as
    ///     <see cref="DateTime.Ticks" />, <see cref="TimeOnly.Ticks" /> and <see cref="TimeSpan.Ticks" /> give it.
    /// </summary>
    public static ProviderValueFormat Ticks { get; } = new TicksFormat();

    /// <summary>
    ///     An expression that creates an equal instance, for use in a compiled model.
    /// </summary>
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

/// <summary>
///     The provider values are a known, finite list, each standing for one model value.
/// </summary>
/// <remarks>
///     See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
/// </remarks>
public class ProviderValueMapFormat : ProviderValueFormat
{
    private static readonly ConstructorInfo Constructor
        = typeof(ProviderValueMapFormat).GetConstructor([typeof(KeyValuePair<object, object>[])])!;

    private static readonly ConstructorInfo EntryConstructor
        = typeof(KeyValuePair<object, object>).GetConstructor([typeof(object), typeof(object)])!;

    /// <summary>
    ///     Creates a new <see cref="ProviderValueMapFormat" /> instance.
    /// </summary>
    /// <param name="entries">Each provider value with the model value it stands for.</param>
    public ProviderValueMapFormat(params KeyValuePair<object, object>[] entries)
        => Entries = entries;

    /// <summary>
    ///     Each provider value with the model value it stands for. More than one provider value can stand for the same model value.
    /// </summary>
    public virtual IReadOnlyList<KeyValuePair<object, object>> Entries { get; }

    /// <inheritdoc />
    public override Expression ConstructorExpression
        => Expression.New(
            Constructor,
            Expression.NewArrayInit(
                typeof(KeyValuePair<object, object>),
                Entries.Select(
                    e => Expression.New(
                        EntryConstructor,
                        Box(e.Key),
                        Box(e.Value)))));

    // The inner conversion keeps the type of a literal such as a byte, which generated code would otherwise box as an int.
    private static Expression Box(object value)
        => Expression.Convert(Expression.Convert(Expression.Constant(value), value.GetType()), typeof(object));
}
