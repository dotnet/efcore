// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace Microsoft.EntityFrameworkCore.Query.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public static class DbFunctionSqlExpressionFactoryExtensions
{
    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static IReadOnlyList<SqlExpression> ApplyParameterTypeMappings(
        this ISqlExpressionFactory sqlExpressionFactory,
        IReadOnlyList<SqlExpression> arguments,
        IDbFunction function)
    {
        var mappedArguments = new SqlExpression[arguments.Count];
        for (var i = 0; i < mappedArguments.Length; i++)
        {
            var argument = arguments[i];

            // An argument that has a type mapping, such as a column, is passed as it is stored.
            // The type mapping of the parameter may be for another type when the function takes 'object'.
            mappedArguments[i] = argument.TypeMapping == null
                && function.Parameters[i].TypeMapping is { } typeMapping
                && typeMapping.ClrType != typeof(object)
                && typeMapping.ClrType.UnwrapNullableType().IsAssignableFrom(argument.Type.UnwrapNullableType())
                    ? sqlExpressionFactory.ApplyTypeMapping(argument, typeMapping)
                    : sqlExpressionFactory.ApplyDefaultTypeMapping(argument);
        }

        return mappedArguments;
    }
}
