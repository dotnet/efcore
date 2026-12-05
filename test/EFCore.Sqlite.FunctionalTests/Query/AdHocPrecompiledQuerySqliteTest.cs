// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.Data.Sqlite;

namespace Microsoft.EntityFrameworkCore.Query;

public class AdHocPrecompiledQuerySqliteTest(NonSharedFixture fixture, ITestOutputHelper testOutputHelper)
    : AdHocPrecompiledQueryRelationalTestBase(fixture, testOutputHelper)
{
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
}
