// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Storage.ValueConversion;

/// <summary>
///     Converts <see cref="TimeSpan" /> to and <see cref="TimeSpan.Ticks" />.
/// </summary>
/// <remarks>
///     See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
/// </remarks>
public class TimeSpanToTicksConverter : ValueConverter<TimeSpan, long>
{
    /// <summary>
    ///     Creates a new instance of this converter.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
    /// </remarks>
    public TimeSpanToTicksConverter()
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
    public TimeSpanToTicksConverter(ConverterMappingHints? mappingHints)
        : base(v => v.Ticks, v => new TimeSpan(v), mappingHints)
        => ProviderValueSemantics = new ProviderValueSemantics(preservesEquality: true, preservesOrder: true, ProviderValueFormat.Ticks);

    /// <summary>
    ///     A cached, default instance of this converter.
    /// </summary>
    public static TimeSpanToTicksConverter Instance { get; } = new();

    /// <summary>
    ///     A <see cref="ValueConverterInfo" /> for the default use of this converter.
    /// </summary>
    public static ValueConverterInfo DefaultInfo { get; }
        = new(
            typeof(TimeSpan), typeof(long),
            i => ReferenceEquals(i.MappingHints, Instance.MappingHints) ? Instance : new TimeSpanToTicksConverter(i.MappingHints));
}
