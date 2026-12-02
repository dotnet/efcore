// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel.DataAnnotations.Schema;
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
    public async Task Batched_insert_round_trips_null_and_non_null_vectors()
    {
        var contextFactory = await InitializeNonSharedTest<VectorContext>().ConfigureAwait(false);
        await using var context = contextFactory.CreateDbContext();
        var values = Enumerable.Repeat(0.1234567f, 1536).ToArray();
        var populated = new Document { Embedding = new SqlVector<float>(values) };
        var empty = new Document();
        context.AddRange(populated, empty);

        await context.SaveChangesAsync().ConfigureAwait(false);

        Assert.Contains("MERGE ", Assert.Single(((TestSqlLoggerFactory)ListLoggerFactory).SqlStatements), StringComparison.Ordinal);
        var documents = await context.Documents.AsNoTracking().ToDictionaryAsync(d => d.Id).ConfigureAwait(false);
        Assert.Equal(2, documents.Count);
        Assert.Equal(values, documents[populated.Id].Embedding!.Value.Memory.ToArray());
        Assert.Null(documents[empty.Id].Embedding);
    }

    private class VectorContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Document> Documents => Set<Document>();
    }

    private class Document
    {
        public int Id { get; set; }

        [Column(TypeName = "vector(1536)")]
        public SqlVector<float>? Embedding { get; set; }
    }
}
