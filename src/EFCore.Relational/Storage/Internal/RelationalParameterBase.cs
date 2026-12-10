// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Storage.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public abstract class RelationalParameterBase : IRelationalParameter
{
    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected RelationalParameterBase(string invariantName)
        => InvariantName = invariantName;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual string InvariantName { get; }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public abstract void AddDbParameter(DbCommand command, object? value, DbContext? context = null);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual void AddDbParameter(
        DbCommand command, IReadOnlyDictionary<string, object?>? parameterValues, DbContext? context = null)
    {
        if (parameterValues is not null && parameterValues.TryGetValue(InvariantName, out var parameterValue))
        {
            AddDbParameter(command, parameterValue, context);
        }
        else
        {
            throw new InvalidOperationException(
                RelationalStrings.MissingParameterValue(InvariantName));
        }
    }

    /// <inheritdoc />
    void IRelationalParameter.AddDbParameter(DbCommand command, object? value)
        => AddDbParameter(command, value);

    /// <inheritdoc />
    void IRelationalParameter.AddDbParameter(DbCommand command, IReadOnlyDictionary<string, object?>? parameterValues)
        => AddDbParameter(command, parameterValues);
}
