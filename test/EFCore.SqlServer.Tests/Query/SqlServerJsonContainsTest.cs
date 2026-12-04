// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Query;

public class SqlServerJsonContainsTest
{
    [Theory]
    [InlineData(false, 170)]
    [InlineData(true, 170)]
    [InlineData(false, 160)]
    [InlineData(true, 160)]
    public void Contains_uses_openjson_for_unsupported_search_types(bool azure, int compatibilityLevel)
    {
        var options = new DbContextOptionsBuilder<ContainsContext>();
        if (azure)
        {
            options.UseAzureSql((string?)null, b => b.UseCompatibilityLevel(compatibilityLevel));
        }
        else
        {
            options.UseSqlServer((string?)null, b => b.UseCompatibilityLevel(compatibilityLevel));
        }

        using var context = new ContainsContext(options.Options);
        var id = new Guid("12345678-1234-1234-1234-123456789abc");
        var date = new DateTime(2026, 1, 2);

        AssertOpenJson(context.Entities.Where(e => e.Guids.Contains(id)).ToQueryString(), "uniqueidentifier");
        AssertOpenJson(context.Entities.Where(e => e.Guids.Contains(e.GuidValue)).ToQueryString(), "uniqueidentifier");
        AssertOpenJson(context.Entities.Where(e => e.Dates.Contains(date)).ToQueryString(), "datetime2");
        AssertOpenJson(context.Entities.Where(e => e.DateOffsets.Contains(e.DateOffset)).ToQueryString(), "datetimeoffset");
        AssertOpenJson(context.Entities.Where(e => e.Times.Contains(e.Time)).ToQueryString(), "time");
        AssertOpenJson(context.Entities.Where(e => e.Owned.Guids.Contains(id)).ToQueryString(), "uniqueidentifier");
        AssertOpenJson(context.Entities.Where(e => e.Owned.Dates.Any(d => d == date)).ToQueryString(), "datetime2");
        AssertOpenJson(context.Entities.Where(e => e.ConvertedInts.Contains(42)).ToQueryString(), "nvarchar(64)");

        var intSql = context.Entities.Where(e => e.Ints.Contains(42)).ToQueryString();
        Assert.Contains(compatibilityLevel == 170 ? "JSON_CONTAINS" : "OPENJSON", intSql);

        void AssertOpenJson(string sql, string storeType)
        {
            if (compatibilityLevel == 170
                && AppContext.TryGetSwitch("Microsoft.EntityFrameworkCore.Issue39625", out var enabled) && enabled)
            {
                Assert.Contains("JSON_CONTAINS", sql);
                Assert.DoesNotContain("OPENJSON", sql);
            }
            else
            {
                Assert.Contains("OPENJSON", sql);
                Assert.Contains($"[value] {storeType} '$'", sql);
                Assert.DoesNotContain("JSON_CONTAINS", sql);
            }
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Contains_on_nested_json_document_honors_quirk(bool azure, bool concat)
    {
        using var context = CreateNestedJsonContainsContext(azure);

        var query = concat
            ? context.Owners.Where(e => e.Documents.Concat(e.Documents).Any(d => d.Names.Contains("a")))
            : context.Owners.Where(e => e.Documents.Any(d => d.Names.Contains("a")));

        var sql = query.ToQueryString();
        var document = concat ? "[u].[Names]" : "[d].[Names]";
        var expectedDocument = azure && !UseOldBehavior39626 ? $"CAST({document} AS json)" : document;

        Assert.Contains(
            azure ? "WITH ([Names] nvarchar(max) '$.Names' AS JSON)" : "WITH ([Names] json '$.Names' AS JSON)",
            sql);
        Assert.Contains($"JSON_CONTAINS({expectedDocument}, N'a')", sql);
    }

    [Fact]
    public void Contains_on_nested_json_document_uses_openjson_at_compatibility_level_160()
    {
        var options = new DbContextOptionsBuilder<NestedJsonContainsContext>()
            .UseAzureSql((string?)null, b => b.UseCompatibilityLevel(160));
        using var context = new NestedJsonContainsContext(options.Options);

        var sql = context.Owners.Where(e => e.Documents.Any(d => d.Names.Contains("a"))).ToQueryString();

        Assert.Contains("FROM OPENJSON([d].[Names]) WITH ([value] nvarchar(max) '$')", sql);
        Assert.DoesNotContain("JSON_CONTAINS", sql);
    }

#pragma warning disable EF9106 // JsonContains is experimental
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Contains_inside_json_comparison_honors_quirk(bool notEqual)
    {
        using var context = CreateNestedJsonContainsContext(azure: true);

        var query = notEqual
            ? context.Owners.Where(e => e.Documents.Any(d =>
                (EF.Functions.JsonContains(d.Names, "a") == 1 ? d.Names : e.Names) != d.Names))
            : context.Owners.Where(e => e.Documents.Any(d =>
                (EF.Functions.JsonContains(d.Names, "a") == 1 ? d.Names : e.Names) == d.Names));

        var document = UseOldBehavior39626 ? "[d].[Names]" : "CAST([d].[Names] AS json)";
        Assert.Contains($"JSON_CONTAINS({document}, N'a')", query.ToQueryString());
    }
#pragma warning restore EF9106

    private static bool UseOldBehavior39626
        => AppContext.TryGetSwitch("Microsoft.EntityFrameworkCore.Issue39626", out var enabled) && enabled;

    private static NestedJsonContainsContext CreateNestedJsonContainsContext(bool azure)
    {
        var options = new DbContextOptionsBuilder<NestedJsonContainsContext>();
        if (azure)
        {
            options.UseAzureSql((string?)null, b => b.UseCompatibilityLevel(170));
        }
        else
        {
            options.UseSqlServer((string?)null, b => b.UseCompatibilityLevel(170));
        }

        return new NestedJsonContainsContext(options.Options);
    }

    private class NestedJsonContainsContext(DbContextOptions<NestedJsonContainsContext> options) : DbContext(options)
    {
        public DbSet<NestedJsonOwner> Owners => Set<NestedJsonOwner>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<NestedJsonOwner>().OwnsMany(e => e.Documents, b => b.ToJson().HasColumnType("json"));
            modelBuilder.Entity<NestedJsonOwner>().PrimitiveCollection(e => e.Names).HasColumnType("json");
        }
    }

    private class NestedJsonOwner
    {
        public int Id { get; set; }
        public List<NestedJsonDocument> Documents { get; set; } = [];
        public string[] Names { get; set; } = [];
    }

    private class NestedJsonDocument
    {
        public string[] Names { get; set; } = [];
    }

    private class ContainsContext(DbContextOptions<ContainsContext> options) : DbContext(options)
    {
        public DbSet<ContainsEntity> Entities => Set<ContainsEntity>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<ContainsEntity>().OwnsOne(e => e.Owned, b => b.ToJson());
            modelBuilder.Entity<ContainsEntity>().PrimitiveCollection(e => e.ConvertedInts).ElementType().HasConversion<string>();
        }
    }

    private class ContainsEntity
    {
        public int Id { get; set; }
        public Guid[] Guids { get; set; } = null!;
        public Guid GuidValue { get; set; }
        public DateTime[] Dates { get; set; } = null!;
        public DateTimeOffset[] DateOffsets { get; set; } = null!;
        public DateTimeOffset DateOffset { get; set; }
        public TimeOnly[] Times { get; set; } = null!;
        public TimeOnly Time { get; set; }
        public int[] Ints { get; set; } = null!;
        public int[] ConvertedInts { get; set; } = null!;
        public ContainsOwned Owned { get; set; } = null!;
    }

    private class ContainsOwned
    {
        public Guid[] Guids { get; set; } = null!;
        public DateTime[] Dates { get; set; } = null!;
    }
}
