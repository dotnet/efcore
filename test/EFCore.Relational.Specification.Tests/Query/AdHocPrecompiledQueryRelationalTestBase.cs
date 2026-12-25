// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore.Internal;
using Microsoft.EntityFrameworkCore.Query.Internal;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using static Microsoft.EntityFrameworkCore.TestUtilities.PrecompiledQueryTestHelpers;

namespace Microsoft.EntityFrameworkCore.Query;

[Collection("PrecompiledQuery")]
public abstract class AdHocPrecompiledQueryRelationalTestBase : NonSharedModelTestBase, IClassFixture<NonSharedFixture>
{
    public AdHocPrecompiledQueryRelationalTestBase(NonSharedFixture fixture, ITestOutputHelper testOutputHelper)
        : base(fixture)
        => TestOutputHelper = testOutputHelper;

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Query_filter_parameter_name_collision(bool async)
    {
        var factory = await InitializeNonSharedTest<PrecompiledQueryFilterContext>(
            seed: context =>
            {
                context.AddRange(
                    new PrecompiledQueryFilterContext.Item { Id = 1, Tenant = 1 },
                    new PrecompiledQueryFilterContext.Item { Id = 2, Tenant = 2 });
                return context.SaveChangesAsync();
            });
        ClearLog();

        await Test(
            $$"""
await using var context = new AdHocPrecompiledQueryRelationalTestBase.PrecompiledQueryFilterContext(dbContextOptions);
foreach (var tenant in new[] { 1, 2 })
{
    context.Tenant = tenant;
    var ef_filter__Tenant = 3 - tenant;
    var id = {{(async ? "await " : "")}}context.Items.Where(e => e.Tenant != ef_filter__Tenant)
        .Select(e => e.Id).{{(async ? "SingleAsync" : "Single")}}();
    Assert.Equal(tenant, id);
}
""",
            typeof(PrecompiledQueryFilterContext),
            factory.GetOptions());
    }

    public class PrecompiledQueryFilterContext(DbContextOptions options) : DbContext(options)
    {
        public int Tenant { get; set; }
        public DbSet<Item> Items => Set<Item>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Item>().Property(e => e.Id).ValueGeneratedNever();
            modelBuilder.Entity<Item>().HasQueryFilter(e => e.Tenant == Tenant);
        }

        public class Item
        {
            public int Id { get; set; }
            public int Tenant { get; set; }
        }
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Model_JSON_reader_is_not_used_for_native_collection_transport(bool async)
    {
        var timestamp = new DateTime(2026, 1, 1, 0, 0, 0, 123, DateTimeKind.Utc);
        var factory = await InitializeNonSharedTest<PrecompiledJsonReaderContext>(
            seed: context =>
            {
                context.Add(
                    new PrecompiledJsonReaderContext.Item
                    {
                        Id = 1,
                        NativeTimestamp = timestamp,
                        Data = new PrecompiledJsonReaderContext.JsonData { Timestamp = timestamp }
                    });
                return context.SaveChangesAsync();
            });
        ClearLog();

        await Test(
            $$"""
await using var context = new AdHocPrecompiledQueryRelationalTestBase.PrecompiledJsonReaderContext(dbContextOptions);
DateTime[] dates = [new DateTime(2026, 1, 1, 0, 0, 0, 123, DateTimeKind.Utc)];
var id = {{(async ? "await " : "")}}context.Items.Where(e => EF.Parameter(dates).Contains(e.NativeTimestamp))
    .Select(e => e.Id).{{(async ? "SingleAsync" : "Single")}}();
Assert.Equal(1, id);
""",
            typeof(PrecompiledJsonReaderContext),
            factory.GetOptions());
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Captured_JSON_setters_use_model_reader(bool async)
    {
        var factory = await InitializeNonSharedTest<PrecompiledJsonReaderContext>(
            seed: context =>
            {
                context.Add(
                    new PrecompiledJsonReaderContext.Item
                    {
                        Id = 1,
                        Data = new PrecompiledJsonReaderContext.JsonData { Timestamp = new DateTime(2025, 1, 1) }
                    });
                return context.SaveChangesAsync();
            });
        ClearLog();

        await Test(
            $$"""
await using var context = new AdHocPrecompiledQueryRelationalTestBase.PrecompiledJsonReaderContext(dbContextOptions);
var number = 43;
var convertedNumber = 7L;
var text = "a'b";
var timestamp = new DateTime(2026, 1, 1, 0, 0, 0, 123, DateTimeKind.Utc);
var count = {{(async ? "await " : "")}}context.Items.{{(async ? "ExecuteUpdateAsync" : "ExecuteUpdate")}}(
    setters => setters.SetProperty(e => e.Data.Number, _ => number)
        .SetProperty(e => e.Data.ConvertedNumber, _ => convertedNumber)
        .SetProperty(e => e.Data.Text, _ => text)
        .SetProperty(e => e.Data.Timestamp, _ => timestamp));
Assert.Equal(1, count);
var item = {{(async ? "await " : "")}}context.Items.Where(e => e.Data.Timestamp == timestamp)
    .{{(async ? "SingleAsync" : "Single")}}();
Assert.Equal(43, item.Data.Number);
Assert.Equal(7L, item.Data.ConvertedNumber);
Assert.Equal(text, item.Data.Text);
Assert.Equal(timestamp, item.Data.Timestamp);
""",
            typeof(PrecompiledJsonReaderContext),
            factory.GetOptions());
    }

    public class PrecompiledJsonReaderContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Item> Items => Set<Item>();

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            configurationBuilder.DefaultTypeMapping<DateTime>()
                .HasJsonValueReaderWriter<OwnedEntityQueryRelationalTestBase.LegacyDateTimeJsonReaderWriter>();
            configurationBuilder.Properties<long>().HaveConversion<ScalingLongConverter>();
            configurationBuilder.DefaultTypeMapping<long>().HasConversion<ScalingLongConverter>();
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Item>().Property(e => e.Id).ValueGeneratedNever();
            modelBuilder.Entity<Item>().ComplexProperty(e => e.Data).ToJson();
        }

        public class Item
        {
            public int Id { get; set; }
            public DateTime NativeTimestamp { get; set; }
            public JsonData Data { get; set; } = null!;
        }

        public class JsonData
        {
            public int Number { get; set; }
            public long ConvertedNumber { get; set; }
            public string Text { get; set; } = "";
            public DateTime Timestamp { get; set; }
        }

        public sealed class ScalingLongConverter() : ValueConverter<long, long>(value => value * 10, value => value / 10);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task JSON_complex_collection_set_to_captured_value_and_contains_captured_element(bool async)
    {
        var factory = await InitializeNonSharedTest<JsonNestedStructContext>(seed: JsonNestedStructContext.SeedAsync);
        ClearLog();

        await Test(
            $$"""
await using var context = new AdHocPrecompiledQueryRelationalTestBase.JsonNestedStructContext(dbContextOptions);
var items = new List<AdHocPrecompiledQueryRelationalTestBase.JsonNestedStructContext.Item>
{
    new() { Number = 1, Details = new AdHocPrecompiledQueryRelationalTestBase.JsonNestedStructContext.Details { City = "Calliaqua" } },
    new() { Number = 3 }
};
var count = {{(async ? "await " : "")}}context.Roots.Where(r => r.Id == 3)
    .{{(async ? "ExecuteUpdateAsync" : "ExecuteUpdate")}}(setters => setters.SetProperty(r => r.Items, items));
Assert.Equal(1, count);

var item = new AdHocPrecompiledQueryRelationalTestBase.JsonNestedStructContext.Item { Number = 1 };
foreach (var id in new[] { 1, 2, 3 })
{
    item.Details = id switch
    {
        1 => new AdHocPrecompiledQueryRelationalTestBase.JsonNestedStructContext.Details { City = "Kingstown" },
        3 => items[0].Details,
        _ => null
    };
    var actual = {{(async ? "await " : "")}}context.Roots.Where(r => r.Items.Contains(item))
        .Select(r => r.Id).{{(async ? "SingleAsync" : "Single")}}();
    Assert.Equal(id, actual);
}
""",
            typeof(JsonNestedStructContext),
            factory.GetOptions());
    }

    public class JsonNestedStructContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Root> Roots => Set<Root>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Root>(b =>
            {
                b.Property(r => r.Id).ValueGeneratedNever();
                b.ComplexCollection(
                    r => r.Items, i =>
                    {
                        i.ToJson();
                        i.ComplexProperty(x => x.Details);
                    });
            });

        public static Task SeedAsync(JsonNestedStructContext context)
        {
            context.AddRange(
                new Root { Id = 1, Items = [new Item { Number = 1, Details = new Details { City = "Kingstown" } }] },
                new Root { Id = 2, Items = [new Item { Number = 1 }] },
                new Root { Id = 3, Items = [] });
            return context.SaveChangesAsync();
        }

        public class Root
        {
            public int Id { get; set; }
            public List<Item> Items { get; set; } = null!;
        }

        public class Item
        {
            public int Number { get; set; }
            public Details? Details { get; set; }
        }

        public struct Details
        {
            public string City { get; set; }
        }
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task JSON_complex_property_compared_and_set_to_captured_value(bool async)
    {
        var factory = await InitializeNonSharedTest<JsonComplexParameterContext>(seed: JsonComplexParameterContext.SeedAsync);
        ClearLog();

        await Test(
            $$"""
await using var context = new AdHocPrecompiledQueryRelationalTestBase.JsonComplexParameterContext(dbContextOptions);
var details = new AdHocPrecompiledQueryRelationalTestBase.JsonComplexParameterContext.BillingDetails
{
    Street = "1 Bay Street",
    City = "Kingstown"
};
var id = {{(async ? "await " : "")}}context.Customers.Where(c => c.Billing == details)
    .Select(c => c.Id).{{(async ? "SingleAsync" : "Single")}}();
Assert.Equal(1, id);
var count = {{(async ? "await " : "")}}context.Customers.Where(c => c.Id == 2)
    .{{(async ? "ExecuteUpdateAsync" : "ExecuteUpdate")}}(setters => setters.SetProperty(c => c.Billing, details));
Assert.Equal(1, count);
var customer = {{(async ? "await " : "")}}context.Customers.Where(c => c.Id == 2).{{(async ? "SingleAsync" : "Single")}}();
Assert.Equal("1 Bay Street", customer.Billing.Street);
Assert.Equal("Kingstown", customer.Billing.City);
""",
            typeof(JsonComplexParameterContext),
            factory.GetOptions());
    }

    public class JsonComplexParameterContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Customer> Customers => Set<Customer>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Customer>().Property(c => c.Id).ValueGeneratedNever();
            modelBuilder.Entity<Customer>().ComplexProperty(c => c.Billing, b => b.ToJson());
        }

        public static Task SeedAsync(JsonComplexParameterContext context)
        {
            context.AddRange(
                new Customer { Id = 1, Billing = new BillingDetails { Street = "1 Bay Street", City = "Kingstown" } },
                new Customer { Id = 2, Billing = new BillingDetails { Street = "2 Main Road", City = "Calliaqua" } });
            return context.SaveChangesAsync();
        }

        public class Customer
        {
            public int Id { get; set; }
            public BillingDetails Billing { get; set; } = null!;
        }

        public class BillingDetails
        {
            public string Street { get; set; } = "";
            public string City { get; set; } = "";
        }
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task ExecuteUpdate_table_split_complex_property_to_captured_value(bool async)
    {
        var factory = await InitializeNonSharedTest<TableSplitComplexContext>(
            seed: context =>
            {
                context.AddRange(
                    new TableSplitComplexContext.Customer
                    {
                        Id = 1,
                        Billing = new TableSplitComplexContext.BillingDetails
                        {
                            Recipient = "First",
                            Address = new TableSplitComplexContext.BillingAddress
                            {
                                Street = "1 Bay Street",
                                City = "Sydney",
                                District = new TableSplitComplexContext.BillingRegion { State = "Central" },
                                Region = new TableSplitComplexContext.BillingRegion { State = "NSW" }
                            }
                        }
                    },
                    new TableSplitComplexContext.Customer
                    {
                        Id = 2,
                        Billing = new TableSplitComplexContext.BillingDetails
                        {
                            Recipient = "Second",
                            Address = new TableSplitComplexContext.BillingAddress
                            {
                                Street = "2 Bay Street",
                                City = "Sydney",
                                District = new TableSplitComplexContext.BillingRegion { State = "Central" },
                                Region = new TableSplitComplexContext.BillingRegion { State = "NSW" }
                            }
                        }
                    });
                return context.SaveChangesAsync();
            });
        ClearLog();

        await Test(
            $$"""
await using var context = new AdHocPrecompiledQueryRelationalTestBase.TableSplitComplexContext(dbContextOptions);
var details = new AdHocPrecompiledQueryRelationalTestBase.TableSplitComplexContext.BillingDetails
{
    Recipient = "Updated",
    Address = new AdHocPrecompiledQueryRelationalTestBase.TableSplitComplexContext.BillingAddress
    {
        Street = "3 Main Road",
        City = "Perth",
        District = new AdHocPrecompiledQueryRelationalTestBase.TableSplitComplexContext.BillingRegion { State = "West" },
        Region = new AdHocPrecompiledQueryRelationalTestBase.TableSplitComplexContext.BillingRegion { State = "WA" }
    }
};
var count = {{(async ? "await " : "")}}context.Customers.Where(c => c.Id == 2).{{(async ? "ExecuteUpdateAsync" : "ExecuteUpdate")}}(
    s => s.SetProperty(c => c.Billing, details));
Assert.Equal(1, count);
var customers = {{(async ? "await " : "")}}context.Customers.OrderBy(c => c.Id).{{(async ? "ToListAsync" : "ToList")}}();
Assert.Collection(
    customers,
    c =>
    {
        Assert.Equal("First", c.Billing.Recipient);
        Assert.Equal("1 Bay Street", c.Billing.Address.Street);
        Assert.Equal("Sydney", c.Billing.Address.City);
        Assert.Equal("Central", c.Billing.Address.District.State);
        Assert.Equal("NSW", c.Billing.Address.Region.State);
    },
    c =>
    {
        Assert.Equal("Updated", c.Billing.Recipient);
        Assert.Equal("3 Main Road", c.Billing.Address.Street);
        Assert.Equal("Perth", c.Billing.Address.City);
        Assert.Equal("West", c.Billing.Address.District.State);
        Assert.Equal("WA", c.Billing.Address.Region.State);
    });
""",
            typeof(TableSplitComplexContext),
            factory.GetOptions());
    }

    public class TableSplitComplexContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Customer> Customers => Set<Customer>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Customer>().Property(e => e.Id).ValueGeneratedNever();
            var address = modelBuilder.Entity<Customer>().ComplexProperty(c => c.Billing).ComplexProperty(d => d.Address);
            address.ComplexProperty(r => r.District);
            address.ComplexProperty(r => r.Region);
        }

        public class Customer
        {
            public int Id { get; set; }
            public BillingDetails Billing { get; set; } = null!;
        }

        public class BillingDetails
        {
            public string Recipient { get; set; } = "";
            public BillingAddress Address { get; set; } = null!;
        }

        public class BillingAddress
        {
            public string Street { get; set; } = "";
            public string City { get; set; } = "";
            public BillingRegion District { get; set; } = null!;
            public BillingRegion Region { get; set; } = null!;
        }

        public class BillingRegion
        {
            public string State { get; set; } = "";
        }
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task JSON_complex_properties_with_different_json_property_names_compared_and_set_to_same_captured_value(bool async)
    {
        var factory = await InitializeNonSharedTest<JsonPropertyNamesContext>(seed: JsonPropertyNamesContext.SeedAsync);
        ClearLog();

        await Test(
            $$"""
await using var context = new AdHocPrecompiledQueryRelationalTestBase.JsonPropertyNamesContext(dbContextOptions);
var details = new AdHocPrecompiledQueryRelationalTestBase.JsonPropertyNamesContext.Details { City = "Kingstown" };
var id = {{(async ? "await " : "")}}context.Customers.Where(c => c.Billing == details && c.Shipping == details)
    .Select(c => c.Id).{{(async ? "SingleAsync" : "Single")}}();
Assert.Equal(1, id);
var count = {{(async ? "await " : "")}}context.Customers.Where(c => c.Id == 2).{{(async ? "ExecuteUpdateAsync" : "ExecuteUpdate")}}(
    s => s.SetProperty(c => c.Billing, details).SetProperty(c => c.Shipping, details));
Assert.Equal(1, count);
var customer = {{(async ? "await " : "")}}context.Customers.Where(c => c.Id == 2).{{(async ? "SingleAsync" : "Single")}}();
Assert.Equal("Kingstown", customer.Billing.City);
Assert.Equal("Kingstown", customer.Shipping.City);
""",
            typeof(JsonPropertyNamesContext),
            factory.GetOptions());
    }

    public class JsonPropertyNamesContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Customer> Customers => Set<Customer>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Customer>(b =>
            {
                b.Property(c => c.Id).ValueGeneratedNever();
                b.ComplexProperty(
                    c => c.Billing, d =>
                    {
                        d.ToJson();
                        d.Property(x => x.City).HasJsonPropertyName("billingCity");
                    });
                b.ComplexProperty(
                    c => c.Shipping, d =>
                    {
                        d.ToJson();
                        d.Property(x => x.City).HasJsonPropertyName("shippingCity");
                    });
            });

        public static Task SeedAsync(JsonPropertyNamesContext context)
        {
            context.AddRange(
                new Customer { Id = 1, Billing = new Details { City = "Kingstown" }, Shipping = new Details { City = "Kingstown" } },
                new Customer { Id = 2, Billing = new Details { City = "Kingstown" }, Shipping = new Details { City = "Calliaqua" } });
            return context.SaveChangesAsync();
        }

        public class Customer
        {
            public int Id { get; set; }
            public Details Billing { get; set; } = null!;
            public Details Shipping { get; set; } = null!;
        }

        public class Details
        {
            public string City { get; set; } = "";
        }
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task ExecuteUpdate_table_split_complex_property_with_flattened_name_collision_to_captured_value(bool async)
    {
        var factory = await InitializeNonSharedTest<FlattenedNameCollisionContext>(seed: FlattenedNameCollisionContext.SeedAsync);
        ClearLog();

        await Test(
            $$"""
await using var context = new AdHocPrecompiledQueryRelationalTestBase.FlattenedNameCollisionContext(dbContextOptions);
var details = new AdHocPrecompiledQueryRelationalTestBase.FlattenedNameCollisionContext.Details
{
    Address_Region_Name = "Charlotte",
    Address = new AdHocPrecompiledQueryRelationalTestBase.FlattenedNameCollisionContext.Address
    {
        City = "Calliaqua",
        Region = new AdHocPrecompiledQueryRelationalTestBase.FlattenedNameCollisionContext.Region { Name = "Saint George" }
    }
};
var count = {{(async ? "await " : "")}}context.Customers.{{(async ? "ExecuteUpdateAsync" : "ExecuteUpdate")}}(
    s => s.SetProperty(c => c.Billing, details));
Assert.Equal(1, count);
var customer = {{(async ? "await " : "")}}context.Customers.{{(async ? "SingleAsync" : "Single")}}();
Assert.Equal("Charlotte", customer.Billing.Address_Region_Name);
Assert.Equal("Calliaqua", customer.Billing.Address.City);
Assert.Equal("Saint George", customer.Billing.Address.Region.Name);
""",
            typeof(FlattenedNameCollisionContext),
            factory.GetOptions());
    }

    public class FlattenedNameCollisionContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Customer> Customers => Set<Customer>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Customer>(b =>
            {
                b.Property(c => c.Id).ValueGeneratedNever();
                b.ComplexProperty(
                    c => c.Billing, d =>
                    {
                        // Billing.Address_Region_Name and Billing.Address.Region.Name would otherwise both map to Billing_Address_Region_Name
                        d.Property(x => x.Address_Region_Name).HasColumnName("ReportedRegion");
                        d.ComplexProperty(x => x.Address).ComplexProperty(a => a.Region)
                            .Property(r => r.Name).HasColumnName("ActualRegion");
                    });
            });

        public static Task SeedAsync(FlattenedNameCollisionContext context)
        {
            context.Add(
                new Customer
                {
                    Id = 1,
                    Billing = new Details
                    {
                        Address_Region_Name = "Grenadines",
                        Address = new Address { City = "Kingstown", Region = new Region { Name = "Grenadines" } }
                    }
                });
            return context.SaveChangesAsync();
        }

        public class Customer
        {
            public int Id { get; set; }
            public Details Billing { get; set; } = null!;
        }

        public class Details
        {
            public string Address_Region_Name { get; set; } = "";
            public Address Address { get; set; } = null!;
        }

        public class Address
        {
            public string City { get; set; } = "";
            public Region Region { get; set; } = null!;
        }

        public class Region
        {
            public string Name { get; set; } = "";
        }
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, false, true)]
    [InlineData(false, true, false)]
    [InlineData(false, true, true)]
    [InlineData(true, false, false)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(true, true, true)]
    public virtual async Task ThenInclude(bool collection, bool multiple, bool async)
    {
        var contextFactory = await InitializeNonSharedTest<IncludeContext>();
        await using (var context = contextFactory.CreateDbContext())
        {
            context.Nodes.Add(
                new IncludeNode
                {
                    Name = "Root",
                    Reference = new IncludeNode
                    {
                        Name = "Reference",
                        Reference = new IncludeNode { Name = "Leaf", Reference = new IncludeNode { Name = "End" } }
                    },
                    Children =
                    [
                        new IncludeNode
                        {
                            Name = "Collection",
                            Reference = new IncludeNode { Name = "Leaf", Reference = new IncludeNode { Name = "End" } }
                        }
                    ]
                });
            await context.SaveChangesAsync();
        }

        ClearLog();

        await Test(
            $$"""
await using var context = new AdHocPrecompiledQueryRelationalTestBase.IncludeContext(dbContextOptions);
var root = {{(async ? "await " : "")}}context.Nodes
    .Include(e => e.{{(collection ? "Children" : "Reference")}})
    .ThenInclude(e => e.Reference)
    {{(multiple ? ".ThenInclude(e => e.Reference)" : "")}}
    .AsNoTracking()
    .{{(async ? "FirstOrDefaultAsync" : "FirstOrDefault")}}(e => e.Name == "Root");

Assert.NotNull(root);
var included = {{(collection ? "Assert.Single(root.Children)" : "root.Reference")}};
Assert.NotNull(included);
Assert.Equal("{{(collection ? "Collection" : "Reference")}}", included.Name);
Assert.NotNull(included.Reference);
Assert.Equal("Leaf", included.Reference.Name);
{{(multiple ? """Assert.Equal("End", included.Reference.Reference!.Name);""" : "")}}
Assert.Empty(context.ChangeTracker.Entries());
""",
            typeof(IncludeContext),
            contextFactory.GetOptions());
    }

    public class IncludeContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<IncludeNode> Nodes { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<IncludeNode>().HasOne(e => e.Reference).WithMany().HasForeignKey("ReferenceId");
            modelBuilder.Entity<IncludeNode>().HasMany(e => e.Children).WithOne().HasForeignKey("ParentId");
        }
    }

    public class IncludeNode
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public IncludeNode? Reference { get; set; }
        public List<IncludeNode> Children { get; set; } = [];
    }

    [Theory, InlineData(false), InlineData(true)]
    public virtual async Task Buffered_query_with_shared_and_fallback_getters(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<BufferedPrecompiledContext>(
            addServices: services => services.AddScoped<IExecutionStrategyFactory, AdHocMiscellaneousQueryRelationalTestBase.BufferingStrategyFactory>(),
            seed: async context =>
            {
                context.Rows.AddRange(
                    new AdHocMiscellaneousQueryRelationalTestBase.BufferedRow
                    {
                        Id = 1, Name = "one", Status = AdHocMiscellaneousQueryRelationalTestBase.BufferedStatus.First
                    },
                    new AdHocMiscellaneousQueryRelationalTestBase.BufferedRow
                    {
                        Id = 2, Name = "two", Number = 42, Status = AdHocMiscellaneousQueryRelationalTestBase.BufferedStatus.Second
                    });
                await context.SaveChangesAsync();
            });

        ClearLog();

        await Test(
            $$"""
await using var context = new AdHocPrecompiledQueryRelationalTestBase.BufferedPrecompiledContext(dbContextOptions);
var rows = {{(async ? "await " : "")}}context.Rows.OrderBy(e => e.Id)
    .Select(e => new { e.Id, e.Name, e.Number, e.Status }).{{(async ? "ToListAsync" : "ToList")}}();
Assert.Equal(2, rows.Count);
Assert.Equal("one", rows[0].Name);
Assert.Null(rows[0].Number);
Assert.Equal(42, rows[1].Number);
Assert.Equal(AdHocMiscellaneousQueryRelationalTestBase.BufferedStatus.Second, rows[1].Status);
""",
            typeof(BufferedPrecompiledContext),
            contextFactory.GetOptions(),
            interceptorCodeAsserter: code =>
            {
                Assert.Contains(".CreateBuffered(", code);
                Assert.Contains("GetValue", code);
            });
    }

    public class BufferedPrecompiledContext(DbContextOptions options) : AdHocMiscellaneousQueryRelationalTestBase.BufferedContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<AdHocMiscellaneousQueryRelationalTestBase.BufferedRow>().Property(e => e.Name)
                .Metadata.SetTypeMapping(new FallbackStringTypeMapping());
        }
    }

    public class FallbackStringTypeMapping() : StringTypeMapping("varchar(100)", System.Data.DbType.AnsiString)
    {
        public override System.Reflection.MethodInfo GetDataReaderMethod()
            => typeof(System.Data.Common.DbDataReader).GetMethod(nameof(System.Data.Common.DbDataReader.GetValue))!;
    }

    [Fact]
    public virtual async Task Coalesce_nullable_long_in_anonymous_projection()
    {
        var contextFactory = await InitializeNonSharedTest<NullableLongContext>(seed: async context =>
        {
            context.Records.AddRange(
                new NullableLongRecord { SizeBytes = null },
                new NullableLongRecord { SizeBytes = 8L });
            await context.SaveChangesAsync();
        });

        await Test(
            """
await using var context = new AdHocPrecompiledQueryRelationalTestBase.NullableLongContext(dbContextOptions);

var rows = await context.Records.OrderBy(r => r.Id).Select(r => new { SizeBytes = r.SizeBytes ?? 0L }).ToListAsync();
Assert.Equal(new long[] { 0L, 8L }, rows.Select(r => r.SizeBytes));
""",
            typeof(NullableLongContext),
            contextFactory.GetOptions());
    }

    public class NullableLongContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<NullableLongRecord> Records { get; set; } = null!;
    }

    public class NullableLongRecord
    {
        public int Id { get; set; }
        public long? SizeBytes { get; set; }
    }

    [Fact]
    public virtual async Task Decimal_projection_with_implicitly_converted_zero()
    {
        var contextFactory = await InitializeNonSharedTest<DecimalContext>();

        await Test(
            """
await using var context = new AdHocPrecompiledQueryRelationalTestBase.DecimalContext(dbContextOptions);
var id = 1;
var amount = 2m;

// Generate and compile the query without executing it.
Func<Task<decimal>> query = () => context.Groups.Where(group => group.Id == id)
    .Select(group => group.Balance + (amount > 0 ? amount : 0))
    .SingleAsync();
""",
            typeof(DecimalContext),
            contextFactory.GetOptions(),
            interceptorCodeAsserter: code => Assert.Contains("InterceptsLocation", code));
    }

    public class DecimalContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<DecimalGroup> Groups { get; set; } = null!;
    }

    public class DecimalGroup
    {
        public int Id { get; set; }

        [Precision(18, 2)]
        public decimal Balance { get; set; }
    }

    [Fact]
    public virtual async Task Implicit_conversions_in_binary_and_conditional_expressions()
    {
        var contextFactory = await InitializeNonSharedTest<ImplicitConversionContext>(seed: context => context.SeedAsync());

        await Test(
            """
await using var context = new AdHocPrecompiledQueryRelationalTestBase.ImplicitConversionContext(dbContextOptions);
var taskType = "generation";
var since = new DateTime(2026, 1, 1);
var metrics = await context.Tasks
    .AsNoTracking()
    .Where(task => task.Type == taskType && task.CreatedAt >= since)
    .GroupBy(task => task.State)
    .OrderBy(group => group.Key)
    .Select(group => new AdHocPrecompiledQueryRelationalTestBase.ImplicitConversionContext.Metric(
        group.Key,
        group.Count(),
        group.Where(task => task.CompletedAt.HasValue).Any()
            ? group.Where(task => task.CompletedAt.HasValue).Average(task => task.Id)
            : null))
    .ToListAsync();

Assert.Equal(
    new[]
    {
        new AdHocPrecompiledQueryRelationalTestBase.ImplicitConversionContext.Metric(0, 2, 2.0),
        new AdHocPrecompiledQueryRelationalTestBase.ImplicitConversionContext.Metric(1, 1, null)
    },
    metrics);
""",
            typeof(ImplicitConversionContext),
            contextFactory.GetOptions());
    }

    public class ImplicitConversionContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<GenerationTask> Tasks { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<GenerationTask>().Property(task => task.Id).ValueGeneratedNever();
            modelBuilder.Entity<GenerationTask>().Property(task => task.Type)
                .HasConversion(type => (string)type, value => new TaskType(value));
        }

        public Task SeedAsync()
        {
            var createdAt = new DateTime(2026, 1, 1);
            AddRange(
                new GenerationTask { Id = 1, Type = new TaskType("generation"), CreatedAt = createdAt, CompletedAt = createdAt },
                new GenerationTask { Id = 3, Type = new TaskType("generation"), CreatedAt = createdAt, CompletedAt = createdAt },
                new GenerationTask { Id = 2, Type = new TaskType("generation"), State = 1, CreatedAt = createdAt },
                new GenerationTask { Id = 4, Type = new TaskType("other"), CreatedAt = createdAt },
                new GenerationTask { Id = 5, Type = new TaskType("generation"), CreatedAt = createdAt.AddDays(-1) });

            return SaveChangesAsync();
        }

        public class GenerationTask
        {
            public int Id { get; set; }
            public TaskType Type { get; set; } = null!;
            public int State { get; set; }
            public DateTime CreatedAt { get; set; }
            public DateTime? CompletedAt { get; set; }
        }

        public class TaskType(string value)
        {
            private readonly string _value = value;

            public static implicit operator string(TaskType type)
                => type._value;
        }

        public sealed record Metric(int State, int Count, double? Average);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public virtual async Task ExecuteUpdate_with_value_type_setters(bool async, bool useLambda)
    {
        var contextFactory = await InitializeNonSharedTest<UpdateContext>();

        await Test(
            $$"""
await using var context = new AdHocPrecompiledQueryRelationalTestBase.UpdateContext(dbContextOptions);
var now = new DateTime(2026, 1, 1);
context.Keys.Add(new AdHocPrecompiledQueryRelationalTestBase.UpdateKey
{
    IsEnabled = true,
    ExpiresAt = now.AddDays(-1)
});
await context.SaveChangesAsync();
context.ChangeTracker.Clear();

var rowsAffected = {{(async ? "await" : "")}} context.Keys.{{(async ? "ExecuteUpdateAsync" : "ExecuteUpdate")}}(
    setters => setters.SetProperty(k => k.IsEnabled, {{(useLambda ? "k => false" : "false")}}));
Assert.Equal(1, rowsAffected);
Assert.False((await context.Keys.AsNoTracking().SingleAsync()).IsEnabled);

rowsAffected = {{(async ? "await" : "")}} context.Keys.Where(k => k.ExpiresAt != null && k.ExpiresAt < now)
    .{{(async ? "ExecuteUpdateAsync" : "ExecuteUpdate")}}(
        setters => setters.SetProperty(k => k.UpdatedAt, {{(useLambda ? "k => now" : "now")}}));
Assert.Equal(1, rowsAffected);
Assert.Equal(now, (await context.Keys.AsNoTracking().SingleAsync()).UpdatedAt);

now = now.AddDays(1);
rowsAffected = {{(async ? "await" : "")}} context.Keys.Where(k => !k.IsEnabled && k.ExpiresAt != null && k.ExpiresAt < now)
    .{{(async ? "ExecuteUpdateAsync" : "ExecuteUpdate")}}(
        setters => setters.SetProperty(k => k.IsEnabled, {{(useLambda ? "k => true" : "true")}})
            .SetProperty(k => k.UpdatedAt, {{(useLambda ? "k => now" : "now")}}));
Assert.Equal(1, rowsAffected);
var key = await context.Keys.AsNoTracking().SingleAsync();
Assert.True(key.IsEnabled);
Assert.Equal(now, key.UpdatedAt);
""",
            typeof(UpdateContext),
            contextFactory.GetOptions());
    }

    public class UpdateContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<UpdateKey> Keys { get; set; } = null!;
    }

    public class UpdateKey
    {
        public int Id { get; set; }
        public bool IsEnabled { get; set; }
        public DateTime? ExpiresAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    [Fact]
    public virtual async Task Index_no_evaluatability()
    {
        var contextFactory = await InitializeNonSharedTest<JsonContext>();
        var options = contextFactory.GetOptions();

        await Test(
            """
await using var context = new AdHocPrecompiledQueryRelationalTestBase.JsonContext(dbContextOptions);
await context.Database.BeginTransactionAsync();

var blogs = context.JsonEntities.Where(b => b.IntList[b.Id] == 2).ToList();
""",
            typeof(JsonContext),
            options);
    }

    [Fact]
    public virtual async Task Index_with_captured_variable()
    {
        var contextFactory = await InitializeNonSharedTest<JsonContext>();
        var options = contextFactory.GetOptions();

        await Test(
            """
await using var context = new AdHocPrecompiledQueryRelationalTestBase.JsonContext(dbContextOptions);
await context.Database.BeginTransactionAsync();

var id = 1;
var blogs = context.JsonEntities.Where(b => b.IntList[id] == 2).ToList();
""",
            typeof(JsonContext),
            options);
    }

    [Fact]
    public virtual async Task JsonScalar()
    {
        var contextFactory = await InitializeNonSharedTest<JsonContext>();
        var options = contextFactory.GetOptions();

        await Test(
            """
await using var context = new AdHocPrecompiledQueryRelationalTestBase.JsonContext(dbContextOptions);
await context.Database.BeginTransactionAsync();

_ = context.JsonEntities.Where(b => b.JsonThing.StringProperty == "foo").ToList();
""",
            typeof(JsonContext),
            options);
    }

    public class JsonContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<JsonEntity> JsonEntities { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<JsonEntity>().OwnsOne(j => j.JsonThing, n => n.ToJson());
    }

    public class JsonEntity
    {
        public int Id { get; set; }
        public List<int> IntList { get; set; } = null!;
        public JsonThing JsonThing { get; set; } = null!;
    }

    public class JsonThing
    {
        public string StringProperty { get; set; } = null!;
    }

    [Fact]
    public virtual async Task Complex_properties_on_owned_types()
    {
        var contextFactory = await InitializeNonSharedTest<OwnedComplexContext>(seed: OwnedComplexContext.SeedAsync);
        var options = contextFactory.GetOptions();

        await Test(
            """
await using var context = new AdHocPrecompiledQueryRelationalTestBase.OwnedComplexContext(dbContextOptions);

var owners = await context.Owners.Where(o => o.Owned.Address.City == "Sydney").ToListAsync();
var owner = Assert.Single(owners);
Assert.Equal("AU", owner.Owned.Address.Country.Code);
Assert.Equal("Melbourne", owner.Owned.JsonAddress.City);
Assert.Equal(["Perth"], owner.OwnedCollection.Select(o => o.Address.City));
Assert.Equal("Hobart", owner.JsonOwned.Address.City);
""",
            typeof(OwnedComplexContext),
            options);
    }

    [Fact]
    public virtual async Task Complex_properties_on_owned_types_projected()
    {
        var contextFactory = await InitializeNonSharedTest<OwnedComplexContext>(seed: OwnedComplexContext.SeedAsync);
        var options = contextFactory.GetOptions();

        await Test(
            """
await using var context = new AdHocPrecompiledQueryRelationalTestBase.OwnedComplexContext(dbContextOptions);

var addresses = await context.Owners
    .Select(o => new { o.Owned.Address, o.Owned.JsonAddress, JsonOwnedCity = o.JsonOwned.Address.City })
    .ToListAsync();
var address = Assert.Single(addresses);
Assert.Equal("Sydney", address.Address.City);
Assert.Equal("AU", address.Address.Country.Code);
Assert.Equal("Melbourne", address.JsonAddress.City);
Assert.Equal("Hobart", address.JsonOwnedCity);
""",
            typeof(OwnedComplexContext),
            options);
    }

    public class OwnedComplexContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<OwnedComplexOwner> Owners { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<OwnedComplexOwner>(b =>
            {
                b.Property(o => o.Id).ValueGeneratedNever();
                b.OwnsOne(
                    o => o.Owned, ob =>
                    {
                        ob.ComplexProperty(o => o.Address);
                        ob.ComplexProperty(o => o.JsonAddress, cb => cb.ToJson());
                    });
                b.OwnsMany(
                    o => o.OwnedCollection, ob =>
                    {
                        ob.HasKey("Id");
                        ob.ComplexProperty(o => o.Address);
                        ob.Ignore(o => o.JsonAddress);
                    });
                b.OwnsOne(
                    o => o.JsonOwned, ob =>
                    {
                        ob.ToJson();
                        ob.ComplexProperty(o => o.Address);
                        ob.Ignore(o => o.JsonAddress);
                    });
            });

        public static Task SeedAsync(OwnedComplexContext context)
        {
            context.Owners.Add(
                new OwnedComplexOwner
                {
                    Id = 1,
                    Owned = new OwnedWithAddress
                    {
                        Address = new OwnedAddress { City = "Sydney", Country = new OwnedCountry { Code = "AU" } },
                        JsonAddress = new OwnedAddress { City = "Melbourne", Country = new OwnedCountry { Code = "AU" } }
                    },
                    OwnedCollection =
                    [
                        new OwnedWithAddress
                        {
                            Address = new OwnedAddress { City = "Perth", Country = new OwnedCountry { Code = "AU" } }
                        }
                    ],
                    JsonOwned = new OwnedWithAddress
                    {
                        Address = new OwnedAddress { City = "Hobart", Country = new OwnedCountry { Code = "AU" } }
                    }
                });

            return context.SaveChangesAsync();
        }
    }

    public class OwnedComplexOwner
    {
        public int Id { get; set; }
        public OwnedWithAddress Owned { get; set; } = null!;
        public List<OwnedWithAddress> OwnedCollection { get; set; } = [];
        public OwnedWithAddress JsonOwned { get; set; } = null!;
    }

    public class OwnedWithAddress
    {
        public OwnedAddress Address { get; set; } = null!;
        public OwnedAddress JsonAddress { get; set; } = null!;
    }

    public class OwnedAddress
    {
        public string City { get; set; } = null!;
        public OwnedCountry Country { get; set; } = null!;
    }

    public class OwnedCountry
    {
        public string Code { get; set; } = null!;
    }

    [Fact]
    public virtual async Task Materialize_sealed_entity()
    {
        var contextFactory = await InitializeNonSharedTest<SealedContext>(
            seed: async context =>
            {
                context.Entities.Add(new SealedEntity { Id = 1, Name = "Sealed" });
                await context.SaveChangesAsync();
            });

        await Test(
            """
await using var context = new AdHocPrecompiledQueryRelationalTestBase.SealedContext(dbContextOptions);
var entity = await context.Entities.SingleAsync();
Assert.Equal(1, entity.Id);
Assert.Equal("Sealed", entity.Name);
""",
            typeof(SealedContext),
            contextFactory.GetOptions());
    }

    [Fact]
    public virtual async Task Materialize_sealed_entity_implementing_injectable_service()
    {
        var contextFactory = await InitializeNonSharedTest<SealedContext>(
            seed: async context =>
            {
                context.InjectableEntities.Add(new SealedInjectableEntity { Id = 1, Name = "Injectable" });
                await context.SaveChangesAsync();
            });

        await Test(
            """
await using var context = new AdHocPrecompiledQueryRelationalTestBase.SealedContext(dbContextOptions);
var entity = await context.InjectableEntities.SingleAsync();
Assert.Equal(1, entity.Id);
Assert.Equal("Injectable", entity.Name);
Assert.Equal(1, entity.InjectionCount);
""",
            typeof(SealedContext),
            contextFactory.GetOptions());
    }

    public class SealedContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<SealedEntity> Entities { get; set; } = null!;
        public DbSet<SealedInjectableEntity> InjectableEntities { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<SealedEntity>().Property(e => e.Id).ValueGeneratedNever();
            modelBuilder.Entity<SealedInjectableEntity>().Property(e => e.Id).ValueGeneratedNever();
            modelBuilder.Entity<SealedInjectableEntity>().Ignore(e => e.InjectionCount);
        }
    }

    public sealed class SealedEntity
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
    }

    public sealed class SealedInjectableEntity : IInjectableService
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public int InjectionCount { get; private set; }

        void IInjectableService.Injected(
            DbContext context,
            object entity,
            QueryTrackingBehavior? queryTrackingBehavior,
            ITypeBase structuralType)
            => InjectionCount++;

        bool IInjectableService.Detaching(DbContext context, object entity)
            => false;

        void IInjectableService.Attaching(DbContext context, IEntityType entityType, object entity)
        {
        }
    }

    [Fact]
    public virtual async Task Materialize_non_public()
    {
        var contextFactory = await InitializeNonSharedTest<NonPublicContext>();
        var options = contextFactory.GetOptions();

        await Test(
            """
await using var context = new AdHocPrecompiledQueryRelationalTestBase.NonPublicContext(dbContextOptions);

var nonPublicEntity = (AdHocPrecompiledQueryRelationalTestBase.NonPublicEntity)Activator.CreateInstance(typeof(AdHocPrecompiledQueryRelationalTestBase.NonPublicEntity), nonPublic: true);
nonPublicEntity.PrivateFieldExposer = 8;
nonPublicEntity.PrivatePropertyExposer = 9;
nonPublicEntity.PrivateAutoPropertyExposer = 10;
context.NonPublicEntities.Add(nonPublicEntity);
await context.SaveChangesAsync();

context.ChangeTracker.Clear();

var e = await context.NonPublicEntities.SingleAsync();
Assert.Equal(8, e.PrivateFieldExposer);
Assert.Equal(9, e.PrivatePropertyExposer);
Assert.Equal(10, e.PrivateAutoPropertyExposer);
""",
            typeof(NonPublicContext),
            options,
            interceptorCodeAsserter: code =>
            {
                Assert.Contains("""[UnsafeAccessor(UnsafeAccessorKind.Field, Name = "<Id>k__BackingField")]""", code);
                Assert.Contains("""[UnsafeAccessor(UnsafeAccessorKind.Field, Name = "<PrivateAutoProperty>k__BackingField")]""", code);
                Assert.Contains("""[UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_privateField")]""", code);
                Assert.Contains("""[UnsafeAccessor(UnsafeAccessorKind.Constructor)]""", code);
                Assert.Contains("""[UnsafeAccessor(UnsafeAccessorKind.Method, Name = "set_PrivateProperty")]""", code);

                Assert.Contains("var instance = UnsafeAccessor_Microsoft_EntityFrameworkCore_Query_NonPublicEntity_Ctor();", code);
                Assert.Contains("UnsafeAccessor_Microsoft_EntityFrameworkCore_Query_NonPublicEntity_Id_Set(instance) =", code);
                Assert.Contains(
                    "UnsafeAccessor_Microsoft_EntityFrameworkCore_Query_NonPublicEntity_PrivateAutoProperty_Set(instance) =", code);
                Assert.Contains("UnsafeAccessor_Microsoft_EntityFrameworkCore_Query_NonPublicEntity_set_PrivateProperty(instance,", code);
                Assert.Contains("UnsafeAccessor_Microsoft_EntityFrameworkCore_Query_NonPublicEntity__privateField_Set(instance) =", code);
            });
    }

    public class NonPublicContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<NonPublicEntity> NonPublicEntities { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<NonPublicEntity>(b =>
            {
                b.Property<int?>("_privateField");
                b.Property<int?>("PrivateProperty");
                b.Property<int?>("PrivateAutoProperty");
                b.Ignore(b => b.PrivateFieldExposer);
                b.Ignore(b => b.PrivatePropertyExposer);
                b.Ignore(b => b.PrivateAutoPropertyExposer);
            });
    }

    [Fact]
    public virtual async Task Materialize_using_compiled_model_unsafe_accessors()
    {
        var factory = await InitializeNonSharedTest<CompiledModelAccessorContext>(
            seed: context =>
            {
                context.Add(new GenericAccessorEntity<string> { Value = "generic" });
                context.Add(new PlainAccessorEntity { Value = 42 });
                context.Add(new DerivedAccessorEntity());
                return context.SaveChangesAsync();
            });
        ClearLog();

        await PrecompiledQueryTestHelpers.Test(
            """
await using var context = new AdHocPrecompiledQueryRelationalTestBase.CompiledModelAccessorContext(dbContextOptions);
var generic = await context.GenericEntities.SingleAsync();
var plain = await context.PlainEntities.SingleAsync();
var derived = await context.DerivedEntities.SingleAsync();
Assert.Equal("generic", generic.Value);
Assert.Equal(42, plain.Value);
Assert.Equal(1, derived.Id);
""",
            factory.GetOptions(),
            typeof(CompiledModelAccessorContext),
            interceptorCodeAsserter: code =>
            {
                Assert.Contains("GenericAccessorEntityUnsafeAccessors<string>.Value(", code);
                Assert.Contains("PlainAccessorEntityUnsafeAccessors.Value(", code);
                Assert.Contains("using OtherNamespace;", code);
                Assert.Contains("GenericAccessorBaseUnsafeAccessors<Marker>.Id(", code);
                Assert.DoesNotContain("UnsafeAccessorKind.Field", code);
            },
            errorAsserter: null,
            TestOutputHelper!,
            AlwaysPrintGeneratedSources,
            nameof(Materialize_using_compiled_model_unsafe_accessors),
            compiledModelAccessorsAsserter: accessors =>
            {
                AssertAccessor(
                    typeof(GenericAccessorEntity<string>), "<Value>k__BackingField", "GenericAccessorEntityUnsafeAccessors<string>.Value");
                AssertAccessor(typeof(PlainAccessorEntity), "<Value>k__BackingField", "PlainAccessorEntityUnsafeAccessors.Value");
                AssertAccessor(
                    typeof(GenericAccessorBase<OtherNamespace.Marker>),
                    "<Id>k__BackingField",
                    "GenericAccessorBaseUnsafeAccessors<Marker>.Id");

                void AssertAccessor(Type entityType, string memberName, string expectedName)
                {
                    var member = entityType.GetField(memberName, BindingFlags.Instance | BindingFlags.NonPublic)!;
                    Assert.True(accessors.TryGetValue(member, out var accessor));
                    Assert.Equal(expectedName, accessor.Name);
                    Assert.Equal("TestCompiledModels", accessor.Namespace);
                }
            });
    }

    public class CompiledModelAccessorContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<GenericAccessorEntity<string>> GenericEntities => Set<GenericAccessorEntity<string>>();
        public DbSet<PlainAccessorEntity> PlainEntities => Set<PlainAccessorEntity>();
        public DbSet<DerivedAccessorEntity> DerivedEntities => Set<DerivedAccessorEntity>();
    }

    public class GenericAccessorBase<T>
    {
        public int Id { get; set; }
    }

    public class DerivedAccessorEntity : GenericAccessorBase<OtherNamespace.Marker>
    {
    }

    public class GenericAccessorEntity<T>
    {
        public int Id { get; set; }
        public T Value { get; set; } = default!;
    }

    public class PlainAccessorEntity
    {
        public int Id { get; set; }
        public int Value { get; set; }
    }

#pragma warning disable CS0169
#pragma warning disable CS0649
    public class NonPublicEntity
    {
        private NonPublicEntity()
        {
        }

        public int Id { get; set; }

        private int? _privateField;

        // ReSharper disable once ConvertToAutoProperty
        private int? PrivateProperty
        {
            get => _privatePropertyBackingField;
            set => _privatePropertyBackingField = value;
        }

        private int? _privatePropertyBackingField;

        private int? PrivateAutoProperty { get; set; }

        // ReSharper disable once ConvertToAutoProperty
        public int? PrivateFieldExposer
        {
            get => _privateField;
            set => _privateField = value;
        }

        public int? PrivatePropertyExposer
        {
            get => PrivateProperty;
            set => PrivateProperty = value;
        }

        public int? PrivateAutoPropertyExposer
        {
            get => PrivateAutoProperty;
            set => PrivateAutoProperty = value;
        }
    }
#pragma warning restore CS0649
#pragma warning restore CS0169

    //     [Fact]
    //     public virtual Task JsonScalar()
    //         => Test(
    //             // TODO: Remove Select() to Id after JSON is supported in materialization
    //             """_ = context.Blogs.Where(b => b.JsonThing.SomeProperty == "foo").Select(b => b.Id).ToList();""",
    //             modelSourceCode: providerOptions => $$"""
    // public class BlogContext : DbContext
    // {
    //     public DbSet<Blog> Blogs { get; set; }
    //
    //     protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    //         => optionsBuilder
    //             {{providerOptions}}
    //             .ReplaceService<IQueryCompiler, Microsoft.EntityFrameworkCore.Query.NonCompilingQueryCompiler>();
    //
    //     protected override void OnModelCreating(ModelBuilder modelBuilder)
    //         => modelBuilder.Entity<Blog>().OwnsOne(b => b.JsonThing, n => n.ToJson());
    // }
    //
    // public class Blog
    // {
    //     public int Id { get; set; }
    //     public JsonThing JsonThing { get; set; }
    // }
    //
    // public class JsonThing
    // {
    //     public string SomeProperty { get; set; }
    // }
    // """);

    [Fact]
    public virtual async Task Context_value_converter_uses_executing_context_in_precompiled_queries()
    {
        var contextFactory = await InitializeNonSharedTest<ContextConverterPrecompiledContext>(seed: async context =>
        {
            context.Marker = "A";
            context.Entities.Add(new ContextConverterPrecompiledEntity { Value = "x", Values = ["y"] });
            await context.SaveChangesAsync();
            context.Marker = "B";
            context.Entities.Add(new ContextConverterPrecompiledEntity { Value = "x" });
            await context.SaveChangesAsync();
        });

        ClearLog();
        await Test(
            """
await using var first = new AdHocPrecompiledQueryRelationalTestBase.ContextConverterPrecompiledContext(dbContextOptions) { Marker = "A" };
await using var second = new AdHocPrecompiledQueryRelationalTestBase.ContextConverterPrecompiledContext(dbContextOptions) { Marker = "B" };
Assert.Equal("xAA", await first.Entities.Where(e => e.Id == 1 && e.ConstantValue == "x").Select(e => e.Value).SingleAsync());
Assert.Equal("xBB", await second.Entities.Where(e => e.Id == 2 && e.ConstantValue == "x").Select(e => e.Value).SingleAsync());
Assert.Equal(new[] { "yAA" }, await first.Entities.Where(e => e.Id == 1).Select(e => e.Values).SingleAsync());
await first.Entities.Where(e => e.Id == 1).ExecuteUpdateAsync(s => s.SetProperty(e => e.Document.Value, e => "constant"));
await second.Entities.Where(e => e.Id == 2).ExecuteUpdateAsync(s => s.SetProperty(e => e.Document.Value, e => "constant"));
await first.Entities.Where(e => e.Id == 1).ExecuteUpdateAsync(
    s => s.SetProperty(e => e.Document, e => new AdHocPrecompiledQueryRelationalTestBase.ContextConverterPrecompiledDocument { Value = "constant" }));
await second.Entities.Where(e => e.Id == 2).ExecuteUpdateAsync(
    s => s.SetProperty(e => e.Document, e => new AdHocPrecompiledQueryRelationalTestBase.ContextConverterPrecompiledDocument { Value = "constant" }));
Assert.True(await first.Entities.AnyAsync(e => e.Id == 1 && e.Document == new AdHocPrecompiledQueryRelationalTestBase.ContextConverterPrecompiledDocument { Value = "constant" }));
Assert.True(await second.Entities.AnyAsync(e => e.Id == 2 && e.Document == new AdHocPrecompiledQueryRelationalTestBase.ContextConverterPrecompiledDocument { Value = "constant" }));
Assert.Equal("A", await first.Entities.Where(e => e.Id == 1).Select(e => e.Document.Value).SingleAsync());
Assert.Equal("B", await second.Entities.Where(e => e.Id == 2).Select(e => e.Document.Value).SingleAsync());
""",
            typeof(ContextConverterPrecompiledContext),
            contextFactory.GetOptions());
    }

    [Fact(Skip = "Precompiled type mapping resolution is deferred to a separate PR")]
    public virtual async Task Context_value_converter_parameters_in_precompiled_queries()
    {
        var contextFactory = await InitializeNonSharedTest<ContextConverterPrecompiledContext>(seed: async context =>
        {
            context.Marker = "A";
            context.Entities.Add(new ContextConverterPrecompiledEntity { Value = "x", Values = ["y"] });
            await context.SaveChangesAsync();
            context.Marker = "B";
            context.Entities.Add(new ContextConverterPrecompiledEntity { Value = "x" });
            await context.SaveChangesAsync();
        });

        ClearLog();
        await Test(
            """
await using var first = new AdHocPrecompiledQueryRelationalTestBase.ContextConverterPrecompiledContext(dbContextOptions) { Marker = "A" };
await using var second = new AdHocPrecompiledQueryRelationalTestBase.ContextConverterPrecompiledContext(dbContextOptions) { Marker = "B" };
var value = "x";
Assert.Equal("xAA", await first.Entities.Where(e => e.Value == value).Select(e => e.Value).SingleAsync());
Assert.Equal("xBB", await second.Entities.Where(e => e.Value == value).Select(e => e.Value).SingleAsync());
var values = new[] { "x" };
Assert.Equal("xAA", await first.Entities.Where(e => EF.Parameter(values).Contains(e.Value)).Select(e => e.Value).SingleAsync());
Assert.Equal("xBB", await second.Entities.Where(e => EF.Parameter(values).Contains(e.Value)).Select(e => e.Value).SingleAsync());
await first.Entities.Where(e => e.Id == 1).ExecuteUpdateAsync(s => s.SetProperty(e => e.Document.Value, "updated"));
await second.Entities.Where(e => e.Id == 2).ExecuteUpdateAsync(s => s.SetProperty(e => e.Document.Value, "updated"));
""",
            typeof(ContextConverterPrecompiledContext),
            contextFactory.GetOptions());
    }

    public class ContextConverterPrecompiledContext(DbContextOptions options) : DbContext(options)
    {
        public string Marker { get; set; } = "";
        public string ConstantMarker => "shared";
        public DbSet<ContextConverterPrecompiledEntity> Entities => Set<ContextConverterPrecompiledEntity>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<ContextConverterPrecompiledEntity>().Property(e => e.Value)
                .HasConversion<string>(
                    (value, context) => value + (context == null ? "-" : ((ContextConverterPrecompiledContext)context).Marker),
                    (value, context) => value + (context == null ? "-" : ((ContextConverterPrecompiledContext)context).Marker));

            modelBuilder.Entity<ContextConverterPrecompiledEntity>().Property(e => e.ConstantValue)
                .HasConversion<string>(
                    (value, context) => value + ":" + ((ContextConverterPrecompiledContext)context!).ConstantMarker,
                    (value, context) => value);

            modelBuilder.Entity<ContextConverterPrecompiledEntity>().PrimitiveCollection(e => e.Values).ElementType()
                .HasConversion(new Storage.ValueConversion.ValueConverter<string, string>(
                    (value, context) => value + (context == null ? "-" : ((ContextConverterPrecompiledContext)context).Marker),
                    (value, context) => value + (context == null ? "-" : ((ContextConverterPrecompiledContext)context).Marker)));

            modelBuilder.Entity<ContextConverterPrecompiledEntity>().ComplexProperty(
                e => e.Document,
                b =>
                {
                    b.ToJson();
                    b.Property(e => e.Value).HasConversion(new Storage.ValueConversion.ValueConverter<string, Guid>(
                        (value, context) => context != null
                            && (value == "constant" || ((ContextConverterPrecompiledContext)context).Marker == "A")
                                ? new Guid("00000000-0000-0000-0000-00000000000a")
                                : new Guid("00000000-0000-0000-0000-00000000000b"),
                        (value, context) => context == null ? "-" : ((ContextConverterPrecompiledContext)context).Marker));
                });
        }
    }

    public class ContextConverterPrecompiledEntity
    {
        public int Id { get; set; }
        public string Value { get; set; } = "";
        public string ConstantValue { get; set; } = "x";
        public List<string> Values { get; set; } = [];
        public ContextConverterPrecompiledDocument Document { get; set; } = new();
    }

    public class ContextConverterPrecompiledDocument
    {
        public string Value { get; set; } = "";
    }

    [Fact]
    public virtual async Task Projecting_property_requiring_converter_with_closure_is_not_supported()
    {
        var contextFactory = await InitializeNonSharedTest<PrecompiledContext34760>();
        var options = contextFactory.GetOptions();

        await Test(
            """
await using var context = new AdHocPrecompiledQueryRelationalTestBase.PrecompiledContext34760(dbContextOptions);
var publishDates = await context.Books.Select(x => x.PublishDate).ToListAsync();
""",
            typeof(PrecompiledContext34760),
            options,
            precompilationErrorAsserter: errors
                => Assert.StartsWith(
                    "Encountered a constant of unsupported type 'MyDatetimeConverter'. Only primitive constant nodes are supported.",
                    errors.Single().Exception.Message));
    }

    [Fact]
    public virtual async Task Projecting_expression_requiring_converter_without_closure_works()
    {
        var contextFactory = await InitializeNonSharedTest<PrecompiledContext34760>();
        var options = contextFactory.GetOptions();

        await Test(
            """
await using var context = new AdHocPrecompiledQueryRelationalTestBase.PrecompiledContext34760(dbContextOptions);
var audiobookDates = await context.Books.Select(x => x.AudiobookDate).ToListAsync();
""",
            typeof(PrecompiledContext34760),
            options);
    }

    [Fact]
    public virtual async Task Projecting_entity_with_property_requiring_converter_with_closure_works()
    {
        var contextFactory = await InitializeNonSharedTest<PrecompiledContext34760>();
        var options = contextFactory.GetOptions();

        await Test(
            """
await using var context = new AdHocPrecompiledQueryRelationalTestBase.PrecompiledContext34760(dbContextOptions);
var books = await context.Books.ToListAsync();
""",
            typeof(PrecompiledContext34760),
            options);
    }

    public class PrecompiledContext34760(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Book> Books { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Book>().Property(e => e.Id).ValueGeneratedNever();
            modelBuilder.Entity<Book>().Property(e => e.PublishDate)
                .HasConversion(new MyDateTimeValueConverterWithClosure(new MyDatetimeConverter()));
            modelBuilder.Entity<Book>().Property(e => e.AudiobookDate).HasConversion(new MyDateTimeValueConverterWithoutClosure());
        }

        public Task SeedAsync()
        {
            AddRange(
                new Book
                {
                    Id = 1,
                    Name = "The Blade Itself",
                    PublishDate = new DateTime(2006, 5, 4, 11, 59, 59),
                    AudiobookDate = new DateTime(2015, 9, 8, 23, 59, 59)
                },
                new Book
                {
                    Id = 2,
                    Name = "Red Rising",
                    PublishDate = new DateTime(2014, 1, 27, 23, 59, 59),
                    AudiobookDate = new DateTime(2014, 1, 27, 23, 59, 59),
                });

            return SaveChangesAsync();
        }

        public class Book
        {
            public int Id { get; set; }
            public string? Name { get; set; }

            public virtual DateTime PublishDate { get; set; }
            public virtual DateTime AudiobookDate { get; set; }
        }

        public class MyDateTimeValueConverterWithClosure : ValueConverter<DateTime, DateTime>
        {
            public MyDateTimeValueConverterWithClosure(MyDatetimeConverter myDatetimeConverter)
                : base(
                    x => myDatetimeConverter.Normalize(x),
                    x => myDatetimeConverter.Normalize(x))
            {
            }
        }

        public class MyDateTimeValueConverterWithoutClosure : ValueConverter<DateTime, DateTime>
        {
            public MyDateTimeValueConverterWithoutClosure()
                : base(
                    x => new MyDatetimeConverter().Normalize(x),
                    x => new MyDatetimeConverter().Normalize(x))
            {
            }
        }

        public class MyDatetimeConverter
        {
            public virtual DateTime Normalize(DateTime dateTime)
                => dateTime.Date;
        }
    }

    [Fact]
    public virtual async Task Projecting_entity_with_value_converter_subclass_does_not_cast_to_the_subclass()
    {
        var contextFactory = await InitializeNonSharedTest<PrecompiledContext39174>();
        var options = contextFactory.GetOptions();

        await Test(
            """
await using var context = new AdHocPrecompiledQueryRelationalTestBase.PrecompiledContext39174(dbContextOptions);
var posts = await context.Posts.ToListAsync();
""",
            typeof(PrecompiledContext39174),
            options,
            interceptorCodeAsserter: code =>
            {
                // The precompiled shaper must cast the type mapping's converter to the ValueConverter<TModel, TProvider> it
                // implements, not to the design-time converter class. The compiled model reconstructs the base
                // ValueConverter<...>, so casting to the subclass produces invalid code that throws InvalidCastException
                // at run time (#39174).
                Assert.DoesNotContain(nameof(PrecompiledContext39174.RatingConverter), code);
                Assert.Contains("ValueConverter<", code);
            });
    }

    public class PrecompiledContext39174(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Post> Posts { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Post>().Property(e => e.Id).ValueGeneratedNever();
            modelBuilder.Entity<Post>().Property(e => e.Rating).HasConversion<RatingConverter>();
        }

        public Task SeedAsync()
        {
            AddRange(new Post { Id = 1, Rating = new Rating(5) });

            return SaveChangesAsync();
        }

        public class Post
        {
            public int Id { get; set; }

            public Rating Rating { get; set; }
        }

        public readonly record struct Rating(int Value);

        public class RatingConverter() : ValueConverter<Rating, int>(
            r => r.Value,
            v => new Rating(v));
    }

    #region Window functions

    [Fact]
    public virtual async Task GroupBy_elements_and_aggregates_as_window_functions()
    {
        var contextFactory = await InitializeNonSharedTest<WindowFunctionContext>(
            onConfiguring: o => UseWindowFunctionAggregates(o));
        var options = contextFactory.GetOptions();

        await Test(
            """
await using var context = new AdHocPrecompiledQueryRelationalTestBase.WindowFunctionContext(dbContextOptions);
context.Employees.AddRange(
    new AdHocPrecompiledQueryRelationalTestBase.WindowFunctionEmployee { DepartmentName = "Engineering", Salary = 100 },
    new AdHocPrecompiledQueryRelationalTestBase.WindowFunctionEmployee { DepartmentName = "Engineering", Salary = 200 },
    new AdHocPrecompiledQueryRelationalTestBase.WindowFunctionEmployee { DepartmentName = "Sales", Salary = 50 });
await context.SaveChangesAsync();

// With more nullable parameters than SQL is pregenerated for, the SQL tree itself is quoted into the generated code.
string? excluded1 = "Finance", excluded2 = "Legal", excluded3 = "Marketing", excluded4 = "Support";
var departments = await context.Employees
    .Where(e => e.DepartmentName != excluded1 && e.DepartmentName != excluded2 && e.DepartmentName != excluded3 && e.DepartmentName != excluded4)
    .GroupBy(e => e.DepartmentName)
    .Select(g => new { Employees = g.ToList(), Total = g.Sum(e => e.Salary), Count = g.LongCount() })
    .ToListAsync();

Assert.Collection(
    departments.OrderBy(d => d.Total),
    sales =>
    {
        Assert.Single(sales.Employees);
        Assert.Equal(50, sales.Total);
        Assert.Equal(1L, sales.Count);
    },
    engineering =>
    {
        Assert.Equal(2, engineering.Employees.Count);
        Assert.Equal(300, engineering.Total);
        Assert.Equal(2L, engineering.Count);
    });
""",
            typeof(WindowFunctionContext),
            options,
            interceptorCodeAsserter: code => Assert.Contains("new WindowFunctionExpression(", code));
    }

    /// <summary>
    ///     Enables the window function translation on the given options, using the provider's own options builder.
    /// </summary>
    protected abstract DbContextOptionsBuilder UseWindowFunctionAggregates(DbContextOptionsBuilder optionsBuilder);

    public class WindowFunctionContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<WindowFunctionEmployee> Employees { get; set; } = null!;
    }

    public class WindowFunctionEmployee
    {
        public int Id { get; set; }
        public string DepartmentName { get; set; } = "";
        public int Salary { get; set; }
    }

    #endregion

    #region Invalid runtime constant name

    [Fact]
    public virtual async Task Invalid_identifier_json_property_name()
    {
        var contextFactory = await InitializeNonSharedTest<InvalidNameContext>();
        var options = contextFactory.GetOptions();

        await Test(
            """
await using var context = new AdHocPrecompiledQueryRelationalTestBase.InvalidNameContext(dbContextOptions);
var books = await context.Entities.ToListAsync();
""",
            typeof(InvalidNameContext),
            options,
            interceptorCodeAsserter: (code) =>
            {
                Assert.Contains("_1_NOT_VALID_Bytes = ", code);
                Assert.Contains("_1_NOT_VALID_Bytes0 = ", code);
            });
    }

    public class InvalidNameContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<InvalidNameEntity> Entities { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<InvalidNameEntity>().ComplexProperty(x => x.Nested, b =>
            {
                b.ToJson();
                b.Property(x => x.Name).HasJsonPropertyName("1!NOT VALID;");
                b.Property(x => x.Name2).HasJsonPropertyName("1-NOT VALID!");
                b.ComplexCollection(x => x.Items, cb => cb.HasJsonPropertyName("1!NOT VALID COLLECTION;"));

                // Required collections absent from a document are materialized as empty, which the shaper does with a read flag
                // and an empty-collection creation; both have to survive translation to C# here
                b.PrimitiveCollection(x => x.Codes).HasJsonPropertyName("1!NOT VALID PRIMITIVE;");
            });
    }

    public class InvalidNameEntity
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        public InvalidNameNestedEntity Nested { get; set; } = new();
    }

    public class InvalidNameNestedEntity
    {
        public string Name { get; set; } = "";
        public string Name2 { get; set; } = "";
        public List<InvalidNameNestedItem> Items { get; set; } = [];
        public List<int> Codes { get; set; } = [];
    }

    public class InvalidNameNestedItem
    {
        public string Value { get; set; } = "";
    }

    [Fact]
    public virtual async Task Invalid_identifier_shadow_property_name()
    {
        var contextFactory = await InitializeNonSharedTest<InvalidShadowNameContext>(
            onConfiguring: o => o.ConfigureWarnings(w => w.Ignore(CoreEventId.ShadowPropertyNameNotValidIdentifierWarning)));
        var options = contextFactory.GetOptions();

        await Test(
            """
await using var context = new AdHocPrecompiledQueryRelationalTestBase.InvalidShadowNameContext(dbContextOptions);
var entities = await context.Entities.ToListAsync();
""",
            typeof(InvalidShadowNameContext),
            options);
    }

    public class InvalidShadowNameContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<InvalidShadowNameEntity> Entities { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<InvalidShadowNameEntity>()
                .Property<string>("NOT VALID !!!1").HasConversion<int>(x => 0, x => "");
    }

    public class InvalidShadowNameEntity
    {
        public Guid Id { get; set; }
    }

#pragma warning disable EF9100
    [Fact]
    public virtual async Task Query_reusing_a_runtime_constant_of_a_query_that_failed_to_precompile()
    {
        var contextFactory = await InitializeNonSharedTest<SharedRuntimeConstantContext>(
            addServices: s => s.AddSingleton<ILiftableConstantFactory, PoisonFirstLiftableConstantFactory>());
        var options = contextFactory.GetOptions();

        // Both queries read the same JSON property, whose name is emitted as a runtime constant, so the second one depends on
        // state the first one registered before it failed.
        await Test(
            """
await using var context = new AdHocPrecompiledQueryRelationalTestBase.SharedRuntimeConstantContext(dbContextOptions);
if (Environment.GetEnvironmentVariable("EF_TEST_NEVER_SET") is not null)
{
    var first = await context.Entities.ToListAsync();
}

var second = await context.Entities.OrderBy(e => e.Id).ToListAsync();
""",
            typeof(SharedRuntimeConstantContext),
            options,
            precompilationErrorAsserter: errors => Assert.Single(errors));
    }

    [Fact]
    public virtual async Task Runtime_constants_differing_only_by_a_formatting_character_get_distinct_fields()
    {
        var contextFactory = await InitializeNonSharedTest<FormattingCharacterContext>();
        var options = contextFactory.GetOptions();

        await Test(
            """
await using var context = new AdHocPrecompiledQueryRelationalTestBase.FormattingCharacterContext(dbContextOptions);
var entities = await context.Entities.ToListAsync();
""",
            typeof(FormattingCharacterContext),
            options,
            interceptorCodeAsserter: code =>
            {
                Assert.Contains("_NameBytes", code);
                Assert.Contains("_Na_meBytes", code);
            });
    }

    // Two JSON property names that differ only by U+200C, a formatting character, which C# ignores when comparing identifiers:
    // emitted as they are, the two runtime constant fields would be one duplicate declaration
    public class FormattingCharacterContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<FormattingCharacterEntity> Entities { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<FormattingCharacterEntity>().ComplexProperty(
                x => x.Nested, b =>
                {
                    b.ToJson();
                    b.Property(x => x.Name).HasJsonPropertyName("Name");
                    b.Property(x => x.Other).HasJsonPropertyName("Na\u200Cme");
                });
    }

    public class FormattingCharacterEntity
    {
        public Guid Id { get; set; }
        public FormattingCharacterNested Nested { get; set; } = new();
    }

    public class FormattingCharacterNested
    {
        public string Name { get; set; } = "";
        public string Other { get; set; } = "";
    }

    [Fact]
    public virtual async Task Liftable_constant_named_like_a_runtime_constant_field()
    {
        var contextFactory = await InitializeNonSharedTest<SharedRuntimeConstantContext>(
            addServices: s => s.AddSingleton<ILiftableConstantFactory, RuntimeConstantFieldLiftableConstantFactory>());
        var options = contextFactory.GetOptions();

        // Lifted constants start lowercase and runtime constant fields start with an underscore, but a lifted name can start with an
        // underscore too, so the field's name is the one place the two schemes can meet
        await Test(
            """
await using var context = new AdHocPrecompiledQueryRelationalTestBase.SharedRuntimeConstantContext(dbContextOptions);
var entities = await context.Entities.ToListAsync();
""",
            typeof(SharedRuntimeConstantContext),
            options,
            interceptorCodeAsserter: code =>
            {
                Assert.Contains("_NameBytes = ", code);
                Assert.Contains("var _NameBytes0 = ", code);
            });
    }

    public class RuntimeConstantFieldLiftableConstantFactory(LiftableConstantExpressionDependencies dependencies)
        : RenamingLiftableConstantFactory(dependencies)
    {
        protected override string Name
            => "_NameBytes";
    }

    [Fact]
    public virtual async Task Runtime_constant_shared_by_two_queries_is_emitted_once()
    {
        var contextFactory = await InitializeNonSharedTest<SharedRuntimeConstantContext>();
        var options = contextFactory.GetOptions();

        // Each query's shaper evaluates the JSON property name into a byte array of its own, so the two constants are equal by
        // initializer but not by value, and must still share one field.
        await Test(
            """
await using var context = new AdHocPrecompiledQueryRelationalTestBase.SharedRuntimeConstantContext(dbContextOptions);
var first = await context.Entities.ToListAsync();
var second = await context.Entities.OrderBy(e => e.Id).ToListAsync();
""",
            typeof(SharedRuntimeConstantContext),
            options,
            interceptorCodeAsserter: code =>
            {
                Assert.Equal(1, Regex.Matches(code, @"\bprivate\s+static\s+readonly\b[^;=]*\b_NameBytes\s*=").Count);
                Assert.DoesNotContain("_NameBytes0", code);
            });
    }

    public class SharedRuntimeConstantContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<SharedRuntimeConstantEntity> Entities { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<SharedRuntimeConstantEntity>()
                .ComplexProperty(x => x.Nested, b => b.ToJson());
    }

    public class SharedRuntimeConstantEntity
    {
        public Guid Id { get; set; }
        public SharedRuntimeConstantNested Nested { get; set; } = new();
    }

    public class SharedRuntimeConstantNested
    {
        public string Name { get; set; } = "";
    }

    // Poisons only the first liftable constant, so the first query fails while generating its executor and the second does not
    public class PoisonFirstLiftableConstantFactory(LiftableConstantExpressionDependencies dependencies)
        : LiftableConstantFactory(dependencies)
    {
        private bool _poisoned;

        public override Expression CreateLiftableConstant(
            object? originalValue,
            Expression<Func<MaterializerLiftableConstantContext, object>> resolverExpression,
            string variableName,
            Type type)
        {
            if (!_poisoned)
            {
                _poisoned = true;
                resolverExpression = Expression.Lambda<Func<MaterializerLiftableConstantContext, object>>(
                    Expression.Parameter(typeof(object)), resolverExpression.Parameters);
            }

            return base.CreateLiftableConstant(originalValue, resolverExpression, variableName, type);
        }
    }

    [Fact]
    public virtual async Task Query_that_fails_to_precompile_leaves_the_other_queries_compilable()
    {
        var contextFactory = await InitializeNonSharedTest<PartialOutputContext>(
            addServices: s => s.AddSingleton<ILiftableConstantFactory, UntranslatableLiftableConstantFactory>());
        var options = contextFactory.GetOptions();

        await Test(
            """
await using var context = new AdHocPrecompiledQueryRelationalTestBase.PartialOutputContext(dbContextOptions);
if (Environment.GetEnvironmentVariable("EF_TEST_NEVER_SET") is not null)
{
    var firsts = await context.Firsts.ToListAsync();
}

var seconds = await context.Seconds.ToListAsync();
""",
            typeof(PartialOutputContext),
            options,
            interceptorCodeAsserter: code => Assert.Contains("UnsafeAccessor", code),
            precompilationErrorAsserter: errors => Assert.Single(errors));
    }

    [Fact]
    public virtual async Task Query_that_fails_to_precompile_between_two_that_succeed_leaves_both_compilable()
    {
        var contextFactory = await InitializeNonSharedTest<PartialOutputContext>(
            addServices: s => s.AddSingleton<ILiftableConstantFactory, UntranslatableLiftableConstantFactory>());
        var options = contextFactory.GetOptions();

        // Code is added to the file before and after the failed query, so a splice that went wrong would corrupt either neighbour
        await Test(
            """
await using var context = new AdHocPrecompiledQueryRelationalTestBase.PartialOutputContext(dbContextOptions);
var seconds = await context.Seconds.ToListAsync();
if (Environment.GetEnvironmentVariable("EF_TEST_NEVER_SET") is not null)
{
    var firsts = await context.Firsts.ToListAsync();
}

var orderedSeconds = await context.Seconds.OrderBy(s => s.Id).ToListAsync();
""",
            typeof(PartialOutputContext),
            options,
            interceptorCodeAsserter: code =>
            {
                Assert.Contains("#region Query1", code);
                Assert.DoesNotContain("#region Query2", code);
                Assert.Contains("#region Query3", code);
            },
            precompilationErrorAsserter: errors => Assert.Single(errors));
    }

    public class PartialOutputContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<PartialOutputFirst> Firsts { get; set; } = null!;
        public DbSet<PartialOutputSecond> Seconds { get; set; } = null!;
    }

    public class PartialOutputFirst
    {
        // A private setter makes the generated code reach this through an unsafe accessor, which the translator caches and
        // re-adds on every later translation, so the failed query's accessor has to stay compilable
        public Guid Id { get; private set; }
    }

    public class PartialOutputSecond
    {
        public Guid Id { get; set; }
    }

    // Gives the first query's entity type a resolver the C# translator cannot emit, so that query fails while generating its
    // executor, after its interceptors have already been written. That is what leaves partial output behind.
    public class UntranslatableLiftableConstantFactory(LiftableConstantExpressionDependencies dependencies)
        : LiftableConstantFactory(dependencies)
    {
        public override Expression CreateLiftableConstant(
            object? originalValue,
            Expression<Func<MaterializerLiftableConstantContext, object>> resolverExpression,
            string variableName,
            Type type)
        {
            if (originalValue is IEntityType entityType && entityType.ClrType == typeof(PartialOutputFirst))
            {
                resolverExpression = Expression.Lambda<Func<MaterializerLiftableConstantContext, object>>(
                    Expression.Parameter(typeof(object)), resolverExpression.Parameters);
            }

            return base.CreateLiftableConstant(originalValue, resolverExpression, variableName, type);
        }
    }

    [Fact]
    public virtual Task Liftable_constant_named_like_a_keyword()
        => TestLiftableConstantName<KeywordLiftableConstantFactory>();

    [Fact]
    public virtual Task Liftable_constant_named_like_the_query_context_parameter()
        => TestLiftableConstantName<QueryContextLiftableConstantFactory>();

    [Fact]
    public virtual Task Liftable_constant_named_like_the_db_context_parameter()
        => TestLiftableConstantName<DbContextLiftableConstantFactory>();

    [Fact]
    public virtual Task Liftable_constant_whose_sanitized_name_is_another_constants_name()
        => TestLiftableConstantName<CollidingLiftableConstantFactory>();

    [Fact]
    public virtual async Task AsNoTracking()
    {
        var contextFactory = await InitializeNonSharedTest<KeywordLiftableConstantContext>();

        await Test(
            """
await using var context = new AdHocPrecompiledQueryRelationalTestBase.KeywordLiftableConstantContext(dbContextOptions);
var entities = await context.Entities.AsNoTracking().ToListAsync();
""",
            typeof(KeywordLiftableConstantContext),
            contextFactory.GetOptions(),
            interceptorCodeAsserter: code =>
            {
                Assert.Contains("keywordLiftableConstantEntityPrimaryKeyProperties", code);
                Assert.DoesNotContain(".keywordLiftableConstantEntityPrimaryKeyProperties", code);
            });
    }

    // Every constant is given the same name, so the name under test is certain to reach the generated file whichever constants
    // the optimizer keeps, and the duplicates exercise uniquification at the same time.
    private async Task TestLiftableConstantName<TFactory>([CallerMemberName] string callerName = "")
        where TFactory : class, ILiftableConstantFactory
    {
        var contextFactory = await InitializeNonSharedTest<KeywordLiftableConstantContext>(
            addServices: s => s.AddSingleton<ILiftableConstantFactory, TFactory>());

        await Test(
            """
await using var context = new AdHocPrecompiledQueryRelationalTestBase.KeywordLiftableConstantContext(dbContextOptions);
var entities = await context.Entities.ToListAsync();
""",
            typeof(KeywordLiftableConstantContext),
            contextFactory.GetOptions(),
            callerName: callerName);
    }

    public class KeywordLiftableConstantContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<KeywordLiftableConstantEntity> Entities { get; set; } = null!;
    }

    public class KeywordLiftableConstantEntity
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = "";
    }

    // The variable name is whatever the caller passes, and providers call this API, so it can be a C# keyword or one of the
    // identifiers the generated executor declares for itself.
    public abstract class RenamingLiftableConstantFactory(LiftableConstantExpressionDependencies dependencies)
        : LiftableConstantFactory(dependencies)
    {
        protected abstract string Name { get; }

        public override Expression CreateLiftableConstant(
            object? originalValue,
            Expression<Func<MaterializerLiftableConstantContext, object>> resolverExpression,
            string variableName,
            Type type)
            => base.CreateLiftableConstant(originalValue, resolverExpression, Name, type);
    }

    public class KeywordLiftableConstantFactory(LiftableConstantExpressionDependencies dependencies)
        : RenamingLiftableConstantFactory(dependencies)
    {
        protected override string Name
            => "Class";
    }

    public class QueryContextLiftableConstantFactory(LiftableConstantExpressionDependencies dependencies)
        : RenamingLiftableConstantFactory(dependencies)
    {
        protected override string Name
            => "queryContext";
    }

    public class DbContextLiftableConstantFactory(LiftableConstantExpressionDependencies dependencies)
        : RenamingLiftableConstantFactory(dependencies)
    {
        protected override string Name
            => "DbContext";
    }

    // One name sanitizes into the other, so the two must not end up sharing a declaration
    public class CollidingLiftableConstantFactory(LiftableConstantExpressionDependencies dependencies)
        : LiftableConstantFactory(dependencies)
    {
        public override Expression CreateLiftableConstant(
            object? originalValue,
            Expression<Func<MaterializerLiftableConstantContext, object>> resolverExpression,
            string variableName,
            Type type)
            => base.CreateLiftableConstant(
                originalValue, resolverExpression, originalValue is IEntityType ? "Class" : "_class", type);
    }

    [Fact]
    public virtual Task Runtime_constant_named_like_the_executor_field()
        => TestRuntimeConstantName<ExecutorFieldRuntimeConstantVisitorFactory>();

    [Fact]
    public virtual Task Runtime_constant_named_like_the_interceptors_class()
        => TestRuntimeConstantName<InterceptorsClassRuntimeConstantVisitorFactory>();

    [Fact]
    public virtual Task Runtime_constant_named_like_a_type_the_generated_code_uses()
        => TestRuntimeConstantName<TypeNameRuntimeConstantVisitorFactory>();

    [Fact]
    public virtual Task Runtime_constant_named_like_a_reserved_token_once_prefixed()
        => TestRuntimeConstantName<ReservedTokenRuntimeConstantVisitorFactory>();

    [Fact]
    public virtual Task Runtime_constant_named_like_a_type_with_a_leading_underscore()
        => TestRuntimeConstantName<UnderscoreTypeRuntimeConstantVisitorFactory>();

    [Fact]
    public virtual async Task Shaper_variables_named_like_the_executor_identifiers_are_uniquified()
    {
        var contextFactory = await InitializeNonSharedTest<RuntimeConstantNameContext>(
            addServices: s => s.AddScoped<IShapedQueryCompilingExpressionVisitorFactory, ExecutorNamedVariablesVisitorFactory>());

        // The shaper's variables end up declared inside the executor lambda, which the generated executor method wraps in its own
        // parameters and locals of these names
        await Test(
            """
await using var context = new AdHocPrecompiledQueryRelationalTestBase.RuntimeConstantNameContext(dbContextOptions);
var entities = await context.Entities.ToListAsync();
""",
            typeof(RuntimeConstantNameContext),
            contextFactory.GetOptions(),
            interceptorCodeAsserter: code =>
            {
                foreach (var name in ExecutorNamedVariablesVisitorFactory.Names)
                {
                    Assert.DoesNotContain($"var {name} = 1;", code);
                    Assert.Matches($@"\bvar {name}\d+ = 1;", code);
                }
            });
    }

    // A shaper that declares variables under the names the generated executor method uses for its own parameters and locals
    public class ExecutorNamedVariablesVisitorFactory(
        ShapedQueryCompilingExpressionVisitorDependencies dependencies,
        RelationalShapedQueryCompilingExpressionVisitorDependencies relationalDependencies)
        : RelationalShapedQueryCompilingExpressionVisitorFactory(dependencies, relationalDependencies)
    {
        public static readonly string[] Names =
        [
            "dbContext", "queryContext", "relationalModel", "relationalTypeMappingSource", "materializerLiftableConstantContext"
        ];

        public override ShapedQueryCompilingExpressionVisitor Create(QueryCompilationContext queryCompilationContext)
            => new ExecutorNamedVariablesVisitor(Dependencies, RelationalDependencies, queryCompilationContext);

        private sealed class ExecutorNamedVariablesVisitor(
            ShapedQueryCompilingExpressionVisitorDependencies dependencies,
            RelationalShapedQueryCompilingExpressionVisitorDependencies relationalDependencies,
            QueryCompilationContext queryCompilationContext)
            : RelationalShapedQueryCompilingExpressionVisitor(dependencies, relationalDependencies, queryCompilationContext)
        {
            protected override Expression VisitShapedQuery(ShapedQueryExpression shapedQueryExpression)
            {
                var variables = Names.Select(name => Expression.Variable(typeof(int), name)).ToList();

                return Expression.Block(
                    variables,
                    variables.Select(variable => (Expression)Expression.Assign(variable, Expression.Constant(1)))
                        .Append(base.VisitShapedQuery(shapedQueryExpression)));
            }
        }
    }

    // A runtime constant becomes a field of the generated interceptors class, and its name is whatever the shaper that created it
    // chose, so a provider's shaper can hand it the name of a member the generator emits for itself, or of a type the generated
    // code refers to by its simple name.
    private async Task TestRuntimeConstantName<TFactory>([CallerMemberName] string callerName = "")
        where TFactory : class, IShapedQueryCompilingExpressionVisitorFactory
    {
        var contextFactory = await InitializeNonSharedTest<RuntimeConstantNameContext>(
            addServices: s => s.AddScoped<IShapedQueryCompilingExpressionVisitorFactory, TFactory>());

        await Test(
            """
await using var context = new AdHocPrecompiledQueryRelationalTestBase.RuntimeConstantNameContext(dbContextOptions);
var entities = await context.Entities.ToListAsync();
""",
            typeof(RuntimeConstantNameContext),
            contextFactory.GetOptions(),
            callerName: callerName);
    }

    public class RuntimeConstantNameContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<RuntimeConstantNameEntity> Entities { get; set; } = null!;
    }

    public class RuntimeConstantNameEntity
    {
        public Guid Id { get; set; }
    }

    // Emits a runtime constant under the given name, the way the relational shaper emits a JSON property name
    public abstract class NamingRuntimeConstantVisitorFactory(
        ShapedQueryCompilingExpressionVisitorDependencies dependencies,
        RelationalShapedQueryCompilingExpressionVisitorDependencies relationalDependencies)
        : RelationalShapedQueryCompilingExpressionVisitorFactory(dependencies, relationalDependencies)
    {
        protected abstract string Name { get; }

        // The relational shaper's own initializer for a JSON property name
        protected virtual Expression CreateInitializer(string name)
            => Expression.Call(
                Expression.Property(null, typeof(Encoding), nameof(Encoding.UTF8)),
                typeof(Encoding).GetMethod(nameof(Encoding.GetBytes), [typeof(string)])!,
                Expression.Constant(name));

        public override ShapedQueryCompilingExpressionVisitor Create(QueryCompilationContext queryCompilationContext)
            => new NamingRuntimeConstantVisitor(
                Dependencies, RelationalDependencies, queryCompilationContext, Name, CreateInitializer(Name));

        private sealed class NamingRuntimeConstantVisitor(
            ShapedQueryCompilingExpressionVisitorDependencies dependencies,
            RelationalShapedQueryCompilingExpressionVisitorDependencies relationalDependencies,
            QueryCompilationContext queryCompilationContext,
            string name,
            Expression initializer)
            : RelationalShapedQueryCompilingExpressionVisitor(dependencies, relationalDependencies, queryCompilationContext)
        {
            protected override Expression VisitShapedQuery(ShapedQueryExpression shapedQueryExpression)
                => Expression.Block(
                    Expression.Call(typeof(GC).GetMethod(nameof(GC.KeepAlive))!, new RuntimeConstantExpression(name, initializer)),
                    base.VisitShapedQuery(shapedQueryExpression));
        }
    }

    public class ExecutorFieldRuntimeConstantVisitorFactory(
        ShapedQueryCompilingExpressionVisitorDependencies dependencies,
        RelationalShapedQueryCompilingExpressionVisitorDependencies relationalDependencies)
        : NamingRuntimeConstantVisitorFactory(dependencies, relationalDependencies)
    {
        protected override string Name
            => "Query1_Executor";
    }

    public class InterceptorsClassRuntimeConstantVisitorFactory(
        ShapedQueryCompilingExpressionVisitorDependencies dependencies,
        RelationalShapedQueryCompilingExpressionVisitorDependencies relationalDependencies)
        : NamingRuntimeConstantVisitorFactory(dependencies, relationalDependencies)
    {
        protected override string Name
            => "EntityFrameworkCoreInterceptors";
    }

    // The field's own initializer is Encoding.UTF8.GetBytes(...), as it is for every JSON property name
    public class TypeNameRuntimeConstantVisitorFactory(
        ShapedQueryCompilingExpressionVisitorDependencies dependencies,
        RelationalShapedQueryCompilingExpressionVisitorDependencies relationalDependencies)
        : NamingRuntimeConstantVisitorFactory(dependencies, relationalDependencies)
    {
        protected override string Name
            => "Encoding";
    }

    // A valid identifier on its own, but a reserved token once the field prefix is in front of it
    public class ReservedTokenRuntimeConstantVisitorFactory(
        ShapedQueryCompilingExpressionVisitorDependencies dependencies,
        RelationalShapedQueryCompilingExpressionVisitorDependencies relationalDependencies)
        : NamingRuntimeConstantVisitorFactory(dependencies, relationalDependencies)
    {
        protected override string Name
            => "_arglist";
    }

    // The prefixed field name is exactly the name of the type the initializer reads a static member from
    public class UnderscoreTypeRuntimeConstantVisitorFactory(
        ShapedQueryCompilingExpressionVisitorDependencies dependencies,
        RelationalShapedQueryCompilingExpressionVisitorDependencies relationalDependencies)
        : NamingRuntimeConstantVisitorFactory(dependencies, relationalDependencies)
    {
        protected override string Name
            => "RuntimeConstantSource";

        protected override Expression CreateInitializer(string name)
            => Expression.Property(null, typeof(_RuntimeConstantSource), nameof(_RuntimeConstantSource.Value));
    }

    [Fact]
    public virtual async Task Runtime_constant_named_like_an_unsafe_accessor()
    {
        var contextFactory = await InitializeNonSharedTest<AccessorNameContext>();

        await Test(
            """
await using var context = new AdHocPrecompiledQueryRelationalTestBase.AccessorNameContext(dbContextOptions);
var entities = await context.Entities.ToListAsync();
""",
            typeof(AccessorNameContext),
            contextFactory.GetOptions(),
            interceptorCodeAsserter: code => Assert.Contains(
                "UnsafeAccessor_Microsoft_EntityFrameworkCore_Query_AccessorNameEntity_set_NameBytes(", code));
    }

    // The model alone can make a runtime constant take a generated name: a JSON property name is emitted as a runtime constant with
    // a Bytes suffix, and a private setter that materialization goes through is reached by an unsafe accessor named after its type
    // and the setter method.
    public class AccessorNameContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<AccessorNameEntity> Entities { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<AccessorNameEntity>(
                b =>
                {
                    b.Property(x => x.NameBytes).UsePropertyAccessMode(PropertyAccessMode.Property);
                    b.ComplexProperty(
                        x => x.Nested, nb =>
                        {
                            nb.ToJson();
                            nb.Property(x => x.Name)
                                .HasJsonPropertyName("UnsafeAccessor_Microsoft_EntityFrameworkCore_Query_AccessorNameEntity_set_Name");
                        });
                });
    }

    public class AccessorNameEntity
    {
        public Guid Id { get; set; }
        public byte[]? NameBytes { get; private set; }
        public AccessorNameNested Nested { get; set; } = new();
    }

    public class AccessorNameNested
    {
        public string Name { get; set; } = "";
    }
#pragma warning restore EF9100

    #endregion

    protected TestSqlLoggerFactory TestSqlLoggerFactory
        => (TestSqlLoggerFactory)ListLoggerFactory;

    protected void ClearLog()
        => TestSqlLoggerFactory.Clear();

    protected void AssertSql(params string[] expected)
        => TestSqlLoggerFactory.AssertBaseline(expected);

    protected virtual Task Test(
        string sourceCode,
        Type dbContextType,
        DbContextOptions dbContextOptions,
        Action<string>? interceptorCodeAsserter = null,
        Action<List<PrecompiledQueryCodeGenerator.QueryPrecompilationError>>? precompilationErrorAsserter = null,
        [CallerMemberName] string callerName = "")
        => PrecompiledQueryTestHelpers.Test(
            sourceCode, dbContextOptions, dbContextType, interceptorCodeAsserter, precompilationErrorAsserter, TestOutputHelper!,
            AlwaysPrintGeneratedSources,
            callerName);

    protected virtual bool AlwaysPrintGeneratedSources
        => false;

    protected abstract PrecompiledQueryTestHelpers PrecompiledQueryTestHelpers { get; }

    protected override IServiceCollection AddServices(IServiceCollection serviceCollection)
        => base.AddServices(serviceCollection)
            .AddScoped<IQueryCompiler, NonCompilingQueryCompiler>();

    protected override string NonSharedStoreName
        => "AdHocPrecompiledQueryTest";
}

// Outside the test class so that the generated code refers to it by its simple name, which a runtime constant field can take
public static class _RuntimeConstantSource
{
    public static byte[] Value
        => [1];
}
