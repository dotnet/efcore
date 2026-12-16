// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore.Infrastructure.Internal;

namespace Microsoft.EntityFrameworkCore.Cosmos.Storage.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public class CosmosStructuralTypeSerializerProvider : ICosmosStructuralTypeSerializerProvider
{
    private readonly ICoreSingletonOptions _coreOptions;
    private readonly ConditionalWeakTable<ITypeBase, CosmosStructuralTypeSerializer> _serializers = new();

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public CosmosStructuralTypeSerializerProvider()
#pragma warning disable EF1001 // Internal EF Core API usage.
        : this(new CoreSingletonOptions())
#pragma warning restore EF1001 // Internal EF Core API usage.
    {
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public CosmosStructuralTypeSerializerProvider(ICoreSingletonOptions coreOptions)
        => _coreOptions = coreOptions;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual CosmosStructuralTypeSerializer Get(ITypeBase structuralType)
        => _serializers.GetValue(
            structuralType,
            type => new CosmosStructuralTypeSerializer(this, type, _coreOptions.JsonWriterOptions));
}
