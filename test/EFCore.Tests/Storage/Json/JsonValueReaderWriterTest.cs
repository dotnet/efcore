// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Microsoft.EntityFrameworkCore.Storage.Json;

public class JsonValueReaderWriterTest
{
    [Theory]
    [InlineData(false, "\"caf\\u00E9 \\u003C\\u0026\"")]
    [InlineData(true, "\"caf\u00e9 <&\"")]
    public void Writes_UTF8_using_writer_options(bool relaxedEscaping, string expected)
    {
        var options = new JsonWriterOptions
        {
            Encoder = relaxedEscaping ? JavaScriptEncoder.UnsafeRelaxedJsonEscaping : JavaScriptEncoder.Default
        };
        var json = JsonStringReaderWriter.Instance.ToJsonBytes("caf\u00e9 <&", options);

        Assert.Equal(Encoding.UTF8.GetBytes(expected), json.ToArray());
    }

    [Fact]
    public void Rejects_null_when_reader_writer_does_not_handle_nulls()
    {
        Assert.Equal(
            "value", Assert.Throws<ArgumentNullException>(() => JsonStringReaderWriter.Instance.ToJsonBytes(null)).ParamName);
        Assert.Equal(
            "value", Assert.Throws<ArgumentNullException>(() => JsonStringReaderWriter.Instance.ToJsonString(null, context: null)).ParamName);
    }

    [Fact]
    public void Passes_null_to_reader_writer_that_handles_nulls()
    {
        var readerWriter = new NullHandlingReaderWriter();

        Assert.Equal("\"sentinel\"", Encoding.UTF8.GetString(readerWriter.ToJsonBytes(null).Span));
        Assert.Equal("\"sentinel\"", readerWriter.ToJsonString(null, context: null));
    }

    [Theory]
    [InlineData("\u6D4B\u8BD5", "\"\u6D4B\u8BD5\"", "\"\\u6D4B\\u8BD5\"")]
    [InlineData("<>&'+", "\"<>&'+\"", "\"\\u003C\\u003E\\u0026\\u0027\\u002B\"")]
    [InlineData("\"\\\n", "\"\\\"\\\\\\n\"", "\"\\u0022\\\\\\n\"")]
    public void Strings_use_configured_escaping(string value, string relaxedJson, string escapedJson)
    {
        Assert.Equal(relaxedJson, JsonStringReaderWriter.Instance.ToJsonString(value, context: null));
        using var context = CreateContext(new JsonWriterOptions { Encoder = JavaScriptEncoder.Default });
        var json = JsonStringReaderWriter.Instance.ToJsonString(value, context);
        Assert.Equal(escapedJson, json);
        Assert.Equal(value, JsonStringReaderWriter.Instance.FromJsonString(json));
    }

    [Fact]
    public void Existing_default_argument_calls_remain_unambiguous()
    {
        var readerWriter = JsonStringReaderWriter.Instance;

        Assert.Equal("\"value\"", readerWriter.ToJsonString("value", default));
        Assert.Equal("""{"Name":"value"}""", readerWriter.ToJsonObjectString("Name", "value", default));
        Assert.Equal("value", readerWriter.FromJsonString("\"value\"", null, default));
    }

    [Fact]
    public void Property_names_use_configured_escaping()
    {
        using var context = CreateContext(new JsonWriterOptions { Encoder = JavaScriptEncoder.Default });
        var json = JsonStringReaderWriter.Instance.ToJsonObjectString(
            "\u540D'\"", "\u503C", context);

        Assert.Equal("""{"\u540D\u0027\u0022":"\u503C"}""", json);
        using var document = JsonDocument.Parse(json);
        Assert.Equal("\u503C", document.RootElement.GetProperty("\u540D'\"").GetString());
    }

    [Fact]
    public void Characters_and_collections_use_configured_escaping()
    {
        var readerWriter = new JsonCollectionOfStructsReaderWriter<List<char>, char>(JsonCharReaderWriter.Instance);
        List<char> value = ['\u540D', '+', '"'];
        using var context = CreateContext(new JsonWriterOptions { Encoder = JavaScriptEncoder.Default });
        var json = readerWriter.ToJsonString(value, context);

        Assert.Equal("""["\u540D","\u002B","\u0022"]""", json);
        Assert.Equal(value, readerWriter.FromJsonString(json));
    }

    [Fact]
    public void Converted_values_use_configured_escaping()
    {
        var readerWriter = new JsonConvertedValueReaderWriter<int, string>(
            JsonStringReaderWriter.Instance,
            new ValueConverter<int, string>(v => "\u503C" + v, v => int.Parse(v.Substring(1))));
        using var context = CreateContext(new JsonWriterOptions { Encoder = JavaScriptEncoder.Default });
        var json = readerWriter.ToJsonString(1, context);

        Assert.Equal("\"\\u503C1\"", json);
        Assert.Equal(1, readerWriter.FromJsonString(json));
    }

    [Fact]
    public void Caller_supplied_writer_controls_escaping()
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            JsonStringReaderWriter.Instance.ToJsonTyped(writer, "\u503C", context: null);
        }

        Assert.Equal("\"\\u503C\"", Encoding.UTF8.GetString(stream.ToArray()));
    }

    [Fact]
    public void FromJsonString_uses_reader_options()
    {
        var readerWriter = new JsonCollectionOfStructsReaderWriter<List<int>, int>(JsonInt32ReaderWriter.Instance);
        const string json = "[1, /* comment */ 2,]";
        using var context = InMemoryTestHelpers.Instance.CreateContext(
            InMemoryTestHelpers.Instance.UseProviderOptions(new DbContextOptionsBuilder())
                .UseJsonReaderOptions(new JsonReaderOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip })
                .Options);

        Assert.ThrowsAny<JsonException>(() => readerWriter.FromJsonString(json));
        Assert.Equal(
            new List<int> { 1, 2 },
            readerWriter.FromJsonString(json, context));
    }

    private static DbContext CreateContext(JsonWriterOptions writerOptions)
        => InMemoryTestHelpers.Instance.CreateContext(
            InMemoryTestHelpers.Instance.UseProviderOptions(new DbContextOptionsBuilder())
                .UseJsonWriterOptions(writerOptions)
                .Options);

    private sealed class NullHandlingReaderWriter : JsonValueReaderWriter<string>
    {
        public override bool HandlesNullWrites
            => true;

        public override string FromJsonTyped(ref Utf8JsonReaderManager manager, DbContext? context = null, object? existingObject = null)
            => manager.CurrentReader.GetString()!;

        public override void ToJsonTyped(Utf8JsonWriter writer, string value, DbContext? context = null)
            => writer.WriteStringValue(value ?? "sentinel");

        public override Expression ConstructorExpression
            => Expression.New(typeof(NullHandlingReaderWriter));
    }
}
