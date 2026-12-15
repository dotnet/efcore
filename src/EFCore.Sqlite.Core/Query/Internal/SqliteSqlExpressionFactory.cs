// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using ExpressionExtensions = Microsoft.EntityFrameworkCore.Query.ExpressionExtensions;

namespace Microsoft.EntityFrameworkCore.Sqlite.Query.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public class SqliteSqlExpressionFactory : SqlExpressionFactory
{
    private readonly RelationalTypeMapping _boolTypeMapping;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public SqliteSqlExpressionFactory(SqlExpressionFactoryDependencies dependencies)
        : base(dependencies)
        => _boolTypeMapping = dependencies.TypeMappingSource.FindMapping(typeof(bool), dependencies.Model)!;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static bool IsStoredAs(SqlExpression expression, Type type)
        // The SQL functions only understand the default text storage; e.g. a value converted to a number would be read as days.
        // The built-in string converters write that same text, but custom ones may use any format.
        => expression.TypeMapping?.Converter switch
        {
            null => (expression.TypeMapping?.ClrType ?? expression.Type).UnwrapNullableType() == type,
            TimeOnlyToStringConverter or DateOnlyToStringConverter or DateTimeToStringConverter => true,
            var converter => converter.ProviderClrType.UnwrapNullableType() == type
        };

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual SqlExpression Strftime(
        Type returnType,
        string format,
        SqlExpression timestring,
        IEnumerable<SqlExpression>? modifiers = null,
        RelationalTypeMapping? typeMapping = null)
    {
        modifiers ??= [];

        // If the inner call is another strftime then shortcut a double call
        if (timestring is SqlFunctionExpression { Name: "rtrim" } rtrimFunction
            && rtrimFunction.Arguments!.Count == 2
            && rtrimFunction.Arguments[0] is SqlFunctionExpression { Name: "rtrim" } rtrimFunction2
            && rtrimFunction2.Arguments!.Count == 2
            && rtrimFunction2.Arguments[0] is SqlFunctionExpression { Name: "strftime" } strftimeFunction
            && strftimeFunction.Arguments!.Count > 1)
        {
            // Use its timestring parameter directly in place of ours
            timestring = strftimeFunction.Arguments[1];

            // Prepend its modifier arguments (if any) to the current call
            modifiers = strftimeFunction.Arguments.Skip(2).Concat(modifiers);
        }

        if (timestring is SqlFunctionExpression { Name: "date" } dateFunction)
        {
            timestring = dateFunction.Arguments![0];
            modifiers = dateFunction.Arguments.Skip(1).Concat(modifiers);
        }

        var finalArguments = new[] { Constant(format), timestring }.Concat(modifiers);

        return Function(
            "strftime",
            finalArguments,
            nullable: true,
            argumentsPropagateNullability: finalArguments.Select(_ => true),
            returnType,
            typeMapping);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual SqlExpression Date(
        Type returnType,
        SqlExpression timestring,
        IEnumerable<SqlExpression>? modifiers = null,
        RelationalTypeMapping? typeMapping = null)
    {
        modifiers ??= [];

        if (timestring is SqlFunctionExpression { Name: "date" } dateFunction)
        {
            timestring = dateFunction.Arguments![0];
            modifiers = dateFunction.Arguments.Skip(1).Concat(modifiers);
        }

        var finalArguments = new[] { timestring }.Concat(modifiers);

        return Function(
            "date",
            finalArguments,
            nullable: true,
            argumentsPropagateNullability: finalArguments.Select(_ => true),
            returnType,
            typeMapping);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static bool IsStoredAsTimeSpan(SqlExpression timeSpan)
        // ef_ticks() only understands the default text storage; a value converted to a number would be read as days.
        => (timeSpan.TypeMapping?.Converter?.ProviderClrType ?? timeSpan.TypeMapping?.ClrType ?? timeSpan.Type)
            .UnwrapNullableType()
            == typeof(TimeSpan);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual SqlExpression EfTicks(SqlExpression timeSpan)
    {
        // TimeSpan is stored as text, so arithmetic and comparisons are done on its integer ticks; unwrapping
        // ef_timespan avoids a needless text round-trip in expressions like (a + b).Hours.
        var longTypeMapping = Dependencies.TypeMappingSource.FindMapping(typeof(long), Dependencies.Model);

        return timeSpan switch
        {
            SqlFunctionExpression { Name: "ef_timespan", Arguments: [var ticks] } => ticks,
            SqlConstantExpression { Value: TimeSpan constant } => Constant(constant.Ticks, longTypeMapping),
            _ => Function(
                "ef_ticks",
                [timeSpan],
                nullable: true,
                argumentsPropagateNullability: Statics.TrueArrays[1],
                typeof(long),
                longTypeMapping)
        };
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual SqlExpression EfTimeSpan(SqlExpression ticks, RelationalTypeMapping? typeMapping = null)
        => Function(
            "ef_timespan",
            [ticks],
            nullable: true,
            argumentsPropagateNullability: Statics.TrueArrays[1],
            typeof(TimeSpan),
            typeMapping ?? Dependencies.TypeMappingSource.FindMapping(typeof(TimeSpan), Dependencies.Model));

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual GlobExpression Glob(SqlExpression match, SqlExpression pattern)
    {
        var inferredTypeMapping = ExpressionExtensions.InferTypeMapping(match, pattern)
            ?? Dependencies.TypeMappingSource.FindMapping(match.Type, Dependencies.Model);

        match = ApplyTypeMapping(match, inferredTypeMapping);
        pattern = ApplyTypeMapping(pattern, inferredTypeMapping);

        return new GlobExpression(match, pattern, _boolTypeMapping);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual RegexpExpression Regexp(SqlExpression match, SqlExpression pattern)
    {
        var inferredTypeMapping = ExpressionExtensions.InferTypeMapping(match, pattern)
            ?? Dependencies.TypeMappingSource.FindMapping(match.Type, Dependencies.Model);

        match = ApplyTypeMapping(match, inferredTypeMapping);
        pattern = ApplyTypeMapping(pattern, inferredTypeMapping);

        return new RegexpExpression(match, pattern, _boolTypeMapping);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [return: NotNullIfNotNull(nameof(sqlExpression))]
    public override SqlExpression? ApplyTypeMapping(SqlExpression? sqlExpression, RelationalTypeMapping? typeMapping)
        => sqlExpression is not { TypeMapping: null }
            ? sqlExpression
            : sqlExpression switch
            {
                GlobExpression globExpression => ApplyTypeMappingOnGlob(globExpression),
                RegexpExpression regexpExpression => ApplyTypeMappingOnRegexp(regexpExpression),
                _ => base.ApplyTypeMapping(sqlExpression, typeMapping)
            };

    private SqlExpression ApplyTypeMappingOnGlob(GlobExpression globExpression)
    {
        var inferredTypeMapping = ExpressionExtensions.InferTypeMapping(globExpression.Match, globExpression.Pattern)
            ?? Dependencies.TypeMappingSource.FindMapping(globExpression.Match.Type, Dependencies.Model);

        var match = ApplyTypeMapping(globExpression.Match, inferredTypeMapping);
        var pattern = ApplyTypeMapping(globExpression.Pattern, inferredTypeMapping);

        return match != globExpression.Match || pattern != globExpression.Pattern || globExpression.TypeMapping != _boolTypeMapping
            ? new GlobExpression(match, pattern, _boolTypeMapping)
            : globExpression;
    }

    private SqlExpression? ApplyTypeMappingOnRegexp(RegexpExpression regexpExpression)
    {
        var inferredTypeMapping = ExpressionExtensions.InferTypeMapping(regexpExpression.Match, regexpExpression.Pattern)
            ?? Dependencies.TypeMappingSource.FindMapping(regexpExpression.Match.Type, Dependencies.Model);

        var match = ApplyTypeMapping(regexpExpression.Match, inferredTypeMapping);
        var pattern = ApplyTypeMapping(regexpExpression.Pattern, inferredTypeMapping);

        return match != regexpExpression.Match || pattern != regexpExpression.Pattern || regexpExpression.TypeMapping != _boolTypeMapping
            ? new RegexpExpression(match, pattern, _boolTypeMapping)
            : regexpExpression;
    }
}
