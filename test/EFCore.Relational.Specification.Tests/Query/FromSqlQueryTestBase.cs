// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Data;
using Microsoft.EntityFrameworkCore.TestModels.Northwind;

// ReSharper disable FormatStringProblem
// ReSharper disable InconsistentNaming
// ReSharper disable ConvertToConstant.Local
// ReSharper disable AccessToDisposedClosure
namespace Microsoft.EntityFrameworkCore.Query;

public abstract class FromSqlQueryTestBase<TFixture> : QueryTestBase<TFixture>
    where TFixture : NorthwindQueryRelationalFixture<NoopModelCustomizer>, new()
{
    // ReSharper disable once StaticMemberInGenericType
    private static readonly string _eol = Environment.NewLine;

    protected FromSqlQueryTestBase(TFixture fixture)
        : base(fixture)
        => Fixture.TestSqlLoggerFactory.Clear();

    #region 39804

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task FromSql_on_keyed_entity_not_mapped_to_table_or_view(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<Context39804>();
        using var context = contextFactory.CreateDbContext();

        var query = context.Entities.FromSqlRaw("SELECT 1 AS Id, 'example' AS Name").AsNoTracking();

        var result = async ? await query.ToListAsync() : query.ToList();

        var entity = Assert.Single(result);
        Assert.Equal(1, entity.Id);
        Assert.Equal("example", entity.Name);
    }

    protected class Context39804(DbContextOptions options) : DbContext(options)
    {
        public DbSet<MyEntity> Entities => Set<MyEntity>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<MyEntity>().ToView(null);

        public class MyEntity
        {
            public int Id { get; set; }
            public string Name { get; set; } = "";
        }
    }

    #endregion

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Bad_data_error_handling_invalid_cast_key(bool async)
    {
        using var context = CreateContext();
        var query = context.Set<Product>().FromSqlRaw(
            NormalizeDelimitersInRawString(
                @"SELECT [ProductName] AS [ProductID], [ProductID] AS [ProductName], [SupplierID], [UnitPrice], [UnitsInStock], [Discontinued]
                      FROM [Products]"));

        Assert.Equal(
            CoreStrings.ErrorMaterializingPropertyInvalidCast("Product", "ProductID", typeof(int), typeof(string)),
            (async
                ? await Assert.ThrowsAsync<InvalidOperationException>(() => query.ToListAsync())
                : Assert.Throws<InvalidOperationException>(() => query.ToList())).Message);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Bad_data_error_handling_invalid_cast(bool async)
    {
        using var context = CreateContext();
        var query = context.Set<Product>().FromSqlRaw(
            NormalizeDelimitersInRawString(
                @"SELECT [ProductID], [SupplierID] AS [UnitPrice], [ProductName], [SupplierID], [UnitsInStock], [Discontinued]
                      FROM [Products]"));

        Assert.Equal(
            CoreStrings.ErrorMaterializingPropertyInvalidCast("Product", "UnitPrice", typeof(decimal?), typeof(int)),
            (async
                ? await Assert.ThrowsAsync<InvalidOperationException>(() => query.ToListAsync())
                : Assert.Throws<InvalidOperationException>(() => query.ToList())).Message);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Bad_data_error_handling_invalid_cast_projection(bool async)
    {
        using var context = CreateContext();
        var query = context.Set<Product>().FromSqlRaw(
                NormalizeDelimitersInRawString(
                    @"SELECT [ProductID], [SupplierID] AS [UnitPrice], [ProductName], [UnitsInStock], [Discontinued]
                      FROM [Products]"))
            .Select(p => p.UnitPrice);

        Assert.Equal(
            RelationalStrings.ErrorMaterializingValueInvalidCast(typeof(decimal?), typeof(int)),
            (async
                ? await Assert.ThrowsAsync<InvalidOperationException>(() => query.ToListAsync())
                : Assert.Throws<InvalidOperationException>(() => query.ToList())).Message);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Bad_data_error_handling_invalid_cast_no_tracking(bool async)
    {
        using var context = CreateContext();
        var query = context.Set<Product>()
            .FromSqlRaw(
                NormalizeDelimitersInRawString(
                    @"SELECT [ProductName] AS [ProductID], [ProductID] AS [ProductName], [SupplierID], [UnitPrice], [UnitsInStock], [Discontinued]
                    FROM [Products]")).AsNoTracking();

        Assert.Equal(
            CoreStrings.ErrorMaterializingPropertyInvalidCast("Product", "ProductID", typeof(int), typeof(string)),
            (async
                ? await Assert.ThrowsAsync<InvalidOperationException>(() => query.ToListAsync())
                : Assert.Throws<InvalidOperationException>(() => query.ToList())).Message);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Bad_data_error_handling_null(bool async)
    {
        using var context = CreateContext();
        var query = context.Set<Product>().FromSqlRaw(
            NormalizeDelimitersInRawString(
                @"SELECT [ProductID], [ProductName], [SupplierID], [UnitPrice], [UnitsInStock], NULL AS [Discontinued]
                FROM [Products]"));

        Assert.Equal(
            RelationalStrings.ErrorMaterializingPropertyNullReference("Product", "Discontinued", typeof(bool)),
            (async
                ? await Assert.ThrowsAsync<InvalidOperationException>(() => query.ToListAsync())
                : Assert.Throws<InvalidOperationException>(() => query.ToList())).Message);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Bad_data_error_handling_null_projection(bool async)
    {
        using var context = CreateContext();
        var query = context.Set<Product>()
            .FromSqlRaw(
                NormalizeDelimitersInRawString(
                    @"SELECT [ProductID], [ProductName], [SupplierID], [UnitPrice], [UnitsInStock], NULL AS [Discontinued]
                          FROM [Products]"))
            .Select(p => p.Discontinued);

        Assert.Equal(
            RelationalStrings.ErrorMaterializingValueNullReference(typeof(bool)),
            (async
                ? await Assert.ThrowsAsync<InvalidOperationException>(() => query.ToListAsync())
                : Assert.Throws<InvalidOperationException>(() => query.ToList())).Message);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Bad_data_error_handling_null_no_tracking(bool async)
    {
        using var context = CreateContext();
        var query = context.Set<Product>()
            .FromSqlRaw(
                NormalizeDelimitersInRawString(
                    @"SELECT [ProductID], [ProductName], [SupplierID], [UnitPrice], [UnitsInStock], NULL AS [Discontinued]
                          FROM [Products]")).AsNoTracking();

        Assert.Equal(
            RelationalStrings.ErrorMaterializingPropertyNullReference("Product", "Discontinued", typeof(bool)),
            (async
                ? await Assert.ThrowsAsync<InvalidOperationException>(() => query.ToListAsync())
                : Assert.Throws<InvalidOperationException>(() => query.ToList())).Message);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task FromSqlRaw_queryable_simple(bool async)
        => AssertQuery(
            async,
            ss => ((DbSet<Customer>)ss.Set<Customer>())
                .FromSqlRaw(NormalizeDelimitersInRawString("SELECT * FROM [Customers] WHERE [ContactName] LIKE '%z%'")),
            ss => ss.Set<Customer>().Where(x => x.ContactName!.Contains("z")));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task FromSqlRaw_queryable_simple_columns_out_of_order(bool async)
        => AssertQuery(
            async,
            ss => ((DbSet<Customer>)ss.Set<Customer>()).FromSqlRaw(
                NormalizeDelimitersInRawString(
                    "SELECT [Region], [PostalCode], [Phone], [Fax], [CustomerID], [Country], [ContactTitle], [ContactName], [CompanyName], [City], [Address] FROM [Customers]")),
            ss => ss.Set<Customer>());

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task FromSqlRaw_queryable_simple_columns_out_of_order_and_extra_columns(bool async)
        => AssertQuery(
            async,
            ss => ((DbSet<Customer>)ss.Set<Customer>()).FromSqlRaw(
                NormalizeDelimitersInRawString(
                    "SELECT [Region], [PostalCode], [PostalCode] AS [Foo], [Phone], [Fax], [CustomerID], [Country], [ContactTitle], [ContactName], [CompanyName], [City], [Address] FROM [Customers]")),
            ss => ss.Set<Customer>());

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task FromSqlRaw_queryable_simple_columns_out_of_order_and_not_enough_columns_throws(bool async)
    {
        using var context = CreateContext();
        var query = context.Set<Customer>().FromSqlRaw(
            NormalizeDelimitersInRawString(
                "SELECT [PostalCode], [Phone], [Fax], [CustomerID], [Country], [ContactTitle], [ContactName], [CompanyName], [City], [Address] FROM [Customers]"));

        Assert.Equal(
            RelationalStrings.FromSqlMissingColumn("Region"),
            (async
                ? await Assert.ThrowsAsync<InvalidOperationException>(() => query.ToListAsync())
                : Assert.Throws<InvalidOperationException>(() => query.ToList())).Message);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task FromSqlRaw_queryable_simple_different_cased_columns_and_not_enough_columns_throws(bool async)
    {
        using var context = CreateContext();
        var query = context.Set<Customer>().FromSqlRaw(
            NormalizeDelimitersInRawString(
                "SELECT [PostalCODE], [Phone], [Fax], [CustomerID], [Country], [ContactTitle], [ContactName], [CompanyName], [City], [Address] FROM [Customers]"));

        Assert.Equal(
            RelationalStrings.FromSqlMissingColumn("Region"),
            (async
                ? await Assert.ThrowsAsync<InvalidOperationException>(() => query.ToListAsync())
                : Assert.Throws<InvalidOperationException>(() => query.ToList())).Message);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task FromSqlRaw_queryable_composed(bool async)
        => AssertQuery(
            async,
            ss => ((DbSet<Customer>)ss.Set<Customer>()).FromSqlRaw(NormalizeDelimitersInRawString("SELECT * FROM [Customers]"))
                .Where(c => c.ContactName!.Contains("z")),
            ss => ss.Set<Customer>().Where(c => c.ContactName!.Contains("z")));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task FromSqlRaw_queryable_composed_after_removing_whitespaces(bool async)
        => AssertQuery(
            async,
            ss => ((DbSet<Customer>)ss.Set<Customer>()).FromSqlRaw(
                    NormalizeDelimitersInRawString(
                        _eol + "    " + _eol + _eol + _eol + "SELECT" + _eol + "* FROM [Customers]"))
                .Where(c => c.ContactName!.Contains("z")),
            ss => ss.Set<Customer>().Where(c => c.ContactName!.Contains("z")));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task FromSqlRaw_queryable_composed_compiled(bool async)
    {
        if (async)
        {
            var query = EF.CompileAsyncQuery((NorthwindContext context) => context.Set<Customer>()
                .FromSqlRaw(NormalizeDelimitersInRawString("SELECT * FROM [Customers]"))
                .Where(c => c.ContactName!.Contains("z")));

            using (var context = CreateContext())
            {
                var actual = await query(context).ToListAsync();

                Assert.Equal(14, actual.Count);
            }
        }
        else
        {
            var query = EF.CompileQuery((NorthwindContext context) => context.Set<Customer>()
                .FromSqlRaw(NormalizeDelimitersInRawString("SELECT * FROM [Customers]"))
                .Where(c => c.ContactName!.Contains("z")));

            using (var context = CreateContext())
            {
                var actual = query(context).ToArray();

                Assert.Equal(14, actual.Length);
            }
        }
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task FromSqlRaw_queryable_composed_compiled_with_parameter(bool async)
    {
        if (async)
        {
            var query = EF.CompileAsyncQuery((NorthwindContext context) => context.Set<Customer>()
                .FromSqlRaw(
                    NormalizeDelimitersInRawString("SELECT * FROM [Customers] WHERE [CustomerID] = {0}"), "CONSH")
                .Where(c => c.ContactName!.Contains("z")));

            using (var context = CreateContext())
            {
                var actual = await query(context).ToListAsync();

                Assert.Single(actual);
            }
        }
        else
        {
            var query = EF.CompileQuery((NorthwindContext context) => context.Set<Customer>()
                .FromSqlRaw(
                    NormalizeDelimitersInRawString("SELECT * FROM [Customers] WHERE [CustomerID] = {0}"), "CONSH")
                .Where(c => c.ContactName!.Contains("z")));

            using (var context = CreateContext())
            {
                var actual = query(context).ToArray();

                Assert.Single(actual);
            }
        }
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task FromSqlRaw_queryable_composed_compiled_with_DbParameter(bool async)
    {
        if (async)
        {
            var query = EF.CompileAsyncQuery((NorthwindContext context) => context.Set<Customer>()
                .FromSqlRaw(
                    NormalizeDelimitersInRawString("SELECT * FROM [Customers] WHERE [CustomerID] = @customer"),
                    CreateDbParameter("customer", "CONSH"))
                .Where(c => c.ContactName!.Contains("z")));

            using (var context = CreateContext())
            {
                var actual = await query(context).ToListAsync();

                Assert.Single(actual);
            }
        }
        else
        {
            var query = EF.CompileQuery((NorthwindContext context) => context.Set<Customer>()
                .FromSqlRaw(
                    NormalizeDelimitersInRawString("SELECT * FROM [Customers] WHERE [CustomerID] = @customer"),
                    CreateDbParameter("customer", "CONSH"))
                .Where(c => c.ContactName!.Contains("z")));

            using (var context = CreateContext())
            {
                var actual = query(context).ToArray();

                Assert.Single(actual);
            }
        }
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task FromSqlRaw_queryable_composed_compiled_with_nameless_DbParameter(bool async)
    {
        if (async)
        {
            var query = EF.CompileAsyncQuery((NorthwindContext context) => context.Set<Customer>()
                .FromSqlRaw(
                    NormalizeDelimitersInRawString("SELECT * FROM [Customers] WHERE [CustomerID] = {0}"),
                    CreateDbParameter(null!, "CONSH"))
                .Where(c => c.ContactName!.Contains("z")));

            using (var context = CreateContext())
            {
                var actual = await query(context).ToListAsync();

                Assert.Single(actual);
            }
        }
        else
        {
            var query = EF.CompileQuery((NorthwindContext context) => context.Set<Customer>()
                .FromSqlRaw(
                    NormalizeDelimitersInRawString("SELECT * FROM [Customers] WHERE [CustomerID] = {0}"),
                    CreateDbParameter(null!, "CONSH"))
                .Where(c => c.ContactName!.Contains("z")));

            using (var context = CreateContext())
            {
                var actual = query(context).ToArray();

                Assert.Single(actual);
            }
        }
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task FromSqlRaw_composed_contains(bool async)
        => AssertQuery(
            async,
            ss => from c in ss.Set<Customer>()
                  where ((DbSet<Order>)ss.Set<Order>()).FromSqlRaw(NormalizeDelimitersInRawString("SELECT * FROM [Orders]"))
                      .Select(o => o.CustomerID)
                      .Contains(c.CustomerID)
                  select c,
            ss => from c in ss.Set<Customer>()
                  where ss.Set<Order>()
                      .Select(o => o.CustomerID)
                      .Contains(c.CustomerID)
                  select c);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task FromSqlRaw_composed_contains2(bool async)
        => AssertQuery(
            async,
            ss => from c in ss.Set<Customer>()
                  where
                      c.CustomerID == "ALFKI"
                      && ((DbSet<Order>)ss.Set<Order>()).FromSqlRaw(NormalizeDelimitersInRawString("SELECT * FROM [Orders]"))
                      .Select(o => o.CustomerID)
                      .Contains(c.CustomerID)
                  select c,
            ss => from c in ss.Set<Customer>()
                  where c.CustomerID == "ALFKI" && ss.Set<Order>().Select(o => o.CustomerID).Contains(c.CustomerID)
                  select c);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task FromSqlRaw_queryable_multiple_composed(bool async)
        => AssertQuery(
            async,
            ss => from c in ((DbSet<Customer>)ss.Set<Customer>()).FromSqlRaw(NormalizeDelimitersInRawString("SELECT * FROM [Customers]"))
                  from o in ((DbSet<Order>)ss.Set<Order>()).FromSqlRaw(NormalizeDelimitersInRawString("SELECT * FROM [Orders]"))
                  where c.CustomerID == o.CustomerID
                  select new { c, o },
            ss => from c in ss.Set<Customer>()
                  from o in ss.Set<Order>()
                  where c.CustomerID == o.CustomerID
                  select new { c, o });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task FromSqlRaw_queryable_multiple_composed_with_closure_parameters(bool async)
    {
        var startDate = new DateTime(1997, 1, 1);
        var endDate = new DateTime(1998, 1, 1);

        return AssertQuery(
            async,
            ss => from c in ((DbSet<Customer>)ss.Set<Customer>()).FromSqlRaw(NormalizeDelimitersInRawString("SELECT * FROM [Customers]"))
                  from o in ((DbSet<Order>)ss.Set<Order>()).FromSqlRaw(
                      NormalizeDelimitersInRawString("SELECT * FROM [Orders] WHERE [OrderDate] BETWEEN {0} AND {1}"),
                      startDate,
                      endDate)
                  where c.CustomerID == o.CustomerID
                  select new { c, o },
            ss => from c in ss.Set<Customer>()
                  from o in ss.Set<Order>().Where(x => x.OrderDate >= startDate && x.OrderDate <= endDate)
                  where c.CustomerID == o.CustomerID
                  select new { c, o });
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task FromSqlRaw_queryable_multiple_composed_with_parameters_and_closure_parameters(bool async)
    {
        var city = "London";
        var startDate = new DateTime(1997, 1, 1);
        var endDate = new DateTime(1998, 1, 1);

        await AssertQuery(
            async,
            ss => from c in ((DbSet<Customer>)ss.Set<Customer>()).FromSqlRaw(
                      NormalizeDelimitersInRawString("SELECT * FROM [Customers] WHERE [City] = {0}"), city)
                  from o in ((DbSet<Order>)ss.Set<Order>()).FromSqlRaw(
                      NormalizeDelimitersInRawString("SELECT * FROM [Orders] WHERE [OrderDate] BETWEEN {0} AND {1}"),
                      startDate,
                      endDate)
                  where c.CustomerID == o.CustomerID
                  select new { c, o },
            ss => from c in ss.Set<Customer>().Where(x => x.City == city)
                  from o in ss.Set<Order>().Where(x => x.OrderDate >= startDate && x.OrderDate <= endDate)
                  where c.CustomerID == o.CustomerID
                  select new { c, o });

        city = "Berlin";
        startDate = new DateTime(1998, 4, 1);
        endDate = new DateTime(1998, 5, 1);

        await AssertQuery(
            async,
            ss => from c in ((DbSet<Customer>)ss.Set<Customer>()).FromSqlRaw(
                      NormalizeDelimitersInRawString("SELECT * FROM [Customers] WHERE [City] = {0}"), city)
                  from o in ((DbSet<Order>)ss.Set<Order>()).FromSqlRaw(
                      NormalizeDelimitersInRawString("SELECT * FROM [Orders] WHERE [OrderDate] BETWEEN {0} AND {1}"),
                      startDate,
                      endDate)
                  where c.CustomerID == o.CustomerID
                  select new { c, o },
            ss => from c in ss.Set<Customer>().Where(x => x.City == city)
                  from o in ss.Set<Order>().Where(x => x.OrderDate >= startDate && x.OrderDate <= endDate)
                  where c.CustomerID == o.CustomerID
                  select new { c, o });
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task FromSqlRaw_queryable_multiple_line_query(bool async)
        => AssertQuery(
            async,
            ss => ((DbSet<Customer>)ss.Set<Customer>()).FromSqlRaw(
                NormalizeDelimitersInRawString(
                    @"SELECT *
FROM [Customers]
WHERE [City] = 'London'")),
            ss => ss.Set<Customer>().Where(x => x.City == "London"));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task FromSqlRaw_queryable_composed_multiple_line_query(bool async)
        => AssertQuery(
            async,
            ss => ((DbSet<Customer>)ss.Set<Customer>()).FromSqlRaw(
                    NormalizeDelimitersInRawString(
                        @"SELECT *
FROM [Customers]"))
                .Where(c => c.City == "London"),
            ss => ss.Set<Customer>().Where(x => x.City == "London"));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task FromSqlRaw_queryable_with_parameters(bool async)
    {
        var city = "London";
        var contactTitle = "Sales Representative";

        return AssertQuery(
            async,
            ss => ((DbSet<Customer>)ss.Set<Customer>()).FromSqlRaw(
                NormalizeDelimitersInRawString("SELECT * FROM [Customers] WHERE [City] = {0} AND [ContactTitle] = {1}"), city,
                contactTitle),
            ss => ss.Set<Customer>().Where(x => x.City == city && x.ContactTitle == contactTitle));
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task FromSqlRaw_queryable_with_parameters_inline(bool async)
        => AssertQuery(
            async,
            ss => ((DbSet<Customer>)ss.Set<Customer>()).FromSqlRaw(
                NormalizeDelimitersInRawString("SELECT * FROM [Customers] WHERE [City] = {0} AND [ContactTitle] = {1}"), "London",
                "Sales Representative"),
            ss => ss.Set<Customer>().Where(x => x.City == "London" && x.ContactTitle == "Sales Representative"));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task FromSqlInterpolated_queryable_with_parameters_interpolated(bool async)
    {
        var city = "London";
        var contactTitle = "Sales Representative";

        return AssertQuery(
            async,
            ss => ((DbSet<Customer>)ss.Set<Customer>()).FromSql(
                NormalizeDelimitersInInterpolatedString(
                    $"SELECT * FROM [Customers] WHERE [City] = {city} AND [ContactTitle] = {contactTitle}")),
            ss => ss.Set<Customer>().Where(x => x.City == city && x.ContactTitle == contactTitle));
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task FromSql_queryable_with_parameters_interpolated(bool async)
    {
        var city = "London";
        var contactTitle = "Sales Representative";

        return AssertQuery(
            async,
            ss => ((DbSet<Customer>)ss.Set<Customer>()).FromSql(
                NormalizeDelimitersInInterpolatedString(
                    $"SELECT * FROM [Customers] WHERE [City] = {city} AND [ContactTitle] = {contactTitle}")),
            ss => ss.Set<Customer>().Where(x => x.City == city && x.ContactTitle == contactTitle));
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task FromSqlInterpolated_queryable_with_parameters_inline_interpolated(bool async)
        => AssertQuery(
            async,
            ss => ((DbSet<Customer>)ss.Set<Customer>()).FromSql(
                NormalizeDelimitersInInterpolatedString(
                    $"SELECT * FROM [Customers] WHERE [City] = {"London"} AND [ContactTitle] = {"Sales Representative"}")),
            ss => ss.Set<Customer>().Where(x => x.City == "London" && x.ContactTitle == "Sales Representative"));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task FromSql_queryable_with_parameters_inline_interpolated(bool async)
        => AssertQuery(
            async,
            ss => ((DbSet<Customer>)ss.Set<Customer>()).FromSql(
                NormalizeDelimitersInInterpolatedString(
                    $"SELECT * FROM [Customers] WHERE [City] = {"London"} AND [ContactTitle] = {"Sales Representative"}")),
            ss => ss.Set<Customer>().Where(x => x.City == "London" && x.ContactTitle == "Sales Representative"));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task FromSqlInterpolated_queryable_multiple_composed_with_parameters_and_closure_parameters_interpolated(
        bool async)
    {
        var city = "London";
        var startDate = new DateTime(1997, 1, 1);
        var endDate = new DateTime(1998, 1, 1);

        await AssertQuery(
            async,
            ss => from c in ((DbSet<Customer>)ss.Set<Customer>()).FromSqlRaw(
                      NormalizeDelimitersInRawString("SELECT * FROM [Customers] WHERE [City] = {0}"), city)
                  from o in ((DbSet<Order>)ss.Set<Order>()).FromSql(
                      NormalizeDelimitersInInterpolatedString(
                          $"SELECT * FROM [Orders] WHERE [OrderDate] BETWEEN {startDate} AND {endDate}"))
                  where c.CustomerID == o.CustomerID
                  select new { c, o },
            ss => from c in ss.Set<Customer>().Where(x => x.City == city)
                  from o in ss.Set<Order>().Where(x => x.OrderDate >= startDate && x.OrderDate <= endDate)
                  where c.CustomerID == o.CustomerID
                  select new { c, o });

        city = "Berlin";
        startDate = new DateTime(1998, 4, 1);
        endDate = new DateTime(1998, 5, 1);

        await AssertQuery(
            async,
            ss => from c in ((DbSet<Customer>)ss.Set<Customer>()).FromSqlRaw(
                      NormalizeDelimitersInRawString("SELECT * FROM [Customers] WHERE [City] = {0}"), city)
                  from o in ((DbSet<Order>)ss.Set<Order>()).FromSql(
                      NormalizeDelimitersInInterpolatedString(
                          $"SELECT * FROM [Orders] WHERE [OrderDate] BETWEEN {startDate} AND {endDate}"))
                  where c.CustomerID == o.CustomerID
                  select new { c, o },
            ss => from c in ss.Set<Customer>().Where(x => x.City == city)
                  from o in ss.Set<Order>().Where(x => x.OrderDate >= startDate && x.OrderDate <= endDate)
                  where c.CustomerID == o.CustomerID
                  select new { c, o });
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task FromSql_queryable_multiple_composed_with_parameters_and_closure_parameters_interpolated(
        bool async)
    {
        var city = "London";
        var startDate = new DateTime(1997, 1, 1);
        var endDate = new DateTime(1998, 1, 1);

        await AssertQuery(
            async,
            ss => from c in ((DbSet<Customer>)ss.Set<Customer>()).FromSqlRaw(
                      NormalizeDelimitersInRawString("SELECT * FROM [Customers] WHERE [City] = {0}"), city)
                  from o in ((DbSet<Order>)ss.Set<Order>()).FromSql(
                      NormalizeDelimitersInInterpolatedString(
                          $"SELECT * FROM [Orders] WHERE [OrderDate] BETWEEN {startDate} AND {endDate}"))
                  where c.CustomerID == o.CustomerID
                  select new { c, o },
            ss => from c in ss.Set<Customer>().Where(x => x.City == city)
                  from o in ss.Set<Order>().Where(x => x.OrderDate >= startDate && x.OrderDate <= endDate)
                  where c.CustomerID == o.CustomerID
                  select new { c, o });

        city = "Berlin";
        startDate = new DateTime(1998, 4, 1);
        endDate = new DateTime(1998, 5, 1);

        await AssertQuery(
            async,
            ss => from c in ((DbSet<Customer>)ss.Set<Customer>()).FromSqlRaw(
                      NormalizeDelimitersInRawString("SELECT * FROM [Customers] WHERE [City] = {0}"), city)
                  from o in ((DbSet<Order>)ss.Set<Order>()).FromSql(
                      NormalizeDelimitersInInterpolatedString(
                          $"SELECT * FROM [Orders] WHERE [OrderDate] BETWEEN {startDate} AND {endDate}"))
                  where c.CustomerID == o.CustomerID
                  select new { c, o },
            ss => from c in ss.Set<Customer>().Where(x => x.City == city)
                  from o in ss.Set<Order>().Where(x => x.OrderDate >= startDate && x.OrderDate <= endDate)
                  where c.CustomerID == o.CustomerID
                  select new { c, o });
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task FromSqlRaw_queryable_with_null_parameter(bool async)
    {
        uint? reportsTo = null;

        return AssertQuery(
            async,
            ss => ((DbSet<Employee>)ss.Set<Employee>()).FromSqlRaw(
                NormalizeDelimitersInRawString(
                    // ReSharper disable once ExpressionIsAlwaysNull
                    "SELECT * FROM [Employees] WHERE [ReportsTo] = {0} OR ([ReportsTo] IS NULL AND {0} IS NULL)"), reportsTo),
            ss => ss.Set<Employee>().Where(x => x.ReportsTo == reportsTo));
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task<string?> FromSqlRaw_queryable_with_parameters_and_closure(bool async)
    {
        var city = "London";
        var contactTitle = "Sales Representative";

        using var context = CreateContext();
        var query = context.Set<Customer>().FromSqlRaw(
                NormalizeDelimitersInRawString("SELECT * FROM [Customers] WHERE [City] = {0}"), city)
            .Where(c => c.ContactTitle == contactTitle);
        var queryString = query.ToQueryString();

        var actual = async
            ? await query.ToArrayAsync()
            : query.ToArray();

        Assert.Equal(3, actual.Length);
        Assert.True(actual.All(c => c.City == "London"));
        Assert.True(actual.All(c => c.ContactTitle == "Sales Representative"));

        return queryString;
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task FromSqlRaw_queryable_simple_cache_key_includes_query_string(bool async)
    {
        await AssertQuery(
            async,
            ss => ((DbSet<Customer>)ss.Set<Customer>())
                .FromSqlRaw(NormalizeDelimitersInRawString("SELECT * FROM [Customers] WHERE [City] = 'London'")),
            ss => ss.Set<Customer>().Where(x => x.City == "London"));

        await AssertQuery(
            async,
            ss => ((DbSet<Customer>)ss.Set<Customer>())
                .FromSqlRaw(NormalizeDelimitersInRawString("SELECT * FROM [Customers] WHERE [City] = 'Seattle'")),
            ss => ss.Set<Customer>().Where(x => x.City == "Seattle"));
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task FromSqlRaw_queryable_with_parameters_cache_key_includes_parameters(bool async)
    {
        var city = "London";
        var contactTitle = "Sales Representative";
        var sql = "SELECT * FROM [Customers] WHERE [City] = {0} AND [ContactTitle] = {1}";

        await AssertQuery(
            async,
            ss => ((DbSet<Customer>)ss.Set<Customer>()).FromSqlRaw(NormalizeDelimitersInRawString(sql), city, contactTitle),
            ss => ss.Set<Customer>().Where(x => x.City == city && x.ContactTitle == contactTitle));

        city = "Madrid";
        contactTitle = "Accounting Manager";

        await AssertQuery(
            async,
            ss => ((DbSet<Customer>)ss.Set<Customer>()).FromSqlRaw(NormalizeDelimitersInRawString(sql), city, contactTitle),
            ss => ss.Set<Customer>().Where(x => x.City == city && x.ContactTitle == contactTitle));
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task FromSqlRaw_queryable_simple_as_no_tracking_not_composed(bool async)
        => AssertQuery(
            async,
            ss => ((DbSet<Customer>)ss.Set<Customer>())
                .FromSqlRaw(NormalizeDelimitersInRawString("SELECT * FROM [Customers]"))
                .AsNoTracking(),
            ss => ss.Set<Customer>());

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task FromSqlRaw_queryable_simple_projection_composed(bool async)
    {
        using var context = CreateContext();
        var boolMapping = (RelationalTypeMapping)context.GetService<ITypeMappingSource>().FindMapping(typeof(bool))!;
        var boolLiteral = boolMapping.GenerateSqlLiteral(true);

        await AssertQuery(
            async,
            ss => ((DbSet<Product>)ss.Set<Product>()).FromSqlRaw(
                    NormalizeDelimitersInRawString(
                        @"SELECT *
FROM [Products]
WHERE [Discontinued] <> "
                        + boolLiteral
                        + @"
AND (([UnitsInStock] + [UnitsOnOrder]) < [ReorderLevel])"))
                .Select(p => p.ProductName),
            ss => ss.Set<Product>()
                .Where(x => x.Discontinued != true && (x.UnitsInStock + x.UnitsOnOrder) < x.ReorderLevel)
                .Select(x => x.ProductName));
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task FromSqlRaw_queryable_simple_include(bool async)
        => AssertQuery(
            async,
            ss => ((DbSet<Customer>)ss.Set<Customer>())
                .FromSqlRaw(NormalizeDelimitersInRawString("SELECT * FROM [Customers]"))
                .Include(c => c.Orders),
            ss => ss.Set<Customer>(),
            elementAsserter: (e, a) => AssertInclude(e, a, new ExpectedInclude<Customer>(x => x.Orders)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task FromSqlRaw_queryable_simple_composed_include(bool async)
        => AssertQuery(
            async,
            ss => ((DbSet<Customer>)ss.Set<Customer>())
                .FromSqlRaw(NormalizeDelimitersInRawString("SELECT * FROM [Customers]"))
                .Include(c => c.Orders)
                .Where(c => c.City == "London"),
            ss => ss.Set<Customer>().Where(c => c.City == "London"),
            elementAsserter: (e, a) => AssertInclude(e, a, new ExpectedInclude<Customer>(x => x.Orders)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task FromSqlRaw_annotations_do_not_affect_successive_calls(bool async)
    {
        using var context = CreateContext();
        var query = context.Customers
            .FromSqlRaw(NormalizeDelimitersInRawString("SELECT * FROM [Customers] WHERE [ContactName] LIKE '%z%'"));

        var actual = async
            ? await query.ToArrayAsync()
            : query.ToArray();

        Assert.Equal(14, actual.Length);

        query = context.Customers;
        actual = async
            ? await query.ToArrayAsync()
            : query.ToArray();

        Assert.Equal(91, actual.Length);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task FromSqlRaw_composed_with_nullable_predicate(bool async)
        => AssertQuery(
            async,
            ss => ((DbSet<Customer>)ss.Set<Customer>())
                .FromSqlRaw(NormalizeDelimitersInRawString("SELECT * FROM [Customers]"))
                .Where(c => c.ContactName == c.CompanyName),
            ss => ss.Set<Customer>().Where(c => c.ContactName == c.CompanyName),
            assertEmpty: true);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task FromSqlRaw_with_dbParameter(bool async)
    {
        var parameter = CreateDbParameter("@city", "London");

        await AssertQuery(
            async,
            ss => ((DbSet<Customer>)ss.Set<Customer>()).FromSqlRaw(
                NormalizeDelimitersInRawString("SELECT * FROM [Customers] WHERE [City] = @city"), parameter),
            ss => ss.Set<Customer>().Where(x => x.City == "London"));
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task FromSqlRaw_with_dbParameter_without_name_prefix(bool async)
    {
        var parameter = CreateDbParameter("city", "London");

        await AssertQuery(
            async,
            ss => ((DbSet<Customer>)ss.Set<Customer>()).FromSqlRaw(
                NormalizeDelimitersInRawString("SELECT * FROM [Customers] WHERE [City] = @city"), parameter),
            ss => ss.Set<Customer>().Where(x => x.City == "London"));
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task FromSqlRaw_with_dbParameter_mixed(bool async)
    {
        var city = "London";
        var title = "Sales Representative";

        var titleParameter = CreateDbParameter("@title", title);

        await AssertQuery(
            async,
            ss => ((DbSet<Customer>)ss.Set<Customer>()).FromSqlRaw(
                NormalizeDelimitersInRawString(
                    "SELECT * FROM [Customers] WHERE [City] = {0} AND [ContactTitle] = @title"), city, titleParameter),
            ss => ss.Set<Customer>().Where(x => x.City == city && x.ContactTitle == title));

        var cityParameter = CreateDbParameter("@city", city);

        await AssertQuery(
            async,
            ss => ((DbSet<Customer>)ss.Set<Customer>()).FromSqlRaw(
                NormalizeDelimitersInRawString(
                    "SELECT * FROM [Customers] WHERE [City] = @city AND [ContactTitle] = {1}"), cityParameter, title),
            ss => ss.Set<Customer>().Where(x => x.City == city && x.ContactTitle == title));
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task FromSqlRaw_with_dbParameter_and_regular_parameter_with_same_name(bool async)
    {
        var city = "London";
        var foo = "Sales Representative";

        var cityParameter = CreateDbParameter("@foo", city);

        await AssertQuery(
            async,
            ss => ((DbSet<Customer>)ss.Set<Customer>())
                .FromSqlRaw(NormalizeDelimitersInRawString("SELECT * FROM [Customers] WHERE [City] = {0}"), cityParameter)
                .Where(c => c.ContactTitle == foo),
            ss => ss.Set<Customer>().Where(x => x.City == city && x.ContactTitle == foo));
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Include_does_not_close_user_opened_connection_for_empty_result(bool async)
    {
        Fixture.TestStore.CloseConnection();
        using (var context = CreateContext())
        {
            var connection = context.Database.GetDbConnection();

            Assert.Equal(ConnectionState.Closed, connection.State);

            context.Database.OpenConnection();

            Assert.Equal(ConnectionState.Open, connection.State);

            var query = context.Customers
                .Include(v => v.Orders)
                .Where(v => v.CustomerID == "MAMRFC");

            var actual = async
                ? await query.ToArrayAsync()
                : query.ToArray();

            Assert.False(query.Any());
            Assert.Equal(ConnectionState.Open, connection.State);

            context.Database.CloseConnection();

            Assert.Equal(ConnectionState.Closed, connection.State);
        }

        Fixture.TestStore.OpenConnection();
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task FromSqlRaw_with_db_parameters_called_multiple_times(bool async)
    {
        using var context = CreateContext();
        var parameter = CreateDbParameter("@id", "ALFKI");

        var query = context.Customers.FromSqlRaw(
            NormalizeDelimitersInRawString("SELECT * FROM [Customers] WHERE [CustomerID] = @id"), parameter);

        // ReSharper disable PossibleMultipleEnumeration
        var result1 = async
            ? await query.ToArrayAsync()
            : query.ToArray();

        Assert.Single(result1);

        var result2 = async
            ? await query.ToArrayAsync()
            : query.ToArray();
        // ReSharper restore PossibleMultipleEnumeration

        Assert.Single(result2);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task FromSqlRaw_with_SelectMany_and_include(bool async)
        => AssertQuery(
            async,
            ss => from c1 in ((DbSet<Customer>)ss.Set<Customer>())
                      .FromSqlRaw(NormalizeDelimitersInRawString("SELECT * FROM [Customers] WHERE [CustomerID] = 'ALFKI'"))
                  from c2 in ((DbSet<Customer>)ss.Set<Customer>()).FromSqlRaw(
                          NormalizeDelimitersInRawString("SELECT * FROM [Customers] WHERE [CustomerID] = 'AROUT'"))
                      .Include(c => c.Orders)
                  select new { c1, c2 },
            ss => from c1 in ss.Set<Customer>().Where(x => x.CustomerID == "ALFKI")
                  from c2 in ss.Set<Customer>().Where(x => x.CustomerID == "AROUT")
                  select new { c1, c2 },
            elementAsserter: (e, a) =>
            {
                AssertEqual(e.c1, a.c1);
                AssertInclude(e.c2, a.c2, new ExpectedInclude<Customer>(x => x.Orders));
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task FromSqlRaw_with_join_and_include(bool async)
        => AssertQuery(
            async,
            ss => from c in ((DbSet<Customer>)ss.Set<Customer>())
                      .FromSqlRaw(NormalizeDelimitersInRawString("SELECT * FROM [Customers] WHERE [CustomerID] = 'ALFKI'"))
                  join o in ((DbSet<Order>)ss.Set<Order>()).FromSqlRaw(
                          NormalizeDelimitersInRawString("SELECT * FROM [Orders] WHERE [OrderID] <> 1"))
                      .Include(o => o.OrderDetails)
                      on c.CustomerID equals o.CustomerID
                  select new { c, o },
            ss => from c in ss.Set<Customer>().Where(x => x.CustomerID == "ALFKI")
                  join o in ss.Set<Order>().Where(x => x.OrderID != 1)
                      on c.CustomerID equals o.CustomerID
                  select new { c, o },
            elementSorter: e => (e.c.CustomerID, e.o.OrderID),
            elementAsserter: (e, a) =>
            {
                AssertEqual(e.c, a.c);
                AssertInclude(e.o, a.o, new ExpectedInclude<Order>(x => x.OrderDetails));
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Include_closed_connection_opened_by_it_when_buffering(bool async)
    {
        Fixture.TestStore.CloseConnection();
        using var context = CreateContext();
        var connection = context.Database.GetDbConnection();

        Assert.Equal(ConnectionState.Closed, connection.State);

        var query = context.Customers
            .Include(v => v.Orders)
            .Where(v => v.CustomerID == "ALFKI");

        var actual = async
            ? await query.ToArrayAsync()
            : query.ToArray();

        Assert.NotEmpty(query);
        Assert.Equal(ConnectionState.Closed, connection.State);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task FromSqlInterpolated_with_inlined_db_parameter(bool async)
    {
        var parameter = CreateDbParameter("@somename", "ALFKI");

        await AssertQuery(
            async,
            ss => ((DbSet<Customer>)ss.Set<Customer>())
                .FromSql(NormalizeDelimitersInInterpolatedString($"SELECT * FROM [Customers] WHERE [CustomerID] = {parameter}")),
            ss => ss.Set<Customer>().Where(x => x.CustomerID == "ALFKI"));
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task FromSql_with_inlined_db_parameter(bool async)
    {
        var parameter = CreateDbParameter("@somename", "ALFKI");

        await AssertQuery(
            async,
            ss => ((DbSet<Customer>)ss.Set<Customer>())
                .FromSql(
                    NormalizeDelimitersInInterpolatedString($"SELECT * FROM [Customers] WHERE [CustomerID] = {parameter}")),
            ss => ss.Set<Customer>().Where(x => x.CustomerID == "ALFKI"));
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task FromSqlInterpolated_with_inlined_db_parameter_without_name_prefix(bool async)
    {
        var parameter = CreateDbParameter("somename", "ALFKI");

        await AssertQuery(
            async,
            ss => ((DbSet<Customer>)ss.Set<Customer>())
                .FromSql(NormalizeDelimitersInInterpolatedString($"SELECT * FROM [Customers] WHERE [CustomerID] = {parameter}")),
            ss => ss.Set<Customer>().Where(x => x.CustomerID == "ALFKI"));
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task FromSql_with_inlined_db_parameter_without_name_prefix(bool async)
    {
        var parameter = CreateDbParameter("somename", "ALFKI");

        await AssertQuery(
            async,
            ss => ((DbSet<Customer>)ss.Set<Customer>())
                .FromSql(
                    NormalizeDelimitersInInterpolatedString($"SELECT * FROM [Customers] WHERE [CustomerID] = {parameter}")),
            ss => ss.Set<Customer>().Where(x => x.CustomerID == "ALFKI"));
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task FromSqlInterpolated_parameterization_issue_12213(bool async)
    {
        using var context = CreateContext();
        var min = 10300;
        var max = 10400;

        var query1 = context.Orders
            .FromSql(NormalizeDelimitersInInterpolatedString($"SELECT * FROM [Orders] WHERE [OrderID] >= {min}"))
            .Select(i => i.OrderID);

        var actual1 = async
            ? await query1.ToArrayAsync()
            : query1.ToArray();

        var query2 = context.Orders
            .Where(o => o.OrderID <= max && query1.Contains(o.OrderID))
            .Select(o => o.OrderID);

        var actual2 = async
            ? await query2.ToArrayAsync()
            : query2.ToArray();

        var query3 = context.Orders
            .Where(o => o.OrderID <= max
                && context.Orders
                    .FromSql(NormalizeDelimitersInInterpolatedString($"SELECT * FROM [Orders] WHERE [OrderID] >= {min}"))
                    .Select(i => i.OrderID)
                    .Contains(o.OrderID))
            .Select(o => o.OrderID);

        var actual3 = async
            ? await query3.ToArrayAsync()
            : query3.ToArray();
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task FromSqlRaw_does_not_parameterize_interpolated_string(bool async)
    {
        var tableName = "Orders";
        var max = 10250;

        await AssertQuery(
            async,
            ss => ((DbSet<Order>)ss.Set<Order>()).FromSqlRaw(
                NormalizeDelimitersInRawString($"SELECT * FROM [{tableName}] WHERE [OrderID] < {{0}}"), max),
            ss => ss.Set<Order>().Where(x => x.OrderID < max));
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Entity_equality_through_fromsql(bool async)
        => AssertQuery(
            async,
            ss => ((DbSet<Order>)ss.Set<Order>())
                .FromSqlRaw(NormalizeDelimitersInRawString("SELECT * FROM [Orders]"))
                .Where(o => o.Customer == new Customer { CustomerID = "VINET" }),
            ss => ss.Set<Order>().Where(o => o.Customer == new Customer { CustomerID = "VINET" }));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task FromSqlRaw_with_set_operation(bool async)
        => AssertQuery(
            async,
            ss => ((DbSet<Customer>)ss.Set<Customer>())
                .FromSqlRaw(NormalizeDelimitersInRawString("SELECT * FROM [Customers] WHERE [City] = 'London'"))
                .Concat(
                    ((DbSet<Customer>)ss.Set<Customer>())
                    .FromSqlRaw(NormalizeDelimitersInRawString("SELECT * FROM [Customers] WHERE [City] = 'Berlin'"))),
            ss => ss.Set<Customer>().Where(x => x.City == "London")
                .Concat(ss.Set<Customer>().Where(x => x.City == "Berlin")));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Keyless_entity_with_all_nulls(bool async)
        => AssertQuery(
            async,
            ss => ((DbSet<OrderQuery>)ss.Set<OrderQuery>())
                .FromSqlRaw(NormalizeDelimitersInRawString("SELECT NULL AS [CustomerID] FROM [Customers] WHERE [City] = 'Berlin'"))
                .IgnoreQueryFilters(),
            ss => ss.Set<Customer>().Where(x => x.City == "Berlin").Select(x => new OrderQuery(null!)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task FromSql_used_twice_without_parameters(bool async)
    {
        await AssertAny(
            async,
            ss => ((DbSet<OrderQuery>)ss.Set<OrderQuery>())
                .FromSqlRaw(NormalizeDelimitersInRawString("SELECT 'ALFKI' AS [CustomerID]"))
                .IgnoreQueryFilters(),
            ss => ss.Set<Customer>().Where(x => x.CustomerID == "ALFKI").Select(x => new OrderQuery(x.CustomerID)));

        await AssertAny(
            async,
            ss => ((DbSet<OrderQuery>)ss.Set<OrderQuery>())
                .FromSqlRaw(NormalizeDelimitersInRawString("SELECT 'ALFKI' AS [CustomerID]"))
                .IgnoreQueryFilters(),
            ss => ss.Set<Customer>().Where(x => x.CustomerID == "ALFKI").Select(x => new OrderQuery(x.CustomerID)));
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task FromSql_used_twice_with_parameters(bool async)
    {
        await AssertAny(
            async,
            ss => ((DbSet<OrderQuery>)ss.Set<OrderQuery>())
                .FromSqlRaw(NormalizeDelimitersInRawString("SELECT {0} AS [CustomerID]"), "ALFKI")
                .IgnoreQueryFilters(),
            ss => ss.Set<Customer>().Where(x => x.CustomerID == "ALFKI").Select(x => new OrderQuery(x.CustomerID)));

        await AssertAny(
            async,
            ss => ((DbSet<OrderQuery>)ss.Set<OrderQuery>())
                .FromSqlRaw(NormalizeDelimitersInRawString("SELECT {0} AS [CustomerID]"), "ALFKI")
                .IgnoreQueryFilters(),
            ss => ss.Set<Customer>().Where(x => x.CustomerID == "ALFKI").Select(x => new OrderQuery(x.CustomerID)));
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task FromSql_Count_used_twice_without_parameters(bool async)
    {
        await AssertCount(
            async,
            ss => ((DbSet<OrderQuery>)ss.Set<OrderQuery>())
                .FromSqlRaw(NormalizeDelimitersInRawString("SELECT 'ALFKI' AS [CustomerID]"))
                .IgnoreQueryFilters(),
            ss => ss.Set<Customer>().Where(x => x.CustomerID == "ALFKI").Select(x => new OrderQuery(x.CustomerID)));

        await AssertCount(
            async,
            ss => ((DbSet<OrderQuery>)ss.Set<OrderQuery>())
                .FromSqlRaw(NormalizeDelimitersInRawString("SELECT 'ALFKI' AS [CustomerID]"))
                .IgnoreQueryFilters(),
            ss => ss.Set<Customer>().Where(x => x.CustomerID == "ALFKI").Select(x => new OrderQuery(x.CustomerID)));
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task FromSql_Count_used_twice_with_parameters(bool async)
    {
        await AssertCount(
            async,
            ss => ((DbSet<OrderQuery>)ss.Set<OrderQuery>())
                .FromSqlRaw(NormalizeDelimitersInRawString("SELECT {0} AS [CustomerID]"), "ALFKI")
                .IgnoreQueryFilters(),
            ss => ss.Set<Customer>().Where(x => x.CustomerID == "ALFKI").Select(x => new OrderQuery(x.CustomerID)));

        await AssertCount(
            async,
            ss => ((DbSet<OrderQuery>)ss.Set<OrderQuery>())
                .FromSqlRaw(NormalizeDelimitersInRawString("SELECT {0} AS [CustomerID]"), "ALFKI")
                .IgnoreQueryFilters(),
            ss => ss.Set<Customer>().Where(x => x.CustomerID == "ALFKI").Select(x => new OrderQuery(x.CustomerID)));
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Line_endings_after_Select(bool async)
        => AssertQuery(
            async,
            ss => ((DbSet<Customer>)ss.Set<Customer>())
                .FromSqlRaw(NormalizeDelimitersInRawString("SELECT" + Environment.NewLine + "* FROM [Customers]"))
                .Where(e => e.City == "Seattle"),
            ss => ss.Set<Customer>().Where(x => x.City == "Seattle"));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task FromSql_with_db_parameter_in_split_query(bool async)
        => AssertQuery(
            async,
            ss => ((DbSet<Customer>)ss.Set<Customer>())
                .FromSqlRaw(
                    NormalizeDelimitersInRawString("SELECT * FROM [Customers] WHERE [CustomerID] = {0}"),
                    CreateDbParameter("customerID", "ALFKI"))
                .Include(e => e.Orders)
                .ThenInclude(o => o.OrderDetails)
                .AsSplitQuery(),
            ss => ss.Set<Customer>().Where(x => x.CustomerID == "ALFKI"),
            elementAsserter: (e, a) => AssertInclude(
                e,
                a,
                new ExpectedInclude<Customer>(x => x.Orders),
                new ExpectedInclude<Order>(x => x.OrderDetails, "Orders")));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task FromSqlRaw_queryable_simple_projection_not_composed(bool async)
        => AssertQuery(
            async,
            ss => ((DbSet<Customer>)ss.Set<Customer>())
                .FromSqlRaw(NormalizeDelimitersInRawString("SELECT * FROM [Customers]"))
                .Select(c => new { c.CustomerID, c.City })
                .AsNoTracking(),
            ss => ss.Set<Customer>().Select(c => new { c.CustomerID, c.City }),
            elementSorter: e => e.CustomerID,
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.CustomerID, a.CustomerID);
                Assert.Equal(e.City, a.City);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task FromSqlRaw_in_subquery_with_dbParameter(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().Where(o => ((DbSet<Customer>)ss.Set<Customer>()).FromSqlRaw(
                    NormalizeDelimitersInRawString(@"SELECT * FROM [Customers] WHERE [City] = @city"),
                    // ReSharper disable once FormatStringProblem
                    CreateDbParameter("@city", "London"))
                .Select(c => c.CustomerID)
                .Contains(o.CustomerID)),
            ss => ss.Set<Order>().Where(o => ss.Set<Customer>().Where(x => x.City == "London")
                .Select(c => c.CustomerID)
                .Contains(o.CustomerID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task FromSqlRaw_in_subquery_with_positional_dbParameter_without_name(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().Where(o => ((DbSet<Customer>)ss.Set<Customer>())
                .FromSqlRaw(
                    NormalizeDelimitersInRawString(@"SELECT * FROM [Customers] WHERE [City] = {0}"),
                    // ReSharper disable once FormatStringProblem
                    CreateDbParameter(null!, "London"))
                .Select(c => c.CustomerID)
                .Contains(o.CustomerID)),
            ss => ss.Set<Order>().Where(o => ss.Set<Customer>().Where(x => x.City == "London")
                .Select(c => c.CustomerID)
                .Contains(o.CustomerID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task FromSqlRaw_in_subquery_with_positional_dbParameter_with_name(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Order>().Where(o => ((DbSet<Customer>)ss.Set<Customer>())
                .FromSqlRaw(
                    NormalizeDelimitersInRawString(@"SELECT * FROM [Customers] WHERE [City] = {0}"),
                    // ReSharper disable once FormatStringProblem
                    CreateDbParameter("@city", "London"))
                .Select(c => c.CustomerID)
                .Contains(o.CustomerID)),
            ss => ss.Set<Order>().Where(o => ss.Set<Customer>().Where(x => x.City == "London")
                .Select(c => c.CustomerID)
                .Contains(o.CustomerID)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task FromSqlRaw_with_dbParameter_mixed_in_subquery(bool async)
    {
        const string city = "London";
        const string title = "Sales Representative";

        await AssertQuery(
            async,
            ss => ss.Set<Order>().Where(o => ((DbSet<Customer>)ss.Set<Customer>())
                .FromSqlRaw(
                    NormalizeDelimitersInRawString(@"SELECT * FROM [Customers] WHERE [City] = {0} AND [ContactTitle] = @title"),
                    city,
                    // ReSharper disable once FormatStringProblem
                    CreateDbParameter("@title", title))
                .Select(c => c.CustomerID)
                .Contains(o.CustomerID)),
            ss => ss.Set<Order>().Where(o => ss.Set<Customer>().Where(x => x.City == city && x.ContactTitle == title)
                .Select(c => c.CustomerID)
                .Contains(o.CustomerID)));

        await AssertQuery(
            async,
            ss => ss.Set<Order>().Where(o => ((DbSet<Customer>)ss.Set<Customer>())
                .FromSqlRaw(
                    NormalizeDelimitersInRawString(@"SELECT * FROM [Customers] WHERE [City] = @city AND [ContactTitle] = {1}"),
                    // ReSharper disable once FormatStringProblem
                    CreateDbParameter("@city", city),
                    title)
                .Select(c => c.CustomerID)
                .Contains(o.CustomerID)),
            ss => ss.Set<Order>().Where(o => ss.Set<Customer>().Where(x => x.City == city && x.ContactTitle == title)
                .Select(c => c.CustomerID)
                .Contains(o.CustomerID)));
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task FromSqlRaw_composed_with_common_table_expression(bool async)
        => AssertQuery(
            async,
            ss => ((DbSet<Customer>)ss.Set<Customer>())
                .FromSqlRaw(
                    NormalizeDelimitersInRawString(
                        @"WITH [Customers2] AS (
    SELECT * FROM [Customers]
)
SELECT * FROM [Customers2]"))
                .Where(c => c.ContactName!.Contains("z")),
            ss => ss.Set<Customer>().Where(c => c.ContactName!.Contains("z")));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Multiple_occurrences_of_FromSql_with_db_parameter_adds_two_parameters(bool async)
    {
        using var context = CreateContext();
        var city = "Seattle";

        var dbParameter1 = CreateDbParameter("city", city);
        dbParameter1.Size = 7;
        var subquery1 = context.Database.SqlQueryRaw<UnmappedCustomer>(
            NormalizeDelimitersInRawString("SELECT * FROM [Customers] WHERE [City] = {0}"),
            dbParameter1);

        var dbParameter2 = CreateDbParameter("city", city);
        dbParameter2.Size = 3;
        var subquery2 = context.Database.SqlQueryRaw<UnmappedCustomer>(
            NormalizeDelimitersInRawString("SELECT * FROM [Customers] WHERE [City] = {0}"),
            dbParameter2);

        var query = subquery1.Intersect(subquery2);

        var actual = async
            ? await query.ToArrayAsync()
            : query.ToArray();

        Assert.Empty(actual);
    }

    // DbParameters with the same name in the same query need to be renamed to be unique. That's only possible when the SQL references
    // the parameters positionally ({0}), since EF can't rewrite a name which is hard-coded in the SQL. Previously the second parameter
    // was renamed, but the SQL kept referencing the first one, silently using the wrong value. See #32932.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Union_of_FromSql_with_same_named_db_parameters_hardcoded_in_sql_throws(bool async)
    {
        using var context = CreateContext();

        var query = FromSqlCity(context, "@city", CreateDbParameter("city", "Seattle"))
            .Union(FromSqlCity(context, "@city", CreateDbParameter("city", "London")));

        await AssertDuplicateParameterNameThrows(query, "city", async);
    }

    // Even if the values are the same, we don't try to detect that the parameters are equivalent and silently share them.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Union_of_FromSql_with_same_named_same_valued_db_parameters_hardcoded_in_sql_throws(bool async)
    {
        using var context = CreateContext();

        var query = FromSqlCity(context, "@city", CreateDbParameter("city", "Seattle"))
            .Union(FromSqlCity(context, "@city", CreateDbParameter("city", "Seattle")));

        await AssertDuplicateParameterNameThrows(query, "city", async);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Union_of_FromSql_with_differently_named_db_parameters_hardcoded_in_sql(bool async)
    {
        using var context = CreateContext();

        var query = FromSqlCity(context, "@city1", CreateDbParameter("city1", "Seattle"))
            .Union(FromSqlCity(context, "@city2", CreateDbParameter("city2", "London")));

        await AssertSeattleAndLondon(query, async);
    }

    // The first parameter keeps its name, which is hard-coded in the SQL. The second is renamed, which is fine since it's referenced
    // positionally.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Union_of_FromSql_with_same_named_db_parameters_hardcoded_then_positional(bool async)
    {
        using var context = CreateContext();

        var query = FromSqlCity(context, "@city", CreateDbParameter("city", "Seattle"))
            .Union(FromSqlCity(context, "{0}", CreateDbParameter("city", "London")));

        await AssertSeattleAndLondon(query, async);
    }

    // A DbParameter whose name doesn't appear in the SQL isn't referenced at all, so it doesn't reserve its name, and is renamed as
    // before instead of conflicting with the hard-coded parameter.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Union_of_FromSql_with_db_parameter_hardcoded_in_sql_and_unused_db_parameter_of_same_name(bool async)
    {
        using var context = CreateContext();

        var query = FromSqlCity(context, "@city", CreateDbParameter("city", "Seattle"))
            .Union(FromSqlCity(context, "'London'", CreateDbParameter("city", "Paris")));

        await AssertSeattleAndLondon(query, async);
    }

    // A DbParameter referenced both positionally and by name keeps its name, since renaming it would leave the by-name reference
    // pointing at the EF-generated parameter for the captured variable, which therefore has to be renamed instead.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Union_of_captured_variable_then_FromSql_with_db_parameter_of_same_name_positional_and_hardcoded_in_sql(
        bool async)
    {
        using var context = CreateContext();

        var city = "Seattle";
        var query = context.Set<Customer>().Where(c => c.City == city)
            .Union(FromSqlCity(context, "{0} AND [City] = @city", CreateDbParameter("city", "London")));

        await AssertSeattleAndLondon(query, async);
    }

    // Both DbParameters reference the name in the SQL (one also positionally), so neither can be renamed.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Union_of_FromSql_with_same_named_db_parameters_hardcoded_and_positional_and_hardcoded_in_sql_throws(
        bool async)
    {
        using var context = CreateContext();

        var query = FromSqlCity(context, "@city", CreateDbParameter("city", "Seattle"))
            .Union(FromSqlCity(context, "{0} AND [City] = @city", CreateDbParameter("city", "London")));

        await AssertDuplicateParameterNameThrows(query, "city", async);
    }

    // The same DbParameter instance is used by two FromSqls: one references it positionally and the other by name. Its name is hard-coded
    // in the second SQL, so it must not be renamed while processing the first, whichever comes first.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Union_of_FromSql_with_same_db_parameter_instance_positional_then_hardcoded(bool async)
    {
        using var context = CreateContext();

        var parameter = CreateDbParameter("city", "London");
        var query = FromSqlCity(context, "{0}", parameter)
            .Union(FromSqlCity(context, "@city", parameter));

        await AssertLondon(query, async);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Union_of_FromSql_with_same_db_parameter_instance_hardcoded_then_positional(bool async)
    {
        using var context = CreateContext();

        var parameter = CreateDbParameter("city", "London");
        var query = FromSqlCity(context, "@city", parameter)
            .Union(FromSqlCity(context, "{0}", parameter));

        await AssertLondon(query, async);
    }

    // The second parameter's name is hard-coded in the SQL, so the first, which is referenced positionally, is renamed to make way for it.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Union_of_FromSql_with_same_named_db_parameters_positional_then_hardcoded(bool async)
    {
        using var context = CreateContext();

        var query = FromSqlCity(context, "{0}", CreateDbParameter("city", "Seattle"))
            .Union(FromSqlCity(context, "@city", CreateDbParameter("city", "London")));

        await AssertSeattleAndLondon(query, async);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Union_of_FromSql_with_same_named_db_parameters_one_prefixed_hardcoded_in_sql_throws(bool async)
    {
        using var context = CreateContext();

        var query = FromSqlCity(context, "@city", CreateDbParameter("@city", "Seattle"))
            .Union(FromSqlCity(context, "@city", CreateDbParameter("city", "London")));

        await AssertDuplicateParameterNameThrows(query, "city", async);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Union_of_FromSql_with_db_parameters_differing_by_case_hardcoded_in_sql_throws(bool async)
    {
        using var context = CreateContext();

        var query = FromSqlCity(context, "@city", CreateDbParameter("city", "Seattle"))
            .Union(FromSqlCity(context, "@City", CreateDbParameter("City", "London")));

        await AssertDuplicateParameterNameThrows(query, "City", async);
    }

    // A parameter which isn't a DbParameter would get a generated name (p0), which is the name hard-coded for the DbParameter, so the
    // generated name is changed.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Union_of_FromSql_with_db_parameter_name_conflicting_with_generated_name_hardcoded_in_sql(bool async)
    {
        using var context = CreateContext();

        var seattle = "Seattle";
        var query = context.Set<Customer>()
            .FromSqlRaw(NormalizeDelimitersInRawString("SELECT * FROM [Customers] WHERE [City] = {0}"), seattle)
            .Union(FromSqlCity(context, "@p0", CreateDbParameter("p0", "London")));

        await AssertSeattleAndLondon(query, async);
    }

    // EF names the parameter for a captured variable after the variable. The name of a DbParameter hard-coded in the SQL can't be
    // changed, so the one EF generates has to be, whichever of the two is encountered first.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Union_of_captured_variable_then_FromSql_with_db_parameter_of_same_name_hardcoded_in_sql(bool async)
    {
        using var context = CreateContext();

        var city = "Seattle";
        var query = context.Set<Customer>().Where(c => c.City == city)
            .Union(FromSqlCity(context, "@city", CreateDbParameter("city", "London")));

        await AssertSeattleAndLondon(query, async);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Union_of_FromSql_with_db_parameter_hardcoded_in_sql_then_captured_variable_of_same_name(bool async)
    {
        using var context = CreateContext();

        var city = "Seattle";
        var query = FromSqlCity(context, "@city", CreateDbParameter("city", "London"))
            .Union(context.Set<Customer>().Where(c => c.City == city));

        await AssertSeattleAndLondon(query, async);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Captured_variable_in_predicate_then_FromSql_subquery_with_db_parameter_of_same_name_hardcoded_in_sql(
        bool async)
    {
        using var context = CreateContext();

        var city = "Seattle";
        var query = context.Set<Customer>()
            .Where(
                c => c.City == city
                    || FromSqlCity(context, "@city", CreateDbParameter("city", "London")).Any(l => l.CustomerID == c.CustomerID));

        await AssertSeattleAndLondon(query, async);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task FromSqlRaw_compiled_with_same_named_db_parameters_hardcoded_in_sql_throws(bool async)
    {
        var sql = NormalizeDelimitersInRawString("SELECT * FROM [Customers] WHERE [City] = @city");
        var expectedMessage = RelationalStrings.FromSqlDuplicateParameterName("city");

        // The same compiled query throws on every execution, not just the first
        if (async)
        {
            var query = EF.CompileAsyncQuery((NorthwindContext context) => context.Set<Customer>()
                .FromSqlRaw(sql, CreateDbParameter("city", "Seattle"))
                .Union(context.Set<Customer>().FromSqlRaw(sql, CreateDbParameter("city", "London"))));

            for (var i = 0; i < 2; i++)
            {
                using var context = CreateContext();
                var exception = await Assert.ThrowsAsync<InvalidOperationException>(async () => await query(context).ToListAsync());
                Assert.Equal(expectedMessage, exception.Message);
            }
        }
        else
        {
            var query = EF.CompileQuery((NorthwindContext context) => context.Set<Customer>()
                .FromSqlRaw(sql, CreateDbParameter("city", "Seattle"))
                .Union(context.Set<Customer>().FromSqlRaw(sql, CreateDbParameter("city", "London"))));

            for (var i = 0; i < 2; i++)
            {
                using var context = CreateContext();
                var exception = Assert.Throws<InvalidOperationException>(() => query(context).ToList());
                Assert.Equal(expectedMessage, exception.Message);
            }
        }
    }

    // Executing the same compiled query repeatedly, where the DbParameter names have to be uniquified, works every time.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task FromSqlRaw_compiled_with_same_named_db_parameters_positional_in_sql(bool async)
    {
        var sql = NormalizeDelimitersInRawString("SELECT * FROM [Customers] WHERE [City] = {0}");

        if (async)
        {
            var query = EF.CompileAsyncQuery((NorthwindContext context) => context.Set<Customer>()
                .FromSqlRaw(sql, CreateDbParameter("city", "Seattle"))
                .Union(context.Set<Customer>().FromSqlRaw(sql, CreateDbParameter("city", "London"))));

            for (var i = 0; i < 2; i++)
            {
                using var context = CreateContext();
                Assert.Equal(SeattleAndLondonCustomerCount, (await query(context).ToListAsync()).Count);
            }
        }
        else
        {
            var query = EF.CompileQuery((NorthwindContext context) => context.Set<Customer>()
                .FromSqlRaw(sql, CreateDbParameter("city", "Seattle"))
                .Union(context.Set<Customer>().FromSqlRaw(sql, CreateDbParameter("city", "London"))));

            for (var i = 0; i < 2; i++)
            {
                using var context = CreateContext();
                Assert.Equal(SeattleAndLondonCustomerCount, query(context).ToList().Count);
            }
        }
    }

    private IQueryable<Customer> FromSqlCity(NorthwindContext context, string cityReference, DbParameter parameter)
        => context.Set<Customer>().FromSqlRaw(
            NormalizeDelimitersInRawString("SELECT * FROM [Customers] WHERE [City] = " + cityReference),
            parameter);

    private static async Task AssertDuplicateParameterNameThrows(IQueryable<Customer> query, string parameterName, bool async)
    {
        var exception = async
            ? await Assert.ThrowsAsync<InvalidOperationException>(() => query.ToListAsync())
            : Assert.Throws<InvalidOperationException>(() => query.ToList());

        Assert.Equal(RelationalStrings.FromSqlDuplicateParameterName(parameterName), exception.Message);
    }

    // Northwind has 1 customer in Seattle and 6 in London. A constant is used rather than a query to keep the logged SQL minimal.
    private const int SeattleAndLondonCustomerCount = 7;

    private static async Task AssertSeattleAndLondon(IQueryable<Customer> query, bool async)
    {
        var actual = async
            ? await query.ToListAsync()
            : query.ToList();

        Assert.Equal(SeattleAndLondonCustomerCount, actual.Count);
    }

    private static async Task AssertLondon(IQueryable<Customer> query, bool async)
    {
        var actual = async
            ? await query.ToListAsync()
            : query.ToList();

        Assert.Equal(6, actual.Count);
        Assert.All(actual, c => Assert.Equal("London", c.City));
    }

    // The GroupBy followed by a non-reducing Select causes the base FromSql to get duplicated in the SQL, and so the same DbParameter
    // to get referenced from multiple FromSqlExpressions. Ensure we only process the DbParameter once. See #37409.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task FromSql_GroupBy_non_reducing_Select(bool async)
    {
        using var context = CreateContext();

        var dbParameter = CreateDbParameter("city", "Seattle");

        await AssertQuery(
            async,
            ss => ((DbSet<Customer>)ss.Set<Customer>())
                .FromSqlRaw(
                    NormalizeDelimitersInRawString("SELECT * FROM [Customers] WHERE [City] = {0}"),
                    dbParameter)
                .GroupBy(c => c.CustomerID)
                .Select(g => g.FirstOrDefault()),
            ss => ss.Set<Customer>()
                .Where(c => c.City == "Seattle")
                .GroupBy(c => c.CustomerID)
                .Select(g => g.FirstOrDefault()));
    }

    protected string NormalizeDelimitersInRawString(string sql)
        => Fixture.TestStore.NormalizeDelimitersInRawString(sql);

    protected FormattableString NormalizeDelimitersInInterpolatedString(FormattableString sql)
        => Fixture.TestStore.NormalizeDelimitersInInterpolatedString(sql);

    protected abstract DbParameter CreateDbParameter(string name, object value);

    protected NorthwindContext CreateContext()
        => Fixture.CreateContext();
}
