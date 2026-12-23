// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore.Sqlite.Internal;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Microsoft.EntityFrameworkCore.Query.Translations;

public class JsonTranslationsSqliteTest : JsonTranslationsRelationalTestBase<JsonTranslationsSqliteTest.JsonTranslationsQuerySqliteFixture>
{
    public JsonTranslationsSqliteTest(JsonTranslationsQuerySqliteFixture fixture, ITestOutputHelper testOutputHelper)
        : base(fixture)
    {
        Fixture.TestSqlLoggerFactory.Clear();
        Fixture.TestSqlLoggerFactory.SetTestOutputHelper(testOutputHelper);
    }

    [Fact]
    public override async Task JsonPathExists_on_scalar_string_column()
    {
        await base.JsonPathExists_on_scalar_string_column();

        AssertSql(
            """
SELECT "j"."Id", "j"."JsonString", "j"."MaybeJsonString", "j"."JsonComplexType", "j"."JsonOwnedType"
FROM "JsonEntities" AS "j"
WHERE json_type("j"."JsonString", '$.OptionalInt') IS NOT NULL
""");
    }

    [Fact]
    public override async Task JsonPathExists_on_complex_property()
    {
        await base.JsonPathExists_on_complex_property();

        AssertSql(
            """
SELECT "j"."Id", "j"."JsonString", "j"."MaybeJsonString", "j"."JsonComplexType", "j"."JsonOwnedType"
FROM "JsonEntities" AS "j"
WHERE json_type("j"."JsonComplexType", '$.OptionalInt') IS NOT NULL
""");
    }

    [Fact]
    public override async Task JsonPathExists_on_owned_entity()
    {
        await base.JsonPathExists_on_owned_entity();

        AssertSql(
            """
SELECT "j"."Id", "j"."JsonString", "j"."MaybeJsonString", "j"."JsonComplexType", "j"."JsonOwnedType"
FROM "JsonEntities" AS "j"
WHERE json_type("j"."JsonOwnedType", '$.OptionalInt') IS NOT NULL
""");
    }

    [Fact]
    public override async Task IsJson_on_scalar_string_column()
    {
        await base.IsJson_on_scalar_string_column();

        AssertSql(
            """
SELECT "j"."Id", "j"."JsonString", "j"."MaybeJsonString", "j"."JsonComplexType", "j"."JsonOwnedType"
FROM "JsonEntities" AS "j"
WHERE json_valid("j"."MaybeJsonString") = 1
""");
    }

    [Fact]
    public override async Task IsJson_negated_on_scalar_string_column()
    {
        await base.IsJson_negated_on_scalar_string_column();

        AssertSql(
            """
SELECT "j"."Id", "j"."JsonString", "j"."MaybeJsonString", "j"."JsonComplexType", "j"."JsonOwnedType"
FROM "JsonEntities" AS "j"
WHERE json_valid("j"."MaybeJsonString") <> 1 OR "j"."MaybeJsonString" IS NULL
""");
    }

    [Fact]
    public override async Task IsJson_on_complex_property()
    {
        await base.IsJson_on_complex_property();

        AssertSql(
            """
SELECT "j"."Id", "j"."JsonString", "j"."MaybeJsonString", "j"."JsonComplexType", "j"."JsonOwnedType"
FROM "JsonEntities" AS "j"
WHERE json_valid("j"."JsonComplexType") = 1
""");
    }

    [Fact]
    public override async Task IsJson_on_owned_entity()
    {
        await base.IsJson_on_owned_entity();

        AssertSql(
            """
SELECT "j"."Id", "j"."JsonString", "j"."MaybeJsonString", "j"."JsonComplexType", "j"."JsonOwnedType"
FROM "JsonEntities" AS "j"
WHERE json_valid("j"."JsonOwnedType") = 1
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public override async Task IsJson_document_from_client_extension_helper(bool async)
    {
        await base.IsJson_document_from_client_extension_helper(async);

        AssertSql(
            """
@GetJsonDocument='{"value":8}' (Size = 11)

SELECT "j"."Id"
FROM "JsonEntities" AS "j"
WHERE json_valid(@GetJsonDocument) = 1
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonExtract_single_path(bool async)
    {
        await using var context = CreateContext();
        var path = "$.OptionalInt";
        var query = context.JsonEntities.OrderBy(e => e.Id)
            .Select(e => EF.Functions.JsonExtract<long?>(e.JsonString, path));

        var results = async ? await query.ToListAsync() : query.ToList();

        Assert.Equal(new long?[] { 8, 9, null, null }, results);
        AssertSql(
            """
@path='$.OptionalInt' (Size = 13)

SELECT CAST(json_extract("j"."JsonString", @path) AS INTEGER)
FROM "JsonEntities" AS "j"
ORDER BY "j"."Id"
""");
    }

    [Fact]
    public void JsonExtract_non_native_result_types_are_not_supported()
    {
        using var context = CreateContext();
        var entities = context.JsonEntities.Where(e => e.Id == 1);
        var json = """{"id":"00112233-4455-6677-8899-aabbccddeeff","timestamp":"2026-01-02T03:04:05","number":1.1}""";
        var id = Guid.Parse("00112233-4455-6677-8899-aabbccddeeff");
        var timestamp = new DateTime(2026, 1, 2, 3, 4, 5);
        var number = 1.1f;
        (Type Type, IQueryable Projection, IQueryable Predicate)[] queries =
        [
            (typeof(Guid),
                entities.Select(e => EF.Functions.JsonExtract<Guid>(json, "$.id")),
                entities.Where(e => EF.Functions.JsonExtract<Guid>(json, "$.id") == id)),
            (typeof(Guid),
                entities.Select(e => EF.Functions.JsonExtract<Guid?>(json, "$.id")),
                entities.Where(e => EF.Functions.JsonExtract<Guid?>(json, "$.id") == id)),
            (typeof(DateTime),
                entities.Select(e => EF.Functions.JsonExtract<DateTime>(json, "$.timestamp")),
                entities.Where(e => EF.Functions.JsonExtract<DateTime>(json, "$.timestamp") == timestamp)),
            (typeof(DateTime),
                entities.Select(e => EF.Functions.JsonExtract<DateTime?>(json, "$.timestamp")),
                entities.Where(e => EF.Functions.JsonExtract<DateTime?>(json, "$.timestamp") == timestamp)),
            (typeof(float),
                entities.Select(e => EF.Functions.JsonExtract<float>(json, "$.number")),
                entities.Where(e => MathF.Abs(EF.Functions.JsonExtract<float>(json, "$.number") - number) < 0.0001f)),
            (typeof(float),
                entities.Select(e => EF.Functions.JsonExtract<float?>(json, "$.number")),
                entities.Where(e => MathF.Abs(EF.Functions.JsonExtract<float?>(json, "$.number").GetValueOrDefault() - number) < 0.0001f))
        ];

        foreach (var (type, projection, predicate) in queries)
        {
            var message = SqliteStrings.JsonExtractTypeNotSupported(type.ShortDisplayName());
            Assert.Equal(message, Assert.Throws<NotSupportedException>(() => projection.ToQueryString()).Message);
            Assert.Equal(message, Assert.Throws<NotSupportedException>(() => predicate.ToQueryString()).Message);
        }

        AssertSql();
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonExtract_native_blob_and_real_match_parameters(bool async)
    {
        await using var context = CreateContext();
        var json = """{"blob":"abc","number":1.1}""";
        byte[] bytes = [97, 98, 99];
        var number = 1.1;
        var query = context.JsonEntities
            .Where(e => e.Id == 1
                && EF.Functions.JsonExtract<byte[]>(json, "$.blob").SequenceEqual(bytes)
                && Math.Abs(EF.Functions.JsonExtract<double>(json, "$.number") - number) < 1e-9)
            .Select(e => new
            {
                Bytes = EF.Functions.JsonExtract<byte[]>(json, "$.blob"),
                Number = EF.Functions.JsonExtract<double>(json, "$.number")
            });

        var result = async ? await query.SingleAsync() : query.Single();

        Assert.Equal(bytes, result.Bytes);
        Assert.Equal(number, result.Number, precision: 9);
        AssertSql(
            """
@json='{"blob":"abc","number":1.1}' (Size = 27)
@bytes='0x616263' (Size = 3)
@number='1.1'

SELECT CAST(json_extract(@json, '$.blob') AS BLOB) AS "Bytes", CAST(json_extract(@json, '$.number') AS REAL) AS "Number"
FROM "JsonEntities" AS "j"
WHERE "j"."Id" = 1 AND CAST(json_extract(@json, '$.blob') AS BLOB) = @bytes AND abs(CAST(json_extract(@json, '$.number') AS REAL) - @number) < 1.0000000000000001E-09
LIMIT 2
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonExtract_ExecuteUpdate_rejects_converted_targets(bool async)
    {
        await using var context = CreateContext();
        await context.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var transaction = await context.Database.BeginTransactionAsync();
            var entities = context.Set<JsonConvertedEntity>();
            Action<UpdateSettersBuilder<JsonConvertedEntity>>[] setters =
            [
                s => s.SetProperty(e => e.ConvertedNumber, e => EF.Functions.JsonExtract<long>(e.JsonString, "$.number")),
                s => s.SetProperty(e => e.ConvertedText, e => EF.Functions.JsonExtract<string>(e.JsonString, "$.value"))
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
                    ? await entities.ExecuteUpdateAsync(s => s.SetProperty(e => e.JsonString, e => EF.Functions.JsonExtract<string>(e.JsonString, "$")))
                    : entities.ExecuteUpdate(s => s.SetProperty(e => e.JsonString, e => EF.Functions.JsonExtract<string>(e.JsonString, "$"))));

            var query = entities.Select(e => new { e.JsonString, e.ConvertedNumber, e.ConvertedText });
            var result = async ? await query.SingleAsync() : query.Single();
            Assert.Equal("""{"value":"converted","number":8}""", result.JsonString);
            Assert.Equal(8, result.ConvertedNumber);
            Assert.Equal("fallback", result.ConvertedText);
        });
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonExtract_document_from_client_helper(bool async)
    {
        await using var context = CreateContext();
        var query = context.JsonEntities.Where(e => e.Id == 1)
            .Select(e => EF.Functions.JsonExtract<int>(GetJsonDocument(EF.Functions), "$.value"));

        var result = async ? await query.SingleAsync() : query.Single();

        Assert.Equal(8, result);
        AssertSql(
            """
@GetJsonDocument='{"value":8}' (Size = 11)

SELECT CAST(json_extract(@GetJsonDocument, '$.value') AS INTEGER)
FROM "JsonEntities" AS "j"
WHERE "j"."Id" = 1
LIMIT 2
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonExtract_multiple_paths(bool async)
    {
        await using var context = CreateContext();
        var paths = new[] { "$.RequiredInt", "$.OptionalInt" };
        var query = context.JsonEntities.OrderBy(e => e.Id)
            .Select(e => EF.Functions.JsonExtract(e.JsonString, paths));

        var results = async ? await query.ToListAsync() : query.ToList();

        Assert.Equal(new[] { "[8,8]", "[9,9]", "[10,null]", "[10,null]" }, results);
        AssertSql(
            """
SELECT json_extract("j"."JsonString", '$.RequiredInt', '$.OptionalInt')
FROM "JsonEntities" AS "j"
ORDER BY "j"."Id"
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonExtract_complex_and_owned_json(bool async)
    {
        await using var context = CreateContext();
        var query = context.JsonEntities.OrderBy(e => e.Id)
            .Select(e => new
            {
                Complex = EF.Functions.JsonExtract<int>(e.JsonComplexType, "$.RequiredInt"),
                Owned = EF.Functions.JsonExtract<int>(e.JsonOwnedType, "$.RequiredInt")
            });

        var results = async ? await query.ToListAsync() : query.ToList();

        Assert.Equal(new[] { 8, 9, 10, 10 }, results.Select(e => e.Complex));
        Assert.Equal(new[] { 8, 9, 10, 10 }, results.Select(e => e.Owned));
        AssertSql(
            """
SELECT CAST(json_extract("j"."JsonComplexType", '$.RequiredInt') AS INTEGER) AS "Complex", CAST(json_extract("j"."JsonOwnedType", '$.RequiredInt') AS INTEGER) AS "Owned"
FROM "JsonEntities" AS "j"
ORDER BY "j"."Id"
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonExtract_null_comparison(bool async)
    {
        await using var context = CreateContext();
        var query = context.JsonEntities
            .Where(e => EF.Functions.JsonExtract<long?>(e.JsonString, "$.OptionalInt") == null)
            .OrderBy(e => e.Id)
            .Select(e => e.Id);

        var results = async ? await query.ToListAsync() : query.ToList();

        Assert.Equal(new[] { 3, 4 }, results);
        AssertSql(
            """
SELECT "j"."Id"
FROM "JsonEntities" AS "j"
WHERE json_extract("j"."JsonString", '$.OptionalInt') IS NULL
ORDER BY "j"."Id"
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonExtract_result_types(bool async)
    {
        await using var context = CreateContext();
        var json = """{"number":42,"real":1.5,"true":true,"false":false,"text":"hello","array":[1,2],"object":{"x":1},"null":null}""";
        var query = context.JsonEntities.Where(e => e.Id == 1).Select(e => new
        {
            Number = EF.Functions.JsonExtract<int>(json, "$.number"),
            Real = EF.Functions.JsonExtract<double>(json, "$.real"),
            True = EF.Functions.JsonExtract<bool>(json, "$.true"),
            False = EF.Functions.JsonExtract<bool>(json, "$.false"),
            Text = EF.Functions.JsonExtract<string>(json, "$.text"),
            Array = EF.Functions.JsonExtract<string>(json, "$.array"),
            Object = EF.Functions.JsonExtract<string>(json, "$.object"),
            Null = EF.Functions.JsonExtract<string?>(json, "$.null"),
            Missing = EF.Functions.JsonExtract<int?>(json, "$.missing")
        });

        var result = async ? await query.SingleAsync() : query.Single();

        Assert.Equal(42, result.Number);
        Assert.Equal(1.5, result.Real);
        Assert.True(result.True);
        Assert.False(result.False);
        Assert.Equal("hello", result.Text);
        Assert.Equal("[1,2]", result.Array);
        Assert.Equal("""{"x":1}""", result.Object);
        Assert.Null(result.Null);
        Assert.Null(result.Missing);
        AssertSql(
            """
@json='{"number":42,"real":1.5,"true":true,"false":false,"text":"hello","array":[1,2],"object":{"x":1},"null":null}' (Size = 108)

SELECT CAST(json_extract(@json, '$.number') AS INTEGER) AS "Number", CAST(json_extract(@json, '$.real') AS REAL) AS "Real", CASE
    WHEN json_extract(@json, '$.true') IS NULL THEN NULL
    WHEN CAST(json_extract(@json, '$.true') AS INTEGER) = 0 THEN 0
    ELSE 1
END AS "True", CASE
    WHEN json_extract(@json, '$.false') IS NULL THEN NULL
    WHEN CAST(json_extract(@json, '$.false') AS INTEGER) = 0 THEN 0
    ELSE 1
END AS "False", CAST(json_extract(@json, '$.text') AS TEXT) AS "Text", CAST(json_extract(@json, '$.array') AS TEXT) AS "Array", CAST(json_extract(@json, '$.object') AS TEXT) AS "Object", CAST(json_extract(@json, '$.null') AS TEXT) AS "Null", CAST(json_extract(@json, '$.missing') AS INTEGER) AS "Missing"
FROM "JsonEntities" AS "j"
WHERE "j"."Id" = 1
LIMIT 2
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonExtract_enum_results(bool async)
    {
        await using var context = CreateContext();
        var json = """{"day":1,"null":null}""";
        var query = context.JsonEntities.Where(e => e.Id == 1).Select(e => new
        {
            Day = EF.Functions.JsonExtract<DayOfWeek>(json, "$.day"),
            NullableDay = EF.Functions.JsonExtract<DayOfWeek?>(json, "$.day"),
            Null = EF.Functions.JsonExtract<DayOfWeek?>(json, "$.null"),
            Missing = EF.Functions.JsonExtract<DayOfWeek?>(json, "$.missing")
        });

        var result = async ? await query.SingleAsync() : query.Single();

        Assert.Equal(DayOfWeek.Monday, result.Day);
        Assert.Equal(DayOfWeek.Monday, result.NullableDay);
        Assert.Null(result.Null);
        Assert.Null(result.Missing);
        AssertSql(
            """
@json='{"day":1,"null":null}' (Size = 21)

SELECT CAST(json_extract(@json, '$.day') AS INTEGER) AS "Day", CAST(json_extract(@json, '$.day') AS INTEGER) AS "NullableDay", CAST(json_extract(@json, '$.null') AS INTEGER) AS "Null", CAST(json_extract(@json, '$.missing') AS INTEGER) AS "Missing"
FROM "JsonEntities" AS "j"
WHERE "j"."Id" = 1
LIMIT 2
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonExtract_enum_in_predicate(bool async)
    {
        await using var context = CreateContext();
        var json = """{"day":1}""";
        var query = context.JsonEntities.Where(e => e.Id == 1
                && EF.Functions.JsonExtract<DayOfWeek>(json, "$.day") == DayOfWeek.Monday
                && (int)EF.Functions.JsonExtract<DayOfWeek>(json, "$.day") == EF.Functions.JsonExtract<int>(json, "$.day"))
            .Select(e => e.Id);

        var result = async ? await query.ToListAsync() : query.ToList();

        Assert.Equal(new[] { 1 }, result);
        AssertSql(
            """
@json='{"day":1}' (Size = 9)

SELECT "j"."Id"
FROM "JsonEntities" AS "j"
WHERE "j"."Id" = 1 AND CAST(json_extract(@json, '$.day') AS INTEGER) = 1 AND (CAST(json_extract(@json, '$.day') AS INTEGER) = CAST(json_extract(@json, '$.day') AS INTEGER) OR (json_extract(@json, '$.day') IS NULL AND json_extract(@json, '$.day') IS NULL))
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonExtract_numeric_boolean_results_are_normalized(bool async)
    {
        await using var context = CreateContext();
        var json = """{"positive":2,"negative":-3,"zero":0,"true":true,"null":null}""";
        var query = context.JsonEntities.Where(e => e.Id == 1).Select(e => new
        {
            Positive = EF.Functions.JsonExtract<bool>(json, "$.positive"),
            Negative = EF.Functions.JsonExtract<bool>(json, "$.negative"),
            Zero = EF.Functions.JsonExtract<bool>(json, "$.zero"),
            Equal = EF.Functions.JsonExtract<bool>(json, "$.positive") == EF.Functions.JsonExtract<bool>(json, "$.true"),
            Null = EF.Functions.JsonExtract<bool?>(json, "$.null"),
            Missing = EF.Functions.JsonExtract<bool?>(json, "$.missing")
        });

        var result = async ? await query.SingleAsync() : query.Single();

        Assert.True(result.Positive);
        Assert.True(result.Negative);
        Assert.False(result.Zero);
        Assert.True(result.Equal);
        Assert.Null(result.Null);
        Assert.Null(result.Missing);
        AssertSql(
            """
@json='{"positive":2,"negative":-3,"zero":0,"true":true,"null":null}' (Size = 61)

SELECT CASE
    WHEN json_extract(@json, '$.positive') IS NULL THEN NULL
    WHEN CAST(json_extract(@json, '$.positive') AS INTEGER) = 0 THEN 0
    ELSE 1
END AS "Positive", CASE
    WHEN json_extract(@json, '$.negative') IS NULL THEN NULL
    WHEN CAST(json_extract(@json, '$.negative') AS INTEGER) = 0 THEN 0
    ELSE 1
END AS "Negative", CASE
    WHEN json_extract(@json, '$.zero') IS NULL THEN NULL
    WHEN CAST(json_extract(@json, '$.zero') AS INTEGER) = 0 THEN 0
    ELSE 1
END AS "Zero", (CASE
    WHEN json_extract(@json, '$.positive') IS NULL THEN NULL
    WHEN CAST(json_extract(@json, '$.positive') AS INTEGER) = 0 THEN 0
    ELSE 1
END = CASE
    WHEN json_extract(@json, '$.true') IS NULL THEN NULL
    WHEN CAST(json_extract(@json, '$.true') AS INTEGER) = 0 THEN 0
    ELSE 1
END AND CASE
    WHEN json_extract(@json, '$.positive') IS NULL THEN NULL
    WHEN CAST(json_extract(@json, '$.positive') AS INTEGER) = 0 THEN 0
    ELSE 1
END IS NOT NULL AND CASE
    WHEN json_extract(@json, '$.true') IS NULL THEN NULL
    WHEN CAST(json_extract(@json, '$.true') AS INTEGER) = 0 THEN 0
    ELSE 1
END IS NOT NULL) OR (CASE
    WHEN json_extract(@json, '$.positive') IS NULL THEN NULL
    WHEN CAST(json_extract(@json, '$.positive') AS INTEGER) = 0 THEN 0
    ELSE 1
END IS NULL AND CASE
    WHEN json_extract(@json, '$.true') IS NULL THEN NULL
    WHEN CAST(json_extract(@json, '$.true') AS INTEGER) = 0 THEN 0
    ELSE 1
END IS NULL) AS "Equal", CASE
    WHEN json_extract(@json, '$.null') IS NULL THEN NULL
    WHEN CAST(json_extract(@json, '$.null') AS INTEGER) = 0 THEN 0
    ELSE 1
END AS "Null", CASE
    WHEN json_extract(@json, '$.missing') IS NULL THEN NULL
    WHEN CAST(json_extract(@json, '$.missing') AS INTEGER) = 0 THEN 0
    ELSE 1
END AS "Missing"
FROM "JsonEntities" AS "j"
WHERE "j"."Id" = 1
LIMIT 2
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonExtract_numeric_boolean_in_predicate(bool async)
    {
        await using var context = CreateContext();
        var json = """{"number":2,"true":true,"zero":0}""";
        var query = context.JsonEntities.Where(e => e.Id == 1
                && EF.Functions.JsonExtract<bool>(json, "$.number") == EF.Functions.JsonExtract<bool>(json, "$.true")
                && !EF.Functions.JsonExtract<bool>(json, "$.zero"))
            .Select(e => e.Id);

        var result = async ? await query.ToListAsync() : query.ToList();

        Assert.Equal(new[] { 1 }, result);
        AssertSql(
            """
@json='{"number":2,"true":true,"zero":0}' (Size = 33)

SELECT "j"."Id"
FROM "JsonEntities" AS "j"
WHERE "j"."Id" = 1 AND (CASE
    WHEN json_extract(@json, '$.number') IS NULL THEN NULL
    WHEN CAST(json_extract(@json, '$.number') AS INTEGER) = 0 THEN 0
    ELSE 1
END = CASE
    WHEN json_extract(@json, '$.true') IS NULL THEN NULL
    WHEN CAST(json_extract(@json, '$.true') AS INTEGER) = 0 THEN 0
    ELSE 1
END OR (CASE
    WHEN json_extract(@json, '$.number') IS NULL THEN NULL
    WHEN CAST(json_extract(@json, '$.number') AS INTEGER) = 0 THEN 0
    ELSE 1
END IS NULL AND CASE
    WHEN json_extract(@json, '$.true') IS NULL THEN NULL
    WHEN CAST(json_extract(@json, '$.true') AS INTEGER) = 0 THEN 0
    ELSE 1
END IS NULL)) AND CASE
    WHEN json_extract(@json, '$.zero') IS NULL THEN NULL
    WHEN CAST(json_extract(@json, '$.zero') AS INTEGER) = 0 THEN 1
    ELSE 0
END
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonExtract_sqlite_conversions(bool async)
    {
        await using var context = CreateContext();
        var json = """{"integer":8,"real":8.5,"text":"8","invalid":"abc"}""";
        var query = context.JsonEntities.Where(e => e.Id == 1).Select(e => new
        {
            TextAsInteger = EF.Functions.JsonExtract<long>(json, "$.text"),
            IntegerAsText = EF.Functions.JsonExtract<string>(json, "$.integer"),
            IntegerAsReal = EF.Functions.JsonExtract<double>(json, "$.integer"),
            RealAsInteger = EF.Functions.JsonExtract<long>(json, "$.real"),
            InvalidAsInteger = EF.Functions.JsonExtract<long>(json, "$.invalid")
        });

        var result = async ? await query.SingleAsync() : query.Single();

        Assert.Equal(8L, result.TextAsInteger);
        Assert.Equal("8", result.IntegerAsText);
        Assert.Equal(8.0, result.IntegerAsReal);
        Assert.Equal(8L, result.RealAsInteger);
        Assert.Equal(0L, result.InvalidAsInteger);
        AssertSql(
            """
@json='{"integer":8,"real":8.5,"text":"8","invalid":"abc"}' (Size = 51)

SELECT CAST(json_extract(@json, '$.text') AS INTEGER) AS "TextAsInteger", CAST(json_extract(@json, '$.integer') AS TEXT) AS "IntegerAsText", CAST(json_extract(@json, '$.integer') AS REAL) AS "IntegerAsReal", CAST(json_extract(@json, '$.real') AS INTEGER) AS "RealAsInteger", CAST(json_extract(@json, '$.invalid') AS INTEGER) AS "InvalidAsInteger"
FROM "JsonEntities" AS "j"
WHERE "j"."Id" = 1
LIMIT 2
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonExtract_sqlite_conversions_in_predicate(bool async)
    {
        await using var context = CreateContext();
        var json = """{"number":8,"text":"8"}""";
        var query = context.JsonEntities
            .Where(e => e.Id == 1
                && EF.Functions.JsonExtract<long>(json, "$.text") == 8L
                && EF.Functions.JsonExtract<string>(json, "$.number") == "8")
            .Select(e => e.Id);

        var result = async ? await query.ToListAsync() : query.ToList();

        Assert.Equal(new[] { 1 }, result);
        AssertSql(
            """
@json='{"number":8,"text":"8"}' (Size = 23)

SELECT "j"."Id"
FROM "JsonEntities" AS "j"
WHERE "j"."Id" = 1 AND CAST(json_extract(@json, '$.text') AS INTEGER) = 8 AND CAST(json_extract(@json, '$.number') AS TEXT) = '8'
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonExtract_non_nullable_result_with_null_is_not_defaulted(bool async)
    {
        await using var context = CreateContext();
        var query = context.JsonEntities.Where(e => e.Id == 3)
            .Select(e => EF.Functions.JsonExtract<long>(e.JsonString, "$.OptionalInt"));

        if (async)
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => query.SingleAsync());
        }
        else
        {
            Assert.Throws<InvalidOperationException>(() => query.Single());
        }
    }

    [Fact]
    public void JsonExtract_unmapped_result_type_is_not_translated()
    {
        using var context = CreateContext();

        Assert.Throws<NotSupportedException>(
            () => context.JsonEntities.Where(e => EF.Functions.JsonExtract<object>(e.JsonString, "$.RequiredInt") != null)
                .ToQueryString());
        Assert.Throws<NotSupportedException>(
            () => context.JsonEntities.Where(e => EF.Functions.JsonExtract<List<int>>(e.JsonString, "$.RequiredInt") != null)
                .ToQueryString());
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonExtract_multiple_paths_with_computed_path(bool async)
    {
        await using var context = CreateContext();
        var query = context.JsonEntities.OrderBy(e => e.Id)
            .Select(e => EF.Functions.JsonExtract(e.JsonString, "$.RequiredInt", e.Id == 1 ? "$.OptionalInt" : "$.missing"));

        var results = async ? await query.ToListAsync() : query.ToList();

        Assert.Equal(new[] { "[8,8]", "[9,null]", "[10,null]", "[10,null]" }, results);
        AssertSql(
            """
SELECT json_extract("j"."JsonString", '$.RequiredInt', CASE
    WHEN "j"."Id" = 1 THEN '$.OptionalInt'
    ELSE '$.missing'
END)
FROM "JsonEntities" AS "j"
ORDER BY "j"."Id"
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonExtract_on_value_converted_column(bool async)
    {
        await using var context = CreateContext();
        var query = context.Set<JsonConvertedEntity>().Select(e => EF.Functions.JsonExtract<string>(e.Json, "$.value"));

        var result = async ? await query.SingleAsync() : query.Single();

        Assert.Equal("converted", result);
        AssertSql(
            """
SELECT CAST(json_extract("j"."Json", '$.value') AS TEXT)
FROM "JsonConvertedEntity" AS "j"
LIMIT 2
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonExtract_numeric_predicate(bool async)
    {
        await using var context = CreateContext();
        var query = context.JsonEntities
            .Where(e => EF.Functions.JsonExtract<long>(e.JsonString, "$.RequiredInt") > 8)
            .OrderBy(e => e.Id)
            .Select(e => e.Id);

        var results = async ? await query.ToListAsync() : query.ToList();

        Assert.Equal(new[] { 2, 3, 4 }, results);
        AssertSql(
            """
SELECT "j"."Id"
FROM "JsonEntities" AS "j"
WHERE CAST(json_extract("j"."JsonString", '$.RequiredInt') AS INTEGER) > 8
ORDER BY "j"."Id"
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonExtract_conditional_projection(bool async)
    {
        await using var context = CreateContext();
        var query = context.JsonEntities.OrderBy(e => e.Id)
            .Select(e => e.Id == 1 ? EF.Functions.JsonExtract<long>(e.JsonString, "$.RequiredInt") : (long)e.Id);

        var results = async ? await query.ToListAsync() : query.ToList();

        Assert.Equal(new long[] { 8, 2, 3, 4 }, results);
        AssertSql(
            """
SELECT CASE
    WHEN "j"."Id" = 1 THEN CAST(json_extract("j"."JsonString", '$.RequiredInt') AS INTEGER)
    ELSE "j"."Id"
END
FROM "JsonEntities" AS "j"
ORDER BY "j"."Id"
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonExtract_conditional_parameter(bool async)
    {
        await using var context = CreateContext();
        var fallback = 8;
        var query = context.JsonEntities.OrderBy(e => e.Id)
            .Select(e => e.Id == 1 ? EF.Functions.JsonExtract<int>(e.JsonString, "$.RequiredInt") : fallback);

        var results = async ? await query.ToListAsync() : query.ToList();

        Assert.Equal(new[] { 8, 8, 8, 8 }, results);
        AssertSql(
            """
@fallback='8'

SELECT CASE
    WHEN "j"."Id" = 1 THEN CAST(json_extract("j"."JsonString", '$.RequiredInt') AS INTEGER)
    ELSE @fallback
END
FROM "JsonEntities" AS "j"
ORDER BY "j"."Id"
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonExtract_nested_conditional_projection(bool async)
    {
        await using var context = CreateContext();
        var query = context.JsonEntities.OrderBy(e => e.Id)
            .Select(e => new
            {
                Coalesce = e.Id == 1 ? EF.Functions.JsonExtract<long?>(e.JsonString, "$.missing") ?? 8L : (long)e.Id,
                Nested = e.Id == 1 ? e.Id == 1 ? EF.Functions.JsonExtract<long?>(e.JsonString, "$.RequiredInt") : null : (long)e.Id
            });

        var results = async ? await query.ToListAsync() : query.ToList();

        Assert.Equal(new long[] { 8, 2, 3, 4 }, results.Select(e => e.Coalesce));
        Assert.Equal(new long?[] { 8, 2, 3, 4 }, results.Select(e => e.Nested));
        AssertSql(
            """
SELECT CASE
    WHEN "j"."Id" = 1 THEN COALESCE(CAST(json_extract("j"."JsonString", '$.missing') AS INTEGER), 8)
    ELSE "j"."Id"
END AS "Coalesce", CASE
    WHEN "j"."Id" = 1 THEN CASE
        WHEN "j"."Id" = 1 THEN CAST(json_extract("j"."JsonString", '$.RequiredInt') AS INTEGER)
    END
    ELSE "j"."Id"
END AS "Nested"
FROM "JsonEntities" AS "j"
ORDER BY "j"."Id"
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonExtract_coalesce_parameter(bool async)
    {
        await using var context = CreateContext();
        var fallback = 8;
        var query = context.JsonEntities.Where(e => e.Id == 1)
            .Select(e => EF.Functions.JsonExtract<int?>(e.JsonString, "$.missing") ?? fallback);

        var result = async ? await query.SingleAsync() : query.Single();

        Assert.Equal(8, result);
        AssertSql(
            """
@fallback='8'

SELECT COALESCE(CAST(json_extract("j"."JsonString", '$.missing') AS INTEGER), @fallback)
FROM "JsonEntities" AS "j"
WHERE "j"."Id" = 1
LIMIT 2
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonExtract_coalesce_on_right(bool async)
    {
        await using var context = CreateContext();
        var query = context.JsonEntities.OrderBy(e => e.Id)
            .Select(e => (e.Id == 1 ? null : (long?)e.Id)
                ?? EF.Functions.JsonExtract<long?>(e.JsonString, "$.RequiredInt"));

        var results = async ? await query.ToListAsync() : query.ToList();

        Assert.Equal(new long?[] { 8, 2, 3, 4 }, results);
        AssertSql(
            """
SELECT COALESCE(CASE
    WHEN "j"."Id" = 1 THEN NULL
    ELSE "j"."Id"
END, CAST(json_extract("j"."JsonString", '$.RequiredInt') AS INTEGER))
FROM "JsonEntities" AS "j"
ORDER BY "j"."Id"
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonExtract_row_dependent_path_array_length_is_not_translated(bool async)
    {
        await using var context = CreateContext();
        var query = context.JsonEntities
            .Where(e => EF.Functions.JsonExtract(e.JsonString, new string[e.Id]) == "8");

        if (async)
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => query.ToListAsync());
        }
        else
        {
            Assert.Throws<InvalidOperationException>(() => query.ToList());
        }
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonExtract_single_path_array_string_predicate(bool async)
    {
        await using var context = CreateContext();
        string[] paths = ["$.RequiredInt"];
        var query = context.JsonEntities
            .Where(e => EF.Functions.JsonExtract(e.JsonString, paths) == "8")
            .Select(e => e.Id);

        var results = async ? await query.ToListAsync() : query.ToList();

        Assert.Equal(new[] { 1 }, results);
        AssertSql(
            """
SELECT "j"."Id"
FROM "JsonEntities" AS "j"
WHERE CAST(json_extract("j"."JsonString", '$.RequiredInt') AS TEXT) = '8'
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonExtract_equality_predicate(bool async)
    {
        await using var context = CreateContext();
        var query = context.JsonEntities
            .Where(e => EF.Functions.JsonExtract<long>(e.JsonString, "$.RequiredInt") == 8L)
            .Select(e => e.Id);

        var results = async ? await query.ToListAsync() : query.ToList();

        Assert.Equal(new[] { 1 }, results);
        AssertSql(
            """
SELECT "j"."Id"
FROM "JsonEntities" AS "j"
WHERE CAST(json_extract("j"."JsonString", '$.RequiredInt') AS INTEGER) = 8
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonExtract_equals_methods_and_nulls(bool async)
    {
        await using var context = CreateContext();
        var json = """{"integer":8,"real":8.0,"text":"8","null":null}""";
        var query = context.JsonEntities.Where(e => e.Id == 1).Select(e => new
        {
            Integer = 8L.Equals(EF.Functions.JsonExtract<long>(json, "$.integer")),
            Real = EF.Functions.JsonExtract<double>(json, "$.real").Equals(8.0),
            Text = object.Equals(EF.Functions.JsonExtract<string>(json, "$.text"), "8"),
            Null = object.Equals(EF.Functions.JsonExtract<long?>(json, "$.null"), 8L),
            EqualNulls = object.Equals(
                EF.Functions.JsonExtract<long?>(json, "$.null"), EF.Functions.JsonExtract<long?>(json, "$.missing"))
        });

        var result = async ? await query.SingleAsync() : query.Single();

        Assert.True(result.Integer);
        Assert.True(result.Real);
        Assert.True(result.Text);
        Assert.False(result.Null);
        Assert.True(result.EqualNulls);
        AssertSql(
            """
@json='{"integer":8,"real":8.0,"text":"8","null":null}' (Size = 47)

SELECT 8 = CAST(json_extract(@json, '$.integer') AS INTEGER) AND json_extract(@json, '$.integer') IS NOT NULL AS "Integer", CAST(json_extract(@json, '$.real') AS REAL) = 8.0 AND json_extract(@json, '$.real') IS NOT NULL AS "Real", CAST(json_extract(@json, '$.text') AS TEXT) = '8' AND json_extract(@json, '$.text') IS NOT NULL AS "Text", CAST(json_extract(@json, '$.null') AS INTEGER) = 8 AND json_extract(@json, '$.null') IS NOT NULL AS "Null", (CAST(json_extract(@json, '$.null') AS INTEGER) = CAST(json_extract(@json, '$.missing') AS INTEGER) AND json_extract(@json, '$.null') IS NOT NULL AND json_extract(@json, '$.missing') IS NOT NULL) OR (json_extract(@json, '$.null') IS NULL AND json_extract(@json, '$.missing') IS NULL) AS "EqualNulls"
FROM "JsonEntities" AS "j"
WHERE "j"."Id" = 1
LIMIT 2
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonExtract_equals_cast_converted_property_is_not_translated(bool async)
    {
        await using var context = CreateContext();
        var query = context.Set<JsonConvertedEntity>()
            .Where(e => object.Equals(EF.Functions.JsonExtract<double>(e.JsonString, "$.number"), (double)e.ConvertedNumber));
        var reversed = context.Set<JsonConvertedEntity>()
            .Where(e => object.Equals((double)e.ConvertedNumber, EF.Functions.JsonExtract<double>(e.JsonString, "$.number")));

        if (async)
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => query.ToListAsync());
            await Assert.ThrowsAsync<InvalidOperationException>(() => reversed.ToListAsync());
        }
        else
        {
            Assert.Throws<InvalidOperationException>(() => query.ToList());
            Assert.Throws<InvalidOperationException>(() => reversed.ToList());
        }
    }

    [Fact]
    public void JsonExtract_concat_with_compatible_projections()
    {
        using var context = CreateContext();
        var entities = context.Set<JsonConvertedEntity>();
        var jsonValues = entities.Select(e => EF.Functions.JsonExtract<string>(e.JsonString, "$.value"));
        var textValues = entities.Select(e => "fallback");

        Assert.Equal(new[] { "converted", "fallback" }, jsonValues.Concat(textValues).ToList().Order(StringComparer.Ordinal));
        Assert.Equal(new[] { "converted", "fallback" }, textValues.Concat(jsonValues).ToList().Order(StringComparer.Ordinal));

        var jsonDays = entities.Select(e => EF.Functions.JsonExtract<DayOfWeek>("""{"day":1}""", "$.day"));
        var days = entities.Select(e => DayOfWeek.Tuesday);

        Assert.Equal(new[] { DayOfWeek.Monday, DayOfWeek.Tuesday }, jsonDays.Concat(days).ToList().Order());
        Assert.Equal(new[] { DayOfWeek.Monday, DayOfWeek.Tuesday }, days.Concat(jsonDays).ToList().Order());

        AssertSql(
            """
SELECT CAST(json_extract("j"."JsonString", '$.value') AS TEXT) AS "c"
FROM "JsonConvertedEntity" AS "j"
UNION ALL
SELECT 'fallback' AS "c"
FROM "JsonConvertedEntity" AS "j0"
""",
            //
            """
SELECT 'fallback' AS "c"
FROM "JsonConvertedEntity" AS "j"
UNION ALL
SELECT CAST(json_extract("j0"."JsonString", '$.value') AS TEXT) AS "c"
FROM "JsonConvertedEntity" AS "j0"
""",
            //
            """
SELECT CAST(json_extract('{"day":1}', '$.day') AS INTEGER) AS "c"
FROM "JsonConvertedEntity" AS "j"
UNION ALL
SELECT 2 AS "c"
FROM "JsonConvertedEntity" AS "j0"
""",
            //
            """
SELECT 2 AS "c"
FROM "JsonConvertedEntity" AS "j"
UNION ALL
SELECT CAST(json_extract('{"day":1}', '$.day') AS INTEGER) AS "c"
FROM "JsonConvertedEntity" AS "j0"
""");
    }

    [Fact]
    public void JsonExtract_set_operations_preserve_provenance_for_composition()
    {
        using var context = CreateContext();
        var entities = context.Set<JsonConvertedEntity>();
        var nativeValues = entities.Select(e => new { Value = (string?)"present", e.ConvertedText });
        var jsonValues = entities.Select(e => new
        {
            Value = (string?)EF.Functions.JsonExtract<string>(e.JsonString, "$.missing"), e.ConvertedText
        });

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

        AssertSql(
            """
SELECT 'present' AS "Value", "j"."ConvertedText"
FROM "JsonConvertedEntity" AS "j"
UNION ALL
SELECT CAST(json_extract("j0"."JsonString", '$.missing') AS TEXT) AS "Value", "j0"."ConvertedText"
FROM "JsonConvertedEntity" AS "j0"
""",
            //
            """
SELECT CAST(json_extract("j"."JsonString", '$.missing') AS TEXT) AS "Value", "j"."ConvertedText"
FROM "JsonConvertedEntity" AS "j"
UNION ALL
SELECT 'present' AS "Value", "j0"."ConvertedText"
FROM "JsonConvertedEntity" AS "j0"
""",
            //
            """
SELECT 'present' AS "Value", "j"."ConvertedText"
FROM "JsonConvertedEntity" AS "j"
UNION
SELECT CAST(json_extract("j0"."JsonString", '$.missing') AS TEXT) AS "Value", "j0"."ConvertedText"
FROM "JsonConvertedEntity" AS "j0"
""",
            //
            """
SELECT CAST(json_extract("j"."JsonString", '$.missing') AS TEXT) AS "Value", "j"."ConvertedText"
FROM "JsonConvertedEntity" AS "j"
UNION
SELECT 'present' AS "Value", "j0"."ConvertedText"
FROM "JsonConvertedEntity" AS "j0"
""");
    }

    public override async Task Set_operations_with_converted_projection_and_null(bool async)
    {
        await base.Set_operations_with_converted_projection_and_null(async);

        AssertSql(
            """
SELECT "j"."ConvertedText"
FROM "JsonConvertedEntity" AS "j"
UNION ALL
SELECT NULL AS "ConvertedText"
FROM "JsonConvertedEntity" AS "j0"
""",
            //
            """
SELECT NULL AS "c"
FROM "JsonConvertedEntity" AS "j"
UNION ALL
SELECT "j0"."ConvertedText" AS "c"
FROM "JsonConvertedEntity" AS "j0"
""",
            //
            """
SELECT "j"."ConvertedText"
FROM "JsonConvertedEntity" AS "j"
UNION
SELECT NULL AS "ConvertedText"
FROM "JsonConvertedEntity" AS "j0"
""",
            //
            """
SELECT NULL AS "c"
FROM "JsonConvertedEntity" AS "j"
UNION
SELECT "j0"."ConvertedText" AS "c"
FROM "JsonConvertedEntity" AS "j0"
""");
    }

    public override void Set_operations_with_incompatible_null_converters_are_not_translated()
    {
        base.Set_operations_with_incompatible_null_converters_are_not_translated();

        AssertSql();
    }

    [Fact]
    public void JsonExtract_set_operations_with_converted_projection_are_not_translated()
    {
        using var context = CreateContext();
        var entities = context.Set<JsonConvertedEntity>();
        var jsonValues = entities.Select(e => EF.Functions.JsonExtract<string>(e.JsonString, "$.value"));
        var convertedValues = entities.Select(e => e.ConvertedText);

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

        AssertSql();
    }

    [Fact]
    public void Json_functions_with_converted_path_are_not_translated()
    {
        using var context = CreateContext();
        var entities = context.Set<JsonConvertedEntity>();

        Assert.Throws<InvalidOperationException>(
            () => entities.Where(e => EF.Functions.JsonExtract<string>(e.JsonString, e.ConvertedText) != null).ToQueryString());
        Assert.Throws<InvalidOperationException>(
            () => entities.Where(e => EF.Functions.JsonExtract(e.JsonString, new[] { "$.value", e.ConvertedText }) != null)
                .ToQueryString());
        Assert.Throws<InvalidOperationException>(
            () => entities.Where(e => EF.Functions.JsonExtract<string>(
                e.JsonString, e.Id == 1 ? e.ConvertedText : "$.value") != null).ToQueryString());
        Assert.Throws<InvalidOperationException>(
            () => entities.Where(e => EF.Functions.JsonExtract<string>(e.JsonString, e.ConvertedText + ".value") != null)
                .ToQueryString());
        Assert.Throws<InvalidOperationException>(
            () => entities.Where(e => EF.Functions.JsonExtract<string>(
                e.JsonString, entities.OrderBy(x => x.Id).Select(x => x.ConvertedText).First()) != null).ToQueryString());
        Assert.Throws<InvalidOperationException>(
            () => entities.Where(e => EF.Functions.JsonPathExists(e.JsonString, e.ConvertedText)).ToQueryString());
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonExtract_path_with_converted_property_in_condition(bool async)
    {
        await using var context = CreateContext();
        var query = context.Set<JsonConvertedEntity>()
            .Select(e => EF.Functions.JsonExtract<string>(e.JsonString, e.ConvertedText == "fallback" ? "$.value" : "$.missing"));

        var result = async ? await query.SingleAsync() : query.Single();

        Assert.Equal("converted", result);
        AssertSql(
            """
SELECT CAST(json_extract("j"."JsonString", CASE
    WHEN "j"."ConvertedText" = 'xfallback' THEN '$.value'
    ELSE '$.missing'
END) AS TEXT)
FROM "JsonConvertedEntity" AS "j"
LIMIT 2
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task Json_functions_use_model_values_with_default_string_converter(bool async)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<DefaultConvertedStringJsonContext>().UseSqlite(connection).Options;
        await using var context = new DefaultConvertedStringJsonContext(options);
        await context.Database.EnsureCreatedAsync();
        context.Add(new ConvertedJsonEntity { Json = """{"number":8,"text":"8"}""", Number = 8, Text = "fallback" });
        await context.SaveChangesAsync();

        var path = "$.number";
        var fallback = "fallback";
        var query = context.Set<ConvertedJsonEntity>().Select(e => new
        {
            Parameter = EF.Functions.JsonExtract<long>(e.Json, path),
            Constant = EF.Functions.JsonExtract<long>(e.Json, "$.number"),
            Paths = EF.Functions.JsonExtract(e.Json, new[] { "$.number", path }),
            Exists = EF.Functions.JsonPathExists(e.Json, path),
            Matches = 8L.Equals(EF.Functions.JsonExtract<long>(e.Json, path)),
            Text = EF.Functions.JsonExtract<string>(e.Json, "$.text"),
            Fallback = EF.Functions.JsonExtract<string>(e.Json, "$.missing") ?? fallback
        });

        var result = async ? await query.SingleAsync() : query.Single();

        Assert.Equal(8L, result.Parameter);
        Assert.Equal(8L, result.Constant);
        Assert.Equal("[8,8]", result.Paths);
        Assert.True(result.Exists);
        Assert.True(result.Matches);
        Assert.Equal("8", result.Text);
        Assert.Equal("fallback", result.Fallback);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonExtract_equality_with_default_converted_parameter_uses_model_value(bool async)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<DefaultConvertedJsonContext>().UseSqlite(connection).Options;
        await using var context = new DefaultConvertedJsonContext(options);
        await context.Database.EnsureCreatedAsync();
        context.Add(new ConvertedJsonEntity { Json = """{"number":8}""", Number = 8, Text = "fallback" });
        await context.SaveChangesAsync();

        long value = 8;
        var query = context.Set<ConvertedJsonEntity>().Select(e => new
        {
            Equal = EF.Functions.JsonExtract<long>(e.Json, "$.number") == value,
            Reversed = value == EF.Functions.JsonExtract<long>(e.Json, "$.number"),
            Constant = EF.Functions.JsonExtract<long>(e.Json, "$.number") == 8L,
            Fallback = EF.Functions.JsonExtract<long?>(e.Json, "$.missing") ?? value,
            AbsoluteNumber = Math.Abs(EF.Functions.JsonExtract<long>(e.Json, "$.number")),
            WidenedNumber = (long)EF.Functions.JsonExtract<int>(e.Json, "$.number")
        });

        var result = async ? await query.SingleAsync() : query.Single();

        Assert.True(result.Equal);
        Assert.True(result.Reversed);
        Assert.True(result.Constant);
        Assert.Equal(8L, result.Fallback);
        Assert.Equal(8L, result.AbsoluteNumber);
        Assert.Equal(8L, result.WidenedNumber);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonExtract_independent_converted_predicates(bool async)
    {
        await using var context = CreateContext();
        var query = context.Set<JsonConvertedEntity>()
            .Where(e => e.ConvertedNumber == 8 && EF.Functions.JsonExtract<long>(e.JsonString, "$.number") == 8)
            .Select(e => new
            {
                e.Id,
                Conditional = e.Id == 1
                    ? EF.Functions.JsonExtract<long>(e.JsonString, "$.number") == 8
                    : e.ConvertedNumber == 8,
                Reversed = e.Id != 1
                    ? EF.Functions.JsonExtract<long>(e.JsonString, "$.number") == 8
                    : e.ConvertedNumber == 8
            });

        var result = async ? await query.SingleAsync() : query.Single();

        Assert.Equal(1, result.Id);
        Assert.True(result.Conditional);
        Assert.True(result.Reversed);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonExtract_compare_to_converted_property_preserves_model_values(bool async)
    {
        await using var context = CreateContext();
        var query = context.Set<JsonConvertedEntity>().Select(e => new
        {
            Forward = e.ConvertedNumber.CompareTo(EF.Functions.JsonExtract<long>(e.JsonString, "$.number")),
            Reverse = EF.Functions.JsonExtract<long>(e.JsonString, "$.number").CompareTo(e.ConvertedNumber)
        });

        var result = async ? await query.SingleAsync() : query.Single();

        Assert.Equal(0, result.Forward);
        Assert.Equal(0, result.Reverse);
        AssertSql(
            """
SELECT "j"."ConvertedNumber", CAST(json_extract("j"."JsonString", '$.number') AS INTEGER), CAST(json_extract("j"."JsonString", '$.number') AS INTEGER)
FROM "JsonConvertedEntity" AS "j"
LIMIT 2
""");
    }

    [Fact]
    public void JsonExtract_compare_to_converted_property_in_predicate_is_not_translated()
    {
        using var context = CreateContext();
        var query = context.Set<JsonConvertedEntity>().Where(e =>
            e.ConvertedNumber.CompareTo(EF.Functions.JsonExtract<long>(e.JsonString, "$.number")) == e.Id - 1);

        Assert.Throws<InvalidOperationException>(() => query.ToQueryString());
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonExtract_converted_fallback_after_distinct_preserves_model_values(bool async)
    {
        await using var context = CreateContext();
        var query = context.Set<JsonConvertedEntity>()
            .Select(e => new { Value = EF.Functions.JsonExtract<string>(e.JsonString, "$.missing"), e.ConvertedText })
            .Distinct()
            .Select(e => e.Value ?? e.ConvertedText);

        var result = async ? await query.SingleAsync() : query.Single();

        Assert.Equal("fallback", result);
        AssertSql(
            """
SELECT "j0"."Value", "j0"."ConvertedText"
FROM (
    SELECT DISTINCT CAST(json_extract("j"."JsonString", '$.missing') AS TEXT) AS "Value", "j"."ConvertedText"
    FROM "JsonConvertedEntity" AS "j"
) AS "j0"
LIMIT 2
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonExtract_scalar_subquery_converted_fallback_preserves_model_values(bool async)
    {
        await using var context = CreateContext();
        var entities = context.Set<JsonConvertedEntity>();
        var query = entities.Select(e => entities.OrderBy(x => x.Id)
                .Select(x => EF.Functions.JsonExtract<string>(x.JsonString, "$.missing"))
                .FirstOrDefault() ?? e.ConvertedText);

        var result = async ? await query.SingleAsync() : query.Single();

        Assert.Equal("fallback", result);
        AssertSql(
            """
SELECT (
    SELECT CAST(json_extract("j0"."JsonString", '$.missing') AS TEXT)
    FROM "JsonConvertedEntity" AS "j0"
    ORDER BY "j0"."Id"
    LIMIT 1), "j"."ConvertedText"
FROM "JsonConvertedEntity" AS "j"
LIMIT 2
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonExtract_converted_string_patterns_preserve_model_values(bool async)
    {
        await using var context = CreateContext();
        var json = """{"value":"fallback"}""";
        var query = context.Set<JsonConvertedEntity>().Select(e => new
        {
            Starts = EF.Functions.JsonExtract<string>(json, "$.value")!.StartsWith(e.ConvertedText),
            Ends = EF.Functions.JsonExtract<string>(json, "$.value")!.EndsWith(e.ConvertedText)
        });

        var result = async ? await query.SingleAsync() : query.Single();

        Assert.True(result.Starts);
        Assert.True(result.Ends);
        AssertSql(
            """
@json='{"value":"fallback"}' (Size = 20)

SELECT CAST(json_extract(@json, '$.value') AS TEXT), "j"."ConvertedText", CAST(json_extract(@json, '$.value') AS TEXT)
FROM "JsonConvertedEntity" AS "j"
LIMIT 2
""");
    }

    [Fact]
    public void JsonExtract_converted_string_patterns_in_predicate_are_not_translated()
    {
        using var context = CreateContext();
        var json = """{"value":"fallback"}""";
        var entities = context.Set<JsonConvertedEntity>();

        Assert.Throws<InvalidOperationException>(
            () => entities.Where(e => EF.Functions.JsonExtract<string>(json, "$.value")!.StartsWith(e.ConvertedText)).ToQueryString());
        Assert.Throws<InvalidOperationException>(
            () => entities.Where(e => EF.Functions.JsonExtract<string>(json, "$.value")!.EndsWith(e.ConvertedText)).ToQueryString());
    }

    [Fact]
    public void JsonExtract_comparison_with_converted_property_is_not_translated()
    {
        using var context = CreateContext();
        var entities = context.Set<JsonConvertedEntity>();

        Assert.Throws<InvalidOperationException>(
            () => entities.Where(e => EF.Functions.JsonExtract<long>(e.JsonString, "$.number") == e.ConvertedNumber)
                .ToQueryString());
        Assert.Throws<InvalidOperationException>(
            () => entities.Where(e => e.ConvertedNumber == EF.Functions.JsonExtract<long>(e.JsonString, "$.number"))
                .ToQueryString());
        Assert.Throws<InvalidOperationException>(
            () => entities.Where(e => EF.Functions.JsonExtract<DayOfWeek>(e.JsonString, "$.number") == (DayOfWeek)e.ConvertedNumber)
                .ToQueryString());
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonExtract_coalesce_string_literal(bool async)
    {
        await using var context = CreateContext();
        var query = context.JsonEntities.Where(e => e.Id == 1)
            .Select(e => EF.Functions.JsonExtract<string>(e.JsonString, "$.missing") ?? "don't'); SELECT 1; --");

        var result = async ? await query.SingleAsync() : query.Single();

        Assert.Equal("don't'); SELECT 1; --", result);
        AssertSql(
            """
SELECT COALESCE(CAST(json_extract("j"."JsonString", '$.missing') AS TEXT), 'don''t''); SELECT 1; --')
FROM "JsonEntities" AS "j"
WHERE "j"."Id" = 1
LIMIT 2
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonExtract_coalesce_numeric_literals(bool async)
    {
        await using var context = CreateContext();
        var query = context.JsonEntities.Where(e => e.Id == 1).Select(e => new
        {
            Integer = EF.Functions.JsonExtract<long?>(e.JsonString, "$.missing") ?? 8L,
            Real = EF.Functions.JsonExtract<double?>(e.JsonString, "$.missing") ?? 1.5
        });

        var result = async ? await query.SingleAsync() : query.Single();

        Assert.Equal(8L, result.Integer);
        Assert.Equal(1.5, result.Real);
        AssertSql(
            """
SELECT COALESCE(CAST(json_extract("j"."JsonString", '$.missing') AS INTEGER), 8) AS "Integer", COALESCE(CAST(json_extract("j"."JsonString", '$.missing') AS REAL), 1.5) AS "Real"
FROM "JsonEntities" AS "j"
WHERE "j"."Id" = 1
LIMIT 2
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonExtract_coalesce_with_converted_fallback_preserves_model_value(bool async)
    {
        await using var context = CreateContext();
        var query = context.Set<JsonConvertedEntity>().Select(e => new
        {
            Missing = EF.Functions.JsonExtract<string>(e.JsonString, "$.missing") ?? e.ConvertedText,
            Present = EF.Functions.JsonExtract<string>(e.JsonString, "$.value") ?? e.ConvertedText,
            Case = EF.Functions.JsonExtract<string>(e.JsonString, "$.missing") ?? (e.Id == 1 ? e.ConvertedText : null),
            CaseNull = EF.Functions.JsonExtract<string>(e.JsonString, "$.missing") ?? (e.Id != 1 ? e.ConvertedText : null),
            Conditional = e.Id != 1 ? EF.Functions.JsonExtract<string>(e.JsonString, "$.value") : e.ConvertedText,
            Nested = (EF.Functions.JsonExtract<string>(e.JsonString, "$.missing")
                    ?? EF.Functions.JsonExtract<string>(e.JsonString, "$.value"))
                ?? e.ConvertedText
        });

        var result = async ? await query.SingleAsync() : query.Single();

        Assert.Equal("fallback", result.Missing);
        Assert.Equal("converted", result.Present);
        Assert.Equal("fallback", result.Case);
        Assert.Null(result.CaseNull);
        Assert.Equal("fallback", result.Conditional);
        Assert.Equal("converted", result.Nested);
        AssertSql(
            """
SELECT CAST(json_extract("j"."JsonString", '$.missing') AS TEXT), "j"."ConvertedText", CAST(json_extract("j"."JsonString", '$.value') AS TEXT), CAST(json_extract("j"."JsonString", '$.missing') AS TEXT), CASE
    WHEN "j"."Id" = 1 THEN "j"."ConvertedText"
END, CAST(json_extract("j"."JsonString", '$.missing') AS TEXT), CASE
    WHEN "j"."Id" <> 1 THEN "j"."ConvertedText"
END, "j"."Id" <> 1, CAST(json_extract("j"."JsonString", '$.value') AS TEXT), COALESCE(CAST(json_extract("j"."JsonString", '$.missing') AS TEXT), CAST(json_extract("j"."JsonString", '$.value') AS TEXT))
FROM "JsonConvertedEntity" AS "j"
LIMIT 2
""");
    }

    [Fact]
    public void JsonExtract_converted_fallback_in_predicate_is_not_translated()
    {
        using var context = CreateContext();
        var query = context.Set<JsonConvertedEntity>().Where(e =>
            (EF.Functions.JsonExtract<string>(e.JsonString, "$.missing") ?? (e.Id == 1 ? e.ConvertedText : null)) == "fallback");

        Assert.Throws<InvalidOperationException>(() => query.ToQueryString());
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task JsonExtract_path_array_edge_cases(bool async)
    {
        await using var context = CreateContext();
        string[] empty = [];
        string[] single = ["$.RequiredInt"];
        string[] withNull = ["$.RequiredInt", null!];
        var query = context.JsonEntities.Where(e => e.Id == 1).Select(e => new
        {
            Empty = EF.Functions.JsonExtract(e.JsonString, empty),
            Single = EF.Functions.JsonExtract(e.JsonString, single),
            NullPath = EF.Functions.JsonExtract(e.JsonString, withNull)
        });

        var result = async ? await query.SingleAsync() : query.Single();

        Assert.Null(result.Empty);
        Assert.Equal("8", result.Single);
        Assert.Null(result.NullPath);
        AssertSql(
            """
SELECT json_extract("j"."JsonString") AS "Empty", CAST(json_extract("j"."JsonString", '$.RequiredInt') AS TEXT) AS "Single", json_extract("j"."JsonString", '$.RequiredInt', NULL) AS "NullPath"
FROM "JsonEntities" AS "j"
WHERE "j"."Id" = 1
LIMIT 2
""");
    }

    public class JsonTranslationsQuerySqliteFixture : JsonTranslationsQueryFixtureBase, ITestSqlLoggerFactory
    {
        protected override ITestStoreFactory TestStoreFactory
            => SqliteTestStoreFactory.Instance;

        protected override string RemoveJsonProperty(string column, string property)
            => $"json_remove({column}, '$.{property}')";
    }

    private sealed class ConvertedJsonEntity
    {
        public int Id { get; set; }
        public string Json { get; set; } = null!;
        public long Number { get; set; }
        public string Text { get; set; } = null!;
    }

    public sealed class LongOffsetConverter() : ValueConverter<long, long>(value => value + 100, value => value - 100);

    public sealed class StringPrefixConverter() : ValueConverter<string, string>(value => "x" + value, value => value.Substring(1));

    private sealed class DefaultConvertedStringJsonContext(DbContextOptions<DefaultConvertedStringJsonContext> options) : DbContext(options)
    {
        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
            => configurationBuilder.DefaultTypeMapping<string>().HasConversion<StringPrefixConverter>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<ConvertedJsonEntity>();
    }

    private sealed class DefaultConvertedJsonContext(DbContextOptions<DefaultConvertedJsonContext> options) : DbContext(options)
    {
        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
            => configurationBuilder.DefaultTypeMapping<long>().HasConversion<LongOffsetConverter>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<ConvertedJsonEntity>();
    }

    [Fact]
    public virtual void Check_all_tests_overridden()
        => TestHelpers.AssertAllMethodsOverridden(GetType());

    private static string GetJsonDocument(DbFunctions _)
        => """{"value":8}""";

    private void AssertSql(params string[] expected)
        => Fixture.TestSqlLoggerFactory.AssertBaseline(expected);
}
