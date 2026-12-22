// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Data;
using Microsoft.EntityFrameworkCore.Diagnostics.Internal;

namespace Microsoft.EntityFrameworkCore.Query;

public abstract class AdHocQuerySplittingQueryTestBase(NonSharedFixture fixture)
    : NonSharedModelTestBase(fixture), IClassFixture<NonSharedFixture>
{
    protected override string NonSharedStoreName
        => "AdHocQuerySplittingQueryTests";

    protected TestSqlLoggerFactory TestSqlLoggerFactory
        => (TestSqlLoggerFactory)ListLoggerFactory;

    protected void ClearLog()
        => TestSqlLoggerFactory.Clear();

    protected void AssertSql(params string[] expected)
        => TestSqlLoggerFactory.AssertBaseline(expected);

    protected abstract DbContextOptionsBuilder SetQuerySplittingBehavior(
        DbContextOptionsBuilder optionsBuilder,
        QuerySplittingBehavior splittingBehavior);

    protected abstract DbContextOptionsBuilder ClearQuerySplittingBehavior(DbContextOptionsBuilder optionsBuilder);

    #region 21355

    [Fact]
    public virtual async Task Can_configure_SingleQuery_at_context_level()
    {
        var contextFactory = await InitializeNonSharedTest<Context21355>(
            seed: c => c.SeedAsync(),
            onConfiguring: o => SetQuerySplittingBehavior(o, QuerySplittingBehavior.SingleQuery));

        using (var context = contextFactory.CreateDbContext())
        {
            var result = context.Parents.Include(p => p.Children1).ToList();
        }

        using (var context = contextFactory.CreateDbContext())
        {
            var result = context.Parents.Include(p => p.Children1).AsSplitQuery().ToList();
        }

        using (var context = contextFactory.CreateDbContext())
        {
            context.Parents.Include(p => p.Children1).Include(p => p.Children2).ToList();
        }
    }

    [Fact]
    public virtual async Task Can_configure_SplitQuery_at_context_level()
    {
        var contextFactory = await InitializeNonSharedTest<Context21355>(
            seed: c => c.SeedAsync(),
            onConfiguring: o => SetQuerySplittingBehavior(o, QuerySplittingBehavior.SplitQuery));

        using (var context = contextFactory.CreateDbContext())
        {
            var result = context.Parents.Include(p => p.Children1).ToList();
        }

        using (var context = contextFactory.CreateDbContext())
        {
            var result = context.Parents.Include(p => p.Children1).AsSingleQuery().ToList();
        }

        using (var context = contextFactory.CreateDbContext())
        {
            context.Parents.Include(p => p.Children1).Include(p => p.Children2).ToList();
        }
    }

    [Fact]
    public virtual async Task Unconfigured_query_splitting_behavior_throws_a_warning()
    {
        var contextFactory = await InitializeNonSharedTest<Context21355>(
            seed: c => c.SeedAsync(),
            onConfiguring: o => ClearQuerySplittingBehavior(o));

        using (var context = contextFactory.CreateDbContext())
        {
            context.Parents.Include(p => p.Children1).Include(p => p.Children2).AsSplitQuery().ToList();
        }

        using (var context = contextFactory.CreateDbContext())
        {
            Assert.Contains(
                RelationalResources.LogMultipleCollectionIncludeWarning(new TestLogger<TestRelationalLoggingDefinitions>())
                    .GenerateMessage(),
                Assert.Throws<InvalidOperationException>(() => context.Parents.Include(p => p.Children1).Include(p => p.Children2).ToList())
                    .Message);
        }
    }

    [Fact]
    public virtual async Task Using_AsSingleQuery_without_context_configuration_does_not_throw_warning()
    {
        var contextFactory = await InitializeNonSharedTest<Context21355>(seed: c => c.SeedAsync());
        using var context = contextFactory.CreateDbContext();
        context.Parents.Include(p => p.Children1).Include(p => p.Children2).AsSingleQuery().ToList();
    }

    [Fact]
    public virtual async Task SplitQuery_disposes_inner_data_readers()
    {
        var contextFactory = await InitializeNonSharedTest<Context21355>(seed: c => c.SeedAsync());

        ((RelationalTestStore)contextFactory.TestStore).CloseConnection();

        using (var context = contextFactory.CreateDbContext())
        {
            context.Parents.Include(p => p.Children1).Include(p => p.Children2).AsSplitQuery().ToList();

            Assert.Equal(ConnectionState.Closed, context.Database.GetDbConnection().State);
        }

        using (var context = contextFactory.CreateDbContext())
        {
            await context.Parents.Include(p => p.Children1).Include(p => p.Children2).AsSplitQuery().ToListAsync();

            Assert.Equal(ConnectionState.Closed, context.Database.GetDbConnection().State);
        }

        using (var context = contextFactory.CreateDbContext())
        {
            context.Parents.Include(p => p.Children1).Include(p => p.Children2).OrderBy(e => e.Id).AsSplitQuery().Single();

            Assert.Equal(ConnectionState.Closed, context.Database.GetDbConnection().State);
        }

        using (var context = contextFactory.CreateDbContext())
        {
            await context.Parents.Include(p => p.Children1).Include(p => p.Children2).OrderBy(e => e.Id).AsSplitQuery().SingleAsync();

            Assert.Equal(ConnectionState.Closed, context.Database.GetDbConnection().State);
        }
    }

    protected class Context21355(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Parent> Parents { get; set; } = null!;

        public async Task SeedAsync()
        {
            Add(new Parent { Id = "Parent1", Children1 = [new Child(), new Child()] });
            await SaveChangesAsync();
        }

        public class Parent
        {
            public string Id { get; set; } = null!;
            public List<Child> Children1 { get; set; } = null!;
            public List<AnotherChild> Children2 { get; set; } = null!;
        }

        public class Child
        {
            public int Id { get; set; }
            public string ParentId { get; set; } = null!;
            public Parent Parent { get; set; } = null!;
        }

        public class AnotherChild
        {
            public int Id { get; set; }
            public string ParentId { get; set; } = null!;
            public Parent Parent { get; set; } = null!;
        }
    }

    #endregion

    #region 25225

    [Fact]
    public virtual async Task Can_query_with_nav_collection_in_projection_with_split_query_in_parallel_async()
    {
        var (context1, context2) = await CreateTwoContext25225();
        ClearLog();
        var task1 = QueryAsync(context1, Context25225.Parent1Id, Context25225.Collection1Id);
        var task2 = QueryAsync(context2, Context25225.Parent2Id, Context25225.Collection2Id);
        await Task.WhenAll(task1, task2);

        static async Task QueryAsync(Context25225 context, Guid parentId, Guid collectionId)
        {
            for (var i = 0; i < 100; i++)
            {
                var parent = await SelectParent25225(context, parentId).SingleAsync();
                AssertParent25225(parentId, collectionId, parent);
            }
        }
    }

    [Fact]
    public virtual async Task Can_query_with_nav_collection_in_projection_with_split_query_in_parallel_sync()
    {
        var (context1, context2) = await CreateTwoContext25225();
        ClearLog();
        var task1 = Task.Run(() => Query(context1, Context25225.Parent1Id, Context25225.Collection1Id));
        var task2 = Task.Run(() => Query(context2, Context25225.Parent2Id, Context25225.Collection2Id));
        await Task.WhenAll(task1, task2);

        static void Query(Context25225 context, Guid parentId, Guid collectionId)
        {
            for (var i = 0; i < 10; i++)
            {
                var parent = SelectParent25225(context, parentId).Single();
                AssertParent25225(parentId, collectionId, parent);
            }
        }
    }

    private async Task<(Context25225 First, Context25225 Second)> CreateTwoContext25225()
    {
        var factory = await CreateContext25225Async();
        var context1 = factory.CreateDbContext();
        var context2 = factory.CreateDbContext();

        // Can't run in parallel with the same connection instance. Issue #22921
        Assert.NotSame(context1.Database.GetDbConnection(), context2.Database.GetDbConnection());

        return (context1, context2);
    }

    private async Task<ContextFactory<Context25225>> CreateContext25225Async()
        => await InitializeNonSharedTest<Context25225>(
            seed: c => c.SeedAsync(),
            onConfiguring: o => SetQuerySplittingBehavior(o, QuerySplittingBehavior.SplitQuery),
            createTestStore: CreateTestStore25225);

    protected virtual TestStore CreateTestStore25225()
    {
        var testStore = (RelationalTestStore)base.CreateTestStore();
        testStore.UseConnectionString = true;
        return testStore;
    }

    private static IQueryable<Context25225.ParentViewModel> SelectParent25225(Context25225 context, Guid parentId)
        => context
            .Parents
            .Where(x => x.Id == parentId)
            .Select(p => new Context25225.ParentViewModel
            {
                Id = p.Id,
                Collection = p
                    .Collection
                    .Select(c => new Context25225.CollectionViewModel
                    {
                        Id = c.Id,
                        ParentId = c.ParentId,
                    })
                    .ToArray()
            });

    private static void AssertParent25225(Guid expectedParentId, Guid expectedCollectionId, Context25225.ParentViewModel actualParent)
    {
        Assert.Equal(expectedParentId, actualParent.Id);
        Assert.Collection(
            actualParent.Collection,
            c => Assert.Equal(expectedCollectionId, c.Id)
        );
    }

    protected class Context25225(DbContextOptions options) : DbContext(options)
    {
        public static readonly Guid Parent1Id = new("d6457b52-690a-419e-8982-a1a8551b4572");
        public static readonly Guid Parent2Id = new("e79c82f4-3ae7-4c65-85db-04e08cba6fa7");
        public static readonly Guid Collection1Id = new("7ce625fb-863d-41b3-b42e-e4e4367f7548");
        public static readonly Guid Collection2Id = new("d347bbd5-003a-441f-a148-df8ab8ac4a29");
        public DbSet<Parent> Parents { get; set; } = null!;

        public async Task SeedAsync()
        {
            var parent1 = new Parent { Id = Parent1Id, Collection = [new() { Id = Collection1Id, }] };
            var parent2 = new Parent { Id = Parent2Id, Collection = [new() { Id = Collection2Id, }] };
            AddRange(parent1, parent2);
            await SaveChangesAsync();
        }

        public class Parent
        {
            public Guid Id { get; set; }
            public ICollection<Collection> Collection { get; set; } = null!;
        }

        public class Collection
        {
            public Guid Id { get; set; }
            public Guid ParentId { get; set; }
            public Parent Parent { get; set; } = null!;
        }

        public class ParentViewModel
        {
            public Guid Id { get; set; }
            public ICollection<CollectionViewModel> Collection { get; set; } = null!;
        }

        public class CollectionViewModel
        {
            public Guid Id { get; set; }
            public Guid ParentId { get; set; }
        }
    }

    #endregion

    #region 25400

    [Theory, InlineData(true), InlineData(false)]
    public virtual async Task NoTracking_split_query_creates_only_required_instances(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<Context25400>(
            seed: c => c.SeedAsync(),
            onConfiguring: o => SetQuerySplittingBehavior(o, QuerySplittingBehavior.SplitQuery));

        using var context = contextFactory.CreateDbContext();
        Context25400.Test.ConstructorCallCount = 0;

        var query = context.Set<Context25400.Test>().AsNoTracking().OrderBy(e => e.Id);
        var test = async
            ? await query.FirstOrDefaultAsync()
            : query.FirstOrDefault();

        Assert.Equal(1, Context25400.Test.ConstructorCallCount);
    }

    // Protected so that it can be used by inheriting tests, and so that things like unused setters are not removed.
    protected class Context25400(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Test> Tests { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Test>().HasKey(e => e.Id);

        public async Task SeedAsync()
        {
            Tests.Add(new Test(15));

            await SaveChangesAsync();
        }

        public class Test
        {
            public static int ConstructorCallCount;

            public Test()
                => ++ConstructorCallCount;

            public Test(int value)
                => Value = value;

            public int Id { get; set; }
            public int Value { get; set; }
        }
    }

    #endregion

    #region 33826

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public virtual async Task Split_include_collection_throws_for_orphan_child_rows_after_concurrent_insert(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<Context33826>(
            seed: c => c.SeedAsync(),
            onConfiguring: o => SetQuerySplittingBehavior(o, QuerySplittingBehavior.SplitQuery),
            createTestStore: CreateTestStore33826);

        Context33826.ConcurrentContextFactory = contextFactory.CreateDbContext;
        try
        {
            // A concurrent, unrelated Blog(15, 3) with a child is inserted while Blog(20, 1) is materialized. Because the parent
            // query already returned its rows without Blog(15, 3), that blog's child appears in the split-include stream as an
            // orphan row that correlates to no parent. Rather than silently dropping child collections (as before #33826), the
            // materializer detects the leftover child rows once every parent has been processed and throws.
            Context33826.InsertConcurrentEntity = true;
            ClearLog();

            using var context = contextFactory.CreateDbContext();
            var query = context.Blogs
                .Include(b => b.Posts)
                .AsSplitQuery()
                .OrderByDescending(b => b.Id)
                .ThenByDescending(b => b.SecondId);

            if (async)
            {
                await Assert.ThrowsAsync<DbQueryConcurrencyException>(() => query.ToListAsync());
            }
            else
            {
                Assert.Throws<DbQueryConcurrencyException>(() => query.ToList());
            }
        }
        finally
        {
            Context33826.InsertConcurrentEntity = false;
            Context33826.ConcurrentContextFactory = null;
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public virtual async Task Split_include_collection_not_dropped_when_other_parent_made_childless_concurrently(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<Context33826>(
            seed: c => c.SeedAsync(),
            onConfiguring: o => SetQuerySplittingBehavior(o, QuerySplittingBehavior.SplitQuery),
            createTestStore: CreateTestStore33826);

        Context33826.ConcurrentContextFactory = contextFactory.CreateDbContext;
        try
        {
            // While Blog(20, 1) is materialized, all children of Blog(10, 2) are deleted, making it childless in the child
            // stream. Blog(20, 1) must still keep its children and Blog(10, 2) ends up with an empty collection - no exception.
            Context33826.DeleteOtherParentsChildren = true;
            ClearLog();

            using var context = contextFactory.CreateDbContext();
            var query = context.Blogs
                .Include(b => b.Posts)
                .AsSplitQuery()
                .OrderByDescending(b => b.Id)
                .ThenByDescending(b => b.SecondId);

            var blogs = async
                ? await query.ToListAsync()
                : query.ToList();

            var byKey = blogs.ToDictionary(b => (b.Id, b.SecondId));
            Assert.Equal(["C", "D"], byKey[(20, 1)].Posts.OrderBy(p => p.Name).Select(p => p.Name));
            Assert.Empty(byKey[(10, 2)].Posts);
        }
        finally
        {
            Context33826.DeleteOtherParentsChildren = false;
            Context33826.ConcurrentContextFactory = null;
        }
    }

    protected virtual TestStore CreateTestStore33826()
    {
        var testStore = (RelationalTestStore)CreateTestStore();
        testStore.UseConnectionString = true;
        return testStore;
    }

    protected class Context33826(DbContextOptions options) : DbContext(options)
    {
        public static Func<Context33826>? ConcurrentContextFactory { get; set; }
        public static bool InsertConcurrentEntity { get; set; }
        public static bool DeleteOtherParentsChildren { get; set; }

        public DbSet<Blog33826> Blogs { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Blog33826>(b =>
            {
                b.HasKey(e => new { e.Id, e.SecondId });
                b.Property(e => e.Id).ValueGeneratedNever();
                b.Property(e => e.SecondId).ValueGeneratedNever();
                b.HasMany(e => e.Posts).WithOne().HasForeignKey(e => new { e.BlogId, e.BlogSecondId });
            });
            modelBuilder.Entity<Post33826>(p =>
            {
                p.HasKey(e => new { e.Id, e.SecondId });
                p.Property(e => e.Id).ValueGeneratedNever();
                p.Property(e => e.SecondId).ValueGeneratedNever();
            });
        }

        public Task SeedAsync()
        {
            Blogs.AddRange(
                new Blog33826(10, 2, [new Post33826(1, 2, "A"), new Post33826(2, 2, "B")]),
                new Blog33826(20, 1, [new Post33826(3, 1, "C"), new Post33826(4, 1, "D")]));

            return SaveChangesAsync();
        }
    }

    protected class Blog33826
    {
        public Blog33826(int id, int secondId, IEnumerable<Post33826> posts)
        {
            Id = id;
            SecondId = secondId;
            Posts = posts.ToList();
        }

        // EF materialization constructor - used to inject a concurrent modification at a deterministic point.
        private Blog33826(int id, int secondId)
        {
            Id = id;
            SecondId = secondId;

            if (id == 20 && secondId == 1)
            {
                if (Context33826.InsertConcurrentEntity)
                {
                    Context33826.InsertConcurrentEntity = false;

                    using var context = Context33826.ConcurrentContextFactory!();
                    context.Blogs.Add(new Blog33826(15, 3, [new Post33826(5, 3, "Concurrent")]));
                    context.SaveChanges();
                }

                if (Context33826.DeleteOtherParentsChildren)
                {
                    Context33826.DeleteOtherParentsChildren = false;

                    using var context = Context33826.ConcurrentContextFactory!();
                    context.Set<Post33826>().Where(p => p.BlogId == 10 && p.BlogSecondId == 2).ExecuteDelete();
                }
            }
        }

        public int Id { get; private init; }
        public int SecondId { get; private init; }
        public List<Post33826> Posts { get; private init; } = [];
    }

    protected class Post33826(int id, int secondId, string name)
    {
        public int Id { get; private init; } = id;
        public int SecondId { get; private init; } = secondId;
        public string Name { get; private init; } = name;
        public int BlogId { get; private set; }
        public int BlogSecondId { get; private set; }
    }

    #endregion

    #region 34728

    [Theory, InlineData(true), InlineData(false)]
    public virtual async Task NoTrackingWithIdentityResolution_split_query_basic(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<Context34728>(
            onConfiguring: o => SetQuerySplittingBehavior(o, QuerySplittingBehavior.SplitQuery));

        using var context = contextFactory.CreateDbContext();
        var query = context.Set<Context34728.Blog>()
            .AsNoTrackingWithIdentityResolution()
            .Select(blog => new { blog.Id, Posts = blog.Posts.Select(blogPost => new { blogPost.Id, blogPost.Author }).ToList() });

        var test = async
            ? await query.ToListAsync()
            : query.ToList();
    }

    [Theory, InlineData(true), InlineData(false)]
    public virtual async Task NoTrackingWithIdentityResolution_split_query_complex(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<Context34728>(
            onConfiguring: o => SetQuerySplittingBehavior(o, QuerySplittingBehavior.SplitQuery));

        using var context = contextFactory.CreateDbContext();
        var query = context.Set<Context34728.Blog>()
            .AsNoTrackingWithIdentityResolution()
            .Select(blog => new
            {
                blog.Id,
                Posts = blog.Posts.Select(blogPost => new { blogPost.Id, blogPost.Author }).ToList(),
                Posts2 = blog.Posts.Select(x => new
                {
                    x.Id,
                    Tags = x.Tags.Select(xx => new
                    {
                        xx.Id,
                        xx.Name,
                        xx.Name.Length
                    }).ToList()
                }).ToList()
            });

        var test = async
            ? await query.ToListAsync()
            : query.ToList();
    }

    protected class Context34728(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Blog> Tests { get; set; } = null!;

        public sealed class Blog
        {
            public long Id { get; set; }
            public string Name { get; set; } = null!;
            public ISet<BlogPost> Posts { get; set; } = new HashSet<BlogPost>();
        }

        public sealed class BlogPost
        {
            public long Id { get; set; }
            public WebAccount Author { get; set; } = null!;
            public List<Tag> Tags { get; set; } = null!;
        }

        public sealed class WebAccount
        {
            public long Id { get; set; }
        }

        public sealed class Tag
        {
            public int Id { get; set; }
            public string Name { get; set; } = null!;
        }
    }

    #endregion

    #region 38700

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Split_query_with_inline_collection_Max_over_related_columns(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<Context38700>(
            seed: c => c.SeedAsync(),
            onConfiguring: Configure38700);

        using var context = contextFactory.CreateDbContext();

        // Same shape as #38700 comment (jk-aau): Max over an inline array of related DateTimes,
        // combined with AsSplitQuery + Skip/Take. On providers without GREATEST (e.g. SQL Server
        // compat < 160), this becomes VALUES + MAX and hits the PruneValues column-registration bug.
        var query = context.Parents
            .OrderBy(p => p.Id)
            .Select(p => new
            {
                p.Id,
                Children = p.Children.Select(c => c.Id).ToList(),
                LatestModified = new[]
                {
                    p.ModifiedAt,
                    p.Address!.ModifiedAt,
                    p.Children.Max(c => c.ModifiedAt)
                }.Max()
            })
            .AsSplitQuery()
            .Skip(0)
            .Take(50);

        var results = async
            ? await query.ToListAsync()
            : query.ToList();

        Assert.Single(results);
        Assert.Single(results[0].Children);
        Assert.Equal(new DateTime(2024, 3, 1), results[0].LatestModified);
    }

    protected virtual void Configure38700(DbContextOptionsBuilder optionsBuilder)
        => SetQuerySplittingBehavior(optionsBuilder, QuerySplittingBehavior.SplitQuery);

    protected class Context38700(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Parent38700> Parents
            => Set<Parent38700>();

        public Task SeedAsync()
        {
            Parents.Add(
                new Parent38700
                {
                    ModifiedAt = new DateTime(2024, 1, 1),
                    Address = new Address38700 { ModifiedAt = new DateTime(2024, 2, 1) },
                    Children = [new Child38700 { ModifiedAt = new DateTime(2024, 3, 1) }]
                });

            return SaveChangesAsync();
        }

        public class Parent38700
        {
            public int Id { get; set; }
            public DateTime ModifiedAt { get; set; }
            public Address38700? Address { get; set; }
            public List<Child38700> Children { get; set; } = [];
        }

        public class Address38700
        {
            public int Id { get; set; }
            public int ParentId { get; set; }
            public DateTime ModifiedAt { get; set; }
        }

        public class Child38700
        {
            public int Id { get; set; }
            public int ParentId { get; set; }
            public DateTime ModifiedAt { get; set; }
        }
    }

    #endregion

    #region 39206

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Split_query_paging_with_non_unique_ordering_and_reference_navigation_in_projection(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<Context39206>(
            seed: c => c.SeedAsync(),
            onConfiguring: o => SetQuerySplittingBehavior(o, QuerySplittingBehavior.SplitQuery));

        using var context = contextFactory.CreateDbContext();

        // All parents have the same Name, so the page is only deterministic if the key is part of the
        // ordering in the subquery that applies Skip/Take (the reference navigation forces that subquery).
        var query = context.Parents
            .Select(p => new
            {
                p.Id,
                p.Name,
                LocationName = p.Location.Name,
                ChildIds = p.Children.Select(c => c.Id).ToList()
            })
            .OrderBy(x => x.Name)
            .Skip(1)
            .Take(2);

        var results = async
            ? await query.ToListAsync()
            : query.ToList();

        Assert.Equal(2, results.Count);
        foreach (var result in results)
        {
            Assert.Equal(Context39206.ExpectedChildIds(result.Id), result.ChildIds.Order());
        }
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Split_query_paging_with_non_unique_ordering_and_reference_include(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<Context39206>(
            seed: c => c.SeedAsync(),
            onConfiguring: o => SetQuerySplittingBehavior(o, QuerySplittingBehavior.SplitQuery));

        using var context = contextFactory.CreateDbContext();

        var query = context.Parents
            .Include(p => p.Location)
            .Include(p => p.Children)
            .OrderBy(p => p.Name)
            .Skip(1)
            .Take(2);

        var results = async
            ? await query.ToListAsync()
            : query.ToList();

        Assert.Equal(2, results.Count);
        foreach (var result in results)
        {
            Assert.NotNull(result.Location);
            Assert.Equal(Context39206.ExpectedChildIds(result.Id), result.Children.Select(c => c.Id).Order());
        }
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Split_query_paging_with_non_unique_ordering_and_distinct_before_reference_and_collection_includes(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<Context39206>(
            seed: c => c.SeedAsync(),
            onConfiguring: o => SetQuerySplittingBehavior(o, QuerySplittingBehavior.SplitQuery));

        using var context = contextFactory.CreateDbContext();

        var query = context.Parents
            .OrderBy(p => p.Name)
            .Skip(1)
            .Take(2)
            .Distinct()
            .Include(p => p.Location)
            .Include(p => p.Children);

        var results = async
            ? await query.ToListAsync()
            : query.ToList();

        Assert.Equal(2, results.Count);
        foreach (var result in results)
        {
            Assert.NotNull(result.Location);
            Assert.Equal(Context39206.ExpectedChildIds(result.Id), result.Children.Select(c => c.Id).Order());
        }
    }

    protected class Context39206(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Parent39206> Parents
            => Set<Parent39206>();

        public static IEnumerable<int> ExpectedChildIds(int parentId)
            => [parentId * 10 + 1, parentId * 10 + 2];

        public Task SeedAsync()
        {
            for (var i = 1; i <= 4; i++)
            {
                Parents.Add(
                    new Parent39206
                    {
                        Id = i,
                        Name = "Same",
                        Location = new Location39206 { Id = i, Name = "Location " + i },
                        Children = ExpectedChildIds(i).Select(id => new Child39206 { Id = id }).ToList()
                    });
            }

            return SaveChangesAsync();
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Parent39206>().Property(p => p.Id).ValueGeneratedNever();
            modelBuilder.Entity<Location39206>().Property(l => l.Id).ValueGeneratedNever();
            modelBuilder.Entity<Child39206>().Property(c => c.Id).ValueGeneratedNever();
        }

        public class Parent39206
        {
            public int Id { get; set; }
            public string Name { get; set; } = null!;
            public int LocationId { get; set; }
            public Location39206 Location { get; set; } = null!;
            public List<Child39206> Children { get; set; } = [];
        }

        public class Location39206
        {
            public int Id { get; set; }
            public string Name { get; set; } = null!;
        }

        public class Child39206
        {
            public int Id { get; set; }
        }
    }

    #endregion

    #region 38660

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public virtual async Task To_one_join_with_keyless_inner_preserves_outer_collection_identifiers(bool async, bool splitQuery)
    {
        var contextFactory = await InitializeNonSharedTest<Context38660>(seed: c => c.SeedAsync());

        using var context = contextFactory.CreateDbContext();
        var pivot = context.TaxesA
            .Select(t => new Context38660.TaxRow
            {
                OrderId = t.OrderId,
                LineNo = t.LineNo,
                Kind = t.Kind,
            })
            .Concat(
                context.TaxesB.Select(t => new Context38660.TaxRow
                {
                    OrderId = t.OrderId,
                    LineNo = t.LineNo,
                    Kind = t.Kind,
                }));

        var query = context.Orders.Select(o => new Context38660.OrderDto
        {
            Lines = o.Lines.Select(l => new Context38660.LineDto
            {
                LineNo = l.LineNo,
                Tax = pivot
                    .Where(r => r.OrderId == l.OrderId && r.LineNo == l.LineNo)
                    .Select(r => new Context38660.TaxDto { Kind = r.Kind })
                    .FirstOrDefault(),
            }).ToList(),
        });

        query = splitQuery ? query.AsSplitQuery() : query.AsSingleQuery();
        var result = async ? await query.SingleAsync() : query.Single();

        Assert.Collection(
            result.Lines.OrderBy(l => l.LineNo),
            line =>
            {
                Assert.Equal(1, line.LineNo);
                Assert.Equal(10, line.Tax!.Kind);
            },
            line =>
            {
                Assert.Equal(2, line.LineNo);
                Assert.Equal(20, line.Tax!.Kind);
            });
    }

    protected class Context38660(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Order> Orders { get; set; } = null!;
        public DbSet<TaxA> TaxesA { get; set; } = null!;
        public DbSet<TaxB> TaxesB { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Order>().Property(o => o.Id).ValueGeneratedNever();
            modelBuilder.Entity<OrderLine>().HasKey(l => new { l.OrderId, l.LineNo });
            modelBuilder.Entity<Order>().HasMany(o => o.Lines).WithOne().HasForeignKey(l => l.OrderId);
        }

        public Task SeedAsync()
        {
            Add(
                new Order
                {
                    Id = 1,
                    Lines =
                    [
                        new OrderLine { OrderId = 1, LineNo = 1 },
                        new OrderLine { OrderId = 1, LineNo = 2 },
                    ],
                });
            Add(new TaxA { OrderId = 1, LineNo = 1, Kind = 10 });
            Add(new TaxB { OrderId = 1, LineNo = 2, Kind = 20 });

            return SaveChangesAsync();
        }

        public class Order
        {
            public int Id { get; set; }
            public List<OrderLine> Lines { get; set; } = [];
        }

        public class OrderLine
        {
            public int OrderId { get; set; }
            public int LineNo { get; set; }
        }

        public class TaxA
        {
            public int Id { get; set; }
            public int OrderId { get; set; }
            public int LineNo { get; set; }
            public int Kind { get; set; }
        }

        public class TaxB
        {
            public int Id { get; set; }
            public int OrderId { get; set; }
            public int LineNo { get; set; }
            public int Kind { get; set; }
        }

        public class TaxRow
        {
            public int OrderId { get; init; }
            public int LineNo { get; init; }
            public int Kind { get; init; }
        }

        public class OrderDto
        {
            public List<LineDto> Lines { get; set; } = [];
        }

        public class LineDto
        {
            public int LineNo { get; set; }
            public TaxDto? Tax { get; set; }
        }

        public class TaxDto
        {
            public int Kind { get; set; }
        }
    }

    #endregion
}
