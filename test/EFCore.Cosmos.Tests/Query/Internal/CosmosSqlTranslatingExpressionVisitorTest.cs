// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Text.Json;
using Microsoft.Azure.Cosmos;
using Microsoft.EntityFrameworkCore.Query.Internal;
using Microsoft.EntityFrameworkCore.Storage.Json;

namespace Microsoft.EntityFrameworkCore.Cosmos;

public class CosmosSqlTranslatingExpressionVisitorTest
{
    [Theory, InlineData(false), InlineData(true)]
    public void Converted_complex_constants_are_not_parameterized(bool collection)
    {
        var options = CreateOptions();
        using var first = new Context(options, "A");
        using var second = new Context(options, "B");

        foreach (var context in new[] { first, second })
        {
            var query = collection
                ? context.Set<Entity>().Where(e => e.DetailsCollection == new List<Detail> { new() { Value = "constant" } })
                : context.Set<Entity>().Where(e => e.Details == new Detail { Value = "constant" });

            Assert.Equal(
                collection
                    ? """
SELECT VALUE c
FROM root c
WHERE (c["DetailsCollection"] = [{"Value":"constant:shared"}])
"""
                    : """
SELECT VALUE c
FROM root c
WHERE (c["Details"] = {"Value":"constant:shared"})
""",
                query.ToQueryString(),
                ignoreLineEndingDifferences: true);

            var queryContext = context.GetService<IQueryContextFactory>().Create();
            var executor = context.GetService<IQueryCompiler>().CreateCompiledQuery<IEnumerable<Entity>>(query.Expression);
            _ = executor(queryContext);
            Assert.Empty(queryContext.Parameters);
        }
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Converted_complex_parameters_use_the_executing_context(bool collection)
    {
        var options = CreateOptions();
        using var first = new Context(options, "A");
        using var second = new Context(options, "B");
        var value = new Detail { Value = "parameter" };
        var values = new List<Detail> { value };

        foreach (var context in new[] { first, second })
        {
            var query = collection
                ? context.Set<Entity>().Where(e => e.DetailsCollection == values)
                : context.Set<Entity>().Where(e => e.Details == value);
            var sql = query.ToQueryString();

            Assert.Contains($$"""{"Value":"parameter:{{context.Marker}}"}""", sql);
            Assert.DoesNotContain("context_constant", sql);

            var queryContext = context.GetService<IQueryContextFactory>().Create();
            var expression = ((QueryCompiler)context.GetService<IQueryCompiler>()).ExtractParameters(
                query.Expression, queryContext.Parameters, context.GetService<IDiagnosticsLogger<DbLoggerCategory.Query>>());
            _ = context.GetService<IDatabase>().CompileQuery<IEnumerable<Entity>>(expression, async: false)(queryContext);
            Assert.Equal(2, queryContext.Parameters.Count);
            Assert.DoesNotContain(queryContext.Parameters.Values, v => v is DbContext);
            Assert.Contains(
                queryContext.Parameters.Values,
                v => v is ReadOnlyMemory<byte> json
                    && System.Text.Encoding.UTF8.GetString(json.Span)
                        .Contains($$"""{"Value":"parameter:{{context.Marker}}"}""", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void Vector_distance_parameters_use_the_executing_context()
    {
        var options = CreateOptions();
        using var first = new Context(options, "A");
        using var second = new Context(options, "B");
        var vector = new float[] { 1, 2, 3 };

        static string GetSql(Context context, float[] vector)
            => context.Set<Entity>().Select(e => EF.Functions.VectorDistance(e.Vector, vector)).ToQueryString();

        var firstSql = GetSql(first, vector);
        Assert.Contains("[10,20,30]", firstSql);
        Assert.Contains("VectorDistance(c[\"Vector\"], @", firstSql);
        Assert.Contains("[100,200,300]", GetSql(second, vector));
    }

    [Fact]
    public void Repeated_entity_equality_uses_read_item_only_for_the_same_entity()
    {
        using var context = new Context(CreateOptions(), "A");
        var entity = new Entity { Id = "sample" };
        var other = new Entity { Id = "other" };

        var query = context.Set<Entity>().Where(e => e == entity);
        var pointRead = query.ToQueryString();

        Assert.Contains("ReadItemQueryAsync(", pointRead);
        Assert.Equal(pointRead, query.Where(e => e == entity).ToQueryString());
        Assert.DoesNotContain("ReadItemQueryAsync(", query.Where(e => e == other).ToQueryString());
    }

    private static DbContextOptions<Context> CreateOptions()
        => new DbContextOptionsBuilder<Context>()
            .UseCosmos(CosmosTestEnvironment.DefaultConnection, CosmosTestEnvironment.AuthToken, "ContextConverters")
            .Options;

    private sealed class Context(DbContextOptions<Context> options, string marker) : DbContext(options)
    {
        public string Marker { get; } = marker;
        public string ConstantMarker => "shared";

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var entity = modelBuilder.Entity<Entity>();
            entity.HasPartitionKey(e => e.Id);
            entity.Property(e => e.Vector)
                .IsVectorProperty(DistanceFunction.Euclidean, 3)
                .HasJsonValueReaderWriter<ContextVectorReaderWriter>();
            entity.ComplexProperty(e => e.Details).Property(e => e.Value)
                .HasConversion(new ValueConverter<string, string>(
                    (value, context) => value + ":" + (value == "constant"
                        ? ((Context)context!).ConstantMarker
                        : ((Context)context!).Marker),
                    (value, context) => value));
            entity.ComplexCollection(e => e.DetailsCollection).Property(e => e.Value)
                .HasConversion(new ValueConverter<string, string>(
                    (value, context) => value + ":" + (value == "constant"
                        ? ((Context)context!).ConstantMarker
                        : ((Context)context!).Marker),
                    (value, context) => value));
        }
    }

    private sealed class Entity
    {
        public string Id { get; set; } = "";
        public Detail Details { get; set; } = new();
        public List<Detail> DetailsCollection { get; set; } = [];
        public float[] Vector { get; set; } = [];
    }

    private sealed class Detail
    {
        public string Value { get; set; } = "";
    }

    public sealed class ContextVectorReaderWriter : JsonValueReaderWriter<float[]>
    {
        private static readonly JsonCollectionOfStructsReaderWriter<float[], float> ReaderWriter = new(JsonFloatReaderWriter.Instance);

        public override float[] FromJsonTyped(ref Utf8JsonReaderManager manager, DbContext? context = null, object? existingObject = null)
            => ((float[])ReaderWriter.FromJsonTyped(ref manager, context, existingObject)).Select(v => v / Scale(context)).ToArray();

        public override void ToJsonTyped(Utf8JsonWriter writer, float[] value, DbContext? context = null)
            => ReaderWriter.ToJsonTyped(writer, value.Select(v => v * Scale(context)).ToArray(), context);

        private static float Scale(DbContext? context)
            => context is Context c ? c.Marker == "A" ? 10 : 100 : 1;

        public override Expression ConstructorExpression
            => Expression.New(typeof(ContextVectorReaderWriter));
    }
}
