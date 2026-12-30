// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

// ReSharper disable InconsistentNaming

namespace Microsoft.EntityFrameworkCore.Storage;

public class RelationalTypeMappingSourceTest : RelationalTypeMappingSourceTestBase
{
    [Fact]
    public void Does_simple_mapping_from_CLR_type()
        => Assert.Equal("default_int_mapping", GetTypeMapping(typeof(int)).StoreType);

    [Fact]
    public void Does_simple_mapping_from_nullable_CLR_type()
        => Assert.Equal("default_int_mapping", GetTypeMapping(typeof(int?)).StoreType);

    [Fact]
    public void Does_type_mapping_from_string_with_no_MaxLength()
    {
        var mapping = GetTypeMapping(typeof(string));

        Assert.Equal("just_string(max)", mapping.StoreType);
    }

    [Fact]
    public void Does_type_mapping_from_string_with_MaxLength()
    {
        var mapping = GetTypeMapping(typeof(string), maxLength: 666);

        Assert.Equal("just_string(666)", mapping.StoreType);
        Assert.Equal(666, mapping.Size);
    }

    [Fact]
    public void Does_type_mapping_from_string_with_MaxLength_greater_than_unbounded_max()
    {
        var mapping = GetTypeMapping(typeof(string), maxLength: 2020);

        Assert.Equal("just_string(2020)", mapping.StoreType);
        Assert.Equal(2020, mapping.Size);
    }

    [Fact]
    public void Does_type_mapping_from_btye_array_with_no_MaxLength()
    {
        var mapping = GetTypeMapping(typeof(byte[]));

        Assert.Equal("just_binary(max)", mapping.StoreType);
    }

    [Fact]
    public void Does_type_mapping_from_btye_array_with_MaxLength()
    {
        var mapping = GetTypeMapping(typeof(byte[]), maxLength: 777);

        Assert.Equal("just_binary(777)", mapping.StoreType);
        Assert.Equal(777, mapping.Size);
    }

    [Fact]
    public void Does_type_mapping_from_btye_array_greater_than_unbounded_max()
    {
        var mapping = GetTypeMapping(typeof(byte[]), maxLength: 2020);

        Assert.Equal("just_binary(2020)", mapping.StoreType);
    }

    [Fact]
    public void Does_simple_mapping_from_name()
        => Assert.Equal("int", GetTypeMapping(typeof(int), storeTypeName: "int").StoreType);

    [Fact]
    public void Does_default_mapping_for_unrecognized_store_type()
        => Assert.Equal("int", GetTypeMapping(typeof(int), storeTypeName: "int").StoreType);

    [Fact]
    public void Does_type_mapping_from_named_string_with_no_MaxLength()
    {
        var mapping = GetTypeMapping(typeof(string), storeTypeName: "some_string(max)");

        Assert.Equal("some_string(max)", mapping.StoreType);
    }

    [Fact]
    public void Does_type_mapping_from_named_string_with_MaxLength()
    {
        var mapping = GetTypeMapping(typeof(string), storeTypeName: "some_string(666)");

        Assert.Equal("(666)some_string", mapping.StoreType);
        Assert.Equal(666, mapping.Size);
    }

    [Fact]
    public void Does_type_mapping_from_named_binary_with_no_MaxLength()
    {
        var mapping = GetTypeMapping(typeof(byte[]), storeTypeName: "some_binary(max)");

        Assert.Equal("some_binary(max)", mapping.StoreType);
    }

    [Fact]
    public void Key_with_store_type_is_picked_up_by_FK()
    {
        var model = CreateModel();
        var mapper = CreateRelationalTypeMappingSource(model);

        Assert.Equal(
            "money",
            GetMapping(mapper, model.FindEntityType(typeof(MyType))!.FindProperty("Id")!).StoreType);

        Assert.Equal(
            "money",
            GetMapping(mapper, model.FindEntityType(typeof(MyRelatedType1))!.FindProperty("Relationship1Id")!).StoreType);
    }

    [Fact]
    public void Does_default_type_mapping_from_decimal()
    {
        var model = CreateModel();
        var mapper = CreateRelationalTypeMappingSource(model);

        Assert.Equal(
            "default_decimal_mapping",
            GetMapping(mapper, model.FindEntityType(typeof(MyPrecisionType))!.FindProperty("Id")!).StoreType);
    }

    [Fact]
    public void Does_type_mapping_from_decimal_with_precision_only()
    {
        var model = CreateModel();
        var mapper = CreateRelationalTypeMappingSource(model);

        Assert.Equal(
            "decimal_mapping(16)",
            GetMapping(mapper, model.FindEntityType(typeof(MyPrecisionType))!.FindProperty("PrecisionOnly")!).StoreType);
    }

    [Fact]
    public void Does_type_mapping_from_decimal_with_precision_and_scale()
    {
        var model = CreateModel();
        var mapper = CreateRelationalTypeMappingSource(model);

        Assert.Equal(
            "decimal_mapping(18,7)",
            GetMapping(mapper, model.FindEntityType(typeof(MyPrecisionType))!.FindProperty("PrecisionAndScale")!).StoreType);
    }

    [Fact]
    public void Does_type_mapping_from_string_with_configuration()
    {
        var mapping = GetTypeMapping(
            typeof(string),
            maxLength: 666,
            precision: 66,
            scale: 6,
            unicode: false,
            fixedLength: true,
            useConfiguration: true);

        Assert.Equal("ansi_string_fixed(666)", mapping.StoreType);
        Assert.Equal("ansi_string_fixed", mapping.StoreTypeNameBase);
        Assert.Equal(666, mapping.Size);
        Assert.Null(mapping.Precision);
        Assert.Null(mapping.Scale);
        Assert.False(mapping.IsUnicode);
        Assert.True(mapping.IsFixedLength);
    }

    [Fact]
    public void Does_type_mapping_from_string_type_with_configuration()
    {
        var mapping = GetTypeMapping(
            typeof(string),
            storeTypeName: "ansi_string_fixed(666)",
            useConfiguration: true);

        Assert.Equal("ansi_string_fixed(666)", mapping.StoreType);
        Assert.Equal("ansi_string_fixed", mapping.StoreTypeNameBase);
        Assert.Equal(666, mapping.Size);
        Assert.Null(mapping.Precision);
        Assert.Null(mapping.Scale);
        Assert.False(mapping.IsUnicode);
    }

    [Fact]
    public void Does_type_mapping_from_decimal_with_configuration()
    {
        var mapping = GetTypeMapping(
            typeof(decimal),
            maxLength: 666,
            precision: 66,
            scale: 6,
            unicode: false,
            fixedLength: true,
            useConfiguration: true);

        Assert.Equal("decimal_mapping(66,6)", mapping.StoreType);
        Assert.Equal("decimal_mapping", mapping.StoreTypeNameBase);
        Assert.Null(mapping.Size);
        Assert.Equal(66, mapping.Precision);
        Assert.Equal(6, mapping.Scale);
        Assert.False(mapping.IsUnicode);
        Assert.False(mapping.IsFixedLength);
    }

    [Fact]
    public void Does_type_mapping_from_decimal_type_with_configuration()
    {
        var mapping = GetTypeMapping(
            typeof(decimal),
            storeTypeName: "decimal_mapping(66,6)",
            useConfiguration: true);

        Assert.Equal("decimal_mapping(66,6)", mapping.StoreType);
        Assert.Equal("decimal_mapping", mapping.StoreTypeNameBase);
        Assert.Null(mapping.Size);
        Assert.Equal(66, mapping.Precision);
        Assert.Equal(6, mapping.Scale);
        Assert.False(mapping.IsUnicode);
        Assert.False(mapping.IsFixedLength);
    }

    [Fact]
    public void StoreTypeNameBase_is_trimmed()
    {
        var mapping = GetTypeMapping(
            typeof(string),
            storeTypeName: "ansi_string_fixed (666)",
            useConfiguration: true);

        Assert.Equal("ansi_string_fixed (666)", mapping.StoreType);
        Assert.Equal("ansi_string_fixed", mapping.StoreTypeNameBase);
        Assert.Equal(666, mapping.Size);
        Assert.False(mapping.IsUnicode);
        Assert.False(mapping.IsFixedLength);
    }

    protected override IRelationalTypeMappingSource CreateRelationalTypeMappingSource(IModel model)
        => new TestRelationalTypeMappingSource(
            TestServiceFactory.Instance.Create<TypeMappingSourceDependencies>(),
            TestServiceFactory.Instance.Create<RelationalTypeMappingSourceDependencies>());

    public RelationalTypeMapping GetMapping(Type type)
        => CreateRelationalTypeMappingSource(CreateModel()).FindMapping(type)!;

    public RelationalTypeMapping GetMapping(IProperty property)
        => CreateRelationalTypeMappingSource(CreateModel()).FindMapping(property)!;

    [Fact]
    public void String_key_with_max_fixed_length_is_picked_up_by_FK()
    {
        var model = CreateModel();
        var mapper = CreateRelationalTypeMappingSource(model);

        Assert.Equal(
            "just_string_fixed(200)",
            GetMapping(mapper, model.FindEntityType(typeof(MyRelatedType1))!.FindProperty("Id")!).StoreType);

        Assert.Equal(
            "just_string_fixed(200)",
            GetMapping(mapper, model.FindEntityType(typeof(MyRelatedType2))!.FindProperty("Relationship1Id")!).StoreType);
    }

    [Fact]
    public void Binary_key_with_max_fixed_length_is_picked_up_by_FK()
    {
        var model = CreateModel();
        var mapper = CreateRelationalTypeMappingSource(model);

        Assert.Equal(
            "just_binary_fixed(100)",
            GetMapping(mapper, model.FindEntityType(typeof(MyRelatedType2))!.FindProperty("Id")!).StoreType);

        Assert.Equal(
            "just_binary_fixed(100)",
            GetMapping(mapper, model.FindEntityType(typeof(MyRelatedType3))!.FindProperty("Relationship1Id")!).StoreType);
    }

    [Fact]
    public void String_key_with_unicode_is_picked_up_by_FK()
    {
        var model = CreateModel();
        var mapper = CreateRelationalTypeMappingSource(model);

        Assert.Equal(
            "ansi_string(900)",
            GetMapping(mapper, model.FindEntityType(typeof(MyRelatedType3))!.FindProperty("Id")!).StoreType);

        Assert.Equal(
            "ansi_string(900)",
            GetMapping(mapper, model.FindEntityType(typeof(MyRelatedType4))!.FindProperty("Relationship1Id")!).StoreType);
    }

    [Fact]
    public void Key_store_type_is_preferred_if_specified()
    {
        var model = CreateModel();
        var mapper = CreateRelationalTypeMappingSource(model);

        Assert.Equal(
            "money",
            GetMapping(mapper, model.FindEntityType(typeof(MyType))!.FindProperty("Id")!).StoreType);

        Assert.Equal(
            "decimal_mapping(6,1)",
            GetMapping(mapper, model.FindEntityType(typeof(MyRelatedType1))!.FindProperty("Relationship2Id")!).StoreType);
    }

    [Fact]
    public void String_FK_max_length_is_preferred_if_specified()
    {
        var model = CreateModel();
        var mapper = CreateRelationalTypeMappingSource(model);

        Assert.Equal(
            "just_string_fixed(200)",
            GetMapping(mapper, model.FindEntityType(typeof(MyRelatedType1))!.FindProperty("Id")!).StoreType);

        Assert.Equal(
            "just_string_fixed(787)",
            GetMapping(mapper, model.FindEntityType(typeof(MyRelatedType2))!.FindProperty("Relationship2Id")!).StoreType);
    }

    [Fact]
    public void Binary_FK_max_length_is_preferred_if_specified()
    {
        var model = CreateModel();
        var mapper = CreateRelationalTypeMappingSource(model);

        Assert.Equal(
            "just_binary_fixed(100)",
            GetMapping(mapper, model.FindEntityType(typeof(MyRelatedType2))!.FindProperty("Id")!).StoreType);

        Assert.Equal(
            "just_binary_fixed(767)",
            GetMapping(mapper, model.FindEntityType(typeof(MyRelatedType3))!.FindProperty("Relationship2Id")!).StoreType);
    }

    [Fact]
    public void String_FK_unicode_is_preferred_if_specified()
    {
        var model = CreateModel();
        var mapper = CreateRelationalTypeMappingSource(model);

        Assert.Equal(
            "ansi_string(900)",
            GetMapping(mapper, model.FindEntityType(typeof(MyRelatedType3))!.FindProperty("Id")!).StoreType);

        Assert.Equal(
            "just_string(450)",
            GetMapping(mapper, model.FindEntityType(typeof(MyRelatedType4))!.FindProperty("Relationship2Id")!).StoreType);
    }

    [Fact]
    public void DefaultTypeMapping_with_converter_uses_mapping_hints()
    {
        var model = CreateModelBuilder(c =>
        {
            c.DefaultTypeMapping<WrappedDecimal>()
                .HasConversion<WrappedDecimalConverter>();

            c.DefaultTypeMapping<WrappedString>()
                .HasConversion<WrappedStringConverter>();
        }).FinalizeModel();

        var mapper = CreateRelationalTypeMappingSource(model);

        var decimalMapping = mapper.FindMapping(typeof(WrappedDecimal), model)!;
        Assert.Equal(28, decimalMapping.Precision);
        Assert.Equal(0, decimalMapping.Scale);

        var stringMapping = mapper.FindMapping(typeof(WrappedString), model)!;
        Assert.Equal(40, stringMapping.Size);
        Assert.False(stringMapping.IsUnicode);
        Assert.True(stringMapping.IsFixedLength);

        var relationalInfo = new RelationalTypeMappingInfo(typeof(WrappedString), model.FindTypeMappingConfiguration(typeof(WrappedString))!);
        Assert.Equal(System.Data.DbType.AnsiStringFixedLength, relationalInfo.DbType);

        var coreInfo = new TypeMappingInfo(typeof(WrappedDecimal), model.FindTypeMappingConfiguration(typeof(WrappedDecimal))!);
        Assert.Equal(28, coreInfo.Precision);
        Assert.Equal(0, coreInfo.Scale);
    }

    [Fact]
    public void DefaultTypeMapping_explicit_facets_override_converter_mapping_hints()
    {
        var model = CreateModelBuilder(c =>
        {
            c.DefaultTypeMapping<WrappedDecimal>()
                .HasConversion<WrappedDecimalConverter>()
                .HasPrecision(10, 4);

            c.DefaultTypeMapping<WrappedString>()
                .HasConversion<WrappedStringConverter>()
                .HasMaxLength(20)
                .IsUnicode()
                .IsFixedLength(false);
        }).FinalizeModel();

        var mapper = CreateRelationalTypeMappingSource(model);

        var decimalMapping = mapper.FindMapping(typeof(WrappedDecimal), model)!;
        Assert.Equal(10, decimalMapping.Precision);
        Assert.Equal(4, decimalMapping.Scale);

        var stringMapping = mapper.FindMapping(typeof(WrappedString), model)!;
        Assert.Equal(20, stringMapping.Size);
        Assert.True(stringMapping.IsUnicode);
        Assert.False(stringMapping.IsFixedLength);
    }

    [Fact]
    public void DefaultTypeMapping_conversion_is_used_for_primitive_collection_elements()
    {
        var builder = CreateModelBuilder(c =>
        {
            c.DefaultTypeMapping<WrappedDecimal>().HasConversion<WrappedDecimalConverter>();
            c.DefaultTypeMapping<WrappedString>().HasConversion<WrappedStringConverter>();
            c.DefaultTypeMapping<DayOfWeek>().HasConversion<string>();
        });
        builder.Entity("Owner").Property<int>("Id");
        builder.Entity("Owner").PrimitiveCollection<List<WrappedDecimal>>("Decimals");
        builder.Entity("Owner").PrimitiveCollection<List<WrappedDecimal?>>("NullableDecimals");
        builder.Entity("Owner").PrimitiveCollection<WrappedString[]>("Strings");
        builder.Entity("Owner").PrimitiveCollection<List<DayOfWeek>>("Days");
        builder.Entity("Owner").Property<List<DayOfWeek>>("DaysProperty");
        var model = builder.FinalizeModel();

        var decimalMapping = GetElementMapping("Decimals");
        Assert.IsType<WrappedDecimalConverter>(decimalMapping.Converter);
        Assert.Equal(28, decimalMapping.Precision);
        Assert.Equal(0, decimalMapping.Scale);
        Assert.IsType<WrappedDecimalConverter>(GetElementMapping("NullableDecimals").Converter);

        var stringMapping = GetElementMapping("Strings");
        Assert.IsType<WrappedStringConverter>(stringMapping.Converter);
        Assert.Equal(40, stringMapping.Size);
        Assert.False(stringMapping.IsUnicode);
        Assert.True(stringMapping.IsFixedLength);

        Assert.Equal(typeof(string), GetElementMapping("Days").Converter!.ProviderClrType);
        foreach (var name in new[] { "Days", "DaysProperty" })
        {
            Assert.Equal(
                """["Monday"]""",
                model.FindEntityType("Owner")!.FindProperty(name)!.GetTypeMapping().JsonValueReaderWriter!
                    .ToJsonString(new List<DayOfWeek> { DayOfWeek.Monday }, context: null));
        }

        return;

        RelationalTypeMapping GetElementMapping(string propertyName)
            => (RelationalTypeMapping)model.FindEntityType("Owner")!.FindProperty(propertyName)!.GetElementType()!.GetTypeMapping();
    }

    [Fact]
    public void Element_conversion_overrides_DefaultTypeMapping_conversion()
    {
        var builder = CreateModelBuilder(c =>
        {
            c.DefaultTypeMapping<WrappedString>().HasConversion<WrappedStringConverter>();
            c.DefaultTypeMapping<DayOfWeek>().HasConversion(typeof(EnumToStringConverter<DayOfWeek>));
        });
        builder.Entity("Owner").Property<int>("Id");
        builder.Entity("Owner").PrimitiveCollection<List<WrappedString>>("Strings")
            .ElementType().HasConversion<UnhintedWrappedStringConverter>();
        builder.Entity("Owner").PrimitiveCollection<List<DayOfWeek>>("Days").ElementType().HasConversion<long>();
        var entityType = builder.FinalizeModel().FindEntityType("Owner")!;

        var stringMapping = entityType.FindProperty("Strings")!.GetElementType()!.GetTypeMapping();
        Assert.IsType<UnhintedWrappedStringConverter>(stringMapping.Converter);
        Assert.Null(((RelationalTypeMapping)stringMapping).Size);

        Assert.Equal(
            typeof(long), entityType.FindProperty("Days")!.GetElementType()!.GetTypeMapping().Converter!.ProviderClrType);
    }

    private readonly record struct WrappedDecimal(decimal Value);

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void JSON_reader_writer_default_applies_to_converted_elements(bool defaultConversion, bool asProperty)
        => AssertConvertedElements(
            """["42"]""", asProperty, c =>
            {
                var defaults = c.DefaultTypeMapping<WrappedInt>().HasJsonValueReaderWriter<JsonInt32AsStringReaderWriter>();
                if (defaultConversion)
                {
                    defaults.HasConversion<WrappedIntConverter>();
                }
            });

    [Theory, InlineData(false), InlineData(true)]
    public void Defaults_for_provider_type_do_not_apply_to_converted_elements(bool asProperty)
        => AssertConvertedElements("[42]", asProperty, c => c.DefaultTypeMapping<int>().HasConversion<string>());

    private void AssertConvertedElements(string expected, bool asProperty, Action<ModelConfigurationBuilder> configureDefaults)
    {
        var builder = CreateModelBuilder(c =>
        {
            c.Properties<WrappedInt>().HaveConversion<WrappedIntConverter>();
            configureDefaults(c);
        });
        builder.Entity<WrappedIntOwner>(b =>
        {
            if (asProperty)
            {
                b.Property(e => e.Values);
            }
        });

        var property = builder.FinalizeModel().FindEntityType(typeof(WrappedIntOwner))!.FindProperty(nameof(WrappedIntOwner.Values))!;

        Assert.Equal(!asProperty, property.IsPrimitiveCollection);
        Assert.Equal(expected, property.GetTypeMapping().Converter!.ConvertToProvider(new List<WrappedInt> { new(42) }, null));
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Element_conversion_is_not_used_for_collection_type_with_converter_from_selector(bool defaultConversion)
    {
        var builder = FakeRelationalTestHelpers.Instance.CreateConventionBuilder(
            configureConventions: c =>
            {
                if (defaultConversion)
                {
                    c.DefaultTypeMapping<WrappedInt>().HasConversion<WrappedIntConverter>();
                }
                else
                {
                    c.Properties<WrappedInt>().HaveConversion<WrappedIntConverter>();
                }
            },
            addServices: s => s.AddSingleton<IValueConverterSelector, WrappedIntsConverterSelector>());
        builder.Entity("Owner").Property<int>("Id");
        builder.Entity("Owner").Property<WrappedInts>("Values");

        var mapping = builder.FinalizeModel().FindEntityType("Owner")!.FindProperty("Values")!.GetTypeMapping();

        Assert.Equal("1;2", mapping.Converter!.ConvertToProvider(new WrappedInts { new(1), new(2) }, null));
    }

    private class WrappedInts : List<WrappedInt>;

    private class WrappedIntsConverter() : ValueConverter<WrappedInts, string>(
        v => string.Join(";", v.Select(i => i.Value)),
        v => new WrappedInts());

    private class WrappedIntsConverterSelector(ValueConverterSelectorDependencies dependencies) : ValueConverterSelector(dependencies)
    {
        public override IEnumerable<ValueConverterInfo> Select(Type modelClrType, Type? providerClrType = null)
            => modelClrType == typeof(WrappedInts)
                ? [new(modelClrType, typeof(string), _ => new WrappedIntsConverter())]
                : base.Select(modelClrType, providerClrType);
    }

    private readonly record struct WrappedInt(int Value);

    private class WrappedIntConverter() : ValueConverter<WrappedInt, int>(v => v.Value, v => new WrappedInt(v));

    private class WrappedIntOwner
    {
        public int Id { get; set; }
        public List<WrappedInt> Values { get; set; } = [];
    }

    private readonly record struct WrappedString(string Value);

    private class WrappedDecimalConverter()
        : ValueConverter<WrappedDecimal, decimal>(
            v => v.Value,
            v => new WrappedDecimal(v),
            new ConverterMappingHints(precision: 28, scale: 0));

    private class WrappedStringConverter()
        : ValueConverter<WrappedString, string>(
            v => v.Value,
            v => new WrappedString(v),
            new RelationalConverterMappingHints(size: 40, unicode: false, fixedLength: true, dbType: System.Data.DbType.AnsiStringFixedLength));

    private class UnhintedWrappedStringConverter()
        : ValueConverter<WrappedString, string>(v => v.Value, v => new WrappedString(v));

    public static RelationalTypeMapping GetMapping(
        IRelationalTypeMappingSource typeMappingSource,
        IProperty property)
        => typeMappingSource.FindMapping(property)!;

    protected override ModelBuilder CreateModelBuilder(Action<ModelConfigurationBuilder>? configureConventions = null)
        => FakeRelationalTestHelpers.Instance.CreateConventionBuilder(configureConventions: configureConventions);
}
