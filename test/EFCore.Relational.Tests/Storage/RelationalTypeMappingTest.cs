// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Data;
using Microsoft.EntityFrameworkCore.Storage.Json;

// ReSharper disable InconsistentNaming
namespace Microsoft.EntityFrameworkCore.Storage;

public abstract class RelationalTypeMappingTest
{
    [Fact]
    public void Replacing_mapping_reader_writer_preserves_existing_converter()
    {
        var mapping = StringTypeMapping.Default.WithComposedConverter(new NumberToStringConverter<int>());

        var replacement = mapping.WithJsonValueReaderWriter(JsonStringReaderWriter.Instance);

        Assert.NotSame(mapping, replacement);
        Assert.Same(mapping.Converter, replacement.Converter);
        Assert.Equal(typeof(int), replacement.JsonValueReaderWriter!.ValueType);
        Assert.Equal("\"42\"", replacement.JsonValueReaderWriter.ToJsonString(42, context: null));
        Assert.Equal(42, replacement.JsonValueReaderWriter.FromJsonString("\"42\""));
        Assert.Equal("\"42\"", mapping.JsonValueReaderWriter!.ToJsonString(42, context: null));
    }

    [Fact]
    public void Replacing_mapping_reader_writer_preserves_configured_reader_writer_conversion()
    {
        var mapping = IntTypeMapping.Default.WithComposedConverter(new CastingConverter<long, int>());
        var readerWriter = new JsonConvertedValueReaderWriter<int, string>(
            JsonStringReaderWriter.Instance, new NumberToStringConverter<int>());

        var replacement = mapping.WithJsonValueReaderWriter(readerWriter);

        Assert.Same(mapping.Converter, replacement.Converter);
        Assert.Equal(typeof(long), replacement.JsonValueReaderWriter!.ValueType);
        Assert.Equal("\"42\"", replacement.JsonValueReaderWriter.ToJsonString(42L, context: null));
        Assert.Equal(42L, replacement.JsonValueReaderWriter.FromJsonString("\"42\""));
        Assert.Equal("42", mapping.JsonValueReaderWriter!.ToJsonString(42L, context: null));
    }

    [Fact]
    public void Legacy_datetime_mapping_does_not_mutate_provider_default()
    {
        var mapping = DateTimeTypeMapping.Default;
        var readerWriter = new JsonDateTimeReaderWriter("yyyy-MM-dd'T'HH:mm:ss.fffK");
        var timestamp = new DateTime(2026, 1, 1, 0, 0, 0, 123, DateTimeKind.Utc);

        var replacement = mapping.WithJsonValueReaderWriter(readerWriter);

        Assert.NotSame(mapping, replacement);
        Assert.Same(readerWriter, replacement.JsonValueReaderWriter);
        Assert.Equal("\"2026-01-01T00:00:00.123Z\"", replacement.JsonValueReaderWriter!.ToJsonString(timestamp, context: null));
        Assert.Equal(timestamp, replacement.JsonValueReaderWriter.FromJsonString("\"2026-01-01T00:00:00.123Z\""));
        Assert.Same(JsonDateTimeReaderWriter.Instance, mapping.JsonValueReaderWriter);
        Assert.Equal("\"2026-01-01T00:00:00.1230000Z\"", mapping.JsonValueReaderWriter!.ToJsonString(timestamp, context: null));
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Does_not_clone_mapping_when_reader_writer_is_unchanged(bool converted)
    {
        var mapping = converted
            ? StringTypeMapping.Default.WithComposedConverter(new NumberToStringConverter<int>())
            : IntTypeMapping.Default;
        var readerWriter = mapping.JsonValueReaderWriter!;

        Assert.Same(mapping, mapping.WithJsonValueReaderWriter(readerWriter));
        Assert.Equal(converted ? "\"42\"" : "42", readerWriter.ToJsonString(42, context: null));
        Assert.Equal(42, readerWriter.FromJsonString(converted ? "\"42\"" : "42"));
    }

    [Fact]
    public void Wraps_converter_when_raw_reader_writer_is_already_installed()
    {
        var mapping = StringTypeMapping.Default.WithComposedConverter(
            new NumberToStringConverter<int>(), jsonValueReaderWriter: JsonStringReaderWriter.Instance);

        var replacement = mapping.WithJsonValueReaderWriter(JsonStringReaderWriter.Instance);

        Assert.NotSame(mapping, replacement);
        Assert.Same(mapping.Converter, replacement.Converter);
        Assert.Equal(typeof(int), replacement.JsonValueReaderWriter!.ValueType);
        Assert.Equal("\"42\"", replacement.JsonValueReaderWriter.ToJsonString(42, context: null));
        Assert.Equal(42, replacement.JsonValueReaderWriter.FromJsonString("\"42\""));
    }

    [Fact]
    public void Preserves_installed_model_reader_writer_with_builtin_converter()
    {
        var readerWriter = JsonWarningEnumReaderWriter<DayOfWeek>.Instance;
        var mapping = IntTypeMapping.Default.WithComposedConverter(
            new EnumToNumberConverter<DayOfWeek, int>(), jsonValueReaderWriter: readerWriter);

        Assert.Same(mapping, mapping.WithJsonValueReaderWriter(readerWriter));
        Assert.Same(readerWriter, mapping.JsonValueReaderWriter);
        Assert.Equal("1", readerWriter.ToJsonString(DayOfWeek.Monday, context: null));
        Assert.Equal(DayOfWeek.Monday, readerWriter.FromJsonString("1"));
    }

    protected class FakeValueConverter<TModel, TProvider>()
        : ValueConverter<TModel, TProvider>(_ => (TProvider)(object)_!, _ => (TModel)(object)_!)
    {
        public override Type ModelClrType { get; } = typeof(TModel);
        public override Type ProviderClrType { get; } = typeof(TProvider);
    }

    protected class FakeValueComparer<T>() : ValueComparer<T>(false)
    {
        public override Type Type { get; } = typeof(T);
    }

    public static ValueConverter CreateConverter(Type modelType)
        => (ValueConverter)Activator.CreateInstance(
            typeof(FakeValueConverter<,>).MakeGenericType(modelType, typeof(object)))!;

    public static ValueConverter CreateConverter(Type modelType, Type providerType)
        => (ValueConverter)Activator.CreateInstance(
            typeof(FakeValueConverter<,>).MakeGenericType(modelType, providerType))!;

    public static ValueComparer CreateComparer(Type type)
        => (ValueComparer)Activator.CreateInstance(
            typeof(FakeValueComparer<>).MakeGenericType(type))!;

    [Theory, InlineData(typeof(BoolTypeMapping), typeof(bool)), InlineData(typeof(ByteTypeMapping), typeof(byte)),
     InlineData(typeof(CharTypeMapping), typeof(char)), InlineData(typeof(DateTimeOffsetTypeMapping), typeof(DateTimeOffset)),
     InlineData(typeof(DateTimeTypeMapping), typeof(DateTime)), InlineData(typeof(DecimalTypeMapping), typeof(decimal)),
     InlineData(typeof(DoubleTypeMapping), typeof(double)), InlineData(typeof(FloatTypeMapping), typeof(float)),
     InlineData(typeof(GuidTypeMapping), typeof(Guid)), InlineData(typeof(IntTypeMapping), typeof(int)),
     InlineData(typeof(LongTypeMapping), typeof(long)), InlineData(typeof(SByteTypeMapping), typeof(sbyte)),
     InlineData(typeof(ShortTypeMapping), typeof(short)), InlineData(typeof(TimeSpanTypeMapping), typeof(TimeSpan)),
     InlineData(typeof(UIntTypeMapping), typeof(uint)), InlineData(typeof(ULongTypeMapping), typeof(ulong)),
     InlineData(typeof(UShortTypeMapping), typeof(ushort))]
    public virtual void Create_and_clone_with_converter(Type mappingType, Type type)
    {
        var mapping = (RelationalTypeMapping)Activator.CreateInstance(
            mappingType,
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.CreateInstance,
            null,
            [FakeTypeMapping.CreateParameters(type)],
            null,
            null)!;

        AssertClone(type, mapping);
    }

    protected static RelationalTypeMapping AssertClone(Type type, RelationalTypeMapping mapping)
    {
        var clone = mapping.WithStoreTypeAndSize("<clone>", null);

        Assert.NotSame(mapping, clone);
        Assert.Same(mapping.GetType(), clone.GetType());
        Assert.Equal("<clone>", clone.StoreType);
        Assert.Equal(DbType.VarNumeric, clone.DbType);
        Assert.Null(clone.Size);
        Assert.NotNull(mapping.Converter);
        Assert.Same(mapping.Converter, clone.Converter);
        Assert.Same(mapping.Comparer, clone.Comparer);
        Assert.Same(mapping.KeyComparer, clone.KeyComparer);
        Assert.Same(type, clone.ClrType);
        Assert.Equal(StoreTypePostfix.PrecisionAndScale, clone.StoreTypePostfix);

        var newConverter = CreateConverter(typeof(object), type);
        clone = (RelationalTypeMapping)mapping.WithComposedConverter(newConverter);

        Assert.NotSame(mapping, clone);
        Assert.Same(mapping.GetType(), clone.GetType());
        Assert.Equal("<original>", clone.StoreType);
        Assert.Equal(DbType.VarNumeric, clone.DbType);
        Assert.Null(clone.Size);
        Assert.NotSame(mapping.Converter, clone.Converter);
        Assert.NotSame(mapping.Comparer, clone.Comparer);
        Assert.NotSame(mapping.KeyComparer, clone.KeyComparer);
        Assert.Same(mapping.ProviderValueComparer, clone.ProviderValueComparer);
        Assert.Same(typeof(object), clone.ClrType);
        Assert.Equal(StoreTypePostfix.PrecisionAndScale, clone.StoreTypePostfix);

        return clone;
    }

    [Fact]
    public virtual void Create_and_clone_sized_mappings_with_converter()
        => ConversionCloneTest(typeof(ByteArrayTypeMapping), typeof(byte[]));

    protected virtual void ConversionCloneTest(
        Type mappingType,
        Type type,
        params object[] additionalArgs)
    {
        var mapping = (RelationalTypeMapping)Activator.CreateInstance(
            mappingType,
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.CreateInstance,
            null,
            new[]
            {
                FakeTypeMapping.CreateParameters(
                    type,
                    size: 33,
                    fixedLength: true,
                    storeTypePostfix: StoreTypePostfix.Size)
            }.Concat(additionalArgs).ToArray(),
            null,
            null)!;

        var clone = mapping.WithStoreTypeAndSize("<clone>", 66);

        Assert.NotSame(mapping, clone);
        Assert.Same(mapping.GetType(), clone.GetType());
        Assert.Equal("<original>(33)", mapping.StoreType);
        Assert.Equal("<clone>(66)", clone.StoreType);
        Assert.Equal(DbType.VarNumeric, clone.DbType);
        Assert.Equal(33, mapping.Size);
        Assert.Equal(66, clone.Size);
        Assert.NotNull(mapping.Converter);
        Assert.Same(mapping.Converter, clone.Converter);
        Assert.Same(mapping.Comparer, clone.Comparer);
        Assert.Same(mapping.KeyComparer, clone.KeyComparer);
        Assert.Same(mapping.ProviderValueComparer, clone.ProviderValueComparer);
        Assert.Same(type, clone.ClrType);
        Assert.True(mapping.IsFixedLength);
        Assert.True(clone.IsFixedLength);
        Assert.Equal(StoreTypePostfix.Size, clone.StoreTypePostfix);

        var newConverter = CreateConverter(typeof(object), type);
        clone = (RelationalTypeMapping)mapping.WithComposedConverter(newConverter);

        Assert.NotSame(mapping, clone);
        Assert.Same(mapping.GetType(), clone.GetType());
        Assert.Equal("<original>(33)", mapping.StoreType);
        Assert.Equal("<original>(33)", clone.StoreType);
        Assert.Equal(DbType.VarNumeric, clone.DbType);
        Assert.Equal(33, mapping.Size);
        Assert.Equal(33, clone.Size);
        Assert.NotSame(mapping.Converter, clone.Converter);
        Assert.NotSame(mapping.Comparer, clone.Comparer);
        Assert.NotSame(mapping.KeyComparer, clone.KeyComparer);
        Assert.Same(mapping.ProviderValueComparer, clone.ProviderValueComparer);
        Assert.Same(typeof(object), clone.ClrType);
        Assert.True(mapping.IsFixedLength);
        Assert.True(clone.IsFixedLength);
        Assert.Equal(StoreTypePostfix.Size, clone.StoreTypePostfix);
    }

    [Fact]
    public virtual void Create_and_clone_unicode_sized_mappings_with_converter()
        => UnicodeConversionCloneTest(typeof(StringTypeMapping), typeof(string));

    protected virtual void UnicodeConversionCloneTest(
        Type mappingType,
        Type type,
        params object[] additionalArgs)
    {
        var mapping = (RelationalTypeMapping)Activator.CreateInstance(
            mappingType,
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.CreateInstance,
            null,
            new[]
            {
                FakeTypeMapping.CreateParameters(
                    type,
                    size: 33,
                    unicode: false,
                    fixedLength: true,
                    storeTypePostfix: StoreTypePostfix.Size)
            }.Concat(additionalArgs).ToArray(),
            null,
            null)!;

        var clone = mapping.WithStoreTypeAndSize("<clone>", 66);

        Assert.NotSame(mapping, clone);
        Assert.Same(mapping.GetType(), clone.GetType());
        Assert.Equal("<original>(33)", mapping.StoreType);
        Assert.Equal("<clone>(66)", clone.StoreType);
        Assert.Equal(DbType.VarNumeric, clone.DbType);
        Assert.Equal(33, mapping.Size);
        Assert.Equal(66, clone.Size);
        Assert.False(mapping.IsUnicode);
        Assert.False(clone.IsUnicode);
        Assert.NotNull(mapping.Converter);
        Assert.Same(mapping.Converter, clone.Converter);
        Assert.Same(mapping.Comparer, clone.Comparer);
        Assert.Same(mapping.KeyComparer, clone.KeyComparer);
        Assert.Same(mapping.ProviderValueComparer, clone.ProviderValueComparer);
        Assert.Same(type, clone.ClrType);
        Assert.True(mapping.IsFixedLength);
        Assert.True(clone.IsFixedLength);
        Assert.Equal(StoreTypePostfix.Size, clone.StoreTypePostfix);

        var newConverter = CreateConverter(typeof(object), type);
        clone = (RelationalTypeMapping)mapping.WithComposedConverter(newConverter);

        Assert.NotSame(mapping, clone);
        Assert.Same(mapping.GetType(), clone.GetType());
        Assert.Equal("<original>(33)", mapping.StoreType);
        Assert.Equal("<original>(33)", clone.StoreType);
        Assert.Equal(DbType.VarNumeric, clone.DbType);
        Assert.Equal(33, mapping.Size);
        Assert.Equal(33, clone.Size);
        Assert.False(mapping.IsUnicode);
        Assert.False(clone.IsUnicode);
        Assert.NotSame(mapping.Converter, clone.Converter);
        Assert.NotSame(mapping.Comparer, clone.Comparer);
        Assert.NotSame(mapping.KeyComparer, clone.KeyComparer);
        Assert.Same(mapping.ProviderValueComparer, clone.ProviderValueComparer);
        Assert.Same(typeof(object), clone.ClrType);
        Assert.True(mapping.IsFixedLength);
        Assert.True(clone.IsFixedLength);
        Assert.Equal(StoreTypePostfix.Size, clone.StoreTypePostfix);
    }

    protected class FakeTypeMapping : RelationalTypeMapping
    {
        private FakeTypeMapping(RelationalTypeMappingParameters parameters)
            : base(parameters)
        {
        }

        public FakeTypeMapping()
            : base("storeType", typeof(object))
        {
        }

        public static object CreateParameters(
            Type type,
            int? size = null,
            bool unicode = false,
            bool fixedLength = false,
            StoreTypePostfix storeTypePostfix = StoreTypePostfix.PrecisionAndScale)
            => new RelationalTypeMappingParameters(
                new CoreTypeMappingParameters(
                    type,
                    CreateConverter(type),
                    CreateComparer(type),
                    CreateComparer(type),
                    CreateComparer(typeof(object))),
                "<original>",
                storeTypePostfix,
                System.Data.DbType.VarNumeric,
                size: size,
                unicode: unicode,
                fixedLength: fixedLength);

        protected override RelationalTypeMapping Clone(RelationalTypeMappingParameters parameters)
            => new FakeTypeMapping(parameters);
    }

    [Fact]
    public void Can_create_simple_parameter()
    {
        using var command = CreateTestCommand();
        var parameter = new IntTypeMapping("int")
            .CreateParameter(command, "Name", 17, nullable: false);

        Assert.Equal(ParameterDirection.Input, parameter.Direction);
        Assert.Equal("Name", parameter.ParameterName);
        Assert.Equal(17, parameter.Value);
        Assert.Equal(DbType.Int32, parameter.DbType);
        Assert.False(parameter.IsNullable);
    }

    [Fact]
    public void Can_create_simple_nullable_parameter()
    {
        using var command = CreateTestCommand();
        var parameter = new IntTypeMapping("int")
            .CreateParameter(command, "Name", 17, nullable: true);

        Assert.Equal(ParameterDirection.Input, parameter.Direction);
        Assert.Equal("Name", parameter.ParameterName);
        Assert.Equal(17, parameter.Value);
        Assert.Equal(DbType.Int32, parameter.DbType);
        Assert.True(parameter.IsNullable);
    }

    [Fact]
    public void Can_create_simple_parameter_with_DbType()
    {
        using var command = CreateTestCommand();
        var parameter = new IntTypeMapping("int")
            .CreateParameter(command, "Name", 17, nullable: false);

        Assert.Equal(ParameterDirection.Input, parameter.Direction);
        Assert.Equal("Name", parameter.ParameterName);
        Assert.Equal(17, parameter.Value);
        Assert.Equal(DbType.Int32, parameter.DbType);
        Assert.False(parameter.IsNullable);
    }

    [Fact]
    public void Can_create_simple_nullable_parameter_with_DbType()
    {
        using var command = CreateTestCommand();
        var parameter = new IntTypeMapping("int")
            .CreateParameter(command, "Name", 17, nullable: true);

        Assert.Equal(ParameterDirection.Input, parameter.Direction);
        Assert.Equal("Name", parameter.ParameterName);
        Assert.Equal(17, parameter.Value);
        Assert.Equal(DbType.Int32, parameter.DbType);
        Assert.True(parameter.IsNullable);
    }

    // TODO: Add tests for parameter directions

    [Fact]
    public void Can_create_required_string_parameter()
    {
        using var command = CreateTestCommand();
        var parameter = new StringTypeMapping("nvarchar(23)", DbType.String, unicode: true, size: 23)
            .CreateParameter(command, "Name", "Value", nullable: false);

        Assert.Equal(ParameterDirection.Input, parameter.Direction);
        Assert.Equal("Name", parameter.ParameterName);
        Assert.Equal("Value", parameter.Value);
        Assert.Equal(DbType.String, parameter.DbType);
        Assert.False(parameter.IsNullable);
        Assert.Equal(5, parameter.Size);
    }

    [Fact]
    public void Can_create_string_parameter()
    {
        using var command = CreateTestCommand();
        var parameter = new StringTypeMapping("nvarchar(23)", DbType.String, unicode: true, size: 23)
            .CreateParameter(command, "Name", "Value", nullable: true);

        Assert.Equal(ParameterDirection.Input, parameter.Direction);
        Assert.Equal("Name", parameter.ParameterName);
        Assert.Equal("Value", parameter.Value);
        Assert.Equal(DbType.String, parameter.DbType);
        Assert.True(parameter.IsNullable);
        Assert.Equal(5, parameter.Size);
    }

    protected virtual void Test_GenerateSqlLiteral_helper(
        RelationalTypeMapping typeMapping,
        object? value,
        string literalValue)
        => Assert.Equal(literalValue, typeMapping.GenerateSqlLiteral(value));

    [Fact]
    public virtual void Bool_literal_generated_correctly()
    {
        var typeMapping = new BoolTypeMapping("bool");

        Test_GenerateSqlLiteral_helper(typeMapping, true, "1");
        Test_GenerateSqlLiteral_helper(typeMapping, false, "0");
    }

    [Fact]
    public virtual void ByteArray_literal_generated_correctly()
        => Test_GenerateSqlLiteral_helper(new ByteArrayTypeMapping("byte[]"), new byte[] { 0xDA, 0x7A }, "X'DA7A'");

    [Fact]
    public virtual void Byte_literal_generated_correctly()
    {
        var typeMapping = new ByteTypeMapping("byte");

        Test_GenerateSqlLiteral_helper(typeMapping, byte.MinValue, "0");
        Test_GenerateSqlLiteral_helper(typeMapping, byte.MaxValue, "255");
    }

    [Fact]
    public virtual void Char_literal_generated_correctly()
    {
        Test_GenerateSqlLiteral_helper(new CharTypeMapping("char"), 'A', "'A'");
        Test_GenerateSqlLiteral_helper(new CharTypeMapping("char"), '\'', "''''");
    }

    [Fact]
    public virtual void DateTimeOffset_literal_generated_correctly()
        => Test_GenerateSqlLiteral_helper(
            new DateTimeOffsetTypeMapping("DateTimeOffset"),
            new DateTimeOffset(2015, 3, 12, 13, 36, 37, 371, new TimeSpan(-7, 0, 0)),
            "TIMESTAMP '2015-03-12 13:36:37.3710000-07:00'");

    [Fact]
    public virtual void DateTime_literal_generated_correctly()
        => Test_GenerateSqlLiteral_helper(
            new DateTimeTypeMapping("DateTime"),
            new DateTime(2015, 3, 12, 13, 36, 37, 371, DateTimeKind.Utc),
            "TIMESTAMP '2015-03-12 13:36:37.3710000'");

    [Fact]
    public virtual void DateOnly_literal_generated_correctly()
        => Test_GenerateSqlLiteral_helper(
            new DateOnlyTypeMapping("DateOnly"),
            new DateOnly(2015, 3, 12),
            "DATE '2015-03-12'");

    [Fact]
    public virtual void TimeOnly_literal_generated_correctly()
    {
        var typeMapping = new TimeOnlyTypeMapping("TimeOnly");

        Test_GenerateSqlLiteral_helper(typeMapping, new TimeOnly(13, 10, 15), "TIME '13:10:15'");
        Test_GenerateSqlLiteral_helper(typeMapping, new TimeOnly(13, 10, 15, 120), "TIME '13:10:15.12'");
        Test_GenerateSqlLiteral_helper(typeMapping, new TimeOnly(13, 10, 15, 120, 20), "TIME '13:10:15.12002'");
    }

    [Fact]
    public virtual void Decimal_literal_generated_correctly()
    {
        var typeMapping = new DecimalTypeMapping("decimal");

        Test_GenerateSqlLiteral_helper(typeMapping, decimal.MinValue, "-79228162514264337593543950335.0");
        Test_GenerateSqlLiteral_helper(typeMapping, decimal.MaxValue, "79228162514264337593543950335.0");
    }

    [Fact]
    public virtual void Double_literal_generated_correctly()
    {
        var typeMapping = new DoubleTypeMapping("double");

        Test_GenerateSqlLiteral_helper(typeMapping, double.NaN, "NaN");
        Test_GenerateSqlLiteral_helper(typeMapping, double.PositiveInfinity, "Infinity");
        Test_GenerateSqlLiteral_helper(typeMapping, double.NegativeInfinity, "-Infinity");
        Test_GenerateSqlLiteral_helper(typeMapping, double.MinValue, "-1.7976931348623157E+308");
        Test_GenerateSqlLiteral_helper(typeMapping, double.MaxValue, "1.7976931348623157E+308");
    }

    [Fact]
    public virtual void Float_literal_generated_correctly()
    {
        var typeMapping = new FloatTypeMapping("float");

        Test_GenerateSqlLiteral_helper(typeMapping, float.NaN, "NaN");
        Test_GenerateSqlLiteral_helper(typeMapping, float.PositiveInfinity, "Infinity");
        Test_GenerateSqlLiteral_helper(typeMapping, float.NegativeInfinity, "-Infinity");
        Test_GenerateSqlLiteral_helper(typeMapping, float.MinValue, "-3.4028235E+38");
        Test_GenerateSqlLiteral_helper(typeMapping, float.MaxValue, "3.4028235E+38");
    }

    [Fact]
    public virtual void Guid_literal_generated_correctly()
        => Test_GenerateSqlLiteral_helper(
            new GuidTypeMapping("guid"),
            new Guid("c6f43a9e-91e1-45ef-a320-832ea23b7292"),
            "'c6f43a9e-91e1-45ef-a320-832ea23b7292'");

    [Fact]
    public virtual void NullableInt_literal_generated_correctly()
    {
        var typeMapping = new IntTypeMapping("int?");

        Test_GenerateSqlLiteral_helper(typeMapping, default(int?), "NULL");
        Test_GenerateSqlLiteral_helper(typeMapping, (int?)123, "123");
    }

#pragma warning disable EF1001 // Internal EF Core API usage.
    [Fact]
    public virtual void Null_is_converted_only_if_it_is_a_value_of_the_converted_type()
    {
        var nullToValue = (RelationalTypeMapping)new IntTypeMapping("int").WithComposedConverter(
            new ValueConverter<int?, int>(v => v ?? -1, v => v == -1 ? null : v, convertsNulls: true));
        var valueToNull = (RelationalTypeMapping)new IntTypeMapping("int").WithComposedConverter(
            new ValueConverter<int, int?>(v => v == -1 ? null : v, v => v ?? -1, convertsNulls: true));

        Assert.Equal("-1", nullToValue.GenerateSqlLiteral(null));
        Assert.Equal("NULL", valueToNull.GenerateSqlLiteral(-1));
        Assert.Equal("NULL", valueToNull.GenerateSqlLiteral(null));

        using var command = CreateTestCommand();
        Assert.Equal(-1, nullToValue.CreateParameter(command, "Name", null, nullable: true).Value);
        Assert.Equal(DBNull.Value, valueToNull.CreateParameter(command, "Name", -1, nullable: true).Value);
        Assert.Equal(DBNull.Value, valueToNull.CreateParameter(command, "Name", null, nullable: true).Value);
    }
#pragma warning restore EF1001

    [Fact]
    public virtual void Int_literal_generated_correctly()
    {
        var typeMapping = new IntTypeMapping("int");

        Test_GenerateSqlLiteral_helper(typeMapping, int.MinValue, "-2147483648");
        Test_GenerateSqlLiteral_helper(typeMapping, int.MaxValue, "2147483647");
    }

    [Fact]
    public virtual void Long_literal_generated_correctly()
    {
        var typeMapping = new LongTypeMapping("long");

        Test_GenerateSqlLiteral_helper(typeMapping, long.MinValue, "-9223372036854775808");
        Test_GenerateSqlLiteral_helper(typeMapping, long.MaxValue, "9223372036854775807");
    }

    [Fact]
    public virtual void SByte_literal_generated_correctly()
    {
        var typeMapping = new SByteTypeMapping("sbyte");

        Test_GenerateSqlLiteral_helper(typeMapping, sbyte.MinValue, "-128");
        Test_GenerateSqlLiteral_helper(typeMapping, sbyte.MaxValue, "127");
    }

    [Fact]
    public virtual void Short_literal_generated_correctly()
    {
        var typeMapping = new ShortTypeMapping("short");

        Test_GenerateSqlLiteral_helper(typeMapping, short.MinValue, "-32768");
        Test_GenerateSqlLiteral_helper(typeMapping, short.MaxValue, "32767");
    }

    [Fact]
    public virtual void String_literal_generated_correctly()
        => Test_GenerateSqlLiteral_helper(new StringTypeMapping("string", DbType.String), "Text", "'Text'");

    [Fact]
    public virtual void Timespan_literal_generated_correctly()
        => Test_GenerateSqlLiteral_helper(new TimeSpanTypeMapping("time"), new TimeSpan(0, 7, 14, 30, 123), "'07:14:30.1230000'");

    [Fact]
    public virtual void UInt_literal_generated_correctly()
    {
        var typeMapping = new UIntTypeMapping("uint");

        Test_GenerateSqlLiteral_helper(typeMapping, uint.MinValue, "0");
        Test_GenerateSqlLiteral_helper(typeMapping, uint.MaxValue, "4294967295");
    }

    [Fact]
    public virtual void ULong_literal_generated_correctly()
    {
        var typeMapping = new ULongTypeMapping("ulong");

        Test_GenerateSqlLiteral_helper(typeMapping, ulong.MinValue, "0");
        Test_GenerateSqlLiteral_helper(typeMapping, ulong.MaxValue, "18446744073709551615");
    }

    [Fact]
    public virtual void UShort_literal_generated_correctly()
    {
        var typeMapping = new UShortTypeMapping("ushort");

        Test_GenerateSqlLiteral_helper(typeMapping, ushort.MinValue, "0");
        Test_GenerateSqlLiteral_helper(typeMapping, ushort.MaxValue, "65535");
    }

    [Fact]
    public virtual void Double_value_comparer_handles_NaN()
    {
        var typeMapping = new DoubleTypeMapping("double precision");

        Assert.True(typeMapping.Comparer.Equals(3.0, 3.0));
        Assert.True(typeMapping.Comparer.Equals(double.NaN, double.NaN));
        Assert.False(typeMapping.Comparer.Equals(3.0, double.NaN));
    }

    [Fact]
    public virtual void Float_value_comparer_handles_NaN()
    {
        var typeMapping = new FloatTypeMapping("float");

        Assert.True(typeMapping.Comparer.Equals(3.0f, 3.0f));
        Assert.True(typeMapping.Comparer.Equals(float.NaN, float.NaN));
        Assert.False(typeMapping.Comparer.Equals(3.0f, float.NaN));
    }

    [Fact]
    public virtual void DateTimeOffset_value_comparer_behaves_correctly()
    {
        var typeMapping = new DateTimeOffsetTypeMapping("datetimeoffset");

        var same1 = new DateTimeOffset(2000, 1, 1, 12, 0, 0, TimeSpan.FromHours(0));
        var same2 = new DateTimeOffset(2000, 1, 1, 12, 0, 0, TimeSpan.FromHours(0));
        var different = new DateTimeOffset(2000, 1, 1, 13, 0, 0, TimeSpan.FromHours(1));

        // Note that a difference in offset results in inequality, unlike the .NET default comparison behavior
        Assert.False(typeMapping.Comparer.Equals(same1, different));
        Assert.True(typeMapping.Comparer.Equals(same1, same2));

        var parameters = new[] { Expression.Parameter(typeof(DateTimeOffset)), Expression.Parameter(typeof(DateTimeOffset)) };
        var equalsBody = typeMapping.Comparer.ExtractEqualsBody(parameters[0], parameters[1]);
        var equalsComparer = Expression.Lambda<Func<DateTimeOffset, DateTimeOffset, bool>>(equalsBody, parameters).Compile();

        Assert.False(equalsComparer(same1, different));
        Assert.True(equalsComparer(same1, same2));
    }

    [Fact]
    public virtual void Primary_key_type_mapping_is_picked_up_by_FK_without_going_through_store_type()
    {
        using var context = new FruityContext(ContextOptions);
        Assert.Same(
            context.Model.FindEntityType(typeof(Banana))!.FindProperty("Id")!.GetTypeMapping(),
            context.Model.FindEntityType(typeof(Kiwi))!.FindProperty("BananaId")!.GetTypeMapping());
    }

    private class FruityContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Banana> Bananas { get; set; } = null!;
        public DbSet<Kiwi> Kiwi { get; set; } = null!;
    }

    [Fact]
    public virtual void Primary_key_type_mapping_can_differ_from_FK()
    {
        using var context = new MismatchedFruityContext(ContextOptions);
        Assert.Equal(
            typeof(short),
            context.Model.FindEntityType(typeof(Banana))!.FindProperty("Id")!.GetTypeMapping().Converter!.ProviderClrType);
        Assert.Null(context.Model.FindEntityType(typeof(Kiwi))!.FindProperty("Id")!.GetTypeMapping().Converter);
    }

    private class MismatchedFruityContext(DbContextOptions options) : FruityContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<Banana>().Property(e => e.Id).HasConversion<short>();
            modelBuilder.Entity<Kiwi>().Property(e => e.Id).HasConversion<int>();
            modelBuilder.Entity<Kiwi>().HasOne(e => e.Banana).WithMany(e => e.Kiwis).HasForeignKey(e => e.Id);
        }
    }

    private class Banana
    {
        public int Id { get; set; }

        public ICollection<Kiwi> Kiwis { get; set; } = null!;
    }

    private class Kiwi
    {
        public int Id { get; set; }

        public int BananaId { get; set; }
        public Banana Banana { get; set; } = null!;
    }

    protected abstract DbContextOptions ContextOptions { get; }

    protected abstract DbCommand CreateTestCommand();
}
