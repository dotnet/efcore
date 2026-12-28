// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Data;
using System.Linq.Expressions;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Sqlite.Storage.Internal;
using Microsoft.EntityFrameworkCore.Storage.Json;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Microsoft.EntityFrameworkCore.Storage;

public class SqliteTypeMappingTest : RelationalTypeMappingTest
{
    [Theory, InlineData(false), InlineData(true)]
    public void JSON_facet_selects_structural_mapping_without_model_defaults(bool useModel)
    {
        var model = SqliteTestHelpers.Instance.CreateConventionBuilder(
            configureConventions: c => c.DefaultTypeMapping<string>().HasColumnType("custom_json"))
            .FinalizeModel();
        var source = CreateTypeMapper();
        var mapping = Assert.IsType<SqliteStructuralJsonTypeMapping>(
            useModel
                ? source.FindMapping(typeof(string), model, null, null, json: true)
                : source.FindMapping(typeof(string), storeTypeName: null, json: true));

        Assert.Equal(typeof(string), mapping.ClrType);
        Assert.True(mapping.IsJson);
        Assert.Null(mapping.JsonValueReaderWriter);
        Assert.Equal("TEXT", mapping.StoreType);
        using var command = new SqliteCommand();
        const string json = """{"value":"a'b"}""";
        Assert.Equal(json, mapping.CreateParameter(command, "p", json).Value);
        Assert.Equal("""'{"value":"a''b"}'""", mapping.GenerateSqlLiteral(json));
        Assert.IsType<SqliteStringTypeMapping>(
            useModel
                ? source.FindMapping(typeof(string), model, null, "TEXT")
                : source.FindMapping(typeof(string), "TEXT"));
    }

    [Fact]
    public void Legacy_JSON_placeholder_lookup_remains_supported()
    {
#pragma warning disable CS0618 // Verify compatibility with existing provider code.
        var mapping = CreateTypeMapper().FindMapping(typeof(JsonTypePlaceholder));
#pragma warning restore CS0618
        Assert.True(Assert.IsType<SqliteStructuralJsonTypeMapping>(mapping).IsJson);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Explicit_JSON_facet_is_applied_and_cached(bool json)
    {
        var model = SqliteTestHelpers.Instance.CreateConventionBuilder(
            configureConventions: c => c.DefaultTypeMapping<DateTime>().HasJsonValueReaderWriter<LegacyDateTimeJsonReaderWriter>())
            .FinalizeModel();
        var source = CreateTypeMapper();
        var mapping = Assert.IsType<SqliteDateTimeTypeMapping>(
            source.FindMapping(typeof(DateTime), model, null, "custom_datetime", json: json));
        var otherMapping = Assert.IsType<SqliteDateTimeTypeMapping>(
            source.FindMapping(typeof(DateTime), model, null, "custom_datetime", json: !json));
        var value = new DateTime(2026, 1, 1, 0, 0, 0, 123, DateTimeKind.Utc);
        const string formatted = "2026-01-01T00:00:00.123Z";
        using var command = new SqliteCommand();

        Assert.Equal(json, mapping.IsJson);
        Assert.Equal(!json, otherMapping.IsJson);
        Assert.Equal("custom_datetime", mapping.StoreType);
        Assert.Same(LegacyDateTimeJsonReaderWriter.Instance, mapping.JsonValueReaderWriter);
        Assert.Equal(json ? formatted : (object)value, mapping.CreateParameter(command, "p", value).Value);
        Assert.Equal(json ? (object)value : formatted, otherMapping.CreateParameter(command, "p", value).Value);
        Assert.Same(mapping, source.FindMapping(typeof(DateTime), model, null, "custom_datetime", json: json));
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Quoted_JSON_string_value_preserves_native_mapping(bool converted)
    {
        var model = SqliteTestHelpers.Instance.CreateConventionBuilder(
            configureConventions: c =>
            {
                if (converted)
                {
                    c.DefaultTypeMapping<string>().HasConversion<StringToNumberConverter<int>>();
                }
            }).FinalizeModel();
        var source = Assert.IsAssignableFrom<RelationalTypeMappingSource>(CreateTypeMapper());
        var nativeMapping = source.FindMapping(typeof(string), model)!;
        var mapping = AsJson(nativeMapping);
        var cachedMapping = source.FindMapping(mapping, model)!;
        var resolved = ResolveQuotedMapping(mapping, model, source);
        using var command = new SqliteCommand();

        Assert.Equal(mapping.GetType(), resolved.GetType());
        Assert.True(resolved.IsJson);
        Assert.True(cachedMapping.IsJson);
        Assert.False(nativeMapping.IsJson);
        Assert.NotSame(nativeMapping, cachedMapping);
        Assert.Equal(converted ? "43" : "\"43\"", cachedMapping.JsonValueReaderWriter!.ToJsonString("43", context: null));
        Assert.Same(mapping.Converter, resolved.Converter);
        Assert.Same(mapping.Converter, cachedMapping.Converter);
        Assert.Equal(converted ? (object)43L : "43", resolved.CreateParameter(command, "p", "43").Value);
        Assert.Equal(converted ? "43" : "'43'", resolved.GenerateSqlLiteral("43"));
        Assert.Equal(converted ? (object)43L : "43", cachedMapping.CreateParameter(command, "p", "43").Value);
        Assert.Same(cachedMapping, source.FindMapping(resolved, model));
        Assert.Same(nativeMapping, source.FindMapping(typeof(string), model));
        Assert.IsType<SqliteStructuralJsonTypeMapping>(source.FindMapping(typeof(string), model, null, "TEXT", json: true));
    }

    [Fact]
    public void Cached_JSON_string_mapping_applies_same_type_converter_once()
    {
        var model = SqliteTestHelpers.Instance.CreateConventionBuilder(
            configureConventions: c => c.DefaultTypeMapping<string>().HasConversion<PrefixingStringConverter>()).FinalizeModel();
        var source = Assert.IsAssignableFrom<RelationalTypeMappingSource>(CreateTypeMapper());
        var original = AsJson(source.FindMapping(typeof(string), model)!);
        var cached = source.FindMapping(original, model)!;
        using var command = new SqliteCommand();

        Assert.Same(original.Converter, cached.Converter);
        Assert.Equal("\"prefix:value\"", cached.JsonValueReaderWriter!.ToJsonString("value", context: null));
        Assert.Equal("value", cached.JsonValueReaderWriter.FromJsonString("\"prefix:value\""));
        Assert.Equal("prefix:value", cached.CreateParameter(command, "p", "value").Value);
        Assert.Equal("'prefix:value'", cached.GenerateSqlLiteral("value"));
        Assert.Same(cached, source.FindMapping(ResolveQuotedMapping(original, model, source), model));
    }

    public sealed class PrefixingStringConverter()
        : ValueConverter<string, string>(value => "prefix:" + value, value => value.Substring(7));

    [Fact]
    public void JSON_facet_on_converted_value_does_not_select_document_mapping()
    {
        var model = SqliteTestHelpers.Instance.CreateConventionBuilder(
            configureConventions: c => c.DefaultTypeMapping<int>().HasConversion<NumberToStringConverter<int>>()).FinalizeModel();
        var mapping = Assert.IsType<SqliteStringTypeMapping>(
            CreateTypeMapper().FindMapping(typeof(int), model, null, "TEXT", json: true));
        using var command = new SqliteCommand();

        Assert.True(mapping.IsJson);
        Assert.Equal(typeof(int), mapping.ClrType);
        Assert.Equal("43", mapping.CreateParameter(command, "p", 43).Value);
        Assert.Equal("'43'", mapping.GenerateSqlLiteral(43));
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Quoted_JSON_scalar_mapping_preserves_model_reader_and_native_source(bool collection)
    {
        var model = SqliteTestHelpers.Instance.CreateConventionBuilder(
            configureConventions: c => c.DefaultTypeMapping<DateTime>().HasJsonValueReaderWriter<LegacyDateTimeJsonReaderWriter>())
            .FinalizeModel();
        var source = Assert.IsAssignableFrom<RelationalTypeMappingSource>(CreateTypeMapper());
        var sourceMapping = source.FindMapping(typeof(DateTime), model)!;
        var scalarMapping = AsJson(sourceMapping);
        var mapping = collection ? source.FindMapping(typeof(IEnumerable<DateTime>), model, scalarMapping)! : scalarMapping;
        var resolved = ResolveQuotedMapping(mapping, model, source);
        var resolvedScalar = Assert.IsType<SqliteDateTimeTypeMapping>(collection ? resolved.ElementTypeMapping : resolved);
        var value = new DateTime(2026, 1, 1, 0, 0, 0, 123, DateTimeKind.Utc);

        Assert.Equal(sourceMapping.GetDataReaderMethod(), resolvedScalar.GetDataReaderMethod());
        Assert.Same(LegacyDateTimeJsonReaderWriter.Instance, resolvedScalar.JsonValueReaderWriter);
        Assert.Same(source.FindMapping(resolvedScalar, model), source.FindMapping(resolvedScalar, model));
        using var command = new SqliteCommand();
        Assert.Equal("2026-01-01T00:00:00.123Z", resolvedScalar.CreateParameter(command, "p", value).Value);
        Assert.Equal("'2026-01-01T00:00:00.123Z'", resolvedScalar.GenerateSqlLiteral(value));
    }

    [Fact]
    public void Quoted_JSON_scalar_mapping_preserves_model_converter()
    {
        var model = SqliteTestHelpers.Instance.CreateConventionBuilder(
            configureConventions: c => c.DefaultTypeMapping<long>().HasConversion<NumberToBytesConverter<long>>()).FinalizeModel();
        var source = Assert.IsAssignableFrom<RelationalTypeMappingSource>(CreateTypeMapper());
        var sourceMapping = source.FindMapping(typeof(long), model)!;
        var original = AsJson(sourceMapping);
        var resolved = Assert.IsType<SqliteByteArrayTypeMapping>(ResolveQuotedMapping(original, model, source));

        Assert.Equal(sourceMapping.GetDataReaderMethod(), resolved.GetDataReaderMethod());
        Assert.Same(original.Converter, resolved.Converter);
        using var command = new SqliteCommand();
        Assert.Equal(new NumberToBytesConverter<long>().ConvertToProvider(42L, null), resolved.CreateParameter(command, "p", 42L).Value);
        Assert.Equal("X'000000000000002A'", resolved.GenerateSqlLiteral(42L));
    }

    [Fact]
    public void Quoted_native_collection_preserves_converter_and_provider_reader()
    {
        var model = SqliteTestHelpers.Instance.CreateConventionBuilder(
            configureConventions: c => c.DefaultTypeMapping<long>()
                .HasConversion<TicksToDateTimeConverter>()
                .HasJsonValueReaderWriter<LegacyDateTimeJsonReaderWriter>()).FinalizeModel();
        var source = Assert.IsAssignableFrom<RelationalTypeMappingSource>(CreateTypeMapper());
        var nativeReaderWriter = source.FindMapping(typeof(DateTime))!.JsonValueReaderWriter!;
#pragma warning disable EF1001 // Internal EF Core API usage.
        var elementMapping = (RelationalTypeMapping)source.FindMapping(typeof(long), model)!.WithJsonValueReaderWriter(nativeReaderWriter);
#pragma warning restore EF1001
        var mapping = source.FindMapping(typeof(IEnumerable<long>), model, elementMapping)!;
        var resolved = ResolveQuotedMapping(mapping, model, source);
        var resolvedElement = Assert.IsType<SqliteDateTimeTypeMapping>(resolved.ElementTypeMapping);
        var ticks = new DateTime(2026, 1, 1, 0, 0, 0, 123, DateTimeKind.Utc).Ticks;

        Assert.Same(elementMapping.Converter, resolvedElement.Converter);
        Assert.Equal("""["2026-01-01 00:00:00.123"]""", resolved.Converter!.ConvertToProvider(new[] { ticks }, null));
    }

    public sealed class TicksToDateTimeConverter()
        : ValueConverter<long, DateTime>(ticks => new DateTime(ticks, DateTimeKind.Utc), date => date.Ticks);

    [Fact]
    public void Quotation_rejects_JSON_scalar_reader_not_configured_on_model()
    {
        var model = SqliteTestHelpers.Instance.CreateConventionBuilder().FinalizeModel();
        var source = Assert.IsAssignableFrom<RelationalTypeMappingSource>(CreateTypeMapper());
        var mapping = AsJson(
            (RelationalTypeMapping)source.FindMapping(typeof(DateTime))!.WithComposedConverter(
                converter: null, jsonValueReaderWriter: LegacyDateTimeJsonReaderWriter.Instance));

#pragma warning disable EF9100 // Precompiled query is experimental.
        Assert.Equal(
            RelationalStrings.NonDefaultTypeMappingInPrecompiledQuery(mapping.GetType().ShortDisplayName()),
            Assert.Throws<NotSupportedException>(
                () => RelationalExpressionQuotingUtilities.QuoteTypeMapping(mapping, model, source)).Message);
#pragma warning restore EF9100
    }

    [Fact]
    public void Quoted_collection_resolves_differing_default_element_mapping()
    {
        var model = SqliteTestHelpers.Instance.CreateConventionBuilder().FinalizeModel();
        var source = Assert.IsAssignableFrom<RelationalTypeMappingSource>(CreateTypeMapper());
        var elementMapping = source.FindMapping(typeof(string), model, null, "custom_text")!;
        var mapping = source.FindMapping(typeof(IEnumerable<string>), model, elementMapping, "TEXT")!;
        var resolved = ResolveQuotedMapping(mapping, model, source);

        var resolvedElement = Assert.IsType<SqliteStringTypeMapping>(resolved.ElementTypeMapping);
        Assert.Equal("custom_text", resolvedElement.StoreType);
        Assert.Equal("[\"a\",\"b\"]", resolved.Converter!.ConvertToProvider(new[] { "a", "b" }, null));
    }

    [Fact]
    public void Quoted_collection_reuses_matching_default_element_mapping()
    {
        var model = SqliteTestHelpers.Instance.CreateConventionBuilder().FinalizeModel();
        var source = Assert.IsAssignableFrom<RelationalTypeMappingSource>(CreateTypeMapper());
        var mapping = source.FindMapping(typeof(IEnumerable<int>), model)!;
#pragma warning disable EF9100 // Precompiled query is experimental.
        var quote = Assert.IsAssignableFrom<MethodCallExpression>(
            RelationalExpressionQuotingUtilities.QuoteTypeMapping(mapping, model, source));
#pragma warning restore EF9100
        Assert.Null(Assert.IsAssignableFrom<ConstantExpression>(quote.Arguments[2]).Value);
        Assert.Same(mapping.ElementTypeMapping, ResolveQuotedMapping(mapping, model, source).ElementTypeMapping);
    }

    [Theory, InlineData(false, false), InlineData(false, true), InlineData(true, false), InlineData(true, true)]
    public void Quotation_rejects_non_default_mapping_types(bool collection, bool converted)
    {
        var model = SqliteTestHelpers.Instance.CreateConventionBuilder().FinalizeModel();
        var source = Assert.IsAssignableFrom<RelationalTypeMappingSource>(CreateTypeMapper());
        var elementMapping = source.FindMapping(typeof(int))!;
        elementMapping = converted
            ? (RelationalTypeMapping)elementMapping.WithComposedConverter(new ValueConverter<int, int>(v => v * 10, v => v / 10))
            : new NonDefaultIntTypeMapping();
        var mapping = collection
            ? source.FindMapping(typeof(IEnumerable<int>), model, elementMapping)!
            : elementMapping;

#pragma warning disable EF9100 // Precompiled query is experimental.
        Assert.Equal(
            RelationalStrings.NonDefaultTypeMappingInPrecompiledQuery(elementMapping.GetType().ShortDisplayName()),
            Assert.Throws<NotSupportedException>(
                () => RelationalExpressionQuotingUtilities.QuoteTypeMapping(mapping, model, source)).Message);
#pragma warning restore EF9100
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Quotation_rejects_differing_converter_expressions_of_the_same_type(bool collection)
    {
        var model = SqliteTestHelpers.Instance.CreateConventionBuilder(
            configureConventions: c => c.DefaultTypeMapping<int>().HasConversion<ScalingConverter>()).FinalizeModel();
        var source = Assert.IsAssignableFrom<RelationalTypeMappingSource>(CreateTypeMapper());
        var elementMapping = (RelationalTypeMapping)source.FindMapping(typeof(int))!
            .WithComposedConverter(new ScalingConverter(100));
        var mapping = collection ? source.FindMapping(typeof(IEnumerable<int>), model, elementMapping)! : elementMapping;

        Assert.Equal(4300, elementMapping.Converter!.ConvertToProvider(43, null));
#pragma warning disable EF9100 // Precompiled query is experimental.
        Assert.Equal(
            RelationalStrings.NonDefaultTypeMappingInPrecompiledQuery(elementMapping.GetType().ShortDisplayName()),
            Assert.Throws<NotSupportedException>(
                () => RelationalExpressionQuotingUtilities.QuoteTypeMapping(mapping, model, source)).Message);
#pragma warning restore EF9100
    }

    public sealed class ScalingConverter : ValueConverter<int, int>
    {
        public ScalingConverter()
            : this(10)
        {
        }

        public ScalingConverter(int factor)
            : base(v => v * factor, v => v / factor)
        {
        }
    }

    private sealed class NonDefaultIntTypeMapping() : IntTypeMapping("INTEGER");

    private static RelationalTypeMapping AsJson(RelationalTypeMapping mapping)
        => mapping.WithTypeMappingInfo(new RelationalTypeMappingInfo(json: true));

    private static RelationalTypeMapping ResolveQuotedMapping(
        RelationalTypeMapping mapping,
        IModel model,
        RelationalTypeMappingSource source)
    {
#pragma warning disable EF9100 // Precompiled query is experimental.
        var quote = Assert.IsAssignableFrom<MethodCallExpression>(
            RelationalExpressionQuotingUtilities.QuoteTypeMapping(mapping, model, source));
#pragma warning restore EF9100
        var lookup = quote.Object as MethodCallExpression ?? quote;
        var relationalModel = (ParameterExpression)Assert.IsAssignableFrom<MemberExpression>(lookup.Arguments[1]).Expression!;
        return Expression.Lambda<Func<RelationalTypeMappingSource, RelationalModel, RelationalTypeMapping>>(
            quote, (ParameterExpression)lookup.Object!, relationalModel).Compile(preferInterpretation: true)(source, new RelationalModel(model));
    }

    [Fact]
    public void Quoted_mapping_uses_model_reader_writer_configuration()
    {
        var builder = SqliteTestHelpers.Instance.CreateConventionBuilder(
            configureConventions: c => c.DefaultTypeMapping<DateTime>().HasJsonValueReaderWriter<LegacyDateTimeJsonReaderWriter>());
        var model = builder.FinalizeModel();
        var source = Assert.IsAssignableFrom<RelationalTypeMappingSource>(CreateTypeMapper());
        var mapping = source.FindMapping(typeof(DateTime), model)!;
#pragma warning disable EF9100 // Precompiled query is experimental.
        var quote = Assert.IsAssignableFrom<MethodCallExpression>(
            RelationalExpressionQuotingUtilities.QuoteTypeMapping(mapping, model, source));
#pragma warning restore EF9100
        var relationalModel = (ParameterExpression)Assert.IsAssignableFrom<MemberExpression>(quote.Arguments[1]).Expression!;
        var resolve = Expression.Lambda<Func<RelationalTypeMappingSource, RelationalModel, RelationalTypeMapping>>(
            quote, (ParameterExpression)quote.Object!, relationalModel).Compile(preferInterpretation: true);
        var resolved = resolve(source, new RelationalModel(model));

        Assert.Equal(mapping.StoreType, resolved.StoreType);
        Assert.Same(LegacyDateTimeJsonReaderWriter.Instance, resolved.JsonValueReaderWriter);
        Assert.Equal(
            "\"2026-01-01T00:00:00.123Z\"",
            resolved.JsonValueReaderWriter!.ToJsonString(new DateTime(2026, 1, 1, 0, 0, 0, 123, DateTimeKind.Utc), context: null));
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Configured_reader_preserves_nullable_provider_conversion(bool typeMappingDefault)
    {
        var builder = SqliteTestHelpers.Instance.CreateConventionBuilder(
            configureConventions: c =>
            {
                if (typeMappingDefault)
                {
                    c.DefaultTypeMapping<int>().HasJsonValueReaderWriter<JsonInt32ReaderWriter>();
                }
            });
        var property = builder.Entity<JsonConvertedNumberContainer>().OwnsOne(e => e.Data).ToJson().Property(e => e.Value)
            .HasConversion(new ValueConverter<int?, int?>(v => v * 10, v => v / 10));
        if (!typeMappingDefault)
        {
            property.HasJsonValueReaderWriter<JsonInt32ReaderWriter>();
        }

        var model = builder.FinalizeModel();
        var mapping = model.FindEntityType(typeof(JsonConvertedNumberContainer))!.FindNavigation("Data")!.TargetEntityType.FindProperty("Value")!
            .GetTypeMapping();

        Assert.Equal("430", mapping.JsonValueReaderWriter!.ToJsonString(43, context: null));
        Assert.Equal(43, mapping.JsonValueReaderWriter.FromJsonString("430"));
    }

    private class JsonConvertedNumber
    {
        public int? Value { get; set; }
    }

    private class JsonConvertedNumberContainer
    {
        public int Id { get; set; }
        public JsonConvertedNumber Data { get; set; } = null!;
    }

    private class YouNoTinyContext(SqliteConnection connection) : DbContext
    {
        private readonly SqliteConnection _connection = connection;

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder.UseSqlite(_connection);

        // ReSharper disable once UnusedAutoPropertyAccessor.Local
        // ReSharper disable once AutoPropertyCanBeMadeGetOnly.Local
        public DbSet<NoTiny> NoTinnies { get; set; } = null!;
    }

    private enum TinyState : byte
    {
        One,
        Two,
        Three
    }

    private class NoTiny
    {
        [Key]
        public int Id { get; set; }

        [Required, Column(TypeName = "tinyint")]
        public TinyState TinyState { get; set; }
    }

    [Fact]
    public void SQLite_type_mapping_works_even_when_using_non_SQLite_store_type()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();

        using (var context = new YouNoTinyContext(connection))
        {
            context.Database.EnsureCreated();

            context.Add(
                new NoTiny { TinyState = TinyState.Two });
            context.SaveChanges();
        }

        using (var context = new YouNoTinyContext(connection))
        {
            var tiny = context.NoTinnies.Single();
            Assert.Equal(TinyState.Two, tiny.TinyState);
        }

        connection.Close();
    }

    protected override DbCommand CreateTestCommand()
        => new SqliteCommand();

    [Theory, InlineData(typeof(SqliteDateTimeOffsetTypeMapping), typeof(DateTimeOffset)),
     InlineData(typeof(SqliteDateTimeTypeMapping), typeof(DateTime)), InlineData(typeof(SqliteDecimalTypeMapping), typeof(decimal)),
     InlineData(typeof(SqliteDoubleTypeMapping), typeof(double)), InlineData(typeof(SqliteFloatTypeMapping), typeof(float)),
     InlineData(typeof(SqliteGuidTypeMapping), typeof(Guid)), InlineData(typeof(SqliteHalfTypeMapping), typeof(Half)),
     InlineData(typeof(SqliteULongTypeMapping), typeof(ulong))]
    public override void Create_and_clone_with_converter(Type mappingType, Type type)
        => base.Create_and_clone_with_converter(mappingType, type);

    [Theory, InlineData("TEXT", typeof(string)), InlineData("Integer", typeof(long)), InlineData("Blob", typeof(byte[])),
     InlineData("numeric", typeof(byte[])), InlineData("real", typeof(double)), InlineData("doub", typeof(double)),
     InlineData("int", typeof(long)), InlineData("SMALLINT", typeof(long)), InlineData("UNSIGNED BIG INT", typeof(long)),
     InlineData("VARCHAR(255)", typeof(string)), InlineData("nchar(55)", typeof(string)), InlineData("datetime", typeof(byte[])),
     InlineData("decimal(10,4)", typeof(byte[])), InlineData("boolean", typeof(byte[])), InlineData("unknown_type", typeof(byte[])),
     InlineData("", typeof(byte[]))]
    public void It_maps_strings_to_not_null_types(string typeName, Type type)
        => Assert.Equal(type, CreateTypeMapper().FindMapping(typeName)?.ClrType);

    private static IRelationalTypeMappingSource CreateTypeMapper()
        => TestServiceFactory.Instance.Create<SqliteTypeMappingSource>();

    public static RelationalTypeMapping GetMapping(Type type)
        => Assert.IsAssignableFrom<RelationalTypeMapping>(CreateTypeMapper().FindMapping(type));

    public override void DateTimeOffset_literal_generated_correctly()
        => Test_GenerateSqlLiteral_helper(
            GetMapping(typeof(DateTimeOffset)),
            new DateTimeOffset(2015, 3, 12, 13, 36, 37, 371, new TimeSpan(-7, 0, 0)),
            "'2015-03-12 13:36:37.371-07:00'");

    public override void DateTime_literal_generated_correctly()
        => Test_GenerateSqlLiteral_helper(
            GetMapping(typeof(DateTime)),
            new DateTime(2015, 3, 12, 13, 36, 37, 371, DateTimeKind.Utc),
            "'2015-03-12 13:36:37.371'");

    [Theory]
    [InlineData(typeof(byte), 43, "43")]
    [InlineData(typeof(byte), 256, "256")]
    [InlineData(typeof(byte), -1, "-1")]
    [InlineData(typeof(sbyte), -43, "-43")]
    [InlineData(typeof(sbyte), 128, "128")]
    [InlineData(typeof(short), 32768, "32768")]
    [InlineData(typeof(ushort), -1, "-1")]
    [InlineData(typeof(char), 99, "'c'")]
    public void JSON_scalar_literals_normalize_promoted_values(Type type, int value, string expected)
    {
        var mapping = AsJson(GetMapping(type));
        Assert.Equal(expected, mapping.GenerateSqlLiteral(value));
        using var command = new SqliteCommand();
        var parameter = mapping.CreateParameter(command, "p", value);
        if (type == typeof(char))
        {
            Assert.Equal("c", parameter.Value);
        }
        else
        {
            Assert.Equal(value, Convert.ToInt32(parameter.Value));
        }
    }

    [Theory, InlineData(null), InlineData("custom_blob")]
    public void JSON_byte_array_mapping_preserves_native_materialization_and_parameters(string? storeType)
    {
        var modelBuilder = SqliteTestHelpers.Instance.CreateConventionBuilder();
        modelBuilder.Entity("Owner").Property<int>("Id");
        modelBuilder.Entity("Owner").OwnsOne(
            "JsonData", "Data", owned =>
            {
                owned.ToJson();
                var property = owned.Property<byte[]>("Value");
                if (storeType != null)
                {
                    property.HasColumnType(storeType);
                }
            });
        var model = modelBuilder.FinalizeModel();
        var property = model.FindEntityType("Owner")!.FindNavigation("Data")!.TargetEntityType.FindProperty("Value")!;
        var mapping = Assert.IsType<SqliteByteArrayTypeMapping>(CreateTypeMapper().FindMapping(property));
        if (storeType != null)
        {
            Assert.Equal(storeType, mapping.StoreType);
        }

        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using var command = connection.CreateCommand();
        byte[] value = [1, 2, 255];
        var parameter = Assert.IsType<SqliteParameter>(mapping.CreateParameter(command, "p", value));
        Assert.Equal(SqliteType.Blob, parameter.SqliteType);
        Assert.Equal(value, parameter.Value);
        Assert.Equal("X'0102FF'", mapping.GenerateSqlLiteral(value));
        Assert.Equal(DBNull.Value, mapping.CreateParameter(command, "p", null, nullable: true).Value);

        command.CommandText = "SELECT typeof(@p), @p";
        command.Parameters.Add(parameter);
        using (var reader = command.ExecuteReader())
        {
            Assert.True(reader.Read());
            Assert.Equal("blob", reader.GetString(0));
            Assert.Equal(value, reader.GetFieldValue<byte[]>(1));
        }

        var nativeParameter = Assert.IsType<SqliteParameter>(SqliteByteArrayTypeMapping.Default.CreateParameter(command, "p", value));
        Assert.Equal(SqliteType.Blob, nativeParameter.SqliteType);
        Assert.Equal(value, nativeParameter.Value);

        var clone = Assert.IsType<SqliteByteArrayTypeMapping>(
            mapping.Clone(new RelationalTypeMappingInfo(storeTypeName: "another_blob", size: 32)));
        Assert.Equal("another_blob", clone.StoreType);
        Assert.Equal(32, clone.Size);
        Assert.Equal(SqliteType.Blob, Assert.IsType<SqliteParameter>(clone.CreateParameter(command, "p", value)).SqliteType);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void JSON_byte_array_mapping_preserves_converter_and_reader_writer(bool composeAfterJsonBinding)
    {
        var converter = new NumberToBytesConverter<long>();
        var nativeMapping = (SqliteByteArrayTypeMapping)SqliteByteArrayTypeMapping.Default.WithComposedConverter(converter);
        var mapping = composeAfterJsonBinding
            ? (RelationalTypeMapping)AsJson(SqliteByteArrayTypeMapping.Default).WithComposedConverter(converter)
            : AsJson(nativeMapping);

        Assert.Same(nativeMapping.Converter, mapping.Converter);

        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using var command = connection.CreateCommand();
        var parameter = Assert.IsType<SqliteParameter>(mapping.CreateParameter(command, "p", 42L));
        Assert.Equal(SqliteType.Blob, parameter.SqliteType);
        Assert.Equal((byte[])converter.ConvertToProvider(42L, null)!, parameter.Value);
        Assert.Equal("X'000000000000002A'", mapping.GenerateSqlLiteral(42L));
        Assert.Equal("\"000000000000002A\"", mapping.JsonValueReaderWriter!.ToJsonString(42L, context: null));
        Assert.Equal(42L, mapping.JsonValueReaderWriter.FromJsonString("\"000000000000002A\""));
        command.Parameters.Add(parameter);
        command.CommandText = "SELECT unhex('000000000000002A') = @p";
        Assert.Equal(1L, command.ExecuteScalar());
    }

    [Theory, InlineData(DateTimeKind.Utc), InlineData(DateTimeKind.Unspecified)]
    public void JSON_DateTime_mapping_formats_literals_and_parameters(DateTimeKind kind)
    {
        var mapping = (SqliteDateTimeTypeMapping)SqliteDateTimeTypeMapping.Default.WithComposedConverter(
            converter: null, jsonValueReaderWriter: LegacyDateTimeJsonReaderWriter.Instance);
        var jsonMapping = GetJsonDateTimeMapping(customReaderWriter: true);
        var value = new DateTime(2026, 1, 1, 0, 0, 0, 123, kind);
        var expected = "2026-01-01T00:00:00.123" + (kind == DateTimeKind.Utc ? "Z" : "");

        using var command = new SqliteCommand();
        Assert.Equal(expected, jsonMapping.CreateParameter(command, "p", value).Value);
        Assert.Equal(DbType.DateTime, jsonMapping.DbType);
        Assert.Equal("'" + expected + "'", jsonMapping.GenerateSqlLiteral(value));
        Assert.Equal(DBNull.Value, jsonMapping.CreateParameter(command, "p", null, nullable: true).Value);
        Assert.Equal("NULL", jsonMapping.GenerateSqlLiteral(null));

        Assert.Equal(value, mapping.CreateParameter(command, "p", value).Value);
        Assert.Equal(DbType.DateTime, mapping.DbType);
        Assert.Equal("'2026-01-01 00:00:00.123'", mapping.GenerateSqlLiteral(value));

        foreach (var clone in new[]
                 {
                     jsonMapping.Clone(new RelationalTypeMappingInfo(storeTypeName: "datetime")),
                     jsonMapping.WithStoreTypeAndSize("datetime", 100),
                     jsonMapping.WithPrecisionAndScale(6, 3),
                     jsonMapping.Clone(jsonValueReaderWriter: new LegacyDateTimeJsonReaderWriter())
                 })
        {
            Assert.IsType<SqliteDateTimeTypeMapping>(clone);
            Assert.Equal(DbType.DateTime, clone.DbType);
            Assert.Equal(expected, clone.CreateParameter(command, "p", value).Value);
            Assert.Equal("'" + expected + "'", clone.GenerateSqlLiteral(value));
        }
    }

    [Fact]
    public void Native_DateTime_mapping_with_string_DbType_does_not_use_JSON_formatter()
    {
        var mapping = new SqliteDateTimeTypeMapping("TEXT", DbType.String)
            .Clone(jsonValueReaderWriter: LegacyDateTimeJsonReaderWriter.Instance);
        var value = new DateTime(2026, 1, 1, 0, 0, 0, 123, DateTimeKind.Utc);

        using var command = new SqliteCommand();
        Assert.Equal(value, mapping.CreateParameter(command, "p", value).Value);
        Assert.Equal("'2026-01-01 00:00:00.123'", mapping.GenerateSqlLiteral(value));
    }

    [Theory, InlineData(false), InlineData(true)]
    public void JSON_mapping_info_controls_parameter_binding(bool json)
    {
        var mappingInfo = new RelationalTypeMappingInfo(json: json, type: typeof(DateTime), precision: 3)
            .WithConverter(
                new ValueConverterInfo(
                    typeof(DateTime), typeof(DateTime),
                    _ => new ValueConverter<DateTime, DateTime>(date => date, date => date)));
        var mapping = SqliteDateTimeTypeMapping.Default
            .Clone(jsonValueReaderWriter: LegacyDateTimeJsonReaderWriter.Instance)
            .WithTypeMappingInfo(mappingInfo);
        var value = new DateTime(2026, 1, 1, 0, 0, 0, 123, DateTimeKind.Utc);
        const string formatted = "2026-01-01T00:00:00.123Z";
        using var command = new SqliteCommand();

        Assert.Equal(3, mapping.Precision);
        Assert.Equal(json ? formatted : (object)value, mapping.CreateParameter(command, "p", value).Value);
        Assert.Equal(json ? "'" + formatted + "'" : "'2026-01-01 00:00:00.123'", mapping.GenerateSqlLiteral(value));
        Assert.Same(mapping, mapping.WithTypeMappingInfo(mappingInfo));

        var replacement = mapping.WithTypeMappingInfo(new RelationalTypeMappingInfo(json: !json));
        Assert.Equal(3, replacement.Precision);
        Assert.Equal(json ? (object)value : formatted, replacement.CreateParameter(command, "p", value).Value);
        Assert.Equal(json ? "'2026-01-01 00:00:00.123'" : "'" + formatted + "'", replacement.GenerateSqlLiteral(value));
    }

    [Theory, InlineData(false), InlineData(true)]
    public void JSON_DateTime_mapping_converts_values_once(bool composeAfterJsonBinding)
    {
        var mapping = composeAfterJsonBinding
            ? (RelationalTypeMapping)GetJsonDateTimeMapping(customReaderWriter: true).WithComposedConverter(
                new ValueConverter<long, DateTime>(
                    ticks => new DateTime(ticks, DateTimeKind.Utc),
                    date => date.Ticks))
            : GetJsonDateTimeMapping(customReaderWriter: true, converted: true);
        var value = new DateTime(2026, 1, 1, 0, 0, 0, 123, DateTimeKind.Utc).Ticks;

        using var command = new SqliteCommand();
        Assert.Equal("2026-01-01T00:00:00.123Z", mapping.CreateParameter(command, "p", value).Value);
        Assert.Equal("'2026-01-01T00:00:00.123Z'", mapping.GenerateSqlLiteral(value));
    }

    [Fact]
    public void Default_JSON_DateTime_mapping_preserves_native_format()
    {
        var mapping = GetJsonDateTimeMapping(customReaderWriter: false);
        Assert.Equal(DbType.DateTime, mapping.DbType);
        Assert.Equal("'2026-01-01 00:00:00.123'", mapping.GenerateSqlLiteral(new DateTime(2026, 1, 1, 0, 0, 0, 123)));
    }

    [Fact]
    public void JSON_scalar_literals_preserve_provider_string_escaping()
    {
        const string value = "a'\r\nb";
        var mapping = AsJson(SqliteStringTypeMapping.Default);
        var literal = mapping.GenerateSqlLiteral(value);
        Assert.Equal(SqliteStringTypeMapping.Default.GenerateSqlLiteral(value), literal);

        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT " + literal;
        Assert.Equal(value, command.ExecuteScalar());
    }

    [Fact]
    public void JSON_scalar_literals_preserve_custom_formatter_escaping()
    {
        var mapping = AsJson(
            SqliteDateTimeTypeMapping.Default.Clone(
                jsonValueReaderWriter: new JsonDateTimeReaderWriter("yyyy-MM-dd\r\n\\'HH:mm:ss.fffK")));
        var value = new DateTime(2026, 1, 1, 0, 0, 0, 123, DateTimeKind.Utc);
        const string expected = "2026-01-01\r\n'00:00:00.123Z";
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using var command = connection.CreateCommand();
        Assert.Equal(expected, mapping.CreateParameter(command, "p", value).Value);
        command.CommandText = "SELECT " + mapping.GenerateSqlLiteral(value);
        Assert.Equal(expected, command.ExecuteScalar());
    }

    [Theory, InlineData(typeof(int), 43, SqliteType.Integer, "43"),
     InlineData(typeof(double), 1.5, SqliteType.Real, "1.5"), InlineData(typeof(bool), true, SqliteType.Integer, "1")]
    public void JSON_scalar_parameters_use_serialized_storage_types(Type type, object value, SqliteType storageType, string literal)
    {
        var mapping = AsJson(GetMapping(type));
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using var command = connection.CreateCommand();
        var parameter = Assert.IsType<SqliteParameter>(mapping.CreateParameter(command, "p", value));
        Assert.Equal(storageType, parameter.SqliteType);
        Assert.Equal(literal, mapping.GenerateSqlLiteral(value));
        command.Parameters.Add(parameter);
        command.CommandText = "SELECT @p = " + literal;
        Assert.Equal(1L, command.ExecuteScalar());
    }

    private static RelationalTypeMapping GetJsonDateTimeMapping(bool customReaderWriter, bool converted = false)
    {
        var modelBuilder = SqliteTestHelpers.Instance.CreateConventionBuilder();
        modelBuilder.Entity("Owner").Property<int>("Id");
        modelBuilder.Entity("Owner").OwnsOne(
            "JsonData", "Data", owned =>
            {
                owned.ToJson();
                if (converted)
                {
                    owned.Property<long>("Value").HasConversion(
                        new ValueConverter<long, DateTime>(
                            ticks => new DateTime(ticks, DateTimeKind.Utc),
                            date => date.Ticks));
                }
                else
                {
                    owned.Property<DateTime>("Value");
                }

                if (customReaderWriter)
                {
                    owned.Property("Value").HasJsonValueReaderWriter<LegacyDateTimeJsonReaderWriter>();
                }
            });
        var model = modelBuilder.FinalizeModel();
        var property = model.FindEntityType("Owner")!.FindNavigation("Data")!.TargetEntityType.FindProperty("Value")!;
        var mapping = CreateTypeMapper().FindMapping(property);
        return Assert.IsType<SqliteDateTimeTypeMapping>(mapping);
    }

    public sealed class LegacyDateTimeJsonReaderWriter : JsonValueReaderWriter<DateTime>
    {
        private static readonly JsonDateTimeReaderWriter ReaderWriter = new("yyyy-MM-dd'T'HH:mm:ss.fffK");

        public static LegacyDateTimeJsonReaderWriter Instance { get; } = new();

        public override DateTime FromJsonTyped(ref Utf8JsonReaderManager manager, DbContext? context = null, object? existingObject = null)
            => ReaderWriter.FromJsonTyped(ref manager, context, existingObject);

        public override void ToJsonTyped(Utf8JsonWriter writer, DateTime value, DbContext? context = null)
            => ReaderWriter.ToJsonTyped(writer, value, context);

        public override Expression ConstructorExpression
            => Expression.Property(null, typeof(LegacyDateTimeJsonReaderWriter), nameof(Instance));
    }

    [Fact]
    public override void DateOnly_literal_generated_correctly()
        => Test_GenerateSqlLiteral_helper(
            GetMapping(typeof(DateOnly)),
            new DateOnly(2015, 3, 12),
            "'2015-03-12'");

    [Fact]
    public override void TimeOnly_literal_generated_correctly()
    {
        var typeMapping = GetMapping(typeof(TimeOnly));

        Test_GenerateSqlLiteral_helper(typeMapping, new TimeOnly(13, 10, 15), "'13:10:15'");
        Test_GenerateSqlLiteral_helper(typeMapping, new TimeOnly(13, 10, 15, 120), "'13:10:15.1200000'");
        Test_GenerateSqlLiteral_helper(typeMapping, new TimeOnly(13, 10, 15, 120, 20), "'13:10:15.1200200'");
    }

    public override void Decimal_literal_generated_correctly()
    {
        var typeMapping = new SqliteDecimalTypeMapping("TEXT");

        Test_GenerateSqlLiteral_helper(typeMapping, decimal.MinValue, "'-79228162514264337593543950335.0'");
        Test_GenerateSqlLiteral_helper(typeMapping, decimal.MaxValue, "'79228162514264337593543950335.0'");
    }

    public override void Guid_literal_generated_correctly()
        => Test_GenerateSqlLiteral_helper(
            GetMapping(typeof(Guid)),
            new Guid("c6f43a9e-91e1-45ef-a320-832ea23b7292"),
            "'C6F43A9E-91E1-45EF-A320-832EA23B7292'");

    public override void ULong_literal_generated_correctly()
    {
        var typeMapping = new SqliteULongTypeMapping("INTEGER");

        Test_GenerateSqlLiteral_helper(typeMapping, ulong.MinValue, "0");
        Test_GenerateSqlLiteral_helper(typeMapping, ulong.MaxValue, "-1");
        Test_GenerateSqlLiteral_helper(typeMapping, long.MaxValue + 1ul, "-9223372036854775808");
    }

    [Fact]
    public override void Double_literal_generated_correctly()
    {
        var typeMapping = GetMapping(typeof(double));

        Test_GenerateSqlLiteral_helper(typeMapping, double.PositiveInfinity, "9.0e+999");
        Test_GenerateSqlLiteral_helper(typeMapping, double.NegativeInfinity, "-9.0e+999");
        Test_GenerateSqlLiteral_helper(typeMapping, double.MinValue, "-1.7976931348623157E+308");
        Test_GenerateSqlLiteral_helper(typeMapping, double.MaxValue, "1.7976931348623157E+308");
    }

    [Fact]
    public override void Float_literal_generated_correctly()
    {
        var typeMapping = GetMapping(typeof(float));

        Test_GenerateSqlLiteral_helper(typeMapping, float.PositiveInfinity, "9.0e+999");
        Test_GenerateSqlLiteral_helper(typeMapping, float.NegativeInfinity, "-9.0e+999");
        Test_GenerateSqlLiteral_helper(typeMapping, float.MinValue, "-3.4028235E+38");
        Test_GenerateSqlLiteral_helper(typeMapping, float.MaxValue, "3.4028235E+38");
    }

    [Fact]
    public void Half_literal_generated_correctly()
    {
        var typeMapping = SqliteHalfTypeMapping.Default;

        Test_GenerateSqlLiteral_helper(typeMapping, Half.MinValue, "-65504");
        Test_GenerateSqlLiteral_helper(typeMapping, Half.MaxValue, "65504");
        Test_GenerateSqlLiteral_helper(typeMapping, (Half)3.14f, "3.140625");
        Test_GenerateSqlLiteral_helper(typeMapping, Half.PositiveInfinity, "9.0e+999");
        Test_GenerateSqlLiteral_helper(typeMapping, Half.NegativeInfinity, "-9.0e+999");
    }

    protected override DbContextOptions ContextOptions { get; }
        = new DbContextOptionsBuilder()
            .UseInternalServiceProvider(new ServiceCollection().AddEntityFrameworkSqlite().BuildServiceProvider(validateScopes: true))
            .UseSqlite("Filename=dummy.db").Options;
}
