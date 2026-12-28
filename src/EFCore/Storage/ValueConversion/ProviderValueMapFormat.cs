// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Diagnostics.CodeAnalysis;

namespace Microsoft.EntityFrameworkCore.Storage.ValueConversion;

/// <summary>
///     The provider values that the converter writes are a known list, each standing for one model value. What the converter
///     reads that is not in the list either has another format or stands for one model value.
/// </summary>
/// <remarks>
///     <para>
///         The map describes the provider values that the converter writes. A value written by something else in a spelling
///         that the converter also reads, such as an enum name in another casing, is not one of them.
///     </para>
///     <para>
///         See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and
///         examples.
///     </para>
/// </remarks>
public class ProviderValueMapFormat : ProviderValueFormat
{
    private static readonly ConstructorInfo Constructor
        = typeof(ProviderValueMapFormat).GetConstructor(
            [typeof(IEnumerable<KeyValuePair<object, object>>), typeof(ProviderValueFormat), typeof(object)])!;

    private static readonly ConstructorInfo EntryConstructor
        = typeof(KeyValuePair<object, object>).GetConstructor([typeof(object), typeof(object)])!;

    /// <summary>
    ///     Creates a new <see cref="ProviderValueMapFormat" /> instance.
    /// </summary>
    /// <param name="entries">Each provider value, as the key, with the model value it stands for, as the value.</param>
    /// <param name="otherValuesFormat">
    ///     The format of the provider values that are not among the <paramref name="entries" />, or <see langword="null" /> if
    ///     the converter reads no other values or reads them all as <paramref name="otherValuesModelValue" />.
    /// </param>
    /// <param name="otherValuesModelValue">
    ///     The model value that every provider value not among the <paramref name="entries" /> stands for, or
    ///     <see langword="null" /> if there is no such value.
    /// </param>
    public ProviderValueMapFormat(
        IEnumerable<KeyValuePair<object, object>> entries,
        ProviderValueFormat? otherValuesFormat = null,
        object? otherValuesModelValue = null)
    {
        Check.NotNull(entries);

        if (otherValuesFormat is not null
            && otherValuesModelValue is not null)
        {
            throw new ArgumentException(CoreStrings.ProviderValueMapOtherValuesAmbiguous, nameof(otherValuesModelValue));
        }

        var entryArray = entries.ToArray();
        var providerValues = new HashSet<object>();
        foreach (var (providerValue, modelValue) in entryArray)
        {
            Check.NotNull(providerValue, nameof(entries));
            Check.NotNull(modelValue, nameof(entries));

            if (!providerValues.Add(providerValue))
            {
                throw new ArgumentException(CoreStrings.ProviderValueMapDuplicateProviderValue(providerValue), nameof(entries));
            }
        }

        Entries = Array.AsReadOnly(entryArray);
        OtherValuesFormat = otherValuesFormat;
        OtherValuesModelValue = otherValuesModelValue;
    }

    /// <summary>
    ///     Each provider value, as the key, with the model value it stands for, as the value. More than one provider value can
    ///     stand for the same model value.
    /// </summary>
    public virtual IReadOnlyList<KeyValuePair<object, object>> Entries { get; }

    /// <summary>
    ///     The format of the provider values that are not among the <see cref="Entries" />, or <see langword="null" /> if the
    ///     converter reads no other values or reads them all as <see cref="OtherValuesModelValue" />. An enum stored by name,
    ///     for example, stores a value that has no name as the text of its number.
    /// </summary>
    public virtual ProviderValueFormat? OtherValuesFormat { get; }

    /// <summary>
    ///     The model value that every provider value not among the <see cref="Entries" /> stands for, or
    ///     <see langword="null" /> if there is no such value.
    /// </summary>
    public virtual object? OtherValuesModelValue { get; }

    /// <inheritdoc />
    [Experimental(EFDiagnostics.PrecompiledQueryExperimental)]
    public override Expression ConstructorExpression
        => Expression.New(
            Constructor,
            Expression.NewArrayInit(
                typeof(KeyValuePair<object, object>),
                Entries.Select(
                    e => Expression.New(
                        EntryConstructor,
                        Box(e.Key),
                        Box(e.Value)))),
            OtherValuesFormat?.ConstructorExpression ?? Expression.Default(typeof(ProviderValueFormat)),
            OtherValuesModelValue is null ? Expression.Default(typeof(object)) : Box(OtherValuesModelValue));

    private static Expression Box(object value)
        => Expression.Convert(
            value switch
            {
                // Generated code has no literal of these types, and would box the number as an int.
                byte or sbyte or short or ushort => Expression.Convert(Expression.Constant(value), value.GetType()),

                // Nor has it a constant of these.
                DateTime dateTime => Expression.New(
                    typeof(DateTime).GetConstructor([typeof(long), typeof(DateTimeKind)])!,
                    Expression.Constant(dateTime.Ticks),
                    Expression.Constant(dateTime.Kind)),
                DateTimeOffset dateTimeOffset => Expression.New(
                    typeof(DateTimeOffset).GetConstructor([typeof(long), typeof(TimeSpan)])!,
                    Expression.Constant(dateTimeOffset.Ticks),
                    NewFromTicks(typeof(TimeSpan), dateTimeOffset.Offset.Ticks)),
                DateOnly dateOnly => Expression.New(
                    typeof(DateOnly).GetConstructor([typeof(int), typeof(int), typeof(int)])!,
                    Expression.Constant(dateOnly.Year),
                    Expression.Constant(dateOnly.Month),
                    Expression.Constant(dateOnly.Day)),
                TimeOnly timeOnly => NewFromTicks(typeof(TimeOnly), timeOnly.Ticks),
                TimeSpan timeSpan => NewFromTicks(typeof(TimeSpan), timeSpan.Ticks),

                _ => Expression.Constant(value)
            },
            typeof(object));

    private static NewExpression NewFromTicks(Type type, long ticks)
        => Expression.New(type.GetConstructor([typeof(long)])!, Expression.Constant(ticks));
}
