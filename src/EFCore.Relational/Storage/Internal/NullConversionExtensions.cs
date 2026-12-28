// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Diagnostics.CodeAnalysis;

namespace Microsoft.EntityFrameworkCore.Storage.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public static class NullConversionExtensions
{
    /// <summary>
    ///     Whether a value that is not <see langword="null" /> may be stored as null.
    /// </summary>
    /// <remarks>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </remarks>
    public static bool MayConvertToNull([NotNullWhen(true)] this ValueConverter? converter)
        => converter is { ConvertsNulls: true } && converter.ProviderClrType.IsNullableType();

    /// <summary>
    ///     Whether a null that is read is passed to the converter. A null can't be a value of a provider type that isn't
    ///     nullable, so it isn't a stored value but a missing one, such as a column of an entity that a left join didn't find:
    ///     it is read as <see langword="null" /> where the model type allows it.
    /// </summary>
    /// <remarks>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </remarks>
    public static bool ConvertsNullTo([NotNullWhen(true)] this ValueConverter? converter, Type modelType)
        => converter is { ConvertsNulls: true }
            && (converter.ProviderClrType.IsNullableType() || !modelType.IsNullableType());

    /// <summary>
    ///     Whether the values of the property may be stored as null, which a converter that converts nulls decides instead of
    ///     whether the property is nullable.
    /// </summary>
    /// <remarks>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </remarks>
    public static bool IsProviderValueNullable(this IReadOnlyProperty property)
        => property.GetValueConverter() is { ConvertsNulls: true } converter && !property.IsKey()
            ? converter.ProviderClrType.IsNullableType()
            : property.IsNullable;
}
