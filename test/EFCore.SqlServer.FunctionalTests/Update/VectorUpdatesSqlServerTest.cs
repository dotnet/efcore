// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json;
using Microsoft.Data.SqlTypes;

namespace Microsoft.EntityFrameworkCore.Update;

[ConditionalClass(typeof(SqlServerTestEnvironment), nameof(SqlServerTestEnvironment.IsVectorTypeSupported))]
public class VectorUpdatesSqlServerTest(NonSharedFixture fixture) : NonSharedModelTestBase(fixture), IClassFixture<NonSharedFixture>
{
    protected override string NonSharedStoreName
        => "VectorUpdatesSqlServerTest";

    protected override ITestStoreFactory NonSharedTestStoreFactory
        => SqlServerTestStoreFactory.Instance;

    [Fact]
    public async Task Batched_insert_persists_null_and_non_null_vectors()
    {
        var contextFactory = await InitializeNonSharedTest<VectorContext>();
        await using var context = contextFactory.CreateDbContext();
        var values = Enumerable.Repeat(0.1234567f, 1536).ToArray();
        context.AddRange(
            new Document { Title = "Populated", Embedding = new SqlVector<float>(values) },
            new Document { Title = "Empty" });

        await context.SaveChangesAsync();

        Assert.Contains("MERGE ", Assert.Single(((TestSqlLoggerFactory)ListLoggerFactory).SqlStatements), StringComparison.Ordinal);
        var embeddings = await context.Database.SqlQueryRaw<string?>(
            "SELECT CAST([Embedding] AS nvarchar(max)) AS [Value] FROM [Documents] ORDER BY [Title]").ToListAsync();
        Assert.Collection(
            embeddings,
            Assert.Null,
            embedding => Assert.Equal(values, JsonSerializer.Deserialize<float[]>(embedding!)));
    }

    private class VectorContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Document> Documents => Set<Document>();
    }

    private class Document
    {
        public int Id { get; set; }

        public string Title { get; set; } = null!;

        [Column(TypeName = "vector(1536)")]
        public SqlVector<float>? Embedding { get; set; }
    }
}
