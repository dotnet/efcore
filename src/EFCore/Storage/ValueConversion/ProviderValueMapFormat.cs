// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Diagnostics.CodeAnalysis;

namespace Microsoft.EntityFrameworkCore.Storage.ValueConversion;

/// <summary>
///     The provider values are a known, finite list, each standing for one model value.
/// </summary>
/// <remarks>
///     See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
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

        Entries = entries.ToList();
        OtherValuesFormat = otherValuesFormat;
        OtherValuesModelValue = otherValuesModelValue;

        foreach (var (providerValue, modelValue) in Entries)
        {
            Check.NotNull(providerValue, nameof(entries));
            Check.NotNull(modelValue, nameof(entries));
        }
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

    // The inner conversion keeps the type of a literal such as a byte, which generated code would otherwise box as an int.
    private static Expression Box(object value)
        => Expression.Convert(Expression.Convert(Expression.Constant(value), value.GetType()), typeof(object));
}
