// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.TestModels.JsonQuery;

namespace Microsoft.EntityFrameworkCore.Query;

public abstract class JsonQueryRelationalFixture : JsonQueryFixtureBase, ITestSqlLoggerFactory
{
    public new RelationalTestStore TestStore
        => (RelationalTestStore)base.TestStore;

    public TestSqlLoggerFactory TestSqlLoggerFactory
        => (TestSqlLoggerFactory)ListLoggerFactory;

    public override DbContextOptionsBuilder AddOptions(DbContextOptionsBuilder builder)
        => base.AddOptions(builder)
            .UseJsonWriterOptions(new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping })
            .ConfigureWarnings(w => w.Ignore(RelationalEventId.OwnedEntityMappedToJsonCollectionWarning));

    protected override async Task SeedAsync(JsonQueryContext context)
    {
        await base.SeedAsync(context);

        var reference = await context.Database.SqlQueryRaw<string>(
                TestStore.NormalizeDelimitersInRawString(
                    "SELECT [json_reference_custom_naming] AS [Value] FROM [JsonEntitiesCustomNaming] WHERE [Id] = 1"))
            .SingleAsync();
        var collection = await context.Database.SqlQueryRaw<string>(
                TestStore.NormalizeDelimitersInRawString(
                    "SELECT [json_collection_custom_naming] AS [Value] FROM [JsonEntitiesCustomNaming] WHERE [Id] = 1"))
            .SingleAsync();
        var strictlyEncodedReference = SerializeWithStrictEncoder(reference);
        var strictlyEncodedCollection = SerializeWithStrictEncoder(collection);

        Assert.Contains("\\u", strictlyEncodedReference);
        Assert.Contains("\\u", strictlyEncodedCollection);

        await context.Database.ExecuteSqlRawAsync(
            TestStore.NormalizeDelimitersInRawString(
                "UPDATE [JsonEntitiesCustomNaming] SET [json_reference_custom_naming] = {0}, [json_collection_custom_naming] = {1} WHERE [Id] = 1"),
            strictlyEncodedReference,
            strictlyEncodedCollection);
    }

    private static string SerializeWithStrictEncoder(string json)
    {
        using var document = JsonDocument.Parse(json);
        return JsonSerializer.Serialize(
            document.RootElement,
            new JsonSerializerOptions { Encoder = JavaScriptEncoder.Default });
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
    {
        base.OnModelCreating(modelBuilder, context);

        modelBuilder.Entity<JsonEntityBasic>().OwnsOne(x => x.OwnedReferenceRoot).ToJson();
        modelBuilder.Entity<JsonEntityBasic>().OwnsMany(x => x.OwnedCollectionRoot).ToJson();

        modelBuilder.Entity<JsonEntityCustomNaming>().OwnsOne(
            x => x.OwnedReferenceRoot, b =>
            {
                b.ToJson("json_reference_custom_naming");
                b.OwnsOne(x => x.OwnedReferenceBranch);
                b.OwnsMany(x => x.OwnedCollectionBranch);
            });

        modelBuilder.Entity<JsonEntityCustomNaming>().OwnsMany(
            x => x.OwnedCollectionRoot, b =>
            {
                b.ToJson("json_collection_custom_naming");
                b.OwnsOne(x => x.OwnedReferenceBranch);
                b.OwnsMany(x => x.OwnedCollectionBranch);
            });

        modelBuilder.Entity<JsonEntitySingleOwned>().OwnsMany(x => x.OwnedCollection).ToJson();

        modelBuilder.Entity<JsonEntityInheritanceBase>(b =>
        {
            b.OwnsOne(x => x.ReferenceOnBase).ToJson();
            b.OwnsMany(x => x.CollectionOnBase).ToJson();
        });

        modelBuilder.Entity<JsonEntityInheritanceDerived>(b =>
        {
            b.HasBaseType<JsonEntityInheritanceBase>();
            b.OwnsOne(x => x.ReferenceOnDerived).ToJson();
            b.OwnsMany(x => x.CollectionOnDerived).ToJson();
        });

        modelBuilder.Entity<JsonEntityAllTypes>().OwnsOne(x => x.Reference).ToJson();
        modelBuilder.Entity<JsonEntityAllTypes>().OwnsMany(x => x.Collection).ToJson();

        modelBuilder.Entity<JsonEntityConverters>().OwnsOne(x => x.Reference).ToJson();
    }
}
