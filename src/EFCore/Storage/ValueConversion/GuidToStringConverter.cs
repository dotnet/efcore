// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Storage.ValueConversion.Internal;

namespace Microsoft.EntityFrameworkCore.Storage.ValueConversion;

/// <summary>
///     Converts a <see cref="Guid" /> to and from a <see cref="string" /> using the
///     standard "8-4-4-4-12" format./>.
/// </summary>
/// <remarks>
///     See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
/// </remarks>
public class GuidToStringConverter : StringGuidConverter<Guid, string>
{
    /// <summary>
    ///     Creates a new instance of this converter.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
    /// </remarks>
    public GuidToStringConverter()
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
    public GuidToStringConverter(ConverterMappingHints? mappingHints)
        : base(
            ToString(),
            ToGuid(),
            DefaultHints.With(mappingHints))
        => ProviderValueSemantics = new ProviderValueSemantics(preservesEquality: true, preservesOrder: true);

    /// <summary>
    ///     A cached, default instance of this converter.
    /// </summary>
    public static GuidToStringConverter Instance { get; } = new();

    /// <summary>
    ///     A <see cref="ValueConverterInfo" /> for the default use of this converter.
    /// </summary>
    public static ValueConverterInfo DefaultInfo { get; }
        = new(
            typeof(Guid), typeof(string),
            i => ReferenceEquals(i.MappingHints, Instance.MappingHints) ? Instance : new GuidToStringConverter(i.MappingHints),
            DefaultHints);
}
