// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Storage.ValueConversion.Internal;
using static System.Linq.Expressions.Expression;

namespace Microsoft.EntityFrameworkCore.Storage.ValueConversion;

/// <summary>
///     Converts <see cref="bool" /> values to and from two string values.
/// </summary>
/// <remarks>
///     See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
/// </remarks>
public class BoolToStringConverter : BoolToTwoValuesConverter<string>
{
    private static readonly MethodInfo StringToUpperInvariantMethod = typeof(string).GetMethod(nameof(string.ToUpperInvariant))!;
    private static readonly MethodInfo StringCharsMethod = typeof(string).GetMethod("get_Chars", [typeof(int)])!;
    private static readonly MethodInfo StringIsNullOrEmpty = typeof(string).GetMethod(nameof(string.IsNullOrEmpty), [typeof(string)])!;

    /// <summary>
    ///     Creates a new instance of this converter. A case-insensitive first character test is used
    ///     when converting from the store.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
    /// </remarks>
    /// <param name="falseValue">The string to use for <see langword="false" />.</param>
    /// <param name="trueValue">The string to use for <see langword="true" />.</param>
    /// <param name="mappingHints">
    ///     Hints that can be used by the <see cref="ITypeMappingSource" /> to create data types with appropriate
    ///     facets for the converted data.
    /// </param>
    public BoolToStringConverter(
        string falseValue,
        string trueValue,
        ConverterMappingHints? mappingHints = null)
        : base(
            Check.NotNull(falseValue),
            Check.NotNull(trueValue),
            FromProvider(trueValue),
            new ConverterMappingHints(size: Math.Max(falseValue.Length, trueValue.Length)).With(mappingHints),
            ProviderValueSemanticsFactory.ForBoolAsString(falseValue, trueValue))
    {
    }

    private static readonly ConverterMappingHints DefaultMappingHints = new(size: 1);

    /// <summary>
    ///     A cached, default instance of this converter.
    /// </summary>
    public static BoolToStringConverter Instance { get; } = new("0", "1", DefaultMappingHints);

    /// <summary>
    ///     A <see cref="ValueConverterInfo" /> for the default use of this converter.
    /// </summary>
    public static ValueConverterInfo DefaultInfo { get; }
        = new(
            typeof(bool),
            typeof(string),
            i => ReferenceEquals(i.MappingHints, DefaultMappingHints) ? Instance : new BoolToStringConverter("0", "1", i.MappingHints),
            DefaultMappingHints);

    private static Expression<Func<string, bool>> FromProvider(string trueValue)
    {
        // v => !string.IsNullOrEmpty(v) && (int)v.ToUpperInvariant()[0] == (int)trueValue.ToUpperInvariant()[0];
        var prm = Parameter(typeof(string), "v");
        var result = Lambda<Func<string, bool>>(
            AndAlso(
                Not(
                    Call(
                        StringIsNullOrEmpty,
                        prm)),
                Equal(
                    Convert(
                        Call(
                            Call(
                                prm,
                                StringToUpperInvariantMethod),
                            StringCharsMethod,
                            Constant(0)),
                        typeof(int)),
                    Convert(
                        Call(
                            Call(
                                Constant(trueValue),
                                StringToUpperInvariantMethod),
                            StringCharsMethod,
                            Constant(0)),
                        typeof(int)))),
            prm);

        return result;
    }
}
