// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Query;

public class AdHocMiscellaneousQuerySqliteTest(NonSharedFixture fixture) : AdHocMiscellaneousQueryRelationalTestBase(fixture)
{
    protected override ITestStoreFactory NonSharedTestStoreFactory
        => SqliteTestStoreFactory.Instance;

    protected override DbContextOptionsBuilder SetParameterizedCollectionMode(
        DbContextOptionsBuilder optionsBuilder,
        ParameterTranslationMode parameterizedCollectionMode)
    {
        new SqliteDbContextOptionsBuilder(optionsBuilder).UseParameterizedCollectionMode(parameterizedCollectionMode);

        return optionsBuilder;
    }

    protected override Task Seed2951(Context2951 context)
        => context.Database.ExecuteSqlRawAsync(
            """
CREATE TABLE ZeroKey (Id int);
INSERT INTO ZeroKey VALUES (NULL)
""");

    protected override async Task Seed30915(Context30915 context)
    {
        context.Statuses.AddRange(
            new Context30915.PickupStatus30915 { PickupStatusId = 1, Name = "Active" },
            new Context30915.PickupStatus30915 { PickupStatusId = 2, Name = "NoRequests" },
            new Context30915.PickupStatus30915 { PickupStatusId = 3, Name = "Busy" });

        context.Requests.AddRange(
            new Context30915.PickupRequest30915 { PickupStatusId = 1, Priority = 5 },
            new Context30915.PickupRequest30915 { PickupStatusId = 1, Priority = null },
            new Context30915.PickupRequest30915 { PickupStatusId = 3, Priority = 7 });

        await context.SaveChangesAsync();
    }

    public override async Task Projection_cast_between_time_types_with_same_store_type(bool async)
    {
        await base.Projection_cast_between_time_types_with_same_store_type(async);

        AssertSql(
            """
SELECT "e"."Time"
FROM "Events" AS "e"
ORDER BY "e"."Id"
""");
    }

    public override async Task Projection_with_nullable_and_converted_values(bool async)
    {
        await base.Projection_with_nullable_and_converted_values(async);

        AssertSql(
            """
SELECT "r"."Id", "r"."Name", "r"."Number", "r"."Status"
FROM "Rows" AS "r"
ORDER BY "r"."Id"
""");
    }

    public override async Task FromSql_with_reordered_columns(bool async)
    {
        await base.FromSql_with_reordered_columns(async);

        AssertSql(
            """
SELECT "Status", "Number", "Name", "Id" FROM "Rows"
""");
    }

    public override async Task Split_query_with_collection(bool async)
    {
        await base.Split_query_with_collection(async);

        AssertSql(
            """
SELECT "r"."Id", "r"."Name", "r"."Number", "r"."Status"
FROM "Rows" AS "r"
ORDER BY "r"."Id"
""",
            //
            """
SELECT "b"."Id", "b"."BufferedRowId", "b"."Name", "r"."Id"
FROM "Rows" AS "r"
INNER JOIN "BufferedChild" AS "b" ON "r"."Id" = "b"."BufferedRowId"
ORDER BY "r"."Id"
""");
    }

    public override async Task Average_with_cast()
    {
        await base.Average_with_cast();

        AssertSql(
            """
SELECT "p"."Id", "p"."DecimalColumn", "p"."DoubleColumn", "p"."FloatColumn", "p"."IntColumn", "p"."LongColumn", "p"."NullableDecimalColumn", "p"."NullableDoubleColumn", "p"."NullableFloatColumn", "p"."NullableIntColumn", "p"."NullableLongColumn", "p"."Price"
FROM "Prices" AS "p"
""",
            //
            """
SELECT ef_avg("p"."Price")
FROM "Prices" AS "p"
""",
            //
            """
SELECT AVG(CAST("p"."IntColumn" AS REAL))
FROM "Prices" AS "p"
""",
            //
            """
SELECT AVG(CAST("p"."NullableIntColumn" AS REAL))
FROM "Prices" AS "p"
""",
            //
            """
SELECT AVG(CAST("p"."LongColumn" AS REAL))
FROM "Prices" AS "p"
""",
            //
            """
SELECT AVG(CAST("p"."NullableLongColumn" AS REAL))
FROM "Prices" AS "p"
""",
            //
            """
SELECT AVG("p"."FloatColumn")
FROM "Prices" AS "p"
""",
            //
            """
SELECT AVG("p"."NullableFloatColumn")
FROM "Prices" AS "p"
""",
            //
            """
SELECT AVG("p"."DoubleColumn")
FROM "Prices" AS "p"
""",
            //
            """
SELECT AVG("p"."NullableDoubleColumn")
FROM "Prices" AS "p"
""",
            //
            """
SELECT ef_avg("p"."DecimalColumn")
FROM "Prices" AS "p"
""",
            //
            """
SELECT ef_avg("p"."NullableDecimalColumn")
FROM "Prices" AS "p"
""");
    }

    public override async Task Check_inlined_constants_redacting(bool async, bool enableSensitiveDataLogging)
    {
        await base.Check_inlined_constants_redacting(async, enableSensitiveDataLogging);

        if (!enableSensitiveDataLogging)
        {
            AssertSql(
                """
SELECT "t"."Id", "t"."Name"
FROM "TestEntities" AS "t"
WHERE "t"."Id" IN (?, ?, ?)
""",
                //
                """
SELECT "t"."Id", "t"."Name"
FROM "TestEntities" AS "t"
WHERE EXISTS (
    SELECT 1
    FROM (SELECT CAST(? AS INTEGER) AS "Value" UNION ALL VALUES (?), (?)) AS "i"
    WHERE "i"."Value" = "t"."Id")
""",
                //
                """
SELECT "t"."Id", "t"."Name"
FROM "TestEntities" AS "t"
WHERE ? = "t"."Id"
""");
        }
        else
        {
            AssertSql(
                """
SELECT "t"."Id", "t"."Name"
FROM "TestEntities" AS "t"
WHERE "t"."Id" IN (1, 2, 3)
""",
                //
                """
SELECT "t"."Id", "t"."Name"
FROM "TestEntities" AS "t"
WHERE EXISTS (
    SELECT 1
    FROM (SELECT CAST(1 AS INTEGER) AS "Value" UNION ALL VALUES (2), (3)) AS "i"
    WHERE "i"."Value" = "t"."Id")
""",
                //
                """
SELECT "t"."Id", "t"."Name"
FROM "TestEntities" AS "t"
WHERE 1 = "t"."Id"
""");
        }
    }

    public override async Task Coalesce_in_conditional_with_value_conversion(bool async)
    {
        await base.Coalesce_in_conditional_with_value_conversion(async);

        AssertSql(
            """
SELECT "d"."Id", CASE
    WHEN COALESCE("d"."Foo", 99) = 10 THEN 'A'
    ELSE 'B'
END AS "Foo"
FROM "Data" AS "d"
ORDER BY "d"."Id"
""");
    }

    public override async Task String_conversion_on_string_converted_enum_projection(bool async)
    {
        await base.String_conversion_on_string_converted_enum_projection(async);

        AssertSql(
            """
SELECT "u"."Role"
FROM "Users" AS "u"
ORDER BY "u"."Id"
""",
            //
            """
SELECT "u"."NullableRole"
FROM "Users" AS "u"
WHERE "u"."NullableRole" IS NOT NULL
ORDER BY "u"."Id"
""",
            //
            """
SELECT "u"."Role"
FROM "Users" AS "u"
ORDER BY "u"."Id"
""",
            //
            """
SELECT "u"."Role"
FROM "Users" AS "u"
ORDER BY "u"."Id"
""",
            //
            """
SELECT "u"."Role"
FROM "Users" AS "u"
WHERE "u"."Role" = 'Admin'
ORDER BY "u"."Id"
""",
            //
            """
SELECT "u"."Role"
FROM "Users" AS "u"
WHERE instr("u"."Role", 'Adm') > 0
ORDER BY "u"."Id"
""");
    }

    public override async Task Project_json_complex_collection_inside_collection_with_identity_resolution(bool async)
    {
        await base.Project_json_complex_collection_inside_collection_with_identity_resolution(async);

        AssertSql(
            """
SELECT "p0"."Id", "c"."Content" ->> 'Label' IS NULL, "c"."Content" ->> 'Label', "c"."Content" ->> 'Addresses', "c"."Id"
FROM (
    SELECT "p"."Id"
    FROM "Parents" AS "p"
    LIMIT 2
) AS "p0"
LEFT JOIN "Child" AS "c" ON "p0"."Id" = "c"."ParentId"
ORDER BY "p0"."Id"
""");
    }

    public override async Task Like_on_value_converted_string_column_does_not_produce_cast(bool async)
    {
        await base.Like_on_value_converted_string_column_does_not_produce_cast(async);

        AssertSql(
            """
SELECT "u"."Id", "u"."Name"
FROM "Users" AS "u"
WHERE "u"."Name" LIKE 'Name%'
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task Projection_cast_between_clr_types_with_same_store_type(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<Context39782>(
            seed: async context =>
            {
                context.Events.AddRange(
                    new Context39782.Event
                    {
                        Timestamp = new DateOnly(2000, 2, 29),
                        NullableTimestamp = new DateOnly(2000, 2, 29)
                    },
                    new Context39782.Event { Timestamp = new DateOnly(2024, 1, 2) });
                await context.SaveChangesAsync();
            });
        using var context = contextFactory.CreateDbContext();
        ClearLog();

        var query = context.Events.Select(e => (DateTimeOffset)(object)e.Timestamp);
        Assert.Equal(
            """
SELECT "e"."Timestamp"
FROM "Events" AS "e"
""",
            query.ToQueryString());

        var results = async ? await query.ToListAsync() : query.ToList();
        Assert.Equal(
            [new DateTimeOffset(2000, 2, 29, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2024, 1, 2, 0, 0, 0, TimeSpan.Zero)],
            results.OrderBy(e => e));

        var nestedQuery = context.Events.OrderBy(e => e.Id)
            .Select(e => new { e.Id, Timestamp = (DateTimeOffset?)(object?)e.NullableTimestamp });
        var nestedResults = async ? await nestedQuery.ToListAsync() : nestedQuery.ToList();
        Assert.Collection(
            nestedResults,
            e =>
            {
                Assert.Equal(1, e.Id);
                Assert.Equal(new DateTimeOffset(2000, 2, 29, 0, 0, 0, TimeSpan.Zero), e.Timestamp);
            },
            e =>
            {
                Assert.Equal(2, e.Id);
                Assert.Null(e.Timestamp);
            });

        var coalescedQuery = context.Events.OrderBy(e => e.Id)
            .Select(e => (DateTimeOffset)(object)(e.NullableTimestamp ?? e.Timestamp));
        var coalescedResults = async ? await coalescedQuery.ToListAsync() : coalescedQuery.ToList();
        Assert.Equal(
            [new DateTimeOffset(2000, 2, 29, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2024, 1, 2, 0, 0, 0, TimeSpan.Zero)],
            coalescedResults);

        var containsQuery = context.Events.OrderBy(e => e.Id)
            .Select(e => context.Events
                .Where(inner => inner.Id == 2)
                .Select(inner => (DateTimeOffset?)(object?)inner.NullableTimestamp)
                .Contains((DateTimeOffset?)(object?)e.NullableTimestamp));
        var containsResults = async ? await containsQuery.ToListAsync() : containsQuery.ToList();
        Assert.Equal([false, true], containsResults);

        var numericQuery = context.Events.OrderBy(e => e.Id).Select(e => (double)e.Id);
        var numericResults = async ? await numericQuery.ToListAsync() : numericQuery.ToList();
        Assert.Equal([1.0, 2.0], numericResults);

        AssertSql(
            """
SELECT "e"."Timestamp"
FROM "Events" AS "e"
""",
            //
            """
SELECT "e"."Id", "e"."NullableTimestamp" AS "Timestamp"
FROM "Events" AS "e"
ORDER BY "e"."Id"
""",
            //
            """
SELECT COALESCE("e"."NullableTimestamp", "e"."Timestamp")
FROM "Events" AS "e"
ORDER BY "e"."Id"
""",
            //
            """
SELECT EXISTS (
    SELECT 1
    FROM "Events" AS "e0"
    WHERE "e0"."Id" = 2 AND ("e0"."NullableTimestamp" = "e"."NullableTimestamp" OR ("e0"."NullableTimestamp" IS NULL AND "e"."NullableTimestamp" IS NULL)))
FROM "Events" AS "e"
ORDER BY "e"."Id"
""",
            //
            """
SELECT CAST("e"."Id" AS REAL)
FROM "Events" AS "e"
ORDER BY "e"."Id"
""");
    }

    public class Context39782(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Event> Events => Set<Event>();

        public class Event
        {
            public int Id { get; set; }
            public DateOnly Timestamp { get; set; }
            public DateOnly? NullableTimestamp { get; set; }
        }
    }

    #region 13146

    [Fact]
    public async Task Unconstrained_required_reference_uses_left_join()
    {
        var contextFactory = await InitializeNonSharedTest<Context13146>();
        using var context = contextFactory.CreateDbContext();

        _ = await context.Set<Dependent13146>().Include(e => e.Principal).ToListAsync();

        AssertSql(
            """
SELECT "d"."Id", "d"."PrincipalId", "p"."Id"
FROM "Dependent13146" AS "d"
LEFT JOIN "Principal13146" AS "p" ON "d"."PrincipalId" = "p"."Id"
""");
    }

    protected class Context13146(DbContextOptions options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Dependent13146>()
                .HasOne(e => e.Principal).WithMany()
                .HasForeignKey(e => e.PrincipalId)
                .IsRequired()
                .IsConstrained(false);
    }

    protected class Principal13146
    {
        public int Id { get; set; }
    }

    protected class Dependent13146
    {
        public int Id { get; set; }
        public int PrincipalId { get; set; }
        public Principal13146 Principal { get; set; } = null!;
    }

    #endregion

    #region 13146-prune

    [Fact]
    public async Task Unconstrained_join_is_not_pruned()
    {
        var contextFactory = await InitializeNonSharedTest<Context13146Prune>();
        using var context = contextFactory.CreateDbContext();

        var query = from d in context.Set<Dependent13146Prune>()
                    join p in context.Set<Principal13146Prune>() on d.PrincipalId equals p.Id
                    select d.Id;
        _ = await query.ToListAsync();

        AssertSql(
            """
SELECT "d"."Id"
FROM "Dependent13146Prune" AS "d"
INNER JOIN "Principal13146Prune" AS "p" ON "d"."PrincipalId" = "p"."Id"
""");
    }

    protected class Context13146Prune(DbContextOptions options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Dependent13146Prune>()
                .HasOne<Principal13146Prune>().WithMany()
                .HasForeignKey(e => e.PrincipalId)
                .IsRequired()
                .IsConstrained(false);
    }

    protected class Principal13146Prune
    {
        public int Id { get; set; }
    }

    protected class Dependent13146Prune
    {
        public int Id { get; set; }
        public int PrincipalId { get; set; }
    }

    #endregion

    #region 13146-save

    [Fact]
    public async Task Dangling_required_unconstrained_FK_saves_without_error()
    {
        var contextFactory = await InitializeNonSharedTest<Context13146Save>();
        using var context = contextFactory.CreateDbContext();

        // Add a dependent whose FK references a non-existent principal.
        // Because the FK is unconstrained, no FK constraint exists in the schema,
        // so the INSERT must succeed even though the referenced row is absent.
        context.Add(new Dependent13146Save { Id = 1, PrincipalId = 12345 });

        var saved = await context.SaveChangesAsync();

        Assert.Equal(1, saved);
    }

    protected class Context13146Save(DbContextOptions options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Dependent13146Save>()
                .HasOne<Principal13146Save>().WithMany()
                .HasForeignKey(e => e.PrincipalId)
                .IsRequired()
                .IsConstrained(false);
    }

    protected class Principal13146Save
    {
        public int Id { get; set; }
    }

    protected class Dependent13146Save
    {
        public int Id { get; set; }
        public int PrincipalId { get; set; }
    }

    #endregion

    #region 30915

    public override async Task Anon_whole_object_GroupJoin_DefaultIfEmpty()
    {
        await base.Anon_whole_object_GroupJoin_DefaultIfEmpty();

        AssertSql(
            """
SELECT "s"."PickupStatusId", "r0"."pickupStatusId", "r0"."Count", "r0"."marker"
FROM "Statuses" AS "s"
LEFT JOIN (
    SELECT "r"."PickupStatusId" AS "pickupStatusId", COUNT(*) AS "Count", 1 AS "marker"
    FROM "Requests" AS "r"
    GROUP BY "r"."PickupStatusId"
) AS "r0" ON "s"."PickupStatusId" = "r0"."pickupStatusId"
ORDER BY "s"."PickupStatusId"
""");
    }

    public override async Task Anon_whole_object_LeftJoin_operator()
    {
        await base.Anon_whole_object_LeftJoin_operator();

        AssertSql(
            """
SELECT "s"."PickupStatusId", "r0"."pickupStatusId", "r0"."Count", "r0"."marker"
FROM "Statuses" AS "s"
LEFT JOIN (
    SELECT "r"."PickupStatusId" AS "pickupStatusId", COUNT(*) AS "Count", 1 AS "marker"
    FROM "Requests" AS "r"
    GROUP BY "r"."PickupStatusId"
) AS "r0" ON "s"."PickupStatusId" = "r0"."pickupStatusId"
ORDER BY "s"."PickupStatusId"
""");
    }

    public override async Task Anon_client_null_check_GroupJoin()
    {
        await base.Anon_client_null_check_GroupJoin();

        AssertSql(
            """
SELECT "s"."PickupStatusId", "r0"."pickupStatusId", "r0"."Count", "r0"."marker"
FROM "Statuses" AS "s"
LEFT JOIN (
    SELECT "r"."PickupStatusId" AS "pickupStatusId", COUNT(*) AS "Count", 1 AS "marker"
    FROM "Requests" AS "r"
    GROUP BY "r"."PickupStatusId"
) AS "r0" ON "s"."PickupStatusId" = "r0"."pickupStatusId"
ORDER BY "s"."PickupStatusId"
""");
    }

    public override async Task Anon_client_null_check_LeftJoin_operator()
    {
        await base.Anon_client_null_check_LeftJoin_operator();

        AssertSql(
            """
SELECT "s"."PickupStatusId", "r0"."pickupStatusId", "r0"."Count", "r0"."marker"
FROM "Statuses" AS "s"
LEFT JOIN (
    SELECT "r"."PickupStatusId" AS "pickupStatusId", COUNT(*) AS "Count", 1 AS "marker"
    FROM "Requests" AS "r"
    GROUP BY "r"."PickupStatusId"
) AS "r0" ON "s"."PickupStatusId" = "r0"."pickupStatusId"
ORDER BY "s"."PickupStatusId"
""");
    }

    public override async Task Anon_member_only_nullable_cast()
    {
        await base.Anon_member_only_nullable_cast();

        AssertSql(
            """
SELECT "s"."PickupStatusId", "r0"."Count"
FROM "Statuses" AS "s"
LEFT JOIN (
    SELECT "r"."PickupStatusId" AS "pickupStatusId", COUNT(*) AS "Count"
    FROM "Requests" AS "r"
    GROUP BY "r"."PickupStatusId"
) AS "r0" ON "s"."PickupStatusId" = "r0"."pickupStatusId"
ORDER BY "s"."PickupStatusId"
""");
    }

    public override async Task Dto_memberinit_whole_object_LeftJoin()
    {
        await base.Dto_memberinit_whole_object_LeftJoin();

        AssertSql(
            """
SELECT "s"."PickupStatusId", "r0"."PickupStatusId", "r0"."Count", "r0"."marker"
FROM "Statuses" AS "s"
LEFT JOIN (
    SELECT "r"."PickupStatusId", COUNT(*) AS "Count", 1 AS "marker"
    FROM "Requests" AS "r"
    GROUP BY "r"."PickupStatusId"
) AS "r0" ON "s"."PickupStatusId" = "r0"."PickupStatusId"
ORDER BY "s"."PickupStatusId"
""");
    }

    public override async Task Nested_anon_whole_object()
    {
        await base.Nested_anon_whole_object();

        AssertSql(
            """
SELECT "s"."PickupStatusId", "r0"."pickupStatusId", "r0"."Count", "r0"."marker"
FROM "Statuses" AS "s"
LEFT JOIN (
    SELECT "r"."PickupStatusId" AS "pickupStatusId", COUNT(*) AS "Count", 1 AS "marker"
    FROM "Requests" AS "r"
    GROUP BY "r"."PickupStatusId"
) AS "r0" ON "s"."PickupStatusId" = "r0"."pickupStatusId"
ORDER BY "s"."PickupStatusId"
""");
    }

    public override async Task Distinct_after_join_member()
    {
        await base.Distinct_after_join_member();

        AssertSql(
            """
SELECT DISTINCT "s"."PickupStatusId", "r0"."pickupStatusId", "r0"."Count", "r0"."marker"
FROM "Statuses" AS "s"
LEFT JOIN (
    SELECT "r"."PickupStatusId" AS "pickupStatusId", COUNT(*) AS "Count", 1 AS "marker"
    FROM "Requests" AS "r"
    GROUP BY "r"."PickupStatusId"
) AS "r0" ON "s"."PickupStatusId" = "r0"."pickupStatusId"
""");
    }

    public override async Task Take_after_join_whole_object()
    {
        await base.Take_after_join_whole_object();

        AssertSql(
            """
@p='10'

SELECT "s"."PickupStatusId", "r0"."pickupStatusId", "r0"."Count", "r0"."marker"
FROM "Statuses" AS "s"
LEFT JOIN (
    SELECT "r"."PickupStatusId" AS "pickupStatusId", COUNT(*) AS "Count", 1 AS "marker"
    FROM "Requests" AS "r"
    GROUP BY "r"."PickupStatusId"
) AS "r0" ON "s"."PickupStatusId" = "r0"."pickupStatusId"
ORDER BY "s"."PickupStatusId"
LIMIT max(@p, 0)
""");
    }

    public override async Task Projected_object_with_nullable_member()
    {
        await base.Projected_object_with_nullable_member();

        AssertSql(
            """
SELECT "s"."PickupStatusId", "r0"."pickupStatusId", "r0"."MaxPriority", "r0"."marker"
FROM "Statuses" AS "s"
LEFT JOIN (
    SELECT "r"."PickupStatusId" AS "pickupStatusId", MAX("r"."Priority") AS "MaxPriority", 1 AS "marker"
    FROM "Requests" AS "r"
    GROUP BY "r"."PickupStatusId"
) AS "r0" ON "s"."PickupStatusId" = "r0"."pickupStatusId"
ORDER BY "s"."PickupStatusId"
""");
    }

    public override async Task Projected_object_with_string_member()
    {
        await base.Projected_object_with_string_member();

        AssertSql(
            """
SELECT "s"."PickupStatusId", "r0"."pickupStatusId", "r0"."Count", "r0"."Name", "r0"."marker"
FROM "Statuses" AS "s"
LEFT JOIN (
    SELECT "r"."PickupStatusId" AS "pickupStatusId", COUNT(*) AS "Count", 'cat' AS "Name", 1 AS "marker"
    FROM "Requests" AS "r"
    GROUP BY "r"."PickupStatusId"
) AS "r0" ON "s"."PickupStatusId" = "r0"."pickupStatusId"
ORDER BY "s"."PickupStatusId"
""");
    }

    public override async Task Projected_object_all_nullable_members()
    {
        await base.Projected_object_all_nullable_members();

        AssertSql(
            """
SELECT "s"."PickupStatusId", "r0"."pickupStatusId", "r0"."MaxPriority", "r0"."marker"
FROM "Statuses" AS "s"
LEFT JOIN (
    SELECT "r"."PickupStatusId" AS "pickupStatusId", MAX("r"."Priority") AS "MaxPriority", 1 AS "marker"
    FROM "Requests" AS "r"
    GROUP BY "r"."PickupStatusId"
) AS "r0" ON "s"."PickupStatusId" = "r0"."pickupStatusId"
ORDER BY "s"."PickupStatusId"
""");
    }

    public override async Task Matched_row_with_null_aggregate_keeps_object_non_null()
    {
        await base.Matched_row_with_null_aggregate_keeps_object_non_null();

        AssertSql(
            """
SELECT "s"."PickupStatusId", "r0"."pickupStatusId", "r0"."MaxPriority", "r0"."marker"
FROM "Statuses" AS "s"
LEFT JOIN (
    SELECT "r"."PickupStatusId" AS "pickupStatusId", MAX("r"."Priority") AS "MaxPriority", 1 AS "marker"
    FROM "Requests" AS "r"
    GROUP BY "r"."PickupStatusId"
) AS "r0" ON "s"."PickupStatusId" = "r0"."pickupStatusId"
ORDER BY "s"."PickupStatusId"
""");
    }

    public override async Task Bare_whole_object_projection_is_null_on_no_match()
    {
        await base.Bare_whole_object_projection_is_null_on_no_match();

        AssertSql(
            """
SELECT "r0"."pickupStatusId", "r0"."Count", "r0"."marker"
FROM "Statuses" AS "s"
LEFT JOIN (
    SELECT "r"."PickupStatusId" AS "pickupStatusId", COUNT(*) AS "Count", 1 AS "marker"
    FROM "Requests" AS "r"
    GROUP BY "r"."PickupStatusId"
) AS "r0" ON "s"."PickupStatusId" = "r0"."pickupStatusId"
ORDER BY "s"."PickupStatusId"
""");
    }

    public override async Task User_member_named_marker_does_not_collide_with_synthetic_marker()
    {
        await base.User_member_named_marker_does_not_collide_with_synthetic_marker();

        AssertSql(
            """
SELECT "s"."PickupStatusId", "r0"."pickupStatusId", "r0"."marker", "r0"."marker0" AS "marker"
FROM "Statuses" AS "s"
LEFT JOIN (
    SELECT "r"."PickupStatusId" AS "pickupStatusId", COUNT(*) AS "marker", 1 AS "marker0"
    FROM "Requests" AS "r"
    GROUP BY "r"."PickupStatusId"
) AS "r0" ON "s"."PickupStatusId" = "r0"."pickupStatusId"
ORDER BY "s"."PickupStatusId"
""");
    }

    public override async Task Anon_whole_object_GroupJoin_DefaultIfEmpty_sync()
    {
        await base.Anon_whole_object_GroupJoin_DefaultIfEmpty_sync();

        AssertSql(
            """
SELECT "s"."PickupStatusId", "r0"."pickupStatusId", "r0"."Count", "r0"."marker"
FROM "Statuses" AS "s"
LEFT JOIN (
    SELECT "r"."PickupStatusId" AS "pickupStatusId", COUNT(*) AS "Count", 1 AS "marker"
    FROM "Requests" AS "r"
    GROUP BY "r"."PickupStatusId"
) AS "r0" ON "s"."PickupStatusId" = "r0"."pickupStatusId"
ORDER BY "s"."PickupStatusId"
""");
    }

    public override async Task Projected_object_with_decimal_member()
    {
        await base.Projected_object_with_decimal_member();

        AssertSql(
            """
SELECT "s"."PickupStatusId", "r0"."pickupStatusId", "r0"."Total", "r0"."marker"
FROM "Statuses" AS "s"
LEFT JOIN (
    SELECT "r"."PickupStatusId" AS "pickupStatusId", COALESCE(ef_sum(CAST("r"."PickupStatusId" AS TEXT)), '0.0') AS "Total", 1 AS "marker"
    FROM "Requests" AS "r"
    GROUP BY "r"."PickupStatusId"
) AS "r0" ON "s"."PickupStatusId" = "r0"."pickupStatusId"
ORDER BY "s"."PickupStatusId"
""");
    }

    public override async Task Composed_user_marker_projection_into_subquery_self_heals()
    {
        await base.Composed_user_marker_projection_into_subquery_self_heals();

        AssertSql(
            """
SELECT "s0"."PickupStatusId", "s0"."pickupStatusId0" AS "pickupStatusId", "s0"."marker", "s0"."marker0" AS "marker"
FROM (
    SELECT DISTINCT "s"."PickupStatusId", "r0"."pickupStatusId" AS "pickupStatusId0", "r0"."marker", "r0"."marker0"
    FROM "Statuses" AS "s"
    LEFT JOIN (
        SELECT "r"."PickupStatusId" AS "pickupStatusId", COUNT(*) AS "marker", 1 AS "marker0"
        FROM "Requests" AS "r"
        GROUP BY "r"."PickupStatusId"
    ) AS "r0" ON "s"."PickupStatusId" = "r0"."pickupStatusId"
) AS "s0"
ORDER BY "s0"."PickupStatusId"
""");
    }

    public override async Task Nested_transparent_identifier_of_entities_as_leftjoin_inner()
    {
        await base.Nested_transparent_identifier_of_entities_as_leftjoin_inner();

        AssertSql(
            """
SELECT "s"."PickupStatusId", "s1"."Id", "s1"."PickupStatusId", "s1"."Priority", "s1"."PickupStatusId0", "s1"."Name"
FROM "Statuses" AS "s"
LEFT JOIN (
    SELECT "r"."Id", "r"."PickupStatusId", "r"."Priority", "s0"."PickupStatusId" AS "PickupStatusId0", "s0"."Name"
    FROM "Requests" AS "r"
    INNER JOIN "Statuses" AS "s0" ON "r"."PickupStatusId" = "s0"."PickupStatusId"
) AS "s1" ON "s"."PickupStatusId" = "s1"."PickupStatusId0"
ORDER BY "s"."PickupStatusId"
""");
    }

    public override async Task Distinct_with_unconsumed_marker_is_benign()
    {
        await base.Distinct_with_unconsumed_marker_is_benign();

        AssertSql(
            """
SELECT "s0"."PickupStatusId", "s0"."pickupStatusId0", "s0"."Count", "s0"."marker"
FROM (
    SELECT DISTINCT "s"."PickupStatusId", "r0"."pickupStatusId" AS "pickupStatusId0", "r0"."Count", "r0"."marker"
    FROM "Statuses" AS "s"
    LEFT JOIN (
        SELECT "r"."PickupStatusId" AS "pickupStatusId", COUNT(*) AS "Count", 1 AS "marker"
        FROM "Requests" AS "r"
        GROUP BY "r"."PickupStatusId"
    ) AS "r0" ON "s"."PickupStatusId" = "r0"."pickupStatusId"
) AS "s0"
ORDER BY "s0"."PickupStatusId"
""");
    }

    public override async Task Member_only_access_nested_two_joins_deep()
    {
        await base.Member_only_access_nested_two_joins_deep();

        AssertSql(
            """
SELECT "s0"."PickupStatusId", "s0"."Name", "s1"."marker" IS NULL, "s1"."pickupStatusId0", "s1"."Count"
FROM (
    SELECT DISTINCT "s"."PickupStatusId", "r0"."pickupStatusId" AS "pickupStatusId0", "r0"."Count", "r0"."marker"
    FROM "Statuses" AS "s"
    LEFT JOIN (
        SELECT "r"."PickupStatusId" AS "pickupStatusId", COUNT(*) AS "Count", 1 AS "marker"
        FROM "Requests" AS "r"
        GROUP BY "r"."PickupStatusId"
    ) AS "r0" ON "s"."PickupStatusId" = "r0"."pickupStatusId"
) AS "s1"
INNER JOIN "Statuses" AS "s0" ON "s1"."PickupStatusId" = "s0"."PickupStatusId"
ORDER BY "s0"."PickupStatusId"
""");
    }

    public override async Task Second_join_after_then_whole_object()
    {
        await base.Second_join_after_then_whole_object();

        AssertSql(
            """
SELECT "s0"."PickupStatusId", "r0"."pickupStatusId", "r0"."Count", "r0"."marker"
FROM "Statuses" AS "s"
LEFT JOIN (
    SELECT "r"."PickupStatusId" AS "pickupStatusId", COUNT(*) AS "Count", 1 AS "marker"
    FROM "Requests" AS "r"
    GROUP BY "r"."PickupStatusId"
) AS "r0" ON "s"."PickupStatusId" = "r0"."pickupStatusId"
INNER JOIN "Statuses" AS "s0" ON "s"."PickupStatusId" = "s0"."PickupStatusId"
ORDER BY "s0"."PickupStatusId"
""");
    }

    public override async Task GroupBy_after_join_then_whole_object()
    {
        await base.GroupBy_after_join_then_whole_object();

        AssertSql(
            """
SELECT "s0"."PickupStatusId" AS "key", "s0"."pickupStatusId0" AS "pickupStatusId", "s0"."Count", "s0"."marker"
FROM (
    SELECT "s"."PickupStatusId", "r0"."pickupStatusId" AS "pickupStatusId0", "r0"."Count", "r0"."marker", ROW_NUMBER() OVER(PARTITION BY "s"."PickupStatusId" ORDER BY "s"."PickupStatusId", "r0"."pickupStatusId") AS "row"
    FROM "Statuses" AS "s"
    LEFT JOIN (
        SELECT "r"."PickupStatusId" AS "pickupStatusId", COUNT(*) AS "Count", 1 AS "marker"
        FROM "Requests" AS "r"
        GROUP BY "r"."PickupStatusId"
    ) AS "r0" ON "s"."PickupStatusId" = "r0"."pickupStatusId"
) AS "s0"
WHERE "s0"."row" <= 1
ORDER BY "s0"."PickupStatusId"
""");
    }

    public override async Task GroupBy_after_join_then_whole_object_nested_in_wrapper()
    {
        await base.GroupBy_after_join_then_whole_object_nested_in_wrapper();

        // SQL is intentionally identical to the flat GroupBy_after_join_then_whole_object variant -- the wrapper is
        // client-side-only nesting, so it changes no SQL. This test exists to exercise the nested-node rekey path.
        AssertSql(
            """
SELECT "s0"."PickupStatusId" AS "key", "s0"."pickupStatusId0" AS "pickupStatusId", "s0"."Count", "s0"."marker"
FROM (
    SELECT "s"."PickupStatusId", "r0"."pickupStatusId" AS "pickupStatusId0", "r0"."Count", "r0"."marker", ROW_NUMBER() OVER(PARTITION BY "s"."PickupStatusId" ORDER BY "s"."PickupStatusId", "r0"."pickupStatusId") AS "row"
    FROM "Statuses" AS "s"
    LEFT JOIN (
        SELECT "r"."PickupStatusId" AS "pickupStatusId", COUNT(*) AS "Count", 1 AS "marker"
        FROM "Requests" AS "r"
        GROUP BY "r"."PickupStatusId"
    ) AS "r0" ON "s"."PickupStatusId" = "r0"."pickupStatusId"
) AS "s0"
WHERE "s0"."row" <= 1
ORDER BY "s0"."PickupStatusId"
""");
    }

    public override async Task GroupBy_after_join_then_whole_object_dto_memberinit()
    {
        await base.GroupBy_after_join_then_whole_object_dto_memberinit();

        AssertSql(
            """
SELECT "s0"."PickupStatusId" AS "key", "s0"."PickupStatusId0" AS "PickupStatusId", "s0"."Count", "s0"."marker"
FROM (
    SELECT "s"."PickupStatusId", "r0"."PickupStatusId" AS "PickupStatusId0", "r0"."Count", "r0"."marker", ROW_NUMBER() OVER(PARTITION BY "s"."PickupStatusId" ORDER BY "s"."PickupStatusId", "r0"."PickupStatusId") AS "row"
    FROM "Statuses" AS "s"
    LEFT JOIN (
        SELECT "r"."PickupStatusId", COUNT(*) AS "Count", 1 AS "marker"
        FROM "Requests" AS "r"
        GROUP BY "r"."PickupStatusId"
    ) AS "r0" ON "s"."PickupStatusId" = "r0"."PickupStatusId"
) AS "s0"
WHERE "s0"."row" <= 1
ORDER BY "s0"."PickupStatusId"
""");
    }

    public override async Task GroupBy_after_join_then_whole_object_struct()
    {
        await base.GroupBy_after_join_then_whole_object_struct();

        AssertSql(
            """
SELECT "s0"."PickupStatusId" AS "key", "s0"."PickupStatusId0" AS "PickupStatusId", "s0"."Count", "s0"."marker"
FROM (
    SELECT "s"."PickupStatusId", "r0"."PickupStatusId" AS "PickupStatusId0", "r0"."Count", "r0"."marker", ROW_NUMBER() OVER(PARTITION BY "s"."PickupStatusId" ORDER BY "s"."PickupStatusId", "r0"."PickupStatusId") AS "row"
    FROM "Statuses" AS "s"
    LEFT JOIN (
        SELECT "r"."PickupStatusId", COUNT(*) AS "Count", 1 AS "marker"
        FROM "Requests" AS "r"
        GROUP BY "r"."PickupStatusId"
    ) AS "r0" ON "s"."PickupStatusId" = "r0"."PickupStatusId"
) AS "s0"
WHERE "s0"."row" <= 1
ORDER BY "s0"."PickupStatusId"
""");
    }

    public override async Task Two_left_joined_nonentity_objects_second_marker_orphaned()
    {
        await base.Two_left_joined_nonentity_objects_second_marker_orphaned();

        AssertSql(
            """
SELECT "s"."PickupStatusId", "r0"."pickupStatusId", "r0"."Count", "r0"."marker", "r2"."pickupStatusId", "r2"."Count", "r2"."marker"
FROM "Statuses" AS "s"
LEFT JOIN (
    SELECT "r"."PickupStatusId" AS "pickupStatusId", COUNT(*) AS "Count", 1 AS "marker"
    FROM "Requests" AS "r"
    GROUP BY "r"."PickupStatusId"
) AS "r0" ON "s"."PickupStatusId" = "r0"."pickupStatusId"
LEFT JOIN (
    SELECT "r1"."PickupStatusId" AS "pickupStatusId", COUNT(*) AS "Count", 1 AS "marker"
    FROM "Requests" AS "r1"
    GROUP BY "r1"."PickupStatusId"
) AS "r2" ON "s"."PickupStatusId" = "r2"."pickupStatusId"
ORDER BY "s"."PickupStatusId"
""");
    }

    public override async Task Three_sequential_joins_marker_survives_two_remaps()
    {
        await base.Three_sequential_joins_marker_survives_two_remaps();

        AssertSql(
            """
SELECT "s1"."PickupStatusId", "r0"."pickupStatusId", "r0"."Count", "r0"."marker"
FROM "Statuses" AS "s"
LEFT JOIN (
    SELECT "r"."PickupStatusId" AS "pickupStatusId", COUNT(*) AS "Count", 1 AS "marker"
    FROM "Requests" AS "r"
    GROUP BY "r"."PickupStatusId"
) AS "r0" ON "s"."PickupStatusId" = "r0"."pickupStatusId"
INNER JOIN "Statuses" AS "s0" ON "s"."PickupStatusId" = "s0"."PickupStatusId"
INNER JOIN "Statuses" AS "s1" ON "s0"."PickupStatusId" = "s1"."PickupStatusId"
ORDER BY "s1"."PickupStatusId"
""");
    }

    public override async Task Marker_object_nested_in_outer_wrapper_across_second_join()
    {
        await base.Marker_object_nested_in_outer_wrapper_across_second_join();

        AssertSql(
            """
SELECT "s0"."PickupStatusId", "r0"."pickupStatusId", "r0"."Count", "r0"."marker"
FROM "Statuses" AS "s"
LEFT JOIN (
    SELECT "r"."PickupStatusId" AS "pickupStatusId", COUNT(*) AS "Count", 1 AS "marker"
    FROM "Requests" AS "r"
    GROUP BY "r"."PickupStatusId"
) AS "r0" ON "s"."PickupStatusId" = "r0"."pickupStatusId"
INNER JOIN "Statuses" AS "s0" ON "s"."PickupStatusId" = "s0"."PickupStatusId"
ORDER BY "s0"."PickupStatusId"
""");
    }

    #endregion

    #region 33663

    public override async Task GroupBy_nullable_foreign_key_in_anonymous_key(bool async)
    {
        await base.GroupBy_nullable_foreign_key_in_anonymous_key(async);

        AssertSql(
            """
SELECT "c"."CountryId", "c"."Id"
FROM "Companies" AS "c"
ORDER BY "c"."CountryId"
""",
            //
            """
SELECT "c"."CountryId", "c"."Id"
FROM "Companies" AS "c"
ORDER BY "c"."CountryId", "c"."Id"
""",
            //
            """
SELECT "c"."CountryId", DENSE_RANK() OVER(ORDER BY "c"."CountryId"), "c"."Id"
FROM "Companies" AS "c"
ORDER BY "c"."CountryId"
""",
            //
            """
SELECT "c"."CountryId", "c"."Id", DENSE_RANK() OVER(ORDER BY "c"."CountryId", "c"."Id")
FROM "Companies" AS "c"
ORDER BY "c"."CountryId", "c"."Id"
""");
    }

    #endregion

    #region 39241

    public override async Task GroupBy_elements_with_keys_differing_only_in_case(bool async)
    {
        await base.GroupBy_elements_with_keys_differing_only_in_case(async);

        AssertSql(
            """
SELECT "e"."DepartmentName", DENSE_RANK() OVER(ORDER BY "e"."DepartmentName"), "e"."Name"
FROM "Employees" AS "e"
ORDER BY "e"."DepartmentName"
""");
    }

    #endregion

    #region 31388

    public override async Task Keyless_entity_final_GroupBy_with_ToDictionary(bool async)
    {
        await base.Keyless_entity_final_GroupBy_with_ToDictionary(async);

        AssertSql(
            """
SELECT "s"."Region", "s"."Product", "s"."Amount", "s"."Category"
FROM "Sales" AS "s"
WHERE "s"."Amount" > 0
ORDER BY "s"."Region", "s"."Product"
""");
    }

    public override async Task Keyless_entity_final_GroupBy_with_elements(bool async)
    {
        await base.Keyless_entity_final_GroupBy_with_elements(async);

        AssertSql(
            """
SELECT "s"."Region", "s"."Amount", "s"."Category", "s"."Product"
FROM "Sales" AS "s"
ORDER BY "s"."Region"
""");
    }

    public override async Task Keyless_entity_final_GroupBy_with_null_key(bool async)
    {
        await base.Keyless_entity_final_GroupBy_with_null_key(async);

        AssertSql(
            """
SELECT "s"."Category", "s"."Amount", "s"."Product", "s"."Region"
FROM "Sales" AS "s"
ORDER BY "s"."Category"
""");
    }

    public override async Task Keyless_entity_final_GroupBy_with_computed_key(bool async)
    {
        await base.Keyless_entity_final_GroupBy_with_computed_key(async);

        AssertSql(
            """
SELECT "s0"."Key", "s0"."Amount", "s0"."Category", "s0"."Product", "s0"."Region"
FROM (
    SELECT "s"."Amount", "s"."Category", "s"."Product", "s"."Region", "s"."Amount" % 2 AS "Key"
    FROM "Sales" AS "s"
) AS "s0"
ORDER BY "s0"."Key"
""");
    }

    #endregion

    #region 33494

    public override async Task Final_GroupBy_over_set_operation(bool async)
    {
        await base.Final_GroupBy_over_set_operation(async);

        AssertSql(
            """
SELECT "u"."Name", "u"."Id"
FROM (
    SELECT "m"."Id", "m"."Name"
    FROM "Managers" AS "m"
    WHERE "m"."Name" <> 'Cheng'
    UNION ALL
    SELECT "m0"."Id", "m0"."Name"
    FROM "Managers" AS "m0"
    WHERE "m0"."Name" = 'Cheng'
) AS "u"
ORDER BY "u"."Name"
""");
    }

    public override async Task Final_GroupBy_over_Except_with_collection(bool async)
    {
        await base.Final_GroupBy_over_Except_with_collection(async);

        AssertSql(
            """
SELECT "e1"."Name", "e1"."c", "e0"."Id"
FROM (
    SELECT "e"."Name", COUNT(*) AS "c"
    FROM (
        SELECT "m"."Id", "m"."Name"
        FROM "Companies" AS "c"
        INNER JOIN "Managers" AS "m" ON "c"."ManagerId" = "m"."Id"
        EXCEPT
        SELECT "m0"."Id", "m0"."Name"
        FROM "Managers" AS "m0"
        WHERE "m0"."Name" = 'Cheng'
    ) AS "e"
    GROUP BY "e"."Name"
) AS "e1"
LEFT JOIN (
    SELECT "m1"."Id", "m1"."Name"
    FROM "Companies" AS "c0"
    INNER JOIN "Managers" AS "m1" ON "c0"."ManagerId" = "m1"."Id"
    EXCEPT
    SELECT "m2"."Id", "m2"."Name"
    FROM "Managers" AS "m2"
    WHERE "m2"."Name" = 'Cheng'
) AS "e0" ON "e1"."Name" = "e0"."Name"
ORDER BY "e1"."Name"
""");
    }

    public override async Task Final_GroupBy_over_Concat_with_collection_throws(bool async)
    {
        await base.Final_GroupBy_over_Concat_with_collection_throws(async);

        AssertSql();
    }

    #endregion

    #region 30233

    public override async Task Sum_over_property_with_value_converter_that_converts_nulls(bool async)
    {
        await base.Sum_over_property_with_value_converter_that_converts_nulls(async);

        AssertSql(
            """
SELECT "e"."Group" AS "Key", COALESCE(SUM("e"."LongValue"), 0) AS "SumLong", COALESCE(ef_sum("e"."DecimalValue"), '0.0') AS "SumDecimal"
FROM "Entity" AS "e"
GROUP BY "e"."Group"
ORDER BY "e"."Group"
""");
    }

    #endregion

    #region 29240

    public override async Task GroupBy_nullable_key_Select_First_ordered_by_date(bool async)
    {
        await base.GroupBy_nullable_key_Select_First_ordered_by_date(async);

        AssertSql(
            """
SELECT "c0"."Id", "c0"."CreationDateTime", "c0"."GroupId"
FROM (
    SELECT "c"."Id", "c"."CreationDateTime", "c"."GroupId", ROW_NUMBER() OVER(PARTITION BY "c"."GroupId" ORDER BY "c"."CreationDateTime" DESC) AS "row"
    FROM "Categories" AS "c"
) AS "c0"
WHERE "c0"."row" <= 1
""");
    }

    public override async Task GroupBy_nullable_key_Select_First_ordered_with_owned_types(bool async)
    {
        await base.GroupBy_nullable_key_Select_First_ordered_with_owned_types(async);

        AssertSql(
            """
SELECT "p0"."Id", "p0"."GroupId", "p0"."Rank", "p0"."c", "p0"."Details_Description"
FROM (
    SELECT "p"."Id", "p"."GroupId", "p"."Rank", "p"."Tags" AS "c", ROW_NUMBER() OVER(PARTITION BY "p"."GroupId" ORDER BY "p"."Rank" DESC) AS "row", "p"."Details_Description"
    FROM "Products" AS "p"
) AS "p0"
WHERE "p0"."row" <= 1
""");
    }

    public override async Task GroupBy_Select_First_ordered_with_owned_types_then_DefaultIfEmpty(bool async)
    {
        await base.GroupBy_Select_First_ordered_with_owned_types_then_DefaultIfEmpty(async);

        AssertSql(
            """
SELECT "p3"."Id", "p3"."GroupId", "p3"."Rank", "p3"."c", "p3"."Details_Description"
FROM (
    SELECT 1
) AS "e"
LEFT JOIN (
    SELECT "p"."GroupId"
    FROM "Products" AS "p"
    WHERE "p"."Rank" > 1
    GROUP BY "p"."GroupId"
) AS "p1" ON 1
LEFT JOIN (
    SELECT "p2"."Id", "p2"."GroupId", "p2"."Rank", "p2"."c" AS "c", "p2"."Details_Description"
    FROM (
        SELECT "p0"."Id", "p0"."GroupId", "p0"."Rank", "p0"."Tags" AS "c", "p0"."Details_Description", ROW_NUMBER() OVER(PARTITION BY "p0"."GroupId" ORDER BY "p0"."Rank" DESC) AS "row"
        FROM "Products" AS "p0"
        WHERE "p0"."Rank" > 1
    ) AS "p2"
    WHERE "p2"."row" <= 1
) AS "p3" ON "p1"."GroupId" = "p3"."GroupId" OR ("p1"."GroupId" IS NULL AND "p3"."GroupId" IS NULL)
""");
    }

    #endregion

    #region 39933

    public override async Task Members_of_single_result_subquery_element_are_read_from_one_row(bool async)
    {
        await base.Members_of_single_result_subquery_element_are_read_from_one_row(async);

        AssertSql(
            """
SELECT "r3"."Category"
FROM (
    SELECT "r"."Category"
    FROM "Rows" AS "r"
    GROUP BY "r"."Category"
) AS "r1"
LEFT JOIN (
    SELECT "r2"."Category", "r2"."First", "r2"."Second"
    FROM (
        SELECT "r0"."Category", "r0"."First", "r0"."Second", ROW_NUMBER() OVER(PARTITION BY "r0"."Category" ORDER BY "r0"."Category") AS "row"
        FROM "Rows" AS "r0"
        WHERE "r0"."Id" > 0
    ) AS "r2"
    WHERE "r2"."row" <= 1
) AS "r3" ON "r1"."Category" = "r3"."Category"
WHERE ("r3"."First" <> "r3"."Second" OR "r3"."First" IS NULL OR "r3"."Second" IS NULL) AND ("r3"."First" IS NOT NULL OR "r3"."Second" IS NOT NULL)
""",
            //
            """
SELECT "s0"."Id", "s0"."Category", "s0"."First", "s0"."ParentId", "s0"."Second", "s0"."Id0", "s0"."Discriminator"
FROM (
    SELECT "r"."Category"
    FROM "Rows" AS "r"
    GROUP BY "r"."Category"
) AS "r1"
LEFT JOIN (
    SELECT "s"."Id", "s"."Category", "s"."First", "s"."ParentId", "s"."Second", "s"."Id0", "s"."Discriminator"
    FROM (
        SELECT "r0"."Id", "r0"."Category", "r0"."First", "r0"."ParentId", "r0"."Second", "p"."Id" AS "Id0", "p"."Discriminator", ROW_NUMBER() OVER(PARTITION BY "r0"."Category" ORDER BY "r0"."Category") AS "row"
        FROM "Rows" AS "r0"
        LEFT JOIN "Parent" AS "p" ON "r0"."ParentId" = "p"."Id"
        WHERE "r0"."Id" > 0
    ) AS "s"
    WHERE "s"."row" <= 1
) AS "s0" ON "r1"."Category" = "s0"."Category"
WHERE "s0"."First" = "s0"."Second" OR ("s0"."First" IS NULL AND "s0"."Second" IS NULL)
""",
            //
            """
SELECT (
    SELECT COUNT(*)
    FROM (
        SELECT "r0"."Category"
        FROM "Rows" AS "r0"
        GROUP BY "r0"."Category"
    ) AS "r2"
    LEFT JOIN (
        SELECT "r3"."Category", "r3"."First", "r3"."Second"
        FROM (
            SELECT "r1"."Category", "r1"."First", "r1"."Second", ROW_NUMBER() OVER(PARTITION BY "r1"."Category" ORDER BY "r1"."Category") AS "row"
            FROM "Rows" AS "r1"
            WHERE "r1"."Id" > 0
        ) AS "r3"
        WHERE "r3"."row" <= 1
    ) AS "r4" ON "r2"."Category" = "r4"."Category"
    WHERE ("r4"."First" = "r4"."Second" OR ("r4"."First" IS NULL AND "r4"."Second" IS NULL)) AND "r4"."First" <= MAX("r"."First"))
FROM "Rows" AS "r"
GROUP BY "r"."Category"
""",
            //
            """
SELECT "r3"."First" AS "Outer", "s"."First" AS "Inner"
FROM (
    SELECT "r"."Category"
    FROM "Rows" AS "r"
    GROUP BY "r"."Category"
) AS "r1"
LEFT JOIN (
    SELECT "r2"."Category", "r2"."First", "r2"."Second"
    FROM (
        SELECT "r0"."Category", "r0"."First", "r0"."Second", ROW_NUMBER() OVER(PARTITION BY "r0"."Category" ORDER BY "r0"."Id") AS "row"
        FROM "Rows" AS "r0"
        WHERE "r0"."Id" > 0
    ) AS "r2"
    WHERE "r2"."row" <= 1
) AS "r3" ON "r1"."Category" = "r3"."Category"
INNER JOIN (
    SELECT "r8"."First", "r8"."Second"
    FROM (
        SELECT "r4"."Category"
        FROM "Rows" AS "r4"
        GROUP BY "r4"."Category"
    ) AS "r6"
    LEFT JOIN (
        SELECT "r7"."Category", "r7"."First", "r7"."Second"
        FROM (
            SELECT "r5"."Category", "r5"."First", "r5"."Second", ROW_NUMBER() OVER(PARTITION BY "r5"."Category" ORDER BY "r5"."Id" DESC) AS "row"
            FROM "Rows" AS "r5"
            WHERE "r5"."Id" > 0
        ) AS "r7"
        WHERE "r7"."row" <= 1
    ) AS "r8" ON "r6"."Category" = "r8"."Category"
) AS "s" ON ("r3"."First" = "s"."First" - 1 OR ("r3"."First" IS NULL AND "s"."First" IS NULL)) AND ("r3"."Second" = "s"."Second" - 1 OR ("r3"."Second" IS NULL AND "s"."Second" IS NULL))
""");
    }

    public override async Task Single_result_subquery_elements_read_next_to_other_client_projections(bool async)
    {
        await base.Single_result_subquery_elements_read_next_to_other_client_projections(async);

        AssertSql(
            """
@p='2'

SELECT "r2"."Category", "r4"."First" AS "Row", "r6"."First" AS "Last"
FROM (
    SELECT "r"."Category"
    FROM "Rows" AS "r"
    GROUP BY "r"."Category"
    ORDER BY "r"."Category"
    LIMIT max(@p, 0)
) AS "r2"
LEFT JOIN (
    SELECT "r3"."Id", "r3"."Category", "r3"."First", "r3"."Second"
    FROM (
        SELECT "r0"."Id", "r0"."Category", "r0"."First", "r0"."Second", ROW_NUMBER() OVER(PARTITION BY "r0"."Category" ORDER BY "r0"."Id") AS "row"
        FROM "Rows" AS "r0"
        WHERE "r0"."Category" = 1
    ) AS "r3"
    WHERE "r3"."row" <= 1
) AS "r4" ON "r2"."Category" = "r4"."Category"
LEFT JOIN (
    SELECT "r5"."Category", "r5"."First", "r5"."Second"
    FROM (
        SELECT "r1"."Category", "r1"."First", "r1"."Second", ROW_NUMBER() OVER(PARTITION BY "r1"."Category" ORDER BY "r1"."Id" DESC) AS "row"
        FROM "Rows" AS "r1"
        WHERE "r1"."Id" > 0
    ) AS "r5"
    WHERE "r5"."row" <= 1
) AS "r6" ON "r2"."Category" = "r6"."Category"
WHERE CASE
    WHEN (
        SELECT "r7"."First"
        FROM "Rows" AS "r7"
        WHERE "r7"."Category" < "r2"."Category"
        ORDER BY "r7"."Id"
        LIMIT 1) = 2 THEN 0
    ELSE 1
END AND ("r4"."Id" IS NULL OR "r4"."First" = "r4"."Second" OR ("r4"."First" IS NULL AND "r4"."Second" IS NULL)) AND "r6"."First" <= "r6"."Second"
ORDER BY "r2"."Category"
""",
            //
            """
SELECT "r5"."Category"
FROM (
    SELECT "r"."Category"
    FROM "Rows" AS "r"
    GROUP BY "r"."Category"
) AS "r5"
LEFT JOIN (
    SELECT "s"."Category", "s"."First", "s"."Second"
    FROM (
        SELECT "r4"."Category", "r4"."First", "r4"."Second", ROW_NUMBER() OVER(PARTITION BY "r4"."Category" ORDER BY "r4"."Id") AS "row"
        FROM (
            SELECT "r0"."Category"
            FROM "Rows" AS "r0"
            GROUP BY "r0"."Category"
        ) AS "r2"
        LEFT JOIN (
            SELECT "r3"."Id", "r3"."Category", "r3"."First", "r3"."Second"
            FROM (
                SELECT "r1"."Id", "r1"."Category", "r1"."First", "r1"."Second", ROW_NUMBER() OVER(PARTITION BY "r1"."Category" ORDER BY "r1"."Id") AS "row"
                FROM "Rows" AS "r1"
                WHERE "r1"."Id" > 0
            ) AS "r3"
            WHERE "r3"."row" <= 1
        ) AS "r4" ON "r2"."Category" = "r4"."Category"
        WHERE "r4"."First" = "r4"."Second" OR ("r4"."First" IS NULL AND "r4"."Second" IS NULL)
    ) AS "s"
    WHERE "s"."row" <= 1
) AS "s0" ON "r5"."Category" = "s0"."Category"
WHERE "s0"."First" = 1 AND "s0"."Second" = 1
""");
    }

    public override async Task Single_result_subquery_over_type_as_projection(bool async)
    {
        await base.Single_result_subquery_over_type_as_projection(async);

        AssertSql(
            """
SELECT "p2"."Id", "p2"."Discriminator", "p2"."c"
FROM "Rows" AS "r"
LEFT JOIN "Parent" AS "p" ON "r"."ParentId" = "p"."Id"
LEFT JOIN (
    SELECT "p1"."Id", "p1"."Discriminator", "p1"."c"
    FROM (
        SELECT "p0"."Id", "p0"."Discriminator", 1 AS "c", ROW_NUMBER() OVER(PARTITION BY "p0"."Id" ORDER BY "p0"."Id") AS "row"
        FROM "Parent" AS "p0"
    ) AS "p1"
    WHERE "p1"."row" <= 1
) AS "p2" ON "p"."Id" = "p2"."Id"
ORDER BY "r"."Id"
""",
            //
            """
SELECT "p2"."Id", "p2"."Discriminator", "p2"."c"
FROM "Rows" AS "r"
LEFT JOIN "Parent" AS "p" ON "r"."ParentId" = "p"."Id"
LEFT JOIN (
    SELECT "p1"."Id", "p1"."Discriminator", "p1"."c"
    FROM (
        SELECT "p0"."Id", "p0"."Discriminator", 1 AS "c", ROW_NUMBER() OVER(PARTITION BY "p0"."Id" ORDER BY "p0"."Id") AS "row"
        FROM "Parent" AS "p0"
    ) AS "p1"
    WHERE "p1"."row" <= 1
) AS "p2" ON "p"."Id" = "p2"."Id"
WHERE "r"."Category" = 1
ORDER BY "r"."Id"
""",
            //
            """
SELECT "p2"."Id", "p2"."Discriminator", "p2"."c"
FROM "Rows" AS "r"
LEFT JOIN "Parent" AS "p" ON "r"."ParentId" = "p"."Id"
LEFT JOIN (
    SELECT "p1"."Id", "p1"."Discriminator", "p1"."c"
    FROM (
        SELECT "p0"."Id", "p0"."Discriminator", 1 AS "c", ROW_NUMBER() OVER(PARTITION BY "p0"."Id" ORDER BY "p0"."Id") AS "row"
        FROM "Parent" AS "p0"
    ) AS "p1"
    WHERE "p1"."row" <= 1
) AS "p2" ON "p"."Id" = "p2"."Id"
ORDER BY "r"."Id"
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Members_of_single_result_subquery_element_are_read_from_one_row_with_volatile_ordering(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<Context39933>(seed: Seed39933);
        using var context = contextFactory.CreateDbContext();

        // An ordering that isn't stable across evaluations: it reverses after each scan of the two rows in category 1.
        var calls = 0;
        ((Microsoft.Data.Sqlite.SqliteConnection)context.Database.GetDbConnection()).CreateFunction<int, int>(
            "flip_order", id => id > 2 || calls++ / 2 % 2 == 0 ? id : -id);
        ClearLog();

        var elements = context.Rows
            .GroupBy(e => e.Category)
            .Select(g => g.OrderBy(e => Context39933.FlipOrder(e.Id)).First(e => e.Id > 0));

        var predicateQuery = elements
            .Where(e => e.First != e.Second)
            .Select(e => e.Category);

        Assert.Equal([2], await ToList(predicateQuery, async));

        calls = 0;
        var innerKeyQuery = context.Rows.Join(
            elements,
            outer => new { outer.First, outer.Second },
            inner => new { inner.First, inner.Second },
            (outer, inner) => outer.Category);

        Assert.Equal([1, 2], (await ToList(innerKeyQuery, async)).Order());

        calls = 0;
        var secondaryOrderingQuery = context.Rows
            .GroupBy(e => e.Category)
            .Select(g => new { Category = g.Key, Row = g.OrderBy(e => Context39933.FlipOrder(e.Id)).First(e => e.Id > 0) })
            .OrderBy(e => e.Category > 0)
            .ThenBy(e => Math.Abs(e.Row.First - e.Row.Second))
            .ThenByDescending(e => e.Category)
            .Select(e => e.Category);

        Assert.Equal([1, 2], await ToList(secondaryOrderingQuery, async));

        AssertSql(
            """
SELECT "r3"."Category"
FROM (
    SELECT "r"."Category"
    FROM "Rows" AS "r"
    GROUP BY "r"."Category"
) AS "r1"
LEFT JOIN (
    SELECT "r2"."Category", "r2"."First", "r2"."Second"
    FROM (
        SELECT "r0"."Category", "r0"."First", "r0"."Second", ROW_NUMBER() OVER(PARTITION BY "r0"."Category" ORDER BY "flip_order"("r0"."Id")) AS "row"
        FROM "Rows" AS "r0"
        WHERE "r0"."Id" > 0
    ) AS "r2"
    WHERE "r2"."row" <= 1
) AS "r3" ON "r1"."Category" = "r3"."Category"
WHERE ("r3"."First" <> "r3"."Second" OR "r3"."First" IS NULL OR "r3"."Second" IS NULL) AND ("r3"."First" IS NOT NULL OR "r3"."Second" IS NOT NULL)
""",
            //
            """
SELECT "r"."Category"
FROM "Rows" AS "r"
INNER JOIN (
    SELECT "r4"."First", "r4"."Second"
    FROM (
        SELECT "r0"."Category"
        FROM "Rows" AS "r0"
        GROUP BY "r0"."Category"
    ) AS "r2"
    LEFT JOIN (
        SELECT "r3"."Category", "r3"."First", "r3"."Second"
        FROM (
            SELECT "r1"."Category", "r1"."First", "r1"."Second", ROW_NUMBER() OVER(PARTITION BY "r1"."Category" ORDER BY "flip_order"("r1"."Id")) AS "row"
            FROM "Rows" AS "r1"
            WHERE "r1"."Id" > 0
        ) AS "r3"
        WHERE "r3"."row" <= 1
    ) AS "r4" ON "r2"."Category" = "r4"."Category"
) AS "s" ON "r"."First" = "s"."First" AND "r"."Second" = "s"."Second"
""",
            //
            """
SELECT "r1"."Category"
FROM (
    SELECT "r"."Category", "r"."Category" > 0 AS "c"
    FROM "Rows" AS "r"
    GROUP BY "r"."Category"
) AS "r1"
LEFT JOIN (
    SELECT "r2"."Category", "r2"."First", "r2"."Second"
    FROM (
        SELECT "r0"."Category", "r0"."First", "r0"."Second", ROW_NUMBER() OVER(PARTITION BY "r0"."Category" ORDER BY "flip_order"("r0"."Id")) AS "row"
        FROM "Rows" AS "r0"
        WHERE "r0"."Id" > 0
    ) AS "r2"
    WHERE "r2"."row" <= 1
) AS "r3" ON "r1"."Category" = "r3"."Category"
ORDER BY "r1"."c", abs("r3"."First" - "r3"."Second"), "r1"."Category" DESC
""");
    }

    #endregion
}
