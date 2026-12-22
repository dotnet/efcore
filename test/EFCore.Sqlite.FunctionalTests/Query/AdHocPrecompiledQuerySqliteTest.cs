// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Microsoft.EntityFrameworkCore.Query;

public class AdHocPrecompiledQuerySqliteTest(NonSharedFixture fixture, ITestOutputHelper testOutputHelper)
    : AdHocPrecompiledQueryRelationalTestBase(fixture, testOutputHelper)
{
    public override async Task Materialize_using_compiled_model_unsafe_accessors()
    {
        await base.Materialize_using_compiled_model_unsafe_accessors();

        AssertSql(
            """
SELECT "g"."Id", "g"."Value"
FROM "GenericEntities" AS "g"
LIMIT 2
""",
            //
            """
SELECT "p"."Id", "p"."Value"
FROM "PlainEntities" AS "p"
LIMIT 2
""",
            //
            """
SELECT "d"."Id"
FROM "DerivedEntities" AS "d"
LIMIT 2
""");
    }

    public override async Task Model_JSON_reader_is_not_used_for_native_collection_transport(bool async)
    {
        await base.Model_JSON_reader_is_not_used_for_native_collection_transport(async);
        AssertSql(
            """
@dates='["2026-01-01 00:00:00.123"]' (Nullable = false) (Size = 27)

SELECT "i"."Id"
FROM "Items" AS "i"
WHERE "i"."NativeTimestamp" IN (
    SELECT "d"."value"
    FROM json_each(@dates) AS "d"
)
LIMIT 2
""");
    }

    public override async Task Captured_JSON_setters_use_model_reader(bool async)
    {
        await base.Captured_JSON_setters_use_model_reader(async);
        AssertSql(
            """
@number='43' (Size = 2)
@convertedNumber='70' (Size = 2)
@text='"a\u0027b"' (Size = 10)
@timestamp='"2026-01-01T00:00:00.123Z"' (Size = 26)

UPDATE "Items" AS "i"
SET "Data" = json_set(json_set(json_set(json_set("i"."Data", '$.Number', json(@number)), '$.ConvertedNumber', json(@convertedNumber)), '$.Text', json(@text)), '$.Timestamp', json(@timestamp))
""",
            //
            """
@timestamp='2026-01-01T00:00:00.123Z' (Nullable = false) (Size = 24)

SELECT "i"."Id", "i"."NativeTimestamp", "i"."Data"
FROM "Items" AS "i"
WHERE "i"."Data" ->> 'Timestamp' = @timestamp
LIMIT 2
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task Model_default_JSON_formatter_is_preserved_in_precompiled_parameter(bool async)
    {
        var timestamp = new DateTime(2026, 1, 1, 0, 0, 0, 123, DateTimeKind.Utc);
        var factory = await InitializeNonSharedTest<LegacyJsonContext>(
            seed: context =>
            {
                context.Add(
                    new LegacyJsonContext.Item
                    {
                        Id = 1,
                        NativeTimestamp = timestamp,
                        Data = new LegacyJsonContext.JsonData { Timestamp = timestamp }
                    });
                return context.SaveChangesAsync();
            });

        await Test(
            $$"""
await using var context = new AdHocPrecompiledQuerySqliteTest.LegacyJsonContext(dbContextOptions);
var timestamp = new DateTime(2026, 1, 1, 0, 0, 0, 123, DateTimeKind.Utc);
var id = {{(async ? "await " : "")}}context.Items.Where(e => e.NativeTimestamp == timestamp && e.Data.Timestamp == timestamp)
    .Select(e => e.Id).{{(async ? "SingleAsync" : "Single")}}();
Assert.Equal(1, id);
var reversedId = {{(async ? "await " : "")}}context.Items.Where(e => e.Data.Timestamp == timestamp && e.NativeTimestamp == timestamp)
    .Select(e => e.Id).{{(async ? "SingleAsync" : "Single")}}();
Assert.Equal(1, reversedId);
""",
            typeof(LegacyJsonContext),
            factory.GetOptions());
    }

    public class LegacyJsonContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Item> Items
            => Set<Item>();

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
            => configurationBuilder.DefaultTypeMapping<DateTime>()
                .HasJsonValueReaderWriter<OwnedEntityQueryRelationalTestBase.LegacyDateTimeJsonReaderWriter>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Item>().Property(e => e.Id).ValueGeneratedNever();
            modelBuilder.Entity<Item>().OwnsOne(e => e.Data).ToJson();
        }

        public class Item
        {
            public int Id { get; set; }
            public DateTime NativeTimestamp { get; set; }
            public JsonData Data { get; set; } = null!;
        }

        public class JsonData
        {
            public DateTime Timestamp { get; set; }
        }
    }

    [Fact]
    public async Task Converted_JSON_scalars_use_native_precompiled_projections()
    {
        var factory = await InitializeNonSharedTest<JsonScalarReaderContext>(
            seed: async context =>
            {
                context.Add(
                    new JsonScalarReaderContext.Item
                    {
                        Id = 1,
                        Data = new JsonScalarReaderContext.JsonData
                        {
                            Bytes = [1, 2, 255],
                            Number = 43,
                            ConvertedNumber = 43,
                            Timestamp = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
                        }
                    });
                await context.SaveChangesAsync();
            });

        await Test(
            """
await using var context = new AdHocPrecompiledQuerySqliteTest.JsonScalarReaderContext(dbContextOptions);
var result = await context.Items
    .Select(e => new { e.Data.Bytes, e.Data.Number, e.Data.ConvertedNumber, e.Data.Timestamp }).SingleAsync();
Assert.Equal(new byte[] { 1, 2, 255 }, result.Bytes);
Assert.Equal(43, result.Number);
Assert.Equal(43, result.ConvertedNumber);
Assert.Equal(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), result.Timestamp);
""",
            typeof(JsonScalarReaderContext),
            factory.GetOptions());
    }

    public class JsonScalarReaderContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Item> Items
            => Set<Item>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Item>().Property(e => e.Id).ValueGeneratedNever();
            modelBuilder.Entity<Item>().OwnsOne(
                e => e.Data, owned =>
                {
                    owned.ToJson();
                    owned.Property(e => e.Number).HasConversion(v => v * 10, v => v / 10);
                    owned.Property(e => e.ConvertedNumber)
                        .HasConversion(new ValueConverter<int, int>(v => (v + 1) * 10, v => v / 10 - 1));
                    owned.Property(e => e.Timestamp).HasConversion(
                        v => new DateTimeOffset(v).ToUnixTimeMilliseconds(),
                        v => DateTimeOffset.FromUnixTimeMilliseconds(v).UtcDateTime);
                });
        }

        public class Item
        {
            public int Id { get; set; }
            public JsonData Data { get; set; } = null!;
        }

        public class JsonData
        {
            public byte[] Bytes { get; set; } = null!;
            public int Number { get; set; }
            public int ConvertedNumber { get; set; }
            public DateTime Timestamp { get; set; }
        }
    }

    protected override bool AlwaysPrintGeneratedSources
        => false;

    protected override DbContextOptionsBuilder UseWindowFunctionAggregates(DbContextOptionsBuilder optionsBuilder)
    {
#pragma warning disable EF9001 // UseWindowFunctionAggregates is experimental
        new SqliteDbContextOptionsBuilder(optionsBuilder).UseWindowFunctionAggregates();
#pragma warning restore EF9001
        return optionsBuilder;
    }

    public override async Task Buffered_query_with_shared_and_fallback_getters(bool async)
    {
        await base.Buffered_query_with_shared_and_fallback_getters(async);

        AssertSql(
            """
SELECT "r"."Id", "r"."Name", "r"."Number", "r"."Status"
FROM "Rows" AS "r"
ORDER BY "r"."Id"
""");
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task Buffered_query_with_two_provider_specific_fallback_getters(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<ProviderSpecificFallbackContext>(
            addServices: services => services.AddScoped<
                IExecutionStrategyFactory, AdHocMiscellaneousQueryRelationalTestBase.BufferingStrategyFactory>(),
            seed: async context =>
            {
                context.Rows.Add(new ProviderSpecificFallbackRow { First = "one", Second = "two" });
                await context.SaveChangesAsync();
            });

        ClearLog();

        await Test(
            $$"""
await using var context = new AdHocPrecompiledQuerySqliteTest.ProviderSpecificFallbackContext(dbContextOptions);
var rows = {{(async ? "await " : "")}}context.Rows.Select(e => new { e.First, e.Second }).{{(async ? "ToListAsync" : "ToList")}}();
Assert.Collection(rows, row => { Assert.Equal("one", row.First); Assert.Equal("two", row.Second); });
""",
            typeof(ProviderSpecificFallbackContext),
            contextFactory.GetOptions(),
            interceptorCodeAsserter: code => Assert.Contains("GetValue", code));

        AssertSql(
            """
SELECT "r"."First", "r"."Second"
FROM "Rows" AS "r"
""");
    }

    public class ProviderSpecificFallbackContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<ProviderSpecificFallbackRow> Rows => Set<ProviderSpecificFallbackRow>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<ProviderSpecificFallbackRow>().Property(e => e.First)
                .Metadata.SetTypeMapping(new SqliteProviderSpecificStringTypeMapping());
            modelBuilder.Entity<ProviderSpecificFallbackRow>().Property(e => e.Second)
                .Metadata.SetTypeMapping(new SqliteProviderSpecificStringTypeMapping());
        }
    }

    public class ProviderSpecificFallbackRow
    {
        public int Id { get; set; }
        public string First { get; set; } = null!;
        public string Second { get; set; } = null!;
    }

    public class SqliteProviderSpecificStringTypeMapping() : StringTypeMapping("TEXT", System.Data.DbType.String)
    {
        private static readonly System.Reflection.MethodInfo GetValueMethod
            = typeof(SqliteDataReader).GetMethod(nameof(SqliteDataReader.GetValue), [typeof(int)])!;

        public override System.Reflection.MethodInfo GetDataReaderMethod()
            => GetValueMethod;
    }

    public override async Task Coalesce_nullable_long_in_anonymous_projection()
    {
        await base.Coalesce_nullable_long_in_anonymous_projection();

        AssertSql(
            """
SELECT COALESCE("r"."SizeBytes", 0) AS "SizeBytes"
FROM "Records" AS "r"
ORDER BY "r"."Id"
""");
    }

    [Fact]
    public async Task JsonExtract_single_path()
    {
        var contextFactory = await InitializeNonSharedTest<JsonContext>();
        await using (var context = contextFactory.CreateDbContext())
        {
            context.JsonEntities.Add(new JsonEntity { JsonThing = new JsonThing { StringProperty = "value" }, IntList = [42] });
            await context.SaveChangesAsync();
        }

        await Test(
            """
await using var context = new AdHocPrecompiledQueryRelationalTestBase.JsonContext(dbContextOptions);
var result = context.JsonEntities.Select(e => new
{
    Text = EF.Functions.JsonExtract<string>(e.JsonThing, "$.StringProperty"),
    Number = EF.Functions.JsonExtract<int>(e.IntList, "$[0]"),
    NumberAsText = EF.Functions.JsonExtract(e.IntList, new[] { "$[0]" }),
    NumbersAsJson = EF.Functions.JsonExtract(e.IntList, "$[0]", "$[1]"),
    Matches = EF.Functions.JsonExtract<int>(e.IntList, "$[0]") == 42,
    InstanceEquals = 42.Equals(EF.Functions.JsonExtract<int>(e.IntList, "$[0]")),
    NumberAsString = EF.Functions.JsonExtract<string>(e.IntList, "$[0]"),
    Constant = EF.Functions.JsonExtract<long>("{\"number\":\"8\"}", "$.number"),
    Missing = EF.Functions.JsonExtract<int?>(e.IntList, "$[1]"),
    Boolean = EF.Functions.JsonExtract<bool>(e.IntList, "$[0]"),
    NullableBoolean = EF.Functions.JsonExtract<bool?>(e.IntList, "$[1]"),
    Enum = EF.Functions.JsonExtract<DayOfWeek>("{\"day\":1}", "$.day"),
    NullableEnum = EF.Functions.JsonExtract<DayOfWeek?>(e.IntList, "$[1]"),
    Fallback = EF.Functions.JsonExtract<string>(e.JsonThing, "$.missing") ?? "don't"
}).Single();
Assert.Equal("value", result.Text);
Assert.Equal(42, result.Number);
Assert.Equal("42", result.NumberAsText);
Assert.Equal("[42,null]", result.NumbersAsJson);
Assert.True(result.InstanceEquals);
Assert.Equal("42", result.NumberAsString);
Assert.Equal(8L, result.Constant);
Assert.Null(result.Missing);
Assert.True(result.Boolean);
Assert.Null(result.NullableBoolean);
Assert.Equal(DayOfWeek.Monday, result.Enum);
Assert.Null(result.NullableEnum);
Assert.True(result.Matches);
Assert.Equal("don't", result.Fallback);
""",
            typeof(JsonContext),
            contextFactory.GetOptions());
    }

    [Fact]
    public async Task JsonExtract_typed_mapping_with_runtime_command_cache()
    {
        var contextFactory = await InitializeNonSharedTest<JsonContext>();
        await using (var context = contextFactory.CreateDbContext())
        {
            context.JsonEntities.Add(new JsonEntity { JsonThing = new JsonThing { StringProperty = "value" }, IntList = [42] });
            await context.SaveChangesAsync();
        }

        await Test(
            """
await using var context = new AdHocPrecompiledQueryRelationalTestBase.JsonContext(dbContextOptions);
string? a = "a", b = "b", c = "c", d = null;
long fallback = 8;
var result = context.JsonEntities
    .Where(e => e.JsonThing.StringProperty != a && e.JsonThing.StringProperty != b
        && e.JsonThing.StringProperty != c && e.JsonThing.StringProperty != d)
    .Select(e => new
    {
        Literal = EF.Functions.JsonExtract<string>(e.JsonThing, "$.missing") ?? "fallback",
        Parameter = EF.Functions.JsonExtract<long?>(e.JsonThing, "$.missing") ?? fallback
    })
    .Single();
Assert.Equal("fallback", result.Literal);
Assert.Equal(8L, result.Parameter);
""",
            typeof(JsonContext),
            contextFactory.GetOptions(),
            interceptorCodeAsserter: code =>
            {
                Assert.Contains("RelationalCommandCache", code);
            });
    }

    [Fact]
    public async Task JsonExtract_conditional_parameter()
    {
        var contextFactory = await InitializeNonSharedTest<JsonContext>();
        await using (var context = contextFactory.CreateDbContext())
        {
            context.JsonEntities.Add(new JsonEntity { JsonThing = new JsonThing { StringProperty = "value" }, IntList = [42] });
            await context.SaveChangesAsync();
        }

        await Test(
            """
await using var context = new AdHocPrecompiledQueryRelationalTestBase.JsonContext(dbContextOptions);
var fallback = 8;
var result = context.JsonEntities
    .Select(e => e.Id == 0 ? EF.Functions.JsonExtract<int>(e.IntList, "$[0]") : fallback)
    .Single();
Assert.Equal(8, result);
""",
            typeof(JsonContext),
            contextFactory.GetOptions());
    }

    protected override ITestStoreFactory NonSharedTestStoreFactory
        => SqliteTestStoreFactory.Instance;

    protected override PrecompiledQueryTestHelpers PrecompiledQueryTestHelpers
        => SqlitePrecompiledQueryTestHelpers.Instance;

    [Fact]
    public async Task Projection_cast_between_clr_types_with_same_store_type()
    {
        var contextFactory = await InitializeNonSharedTest<AdHocMiscellaneousQuerySqliteTest.Context39782>(
            seed: async context =>
            {
                context.Events.Add(
                    new AdHocMiscellaneousQuerySqliteTest.Context39782.Event
                    {
                        Timestamp = new DateOnly(2000, 2, 29),
                        NullableTimestamp = new DateOnly(2000, 2, 29)
                    });
                await context.SaveChangesAsync();
            });

        await Test(
            """
await using var context = new AdHocMiscellaneousQuerySqliteTest.Context39782(dbContextOptions);

DateOnly? first = new DateOnly(2000, 2, 29);
DateOnly? second = new DateOnly(2001, 1, 1);
DateOnly? third = null;
DateOnly? fourth = new DateOnly(2002, 1, 1);
var results = await context.Events
    .Where(e => e.NullableTimestamp == first || e.NullableTimestamp == second
        || e.NullableTimestamp == third || e.NullableTimestamp == fourth)
    .Select(e => (DateTimeOffset)(object)e.Timestamp)
    .ToListAsync();

Assert.Equal([new DateTimeOffset(2000, 2, 29, 0, 0, 0, TimeSpan.Zero)], results);
""",
            typeof(AdHocMiscellaneousQuerySqliteTest.Context39782),
            contextFactory.GetOptions(),
            interceptorCodeAsserter: code =>
            {
                Assert.Contains("RelationalCommandCache", code);
                Assert.Contains("ClrTypeChangeExpression", code);
            });
    }
}
