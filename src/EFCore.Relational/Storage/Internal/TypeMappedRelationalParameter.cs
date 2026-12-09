// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Data;

namespace Microsoft.EntityFrameworkCore.Storage.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public class TypeMappedRelationalParameter : RelationalParameterBase
{
    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public TypeMappedRelationalParameter(
        string invariantName,
        string name,
        RelationalTypeMapping relationalTypeMapping,
        bool? nullable,
        ParameterDirection direction = ParameterDirection.Input)
        : base(invariantName)
    {
        Name = name;
        RelationalTypeMapping = relationalTypeMapping;
        IsNullable = nullable;
        Direction = direction;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual string Name { get; }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual ParameterDirection Direction { get; }

    // internal for testing
    internal RelationalTypeMapping RelationalTypeMapping { get; }

    // internal for testing
    internal bool? IsNullable { get; }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public override void AddDbParameter(DbCommand command, object? value)
        => command.Parameters.Add(
            RelationalTypeMapping.CreateParameter(command, Name, value, IsNullable, Direction));

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs.
    /// </summary>
    public override void AddDbParameter(DbCommand command, object? value, DbContext? context)
    {
        if (context == null || (RelationalTypeMapping.Converter is null && !RelationalTypeMapping.UsesJsonSerialization))
        {
            AddDbParameter(command, value);
            return;
        }

        var mapping = RelationalTypeMapping.BindContext(context);
        command.Parameters.Add(mapping.CreateParameter(command, Name, value, IsNullable, Direction));
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs.
    /// </summary>
    public override void AddDbParameter(DbCommand command, IReadOnlyDictionary<string, object?>? parameterValues, DbContext? context)
    {
        if (context == null
            || (RelationalTypeMapping.Converter is null && !RelationalTypeMapping.UsesJsonSerialization))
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
}
