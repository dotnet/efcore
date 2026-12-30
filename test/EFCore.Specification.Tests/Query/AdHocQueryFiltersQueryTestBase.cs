// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Query;

public abstract class AdHocQueryFiltersQueryTestBase(NonSharedFixture fixture)
    : NonSharedModelTestBase(fixture), IClassFixture<NonSharedFixture>
{
    protected override string NonSharedStoreName
        => "AdHocQueryFiltersQueryTests";

    protected virtual void ClearLog()
    {
    }

    #region 8576

    [Fact]
    public virtual async Task Named_query_filters()
    {
        var contextFactory = await InitializeNonSharedTest<Context8576_NamedFilters>(seed: c => c.SeedAsync());
        using var context = contextFactory.CreateDbContext();

        var result = context.Entities.ToList();
        Assert.Single(result);
    }

    [Fact]
    public virtual async Task Named_query_filters_ignore_some()
    {
        var contextFactory = await InitializeNonSharedTest<Context8576_NamedFilters>(seed: c => c.SeedAsync());
        using var context = contextFactory.CreateDbContext();
        var result = context.Entities
            .IgnoreQueryFilters(["ActiveFilter", "NameFilter"])
            .ToList();
        Assert.Equal(2, result.Count);
    }

    [Fact]
    public virtual async Task Named_query_filters_ignore_with_nonconstant_filter_keys_throws()
    {
        var contextFactory = await InitializeNonSharedTest<Context8576_NamedFilters>(seed: c => c.SeedAsync());
        using var context = contextFactory.CreateDbContext();

        var query = EF.CompileQuery(
            (Context8576_NamedFilters context, string filterName)
                => context.Entities.IgnoreQueryFilters(new[] { filterName }));

        var exception = Assert.Throws<InvalidOperationException>(() => query(context, "ActiveFilter").ToList());
        Assert.Equal(
            CoreStrings.ArgumentNotConstant("filterKeys", nameof(EntityFrameworkQueryableExtensions.IgnoreQueryFilters)),
            exception.Message);
    }

    [Fact]
    public virtual async Task Named_query_filters_caching()
    {
        var cacheLog = new List<string>();
        var contextFactory = await InitializeNonSharedTest<Context8576_NamedFilters>(
            seed: c => c.SeedAsync(), onConfiguring: builder =>
            {
                builder.EnableSensitiveDataLogging();
                builder.LogTo(cacheLog.Add, filter: (eventid, _) => eventid.Name == CoreEventId.QueryCompilationStarting.Name);
            });

        using var context = contextFactory.CreateDbContext();

        _ = context.Entities
            .IgnoreQueryFilters(["ActiveFilter", "NameFilter"])
            .ToList();
        _ = context.Entities
            .IgnoreQueryFilters(["ActiveFilter", "NameFilter"])
            .ToList();
        _ = context.Entities
            .IgnoreQueryFilters(["NameFilter", "ActiveFilter"])
            .ToList();

        Assert.Equal(2, cacheLog.Count);
    }

    [Fact]
    public virtual async Task Named_query_filters_ignore_all()
    {
        var contextFactory = await InitializeNonSharedTest<Context8576_NamedFilters>(seed: c => c.SeedAsync());
        using var context = contextFactory.CreateDbContext();

        var result = context.Entities
            .IgnoreQueryFilters()
            .ToList();
        Assert.Equal(2, result.Count);
    }

    [Fact]
    public virtual async Task Named_query_filters_anonymous()
    {
        var contextFactory = await InitializeNonSharedTest<Context8576>(seed: c => c.SeedAsync());
        using var context = contextFactory.CreateDbContext();

        var result = context.Entities
            .ToList();
        Assert.Single(result);
    }

    [Fact]
    public virtual async Task Named_query_filters_anonymous_ignore()
    {
        var contextFactory = await InitializeNonSharedTest<Context8576>(seed: c => c.SeedAsync());
        using var context = contextFactory.CreateDbContext();

        var result = context.Entities
            .IgnoreQueryFilters()
            .ToList();
        Assert.Equal(2, result.Count);
    }

    [Fact]
    public virtual async Task Named_query_filters_combined()
    {
        var exception =
            await Assert.ThrowsAsync<InvalidOperationException>(async ()
                => await InitializeNonSharedTest<Context8576_Combined>(seed: c => c.SeedAsync()));
        Assert.Equal(exception.Message, CoreStrings.AnonymousAndNamedFiltersCombined);
    }

    [Fact]
    public virtual async Task Named_query_filters_overwriting()
    {
        var contextFactory = await InitializeNonSharedTest<Context8576_Overwriting>(seed: c => c.SeedAsync());
        using var context = contextFactory.CreateDbContext();

        var result = context.Entities.ToList();
        Assert.Single(result);
    }

    [Fact]
    public virtual async Task Named_query_filters_removing()
    {
        var contextFactory = await InitializeNonSharedTest<Context8576_Removing>(seed: c => c.SeedAsync());
        using var context = contextFactory.CreateDbContext();

        var result = context.Entities.ToList();
        Assert.Equal(2, result.Count);
    }

    protected class Context8576(DbContextOptions options) : DbContext(options)
    {
        protected readonly List<int> _ids = [1, 7];

        public DbSet<MyEntity8576> Entities
            => Set<MyEntity8576>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<MyEntity8576>().HasQueryFilter(x => !_ids.Contains(x.Id));

        public Task SeedAsync()
        {
            var e1 = new MyEntity8576 { Name = "Name1" };
            var e2 = new MyEntity8576 { Name = "Name2", IsDeleted = true };
            Entities.AddRange(e1, e2);
            return SaveChangesAsync();
        }

        public class MyEntity8576
        {
            public int Id { get; set; }
            public string Name { get; set; } = null!;
            public bool IsDeleted { get; set; }
            public bool IsDraft { get; set; }
        }
    }

    protected class Context8576_NamedFilters(DbContextOptions options) : Context8576(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<MyEntity8576>()
                .HasQueryFilter("NameFilter", x => x.Name.StartsWith("Name"))
                .HasQueryFilter("ActiveFilter", x => !x.IsDeleted)
                .HasQueryFilter("PublishedFilter", x => !x.IsDraft);
    }

    protected class Context8576_Combined(DbContextOptions options) : Context8576(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<MyEntity8576>().HasQueryFilter(x => !_ids.Contains(x.Id))
                .HasQueryFilter("NameFilter", x => x.Name.StartsWith("Name"))
                .HasQueryFilter("ActiveFilter", x => !x.IsDeleted)
                .HasQueryFilter("PublishedFilter", x => !x.IsDraft);
    }

    protected class Context8576_Overwriting(DbContextOptions options) : Context8576(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<MyEntity8576>()
                .HasQueryFilter("Filter1", x => !x.Name.StartsWith("Name"))
                .HasQueryFilter("Filter1", x => !x.IsDeleted);
    }

    protected class Context8576_Removing(DbContextOptions options) : Context8576(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<MyEntity8576>()
                .HasQueryFilter("Filter1", x => !x.Name.StartsWith("Name"))
                .HasQueryFilter("Filter1", null);
    }

    #endregion

    #region 10295

    [Fact]
    public virtual async Task Query_filter_with_contains_evaluates_correctly()
    {
        var contextFactory = await InitializeNonSharedTest<Context10295>(seed: c => c.SeedAsync());
        using var context = contextFactory.CreateDbContext();
        var result = context.Entities.ToList();
        Assert.Single(result);
    }

    protected class Context10295(DbContextOptions options) : DbContext(options)
    {
        private readonly List<int> _ids = [1, 7];

        public DbSet<MyEntity10295> Entities
            => Set<MyEntity10295>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<MyEntity10295>().HasQueryFilter(x => !_ids.Contains(x.Id));

        public Task SeedAsync()
        {
            var e1 = new MyEntity10295 { Name = "Name1" };
            var e2 = new MyEntity10295 { Name = "Name2" };
            Entities.AddRange(e1, e2);
            return SaveChangesAsync();
        }

        public class MyEntity10295
        {
            public int Id { get; set; }
            public string Name { get; set; } = null!;
        }
    }

    #endregion

    #region 10301

    [Fact]
    public virtual async Task MultiContext_query_filter_test()
    {
        var contextFactory = await InitializeNonSharedTest<FilterContext10301>(seed: c => c.SeedAsync());

        using var context = contextFactory.CreateDbContext();
        Assert.Empty(context.Blogs.ToList());

        context.Tenant = 1;
        Assert.Single(context.Blogs.ToList());

        context.Tenant = 2;
        Assert.Equal(2, context.Blogs.Count());
    }

    protected class FilterContextBase10301(DbContextOptions options) : DbContext(options)
    {
        public int Tenant { get; set; }

        public DbSet<Blog10301> Blogs
            => Set<Blog10301>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Blog10301>().HasQueryFilter(e => e.SomeValue == Tenant);

        public Task SeedAsync()
        {
            AddRange(
                new Blog10301 { SomeValue = 1 },
                new Blog10301 { SomeValue = 2 },
                new Blog10301 { SomeValue = 2 }
            );

            return SaveChangesAsync();
        }

        public class Blog10301
        {
            public int Id { get; set; }
            public int SomeValue { get; set; }
        }
    }

    protected class FilterContext10301(DbContextOptions options) : FilterContextBase10301(options);

    #endregion

    #region 12170

    [Fact]
    public virtual async Task Weak_entities_with_query_filter_subquery_flattening()
    {
        var contextFactory = await InitializeNonSharedTest<Context12170>();
        using var context = contextFactory.CreateDbContext();
        var result = context.Definitions.Any();

        Assert.False(result);
    }

    protected class Context12170(DbContextOptions options) : DbContext(options)
    {
        public virtual DbSet<Definition12170> Definitions
            => Set<Definition12170>();

        public virtual DbSet<DefinitionHistory12170> DefinitionHistories
            => Set<DefinitionHistory12170>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Definition12170>().HasQueryFilter(md => md.ChangeInfo.RemovedPoint.Timestamp == null);
            modelBuilder.Entity<Definition12170>().HasOne(h => h.LatestHistoryEntry).WithMany();
            modelBuilder.Entity<Definition12170>().HasMany(h => h.HistoryEntries).WithOne(h => h.Definition);

            modelBuilder.Entity<DefinitionHistory12170>().OwnsOne(h => h.EndedPoint);
        }

        [Owned]
        public class OptionalChangePoint12170
        {
            public int Value { get; set; }
            public DateTime? Timestamp { get; set; }
        }

        [Owned]
        public class MasterChangeInfo12170
        {
            public bool Exists { get; set; }
            public virtual OptionalChangePoint12170 RemovedPoint { get; set; } = null!;
        }

        public class DefinitionHistory12170
        {
            public int Id { get; set; }
            public int MacGuffinDefinitionID { get; set; }
            public virtual Definition12170? Definition { get; set; }
            public OptionalChangePoint12170 EndedPoint { get; set; } = null!;
        }

        public class Definition12170
        {
            public int Id { get; set; }
            public virtual MasterChangeInfo12170 ChangeInfo { get; set; } = null!;

            public virtual ICollection<DefinitionHistory12170> HistoryEntries { get; set; } = null!;
            public virtual DefinitionHistory12170? LatestHistoryEntry { get; set; }
            public int? LatestHistoryEntryID { get; set; }
        }
    }

    #endregion

    #region 13517

    [Fact]
    public virtual async Task Query_filter_with_pk_fk_optimization()
    {
        var contextFactory = await InitializeNonSharedTest<Context13517>(seed: c => c.SeedAsync());
        using var context = contextFactory.CreateDbContext();
        context.Entities.Select(s =>
            new Context13517.EntityDto13517
            {
                Id = s.Id,
                RefEntity = s.RefEntity == null
                    ? null
                    : new Context13517.RefEntityDto13517 { Id = s.RefEntity.Id, Public = s.RefEntity.Public },
                RefEntityId = s.RefEntityId
            }).Single(p => p.Id == 1);
    }

    protected class Context13517(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Entity13517> Entities
            => Set<Entity13517>();

        public DbSet<RefEntity13517> RefEntities
            => Set<RefEntity13517>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<RefEntity13517>().HasQueryFilter(f => f.Public);

        public Task SeedAsync()
        {
            var refEntity = new RefEntity13517 { Public = false };
            RefEntities.Add(refEntity);
            Entities.Add(new Entity13517 { RefEntity = refEntity });
            return SaveChangesAsync();
        }

        public class Entity13517
        {
            public int Id { get; set; }
            public int? RefEntityId { get; set; }
            public RefEntity13517? RefEntity { get; set; }
        }

        public class RefEntity13517
        {
            public int Id { get; set; }
            public bool Public { get; set; }
        }

        public class EntityDto13517
        {
            public int Id { get; set; }
            public int? RefEntityId { get; set; }
            public RefEntityDto13517? RefEntity { get; set; }
        }

        public class RefEntityDto13517
        {
            public int Id { get; set; }
            public bool Public { get; set; }
        }
    }

    #endregion

    #region 17253

    [Fact]
    public virtual async Task Self_reference_in_query_filter_works()
    {
        var contextFactory = await InitializeNonSharedTest<Context17253>(seed: c => c.SeedAsync());

        using (var context = contextFactory.CreateDbContext())
        {
            var query = context.EntitiesWithQueryFilterSelfReference.Where(e => e.Name != "Foo");
            var result = query.ToList();
        }

        using (var context = contextFactory.CreateDbContext())
        {
            var query = context.EntitiesReferencingEntityWithQueryFilterSelfReference.Where(e => e.Name != "Foo");
            var result = query.ToList();
        }
    }

    protected class Context17253(DbContextOptions options) : DbContext(options)
    {
        public DbSet<EntityWithQueryFilterSelfReference17253> EntitiesWithQueryFilterSelfReference
            => Set<EntityWithQueryFilterSelfReference17253>();

        public DbSet<EntityReferencingEntityWithQueryFilterSelfReference17253> EntitiesReferencingEntityWithQueryFilterSelfReference
            => Set<EntityReferencingEntityWithQueryFilterSelfReference17253>();

        public DbSet<EntityWithQueryFilterCycle17253_1> EntitiesWithQueryFilterCycle1
            => Set<EntityWithQueryFilterCycle17253_1>();

        public DbSet<EntityWithQueryFilterCycle17253_2> EntitiesWithQueryFilterCycle2
            => Set<EntityWithQueryFilterCycle17253_2>();

        public DbSet<EntityWithQueryFilterCycle17253_3> EntitiesWithQueryFilterCycle3
            => Set<EntityWithQueryFilterCycle17253_3>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<EntityWithQueryFilterSelfReference17253>().HasQueryFilter(e => EntitiesWithQueryFilterSelfReference.Any());
            modelBuilder.Entity<EntityReferencingEntityWithQueryFilterSelfReference17253>()
                .HasQueryFilter(e => Set<EntityWithQueryFilterSelfReference17253>().Any());

            modelBuilder.Entity<EntityWithQueryFilterCycle17253_1>().HasQueryFilter(e => EntitiesWithQueryFilterCycle2.Any());
            modelBuilder.Entity<EntityWithQueryFilterCycle17253_2>().HasQueryFilter(e => Set<EntityWithQueryFilterCycle17253_3>().Any());
            modelBuilder.Entity<EntityWithQueryFilterCycle17253_3>().HasQueryFilter(e => EntitiesWithQueryFilterCycle1.Any());
        }

        public Task SeedAsync()
        {
            EntitiesWithQueryFilterSelfReference.Add(
                new EntityWithQueryFilterSelfReference17253 { Name = "EntityWithQueryFilterSelfReference" });
            EntitiesReferencingEntityWithQueryFilterSelfReference.Add(
                new EntityReferencingEntityWithQueryFilterSelfReference17253
                {
                    Name = "EntityReferencingEntityWithQueryFilterSelfReference"
                });

            EntitiesWithQueryFilterCycle1.Add(new EntityWithQueryFilterCycle17253_1 { Name = "EntityWithQueryFilterCycle1_1" });
            EntitiesWithQueryFilterCycle2.Add(new EntityWithQueryFilterCycle17253_2 { Name = "EntityWithQueryFilterCycle2_1" });
            EntitiesWithQueryFilterCycle3.Add(new EntityWithQueryFilterCycle17253_3 { Name = "EntityWithQueryFilterCycle3_1" });

            return SaveChangesAsync();
        }

        public class EntityWithQueryFilterSelfReference17253
        {
            public int Id { get; set; }
            public string? Name { get; set; }
        }

        public class EntityReferencingEntityWithQueryFilterSelfReference17253
        {
            public int Id { get; set; }
            public string? Name { get; set; }
        }

        public class EntityWithQueryFilterCycle17253_1
        {
            public int Id { get; set; }
            public string Name { get; set; } = null!;
        }

        public class EntityWithQueryFilterCycle17253_2
        {
            public int Id { get; set; }
            public string Name { get; set; } = null!;
        }

        public class EntityWithQueryFilterCycle17253_3
        {
            public int Id { get; set; }
            public string Name { get; set; } = null!;
        }
    }

    #endregion

    #region 18510

    [Fact]
    public virtual async Task Invoke_inside_query_filter_gets_correctly_evaluated_during_translation()
    {
        var contextFactory = await InitializeNonSharedTest<Context18510>(seed: c => c.SeedAsync());
        using var context = contextFactory.CreateDbContext();
        context.TenantId = 1;

        var query1 = context.Entities.ToList();
        Assert.True(query1.All(x => x.TenantId == 1));

        context.TenantId = 2;
        var query2 = context.Entities.ToList();
        Assert.True(query2.All(x => x.TenantId == 2));
    }

    protected class Context18510(DbContextOptions options) : DbContext(options)
    {
        public DbSet<MyEntity18510> Entities
            => Set<MyEntity18510>();

        public int TenantId { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<MyEntity18510>().HasQueryFilter(x => x.Name != "Foo");

            var entityType = modelBuilder.Model.GetEntityTypes().Single(et => et.ClrType == typeof(MyEntity18510));
            var queryFilter = entityType.GetDeclaredQueryFilters().FirstOrDefault()!;
            Expression<Func<int>> tenantFunc = () => TenantId;
            var tenant = Expression.Invoke(tenantFunc);

            var efPropertyMethod = typeof(EF).GetTypeInfo().GetDeclaredMethod(nameof(EF.Property))!.MakeGenericMethod(typeof(int));
            var prm = queryFilter.Expression!.Parameters[0];
            var efPropertyMethodCall = Expression.Call(efPropertyMethod, prm, Expression.Constant("TenantId"));

            var updatedQueryFilter = Expression.Lambda(
                Expression.AndAlso(
                    queryFilter.Expression!.Body,
                    Expression.Equal(
                        efPropertyMethodCall,
                        tenant)),
                prm);

            if (queryFilter.IsAnonymous)
            {
                entityType.SetQueryFilter(updatedQueryFilter);
            }
            else
            {
                entityType.SetQueryFilter(queryFilter.Key, updatedQueryFilter);
            }
        }

        public Task SeedAsync()
        {
            var e1 = new MyEntity18510 { Name = "e1", TenantId = 1 };
            var e2 = new MyEntity18510 { Name = "e2", TenantId = 2 };
            var e3 = new MyEntity18510 { Name = "e3", TenantId = 2 };
            var e4 = new MyEntity18510 { Name = "Foo", TenantId = 2 };

            Entities.AddRange(e1, e2, e3, e4);
            return SaveChangesAsync();
        }

        public class MyEntity18510
        {
            public int Id { get; set; }
            public string? Name { get; set; }

            public int TenantId { get; set; }
        }
    }

    #endregion

    #region 18759

    [Fact]
    public virtual async Task Query_filter_with_null_constant()
    {
        var contextFactory = await InitializeNonSharedTest<Context18759>();
        using var context = contextFactory.CreateDbContext();
        var people = context.People.ToList();
    }

    protected class Context18759(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Person18759> People
            => Set<Person18759>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Person18759>().HasQueryFilter(p => p.UserDelete != null);

        public class Person18759
        {
            public int Id { get; set; }
            public User18759? UserDelete { get; set; }
        }

        public class User18759
        {
            public int Id { get; set; }
        }
    }

    #endregion

    #region 26428

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task IsDeleted_query_filter_with_conversion_to_int_works(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<Context26428>(seed: c => c.SeedAsync());
        using var context = contextFactory.CreateDbContext();

        var query = context.Suppliers.Include(s => s.Location).OrderBy(s => s.Name);

        var suppliers = async
            ? await query.ToListAsync()
            : query.ToList();

        Assert.Equal(4, suppliers.Count);
        Assert.Single(suppliers, e => e.Location != null);
    }

    protected class Context26428(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Supplier> Suppliers
            => Set<Supplier>();

        public DbSet<Location> Locations
            => Set<Location>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Supplier>().Property(s => s.IsDeleted).HasConversion<int>();
            modelBuilder.Entity<Supplier>().HasQueryFilter(s => !s.IsDeleted);

            modelBuilder.Entity<Location>().Property(l => l.IsDeleted).HasConversion<int>();
            modelBuilder.Entity<Location>().HasQueryFilter(l => !l.IsDeleted);
        }

        public Task SeedAsync()
        {
            var activeAddress = new Location { Address = "Active address", IsDeleted = false };
            var deletedAddress = new Location { Address = "Deleted address", IsDeleted = true };

            var activeSupplier1 = new Supplier
            {
                Name = "Active supplier 1",
                IsDeleted = false,
                Location = activeAddress
            };
            var activeSupplier2 = new Supplier
            {
                Name = "Active supplier 2",
                IsDeleted = false,
                Location = deletedAddress
            };
            var activeSupplier3 = new Supplier { Name = "Active supplier 3", IsDeleted = false };
            var deletedSupplier = new Supplier { Name = "Deleted supplier", IsDeleted = false };

            AddRange(activeAddress, deletedAddress);
            AddRange(activeSupplier1, activeSupplier2, activeSupplier3, deletedSupplier);

            return SaveChangesAsync();
        }
    }

    protected class Supplier
    {
        public Guid SupplierId { get; set; }
        public string Name { get; set; } = null!;
        public Location? Location { get; set; }
        public bool IsDeleted { get; set; }
    }

    protected class Location
    {
        public Guid LocationId { get; set; }
        public string Address { get; set; } = null!;
        public bool IsDeleted { get; set; }
    }

    #endregion

    #region 27163

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Group_by_multiple_aggregate_joining_different_tables(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<Context27163>();
        using var context = contextFactory.CreateDbContext();

        var query = context.Parents
            .GroupBy(x => new { })
            .Select(g => new
            {
                Test1 = g
                    .Select(x => x.Child1!.Value1)
                    .Distinct()
                    .Count(),
                Test2 = g
                    .Select(x => x.Child2!.Value2)
                    .Distinct()
                    .Count()
            });

        var orders = async
            ? await query.ToListAsync()
            : query.ToList();
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Group_by_multiple_aggregate_joining_different_tables_with_query_filter(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<Context27163>();
        using var context = contextFactory.CreateDbContext();

        var query = context.Parents
            .GroupBy(x => new { })
            .Select(g => new
            {
                Test1 = g
                    .Select(x => x.ChildFilter1!.Value1)
                    .Distinct()
                    .Count(),
                Test2 = g
                    .Select(x => x.ChildFilter2!.Value2)
                    .Distinct()
                    .Count()
            });

        var orders = async
            ? await query.ToListAsync()
            : query.ToList();
    }

    protected class Context27163(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Parent> Parents
            => Set<Parent>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<ChildFilter1>().HasQueryFilter(e => e.Filter1 == "Filter1");
            modelBuilder.Entity<ChildFilter2>().HasQueryFilter(e => e.Filter2 == "Filter2");
        }
    }

    public class Parent
    {
        public int Id { get; set; }
        public Child1? Child1 { get; set; }
        public Child2? Child2 { get; set; }
        public ChildFilter1? ChildFilter1 { get; set; }
        public ChildFilter2? ChildFilter2 { get; set; }
    }

    public class Child1
    {
        public int Id { get; set; }
        public string Value1 { get; set; } = null!;
    }

    public class Child2
    {
        public int Id { get; set; }
        public string Value2 { get; set; } = null!;
    }

    public class ChildFilter1
    {
        public int Id { get; set; }
        public string Filter1 { get; set; } = null!;
        public string Value1 { get; set; } = null!;
    }

    public class ChildFilter2
    {
        public int Id { get; set; }
        public string Filter2 { get; set; } = null!;
        public string Value2 { get; set; } = null!;
    }

    #endregion

    #region 35111

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Query_filter_with_context_accessor_with_constant(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<Context35111>();
        using var context = contextFactory.CreateDbContext();

        var data = async
            ? await context.Set<FooBar35111>().ToListAsync()
            : context.Set<FooBar35111>().ToList();
    }

    protected class Context35111(DbContextOptions options) : DbContext(options)
    {
        public int Foo { get; set; }
        public long? Bar { get; set; }
        public List<long> Baz { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<FooBar35111>()
                .HasQueryFilter(e =>
                    Foo == 1
                        ? Baz.Contains(e.Bar)
                        : e.Bar == Bar);
    }

    public class FooBar35111
    {
        public long Id { get; set; }
        public long Bar { get; set; }
    }

    #endregion

    #region 38132

    [Fact]
    public virtual async Task Query_filter_with_primary_constructor_parameter()
    {
        var contextFactory = await InitializeNonSharedTest<Context38132>(
            addServices: s =>
            {
                s.AddSingleton(
                    typeof(Guid),
                    new Guid("00000001-0000-0000-0000-000000000001"));
                return s;
            },
            usePooling: false);
        using var context = contextFactory.CreateDbContext();

        var result = context.Set<Entity38132>().ToList();
        Assert.Empty(result);
    }

    protected class Context38132(DbContextOptions options, Guid tenantId) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Entity38132>()
                .HasQueryFilter(e => e.TenantId == tenantId);
    }

    public class Entity38132
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public Guid TenantId { get; set; }
    }

    #endregion

    #region 38151

    [Fact]
    public virtual async Task Query_filter_with_EF_Constant_over_context_property()
    {
        var contextFactory = await InitializeNonSharedTest<Context38151_Constant>(seed: c => c.SeedAsync());
        using var context = contextFactory.CreateDbContext();

        ClearLog();

        Assert.Equal([1, 2], context.Set<Entity38151>().OrderBy(e => e.Id).Select(e => e.Id).ToList());
    }

    [Fact]
    public virtual async Task Query_filter_with_EF_Constant_literal_throws()
    {
        var contextFactory = await InitializeNonSharedTest<Context38151_ConstantLiteral>();
        using var context = contextFactory.CreateDbContext();

        var message = Assert.Throws<InvalidOperationException>(() => context.Set<Entity38151>().ToList()).Message;
        Assert.Equal(CoreStrings.EFMethodNotSupportedInCompiledQueries("EF.Constant<T>"), message);
    }

    protected class Context38151_Constant(DbContextOptions options) : Context38151(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Entity38151>()
                .HasQueryFilter(e => e.TenantId == EF.Constant(TenantId));
    }

    protected class Context38151_ConstantLiteral(DbContextOptions options) : Context38151(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Entity38151>()
                .HasQueryFilter(e => e.TenantId == EF.Constant(1));
    }

    [Fact]
    public virtual async Task Query_filter_with_EF_Parameter_over_context_property()
    {
        var contextFactory = await InitializeNonSharedTest<Context38151_Parameter>(seed: c => c.SeedAsync());
        using var context = contextFactory.CreateDbContext();

        ClearLog();

        Assert.Equal([1, 2], context.Set<Entity38151>().OrderBy(e => e.Id).Select(e => e.Id).ToList());
    }

    [Fact]
    public virtual async Task Query_filter_with_EF_Parameter_literal_throws()
    {
        var contextFactory = await InitializeNonSharedTest<Context38151_ParameterLiteral>();
        using var context = contextFactory.CreateDbContext();

        var message = Assert.Throws<InvalidOperationException>(() => context.Set<Entity38151>().ToList()).Message;
        Assert.Equal(CoreStrings.EFMethodNotSupportedInCompiledQueries("EF.Parameter<T>"), message);
    }

    protected class Context38151_Parameter(DbContextOptions options) : Context38151(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Entity38151>()
                .HasQueryFilter(e => e.TenantId == EF.Parameter(TenantId));
    }

    protected class Context38151_ParameterLiteral(DbContextOptions options) : Context38151(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Entity38151>()
                .HasQueryFilter(e => e.TenantId == EF.Parameter(1));
    }

    protected abstract class Context38151(DbContextOptions options) : DbContext(options)
    {
        public int TenantId { get; set; } = 1;

        public Task SeedAsync()
        {
            AddRange(
                new Entity38151 { TenantId = 1 },
                new Entity38151 { TenantId = 1 },
                new Entity38151 { TenantId = 2 });

            return SaveChangesAsync();
        }
    }

    public class Entity38151
    {
        public int Id { get; set; }
        public int TenantId { get; set; }
    }

    #endregion
}
