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
    public async Task Reload_recreates_optional_json_complex_property_that_is_null_on_tracked_entity()
    {
        await using var context = new ReloadJsonComplexContext();
        await context.Database.OpenConnectionAsync();
        await context.Database.EnsureCreatedAsync();

        var entity = new ReloadJsonComplexEntity
        {
            Payload = new ReloadJsonComplexPayload { Count = 2, Name = "test" }
        };
        context.Add(entity);
        await context.SaveChangesAsync();

        entity.Payload = null;

        await context.Entry(entity).ReloadAsync();

        Assert.NotNull(entity.Payload);
        Assert.Equal(2, entity.Payload.Count);
        Assert.Equal("test", entity.Payload.Name);
    }

    private class ReloadJsonComplexContext : DbContext
    {
        public DbSet<ReloadJsonComplexEntity> Entities => Set<ReloadJsonComplexEntity>();

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder.UseSqlite("DataSource=:memory:");

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<ReloadJsonComplexEntity>()
                .ComplexProperty(e => e.Payload, payload => payload.ToJson());
    }

    private class ReloadJsonComplexEntity
    {
        public int Id { get; set; }
        public ReloadJsonComplexPayload? Payload { get; set; }
    }

    private class ReloadJsonComplexPayload
    {
        public int Count { get; set; }
        public string? Name { get; set; }
    }
}
