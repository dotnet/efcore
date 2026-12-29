// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Microsoft.EntityFrameworkCore.Query;

public class AdHocAdvancedMappingsQuerySqliteTest(NonSharedFixture fixture) : AdHocAdvancedMappingsQueryRelationalTestBase(fixture)
{
    protected override ITestStoreFactory NonSharedTestStoreFactory
        => SqliteTestStoreFactory.Instance;

    [Theory]
    [InlineData(false, null)]
    [InlineData(true, null)]
    [InlineData(false, "integer")]
    [InlineData(true, "integer")]
    public async Task IsBetween_with_converted_TimeOnly_parameters(bool async, string? storeType)
    {
        var factory = await InitializeTimes(storeType);
        await using var db = factory.CreateDbContext();
        var start = new TimeOnly(9, 0);
        var end = new TimeOnly(17, 0);
        var query = db.Set<TimeRow>().Where(t => t.ConvertedTime.IsBetween(start, end)).OrderBy(t => t.Id).Select(t => t.Id);
        foreach (var wraps in new[] { false, true })
        {
            ClearLog();
            Assert.Equal(wraps ? new[] { 1, 2, 4, 5 } : [3], async ? await query.ToArrayAsync() : query.ToArray());
            AssertSql(
                $$"""
@start='{{start.Ticks}}'
@end='{{end.Ticks}}'

SELECT "t"."Id"
FROM "TimeRow" AS "t"
WHERE (@start <= @end AND "t"."ConvertedTime" >= @start AND "t"."ConvertedTime" < @end) OR (@start > @end AND ("t"."ConvertedTime" >= @start OR "t"."ConvertedTime" < @end))
ORDER BY "t"."Id"
""");
            (start, end) = (end, start);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task IsBetween_with_lowercase_text_folds_parameter_bounds(bool async)
    {
        var factory = await InitializeTimes();
        await using var db = factory.CreateDbContext();
        var start = new TimeOnly(9, 0);
        var end = new TimeOnly(17, 0);
        var query = db.Set<TimeRow>().Where(t => t.NativeTime.IsBetween(start, end)).OrderBy(t => t.Id).Select(t => t.Id);
        foreach (var wraps in new[] { false, true })
        {
            ClearLog();
            Assert.Equal(wraps ? new[] { 2, 4, 5 } : [1, 3], async ? await query.ToArrayAsync() : query.ToArray());
            AssertSql(
                $$"""
@start='{{(wraps ? "17:00" : "09:00")}}' (DbType = Time)
@end='{{(wraps ? "09:00" : "17:00")}}' (DbType = Time)

SELECT "t"."Id"
FROM "TimeRow" AS "t"
WHERE "t"."NativeTime" >= rtrim(@start, '0.:') {{(wraps ? "OR" : "AND")}} "t"."NativeTime" < rtrim(@end, '0.:')
ORDER BY "t"."Id"
""");
            (start, end) = (end, start);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task IsBetween_with_whitespace_in_stored_bounds(bool async)
    {
        var factory = await InitializeTimes();
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlRawAsync(
            """
UPDATE TimeRow SET
    NativeTime = CASE Id
        WHEN 1 THEN '15:30 '
        WHEN 2 THEN '15:30'
        WHEN 3 THEN ' 15:30:00.100 '
        WHEN 4 THEN ' 16:00 '
        WHEN 5 THEN '16:00:00.0000001 '
    END,
    NativeEnd = CASE Id
        WHEN 1 THEN '15:30'
        WHEN 2 THEN '15:30 '
        WHEN 3 THEN '15:30:00.1'
        WHEN 4 THEN '16:00:00.0000001 '
        WHEN 5 THEN ' 16:00'
    END;
""");
        ClearLog();
        var time = new TimeOnly(16, 0);
        var query = db.Set<TimeRow>().Where(t => time.IsBetween(t.NativeTime, t.NativeEnd)).Select(t => t.Id);
        Assert.Equal(new[] { 4 }, async ? await query.ToArrayAsync() : query.ToArray());
        AssertSql(
            """
@time='16:00' (DbType = Time)

SELECT "t"."Id"
FROM "TimeRow" AS "t"
WHERE ef_time_is_between(@time, "t"."NativeTime", "t"."NativeEnd")
""");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task IsBetween_with_native_receiver_and_converted_end_is_not_translated(bool async)
    {
        var factory = await InitializeTimes();
        await using var db = factory.CreateDbContext();
        var start = new TimeOnly(9, 0);
        var query = db.Set<TimeRow>().Where(t => t.NativeTime.IsBetween(start, t.ConvertedTime)).OrderBy(t => t.Id).Select(t => t.Id);
        var exception = async
            ? await Assert.ThrowsAsync<InvalidOperationException>(() => query.ToArrayAsync())
            : Assert.Throws<InvalidOperationException>(() => query.ToArray());
        Assert.Contains(nameof(TimeOnly.IsBetween), exception.Message);
        AssertSql();

        var projection = db.Set<TimeRow>().OrderBy(t => t.Id).Select(t => t.NativeTime.IsBetween(start, t.ConvertedTime));
        Assert.Equal(new[] { true, false, true, false, false }, async ? await projection.ToArrayAsync() : projection.ToArray());
        AssertSql(
            """
SELECT "t"."NativeTime", "t"."ConvertedTime"
FROM "TimeRow" AS "t"
ORDER BY "t"."Id"
""");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task IsBetween_with_reversed_ticks_is_not_translated(bool async)
    {
        var factory = await InitializeTimes();
        await using var db = factory.CreateDbContext();
        var start = new TimeOnly(9, 0);
        var end = new TimeOnly(17, 0);
        var row = db.Set<TimeRow>().Where(t => t.Id == 1);
        var projection = row.Select(t => t.ReversedTime.IsBetween(start, end));
        Assert.True(async ? await projection.SingleAsync() : projection.Single());
        ClearLog();

        var query = row.Where(t => t.ReversedTime.IsBetween(start, end));
        var exception = async
            ? await Assert.ThrowsAsync<InvalidOperationException>(() => query.ToArrayAsync())
            : Assert.Throws<InvalidOperationException>(() => query.ToArray());
        Assert.Contains(nameof(TimeOnly.IsBetween), exception.Message);
        AssertSql();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task IsBetween_with_short_minute_text(bool async)
    {
        var factory = await InitializeTimes();
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlRawAsync(
            """
UPDATE TimeRow SET NativeTime = CASE Id
    WHEN 1 THEN '15:29:59.9999999'
    WHEN 2 THEN '15:30'
    WHEN 3 THEN '15:30:00'
    WHEN 4 THEN '15:30:00.0000000'
    WHEN 5 THEN '15:30:00.0000001'
END;
""");
        var boundary = new TimeOnly(15, 30);
        var query = db.Set<TimeRow>().OrderBy(t => t.Id).Select(t => new
        {
            AtStart = t.NativeTime.IsBetween(new TimeOnly(15, 30), new TimeOnly(16, 0)),
            AtEnd = t.NativeTime.IsBetween(new TimeOnly(15, 0), boundary),
            WrappedWithColumnStart = new TimeOnly(20, 0).IsBetween(t.NativeTime, boundary),
            WrappedWithColumnEnd = new TimeOnly(20, 0).IsBetween(boundary, t.NativeTime)
        });
        var rows = async ? await query.ToListAsync() : query.ToList();
        Assert.Equal(new[] { false, true, true, true, true }, rows.Select(t => t.AtStart));
        Assert.Equal(new[] { true, false, false, false, false }, rows.Select(t => t.AtEnd));
        Assert.Equal(new[] { false, false, false, false, true }, rows.Select(t => t.WrappedWithColumnStart));
        Assert.Equal(new[] { true, false, false, false, false }, rows.Select(t => t.WrappedWithColumnEnd));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task IsBetween_with_short_fractional_text(bool async)
    {
        var factory = await InitializeTimes();
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlRawAsync(
            """
UPDATE TimeRow SET NativeTime = CASE Id
    WHEN 1 THEN '15:30:10.0999999'
    WHEN 2 THEN '15:30:10.1'
    WHEN 3 THEN '15:30:10.100'
    WHEN 4 THEN '15:30:10.1000000'
    WHEN 5 THEN '15:30:10.1000001'
END;
""");
        var boundary = new TimeOnly(15, 30, 10, 100);
        var query = db.Set<TimeRow>().OrderBy(t => t.Id).Select(t => new
        {
            AtStart = t.NativeTime.IsBetween(boundary, new TimeOnly(16, 0)),
            AtEnd = t.NativeTime.IsBetween(new TimeOnly(15, 0), boundary),
            AtConstantStart = t.NativeTime.IsBetween(new TimeOnly(15, 30, 10, 100), new TimeOnly(16, 0)),
            WrappedWithColumnStart = new TimeOnly(20, 0).IsBetween(t.NativeTime, boundary),
            WrappedWithColumnEnd = new TimeOnly(20, 0).IsBetween(boundary, t.NativeTime)
        });
        var rows = async ? await query.ToListAsync() : query.ToList();
        Assert.Equal(new[] { false, true, true, true, true }, rows.Select(t => t.AtStart));
        Assert.Equal(new[] { true, false, false, false, false }, rows.Select(t => t.AtEnd));
        Assert.Equal(rows.Select(t => t.AtStart), rows.Select(t => t.AtConstantStart));
        Assert.Equal(new[] { false, false, false, false, true }, rows.Select(t => t.WrappedWithColumnStart));
        Assert.Equal(new[] { true, false, false, false, false }, rows.Select(t => t.WrappedWithColumnEnd));
    }

    [Fact]
    public async Task IsBetween_with_equivalent_native_mappings()
    {
        var factory = await InitializeTimes();
        await using var db = factory.CreateDbContext();
        var ids = await db.Set<TimeRow>()
            .Where(t => t.NativeTime.IsBetween(new TimeOnly(9, 0), t.NativeEnd))
            .OrderBy(t => t.Id).Select(t => t.Id).ToArrayAsync();
        Assert.Equal(new[] { 1, 3 }, ids);
    }

    private Task<ContextFactory<DbContext>> InitializeTimes(string? ticksStoreType = null)
        => InitializeNonSharedTest<DbContext>(
            b => b.Entity<TimeRow>(t =>
            {
                t.Property(r => r.NativeTime).HasColumnType("text");
                t.Property(r => r.ConvertedTime).HasConversion<long>().HasColumnType(ticksStoreType);
                t.Property(r => r.ReversedTime).HasConversion(v => -v.Ticks, ticks => new TimeOnly(-ticks));
            }),
            seed: async db =>
            {
                db.AddRange(
                    new TimeRow { Id = 1, NativeTime = new(12, 0), ConvertedTime = new(17, 0) },
                    new TimeRow { Id = 2, NativeTime = new(20, 0), ConvertedTime = new(17, 0) },
                    new TimeRow { Id = 3, NativeTime = new(9, 0), ConvertedTime = new(10, 0) },
                    new TimeRow { Id = 4, NativeTime = new(17, 0), ConvertedTime = new(17, 0) },
                    new TimeRow { Id = 5, NativeTime = new(8, 0), ConvertedTime = new(8, 0) });
                await db.SaveChangesAsync();
            },
            shouldLogCategory: category => category == DbLoggerCategory.Database.Command.Name);

    private class TimeRow
    {
        public int Id { get; set; }
        public TimeOnly NativeTime { get; set; }
        public TimeOnly NativeEnd { get; set; } = new(17, 0);
        public TimeOnly ConvertedTime { get; set; }
        public TimeOnly ReversedTime { get; set; } = new(12, 0);
    }

    [Fact]
    public virtual async Task TimeSpan_members_on_property_converted_to_ticks()
    {
        var contextFactory = await InitializeNonSharedTest<ContextTimeSpanTicks>(
            seed: async c =>
            {
                c.Add(new ContextTimeSpanTicks.Entity { Id = 1, Duration = TimeSpan.FromTicks(-3) });
                await c.SaveChangesAsync();
            });

        using var context = contextFactory.CreateDbContext();

        // ef_ticks() would read the stored ticks as days, so these must not be translated.
        var result = await context.Set<ContextTimeSpanTicks.Entity>()
            .Select(e => new
            {
                e.Duration.Ticks,
                Duration = e.Duration.Duration(),
                Negated = e.Duration.Negate(),
                Added = new TimeOnly(1, 0).Add(e.Duration)
            })
            .SingleAsync();

        Assert.Equal(-3, result.Ticks);
        Assert.Equal(TimeSpan.FromTicks(3), result.Duration);
        Assert.Equal(TimeSpan.FromTicks(3), result.Negated);
        Assert.Equal(new TimeOnly(1, 0).Add(TimeSpan.FromTicks(-3)), result.Added);
    }

    protected class ContextTimeSpanTicks(DbContextOptions options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Entity>().Property(e => e.Duration).HasConversion<long>();

        public class Entity
        {
            public int Id { get; set; }
            public TimeSpan Duration { get; set; }
        }
    }

    [Fact]
    public virtual async Task DateOnly_TimeOnly_members_on_properties_converted_to_numbers()
    {
        var contextFactory = await InitializeNonSharedTest<ContextTemporalNumbers>(
            seed: async c =>
            {
                c.Add(
                    new ContextTemporalNumbers.Entity
                    {
                        Id = 1,
                        Time = new TimeOnly(10, 0, 0, 123, 456),
                        DateTime = new DateTime(2020, 1, 2, 10, 0, 0, 123),
                        Date = new DateOnly(2020, 1, 2)
                    });
                await c.SaveChangesAsync();
            });

        using var context = contextFactory.CreateDbContext();

        // The SQL functions would misread the stored numbers, so these must not be translated.
        var result = await context.Set<ContextTemporalNumbers.Entity>()
            .Select(e => new
            {
                e.Time.Millisecond,
                e.Time.Microsecond,
                Added = e.Time.AddHours(1),
                AddedTimeSpan = e.Time.Add(TimeSpan.FromHours(1)),
                TimeSpan = e.Time.ToTimeSpan(),
                FromDateTime = TimeOnly.FromDateTime(e.DateTime),
                ToDateTime = e.Date.ToDateTime(new TimeOnly(1, 2))
            })
            .SingleAsync();

        Assert.Equal(123, result.Millisecond);
        Assert.Equal(456, result.Microsecond);
        Assert.Equal(new TimeOnly(11, 0, 0, 123, 456), result.Added);
        Assert.Equal(new TimeOnly(11, 0, 0, 123, 456), result.AddedTimeSpan);
        Assert.Equal(new TimeSpan(0, 10, 0, 0, 123, 456), result.TimeSpan);
        Assert.Equal(new TimeOnly(10, 0, 0, 123), result.FromDateTime);
        Assert.Equal(new DateTime(2020, 1, 2, 1, 2, 0), result.ToDateTime);
    }

    protected class ContextTemporalNumbers(DbContextOptions options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Entity>(
                b =>
                {
                    b.Property(e => e.Time).HasConversion<long>();
                    b.Property(e => e.DateTime).HasConversion<long>();
                    b.Property(e => e.Date).HasConversion(d => d.DayNumber, n => DateOnly.FromDayNumber(n));
                });

        public class Entity
        {
            public int Id { get; set; }
            public TimeOnly Time { get; set; }
            public DateTime DateTime { get; set; }
            public DateOnly Date { get; set; }
        }
    }

    [Fact]
    public virtual async Task TimeOnly_members_on_properties_converted_to_strings()
    {
        var contextFactory = await InitializeNonSharedTest<ContextTemporalStrings>(
            seed: async c =>
            {
                c.Add(
                    new ContextTemporalStrings.Entity
                    {
                        Id = 1,
                        Time = new TimeOnly(10, 20, 30, 123, 456),
                        CustomTime = new TimeOnly(10, 20, 30)
                    });
                await c.SaveChangesAsync();
            });

        using var context = contextFactory.CreateDbContext();

        // The built-in string converter writes the default text format, so these are translated.
        var result = await context.Set<ContextTemporalStrings.Entity>()
            .Where(e => e.Time.Hour == 10 && e.Time.Minute == 20 && e.Time.Second == 30 && e.Time.Microsecond == 456)
            .Where(e => e.Time.ToTimeSpan() == new TimeSpan(0, 10, 20, 30, 123, 456))
            .Select(e => new
            {
                Added = e.Time.AddHours(1),
                AddedTimeSpan = e.Time.Add(TimeSpan.FromHours(1)),
                e.CustomTime.Hour,
                CustomAdded = e.CustomTime.AddMinutes(1),
                CustomTimeSpan = e.CustomTime.ToTimeSpan()
            })
            .SingleAsync();

        // A custom string format can't be read by the SQL functions, so those are evaluated on the client.
        Assert.Equal(new TimeOnly(11, 20, 30, 123, 456), result.Added);
        Assert.Equal(new TimeOnly(11, 20, 30, 123, 456), result.AddedTimeSpan);
        Assert.Equal(10, result.Hour);
        Assert.Equal(new TimeOnly(10, 21, 30), result.CustomAdded);
        Assert.Equal(new TimeSpan(10, 20, 30), result.CustomTimeSpan);
    }

    protected class ContextTemporalStrings(DbContextOptions options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Entity>(
                b =>
                {
                    b.Property(e => e.Time).HasConversion<string>();
                    b.Property(e => e.CustomTime).HasConversion(t => t.ToString("HHmmss"), s => TimeOnly.ParseExact(s, "HHmmss"));
                });

        public class Entity
        {
            public int Id { get; set; }
            public TimeOnly Time { get; set; }
            public TimeOnly CustomTime { get; set; }
        }
    }

    [Fact]
    public virtual async Task DateOnly_TimeOnly_methods_with_default_type_mappings_converted_to_numbers()
    {
        var contextFactory = await InitializeNonSharedTest<ContextDefaultTemporalNumbers>(
            seed: async c =>
            {
                c.Add(
                    new ContextDefaultTemporalNumbers.Entity
                    {
                        Id = 1,
                        Time = new TimeOnly(10, 0, 0, 123, 456),
                        DateTime = new DateTime(2020, 1, 2, 10, 0, 0, 123),
                        Date = new DateOnly(2020, 1, 2)
                    });
                await c.SaveChangesAsync();
            });

        using var context = contextFactory.CreateDbContext();

        // Parameters get the converted default mappings, while the function results are always text.
        var time = new TimeOnly(1, 2);
        var result = await context.Set<ContextDefaultTemporalNumbers.Entity>()
            .Select(e => new
            {
                FromDateTime = TimeOnly.FromDateTime(e.DateTime),
                ToDateTime = e.Date.ToDateTime(e.Time),
                ToDateTimeParameter = e.Date.ToDateTime(time)
            })
            .SingleAsync();

        Assert.Equal(new TimeOnly(10, 0, 0, 123), result.FromDateTime);
        Assert.Equal(new DateTime(2020, 1, 2, 10, 0, 0, 123).AddTicks(4560), result.ToDateTime);
        Assert.Equal(new DateTime(2020, 1, 2, 1, 2, 0), result.ToDateTimeParameter);
    }

    protected class ContextDefaultTemporalNumbers(DbContextOptions options) : DbContext(options)
    {
        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            configurationBuilder.DefaultTypeMapping<TimeOnly>().HasConversion<long>();
            configurationBuilder.DefaultTypeMapping<DateTime>().HasConversion<long>();
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Entity>();

        public class Entity
        {
            public int Id { get; set; }
            public TimeOnly Time { get; set; }
            public DateTime DateTime { get; set; }
            public DateOnly Date { get; set; }
        }
    }

    [Fact]
    public virtual async Task TimeOnly_ToTimeSpan_with_default_TimeSpan_mapping_converted_to_ticks()
    {
        var contextFactory = await InitializeNonSharedTest<ContextDefaultTimeSpanTicks>(
            seed: async c =>
            {
                c.Add(new ContextDefaultTimeSpanTicks.Entity { Id = 1, Time = new TimeOnly(10, 20, 30) });
                await c.SaveChangesAsync();
            },
            shouldLogCategory: category => category == DbLoggerCategory.Database.Command.Name);

        using var context = contextFactory.CreateDbContext();
        ClearLog();

        // The stored text is not in the ticks format of the default TimeSpan mapping, so this must not be translated.
        var timeSpan = await context.Set<ContextDefaultTimeSpanTicks.Entity>()
            .Select(e => e.Time.ToTimeSpan())
            .SingleAsync();

        Assert.Equal(new TimeSpan(10, 20, 30), timeSpan);
        AssertSql(
            """
SELECT "e"."Time"
FROM "Entity" AS "e"
LIMIT 2
""");

        var parameter = new TimeSpan(10, 20, 30);
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => context.Set<ContextDefaultTimeSpanTicks.Entity>().Where(e => e.Time.ToTimeSpan() == parameter).ToListAsync());
        Assert.Contains(nameof(TimeOnly.ToTimeSpan), exception.Message);
    }

    protected class ContextDefaultTimeSpanTicks(DbContextOptions options) : DbContext(options)
    {
        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
            => configurationBuilder.DefaultTypeMapping<TimeSpan>().HasConversion<long>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Entity>();

        public class Entity
        {
            public int Id { get; set; }
            public TimeOnly Time { get; set; }
        }
    }

    [Fact]
    public virtual async Task TimeOnly_TimeSpan_methods_with_default_TimeSpan_mapping_converted_to_TimeSpan()
    {
        var contextFactory = await InitializeNonSharedTest<ContextDefaultTimeSpanScaled>(
            seed: async c =>
            {
                c.Add(
                    new ContextDefaultTimeSpanScaled.Entity
                    {
                        Id = 1,
                        Time = new TimeOnly(10, 20, 30),
                        Duration = TimeSpan.FromHours(1)
                    });
                await c.SaveChangesAsync();
            });

        using var context = contextFactory.CreateDbContext();

        // The converter keeps the CLR type but changes the stored value, which the SQL functions can't undo.
        var parameter = TimeSpan.FromHours(1);
        var result = await context.Set<ContextDefaultTimeSpanScaled.Entity>()
            .Select(e => new
            {
                TimeSpan = e.Time.ToTimeSpan(),
                Added = e.Time.Add(e.Duration),
                AddedParameter = e.Time.Add(parameter),
                FromTimeSpan = TimeOnly.FromTimeSpan(e.Duration)
            })
            .SingleAsync();

        Assert.Equal(new TimeSpan(10, 20, 30), result.TimeSpan);
        Assert.Equal(new TimeOnly(11, 20, 30), result.Added);
        Assert.Equal(new TimeOnly(11, 20, 30), result.AddedParameter);
        Assert.Equal(new TimeOnly(1, 0), result.FromTimeSpan);

        var time = new TimeSpan(10, 20, 30);
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => context.Set<ContextDefaultTimeSpanScaled.Entity>().Where(e => e.Time.ToTimeSpan() == time).ToListAsync());
        Assert.Contains(nameof(TimeOnly.ToTimeSpan), exception.Message);
    }

    protected class ContextDefaultTimeSpanScaled(DbContextOptions options) : DbContext(options)
    {
        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
            => configurationBuilder.DefaultTypeMapping<TimeSpan>().HasConversion<DoublingConverter>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Entity>().Property(e => e.Duration).HasConversion<DoublingConverter>();

        public class Entity
        {
            public int Id { get; set; }
            public TimeOnly Time { get; set; }
            public TimeSpan Duration { get; set; }
        }

        private class DoublingConverter() : ValueConverter<TimeSpan, TimeSpan>(v => v * 2, v => v / 2);
    }
}
