// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Sqlite.Internal;
using Microsoft.EntityFrameworkCore.TestModels.Northwind;

namespace Microsoft.EntityFrameworkCore.Query;

public class NorthwindSelectQuerySqliteTest : NorthwindSelectQueryRelationalTestBase<NorthwindQuerySqliteFixture<NoopModelCustomizer>>
{
    public NorthwindSelectQuerySqliteTest(NorthwindQuerySqliteFixture<NoopModelCustomizer> fixture, ITestOutputHelper testOutputHelper)
        : base(fixture)
    {
        Fixture.TestSqlLoggerFactory.Clear();
        Fixture.TestSqlLoggerFactory.SetTestOutputHelper(testOutputHelper);
    }

    public override async Task Select_datetime_year_component(bool async)
    {
        await base.Select_datetime_year_component(async);

        AssertSql(
            """
SELECT CAST(strftime('%Y', "o"."OrderDate") AS INTEGER)
FROM "Orders" AS "o"
""");
    }

    public override async Task Take_with_negative_count_returns_empty(bool async)
    {
        await base.Take_with_negative_count_returns_empty(async);

        AssertSql(
            """
@p1='-1'
@p='1'

SELECT "c"."CustomerID"
FROM "Customers" AS "c"
ORDER BY "c"."CustomerID"
LIMIT max(@p1, 0) OFFSET @p
""");
    }

    public override async Task Take_with_negative_constant_count_returns_empty(bool async)
    {
        await base.Take_with_negative_constant_count_returns_empty(async);

        AssertSql(
            """
SELECT "c"."CustomerID"
FROM "Customers" AS "c"
ORDER BY "c"."CustomerID"
LIMIT 0
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Select_datetime_year_component_composed(bool async)
    {
        await AssertQueryScalar(
            async,
            ss => ss.Set<Order>().Select(o => o.OrderDate!.Value.AddYears(1).Year));

        AssertSql(
            """
SELECT CAST(strftime('%Y', "o"."OrderDate", CAST(1 AS TEXT) || ' years', 'floor') AS INTEGER)
FROM "Orders" AS "o"
""");
    }

    public override async Task Select_datetime_month_component(bool async)
    {
        await base.Select_datetime_month_component(async);

        AssertSql(
            """
SELECT CAST(strftime('%m', "o"."OrderDate") AS INTEGER)
FROM "Orders" AS "o"
""");
    }

    public override async Task Select_datetime_day_of_year_component(bool async)
    {
        await base.Select_datetime_day_of_year_component(async);

        AssertSql(
            """
SELECT CAST(strftime('%j', "o"."OrderDate") AS INTEGER)
FROM "Orders" AS "o"
""");
    }

    public override async Task Select_datetime_day_component(bool async)
    {
        await base.Select_datetime_day_component(async);

        AssertSql(
            """
SELECT CAST(strftime('%d', "o"."OrderDate") AS INTEGER)
FROM "Orders" AS "o"
""");
    }

    public override async Task Select_datetime_hour_component(bool async)
    {
        await base.Select_datetime_hour_component(async);

        AssertSql(
            """
SELECT CAST(strftime('%H', "o"."OrderDate") AS INTEGER)
FROM "Orders" AS "o"
""");
    }

    public override async Task Select_datetime_minute_component(bool async)
    {
        await base.Select_datetime_minute_component(async);

        AssertSql(
            """
SELECT CAST(strftime('%M', "o"."OrderDate") AS INTEGER)
FROM "Orders" AS "o"
""");
    }

    public override async Task Select_datetime_second_component(bool async)
    {
        await base.Select_datetime_second_component(async);

        AssertSql(
            """
SELECT CAST(strftime('%S', "o"."OrderDate") AS INTEGER)
FROM "Orders" AS "o"
""");
    }

    public override async Task Select_datetime_millisecond_component(bool async)
    {
        await base.Select_datetime_millisecond_component(async);

        AssertSql(
            """
SELECT CAST(substr(strftime('%f', "o"."OrderDate"), 4) AS INTEGER)
FROM "Orders" AS "o"
""");
    }

    public override async Task Select_datetime_DayOfWeek_component(bool async)
    {
        await base.Select_datetime_DayOfWeek_component(async);

        AssertSql(
            """
SELECT CAST(strftime('%w', "o"."OrderDate") AS INTEGER)
FROM "Orders" AS "o"
""");
    }

    public override async Task Select_datetime_Ticks_component(bool async)
    {
        await base.Select_datetime_Ticks_component(async);

        AssertSql(
            """
SELECT CAST((julianday("o"."OrderDate") - 1721425.5) * 864000000000.0 AS INTEGER)
FROM "Orders" AS "o"
""");
    }

    public override async Task Select_datetime_TimeOfDay_component(bool async)
    {
        await base.Select_datetime_TimeOfDay_component(async);

        AssertSql(
            """
SELECT rtrim(rtrim(strftime('%H:%M:%f', "o"."OrderDate"), '0'), '.')
FROM "Orders" AS "o"
""");
    }

    public override async Task
        SelectMany_with_collection_being_correlated_subquery_which_references_non_mapped_properties_from_inner_and_outer_entity(
            bool async)
    {
        await AssertUnableToTranslateEFProperty(() => base
            .SelectMany_with_collection_being_correlated_subquery_which_references_non_mapped_properties_from_inner_and_outer_entity(
                async));

        AssertSql();
    }

    public override async Task SelectMany_correlated_with_outer_1(bool async)
        => Assert.Equal(
            SqliteStrings.ApplyNotSupported,
            (await Assert.ThrowsAsync<InvalidOperationException>(() => base.SelectMany_correlated_with_outer_1(async))).Message);

    public override async Task SelectMany_over_inline_array_projecting_range_variable_and_outer(bool async)
        => Assert.Equal(
            SqliteStrings.ApplyNotSupported,
            (await Assert.ThrowsAsync<InvalidOperationException>(()
                => base.SelectMany_over_inline_array_projecting_range_variable_and_outer(async))).Message);

    public override async Task SelectMany_correlated_with_outer_2(bool async)
        => Assert.Equal(
            SqliteStrings.ApplyNotSupported,
            (await Assert.ThrowsAsync<InvalidOperationException>(() => base.SelectMany_correlated_with_outer_2(async))).Message);

    public override async Task SelectMany_correlated_with_outer_3(bool async)
        => Assert.Equal(
            SqliteStrings.ApplyNotSupported,
            (await Assert.ThrowsAsync<InvalidOperationException>(() => base.SelectMany_correlated_with_outer_3(async))).Message);

    public override async Task SelectMany_correlated_with_outer_4(bool async)
        => Assert.Equal(
            SqliteStrings.ApplyNotSupported,
            (await Assert.ThrowsAsync<InvalidOperationException>(() => base.SelectMany_correlated_with_outer_4(async))).Message);

    public override async Task SelectMany_correlated_with_outer_5(bool async)
        => Assert.Equal(
            SqliteStrings.ApplyNotSupported,
            (await Assert.ThrowsAsync<InvalidOperationException>(() => base.SelectMany_correlated_with_outer_5(async))).Message);

    public override async Task SelectMany_correlated_with_outer_6(bool async)
        => Assert.Equal(
            SqliteStrings.ApplyNotSupported,
            (await Assert.ThrowsAsync<InvalidOperationException>(() => base.SelectMany_correlated_with_outer_6(async))).Message);

    public override async Task SelectMany_correlated_with_outer_7(bool async)
        => Assert.Equal(
            SqliteStrings.ApplyNotSupported,
            (await Assert.ThrowsAsync<InvalidOperationException>(() => base.SelectMany_correlated_with_outer_7(async))).Message);

    public override async Task SelectMany_with_multiple_Take(bool async)
    {
        await base.SelectMany_with_multiple_Take(async);

        AssertSql(
            """
SELECT "o1"."OrderID", "o1"."CustomerID", "o1"."EmployeeID", "o1"."OrderDate"
FROM "Customers" AS "c"
INNER JOIN (
    SELECT "o0"."OrderID", "o0"."CustomerID", "o0"."EmployeeID", "o0"."OrderDate"
    FROM (
        SELECT "o"."OrderID", "o"."CustomerID", "o"."EmployeeID", "o"."OrderDate", ROW_NUMBER() OVER(PARTITION BY "o"."CustomerID" ORDER BY "o"."OrderID") AS "row"
        FROM "Orders" AS "o"
    ) AS "o0"
    WHERE "o0"."row" <= 3
) AS "o1" ON "c"."CustomerID" = "o1"."CustomerID"
""");
    }

    public override async Task Select_with_multiple_Take(bool async)
    {
        await base.Select_with_multiple_Take(async);

        AssertSql(
            """
@p='5'
@p1='3'

SELECT "c"."CustomerID", "c"."Address", "c"."City", "c"."CompanyName", "c"."ContactName", "c"."ContactTitle", "c"."Country", "c"."Fax", "c"."Phone", "c"."PostalCode", "c"."Region"
FROM "Customers" AS "c"
ORDER BY "c"."CustomerID"
LIMIT max(min(@p, @p1), 0)
""");
    }

    public override async Task SelectMany_whose_selector_references_outer_source(bool async)
        => Assert.Equal(
            SqliteStrings.ApplyNotSupported,
            (await Assert.ThrowsAsync<InvalidOperationException>(() => base.SelectMany_whose_selector_references_outer_source(async)))
            .Message);

    public override async Task Projecting_after_navigation_and_distinct(bool async)
        => Assert.Equal(
            SqliteStrings.ApplyNotSupported,
            (await Assert.ThrowsAsync<InvalidOperationException>(() => base.Projecting_after_navigation_and_distinct(async))).Message);

    public override async Task Select_nested_collection_deep(bool async)
        => Assert.Equal(
            SqliteStrings.ApplyNotSupported,
            (await Assert.ThrowsAsync<InvalidOperationException>(() => base.Select_nested_collection_deep(async))).Message);

    public override async Task Correlated_collection_after_groupby_with_complex_projection_containing_original_identifier(bool async)
        => Assert.Equal(
            SqliteStrings.ApplyNotSupported,
            (await Assert.ThrowsAsync<InvalidOperationException>(()
                => base.Correlated_collection_after_groupby_with_complex_projection_containing_original_identifier(async))).Message);

    public override async Task Correlated_collection_after_distinct_not_containing_original_identifier(bool async)
        => Assert.Equal(
            SqliteStrings.ApplyNotSupported,
            (await Assert.ThrowsAsync<InvalidOperationException>(()
                => base.Correlated_collection_after_distinct_not_containing_original_identifier(async))).Message);

    public override async Task Correlated_collection_after_distinct_with_complex_projection_not_containing_original_identifier(bool async)
        => Assert.Equal(
            RelationalStrings.InsufficientInformationToIdentifyElementOfCollectionJoin,
            (await Assert.ThrowsAsync<InvalidOperationException>(()
                => base.Correlated_collection_after_distinct_with_complex_projection_not_containing_original_identifier(async)))
            .Message);

    public override async Task Correlated_collection_after_distinct_with_complex_projection_containing_original_identifier(bool async)
        => Assert.Equal(
            SqliteStrings.ApplyNotSupported,
            (await Assert.ThrowsAsync<InvalidOperationException>(()
                => base.Correlated_collection_after_distinct_with_complex_projection_containing_original_identifier(async)))
            .Message);

    public override async Task Select_nested_collection_deep_distinct_no_identifiers(bool async)
        => Assert.Equal(
            SqliteStrings.ApplyNotSupported,
            (await Assert.ThrowsAsync<InvalidOperationException>(() => base.Select_nested_collection_deep_distinct_no_identifiers(async)))
            .Message);

    public override async Task Reverse_in_projection_subquery(bool async)
        => Assert.Equal(
            SqliteStrings.ApplyNotSupported,
            (await Assert.ThrowsAsync<InvalidOperationException>(() => base.Reverse_in_projection_subquery(async))).Message);

    public override async Task Reverse_in_projection_subquery_single_result(bool async)
        => Assert.Equal(
            SqliteStrings.ApplyNotSupported,
            (await Assert.ThrowsAsync<InvalidOperationException>(() => base.Reverse_in_projection_subquery_single_result(async))).Message);

    public override async Task Reverse_in_SelectMany_with_Take(bool async)
        => Assert.Equal(
            SqliteStrings.ApplyNotSupported,
            (await Assert.ThrowsAsync<InvalidOperationException>(() => base.Reverse_in_SelectMany_with_Take(async))).Message);

    public override async Task TakeLast_in_collection_projection(bool async)
        => Assert.Equal(
            SqliteStrings.ApplyNotSupported,
            (await Assert.ThrowsAsync<InvalidOperationException>(() => base.TakeLast_in_collection_projection(async))).Message);

    public override Task Member_binding_after_ctor_arguments_fails_with_client_eval(bool async)
        => AssertTranslationFailed(() => base.Member_binding_after_ctor_arguments_fails_with_client_eval(async));

    public override async Task SelectMany_with_collection_being_correlated_subquery_which_references_inner_and_outer_entity(bool async)
        => Assert.Equal(
            SqliteStrings.ApplyNotSupported,
            (await Assert.ThrowsAsync<InvalidOperationException>(()
                => base.SelectMany_with_collection_being_correlated_subquery_which_references_inner_and_outer_entity(async))).Message);

    public override async Task Collection_projection_selecting_outer_element_followed_by_take(bool async)
        => Assert.Equal(
            SqliteStrings.ApplyNotSupported,
            (await Assert.ThrowsAsync<InvalidOperationException>(()
                => base.Collection_projection_selecting_outer_element_followed_by_take(async))).Message);

    public override async Task Take_on_top_level_and_on_collection_projection_with_outer_apply(bool async)
        => Assert.Equal(
            SqliteStrings.ApplyNotSupported,
            (await Assert.ThrowsAsync<InvalidOperationException>(()
                => base.Take_on_top_level_and_on_collection_projection_with_outer_apply(async))).Message);

    public override async Task Take_on_correlated_collection_in_first(bool async)
        => Assert.Equal(
            SqliteStrings.ApplyNotSupported,
            (await Assert.ThrowsAsync<InvalidOperationException>(() => base.Take_on_correlated_collection_in_first(async))).Message);

    public override async Task Correlated_collection_after_groupby_with_complex_projection_not_containing_original_identifier(bool async)
        => Assert.Equal(
            SqliteStrings.ApplyNotSupported,
            (await Assert.ThrowsAsync<InvalidOperationException>(()
                => base.Correlated_collection_after_groupby_with_complex_projection_not_containing_original_identifier(async))).Message);

    public override async Task Set_operation_in_pending_collection(bool async)
        => Assert.Equal(
            SqliteStrings.ApplyNotSupported,
            (await Assert.ThrowsAsync<InvalidOperationException>(() => base.Set_operation_in_pending_collection(async))).Message);

    public override async Task Select_Collection_First_Collection_Select(bool async)
        => Assert.Equal(
            SqliteStrings.ApplyNotSupported,
            (await Assert.ThrowsAsync<InvalidOperationException>(() => base.Select_Collection_First_Collection_Select(async))).Message);

    public override async Task Select_Collection_Select_First_Select_Select(bool async)
    {
        await base.Select_Collection_Select_First_Select_Select(async);

        AssertSql(
            """
SELECT "c"."CustomerID", "o2"."ProductID", "o2"."OrderID", "o4"."c"
FROM "Customers" AS "c"
LEFT JOIN (
    SELECT "o3"."c", "o3"."OrderID", "o3"."CustomerID"
    FROM (
        SELECT 1 AS "c", "o1"."OrderID", "o1"."CustomerID", ROW_NUMBER() OVER(PARTITION BY "o1"."CustomerID" ORDER BY "o1"."OrderID") AS "row"
        FROM "Orders" AS "o1"
    ) AS "o3"
    WHERE "o3"."row" <= 1
) AS "o4" ON "c"."CustomerID" = "o4"."CustomerID"
LEFT JOIN "Order Details" AS "o2" ON "o4"."OrderID" = "o2"."OrderID"
WHERE EXISTS (
    SELECT 1
    FROM "Orders" AS "o"
    WHERE "c"."CustomerID" = "o"."CustomerID" AND EXISTS (
        SELECT 1
        FROM "Order Details" AS "o0"
        WHERE "o"."OrderID" = "o0"."OrderID"))
ORDER BY "c"."CustomerID", "o2"."OrderID", "o2"."ProductID"
""");
    }

    public override async Task Select_Collection_Select_Last_Select_Select(bool async)
    {
        await base.Select_Collection_Select_Last_Select_Select(async);

        AssertSql(
            """
SELECT "c"."CustomerID", "o2"."ProductID", "o2"."OrderID", "o4"."c"
FROM "Customers" AS "c"
LEFT JOIN (
    SELECT "o3"."c", "o3"."OrderID", "o3"."CustomerID"
    FROM (
        SELECT 1 AS "c", "o1"."OrderID", "o1"."CustomerID", ROW_NUMBER() OVER(PARTITION BY "o1"."CustomerID" ORDER BY "o1"."OrderID" DESC) AS "row"
        FROM "Orders" AS "o1"
    ) AS "o3"
    WHERE "o3"."row" <= 1
) AS "o4" ON "c"."CustomerID" = "o4"."CustomerID"
LEFT JOIN "Order Details" AS "o2" ON "o4"."OrderID" = "o2"."OrderID"
WHERE EXISTS (
    SELECT 1
    FROM "Orders" AS "o"
    WHERE "c"."CustomerID" = "o"."CustomerID" AND EXISTS (
        SELECT 1
        FROM "Order Details" AS "o0"
        WHERE "o"."OrderID" = "o0"."OrderID"))
ORDER BY "c"."CustomerID", "o2"."OrderID", "o2"."ProductID"
""");
    }

    public override async Task Select_Collection_Select_Single_Select_Select(bool async)
    {
        await base.Select_Collection_Select_Single_Select_Select(async);

        AssertSql(
            """
SELECT "c"."CustomerID", "o2"."ProductID", "o2"."OrderID", "o4"."c"
FROM "Customers" AS "c"
LEFT JOIN (
    SELECT "o3"."c", "o3"."OrderID", "o3"."CustomerID"
    FROM (
        SELECT 1 AS "c", "o1"."OrderID", "o1"."CustomerID", ROW_NUMBER() OVER(PARTITION BY "o1"."CustomerID" ORDER BY "o1"."OrderID") AS "row"
        FROM "Orders" AS "o1"
    ) AS "o3"
    WHERE "o3"."row" <= 1
) AS "o4" ON "c"."CustomerID" = "o4"."CustomerID"
LEFT JOIN "Order Details" AS "o2" ON "o4"."OrderID" = "o2"."OrderID"
WHERE EXISTS (
    SELECT 1
    FROM "Orders" AS "o"
    WHERE "c"."CustomerID" = "o"."CustomerID" AND EXISTS (
        SELECT 1
        FROM "Order Details" AS "o0"
        WHERE "o"."OrderID" = "o0"."OrderID"))
ORDER BY "c"."CustomerID", "o2"."OrderID", "o2"."ProductID"
""");
    }

    public override async Task Select_Collection_Select_First_Select_Select_Expanding_Selector(bool async)
    {
        await base.Select_Collection_Select_First_Select_Select_Expanding_Selector(async);

        AssertSql(
            """
SELECT "c"."CustomerID", "s"."ProductName", "s"."OrderID", "s"."ProductID", "o4"."c"
FROM "Customers" AS "c"
LEFT JOIN (
    SELECT "o3"."c", "o3"."OrderID", "o3"."CustomerID"
    FROM (
        SELECT 1 AS "c", "o1"."OrderID", "o1"."CustomerID", ROW_NUMBER() OVER(PARTITION BY "o1"."CustomerID" ORDER BY "o1"."OrderID") AS "row"
        FROM "Orders" AS "o1"
    ) AS "o3"
    WHERE "o3"."row" <= 1
) AS "o4" ON "c"."CustomerID" = "o4"."CustomerID"
LEFT JOIN (
    SELECT "p"."ProductName", "o2"."OrderID", "o2"."ProductID"
    FROM "Order Details" AS "o2"
    INNER JOIN "Products" AS "p" ON "o2"."ProductID" = "p"."ProductID"
) AS "s" ON "o4"."OrderID" = "s"."OrderID"
WHERE EXISTS (
    SELECT 1
    FROM "Orders" AS "o"
    WHERE "c"."CustomerID" = "o"."CustomerID" AND EXISTS (
        SELECT 1
        FROM "Order Details" AS "o0"
        WHERE "o"."OrderID" = "o0"."OrderID"))
ORDER BY "c"."CustomerID", "s"."OrderID", "s"."ProductID"
""");
    }

    public override async Task Select_Collection_Select_First_Select_Select_Count(bool async)
    {
        await base.Select_Collection_Select_First_Select_Select_Count(async);

        AssertSql(
            """
SELECT (
    SELECT (
        SELECT COUNT(*)
        FROM "Order Details" AS "o2"
        WHERE "o1"."OrderID" = "o2"."OrderID")
    FROM "Orders" AS "o1"
    WHERE "c"."CustomerID" = "o1"."CustomerID"
    ORDER BY "o1"."OrderID"
    LIMIT 1)
FROM "Customers" AS "c"
WHERE EXISTS (
    SELECT 1
    FROM "Orders" AS "o"
    WHERE "c"."CustomerID" = "o"."CustomerID" AND EXISTS (
        SELECT 1
        FROM "Order Details" AS "o0"
        WHERE "o"."OrderID" = "o0"."OrderID"))
""");
    }

    public override async Task Select_Collection_Select_First_Select_Where_Count(bool async)
    {
        await base.Select_Collection_Select_First_Select_Where_Count(async);

        AssertSql(
            """
SELECT (
    SELECT (
        SELECT COUNT(*)
        FROM "Order Details" AS "o2"
        WHERE "o1"."OrderID" = "o2"."OrderID" AND "o2"."ProductID" > 10)
    FROM "Orders" AS "o1"
    WHERE "c"."CustomerID" = "o1"."CustomerID"
    ORDER BY "o1"."OrderID"
    LIMIT 1)
FROM "Customers" AS "c"
WHERE EXISTS (
    SELECT 1
    FROM "Orders" AS "o"
    WHERE "c"."CustomerID" = "o"."CustomerID" AND EXISTS (
        SELECT 1
        FROM "Order Details" AS "o0"
        WHERE "o"."OrderID" = "o0"."OrderID"))
""");
    }

    public override async Task Select_Collection_First_Select_Select(bool async)
    {
        await base.Select_Collection_First_Select_Select(async);

        AssertSql(
            """
SELECT "c"."CustomerID", "o2"."ProductID", "o2"."OrderID", "o4"."c"
FROM "Customers" AS "c"
LEFT JOIN (
    SELECT "o3"."c", "o3"."OrderID", "o3"."CustomerID"
    FROM (
        SELECT 1 AS "c", "o1"."OrderID", "o1"."CustomerID", ROW_NUMBER() OVER(PARTITION BY "o1"."CustomerID" ORDER BY "o1"."OrderID") AS "row"
        FROM "Orders" AS "o1"
    ) AS "o3"
    WHERE "o3"."row" <= 1
) AS "o4" ON "c"."CustomerID" = "o4"."CustomerID"
LEFT JOIN "Order Details" AS "o2" ON "o4"."OrderID" = "o2"."OrderID"
WHERE EXISTS (
    SELECT 1
    FROM "Orders" AS "o"
    WHERE "c"."CustomerID" = "o"."CustomerID" AND EXISTS (
        SELECT 1
        FROM "Order Details" AS "o0"
        WHERE "o"."OrderID" = "o0"."OrderID"))
ORDER BY "c"."CustomerID", "o2"."OrderID", "o2"."ProductID"
""");
    }

    public override async Task Select_Collection_Select_First_Select(bool async)
    {
        await base.Select_Collection_Select_First_Select(async);

        AssertSql(
            """
SELECT "c"."CustomerID", "o2"."ProductID", "o2"."OrderID", "o4"."c"
FROM "Customers" AS "c"
LEFT JOIN (
    SELECT "o3"."c", "o3"."OrderID", "o3"."CustomerID"
    FROM (
        SELECT 1 AS "c", "o1"."OrderID", "o1"."CustomerID", ROW_NUMBER() OVER(PARTITION BY "o1"."CustomerID" ORDER BY "o1"."OrderID") AS "row"
        FROM "Orders" AS "o1"
    ) AS "o3"
    WHERE "o3"."row" <= 1
) AS "o4" ON "c"."CustomerID" = "o4"."CustomerID"
LEFT JOIN "Order Details" AS "o2" ON "o4"."OrderID" = "o2"."OrderID"
WHERE EXISTS (
    SELECT 1
    FROM "Orders" AS "o"
    WHERE "c"."CustomerID" = "o"."CustomerID" AND EXISTS (
        SELECT 1
        FROM "Order Details" AS "o0"
        WHERE "o"."OrderID" = "o0"."OrderID"))
ORDER BY "c"."CustomerID", "o2"."OrderID", "o2"."ProductID"
""");
    }

    public override async Task Select_Collection_Select_First_Select_ToList(bool async)
    {
        await base.Select_Collection_Select_First_Select_ToList(async);

        AssertSql(
            """
SELECT "c"."CustomerID", "o2"."ProductID", "o2"."OrderID", "o4"."c"
FROM "Customers" AS "c"
LEFT JOIN (
    SELECT "o3"."c", "o3"."OrderID", "o3"."CustomerID"
    FROM (
        SELECT 1 AS "c", "o1"."OrderID", "o1"."CustomerID", ROW_NUMBER() OVER(PARTITION BY "o1"."CustomerID" ORDER BY "o1"."OrderID") AS "row"
        FROM "Orders" AS "o1"
    ) AS "o3"
    WHERE "o3"."row" <= 1
) AS "o4" ON "c"."CustomerID" = "o4"."CustomerID"
LEFT JOIN "Order Details" AS "o2" ON "o4"."OrderID" = "o2"."OrderID"
WHERE EXISTS (
    SELECT 1
    FROM "Orders" AS "o"
    WHERE "c"."CustomerID" = "o"."CustomerID" AND EXISTS (
        SELECT 1
        FROM "Order Details" AS "o0"
        WHERE "o"."OrderID" = "o0"."OrderID"))
ORDER BY "c"."CustomerID", "o2"."OrderID", "o2"."ProductID"
""");
    }

    public override async Task Select_Collection_Select_First_Select_ToArray(bool async)
    {
        await base.Select_Collection_Select_First_Select_ToArray(async);

        AssertSql(
            """
SELECT "c"."CustomerID", "o2"."ProductID", "o2"."OrderID", "o4"."c"
FROM "Customers" AS "c"
LEFT JOIN (
    SELECT "o3"."c", "o3"."OrderID", "o3"."CustomerID"
    FROM (
        SELECT 1 AS "c", "o1"."OrderID", "o1"."CustomerID", ROW_NUMBER() OVER(PARTITION BY "o1"."CustomerID" ORDER BY "o1"."OrderID") AS "row"
        FROM "Orders" AS "o1"
    ) AS "o3"
    WHERE "o3"."row" <= 1
) AS "o4" ON "c"."CustomerID" = "o4"."CustomerID"
LEFT JOIN "Order Details" AS "o2" ON "o4"."OrderID" = "o2"."OrderID"
WHERE EXISTS (
    SELECT 1
    FROM "Orders" AS "o"
    WHERE "c"."CustomerID" = "o"."CustomerID" AND EXISTS (
        SELECT 1
        FROM "Order Details" AS "o0"
        WHERE "o"."OrderID" = "o0"."OrderID"))
ORDER BY "c"."CustomerID", "o2"."OrderID", "o2"."ProductID"
""");
    }

    public override async Task Select_Collection_Select_First_Count(bool async)
    {
        await base.Select_Collection_Select_First_Count(async);

        AssertSql(
            """
SELECT (
    SELECT (
        SELECT COUNT(*)
        FROM "Order Details" AS "o2"
        WHERE "o1"."OrderID" = "o2"."OrderID")
    FROM "Orders" AS "o1"
    WHERE "c"."CustomerID" = "o1"."CustomerID"
    ORDER BY "o1"."OrderID"
    LIMIT 1)
FROM "Customers" AS "c"
WHERE EXISTS (
    SELECT 1
    FROM "Orders" AS "o"
    WHERE "c"."CustomerID" = "o"."CustomerID" AND EXISTS (
        SELECT 1
        FROM "Order Details" AS "o0"
        WHERE "o"."OrderID" = "o0"."OrderID"))
""");
    }

    public override async Task Select_Collection_Select_First_Where_Order(bool async)
    {
        await base.Select_Collection_Select_First_Where_Order(async);

        AssertSql(
            """
SELECT "c"."CustomerID", "o5"."OrderID", "o5"."ProductID", "o4"."c"
FROM "Customers" AS "c"
LEFT JOIN (
    SELECT "o3"."c", "o3"."OrderID", "o3"."CustomerID"
    FROM (
        SELECT 1 AS "c", "o1"."OrderID", "o1"."CustomerID", ROW_NUMBER() OVER(PARTITION BY "o1"."CustomerID" ORDER BY "o1"."OrderID") AS "row"
        FROM "Orders" AS "o1"
    ) AS "o3"
    WHERE "o3"."row" <= 1
) AS "o4" ON "c"."CustomerID" = "o4"."CustomerID"
LEFT JOIN (
    SELECT "o2"."OrderID", "o2"."ProductID"
    FROM "Order Details" AS "o2"
    WHERE "o2"."ProductID" > 10
) AS "o5" ON "o4"."OrderID" = "o5"."OrderID"
WHERE EXISTS (
    SELECT 1
    FROM "Orders" AS "o"
    WHERE "c"."CustomerID" = "o"."CustomerID" AND EXISTS (
        SELECT 1
        FROM "Order Details" AS "o0"
        WHERE "o"."OrderID" = "o0"."OrderID"))
ORDER BY "c"."CustomerID", "o5"."OrderID", "o5"."ProductID"
""");
    }

    private void AssertSql(params string[] expected)
        => Fixture.TestSqlLoggerFactory.AssertBaseline(expected);
}
