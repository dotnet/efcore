// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.TestModels.Northwind;

namespace Microsoft.EntityFrameworkCore.Query;

public class NorthwindGroupByQuerySqlServerTest : NorthwindGroupByQueryRelationalTestBase<
    NorthwindQuerySqlServerFixture<NoopModelCustomizer>>
{
    public NorthwindGroupByQuerySqlServerTest(
        NorthwindQuerySqlServerFixture<NoopModelCustomizer> fixture,
        ITestOutputHelper testOutputHelper)
        : base(fixture)
    {
        Fixture.TestSqlLoggerFactory.Clear();
        Fixture.TestSqlLoggerFactory.SetTestOutputHelper(testOutputHelper);
    }

    [Fact]
    public virtual void Check_all_tests_overridden()
        => TestHelpers.AssertAllMethodsOverridden(GetType());

    public override async Task SelectMany_DefaultIfEmpty_over_GroupBy(bool async)
    {
        await base.SelectMany_DefaultIfEmpty_over_GroupBy(async);

        AssertSql(
            """
SELECT [p].[ProductID], [o0].[Key], ISNULL([o0].[Sum], 0) AS [Sum]
FROM [Products] AS [p]
LEFT JOIN (
    SELECT [o].[ProductID] AS [Key], ISNULL(SUM(CAST([o].[Quantity] AS int)), 0) AS [Sum], [o].[ProductID]
    FROM [Order Details] AS [o]
    WHERE [o].[ProductID] < 10
    GROUP BY [o].[ProductID]
) AS [o0] ON [p].[ProductID] = [o0].[ProductID]
""");
    }

    public override async Task SelectMany_DefaultIfEmpty_over_Distinct(bool async)
    {
        await base.SelectMany_DefaultIfEmpty_over_Distinct(async);

        AssertSql(
            """
SELECT [p].[ProductID], [o0].[Key], COALESCE([o0].[Quantity], CAST(0 AS smallint)) AS [Quantity]
FROM [Products] AS [p]
LEFT JOIN (
    SELECT DISTINCT [o].[ProductID] AS [Key], [o].[Quantity], 1 AS [marker], [o].[ProductID]
    FROM [Order Details] AS [o]
    WHERE [o].[ProductID] < 10
) AS [o0] ON [p].[ProductID] = [o0].[ProductID]
""");
    }

    public override async Task GroupBy_ValueTuple_projection_joined_on_tuple_member(bool async)
    {
        await base.GroupBy_ValueTuple_projection_joined_on_tuple_member(async);

        AssertSql(
            """
SELECT [c].[CustomerID], [o0].[c] AS [Count]
FROM (
    SELECT [o].[CustomerID], COUNT(*) AS [c]
    FROM [Orders] AS [o]
    GROUP BY [o].[CustomerID]
) AS [o0]
INNER JOIN [Customers] AS [c] ON [o0].[CustomerID] = [c].[CustomerID]
""");
    }

    public override async Task GroupBy_Select_Anonymous_Type_With_Entire_Entity(bool async)
    {
        await base.GroupBy_Select_Anonymous_Type_With_Entire_Entity(async);

        AssertSql(
            """
SELECT [o0].[CustomerID] AS [Key], [o0].[OrderID], [o0].[EmployeeID], [o0].[OrderDate]
FROM (
    SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID] ORDER BY [o].[OrderDate] DESC) AS [row]
    FROM [Orders] AS [o]
) AS [o0]
WHERE [o0].[row] <= 1
""");
    }

    public override async Task GroupBy_Property_Select_Average(bool async)
    {
        await base.GroupBy_Property_Select_Average(async);

        AssertSql(
            """
SELECT AVG(CAST([o].[OrderID] AS float))
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");

        // Validating that we don't generate warning when translating GroupBy. See Issue#11157
        Assert.DoesNotContain(
            "The LINQ expression 'GroupBy([o].CustomerID, [o])' could not be translated and will be evaluated locally.",
            Fixture.TestSqlLoggerFactory.Log.Select(l => l.Message));
    }

    public override async Task GroupBy_Property_Select_Average_with_group_enumerable_projected(bool async)
    {
        await base.GroupBy_Property_Select_Average_with_group_enumerable_projected(async);

        AssertSql();
    }

    public override async Task GroupBy_Property_Select_Count(bool async)
    {
        await base.GroupBy_Property_Select_Count(async);

        AssertSql(
            """
SELECT COUNT(*)
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Property_Select_LongCount(bool async)
    {
        await base.GroupBy_Property_Select_LongCount(async);

        AssertSql(
            """
SELECT COUNT_BIG(*)
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Property_Select_Count_with_nulls(bool async)
    {
        await base.GroupBy_Property_Select_Count_with_nulls(async);

        AssertSql(
            """
SELECT [c].[City], COUNT(*) AS [Faxes]
FROM [Customers] AS [c]
GROUP BY [c].[City]
""");
    }

    public override async Task GroupBy_Property_Select_LongCount_with_nulls(bool async)
    {
        await base.GroupBy_Property_Select_LongCount_with_nulls(async);

        AssertSql(
            """
SELECT [c].[City], COUNT_BIG(*) AS [Faxes]
FROM [Customers] AS [c]
GROUP BY [c].[City]
""");
    }

    public override async Task GroupBy_Property_Select_Max(bool async)
    {
        await base.GroupBy_Property_Select_Max(async);

        AssertSql(
            """
SELECT MAX([o].[OrderID])
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Property_Select_MaxBy(bool async)
    {
        await base.GroupBy_Property_Select_MaxBy(async);

        AssertSql(
            """
SELECT [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate]
FROM (
    SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID] ORDER BY [o].[OrderID] DESC) AS [row]
    FROM [Orders] AS [o]
) AS [o0]
WHERE [o0].[row] <= 1
""");
    }

    public override async Task GroupBy_Property_Select_Min(bool async)
    {
        await base.GroupBy_Property_Select_Min(async);

        AssertSql(
            """
SELECT MIN([o].[OrderID])
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Property_Select_MinBy(bool async)
    {
        await base.GroupBy_Property_Select_MinBy(async);

        AssertSql(
            """
SELECT [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate]
FROM (
    SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID] ORDER BY [o].[OrderID]) AS [row]
    FROM [Orders] AS [o]
) AS [o0]
WHERE [o0].[row] <= 1
""");
    }

    public override async Task GroupBy_Property_Select_Sum(bool async)
    {
        await base.GroupBy_Property_Select_Sum(async);

        AssertSql(
            """
SELECT ISNULL(SUM([o].[OrderID]), 0)
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Property_Select_Sum_Min_Max_Avg(bool async)
    {
        await base.GroupBy_Property_Select_Sum_Min_Max_Avg(async);

        AssertSql(
            """
SELECT ISNULL(SUM([o].[OrderID]), 0) AS [Sum], MIN([o].[OrderID]) AS [Min], MAX([o].[OrderID]) AS [Max], AVG(CAST([o].[OrderID] AS float)) AS [Avg]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Property_Select_Key_Average(bool async)
    {
        await base.GroupBy_Property_Select_Key_Average(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], AVG(CAST([o].[OrderID] AS float)) AS [Average]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Property_Select_Key_Count(bool async)
    {
        await base.GroupBy_Property_Select_Key_Count(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], COUNT(*) AS [Count]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Property_Select_Key_LongCount(bool async)
    {
        await base.GroupBy_Property_Select_Key_LongCount(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], COUNT_BIG(*) AS [LongCount]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Property_Select_Key_Max(bool async)
    {
        await base.GroupBy_Property_Select_Key_Max(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], MAX([o].[OrderID]) AS [Max]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Property_Select_Key_Min(bool async)
    {
        await base.GroupBy_Property_Select_Key_Min(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], MIN([o].[OrderID]) AS [Min]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Property_Select_Key_Sum(bool async)
    {
        await base.GroupBy_Property_Select_Key_Sum(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], ISNULL(SUM([o].[OrderID]), 0) AS [Sum]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Property_Select_Key_Sum_Min_Max_Avg(bool async)
    {
        await base.GroupBy_Property_Select_Key_Sum_Min_Max_Avg(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], ISNULL(SUM([o].[OrderID]), 0) AS [Sum], MIN([o].[OrderID]) AS [Min], MAX([o].[OrderID]) AS [Max], AVG(CAST([o].[OrderID] AS float)) AS [Avg]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Property_Select_Sum_Min_Key_Max_Avg(bool async)
    {
        await base.GroupBy_Property_Select_Sum_Min_Key_Max_Avg(async);

        AssertSql(
            """
SELECT ISNULL(SUM([o].[OrderID]), 0) AS [Sum], MIN([o].[OrderID]) AS [Min], [o].[CustomerID] AS [Key], MAX([o].[OrderID]) AS [Max], AVG(CAST([o].[OrderID] AS float)) AS [Avg]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Property_Select_key_multiple_times_and_aggregate(bool async)
    {
        await base.GroupBy_Property_Select_key_multiple_times_and_aggregate(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key1], ISNULL(SUM([o].[OrderID]), 0) AS [Sum]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Property_Select_Key_with_constant(bool async)
    {
        await base.GroupBy_Property_Select_Key_with_constant(async);

        AssertSql(
            """
SELECT [o0].[Name], [o0].[CustomerID] AS [Value], COUNT(*) AS [Count]
FROM (
    SELECT [o].[CustomerID], N'CustomerID' AS [Name]
    FROM [Orders] AS [o]
) AS [o0]
GROUP BY [o0].[Name], [o0].[CustomerID]
""");
    }

    public override async Task GroupBy_aggregate_projecting_conditional_expression(bool async)
    {
        await base.GroupBy_aggregate_projecting_conditional_expression(async);

        AssertSql(
            """
SELECT [o].[OrderDate] AS [Key], CASE
    WHEN COUNT(*) = 0 THEN 1
    ELSE ISNULL(SUM(CASE
        WHEN [o].[OrderID] % 2 = 0 THEN 1
        ELSE 0
    END), 0) / COUNT(*)
END AS [SomeValue]
FROM [Orders] AS [o]
GROUP BY [o].[OrderDate]
""");
    }

    public override async Task GroupBy_aggregate_projecting_conditional_expression_based_on_group_key(bool async)
    {
        await base.GroupBy_aggregate_projecting_conditional_expression_based_on_group_key(async);

        AssertSql(
            """
SELECT CASE
    WHEN [o].[OrderDate] IS NULL THEN N'is null'
    ELSE N'is not null'
END AS [Key], ISNULL(SUM([o].[OrderID]), 0) AS [Sum]
FROM [Orders] AS [o]
GROUP BY [o].[OrderDate]
""");
    }

    public override async Task GroupBy_anonymous_Select_Average(bool async)
    {
        await base.GroupBy_anonymous_Select_Average(async);

        AssertSql(
            """
SELECT AVG(CAST([o].[OrderID] AS float))
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_anonymous_Select_Count(bool async)
    {
        await base.GroupBy_anonymous_Select_Count(async);

        AssertSql(
            """
SELECT COUNT(*)
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_anonymous_Select_LongCount(bool async)
    {
        await base.GroupBy_anonymous_Select_LongCount(async);

        AssertSql(
            """
SELECT COUNT_BIG(*)
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_anonymous_Select_Max(bool async)
    {
        await base.GroupBy_anonymous_Select_Max(async);

        AssertSql(
            """
SELECT MAX([o].[OrderID])
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_anonymous_Select_Min(bool async)
    {
        await base.GroupBy_anonymous_Select_Min(async);

        AssertSql(
            """
SELECT MIN([o].[OrderID])
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_anonymous_Select_Sum(bool async)
    {
        await base.GroupBy_anonymous_Select_Sum(async);

        AssertSql(
            """
SELECT ISNULL(SUM([o].[OrderID]), 0)
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_anonymous_Select_Sum_Min_Max_Avg(bool async)
    {
        await base.GroupBy_anonymous_Select_Sum_Min_Max_Avg(async);

        AssertSql(
            """
SELECT ISNULL(SUM([o].[OrderID]), 0) AS [Sum], MIN([o].[OrderID]) AS [Min], MAX([o].[OrderID]) AS [Max], AVG(CAST([o].[OrderID] AS float)) AS [Avg]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_anonymous_with_alias_Select_Key_Sum(bool async)
    {
        await base.GroupBy_anonymous_with_alias_Select_Key_Sum(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], ISNULL(SUM([o].[OrderID]), 0) AS [Sum]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Composite_Select_Average(bool async)
    {
        await base.GroupBy_Composite_Select_Average(async);

        AssertSql(
            """
SELECT AVG(CAST([o].[OrderID] AS float))
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID], [o].[EmployeeID]
""");
    }

    public override async Task GroupBy_Composite_Select_Count(bool async)
    {
        await base.GroupBy_Composite_Select_Count(async);

        AssertSql(
            """
SELECT COUNT(*)
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID], [o].[EmployeeID]
""");
    }

    public override async Task GroupBy_Composite_Select_LongCount(bool async)
    {
        await base.GroupBy_Composite_Select_LongCount(async);

        AssertSql(
            """
SELECT COUNT_BIG(*)
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID], [o].[EmployeeID]
""");
    }

    public override async Task GroupBy_Composite_Select_Max(bool async)
    {
        await base.GroupBy_Composite_Select_Max(async);

        AssertSql(
            """
SELECT MAX([o].[OrderID])
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID], [o].[EmployeeID]
""");
    }

    public override async Task GroupBy_Composite_Select_Min(bool async)
    {
        await base.GroupBy_Composite_Select_Min(async);

        AssertSql(
            """
SELECT MIN([o].[OrderID])
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID], [o].[EmployeeID]
""");
    }

    public override async Task GroupBy_Composite_Select_Sum(bool async)
    {
        await base.GroupBy_Composite_Select_Sum(async);

        AssertSql(
            """
SELECT ISNULL(SUM([o].[OrderID]), 0)
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID], [o].[EmployeeID]
""");
    }

    public override async Task GroupBy_Composite_Select_Sum_Min_Max_Avg(bool async)
    {
        await base.GroupBy_Composite_Select_Sum_Min_Max_Avg(async);

        AssertSql(
            """
SELECT ISNULL(SUM([o].[OrderID]), 0) AS [Sum], MIN([o].[OrderID]) AS [Min], MAX([o].[OrderID]) AS [Max], AVG(CAST([o].[OrderID] AS float)) AS [Avg]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID], [o].[EmployeeID]
""");
    }

    public override async Task GroupBy_Composite_Select_Key_Average(bool async)
    {
        await base.GroupBy_Composite_Select_Key_Average(async);

        AssertSql(
            """
SELECT [o].[CustomerID], [o].[EmployeeID], AVG(CAST([o].[OrderID] AS float)) AS [Average]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID], [o].[EmployeeID]
""");
    }

    public override async Task GroupBy_Composite_Select_Key_Count(bool async)
    {
        await base.GroupBy_Composite_Select_Key_Count(async);

        AssertSql(
            """
SELECT [o].[CustomerID], [o].[EmployeeID], COUNT(*) AS [Count]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID], [o].[EmployeeID]
""");
    }

    public override async Task GroupBy_Composite_Select_Key_LongCount(bool async)
    {
        await base.GroupBy_Composite_Select_Key_LongCount(async);

        AssertSql(
            """
SELECT [o].[CustomerID], [o].[EmployeeID], COUNT_BIG(*) AS [LongCount]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID], [o].[EmployeeID]
""");
    }

    public override async Task GroupBy_Composite_Select_Key_Max(bool async)
    {
        await base.GroupBy_Composite_Select_Key_Max(async);

        AssertSql(
            """
SELECT [o].[CustomerID], [o].[EmployeeID], MAX([o].[OrderID]) AS [Max]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID], [o].[EmployeeID]
""");
    }

    public override async Task GroupBy_Composite_Select_Key_Min(bool async)
    {
        await base.GroupBy_Composite_Select_Key_Min(async);

        AssertSql(
            """
SELECT [o].[CustomerID], [o].[EmployeeID], MIN([o].[OrderID]) AS [Min]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID], [o].[EmployeeID]
""");
    }

    public override async Task GroupBy_Composite_Select_Key_Sum(bool async)
    {
        await base.GroupBy_Composite_Select_Key_Sum(async);

        AssertSql(
            """
SELECT [o].[CustomerID], [o].[EmployeeID], ISNULL(SUM([o].[OrderID]), 0) AS [Sum]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID], [o].[EmployeeID]
""");
    }

    public override async Task GroupBy_Composite_Select_Key_Sum_Min_Max_Avg(bool async)
    {
        await base.GroupBy_Composite_Select_Key_Sum_Min_Max_Avg(async);

        AssertSql(
            """
SELECT [o].[CustomerID], [o].[EmployeeID], ISNULL(SUM([o].[OrderID]), 0) AS [Sum], MIN([o].[OrderID]) AS [Min], MAX([o].[OrderID]) AS [Max], AVG(CAST([o].[OrderID] AS float)) AS [Avg]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID], [o].[EmployeeID]
""");
    }

    public override async Task GroupBy_Composite_Select_Sum_Min_Key_Max_Avg(bool async)
    {
        await base.GroupBy_Composite_Select_Sum_Min_Key_Max_Avg(async);

        AssertSql(
            """
SELECT ISNULL(SUM([o].[OrderID]), 0) AS [Sum], MIN([o].[OrderID]) AS [Min], [o].[CustomerID], [o].[EmployeeID], MAX([o].[OrderID]) AS [Max], AVG(CAST([o].[OrderID] AS float)) AS [Avg]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID], [o].[EmployeeID]
""");
    }

    public override async Task GroupBy_Composite_Select_Sum_Min_Key_flattened_Max_Avg(bool async)
    {
        await base.GroupBy_Composite_Select_Sum_Min_Key_flattened_Max_Avg(async);

        AssertSql(
            """
SELECT ISNULL(SUM([o].[OrderID]), 0) AS [Sum], MIN([o].[OrderID]) AS [Min], [o].[CustomerID], [o].[EmployeeID], MAX([o].[OrderID]) AS [Max], AVG(CAST([o].[OrderID] AS float)) AS [Avg]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID], [o].[EmployeeID]
""");
    }

    public override async Task GroupBy_Dto_as_key_Select_Sum(bool async)
    {
        await base.GroupBy_Dto_as_key_Select_Sum(async);

        AssertSql(
            """
SELECT ISNULL(SUM([o].[OrderID]), 0) AS [Sum], [o].[CustomerID], [o].[EmployeeID]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID], [o].[EmployeeID]
""");
    }

    public override async Task GroupBy_Dto_as_element_selector_Select_Sum(bool async)
    {
        await base.GroupBy_Dto_as_element_selector_Select_Sum(async);

        AssertSql(
            """
SELECT ISNULL(SUM(CAST([o].[EmployeeID] AS bigint)), CAST(0 AS bigint)) AS [Sum], [o].[CustomerID] AS [Key]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Composite_Select_Dto_Sum_Min_Key_flattened_Max_Avg(bool async)
    {
        await base.GroupBy_Composite_Select_Dto_Sum_Min_Key_flattened_Max_Avg(async);

        AssertSql(
            """
SELECT ISNULL(SUM([o].[OrderID]), 0) AS [Sum], MIN([o].[OrderID]) AS [Min], [o].[CustomerID] AS [CustomerId], [o].[EmployeeID] AS [EmployeeId], MAX([o].[OrderID]) AS [Max], AVG(CAST([o].[OrderID] AS float)) AS [Avg]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID], [o].[EmployeeID]
""");
    }

    public override async Task GroupBy_Composite_Select_Sum_Min_part_Key_flattened_Max_Avg(bool async)
    {
        await base.GroupBy_Composite_Select_Sum_Min_part_Key_flattened_Max_Avg(async);

        AssertSql(
            """
SELECT ISNULL(SUM([o].[OrderID]), 0) AS [Sum], MIN([o].[OrderID]) AS [Min], [o].[CustomerID], MAX([o].[OrderID]) AS [Max], AVG(CAST([o].[OrderID] AS float)) AS [Avg]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID], [o].[EmployeeID]
""");
    }

    public override async Task GroupBy_Constant_Select_Sum_Min_Key_Max_Avg(bool async)
    {
        await base.GroupBy_Constant_Select_Sum_Min_Key_Max_Avg(async);

        AssertSql(
            """
SELECT ISNULL(SUM([o0].[OrderID]), 0) AS [Sum], MIN([o0].[OrderID]) AS [Min], [o0].[Key], MAX([o0].[OrderID]) AS [Max], AVG(CAST([o0].[OrderID] AS float)) AS [Avg]
FROM (
    SELECT [o].[OrderID], 2 AS [Key]
    FROM [Orders] AS [o]
) AS [o0]
GROUP BY [o0].[Key]
""");
    }

    public override async Task GroupBy_Constant_with_element_selector_Select_Sum(bool async)
    {
        await base.GroupBy_Constant_with_element_selector_Select_Sum(async);

        AssertSql(
            """
SELECT ISNULL(SUM([o0].[OrderID]), 0) AS [Sum]
FROM (
    SELECT [o].[OrderID], 2 AS [Key]
    FROM [Orders] AS [o]
) AS [o0]
GROUP BY [o0].[Key]
""");
    }

    public override async Task GroupBy_non_numeric_Constant_Select_Key_Count(bool async)
    {
        await base.GroupBy_non_numeric_Constant_Select_Key_Count(async);

        AssertSql(
            """
SELECT [o0].[Key], COUNT(*) AS [Count]
FROM (
    SELECT CAST('0001-01-01T00:00:00.0000000' AS datetime2) AS [Key]
    FROM [Orders] AS [o]
) AS [o0]
GROUP BY [o0].[Key]
""");
    }

    public override async Task GroupBy_Constant_with_element_selector_Select_Sum2(bool async)
    {
        await base.GroupBy_Constant_with_element_selector_Select_Sum2(async);

        AssertSql(
            """
SELECT ISNULL(SUM([o0].[OrderID]), 0) AS [Sum]
FROM (
    SELECT [o].[OrderID], 2 AS [Key]
    FROM [Orders] AS [o]
) AS [o0]
GROUP BY [o0].[Key]
""");
    }

    public override async Task GroupBy_Constant_with_element_selector_Select_Sum3(bool async)
    {
        await base.GroupBy_Constant_with_element_selector_Select_Sum3(async);

        AssertSql(
            """
SELECT ISNULL(SUM([o0].[OrderID]), 0) AS [Sum]
FROM (
    SELECT [o].[OrderID], 2 AS [Key]
    FROM [Orders] AS [o]
) AS [o0]
GROUP BY [o0].[Key]
""");
    }

    public override async Task GroupBy_after_predicate_Constant_Select_Sum_Min_Key_Max_Avg(bool async)
    {
        await base.GroupBy_after_predicate_Constant_Select_Sum_Min_Key_Max_Avg(async);

        AssertSql(
            """
SELECT ISNULL(SUM([o0].[OrderID]), 0) AS [Sum], MIN([o0].[OrderID]) AS [Min], [o0].[Key] AS [Random], MAX([o0].[OrderID]) AS [Max], AVG(CAST([o0].[OrderID] AS float)) AS [Avg]
FROM (
    SELECT [o].[OrderID], 2 AS [Key]
    FROM [Orders] AS [o]
    WHERE [o].[OrderID] > 10500
) AS [o0]
GROUP BY [o0].[Key]
""");
    }

    public override async Task GroupBy_Constant_with_element_selector_Select_Sum_Min_Key_Max_Avg(bool async)
    {
        await base.GroupBy_Constant_with_element_selector_Select_Sum_Min_Key_Max_Avg(async);

        AssertSql(
            """
SELECT ISNULL(SUM([o0].[OrderID]), 0) AS [Sum], [o0].[Key]
FROM (
    SELECT [o].[OrderID], 2 AS [Key]
    FROM [Orders] AS [o]
) AS [o0]
GROUP BY [o0].[Key]
""");
    }

    public override async Task GroupBy_constant_with_where_on_grouping_with_aggregate_operators(bool async)
    {
        await base.GroupBy_constant_with_where_on_grouping_with_aggregate_operators(async);

        AssertSql(
            """
SELECT MIN(CASE
    WHEN 1 = [o0].[Key] THEN [o0].[OrderDate]
END) AS [Min], MAX(CASE
    WHEN 1 = [o0].[Key] THEN [o0].[OrderDate]
END) AS [Max], ISNULL(SUM(CASE
    WHEN 1 = [o0].[Key] THEN [o0].[OrderID]
END), 0) AS [Sum], AVG(CASE
    WHEN 1 = [o0].[Key] THEN CAST([o0].[OrderID] AS float)
END) AS [Average]
FROM (
    SELECT [o].[OrderID], [o].[OrderDate], 1 AS [Key]
    FROM [Orders] AS [o]
) AS [o0]
GROUP BY [o0].[Key]
ORDER BY [o0].[Key]
""");
    }

    public override async Task GroupBy_param_Select_Sum_Min_Key_Max_Avg(bool async)
    {
        await base.GroupBy_param_Select_Sum_Min_Key_Max_Avg(async);

        AssertSql(
            """
@a='2'

SELECT ISNULL(SUM([o0].[OrderID]), 0) AS [Sum], MIN([o0].[OrderID]) AS [Min], [o0].[Key], MAX([o0].[OrderID]) AS [Max], AVG(CAST([o0].[OrderID] AS float)) AS [Avg]
FROM (
    SELECT [o].[OrderID], @a AS [Key]
    FROM [Orders] AS [o]
) AS [o0]
GROUP BY [o0].[Key]
""");
    }

    public override async Task GroupBy_param_with_element_selector_Select_Sum(bool async)
    {
        await base.GroupBy_param_with_element_selector_Select_Sum(async);

        AssertSql(
            """
@a='2'

SELECT ISNULL(SUM([o0].[OrderID]), 0) AS [Sum]
FROM (
    SELECT [o].[OrderID], @a AS [Key]
    FROM [Orders] AS [o]
) AS [o0]
GROUP BY [o0].[Key]
""");
    }

    public override async Task GroupBy_param_with_element_selector_Select_Sum2(bool async)
    {
        await base.GroupBy_param_with_element_selector_Select_Sum2(async);

        AssertSql(
            """
@a='2'

SELECT ISNULL(SUM([o0].[OrderID]), 0) AS [Sum]
FROM (
    SELECT [o].[OrderID], @a AS [Key]
    FROM [Orders] AS [o]
) AS [o0]
GROUP BY [o0].[Key]
""");
    }

    public override async Task GroupBy_param_with_element_selector_Select_Sum3(bool async)
    {
        await base.GroupBy_param_with_element_selector_Select_Sum3(async);

        AssertSql(
            """
@a='2'

SELECT ISNULL(SUM([o0].[OrderID]), 0) AS [Sum]
FROM (
    SELECT [o].[OrderID], @a AS [Key]
    FROM [Orders] AS [o]
) AS [o0]
GROUP BY [o0].[Key]
""");
    }

    public override async Task GroupBy_param_with_element_selector_Select_Sum_Min_Key_Max_Avg(bool async)
    {
        await base.GroupBy_param_with_element_selector_Select_Sum_Min_Key_Max_Avg(async);

        AssertSql(
            """
@a='2'

SELECT ISNULL(SUM([o0].[OrderID]), 0) AS [Sum], [o0].[Key]
FROM (
    SELECT [o].[OrderID], @a AS [Key]
    FROM [Orders] AS [o]
) AS [o0]
GROUP BY [o0].[Key]
""");
    }

    public override async Task GroupBy_anonymous_key_type_mismatch_with_aggregate(bool async)
    {
        await base.GroupBy_anonymous_key_type_mismatch_with_aggregate(async);

        AssertSql(
            """
SELECT COUNT(*) AS [I0], [o0].[I0] AS [I1]
FROM (
    SELECT DATEPART(year, [o].[OrderDate]) AS [I0]
    FROM [Orders] AS [o]
) AS [o0]
GROUP BY [o0].[I0]
ORDER BY [o0].[I0]
""");
    }

    public override async Task GroupBy_Property_scalar_element_selector_Average(bool async)
    {
        await base.GroupBy_Property_scalar_element_selector_Average(async);

        AssertSql(
            """
SELECT AVG(CAST([o].[OrderID] AS float))
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Property_scalar_element_selector_Count(bool async)
    {
        await base.GroupBy_Property_scalar_element_selector_Count(async);

        AssertSql(
            """
SELECT COUNT(*)
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Property_scalar_element_selector_LongCount(bool async)
    {
        await base.GroupBy_Property_scalar_element_selector_LongCount(async);

        AssertSql(
            """
SELECT COUNT_BIG(*)
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Property_scalar_element_selector_Max(bool async)
    {
        await base.GroupBy_Property_scalar_element_selector_Max(async);

        AssertSql(
            """
SELECT MAX([o].[OrderID])
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Property_scalar_element_selector_Min(bool async)
    {
        await base.GroupBy_Property_scalar_element_selector_Min(async);

        AssertSql(
            """
SELECT MIN([o].[OrderID])
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Property_scalar_element_selector_Sum(bool async)
    {
        await base.GroupBy_Property_scalar_element_selector_Sum(async);

        AssertSql(
            """
SELECT ISNULL(SUM([o].[OrderID]), 0)
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Property_scalar_element_selector_Sum_Min_Max_Avg(bool async)
    {
        await base.GroupBy_Property_scalar_element_selector_Sum_Min_Max_Avg(async);

        AssertSql(
            """
SELECT ISNULL(SUM([o].[OrderID]), 0) AS [Sum], MIN([o].[OrderID]) AS [Min], MAX([o].[OrderID]) AS [Max], AVG(CAST([o].[OrderID] AS float)) AS [Avg]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Property_anonymous_element_selector_Average(bool async)
    {
        await base.GroupBy_Property_anonymous_element_selector_Average(async);

        AssertSql(
            """
SELECT AVG(CAST([o].[OrderID] AS float))
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Property_anonymous_element_selector_Count(bool async)
    {
        await base.GroupBy_Property_anonymous_element_selector_Count(async);

        AssertSql(
            """
SELECT COUNT(*)
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Property_anonymous_element_selector_LongCount(bool async)
    {
        await base.GroupBy_Property_anonymous_element_selector_LongCount(async);

        AssertSql(
            """
SELECT COUNT_BIG(*)
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Property_anonymous_element_selector_Max(bool async)
    {
        await base.GroupBy_Property_anonymous_element_selector_Max(async);

        AssertSql(
            """
SELECT MAX([o].[OrderID])
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Property_anonymous_element_selector_Min(bool async)
    {
        await base.GroupBy_Property_anonymous_element_selector_Min(async);

        AssertSql(
            """
SELECT MIN([o].[OrderID])
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Property_anonymous_element_selector_Sum(bool async)
    {
        await base.GroupBy_Property_anonymous_element_selector_Sum(async);

        AssertSql(
            """
SELECT ISNULL(SUM([o].[OrderID]), 0)
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Property_anonymous_element_selector_Sum_Min_Max_Avg(bool async)
    {
        await base.GroupBy_Property_anonymous_element_selector_Sum_Min_Max_Avg(async);

        AssertSql(
            """
SELECT ISNULL(SUM([o].[OrderID]), 0) AS [Sum], MIN([o].[EmployeeID]) AS [Min], MAX([o].[EmployeeID]) AS [Max], AVG(CAST([o].[OrderID] AS float)) AS [Avg]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_element_selector_complex_aggregate(bool async)
    {
        await base.GroupBy_element_selector_complex_aggregate(async);

        AssertSql(
            """
SELECT ISNULL(SUM([o].[OrderID] + 1), 0)
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_element_selector_complex_aggregate2(bool async)
    {
        await base.GroupBy_element_selector_complex_aggregate2(async);

        AssertSql(
            """
SELECT ISNULL(SUM([o].[OrderID] + 1), 0)
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_element_selector_complex_aggregate3(bool async)
    {
        await base.GroupBy_element_selector_complex_aggregate3(async);

        AssertSql(
            """
SELECT ISNULL(SUM([o].[OrderID] + 1), 0)
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_element_selector_complex_aggregate4(bool async)
    {
        await base.GroupBy_element_selector_complex_aggregate4(async);

        AssertSql(
            """
SELECT ISNULL(SUM([o].[OrderID] + 1), 0)
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task Element_selector_with_case_block_repeated_inside_another_case_block_in_projection(bool async)
    {
        await base.Element_selector_with_case_block_repeated_inside_another_case_block_in_projection(async);

        AssertSql(
            """
SELECT [o].[OrderID], ISNULL(SUM(CASE
    WHEN [o].[CustomerID] = N'ALFKI' THEN CASE
        WHEN [o].[OrderID] > 1000 THEN [o].[OrderID]
        ELSE -[o].[OrderID]
    END
    ELSE -CASE
        WHEN [o].[OrderID] > 1000 THEN [o].[OrderID]
        ELSE -[o].[OrderID]
    END
END), 0) AS [Aggregate]
FROM [Orders] AS [o]
GROUP BY [o].[OrderID]
""");
    }

    public override async Task GroupBy_conditional_properties(bool async)
    {
        await base.GroupBy_conditional_properties(async);

        AssertSql(
            """
SELECT [o0].[OrderMonth], [o0].[CustomerID] AS [Customer], COUNT(*) AS [Count]
FROM (
    SELECT [o].[CustomerID], NULL AS [OrderMonth]
    FROM [Orders] AS [o]
) AS [o0]
GROUP BY [o0].[OrderMonth], [o0].[CustomerID]
""");
    }

    public override async Task GroupBy_empty_key_Aggregate(bool async)
    {
        await base.GroupBy_empty_key_Aggregate(async);

        AssertSql(
            """
SELECT ISNULL(SUM([o0].[OrderID]), 0)
FROM (
    SELECT [o].[OrderID], 1 AS [Key]
    FROM [Orders] AS [o]
) AS [o0]
GROUP BY [o0].[Key]
""");
    }

    public override async Task GroupBy_empty_key_Aggregate_Key(bool async)
    {
        await base.GroupBy_empty_key_Aggregate_Key(async);

        AssertSql(
            """
SELECT ISNULL(SUM([o0].[OrderID]), 0) AS [Sum]
FROM (
    SELECT [o].[OrderID], 1 AS [Key]
    FROM [Orders] AS [o]
) AS [o0]
GROUP BY [o0].[Key]
""");
    }

    public override async Task OrderBy_GroupBy_Aggregate(bool async)
    {
        await base.OrderBy_GroupBy_Aggregate(async);

        AssertSql(
            """
SELECT ISNULL(SUM([o].[OrderID]), 0)
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task OrderBy_Skip_GroupBy_Aggregate(bool async)
    {
        await base.OrderBy_Skip_GroupBy_Aggregate(async);

        AssertSql(
            """
@p='80'

SELECT AVG(CAST([o0].[OrderID] AS float))
FROM (
    SELECT [o].[OrderID], [o].[CustomerID]
    FROM [Orders] AS [o]
    ORDER BY [o].[OrderID]
    OFFSET @p ROWS
) AS [o0]
GROUP BY [o0].[CustomerID]
""");
    }

    public override async Task OrderBy_Take_GroupBy_Aggregate(bool async)
    {
        await base.OrderBy_Take_GroupBy_Aggregate(async);

        AssertSql(
            """
@p='500'

SELECT MIN([o0].[OrderID])
FROM (
    SELECT TOP(@p) [o].[OrderID], [o].[CustomerID]
    FROM [Orders] AS [o]
    ORDER BY [o].[OrderID]
) AS [o0]
GROUP BY [o0].[CustomerID]
""");
    }

    public override async Task OrderBy_Skip_Take_GroupBy_Aggregate(bool async)
    {
        await base.OrderBy_Skip_Take_GroupBy_Aggregate(async);

        AssertSql(
            """
@p='80'
@p1='500'

SELECT MAX([o0].[OrderID])
FROM (
    SELECT [o].[OrderID], [o].[CustomerID]
    FROM [Orders] AS [o]
    ORDER BY [o].[OrderID]
    OFFSET @p ROWS FETCH NEXT @p1 ROWS ONLY
) AS [o0]
GROUP BY [o0].[CustomerID]
""");
    }

    public override async Task Distinct_GroupBy_Aggregate(bool async)
    {
        await base.Distinct_GroupBy_Aggregate(async);

        AssertSql(
            """
SELECT [o0].[CustomerID] AS [Key], COUNT(*) AS [c]
FROM (
    SELECT DISTINCT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate]
    FROM [Orders] AS [o]
) AS [o0]
GROUP BY [o0].[CustomerID]
""");
    }

    public override async Task Anonymous_projection_Distinct_GroupBy_Aggregate(bool async)
    {
        await base.Anonymous_projection_Distinct_GroupBy_Aggregate(async);

        AssertSql(
            """
SELECT [o0].[EmployeeID] AS [Key], COUNT(*) AS [c]
FROM (
    SELECT DISTINCT [o].[OrderID], [o].[EmployeeID]
    FROM [Orders] AS [o]
) AS [o0]
GROUP BY [o0].[EmployeeID]
""");
    }

    public override async Task SelectMany_GroupBy_Aggregate(bool async)
    {
        await base.SelectMany_GroupBy_Aggregate(async);

        AssertSql(
            """
SELECT [o].[EmployeeID] AS [Key], COUNT(*) AS [c]
FROM [Customers] AS [c]
INNER JOIN [Orders] AS [o] ON [c].[CustomerID] = [o].[CustomerID]
GROUP BY [o].[EmployeeID]
""");
    }

    public override async Task Join_GroupBy_Aggregate(bool async)
    {
        await base.Join_GroupBy_Aggregate(async);

        AssertSql(
            """
SELECT [c].[CustomerID] AS [Key], AVG(CAST([o].[OrderID] AS float)) AS [Count]
FROM [Orders] AS [o]
INNER JOIN [Customers] AS [c] ON [o].[CustomerID] = [c].[CustomerID]
GROUP BY [c].[CustomerID]
""");
    }

    public override async Task GroupBy_required_navigation_member_Aggregate(bool async)
    {
        await base.GroupBy_required_navigation_member_Aggregate(async);

        AssertSql(
            """
SELECT [o0].[CustomerID] AS [CustomerId], COUNT(*) AS [Count]
FROM [Order Details] AS [o]
INNER JOIN [Orders] AS [o0] ON [o].[OrderID] = [o0].[OrderID]
GROUP BY [o0].[CustomerID]
""");
    }

    public override async Task Join_complex_GroupBy_Aggregate(bool async)
    {
        await base.Join_complex_GroupBy_Aggregate(async);

        AssertSql(
            """
@p='100'
@p1='10'
@p2='50'

SELECT [c0].[CustomerID] AS [Key], AVG(CAST([o0].[OrderID] AS float)) AS [Count]
FROM (
    SELECT TOP(@p) [o].[OrderID], [o].[CustomerID]
    FROM [Orders] AS [o]
    WHERE [o].[OrderID] < 10400
    ORDER BY [o].[OrderDate]
) AS [o0]
INNER JOIN (
    SELECT [c].[CustomerID]
    FROM [Customers] AS [c]
    WHERE [c].[CustomerID] NOT IN (N'DRACD', N'FOLKO')
    ORDER BY [c].[City]
    OFFSET @p1 ROWS FETCH NEXT @p2 ROWS ONLY
) AS [c0] ON [o0].[CustomerID] = [c0].[CustomerID]
GROUP BY [c0].[CustomerID]
""");
    }

    public override async Task GroupJoin_GroupBy_Aggregate(bool async)
    {
        await base.GroupJoin_GroupBy_Aggregate(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], AVG(CAST([o].[OrderID] AS float)) AS [Average]
FROM [Customers] AS [c]
LEFT JOIN [Orders] AS [o] ON [c].[CustomerID] = [o].[CustomerID]
WHERE [o].[OrderID] IS NOT NULL
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupJoin_GroupBy_Aggregate_2(bool async)
    {
        await base.GroupJoin_GroupBy_Aggregate_2(async);

        AssertSql(
            """
SELECT [c].[CustomerID] AS [Key], MAX([c].[City]) AS [Max]
FROM [Customers] AS [c]
LEFT JOIN [Orders] AS [o] ON [c].[CustomerID] = [o].[CustomerID]
GROUP BY [c].[CustomerID]
""");
    }

    public override async Task GroupJoin_GroupBy_Aggregate_3(bool async)
    {
        await base.GroupJoin_GroupBy_Aggregate_3(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], AVG(CAST([o].[OrderID] AS float)) AS [Average]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupJoin_GroupBy_Aggregate_4(bool async)
    {
        await base.GroupJoin_GroupBy_Aggregate_4(async);

        AssertSql(
            """
SELECT [c].[CustomerID] AS [Value], MAX([c].[City]) AS [Max]
FROM [Customers] AS [c]
LEFT JOIN [Orders] AS [o] ON [c].[CustomerID] = [o].[CustomerID]
GROUP BY [c].[CustomerID]
""");
    }

    public override async Task GroupJoin_GroupBy_Aggregate_5(bool async)
    {
        await base.GroupJoin_GroupBy_Aggregate_5(async);

        AssertSql(
            """
SELECT [o].[OrderID] AS [Value], AVG(CAST([o].[OrderID] AS float)) AS [Average]
FROM [Orders] AS [o]
GROUP BY [o].[OrderID]
""");
    }

    public override async Task GroupBy_optional_navigation_member_Aggregate(bool async)
    {
        await base.GroupBy_optional_navigation_member_Aggregate(async);

        AssertSql(
            """
SELECT [c].[Country], COUNT(*) AS [Count]
FROM [Orders] AS [o]
LEFT JOIN [Customers] AS [c] ON [o].[CustomerID] = [c].[CustomerID]
GROUP BY [c].[Country]
""");
    }

    public override async Task GroupJoin_complex_GroupBy_Aggregate(bool async)
    {
        await base.GroupJoin_complex_GroupBy_Aggregate(async);

        AssertSql(
            """
@p='10'
@p1='50'
@p2='100'

SELECT [o0].[CustomerID] AS [Key], AVG(CAST([o0].[OrderID] AS float)) AS [Count]
FROM (
    SELECT [c].[CustomerID]
    FROM [Customers] AS [c]
    WHERE [c].[CustomerID] NOT IN (N'DRACD', N'FOLKO')
    ORDER BY [c].[City]
    OFFSET @p ROWS FETCH NEXT @p1 ROWS ONLY
) AS [c0]
INNER JOIN (
    SELECT TOP(@p2) [o].[OrderID], [o].[CustomerID]
    FROM [Orders] AS [o]
    WHERE [o].[OrderID] < 10400
    ORDER BY [o].[OrderDate]
) AS [o0] ON [c0].[CustomerID] = [o0].[CustomerID]
WHERE [o0].[OrderID] > 10300
GROUP BY [o0].[CustomerID]
""");
    }

    public override async Task Self_join_GroupBy_Aggregate(bool async)
    {
        await base.Self_join_GroupBy_Aggregate(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], AVG(CAST([o0].[OrderID] AS float)) AS [Count]
FROM [Orders] AS [o]
INNER JOIN [Orders] AS [o0] ON [o].[OrderID] = [o0].[OrderID]
WHERE [o].[OrderID] < 10400
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_multi_navigation_members_Aggregate(bool async)
    {
        await base.GroupBy_multi_navigation_members_Aggregate(async);

        AssertSql(
            """
SELECT [o0].[CustomerID], [p].[ProductName], COUNT(*) AS [Count]
FROM [Order Details] AS [o]
INNER JOIN [Orders] AS [o0] ON [o].[OrderID] = [o0].[OrderID]
INNER JOIN [Products] AS [p] ON [o].[ProductID] = [p].[ProductID]
GROUP BY [o0].[CustomerID], [p].[ProductName]
""");
    }

    public override async Task Union_simple_groupby(bool async)
    {
        await base.Union_simple_groupby(async);

        AssertSql(
            """
SELECT [u].[City] AS [Key], COUNT(*) AS [Total]
FROM (
    SELECT [c].[CustomerID], [c].[Address], [c].[City], [c].[CompanyName], [c].[ContactName], [c].[ContactTitle], [c].[Country], [c].[Fax], [c].[Phone], [c].[PostalCode], [c].[Region]
    FROM [Customers] AS [c]
    WHERE [c].[ContactTitle] = N'Owner'
    UNION
    SELECT [c0].[CustomerID], [c0].[Address], [c0].[City], [c0].[CompanyName], [c0].[ContactName], [c0].[ContactTitle], [c0].[Country], [c0].[Fax], [c0].[Phone], [c0].[PostalCode], [c0].[Region]
    FROM [Customers] AS [c0]
    WHERE [c0].[City] = N'México D.F.'
) AS [u]
GROUP BY [u].[City]
""");
    }

    public override async Task Select_anonymous_GroupBy_Aggregate(bool async)
    {
        await base.Select_anonymous_GroupBy_Aggregate(async);

        AssertSql(
            """
SELECT MIN([o].[OrderDate]) AS [Min], MAX([o].[OrderDate]) AS [Max], ISNULL(SUM([o].[OrderID]), 0) AS [Sum], AVG(CAST([o].[OrderID] AS float)) AS [Avg]
FROM [Orders] AS [o]
WHERE [o].[OrderID] < 10300
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_principal_key_property_optimization(bool async)
    {
        await base.GroupBy_principal_key_property_optimization(async);

        AssertSql(
            """
SELECT [c].[CustomerID] AS [Key], COUNT(*) AS [Count]
FROM [Orders] AS [o]
LEFT JOIN [Customers] AS [c] ON [o].[CustomerID] = [c].[CustomerID]
GROUP BY [c].[CustomerID]
""");
    }

    public override async Task GroupBy_after_anonymous_projection_and_distinct_followed_by_another_anonymous_projection(bool async)
    {
        await base.GroupBy_after_anonymous_projection_and_distinct_followed_by_another_anonymous_projection(async);

        AssertSql(
            """
SELECT [o0].[CustomerID] AS [Key], COUNT(*) AS [Count]
FROM (
    SELECT DISTINCT [o].[CustomerID], [o].[OrderID]
    FROM [Orders] AS [o]
) AS [o0]
GROUP BY [o0].[CustomerID]
""");
    }

    public override async Task GroupBy_complex_key_aggregate(bool async)
    {
        await base.GroupBy_complex_key_aggregate(async);

        AssertSql(
            """
SELECT [s].[Key], COUNT(*) AS [Count]
FROM (
    SELECT SUBSTRING([c].[CustomerID], 0 + 1, 1) AS [Key]
    FROM [Orders] AS [o]
    LEFT JOIN [Customers] AS [c] ON [o].[CustomerID] = [c].[CustomerID]
) AS [s]
GROUP BY [s].[Key]
""");
    }

    public override async Task GroupBy_complex_key_aggregate_2(bool async)
    {
        await base.GroupBy_complex_key_aggregate_2(async);

        AssertSql(
            """
SELECT [o0].[Key] AS [Month], ISNULL(SUM([o0].[OrderID]), 0) AS [Total], (
    SELECT ISNULL(SUM([o1].[OrderID]), 0)
    FROM [Orders] AS [o1]
    WHERE DATEPART(month, [o1].[OrderDate]) = [o0].[Key] OR ([o1].[OrderDate] IS NULL AND [o0].[Key] IS NULL)) AS [Payment]
FROM (
    SELECT [o].[OrderID], DATEPART(month, [o].[OrderDate]) AS [Key]
    FROM [Orders] AS [o]
) AS [o0]
GROUP BY [o0].[Key]
""");
    }

    public override async Task Select_collection_of_scalar_before_GroupBy_aggregate(bool async)
    {
        await base.Select_collection_of_scalar_before_GroupBy_aggregate(async);

        AssertSql(
            """
SELECT [c].[City] AS [Key], COUNT(*) AS [Count]
FROM [Customers] AS [c]
GROUP BY [c].[City]
""");
    }

    public override async Task GroupBy_OrderBy_key(bool async)
    {
        await base.GroupBy_OrderBy_key(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], COUNT(*) AS [c]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
ORDER BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_OrderBy_count(bool async)
    {
        await base.GroupBy_OrderBy_count(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], COUNT(*) AS [Count]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
ORDER BY COUNT(*), [o].[CustomerID]
""");
    }

    public override async Task GroupBy_OrderBy_count_Select_sum(bool async)
    {
        await base.GroupBy_OrderBy_count_Select_sum(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], ISNULL(SUM([o].[OrderID]), 0) AS [Sum]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
ORDER BY COUNT(*), [o].[CustomerID]
""");
    }

    public override async Task GroupBy_aggregate_Contains(bool async)
    {
        await base.GroupBy_aggregate_Contains(async);

        AssertSql(
            """
SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate]
FROM [Orders] AS [o]
WHERE EXISTS (
    SELECT 1
    FROM [Orders] AS [o0]
    GROUP BY [o0].[CustomerID]
    HAVING COUNT(*) > 30 AND ([o0].[CustomerID] = [o].[CustomerID] OR ([o0].[CustomerID] IS NULL AND [o].[CustomerID] IS NULL)))
""");
    }

    public override async Task GroupBy_aggregate_Pushdown(bool async)
    {
        await base.GroupBy_aggregate_Pushdown(async);

        AssertSql(
            """
@p='20'
@p1='4'

SELECT [o0].[CustomerID]
FROM (
    SELECT TOP(@p) [o].[CustomerID]
    FROM [Orders] AS [o]
    GROUP BY [o].[CustomerID]
    HAVING COUNT(*) > 10
    ORDER BY [o].[CustomerID]
) AS [o0]
ORDER BY [o0].[CustomerID]
OFFSET @p1 ROWS
""");
    }

    public override async Task GroupBy_aggregate_using_grouping_key_Pushdown(bool async)
    {
        await base.GroupBy_aggregate_using_grouping_key_Pushdown(async);

        AssertSql(
            """
@p='20'
@p1='4'

SELECT [o0].[Key], [o0].[Max]
FROM (
    SELECT TOP(@p) [o].[CustomerID] AS [Key], MAX([o].[CustomerID]) AS [Max]
    FROM [Orders] AS [o]
    GROUP BY [o].[CustomerID]
    HAVING COUNT(*) > 10
    ORDER BY [o].[CustomerID]
) AS [o0]
ORDER BY [o0].[Key]
OFFSET @p1 ROWS
""");
    }

    public override async Task GroupBy_aggregate_Pushdown_followed_by_projecting_Length(bool async)
    {
        await base.GroupBy_aggregate_Pushdown_followed_by_projecting_Length(async);

        AssertSql(
            """
@p='20'
@p1='4'

SELECT CAST(LEN([o0].[CustomerID]) AS int)
FROM (
    SELECT TOP(@p) [o].[CustomerID]
    FROM [Orders] AS [o]
    GROUP BY [o].[CustomerID]
    HAVING COUNT(*) > 10
    ORDER BY [o].[CustomerID]
) AS [o0]
ORDER BY [o0].[CustomerID]
OFFSET @p1 ROWS
""");
    }

    public override async Task GroupBy_aggregate_Pushdown_followed_by_projecting_constant(bool async)
    {
        await base.GroupBy_aggregate_Pushdown_followed_by_projecting_constant(async);

        AssertSql(
            """
@p='20'
@p1='4'

SELECT 5
FROM (
    SELECT TOP(@p) [o].[CustomerID]
    FROM [Orders] AS [o]
    GROUP BY [o].[CustomerID]
    HAVING COUNT(*) > 10
    ORDER BY [o].[CustomerID]
) AS [o0]
ORDER BY [o0].[CustomerID]
OFFSET @p1 ROWS
""");
    }

    public override async Task GroupBy_filter_key(bool async)
    {
        await base.GroupBy_filter_key(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], COUNT(*) AS [c]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
HAVING [o].[CustomerID] = N'ALFKI'
""");
    }

    public override async Task GroupBy_filter_count(bool async)
    {
        await base.GroupBy_filter_count(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], COUNT(*) AS [Count]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
HAVING COUNT(*) > 4
""");
    }

    public override async Task GroupBy_count_filter(bool async)
    {
        await base.GroupBy_count_filter(async);

        AssertSql(
            """
SELECT [o0].[Key] AS [Name], COUNT(*) AS [Count]
FROM (
    SELECT N'Order' AS [Key]
    FROM [Orders] AS [o]
) AS [o0]
GROUP BY [o0].[Key]
HAVING COUNT(*) > 0
""");
    }

    public override async Task GroupBy_filter_count_OrderBy_count_Select_sum(bool async)
    {
        await base.GroupBy_filter_count_OrderBy_count_Select_sum(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], COUNT(*) AS [Count], ISNULL(SUM([o].[OrderID]), 0) AS [Sum]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
HAVING COUNT(*) > 4
ORDER BY COUNT(*), [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Aggregate_Join(bool async)
    {
        await base.GroupBy_Aggregate_Join(async);

        AssertSql(
            """
SELECT [c].[CustomerID], [c].[Address], [c].[City], [c].[CompanyName], [c].[ContactName], [c].[ContactTitle], [c].[Country], [c].[Fax], [c].[Phone], [c].[PostalCode], [c].[Region], [o1].[OrderID], [o1].[CustomerID], [o1].[EmployeeID], [o1].[OrderDate]
FROM (
    SELECT [o].[CustomerID], MAX([o].[OrderID]) AS [LastOrderID]
    FROM [Orders] AS [o]
    GROUP BY [o].[CustomerID]
    HAVING COUNT(*) > 5
) AS [o0]
INNER JOIN [Customers] AS [c] ON [o0].[CustomerID] = [c].[CustomerID]
INNER JOIN [Orders] AS [o1] ON [o0].[LastOrderID] = [o1].[OrderID]
""");
    }

    public override async Task GroupBy_Aggregate_Join_converted_from_SelectMany(bool async)
    {
        await base.GroupBy_Aggregate_Join_converted_from_SelectMany(async);

        AssertSql(
            """
SELECT [c].[CustomerID], [c].[Address], [c].[City], [c].[CompanyName], [c].[ContactName], [c].[ContactTitle], [c].[Country], [c].[Fax], [c].[Phone], [c].[PostalCode], [c].[Region]
FROM [Customers] AS [c]
INNER JOIN (
    SELECT [o].[CustomerID]
    FROM [Orders] AS [o]
    GROUP BY [o].[CustomerID]
    HAVING COUNT(*) > 5
) AS [o0] ON [c].[CustomerID] = [o0].[CustomerID]
""");
    }

    public override async Task GroupBy_Aggregate_LeftJoin_converted_from_SelectMany(bool async)
    {
        await base.GroupBy_Aggregate_LeftJoin_converted_from_SelectMany(async);

        AssertSql(
            """
SELECT [c].[CustomerID], [c].[Address], [c].[City], [c].[CompanyName], [c].[ContactName], [c].[ContactTitle], [c].[Country], [c].[Fax], [c].[Phone], [c].[PostalCode], [c].[Region]
FROM [Customers] AS [c]
LEFT JOIN (
    SELECT [o].[CustomerID]
    FROM [Orders] AS [o]
    GROUP BY [o].[CustomerID]
    HAVING COUNT(*) > 5
) AS [o0] ON [c].[CustomerID] = [o0].[CustomerID]
""");
    }

    public override async Task Join_GroupBy_Aggregate_multijoins(bool async)
    {
        await base.Join_GroupBy_Aggregate_multijoins(async);

        AssertSql(
            """
SELECT [c].[CustomerID], [c].[Address], [c].[City], [c].[CompanyName], [c].[ContactName], [c].[ContactTitle], [c].[Country], [c].[Fax], [c].[Phone], [c].[PostalCode], [c].[Region], [o1].[OrderID], [o1].[CustomerID], [o1].[EmployeeID], [o1].[OrderDate]
FROM [Customers] AS [c]
INNER JOIN (
    SELECT [o].[CustomerID], MAX([o].[OrderID]) AS [LastOrderID]
    FROM [Orders] AS [o]
    GROUP BY [o].[CustomerID]
    HAVING COUNT(*) > 5
) AS [o0] ON [c].[CustomerID] = [o0].[CustomerID]
INNER JOIN [Orders] AS [o1] ON [o0].[LastOrderID] = [o1].[OrderID]
""");
    }

    public override async Task Join_GroupBy_Aggregate_single_join(bool async)
    {
        await base.Join_GroupBy_Aggregate_single_join(async);

        AssertSql(
            """
SELECT [c].[CustomerID], [c].[Address], [c].[City], [c].[CompanyName], [c].[ContactName], [c].[ContactTitle], [c].[Country], [c].[Fax], [c].[Phone], [c].[PostalCode], [c].[Region], [o0].[LastOrderID]
FROM [Customers] AS [c]
INNER JOIN (
    SELECT [o].[CustomerID], MAX([o].[OrderID]) AS [LastOrderID]
    FROM [Orders] AS [o]
    GROUP BY [o].[CustomerID]
    HAVING COUNT(*) > 5
) AS [o0] ON [c].[CustomerID] = [o0].[CustomerID]
""");
    }

    public override async Task Join_GroupBy_Aggregate_with_another_join(bool async)
    {
        await base.Join_GroupBy_Aggregate_with_another_join(async);

        AssertSql(
            """
SELECT [c].[CustomerID], [c].[Address], [c].[City], [c].[CompanyName], [c].[ContactName], [c].[ContactTitle], [c].[Country], [c].[Fax], [c].[Phone], [c].[PostalCode], [c].[Region], [o0].[LastOrderID], [o1].[OrderID]
FROM [Customers] AS [c]
INNER JOIN (
    SELECT [o].[CustomerID], MAX([o].[OrderID]) AS [LastOrderID]
    FROM [Orders] AS [o]
    GROUP BY [o].[CustomerID]
    HAVING COUNT(*) > 5
) AS [o0] ON [c].[CustomerID] = [o0].[CustomerID]
INNER JOIN [Orders] AS [o1] ON [c].[CustomerID] = [o1].[CustomerID]
""");
    }

    public override async Task Join_GroupBy_Aggregate_distinct_single_join(bool async)
    {
        await base.Join_GroupBy_Aggregate_distinct_single_join(async);

        AssertSql(
            """
SELECT [c].[CustomerID], [c].[Address], [c].[City], [c].[CompanyName], [c].[ContactName], [c].[ContactTitle], [c].[Country], [c].[Fax], [c].[Phone], [c].[PostalCode], [c].[Region], [o1].[LastOrderID]
FROM [Customers] AS [c]
INNER JOIN (
    SELECT DISTINCT [o0].[CustomerID], MAX([o0].[OrderID]) AS [LastOrderID]
    FROM (
        SELECT [o].[OrderID], [o].[CustomerID], DATEPART(year, [o].[OrderDate]) AS [Year]
        FROM [Orders] AS [o]
    ) AS [o0]
    GROUP BY [o0].[CustomerID], [o0].[Year]
    HAVING COUNT(*) > 5
) AS [o1] ON [c].[CustomerID] = [o1].[CustomerID]
""");
    }

    public override async Task Join_GroupBy_Aggregate_with_left_join(bool async)
    {
        await base.Join_GroupBy_Aggregate_with_left_join(async);

        AssertSql(
            """
SELECT [c].[CustomerID], [c].[Address], [c].[City], [c].[CompanyName], [c].[ContactName], [c].[ContactTitle], [c].[Country], [c].[Fax], [c].[Phone], [c].[PostalCode], [c].[Region], [o0].[LastOrderID]
FROM [Customers] AS [c]
LEFT JOIN (
    SELECT [o].[CustomerID], MAX([o].[OrderID]) AS [LastOrderID]
    FROM [Orders] AS [o]
    GROUP BY [o].[CustomerID]
    HAVING COUNT(*) > 5
) AS [o0] ON [c].[CustomerID] = [o0].[CustomerID]
WHERE [c].[CustomerID] LIKE N'A%'
""");
    }

    public override async Task Join_GroupBy_Aggregate_in_subquery(bool async)
    {
        await base.Join_GroupBy_Aggregate_in_subquery(async);

        AssertSql(
            """
SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate], [s].[CustomerID], [s].[Address], [s].[City], [s].[CompanyName], [s].[ContactName], [s].[ContactTitle], [s].[Country], [s].[Fax], [s].[Phone], [s].[PostalCode], [s].[Region]
FROM [Orders] AS [o]
INNER JOIN (
    SELECT [c].[CustomerID], [c].[Address], [c].[City], [c].[CompanyName], [c].[ContactName], [c].[ContactTitle], [c].[Country], [c].[Fax], [c].[Phone], [c].[PostalCode], [c].[Region]
    FROM [Customers] AS [c]
    INNER JOIN (
        SELECT [o0].[CustomerID]
        FROM [Orders] AS [o0]
        GROUP BY [o0].[CustomerID]
        HAVING COUNT(*) > 5
    ) AS [o1] ON [c].[CustomerID] = [o1].[CustomerID]
) AS [s] ON [o].[CustomerID] = [s].[CustomerID]
WHERE [o].[OrderID] < 10400
""");
    }

    public override async Task Join_GroupBy_Aggregate_on_key(bool async)
    {
        await base.Join_GroupBy_Aggregate_on_key(async);

        AssertSql(
            """
SELECT [c].[CustomerID], [c].[Address], [c].[City], [c].[CompanyName], [c].[ContactName], [c].[ContactTitle], [c].[Country], [c].[Fax], [c].[Phone], [c].[PostalCode], [c].[Region], [o0].[LastOrderID]
FROM [Customers] AS [c]
INNER JOIN (
    SELECT [o].[CustomerID] AS [Key], MAX([o].[OrderID]) AS [LastOrderID]
    FROM [Orders] AS [o]
    GROUP BY [o].[CustomerID]
    HAVING COUNT(*) > 5
) AS [o0] ON [c].[CustomerID] = [o0].[Key]
""");
    }

    public override async Task GroupBy_with_result_selector(bool async)
    {
        await base.GroupBy_with_result_selector(async);

        AssertSql(
            """
SELECT ISNULL(SUM([o].[OrderID]), 0) AS [Sum], MIN([o].[OrderID]) AS [Min], MAX([o].[OrderID]) AS [Max], AVG(CAST([o].[OrderID] AS float)) AS [Avg]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Sum_constant(bool async)
    {
        await base.GroupBy_Sum_constant(async);

        AssertSql(
            """
SELECT ISNULL(SUM(1), 0)
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Sum_constant_cast(bool async)
    {
        await base.GroupBy_Sum_constant_cast(async);

        AssertSql(
            """
SELECT ISNULL(SUM(CAST(1 AS bigint)), CAST(0 AS bigint))
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task Distinct_GroupBy_OrderBy_key(bool async)
    {
        await base.Distinct_GroupBy_OrderBy_key(async);

        AssertSql(
            """
SELECT [o0].[CustomerID] AS [Key], COUNT(*) AS [c]
FROM (
    SELECT DISTINCT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate]
    FROM [Orders] AS [o]
) AS [o0]
GROUP BY [o0].[CustomerID]
ORDER BY [o0].[CustomerID]
""");
    }

    public override async Task Select_nested_collection_with_groupby(bool async)
    {
        await base.Select_nested_collection_with_groupby(async);

        AssertSql(
            """
SELECT CASE
    WHEN EXISTS (
        SELECT 1
        FROM [Orders] AS [o]
        WHERE [c].[CustomerID] = [o].[CustomerID]) THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END, [c].[CustomerID], [o1].[OrderID]
FROM [Customers] AS [c]
OUTER APPLY (
    SELECT [o0].[OrderID]
    FROM [Orders] AS [o0]
    WHERE [c].[CustomerID] = [o0].[CustomerID]
    GROUP BY [o0].[OrderID]
) AS [o1]
WHERE [c].[CustomerID] LIKE N'F%'
ORDER BY [c].[CustomerID]
""");
    }

    public override async Task Select_uncorrelated_collection_with_groupby_works(bool async)
    {
        await base.Select_uncorrelated_collection_with_groupby_works(async);

        AssertSql(
            """
SELECT [c].[CustomerID], [o0].[OrderID]
FROM [Customers] AS [c]
OUTER APPLY (
    SELECT [o].[OrderID]
    FROM [Orders] AS [o]
    GROUP BY [o].[OrderID]
) AS [o0]
WHERE [c].[CustomerID] LIKE N'A%'
ORDER BY [c].[CustomerID]
""");
    }

    public override async Task Select_uncorrelated_collection_with_groupby_multiple_collections_work(bool async)
    {
        await base.Select_uncorrelated_collection_with_groupby_multiple_collections_work(async);

        AssertSql(
            """
SELECT [o].[OrderID], [p1].[ProductID], [p2].[c], [p2].[ProductID]
FROM [Orders] AS [o]
OUTER APPLY (
    SELECT [p].[ProductID]
    FROM [Products] AS [p]
    GROUP BY [p].[ProductID]
) AS [p1]
OUTER APPLY (
    SELECT COUNT(*) AS [c], [p0].[ProductID]
    FROM [Products] AS [p0]
    GROUP BY [p0].[ProductID]
) AS [p2]
WHERE [o].[CustomerID] LIKE N'A%'
ORDER BY [o].[OrderID], [p1].[ProductID]
""");
    }

    public override async Task Select_GroupBy_All(bool async)
    {
        await base.Select_GroupBy_All(async);

        AssertSql(
            """
SELECT CASE
    WHEN NOT EXISTS (
        SELECT 1
        FROM [Orders] AS [o]
        GROUP BY [o].[CustomerID]
        HAVING [o].[CustomerID] <> N'ALFKI' OR [o].[CustomerID] IS NULL) THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END
""");
    }

    public override async Task GroupBy_Where_Average(bool async)
    {
        await base.GroupBy_Where_Average(async);

        AssertSql(
            """
SELECT AVG(CASE
    WHEN [o].[OrderID] < 10300 THEN CAST([o].[OrderID] AS float)
END)
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Where_Count(bool async)
    {
        await base.GroupBy_Where_Count(async);

        AssertSql(
            """
SELECT COUNT(CASE
    WHEN [o].[OrderID] < 10300 THEN 1
END)
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Where_LongCount(bool async)
    {
        await base.GroupBy_Where_LongCount(async);

        AssertSql(
            """
SELECT COUNT_BIG(CASE
    WHEN [o].[OrderID] < 10300 THEN 1
END)
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Where_Max(bool async)
    {
        await base.GroupBy_Where_Max(async);

        AssertSql(
            """
SELECT MAX(CASE
    WHEN [o].[OrderID] < 10300 THEN [o].[OrderID]
END)
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Where_Min(bool async)
    {
        await base.GroupBy_Where_Min(async);

        AssertSql(
            """
SELECT MIN(CASE
    WHEN [o].[OrderID] < 10300 THEN [o].[OrderID]
END)
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Where_Sum(bool async)
    {
        await base.GroupBy_Where_Sum(async);

        AssertSql(
            """
SELECT ISNULL(SUM(CASE
    WHEN [o].[OrderID] < 10300 THEN [o].[OrderID]
END), 0)
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Where_Count_with_predicate(bool async)
    {
        await base.GroupBy_Where_Count_with_predicate(async);

        AssertSql(
            """
SELECT COUNT(CASE
    WHEN [o].[OrderID] < 10300 AND [o].[OrderDate] IS NOT NULL AND DATEPART(year, [o].[OrderDate]) = 1997 THEN 1
END)
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Where_Where_Count(bool async)
    {
        await base.GroupBy_Where_Where_Count(async);

        AssertSql(
            """
SELECT COUNT(CASE
    WHEN [o].[OrderID] < 10300 AND [o].[OrderDate] IS NOT NULL AND DATEPART(year, [o].[OrderDate]) = 1997 THEN 1
END)
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Where_Select_Where_Count(bool async)
    {
        await base.GroupBy_Where_Select_Where_Count(async);

        AssertSql(
            """
SELECT COUNT(CASE
    WHEN [o].[OrderID] < 10300 AND [o].[OrderDate] IS NOT NULL AND DATEPART(year, [o].[OrderDate]) = 1997 THEN 1
END)
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Where_Select_Where_Select_Min(bool async)
    {
        await base.GroupBy_Where_Select_Where_Select_Min(async);

        AssertSql(
            """
SELECT MIN(CASE
    WHEN [o].[OrderID] < 10300 AND [o].[OrderDate] IS NOT NULL AND DATEPART(year, [o].[OrderDate]) = 1997 THEN [o].[OrderID]
END)
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_multiple_Count_with_predicate(bool async)
    {
        await base.GroupBy_multiple_Count_with_predicate(async);

        AssertSql(
            """
SELECT [o].[CustomerID], COUNT(*) AS [All], COUNT(CASE
    WHEN [o].[OrderID] < 11000 THEN 1
END) AS [TenK], COUNT(CASE
    WHEN [o].[OrderID] < 12000 THEN 1
END) AS [EleventK]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_multiple_Sum_with_conditional_projection(bool async)
    {
        await base.GroupBy_multiple_Sum_with_conditional_projection(async);

        AssertSql(
            """
SELECT [o].[CustomerID], ISNULL(SUM(CASE
    WHEN [o].[OrderID] < 11000 THEN [o].[OrderID]
    ELSE 0
END), 0) AS [TenK], ISNULL(SUM(CASE
    WHEN [o].[OrderID] >= 11000 THEN [o].[OrderID]
    ELSE 0
END), 0) AS [EleventK]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_multiple_Sum_with_Select_conditional_projection(bool async)
    {
        await base.GroupBy_multiple_Sum_with_Select_conditional_projection(async);

        AssertSql(
            """
SELECT [o].[CustomerID], ISNULL(SUM(CASE
    WHEN [o].[OrderID] < 11000 THEN [o].[OrderID]
    ELSE 0
END), 0) AS [TenK], ISNULL(SUM(CASE
    WHEN [o].[OrderID] >= 11000 THEN [o].[OrderID]
    ELSE 0
END), 0) AS [EleventK]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Key_as_part_of_element_selector(bool async)
    {
        await base.GroupBy_Key_as_part_of_element_selector(async);

        AssertSql(
            """
SELECT [o].[OrderID] AS [Key], AVG(CAST([o].[OrderID] AS float)) AS [Avg], MAX([o].[OrderDate]) AS [Max]
FROM [Orders] AS [o]
GROUP BY [o].[OrderID]
""");
    }

    public override async Task GroupBy_composite_Key_as_part_of_element_selector(bool async)
    {
        await base.GroupBy_composite_Key_as_part_of_element_selector(async);

        AssertSql(
            """
SELECT [o].[OrderID], [o].[CustomerID], AVG(CAST([o].[OrderID] AS float)) AS [Avg], MAX([o].[OrderDate]) AS [Max]
FROM [Orders] AS [o]
GROUP BY [o].[OrderID], [o].[CustomerID]
""");
    }

    public override async Task GroupBy_with_aggregate_through_navigation_property(bool async)
    {
        await base.GroupBy_with_aggregate_through_navigation_property(async);

        AssertSql(
            """
SELECT MAX([c].[Region]) AS [max]
FROM [Orders] AS [o]
LEFT JOIN [Customers] AS [c] ON [o].[CustomerID] = [c].[CustomerID]
GROUP BY [o].[EmployeeID]
""");
    }

    public override async Task GroupBy_multiple_aggregates_sharing_same_navigation(bool async)
    {
        await base.GroupBy_multiple_aggregates_sharing_same_navigation(async);

        AssertSql(
            """
SELECT [o].[EmployeeID] AS [Key], ISNULL(SUM(CASE
    WHEN [c].[City] = N'London' THEN 1
    ELSE 0
END), 0) AS [Londons], ISNULL(SUM(CASE
    WHEN [c].[City] = N'Berlin' THEN 1
    ELSE 0
END), 0) AS [Berlins], ISNULL(SUM([o].[OrderID]), 0) AS [Total], COUNT(*) AS [Count]
FROM [Orders] AS [o]
LEFT JOIN [Customers] AS [c] ON [o].[CustomerID] = [c].[CustomerID]
GROUP BY [o].[EmployeeID]
""");
    }

    public override async Task GroupBy_aggregate_through_two_level_navigation(bool async)
    {
        await base.GroupBy_aggregate_through_two_level_navigation(async);

        AssertSql(
            """
SELECT [o].[ProductID] AS [Key], ISNULL(SUM(CASE
    WHEN [c].[City] = N'London' THEN 1
    ELSE 0
END), 0) AS [Londons]
FROM [Order Details] AS [o]
INNER JOIN [Orders] AS [o0] ON [o].[OrderID] = [o0].[OrderID]
LEFT JOIN [Customers] AS [c] ON [o0].[CustomerID] = [c].[CustomerID]
GROUP BY [o].[ProductID]
""");
    }

    public override async Task GroupBy_Count_with_predicate_through_navigation_property(bool async)
    {
        await base.GroupBy_Count_with_predicate_through_navigation_property(async);

        AssertSql(
            """
SELECT [o].[EmployeeID] AS [Key], COUNT(CASE
    WHEN [c].[City] = N'London' THEN 1
END) AS [Londons]
FROM [Orders] AS [o]
LEFT JOIN [Customers] AS [c] ON [o].[CustomerID] = [c].[CustomerID]
GROUP BY [o].[EmployeeID]
""");
    }

    public override async Task GroupBy_Any_with_predicate(bool async)
    {
        await base.GroupBy_Any_with_predicate(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], CASE
    WHEN COUNT_BIG(CASE
        WHEN [o].[OrderID] > 10500 THEN 1
    END) > CAST(0 AS bigint) THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END AS [AnyBig]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_All_with_predicate(bool async)
    {
        await base.GroupBy_All_with_predicate(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], ~CAST(COUNT_BIG(CASE
    WHEN [o].[OrderID] > 10500 THEN NULL
    ELSE 1
END) ^ CAST(0 AS bigint) AS bit) AS [AllBig]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Any_without_predicate(bool async)
    {
        await base.GroupBy_Any_without_predicate(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], CAST(1 AS bit) AS [HasAny]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Any_guarding_aggregate_expression(bool async)
    {
        await base.GroupBy_Any_guarding_aggregate_expression(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], ISNULL(SUM([o].[OrderID]), 0) / COUNT(*) AS [Average]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Any_with_predicate_and_other_aggregate(bool async)
    {
        await base.GroupBy_Any_with_predicate_and_other_aggregate(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], ISNULL(SUM([o].[OrderID]), 0) AS [Total], CASE
    WHEN COUNT_BIG(CASE
        WHEN [o].[OrderID] > 10500 THEN 1
    END) > CAST(0 AS bigint) THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END AS [AnyBig]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Any_with_predicate_guarding_nullable_Sum(bool async)
    {
        await base.GroupBy_Any_with_predicate_guarding_nullable_Sum(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], CASE
    WHEN COUNT_BIG([o].[EmployeeID]) > CAST(0 AS bigint) THEN ISNULL(SUM([o].[EmployeeID]), 0)
END AS [Employees]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Any_with_nullable_predicate(bool async)
    {
        await base.GroupBy_Any_with_nullable_predicate(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], CASE
    WHEN COUNT_BIG(CASE
        WHEN [o].[EmployeeID] > 5 THEN 1
    END) > CAST(0 AS bigint) THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END AS [AnySenior]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_All_with_nullable_predicate(bool async)
    {
        await base.GroupBy_All_with_nullable_predicate(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], ~CAST(COUNT_BIG(CASE
    WHEN [o].[EmployeeID] > 5 THEN NULL
    ELSE 1
END) ^ CAST(0 AS bigint) AS bit) AS [AllSenior]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Select_Distinct_Any_with_nullable_element(bool async)
    {
        await base.GroupBy_Select_Distinct_Any_with_nullable_element(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], COUNT(DISTINCT ([o].[EmployeeID])) AS [Employees], CASE
    WHEN EXISTS (
        SELECT 1
        FROM [Orders] AS [o0]
        WHERE ([o].[CustomerID] = [o0].[CustomerID] OR ([o].[CustomerID] IS NULL AND [o0].[CustomerID] IS NULL)) AND [o0].[EmployeeID] IS NULL) THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END AS [AnyUnassigned]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Where_Any_over_grouping_element(bool async)
    {
        await base.GroupBy_Where_Any_over_grouping_element(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], CASE
    WHEN COUNT_BIG(CASE
        WHEN [o].[OrderID] > 10500 THEN 1
    END) > CAST(0 AS bigint) THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END AS [AnyBig]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Where_quantifiers_over_empty_filtered_grouping_element(bool async)
    {
        await base.GroupBy_Where_quantifiers_over_empty_filtered_grouping_element(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], CASE
    WHEN COUNT_BIG(CASE
        WHEN [o].[OrderID] > 999999 THEN 1
    END) > CAST(0 AS bigint) THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END AS [Any], ~CAST(COUNT_BIG(CASE
    WHEN [o].[OrderID] > 999999 THEN CASE
        WHEN [o].[OrderID] > 0 THEN NULL
        ELSE 1
    END
END) ^ CAST(0 AS bigint) AS bit) AS [All]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Any_with_predicate_through_navigation_property(bool async)
    {
        await base.GroupBy_Any_with_predicate_through_navigation_property(async);

        AssertSql(
            """
SELECT [o].[EmployeeID] AS [Key], CASE
    WHEN COUNT_BIG(CASE
        WHEN [c].[City] = N'London' THEN 1
    END) > CAST(0 AS bigint) THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END AS [Londons]
FROM [Orders] AS [o]
LEFT JOIN [Customers] AS [c] ON [o].[CustomerID] = [c].[CustomerID]
GROUP BY [o].[EmployeeID]
""");
    }

    public override async Task GroupBy_All_with_predicate_through_navigation_property(bool async)
    {
        await base.GroupBy_All_with_predicate_through_navigation_property(async);

        AssertSql(
            """
SELECT [o].[EmployeeID] AS [Key], ~CAST(COUNT_BIG(CASE
    WHEN [c].[City] = N'London' THEN NULL
    ELSE 1
END) ^ CAST(0 AS bigint) AS bit) AS [Londons]
FROM [Orders] AS [o]
LEFT JOIN [Customers] AS [c] ON [o].[CustomerID] = [c].[CustomerID]
GROUP BY [o].[EmployeeID]
""");
    }

    public override async Task GroupBy_Queryable_Any_with_predicate_through_navigation_property(bool async)
    {
        await base.GroupBy_Queryable_Any_with_predicate_through_navigation_property(async);

        AssertSql(
            """
SELECT [o].[EmployeeID] AS [Key], CASE
    WHEN COUNT_BIG(CASE
        WHEN [c].[City] = N'London' THEN 1
    END) > CAST(0 AS bigint) THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END AS [Londons]
FROM [Orders] AS [o]
LEFT JOIN [Customers] AS [c] ON [o].[CustomerID] = [c].[CustomerID]
GROUP BY [o].[EmployeeID]
""");
    }

    public override async Task GroupBy_Queryable_All_with_predicate_through_navigation_property(bool async)
    {
        await base.GroupBy_Queryable_All_with_predicate_through_navigation_property(async);

        AssertSql(
            """
SELECT [o].[EmployeeID] AS [Key], ~CAST(COUNT_BIG(CASE
    WHEN [c].[City] = N'London' THEN NULL
    ELSE 1
END) ^ CAST(0 AS bigint) AS bit) AS [Londons]
FROM [Orders] AS [o]
LEFT JOIN [Customers] AS [c] ON [o].[CustomerID] = [c].[CustomerID]
GROUP BY [o].[EmployeeID]
""");
    }

    public override async Task GroupBy_Any_and_aggregate_through_navigation_property(bool async)
    {
        await base.GroupBy_Any_and_aggregate_through_navigation_property(async);

        AssertSql(
            """
SELECT [o].[EmployeeID] AS [Key], CAST(1 AS bit) AS [HasOrders], COUNT(CASE
    WHEN [c].[City] = N'London' THEN 1
END) AS [Londons]
FROM [Orders] AS [o]
LEFT JOIN [Customers] AS [c] ON [o].[CustomerID] = [c].[CustomerID]
GROUP BY [o].[EmployeeID]
""");
    }

    public override async Task GroupBy_All_and_aggregate_through_navigation_property(bool async)
    {
        await base.GroupBy_All_and_aggregate_through_navigation_property(async);

        AssertSql(
            """
SELECT [o].[EmployeeID] AS [Key], ~CAST(COUNT_BIG(CASE
    WHEN [o].[OrderID] > 10250 THEN NULL
    ELSE 1
END) ^ CAST(0 AS bigint) AS bit) AS [AllLate], COUNT(CASE
    WHEN [c].[City] = N'London' THEN 1
END) AS [Londons]
FROM [Orders] AS [o]
LEFT JOIN [Customers] AS [c] ON [o].[CustomerID] = [c].[CustomerID]
GROUP BY [o].[EmployeeID]
""");
    }

    public override async Task GroupBy_multiple_aggregates_with_Any_and_All_sharing_same_navigation(bool async)
    {
        await base.GroupBy_multiple_aggregates_with_Any_and_All_sharing_same_navigation(async);

        AssertSql(
            """
SELECT [o].[EmployeeID] AS [Key], MAX([c].[Region]) AS [Region], CASE
    WHEN COUNT_BIG(CASE
        WHEN [c].[City] = N'London' THEN 1
    END) > CAST(0 AS bigint) THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END AS [AnyLondon], ~CAST(COUNT_BIG(CASE
    WHEN [c].[City] = N'London' THEN NULL
    ELSE 1
END) ^ CAST(0 AS bigint) AS bit) AS [AllLondon], COUNT(*) AS [Count]
FROM [Orders] AS [o]
LEFT JOIN [Customers] AS [c] ON [o].[CustomerID] = [c].[CustomerID]
GROUP BY [o].[EmployeeID]
""");
    }

    public override async Task GroupBy_Any_through_two_level_navigation(bool async)
    {
        await base.GroupBy_Any_through_two_level_navigation(async);

        AssertSql(
            """
SELECT [o].[ProductID] AS [Key], CASE
    WHEN COUNT_BIG(CASE
        WHEN [c].[City] = N'London' THEN 1
    END) > CAST(0 AS bigint) THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END AS [Londons]
FROM [Order Details] AS [o]
INNER JOIN [Orders] AS [o0] ON [o].[OrderID] = [o0].[OrderID]
LEFT JOIN [Customers] AS [c] ON [o0].[CustomerID] = [c].[CustomerID]
GROUP BY [o].[ProductID]
""");
    }

    public override async Task GroupBy_key_and_Any_through_same_navigation(bool async)
    {
        await base.GroupBy_key_and_Any_through_same_navigation(async);

        AssertSql(
            """
SELECT [c].[City] AS [Key], CASE
    WHEN COUNT_BIG(CASE
        WHEN [c].[City] = N'London' THEN 1
    END) > CAST(0 AS bigint) THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END AS [Londons]
FROM [Orders] AS [o]
LEFT JOIN [Customers] AS [c] ON [o].[CustomerID] = [c].[CustomerID]
GROUP BY [c].[City]
""");
    }

    public override async Task GroupBy_Any_through_navigation_in_intermediate_projection(bool async)
    {
        await base.GroupBy_Any_through_navigation_in_intermediate_projection(async);

        AssertSql(
            """
SELECT [o].[EmployeeID] AS [Key], CASE
    WHEN COUNT_BIG(CASE
        WHEN [c].[City] = N'London' THEN 1
    END) > CAST(0 AS bigint) THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END AS [Londons]
FROM [Orders] AS [o]
LEFT JOIN [Customers] AS [c] ON [o].[CustomerID] = [c].[CustomerID]
GROUP BY [o].[EmployeeID]
""");
    }

    public override async Task GroupBy_key_and_aggregate_through_same_navigation(bool async)
    {
        await base.GroupBy_key_and_aggregate_through_same_navigation(async);

        AssertSql(
            """
SELECT [c].[City] AS [Key], COUNT(CASE
    WHEN [c].[City] = N'London' THEN 1
END) AS [Londons]
FROM [Orders] AS [o]
LEFT JOIN [Customers] AS [c] ON [o].[CustomerID] = [c].[CustomerID]
GROUP BY [c].[City]
""");
    }

    public override async Task GroupBy_aggregate_through_navigation_in_intermediate_projection(bool async)
    {
        await base.GroupBy_aggregate_through_navigation_in_intermediate_projection(async);

        AssertSql(
            """
SELECT [o].[EmployeeID] AS [Key], ISNULL(SUM(CASE
    WHEN [c].[City] = N'London' THEN 1
    ELSE 0
END), 0) AS [Londons]
FROM [Orders] AS [o]
LEFT JOIN [Customers] AS [c] ON [o].[CustomerID] = [c].[CustomerID]
GROUP BY [o].[EmployeeID]
""");
    }

    public override async Task GroupBy_aggregate_through_navigation_with_distinct_count(bool async)
    {
        await base.GroupBy_aggregate_through_navigation_with_distinct_count(async);

        AssertSql(
            """
SELECT [o].[EmployeeID] AS [Key], MAX([c].[Region]) AS [Region], COUNT(CASE
    WHEN [c].[City] = N'London' THEN 1
END) AS [Londons], COUNT(DISTINCT ([o].[CustomerID])) AS [Customers]
FROM [Orders] AS [o]
LEFT JOIN [Customers] AS [c] ON [o].[CustomerID] = [c].[CustomerID]
GROUP BY [o].[EmployeeID]
""");
    }

    public override async Task GroupBy_aggregate_through_navigation_with_select_then_aggregate(bool async)
    {
        await base.GroupBy_aggregate_through_navigation_with_select_then_aggregate(async);

        AssertSql(
            """
SELECT [o].[OrderID] AS [Key], MAX([p].[UnitsInStock]) AS [MaxStock], ISNULL(SUM(CAST([p].[UnitsInStock] AS int)), 0) AS [Stock]
FROM [Order Details] AS [o]
INNER JOIN [Products] AS [p] ON [o].[ProductID] = [p].[ProductID]
GROUP BY [o].[OrderID]
""");
    }

    public override async Task GroupBy_aggregate_through_navigation_with_where_then_count(bool async)
    {
        await base.GroupBy_aggregate_through_navigation_with_where_then_count(async);

        AssertSql(
            """
SELECT [o].[EmployeeID] AS [Key], MAX([c].[Region]) AS [Region], COUNT(CASE
    WHEN [c].[City] = N'London' THEN 1
END) AS [Londons]
FROM [Orders] AS [o]
LEFT JOIN [Customers] AS [c] ON [o].[CustomerID] = [c].[CustomerID]
GROUP BY [o].[EmployeeID]
""");
    }

    public override async Task GroupBy_aggregate_through_navigation_with_predicate_after_select(bool async)
    {
        await base.GroupBy_aggregate_through_navigation_with_predicate_after_select(async);

        AssertSql(
            """
SELECT [o].[EmployeeID] AS [Key], (
    SELECT MAX([c].[Region])
    FROM [Orders] AS [o0]
    LEFT JOIN [Customers] AS [c] ON [o0].[CustomerID] = [c].[CustomerID]
    WHERE [o].[EmployeeID] = [o0].[EmployeeID] OR ([o].[EmployeeID] IS NULL AND [o0].[EmployeeID] IS NULL)) AS [Region], (
    SELECT COUNT(*)
    FROM [Orders] AS [o1]
    LEFT JOIN [Customers] AS [c0] ON [o1].[CustomerID] = [c0].[CustomerID]
    WHERE ([o].[EmployeeID] = [o1].[EmployeeID] OR ([o].[EmployeeID] IS NULL AND [o1].[EmployeeID] IS NULL)) AND [c0].[City] = N'London') AS [Londons]
FROM [Orders] AS [o]
GROUP BY [o].[EmployeeID]
""");
    }

    public override async Task GroupBy_aggregate_through_navigation_with_distinct_count_over_navigation_value(bool async)
    {
        await base.GroupBy_aggregate_through_navigation_with_distinct_count_over_navigation_value(async);

        AssertSql(
            """
SELECT [o].[EmployeeID] AS [Key], (
    SELECT MAX([c].[Region])
    FROM [Orders] AS [o0]
    LEFT JOIN [Customers] AS [c] ON [o0].[CustomerID] = [c].[CustomerID]
    WHERE [o].[EmployeeID] = [o0].[EmployeeID] OR ([o].[EmployeeID] IS NULL AND [o0].[EmployeeID] IS NULL)) AS [Region], (
    SELECT COUNT(*)
    FROM (
        SELECT DISTINCT [c0].[Region]
        FROM [Orders] AS [o1]
        LEFT JOIN [Customers] AS [c0] ON [o1].[CustomerID] = [c0].[CustomerID]
        WHERE [o].[EmployeeID] = [o1].[EmployeeID] OR ([o].[EmployeeID] IS NULL AND [o1].[EmployeeID] IS NULL)
    ) AS [s]) AS [Regions]
FROM [Orders] AS [o]
GROUP BY [o].[EmployeeID]
""");
    }

    public override async Task GroupBy_aggregate_through_navigation_with_distinct_count_over_navigation_entity(bool async)
    {
        await base.GroupBy_aggregate_through_navigation_with_distinct_count_over_navigation_entity(async);

        AssertSql(
            """
SELECT [o].[EmployeeID] AS [Key], (
    SELECT MAX([c].[Region])
    FROM [Orders] AS [o0]
    LEFT JOIN [Customers] AS [c] ON [o0].[CustomerID] = [c].[CustomerID]
    WHERE [o].[EmployeeID] = [o0].[EmployeeID] OR ([o].[EmployeeID] IS NULL AND [o0].[EmployeeID] IS NULL)) AS [Region], (
    SELECT COUNT(*)
    FROM (
        SELECT DISTINCT [c0].[CustomerID], [c0].[Address], [c0].[City], [c0].[CompanyName], [c0].[ContactName], [c0].[ContactTitle], [c0].[Country], [c0].[Fax], [c0].[Phone], [c0].[PostalCode], [c0].[Region]
        FROM [Orders] AS [o1]
        LEFT JOIN [Customers] AS [c0] ON [o1].[CustomerID] = [c0].[CustomerID]
        WHERE [o].[EmployeeID] = [o1].[EmployeeID] OR ([o].[EmployeeID] IS NULL AND [o1].[EmployeeID] IS NULL)
    ) AS [s]) AS [Customers], (
    SELECT COUNT(*)
    FROM (
        SELECT DISTINCT [c1].[CustomerID], [c1].[Address], [c1].[City], [c1].[CompanyName], [c1].[ContactName], [c1].[ContactTitle], [c1].[Country], [c1].[Fax], [c1].[Phone], [c1].[PostalCode], [c1].[Region]
        FROM [Orders] AS [o2]
        LEFT JOIN [Customers] AS [c1] ON [o2].[CustomerID] = [c1].[CustomerID]
        WHERE [o].[EmployeeID] = [o2].[EmployeeID] OR ([o].[EmployeeID] IS NULL AND [o2].[EmployeeID] IS NULL)
    ) AS [s0]) AS [CustomersByName]
FROM [Orders] AS [o]
GROUP BY [o].[EmployeeID]
""");
    }

    public override async Task GroupBy_aggregate_through_navigation_with_where_over_key_then_count(bool async)
    {
        await base.GroupBy_aggregate_through_navigation_with_where_over_key_then_count(async);

        AssertSql(
            """
SELECT [o].[Quantity] AS [Key], MAX([p].[UnitsInStock]) AS [MaxStock], COUNT(CASE
    WHEN [p].[UnitsInStock] >= [o].[Quantity] THEN 1
END) AS [Covered], COUNT(CASE
    WHEN [p].[UnitsInStock] < [o].[Quantity] THEN 1
END) AS [Short]
FROM [Order Details] AS [o]
INNER JOIN [Products] AS [p] ON [o].[ProductID] = [p].[ProductID]
GROUP BY [o].[Quantity]
""");
    }

    public override async Task GroupBy_aggregate_through_navigation_with_select_then_count(bool async)
    {
        await base.GroupBy_aggregate_through_navigation_with_select_then_count(async);

        AssertSql(
            """
SELECT [o].[EmployeeID] AS [Key], MAX([c].[Region]) AS [Region], COUNT(*) AS [Regions], COUNT_BIG(*) AS [LongRegions]
FROM [Orders] AS [o]
LEFT JOIN [Customers] AS [c] ON [o].[CustomerID] = [c].[CustomerID]
GROUP BY [o].[EmployeeID]
""");
    }

    public override async Task GroupBy_aggregate_through_navigation_with_nested_aggregate_in_where(bool async)
    {
        await base.GroupBy_aggregate_through_navigation_with_nested_aggregate_in_where(async);

        AssertSql(
            """
SELECT [o].[EmployeeID] AS [Key], (
    SELECT MAX([c].[Region])
    FROM [Orders] AS [o0]
    LEFT JOIN [Customers] AS [c] ON [o0].[CustomerID] = [c].[CustomerID]
    WHERE [o].[EmployeeID] = [o0].[EmployeeID] OR ([o].[EmployeeID] IS NULL AND [o0].[EmployeeID] IS NULL)) AS [Region], (
    SELECT MAX([c0].[City])
    FROM [Orders] AS [o1]
    LEFT JOIN [Customers] AS [c0] ON [o1].[CustomerID] = [c0].[CustomerID]
    WHERE ([o].[EmployeeID] = [o1].[EmployeeID] OR ([o].[EmployeeID] IS NULL AND [o1].[EmployeeID] IS NULL)) AND [o1].[OrderID] = MAX([o].[OrderID])) AS [LatestCity]
FROM [Orders] AS [o]
GROUP BY [o].[EmployeeID]
""");
    }

    public override async Task GroupBy_with_aggregate_containing_complex_where(bool async)
    {
        await base.GroupBy_with_aggregate_containing_complex_where(async);

        AssertSql(
            """
SELECT [o].[EmployeeID] AS [Key], (
    SELECT MAX([o0].[OrderID])
    FROM [Orders] AS [o0]
    WHERE CAST([o0].[EmployeeID] AS bigint) = CAST(MAX([o].[OrderID]) * 6 AS bigint) OR ([o0].[EmployeeID] IS NULL AND MAX([o].[OrderID]) IS NULL)) AS [Max]
FROM [Orders] AS [o]
GROUP BY [o].[EmployeeID]
""");
    }

    public override async Task GroupBy_Shadow(bool async)
    {
        await base.GroupBy_Shadow(async);

        AssertSql(
            """
SELECT (
    SELECT TOP(1) [e0].[Title]
    FROM [Employees] AS [e0]
    WHERE [e0].[Title] = N'Sales Representative' AND [e0].[EmployeeID] = 1 AND ([e].[Title] = [e0].[Title] OR ([e].[Title] IS NULL AND [e0].[Title] IS NULL)))
FROM [Employees] AS [e]
WHERE [e].[Title] = N'Sales Representative' AND [e].[EmployeeID] = 1
GROUP BY [e].[Title]
""");
    }

    public override async Task GroupBy_Shadow2(bool async)
    {
        await base.GroupBy_Shadow2(async);

        AssertSql(
            """
SELECT [e0].[EmployeeID], [e0].[City], [e0].[Country], [e0].[FirstName], [e0].[ReportsTo], [e0].[Title]
FROM (
    SELECT [e].[EmployeeID], [e].[City], [e].[Country], [e].[FirstName], [e].[ReportsTo], [e].[Title], ROW_NUMBER() OVER(PARTITION BY [e].[Title] ORDER BY [e].[EmployeeID]) AS [row]
    FROM [Employees] AS [e]
    WHERE [e].[Title] = N'Sales Representative' AND [e].[EmployeeID] = 1
) AS [e0]
WHERE [e0].[row] <= 1
""");
    }

    public override async Task GroupBy_Shadow3(bool async)
    {
        await base.GroupBy_Shadow3(async);

        AssertSql(
            """
SELECT (
    SELECT TOP(1) [e0].[Title]
    FROM [Employees] AS [e0]
    WHERE [e0].[EmployeeID] = 1 AND [e].[EmployeeID] = [e0].[EmployeeID])
FROM [Employees] AS [e]
WHERE [e].[EmployeeID] = 1
GROUP BY [e].[EmployeeID]
""");
    }

    public override async Task GroupBy_select_grouping_list(bool async)
    {
        await base.GroupBy_select_grouping_list(async);

        AssertSql(
            """
SELECT [c].[City], DENSE_RANK() OVER(ORDER BY [c].[City]), [c].[CustomerID], [c].[Address], [c].[CompanyName], [c].[ContactName], [c].[ContactTitle], [c].[Country], [c].[Fax], [c].[Phone], [c].[PostalCode], [c].[Region]
FROM [Customers] AS [c]
ORDER BY [c].[City]
""");
    }

    public override async Task GroupBy_select_grouping_array(bool async)
    {
        await base.GroupBy_select_grouping_array(async);

        AssertSql(
            """
SELECT [c].[City], DENSE_RANK() OVER(ORDER BY [c].[City]), [c].[CustomerID], [c].[Address], [c].[CompanyName], [c].[ContactName], [c].[ContactTitle], [c].[Country], [c].[Fax], [c].[Phone], [c].[PostalCode], [c].[Region]
FROM [Customers] AS [c]
ORDER BY [c].[City]
""");
    }

    public override async Task GroupBy_select_grouping_list_ordered_by_key_descending(bool async)
    {
        await base.GroupBy_select_grouping_list_ordered_by_key_descending(async);

        AssertSql(
            """
SELECT [o].[CustomerID], DENSE_RANK() OVER(ORDER BY [o].[CustomerID] DESC), [o].[OrderID]
FROM [Orders] AS [o]
ORDER BY [o].[CustomerID] DESC
""");
    }

    public override async Task GroupBy_select_grouping_list_with_composite_key_ordered_out_of_key_order(bool async)
    {
        await base.GroupBy_select_grouping_list_with_composite_key_ordered_out_of_key_order(async);

        AssertSql(
            """
SELECT [o].[CustomerID], [o].[EmployeeID], DENSE_RANK() OVER(ORDER BY [o].[EmployeeID], [o].[CustomerID] DESC), [o].[OrderID]
FROM [Orders] AS [o]
ORDER BY [o].[EmployeeID], [o].[CustomerID] DESC
""");
    }

    public override async Task GroupBy_select_grouping_composed_list(bool async)
    {
        await base.GroupBy_select_grouping_composed_list(async);

        AssertSql(
            """
SELECT [c1].[City], [c2].[CustomerID], [c2].[Address], [c2].[City], [c2].[CompanyName], [c2].[ContactName], [c2].[ContactTitle], [c2].[Country], [c2].[Fax], [c2].[Phone], [c2].[PostalCode], [c2].[Region]
FROM (
    SELECT [c].[City]
    FROM [Customers] AS [c]
    GROUP BY [c].[City]
) AS [c1]
LEFT JOIN (
    SELECT [c0].[CustomerID], [c0].[Address], [c0].[City], [c0].[CompanyName], [c0].[ContactName], [c0].[ContactTitle], [c0].[Country], [c0].[Fax], [c0].[Phone], [c0].[PostalCode], [c0].[Region]
    FROM [Customers] AS [c0]
    WHERE [c0].[CustomerID] LIKE N'A%'
) AS [c2] ON [c1].[City] = [c2].[City] OR ([c1].[City] IS NULL AND [c2].[City] IS NULL)
ORDER BY [c1].[City]
""");
    }

    public override async Task GroupBy_select_grouping_composed_list_2(bool async)
    {
        await base.GroupBy_select_grouping_composed_list_2(async);

        AssertSql(
            """
SELECT [c1].[City], [c0].[CustomerID], [c0].[Address], [c0].[City], [c0].[CompanyName], [c0].[ContactName], [c0].[ContactTitle], [c0].[Country], [c0].[Fax], [c0].[Phone], [c0].[PostalCode], [c0].[Region]
FROM (
    SELECT [c].[City]
    FROM [Customers] AS [c]
    GROUP BY [c].[City]
) AS [c1]
LEFT JOIN [Customers] AS [c0] ON [c1].[City] = [c0].[City] OR ([c1].[City] IS NULL AND [c0].[City] IS NULL)
ORDER BY [c1].[City], [c0].[CustomerID]
""");
    }

    public override async Task GroupBy_nullable_key_Select_First_ordered(bool async)
    {
        await base.GroupBy_nullable_key_Select_First_ordered(async);

        AssertSql(
            """
SELECT [c0].[CustomerID], [c0].[Address], [c0].[City], [c0].[CompanyName], [c0].[ContactName], [c0].[ContactTitle], [c0].[Country], [c0].[Fax], [c0].[Phone], [c0].[PostalCode], [c0].[Region]
FROM (
    SELECT [c].[CustomerID], [c].[Address], [c].[City], [c].[CompanyName], [c].[ContactName], [c].[ContactTitle], [c].[Country], [c].[Fax], [c].[Phone], [c].[PostalCode], [c].[Region], ROW_NUMBER() OVER(PARTITION BY [c].[Region] ORDER BY [c].[CustomerID]) AS [row]
    FROM [Customers] AS [c]
) AS [c0]
WHERE [c0].[row] <= 1
""");
    }

    public override async Task GroupBy_nullable_value_type_key_Select_FirstOrDefault_ordered(bool async)
    {
        await base.GroupBy_nullable_value_type_key_Select_FirstOrDefault_ordered(async);

        AssertSql(
            """
SELECT [e0].[EmployeeID], [e0].[City], [e0].[Country], [e0].[FirstName], [e0].[ReportsTo], [e0].[Title]
FROM (
    SELECT [e].[EmployeeID], [e].[City], [e].[Country], [e].[FirstName], [e].[ReportsTo], [e].[Title], ROW_NUMBER() OVER(PARTITION BY [e].[ReportsTo] ORDER BY [e].[EmployeeID] DESC) AS [row]
    FROM [Employees] AS [e]
) AS [e0]
WHERE [e0].[row] <= 1
""");
    }

    public override async Task GroupBy_nullable_key_Select_Key_and_First_ordered(bool async)
    {
        await base.GroupBy_nullable_key_Select_Key_and_First_ordered(async);

        AssertSql(
            """
SELECT [c0].[Region] AS [Key], [c0].[CustomerID], [c0].[Address], [c0].[City], [c0].[CompanyName], [c0].[ContactName], [c0].[ContactTitle], [c0].[Country], [c0].[Fax], [c0].[Phone], [c0].[PostalCode]
FROM (
    SELECT [c].[CustomerID], [c].[Address], [c].[City], [c].[CompanyName], [c].[ContactName], [c].[ContactTitle], [c].[Country], [c].[Fax], [c].[Phone], [c].[PostalCode], [c].[Region], ROW_NUMBER() OVER(PARTITION BY [c].[Region] ORDER BY [c].[City], [c].[CustomerID]) AS [row]
    FROM [Customers] AS [c]
) AS [c0]
WHERE [c0].[row] <= 1
""");
    }

    public override async Task GroupBy_nullable_key_Select_LastOrDefault_ordered(bool async)
    {
        await base.GroupBy_nullable_key_Select_LastOrDefault_ordered(async);

        AssertSql(
            """
SELECT [c0].[CustomerID], [c0].[Address], [c0].[City], [c0].[CompanyName], [c0].[ContactName], [c0].[ContactTitle], [c0].[Country], [c0].[Fax], [c0].[Phone], [c0].[PostalCode], [c0].[Region]
FROM (
    SELECT [c].[CustomerID], [c].[Address], [c].[City], [c].[CompanyName], [c].[ContactName], [c].[ContactTitle], [c].[Country], [c].[Fax], [c].[Phone], [c].[PostalCode], [c].[Region], ROW_NUMBER() OVER(PARTITION BY [c].[Region] ORDER BY [c].[CustomerID] DESC) AS [row]
    FROM [Customers] AS [c]
) AS [c0]
WHERE [c0].[row] <= 1
""");
    }

    public override async Task GroupBy_nullable_key_Select_MaxBy(bool async)
    {
        await base.GroupBy_nullable_key_Select_MaxBy(async);

        AssertSql(
            """
SELECT [e0].[EmployeeID], [e0].[City], [e0].[Country], [e0].[FirstName], [e0].[ReportsTo], [e0].[Title]
FROM (
    SELECT [e].[EmployeeID], [e].[City], [e].[Country], [e].[FirstName], [e].[ReportsTo], [e].[Title], ROW_NUMBER() OVER(PARTITION BY [e].[ReportsTo] ORDER BY [e].[EmployeeID] DESC) AS [row]
    FROM [Employees] AS [e]
) AS [e0]
WHERE [e0].[row] <= 1
""");
    }

    public override async Task GroupBy_nullable_key_Select_projected_First_ordered(bool async)
    {
        await base.GroupBy_nullable_key_Select_projected_First_ordered(async);

        AssertSql(
            """
SELECT [c0].[CustomerID], [c0].[City]
FROM (
    SELECT [c].[CustomerID], [c].[City], ROW_NUMBER() OVER(PARTITION BY [c].[Region] ORDER BY [c].[CustomerID]) AS [row]
    FROM [Customers] AS [c]
) AS [c0]
WHERE [c0].[row] <= 1
""");
    }

    public override async Task GroupBy_nullable_key_with_element_selector_Select_First_ordered(bool async)
    {
        await base.GroupBy_nullable_key_with_element_selector_Select_First_ordered(async);

        AssertSql(
            """
SELECT [e0].[EmployeeID], [e0].[City]
FROM (
    SELECT [e].[EmployeeID], [e].[City], ROW_NUMBER() OVER(PARTITION BY [e].[ReportsTo] ORDER BY [e].[EmployeeID]) AS [row]
    FROM [Employees] AS [e]
) AS [e0]
WHERE [e0].[row] <= 1
""");
    }

    public override async Task GroupBy_nullable_key_with_result_selector_First_ordered(bool async)
    {
        await base.GroupBy_nullable_key_with_result_selector_First_ordered(async);

        AssertSql(
            """
SELECT [e0].[ReportsTo] AS [key], [e0].[EmployeeID], [e0].[City], [e0].[Country], [e0].[FirstName], [e0].[Title]
FROM (
    SELECT [e].[EmployeeID], [e].[City], [e].[Country], [e].[FirstName], [e].[ReportsTo], [e].[Title], ROW_NUMBER() OVER(PARTITION BY [e].[ReportsTo] ORDER BY [e].[EmployeeID]) AS [row]
    FROM [Employees] AS [e]
) AS [e0]
WHERE [e0].[row] <= 1
""");
    }

    public override async Task GroupBy_nullable_navigation_key_Select_First_ordered(bool async)
    {
        await base.GroupBy_nullable_navigation_key_Select_First_ordered(async);

        AssertSql(
            """
SELECT [s].[OrderID], [s].[CustomerID], [s].[EmployeeID], [s].[OrderDate]
FROM (
    SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate], ROW_NUMBER() OVER(PARTITION BY [c].[Region] ORDER BY [o].[OrderID]) AS [row]
    FROM [Orders] AS [o]
    LEFT JOIN [Customers] AS [c] ON [o].[CustomerID] = [c].[CustomerID]
) AS [s]
WHERE [s].[row] <= 1
""");
    }

    public override async Task GroupBy_nullable_composite_key_Select_First_ordered(bool async)
    {
        await base.GroupBy_nullable_composite_key_Select_First_ordered(async);

        AssertSql(
            """
SELECT [c0].[Country], [c0].[Region], [c0].[CustomerID], [c0].[Address], [c0].[City], [c0].[CompanyName], [c0].[ContactName], [c0].[ContactTitle], [c0].[Fax], [c0].[Phone], [c0].[PostalCode]
FROM (
    SELECT [c].[CustomerID], [c].[Address], [c].[City], [c].[CompanyName], [c].[ContactName], [c].[ContactTitle], [c].[Country], [c].[Fax], [c].[Phone], [c].[PostalCode], [c].[Region], ROW_NUMBER() OVER(PARTITION BY [c].[Country], [c].[Region] ORDER BY [c].[CustomerID]) AS [row]
    FROM [Customers] AS [c]
) AS [c0]
WHERE [c0].[row] <= 1
""");
    }

    public override async Task GroupBy_Select_First_ordered_with_aggregate_in_inline_collection(bool async)
    {
        await base.GroupBy_Select_First_ordered_with_aggregate_in_inline_collection(async);

        AssertSql(
            """
SELECT [o1].[CustomerID], [o1].[c], [o3].[OrderID], [o3].[CustomerID], [o3].[EmployeeID], [o3].[OrderDate]
FROM (
    SELECT [o].[CustomerID], CASE
        WHEN 2 IN (COUNT(*), 0) THEN CAST(1 AS bit)
        ELSE CAST(0 AS bit)
    END AS [c]
    FROM [Orders] AS [o]
    GROUP BY [o].[CustomerID]
) AS [o1]
LEFT JOIN (
    SELECT [o2].[OrderID], [o2].[CustomerID], [o2].[EmployeeID], [o2].[OrderDate]
    FROM (
        SELECT [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate], ROW_NUMBER() OVER(PARTITION BY [o0].[CustomerID] ORDER BY [o0].[OrderID]) AS [row]
        FROM [Orders] AS [o0]
    ) AS [o2]
    WHERE [o2].[row] <= 1
) AS [o3] ON [o1].[CustomerID] = [o3].[CustomerID] OR ([o1].[CustomerID] IS NULL AND [o3].[CustomerID] IS NULL)
""");
    }

    public override async Task GroupBy_composite_key_member_in_projected_First_ordered(bool async)
    {
        await base.GroupBy_composite_key_member_in_projected_First_ordered(async);

        AssertSql(
            """
SELECT [o2].[OrderID], [o2].[EmployeeID], [o2].[c]
FROM (
    SELECT [o].[CustomerID], [o].[EmployeeID]
    FROM [Orders] AS [o]
    GROUP BY [o].[CustomerID], [o].[EmployeeID]
) AS [o1]
OUTER APPLY (
    SELECT TOP(1) [o0].[OrderID], [o1].[EmployeeID], 1 AS [c]
    FROM [Orders] AS [o0]
    WHERE ([o1].[CustomerID] = [o0].[CustomerID] OR ([o1].[CustomerID] IS NULL AND [o0].[CustomerID] IS NULL)) AND ([o1].[EmployeeID] = [o0].[EmployeeID] OR ([o1].[EmployeeID] IS NULL AND [o0].[EmployeeID] IS NULL))
    ORDER BY [o0].[OrderID]
) AS [o2]
""");
    }

    public override async Task SelectMany_correlated_GroupBy_Select_First_ordered(bool async)
    {
        await base.SelectMany_correlated_GroupBy_Select_First_ordered(async);

        AssertSql(
            """
SELECT [o3].[OrderID], [o3].[CustomerID], [o3].[EmployeeID], [o3].[OrderDate]
FROM [Customers] AS [c]
CROSS APPLY (
    SELECT [o].[EmployeeID]
    FROM [Orders] AS [o]
    WHERE [c].[CustomerID] = [o].[CustomerID]
    GROUP BY [o].[EmployeeID]
) AS [o1]
LEFT JOIN (
    SELECT [o2].[OrderID], [o2].[CustomerID], [o2].[EmployeeID], [o2].[OrderDate]
    FROM (
        SELECT [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate], ROW_NUMBER() OVER(PARTITION BY [o0].[CustomerID], [o0].[EmployeeID] ORDER BY [o0].[OrderID]) AS [row]
        FROM [Orders] AS [o0]
    ) AS [o2]
    WHERE [o2].[row] <= 1
) AS [o3] ON [c].[CustomerID] = [o3].[CustomerID] AND ([o1].[EmployeeID] = [o3].[EmployeeID] OR ([o1].[EmployeeID] IS NULL AND [o3].[EmployeeID] IS NULL))
WHERE [c].[CustomerID] LIKE N'A%'
""");
    }

    public override async Task GroupBy_Select_First_ordered_composed(bool async)
    {
        await base.GroupBy_Select_First_ordered_composed(async);

        AssertSql(
            """
@p='5'

SELECT TOP(@p) [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate]
FROM (
    SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID] ORDER BY [o].[OrderDate] DESC, [o].[OrderID]) AS [row]
    FROM [Orders] AS [o]
) AS [o0]
WHERE [o0].[row] <= 1 AND [o0].[EmployeeID] = 4
ORDER BY [o0].[OrderID]
""");
    }

    public override async Task Select_GroupBy_SelectMany(bool async)
    {
        await base.Select_GroupBy_SelectMany(async);

        AssertSql(
            """
SELECT [o].[OrderID] AS [Order], [o].[CustomerID] AS [Customer]
FROM [Orders] AS [o]
""");
    }

    public override async Task GroupBy_nullable_value_type_key_Select_ToList(bool async)
    {
        await base.GroupBy_nullable_value_type_key_Select_ToList(async);

        AssertSql(
            """
SELECT [e].[ReportsTo], DENSE_RANK() OVER(ORDER BY [e].[ReportsTo]), [e].[EmployeeID], [e].[City], [e].[Country], [e].[FirstName], [e].[Title]
FROM [Employees] AS [e]
ORDER BY [e].[ReportsTo]
""");
    }

    public override async Task GroupBy_nullable_value_type_key_Select_element_projection(bool async)
    {
        await base.GroupBy_nullable_value_type_key_Select_element_projection(async);

        AssertSql(
            """
SELECT [e].[ReportsTo], DENSE_RANK() OVER(ORDER BY [e].[ReportsTo]), [e].[EmployeeID]
FROM [Employees] AS [e]
ORDER BY [e].[ReportsTo]
""");
    }

    public override async Task GroupBy_nullable_value_type_key_with_element_selector_Select_ToList(bool async)
    {
        await base.GroupBy_nullable_value_type_key_with_element_selector_Select_ToList(async);

        AssertSql(
            """
SELECT [e].[ReportsTo], DENSE_RANK() OVER(ORDER BY [e].[ReportsTo]), [e].[EmployeeID]
FROM [Employees] AS [e]
ORDER BY [e].[ReportsTo]
""");
    }

    public override async Task Count_after_GroupBy_aggregate(bool async)
    {
        await base.Count_after_GroupBy_aggregate(async);

        AssertSql(
            """
SELECT COUNT(*)
FROM (
    SELECT 1 AS empty
    FROM [Orders] AS [o]
    GROUP BY [o].[CustomerID]
) AS [o0]
""");
    }

    public override async Task LongCount_after_GroupBy_aggregate(bool async)
    {
        await base.LongCount_after_GroupBy_aggregate(async);

        AssertSql(
            """
SELECT COUNT_BIG(*)
FROM (
    SELECT 1 AS empty
    FROM [Orders] AS [o]
    GROUP BY [o].[CustomerID]
) AS [o0]
""");
    }

    public override async Task GroupBy_Select_Distinct_aggregate(bool async)
    {
        await base.GroupBy_Select_Distinct_aggregate(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], AVG(DISTINCT (CAST([o].[OrderID] AS float))) AS [Average], COUNT(DISTINCT ([o].[EmployeeID])) AS [Count], COUNT_BIG(DISTINCT ([o].[EmployeeID])) AS [LongCount], MAX([o].[OrderDate]) AS [Max], MIN([o].[OrderDate]) AS [Min], ISNULL(SUM(DISTINCT ([o].[OrderID])), 0) AS [Sum]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_group_Distinct_Select_Distinct_aggregate(bool async)
    {
        await base.GroupBy_group_Distinct_Select_Distinct_aggregate(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], MAX([o].[OrderDate]) AS [Max]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_group_Where_Select_Distinct_aggregate(bool async)
    {
        await base.GroupBy_group_Where_Select_Distinct_aggregate(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], MAX([o].[OrderDate]) AS [Max]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task MinMax_after_GroupBy_aggregate(bool async)
    {
        await base.MinMax_after_GroupBy_aggregate(async);

        AssertSql(
            """
SELECT MIN([o0].[c])
FROM (
    SELECT ISNULL(SUM([o].[OrderID]), 0) AS [c]
    FROM [Orders] AS [o]
    GROUP BY [o].[CustomerID]
) AS [o0]
""",
            //
            """
SELECT MAX([o0].[c])
FROM (
    SELECT ISNULL(SUM([o].[OrderID]), 0) AS [c]
    FROM [Orders] AS [o]
    GROUP BY [o].[CustomerID]
) AS [o0]
""");
    }

    public override async Task All_after_GroupBy_aggregate(bool async)
    {
        await base.All_after_GroupBy_aggregate(async);

        AssertSql(
            """
SELECT CASE
    WHEN NOT EXISTS (
        SELECT 1
        FROM [Orders] AS [o]
        GROUP BY [o].[CustomerID]
        HAVING 0 = 1) THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END
""");
    }

    public override async Task All_after_GroupBy_aggregate2(bool async)
    {
        await base.All_after_GroupBy_aggregate2(async);

        AssertSql(
            """
SELECT CASE
    WHEN NOT EXISTS (
        SELECT 1
        FROM [Orders] AS [o]
        GROUP BY [o].[CustomerID]
        HAVING ISNULL(SUM([o].[OrderID]), 0) < 0) THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END
""");
    }

    public override async Task Any_after_GroupBy_aggregate(bool async)
    {
        await base.Any_after_GroupBy_aggregate(async);

        AssertSql(
            """
SELECT CASE
    WHEN EXISTS (
        SELECT 1
        FROM [Orders] AS [o]
        GROUP BY [o].[CustomerID]) THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END
""");
    }

    public override async Task Count_after_GroupBy_without_aggregate(bool async)
    {
        await base.Count_after_GroupBy_without_aggregate(async);

        AssertSql(
            """
SELECT COUNT(*)
FROM (
    SELECT 1 AS empty
    FROM [Orders] AS [o]
    GROUP BY [o].[CustomerID]
) AS [o0]
""");
    }

    public override async Task Count_with_predicate_after_GroupBy_without_aggregate(bool async)
    {
        await base.Count_with_predicate_after_GroupBy_without_aggregate(async);

        AssertSql(
            """
SELECT COUNT(*)
FROM (
    SELECT 1 AS empty
    FROM [Orders] AS [o]
    GROUP BY [o].[CustomerID]
    HAVING COUNT(*) > 1
) AS [o0]
""");
    }

    public override async Task LongCount_after_GroupBy_without_aggregate(bool async)
    {
        await base.LongCount_after_GroupBy_without_aggregate(async);

        AssertSql(
            """
SELECT COUNT_BIG(*)
FROM (
    SELECT 1 AS empty
    FROM [Orders] AS [o]
    GROUP BY [o].[CustomerID]
) AS [o0]
""");
    }

    public override async Task LongCount_with_predicate_after_GroupBy_without_aggregate(bool async)
    {
        await base.LongCount_with_predicate_after_GroupBy_without_aggregate(async);

        AssertSql(
            """
SELECT COUNT_BIG(*)
FROM (
    SELECT 1 AS empty
    FROM [Orders] AS [o]
    GROUP BY [o].[CustomerID]
    HAVING COUNT(*) > 1
) AS [o0]
""");
    }

    public override async Task Any_after_GroupBy_without_aggregate(bool async)
    {
        await base.Any_after_GroupBy_without_aggregate(async);

        AssertSql(
            """
SELECT CASE
    WHEN EXISTS (
        SELECT 1
        FROM [Orders] AS [o]
        GROUP BY [o].[CustomerID]) THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END
""");
    }

    public override async Task Any_with_predicate_after_GroupBy_without_aggregate(bool async)
    {
        await base.Any_with_predicate_after_GroupBy_without_aggregate(async);

        AssertSql(
            """
SELECT CASE
    WHEN EXISTS (
        SELECT 1
        FROM [Orders] AS [o]
        GROUP BY [o].[CustomerID]
        HAVING COUNT(*) > 1) THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END
""");
    }

    public override async Task All_with_predicate_after_GroupBy_without_aggregate(bool async)
    {
        await base.All_with_predicate_after_GroupBy_without_aggregate(async);

        AssertSql(
            """
SELECT CASE
    WHEN NOT EXISTS (
        SELECT 1
        FROM [Orders] AS [o]
        GROUP BY [o].[CustomerID]
        HAVING COUNT(*) <= 1) THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END
""");
    }

    public override async Task GroupBy_aggregate_followed_by_another_GroupBy_aggregate(bool async)
    {
        await base.GroupBy_aggregate_followed_by_another_GroupBy_aggregate(async);

        AssertSql(
            """
SELECT [o1].[Key0] AS [Key], ISNULL(SUM([o1].[Count]), 0) AS [Count]
FROM (
    SELECT [o0].[Count], 1 AS [Key0]
    FROM (
        SELECT COUNT(*) AS [Count]
        FROM [Orders] AS [o]
        GROUP BY [o].[CustomerID]
    ) AS [o0]
) AS [o1]
GROUP BY [o1].[Key0]
""");
    }

    public override async Task GroupBy_Count_in_projection(bool async)
    {
        await base.GroupBy_Count_in_projection(async);

        AssertSql(
            """
SELECT [o].[OrderID], [o].[OrderDate], CASE
    WHEN EXISTS (
        SELECT 1
        FROM [Order Details] AS [o0]
        WHERE [o].[OrderID] = [o0].[OrderID] AND [o0].[ProductID] < 25) THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END AS [HasOrderDetails], CASE
    WHEN (
        SELECT COUNT(*)
        FROM (
            SELECT 1 AS empty
            FROM [Order Details] AS [o1]
            INNER JOIN [Products] AS [p] ON [o1].[ProductID] = [p].[ProductID]
            WHERE [o].[OrderID] = [o1].[OrderID] AND [o1].[ProductID] < 25
            GROUP BY [p].[ProductName]
        ) AS [s]) > 1 THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END AS [HasMultipleProducts]
FROM [Orders] AS [o]
WHERE [o].[OrderDate] IS NOT NULL
""");
    }

    public override async Task GroupBy_nominal_type_count(bool async)
    {
        await base.GroupBy_nominal_type_count(async);

        AssertSql(
            """
SELECT COUNT(*)
FROM (
    SELECT 1 AS empty
    FROM [Orders] AS [o]
    GROUP BY [o].[CustomerID]
) AS [o0]
""");
    }

    public override async Task GroupBy_based_on_renamed_property_simple(bool async)
    {
        await base.GroupBy_based_on_renamed_property_simple(async);

        AssertSql(
            """
SELECT [c].[City] AS [Renamed], COUNT(*) AS [Count]
FROM [Customers] AS [c]
GROUP BY [c].[City]
""");
    }

    public override async Task GroupBy_based_on_renamed_property_complex(bool async)
    {
        await base.GroupBy_based_on_renamed_property_complex(async);

        AssertSql(
            """
SELECT [c0].[Renamed] AS [Key], COUNT(*) AS [Count]
FROM (
    SELECT DISTINCT [c].[City] AS [Renamed], [c].[CustomerID]
    FROM [Customers] AS [c]
) AS [c0]
GROUP BY [c0].[Renamed]
""");
    }

    public override async Task Join_groupby_anonymous_orderby_anonymous_projection(bool async)
    {
        await base.Join_groupby_anonymous_orderby_anonymous_projection(async);

        AssertSql(
            """
SELECT [c].[CustomerID], [o].[OrderDate]
FROM [Customers] AS [c]
INNER JOIN [Orders] AS [o] ON [c].[CustomerID] = [o].[CustomerID]
GROUP BY [c].[CustomerID], [o].[OrderDate]
ORDER BY [o].[OrderDate]
""");
    }

    public override async Task Odata_groupby_empty_key(bool async)
    {
        await base.Odata_groupby_empty_key(async);

        AssertSql(
            """
SELECT N'TotalAmount' AS [Name], ISNULL(SUM(CAST([o0].[OrderID] AS decimal(18,2))), 0.0) AS [Value]
FROM (
    SELECT [o].[OrderID], 1 AS [Key]
    FROM [Orders] AS [o]
) AS [o0]
GROUP BY [o0].[Key]
""");
    }

    public override async Task GroupBy_with_group_key_access_thru_navigation(bool async)
    {
        await base.GroupBy_with_group_key_access_thru_navigation(async);

        AssertSql(
            """
SELECT [o0].[CustomerID] AS [Key], ISNULL(SUM([o].[OrderID]), 0) AS [Aggregate]
FROM [Order Details] AS [o]
INNER JOIN [Orders] AS [o0] ON [o].[OrderID] = [o0].[OrderID]
GROUP BY [o0].[CustomerID]
""");
    }

    public override async Task GroupBy_with_group_key_access_thru_nested_navigation(bool async)
    {
        await base.GroupBy_with_group_key_access_thru_nested_navigation(async);

        AssertSql(
            """
SELECT [c].[Country] AS [Key], ISNULL(SUM([o].[OrderID]), 0) AS [Aggregate]
FROM [Order Details] AS [o]
INNER JOIN [Orders] AS [o0] ON [o].[OrderID] = [o0].[OrderID]
LEFT JOIN [Customers] AS [c] ON [o0].[CustomerID] = [c].[CustomerID]
GROUP BY [c].[Country]
""");
    }

    public override async Task GroupBy_with_group_key_being_navigation(bool async)
    {
        await base.GroupBy_with_group_key_being_navigation(async);

        AssertSql(
            """
SELECT [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate], ISNULL(SUM([o].[OrderID]), 0) AS [Aggregate]
FROM [Order Details] AS [o]
INNER JOIN [Orders] AS [o0] ON [o].[OrderID] = [o0].[OrderID]
GROUP BY [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate]
""");
    }

    public override async Task GroupBy_with_group_key_being_nested_navigation(bool async)
    {
        await base.GroupBy_with_group_key_being_nested_navigation(async);

        AssertSql(
            """
SELECT [c].[CustomerID], [c].[Address], [c].[City], [c].[CompanyName], [c].[ContactName], [c].[ContactTitle], [c].[Country], [c].[Fax], [c].[Phone], [c].[PostalCode], [c].[Region], ISNULL(SUM([o].[OrderID]), 0) AS [Aggregate]
FROM [Order Details] AS [o]
INNER JOIN [Orders] AS [o0] ON [o].[OrderID] = [o0].[OrderID]
LEFT JOIN [Customers] AS [c] ON [o0].[CustomerID] = [c].[CustomerID]
GROUP BY [c].[CustomerID], [c].[Address], [c].[City], [c].[CompanyName], [c].[ContactName], [c].[ContactTitle], [c].[Country], [c].[Fax], [c].[Phone], [c].[PostalCode], [c].[Region]
""");
    }

    public override async Task GroupBy_with_group_key_being_navigation_with_entity_key_projection(bool async)
    {
        await base.GroupBy_with_group_key_being_navigation_with_entity_key_projection(async);

        AssertSql(
            """
SELECT [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate]
FROM [Order Details] AS [o]
INNER JOIN [Orders] AS [o0] ON [o].[OrderID] = [o0].[OrderID]
GROUP BY [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate]
""");
    }

    public override async Task GroupBy_with_group_key_being_navigation_with_complex_projection(bool async)
    {
        await base.GroupBy_with_group_key_being_navigation_with_complex_projection(async);

        AssertSql();
    }

    public override async Task GroupBy_with_order_by_skip_and_another_order_by(bool async)
    {
        await base.GroupBy_with_order_by_skip_and_another_order_by(async);

        AssertSql(
            """
@p='80'

SELECT ISNULL(SUM([o0].[OrderID]), 0)
FROM (
    SELECT [o].[OrderID], [o].[CustomerID]
    FROM [Orders] AS [o]
    ORDER BY [o].[CustomerID], [o].[OrderID]
    OFFSET @p ROWS
) AS [o0]
GROUP BY [o0].[CustomerID]
""");
    }

    public override async Task GroupBy_Property_Select_Count_with_predicate(bool async)
    {
        await base.GroupBy_Property_Select_Count_with_predicate(async);

        AssertSql(
            """
SELECT COUNT(CASE
    WHEN [o].[OrderID] < 10300 THEN 1
END)
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Property_Select_LongCount_with_predicate(bool async)
    {
        await base.GroupBy_Property_Select_LongCount_with_predicate(async);

        AssertSql(
            """
SELECT COUNT_BIG(CASE
    WHEN [o].[OrderID] < 10300 THEN 1
END)
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Property_Select_Where_not_null_Count(bool async)
    {
        await base.GroupBy_Property_Select_Where_not_null_Count(async);

        AssertSql(
            """
SELECT [c].[Country] AS [Key], COUNT([c].[Region]) AS [Count]
FROM [Customers] AS [c]
GROUP BY [c].[Country]
""");
    }

    public override async Task GroupBy_Property_Select_Where_not_null_Any(bool async)
    {
        await base.GroupBy_Property_Select_Where_not_null_Any(async);

        AssertSql(
            """
SELECT [c].[Country] AS [Key], CASE
    WHEN COUNT_BIG([c].[Region]) > CAST(0 AS bigint) THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END AS [Any]
FROM [Customers] AS [c]
GROUP BY [c].[Country]
""");
    }

    public override async Task GroupBy_Property_Select_Where_not_null_All(bool async)
    {
        await base.GroupBy_Property_Select_Where_not_null_All(async);

        AssertSql(
            """
SELECT [c].[Country] AS [Key], ~CAST(COUNT_BIG(CASE
    WHEN [c].[Region] IS NOT NULL THEN CASE
        WHEN [c].[CustomerID] <> N'ZZZZZ' THEN NULL
        ELSE 1
    END
END) ^ CAST(0 AS bigint) AS bit) AS [All]
FROM [Customers] AS [c]
GROUP BY [c].[Country]
""");
    }

    public override async Task GroupBy_Property_Select_Count_with_not_null_predicate(bool async)
    {
        await base.GroupBy_Property_Select_Count_with_not_null_predicate(async);

        AssertSql(
            """
SELECT [c].[Country] AS [Key], COUNT([c].[Region]) AS [Count]
FROM [Customers] AS [c]
GROUP BY [c].[Country]
""");
    }

    public override async Task GroupBy_Property_Select_LongCount_with_HasValue_predicate(bool async)
    {
        await base.GroupBy_Property_Select_LongCount_with_HasValue_predicate(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], COUNT_BIG([o].[OrderDate]) AS [Count]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Property_Select_Select_Count_with_not_null_predicate(bool async)
    {
        await base.GroupBy_Property_Select_Select_Count_with_not_null_predicate(async);

        AssertSql(
            """
SELECT [c].[Country] AS [Key], COUNT([c].[Fax]) AS [Count]
FROM [Customers] AS [c]
GROUP BY [c].[Country]
""");
    }

    public override async Task GroupBy_Property_Select_Select_Distinct_Count_with_not_null_predicate(bool async)
    {
        await base.GroupBy_Property_Select_Select_Distinct_Count_with_not_null_predicate(async);

        AssertSql(
            """
SELECT [c].[Country] AS [Key], COUNT(DISTINCT ([c].[Region])) AS [Count]
FROM [Customers] AS [c]
GROUP BY [c].[Country]
""");
    }

    public override async Task GroupBy_Property_Select_Count_with_not_null_and_other_predicate(bool async)
    {
        await base.GroupBy_Property_Select_Count_with_not_null_and_other_predicate(async);

        AssertSql(
            """
SELECT [c].[Country] AS [Key], COUNT(CASE
    WHEN [c].[Region] IS NOT NULL AND ([c].[City] <> N'London' OR [c].[City] IS NULL) THEN 1
END) AS [Count]
FROM [Customers] AS [c]
GROUP BY [c].[Country]
""");
    }

    public override async Task GroupBy_Property_Select_Count_with_not_null_predicate_over_function(bool async)
    {
        await base.GroupBy_Property_Select_Count_with_not_null_predicate_over_function(async);

        AssertSql(
            """
SELECT [c].[Country] AS [Key], COUNT(CASE
    WHEN [c].[Region] IS NOT NULL THEN 1
END) AS [Count]
FROM [Customers] AS [c]
GROUP BY [c].[Country]
""");
    }

    public override async Task GroupBy_Property_Select_Where_not_null_Select_other_column_Count(bool async)
    {
        await base.GroupBy_Property_Select_Where_not_null_Select_other_column_Count(async);

        AssertSql(
            """
SELECT [c].[Country] AS [Key], COUNT([c].[Region]) AS [Count]
FROM [Customers] AS [c]
GROUP BY [c].[Country]
""");
    }

    public override async Task GroupBy_orderby_projection_with_coalesce_operation(bool async)
    {
        await base.GroupBy_orderby_projection_with_coalesce_operation(async);

        AssertSql(
            """
SELECT COALESCE([c].[City], N'Unknown') AS [Locality], COUNT(*) AS [Count]
FROM [Customers] AS [c]
GROUP BY [c].[City]
ORDER BY COUNT(*) DESC, [c].[City]
""");
    }

    public override async Task GroupBy_let_orderby_projection_with_coalesce_operation(bool async)
    {
        await base.GroupBy_let_orderby_projection_with_coalesce_operation(async);

        AssertSql();
    }

    public override async Task GroupBy_Min_Where_optional_relationship(bool async)
    {
        await base.GroupBy_Min_Where_optional_relationship(async);

        AssertSql(
            """
SELECT [c].[CustomerID] AS [Key], COUNT(*) AS [Count]
FROM [Orders] AS [o]
LEFT JOIN [Customers] AS [c] ON [o].[CustomerID] = [c].[CustomerID]
GROUP BY [c].[CustomerID]
HAVING COUNT(*) <> 2
""");
    }

    public override async Task GroupBy_Min_Where_optional_relationship_2(bool async)
    {
        await base.GroupBy_Min_Where_optional_relationship_2(async);

        AssertSql(
            """
SELECT [c].[CustomerID] AS [Key], COUNT(*) AS [Count]
FROM [Orders] AS [o]
LEFT JOIN [Customers] AS [c] ON [o].[CustomerID] = [c].[CustomerID]
GROUP BY [c].[CustomerID]
HAVING COUNT(*) < 2 OR COUNT(*) > 2
""");
    }

    public override async Task GroupBy_aggregate_over_a_subquery(bool async)
    {
        await base.GroupBy_aggregate_over_a_subquery(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], (
    SELECT COUNT(*)
    FROM [Customers] AS [c]
    WHERE [c].[CustomerID] = [o].[CustomerID]) AS [Count]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_aggregate_join_with_grouping_key(bool async)
    {
        await base.GroupBy_aggregate_join_with_grouping_key(async);

        AssertSql(
            """
SELECT [c].[CustomerID], [c].[Address], [c].[City], [c].[CompanyName], [c].[ContactName], [c].[ContactTitle], [c].[Country], [c].[Fax], [c].[Phone], [c].[PostalCode], [c].[Region], [o0].[Count]
FROM (
    SELECT [o].[CustomerID] AS [Key], COUNT(*) AS [Count]
    FROM [Orders] AS [o]
    GROUP BY [o].[CustomerID]
) AS [o0]
INNER JOIN [Customers] AS [c] ON [o0].[Key] = [c].[CustomerID]
""");
    }

    public override async Task GroupBy_Select_Entire_Entity_Where(bool async)
    {
        await base.GroupBy_Select_Entire_Entity_Where(async);

        AssertSql(
            """
SELECT [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate]
FROM (
    SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID] ORDER BY [o].[OrderID]) AS [row]
    FROM [Orders] AS [o]
) AS [o0]
WHERE [o0].[row] <= 1 AND [o0].[EmployeeID] = 6
""");
    }

    public override async Task GroupBy_Select_Entire_Entity_Where_Select(bool async)
    {
        await base.GroupBy_Select_Entire_Entity_Where_Select(async);

        AssertSql(
            """
SELECT [o0].[EmployeeID]
FROM (
    SELECT [o].[OrderID], [o].[EmployeeID], ROW_NUMBER() OVER(PARTITION BY [o].[OrderID] ORDER BY [o].[OrderID]) AS [row]
    FROM [Orders] AS [o]
) AS [o0]
WHERE [o0].[row] <= 1 AND [o0].[OrderID] > 10
""");
    }

    public override async Task GroupBy_Select_Entire_Entity_Select(bool async)
    {
        await base.GroupBy_Select_Entire_Entity_Select(async);

        AssertSql(
            """
SELECT [o0].[EmployeeID]
FROM (
    SELECT [o].[EmployeeID], ROW_NUMBER() OVER(PARTITION BY [o].[OrderID] ORDER BY [o].[OrderID]) AS [row]
    FROM [Orders] AS [o]
) AS [o0]
WHERE [o0].[row] <= 1
""");
    }

    public override async Task GroupBy_Select_Entire_Entity_FirstOrDefault_Where(bool async)
    {
        await base.GroupBy_Select_Entire_Entity_FirstOrDefault_Where(async);

        AssertSql(
            """
SELECT [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate]
FROM (
    SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID] ORDER BY [o].[OrderDate] DESC) AS [row]
    FROM [Orders] AS [o]
) AS [o0]
WHERE [o0].[row] <= 1 AND [o0].[EmployeeID] = 5
""");
    }

    public override async Task GroupBy_ResultSelector_Entire_Entity_Where(bool async)
    {
        await base.GroupBy_ResultSelector_Entire_Entity_Where(async);

        AssertSql(
            """
SELECT [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate]
FROM (
    SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID] ORDER BY [o].[OrderDate] DESC) AS [row]
    FROM [Orders] AS [o]
) AS [o0]
WHERE [o0].[row] <= 1 AND [o0].[EmployeeID] = 6
""");
    }

    public override async Task GroupBy_Select_Entire_Entity_GroupBy(bool async)
    {
        await base.GroupBy_Select_Entire_Entity_GroupBy(async);

        AssertSql(
            """
SELECT [o0].[EmployeeID] AS [Key], COUNT(*) AS [Count]
FROM (
    SELECT [o].[EmployeeID], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID], [o].[EmployeeID] ORDER BY [o].[OrderID]) AS [row]
    FROM [Orders] AS [o]
) AS [o0]
WHERE [o0].[row] <= 1
GROUP BY [o0].[EmployeeID]
""");
    }

    public override async Task GroupBy_Select_Entire_Entity_composite_key_Select(bool async)
    {
        await base.GroupBy_Select_Entire_Entity_composite_key_Select(async);

        AssertSql(
            """
SELECT [o0].[OrderID]
FROM (
    SELECT [o].[OrderID], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID], [o].[EmployeeID] ORDER BY [o].[OrderID]) AS [row]
    FROM [Orders] AS [o]
) AS [o0]
WHERE [o0].[row] <= 1
""");
    }

    public override async Task GroupBy_Select_Entire_Entity_OrderBy_navigation(bool async)
    {
        await base.GroupBy_Select_Entire_Entity_OrderBy_navigation(async);

        AssertSql(
            """
SELECT [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate]
FROM (
    SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID] ORDER BY [o].[OrderID]) AS [row]
    FROM [Orders] AS [o]
) AS [o0]
LEFT JOIN [Customers] AS [c] ON [o0].[CustomerID] = [c].[CustomerID]
WHERE [o0].[row] <= 1
ORDER BY [c].[City], [o0].[OrderID]
""");
    }

    public override async Task GroupBy_Select_Entire_Entity_Select_navigation_member(bool async)
    {
        await base.GroupBy_Select_Entire_Entity_Select_navigation_member(async);

        AssertSql(
            """
SELECT [o0].[OrderID], [c].[City]
FROM (
    SELECT [o].[OrderID], [o].[CustomerID], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID] ORDER BY [o].[OrderID]) AS [row]
    FROM [Orders] AS [o]
) AS [o0]
LEFT JOIN [Customers] AS [c] ON [o0].[CustomerID] = [c].[CustomerID]
WHERE [o0].[row] <= 1
""");
    }

    public override async Task GroupBy_Select_Entire_Entity_Where_navigation(bool async)
    {
        await base.GroupBy_Select_Entire_Entity_Where_navigation(async);

        AssertSql(
            """
SELECT [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate]
FROM (
    SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID] ORDER BY [o].[OrderID]) AS [row]
    FROM [Orders] AS [o]
) AS [o0]
LEFT JOIN [Customers] AS [c] ON [o0].[CustomerID] = [c].[CustomerID]
WHERE [o0].[row] <= 1 AND [c].[City] = N'London'
""");
    }

    public override async Task GroupBy_Select_Entire_Entity_Select_referenced_twice(bool async)
    {
        await base.GroupBy_Select_Entire_Entity_Select_referenced_twice(async);

        AssertSql(
            """
SELECT [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate]
FROM (
    SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID] ORDER BY [o].[OrderID]) AS [row]
    FROM [Orders] AS [o]
) AS [o0]
WHERE [o0].[row] <= 1
""");
    }

    public override async Task GroupBy_Select_Entire_Entity_Join(bool async)
    {
        await base.GroupBy_Select_Entire_Entity_Join(async);

        AssertSql(
            """
SELECT [o0].[OrderID], [c].[City]
FROM (
    SELECT [o].[OrderID], [o].[CustomerID], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID] ORDER BY [o].[OrderID]) AS [row]
    FROM [Orders] AS [o]
) AS [o0]
INNER JOIN [Customers] AS [c] ON [o0].[CustomerID] = [c].[CustomerID]
WHERE [o0].[row] <= 1
""");
    }

    public override async Task GroupBy_Select_Entire_Entity_Order(bool async)
    {
        await base.GroupBy_Select_Entire_Entity_Order(async);

        AssertSql(
            """
SELECT [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate]
FROM (
    SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID] ORDER BY [o].[OrderID]) AS [row]
    FROM [Orders] AS [o]
) AS [o0]
WHERE [o0].[row] <= 1
ORDER BY [o0].[EmployeeID], [o0].[OrderID]
""");
    }

    public override async Task GroupBy_aggregate_join_with_group_result(bool async)
    {
        await base.GroupBy_aggregate_join_with_group_result(async);

        AssertSql(
            """
SELECT [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate]
FROM (
    SELECT [o].[CustomerID] AS [Key], MAX([o].[OrderDate]) AS [LastOrderDate]
    FROM [Orders] AS [o]
    GROUP BY [o].[CustomerID]
) AS [o1]
INNER JOIN [Orders] AS [o0] ON ([o1].[Key] = [o0].[CustomerID] OR ([o1].[Key] IS NULL AND [o0].[CustomerID] IS NULL)) AND ([o1].[LastOrderDate] = [o0].[OrderDate] OR ([o1].[LastOrderDate] IS NULL AND [o0].[OrderDate] IS NULL))
""");
    }

    public override async Task GroupBy_aggregate_from_right_side_of_join(bool async)
    {
        await base.GroupBy_aggregate_from_right_side_of_join(async);

        AssertSql(
            """
@p='10'

SELECT [c].[CustomerID], [c].[Address], [c].[City], [c].[CompanyName], [c].[ContactName], [c].[ContactTitle], [c].[Country], [c].[Fax], [c].[Phone], [c].[PostalCode], [c].[Region], [o0].[Max]
FROM [Customers] AS [c]
INNER JOIN (
    SELECT [o].[CustomerID] AS [Key], MAX([o].[OrderDate]) AS [Max]
    FROM [Orders] AS [o]
    GROUP BY [o].[CustomerID]
) AS [o0] ON [c].[CustomerID] = [o0].[Key]
ORDER BY [o0].[Max], [c].[CustomerID]
OFFSET @p ROWS FETCH NEXT @p ROWS ONLY
""");
    }

    public override async Task GroupBy_aggregate_join_another_GroupBy_aggregate(bool async)
    {
        await base.GroupBy_aggregate_join_another_GroupBy_aggregate(async);

        AssertSql(
            """
SELECT [o1].[Key], [o1].[Total], [o2].[ThatYear]
FROM (
    SELECT [o].[CustomerID] AS [Key], COUNT(*) AS [Total]
    FROM [Orders] AS [o]
    GROUP BY [o].[CustomerID]
) AS [o1]
INNER JOIN (
    SELECT [o0].[CustomerID] AS [Key], COUNT(*) AS [ThatYear]
    FROM [Orders] AS [o0]
    WHERE DATEPART(year, [o0].[OrderDate]) = 1997
    GROUP BY [o0].[CustomerID]
) AS [o2] ON [o1].[Key] = [o2].[Key]
""");
    }

    public override async Task GroupBy_aggregate_after_skip_0_take_0(bool async)
    {
        await base.GroupBy_aggregate_after_skip_0_take_0(async);

        AssertSql(
            """
SELECT [o0].[CustomerID] AS [Key], COUNT(*) AS [Total]
FROM (
    SELECT [o].[CustomerID]
    FROM [Orders] AS [o]
    WHERE 0 = 1
) AS [o0]
GROUP BY [o0].[CustomerID]
""");
    }

    public override async Task GroupBy_skip_0_take_0_aggregate(bool async)
    {
        await base.GroupBy_skip_0_take_0_aggregate(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], COUNT(*) AS [Total]
FROM [Orders] AS [o]
WHERE [o].[OrderID] > 10500
GROUP BY [o].[CustomerID]
HAVING 0 = 1
""");
    }

    public override async Task GroupBy_aggregate_followed_another_GroupBy_aggregate(bool async)
    {
        await base.GroupBy_aggregate_followed_another_GroupBy_aggregate(async);

        AssertSql(
            """
SELECT [o1].[CustomerID] AS [Key], COUNT(*) AS [Count]
FROM (
    SELECT [o0].[CustomerID]
    FROM (
        SELECT [o].[CustomerID], DATEPART(year, [o].[OrderDate]) AS [Year]
        FROM [Orders] AS [o]
    ) AS [o0]
    GROUP BY [o0].[CustomerID], [o0].[Year]
) AS [o1]
GROUP BY [o1].[CustomerID]
""");
    }

    public override async Task GroupBy_aggregate_without_selectMany_selecting_first(bool async)
    {
        await base.GroupBy_aggregate_without_selectMany_selecting_first(async);

        AssertSql(
            """
SELECT [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate]
FROM (
    SELECT MIN([o].[OrderID]) AS [c]
    FROM [Orders] AS [o]
    GROUP BY [o].[CustomerID]
) AS [o1]
CROSS JOIN [Orders] AS [o0]
WHERE [o0].[OrderID] = [o1].[c]
""");
    }

    public override async Task GroupBy_aggregate_left_join_GroupBy_aggregate_left_join(bool async)
    {
        await base.GroupBy_aggregate_left_join_GroupBy_aggregate_left_join(async);

        AssertSql(
            """
SELECT [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate]
FROM (
    SELECT MIN([o].[OrderID]) AS [c]
    FROM [Orders] AS [o]
    GROUP BY [o].[CustomerID]
) AS [t]
CROSS JOIN [Orders] AS [o0]
WHERE [o0].[OrderID] = [t].[c]
""");
    }

    public override async Task GroupBy_with_result_selector_selecting_grouping_element_list(bool async)
    {
        await base.GroupBy_with_result_selector_selecting_grouping_element_list(async);

        AssertSql(
            """
SELECT [o].[CustomerID], DENSE_RANK() OVER(ORDER BY [o].[CustomerID]), [o].[OrderID]
FROM [Orders] AS [o]
ORDER BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Take_selecting_grouping_element_list(bool async)
    {
        await base.GroupBy_Take_selecting_grouping_element_list(async);

        AssertSql(
            """
@p='5'

SELECT [o1].[CustomerID], [o0].[OrderID]
FROM (
    SELECT TOP(@p) [o].[CustomerID]
    FROM [Orders] AS [o]
    GROUP BY [o].[CustomerID]
    ORDER BY [o].[CustomerID]
) AS [o1]
LEFT JOIN [Orders] AS [o0] ON [o1].[CustomerID] = [o0].[CustomerID] OR ([o1].[CustomerID] IS NULL AND [o0].[CustomerID] IS NULL)
ORDER BY [o1].[CustomerID]
""");
    }

    public override async Task GroupBy_Skip_selecting_grouping_element_list(bool async)
    {
        await base.GroupBy_Skip_selecting_grouping_element_list(async);

        AssertSql(
            """
@p='85'

SELECT [o1].[CustomerID], [o0].[OrderID]
FROM (
    SELECT [o].[CustomerID]
    FROM [Orders] AS [o]
    GROUP BY [o].[CustomerID]
    ORDER BY [o].[CustomerID]
    OFFSET @p ROWS
) AS [o1]
LEFT JOIN [Orders] AS [o0] ON [o1].[CustomerID] = [o0].[CustomerID] OR ([o1].[CustomerID] IS NULL AND [o0].[CustomerID] IS NULL)
ORDER BY [o1].[CustomerID]
""");
    }

    public override async Task GroupBy_Where_aggregate_selecting_grouping_element_list(bool async)
    {
        await base.GroupBy_Where_aggregate_selecting_grouping_element_list(async);

        AssertSql(
            """
SELECT [o1].[CustomerID], [o0].[OrderID]
FROM (
    SELECT [o].[CustomerID]
    FROM [Orders] AS [o]
    GROUP BY [o].[CustomerID]
    HAVING COUNT(*) > 10
) AS [o1]
LEFT JOIN [Orders] AS [o0] ON [o1].[CustomerID] = [o0].[CustomerID] OR ([o1].[CustomerID] IS NULL AND [o0].[CustomerID] IS NULL)
ORDER BY [o1].[CustomerID]
""");
    }

    public override async Task GroupBy_OrderBy_aggregate_selecting_grouping_element_list(bool async)
    {
        await base.GroupBy_OrderBy_aggregate_selecting_grouping_element_list(async);

        AssertSql(
            """
SELECT [o1].[CustomerID], [o2].[OrderID]
FROM (
    SELECT [o].[CustomerID], COUNT(*) AS [c]
    FROM [Orders] AS [o]
    WHERE [o].[CustomerID] LIKE N'A%'
    GROUP BY [o].[CustomerID]
) AS [o1]
LEFT JOIN (
    SELECT [o0].[OrderID], [o0].[CustomerID]
    FROM [Orders] AS [o0]
    WHERE [o0].[CustomerID] LIKE N'A%'
) AS [o2] ON [o1].[CustomerID] = [o2].[CustomerID] OR ([o1].[CustomerID] IS NULL AND [o2].[CustomerID] IS NULL)
ORDER BY [o1].[c], [o1].[CustomerID]
""");
    }

    public override async Task GroupBy_selecting_grouping_element_list_with_translated_key(bool async)
    {
        await base.GroupBy_selecting_grouping_element_list_with_translated_key(async);

        AssertSql(
            """
SELECT [o1].[c], [o1].[CustomerID], [o0].[OrderID]
FROM (
    SELECT UPPER([o].[CustomerID]) AS [c], [o].[CustomerID]
    FROM [Orders] AS [o]
    GROUP BY [o].[CustomerID]
) AS [o1]
LEFT JOIN [Orders] AS [o0] ON [o1].[CustomerID] = [o0].[CustomerID] OR ([o1].[CustomerID] IS NULL AND [o0].[CustomerID] IS NULL)
ORDER BY [o1].[CustomerID]
""");
    }

    public override async Task GroupBy_nullable_key_selecting_grouping_element_list_with_aggregate(bool async)
    {
        await base.GroupBy_nullable_key_selecting_grouping_element_list_with_aggregate(async);

        AssertSql(
            """
SELECT [c1].[Region], [c1].[c], [c0].[CustomerID]
FROM (
    SELECT [c].[Region], COUNT(*) AS [c]
    FROM [Customers] AS [c]
    GROUP BY [c].[Region]
) AS [c1]
LEFT JOIN [Customers] AS [c0] ON [c1].[Region] = [c0].[Region] OR ([c1].[Region] IS NULL AND [c0].[Region] IS NULL)
ORDER BY [c1].[Region]
""");
    }

    public override async Task GroupBy_selecting_grouping_element_list_with_converted_key(bool async)
    {
        await base.GroupBy_selecting_grouping_element_list_with_converted_key(async);

        AssertSql(
            """
SELECT [o1].[c], [o1].[Quantity], [o0].[OrderID], [o0].[ProductID]
FROM (
    SELECT CAST([o].[Quantity] AS int) AS [c], [o].[Quantity]
    FROM [Order Details] AS [o]
    GROUP BY [o].[Quantity]
) AS [o1]
LEFT JOIN [Order Details] AS [o0] ON [o1].[Quantity] = [o0].[Quantity]
ORDER BY [o1].[Quantity], [o0].[OrderID]
""");
    }

    public override async Task GroupBy_selecting_grouping_element_list_with_nullable_converted_key(bool async)
    {
        await base.GroupBy_selecting_grouping_element_list_with_nullable_converted_key(async);

        AssertSql(
            """
SELECT [e].[EmployeeID], DENSE_RANK() OVER(ORDER BY [e].[EmployeeID])
FROM [Employees] AS [e]
ORDER BY [e].[EmployeeID]
""");
    }

    public override async Task GroupBy_selecting_grouping_element_list(bool async)
    {
        await base.GroupBy_selecting_grouping_element_list(async);

        AssertSql(
            """
SELECT [o].[CustomerID], DENSE_RANK() OVER(ORDER BY [o].[CustomerID]), [o].[OrderID]
FROM [Orders] AS [o]
ORDER BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_selecting_grouping_element_array_with_key(bool async)
    {
        await base.GroupBy_selecting_grouping_element_array_with_key(async);

        AssertSql(
            """
SELECT [o].[CustomerID], DENSE_RANK() OVER(ORDER BY [o].[CustomerID]), [o].[OrderID]
FROM [Orders] AS [o]
ORDER BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_with_element_selector_selecting_grouping_element_list(bool async)
    {
        await base.GroupBy_with_element_selector_selecting_grouping_element_list(async);

        AssertSql(
            """
SELECT [o].[CustomerID], DENSE_RANK() OVER(ORDER BY [o].[CustomerID]), [o].[OrderID]
FROM [Orders] AS [o]
ORDER BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_selecting_grouping_element_list_with_aggregate(bool async)
    {
        await base.GroupBy_selecting_grouping_element_list_with_aggregate(async);

        AssertSql(
            """
SELECT [o1].[CustomerID], [o1].[c], [o0].[OrderID]
FROM (
    SELECT [o].[CustomerID], COUNT(*) AS [c]
    FROM [Orders] AS [o]
    GROUP BY [o].[CustomerID]
) AS [o1]
LEFT JOIN [Orders] AS [o0] ON [o1].[CustomerID] = [o0].[CustomerID] OR ([o1].[CustomerID] IS NULL AND [o0].[CustomerID] IS NULL)
ORDER BY [o1].[CustomerID]
""");
    }

    public override async Task GroupBy_selecting_filtered_grouping_element_list(bool async)
    {
        await base.GroupBy_selecting_filtered_grouping_element_list(async);

        AssertSql(
            """
SELECT [o1].[CustomerID], [o2].[OrderID]
FROM (
    SELECT [o].[CustomerID]
    FROM [Orders] AS [o]
    GROUP BY [o].[CustomerID]
) AS [o1]
LEFT JOIN (
    SELECT [o0].[OrderID], [o0].[CustomerID]
    FROM [Orders] AS [o0]
    WHERE [o0].[OrderID] > 10500
) AS [o2] ON [o1].[CustomerID] = [o2].[CustomerID] OR ([o1].[CustomerID] IS NULL AND [o2].[CustomerID] IS NULL)
ORDER BY [o1].[CustomerID]
""");
    }

    public override async Task GroupBy_selecting_grouping_element_list_with_Take(bool async)
    {
        await base.GroupBy_selecting_grouping_element_list_with_Take(async);

        AssertSql(
            """
@p='5'

SELECT [o1].[CustomerID], [o0].[OrderID]
FROM (
    SELECT TOP(@p) [o].[CustomerID]
    FROM [Orders] AS [o]
    GROUP BY [o].[CustomerID]
    ORDER BY [o].[CustomerID]
) AS [o1]
LEFT JOIN [Orders] AS [o0] ON [o1].[CustomerID] = [o0].[CustomerID] OR ([o1].[CustomerID] IS NULL AND [o0].[CustomerID] IS NULL)
ORDER BY [o1].[CustomerID]
""");
    }

    public override async Task GroupBy_selecting_grouping_key_list(bool async)
    {
        await base.GroupBy_selecting_grouping_key_list(async);

        AssertSql(
            """
SELECT [o].[CustomerID], DENSE_RANK() OVER(ORDER BY [o].[CustomerID])
FROM [Orders] AS [o]
ORDER BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_with_grouping_key_using_Like(bool async)
    {
        await base.GroupBy_with_grouping_key_using_Like(async);

        AssertSql(
            """
SELECT [o0].[Key], COUNT(*) AS [Count]
FROM (
    SELECT CASE
        WHEN [o].[CustomerID] LIKE N'A%' AND [o].[CustomerID] IS NOT NULL THEN CAST(1 AS bit)
        ELSE CAST(0 AS bit)
    END AS [Key]
    FROM [Orders] AS [o]
) AS [o0]
GROUP BY [o0].[Key]
""");
    }

    public override async Task GroupBy_with_grouping_key_DateTime_Day(bool async)
    {
        await base.GroupBy_with_grouping_key_DateTime_Day(async);

        AssertSql(
            """
SELECT [o0].[Key], COUNT(*) AS [Count]
FROM (
    SELECT DATEPART(day, [o].[OrderDate]) AS [Key]
    FROM [Orders] AS [o]
) AS [o0]
GROUP BY [o0].[Key]
""");
    }

    public override async Task GroupBy_with_cast_inside_grouping_aggregate(bool async)
    {
        await base.GroupBy_with_cast_inside_grouping_aggregate(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], COUNT(*) AS [Count], ISNULL(SUM(CAST([o].[OrderID] AS bigint)), CAST(0 AS bigint)) AS [Sum]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task Complex_query_with_groupBy_in_subquery1(bool async)
    {
        await base.Complex_query_with_groupBy_in_subquery1(async);

        AssertSql(
            """
SELECT [c].[CustomerID], [o0].[Sum], [o0].[CustomerID]
FROM [Customers] AS [c]
OUTER APPLY (
    SELECT ISNULL(SUM([o].[OrderID]), 0) AS [Sum], [o].[CustomerID]
    FROM [Orders] AS [o]
    WHERE [c].[CustomerID] = [o].[CustomerID]
    GROUP BY [o].[CustomerID]
) AS [o0]
ORDER BY [c].[CustomerID]
""");
    }

    public override async Task Complex_query_with_groupBy_in_subquery2(bool async)
    {
        await base.Complex_query_with_groupBy_in_subquery2(async);

        AssertSql(
            """
SELECT [c].[CustomerID], [o0].[Max], [o0].[Sum], [o0].[CustomerID]
FROM [Customers] AS [c]
OUTER APPLY (
    SELECT MAX(CAST(LEN([o].[CustomerID]) AS int)) AS [Max], ISNULL(SUM([o].[OrderID]), 0) AS [Sum], [o].[CustomerID]
    FROM [Orders] AS [o]
    WHERE [c].[CustomerID] = [o].[CustomerID]
    GROUP BY [o].[CustomerID]
) AS [o0]
ORDER BY [c].[CustomerID]
""");
    }

    public override async Task Complex_query_with_groupBy_in_subquery3(bool async)
    {
        await base.Complex_query_with_groupBy_in_subquery3(async);

        AssertSql(
            """
SELECT [c].[CustomerID], [o0].[Max], [o0].[Sum], [o0].[CustomerID]
FROM [Customers] AS [c]
OUTER APPLY (
    SELECT MAX(CAST(LEN([o].[CustomerID]) AS int)) AS [Max], ISNULL(SUM([o].[OrderID]), 0) AS [Sum], [o].[CustomerID]
    FROM [Orders] AS [o]
    GROUP BY [o].[CustomerID]
) AS [o0]
ORDER BY [c].[CustomerID]
""");
    }

    public override async Task Group_by_with_projection_into_DTO(bool async)
    {
        await base.Group_by_with_projection_into_DTO(async);

        AssertSql(
            """
SELECT CAST([o].[OrderID] AS bigint) AS [Id], COUNT(*) AS [Count]
FROM [Orders] AS [o]
GROUP BY [o].[OrderID]
""");
    }

    public override async Task Where_select_function_groupby_followed_by_another_select_with_aggregates(bool async)
    {
        await base.Where_select_function_groupby_followed_by_another_select_with_aggregates(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], ISNULL(SUM(CASE
    WHEN 2020 - DATEPART(year, [o].[OrderDate]) <= 30 THEN [o].[OrderID]
    ELSE 0
END), 0) AS [Sum1], ISNULL(SUM(CASE
    WHEN 2020 - DATEPART(year, [o].[OrderDate]) > 30 AND 2020 - DATEPART(year, [o].[OrderDate]) <= 60 THEN [o].[OrderID]
    ELSE 0
END), 0) AS [Sum2]
FROM [Orders] AS [o]
WHERE [o].[CustomerID] LIKE N'A%'
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task Group_by_column_project_constant(bool async)
    {
        await base.Group_by_column_project_constant(async);

        AssertSql(
            """
SELECT 42
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
ORDER BY [o].[CustomerID]
""");
    }

    public override async Task Key_plus_key_in_projection(bool async)
    {
        await base.Key_plus_key_in_projection(async);

        AssertSql(
            """
SELECT [o].[OrderID] + [o].[OrderID] AS [Value], AVG(CAST([o].[OrderID] AS float)) AS [Average]
FROM [Orders] AS [o]
GROUP BY [o].[OrderID]
""");
    }

    public override async Task Group_by_with_arithmetic_operation_inside_aggregate(bool async)
    {
        await base.Group_by_with_arithmetic_operation_inside_aggregate(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], ISNULL(SUM([o].[OrderID] + CAST(LEN([o].[CustomerID]) AS int)), 0) AS [Sum]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_scalar_subquery(bool async)
    {
        await base.GroupBy_scalar_subquery(async);

        AssertSql(
            """
SELECT [o0].[Key], COUNT(*) AS [Count]
FROM (
    SELECT (
        SELECT TOP(1) [c].[ContactName]
        FROM [Customers] AS [c]
        WHERE [c].[CustomerID] = [o].[CustomerID]) AS [Key]
    FROM [Orders] AS [o]
) AS [o0]
GROUP BY [o0].[Key]
""");
    }

    public override async Task AsEnumerable_in_subquery_for_GroupBy(bool async)
    {
        await base.AsEnumerable_in_subquery_for_GroupBy(async);

        AssertSql(
            """
SELECT [c].[CustomerID], [c].[Address], [c].[City], [c].[CompanyName], [c].[ContactName], [c].[ContactTitle], [c].[Country], [c].[Fax], [c].[Phone], [c].[PostalCode], [c].[Region], [s].[OrderID], [s].[CustomerID], [s].[EmployeeID], [s].[OrderDate], [s].[CustomerID0]
FROM [Customers] AS [c]
OUTER APPLY (
    SELECT [o3].[OrderID], [o3].[CustomerID], [o3].[EmployeeID], [o3].[OrderDate], [o1].[CustomerID] AS [CustomerID0]
    FROM (
        SELECT [o].[CustomerID]
        FROM [Orders] AS [o]
        WHERE [o].[CustomerID] = [c].[CustomerID]
        GROUP BY [o].[CustomerID]
    ) AS [o1]
    LEFT JOIN (
        SELECT [o2].[OrderID], [o2].[CustomerID], [o2].[EmployeeID], [o2].[OrderDate]
        FROM (
            SELECT [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate], ROW_NUMBER() OVER(PARTITION BY [o0].[CustomerID] ORDER BY [o0].[OrderDate] DESC) AS [row]
            FROM [Orders] AS [o0]
            WHERE [o0].[CustomerID] = [c].[CustomerID]
        ) AS [o2]
        WHERE [o2].[row] <= 1
    ) AS [o3] ON [o1].[CustomerID] = [o3].[CustomerID] OR ([o1].[CustomerID] IS NULL AND [o3].[CustomerID] IS NULL)
) AS [s]
WHERE [c].[CustomerID] LIKE N'F%'
ORDER BY [c].[CustomerID]
""");
    }

    public override async Task GroupBy_aggregate_from_multiple_query_in_same_projection(bool async)
    {
        await base.GroupBy_aggregate_from_multiple_query_in_same_projection(async);

        AssertSql(
            """
SELECT [o1].[CustomerID], [e0].[Key], [e0].[C], [e0].[c0]
FROM (
    SELECT [o].[CustomerID]
    FROM [Orders] AS [o]
    GROUP BY [o].[CustomerID]
) AS [o1]
OUTER APPLY (
    SELECT TOP(1) [e].[City] AS [Key], COUNT(*) + (
        SELECT COUNT(*)
        FROM [Orders] AS [o0]
        WHERE [o1].[CustomerID] = [o0].[CustomerID] OR ([o1].[CustomerID] IS NULL AND [o0].[CustomerID] IS NULL)) AS [C], 1 AS [c0]
    FROM [Employees] AS [e]
    WHERE [e].[City] = N'Seattle'
    GROUP BY [e].[City]
    ORDER BY (SELECT 1)
) AS [e0]
""");
    }

    public override async Task GroupBy_aggregate_from_multiple_query_in_same_projection_2(bool async)
    {
        await base.GroupBy_aggregate_from_multiple_query_in_same_projection_2(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], ISNULL((
    SELECT TOP(1) COUNT(*) + MIN([o].[OrderID])
    FROM [Employees] AS [e]
    WHERE [e].[City] = N'Seattle'
    GROUP BY [e].[City]
    ORDER BY (SELECT 1)), 0) AS [A]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_aggregate_from_multiple_query_in_same_projection_3(bool async)
    {
        await base.GroupBy_aggregate_from_multiple_query_in_same_projection_3(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], ISNULL((
    SELECT TOP(1) COUNT(*) + (
        SELECT COUNT(*)
        FROM [Orders] AS [o0]
        WHERE [o].[CustomerID] = [o0].[CustomerID] OR ([o].[CustomerID] IS NULL AND [o0].[CustomerID] IS NULL))
    FROM [Employees] AS [e]
    WHERE [e].[City] = N'Seattle'
    GROUP BY [e].[City]
    ORDER BY COUNT(*) + (
        SELECT COUNT(*)
        FROM [Orders] AS [o0]
        WHERE [o].[CustomerID] = [o0].[CustomerID] OR ([o].[CustomerID] IS NULL AND [o0].[CustomerID] IS NULL))), 0) AS [A]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_aggregate_from_multiple_query_in_same_predicate(bool async)
    {
        await base.GroupBy_aggregate_from_multiple_query_in_same_predicate(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], (
    SELECT TOP(1) [e].[City]
    FROM [Employees] AS [e]
    GROUP BY [e].[City]
    HAVING COUNT(*) + (
        SELECT COUNT(*)
        FROM [Orders] AS [o0]
        WHERE [o].[CustomerID] = [o0].[CustomerID] OR ([o].[CustomerID] IS NULL AND [o0].[CustomerID] IS NULL)) > 5
    ORDER BY [e].[City]) AS [A]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_aggregate_from_multiple_query_with_predicate_on_inner_key(bool async)
    {
        await base.GroupBy_aggregate_from_multiple_query_with_predicate_on_inner_key(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], ISNULL((
    SELECT TOP(1) (
        SELECT COUNT(*)
        FROM [Orders] AS [o0]
        WHERE ([o].[CustomerID] = [o0].[CustomerID] OR ([o].[CustomerID] IS NULL AND [o0].[CustomerID] IS NULL)) AND CAST(LEN([e].[City]) AS int) > 3)
    FROM [Employees] AS [e]
    WHERE [e].[City] = N'Seattle'
    GROUP BY [e].[City]
    ORDER BY (
        SELECT COUNT(*)
        FROM [Orders] AS [o0]
        WHERE ([o].[CustomerID] = [o0].[CustomerID] OR ([o].[CustomerID] IS NULL AND [o0].[CustomerID] IS NULL)) AND CAST(LEN([e].[City]) AS int) > 3)), 0) AS [A]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_aggregate_from_multiple_query_with_predicate_on_both_keys(bool async)
    {
        await base.GroupBy_aggregate_from_multiple_query_with_predicate_on_both_keys(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], ISNULL((
    SELECT TOP(1) (
        SELECT COUNT(*)
        FROM [Orders] AS [o0]
        WHERE ([o].[CustomerID] = [o0].[CustomerID] OR ([o].[CustomerID] IS NULL AND [o0].[CustomerID] IS NULL)) AND [o0].[OrderID] > CAST(LEN([e].[City]) AS int))
    FROM [Employees] AS [e]
    WHERE [e].[City] = N'Seattle'
    GROUP BY [e].[City]
    ORDER BY (
        SELECT COUNT(*)
        FROM [Orders] AS [o0]
        WHERE ([o].[CustomerID] = [o0].[CustomerID] OR ([o].[CustomerID] IS NULL AND [o0].[CustomerID] IS NULL)) AND [o0].[OrderID] > CAST(LEN([e].[City]) AS int))), 0) AS [A]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_aggregate_from_multiple_query_with_inner_aggregate_over_outer_key(bool async)
    {
        await base.GroupBy_aggregate_from_multiple_query_with_inner_aggregate_over_outer_key(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], ISNULL((
    SELECT TOP(1) (
        SELECT ISNULL(SUM([e1].[c]), 0)
        FROM (
            SELECT CAST(LEN([o].[CustomerID]) AS int) AS [c]
            FROM [Employees] AS [e0]
            WHERE [e0].[City] = N'Seattle' AND ([e].[City] = [e0].[City] OR ([e].[City] IS NULL AND [e0].[City] IS NULL))
        ) AS [e1])
    FROM [Employees] AS [e]
    WHERE [e].[City] = N'Seattle'
    GROUP BY [e].[City]
    ORDER BY (
        SELECT ISNULL(SUM([e1].[c]), 0)
        FROM (
            SELECT CAST(LEN([o].[CustomerID]) AS int) AS [c]
            FROM [Employees] AS [e0]
            WHERE [e0].[City] = N'Seattle' AND ([e].[City] = [e0].[City] OR ([e].[City] IS NULL AND [e0].[City] IS NULL))
        ) AS [e1])), 0) AS [A]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_aggregate_from_multiple_query_with_subquery_selector_over_outer_element(bool async)
    {
        await base.GroupBy_aggregate_from_multiple_query_with_subquery_selector_over_outer_element(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], ISNULL((
    SELECT TOP(1) (
        SELECT ISNULL(SUM([s].[value]), 0)
        FROM [Orders] AS [o0]
        OUTER APPLY (
            SELECT COUNT(*) AS [value]
            FROM [Orders] AS [o1]
            WHERE [o1].[CustomerID] = [o0].[CustomerID] OR ([o1].[CustomerID] IS NULL AND [o0].[CustomerID] IS NULL)
        ) AS [s]
        WHERE [o].[CustomerID] = [o0].[CustomerID] OR ([o].[CustomerID] IS NULL AND [o0].[CustomerID] IS NULL))
    FROM [Employees] AS [e]
    GROUP BY [e].[City]
    ORDER BY [e].[City]), 0) AS [A]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_aggregate_from_multiple_query_LongCount_with_predicate_on_both_keys(bool async)
    {
        await base.GroupBy_aggregate_from_multiple_query_LongCount_with_predicate_on_both_keys(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], ISNULL((
    SELECT TOP(1) (
        SELECT COUNT_BIG(*)
        FROM [Orders] AS [o0]
        WHERE ([o].[CustomerID] = [o0].[CustomerID] OR ([o].[CustomerID] IS NULL AND [o0].[CustomerID] IS NULL)) AND [o0].[OrderID] > 10500 + CAST(LEN([e].[City]) AS int))
    FROM [Employees] AS [e]
    WHERE [e].[City] = N'Seattle'
    GROUP BY [e].[City]
    ORDER BY (
        SELECT COUNT_BIG(*)
        FROM [Orders] AS [o0]
        WHERE ([o].[CustomerID] = [o0].[CustomerID] OR ([o].[CustomerID] IS NULL AND [o0].[CustomerID] IS NULL)) AND [o0].[OrderID] > 10500 + CAST(LEN([e].[City]) AS int))), CAST(0 AS bigint)) AS [A]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_aggregate_from_multiple_query_Average_over_both_keys(bool async)
    {
        await base.GroupBy_aggregate_from_multiple_query_Average_over_both_keys(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], ISNULL((
    SELECT TOP(1) (
        SELECT AVG([s].[value])
        FROM [Orders] AS [o0]
        OUTER APPLY (
            SELECT CAST([o0].[OrderID] + CAST(LEN([e].[City]) AS int) AS decimal(18,2)) AS [value]
        ) AS [s]
        WHERE [o].[CustomerID] = [o0].[CustomerID] OR ([o].[CustomerID] IS NULL AND [o0].[CustomerID] IS NULL))
    FROM [Employees] AS [e]
    WHERE [e].[City] = N'Seattle'
    GROUP BY [e].[City]
    ORDER BY (
        SELECT AVG([s0].[value])
        FROM [Orders] AS [o0]
        OUTER APPLY (
            SELECT CAST([o0].[OrderID] + CAST(LEN([e].[City]) AS int) AS decimal(18,2)) AS [value]
        ) AS [s0]
        WHERE [o].[CustomerID] = [o0].[CustomerID] OR ([o].[CustomerID] IS NULL AND [o0].[CustomerID] IS NULL))), 0.0) AS [A]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_aggregate_from_multiple_query_All_with_predicate_on_both_keys(bool async)
    {
        await base.GroupBy_aggregate_from_multiple_query_All_with_predicate_on_both_keys(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], ISNULL((
    SELECT TOP(1) CASE
        WHEN NOT EXISTS (
            SELECT 1
            FROM [Orders] AS [o0]
            WHERE ([o].[CustomerID] = [o0].[CustomerID] OR ([o].[CustomerID] IS NULL AND [o0].[CustomerID] IS NULL)) AND CASE
                WHEN [o0].[OrderID] > 10500 + CAST(LEN([e].[City]) AS int) THEN CAST(0 AS bit)
                ELSE CAST(1 AS bit)
            END = CAST(1 AS bit)) THEN CAST(1 AS bit)
        ELSE CAST(0 AS bit)
    END
    FROM [Employees] AS [e]
    WHERE [e].[City] = N'Seattle'
    GROUP BY [e].[City]
    ORDER BY CASE
        WHEN NOT EXISTS (
            SELECT 1
            FROM [Orders] AS [o0]
            WHERE ([o].[CustomerID] = [o0].[CustomerID] OR ([o].[CustomerID] IS NULL AND [o0].[CustomerID] IS NULL)) AND CASE
                WHEN [o0].[OrderID] > 10500 + CAST(LEN([e].[City]) AS int) THEN CAST(0 AS bit)
                ELSE CAST(1 AS bit)
            END = CAST(1 AS bit)) THEN CAST(1 AS bit)
        ELSE CAST(0 AS bit)
    END), CAST(0 AS bit)) AS [A]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_aggregate_from_multiple_query_over_filtered_distinct_element(bool async)
    {
        await base.GroupBy_aggregate_from_multiple_query_over_filtered_distinct_element(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], ISNULL((
    SELECT TOP(1) (
        SELECT COUNT(*)
        FROM (
            SELECT DISTINCT [o0].[EmployeeID]
            FROM [Orders] AS [o0]
            WHERE ([o].[CustomerID] = [o0].[CustomerID] OR ([o].[CustomerID] IS NULL AND [o0].[CustomerID] IS NULL)) AND [o0].[OrderID] > 10500 + CAST(LEN([e].[City]) AS int)
        ) AS [o1])
    FROM [Employees] AS [e]
    WHERE [e].[City] = N'Seattle'
    GROUP BY [e].[City]
    ORDER BY (
        SELECT COUNT(*)
        FROM (
            SELECT DISTINCT [o0].[EmployeeID]
            FROM [Orders] AS [o0]
            WHERE ([o].[CustomerID] = [o0].[CustomerID] OR ([o].[CustomerID] IS NULL AND [o0].[CustomerID] IS NULL)) AND [o0].[OrderID] > 10500 + CAST(LEN([e].[City]) AS int)
        ) AS [o1])), 0) AS [A]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_aggregate_over_grouping_in_aggregate_predicate(bool async)
    {
        await base.GroupBy_aggregate_over_grouping_in_aggregate_predicate(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], COUNT([s].[value]) AS [A]
FROM [Orders] AS [o]
OUTER APPLY (
    SELECT CASE
        WHEN [o].[OrderID] = (
            SELECT MAX([o0].[OrderID])
            FROM [Orders] AS [o0]
            WHERE [o].[CustomerID] = [o0].[CustomerID] OR ([o].[CustomerID] IS NULL AND [o0].[CustomerID] IS NULL)) THEN 1
    END AS [value]
) AS [s]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_aggregate_over_grouping_in_aggregate_selector(bool async)
    {
        await base.GroupBy_aggregate_over_grouping_in_aggregate_selector(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], ISNULL(SUM([s].[value]), 0) AS [A]
FROM [Orders] AS [o]
OUTER APPLY (
    SELECT ([o].[OrderID] % 7) * (
        SELECT COUNT(*)
        FROM [Orders] AS [o0]
        WHERE [o].[CustomerID] = [o0].[CustomerID] OR ([o].[CustomerID] IS NULL AND [o0].[CustomerID] IS NULL)) AS [value]
) AS [s]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_aggregate_over_grouping_in_filter_of_grouping_element(bool async)
    {
        await base.GroupBy_aggregate_over_grouping_in_filter_of_grouping_element(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], COUNT([s].[value]) AS [A]
FROM [Orders] AS [o]
OUTER APPLY (
    SELECT CASE
        WHEN [o].[OrderID] > (
            SELECT MIN([o0].[OrderID])
            FROM [Orders] AS [o0]
            WHERE [o].[CustomerID] = [o0].[CustomerID] OR ([o].[CustomerID] IS NULL AND [o0].[CustomerID] IS NULL)) THEN 1
    END AS [value]
) AS [s]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_aggregate_with_subquery_selector(bool async)
    {
        await base.GroupBy_aggregate_with_subquery_selector(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], ISNULL(SUM([s].[value]), 0) AS [A]
FROM [Orders] AS [o]
OUTER APPLY (
    SELECT COUNT(*) AS [value]
    FROM [Order Details] AS [o0]
    WHERE [o0].[OrderID] = [o].[OrderID]
) AS [s]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_aggregate_from_multiple_query_three_levels(bool async)
    {
        await base.GroupBy_aggregate_from_multiple_query_three_levels(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], ISNULL((
    SELECT TOP(1) ISNULL((
        SELECT TOP(1) COUNT(*) + (
            SELECT COUNT(*)
            FROM [Employees] AS [e0]
            WHERE [e0].[City] = N'Seattle' AND ([e].[City] = [e0].[City] OR ([e].[City] IS NULL AND [e0].[City] IS NULL)))
        FROM [Products] AS [p]
        WHERE [p].[ProductID] < 3
        GROUP BY [p].[Discontinued]
        ORDER BY COUNT(*) + (
            SELECT COUNT(*)
            FROM [Employees] AS [e0]
            WHERE [e0].[City] = N'Seattle' AND ([e].[City] = [e0].[City] OR ([e].[City] IS NULL AND [e0].[City] IS NULL)))), 0)
    FROM [Employees] AS [e]
    WHERE [e].[City] = N'Seattle'
    GROUP BY [e].[City]
    ORDER BY ISNULL((
        SELECT TOP(1) COUNT(*) + (
            SELECT COUNT(*)
            FROM [Employees] AS [e0]
            WHERE [e0].[City] = N'Seattle' AND ([e].[City] = [e0].[City] OR ([e].[City] IS NULL AND [e0].[City] IS NULL)))
        FROM [Products] AS [p]
        WHERE [p].[ProductID] < 3
        GROUP BY [p].[Discontinued]
        ORDER BY COUNT(*) + (
            SELECT COUNT(*)
            FROM [Employees] AS [e0]
            WHERE [e0].[City] = N'Seattle' AND ([e].[City] = [e0].[City] OR ([e].[City] IS NULL AND [e0].[City] IS NULL)))), 0)), 0) AS [A]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_aggregate_from_multiple_query_three_levels_with_middle_aggregate_over_outer_key(bool async)
    {
        await base.GroupBy_aggregate_from_multiple_query_three_levels_with_middle_aggregate_over_outer_key(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], ISNULL((
    SELECT TOP(1) ISNULL((
        SELECT TOP(1) COUNT(*) + (
            SELECT ISNULL(SUM([e1].[c]), 0)
            FROM (
                SELECT CAST(LEN([o].[CustomerID]) AS int) AS [c]
                FROM [Employees] AS [e0]
                WHERE [e0].[City] = N'Seattle' AND ([e].[City] = [e0].[City] OR ([e].[City] IS NULL AND [e0].[City] IS NULL))
            ) AS [e1])
        FROM [Products] AS [p]
        WHERE [p].[ProductID] < 3
        GROUP BY [p].[Discontinued]
        ORDER BY COUNT(*) + (
            SELECT ISNULL(SUM([e1].[c]), 0)
            FROM (
                SELECT CAST(LEN([o].[CustomerID]) AS int) AS [c]
                FROM [Employees] AS [e0]
                WHERE [e0].[City] = N'Seattle' AND ([e].[City] = [e0].[City] OR ([e].[City] IS NULL AND [e0].[City] IS NULL))
            ) AS [e1])), 0)
    FROM [Employees] AS [e]
    WHERE [e].[City] = N'Seattle'
    GROUP BY [e].[City]
    ORDER BY ISNULL((
        SELECT TOP(1) COUNT(*) + (
            SELECT ISNULL(SUM([e1].[c]), 0)
            FROM (
                SELECT CAST(LEN([o].[CustomerID]) AS int) AS [c]
                FROM [Employees] AS [e0]
                WHERE [e0].[City] = N'Seattle' AND ([e].[City] = [e0].[City] OR ([e].[City] IS NULL AND [e0].[City] IS NULL))
            ) AS [e1])
        FROM [Products] AS [p]
        WHERE [p].[ProductID] < 3
        GROUP BY [p].[Discontinued]
        ORDER BY COUNT(*) + (
            SELECT ISNULL(SUM([e1].[c]), 0)
            FROM (
                SELECT CAST(LEN([o].[CustomerID]) AS int) AS [c]
                FROM [Employees] AS [e0]
                WHERE [e0].[City] = N'Seattle' AND ([e].[City] = [e0].[City] OR ([e].[City] IS NULL AND [e0].[City] IS NULL))
            ) AS [e1])), 0)), 0) AS [A]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_aggregate_from_multiple_query_in_ungrouped_subquery(bool async)
    {
        await base.GroupBy_aggregate_from_multiple_query_in_ungrouped_subquery(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], ISNULL((
    SELECT TOP(1) (
        SELECT COUNT(*)
        FROM [Orders] AS [o1]
        WHERE [o].[CustomerID] = [o1].[CustomerID] OR ([o].[CustomerID] IS NULL AND [o1].[CustomerID] IS NULL))
    FROM [Employees] AS [e]
    WHERE [e].[City] = N'Seattle'
    ORDER BY (
        SELECT COUNT(*)
        FROM [Orders] AS [o0]
        WHERE [o].[CustomerID] = [o0].[CustomerID] OR ([o].[CustomerID] IS NULL AND [o0].[CustomerID] IS NULL))), 0) AS [A]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_aggregate_from_multiple_query_counting_rows_where_inner_key_not_null(bool async)
    {
        await base.GroupBy_aggregate_from_multiple_query_counting_rows_where_inner_key_not_null(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], ISNULL((
    SELECT TOP(1) (
        SELECT COUNT(*)
        FROM [Orders] AS [o0]
        WHERE ([o].[CustomerID] = [o0].[CustomerID] OR ([o].[CustomerID] IS NULL AND [o0].[CustomerID] IS NULL)) AND [e].[City] IS NOT NULL)
    FROM [Employees] AS [e]
    WHERE [e].[City] = N'Seattle'
    GROUP BY [e].[City]
    ORDER BY (
        SELECT COUNT(*)
        FROM [Orders] AS [o0]
        WHERE ([o].[CustomerID] = [o0].[CustomerID] OR ([o].[CustomerID] IS NULL AND [o0].[CustomerID] IS NULL)) AND [e].[City] IS NOT NULL)), 0) AS [A]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_aggregate_from_multiple_query_in_aggregate_selector(bool async)
    {
        await base.GroupBy_aggregate_from_multiple_query_in_aggregate_selector(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], (
    SELECT ISNULL(SUM([e0].[c]), 0)
    FROM (
        SELECT (
            SELECT COUNT(*)
            FROM [Orders] AS [o0]
            WHERE [o].[CustomerID] = [o0].[CustomerID] OR ([o].[CustomerID] IS NULL AND [o0].[CustomerID] IS NULL)) AS [c]
        FROM [Employees] AS [e]
        WHERE [e].[City] = N'Seattle'
    ) AS [e0]) AS [A]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_aggregate_from_multiple_query_in_grouping_key(bool async)
    {
        await base.GroupBy_aggregate_from_multiple_query_in_grouping_key(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], ISNULL((
    SELECT TOP(1) [e0].[Key]
    FROM (
        SELECT (
            SELECT COUNT(*)
            FROM [Orders] AS [o0]
            WHERE [o].[CustomerID] = [o0].[CustomerID] OR ([o].[CustomerID] IS NULL AND [o0].[CustomerID] IS NULL)) AS [Key]
        FROM [Employees] AS [e]
        WHERE [e].[City] = N'Seattle'
    ) AS [e0]
    GROUP BY [e0].[Key]
    ORDER BY [e0].[Key]), 0) AS [A]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_aggregate_from_multiple_query_in_join_key(bool async)
    {
        await base.GroupBy_aggregate_from_multiple_query_in_join_key(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], (
    SELECT COUNT(*)
    FROM [Employees] AS [e]
    INNER JOIN [Employees] AS [e0] ON (
        SELECT COUNT(*)
        FROM [Orders] AS [o0]
        WHERE [o].[CustomerID] = [o0].[CustomerID] OR ([o].[CustomerID] IS NULL AND [o0].[CustomerID] IS NULL)) = [e0].[EmployeeID]
    WHERE [e].[City] = N'Seattle') AS [A]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_aggregate_as_element_of_inline_collection_Contains(bool async)
    {
        await base.GroupBy_aggregate_as_element_of_inline_collection_Contains(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], CASE
    WHEN 2 IN (COUNT(*), 0) OR (2 = MAX([o].[OrderID]) AND MAX([o].[OrderID]) IS NOT NULL) THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END AS [HasTwo]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_aggregate_as_item_of_inline_collection_Contains(bool async)
    {
        await base.GroupBy_aggregate_as_item_of_inline_collection_Contains(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], CASE
    WHEN COUNT(*) IN (1, 2, 3) THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END AS [CountIsSmall]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_quantifier_as_element_of_inline_collection_Contains(bool async)
    {
        await base.GroupBy_quantifier_as_element_of_inline_collection_Contains(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], CASE
    WHEN CAST(1 AS bit) IN (CASE
        WHEN COUNT_BIG(CASE
            WHEN [o].[OrderID] > 11000 THEN 1
        END) > CAST(0 AS bigint) THEN CAST(1 AS bit)
        ELSE CAST(0 AS bit)
    END, CAST(0 AS bit)) THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END AS [HasLate]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_aggregate_as_element_of_inline_collection_Contains_in_predicate(bool async)
    {
        await base.GroupBy_aggregate_as_element_of_inline_collection_Contains_in_predicate(async);

        AssertSql(
            """
SELECT [o].[CustomerID]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
HAVING COUNT(*) IN (1, 2, 3)
""");
    }

    public override async Task GroupBy_aggregate_as_element_of_inline_collection_composed_over(bool async)
    {
        await base.GroupBy_aggregate_as_element_of_inline_collection_composed_over(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], (
    SELECT COUNT(*)
    FROM (VALUES ((
        SELECT COUNT(*)
        FROM [Orders] AS [o0]
        WHERE [o].[CustomerID] = [o0].[CustomerID] OR ([o].[CustomerID] IS NULL AND [o0].[CustomerID] IS NULL))), (0), (5)) AS [v]([Value])
    WHERE [v].[Value] > 4) AS [Large]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_aggregate_as_element_of_inline_collection_Contains_from_inner_query(bool async)
    {
        await base.GroupBy_aggregate_as_element_of_inline_collection_Contains_from_inner_query(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], ISNULL((
    SELECT TOP(1) CASE
        WHEN 2 IN (COUNT(*)) OR (2 = (
            SELECT COUNT(*)
            FROM [Orders] AS [o0]
            WHERE [o].[CustomerID] = [o0].[CustomerID] OR ([o].[CustomerID] IS NULL AND [o0].[CustomerID] IS NULL)) AND (
            SELECT COUNT(*)
            FROM [Orders] AS [o0]
            WHERE [o].[CustomerID] = [o0].[CustomerID] OR ([o].[CustomerID] IS NULL AND [o0].[CustomerID] IS NULL)) IS NOT NULL) THEN CAST(1 AS bit)
        ELSE CAST(0 AS bit)
    END
    FROM [Employees] AS [e]
    WHERE [e].[City] = N'Seattle'
    GROUP BY [e].[City]), CAST(0 AS bit)) AS [A]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_Max_with_aggregate_over_grouping_in_inline_collection(bool async)
    {
        await base.GroupBy_Max_with_aggregate_over_grouping_in_inline_collection(async);

        AssertSql(
            """
SELECT [o].[OrderID] AS [Key], MAX([s].[value]) AS [M]
FROM [Order Details] AS [o]
OUTER APPLY (
    SELECT CASE
        WHEN 2 IN ((
            SELECT COUNT(*)
            FROM [Order Details] AS [o0]
            WHERE [o].[OrderID] = [o0].[OrderID]), 0) THEN CAST([o].[Quantity] AS int)
        ELSE 0
    END AS [value]
) AS [s]
GROUP BY [o].[OrderID]
""");
    }

    public override async Task GroupBy_decimal_Sum_with_aggregate_over_grouping_in_inline_collection(bool async)
    {
        await base.GroupBy_decimal_Sum_with_aggregate_over_grouping_in_inline_collection(async);

        AssertSql(
            """
SELECT [o].[OrderID] AS [Key], COALESCE(SUM([s].[value]), 0.0) AS [S]
FROM [Order Details] AS [o]
OUTER APPLY (
    SELECT CASE
        WHEN 2 IN ((
            SELECT COUNT(*)
            FROM [Order Details] AS [o0]
            WHERE [o].[OrderID] = [o0].[OrderID]), 0) THEN [o].[UnitPrice]
        ELSE 0.0
    END AS [value]
) AS [s]
GROUP BY [o].[OrderID]
""");
    }

    public override async Task GroupBy_scalar_aggregate_in_set_operation(bool async)
    {
        await base.GroupBy_scalar_aggregate_in_set_operation(async);

        AssertSql(
            """
SELECT [c].[CustomerID], 0 AS [Sequence]
FROM [Customers] AS [c]
WHERE [c].[CustomerID] LIKE N'F%'
UNION
SELECT [o].[CustomerID], 1 AS [Sequence]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task Select_uncorrelated_collection_with_groupby_when_outer_is_distinct(bool async)
    {
        await base.Select_uncorrelated_collection_with_groupby_when_outer_is_distinct(async);

        AssertSql(
            """
SELECT [s].[City], [p1].[ProductID], [p2].[c], [p2].[ProductID]
FROM (
    SELECT DISTINCT [c].[City]
    FROM [Orders] AS [o]
    LEFT JOIN [Customers] AS [c] ON [o].[CustomerID] = [c].[CustomerID]
    WHERE [o].[CustomerID] LIKE N'A%'
) AS [s]
OUTER APPLY (
    SELECT [p].[ProductID]
    FROM [Products] AS [p]
    GROUP BY [p].[ProductID]
) AS [p1]
OUTER APPLY (
    SELECT COUNT(*) AS [c], [p0].[ProductID]
    FROM [Products] AS [p0]
    GROUP BY [p0].[ProductID]
) AS [p2]
ORDER BY [s].[City], [p1].[ProductID]
""");
    }

    public override async Task Select_correlated_collection_after_GroupBy_aggregate_when_identifier_does_not_change(bool async)
    {
        await base.Select_correlated_collection_after_GroupBy_aggregate_when_identifier_does_not_change(async);

        AssertSql(
            """
SELECT [c0].[CustomerID], [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate]
FROM (
    SELECT [c].[CustomerID]
    FROM [Customers] AS [c]
    GROUP BY [c].[CustomerID]
    HAVING [c].[CustomerID] LIKE N'F%'
) AS [c0]
LEFT JOIN [Orders] AS [o] ON [c0].[CustomerID] = [o].[CustomerID]
ORDER BY [c0].[CustomerID]
""");
    }

    public override async Task Select_correlated_collection_after_GroupBy_aggregate_when_identifier_changes(bool async)
    {
        await base.Select_correlated_collection_after_GroupBy_aggregate_when_identifier_changes(async);

        AssertSql(
            """
SELECT [o1].[CustomerID], [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate]
FROM (
    SELECT [o].[CustomerID]
    FROM [Orders] AS [o]
    GROUP BY [o].[CustomerID]
    HAVING [o].[CustomerID] LIKE N'F%'
) AS [o1]
LEFT JOIN [Orders] AS [o0] ON [o1].[CustomerID] = [o0].[CustomerID] OR ([o1].[CustomerID] IS NULL AND [o0].[CustomerID] IS NULL)
ORDER BY [o1].[CustomerID]
""");
    }

    public override async Task Select_correlated_collection_after_GroupBy_aggregate_when_identifier_changes_to_complex(bool async)
        => await base.Select_correlated_collection_after_GroupBy_aggregate_when_identifier_changes_to_complex(async);

    //AssertSql(" ");
    public override async Task Complex_query_with_group_by_in_subquery5(bool async)
    {
        await base.Complex_query_with_group_by_in_subquery5(async);

        AssertSql(
            """
SELECT [s].[c], [s].[ProductID], [c1].[CustomerID], [c1].[City]
FROM (
    SELECT ISNULL(SUM([o].[ProductID] + [o].[OrderID] * 1000), 0) AS [c], [o].[ProductID], MIN([o].[OrderID] / 100) AS [c0]
    FROM [Order Details] AS [o]
    INNER JOIN [Orders] AS [o0] ON [o].[OrderID] = [o0].[OrderID]
    LEFT JOIN [Customers] AS [c] ON [o0].[CustomerID] = [c].[CustomerID]
    WHERE [c].[CustomerID] = N'ALFKI'
    GROUP BY [o].[ProductID]
) AS [s]
OUTER APPLY (
    SELECT [c0].[CustomerID], [c0].[City]
    FROM [Customers] AS [c0]
    WHERE CAST(LEN([c0].[CustomerID]) AS int) < [s].[c0]
) AS [c1]
ORDER BY [s].[ProductID], [c1].[CustomerID]
""");
    }

    public override async Task Complex_query_with_groupBy_in_subquery4(bool async)
    {
        await base.Complex_query_with_groupBy_in_subquery4(async);

        AssertSql(
            """
SELECT [c].[CustomerID], [s0].[Sum], [s0].[Count], [s0].[Key]
FROM [Customers] AS [c]
OUTER APPLY (
    SELECT ISNULL(SUM([s].[OrderID]), 0) AS [Sum], COUNT(CASE
        WHEN COALESCE([s].[City], N'') + COALESCE([s].[CustomerID], N'') LIKE N'Lon%' THEN 1
    END) AS [Count], [s].[Key]
    FROM (
        SELECT [o].[OrderID], [o].[CustomerID], [c0].[City], COALESCE([c0].[City], N'') + COALESCE([o].[CustomerID], N'') AS [Key]
        FROM [Orders] AS [o]
        LEFT JOIN [Customers] AS [c0] ON [o].[CustomerID] = [c0].[CustomerID]
        WHERE [c].[CustomerID] = [o].[CustomerID]
    ) AS [s]
    GROUP BY [s].[Key]
) AS [s0]
ORDER BY [c].[CustomerID]
""");
    }

    public override async Task GroupBy_aggregate_SelectMany(bool async)
    {
        await base.GroupBy_aggregate_SelectMany(async);

        AssertSql();
    }

    #region FinalGroupBy

    public override async Task Final_GroupBy_property_entity(bool async)
    {
        await base.Final_GroupBy_property_entity(async);

        AssertSql(
            """
SELECT [c].[City], [c].[CustomerID], [c].[Address], [c].[CompanyName], [c].[ContactName], [c].[ContactTitle], [c].[Country], [c].[Fax], [c].[Phone], [c].[PostalCode], [c].[Region]
FROM [Customers] AS [c]
ORDER BY [c].[City]
""");
    }

    public override async Task Final_GroupBy_entity(bool async)
    {
        await base.Final_GroupBy_entity(async);

        AssertSql(
            """
SELECT [c].[CustomerID], [c].[Address], [c].[City], [c].[CompanyName], [c].[ContactName], [c].[ContactTitle], [c].[Country], [c].[Fax], [c].[Phone], [c].[PostalCode], [c].[Region], [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate]
FROM [Orders] AS [o]
LEFT JOIN [Customers] AS [c] ON [o].[CustomerID] = [c].[CustomerID]
WHERE [o].[OrderID] < 10500
ORDER BY [c].[CustomerID], [c].[Address], [c].[City], [c].[CompanyName], [c].[ContactName], [c].[ContactTitle], [c].[Country], [c].[Fax], [c].[Phone], [c].[PostalCode], [c].[Region]
""");
    }

    public override async Task Final_GroupBy_property_entity_non_nullable(bool async)
    {
        await base.Final_GroupBy_property_entity_non_nullable(async);

        AssertSql(
            """
SELECT [o].[OrderID], [o].[ProductID], [o].[Discount], [o].[Quantity], [o].[UnitPrice]
FROM [Order Details] AS [o]
WHERE [o].[OrderID] < 10500
ORDER BY [o].[OrderID]
""");
    }

    public override async Task Final_GroupBy_property_entity_by_identifier(bool async)
    {
        await base.Final_GroupBy_property_entity_by_identifier(async);

        AssertSql(
            """
SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate]
FROM [Orders] AS [o]
WHERE [o].[OrderID] < 10300
ORDER BY [o].[OrderID]
""");
    }

    public override async Task Final_GroupBy_property_anonymous_type(bool async)
    {
        await base.Final_GroupBy_property_anonymous_type(async);

        AssertSql(
            """
SELECT [c].[City], [c].[ContactName], [c].[ContactTitle]
FROM [Customers] AS [c]
ORDER BY [c].[City]
""");
    }

    public override async Task Final_GroupBy_multiple_properties_entity(bool async)
    {
        await base.Final_GroupBy_multiple_properties_entity(async);

        AssertSql(
            """
SELECT [c].[City], [c].[Region], [c].[CustomerID], [c].[Address], [c].[CompanyName], [c].[ContactName], [c].[ContactTitle], [c].[Country], [c].[Fax], [c].[Phone], [c].[PostalCode]
FROM [Customers] AS [c]
ORDER BY [c].[City], [c].[Region]
""");
    }

    public override async Task Final_GroupBy_complex_key_entity(bool async)
    {
        await base.Final_GroupBy_complex_key_entity(async);

        AssertSql(
            """
SELECT [c0].[City], [c0].[Region], [c0].[Constant], [c0].[CustomerID], [c0].[Address], [c0].[CompanyName], [c0].[ContactName], [c0].[ContactTitle], [c0].[Country], [c0].[Fax], [c0].[Phone], [c0].[PostalCode]
FROM (
    SELECT [c].[CustomerID], [c].[Address], [c].[City], [c].[CompanyName], [c].[ContactName], [c].[ContactTitle], [c].[Country], [c].[Fax], [c].[Phone], [c].[PostalCode], [c].[Region], 1 AS [Constant]
    FROM [Customers] AS [c]
) AS [c0]
ORDER BY [c0].[City], [c0].[Region], [c0].[Constant]
""");
    }

    public override async Task Final_GroupBy_nominal_type_entity(bool async)
    {
        await base.Final_GroupBy_nominal_type_entity(async);

        AssertSql(
            """
SELECT [c0].[City], [c0].[Constant], [c0].[CustomerID], [c0].[Address], [c0].[CompanyName], [c0].[ContactName], [c0].[ContactTitle], [c0].[Country], [c0].[Fax], [c0].[Phone], [c0].[PostalCode], [c0].[Region]
FROM (
    SELECT [c].[CustomerID], [c].[Address], [c].[City], [c].[CompanyName], [c].[ContactName], [c].[ContactTitle], [c].[Country], [c].[Fax], [c].[Phone], [c].[PostalCode], [c].[Region], 1 AS [Constant]
    FROM [Customers] AS [c]
) AS [c0]
ORDER BY [c0].[City], [c0].[Constant]
""");
    }

    public override async Task Final_GroupBy_property_anonymous_type_element_selector(bool async)
    {
        await base.Final_GroupBy_property_anonymous_type_element_selector(async);

        AssertSql(
            """
SELECT [c].[City], [c].[ContactName], [c].[ContactTitle]
FROM [Customers] AS [c]
ORDER BY [c].[City]
""");
    }

    public override async Task Final_GroupBy_property_entity_Include_collection(bool async)
    {
        await base.Final_GroupBy_property_entity_Include_collection(async);

        AssertSql(
            """
SELECT [c].[City], [c].[CustomerID], [c].[Address], [c].[CompanyName], [c].[ContactName], [c].[ContactTitle], [c].[Country], [c].[Fax], [c].[Phone], [c].[PostalCode], [c].[Region], [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate]
FROM [Customers] AS [c]
LEFT JOIN [Orders] AS [o] ON [c].[CustomerID] = [o].[CustomerID]
WHERE [c].[Country] = N'USA'
ORDER BY [c].[City], [c].[CustomerID]
""");
    }

    public override async Task Final_GroupBy_property_entity_projecting_collection(bool async)
    {
        await base.Final_GroupBy_property_entity_projecting_collection(async);

        AssertSql(
            """
SELECT [c].[City], [c].[CustomerID], [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate]
FROM [Customers] AS [c]
LEFT JOIN [Orders] AS [o] ON [c].[CustomerID] = [o].[CustomerID]
WHERE [c].[Country] = N'USA'
ORDER BY [c].[City], [c].[CustomerID]
""");
    }

    public override async Task Final_GroupBy_property_entity_projecting_collection_composed(bool async)
    {
        await base.Final_GroupBy_property_entity_projecting_collection_composed(async);

        AssertSql(
            """
SELECT [c].[City], [c].[CustomerID], [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate]
FROM [Customers] AS [c]
LEFT JOIN (
    SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate]
    FROM [Orders] AS [o]
    WHERE [o].[OrderID] < 11000
) AS [o0] ON [c].[CustomerID] = [o0].[CustomerID]
WHERE [c].[Country] = N'USA'
ORDER BY [c].[City], [c].[CustomerID]
""");
    }

    public override async Task Final_GroupBy_property_entity_projecting_collection_and_single_result(bool async)
    {
        await base.Final_GroupBy_property_entity_projecting_collection_and_single_result(async);

        AssertSql(
            """
SELECT [c].[City], [c].[CustomerID], [o1].[OrderID], [o1].[CustomerID], [o1].[EmployeeID], [o1].[OrderDate], [o3].[OrderID], [o3].[CustomerID], [o3].[EmployeeID], [o3].[OrderDate]
FROM [Customers] AS [c]
LEFT JOIN (
    SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate]
    FROM [Orders] AS [o]
    WHERE [o].[OrderID] < 11000
) AS [o1] ON [c].[CustomerID] = [o1].[CustomerID]
LEFT JOIN (
    SELECT [o2].[OrderID], [o2].[CustomerID], [o2].[EmployeeID], [o2].[OrderDate]
    FROM (
        SELECT [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate], ROW_NUMBER() OVER(PARTITION BY [o0].[CustomerID] ORDER BY [o0].[OrderDate] DESC) AS [row]
        FROM [Orders] AS [o0]
    ) AS [o2]
    WHERE [o2].[row] <= 1
) AS [o3] ON [c].[CustomerID] = [o3].[CustomerID]
WHERE [c].[Country] = N'USA'
ORDER BY [c].[City], [c].[CustomerID]
""");
    }

    public override async Task Final_GroupBy_TagWith(bool async)
    {
        await base.Final_GroupBy_TagWith(async);

        AssertSql(
            """
-- foo

SELECT [c].[City], [c].[CustomerID], [c].[Address], [c].[CompanyName], [c].[ContactName], [c].[ContactTitle], [c].[Country], [c].[Fax], [c].[Phone], [c].[PostalCode], [c].[Region]
FROM [Customers] AS [c]
ORDER BY [c].[City]
""");
    }

    public override async Task Final_GroupBy_nullable_value_type_key(bool async)
    {
        await base.Final_GroupBy_nullable_value_type_key(async);

        AssertSql(
            """
SELECT [e].[ReportsTo], [e].[EmployeeID], [e].[City], [e].[Country], [e].[FirstName], [e].[Title]
FROM [Employees] AS [e]
ORDER BY [e].[ReportsTo]
""");
    }

    public override async Task Final_GroupBy_nullable_cast_over_optional_navigation(bool async)
    {
        await base.Final_GroupBy_nullable_cast_over_optional_navigation(async);

        AssertSql(
            """
SELECT [e0].[EmployeeID], [e].[EmployeeID], [e].[City], [e].[Country], [e].[FirstName], [e].[ReportsTo], [e].[Title]
FROM [Employees] AS [e]
LEFT JOIN [Employees] AS [e0] ON [e].[ReportsTo] = [e0].[EmployeeID]
ORDER BY [e0].[EmployeeID]
""");
    }

    public override async Task Final_GroupBy_anonymous_key_with_nullable_value_type(bool async)
    {
        await base.Final_GroupBy_anonymous_key_with_nullable_value_type(async);

        AssertSql(
            """
SELECT [e].[ReportsTo], [e].[EmployeeID], [e].[City], [e].[Country], [e].[FirstName], [e].[Title]
FROM [Employees] AS [e]
ORDER BY [e].[ReportsTo]
""");
    }

    public override async Task Final_GroupBy_composite_key_with_nullable_value_type(bool async)
    {
        await base.Final_GroupBy_composite_key_with_nullable_value_type(async);

        AssertSql(
            """
SELECT [e].[ReportsTo], [e].[Country], [e].[EmployeeID], [e].[City], [e].[FirstName], [e].[Title]
FROM [Employees] AS [e]
ORDER BY [e].[ReportsTo], [e].[Country]
""");
    }

    public override async Task Final_GroupBy_nullable_value_type_key_as_object(bool async)
    {
        await base.Final_GroupBy_nullable_value_type_key_as_object(async);

        AssertSql(
            """
SELECT [e].[ReportsTo], [e].[EmployeeID], [e].[City], [e].[Country], [e].[FirstName], [e].[Title]
FROM [Employees] AS [e]
ORDER BY [e].[ReportsTo]
""");
    }

    #endregion FinalGroupBy

    public override async Task GroupBy_Where_with_grouping_result(bool async)
    {
        await base.GroupBy_Where_with_grouping_result(async);

        AssertSql();
    }

    public override async Task GroupBy_OrderBy_with_grouping_result(bool async)
    {
        await base.GroupBy_OrderBy_with_grouping_result(async);

        AssertSql();
    }

    public override async Task GroupBy_SelectMany(bool async)
    {
        await base.GroupBy_SelectMany(async);

        AssertSql(
            """
SELECT [c].[CustomerID], [c].[Address], [c].[City], [c].[CompanyName], [c].[ContactName], [c].[ContactTitle], [c].[Country], [c].[Fax], [c].[Phone], [c].[PostalCode], [c].[Region]
FROM [Customers] AS [c]
""");
    }

    public override async Task OrderBy_GroupBy_SelectMany(bool async)
    {
        await base.OrderBy_GroupBy_SelectMany(async);

        AssertSql(
            """
SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate]
FROM [Orders] AS [o]
""");
    }

    public override async Task OrderBy_GroupBy_SelectMany_shadow(bool async)
    {
        await base.OrderBy_GroupBy_SelectMany_shadow(async);

        AssertSql(
            """
SELECT [e].[Title]
FROM [Employees] AS [e]
""");
    }

    public override async Task GroupBy_SelectMany_OrderBy(bool async)
    {
        await base.GroupBy_SelectMany_OrderBy(async);

        AssertSql(
            """
SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate]
FROM [Orders] AS [o]
""");
    }

    public override async Task GroupBy_SelectMany_OrderBy_Take(bool async)
    {
        await base.GroupBy_SelectMany_OrderBy_Take(async);

        AssertSql(
            """
SELECT [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate]
FROM (
    SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID] ORDER BY [o].[OrderDate] DESC, [o].[OrderID]) AS [row]
    FROM [Orders] AS [o]
) AS [o0]
WHERE [o0].[row] <= 2
""");
    }

    public override async Task GroupBy_SelectMany_OrderBy_Take_parameter(bool async)
    {
        await base.GroupBy_SelectMany_OrderBy_Take_parameter(async);

        AssertSql(
            """
@count='2'

SELECT [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate]
FROM (
    SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID] ORDER BY [o].[OrderID]) AS [row]
    FROM [Orders] AS [o]
) AS [o0]
WHERE [o0].[row] <= @count
""");
    }

    public override async Task GroupBy_SelectMany_OrderBy_Skip(bool async)
    {
        await base.GroupBy_SelectMany_OrderBy_Skip(async);

        AssertSql(
            """
SELECT [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate]
FROM (
    SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID] ORDER BY [o].[OrderID]) AS [row]
    FROM [Orders] AS [o]
) AS [o0]
WHERE [o0].[row] > 2
""");
    }

    public override async Task GroupBy_SelectMany_OrderBy_Skip_Take(bool async)
    {
        await base.GroupBy_SelectMany_OrderBy_Skip_Take(async);

        AssertSql(
            """
SELECT [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate]
FROM (
    SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID] ORDER BY [o].[OrderID]) AS [row]
    FROM [Orders] AS [o]
) AS [o0]
WHERE [o0].[row] > 1 AND [o0].[row] <= 3
""");
    }

    public override async Task GroupBy_SelectMany_OrderBy_Take_Skip(bool async)
    {
        await base.GroupBy_SelectMany_OrderBy_Take_Skip(async);

        AssertSql(
            """
SELECT [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate]
FROM (
    SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID] ORDER BY [o].[OrderID]) AS [row]
    FROM [Orders] AS [o]
) AS [o0]
WHERE [o0].[row] > 1 AND [o0].[row] <= 3
""");
    }

    public override async Task GroupBy_SelectMany_Take_without_OrderBy_Count(bool async)
    {
        await base.GroupBy_SelectMany_Take_without_OrderBy_Count(async);

        AssertSql(
            """
SELECT COUNT(*)
FROM (
    SELECT ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID] ORDER BY [o].[OrderID]) AS [row]
    FROM [Orders] AS [o]
) AS [o0]
WHERE [o0].[row] <= 1
""");
    }

    public override async Task GroupBy_SelectMany_OrderBy_Take_Select(bool async)
    {
        await base.GroupBy_SelectMany_OrderBy_Take_Select(async);

        AssertSql(
            """
SELECT [o0].[OrderID], [o0].[OrderDate]
FROM (
    SELECT [o].[OrderID], [o].[OrderDate], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID] ORDER BY [o].[OrderID]) AS [row]
    FROM [Orders] AS [o]
) AS [o0]
WHERE [o0].[row] <= 2
""");
    }

    public override async Task GroupBy_SelectMany_Select_key(bool async)
    {
        await base.GroupBy_SelectMany_Select_key(async);

        AssertSql(
            """
SELECT [o0].[CustomerID0] AS [Key], [o0].[OrderID]
FROM (
    SELECT [o].[OrderID], MIN([o].[CustomerID]) OVER(PARTITION BY [o].[CustomerID]) AS [CustomerID0]
    FROM [Orders] AS [o]
) AS [o0]
""");
    }

    public override async Task GroupBy_SelectMany_result_selector(bool async)
    {
        await base.GroupBy_SelectMany_result_selector(async);

        AssertSql(
            """
SELECT [o0].[CustomerID0] AS [Key], [o0].[OrderID]
FROM (
    SELECT [o].[OrderID], MIN([o].[CustomerID]) OVER(PARTITION BY [o].[CustomerID]) AS [CustomerID0]
    FROM [Orders] AS [o]
) AS [o0]
""");
    }

    public override async Task GroupBy_SelectMany_OrderBy_Take_result_selector(bool async)
    {
        await base.GroupBy_SelectMany_OrderBy_Take_result_selector(async);

        AssertSql(
            """
SELECT [o0].[CustomerID0] AS [CustomerID], [o0].[EmployeeID], [o0].[OrderID]
FROM (
    SELECT [o].[OrderID], [o].[EmployeeID], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID], [o].[EmployeeID] ORDER BY [o].[OrderID]) AS [row], MIN([o].[CustomerID]) OVER(PARTITION BY [o].[CustomerID], [o].[EmployeeID]) AS [CustomerID0]
    FROM [Orders] AS [o]
) AS [o0]
WHERE [o0].[row] <= 1
""");
    }

    public override async Task GroupBy_nullable_key_SelectMany_OrderBy_Take(bool async)
    {
        await base.GroupBy_nullable_key_SelectMany_OrderBy_Take(async);

        AssertSql(
            """
SELECT [e0].[EmployeeID], [e0].[City], [e0].[Country], [e0].[FirstName], [e0].[ReportsTo], [e0].[Title]
FROM (
    SELECT [e].[EmployeeID], [e].[City], [e].[Country], [e].[FirstName], [e].[ReportsTo], [e].[Title], ROW_NUMBER() OVER(PARTITION BY [e].[ReportsTo] ORDER BY [e].[EmployeeID]) AS [row]
    FROM [Employees] AS [e]
) AS [e0]
WHERE [e0].[row] <= 1
""");
    }

    public override async Task GroupBy_computed_key_SelectMany_OrderBy_Take(bool async)
    {
        await base.GroupBy_computed_key_SelectMany_OrderBy_Take(async);

        AssertSql(
            """
SELECT [o1].[OrderID], [o1].[CustomerID], [o1].[EmployeeID], [o1].[OrderDate]
FROM (
    SELECT [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate], ROW_NUMBER() OVER(PARTITION BY [o0].[Key] ORDER BY [o0].[OrderID]) AS [row]
    FROM (
        SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate], DATEPART(year, [o].[OrderDate]) AS [Key]
        FROM [Orders] AS [o]
    ) AS [o0]
) AS [o1]
WHERE [o1].[row] <= 2
""");
    }

    public override async Task GroupBy_OrderBy_key_SelectMany_OrderBy_Take(bool async)
    {
        await base.GroupBy_OrderBy_key_SelectMany_OrderBy_Take(async);

        AssertSql(
            """
SELECT [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate]
FROM (
    SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID] ORDER BY [o].[OrderID]) AS [row]
    FROM [Orders] AS [o]
) AS [o0]
WHERE [o0].[row] <= 1
ORDER BY [o0].[CustomerID], [o0].[OrderID]
""");
    }

    public override async Task GroupBy_SelectMany_OrderBy_Take_composed(bool async)
    {
        await base.GroupBy_SelectMany_OrderBy_Take_composed(async);

        AssertSql(
            """
@p='5'

SELECT TOP(@p) [o0].[OrderID]
FROM (
    SELECT [o].[OrderID], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID] ORDER BY [o].[OrderID]) AS [row]
    FROM [Orders] AS [o]
) AS [o0]
WHERE [o0].[row] <= 2 AND [o0].[OrderID] > 10500
ORDER BY [o0].[OrderID]
""");
    }

    public override async Task GroupBy_SelectMany_OrderBy_Take_navigation(bool async)
    {
        await base.GroupBy_SelectMany_OrderBy_Take_navigation(async);

        AssertSql(
            """
SELECT [o0].[OrderID], [c].[City]
FROM (
    SELECT [o].[OrderID], [o].[CustomerID], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID] ORDER BY [o].[OrderID]) AS [row]
    FROM [Orders] AS [o]
) AS [o0]
LEFT JOIN [Customers] AS [c] ON [o0].[CustomerID] = [c].[CustomerID]
WHERE [o0].[row] <= 1
""");
    }

    public override async Task GroupBy_SelectMany_Where_Sum(bool async)
    {
        await base.GroupBy_SelectMany_Where_Sum(async);

        AssertSql(
            """
SELECT ISNULL(SUM([o0].[OrderID]), 0)
FROM (
    SELECT [o].[OrderID], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID] ORDER BY [o].[OrderID]) AS [row]
    FROM [Orders] AS [o]
    WHERE [o].[OrderID] < 10400
) AS [o0]
WHERE [o0].[row] <= 1
""");
    }

    public override async Task GroupBy_SelectMany_result_selector_navigation(bool async)
    {
        await base.GroupBy_SelectMany_result_selector_navigation(async);

        AssertSql(
            """
SELECT [o0].[CustomerID0] AS [Key], [o0].[OrderID], [c].[City]
FROM (
    SELECT [o].[OrderID], [o].[CustomerID], MIN([o].[CustomerID]) OVER(PARTITION BY [o].[CustomerID]) AS [CustomerID0]
    FROM [Orders] AS [o]
) AS [o0]
LEFT JOIN [Customers] AS [c] ON [o0].[CustomerID] = [c].[CustomerID]
""");
    }

    public override async Task GroupBy_SelectMany_result_selector_collection_navigation(bool async)
    {
        await base.GroupBy_SelectMany_result_selector_collection_navigation(async);

        AssertSql(
            """
SELECT [o0].[OrderID], (
    SELECT COUNT(*)
    FROM [Order Details] AS [o1]
    WHERE [o0].[OrderID] = [o1].[OrderID]) AS [Count]
FROM (
    SELECT [o].[OrderID], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID] ORDER BY [o].[OrderID]) AS [row]
    FROM [Orders] AS [o]
) AS [o0]
WHERE [o0].[row] <= 1
""");
    }

    public override async Task Select_anonymous_GroupBy_SelectMany_navigation(bool async)
    {
        await base.Select_anonymous_GroupBy_SelectMany_navigation(async);

        AssertSql(
            """
SELECT [o].[OrderID], [c].[City]
FROM [Orders] AS [o]
LEFT JOIN [Customers] AS [c] ON [o].[CustomerID] = [c].[CustomerID]
""");
    }

    public override async Task GroupBy_anonymous_element_selector_SelectMany_navigation(bool async)
    {
        await base.GroupBy_anonymous_element_selector_SelectMany_navigation(async);

        AssertSql(
            """
SELECT [o].[OrderID], [c].[City]
FROM [Orders] AS [o]
LEFT JOIN [Customers] AS [c] ON [o].[CustomerID] = [c].[CustomerID]
""");
    }

    public override async Task GroupBy_SelectMany_ToList_result_selector(bool async)
    {
        await base.GroupBy_SelectMany_ToList_result_selector(async);

        AssertSql(
            """
SELECT [o0].[CustomerID0] AS [Key], [o0].[OrderID]
FROM (
    SELECT [o].[OrderID], MIN([o].[CustomerID]) OVER(PARTITION BY [o].[CustomerID]) AS [CustomerID0]
    FROM [Orders] AS [o]
) AS [o0]
""");
    }

    public override async Task GroupBy_SelectMany_OrderBy_Take_zero(bool async)
    {
        await base.GroupBy_SelectMany_OrderBy_Take_zero(async);

        AssertSql(
            """
SELECT [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate]
FROM (
    SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID] ORDER BY [o].[OrderID]) AS [row]
    FROM [Orders] AS [o]
) AS [o0]
WHERE [o0].[row] <= 0
""");
    }

    public override async Task GroupBy_SelectMany_OrderBy_Take_Skip_past_Take(bool async)
    {
        await base.GroupBy_SelectMany_OrderBy_Take_Skip_past_Take(async);

        AssertSql(
            """
SELECT [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate]
FROM (
    SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID] ORDER BY [o].[OrderID]) AS [row]
    FROM [Orders] AS [o]
) AS [o0]
WHERE [o0].[row] > 3 AND [o0].[row] <= 2
""");
    }

    public override async Task GroupBy_SelectMany_OrderBy_Skip_Take_int_MaxValue(bool async)
    {
        await base.GroupBy_SelectMany_OrderBy_Skip_Take_int_MaxValue(async);

        AssertSql(
            """
SELECT [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate]
FROM (
    SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID] ORDER BY [o].[OrderID]) AS [row]
    FROM [Orders] AS [o]
) AS [o0]
WHERE [o0].[row] > 1 AND [o0].[row] - 1 <= 2147483647
""");
    }

    public override async Task GroupBy_SelectMany_OrderBy_Skip_negative_Take(bool async)
    {
        await base.GroupBy_SelectMany_OrderBy_Skip_negative_Take(async);

        AssertSql(
            """
SELECT [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate]
FROM (
    SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID] ORDER BY [o].[OrderID]) AS [row]
    FROM [Orders] AS [o]
) AS [o0]
WHERE [o0].[row] <= 2
""");
    }

    public override async Task GroupBy_SelectMany_OrderBy_Skip_Take_int_MaxValue_parameters(bool async)
    {
        await base.GroupBy_SelectMany_OrderBy_Skip_Take_int_MaxValue_parameters(async);

        AssertSql(
            """
@skip='1'
@take='2147483647'

SELECT [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate]
FROM (
    SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID] ORDER BY [o].[OrderID]) AS [row]
    FROM [Orders] AS [o]
) AS [o0]
WHERE [o0].[row] > @skip AND ([o0].[row] - @skip <= @take OR [o0].[row] <= @take)
""");
    }

    public override async Task GroupBy_SelectMany_OrderBy_Skip_negative_Take_parameters(bool async)
    {
        await base.GroupBy_SelectMany_OrderBy_Skip_negative_Take_parameters(async);

        AssertSql(
            """
@skip='-1'
@take='2'

SELECT [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate]
FROM (
    SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID] ORDER BY [o].[OrderID]) AS [row]
    FROM [Orders] AS [o]
) AS [o0]
WHERE [o0].[row] > @skip AND ([o0].[row] - @skip <= @take OR [o0].[row] <= @take)
""");
    }

    public override async Task GroupBy_SelectMany_OrderBy_Skip_constant_Take_parameter(bool async)
    {
        await base.GroupBy_SelectMany_OrderBy_Skip_constant_Take_parameter(async);

        AssertSql(
            """
@take='2'

SELECT [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate]
FROM (
    SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID] ORDER BY [o].[OrderID]) AS [row]
    FROM [Orders] AS [o]
) AS [o0]
WHERE [o0].[row] > 1 AND [o0].[row] - 1 <= @take
""");
    }

    public override async Task GroupBy_SelectMany_OrderBy_ThenBy_ThenBy_Take(bool async)
    {
        await base.GroupBy_SelectMany_OrderBy_ThenBy_ThenBy_Take(async);

        AssertSql(
            """
SELECT [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate]
FROM (
    SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID] ORDER BY [o].[EmployeeID], [o].[OrderDate] DESC, [o].[OrderID]) AS [row]
    FROM [Orders] AS [o]
) AS [o0]
WHERE [o0].[row] <= 2
""");
    }

    public override async Task GroupBy_OrderBy_key_SelectMany_OrderByDescending(bool async)
    {
        await base.GroupBy_OrderBy_key_SelectMany_OrderByDescending(async);

        AssertSql(
            """
SELECT [o].[OrderID]
FROM [Orders] AS [o]
ORDER BY [o].[CustomerID], [o].[OrderID] DESC
""");
    }

    public override async Task GroupBy_OrderBy_key_SelectMany_OrderByDescending_Take(bool async)
    {
        await base.GroupBy_OrderBy_key_SelectMany_OrderByDescending_Take(async);

        AssertSql(
            """
SELECT [o0].[OrderID]
FROM (
    SELECT [o].[OrderID], [o].[CustomerID], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID] ORDER BY [o].[OrderID] DESC) AS [row]
    FROM [Orders] AS [o]
) AS [o0]
WHERE [o0].[row] <= 2
ORDER BY [o0].[CustomerID], [o0].[OrderID] DESC
""");
    }

    public override async Task GroupBy_composite_key_OrderBy_key_member_SelectMany_OrderByDescending(bool async)
    {
        await base.GroupBy_composite_key_OrderBy_key_member_SelectMany_OrderByDescending(async);

        AssertSql(
            """
SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate]
FROM [Orders] AS [o]
ORDER BY [o].[CustomerID], [o].[EmployeeID], [o].[OrderID] DESC
""");
    }

    public override async Task GroupBy_composite_key_OrderBy_key_member_SelectMany_OrderByDescending_Take_Take(bool async)
    {
        await base.GroupBy_composite_key_OrderBy_key_member_SelectMany_OrderByDescending_Take_Take(async);

        AssertSql(
            """
@p='20'

SELECT TOP(@p) [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate]
FROM (
    SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID], [o].[EmployeeID] ORDER BY [o].[OrderID] DESC) AS [row]
    FROM [Orders] AS [o]
) AS [o0]
WHERE [o0].[row] <= 2
ORDER BY [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderID] DESC
""");
    }

    public override async Task GroupBy_OrderBy_key_SelectMany_Select_key(bool async)
    {
        await base.GroupBy_OrderBy_key_SelectMany_Select_key(async);

        AssertSql(
            """
SELECT [o0].[CustomerID0] AS [Key], [o0].[OrderID]
FROM (
    SELECT [o].[OrderID], [o].[CustomerID], MIN([o].[CustomerID]) OVER(PARTITION BY [o].[CustomerID]) AS [CustomerID0]
    FROM [Orders] AS [o]
) AS [o0]
ORDER BY [o0].[CustomerID]
""");
    }

    public override async Task GroupBy_SelectMany_Select_key_Where_key(bool async)
    {
        await base.GroupBy_SelectMany_Select_key_Where_key(async);

        AssertSql(
            """
SELECT [o0].[CustomerID0] AS [Key], [o0].[OrderID]
FROM (
    SELECT [o].[OrderID], MIN([o].[CustomerID]) OVER(PARTITION BY [o].[CustomerID]) AS [CustomerID0]
    FROM [Orders] AS [o]
) AS [o0]
WHERE [o0].[CustomerID0] = N'ALFKI'
""");
    }

    public override async Task GroupBy_SelectMany_Select_key_equal_by_collation(bool async)
    {
        await base.GroupBy_SelectMany_Select_key_equal_by_collation(async);

        AssertSql(
            """
SELECT [o1].[Key], [o1].[OrderID]
FROM (
    SELECT [o0].[OrderID], MIN([o0].[Key]) OVER(PARTITION BY [o0].[Key]) AS [Key]
    FROM (
        SELECT [o].[OrderID], CASE
            WHEN [o].[OrderID] % 2 = 0 THEN [o].[CustomerID]
            ELSE LOWER([o].[CustomerID])
        END AS [Key]
        FROM [Orders] AS [o]
        WHERE [o].[CustomerID] LIKE N'A%'
    ) AS [o0]
) AS [o1]
""",
            //
            """
SELECT COUNT(*)
FROM (
    SELECT CASE
        WHEN [o].[OrderID] % 2 = 0 THEN [o].[CustomerID]
        ELSE LOWER([o].[CustomerID])
    END AS [Key]
    FROM [Orders] AS [o]
    WHERE [o].[CustomerID] LIKE N'A%'
) AS [o0]
GROUP BY [o0].[Key]
""");
    }

    public override async Task GroupBy_SelectMany_OrderBy_Take_Select_key_equal_by_collation(bool async)
    {
        await base.GroupBy_SelectMany_OrderBy_Take_Select_key_equal_by_collation(async);

        AssertSql(
            """
SELECT [o1].[Key], [o1].[OrderID]
FROM (
    SELECT [o0].[OrderID], ROW_NUMBER() OVER(PARTITION BY [o0].[Key] ORDER BY [o0].[OrderID]) AS [row], MIN([o0].[Key]) OVER(PARTITION BY [o0].[Key]) AS [Key]
    FROM (
        SELECT [o].[OrderID], CASE
            WHEN [o].[OrderID] % 2 = 0 THEN [o].[CustomerID]
            ELSE LOWER([o].[CustomerID])
        END AS [Key]
        FROM [Orders] AS [o]
        WHERE [o].[CustomerID] LIKE N'A%'
    ) AS [o0]
) AS [o1]
WHERE [o1].[row] <= 2
""",
            //
            """
SELECT COUNT(*)
FROM (
    SELECT CASE
        WHEN [o].[OrderID] % 2 = 0 THEN [o].[CustomerID]
        ELSE LOWER([o].[CustomerID])
    END AS [Key]
    FROM [Orders] AS [o]
    WHERE [o].[CustomerID] LIKE N'A%'
) AS [o0]
GROUP BY [o0].[Key]
""");
    }

    public override async Task GroupBy_SelectMany_Take_count_of_group_fails(bool async)
    {
        await base.GroupBy_SelectMany_Take_count_of_group_fails(async);

        AssertSql();
    }

    public override async Task GroupBy_SelectMany_Take_key_fails(bool async)
    {
        await base.GroupBy_SelectMany_Take_key_fails(async);

        AssertSql();
    }

    public override async Task GroupBy_SelectMany_OrderBy_group_aggregate_fails(bool async)
    {
        await base.GroupBy_SelectMany_OrderBy_group_aggregate_fails(async);

        AssertSql();
    }

    public override async Task Correlated_GroupBy_SelectMany_OrderBy_Take(bool async)
    {
        await base.Correlated_GroupBy_SelectMany_OrderBy_Take(async);

        AssertSql(
            """
SELECT [o1].[OrderID], [o1].[CustomerID], [o1].[EmployeeID], [o1].[OrderDate]
FROM [Customers] AS [c]
CROSS APPLY (
    SELECT [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate]
    FROM (
        SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate], ROW_NUMBER() OVER(PARTITION BY [o].[EmployeeID] ORDER BY [o].[OrderID]) AS [row]
        FROM [Orders] AS [o]
        WHERE [c].[CustomerID] = [o].[CustomerID]
    ) AS [o0]
    WHERE [o0].[row] <= 1
) AS [o1]
WHERE [c].[CustomerID] LIKE N'A%'
""");
    }

    public override async Task GroupBy_SelectMany_result_selector_dto_navigation(bool async)
    {
        await base.GroupBy_SelectMany_result_selector_dto_navigation(async);

        AssertSql(
            """
SELECT [o0].[CustomerID0] AS [Key], [o0].[OrderID], [c].[City]
FROM (
    SELECT [o].[OrderID], [o].[CustomerID], MIN([o].[CustomerID]) OVER(PARTITION BY [o].[CustomerID]) AS [CustomerID0]
    FROM [Orders] AS [o]
) AS [o0]
LEFT JOIN [Customers] AS [c] ON [o0].[CustomerID] = [c].[CustomerID]
""");
    }

    public override async Task GroupBy_SelectMany_nested_anonymous_navigation(bool async)
    {
        await base.GroupBy_SelectMany_nested_anonymous_navigation(async);

        AssertSql(
            """
SELECT [o0].[OrderID], [c].[City]
FROM (
    SELECT [o].[OrderID], [o].[CustomerID], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID] ORDER BY [o].[OrderID]) AS [row]
    FROM [Orders] AS [o]
) AS [o0]
LEFT JOIN [Customers] AS [c] ON [o0].[CustomerID] = [c].[CustomerID]
WHERE [o0].[row] <= 2
""");
    }

    public override async Task Include_GroupBy_SelectMany_result_selector_dto(bool async)
    {
        await base.Include_GroupBy_SelectMany_result_selector_dto(async);

        AssertSql(
            """
SELECT [o0].[CustomerID0], [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate], [o1].[OrderID], [o1].[ProductID], [o1].[Discount], [o1].[Quantity], [o1].[UnitPrice]
FROM (
    SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate], MIN([o].[CustomerID]) OVER(PARTITION BY [o].[CustomerID]) AS [CustomerID0]
    FROM [Orders] AS [o]
    WHERE [o].[OrderID] < 10300
) AS [o0]
LEFT JOIN [Order Details] AS [o1] ON [o0].[OrderID] = [o1].[OrderID]
ORDER BY [o0].[OrderID], [o1].[OrderID], [o1].[ProductID]
""");
    }

    public override async Task Include_GroupBy_dto_element_selector_SelectMany_OrderBy_Take(bool async)
    {
        await base.Include_GroupBy_dto_element_selector_SelectMany_OrderBy_Take(async);

        AssertSql(
            """
SELECT [o0].[CustomerID], [o0].[OrderID], [o0].[EmployeeID], [o0].[OrderDate], [o1].[OrderID], [o1].[ProductID], [o1].[Discount], [o1].[Quantity], [o1].[UnitPrice]
FROM (
    SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID] ORDER BY [o].[OrderID]) AS [row]
    FROM [Orders] AS [o]
    WHERE [o].[OrderID] < 10300
) AS [o0]
LEFT JOIN [Order Details] AS [o1] ON [o0].[OrderID] = [o1].[OrderID]
WHERE [o0].[row] <= 1
ORDER BY [o0].[OrderID], [o1].[OrderID], [o1].[ProductID]
""");
    }

    public override async Task Include_GroupBy_dto_with_list_binding_element_selector_SelectMany_OrderBy_Take_throws(bool async)
    {
        await base.Include_GroupBy_dto_with_list_binding_element_selector_SelectMany_OrderBy_Take_throws(async);

        AssertSql();
    }

    public override async Task GroupBy_constant_key_OrderBy_key_SelectMany_OrderByDescending_Take(bool async)
    {
        await base.GroupBy_constant_key_OrderBy_key_SelectMany_OrderByDescending_Take(async);

        AssertSql(
            """
@p='1'

SELECT TOP(@p) [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate]
FROM (
    SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate], 1 AS [Key]
    FROM [Orders] AS [o]
) AS [o0]
ORDER BY [o0].[Key], [o0].[OrderID] DESC
""");
    }

    public override async Task Include_GroupBy_dto_with_member_binding_element_selector_SelectMany_OrderBy_Take_throws(bool async)
    {
        await base.Include_GroupBy_dto_with_member_binding_element_selector_SelectMany_OrderBy_Take_throws(async);

        AssertSql();
    }

    public override async Task GroupBy_SelectMany_OrderBy_Skip_constant_Take_int_MaxValue_parameter(bool async)
    {
        await base.GroupBy_SelectMany_OrderBy_Skip_constant_Take_int_MaxValue_parameter(async);

        AssertSql(
            """
@take='2147483647'

SELECT [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate]
FROM (
    SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID] ORDER BY [o].[OrderID]) AS [row]
    FROM [Orders] AS [o]
) AS [o0]
WHERE [o0].[row] > 1 AND [o0].[row] - 1 <= @take
""");
    }

    public override async Task GroupBy_OrderBy_key_SelectMany_OrderByDescending_Skip_Take_Take(bool async)
    {
        await base.GroupBy_OrderBy_key_SelectMany_OrderByDescending_Skip_Take_Take(async);

        AssertSql(
            """
@p='15'

SELECT TOP(@p) [o0].[OrderID]
FROM (
    SELECT [o].[OrderID], [o].[CustomerID], [o].[OrderDate], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID] ORDER BY [o].[OrderDate], [o].[OrderID] DESC) AS [row]
    FROM [Orders] AS [o]
) AS [o0]
WHERE [o0].[row] > 1 AND [o0].[row] <= 3
ORDER BY [o0].[CustomerID] DESC, [o0].[OrderDate], [o0].[OrderID] DESC
""");
    }

    public override async Task GroupBy_SelectMany_in_predicate_subquery_fails(bool async)
    {
        await base.GroupBy_SelectMany_in_predicate_subquery_fails(async);

        AssertSql();
    }

    public override async Task GroupBy_SelectMany_Where_over_grouping_fails(bool async)
    {
        await base.GroupBy_SelectMany_Where_over_grouping_fails(async);

        AssertSql();
    }

    public override async Task GroupBy_SelectMany_OrderBy_over_Take_fails(bool async)
    {
        await base.GroupBy_SelectMany_OrderBy_over_Take_fails(async);

        AssertSql();
    }

    public override async Task GroupBy_SelectMany_collection_in_element_selector_fails(bool async)
    {
        await base.GroupBy_SelectMany_collection_in_element_selector_fails(async);

        AssertSql();
    }

    public override async Task GroupBy_SelectMany_OrderBy_navigation_Take_fails(bool async)
    {
        await base.GroupBy_SelectMany_OrderBy_navigation_Take_fails(async);

        AssertSql();
    }

    public override async Task GroupBy_SelectMany_Select_navigation_fails(bool async)
    {
        await base.GroupBy_SelectMany_Select_navigation_fails(async);

        AssertSql();
    }

    public override async Task GroupBy_navigation_in_element_selector_SelectMany_fails(bool async)
    {
        await base.GroupBy_navigation_in_element_selector_SelectMany_fails(async);

        AssertSql();
    }

    public override async Task Select_navigation_GroupBy_SelectMany_OrderBy_Take_fails(bool async)
    {
        await base.Select_navigation_GroupBy_SelectMany_OrderBy_Take_fails(async);

        AssertSql();
    }

    public override async Task Join_GroupBy_SelectMany_OrderBy_Take(bool async)
    {
        await base.Join_GroupBy_SelectMany_OrderBy_Take(async);

        AssertSql(
            """
SELECT [s].[OrderID], [s].[EmployeeID], [s].[City]
FROM (
    SELECT [o].[OrderID], [o].[EmployeeID], [c].[City], ROW_NUMBER() OVER(PARTITION BY [o].[EmployeeID] ORDER BY [c].[City], [o].[OrderID]) AS [row]
    FROM [Orders] AS [o]
    INNER JOIN [Customers] AS [c] ON [o].[CustomerID] = [c].[CustomerID]
) AS [s]
WHERE [s].[row] <= 1
""");
    }

    public override async Task GroupBy_Where_SelectMany_fails(bool async)
    {
        await base.GroupBy_Where_SelectMany_fails(async);

        AssertSql();
    }

    public override async Task GroupBy_Take_SelectMany_fails(bool async)
    {
        await base.GroupBy_Take_SelectMany_fails(async);

        AssertSql();
    }

    public override async Task GroupBy_SelectMany_in_subquery_fails(bool async)
    {
        await base.GroupBy_SelectMany_in_subquery_fails(async);

        AssertSql();
    }

    public override async Task GroupBy_SelectMany_OrderBy_Skip_Take_parameters(bool async)
    {
        await base.GroupBy_SelectMany_OrderBy_Skip_Take_parameters(async);

        AssertSql(
            """
@skip='1'
@take='2'

SELECT [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate]
FROM (
    SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID] ORDER BY [o].[OrderID]) AS [row]
    FROM [Orders] AS [o]
) AS [o0]
WHERE [o0].[row] > @skip AND ([o0].[row] - @skip <= @take OR [o0].[row] <= @take)
""");
    }

    public override async Task GroupBy_computed_key_SelectMany_OrderBy_Take_Select_key(bool async)
    {
        await base.GroupBy_computed_key_SelectMany_OrderBy_Take_Select_key(async);

        AssertSql(
            """
SELECT [o1].[Key], [o1].[OrderID]
FROM (
    SELECT [o0].[OrderID], ROW_NUMBER() OVER(PARTITION BY [o0].[Key] ORDER BY [o0].[OrderID]) AS [row], [o0].[Key]
    FROM (
        SELECT [o].[OrderID], DATEPART(year, [o].[OrderDate]) AS [Key]
        FROM [Orders] AS [o]
    ) AS [o0]
) AS [o1]
WHERE [o1].[row] <= 2
""");
    }

    public override async Task GroupBy_composite_key_member_SelectMany_OrderBy_Take_Select(bool async)
    {
        await base.GroupBy_composite_key_member_SelectMany_OrderBy_Take_Select(async);

        AssertSql(
            """
SELECT [o0].[EmployeeID], [o0].[OrderID]
FROM (
    SELECT [o].[OrderID], [o].[EmployeeID], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID], [o].[EmployeeID] ORDER BY [o].[OrderID]) AS [row]
    FROM [Orders] AS [o]
) AS [o0]
WHERE [o0].[row] <= 1
""");
    }

    public override async Task GroupBy_navigation_key_SelectMany_OrderBy_Take(bool async)
    {
        await base.GroupBy_navigation_key_SelectMany_OrderBy_Take(async);

        AssertSql(
            """
SELECT [s].[OrderID], [s].[CustomerID], [s].[EmployeeID], [s].[OrderDate]
FROM (
    SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate], ROW_NUMBER() OVER(PARTITION BY [c].[City] ORDER BY [o].[OrderID]) AS [row]
    FROM [Orders] AS [o]
    LEFT JOIN [Customers] AS [c] ON [o].[CustomerID] = [c].[CustomerID]
) AS [s]
WHERE [s].[row] <= 1
""");
    }

    public override async Task GroupBy_element_selector_SelectMany(bool async)
    {
        await base.GroupBy_element_selector_SelectMany(async);

        AssertSql(
            """
SELECT [o].[OrderID]
FROM [Orders] AS [o]
""");
    }

    public override async Task GroupBy_element_selector_SelectMany_OrderBy_Take(bool async)
    {
        await base.GroupBy_element_selector_SelectMany_OrderBy_Take(async);

        AssertSql(
            """
SELECT [o0].[OrderID], [o0].[EmployeeID]
FROM (
    SELECT [o].[OrderID], [o].[EmployeeID], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID] ORDER BY [o].[OrderID]) AS [row]
    FROM [Orders] AS [o]
) AS [o0]
WHERE [o0].[row] <= 1
""");
    }

    public override async Task GroupBy_SelectMany_ToList(bool async)
    {
        await base.GroupBy_SelectMany_ToList(async);

        AssertSql(
            """
SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate]
FROM [Orders] AS [o]
""");
    }

    public override async Task GroupBy_SelectMany_OrderBy_Take_Include(bool async)
    {
        await base.GroupBy_SelectMany_OrderBy_Take_Include(async);

        AssertSql(
            """
SELECT [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate], [c].[CustomerID], [c].[Address], [c].[City], [c].[CompanyName], [c].[ContactName], [c].[ContactTitle], [c].[Country], [c].[Fax], [c].[Phone], [c].[PostalCode], [c].[Region]
FROM (
    SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID] ORDER BY [o].[OrderID]) AS [row]
    FROM [Orders] AS [o]
) AS [o0]
LEFT JOIN [Customers] AS [c] ON [o0].[CustomerID] = [c].[CustomerID]
WHERE [o0].[row] <= 1
""");
    }

    public override async Task GroupBy_SelectMany_OrderBy_Take_Include_collection(bool async)
    {
        await base.GroupBy_SelectMany_OrderBy_Take_Include_collection(async);

        AssertSql(
            """
SELECT [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate], [o1].[OrderID], [o1].[ProductID], [o1].[Discount], [o1].[Quantity], [o1].[UnitPrice]
FROM (
    SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID] ORDER BY [o].[OrderID]) AS [row]
    FROM [Orders] AS [o]
    WHERE [o].[OrderID] < 10400
) AS [o0]
LEFT JOIN [Order Details] AS [o1] ON [o0].[OrderID] = [o1].[OrderID]
WHERE [o0].[row] <= 1
ORDER BY [o0].[OrderID], [o1].[OrderID], [o1].[ProductID]
""");
    }

    public override async Task Include_GroupBy_SelectMany_OrderBy_Take(bool async)
    {
        await base.Include_GroupBy_SelectMany_OrderBy_Take(async);

        AssertSql(
            """
SELECT [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate], [c].[CustomerID], [c].[Address], [c].[City], [c].[CompanyName], [c].[ContactName], [c].[ContactTitle], [c].[Country], [c].[Fax], [c].[Phone], [c].[PostalCode], [c].[Region]
FROM (
    SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate], ROW_NUMBER() OVER(PARTITION BY [o].[CustomerID] ORDER BY [o].[OrderID]) AS [row]
    FROM [Orders] AS [o]
) AS [o0]
LEFT JOIN [Customers] AS [c] ON [o0].[CustomerID] = [c].[CustomerID]
WHERE [o0].[row] <= 1
""");
    }

    public override async Task GroupBy_with_orderby_take_skip_distinct_followed_by_group_key_projection(bool async)
    {
        await base.GroupBy_with_orderby_take_skip_distinct_followed_by_group_key_projection(async);

        AssertSql();
    }

    public override async Task GroupBy_Distinct(bool async)
    {
        await base.GroupBy_Distinct(async);

        AssertSql();
    }

    public override async Task GroupBy_complex_key_without_aggregate(bool async)
    {
        await base.GroupBy_complex_key_without_aggregate(async);

        AssertSql(
            """
SELECT [s1].[Key], [s3].[OrderID], [s3].[CustomerID], [s3].[EmployeeID], [s3].[OrderDate]
FROM (
    SELECT [s].[Key]
    FROM (
        SELECT SUBSTRING([c].[CustomerID], 0 + 1, 1) AS [Key]
        FROM [Orders] AS [o]
        LEFT JOIN [Customers] AS [c] ON [o].[CustomerID] = [c].[CustomerID]
    ) AS [s]
    GROUP BY [s].[Key]
) AS [s1]
LEFT JOIN (
    SELECT [s2].[OrderID], [s2].[CustomerID], [s2].[EmployeeID], [s2].[OrderDate], [s2].[Key]
    FROM (
        SELECT [s0].[OrderID], [s0].[CustomerID], [s0].[EmployeeID], [s0].[OrderDate], [s0].[Key], ROW_NUMBER() OVER(PARTITION BY [s0].[Key] ORDER BY [s0].[OrderID]) AS [row]
        FROM (
            SELECT [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate], SUBSTRING([c0].[CustomerID], 0 + 1, 1) AS [Key]
            FROM [Orders] AS [o0]
            LEFT JOIN [Customers] AS [c0] ON [o0].[CustomerID] = [c0].[CustomerID]
        ) AS [s0]
    ) AS [s2]
    WHERE 1 < [s2].[row] AND [s2].[row] <= 3
) AS [s3] ON [s1].[Key] = [s3].[Key] OR ([s1].[Key] IS NULL AND [s3].[Key] IS NULL)
ORDER BY [s1].[Key]
""");
    }

    public override async Task GroupBy_selecting_grouping_element_list_with_captured_instance(bool async)
    {
        Assert.Equal(
            CoreStrings.ClientProjectionCapturingConstantInTree(
                "Microsoft.EntityFrameworkCore.Query.NorthwindGroupByQuerySqlServerTest"),
            (await Assert.ThrowsAsync<InvalidOperationException>(
                () => base.GroupBy_selecting_grouping_element_list_with_captured_instance(async))).Message);

        AssertSql();
    }

    public override async Task Final_GroupBy_nullable_value_type_key_with_split_Include(bool async)
    {
        await base.Final_GroupBy_nullable_value_type_key_with_split_Include(async);

        AssertSql(
            """
SELECT [c0].[Key], [c0].[CustomerID], [c0].[Address], [c0].[City], [c0].[CompanyName], [c0].[ContactName], [c0].[ContactTitle], [c0].[Country], [c0].[Fax], [c0].[Phone], [c0].[PostalCode], [c0].[Region]
FROM (
    SELECT [c].[CustomerID], [c].[Address], [c].[City], [c].[CompanyName], [c].[ContactName], [c].[ContactTitle], [c].[Country], [c].[Fax], [c].[Phone], [c].[PostalCode], [c].[Region], (
        SELECT MAX([o].[EmployeeID])
        FROM [Orders] AS [o]
        WHERE [c].[CustomerID] = [o].[CustomerID]) AS [Key]
    FROM [Customers] AS [c]
    WHERE [c].[CustomerID] LIKE N'F%' OR [c].[CustomerID] LIKE N'P%'
) AS [c0]
ORDER BY [c0].[Key], [c0].[CustomerID]
""",
            //
            """
SELECT [c0].[Key], [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate], [c0].[CustomerID]
FROM (
    SELECT [c].[CustomerID], (
        SELECT MAX([o].[EmployeeID])
        FROM [Orders] AS [o]
        WHERE [c].[CustomerID] = [o].[CustomerID]) AS [Key]
    FROM [Customers] AS [c]
    WHERE [c].[CustomerID] LIKE N'F%' OR [c].[CustomerID] LIKE N'P%'
) AS [c0]
INNER JOIN [Orders] AS [o0] ON [c0].[CustomerID] = [o0].[CustomerID]
ORDER BY [c0].[Key], [c0].[CustomerID]
""");
    }

    public override async Task CountBy_property(bool async)
    {
        await base.CountBy_property(async);

        AssertSql(
            """
SELECT [o].[ProductID] AS [Key], COUNT(*) AS [Value]
FROM [Order Details] AS [o]
GROUP BY [o].[ProductID]
""");
    }

    public override async Task CountBy_after_Where(bool async)
    {
        await base.CountBy_after_Where(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], COUNT(*) AS [Value]
FROM [Orders] AS [o]
WHERE [o].[CustomerID] LIKE N'A%'
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task CountBy_anonymous_type_key(bool async)
    {
        await base.CountBy_anonymous_type_key(async);

        AssertSql(
            """
SELECT [p].[SupplierID], [p].[Discontinued], COUNT(*) AS [Value]
FROM [Products] AS [p]
GROUP BY [p].[SupplierID], [p].[Discontinued]
""");
    }

    public override async Task CountBy_Where_on_count(bool async)
    {
        await base.CountBy_Where_on_count(async);

        AssertSql(
            """
SELECT [o].[ProductID] AS [Key], COUNT(*) AS [Value]
FROM [Order Details] AS [o]
GROUP BY [o].[ProductID]
HAVING COUNT(*) > 40
""");
    }

    public override async Task CountBy_OrderByDescending_count_Take(bool async)
    {
        await base.CountBy_OrderByDescending_count_Take(async);

        AssertSql(
            """
@p='5'

SELECT TOP(@p) [o].[ProductID] AS [Key], COUNT(*) AS [Value]
FROM [Order Details] AS [o]
GROUP BY [o].[ProductID]
ORDER BY COUNT(*) DESC, [o].[ProductID]
""");
    }

    public override async Task CountBy_Select_key(bool async)
    {
        await base.CountBy_Select_key(async);

        AssertSql(
            """
SELECT [o].[ProductID]
FROM [Order Details] AS [o]
GROUP BY [o].[ProductID]
""");
    }

    public override async Task CountBy_over_navigation_in_projection(bool async)
    {
        await base.CountBy_over_navigation_in_projection(async);

        AssertSql(
            """
SELECT [c].[CustomerID], [o0].[Key], [o0].[Value]
FROM [Customers] AS [c]
OUTER APPLY (
    SELECT [o].[EmployeeID] AS [Key], COUNT(*) AS [Value]
    FROM [Orders] AS [o]
    WHERE [c].[CustomerID] = [o].[CustomerID]
    GROUP BY [o].[EmployeeID]
) AS [o0]
WHERE [c].[CustomerID] LIKE N'A%'
ORDER BY [c].[CustomerID]
""");
    }

    public override async Task CountBy_with_comparer(bool async)
    {
        await base.CountBy_with_comparer(async);

        AssertSql();
    }

    public override async Task GroupBy_string_aggregate_as_element_of_inline_collection_Contains(bool async)
    {
        await base.GroupBy_string_aggregate_as_element_of_inline_collection_Contains(async);

        AssertSql(
            """
SELECT [c].[City] AS [Key], CASE
    WHEN N'ALFKI' IN (COALESCE(STRING_AGG([c].[CustomerID], N'|'), N''), N'') THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END AS [IsAlfki]
FROM [Customers] AS [c]
GROUP BY [c].[City]
""");
    }

    public override async Task GroupBy_string_aggregate_as_element_of_inline_collection_Contains_in_predicate(bool async)
    {
        await base.GroupBy_string_aggregate_as_element_of_inline_collection_Contains_in_predicate(async);

        AssertSql(
            """
SELECT [c].[City]
FROM [Customers] AS [c]
GROUP BY [c].[City]
HAVING N'ALFKI' IN (COALESCE(STRING_AGG([c].[CustomerID], N'|'), N''), N'')
""");
    }

    public override async Task GroupBy_wrapped_string_aggregate_as_element_of_inline_collection_Contains(bool async)
    {
        await base.GroupBy_wrapped_string_aggregate_as_element_of_inline_collection_Contains(async);

        AssertSql(
            """
SELECT [c].[City] AS [Key], CASE
    WHEN N'alfki' IN (LOWER(COALESCE(STRING_AGG([c].[CustomerID], N'|'), N'')), N'') THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END AS [IsAlfki]
FROM [Customers] AS [c]
GROUP BY [c].[City]
""");
    }

    public override async Task GroupBy_trimmed_string_aggregate_as_element_of_inline_collection_Contains(bool async)
    {
        await base.GroupBy_trimmed_string_aggregate_as_element_of_inline_collection_Contains(async);

        AssertSql(
            """
SELECT [c].[City] AS [Key], CASE
    WHEN N'ALFKI' IN (LTRIM(RTRIM(COALESCE(STRING_AGG([c].[CustomerID], N'|'), N''))), N'') THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END AS [IsAlfki]
FROM [Customers] AS [c]
GROUP BY [c].[City]
""");
    }

    public override async Task GroupBy_string_aggregate_StartsWith_constant_as_element_of_inline_collection_Contains(bool async)
    {
        await base.GroupBy_string_aggregate_StartsWith_constant_as_element_of_inline_collection_Contains(async);

        AssertSql(
            """
SELECT [c].[City] AS [Key], CASE
    WHEN N'y' IN (CASE
        WHEN COALESCE(STRING_AGG([c].[CustomerID], N'|'), N'') LIKE N'ALF%' THEN N'y'
        ELSE N'n'
    END, N'') THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END AS [A]
FROM [Customers] AS [c]
GROUP BY [c].[City]
""");
    }

    public override async Task GroupBy_string_aggregate_StartsWith_column_as_element_of_inline_collection_Contains(bool async)
    {
        await base.GroupBy_string_aggregate_StartsWith_column_as_element_of_inline_collection_Contains(async);

        AssertSql(
            """
SELECT [c0].[Key], CASE
    WHEN N'y' IN (CASE
        WHEN [c0].[Key] IS NOT NULL AND LEFT(COALESCE(STRING_AGG([c0].[CustomerID], N'|'), N''), LEN([c0].[Key])) = [c0].[Key] THEN N'y'
        ELSE N'n'
    END, N'') THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END AS [A]
FROM (
    SELECT [c].[CustomerID], SUBSTRING([c].[CustomerID], 0 + 1, 1) AS [Key]
    FROM [Customers] AS [c]
) AS [c0]
GROUP BY [c0].[Key]
""");
    }

    public override async Task GroupBy_aggregate_under_date_part_as_element_of_inline_collection_Contains(bool async)
    {
        await base.GroupBy_aggregate_under_date_part_as_element_of_inline_collection_Contains(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], CASE
    WHEN 1998 IN (0) OR (1998 = DATEPART(year, MAX([o].[OrderDate])) AND MAX([o].[OrderDate]) IS NOT NULL) THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END AS [A]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_aggregate_under_date_add_as_element_of_inline_collection_Contains(bool async)
    {
        await base.GroupBy_aggregate_under_date_add_as_element_of_inline_collection_Contains(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], CASE
    WHEN '1998-05-07T00:00:00.000' IN ('0001-01-01T00:00:00.000') OR ('1998-05-07T00:00:00.000' = DATEADD(day, CAST(1.0E0 AS int), MAX([o].[OrderDate])) AND MAX([o].[OrderDate]) IS NOT NULL) THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END AS [A]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
""");
    }

    public override async Task GroupBy_string_aggregate_as_element_of_inline_collection_Contains_from_inner_query(bool async)
    {
        await base.GroupBy_string_aggregate_as_element_of_inline_collection_Contains_from_inner_query(async);

        AssertSql();
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task GroupBy_statistical_aggregate_as_element_of_inline_collection_Contains_in_predicate(bool async)
    {
        await using var context = CreateContext();

        // The population standard deviation is zero exactly when every quantity in the order is the same.
        var expected = context.Set<OrderDetail>().AsEnumerable().GroupBy(od => od.OrderID)
            .Where(g => g.Select(od => od.Quantity).Distinct().Count() == 1)
            .Select(g => g.Key)
            .Order()
            .ToList();
        ClearLog();

        var query = context.Set<OrderDetail>().GroupBy(od => od.OrderID)
            .Where(g => new[] { EF.Functions.StandardDeviationPopulation(g.Select(od => (double)od.Quantity)), -1 }.Contains(0))
            .Select(g => g.Key);

        var results = async ? await query.ToListAsync() : query.ToList();

        Assert.NotEmpty(expected);
        Assert.Equal(expected, results.Order());

        AssertSql(
            """
SELECT [o].[OrderID]
FROM [Order Details] AS [o]
GROUP BY [o].[OrderID]
HAVING 0.0E0 IN (STDEVP(CAST([o].[Quantity] AS float)), -1.0E0)
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task GroupBy_rounded_statistical_aggregate_as_element_of_inline_collection_Contains_in_predicate(bool async)
    {
        await using var context = CreateContext();

        // The population standard deviation is zero exactly when every quantity in the order is the same.
        var expected = context.Set<OrderDetail>().AsEnumerable().GroupBy(od => od.OrderID)
            .Where(g => g.Select(od => od.Quantity).Distinct().Count() == 1)
            .Select(g => g.Key)
            .Order()
            .ToList();
        ClearLog();

        var query = context.Set<OrderDetail>().GroupBy(od => od.OrderID)
            .Where(g => new[]
            {
                Math.Round(EF.Functions.StandardDeviationPopulation(g.Select(od => (double)od.Quantity))!.Value, 2), -1
            }.Contains(0))
            .Select(g => g.Key);

        var results = async ? await query.ToListAsync() : query.ToList();

        Assert.NotEmpty(expected);
        Assert.Equal(expected, results.Order());

        AssertSql(
            """
SELECT [o].[OrderID]
FROM [Order Details] AS [o]
GROUP BY [o].[OrderID]
HAVING 0.0E0 IN (ROUND(STDEVP(CAST([o].[Quantity] AS float)), 2), -1.0E0)
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task GroupBy_Log10_statistical_aggregate_as_element_of_inline_collection_Contains_in_predicate(bool async)
    {
        await using var context = CreateContext();

        // The population standard deviation is zero exactly when every quantity in the order is the same, and log10(0 + 1) is zero.
        var expected = context.Set<OrderDetail>().AsEnumerable().GroupBy(od => od.OrderID)
            .Where(g => g.Select(od => od.Quantity).Distinct().Count() == 1)
            .Select(g => g.Key)
            .Order()
            .ToList();
        ClearLog();

        var query = context.Set<OrderDetail>().GroupBy(od => od.OrderID)
            .Where(g => new[]
            {
                Math.Log10(EF.Functions.StandardDeviationPopulation(g.Select(od => (double)od.Quantity))!.Value + 1), -1
            }.Contains(0))
            .Select(g => g.Key);

        var results = async ? await query.ToListAsync() : query.ToList();

        Assert.NotEmpty(expected);
        Assert.Equal(expected, results.Order());

        AssertSql(
            """
SELECT [o].[OrderID]
FROM [Order Details] AS [o]
GROUP BY [o].[OrderID]
HAVING 0.0E0 IN (LOG10(STDEVP(CAST([o].[Quantity] AS float)) + 1.0E0), -1.0E0)
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task GroupBy_statistical_aggregate_as_element_of_inline_collection_Contains_from_inner_query(bool async)
    {
        await using var context = CreateContext();

        var query = context.Set<Order>().GroupBy(o => o.CustomerID)
            .Select(g => new
            {
                g.Key,
                A = context.Set<Employee>().Where(e => e.City == "Seattle").GroupBy(e => e.City)
                    .Select(g2 => new[]
                    {
                        EF.Functions.StandardDeviationPopulation(g.Select(o => (double)(o.OrderID + g2.Key!.Length))), -1
                    }.Contains(0))
                    .FirstOrDefault()
            });

        if (async)
        {
            await AssertTranslationFailed(() => query.ToListAsync());
        }
        else
        {
            AssertTranslationFailed(() => query.ToList());
        }

        AssertSql();
    }

    // Written in the inner query, the aggregate reaches the outer grouping only through its outer reference, which SQL Server
    // doesn't keep for an argument containing a subquery. STDEVP has no subquery to fall back to, so it fails to translate.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task GroupBy_statistical_aggregate_with_subquery_selector_from_inner_query(bool async)
    {
        await using var context = CreateContext();

        var query = context.Set<Order>().GroupBy(o => o.CustomerID)
            .Select(g => new
            {
                g.Key,
                A = context.Set<Employee>().GroupBy(e => e.City)
                    .OrderBy(g2 => g2.Key)
                    .Select(g2 => EF.Functions.StandardDeviationPopulation(
                        g.Select(o => (double)context.Set<Order>().Count(o2 => o2.CustomerID == o.CustomerID))))
                    .FirstOrDefault()
            });

        if (async)
        {
            await AssertTranslationFailed(() => query.ToListAsync());
        }
        else
        {
            AssertTranslationFailed(() => query.ToList());
        }

        AssertSql();
    }

    // string.Join over an array becomes CONCAT_WS, a function the folding knows nothing about; the string aggregate under it, which
    // has no subquery to fall back to, must still be folded in.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task GroupBy_string_aggregate_under_CONCAT_WS_as_element_of_inline_collection_Contains(bool async)
    {
        if (!SqlServerTestEnvironment.IsFunctions2017Supported)
        {
            throw Xunit.Sdk.SkipException.ForSkip("Requires IsFunctions2017Supported");
        }

        await AssertQuery(
            async,
            ss => ss.Set<Customer>().GroupBy(c => c.City)
                .Select(g => new
                {
                    g.Key,
                    A = new[] { string.Join("|", new[] { g.Key, string.Join(",", g.Select(c => c.CustomerID)) }), "" }
                        .Contains("Berlin|ALFKI")
                }),
            elementSorter: e => e.Key);

        AssertSql(
            """
SELECT [c].[City] AS [Key], CASE
    WHEN N'Berlin|ALFKI' IN (CONCAT_WS(N'|', COALESCE([c].[City], N''), COALESCE(STRING_AGG([c].[CustomerID], N','), N'')), N'') THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END AS [A]
FROM [Customers] AS [c]
GROUP BY [c].[City]
""");
    }

    public override async Task Concat_of_groupings_Select_aggregate(bool async)
    {
        await base.Concat_of_groupings_Select_aggregate(async);

        AssertSql(
            """
SELECT [o].[CustomerID], [o].[OrderDate], COUNT(*) AS [Count]
FROM [Orders] AS [o]
GROUP BY GROUPING SETS (([o].[CustomerID]), ([o].[OrderDate]))
""");
    }

    public override async Task Concat_of_groupings_with_total_Select_multiple_aggregates(bool async)
    {
        await base.Concat_of_groupings_with_total_Select_multiple_aggregates(async);

        AssertSql(
            """
SELECT [o].[CustomerID], [o].[OrderDate], ISNULL(SUM([o].[OrderID]), 0) AS [Sum], COUNT(DISTINCT ([o].[CustomerID])) AS [Customers]
FROM [Orders] AS [o]
WHERE [o].[OrderID] < 10300
GROUP BY GROUPING SETS (([o].[CustomerID]), ([o].[OrderDate]), ())
""");
    }

    public override async Task Concat_of_groupings_over_empty_source(bool async)
    {
        await base.Concat_of_groupings_over_empty_source(async);

        AssertSql(
            """
SELECT [o].[CustomerID], NULL AS [OrderDate], COUNT(*) AS [Count]
FROM [Orders] AS [o]
WHERE [o].[OrderID] < 0
GROUP BY GROUPING SETS (([o].[CustomerID]), ())
""");
    }

    public override async Task Concat_of_groupings_Where_aggregate_Select(bool async)
    {
        await base.Concat_of_groupings_Where_aggregate_Select(async);

        AssertSql(
            """
SELECT [o].[CustomerID], [o].[OrderDate], COUNT(*) AS [Count]
FROM [Orders] AS [o]
GROUP BY GROUPING SETS (([o].[CustomerID]), ([o].[OrderDate]))
HAVING COUNT(*) > 20
""");
    }

    public override async Task Concat_of_groupings_Select_composed(bool async)
    {
        await base.Concat_of_groupings_Select_composed(async);

        AssertSql(
            """
@p='1'
@p1='5'

SELECT [o].[CustomerID], [o].[OrderDate], COUNT(*) AS [Count]
FROM [Orders] AS [o]
GROUP BY GROUPING SETS (([o].[CustomerID]), ([o].[OrderDate]))
HAVING [o].[CustomerID] IS NULL
ORDER BY COUNT(*), [o].[OrderDate]
OFFSET @p ROWS FETCH NEXT @p1 ROWS ONLY
""");
    }

    public override async Task Concat_of_groupings_by_scalar_key(bool async)
    {
        await base.Concat_of_groupings_by_scalar_key(async);

        AssertSql(
            """
SELECT [o].[CustomerID] AS [Key], MAX([o].[OrderID]) AS [Max]
FROM [Orders] AS [o]
GROUP BY GROUPING SETS (([o].[CustomerID]), ())
""");
    }

    public override async Task Concat_of_groupings_with_null_key_values(bool async)
    {
        await base.Concat_of_groupings_with_null_key_values(async);

        AssertSql(
            """
SELECT [c].[Region], [c].[Country], COUNT(*) AS [Count]
FROM [Customers] AS [c]
GROUP BY GROUPING SETS (([c].[Region]), ([c].[Country]))
""");
    }

    public override async Task Concat_of_groupings_query_syntax(bool async)
    {
        await base.Concat_of_groupings_query_syntax(async);

        AssertSql(
            """
SELECT [c].[Region], [c].[Country], COUNT(*) AS [Count]
FROM [Customers] AS [c]
GROUP BY GROUPING SETS (([c].[Region]), ([c].[Country]))
HAVING COUNT(*) > 2
""");
    }

    public override async Task Concat_of_groupings_with_element_selector(bool async)
    {
        await base.Concat_of_groupings_with_element_selector(async);

        AssertSql(
            """
SELECT [o].[CustomerID], [o].[OrderDate], ISNULL(SUM([o].[OrderID]), 0) AS [Sum]
FROM [Orders] AS [o]
GROUP BY GROUPING SETS (([o].[CustomerID]), ([o].[OrderDate]))
""");
    }

    public override async Task Concat_of_groupings_right_nested(bool async)
    {
        await base.Concat_of_groupings_right_nested(async);

        AssertSql(
            """
SELECT [c].[Region], [c].[Country], COUNT(*) AS [Count]
FROM [Customers] AS [c]
GROUP BY GROUPING SETS (([c].[Region]), ([c].[Country]), ())
""");
    }

    public override async Task Concat_of_groupings_with_parameter(bool async)
    {
        await base.Concat_of_groupings_with_parameter(async);

        AssertSql(
            """
@p='10299'
@orderId='10300'

SELECT [o].[CustomerID], [o].[OrderDate], COUNT(CASE
    WHEN [o].[OrderID] <> @p THEN 1
END) AS [Count]
FROM [Orders] AS [o]
WHERE [o].[OrderID] < @orderId
GROUP BY GROUPING SETS (([o].[CustomerID]), ([o].[OrderDate]))
""");
    }

    public override async Task Concat_of_groupings_OrderBy_is_not_translated(bool async)
    {
        await base.Concat_of_groupings_OrderBy_is_not_translated(async);

        AssertSql();
    }

    public override async Task Union_of_groupings_is_not_translated(bool async)
    {
        await base.Union_of_groupings_is_not_translated(async);

        AssertSql();
    }

    public override async Task Concat_of_groupings_by_non_nullable_columns(bool async)
    {
        await base.Concat_of_groupings_by_non_nullable_columns(async);

        AssertSql(
            """
SELECT [o].[ProductID], [o].[Quantity], COUNT(*) AS [Count]
FROM [Order Details] AS [o]
GROUP BY GROUPING SETS (([o].[ProductID]), ([o].[Quantity]))
HAVING [o].[ProductID] IS NULL AND [o].[Quantity] IS NOT NULL
""");
    }

    public override async Task Concat_of_groupings_with_shared_and_repeated_keys(bool async)
    {
        await base.Concat_of_groupings_with_shared_and_repeated_keys(async);

        AssertSql(
            """
SELECT [c].[Country], [c].[City], COUNT(*) AS [Count]
FROM [Customers] AS [c]
GROUP BY GROUPING SETS (([c].[Country], [c].[City]), ([c].[Country]), ([c].[Country]), ())
""");
    }

    public override async Task Concat_of_groupings_by_expression(bool async)
    {
        await base.Concat_of_groupings_by_expression(async);

        AssertSql(
            """
SELECT [o0].[Item1] AS [Year], [o0].[Item2] AS [Month], COUNT(*) AS [Count]
FROM (
    SELECT DATEPART(year, [o].[OrderDate]) AS [Item1], DATEPART(month, [o].[OrderDate]) AS [Item2]
    FROM [Orders] AS [o]
) AS [o0]
GROUP BY GROUPING SETS (([o0].[Item1]), ([o0].[Item2]))
""");
    }

    public override async Task Concat_of_groupings_over_different_sources(bool async)
    {
        await base.Concat_of_groupings_over_different_sources(async);

        AssertSql(
            """
SELECT [o0].[CustomerID], [o0].[OrderDate0] AS [OrderDate], COUNT(*) AS [Count]
FROM (
    SELECT [o].[CustomerID], NULL AS [OrderDate0]
    FROM [Orders] AS [o]
    WHERE [o].[OrderID] < 10300
) AS [o0]
GROUP BY [o0].[CustomerID], [o0].[OrderDate0]
UNION ALL
SELECT [o2].[CustomerID0] AS [CustomerID], [o2].[OrderDate], COUNT(*) AS [Count]
FROM (
    SELECT [o1].[OrderDate], NULL AS [CustomerID0]
    FROM [Orders] AS [o1]
    WHERE [o1].[OrderID] > 11000
) AS [o2]
GROUP BY [o2].[CustomerID0], [o2].[OrderDate]
""");
    }

    public override async Task Concat_of_groupings_Select_Count(bool async)
    {
        await base.Concat_of_groupings_Select_Count(async);

        AssertSql(
            """
SELECT COUNT(*)
FROM (
    SELECT 1 AS empty
    FROM [Orders] AS [o]
    GROUP BY GROUPING SETS (([o].[CustomerID]), ([o].[OrderDate]))
    HAVING COUNT(*) > 10
) AS [o0]
""");
    }

    public override async Task Concat_of_groupings_in_subquery(bool async)
    {
        await base.Concat_of_groupings_in_subquery(async);

        AssertSql(
            """
SELECT [c].[CustomerID], [c].[Address], [c].[City], [c].[CompanyName], [c].[ContactName], [c].[ContactTitle], [c].[Country], [c].[Fax], [c].[Phone], [c].[PostalCode], [c].[Region]
FROM [Customers] AS [c]
WHERE EXISTS (
    SELECT 1
    FROM [Orders] AS [o]
    GROUP BY GROUPING SETS (([o].[CustomerID]), ([o].[OrderDate]))
    HAVING [o].[CustomerID] = [c].[CustomerID] AND COUNT(*) > 20)
""");
    }

    public override async Task Concat_of_groupings_with_total_over_empty_source(bool async)
    {
        await base.Concat_of_groupings_with_total_over_empty_source(async);

        AssertSql(
            """
SELECT [o].[CustomerID], [o].[OrderDate], COUNT(*) AS [Count]
FROM [Orders] AS [o]
WHERE [o].[OrderID] < 0
GROUP BY GROUPING SETS (([o].[CustomerID]), ([o].[OrderDate]), ())
""");
    }

    public override async Task Concat_of_groupings_by_same_column_in_different_members(bool async)
    {
        await base.Concat_of_groupings_by_same_column_in_different_members(async);

        AssertSql(
            """
SELECT [o0].[CustomerID] AS [A], [o0].[B], COUNT(*) AS [Count]
FROM (
    SELECT [o].[CustomerID], NULL AS [B]
    FROM [Orders] AS [o]
) AS [o0]
GROUP BY [o0].[CustomerID], [o0].[B]
UNION ALL
SELECT [o2].[A], [o2].[CustomerID] AS [B], COUNT(*) AS [Count]
FROM (
    SELECT [o1].[CustomerID], NULL AS [A]
    FROM [Orders] AS [o1]
) AS [o2]
GROUP BY [o2].[A], [o2].[CustomerID]
""");
    }

    public override async Task Concat_of_groupings_Select_element_subquery(bool async)
    {
        await base.Concat_of_groupings_Select_element_subquery(async);

        AssertSql(
            """
SELECT [o0].[CustomerID], [o0].[OrderDate0] AS [OrderDate], ISNULL((
    SELECT TOP(1) [o1].[OrderID]
    FROM (
        SELECT [o2].[OrderID], [o2].[CustomerID], NULL AS [OrderDate0]
        FROM [Orders] AS [o2]
    ) AS [o1]
    WHERE ([o0].[CustomerID] = [o1].[CustomerID] OR ([o0].[CustomerID] IS NULL AND [o1].[CustomerID] IS NULL)) AND ([o0].[OrderDate0] = [o1].[OrderDate0] OR ([o0].[OrderDate0] IS NULL AND [o1].[OrderDate0] IS NULL))
    ORDER BY [o1].[OrderID]), 0) AS [First]
FROM (
    SELECT [o].[CustomerID], NULL AS [OrderDate0]
    FROM [Orders] AS [o]
) AS [o0]
GROUP BY [o0].[CustomerID], [o0].[OrderDate0]
UNION ALL
SELECT [o4].[CustomerID0] AS [CustomerID], [o4].[OrderDate], ISNULL((
    SELECT TOP(1) [o5].[OrderID]
    FROM (
        SELECT [o6].[OrderID], [o6].[OrderDate], NULL AS [CustomerID0]
        FROM [Orders] AS [o6]
    ) AS [o5]
    WHERE ([o4].[CustomerID0] = [o5].[CustomerID0] OR ([o4].[CustomerID0] IS NULL AND [o5].[CustomerID0] IS NULL)) AND ([o4].[OrderDate] = [o5].[OrderDate] OR ([o4].[OrderDate] IS NULL AND [o5].[OrderDate] IS NULL))
    ORDER BY [o5].[OrderID]), 0) AS [First]
FROM (
    SELECT [o3].[OrderDate], NULL AS [CustomerID0]
    FROM [Orders] AS [o3]
) AS [o4]
GROUP BY [o4].[CustomerID0], [o4].[OrderDate]
""");
    }

    public override async Task Concat_of_groupings_Select_subquery_correlated_to_key(bool async)
    {
        await base.Concat_of_groupings_Select_subquery_correlated_to_key(async);

        AssertSql(
            """
SELECT [o0].[ProductID], [o0].[Quantity0] AS [Quantity], (
    SELECT COUNT(*)
    FROM [Products] AS [p]
    WHERE [p].[ProductID] <> [o0].[ProductID]) AS [Others]
FROM (
    SELECT [o].[ProductID], NULL AS [Quantity0]
    FROM [Order Details] AS [o]
) AS [o0]
GROUP BY [o0].[ProductID], [o0].[Quantity0]
UNION ALL
SELECT [o2].[ProductID0] AS [ProductID], [o2].[Quantity], (
    SELECT COUNT(*)
    FROM [Products] AS [p0]
    WHERE [p0].[ProductID] <> [o2].[ProductID0] OR [o2].[ProductID0] IS NULL) AS [Others]
FROM (
    SELECT [o1].[Quantity], NULL AS [ProductID0]
    FROM [Order Details] AS [o1]
) AS [o2]
GROUP BY [o2].[ProductID0], [o2].[Quantity]
""");
    }

    public override async Task Concat_of_groupings_coalesce_on_non_nullable_key_column(bool async)
    {
        await base.Concat_of_groupings_coalesce_on_non_nullable_key_column(async);

        AssertSql(
            """
SELECT ISNULL([o].[ProductID], -1) AS [ProductID], ISNULL([o].[Quantity], CAST(-1 AS smallint)) AS [Quantity], COUNT(*) AS [Count]
FROM [Order Details] AS [o]
GROUP BY GROUPING SETS (([o].[ProductID]), ([o].[Quantity]))
HAVING ISNULL([o].[ProductID], -1) = -1
""");
    }

    public override async Task Concat_of_groupings_Select_aggregate_referencing_key(bool async)
    {
        await base.Concat_of_groupings_Select_aggregate_referencing_key(async);

        AssertSql(
            """
SELECT [o0].[CustomerID], [o0].[OrderDate0] AS [OrderDate], COUNT(CASE
    WHEN [o0].[CustomerID] = [o0].[CustomerID] OR [o0].[CustomerID] IS NULL THEN 1
END) AS [Count]
FROM (
    SELECT [o].[CustomerID], NULL AS [OrderDate0]
    FROM [Orders] AS [o]
) AS [o0]
GROUP BY [o0].[CustomerID], [o0].[OrderDate0]
UNION ALL
SELECT [o2].[CustomerID0] AS [CustomerID], [o2].[OrderDate], COUNT(CASE
    WHEN [o2].[CustomerID] = [o2].[CustomerID0] OR ([o2].[CustomerID] IS NULL AND [o2].[CustomerID0] IS NULL) THEN 1
END) AS [Count]
FROM (
    SELECT [o1].[CustomerID], [o1].[OrderDate], NULL AS [CustomerID0]
    FROM [Orders] AS [o1]
) AS [o2]
GROUP BY [o2].[CustomerID0], [o2].[OrderDate]
""");
    }

    public override async Task Concat_of_groupings_Select_first_element(bool async)
    {
        await base.Concat_of_groupings_Select_first_element(async);

        AssertSql(
            """
SELECT [o1].[OrderID], [o1].[CustomerID], [o1].[EmployeeID], [o1].[OrderDate]
FROM (
    SELECT [o0].[OrderID], [o0].[CustomerID], [o0].[EmployeeID], [o0].[OrderDate], ROW_NUMBER() OVER(PARTITION BY [o0].[CustomerID], [o0].[OrderDate0] ORDER BY [o0].[OrderID]) AS [row]
    FROM (
        SELECT [o].[OrderID], [o].[CustomerID], [o].[EmployeeID], [o].[OrderDate], NULL AS [OrderDate0]
        FROM [Orders] AS [o]
    ) AS [o0]
) AS [o1]
WHERE [o1].[row] <= 1
UNION ALL
SELECT [o4].[OrderID], [o4].[CustomerID], [o4].[EmployeeID], [o4].[OrderDate]
FROM (
    SELECT [o3].[OrderID], [o3].[CustomerID], [o3].[EmployeeID], [o3].[OrderDate], ROW_NUMBER() OVER(PARTITION BY [o3].[CustomerID0], [o3].[OrderDate] ORDER BY [o3].[OrderID]) AS [row]
    FROM (
        SELECT [o2].[OrderID], [o2].[CustomerID], [o2].[EmployeeID], [o2].[OrderDate], NULL AS [CustomerID0]
        FROM [Orders] AS [o2]
    ) AS [o3]
) AS [o4]
WHERE [o4].[row] <= 1
""");
    }

    // Without grouping sets the client method would end up under the set operation, which isn't supported.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Concat_of_groupings_Select_client_method(bool async)
    {
        await AssertQuery(
            async,
            ss => ss.Set<OrderDetail>().GroupBy(od => new { ProductID = (int?)od.ProductID, Quantity = (short?)null })
                .Concat(ss.Set<OrderDetail>().GroupBy(od => new { ProductID = (int?)null, Quantity = (short?)od.Quantity }))
                .Select(g => new
                {
                    ProductID = ClientIdentity(g.Key.ProductID),
                    g.Key.Quantity,
                    Count = g.Count()
                }),
            elementSorter: e => (e.ProductID, e.Quantity));

        AssertSql(
            """
SELECT [o].[ProductID], [o].[Quantity], COUNT(*)
FROM [Order Details] AS [o]
GROUP BY GROUPING SETS (([o].[ProductID]), ([o].[Quantity]))
""");
    }

    public override async Task Concat_of_groupings_Select_untranslatable_aggregate(bool async)
    {
        await base.Concat_of_groupings_Select_untranslatable_aggregate(async);

        AssertSql();
    }

    public override async Task Concat_of_projected_groupings_with_different_keys(bool async)
    {
        await base.Concat_of_projected_groupings_with_different_keys(async);

        AssertSql(
            """
SELECT [o].[CustomerID], [o].[OrderDate], COUNT(*) AS [Count]
FROM [Orders] AS [o]
GROUP BY GROUPING SETS (([o].[CustomerID]), ([o].[OrderDate]), ())
""");
    }

    public override async Task Concat_of_projected_groupings_with_composite_and_scalar_keys(bool async)
    {
        await base.Concat_of_projected_groupings_with_composite_and_scalar_keys(async);

        AssertSql(
            """
SELECT [c].[Country], [c].[City], COUNT(*) AS [Count]
FROM [Customers] AS [c]
GROUP BY GROUPING SETS (([c].[Country], [c].[City]), ([c].[Country]))
HAVING COUNT(*) > 1
""");
    }

    public override async Task Concat_of_projected_groupings_by_non_nullable_columns(bool async)
    {
        await base.Concat_of_projected_groupings_by_non_nullable_columns(async);

        AssertSql(
            """
SELECT [o].[ProductID], [o].[Quantity], COALESCE(SUM([o].[UnitPrice]), 0.0) AS [Sum]
FROM [Order Details] AS [o]
GROUP BY GROUPING SETS (([o].[ProductID]), ([o].[Quantity]))
""");
    }

    public override async Task Concat_of_projected_groupings_with_different_aggregates(bool async)
    {
        await base.Concat_of_projected_groupings_with_different_aggregates(async);

        AssertSql(
            """
SELECT [o].[CustomerID], NULL AS [OrderDate], COUNT(*) AS [Value]
FROM [Orders] AS [o]
GROUP BY [o].[CustomerID]
UNION ALL
SELECT NULL AS [CustomerID], [o0].[OrderDate], MAX([o0].[OrderID]) AS [Value]
FROM [Orders] AS [o0]
GROUP BY [o0].[OrderDate]
""");
    }

    public override async Task Concat_of_projected_groupings_not_projecting_key(bool async)
    {
        await base.Concat_of_projected_groupings_not_projecting_key(async);

        AssertSql(
            """
SELECT NULL AS [CustomerID], [o].[OrderDate], COUNT(*) AS [Count]
FROM [Orders] AS [o]
GROUP BY GROUPING SETS (([o].[CustomerID]), ([o].[OrderDate]))
""");
    }

    public override async Task Union_of_projected_groupings(bool async)
    {
        await base.Union_of_projected_groupings(async);

        AssertSql(
            """
SELECT [c0].[Region], [c0].[Count]
FROM (
    SELECT DISTINCT [c].[Region], COUNT(*) AS [Count]
    FROM [Customers] AS [c]
    GROUP BY GROUPING SETS (([c].[Region]), ())
) AS [c0]
""");
    }

    public override async Task Union_of_projected_groupings_not_projecting_key(bool async)
    {
        await base.Union_of_projected_groupings_not_projecting_key(async);

        AssertSql(
            """
SELECT [c0].[c]
FROM (
    SELECT DISTINCT COUNT(*) AS [c]
    FROM [Customers] AS [c]
    GROUP BY GROUPING SETS (([c].[Country]), ([c].[City]))
) AS [c0]
""");
    }

    public override async Task Union_of_projected_groupings_with_collection(bool async)
    {
        await base.Union_of_projected_groupings_with_collection(async);

        AssertSql(
            """
SELECT [c0].[City], [c0].[Country], [c1].[CustomerID]
FROM (
    SELECT DISTINCT [c].[City], [c].[Country]
    FROM [Customers] AS [c]
    GROUP BY GROUPING SETS (([c].[City]), ([c].[Country]))
) AS [c0]
LEFT JOIN [Customers] AS [c1] ON [c0].[City] = [c1].[City]
ORDER BY [c0].[City], [c0].[Country]
""");
    }

    public override async Task Concat_of_projected_groupings_with_different_predicates(bool async)
    {
        await base.Concat_of_projected_groupings_with_different_predicates(async);

        AssertSql(
            """
SELECT [c].[Country], [c].[City], COUNT(*) AS [Count]
FROM [Customers] AS [c]
GROUP BY GROUPING SETS (([c].[Country]), ([c].[City]))
HAVING COUNT(*) > CASE
    WHEN GROUPING_ID([c].[Country], [c].[City]) = 1 THEN 5
    ELSE 2
END
""");
    }

    public override async Task Concat_of_projected_groupings_over_empty_source(bool async)
    {
        await base.Concat_of_projected_groupings_over_empty_source(async);

        AssertSql(
            """
SELECT [o].[CustomerID], COUNT(*) AS [Count]
FROM [Orders] AS [o]
WHERE [o].[OrderID] < 0
GROUP BY GROUPING SETS (([o].[CustomerID]), ())
""");
    }

    public override async Task Concat_of_projected_groupings_with_labels(bool async)
    {
        await base.Concat_of_projected_groupings_with_labels(async);

        AssertSql(
            """
SELECT CASE
    WHEN GROUPING_ID([c].[Country], [c].[City]) = 0 THEN 2
    WHEN GROUPING_ID([c].[Country], [c].[City]) = 1 THEN 1
    ELSE 0
END AS [Level], [c].[Country], [c].[City], COUNT(*) AS [Count]
FROM [Customers] AS [c]
GROUP BY GROUPING SETS (([c].[Country], [c].[City]), ([c].[Country]), ())
""");
    }

    public override async Task Concat_of_projected_groupings_with_non_null_padding(bool async)
    {
        await base.Concat_of_projected_groupings_with_non_null_padding(async);

        AssertSql(
            """
SELECT CASE
    WHEN GROUPING_ID([c].[Region]) = 0 THEN [c].[Region]
    ELSE N'All'
END AS [Region], COUNT(*) AS [Count]
FROM [Customers] AS [c]
GROUP BY GROUPING SETS (([c].[Region]), ())
""");
    }

    public override async Task Concat_of_projected_groupings_with_labels_for_the_same_key(bool async)
    {
        await base.Concat_of_projected_groupings_with_labels_for_the_same_key(async);

        AssertSql(
            """
SELECT N'First' AS [Label], [c].[Country], COUNT(*) AS [Count]
FROM [Customers] AS [c]
GROUP BY [c].[Country]
UNION ALL
SELECT N'Second' AS [Label], [c0].[Country], COUNT(*) AS [Count]
FROM [Customers] AS [c0]
GROUP BY [c0].[Country]
""");
    }

    public override async Task Concat_of_groupings_with_constant_key_member(bool async)
    {
        await base.Concat_of_groupings_with_constant_key_member(async);

        AssertSql(
            """
SELECT CASE
    WHEN GROUPING_ID([c].[Country], [c].[City]) = 0 THEN 2
    WHEN GROUPING_ID([c].[Country], [c].[City]) = 1 THEN 1
    ELSE 0
END AS [Depth], CASE
    WHEN CASE
        WHEN GROUPING_ID([c].[Country], [c].[City]) = 0 THEN 2
        WHEN GROUPING_ID([c].[Country], [c].[City]) = 1 THEN 1
        ELSE 0
    END < 1 THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END AS [IsCountryTotal], [c].[Country], [c].[City], COUNT(*) AS [Count]
FROM [Customers] AS [c]
GROUP BY GROUPING SETS (([c].[Country], [c].[City]), ([c].[Country]), ())
HAVING CASE
    WHEN GROUPING_ID([c].[Country], [c].[City]) = 0 THEN 2
    WHEN GROUPING_ID([c].[Country], [c].[City]) = 1 THEN 1
    ELSE 0
END < 2 OR COUNT(*) > 1
""");
    }

    public override async Task Rollup_over_inline_levels(bool async)
    {
        await base.Rollup_over_inline_levels(async);

        AssertSql(
            """
SELECT [c].[Country], [c].[City], COUNT(DISTINCT ([c].[CustomerID])) AS [Customers]
FROM [Customers] AS [c]
GROUP BY GROUPING SETS ((), ([c].[Country]), ([c].[Country], [c].[City]))
""");
    }

    public override async Task Rollup_over_inline_levels_projecting_level(bool async)
    {
        await base.Rollup_over_inline_levels_projecting_level(async);

        AssertSql(
            """
SELECT CASE
    WHEN GROUPING_ID([o].[CustomerID], [o].[OrderDate]) = 3 THEN 0
    WHEN GROUPING_ID([o].[CustomerID], [o].[OrderDate]) = 1 THEN 1
    ELSE 2
END AS [Depth], [o].[CustomerID], [o].[OrderDate], COUNT(*) AS [Count], MAX([o].[OrderID]) AS [LastOrder]
FROM [Orders] AS [o]
GROUP BY GROUPING SETS ((), ([o].[CustomerID]), ([o].[CustomerID], [o].[OrderDate]))
HAVING CASE
    WHEN GROUPING_ID([o].[CustomerID], [o].[OrderDate]) = 3 THEN 0
    WHEN GROUPING_ID([o].[CustomerID], [o].[OrderDate]) = 1 THEN 1
    ELSE 2
END < 2 OR COUNT(*) > 1
""");
    }

    public override async Task Grouping_sets_over_inline_masks(bool async)
    {
        await base.Grouping_sets_over_inline_masks(async);

        AssertSql(
            """
SELECT CASE
    WHEN GROUPING_ID([c].[Country], [c].[Region]) = 0 THEN 3
    WHEN GROUPING_ID([c].[Country], [c].[Region]) = 2 THEN 2
    ELSE 0
END AS [Mask], [c].[Country], [c].[Region], COUNT(*) AS [Count]
FROM [Customers] AS [c]
GROUP BY GROUPING SETS (([c].[Country], [c].[Region]), ([c].[Region]), ())
""");
    }

    public override async Task Rollup_over_inline_levels_reading_level_of_elements(bool async)
    {
        await base.Rollup_over_inline_levels_reading_level_of_elements(async);

        AssertSql(
            """
SELECT [c0].[Country0] AS [Country], COUNT(*) AS [Count], ISNULL(SUM(0), 0) AS [Depths]
FROM (
    SELECT 0 AS [Depth], NULL AS [Country0]
    FROM [Customers] AS [c]
) AS [c0]
GROUP BY [c0].[Depth], [c0].[Country0]
UNION ALL
SELECT [c2].[Country], COUNT(*) AS [Count], ISNULL(SUM(1), 0) AS [Depths]
FROM (
    SELECT [c1].[Country], 1 AS [Depth]
    FROM [Customers] AS [c1]
) AS [c2]
GROUP BY [c2].[Depth], [c2].[Country]
""");
    }

    public override async Task Cube_over_nested_groupings(bool async)
    {
        await base.Cube_over_nested_groupings(async);

        AssertSql(
            """
SELECT [c].[Country], [c].[City], COUNT(*) AS [Count]
FROM [Customers] AS [c]
GROUP BY GROUPING SETS (([c].[Country], [c].[City]), ([c].[Country]), ([c].[City]), ())
""");
    }

    public override async Task Cube_over_nested_groupings_with_three_dimensions(bool async)
    {
        await base.Cube_over_nested_groupings_with_three_dimensions(async);

        AssertSql(
            """
SELECT [c].[Country], [c].[Region], [c].[ContactTitle], COUNT(DISTINCT ([c].[CustomerID])) AS [Customers]
FROM [Customers] AS [c]
GROUP BY GROUPING SETS (([c].[Country], [c].[Region], [c].[ContactTitle]), ([c].[Country], [c].[Region]), ([c].[Country], [c].[ContactTitle]), ([c].[Country]), ([c].[Region], [c].[ContactTitle]), ([c].[Region]), ([c].[ContactTitle]), ())
""");
    }

    public override async Task Cube_over_nested_groupings_with_nested_projection(bool async)
    {
        await base.Cube_over_nested_groupings_with_nested_projection(async);

        AssertSql(
            """
SELECT [c].[Country], [c].[Region], [c].[ContactTitle], COUNT(*) AS [Count]
FROM [Customers] AS [c]
GROUP BY GROUPING SETS (([c].[Country], [c].[Region], [c].[ContactTitle]), ([c].[Country], [c].[Region]), ([c].[Country], [c].[ContactTitle]), ([c].[Country]), ([c].[Region], [c].[ContactTitle]), ([c].[Region]), ([c].[ContactTitle]), ())
HAVING COUNT(*) > 1
""");
    }

    public override async Task Cube_over_nested_groupings_with_two_from_clauses(bool async)
    {
        await base.Cube_over_nested_groupings_with_two_from_clauses(async);

        AssertSql(
            """
SELECT [c].[Country], [c].[City], COUNT(*) AS [Count]
FROM [Customers] AS [c]
GROUP BY GROUPING SETS (([c].[Country], [c].[City]), ([c].[Country]), ([c].[City]), ())
""");
    }

    public override async Task Nested_groupings_with_result_selector(bool async)
    {
        await base.Nested_groupings_with_result_selector(async);

        AssertSql(
            """
SELECT [c].[Country], [c].[City], COUNT(*) AS [Count]
FROM [Customers] AS [c]
GROUP BY [c].[Country], [c].[City]
HAVING COUNT(*) > 1
""");
    }

    public override async Task Union_of_projected_groupings_with_labels(bool async)
    {
        await base.Union_of_projected_groupings_with_labels(async);

        AssertSql(
            """
SELECT [c0].[Level], [c0].[Count]
FROM (
    SELECT DISTINCT CASE
        WHEN GROUPING_ID([c].[Country], [c].[City]) = 1 THEN 1
        ELSE 2
    END AS [Level], COUNT(*) AS [Count]
    FROM [Customers] AS [c]
    GROUP BY GROUPING SETS (([c].[Country]), ([c].[City]))
) AS [c0]
""");
    }

    public override async Task Concat_of_projected_groupings_with_string_aggregate(bool async)
    {
        await base.Concat_of_projected_groupings_with_string_aggregate(async);

        AssertSql(
            """
SELECT [c].[Country], NULL AS [City], COALESCE(STRING_AGG([c].[CustomerID], N','), N'') AS [Ids]
FROM [Customers] AS [c]
GROUP BY [c].[Country]
UNION ALL
SELECT NULL AS [Country], [c0].[City], COALESCE(STRING_AGG([c0].[CustomerID], N','), N'') AS [Ids]
FROM [Customers] AS [c0]
GROUP BY [c0].[City]
""");
    }

    public override async Task Concat_of_projected_groupings_with_different_aggregate_arguments(bool async)
    {
        await base.Concat_of_projected_groupings_with_different_aggregate_arguments(async);

        AssertSql(
            """
SELECT [c].[Country], NULL AS [City], COALESCE(STRING_AGG([c].[CustomerID], N','), N'') AS [Ids]
FROM [Customers] AS [c]
GROUP BY [c].[Country]
UNION ALL
SELECT NULL AS [Country], [c0].[City], COALESCE(STRING_AGG([c0].[CustomerID], N';'), N'') AS [Ids]
FROM [Customers] AS [c0]
GROUP BY [c0].[City]
""");
    }

    public override async Task Concat_of_projected_groupings_over_volatile_source(bool async)
    {
        await base.Concat_of_projected_groupings_over_volatile_source(async);

        AssertSql(
            """
SELECT [o].[CustomerID], NULL AS [OrderDate], COUNT(*) AS [Count]
FROM [Orders] AS [o]
WHERE RAND() >= 0.0E0
GROUP BY [o].[CustomerID]
UNION ALL
SELECT NULL AS [CustomerID], [o0].[OrderDate], COUNT(*) AS [Count]
FROM [Orders] AS [o0]
WHERE RAND() >= 0.0E0
GROUP BY [o0].[OrderDate]
""");
    }

    public override async Task Rollup_over_inline_levels_over_volatile_source_is_not_translated(bool async)
    {
        await base.Rollup_over_inline_levels_over_volatile_source_is_not_translated(async);

        AssertSql();
    }

    public override async Task Cube_over_nested_groupings_over_volatile_source_is_not_translated(bool async)
    {
        await base.Cube_over_nested_groupings_over_volatile_source_is_not_translated(async);

        AssertSql();
    }

    public override async Task Concat_of_CountBy_with_different_keys(bool async)
    {
        await base.Concat_of_CountBy_with_different_keys(async);

        AssertSql(
            """
SELECT CASE
    WHEN GROUPING_ID([c].[Country], [c].[City]) = 1 THEN [c].[Country]
    ELSE [c].[City]
END AS [Key], COUNT(*) AS [Value]
FROM [Customers] AS [c]
GROUP BY GROUPING SETS (([c].[Country]), ([c].[City]))
""");
    }

    public override async Task CountBy_over_inline_levels(bool async)
    {
        await base.CountBy_over_inline_levels(async);

        AssertSql(
            """
SELECT CASE
    WHEN GROUPING_ID([c].[Country]) = 1 THEN 0
    ELSE 1
END AS [Depth], [c].[Country], COUNT(*) AS [Value]
FROM [Customers] AS [c]
GROUP BY GROUPING SETS ((), ([c].[Country]))
""");
    }

    private void AssertSql(params string[] expected)
        => Fixture.TestSqlLoggerFactory.AssertBaseline(expected);

    protected override void ClearLog()
        => Fixture.TestSqlLoggerFactory.Clear();
}
