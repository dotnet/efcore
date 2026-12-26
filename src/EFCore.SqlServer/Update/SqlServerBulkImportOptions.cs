// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Update;

/// <summary>
///     SQL Server–specific options for configuring bulk import operations.
/// </summary>
public record SqlServerBulkImportOptions : BulkImportOptions
{
    /// <summary>
    ///     Default SQL Server bulk import options instance.
    /// </summary>
    public new static SqlServerBulkImportOptions Default { get; } = new();

    /// <summary>
    ///     Whether to obtain a table lock for the duration of the bulk copy operation.
    /// </summary>
    public bool TableLock { get; init; }

    /// <summary>
    ///     Whether insert triggers should be executed for the imported entities.
    /// </summary>
    public bool FireTriggers { get; init; }
}
