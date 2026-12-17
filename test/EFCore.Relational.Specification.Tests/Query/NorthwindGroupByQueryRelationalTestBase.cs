// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.TestModels.Northwind;

namespace Microsoft.EntityFrameworkCore.Query;

public abstract class NorthwindGroupByQueryRelationalTestBase<TFixture>(TFixture fixture) : NorthwindGroupByQueryTestBase<TFixture>(fixture)
    where TFixture : NorthwindQueryFixtureBase<NoopModelCustomizer>, new()
{
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task SelectMany_DefaultIfEmpty_over_GroupBy(bool async)
        => AssertQuery(
            async,
            ss => from p in ss.Set<Product>()
                  from t in ss.Set<OrderDetail>()
                      .Where(od => od.ProductID < 10)
                      .GroupBy(od => od.ProductID, od => od.Quantity)
                      .Select((IGrouping<int, short> g) => new { g.Key, Sum = g.Sum(int (short q) => q) })
                      .Where(t => t.Key == p.ProductID)
                      .DefaultIfEmpty()
                  select new { p.ProductID, Key = (int?)t!.Key, Sum = (int?)t.Sum ?? 0 },
            expectedQuery: ss => from p in ss.Set<Product>()
                                 from t in ss.Set<OrderDetail>()
                                     .Where(od => od.ProductID < 10)
                                     .GroupBy(od => od.ProductID, od => od.Quantity)
                                     .Select((IGrouping<int, short> g) => new { g.Key, Sum = g.Sum(int (short q) => q) })
                                     .Where(t => t.Key == p.ProductID)
                                     .DefaultIfEmpty()
                                 select new { p.ProductID, Key = t == null ? (int?)null : t.Key, Sum = t == null ? 0 : t.Sum },
            elementSorter: e => e.ProductID);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task SelectMany_DefaultIfEmpty_over_Distinct(bool async)
        => AssertQuery(
            async,
            ss => from p in ss.Set<Product>()
                  from t in ss.Set<OrderDetail>()
                      .Where(od => od.ProductID < 10)
                      .Select(od => new { Key = od.ProductID, od.Quantity })
                      .Distinct()
                      .Where(t => t.Key == p.ProductID)
                      .DefaultIfEmpty()
                  select new { p.ProductID, Key = (int?)t!.Key, Quantity = (int?)t.Quantity ?? 0 },
            expectedQuery: ss => from p in ss.Set<Product>()
                                 from t in ss.Set<OrderDetail>()
                                     .Where(od => od.ProductID < 10)
                                     .Select(od => new { Key = od.ProductID, od.Quantity })
                                     .Distinct()
                                     .Where(t => t.Key == p.ProductID)
                                     .DefaultIfEmpty()
                                 select new
                                 {
                                     p.ProductID,
                                     Key = t == null ? (int?)null : t.Key,
                                     Quantity = t == null ? 0 : (int)t.Quantity
                                 },
            elementSorter: e => (e.ProductID, e.Quantity));

    // The result selector of a lifted grouping projection runs on the client, but isn't a child of the shaper, so VisitShapedQuery's
    // verification doesn't reach it; ApplyGroupByResultSelector verifies it separately. Without that, the captured instance would be
    // rooted in the compiled query cache instead of being reported.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_selecting_grouping_element_list_with_captured_instance(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID)
                .Select(g => new { Orders = g.Select(e => e.OrderID).ToList(), Instance = this }));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Final_GroupBy_nullable_value_type_key_with_split_Include(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().Where(c => c.CustomerID.StartsWith("F") || c.CustomerID.StartsWith("P"))
                .Include(c => c.Orders)
                .AsSplitQuery()
                .GroupBy(c => c.Orders.Max(o => o.EmployeeID)),
            elementSorter: e => e.Key,
            elementAsserter: (e, a) => AssertGrouping(
                e, a,
                elementSorter: c => c.CustomerID,
                elementAsserter: (ee, aa) => AssertInclude(ee, aa, new ExpectedInclude<Customer>(c => c.Orders))));

    // A provider aggregate such as string.Join has no subquery fallback, so as an element of an inline collection - whose scope isn't
    // known until Contains lifts it into an IN - it can only be folded in once the final SQL tree shows that's safe.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_string_aggregate_as_element_of_inline_collection_Contains(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().GroupBy(c => c.City)
                .Select(g => new { g.Key, IsAlfki = new[] { string.Join("|", g.Select(c => c.CustomerID)), "" }.Contains("ALFKI") }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_string_aggregate_as_element_of_inline_collection_Contains_in_predicate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().GroupBy(c => c.City)
                .Where(g => new[] { string.Join("|", g.Select(c => c.CustomerID)), "" }.Contains("ALFKI"))
                .Select(g => g.Key));

    // The expected query lowercases invariantly: under a culture such as tr-TR, ToLower would turn the I of ALFKI into a dotless ı,
    // which the database's LOWER doesn't.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_wrapped_string_aggregate_as_element_of_inline_collection_Contains(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().GroupBy(c => c.City)
                .Select(g => new
                {
                    g.Key, IsAlfki = new[] { string.Join("|", g.Select(c => c.CustomerID)).ToLower(), "" }.Contains("alfki")
                }),
            ss => ss.Set<Customer>().GroupBy(c => c.City)
                .Select(g => new
                {
                    g.Key,
                    IsAlfki = new[] { string.Join("|", g.Select(c => c.CustomerID)).ToLowerInvariant(), "" }.Contains("alfki")
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_trimmed_string_aggregate_as_element_of_inline_collection_Contains(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().GroupBy(c => c.City)
                .Select(g => new
                {
                    g.Key, IsAlfki = new[] { string.Join("|", g.Select(c => c.CustomerID)).Trim(), "" }.Contains("ALFKI")
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_string_aggregate_StartsWith_constant_as_element_of_inline_collection_Contains(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().GroupBy(c => c.City)
                .Select(g => new
                {
                    g.Key, A = new[] { string.Join("|", g.Select(c => c.CustomerID)).StartsWith("ALF") ? "y" : "n", "" }.Contains("y")
                }),
            elementSorter: e => e.Key);

    // A pattern which isn't a constant or parameter can't be escaped for LIKE, so it is compared against a prefix of the aggregate.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_string_aggregate_StartsWith_column_as_element_of_inline_collection_Contains(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().GroupBy(c => c.CustomerID.Substring(0, 1))
                .Select(g => new
                {
                    g.Key,
                    A = new[] { string.Join("|", g.Select(c => c.CustomerID)).StartsWith(g.Key) ? "y" : "n", "" }.Contains("y")
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_under_date_part_as_element_of_inline_collection_Contains(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID)
                .Select(g => new { g.Key, A = new[] { g.Max(o => o.OrderDate)!.Value.Year, 0 }.Contains(1998) }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_aggregate_under_date_add_as_element_of_inline_collection_Contains(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.CustomerID)
                .Select(g => new
                {
                    g.Key, A = new[] { g.Max(o => o.OrderDate)!.Value.AddDays(1), DateTime.MinValue }.Contains(new DateTime(1998, 5, 7))
                }),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Select_Count_in_collection_projection_split(bool async)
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
                })
                .AsSplitQuery(),
            assertOrder: true,
            elementAsserter: (e, a) =>
            {
                AssertEqual(e.Key, a.Key);
                AssertCollection(e.Customers, a.Customers, ordered: true);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Select_string_aggregate_Where_with_subquery(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().Where(o => o.OrderID < 10260).GroupBy(o => o.EmployeeID)
                .Select(g => new { g.Key, Customers = string.Join(",", g.Select(o => o.CustomerID)) })
                .Where(x => ss.Set<Customer>().Any(c => c.CustomerID == x.Customers)),
            elementSorter: e => e.Key);

    // The aggregate has no subquery to fall back to, but names only the outer query's columns, so the outer query computes it.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Select_ordered_string_aggregate_Where_with_subquery(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().Where(o => o.OrderID < 10260).GroupBy(o => o.EmployeeID)
                .Select(g => new
                {
                    g.Key, Customers = string.Join(",", g.OrderBy(o => o.OrderID).Select(o => o.CustomerID)), Max = g.Max(o => o.OrderID)
                })
                .Where(x => ss.Set<Customer>().Any(c => c.CustomerID == x.Customers && c.CompanyName.Length < x.Max)),
            elementSorter: e => e.Key);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_string_aggregate_over_outer_grouping_as_element_of_inline_collection_Contains_from_inner_query(
        bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().Where(o => o.OrderID < 10250).GroupBy(o => o.CustomerID)
                .Select(g => new
                {
                    g.Key,
                    Contains = ss.Set<Employee>().Where(e => e.City == "Seattle").GroupBy(e => e.City)
                        .Select(g2 => new[] { string.Join("|", g.Select(o => o.CustomerID)), "" }.Contains("VINET"))
                        .FirstOrDefault()
                }),
            elementSorter: e => e.Key);

    // Folded into the inner query, an aggregate over the outer grouping that also names the inner query's columns would be evaluated
    // over the inner query's rows; with no subquery to fall back to, it can't be translated.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_string_aggregate_as_element_of_inline_collection_Contains_from_inner_query(bool async)
        => AssertTranslationFailed(() => AssertQuery(
            async,
            StringAggregateInInlineCollectionFromInnerQuery));

    private static IQueryable<bool> StringAggregateInInlineCollectionFromInnerQuery(ISetSource ss)
        => ss.Set<Order>().GroupBy(o => o.CustomerID)
            .Select(g => ss.Set<Employee>().Where(e => e.City == "Seattle").GroupBy(e => e.City)
                .Select(g2 => new[] { string.Join("|", g.Select(o => o.CustomerID + g2.Key)), "" }.Contains("ALFKISeattle"))
                .FirstOrDefault());

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_of_groupings_Select_untranslatable_aggregate(bool async)
        => AssertTranslationFailed(
            () => AssertQuery(
                async,
                ss => ss.Set<Order>().GroupBy(o => new { o.CustomerID, OrderDate = (DateTime?)null })
                    .Concat(ss.Set<Order>().GroupBy(o => new { CustomerID = (string?)null, o.OrderDate }))
                    .Select(g => new
                    {
                        g.Key.CustomerID,
                        g.Key.OrderDate,
                        Count = g.Count(o => ClientIdentity(o.OrderID) == 1)
                    })));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_of_groupings_Select_first_element(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().GroupBy(o => new { o.CustomerID, OrderDate = (DateTime?)null })
                .Concat(ss.Set<Order>().GroupBy(o => new { CustomerID = (string?)null, o.OrderDate }))
                .Select(g => g.OrderBy(o => o.OrderID).First()),
            elementSorter: e => e.OrderID);
}
