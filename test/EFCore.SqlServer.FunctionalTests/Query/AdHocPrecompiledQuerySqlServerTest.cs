// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Xunit.Sdk;

namespace Microsoft.EntityFrameworkCore.Query;

public class AdHocPrecompiledQuerySqlServerTest(NonSharedFixture fixture, ITestOutputHelper testOutputHelper)
    : AdHocPrecompiledQueryRelationalTestBase(fixture, testOutputHelper)
{
    public override async Task Query_filter_parameter_name_collision(bool async)
    {
        await base.Query_filter_parameter_name_collision(async);

        AssertSql(
            """
@ef_filter__Tenant1='1'
@ef_filter__Tenant='2'

SELECT TOP(2) [i].[Id]
FROM [Items] AS [i]
WHERE [i].[Tenant] = @ef_filter__Tenant1 AND [i].[Tenant] <> @ef_filter__Tenant
""",
            //
            """
@ef_filter__Tenant1='2'
@ef_filter__Tenant='1'

SELECT TOP(2) [i].[Id]
FROM [Items] AS [i]
WHERE [i].[Tenant] = @ef_filter__Tenant1 AND [i].[Tenant] <> @ef_filter__Tenant
""");
    }

    public override async Task Model_JSON_reader_is_not_used_for_native_collection_transport(bool async)
    {
        await base.Model_JSON_reader_is_not_used_for_native_collection_transport(async);
        AssertSql(
            """
@dates='["2026-01-01T00:00:00.1230000Z"]' (Nullable = false) (Size = 4000)

SELECT TOP(2) [i].[Id]
FROM [Items] AS [i]
WHERE [i].[NativeTimestamp] IN (
    SELECT [d].[value]
    FROM OPENJSON(@dates) WITH ([value] datetime2 '$') AS [d]
)
""");
    }

    public override async Task Captured_JSON_setters_use_model_reader(bool async)
    {
        await base.Captured_JSON_setters_use_model_reader(async);
        AssertSql(
            """
@number='43' (Nullable = true)
@convertedNumber='70' (Nullable = true)
@text='a'b' (Size = 4000)
@timestamp='2026-01-01T00:00:00.123Z' (Size = 4000)

SET NOCOUNT OFF;
UPDATE [i]
SET [i].[Data] = JSON_MODIFY(JSON_MODIFY(JSON_MODIFY(JSON_MODIFY([i].[Data], '$.Number', @number), '$.ConvertedNumber', @convertedNumber), '$.Text', @text), '$.Timestamp', @timestamp)
FROM [Items] AS [i]
""",
            //
            """
@timestamp='2026-01-01T00:00:00.1230000Z'

SELECT TOP(2) [i].[Id], [i].[NativeTimestamp], [i].[Data]
FROM [Items] AS [i]
WHERE CAST(JSON_VALUE([i].[Data], '$.Timestamp') AS datetime2) = @timestamp
""");
    }

    public override async Task JSON_complex_collection_set_to_captured_value_and_contains_captured_element(bool async)
    {
        await base.JSON_complex_collection_set_to_captured_value_and_contains_captured_element(async);
        AssertSql(
            """
@items='[{"Number":1,"Details":{"City":"Calliaqua"}},{"Number":3,"Details":null}]' (Size = 4000)

SET NOCOUNT OFF;
UPDATE [r]
SET [r].[Items] = @items
FROM [Roots] AS [r]
WHERE [r].[Id] = 3
""",
            //
            """
@entity_equality_item_Number='1' (Nullable = true)
@entity_equality_item_Details='{"City":"Kingstown"}' (Size = 4000)

SELECT TOP(2) [r].[Id]
FROM [Roots] AS [r]
WHERE EXISTS (
    SELECT 1
    FROM OPENJSON([r].[Items], '$') WITH (
        [Number] int '$.Number',
        [Details] nvarchar(max) '$.Details' AS JSON
    ) AS [i]
    WHERE [i].[Number] = @entity_equality_item_Number AND [i].[Details] = @entity_equality_item_Details)
""",
            //
            """
@entity_equality_item_Number='1' (Nullable = true)

SELECT TOP(2) [r].[Id]
FROM [Roots] AS [r]
WHERE EXISTS (
    SELECT 1
    FROM OPENJSON([r].[Items], '$') WITH (
        [Number] int '$.Number',
        [Details] nvarchar(max) '$.Details' AS JSON
    ) AS [i]
    WHERE [i].[Number] = @entity_equality_item_Number AND [i].[Details] IS NULL)
""",
            //
            """
@entity_equality_item_Number='1' (Nullable = true)
@entity_equality_item_Details='{"City":"Calliaqua"}' (Size = 4000)

SELECT TOP(2) [r].[Id]
FROM [Roots] AS [r]
WHERE EXISTS (
    SELECT 1
    FROM OPENJSON([r].[Items], '$') WITH (
        [Number] int '$.Number',
        [Details] nvarchar(max) '$.Details' AS JSON
    ) AS [i]
    WHERE [i].[Number] = @entity_equality_item_Number AND [i].[Details] = @entity_equality_item_Details)
""");
    }

    public override async Task JSON_complex_property_compared_and_set_to_captured_value(bool async)
    {
        await base.JSON_complex_property_compared_and_set_to_captured_value(async);
        AssertSql(
            """
@entity_equality_details='{"City":"Kingstown","Street":"1 Bay Street"}' (Size = 4000)

SELECT TOP(2) [c].[Id]
FROM [Customers] AS [c]
WHERE [c].[Billing] = @entity_equality_details
""",
            //
            """
@details='{"City":"Kingstown","Street":"1 Bay Street"}' (Size = 4000)

SET NOCOUNT OFF;
UPDATE [c]
SET [c].[Billing] = @details
FROM [Customers] AS [c]
WHERE [c].[Id] = 2
""",
            //
            """
SELECT TOP(2) [c].[Id], [c].[Billing]
FROM [Customers] AS [c]
WHERE [c].[Id] = 2
""");
    }

    public override async Task ExecuteUpdate_table_split_complex_property_to_captured_value(bool async)
    {
        await base.ExecuteUpdate_table_split_complex_property_to_captured_value(async);
        AssertSql(
            """
@complex_type_details_Recipient='Updated' (Size = 4000)
@complex_type_details_Address_City='Perth' (Size = 4000)
@complex_type_details_Address_Street='3 Main Road' (Size = 4000)
@complex_type_details_Address_District_State='West' (Size = 4000)
@complex_type_details_Address_Region_State='WA' (Size = 4000)

SET NOCOUNT OFF;
UPDATE [c]
SET [c].[Billing_Recipient] = @complex_type_details_Recipient,
    [c].[Billing_Address_City] = @complex_type_details_Address_City,
    [c].[Billing_Address_Street] = @complex_type_details_Address_Street,
    [c].[Billing_Address_District_State] = @complex_type_details_Address_District_State,
    [c].[Billing_Address_Region_State] = @complex_type_details_Address_Region_State
FROM [Customers] AS [c]
WHERE [c].[Id] = 2
""",
            //
            """
SELECT [c].[Id], [c].[Billing_Recipient], [c].[Billing_Address_City], [c].[Billing_Address_Street], [c].[Billing_Address_District_State], [c].[Billing_Address_Region_State]
FROM [Customers] AS [c]
ORDER BY [c].[Id]
""");
    }

    public override async Task JSON_complex_properties_with_different_json_property_names_compared_and_set_to_same_captured_value(bool async)
    {
        await base.JSON_complex_properties_with_different_json_property_names_compared_and_set_to_same_captured_value(async);
        AssertSql(
            """
@entity_equality_details='{"billingCity":"Kingstown"}' (Size = 4000)
@entity_equality_details1='{"shippingCity":"Kingstown"}' (Size = 4000)

SELECT TOP(2) [c].[Id]
FROM [Customers] AS [c]
WHERE [c].[Billing] = @entity_equality_details AND [c].[Shipping] = @entity_equality_details1
""",
            //
            """
@details='{"billingCity":"Kingstown"}' (Size = 4000)
@details0='{"shippingCity":"Kingstown"}' (Size = 4000)

SET NOCOUNT OFF;
UPDATE [c]
SET [c].[Billing] = @details,
    [c].[Shipping] = @details0
FROM [Customers] AS [c]
WHERE [c].[Id] = 2
""",
            //
            """
SELECT TOP(2) [c].[Id], [c].[Billing], [c].[Shipping]
FROM [Customers] AS [c]
WHERE [c].[Id] = 2
""");
    }

    public override async Task ExecuteUpdate_table_split_complex_property_with_flattened_name_collision_to_captured_value(bool async)
    {
        await base.ExecuteUpdate_table_split_complex_property_with_flattened_name_collision_to_captured_value(async);
        AssertSql(
            """
@complex_type_details_Address_Region_Name='Charlotte' (Size = 4000)
@complex_type_details_Address_City='Calliaqua' (Size = 4000)
@complex_type_details_Address_Region_Name1='Saint George' (Size = 4000)

SET NOCOUNT OFF;
UPDATE [c]
SET [c].[ReportedRegion] = @complex_type_details_Address_Region_Name,
    [c].[Billing_Address_City] = @complex_type_details_Address_City,
    [c].[ActualRegion] = @complex_type_details_Address_Region_Name1
FROM [Customers] AS [c]
""",
            //
            """
SELECT TOP(2) [c].[Id], [c].[ReportedRegion], [c].[Billing_Address_City], [c].[ActualRegion]
FROM [Customers] AS [c]
""");
    }

    protected override bool AlwaysPrintGeneratedSources
        => false;

    public override async Task Implicit_conversions_in_binary_and_conditional_expressions()
    {
        await base.Implicit_conversions_in_binary_and_conditional_expressions();

        AssertSql(
            """
@taskType='generation' (Size = 4000)
@since='2026-01-01T00:00:00.0000000'

SELECT [t].[State], COUNT(*), CASE
    WHEN COUNT_BIG([t].[CompletedAt]) > CAST(0 AS bigint) THEN AVG(CASE
        WHEN [t].[CompletedAt] IS NOT NULL THEN CAST([t].[Id] AS float)
    END)
END
FROM [Tasks] AS [t]
WHERE [t].[Type] = @taskType AND [t].[CreatedAt] >= @since
GROUP BY [t].[State]
ORDER BY [t].[State]
""");
    }

    [Fact]
    public virtual async Task Concat_of_groupings_as_grouping_sets()
    {
        var contextFactory = await InitializeNonSharedTest<WindowFunctionContext>();
        var options = contextFactory.GetOptions();

        await Test(
            """
await using var context = new AdHocPrecompiledQueryRelationalTestBase.WindowFunctionContext(dbContextOptions);
context.Employees.AddRange(
    new AdHocPrecompiledQueryRelationalTestBase.WindowFunctionEmployee { DepartmentName = "Engineering", Salary = 100 },
    new AdHocPrecompiledQueryRelationalTestBase.WindowFunctionEmployee { DepartmentName = "Engineering", Salary = 200 },
    new AdHocPrecompiledQueryRelationalTestBase.WindowFunctionEmployee { DepartmentName = "Sales", Salary = 50 });
await context.SaveChangesAsync();

// With more nullable parameters than SQL is pregenerated for, the SQL tree itself is quoted into the generated code.
string? excluded1 = "Finance", excluded2 = "Legal", excluded3 = "Marketing", excluded4 = "Support";
var totals = await context.Employees
    .Where(e => e.DepartmentName != excluded1 && e.DepartmentName != excluded2 && e.DepartmentName != excluded3 && e.DepartmentName != excluded4)
    .GroupBy(e => new { DepartmentName = (string?)e.DepartmentName })
    .Concat(
        context.Employees
            .Where(e => e.DepartmentName != excluded1 && e.DepartmentName != excluded2 && e.DepartmentName != excluded3 && e.DepartmentName != excluded4)
            .GroupBy(e => new { DepartmentName = (string?)null }))
    .Select(g => new { g.Key.DepartmentName, Total = g.Sum(e => e.Salary) })
    .ToListAsync();

Assert.Collection(
    totals.OrderBy(t => t.Total),
    sales =>
    {
        Assert.Equal("Sales", sales.DepartmentName);
        Assert.Equal(50, sales.Total);
    },
    engineering =>
    {
        Assert.Equal("Engineering", engineering.DepartmentName);
        Assert.Equal(300, engineering.Total);
    },
    all =>
    {
        Assert.Null(all.DepartmentName);
        Assert.Equal(350, all.Total);
    });
""",
            typeof(WindowFunctionContext),
            options,
            interceptorCodeAsserter: code => Assert.Contains("new GroupingSetsExpression(", code));

        AssertSql(
            """
@p0='Engineering' (Nullable = false) (Size = 4000)
@p1='100'
@p2='Engineering' (Nullable = false) (Size = 4000)
@p3='200'
@p4='Sales' (Nullable = false) (Size = 4000)
@p5='50'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
MERGE [Employees] USING (
VALUES (@p0, @p1, 0),
(@p2, @p3, 1),
(@p4, @p5, 2)) AS i ([DepartmentName], [Salary], _Position) ON 1=0
WHEN NOT MATCHED THEN
INSERT ([DepartmentName], [Salary])
VALUES (i.[DepartmentName], i.[Salary])
OUTPUT INSERTED.[Id], i._Position;
""",
            //
            """
@excluded1='Finance' (Size = 4000)
@excluded2='Legal' (Size = 4000)
@excluded3='Marketing' (Size = 4000)
@excluded4='Support' (Size = 4000)

SELECT [e].[DepartmentName], ISNULL(SUM([e].[Salary]), 0) AS [Total]
FROM [Employees] AS [e]
WHERE [e].[DepartmentName] <> @excluded1 AND [e].[DepartmentName] <> @excluded2 AND [e].[DepartmentName] <> @excluded3 AND [e].[DepartmentName] <> @excluded4
GROUP BY GROUPING SETS (([e].[DepartmentName]), ())
""");
    }

    protected override DbContextOptionsBuilder UseWindowFunctionAggregates(DbContextOptionsBuilder optionsBuilder)
    {
#pragma warning disable EF9001 // UseWindowFunctionAggregates is experimental
        new SqlServerDbContextOptionsBuilder(optionsBuilder).UseWindowFunctionAggregates();
#pragma warning restore EF9001
        return optionsBuilder;
    }

    public override async Task Decimal_projection_with_implicitly_converted_zero()
    {
        await base.Decimal_projection_with_implicitly_converted_zero();

        AssertSql();
    }

    public override async Task GroupBy_elements_and_aggregates_as_window_functions()
    {
        await base.GroupBy_elements_and_aggregates_as_window_functions();

        AssertSql(
            """
@p0='Engineering' (Nullable = false) (Size = 4000)
@p1='100'
@p2='Engineering' (Nullable = false) (Size = 4000)
@p3='200'
@p4='Sales' (Nullable = false) (Size = 4000)
@p5='50'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
MERGE [Employees] USING (
VALUES (@p0, @p1, 0),
(@p2, @p3, 1),
(@p4, @p5, 2)) AS i ([DepartmentName], [Salary], _Position) ON 1=0
WHEN NOT MATCHED THEN
INSERT ([DepartmentName], [Salary])
VALUES (i.[DepartmentName], i.[Salary])
OUTPUT INSERTED.[Id], i._Position;
""",
            //
            """
@excluded1='Finance' (Size = 4000)
@excluded2='Legal' (Size = 4000)
@excluded3='Marketing' (Size = 4000)
@excluded4='Support' (Size = 4000)

SELECT [e].[DepartmentName], DENSE_RANK() OVER(ORDER BY [e].[DepartmentName]), [e].[Id], [e].[Salary], ISNULL(SUM([e].[Salary]) OVER(PARTITION BY [e].[DepartmentName]), 0), COUNT_BIG(*) OVER(PARTITION BY [e].[DepartmentName])
FROM [Employees] AS [e]
WHERE [e].[DepartmentName] <> @excluded1 AND [e].[DepartmentName] <> @excluded2 AND [e].[DepartmentName] <> @excluded3 AND [e].[DepartmentName] <> @excluded4
ORDER BY [e].[DepartmentName]
""");
    }

    public override async Task Buffered_query_with_shared_and_fallback_getters(bool async)
    {
        await base.Buffered_query_with_shared_and_fallback_getters(async);

        AssertSql(
            """
SELECT [r].[Id], [r].[Name], [r].[Number], [r].[Status]
FROM [Rows] AS [r]
ORDER BY [r].[Id]
""");
    }

    public override async Task Coalesce_nullable_long_in_anonymous_projection()
    {
        await base.Coalesce_nullable_long_in_anonymous_projection();

        AssertSql(
            """
SELECT ISNULL([r].[SizeBytes], CAST(0 AS bigint)) AS [SizeBytes]
FROM [Records] AS [r]
ORDER BY [r].[Id]
""");
    }

    [Fact]
    public async Task Coalesce_string_with_larger_fallback()
    {
        var contextFactory = await InitializeNonSharedTest<StringCoalesceContext>(
            seed: async context =>
            {
                context.Records.AddRange(new StringCoalesceRecord(), new StringCoalesceRecord { Value = "abc" });
                await context.SaveChangesAsync();
            });

        ClearLog();

        await Test(
            """
await using var context = new AdHocPrecompiledQuerySqlServerTest.StringCoalesceContext(dbContextOptions);
var rows = await context.Records.OrderBy(r => r.Id).Select(r => r.Value ?? "long fallback").ToListAsync();
Assert.Equal(new[] { "long fallback", "abc" }, rows);
""",
            typeof(StringCoalesceContext),
            contextFactory.GetOptions());

        AssertSql(
            """
SELECT ISNULL(CAST([r].[Value] AS nvarchar(13)), N'long fallback')
FROM [Records] AS [r]
ORDER BY [r].[Id]
""");
    }

    [Fact]
    public async Task Coalesce_computed_string_with_larger_fallback()
    {
        var contextFactory = await InitializeNonSharedTest<StringCoalesceContext>(
            seed: async context =>
            {
                context.Records.AddRange(new StringCoalesceRecord(), new StringCoalesceRecord { Value = "abc" });
                await context.SaveChangesAsync();
            });

        ClearLog();

        await Test(
            """
await using var context = new AdHocPrecompiledQuerySqlServerTest.StringCoalesceContext(dbContextOptions);
var rows = await context.Records.OrderBy(r => r.Id).Select(r => r.ComputedValue ?? "long fallback").ToListAsync();
Assert.Equal(new[] { "long fallback", "abc" }, rows);
""",
            typeof(StringCoalesceContext),
            contextFactory.GetOptions());

        AssertSql(
            """
SELECT COALESCE([r].[ComputedValue], N'long fallback')
FROM [Records] AS [r]
ORDER BY [r].[Id]
""");
    }

    public class StringCoalesceContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<StringCoalesceRecord> Records { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<StringCoalesceRecord>(
                b =>
                {
                    b.Property(e => e.Value).HasMaxLength(3);
                    b.Property(e => e.ComputedValue).HasMaxLength(100).HasComputedColumnSql("CAST([Value] AS nvarchar(3))");
                });
    }

    public class StringCoalesceRecord
    {
        public int Id { get; set; }
        public string? Value { get; set; }
        public string? ComputedValue { get; set; }
    }

    public override async Task ExecuteUpdate_with_value_type_setters(bool async, bool useLambda)
    {
        await base.ExecuteUpdate_with_value_type_setters(async, useLambda);

        if (useLambda)
        {
            AssertSql(
                """
@p0='2025-12-31T00:00:00.0000000' (Nullable = true)
@p1='True'
@p2='0001-01-01T00:00:00.0000000'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [Keys] ([ExpiresAt], [IsEnabled], [UpdatedAt])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1, @p2);
""",
                //
                """
SET NOCOUNT OFF;
UPDATE [k]
SET [k].[IsEnabled] = CAST(0 AS bit)
FROM [Keys] AS [k]
""",
                //
                """
SELECT TOP(2) [k].[Id], [k].[ExpiresAt], [k].[IsEnabled], [k].[UpdatedAt]
FROM [Keys] AS [k]
""",
                //
                """
@now1='2026-01-01T00:00:00.0000000'
@now='2026-01-01T00:00:00.0000000' (Nullable = true)

SET NOCOUNT OFF;
UPDATE [k]
SET [k].[UpdatedAt] = @now1
FROM [Keys] AS [k]
WHERE [k].[ExpiresAt] IS NOT NULL AND [k].[ExpiresAt] < @now
""",
                //
                """
SELECT TOP(2) [k].[Id], [k].[ExpiresAt], [k].[IsEnabled], [k].[UpdatedAt]
FROM [Keys] AS [k]
""",
                //
                """
@now1='2026-01-02T00:00:00.0000000'
@now='2026-01-02T00:00:00.0000000' (Nullable = true)

SET NOCOUNT OFF;
UPDATE [k]
SET [k].[IsEnabled] = CAST(1 AS bit),
    [k].[UpdatedAt] = @now1
FROM [Keys] AS [k]
WHERE [k].[IsEnabled] = CAST(0 AS bit) AND [k].[ExpiresAt] IS NOT NULL AND [k].[ExpiresAt] < @now
""",
                //
                """
SELECT TOP(2) [k].[Id], [k].[ExpiresAt], [k].[IsEnabled], [k].[UpdatedAt]
FROM [Keys] AS [k]
""");
        }
        else
        {
            AssertSql(
                """
@p0='2025-12-31T00:00:00.0000000' (Nullable = true)
@p1='True'
@p2='0001-01-01T00:00:00.0000000'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [Keys] ([ExpiresAt], [IsEnabled], [UpdatedAt])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1, @p2);
""",
                //
                """
@p='False'

SET NOCOUNT OFF;
UPDATE [k]
SET [k].[IsEnabled] = @p
FROM [Keys] AS [k]
""",
                //
                """
SELECT TOP(2) [k].[Id], [k].[ExpiresAt], [k].[IsEnabled], [k].[UpdatedAt]
FROM [Keys] AS [k]
""",
                //
                """
@now1='2026-01-01T00:00:00.0000000'
@now='2026-01-01T00:00:00.0000000' (Nullable = true)

SET NOCOUNT OFF;
UPDATE [k]
SET [k].[UpdatedAt] = @now1
FROM [Keys] AS [k]
WHERE [k].[ExpiresAt] IS NOT NULL AND [k].[ExpiresAt] < @now
""",
                //
                """
SELECT TOP(2) [k].[Id], [k].[ExpiresAt], [k].[IsEnabled], [k].[UpdatedAt]
FROM [Keys] AS [k]
""",
                //
                """
@p='True'
@now2='2026-01-02T00:00:00.0000000'
@now='2026-01-02T00:00:00.0000000' (Nullable = true)

SET NOCOUNT OFF;
UPDATE [k]
SET [k].[IsEnabled] = @p,
    [k].[UpdatedAt] = @now2
FROM [Keys] AS [k]
WHERE [k].[IsEnabled] = CAST(0 AS bit) AND [k].[ExpiresAt] IS NOT NULL AND [k].[ExpiresAt] < @now
""",
                //
                """
SELECT TOP(2) [k].[Id], [k].[ExpiresAt], [k].[IsEnabled], [k].[UpdatedAt]
FROM [Keys] AS [k]
""");
        }
    }

    public override async Task Index_no_evaluatability()
    {
        if (!SqlServerTestEnvironment.SupportsJsonPathExpressions)

        {
            throw SkipException.ForSkip("Requires SupportsJsonPathExpressions");
        }

        await base.Index_no_evaluatability();

        AssertSql(
            """
SELECT [j].[Id], [j].[IntList], [j].[JsonThing]
FROM [JsonEntities] AS [j]
WHERE CAST(JSON_VALUE([j].[IntList], '$[' + CAST([j].[Id] AS nvarchar(max)) + ']') AS int) = 2
""");
    }

    public override async Task Index_with_captured_variable()
    {
        if (!SqlServerTestEnvironment.SupportsJsonPathExpressions)

        {
            throw SkipException.ForSkip("Requires SupportsJsonPathExpressions");
        }

        await base.Index_with_captured_variable();

        AssertSql(
            """
@id='1'

SELECT [j].[Id], [j].[IntList], [j].[JsonThing]
FROM [JsonEntities] AS [j]
WHERE CAST(JSON_VALUE([j].[IntList], '$[' + CAST(@id AS nvarchar(max)) + ']') AS int) = 2
""");
    }

    public override async Task ThenInclude(bool collection, bool multiple, bool async)
    {
        await base.ThenInclude(collection, multiple, async);

        if (collection)
        {
            if (multiple)
            {
                AssertSql(
                    """
SELECT [n3].[Id], [n3].[Name], [n3].[ParentId], [n3].[ReferenceId], [s].[Id], [s].[Name], [s].[ParentId], [s].[ReferenceId], [s].[Id0], [s].[Name0], [s].[ParentId0], [s].[ReferenceId0], [s].[Id1], [s].[Name1], [s].[ParentId1], [s].[ReferenceId1]
FROM (
    SELECT TOP(1) [n].[Id], [n].[Name], [n].[ParentId], [n].[ReferenceId]
    FROM [Nodes] AS [n]
    WHERE [n].[Name] = N'Root'
) AS [n3]
LEFT JOIN (
    SELECT [n0].[Id], [n0].[Name], [n0].[ParentId], [n0].[ReferenceId], [n1].[Id] AS [Id0], [n1].[Name] AS [Name0], [n1].[ParentId] AS [ParentId0], [n1].[ReferenceId] AS [ReferenceId0], [n2].[Id] AS [Id1], [n2].[Name] AS [Name1], [n2].[ParentId] AS [ParentId1], [n2].[ReferenceId] AS [ReferenceId1]
    FROM [Nodes] AS [n0]
    LEFT JOIN [Nodes] AS [n1] ON [n0].[ReferenceId] = [n1].[Id]
    LEFT JOIN [Nodes] AS [n2] ON [n1].[ReferenceId] = [n2].[Id]
) AS [s] ON [n3].[Id] = [s].[ParentId]
ORDER BY [n3].[Id]
""");
            }
            else
            {
                AssertSql(
                    """
SELECT [n2].[Id], [n2].[Name], [n2].[ParentId], [n2].[ReferenceId], [s].[Id], [s].[Name], [s].[ParentId], [s].[ReferenceId], [s].[Id0], [s].[Name0], [s].[ParentId0], [s].[ReferenceId0]
FROM (
    SELECT TOP(1) [n].[Id], [n].[Name], [n].[ParentId], [n].[ReferenceId]
    FROM [Nodes] AS [n]
    WHERE [n].[Name] = N'Root'
) AS [n2]
LEFT JOIN (
    SELECT [n0].[Id], [n0].[Name], [n0].[ParentId], [n0].[ReferenceId], [n1].[Id] AS [Id0], [n1].[Name] AS [Name0], [n1].[ParentId] AS [ParentId0], [n1].[ReferenceId] AS [ReferenceId0]
    FROM [Nodes] AS [n0]
    LEFT JOIN [Nodes] AS [n1] ON [n0].[ReferenceId] = [n1].[Id]
) AS [s] ON [n2].[Id] = [s].[ParentId]
ORDER BY [n2].[Id]
""");
            }
        }
        else if (multiple)
        {
            AssertSql(
                """
SELECT TOP(1) [n].[Id], [n].[Name], [n].[ParentId], [n].[ReferenceId], [n0].[Id], [n0].[Name], [n0].[ParentId], [n0].[ReferenceId], [n1].[Id], [n1].[Name], [n1].[ParentId], [n1].[ReferenceId], [n2].[Id], [n2].[Name], [n2].[ParentId], [n2].[ReferenceId]
FROM [Nodes] AS [n]
LEFT JOIN [Nodes] AS [n0] ON [n].[ReferenceId] = [n0].[Id]
LEFT JOIN [Nodes] AS [n1] ON [n0].[ReferenceId] = [n1].[Id]
LEFT JOIN [Nodes] AS [n2] ON [n1].[ReferenceId] = [n2].[Id]
WHERE [n].[Name] = N'Root'
""");
        }
        else
        {
            AssertSql(
                """
SELECT TOP(1) [n].[Id], [n].[Name], [n].[ParentId], [n].[ReferenceId], [n0].[Id], [n0].[Name], [n0].[ParentId], [n0].[ReferenceId], [n1].[Id], [n1].[Name], [n1].[ParentId], [n1].[ReferenceId]
FROM [Nodes] AS [n]
LEFT JOIN [Nodes] AS [n0] ON [n].[ReferenceId] = [n0].[Id]
LEFT JOIN [Nodes] AS [n1] ON [n0].[ReferenceId] = [n1].[Id]
WHERE [n].[Name] = N'Root'
""");
        }
    }

    public override async Task JsonScalar()
    {
        await base.JsonScalar();

        AssertSql(
            """
SELECT [j].[Id], [j].[IntList], [j].[JsonThing]
FROM [JsonEntities] AS [j]
WHERE JSON_VALUE([j].[JsonThing], '$.StringProperty') = N'foo'
""");
    }

    public override async Task Complex_properties_on_owned_types()
    {
        await base.Complex_properties_on_owned_types();

        AssertSql(
            """
SELECT [o].[Id], [o].[JsonOwned], [o].[Owned_Address_City], [o].[Owned_Address_Country_Code], [o].[Owned_JsonAddress], [o0].[Id], [o0].[OwnedComplexOwnerId], [o0].[Address_City], [o0].[Address_Country_Code]
FROM [Owners] AS [o]
LEFT JOIN [Owners_OwnedCollection] AS [o0] ON [o].[Id] = [o0].[OwnedComplexOwnerId]
WHERE [o].[Owned_Address_City] = N'Sydney'
ORDER BY [o].[Id]
""");
    }

    public override async Task Complex_properties_on_owned_types_projected()
    {
        await base.Complex_properties_on_owned_types_projected();

        AssertSql(
            """
SELECT [o].[Owned_Address_City], [o].[Owned_Address_Country_Code], [o].[Owned_JsonAddress], JSON_VALUE([o].[JsonOwned], '$.Address.City') AS [JsonOwnedCity]
FROM [Owners] AS [o]
""");
    }

    public override async Task Materialize_sealed_entity()
    {
        await base.Materialize_sealed_entity();

        AssertSql(
            """
SELECT TOP(2) [e].[Id], [e].[Name]
FROM [Entities] AS [e]
""");
    }

    public override async Task Materialize_sealed_entity_implementing_injectable_service()
    {
        await base.Materialize_sealed_entity_implementing_injectable_service();

        AssertSql(
            """
SELECT TOP(2) [i].[Id], [i].[Name]
FROM [InjectableEntities] AS [i]
""");
    }

    public override async Task Materialize_non_public()
    {
        await base.Materialize_non_public();

        AssertSql(
            """
@p0='10' (Nullable = true)
@p1='9' (Nullable = true)
@p2='8' (Nullable = true)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [NonPublicEntities] ([PrivateAutoProperty], [PrivateProperty], [_privateField])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1, @p2);
""",
            //
            """
SELECT TOP(2) [n].[Id], [n].[PrivateAutoProperty], [n].[PrivateProperty], [n].[_privateField]
FROM [NonPublicEntities] AS [n]
""");
    }

    public override async Task Materialize_using_compiled_model_unsafe_accessors()
    {
        await base.Materialize_using_compiled_model_unsafe_accessors();

        AssertSql(
            """
SELECT TOP(2) [g].[Id], [g].[Value]
FROM [GenericEntities] AS [g]
""",
            //
            """
SELECT TOP(2) [p].[Id], [p].[Value]
FROM [PlainEntities] AS [p]
""",
            //
            """
SELECT TOP(2) [d].[Id]
FROM [DerivedEntities] AS [d]
""");
    }

    public override async Task Context_value_converter_uses_executing_context_in_precompiled_queries()
    {
        await base.Context_value_converter_uses_executing_context_in_precompiled_queries();

        AssertSql(
            """
SELECT TOP(2) [e].[Value]
FROM [Entities] AS [e]
WHERE [e].[Id] = 1 AND [e].[ConstantValue] = N'x:shared'
""",
            //
            """
SELECT TOP(2) [e].[Value]
FROM [Entities] AS [e]
WHERE [e].[Id] = 2 AND [e].[ConstantValue] = N'x:shared'
""",
            //
            """
SELECT TOP(2) [e].[Values]
FROM [Entities] AS [e]
WHERE [e].[Id] = 1
""",
            //
            """
SET NOCOUNT OFF;
UPDATE [e]
SET [e].[Document] = JSON_MODIFY([e].[Document], '$.Value', N'00000000-0000-0000-0000-00000000000a')
FROM [Entities] AS [e]
WHERE [e].[Id] = 1
""",
            //
            """
SET NOCOUNT OFF;
UPDATE [e]
SET [e].[Document] = JSON_MODIFY([e].[Document], '$.Value', N'00000000-0000-0000-0000-00000000000a')
FROM [Entities] AS [e]
WHERE [e].[Id] = 2
""",
            //
            """
SET NOCOUNT OFF;
UPDATE [e]
SET [e].[Document] = '{"Value":"00000000-0000-0000-0000-00000000000a"}'
FROM [Entities] AS [e]
WHERE [e].[Id] = 1
""",
            //
            """
SET NOCOUNT OFF;
UPDATE [e]
SET [e].[Document] = '{"Value":"00000000-0000-0000-0000-00000000000a"}'
FROM [Entities] AS [e]
WHERE [e].[Id] = 2
""",
            //
            """
SELECT CASE
    WHEN EXISTS (
        SELECT 1
        FROM [Entities] AS [e]
        WHERE [e].[Id] = 1 AND [e].[Document] = '{"Value":"00000000-0000-0000-0000-00000000000a"}') THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END
""",
            //
            """
SELECT CASE
    WHEN EXISTS (
        SELECT 1
        FROM [Entities] AS [e]
        WHERE [e].[Id] = 2 AND [e].[Document] = '{"Value":"00000000-0000-0000-0000-00000000000a"}') THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END
""",
            //
            """
SELECT TOP(2) CAST(JSON_VALUE([e].[Document], '$.Value') AS uniqueidentifier)
FROM [Entities] AS [e]
WHERE [e].[Id] = 1
""",
            //
            """
SELECT TOP(2) CAST(JSON_VALUE([e].[Document], '$.Value') AS uniqueidentifier)
FROM [Entities] AS [e]
WHERE [e].[Id] = 2
""");
    }

    public override async Task Context_value_converter_parameters_in_precompiled_queries()
    {
        await base.Context_value_converter_parameters_in_precompiled_queries();

        AssertSql(
            """
@value='xA' (Size = 4000)

SELECT TOP(2) [e].[Value]
FROM [Entities] AS [e]
WHERE [e].[Value] = @value
""",
            //
            """
@value='xB' (Size = 4000)

SELECT TOP(2) [e].[Value]
FROM [Entities] AS [e]
WHERE [e].[Value] = @value
""",
            //
            """
@values='["xA"]' (Size = 4000)

SELECT TOP(2) [e].[Value]
FROM [Entities] AS [e]
WHERE [e].[Value] IN (
    SELECT [v].[value]
    FROM OPENJSON(@values) WITH ([value] nvarchar(max) '$') AS [v]
)
""",
            //
            """
@values='["xB"]' (Size = 4000)

SELECT TOP(2) [e].[Value]
FROM [Entities] AS [e]
WHERE [e].[Value] IN (
    SELECT [v].[value]
    FROM OPENJSON(@values) WITH ([value] nvarchar(max) '$') AS [v]
)
""",
            //
            """
@complex_type_p='00000000-0000-0000-0000-00000000000a' (Size = 4000)

SET NOCOUNT OFF;
UPDATE [e]
SET [e].[Document] = JSON_MODIFY([e].[Document], '$.Value', @complex_type_p)
FROM [Entities] AS [e]
WHERE [e].[Id] = 1
""",
            //
            """
@complex_type_p='00000000-0000-0000-0000-00000000000b' (Size = 4000)

SET NOCOUNT OFF;
UPDATE [e]
SET [e].[Document] = JSON_MODIFY([e].[Document], '$.Value', @complex_type_p)
FROM [Entities] AS [e]
WHERE [e].[Id] = 2
""");
    }

    public override async Task Projecting_property_requiring_converter_with_closure_is_not_supported()
    {
        await base.Projecting_property_requiring_converter_with_closure_is_not_supported();

        AssertSql();
    }

    public override async Task Projecting_expression_requiring_converter_without_closure_works()
    {
        await base.Projecting_expression_requiring_converter_without_closure_works();

        AssertSql(
            """
SELECT [b].[AudiobookDate]
FROM [Books] AS [b]
""");
    }

    public override async Task Projecting_entity_with_property_requiring_converter_with_closure_works()
    {
        await base.Projecting_entity_with_property_requiring_converter_with_closure_works();

        AssertSql(
            """
SELECT [b].[Id], [b].[AudiobookDate], [b].[Name], [b].[PublishDate]
FROM [Books] AS [b]
""");
    }

    public override async Task Projecting_entity_with_value_converter_subclass_does_not_cast_to_the_subclass()
    {
        await base.Projecting_entity_with_value_converter_subclass_does_not_cast_to_the_subclass();

        AssertSql(
            """
SELECT [p].[Id], [p].[Rating]
FROM [Posts] AS [p]
""");
    }

    public override async Task Invalid_identifier_json_property_name()
    {
        await base.Invalid_identifier_json_property_name();

        AssertSql(
            """
SELECT [e].[Id], [e].[Nested]
FROM [Entities] AS [e]
""");
    }

    public override async Task Query_reusing_a_runtime_constant_of_a_query_that_failed_to_precompile()
    {
        await base.Query_reusing_a_runtime_constant_of_a_query_that_failed_to_precompile();

        AssertSql(
            """
SELECT [e].[Id], [e].[Nested]
FROM [Entities] AS [e]
ORDER BY [e].[Id]
""");
    }

    public override async Task Query_that_fails_to_precompile_leaves_the_other_queries_compilable()
    {
        await base.Query_that_fails_to_precompile_leaves_the_other_queries_compilable();

        AssertSql(
            """
SELECT [s].[Id]
FROM [Seconds] AS [s]
""");
    }

    public override async Task Liftable_constant_named_like_the_query_context_parameter()
    {
        await base.Liftable_constant_named_like_the_query_context_parameter();

        AssertSql(
            """
SELECT [e].[Id], [e].[Name]
FROM [Entities] AS [e]
""");
    }

    public override async Task Liftable_constant_named_like_the_db_context_parameter()
    {
        await base.Liftable_constant_named_like_the_db_context_parameter();

        AssertSql(
            """
SELECT [e].[Id], [e].[Name]
FROM [Entities] AS [e]
""");
    }

    public override async Task Liftable_constant_whose_sanitized_name_is_another_constants_name()
    {
        await base.Liftable_constant_whose_sanitized_name_is_another_constants_name();

        AssertSql(
            """
SELECT [e].[Id], [e].[Name]
FROM [Entities] AS [e]
""");
    }

    public override async Task AsNoTracking()
    {
        await base.AsNoTracking();

        AssertSql(
            """
SELECT [e].[Id], [e].[Name]
FROM [Entities] AS [e]
""");
    }

    public override async Task Liftable_constant_named_like_a_keyword()
    {
        await base.Liftable_constant_named_like_a_keyword();

        AssertSql(
            """
SELECT [e].[Id], [e].[Name]
FROM [Entities] AS [e]
""");
    }

    public override async Task Invalid_identifier_shadow_property_name()
    {
        await base.Invalid_identifier_shadow_property_name();

        AssertSql(
            """
SELECT [e].[Id], [e].[NOT VALID !!!1]
FROM [Entities] AS [e]
""");
    }

    [Fact]
    public virtual void Check_all_tests_overridden()
        => TestHelpers.AssertAllMethodsOverridden(GetType());

    protected override ITestStoreFactory NonSharedTestStoreFactory
        => SqlServerTestStoreFactory.Instance;

    public override async Task Runtime_constant_named_like_the_executor_field()
    {
        await base.Runtime_constant_named_like_the_executor_field();

        AssertSql(
            """
SELECT [e].[Id]
FROM [Entities] AS [e]
""");
    }

    public override async Task Runtime_constant_named_like_the_interceptors_class()
    {
        await base.Runtime_constant_named_like_the_interceptors_class();

        AssertSql(
            """
SELECT [e].[Id]
FROM [Entities] AS [e]
""");
    }

    public override async Task Runtime_constant_named_like_a_type_the_generated_code_uses()
    {
        await base.Runtime_constant_named_like_a_type_the_generated_code_uses();

        AssertSql(
            """
SELECT [e].[Id]
FROM [Entities] AS [e]
""");
    }

    public override async Task Runtime_constant_named_like_a_reserved_token_once_prefixed()
    {
        await base.Runtime_constant_named_like_a_reserved_token_once_prefixed();

        AssertSql(
            """
SELECT [e].[Id]
FROM [Entities] AS [e]
""");
    }

    public override async Task Runtime_constants_differing_only_by_a_formatting_character_get_distinct_fields()
    {
        await base.Runtime_constants_differing_only_by_a_formatting_character_get_distinct_fields();

        AssertSql(
            """
SELECT [e].[Id], [e].[Nested]
FROM [Entities] AS [e]
""");
    }

    public override async Task Query_that_fails_to_precompile_between_two_that_succeed_leaves_both_compilable()
    {
        await base.Query_that_fails_to_precompile_between_two_that_succeed_leaves_both_compilable();

        AssertSql(
            """
SELECT [s].[Id]
FROM [Seconds] AS [s]
""",
            //
            """
SELECT [s].[Id]
FROM [Seconds] AS [s]
ORDER BY [s].[Id]
""");
    }

    public override async Task Liftable_constant_named_like_a_runtime_constant_field()
    {
        await base.Liftable_constant_named_like_a_runtime_constant_field();

        AssertSql(
            """
SELECT [e].[Id], [e].[Nested]
FROM [Entities] AS [e]
""");
    }

    public override async Task Runtime_constant_shared_by_two_queries_is_emitted_once()
    {
        await base.Runtime_constant_shared_by_two_queries_is_emitted_once();

        AssertSql(
            """
SELECT [e].[Id], [e].[Nested]
FROM [Entities] AS [e]
""",
            //
            """
SELECT [e].[Id], [e].[Nested]
FROM [Entities] AS [e]
ORDER BY [e].[Id]
""");
    }

    public override async Task Runtime_constant_named_like_a_type_with_a_leading_underscore()
    {
        await base.Runtime_constant_named_like_a_type_with_a_leading_underscore();

        AssertSql(
            """
SELECT [e].[Id]
FROM [Entities] AS [e]
""");
    }

    public override async Task Shaper_variables_named_like_the_executor_identifiers_are_uniquified()
    {
        await base.Shaper_variables_named_like_the_executor_identifiers_are_uniquified();

        AssertSql(
            """
SELECT [e].[Id]
FROM [Entities] AS [e]
""");
    }

    public override async Task Runtime_constant_named_like_an_unsafe_accessor()
    {
        await base.Runtime_constant_named_like_an_unsafe_accessor();

        AssertSql(
            """
SELECT [e].[Id], [e].[NameBytes], [e].[Nested]
FROM [Entities] AS [e]
""");
    }

    protected override PrecompiledQueryTestHelpers PrecompiledQueryTestHelpers
        => SqlServerPrecompiledQueryTestHelpers.Instance;

    protected override DbContextOptionsBuilder AddNonSharedOptions(DbContextOptionsBuilder builder)
    {
        builder = base.AddNonSharedOptions(builder);

        // TODO: Figure out if there's a nice way to continue using the retrying strategy
        var sqlServerOptionsBuilder = new SqlServerDbContextOptionsBuilder(builder);
        sqlServerOptionsBuilder.ExecutionStrategy(d => new NonRetryingExecutionStrategy(d));
        return builder;
    }
}
