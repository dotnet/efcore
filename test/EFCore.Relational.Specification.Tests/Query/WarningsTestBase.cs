// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.TestModels.Northwind;

// ReSharper disable InconsistentNaming
// ReSharper disable AccessToDisposedClosure

#pragma warning disable RCS1202 // Avoid NullReferenceException.

namespace Microsoft.EntityFrameworkCore.Query;

public abstract class WarningsTestBase<TFixture> : IClassFixture<TFixture>
    where TFixture : NorthwindQueryRelationalFixture<NoopModelCustomizer>, new()
{
    protected WarningsTestBase(TFixture fixture)
    {
        Fixture = fixture;
        fixture.ListLoggerFactory.Clear();
    }

    protected NorthwindContext CreateContext()
        => Fixture.CreateContext();

    [Fact]
    public virtual void Does_not_throw_for_top_level_single()
    {
        using var context = CreateContext();
        var query = context.Orders.Single(x => x.OrderID == 10248);

        Assert.NotNull(query);
    }

    [Fact]
    public virtual void Paging_operation_without_orderby_issues_warning()
    {
        using var context = CreateContext();
        var query = context.Customers.Skip(2).Take(3).ToList();
        Assert.Equal(3, query.Count);
    }

    [Fact]
    public virtual async Task Paging_operation_without_orderby_issues_warning_async()
    {
        using var context = CreateContext();
        var query = await context.Customers.Skip(2).Take(3).ToListAsync();
        Assert.Equal(3, query.Count);
    }

    [Fact]
    public virtual void FirstOrDefault_without_orderby_and_filter_issues_warning_subquery()
    {
        using var context = CreateContext();
        var query = context.Customers.Where(c => c.CustomerID == "ALFKI" && c.Orders.FirstOrDefault()!.OrderID > 1000).ToList();
        Assert.Single(query);

        Assert.Contains(Fixture.ListLoggerFactory.Log, l => l.Id == CoreEventId.FirstWithoutOrderByAndFilterWarning);
    }

    [Fact]
    public virtual void FirstOrDefault_without_orderby_and_filter_issues_warning_subquery_in_projection()
    {
        using var context = CreateContext();
        var query = context.Customers
            .OrderBy(c => c.CustomerID)
            .Select(c => c.Orders.FirstOrDefault()!.OrderDate)
            .ToList();
        Assert.Equal(91, query.Count);

        Assert.Contains(Fixture.ListLoggerFactory.Log, l => l.Id == CoreEventId.FirstWithoutOrderByAndFilterWarning);
    }

    [Fact]
    public virtual void FirstOrDefault_without_orderby_but_with_filter_doesnt_issue_warning_subquery()
    {
        using var context = CreateContext();
        var query = context.Customers
            .OrderBy(c => c.CustomerID)
            .Select(c => c.Orders.FirstOrDefault(o => o.OrderID > 10300)!.OrderDate)
            .ToList();
        Assert.Equal(91, query.Count);

        Assert.DoesNotContain(Fixture.ListLoggerFactory.Log, l => l.Id == CoreEventId.FirstWithoutOrderByAndFilterWarning);
    }

    [Fact]
    public virtual void FirstOrDefault_with_orderby_doesnt_issue_warning_subquery()
    {
        using var context = CreateContext();
        var query = context.Customers
            .OrderBy(c => c.CustomerID)
            .Select(c => c.Orders.OrderBy(o => o.OrderID).FirstOrDefault()!.OrderDate)
            .ToList();
        Assert.Equal(91, query.Count);

        Assert.DoesNotContain(Fixture.ListLoggerFactory.Log, l => l.Id == CoreEventId.FirstWithoutOrderByAndFilterWarning);
    }

    [Fact]
    public virtual void FirstOrDefault_without_orderby_but_with_having_filter_doesnt_issue_warning_subquery()
    {
        using var context = CreateContext();
        var query = context.Customers
            .OrderBy(c => c.CustomerID)
            .Select(c => c.Orders
                .GroupBy(o => o.CustomerID)
                .Where(g => g.Count() > 1)
                .Select(g => g.Count())
                .FirstOrDefault())
            .ToList();
        Assert.Equal(91, query.Count);

        var orderCounts = context.Orders.AsEnumerable().GroupBy(o => o.CustomerID!).ToDictionary(g => g.Key, g => g.Count());
        var expected = context.Customers
            .OrderBy(c => c.CustomerID)
            .Select(c => c.CustomerID)
            .AsEnumerable()
            .Select(id => orderCounts.GetValueOrDefault(id) is > 1 and var count ? count : 0)
            .ToList();
        Assert.Equal(expected, query);
        Assert.Contains(query, count => count > 1);

        Assert.DoesNotContain(Fixture.ListLoggerFactory.Log, l => l.Id == CoreEventId.FirstWithoutOrderByAndFilterWarning);
    }

    [Fact]
    public virtual void FirstOrDefault_without_orderby_but_with_having_filter_doesnt_issue_warning()
    {
        using var context = CreateContext();
        var query = context.Orders
            .GroupBy(o => o.CustomerID)
            .Where(g => g.Count() > 30)
            .Select(g => g.Key)
            .FirstOrDefault();
        Assert.NotNull(query);

        Assert.DoesNotContain(Fixture.ListLoggerFactory.Log, l => l.Id == CoreEventId.FirstWithoutOrderByAndFilterWarning);
    }

    [Fact]
    public virtual void FirstOrDefault_without_orderby_doesnt_issue_warning_subquery_correlated_by_non_key()
    {
        using var context = CreateContext();
        var query = context.Customers
            .OrderBy(c => c.CustomerID)
            .Select(c => context.Employees
                .Where(e => c.City != null && c.City == e.City)
                .Select(e => e.FirstName)
                .FirstOrDefault())
            .ToList();
        Assert.Equal(91, query.Count);

        Assert.DoesNotContain(Fixture.ListLoggerFactory.Log, l => l.Id == CoreEventId.FirstWithoutOrderByAndFilterWarning);
    }

    [Fact]
    public virtual void FirstOrDefault_without_orderby_doesnt_issue_warning_subquery_with_filter_correlated_by_non_key()
    {
        using var context = CreateContext();
        var query = context.Customers
            .OrderBy(c => c.CustomerID)
            .Select(c => c.Orders.FirstOrDefault(o => c.City != null && c.City == o.CustomerID)!.OrderDate)
            .ToList();
        Assert.Equal(91, query.Count);

        Assert.DoesNotContain(Fixture.ListLoggerFactory.Log, l => l.Id == CoreEventId.FirstWithoutOrderByAndFilterWarning);
    }

    [Fact]
    public virtual void FirstOrDefault_without_orderby_but_with_unrelated_outer_null_check_doesnt_issue_warning_subquery()
    {
        using var context = CreateContext();
        var query = context.Customers
            .OrderBy(c => c.CustomerID)
            .Select(c => c.Orders.FirstOrDefault(o => c.City != null)!.OrderDate)
            .ToList();
        Assert.Equal(91, query.Count);

        Assert.DoesNotContain(Fixture.ListLoggerFactory.Log, l => l.Id == CoreEventId.FirstWithoutOrderByAndFilterWarning);
    }

    [Fact]
    public virtual void FirstOrDefault_without_orderby_doesnt_issue_warning_subquery_correlated_by_computed_column()
    {
        using var context = CreateContext();
        var query = context.Customers
            .Select(c => new { Key = c.City ?? c.CustomerID })
            .Distinct()
            .Select(x => context.Orders
                .Where(o => o.CustomerID == x.Key)
                .Select(o => o.OrderDate)
                .FirstOrDefault())
            .ToList();
        Assert.NotEmpty(query);

        Assert.DoesNotContain(Fixture.ListLoggerFactory.Log, l => l.Id == CoreEventId.FirstWithoutOrderByAndFilterWarning);
    }

    [Fact]
    public virtual void FirstOrDefault_without_orderby_doesnt_issue_warning_subquery_correlated_by_foreign_key_over_raw_sql()
    {
        using var context = CreateContext();

        // The raw SQL can filter the rows, so the correlation isn't the only filter, whether the raw SQL is the source of the
        // subquery (directly, through a subquery or through a set operation) or of the outer query
        var orders = context.Orders.FromSqlRaw("SELECT * FROM Orders WHERE OrderID = 10248");
        var query = context.Customers
            .Where(c => c.CustomerID == "VINET")
            .Select(c => new
            {
                Direct = orders.Where(o => o.CustomerID == c.CustomerID).Select(o => o.OrderID).FirstOrDefault(),
                PushedDown = orders.Take(10).Where(o => o.CustomerID == c.CustomerID).Select(o => o.OrderID).FirstOrDefault(),
                SetOperation = orders.Concat(orders).Where(o => o.CustomerID == c.CustomerID).Select(o => o.OrderID).FirstOrDefault()
            })
            .Single();

        Assert.Equal((10248, 10248, 10248), (query.Direct, query.PushedDown, query.SetOperation));

        var customers = context.Customers.FromSqlRaw("SELECT * FROM Customers WHERE CustomerID = 'VINET'");
        var customerId = customers
            .Select(c => context.Orders.Where(o => o.CustomerID == c.CustomerID).Select(o => o.CustomerID).FirstOrDefault())
            .Single();

        Assert.Equal("VINET", customerId);
        Assert.DoesNotContain(Fixture.ListLoggerFactory.Log, l => l.Id == CoreEventId.FirstWithoutOrderByAndFilterWarning);
    }

    [Fact]
    public virtual void FirstOrDefault_without_orderby_issues_warning_subquery_correlated_by_foreign_key_over_set_operation_with_raw_sql()
    {
        using var context = CreateContext();

        // The raw SQL doesn't filter the rows of the first source
        var orders = context.Orders.Concat(context.Orders.FromSqlRaw("SELECT * FROM Orders WHERE OrderID = 10248"));
        var customerId = context.Customers
            .Where(c => c.CustomerID == "VINET")
            .Select(c => orders.Where(o => o.CustomerID == c.CustomerID).Select(o => o.CustomerID).FirstOrDefault())
            .Single();

        Assert.Equal("VINET", customerId);
        Assert.Contains(Fixture.ListLoggerFactory.Log, l => l.Id == CoreEventId.FirstWithoutOrderByAndFilterWarning);
    }

    [Fact]
    public virtual void FirstOrDefault_without_orderby_but_with_filter_doesnt_issue_warning()
    {
        using var context = CreateContext();
        var query = context.Customers.FirstOrDefault(c => c.CustomerID == "ALFKI");
        Assert.NotNull(query);
    }

    [Fact]
    public virtual void Single_SingleOrDefault_without_orderby_doesnt_issue_warning()
    {
        using var context = CreateContext();
        var query1 = context.Customers.Single(c => c.CustomerID == "ALFKI");
        Assert.NotNull(query1);

        var query2 = context.Customers.SingleOrDefault(c => c.CustomerID == "AROUT");
        Assert.NotNull(query2);
    }

    [Fact]
    public virtual void LastOrDefault_with_order_by_does_not_issue_client_eval_warning()
    {
        using var context = CreateContext();
        var query1 = context.Customers
            .Where(c => c.CustomerID == "ALFKI" && c.Orders.OrderBy(o => o.OrderID).LastOrDefault()!.OrderID > 1000).ToList();
        Assert.NotNull(query1);

        var query2 = context.Customers.OrderBy(c => c.CustomerID).LastOrDefault();
        Assert.NotNull(query2);
    }

    [Fact]
    public virtual void Last_with_order_by_does_not_issue_client_eval_warning_if_at_top_level()
    {
        using var context = CreateContext();
        var query = context.Customers.OrderBy(c => c.CustomerID).Last();
        Assert.NotNull(query);
    }

    [Fact]
    public virtual void Max_does_not_issue_client_eval_warning_when_at_top_level()
    {
        using var context = CreateContext();
        var query = context.Orders.Select(o => o.OrderID).Max();
    }

    [Fact]
    public virtual void Comparing_collection_navigation_to_null_issues_possible_unintended_consequences_warning()
    {
        using var context = CreateContext();
        var query = context.Customers.Where(c => c.Orders != null).ToList();
        Assert.Equal(91, query.Count);
    }

    [Fact]
    public virtual void Comparing_two_collections_together_issues_possible_unintended_reference_comparison_warning()
    {
        using var context = CreateContext();
        var query = context.Customers.Where(c => c.Orders == c.Orders).ToList();
        Assert.Equal(91, query.Count);
    }

    protected TFixture Fixture { get; }
}
