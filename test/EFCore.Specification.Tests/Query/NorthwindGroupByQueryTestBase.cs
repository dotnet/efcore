// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore.TestModels.Northwind;

namespace Microsoft.EntityFrameworkCore.Query;

public abstract class NorthwindGroupByQueryTestBase<TFixture>(TFixture fixture) : QueryTestBase<TFixture>(fixture)
    where TFixture : NorthwindQueryFixtureBase<NoopModelCustomizer>, new()
{
    protected NorthwindContext CreateContext()
        => Fixture.CreateContext();

    protected virtual void ClearLog()
    {
    }

    #region GroupByProperty

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_Select_Average(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID).Select(g => g.Average(o => o.OrderID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_Select_Average_with_group_enumerable_projected(bool async)
        // Select with aggregate after grouping. Issue #18923.
        => AssertTranslationFailed(() =>
            AssertQueryScalar(
                async,
                ss => ss.Set<Order>().Where(o => o.Customer!.City != "London")
                    .GroupBy(o => o.CustomerID, (k, es) => new { k, es })
                    .Select(g => g.es.Average(int (o) => o.OrderID))));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_Select_Count(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID).Select(g => g.Count()));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_Select_LongCount(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID).Select(g => g.LongCount()));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_Select_Count_with_nulls(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().GroupBy(o => o.City).Select(g => new { City = g.Key, Faxes = g.Select(g2 => g2.Fax).Count() }));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_Select_LongCount_with_nulls(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().GroupBy(o => o.City).Select(g => new { City = g.Key, Faxes = g.Select(g2 => g2.Fax).LongCount() }));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_Select_Max(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID).Select(g => g.Max(o => o.OrderID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_Select_MaxBy(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID).Select(g => g.MaxBy(o => o.OrderID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_Select_Min(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID).Select(g => g.Min(o => o.OrderID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_Select_MinBy(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID).Select(g => g.MinBy(o => o.OrderID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_Select_Sum(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(o => EF.Property<string>(o, "CustomerID")).Select(g => g.Sum(o => o.OrderID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_Select_Sum_Min_Max_Avg(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID).Select(g =>
                new
                {
                    Sum = g.Sum(o => o.OrderID),
                    Min = g.Min(o => o.OrderID),
                    Max = g.Max(o => o.OrderID),
                    Avg = g.Average(o => o.OrderID)
                }),
            e => (e.Min, e.Max));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_Select_Key_Average(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID).Select(g =>
                new { g.Key, Average = g.Average(o => o.OrderID) }),
            e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_Select_Key_Count(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => EF.Property<string>(o, "CustomerID")).Select(g =>
                new { g.Key, Count = g.Count() }),
            e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_Select_Key_LongCount(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID).Select(g =>
                new { g.Key, LongCount = g.LongCount() }),
            e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_Select_Key_Max(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID).Select(g =>
                new { g.Key, Max = g.Max(o => o.OrderID) }),
            e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_Select_Key_Min(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID).Select(g =>
                new { g.Key, Min = g.Min(o => o.OrderID) }),
            e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_Select_Key_Sum(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID).Select(g =>
                new { g.Key, Sum = g.Sum(o => o.OrderID) }),
            e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_Select_Key_Sum_Min_Max_Avg(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID).Select(g =>
                new
                {
                    g.Key,
                    Sum = g.Sum(o => o.OrderID),
                    Min = g.Min(o => o.OrderID),
                    Max = g.Max(o => o.OrderID),
                    Avg = g.Average(o => o.OrderID)
                }),
            e => e.Min + " " + e.Max);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_Select_Sum_Min_Key_Max_Avg(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => EF.Property<string>(o, "CustomerID")).Select(g =>
                new
                {
                    Sum = g.Sum(o => o.OrderID),
                    Min = g.Min(o => o.OrderID),
                    g.Key,
                    Max = g.Max(o => o.OrderID),
                    Avg = g.Average(o => o.OrderID)
                }),
            e => e.Min + " " + e.Max);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_Select_key_multiple_times_and_aggregate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID).Select(g =>
                new
                {
                    Key1 = g.Key,
                    Key2 = g.Key,
                    Sum = g.Sum(o => o.OrderID)
                }),
            e => e.Key1);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_Select_Key_with_constant(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => new { Name = "CustomerID", Value = o.CustomerID }).Select(g =>
                new { g.Key, Count = g.Count() }),
            e => e.Key.Value);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_projecting_conditional_expression(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.OrderDate).Select(g =>
                new { g.Key, SomeValue = g.Count() == 0 ? 1 : g.Sum(o => o.OrderID % 2 == 0 ? 1 : 0) / g.Count() }),
            e => (e.Key, e.SomeValue));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_projecting_conditional_expression_based_on_group_key(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.OrderDate).Select(g =>
                new { Key = g.Key == null ? "is null" : "is not null", Sum = g.Sum(o => o.OrderID) }),
            e => e.Sum);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_with_group_key_access_thru_navigation(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<OrderDetail>()
                .GroupBy(od => od.Order!.CustomerID)
                .Select(g => new { g.Key, Aggregate = g.Sum(od => od.OrderID) }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_with_group_key_access_thru_nested_navigation(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<OrderDetail>()
                .GroupBy(od => od.Order!.Customer!.Country)
                .Select(g => new { g.Key, Aggregate = g.Sum(od => od.OrderID) }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task GroupBy_with_grouping_key_using_Like(bool async)
    {
        using var context = CreateContext();

        var query = context.Set<Order>()
            .GroupBy(o => EF.Functions.Like(o.CustomerID, "A%"))
            .Select(g => new { g.Key, Count = g.Count() });

        var result = async
            ? await query.ToListAsync()
            : query.ToList();

        Assert.Equal(2, result.Count);
        Assert.Equal(800, result.Single(t => !t.Key).Count);
        Assert.Equal(30, result.Single(t => t.Key).Count);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_with_grouping_key_DateTime_Day(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.OrderDate!.Value.Day)
                .Select(g => new { g.Key, Count = g.Count() }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_with_cast_inside_grouping_aggregate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.CustomerID)
                .Select(g => new
                {
                    g.Key,
                    Count = g.Count(),
                    Sum = g.Sum(o => (long)o.OrderID)
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Group_by_with_arithmetic_operation_inside_aggregate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.CustomerID)
                .Select(g => new { g.Key, Sum = g.Sum(o => o.OrderID + o.CustomerID!.Length) }),
            elementSorter: e => e.Key,
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.Key, a.Key);
                Assert.Equal(e.Sum, a.Sum);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Group_by_with_projection_into_DTO(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.OrderID).Select(x => new LongIntDto { Id = x.Key, Count = x.Count() }),
            elementSorter: e => e.Id,
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.Id, a.Id);
                Assert.Equal(e.Count, a.Count);
            });

    private class LongIntDto
    {
        public long Id { get; set; }
        public int Count { get; set; }
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Where_select_function_groupby_followed_by_another_select_with_aggregates(bool async)
        => await AssertQuery(
            async,
            ss => ss.Set<Order>()
                .Where(o => o.CustomerID!.StartsWith("A"))
                .Select(o => new
                {
                    o.CustomerID,
                    Age = 2020 - o.OrderDate!.Value.Year,
                    o.OrderID
                })
                .GroupBy(x => x.CustomerID)
                .Select(x => new
                {
                    x.Key,
                    Sum1 = x.Sum(y => y.Age <= 30 ? y.OrderID : 0),
                    Sum2 = x.Sum(y => y.Age > 30 && y.Age <= 60 ? y.OrderID : 0)
                }));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Group_by_column_project_constant(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID).OrderBy(g => g.Key).Select(e => 42));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Key_plus_key_in_projection(bool async)
        => AssertQuery(
            async,
            ss => (from o in ss.Set<Order>()
                   join c in ss.Set<Customer>() on o.CustomerID equals c.CustomerID into grouping
                   from c in grouping.DefaultIfEmpty()
                   select o)
                .GroupBy(o => o.OrderID)
                .Select(g => new { Value = g.Key + g.Key, Average = g.Average(o => o.OrderID) }));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_with_aggregate_through_navigation_property(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(c => c.EmployeeID).Select(g => new { max = g.Max(i => i.Customer!.Region) }),
            elementSorter: e => e.max);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_multiple_aggregates_sharing_same_navigation(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.EmployeeID)
                .Select(g => new
                {
                    g.Key,
                    Londons = g.Sum(o => o.Customer!.City == "London" ? 1 : 0),
                    Berlins = g.Sum(o => o.Customer!.City == "Berlin" ? 1 : 0),
                    Total = g.Sum(o => o.OrderID),
                    Count = g.Count()
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_through_two_level_navigation(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<OrderDetail>()
                .GroupBy(od => od.ProductID)
                .Select(g => new { g.Key, Londons = g.Sum(od => od.Order!.Customer!.City == "London" ? 1 : 0) }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Count_with_predicate_through_navigation_property(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.EmployeeID)
                .Select(g => new { g.Key, Londons = g.Count(o => o.Customer!.City == "London") }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Any_with_predicate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.CustomerID)
                .Select(g => new { g.Key, AnyBig = g.Any(o => o.OrderID > 10500) }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_All_with_predicate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.CustomerID)
                .Select(g => new { g.Key, AllBig = g.All(o => o.OrderID > 10500) }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Any_without_predicate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.CustomerID)
                .Select(g => new { g.Key, HasAny = g.Any() }),
            elementSorter: e => e.Key);

    // The shape reported in #27953: a quantifier guarding an aggregate expression that would otherwise divide by zero.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Any_guarding_aggregate_expression(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.CustomerID)
                .Select(g => new { g.Key, Average = !g.Any() ? 0 : g.Sum(o => o.OrderID) / g.Count() }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Any_with_predicate_and_other_aggregate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.CustomerID)
                .Select(g => new
                {
                    g.Key,
                    Total = g.Sum(o => o.OrderID),
                    AnyBig = g.Any(o => o.OrderID > 10500)
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Any_with_predicate_guarding_nullable_Sum(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.CustomerID)
                .Select(g => new
                {
                    g.Key,
                    Employees = g.Any(o => o.EmployeeID != null) ? g.Sum(o => (int?)o.EmployeeID) : null
                }),
            elementSorter: e => e.Key);

    // EmployeeID is nullable, so the predicate is NULL rather than false on a row with no employee. Enumerable.Any/All
    // treat that as "does not satisfy"; the SQL must too, so such a row has to be left out of the match count.
    //
    // No Northwind order actually has a NULL EmployeeID, so these two only pin the SQL shape. The behaviour itself is
    // covered by NullSemanticsQueryTestBase.Quantifier_over_group_treats_null_predicate_as_not_satisfied, whose model
    // does hold NULLs.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Any_with_nullable_predicate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.CustomerID)
                .Select(g => new { g.Key, AnySenior = g.Any(o => o.EmployeeID > 5) }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_All_with_nullable_predicate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.CustomerID)
                .Select(g => new { g.Key, AllSenior = g.All(o => o.EmployeeID > 5) }),
            elementSorter: e => e.Key);

    // A Select over the grouping element keeps a scalar element selector on the aggregate, which COUNT would treat as a
    // value to count rather than a row - dropping the NULL elements this predicate matches. GroupingAggregateScanner only
    // lifts aggregates whose source is the grouping parameter itself, so the shape falls back to EXISTS and keeps
    // Enumerable's semantics. Asserted here so that widening the whitelist has to revisit the counts.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Select_Distinct_Any_with_nullable_element(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.CustomerID)
                .Select(g => new
                {
                    g.Key,
                    Employees = g.Select(o => o.EmployeeID).Distinct().Count(),
                    AnyUnassigned = g.Select(o => o.EmployeeID).Distinct().Any(id => id == null)
                }),
            elementSorter: e => e.Key);

    // A grouping element filtered by Where rather than by the quantifier's own predicate: the aggregate reads the filter
    // already on the element, so Any needs no predicate of its own to count against.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Where_Any_over_grouping_element(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.CustomerID)
                .Select(g => new { g.Key, AnyBig = g.Where(o => o.OrderID > 10500).Any() }),
            elementSorter: e => e.Key);

    // The same, with a filter that leaves no rows in any group. Both counts come out 0, which has to read as Any false and
    // All true - the Enumerable semantics for an empty sequence.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Where_quantifiers_over_empty_filtered_grouping_element(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.CustomerID)
                .Select(g => new
                {
                    g.Key,
                    Any = g.Where(o => o.OrderID > 999999).Any(),
                    All = g.Where(o => o.OrderID > 999999).All(o => o.OrderID > 0)
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Any_with_predicate_through_navigation_property(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.EmployeeID)
                .Select(g => new { g.Key, Londons = g.Any(o => o.Customer!.City == "London") }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_All_with_predicate_through_navigation_property(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.EmployeeID)
                .Select(g => new { g.Key, Londons = g.All(o => o.Customer!.City == "London") }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Queryable_Any_with_predicate_through_navigation_property(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.EmployeeID)
                .Select(g => new { g.Key, Londons = g.AsQueryable().Any(o => o.Customer!.City == "London") }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Queryable_All_with_predicate_through_navigation_property(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.EmployeeID)
                .Select(g => new { g.Key, Londons = g.AsQueryable().All(o => o.Customer!.City == "London") }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Any_and_aggregate_through_navigation_property(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.EmployeeID)
                .Select(
                    g => new
                    {
                        g.Key,
                        HasOrders = g.Any(),
                        Londons = g.Count(o => o.Customer!.City == "London")
                    }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_All_and_aggregate_through_navigation_property(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.EmployeeID)
                .Select(
                    g => new
                    {
                        g.Key,
                        AllLate = g.All(o => o.OrderID > 10250),
                        Londons = g.Count(o => o.Customer!.City == "London")
                    }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_multiple_aggregates_with_Any_and_All_sharing_same_navigation(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.EmployeeID)
                .Select(
                    g => new
                    {
                        g.Key,
                        Region = g.Max(o => o.Customer!.Region),
                        AnyLondon = g.Any(o => o.Customer!.City == "London"),
                        AllLondon = g.All(o => o.Customer!.City == "London"),
                        Count = g.Count()
                    }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Any_through_two_level_navigation(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<OrderDetail>()
                .GroupBy(od => od.ProductID)
                .Select(g => new { g.Key, Londons = g.Any(od => od.Order!.Customer!.City == "London") }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_key_and_Any_through_same_navigation(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.Customer!.City)
                .Select(g => new { g.Key, Londons = g.Any(o => o.Customer!.City == "London") }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Any_through_navigation_in_intermediate_projection(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .Select(o => new { o.EmployeeID, o.Customer!.City })
                .GroupBy(x => x.EmployeeID)
                .Select(g => new { g.Key, Londons = g.Any(x => x.City == "London") }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_key_and_aggregate_through_same_navigation(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.Customer!.City)
                .Select(g => new { g.Key, Londons = g.Count(o => o.Customer!.City == "London") }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_through_navigation_in_intermediate_projection(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .Select(o => new { o.EmployeeID, o.Customer!.City })
                .GroupBy(x => x.EmployeeID)
                .Select(g => new { g.Key, Londons = g.Sum(x => x.City == "London" ? 1 : 0) }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_through_navigation_with_distinct_count(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.EmployeeID)
                .Select(g => new
                {
                    g.Key,
                    Region = g.Max(o => o.Customer!.Region),
                    Londons = g.Count(o => o.Customer!.City == "London"),
                    Customers = g.Select(o => o.CustomerID).Distinct().Count()
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_through_navigation_with_select_then_aggregate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<OrderDetail>()
                .GroupBy(od => od.OrderID)
                .Select(g => new
                {
                    g.Key,
                    MaxStock = g.Max(od => od.Product!.UnitsInStock),
                    Stock = g.Select(od => (int?)od.Product!.UnitsInStock).Sum()
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_through_navigation_with_where_then_count(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.EmployeeID)
                .Select(g => new
                {
                    g.Key,
                    Region = g.Max(o => o.Customer!.Region),
                    Londons = g.Where(o => o.Customer!.City == "London").Count()
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_through_navigation_with_predicate_after_select(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.EmployeeID)
                .Select(g => new
                {
                    g.Key,
                    Region = g.Max(o => o.Customer!.Region),
                    Londons = g.Select(o => o.Customer!.City).Count(c => c == "London")
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_through_navigation_with_distinct_count_over_navigation_value(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.EmployeeID)
                .Select(g => new
                {
                    g.Key,
                    Region = g.Max(o => o.Customer!.Region),
                    Regions = g.Select(o => EF.Property<string?>(o.Customer!, nameof(Customer.Region))).Distinct().Count()
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_through_navigation_with_distinct_count_over_navigation_entity(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.EmployeeID)
                .Select(g => new
                {
                    g.Key,
                    Region = g.Max(o => o.Customer!.Region),
                    Customers = g.Select(o => o.Customer).Distinct().Count(),
                    CustomersByName = g.Select(o => EF.Property<Customer>(o, nameof(Order.Customer))).Distinct().Count()
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_through_navigation_with_where_over_key_then_count(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<OrderDetail>()
                .GroupBy(od => od.Quantity)
                .Select(g => new
                {
                    g.Key,
                    MaxStock = g.Max(od => od.Product.UnitsInStock),
                    Covered = g.Where(od => od.Product.UnitsInStock >= g.Key).Count(),
                    Short = g.Count(od => od.Product.UnitsInStock < g.Key)
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_through_navigation_with_select_then_count(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.EmployeeID)
                .Select(g => new
                {
                    g.Key,
                    Region = g.Max(o => o.Customer!.Region),
                    Regions = g.Select(o => o.Customer!.Region).Count(),
                    LongRegions = g.Select(o => o.Customer!.Region).LongCount()
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_through_navigation_with_nested_aggregate_in_where(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.EmployeeID)
                .Select(g => new
                {
                    g.Key,
                    Region = g.Max(o => o.Customer!.Region),
                    LatestCity = g.Where(o => o.OrderID == g.Max(x => x.OrderID)).Select(o => o.Customer!.City).Max()
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_over_collection_navigation_before_aggregate_through_navigation(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.EmployeeID)
                .Select(g => new
                {
                    g.Key,
                    WithLargeDetails = g.Count(o => o.OrderDetails.Any(od => od.Quantity > 50)),
                    Londons = g.Count(o => o.Customer!.City == "London")
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_over_collection_through_navigation_before_aggregate_through_other_navigation(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<OrderDetail>()
                .GroupBy(od => od.ProductID)
                .Select(g => new
                {
                    g.Key,
                    LargeOrders = g.Count(od => od.Order.OrderDetails.Count() > 3),
                    MaxStock = g.Max(od => od.Product.UnitsInStock)
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_through_navigation_with_filtered_include_in_subquery(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.EmployeeID)
                .Select(g => new
                {
                    g.Key,
                    Region = g.Max(o => o.Customer!.Region),
                    Latest = ss.Set<Order>()
                        .Include(o => o.OrderDetails.Where(od => od.Quantity > 10))
                        .Where(o => o.EmployeeID == g.Key)
                        .OrderByDescending(o => o.OrderID)
                        .FirstOrDefault()
                }),
            elementSorter: e => e.Key,
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.Key, a.Key);
                Assert.Equal(e.Region, a.Region);
                AssertInclude(
                    e.Latest, a.Latest,
                    new ExpectedFilteredInclude<Order, OrderDetail>(
                        o => o.OrderDetails,
                        includeFilter: ods => ods.Where(od => od.Quantity > 10)));
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_through_navigation_with_nested_lifted_GroupBy_in_subquery(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.EmployeeID)
                .Select(g => new
                {
                    g.Key,
                    Region = g.Max(o => o.Customer!.Region),
                    FirstCity = ss.Set<Order>()
                        .Where(o => o.EmployeeID == g.Key)
                        .GroupBy(o => o.CustomerID)
                        .Select(g2 => g2.Max<Order, string?>(o => o.Customer!.City))
                        .OrderBy(c => c)
                        .FirstOrDefault()
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_through_navigation_in_subquery_then_navigation_on_result(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.Customer!.City)
                .Select(g => ss.Set<Customer>()
                    .Where(c => c.City == g.Key && c.CompanyName == g.Max<Order, string>(o => o.Customer!.CompanyName))
                    .OrderBy(c => c.CustomerID)
                    .FirstOrDefault())
                .Select(c => c!.Orders.Count()),
            elementSorter: e => e);

    // The Count refers to the parameter of a lambda in the rest of the projection, so the aggregates can't be lifted.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_through_navigation_capturing_subquery_projection_parameter(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.Customer!.City)
                .Select(g => new
                {
                    g.Key,
                    LastCompany = g.Max(o => o.Customer!.CompanyName),
                    Counts = ss.Set<Customer>()
                        .Where(c => c.City == g.Key)
                        .OrderBy(c => c.CustomerID)
                        .Select(c => g.Count(o => o.Customer!.CompanyName == c.CompanyName))
                        .ToList()
                }),
            elementSorter: e => e.Key,
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.Key, a.Key);
                Assert.Equal(e.LastCompany, a.LastCompany);
                AssertCollection(e.Counts, a.Counts, ordered: true);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_through_navigation_capturing_subquery_predicate_parameter(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.EmployeeID)
                .Select(g => new
                {
                    g.Key,
                    Region = g.Max(o => o.Customer!.Region),
                    Buyers = ss.Set<Customer>().Count(c => g.Any(o => o.Customer!.CompanyName == c.CompanyName))
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_through_navigation_with_captured_parameter_as_aggregate_selector(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.Customer!.City)
                .Select(g => new
                {
                    g.Key,
                    LastCompany = g.Max(o => o.Customer!.CompanyName),
                    Customers = ss.Set<Customer>().Select(c => c.City).Count(c => g.Max<Order, string?>(o => c) == g.Key)
                }),
            elementSorter: e => e.Key);

    // Most groups have no matching order detail. They must survive the required navigation on the FirstOrDefault() result.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_through_navigation_in_FirstOrDefault_then_required_navigation_on_result(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.CustomerID)
                .Select(g => ss.Set<OrderDetail>()
                    .Where(od => od.Quantity > 100 && od.Order.Customer!.City == g.Max<Order, string?>(o => o.Customer!.City))
                    .OrderBy(od => od.OrderID).ThenBy(od => od.ProductID)
                    .FirstOrDefault())
                .Select(od => od!.Order.CustomerID),
            ss => ss.Set<Order>()
                .GroupBy(o => o.CustomerID)
                .Select(g => ss.Set<OrderDetail>()
                    .Where(od => od.Quantity > 100 && od.Order.Customer!.City == g.Max<Order, string?>(o => o.Customer!.City))
                    .OrderBy(od => od.OrderID).ThenBy(od => od.ProductID)
                    .FirstOrDefault())
                .Select(od => od == null ? null : od.Order.CustomerID),
            elementSorter: e => e);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Select_filtered_FirstOrDefault_then_required_navigation_on_result(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<OrderDetail>()
                .GroupBy(od => od.ProductID)
                .Select(g => g.Where(od => od.Quantity > 100).OrderBy(od => od.OrderID).FirstOrDefault())
                .Select(od => od!.Order.CustomerID),
            ss => ss.Set<OrderDetail>()
                .GroupBy(od => od.ProductID)
                .Select(g => g.Where(od => od.Quantity > 100).OrderBy(od => od.OrderID).FirstOrDefault())
                .Select(od => od == null ? null : od.Order.CustomerID),
            elementSorter: e => e);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_with_aggregate_containing_complex_where(bool async)
        => AssertQuery(
            async,
            ss => from o in ss.Set<Order>()
                  group o.OrderID by o.EmployeeID
                  into tg
                  select new { tg.Key, Max = ss.Set<Order>().Where(e => e.EmployeeID == tg.Max() * 6).Max(t => (int?)t.OrderID) },
            elementSorter: e => e.Key);

    #endregion

    #region GroupByAnonymousAggregate

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_anonymous_Select_Average(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(o => new { o.CustomerID }).Select(g => g.Average(o => o.OrderID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_anonymous_Select_Count(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(o => new { o.CustomerID }).Select(g => g.Count()));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_anonymous_Select_LongCount(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(o => new { o.CustomerID }).Select(g => g.LongCount()));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_anonymous_Select_Max(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(o => new { o.CustomerID }).Select(g => g.Max(o => o.OrderID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_anonymous_Select_Min(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(o => new { o.CustomerID }).Select(g => g.Min(o => o.OrderID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_anonymous_Select_Sum(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(o => new { o.CustomerID }).Select(g => g.Sum(o => o.OrderID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_anonymous_Select_Sum_Min_Max_Avg(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => new { o.CustomerID }).Select(g =>
                new
                {
                    Sum = g.Sum(o => o.OrderID),
                    Min = g.Min(o => o.OrderID),
                    Max = g.Max(o => o.OrderID),
                    Avg = g.Average(o => o.OrderID)
                }),
            e => e.Min + " " + e.Max);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_anonymous_with_alias_Select_Key_Sum(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => new { Id = o.CustomerID }).Select(g =>
                new { Key = g.Key.Id, Sum = g.Sum(o => o.OrderID) }));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Composite_Select_Average(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(o => new { o.CustomerID, o.EmployeeID }).Select(g => g.Average(o => o.OrderID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Composite_Select_Count(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(o => new { o.CustomerID, o.EmployeeID }).Select(g => g.Count()));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Composite_Select_LongCount(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(o => new { o.CustomerID, o.EmployeeID }).Select(g => g.LongCount()));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Composite_Select_Max(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(o => new { o.CustomerID, o.EmployeeID }).Select(g => g.Max(o => o.OrderID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Composite_Select_Min(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(o => new { o.CustomerID, o.EmployeeID }).Select(g => g.Min(o => o.OrderID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Composite_Select_Sum(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(o => new { o.CustomerID, o.EmployeeID }).Select(g => g.Sum(o => o.OrderID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Composite_Select_Sum_Min_Max_Avg(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => new { o.CustomerID, o.EmployeeID }).Select(g =>
                new
                {
                    Sum = g.Sum(o => o.OrderID),
                    Min = g.Min(o => o.OrderID),
                    Max = g.Max(o => o.OrderID),
                    Avg = g.Average(o => o.OrderID)
                }),
            e => e.Min + " " + e.Max);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Composite_Select_Key_Average(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => new { o.CustomerID, o.EmployeeID }).Select(g =>
                new { g.Key, Average = g.Average(o => o.OrderID) }),
            e => e.Key.CustomerID + " " + e.Key.EmployeeID);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Composite_Select_Key_Count(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => new { o.CustomerID, o.EmployeeID }).Select(g =>
                new { g.Key, Count = g.Count() }),
            e => e.Key.CustomerID + " " + e.Key.EmployeeID);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Composite_Select_Key_LongCount(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => new { o.CustomerID, o.EmployeeID }).Select(g =>
                new { g.Key, LongCount = g.LongCount() }),
            e => e.Key.CustomerID + " " + e.Key.EmployeeID);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Composite_Select_Key_Max(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => new { o.CustomerID, o.EmployeeID }).Select(g =>
                new { g.Key, Max = g.Max(o => o.OrderID) }),
            e => e.Key.CustomerID + " " + e.Key.EmployeeID);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Composite_Select_Key_Min(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => new { o.CustomerID, o.EmployeeID }).Select(g =>
                new { g.Key, Min = g.Min(o => o.OrderID) }),
            e => e.Key.CustomerID + " " + e.Key.EmployeeID);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Composite_Select_Key_Sum(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => new { o.CustomerID, o.EmployeeID }).Select(g =>
                new { g.Key, Sum = g.Sum(o => o.OrderID) }),
            e => e.Key.CustomerID + " " + e.Key.EmployeeID);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Composite_Select_Key_Sum_Min_Max_Avg(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => new { o.CustomerID, o.EmployeeID }).Select(g =>
                new
                {
                    g.Key,
                    Sum = g.Sum(o => o.OrderID),
                    Min = g.Min(o => o.OrderID),
                    Max = g.Max(o => o.OrderID),
                    Avg = g.Average(o => o.OrderID)
                }),
            e => e.Min + " " + e.Max);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Composite_Select_Sum_Min_Key_Max_Avg(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => new { o.CustomerID, o.EmployeeID }).Select(g =>
                new
                {
                    Sum = g.Sum(o => o.OrderID),
                    Min = g.Min(o => o.OrderID),
                    g.Key,
                    Max = g.Max(o => o.OrderID),
                    Avg = g.Average(o => o.OrderID)
                }),
            e => e.Min + " " + e.Max);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Composite_Select_Sum_Min_Key_flattened_Max_Avg(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => new { o.CustomerID, o.EmployeeID }).Select(g =>
                new
                {
                    Sum = g.Sum(o => o.OrderID),
                    Min = g.Min(o => o.OrderID),
                    g.Key.CustomerID,
                    g.Key.EmployeeID,
                    Max = g.Max(o => o.OrderID),
                    Avg = g.Average(o => o.OrderID)
                }),
            e => e.Min + " " + e.Max);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Dto_as_key_Select_Sum(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => new NominalType { CustomerID = o.CustomerID, EmployeeID = o.EmployeeID }).Select(g =>
                new { Sum = g.Sum(o => o.OrderID), g.Key }));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Dto_as_element_selector_Select_Sum(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(
                    o => o.CustomerID,
                    o => new NominalType { CustomerID = o.CustomerID, EmployeeID = o.EmployeeID })
                .Select(g =>
                    new { Sum = g.Sum(o => o.EmployeeID), g.Key }));

    protected class NominalType
    {
        public string? CustomerID { get; set; }
        public uint? EmployeeID { get; set; }

        public override bool Equals(object? obj)
            => obj is not null && (ReferenceEquals(this, obj) || (obj.GetType() == GetType() && Equals((NominalType)obj)));

        public override int GetHashCode()
            => 0;

        private bool Equals(NominalType other)
            => string.Equals(CustomerID, other.CustomerID)
                && EmployeeID == other.EmployeeID;
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Composite_Select_Dto_Sum_Min_Key_flattened_Max_Avg(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => new { o.CustomerID, o.EmployeeID }).Select(g =>
                new CompositeDto
                {
                    Sum = g.Sum(o => o.OrderID),
                    Min = g.Min(o => o.OrderID),
                    CustomerId = g.Key.CustomerID,
                    EmployeeId = g.Key.EmployeeID,
                    Max = g.Max(o => o.OrderID),
                    Avg = g.Average(o => o.OrderID)
                }),
            e => e.CustomerId + " " + e.EmployeeId);

    protected class CompositeDto
    {
        public int Sum { get; set; }
        public int Min { get; set; }
        public int Max { get; set; }
        public double Avg { get; set; }
        public string? CustomerId { get; set; }
        public uint? EmployeeId { get; set; }

        public override bool Equals(object? obj)
            => obj != null && (ReferenceEquals(this, obj) || (obj is CompositeDto dto && Equals(dto)));

        public override int GetHashCode()
            => 0;

        private bool Equals(CompositeDto other)
            => Sum == other.Sum
                && Min == other.Min
                && Max == other.Max
                && Avg == other.Avg
                && EmployeeId == other.EmployeeId
                && string.Equals(CustomerId, other.CustomerId);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Composite_Select_Sum_Min_part_Key_flattened_Max_Avg(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => new { o.CustomerID, o.EmployeeID }).Select(g =>
                new
                {
                    Sum = g.Sum(o => o.OrderID),
                    Min = g.Min(o => o.OrderID),
                    g.Key.CustomerID,
                    Max = g.Max(o => o.OrderID),
                    Avg = g.Average(o => o.OrderID)
                }),
            e => e.Min + " " + e.Max);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Constant_Select_Sum_Min_Key_Max_Avg(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => 2).Select(g =>
                new
                {
                    Sum = g.Sum(o => o.OrderID),
                    Min = g.Min(o => o.OrderID),
                    g.Key,
                    Max = g.Max(o => o.OrderID),
                    Avg = g.Average(o => o.OrderID)
                }),
            e => e.Min + " " + e.Max);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Constant_with_element_selector_Select_Sum(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => 2, o => new { o.OrderID, o.OrderDate }).Select(g =>
                new { Sum = g.Sum(o => o.OrderID) }),
            e => e.Sum);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_non_numeric_Constant_Select_Key_Count(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => DateTime.MinValue).Select(g => new { g.Key, Count = g.Count() }),
            e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Constant_with_element_selector_Select_Sum2(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => 2, o => new { o.OrderID }).Select(g =>
                new { Sum = g.Sum(o => o.OrderID) }),
            e => e.Sum);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Constant_with_element_selector_Select_Sum3(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(
                o => 2, o => new
                {
                    o.OrderID,
                    o.OrderDate,
                    o.CustomerID
                }).Select(g =>
                new { Sum = g.Sum(o => o.OrderID) }),
            e => e.Sum);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_after_predicate_Constant_Select_Sum_Min_Key_Max_Avg(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().Where(o => o.OrderID > 10500).GroupBy(o => 2).Select(g =>
                new
                {
                    Sum = g.Sum(o => o.OrderID),
                    Min = g.Min(o => o.OrderID),
                    Random = g.Key,
                    Max = g.Max(o => o.OrderID),
                    Avg = g.Average(o => o.OrderID)
                }),
            e => e.Min + " " + e.Max);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Constant_with_element_selector_Select_Sum_Min_Key_Max_Avg(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => 2, o => o.OrderID).Select(g =>
                new { Sum = g.Sum(), g.Key }),
            e => e.Sum);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_constant_with_where_on_grouping_with_aggregate_operators(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => 1)
                .OrderBy(g => g.Key)
                .Select(g => new
                {
                    Min = g.Where(i => 1 == g.Key).Min(o => o.OrderDate),
                    Max = g.Where(i => 1 == g.Key).Max(o => o.OrderDate),
                    Sum = g.Where(i => 1 == g.Key).Sum(o => o.OrderID),
                    Average = g.Where(i => 1 == g.Key).Average(o => o.OrderID),
                }));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_param_Select_Sum_Min_Key_Max_Avg(bool async)
    {
        var a = 2;

        return AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => a).Select(g =>
                new
                {
                    Sum = g.Sum(o => o.OrderID),
                    Min = g.Min(o => o.OrderID),
                    g.Key,
                    Max = g.Max(o => o.OrderID),
                    Avg = g.Average(o => o.OrderID)
                }),
            e => e.Min + " " + e.Max);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_param_with_element_selector_Select_Sum(bool async)
    {
        var a = 2;

        return AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => a, o => new { o.OrderID, o.OrderDate }).Select(g =>
                new { Sum = g.Sum(o => o.OrderID) }),
            e => e.Sum);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_param_with_element_selector_Select_Sum2(bool async)
    {
        var a = 2;

        return AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => a, o => new { o.OrderID }).Select(g =>
                new { Sum = g.Sum(o => o.OrderID) }),
            e => e.Sum);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_param_with_element_selector_Select_Sum3(bool async)
    {
        var a = 2;

        return AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(
                o => a, o => new
                {
                    o.OrderID,
                    o.OrderDate,
                    o.CustomerID
                }).Select(g =>
                new { Sum = g.Sum(o => o.OrderID) }),
            e => e.Sum);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_param_with_element_selector_Select_Sum_Min_Key_Max_Avg(bool async)
    {
        var a = 2;

        return AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => a, o => o.OrderID).Select(g =>
                new { Sum = g.Sum(), g.Key }),
            e => e.Sum);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_anonymous_key_type_mismatch_with_aggregate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => new { I0 = (int?)o.OrderDate!.Value.Year })
                .OrderBy(g => g.Key.I0)
                .Select(g => new { I0 = g.Count(), I1 = g.Key.I0 }),
            elementSorter: a => a.I1);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_based_on_renamed_property_simple(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .GroupBy(g => new { Renamed = g.City })
                .Select(x => new { x.Key, Count = x.Count() }),
            elementSorter: e => e.Key.Renamed);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_based_on_renamed_property_complex(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Select(x => new { Renamed = x.City, x.CustomerID })
                .Distinct()
                .GroupBy(g => g.Renamed)
                .Select(x => new { x.Key, Count = x.Count() }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Join_groupby_anonymous_orderby_anonymous_projection(bool async)
        => AssertQuery(
            async,
            ss => from c in ss.Set<Customer>()
                  join o in ss.Set<Order>() on c.CustomerID equals o.CustomerID
                  group new { c, o } by new { c.CustomerID, o.OrderDate }
                  into grouping
                  orderby grouping.Key.OrderDate
                  select new { grouping.Key.CustomerID, grouping.Key.OrderDate });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Odata_groupby_empty_key(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(e => new NoGroupByWrapper())
                .Select(e => new NoGroupByAggregationWrapper
                {
                    Container = new LastInChain { Name = "TotalAmount", Value = e.Sum(e => (decimal)e.OrderID) }
                }),
            assertOrder: true,
            elementAsserter: (e, a) => Assert.Equal(e.Container.Value, a.Container.Value));

    private class NoGroupByWrapper
    {
        public override bool Equals(object? obj)
            => obj != null
                && (ReferenceEquals(this, obj)
                    || obj is NoGroupByWrapper);

        public override int GetHashCode()
            => 0;
    }

    private class NoGroupByAggregationWrapper
    {
        public LastInChain Container { get; set; } = null!;
    }

    protected class LastInChain
    {
        public string Name { get; set; } = null!;
        public object Value { get; set; } = null!;
    }

    #endregion

    #region GroupByWithElementSelectorAggregate

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_scalar_element_selector_Average(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID, o => o.OrderID).Select(g => g.Average()));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_scalar_element_selector_Count(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID, o => o.OrderID).Select(g => g.Count()));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_scalar_element_selector_LongCount(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID, o => o.OrderID).Select(g => g.LongCount()));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_scalar_element_selector_Max(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID, o => o.OrderID).Select(g => g.Max()));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_scalar_element_selector_Min(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID, o => o.OrderID).Select(g => g.Min()));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_scalar_element_selector_Sum(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID, o => o.OrderID).Select(g => g.Sum()));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_scalar_element_selector_Sum_Min_Max_Avg(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID, o => o.OrderID).Select(g =>
                new
                {
                    Sum = g.Sum(),
                    Min = g.Min(),
                    Max = g.Max(),
                    Avg = g.Average()
                }),
            e => e.Min + " " + e.Max);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_anonymous_element_selector_Average(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(
                o => o.CustomerID, o => new { o.OrderID, o.EmployeeID }).Select(g => g.Average(o => o.OrderID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_anonymous_element_selector_Count(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(
                o => o.CustomerID, o => new { o.OrderID, o.EmployeeID }).Select(g => g.Count()));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_anonymous_element_selector_LongCount(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(
                o => o.CustomerID, o => new { o.OrderID, o.EmployeeID }).Select(g => g.LongCount()));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_anonymous_element_selector_Max(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(
                o => o.CustomerID, o => new { o.OrderID, o.EmployeeID }).Select(g => g.Max(o => o.OrderID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_anonymous_element_selector_Min(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(
                o => o.CustomerID, o => new { o.OrderID, o.EmployeeID }).Select(g => g.Min(o => o.OrderID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_anonymous_element_selector_Sum(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(
                o => o.CustomerID, o => new { o.OrderID, o.EmployeeID }).Select(g => g.Sum(o => o.OrderID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_anonymous_element_selector_Sum_Min_Max_Avg(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(
                o => o.CustomerID, o => new { o.OrderID, o.EmployeeID }).Select(g =>
                new
                {
                    Sum = g.Sum(o => o.OrderID),
                    Min = g.Min(o => o.EmployeeID),
                    Max = g.Max(o => o.EmployeeID),
                    Avg = g.Average(o => o.OrderID)
                }),
            e => e.Sum + " " + e.Avg);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_element_selector_complex_aggregate(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID, o => new { o.OrderID })
                .Select(g => g.Sum(e => e.OrderID + 1)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_element_selector_complex_aggregate2(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID, o => new { o.OrderID, o.OrderDate })
                .Select(g => g.Sum(e => e.OrderID + 1)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_element_selector_complex_aggregate3(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID, o => o.OrderID)
                .Select(g => g.Sum(e => e + 1)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_element_selector_complex_aggregate4(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID, o => o.OrderID + 1)
                .Select(g => g.Sum(e => e)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Element_selector_with_case_block_repeated_inside_another_case_block_in_projection(bool async)
        => AssertQuery(
            async,
            ss => from order in ss.Set<Order>()
                  group new { IsAlfki = order.CustomerID == "ALFKI", OrderId = order.OrderID > 1000 ? order.OrderID : -order.OrderID } by
                      new { order.OrderID }
                  into g
                  select new { g.Key.OrderID, Aggregate = g.Sum(s => s.IsAlfki ? s.OrderId : -s.OrderId) });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_conditional_properties(bool async)
    {
        var groupByMonth = false;
        var groupByCustomer = true;

        return AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(
                    x => new
                    {
                        OrderMonth = groupByMonth ? (int?)x.OrderDate!.Value.Month : null,
                        Customer = groupByCustomer ? x.CustomerID : null
                    },
                    x => x,
                    (key, items) => new
                    {
                        key.OrderMonth,
                        key.Customer,
                        Count = items.Count()
                    }),
            elementSorter: e => (e.OrderMonth, e.Customer),
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.OrderMonth, a.OrderMonth);
                Assert.Equal(e.Customer, a.Customer);
                Assert.Equal(e.Count, a.Count);
            });
    }

    #endregion

    #region GroupByAfterComposition

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_empty_key_Aggregate(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(o => new { })
                .Select(g => g.Sum(o => o.OrderID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_empty_key_Aggregate_Key(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => new { })
                .Select(g => new { g.Key, Sum = g.Sum(o => o.OrderID) }));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task OrderBy_GroupBy_Aggregate(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().OrderBy(o => o.OrderID)
                .GroupBy(o => o.CustomerID)
                .Select(g => g.Sum(o => o.OrderID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task OrderBy_Skip_GroupBy_Aggregate(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().OrderBy(o => o.OrderID)
                .Skip(80)
                .GroupBy(o => o.CustomerID)
                .Select(g => g.Average(o => o.OrderID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task OrderBy_Take_GroupBy_Aggregate(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().OrderBy(o => o.OrderID)
                .Take(500)
                .GroupBy(o => o.CustomerID)
                .Select(g => g.Min(o => o.OrderID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task OrderBy_Skip_Take_GroupBy_Aggregate(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().OrderBy(o => o.OrderID)
                .Skip(80)
                .Take(500)
                .GroupBy(o => o.CustomerID)
                .Select(g => g.Max(o => o.OrderID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Distinct_GroupBy_Aggregate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().Distinct()
                .GroupBy(o => o.CustomerID)
                .Select(g => new { g.Key, c = g.Count() }),
            e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Anonymous_projection_Distinct_GroupBy_Aggregate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().Select(o => new { o.OrderID, o.EmployeeID })
                .Distinct()
                .GroupBy(o => o.EmployeeID)
                .Select(g => new { g.Key, c = g.Count() }),
            e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task SelectMany_GroupBy_Aggregate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().SelectMany(c => c.Orders)
                .GroupBy(o => o.EmployeeID)
                .Select(g => new { g.Key, c = g.Count() }),
            e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Join_GroupBy_Aggregate(bool async)
        => AssertQuery(
            async,
            ss =>
                (from o in ss.Set<Order>()
                 join c in ss.Set<Customer>() on o.CustomerID equals c.CustomerID
                 group o by c.CustomerID)
                .Select(g => new { g.Key, Count = g.Average(o => o.OrderID) }),
            e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_required_navigation_member_Aggregate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<OrderDetail>().GroupBy(od => od.Order.CustomerID)
                .Select(g => new { CustomerId = g.Key, Count = g.Count() }),
            e => e.CustomerId);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Join_complex_GroupBy_Aggregate(bool async)
        => AssertQuery(
            async,
            ss =>
                (from o in ss.Set<Order>().Where(o => o.OrderID < 10400).OrderBy(o => o.OrderDate).Take(100)
                 join c in ss.Set<Customer>().Where(c => c.CustomerID != "DRACD" && c.CustomerID != "FOLKO")
                         .OrderBy(c => c.City).Skip(10).Take(50)
                     on o.CustomerID equals c.CustomerID
                 group o by c.CustomerID)
                .Select(g => new { g.Key, Count = g.Average(o => o.OrderID) }),
            e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupJoin_GroupBy_Aggregate(bool async)
        => AssertQuery(
            async,
            ss =>
                (from c in ss.Set<Customer>()
                 join o in ss.Set<Order>()
                     on c.CustomerID equals o.CustomerID into grouping
                 from o in grouping.DefaultIfEmpty()
                 where o != null
                 select o)
                .GroupBy(o => o.CustomerID)
                .Select(g => new { g.Key, Average = g.Average(o => o.OrderID) }),
            e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupJoin_GroupBy_Aggregate_2(bool async)
        => AssertQuery(
            async,
            ss =>
                (from c in ss.Set<Customer>()
                 join o in ss.Set<Order>()
                     on c.CustomerID equals o.CustomerID into grouping
                 from o in grouping.DefaultIfEmpty()
                 select c)
                .GroupBy(c => c.CustomerID)
                .Select(g => new { g.Key, Max = g.Max(c => c.City) }),
            e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupJoin_GroupBy_Aggregate_3(bool async)
        => AssertQuery(
            async,
            ss =>
                (from o in ss.Set<Order>()
                 join c in ss.Set<Customer>()
                     on o.CustomerID equals c.CustomerID into grouping
                 from c in grouping.DefaultIfEmpty()
                 select o)
                .GroupBy(o => o.CustomerID)
                .Select(g => new { g.Key, Average = g.Average(o => o.OrderID) }),
            e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupJoin_GroupBy_Aggregate_4(bool async)
        => AssertQuery(
            async,
            ss =>
                (from c in ss.Set<Customer>()
                 join o in ss.Set<Order>()
                     on c.CustomerID equals o.CustomerID into grouping
                 from o in grouping.DefaultIfEmpty()
                 select c)
                .GroupBy(c => c.CustomerID)
                .Select(g => new { Value = g.Key, Max = g.Max(c => c.City) }),
            e => e.Value);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupJoin_GroupBy_Aggregate_5(bool async)
        => AssertQuery(
            async,
            ss =>
                (from o in ss.Set<Order>()
                 join c in ss.Set<Customer>()
                     on o.CustomerID equals c.CustomerID into grouping
                 from c in grouping.DefaultIfEmpty()
                 select o)
                .GroupBy(o => o.OrderID)
                .Select(g => new { Value = g.Key, Average = g.Average(o => o.OrderID) }),
            e => e.Value);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_optional_navigation_member_Aggregate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.Customer!.Country)
                .Select(g => new { Country = g.Key, Count = g.Count() }),
            e => e.Country);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupJoin_complex_GroupBy_Aggregate(bool async)
        => AssertQuery(
            async,
            ss =>
                (from c in ss.Set<Customer>().Where(c => c.CustomerID != "DRACD" && c.CustomerID != "FOLKO")
                     .OrderBy(c => c.City).Skip(10).Take(50)
                 join o in ss.Set<Order>().Where(o => o.OrderID < 10400).OrderBy(o => o.OrderDate).Take(100)
                     on c.CustomerID equals o.CustomerID into grouping
                 from o in grouping
                 where o.OrderID > 10300
                 select o)
                .GroupBy(o => o.CustomerID)
                .Select(g => new { g.Key, Count = g.Average(o => o.OrderID) }),
            e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Self_join_GroupBy_Aggregate(bool async)
        => AssertQuery(
            async,
            ss => (from o1 in ss.Set<Order>().Where(o => o.OrderID < 10400)
                   join o2 in ss.Set<Order>() on o1.OrderID equals o2.OrderID
                   group o2 by o1.CustomerID)
                .Select(g => new { g.Key, Count = g.Average(o => o.OrderID) }),
            e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_ValueTuple_projection_joined_on_tuple_member(bool async)
        // A GroupBy projecting a ValueTuple, then joined on a member of that tuple (t.Item1). The join key
        // selector's member access is folded back to the tuple's constructor argument. Issue #22517.
        => AssertQuery(
            async,
            ss => from t in ss.Set<Order>().GroupBy(o => o.CustomerID, (k, es) => new ValueTuple<string, int>(k!, es.Count()))
                  join c in ss.Set<Customer>() on t.Item1 equals c.CustomerID
                  select new { c.CustomerID, Count = t.Item2 },
            e => e.CustomerID);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_multi_navigation_members_Aggregate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<OrderDetail>().GroupBy(od => new { od.Order!.CustomerID, od.Product!.ProductName })
                .Select(g => new { CompositeKey = g.Key, Count = g.Count() }),
            e => e.CompositeKey.CustomerID + " " + e.CompositeKey.ProductName);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_simple_groupby(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().Where(s => s.ContactTitle == "Owner")
                .Union(ss.Set<Customer>().Where(c => c.City == "México D.F."))
                .GroupBy(c => c.City)
                .Select(g => new { g.Key, Total = g.Count() }));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Select_anonymous_GroupBy_Aggregate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().Where(o => o.OrderID < 10300)
                .Select(o => new
                {
                    A = o.CustomerID,
                    B = o.OrderDate,
                    C = o.OrderID
                })
                .GroupBy(e => e.A)
                .Select(g => new
                {
                    Min = g.Min(o => o.B),
                    Max = g.Max(o => o.B),
                    Sum = g.Sum(o => o.C),
                    Avg = g.Average(o => o.C)
                }));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_principal_key_property_optimization(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.Customer!.CustomerID)
                .Select(g => new { g.Key, Count = g.Count() }));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_after_anonymous_projection_and_distinct_followed_by_another_anonymous_projection(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .Select(o => new { o.CustomerID, o.OrderID })
                .Distinct()
                .GroupBy(x => new { x.CustomerID })
                .Select(g => new { Key = g.Key.CustomerID, Count = g.Count() }),
            elementSorter: e => (e.Key, e.Count),
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.Key, a.Key);
                Assert.Equal(e.Count, a.Count);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_complex_key_aggregate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.Customer!.CustomerID!.Substring(0, 1))
                .Select(g => new { g.Key, Count = g.Count() }),
            elementSorter: e => (e.Key, e.Count),
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.Key, a.Key);
                Assert.Equal(e.Count, a.Count);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_complex_key_aggregate_2(bool async)
        => AssertQuery(
            async,
            ss => from s in from o in ss.Set<Order>()
                            group o by o.OrderDate!.Value.Month
                            into g
                            select new { Month = g.Key, Total = g.Sum(e => e.OrderID) }
                  select new
                  {
                      s.Month,
                      s.Total,
                      Payment = ss.Set<Order>().Where(e => e.OrderDate!.Value.Month == s.Month).Sum(int (e) => e.OrderID)
                  },
            elementSorter: e => (e.Month, e.Total),
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.Month, a.Month);
                Assert.Equal(e.Total, a.Total);
                Assert.Equal(e.Payment, a.Payment);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Select_collection_of_scalar_before_GroupBy_aggregate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Select(c => new
                {
                    c.CustomerID,
                    c.City,
                    Orders = c.Orders.Select(e => e.OrderID)
                })
                .GroupBy(e => e.City)
                .Select(g => new { g.Key, Count = g.Count() }),
            elementSorter: e => (e.Key, e.Count),
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.Key, a.Key);
                Assert.Equal(e.Count, a.Count);
            });

    #endregion

    #region GroupByAggregateComposition

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_OrderBy_key(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID)
                .OrderBy(o => o.Key)
                .Select(g => new { g.Key, c = g.Count() }),
            assertOrder: true);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_OrderBy_count(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID)
                .OrderBy(o => o.Count())
                .ThenBy(o => o.Key)
                .Select(g => new { g.Key, Count = g.Count() }),
            assertOrder: true);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_OrderBy_count_Select_sum(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID)
                .OrderBy(o => o.Count())
                .ThenBy(o => o.Key)
                .Select(g => new { g.Key, Sum = g.Sum(o => o.OrderID) }),
            assertOrder: true);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_Contains(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().Where(o => ss.Set<Order>().GroupBy(e => e.CustomerID)
                .Where(g => g.Count() > 30)
                .Select(g => g.Key)
                .Contains(o.CustomerID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_Pushdown(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(e => e.CustomerID)
                .Where(g => g.Count() > 10)
                .Select(g => g.Key)
                .OrderBy(t => t)
                .Take(20)
                .Skip(4));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_using_grouping_key_Pushdown(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(e => e.CustomerID)
                .Where(g => g.Count() > 10)
                .Select(g => new { g.Key, Max = g.Max(e => g.Key) })
                .OrderBy(t => t.Key)
                .Take(20)
                .Skip(4));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_Pushdown_followed_by_projecting_Length(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(e => e.CustomerID)
                .Where(g => g.Count() > 10)
                .Select(g => g.Key)
                .OrderBy(t => t)
                .Take(20)
                .Skip(4)
                .Select(e => e!.Length));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_Pushdown_followed_by_projecting_constant(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(e => e.CustomerID)
                .Where(g => g.Count() > 10)
                .Select(g => g.Key)
                .OrderBy(t => t)
                .Take(20)
                .Skip(4)
                .Select(e => 5));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_filter_key(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID)
                .Where(o => o.Key == "ALFKI")
                .Select(g => new { g.Key, c = g.Count() }));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_filter_count(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID)
                .Where(o => o.Count() > 4)
                .Select(g => new { g.Key, Count = g.Count() }));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_count_filter(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().Select(e => new { e.OrderID, Name = "Order" })
                .GroupBy(o => o.Name)
                .Select(g => new { Name = g.Key, Count = g.Count() })
                .Where(o => o.Count > 0));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_filter_count_OrderBy_count_Select_sum(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID)
                .Where(o => o.Count() > 4)
                .OrderBy(o => o.Count())
                .ThenBy(o => o.Key)
                .Select(g => new
                {
                    g.Key,
                    Count = g.Count(),
                    Sum = g.Sum(o => o.OrderID)
                }));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Aggregate_Join(bool async)
        => AssertQuery(
            async,
            ss =>
                from a in ss.Set<Order>().GroupBy(o => o.CustomerID)
                    .Where(g => g.Count() > 5)
                    .Select(g => new { CustomerID = g.Key, LastOrderID = g.Max(o => o.OrderID) })
                join c in ss.Set<Customer>() on a.CustomerID equals c.CustomerID
                join o in ss.Set<Order>() on a.LastOrderID equals o.OrderID
                select new { c, o });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Aggregate_Join_converted_from_SelectMany(bool async)
        => AssertQuery(
            async,
            ss => from c in ss.Set<Customer>()
                  from o in ss.Set<Order>().GroupBy(o => o.CustomerID)
                      .Where(g => g.Count() > 5)
                      .Select(g => new { CustomerID = g.Key, LastOrderID = g.Max(int (o) => o.OrderID) })
                      .Where(c1 => c.CustomerID == c1.CustomerID)
                  select c);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Aggregate_LeftJoin_converted_from_SelectMany(bool async)
        => AssertQuery(
            async,
            ss => from c in ss.Set<Customer>()
                  from o in ss.Set<Order>().GroupBy(o => o.CustomerID)
                      .Where(g => g.Count() > 5)
                      .Select(g => new { CustomerID = g.Key, LastOrderID = g.Max(int (o) => o.OrderID) })
                      .Where(c1 => c.CustomerID == c1.CustomerID)
                      .DefaultIfEmpty()
                  select c);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Join_GroupBy_Aggregate_multijoins(bool async)
        => AssertQuery(
            async,
            ss =>
                from c in ss.Set<Customer>()
                join a in ss.Set<Order>().GroupBy(o => o.CustomerID)
                        .Where(g => g.Count() > 5)
                        .Select(g => new { CustomerID = g.Key, LastOrderID = g.Max(o => o.OrderID) })
                    on c.CustomerID equals a.CustomerID
                join o in ss.Set<Order>() on a.LastOrderID equals o.OrderID
                select new { c, o });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Join_GroupBy_Aggregate_single_join(bool async)
        => AssertQuery(
            async,
            ss =>
                from c in ss.Set<Customer>()
                join a in ss.Set<Order>().GroupBy(o => o.CustomerID)
                        .Where(g => g.Count() > 5)
                        .Select(g => new { CustomerID = g.Key, LastOrderID = g.Max(o => o.OrderID) })
                    on c.CustomerID equals a.CustomerID
                select new { c, a.LastOrderID });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Join_GroupBy_Aggregate_with_another_join(bool async)
        => AssertQuery(
            async,
            ss =>
                from c in ss.Set<Customer>()
                join a in ss.Set<Order>().GroupBy(o => o.CustomerID)
                        .Where(g => g.Count() > 5)
                        .Select(g => new { CustomerID = g.Key, LastOrderID = g.Max(o => o.OrderID) })
                    on c.CustomerID equals a.CustomerID
                join o in ss.Set<Order>() on c.CustomerID equals o.CustomerID into grouping
                from g in grouping
                select new
                {
                    c,
                    a.LastOrderID,
                    g.OrderID
                });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Join_GroupBy_Aggregate_distinct_single_join(bool async)
        => AssertQuery(
            async,
            ss =>
                from c in ss.Set<Customer>()
                join a in ss.Set<Order>().GroupBy(o => new { o.CustomerID, o.OrderDate!.Value.Year })
                        .Where(g => g.Count() > 5)
                        .Select(g => new { g.Key.CustomerID, LastOrderID = g.Max(o => o.OrderID) })
                        .Distinct()
                    on c.CustomerID equals a.CustomerID
                select new { c, a.LastOrderID });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Join_GroupBy_Aggregate_with_left_join(bool async)
        => AssertQuery(
            async,
            ss =>
                from c in ss.Set<Customer>().Where(c => c.CustomerID.StartsWith("A"))
                join a in ss.Set<Order>().GroupBy(o => o.CustomerID)
                        .Where(g => g.Count() > 5)
                        .Select(g => new { CustomerID = g.Key, LastOrderID = g.Max(o => o.OrderID) })
                    on c.CustomerID equals a.CustomerID into grouping
                from g in grouping.DefaultIfEmpty()
                select new { c, LastOrderID = (int?)g!.LastOrderID },
            ss =>
                from c in ss.Set<Customer>().Where(c => c.CustomerID.StartsWith("A"))
                join a in ss.Set<Order>().GroupBy(o => o.CustomerID)
                        .Where(g => g.Count() > 5)
                        .Select(g => new { CustomerID = g.Key, LastOrderID = g.Max(o => o.OrderID) })
                    on c.CustomerID equals a.CustomerID into grouping
                from g in grouping.DefaultIfEmpty()
                select new { c, LastOrderID = g != null ? g.LastOrderID : (int?)null },
            elementSorter: r => r.c.CustomerID);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Join_GroupBy_Aggregate_in_subquery(bool async)
        => AssertQuery(
            async,
            ss =>
                from o in ss.Set<Order>().Where(o => o.OrderID < 10400)
                join i in from c in ss.Set<Customer>()
                          join a in ss.Set<Order>().GroupBy(o => o.CustomerID)
                                  .Where(g => g.Count() > 5)
                                  .Select(g => new { CustomerID = g.Key, LastOrderID = g.Max(o => o.OrderID) })
                              on c.CustomerID equals a.CustomerID
                          select new { c, a.LastOrderID }
                    on o.CustomerID equals i.c.CustomerID
                select new
                {
                    o,
                    i.c,
                    i.c.CustomerID
                });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Join_GroupBy_Aggregate_on_key(bool async)
        => AssertQuery(
            async,
            ss =>
                (from c in ss.Set<Customer>()
                 join a in ss.Set<Order>().GroupBy(o => o.CustomerID)
                         .Where(g => g.Count() > 5)
                         .Select(g => new { g.Key, LastOrderID = g.Max(o => o.OrderID) })
                     on c.CustomerID equals a.Key
                 select new { c, a.LastOrderID }),
            e => e.c.CustomerID);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_with_result_selector(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(
                o => o.CustomerID, (k, g) =>
                    new
                    {
                        // ReSharper disable once PossibleMultipleEnumeration
                        Sum = g.Sum(o => o.OrderID),
                        // ReSharper disable once PossibleMultipleEnumeration
                        Min = g.Min(o => o.OrderID),
                        // ReSharper disable once PossibleMultipleEnumeration
                        Max = g.Max(o => o.OrderID),
                        // ReSharper disable once PossibleMultipleEnumeration
                        Avg = g.Average(o => o.OrderID)
                    }),
            e => e.Min + " " + e.Max);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Sum_constant(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID).Select(g => g.Sum(e => 1)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Sum_constant_cast(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID).Select(g => g.Sum(e => 1L)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Distinct_GroupBy_OrderBy_key(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().Distinct()
                .GroupBy(o => o.CustomerID)
                .OrderBy(o => o.Key)
                .Select(g => new { g.Key, c = g.Count() }),
            assertOrder: true);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Select_nested_collection_with_groupby(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().Where(c => c.CustomerID.StartsWith("F"))
                .OrderBy(c => c.CustomerID)
                .Select(c => c.Orders.Any()
                    ? c.Orders.GroupBy(o => o.OrderID).Select(g => g.Key).ToArray()
                    : Array.Empty<int>()),
            assertOrder: true,
            elementAsserter: (e, a) => Assert.True(e.OrderBy(x => x).SequenceEqual(a.OrderBy(x => x))));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Select_uncorrelated_collection_with_groupby_works(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .OrderBy(c => c.CustomerID)
                .Where(c => c.CustomerID.StartsWith("A"))
                .Select(c => ss.Set<Order>().GroupBy(o => o.OrderID).Select(g => g.Key).ToArray()),
            assertOrder: true,
            elementAsserter: (e, a) => AssertCollection(e, a));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Select_uncorrelated_collection_with_groupby_multiple_collections_work(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .Where(c => c.CustomerID!.StartsWith("A"))
                .Select(c => c.Customer!.City)
                .Select(c => new
                {
                    c1 = ss.Set<Product>().GroupBy(p => p.ProductID).Select(g => g.Key).ToArray(),
                    c2 = ss.Set<Product>().GroupBy(p => p.ProductID).Select(g => g.Count()).ToArray()
                }),
            assertOrder: true,
            elementAsserter: (e, a) =>
            {
                AssertCollection(e.c1, a.c1);
                AssertCollection(e.c2, a.c2);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Select_GroupBy_All(bool async)
        => AssertAll(
            async,
            ss => ss.Set<Order>().Select(o => new ProjectedType { Order = o.OrderID, Customer = o.CustomerID })
                .GroupBy(a => a.Customer),
            a => a.Key == "ALFKI");

    private class ProjectedType
    {
        public int Order { get; set; }
        public string? Customer { get; set; }

        private bool Equals(ProjectedType other)
            => Equals(Order, other.Order);

        public override bool Equals(object? obj)
            => obj is not null
                && (ReferenceEquals(this, obj)
                    || (obj.GetType() == GetType()
                        && Equals((ProjectedType)obj)));

        // ReSharper disable once NonReadonlyMemberInGetHashCode
        public override int GetHashCode()
            => Order.GetHashCode();
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_multiple_Count_with_predicate(bool async)
        => AssertQuery(
            async,
            ss => from o in ss.Set<Order>()
                  group o by new { o.CustomerID }
                  into g
                  select new
                  {
                      g.Key,
                      All = g.Count(),
                      TenK = g.Count(e => e.OrderID < 11000),
                      EleventK = g.Count(e => e.OrderID < 12000)
                  },
            elementSorter: e => e.Key.CustomerID);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_multiple_Sum_with_conditional_projection(bool async)
        => AssertQuery(
            async,
            ss => from o in ss.Set<Order>()
                  group o by new { o.CustomerID }
                  into g
                  select new
                  {
                      g.Key,
                      TenK = g.Sum(e => e.OrderID < 11000 ? e.OrderID : 0),
                      EleventK = g.Sum(e => e.OrderID >= 11000 ? e.OrderID : 0)
                  },
            elementSorter: e => e.Key.CustomerID);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Key_as_part_of_element_selector(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(
                    o => o.OrderID, o => new { o.OrderID, o.OrderDate })
                .Select(g => new
                {
                    g.Key,
                    Avg = g.Average(e => e.OrderID),
                    Max = g.Max(o => o.OrderDate)
                }));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_composite_Key_as_part_of_element_selector(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(
                    o => new { o.OrderID, o.CustomerID }, o => new { o.OrderID, o.OrderDate })
                .Select(g => new
                {
                    g.Key,
                    Avg = g.Average(e => e.OrderID),
                    Max = g.Max(o => o.OrderDate)
                }));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_with_order_by_skip_and_another_order_by(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>()
                .OrderBy(o => o.CustomerID)
                .ThenBy(o => o.OrderID)
                .Skip(80)
                .OrderBy(o => o.CustomerID)
                .ThenBy(o => o.OrderID)
                .GroupBy(o => o.CustomerID)
                .Select(g => g.Sum(o => o.OrderID))
        );

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_Select_Count_with_predicate(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID).Select(g => g.Count(o => o.OrderID < 10300)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_Select_LongCount_with_predicate(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID).Select(g => g.LongCount(o => o.OrderID < 10300)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_Select_Where_not_null_Count(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().GroupBy(c => c.Country).Select(g => new { g.Key, Count = g.Where(c => c.Region != null).Count() }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_Select_Where_not_null_Any(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().GroupBy(c => c.Country).Select(g => new { g.Key, Any = g.Where(c => c.Region != null).Any() }),
            elementSorter: e => e.Key);

    // The predicate holds for every customer, so All must be true for every country; were the null check on the grouping element
    // to replace the count of rows failing the predicate, All would instead come out false for every country with a region.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_Select_Where_not_null_All(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .GroupBy(c => c.Country)
                .Select(g => new { g.Key, All = g.Where(c => c.Region != null).All(c => c.CustomerID != "ZZZZZ") }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_Select_Count_with_not_null_predicate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().GroupBy(c => c.Country).Select(g => new { g.Key, Count = g.Count(c => c.Region != null) }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_Select_LongCount_with_HasValue_predicate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID).Select(g => new { g.Key, Count = g.LongCount(o => o.OrderDate.HasValue) }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_Select_Select_Count_with_not_null_predicate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .GroupBy(c => c.Country)
                .Select(g => new { g.Key, Count = g.Select(c => c.Fax).Count(f => f != null) }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_Select_Select_Distinct_Count_with_not_null_predicate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .GroupBy(c => c.Country)
                .Select(g => new { g.Key, Count = g.Select(c => c.Region).Distinct().Count(r => r != null) }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_Select_Distinct_Count_over_nullable_column(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .GroupBy(c => c.Country)
                .Select(g => new
                {
                    g.Key,
                    Count = g.Select(c => c.Region).Distinct().Count(),
                    LongCount = g.Select(c => c.Region).Distinct().LongCount()
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_Select_Distinct_Count_over_nullable_column_with_predicate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .GroupBy(c => c.Country)
                .Select(g => new
                {
                    g.Key,
                    Count = g.Select(c => c.Region).Distinct().Count(r => r != "WA"),
                    LongCount = g.Where(c => c.City != "London").Select(c => c.Region).Distinct().LongCount()
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_Select_Distinct_Count_over_non_nullable_expression(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .GroupBy(c => c.Country)
                .Select(g => new
                {
                    g.Key,
                    Coalesced = g.Select(c => c.Region ?? "unknown").Distinct().Count(),
                    Conditional = g.Select(c => c.Region == null ? "none" : "some").Distinct().LongCount(),
                    NotNullFiltered = g.Where(c => c.Region != null && c.City != "London").Select(c => c.Region).Distinct().Count()
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_Select_Count_with_not_null_and_other_predicate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .GroupBy(c => c.Country)
                .Select(g => new { g.Key, Count = g.Count(c => c.Region != null && c.City != "London") }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_Select_Count_with_not_null_predicate_over_function(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .GroupBy(c => c.Country)
                .Select(g => new { g.Key, Count = g.Count(c => c.Region!.ToUpper() != null) }),
            ss => ss.Set<Customer>()
                .GroupBy(c => c.Country)
                .Select(g => new { g.Key, Count = g.Count(c => c.Region != null) }),
            elementSorter: e => e.Key);

    // Count counts elements rather than values, so a customer with a region and no fax is still counted.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Property_Select_Where_not_null_Select_other_column_Count(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .GroupBy(c => c.Country)
                .Select(g => new { g.Key, Count = g.Where(c => c.Region != null).Select(c => c.Fax).Count() }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_orderby_projection_with_coalesce_operation(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .GroupBy(c => c.City)
                .OrderByDescending(x => x.Count())
                .ThenBy(x => x.Key)
                .Select(x => new { Locality = x.Key ?? "Unknown", Count = x.Count() }));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_let_orderby_projection_with_coalesce_operation(bool async)
        // Select with grouping. Issue #18923.
        => AssertTranslationFailedWithDetails(
            () => AssertQuery(
                async,
                ss => ss.Set<Customer>()
                    .GroupBy(c => c.City)
                    .Select(g => new { citiesCount = g.Count(), g })
                    .OrderByDescending(x => x.citiesCount)
                    .ThenBy(x => x.g.Key)
                    .Select(x => new { Locality = x.g.Key ?? "Unknown", Count = x.citiesCount })),
            CoreStrings.QuerySelectContainsGrouping);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Min_Where_optional_relationship(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.Customer!.CustomerID)
                .Select(g => new { g.Key, Count = g.Count() })
                .Where(x => x.Count != 2));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Min_Where_optional_relationship_2(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.Customer!.CustomerID)
                .Select(g => new { g.Key, Count = g.Count() })
                .Where(x => x.Count < 2 || x.Count > 2));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_over_a_subquery(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.CustomerID)
                .Select(g => new { g.Key, Count = (from c in ss.Set<Customer>() where c.CustomerID == g.Key select c).Count() }),
            elementSorter: e => e.Key,
            elementAsserter: (e, a) =>
            {
                AssertEqual(e.Key, a.Key);
                AssertEqual(e.Count, a.Count);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_join_with_grouping_key(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.CustomerID)
                .Select(g => new { g.Key, Count = g.Count() })
                .Join(ss.Set<Customer>(), o => o.Key, c => c.CustomerID, (o, c) => new { c, o.Count }),
            elementSorter: a => a.c.CustomerID,
            elementAsserter: (e, a) =>
            {
                AssertEqual(e.c, a.c);
                AssertEqual(e.Count, a.Count);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Select_Entire_Entity_Where(bool async) // #31209
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID)
                .Select(a => a.First())
                .Where(x => x.EmployeeID == 6u));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Select_Entire_Entity_Where_Select(bool async) // #31209
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(x => x.OrderID)
                .Select(x => x.First())
                .Where(x => x.OrderID > 10)
                .Select(r => r.EmployeeID));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Select_Entire_Entity_Select(bool async) // #31209
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(x => x.OrderID)
                .Select(x => x.First())
                .Select(r => r.EmployeeID));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Select_Entire_Entity_Order(bool async) // #31209
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID)
                .Select(a => a.First())
                .OrderBy(x => x.EmployeeID)
                .ThenBy(x => x.OrderID),
            assertOrder: true);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Select_Anonymous_Type_With_Entire_Entity(bool async) // #31209
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID)
                .Select(g => new
                {
                    g.Key,
                    Item = g.OrderByDescending(x => x.OrderDate).FirstOrDefault(),
                }).Where(x => x.Item != null));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Select_Entire_Entity_FirstOrDefault_Where(bool async) // #31209
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID)
                .Select(g => g.OrderByDescending(o => o.OrderDate).FirstOrDefault())
                .Where(r => r!.EmployeeID == 5u));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_ResultSelector_Entire_Entity_Where(bool async) // #31209
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(
                    o => o.CustomerID,
                    (k, es) => es.OrderByDescending(o => o.OrderDate).First())
                .Where(r => r.EmployeeID == 6u));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Select_Entire_Entity_GroupBy(bool async) // #31209
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => new { o.CustomerID, o.EmployeeID })
                .Select(g => g.First())
                .GroupBy(o => o.EmployeeID)
                .Select(g2 => new { g2.Key, Count = g2.Count() }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Select_Entire_Entity_composite_key_Select(bool async) // #26748
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => new { o.CustomerID, o.EmployeeID })
                .Select(g => g.First())
                .Select(p => p.OrderID));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Select_Entire_Entity_OrderBy_navigation(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID)
                .Select(g => g.OrderBy(o => o.OrderID).First())
                .OrderBy(o => o.Customer!.City)
                .ThenBy(o => o.OrderID)
                // Identity projection: the ordering by City is collation-sensitive, so the order
                // itself is not asserted across providers.
                .Select(o => o));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Select_Entire_Entity_Select_navigation_member(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID)
                .Select(g => g.OrderBy(o => o.OrderID).First())
                .Select(o => new { o.OrderID, o.Customer!.City }));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Select_Entire_Entity_Where_navigation(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID)
                .Select(g => g.OrderBy(o => o.OrderID).First())
                .Where(o => o.Customer!.City == "London"));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Select_Entire_Entity_Select_referenced_twice(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID)
                .Select(g => g.OrderBy(o => o.OrderID).First())
                .Select(o => new { First = o, Second = o }));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Select_Entire_Entity_Join(bool async) // #28125
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID)
                .Select(g => g.OrderBy(o => o.OrderID).First())
                .Join(
                    ss.Set<Customer>(),
                    o => o.CustomerID,
                    c => c.CustomerID,
                    (o, c) => new { o.OrderID, c.City }));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_join_with_group_result(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.CustomerID, e => e.OrderDate)
                .Select(g => new { g.Key, LastOrderDate = g.Max() })
                .Join(ss.Set<Order>(), o => o, i => new { Key = i.CustomerID, LastOrderDate = i.OrderDate }, (_, x) => x));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_from_right_side_of_join(bool async)
        => AssertQuery(
            async,
            ss => (from c in ss.Set<Customer>()
                   join o in ss.Set<Order>().GroupBy(i => i.CustomerID).Select(e => new { e.Key, Max = e.Max(i => i.OrderDate) })
                       on c.CustomerID equals o.Key
                   select new { c, o.Max })
                .OrderBy(e => e.Max)
                .ThenBy(c => c.c.CustomerID)
                .Skip(10)
                .Take(10),
            assertOrder: true,
            elementAsserter: (e, a) =>
            {
                AssertEqual(e.c, a.c);
                AssertEqual(e.Max, a.Max);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_join_another_GroupBy_aggregate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.CustomerID)
                .Select(g => new { g.Key, Total = g.Count() })
                .Join(
                    ss.Set<Order>().Where(o => o.OrderDate!.Value.Year == 1997)
                        .GroupBy(o => o.CustomerID)
                        .Select(g => new { g.Key, ThatYear = g.Count() }),
                    o => o.Key,
                    i => i.Key,
                    (o, i) => new
                    {
                        o.Key,
                        o.Total,
                        i.ThatYear
                    }),
            elementSorter: o => o.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_after_skip_0_take_0(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .Skip(0)
                .Take(0)
                .GroupBy(o => o.CustomerID)
                .Select(g => new { g.Key, Total = g.Count() }),
            assertEmpty: true);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_skip_0_take_0_aggregate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .Where(e => e.OrderID > 10500)
                .GroupBy(o => o.CustomerID)
                .Skip(0)
                .Take(0)
                .Select(g => new { g.Key, Total = g.Count() }),
            assertEmpty: true);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_followed_another_GroupBy_aggregate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => new { o.CustomerID, o.OrderDate!.Value.Year })
                .Select(g => new { g.Key.CustomerID, g.Key.Year })
                .GroupBy(e => e.CustomerID)
                .Select(g => new { g.Key, Count = g.Count() }),
            elementSorter: o => o.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task GroupBy_aggregate_SelectMany(bool async)
    {
        var message = (await Assert.ThrowsAsync<InvalidOperationException>(() => AssertQuery(
            async,
            ss => from o in ss.Set<Order>()
                  group o by o.CustomerID
                  into g
                  let id = g.Min(x => x.OrderID)
                  from o in ss.Set<Order>()
                  where o.OrderID == id
                  select o))).Message;

        Assert.Contains(
            CoreStrings.TranslationFailedWithDetails("", CoreStrings.QuerySelectContainsGrouping)[21..],
            message);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_without_selectMany_selecting_first(bool async)
        => AssertQuery(
            async,
            ss => from id in
                      from o in ss.Set<Order>()
                      group o by o.CustomerID
                      into g
                      select g.Min(x => x.OrderID)
                  from o in ss.Set<Order>()
                  where o.OrderID == id
                  select o);

    [Theory(Skip = "Issue#27480"), MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_left_join_GroupBy_aggregate_left_join(bool async)
        => AssertQuery(
            async,
            ss => from c1 in ss.Set<Customer>()
                  from c2 in (from c in ss.Set<Customer>()
                              from oc1 in ss.Set<Order>()
                                  .GroupBy(o => o.CustomerID, (o, g) => new { CustomerID = o, Count = (int?)g.Count() })
                                  .Where(x => x.CustomerID == c.CustomerID).DefaultIfEmpty()
                              group new { c.CustomerID, oc1.Count } by c.CustomerID
                              into g
                              select new { CustomerID = g.Key, Count = g.Sum(int? (x) => x.Count) })
                      .Where(x => x.CustomerID == c1.CustomerID)
                      .DefaultIfEmpty()
                  select new
                  {
                      c1.CustomerID,
                      c1.City,
                      c2.Count
                  },
            ss => from c1 in ss.Set<Customer>()
                  from c2 in (from c in ss.Set<Customer>()
                              from oc1 in ss.Set<Order>()
                                  .GroupBy(o => o.CustomerID, (o, g) => new { CustomerID = o, Count = (int?)g.Count() })
                                  .Where(x => x.CustomerID == c.CustomerID).DefaultIfEmpty()
                              group new { c.CustomerID, Count = oc1.MaybeScalar(e => e.Count) } by c.CustomerID
                              into g
                              select new { CustomerID = g.Key, Count = g.Sum(int? (x) => x.Count) })
                      .Where(x => x.CustomerID == c1.CustomerID)
                      .DefaultIfEmpty()
                  select new
                  {
                      c1.CustomerID,
                      c1.City,
                      c2.Count
                  },
            elementSorter: e => e.CustomerID,
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.CustomerID, a.CustomerID);
                Assert.Equal(e.City, a.City);
                Assert.Equal(e.Count, a.Count);
            });

    #endregion

    #region GroupByAggregateChainComposition

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Where_Average(bool async)
        => AssertQueryScalar(
            async,
            ss => from o in ss.Set<Order>()
                  group o by new { o.CustomerID }
                  into g
                  select g.Where(e => e.OrderID < 10300).Select(e => (int?)e.OrderID).Average());

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Where_Count(bool async)
        => AssertQueryScalar(
            async,
            ss => from o in ss.Set<Order>()
                  group o by new { o.CustomerID }
                  into g
                  select g.Where(e => e.OrderID < 10300).Count());

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Where_LongCount(bool async)
        => AssertQueryScalar(
            async,
            ss => from o in ss.Set<Order>()
                  group o by new { o.CustomerID }
                  into g
                  select g.Where(e => e.OrderID < 10300).LongCount());

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Where_Max(bool async)
        => AssertQueryScalar(
            async,
            ss => from o in ss.Set<Order>()
                  group o by new { o.CustomerID }
                  into g
                  select g.Where(e => e.OrderID < 10300).Select(e => (int?)e.OrderID).Max());

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Where_Min(bool async)
        => AssertQueryScalar(
            async,
            ss => from o in ss.Set<Order>()
                  group o by new { o.CustomerID }
                  into g
                  select g.Where(e => e.OrderID < 10300).Select(e => (int?)e.OrderID).Min());

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Where_Sum(bool async)
        => AssertQueryScalar(
            async,
            ss => from o in ss.Set<Order>()
                  group o by new { o.CustomerID }
                  into g
                  select g.Where(e => e.OrderID < 10300).Select(e => e.OrderID).Sum());

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Where_Count_with_predicate(bool async)
        => AssertQueryScalar(
            async,
            ss => from o in ss.Set<Order>()
                  group o by new { o.CustomerID }
                  into g
                  select g.Where(e => e.OrderID < 10300).Count(e => e.OrderDate.HasValue && e.OrderDate.Value.Year == 1997));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Where_Where_Count(bool async)
        => AssertQueryScalar(
            async,
            ss => from o in ss.Set<Order>()
                  group o by new { o.CustomerID }
                  into g
                  select g.Where(e => e.OrderID < 10300).Where(e => e.OrderDate.HasValue && e.OrderDate.Value.Year == 1997).Count());

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Where_Select_Where_Count(bool async)
        => AssertQueryScalar(
            async,
            ss => from o in ss.Set<Order>()
                  group o by new { o.CustomerID }
                  into g
                  select g.Where(e => e.OrderID < 10300).Select(e => e.OrderDate).Where(e => e.HasValue && e.Value.Year == 1997)
                      .Count());

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Where_Select_Where_Select_Min(bool async)
        => AssertQueryScalar(
            async,
            ss => from o in ss.Set<Order>()
                  group o by new { o.CustomerID }
                  into g
                  select g.Where(e => e.OrderID < 10300)
                      .Select(e => new { e.OrderID, e.OrderDate })
                      .Where(e => e.OrderDate.HasValue && e.OrderDate.Value.Year == 1997)
                      .Select(e => (int?)e.OrderID).Min());

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_multiple_Sum_with_Select_conditional_projection(bool async)
        => AssertQuery(
            async,
            ss => from o in ss.Set<Order>()
                  group o by new { o.CustomerID }
                  into g
                  select new
                  {
                      g.Key,
                      TenK = g.Select(e => e.OrderID < 11000 ? e.OrderID : 0).Sum(),
                      EleventK = g.Select(e => e.OrderID >= 11000 ? e.OrderID : 0).Sum()
                  },
            elementSorter: e => e.Key.CustomerID);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task LongCount_after_GroupBy_aggregate(bool async)
        => AssertSingleResult(
            async,
            ss => (from o in ss.Set<Order>()
                   group o by new { o.CustomerID }
                   into g
                   select g.Where(e => e.OrderID < 10300).Count()).LongCount(),
            ss => (from o in ss.Set<Order>()
                   group o by new { o.CustomerID }
                   into g
                   select g.Where(e => e.OrderID < 10300).Count()).LongCountAsync(default));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Select_Distinct_aggregate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.CustomerID)
                .Select(g =>
                    new
                    {
                        g.Key,
                        Average = g.Select(e => e.OrderID).Distinct().Average(),
                        Count = g.Select(e => e.EmployeeID).Distinct().Count(),
                        LongCount = g.Select(e => e.EmployeeID).Distinct().LongCount(),
                        Max = g.Select(e => e.OrderDate).Distinct().Max(),
                        Min = g.Select(e => e.OrderDate).Distinct().Min(),
                        Sum = g.Select(e => e.OrderID).Distinct().Sum(),
                    }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_group_Distinct_Select_Distinct_aggregate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.CustomerID)
                .Select(g =>
                    new
                    {
                        g.Key,
                        Max = g.Distinct().Select(e => e.OrderDate).Distinct().Max(),
                    }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_group_Where_Select_Distinct_aggregate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.CustomerID)
                .Select(g =>
                    new
                    {
                        g.Key,
                        Max = g.Where(e => e.OrderDate.HasValue).Select(e => e.OrderDate).Distinct().Max(),
                    }),
            elementSorter: e => e.Key);

    #endregion

    #region FinalGroupBy

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Final_GroupBy_property_entity(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().GroupBy(c => c.City),
            elementSorter: e => e.Key,
            elementAsserter: (e, a) => AssertGrouping(e, a));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Final_GroupBy_entity(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().Where(e => e.OrderID < 10500).GroupBy(c => c.Customer),
            elementSorter: e => e.Key!.CustomerID,
            elementAsserter: (e, a) => AssertGrouping(e, a));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Final_GroupBy_property_entity_non_nullable(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<OrderDetail>().Where(e => e.OrderID < 10500).GroupBy(c => c.OrderID),
            elementSorter: e => e.Key,
            elementAsserter: (e, a) => AssertGrouping(e, a));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Final_GroupBy_property_entity_by_identifier(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().Where(e => e.OrderID < 10300).GroupBy(o => o.OrderID),
            elementSorter: e => e.Key,
            elementAsserter: (e, a) => AssertGrouping(e, a));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Final_GroupBy_property_anonymous_type(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().Select(e => new
            {
                e.City,
                e.ContactName,
                e.ContactTitle
            }).GroupBy(c => c.City),
            elementSorter: e => e.Key,
            elementAsserter: (e, a) => AssertGrouping(
                e, a,
                elementSorter: i => (i.ContactName, i.ContactTitle),
                elementAsserter: (ee, aa) =>
                {
                    AssertEqual(ee.City, aa.City);
                    AssertEqual(ee.ContactName, aa.ContactName);
                    AssertEqual(ee.ContactTitle, aa.ContactTitle);
                }));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Final_GroupBy_multiple_properties_entity(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().GroupBy(c => new { c.City, c.Region }),
            elementSorter: e => (e.Key.City, e.Key.Region),
            elementAsserter: (e, a) => AssertGrouping(
                e, a,
                keyAsserter: (ee, aa) =>
                {
                    AssertEqual(ee.City, aa.City);
                    AssertEqual(ee.Region, aa.Region);
                }));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Final_GroupBy_complex_key_entity(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().GroupBy(c => new { c.City, Inner = new { c.Region, Constant = 1 } }),
            elementSorter: e => (e.Key.City, e.Key.Inner.Region),
            elementAsserter: (e, a) => AssertGrouping(
                e, a,
                keyAsserter: (ee, aa) =>
                {
                    AssertEqual(ee.City, aa.City);
                    AssertEqual(ee.Inner.Region, aa.Inner.Region);
                    AssertEqual(ee.Inner.Constant, aa.Inner.Constant);
                }));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Final_GroupBy_nominal_type_entity(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().GroupBy(c => new RandomClass { City = c.City, Constant = 1 }),
            ss => ss.Set<Customer>().GroupBy(c => new RandomClass { City = c.City, Constant = 1 }, new RandomClassEqualityComparer()),
            elementSorter: e => e.Key.City,
            elementAsserter: (e, a) => AssertGrouping(e, a, keyAsserter: (ee, aa) => AssertEqual(ee.City, aa.City)));

    protected class RandomClass
    {
        public string? City { get; set; }
        public int Constant { get; set; }
    }

    protected class RandomClassEqualityComparer : IEqualityComparer<RandomClass>
    {
        public bool Equals(RandomClass? x, RandomClass? y)
            => x is not null && y is not null && x.City == y.City && x.Constant == y.Constant;

        public int GetHashCode([DisallowNull] RandomClass obj)
            => HashCode.Combine(obj.City, obj.Constant);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Final_GroupBy_property_anonymous_type_element_selector(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().GroupBy(c => c.City, e => new { e.ContactName, e.ContactTitle }),
            elementSorter: e => e.Key,
            elementAsserter: (e, a) => AssertGrouping(
                e, a,
                elementSorter: i => (i.ContactName, i.ContactTitle),
                elementAsserter: (ee, aa) =>
                {
                    AssertEqual(ee.ContactName, aa.ContactName);
                    AssertEqual(ee.ContactTitle, aa.ContactTitle);
                }));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Final_GroupBy_property_entity_Include_collection(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().Where(c => c.Country == "USA").Include(c => c.Orders).GroupBy(c => c.City),
            elementSorter: e => e.Key,
            elementAsserter: (e, a) => AssertGrouping(
                e, a,
                elementAsserter: (ee, aa) => AssertInclude(ee, aa, new ExpectedInclude<Customer>(c => c.Orders))));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Final_GroupBy_property_entity_projecting_collection(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().Where(c => c.Country == "USA").Select(c => new { c.City, c.Orders }).GroupBy(c => c.City),
            elementSorter: e => e.Key,
            elementAsserter: (e, a) => AssertGrouping(
                e, a,
                elementSorter: ee => ee.City,
                elementAsserter: (ee, aa) =>
                {
                    AssertEqual(ee.City, aa.City);
                    AssertCollection(ee.Orders, aa.Orders);
                }));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Final_GroupBy_property_entity_projecting_collection_composed(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().Where(c => c.Country == "USA")
                .Select(c => new { c.City, Orders = c.Orders.Where(o => o.OrderID < 11000) })
                .GroupBy(c => c.City),
            elementSorter: e => e.Key,
            elementAsserter: (e, a) => AssertGrouping(
                e, a,
                elementSorter: ee => ee.City,
                elementAsserter: (ee, aa) =>
                {
                    AssertEqual(ee.City, aa.City);
                    AssertCollection(ee.Orders, aa.Orders);
                }));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Final_GroupBy_property_entity_projecting_collection_and_single_result(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().Where(c => c.Country == "USA")
                .Select(c => new
                {
                    c.City,
                    Orders = c.Orders.Where(o => o.OrderID < 11000),
                    LastOrder = c.Orders.OrderByDescending(o => o.OrderDate).FirstOrDefault()
                })
                .GroupBy(c => c.City),
            elementSorter: e => e.Key,
            elementAsserter: (e, a) => AssertGrouping(
                e, a,
                elementSorter: ee => ee.City,
                elementAsserter: (ee, aa) =>
                {
                    AssertEqual(ee.City, aa.City);
                    AssertCollection(ee.Orders, aa.Orders);
                    AssertEqual(ee.LastOrder, aa.LastOrder);
                }));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Final_GroupBy_TagWith(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().TagWith("foo").GroupBy(c => c.City),
            elementSorter: e => e.Key,
            elementAsserter: (e, a) => AssertGrouping(e, a));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Final_GroupBy_nullable_value_type_key(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Employee>().GroupBy(e => e.ReportsTo),
            elementSorter: e => e.Key,
            elementAsserter: (e, a) => AssertGrouping(e, a));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Final_GroupBy_nullable_cast_over_optional_navigation(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Employee>().GroupBy(e => (uint?)e.Manager!.EmployeeID),
            elementSorter: e => e.Key,
            elementAsserter: (e, a) => AssertGrouping(e, a));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Final_GroupBy_anonymous_key_with_nullable_value_type(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Employee>().GroupBy(e => new { e.ReportsTo }),
            elementSorter: e => e.Key.ReportsTo,
            elementAsserter: (e, a) => AssertGrouping(e, a));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Final_GroupBy_composite_key_with_nullable_value_type(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Employee>().GroupBy(e => new { e.ReportsTo, e.Country }),
            elementSorter: e => (e.Key.ReportsTo, e.Key.Country),
            elementAsserter: (e, a) => AssertGrouping(e, a));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Final_GroupBy_nullable_value_type_key_as_object(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Employee>().GroupBy(e => (object?)e.ReportsTo),
            elementSorter: e => (uint?)e.Key,
            elementAsserter: (e, a) => AssertGrouping(e, a));

    #endregion

    #region GroupByWithoutAggregate

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Where_with_grouping_result(bool async)
        => AssertTranslationFailed(() => AssertQuery(
            async,
            ss => ss.Set<Customer>().GroupBy(c => c.City).Where(e => e.Key!.StartsWith("s"))));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_OrderBy_with_grouping_result(bool async)
        => AssertTranslationFailed(() => AssertQuery(
            async,
            ss => ss.Set<Customer>().GroupBy(c => c.City).OrderBy(e => e.Key),
            assertOrder: true));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_SelectMany(bool async)
        => AssertTranslationFailed(() => AssertQuery(
            async,
            ss => ss.Set<Customer>().GroupBy(c => c.City).SelectMany(g => g)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task OrderBy_GroupBy_SelectMany(bool async)
        => AssertTranslationFailed(() => AssertQuery(
            async,
            ss => ss.Set<Order>().OrderBy(o => o.OrderID)
                .GroupBy(o => o.CustomerID)
                .SelectMany(g => g)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task OrderBy_GroupBy_SelectMany_shadow(bool async)
        => AssertTranslationFailed(() => AssertQuery(
            async,
            ss => ss.Set<Employee>().OrderBy(e => e.EmployeeID)
                .GroupBy(e => e.EmployeeID)
                .SelectMany(g => g)
                .Select(g => EF.Property<string>(g, "Title"))));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_with_orderby_take_skip_distinct_followed_by_group_key_projection(bool async)
        => AssertTranslationFailed(() => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID).OrderBy(g => g.Key).Take(5).Skip(3).Distinct().Select(g => g.Key),
            assertOrder: true));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Distinct(bool async)
        => AssertTranslationFailed(() => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID).Distinct().Select(g => g.Key)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_complex_key_without_aggregate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.Customer!.CustomerID!.Substring(0, 1))
                .Select(g => new { g.Key, Count = g.Skip(1).Take(2) }),
            elementSorter: e => (e.Key, e.Count),
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.Key, a.Key);
                AssertCollection(e.Count, a.Count);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_selecting_grouping_key_list(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID).Select(g => new { g.Key, Data = g.Select(e => e.CustomerID).ToList() }),
            elementSorter: e => e.Key,
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.Key, a.Key);
                AssertCollection(e.Data, a.Data);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_selecting_grouping_element_list(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID).Select(g => g.Select(e => e.OrderID).ToList()),
            elementSorter: e => string.Join(",", e.OrderBy(id => id)),
            elementAsserter: (e, a) => AssertCollection(e, a));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_selecting_grouping_element_array_with_key(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID).Select(g => new { g.Key, Orders = g.Select(e => e.OrderID).ToArray() }),
            elementSorter: e => e.Key,
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.Key, a.Key);
                AssertCollection(e.Orders, a.Orders);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_with_element_selector_selecting_grouping_element_list(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID, o => o.OrderID).Select(g => g.ToList()),
            elementSorter: e => string.Join(",", e.OrderBy(id => id)),
            elementAsserter: (e, a) => AssertCollection(e, a));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_selecting_grouping_element_list_with_aggregate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID)
                .Select(g => new
                {
                    g.Key,
                    Count = g.Count(),
                    Orders = g.Select(e => e.OrderID).ToList()
                }),
            elementSorter: e => e.Key,
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.Key, a.Key);
                Assert.Equal(e.Count, a.Count);
                AssertCollection(e.Orders, a.Orders);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_nullable_key_selecting_grouping_element_list_with_aggregate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().GroupBy(c => c.Region)
                .Select(g => new
                {
                    g.Key,
                    Count = g.Count(),
                    Customers = g.Select(c => c.CustomerID).ToList()
                }),
            elementSorter: e => e.Key,
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.Key, a.Key);
                Assert.Equal(e.Count, a.Count);
                AssertCollection(e.Customers, a.Customers);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_selecting_filtered_grouping_element_list(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID)
                .Select(g => g.Where(e => e.OrderID > 10500).Select(e => e.OrderID).ToList()),
            elementSorter: e => string.Join(",", e.OrderBy(id => id)),
            elementAsserter: (e, a) => AssertCollection(e, a));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_selecting_grouping_element_list_with_Take(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID).OrderBy(g => g.Key)
                .Select(g => g.Select(e => e.OrderID).ToList())
                .Take(5),
            elementAsserter: (e, a) => AssertCollection(e, a),
            assertOrder: true);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_with_result_selector_selecting_grouping_element_list(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(
                o => o.CustomerID,
                (key, elements) => new { Key = key, Orders = elements.Select(e => e.OrderID).ToList() }),
            elementSorter: e => e.Key,
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.Key, a.Key);
                AssertCollection(e.Orders, a.Orders);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Take_selecting_grouping_element_list(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID).OrderBy(g => g.Key).Take(5)
                .Select(g => g.Select(e => e.OrderID).ToList()),
            elementAsserter: (e, a) => AssertCollection(e, a),
            assertOrder: true);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Skip_selecting_grouping_element_list(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID).OrderBy(g => g.Key).Skip(85)
                .Select(g => g.Select(e => e.OrderID).ToList()),
            elementAsserter: (e, a) => AssertCollection(e, a),
            assertOrder: true);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Where_aggregate_selecting_grouping_element_list(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID).Where(g => g.Count() > 10)
                .Select(g => g.Select(e => e.OrderID).ToList()),
            elementSorter: e => string.Join(",", e.OrderBy(id => id)),
            elementAsserter: (e, a) => AssertCollection(e, a));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_OrderBy_aggregate_selecting_grouping_element_list(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().Where(o => o.CustomerID!.StartsWith("A")).GroupBy(o => o.CustomerID)
                .OrderBy(g => g.Count()).ThenBy(g => g.Key)
                .Select(g => g.Select(e => e.OrderID).ToList()),
            elementAsserter: (e, a) => AssertCollection(e, a),
            assertOrder: true);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_selecting_grouping_element_list_with_translated_key(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID)
                .Select(g => new { Key = g.Key!.ToUpper(), Orders = g.Select(e => e.OrderID).ToList() }),
            elementSorter: e => e.Key,
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.Key, a.Key);
                AssertCollection(e.Orders, a.Orders);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_selecting_grouping_element_list_with_converted_key(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<OrderDetail>().GroupBy(od => od.Quantity)
                .Select(g => new { Key = (int)g.Key, Orders = g.Select(od => od.OrderID).ToList() }),
            elementSorter: e => e.Key,
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.Key, a.Key);
                AssertCollection(e.Orders, a.Orders);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_selecting_grouping_element_list_with_nullable_converted_key(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Employee>().GroupBy(e => e.EmployeeID)
                .Select(g => new { Key = (uint?)g.Key, Employees = g.Select(e => e.EmployeeID).ToList() }),
            elementSorter: e => e.Key,
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.Key, a.Key);
                AssertCollection(e.Employees, a.Employees);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Select_GroupBy_SelectMany(bool async)
        // Entity equality. Issue #15938.
        => AssertTranslationFailed(() => AssertQuery(
            async,
            ss => ss.Set<Order>().Select(o => new ProjectedType { Order = o.OrderID, Customer = o.CustomerID })
                .GroupBy(p => p.Customer)
                .SelectMany(g => g),
            elementSorter: g => g.Order));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_nullable_value_type_key_Select_ToList(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Employee>().GroupBy(e => e.ReportsTo).Select(g => new { g.Key, Employees = g.ToList() }),
            elementSorter: e => e.Key,
            elementAsserter: (e, a) =>
            {
                AssertEqual(e.Key, a.Key);
                AssertCollection(e.Employees, a.Employees);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_nullable_value_type_key_Select_element_projection(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Employee>().GroupBy(e => e.ReportsTo).Select(g => g.Select(e => e.EmployeeID).ToList()),
            elementSorter: e => e.Min(),
            elementAsserter: (e, a) => AssertCollection(e, a));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_nullable_value_type_key_with_element_selector_Select_ToList(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Employee>().GroupBy(e => e.ReportsTo, e => e.EmployeeID).Select(g => new { g.Key, Ids = g.ToList() }),
            elementSorter: e => e.Key,
            elementAsserter: (e, a) =>
            {
                AssertEqual(e.Key, a.Key);
                AssertCollection(e.Ids, a.Ids);
            });

    #endregion

    #region GroupBySelectFirst

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Shadow(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Employee>().Where(e => EF.Property<string>(e, "Title") == "Sales Representative" && e.EmployeeID == 1)
                .GroupBy(e => EF.Property<string>(e, "Title"))
                .Select(g => EF.Property<string>(g.First(), "Title")));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Shadow2(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Employee>().Where(e => EF.Property<string>(e, "Title") == "Sales Representative" && e.EmployeeID == 1)
                .GroupBy(e => EF.Property<string>(e, "Title"))
                .Select(g => g.First()));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Shadow3(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Employee>().Where(e => e.EmployeeID == 1)
                .GroupBy(e => e.EmployeeID)
                .Select(g => EF.Property<string>(g.First(), "Title")));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_select_grouping_list(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .GroupBy(e => e.City)
                .Select(g => new { g.Key, List = g.ToList() }),
            elementSorter: e => e.Key,
            elementAsserter: (e, a) =>
            {
                AssertEqual(e.Key, a.Key);
                AssertCollection(e.List, a.List);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_select_grouping_array(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .GroupBy(e => e.City)
                .Select(g => new { g.Key, List = g.ToArray() }),
            elementSorter: e => e.Key,
            elementAsserter: (e, a) =>
            {
                AssertEqual(e.Key, a.Key);
                AssertCollection(e.List, a.List);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_select_grouping_list_ordered_by_key_descending(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.CustomerID)
                .OrderByDescending(g => g.Key)
                .Select(g => new { g.Key, List = g.Select(o => o.OrderID).ToList() }),
            assertOrder: true,
            elementAsserter: (e, a) =>
            {
                AssertEqual(e.Key, a.Key);
                AssertCollection(e.List, a.List, elementSorter: i => i);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_select_grouping_list_with_composite_key_ordered_out_of_key_order(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => new { o.CustomerID, o.EmployeeID })
                .OrderBy(g => g.Key.EmployeeID)
                .ThenByDescending(g => g.Key.CustomerID)
                .Select(g => new { g.Key, List = g.Select(o => o.OrderID).ToList() }),
            assertOrder: true,
            elementAsserter: (e, a) =>
            {
                AssertEqual(e.Key, a.Key);
                AssertCollection(e.List, a.List, elementSorter: i => i);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_select_grouping_composed_list(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .GroupBy(e => e.City)
                .Select(g => new { g.Key, List = g.Where(c => c.CustomerID.StartsWith("A")).ToList() }),
            elementSorter: e => e.Key,
            elementAsserter: (e, a) =>
            {
                AssertEqual(e.Key, a.Key);
                AssertCollection(e.List, a.List);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_select_grouping_composed_list_2(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .GroupBy(e => e.City)
                .Select(g => new { g.Key, List = g.OrderBy(c => c.CustomerID).ToList() }),
            elementSorter: e => e.Key,
            elementAsserter: (e, a) =>
            {
                AssertEqual(e.Key, a.Key);
                AssertCollection(e.List, a.List);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_nullable_key_Select_First_ordered(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .GroupBy(c => c.Region)
                .Select(g => g.OrderBy(c => c.CustomerID).First()));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_nullable_value_type_key_Select_FirstOrDefault_ordered(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Employee>()
                .GroupBy(e => e.ReportsTo)
                .Select(g => g.OrderByDescending(e => e.EmployeeID).FirstOrDefault()));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_nullable_key_Select_Key_and_First_ordered(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .GroupBy(c => c.Region)
                .Select(g => new { g.Key, Customer = g.OrderBy(c => c.City).ThenBy(c => c.CustomerID).First() }),
            elementSorter: e => e.Key,
            elementAsserter: (e, a) =>
            {
                AssertEqual(e.Key, a.Key);
                AssertEqual(e.Customer, a.Customer);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_nullable_key_Select_LastOrDefault_ordered(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .GroupBy(c => c.Region)
                .Select(g => g.OrderBy(c => c.CustomerID).LastOrDefault()));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_nullable_key_Select_MaxBy(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Employee>()
                .GroupBy(e => e.ReportsTo)
                .Select(g => g.MaxBy(e => e.EmployeeID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_nullable_key_Select_projected_First_ordered(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .GroupBy(c => c.Region)
                .Select(g => g.OrderBy(c => c.CustomerID).Select(c => new { c.CustomerID, c.City }).First()),
            elementSorter: e => e.CustomerID);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_nullable_key_with_element_selector_Select_First_ordered(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Employee>()
                .GroupBy(e => e.ReportsTo, e => new { e.EmployeeID, e.City })
                .Select(g => g.OrderBy(e => e.EmployeeID).First()),
            elementSorter: e => e.EmployeeID);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_nullable_key_with_result_selector_First_ordered(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Employee>()
                .GroupBy(e => e.ReportsTo, (key, employees) => new { key, Employee = employees.OrderBy(e => e.EmployeeID).First() }),
            elementSorter: e => e.key,
            elementAsserter: (e, a) =>
            {
                AssertEqual(e.key, a.key);
                AssertEqual(e.Employee, a.Employee);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_nullable_navigation_key_Select_First_ordered(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.Customer!.Region)
                .Select(g => g.OrderBy(o => o.OrderID).First()));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_nullable_composite_key_Select_First_ordered(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .GroupBy(c => new { c.Country, c.Region })
                .Select(g => new { g.Key.Country, g.Key.Region, Customer = g.OrderBy(c => c.CustomerID).First() }),
            elementSorter: e => (e.Country, e.Region),
            elementAsserter: (e, a) =>
            {
                AssertEqual(e.Country, a.Country);
                AssertEqual(e.Region, a.Region);
                AssertEqual(e.Customer, a.Customer);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Select_First_ordered_with_aggregate_in_inline_collection(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.CustomerID)
                .Select(g => new { g.Key, Order = g.OrderBy(o => o.OrderID).First(), HasTwo = new[] { g.Count(), 0 }.Contains(2) }),
            elementSorter: e => e.Key,
            elementAsserter: (e, a) =>
            {
                AssertEqual(e.Key, a.Key);
                AssertEqual(e.Order, a.Order);
                AssertEqual(e.HasTwo, a.HasTwo);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_composite_key_member_in_projected_First_ordered(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => new { o.CustomerID, o.EmployeeID })
                .Select(g => g.OrderBy(o => o.OrderID).Select(o => new { o.OrderID, g.Key.EmployeeID }).First()),
            elementSorter: e => e.OrderID);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task SelectMany_correlated_GroupBy_Select_First_ordered(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Where(c => c.CustomerID.StartsWith("A"))
                .SelectMany(c => c.Orders.GroupBy(o => o.EmployeeID).Select(g => g.OrderBy(o => o.OrderID).First())));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Select_First_ordered_composed(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.CustomerID)
                .Select(g => g.OrderByDescending(o => o.OrderDate).ThenBy(o => o.OrderID).First())
                .Where(o => o.EmployeeID == 4)
                .OrderBy(o => o.OrderID)
                .Take(5),
            assertOrder: true);

    #endregion

    #region GroupByEntityType

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_with_group_key_being_navigation(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<OrderDetail>()
                .GroupBy(od => od.Order)
                .Select(g => new { g.Key, Aggregate = g.Sum(od => od.OrderID) }),
            elementSorter: e => e.Key.OrderID,
            elementAsserter: (e, a) =>
            {
                AssertEqual(e.Key, a.Key);
                AssertEqual(e.Aggregate, a.Aggregate);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_with_group_key_being_nested_navigation(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<OrderDetail>()
                .GroupBy(od => od.Order.Customer)
                .Select(g => new { g.Key, Aggregate = g.Sum(od => od.OrderID) }),
            elementSorter: e => e.Key!.CustomerID,
            elementAsserter: (e, a) =>
            {
                AssertEqual(e.Key, a.Key);
                AssertEqual(e.Aggregate, a.Aggregate);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_with_group_key_being_navigation_with_entity_key_projection(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<OrderDetail>()
                .GroupBy(od => od.Order)
                .Select(g => g.Key));

    [Theory(Skip = "Issue#29014"), MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_with_group_key_being_navigation_with_complex_projection(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<OrderDetail>()
                .GroupBy(od => od.Order)
                .Select(g => new
                {
                    g.Key,
                    Id1 = g.Key!.CustomerID,
                    Id2 = g.Key.Customer!.CustomerID,
                    Id3 = g.Key.OrderID,
                    Aggregate = g.Sum(od => od.OrderID)
                }),
            elementSorter: e => e.Id3,
            elementAsserter: (e, a) =>
            {
                AssertEqual(e.Key, a.Key);
                Assert.Equal(e.Id1, a.Id1);
                Assert.Equal(e.Id2, a.Id2);
                Assert.Equal(e.Id3, a.Id3);
                Assert.Equal(e.Aggregate, a.Aggregate);
            });

    #endregion

    #region ResultOperatorsAfterGroupBy

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Count_after_GroupBy_aggregate(bool async)
        => AssertSingleResult(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID).Select(g => g.Sum(gg => gg.OrderID)).Count(),
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID).Select(g => g.Sum(gg => gg.OrderID)).CountAsync(default));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task MinMax_after_GroupBy_aggregate(bool async)
    {
        await AssertMin(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID).Select(g => g.Sum(gg => gg.OrderID)));

        await AssertMax(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID).Select(g => g.Sum(gg => gg.OrderID)));
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task All_after_GroupBy_aggregate(bool async)
        => AssertAll(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID).Select(g => g.Sum(gg => gg.OrderID)),
            predicate: ee => true);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task All_after_GroupBy_aggregate2(bool async)
        => AssertAll(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID).Select(g => g.Sum(gg => gg.OrderID)),
            predicate: ee => ee >= 0);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Any_after_GroupBy_aggregate(bool async)
        => AssertAny(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID).Select(g => g.Sum(gg => gg.OrderID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Count_after_GroupBy_without_aggregate(bool async)
        => AssertCount(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Count_with_predicate_after_GroupBy_without_aggregate(bool async)
        => AssertCount(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID),
            g => g.Count() > 1);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task LongCount_after_GroupBy_without_aggregate(bool async)
        => AssertLongCount(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task LongCount_with_predicate_after_GroupBy_without_aggregate(bool async)
        => AssertLongCount(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID),
            g => g.Count() > 1);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Any_after_GroupBy_without_aggregate(bool async)
        => AssertAny(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Any_with_predicate_after_GroupBy_without_aggregate(bool async)
        => AssertAny(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID),
            g => g.Count() > 1);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task All_with_predicate_after_GroupBy_without_aggregate(bool async)
        => AssertAll(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID),
            g => g.Count() > 1);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_followed_by_another_GroupBy_aggregate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID)
                .Select(g => new
                {
                    g.Key,
                    Count = g.Count(),
                    LastOrder = g.Max(e => e.OrderID)
                })
                .GroupBy(e => 1)
                .Select(g => new { g.Key, Count = g.Sum(e => e.Count) }));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Count_in_projection(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .Where(o => o.OrderDate.HasValue)
                .Select(o => new { o, OrderDetails = o.OrderDetails.Where(od => od.ProductID < 25) })
                .Select(info => new
                {
                    info.o.OrderID,
                    info.o.OrderDate,
                    HasOrderDetails = info.OrderDetails.Any(),
                    HasMultipleProducts = info.OrderDetails.GroupBy(e => e.Product.ProductName).Count() > 1
                }));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_nominal_type_count(bool async)
        => AssertCount(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => o.CustomerID)
                .Select(e => new Result(e.Key)));

    private class Result(string? customerID)
    {
        private readonly string? _customerID = customerID;
    }

    #endregion

    #region GroupByInSubquery

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Complex_query_with_groupBy_in_subquery1(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Select(c => new
                {
                    Key = c.CustomerID,
                    Subquery = c.Orders
                        .Select(o => new { First = o.CustomerID, Second = o.OrderID })
                        .GroupBy(x => x.First)
                        .Select(g => new { Sum = g.Sum(int (x) => x.Second) }).ToList()
                }),
            elementSorter: e => e.Key,
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.Key, a.Key);
                AssertCollection(e.Subquery, a.Subquery);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Complex_query_with_groupBy_in_subquery2(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Select(c => new
                {
                    Key = c.CustomerID,
                    Subquery = c.Orders
                        .Select(o => new { First = o.CustomerID, Second = o.OrderID })
                        .GroupBy(x => x.First)
                        .Select(g => new { Max = g.Max(int (x) => x.First!.Length), Sum = g.Sum(int (x) => x.Second) }).ToList()
                }),
            elementSorter: e => e.Key,
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.Key, a.Key);
                AssertCollection(e.Subquery, a.Subquery);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Complex_query_with_groupBy_in_subquery3(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Select(c => new
                {
                    Key = c.CustomerID,
                    Subquery = ss.Set<Order>()
                        .Select(o => new { First = o.CustomerID, Second = o.OrderID })
                        .GroupBy(x => x.First)
                        .Select(g => new { Max = g.Max(int (x) => x.First!.Length), Sum = g.Sum(int (x) => x.Second) }).ToList()
                }),
            elementSorter: e => e.Key,
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.Key, a.Key);
                AssertCollection(e.Subquery, a.Subquery, elementSorter: i => i.Sum);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Complex_query_with_groupBy_in_subquery4(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Select(c => new
                {
                    Key = c.CustomerID,
                    Subquery = c.Orders
                        .Select(o => new { First = o.OrderID, Second = o.Customer!.City + o.CustomerID })
                        .GroupBy(x => x.Second)
                        .Select(g => new { Sum = g.Sum(int (x) => x.First), Count = g.Count(x => x.Second.StartsWith("Lon")) }).ToList()
                }),
            elementSorter: e => e.Key,
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.Key, a.Key);
                AssertCollection(e.Subquery, a.Subquery);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Complex_query_with_group_by_in_subquery5(bool async)
        => AssertQuery(
            async,
            ss => from od in ss.Set<OrderDetail>()
                where od.Order!.Customer!.CustomerID == "ALFKI"
                  group od by od.ProductID
                  into grouping
                  select new
                  {
                      Sum = grouping.Sum(x => x.ProductID + (x.OrderID * 1000)),
                      Subquery = (from c in ss.Set<Customer>()
                                  where c.CustomerID.Length < grouping.Min(int (x) => x.OrderID / 100)
                                  orderby c.CustomerID
                                  select new { c.CustomerID, c.City }).ToList()
                  },
            elementSorter: e => e.Sum,
            elementAsserter: (e, a) =>
            {
                AssertEqual(e.Sum, a.Sum);
                AssertCollection(e.Subquery, a.Subquery, elementSorter: ee => ee.CustomerID);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_scalar_subquery(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(o => ss.Set<Customer>()
                    .Where(c => c.CustomerID == o.CustomerID)
                    .Select(c => c.ContactName)
                    .FirstOrDefault())
                .Select(g => new { g.Key, Count = g.Count() }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_scalar_aggregate_in_set_operation(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Where(c => c.CustomerID.StartsWith("F"))
                .Select(c => new { c.CustomerID, Sequence = 0 })
                .Union(
                    ss.Set<Order>()
                        .GroupBy(o => o.CustomerID)
                        .Select(g => new { CustomerID = g.Key!, Sequence = 1 })),
            elementSorter: e => (e.CustomerID, e.Sequence));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task AsEnumerable_in_subquery_for_GroupBy(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Where(c => c.CustomerID.StartsWith("F"))
                .Select(c => new
                {
                    Customer = c,
                    Orders = ss.Set<Order>()
                        .Where(o => o.CustomerID == c.CustomerID)
                        .AsEnumerable()
                        .GroupBy(o => o.CustomerID)
                        .Select(g => g.OrderByDescending(e => e.OrderDate).FirstOrDefault())
                        .ToList()
                }),
            elementSorter: e => e.Customer.CustomerID,
            elementAsserter: (e, a) =>
            {
                AssertEqual(e.Customer, a.Customer);
                AssertCollection(e.Orders, a.Orders);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_from_multiple_query_in_same_projection(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(e => e.CustomerID)
                .Select(g => new
                {
                    g.Key,
                    A = ss.Set<Employee>().Where(e => e.City == "Seattle").GroupBy(e => e.City)
                        .Select(g2 => new { g2.Key, C = g2.Count() + g.Count() })
                        .OrderBy(e => 1)
                        .FirstOrDefault()
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_from_multiple_query_in_same_projection_2(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(e => e.CustomerID)
                .Select(g => new
                {
                    g.Key,
                    A = ss.Set<Employee>().Where(e => e.City == "Seattle").GroupBy(e => e.City)
                        .Select(g2 => g2.Count() + g.Min(int (e) => e.OrderID))
                        .OrderBy(e => 1)
                        .FirstOrDefault()
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_from_multiple_query_in_same_projection_3(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(e => e.CustomerID)
                .Select(g => new
                {
                    g.Key,
                    A = ss.Set<Employee>().Where(e => e.City == "Seattle").GroupBy(e => e.City)
                        .Select(g2 => g2.Count() + g.Count())
                        .OrderBy(e => e)
                        .FirstOrDefault()
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_from_multiple_query_in_same_predicate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(e => e.CustomerID)
                .Select(g => new
                {
                    g.Key,
                    A = ss.Set<Employee>().GroupBy(e => e.City)
                        .Where(g2 => g2.Count() + g.Count() > 5)
                        .Select(g2 => g2.Key)
                        .OrderBy(e => e)
                        .FirstOrDefault()
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_from_multiple_query_with_predicate_on_inner_key(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(e => e.CustomerID)
                .Select(g => new
                {
                    g.Key,
                    A = ss.Set<Employee>().Where(e => e.City == "Seattle").GroupBy(e => e.City)
                        .Select(g2 => g.Count(o => g2.Key!.Length > 3))
                        .OrderBy(e => e)
                        .FirstOrDefault()
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_from_multiple_query_with_predicate_on_both_keys(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(e => e.CustomerID)
                .Select(g => new
                {
                    g.Key,
                    A = ss.Set<Employee>().Where(e => e.City == "Seattle").GroupBy(e => e.City)
                        .Select(g2 => g.Count(o => o.OrderID > g2.Key!.Length))
                        .OrderBy(e => e)
                        .FirstOrDefault()
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_from_multiple_query_LongCount_with_predicate_on_both_keys(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(e => e.CustomerID)
                .Select(g => new
                {
                    g.Key,
                    A = ss.Set<Employee>().Where(e => e.City == "Seattle").GroupBy(e => e.City)
                        .Select(g2 => g.LongCount(o => o.OrderID > 10500 + g2.Key!.Length))
                        .OrderBy(e => e)
                        .FirstOrDefault()
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_from_multiple_query_Average_over_both_keys(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(e => e.CustomerID)
                .Select(g => new
                {
                    g.Key,
                    A = ss.Set<Employee>().Where(e => e.City == "Seattle").GroupBy(e => e.City)
                        .Select(g2 => g.Average(decimal (Order o) => o.OrderID + g2.Key!.Length))
                        .OrderBy(e => e)
                        .FirstOrDefault()
                }),
            elementSorter: e => e.Key,
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.Key, a.Key);
                Assert.Equal(e.A, a.A, precision: 2);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_from_multiple_query_All_with_predicate_on_both_keys(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(e => e.CustomerID)
                .Select(g => new
                {
                    g.Key,
                    A = ss.Set<Employee>().Where(e => e.City == "Seattle").GroupBy(e => e.City)
                        .Select(g2 => g.All(o => o.OrderID > 10500 + g2.Key!.Length))
                        .OrderBy(e => e)
                        .FirstOrDefault()
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_from_multiple_query_over_filtered_distinct_element(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(e => e.CustomerID)
                .Select(g => new
                {
                    g.Key,
                    A = ss.Set<Employee>().Where(e => e.City == "Seattle").GroupBy(e => e.City)
                        .Select(g2 => g.Where(o => o.OrderID > 10500 + g2.Key!.Length).Select(o => o.EmployeeID).Distinct().Count())
                        .OrderBy(e => e)
                        .FirstOrDefault()
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_over_grouping_in_aggregate_predicate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID)
                .Select(g => new { g.Key, A = g.Count(o => o.OrderID == g.Max(o2 => o2.OrderID)) }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_over_grouping_in_aggregate_selector(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID)
                .Select(g => new { g.Key, A = g.Sum(int (Order o) => o.OrderID % 7 * g.Count()) }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_over_grouping_in_filter_of_grouping_element(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID)
                .Select(g => new { g.Key, A = g.Where(o => o.OrderID > g.Min(o2 => o2.OrderID)).Count() }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_in_subquery_predicate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.EmployeeID)
                .Select(g => new
                {
                    g.Key,
                    Any = ss.Set<Customer>().Any((Customer c) => c.CompanyName.Length * 300 > g.Min(int (Order o) => o.OrderID)),
                    First = ss.Set<Customer>()
                        .Where((Customer c) => c.CustomerID == g.Max(string? (Order o) => o.CustomerID))
                        .Select((Customer c) => c.City)
                        .FirstOrDefault()
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_in_subquery_aggregate_selector(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.EmployeeID)
                .Select(g => new
                {
                    g.Key, Sum = ss.Set<Customer>().Sum(int (Customer c) => c.CompanyName.Length + g.Max(int (Order o) => o.OrderID))
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_in_subquery_projection(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.EmployeeID)
                .Select(g => new
                {
                    g.Key,
                    First = ss.Set<Customer>()
                        .OrderBy((Customer c) => c.CustomerID)
                        .Select((Customer c) => c.CompanyName.Length + g.Max(int (Order o) => o.OrderID))
                        .FirstOrDefault()
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_in_Contains_over_subquery(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.EmployeeID)
                .Select(g => new
                {
                    g.Key, Contains = ss.Set<Customer>().Select((Customer c) => c.Region).Contains(g.Max(string? (Order o) => o.CustomerID))
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Select_aggregate_Where_with_subquery(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.EmployeeID)
                .Select(g => new { g.Key, Min = g.Min(o => o.OrderID), Count = g.Count() })
                .Where(x => ss.Set<Customer>().Any(c => c.CompanyName.Length * 285 > x.Min)),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Select_aggregate_Where_with_subquery_after_having_with_paging(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.EmployeeID)
                .Where(g => g.Count() > 50)
                .Select(g => new { g.Key, Min = g.Min(o => o.OrderID), Count = g.Count() })
                .Where(x => ss.Set<Customer>().Any(c => c.CompanyName.Length * 300 > x.Min))
                .OrderByDescending(x => x.Count)
                .Skip(1)
                .Take(2),
            assertOrder: true);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Select_aggregate_OrderBy_with_subquery(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.EmployeeID)
                .Select(g => new { g.Key, Min = g.Min(o => o.OrderID) })
                .OrderBy(x => ss.Set<Customer>().Count(c => c.CompanyName.Length * 400 > x.Min))
                .ThenBy(x => x.Key),
            assertOrder: true);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_computed_key_Select_aggregate_with_subquery_over_key(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.OrderDate!.Value.Year)
                .Select(g => new { g.Key, Max = g.Max(o => o.OrderID) })
                .Select(x => new
                {
                    x.Key,
                    x.Max,
                    Count = ss.Set<Order>().Count(o => o.OrderID <= x.Max && o.OrderDate!.Value.Year == x.Key)
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Select_Count_in_subquery_predicate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.EmployeeID)
                .Select(g => new { g.Key, Count = g.Count() })
                .Select(x => new
                {
                    x.Key,
                    Longer = ss.Set<Customer>().Count(c => c.CompanyName.Length * 4 > x.Count),
                    Nested = ss.Set<Customer>().Count(c => c.Orders.Any(o => o.OrderID > 10900 + x.Count))
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Select_Count_in_subquery_projection(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.EmployeeID)
                .Select(g => new { g.Key, Count = g.Count() })
                .Select(x => new
                {
                    x.Key,
                    Bare = ss.Set<Customer>().Where(c => c.CustomerID == "ALFKI").Select(c => x.Count).FirstOrDefault(),
                    WithColumn = ss.Set<Customer>()
                        .Where(c => c.CustomerID == "ALFKI")
                        .Select(c => c.CompanyName.Length + x.Count)
                        .FirstOrDefault()
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Select_Count_in_subquery_over_other_grouping(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.EmployeeID)
                .Select(g => new { g.Key, Count = g.Count() })
                .Select(x => new
                {
                    x.Key,
                    Count = ss.Set<Order>()
                        .GroupBy(o => o.CustomerID)
                        .Select(g => new { g.Key, Count = g.Count() })
                        .Count(y => y.Count * 5 > x.Count)
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_constant_key_Select_Count_in_subquery(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => 1)
                .Select(g => new { g.Key, Count = g.Count() })
                .Select(x => new
                {
                    x.Key, Count = ss.Set<Customer>().Where(c => c.CustomerID == "ALFKI").Select(c => x.Count).FirstOrDefault()
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Select_Count_after_Take_in_subquery(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.EmployeeID)
                .Select(g => new { g.Key, Double = g.Count() * 2 })
                .OrderBy(x => x.Key)
                .Take(4)
                .Where(x => ss.Set<Customer>().Any(c => c.CompanyName.Length * 8 > x.Double)),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Select_Sum_of_constant_in_subquery_projection(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.EmployeeID)
                .Select(g => new { g.Key, Sum = g.Sum(o => 2) })
                .Select(x => new
                {
                    x.Key, Sum = ss.Set<Customer>().Where(c => c.CustomerID == "ALFKI").Select(c => x.Sum).FirstOrDefault()
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_in_subquery_All_predicate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.EmployeeID)
                .Select(g => new
                {
                    g.Key,
                    All = ss.Set<Customer>().All((Customer c) => c.CompanyName.Length * 300 <= g.Min(int (Order o) => o.OrderID)),
                    AllOverEmpty = ss.Set<Customer>()
                        .Where((Customer c) => c.City == "Nowhere")
                        .All((Customer c) => c.CompanyName.Length * 300 <= g.Min(int (Order o) => o.OrderID))
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_through_navigation_in_subquery_predicate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.EmployeeID)
                .Select(g => new { g.Key, Max = g.Max(o => o.OrderID), MaxLength = g.Max(o => o.Customer!.CompanyName.Length) })
                .Select(x => new
                {
                    x.Key,
                    Any = ss.Set<Customer>().Any(c => c.CompanyName.Length > x.MaxLength),
                    Count = ss.Set<Order>().Count(o => o.OrderID > x.Max && o.Customer!.CompanyName.Length < x.MaxLength)
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Select_aggregate_in_subquery_join_and_doubly_nested_subquery(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.EmployeeID)
                .Select(g => new { g.Key, Max = g.Max(o => o.OrderID) })
                .Select(x => new
                {
                    x.Key,
                    Join = ss.Set<Order>()
                        .Join(ss.Set<OrderDetail>(), o => o.OrderID + x.Max, od => od.OrderID * 2, (o, od) => od.ProductID)
                        .Count(),
                    Nested = ss.Set<Customer>().Any(c => ss.Set<Order>().Any(o => o.CustomerID == c.CustomerID && o.OrderID > x.Max))
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Select_aggregate_in_subquery_aggregate_selector(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.EmployeeID)
                .Select(g => new { g.Key, Sum = g.Sum(o => o.OrderID % 10) })
                .Select(x => new { x.Key, x.Sum, Total = ss.Set<Customer>().Sum(c => c.CompanyName.Length + x.Sum) }),
            elementSorter: e => e.Key);

    // The minimum is null for some groups, and so is ReportsTo for one employee.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_nullable_aggregate_in_Contains_over_nullable_subquery(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID)
                .Select(g => new
                {
                    g.Key,
                    Contains = ss.Set<Employee>().Select(e => e.ReportsTo)
                        .Contains(g.Min<Order, uint?>(o => o.EmployeeID < 5 ? null : o.EmployeeID)),
                    NotContains = !ss.Set<Employee>().Select(e => e.ReportsTo)
                        .Contains(g.Min<Order, uint?>(o => o.EmployeeID < 5 ? null : o.EmployeeID))
                }),
            elementSorter: e => e.Key);

    // The rows of an inline collection are a query of their own, so COUNT(*) would count them there.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Select_Count_in_inline_collection_in_subquery(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.EmployeeID)
                .Select(g => new { g.Key, Count = g.Count() })
                .Select(x => new
                {
                    x.Key,
                    Max = ss.Set<Customer>()
                        .Where(c => c.CustomerID == "ALFKI")
                        .Select(c => new[] { x.Count, 100 }.Max())
                        .FirstOrDefault(),
                    Contains = ss.Set<Customer>()
                        .Where(c => c.CustomerID == "ALFKI")
                        .Select(c => new[] { x.Count, 5 }.Contains(c.CompanyName.Length + 105))
                        .FirstOrDefault()
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Select_Count_in_subquery_paging(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.EmployeeID)
                .Select(g => new { g.Key, Count = g.Count() })
                .Select(x => new
                {
                    x.Key,
                    Skip = ss.Set<Customer>().OrderBy(c => c.CustomerID).Skip(x.Count % 10).Select(c => c.CustomerID).FirstOrDefault(),
                    Take = ss.Set<Customer>().OrderBy(c => c.CustomerID).Take(x.Count % 10).Count()
                }),
            elementSorter: e => e.Key);

    // Both queries are grouped by the same column, so the grouping keys don't tell which one a COUNT(*) belongs to.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Select_Count_in_subquery_over_grouping_by_outer_key(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.EmployeeID)
                .Select(g => new { g.Key, Count = g.Count() })
                .Select(x => new
                {
                    x.Key,
                    x.Count,
                    Predicate = ss.Set<Customer>().GroupBy(c => x.Key)
                        .Select(g => new { Count = g.Count() })
                        .Select(y => ss.Set<Customer>().Count(c => c.CompanyName.Length * 5 > y.Count))
                        .FirstOrDefault(),
                    Projection = ss.Set<Customer>().GroupBy(c => x.Key)
                        .Select(g => new { Count = g.Count() })
                        .Select(y => ss.Set<Customer>().Where(c => c.CustomerID == "ALFKI").Select(c => y.Count).FirstOrDefault())
                        .FirstOrDefault()
                }),
            elementSorter: e => e.Key);

    // The inner grouping key has no column of its own (Constant), or only some (Mixed).
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Select_Count_in_inline_collection_over_grouping_by_outer_column(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Employee>()
                .Select(e => new
                {
                    e.EmployeeID,
                    Constant = ss.Set<Customer>().GroupBy(c => e.EmployeeID)
                        .Select(g => new { Count = g.Count() })
                        .Select(x => new[] { x.Count, 5 }.Contains(91))
                        .FirstOrDefault(),
                    Mixed = ss.Set<Customer>().Where(c => c.City == "London").GroupBy(c => new { e.EmployeeID, c.City })
                        .Select(g => new { Count = g.Count() })
                        .Select(x => new[] { x.Count, 5 }.Max())
                        .FirstOrDefault()
                }),
            elementSorter: e => e.EmployeeID);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_in_projection_of_subquery_of_Contains(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.EmployeeID)
                .Select(g => new { g.Key, Max = g.Max(o => o.OrderID) })
                .Select(x => new
                {
                    x.Key,
                    Contains = ss.Set<Employee>().Select(e => e.ReportsTo + (uint)x.Max).Contains(x.Key + 11072),
                    NotContains = !ss.Set<Employee>().Select(e => e.ReportsTo + (uint)x.Max).Contains(x.Key + 11072)
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Select_Count_with_aggregate_over_subquery_in_subquery(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.EmployeeID)
                .Select(g => new
                {
                    g.Key, Total = g.Count() + g.Sum(int (Order o) => ss.Set<Customer>().Count((Customer c) => c.CustomerID == o.CustomerID))
                })
                .Select(x => new { x.Key, Count = ss.Set<Customer>().Count(c => c.CompanyName.Length * 8 > x.Total) }),
            elementSorter: e => e.Key);

    // Reading an element of the outer grouping clones its query, along with the inner grouped query and the Count over it.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Select_Count_in_subquery_of_element_of_other_grouping(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().Where(o => o.OrderID < 10260)
                .Select(o => new
                {
                    o.CustomerID,
                    o.OrderID,
                    Count = ss.Set<Order>().GroupBy(o2 => o2.EmployeeID)
                        .Select(g => new { g.Key, Count = g.Count() })
                        .Where(x => x.Key == o.EmployeeID)
                        .Select(x => ss.Set<Customer>().Where(c => c.CustomerID == "ALFKI").Select(c => x.Count).FirstOrDefault())
                        .FirstOrDefault()
                })
                .GroupBy(x => x.CustomerID)
                .Select(g => new { g.Key, Count = g.OrderBy(x => x.OrderID).Select(x => x.Count).FirstOrDefault() }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Select_Count_in_collection_projection(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.EmployeeID)
                .Select(g => new { g.Key, Count = g.Count() })
                .OrderBy(x => x.Key)
                .Select(x => new
                {
                    x.Key,
                    Customers = ss.Set<Customer>()
                        .Where(c => c.CompanyName.Length * 4 > x.Count)
                        .OrderBy(c => c.CustomerID)
                        .Select(c => new { c.CustomerID, x.Count })
                        .ToList()
                }),
            assertOrder: true,
            elementAsserter: (e, a) =>
            {
                AssertEqual(e.Key, a.Key);
                AssertCollection(e.Customers, a.Customers, ordered: true);
            });

    // The subquery in the selector is lifted to an APPLY on the grouped query itself, so the aggregate stays folded in.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_with_subquery_selector(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID)
                .Select(g => new
                {
                    g.Key, A = g.Sum(int (Order o) => ss.Set<OrderDetail>().Count(od => od.OrderID == o.OrderID))
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_from_multiple_query_with_inner_aggregate_over_outer_key(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(e => e.CustomerID)
                .Select(g => new
                {
                    g.Key,
                    A = ss.Set<Employee>().Where(e => e.City == "Seattle").GroupBy(e => e.City)
                        .Select(g2 => g2.Sum(int (e) => g.Key!.Length))
                        .OrderBy(e => e)
                        .FirstOrDefault()
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_from_multiple_query_with_subquery_selector_over_outer_element(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID)
                .Select(g => new
                {
                    g.Key,
                    A = ss.Set<Employee>().GroupBy(e => e.City)
                        .OrderBy(g2 => g2.Key)
                        .Select(g2 => g.Sum(int (Order o) => ss.Set<Order>().Count(o2 => o2.CustomerID == o.CustomerID)))
                        .FirstOrDefault()
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_from_multiple_query_three_levels(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(e => e.CustomerID)
                .Select(g => new
                {
                    g.Key,
                    A = ss.Set<Employee>().Where(e => e.City == "Seattle").GroupBy(e => e.City)
                        .Select(g2 => ss.Set<Product>().Where(p => p.ProductID < 3).GroupBy(p => p.Discontinued)
                            .Select(g3 => g3.Count() + g2.Count())
                            .OrderBy(e => e)
                            .FirstOrDefault())
                        .OrderBy(e => e)
                        .FirstOrDefault()
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_from_multiple_query_three_levels_with_middle_aggregate_over_outer_key(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(e => e.CustomerID)
                .Select(g => new
                {
                    g.Key,
                    A = ss.Set<Employee>().Where(e => e.City == "Seattle").GroupBy(e => e.City)
                        .Select(g2 => ss.Set<Product>().Where(p => p.ProductID < 3).GroupBy(p => p.Discontinued)
                            .Select(g3 => g3.Count() + g2.Sum(int (e) => g.Key!.Length))
                            .OrderBy(e => e)
                            .FirstOrDefault())
                        .OrderBy(e => e)
                        .FirstOrDefault()
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_from_multiple_query_in_ungrouped_subquery(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(e => e.CustomerID)
                .Select(g => new
                {
                    g.Key,
                    A = ss.Set<Employee>().Where(e => e.City == "Seattle")
                        .Select(e => g.Count())
                        .OrderBy(e => e)
                        .FirstOrDefault()
                }),
            elementSorter: e => e.Key);

    // A count of the rows where a column isn't null translates to COUNT(x). Here the column is the inner query's key, so
    // SQL would evaluate COUNT([e].[City]) over the inner group's rows rather than over the outer group.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_from_multiple_query_counting_rows_where_inner_key_not_null(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(e => e.CustomerID)
                .Select(g => new
                {
                    g.Key,
                    A = ss.Set<Employee>().Where(e => e.City == "Seattle").GroupBy(e => e.City)
                        .Select(g2 => g.Count(o => g2.Key != null))
                        .OrderBy(e => e)
                        .FirstOrDefault()
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_from_multiple_query_in_aggregate_selector(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(e => e.CustomerID)
                .Select(g => new
                {
                    g.Key,
                    A = ss.Set<Employee>().Where(e => e.City == "Seattle").Sum(e => g.Count())
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_from_multiple_query_in_grouping_key(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(e => e.CustomerID)
                .Select(g => new
                {
                    g.Key,
                    A = ss.Set<Employee>().Where(e => e.City == "Seattle").GroupBy(e => g.Count())
                        .Select(g2 => g2.Key)
                        .OrderBy(e => e)
                        .FirstOrDefault()
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_from_multiple_query_in_join_key(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(e => e.CustomerID)
                .Select(g => new
                {
                    g.Key,
                    A = ss.Set<Employee>().Where(e => e.City == "Seattle")
                        .Join(ss.Set<Employee>(), e => g.Count(), e2 => (int)e2.EmployeeID, (e, e2) => e2)
                        .Count()
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_as_element_of_inline_collection_Contains(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID)
                .Select(g => new { g.Key, HasTwo = new[] { g.Count(), g.Max(o => o.OrderID), 0 }.Contains(2) }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_as_item_of_inline_collection_Contains(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID)
                .Select(g => new { g.Key, CountIsSmall = new[] { 1, 2, 3 }.Contains(g.Count()) }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_quantifier_as_element_of_inline_collection_Contains(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID)
                .Select(g => new { g.Key, HasLate = new[] { g.Any(o => o.OrderID > 11000), false }.Contains(true) }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_as_element_of_inline_collection_Contains_in_predicate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID)
                .Where(g => new[] { 1, 2, 3 }.Contains(g.Count()))
                .Select(g => g.Key));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_as_element_of_inline_collection_composed_over(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID)
                .Select(g => new { g.Key, Large = new[] { g.Count(), 0, 5 }.Count(c => c > 4) }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_as_element_of_inline_collection_Contains_from_inner_query(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID)
                .Select(g => new
                {
                    g.Key,
                    A = ss.Set<Employee>().Where(e => e.City == "Seattle").GroupBy(e => e.City)
                        .Select(g2 => new[] { g.Count(), g2.Count() }.Contains(2))
                        .FirstOrDefault()
                }),
            elementSorter: e => e.Key);

    // g.Count() inside the argument of another aggregate over the same grouping mustn't be folded into a nested aggregate.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Max_with_aggregate_over_grouping_in_inline_collection(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<OrderDetail>().GroupBy(od => od.OrderID)
                .Select(g => new { g.Key, M = g.Max(od => new[] { g.Count(), 0 }.Contains(2) ? od.Quantity : 0) }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_decimal_Sum_with_aggregate_over_grouping_in_inline_collection(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<OrderDetail>().GroupBy(od => od.OrderID)
                .Select(g => new { g.Key, S = g.Sum(od => new[] { g.Count(), 0 }.Contains(2) ? od.UnitPrice : 0m) }),
            elementSorter: e => e.Key);

    #endregion

    #region GroupByAndDistinctWithCorrelatedCollection

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Select_uncorrelated_collection_with_groupby_when_outer_is_distinct(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .Where(c => c.CustomerID!.StartsWith("A"))
                .Select(c => c.Customer!.City)
                .Distinct()
                .Select(c => new
                {
                    c1 = ss.Set<Product>().GroupBy(p => p.ProductID).Select(g => g.Key).ToArray(),
                    c2 = ss.Set<Product>().GroupBy(p => p.ProductID).Select(g => g.Count()).ToArray()
                }),
            assertOrder: true,
            elementAsserter: (e, a) =>
            {
                AssertCollection(e.c1, a.c1);
                AssertCollection(e.c2, a.c2);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Select_correlated_collection_after_GroupBy_aggregate_when_identifier_does_not_change(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .GroupBy(e => e.CustomerID)
                .Where(g => g.Key!.StartsWith("F"))
                .Select(e => e.Key)
                .Select(c => new { c, Orders = ss.Set<Order>().Where(o => o.CustomerID == c).ToList() }),
            elementSorter: e => e.c,
            elementAsserter: (e, a) =>
            {
                AssertEqual(e.c, a.c);
                AssertCollection(e.Orders, a.Orders);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Select_correlated_collection_after_GroupBy_aggregate_when_identifier_changes(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(e => e.CustomerID)
                .Where(g => g.Key!.StartsWith("F"))
                .Select(e => e.Key)
                .Select(c => new { c, Orders = ss.Set<Order>().Where(o => o.CustomerID == c).ToList() }),
            elementSorter: e => e.c,
            elementAsserter: (e, a) =>
            {
                AssertEqual(e.c, a.c);
                AssertCollection(e.Orders, a.Orders);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Select_correlated_collection_after_GroupBy_aggregate_when_identifier_changes_to_complex(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .GroupBy(e => e.CustomerID + "A")
                .Where(g => g.Key.StartsWith("F"))
                .Select(e => e.Key)
                .Select(c => new { c, Orders = ss.Set<Order>().Where(o => o.CustomerID + "A" == c).ToList() }),
            elementSorter: e => e.c,
            elementAsserter: (e, a) =>
            {
                AssertEqual(e.c, a.c);
                AssertCollection(e.Orders, a.Orders);
            });

    #endregion

    #region CountBy

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task CountBy_property(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<OrderDetail>().CountBy(od => od.ProductID),
            elementSorter: e => e.Key,
            elementAsserter: AssertCountBy);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task CountBy_after_Where(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().Where(o => o.CustomerID!.StartsWith("A")).CountBy(o => o.CustomerID!),
            elementSorter: e => e.Key,
            elementAsserter: AssertCountBy);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task CountBy_anonymous_type_key(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Product>().CountBy(p => new { p.SupplierID, p.Discontinued }),
            elementSorter: e => (e.Key.SupplierID, e.Key.Discontinued),
            elementAsserter: AssertCountBy);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task CountBy_Where_on_count(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<OrderDetail>().CountBy(od => od.ProductID).Where(e => e.Value > 40),
            elementSorter: e => e.Key,
            elementAsserter: AssertCountBy);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task CountBy_OrderByDescending_count_Take(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<OrderDetail>().CountBy(od => od.ProductID).OrderByDescending(e => e.Value).ThenBy(e => e.Key).Take(5),
            assertOrder: true,
            elementAsserter: AssertCountBy);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task CountBy_Select_key(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<OrderDetail>().CountBy(od => od.ProductID).Select(e => e.Key));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task CountBy_over_navigation_in_projection(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Where(c => c.CustomerID.StartsWith("A"))
                .Select(c => new { c.CustomerID, Counts = c.Orders.CountBy(o => o.EmployeeID!.Value).ToList() }),
            elementSorter: e => e.CustomerID,
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.CustomerID, a.CustomerID);
                AssertCollection(e.Counts, a.Counts, elementSorter: i => i.Key, elementAsserter: AssertCountBy);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task CountBy_with_comparer(bool async)
        => AssertTranslationFailed(() => AssertQuery(
            async,
            ss => ss.Set<Customer>().CountBy(c => c.CustomerID, StringComparer.OrdinalIgnoreCase)));

    private static void AssertCountBy<TKey>(KeyValuePair<TKey, int> expected, KeyValuePair<TKey, int> actual)
    {
        Assert.Equal(expected.Key, actual.Key);
        Assert.Equal(expected.Value, actual.Value);
    }

    #endregion

    #region ConcatenatedGroupings

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_of_groupings_Select_aggregate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => new { o.CustomerID, OrderDate = (DateTime?)null })
                .Concat(ss.Set<Order>().GroupBy(o => new { CustomerID = (string?)null, o.OrderDate }))
                .Select(g => new
                {
                    g.Key.CustomerID,
                    g.Key.OrderDate,
                    Count = g.Count()
                }),
            elementSorter: e => (e.CustomerID, e.OrderDate));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_of_groupings_with_total_Select_multiple_aggregates(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().Where(o => o.OrderID < 10300).GroupBy(o => new { o.CustomerID, OrderDate = (DateTime?)null })
                .Concat(
                    ss.Set<Order>().Where(o => o.OrderID < 10300).GroupBy(o => new { CustomerID = (string?)null, o.OrderDate }))
                .Concat(
                    ss.Set<Order>().Where(o => o.OrderID < 10300)
                        .GroupBy(o => new { CustomerID = (string?)null, OrderDate = (DateTime?)null }))
                .Select(g => new
                {
                    g.Key.CustomerID,
                    g.Key.OrderDate,
                    Sum = g.Sum(o => o.OrderID),
                    Customers = g.Select(o => o.CustomerID).Distinct().Count()
                }),
            elementSorter: e => (e.CustomerID, e.OrderDate, e.Sum));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_of_groupings_over_empty_source(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().Where(o => o.OrderID < 0).GroupBy(o => new { o.CustomerID, OrderDate = (DateTime?)null })
                .Concat(
                    ss.Set<Order>().Where(o => o.OrderID < 0)
                        .GroupBy(o => new { CustomerID = (string?)null, OrderDate = (DateTime?)null }))
                .Select(g => new
                {
                    g.Key.CustomerID,
                    g.Key.OrderDate,
                    Count = g.Count()
                }),
            assertEmpty: true);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_of_groupings_Where_aggregate_Select(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => new { o.CustomerID, OrderDate = (DateTime?)null })
                .Concat(ss.Set<Order>().GroupBy(o => new { CustomerID = (string?)null, o.OrderDate }))
                .Where(g => g.Count() > 20)
                .Select(g => new
                {
                    g.Key.CustomerID,
                    g.Key.OrderDate,
                    Count = g.Count()
                }),
            elementSorter: e => (e.CustomerID, e.OrderDate));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_of_groupings_Select_composed(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => new { o.CustomerID, OrderDate = (DateTime?)null })
                .Concat(ss.Set<Order>().GroupBy(o => new { CustomerID = (string?)null, o.OrderDate }))
                .Select(g => new
                {
                    g.Key.CustomerID,
                    g.Key.OrderDate,
                    Count = g.Count()
                })
                .Where(r => r.CustomerID == null)
                .OrderBy(r => r.Count)
                .ThenBy(r => r.OrderDate)
                .Skip(1)
                .Take(5),
            assertOrder: true);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_of_groupings_by_scalar_key(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID)
                .Concat(ss.Set<Order>().GroupBy(o => (string?)null))
                .Select(g => new { g.Key, Max = g.Max(o => o.OrderID) }),
            elementSorter: e => (e.Key, e.Max));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_of_groupings_with_null_key_values(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().GroupBy(c => new { c.Region, Country = (string?)null })
                .Concat(ss.Set<Customer>().GroupBy(c => new { Region = (string?)null, c.Country }))
                .Select(g => new
                {
                    g.Key.Region,
                    g.Key.Country,
                    Count = g.Count()
                }),
            elementSorter: e => (e.Region, e.Country, e.Count));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_of_groupings_query_syntax(bool async)
        => AssertQuery(
            async,
            ss => from g in ss.Set<Customer>().GroupBy(c => new { c.Region, Country = (string?)null })
                      .Concat(ss.Set<Customer>().GroupBy(c => new { Region = (string?)null, c.Country }))
                  where g.Count() > 2
                  select new
                  {
                      g.Key.Region,
                      g.Key.Country,
                      Count = g.Count()
                  },
            elementSorter: e => (e.Region, e.Country, e.Count));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_of_groupings_with_element_selector(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => new { o.CustomerID, OrderDate = (DateTime?)null }, o => o.OrderID)
                .Concat(ss.Set<Order>().GroupBy(o => new { CustomerID = (string?)null, o.OrderDate }, o => o.OrderID))
                .Select(g => new
                {
                    g.Key.CustomerID,
                    g.Key.OrderDate,
                    Sum = g.Sum()
                }),
            elementSorter: e => (e.CustomerID, e.OrderDate));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_of_groupings_right_nested(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().GroupBy(c => new { c.Region, Country = (string?)null })
                .Concat(
                    ss.Set<Customer>().GroupBy(c => new { Region = (string?)null, c.Country })
                        .Concat(ss.Set<Customer>().GroupBy(c => new { Region = (string?)null, Country = (string?)null })))
                .Select(g => new
                {
                    g.Key.Region,
                    g.Key.Country,
                    Count = g.Count()
                }),
            elementSorter: e => (e.Region, e.Country, e.Count));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_of_groupings_with_parameter(bool async)
    {
        var orderId = 10300;

        return AssertQuery(
            async,
            ss => ss.Set<Order>().Where(o => o.OrderID < orderId).GroupBy(o => new { o.CustomerID, OrderDate = (DateTime?)null })
                .Concat(
                    ss.Set<Order>().Where(o => o.OrderID < orderId)
                        .GroupBy(o => new { CustomerID = (string?)null, o.OrderDate }))
                .Select(g => new
                {
                    g.Key.CustomerID,
                    g.Key.OrderDate,
                    Count = g.Count(o => o.OrderID != orderId - 1)
                }),
            elementSorter: e => (e.CustomerID, e.OrderDate));
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_of_groupings_OrderBy_is_not_translated(bool async)
        => AssertTranslationFailed(
            () => AssertQuery(
                async,
                ss => ss.Set<Order>().GroupBy(o => new { o.CustomerID, OrderDate = (DateTime?)null })
                    .Concat(ss.Set<Order>().GroupBy(o => new { CustomerID = (string?)null, o.OrderDate }))
                    .OrderBy(g => g.Key.CustomerID)
                    .Select(g => new
                    {
                        g.Key.CustomerID,
                        g.Key.OrderDate,
                        Count = g.Count()
                    })));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_of_groupings_is_not_translated(bool async)
        => AssertTranslationFailed(
            () => AssertQuery(
                async,
                ss => ss.Set<Order>().GroupBy(o => new { o.CustomerID, OrderDate = (DateTime?)null })
                    .Union(ss.Set<Order>().GroupBy(o => new { CustomerID = (string?)null, o.OrderDate }))
                    .Select(g => new
                    {
                        g.Key.CustomerID,
                        g.Key.OrderDate,
                        Count = g.Count()
                    })));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_of_groupings_by_non_nullable_columns(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<OrderDetail>().GroupBy(od => new { ProductID = (int?)od.ProductID, Quantity = (short?)null })
                .Concat(ss.Set<OrderDetail>().GroupBy(od => new { ProductID = (int?)null, Quantity = (short?)od.Quantity }))
                .Select(g => new
                {
                    g.Key.ProductID,
                    g.Key.Quantity,
                    Count = g.Count()
                })
                .Where(r => r.ProductID == null && r.Quantity != null),
            elementSorter: e => e.Quantity);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_of_groupings_with_shared_and_repeated_keys(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().GroupBy(c => new { c.Country, c.City })
                .Concat(ss.Set<Customer>().GroupBy(c => new { c.Country, City = (string?)null }))
                .Concat(ss.Set<Customer>().GroupBy(c => new { c.Country, City = (string?)null }))
                .Concat(ss.Set<Customer>().GroupBy(c => new { Country = (string?)null, City = (string?)null }))
                .Select(g => new
                {
                    g.Key.Country,
                    g.Key.City,
                    Count = g.Count()
                }),
            elementSorter: e => (e.Country, e.City, e.Count));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_of_groupings_by_expression(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => new { Year = (int?)o.OrderDate!.Value.Year, Month = (int?)null })
                .Concat(ss.Set<Order>().GroupBy(o => new { Year = (int?)null, Month = (int?)o.OrderDate!.Value.Month }))
                .Select(g => new
                {
                    g.Key.Year,
                    g.Key.Month,
                    Count = g.Count()
                }),
            elementSorter: e => (e.Year, e.Month));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_of_groupings_over_different_sources(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().Where(o => o.OrderID < 10300).GroupBy(o => new { o.CustomerID, OrderDate = (DateTime?)null })
                .Concat(
                    ss.Set<Order>().Where(o => o.OrderID > 11000).GroupBy(o => new { CustomerID = (string?)null, o.OrderDate }))
                .Select(g => new
                {
                    g.Key.CustomerID,
                    g.Key.OrderDate,
                    Count = g.Count()
                }),
            elementSorter: e => (e.CustomerID, e.OrderDate));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_of_groupings_Select_Count(bool async)
        => AssertCount(
            async,
            ss => ss.Set<Order>().GroupBy(o => new { o.CustomerID, OrderDate = (DateTime?)null })
                .Concat(ss.Set<Order>().GroupBy(o => new { CustomerID = (string?)null, o.OrderDate }))
                .Select(g => new
                {
                    g.Key.CustomerID,
                    g.Key.OrderDate,
                    Count = g.Count()
                })
                .Where(r => r.Count > 10));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_of_groupings_in_subquery(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().Where(c => ss.Set<Order>().GroupBy(o => new { o.CustomerID, OrderDate = (DateTime?)null })
                .Concat(ss.Set<Order>().GroupBy(o => new { CustomerID = (string?)null, o.OrderDate }))
                .Select(g => new
                {
                    g.Key.CustomerID,
                    g.Key.OrderDate,
                    Count = g.Count()
                })
                .Any(r => r.CustomerID == c.CustomerID && r.Count > 20)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_of_groupings_with_total_over_empty_source(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().Where(o => o.OrderID < 0).GroupBy(o => new { o.CustomerID, OrderDate = (DateTime?)null })
                .Concat(ss.Set<Order>().Where(o => o.OrderID < 0).GroupBy(o => new { CustomerID = (string?)null, o.OrderDate }))
                .Concat(
                    ss.Set<Order>().Where(o => o.OrderID < 0)
                        .GroupBy(o => new { CustomerID = (string?)null, OrderDate = (DateTime?)null }))
                .Select(g => new
                {
                    g.Key.CustomerID,
                    g.Key.OrderDate,
                    Count = g.Count()
                }),
            assertEmpty: true);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_of_groupings_by_same_column_in_different_members(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => new { A = o.CustomerID, B = (string?)null })
                .Concat(ss.Set<Order>().GroupBy(o => new { A = (string?)null, B = o.CustomerID }))
                .Select(g => new
                {
                    g.Key.A,
                    g.Key.B,
                    Count = g.Count()
                }),
            elementSorter: e => (e.A, e.B));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_of_groupings_Select_element_subquery(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => new { o.CustomerID, OrderDate = (DateTime?)null })
                .Concat(ss.Set<Order>().GroupBy(o => new { CustomerID = (string?)null, o.OrderDate }))
                .Select(g => new
                {
                    g.Key.CustomerID,
                    g.Key.OrderDate,
                    First = g.OrderBy(o => o.OrderID).Select(o => o.OrderID).FirstOrDefault()
                }),
            elementSorter: e => (e.CustomerID, e.OrderDate));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_of_groupings_Select_subquery_correlated_to_key(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<OrderDetail>().GroupBy(od => new { ProductID = (int?)od.ProductID, Quantity = (short?)null })
                .Concat(ss.Set<OrderDetail>().GroupBy(od => new { ProductID = (int?)null, Quantity = (short?)od.Quantity }))
                .Select(g => new
                {
                    g.Key.ProductID,
                    g.Key.Quantity,
                    Others = ss.Set<Product>().Count(p => p.ProductID != g.Key.ProductID)
                }),
            elementSorter: e => (e.ProductID, e.Quantity));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_of_groupings_coalesce_on_non_nullable_key_column(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<OrderDetail>().GroupBy(od => new { ProductID = (int?)od.ProductID, Quantity = (short?)null })
                .Concat(ss.Set<OrderDetail>().GroupBy(od => new { ProductID = (int?)null, Quantity = (short?)od.Quantity }))
                .Where(g => (g.Key.ProductID ?? -1) == -1)
                .Select(g => new
                {
                    ProductID = g.Key.ProductID ?? -1,
                    Quantity = g.Key.Quantity ?? -1,
                    Count = g.Count()
                }),
            elementSorter: e => (e.ProductID, e.Quantity));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_of_groupings_Select_aggregate_referencing_key(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => new { o.CustomerID, OrderDate = (DateTime?)null })
                .Concat(ss.Set<Order>().GroupBy(o => new { CustomerID = (string?)null, o.OrderDate }))
                .Select(g => new
                {
                    g.Key.CustomerID,
                    g.Key.OrderDate,
                    Count = g.Count(o => o.CustomerID == g.Key.CustomerID)
                }),
            elementSorter: e => (e.CustomerID, e.OrderDate));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_of_projected_groupings_with_different_keys(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID)
                .Select(g => new
                {
                    CustomerID = g.Key,
                    OrderDate = (DateTime?)null,
                    Count = g.Count()
                })
                .Concat(
                    ss.Set<Order>().GroupBy(o => o.OrderDate)
                        .Select(g => new
                        {
                            CustomerID = (string?)null,
                            OrderDate = g.Key,
                            Count = g.Count()
                        }))
                .Concat(
                    ss.Set<Order>().GroupBy(o => 1)
                        .Select(g => new
                        {
                            CustomerID = (string?)null,
                            OrderDate = (DateTime?)null,
                            Count = g.Count()
                        })),
            elementSorter: e => (e.CustomerID, e.OrderDate));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_of_projected_groupings_with_composite_and_scalar_keys(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().GroupBy(c => new { c.Country, c.City })
                .Where(g => g.Count() > 1)
                .Select(g => new
                {
                    g.Key.Country,
                    City = (string?)g.Key.City,
                    Count = g.Count()
                })
                .Concat(
                    ss.Set<Customer>().GroupBy(c => c.Country)
                        .Where(g => g.Count() > 1)
                        .Select(g => new
                        {
                            Country = g.Key,
                            City = (string?)null,
                            Count = g.Count()
                        })),
            elementSorter: e => (e.Country, e.City));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_of_projected_groupings_by_non_nullable_columns(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<OrderDetail>().GroupBy(od => od.ProductID)
                .Select(g => new
                {
                    ProductID = (int?)g.Key,
                    Quantity = (short?)null,
                    Sum = g.Sum(od => od.UnitPrice)
                })
                .Concat(
                    ss.Set<OrderDetail>().GroupBy(od => od.Quantity)
                        .Select(g => new
                        {
                            ProductID = (int?)null,
                            Quantity = (short?)g.Key,
                            Sum = g.Sum(od => od.UnitPrice)
                        })),
            elementSorter: e => (e.ProductID, e.Quantity));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_of_projected_groupings_with_different_aggregates(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID)
                .Select(g => new
                {
                    CustomerID = g.Key,
                    OrderDate = (DateTime?)null,
                    Value = g.Count()
                })
                .Concat(
                    ss.Set<Order>().GroupBy(o => o.OrderDate)
                        .Select(g => new
                        {
                            CustomerID = (string?)null,
                            OrderDate = g.Key,
                            Value = g.Max(o => o.OrderID)
                        })),
            elementSorter: e => (e.CustomerID, e.OrderDate));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_of_projected_groupings_not_projecting_key(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID)
                .Select(g => new
                {
                    CustomerID = (string?)null,
                    OrderDate = (DateTime?)null,
                    Count = g.Count()
                })
                .Concat(
                    ss.Set<Order>().GroupBy(o => o.OrderDate)
                        .Select(g => new
                        {
                            CustomerID = (string?)null,
                            OrderDate = g.Key,
                            Count = g.Count()
                        })),
            elementSorter: e => (e.CustomerID, e.OrderDate, e.Count));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_of_projected_groupings(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().GroupBy(c => c.Region)
                .Select(g => new
                {
                    Region = g.Key,
                    Count = g.Count()
                })
                .Union(
                    ss.Set<Customer>().GroupBy(c => 1)
                        .Select(g => new
                        {
                            Region = (string?)null,
                            Count = g.Count()
                        })),
            elementSorter: e => (e.Region, e.Count));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_of_projected_groupings_not_projecting_key(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().GroupBy(c => c.Country)
                .Select(g => g.Count())
                .Union(ss.Set<Customer>().GroupBy(c => c.City).Select(g => g.Count())));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_of_projected_groupings_with_collection(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().GroupBy(c => c.City)
                .Select(g => new { City = g.Key, Country = (string?)null })
                .Union(ss.Set<Customer>().GroupBy(c => c.Country).Select(g => new { City = (string?)null, Country = g.Key }))
                .Select(e => new
                {
                    e.City,
                    e.Country,
                    Customers = ss.Set<Customer>().Where(c => c.City == e.City && e.City != null).Select(c => c.CustomerID).ToList()
                }),
            elementSorter: e => (e.City, e.Country),
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.City, a.City);
                Assert.Equal(e.Country, a.Country);
                Assert.Equal(e.Customers.OrderBy(c => c), a.Customers.OrderBy(c => c));
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_of_projected_groupings_with_different_predicates(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().GroupBy(c => c.Country)
                .Where(g => g.Count() > 5)
                .Select(g => new { Country = g.Key, City = (string?)null, Count = g.Count() })
                .Concat(
                    ss.Set<Customer>().GroupBy(c => c.City)
                        .Where(g => g.Count() > 2)
                        .Select(g => new { Country = (string?)null, City = g.Key, Count = g.Count() })),
            elementSorter: e => (e.Country, e.City));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_of_projected_groupings_over_empty_source(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().Where(o => o.OrderID < 0).GroupBy(o => o.CustomerID)
                .Select(g => new { CustomerID = g.Key, Count = g.Count() })
                .Concat(
                    ss.Set<Order>().Where(o => o.OrderID < 0).GroupBy(o => 1)
                        .Select(g => new { CustomerID = (string?)null, Count = g.Count() })),
            assertEmpty: true);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_of_projected_groupings_with_labels(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().GroupBy(c => new { c.Country, c.City })
                .Select(g => new
                {
                    Level = 2,
                    g.Key.Country,
                    g.Key.City,
                    Count = g.Count()
                })
                .Concat(
                    ss.Set<Customer>().GroupBy(c => c.Country)
                        .Select(g => new
                        {
                            Level = 1,
                            Country = g.Key,
                            City = (string?)null,
                            Count = g.Count()
                        }))
                .Concat(
                    ss.Set<Customer>().GroupBy(c => 1)
                        .Select(g => new
                        {
                            Level = 0,
                            Country = (string?)null,
                            City = (string?)null,
                            Count = g.Count()
                        })),
            elementSorter: e => (e.Level, e.Country, e.City));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_of_projected_groupings_with_non_null_padding(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().GroupBy(c => c.Region)
                .Select(g => new { Region = g.Key, Count = g.Count() })
                .Concat(
                    ss.Set<Customer>().GroupBy(c => 1)
                        .Select(g => new { Region = (string?)"All", Count = g.Count() })),
            elementSorter: e => (e.Region, e.Count));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_of_projected_groupings_with_labels_for_the_same_key(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().GroupBy(c => c.Country)
                .Select(g => new { Label = "First", Country = g.Key, Count = g.Count() })
                .Concat(
                    ss.Set<Customer>().GroupBy(c => c.Country)
                        .Select(g => new { Label = "Second", Country = g.Key, Count = g.Count() })),
            elementSorter: e => (e.Label, e.Country));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_of_groupings_with_constant_key_member(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .GroupBy(c => new { Depth = 2, Country = (string?)c.Country, City = (string?)c.City })
                .Concat(ss.Set<Customer>().GroupBy(c => new { Depth = 1, Country = (string?)c.Country, City = (string?)null }))
                .Concat(ss.Set<Customer>().GroupBy(c => new { Depth = 0, Country = (string?)null, City = (string?)null }))
                .Where(g => g.Key.Depth < 2 || g.Count() > 1)
                .Select(g => new
                {
                    g.Key.Depth,
                    IsCountryTotal = g.Key.Depth < 1,
                    g.Key.Country,
                    g.Key.City,
                    Count = g.Count()
                }),
            elementSorter: e => (e.Depth, e.Country, e.City));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Rollup_over_inline_levels(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .SelectMany(_ => new[] { 0, 1, 2 }, (c, depth) => new { Customer = c, Depth = depth })
                .GroupBy(x => new
                {
                    x.Depth,
                    Country = x.Depth >= 1 ? x.Customer.Country : null,
                    City = x.Depth >= 2 ? x.Customer.City : null
                })
                .Select(g => new
                {
                    g.Key.Country,
                    g.Key.City,
                    Customers = g.Select(x => x.Customer.CustomerID).Distinct().Count()
                }),
            elementSorter: e => (e.Country, e.City, e.Customers));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Rollup_over_inline_levels_projecting_level(bool async)
        => AssertQuery(
            async,
            ss => from o in ss.Set<Order>()
                  from depth in new[] { 0, 1, 2 }
                  group o by new
                  {
                      Depth = depth,
                      CustomerID = depth >= 1 ? o.CustomerID : null,
                      OrderDate = depth >= 2 ? o.OrderDate : null
                  }
                  into g
                  where g.Key.Depth < 2 || g.Count() > 1
                  select new
                  {
                      g.Key.Depth,
                      g.Key.CustomerID,
                      g.Key.OrderDate,
                      Count = g.Count(),
                      LastOrder = g.Max(o => o.OrderID)
                  },
            elementSorter: e => (e.Depth, e.CustomerID, e.OrderDate));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Grouping_sets_over_inline_masks(bool async)
        => AssertQuery(
            async,
            ss => from c in ss.Set<Customer>()
                  from mask in new[] { 0b11, 0b10, 0b00 }
                  group c by new
                  {
                      Mask = mask,
                      Country = (mask & 0b01) != 0 ? c.Country : null,
                      Region = (mask & 0b10) != 0 ? c.Region : null
                  }
                  into g
                  select new
                  {
                      g.Key.Mask,
                      g.Key.Country,
                      g.Key.Region,
                      Count = g.Count()
                  },
            elementSorter: e => (e.Mask, e.Country, e.Region));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Rollup_over_inline_levels_reading_level_of_elements(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .SelectMany(_ => new[] { 0, 1 }, (c, depth) => new { Customer = c, Depth = depth })
                .GroupBy(x => new { x.Depth, Country = x.Depth >= 1 ? x.Customer.Country : null })
                .Select(g => new
                {
                    g.Key.Country,
                    Count = g.Count(),
                    Depths = g.Sum(x => x.Depth)
                }),
            elementSorter: e => (e.Country, e.Count));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Cube_over_nested_groupings(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().GroupBy(c => c.Country)
                .Concat(ss.Set<Customer>().GroupBy(_ => (string?)null))
                .SelectMany(a => a.GroupBy(c => c.City)
                    .Concat(a.GroupBy(_ => (string?)null))
                    .Select(b => new
                    {
                        Country = a.Key,
                        City = b.Key,
                        Count = b.Count()
                    })),
            elementSorter: e => (e.Country, e.City, e.Count));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Cube_over_nested_groupings_with_three_dimensions(bool async)
        => AssertQuery(
            async,
            ss => from a in ss.Set<Customer>().GroupBy(c => c.Country).Concat(ss.Set<Customer>().GroupBy(_ => (string?)null))
                  from b in a.GroupBy(c => c.Region).Concat(a.GroupBy(_ => (string?)null))
                  from c in b.GroupBy(c => c.ContactTitle).Concat(b.GroupBy(_ => (string?)null))
                  select new
                  {
                      Country = a.Key,
                      Region = b.Key,
                      ContactTitle = c.Key,
                      Customers = c.Select(x => x.CustomerID).Distinct().Count()
                  },
            elementSorter: e => (e.Country, e.Region, e.ContactTitle, e.Customers));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Cube_over_nested_groupings_with_nested_projection(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().GroupBy(c => c.Country)
                .Concat(ss.Set<Customer>().GroupBy(_ => (string?)null))
                .SelectMany(a => a.GroupBy(c => c.Region)
                    .Concat(a.GroupBy(_ => (string?)null))
                    .SelectMany(b => b.GroupBy(c => c.ContactTitle)
                        .Concat(b.GroupBy(_ => (string?)null))
                        .Where(c => c.Count() > 1)
                        .Select(c => new
                        {
                            Country = a.Key,
                            Region = b.Key,
                            ContactTitle = c.Key,
                            Count = c.Count()
                        }))),
            elementSorter: e => (e.Country, e.Region, e.ContactTitle, e.Count));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Cube_over_nested_groupings_with_two_from_clauses(bool async)
        => AssertQuery(
            async,
            ss => from a in ss.Set<Customer>().GroupBy(c => c.Country).Concat(ss.Set<Customer>().GroupBy(_ => (string?)null))
                  from b in a.GroupBy(c => c.City).Concat(a.GroupBy(_ => (string?)null))
                  select new
                  {
                      Country = a.Key,
                      City = b.Key,
                      Count = b.Count()
                  },
            elementSorter: e => (e.Country, e.City, e.Count));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Nested_groupings_with_result_selector(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().GroupBy(c => c.Country)
                .SelectMany(
                    a => a.GroupBy(c => c.City).Where(b => b.Count() > 1),
                    (x, y) => new
                    {
                        Country = x.Key,
                        City = y.Key,
                        Count = y.Count()
                    }),
            elementSorter: e => (e.Country, e.City));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_of_projected_groupings_with_labels(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().GroupBy(c => c.Country)
                .Select(g => new { Level = 1, Count = g.Count() })
                .Union(ss.Set<Customer>().GroupBy(c => c.City).Select(g => new { Level = 2, Count = g.Count() })),
            elementSorter: e => (e.Level, e.Count));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_of_projected_groupings_with_string_aggregate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().GroupBy(c => c.Country)
                .Select(g => new
                {
                    Country = (string?)g.Key,
                    City = (string?)null,
                    Ids = string.Join(",", g.Select(c => c.CustomerID))
                })
                .Concat(
                    ss.Set<Customer>().GroupBy(c => c.City)
                        .Select(g => new
                        {
                            Country = (string?)null,
                            City = (string?)g.Key,
                            Ids = string.Join(",", g.Select(c => c.CustomerID))
                        })),
            elementSorter: e => (e.Country, e.City),
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.Country, a.Country);
                Assert.Equal(e.City, a.City);
                Assert.Equal(e.Ids.Split(',').Order(), a.Ids.Split(',').Order());
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_of_projected_groupings_with_different_aggregate_arguments(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().GroupBy(c => c.Country)
                .Select(g => new
                {
                    Country = (string?)g.Key,
                    City = (string?)null,
                    Ids = string.Join(",", g.Select(c => c.CustomerID))
                })
                .Concat(
                    ss.Set<Customer>().GroupBy(c => c.City)
                        .Select(g => new
                        {
                            Country = (string?)null,
                            City = (string?)g.Key,
                            Ids = string.Join(";", g.Select(c => c.CustomerID))
                        })),
            elementSorter: e => (e.Country, e.City),
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.Country, a.Country);
                Assert.Equal(e.City, a.City);
                Assert.Equal(e.Ids.Contains(';'), a.Ids.Contains(';'));
                Assert.Equal(e.Ids.Split(',', ';').Order(), a.Ids.Split(',', ';').Order());
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_of_projected_groupings_over_volatile_source(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().Where(o => EF.Functions.Random() >= 0).GroupBy(o => o.CustomerID)
                .Select(g => new { CustomerID = g.Key, OrderDate = (DateTime?)null, Count = g.Count() })
                .Concat(
                    ss.Set<Order>().Where(o => EF.Functions.Random() >= 0).GroupBy(o => o.OrderDate)
                        .Select(g => new { CustomerID = (string?)null, OrderDate = g.Key, Count = g.Count() })),
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID)
                .Select(g => new { CustomerID = g.Key, OrderDate = (DateTime?)null, Count = g.Count() })
                .Concat(
                    ss.Set<Order>().GroupBy(o => o.OrderDate)
                        .Select(g => new { CustomerID = (string?)null, OrderDate = g.Key, Count = g.Count() })),
            elementSorter: e => (e.CustomerID, e.OrderDate));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Rollup_over_inline_levels_over_volatile_source_is_not_translated(bool async)
        => AssertTranslationFailed(
            () => AssertQuery(
                async,
                ss => ss.Set<Customer>().Where(c => EF.Functions.Random() >= 0)
                    .SelectMany(_ => new[] { 0, 1 }, (c, depth) => new { Customer = c, Depth = depth })
                    .GroupBy(x => new { x.Depth, Country = x.Depth >= 1 ? x.Customer.Country : null })
                    .Select(g => new { g.Key.Country, Count = g.Count() })));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Cube_over_nested_groupings_over_volatile_source_is_not_translated(bool async)
        => AssertTranslationFailed(
            () => AssertQuery(
                async,
                ss => ss.Set<Customer>().Where(c => EF.Functions.Random() >= 0).GroupBy(c => c.Country)
                    .SelectMany(a => a.GroupBy(c => c.City)
                        .Concat(a.GroupBy(_ => (string?)null))
                        .Select(b => new { Country = a.Key, City = b.Key, Count = b.Count() }))));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_of_CountBy_with_different_keys(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().CountBy(c => c.Country!)
                .Concat(ss.Set<Customer>().CountBy(c => c.City!)),
            elementSorter: e => (e.Key, e.Value),
            elementAsserter: AssertCountBy);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task CountBy_over_inline_levels(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .SelectMany(_ => new[] { 0, 1 }, (c, depth) => new { Customer = c, Depth = depth })
                .CountBy(x => new { x.Depth, Country = x.Depth >= 1 ? x.Customer.Country : null }),
            elementSorter: e => (e.Key.Depth, e.Key.Country),
            elementAsserter: AssertCountBy);

    protected static int? ClientIdentity(int? value)
        => value;

    #endregion
}
