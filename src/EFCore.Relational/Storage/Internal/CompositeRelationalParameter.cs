// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Storage.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public class CompositeRelationalParameter : RelationalParameterBase
{
    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public CompositeRelationalParameter(string invariantName, IReadOnlyList<IRelationalParameter> relationalParameters)
        : base(invariantName)
        => RelationalParameters = relationalParameters;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual IReadOnlyList<IRelationalParameter> RelationalParameters { get; }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public override void AddDbParameter(DbCommand command, object? value)
        => AddParameters(command, value, null);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs.
    /// </summary>
    public override void AddDbParameter(DbCommand command, object? value, DbContext? context)
        => AddParameters(command, value, context);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs.
    /// </summary>
    public override void AddDbParameter(DbCommand command, IReadOnlyDictionary<string, object?>? parameterValues, DbContext? context)
    {
        if (context == null)
        {
            AddDbParameter(command, parameterValues);
        }
        else if (parameterValues is not null && parameterValues.TryGetValue(InvariantName, out var value))
        {
            AddDbParameter(command, value, context);
        }
        else
        {
            throw new InvalidOperationException(RelationalStrings.MissingParameterValue(InvariantName));
        }
    }

    private void AddParameters(DbCommand command, object? value, DbContext? context)
    {
        if (value is not object[] innerValues)
        {
            throw new InvalidOperationException(RelationalStrings.ParameterNotObjectArray(InvariantName));
        }

        if (innerValues.Length < RelationalParameters.Count)
        {
            throw new InvalidOperationException(
                RelationalStrings.MissingParameterValue(RelationalParameters[innerValues.Length].InvariantName));
        }

        for (var i = 0; i < RelationalParameters.Count; i++)
        {
            RelationalParameters[i].AddDbParameter(command, innerValues[i], context);
        }
    }
}
