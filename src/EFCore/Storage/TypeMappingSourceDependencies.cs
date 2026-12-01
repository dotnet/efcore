// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Infrastructure.Internal;
using Microsoft.EntityFrameworkCore.Storage.Json;

namespace Microsoft.EntityFrameworkCore.Storage;

/// <summary>
///     <para>
///         Service dependencies parameter class for <see cref="TypeMappingSourceBase" />
///     </para>
///     <para>
///         This type is typically used by database providers (and other extensions). It is generally
///         not used in application code.
///     </para>
/// </summary>
/// <remarks>
///     <para>
///         Do not construct instances of this class directly from either provider or application code as the
///         constructor signature may change as new dependencies are added. Instead, use this type in
///         your constructor so that an instance will be created and injected automatically by the
///         dependency injection container. To create an instance with some dependent services replaced,
///         first resolve the object from the dependency injection container, then replace selected
///         services using the C# 'with' operator. Do not call the constructor at any point in this process.
///     </para>
///     <para>
///         The service lifetime is <see cref="ServiceLifetime.Singleton" />.
///         This means a single instance of each service is used by many <see cref="DbContext" /> instances.
///         The implementation must be thread-safe.
///         This service cannot depend on services registered as <see cref="ServiceLifetime.Scoped" />.
///     </para>
/// </remarks>
public sealed record TypeMappingSourceDependencies
{
    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    /// <remarks>
    ///     Do not call this constructor directly from either provider or application code as it may change
    ///     as new dependencies are added. Instead, use this type in your constructor so that an instance
    ///     will be created and injected automatically by the dependency injection container. To create
    ///     an instance with some dependent services replaced, first resolve the object from the dependency
    ///     injection container, then replace selected services using the C# 'with' operator. Do not call
    ///     the constructor at any point in this process.
    /// </remarks>
    [EntityFrameworkInternal]
    public TypeMappingSourceDependencies(
        IValueConverterSelector valueConverterSelector,
        IJsonValueReaderWriterSource jsonValueReaderWriterSource,
        IEnumerable<ITypeMappingSourcePlugin> plugins)
        : this(valueConverterSelector, jsonValueReaderWriterSource, plugins, new CoreSingletonOptions())
    {
    }

    /// <summary>
    ///     Creates the dependencies for a type mapping source.
    /// </summary>
    /// <param name="valueConverterSelector">The value converter selector.</param>
    /// <param name="jsonValueReaderWriterSource">The JSON reader/writer source.</param>
    /// <param name="plugins">The type mapping plugins.</param>
    /// <param name="coreOptions">The core singleton options.</param>
    [EntityFrameworkInternal]
    public TypeMappingSourceDependencies(
        IValueConverterSelector valueConverterSelector,
        IJsonValueReaderWriterSource jsonValueReaderWriterSource,
        IEnumerable<ITypeMappingSourcePlugin> plugins,
        ICoreSingletonOptions coreOptions)
    {
        ValueConverterSelector = valueConverterSelector;
        JsonValueReaderWriterSource = jsonValueReaderWriterSource;
        Plugins = plugins;
        CoreOptions = coreOptions;
    }

    /// <summary>
    ///     The registry of known <see cref="ValueConverter" />s.
    /// </summary>
    public IValueConverterSelector ValueConverterSelector { get; init; }

    /// <summary>
    ///     Used to find the <see cref="JsonValueReaderWriter{TValue}" /> for a type.
    /// </summary>
    public IJsonValueReaderWriterSource JsonValueReaderWriterSource { get; }

    /// <summary>
    ///     Gets the plugins.
    /// </summary>
    public IEnumerable<ITypeMappingSourcePlugin> Plugins { get; init; }

    /// <summary>
    ///     The core singleton options.
    /// </summary>
    public ICoreSingletonOptions CoreOptions { get; init; }
}
