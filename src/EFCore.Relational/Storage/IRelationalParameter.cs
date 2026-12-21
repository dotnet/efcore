// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Storage;

/// <summary>
///     <para>
///         A parameter in an <see cref="IRelationalCommand" />. Note that this interface just represents a
///         placeholder for a parameter and not the actual value. This is because the same command can be
///         reused multiple times with different parameter values.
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
public interface IRelationalParameter
{
    /// <summary>
    ///     The name of the parameter.
    /// </summary>
    string InvariantName { get; }

    /// <summary>
    ///     Adds the parameter as a <see cref="DbParameter" /> to a <see cref="DbCommand" />.
    /// </summary>
    /// <param name="command">The command to add the parameter to.</param>
    /// <param name="value">The value to be assigned to the parameter.</param>
    void AddDbParameter(DbCommand command, object? value);

    /// <summary>
    ///     Adds the parameter as a <see cref="DbParameter" /> to a <see cref="DbCommand" />.
    /// </summary>
    /// <param name="command">The command to add the parameter to.</param>
    /// <param name="parameterValues">The map of parameter values</param>
    void AddDbParameter(DbCommand command, IReadOnlyDictionary<string, object?>? parameterValues);

    /// <summary>
    ///     Adds the parameter with the current context, when available.
    /// </summary>
    /// <param name="command">The command to add the parameter to.</param>
    /// <param name="value">The value to be assigned to the parameter.</param>
    /// <param name="context">The current context, or <see langword="null" />.</param>
    void AddDbParameter(DbCommand command, object? value, DbContext? context = null)
        => AddDbParameter(command, value);

    /// <summary>
    ///     Adds the parameter with the current context, when available.
    /// </summary>
    /// <param name="command">The command to add the parameter to.</param>
    /// <param name="parameterValues">The map of parameter values.</param>
    /// <param name="context">The current context, or <see langword="null" />.</param>
    void AddDbParameter(DbCommand command, IReadOnlyDictionary<string, object?>? parameterValues, DbContext? context = null)
        => AddDbParameter(command, parameterValues);
}
