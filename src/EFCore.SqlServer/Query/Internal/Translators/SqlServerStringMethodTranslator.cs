// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.SqlServer.Infrastructure.Internal;
using ExpressionExtensions = Microsoft.EntityFrameworkCore.Query.ExpressionExtensions;

// ReSharper disable once CheckNamespace
namespace Microsoft.EntityFrameworkCore.SqlServer.Query.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public class SqlServerStringMethodTranslator(
    ISqlExpressionFactory sqlExpressionFactory,
    ISqlServerSingletonOptions sqlServerSingletonOptions)
    : IMethodCallTranslator
{
    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual SqlExpression? Translate(
        SqlExpression? instance,
        MethodInfo method,
        IReadOnlyList<SqlExpression> arguments,
        IDiagnosticsLogger<DbLoggerCategory.Query> logger)
        => method.DeclaringType == typeof(string)
            ? instance is not null
                ? method.Name switch
                {
                    nameof(string.IndexOf) when arguments is [var search]
                        => TranslateIndexOf(instance, method, search, null),
                    nameof(string.IndexOf) when arguments is [var search, var startIndex] && startIndex.Type == typeof(int)
                        => TranslateIndexOf(instance, method, search, startIndex),

                    nameof(string.Replace) when arguments is [var oldValue, var newValue]
                        => TranslateReplace(instance, method, oldValue, newValue),

                    nameof(string.ToLower) when arguments is []
                        => sqlExpressionFactory.Function(
                            "LOWER", [instance], nullable: true,
                            argumentsPropagateNullability: Statics.TrueArrays[1],
                            method.ReturnType, instance.TypeMapping),
                    nameof(string.ToUpper) when arguments is []
                        => sqlExpressionFactory.Function(
                            "UPPER", [instance], nullable: true,
                            argumentsPropagateNullability: Statics.TrueArrays[1],
                            method.ReturnType, instance.TypeMapping),

                    nameof(string.Substring) when arguments is [var startIndex]
                        => TranslateSubstring(instance, method, startIndex, length: null),
                    nameof(string.Substring) when arguments is [var startIndex, var length]
                        => TranslateSubstring(instance, method, startIndex, length),

                    // There's single-parameter LTRIM/RTRIM for all versions (trims whitespace), but starting with SQL Server 2022 there's
                    // also an overload that accepts the characters to trim.
                    nameof(string.TrimStart) => TranslateTrimStartEnd(instance, arguments, "LTRIM"),
                    nameof(string.TrimEnd) => TranslateTrimStartEnd(instance, arguments, "RTRIM"),
                    nameof(string.Trim) => TranslateTrim(instance, arguments),

                    _ => null
                }
                : method.Name switch
                {
                    nameof(string.IsNullOrEmpty) when arguments is [var argument]
                        => sqlExpressionFactory.OrElse(
                            sqlExpressionFactory.IsNull(argument),
                            sqlExpressionFactory.Like(
                                argument,
                                sqlExpressionFactory.Constant(string.Empty))),

                    nameof(string.IsNullOrWhiteSpace) when arguments is [var argument]
                        => sqlExpressionFactory.OrElse(
                            sqlExpressionFactory.IsNull(argument),
                            sqlExpressionFactory.Equal(
                                argument,
                                sqlExpressionFactory.Constant(string.Empty, argument.TypeMapping))),

                    _ => null
                }
            : method.DeclaringType == typeof(Enumerable)
            && method.IsGenericMethod
            && arguments is [var source]
            && source.Type == typeof(string)
                ? method.Name switch
                {
                    nameof(Enumerable.FirstOrDefault)
                        => sqlExpressionFactory.Function(
                            "SUBSTRING",
                            [source, sqlExpressionFactory.Constant(1), sqlExpressionFactory.Constant(1)],
                            nullable: true,
                            argumentsPropagateNullability: Statics.TrueArrays[3],
                            method.ReturnType),

                    nameof(Enumerable.LastOrDefault)
                        => sqlExpressionFactory.Function(
                            "SUBSTRING",
                            [
                                source,
                                sqlExpressionFactory.Function(
                                    "LEN", [source], nullable: true,
                                    argumentsPropagateNullability: Statics.TrueArrays[1],
                                    typeof(int)),
                                sqlExpressionFactory.Constant(1)
                            ],
                            nullable: true,
                            argumentsPropagateNullability: Statics.TrueArrays[3],
                            method.ReturnType),

                    _ => null
                }
                : method.DeclaringType == typeof(SqlServerDbFunctionsExtensions)
                && method.Name == nameof(SqlServerDbFunctionsExtensions.PatIndex)
                && arguments is [_, var pattern, var expression]
                    ? sqlExpressionFactory.Function(
                        "PATINDEX",
                        [pattern, expression],
                        nullable: true,
                        argumentsPropagateNullability: Statics.TrueArrays[2],
                        method.ReturnType)
                    : null;

    private SqlExpression TranslateReplace(
        SqlExpression instance,
        MethodInfo method,
        SqlExpression oldValue,
        SqlExpression newValue)
    {
        var stringTypeMapping = InferStringTypeMapping(instance, oldValue, newValue);

        instance = sqlExpressionFactory.ApplyTypeMapping(instance, stringTypeMapping);
        oldValue = ApplyStringTypeMapping(oldValue, stringTypeMapping);
        newValue = ApplyStringTypeMapping(newValue, stringTypeMapping);

        return sqlExpressionFactory.Function(
            "REPLACE",
            [instance, oldValue, newValue],
            nullable: true,
            argumentsPropagateNullability: Statics.TrueArrays[3],
            method.ReturnType,
            stringTypeMapping);
    }

    private SqlExpression TranslateSubstring(
        SqlExpression instance,
        MethodInfo method,
        SqlExpression startIndex,
        SqlExpression? length)
        => sqlExpressionFactory.Function(
            "SUBSTRING",
            [
                instance,
                sqlExpressionFactory.Add(startIndex, sqlExpressionFactory.Constant(1)),
                length
                ?? sqlExpressionFactory.Function(
                    "LEN", [instance], nullable: true,
                    argumentsPropagateNullability: Statics.TrueArrays[1],
                    typeof(int))
            ],
            nullable: true,
            argumentsPropagateNullability: Statics.TrueArrays[3],
            method.ReturnType,
            instance.TypeMapping);

    private SqlExpression? TranslateTrimStartEnd(SqlExpression instance, IReadOnlyList<SqlExpression> arguments, string functionName)
        => arguments switch
        {
            // No args or empty char[] constant - whitespace trim, always supported
            [] or [SqlConstantExpression { Value: char[] { Length: 0 } }]
                => ProcessTrim(instance, arguments, functionName),

            // Char or char[] argument - requires SQL Server 2022+ (compatibility level 160)
            [_] when (sqlServerSingletonOptions.EngineType == SqlServerEngineType.SqlServer
                    && sqlServerSingletonOptions.SqlServerCompatibilityLevel >= 160)
                || (sqlServerSingletonOptions.EngineType == SqlServerEngineType.AzureSql
                    && sqlServerSingletonOptions.AzureSqlCompatibilityLevel >= 160)
                || sqlServerSingletonOptions.EngineType == SqlServerEngineType.AzureSynapse
                => ProcessTrim(instance, arguments, functionName),

            _ => null
        };

    private SqlExpression? TranslateTrim(SqlExpression instance, IReadOnlyList<SqlExpression> arguments)
        => arguments switch
        {
            // No args or empty char[] constant - whitespace trim, always supported
            [] or [SqlConstantExpression { Value: char[] { Length: 0 } }]
                => sqlExpressionFactory.Function(
                    "LTRIM",
                    [
                        sqlExpressionFactory.Function(
                            "RTRIM", [instance], nullable: true,
                            argumentsPropagateNullability: Statics.TrueArrays[1],
                            instance.Type, instance.TypeMapping)
                    ],
                    nullable: true,
                    argumentsPropagateNullability: Statics.TrueArrays[1],
                    instance.Type,
                    instance.TypeMapping),

            // Char or char[] argument - TRIM(characters FROM string) requires SQL Server 2017+ (compatibility level 140).
            // SqlServerQuerySqlGenerator generates this syntax for a TRIM function with two arguments.
            [_] when (sqlServerSingletonOptions.EngineType == SqlServerEngineType.SqlServer
                    && sqlServerSingletonOptions.SqlServerCompatibilityLevel >= 140)
                || (sqlServerSingletonOptions.EngineType == SqlServerEngineType.AzureSql
                    && sqlServerSingletonOptions.AzureSqlCompatibilityLevel >= 140)
                || sqlServerSingletonOptions.EngineType == SqlServerEngineType.AzureSynapse
                => ProcessTrim(instance, arguments, "TRIM"),

            _ => null
        };

    private SqlExpression TranslateIndexOf(
        SqlExpression instance,
        MethodInfo method,
        SqlExpression searchExpression,
        SqlExpression? startIndex)
    {
        var stringTypeMapping = InferStringTypeMapping(instance, searchExpression)
            ?? sqlExpressionFactory.ApplyDefaultTypeMapping(instance)!.TypeMapping!;
        searchExpression = ApplyStringTypeMapping(searchExpression, stringTypeMapping);

        instance = sqlExpressionFactory.ApplyTypeMapping(instance, stringTypeMapping);

        var charIndexArguments = new List<SqlExpression> { searchExpression, instance };

        if (startIndex is not null)
        {
            charIndexArguments.Add(
                startIndex is SqlConstantExpression { Value: int constantStartIndex }
                    ? sqlExpressionFactory.Constant(constantStartIndex + 1, typeof(int))
                    : sqlExpressionFactory.Add(startIndex, sqlExpressionFactory.Constant(1)));
        }

        var argumentsPropagateNullability = Enumerable.Repeat(true, charIndexArguments.Count);

        SqlExpression charIndexExpression;
        var storeType = stringTypeMapping.StoreType;
        if (string.Equals(storeType, "nvarchar(max)", StringComparison.OrdinalIgnoreCase)
            || string.Equals(storeType, "varchar(max)", StringComparison.OrdinalIgnoreCase))
        {
            charIndexExpression = sqlExpressionFactory.Function(
                "CHARINDEX",
                charIndexArguments,
                nullable: true,
                argumentsPropagateNullability,
                typeof(long));

            charIndexExpression = sqlExpressionFactory.Convert(charIndexExpression, typeof(int));
        }
        else
        {
            charIndexExpression = sqlExpressionFactory.Function(
                "CHARINDEX",
                charIndexArguments,
                nullable: true,
                argumentsPropagateNullability,
                method.ReturnType);
        }

        // If the pattern is an empty string, we need to special case to return the starting position (0 by default), as .NET does: CHARINDEX
        // returns 0 for an empty pattern regardless of its start location, which we'd subtract to -1. Handle separately for constant and
        // non-constant patterns.
        if (searchExpression is SqlConstantExpression { Value: "" })
        {
            return sqlExpressionFactory.Case(
                [new CaseWhenClause(sqlExpressionFactory.IsNotNull(instance), startIndex ?? sqlExpressionFactory.Constant(0))],
                elseResult: null
            );
        }

        // Use LIKE rather than equality to detect the empty pattern: SQL Server ignores trailing spaces in equality comparisons, so a
        // whitespace-only pattern would be treated as empty (as in the Contains translation, see #19402).
        var offsetExpression = searchExpression is SqlConstantExpression
            ? sqlExpressionFactory.Constant(1)
            : sqlExpressionFactory.Case(
                [
                    new CaseWhenClause(
                        sqlExpressionFactory.Like(
                            searchExpression,
                            sqlExpressionFactory.Constant(string.Empty, stringTypeMapping)),
                        startIndex is null ? sqlExpressionFactory.Constant(0) : sqlExpressionFactory.Negate(startIndex))
                ],
                sqlExpressionFactory.Constant(1));

        return sqlExpressionFactory.Subtract(charIndexExpression, offsetExpression);
    }

    // A char argument's type mapping (e.g. that of a char column) can't be applied to the string instance, so use the instance's
    // default string type mapping instead.
    private RelationalTypeMapping? InferStringTypeMapping(SqlExpression instance, params SqlExpression[] arguments)
        => arguments.Any(a => a.Type == typeof(char))
            ? sqlExpressionFactory.ApplyDefaultTypeMapping(instance).TypeMapping
            : ExpressionExtensions.InferTypeMapping([instance, .. arguments]);

    // SQL Server has no char type, so char arguments are translated with the string type mapping instead of CharTypeMapping
    private SqlExpression ApplyStringTypeMapping(SqlExpression expression, RelationalTypeMapping? stringTypeMapping)
        => expression switch
        {
            // A char constant is inlined as a string literal with the string's type mapping (e.g. N'x'). CharTypeMapping's literal
            // has no N prefix, so a non-ASCII char would be best-fit mapped to the database's code page before the comparison
            // (e.g. 'ş' becomes 's'), returning wrong rows or replacing the wrong character.
            SqlConstantExpression { Value: char charValue }
                => sqlExpressionFactory.Constant(charValue.ToString(), stringTypeMapping),
            // A non-constant char (e.g. a parameter) is sent as a one-character string
            { Type: var type } when type == typeof(char) && stringTypeMapping is not null
                => sqlExpressionFactory.ApplyTypeMapping(
                    expression, (RelationalTypeMapping)stringTypeMapping.WithComposedConverter(new CharToStringConverter())),
            _ => sqlExpressionFactory.ApplyTypeMapping(expression, stringTypeMapping)
        };

    private SqlExpression? ProcessTrim(SqlExpression instance, IReadOnlyList<SqlExpression> arguments, string functionName)
    {
        SqlExpression? charactersToTrim = null;
        if (arguments.Count > 0)
        {
            switch (arguments[0])
            {
                case SqlConstantExpression { Value: char singleChar }:
                    charactersToTrim = sqlExpressionFactory.Constant(singleChar.ToString(), instance.TypeMapping);
                    break;

                case SqlConstantExpression { Value: char[] charArray }:
                    charactersToTrim = sqlExpressionFactory.Constant(new string(charArray), instance.TypeMapping);
                    break;

                case { Type: var argumentType } when argumentType == typeof(char):
                    // SQL Server has no char type, so a non-constant char (e.g. a parameter) is sent as a one-character string by
                    // composing a converter on the instance's string type mapping. Applying the string type mapping directly would
                    // send the value as nvarchar(max), which LTRIM/RTRIM/TRIM don't accept for the characters argument.
                    var stringTypeMapping = instance.TypeMapping ?? sqlExpressionFactory.ApplyDefaultTypeMapping(instance)!.TypeMapping!;
                    charactersToTrim = sqlExpressionFactory.ApplyTypeMapping(
                        arguments[0], (RelationalTypeMapping)stringTypeMapping.WithComposedConverter(new CharToStringConverter()));
                    break;

                default:
                    // A non-constant char[] can't be translated; returning null triggers client evaluation
                    // or a translation failure instead of silently dropping the argument.
                    return null;
            }
        }

        return sqlExpressionFactory.Function(
            functionName,
            arguments: charactersToTrim is null ? [instance] : [instance, charactersToTrim],
            nullable: true,
            argumentsPropagateNullability: Statics.TrueArrays[charactersToTrim is null ? 1 : 2],
            instance.Type,
            instance.TypeMapping);
    }
}
