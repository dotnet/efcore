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

    public override async Task Query_filter_parameter_name_collision(bool async)
    {
        await base.Query_filter_parameter_name_collision(async);

        AssertSql(
            """
@ef_filter__Tenant1='1'
@ef_filter__Tenant='2'

SELECT "i"."Id"
FROM "Items" AS "i"
WHERE "i"."Tenant" = @ef_filter__Tenant1 AND "i"."Tenant" <> @ef_filter__Tenant
LIMIT 2
""",
            //
            """
@ef_filter__Tenant1='2'
@ef_filter__Tenant='1'

SELECT "i"."Id"
FROM "Items" AS "i"
WHERE "i"."Tenant" = @ef_filter__Tenant1 AND "i"."Tenant" <> @ef_filter__Tenant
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

    public override async Task JSON_complex_collection_set_to_captured_value_and_contains_captured_element(bool async)
    {
        await base.JSON_complex_collection_set_to_captured_value_and_contains_captured_element(async);
        AssertSql(
            """
@items='[{"Number":1,"Details":{"City":"Calliaqua"}},{"Number":3,"Details":null}]' (Size = 73)

UPDATE "Roots" AS "r"
SET "Items" = @items
WHERE "r"."Id" = 3
""",
            //
            """
@entity_equality_item_Number='1' (Nullable = true)
@entity_equality_item_Details='{"City":"Kingstown"}' (Size = 20)

SELECT "r"."Id"
FROM "Roots" AS "r"
WHERE EXISTS (
    SELECT 1
    FROM (
        SELECT "i"."value" ->> 'Number' AS "Number", "i"."value" ->> 'Details' AS "Details"
        FROM json_each("r"."Items", '$') AS "i"
    ) AS "i0"
    WHERE "i0"."Number" = @entity_equality_item_Number AND "i0"."Details" = @entity_equality_item_Details)
LIMIT 2
""",
            //
            """
@entity_equality_item_Number='1' (Nullable = true)

SELECT "r"."Id"
FROM "Roots" AS "r"
WHERE EXISTS (
    SELECT 1
    FROM (
        SELECT "i"."value" ->> 'Number' AS "Number", "i"."value" ->> 'Details' AS "Details"
        FROM json_each("r"."Items", '$') AS "i"
    ) AS "i0"
    WHERE "i0"."Number" = @entity_equality_item_Number AND "i0"."Details" IS NULL)
LIMIT 2
""",
            //
            """
@entity_equality_item_Number='1' (Nullable = true)
@entity_equality_item_Details='{"City":"Calliaqua"}' (Size = 20)

SELECT "r"."Id"
FROM "Roots" AS "r"
WHERE EXISTS (
    SELECT 1
    FROM (
        SELECT "i"."value" ->> 'Number' AS "Number", "i"."value" ->> 'Details' AS "Details"
        FROM json_each("r"."Items", '$') AS "i"
    ) AS "i0"
    WHERE "i0"."Number" = @entity_equality_item_Number AND "i0"."Details" = @entity_equality_item_Details)
LIMIT 2
""");
    }

    public override async Task JSON_complex_property_compared_and_set_to_captured_value(bool async)
    {
        await base.JSON_complex_property_compared_and_set_to_captured_value(async);
        AssertSql(
            """
@entity_equality_details='{"City":"Kingstown","Street":"1 Bay Street"}' (Size = 44)

SELECT "c"."Id"
FROM "Customers" AS "c"
WHERE "c"."Billing" = @entity_equality_details
LIMIT 2
""",
            //
            """
@details='{"City":"Kingstown","Street":"1 Bay Street"}' (Size = 44)

UPDATE "Customers" AS "c"
SET "Billing" = @details
WHERE "c"."Id" = 2
""",
            //
            """
SELECT "c"."Id", "c"."Billing"
FROM "Customers" AS "c"
WHERE "c"."Id" = 2
LIMIT 2
""");
    }

    public override async Task ExecuteUpdate_table_split_complex_property_to_captured_value(bool async)
    {
        await base.ExecuteUpdate_table_split_complex_property_to_captured_value(async);
        AssertSql(
            """
@complex_type_details_Recipient='Updated' (Size = 7)
@complex_type_details_Address_City='Perth' (Size = 5)
@complex_type_details_Address_Street='3 Main Road' (Size = 11)
@complex_type_details_Address_District_State='West' (Size = 4)
@complex_type_details_Address_Region_State='WA' (Size = 2)

UPDATE "Customers" AS "c"
SET "Billing_Recipient" = @complex_type_details_Recipient,
    "Billing_Address_City" = @complex_type_details_Address_City,
    "Billing_Address_Street" = @complex_type_details_Address_Street,
    "Billing_Address_District_State" = @complex_type_details_Address_District_State,
    "Billing_Address_Region_State" = @complex_type_details_Address_Region_State
WHERE "c"."Id" = 2
""",
            //
            """
SELECT "c"."Id", "c"."Billing_Recipient", "c"."Billing_Address_City", "c"."Billing_Address_Street", "c"."Billing_Address_District_State", "c"."Billing_Address_Region_State"
FROM "Customers" AS "c"
ORDER BY "c"."Id"
""");
    }

    public override async Task JSON_complex_properties_with_different_json_property_names_compared_and_set_to_same_captured_value(bool async)
    {
        await base.JSON_complex_properties_with_different_json_property_names_compared_and_set_to_same_captured_value(async);
        AssertSql(
            """
@entity_equality_details='{"billingCity":"Kingstown"}' (Size = 27)
@entity_equality_details1='{"shippingCity":"Kingstown"}' (Size = 28)

SELECT "c"."Id"
FROM "Customers" AS "c"
WHERE "c"."Billing" = @entity_equality_details AND "c"."Shipping" = @entity_equality_details1
LIMIT 2
""",
            //
            """
@details='{"billingCity":"Kingstown"}' (Size = 27)
@details0='{"shippingCity":"Kingstown"}' (Size = 28)

UPDATE "Customers" AS "c"
SET "Billing" = @details,
    "Shipping" = @details0
WHERE "c"."Id" = 2
""",
            //
            """
SELECT "c"."Id", "c"."Billing", "c"."Shipping"
FROM "Customers" AS "c"
WHERE "c"."Id" = 2
LIMIT 2
""");
    }

    public override async Task ExecuteUpdate_table_split_complex_property_with_flattened_name_collision_to_captured_value(bool async)
    {
        await base.ExecuteUpdate_table_split_complex_property_with_flattened_name_collision_to_captured_value(async);
        AssertSql(
            """
@complex_type_details_Address_Region_Name='Charlotte' (Size = 9)
@complex_type_details_Address_City='Calliaqua' (Size = 9)
@complex_type_details_Address_Region_Name1='Saint George' (Size = 12)

UPDATE "Customers" AS "c"
SET "ReportedRegion" = @complex_type_details_Address_Region_Name,
    "Billing_Address_City" = @complex_type_details_Address_City,
    "ActualRegion" = @complex_type_details_Address_Region_Name1
""",
            //
            """
SELECT "c"."Id", "c"."ReportedRegion", "c"."Billing_Address_City", "c"."ActualRegion"
FROM "Customers" AS "c"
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
