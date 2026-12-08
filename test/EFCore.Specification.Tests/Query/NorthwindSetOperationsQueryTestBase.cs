// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.TestModels.Northwind;

// ReSharper disable InconsistentNaming
namespace Microsoft.EntityFrameworkCore.Query;

public abstract class NorthwindSetOperationsQueryTestBase<TFixture>(TFixture fixture) : QueryTestBase<TFixture>(fixture)
    where TFixture : NorthwindQueryFixtureBase<NoopModelCustomizer>, new()
{
    protected NorthwindContext CreateContext()
        => Fixture.CreateContext();

    protected virtual void ClearLog()
    {
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Where(c => c.City == "Berlin")
                .Concat(ss.Set<Customer>().Where(c => c.City == "London")));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_nested(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Where(c => c.City == "México D.F.")
                .Concat(ss.Set<Customer>().Where(s => s.City == "Berlin"))
                .Concat(ss.Set<Customer>().Where(e => e.City == "London")));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_non_entity(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Where(c => c.City == "México D.F.")
                .Select(c => c.CustomerID)
                .Concat(
                    ss.Set<Customer>()
                        .Where(s => s.ContactTitle == "Owner")
                        .Select(c => c.CustomerID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Except(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Where(c => c.City == "London")
                .Except(ss.Set<Customer>().Where(c => c.ContactName!.Contains("Thomas"))));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Except_simple_followed_by_projecting_constant(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Customer>()
                .Except(ss.Set<Customer>())
                .Select(e => 1),
            assertEmpty: true);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Except_nested(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Where(s => s.ContactTitle == "Owner")
                .Except(ss.Set<Customer>().Where(s => s.City == "México D.F."))
                .Except(ss.Set<Customer>().Where(e => e.City == "Seattle")));

    // EXCEPT is non-commutative, unlike UNION/INTERSECT. Therefore, parentheses are needed in the following query
    // to ensure that the inner EXCEPT is evaluated first. See #36105.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Except_nested2(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Except(
                    ss.Set<Customer>()
                        .Where(s => s.City == "Seattle")
                        .Except(
                            ss.Set<Customer>()
                                .Where(e => e.City == "Seattle"))));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Except_non_entity(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Where(s => s.ContactTitle == "Owner")
                .Select(c => c.CustomerID)
                .Except(
                    ss.Set<Customer>()
                        .Where(c => c.City == "México D.F.")
                        .Select(c => c.CustomerID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Intersect(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Where(c => c.City == "London")
                .Intersect(ss.Set<Customer>().Where(c => c.ContactName!.Contains("Thomas"))));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Intersect_nested(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Where(c => c.City == "México D.F.")
                .Intersect(ss.Set<Customer>().Where(s => s.ContactTitle == "Owner"))
                .Intersect(ss.Set<Customer>().Where(e => e.Fax != null)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Intersect_non_entity(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Where(c => c.City == "México D.F.")
                .Select(c => c.CustomerID)
                .Intersect(
                    ss.Set<Customer>()
                        .Where(s => s.ContactTitle == "Owner")
                        .Select(c => c.CustomerID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Where(c => c.City == "Berlin")
                .Union(ss.Set<Customer>().Where(c => c.City == "London")));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_nested(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Where(s => s.ContactTitle == "Owner")
                .Union(ss.Set<Customer>().Where(s => s.City == "México D.F."))
                .Union(ss.Set<Customer>().Where(e => e.City == "London")));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_non_entity(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Where(s => s.ContactTitle == "Owner")
                .Select(c => c.CustomerID)
                .Union(
                    ss.Set<Customer>()
                        .Where(c => c.City == "México D.F.")
                        .Select(c => c.CustomerID)));

    // OrderBy, Skip and Take are typically supported on the set operation itself (no need for query pushdown)
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_OrderBy_Skip_Take(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Where(c => c.City == "Berlin")
                .Union(ss.Set<Customer>().Where(c => c.City == "London"))
                .OrderBy(c => c.ContactName)
                .Skip(1)
                .Take(1),
            assertOrder: true);

    // Should cause pushdown into a subquery
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_Where(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Where(c => c.City == "Berlin")
                .Union(ss.Set<Customer>().Where(c => c.City == "London"))
                .Where(c => c.ContactName!.Contains("Thomas"))); // pushdown

    // Should cause pushdown into a subquery, keeping the ordering, offset and limit inside the subquery
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_Skip_Take_OrderBy_ThenBy_Where(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Where(c => c.City == "Berlin")
                .Union(ss.Set<Customer>().Where(c => c.City == "London"))
                .OrderBy(c => c.Region)
                .ThenBy(c => c.City)
                .Skip(0) // prevent pushdown from removing OrderBy
                .Where(c => c.ContactName!.Contains("Thomas"))); // pushdown

    // Nested set operation with same operation type - no parentheses are needed.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_Union(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Where(c => c.City == "Berlin")
                .Union(ss.Set<Customer>().Where(c => c.City == "London"))
                .Union(ss.Set<Customer>().Where(c => c.City == "Mannheim")));

    // Nested set operation but with different operation type. On SqlServer and PostgreSQL INTERSECT binds
    // more tightly than UNION/EXCEPT, so parentheses are needed.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_Intersect(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Where(c => c.City == "Berlin")
                .Union(ss.Set<Customer>().Where(c => c.City == "London"))
                .Intersect(ss.Set<Customer>().Where(c => c.ContactName!.Contains("Thomas"))));

    // The evaluation order of Concat and Union can matter: A UNION ALL (B UNION C) can be different from (A UNION ALL B) UNION C.
    // Make sure parentheses are added.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_inside_Concat(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().Where(c => c.City == "Berlin")
                .Concat(
                    ss.Set<Customer>().Where(c => c.City == "London")
                        .Union(ss.Set<Customer>().Where(c => c.City == "Berlin"))));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_Take_Union_Take(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Where(c => c.City == "Berlin")
                .Union(ss.Set<Customer>().Where(c => c.City == "London"))
                .OrderBy(c => c.CustomerID)
                .Take(1)
                .Union(ss.Set<Customer>().Where(c => c.City == "Mannheim"))
                .OrderBy(c => c.CustomerID)
                .Take(1),
            assertOrder: true);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Select_Union(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Where(c => c.City == "Berlin")
                .Select(c => c.Address)
                .Union(
                    ss.Set<Customer>()
                        .Where(c => c.City == "London")
                        .Select(c => c.Address)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_Select(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Where(c => c.City == "Berlin")
                .Union(ss.Set<Customer>().Where(c => c.City == "London"))
                .Select(c => c.Address)
                .Where(a => a!.Contains("Hanover")));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_Select_scalar(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Union(ss.Set<Customer>())
                .Select(c => (object)1));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_with_anonymous_type_projection(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Where(c => c.CompanyName.StartsWith("A"))
                .Union(ss.Set<Customer>().Where(c => c.CompanyName.StartsWith("B")))
                .Select(c => new CustomerDeets { Id = c.CustomerID }));

    public class CustomerDeets
    {
        public string Id { get; set; } = null!;

        public override bool Equals(object? obj)
            => obj is not null
                && (ReferenceEquals(this, obj)
                    || (obj.GetType() == GetType()
                        && string.Equals(Id, ((CustomerDeets)obj).Id)));

        public override int GetHashCode()
            => Id != null ? Id.GetHashCode() : 0;
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Select_Union_unrelated(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Select(c => c.CompanyName)
                .Union(ss.Set<Product>().Select(p => p.ProductName))
                .Where(x => x.StartsWith("C"))
                .OrderBy(x => x),
            assertOrder: true);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Select_Union_different_fields_in_anonymous_with_subquery(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Where(c => c.City == "Berlin")
                .Select(c => new { Foo = c.City, Customer = c }) // Foo is City
                .Union(
                    ss.Set<Customer>()
                        .Where(c => c.City == "London")
                        .Select(c => new { Foo = c.Region, Customer = c })) // Foo is Region
                .OrderBy(x => x.Foo)
                .Skip(1)
                .Take(10)
                .Where(x => x.Foo == "Berlin"));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_Include(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Where(c => c.City == "Berlin")
                .Union(ss.Set<Customer>().Where(c => c.City == "London"))
                .Include(c => c.Orders));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Include_Union(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Where(c => c.City == "Berlin")
                .Include(c => c.Orders)
                .Union(
                    ss.Set<Customer>()
                        .Where(c => c.City == "London")
                        .Include(c => c.Orders)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Select_Except_reference_projection(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .Select(o => o.Customer)
                .Except(
                    ss.Set<Order>()
                        .Where(o => o.CustomerID == "ALFKI")
                        .Select(o => o.Customer)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Intersect_on_distinct(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Where(c => c.City == "México D.F.")
                .Select(c => c.CompanyName)
                .Distinct()
                .Intersect(
                    ss.Set<Customer>()
                        .Where(s => s.ContactTitle == "Owner")
                        .Select(c => c.CompanyName)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_on_distinct(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Where(c => c.City == "México D.F.")
                .Select(c => c.CompanyName)
                .Distinct()
                .Union(
                    ss.Set<Customer>()
                        .Where(s => s.ContactTitle == "Owner")
                        .Select(c => c.CompanyName)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Except_on_distinct(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Where(c => c.City == "México D.F.")
                .Select(c => c.CompanyName)
                .Distinct()
                .Except(
                    ss.Set<Customer>()
                        .Where(s => s.ContactTitle == "Owner")
                        .Select(c => c.CompanyName)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Include_Union_only_on_one_side_throws(bool async)
    {
        var message1 = (await Assert.ThrowsAsync<InvalidOperationException>(() => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Where(c => c.City == "Berlin")
                .Include(c => c.Orders)
                .Union(ss.Set<Customer>().Where(c => c.City == "London"))))).Message;

        Assert.Equal(CoreStrings.SetOperationWithDifferentIncludesInOperands, message1);

        var message2 = (await Assert.ThrowsAsync<InvalidOperationException>(() => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Where(c => c.City == "Berlin")
                .Union(ss.Set<Customer>().Where(c => c.City == "London").Include(c => c.Orders))))).Message;

        Assert.Equal(CoreStrings.SetOperationWithDifferentIncludesInOperands, message2);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Include_Union_different_includes_throws(bool async)
    {
        var message = (await Assert.ThrowsAsync<InvalidOperationException>(() => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Where(c => c.City == "Berlin")
                .Include(c => c.Orders)
                .Union(
                    ss.Set<Customer>()
                        .Where(c => c.City == "London")
                        .Include(c => c.Orders)
                        .ThenInclude(o => o.OrderDetails))))).Message;

        Assert.Equal(CoreStrings.SetOperationWithDifferentIncludesInOperands, message);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task SubSelect_Union(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Select(c => new { Customer = c, Orders = c.Orders.Count })
                .Union(
                    ss.Set<Customer>()
                        .Select(c => new { Customer = c, Orders = c.Orders.Count })));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Client_eval_Union_FirstOrDefault(bool async)
        => AssertFirstOrDefault(
            async,
            ss => ss.Set<Customer>()
                .Select(c => ClientSideMethod(c))
                .Union(ss.Set<Customer>()));

    private static Customer ClientSideMethod(Customer c)
        => c;

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task GroupBy_Select_Union(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Where(c => c.City == "Berlin")
                .GroupBy(c => c.CustomerID)
                .Select(g => new { CustomerID = g.Key, Count = g.Count() })
                .Union(
                    ss.Set<Customer>()
                        .Where(c => c.City == "London")
                        .GroupBy(c => c.CustomerID)
                        .Select(g => new { CustomerID = g.Key, Count = g.Count() })));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_over_columns_with_different_nullability(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Select(c => "NonNullableConstant")
                .Concat(
                    ss.Set<Customer>()
                        .Select(c => (string?)null)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_over_column_column(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().Select(o => o.OrderID)
                .Union(ss.Set<Order>().Select(o => o.OrderID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_over_column_function(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().Select(o => o.OrderID)
                .Union(ss.Set<Order>().GroupBy(o => o.OrderID).Select(g => g.Count())));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_over_column_constant(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().Select(o => o.OrderID)
                .Union(ss.Set<Order>().Select(o => 8)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_over_column_unary(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().Select(o => o.OrderID)
                .Union(ss.Set<Order>().Select(o => -o.OrderID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_over_column_binary(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().Select(o => o.OrderID)
                .Union(ss.Set<Order>().Select(o => o.OrderID + 1)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_over_column_scalarsubquery(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().Select(o => o.OrderID)
                .Union(ss.Set<Order>().Select(o => o.OrderDetails.Count())));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_over_function_column(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.OrderID).Select(g => g.Count())
                .Union(ss.Set<Order>().Select(o => o.OrderID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_over_function_function(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.OrderID).Select(g => g.Count())
                .Union(ss.Set<Order>().GroupBy(o => o.OrderID).Select(g => g.Count())));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_over_function_constant(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.OrderID).Select(g => g.Count())
                .Union(ss.Set<Order>().Select(o => 8)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_over_function_unary(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.OrderID).Select(g => g.Count())
                .Union(ss.Set<Order>().Select(o => -o.OrderID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_over_function_binary(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.OrderID).Select(g => g.Count())
                .Union(ss.Set<Order>().Select(o => o.OrderID + 1)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_over_function_scalarsubquery(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().GroupBy(o => o.OrderID).Select(g => g.Count())
                .Union(ss.Set<Order>().Select(o => o.OrderDetails.Count())));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_over_constant_column(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().Select(o => 8)
                .Union(ss.Set<Order>().Select(o => o.OrderID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_over_constant_function(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().Select(o => 8)
                .Union(ss.Set<Order>().GroupBy(o => o.OrderID).Select(g => g.Count())));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_over_constant_constant(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().Select(o => 8)
                .Union(ss.Set<Order>().Select(o => 8)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_over_constant_unary(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().Select(o => 8)
                .Union(ss.Set<Order>().Select(o => -o.OrderID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_over_constant_binary(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().Select(o => 8)
                .Union(ss.Set<Order>().Select(o => o.OrderID + 1)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_over_constant_scalarsubquery(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().Select(o => 8)
                .Union(ss.Set<Order>().Select(o => o.OrderDetails.Count())));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_over_unary_column(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().Select(o => -o.OrderID)
                .Union(ss.Set<Order>().Select(o => o.OrderID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_over_unary_function(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().Select(o => -o.OrderID)
                .Union(ss.Set<Order>().GroupBy(o => o.OrderID).Select(g => g.Count())));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_over_unary_constant(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().Select(o => -o.OrderID)
                .Union(ss.Set<Order>().Select(o => 8)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_over_unary_unary(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().Select(o => -o.OrderID)
                .Union(ss.Set<Order>().Select(o => -o.OrderID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_over_unary_binary(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().Select(o => -o.OrderID)
                .Union(ss.Set<Order>().Select(o => o.OrderID + 1)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_over_unary_scalarsubquery(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().Select(o => -o.OrderID)
                .Union(ss.Set<Order>().Select(o => o.OrderDetails.Count())));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_over_binary_column(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().Select(o => o.OrderID + 1)
                .Union(ss.Set<Order>().Select(o => o.OrderID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_over_binary_function(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().Select(o => o.OrderID + 1)
                .Union(ss.Set<Order>().GroupBy(o => o.OrderID).Select(g => g.Count())));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_over_binary_constant(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().Select(o => o.OrderID + 1)
                .Union(ss.Set<Order>().Select(o => 8)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_over_binary_unary(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().Select(o => o.OrderID + 1)
                .Union(ss.Set<Order>().Select(o => -o.OrderID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_over_binary_binary(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().Select(o => o.OrderID + 1)
                .Union(ss.Set<Order>().Select(o => o.OrderID + 1)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_over_binary_scalarsubquery(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().Select(o => o.OrderID + 1)
                .Union(ss.Set<Order>().Select(o => o.OrderDetails.Count())));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_over_scalarsubquery_column(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().Select(o => o.OrderDetails.Count())
                .Union(ss.Set<Order>().Select(o => o.OrderID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_over_scalarsubquery_function(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().Select(o => o.OrderDetails.Count())
                .Union(ss.Set<Order>().GroupBy(o => o.OrderID).Select(g => g.Count())));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_over_scalarsubquery_constant(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().Select(o => o.OrderDetails.Count())
                .Union(ss.Set<Order>().Select(o => 8)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_over_scalarsubquery_unary(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().Select(o => o.OrderDetails.Count())
                .Union(ss.Set<Order>().Select(o => -o.OrderID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_over_scalarsubquery_binary(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().Select(o => o.OrderDetails.Count())
                .Union(ss.Set<Order>().Select(o => o.OrderID + 1)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_over_scalarsubquery_scalarsubquery(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().Select(o => o.OrderDetails.Count())
                .Union(ss.Set<Order>().Select(o => o.OrderDetails.Count())));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_over_OrderBy_Take1(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().OrderBy(o => o.OrderDate).Take(5).Select(o => o.OrderID)
                .Union(ss.Set<Order>().Select(o => o.OrderID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_over_OrderBy_without_Skip_Take1(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().OrderBy(o => o.OrderDate).Select(o => o.OrderID)
                .Union(ss.Set<Order>().Select(o => o.OrderID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_over_OrderBy_Take2(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().Select(o => o.OrderID)
                .Union(ss.Set<Order>().OrderBy(o => o.OrderDate).Take(5).Select(o => o.OrderID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_over_OrderBy_without_Skip_Take2(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<Order>().Select(o => o.OrderID)
                .Union(ss.Set<Order>().OrderBy(o => o.OrderDate).Select(o => o.OrderID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task OrderBy_Take_Union(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .OrderBy(c => c.ContactName)
                .Take(1)
                .Union(
                    ss.Set<Customer>()
                        .OrderBy(c => c.ContactName)
                        .Take(1)),
            assertOrder: true);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Collection_projection_after_set_operation(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().Where(c => c.City == "Seatte")
                .Union(ss.Set<Customer>().Where(c => c.CustomerID.StartsWith("F")))
                .Select(c => new { c.CustomerID, c.Orders }),
            elementSorter: c => c.CustomerID,
            elementAsserter: (e, a) =>
            {
                AssertEqual(e.CustomerID, a.CustomerID);
                AssertCollection(e.Orders, a.Orders);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Collection_projection_after_set_operation_fails_if_distinct(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().Where(c => c.City == "Seatte")
                .Concat(ss.Set<Customer>().Where(c => c.CustomerID.StartsWith("F")))
                .Select(c => new { c.CustomerID, c.Orders }),
            elementSorter: c => c.CustomerID,
            elementAsserter: (e, a) =>
            {
                AssertEqual(e.CustomerID, a.CustomerID);
                AssertCollection(e.Orders, a.Orders);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Collection_projection_before_set_operation_fails(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>()
                .Where(c => c.City == "Seatte")
                .Select(c => new { c.Orders })
                .Union(
                    ss.Set<Customer>()
                        .Where(c => c.CustomerID.StartsWith("F"))
                        .Select(c => new { c.Orders })),
            elementSorter: a => a.Orders.FirstOrDefault()!.Maybe(e => e.CustomerID),
            elementAsserter: (e, a) => AssertCollection(e.Orders, a.Orders));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_with_one_side_being_GroupBy_aggregate(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .Where(c => c.Customer!.City == "Seatte")
                .Select(c => new { c.OrderDate })
                .Union(
                    ss.Set<Order>()
                        .GroupBy(e => e.CustomerID)
                        .Select(g => new { OrderDate = g.Max(e => e.OrderDate) })),
            elementSorter: a => a.OrderDate,
            elementAsserter: (e, a) => AssertEqual(e.OrderDate, a.OrderDate));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_on_entity_with_correlated_collection(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().Where(c => c.Customer!.City == "Seatte").Select(c => c.Customer)
                .Union(ss.Set<Order>().Where(o => o.OrderID < 10250).Select(c => c.Customer))
                .OrderBy(c => c!.CustomerID)
                .Select(c => c!.Orders),
            assertOrder: true,
            elementAsserter: (e, a) => AssertCollection(e, a));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_on_entity_plus_other_column_with_correlated_collection(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().Where(c => c.Customer!.City == "Seatte").Select(c => new { c.Customer, c.OrderDate })
                .Union(ss.Set<Order>().Where(o => o.OrderID < 10250).Select(c => new { c.Customer, c.OrderDate }))
                .OrderBy(c => c.Customer!.CustomerID)
                .Select(c => new { c.OrderDate, Orders = ss.Set<Order>().Where(o => o.CustomerID == c.Customer!.CustomerID).ToList() }),
            assertOrder: true,
            elementAsserter: (e, a) =>
            {
                AssertEqual(e.OrderDate, a.OrderDate);
                AssertCollection(e.Orders, a.Orders);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_with_pruning(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().Where(c => c.CustomerID.StartsWith("A"))
                .Concat(ss.Set<Customer>().Where(c => c.CustomerID.StartsWith("B")))
                .Select(x => x.City));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_with_distinct_on_one_source_and_pruning(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().Where(c => c.CustomerID.StartsWith("A"))
                .Concat(ss.Set<Customer>().Where(c => c.CustomerID.StartsWith("B")).Distinct())
                .Select(x => x.City));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_with_distinct_on_both_source_and_pruning(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().Where(c => c.CustomerID.StartsWith("A")).Distinct()
                .Concat(ss.Set<Customer>().Where(c => c.CustomerID.StartsWith("B")).Distinct())
                .Select(x => x.City));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Nested_concat_with_pruning(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().Where(c => c.CustomerID.StartsWith("A"))
                .Concat(ss.Set<Customer>().Where(c => c.CustomerID.StartsWith("B")))
                .Concat(ss.Set<Customer>().Where(c => c.CustomerID.StartsWith("A")))
                .Select(x => x.City));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Nested_concat_with_distinct_in_the_middle_and_pruning(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().Where(c => c.CustomerID.StartsWith("A"))
                .Concat(ss.Set<Customer>().Where(c => c.CustomerID.StartsWith("B")).Distinct())
                .Concat(ss.Set<Customer>().Where(c => c.CustomerID.StartsWith("A")))
                .Select(x => x.City));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_of_different_shapes_in_collection_projection(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().Where(c => c.CustomerID.StartsWith("A")).Select(c => new
            {
                c.CustomerID,
                Ids = c.Orders.Select(o => o.OrderID)
                    .Union(c.Orders.SelectMany(o => o.OrderDetails).Select(od => od.ProductID))
                    .ToList()
            }),
            elementSorter: e => e.CustomerID,
            elementAsserter: (e, a) =>
            {
                AssertEqual(e.CustomerID, a.CustomerID);
                AssertCollection(e.Ids, a.Ids, elementSorter: i => i);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Intersect_of_different_shapes_in_collection_projection(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().Where(c => c.CustomerID.StartsWith("A")).Select(c => new
            {
                c.CustomerID,
                Ids = c.Orders.SelectMany(o => o.OrderDetails).Select(od => od.ProductID)
                    .Intersect(ss.Set<Product>().Where(p => p.UnitsInStock > 50).Select(p => p.ProductID))
                    .ToList()
            }),
            elementSorter: e => e.CustomerID,
            elementAsserter: (e, a) =>
            {
                AssertEqual(e.CustomerID, a.CustomerID);
                AssertCollection(e.Ids, a.Ids, elementSorter: i => i);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Distinct_anonymous_member_navigation(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>()
                .Select(o => new { o })
                .Distinct()
                .Select(x => new { x.o.OrderID, x.o.Customer!.City }),
            elementSorter: e => e.OrderID);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_anonymous_member_navigation(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().Where(o => o.OrderID < 10260).Select(o => new { o })
                .Union(ss.Set<Order>().Where(o => o.OrderID > 11070).Select(o => new { o }))
                .Select(x => new { x.o.OrderID, x.o.Customer!.City }),
            elementSorter: e => e.OrderID);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Except_anonymous_member_navigation(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().Where(o => o.OrderID < 10260).Select(o => new { o })
                .Except(ss.Set<Order>().Where(o => o.OrderID < 10255).Select(o => new { o }))
                .Select(x => new { x.o.OrderID, x.o.Customer!.City }),
            elementSorter: e => e.OrderID);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Join_anonymous_member_navigation(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().Where(c => c.CustomerID.StartsWith("A"))
                .Join(
                    ss.Set<Order>().Select(o => new { o }).Distinct(),
                    c => c.CustomerID,
                    x => x.o.CustomerID,
                    (c, x) => new { c.ContactName, x })
                .Select(y => new { y.ContactName, y.x.o.OrderID, y.x.o.Customer!.City }),
            elementSorter: e => e.OrderID);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task SelectMany_anonymous_member_navigation(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Customer>().Where(c => c.CustomerID.StartsWith("A"))
                .SelectMany(c => c.Orders.Select(o => new { o }))
                .Select(x => new { x.o.OrderID, x.o.Customer!.City, Count = x.o.OrderDetails.Count() }),
            elementSorter: e => e.OrderID);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_dto_member_navigation(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().Where(o => o.OrderID < 10260).Select(o => new OrderHolder { Order = o })
                .Union(ss.Set<Order>().Where(o => o.OrderID > 11070).Select(o => new OrderHolder { Order = o }))
                .Select(x => new { x.Order.OrderID, x.Order.Customer!.City }),
            elementSorter: e => e.OrderID);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_optional_entity_in_second_operand_required_navigation(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<OrderDetail>().Where(od => od.OrderID < 10250).Select(od => new { od })
                .Concat(
                    from o in ss.Set<Order>().Where(o => o.OrderID < 10252)
                    join od in ss.Set<OrderDetail>().Where(od => od.Quantity > 1000) on o.OrderID equals od.OrderID into ods
                    from od in ods.DefaultIfEmpty()
                    select new { od })
                .Select(x => x.od == null ? -1 : x.od.Order.OrderID));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_optional_entity_in_second_operand_required_navigation_entity(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<OrderDetail>().Where(od => od.OrderID < 10250)
                .Concat(
                    from o in ss.Set<Order>().Where(o => o.OrderID < 10252)
                    join od in ss.Set<OrderDetail>().Where(od => od.Quantity > 1000) on o.OrderID equals od.OrderID into ods
                    from od in ods.DefaultIfEmpty()
                    select od)
                .Select(od => od == null ? -1 : od.Order.OrderID));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_dto_with_members_in_different_order(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().Where(o => o.OrderID < 10250).Select(o => new OrderHolder { Order = o, Key = o.CustomerID })
                .Union(ss.Set<Order>().Where(o => o.OrderID > 11075).Select(o => new OrderHolder { Key = o.CustomerID, Order = o }))
                .Select(x => x.Key),
            elementSorter: e => e);

    // A DTO operand's includes are compared with the other operand's, as an anonymous type's are, rather than dropped.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Include_Union_dto_only_on_one_side_throws(bool async)
    {
        var message = (await Assert.ThrowsAsync<InvalidOperationException>(() => AssertQuery(
            async,
            ss => ss.Set<Order>().Where(o => o.OrderID < 10260).Include(o => o.Customer).Select(o => new OrderHolder { Order = o })
                .Union(ss.Set<Order>().Where(o => o.OrderID > 11070).Select(o => new OrderHolder { Order = o }))))).Message;

        Assert.Equal(CoreStrings.SetOperationWithDifferentIncludesInOperands, message);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Union_dto_with_members_in_different_order_navigation(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().Where(o => o.OrderID < 10260).Select(o => new OrderHolder { Order = o, Key = o.CustomerID })
                .Union(ss.Set<Order>().Where(o => o.OrderID > 11070).Select(o => new OrderHolder { Key = o.CustomerID, Order = o }))
                .Select(x => new { x.Order.OrderID, x.Order.Customer!.City }),
            elementSorter: e => e.OrderID);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Include_Union_dto_with_members_in_different_order_only_on_one_side_throws(bool async)
    {
        var message = (await Assert.ThrowsAsync<InvalidOperationException>(() => AssertQuery(
            async,
            ss => ss.Set<Order>().Where(o => o.OrderID < 10260).Include(o => o.Customer)
                .Select(o => new OrderHolder { Order = o, Key = o.CustomerID })
                .Union(ss.Set<Order>().Where(o => o.OrderID > 11070).Select(o => new OrderHolder { Key = o.CustomerID, Order = o }))))).Message;

        Assert.Equal(CoreStrings.SetOperationWithDifferentIncludesInOperands, message);
    }

    // The operands initialize the members in different orders, and only the second's Order can be null: FISSA has no orders.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concat_dto_with_members_in_different_order_left_joined_entity_in_second_operand(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().Where(o => o.OrderID < 10250).Select(o => new OrderHolder { Order = o, Key = o.CustomerID })
                .Concat(
                    from c in ss.Set<Customer>().Where(c => c.CustomerID.StartsWith("F"))
                    join o in ss.Set<Order>().Where(o => o.OrderID < 10300) on c.CustomerID equals o.CustomerID into os
                    from o in os.DefaultIfEmpty()
                    select new OrderHolder { Key = c.CustomerID, Order = o! }),
            elementSorter: e => (e.Key, e.Order?.OrderID),
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.Key, a.Key);
                Assert.Equal(e.Order?.OrderID, a.Order?.OrderID);
            });

    protected class OrderHolder
    {
        public Order Order { get; set; } = null!;
        public string? Key { get; set; }

        public override bool Equals(object? obj)
            => obj is OrderHolder other && other.Order.OrderID == Order.OrderID && other.Key == Key;

        public override int GetHashCode()
            => HashCode.Combine(Order.OrderID, Key);
    }
}
