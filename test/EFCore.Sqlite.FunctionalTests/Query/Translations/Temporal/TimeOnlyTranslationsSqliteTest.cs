// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore.TestModels.BasicTypesModel;

namespace Microsoft.EntityFrameworkCore.Query.Translations.Temporal;

public class TimeOnlyTranslationsSqliteTest : TimeOnlyTranslationsTestBase<BasicTypesQuerySqliteFixture>
{
    public TimeOnlyTranslationsSqliteTest(BasicTypesQuerySqliteFixture fixture, ITestOutputHelper testOutputHelper)
        : base(fixture)
    {
        Fixture.TestSqlLoggerFactory.Clear();
        Fixture.TestSqlLoggerFactory.SetTestOutputHelper(testOutputHelper);
    }

    public override async Task Hour()
    {
        await base.Hour();

        AssertSql(
            """
SELECT "b"."Id", "b"."Bool", "b"."Byte", "b"."ByteArray", "b"."DateOnly", "b"."DateTime", "b"."DateTimeOffset", "b"."Decimal", "b"."Double", "b"."Enum", "b"."FlagsEnum", "b"."Float", "b"."Guid", "b"."Int", "b"."Long", "b"."Short", "b"."String", "b"."TimeOnly", "b"."TimeSpan"
FROM "BasicTypesEntities" AS "b"
WHERE CAST(strftime('%H', "b"."TimeOnly") AS INTEGER) = 15
""");
    }

    public override async Task Minute()
    {
        await base.Minute();

        AssertSql(
            """
SELECT "b"."Id", "b"."Bool", "b"."Byte", "b"."ByteArray", "b"."DateOnly", "b"."DateTime", "b"."DateTimeOffset", "b"."Decimal", "b"."Double", "b"."Enum", "b"."FlagsEnum", "b"."Float", "b"."Guid", "b"."Int", "b"."Long", "b"."Short", "b"."String", "b"."TimeOnly", "b"."TimeSpan"
FROM "BasicTypesEntities" AS "b"
WHERE CAST(strftime('%M', "b"."TimeOnly") AS INTEGER) = 30
""");
    }

    public override async Task Second()
    {
        await base.Second();

        AssertSql(
            """
SELECT "b"."Id", "b"."Bool", "b"."Byte", "b"."ByteArray", "b"."DateOnly", "b"."DateTime", "b"."DateTimeOffset", "b"."Decimal", "b"."Double", "b"."Enum", "b"."FlagsEnum", "b"."Float", "b"."Guid", "b"."Int", "b"."Long", "b"."Short", "b"."String", "b"."TimeOnly", "b"."TimeSpan"
FROM "BasicTypesEntities" AS "b"
WHERE CAST(strftime('%S', "b"."TimeOnly") AS INTEGER) = 10
""");
    }

    public override async Task Millisecond()
    {
        await base.Millisecond();

        AssertSql(
            """
SELECT "b"."Id", "b"."Bool", "b"."Byte", "b"."ByteArray", "b"."DateOnly", "b"."DateTime", "b"."DateTimeOffset", "b"."Decimal", "b"."Double", "b"."Enum", "b"."FlagsEnum", "b"."Float", "b"."Guid", "b"."Int", "b"."Long", "b"."Short", "b"."String", "b"."TimeOnly", "b"."TimeSpan"
FROM "BasicTypesEntities" AS "b"
WHERE CAST(substr("b"."TimeOnly" || '0000000', 10, 3) AS INTEGER) = 123
""");
    }

    public override async Task Microsecond()
    {
        await base.Microsecond();

        AssertSql(
            """
SELECT "b"."Id", "b"."Bool", "b"."Byte", "b"."ByteArray", "b"."DateOnly", "b"."DateTime", "b"."DateTimeOffset", "b"."Decimal", "b"."Double", "b"."Enum", "b"."FlagsEnum", "b"."Float", "b"."Guid", "b"."Int", "b"."Long", "b"."Short", "b"."String", "b"."TimeOnly", "b"."TimeSpan"
FROM "BasicTypesEntities" AS "b"
WHERE CAST(substr("b"."TimeOnly" || '0000000', 13, 3) AS INTEGER) = 456
""");
    }

    public override async Task Nanosecond()
    {
        await base.Nanosecond();

        AssertSql(
            """
SELECT "b"."Id", "b"."Bool", "b"."Byte", "b"."ByteArray", "b"."DateOnly", "b"."DateTime", "b"."DateTimeOffset", "b"."Decimal", "b"."Double", "b"."Enum", "b"."FlagsEnum", "b"."Float", "b"."Guid", "b"."Int", "b"."Long", "b"."Short", "b"."String", "b"."TimeOnly", "b"."TimeSpan"
FROM "BasicTypesEntities" AS "b"
WHERE CAST(substr("b"."TimeOnly" || '0000000', 16, 1) AS INTEGER) * 100 = 400
""");
    }

    public override async Task AddHours()
    {
        await base.AddHours();

        AssertSql(
            """
SELECT "b"."Id", "b"."Bool", "b"."Byte", "b"."ByteArray", "b"."DateOnly", "b"."DateTime", "b"."DateTimeOffset", "b"."Decimal", "b"."Double", "b"."Enum", "b"."FlagsEnum", "b"."Float", "b"."Guid", "b"."Int", "b"."Long", "b"."Short", "b"."String", "b"."TimeOnly", "b"."TimeSpan"
FROM "BasicTypesEntities" AS "b"
WHERE ef_time_add("b"."TimeOnly", 108000000000) = '18:30:10'
""");
    }

    public override async Task AddMinutes()
    {
        await base.AddMinutes();

        AssertSql(
            """
SELECT "b"."Id", "b"."Bool", "b"."Byte", "b"."ByteArray", "b"."DateOnly", "b"."DateTime", "b"."DateTimeOffset", "b"."Decimal", "b"."Double", "b"."Enum", "b"."FlagsEnum", "b"."Float", "b"."Guid", "b"."Int", "b"."Long", "b"."Short", "b"."String", "b"."TimeOnly", "b"."TimeSpan"
FROM "BasicTypesEntities" AS "b"
WHERE ef_time_add("b"."TimeOnly", 1800000000) = '15:33:10'
""");
    }

    public override async Task Add_TimeSpan()
    {
        await base.Add_TimeSpan();

        AssertSql(
            """
SELECT "b"."Id", "b"."Bool", "b"."Byte", "b"."ByteArray", "b"."DateOnly", "b"."DateTime", "b"."DateTimeOffset", "b"."Decimal", "b"."Double", "b"."Enum", "b"."FlagsEnum", "b"."Float", "b"."Guid", "b"."Int", "b"."Long", "b"."Short", "b"."String", "b"."TimeOnly", "b"."TimeSpan"
FROM "BasicTypesEntities" AS "b"
WHERE ef_time_add("b"."TimeOnly", 108000000000) = '18:30:10'
""");
    }

    public override async Task IsBetween()
    {
        await base.IsBetween();

        AssertSql(
            """
SELECT "b"."Id", "b"."Bool", "b"."Byte", "b"."ByteArray", "b"."DateOnly", "b"."DateTime", "b"."DateTimeOffset", "b"."Decimal", "b"."Double", "b"."Enum", "b"."FlagsEnum", "b"."Float", "b"."Guid", "b"."Int", "b"."Long", "b"."Short", "b"."String", "b"."TimeOnly", "b"."TimeSpan"
FROM "BasicTypesEntities" AS "b"
WHERE "b"."TimeOnly" >= rtrim('14:00:00', '0.:') AND "b"."TimeOnly" < rtrim('16:00:00', '0.:')
""");
    }

    public override async Task IsBetween_midnight(bool async)
    {
        await base.IsBetween_midnight(async);

        AssertSql(
            """
SELECT "b"."Id"
FROM "BasicTypesEntities" AS "b"
WHERE "b"."TimeOnly" >= rtrim('22:00:00', '0.:') OR "b"."TimeOnly" < rtrim('02:00:00', '0.:')
""");
    }

    public override async Task IsBetween_parameters(bool async, int range)
    {
        await base.IsBetween_parameters(async, range);

        AssertSql(
            $$"""
@start='{{(range == 0 ? "14:00" : range == 3 ? "00:00" : "22:00")}}' (DbType = Time)
@end='{{(range == 0 ? "16:00" : range == 1 ? "02:00" : range == 3 ? "00:00" : "22:00")}}' (DbType = Time)

SELECT "b"."Id"
FROM "BasicTypesEntities" AS "b"
WHERE "b"."TimeOnly" >= rtrim(@start, '0.:') {{(range == 1 ? "OR" : "AND")}} "b"."TimeOnly" < rtrim(@end, '0.:')
""");
    }

    public override async Task IsBetween_boundaries(bool async)
    {
        await base.IsBetween_boundaries(async);

        AssertSql(
            """
SELECT "b"."Id", "b"."TimeOnly" >= '15:30:10' AND "b"."TimeOnly" < rtrim('16:00:00', '0.:') AS "Start", "b"."TimeOnly" >= rtrim('14:00:00', '0.:') AND "b"."TimeOnly" < '15:30:10' AS "End", "b"."TimeOnly" >= '15:30:10' OR "b"."TimeOnly" < rtrim('14:00:00', '0.:') AS "WrappedStart", "b"."TimeOnly" >= rtrim('16:00:00', '0.:') OR "b"."TimeOnly" < '15:30:10' AS "WrappedEnd", "b"."TimeOnly" >= '15:30:10' AND "b"."TimeOnly" < '15:30:10' AS "Empty"
FROM "BasicTypesEntities" AS "b"
""");
    }

    public override async Task IsBetween_precision(bool async)
    {
        await base.IsBetween_precision(async);

        AssertSql(
            """
SELECT "b"."Id", "b"."TimeOnly" >= '00:00:00.0102004' AND "b"."TimeOnly" < '00:00:00.0102005' AS "Start", "b"."TimeOnly" >= '00:00:00.0102003' AND "b"."TimeOnly" < '00:00:00.0102004' AS "End"
FROM "BasicTypesEntities" AS "b"
""");
    }

    public override async Task IsBetween_negated(bool async)
    {
        await base.IsBetween_negated(async);

        AssertSql(
            """
SELECT "b"."Id"
FROM "BasicTypesEntities" AS "b"
WHERE "b"."TimeOnly" < rtrim('22:00:00', '0.:') AND "b"."TimeOnly" >= rtrim('02:00:00', '0.:')
""");
    }

    [Theory]
    [InlineData(null, 9)]
    [InlineData(17, null)]
    [InlineData(null, null)]
    [InlineData(17, 9)]
    [InlineData(9, 17)]
    public void Nullable_TimeOnly_parameter_comparisons_in_projection(int? startHour, int? endHour)
    {
        using var context = Fixture.CreateContext();
        var compare = EF.CompileQuery((BasicTypesContext db, TimeOnly? start, TimeOnly? end) =>
            db.BasicTypesEntities.Where(b => b.Id == 0)
                .Select(b => new { After = start > end, AtMost = start <= end, NotAfter = !(start > end) }).Single());

        TimeOnly? start = startHour is int s ? new TimeOnly(s, 0) : null;
        TimeOnly? end = endHour is int e ? new TimeOnly(e, 0) : null;
        var actual = compare(context, start, end);
        Assert.Equal((start > end, start <= end, !(start > end)), (actual.After, actual.AtMost, actual.NotAfter));

        if (start is null || end is null)
        {
            var left = start is null ? "NULL" : "@start";
            var right = end is null ? "NULL" : "@end";
            var sql = Assert.Single(Fixture.TestSqlLoggerFactory.SqlStatements);
            Assert.Contains($"WHEN {left} > {right} THEN 1", sql);
            Assert.Contains($"WHEN {left} <= {right} THEN 1", sql);
            Assert.Contains($"WHEN {left} > {right} THEN 0", sql);
        }
    }

    public override async Task IsBetween_nullable(bool async)
    {
        await base.IsBetween_nullable(async);

        AssertSql(
            """
SELECT "n"."Id", "n"."TimeOnly" IS NOT NULL AND ("n"."TimeOnly" >= rtrim('22:00:00', '0.:') OR "n"."TimeOnly" < rtrim('02:00:00', '0.:')) AS "Inside", "n"."TimeOnly" IS NULL OR ("n"."TimeOnly" < rtrim('22:00:00', '0.:') AND "n"."TimeOnly" >= rtrim('02:00:00', '0.:')) AS "Outside"
FROM "NullableBasicTypesEntities" AS "n"
""");
    }

    public override async Task IsBetween_column_bounds(bool async)
    {
        await base.IsBetween_column_bounds(async);

        AssertSql(
            """
@time='00:00' (DbType = Time)

SELECT "b"."Id", ef_time_is_between(@time, "b"."TimeOnly", '16:00:00') AS "Start", ef_time_is_between(@time, '22:00:00', "b"."TimeOnly") AS "End"
FROM "BasicTypesEntities" AS "b"
""");
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    [InlineData(true, 1)]
    [InlineData(false, 2)]
    [InlineData(true, 2)]
    public async Task IsBetween_with_subquery(bool async, int position)
    {
        await AssertTranslationFailed(() => position switch
        {
            0 => AssertQuery(async, ss => ss.Set<BasicTypesEntity>().Where(b => ss.Set<BasicTypesEntity>()
                .Where(o => o.Id == b.Id).Select(o => o.TimeOnly).FirstOrDefault()
                .IsBetween(new TimeOnly(14, 0), new TimeOnly(16, 0)))),
            1 => AssertQuery(async, ss => ss.Set<BasicTypesEntity>().Where(b => b.TimeOnly.IsBetween(
                ss.Set<BasicTypesEntity>().Where(o => o.Id == b.Id).Select(o => o.TimeOnly).FirstOrDefault(), new TimeOnly(16, 0)))),
            _ => AssertQuery(async, ss => ss.Set<BasicTypesEntity>().Where(b => b.TimeOnly.IsBetween(
                new TimeOnly(14, 0), ss.Set<BasicTypesEntity>().Where(o => o.Id == b.Id).Select(o => o.TimeOnly).FirstOrDefault())))
        });

        AssertSql();
    }

    public override async Task Subtract()
    {
        // TimeSpan. Issue #18844.
        await AssertTranslationFailed(base.Subtract);

        AssertSql();
    }

    public override async Task FromDateTime_compared_to_property()
    {
        await base.FromDateTime_compared_to_property();

        AssertSql(
            """
SELECT "b"."Id", "b"."Bool", "b"."Byte", "b"."ByteArray", "b"."DateOnly", "b"."DateTime", "b"."DateTimeOffset", "b"."Decimal", "b"."Double", "b"."Enum", "b"."FlagsEnum", "b"."Float", "b"."Guid", "b"."Int", "b"."Long", "b"."Short", "b"."String", "b"."TimeOnly", "b"."TimeSpan"
FROM "BasicTypesEntities" AS "b"
WHERE ef_time("b"."DateTime") = "b"."TimeOnly"
""");
    }

    public override async Task FromDateTime_compared_to_parameter()
    {
        await base.FromDateTime_compared_to_parameter();

        AssertSql(
            """
@time='15:30' (DbType = Time)

SELECT "b"."Id", "b"."Bool", "b"."Byte", "b"."ByteArray", "b"."DateOnly", "b"."DateTime", "b"."DateTimeOffset", "b"."Decimal", "b"."Double", "b"."Enum", "b"."FlagsEnum", "b"."Float", "b"."Guid", "b"."Int", "b"."Long", "b"."Short", "b"."String", "b"."TimeOnly", "b"."TimeSpan"
FROM "BasicTypesEntities" AS "b"
WHERE ef_time("b"."DateTime") = @time
""");
    }

    public override async Task FromDateTime_compared_to_constant()
    {
        await base.FromDateTime_compared_to_constant();

        AssertSql(
            """
SELECT "b"."Id", "b"."Bool", "b"."Byte", "b"."ByteArray", "b"."DateOnly", "b"."DateTime", "b"."DateTimeOffset", "b"."Decimal", "b"."Double", "b"."Enum", "b"."FlagsEnum", "b"."Float", "b"."Guid", "b"."Int", "b"."Long", "b"."Short", "b"."String", "b"."TimeOnly", "b"."TimeSpan"
FROM "BasicTypesEntities" AS "b"
WHERE ef_time("b"."DateTime") = '15:30:10'
""");
    }

    public override async Task FromTimeSpan_compared_to_property()
    {
        await base.FromTimeSpan_compared_to_property();

        AssertSql(
            """
SELECT "b"."Id", "b"."Bool", "b"."Byte", "b"."ByteArray", "b"."DateOnly", "b"."DateTime", "b"."DateTimeOffset", "b"."Decimal", "b"."Double", "b"."Enum", "b"."FlagsEnum", "b"."Float", "b"."Guid", "b"."Int", "b"."Long", "b"."Short", "b"."String", "b"."TimeOnly", "b"."TimeSpan"
FROM "BasicTypesEntities" AS "b"
WHERE ef_time_from_timespan("b"."TimeSpan") < "b"."TimeOnly"
""");
    }

    public override async Task FromTimeSpan_compared_to_parameter()
    {
        await base.FromTimeSpan_compared_to_parameter();

        AssertSql(
            """
@time='01:02' (DbType = Time)

SELECT "b"."Id", "b"."Bool", "b"."Byte", "b"."ByteArray", "b"."DateOnly", "b"."DateTime", "b"."DateTimeOffset", "b"."Decimal", "b"."Double", "b"."Enum", "b"."FlagsEnum", "b"."Float", "b"."Guid", "b"."Int", "b"."Long", "b"."Short", "b"."String", "b"."TimeOnly", "b"."TimeSpan"
FROM "BasicTypesEntities" AS "b"
WHERE ef_time_from_timespan("b"."TimeSpan") = @time
""");
    }

    public override async Task Order_by_FromTimeSpan()
    {
        await base.Order_by_FromTimeSpan();

        AssertSql(
            """
SELECT "b"."Id", "b"."Bool", "b"."Byte", "b"."ByteArray", "b"."DateOnly", "b"."DateTime", "b"."DateTimeOffset", "b"."Decimal", "b"."Double", "b"."Enum", "b"."FlagsEnum", "b"."Float", "b"."Guid", "b"."Int", "b"."Long", "b"."Short", "b"."String", "b"."TimeOnly", "b"."TimeSpan"
FROM "BasicTypesEntities" AS "b"
ORDER BY ef_time_from_timespan("b"."TimeSpan")
""");
    }

    [Fact]
    public virtual async Task AddHours_wraps_around_midnight()
    {
        await AssertQuery(ss => ss.Set<BasicTypesEntity>().Where(b => b.TimeOnly.AddHours(10) == new TimeOnly(1, 30, 10)));

        AssertSql(
            """
SELECT "b"."Id", "b"."Bool", "b"."Byte", "b"."ByteArray", "b"."DateOnly", "b"."DateTime", "b"."DateTimeOffset", "b"."Decimal", "b"."Double", "b"."Enum", "b"."FlagsEnum", "b"."Float", "b"."Guid", "b"."Int", "b"."Long", "b"."Short", "b"."String", "b"."TimeOnly", "b"."TimeSpan"
FROM "BasicTypesEntities" AS "b"
WHERE ef_time_add("b"."TimeOnly", 360000000000) = '01:30:10'
""");
    }

    [Fact]
    public virtual async Task AddHours_negative_wraps_around_midnight()
    {
        await AssertQuery(ss => ss.Set<BasicTypesEntity>().Where(b => b.TimeOnly.AddHours(-25) == new TimeOnly(14, 30, 10)));

        AssertSql(
            """
SELECT "b"."Id", "b"."Bool", "b"."Byte", "b"."ByteArray", "b"."DateOnly", "b"."DateTime", "b"."DateTimeOffset", "b"."Decimal", "b"."Double", "b"."Enum", "b"."FlagsEnum", "b"."Float", "b"."Guid", "b"."Int", "b"."Long", "b"."Short", "b"."String", "b"."TimeOnly", "b"."TimeSpan"
FROM "BasicTypesEntities" AS "b"
WHERE ef_time_add("b"."TimeOnly", -900000000000) = '14:30:10'
""");
    }

    [Fact]
    public virtual async Task AddMinutes_with_fractional_parameter()
    {
        var minutes = 1.5;

        await AssertQuery(ss => ss.Set<BasicTypesEntity>().Where(b => b.TimeOnly.AddMinutes(minutes) == new TimeOnly(15, 31, 40)));

        AssertSql(
            """
@minutes='1.5'

SELECT "b"."Id", "b"."Bool", "b"."Byte", "b"."ByteArray", "b"."DateOnly", "b"."DateTime", "b"."DateTimeOffset", "b"."Decimal", "b"."Double", "b"."Enum", "b"."FlagsEnum", "b"."Float", "b"."Guid", "b"."Int", "b"."Long", "b"."Short", "b"."String", "b"."TimeOnly", "b"."TimeSpan"
FROM "BasicTypesEntities" AS "b"
WHERE ef_time_add("b"."TimeOnly", CAST(@minutes * 600000000.0 AS INTEGER)) = '15:31:40'
""");
    }

    [Fact]
    public virtual async Task Project_AddHours_keeps_fraction()
    {
        await AssertQuery(ss => ss.Set<BasicTypesEntity>().Select(b => b.TimeOnly.AddHours(10)));

        AssertSql(
            """
SELECT ef_time_add("b"."TimeOnly", 360000000000)
FROM "BasicTypesEntities" AS "b"
""");
    }

    [Fact]
    public virtual async Task Project_fraction_parts()
    {
        await AssertQuery(
            ss => ss.Set<BasicTypesEntity>().Select(b => new { b.Id, b.TimeOnly.Millisecond, b.TimeOnly.Microsecond, b.TimeOnly.Nanosecond }),
            elementSorter: e => e.Id);

        AssertSql(
            """
SELECT "b"."Id", CAST(substr("b"."TimeOnly" || '0000000', 10, 3) AS INTEGER) AS "Millisecond", CAST(substr("b"."TimeOnly" || '0000000', 13, 3) AS INTEGER) AS "Microsecond", CAST(substr("b"."TimeOnly" || '0000000', 16, 1) AS INTEGER) * 100 AS "Nanosecond"
FROM "BasicTypesEntities" AS "b"
""");
    }

    [Fact]
    public virtual async Task Project_fraction_parts_of_nullable()
    {
        await AssertQuery(
            ss => ss.Set<NullableBasicTypesEntity>().Select(b => new
            {
                b.Id,
                Millisecond = b.TimeOnly == null ? (int?)null : b.TimeOnly.Value.Millisecond,
                Microsecond = b.TimeOnly == null ? (int?)null : b.TimeOnly.Value.Microsecond,
                Nanosecond = b.TimeOnly == null ? (int?)null : b.TimeOnly.Value.Nanosecond
            }),
            elementSorter: e => e.Id);

        AssertSql(
            """
SELECT "n"."Id", CAST(substr("n"."TimeOnly" || '0000000', 10, 3) AS INTEGER) AS "Millisecond", CAST(substr("n"."TimeOnly" || '0000000', 13, 3) AS INTEGER) AS "Microsecond", CAST(substr("n"."TimeOnly" || '0000000', 16, 1) AS INTEGER) * 100 AS "Nanosecond"
FROM "NullableBasicTypesEntities" AS "n"
""");
    }

    [Fact]
    public virtual async Task Where_fraction_part_of_nullable()
    {
        await AssertQuery(
            ss => ss.Set<NullableBasicTypesEntity>().Where(b => b.TimeOnly!.Value.Millisecond == 0),
            ss => ss.Set<NullableBasicTypesEntity>().Where(b => b.TimeOnly != null && b.TimeOnly.Value.Millisecond == 0));

        AssertSql(
            """
SELECT "n"."Id", "n"."Bool", "n"."Byte", "n"."ByteArray", "n"."DateOnly", "n"."DateTime", "n"."DateTimeOffset", "n"."Decimal", "n"."Double", "n"."Enum", "n"."FlagsEnum", "n"."Float", "n"."Guid", "n"."Int", "n"."Long", "n"."Short", "n"."String", "n"."TimeOnly", "n"."TimeSpan"
FROM "NullableBasicTypesEntities" AS "n"
WHERE CAST(substr("n"."TimeOnly" || '0000000', 10, 3) AS INTEGER) = 0
""");
    }

    [Fact]
    public virtual async Task Project_FromDateTime_keeps_fraction()
    {
        await AssertQuery(ss => ss.Set<BasicTypesEntity>().Select(b => TimeOnly.FromDateTime(b.DateTime)));

        AssertSql(
            """
SELECT ef_time("b"."DateTime")
FROM "BasicTypesEntities" AS "b"
""");
    }

    [Fact]
    public virtual async Task Add_TimeSpan_property_keeps_fraction()
    {
        await AssertQuery(ss => ss.Set<BasicTypesEntity>().Select(b => b.TimeOnly.Add(b.TimeSpan)));

        AssertSql(
            """
SELECT ef_time_add("b"."TimeOnly", ef_ticks("b"."TimeSpan"))
FROM "BasicTypesEntities" AS "b"
""");
    }

    [Fact]
    public virtual async Task Add_TimeSpan_wraps_around_midnight()
    {
        var timeSpan = new TimeSpan(1, 10, 0, 0);

        await AssertQuery(ss => ss.Set<BasicTypesEntity>().Where(b => b.TimeOnly.Add(timeSpan) == new TimeOnly(1, 30, 10)));

        AssertSql(
            """
@timeSpan='1.10:00:00'

SELECT "b"."Id", "b"."Bool", "b"."Byte", "b"."ByteArray", "b"."DateOnly", "b"."DateTime", "b"."DateTimeOffset", "b"."Decimal", "b"."Double", "b"."Enum", "b"."FlagsEnum", "b"."Float", "b"."Guid", "b"."Int", "b"."Long", "b"."Short", "b"."String", "b"."TimeOnly", "b"."TimeSpan"
FROM "BasicTypesEntities" AS "b"
WHERE ef_time_add("b"."TimeOnly", ef_ticks(@timeSpan)) = '01:30:10'
""");
    }

    [Fact]
    public virtual async Task Add_negative_TimeSpan_wraps_around_midnight()
    {
        await AssertQuery(
            ss => ss.Set<BasicTypesEntity>().Where(b => b.TimeOnly.Add(TimeSpan.FromHours(-16)) == new TimeOnly(23, 30, 10)));

        AssertSql(
            """
SELECT "b"."Id", "b"."Bool", "b"."Byte", "b"."ByteArray", "b"."DateOnly", "b"."DateTime", "b"."DateTimeOffset", "b"."Decimal", "b"."Double", "b"."Enum", "b"."FlagsEnum", "b"."Float", "b"."Guid", "b"."Int", "b"."Long", "b"."Short", "b"."String", "b"."TimeOnly", "b"."TimeSpan"
FROM "BasicTypesEntities" AS "b"
WHERE ef_time_add("b"."TimeOnly", -576000000000) = '23:30:10'
""");
    }

    [Fact]
    public virtual async Task ToTimeSpan()
    {
        await AssertQuery(ss => ss.Set<BasicTypesEntity>().Where(b => b.TimeOnly.ToTimeSpan() == new TimeSpan(15, 30, 10)));

        AssertSql(
            """
SELECT "b"."Id", "b"."Bool", "b"."Byte", "b"."ByteArray", "b"."DateOnly", "b"."DateTime", "b"."DateTimeOffset", "b"."Decimal", "b"."Double", "b"."Enum", "b"."FlagsEnum", "b"."Float", "b"."Guid", "b"."Int", "b"."Long", "b"."Short", "b"."String", "b"."TimeOnly", "b"."TimeSpan"
FROM "BasicTypesEntities" AS "b"
WHERE "b"."TimeOnly" = '15:30:10'
""");
    }

    [Fact]
    public virtual async Task Project_ToTimeSpan_members()
    {
        await AssertQuery(
            ss => ss.Set<BasicTypesEntity>().Select(b => new { b.Id, TimeSpan = b.TimeOnly.ToTimeSpan(), b.TimeOnly.ToTimeSpan().Ticks }),
            elementSorter: e => e.Id);

        AssertSql(
            """
SELECT "b"."Id", "b"."TimeOnly" AS "TimeSpan", ef_ticks("b"."TimeOnly") AS "Ticks"
FROM "BasicTypesEntities" AS "b"
""");
    }

    [Fact]
    public virtual async Task FromTimeSpan_out_of_range_throws()
    {
        using var context = Fixture.CreateContext();

        await Assert.ThrowsAsync<SqliteException>(
            () => context.Set<BasicTypesEntity>().Select(b => TimeOnly.FromTimeSpan(b.TimeSpan - TimeSpan.FromHours(2))).ToListAsync());
    }

    [Fact]
    public virtual void Check_all_tests_overridden()
        => TestHelpers.AssertAllMethodsOverridden(GetType());

    private void AssertSql(params string[] expected)
        => Fixture.TestSqlLoggerFactory.AssertBaseline(expected);
}
