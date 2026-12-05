// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Query;

public class AdHocPrecompiledQuerySqliteTest(NonSharedFixture fixture, ITestOutputHelper testOutputHelper)
    : AdHocPrecompiledQueryRelationalTestBase(fixture, testOutputHelper)
{
    protected override bool AlwaysPrintGeneratedSources
        => false;

    protected override DbContextOptionsBuilder UseWindowFunctionAggregates(DbContextOptionsBuilder optionsBuilder)
    {
#pragma warning disable EF9001 // UseWindowFunctionAggregates is experimental
        new SqliteDbContextOptionsBuilder(optionsBuilder).UseWindowFunctionAggregates();
#pragma warning restore EF9001
        return optionsBuilder;
    }

    public override async Task Coalesce_nullable_long_in_anonymous_projection()
    {
        await base.Coalesce_nullable_long_in_anonymous_projection();

        AssertSql(
            """
SELECT COALESCE("r"."SizeBytes", 0) AS "SizeBytes"
FROM "Records" AS "r"
ORDER BY "r"."Id"
""");
    }

    [Fact]
    public async Task JsonExtract_single_path()
    {
        var contextFactory = await InitializeNonSharedTest<JsonContext>();
        await using (var context = contextFactory.CreateDbContext())
        {
            context.JsonEntities.Add(new JsonEntity { JsonThing = new JsonThing { StringProperty = "value" }, IntList = [42] });
            await context.SaveChangesAsync();
        }

        await Test(
            """
await using var context = new AdHocPrecompiledQueryRelationalTestBase.JsonContext(dbContextOptions);
var result = context.JsonEntities.Select(e => new
{
    Text = EF.Functions.JsonExtract<string>(e.JsonThing, "$.StringProperty"),
    Number = EF.Functions.JsonExtract<int>(e.IntList, "$[0]"),
    NumberAsText = EF.Functions.JsonExtract(e.IntList, new[] { "$[0]" }),
    NumbersAsJson = EF.Functions.JsonExtract(e.IntList, "$[0]", "$[1]"),
    Matches = EF.Functions.JsonExtract<int>(e.IntList, "$[0]") == 42,
    InstanceEquals = 42.Equals(EF.Functions.JsonExtract<int>(e.IntList, "$[0]")),
    NumberAsString = EF.Functions.JsonExtract<string>(e.IntList, "$[0]"),
    Constant = EF.Functions.JsonExtract<long>("{\"number\":\"8\"}", "$.number"),
    Missing = EF.Functions.JsonExtract<int?>(e.IntList, "$[1]"),
    Fallback = EF.Functions.JsonExtract<string>(e.JsonThing, "$.missing") ?? "don't"
}).Single();
Assert.Equal("value", result.Text);
Assert.Equal(42, result.Number);
Assert.Equal("42", result.NumberAsText);
Assert.Equal("[42,null]", result.NumbersAsJson);
Assert.True(result.InstanceEquals);
Assert.Equal("42", result.NumberAsString);
Assert.Equal(8L, result.Constant);
Assert.Null(result.Missing);
Assert.True(result.Matches);
Assert.Equal("don't", result.Fallback);
""",
            typeof(JsonContext),
            contextFactory.GetOptions());
    }

    [Fact]
    public async Task JsonExtract_typed_mapping_with_runtime_command_cache()
    {
        var contextFactory = await InitializeNonSharedTest<JsonContext>();
        await using (var context = contextFactory.CreateDbContext())
        {
            context.JsonEntities.Add(new JsonEntity { JsonThing = new JsonThing { StringProperty = "value" }, IntList = [42] });
            await context.SaveChangesAsync();
        }

        await Test(
            """
await using var context = new AdHocPrecompiledQueryRelationalTestBase.JsonContext(dbContextOptions);
string? a = "a", b = "b", c = "c", d = null;
long fallback = 8;
var result = context.JsonEntities
    .Where(e => e.JsonThing.StringProperty != a && e.JsonThing.StringProperty != b
        && e.JsonThing.StringProperty != c && e.JsonThing.StringProperty != d)
    .Select(e => new
    {
        Literal = EF.Functions.JsonExtract<string>(e.JsonThing, "$.missing") ?? "fallback",
        Parameter = EF.Functions.JsonExtract<long?>(e.JsonThing, "$.missing") ?? fallback
    })
    .Single();
Assert.Equal("fallback", result.Literal);
Assert.Equal(8L, result.Parameter);
""",
            typeof(JsonContext),
            contextFactory.GetOptions(),
            interceptorCodeAsserter: code =>
            {
                Assert.Contains("RelationalCommandCache", code);
            });
    }

    [Fact]
    public async Task JsonExtract_conditional_parameter()
    {
        var contextFactory = await InitializeNonSharedTest<JsonContext>();
        await using (var context = contextFactory.CreateDbContext())
        {
            context.JsonEntities.Add(new JsonEntity { JsonThing = new JsonThing { StringProperty = "value" }, IntList = [42] });
            await context.SaveChangesAsync();
        }

        await Test(
            """
await using var context = new AdHocPrecompiledQueryRelationalTestBase.JsonContext(dbContextOptions);
var fallback = 8;
var result = context.JsonEntities
    .Select(e => e.Id == 0 ? EF.Functions.JsonExtract<int>(e.IntList, "$[0]") : fallback)
    .Single();
Assert.Equal(8, result);
""",
            typeof(JsonContext),
            contextFactory.GetOptions());
    }

    protected override ITestStoreFactory NonSharedTestStoreFactory
        => SqliteTestStoreFactory.Instance;

    protected override PrecompiledQueryTestHelpers PrecompiledQueryTestHelpers
        => SqlitePrecompiledQueryTestHelpers.Instance;
}
