// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.TestModels.Northwind;

namespace Microsoft.EntityFrameworkCore.Query;

public abstract class NorthwindSetOperationsQueryRelationalTestBase<TFixture>(TFixture fixture)
    : NorthwindSetOperationsQueryTestBase<TFixture>(fixture)
    where TFixture : NorthwindQueryFixtureBase<NoopModelCustomizer>, new()
{
    public override async Task Collection_projection_after_set_operation_fails_if_distinct(bool async)
    {
        var message = (await Assert.ThrowsAsync<InvalidOperationException>(()
            => base.Collection_projection_after_set_operation_fails_if_distinct(async))).Message;

        Assert.Equal(RelationalStrings.InsufficientInformationToIdentifyElementOfCollectionJoin, message);
    }

    public override async Task Collection_projection_before_set_operation_fails(bool async)
    {
        var message = (await Assert.ThrowsAsync<InvalidOperationException>(()
            => base.Collection_projection_before_set_operation_fails(async))).Message;

        Assert.Equal(RelationalStrings.SetOperationsNotAllowedAfterClientEvaluation, message);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Set_operations_over_null_checked_to_one_non_entity_subquery(bool async)
    {
        await AssertQuery(
            async,
            ss =>
            {
                var withOrders =
                    from c in ss.Set<Customer>()
                    let latest = c.Orders
                        .OrderByDescending(o => o.OrderDate)
                        .ThenByDescending(o => o.OrderID)
                        .Select(o => new { o.OrderID, o.OrderDate })
                        .FirstOrDefault()
                    select new
                    {
                        c.CustomerID,
                        c.City,
                        LatestOrderID = latest != null ? latest.OrderID : 0,
                        LatestOrderDate = latest != null ? latest.OrderDate : null
                    };

                var neverOrdered = ss.Set<Customer>()
                    .Where(c => !c.Orders.Any())
                    .Select(c => new
                    {
                        c.CustomerID,
                        c.City,
                        LatestOrderID = 0,
                        LatestOrderDate = (DateTime?)null
                    });

                return withOrders.Concat(neverOrdered);
            },
            elementSorter: e => (e.CustomerID, e.LatestOrderID));

        await AssertQuery(
            async,
            ss =>
            {
                var withOrders =
                    from c in ss.Set<Customer>()
                    let latest = c.Orders
                        .OrderByDescending(o => o.OrderDate)
                        .ThenByDescending(o => o.OrderID)
                        .Select(o => new { o.OrderID, o.OrderDate })
                        .FirstOrDefault()
                    select new
                    {
                        c.CustomerID,
                        c.City,
                        LatestOrderID = latest == null ? 0 : latest.OrderID,
                        LatestOrderDate = latest == null ? null : latest.OrderDate
                    };

                var neverOrdered = ss.Set<Customer>()
                    .Where(c => !c.Orders.Any())
                    .Select(c => new
                    {
                        c.CustomerID,
                        c.City,
                        LatestOrderID = 0,
                        LatestOrderDate = (DateTime?)null
                    });

                return neverOrdered.Union(withOrders);
            },
            elementSorter: e => (e.CustomerID, e.LatestOrderID));
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Append(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Where(c => c.City == "Berlin" || c.City == "Madrid")
                .Select(c => c.CustomerID)
                .Append("ZZZZZ"));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Prepend(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Where(c => c.City == "Berlin" || c.City == "Madrid")
                .Select(c => c.CustomerID)
                .Prepend("AAAAA"));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Append_and_Prepend_followed_by_OrderBy(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Where(c => c.City == "Berlin" || c.City == "Madrid")
                .Select(c => c.CustomerID)
                .Append("ZZZZZ")
                .Prepend("AAAAA")
                .OrderByDescending(id => id),
            assertOrder: true);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Append_followed_by_Count(bool async)
        => AssertCount(
            async,
            ss => ss.Set<Customer>()
                .Where(c => c.City == "Berlin")
                .Select(c => c.CustomerID)
                .Append("ZZZZZ"));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Append_on_collection_navigation_in_projection(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Where(c => c.CustomerID.StartsWith("F"))
                .Select(c => new { c.CustomerID, MaxOrderId = c.Orders.Select(o => o.OrderID).Append(0).Max() }),
            elementSorter: e => e.CustomerID);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Append_parameter_on_collection_navigation_in_predicate(bool async)
    {
        var orderId = 10300;

        return AssertQuery(
            async,
            ss => ss.Set<Customer>().Where(c => c.Orders.Select(o => o.OrderID).Append(orderId).Max() == orderId));
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Prepend_column_on_collection_navigation_in_projection(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .Where(o => o.OrderID < 10260)
                .Select(o => new { o.OrderID, MaxId = o.OrderDetails.Select(od => od.ProductID).Prepend(o.OrderID).Max() }),
            elementSorter: e => e.OrderID);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Append_entity(bool async)
        => AssertTranslationFailed(() => AssertQuery(
            async,
            ss => ss.Set<Customer>().Where(c => c.City == "Berlin").Append(new Customer { CustomerID = "ZZZZZ" })));

    // FISSA and PARIS have no orders, so they have no holder: the left-joined object is null on a row without a match, as a marker
    // column tells. Applying the include reconstructs the object, which must stay null there too.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task LeftJoin_Include_Distinct_dto_unmatched(bool async)
        => AssertQuery(
            async,
            ss => from c in ss.Set<Customer>().Where(c => c.CustomerID.StartsWith("F") || c.CustomerID.StartsWith("P"))
                  join h in ss.Set<Order>().Include(o => o.Customer).Select(o => new OrderHolder { Order = o, Key = o.CustomerID })
                          .Distinct()
                      on c.CustomerID equals h.Key into hs
                  from h in hs.DefaultIfEmpty()
                  select new { c.CustomerID, h },
            elementSorter: e => (e.CustomerID, e.h == null ? 0 : e.h.Order.OrderID),
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.CustomerID, a.CustomerID);
                if (e.h is null)
                {
                    Assert.Null(a.h);
                    return;
                }

                Assert.NotNull(a.h);
                Assert.Equal(e.h.Key, a.h.Key);
                AssertInclude(e.h.Order, a.h.Order, new ExpectedInclude<Order>(o => o.Customer!));
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task LeftJoin_Include_Distinct_anonymous_unmatched(bool async)
        => AssertQuery(
            async,
            ss => from c in ss.Set<Customer>().Where(c => c.CustomerID.StartsWith("F") || c.CustomerID.StartsWith("P"))
                  join h in ss.Set<Order>().Include(o => o.Customer).Select(o => new { Order = o, Key = o.CustomerID })
                          .Distinct()
                      on c.CustomerID equals h.Key into hs
                  from h in hs.DefaultIfEmpty()
                  select new { c.CustomerID, h },
            elementSorter: e => (e.CustomerID, e.h == null ? 0 : e.h.Order.OrderID),
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.CustomerID, a.CustomerID);
                if (e.h is null)
                {
                    Assert.Null(a.h);
                    return;
                }

                Assert.NotNull(a.h);
                AssertInclude(e.h.Order, a.h.Order, new ExpectedInclude<Order>(o => o.Customer!));
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task LeftJoin_Distinct_dto_unmatched(bool async)
        => AssertQuery(
            async,
            ss => from c in ss.Set<Customer>().Where(c => c.CustomerID.StartsWith("F") || c.CustomerID.StartsWith("P"))
                  join h in ss.Set<Order>().Select(o => new OrderHolder { Order = o, Key = o.CustomerID }).Distinct()
                      on c.CustomerID equals h.Key into hs
                  from h in hs.DefaultIfEmpty()
                  select new { c.CustomerID, h },
            elementSorter: e => (e.CustomerID, e.h == null ? 0 : e.h.Order.OrderID),
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.CustomerID, a.CustomerID);
                if (e.h is null)
                {
                    Assert.Null(a.h);
                    return;
                }

                Assert.NotNull(a.h);
                Assert.Equal(e.h.Key, a.h.Key);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task LeftJoin_Distinct_anonymous_unmatched(bool async)
        => AssertQuery(
            async,
            ss => from c in ss.Set<Customer>().Where(c => c.CustomerID.StartsWith("F") || c.CustomerID.StartsWith("P"))
                  join h in ss.Set<Order>().Select(o => new { Order = o, Key = o.CustomerID }).Distinct()
                      on c.CustomerID equals h.Key into hs
                  from h in hs.DefaultIfEmpty()
                  select new { c.CustomerID, h },
            elementSorter: e => (e.CustomerID, e.h == null ? 0 : e.h.Order.OrderID),
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.CustomerID, a.CustomerID);
                if (e.h is null)
                {
                    Assert.Null(a.h);
                    return;
                }

                Assert.NotNull(a.h);
                Assert.Equal(e.h.Key, a.h.Key);
                AssertEqual(e.h.Order, a.h.Order);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task SelectMany_Include_Distinct_DefaultIfEmpty_dto_unmatched(bool async)
        => AssertQuery(
            async,
            ss => from c in ss.Set<Customer>().Where(c => c.CustomerID.StartsWith("F") || c.CustomerID.StartsWith("P"))
                  from h in ss.Set<Order>().Include(o => o.Customer).Where(o => o.CustomerID == c.CustomerID)
                      .Select(o => new OrderHolder { Order = o, Key = o.CustomerID }).Distinct().DefaultIfEmpty()
                  select new { c.CustomerID, h },
            elementSorter: e => (e.CustomerID, e.h == null ? 0 : e.h.Order.OrderID),
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.CustomerID, a.CustomerID);
                if (e.h is null)
                {
                    Assert.Null(a.h);
                    return;
                }

                Assert.NotNull(a.h);
                Assert.Equal(e.h.Key, a.h.Key);
                AssertInclude(e.h.Order, a.h.Order, new ExpectedInclude<Order>(o => o.Customer!));
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task SelectMany_Include_Distinct_DefaultIfEmpty_anonymous_unmatched(bool async)
        => AssertQuery(
            async,
            ss => from c in ss.Set<Customer>().Where(c => c.CustomerID.StartsWith("F") || c.CustomerID.StartsWith("P"))
                  from h in ss.Set<Order>().Include(o => o.Customer).Where(o => o.CustomerID == c.CustomerID)
                      .Select(o => new { Order = o, Key = o.CustomerID }).Distinct().DefaultIfEmpty()
                  select new { c.CustomerID, h },
            elementSorter: e => (e.CustomerID, e.h == null ? 0 : e.h.Order.OrderID),
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.CustomerID, a.CustomerID);
                if (e.h is null)
                {
                    Assert.Null(a.h);
                    return;
                }

                Assert.NotNull(a.h);
                AssertInclude(e.h.Order, a.h.Order, new ExpectedInclude<Order>(o => o.Customer!));
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task SelectMany_Distinct_DefaultIfEmpty_anonymous_unmatched(bool async)
        => AssertQuery(
            async,
            ss => from c in ss.Set<Customer>().Where(c => c.CustomerID.StartsWith("F") || c.CustomerID.StartsWith("P"))
                  from h in ss.Set<Order>().Where(o => o.CustomerID == c.CustomerID)
                      .Select(o => new { Order = o, Key = o.CustomerID }).Distinct().DefaultIfEmpty()
                  select new { c.CustomerID, h },
            elementSorter: e => (e.CustomerID, e.h == null ? 0 : e.h.Order.OrderID),
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.CustomerID, a.CustomerID);
                if (e.h is null)
                {
                    Assert.Null(a.h);
                    return;
                }

                Assert.NotNull(a.h);
                Assert.Equal(e.h.Key, a.h.Key);
                AssertEqual(e.h.Order, a.h.Order);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task LeftJoin_Include_Distinct_dto_unmatched_Distinct(bool async)
        => AssertQuery(
            async,
            ss => (from c in ss.Set<Customer>().Where(c => c.CustomerID.StartsWith("F") || c.CustomerID.StartsWith("P"))
                   join h in ss.Set<Order>().Include(o => o.Customer).Select(o => new OrderHolder { Order = o, Key = o.CustomerID })
                           .Distinct()
                       on c.CustomerID equals h.Key into hs
                   from h in hs.DefaultIfEmpty()
                   select new { c.CustomerID, h }).Distinct(),
            elementSorter: e => (e.CustomerID, e.h == null ? 0 : e.h.Order.OrderID),
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.CustomerID, a.CustomerID);
                if (e.h is null)
                {
                    Assert.Null(a.h);
                    return;
                }

                Assert.NotNull(a.h);
                Assert.Equal(e.h.Key, a.h.Key);
                AssertInclude(e.h.Order, a.h.Order, new ExpectedInclude<Order>(o => o.Customer!));
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task LeftJoin_Include_Distinct_anonymous_unmatched_Distinct(bool async)
        => AssertQuery(
            async,
            ss => (from c in ss.Set<Customer>().Where(c => c.CustomerID.StartsWith("F") || c.CustomerID.StartsWith("P"))
                   join h in ss.Set<Order>().Include(o => o.Customer).Select(o => new { Order = o, Key = o.CustomerID })
                           .Distinct()
                       on c.CustomerID equals h.Key into hs
                   from h in hs.DefaultIfEmpty()
                   select new { c.CustomerID, h }).Distinct(),
            elementSorter: e => (e.CustomerID, e.h == null ? 0 : e.h.Order.OrderID),
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.CustomerID, a.CustomerID);
                if (e.h is null)
                {
                    Assert.Null(a.h);
                    return;
                }

                Assert.NotNull(a.h);
                AssertInclude(e.h.Order, a.h.Order, new ExpectedInclude<Order>(o => o.Customer!));
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task LeftJoin_Distinct_anonymous_unmatched_Distinct(bool async)
        => AssertQuery(
            async,
            ss => (from c in ss.Set<Customer>().Where(c => c.CustomerID.StartsWith("F") || c.CustomerID.StartsWith("P"))
                   join h in ss.Set<Order>().Select(o => new { Order = o, Key = o.CustomerID }).Distinct()
                       on c.CustomerID equals h.Key into hs
                   from h in hs.DefaultIfEmpty()
                   select new { c.CustomerID, h }).Distinct(),
            elementSorter: e => (e.CustomerID, e.h == null ? 0 : e.h.Order.OrderID),
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.CustomerID, a.CustomerID);
                if (e.h is null)
                {
                    Assert.Null(a.h);
                    return;
                }

                Assert.NotNull(a.h);
                Assert.Equal(e.h.Key, a.h.Key);
                AssertEqual(e.h.Order, a.h.Order);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task LeftJoin_Include_Distinct_anonymous_value_member_unmatched_Distinct(bool async)
        => AssertQuery(
            async,
            ss => (from c in ss.Set<Customer>().Where(c => c.CustomerID.StartsWith("F") || c.CustomerID.StartsWith("P"))
                   join h in ss.Set<Order>().Include(o => o.Customer).Select(o => new { Order = o, o.OrderID, Key = o.CustomerID })
                           .Distinct()
                       on c.CustomerID equals h.Key into hs
                   from h in hs.DefaultIfEmpty()
                   select new { c.CustomerID, h }).Distinct(),
            elementSorter: e => (e.CustomerID, e.h == null ? 0 : e.h.OrderID),
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.CustomerID, a.CustomerID);
                if (e.h is null)
                {
                    Assert.Null(a.h);
                    return;
                }

                Assert.NotNull(a.h);
                Assert.Equal(e.h.OrderID, a.h.OrderID);
                AssertInclude(e.h.Order, a.h.Order, new ExpectedInclude<Order>(o => o.Customer!));
            });

    // The DTO's operator == isn't null-safe, so the check that an unmatched row's object is null mustn't call it.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task LeftJoin_Include_Distinct_dto_with_equality_operator_unmatched(bool async)
        => AssertQuery(
            async,
            ss => from c in ss.Set<Customer>().Where(c => c.CustomerID.StartsWith("F") || c.CustomerID.StartsWith("P"))
                  join h in ss.Set<Order>().Include(o => o.Customer)
                          .Select(o => new OrderHolderWithEqualityOperator { Order = o, Key = o.CustomerID })
                          .Distinct()
                      on c.CustomerID equals h.Key into hs
                  from h in hs.DefaultIfEmpty()
                  select new { c.CustomerID, h },
            elementSorter: e => (e.CustomerID, e.h is null ? 0 : e.h.Order.OrderID),
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.CustomerID, a.CustomerID);
                if (e.h is null)
                {
                    Assert.Null(a.h);
                    return;
                }

                Assert.NotNull(a.h);
                Assert.Equal(e.h.Key, a.h.Key);
                AssertInclude(e.h.Order, a.h.Order, new ExpectedInclude<Order>(o => o.Customer!));
            });

    protected class OrderHolderWithEqualityOperator
    {
        public Order Order { get; set; } = null!;
        public string? Key { get; set; }

        public static bool operator ==(OrderHolderWithEqualityOperator left, OrderHolderWithEqualityOperator right)
            => left.Order.OrderID == right.Order.OrderID && left.Key == right.Key;

        public static bool operator !=(OrderHolderWithEqualityOperator left, OrderHolderWithEqualityOperator right)
            => !(left == right);

        public override bool Equals(object? obj)
            => obj is OrderHolderWithEqualityOperator other && this == other;

        public override int GetHashCode()
            => HashCode.Combine(Order.OrderID, Key);
    }
}
