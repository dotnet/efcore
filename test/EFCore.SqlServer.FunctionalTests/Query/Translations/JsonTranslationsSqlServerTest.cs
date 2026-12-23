// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Xunit.Sdk;

namespace Microsoft.EntityFrameworkCore.Query.Translations;

public class JsonTranslationsSqlServerTest : JsonTranslationsRelationalTestBase<
    JsonTranslationsSqlServerTest.JsonTranslationsQuerySqlServerFixture>
{
    public JsonTranslationsSqlServerTest(JsonTranslationsQuerySqlServerFixture fixture, ITestOutputHelper testOutputHelper)
        : base(fixture)
    {
        Fixture.TestSqlLoggerFactory.Clear();
        Fixture.TestSqlLoggerFactory.SetTestOutputHelper(testOutputHelper);
    }

    public override async Task JsonPathExists_on_scalar_string_column()
    {
        if (!SqlServerTestEnvironment.IsFunctions2022Supported)

        {
            throw SkipException.ForSkip("Requires IsFunctions2022Supported");
        }

        await base.JsonPathExists_on_scalar_string_column();

        AssertSql(
            """
SELECT [j].[Id], [j].[JsonString], [j].[MaybeJsonString], [j].[JsonComplexType], [j].[JsonOwnedType]
FROM [JsonEntities] AS [j]
WHERE JSON_PATH_EXISTS([j].[JsonString], N'$.OptionalInt') = 1
""");
    }

    public override async Task JsonPathExists_on_complex_property()
    {
        if (!SqlServerTestEnvironment.IsFunctions2022Supported)

        {
            throw SkipException.ForSkip("Requires IsFunctions2022Supported");
        }

        await base.JsonPathExists_on_complex_property();

        AssertSql(
            """
SELECT [j].[Id], [j].[JsonString], [j].[MaybeJsonString], [j].[JsonComplexType], [j].[JsonOwnedType]
FROM [JsonEntities] AS [j]
WHERE JSON_PATH_EXISTS([j].[JsonComplexType], N'$.OptionalInt') = 1
""");
    }

    public override async Task JsonPathExists_on_owned_entity()
    {
        if (!SqlServerTestEnvironment.IsFunctions2022Supported)

        {
            throw SkipException.ForSkip("Requires IsFunctions2022Supported");
        }

        await base.JsonPathExists_on_owned_entity();

        AssertSql(
            """
SELECT [j].[Id], [j].[JsonString], [j].[MaybeJsonString], [j].[JsonComplexType], [j].[JsonOwnedType]
FROM [JsonEntities] AS [j]
WHERE JSON_PATH_EXISTS([j].[JsonOwnedType], N'$.OptionalInt') = 1
""");
    }

    // Note that ISJSON() is supported from SQL Server 2016 (compatibility level 130), so unlike JsonPathExists above these tests
    // need no version gating; the translation itself is gated on the configured compatibility level.
    public override async Task IsJson_on_scalar_string_column()
    {
        await base.IsJson_on_scalar_string_column();

        AssertSql(
            """
SELECT [j].[Id], [j].[JsonString], [j].[MaybeJsonString], [j].[JsonComplexType], [j].[JsonOwnedType]
FROM [JsonEntities] AS [j]
WHERE ISJSON([j].[MaybeJsonString]) = 1
""");
    }

    public override async Task IsJson_negated_on_scalar_string_column()
    {
        await base.IsJson_negated_on_scalar_string_column();

        AssertSql(
            """
SELECT [j].[Id], [j].[JsonString], [j].[MaybeJsonString], [j].[JsonComplexType], [j].[JsonOwnedType]
FROM [JsonEntities] AS [j]
WHERE ISJSON([j].[MaybeJsonString]) <> 1 OR [j].[MaybeJsonString] IS NULL
""");
    }

    public override async Task IsJson_on_complex_property()
    {
        await base.IsJson_on_complex_property();

        AssertSql(
            """
SELECT [j].[Id], [j].[JsonString], [j].[MaybeJsonString], [j].[JsonComplexType], [j].[JsonOwnedType]
FROM [JsonEntities] AS [j]
WHERE ISJSON([j].[JsonComplexType]) = 1
""");
    }

    public override async Task IsJson_on_owned_entity()
    {
        await base.IsJson_on_owned_entity();

        AssertSql(
            """
SELECT [j].[Id], [j].[JsonString], [j].[MaybeJsonString], [j].[JsonComplexType], [j].[JsonOwnedType]
FROM [JsonEntities] AS [j]
WHERE ISJSON([j].[JsonOwnedType]) = 1
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public override async Task IsJson_document_from_client_extension_helper(bool async)
    {
        await base.IsJson_document_from_client_extension_helper(async);

        AssertSql(
            """
@GetJsonDocument='{"value":8}' (Size = 4000)

SELECT [j].[Id]
FROM [JsonEntities] AS [j]
WHERE ISJSON(@GetJsonDocument) = 1
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonValue_decimal_conversion_preserves_native_parameter_binding(bool async)
    {
        await using var context = CreateContext();
        var amount = 1234567890123456.78m;
        var values = context.Set<JsonConvertedEntity>()
            .Select(e => Convert.ToDecimal(EF.Functions.JsonValue(e.JsonString, "$.number")));

        foreach (var source in new[] { values, values.Distinct() })
        {
            var query = source.Select(value => new { Forward = value + amount, Reverse = amount + value });
            var result = async ? await query.SingleAsync() : query.Single();

            Assert.Equal(1234567890123464.78m, result.Forward);
            Assert.Equal(1234567890123464.78m, result.Reverse);
        }

        AssertSql(
            """
@amount='1234567890123456.78' (Precision = 18) (Scale = 2)

SELECT TOP(2) CONVERT(decimal(18, 2), JSON_VALUE([j].[JsonString], N'$.number')) + @amount AS [Forward], @amount + CONVERT(decimal(18, 2), JSON_VALUE([j].[JsonString], N'$.number')) AS [Reverse]
FROM [JsonConvertedEntity] AS [j]
""",
            //
            """
@amount='1234567890123456.78' (Precision = 18) (Scale = 2)

SELECT TOP(2) [j0].[c] + @amount AS [Forward], @amount + [j0].[c] AS [Reverse]
FROM (
    SELECT DISTINCT CONVERT(decimal(18, 2), JSON_VALUE([j].[JsonString], N'$.number')) AS [c]
    FROM [JsonConvertedEntity] AS [j]
) AS [j0]
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonValue_scalar_and_parameterized_path(bool async)
    {
        await using var context = CreateContext();
        var path = "$.OptionalInt";
        var query = context.JsonEntities.OrderBy(e => e.Id)
            .Select(e => EF.Functions.JsonValue(e.JsonString, path));

        var results = async ? await query.ToListAsync() : query.ToList();

        Assert.Equal(new string?[] { "8", "9", null, null }, results);
        AssertSql(
            """
@path='$.OptionalInt' (Size = 4000)

SELECT JSON_VALUE([j].[JsonString], @path)
FROM [JsonEntities] AS [j]
ORDER BY [j].[Id]
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonValue_set_operation_long_fallback_is_not_truncated(bool async)
    {
        await using var context = CreateContext();
        var entities = context.Set<JsonConvertedEntity>();
        var present = entities.Select(e => (string?)"present");
        var missing = entities.Select(e => EF.Functions.JsonValue(e.JsonString, "$.missing"));
        var fallback = new string('x', 5000);

        foreach (var source in new[] { present.Concat(missing), missing.Concat(present) })
        {
            var query = source.Select(value => value ?? fallback);
            var results = async ? await query.ToListAsync() : query.ToList();

            Assert.Equal(new[] { "present", fallback }, results.Order(StringComparer.Ordinal));
            Assert.DoesNotContain("ISNULL(", query.ToQueryString());
        }
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task Json_functions_ExecuteUpdate_rejects_converted_targets(bool async)
    {
        await using var context = CreateContext();
        await context.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var transaction = await context.Database.BeginTransactionAsync();
            var entities = context.Set<JsonConvertedEntity>();
            Action<UpdateSettersBuilder<JsonConvertedEntity>>[] setters =
            [
                s => s.SetProperty(e => e.ConvertedNumber, e => Convert.ToInt64(EF.Functions.JsonValue(e.JsonString, "$.number"))),
                s => s.SetProperty(e => e.ConvertedText, e => EF.Functions.JsonValue(e.JsonString, "$.value")!),
                s => s.SetProperty(e => e.ConvertedText, e => EF.Functions.JsonQuery(e.JsonString, "$")!)
            ];

            foreach (var setter in setters)
            {
                if (async)
                {
                    await Assert.ThrowsAsync<InvalidOperationException>(() => entities.ExecuteUpdateAsync(setter));
                }
                else
                {
                    Assert.Throws<InvalidOperationException>(() => entities.ExecuteUpdate(setter));
                }
            }

            Assert.Equal(
                1, async
                    ? await entities.ExecuteUpdateAsync(s => s.SetProperty(e => e.JsonString, e => EF.Functions.JsonQuery(e.JsonString, "$")!))
                    : entities.ExecuteUpdate(s => s.SetProperty(e => e.JsonString, e => EF.Functions.JsonQuery(e.JsonString, "$")!)));

            var query = entities.Select(e => new { e.JsonString, e.ConvertedNumber, e.ConvertedText });
            var result = async ? await query.SingleAsync() : query.Single();
            Assert.Equal("""{"value":"converted","number":8}""", result.JsonString);
            Assert.Equal(8, result.ConvertedNumber);
            Assert.Equal("fallback", result.ConvertedText);
        });
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonValue_long_fallback_is_not_truncated(bool async)
    {
        await using var context = CreateContext();
        var fallback = new string('x', 5000);
        var query = context.JsonEntities.Where(e => e.Id == 1).Select(e => new
        {
            Missing = EF.Functions.JsonValue(e.JsonString, "$.missing") ?? fallback,
            Present = EF.Functions.JsonValue(e.JsonString, "$.RequiredInt") ?? fallback,
            MissingObject = EF.Functions.JsonQuery(e.JsonString, "$.missing") ?? fallback
        });

        var result = async ? await query.SingleAsync() : query.Single();

        Assert.Equal(fallback, result.Missing);
        Assert.Equal("8", result.Present);
        Assert.Equal(fallback, result.MissingObject);
        AssertSql(
            """
@fallback='xxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx' (Size = 5000)
@fallback0='xxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx' (Size = 5000)

SELECT TOP(2) COALESCE(JSON_VALUE([j].[JsonString], N'$.missing'), @fallback) AS [Missing], COALESCE(JSON_VALUE([j].[JsonString], N'$.RequiredInt'), @fallback) AS [Present], COALESCE(CAST(JSON_QUERY([j].[JsonString], N'$.missing') AS nvarchar(max)), @fallback0) AS [MissingObject]
FROM [JsonEntities] AS [j]
WHERE [j].[Id] = 1
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonValue_literal_document_and_computed_path(bool async)
    {
        await using var context = CreateContext();
        var query = context.JsonEntities.OrderBy(e => e.Id)
            .Select(e => EF.Functions.JsonValue("""{"value":"constant"}""", e.Id == 1 ? "$.value" : "$.missing"));

        var results = async ? await query.ToListAsync() : query.ToList();

        Assert.Equal(new string?[] { "constant", null, null, null }, results);
        AssertSql(
            """
SELECT JSON_VALUE(N'{"value":"constant"}', CASE
    WHEN [j].[Id] = 1 THEN N'$.value'
    ELSE N'$.missing'
END)
FROM [JsonEntities] AS [j]
ORDER BY [j].[Id]
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonValue_complex_and_owned_json(bool async)
    {
        await using var context = CreateContext();
        var query = context.JsonEntities.OrderBy(e => e.Id)
            .Select(e => new
            {
                Complex = EF.Functions.JsonValue(e.JsonComplexType, "$.RequiredInt"),
                Owned = EF.Functions.JsonValue(e.JsonOwnedType, "$.RequiredInt")
            });

        var results = async ? await query.ToListAsync() : query.ToList();

        Assert.Equal(new[] { "8", "9", "10", "10" }, results.Select(e => e.Complex));
        Assert.Equal(new[] { "8", "9", "10", "10" }, results.Select(e => e.Owned));
        AssertSql(
            """
SELECT JSON_VALUE([j].[JsonComplexType], N'$.RequiredInt') AS [Complex], JSON_VALUE([j].[JsonOwnedType], N'$.RequiredInt') AS [Owned]
FROM [JsonEntities] AS [j]
ORDER BY [j].[Id]
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonQuery_and_null_comparison(bool async)
    {
        await using var context = CreateContext();
        var query = context.JsonEntities
            .Where(e => EF.Functions.JsonValue(e.JsonString, "$.OptionalInt") == null)
            .OrderBy(e => e.Id)
            .Select(e => new { e.Id, Json = EF.Functions.JsonQuery(e.JsonString, "$") });

        var results = async ? await query.ToListAsync() : query.ToList();

        Assert.Equal(new[] { 3, 4 }, results.Select(e => e.Id));
        Assert.Equal(10, JsonNode.Parse(results[0].Json!)!["RequiredInt"]!.GetValue<int>());
        Assert.Equal(10, JsonNode.Parse(results[1].Json!)!["RequiredInt"]!.GetValue<int>());
        AssertSql(
            """
SELECT [j].[Id], CAST(JSON_QUERY([j].[JsonString], N'$') AS nvarchar(max)) AS [Json]
FROM [JsonEntities] AS [j]
WHERE JSON_VALUE([j].[JsonString], N'$.OptionalInt') IS NULL
ORDER BY [j].[Id]
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonValue_and_JsonQuery_with_constant_document(bool async)
    {
        await using var context = CreateContext();
        var json = """{"number":42,"text":"hello","array":[1,2],"object":{"x":1},"null":null}""";
        var query = context.JsonEntities.Where(e => e.Id == 1).Select(e => new
        {
            Number = EF.Functions.JsonValue(json, "$.number"),
            Text = EF.Functions.JsonValue(json, "$.text"),
            ArrayAsScalar = EF.Functions.JsonValue(json, "$.array"),
            Missing = EF.Functions.JsonValue(json, "$.missing"),
            Null = EF.Functions.JsonValue(json, "$.null"),
            Array = EF.Functions.JsonQuery(json, "$.array"),
            Object = EF.Functions.JsonQuery(json, "$.object"),
            ScalarAsJson = EF.Functions.JsonQuery(json, "$.number")
        });

        var result = async ? await query.SingleAsync() : query.Single();

        Assert.Equal("42", result.Number);
        Assert.Equal("hello", result.Text);
        Assert.Null(result.ArrayAsScalar);
        Assert.Null(result.Missing);
        Assert.Null(result.Null);
        Assert.Equal("[1,2]", result.Array);
        Assert.Equal("""{"x":1}""", result.Object);
        Assert.Null(result.ScalarAsJson);
        AssertSql(
            """
@json='{"number":42,"text":"hello","array":[1,2],"object":{"x":1},"null":null}' (Size = 4000)

SELECT TOP(2) JSON_VALUE(@json, N'$.number') AS [Number], JSON_VALUE(@json, N'$.text') AS [Text], JSON_VALUE(@json, N'$.array') AS [ArrayAsScalar], JSON_VALUE(@json, N'$.missing') AS [Missing], JSON_VALUE(@json, N'$.null') AS [Null], CAST(JSON_QUERY(@json, N'$.array') AS nvarchar(max)) AS [Array], CAST(JSON_QUERY(@json, N'$.object') AS nvarchar(max)) AS [Object], CAST(JSON_QUERY(@json, N'$.number') AS nvarchar(max)) AS [ScalarAsJson]
FROM [JsonEntities] AS [j]
WHERE [j].[Id] = 1
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonValue_on_value_converted_column(bool async)
    {
        await using var context = CreateContext();
        var query = context.Set<JsonConvertedEntity>().Select(e => EF.Functions.JsonValue(e.Json, "$.value"));

        var result = async ? await query.SingleAsync() : query.Single();

        Assert.Equal("converted", result);
        AssertSql(
            """
SELECT TOP(2) JSON_VALUE([j].[Json], N'$.value')
FROM [JsonConvertedEntity] AS [j]
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonValue_and_JsonQuery_with_converted_fallback_preserve_model_values(bool async)
    {
        await using var context = CreateContext();
        var query = context.Set<JsonConvertedEntity>().Select(e => new
        {
            Present = EF.Functions.JsonValue(e.JsonString, "$.value") ?? e.ConvertedText,
            Missing = EF.Functions.JsonValue(e.JsonString, "$.missing") ?? e.ConvertedText,
            QueryPresent = EF.Functions.JsonQuery(e.JsonString, "$") ?? e.ConvertedText,
            QueryMissing = EF.Functions.JsonQuery(e.JsonString, "$.missing") ?? e.ConvertedText,
            Conditional = e.Id == 1 ? EF.Functions.JsonValue(e.JsonString, "$.value") : e.ConvertedText,
            ReverseConditional = e.Id != 1 ? e.ConvertedText : EF.Functions.JsonValue(e.JsonString, "$.value"),
            Nested = (EF.Functions.JsonValue(e.JsonString, "$.missing") ?? EF.Functions.JsonValue(e.JsonString, "$.value"))
                ?? e.ConvertedText,
            ConvertedDocument = EF.Functions.JsonValue(e.Json, "$.value") ?? "fallback"
        });

        var result = async ? await query.SingleAsync() : query.Single();

        Assert.Equal("converted", result.Present);
        Assert.Equal("fallback", result.Missing);
        Assert.Equal("""{"value":"converted","number":8}""", result.QueryPresent);
        Assert.Equal("fallback", result.QueryMissing);
        Assert.Equal("converted", result.Conditional);
        Assert.Equal("converted", result.ReverseConditional);
        Assert.Equal("converted", result.Nested);
        Assert.Equal("converted", result.ConvertedDocument);
    }

    [Fact]
    public void JsonValue_and_JsonQuery_concat_with_compatible_projections()
    {
        using var context = CreateContext();
        var entities = context.Set<JsonConvertedEntity>();
        var textValues = entities.Select(e => "fallback");
        (IQueryable<string?> Query, string Expected)[] projections =
        [
            (entities.Select(e => EF.Functions.JsonValue(e.JsonString, "$.value")), "converted"),
            (entities.Select(e => EF.Functions.JsonQuery(e.JsonString, "$")), """{"value":"converted","number":8}""")
        ];

        foreach (var (jsonValues, expected) in projections)
        {
            var expectedValues = new[] { expected, "fallback" }.Order(StringComparer.Ordinal);
            Assert.Equal(expectedValues, jsonValues.Concat(textValues).ToList().Order(StringComparer.Ordinal));
            Assert.Equal(expectedValues, textValues.Concat(jsonValues).ToList().Order(StringComparer.Ordinal));
        }

        AssertSql(
            """
SELECT JSON_VALUE([j].[JsonString], N'$.value') AS [c]
FROM [JsonConvertedEntity] AS [j]
UNION ALL
SELECT N'fallback' AS [c]
FROM [JsonConvertedEntity] AS [j0]
""",
            //
            """
SELECT N'fallback' AS [c]
FROM [JsonConvertedEntity] AS [j]
UNION ALL
SELECT JSON_VALUE([j0].[JsonString], N'$.value') AS [c]
FROM [JsonConvertedEntity] AS [j0]
""",
            //
            """
SELECT CAST(JSON_QUERY([j].[JsonString], N'$') AS nvarchar(max)) AS [c]
FROM [JsonConvertedEntity] AS [j]
UNION ALL
SELECT N'fallback' AS [c]
FROM [JsonConvertedEntity] AS [j0]
""",
            //
            """
SELECT N'fallback' AS [c]
FROM [JsonConvertedEntity] AS [j]
UNION ALL
SELECT CAST(JSON_QUERY([j0].[JsonString], N'$') AS nvarchar(max)) AS [c]
FROM [JsonConvertedEntity] AS [j0]
""");
    }

    [Fact]
    public void JsonValue_and_JsonQuery_set_operations_preserve_provenance_for_composition()
    {
        using var context = CreateContext();
        var entities = context.Set<JsonConvertedEntity>();
        var nativeValues = entities.Select(e => new { Value = (string?)"present", e.ConvertedText });
        var jsonProjections = new[]
        {
            entities.Select(e => new { Value = EF.Functions.JsonValue(e.JsonString, "$.missing"), e.ConvertedText }),
            entities.Select(e => new { Value = EF.Functions.JsonQuery(e.JsonString, "$.missing"), e.ConvertedText })
        };

        foreach (var jsonValues in jsonProjections)
        {
            foreach (var query in new[]
                     {
                         nativeValues.Concat(jsonValues), jsonValues.Concat(nativeValues),
                         nativeValues.Union(jsonValues), jsonValues.Union(nativeValues)
                     })
            {
                var results = query.Select(e => e.Value ?? e.ConvertedText).ToList();

                Assert.Equal(new[] { "fallback", "present" }, results.Order(StringComparer.Ordinal));
                Assert.Throws<InvalidOperationException>(
                    () => query.Where(e => (e.Value ?? e.ConvertedText) == "fallback").ToQueryString());
            }
        }

        AssertSql(
            """
SELECT N'present' AS [Value], [j].[ConvertedText]
FROM [JsonConvertedEntity] AS [j]
UNION ALL
SELECT JSON_VALUE([j0].[JsonString], N'$.missing') AS [Value], [j0].[ConvertedText]
FROM [JsonConvertedEntity] AS [j0]
""",
            //
            """
SELECT JSON_VALUE([j].[JsonString], N'$.missing') AS [Value], [j].[ConvertedText]
FROM [JsonConvertedEntity] AS [j]
UNION ALL
SELECT N'present' AS [Value], [j0].[ConvertedText]
FROM [JsonConvertedEntity] AS [j0]
""",
            //
            """
SELECT N'present' AS [Value], [j].[ConvertedText]
FROM [JsonConvertedEntity] AS [j]
UNION
SELECT JSON_VALUE([j0].[JsonString], N'$.missing') AS [Value], [j0].[ConvertedText]
FROM [JsonConvertedEntity] AS [j0]
""",
            //
            """
SELECT JSON_VALUE([j].[JsonString], N'$.missing') AS [Value], [j].[ConvertedText]
FROM [JsonConvertedEntity] AS [j]
UNION
SELECT N'present' AS [Value], [j0].[ConvertedText]
FROM [JsonConvertedEntity] AS [j0]
""",
            //
            """
SELECT N'present' AS [Value], [j].[ConvertedText]
FROM [JsonConvertedEntity] AS [j]
UNION ALL
SELECT CAST(JSON_QUERY([j0].[JsonString], N'$.missing') AS nvarchar(max)) AS [Value], [j0].[ConvertedText]
FROM [JsonConvertedEntity] AS [j0]
""",
            //
            """
SELECT CAST(JSON_QUERY([j].[JsonString], N'$.missing') AS nvarchar(max)) AS [Value], [j].[ConvertedText]
FROM [JsonConvertedEntity] AS [j]
UNION ALL
SELECT N'present' AS [Value], [j0].[ConvertedText]
FROM [JsonConvertedEntity] AS [j0]
""",
            //
            """
SELECT N'present' AS [Value], [j].[ConvertedText]
FROM [JsonConvertedEntity] AS [j]
UNION
SELECT CAST(JSON_QUERY([j0].[JsonString], N'$.missing') AS nvarchar(max)) AS [Value], [j0].[ConvertedText]
FROM [JsonConvertedEntity] AS [j0]
""",
            //
            """
SELECT CAST(JSON_QUERY([j].[JsonString], N'$.missing') AS nvarchar(max)) AS [Value], [j].[ConvertedText]
FROM [JsonConvertedEntity] AS [j]
UNION
SELECT N'present' AS [Value], [j0].[ConvertedText]
FROM [JsonConvertedEntity] AS [j0]
""");
    }

    public override async Task Set_operations_with_converted_projection_and_null(bool async)
    {
        await base.Set_operations_with_converted_projection_and_null(async);

        AssertSql(
            """
SELECT [j].[ConvertedText]
FROM [JsonConvertedEntity] AS [j]
UNION ALL
SELECT NULL AS [ConvertedText]
FROM [JsonConvertedEntity] AS [j0]
""",
            //
            """
SELECT NULL AS [c]
FROM [JsonConvertedEntity] AS [j]
UNION ALL
SELECT [j0].[ConvertedText] AS [c]
FROM [JsonConvertedEntity] AS [j0]
""",
            //
            """
SELECT [j].[ConvertedText]
FROM [JsonConvertedEntity] AS [j]
UNION
SELECT NULL AS [ConvertedText]
FROM [JsonConvertedEntity] AS [j0]
""",
            //
            """
SELECT NULL AS [c]
FROM [JsonConvertedEntity] AS [j]
UNION
SELECT [j0].[ConvertedText] AS [c]
FROM [JsonConvertedEntity] AS [j0]
""");
    }

    public override void Set_operations_with_incompatible_null_converters_are_not_translated()
    {
        base.Set_operations_with_incompatible_null_converters_are_not_translated();

        AssertSql();
    }

    [Fact]
    public void JsonValue_and_JsonQuery_set_operations_with_converted_projection_are_not_translated()
    {
        using var context = CreateContext();
        var entities = context.Set<JsonConvertedEntity>();
        IQueryable<string?>[] jsonProjections =
        [
            entities.Select(e => EF.Functions.JsonValue(e.JsonString, "$.value")),
            entities.Select(e => EF.Functions.JsonQuery(e.JsonString, "$"))
        ];
        var convertedValues = entities.Select(e => e.ConvertedText);

        foreach (var jsonValues in jsonProjections)
        {
            foreach (var query in new[]
                     {
                         jsonValues.Concat(convertedValues), convertedValues.Concat(jsonValues),
                         jsonValues.Union(convertedValues), convertedValues.Union(jsonValues),
                         jsonValues.Intersect(convertedValues), convertedValues.Intersect(jsonValues),
                         jsonValues.Except(convertedValues), convertedValues.Except(jsonValues)
                     })
            {
                Assert.Equal(
                    RelationalStrings.SetOperationsWithDifferentValueConverters,
                    Assert.Throws<InvalidOperationException>(() => query.ToQueryString()).Message);
            }
        }

        AssertSql();
    }

    [Fact]
    public void Json_functions_with_converted_path_are_not_translated()
    {
        using var context = CreateContext();
        var entities = context.Set<JsonConvertedEntity>();

        Assert.Throws<InvalidOperationException>(
            () => entities.Where(e => EF.Functions.JsonValue(e.JsonString, e.ConvertedText) != null).ToQueryString());
        Assert.Throws<InvalidOperationException>(
            () => entities.Where(e => EF.Functions.JsonQuery(e.JsonString, e.ConvertedText) != null).ToQueryString());
        Assert.Throws<InvalidOperationException>(
            () => entities.Where(e => EF.Functions.JsonPathExists(e.JsonString, e.ConvertedText)).ToQueryString());
        Assert.Throws<InvalidOperationException>(
            () => entities.Where(e => EF.Functions.JsonValue(
                e.JsonString, e.Id == 1 ? e.ConvertedText : "$.value") != null).ToQueryString());
        Assert.Throws<InvalidOperationException>(
            () => entities.Where(e => EF.Functions.JsonValue(e.JsonString, e.ConvertedText + ".value") != null).ToQueryString());
        Assert.Throws<InvalidOperationException>(
            () => entities.Where(e => EF.Functions.JsonValue(
                e.JsonString, entities.OrderBy(x => x.Id).Select(x => x.ConvertedText).First()) != null).ToQueryString());
#pragma warning disable EF9106 // JsonContains is experimental
        Assert.Throws<InvalidOperationException>(
            () => entities.Where(e => EF.Functions.JsonContains(e.JsonString, "converted", e.ConvertedText) == 1).ToQueryString());
#pragma warning restore EF9106
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonValue_path_with_converted_property_in_condition(bool async)
    {
        await using var context = CreateContext();
        var query = context.Set<JsonConvertedEntity>()
            .Select(e => EF.Functions.JsonValue(e.JsonString, e.ConvertedText == "fallback" ? "$.value" : "$.missing"));

        var result = async ? await query.SingleAsync() : query.Single();

        Assert.Equal("converted", result);
    }

    [Fact]
    public void JsonValue_with_converted_property_in_predicate_is_not_translated()
    {
        using var context = CreateContext();
        var entities = context.Set<JsonConvertedEntity>();

        Assert.Throws<InvalidOperationException>(
            () => entities.Where(e => (EF.Functions.JsonValue(e.JsonString, "$.missing") ?? e.ConvertedText) == "fallback")
                .ToQueryString());
        Assert.Throws<InvalidOperationException>(
            () => entities.Where(e => EF.Functions.JsonValue(e.JsonString, "$.value") == e.ConvertedText).ToQueryString());
        Assert.Throws<InvalidOperationException>(
            () => entities.Where(e => e.ConvertedText.Equals(EF.Functions.JsonValue(e.JsonString, "$.value"))).ToQueryString());
        Assert.Throws<InvalidOperationException>(
            () => entities.Where(e => object.Equals(EF.Functions.JsonValue(e.JsonString, "$.value"), e.ConvertedText))
                .ToQueryString());
        Assert.Throws<InvalidOperationException>(
            () => entities.Where(e => Convert.ToInt64(EF.Functions.JsonValue(e.JsonString, "$.number")) == e.ConvertedNumber)
                .ToQueryString());
        Assert.Throws<InvalidOperationException>(
            () => entities.Where(e => e.ConvertedNumber.Equals(Convert.ToInt64(EF.Functions.JsonValue(e.JsonString, "$.number"))))
                .ToQueryString());
        Assert.Throws<InvalidOperationException>(
            () => entities.Select(e => new
                {
                    Number = Convert.ToInt64(EF.Functions.JsonValue(e.JsonString, "$.number")), e.ConvertedNumber
                }).Distinct()
                .Where(e => e.Number == e.ConvertedNumber)
                .ToQueryString());
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonValue_independent_converted_predicates(bool async)
    {
        await using var context = CreateContext();
        var query = context.Set<JsonConvertedEntity>()
            .Where(e => e.ConvertedNumber == 8 && Convert.ToInt64(EF.Functions.JsonValue(e.JsonString, "$.number")) == 8)
            .Select(e => new
            {
                e.Id,
                Conditional = e.Id == 1
                    ? Convert.ToInt64(EF.Functions.JsonValue(e.JsonString, "$.number")) == 8
                    : e.ConvertedNumber == 8,
                Reversed = e.Id != 1
                    ? Convert.ToInt64(EF.Functions.JsonValue(e.JsonString, "$.number")) == 8
                    : e.ConvertedNumber == 8
            });

        var result = async ? await query.SingleAsync() : query.Single();

        Assert.Equal(1, result.Id);
        Assert.True(result.Conditional);
        Assert.True(result.Reversed);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonValue_compare_to_converted_property_preserves_model_values(bool async)
    {
        await using var context = CreateContext();
        var query = context.Set<JsonConvertedEntity>().Select(e => new
        {
            Forward = e.ConvertedNumber.CompareTo(Convert.ToInt64(EF.Functions.JsonValue(e.JsonString, "$.number"))),
            Reverse = Convert.ToInt64(EF.Functions.JsonValue(e.JsonString, "$.number")).CompareTo(e.ConvertedNumber)
        });

        var result = async ? await query.SingleAsync() : query.Single();

        Assert.Equal(0, result.Forward);
        Assert.Equal(0, result.Reverse);
        AssertSql(
            """
SELECT TOP(2) [j].[ConvertedNumber], CONVERT(bigint, JSON_VALUE([j].[JsonString], N'$.number')), CONVERT(bigint, JSON_VALUE([j].[JsonString], N'$.number'))
FROM [JsonConvertedEntity] AS [j]
""");
    }

    [Fact]
    public void JsonValue_compare_to_converted_property_in_predicate_is_not_translated()
    {
        using var context = CreateContext();
        var query = context.Set<JsonConvertedEntity>().Where(e =>
            e.ConvertedNumber.CompareTo(Convert.ToInt64(EF.Functions.JsonValue(e.JsonString, "$.number"))) == e.Id - 1);

        Assert.Throws<InvalidOperationException>(() => query.ToQueryString());
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonValue_converted_fallback_after_distinct_preserves_model_values(bool async)
    {
        await using var context = CreateContext();
        var query = context.Set<JsonConvertedEntity>()
            .Select(e => new { Value = EF.Functions.JsonValue(e.JsonString, "$.missing"), e.ConvertedText })
            .Distinct()
            .Select(e => e.Value ?? e.ConvertedText);

        var result = async ? await query.SingleAsync() : query.Single();

        Assert.Equal("fallback", result);
        AssertSql(
            """
SELECT TOP(2) [j0].[Value], [j0].[ConvertedText]
FROM (
    SELECT DISTINCT JSON_VALUE([j].[JsonString], N'$.missing') AS [Value], [j].[ConvertedText]
    FROM [JsonConvertedEntity] AS [j]
) AS [j0]
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonValue_scalar_subquery_converted_fallback_preserves_model_values(bool async)
    {
        await using var context = CreateContext();
        var entities = context.Set<JsonConvertedEntity>();
        var query = entities.Select(e => entities.OrderBy(x => x.Id)
                .Select(x => EF.Functions.JsonValue(x.JsonString, "$.missing"))
                .FirstOrDefault() ?? e.ConvertedText);

        var result = async ? await query.SingleAsync() : query.Single();

        Assert.Equal("fallback", result);
        AssertSql(
            """
SELECT TOP(2) (
    SELECT TOP(1) JSON_VALUE([j0].[JsonString], N'$.missing')
    FROM [JsonConvertedEntity] AS [j0]
    ORDER BY [j0].[Id]), [j].[ConvertedText]
FROM [JsonConvertedEntity] AS [j]
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonValue_converted_string_patterns_preserve_model_values(bool async)
    {
        await using var context = CreateContext();
        var json = """{"value":"fallback"}""";
        var query = context.Set<JsonConvertedEntity>().Select(e => new
        {
            Starts = EF.Functions.JsonValue(json, "$.value")!.StartsWith(e.ConvertedText),
            Ends = EF.Functions.JsonValue(json, "$.value")!.EndsWith(e.ConvertedText),
            Contains = EF.Functions.JsonValue(json, "$.value")!.Contains(e.ConvertedText)
        });

        var result = async ? await query.SingleAsync() : query.Single();

        Assert.True(result.Starts);
        Assert.True(result.Ends);
        Assert.True(result.Contains);
        AssertSql(
            """
@json='{"value":"fallback"}' (Size = 4000)

SELECT TOP(2) JSON_VALUE(@json, N'$.value'), [j].[ConvertedText], JSON_VALUE(@json, N'$.value'), JSON_VALUE(@json, N'$.value')
FROM [JsonConvertedEntity] AS [j]
""");
    }

    [Fact]
    public void JsonValue_converted_string_patterns_in_predicate_are_not_translated()
    {
        using var context = CreateContext();
        var json = """{"value":"fallback"}""";
        var entities = context.Set<JsonConvertedEntity>();

        Assert.Throws<InvalidOperationException>(
            () => entities.Where(e => EF.Functions.JsonValue(json, "$.value")!.StartsWith(e.ConvertedText)).ToQueryString());
        Assert.Throws<InvalidOperationException>(
            () => entities.Where(e => EF.Functions.JsonValue(json, "$.value")!.EndsWith(e.ConvertedText)).ToQueryString());
        Assert.Throws<InvalidOperationException>(
            () => entities.Where(e => EF.Functions.JsonValue(json, "$.value")!.Contains(e.ConvertedText)).ToQueryString());
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task Json_functions_use_model_values_with_default_string_converter(bool async)
    {
        var optionsBuilder = new DbContextOptionsBuilder<DefaultConvertedStringJsonContext>();
        Fixture.TestStore.AddProviderOptions(optionsBuilder);
        await using var context = new DefaultConvertedStringJsonContext(optionsBuilder.Options);

        var path = "$.value";
        var fallback = "fallback";
        var query = context.Set<JsonConvertedEntity>().Select(e => new
        {
            Parameter = EF.Functions.JsonValue(e.JsonString, path),
            Constant = EF.Functions.JsonValue(e.JsonString, "$.value"),
            Missing = EF.Functions.JsonValue(e.JsonString, "$.missing") ?? fallback,
            Query = EF.Functions.JsonQuery(e.JsonString, "$"),
            Number = Convert.ToInt64(EF.Functions.JsonValue(e.JsonString, "$.number")),
            AbsoluteNumber = Math.Abs(Convert.ToInt64(EF.Functions.JsonValue(e.JsonString, "$.number"))),
            WidenedNumber = (long)Convert.ToInt32(EF.Functions.JsonValue(e.JsonString, "$.number"))
        });

        var result = async ? await query.SingleAsync() : query.Single();

        Assert.Equal("converted", result.Parameter);
        Assert.Equal("converted", result.Constant);
        Assert.Equal("fallback", result.Missing);
        Assert.Equal("""{"value":"converted","number":8}""", result.Query);
        Assert.Equal(8L, result.Number);
        Assert.Equal(8L, result.AbsoluteNumber);
        Assert.Equal(8L, result.WidenedNumber);
    }

    public sealed class StringPrefixConverter() : ValueConverter<string, string>(value => "x" + value, value => value.Substring(1));

    public sealed class LongOffsetConverter() : ValueConverter<long, long>(value => value + 100, value => value - 100);

    private sealed class DefaultConvertedStringJsonContext(DbContextOptions<DefaultConvertedStringJsonContext> options) : DbContext(options)
    {
        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            configurationBuilder.DefaultTypeMapping<string>().HasConversion<StringPrefixConverter>();
            configurationBuilder.DefaultTypeMapping<long>().HasConversion<LongOffsetConverter>();
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<JsonConvertedEntity>().Ignore(e => e.Json);
    }

#pragma warning disable EF9106 // JsonContains is experimental
    [ConditionalFact(typeof(SqlServerTestEnvironment), nameof(SqlServerTestEnvironment.IsJsonTypeSupported))]
    public async Task JsonContains_on_scalar_string_column()
    {
        await AssertQuery(
            ss => ss.Set<JsonTranslationsEntity>()
                .Where(b => EF.Functions.JsonContains(b.JsonString, 8, "$.OptionalInt") == 1),
            ss => ss.Set<JsonTranslationsEntity>()
                .Where(b => JsonNode.Parse(b.JsonString ?? "{}")!.AsObject().ContainsKey("OptionalInt")
                    && JsonNode.Parse(b.JsonString ?? "{}")!.AsObject()["OptionalInt"] != null
                    && ((JsonValue)JsonNode.Parse(b.JsonString ?? "{}")!.AsObject()["OptionalInt"]!).GetValue<int?>() == 8));

        await AssertQuery(
            ss => ss.Set<JsonTranslationsEntity>()
                .Where(b => EF.Functions.JsonContains(b.JsonString, 8, "$.OptionalInt", 1) == 1),
            ss => ss.Set<JsonTranslationsEntity>()
                .Where(b => JsonNode.Parse(b.JsonString ?? "{}")!.AsObject().ContainsKey("OptionalInt")
                    && JsonNode.Parse(b.JsonString ?? "{}")!.AsObject()["OptionalInt"] != null
                    && ((JsonValue)JsonNode.Parse(b.JsonString ?? "{}")!.AsObject()["OptionalInt"]!).GetValue<int?>() == 8));

        AssertSql(
            """
SELECT [j].[Id], [j].[JsonString], [j].[MaybeJsonString], [j].[JsonComplexType], [j].[JsonOwnedType]
FROM [JsonEntities] AS [j]
WHERE JSON_CONTAINS([j].[JsonString], 8, N'$.OptionalInt') = 1
""",
            //
            """
SELECT [j].[Id], [j].[JsonString], [j].[MaybeJsonString], [j].[JsonComplexType], [j].[JsonOwnedType]
FROM [JsonEntities] AS [j]
WHERE JSON_CONTAINS([j].[JsonString], 8, N'$.OptionalInt', 1) = 1
""");
    }

    [ConditionalFact(typeof(SqlServerTestEnvironment), nameof(SqlServerTestEnvironment.IsJsonTypeSupported))]
    public async Task JsonContains_on_complex_property()
    {
        await AssertQuery(
            ss => ss.Set<JsonTranslationsEntity>()
                .Where(b => EF.Functions.JsonContains(b.JsonComplexType, 8, "$.OptionalInt") == 1),
            ss => ss.Set<JsonTranslationsEntity>()
                .Where(b => b.JsonComplexType.OptionalInt == 8));

        AssertSql(
            """
SELECT [j].[Id], [j].[JsonString], [j].[MaybeJsonString], [j].[JsonComplexType], [j].[JsonOwnedType]
FROM [JsonEntities] AS [j]
WHERE JSON_CONTAINS([j].[JsonComplexType], 8, N'$.OptionalInt') = 1
""");
    }

    [ConditionalFact(typeof(SqlServerTestEnvironment), nameof(SqlServerTestEnvironment.IsJsonTypeSupported))]
    public async Task JsonContains_on_owned_entity()
    {
        await AssertQuery(
            ss => ss.Set<JsonTranslationsEntity>()
                .Where(b => EF.Functions.JsonContains(b.JsonOwnedType, 8, "$.OptionalInt") == 1),
            ss => ss.Set<JsonTranslationsEntity>()
                .Where(b => b.JsonOwnedType.OptionalInt == 8));

        AssertSql(
            """
SELECT [j].[Id], [j].[JsonString], [j].[MaybeJsonString], [j].[JsonComplexType], [j].[JsonOwnedType]
FROM [JsonEntities] AS [j]
WHERE JSON_CONTAINS([j].[JsonOwnedType], 8, N'$.OptionalInt') = 1
""");
    }
#pragma warning restore EF9106 // JsonContains is experimental

    public class JsonTranslationsQuerySqlServerFixture : JsonTranslationsQueryFixtureBase, ITestSqlLoggerFactory
    {
        protected override ITestStoreFactory TestStoreFactory
            => SqlServerTestStoreFactory.Instance;

        // When testing against SQL Server 2025 or later, set the compatibility level to 170 to use the json type instead of nvarchar(max).
        public override DbContextOptionsBuilder AddOptions(DbContextOptionsBuilder builder)
        {
            var options = base.AddOptions(builder);

            return SqlServerTestEnvironment.SqlServerMajorVersion < 17
                ? options
                : options.UseSqlServerCompatibilityLevel(170);
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
        {
            base.OnModelCreating(modelBuilder, context);

            if (SqlServerTestEnvironment.IsJsonTypeSupported)
            {
                modelBuilder.Entity<JsonTranslationsEntity>().Property(e => e.JsonString).HasColumnType("json");
            }
        }

        protected override string RemoveJsonProperty(string column, string property)
            => $"JSON_MODIFY({column}, '$.{property}', NULL)";
    }

    [Fact]
    public virtual void Check_all_tests_overridden()
        => TestHelpers.AssertAllMethodsOverridden(GetType());

    private void AssertSql(params string[] expected)
        => Fixture.TestSqlLoggerFactory.AssertBaseline(expected);
}
