// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Sqlite.Internal;
using Microsoft.EntityFrameworkCore.TestModels.Northwind;

namespace Microsoft.EntityFrameworkCore.Query;

public class NorthwindGroupByQuerySqliteTest : NorthwindGroupByQueryRelationalTestBase<NorthwindQuerySqliteFixture<NoopModelCustomizer>>
{
    public NorthwindGroupByQuerySqliteTest(NorthwindQuerySqliteFixture<NoopModelCustomizer> fixture, ITestOutputHelper testOutputHelper)
        : base(fixture)
    {
        Fixture.TestSqlLoggerFactory.Clear();
        Fixture.TestSqlLoggerFactory.SetTestOutputHelper(testOutputHelper);
    }
    
    public override async Task SelectMany_DefaultIfEmpty_over_GroupBy(bool async)
    {
        await base.SelectMany_DefaultIfEmpty_over_GroupBy(async);

        AssertSql(
            """
SELECT "p"."ProductID", "o0"."Key", COALESCE("o0"."Sum", 0) AS "Sum"
FROM "Products" AS "p"
LEFT JOIN (
    SELECT "o"."ProductID" AS "Key", COALESCE(SUM("o"."Quantity"), 0) AS "Sum", "o"."ProductID"
    FROM "Order Details" AS "o"
    WHERE "o"."ProductID" < 10
    GROUP BY "o"."ProductID"
) AS "o0" ON "p"."ProductID" = "o0"."ProductID"
""");
    }

    public override async Task SelectMany_DefaultIfEmpty_over_Distinct(bool async)
    {
        await base.SelectMany_DefaultIfEmpty_over_Distinct(async);

        AssertSql(
            """
SELECT "p"."ProductID", "o0"."Key", COALESCE("o0"."Quantity", 0) AS "Quantity"
FROM "Products" AS "p"
LEFT JOIN (
    SELECT DISTINCT "o"."ProductID" AS "Key", "o"."Quantity", 1 AS "marker", "o"."ProductID"
    FROM "Order Details" AS "o"
    WHERE "o"."ProductID" < 10
) AS "o0" ON "p"."ProductID" = "o0"."ProductID"
""");
    }
    
    // SQL Server rejects a GROUP BY made only of outer references (error 164); SQLite accepts it. The inner query's GROUP BY is then
    // the outer one's, and g.Count() must still count the outer group's orders rather than the inner group's employees.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task GroupBy_aggregate_over_outer_grouping_in_inner_query_grouped_by_outer_key(bool async)
    {
        await AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID)
                .Select(g => new
                {
                    g.Key,
                    A = ss.Set<Employee>().GroupBy(e => g.Key).Select(g2 => new[] { g.Count(), 0 }.Contains(2)).FirstOrDefault()
                }),
            elementSorter: e => e.Key);

        AssertSql(
            """
SELECT "o"."CustomerID" AS "Key", COALESCE((
    SELECT 2 IN (0) OR CASE
        WHEN 2 = (
            SELECT COUNT(*)
            FROM "Orders" AS "o0"
            WHERE "o"."CustomerID" = "o0"."CustomerID" OR ("o"."CustomerID" IS NULL AND "o0"."CustomerID" IS NULL)) THEN 1
        ELSE 0
    END
    FROM "Employees" AS "e"
    GROUP BY "o"."CustomerID"
    LIMIT 1), 0) AS "A"
FROM "Orders" AS "o"
GROUP BY "o"."CustomerID"
""");
    }

    // SQLite sums decimals with its own ef_sum aggregate, emitted as a plain function, so g.Count() inside its argument mustn't be
    // folded into a nested aggregate.
    public override async Task GroupBy_decimal_Sum_with_aggregate_over_grouping_in_inline_collection(bool async)
    {
        await base.GroupBy_decimal_Sum_with_aggregate_over_grouping_in_inline_collection(async);

        AssertSql(
            """
SELECT "o"."OrderID" AS "Key", COALESCE(ef_sum(CASE
    WHEN 2 IN ((
        SELECT COUNT(*)
        FROM "Order Details" AS "o0"
        WHERE "o"."OrderID" = "o0"."OrderID"), 0) THEN "o"."UnitPrice"
    ELSE '0.0'
END), '0.0') AS "S"
FROM "Order Details" AS "o"
GROUP BY "o"."OrderID"
""");
    }

    // SQLite translates Math.Max to its scalar max with several arguments, which g.Count() can be folded under.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task GroupBy_aggregate_under_Math_Max_as_element_of_inline_collection_Contains(bool async)
    {
        await AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID)
                .Select(g => new { g.Key, A = new[] { Math.Max(g.Count(), 2), 0 }.Contains(2) }),
            elementSorter: e => e.Key);

        AssertSql(
            """
SELECT "o"."CustomerID" AS "Key", 2 IN (max(COUNT(*), 2), 0) AS "A"
FROM "Orders" AS "o"
GROUP BY "o"."CustomerID"
""");
    }

    // GLOB is a provider expression rather than a function, and a string aggregate under it, which has no subquery to fall back to,
    // must still be folded in.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task GroupBy_string_aggregate_under_Glob_as_element_of_inline_collection_Contains_in_predicate(bool async)
    {
        await AssertQuery(
            async,
            ss => ss.Set<Customer>().GroupBy(c => c.City)
                .Where(g => new[] { EF.Functions.Glob(string.Join("|", g.Select(c => c.CustomerID)), "ALF*"), false }.Contains(true))
                .Select(g => g.Key),
            ss => ss.Set<Customer>().GroupBy(c => c.City)
                .Where(g => string.Join("|", g.Select(c => c.CustomerID)).StartsWith("ALF", StringComparison.Ordinal))
                .Select(g => g.Key));

        AssertSql(
            """
SELECT "c"."City"
FROM "Customers" AS "c"
GROUP BY "c"."City"
HAVING 1 IN (COALESCE(group_concat("c"."CustomerID", '|'), '') GLOB 'ALF*', 0)
""");
    }

    // SQLite compares decimals with its own ef_compare function, which a decimal Sum can be folded under.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task GroupBy_decimal_Sum_compared_as_element_of_inline_collection_Contains(bool async)
    {
        await AssertQuery(
            async,
            ss => ss.Set<OrderDetail>().GroupBy(od => od.OrderID)
                .Select(g => new { g.Key, A = new[] { g.Sum(od => od.UnitPrice) > 100m, false }.Contains(true) }),
            elementSorter: e => e.Key);

        AssertSql(
            """
SELECT "o"."OrderID" AS "Key", 1 IN (ef_compare(COALESCE(ef_sum("o"."UnitPrice"), '0.0'), '100.0') > 0, 0) AS "A"
FROM "Order Details" AS "o"
GROUP BY "o"."OrderID"
""");
    }

    public override async Task GroupBy_aggregate_under_date_part_as_element_of_inline_collection_Contains(bool async)
    {
        await base.GroupBy_aggregate_under_date_part_as_element_of_inline_collection_Contains(async);

        AssertSql(
            """
SELECT "o"."CustomerID" AS "Key", 1998 IN (0) OR (1998 = CAST(strftime('%Y', MAX("o"."OrderDate")) AS INTEGER) AND MAX("o"."OrderDate") IS NOT NULL) AS "A"
FROM "Orders" AS "o"
GROUP BY "o"."CustomerID"
""");
    }

    public override async Task GroupBy_aggregate_under_date_add_as_element_of_inline_collection_Contains(bool async)
    {
        await base.GroupBy_aggregate_under_date_add_as_element_of_inline_collection_Contains(async);

        AssertSql(
            """
SELECT "o"."CustomerID" AS "Key", '1998-05-07 00:00:00' IN ('0001-01-01 00:00:00') OR ('1998-05-07 00:00:00' = rtrim(rtrim(strftime('%Y-%m-%d %H:%M:%f', MAX("o"."OrderDate"), CAST(1.0 AS TEXT) || ' days'), '0'), '.') AND MAX("o"."OrderDate") IS NOT NULL) AS "A"
FROM "Orders" AS "o"
GROUP BY "o"."CustomerID"
""");
    }

    // With a single argument, SQLite's max is the aggregate, so g.Count() inside its argument mustn't be folded into it.
    public override async Task GroupBy_Max_with_aggregate_over_grouping_in_inline_collection(bool async)
    {
        await base.GroupBy_Max_with_aggregate_over_grouping_in_inline_collection(async);

        AssertSql(
            """
SELECT "o"."OrderID" AS "Key", MAX(CASE
    WHEN 2 IN ((
        SELECT COUNT(*)
        FROM "Order Details" AS "o0"
        WHERE "o"."OrderID" = "o0"."OrderID"), 0) THEN "o"."Quantity"
    ELSE 0
END) AS "M"
FROM "Order Details" AS "o"
GROUP BY "o"."OrderID"
""");
    }

    // SQLite evaluates random() per row, where SQL Server's RAND() is a runtime constant - so this is the provider that
    // can catch the grouping element's filter being emitted more than once. Every order has OrderID > 0, so All holds for
    // every group whichever rows the filter samples, which is what the expected query asserts directly; EF.Functions.Random
    // has no client translation, so the two queries cannot be the same one.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task GroupBy_All_over_volatile_filtered_grouping_element(bool async)
    {
        await AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.CustomerID)
                .Select(g => new { g.Key, All = g.Where(o => EF.Functions.Random() > 0.5).All(o => o.OrderID > 0) }),
            ss => ss.Set<Order>()
                .GroupBy(o => o.CustomerID)
                .Select(g => new { g.Key, All = true }),
            elementSorter: e => e.Key);

        AssertSql(
            """
SELECT "o"."CustomerID" AS "Key", COUNT(CASE
    WHEN abs(random() / 9.2233720368547799E+18) > 0.5 THEN CASE
        WHEN "o"."OrderID" > 0 THEN NULL
        ELSE 1
    END
END) = 0 AS "All"
FROM "Orders" AS "o"
GROUP BY "o"."CustomerID"
""");
    }

    public override Task Select_uncorrelated_collection_with_groupby_multiple_collections_work(bool async)
        => AssertApplyNotSupported(() => base.Select_uncorrelated_collection_with_groupby_multiple_collections_work(async));

    public override Task Select_uncorrelated_collection_with_groupby_works(bool async)
        => AssertApplyNotSupported(() => base.Select_uncorrelated_collection_with_groupby_multiple_collections_work(async));

    public override Task Select_uncorrelated_collection_with_groupby_when_outer_is_distinct(bool async)
        => AssertApplyNotSupported(() => base.Select_uncorrelated_collection_with_groupby_works(async));

    public override Task SelectMany_correlated_GroupBy_Select_First_ordered(bool async)
        => AssertApplyNotSupported(() => base.SelectMany_correlated_GroupBy_Select_First_ordered(async));

    // The FirstOrDefault() subquery is lowered to a join, so the COUNT subquery no longer reads the outer MAX() two levels down,
    // which SQLite doesn't allow.
    public override async Task GroupBy_aggregate_through_navigation_in_subquery_then_navigation_on_result(bool async)
    {
        await base.GroupBy_aggregate_through_navigation_in_subquery_then_navigation_on_result(async);

        AssertSql(
            """
SELECT (
    SELECT COUNT(*)
    FROM "Orders" AS "o0"
    WHERE "c2"."CustomerID" IS NOT NULL AND "c2"."CustomerID" = "o0"."CustomerID")
FROM (
    SELECT "c"."City", MAX("c"."CompanyName") AS "c"
    FROM "Orders" AS "o"
    LEFT JOIN "Customers" AS "c" ON "o"."CustomerID" = "c"."CustomerID"
    GROUP BY "c"."City"
) AS "s"
LEFT JOIN (
    SELECT "c1"."CustomerID", "c1"."City", "c1"."CompanyName"
    FROM (
        SELECT "c0"."CustomerID", "c0"."City", "c0"."CompanyName", ROW_NUMBER() OVER(PARTITION BY "c0"."City", "c0"."CompanyName" ORDER BY "c0"."CustomerID") AS "row"
        FROM "Customers" AS "c0"
    ) AS "c1"
    WHERE "c1"."row" <= 1
) AS "c2" ON ("s"."City" = "c2"."City" OR ("s"."City" IS NULL AND "c2"."City" IS NULL)) AND "s"."c" = "c2"."CompanyName"
""");
    }

    public override Task GroupBy_aggregate_through_navigation_capturing_subquery_projection_parameter(bool async)
        => AssertApplyNotSupported(
            () => base.GroupBy_aggregate_through_navigation_capturing_subquery_projection_parameter(async));

    public override async Task GroupBy_aggregate_over_collection_navigation_before_aggregate_through_navigation(bool async)
    {
        await base.GroupBy_aggregate_over_collection_navigation_before_aggregate_through_navigation(async);

        AssertSql(
            """
SELECT "o"."EmployeeID" AS "Key", COUNT(CASE
    WHEN EXISTS (
        SELECT 1
        FROM "Order Details" AS "o0"
        WHERE "o"."OrderID" = "o0"."OrderID" AND "o0"."Quantity" > 50) THEN 1
END) AS "WithLargeDetails", COUNT(CASE
    WHEN "c"."City" = 'London' THEN 1
END) AS "Londons"
FROM "Orders" AS "o"
LEFT JOIN "Customers" AS "c" ON "o"."CustomerID" = "c"."CustomerID"
GROUP BY "o"."EmployeeID"
""");
    }

    public override async Task GroupBy_aggregate_over_collection_through_navigation_before_aggregate_through_other_navigation(
        bool async)
    {
        await base.GroupBy_aggregate_over_collection_through_navigation_before_aggregate_through_other_navigation(async);

        AssertSql(
            """
SELECT "o"."ProductID" AS "Key", COUNT(CASE
    WHEN (
        SELECT COUNT(*)
        FROM "Order Details" AS "o1"
        WHERE "o0"."OrderID" = "o1"."OrderID") > 3 THEN 1
END) AS "LargeOrders", MAX("p"."UnitsInStock") AS "MaxStock"
FROM "Order Details" AS "o"
INNER JOIN "Orders" AS "o0" ON "o"."OrderID" = "o0"."OrderID"
INNER JOIN "Products" AS "p" ON "o"."ProductID" = "p"."ProductID"
GROUP BY "o"."ProductID"
""");
    }

    public override Task GroupBy_composite_key_member_in_projected_First_ordered(bool async)
        => AssertApplyNotSupported(() => base.GroupBy_composite_key_member_in_projected_First_ordered(async));

    public override Task AsEnumerable_in_subquery_for_GroupBy(bool async)
        => AssertApplyNotSupported(() => base.AsEnumerable_in_subquery_for_GroupBy(async));

    public override Task Complex_query_with_groupBy_in_subquery1(bool async)
        => AssertApplyNotSupported(() => base.Complex_query_with_groupBy_in_subquery1(async));

    public override Task Complex_query_with_groupBy_in_subquery2(bool async)
        => AssertApplyNotSupported(() => base.Complex_query_with_groupBy_in_subquery2(async));

    public override Task Complex_query_with_groupBy_in_subquery3(bool async)
        => AssertApplyNotSupported(() => base.Complex_query_with_groupBy_in_subquery3(async));

    public override Task Complex_query_with_groupBy_in_subquery4(bool async)
        => AssertApplyNotSupported(() => base.Complex_query_with_groupBy_in_subquery4(async));

    public override Task Select_nested_collection_with_groupby(bool async)
        => AssertApplyNotSupported(() => base.Select_nested_collection_with_groupby(async));

    public override Task Complex_query_with_group_by_in_subquery5(bool async)
        => AssertApplyNotSupported(() => base.Complex_query_with_group_by_in_subquery5(async));

    public override Task GroupBy_aggregate_from_multiple_query_in_same_projection(bool async)
        => AssertApplyNotSupported(() => base.GroupBy_aggregate_from_multiple_query_in_same_projection(async));

    public override Task Select_correlated_collection_after_GroupBy_aggregate_when_identifier_changes_to_complex(bool async)
        => AssertApplyNotSupported(()
            => base.Select_correlated_collection_after_GroupBy_aggregate_when_identifier_changes_to_complex(async));

    public override async Task Odata_groupby_empty_key(bool async)
    {
        await base.Odata_groupby_empty_key(async);

        AssertSql(
            """
SELECT 'TotalAmount' AS "Name", COALESCE(ef_sum(CAST("o0"."OrderID" AS TEXT)), '0.0') AS "Value"
FROM (
    SELECT "o"."OrderID", 1 AS "Key"
    FROM "Orders" AS "o"
) AS "o0"
GROUP BY "o0"."Key"
""");
    }

    public override async Task GroupBy_selecting_grouping_element_list_with_captured_instance(bool async)
    {
        Assert.Equal(
            CoreStrings.ClientProjectionCapturingConstantInTree(
                "Microsoft.EntityFrameworkCore.Query.NorthwindGroupByQuerySqliteTest"),
            (await Assert.ThrowsAsync<InvalidOperationException>(
                () => base.GroupBy_selecting_grouping_element_list_with_captured_instance(async))).Message);

        AssertSql();
    }

    public override async Task GroupBy_Property_Select_Distinct_Count_over_nullable_column(bool async)
    {
        await base.GroupBy_Property_Select_Distinct_Count_over_nullable_column(async);

        AssertSql(
            """
SELECT "c"."Country" AS "Key", COUNT(DISTINCT ("c"."Region")) + COUNT(DISTINCT (CASE
    WHEN "c"."Region" IS NULL THEN 1
    ELSE CAST(NULL AS INTEGER)
END)) AS "Count", COUNT(DISTINCT ("c"."Region")) + COUNT(DISTINCT (CASE
    WHEN "c"."Region" IS NULL THEN 1
    ELSE CAST(NULL AS INTEGER)
END)) AS "LongCount"
FROM "Customers" AS "c"
GROUP BY "c"."Country"
""");
    }

    public override async Task GroupBy_Property_Select_Distinct_Count_over_nullable_column_with_predicate(bool async)
    {
        await base.GroupBy_Property_Select_Distinct_Count_over_nullable_column_with_predicate(async);

        AssertSql(
            """
SELECT "c"."Country" AS "Key", COUNT(DISTINCT (NULLIF("c"."Region", 'WA'))) + COUNT(DISTINCT (CASE
    WHEN ("c"."Region" <> 'WA' OR "c"."Region" IS NULL) AND "c"."Region" IS NULL THEN 1
    ELSE CAST(NULL AS INTEGER)
END)) AS "Count", COUNT(DISTINCT (CASE
    WHEN "c"."City" <> 'London' OR "c"."City" IS NULL THEN "c"."Region"
END)) + COUNT(DISTINCT (CASE
    WHEN ("c"."City" <> 'London' OR "c"."City" IS NULL) AND "c"."Region" IS NULL THEN 1
    ELSE CAST(NULL AS INTEGER)
END)) AS "LongCount"
FROM "Customers" AS "c"
GROUP BY "c"."Country"
""");
    }

    public override async Task GroupBy_Property_Select_Distinct_Count_over_non_nullable_expression(bool async)
    {
        await base.GroupBy_Property_Select_Distinct_Count_over_non_nullable_expression(async);

        AssertSql(
            """
SELECT "c"."Country" AS "Key", COUNT(DISTINCT (COALESCE("c"."Region", 'unknown'))) AS "Coalesced", COUNT(DISTINCT (CASE
    WHEN "c"."Region" IS NULL THEN 'none'
    ELSE 'some'
END)) AS "Conditional", COUNT(DISTINCT (CASE
    WHEN "c"."City" <> 'London' OR "c"."City" IS NULL THEN "c"."Region"
END)) + COUNT(DISTINCT (CAST(NULL AS INTEGER))) AS "NotNullFiltered"
FROM "Customers" AS "c"
GROUP BY "c"."Country"
""");
    }

    public override async Task CountBy_property(bool async)
    {
        await base.CountBy_property(async);

        AssertSql(
            """
SELECT "o"."ProductID" AS "Key", COUNT(*) AS "Value"
FROM "Order Details" AS "o"
GROUP BY "o"."ProductID"
""");
    }

    public override async Task CountBy_after_Where(bool async)
    {
        await base.CountBy_after_Where(async);

        AssertSql(
            """
SELECT "o"."CustomerID" AS "Key", COUNT(*) AS "Value"
FROM "Orders" AS "o"
WHERE "o"."CustomerID" LIKE 'A%'
GROUP BY "o"."CustomerID"
""");
    }

    public override async Task CountBy_anonymous_type_key(bool async)
    {
        await base.CountBy_anonymous_type_key(async);

        AssertSql(
            """
SELECT "p"."SupplierID", "p"."Discontinued", COUNT(*) AS "Value"
FROM "Products" AS "p"
GROUP BY "p"."SupplierID", "p"."Discontinued"
""");
    }

    public override async Task CountBy_Where_on_count(bool async)
    {
        await base.CountBy_Where_on_count(async);

        AssertSql(
            """
SELECT "o"."ProductID" AS "Key", COUNT(*) AS "Value"
FROM "Order Details" AS "o"
GROUP BY "o"."ProductID"
HAVING COUNT(*) > 40
""");
    }

    public override async Task CountBy_OrderByDescending_count_Take(bool async)
    {
        await base.CountBy_OrderByDescending_count_Take(async);

        AssertSql(
            """
@p='5'

SELECT "o"."ProductID" AS "Key", COUNT(*) AS "Value"
FROM "Order Details" AS "o"
GROUP BY "o"."ProductID"
ORDER BY COUNT(*) DESC, "o"."ProductID"
LIMIT max(@p, 0)
""");
    }

    public override async Task CountBy_Select_key(bool async)
    {
        await base.CountBy_Select_key(async);

        AssertSql(
            """
SELECT "o"."ProductID"
FROM "Order Details" AS "o"
GROUP BY "o"."ProductID"
""");
    }

    public override Task CountBy_over_navigation_in_projection(bool async)
        => AssertApplyNotSupported(() => base.CountBy_over_navigation_in_projection(async));

    public override async Task CountBy_with_comparer(bool async)
    {
        await base.CountBy_with_comparer(async);

        AssertSql();
    }

    private void AssertSql(params string[] expected)
        => Fixture.TestSqlLoggerFactory.AssertBaseline(expected);

    private static async Task AssertApplyNotSupported(Func<Task> query)
        => Assert.Equal(
            SqliteStrings.ApplyNotSupported,
            (await Assert.ThrowsAsync<InvalidOperationException>(query))
            .Message);
}
