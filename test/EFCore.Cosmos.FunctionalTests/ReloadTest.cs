// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore;

public class ReloadTest : IClassFixture<ReloadTest.CosmosReloadTestFixture>
{
    public static readonly IEnumerable<object[]> IsAsyncData = [[false], [true]];

    private void AssertSql(params string[] expected)
        => Fixture.TestSqlLoggerFactory.AssertBaseline(expected);

    protected void ClearLog()
        => Fixture.TestSqlLoggerFactory.Clear();

    protected CosmosReloadTestFixture Fixture { get; }

    public ReloadTest(CosmosReloadTestFixture fixture)
    {
        Fixture = fixture;
        ClearLog();
    }

    [Fact]
    public async Task Entity_reference_can_be_reloaded()
    {
        // https://github.com/Azure/azure-cosmos-db-emulator-docker/issues/335
        CosmosTestEnvironment.SkipOnLinuxEmulator();

        using var context = CreateContext();

        var entry = await context.AddAsync(new Item { Id = 1337, PartitionKey = "Foo" });
        await context.SaveChangesAsync();

        await entry.ReloadAsync();

        AssertSql(
            """
@p='1337'

SELECT VALUE
{
    "Id" : c["Id"],
    "PartitionKey" : c["PartitionKey"],
    "$type" : c["$type"],
    "id0" : c["id"]
}
FROM root c
WHERE (c["Id"] = @p)
OFFSET 0 LIMIT 1
""");
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task Database_values_and_reload_preserve_optional_complex_properties(bool allValuesNull)
    {
        // https://github.com/Azure/azure-cosmos-db-emulator-docker/issues/335
        CosmosTestEnvironment.SkipOnLinuxEmulator("The emulator can reorder projected fields.");

        await using var context = CreateContext();
        var title = allValuesNull ? null : "Stored";
        var item = new DocumentItem
        {
            PartitionKey = "Document",
            Document = new ItemDocument { Title = title }
        };
        var entry = await context.AddAsync(item);
        await context.SaveChangesAsync();

        var values = await entry.GetDatabaseValuesAsync();
        Assert.NotNull(values);
        var copy = Assert.IsType<DocumentItem>(values.ToObject());
        Assert.NotNull(copy.Document);
        Assert.Equal(title, copy.Document.Title);

        item.Document = null;
        await entry.ReloadAsync();

        Assert.NotNull(item.Document);
        Assert.Equal(title, item.Document.Title);
        Assert.Equal(EntityState.Unchanged, entry.State);
    }

    [Fact]
    public async Task Database_values_and_reload_restore_complex_collections()
    {
        // https://github.com/Azure/azure-cosmos-db-emulator-docker/issues/335
        CosmosTestEnvironment.SkipOnLinuxEmulator("The emulator can reorder projected fields.");

        await using var context = CreateContext();
        var item = new CollectionItem
        {
            PartitionKey = "Collection",
            Tags = [new ItemTag { Value = "A" }, new ItemTag { Value = "B" }],
            Document = new ItemDocument { Title = "Document" }
        };
        var entry = await context.AddAsync(item);
        await context.SaveChangesAsync();

        item.Tags[0].Value = "Changed";
        item.Tags.Add(new ItemTag { Value = "Added" });

        var values = await entry.GetDatabaseValuesAsync();
        Assert.NotNull(values);
        Assert.Equal(["A", "B"], ((IList<ItemTag>)values["Tags"]!).Select(t => t.Value));

        await entry.ReloadAsync();

        Assert.Equal(["A", "B"], item.Tags.Select(t => t.Value));
        Assert.Equal(EntityState.Unchanged, entry.State);
        Assert.False(context.ChangeTracker.HasChanges());
    }

    protected ReloadTestContext CreateContext()
        => Fixture.CreateContext();

    public class CosmosReloadTestFixture : SharedStoreFixtureBase<ReloadTestContext>
    {
        protected override string StoreName
            => nameof(ReloadTest);

        protected override bool UsePooling
            => false;

        protected override ITestStoreFactory TestStoreFactory
            => CosmosTestStoreFactory.Instance;

        public TestSqlLoggerFactory TestSqlLoggerFactory
            => (TestSqlLoggerFactory)ServiceProvider.GetRequiredService<ILoggerFactory>();
    }

    public class ReloadTestContext(DbContextOptions dbContextOptions) : DbContext(dbContextOptions)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Item>(b => b.HasPartitionKey(e => e.PartitionKey));
            modelBuilder.Entity<DocumentItem>(b =>
            {
                b.ToContainer(nameof(DocumentItem));
                b.HasPartitionKey(e => e.PartitionKey);
                b.ComplexProperty(e => e.Document);
            });
            modelBuilder.Entity<CollectionItem>(b =>
            {
                b.ToContainer(nameof(CollectionItem));
                b.HasPartitionKey(e => e.PartitionKey);
                b.ComplexCollection(e => e.Tags);
                b.ComplexProperty(e => e.Document);
            });
        }

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            base.OnConfiguring(optionsBuilder);

            // TODO: Remove this after #33893 - once Reload is implemented via ReadItem, the warning shouldn't be emitted
            optionsBuilder.ConfigureWarnings(w => w.Log(CoreEventId.FirstWithoutOrderByAndFilterWarning));
        }

        public DbSet<Item> Items { get; set; } = null!;
    }

    public class Item
    {
        public int Id { get; set; }
        public required string PartitionKey { get; set; }
    }

    private class DocumentItem
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public required string PartitionKey { get; set; }
        public ItemDocument? Document { get; set; }
    }

    private class ItemDocument
    {
        public string? Title { get; set; }
    }

    private class CollectionItem
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public required string PartitionKey { get; set; }
        public List<ItemTag> Tags { get; set; } = [];
        public ItemDocument? Document { get; set; }
    }

    private class ItemTag
    {
        public string? Value { get; set; }
    }
}
