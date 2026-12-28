// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Storage.ValueConversion.Internal;

namespace Microsoft.EntityFrameworkCore.Storage.ValueConversion;

/// <summary>
///     Converts <see cref="DateTime" /> to and from strings.
/// </summary>
/// <remarks>
///     See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
/// </remarks>
public class DateTimeToStringConverter : StringDateTimeConverter<DateTime, string>
{
    /// <summary>
    ///     Creates a new instance of this converter.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
    /// </remarks>
    public DateTimeToStringConverter()
        : this(null)
    {
    }

    /// <summary>
    ///     Creates a new instance of this converter.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
    /// </remarks>
    /// <param name="mappingHints">
    ///     Hints that can be used by the <see cref="ITypeMappingSource" /> to create data types with appropriate
    ///     facets for the converted data.
    /// </param>
    public DateTimeToStringConverter(ConverterMappingHints? mappingHints)
        : base(
            ToString(),
            ToDateTime(),
            DefaultHints.With(mappingHints),
            new ProviderValueSemantics(preservesEquality: true, preservesOrder: true, ProviderValueFormat.InvariantText))
    {
    }

    /// <summary>
    ///     A cached, default instance of this converter.
    /// </summary>
    public static DateTimeToStringConverter Instance { get; } = new();

    /// <summary>
    ///     A <see cref="ValueConverterInfo" /> for the default use of this converter.
    /// </summary>
    public static ValueConverterInfo DefaultInfo { get; }
        = new(
            typeof(DateTime), typeof(string),
            i => ReferenceEquals(i.MappingHints, Instance.MappingHints) ? Instance : new DateTimeToStringConverter(i.MappingHints),
            DefaultHints);
}
