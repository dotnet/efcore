// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Text.Json;
using Microsoft.EntityFrameworkCore.Diagnostics.Internal;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using Microsoft.EntityFrameworkCore.Storage.Json;

namespace Microsoft.EntityFrameworkCore.Infrastructure;

public partial class RelationalModelValidatorTest
{
    [Theory, InlineData(false, false), InlineData(false, true), InlineData(true, false), InlineData(true, true)]
    public void Validates_default_reader_writer_against_JSON_store_type(bool collection, bool converted)
    {
        var builder = CreateConventionModelBuilder(
            c => c.DefaultTypeMapping<int>().HasJsonValueReaderWriter<JsonStringReaderWriter>());
        IMutableProperty property;
        if (collection)
        {
            var collectionBuilder = builder.Entity<JsonCollectionReaderWriterOwner>().PrimitiveCollection(e => e.Numbers);
            if (converted)
            {
                collectionBuilder.ElementType().HasConversion<string>();
            }

            property = collectionBuilder.Metadata;
        }
        else
        {
            var owned = builder.Entity<JsonReaderWriterOwner>().OwnsOne(e => e.Value);
            owned.ToJson();
            var propertyBuilder = owned.Property(e => e.Number);
            if (converted)
            {
                propertyBuilder.HasConversion<string>();
            }

            property = propertyBuilder.Metadata;
        }

        if (!converted)
        {
            VerifyError(
                CoreStrings.JsonValueReaderWriterPropertyMismatch(
                    property.DeclaringType.DisplayName(), property.Name + (collection ? "[]" : ""),
                    nameof(JsonStringReaderWriter), "string", "int"),
                builder);
            return;
        }

        var model = Validate(builder);
        var readerWriter = model.FindEntityType(property.DeclaringType.Name)!.FindProperty(property.Name)!
            .GetTypeMapping().JsonValueReaderWriter!;
        if (collection)
        {
            Assert.Equal("[\"42\",null]", readerWriter.ToJsonString(new List<int?> { 42, null }, context: null));
            Assert.Equal(new List<int?> { 42, null }, Assert.IsAssignableFrom<IEnumerable<int?>>(readerWriter.FromJsonString("[\"42\",null]")));
        }
        else
        {
            Assert.Equal("\"42\"", readerWriter.ToJsonString(42, context: null));
            Assert.Equal(42, readerWriter.FromJsonString("\"42\""));
        }
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Rejects_reader_writer_for_concrete_JSON_collection_type(bool typeMappingDefault)
    {
        var builder = CreateConventionModelBuilder(c =>
        {
            if (typeMappingDefault)
            {
                c.DefaultTypeMapping<List<int>>().HasJsonValueReaderWriter<IntListReaderWriter>();
            }
        });
        var owned = builder.Entity<JsonReaderWriterOwner>().OwnsOne(e => e.Value);
        owned.ToJson();
        var collection = owned.PrimitiveCollection<List<int>>("Numbers");
        if (!typeMappingDefault)
        {
            collection.Metadata.SetJsonValueReaderWriterType(typeof(IntListReaderWriter));
        }

        VerifyError(
            CoreStrings.JsonValueReaderWriterOnPrimitiveCollection(collection.Metadata.DeclaringType.DisplayName(), "Numbers"),
            builder);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Rejects_reader_writer_for_primitive_collection_on_complex_type(bool typeMappingDefault)
    {
        var builder = CreateConventionModelBuilder(c =>
        {
            if (typeMappingDefault)
            {
                c.DefaultTypeMapping<List<int>>().HasJsonValueReaderWriter<IntListReaderWriter>();
            }
        });
        var collection = builder.Entity<JsonComplexCollectionReaderWriterOwner>().ComplexProperty(e => e.Value)
            .PrimitiveCollection(e => e.Numbers);
        if (!typeMappingDefault)
        {
            collection.Metadata.SetJsonValueReaderWriterType(typeof(IntListReaderWriter));
        }

        VerifyError(
            CoreStrings.JsonValueReaderWriterOnPrimitiveCollection(
                collection.Metadata.DeclaringType.DisplayName(), nameof(JsonIntListValue.Numbers)),
            builder);
    }

    public sealed class IntListReaderWriter : JsonValueReaderWriter<List<int>>
    {
        private static readonly JsonCollectionOfStructsReaderWriter<List<int>, int> ReaderWriter = new(JsonInt32ReaderWriter.Instance);

        public static IntListReaderWriter Instance { get; } = new();

        public override List<int> FromJsonTyped(ref Utf8JsonReaderManager manager, DbContext? context = null, object? existingObject = null)
            => (List<int>)ReaderWriter.FromJsonTyped(ref manager, context, existingObject);

        public override void ToJsonTyped(Utf8JsonWriter writer, List<int> value, DbContext? context = null)
            => ReaderWriter.ToJsonTyped(writer, value, context);

        public override Expression ConstructorExpression
            => Expression.Property(null, typeof(IntListReaderWriter), nameof(Instance));
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Configured_enum_reader_writer_overrides_legacy_convention(bool typeMappingDefault)
    {
        var builder = CreateConventionModelBuilder(
            c =>
            {
                if (typeMappingDefault)
                {
                    c.DefaultTypeMapping<DayOfWeek>()
                        .HasJsonValueReaderWriter<Storage.RelationalTypeMappingSourceTestBase.JsonInt32AsStringReaderWriter>();
                }
            });
        var owned = builder.Entity<JsonReaderWriterOwner>().OwnsOne(e => e.Value);
        owned.ToJson();
        var propertyBuilder = owned.Property<DayOfWeek>("Day");
        if (!typeMappingDefault)
        {
            propertyBuilder
                .HasJsonValueReaderWriter<Storage.RelationalTypeMappingSourceTestBase.JsonInt32AsStringReaderWriter>();
        }

        var model = Validate(builder);
        var property = model.FindEntityType(typeof(JsonReaderWriterOwner))!.FindNavigation(nameof(JsonReaderWriterOwner.Value))!
            .TargetEntityType.FindProperty("Day")!;
        var readerWriter = property.GetTypeMapping().JsonValueReaderWriter!;
        Assert.Equal("\"1\"", readerWriter.ToJsonString(DayOfWeek.Monday, context: null));
        Assert.Equal(DayOfWeek.Monday, readerWriter.FromJsonString("\"1\""));
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Enum_ownership_key_is_not_configured_with_JSON_reader_writer(bool collection)
    {
        var builder = CreateConventionModelBuilder();
        var owner = builder.Entity<JsonComplexReaderWriterOwner>();
        owner.Property<DayOfWeek>("EnumId");
        owner.HasKey("EnumId");
        if (collection)
        {
            owner.Ignore(e => e.Value);
            var owned = owner.OwnsMany(e => e.Values);
            owned.ToJson();
            owned.Property<DayOfWeek>("Day");
        }
        else
        {
            owner.Ignore(e => e.Values);
            var owned = owner.OwnsOne(e => e.Value);
            owned.ToJson();
            owned.Property<DayOfWeek>("Day");
        }

        var model = Validate(builder);
        var ownedType = model.FindEntityType(typeof(JsonComplexReaderWriterOwner))!
            .FindNavigation(collection ? nameof(JsonComplexReaderWriterOwner.Values) : nameof(JsonComplexReaderWriterOwner.Value))!
            .TargetEntityType;
        var keys = ownedType.FindPrimaryKey()!.Properties;
        var key = Assert.Single(keys, p => p.ClrType == typeof(DayOfWeek));
        Assert.Null(key.GetJsonPropertyName());
        Assert.All(keys, p => Assert.Null(p.GetJsonValueReaderWriter()));
        Assert.IsType<JsonWarningEnumReaderWriter<DayOfWeek>>(ownedType.FindProperty("Day")!.GetJsonValueReaderWriter());
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Validates_convention_enum_reader_writer_against_JSON_store_type(bool converted)
    {
        var builder = CreateConventionModelBuilder();
        var owned = builder.Entity<JsonReaderWriterOwner>().OwnsOne(e => e.Value);
        owned.ToJson();
        var propertyBuilder = owned.Property<DayOfWeek>("Day");
        if (converted)
        {
            propertyBuilder.HasConversion<string>();
        }

        var property = propertyBuilder.Metadata;
        ((IConventionProperty)property).SetJsonValueReaderWriterType(typeof(JsonWarningEnumReaderWriter<DayOfWeek>));
        if (converted)
        {
            VerifyError(
                CoreStrings.JsonValueReaderWriterPropertyMismatch(
                    property.DeclaringType.DisplayName(), property.Name, "JsonWarningEnumReaderWriter<DayOfWeek>", "DayOfWeek", "string"),
                builder);
            return;
        }

        var model = Validate(builder);
        var readerWriter = model.FindEntityType(property.DeclaringType.Name)!.FindProperty(property.Name)!.GetTypeMapping()
            .JsonValueReaderWriter!;
        Assert.Same(JsonWarningEnumReaderWriter<DayOfWeek>.Instance, readerWriter);
        Assert.Equal("1", readerWriter.ToJsonString(DayOfWeek.Monday, context: null));
        Assert.Equal(DayOfWeek.Monday, readerWriter.FromJsonString("1"));
    }

    [Theory]
    [InlineData(typeof(long))]
    [InlineData(typeof(decimal))]
    [InlineData(typeof(double))]
    public void Accepts_enum_reader_writer_with_numeric_conversion(Type providerType)
    {
        var builder = CreateConventionModelBuilder();
        var owned = builder.Entity<JsonReaderWriterOwner>().OwnsOne(e => e.Value);
        owned.ToJson();
        var property = owned.Property<DayOfWeek>("Day").HasConversion(providerType).Metadata;
        ((IConventionProperty)property).SetJsonValueReaderWriterType(typeof(JsonWarningEnumReaderWriter<DayOfWeek>));

        var model = Validate(builder);
        var mapping = model.FindEntityType(property.DeclaringType.Name)!.FindProperty(property.Name)!.GetTypeMapping();
        Assert.Equal(providerType, mapping.Converter!.ProviderClrType);
        var readerWriter = Assert.IsType<JsonWarningEnumReaderWriter<DayOfWeek>>(mapping.JsonValueReaderWriter);
        Assert.Equal("1", readerWriter.ToJsonString(DayOfWeek.Monday, context: null));
        Assert.Equal(DayOfWeek.Monday, readerWriter.FromJsonString("1"));
    }

    [Fact]
    public void Member_reader_writer_overrides_type_mapping_default()
    {
        var builder = CreateConventionModelBuilder(
            c => c.DefaultTypeMapping<int>().HasJsonValueReaderWriter<JsonInt32ReaderWriter>());
        var owned = builder.Entity<JsonReaderWriterOwner>().OwnsOne(e => e.Value);
        owned.ToJson();
        owned.Property(e => e.Number)
            .HasJsonValueReaderWriter<Storage.RelationalTypeMappingSourceTestBase.JsonInt32AsStringReaderWriter>();

        var model = Validate(builder);
        var property = model.FindEntityType(typeof(JsonReaderWriterOwner))!.FindNavigation(nameof(JsonReaderWriterOwner.Value))!
            .TargetEntityType.FindProperty(nameof(JsonReaderWriterValue.Number))!;
        Assert.Equal("\"42\"", property.GetTypeMapping().JsonValueReaderWriter!.ToJsonString(42, context: null));
        Assert.Equal(42, property.GetTypeMapping().JsonValueReaderWriter!.FromJsonString("\"42\""));
    }

    [Fact]
    public void Accepts_reader_writers_on_JSON_complex_type_and_collection_members()
    {
        var builder = CreateConventionModelBuilder();
        var entity = builder.Entity<JsonComplexReaderWriterOwner>();
        entity.ComplexProperty(e => e.Value).ToJson().Property(e => e.Number)
            .HasConversion<string>().HasJsonValueReaderWriter<JsonStringReaderWriter>();
        entity.ComplexCollection(e => e.Values).ToJson().Property(e => e.Number)
            .HasConversion<string>().HasJsonValueReaderWriter<JsonStringReaderWriter>();

        var model = Validate(builder);
        var entityType = model.FindEntityType(typeof(JsonComplexReaderWriterOwner))!;
        foreach (var complexProperty in entityType.GetComplexProperties())
        {
            var property = complexProperty.ComplexType.FindProperty(nameof(JsonReaderWriterValue.Number))!;
            var readerWriter = property.GetTypeMapping().JsonValueReaderWriter!;
            Assert.Equal("\"42\"", readerWriter.ToJsonString(42, context: null));
            Assert.Equal(42, readerWriter.FromJsonString("\"42\""));
        }
    }

    [Fact]
    public void Accepts_reader_writer_on_JSON_collection_element_with_conversion()
    {
        var builder = CreateConventionModelBuilder();
        builder.Entity<JsonCollectionReaderWriterOwner>().PrimitiveCollection(e => e.Numbers).ElementType()
            .HasConversion<string>().HasJsonValueReaderWriter<JsonStringReaderWriter>();

        var model = Validate(builder);
        var property = model.FindEntityType(typeof(JsonCollectionReaderWriterOwner))!
            .FindProperty(nameof(JsonCollectionReaderWriterOwner.Numbers))!;
        var readerWriter = property.GetTypeMapping().JsonValueReaderWriter!;
        Assert.Equal("[\"42\",null]", readerWriter.ToJsonString(new List<int?> { 42, null }, context: null));
        Assert.Equal(new List<int?> { 42, null }, Assert.IsAssignableFrom<IEnumerable<int?>>(readerWriter.FromJsonString("[\"42\",null]")));
    }

    [Theory]
    [InlineData(ConfigurationSource.Convention)]
    [InlineData(ConfigurationSource.DataAnnotation)]
    [InlineData(ConfigurationSource.Explicit)]
    public void Rejects_reader_writer_with_incompatible_JSON_collection_element_store_type(ConfigurationSource configurationSource)
    {
        var builder = CreateConventionModelBuilder();
        var property = builder.Entity<JsonCollectionReaderWriterOwner>().PrimitiveCollection(e => e.Numbers);
        ((ElementType)property.Metadata.GetElementType()!)
            .SetJsonValueReaderWriterType(typeof(JsonStringReaderWriter), configurationSource);

        VerifyError(
            CoreStrings.JsonValueReaderWriterPropertyMismatch(
                property.Metadata.DeclaringType.DisplayName(), property.Metadata.Name + "[]", nameof(JsonStringReaderWriter),
                "string", "int"),
            builder);
    }

    [Theory]
    [InlineData(ConfigurationSource.Convention)]
    [InlineData(ConfigurationSource.DataAnnotation)]
    [InlineData(ConfigurationSource.Explicit)]
    public void Rejects_reader_writer_on_non_JSON_member(ConfigurationSource configurationSource)
    {
        var builder = CreateConventionModelBuilder();
        var property = builder.Entity<JsonReaderWriterOwner>().Property(e => e.Id).Metadata;
        ((Metadata.Internal.Property)property).SetJsonValueReaderWriterType(typeof(JsonInt32ReaderWriter), configurationSource);
        builder.Entity<JsonReaderWriterOwner>().Ignore(e => e.Value);

        VerifyError(
            CoreStrings.JsonValueReaderWriterOnNonJsonProperty(
                property.DeclaringType.DisplayName(), property.Name, nameof(JsonInt32ReaderWriter)),
            builder);
    }

    [Fact]
    public void Rejects_reader_writer_on_non_JSON_member_with_string_conversion()
    {
        var builder = CreateConventionModelBuilder();
        var property = builder.Entity<JsonReaderWriterOwner>().Property(e => e.Id)
            .HasConversion<string>()
            .HasJsonValueReaderWriter<JsonStringReaderWriter>().Metadata;
        builder.Entity<JsonReaderWriterOwner>().Ignore(e => e.Value);

        VerifyError(
            CoreStrings.JsonValueReaderWriterOnNonJsonProperty(
                property.DeclaringType.DisplayName(), property.Name, nameof(JsonStringReaderWriter)),
            builder);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Accepts_reader_writer_for_converted_JSON_member_regardless_of_configuration_order(bool configureReaderWriterFirst)
    {
        var builder = CreateConventionModelBuilder();
        var propertyBuilder = builder.Entity<JsonReaderWriterOwner>().OwnsOne(e => e.Value).Property(e => e.Number);
        if (configureReaderWriterFirst)
        {
            propertyBuilder.HasJsonValueReaderWriter<JsonStringReaderWriter>();
        }

        propertyBuilder.HasConversion<string>();
        builder.Entity<JsonReaderWriterOwner>().OwnsOne(e => e.Value).ToJson();
        if (!configureReaderWriterFirst)
        {
            propertyBuilder.HasJsonValueReaderWriter<JsonStringReaderWriter>();
        }

        var model = Validate(builder);
        var property = model.FindEntityType(typeof(JsonReaderWriterOwner))!.FindNavigation(nameof(JsonReaderWriterOwner.Value))!
            .TargetEntityType.FindProperty(nameof(JsonReaderWriterValue.Number))!;
        var readerWriter = property.GetTypeMapping().JsonValueReaderWriter!;
        Assert.Equal("\"42\"", readerWriter.ToJsonString(42, context: null));
        Assert.Equal(42, readerWriter.FromJsonString("\"42\""));
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Rejects_reader_writer_for_model_type_instead_of_JSON_store_type(bool configureReaderWriterFirst)
    {
        var builder = CreateConventionModelBuilder();
        var property = builder.Entity<JsonReaderWriterOwner>().OwnsOne(e => e.Value).Property(e => e.Number);
        if (configureReaderWriterFirst)
        {
            property.HasJsonValueReaderWriter<JsonInt32ReaderWriter>();
        }

        property.HasConversion<string>();
        builder.Entity<JsonReaderWriterOwner>().OwnsOne(e => e.Value).ToJson();
        if (!configureReaderWriterFirst)
        {
            property.HasJsonValueReaderWriter<JsonInt32ReaderWriter>();
        }

        VerifyError(
            CoreStrings.JsonValueReaderWriterPropertyMismatch(
                property.Metadata.DeclaringType.DisplayName(), property.Metadata.Name, nameof(JsonInt32ReaderWriter), "int", "string"),
            builder);
    }

    [Fact]
    public void Does_not_validate_type_mapping_default_as_member_configuration()
    {
        var builder = CreateConventionModelBuilder(
            c => c.DefaultTypeMapping<int>().HasJsonValueReaderWriter<JsonInt32ReaderWriter>());
        builder.Entity<JsonReaderWriterOwner>().Ignore(e => e.Value);

        var model = Validate(builder);
        var property = model.FindEntityType(typeof(JsonReaderWriterOwner))!.FindProperty(nameof(JsonReaderWriterOwner.Id))!;
        Assert.Null(property.GetJsonValueReaderWriter());
        Assert.Same(JsonInt32ReaderWriter.Instance, property.GetTypeMapping().JsonValueReaderWriter);
    }

    [Fact]
    public void Clearing_member_reader_writer_restores_default_without_JSON_location_error()
    {
        var builder = CreateConventionModelBuilder(
            c => c.DefaultTypeMapping<int>().HasJsonValueReaderWriter<JsonInt32ReaderWriter>());
        builder.Entity<JsonReaderWriterOwner>().Ignore(e => e.Value);
        builder.Entity<JsonReaderWriterOwner>().Property(e => e.Id)
            .HasJsonValueReaderWriter<JsonStringReaderWriter>()
            .HasJsonValueReaderWriter(null);

        var model = Validate(builder);
        Assert.Same(
            JsonInt32ReaderWriter.Instance,
            model.FindEntityType(typeof(JsonReaderWriterOwner))!.FindProperty(nameof(JsonReaderWriterOwner.Id))!
                .GetTypeMapping().JsonValueReaderWriter);
    }

    private class JsonReaderWriterOwner
    {
        public int Id { get; set; }
        public JsonReaderWriterValue Value { get; set; } = null!;
    }

    private class JsonReaderWriterValue
    {
        public int? Number { get; set; }
    }

    private class JsonComplexReaderWriterOwner
    {
        public int Id { get; set; }
        public JsonReaderWriterValue Value { get; set; } = null!;
        public List<JsonReaderWriterValue> Values { get; set; } = [];
    }

    private class JsonCollectionReaderWriterOwner
    {
        public int Id { get; set; }
        public List<int?> Numbers { get; set; } = [];
    }

    private class JsonComplexCollectionReaderWriterOwner
    {
        public int Id { get; set; }
        public JsonIntListValue Value { get; set; } = null!;
    }

    private class JsonIntListValue
    {
        public List<int> Numbers { get; set; } = [];
    }

    [Fact]
    public void Throw_when_non_json_entity_has_column_type_set()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityBasic>(b =>
        {
            b.OwnsOne(
                x => x.OwnedReference, bb =>
                {
                    bb.HasColumnType("nvarchar(2000)");
                    bb.Ignore(x => x.NestedCollection);
                    bb.Ignore(x => x.NestedReference);
                });
            b.Ignore(x => x.OwnedCollection);
        });

        VerifyError(
            RelationalStrings.ContainerTypeOnNonContainer(nameof(ValidatorJsonOwnedRoot)),
            modelBuilder);
    }

    [Fact]
    public void Throw_when_non_root_json_entity_has_column_type_set()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityBasic>(b =>
        {
            b.OwnsOne(
                x => x.OwnedReference, bb =>
                {
                    bb.ToJson();
                    bb.Ignore(x => x.NestedCollection);
                    bb.OwnsOne(x => x.NestedReference, bbb => bbb.HasColumnType("nvarchar(2000)"));
                });
            b.Ignore(x => x.OwnedCollection);
        });

        VerifyError(
            RelationalStrings.ContainerTypeOnNestedOwnedEntityType(nameof(ValidatorJsonOwnedBranch)),
            modelBuilder);
    }

    [Fact]
    public void Throw_when_non_json_entity_is_the_owner_of_json_entity_ref_ref()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityBasic>(b =>
        {
            b.OwnsOne(
                x => x.OwnedReference, bb =>
                {
                    bb.Ignore(x => x.NestedCollection);
                    bb.OwnsOne(x => x.NestedReference, bbb => bbb.ToJson("reference_reference"));
                });
            b.Ignore(x => x.OwnedCollection);
        });

        VerifyError(
            RelationalStrings.JsonEntityOwnedByNonJsonOwnedType(
                nameof(ValidatorJsonOwnedRoot), nameof(ValidatorJsonEntityBasic)),
            modelBuilder);
    }

    [Fact]
    public void Throw_when_non_json_entity_is_the_owner_of_json_entity_ref_col()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityBasic>(b =>
        {
            b.OwnsOne(
                x => x.OwnedReference, bb =>
                {
                    bb.OwnsMany(x => x.NestedCollection, bbb => bbb.ToJson("reference_collection"));
                    bb.Ignore(x => x.NestedReference);
                });
            b.Ignore(x => x.OwnedCollection);
        });

        VerifyError(
            RelationalStrings.JsonEntityOwnedByNonJsonOwnedType(
                nameof(ValidatorJsonOwnedRoot), nameof(ValidatorJsonEntityBasic)),
            modelBuilder);
    }

    [Fact]
    public void Throw_when_non_json_entity_is_the_owner_of_json_entity_col_ref()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityBasic>(b =>
        {
            b.OwnsMany(
                x => x.OwnedCollection, bb =>
                {
                    bb.Ignore(x => x.NestedCollection);
                    bb.OwnsOne(x => x.NestedReference, bbb => bbb.ToJson("collection_reference"));
                });
            b.Ignore(x => x.OwnedReference);
        });

        VerifyError(
            RelationalStrings.JsonEntityOwnedByNonJsonOwnedType(
                nameof(ValidatorJsonOwnedRoot), nameof(ValidatorJsonOwnedRoot)),
            modelBuilder);
    }

    [Fact]
    public void Throw_when_non_json_entity_is_the_owner_of_json_entity_col_col()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityBasic>(b =>
        {
            b.OwnsMany(
                x => x.OwnedCollection, bb =>
                {
                    bb.Ignore(x => x.NestedReference);
                    bb.OwnsMany(x => x.NestedCollection, bbb => bbb.ToJson("collection_collection"));
                });
            b.Ignore(x => x.OwnedReference);
        });

        VerifyError(
            RelationalStrings.JsonEntityOwnedByNonJsonOwnedType(
                nameof(ValidatorJsonOwnedRoot), nameof(ValidatorJsonOwnedRoot)),
            modelBuilder);
    }

    [Fact]
    public void Throw_when_json_entity_references_another_non_json_entity_via_reference()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityReferencedEntity>();
        modelBuilder.Entity<ValidatorJsonEntityJsonReferencingRegularEntity>(b => b.OwnsOne(
            x => x.Owned, bb =>
            {
                bb.ToJson("reference");
                bb.HasOne(x => x.Reference).WithOne().HasForeignKey<ValidatorJsonOwnedReferencingRegularEntity>(x => x.Fk);
            }));

        VerifyError(
            RelationalStrings.JsonEntityReferencingRegularEntity(nameof(ValidatorJsonOwnedReferencingRegularEntity)),
            modelBuilder);
    }

    [Fact]
    public void Throw_when_json_entity_is_the_owner_of_json_entity_with_different_column_name()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityBasic>(b =>
        {
            b.OwnsOne(
                x => x.OwnedReference, bb =>
                {
                    bb.ToJson();
                    bb.Ignore(x => x.NestedCollection);
                    bb.OwnsOne(x => x.NestedReference, bbb => bbb.ToJson());
                });
            b.Ignore(x => x.OwnedCollection);
        });

        VerifyError(
            RelationalStrings.JsonEntityMappedToDifferentColumnThanOwner(
                nameof(ValidatorJsonOwnedBranch), nameof(ValidatorJsonOwnedRoot.NestedReference),
                nameof(ValidatorJsonOwnedRoot), nameof(ValidatorJsonEntityBasic.OwnedReference)),
            modelBuilder);
    }

    [Fact] // #32513
    public void Throw_when_json_collection_is_the_owner_of_json_collection_with_different_column_name()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityBasic>(b =>
        {
            b.OwnsMany(
                x => x.OwnedCollection, bb =>
                {
                    bb.ToJson();
                    bb.Ignore(x => x.NestedReference);
                    bb.OwnsMany(x => x.NestedCollection).ToJson();
                });
            b.Ignore(x => x.OwnedReference);
        });

        VerifyError(
            RelationalStrings.JsonEntityMappedToDifferentColumnThanOwner(
                nameof(ValidatorJsonOwnedBranch), nameof(ValidatorJsonOwnedRoot.NestedCollection),
                nameof(ValidatorJsonOwnedRoot), nameof(ValidatorJsonEntityBasic.OwnedCollection)),
            modelBuilder);
    }

    [Fact]
    public void Tpt_not_supported_for_owner_of_json_entity_on_base()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityInheritanceBase>(b =>
        {
            b.ToTable("Table1");
            b.OwnsOne(
                x => x.ReferenceOnBase, bb => bb.ToJson("reference"));
        });

        modelBuilder.Entity<ValidatorJsonEntityInheritanceDerived>(b =>
        {
            b.HasBaseType<ValidatorJsonEntityInheritanceBase>();
            b.ToTable("Table2");
            b.Ignore(x => x.ReferenceOnDerived);
            b.Ignore(x => x.CollectionOnDerived);
        });

        VerifyError(
            RelationalStrings.JsonEntityWithNonTphInheritanceOnOwner(nameof(ValidatorJsonEntityInheritanceBase)),
            modelBuilder);
    }

    [Fact]
    public void Tpt_not_supported_for_owner_of_json_entity_on_derived()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityInheritanceBase>(b =>
        {
            b.ToTable("Table1");
            b.Ignore(x => x.ReferenceOnBase);
        });

        modelBuilder.Entity<ValidatorJsonEntityInheritanceDerived>(b =>
        {
            b.ToTable("Table2");
            b.OwnsOne(x => x.ReferenceOnDerived, bb => bb.ToJson("reference"));
            b.Ignore(x => x.CollectionOnDerived);
        });

        VerifyError(
            RelationalStrings.JsonEntityWithNonTphInheritanceOnOwner(nameof(ValidatorJsonEntityInheritanceBase)),
            modelBuilder);
    }

    [Fact]
    public void Tpt_not_supported_for_owner_of_json_entity_mapping_strategy_explicitly_defined()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityInheritanceBase>(b =>
        {
            b.UseTptMappingStrategy();
            b.OwnsOne(
                x => x.ReferenceOnBase, bb => bb.ToJson("reference"));
        });

        modelBuilder.Entity<ValidatorJsonEntityInheritanceDerived>(b =>
        {
            b.HasBaseType<ValidatorJsonEntityInheritanceBase>();
            b.Ignore(x => x.ReferenceOnDerived);
            b.Ignore(x => x.CollectionOnDerived);
        });

        VerifyError(
            RelationalStrings.JsonEntityWithNonTphInheritanceOnOwner(nameof(ValidatorJsonEntityInheritanceBase)),
            modelBuilder);
    }

    [Fact]
    public void Tpt_not_supported_for_owner_of_json_entity_same_table_names_different_schemas()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityInheritanceBase>(b =>
        {
            b.ToTable("Table", "mySchema1");
            b.Ignore(x => x.ReferenceOnBase);
        });

        modelBuilder.Entity<ValidatorJsonEntityInheritanceDerived>(b =>
        {
            b.ToTable("Table", "mySchema2");
            b.OwnsOne(x => x.ReferenceOnDerived, bb => bb.ToJson("reference"));
            b.Ignore(x => x.CollectionOnDerived);
        });

        VerifyError(
            RelationalStrings.JsonEntityWithNonTphInheritanceOnOwner(nameof(ValidatorJsonEntityInheritanceBase)),
            modelBuilder);
    }

    [Fact]
    public void Tpc_not_supported_for_owner_of_json_entity()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityInheritanceBase>().UseTpcMappingStrategy();
        modelBuilder.Entity<ValidatorJsonEntityInheritanceAbstract>();
        modelBuilder.Entity<ValidatorJsonEntityInheritanceBase>(b => b.Ignore(x => x.ReferenceOnBase));

        modelBuilder.Entity<ValidatorJsonEntityInheritanceDerived>(b =>
        {
            b.OwnsOne(x => x.ReferenceOnDerived, bb => bb.ToJson("reference"));
            b.Ignore(x => x.CollectionOnDerived);
        });

        VerifyError(
            RelationalStrings.JsonEntityWithNonTphInheritanceOnOwner(nameof(ValidatorJsonEntityInheritanceBase)),
            modelBuilder);
    }

    [Fact]
    public void Nullable_collection_navigation_that_is_not_mapped_to_json_is_not_supported()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>().OwnsMany(c => c.Orders);
        modelBuilder.Entity<Customer>().Navigation(c => c.Orders).IsRequired(false);

        VerifyError(
            RelationalStrings.NullableCollectionNavigationNotMappedToJson(nameof(Customer.Orders), nameof(Customer)),
            modelBuilder);
    }

    [Fact]
    public void Nullable_collection_navigation_that_is_mapped_to_json_is_supported()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityBasic>(b =>
        {
            b.OwnsOne(
                x => x.OwnedReference, bb =>
                {
                    bb.ToJson("reference");
                    bb.Ignore(x => x.NestedReference);
                    bb.Ignore(x => x.NestedCollection);
                });
            b.OwnsMany(
                x => x.OwnedCollection, bb =>
                {
                    bb.ToJson("collection");
                    bb.Ignore(x => x.NestedReference);
                    bb.Ignore(x => x.NestedCollection);
                });
            b.Navigation(x => x.OwnedCollection).IsRequired(false);
        });

        var model = Validate(modelBuilder);

        Assert.False(
            model.FindEntityType(typeof(ValidatorJsonEntityBasic))!
                .FindNavigation(nameof(ValidatorJsonEntityBasic.OwnedCollection))!.ForeignKey.IsRequiredDependent);
    }

    [Fact]
    public void Json_entity_not_mapped_to_table_or_a_view_is_not_supported()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityBasic>(b =>
        {
            b.ToTable((string?)null);
            b.OwnsOne(
                x => x.OwnedReference, bb =>
                {
                    bb.ToJson("reference");
                    bb.Ignore(x => x.NestedReference);
                    bb.Ignore(x => x.NestedCollection);
                });
            b.Ignore(x => x.OwnedCollection);
        });

        VerifyError(
            RelationalStrings.JsonEntityWithOwnerNotMappedToTableOrView(nameof(ValidatorJsonEntityBasic)),
            modelBuilder);
    }

    [Fact]
    public void Json_multiple_json_entities_mapped_to_the_same_column()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntitySideBySide>(b =>
        {
            b.OwnsOne(x => x.Reference1, bb => bb.ToJson("json"));
            b.OwnsOne(x => x.Reference2, bb => bb.ToJson("json"));
            b.Ignore(x => x.Collection1);
            b.Ignore(x => x.Collection2);
        });

        VerifyError(
            RelationalStrings.JsonEntityMultipleRootsMappedToTheSameJsonColumn(
                "json", nameof(ValidatorJsonEntitySideBySide)),
            modelBuilder);
    }

    [Fact]
    public void Json_entity_with_default_value_on_a_property()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityBasic>(b =>
        {
            b.Ignore(x => x.OwnedCollection);
            b.OwnsOne(
                x => x.OwnedReference, bb =>
                {
                    bb.Ignore(x => x.NestedReference);
                    bb.Ignore(x => x.NestedCollection);
                    bb.ToJson("json");
                    bb.Property(x => x.Name).HasDefaultValue("myDefault");
                });
        });

        VerifyError(RelationalStrings.JsonEntityWithDefaultValueSetOnItsProperty("ValidatorJsonOwnedRoot", "Name"), modelBuilder);
    }

    [Fact]
    public void Json_entity_with_table_splitting_throws()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityBasic>(b =>
        {
            b.ToTable("SharedTable");
            b.OwnsOne(
                x => x.OwnedReference, bb =>
                {
                    bb.ToJson("json");
                    bb.OwnsOne(x => x.NestedReference);
                    bb.OwnsMany(x => x.NestedCollection);
                });
            b.Ignore(x => x.OwnedCollection);
        });

        modelBuilder.Entity<ValidatorJsonEntityTableSplitting>(b =>
        {
            b.ToTable("SharedTable");
            b.HasOne(x => x.Link).WithOne().HasForeignKey<ValidatorJsonEntityBasic>(x => x.Id);
        });

        VerifyError(
            RelationalStrings.JsonEntityWithTableSplittingIsNotSupported,
            modelBuilder);
    }

    [Fact]
    public void Json_entity_with_explicit_ordinal_key_on_collection_throws()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityExplicitOrdinal>(b => b.OwnsMany(
            x => x.OwnedCollection, bb =>
            {
                bb.ToJson("json");
                bb.HasKey(x => x.Ordinal);
            }));

        VerifyError(RelationalStrings.JsonEntityWithExplicitlyConfiguredKey("ValidatorJsonOwnedExplicitOrdinal", "Ordinal"), modelBuilder);
    }

    [Fact]
    public void Json_entity_with_key_having_json_property_name_configured_explicitly_throws()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityExplicitOrdinal>(b => b.OwnsMany(
            x => x.OwnedCollection, bb =>
            {
                bb.ToJson("json");
                bb.HasKey(x => x.Ordinal);
                bb.Property(x => x.Ordinal).HasJsonPropertyName("Foo");
            }));

        VerifyError(
            RelationalStrings.JsonEntityWithExplicitlyConfiguredJsonPropertyNameOnKey(
                nameof(ValidatorJsonOwnedExplicitOrdinal.Ordinal), nameof(ValidatorJsonOwnedExplicitOrdinal)),
            modelBuilder);
    }

    [Fact]
    public void Json_entity_with_multiple_properties_mapped_to_same_json_name()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityBasic>(b =>
        {
            b.OwnsOne(
                x => x.OwnedReference, bb =>
                {
                    bb.Property(x => x.Name).HasJsonPropertyName("Foo");
                    bb.Property(x => x.Number).HasJsonPropertyName("Foo");
                    bb.ToJson("reference");
                    bb.Ignore(x => x.NestedReference);
                    bb.Ignore(x => x.NestedCollection);
                });
            b.Ignore(x => x.OwnedCollection);
        });

        VerifyError(
            RelationalStrings.JsonObjectWithMultiplePropertiesMappedToSameJsonProperty(
                "Name",
                "Number",
                "ValidatorJsonOwnedRoot",
                "Foo"),
            modelBuilder);
    }

    [Fact]
    public void Json_entity_with_property_and_navigation_mapped_to_same_json_name()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityBasic>(b =>
        {
            b.OwnsOne(
                x => x.OwnedReference, bb =>
                {
                    bb.Property(x => x.Name);
                    bb.Property(x => x.Number);
                    bb.ToJson("reference");
                    bb.OwnsOne(x => x.NestedReference, bbb => bbb.HasJsonPropertyName("Name"));
                    bb.Ignore(x => x.NestedCollection);
                });
            b.Ignore(x => x.OwnedCollection);
        });

        VerifyError(
            RelationalStrings.JsonObjectWithMultiplePropertiesMappedToSameJsonProperty(
                "Name",
                "NestedReference",
                "ValidatorJsonOwnedRoot",
                "Name"),
            modelBuilder);
    }

    [Fact]
    public void Json_on_base_and_derived_mapped_to_same_column_throws()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityInheritanceBase>().OwnsOne(x => x.ReferenceOnBase, b => b.ToJson("jsonColumn"));
        modelBuilder.Entity<ValidatorJsonEntityInheritanceDerived>(b =>
        {
            b.HasBaseType<ValidatorJsonEntityInheritanceBase>();
            b.OwnsOne(x => x.ReferenceOnDerived, bb => bb.ToJson("jsonColumn"));
            b.Ignore(x => x.CollectionOnDerived);
        });

        VerifyError(
            RelationalStrings.JsonEntityMultipleRootsMappedToTheSameJsonColumn(
                "jsonColumn", nameof(ValidatorJsonEntityInheritanceBase)),
            modelBuilder);
    }

    [Fact]
    public void Json_entity_mapped_to_different_view_than_its_root_aggregate()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityBasic>(b =>
        {
            b.ToView("MyView");
            b.OwnsOne(
                x => x.OwnedReference, bb =>
                {
                    bb.ToJson();
                    bb.ToView("MyOtherView");
                    bb.Ignore(x => x.NestedReference);
                    bb.Ignore(x => x.NestedCollection);
                });
            b.Ignore(x => x.OwnedCollection);
        });

        VerifyError(
            RelationalStrings.JsonEntityMappedToDifferentTableOrViewThanOwner(
                nameof(ValidatorJsonOwnedRoot), "MyOtherView", nameof(ValidatorJsonEntityBasic), "MyView"),
            modelBuilder);
    }

    [Fact]
    public void Json_entity_mapped_to_different_view_than_its_parent()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityBasic>(b =>
        {
            b.ToView("MyView");
            b.OwnsOne(
                x => x.OwnedReference, bb =>
                {
                    bb.ToJson();
                    bb.ToView("MyView");
                    bb.OwnsMany(x => x.NestedCollection, bbb => bbb.ToView("MyOtherView"));
                    bb.Ignore(x => x.NestedReference);
                });
            b.Ignore(x => x.OwnedCollection);
        });

        VerifyError(
            RelationalStrings.JsonEntityMappedToDifferentTableOrViewThanOwner(
                nameof(ValidatorJsonOwnedBranch), "MyOtherView", nameof(ValidatorJsonOwnedRoot), "MyView"),
            modelBuilder);
    }

    [Fact]
    public void Json_entity_mapped_to_different_table_than_its_parent()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityBasic>(b =>
        {
            b.ToTable("MyTable");
            b.OwnsOne(
                x => x.OwnedReference, bb =>
                {
                    bb.ToJson();
                    bb.ToTable("MyJsonTable");
                    bb.Ignore(x => x.NestedCollection);
                    bb.Ignore(x => x.NestedReference);
                });
            b.Ignore(x => x.OwnedCollection);
        });

        VerifyError(
            RelationalStrings.JsonEntityMappedToDifferentTableOrViewThanOwner(
                nameof(ValidatorJsonOwnedRoot), "MyJsonTable", nameof(ValidatorJsonEntityBasic), "MyTable"),
            modelBuilder);
    }

    [Fact]
    public void Json_entity_mapped_to_a_view_but_its_parent_is_mapped_to_a_table()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityBasic>(b =>
        {
            b.ToTable("MyTable");
            b.OwnsOne(
                x => x.OwnedReference, bb =>
                {
                    bb.ToJson();
                    bb.ToView("MyJsonView");
                    bb.Ignore(x => x.NestedCollection);
                    bb.Ignore(x => x.NestedReference);
                });
            b.Ignore(x => x.OwnedCollection);
        });

        VerifyError(
            RelationalStrings.JsonEntityMappedToDifferentTableOrViewThanOwner(
                nameof(ValidatorJsonOwnedRoot), "MyJsonView", nameof(ValidatorJsonEntityBasic), "MyTable"),
            modelBuilder);
    }

    [Fact]
    public void Json_entity_mapped_to_a_table_but_its_parent_is_mapped_to_a_view()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityBasic>(b =>
        {
            b.ToView("MyView");
            b.OwnsOne(
                x => x.OwnedReference, bb =>
                {
                    bb.ToJson();
                    bb.ToTable("MyJsonTable");
                    bb.Ignore(x => x.NestedCollection);
                    bb.Ignore(x => x.NestedReference);
                });
            b.Ignore(x => x.OwnedCollection);
        });

        VerifyError(
            RelationalStrings.JsonEntityMappedToDifferentTableOrViewThanOwner(
                nameof(ValidatorJsonOwnedRoot), "MyJsonTable", nameof(ValidatorJsonEntityBasic), "MyView"),
            modelBuilder);
    }

    [Fact]
    public void SeedData_on_json_entity_throws_meaningful_exception()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityBasic>(b =>
        {
            b.HasData(new { Id = 1, OwnedReference = new { Name = "foo", Number = 1 } });
            b.OwnsOne(
                x => x.OwnedReference, bb =>
                {
                    bb.ToJson();
                    bb.Ignore(x => x.NestedCollection);
                    bb.Ignore(x => x.NestedReference);
                });
            b.Ignore(x => x.OwnedCollection);
        });

        VerifyError(
            RelationalStrings.HasDataNotSupportedForEntitiesMappedToJson(nameof(ValidatorJsonEntityBasic)),
            modelBuilder);
    }

    [Fact]
    public void SeedData_on_entity_with_json_navigation_throws_meaningful_exception()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityBasic>(b =>
        {
            b.HasData(new { Id = 1 });
            b.OwnsMany(
                x => x.OwnedCollection, bb =>
                {
                    bb.ToJson();
                    bb.HasData(
                        new { Name = "foo", Number = 1 },
                        new { Name = "bar", Number = 2 });
                    bb.Ignore(x => x.NestedCollection);
                    bb.Ignore(x => x.NestedReference);
                });
            b.Ignore(x => x.OwnedReference);
        });

        VerifyError(
            RelationalStrings.HasDataNotSupportedForEntitiesMappedToJson(nameof(ValidatorJsonOwnedRoot)),
            modelBuilder);
    }

    [Fact]
    public void Throws_when_complex_property_has_both_json_column_and_json_property_name()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorComplexEntity>()
            .ComplexProperty(
                e => e.ComplexProp, b =>
                {
                    b.ToJson("complex_data");
                    b.HasJsonPropertyName("ComplexData");
                });

        VerifyError(
            RelationalStrings.ComplexPropertyBothJsonColumnAndJsonPropertyName(
                "ValidatorComplexEntity.ComplexProp", "complex_data", "ComplexData"),
            modelBuilder);
    }

    [Fact]
    public void Throws_when_has_json_property_name_on_non_json_mapped_complex_property()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorComplexEntity>()
            .ComplexProperty(
                e => e.ComplexProp, b => b.HasJsonPropertyName("ComplexData"));

        VerifyError(
            RelationalStrings.ComplexPropertyJsonPropertyNameWithoutJsonMapping(
                "ValidatorComplexEntity.ComplexProp"),
            modelBuilder);
    }

    [Fact]
    public void Passes_for_nested_complex_property_mapped_to_json_with_table_splitting()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorComplexEntity>()
            .ComplexProperty(
                e => e.ComplexProp, outerBuilder => outerBuilder.ComplexProperty(
                    x => x.NestedComplex, innerBuilder => innerBuilder.ToJson()));

        var model = Validate(modelBuilder);

        // Like the columns of the containing complex type's properties, the default JSON column name is prefixed
        var table = model.GetRelationalModel().FindTable(nameof(ValidatorComplexEntity), null)!;
        Assert.Equal(
            ["ComplexProp_Name", "ComplexProp_NestedComplex", "ComplexProp_Number", "Id"],
            table.Columns.Select(c => c.Name).Order());

        var jsonColumn = table.FindColumn("ComplexProp_NestedComplex")!;
        Assert.IsType<Metadata.Internal.JsonColumn>(jsonColumn);
        Assert.False(jsonColumn.IsNullable);

        var nestedComplexProperty = model.FindEntityType(typeof(ValidatorComplexEntity))!
            .FindComplexProperty(nameof(ValidatorComplexEntity.ComplexProp))!.ComplexType
            .FindComplexProperty(nameof(ValidatorComplexType.NestedComplex))!;
        Assert.Equal("NestedComplex", nestedComplexProperty.ComplexType.GetContainerColumnName());
        Assert.Equal(
            "ComplexProp_NestedComplex",
            nestedComplexProperty.ComplexType.GetContainerColumnName(StoreObjectIdentifier.Table(nameof(ValidatorComplexEntity))));
        Assert.Same(jsonColumn, table.FindColumn(nestedComplexProperty));
        Assert.Equal(
            "ComplexProp_NestedComplex",
            nestedComplexProperty.ComplexType.GetDefaultMappings().Single().Table.FindColumn(nestedComplexProperty)!.Name);
    }

    [Fact]
    public void Passes_for_nested_complex_property_mapped_to_named_json_column_with_optional_table_splitting()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorComplexEntity>()
            .ComplexProperty(
                e => e.ComplexProp, outerBuilder =>
                {
                    outerBuilder.IsRequired(false);
                    outerBuilder.ComplexProperty(x => x.NestedComplex, innerBuilder => innerBuilder.ToJson("inner_json"));
                });

        var model = Validate(modelBuilder);

        // An explicit column name isn't prefixed, and the column is nullable since the containing complex property is optional
        var jsonColumn = model.GetRelationalModel().FindTable(nameof(ValidatorComplexEntity), null)!.FindColumn("inner_json")!;
        Assert.IsType<Metadata.Internal.JsonColumn>(jsonColumn);
        Assert.True(jsonColumn.IsNullable);
    }

    [Fact]
    public void Default_json_column_name_of_nested_complex_property_is_made_unique_against_other_columns()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorComplexEntity>(b =>
        {
            b.Property<string>("ComplexProp_NestedComplex");
            b.ComplexProperty(
                e => e.ComplexProp, outerBuilder => outerBuilder.ComplexProperty(
                    x => x.NestedComplex, innerBuilder => innerBuilder.ToJson()));
        });

        var model = Validate(modelBuilder);

        var table = model.GetRelationalModel().FindTable(nameof(ValidatorComplexEntity), null)!;
        var entityType = model.FindEntityType(typeof(ValidatorComplexEntity))!;
        var nestedComplexProperty = entityType.FindComplexProperty(nameof(ValidatorComplexEntity.ComplexProp))!.ComplexType
            .FindComplexProperty(nameof(ValidatorComplexType.NestedComplex))!;
        Assert.Equal("ComplexProp_NestedComplex", table.FindColumn(entityType.FindProperty("ComplexProp_NestedComplex")!)!.Name);
        Assert.Equal("ComplexProp_NestedComplex1", table.FindColumn(nestedComplexProperty)!.Name);
        Assert.IsType<Metadata.Internal.JsonColumn>(table.FindColumn("ComplexProp_NestedComplex1"));
    }

    [Fact]
    public void Throws_when_json_column_name_of_complex_property_is_used_by_another_property()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorComplexEntity>(b =>
        {
            // A column name that isn't configured would be made unique instead
            b.Property<string>("Data").HasColumnName("Data");
            b.ComplexProperty(
                e => e.ComplexProp, outerBuilder => outerBuilder.ComplexProperty(
                    x => x.NestedComplex, innerBuilder => innerBuilder.ToJson("Data")));
        });

        VerifyError(
            RelationalStrings.ComplexPropertyJsonColumnUsedByProperty(
                $"{nameof(ValidatorComplexEntity)}.{nameof(ValidatorComplexEntity.ComplexProp)}#{nameof(ValidatorComplexType)}.{nameof(ValidatorComplexType.NestedComplex)}",
                "Data",
                nameof(ValidatorComplexEntity),
                $"{nameof(ValidatorComplexEntity)}.Data"),
            modelBuilder);
    }

    [Fact]
    public void Default_json_column_name_of_nested_complex_property_is_made_unique_against_other_json_columns()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorNestedJsonEntity>(b =>
        {
            b.ComplexProperty(e => e.Outer, ob => ob.ComplexProperty(o => o.Document).ToJson());
            b.ComplexProperty(e => e.Reserved).ToJson("Outer_Document1");
        });

        var model = Validate(modelBuilder);

        // Outer_Document is used by a property and Outer_Document1 by another JSON column
        var entityType = model.FindEntityType(typeof(ValidatorNestedJsonEntity))!;
        var table = model.GetRelationalModel().Tables.Single();
        Assert.Equal("Outer_Document1", table.FindColumn(entityType.FindComplexProperty(nameof(ValidatorNestedJsonEntity.Reserved))!)!.Name);
        Assert.Equal("Outer_Document2", table.FindColumn(GetDocumentProperty(entityType))!.Name);
    }

    [Fact]
    public void Default_json_column_name_of_nested_complex_property_is_made_unique_against_explicit_json_column_name()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorNestedJsonEntity>(b =>
        {
            b.Ignore(e => e.Outer_Document);
            b.ComplexProperty(e => e.Outer, ob => ob.ComplexProperty(o => o.Document).ToJson());
            b.ComplexProperty(e => e.Reserved).ToJson("Outer_Document");
        });

        var model = Validate(modelBuilder);

        // The explicit name is kept, and the default name of the nested JSON column is made unique
        var entityType = model.FindEntityType(typeof(ValidatorNestedJsonEntity))!;
        var table = model.GetRelationalModel().Tables.Single();
        Assert.Equal("Outer_Document", table.FindColumn(entityType.FindComplexProperty(nameof(ValidatorNestedJsonEntity.Reserved))!)!.Name);
        Assert.Equal("Outer_Document1", table.FindColumn(GetDocumentProperty(entityType))!.Name);
    }

    [Fact]
    public void Default_json_column_name_of_inherited_nested_complex_property_is_made_unique_in_all_tpc_tables()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorNestedJsonTpcBase>(b =>
        {
            b.UseTpcMappingStrategy();
            b.ComplexProperty(e => e.Outer, ob => ob.ComplexProperty(o => o.Document).ToJson());
        });
        modelBuilder.Entity<ValidatorNestedJsonTpcFirst>(b => b.Property(e => e.Note).HasColumnName("Outer_Document"));
        modelBuilder.Entity<ValidatorNestedJsonTpcSecond>(b => b.Property(e => e.Note).HasColumnName("Outer_Document1"));

        var model = Validate(modelBuilder);

        // The JSON column name isn't specific to a table, so it has to be free in both tables
        var documentProperty = GetDocumentProperty(model.FindEntityType(typeof(ValidatorNestedJsonTpcBase))!);
        Assert.All(
            model.GetRelationalModel().Tables,
            table => Assert.Equal("Outer_Document2", table.FindColumn(documentProperty)!.Name));
    }

    [Fact]
    public void Throws_when_default_json_column_name_of_nested_complex_property_is_used_by_another_property_in_view()
    {
        // Default JSON column names are only made unique in tables with keys
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorNestedJsonEntity>(b =>
        {
            b.ToView("NestedJsonView");
            b.Ignore(e => e.Reserved);
            b.ComplexProperty(e => e.Outer, ob => ob.ComplexProperty(o => o.Document).ToJson());
        });

        VerifyError(
            RelationalStrings.ComplexPropertyJsonColumnUsedByProperty(
                $"{nameof(ValidatorNestedJsonEntity)}.{nameof(ValidatorNestedJsonEntity.Outer)}#{nameof(ValidatorNestedJsonOuter)}.{nameof(ValidatorNestedJsonOuter.Document)}",
                "Outer_Document",
                "NestedJsonView",
                $"{nameof(ValidatorNestedJsonEntity)}.{nameof(ValidatorNestedJsonEntity.Outer_Document)}"),
            modelBuilder);
    }

    [Fact]
    public void Throws_when_default_json_column_name_of_nested_complex_property_is_used_by_another_property_in_keyless_table()
    {
        // Default JSON column names are only made unique in tables with keys
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorNestedJsonEntity>(b =>
        {
            b.HasNoKey().ToTable("NestedJsonTable");
            b.Ignore(e => e.Reserved);
            b.ComplexProperty(e => e.Outer, ob => ob.ComplexProperty(o => o.Document).ToJson());
        });

        VerifyError(
            RelationalStrings.ComplexPropertyJsonColumnUsedByProperty(
                $"{nameof(ValidatorNestedJsonEntity)}.{nameof(ValidatorNestedJsonEntity.Outer)}#{nameof(ValidatorNestedJsonOuter)}.{nameof(ValidatorNestedJsonOuter.Document)}",
                "Outer_Document",
                "NestedJsonTable",
                $"{nameof(ValidatorNestedJsonEntity)}.{nameof(ValidatorNestedJsonEntity.Outer_Document)}"),
            modelBuilder);
    }

    [Fact]
    public void Default_nested_json_column_name_skips_an_owned_json_column()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorNestedJsonOwnedEntity>(b =>
        {
            b.OwnsOne(e => e.Reserved, owned => owned.ToJson("Outer_Document1"));
            b.ComplexProperty(e => e.Outer, ob => ob.ComplexProperty(o => o.Document).ToJson());
        });

        var model = Validate(modelBuilder);
        var entityType = model.FindEntityType(typeof(ValidatorNestedJsonOwnedEntity))!;
        var table = model.GetRelationalModel().Tables.Single();
        Assert.Equal("Outer_Document2", table.FindColumn(GetDocumentProperty(entityType))!.Name);
    }

    // With renamedFor, the scalar's column name configured for the table or view overrides the JSON column's name configured for it
    [Theory, InlineData(null), InlineData(StoreObjectType.Table), InlineData(StoreObjectType.View)]
    public void Explicit_nested_json_column_name_is_distinct_from_the_default_mapping_of_a_renamed_scalar(StoreObjectType? renamedFor)
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorNestedJsonEntity>(b =>
        {
            if (renamedFor == StoreObjectType.View)
            {
                b.ToView("Rows");
            }
            else
            {
                b.ToTable("Rows");
            }

            b.Ignore(e => e.Reserved);
            b.ComplexProperty(
                e => e.Outer, outer =>
                {
                    var marker = outer.Property(e => e.Marker).HasColumnName(renamedFor == null ? "Note" : "Outer_Marker");
                    if (renamedFor is { } storeObjectType)
                    {
                        marker.Metadata.SetColumnName("Note", StoreObjectIdentifier.Create(b.Metadata, storeObjectType)!.Value);
                    }

                    outer.ComplexProperty(e => e.Document).ToJson("Outer_Marker");
                });
        });

        var model = Validate(modelBuilder);
        var entityType = model.FindEntityType(typeof(ValidatorNestedJsonEntity))!;
        var marker = entityType.FindComplexProperty(nameof(ValidatorNestedJsonEntity.Outer))!.ComplexType
            .FindProperty(nameof(ValidatorNestedJsonOuter.Marker))!;
        var document = GetDocumentProperty(entityType);
        var relationalModel = model.GetRelationalModel();
        ITableBase table = renamedFor == StoreObjectType.View ? relationalModel.Views.Single() : relationalModel.Tables.Single();
        Assert.Equal("Note", table.FindColumn(marker)!.Name);
        Assert.Equal("Outer_Marker", table.FindColumn(document)!.Name);

        var defaultTable = entityType.GetDefaultMappings().Single().Table;
        Assert.Equal("Note", defaultTable.FindColumn(marker)!.Name);
        Assert.Equal("Outer_Marker", defaultTable.FindColumn(document)!.Name);
    }

    [Fact]
    public void Throws_when_two_json_complex_properties_share_a_view_column()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorNestedJsonEntity>(b =>
        {
            b.ToView("NestedJsonView");
            b.Ignore(e => e.Outer_Document);
            b.ComplexProperty(e => e.Outer, outer => outer.ComplexProperty(e => e.Document).ToJson("Shared"));
            b.ComplexProperty(e => e.Reserved).ToJson("Shared");
        });

        VerifyError(
            RelationalStrings.ComplexPropertiesSharedJsonColumn(
                $"{nameof(ValidatorNestedJsonEntity)}.{nameof(ValidatorNestedJsonEntity.Outer)}#{nameof(ValidatorNestedJsonOuter)}.{nameof(ValidatorNestedJsonOuter.Document)}",
                $"{nameof(ValidatorNestedJsonEntity)}.{nameof(ValidatorNestedJsonEntity.Reserved)}",
                "Shared",
                "NestedJsonView"),
            modelBuilder);
    }

    [Fact]
    public void Throws_when_json_column_name_of_complex_property_is_used_by_another_property_in_view()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorNestedJsonEntity>(b =>
        {
            b.ToView("NestedJsonView");
            b.Ignore(e => e.Reserved);
            b.ComplexProperty(e => e.Outer, ob => ob.ComplexProperty(o => o.Document).ToJson("Outer_Document"));
        });

        VerifyError(
            RelationalStrings.ComplexPropertyJsonColumnUsedByProperty(
                $"{nameof(ValidatorNestedJsonEntity)}.{nameof(ValidatorNestedJsonEntity.Outer)}#{nameof(ValidatorNestedJsonOuter)}.{nameof(ValidatorNestedJsonOuter.Document)}",
                "Outer_Document",
                "NestedJsonView",
                $"{nameof(ValidatorNestedJsonEntity)}.{nameof(ValidatorNestedJsonEntity.Outer_Document)}"),
            modelBuilder);
    }

    [Fact]
    public void Index_on_inherited_nested_json_complex_property_is_mapped_to_all_tpc_tables()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorNestedJsonTpcBase>(b =>
        {
            b.UseTpcMappingStrategy();
            b.ComplexProperty(e => e.Outer, ob => ob.ComplexProperty(o => o.Document).ToJson());
            b.HasIndex(e => e.Outer.Document);
        });
        modelBuilder.Entity<ValidatorNestedJsonTpcFirst>();
        modelBuilder.Entity<ValidatorNestedJsonTpcSecond>();

        var model = Validate(modelBuilder);

        Assert.DoesNotContain(LoggerFactory.Log, l => l.Id == RelationalEventId.AllIndexPropertiesNotMappedToAnyTable);
        Assert.All(
            model.GetRelationalModel().Tables,
            table => Assert.Equal("Outer_Document", Assert.Single(Assert.Single(table.Indexes).Columns).Name));
    }

    [Fact]
    public void Inherited_nested_json_complex_property_is_mapped_only_to_its_declaring_tpt_table()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorNestedJsonTpcBase>(b =>
        {
            b.UseTptMappingStrategy().ToTable("BaseTable");
            b.ComplexProperty(e => e.Outer, ob => ob.ComplexProperty(o => o.Document).ToJson());
        });
        modelBuilder.Entity<ValidatorNestedJsonTpcFirst>().ToTable("FirstTable");
        modelBuilder.Entity<ValidatorNestedJsonTpcSecond>().ToTable("SecondTable");

        var model = Validate(modelBuilder);
        var documentProperty = GetDocumentProperty(model.FindEntityType(typeof(ValidatorNestedJsonTpcBase))!);
        var baseTable = StoreObjectIdentifier.Table("BaseTable");
        Assert.Equal("Outer_Document", documentProperty.ComplexType.GetContainerColumnName(baseTable));
        Assert.Null(documentProperty.ComplexType.GetContainerColumnName(StoreObjectIdentifier.Table("FirstTable")));
        Assert.Null(documentProperty.ComplexType.GetContainerColumnName(StoreObjectIdentifier.Table("SecondTable")));
        Assert.Equal([baseTable], documentProperty.GetMappedStoreObjects(StoreObjectType.Table));
    }

    [Theory, InlineData(true), InlineData(false)]
    public void Throws_for_optional_complex_property_not_identified_by_nested_complex_property(bool toJson)
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorNestedJsonEntity>(b =>
        {
            b.Ignore(e => e.Outer_Document);
            b.Ignore(e => e.Reserved);
            b.ComplexProperty(
                e => e.Outer, ob =>
                {
                    ob.IsRequired(false);
                    ob.Ignore(o => o.Marker);
                    ob.ComplexProperty(
                        o => o.Document, db =>
                        {
                            if (toJson)
                            {
                                db.ToJson();
                                db.Property(d => d.Value).IsRequired(false);
                            }
                            else
                            {
                                db.Property(d => d.Value).IsRequired().Metadata.IsAutoLoaded = false;
                            }
                        });
                });
        });

        // A JSON document with only null values can't be told apart from a missing Outer by the values of its properties, and queries
        // don't read a property that isn't loaded
        VerifyError(
            RelationalStrings.ComplexPropertyOptionalTableSharing(
                nameof(ValidatorNestedJsonEntity), nameof(ValidatorNestedJsonEntity.Outer)),
            modelBuilder);
    }

    [Fact]
    public void Passes_for_optional_complex_property_identified_by_required_nested_json_complex_property()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorNestedJsonEntity>(b =>
        {
            b.Ignore(e => e.Outer_Document);
            b.Ignore(e => e.Reserved);
            b.ComplexProperty(
                e => e.Outer, ob =>
                {
                    ob.IsRequired(false);
                    ob.Ignore(o => o.Marker);
                    ob.ComplexProperty(o => o.Document).ToJson();
                });
        });

        Validate(modelBuilder);
    }

    [Fact]
    public void Passes_for_optional_complex_property_identified_by_required_property_in_nested_complex_property()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorNestedJsonEntity>(b =>
        {
            b.Ignore(e => e.Outer_Document);
            b.Ignore(e => e.Reserved);
            b.ComplexProperty(
                e => e.Outer, ob =>
                {
                    ob.IsRequired(false);
                    ob.Ignore(o => o.Marker);
                    ob.ComplexProperty(o => o.Document, db => db.Property(d => d.Value).IsRequired());
                });
        });

        Validate(modelBuilder);
    }

    private static IComplexProperty GetDocumentProperty(IEntityType entityType)
        => entityType.FindComplexProperty(nameof(ValidatorNestedJsonEntity.Outer))!.ComplexType
            .FindComplexProperty(nameof(ValidatorNestedJsonOuter.Document))!;

    [Fact]
    public void Throws_when_properties_in_complex_type_have_same_json_property_name()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorComplexEntity>()
            .ComplexProperty(
                e => e.ComplexProp, b =>
                {
                    b.ToJson("complex_data");
                    b.Property(x => x.Name).HasJsonPropertyName("nested");
                    b.Property(x => x.Number).HasJsonPropertyName("nested");
                });

        VerifyError(
            RelationalStrings.JsonObjectWithMultiplePropertiesMappedToSameJsonProperty(
                "Name",
                "Number",
                "ValidatorComplexEntity.ComplexProp#ValidatorComplexType",
                "nested"),
            modelBuilder);
    }

    [Fact]
    public void Throws_when_nested_json_entities_have_same_json_property_name()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityBasic>(b =>
        {
            b.ComplexProperty(
                x => x.OwnedReference, bb =>
                {
                    bb.ToJson("reference");
                    bb.ComplexProperty(x => x.NestedReference, bbb => bbb.HasJsonPropertyName("nested"));
                    bb.ComplexCollection(x => x.NestedCollection, bbb => bbb.HasJsonPropertyName("nested"));
                });
            b.Ignore(x => x.OwnedCollection);
        });

        VerifyError(
            RelationalStrings.JsonObjectWithMultiplePropertiesMappedToSameJsonProperty(
                "NestedCollection",
                "NestedReference",
                "ValidatorJsonEntityBasic.OwnedReference#ValidatorJsonOwnedRoot",
                "nested"),
            modelBuilder);
    }

    [Fact]
    public void Throws_when_owned_entity_and_complex_property_mapped_to_same_json_column()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityBasic>(b =>
        {
            b.OwnsOne(
                x => x.OwnedReference, bb =>
                {
                    bb.ToJson("json_data");
                    bb.Ignore(x => x.NestedReference);
                    bb.Ignore(x => x.NestedCollection);
                });
            b.ComplexCollection(
                x => x.OwnedCollection, cb =>
                {
                    cb.ToJson("json_data");
                    cb.Ignore(x => x.NestedReference);
                    cb.Ignore(x => x.NestedCollection);
                });
        });

        VerifyError(
            RelationalStrings.JsonEntityMultipleRootsMappedToTheSameJsonColumn(
                "json_data", nameof(ValidatorJsonEntityBasic)),
            modelBuilder);
    }

    [Fact]
    public void Throws_when_nested_complex_property_in_json_complex_type_is_mapped_to_json_column()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityBasic>(b =>
        {
            b.Ignore(x => x.OwnedCollection);
            b.ComplexProperty(
                x => x.OwnedReference, cb =>
                {
                    cb.ToJson("json_data");
                    cb.ComplexProperty(x => x.NestedReference, nb => nb.ToJson("nested_json_data"));
                    cb.Ignore(x => x.NestedCollection);
                });
        });

        VerifyError(
            RelationalStrings.NestedComplexPropertyJsonColumn(
                "ValidatorJsonEntityBasic.OwnedReference#ValidatorJsonOwnedRoot.NestedReference",
                "nested_json_data",
                "ValidatorJsonEntityBasic.OwnedReference#ValidatorJsonOwnedRoot",
                "json_data"),
            modelBuilder);
    }

    [Fact]
    public void Throws_when_complex_property_in_json_owned_entity_is_mapped_to_json_column()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityBasic>(b =>
        {
            b.Ignore(x => x.OwnedCollection);
            b.OwnsOne(
                x => x.OwnedReference, bb =>
                {
                    bb.ToJson("json_data");
                    bb.ComplexProperty(x => x.NestedReference, nb => nb.ToJson("nested_json_data"));
                    bb.Ignore(x => x.NestedCollection);
                });
        });

        VerifyError(
            RelationalStrings.NestedComplexPropertyJsonColumn(
                "ValidatorJsonOwnedRoot.NestedReference",
                "nested_json_data",
                "ValidatorJsonOwnedRoot",
                "json_data"),
            modelBuilder);
    }

    [Fact]
    public void Throws_when_complex_property_on_json_owned_collection()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityOwnedWithComplex>(b =>
        {
            b.Ignore(x => x.OwnedReference);
            b.OwnsMany(
                x => x.OwnedCollection, bb =>
                {
                    bb.ToJson();
                    bb.ComplexProperty(x => x.Complex);
                    bb.Ignore(x => x.NestedReference);
                    bb.Ignore(x => x.NestedCollection);
                });
        });

        VerifyError(
            RelationalStrings.ComplexPropertyInJsonOwnedCollection(
                "ValidatorJsonOwnedWithComplex.Complex", "ValidatorJsonOwnedWithComplex"),
            modelBuilder);
    }

    [Fact]
    public void Throws_when_complex_property_on_owned_reference_in_json_owned_collection()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityOwnedWithComplex>(b =>
        {
            b.Ignore(x => x.OwnedReference);
            b.OwnsMany(
                x => x.OwnedCollection, bb =>
                {
                    bb.ToJson();
                    bb.Ignore(x => x.Complex);
                    bb.OwnsOne(x => x.NestedReference, nb => nb.ComplexProperty(x => x.Complex));
                    bb.Ignore(x => x.NestedCollection);
                });
        });

        VerifyError(
            RelationalStrings.ComplexPropertyInJsonOwnedCollection(
                "ValidatorJsonOwnedWithComplexLeaf.Complex", "ValidatorJsonOwnedWithComplexLeaf"),
            modelBuilder);
    }

    [Fact]
    public void Throws_when_complex_property_on_owned_collection_in_json_owned_reference()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityOwnedWithComplex>(b =>
        {
            b.Ignore(x => x.OwnedCollection);
            b.OwnsOne(
                x => x.OwnedReference, bb =>
                {
                    bb.ToJson();
                    bb.Ignore(x => x.Complex);
                    bb.Ignore(x => x.NestedReference);
                    bb.OwnsMany(x => x.NestedCollection, nb => nb.ComplexProperty(x => x.Complex));
                });
        });

        VerifyError(
            RelationalStrings.ComplexPropertyInJsonOwnedCollection(
                "ValidatorJsonOwnedWithComplexLeaf.Complex", "ValidatorJsonOwnedWithComplexLeaf"),
            modelBuilder);
    }

    [Fact]
    public void Passes_for_complex_properties_on_json_owned_references()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityOwnedWithComplex>(b =>
        {
            b.Ignore(x => x.OwnedCollection);
            b.OwnsOne(
                x => x.OwnedReference, bb =>
                {
                    bb.ToJson();
                    bb.ComplexProperty(x => x.Complex);
                    bb.OwnsOne(x => x.NestedReference, nb => nb.ComplexProperty(x => x.Complex));
                    bb.Ignore(x => x.NestedCollection);
                });
        });

        Validate(modelBuilder);
    }

    [Fact]
    public void Json_complex_properties_on_same_owned_type_under_two_navigations_throws()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityOwnerBase>().OwnsOne(
            x => x.Owned, bb =>
            {
                bb.ComplexProperty(x => x.Complex, cb => cb.ToJson("json_data"));
                bb.Ignore(x => x.NestedReference);
                bb.Ignore(x => x.NestedCollection);
            });

        // The default names are prefixed with the navigations, so they only collide when named explicitly
        modelBuilder.Entity<ValidatorJsonEntityOwnerDerived>().OwnsOne(
            x => x.DerivedOwned, bb =>
            {
                bb.ComplexProperty(x => x.Complex, cb => cb.ToJson("json_data"));
                bb.Ignore(x => x.NestedReference);
                bb.Ignore(x => x.NestedCollection);
            });

        VerifyError(
            RelationalStrings.ComplexPropertiesSharedJsonColumn(
                "ValidatorJsonEntityOwnerBase.Owned#ValidatorJsonOwnedWithComplex.Complex",
                "ValidatorJsonEntityOwnerDerived.DerivedOwned#ValidatorJsonOwnedWithComplex.Complex",
                "json_data",
                nameof(ValidatorJsonEntityOwnerBase)),
            modelBuilder);
    }

    [Fact]
    public void Throws_when_complex_properties_on_base_and_derived_types_are_mapped_to_same_json_column()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityInheritanceBase>(
            b => b.ComplexProperty(x => x.ReferenceOnBase, cb => cb.ToJson("json_data")));
        modelBuilder.Entity<ValidatorJsonEntityInheritanceDerived>(b =>
        {
            b.ComplexProperty(x => x.ReferenceOnDerived, cb => cb.ToJson("json_data"));
            b.Ignore(x => x.CollectionOnDerived);
        });

        VerifyError(
            RelationalStrings.ComplexPropertiesSharedJsonColumn(
                "ValidatorJsonEntityInheritanceBase.ReferenceOnBase",
                "ValidatorJsonEntityInheritanceDerived.ReferenceOnDerived",
                "json_data",
                nameof(ValidatorJsonEntityInheritanceBase)),
            modelBuilder);
    }

    [Fact]
    public void Passes_for_complex_properties_on_sibling_types_mapped_to_same_json_column()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityInheritanceBase>().Ignore(x => x.ReferenceOnBase);
        modelBuilder.Entity<ValidatorJsonEntityInheritanceDerived>(b =>
        {
            b.ComplexProperty(x => x.ReferenceOnDerived, cb => cb.ToJson("json_data"));
            b.Ignore(x => x.CollectionOnDerived);
        });
        modelBuilder.Entity<ValidatorJsonEntityInheritanceSibling>(
            b => b.ComplexProperty(x => x.ReferenceOnSibling, cb => cb.ToJson("json_data")));

        Validate(modelBuilder);
    }

    [Fact]
    public void Throws_when_complex_collection_and_complex_property_on_sibling_types_are_mapped_to_same_json_column()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityInheritanceBase>().Ignore(x => x.ReferenceOnBase);
        modelBuilder.Entity<ValidatorJsonEntityInheritanceDerived>(b =>
        {
            b.Ignore(x => x.ReferenceOnDerived);
            b.ComplexCollection(x => x.CollectionOnDerived, cb => cb.ToJson("json_data"));
        });
        modelBuilder.Entity<ValidatorJsonEntityInheritanceSibling>(
            b => b.ComplexProperty(x => x.ReferenceOnSibling, cb => cb.ToJson("json_data")));

        VerifyError(
            RelationalStrings.ComplexCollectionSharedJsonColumn(
                "ValidatorJsonEntityInheritanceDerived.CollectionOnDerived",
                "ValidatorJsonEntityInheritanceSibling.ReferenceOnSibling",
                "json_data",
                nameof(ValidatorJsonEntityInheritanceBase)),
            modelBuilder);
    }

    [Fact]
    public void Throws_when_complex_properties_on_principal_and_dependent_sharing_table_are_mapped_to_same_json_column()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonTableSplittingPrincipal>(b =>
        {
            b.ToTable("Shared");
            b.HasOne(x => x.Dependent).WithOne().HasForeignKey<ValidatorJsonTableSplittingDependent>(x => x.Id);
            b.ComplexProperty(x => x.Data, cb => cb.ToJson("json_data"));
        });
        modelBuilder.Entity<ValidatorJsonTableSplittingDependent>(b =>
        {
            b.ToTable("Shared");
            b.ComplexProperty(x => x.Data, cb => cb.ToJson("json_data"));
        });

        VerifyError(
            RelationalStrings.ComplexPropertiesSharedJsonColumn(
                "ValidatorJsonTableSplittingDependent.Data",
                "ValidatorJsonTableSplittingPrincipal.Data",
                "json_data",
                "Shared"),
            modelBuilder);
    }

    [Fact]
    public void Does_not_warn_for_optional_dependent_identified_by_required_json_complex_property()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonTableSplittingPrincipal>(b =>
        {
            b.ToTable("Shared");
            b.HasOne(x => x.Dependent).WithOne().HasForeignKey<ValidatorJsonTableSplittingDependent>(x => x.Id);
            b.ComplexProperty(x => x.Data, cb => cb.ToJson("principal_data"));
        });
        modelBuilder.Entity<ValidatorJsonTableSplittingDependent>(b =>
        {
            b.ToTable("Shared");
            b.ComplexProperty(x => x.Data, cb => cb.ToJson("dependent_data"));
        });

        var definition =
            RelationalResources.LogOptionalDependentWithoutIdentifyingProperty(new TestLogger<TestRelationalLoggingDefinitions>());
        VerifyLogDoesNotContain(definition.GenerateMessage(nameof(ValidatorJsonTableSplittingDependent)), modelBuilder);
    }

    [Fact]
    public void Does_not_warn_for_optional_dependent_identified_by_required_json_complex_collection()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonTableSplittingPrincipal>(b =>
        {
            b.ToTable("Shared");
            b.Ignore(x => x.Dependent);
            b.HasOne<ValidatorJsonTableSplittingCollectionDependent>().WithOne()
                .HasForeignKey<ValidatorJsonTableSplittingCollectionDependent>(x => x.Id);
            b.ComplexProperty(x => x.Data, cb => cb.ToJson("principal_data"));
        });
        modelBuilder.Entity<ValidatorJsonTableSplittingCollectionDependent>(b =>
        {
            b.ToTable("Shared");
            b.ComplexCollection(x => x.Data, cb => cb.ToJson("dependent_data"));
        });

        var definition =
            RelationalResources.LogOptionalDependentWithoutIdentifyingProperty(new TestLogger<TestRelationalLoggingDefinitions>());
        VerifyLogDoesNotContain(definition.GenerateMessage(nameof(ValidatorJsonTableSplittingCollectionDependent)), modelBuilder);
    }

    [Fact]
    public void Throws_when_complex_properties_on_sibling_type_and_dependent_of_other_sibling_are_mapped_to_same_json_column()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityInheritanceBase>().Ignore(x => x.ReferenceOnBase);
        modelBuilder.Entity<ValidatorJsonEntityInheritanceDerived>(b =>
        {
            b.Ignore(x => x.ReferenceOnDerived);
            b.Ignore(x => x.CollectionOnDerived);
            b.HasOne<ValidatorJsonTableSplittingDependent>().WithOne().HasForeignKey<ValidatorJsonTableSplittingDependent>(x => x.Id);
        });
        modelBuilder.Entity<ValidatorJsonEntityInheritanceSibling>(
            b => b.ComplexProperty(x => x.ReferenceOnSibling, cb => cb.ToJson("json_data")));
        modelBuilder.Entity<ValidatorJsonTableSplittingDependent>(b =>
        {
            b.ToTable(nameof(ValidatorJsonEntityInheritanceBase));
            b.ComplexProperty(x => x.Data, cb => cb.ToJson("json_data"));
        });

        // Querying the dependent doesn't filter by the principal's discriminator, so it would read the sibling's JSON
        VerifyError(
            RelationalStrings.ComplexPropertiesSharedJsonColumn(
                "ValidatorJsonEntityInheritanceSibling.ReferenceOnSibling",
                "ValidatorJsonTableSplittingDependent.Data",
                "json_data",
                nameof(ValidatorJsonEntityInheritanceBase)),
            modelBuilder);
    }

    [Fact]
    public void Throws_when_complex_properties_on_derived_type_and_dependent_of_base_type_are_mapped_to_same_json_column()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityInheritanceBase>(b =>
        {
            b.Ignore(x => x.ReferenceOnBase);
            b.HasOne<ValidatorJsonTableSplittingDependent>().WithOne().HasForeignKey<ValidatorJsonTableSplittingDependent>(x => x.Id);
        });
        modelBuilder.Entity<ValidatorJsonEntityInheritanceDerived>(b =>
        {
            b.Ignore(x => x.ReferenceOnDerived);
            b.Ignore(x => x.CollectionOnDerived);
        });
        modelBuilder.Entity<ValidatorJsonEntityInheritanceSibling>(
            b => b.ComplexProperty(x => x.ReferenceOnSibling, cb => cb.ToJson("json_data")));
        modelBuilder.Entity<ValidatorJsonTableSplittingDependent>(b =>
        {
            b.ToTable(nameof(ValidatorJsonEntityInheritanceBase));
            b.ComplexProperty(x => x.Data, cb => cb.ToJson("json_data"));
        });

        VerifyError(
            RelationalStrings.ComplexPropertiesSharedJsonColumn(
                "ValidatorJsonEntityInheritanceSibling.ReferenceOnSibling",
                "ValidatorJsonTableSplittingDependent.Data",
                "json_data",
                nameof(ValidatorJsonEntityInheritanceBase)),
            modelBuilder);
    }

    [Fact]
    public void Throws_when_complex_properties_on_derived_principal_and_dependent_sharing_table_are_mapped_to_same_json_column()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityInheritanceBase>().Ignore(x => x.ReferenceOnBase);
        modelBuilder.Entity<ValidatorJsonEntityInheritanceDerived>(b =>
        {
            b.ComplexProperty(x => x.ReferenceOnDerived, cb => cb.ToJson("json_data"));
            b.Ignore(x => x.CollectionOnDerived);
            b.HasOne<ValidatorJsonTableSplittingDependent>().WithOne().HasForeignKey<ValidatorJsonTableSplittingDependent>(x => x.Id);
        });
        modelBuilder.Entity<ValidatorJsonEntityInheritanceSibling>().Ignore(x => x.ReferenceOnSibling);
        modelBuilder.Entity<ValidatorJsonTableSplittingDependent>(b =>
        {
            b.ToTable(nameof(ValidatorJsonEntityInheritanceBase));
            b.ComplexProperty(x => x.Data, cb => cb.ToJson("json_data"));
        });

        VerifyError(
            RelationalStrings.ComplexPropertiesSharedJsonColumn(
                "ValidatorJsonEntityInheritanceDerived.ReferenceOnDerived",
                "ValidatorJsonTableSplittingDependent.Data",
                "json_data",
                nameof(ValidatorJsonEntityInheritanceBase)),
            modelBuilder);
    }

    [Fact]
    public void Passes_for_complex_properties_on_sibling_dependent_types_mapped_to_same_json_column()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonTableSplittingPrincipal>(b =>
        {
            b.ToTable("Shared");
            b.HasOne(x => x.Dependent).WithOne().HasForeignKey<ValidatorJsonTableSplittingDependent>(x => x.Id);
            b.ComplexProperty(x => x.Data, cb => cb.ToJson("principal_data"));
        });
        modelBuilder.Entity<ValidatorJsonTableSplittingDependent>(b =>
        {
            b.ToTable("Shared");
            b.ComplexProperty(x => x.Data, cb => cb.ToJson("dependent_data"));
        });
        modelBuilder.Entity<ValidatorJsonTableSplittingDependentA>(b => b.ComplexProperty(x => x.Extra, cb => cb.ToJson("extra")));
        modelBuilder.Entity<ValidatorJsonTableSplittingDependentB>(b => b.ComplexProperty(x => x.Extra, cb => cb.ToJson("extra")));

        Validate(modelBuilder);
    }

    [Fact]
    public void Throws_when_owned_entity_and_complex_property_on_base_and_derived_types_are_mapped_to_same_json_column()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityInheritanceBase>(
            b => b.OwnsOne(x => x.ReferenceOnBase, ob => ob.ToJson("json_data")));
        modelBuilder.Entity<ValidatorJsonEntityInheritanceDerived>(b =>
        {
            b.ComplexProperty(x => x.ReferenceOnDerived, cb => cb.ToJson("json_data"));
            b.Ignore(x => x.CollectionOnDerived);
        });

        VerifyError(
            RelationalStrings.JsonEntityMultipleRootsMappedToTheSameJsonColumn(
                "json_data", nameof(ValidatorJsonEntityInheritanceBase)),
            modelBuilder);
    }

    [Fact]
    public void Throws_when_owned_entity_and_complex_property_on_sibling_types_are_mapped_to_same_json_column()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityInheritanceBase>().Ignore(x => x.ReferenceOnBase);
        modelBuilder.Entity<ValidatorJsonEntityInheritanceDerived>(b =>
        {
            b.OwnsOne(x => x.ReferenceOnDerived, ob => ob.ToJson("json_data"));
            b.Ignore(x => x.CollectionOnDerived);
        });
        modelBuilder.Entity<ValidatorJsonEntityInheritanceSibling>(
            b => b.ComplexProperty(x => x.ReferenceOnSibling, cb => cb.ToJson("json_data")));

        VerifyError(
            RelationalStrings.JsonEntityMultipleRootsMappedToTheSameJsonColumn(
                "json_data", nameof(ValidatorJsonEntityInheritanceBase)),
            modelBuilder);
    }

    [Fact]
    public void Throws_when_owned_entities_on_sibling_types_are_mapped_to_same_json_column()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityInheritanceBase>().Ignore(x => x.ReferenceOnBase);
        modelBuilder.Entity<ValidatorJsonEntityInheritanceDerived>(b =>
        {
            b.OwnsOne(x => x.ReferenceOnDerived, ob => ob.ToJson("json_data"));
            b.Ignore(x => x.CollectionOnDerived);
        });
        modelBuilder.Entity<ValidatorJsonEntityInheritanceSibling>(
            b => b.OwnsOne(x => x.ReferenceOnSibling, ob => ob.ToJson("json_data")));

        VerifyError(
            RelationalStrings.JsonEntityMultipleRootsMappedToTheSameJsonColumn(
                "json_data", nameof(ValidatorJsonEntityInheritanceBase)),
            modelBuilder);
    }

    [Fact]
    public void Throws_when_owned_entity_and_nested_json_complex_collection_are_mapped_to_same_json_column_on_view()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonViewEntity>(b =>
        {
            b.ToView("NestedJsonView");
            b.OwnsOne(x => x.Owned, ob => ob.ToJson("Payload"));
            b.ComplexProperty(x => x.Shipping, cb => cb.ComplexCollection(x => x.Parcels).ToJson("Payload"));
        });

        VerifyError(
            RelationalStrings.JsonEntityMultipleRootsMappedToTheSameJsonColumn("Payload", "NestedJsonView"),
            modelBuilder);
    }

    [Fact]
    public void Passes_for_complex_properties_on_base_and_derived_types_mapped_to_same_json_column_with_TPT()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityInheritanceBase>(b =>
        {
            b.UseTptMappingStrategy();
            b.ComplexProperty(x => x.ReferenceOnBase, cb => cb.ToJson("json_data"));
        });
        modelBuilder.Entity<ValidatorJsonEntityInheritanceDerived>(b =>
        {
            b.ComplexProperty(x => x.ReferenceOnDerived, cb => cb.ToJson("json_data"));
            b.Ignore(x => x.CollectionOnDerived);
        });

        Validate(modelBuilder);
    }

    [Fact]
    public void Throws_when_complex_properties_on_base_and_derived_types_are_mapped_to_same_json_column_with_TPC()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityInheritanceBase>(b =>
        {
            b.UseTpcMappingStrategy();
            b.ComplexProperty(x => x.ReferenceOnBase, cb => cb.ToJson("json_data"));
        });
        modelBuilder.Entity<ValidatorJsonEntityInheritanceDerived>(b =>
        {
            b.ComplexProperty(x => x.ReferenceOnDerived, cb => cb.ToJson("json_data"));
            b.Ignore(x => x.CollectionOnDerived);
        });

        VerifyError(
            RelationalStrings.ComplexPropertiesSharedJsonColumn(
                "ValidatorJsonEntityInheritanceBase.ReferenceOnBase",
                "ValidatorJsonEntityInheritanceDerived.ReferenceOnDerived",
                "json_data",
                nameof(ValidatorJsonEntityInheritanceDerived)),
            modelBuilder);
    }

    [Fact]
    public void Passes_for_json_complex_property_on_base_type_with_owned_json_entity_in_same_table()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityInheritanceBase>(
            b => b.ComplexProperty(x => x.ReferenceOnBase, cb => cb.ToJson("complex_json")));
        modelBuilder.Entity<ValidatorJsonEntityInheritanceDerived>(b =>
        {
            b.OwnsOne(x => x.ReferenceOnDerived, ob => ob.ToJson("owned_json"));
            b.Ignore(x => x.CollectionOnDerived);
        });

        Validate(modelBuilder);
    }

    [Fact]
    public void Passes_for_complex_properties_on_sibling_types_mapped_to_same_json_column_with_owned_json_entity_in_same_table()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityInheritanceBase>(
            b => b.OwnsOne(x => x.ReferenceOnBase, ob => ob.ToJson("owned_json")));
        modelBuilder.Entity<ValidatorJsonEntityInheritanceDerived>(b =>
        {
            b.ComplexProperty(x => x.ReferenceOnDerived, cb => cb.ToJson("json_data"));
            b.Ignore(x => x.CollectionOnDerived);
        });
        modelBuilder.Entity<ValidatorJsonEntityInheritanceSibling>(
            b => b.ComplexProperty(x => x.ReferenceOnSibling, cb => cb.ToJson("json_data")));

        Validate(modelBuilder);
    }

    [Fact]
    public void Throws_when_owned_entity_property_has_both_column_name_and_json_property_name()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityBasic>(b =>
        {
            b.OwnsOne(
                x => x.OwnedReference, bb =>
                {
                    bb.ToJson("reference");
                    bb.Property(x => x.Name).HasColumnName("column_name").HasJsonPropertyName("json_name");
                    bb.Ignore(x => x.NestedReference);
                    bb.Ignore(x => x.NestedCollection);
                });
            b.Ignore(x => x.OwnedCollection);
        });

        VerifyError(
            RelationalStrings.PropertyBothColumnNameAndJsonPropertyName(
                "ValidatorJsonOwnedRoot.Name",
                "column_name",
                "json_name"),
            modelBuilder);
    }

    [Fact]
    public void Throws_when_complex_property_scalar_has_both_column_name_and_json_property_name()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorComplexEntity>()
            .ComplexProperty(
                e => e.ComplexProp, b =>
                {
                    b.ToJson("complex_data");
                    b.Property(x => x.Name).HasColumnName("column_name").HasJsonPropertyName("json_name");
                });

        VerifyError(
            RelationalStrings.PropertyBothColumnNameAndJsonPropertyName(
                "ValidatorComplexEntity.ComplexProp#ValidatorComplexType.Name",
                "column_name",
                "json_name"),
            modelBuilder);
    }

    protected class ValidatorNestedJsonEntity
    {
        public int Id { get; set; }
        public string Outer_Document { get; set; } = null!;
        public ValidatorNestedJsonOuter Outer { get; set; } = null!;
        public ValidatorNestedJsonDocument Reserved { get; set; } = null!;
    }

    protected class ValidatorNestedJsonOwnedEntity
    {
        public int Id { get; set; }
        public string Outer_Document { get; set; } = null!;
        public ValidatorNestedJsonOuter Outer { get; set; } = null!;
        public ValidatorJsonOwnedBranch Reserved { get; set; } = null!;
    }

    protected class ValidatorNestedJsonOuter
    {
        public string? Marker { get; set; }
        public ValidatorNestedJsonDocument Document { get; set; } = null!;
    }

    protected class ValidatorNestedJsonDocument
    {
        public string Value { get; set; } = null!;
    }

    protected abstract class ValidatorNestedJsonTpcBase
    {
        public int Id { get; set; }
        public ValidatorNestedJsonOuter Outer { get; set; } = null!;
    }

    protected class ValidatorNestedJsonTpcFirst : ValidatorNestedJsonTpcBase
    {
        public string? Note { get; set; }
    }

    protected class ValidatorNestedJsonTpcSecond : ValidatorNestedJsonTpcBase
    {
        public string? Note { get; set; }
    }

    protected class ValidatorComplexEntity
    {
        public int Id { get; set; }
        public ValidatorComplexType ComplexProp { get; set; } = null!;
    }

    protected class ValidatorComplexType
    {
        public string Name { get; set; } = null!;
        public int Number { get; set; }
        public ValidatorNestedComplexType NestedComplex { get; set; } = null!;
    }

    protected class ValidatorNestedComplexType
    {
        public string Value { get; set; } = null!;
        public int Count { get; set; }
    }

    protected class ValidatorJsonEntityBasic
    {
        public int Id { get; set; }
        public ValidatorJsonOwnedRoot OwnedReference { get; set; } = null!;
        public List<ValidatorJsonOwnedRoot> OwnedCollection { get; set; } = null!;
    }

    protected abstract class ValidatorJsonEntityInheritanceAbstract : ValidatorJsonEntityInheritanceBase
    {
        public Guid Guid { get; set; }
    }

    protected class ValidatorJsonEntityInheritanceBase
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public ValidatorJsonOwnedBranch ReferenceOnBase { get; set; } = null!;
    }

    protected class ValidatorJsonEntityInheritanceDerived : ValidatorJsonEntityInheritanceAbstract
    {
        public bool Switch { get; set; }

        public ValidatorJsonOwnedBranch ReferenceOnDerived { get; set; } = null!;

        public List<ValidatorJsonOwnedBranch> CollectionOnDerived { get; set; } = null!;
    }

    protected class ValidatorJsonEntityInheritanceSibling : ValidatorJsonEntityInheritanceBase
    {
        public ValidatorJsonOwnedBranch ReferenceOnSibling { get; set; } = null!;
    }

    protected class ValidatorJsonTableSplittingPrincipal
    {
        public int Id { get; set; }
        public ValidatorJsonOwnedBranch Data { get; set; } = null!;
        public ValidatorJsonTableSplittingDependent? Dependent { get; set; }
    }

    protected class ValidatorJsonTableSplittingDependent
    {
        public int Id { get; set; }
        public ValidatorJsonOwnedBranch Data { get; set; } = null!;
    }

    protected class ValidatorJsonTableSplittingCollectionDependent
    {
        public int Id { get; set; }
        public List<ValidatorJsonOwnedBranch> Data { get; set; } = null!;
    }

    protected class ValidatorJsonTableSplittingDependentA : ValidatorJsonTableSplittingDependent
    {
        public ValidatorJsonOwnedBranch Extra { get; set; } = null!;
    }

    protected class ValidatorJsonTableSplittingDependentB : ValidatorJsonTableSplittingDependent
    {
        public ValidatorJsonOwnedBranch Extra { get; set; } = null!;
    }

    protected class ValidatorJsonOwnedRoot
    {
        public string Name { get; set; } = null!;
        public int Number { get; }

        public ValidatorJsonOwnedBranch NestedReference { get; } = null!;
        public List<ValidatorJsonOwnedBranch> NestedCollection { get; } = null!;
    }

    protected class ValidatorJsonViewEntity
    {
        public int Id { get; set; }
        public ValidatorJsonViewOwned Owned { get; set; } = null!;
        public ValidatorJsonViewShipping Shipping { get; set; } = null!;
    }

    protected class ValidatorJsonViewOwned
    {
        public string Name { get; set; } = null!;
    }

    protected class ValidatorJsonViewShipping
    {
        public string Carrier { get; set; } = null!;
        public List<ValidatorJsonViewParcel> Parcels { get; set; } = [];
    }

    protected class ValidatorJsonViewParcel
    {
        public int Weight { get; set; }
    }

    protected class ValidatorJsonOwnedBranch
    {
        public double Number { get; set; }
    }

    protected class ValidatorJsonEntityOwnedWithComplex
    {
        public int Id { get; set; }
        public ValidatorJsonOwnedWithComplex OwnedReference { get; set; } = null!;
        public List<ValidatorJsonOwnedWithComplex> OwnedCollection { get; set; } = null!;
    }

    protected class ValidatorJsonOwnedWithComplex
    {
        public string Name { get; set; } = null!;
        public ValidatorJsonOwnedBranch Complex { get; set; } = null!;
        public ValidatorJsonOwnedWithComplexLeaf NestedReference { get; set; } = null!;
        public List<ValidatorJsonOwnedWithComplexLeaf> NestedCollection { get; set; } = null!;
    }

    protected class ValidatorJsonEntityOwnerBase
    {
        public int Id { get; set; }
        public ValidatorJsonOwnedWithComplex Owned { get; set; } = null!;
    }

    protected class ValidatorJsonEntityOwnerDerived : ValidatorJsonEntityOwnerBase
    {
        public ValidatorJsonOwnedWithComplex DerivedOwned { get; set; } = null!;
    }

    protected class ValidatorJsonOwnedWithComplexLeaf
    {
        public string Name { get; set; } = null!;
        public ValidatorJsonOwnedBranch Complex { get; set; } = null!;
    }

    protected class ValidatorJsonEntityExplicitOrdinal
    {
        public int Id { get; set; }

        public string Name { get; set; } = null!;

        public List<ValidatorJsonOwnedExplicitOrdinal> OwnedCollection { get; set; } = null!;
    }

    protected class ValidatorJsonOwnedExplicitOrdinal
    {
        public int Ordinal { get; set; }
        public DateTime Date { get; set; }
    }

    protected class ValidatorJsonEntityJsonReferencingRegularEntity
    {
        public int Id { get; set; }
        public ValidatorJsonOwnedReferencingRegularEntity Owned { get; set; } = null!;
    }

    protected class ValidatorJsonOwnedReferencingRegularEntity
    {
        public string Foo { get; set; } = null!;

        public int? Fk { get; }
        public ValidatorJsonEntityReferencedEntity Reference { get; } = null!;
    }

    protected class ValidatorJsonEntityReferencedEntity
    {
        public int Id { get; set; }
        public DateTime Date { get; set; }
    }

    protected class ValidatorJsonEntitySideBySide
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public ValidatorJsonOwnedBranch Reference1 { get; set; } = null!;
        public ValidatorJsonOwnedBranch Reference2 { get; set; } = null!;
        public List<ValidatorJsonOwnedBranch> Collection1 { get; set; } = null!;
        public List<ValidatorJsonOwnedBranch> Collection2 { get; set; } = null!;
    }

    protected class ValidatorJsonEntityTableSplitting
    {
        public int Id { get; set; }
        public ValidatorJsonEntityBasic Link { get; set; } = null!;
    }

    [Fact]
    public void Throw_when_concurrency_token_configured_on_json_mapped_owned_entity()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ValidatorJsonEntityBasic>(b =>
        {
            b.OwnsOne(
                x => x.OwnedReference, bb =>
                {
                    bb.ToJson();
                    bb.Property(x => x.Name).IsConcurrencyToken();
                    bb.Ignore(x => x.NestedCollection);
                    bb.Ignore(x => x.NestedReference);
                });
            b.Ignore(x => x.OwnedCollection);
        });

        VerifyError(
            RelationalStrings.ConcurrencyTokenOnJsonMappedProperty("Name", nameof(ValidatorJsonOwnedRoot)),
            modelBuilder);
    }

    [Fact]
    public void Throw_when_concurrency_token_configured_on_json_mapped_complex_property()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<ValidatorJsonEntityBasic>(b => b.ComplexProperty(
            x => x.OwnedReference, cb =>
            {
                cb.ToJson();
                cb.Property(x => x.Name).IsConcurrencyToken();
                cb.Ignore(x => x.NestedCollection);
                cb.Ignore(x => x.NestedReference);
            }));

        VerifyError(
            RelationalStrings.ConcurrencyTokenOnJsonMappedProperty(
                "Name", "ValidatorJsonEntityBasic.OwnedReference#ValidatorJsonOwnedRoot"),
            modelBuilder);
    }
}
