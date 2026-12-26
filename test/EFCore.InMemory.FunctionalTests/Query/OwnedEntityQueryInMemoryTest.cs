// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Query;

public class OwnedEntityQueryInMemoryTest(NonSharedFixture fixture) : OwnedEntityQueryTestBase(fixture)
{
    protected override ITestStoreFactory NonSharedTestStoreFactory
        => InMemoryTestStoreFactory.Instance;

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Expand_owned_navigation_as_optional_always(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<MyContext>(seed: c => c.SeedAsync());

        using var context = contextFactory.CreateDbContext();
        var query = context.Set<Foo>().Include(c => c.Bar);
        var foo = async
            ? await query.FirstOrDefaultAsync()
            : query.FirstOrDefault();

        Assert.NotNull(foo);
    }

    [Theory, InlineData(false, false), InlineData(false, true), InlineData(true, false), InlineData(true, true)]
    public virtual async Task Optional_owned_entity_projection_without_owner_returns_null(bool async, bool tracking)
    {
        var contextFactory = await InitializeNonSharedTest<MyContext>(
            seed: c => c.SeedAsync(),
            onConfiguring: b => b.ConfigureWarnings(w => w.Ignore(CoreEventId.OwnedEntitiesWithoutOwnerWarning)));

        using var context = contextFactory.CreateDbContext();
        var query = context.Set<Foo>().Select(e => e.Bar!.Baz);
        query = tracking ? query.AsTracking() : query.AsNoTracking();
        var result = async
            ? await query.ToListAsync()
            : query.ToList();

        Assert.Null(Assert.Single(result));
        Assert.Empty(context.ChangeTracker.Entries());
    }

    protected class MyContext(DbContextOptions options) : DbContext(options)
    {
        public Task SeedAsync()
        {
            Add(new Foo());

            return SaveChangesAsync();
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Bar>().OwnsOne(t => t.Baz, e => { });
            modelBuilder.Entity<Foo>().HasOne(t => t.Bar)
                .WithOne(t => t.Foo)
                .HasForeignKey<Bar>(t => t.FooId);
        }
    }

    protected class Bar
    {
        public long Id { get; set; }

        public long FooId { get; set; }
        public virtual Foo Foo { get; set; } = null!;

        public virtual Baz Baz { get; set; } = new();
    }

    protected class Baz;

    protected class Foo
    {
        public long Id { get; set; }
        public virtual Bar? Bar { get; set; }
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Owned_references_on_same_level_expanded_at_different_times_around_take(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<MyContext26592>(seed: c => c.SeedAsync());
        using var context = contextFactory.CreateDbContext();

        await base.Owned_references_on_same_level_expanded_at_different_times_around_take_helper(context, async);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Owned_references_on_same_level_nested_expanded_at_different_times_around_take(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<MyContext26592>(seed: c => c.SeedAsync());
        using var context = contextFactory.CreateDbContext();

        await base.Owned_references_on_same_level_nested_expanded_at_different_times_around_take_helper(context, async);
    }

    protected class MyContext26592(DbContextOptions options) : MyContext26592Base(options);
}
