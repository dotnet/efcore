// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Storage.ValueConversion.Internal;

namespace Microsoft.EntityFrameworkCore.Storage.ValueConversion;

/// <summary>
///     Converts a <see cref="char" /> to and from a single-character <see cref="string" />.
/// </summary>
/// <remarks>
///     See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
/// </remarks>
public class CharToStringConverter : StringCharConverter<char, string>
{
    private static readonly ConverterMappingHints DefaultHints = new(size: 1);

    /// <summary>
    ///     Creates a new instance of this converter. This converter preserves order.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
    /// </remarks>
    public CharToStringConverter()
        : this(null)
    {
    }

    /// <summary>
    ///     Creates a new instance of this converter. This converter preserves order.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
    /// </remarks>
    /// <param name="mappingHints">
    ///     Hints that can be used by the <see cref="ITypeMappingSource" /> to create data types with appropriate
    ///     facets for the converted data.
    /// </param>
    public CharToStringConverter(ConverterMappingHints? mappingHints)
        : base(
            ToString(),
            ToChar(),
            DefaultHints.With(mappingHints))
        => ProviderValueSemantics = new ProviderValueSemantics(preservesEquality: true, preservesOrder: true);

    /// <summary>
    ///     A cached, default instance of this converter.
    /// </summary>
    public static CharToStringConverter Instance { get; } = new();

    /// <summary>
    ///     A <see cref="ValueConverterInfo" /> for the default use of this converter.
    /// </summary>
    public static ValueConverterInfo DefaultInfo { get; }
        = new(
            typeof(char), typeof(string),
            i => ReferenceEquals(i.MappingHints, Instance.MappingHints) ? Instance : new CharToStringConverter(i.MappingHints),
            DefaultHints);
}
