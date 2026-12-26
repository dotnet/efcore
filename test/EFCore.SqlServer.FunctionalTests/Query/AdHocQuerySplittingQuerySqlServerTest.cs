// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.SqlServer.Infrastructure.Internal;

namespace Microsoft.EntityFrameworkCore.Query;

public class AdHocQuerySplittingQuerySqlServerTest(NonSharedFixture fixture) : AdHocQuerySplittingQueryTestBase(fixture)
{
    protected override ITestStoreFactory NonSharedTestStoreFactory
        => SqlServerTestStoreFactory.Instance;

    private static readonly FieldInfo _querySplittingBehaviorFieldInfo =
        typeof(RelationalOptionsExtension).GetField("_querySplittingBehavior", BindingFlags.NonPublic | BindingFlags.Instance)!;

    protected override DbContextOptionsBuilder SetQuerySplittingBehavior(
        DbContextOptionsBuilder optionsBuilder,
        QuerySplittingBehavior splittingBehavior)
    {
        new SqlServerDbContextOptionsBuilder(optionsBuilder).UseQuerySplittingBehavior(splittingBehavior);

        return optionsBuilder;
    }

    protected override DbContextOptionsBuilder ClearQuerySplittingBehavior(DbContextOptionsBuilder optionsBuilder)
    {
        var extension = optionsBuilder.Options.FindExtension<SqlServerOptionsExtension>();
        if (extension == null)
        {
            extension = new SqlServerOptionsExtension();
        }
        else
        {
            _querySplittingBehaviorFieldInfo.SetValue(extension, null);
        }

        ((IDbContextOptionsBuilderInfrastructure)optionsBuilder).AddOrUpdateExtension(extension);

        return optionsBuilder;
    }

    protected override TestStore CreateTestStore25225()
    {
        var testStore = SqlServerTestStore.Create(NonSharedStoreName, multipleActiveResultSets: true);
        testStore.UseConnectionString = true;
        return testStore;
    }

    public override async Task Can_configure_SingleQuery_at_context_level()
    {
        await base.Can_configure_SingleQuery_at_context_level();

        AssertSql(
            """
SELECT [p].[Id], [c].[Id], [c].[ParentId]
FROM [Parents] AS [p]
LEFT JOIN [Child] AS [c] ON [p].[Id] = [c].[ParentId]
ORDER BY [p].[Id]
""",
            //
            """
SELECT [p].[Id]
FROM [Parents] AS [p]
ORDER BY [p].[Id]
""",
            //
            """
SELECT [c].[Id], [c].[ParentId], [p].[Id]
FROM [Parents] AS [p]
INNER JOIN [Child] AS [c] ON [p].[Id] = [c].[ParentId]
ORDER BY [p].[Id]
""",
            //
            """
SELECT [p].[Id], [c].[Id], [c].[ParentId], [a].[Id], [a].[ParentId]
FROM [Parents] AS [p]
LEFT JOIN [Child] AS [c] ON [p].[Id] = [c].[ParentId]
LEFT JOIN [AnotherChild] AS [a] ON [p].[Id] = [a].[ParentId]
ORDER BY [p].[Id], [c].[Id]
""");
    }

    public override async Task Can_configure_SplitQuery_at_context_level()
    {
        await base.Can_configure_SplitQuery_at_context_level();

        AssertSql(
            """
SELECT [p].[Id]
FROM [Parents] AS [p]
ORDER BY [p].[Id]
""",
            //
            """
SELECT [c].[Id], [c].[ParentId], [p].[Id]
FROM [Parents] AS [p]
INNER JOIN [Child] AS [c] ON [p].[Id] = [c].[ParentId]
ORDER BY [p].[Id]
""",
            //
            """
SELECT [p].[Id], [c].[Id], [c].[ParentId]
FROM [Parents] AS [p]
LEFT JOIN [Child] AS [c] ON [p].[Id] = [c].[ParentId]
ORDER BY [p].[Id]
""",
            //
            """
SELECT [p].[Id]
FROM [Parents] AS [p]
ORDER BY [p].[Id]
""",
            //
            """
SELECT [c].[Id], [c].[ParentId], [p].[Id]
FROM [Parents] AS [p]
INNER JOIN [Child] AS [c] ON [p].[Id] = [c].[ParentId]
ORDER BY [p].[Id]
""",
            //
            """
SELECT [a].[Id], [a].[ParentId], [p].[Id]
FROM [Parents] AS [p]
INNER JOIN [AnotherChild] AS [a] ON [p].[Id] = [a].[ParentId]
ORDER BY [p].[Id]
""");
    }

    public override async Task Unconfigured_query_splitting_behavior_throws_a_warning()
    {
        await base.Unconfigured_query_splitting_behavior_throws_a_warning();

        AssertSql(
            """
SELECT [p].[Id]
FROM [Parents] AS [p]
ORDER BY [p].[Id]
""",
            //
            """
SELECT [c].[Id], [c].[ParentId], [p].[Id]
FROM [Parents] AS [p]
INNER JOIN [Child] AS [c] ON [p].[Id] = [c].[ParentId]
ORDER BY [p].[Id]
""",
            //
            """
SELECT [a].[Id], [a].[ParentId], [p].[Id]
FROM [Parents] AS [p]
INNER JOIN [AnotherChild] AS [a] ON [p].[Id] = [a].[ParentId]
ORDER BY [p].[Id]
""");
    }

    public override async Task Using_AsSingleQuery_without_context_configuration_does_not_throw_warning()
    {
        await base.Using_AsSingleQuery_without_context_configuration_does_not_throw_warning();

        AssertSql(
            """
SELECT [p].[Id], [c].[Id], [c].[ParentId], [a].[Id], [a].[ParentId]
FROM [Parents] AS [p]
LEFT JOIN [Child] AS [c] ON [p].[Id] = [c].[ParentId]
LEFT JOIN [AnotherChild] AS [a] ON [p].[Id] = [a].[ParentId]
ORDER BY [p].[Id], [c].[Id]
""");
    }

    public override async Task SplitQuery_disposes_inner_data_readers()
    {
        await base.SplitQuery_disposes_inner_data_readers();

        AssertSql(
            """
SELECT [p].[Id]
FROM [Parents] AS [p]
ORDER BY [p].[Id]
""",
            //
            """
SELECT [c].[Id], [c].[ParentId], [p].[Id]
FROM [Parents] AS [p]
INNER JOIN [Child] AS [c] ON [p].[Id] = [c].[ParentId]
ORDER BY [p].[Id]
""",
            //
            """
SELECT [a].[Id], [a].[ParentId], [p].[Id]
FROM [Parents] AS [p]
INNER JOIN [AnotherChild] AS [a] ON [p].[Id] = [a].[ParentId]
ORDER BY [p].[Id]
""",
            //
            """
SELECT [p].[Id]
FROM [Parents] AS [p]
ORDER BY [p].[Id]
""",
            //
            """
SELECT [c].[Id], [c].[ParentId], [p].[Id]
FROM [Parents] AS [p]
INNER JOIN [Child] AS [c] ON [p].[Id] = [c].[ParentId]
ORDER BY [p].[Id]
""",
            //
            """
SELECT [a].[Id], [a].[ParentId], [p].[Id]
FROM [Parents] AS [p]
INNER JOIN [AnotherChild] AS [a] ON [p].[Id] = [a].[ParentId]
ORDER BY [p].[Id]
""",
            //
            """
SELECT TOP(2) [p].[Id]
FROM [Parents] AS [p]
ORDER BY [p].[Id]
""",
            //
            """
SELECT [c].[Id], [c].[ParentId], [p0].[Id]
FROM (
    SELECT TOP(1) [p].[Id]
    FROM [Parents] AS [p]
    ORDER BY [p].[Id]
) AS [p0]
INNER JOIN [Child] AS [c] ON [p0].[Id] = [c].[ParentId]
ORDER BY [p0].[Id]
""",
            //
            """
SELECT [a].[Id], [a].[ParentId], [p1].[Id]
FROM (
    SELECT TOP(1) [p].[Id]
    FROM [Parents] AS [p]
    ORDER BY [p].[Id]
) AS [p1]
INNER JOIN [AnotherChild] AS [a] ON [p1].[Id] = [a].[ParentId]
ORDER BY [p1].[Id]
""",
            //
            """
SELECT TOP(2) [p].[Id]
FROM [Parents] AS [p]
ORDER BY [p].[Id]
""",
            //
            """
SELECT [c].[Id], [c].[ParentId], [p0].[Id]
FROM (
    SELECT TOP(1) [p].[Id]
    FROM [Parents] AS [p]
    ORDER BY [p].[Id]
) AS [p0]
INNER JOIN [Child] AS [c] ON [p0].[Id] = [c].[ParentId]
ORDER BY [p0].[Id]
""",
            //
            """
SELECT [a].[Id], [a].[ParentId], [p1].[Id]
FROM (
    SELECT TOP(1) [p].[Id]
    FROM [Parents] AS [p]
    ORDER BY [p].[Id]
) AS [p1]
INNER JOIN [AnotherChild] AS [a] ON [p1].[Id] = [a].[ParentId]
ORDER BY [p1].[Id]
""");
    }

    [Fact]
    public virtual async Task Using_AsSplitQuery_without_multiple_active_result_sets_works()
    {
        var contextFactory = await InitializeNonSharedTest<Context21355>(
            seed: c => c.SeedAsync(),
            createTestStore: () => SqlServerTestStore.Create(NonSharedStoreName, multipleActiveResultSets: false));

        using var context = contextFactory.CreateDbContext();
        context.Parents.Include(p => p.Children1).Include(p => p.Children2).AsSplitQuery().ToList();

        AssertSql(
            """
SELECT [p].[Id]
FROM [Parents] AS [p]
ORDER BY [p].[Id]
""",
            //
            """
SELECT [c].[Id], [c].[ParentId], [p].[Id]
FROM [Parents] AS [p]
INNER JOIN [Child] AS [c] ON [p].[Id] = [c].[ParentId]
ORDER BY [p].[Id]
""",
            //
            """
SELECT [a].[Id], [a].[ParentId], [p].[Id]
FROM [Parents] AS [p]
INNER JOIN [AnotherChild] AS [a] ON [p].[Id] = [a].[ParentId]
ORDER BY [p].[Id]
""");
    }

    public override async Task Split_query_paging_with_non_unique_ordering_and_reference_navigation_in_projection(bool async)
    {
        await base.Split_query_paging_with_non_unique_ordering_and_reference_navigation_in_projection(async);

        AssertSql(
            """
@p='1'
@p1='2'

SELECT [p0].[Id], [p0].[Name], [l].[Name]
FROM (
    SELECT [p].[Id], [p].[LocationId], [p].[Name]
    FROM [Parents] AS [p]
    ORDER BY [p].[Name], [p].[Id]
    OFFSET @p ROWS FETCH NEXT @p1 ROWS ONLY
) AS [p0]
INNER JOIN [Location39206] AS [l] ON [p0].[LocationId] = [l].[Id]
ORDER BY [p0].[Name], [p0].[Id]
""",
            //
            """
@p='1'
@p1='2'

SELECT [c1].[Id], [p0].[Id]
FROM (
    SELECT [p].[Id], [p].[Name]
    FROM [Parents] AS [p]
    ORDER BY [p].[Name], [p].[Id]
    OFFSET @p ROWS FETCH NEXT @p1 ROWS ONLY
) AS [p0]
INNER JOIN [Child39206] AS [c1] ON [p0].[Id] = [c1].[Parent39206Id]
ORDER BY [p0].[Name], [p0].[Id]
""");
    }

    public override async Task Split_query_paging_with_non_unique_ordering_and_reference_include(bool async)
    {
        await base.Split_query_paging_with_non_unique_ordering_and_reference_include(async);

        AssertSql(
            """
@p='1'
@p1='2'

SELECT [p0].[Id], [p0].[LocationId], [p0].[Name], [l].[Id], [l].[Name]
FROM (
    SELECT [p].[Id], [p].[LocationId], [p].[Name]
    FROM [Parents] AS [p]
    ORDER BY [p].[Name], [p].[Id]
    OFFSET @p ROWS FETCH NEXT @p1 ROWS ONLY
) AS [p0]
INNER JOIN [Location39206] AS [l] ON [p0].[LocationId] = [l].[Id]
ORDER BY [p0].[Name], [p0].[Id]
""",
            //
            """
@p='1'
@p1='2'

SELECT [c].[Id], [c].[Parent39206Id], [p0].[Id]
FROM (
    SELECT [p].[Id], [p].[Name]
    FROM [Parents] AS [p]
    ORDER BY [p].[Name], [p].[Id]
    OFFSET @p ROWS FETCH NEXT @p1 ROWS ONLY
) AS [p0]
INNER JOIN [Child39206] AS [c] ON [p0].[Id] = [c].[Parent39206Id]
ORDER BY [p0].[Name], [p0].[Id]
""");
    }

    public override async Task Split_query_paging_with_non_unique_ordering_and_distinct_before_reference_and_collection_includes(bool async)
    {
        await base.Split_query_paging_with_non_unique_ordering_and_distinct_before_reference_and_collection_includes(async);

        AssertSql(
            """
@p='1'
@p1='2'

SELECT [p1].[Id], [p1].[LocationId], [p1].[Name], [l].[Id], [l].[Name]
FROM (
    SELECT DISTINCT [p0].[Id], [p0].[LocationId], [p0].[Name]
    FROM (
        SELECT [p].[Id], [p].[LocationId], [p].[Name]
        FROM [Parents] AS [p]
        ORDER BY [p].[Name]
        OFFSET @p ROWS FETCH NEXT @p1 ROWS ONLY
    ) AS [p0]
) AS [p1]
INNER JOIN [Location39206] AS [l] ON [p1].[LocationId] = [l].[Id]
ORDER BY [p1].[Id]
""",
            //
            """
@p='1'
@p1='2'

SELECT [c].[Id], [c].[Parent39206Id], [p1].[Id]
FROM (
    SELECT DISTINCT [p0].[Id], [p0].[LocationId], [p0].[Name]
    FROM (
        SELECT [p].[Id], [p].[LocationId], [p].[Name]
        FROM [Parents] AS [p]
        ORDER BY [p].[Name]
        OFFSET @p ROWS FETCH NEXT @p1 ROWS ONLY
    ) AS [p0]
) AS [p1]
INNER JOIN [Child39206] AS [c] ON [p1].[Id] = [c].[Parent39206Id]
ORDER BY [p1].[Id]
""");
    }

    public override async Task NoTracking_split_query_creates_only_required_instances(bool async)
    {
        await base.NoTracking_split_query_creates_only_required_instances(async);

        AssertSql(
            """
SELECT TOP(1) [t].[Id], [t].[Value]
FROM [Tests] AS [t]
ORDER BY [t].[Id]
""");
    }

    public override async Task NoTrackingWithIdentityResolution_split_query_basic(bool async)
    {
        await base.NoTrackingWithIdentityResolution_split_query_basic(async);

        AssertSql(
            """
SELECT [t].[Id]
FROM [Tests] AS [t]
ORDER BY [t].[Id]
""");
    }

    public override async Task NoTrackingWithIdentityResolution_split_query_complex(bool async)
    {
        await base.NoTrackingWithIdentityResolution_split_query_complex(async);

        AssertSql(
            """
SELECT [t].[Id]
FROM [Tests] AS [t]
ORDER BY [t].[Id]
""");
    }

    public override async Task Can_query_with_nav_collection_in_projection_with_split_query_in_parallel_async()
    {
        await base.Can_query_with_nav_collection_in_projection_with_split_query_in_parallel_async();

        Assert.Equal(400, TestSqlLoggerFactory.SqlStatements.Count);

        AssertContainsSql(
            """
@parentId='e79c82f4-3ae7-4c65-85db-04e08cba6fa7'

SELECT TOP(2) [p].[Id]
FROM [Parents] AS [p]
WHERE [p].[Id] = @parentId
ORDER BY [p].[Id]
""",
            //
            """
@parentId='d6457b52-690a-419e-8982-a1a8551b4572'

SELECT TOP(2) [p].[Id]
FROM [Parents] AS [p]
WHERE [p].[Id] = @parentId
ORDER BY [p].[Id]
""",
            //
            """
@parentId='e79c82f4-3ae7-4c65-85db-04e08cba6fa7'

SELECT [c2].[Id], [c2].[ParentId], [p0].[Id]
FROM (
    SELECT TOP(1) [p].[Id]
    FROM [Parents] AS [p]
    WHERE [p].[Id] = @parentId
    ORDER BY [p].[Id]
) AS [p0]
INNER JOIN [Collection] AS [c2] ON [p0].[Id] = [c2].[ParentId]
ORDER BY [p0].[Id]
""",
            //
            """
@parentId='d6457b52-690a-419e-8982-a1a8551b4572'

SELECT [c2].[Id], [c2].[ParentId], [p0].[Id]
FROM (
    SELECT TOP(1) [p].[Id]
    FROM [Parents] AS [p]
    WHERE [p].[Id] = @parentId
    ORDER BY [p].[Id]
) AS [p0]
INNER JOIN [Collection] AS [c2] ON [p0].[Id] = [c2].[ParentId]
ORDER BY [p0].[Id]
""");
    }

    public override async Task Can_query_with_nav_collection_in_projection_with_split_query_in_parallel_sync()
    {
        await base.Can_query_with_nav_collection_in_projection_with_split_query_in_parallel_sync();

        Assert.Equal(40, TestSqlLoggerFactory.SqlStatements.Count);

        AssertContainsSql(
            """
@parentId='e79c82f4-3ae7-4c65-85db-04e08cba6fa7'

SELECT TOP(2) [p].[Id]
FROM [Parents] AS [p]
WHERE [p].[Id] = @parentId
ORDER BY [p].[Id]
""",
            //
            """
@parentId='d6457b52-690a-419e-8982-a1a8551b4572'

SELECT TOP(2) [p].[Id]
FROM [Parents] AS [p]
WHERE [p].[Id] = @parentId
ORDER BY [p].[Id]
""",
            //
            """
@parentId='e79c82f4-3ae7-4c65-85db-04e08cba6fa7'

SELECT [c2].[Id], [c2].[ParentId], [p0].[Id]
FROM (
    SELECT TOP(1) [p].[Id]
    FROM [Parents] AS [p]
    WHERE [p].[Id] = @parentId
    ORDER BY [p].[Id]
) AS [p0]
INNER JOIN [Collection] AS [c2] ON [p0].[Id] = [c2].[ParentId]
ORDER BY [p0].[Id]
""",
            //
            """
@parentId='d6457b52-690a-419e-8982-a1a8551b4572'

SELECT [c2].[Id], [c2].[ParentId], [p0].[Id]
FROM (
    SELECT TOP(1) [p].[Id]
    FROM [Parents] AS [p]
    WHERE [p].[Id] = @parentId
    ORDER BY [p].[Id]
) AS [p0]
INNER JOIN [Collection] AS [c2] ON [p0].[Id] = [c2].[ParentId]
ORDER BY [p0].[Id]
""");
    }

    private void AssertContainsSql(params string[] expected)
        => TestSqlLoggerFactory.AssertBaseline(expected, assertOrder: false);

    // The two split-include concurrency regression tests interleave concurrent writes (on a separate context that shares this
    // fixture's SQL logger) with the split query, so the captured SQL is not deterministic. They assert behavior in the base
    // class and are overridden here without a SQL baseline.
    public override Task Split_include_collection_throws_for_orphan_child_rows_after_concurrent_insert(bool async)
        => base.Split_include_collection_throws_for_orphan_child_rows_after_concurrent_insert(async);

    public override Task Split_include_collection_not_dropped_when_other_parent_made_childless_concurrently(bool async)
        => base.Split_include_collection_not_dropped_when_other_parent_made_childless_concurrently(async);

    public override async Task Split_query_with_inline_collection_Max_over_related_columns(bool async)
    {
        await base.Split_query_with_inline_collection_Max_over_related_columns(async);

        AssertSql(
            """
@p='0'
@p1='50'

SELECT [p0].[Id], (
    SELECT MAX([v].[Value])
    FROM (VALUES ([p0].[ModifiedAt]), ([a].[ModifiedAt]), ((
        SELECT MAX([c].[ModifiedAt])
        FROM [Child38700] AS [c]
        WHERE [p0].[Id] = [c].[Parent38700Id]))) AS [v]([Value]))
FROM (
    SELECT [p].[Id], [p].[AddressId], [p].[ModifiedAt]
    FROM [Parents] AS [p]
    ORDER BY [p].[Id]
    OFFSET @p ROWS FETCH NEXT @p1 ROWS ONLY
) AS [p0]
LEFT JOIN [Address38700] AS [a] ON [p0].[AddressId] = [a].[Id]
ORDER BY [p0].[Id]
""",
            //
            """
@p='0'
@p1='50'

SELECT [c1].[Id], [p0].[Id]
FROM (
    SELECT [p].[Id]
    FROM [Parents] AS [p]
    ORDER BY [p].[Id]
    OFFSET @p ROWS FETCH NEXT @p1 ROWS ONLY
) AS [p0]
INNER JOIN [Child38700] AS [c1] ON [p0].[Id] = [c1].[Parent38700Id]
ORDER BY [p0].[Id]
""");
    }

    // Force the VALUES + MAX translation (no GREATEST) used when SQL Server compat is below 160 —
    // this is the path that manifested #38700 with split-query pagination.
    protected override void Configure38700(DbContextOptionsBuilder optionsBuilder)
    {
        base.Configure38700(optionsBuilder);
        optionsBuilder.UseSqlServerCompatibilityLevel(150);
    }

    public override async Task To_one_join_with_keyless_inner_preserves_outer_collection_identifiers(bool async, bool splitQuery)
    {
        await base.To_one_join_with_keyless_inner_preserves_outer_collection_identifiers(async, splitQuery);

        if (splitQuery)
        {
            AssertSql(
                """
SELECT TOP(2) [o].[Id]
FROM [Orders] AS [o]
ORDER BY [o].[Id]
""",
                //
                """
SELECT [o2].[LineNo], [u9].[Kind], [u9].[c], [o3].[Id]
FROM (
    SELECT TOP(1) [o].[Id]
    FROM [Orders] AS [o]
    ORDER BY [o].[Id]
) AS [o3]
INNER JOIN [OrderLine] AS [o2] ON [o3].[Id] = [o2].[OrderId]
LEFT JOIN (
    SELECT [u8].[Kind], [u8].[c], [u8].[OrderId], [u8].[LineNo]
    FROM (
        SELECT [u7].[Kind], 1 AS [c], [u7].[OrderId], [u7].[LineNo], ROW_NUMBER() OVER(PARTITION BY [u7].[OrderId], [u7].[LineNo] ORDER BY (SELECT 1)) AS [row]
        FROM (
            SELECT [t15].[OrderId], [t15].[LineNo], [t15].[Kind]
            FROM [TaxesA] AS [t15]
            UNION ALL
            SELECT [t16].[OrderId], [t16].[LineNo], [t16].[Kind]
            FROM [TaxesB] AS [t16]
        ) AS [u7]
    ) AS [u8]
    WHERE [u8].[row] <= 1
) AS [u9] ON [o2].[OrderId] = [u9].[OrderId] AND [o2].[LineNo] = [u9].[LineNo]
ORDER BY [o3].[Id]
""");
        }
        else
        {
            AssertSql(
                """
SELECT [o1].[Id], [s].[LineNo], [s].[Kind], [s].[c], [s].[OrderId]
FROM (
    SELECT TOP(2) [o].[Id]
    FROM [Orders] AS [o]
) AS [o1]
LEFT JOIN (
    SELECT [o0].[LineNo], [u1].[Kind], [u1].[c], [o0].[OrderId]
    FROM [OrderLine] AS [o0]
    LEFT JOIN (
        SELECT [u0].[Kind], [u0].[c], [u0].[OrderId], [u0].[LineNo]
        FROM (
            SELECT [u].[Kind], 1 AS [c], [u].[OrderId], [u].[LineNo], ROW_NUMBER() OVER(PARTITION BY [u].[OrderId], [u].[LineNo] ORDER BY (SELECT 1)) AS [row]
            FROM (
                SELECT [t].[OrderId], [t].[LineNo], [t].[Kind]
                FROM [TaxesA] AS [t]
                UNION ALL
                SELECT [t0].[OrderId], [t0].[LineNo], [t0].[Kind]
                FROM [TaxesB] AS [t0]
            ) AS [u]
        ) AS [u0]
        WHERE [u0].[row] <= 1
    ) AS [u1] ON [o0].[OrderId] = [u1].[OrderId] AND [o0].[LineNo] = [u1].[LineNo]
) AS [s] ON [o1].[Id] = [s].[OrderId]
ORDER BY [o1].[Id], [s].[OrderId], [s].[LineNo]
""");
        }
    }

    [Fact]
    public virtual void Check_all_tests_overridden()
        => TestHelpers.AssertAllMethodsOverridden(GetType());
}
