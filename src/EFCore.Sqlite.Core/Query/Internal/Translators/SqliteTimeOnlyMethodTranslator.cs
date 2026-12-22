// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Sqlite.Storage.Internal;
using ExpressionExtensions = Microsoft.EntityFrameworkCore.Query.ExpressionExtensions;

// ReSharper disable once CheckNamespace
namespace Microsoft.EntityFrameworkCore.Sqlite.Query.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public class SqliteTimeOnlyMethodTranslator(SqliteSqlExpressionFactory sqlExpressionFactory) : IMethodCallTranslator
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
    {
        if (method.DeclaringType != typeof(TimeOnly))
        {
            return null;
        }

        // IsBetween infers a common mapping from all three operands before applying defaults.
        if (instance is not null && method.Name == nameof(TimeOnly.IsBetween))
        {
            return IsBetween(instance, arguments);
        }

        // Unmapped parameters get their default mapping first, which may carry a converter.
        if (instance is not null)
        {
            instance = sqlExpressionFactory.ApplyDefaultTypeMapping(instance);
        }

        return (instance, method.Name, arguments) switch
        {
            (not null, _, _) when !SqliteSqlExpressionFactory.IsStoredAs(instance, typeof(TimeOnly)) => null,

            (not null, nameof(TimeOnly.AddHours), [var hours]) => AddTicks(instance, hours, TimeSpan.TicksPerHour),
            (not null, nameof(TimeOnly.AddMinutes), [var minutes]) => AddTicks(instance, minutes, TimeSpan.TicksPerMinute),
            (not null, nameof(TimeOnly.Add), [var timeSpan]) => Add(instance, sqlExpressionFactory.ApplyDefaultTypeMapping(timeSpan)),

            // Both are stored as the same text for times of day, so only the type changes. The default TimeSpan
            // mapping is applied first, since a converter on it would read that text in another format.
            (not null, nameof(TimeOnly.ToTimeSpan), []) => ToTimeSpan(
                sqlExpressionFactory.ApplyDefaultTypeMapping(sqlExpressionFactory.Convert(instance, typeof(TimeSpan)))),

            // strftime() only keeps milliseconds, so the conversion is done in .NET to preserve the full precision.
            (null, nameof(TimeOnly.FromDateTime), [var dateTime]) => FromDateTime(sqlExpressionFactory.ApplyDefaultTypeMapping(dateTime)),

            // Done in .NET so that a TimeSpan outside of a day fails like TimeOnly.FromTimeSpan, instead of producing invalid text.
            (null, nameof(TimeOnly.FromTimeSpan), [var timeSpan]) => FromTimeSpan(sqlExpressionFactory.ApplyDefaultTypeMapping(timeSpan)),

            _ => null
        };

        SqlExpression? FromDateTime(SqlExpression dateTime)
            => SqliteSqlExpressionFactory.IsStoredAs(dateTime, typeof(DateTime))
                ? sqlExpressionFactory.Function(
                    "ef_time",
                    [dateTime],
                    nullable: true,
                    argumentsPropagateNullability: Statics.TrueArrays[1],
                    typeof(TimeOnly),
                    // The function returns text, whatever the default TimeOnly mapping is.
                    SqliteTimeOnlyTypeMapping.Default)
                : null;

        SqlExpression? FromTimeSpan(SqlExpression timeSpan)
            => IsNativeTimeSpan(timeSpan)
                ? sqlExpressionFactory.Function(
                    "ef_time_from_timespan",
                    [timeSpan],
                    nullable: true,
                    argumentsPropagateNullability: Statics.TrueArrays[1],
                    typeof(TimeOnly),
                    SqliteTimeOnlyTypeMapping.Default)
                : null;

        SqlExpression? ToTimeSpan(SqlExpression timeSpan)
            => IsNativeTimeSpan(timeSpan) ? timeSpan : null;

        // ef_time_add wraps around midnight like TimeOnly.Add, for negative spans and spans longer than a day too.
        SqlExpression? Add(SqlExpression time, SqlExpression timeSpan)
            => IsNativeTimeSpan(timeSpan)
                ? sqlExpressionFactory.Function(
                    "ef_time_add",
                    [time, sqlExpressionFactory.EfTicks(timeSpan)],
                    nullable: true,
                    argumentsPropagateNullability: Statics.TrueArrays[2],
                    time.Type,
                    time.TypeMapping)
                : null;

        SqlExpression AddTicks(SqlExpression time, SqlExpression value, long ticksPerUnit)
        {
            // Matches .NET, which truncates the double to whole ticks and wraps around midnight.
            var ticks = value is SqlConstantExpression { Value: double constant }
                ? sqlExpressionFactory.Constant((long)(constant * ticksPerUnit))
                : sqlExpressionFactory.Convert(
                    sqlExpressionFactory.Multiply(value, sqlExpressionFactory.Constant((double)ticksPerUnit)),
                    typeof(long));

            return sqlExpressionFactory.Function(
                "ef_time_add",
                [time, sqlExpressionFactory.ApplyDefaultTypeMapping(ticks)],
                nullable: true,
                argumentsPropagateNullability: Statics.TrueArrays[2],
                time.Type,
                time.TypeMapping);
        }
    }

    private SqlExpression? IsBetween(SqlExpression instance, IReadOnlyList<SqlExpression> arguments)
    {
        // Each operand can be used more than once. Avoid duplicating subqueries or volatile expressions.
        if (instance is not (ColumnExpression or SqlConstantExpression or SqlParameterExpression)
            || arguments is not [ColumnExpression or SqlConstantExpression or SqlParameterExpression,
                ColumnExpression or SqlConstantExpression or SqlParameterExpression])
        {
            return null;
        }

        var typeMapping = ExpressionExtensions.InferTypeMapping(instance, arguments[0], arguments[1])
            ?? sqlExpressionFactory.ApplyDefaultTypeMapping(instance)!.TypeMapping;
        instance = sqlExpressionFactory.ApplyTypeMapping(instance, typeMapping);
        var start = sqlExpressionFactory.ApplyTypeMapping(arguments[0], typeMapping);
        var end = sqlExpressionFactory.ApplyTypeMapping(arguments[1], typeMapping);
        var nativeText = IsNativeText(instance) && IsNativeText(start) && IsNativeText(end);
        if (!nativeText && !(IsTicks(instance) && IsTicks(start) && IsTicks(end)))
        {
            // Even identical custom converters need not preserve chronological order.
            return null;
        }

        if (nativeText && (start is ColumnExpression || end is ColumnExpression))
        {
            // Stored bounds can parse to the same time even when their text sorts differently.
            return sqlExpressionFactory.Function(
                "ef_time_is_between",
                [instance, start, end],
                nullable: true,
                argumentsPropagateNullability: Statics.TrueArrays[3],
                typeof(bool));
        }

        var startKey = nativeText ? LowerBound(start) : start;
        var endKey = nativeText ? LowerBound(end) : end;
        var isAfterStart = sqlExpressionFactory.GreaterThanOrEqual(instance, startKey);
        var isBeforeEnd = sqlExpressionFactory.LessThan(instance, endKey);

        if (arguments is [SqlConstantExpression { Value: TimeOnly startValue }, SqlConstantExpression { Value: TimeOnly endValue }])
        {
            return startValue > endValue
                ? sqlExpressionFactory.OrElse(isAfterStart, isBeforeEnd)
                : sqlExpressionFactory.AndAlso(isAfterStart, isBeforeEnd);
        }

        return sqlExpressionFactory.OrElse(
            sqlExpressionFactory.AndAlso(
                sqlExpressionFactory.LessThanOrEqual(start, end),
                sqlExpressionFactory.AndAlso(isAfterStart, isBeforeEnd)),
            sqlExpressionFactory.AndAlso(
                sqlExpressionFactory.GreaterThan(start, end),
                sqlExpressionFactory.OrElse(isAfterStart, isBeforeEnd)));
    }

    // A converter can change the value even when it keeps the TimeSpan type, so only unconverted text is read as is.
    private static bool IsNativeTimeSpan(SqlExpression timeSpan)
        => timeSpan.TypeMapping?.Converter is null && SqliteSqlExpressionFactory.IsStoredAsTimeSpan(timeSpan);

    internal static bool IsNativeText(SqlExpression time)
        => time.TypeMapping is SqliteTimeOnlyTypeMapping { Converter: null, DbType: System.Data.DbType.Time } mapping
            && mapping.StoreType.Equals(SqliteTypeMappingSource.TextTypeName, StringComparison.OrdinalIgnoreCase);

    private static bool IsTicks(SqlExpression time)
        => time.TypeMapping is { Converter: TimeOnlyToTicksConverter } mapping
            && mapping.StoreType.Equals(SqliteTypeMappingSource.IntegerTypeName, StringComparison.OrdinalIgnoreCase);

    private SqlExpression LowerBound(SqlExpression time)
    {
        if (time is SqlConstantExpression { Value: TimeOnly value }
            && (value.Ticks % 10 != 0 || (value.Second != 0 && value.Ticks % TimeSpan.TicksPerSecond == 0)))
        {
            return time;
        }

        // For HH:mm[:ss[.fffffff]], stripping trailing zeros and separators gives a prefix which
        // sorts after every earlier time and at or before every spelling of this time.
        return sqlExpressionFactory.Function(
            "rtrim", [time, sqlExpressionFactory.Constant("0.:")],
            nullable: true, argumentsPropagateNullability: Statics.TrueFalse, typeof(TimeOnly), time.TypeMapping);
    }
}
