// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.Azure.Cosmos;
using Microsoft.EntityFrameworkCore.Cosmos.Metadata.Internal;
using Microsoft.EntityFrameworkCore.Cosmos.Query.Internal;
using Microsoft.EntityFrameworkCore.Storage.Internal;
using Microsoft.EntityFrameworkCore.Storage.Json;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Microsoft.EntityFrameworkCore.Cosmos.Storage.Internal;

public class CosmosTypeMappingSourceTest
{
    [Fact]
    public void Lookup_from_existing_mapping_uses_model_configuration()
    {
        var model = CosmosTestHelpers.Instance.CreateConventionBuilder(
            configureConventions: c => c.DefaultTypeMapping<DateTime>().HasJsonValueReaderWriter<LegacyDateTimeReaderWriter>())
            .FinalizeModel();
        ITypeMappingSource source = CreateTypeMappingSource(model);
        var originalMapping = source.FindMapping(typeof(DateTime))!;
        var mapping = source.FindMapping(originalMapping, model)!;
        var value = new DateTime(2026, 1, 1, 0, 0, 0, 123, DateTimeKind.Utc);

        Assert.Equal("\"2026-01-01T00:00:00.123Z\"", mapping.JsonValueReaderWriter!.ToJsonString(value, context: null));
        Assert.Equal(value, mapping.JsonValueReaderWriter.FromJsonString("\"2026-01-01T00:00:00.123Z\""));
        Assert.Equal("\"2026-01-01T00:00:00.1230000Z\"", originalMapping.JsonValueReaderWriter!.ToJsonString(value, context: null));
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Configured_reader_preserves_nullable_provider_conversion(bool typeMappingDefault)
    {
        var builder = CosmosTestHelpers.Instance.CreateConventionBuilder(
            configureConventions: c =>
            {
                if (typeMappingDefault)
                {
                    c.DefaultTypeMapping<int>().HasJsonValueReaderWriter<JsonInt32ReaderWriter>();
                }
            });
        var property = builder.Entity<MyType>().Property<int?>("Value")
            .HasConversion(new ValueConverter<int?, int?>(v => v * 10, v => v / 10));
        if (!typeMappingDefault)
        {
            property.HasJsonValueReaderWriter<JsonInt32ReaderWriter>();
        }

        var model = builder.FinalizeModel();
        var mapping = CreateTypeMappingSource(model).FindMapping(
            model.FindEntityType(typeof(MyType))!.FindProperty("Value")!)!;

        Assert.Equal("430", mapping.JsonValueReaderWriter!.ToJsonString(43, context: null));
        Assert.Equal(43, mapping.JsonValueReaderWriter.FromJsonString("430"));
    }

    [Theory]
    [InlineData(typeof(Dictionary<string, decimal?>), true)]
    [InlineData(typeof(IDictionary<string, decimal?>), true)]
    [InlineData(typeof(IReadOnlyDictionary<string, decimal?>), true)]
    [InlineData(typeof(Dictionary<string, decimal>), false)]
    [InlineData(typeof(IDictionary<string, decimal>), false)]
    [InlineData(typeof(IReadOnlyDictionary<string, decimal>), false)]
    public void Dictionary_values_use_nullable_reader_writer(Type dictionaryType, bool nullableValues)
    {
        var builder = CosmosTestHelpers.Instance.CreateConventionBuilder(
            configureConventions: c => c.DefaultTypeMapping<decimal>().HasJsonValueReaderWriter<NullableDecimalReaderWriter>());
        builder.Entity<MyType>().Property(dictionaryType, "Values");
        var model = builder.FinalizeModel();
        var source = CreateTypeMappingSource(model);
        var property = model.FindEntityType(typeof(MyType))!.FindProperty("Values")!;
        object value = nullableValues
            ? new Dictionary<string, decimal?> { ["number"] = 1.25m, ["null"] = null }
            : new Dictionary<string, decimal> { ["number"] = 1.25m, ["zero"] = 0m };
        var json = nullableValues ? "{\"number\":1.25,\"null\":null}" : "{\"number\":1.25,\"zero\":0}";

        foreach (var mapping in new[] { source.FindMapping(property)!, source.FindMapping(dictionaryType, model)! })
        {
            var reader = mapping.JsonValueReaderWriter!;
#pragma warning disable EF9100 // Precompiled query is experimental.
            var reconstructedReader = Expression.Lambda<Func<JsonValueReaderWriter>>(reader.ConstructorExpression)
                .Compile(preferInterpretation: true)();
#pragma warning restore EF9100
            foreach (var roundTripReader in new[] { reader, reconstructedReader })
            {
                Assert.Equal(json, roundTripReader.ToJsonString(value, context: null));
                if (nullableValues)
                {
                    Assert.Equal(
                        (Dictionary<string, decimal?>)value,
                        Assert.IsType<Dictionary<string, decimal?>>(roundTripReader.FromJsonString(json)));
                }
                else
                {
                    Assert.Equal(
                        (Dictionary<string, decimal>)value,
                        Assert.IsType<Dictionary<string, decimal>>(roundTripReader.FromJsonString(json)));
                }
            }
        }
    }

    public sealed class NullableDecimalReaderWriter : JsonValueReaderWriter<decimal?>
    {
        public override decimal? FromJsonTyped(ref Utf8JsonReaderManager manager, DbContext? context = null, object? existingObject = null)
            => manager.CurrentReader.TokenType == JsonTokenType.Null ? null : manager.CurrentReader.GetDecimal();

        public override void ToJsonTyped(Utf8JsonWriter writer, decimal? value, DbContext? context = null)
        {
            if (value is { } number)
            {
                writer.WriteNumberValue(number);
            }
            else
            {
                writer.WriteNullValue();
            }
        }

        public override Expression ConstructorExpression
            => Expression.New(typeof(NullableDecimalReaderWriter));
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, false)]
    [InlineData(false, false, true)]
    [InlineData(false, true, true)]
    [InlineData(true, false, true)]
    [InlineData(true, true, true)]
    public void Parameter_collections_infer_compared_member_reader_writer(bool legacyDefault, bool memberOverride, bool collectionDefault)
    {
        var legacyMember = memberOverride ? !legacyDefault : legacyDefault;
        var builder = CosmosTestHelpers.Instance.CreateConventionBuilder(
            configureConventions: c =>
            {
                c.DefaultTypeMapping<DateTime>().HasJsonValueReaderWriter(
                    legacyDefault ? typeof(LegacyDateTimeReaderWriter) : typeof(JsonDateTimeReaderWriter));
                if (collectionDefault)
                {
                    c.DefaultTypeMapping<DateTime[]>().HasJsonValueReaderWriter<LegacyDateTimeArrayReaderWriter>();
                }
            });
        var propertyBuilder = builder.Entity<MyType>().Property<DateTime>("Timestamp");
        if (memberOverride)
        {
            propertyBuilder.HasJsonValueReaderWriter(
                legacyMember ? typeof(LegacyDateTimeReaderWriter) : typeof(JsonDateTimeReaderWriter));
        }

        var model = builder.FinalizeModel();
        var source = CreateTypeMappingSource(model);
        var property = model.FindEntityType(typeof(MyType))!.FindProperty("Timestamp")!;
        var memberMapping = source.FindMapping(property)!;
        var factory = new SqlExpressionFactory(source, model);
        var (item, array) = factory.ApplyTypeMappingsOnItemAndArray(
            new ScalarReferenceExpression("Timestamp", typeof(DateTime), memberMapping),
            new SqlParameterExpression("timestamps", typeof(DateTime[]), source.FindMapping(typeof(DateTime[]), model)));
        var timestamp = new DateTime(2026, 1, 1, 0, 0, 0, 123, DateTimeKind.Utc);

        Assert.Same(memberMapping, item.TypeMapping);
        Assert.Equal(
            legacyMember ? "[\"2026-01-01T00:00:00.123Z\"]" : "[\"2026-01-01T00:00:00.1230000Z\"]",
            array.TypeMapping!.JsonValueReaderWriter!.ToJsonString(new[] { timestamp }, context: null));
    }

    [Theory]
    [InlineData(typeof(Dictionary<string, DateTime>))]
    [InlineData(typeof(IDictionary<string, DateTime>))]
    [InlineData(typeof(IReadOnlyDictionary<string, DateTime>))]
    [InlineData(typeof(ReadOnlyMemory<DateTime>))]
    public void Nested_elements_use_model_reader_writer_defaults(Type collectionType)
    {
        var builder = CosmosTestHelpers.Instance.CreateConventionBuilder(configureConventions: c =>
            c.DefaultTypeMapping<DateTime>().HasJsonValueReaderWriter<LegacyDateTimeReaderWriter>());
        builder.Entity<MyType>().Property(collectionType, "Times");
        var model = builder.FinalizeModel();
        var source = CreateTypeMappingSource(model);
        var date = new DateTime(2026, 1, 1, 0, 0, 0, 123, DateTimeKind.Utc);
        var memory = collectionType == typeof(ReadOnlyMemory<DateTime>);
        object value = memory
            ? new ReadOnlyMemory<DateTime>([date])
            : new Dictionary<string, DateTime> { ["date"] = date };
        var expected = memory ? "[\"2026-01-01T00:00:00.123Z\"]" : "{\"date\":\"2026-01-01T00:00:00.123Z\"}";
        var property = model.FindEntityType(typeof(MyType))!.FindProperty("Times")!;

        foreach (var mapping in new[] { source.FindMapping(property)!, source.FindMapping(collectionType, model)! })
        {
            var reader = mapping.JsonValueReaderWriter!;
            Assert.Equal(expected, reader.ToJsonString(value, context: null));
            var result = reader.FromJsonString(expected);
            if (memory)
            {
                Assert.Equal(new[] { date }, Assert.IsType<ReadOnlyMemory<DateTime>>(result).ToArray());
            }
            else
            {
                Assert.Equal(
                    new[] { new KeyValuePair<string, DateTime>("date", date) },
                    Assert.IsAssignableFrom<IEnumerable<KeyValuePair<string, DateTime>>>(result));
            }
        }

        Assert.Contains(".1230000Z", source.FindMapping(collectionType)!.JsonValueReaderWriter!.ToJsonString(value, context: null));
    }

    [Fact]
    public void Reader_writer_defaults_flow_recursively_into_dictionary_collections()
    {
        var builder = CosmosTestHelpers.Instance.CreateConventionBuilder(configureConventions: c =>
            c.DefaultTypeMapping<DateTime>().HasJsonValueReaderWriter<LegacyDateTimeReaderWriter>());
        var model = builder.FinalizeModel();
        var mapping = CreateTypeMappingSource(model).FindMapping(typeof(Dictionary<string, List<DateTime>>), model)!;
        var date = new DateTime(2026, 1, 1, 0, 0, 0, 123, DateTimeKind.Utc);
        var reader = mapping.JsonValueReaderWriter!;
        var json = reader.ToJsonString(new Dictionary<string, List<DateTime>> { ["dates"] = [date] }, context: null);
        Assert.Equal("{\"dates\":[\"2026-01-01T00:00:00.123Z\"]}", json);
        Assert.Equal(
            new[] { date },
            Assert.IsAssignableFrom<IEnumerable<KeyValuePair<string, List<DateTime>>>>(reader.FromJsonString(json)).Single().Value);
    }

    [Theory]
    [InlineData(typeof(Dictionary<string, float[]>))]
    [InlineData(typeof(IDictionary<string, float[]>))]
    [InlineData(typeof(IReadOnlyDictionary<string, float[]>))]
    [InlineData(typeof(Dictionary<string, string[]>))]
    [InlineData(typeof(IDictionary<string, string[]>))]
    [InlineData(typeof(IReadOnlyDictionary<string, string[]>))]
    public void Dictionary_values_use_configured_collection_reader_writer(Type dictionaryType)
    {
        var references = dictionaryType.GenericTypeArguments[1] == typeof(string[]);
        var builder = CosmosTestHelpers.Instance.CreateConventionBuilder(configureConventions: c =>
        {
            c.DefaultTypeMapping<float[]>().HasJsonValueReaderWriter<JsonFloatArrayReaderWriter>();
            c.DefaultTypeMapping<string[]>().HasJsonValueReaderWriter<JsonStringArrayReaderWriter>();
        });
        builder.Entity<MyType>().Property(dictionaryType, "Values");
        var model = builder.FinalizeModel();
        var source = CreateTypeMappingSource(model);
        var property = model.FindEntityType(typeof(MyType))!.FindProperty("Values")!;
        object value = references
            ? new Dictionary<string, string[]> { ["values"] = ["one", "two"], ["empty"] = [] }
            : new Dictionary<string, float[]> { ["values"] = [1, 2], ["empty"] = [] };
        var expected = references ? "{\"values\":[\"one\",\"two\"],\"empty\":[]}" : "{\"values\":[1,2],\"empty\":[]}";

        foreach (var mapping in new[] { source.FindMapping(property)!, source.FindMapping(dictionaryType, model)! })
        {
            var reader = mapping.JsonValueReaderWriter!;
            Assert.Equal(expected, reader.ToJsonString(value, context: null));
            var result = reader.FromJsonString(expected);
            if (references)
            {
                var dictionary = Assert.IsType<Dictionary<string, string[]>>(result);
                Assert.Equal(new[] { "values", "empty" }, dictionary.Keys);
                Assert.Equal(new[] { "one", "two" }, dictionary["values"]);
                Assert.Empty(dictionary["empty"]);
            }
            else
            {
                var dictionary = Assert.IsType<Dictionary<string, float[]>>(result);
                Assert.Equal(new[] { "values", "empty" }, dictionary.Keys);
                Assert.Equal(new float[] { 1, 2 }, dictionary["values"]);
                Assert.Empty(dictionary["empty"]);
            }
        }
    }

    public sealed class JsonStringArrayReaderWriter : JsonValueReaderWriter<string[]>
    {
        private static readonly JsonCollectionOfReferencesReaderWriter<string[], string> Reader =
            new(JsonStringReaderWriter.Instance);

        public override string[] FromJsonTyped(ref Utf8JsonReaderManager manager, DbContext? context = null, object? existingObject = null)
            => (string[])Reader.FromJsonTyped(ref manager, context, existingObject);

        public override void ToJsonTyped(Utf8JsonWriter writer, string[] value, DbContext? context = null)
            => Reader.ToJsonTyped(writer, value, context);

        public override Expression ConstructorExpression
            => Expression.New(typeof(JsonStringArrayReaderWriter));
    }

    public sealed class LegacyDateTimeReaderWriter : JsonValueReaderWriter<DateTime>
    {
        private static readonly JsonDateTimeReaderWriter Reader = new("yyyy-MM-dd'T'HH:mm:ss.fffK");
        public override DateTime FromJsonTyped(ref Utf8JsonReaderManager manager, DbContext? context = null, object? existingObject = null)
            => Reader.FromJsonTyped(ref manager, context, existingObject);
        public override void ToJsonTyped(Utf8JsonWriter writer, DateTime value, DbContext? context = null)
            => Reader.ToJsonTyped(writer, value, context);
        public override Expression ConstructorExpression
            => Expression.New(typeof(LegacyDateTimeReaderWriter));
    }

    public sealed class LegacyDateTimeArrayReaderWriter : JsonValueReaderWriter<DateTime[]>
    {
        private static readonly JsonCollectionOfStructsReaderWriter<DateTime[], DateTime> Reader = new(new LegacyDateTimeReaderWriter());

        public override DateTime[] FromJsonTyped(ref Utf8JsonReaderManager manager, DbContext? context = null, object? existingObject = null)
            => (DateTime[])Reader.FromJsonTyped(ref manager, context, existingObject);

        public override void ToJsonTyped(Utf8JsonWriter writer, DateTime[] value, DbContext? context = null)
            => Reader.ToJsonTyped(writer, value, context);

        public override Expression ConstructorExpression
            => Expression.New(typeof(LegacyDateTimeArrayReaderWriter));
    }

    [Theory, InlineData(false, false), InlineData(false, true), InlineData(true, false), InlineData(true, true)]
    public void Configured_string_reader_preserves_Guid_conversion(bool nullable, bool typeMappingDefault)
    {
        var builder = CosmosTestHelpers.Instance.CreateConventionBuilder(
            configureConventions: c =>
            {
                if (typeMappingDefault)
                {
                    c.DefaultTypeMapping<Guid>().HasJsonValueReaderWriter<JsonStringReaderWriter>();
                }
            });
        var property = builder.Entity<MyType>().Property(nullable ? typeof(Guid?) : typeof(Guid), "Value");
        if (!typeMappingDefault)
        {
            property.HasJsonValueReaderWriter<JsonStringReaderWriter>();
        }

        var model = builder.FinalizeModel();
        var mapping = CreateTypeMappingSource(model).FindMapping(
            model.FindEntityType(typeof(MyType))!.FindProperty("Value")!)!;
        var value = Guid.Parse("a8f13d1e-4ef7-4a3a-bcc3-e29f6c264ccb");

        Assert.IsType<GuidToStringConverter>(mapping.Converter);
        Assert.Equal("\"a8f13d1e-4ef7-4a3a-bcc3-e29f6c264ccb\"", mapping.JsonValueReaderWriter!.ToJsonString(value, context: null));
        Assert.Equal(value, mapping.JsonValueReaderWriter.FromJsonString("\"a8f13d1e-4ef7-4a3a-bcc3-e29f6c264ccb\""));
    }

    [Theory, InlineData(false, false), InlineData(false, true), InlineData(true, false), InlineData(true, true)]
    public void Vector_mapping_uses_configured_json_reader_writer(bool readOnlyMemory, bool memberConfiguration)
    {
        var clrType = readOnlyMemory ? typeof(ReadOnlyMemory<float>) : typeof(float[]);
        var builder = CosmosTestHelpers.Instance.CreateConventionBuilder(configureConventions: c =>
        {
            if (!memberConfiguration)
            {
                c.DefaultTypeMapping(clrType).HasJsonValueReaderWriter<JsonFloatArrayReaderWriter>();
            }
        });
        var property = builder.Entity<MyType>().Property(clrType, "Vector").IsVectorProperty(DistanceFunction.Cosine, 3);
        if (memberConfiguration)
        {
            property.HasJsonValueReaderWriter<JsonFloatArrayReaderWriter>();
        }

        var model = builder.FinalizeModel();
        var mapping = Assert.IsType<CosmosVectorTypeMapping>(
            CreateTypeMappingSource(model).FindMapping(model.FindEntityType(typeof(MyType))!.FindProperty("Vector")!));
        var readerWriter = mapping.JsonValueReaderWriter!;
        var innerReaderWriter = readerWriter is IJsonConvertedValueReaderWriter converted
            ? converted.InnerReaderWriter
            : readerWriter;

        Assert.IsType<JsonFloatArrayReaderWriter>(innerReaderWriter);
        Assert.Equal(DistanceFunction.Cosine, mapping.VectorType.DistanceFunction);
        Assert.Equal(3, mapping.VectorType.Dimensions);
        if (readOnlyMemory)
        {
            Assert.Equal("[1,2,3]", readerWriter.ToJsonString(new ReadOnlyMemory<float>([1, 2, 3]), context: null));
            Assert.Equal(new float[] { 1, 2, 3 }, Assert.IsType<ReadOnlyMemory<float>>(readerWriter.FromJsonString("[1,2,3]")).ToArray());
        }
        else
        {
            Assert.Equal("[1,2,3]", readerWriter.ToJsonString(new float[] { 1, 2, 3 }, context: null));
            Assert.Equal(new float[] { 1, 2, 3 }, Assert.IsType<float[]>(readerWriter.FromJsonString("[1,2,3]")));
        }

        Assert.Equal(
            "[1,2,3]",
            System.Text.Encoding.UTF8.GetString(
                Assert.IsType<SqlRawJsonParameter>(mapping.CreateParameter("p", new float[] { 1, 2, 3 }, context: null)).ValueJson.Span));
        Assert.Equal(
            "[1,2,3]",
            System.Text.Encoding.UTF8.GetString(
                Assert.IsType<SqlRawJsonParameter>(mapping.CreateParameter("p", new ReadOnlyMemory<float>([1, 2, 3]), context: null)).ValueJson.Span));
    }

    [Fact]
    public void Default_json_reader_writer_reuses_model_aware_mapping()
    {
        var builder = CosmosTestHelpers.Instance.CreateConventionBuilder(configureConventions: c =>
            c.DefaultTypeMapping<float[]>().HasJsonValueReaderWriter<JsonFloatArrayReaderWriter>());
        var model = builder.FinalizeModel();
        var source = CreateTypeMappingSource(model);

        var mapping = source.FindMapping(typeof(float[]), model)!;

        Assert.Same(mapping, source.FindMapping(typeof(float[]), model));
        var readerWriter = Assert.IsType<JsonFloatArrayReaderWriter>(mapping.JsonValueReaderWriter);
        Assert.Equal("[1,2,3]", readerWriter.ToJsonString(new float[] { 1, 2, 3 }, context: null));
        Assert.Equal(new float[] { 1, 2, 3 }, Assert.IsType<float[]>(readerWriter.FromJsonString("[1,2,3]")));
    }

    [Fact]
    public void Byte_vector_mapping_does_not_reuse_base64_reader_from_scalar_mapping()
    {
        var model = CreateModelBuilder().FinalizeModel();
        var mapping = Assert.IsAssignableFrom<CosmosTypeMapping>(CreateTypeMappingSource(model).FindMapping(typeof(byte[]), model));
        var vectorMapping = new CosmosVectorTypeMapping(mapping, new CosmosVectorType(DistanceFunction.Cosine, 2));

        Assert.Null(vectorMapping.Converter);
        Assert.Equal("[0,255]", vectorMapping.JsonValueReaderWriter!.ToJsonString(new byte[] { 0, 255 }, context: null));
        Assert.Equal(
            "[0,255]",
            System.Text.Encoding.UTF8.GetString(
                Assert.IsType<SqlRawJsonParameter>(vectorMapping.CreateParameter("p", new byte[] { 0, 255 }, context: null)).ValueJson.Span));
    }

    public sealed class JsonFloatArrayReaderWriter : JsonValueReaderWriter<float[]>
    {
        private static readonly JsonCollectionOfStructsReaderWriter<float[], float> ReaderWriter = new(JsonFloatReaderWriter.Instance);

        public override float[] FromJsonTyped(ref Utf8JsonReaderManager manager, DbContext? context = null, object? existingObject = null)
            => (float[])ReaderWriter.FromJsonTyped(ref manager, context, existingObject);

        public override void ToJsonTyped(Utf8JsonWriter writer, float[] value, DbContext? context = null)
            => ReaderWriter.ToJsonTyped(writer, value, context);

        public override Expression ConstructorExpression
            => Expression.New(typeof(JsonFloatArrayReaderWriter));
    }

    [Fact]
    public void Structural_serialization_uses_executing_context()
    {
        var options = new DbContextOptionsBuilder<SerializationContext>()
            .UseCosmos(CosmosTestEnvironment.DefaultConnection, CosmosTestEnvironment.AuthToken, "test")
            .Options;
        using var first = new SerializationContext(options, "A");
        using var second = new SerializationContext(options, "B");
        Assert.Same(first.Model, second.Model);

        var entity = new SerializationEntity { Id = "id", Value = "x" };
        var serializer = new CosmosStructuralTypeSerializerProvider().Get(first.Model.FindEntityType(typeof(SerializationEntity))!);
        using var firstDocument = JsonDocument.Parse(serializer.Serialize(entity, false, first));
        using var secondDocument = JsonDocument.Parse(serializer.Serialize(entity, false, second));
        using var contextFreeDocument = JsonDocument.Parse(serializer.Serialize(entity));
        Assert.Equal("x:A", firstDocument.RootElement.GetProperty(nameof(SerializationEntity.Value)).GetString());
        Assert.Equal("x:B", secondDocument.RootElement.GetProperty(nameof(SerializationEntity.Value)).GetString());
        Assert.Equal("x:null", contextFreeDocument.RootElement.GetProperty(nameof(SerializationEntity.Value)).GetString());

        var entityType = first.Model.FindEntityType(typeof(SerializationEntity))!;
        var idDefinition = new JsonIdDefinition([entityType.FindProperty(nameof(SerializationEntity.Id))!], entityType, false);
        Assert.Equal("kind:A|id", idDefinition.GenerateIdString(["id"], first));
        Assert.Equal("kind:B|id", idDefinition.GenerateIdString(["id"], second));
        Assert.Equal("kind:null|id", idDefinition.GenerateIdString(["id"], null));
    }

    [Fact]
    public void Query_parameters_and_literals_use_context_for_converted_values()
    {
        using var serviceProvider = new ServiceCollection().AddEntityFrameworkCosmos().BuildServiceProvider();
        using var context = new DbContext(
            new DbContextOptionsBuilder()
                .UseCosmos(CosmosTestEnvironment.DefaultConnection, CosmosTestEnvironment.AuthToken, "test")
                .UseInternalServiceProvider(serviceProvider)
                .UseJsonWriterOptions(new JsonWriterOptions { Encoder = JavaScriptEncoder.Default })
                .Options);
        var converter = new ValueConverter<string, string>(
            (v, c) => v + (c == null ? "-" : "\u503C"),
            (v, c) => v + (c == null ? "-" : "B"));
        var mapping = (CosmosTypeMapping)GetTypeMapping(typeof(string)).WithComposedConverter(converter);
        Assert.Equal("\"x\\u503C\"", mapping.CreateParameter("p", "x", context).ToJsonString());
        Assert.Equal("\"x\\u503C\"", mapping.GenerateSqlLiteral("x", context));
        Assert.Equal("\"x-\"", mapping.CreateParameter("p", "x", null).ToJsonString());

        var collectionMapping = new CosmosTypeMapping(
            typeof(List<string>),
            elementMapping: mapping,
            jsonValueReaderWriter: new JsonCollectionOfReferencesReaderWriter<List<string>, string>(mapping.JsonValueReaderWriter!));
        Assert.Equal("""["x\u503C"]""", collectionMapping.CreateParameter("p", new List<string> { "x" }, context).ToJsonString());
        Assert.Equal("""["x\u503C"]""", collectionMapping.GenerateSqlLiteral(new List<string> { "x" }, context));
    }

    private sealed class SerializationContext(DbContextOptions<SerializationContext> options, string marker) : DbContext(options)
    {
        public string Marker { get; } = marker;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<SerializationEntity>().Property(e => e.Value)
                .HasConversion<string>(
                    (value, context) => value + ":" + (context == null ? "null" : ((SerializationContext)context).Marker),
                    (value, context) => value + ":" + (context == null ? "null" : ((SerializationContext)context).Marker));
            modelBuilder.Entity<SerializationEntity>().HasDiscriminator<string>("Kind").HasValue<SerializationEntity>("kind");
            modelBuilder.Entity<SerializationEntity>().Property<string>("Kind")
                .HasConversion<string>(
                    (value, context) => value + ":" + (context == null ? "null" : ((SerializationContext)context).Marker),
                    (value, context) => value + ":" + (context == null ? "null" : ((SerializationContext)context).Marker));
        }
    }

    private sealed class SerializationEntity
    {
        public string Id { get; set; } = "";
        public string Value { get; set; } = "";
    }

    [Fact]
    public void Dictionary_readers_and_writers_pass_context_to_converted_values()
    {
        using var serviceProvider = new ServiceCollection().AddEntityFrameworkCosmos().BuildServiceProvider();
        using var context = new DbContext(
            new DbContextOptionsBuilder()
                .UseCosmos(CosmosTestEnvironment.DefaultConnection, CosmosTestEnvironment.AuthToken, "test")
                .UseInternalServiceProvider(serviceProvider)
                .Options);
        var intReader = new JsonConvertedValueReaderWriter<int, int>(
            JsonInt32ReaderWriter.Instance,
            new ValueConverter<int, int>((v, c) => v + (c == null ? 0 : 10), (v, c) => v - (c == null ? 0 : 10)));
        var stringReader = new JsonConvertedValueReaderWriter<string, string>(
            JsonStringReaderWriter.Instance,
            new ValueConverter<string, string>((v, c) => v + (c == null ? "-" : "A"), (v, c) => v + (c == null ? "-" : "B")));

        var scalar = new CosmosTypeMappingSource.CosmosJsonStringKeyedDictionaryReaderWriter<int>(intReader);
        Assert.Equal("""{"a":11}""", scalar.ToJsonString(new Dictionary<string, int> { ["a"] = 1 }, context));
        Assert.Equal(1, ((Dictionary<string, int>)scalar.FromJsonString("""{"a":11}""", context))["a"]);

        var nullable = new CosmosTypeMappingSource.CosmosJsonStringKeyedDictionaryNullableValueReaderWriter<int>(intReader);
        var nullableValues = new Dictionary<string, int?> { ["a"] = 1, ["b"] = null };
        Assert.Equal("""{"a":11,"b":null}""", nullable.ToJsonString(nullableValues, context));
        var nullableResult = (Dictionary<string, int?>)nullable.FromJsonString("""{"a":11,"b":null}""", context);
        Assert.Equal(1, nullableResult["a"]);
        Assert.Null(nullableResult["b"]);

        var numbers = new JsonCollectionOfStructsReaderWriter<List<int>, int>(intReader);
        var numberDictionary = new CosmosTypeMappingSource.CosmosJsonStringKeyedDictionaryCollectionValueReaderWriter<List<int>, int>(numbers);
        Assert.Equal("""{"a":[11,12]}""", numberDictionary.ToJsonString(new Dictionary<string, List<int>> { ["a"] = [1, 2] }, context));
        Assert.Equal([1, 2], ((Dictionary<string, List<int>>)numberDictionary.FromJsonString("""{"a":[11,12]}""", context))["a"]);

        var strings = new JsonCollectionOfReferencesReaderWriter<List<string>, string>(stringReader);
        var stringDictionary = new CosmosTypeMappingSource.CosmosJsonStringKeyedDictionaryReferenceCollectionValueReaderWriter<List<string>, string>(strings);
        Assert.Equal("""{"a":["xA"]}""", stringDictionary.ToJsonString(new Dictionary<string, List<string>> { ["a"] = ["x"] }, context));
        Assert.Equal(["xAB"], ((Dictionary<string, List<string>>)stringDictionary.FromJsonString("""{"a":["xA"]}""", context))["a"]);
    }

    [Fact]
    public void Can_map_sbyte()
        => Can_map_scalar_by_clr_type<sbyte, JsonSByteReaderWriter>(1, "1");

    [Fact]
    public void Can_map_short()
        => Can_map_scalar_by_clr_type<short, JsonInt16ReaderWriter>(1, "1");

    [Fact]
    public void Can_map_int()
        => Can_map_scalar_by_clr_type<int, JsonInt32ReaderWriter>(1, "1");

    [Fact]
    public void Can_map_long()
        => Can_map_scalar_by_clr_type<long, JsonInt64ReaderWriter>(1, "1");

    [Fact]
    public void Can_map_byte()
        => Can_map_scalar_by_clr_type<byte, JsonByteReaderWriter>(1, "1");

    [Fact]
    public void Can_map_ushort()
        => Can_map_scalar_by_clr_type<ushort, JsonUInt16ReaderWriter>(1, "1");

    [Fact]
    public void Can_map_uint()
        => Can_map_scalar_by_clr_type<uint, JsonUInt32ReaderWriter>(1, "1");

    [Fact]
    public void Can_map_ulong()
        => Can_map_scalar_by_clr_type<ulong, JsonUInt64ReaderWriter>(1, "1");

    [Fact]
    public void Can_map_char()
        => Can_map_scalar_by_clr_type<char, JsonCharReaderWriter>('A', "\"A\"");

    [Fact]
    public void Can_map_decimal()
        => Can_map_scalar_by_clr_type<decimal, CosmosJsonDecimalReaderWriter>(1.33m, "1.33");

    [Fact]
    public void Can_map_float()
        => Can_map_scalar_by_clr_type<float, JsonFloatReaderWriter>(1.33f, "1.33", "DefaultFloatValueComparer");

    [Fact]
    public void Can_map_double()
        => Can_map_scalar_by_clr_type<double, JsonDoubleReaderWriter>(1.33, "1.33", "DefaultDoubleValueComparer");

    [Fact]
    public void Can_map_bool()
        => Can_map_scalar_by_clr_type<bool, JsonBoolReaderWriter>(true, "true");

    [Fact]
    public void Can_map_DateOnly()
        => Can_map_scalar_by_clr_type<DateOnly, JsonDateOnlyReaderWriter>(new DateOnly(2003, 12, 25), "\"2003-12-25\"");

    [Fact]
    public void Can_map_TimeOnly()
        => Can_map_scalar_by_clr_type<TimeOnly, CosmosJsonTimeOnlyReaderWriter>(
            new TimeOnly(20, 19, 12, 254), "\"20:19:12.254\"");

    [Fact]
    public void Can_map_DateTime()
        => Can_map_scalar_by_clr_type<DateTime, JsonDateTimeReaderWriter>(
            new DateTime(2003, 12, 25, 20, 19, 12, 254), "\"2003-12-25T20:19:12.2540000\"");

    [Fact]
    public void Can_map_DateTimeOffset()
        => Can_map_scalar_by_clr_type<DateTimeOffset, JsonDateTimeOffsetReaderWriter>(
            new DateTimeOffset(2003, 12, 25, 20, 19, 12, 254, new TimeSpan(4, 30, 0)), "\"2003-12-25T20:19:12.254+04:30\"",
            "DefaultDateTimeOffsetValueComparer");

    [Fact]
    public void Can_map_TimeSpan()
        => Can_map_scalar_by_clr_type<TimeSpan, CosmosJsonTimeSpanReaderWriter>(new TimeSpan(2, 3, 4, 5), "\"2.03:04:05\"");

    [Fact]
    public void Can_map_string()
        => Can_map_scalar_by_clr_type<string, JsonStringReaderWriter>("Hello", "\"Hello\"");

    [Fact]
    public void Can_map_nullable_sbyte()
        => Can_map_scalar_by_clr_type<sbyte?, JsonSByteReaderWriter>(1, "1");

    [Fact]
    public void Can_map_nullable_short()
        => Can_map_scalar_by_clr_type<short?, JsonInt16ReaderWriter>(1, "1");

    [Fact]
    public void Can_map_nullable_int()
        => Can_map_scalar_by_clr_type<int?, JsonInt32ReaderWriter>(1, "1");

    [Fact]
    public void Can_map_nullable_long()
        => Can_map_scalar_by_clr_type<long?, JsonInt64ReaderWriter>(1, "1");

    [Fact]
    public void Can_map_nullable_byte()
        => Can_map_scalar_by_clr_type<byte?, JsonByteReaderWriter>(1, "1");

    [Fact]
    public void Can_map_nullable_ushort()
        => Can_map_scalar_by_clr_type<ushort?, JsonUInt16ReaderWriter>(1, "1");

    [Fact]
    public void Can_map_nullable_uint()
        => Can_map_scalar_by_clr_type<uint?, JsonUInt32ReaderWriter>(1, "1");

    [Fact]
    public void Can_map_nullable_ulong()
        => Can_map_scalar_by_clr_type<ulong?, JsonUInt64ReaderWriter>(1, "1");

    [Fact]
    public void Can_map_nullable_char()
        => Can_map_scalar_by_clr_type<char?, JsonCharReaderWriter>('A', "\"A\"");

    [Fact]
    public void Can_map_nullable_decimal()
        => Can_map_scalar_by_clr_type<decimal?, CosmosJsonDecimalReaderWriter>(1.33m, "1.33");

    [Fact]
    public void Can_map_nullable_float()
        => Can_map_scalar_by_clr_type<float?, JsonFloatReaderWriter>(1.33f, "1.33", "DefaultFloatValueComparer");

    [Fact]
    public void Can_map_nullable_double()
        => Can_map_scalar_by_clr_type<double?, JsonDoubleReaderWriter>(1.33, "1.33", "DefaultDoubleValueComparer");

    [Fact]
    public void Can_map_nullable_bool()
        => Can_map_scalar_by_clr_type<bool?, JsonBoolReaderWriter>(true, "true");

    [Fact]
    public void Can_map_nullable_DateOnly()
        => Can_map_scalar_by_clr_type<DateOnly?, JsonDateOnlyReaderWriter>(new DateOnly(2003, 12, 25), "\"2003-12-25\"");

    [Fact]
    public void Can_map_nullable_TimeOnly()
        => Can_map_scalar_by_clr_type<TimeOnly?, CosmosJsonTimeOnlyReaderWriter>(
            new TimeOnly(20, 19, 12, 254), "\"20:19:12.254\"");

    [Fact]
    public void Can_map_nullable_DateTime()
        => Can_map_scalar_by_clr_type<DateTime?, JsonDateTimeReaderWriter>(
            new DateTime(2003, 12, 25, 20, 19, 12, 254), "\"2003-12-25T20:19:12.2540000\"");

    [Fact]
    public void Can_map_nullable_DateTimeOffset()
        => Can_map_scalar_by_clr_type<DateTimeOffset?, JsonDateTimeOffsetReaderWriter>(
            new DateTimeOffset(2003, 12, 25, 20, 19, 12, 254, new TimeSpan(4, 30, 0)), "\"2003-12-25T20:19:12.254+04:30\"",
            "DefaultDateTimeOffsetValueComparer");

    [Fact]
    public void Can_map_nullable_TimeSpan()
        => Can_map_scalar_by_clr_type<TimeSpan?, CosmosJsonTimeSpanReaderWriter>(new TimeSpan(2, 3, 4, 5), "\"2.03:04:05\"");

    [Fact]
    public void Can_map_nullable_string()
        => Can_map_scalar_by_clr_type<string?, JsonStringReaderWriter>("Hello", "\"Hello\"");

    [Fact]
    public void Can_roundtrip_dictionary_with_null_reference_collection_value()
    {
        var mapping = (CosmosTypeMapping)GetTypeMapping(typeof(Dictionary<string, string[]>));
        var readerWriter =
            Assert.IsType<CosmosTypeMappingSource.CosmosJsonStringKeyedDictionaryReferenceCollectionValueReaderWriter<string[], string>>(
                mapping.JsonValueReaderWriter);

        var value = new Dictionary<string, string[]> { { "1", ["1"] }, { "2", null! } };

        var json = Encoding.UTF8.GetString(
            readerWriter.ToJsonBytes(value, options: new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }).Span);
        var result = Assert.IsType<Dictionary<string, string[]>>(readerWriter.FromJsonString(json));

        Assert.Equal(["1"], result["1"]);
        Assert.Null(result["2"]);
    }

    private void Can_map_scalar_by_clr_type<T, TReader>(T value, string jsonValue, string? comparerType = null)
    {
        var unwrappedType = UnwrapNullableType(typeof(T));
        comparerType ??= $"DefaultValueComparer<{unwrappedType.ShortDisplayName()}>";
        var mapping = (CosmosTypeMapping)GetTypeMapping(typeof(T));

        Assert.Null(mapping.ElementTypeMapping);
        Assert.Same(unwrappedType, mapping.ClrType);
        //Assert.Null(mapping.Converter);
        Assert.Same(mapping.GetType(), mapping.Clone().GetType());
        Assert.Equal(comparerType, mapping.Comparer.GetType().ShortDisplayName());
        Assert.Equal(comparerType, mapping.KeyComparer.GetType().ShortDisplayName());
        //Assert.Equal(comparerType, mapping.ProviderValueComparer.GetType().ShortDisplayName());
        Assert.IsType<TReader>(mapping.JsonValueReaderWriter);
        Assert.Equal(
            jsonValue,
            Encoding.UTF8.GetString(
                mapping.JsonValueReaderWriter.ToJsonBytes(
                    value!, options: new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }).Span));

        var readerManager = new Utf8JsonReaderManager(new JsonReaderData(Encoding.UTF8.GetBytes(jsonValue), default), null);
        readerManager.MoveNext();
        Assert.Equal(value, (T)mapping.JsonValueReaderWriter.FromJson(ref readerManager));
    }

    [Fact]
    public void Can_map_byte_array()
    {
        var value = new byte[] { 1, 2, 3, 4, 5 };
        var mapping = (CosmosTypeMapping)GetTypeMapping(typeof(byte[]));

        Assert.Null(mapping.ElementTypeMapping);
        Assert.Same(typeof(byte[]), mapping.ClrType);
        Assert.IsType<BytesToStringConverter>(mapping.Converter);
        Assert.Same(mapping.GetType(), mapping.Clone().GetType());
        Assert.Equal("ValueComparer<byte[]>", mapping.Comparer.GetType().ShortDisplayName());
        Assert.Equal("ValueComparer<byte[]>", mapping.KeyComparer.GetType().ShortDisplayName());
        Assert.Equal("DefaultValueComparer<string>", mapping.ProviderValueComparer.GetType().ShortDisplayName());
        Assert.IsType<JsonConvertedValueReaderWriter<byte[], string>>(mapping.JsonValueReaderWriter);
        Assert.Equal(
            "\"AQIDBAU=\"",
            Encoding.UTF8.GetString(
                mapping.JsonValueReaderWriter.ToJsonBytes(
                    value!, options: new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }).Span));

        var readerManager = new Utf8JsonReaderManager(new JsonReaderData(Encoding.UTF8.GetBytes("\"AQIDBAU=\""), default), null);
        readerManager.MoveNext();
        Assert.Equal(value, ((JsonValueReaderWriter<byte[]>)mapping.JsonValueReaderWriter).FromJsonTyped(ref readerManager));
    }

    [Fact]
    public void Can_map_sbyte_array()
        => Can_map_collection_by_clr_type<sbyte[], sbyte, JsonCollectionOfStructsReaderWriter<sbyte[], sbyte>>(
            [1, -2, 3, -4, 5], "[1,-2,3,-4,5]", "ListOfValueTypesComparer<sbyte[], sbyte>", "ValueComparer<sbyte[]>",
            "ValueComparer<sbyte[]>");

    [Fact]
    public void Can_map_short_array()
        => Can_map_collection_by_clr_type<short[], short, JsonCollectionOfStructsReaderWriter<short[], short>>(
            [1, -2, 3, -4, 5], "[1,-2,3,-4,5]", "ListOfValueTypesComparer<short[], short>", "ValueComparer<short[]>",
            "ValueComparer<short[]>");

    [Fact]
    public void Can_map_int_array()
        => Can_map_collection_by_clr_type<int[], int, JsonCollectionOfStructsReaderWriter<int[], int>>(
            [1, -2, 3, -4, 5], "[1,-2,3,-4,5]", "ListOfValueTypesComparer<int[], int>", "ValueComparer<int[]>", "ValueComparer<int[]>");

    [Fact]
    public void Can_map_long_array()
        => Can_map_collection_by_clr_type<long[], long, JsonCollectionOfStructsReaderWriter<long[], long>>(
            [1, -2, 3, -4, 5], "[1,-2,3,-4,5]", "ListOfValueTypesComparer<long[], long>", "ValueComparer<long[]>", "ValueComparer<long[]>");

    [Fact]
    public void Can_map_ushort_array()
        => Can_map_collection_by_clr_type<ushort[], ushort, JsonCollectionOfStructsReaderWriter<ushort[], ushort>>(
            [1, 2, 3, 4, 5], "[1,2,3,4,5]", "ListOfValueTypesComparer<ushort[], ushort>", "ValueComparer<ushort[]>",
            "ValueComparer<ushort[]>");

    [Fact]
    public void Can_map_uint_array()
        => Can_map_collection_by_clr_type<uint[], uint, JsonCollectionOfStructsReaderWriter<uint[], uint>>(
            [1, 2, 3, 4, 5], "[1,2,3,4,5]", "ListOfValueTypesComparer<uint[], uint>", "ValueComparer<uint[]>", "ValueComparer<uint[]>");

    [Fact]
    public void Can_map_ulong_array()
        => Can_map_collection_by_clr_type<ulong[], ulong, JsonCollectionOfStructsReaderWriter<ulong[], ulong>>(
            [1, 2, 3, 4, 5], "[1,2,3,4,5]", "ListOfValueTypesComparer<ulong[], ulong>", "ValueComparer<ulong[]>", "ValueComparer<ulong[]>");

    [Fact]
    public void Can_map_sbyte_list()
        => Can_map_collection_by_clr_type<List<sbyte>, sbyte, JsonCollectionOfStructsReaderWriter<List<sbyte>, sbyte>>(
            [1, -2, 3, -4, 5], "[1,-2,3,-4,5]", "ListOfValueTypesComparer<List<sbyte>, sbyte>", "ValueComparer<List<sbyte>>",
            "ValueComparer<List<sbyte>>");

    [Fact]
    public void Can_map_short_list()
        => Can_map_collection_by_clr_type<List<short>, short, JsonCollectionOfStructsReaderWriter<List<short>, short>>(
            [1, -2, 3, -4, 5], "[1,-2,3,-4,5]", "ListOfValueTypesComparer<List<short>, short>", "ValueComparer<List<short>>",
            "ValueComparer<List<short>>");

    [Fact]
    public void Can_map_int_list()
        => Can_map_collection_by_clr_type<List<int>, int, JsonCollectionOfStructsReaderWriter<List<int>, int>>(
            [1, -2, 3, -4, 5], "[1,-2,3,-4,5]", "ListOfValueTypesComparer<List<int>, int>", "ValueComparer<List<int>>",
            "ValueComparer<List<int>>");

    [Fact]
    public void Can_map_long_list()
        => Can_map_collection_by_clr_type<List<long>, long, JsonCollectionOfStructsReaderWriter<List<long>, long>>(
            [1, -2, 3, -4, 5], "[1,-2,3,-4,5]", "ListOfValueTypesComparer<List<long>, long>", "ValueComparer<List<long>>",
            "ValueComparer<List<long>>");

    [Fact]
    public void Can_map_byte_list()
        => Can_map_collection_by_clr_type<List<byte>, byte, JsonCollectionOfStructsReaderWriter<List<byte>, byte>>(
            [1, 2, 3, 4, 5], "[1,2,3,4,5]", "ListOfValueTypesComparer<List<byte>, byte>", "ValueComparer<List<byte>>",
            "ValueComparer<List<byte>>");

    [Fact]
    public void Can_map_ushort_list()
        => Can_map_collection_by_clr_type<List<ushort>, ushort, JsonCollectionOfStructsReaderWriter<List<ushort>, ushort>>(
            [1, 2, 3, 4, 5], "[1,2,3,4,5]", "ListOfValueTypesComparer<List<ushort>, ushort>", "ValueComparer<List<ushort>>",
            "ValueComparer<List<ushort>>");

    [Fact]
    public void Can_map_uint_list()
        => Can_map_collection_by_clr_type<List<uint>, uint, JsonCollectionOfStructsReaderWriter<List<uint>, uint>>(
            [1, 2, 3, 4, 5], "[1,2,3,4,5]", "ListOfValueTypesComparer<List<uint>, uint>", "ValueComparer<List<uint>>",
            "ValueComparer<List<uint>>");

    [Fact]
    public void Can_map_ulong_list()
        => Can_map_collection_by_clr_type<List<ulong>, ulong, JsonCollectionOfStructsReaderWriter<List<ulong>, ulong>>(
            [1, 2, 3, 4, 5], "[1,2,3,4,5]", "ListOfValueTypesComparer<List<ulong>, ulong>", "ValueComparer<List<ulong>>",
            "ValueComparer<List<ulong>>");

    private void Can_map_collection_by_clr_type<TCollection, TElement, TReader>(
        TCollection value,
        string jsonValue,
        string comparerType,
        string keyComparerType,
        string providerComparerType)
        where TElement : struct
    {
        var unwrappedType = UnwrapNullableType(typeof(TCollection));
        var mapping = (CosmosTypeMapping)GetTypeMapping(typeof(TCollection));

        Assert.Same(typeof(TElement), mapping.ElementTypeMapping!.ClrType);
        Assert.Same(unwrappedType, mapping.ClrType);
        Assert.Null(mapping.Converter);
        Assert.Same(mapping.GetType(), mapping.Clone().GetType());
        Assert.Equal(comparerType, mapping.Comparer.GetType().ShortDisplayName());
        Assert.Equal(keyComparerType, mapping.KeyComparer.GetType().ShortDisplayName());
        Assert.Equal(providerComparerType, mapping.ProviderValueComparer.GetType().ShortDisplayName());
        Assert.IsType<TReader>(mapping.JsonValueReaderWriter);
        Assert.Equal(
            jsonValue,
            Encoding.UTF8.GetString(
                mapping.JsonValueReaderWriter.ToJsonBytes(
                    value!, options: new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }).Span));
        var readerManager = new Utf8JsonReaderManager(new JsonReaderData(Encoding.UTF8.GetBytes(jsonValue), default), null);
        readerManager.MoveNext();
        Assert.Equal(
            (IEnumerable<TElement>)value!,
            ((JsonCollectionOfStructsReaderWriter<TCollection, TElement>)mapping.JsonValueReaderWriter).FromJsonTyped(
                ref readerManager, null, null)!
            .ToList()!);
    }

    [Fact]
    public void Can_map_GUIDs()
    {
        var value = new Guid("39E5DEBB-8826-4996-B68D-F9C05E687A86");
        var mapping = (CosmosTypeMapping)GetTypeMapping(typeof(Guid));

        Assert.Null(mapping.ElementTypeMapping);
        Assert.Same(typeof(Guid), mapping.ClrType);
        Assert.IsType<GuidToStringConverter>(mapping.Converter);
        Assert.Same(mapping.GetType(), mapping.Clone().GetType());
        Assert.Equal("DefaultValueComparer<Guid>", mapping.Comparer.GetType().ShortDisplayName());
        Assert.Equal("DefaultValueComparer<Guid>", mapping.KeyComparer.GetType().ShortDisplayName());
        Assert.Equal("DefaultValueComparer<string>", mapping.ProviderValueComparer.GetType().ShortDisplayName());
        Assert.IsType<JsonConvertedValueReaderWriter<Guid, string>>(mapping.JsonValueReaderWriter);

        Assert.Equal(
            "\"39e5debb-8826-4996-b68d-f9c05e687a86\"",
            Encoding.UTF8.GetString(
                mapping.JsonValueReaderWriter.ToJsonBytes(
                    value!, options: new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }).Span));

        var readerManager = new Utf8JsonReaderManager(
            new JsonReaderData(Encoding.UTF8.GetBytes("\"39e5debb-8826-4996-b68d-f9c05e687a86\""), default), null);
        readerManager.MoveNext();
        Assert.Equal(value, ((JsonValueReaderWriter<Guid>)mapping.JsonValueReaderWriter).FromJsonTyped(ref readerManager));
    }

    [Fact]
    public void Does_not_map_Memory_types_without_converter()
    {
        Assert.Null(GetTypeMapping(typeof(Memory<float>)));
        Assert.Null(GetTypeMapping(typeof(Memory<float>?)));
    }

    private static Type UnwrapNullableType(Type type)
        => Nullable.GetUnderlyingType(type) ?? type;

    [Fact]
    public void Plugins_can_override_builtin_mappings()
    {
        var typeMappingSource = new CosmosTypeMappingSource(
            TestServiceFactory.Instance.Create<TypeMappingSourceDependencies>() with { Plugins = [new FakeTypeMappingSourcePlugin()] });

        Assert.Same(typeof(Random), typeMappingSource.FindMapping(typeof(int))!.ClrType);
    }

    private class FakeTypeMappingSourcePlugin : ITypeMappingSourcePlugin
    {
        public CoreTypeMapping FindMapping(in TypeMappingInfo mappingInfo)
            => new CosmosTypeMapping(typeof(Random));
    }

    protected ITypeMappingSource CreateTypeMappingSource(IModel model)
    {
        var typeMappingSource = new CosmosTypeMappingSource(
            TestServiceFactory.Instance.Create<TypeMappingSourceDependencies>());

        model.ModelDependencies = new RuntimeModelDependencies(typeMappingSource, null!, null!);

        return typeMappingSource;
    }

    protected ModelBuilder CreateModelBuilder()
        => CosmosTestHelpers.Instance.CreateConventionBuilder();

    protected IMutableEntityType CreateEntityType<TEntity>()
    {
        var builder = CreateModelBuilder();

        builder.Entity<MyType>().Property(e => e.Id);

        return builder.Model.FindEntityType(typeof(TEntity))!;
    }

    protected IModel CreateModel()
        => CreateEntityType<MyType>().Model.FinalizeModel();

    protected CoreTypeMapping GetTypeMapping(Type propertyType, bool? nullable = null)
    {
        var modelBuilder = CreateModelBuilder();
        var entityType = modelBuilder.Entity<MyType>();
        entityType.Property(e => e.Id);
        var property = entityType.Property(propertyType, "MyProp").Metadata;

        if (nullable.HasValue)
        {
            property.IsNullable = nullable.Value;
        }

        var model = modelBuilder.Model.FinalizeModel();

        return CreateTypeMappingSource(model).FindMapping(model.FindEntityType(typeof(MyType))!.FindProperty(property.Name)!)!;
    }

    private class MyType
    {
        public Guid Id { get; set; }
    }
}
