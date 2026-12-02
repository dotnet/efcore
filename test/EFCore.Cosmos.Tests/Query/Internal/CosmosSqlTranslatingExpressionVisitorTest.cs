// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Query.Internal;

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
    }

    private sealed class Detail
    {
        public string Value { get; set; } = "";
    }
}
