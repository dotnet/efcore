// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Data;

namespace Microsoft.EntityFrameworkCore.Storage;

/// <summary>
///     <para>
///         Represents the mapping between a JSON object and a database type.
///     </para>
///     <para>
///         This type is typically used by database providers (and other extensions). It is generally
///         not used in application code.
///     </para>
/// </summary>
/// <remarks>
///     See <see href="https://aka.ms/efcore-docs-providers">Implementation of database providers and extensions</see>
///     for more information and examples.
/// </remarks>
public abstract class StructuralJsonTypeMapping : RelationalTypeMapping
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="StructuralJsonTypeMapping" /> class.
    /// </summary>
    /// <param name="storeType">The name of the database type.</param>
    /// <param name="clrType">The .NET type.</param>
    /// <param name="dbType">The <see cref="DbType" /> to be used.</param>
    protected StructuralJsonTypeMapping(string storeType, Type clrType, DbType? dbType)
        : base(
            new RelationalTypeMappingParameters(
                json: true, new CoreTypeMappingParameters(clrType), storeType, dbType: dbType))
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="StructuralJsonTypeMapping" /> class.
    /// </summary>
    /// <param name="parameters">Parameter object for <see cref="RelationalTypeMapping" />.</param>
    protected StructuralJsonTypeMapping(RelationalTypeMappingParameters parameters)
        : base(parameters)
    {
    }

    /// <inheritdoc />
    protected override string GenerateNonNullSqlLiteral(object value)
        => throw new InvalidOperationException(
            RelationalStrings.MethodNeedsToBeImplementedInTheProvider);
}

/// <summary>
///     Use StructuralJsonTypeMapping instead for type mappings representing JSON structural types as opposed to JSON strings.
/// </summary>
[Obsolete("Use StructuralJsonTypeMapping instead for type mappings representing JSON structural types as opposed to JSON strings.")]
public class JsonTypeMapping;
