// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Microsoft.EntityFrameworkCore.Query.Translations;

// This test suite covers translations of JSON functions on EF.Functions (e.g. EF.Functions.JsonPathExists).
// It does not cover general, built-in JSON support via complex type mapping, etc.
public abstract class JsonTranslationsRelationalTestBase<TFixture>(TFixture fixture) : QueryTestBase<TFixture>(fixture)
    where TFixture : JsonTranslationsRelationalTestBase<TFixture>.JsonTranslationsQueryFixtureBase, new()
{
    [Fact]
    public virtual Task JsonPathExists_on_scalar_string_column()
        => AssertQuery(
            ss => ss.Set<JsonTranslationsEntity>()
                .Where(b => EF.Functions.JsonPathExists(b.JsonString, "$.OptionalInt")),
            ss => ss.Set<JsonTranslationsEntity>()
                .Where(b => ((IDictionary<string, JsonNode>)JsonNode.Parse(b.JsonString)!).ContainsKey("OptionalInt")));

    [Fact]
    public virtual Task JsonPathExists_on_complex_property()
        => AssertQuery(
            ss => ss.Set<JsonTranslationsEntity>()
                .Where(b => EF.Functions.JsonPathExists(b.JsonComplexType, "$.OptionalInt")),
            ss => ss.Set<JsonTranslationsEntity>()
                .Where(b => ((IDictionary<string, JsonNode>)JsonNode.Parse(b.JsonString)!).ContainsKey("OptionalInt")));

    [Fact]
    public virtual Task JsonPathExists_on_owned_entity()
        => AssertQuery(
            ss => ss.Set<JsonTranslationsEntity>()
                .Where(b => EF.Functions.JsonPathExists(b.JsonOwnedType, "$.OptionalInt")),
            ss => ss.Set<JsonTranslationsEntity>()
                .Where(b => ((IDictionary<string, JsonNode>)JsonNode.Parse(b.JsonString)!).ContainsKey("OptionalInt")));

    // MaybeJsonString covers all the interesting inputs across the four seeded rows: a valid JSON object (1), a valid JSON array (2),
    // a string which isn't JSON at all (3) and SQL NULL (4). Only rows 1 and 2 are expected back.
    [Fact]
    public virtual Task IsJson_on_scalar_string_column()
        => AssertQuery(
            ss => ss.Set<JsonTranslationsEntity>()
                .Where(b => EF.Functions.IsJson(b.MaybeJsonString)),
            ss => ss.Set<JsonTranslationsEntity>()
                .Where(b => IsValidJson(b.MaybeJsonString)));

    // NULL must be treated as "not valid JSON" (false), so negating IsJson must bring back both the invalid row (3) and the NULL row (4).
    [Fact]
    public virtual Task IsJson_negated_on_scalar_string_column()
        => AssertQuery(
            ss => ss.Set<JsonTranslationsEntity>()
                .Where(b => !EF.Functions.IsJson(b.MaybeJsonString)),
            ss => ss.Set<JsonTranslationsEntity>()
                .Where(b => !IsValidJson(b.MaybeJsonString)));

    [Fact]
    public virtual Task IsJson_on_complex_property()
        => AssertQuery(
            ss => ss.Set<JsonTranslationsEntity>()
                .Where(b => EF.Functions.IsJson(b.JsonComplexType)),
            // EF always writes valid JSON out to a complex JSON column, so every row is expected back.
            ss => ss.Set<JsonTranslationsEntity>());

    [Fact]
    public virtual Task IsJson_on_owned_entity()
        => AssertQuery(
            ss => ss.Set<JsonTranslationsEntity>()
                .Where(b => EF.Functions.IsJson(b.JsonOwnedType)),
            // EF always writes valid JSON out to an owned JSON column, so every row is expected back.
            ss => ss.Set<JsonTranslationsEntity>());

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task IsJson_document_from_client_extension_helper(bool async)
        => AssertQueryScalar(
            async,
            ss => ss.Set<JsonTranslationsEntity>()
                .Where(e => EF.Functions.IsJson(EF.Functions.GetJsonDocument()))
                .Select(e => e.Id),
            ss => ss.Set<JsonTranslationsEntity>().Select(e => e.Id));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Set_operations_with_converted_projection_and_null(bool async)
    {
        await using var context = CreateContext();
        var entities = context.Set<JsonConvertedEntity>();
        var convertedValues = entities.Select(e => e.ConvertedText);
        var nullValues = entities.Select(e => (string?)null);

        foreach (var query in new[]
                 {
                     convertedValues.Concat(nullValues), nullValues.Concat(convertedValues),
                     convertedValues.Union(nullValues), nullValues.Union(convertedValues)
                 })
        {
            var results = async ? await query.ToListAsync() : query.ToList();

            Assert.Equal(new string?[] { null, "fallback" }, results.Order(StringComparer.Ordinal));
        }
    }

    [Fact]
    public virtual void Set_operations_with_incompatible_null_converters_are_not_translated()
    {
        using var context = CreateContext();
        var entities = context.Set<JsonConvertedEntity>();
        var preserving = entities.Select(e => e.NullPreservingText);
        var converting = entities.Select(e => e.NullConvertingText);
        var nullValues = entities.Select(e => (string?)null);

        foreach (var query in new[]
                 {
                     preserving.Concat(converting), converting.Concat(preserving),
                     nullValues.Concat(converting), converting.Concat(nullValues)
                 })
        {
            Assert.Equal(
                RelationalStrings.SetOperationsWithDifferentValueConverters,
                Assert.Throws<InvalidOperationException>(() => query.ToQueryString()).Message);
        }
    }

    // Deliberately stricter than RFC 8259: SQL Server's single-argument ISJSON() only considers objects and arrays to be valid JSON,
    // while SQLite's json_valid() also accepts bare scalars such as 8. The seeded data contains no bare scalars, so this check matches
    // both providers.
    private static bool IsValidJson(string? value)
    {
        if (value is null)
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(value);
            return document.RootElement.ValueKind is JsonValueKind.Object or JsonValueKind.Array;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public class JsonTranslationsEntity
    {
        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        public int Id { get; set; }

        public required string JsonString { get; set; }

        // Unlike JsonString, this column is nullable and is not required to contain valid JSON; it exists so that EF.Functions.IsJson
        // can be tested against invalid JSON and SQL NULL.
        public string? MaybeJsonString { get; set; }

        public required JsonComplexType JsonComplexType { get; set; }
        public required JsonOwnedType JsonOwnedType { get; set; }
    }

    public class JsonComplexType
    {
        public required int RequiredInt { get; set; }
        public int? OptionalInt { get; set; }
    }

    public class JsonOwnedType
    {
        public required int RequiredInt { get; set; }
        public int? OptionalInt { get; set; }
    }

    public readonly record struct JsonDocumentValue(string Value);

    public class JsonConvertedEntity
    {
        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        public int Id { get; set; }
        public JsonDocumentValue Json { get; set; }
        public string JsonString { get; set; } = null!;
        public long ConvertedNumber { get; set; }
        public string ConvertedText { get; set; } = null!;
        public string? NullPreservingText { get; set; }
        public string? NullConvertingText { get; set; }
    }

    public class JsonTranslationsQueryContext(DbContextOptions options) : PoolableDbContext(options)
    {
        public DbSet<JsonTranslationsEntity> JsonEntities { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<JsonTranslationsEntity>(b =>
            {
                b.ComplexProperty(j => j.JsonComplexType, j => j.ToJson());
                b.OwnsOne(j => j.JsonOwnedType, j => j.ToJson());
            });
            modelBuilder.Entity<JsonConvertedEntity>(b =>
            {
                b.Property(e => e.Json)
                    .HasConversion(v => v.Value, v => new JsonDocumentValue(v));
                b.Property(e => e.ConvertedNumber)
                    .HasConversion(v => v + 1, v => v - 1);
                b.Property(e => e.ConvertedText)
                    .HasConversion(v => "x" + v, v => v.Substring(1));
#pragma warning disable EF1001 // Internal EF Core API usage.
                b.Property(e => e.NullPreservingText)
                    .HasConversion(new ValueConverter<string?, string?>(v => v, v => v ?? "converted-null", convertsNulls: false));
                b.Property(e => e.NullConvertingText)
                    .HasConversion(new ValueConverter<string?, string?>(v => v, v => v ?? "converted-null", convertsNulls: true));
#pragma warning restore EF1001
            });
        }
    }

    // The translation tests usually use BasicTypesQueryFixtureBase, which manages a single database with all the data needed for the tests.
    // However, here in the JSON translation tests we use a separate fixture and database, since not all providers necessary implement full
    // JSON support, and we don't want to make life difficult for them with the basic translation tests.
    public abstract class JsonTranslationsQueryFixtureBase : QueryFixtureBase<JsonTranslationsQueryContext>, ITestSqlLoggerFactory
    {
        private JsonTranslationsData? _expectedData;

        protected override string StoreName
            => "JsonTranslationsQueryTest";

        protected override async Task SeedAsync(JsonTranslationsQueryContext context)
        {
            var data = new JsonTranslationsData();
            context.AddRange(data.JsonTranslationsEntities);
            context.Add(
                new JsonConvertedEntity
                {
                    Id = 1,
                    Json = new JsonDocumentValue("""{"value":"converted","number":8}"""),
                    JsonString = """{"value":"converted","number":8}""",
                    ConvertedNumber = 8,
                    ConvertedText = "fallback"
                });
            await context.SaveChangesAsync();

            var entityType = context.Model.FindEntityType(typeof(JsonTranslationsEntity))!;
            var sqlGenerationHelper = context.GetService<ISqlGenerationHelper>();
            var table = sqlGenerationHelper.DelimitIdentifier(entityType.GetTableName()!);
            var idColumn = sqlGenerationHelper.DelimitIdentifier(
                entityType.FindProperty(nameof(JsonTranslationsEntity.Id))!.GetColumnName());
            var complexTypeColumn = sqlGenerationHelper.DelimitIdentifier(
                entityType.FindComplexProperty(nameof(JsonTranslationsEntity.JsonComplexType))!.ComplexType.GetContainerColumnName()!);
            var ownedColumn = sqlGenerationHelper.DelimitIdentifier(
                entityType.FindNavigation(nameof(JsonTranslationsEntity.JsonOwnedType))!.TargetEntityType.GetContainerColumnName()!);

            await context.Database.ExecuteSqlRawAsync(
                $$"""
                UPDATE {{table}} SET {{complexTypeColumn}} = {{RemoveJsonProperty(complexTypeColumn, "OptionalInt")}} WHERE {{idColumn}} = 4;
                UPDATE {{table}} SET {{ownedColumn}} = {{RemoveJsonProperty(ownedColumn, "OptionalInt")}} WHERE {{idColumn}} = 4;
                """);
        }

        protected abstract string RemoveJsonProperty(string column, string property);

        public override ISetSource GetExpectedData()
            => _expectedData ??= new JsonTranslationsData();

        public override IReadOnlyDictionary<Type, object> EntitySorters { get; } = new Dictionary<Type, Func<object?, object?>>
        {
            { typeof(JsonTranslationsEntity), e => ((JsonTranslationsEntity?)e)?.Id },
        }.ToDictionary(e => e.Key, e => (object)e.Value);

        public override IReadOnlyDictionary<Type, object> EntityAsserters { get; } = new Dictionary<Type, Action<object?, object?>>
        {
            {
                typeof(JsonTranslationsEntity), (e, a) =>
                {
                    Assert.Equal(e == null, a == null);

                    if (a != null)
                    {
                        var ee = (JsonTranslationsEntity)e!;
                        var aa = (JsonTranslationsEntity)a;

                        Assert.Equal(ee.Id, aa.Id);

                        // The database may normalize the JSON representation, e.g. removing whitespace and the like.
                        // Compare JSON DOM representations to ignore such differences.
                        using var expectedJson = JsonDocument.Parse(ee.JsonString);
                        using var actualJson = JsonDocument.Parse(aa.JsonString);
                        Assert.True(JsonElement.DeepEquals(expectedJson.RootElement, actualJson.RootElement));

                        // MaybeJsonString isn't necessarily valid JSON, so compare it as an opaque string.
                        Assert.Equal(ee.MaybeJsonString, aa.MaybeJsonString);
                    }
                }
            }
        }.ToDictionary(e => e.Key, e => (object)e.Value);

        public override Func<DbContext> GetContextCreator()
            => CreateContext;

        public TestSqlLoggerFactory TestSqlLoggerFactory
            => (TestSqlLoggerFactory)ListLoggerFactory;
    }

    public class JsonTranslationsData : ISetSource
    {
        public IReadOnlyList<JsonTranslationsEntity> JsonTranslationsEntities { get; } = CreateJsonTranslationsEntities();

        public IQueryable<TEntity> Set<TEntity>()
            where TEntity : class
            => typeof(TEntity) == typeof(JsonTranslationsEntity)
                ? (IQueryable<TEntity>)JsonTranslationsEntities.AsQueryable()
                : throw new InvalidOperationException("Invalid entity type: " + typeof(TEntity));

        public static IReadOnlyList<JsonTranslationsEntity> CreateJsonTranslationsEntities()
            =>
            [
                // In the following, JsonString should correspond exactly to JsonComplexType and JsonOwnedType;
                // we don't currently support mapping both a string scalar property and a complex/owned JSON property
                // to the same column in the database.

                new()
                {
                    Id = 1,
                    JsonString = """{ "RequiredInt": 8, "OptionalInt": 8 }""",
                    // Valid JSON object
                    MaybeJsonString = """{ "RequiredInt": 8, "OptionalInt": 8 }""",
                    JsonComplexType = new JsonComplexType { RequiredInt = 8, OptionalInt = 8 },
                    JsonOwnedType = new JsonOwnedType { RequiredInt = 8, OptionalInt = 8 }
                },
                // Different values
                new()
                {
                    Id = 2,
                    JsonString = """{ "RequiredInt": 9, "OptionalInt": 9 }""",
                    // Valid JSON array
                    MaybeJsonString = "[1, 2, 3]",
                    JsonComplexType = new JsonComplexType { RequiredInt = 9, OptionalInt = 9 },
                    JsonOwnedType = new JsonOwnedType { RequiredInt = 9, OptionalInt = 9 }
                },
                // OptionalInt is null.
                new()
                {
                    Id = 3,
                    JsonString = """{ "RequiredInt": 10, "OptionalInt": null }""",
                    // Not JSON at all
                    MaybeJsonString = "not json",
                    JsonComplexType = new JsonComplexType { RequiredInt = 10, OptionalInt = null },
                    JsonOwnedType = new JsonOwnedType { RequiredInt = 10, OptionalInt = null }
                },
                // OptionalInt is missing (not null).
                // Note that this requires a manual SQL update since EF's complex/owned type support always writes out the property (with null);
                // any change here requires updating JsonTranslationsQueryContext.SeedAsync as well.
                new()
                {
                    Id = 4,
                    JsonString = """{ "RequiredInt": 10 }""",
                    // SQL NULL
                    MaybeJsonString = null,
                    JsonComplexType = new JsonComplexType
                    {
                        RequiredInt = 10, OptionalInt = null // This will be replaced by a missing property
                    },
                    JsonOwnedType = new JsonOwnedType
                    {
                        RequiredInt = 10, OptionalInt = null // This will be replaced by a missing property
                    }
                }
            ];
    }

    protected JsonTranslationsQueryContext CreateContext()
        => Fixture.CreateContext();
}

public static class JsonTranslationsDbFunctionsExtensions
{
    public static string GetJsonDocument(this DbFunctions _)
        => """{"value":8}""";
}
