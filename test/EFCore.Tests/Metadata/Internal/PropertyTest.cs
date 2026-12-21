// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

// ReSharper disable UnassignedGetOnlyAutoProperty
// ReSharper disable UnusedMember.Local
// ReSharper disable MemberCanBePrivate.Local
// ReSharper disable UnusedAutoPropertyAccessor.Local
// ReSharper disable InconsistentNaming

using System.Text.Json;
using Microsoft.EntityFrameworkCore.Storage.Json;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Microsoft.EntityFrameworkCore.Metadata.Internal;

public class PropertyTest
{
    [Fact]
    public void Throws_when_model_is_readonly()
    {
        var model = CreateModel();

        var entityType = model.AddEntityType(typeof(object));
        var property = entityType.AddProperty("Kake", typeof(string));

        model.FinalizeModel();

        Assert.Equal(
            CoreStrings.ModelReadOnly,
            Assert.Throws<InvalidOperationException>(() => entityType.AddProperty("Kuke", typeof(string))).Message);

        Assert.Equal(
            CoreStrings.ModelReadOnly,
            Assert.Throws<InvalidOperationException>(() => entityType.RemoveProperty(property)).Message);

        Assert.Equal(
            CoreStrings.ModelReadOnly,
            Assert.Throws<InvalidOperationException>(() => property.IsNullable = false).Message);

        Assert.Equal(
            CoreStrings.ModelReadOnly,
            Assert.Throws<InvalidOperationException>(() => property.IsConcurrencyToken = false).Message);

        Assert.Equal(
            CoreStrings.ModelReadOnly,
            Assert.Throws<InvalidOperationException>(() => property.ValueGenerated = ValueGenerated.OnAddOrUpdate).Message);

        Assert.Equal(
            CoreStrings.ModelReadOnly,
            Assert.Throws<InvalidOperationException>(() => property.SetAfterSaveBehavior(PropertySaveBehavior.Throw)).Message);

        Assert.Equal(
            CoreStrings.ModelReadOnly,
            Assert.Throws<InvalidOperationException>(() => property.SetBeforeSaveBehavior(PropertySaveBehavior.Throw)).Message);

        Assert.Equal(
            CoreStrings.ModelReadOnly,
            Assert.Throws<InvalidOperationException>(() => property.SetField(null)).Message);

        Assert.Equal(
            CoreStrings.ModelReadOnly,
            Assert.Throws<InvalidOperationException>(() => property.SetIsUnicode(null)).Message);

        Assert.Equal(
            CoreStrings.ModelReadOnly,
            Assert.Throws<InvalidOperationException>(() => property.SetMaxLength(null)).Message);

        Assert.Equal(
            CoreStrings.ModelReadOnly,
            Assert.Throws<InvalidOperationException>(() => property.SetPrecision(null)).Message);

        Assert.Equal(
            CoreStrings.ModelReadOnly,
            Assert.Throws<InvalidOperationException>(() => property.SetScale(null)).Message);

        Assert.Equal(
            CoreStrings.ModelReadOnly,
            Assert.Throws<InvalidOperationException>(() => property.SetPropertyAccessMode(null)).Message);

        Assert.Equal(
            CoreStrings.ModelReadOnly,
            Assert.Throws<InvalidOperationException>(() => property.SetProviderClrType(null)).Message);

        Assert.Equal(
            CoreStrings.ModelReadOnly,
            Assert.Throws<InvalidOperationException>(() => property.SetValueComparer((ValueComparer?)null)).Message);

        Assert.Equal(
            CoreStrings.ModelReadOnly,
            Assert.Throws<InvalidOperationException>(() => property.SetValueComparer((Type?)null)).Message);

        Assert.Equal(
            CoreStrings.ModelReadOnly,
            Assert.Throws<InvalidOperationException>(() => property.SetValueConverter((ValueConverter?)null)).Message);

        Assert.Equal(
            CoreStrings.ModelReadOnly,
            Assert.Throws<InvalidOperationException>(() => property.SetValueConverter((Type?)null)).Message);

        Assert.Equal(
            CoreStrings.ModelReadOnly,
            Assert.Throws<InvalidOperationException>(() => property.SetValueGeneratorFactory((Type?)null)).Message);
    }

    [Fact]
    public void Can_set_ClrType()
    {
        var entityType = CreateModel().AddEntityType(typeof(object));
        var property = entityType.AddProperty("Kake", typeof(string));

        Assert.Equal(typeof(string), property.ClrType);
    }

    [Fact]
    public void Default_nullability_of_property_is_based_on_nullability_of_CLR_type()
    {
        var entityType = CreateModel().AddEntityType(typeof(object));
        var stringProperty = entityType.AddProperty("stringName", typeof(string));
        var nullableIntProperty = entityType.AddProperty("nullableIntName", typeof(int?));
        var intProperty = entityType.AddProperty("intName", typeof(int));

        Assert.True(stringProperty.IsNullable);
        Assert.True(nullableIntProperty.IsNullable);
        Assert.False(intProperty.IsNullable);
    }

    [Fact]
    public void Property_nullability_can_be_mutated()
    {
        var entityType = CreateModel().AddEntityType(typeof(object));
        var stringProperty = entityType.AddProperty("Name", typeof(string));
        var intProperty = entityType.AddProperty("Id", typeof(int));

        stringProperty.IsNullable = false;
        Assert.False(stringProperty.IsNullable);
        Assert.False(intProperty.IsNullable);

        stringProperty.IsNullable = true;
        intProperty.IsNullable = false;
        Assert.True(stringProperty.IsNullable);
        Assert.False(intProperty.IsNullable);
    }

    [Fact]
    public void Adding_a_nullable_property_to_a_key_throws()
    {
        var entityType = CreateModel().AddEntityType(typeof(object));
        var stringProperty = entityType.AddProperty("Name", typeof(string));

        stringProperty.IsNullable = true;
        Assert.True(stringProperty.IsNullable);

        Assert.Equal(
            CoreStrings.NullableKey(typeof(object).DisplayName(), stringProperty.Name),
            Assert.Throws<InvalidOperationException>(() => entityType.AddKey(stringProperty)).Message);
    }

    [Fact]
    public void Properties_with_non_nullable_types_cannot_be_made_nullable()
    {
        var entityType = CreateModel().AddEntityType(typeof(object));
        var intProperty = entityType.AddProperty("Name", typeof(int));

        Assert.Equal(
            CoreStrings.CannotBeNullable("Name", "object", "int"),
            Assert.Throws<InvalidOperationException>(() => intProperty.IsNullable = true).Message);
    }

    [Fact]
    public void Properties_which_are_part_of_primary_key_cannot_be_made_nullable()
    {
        var entityType = CreateModel().AddEntityType(typeof(object));
        var stringProperty = entityType.AddProperty("Name", typeof(string));
        stringProperty.IsNullable = false;
        entityType.SetPrimaryKey(stringProperty);

        Assert.Equal(
            CoreStrings.CannotBeNullablePK("Name", "object"),
            Assert.Throws<InvalidOperationException>(() => stringProperty.IsNullable = true).Message);
    }

    [Fact]
    public void UnderlyingType_returns_correct_underlying_type()
    {
        var entityType = CreateModel().AddEntityType(typeof(Entity));
        var property1 = entityType.AddProperty("Id", typeof(int?));
        Assert.Equal(typeof(int), property1.ClrType.UnwrapNullableType());
    }

    [Fact]
    public void IsShadowProperty_is_set()
    {
        var entityType = CreateModel().AddEntityType(typeof(Entity));
        var property = entityType.AddProperty(nameof(Entity.Name), typeof(string));

        Assert.False(property.IsShadowProperty());
    }

    [Fact]
    public void Property_does_not_use_ValueGenerated_by_default()
    {
        var entityType = CreateModel().AddEntityType(typeof(Entity));
        var property = entityType.AddProperty("Name", typeof(string));

        Assert.Equal(ValueGenerated.Never, property.ValueGenerated);
    }

    [Fact]
    public void Can_mark_property_as_using_ValueGenerated()
    {
        var entityType = CreateModel().AddEntityType(typeof(Entity));
        var property = entityType.AddProperty("Name", typeof(string));

        property.ValueGenerated = ValueGenerated.OnAddOrUpdate;
        Assert.Equal(ValueGenerated.OnAddOrUpdate, property.ValueGenerated);

        property.ValueGenerated = ValueGenerated.Never;
        Assert.Equal(ValueGenerated.Never, property.ValueGenerated);
    }

    [Fact]
    public void Property_is_auto_loaded_by_default()
    {
        var entityType = CreateModel().AddEntityType(typeof(Entity));
        var property = entityType.AddProperty("Name", typeof(string));

        Assert.True(property.IsAutoLoaded);
    }

    [Fact]
    public void Can_mark_property_as_not_auto_loaded()
    {
        var entityType = CreateModel().AddEntityType(typeof(Entity));
        var property = entityType.AddProperty("Name", typeof(string));

        property.IsAutoLoaded = false;
        Assert.False(property.IsAutoLoaded);

        property.IsAutoLoaded = true;
        Assert.True(property.IsAutoLoaded);
    }

    [Fact]
    public void Property_is_not_concurrency_token_by_default()
    {
        var entityType = CreateModel().AddEntityType(typeof(Entity));
        var property = entityType.AddProperty("Name", typeof(string));

        Assert.False(property.IsConcurrencyToken);
    }

    [Fact]
    public void Can_mark_property_as_concurrency_token()
    {
        var entityType = CreateModel().AddEntityType(typeof(Entity));
        var property = entityType.AddProperty("Name", typeof(string));

        property.IsConcurrencyToken = true;
        Assert.True(property.IsConcurrencyToken);

        property.IsConcurrencyToken = false;
        Assert.False(property.IsConcurrencyToken);
    }

    [Fact]
    public void Throws_when_ValueGeneratorFactory_is_invalid()
    {
        var model = CreateModel();

        var entityType = model.AddEntityType(typeof(object));
        var property = entityType.AddProperty("Kake", typeof(string));

        Assert.Equal(
            CoreStrings.BadValueGeneratorType(nameof(NonDerivedValueGeneratorFactory), nameof(ValueGeneratorFactory)),
            Assert.Throws<InvalidOperationException>(() =>
                property.SetValueGeneratorFactory(typeof(NonDerivedValueGeneratorFactory))).Message);

        Assert.Equal(
            CoreStrings.CannotCreateValueGenerator(nameof(AbstractValueGeneratorFactory), "SetValueGeneratorFactory"),
            Assert.Throws<InvalidOperationException>(() =>
                property.SetValueGeneratorFactory(typeof(AbstractValueGeneratorFactory))).Message);

        Assert.Equal(
            CoreStrings.CannotCreateValueGenerator(nameof(StaticValueGeneratorFactory), "SetValueGeneratorFactory"),
            Assert.Throws<InvalidOperationException>(() =>
                property.SetValueGeneratorFactory(typeof(StaticValueGeneratorFactory))).Message);

        Assert.Equal(
            CoreStrings.CannotCreateValueGenerator(nameof(PrivateValueGeneratorFactory), "SetValueGeneratorFactory"),
            Assert.Throws<InvalidOperationException>(() =>
                property.SetValueGeneratorFactory(typeof(PrivateValueGeneratorFactory))).Message);

        Assert.Equal(
            CoreStrings.CannotCreateValueGenerator(nameof(NonParameterlessValueGeneratorFactory), "SetValueGeneratorFactory"),
            Assert.Throws<InvalidOperationException>(() =>
                property.SetValueGeneratorFactory(typeof(NonParameterlessValueGeneratorFactory))).Message);
    }

    private class NonDerivedValueGeneratorFactory
    {
        public ValueGenerator Create(IProperty property, ITypeBase typeBase)
            => null!;
    }

    private abstract class AbstractValueGeneratorFactory : ValueGeneratorFactory
    {
        public override ValueGenerator Create(IProperty property, ITypeBase typeBase)
            => null!;
    }

    private class StaticValueGeneratorFactory : ValueGeneratorFactory
    {
        private StaticValueGeneratorFactory()
        {
        }

        public override ValueGenerator Create(IProperty property, ITypeBase typeBase)
            => null!;
    }

    private class PrivateValueGeneratorFactory : ValueGeneratorFactory
    {
        private PrivateValueGeneratorFactory()
        {
        }

        public override ValueGenerator Create(IProperty property, ITypeBase typeBase)
            => null!;
    }

#pragma warning disable CS9113 // Parameter '_' is unread
    private class NonParameterlessValueGeneratorFactory(object _) : ValueGeneratorFactory
#pragma warning restore CS9113
    {
        public override ValueGenerator Create(IProperty property, ITypeBase typeBase)
            => null!;
    }

    [Fact]
    public void Throws_when_ValueConverter_type_is_invalid()
    {
        var model = CreateModel();

        var entityType = model.AddEntityType(typeof(object));
        var property = entityType.AddProperty("Kake", typeof(string));

        Assert.Equal(
            CoreStrings.BadValueConverterType(nameof(NonDerivedValueConverter), nameof(ValueConverter)),
            Assert.Throws<InvalidOperationException>(() =>
                property.SetValueConverter(typeof(NonDerivedValueConverter))).Message);

        Assert.Equal(
            CoreStrings.CannotCreateValueConverter(nameof(AbstractValueConverter), "HasConversion"),
            Assert.Throws<InvalidOperationException>(() =>
                property.SetValueConverter(typeof(AbstractValueConverter))).Message);

        Assert.Equal(
            CoreStrings.CannotCreateValueConverter(nameof(StaticValueConverter), "HasConversion"),
            Assert.Throws<InvalidOperationException>(() =>
                property.SetValueConverter(typeof(StaticValueConverter))).Message);

        Assert.Equal(
            CoreStrings.CannotCreateValueConverter(nameof(PrivateValueConverter), "HasConversion"),
            Assert.Throws<InvalidOperationException>(() =>
                property.SetValueConverter(typeof(PrivateValueConverter))).Message);

        Assert.Equal(
            CoreStrings.CannotCreateValueConverter(nameof(NonParameterlessValueConverter), "HasConversion"),
            Assert.Throws<InvalidOperationException>(() =>
                property.SetValueConverter(typeof(NonParameterlessValueConverter))).Message);
    }

    private class NonDerivedValueConverter;

    private abstract class AbstractValueConverter : StringToBoolConverter;

    private class StaticValueConverter : StringToBoolConverter
    {
        private StaticValueConverter()
        {
        }
    }

    private class PrivateValueConverter : StringToBoolConverter
    {
        private PrivateValueConverter()
        {
        }
    }

    private class NonParameterlessValueConverter(ConverterMappingHints? mappingHints = null) : StringToBoolConverter(mappingHints);

    [Fact]
    public void Throws_when_ValueComparer_type_is_invalid()
    {
        var model = CreateModel();

        var entityType = model.AddEntityType(typeof(object));
        var property = entityType.AddProperty("Kake", typeof(string));

        Assert.Equal(
            CoreStrings.BadValueComparerType(nameof(NonDerivedValueComparer), nameof(ValueComparer)),
            Assert.Throws<InvalidOperationException>(() =>
                property.SetValueComparer(typeof(NonDerivedValueComparer))).Message);

        Assert.Equal(
            CoreStrings.CannotCreateValueComparer(nameof(AbstractValueComparer), "HasConversion"),
            Assert.Throws<InvalidOperationException>(() =>
                property.SetValueComparer(typeof(AbstractValueComparer))).Message);

        Assert.Equal(
            CoreStrings.CannotCreateValueComparer(nameof(StaticValueComparer), "HasConversion"),
            Assert.Throws<InvalidOperationException>(() =>
                property.SetValueComparer(typeof(StaticValueComparer))).Message);

        Assert.Equal(
            CoreStrings.CannotCreateValueComparer(nameof(PrivateValueComparer), "HasConversion"),
            Assert.Throws<InvalidOperationException>(() =>
                property.SetValueComparer(typeof(PrivateValueComparer))).Message);

        Assert.Equal(
            CoreStrings.CannotCreateValueComparer(nameof(NonParameterlessValueComparer), "HasConversion"),
            Assert.Throws<InvalidOperationException>(() =>
                property.SetValueComparer(typeof(NonParameterlessValueComparer))).Message);
    }

    private class NonDerivedValueComparer;

    private abstract class AbstractValueComparer() : ValueComparer<string>(false);

    private class StaticValueComparer : ValueComparer<string>
    {
        private StaticValueComparer()
            : base(false)
        {
        }
    }

    private class PrivateValueComparer : ValueComparer<string>
    {
        private PrivateValueComparer()
            : base(false)
        {
        }
    }

    private class NonParameterlessValueComparer(bool favorStructuralComparison) : ValueComparer<string>(favorStructuralComparison);

    [Theory, InlineData(typeof(SimpleJasonValueReaderWriter)), InlineData(typeof(JasonValueReaderWriterWithPrivateInstance)),
     InlineData(typeof(JasonValueReaderWriterWithBadInstance))]
    public void Caches_instance_of_JsonValueReaderWriter_using_constructor(Type type)
    {
        var model = CreateModel();
        var entityType = model.AddEntityType(typeof(object));
        var property = entityType.AddProperty("Kake", typeof(string));
        property.SetJsonValueReaderWriterType(type);

        var instance1 = property.GetJsonValueReaderWriter();
        var instance2 = property.GetJsonValueReaderWriter();
        Assert.IsType(type, instance1);
        Assert.Same(instance1, instance2);
        Assert.Same(instance1, JsonValueReaderWriter.CreateFromType(type));
    }

    [Theory, InlineData(typeof(SimpleJasonValueReaderWriterWithInstance)),
     InlineData(typeof(SimpleJasonValueReaderWriterWithInstanceAndPrivateConstructor))]
    public void Creates_instance_of_JsonValueReaderWriter_using_instance(Type type)
    {
        var model = CreateModel();
        var entityType = model.AddEntityType(typeof(object));
        var property = entityType.AddProperty("Kake", typeof(string));
        property.SetJsonValueReaderWriterType(type);

        var instance1 = property.GetJsonValueReaderWriter();
        var instance2 = property.GetJsonValueReaderWriter();
        Assert.NotNull(instance1);
        Assert.Same(instance1, instance2);
    }

    [Fact]
    public void JsonValueReaderWriter_factory_returns_null_for_null_type()
        => Assert.Null(JsonValueReaderWriter.CreateFromType(null));

    [Fact]
    public void JsonValueReaderWriter_factory_caches_null_instance()
    {
        Assert.Null(JsonValueReaderWriter.CreateFromType(typeof(JsonValueReaderWriterWithNullInstance)));
        Assert.Null(JsonValueReaderWriter.CreateFromType(typeof(JsonValueReaderWriterWithNullInstance)));
        Assert.Equal(1, JsonValueReaderWriterWithNullInstance.AccessCount);
    }

    [Fact]
    public void JsonValueReaderWriter_factory_returns_same_instance_across_threads()
    {
        var instances = new JsonValueReaderWriter?[32];
        Parallel.For(
            0, instances.Length,
            i => instances[i] = JsonValueReaderWriter.CreateFromType(typeof(SimpleJasonValueReaderWriter)));

        var readerWriter = Assert.IsType<SimpleJasonValueReaderWriter>(instances[0]);
        Assert.All(instances, instance => Assert.Same(readerWriter, instance));
    }

    [Theory, InlineData(typeof(NonDerivedJsonValueReaderWriter)), InlineData(typeof(NonGenericJsonValueReaderWriter))]
    public void Throws_when_JsonValueReaderWriter_type_is_invalid(Type type)
    {
        var model = CreateModel();
        var entityType = model.AddEntityType(typeof(object));
        var property = entityType.AddProperty("Kake", typeof(string));

        Assert.Equal(
            CoreStrings.BadJsonValueReaderWriterType(type.ShortDisplayName()),
            Assert.Throws<InvalidOperationException>(() =>
                property.SetJsonValueReaderWriterType(type)).Message);
    }

    [Theory, InlineData(typeof(AbstractJasonValueReaderWriter)), InlineData(typeof(NonParameterlessJsonValueReaderWriter)),
     InlineData(typeof(PrivateJasonValueReaderWriter))]
    public void Throws_when_JsonValueReaderWriter_instance_cannot_be_created(Type type)
    {
        var model = CreateModel();
        var entityType = model.AddEntityType(typeof(object));
        var property = entityType.AddProperty("Kake", typeof(string));
        property.SetJsonValueReaderWriterType(type);

        Assert.Equal(
            CoreStrings.CannotCreateJsonValueReaderWriter(type.ShortDisplayName()),
            Assert.Throws<InvalidOperationException>(() => property.GetJsonValueReaderWriter()).Message);
    }

    [Fact]
    public void Property_reader_writer_cache_respects_configuration_changes()
    {
        var model = CreateModel();
        var property = model.AddEntityType(typeof(object)).AddProperty("Value", typeof(string));
        property.SetJsonValueReaderWriterType(typeof(SimpleJasonValueReaderWriter));
        var readerWriter = Assert.IsType<SimpleJasonValueReaderWriter>(property.GetJsonValueReaderWriter());
        property.SetJsonValueReaderWriterType(typeof(JsonStringReaderWriter));
        Assert.Same(JsonStringReaderWriter.Instance, property.GetJsonValueReaderWriter());
        property.SetJsonValueReaderWriterType(null);
        Assert.Null(property.GetJsonValueReaderWriter());

        property.SetJsonValueReaderWriterType(typeof(SimpleJasonValueReaderWriter));
        model.FinalizeModel();

        Assert.Same(readerWriter, property.GetJsonValueReaderWriter());
    }

    [Fact]
    public void Element_reader_writer_cache_respects_configuration_changes()
    {
        var model = CreateModel();
        var element = model.AddEntityType(typeof(object)).AddPrimitiveCollection("Values", typeof(List<string>), typeof(string))
            .GetElementType()!;
        element.SetJsonValueReaderWriterType(typeof(SimpleJasonValueReaderWriter));
        var readerWriter = Assert.IsType<SimpleJasonValueReaderWriter>(element.GetJsonValueReaderWriter());
        element.SetJsonValueReaderWriterType(typeof(JsonStringReaderWriter));
        Assert.Same(JsonStringReaderWriter.Instance, element.GetJsonValueReaderWriter());
        element.SetJsonValueReaderWriterType(null);
        Assert.Null(element.GetJsonValueReaderWriter());

        element.SetJsonValueReaderWriterType(typeof(SimpleJasonValueReaderWriter));
        model.FinalizeModel();

        Assert.Same(readerWriter, element.GetJsonValueReaderWriter());
        Assert.Same(readerWriter, new TypeMappingInfo((IElementType)element).JsonValueReaderWriter);
    }

    [Fact]
    public void Runtime_element_reader_writer_is_used_without_type_annotation()
    {
        var property = new RuntimeModel(skipDetectChanges: false, modelId: Guid.Empty, entityTypeCount: 1, typeConfigurationCount: 0)
            .AddEntityType("Entity", typeof(object)).AddProperty("Values", typeof(List<string>));
        var readerWriter = new SimpleJasonValueReaderWriter();
        var mapping = new InMemory.Storage.Internal.InMemoryTypeMapping(typeof(string), jsonValueReaderWriter: JsonStringReaderWriter.Instance);
        var element = property.SetElementType(typeof(string), jsonValueReaderWriter: readerWriter, typeMapping: mapping);

        Assert.Null(element[CoreAnnotationNames.JsonValueReaderWriterType]);
        Assert.Same(readerWriter, element.GetJsonValueReaderWriter());
        Assert.Same(readerWriter, new TypeMappingInfo(element).JsonValueReaderWriter);
    }

    [Fact]
    public void Runtime_element_mapping_reader_does_not_override_configured_model_default()
    {
        var model = new RuntimeModel(skipDetectChanges: false, modelId: Guid.Empty, entityTypeCount: 1, typeConfigurationCount: 1);
        var configuration = model.AddTypeMappingConfiguration(typeof(string), jsonValueReaderWriterType: typeof(SimpleJasonValueReaderWriter));
        var property = model.AddEntityType("Entity", typeof(object)).AddProperty("Values", typeof(List<string>));
        var mapping = new InMemory.Storage.Internal.InMemoryTypeMapping(typeof(string), jsonValueReaderWriter: JsonStringReaderWriter.Instance);
        var element = property.SetElementType(typeof(string), typeMapping: mapping);

        Assert.Same(JsonStringReaderWriter.Instance, element.GetJsonValueReaderWriter());
        Assert.Same(JsonStringReaderWriter.Instance, element.TypeMapping.JsonValueReaderWriter);
        Assert.IsType<SimpleJasonValueReaderWriter>(new TypeMappingInfo(element).JsonValueReaderWriter);
        Assert.IsType<SimpleJasonValueReaderWriter>(new TypeMappingInfo(typeof(string), configuration).JsonValueReaderWriter);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Convention_created_runtime_element_does_not_compose_converter_twice(bool configuredReader)
    {
        var builder = InMemoryTestHelpers.Instance.CreateConventionBuilder();
        builder.Entity("Entity").Property<int>("Id");
        var elementBuilder = builder.Entity("Entity").PrimitiveCollection<List<int>>("Values").ElementType()
            .HasConversion(new ValueConverter<int, int>(v => v * 10, v => v / 10));
        if (configuredReader)
        {
            elementBuilder.HasJsonValueReaderWriter<JsonInt32ReaderWriter>();
        }

        var model = builder.FinalizeModel(skipValidation: true);
        var element = model.FindEntityType("Entity")!.FindProperty("Values")!.GetElementType()!;
        var mapping = model.GetModelDependencies().TypeMappingSource.FindMapping(element)!;

        Assert.Equal("430", mapping.JsonValueReaderWriter!.ToJsonString(43, context: null));
        Assert.Equal(43, mapping.JsonValueReaderWriter.FromJsonString("430"));
    }

    [Fact]
    public void Clearing_element_reader_writer_restores_default_without_reusing_previous_mapping()
    {
        var builder = InMemoryTestHelpers.Instance.CreateConventionBuilder(
            configureConventions: c => c.DefaultTypeMapping<int>().HasJsonValueReaderWriter<JsonInt32ReaderWriter>());
        var element = builder.Entity<Customer>().PrimitiveCollection(e => e.Numbers).ElementType();
        element.HasJsonValueReaderWriter<JsonStringReaderWriter>();
        var metadata = (ElementType)element.Metadata;
        metadata.SetTypeMapping(
            new InMemory.Storage.Internal.InMemoryTypeMapping(typeof(int), jsonValueReaderWriter: JsonStringReaderWriter.Instance),
            ConfigurationSource.Explicit);

        element.HasJsonValueReaderWriter(null);

        Assert.Null(metadata[CoreAnnotationNames.JsonValueReaderWriterType]);
        Assert.Same(JsonInt32ReaderWriter.Instance, new TypeMappingInfo(metadata).JsonValueReaderWriter);
    }

    [Fact]
    public void Can_set_element_type_for_primitive_collection()
    {
        var model = CreateModel();
        var entityType = model.AddEntityType(typeof(object));
        var property = entityType.AddPrimitiveCollection("Random", typeof(IList<int>), typeof(int));

        Assert.Equal(typeof(int), property.GetElementType()!.ClrType);
        Assert.True(property.IsPrimitiveCollection);
    }

    [Fact]
    public void Can_set_derived_element_type_for_primitive_collection()
    {
        var model = CreateModel();
        var entityType = model.AddEntityType(typeof(object));
        var property = entityType.AddPrimitiveCollection("Random", typeof(IList<object>), typeof(int));

        Assert.Equal(typeof(int), property.GetElementType()!.ClrType);
        Assert.True(property.IsPrimitiveCollection);
    }

    [Fact]
    public void Can_set_element_type_for_primitive_collection_with_member_info()
    {
        var model = CreateModel();
        var entityType = model.AddEntityType(typeof(Customer));
        var memberInfo = typeof(Customer).GetProperty(nameof(Customer.Numbers))!;
        var property = entityType.AddPrimitiveCollection(nameof(Customer.Numbers), typeof(IList<int>), memberInfo, typeof(int));

        Assert.Equal(typeof(int), property.GetElementType()!.ClrType);
        Assert.True(property.IsPrimitiveCollection);
        Assert.Same(memberInfo, property.PropertyInfo);
    }

    [Fact]
    public void Adding_element_type_incompatible_with_collection_type_throws()
    {
        var model = CreateModel();
        var entityType = model.AddEntityType(typeof(object));

        Assert.Equal(
            CoreStrings.ElementTypeNotCompatible(
                typeof(int).ShortDisplayName(),
                typeof(Random).ShortDisplayName(),
                entityType.DisplayName(),
                "Random"),
            Assert.Throws<InvalidOperationException>(() => entityType.AddPrimitiveCollection("Random", typeof(Random), typeof(int)))
                .Message);
    }

    private class SimpleJasonValueReaderWriter : JsonValueReaderWriter<string>
    {
        public override string FromJsonTyped(ref Utf8JsonReaderManager manager, DbContext? context = null, object? existingObject = null)
            => manager.CurrentReader.GetString()!;

        public override void ToJsonTyped(Utf8JsonWriter writer, string value, DbContext? context = null)
            => writer.WriteStringValue(value);

        private readonly Expression<Func<SimpleJasonValueReaderWriter>> _instanceLambda = () => new SimpleJasonValueReaderWriter();

        public override Expression ConstructorExpression
            => _instanceLambda.Body;
    }

    private class JsonValueReaderWriterWithNullInstance : SimpleJasonValueReaderWriter
    {
        public static int AccessCount { get; private set; }

        public static JsonValueReaderWriterWithNullInstance? Instance
        {
            get
            {
                AccessCount++;
                return null;
            }
        }
    }

    private class JasonValueReaderWriterWithPrivateInstance : JsonValueReaderWriter<string>
    {
        private static JasonValueReaderWriterWithPrivateInstance Instance { get; } = new();

        public override string FromJsonTyped(ref Utf8JsonReaderManager manager, DbContext? context = null, object? existingObject = null)
            => manager.CurrentReader.GetString()!;

        public override void ToJsonTyped(Utf8JsonWriter writer, string value, DbContext? context = null)
            => writer.WriteStringValue(value);

        private readonly Expression<Func<JasonValueReaderWriterWithPrivateInstance>> _instanceLambda = () => Instance;

        public override Expression ConstructorExpression
            => _instanceLambda.Body;
    }

    private class JasonValueReaderWriterWithBadInstance : JsonValueReaderWriter<string>
    {
        public static object Instance { get; } = new();

        public override string FromJsonTyped(ref Utf8JsonReaderManager manager, DbContext? context = null, object? existingObject = null)
            => manager.CurrentReader.GetString()!;

        public override void ToJsonTyped(Utf8JsonWriter writer, string value, DbContext? context = null)
            => writer.WriteStringValue(value);

        public override Expression ConstructorExpression
            => Expression.Default(typeof(JasonValueReaderWriterWithBadInstance));
    }

    private class SimpleJasonValueReaderWriterWithInstance : JsonValueReaderWriter<string>
    {
        public static SimpleJasonValueReaderWriterWithInstance Instance { get; } = new();

        public override string FromJsonTyped(ref Utf8JsonReaderManager manager, DbContext? context = null, object? existingObject = null)
            => manager.CurrentReader.GetString()!;

        public override void ToJsonTyped(Utf8JsonWriter writer, string value, DbContext? context = null)
            => writer.WriteStringValue(value);

        private readonly Expression<Func<SimpleJasonValueReaderWriterWithInstance>> _instanceLambda = () => Instance;

        public override Expression ConstructorExpression
            => _instanceLambda.Body;
    }

    private class SimpleJasonValueReaderWriterWithInstanceAndPrivateConstructor : JsonValueReaderWriter<string>
    {
        public static SimpleJasonValueReaderWriterWithInstanceAndPrivateConstructor Instance { get; } = new();

        private SimpleJasonValueReaderWriterWithInstanceAndPrivateConstructor()
        {
        }

        public override string FromJsonTyped(ref Utf8JsonReaderManager manager, DbContext? context = null, object? existingObject = null)
            => manager.CurrentReader.GetString()!;

        public override void ToJsonTyped(Utf8JsonWriter writer, string value, DbContext? context = null)
            => writer.WriteStringValue(value);

        private readonly Expression<Func<SimpleJasonValueReaderWriterWithInstanceAndPrivateConstructor>> _instanceLambda = () => Instance;

        public override Expression ConstructorExpression
            => _instanceLambda.Body;
    }

    private class NonDerivedJsonValueReaderWriter;

    private class NonGenericJsonValueReaderWriter : JsonValueReaderWriter
    {
        [Obsolete("Use the overload that accepts a DbContext? context parameter.")]
        public override object FromJson(ref Utf8JsonReaderManager manager, object? existingObject)
            => manager.CurrentReader.GetString()!;

        public override object FromJson(ref Utf8JsonReaderManager manager, DbContext? context = null, object? existingObject = null)
            => manager.CurrentReader.GetString()!;

        [Obsolete("Use the overload that accepts a DbContext? context parameter.")]
        public override void ToJson(Utf8JsonWriter writer, object? value)
            => writer.WriteStringValue((string)value!);

        public override void ToJson(Utf8JsonWriter writer, object? value, DbContext? context)
            => writer.WriteStringValue((string)value!);

        public override Type ValueType
            => typeof(string);

        private readonly Expression<Func<NonGenericJsonValueReaderWriter>> _instanceLambda = () => new NonGenericJsonValueReaderWriter();

        public override Expression ConstructorExpression
            => _instanceLambda.Body;
    }

    private abstract class AbstractJasonValueReaderWriter : JsonValueReaderWriter<string>;

    private class PrivateJasonValueReaderWriter : JsonValueReaderWriter<string>
    {
        private PrivateJasonValueReaderWriter()
        {
        }

        public override string FromJsonTyped(ref Utf8JsonReaderManager manager, DbContext? context = null, object? existingObject = null)
            => manager.CurrentReader.GetString()!;

        public override void ToJsonTyped(Utf8JsonWriter writer, string value, DbContext? context = null)
            => writer.WriteStringValue(value);

        private readonly Expression<Func<PrivateJasonValueReaderWriter>> _instanceLambda = () => new PrivateJasonValueReaderWriter();

        public override Expression ConstructorExpression
            => _instanceLambda.Body;
    }

    private class NonParameterlessJsonValueReaderWriter(bool _) : JsonValueReaderWriter<string>
    {
        public override string FromJsonTyped(ref Utf8JsonReaderManager manager, DbContext? context = null, object? existingObject = null)
            => manager.CurrentReader.GetString()!;

        public override void ToJsonTyped(Utf8JsonWriter writer, string value, DbContext? context = null)
            => writer.WriteStringValue(value);

        private readonly ConstructorInfo _constructorInfo = typeof(NonParameterlessJsonValueReaderWriter).GetConstructor([typeof(bool)])!;

        public override Expression ConstructorExpression
            => Expression.New(_constructorInfo, Expression.Constant(_));
    }

    private static IMutableModel CreateModel()
        => new Model();

    private class Entity
    {
        public string Name { get; set; } = null!;
        public int? Id { get; set; }
    }

    private class BaseType
    {
        public int Id { get; set; }
    }

    private class Customer : BaseType
    {
        public int AlternateId { get; set; }
        public Guid Unique { get; set; }
        public string Name { get; set; } = null!;
        public string Mane { get; set; } = null!;
        public ICollection<Order> Orders { get; set; } = null!;

        public IEnumerable<Order> EnumerableOrders { get; set; } = null!;
        public Order NotCollectionOrders { get; set; } = null!;
        public IList<int> Numbers { get; set; } = null!;
    }

    private class Order : BaseType
    {
        public int CustomerId { get; set; }
        public Guid CustomerUnique { get; set; }
        public Customer Customer { get; set; } = null!;

        public Order OrderCustomer { get; set; } = null!;
    }
}
