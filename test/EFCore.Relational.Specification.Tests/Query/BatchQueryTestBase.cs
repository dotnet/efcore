// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore.Query.Internal;
using Microsoft.EntityFrameworkCore.TestModels.Northwind;

// ReSharper disable InconsistentNaming
// ReSharper disable ConvertToConstant.Local
namespace Microsoft.EntityFrameworkCore.Query;

public abstract class BatchQueryTestBase<TFixture> : QueryTestBase<TFixture>
    where TFixture : NorthwindQueryRelationalFixture<NoopModelCustomizer>, new()
{
    protected BatchQueryTestBase(TFixture fixture)
        : base(fixture)
        => Fixture.TestSqlLoggerFactory.Clear();

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Batch_two_queries_returns_both_result_sets(bool async)
    {
        using var context = CreateContext();

        using var batch = async
            ? await context.BatchAsync(
                ctx => ctx.Set<Customer>().Where(c => c.City == "London").OrderBy(c => c.CustomerID),
                ctx => ctx.Set<Order>().Where(o => o.OrderID < 10260).OrderBy(o => o.OrderID))
            : context.Batch(
                ctx => ctx.Set<Customer>().Where(c => c.City == "London").OrderBy(c => c.CustomerID),
                ctx => ctx.Set<Order>().Where(o => o.OrderID < 10260).OrderBy(o => o.OrderID));

        var customers = async
            ? await batch.NextAsListAsync<Customer>()
            : batch.NextAsList<Customer>();
        var orders = async
            ? await batch.NextAsListAsync<Order>()
            : batch.NextAsList<Order>();

        Assert.Equal(6, customers.Count);
        Assert.All(customers, c => Assert.Equal("London", c.City));
        Assert.Equal(12, orders.Count);
        Assert.All(orders, o => Assert.True(o.OrderID < 10260));
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Batch_executes_as_single_command(bool async)
    {
        using var context = CreateContext();
        Fixture.TestSqlLoggerFactory.Clear();

        using var batch = async
            ? await context.BatchAsync(
                ctx => ctx.Set<Customer>().Where(c => c.City == "London"),
                ctx => ctx.Set<Employee>().Where(e => e.City == "London"))
            : context.Batch(
                ctx => ctx.Set<Customer>().Where(c => c.City == "London"),
                ctx => ctx.Set<Employee>().Where(e => e.City == "London"));

        var customers = async
            ? await batch.NextAsListAsync<Customer>()
            : batch.NextAsList<Customer>();
        var employees = async
            ? await batch.NextAsListAsync<Employee>()
            : batch.NextAsList<Employee>();

        Assert.Equal(6, customers.Count);
        Assert.Equal(4, employees.Count);
        Assert.Single(Fixture.TestSqlLoggerFactory.SqlStatements);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Batch_with_parameters_in_each_query(bool async)
    {
        using var context = CreateContext();

        var city = "London";
        var orderId = 10260;

        using var batch = async
            ? await context.BatchAsync(
                ctx => ctx.Set<Customer>().Where(c => c.City == city),
                ctx => ctx.Set<Order>().Where(o => o.OrderID < orderId))
            : context.Batch(
                ctx => ctx.Set<Customer>().Where(c => c.City == city),
                ctx => ctx.Set<Order>().Where(o => o.OrderID < orderId));

        var customers = async
            ? await batch.NextAsListAsync<Customer>()
            : batch.NextAsList<Customer>();
        var orders = async
            ? await batch.NextAsListAsync<Order>()
            : batch.NextAsList<Order>();

        Assert.Equal(6, customers.Count);
        Assert.Equal(12, orders.Count);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Batch_with_same_parameter_name_in_both_queries(bool async)
    {
        using var context = CreateContext();

        using var batch = async
            ? await context.BatchAsync(CustomersQuery(), EmployeesQuery())
            : context.Batch(CustomersQuery(), EmployeesQuery());

        var customers = async
            ? await batch.NextAsListAsync<Customer>()
            : batch.NextAsList<Customer>();
        var employees = async
            ? await batch.NextAsListAsync<Employee>()
            : batch.NextAsList<Employee>();

        Assert.Equal(6, customers.Count);
        Assert.All(customers, c => Assert.Equal("London", c.City));
        Assert.Equal(2, employees.Count);
        Assert.All(employees, e => Assert.Equal("Seattle", e.City));

        static Expression<Func<NorthwindContext, object>> CustomersQuery()
        {
            var city = "London";
            return ctx => ctx.Set<Customer>().Where(c => c.City == city);
        }

        static Expression<Func<NorthwindContext, object>> EmployeesQuery()
        {
            var city = "Seattle";
            return ctx => ctx.Set<Employee>().Where(e => e.City == city);
        }
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Batch_with_execute_delete(bool async)
    {
        using var context = CreateContext();
        await context.Database.CreateExecutionStrategy().ExecuteAsync(
            async () =>
            {
                await using var transaction = async
                    ? await context.Database.BeginTransactionAsync()
                    : context.Database.BeginTransaction();

                using var batch = async
                    ? await context.BatchAsync(
                        ctx => ctx.Set<Customer>().Where(c => c.City == "London"),
                        ctx => ctx.Set<OrderDetail>().Where(od => od.OrderID == 10248).ExecuteDelete(),
                        ctx => ctx.Set<OrderDetail>().Where(od => od.OrderID == 10248))
                    : context.Batch(
                        ctx => ctx.Set<Customer>().Where(c => c.City == "London"),
                        ctx => ctx.Set<OrderDetail>().Where(od => od.OrderID == 10248).ExecuteDelete(),
                        ctx => ctx.Set<OrderDetail>().Where(od => od.OrderID == 10248));

                var customers = async
                    ? await batch.NextAsListAsync<Customer>()
                    : batch.NextAsList<Customer>();
                var rowsAffected = async
                    ? await batch.NextAsRowsAffectedAsync()
                    : batch.NextAsRowsAffected();
                var remainingDetails = async
                    ? await batch.NextAsListAsync<OrderDetail>()
                    : batch.NextAsList<OrderDetail>();

                Assert.Equal(6, customers.Count);
                Assert.Equal(3, rowsAffected);

                // The query following the delete in the same command sees the deletion
                Assert.Empty(remainingDetails);
            });
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Batch_with_execute_update(bool async)
    {
        using var context = CreateContext();
        await context.Database.CreateExecutionStrategy().ExecuteAsync(
            async () =>
            {
                await using var transaction = async
                    ? await context.Database.BeginTransactionAsync()
                    : context.Database.BeginTransaction();

                using var batch = async
                    ? await context.BatchAsync(
                        ctx => ctx.Set<Customer>().Where(c => c.City == "London")
                            .ExecuteUpdate(s => s.SetProperty(c => c.ContactName, "Updated")),
                        ctx => ctx.Set<Customer>().Where(c => c.ContactName == "Updated"))
                    : context.Batch(
                        ctx => ctx.Set<Customer>().Where(c => c.City == "London")
                            .ExecuteUpdate(s => s.SetProperty(c => c.ContactName, "Updated")),
                        ctx => ctx.Set<Customer>().Where(c => c.ContactName == "Updated"));

                var rowsAffected = async
                    ? await batch.NextAsRowsAffectedAsync()
                    : batch.NextAsRowsAffected();
                var updatedCustomers = async
                    ? await batch.NextAsListAsync<Customer>()
                    : batch.NextAsList<Customer>();

                Assert.Equal(6, rowsAffected);

                // The query following the update in the same command sees the updated values
                Assert.Equal(6, updatedCustomers.Count);
                Assert.All(updatedCustomers, c => Assert.Equal("Updated", c.ContactName));
            });
    }

    [Fact]
    public virtual async Task Batch_with_execute_delete_async_form()
    {
        using var context = CreateContext();
        await context.Database.CreateExecutionStrategy().ExecuteAsync(
            async () =>
            {
                await using var transaction = await context.Database.BeginTransactionAsync();

                await using var batch = await context.BatchAsync(
                    ctx => ctx.Set<OrderDetail>().Where(od => od.OrderID == 10248).ExecuteDeleteAsync(CancellationToken.None));

                var rowsAffected = await batch.NextAsRowsAffectedAsync();

                Assert.Equal(3, rowsAffected);
            });
    }

    [Fact]
    public virtual void Batch_throws_when_consuming_rows_affected_as_list()
    {
        using var context = CreateContext();
        context.Database.CreateExecutionStrategy().Execute(
            () =>
            {
                using var transaction = context.Database.BeginTransaction();

                using var batch = context.Batch(ctx => ctx.Set<OrderDetail>().Where(od => od.OrderID == 10248).ExecuteDelete());

                Assert.Equal(
                    RelationalStrings.BatchQueryExpectedRowsAffected,
                    Assert.Throws<InvalidOperationException>(() => batch.NextAsList<OrderDetail>()).Message);
            });
    }

    [Fact]
    public virtual void Batch_throws_when_consuming_query_as_rows_affected()
    {
        using var context = CreateContext();

        using var batch = context.Batch(ctx => ctx.Set<Customer>().Where(c => c.City == "London"));

        Assert.Equal(
            RelationalStrings.BatchQueryExpectedQueryResults,
            Assert.Throws<InvalidOperationException>(() => batch.NextAsRowsAffected()).Message);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Batch_with_anonymous_type_projection(bool async)
    {
        using var context = CreateContext();

        var customerStats = BatchQuery.Create((NorthwindContext ctx) => ctx.Set<Customer>()
            .Where(c => c.City == "London")
            .OrderBy(c => c.CustomerID)
            .Select(c => new { c.CustomerID, c.City, OrderCount = c.Orders.Count() }));
        var employeeNames = BatchQuery.Create((NorthwindContext ctx) => ctx.Set<Employee>()
            .Where(e => e.City == "London")
            .Select(e => new { e.EmployeeID, e.FirstName }));

        using var batch = async
            ? await context.BatchAsync(customerStats, employeeNames)
            : context.Batch(customerStats, employeeNames);

        var stats = async
            ? await batch.NextAsListAsync(customerStats)
            : batch.NextAsList(customerStats);
        var names = async
            ? await batch.NextAsListAsync(employeeNames)
            : batch.NextAsList(employeeNames);

        Assert.Equal(6, stats.Count);
        Assert.All(stats, s => Assert.Equal("London", s.City));
        Assert.Equal("AROUT", stats[0].CustomerID);
        Assert.Equal(13, stats[0].OrderCount);
        Assert.Equal(4, names.Count);
        Assert.All(names, n => Assert.False(string.IsNullOrEmpty(n.FirstName)));
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Batch_query_wrapper_mixed_with_plain_lambda(bool async)
    {
        using var context = CreateContext();

        var orderIds = BatchQuery.Create((NorthwindContext ctx) => ctx.Set<Order>()
            .Where(o => o.CustomerID == "AROUT")
            .OrderBy(o => o.OrderID)
            .Select(o => new { o.OrderID }));

        using var batch = async
            ? await context.BatchAsync(
                ctx => ctx.Set<Customer>().Where(c => c.City == "London"),
                orderIds)
            : context.Batch(
                ctx => ctx.Set<Customer>().Where(c => c.City == "London"),
                orderIds);

        var customers = async
            ? await batch.NextAsListAsync<Customer>()
            : batch.NextAsList<Customer>();
        var ids = new List<int>();
        if (async)
        {
            await foreach (var row in batch.NextAsAsyncEnumerable(orderIds))
            {
                ids.Add(row.OrderID);
            }
        }
        else
        {
            foreach (var row in batch.NextAsEnumerable(orderIds))
            {
                ids.Add(row.OrderID);
            }
        }

        Assert.Equal(6, customers.Count);
        Assert.Equal(13, ids.Count);
        Assert.Equal(10355, ids[0]);
    }

    [Fact]
    public virtual void Batch_throws_for_unsupported_expression()
    {
        using var context = CreateContext();

        var message = Assert.Throws<InvalidOperationException>(
            () => context.Batch(ctx => ctx.Set<Customer>().Count())).Message;

        Assert.Contains("cannot be batched", message);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Batch_with_collection_include(bool async)
    {
        using var context = CreateContext();

        using var batch = async
            ? await context.BatchAsync(
                ctx => ctx.Set<Customer>().Include(c => c.Orders).Where(c => c.City == "London").OrderBy(c => c.CustomerID),
                ctx => ctx.Set<Employee>().Where(e => e.City == "London"))
            : context.Batch(
                ctx => ctx.Set<Customer>().Include(c => c.Orders).Where(c => c.City == "London").OrderBy(c => c.CustomerID),
                ctx => ctx.Set<Employee>().Where(e => e.City == "London"));

        var customers = async
            ? await batch.NextAsListAsync<Customer>()
            : batch.NextAsList<Customer>();
        var employees = async
            ? await batch.NextAsListAsync<Employee>()
            : batch.NextAsList<Employee>();

        Assert.Equal(6, customers.Count);
        Assert.All(customers, c => Assert.True(c.Orders.Count > 0));
        Assert.Equal(4, employees.Count);
    }

    [Fact]
    public virtual void Batch_next_as_enumerable_streams()
    {
        using var context = CreateContext();

        using var batch = context.Batch(
            ctx => ctx.Set<Customer>().Where(c => c.City == "London").OrderBy(c => c.CustomerID),
            ctx => ctx.Set<Employee>().Where(e => e.City == "London"));

        var customerCount = 0;
        foreach (var customer in batch.NextAsEnumerable<Customer>())
        {
            Assert.Equal("London", customer.City);
            customerCount++;
        }

        var employees = batch.NextAsList<Employee>();

        Assert.Equal(6, customerCount);
        Assert.Equal(4, employees.Count);
    }

    [Fact]
    public virtual async Task Batch_next_as_async_enumerable()
    {
        using var context = CreateContext();

        await using var batch = await context.BatchAsync(
            ctx => ctx.Set<Customer>().Where(c => c.City == "London").OrderBy(c => c.CustomerID),
            ctx => ctx.Set<Employee>().Where(e => e.City == "London"));

        var customerCount = 0;
        await foreach (var customer in batch.NextAsAsyncEnumerable<Customer>())
        {
            Assert.Equal("London", customer.City);
            customerCount++;
        }

        var employees = await batch.NextAsListAsync<Employee>();

        Assert.Equal(6, customerCount);
        Assert.Equal(4, employees.Count);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Batch_tracks_entities(bool async)
    {
        using var context = CreateContext();

        using var batch = async
            ? await context.BatchAsync(
                ctx => ctx.Set<Customer>().Where(c => c.City == "London"),
                ctx => ctx.Set<Order>().Where(o => o.CustomerID == "AROUT"))
            : context.Batch(
                ctx => ctx.Set<Customer>().Where(c => c.City == "London"),
                ctx => ctx.Set<Order>().Where(o => o.CustomerID == "AROUT"));

        var customers = async
            ? await batch.NextAsListAsync<Customer>()
            : batch.NextAsList<Customer>();
        var orders = async
            ? await batch.NextAsListAsync<Order>()
            : batch.NextAsList<Order>();

        Assert.Equal(customers.Count, context.ChangeTracker.Entries<Customer>().Count());
        Assert.Equal(orders.Count, context.ChangeTracker.Entries<Order>().Count());

        // Identity resolution: the tracked customer instance is fixed up with the tracked orders
        var arout = customers.Single(c => c.CustomerID == "AROUT");
        Assert.All(orders, o => Assert.Same(arout, o.Customer));
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Batch_with_composed_from_sql_parameters(bool async)
    {
        using var context = CreateContext();

        using var batch = async
            ? await context.BatchAsync(
                ctx => ctx.Set<Customer>()
                    .FromSqlRaw(NormalizeDelimitersInRawString("SELECT * FROM [Customers] WHERE [City] = {0}"), "London")
                    .OrderBy(c => c.CustomerID),
                ctx => ctx.Set<Employee>().Where(e => e.City == "London"))
            : context.Batch(
                ctx => ctx.Set<Customer>()
                    .FromSqlRaw(NormalizeDelimitersInRawString("SELECT * FROM [Customers] WHERE [City] = {0}"), "London")
                    .OrderBy(c => c.CustomerID),
                ctx => ctx.Set<Employee>().Where(e => e.City == "London"));

        var customers = async
            ? await batch.NextAsListAsync<Customer>()
            : batch.NextAsList<Customer>();
        var employees = async
            ? await batch.NextAsListAsync<Employee>()
            : batch.NextAsList<Employee>();

        Assert.Equal(6, customers.Count);
        Assert.Equal(4, employees.Count);
    }

    [Fact]
    public virtual void Batch_throws_for_empty()
    {
        using var context = CreateContext();

        Assert.Equal(
            RelationalStrings.BatchQueryEmpty,
            Assert.Throws<InvalidOperationException>(() => context.Batch()).Message);
    }

    [Fact]
    public virtual void Batch_throws_for_split_query()
    {
        using var context = CreateContext();

        Assert.Equal(
            RelationalStrings.BatchQueryUnsupportedQueryType,
            Assert.Throws<InvalidOperationException>(
                () => context.Batch(
                    ctx => ctx.Set<Customer>().Include(c => c.Orders).AsSplitQuery())).Message);
    }

    [Fact]
    public virtual void Batch_throws_for_non_composed_from_sql()
    {
        using var context = CreateContext();

        Assert.Equal(
            RelationalStrings.BatchQueryUnsupportedQueryType,
            Assert.Throws<InvalidOperationException>(
                () => context.Batch(
                    ctx => ctx.Set<Customer>().FromSqlRaw(NormalizeDelimitersInRawString("SELECT * FROM [Customers]")))).Message);
    }

    [Fact]
    public virtual void Batch_throws_for_streaming_group_by()
    {
        using var context = CreateContext();

        Assert.Equal(
            RelationalStrings.BatchQueryUnsupportedQueryType,
            Assert.Throws<InvalidOperationException>(
                () => context.Batch(
                    ctx => ctx.Set<Order>().GroupBy(o => o.CustomerID))).Message);
    }

    [Fact]
    public virtual void Batch_throws_when_result_sets_exhausted()
    {
        using var context = CreateContext();

        using var batch = context.Batch(ctx => ctx.Set<Customer>().Where(c => c.City == "London"));

        var customers = batch.NextAsList<Customer>();
        Assert.Equal(6, customers.Count);

        Assert.Equal(
            RelationalStrings.BatchQueryNoMoreResultSets(1),
            Assert.Throws<InvalidOperationException>(() => batch.NextAsList<Customer>()).Message);
    }

    [Fact]
    public virtual void Batch_throws_on_result_type_mismatch()
    {
        using var context = CreateContext();

        using var batch = context.Batch(ctx => ctx.Set<Customer>().Where(c => c.City == "London"));

        Assert.Equal(
            RelationalStrings.BatchQueryResultTypeMismatch(nameof(Customer), nameof(Order)),
            Assert.Throws<InvalidOperationException>(() => batch.NextAsList<Order>()).Message);
    }

    [Fact]
    public virtual void Batch_disposes_and_releases_connection()
    {
        using var context = CreateContext();
        var connection = context.Database.GetDbConnection();
        var initialState = connection.State;

        var batch = context.Batch(
            ctx => ctx.Set<Customer>().Where(c => c.City == "London"),
            ctx => ctx.Set<Employee>().Where(e => e.City == "London"));

        Assert.Equal(ConnectionState.Open, connection.State);

        var customers = batch.NextAsList<Customer>();
        Assert.Equal(6, customers.Count);

        batch.Dispose();

        // The ref-counted connection returns to its pre-batch state
        Assert.Equal(initialState, connection.State);

        // The context remains usable for further queries
        Assert.Equal(4, context.Set<Employee>().Count(e => e.City == "London"));
    }

    [Fact]
    public virtual async Task Batch_throws_when_enumerating_invalidated_result_set()
    {
        using var context = CreateContext();

        await using var batch = await context.BatchAsync(
            ctx => ctx.Set<Customer>().Where(c => c.City == "London"),
            ctx => ctx.Set<Employee>().Where(e => e.City == "London"));

        // The async enumerable positions the reader lazily, so requesting the next result set first invalidates it
        var customers = batch.NextAsAsyncEnumerable<Customer>();
        var employees = await batch.NextAsListAsync<Employee>();
        Assert.Equal(4, employees.Count);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            async () =>
            {
                await foreach (var _ in customers)
                {
                }
            });

        Assert.Equal(RelationalStrings.BatchQueryResultSetInvalidated, exception.Message);
    }

    [Fact]
    public virtual void Batch_throws_when_enumerating_invalidated_sync_enumerable()
    {
        using var context = CreateContext();

        using var batch = context.Batch(
            ctx => ctx.Set<Customer>().Where(c => c.City == "London"),
            ctx => ctx.Set<Employee>().Where(e => e.City == "London"));

        var customers = batch.NextAsEnumerable<Customer>();
        var employees = batch.NextAsList<Employee>();
        Assert.Equal(4, employees.Count);

        Assert.Equal(
            RelationalStrings.BatchQueryResultSetInvalidated,
            Assert.Throws<InvalidOperationException>(() => customers.ToList()).Message);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Batch_throws_when_continuing_partially_consumed_result_set(bool async)
    {
        using var context = CreateContext();

        // Both queries have the same shape, so a stale enumerator that kept reading would silently return the
        // second result set's rows instead of failing.
        using var batch = async
            ? await context.BatchAsync(
                ctx => ctx.Set<Customer>().Where(c => c.City == "London").OrderBy(c => c.CustomerID),
                ctx => ctx.Set<Customer>().Where(c => c.City == "London").OrderBy(c => c.CustomerID))
            : context.Batch(
                ctx => ctx.Set<Customer>().Where(c => c.City == "London").OrderBy(c => c.CustomerID),
                ctx => ctx.Set<Customer>().Where(c => c.City == "London").OrderBy(c => c.CustomerID));

        if (async)
        {
            await using var first = batch.NextAsAsyncEnumerable<Customer>().GetAsyncEnumerator();
            Assert.True(await first.MoveNextAsync());
            Assert.Equal("AROUT", first.Current.CustomerID);

            var second = await batch.NextAsListAsync<Customer>();
            Assert.Equal(6, second.Count);

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(async () => await first.MoveNextAsync());
            Assert.Equal(RelationalStrings.BatchQueryResultSetInvalidated, exception.Message);
        }
        else
        {
            using var first = batch.NextAsEnumerable<Customer>().GetEnumerator();
            Assert.True(first.MoveNext());
            Assert.Equal("AROUT", first.Current.CustomerID);

            var second = batch.NextAsList<Customer>();
            Assert.Equal(6, second.Count);

            Assert.Equal(
                RelationalStrings.BatchQueryResultSetInvalidated,
                Assert.Throws<InvalidOperationException>(() => first.MoveNext()).Message);
        }
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Batch_with_constant_resembling_parameter_placeholder(bool async)
    {
        using var context = CreateContext();

        // The string constant matches the placeholder of the 'city' parameter; it must survive parameter renaming intact
        var city = "London";
        var customers = BatchQuery.Create((NorthwindContext ctx) => ctx.Set<Customer>()
            .Where(c => c.City == city)
            .OrderBy(c => c.CustomerID)
            .Select(c => new { c.CustomerID, Marker = c.CustomerID + "@city" }));

        using var batch = async
            ? await context.BatchAsync(customers, ctx => ctx.Set<Employee>().Where(e => e.City == city))
            : context.Batch(customers, ctx => ctx.Set<Employee>().Where(e => e.City == city));

        var markers = async
            ? await batch.NextAsListAsync(customers)
            : batch.NextAsList(customers);
        var employees = async
            ? await batch.NextAsListAsync<Employee>()
            : batch.NextAsList<Employee>();

        Assert.Equal(6, markers.Count);
        Assert.Equal("AROUT@city", markers[0].Marker);
        Assert.All(markers, m => Assert.EndsWith("@city", m.Marker));
        Assert.Equal(4, employees.Count);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Batch_with_only_non_queries(bool async)
    {
        using var context = CreateContext();
        await context.Database.CreateExecutionStrategy().ExecuteAsync(
            async () =>
            {
                await using var transaction = async
                    ? await context.Database.BeginTransactionAsync()
                    : context.Database.BeginTransaction();

                using var batch = async
                    ? await context.BatchAsync(
                        ctx => ctx.Set<OrderDetail>().Where(od => od.OrderID == 10248).ExecuteDelete(),
                        ctx => ctx.Set<OrderDetail>().Where(od => od.OrderID == 10249).ExecuteDelete())
                    : context.Batch(
                        ctx => ctx.Set<OrderDetail>().Where(od => od.OrderID == 10248).ExecuteDelete(),
                        ctx => ctx.Set<OrderDetail>().Where(od => od.OrderID == 10249).ExecuteDelete());

                var firstRowsAffected = async
                    ? await batch.NextAsRowsAffectedAsync()
                    : batch.NextAsRowsAffected();
                var secondRowsAffected = async
                    ? await batch.NextAsRowsAffectedAsync()
                    : batch.NextAsRowsAffected();

                Assert.Equal(3, firstRowsAffected);
                Assert.Equal(2, secondRowsAffected);
            });
    }

    [Fact]
    public virtual void Batch_throws_for_query_from_different_context()
    {
        using var context = CreateContext();
        using var otherContext = CreateContext();

        Assert.Equal(
            RelationalStrings.BatchQueryDifferentContext,
            Assert.Throws<InvalidOperationException>(
                () => context.Batch(
                    ctx => ctx.Set<Customer>().Where(c => c.City == "London"),
                    ctx => otherContext.Set<Employee>().Where(e => e.City == "London"))).Message);
    }

    [Fact]
    public virtual void Batch_throws_for_user_provided_DbParameter()
    {
        using var context = CreateContext();

        var message = Assert.Throws<InvalidOperationException>(
            () => context.Batch(
                ctx => ctx.Set<Customer>()
                    .FromSqlRaw(
                        NormalizeDelimitersInRawString("SELECT * FROM [Customers] WHERE [City] = @city"),
                        CreateDbParameter("city", "London"))
                    .OrderBy(c => c.CustomerID))).Message;

        Assert.Equal(RelationalStrings.BatchQueryUnsupportedParameter("RawRelationalParameter"), message);
    }

    [Fact]
    public virtual void Batch_with_bulk_operation_whose_source_runs_a_nested_batch()
    {
        using var context = CreateContext();
        context.Database.CreateExecutionStrategy().Execute(
            () =>
            {
                using var transaction = context.Database.BeginTransaction();

                var nestedRowsAffected = new List<int>();

                // The nested batch runs while the outer bulk operation is being captured, and must not disturb that capture
                using var batch = context.Batch(
                    ctx => RunNestedBatch(ctx, nestedRowsAffected).ExecuteDelete(),
                    ctx => ctx.Set<OrderDetail>().Where(od => od.OrderID == 10248 || od.OrderID == 10249));

                var rowsAffected = batch.NextAsRowsAffected();
                var remainingDetails = batch.NextAsList<OrderDetail>();

                Assert.Equal([2], nestedRowsAffected);
                Assert.Equal(3, rowsAffected);
                Assert.Empty(remainingDetails);
            });
    }

    private static IQueryable<OrderDetail> RunNestedBatch(NorthwindContext context, List<int> nestedRowsAffected)
    {
        using var nestedBatch = context.Batch(
            ctx => ctx.Set<OrderDetail>().Where(od => od.OrderID == 10249).ExecuteDelete());

        nestedRowsAffected.Add(nestedBatch.NextAsRowsAffected());

        return context.Set<OrderDetail>().Where(od => od.OrderID == 10248);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Batch_with_only_non_queries_buffers_inside_retrying_strategy_scope(bool async)
    {
        using var context = CreateContext();

        // The strategy is not the one configured on the context; only ExecutionStrategy.Current reveals that it retries
        await new TestRetryingExecutionStrategy(context).ExecuteAsync(
            async () =>
            {
                await using var transaction = async
                    ? await context.Database.BeginTransactionAsync()
                    : context.Database.BeginTransaction();

                using var batch = async
                    ? await context.BatchAsync(
                        ctx => ctx.Set<OrderDetail>().Where(od => od.OrderID == 10248).ExecuteDelete(),
                        ctx => ctx.Set<OrderDetail>().Where(od => od.OrderID == 10249).ExecuteDelete())
                    : context.Batch(
                        ctx => ctx.Set<OrderDetail>().Where(od => od.OrderID == 10248).ExecuteDelete(),
                        ctx => ctx.Set<OrderDetail>().Where(od => od.OrderID == 10249).ExecuteDelete());

                var dataReader = (RelationalDataReader)typeof(BatchResultsReader)
                    .GetField("_dataReader", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .GetValue(batch)!;

                Assert.IsType<BufferedDataReader>(dataReader.DbDataReader);

                Assert.Equal(3, async ? await batch.NextAsRowsAffectedAsync() : batch.NextAsRowsAffected());
                Assert.Equal(2, async ? await batch.NextAsRowsAffectedAsync() : batch.NextAsRowsAffected());
            });
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Batch_rows_affected_detects_concurrent_use(bool async)
    {
        using var context = CreateContext();
        await context.Database.CreateExecutionStrategy().ExecuteAsync(
            async () =>
            {
                await using var transaction = async
                    ? await context.Database.BeginTransactionAsync()
                    : context.Database.BeginTransaction();

                using var batch = async
                    ? await context.BatchAsync(
                        ctx => ctx.Set<OrderDetail>().Where(od => od.OrderID == 10248).ExecuteDelete())
                    : context.Batch(
                        ctx => ctx.Set<OrderDetail>().Where(od => od.OrderID == 10248).ExecuteDelete());

                await WhileContextIsInUseElsewhere(
                    context, async () =>
                    {
                        var exception = async
                            ? await Assert.ThrowsAsync<InvalidOperationException>(() => batch.NextAsRowsAffectedAsync())
                            : Assert.Throws<InvalidOperationException>(() => batch.NextAsRowsAffected());

                        Assert.Equal(CoreStrings.ConcurrentMethodInvocation, exception.Message);
                    });

                // The rejected call did not consume the result
                Assert.Equal(3, async ? await batch.NextAsRowsAffectedAsync() : batch.NextAsRowsAffected());
            });
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Batch_does_not_advance_reader_on_concurrent_use(bool async)
    {
        using var context = CreateContext();

        using var batch = async
            ? await context.BatchAsync(
                ctx => ctx.Set<Customer>().Where(c => c.City == "London"),
                ctx => ctx.Set<Employee>().Where(e => e.City == "London"))
            : context.Batch(
                ctx => ctx.Set<Customer>().Where(c => c.City == "London"),
                ctx => ctx.Set<Employee>().Where(e => e.City == "London"));

        Assert.Equal(6, (async ? await batch.NextAsListAsync<Customer>() : batch.NextAsList<Customer>()).Count);

        await WhileContextIsInUseElsewhere(
            context, async () =>
            {
                var exception = async
                    ? await Assert.ThrowsAsync<InvalidOperationException>(() => batch.NextAsListAsync<Employee>())
                    : Assert.Throws<InvalidOperationException>(() => batch.NextAsList<Employee>());

                Assert.Equal(CoreStrings.ConcurrentMethodInvocation, exception.Message);
            });

        // The rejected call neither reserved the result set nor moved the reader to it
        Assert.Equal(4, (async ? await batch.NextAsListAsync<Employee>() : batch.NextAsList<Employee>()).Count);
    }

    [Fact]
    public virtual void Batch_invalidates_enumerator_when_later_enumerable_is_requested()
    {
        using var context = CreateContext();

        using var batch = context.Batch(
            ctx => ctx.Set<Customer>().Where(c => c.City == "London"),
            ctx => ctx.Set<Employee>().Where(e => e.City == "London"));

        using var customers = batch.NextAsEnumerable<Customer>().GetEnumerator();
        Assert.True(customers.MoveNext());

        // Requesting the next result set invalidates the previous one, even though nothing has been read from it yet
        var employees = batch.NextAsEnumerable<Employee>();

        Assert.Equal(
            RelationalStrings.BatchQueryResultSetInvalidated,
            Assert.Throws<InvalidOperationException>(() => customers.MoveNext()).Message);

        Assert.Equal(4, employees.Count());
    }

    [Fact]
    public virtual async Task Batch_invalidates_async_enumerator_when_later_enumerable_is_requested()
    {
        using var context = CreateContext();

        await using var batch = await context.BatchAsync(
            ctx => ctx.Set<Customer>().Where(c => c.City == "London"),
            ctx => ctx.Set<Employee>().Where(e => e.City == "London"));

        await using var customers = batch.NextAsAsyncEnumerable<Customer>().GetAsyncEnumerator();
        Assert.True(await customers.MoveNextAsync());

        var employees = batch.NextAsAsyncEnumerable<Employee>();

        Assert.Equal(
            RelationalStrings.BatchQueryResultSetInvalidated,
            (await Assert.ThrowsAsync<InvalidOperationException>(async () => await customers.MoveNextAsync())).Message);

        var count = 0;
        await foreach (var _ in employees)
        {
            count++;
        }

        Assert.Equal(4, count);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Batch_rows_affected_reads_are_counted_by_data_reader(bool async)
    {
        using var context = CreateContext();
        using var observer = new DataReaderReadCountObserver(context);

        await context.Database.CreateExecutionStrategy().ExecuteAsync(
            async () =>
            {
                observer.ReadCounts.Clear();

                await using var transaction = async
                    ? await context.Database.BeginTransactionAsync()
                    : context.Database.BeginTransaction();

                using (var batch = async
                           ? await context.BatchAsync(
                               ctx => ctx.Set<OrderDetail>().Where(od => od.OrderID == 10248).ExecuteDelete(),
                               ctx => ctx.Set<OrderDetail>().Where(od => od.OrderID == 10249).ExecuteDelete())
                           : context.Batch(
                               ctx => ctx.Set<OrderDetail>().Where(od => od.OrderID == 10248).ExecuteDelete(),
                               ctx => ctx.Set<OrderDetail>().Where(od => od.OrderID == 10249).ExecuteDelete()))
                {
                    Assert.Equal(3, async ? await batch.NextAsRowsAffectedAsync() : batch.NextAsRowsAffected());
                    Assert.Equal(2, async ? await batch.NextAsRowsAffectedAsync() : batch.NextAsRowsAffected());
                }

                Assert.Equal([2], observer.ReadCounts);
            });
    }

    // Runs the given action while the context's concurrency detector is held by a different logical flow, the way it is
    // while another operation on the same context is in progress.
    private static async Task WhileContextIsInUseElsewhere(DbContext context, Func<Task> action)
    {
        var concurrencyDetector = context.GetService<IConcurrencyDetector>();
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();

        var otherOperation = Task.Run(
            () =>
            {
                using (concurrencyDetector.EnterCriticalSection())
                {
                    entered.Set();
                    release.Wait();
                }
            });

        entered.Wait();

        try
        {
            await action();
        }
        finally
        {
            release.Set();
            await otherOperation;
        }
    }

    private sealed class TestRetryingExecutionStrategy(DbContext context) : ExecutionStrategy(context, 1, TimeSpan.Zero)
    {
        protected override bool ShouldRetryOn(Exception exception)
            => false;
    }

    private sealed class DataReaderReadCountObserver : IObserver<DiagnosticListener>, IObserver<KeyValuePair<string, object?>>, IDisposable
    {
        private readonly DbContext _context;
        private readonly List<IDisposable> _subscriptions = [];

        public DataReaderReadCountObserver(DbContext context)
        {
            _context = context;
            _subscriptions.Add(DiagnosticListener.AllListeners.Subscribe(this));
        }

        public List<int> ReadCounts { get; } = [];

        public void OnNext(DiagnosticListener listener)
        {
            if (listener.Name == DbLoggerCategory.Name)
            {
                lock (_subscriptions)
                {
                    _subscriptions.Add(listener.Subscribe(this));
                }
            }
        }

        public void OnNext(KeyValuePair<string, object?> diagnosticEvent)
        {
            if (diagnosticEvent.Value is DataReaderDisposingEventData eventData
                && ReferenceEquals(eventData.Context, _context))
            {
                ReadCounts.Add(eventData.ReadCount);
            }
        }

        public void OnCompleted()
        {
        }

        public void OnError(Exception error)
        {
        }

        public void Dispose()
        {
            lock (_subscriptions)
            {
                _subscriptions.ForEach(s => s.Dispose());
                _subscriptions.Clear();
            }
        }
    }

    protected abstract DbParameter CreateDbParameter(string name, object value);

    protected string NormalizeDelimitersInRawString(string sql)
        => Fixture.TestStore.NormalizeDelimitersInRawString(sql);

    protected NorthwindContext CreateContext()
        => Fixture.CreateContext();
}
