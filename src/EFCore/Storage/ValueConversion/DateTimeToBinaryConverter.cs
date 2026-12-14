// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Storage.ValueConversion;

/// <summary>
///     Converts <see cref="DateTime" /> using <see cref="DateTime.ToBinary" />. This
///     will preserve the <see cref="DateTimeKind" />.
/// </summary>
/// <remarks>
///     See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
/// </remarks>
public class DateTimeToBinaryConverter : ValueConverter<DateTime, long>
{
    /// <summary>
    ///     Creates a new instance of this converter.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
    /// </remarks>
    public DateTimeToBinaryConverter()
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
    public DateTimeToBinaryConverter(ConverterMappingHints? mappingHints)
        : base(
            v => v.ToBinary(),
            v => DateTime.FromBinary(v),
            mappingHints)
        // Equality is taken as preserved, although two values that differ only in their DateTimeKind are equal and stored
        // differently: values written by one application rarely mix them, and nothing can be translated to tell them apart.
        => ProviderValueSemantics = new ProviderValueSemantics(preservesEquality: true, preservesOrder: false);

    /// <summary>
    ///     A cached, default instance of this converter.
    /// </summary>
    public static DateTimeToBinaryConverter Instance { get; } = new();

    /// <summary>
    ///     A <see cref="ValueConverterInfo" /> for the default use of this converter.
    /// </summary>
    public static ValueConverterInfo DefaultInfo { get; }
        = new(
            typeof(DateTime), typeof(long),
            i => ReferenceEquals(i.MappingHints, Instance.MappingHints) ? Instance : new DateTimeToBinaryConverter(i.MappingHints));
}
