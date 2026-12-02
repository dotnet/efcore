// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Text.Json;
using Microsoft.EntityFrameworkCore.Cosmos.Metadata.Internal;
using Microsoft.EntityFrameworkCore.Storage.Json;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Microsoft.EntityFrameworkCore.Cosmos.Storage.Internal;

public class CosmosTypeMappingSourceTest
{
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
        using var context = new DbContext(new DbContextOptions<DbContext>());
        var converter = new ValueConverter<string, string>(
            (v, c) => v + (c == null ? "-" : "A"),
            (v, c) => v + (c == null ? "-" : "B"));
        var mapping = (CosmosTypeMapping)GetTypeMapping(typeof(string)).WithComposedConverter(converter);
        Assert.Equal("\"xA\"", mapping.CreateParameter("p", "x", context).ToJsonString());
        Assert.Equal("\"xA\"", mapping.GenerateSqlLiteral("x", context));
        Assert.Equal("\"x-\"", mapping.CreateParameter("p", "x", null).ToJsonString());

        var collectionMapping = new CosmosTypeMapping(
            typeof(List<string>),
            elementMapping: mapping,
            jsonValueReaderWriter: new JsonCollectionOfReferencesReaderWriter<List<string>, string>(mapping.JsonValueReaderWriter!));
        Assert.Equal("""["xA"]""", collectionMapping.CreateParameter("p", new List<string> { "x" }, context).ToJsonString());
        Assert.Equal("""["xA"]""", collectionMapping.GenerateSqlLiteral(new List<string> { "x" }, context));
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
        using var context = new DbContext(new DbContextOptions<DbContext>());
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

        var json = readerWriter.ToJsonString(value, null);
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
        Assert.Equal(jsonValue, mapping.JsonValueReaderWriter.ToJsonString(value!, null));

        var readerManager = new Utf8JsonReaderManager(new JsonReaderData(Encoding.UTF8.GetBytes(jsonValue)), null);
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
        Assert.Equal("\"AQIDBAU=\"", mapping.JsonValueReaderWriter.ToJsonString(value!, null));

        var readerManager = new Utf8JsonReaderManager(new JsonReaderData(Encoding.UTF8.GetBytes("\"AQIDBAU=\"")), null);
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
        Assert.Equal(jsonValue, mapping.JsonValueReaderWriter.ToJsonString(value!, null));
        var readerManager = new Utf8JsonReaderManager(new JsonReaderData(Encoding.UTF8.GetBytes(jsonValue)), null);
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

        Assert.Equal("\"39e5debb-8826-4996-b68d-f9c05e687a86\"", mapping.JsonValueReaderWriter.ToJsonString(value!, null));

        var readerManager = new Utf8JsonReaderManager(
            new JsonReaderData(Encoding.UTF8.GetBytes("\"39e5debb-8826-4996-b68d-f9c05e687a86\"")), null);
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
