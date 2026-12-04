// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Migrations;

/// <summary>
///     Represents the conditions under which a lock is released implicitly.
/// </summary>
public enum LockReleaseBehavior
{
    /// <summary>
    ///     The lock is released when the transaction is committed or rolled back.
    /// </summary>
    /// <remarks>
    ///     Migrations with transaction-suppressed commands and a marked history command use a separate provider-created connection
    ///     to hold the lock. The default command executor uses this connection to update migration history. Custom executors must
    ///     preserve this behavior. If the history command is unmarked, the previous command execution behavior is retained.
    ///     Suppressed commands cannot be rolled back if a later command fails.
    ///     An explicitly supplied connection is not supported for the separate-connection behavior.
    ///     The connection string in the context options must match the active connection string.
    ///     The active connection must also use the database configured in the context options.
    /// </remarks>
    Transaction,

    /// <summary>
    ///     The lock is released when the connection is closed.
    /// </summary>
    Connection,

    /// <summary>
    ///     The lock can only be released explicitly.
    /// </summary>
    Explicit
}
