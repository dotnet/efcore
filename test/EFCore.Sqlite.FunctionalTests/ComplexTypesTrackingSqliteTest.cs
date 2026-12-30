// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore;

public class ComplexTypesTrackingSqliteTest : ComplexTypesTrackingRelationalTestBase<ComplexTypesTrackingSqliteTest.SqliteFixture>
{
    public ComplexTypesTrackingSqliteTest(SqliteFixture fixture, ITestOutputHelper testOutputHelper)
        : base(fixture, testOutputHelper)
    {
    }

    public class SqliteFixture : RelationalFixtureBase, ITestSqlLoggerFactory
    {
        protected override ITestStoreFactory TestStoreFactory
            => SqliteTestStoreFactory.Instance;
    }

    [Fact]
    public async Task Optional_complex_property_null_with_store_generated_property_does_not_throw()
    {
        var options = new DbContextOptionsBuilder<NullComplexStoreGeneratedContext>()
            .UseSqlite("Data Source=:memory:")
            .Options;

        await using var context = new NullComplexStoreGeneratedContext(options);
        await context.Database.OpenConnectionAsync();
        await context.Database.EnsureCreatedAsync();

        var nullBlog = new NullComplexBlog { Id = 1, Details = null };
        var populatedBlog = new NullComplexBlog { Id = 2, Details = new NullComplexDetails { Name = "Test" } };
        context.AddRange(nullBlog, populatedBlog);
        await context.SaveChangesAsync();

        Assert.Null(nullBlog.Details);
        Assert.NotNull(populatedBlog.Details);
        Assert.Equal(5, populatedBlog.Details.Rating);
    }

    private sealed class NullComplexStoreGeneratedContext(DbContextOptions<NullComplexStoreGeneratedContext> options) : DbContext(options)
    {
        public DbSet<NullComplexBlog> Blogs => Set<NullComplexBlog>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<NullComplexBlog>().ComplexProperty(
                b => b.Details,
                b => b.Property(d => d.Rating).HasDefaultValue(5));
    }

    private sealed class NullComplexBlog
    {
        public int Id { get; set; }
        public NullComplexDetails? Details { get; set; }
    }

    private sealed class NullComplexDetails
    {
        public required string Name { get; set; }
        public int Rating { get; set; }
    }
}
