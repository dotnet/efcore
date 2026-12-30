// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.TestModels.Northwind;

namespace Microsoft.EntityFrameworkCore.BulkUpdates;

public abstract class NorthwindBulkUpdatesRelationalTestBase<TFixture> : NorthwindBulkUpdatesTestBase<TFixture>
    where TFixture : NorthwindBulkUpdatesRelationalFixture<NoopModelCustomizer>, new()
{
    protected NorthwindBulkUpdatesRelationalTestBase(TFixture fixture, ITestOutputHelper testOutputHelper)
        : base(fixture)
    {
        ClearLog();
        Fixture.TestSqlLoggerFactory.SetTestOutputHelper(testOutputHelper);
    }

    public override Task Delete_non_entity_projection(bool async)
        => AssertTranslationFailed(
            RelationalStrings.ExecuteDeleteOnNonEntityType,
            () => base.Delete_non_entity_projection(async));

    public override Task Delete_non_entity_projection_2(bool async)
        => AssertTranslationFailed(
            RelationalStrings.ExecuteDeleteOnNonEntityType,
            () => base.Delete_non_entity_projection_2(async));

    public override Task Delete_non_entity_projection_3(bool async)
        => AssertTranslationFailed(
            RelationalStrings.ExecuteDeleteOnNonEntityType,
            () => base.Delete_non_entity_projection_3(async));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Delete_FromSql_converted_to_subquery(bool async)
        => TestHelpers.ExecuteWithStrategyInTransactionAsync(
            Fixture.CreateContext,
            (facade, transaction) => Fixture.UseTransaction(facade, transaction),
            async context =>
            {
                var queryable = context.Set<OrderDetail>().FromSqlRaw(
                    NormalizeDelimitersInRawString(
                        @"SELECT [OrderID], [ProductID], [UnitPrice], [Quantity], [Discount]
FROM [Order Details]
WHERE [OrderID] < 10300"));

                if (async)
                {
                    await queryable.ExecuteDeleteAsync();
                }
                else
                {
                    queryable.ExecuteDelete();
                }
            });

    public override Task Update_without_property_to_set_throws(bool async)
        => AssertTranslationFailed(
            RelationalStrings.NoSetPropertyInvocation,
            () => base.Update_without_property_to_set_throws(async));

    public override Task Update_with_invalid_lambda_in_set_property_throws(bool async)
        => AssertTranslationFailed(
            RelationalStrings.InvalidPropertyInSetProperty(
                new ExpressionPrinter().PrintExpression((OrderDetail o) => o.MaybeScalar(e => e.OrderID))),
            () => base.Update_with_invalid_lambda_in_set_property_throws(async));

    public override Task Update_multiple_tables_throws(bool async)
        => AssertTranslationFailed(
            RelationalStrings.MultipleTablesInExecuteUpdate("o => o.e.OrderDate", "o => o.Customer.ContactName"),
            () => base.Update_multiple_tables_throws(async));

    public override Task Update_unmapped_property_throws(bool async)
        => AssertTranslationFailed(
            RelationalStrings.InvalidPropertyInSetProperty("c => c.IsLondon"),
            () => base.Update_unmapped_property_throws(async));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Update_FromSql_set_constant(bool async)
        => TestHelpers.ExecuteWithStrategyInTransactionAsync(
            Fixture.CreateContext,
            (facade, transaction) => Fixture.UseTransaction(facade, transaction),
            async context =>
            {
                var queryable = context.Set<Customer>().FromSqlRaw(
                    NormalizeDelimitersInRawString(
                        @"SELECT [Region], [PostalCode], [Phone], [Fax], [CustomerID], [Country], [ContactTitle], [ContactName], [CompanyName], [City], [Address]
FROM [Customers]
WHERE [CustomerID] LIKE 'A%'"));

                if (async)
                {
                    await queryable.ExecuteUpdateAsync(s => s.SetProperty(c => c.ContactName, "Updated"));
                }
                else
                {
                    queryable.ExecuteUpdate(s => s.SetProperty(c => c.ContactName, "Updated"));
                }
            });

    [Theory, MemberData(nameof(IsAsyncData))] // #37771
    public virtual Task Update_with_select_mixed_entity_scalar_anonymous_projection(bool async)
        => TestHelpers.ExecuteWithStrategyInTransactionAsync(
            Fixture.CreateContext,
            (facade, transaction) => Fixture.UseTransaction(facade, transaction),
            async context =>
            {
                var queryable = context.Set<Customer>().Select(c => new { Entity = c, c.ContactName });

                if (async)
                {
                    await queryable.ExecuteUpdateAsync(s => s.SetProperty(c => c.Entity.ContactName, "Updated"));
                }
                else
                {
                    queryable.ExecuteUpdate(s => s.SetProperty(c => c.Entity.ContactName, "Updated"));
                }
            });

    [Theory, MemberData(nameof(IsAsyncData))] // #37771
    public virtual Task Update_with_select_scalar_anonymous_projection(bool async)
        => TestHelpers.ExecuteWithStrategyInTransactionAsync(
            Fixture.CreateContext,
            (facade, transaction) => Fixture.UseTransaction(facade, transaction),
            async context =>
            {
                var queryable = context.Set<Customer>().Select(c => new { c.ContactName, c.City });

                if (async)
                {
                    await queryable.ExecuteUpdateAsync(s => s.SetProperty(c => c.ContactName, "Updated"));
                }
                else
                {
                    queryable.ExecuteUpdate(s => s.SetProperty(c => c.ContactName, "Updated"));
                }
            });

    [Theory, MemberData(nameof(IsAsyncData))] // #40149
    public virtual Task Update_with_select_collection_used_multiple_times(bool async)
        => TestHelpers.ExecuteWithStrategyInTransactionAsync(
            Fixture.CreateContext,
            (facade, transaction) => Fixture.UseTransaction(facade, transaction),
            async context =>
            {
                var customers = context.Set<Customer>().Where(c => c.CustomerID == "FRANK");
                var queryable = customers.Select(c => new
                {
                    c.ContactName,
                    c.City,
                    c.Region,
                    c.Country,
                    c.Orders,
                    Queryable = context.Set<Order>().Where(o => o.CustomerID == c.CustomerID)
                });

                await Update(queryable, s => s
                    .SetProperty(c => c.ContactName, c => c.Orders.Where(o => o.OrderID > 10800).Count().ToString())
                    .SetProperty(c => c.City, c => c.Orders.Count().ToString())
                    .SetProperty(c => c.Region, c => c.Queryable.Where(o => o.OrderID > 10800).Count().ToString())
                    .SetProperty(c => c.Country, c => c.Queryable.Count().ToString()));

                // The filter in one setter must not affect the next one
                var customer = await customers.AsNoTracking().SingleAsync();
                Assert.Equal("3", customer.ContactName);
                Assert.Equal("15", customer.City);
                Assert.Equal("3", customer.Region);
                Assert.Equal("15", customer.Country);

                async Task<int> Update<T>(IQueryable<T> source, Action<UpdateSettersBuilder<T>> setters)
                    => async ? await source.ExecuteUpdateAsync(setters) : source.ExecuteUpdate(setters);
            });

    protected static async Task AssertTranslationFailed(string details, Func<Task> query)
    {
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(query);
        Assert.StartsWith(CoreStrings.NonQueryTranslationFailed("")[..^1], exception.Message);
        var innerException = Assert.IsType<InvalidOperationException>(exception.InnerException);
        Assert.Equal(details, innerException.Message);
    }

    protected string NormalizeDelimitersInRawString(string sql)
        => Fixture.TestStore.NormalizeDelimitersInRawString(sql);

    protected virtual void ClearLog()
        => Fixture.TestSqlLoggerFactory.Clear();
}
