// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Query;

public abstract class BufferedQueryRelationalTestBase(NonSharedFixture fixture) : NonSharedModelTestBase(fixture), IClassFixture<NonSharedFixture>
{
    protected override string NonSharedStoreName
        => "BufferedQuery";

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Projection_with_nullable_and_converted_values(bool async)
    {
        var factory = await CreateFactory();
        await using var context = factory.CreateDbContext();
        var query = context.Rows.OrderBy(e => e.Id).Select(e => new { e.Id, e.Name, e.Number, e.Status });
        var rows = async ? await query.ToListAsync() : query.ToList();

        Assert.Collection(
            rows,
            row => { Assert.Equal(1, row.Id); Assert.Equal("one", row.Name); Assert.Null(row.Number); Assert.Equal(Status.First, row.Status); },
            row => { Assert.Equal(2, row.Id); Assert.Equal("two", row.Name); Assert.Equal(42, row.Number); Assert.Equal(Status.Second, row.Status); });
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task FromSql_with_reordered_columns(bool async)
    {
        var factory = await CreateFactory();
        await using var context = factory.CreateDbContext();
        var query = context.Rows.FromSqlRaw("""SELECT "Status", "Number", "Name", "Id" FROM "Rows" """).AsNoTracking();
        var rows = async ? await query.ToListAsync() : query.ToList();
        rows.Sort((left, right) => left.Id.CompareTo(right.Id));

        Assert.Collection(
            rows,
            row => { Assert.Equal(1, row.Id); Assert.Equal("one", row.Name); Assert.Null(row.Number); Assert.Equal(Status.First, row.Status); },
            row => { Assert.Equal(2, row.Id); Assert.Equal("two", row.Name); Assert.Equal(42, row.Number); Assert.Equal(Status.Second, row.Status); });
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Split_query_with_collection(bool async)
    {
        var factory = await CreateFactory();
        await using var context = factory.CreateDbContext();
        var query = context.Rows.AsNoTracking().Include(e => e.Children).AsSplitQuery().OrderBy(e => e.Id);
        var rows = async ? await query.ToListAsync() : query.ToList();

        Assert.Collection(
            rows,
            row => { Assert.Equal(1, row.Id); Assert.Equal("child", Assert.Single(row.Children).Name); },
            row => { Assert.Equal(2, row.Id); Assert.Empty(row.Children); });
    }

    private Task<ContextFactory<BufferedContext>> CreateFactory()
        => InitializeNonSharedTest<BufferedContext>(
            addServices: services => services.AddScoped<IExecutionStrategyFactory, BufferingStrategyFactory>(),
            seed: async context =>
            {
                context.Rows.AddRange(
                    new Row { Id = 1, Name = "one", Status = Status.First, Children = [new Child { Id = 3, Name = "child" }] },
                    new Row { Id = 2, Name = "two", Number = 42, Status = Status.Second });
                await context.SaveChangesAsync();
            });

    public class BufferedContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Row> Rows => Set<Row>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Row>().Property(e => e.Id).ValueGeneratedNever();
            modelBuilder.Entity<Row>().Property(e => e.Status).HasConversion<string>();
            modelBuilder.Entity<Child>().Property(e => e.Id).ValueGeneratedNever();
        }
    }

    public class Row
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public int? Number { get; set; }
        public Status Status { get; set; }
        public List<Child> Children { get; set; } = [];
    }

    public class Child
    {
        public int Id { get; set; }
        public int RowId { get; set; }
        public string Name { get; set; } = null!;
    }

    public enum Status
    {
        First,
        Second
    }

    public class BufferingStrategyFactory(ExecutionStrategyDependencies dependencies) : IExecutionStrategyFactory
    {
        public IExecutionStrategy Create()
            => new BufferingStrategy(dependencies);
    }

    public class BufferingStrategy(ExecutionStrategyDependencies dependencies) : ExecutionStrategy(dependencies, 1, TimeSpan.Zero)
    {
        protected override bool ShouldRetryOn(Exception exception)
            => false;
    }
}
