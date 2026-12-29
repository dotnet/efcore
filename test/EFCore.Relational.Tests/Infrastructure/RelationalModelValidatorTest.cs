// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.Diagnostics.Internal;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using Xunit.Sdk;

// ReSharper disable InconsistentNaming
namespace Microsoft.EntityFrameworkCore.Infrastructure;

public partial class RelationalModelValidatorTest : ModelValidatorTest
{
    public override void Detects_key_property_which_cannot_be_compared()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<WithNonComparableKey>(eb =>
        {
            eb.Property(e => e.Id);
            eb.HasKey(e => e.Id);
        });

        VerifyError(
            CoreStrings.PropertyNotMapped(nameof(NotComparable), nameof(WithNonComparableKey), nameof(WithNonComparableKey.Id)),
            modelBuilder);
    }

    public override void Detects_noncomparable_key_property_with_comparer()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<WithNonComparableKey>(eb =>
        {
            eb.Property(e => e.Id).HasConversion(typeof(NotComparable), typeof(CustomValueComparer<NotComparable>));
            eb.HasKey(e => e.Id);
        });

        VerifyError(
            CoreStrings.PropertyNotMapped(nameof(NotComparable), nameof(WithNonComparableKey), nameof(WithNonComparableKey.Id)),
            modelBuilder);
    }

    public override void Detects_noncomparable_key_property_with_provider_comparer()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<WithNonComparableKey>(eb =>
        {
            eb.Property(e => e.Id).HasConversion(
                typeof(CastingConverter<NotComparable, NotComparable>), null, typeof(CustomValueComparer<NotComparable>));
            eb.HasKey(e => e.Id);
        });

        VerifyError(
            CoreStrings.PropertyNotMapped(nameof(NotComparable), nameof(WithNonComparableKey), nameof(WithNonComparableKey.Id)),
            modelBuilder);
    }

    public override void Detects_unique_index_property_which_cannot_be_compared()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<WithNonComparableUniqueIndex>(eb => eb.HasIndex(e => e.Index).IsUnique());

        VerifyError(
            CoreStrings.PropertyNotMapped(
                nameof(NotComparable), nameof(WithNonComparableUniqueIndex), nameof(WithNonComparableUniqueIndex.Index)),
            modelBuilder);
    }

    public override void Ignores_normal_property_which_cannot_be_compared()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<WithNonComparableNormalProperty>(eb =>
        {
            eb.Property(e => e.Id);
            eb.HasKey(e => e.Id);
            eb.Property(e => e.Foo);
        });

        VerifyError(
            CoreStrings.PropertyNotMapped(
                nameof(NotComparable), nameof(WithNonComparableNormalProperty), nameof(WithNonComparableNormalProperty.Foo)),
            modelBuilder);
    }

    public override void Detects_missing_discriminator_property()
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        var model = modelBuilder.Model;

        var entityA = model.AddEntityType(typeof(A));
        SetPrimaryKey(entityA);
        AddProperties(entityA);

        var entityC = model.AddEntityType(typeof(C));
        entityC.BaseType = entityA;

        Validate(modelBuilder);
    }

    public override void Detects_discriminator_property_on_complex_collection()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<SampleEntity>(eb => eb.ComplexCollection(
            e => e.OtherSamples, ccb =>
            {
                ccb.ToJson();
                var complexType = ccb.Metadata.ComplexType;
                var discriminatorProperty = complexType.AddProperty("Discriminator", typeof(string));
                complexType.SetDiscriminatorProperty(discriminatorProperty);
            }));

        VerifyError(
            CoreStrings.DiscriminatorPropertyNotAllowedOnComplexCollection(
                "SampleEntity.OtherSamples#SampleEntity",
                "SampleEntity.OtherSamples#SampleEntity"),
            modelBuilder);
    }

    public override void Detects_index_on_complex_collection_property()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<EntityWithComplexCollection>(b =>
        {
            b.HasKey(e => e.Id);
            b.ComplexCollection(e => e.Items).ToJson();
        });

        var entityType = (EntityType)modelBuilder.Model.FindEntityType(typeof(EntityWithComplexCollection))!;
        var collectionProperty = entityType.FindComplexProperty(nameof(EntityWithComplexCollection.Items))!;
        entityType.AddIndex([collectionProperty], [[null]], ConfigurationSource.Explicit);

        // Indexing a JSON-mapped complex collection is valid for relational providers
        Validate(modelBuilder);
    }

    public override void Detects_index_traversing_complex_collection()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<EntityWithComplexCollection>(b =>
        {
            b.HasKey(e => e.Id);
            b.ComplexCollection(e => e.Items).ToJson();
        });

        var entityType = (EntityType)modelBuilder.Model.FindEntityType(typeof(EntityWithComplexCollection))!;
        var collectionProperty = entityType.FindComplexProperty(nameof(EntityWithComplexCollection.Items))!;
        var leaf = collectionProperty.ComplexType.FindProperty(nameof(ComplexCollectionItem.Value))!;
        entityType.AddIndex([leaf], [[null]], ConfigurationSource.Explicit);

        // A wildcard JSON-path index over a leaf inside a JSON-mapped complex collection is valid
        // for relational providers — every element of the array is indexed.
        Validate(modelBuilder);
    }

    public override void Detects_key_traversing_complex_collection()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<EntityWithComplexCollection>(b =>
        {
            b.HasKey(e => e.Id);
            b.ComplexCollection(e => e.Items).ToJson();
        });

        var entityType = (EntityType)modelBuilder.Model.FindEntityType(typeof(EntityWithComplexCollection))!;
        var collectionProperty = entityType.FindComplexProperty(nameof(EntityWithComplexCollection.Items))!;
        var leaf = collectionProperty.ComplexType.FindProperty(nameof(ComplexCollectionItem.Value))!;
        entityType.AddKey([leaf], ConfigurationSource.Explicit);

        VerifyError(
            CoreStrings.KeyOnComplexCollection(
                "{'Value'}", nameof(EntityWithComplexCollection), nameof(EntityWithComplexCollection.Items)),
            modelBuilder);
    }

    [Fact] // Issue #26903
    public virtual void Dictionary_string_object_with_explicit_column_type_is_mapped_as_property_not_property_bag()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<BlogWithJsonDictionary>();

        var entityType = modelBuilder.Model.FindEntityType(typeof(BlogWithJsonDictionary))!;
        Assert.Null(entityType.FindNavigation(nameof(BlogWithJsonDictionary.JsonProperty)));

        var property = entityType.FindProperty(nameof(BlogWithJsonDictionary.JsonProperty));
        Assert.NotNull(property);
        Assert.Equal("jsonb", property.GetColumnType());
    }

    [Fact] // Issue #26903
    public virtual void Dictionary_string_object_with_explicit_column_type_reports_unmapped_property_when_provider_has_no_mapping()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<BlogWithJsonDictionary>();

        VerifyError(
            RelationalStrings.PropertyNotMapped(
                "Dictionary<string, object>",
                nameof(BlogWithJsonDictionary),
                nameof(BlogWithJsonDictionary.JsonProperty),
                "jsonb"),
            modelBuilder);
    }

    [Fact] // Issue #26903
    public virtual void Dictionary_string_object_with_explicit_column_type_and_value_converter_is_mapped()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<BlogWithConvertedDictionary>()
            .Property(e => e.JsonProperty)
            .HasConversion(
                v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
                v => JsonSerializer.Deserialize<Dictionary<string, object>>(v, (JsonSerializerOptions?)null)!);

        Validate(modelBuilder);

        var entityType = modelBuilder.Model.FindEntityType(typeof(BlogWithConvertedDictionary))!;
        Assert.Null(entityType.FindNavigation(nameof(BlogWithConvertedDictionary.JsonProperty)));

        var property = entityType.FindProperty(nameof(BlogWithConvertedDictionary.JsonProperty));
        Assert.NotNull(property);
        Assert.Equal("nvarchar(max)", property.GetColumnType());
        Assert.NotNull(property.GetValueConverter());
    }

    [Fact] // Issue #26903
    public virtual void Dictionary_string_object_with_column_name_but_no_column_type_is_still_a_property_bag()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<BlogWithNamedJsonColumn>();

        VerifyError(
            CoreStrings.NonConfiguredNavigationToSharedType(
                nameof(BlogWithNamedJsonColumn.JsonProperty),
                nameof(BlogWithNamedJsonColumn)),
            modelBuilder);
    }

    protected class BlogWithJsonDictionary
    {
        public int Id { get; set; }

        [Column(TypeName = "jsonb")]
        public Dictionary<string, object> JsonProperty { get; set; } = null!;
    }

    protected class BlogWithConvertedDictionary
    {
        public int Id { get; set; }

        [Column(TypeName = "nvarchar(max)")]
        public Dictionary<string, object> JsonProperty { get; set; } = null!;
    }

    protected class BlogWithNamedJsonColumn
    {
        public int Id { get; set; }

        [Column("json_data")]
        public Dictionary<string, object> JsonProperty { get; set; } = null!;
    }

    [Fact]
    public virtual void Detects_index_mixing_json_and_non_json_complex_properties()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<SampleEntity>(b =>
        {
            b.HasKey(e => e.Id);
            b.Ignore(e => e.OtherSamples);
            b.Ignore(e => e.AnotherReferencedEntity);
            b.Ignore(e => e.Number);
            b.ComplexProperty(e => e.ReferencedEntity).ToJson();
            b.HasIndex(e => new { e.Name, e.ReferencedEntity.SampleEntityId });
        });

        VerifyError(
            RelationalStrings.IndexPropertiesMixedJsonAndNonJsonMapping(
                "{'Name', 'SampleEntityId'}", nameof(SampleEntity)),
            modelBuilder);
    }

    [Fact]
    public virtual void Passes_on_index_mixing_json_complex_property_and_scalar()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<SampleEntity>(b =>
        {
            b.HasKey(e => e.Id);
            b.Ignore(e => e.OtherSamples);
            b.Ignore(e => e.AnotherReferencedEntity);
            b.Ignore(e => e.Number);
            b.ComplexProperty(e => e.ReferencedEntity).ToJson();
            b.HasIndex(e => new { e.Name, e.ReferencedEntity });
        });

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Index_entirely_within_json_complex_property_is_allowed()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<SampleEntity>(b =>
        {
            b.HasKey(e => e.Id);
            b.Ignore(e => e.OtherSamples);
            b.Ignore(e => e.AnotherReferencedEntity);
            b.Ignore(e => e.Number);
            b.ComplexProperty(e => e.ReferencedEntity).ToJson();
            b.HasIndex(e => new { e.ReferencedEntity.Id, e.ReferencedEntity.SampleEntityId });
        });

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Passes_on_index_on_complex_property_mapped_to_json()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<SampleEntity>(b =>
        {
            b.HasKey(e => e.Id);
            b.Ignore(e => e.OtherSamples);
            b.Ignore(e => e.AnotherReferencedEntity);
            b.Ignore(e => e.Name);
            b.Ignore(e => e.Number);
            b.ComplexProperty(e => e.ReferencedEntity).ToJson();
            b.HasIndex(e => e.ReferencedEntity);
        });

        var model = Validate(modelBuilder);
        var index = model.FindEntityType(typeof(SampleEntity))!.GetIndexes().Single();
    }

    [Fact]
    public virtual void Passes_on_json_path_index_in_single_complex_collection()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<EntityWithComplexCollection>(b =>
        {
            b.HasKey(e => e.Id);
            b.ComplexCollection(e => e.Items).ToJson();
            b.HasIndex("Items[].Value");
        });

        var model = Validate(modelBuilder);
        var index = model.FindEntityType(typeof(EntityWithComplexCollection))!.GetIndexes().Single();
        Assert.Equal("Value", index.Properties.Single().Name);
        Assert.Equal(new int?[] { null }, index.CollectionIndices!.Single());
    }

    [Fact]
    public virtual void Passes_on_json_path_index_through_nested_complex_collections()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<EntityWithNestedComplexCollections>(b =>
        {
            b.HasKey(e => e.Id);
            b.ComplexCollection(
                e => e.Posts, cb =>
                {
                    cb.ToJson();
                    cb.Property(p => p.Title);
                    cb.ComplexCollection(p => p.Comments, ccb => ccb.Property(c => c.Text));
                });
            b.HasIndex("Posts[0].Comments[1].Text");
        });

        var model = Validate(modelBuilder);
        var index = model.FindEntityType(typeof(EntityWithNestedComplexCollections))!.GetIndexes().Single();
        Assert.Equal("Text", index.Properties.Single().Name);
        Assert.Equal([0, 1], index.CollectionIndices!.Single());
    }

    [Fact]
    public virtual void Passes_on_json_path_index_through_nested_complex_collections_all_elements()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<EntityWithNestedComplexCollections>(b =>
        {
            b.HasKey(e => e.Id);
            b.ComplexCollection(
                e => e.Posts, cb =>
                {
                    cb.ToJson();
                    cb.Property(p => p.Title);
                    cb.ComplexCollection(p => p.Comments, ccb => ccb.Property(c => c.Text));
                });
            b.HasIndex("Posts[].Comments[].Text");
        });

        var model = Validate(modelBuilder);
        var index = model.FindEntityType(typeof(EntityWithNestedComplexCollections))!.GetIndexes().Single();
        Assert.Equal([null, null], index.CollectionIndices!.Single());
    }

    private sealed class EntityWithNestedComplexCollections
    {
        public int Id { get; set; }
        public List<NestedPost> Posts { get; set; } = [];
    }

    private sealed class NestedPost
    {
        public string Title { get; set; } = null!;
        public List<NestedComment> Comments { get; set; } = [];
    }

    private sealed class NestedComment
    {
        public string Text { get; set; } = null!;
    }

    private sealed class EntityWithTwoJsonCollections
    {
        public int Id { get; set; }
        public List<ComplexCollectionItem> ItemsA { get; set; } = [];
        public List<ComplexCollectionItem> ItemsB { get; set; } = [];
    }

    [Fact]
    public virtual void Detects_json_path_index_spanning_multiple_json_columns()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<EntityWithTwoJsonCollections>(b =>
        {
            b.HasKey(e => e.Id);
            b.ComplexCollection(e => e.ItemsA).ToJson("ItemsAJson");
            b.ComplexCollection(e => e.ItemsB).ToJson("ItemsBJson");
            b.HasIndex("ItemsA[].Value", "ItemsB[].Value");
        });

        VerifyError(
            RelationalStrings.JsonPathIndexPropertiesInDifferentJsonColumns(
                "{'Value', 'Value'}", nameof(EntityWithTwoJsonCollections), "ItemsAJson", "ItemsBJson"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_json_path_index_spanning_default_and_explicit_json_columns_on_owned_type()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<OwnerOfTwoJsonCollections>().OwnsOne(
            e => e.Owned, b =>
            {
                b.ComplexCollection(e => e.ItemsA).ToJson();
                b.ComplexCollection(e => e.ItemsB).ToJson("ItemsA");
                b.HasIndex("ItemsA[].Value", "ItemsB[].Value");
            });

        VerifyError(
            RelationalStrings.JsonPathIndexPropertiesInDifferentJsonColumns(
                "{'Value', 'Value'}", nameof(EntityWithTwoJsonCollections), "Owned_ItemsA", "ItemsA"),
            modelBuilder);
    }

    private sealed class OwnerOfTwoJsonCollections
    {
        public int Id { get; set; }
        public EntityWithTwoJsonCollections Owned { get; set; } = null!;
    }

    [Fact]
    public virtual void GetNullableValueFactory_throws_for_index_containing_complex_property()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<SampleEntity>(b =>
        {
            b.HasKey(e => e.Id);
            b.Ignore(e => e.OtherSamples);
            b.Ignore(e => e.AnotherReferencedEntity);
            b.Ignore(e => e.Name);
            b.Ignore(e => e.Number);
            b.ComplexProperty(e => e.ReferencedEntity).ToJson();
            b.HasIndex(e => e.ReferencedEntity);
        });

        var model = Validate(modelBuilder);
        var index = model.FindEntityType(typeof(SampleEntity))!.GetIndexes().Single();

        Assert.Equal(
            CoreStrings.IndexValueFactoryWithComplexProperty(
                "{'ReferencedEntity'}",
                nameof(SampleEntity),
                nameof(SampleEntity.ReferencedEntity)),
            Assert.Throws<InvalidOperationException>(
                index.GetNullableValueFactory<IReadOnlyList<object>>).Message);
    }

    [Fact]
    public virtual void Detects_unique_index_on_complex_property_mapped_to_json()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<SampleEntity>(b =>
        {
            b.HasKey(e => e.Id);
            b.Ignore(e => e.OtherSamples);
            b.Ignore(e => e.AnotherReferencedEntity);
            b.Ignore(e => e.Name);
            b.Ignore(e => e.Number);
            b.ComplexProperty(e => e.ReferencedEntity).ToJson();
            b.HasIndex(e => e.ReferencedEntity).IsUnique();
        });

        VerifyError(
            RelationalStrings.UniqueIndexOnComplexProperty(
                "{'ReferencedEntity'}",
                nameof(SampleEntity),
                nameof(SampleEntity.ReferencedEntity)),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_alternate_key_on_property_in_json_mapped_complex_type()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<SampleEntity>(b =>
        {
            b.HasKey(e => e.Id);
            b.Ignore(e => e.OtherSamples);
            b.Ignore(e => e.AnotherReferencedEntity);
            b.Ignore(e => e.Name);
            b.Ignore(e => e.Number);
            b.ComplexProperty(e => e.ReferencedEntity).ToJson();
            b.HasAlternateKey(e => e.ReferencedEntity.SampleEntityId);
        });

        VerifyError(
            RelationalStrings.KeyPropertyInJsonComplexType(
                "{'SampleEntityId'}",
                nameof(SampleEntity),
                nameof(ReferencedEntity.SampleEntityId)),
            modelBuilder);
    }

    public override void Detects_composite_index_with_scalar_and_complex_properties()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<SampleEntity>(b =>
        {
            b.HasKey(e => e.Id);
            b.Ignore(e => e.OtherSamples);
            b.Ignore(e => e.AnotherReferencedEntity);
            b.Ignore(e => e.Number);
            b.ComplexProperty(e => e.ReferencedEntity);
        });

        var entityType = (EntityType)modelBuilder.Model.FindEntityType(typeof(SampleEntity))!;
        var nameProperty = entityType.FindProperty(nameof(SampleEntity.Name))!;
        var complexProperty = entityType.FindComplexProperty(nameof(SampleEntity.ReferencedEntity))!;
        entityType.AddIndex([nameProperty, complexProperty], ConfigurationSource.Explicit);

        VerifyError(
            RelationalStrings.IndexOnNonJsonComplexProperty(
                "{'Name', 'ReferencedEntity'}",
                nameof(SampleEntity),
                nameof(SampleEntity.ReferencedEntity)),
            modelBuilder);
    }

    public override void Detects_index_on_complex_property()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<SampleEntity>(b =>
        {
            b.HasKey(e => e.Id);
            b.Ignore(e => e.OtherSamples);
            b.Ignore(e => e.AnotherReferencedEntity);
            b.Ignore(e => e.Name);
            b.Ignore(e => e.Number);
            b.ComplexProperty(e => e.ReferencedEntity);
            b.HasIndex(e => e.ReferencedEntity);
        });

        VerifyError(
            RelationalStrings.IndexOnNonJsonComplexProperty(
                "{'ReferencedEntity'}",
                nameof(SampleEntity),
                nameof(SampleEntity.ReferencedEntity)),
            modelBuilder);
    }

    [Fact]
    public virtual void Ignores_bool_with_default_value_false()
    {
        var modelBuilder = CreateConventionModelBuilder();
        var model = modelBuilder.Model;

        var entityType = model.AddEntityType(typeof(E));
        entityType.FindProperty("ImNot")!.SetDefaultValue(false);
        entityType.FindProperty("ImNotUsed")!.SetDefaultValue(false);

        var property = entityType.FindProperty("ImBool")!;
        property.SetDefaultValue(false);
        property.ValueGenerated = ValueGenerated.OnAdd;

        Validate(modelBuilder);

        Assert.DoesNotContain(LoggerFactory.Log, l => l.Level == LogLevel.Warning);
    }

    [Fact]
    public virtual void Bool_with_true_default_value_okay_because_sentinel_set_to_true()
    {
        var modelBuilder = CreateConventionModelBuilder();
        var model = modelBuilder.Model;

        var entityType = model.AddEntityType(typeof(E));
        entityType.FindProperty("ImNot")!.SetDefaultValue(true);
        entityType.FindProperty("ImNotUsed")!.SetDefaultValue(true);

        var property = entityType.FindProperty("ImBool")!;
        property.SetDefaultValue(true);
        property.ValueGenerated = ValueGenerated.OnAdd;

        Assert.True((bool)property.Sentinel!);

        Assert.DoesNotContain(LoggerFactory.Log, l => l.Level == LogLevel.Warning);
    }

    [Fact] // Issue #28509
    public virtual void Bool_with_default_value_and_nullable_backing_field_is_fine()
    {
        var modelBuilder = CreateConventionModelBuilder();
        var model = modelBuilder.Model;

        var entityType = model.AddEntityType(typeof(E2));
        var property = entityType.FindProperty("ImBool")!;
        property.SetField("_imBool");
        property.SetDefaultValue(true);
        property.ValueGenerated = ValueGenerated.OnAdd;

        Assert.DoesNotContain(LoggerFactory.Log, l => l.Level == LogLevel.Warning);
    }

    [Fact]
    public virtual void Detects_bool_with_default_expression()
    {
        var modelBuilder = CreateConventionModelBuilder();
        var model = modelBuilder.Model;

        var entityType = model.AddEntityType(typeof(E));
        entityType.FindProperty("ImNot")!.SetDefaultValueSql("TRUE");
        var property = entityType.FindProperty("ImBool")!;
        property.SetDefaultValueSql("TRUE");
        property.ValueGenerated = ValueGenerated.OnAddOrUpdate;

        VerifyWarning(
            RelationalResources.LogBoolWithDefaultWarning(new TestLogger<TestRelationalLoggingDefinitions>())
                .GenerateMessage("bool", "ImBool", "E", "False", "bool"), modelBuilder);
    }

    [Fact]
    public virtual void Ignores_enum_with_default_value_matching_CLR_default()
    {
        var modelBuilder = CreateConventionModelBuilder();
        var model = modelBuilder.Model;

        var entityType = model.AddEntityType(typeof(WithEnum));
        var defaultEnum = entityType.FindProperty(nameof(WithEnum.EnumWithDefaultConstraint))!;
        defaultEnum!.SetDefaultValue(X.A);
        defaultEnum.Sentinel = X.A;
        var nullableEnum = entityType.FindProperty(nameof(WithEnum.NullableEnum))!;
        nullableEnum.SetDefaultValue(X.B);
        nullableEnum.Sentinel = X.B;

        Validate(modelBuilder);

        Assert.DoesNotContain(LoggerFactory.Log, l => l.Level == LogLevel.Warning);
    }

    [Fact]
    public virtual void Detects_enum_with_database_default_not_set_to_CLR_default()
    {
        var modelBuilder = CreateConventionModelBuilder();
        var model = modelBuilder.Model;

        var entityType = model.AddEntityType(typeof(WithEnum));
        entityType.FindProperty(nameof(WithEnum.EnumWithDefaultConstraint))!.SetDefaultValue(X.B);
        entityType.FindProperty(nameof(WithEnum.NullableEnum))!.SetDefaultValue(X.B);

        Validate(modelBuilder);

        VerifyWarning(
            RelationalResources.LogBoolWithDefaultWarning(new TestLogger<TestRelationalLoggingDefinitions>())
                .GenerateMessage("X", "EnumWithDefaultConstraint", "WithEnum", "0", "X"), modelBuilder);
    }

    [Fact]
    public virtual void Enum_with_database_default_not_set_to_CLR_default_okay_if_sentinel_set()
    {
        var modelBuilder = CreateConventionModelBuilder();
        var model = modelBuilder.Model;

        var entityType = model.AddEntityType(typeof(WithEnum));
        var property = entityType.FindProperty(nameof(WithEnum.EnumWithDefaultConstraint))!;
        property.SetDefaultValue(X.B);
        property.Sentinel = X.B;
        entityType.FindProperty(nameof(WithEnum.NullableEnum))!.SetDefaultValue(X.B);

        Validate(modelBuilder);

        Assert.DoesNotContain(LoggerFactory.Log, l => l.Level == LogLevel.Warning);
    }

    [Fact]
    public virtual void Enum_with_database_default_not_set_to_CLR_default_and_nullable_backing_field_is_fine()
    {
        var modelBuilder = CreateConventionModelBuilder();
        var model = modelBuilder.Model;

        var entityType = model.AddEntityType(typeof(WithEnum2));
        entityType.FindProperty(nameof(WithEnum2.EnumWithDefaultConstraint))!.SetDefaultValue(X.B);

        Validate(modelBuilder);

        Assert.DoesNotContain(LoggerFactory.Log, l => l.Level == LogLevel.Warning);
    }

    [Fact]
    public virtual void Detects_enum_with_default_expression()
    {
        var modelBuilder = CreateConventionModelBuilder();
        var model = modelBuilder.Model;

        var entityType = model.AddEntityType(typeof(WithEnum));
        entityType.FindProperty(nameof(WithEnum.EnumWithDefaultConstraint))!.SetDefaultValueSql("SQL");
        entityType.FindProperty(nameof(WithEnum.NullableEnum))!.SetDefaultValueSql("SQL");

        Validate(modelBuilder);

        VerifyWarning(
            RelationalResources.LogBoolWithDefaultWarning(new TestLogger<TestRelationalLoggingDefinitions>())
                .GenerateMessage("X", "EnumWithDefaultConstraint", "WithEnum", "0", "X"), modelBuilder);
    }

    [Fact]
    public virtual void Detects_primary_key_with_default_value()
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        var model = modelBuilder.Model;

        var entityA = model.AddEntityType(typeof(A));
        SetPrimaryKey(entityA);
        entityA.FindProperty("Id")!.SetDefaultValue(1);
        AddProperties(entityA);

        entityA.FindProperty("Id")!.SetDefaultValue(1);

        VerifyWarning(
            RelationalResources.LogKeyHasDefaultValue(
                new TestLogger<TestRelationalLoggingDefinitions>()).GenerateMessage("Id", "A"), modelBuilder);
    }

    [Fact]
    public virtual void Detects_alternate_key_with_default_value()
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        var model = modelBuilder.Model;

        var entityA = model.AddEntityType(typeof(A));
        SetPrimaryKey(entityA);
        entityA.AddProperty(nameof(A.P1), typeof(int?));
        entityA.AddProperty(nameof(A.P2), typeof(int?));
        entityA.AddProperty(nameof(A.P3), typeof(int?));

        var property = entityA.AddProperty("P0", typeof(int?));
        property.IsNullable = false;
        entityA.AddKey([property]);
        property.SetDefaultValue(1);

        VerifyWarning(
            RelationalResources.LogKeyHasDefaultValue(new TestLogger<TestRelationalLoggingDefinitions>()).GenerateMessage("P0", "A"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_table_names_without_identifying_relationship()
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        var model = modelBuilder.Model;

        var entityA = model.AddEntityType(typeof(A));
        SetPrimaryKey(entityA);
        AddProperties(entityA);

        var entityB = model.AddEntityType(typeof(B));
        SetPrimaryKey(entityB);
        AddProperties(entityB);
        entityB.AddIgnored(nameof(B.A));
        entityB.AddIgnored(nameof(B.AnotherA));
        entityB.AddIgnored(nameof(B.ManyAs));

        entityA.SetTableName("Table");
        entityA.SetSchema("Schema");
        entityB.SetTableName("Table");
        entityB.SetSchema("Schema");

        VerifyError(
            RelationalStrings.IncompatibleTableNoRelationship(
                "Schema.Table", entityB.DisplayName(), entityA.DisplayName()),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_table_names_when_no_key()
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        var model = modelBuilder.Model;

        var entityA = model.AddEntityType(typeof(A));
        entityA.AddProperty("Id", typeof(int));
        entityA.IsKeyless = true;
        AddProperties(entityA);

        var entityB = model.AddEntityType(typeof(B));
        entityB.AddProperty("Id", typeof(int));
        entityB.IsKeyless = true;
        AddProperties(entityB);
        entityB.AddIgnored(nameof(B.A));
        entityB.AddIgnored(nameof(B.AnotherA));
        entityB.AddIgnored(nameof(B.ManyAs));

        entityA.SetTableName("Table");
        entityB.SetTableName("Table");

        VerifyError(
            RelationalStrings.IncompatibleTableNoRelationship(
                "Table", entityB.DisplayName(), entityA.DisplayName()),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_view_names_without_identifying_relationship()
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        var model = modelBuilder.Model;

        var entityA = model.AddEntityType(typeof(A));
        SetPrimaryKey(entityA);
        AddProperties(entityA);

        var entityB = model.AddEntityType(typeof(B));
        SetPrimaryKey(entityB);
        AddProperties(entityB);
        entityB.AddIgnored(nameof(B.A));
        entityB.AddIgnored(nameof(B.AnotherA));
        entityB.AddIgnored(nameof(B.ManyAs));

        entityA.SetViewName("Table");
        entityA.SetViewSchema("Schema");
        entityB.SetViewName("Table");
        entityB.SetViewSchema("Schema");

        VerifyError(
            RelationalStrings.IncompatibleViewNoRelationship(
                "Schema.Table", entityB.DisplayName(), entityA.DisplayName()),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_view_names_when_no_key()
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        var model = modelBuilder.Model;

        var entityA = model.AddEntityType(typeof(A));
        entityA.AddProperty("Id", typeof(int));
        entityA.IsKeyless = true;
        AddProperties(entityA);

        var entityB = model.AddEntityType(typeof(B));
        entityB.AddProperty("Id", typeof(int));
        entityB.IsKeyless = true;
        AddProperties(entityB);
        entityB.AddIgnored(nameof(B.A));
        entityB.AddIgnored(nameof(B.AnotherA));
        entityB.AddIgnored(nameof(B.ManyAs));

        entityA.SetViewName("Table");
        entityB.SetViewName("Table");

        VerifyError(
            RelationalStrings.IncompatibleViewNoRelationship(
                "Table", entityB.DisplayName(), entityA.DisplayName()),
            modelBuilder);
    }

    [Fact]
    public virtual void Passes_for_duplicate_table_names_in_different_schema()
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        var model = modelBuilder.Model;

        var entityA = model.AddEntityType(typeof(A));
        SetPrimaryKey(entityA);
        AddProperties(entityA);

        var entityB = model.AddEntityType(typeof(B));
        SetPrimaryKey(entityB);
        AddProperties(entityB);
        entityB.AddIgnored(nameof(B.A));
        entityB.AddIgnored(nameof(B.AnotherA));
        entityB.AddIgnored(nameof(B.ManyAs));
        entityA.SetTableName("Table");
        entityA.SetSchema("SchemaA");
        entityB.SetTableName("Table");
        entityB.SetSchema("SchemaB");

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Passes_for_duplicate_table_names_for_inherited_entities()
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        var model = modelBuilder.Model;

        var entityA = model.AddEntityType(typeof(A));
        SetPrimaryKey(entityA);
        AddProperties(entityA);

        var entityC = model.AddEntityType(typeof(C));
        SetBaseType(entityC, entityA);

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Detects_incompatible_primary_keys_with_shared_table()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<A>().HasOne<B>().WithOne(b => b.A).HasForeignKey<A>(a => a.Id).HasPrincipalKey<B>(b => b.Id).IsRequired();
        modelBuilder.Entity<A>().HasKey(a => a.Id).HasName("Key");
        modelBuilder.Entity<A>().ToTable("Table");
        modelBuilder.Entity<B>().ToTable("Table");

        VerifyError(
            RelationalStrings.IncompatibleTableKeyNameMismatch(
                "Table", nameof(B), nameof(A), "PK_Table", "{'Id'}", "Key", "{'Id'}"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_incompatible_comments_with_shared_table()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<A>().HasOne<B>().WithOne(b => b.A).HasPrincipalKey<A>(a => a.Id).HasForeignKey<B>(b => b.Id).IsRequired();
        modelBuilder.Entity<A>().ToTable("Table", tb => tb.HasComment("My comment"));
        modelBuilder.Entity<B>().ToTable("Table", tb => tb.HasComment("my comment"));

        VerifyError(
            RelationalStrings.IncompatibleTableCommentMismatch(
                "Table", nameof(A), nameof(B), "My comment", "my comment"),
            modelBuilder);
    }

    [Fact]
    public virtual void Passes_on_null_comments()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<A>().HasOne<B>().WithOne(b => b.A).HasPrincipalKey<A>(a => a.Id).HasForeignKey<B>(b => b.Id).IsRequired();
        modelBuilder.Entity<A>().ToTable("Table", tb => tb.HasComment("My comment"));
        modelBuilder.Entity<B>().ToTable("Table");

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Detects_incompatible_primary_key_columns_with_shared_table()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<A>().HasOne<B>().WithOne(b => b.A).HasForeignKey<A>(a => a.Id).HasPrincipalKey<B>(b => b.Id).IsRequired();
        modelBuilder.Entity<A>().Property(a => a.Id).ValueGeneratedNever().HasColumnName("Key");
        modelBuilder.Entity<A>().ToTable("Table");
        modelBuilder.Entity<B>().Property(a => a.Id).ValueGeneratedNever().HasColumnName(nameof(B.Id));
        modelBuilder.Entity<B>().ToTable("Table");

        VerifyError(
            RelationalStrings.DuplicateKeyColumnMismatch(
                "{'Id'}", nameof(B), "{'Id'}", nameof(A), "Table", "PK_Table", "{'Id'}", "{'Key'}"), modelBuilder);
    }

    [Fact]
    public virtual void Passes_on_shared_columns_with_shared_table()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<A>().HasOne<B>().WithOne(b => b.A).HasForeignKey<A>(a => a.Id).HasPrincipalKey<B>(b => b.Id).IsRequired();
        modelBuilder.Entity<A>().Property(a => a.P0).HasColumnName(nameof(A.P0));
        modelBuilder.Entity<A>().Property(a => a.P3).HasColumnName(nameof(A.P3))
            .HasConversion(e => (long?)e, e => (int?)e);
        modelBuilder.Entity<A>().Property(a => a.P1).IsRequired();
        modelBuilder.Entity<A>().ToTable("Table");
        modelBuilder.Entity<B>().Property(b => b.P0).HasColumnName(nameof(A.P0)).HasColumnType("someInt");
        modelBuilder.Entity<B>().Property(b => b.P3).HasColumnName(nameof(A.P3))
            .HasConversion(e => (long)e!.Value, e => (int?)e);
        modelBuilder.Entity<B>().ToTable("Table");

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Throws_on_nullable_shared_columns_with_shared_table_with_dependents()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<A>().HasOne<B>().WithOne().HasForeignKey<A>(a => a.Id).HasPrincipalKey<B>(b => b.Id).IsRequired();
        modelBuilder.Entity<A>().Property(a => a.P0).HasColumnName(nameof(A.P0));
        modelBuilder.Entity<A>().ToTable("Table");
        modelBuilder.Entity<B>().Property(b => b.P0).HasColumnName(nameof(A.P0)).HasColumnType("someInt");
        modelBuilder.Entity<B>().ToTable("Table");

        VerifyError(RelationalStrings.OptionalDependentWithDependentWithoutIdentifyingProperty(nameof(A)), modelBuilder);
    }

    [Fact]
    public virtual void Warns_on_no_required_columns_with_shared_table()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<Owner>().OwnsOne(e => e.Owned);

        var definition =
            RelationalResources.LogOptionalDependentWithoutIdentifyingProperty(new TestLogger<TestRelationalLoggingDefinitions>());
        VerifyWarning(definition.GenerateMessage(nameof(OwnedEntity)), modelBuilder);
    }

    [Fact]
    public virtual void Detects_incompatible_shared_columns_in_shared_table_with_different_data_types()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<A>().HasOne<B>().WithOne(b => b.A).HasForeignKey<A>(a => a.Id).HasPrincipalKey<B>(b => b.Id).IsRequired();
        modelBuilder.Entity<A>().Property(a => a.P0).HasColumnName(nameof(A.P0)).HasColumnType("someInt");
        modelBuilder.Entity<A>().ToTable("Table");
        modelBuilder.Entity<B>().Property(b => b.P0).HasColumnName(nameof(A.P0)).HasColumnType("default_int_mapping");
        modelBuilder.Entity<B>().ToTable("Table");

        VerifyError(
            RelationalStrings.DuplicateColumnNameDataTypeMismatch(
                nameof(A), nameof(A.P0), nameof(B), nameof(B.P0), nameof(B.P0), "Table", "someInt", "default_int_mapping"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_properties_mapped_to_the_same_column_within_hierarchy()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<A>().Property(a => a.P0).HasColumnName(nameof(A.P0));
        modelBuilder.Entity<C>().Property<int?>("PC").HasColumnName(nameof(A.P0));

        VerifyError(
            RelationalStrings.DuplicateColumnNameSameHierarchy(
                nameof(A), nameof(A.P0), nameof(C), "PC", nameof(A.P0), nameof(A)),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_properties_mapped_to_the_same_column_on_complex_type()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<B>(eb =>
        {
            eb.ComplexProperty(b => b.A).Property(a => a.P0).HasColumnName(nameof(A.P0));
            eb.ComplexProperty(b => b.A).Property(a => a.P1).HasColumnName(nameof(A.P0));
        });

        VerifyError(
            RelationalStrings.DuplicateColumnNameSameHierarchy(
                "B.A#A", nameof(A.P0), "B.A#A", nameof(A.P1), nameof(A.P0), nameof(B)),
            modelBuilder);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public virtual void Detects_complex_properties_mapped_to_the_same_column_on_containing_entity(
        bool complexDuplicate,
        bool concurrencyToken)
    {
        var modelBuilder = CreateConventionModelBuilder();
        var entity = modelBuilder.Entity<B>();
        var complex = entity.ComplexProperty(b => b.A);
        var duplicateProperty = complexDuplicate
            ? entity.ComplexProperty(b => b.AnotherA).Property(a => a.P0).Metadata
            : entity.Property(b => b.P0).Metadata;
        duplicateProperty.SetColumnName("Shared");
        duplicateProperty.IsConcurrencyToken = concurrencyToken;
        var property = complex.Property(a => a.P0).HasColumnName("Shared").IsConcurrencyToken(concurrencyToken).Metadata;
        var (firstProperty, secondProperty) = complexDuplicate
            ? (property, duplicateProperty)
            : (duplicateProperty, property);

        VerifyError(
            RelationalStrings.DuplicateColumnNameSameHierarchy(
                firstProperty.DeclaringType.DisplayName(), firstProperty.Name,
                secondProperty.DeclaringType.DisplayName(), secondProperty.Name, "Shared", nameof(B)),
            modelBuilder);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public virtual void Passes_for_uniquified_complex_concurrency_columns_on_containing_entity(bool complexDuplicate)
    {
        var modelBuilder = CreateConventionModelBuilder();
        var entity = modelBuilder.Entity<ConcurrencyColumnBase>();
        modelBuilder.Entity<ConcurrencyColumnDerived>();
        var property = entity.ComplexProperty(e => e.First).Property(a => a.P0).IsConcurrencyToken().Metadata;
        var duplicateProperty = complexDuplicate
            ? entity.ComplexProperty(e => e.Second).Property(a => a.P0).IsConcurrencyToken().Metadata
            : entity.Property(e => e.First_P0).IsConcurrencyToken().Metadata;
        if (complexDuplicate)
        {
            entity.UseTpcMappingStrategy().ToTable((string?)null);
        }
        else
        {
            entity.Ignore(e => e.Second);
        }

        ((IConventionProperty)property).Builder.HasColumnName("Shared");
        ((IConventionProperty)duplicateProperty).Builder.HasColumnName("Shared");

        var table = StoreObjectIdentifier.Table(complexDuplicate ? nameof(ConcurrencyColumnDerived) : nameof(ConcurrencyColumnBase));
        Assert.Equal(property.GetColumnName(table), duplicateProperty.GetColumnName(table));

        Validate(modelBuilder);

        Assert.NotEqual(property.GetColumnName(table), duplicateProperty.GetColumnName(table));
    }

    private abstract class ConcurrencyColumnBase
    {
        public int Id { get; set; }
        public int? First_P0 { get; set; }
        public A First { get; set; } = null!;
        public A Second { get; set; } = null!;
    }

    private class ConcurrencyColumnDerived : ConcurrencyColumnBase;

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public virtual void Passes_for_uniquified_inherited_complex_columns(bool tpc, bool concurrencyToken)
    {
        var modelBuilder = CreateConventionModelBuilder();
        var entity = modelBuilder.Entity<ComplexColumnBase>();
        var property = entity.ComplexProperty(e => e.Details).Property(e => e.P0)
            .IsConcurrencyToken(concurrencyToken).Metadata;
        var duplicateProperty = modelBuilder.Entity<ComplexColumnDerived>().Property(e => e.Duplicate)
            .IsConcurrencyToken(concurrencyToken).Metadata;
        ((IConventionProperty)property).Builder.HasColumnName("Shared");
        ((IConventionProperty)duplicateProperty).Builder.HasColumnName("Shared");
        if (tpc)
        {
            entity.UseTpcMappingStrategy().ToTable((string?)null);
        }

        Validate(modelBuilder);

        var table = StoreObjectIdentifier.Table(tpc ? nameof(ComplexColumnDerived) : nameof(ComplexColumnBase));
        Assert.Equal("Shared", property.GetColumnName(table));
        Assert.Equal("ComplexColumnDerived_Shared", duplicateProperty.GetColumnName(table));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public virtual void Detects_inherited_complex_properties_mapped_to_the_same_column(bool tpc)
    {
        var modelBuilder = CreateConventionModelBuilder();
        var entity = modelBuilder.Entity<ComplexColumnBase>();
        var complexProperty = entity.ComplexProperty(e => e.Details).Property(e => e.P0)
            .HasColumnName("Shared").Metadata;
        var derivedProperty = modelBuilder.Entity<ComplexColumnDerived>().Property<int?>("Duplicate")
            .HasColumnName("Shared").Metadata;
        if (tpc)
        {
            entity.UseTpcMappingStrategy().ToTable((string?)null);
        }

        var (firstProperty, secondProperty) = tpc
            ? (derivedProperty, complexProperty)
            : (complexProperty, derivedProperty);

        VerifyError(
            RelationalStrings.DuplicateColumnNameSameHierarchy(
                firstProperty.DeclaringType.DisplayName(), firstProperty.Name,
                secondProperty.DeclaringType.DisplayName(), secondProperty.Name, "Shared",
                tpc ? nameof(ComplexColumnDerived) : nameof(ComplexColumnBase)),
            modelBuilder);
    }

    [Fact]
    public virtual void Passes_for_complex_properties_mapped_to_the_same_column_on_sibling_entities()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ComplexColumnBase>().Ignore(e => e.Details);
        var firstProperty = modelBuilder.Entity<ComplexColumnDerived>().ComplexProperty(e => e.Details)
            .Property(a => a.P0).HasColumnName("Shared").Metadata;
        var secondProperty = modelBuilder.Entity<ComplexColumnSibling>().ComplexProperty(e => e.Details)
            .Property(a => a.P0).HasColumnName("Shared").Metadata;

        Validate(modelBuilder);

        var table = StoreObjectIdentifier.Table(nameof(ComplexColumnBase));
        Assert.Equal("Shared", firstProperty.GetColumnName(table));
        Assert.Equal("Shared", secondProperty.GetColumnName(table));
    }

    [Fact]
    public virtual void Detects_nested_complex_properties_mapped_to_the_same_column()
    {
        var modelBuilder = CreateConventionModelBuilder();
        var complex = modelBuilder.Entity<NestedColumnEntity>().ComplexProperty(e => e.Details);
        var property = complex.Property(e => e.Value).HasColumnName("Shared").Metadata;
        var nestedProperty = complex.ComplexProperty(e => e.Nested).Property(e => e.P0)
            .HasColumnName("Shared").Metadata;

        VerifyError(
            RelationalStrings.DuplicateColumnNameSameHierarchy(
                property.DeclaringType.DisplayName(), property.Name,
                nestedProperty.DeclaringType.DisplayName(), nestedProperty.Name, "Shared", nameof(NestedColumnEntity)),
            modelBuilder);
    }

    [Fact]
    public virtual void Passes_for_complex_properties_mapped_to_the_same_column_on_shared_table_entities()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<B>().ToTable("Table");
        modelBuilder.Entity<G>().ToTable("Table");
        modelBuilder.Entity<B>().HasOne<G>().WithOne().HasForeignKey<G>(e => e.Id).IsRequired();
        var firstProperty = modelBuilder.Entity<B>().ComplexProperty(e => e.A)
            .Property(e => e.P0).HasColumnName("Shared").Metadata;
        var secondProperty = modelBuilder.Entity<G>().ComplexProperty(e => e.A)
            .Property(e => e.P0).HasColumnName("Shared").Metadata;

        Validate(modelBuilder);

        var table = StoreObjectIdentifier.Table("Table");
        Assert.Equal("Shared", firstProperty.GetColumnName(table));
        Assert.Equal("Shared", secondProperty.GetColumnName(table));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public virtual void Passes_for_inherited_complex_column_mappings(bool tpc)
    {
        var modelBuilder = CreateConventionModelBuilder();
        var entity = modelBuilder.Entity<ComplexColumnBase>();
        var property = entity.ComplexProperty(e => e.Details).Property(e => e.P0).HasColumnName("Shared").Metadata;
        modelBuilder.Entity<ComplexColumnDerived>();
        if (tpc)
        {
            entity.UseTpcMappingStrategy().ToTable((string?)null);
        }

        Validate(modelBuilder);

        var table = StoreObjectIdentifier.Table(tpc ? nameof(ComplexColumnDerived) : nameof(ComplexColumnBase));
        Assert.Equal("Shared", property.GetColumnName(table));
    }

    private class NestedColumnEntity
    {
        public int Id { get; set; }
        public NestedColumnDetails Details { get; set; } = null!;
    }

    private class NestedColumnDetails
    {
        public int? Value { get; set; }
        public A Nested { get; set; } = null!;
    }

    private abstract class ComplexColumnBase
    {
        public int Id { get; set; }
        public A Details { get; set; } = null!;
    }

    private class ComplexColumnDerived : ComplexColumnBase
    {
        public int? Duplicate { get; set; }
    }

    private class ComplexColumnSibling : ComplexColumnBase;

    [Fact]
    public virtual void Passes_for_incompatible_shared_columns_in_shared_table_with_different_provider_types()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<A>().HasOne<B>().WithOne(b => b.A).HasForeignKey<A>(a => a.Id).HasPrincipalKey<B>(b => b.Id).IsRequired();
        modelBuilder.Entity<A>().Property(a => a.P0).HasColumnName(nameof(A.P0)).HasColumnType("someInt").HasConversion<long>();
        modelBuilder.Entity<A>().ToTable("Table");
        modelBuilder.Entity<B>().Property(b => b.P0).HasColumnName(nameof(A.P0)).HasColumnType("someInt");
        modelBuilder.Entity<B>().ToTable("Table");

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Detects_incompatible_shared_columns_in_shared_table_with_different_provider_types_for_unique_indexes()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<A>().HasOne<B>().WithOne(b => b.A).HasForeignKey<A>(a => a.Id).HasPrincipalKey<B>(b => b.Id).IsRequired();
        modelBuilder.Entity<A>().Property(a => a.P0).HasColumnName(nameof(A.P0)).HasColumnType("someInt").HasConversion<long>();
        modelBuilder.Entity<A>().ToTable("Table");
        modelBuilder.Entity<B>().Property(b => b.P0).HasColumnName(nameof(A.P0)).HasColumnType("someInt");
        modelBuilder.Entity<B>().ToTable("Table");
        modelBuilder.Entity<A>().HasIndex(a => a.P0).IsUnique();

        VerifyError(
            RelationalStrings.DuplicateColumnNameProviderTypeMismatch(
                nameof(A), nameof(A.P0), nameof(B), nameof(B.P0), nameof(B.P0), "Table", "long", "int"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_incompatible_shared_columns_in_shared_table_with_different_provider_types_for_keys()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<A>().HasOne<B>().WithOne(b => b.A).HasForeignKey<A>(a => a.Id).HasPrincipalKey<B>(b => b.Id).IsRequired();
        modelBuilder.Entity<A>().Property(a => a.P0).HasColumnName(nameof(A.P0)).HasColumnType("someInt").HasConversion<long>();
        modelBuilder.Entity<A>().ToTable("Table");
        modelBuilder.Entity<B>().Property(b => b.P0).HasColumnName(nameof(A.P0)).HasColumnType("someInt");
        modelBuilder.Entity<B>().ToTable("Table");
        modelBuilder.Entity<A>().HasAlternateKey(a => a.P0);

        VerifyError(
            RelationalStrings.DuplicateColumnNameProviderTypeMismatch(
                nameof(A), nameof(A.P0), nameof(B), nameof(B.P0), nameof(B.P0), "Table", "long", "int"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_incompatible_shared_columns_in_shared_table_with_different_provider_types_for_foreign_keys()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<A>().HasOne<B>().WithOne(b => b.A).HasForeignKey<A>(a => a.Id).HasPrincipalKey<B>(b => b.Id).IsRequired();
        modelBuilder.Entity<A>().Property(a => a.P0).HasColumnName(nameof(A.P0)).HasColumnType("someInt").HasConversion<long>();
        modelBuilder.Entity<A>().ToTable("Table");
        modelBuilder.Entity<B>().Property(b => b.P0).HasColumnName(nameof(A.P0)).HasColumnType("someInt");
        modelBuilder.Entity<B>().ToTable("Table");
        modelBuilder.Entity<A>().HasOne<B>().WithOne().HasForeignKey<A>(a => a.P0).HasPrincipalKey<B>(b => b.Id);

        VerifyError(
            RelationalStrings.DuplicateColumnNameProviderTypeMismatch(
                nameof(A), nameof(A.P0), nameof(B), nameof(B.P0), nameof(B.P0), "Table", "long", "int"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_incompatible_shared_check_constraints_with_shared_table()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<A>().HasOne<B>().WithOne(b => b.A).HasForeignKey<A>(a => a.Id).HasPrincipalKey<B>(b => b.Id).IsRequired();
        modelBuilder.Entity<A>().ToTable("Table", tb => tb.HasCheckConstraint("SomeCK", "Id > 0").HasName("CK_Table_SomeCK"));
        modelBuilder.Entity<B>().ToTable("Table", tb => tb.HasCheckConstraint("SomeOtherCK", "Id > 10").HasName("CK_Table_SomeCK"));

        VerifyError(
            RelationalStrings.DuplicateCheckConstraintSqlMismatch(
                "SomeOtherCK", nameof(B), "SomeCK", nameof(A), "CK_Table_SomeCK"),
            modelBuilder);
    }

    [Fact]
    public virtual void Passes_for_incompatible_uniquified_check_constraints_with_shared_table()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<A>().HasOne<B>().WithOne(b => b.A).HasForeignKey<A>(a => a.Id).HasPrincipalKey<B>(b => b.Id).IsRequired();
        modelBuilder.Entity<A>().ToTable("Table", tb => tb.HasCheckConstraint("CK_Table_SomeCK", "Id > 0"));
        modelBuilder.Entity<B>().ToTable("Table", tb => tb.HasCheckConstraint("CK_Table_SomeCK", "Id > 10"));

        var model = Validate(modelBuilder);

        Assert.Equal("CK_Table_SomeCK1", model.FindEntityType(typeof(A))!.GetCheckConstraints().Single().Name);
        Assert.Equal("CK_Table_SomeCK", model.FindEntityType(typeof(B))!.GetCheckConstraints().Single().Name);
    }

    [Fact]
    public virtual void Passes_for_compatible_shared_check_constraints_with_shared_table()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<A>().HasOne<B>().WithOne(b => b.A).HasForeignKey<A>(a => a.Id).HasPrincipalKey<B>(b => b.Id).IsRequired();
        modelBuilder.Entity<A>().ToTable("Table", tb => tb.HasCheckConstraint("CK_Table_SomeCK", "Id > 0"));
        modelBuilder.Entity<B>().ToTable("Table", tb => tb.HasCheckConstraint("CK_Table_SomeCK", "Id > 0"));

        var model = Validate(modelBuilder);

        Assert.Equal("CK_Table_SomeCK", model.FindEntityType(typeof(A))!.GetCheckConstraints().Single().Name);
        Assert.Equal("CK_Table_SomeCK", model.FindEntityType(typeof(B))!.GetCheckConstraints().Single().Name);
    }

    [Fact]
    public virtual void Detects_multiple_shared_table_roots()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<A>().HasOne<B>().WithOne().HasForeignKey<A>(a => a.Id).HasPrincipalKey<B>(b => b.Id).IsRequired();
        modelBuilder.Entity<A>().ToTable("Table");
        modelBuilder.Entity<A>().HasOne<C>().WithOne().HasForeignKey<A>(a => a.Id).HasPrincipalKey<C>(b => b.Id).IsRequired();
        modelBuilder.Entity<C>().HasBaseType((string?)null).ToTable("Table");
        modelBuilder.Entity<B>().ToTable("Table");

        VerifyError(
            RelationalStrings.IncompatibleTableNoRelationship("Table", nameof(C), nameof(B)),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_shared_table_root_cycle()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<A>().HasOne<B>().WithOne().HasForeignKey<A>(a => a.Id).HasPrincipalKey<B>(b => b.Id).IsRequired();
        modelBuilder.Entity<A>().ToTable("Table");
        modelBuilder.Entity<A>().HasOne<B>().WithOne().HasForeignKey<B>(a => a.Id).HasPrincipalKey<A>(b => b.Id).IsRequired();
        modelBuilder.Entity<B>().ToTable("Table");

        VerifyError(CoreStrings.IdentifyingRelationshipCycle("A -> B"), modelBuilder);
    }

    [Fact]
    public virtual void Passes_for_compatible_shared_table()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<A>().HasOne<B>().WithOne().HasForeignKey<A>(a => a.Id).HasPrincipalKey<B>(b => b.Id).IsRequired();

        modelBuilder.Entity<A>().ToTable("Table").Property(e => e.P0).IsRequired();
        modelBuilder.Entity<B>(b =>
        {
            b.ToTable("Table");
            b.Property(bb => bb.Id)
                .HasColumnName("Key")
                .HasColumnType("someInt")
                .HasDefaultValueSql("NEXT value");

            b.HasKey(bb => bb.Id)
                .HasName("Key");
        });

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Passes_for_compatible_excluded_shared_table_inverted()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<A>().HasOne<B>().WithOne().HasPrincipalKey<A>(a => a.Id).HasForeignKey<B>(b => b.Id).IsRequired();
        modelBuilder.Entity<A>().ToTable("Table", t => t.ExcludeFromMigrations());
        modelBuilder.Entity<B>().ToTable("Table", t => t.ExcludeFromMigrations());

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Passes_for_compatible_excluded_shared_table_owned()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<B>().OwnsOne(b => b.A);
        modelBuilder.Entity<B>().ToTable("Table", t => t.ExcludeFromMigrations());

        var model = Validate(modelBuilder);

        var b = model.FindEntityType(typeof(B))!;
        Assert.Equal("Table", b.GetTableName());
        Assert.True(b.IsTableExcludedFromMigrations());
    }

    [Fact]
    public virtual void Passes_for_compatible_excluded_table_derived()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<A>().ToTable("Table", t => t.ExcludeFromMigrations());
        modelBuilder.Entity<C>();

        var model = Validate(modelBuilder);

        var c = model.FindEntityType(typeof(C))!;
        Assert.Equal("Table", c.GetTableName());
        Assert.True(c.IsTableExcludedFromMigrations());
    }

    [Fact]
    public virtual void Detect_partially_excluded_shared_table()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<A>().HasOne<B>().WithOne().HasPrincipalKey<A>(a => a.Id).HasForeignKey<B>(b => b.Id).IsRequired();
        modelBuilder.Entity<A>().ToTable("Table", t => t.ExcludeFromMigrations());
        modelBuilder.Entity<B>().ToTable("Table");

        VerifyError(
            RelationalStrings.IncompatibleTableExcludedMismatch(
                nameof(Table), nameof(A), nameof(B)),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_entity_splitting_on_base_type()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>().ToView("Animal").SplitToView("AnimalDetails", s => s.Property(a => a.Name));
        modelBuilder.Entity<Cat>().ToView("Cat");

        VerifyError(
            RelationalStrings.EntitySplittingHierarchy(nameof(Animal), "AnimalDetails"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_entity_splitting_on_derived_type()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>().ToTable("Animal");
        modelBuilder.Entity<Cat>().ToTable("Cat").SplitToTable("CatDetails", s => s.Property(c => c.Breed));

        VerifyError(
            RelationalStrings.EntitySplittingHierarchy(nameof(Cat), "CatDetails"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_entity_splitting_with_unmapped_main()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>().SplitToView("AnimalDetails", s => s.Property(a => a.Id).HasColumnName("AnimalId"));

        VerifyError(
            RelationalStrings.EntitySplittingUnmappedMainFragment(nameof(Animal), "AnimalDetails", "View"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_entity_splitting_to_with_conflicting_main()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>().ToTable("Animal").SplitToTable("Animal", s => s.Property(a => a.Name));

        VerifyError(
            RelationalStrings.EntitySplittingConflictingMainFragment(nameof(Animal), "Animal"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_entity_splitting_with_unmapped_PK()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>().SplitToTable("AnimalDetails", s => s.Property(a => a.Id).HasColumnName(null));

        VerifyError(
            RelationalStrings.EntitySplittingMissingPrimaryKey(nameof(Animal), "AnimalDetails"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_entity_splitting_without_properties()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>().SplitToTable("AnimalDetails", s => { });

        VerifyError(
            RelationalStrings.EntitySplittingMissingProperties(nameof(Animal), "AnimalDetails"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_entity_splitting_to_table_with_all_properties()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>().SplitToTable(
            "AnimalDetails", s =>
            {
                s.Property(a => a.Name);
                s.Property("FavoritePersonId");
            });

        VerifyError(
            RelationalStrings.EntitySplittingMissingPropertiesMainFragment(nameof(Animal), "Animal"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_entity_splitting_to_view_with_all_properties()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>().ToView("Animal").SplitToView(
            "AnimalDetails", s =>
            {
                s.Property(a => a.Name);
                s.Property("FavoritePersonId");
            });

        VerifyError(
            RelationalStrings.EntitySplittingMissingPropertiesMainFragment(nameof(Animal), "Animal"),
            modelBuilder);
    }

    [Fact]
    public void Detects_entity_splitting_with_optional_table_splitting_without_required_properties()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<Order>(cb =>
        {
            cb.Ignore(c => c.Customer);

            cb.ToTable("Order");

            cb.SplitToTable(
                "OrderDetails", tb => tb.Property(c => c.PartitionId));

            cb.OwnsOne(
                c => c.OrderDetails, db =>
                {
                    db.ToTable("Order");

                    db.Property<string>("OtherAddress");
                    db.SplitToTable(
                        "Details", tb => tb.Property("OtherAddress"));
                });
        });

        VerifyError(
            RelationalStrings.EntitySplittingMissingRequiredPropertiesOptionalDependent(
                nameof(OrderDetails), "Order", ".Navigation(p => p.OrderDetails).IsRequired()"),
            modelBuilder);
    }

    [Fact]
    public void Detects_entity_splitting_with_partial_table_splitting()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<Order>(cb =>
        {
            cb.Ignore(c => c.Customer);

            cb.ToTable("Order");

            cb.SplitToTable(
                "OrderDetails", tb => tb.Property(c => c.PartitionId));

            cb.OwnsOne(
                c => c.OrderDetails, db =>
                {
                    db.ToTable("Details");

                    db.Property<string>("OtherAddress");
                    db.SplitToTable(
                        "Order", tb => tb.Property("OtherAddress"));
                });
            cb.Navigation(c => c.OrderDetails).IsRequired();
        });

        VerifyError(
            RelationalStrings.EntitySplittingUnmatchedMainTableSplitting(nameof(OrderDetails), "Order", nameof(Order), "Order"),
            modelBuilder);
    }

    [Fact]
    public void Detects_entity_splitting_with_reverse_table_splitting()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<Order>(cb =>
        {
            cb.Ignore(c => c.Customer);

            cb.ToTable("Order");

            cb.SplitToTable(
                "OrderDetails", tb => tb.Property(c => c.PartitionId));

            cb.OwnsOne(
                c => c.OrderDetails, db =>
                {
                    db.ToTable("OrderDetails");

                    db.Property<string>("OtherAddress");
                    db.SplitToTable(
                        "Order", tb => tb.Property("OtherAddress"));
                });
            cb.Navigation(c => c.OrderDetails).IsRequired();
        });

        VerifyError(
            RelationalStrings.EntitySplittingUnmatchedMainTableSplitting(nameof(OrderDetails), "Order", nameof(Order), "Order"),
            modelBuilder);
    }

    [Fact]
    public void Detects_unnamed_index_properties_mapped_to_different_fragments_in_entity_splitting()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<Cat>()
            .ToTable("Cats")
            .SplitToTable("Animals", s => s.Property(c => c.Name));
        modelBuilder.Entity<Cat>().HasIndex(nameof(Animal.Name), nameof(Cat.Identity));

        var definition = RelationalResources
            .LogUnnamedIndexPropertiesMappedToNonOverlappingTables(
                new TestLogger<TestRelationalLoggingDefinitions>());
        VerifyWarning(
            definition.GenerateMessage(
                nameof(Cat),
                "{'Name', 'Identity'}",
                nameof(Animal.Name),
                "{'Animals'}",
                nameof(Cat.Identity),
                "{'Cats'}"),
            modelBuilder,
            LogLevel.Error);
    }

    [Fact]
    public void Detects_unnamed_key_properties_mapped_to_different_fragments_in_entity_splitting()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<Cat>()
            .ToTable("Cats")
            .SplitToTable("Animals", s => s.Property(c => c.Name));
        modelBuilder.Entity<Cat>().HasAlternateKey(nameof(Animal.Name), nameof(Cat.Identity));

        var definition = RelationalResources
            .LogKeyPropertiesNotMappedToTable(new TestLogger<TestRelationalLoggingDefinitions>());
        VerifyWarning(
            definition.GenerateMessage(
                "{'Name', 'Identity'}",
                nameof(Cat),
                "Cats"),
            modelBuilder,
            LogLevel.Error);
    }

    [Fact]
    public virtual void Detects_unmapped_foreign_keys_in_entity_splitting()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Person>(pb => pb.HasKey(p => new { p.Id, p.Name }));
        modelBuilder.Entity<Cat>().ToTable("Cat")
            .HasOne<Person>().WithMany()
            .HasForeignKey("FavoritePersonId", "FavoritePersonName");

        modelBuilder.Entity<Cat>()
            .SplitToTable("Animals", s => s.Property("FavoritePersonName"));

        var definition =
            RelationalResources.LogForeignKeyPropertiesMappedToUnrelatedTables(new TestLogger<TestRelationalLoggingDefinitions>());
        VerifyWarning(
            definition.GenerateMessage(l => l.Log(
                definition.Level,
                definition.EventId,
                definition.MessageFormat,
                "{'FavoritePersonId', 'FavoritePersonName'}",
                nameof(Cat),
                nameof(Person),
                "{'FavoritePersonId', 'FavoritePersonName'}",
                nameof(Cat),
                "{'Id', 'Name'}",
                nameof(Person))),
            modelBuilder,
            LogLevel.Error);
    }

    [Fact]
    public virtual void Optional_entity_splitting_fragment_with_nullable_reference_property_is_valid()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>().Property(a => a.Name).IsRequired(false);
        modelBuilder.Entity<Animal>().SplitToTable(
            "AnimalDetails", s =>
            {
                s.IsOptional();
                s.Property(a => a.Name);
            });

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Optional_entity_splitting_fragment_with_nullable_value_type_property_is_valid()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Cat>().ToTable("Cats");
        modelBuilder.Entity<Cat>().SplitToTable(
            "CatDetails", s =>
            {
                s.IsOptional();
                s.Property<int?>("OptionalIdentity");
            });

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Detects_non_nullable_reference_property_on_optional_entity_splitting_fragment()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>().Property(a => a.Name).IsRequired();
        modelBuilder.Entity<Animal>().SplitToTable(
            "AnimalDetails", s =>
            {
                s.IsOptional();
                s.Property(a => a.Name);
            });

        VerifyError(
            RelationalStrings.EntitySplittingNonNullablePropertyOnOptionalFragment(
                nameof(Animal), "AnimalDetails", nameof(Animal.Name)),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_non_nullable_value_type_property_on_optional_entity_splitting_fragment()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Cat>().ToTable("Cats");
        modelBuilder.Entity<Cat>().SplitToTable(
            "CatDetails", s =>
            {
                s.IsOptional();
                s.Property(c => c.Identity);
            });

        VerifyError(
            RelationalStrings.EntitySplittingNonNullablePropertyOnOptionalFragment(
                nameof(Cat), "CatDetails", nameof(Cat.Identity)),
            modelBuilder);
    }

    [Fact]
    public virtual void Entity_splitting_primary_key_remains_non_nullable_when_fragment_is_optional()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>().Property(a => a.Name).IsRequired(false);
        modelBuilder.Entity<Animal>().SplitToTable(
            "AnimalDetails", s =>
            {
                s.IsOptional();
                s.Property(a => a.Id);
                s.Property(a => a.Name);
            });

        var model = Validate(modelBuilder);
        var entityType = model.FindEntityType(typeof(Animal))!;
        var storeObject = StoreObjectIdentifier.Table("AnimalDetails");

        Assert.False(entityType.FindProperty(nameof(Animal.Id))!.IsColumnNullable(storeObject));
    }

    [Fact]
    public virtual void Mixed_required_and_optional_entity_splitting_fragments_are_valid()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Cat>().ToTable("Cats");
        modelBuilder.Entity<Cat>().SplitToTable("CatRequiredDetails", s => s.Property(c => c.Breed));
        modelBuilder.Entity<Cat>().SplitToTable(
            "CatOptionalDetails", s =>
            {
                s.IsOptional();
                s.Property<string>("OptionalNotes");
            });

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_columns_in_derived_types_with_different_types()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();

        modelBuilder.Entity<Cat>().Property(c => c.Type).HasColumnName("Type").HasColumnType("someInt");
        modelBuilder.Entity<Dog>().Property(d => d.Type).HasColumnName("Type").HasColumnType("default_int_mapping");

        VerifyError(
            RelationalStrings.DuplicateColumnNameDataTypeMismatch(
                nameof(Cat), nameof(Cat.Type), nameof(Dog), nameof(Dog.Type), nameof(Cat.Type), nameof(Animal), "someInt",
                "default_int_mapping"), modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_column_names_within_hierarchy_with_different_MaxLength()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();

        modelBuilder.Entity<Cat>().Property(c => c.Breed).HasColumnName("Breed").HasMaxLength(30);
        modelBuilder.Entity<Dog>().Property(d => d.Breed).HasColumnName("Breed").HasMaxLength(15);

        VerifyError(
            RelationalStrings.DuplicateColumnNameMaxLengthMismatch(
                nameof(Cat), nameof(Cat.Breed), nameof(Dog), nameof(Dog.Breed), nameof(Cat.Breed), nameof(Animal), "30",
                "15"), modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_column_names_within_hierarchy_with_different_IsUnicode()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();

        modelBuilder.Entity<Cat>().Property(c => c.Breed).HasColumnName("Breed").IsUnicode();
        modelBuilder.Entity<Dog>().Property(d => d.Breed).HasColumnName("Breed");

        VerifyError(
            RelationalStrings.DuplicateColumnNameUnicodenessMismatch(
                nameof(Cat), nameof(Cat.Breed), nameof(Dog), nameof(Dog.Breed), nameof(Cat.Breed), nameof(Animal)), modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_column_names_within_hierarchy_with_different_IsFixedLength()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();

        modelBuilder.Entity<Cat>().Property(c => c.Breed).HasColumnName("Breed").IsFixedLength();
        modelBuilder.Entity<Dog>().Property(d => d.Breed).HasColumnName("Breed");

        VerifyError(
            RelationalStrings.DuplicateColumnNameFixedLengthMismatch(
                nameof(Cat), nameof(Cat.Breed), nameof(Dog), nameof(Dog.Breed), nameof(Cat.Breed), nameof(Animal)), modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_column_names_within_hierarchy_with_different_IsConcurrencyToken()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();

        modelBuilder.Entity<Cat>().Property(c => c.Breed).HasColumnName("Breed").IsConcurrencyToken();
        modelBuilder.Entity<Dog>().Property(d => d.Breed).HasColumnName("Breed");

        VerifyError(
            RelationalStrings.DuplicateColumnNameConcurrencyTokenMismatch(
                nameof(Cat), nameof(Cat.Breed),
                nameof(Dog), nameof(Dog.Breed),
                nameof(Cat.Breed), nameof(Animal)),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_column_names_within_hierarchy_with_different_ComputedColumnSql()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>().Property(c => c.Breed).HasColumnName("Breed").HasComputedColumnSql("1");
        modelBuilder.Entity<Dog>().Property(c => c.Breed).HasColumnName("Breed");

        VerifyError(
            RelationalStrings.DuplicateColumnNameComputedSqlMismatch(
                nameof(Cat), nameof(Cat.Breed), nameof(Dog), nameof(Dog.Breed), nameof(Cat.Breed), nameof(Animal), "1", ""),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_column_names_within_hierarchy_with_different_stored_setting()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>().Property(c => c.Breed).HasColumnName("Breed").HasComputedColumnSql("1", true);
        modelBuilder.Entity<Dog>().Property(c => c.Breed).HasColumnName("Breed").HasComputedColumnSql("1");

        VerifyError(
            RelationalStrings.DuplicateColumnNameIsStoredMismatch(
                nameof(Cat), nameof(Cat.Breed), nameof(Dog), nameof(Dog.Breed), nameof(Cat.Breed), nameof(Animal), "True", ""),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_column_names_within_hierarchy_with_different_DefaultValue()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>().Property(c => c.Breed).HasColumnName("Breed").HasDefaultValueSql("1");
        modelBuilder.Entity<Dog>().Property(c => c.Breed).HasColumnName("Breed").HasDefaultValue("1");

        VerifyError(
            RelationalStrings.DuplicateColumnNameDefaultSqlMismatch(
                nameof(Cat), nameof(Cat.Breed), nameof(Dog), nameof(Dog.Breed), nameof(Cat.Breed), nameof(Animal), "NULL", "1"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_column_names_within_hierarchy_with_different_DefaultValueSql()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>().Property(c => c.Breed).HasColumnName("Breed").HasDefaultValueSql("1");
        modelBuilder.Entity<Dog>().Property(c => c.Breed).HasColumnName("Breed");

        VerifyError(
            RelationalStrings.DuplicateColumnNameDefaultSqlMismatch(
                nameof(Cat), nameof(Cat.Breed), nameof(Dog), nameof(Dog.Breed), nameof(Cat.Breed), nameof(Animal), "1", ""),
            modelBuilder);
    }

    [Fact]
    public virtual void Passes_on_duplicate_column_names_with_different_column_nullability()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<A>().HasOne<B>().WithOne(b => b.A).HasForeignKey<B>(a => a.Id).HasPrincipalKey<A>(b => b.Id);
        modelBuilder.Entity<A>().HasOne<G>().WithOne(g => g.A).HasForeignKey<G>(a => a.Id).HasPrincipalKey<A>(b => b.Id)
            .Metadata.IsRequiredDependent = true;
        modelBuilder.Entity<A>().ToTable("Table").Ignore(a => a.P0);
        modelBuilder.Entity<B>().ToTable("Table").Property(b => b.P0).HasColumnName(nameof(A.P0));
        modelBuilder.Entity<G>().ToTable("Table").Property(g => g.P0).HasColumnName(nameof(A.P0)).IsRequired();

        var model = Validate(modelBuilder);

        var column = model.FindEntityType(typeof(B))!.GetProperty(nameof(A.P0)).GetTableColumnMappings().Single().Column;

        Assert.Equal(2, column.PropertyMappings.Count());
        Assert.False(column.IsNullable);
    }

    [Fact]
    public virtual void Passes_on_duplicate_column_names_within_hierarchy_with_same_column_nullability()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>().Property<int>("OtherId").HasColumnName("OtherId");
        modelBuilder.Entity<Dog>().Property<int?>("OtherId").HasColumnName("OtherId");

        var model = Validate(modelBuilder);

        var column = model.FindEntityType(typeof(Cat))!.FindProperty("OtherId")!.GetTableColumnMappings().Single().Column;

        Assert.Equal(2, column.PropertyMappings.Count());
        Assert.True(column.IsNullable);
        Assert.Null(column.DefaultValue);
    }

    [Fact]
    public virtual void Detects_duplicate_column_names_within_hierarchy_with_different_comments()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>().Property(c => c.Breed).HasColumnName("Breed").HasComment("My comment");
        modelBuilder.Entity<Dog>().Property(c => c.Breed).HasColumnName("Breed");

        VerifyError(
            RelationalStrings.DuplicateColumnNameCommentMismatch(
                nameof(Cat), nameof(Cat.Breed), nameof(Dog), nameof(Dog.Breed), nameof(Cat.Breed), nameof(Animal), "My comment", ""),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_column_names_within_hierarchy_with_different_collations()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>().Property(c => c.Breed).HasColumnName("Breed").UseCollation("UTF8");
        modelBuilder.Entity<Dog>().Property(c => c.Breed).HasColumnName("Breed");

        VerifyError(
            RelationalStrings.DuplicateColumnNameCollationMismatch(
                nameof(Cat), nameof(Cat.Breed), nameof(Dog), nameof(Dog.Breed), nameof(Cat.Breed), nameof(Animal), "UTF8", ""),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_column_names_within_hierarchy_with_different_orders()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>().Property(c => c.Breed).HasColumnName("Breed").HasColumnOrder(0);
        modelBuilder.Entity<Dog>().Property(c => c.Breed).HasColumnName("Breed");

        VerifyError(
            RelationalStrings.DuplicateColumnNameOrderMismatch(
                nameof(Cat), nameof(Cat.Breed), nameof(Dog), nameof(Dog.Breed), nameof(Cat.Breed), nameof(Animal), 0, null),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_column_names_within_hierarchy_with_different_precision()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>().Property(c => c.Breed).HasColumnName("Breed").HasPrecision(1);
        modelBuilder.Entity<Dog>().Property(c => c.Breed).HasColumnName("Breed");

        VerifyError(
            RelationalStrings.DuplicateColumnNamePrecisionMismatch(
                nameof(Cat), nameof(Cat.Breed), nameof(Dog), nameof(Dog.Breed), nameof(Cat.Breed), nameof(Animal), "", "1"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_column_names_within_hierarchy_with_different_scale()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>().Property(c => c.Breed).HasColumnName("Breed").HasPrecision(1, 2);
        modelBuilder.Entity<Dog>().Property(c => c.Breed).HasColumnName("Breed").HasPrecision(1);

        VerifyError(
            RelationalStrings.DuplicateColumnNameScaleMismatch(
                nameof(Cat), nameof(Cat.Breed), nameof(Dog), nameof(Dog.Breed), nameof(Cat.Breed), nameof(Animal), "", "2"),
            modelBuilder);
    }

    [Fact]
    public virtual void Passes_for_compatible_duplicate_column_names_within_hierarchy()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>(eb =>
        {
            eb.Ignore(e => e.Type);
            eb.Property(c => c.Breed).HasMaxLength(25);
            eb.Property(c => c.Breed).HasColumnName("BreedName");
            eb.Property(c => c.Breed).HasDefaultValue("None");
            eb.Property<bool>("Selected").HasDefaultValue(false);
        });
        modelBuilder.Entity<Dog>(eb =>
        {
            eb.Ignore(e => e.Type);
            eb.Property(c => c.Breed).HasMaxLength(25);
            eb.Property(c => c.Breed).HasColumnName("BreedName");
            eb.Property(c => c.Breed).HasDefaultValue("None");
            eb.Property<string>("Selected").IsRequired().HasDefaultValue("false").HasConversion<bool>();
        });

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Passes_for_shared_columns()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>().Property(a => a.Id).HasMaxLength(20).HasPrecision(15, 10).IsUnicode();
        modelBuilder.Entity<Cat>().OwnsOne(a => a.FavoritePerson);
        modelBuilder.Entity<Dog>().Ignore(d => d.FavoritePerson);

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_foreignKey_names_within_hierarchy_on_different_tables()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>().HasOne<Person>().WithMany().HasForeignKey("FriendId").HasConstraintName("FK");
        modelBuilder.Entity<Dog>().HasOne<Person>().WithMany().HasForeignKey("FriendId").HasConstraintName("FK");

        modelBuilder.Entity<Cat>().ToTable("Cats");
        modelBuilder.Entity<Dog>().ToTable("Dogs");

        // Should throw. Issue #23144.
        Assert.Contains(
            "No exception was thrown",
            Assert.Throws<ThrowsException>(() => VerifyError(
                RelationalStrings.DuplicateForeignKeyTableMismatch(
                    "{'FriendId'}", nameof(Dog),
                    "{'FriendId'}", nameof(Cat),
                    "FK",
                    "Cats",
                    "Dogs"),
                modelBuilder)).Message);
    }

    [Fact]
    public virtual void Detects_duplicate_foreignKey_names_within_hierarchy_with_different_principal_tables()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>().HasOne<Person>().WithMany().HasForeignKey("FriendId").HasConstraintName("FK");
        modelBuilder.Entity<Dog>().HasOne<Animal>().WithMany().HasForeignKey("FriendId").HasConstraintName("FK");

        VerifyError(
            RelationalStrings.DuplicateForeignKeyPrincipalTableMismatch(
                "{'FriendId'}", nameof(Dog),
                "{'FriendId'}", nameof(Cat),
                nameof(Animal), "FK",
                nameof(Animal),
                nameof(Person)),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_foreignKey_names_within_hierarchy_with_different_column_count()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>().Property<int>("FriendId");
        modelBuilder.Entity<Animal>().Property<string>("Shadow");
        modelBuilder.Entity<Cat>().HasOne<Person>().WithMany().HasForeignKey("FriendId", "Shadow")
            .HasPrincipalKey(p => new { p.Id, p.Name }).HasConstraintName("FK");
        modelBuilder.Entity<Dog>().HasOne<Person>().WithMany().HasForeignKey("FriendId").HasConstraintName("FK");
        modelBuilder.Entity<Person>().Property(e => e.Id).ValueGeneratedNever();

        VerifyError(
            RelationalStrings.DuplicateForeignKeyColumnMismatch(
                "{'FriendId'}", nameof(Dog),
                "{'FriendId', 'Shadow'}", nameof(Cat),
                nameof(Animal), "FK",
                "{'FriendId'}",
                "{'FriendId', 'Shadow'}"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_foreignKey_names_within_hierarchy_with_different_column_order()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>(et =>
        {
            et.Property(c => c.Breed).HasColumnName("Breed");
            et.HasOne<Person>().WithMany()
                .HasForeignKey(c => new { c.Name, c.Breed })
                .HasPrincipalKey(p => new { p.Name, p.FavoriteBreed })
                .HasConstraintName("FK");
        });
        modelBuilder.Entity<Dog>(et =>
        {
            et.Property(c => c.Breed).HasColumnName("Breed");
            et.HasOne<Person>().WithMany()
                .HasForeignKey(d => new { d.Breed, d.Name })
                .HasPrincipalKey(p => new { p.FavoriteBreed, p.Name })
                .HasConstraintName("FK");
        });

        VerifyError(
            RelationalStrings.DuplicateForeignKeyColumnMismatch(
                "{'" + nameof(Dog.Breed) + "', '" + nameof(Dog.Name) + "'}", nameof(Dog),
                "{'" + nameof(Cat.Name) + "', '" + nameof(Cat.Breed) + "'}", nameof(Cat),
                nameof(Animal), "FK",
                "{'" + nameof(Dog.Breed) + "', '" + nameof(Dog.Name) + "'}",
                "{'" + nameof(Cat.Name) + "', '" + nameof(Cat.Breed) + "'}"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_foreignKey_names_within_hierarchy_mapped_to_different_columns()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>().HasOne<Person>().WithMany().HasForeignKey(c => new { c.Name, c.Breed })
            .HasPrincipalKey(p => new { p.Name, p.FavoriteBreed }).HasConstraintName("FK");
        modelBuilder.Entity<Dog>().HasOne<Person>().WithMany().HasForeignKey(d => new { d.Name, d.Breed })
            .HasPrincipalKey(p => new { p.Name, p.FavoriteBreed }).HasConstraintName("FK");
        modelBuilder.Entity<Dog>().Property(d => d.Breed).HasColumnName("DogBreed");

        VerifyError(
            RelationalStrings.DuplicateForeignKeyColumnMismatch(
                "{'" + nameof(Dog.Name) + "', '" + nameof(Dog.Breed) + "'}", nameof(Dog),
                "{'" + nameof(Cat.Name) + "', '" + nameof(Cat.Breed) + "'}", nameof(Cat),
                nameof(Animal), "FK",
                "{'" + nameof(Dog.Name) + "', 'DogBreed'}",
                "{'" + nameof(Cat.Name) + "', '" + nameof(Cat.Breed) + "'}"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_foreignKey_names_within_hierarchy_referencing_different_columns()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>()
            .HasOne<Person>().WithMany()
            .HasForeignKey(c => c.Name).HasPrincipalKey(p => p.Name).HasConstraintName("FK");
        modelBuilder.Entity<Dog>()
            .HasOne<Person>().WithMany()
            .HasForeignKey(d => d.Name).HasPrincipalKey(p => p.FavoriteBreed).HasConstraintName("FK");
        modelBuilder.Entity<Dog>().Property(d => d.Breed).HasColumnName("DogBreed");

        VerifyError(
            RelationalStrings.DuplicateForeignKeyPrincipalColumnMismatch(
                "{'" + nameof(Dog.Name) + "'}", nameof(Dog),
                "{'" + nameof(Cat.Name) + "'}", nameof(Cat),
                nameof(Animal), "FK",
                "{'" + nameof(Person.FavoriteBreed) + "'}",
                "{'" + nameof(Person.Name) + "'}"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_foreignKey_names_within_hierarchy_with_different_uniqueness()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        var fk1 = modelBuilder.Entity<Cat>().HasOne<Person>().WithMany().HasForeignKey(c => c.Name).HasPrincipalKey(p => p.Name)
            .HasConstraintName("FK_Animal_Person_Name").Metadata;
        var fk2 = modelBuilder.Entity<Dog>().HasOne<Person>().WithOne().HasForeignKey<Dog>(d => d.Name)
            .HasPrincipalKey<Person>(p => p.Name)
            .HasConstraintName("FK_Animal_Person_Name").Metadata;

        VerifyError(
            RelationalStrings.DuplicateForeignKeyUniquenessMismatch(
                "{'" + nameof(Dog.Name) + "'}", nameof(Dog),
                "{'" + nameof(Cat.Name) + "'}", nameof(Cat),
                nameof(Animal), "FK_Animal_Person_Name"),
            modelBuilder);

        var index1 = fk1.DeclaringEntityType.GetDeclaredIndexes().Single();
        var index2 = fk2.DeclaringEntityType.GetDeclaredIndexes().Single();
        Assert.NotSame(index1, index2);
        Assert.NotEqual(index1.GetDatabaseName(), index2.GetDatabaseName());
    }

    [Fact]
    public virtual void Detects_duplicate_foreignKey_names_within_hierarchy_with_different_delete_behavior()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>().HasOne<Person>().WithMany().HasForeignKey(c => c.Name).HasPrincipalKey(p => p.Name)
            .OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_Animal_Person_Name");
        modelBuilder.Entity<Dog>().HasOne<Person>().WithMany().HasForeignKey(d => d.Name).HasPrincipalKey(p => p.Name)
            .OnDelete(DeleteBehavior.SetNull).HasConstraintName("FK_Animal_Person_Name");

        VerifyError(
            RelationalStrings.DuplicateForeignKeyDeleteBehaviorMismatch(
                "{'" + nameof(Dog.Name) + "'}", nameof(Dog),
                "{'" + nameof(Cat.Name) + "'}", nameof(Cat),
                nameof(Animal), "FK_Animal_Person_Name",
                DeleteBehavior.SetNull, DeleteBehavior.Cascade),
            modelBuilder);
    }

    [Fact]
    public virtual void Passes_for_foreign_key_to_alternate_key_on_entity_splitting_fragment()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Person>().ToTable("People").SplitToTable("PersonDetails", s => s.Property(p => p.Name));
        modelBuilder.Entity<Person>().HasAlternateKey(p => p.Name);
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>().HasOne<Person>().WithMany().HasForeignKey(c => c.Name).HasPrincipalKey(p => p.Name)
            .HasConstraintName("FK_Animal_Person_Name");

        var model = Validate(modelBuilder);

        Assert.DoesNotContain(LoggerFactory.Log, l => l.Level >= LogLevel.Warning);
        var constraint = model.GetRelationalModel().FindTable(nameof(Animal), null)!.ForeignKeyConstraints
            .Single(c => c.Name == "FK_Animal_Person_Name");
        Assert.Equal("PersonDetails", constraint.PrincipalTable.Name);
    }

    [Fact]
    public virtual void Detects_duplicate_foreignKey_names_to_alternate_key_on_entity_splitting_fragment_with_different_delete_behavior()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Person>().ToTable("People").SplitToTable("PersonDetails", s => s.Property(p => p.Name));
        modelBuilder.Entity<Person>().HasAlternateKey(p => p.Name);
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>().HasOne<Person>().WithMany().HasForeignKey(c => c.Name).HasPrincipalKey(p => p.Name)
            .OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_Animal_Person_Name");
        modelBuilder.Entity<Dog>().HasOne<Person>().WithMany().HasForeignKey(d => d.Name).HasPrincipalKey(p => p.Name)
            .OnDelete(DeleteBehavior.SetNull).HasConstraintName("FK_Animal_Person_Name");

        VerifyError(
            RelationalStrings.DuplicateForeignKeyDeleteBehaviorMismatch(
                "{'" + nameof(Dog.Name) + "'}", nameof(Dog),
                "{'" + nameof(Cat.Name) + "'}", nameof(Cat),
                nameof(Animal), "FK_Animal_Person_Name",
                DeleteBehavior.SetNull, DeleteBehavior.Cascade),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_foreignKey_names_within_hierarchy_with_different_excluded_from_migrations()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>().HasOne<Person>().WithMany().HasForeignKey(c => c.Name).HasPrincipalKey(p => p.Name)
            .HasConstraintName("FK_Animal_Person_Name").ExcludeForeignKeyFromMigrations();
        modelBuilder.Entity<Dog>().HasOne<Person>().WithMany().HasForeignKey(d => d.Name).HasPrincipalKey(p => p.Name)
            .HasConstraintName("FK_Animal_Person_Name");

        VerifyError(
            RelationalStrings.DuplicateForeignKeyExcludedFromMigrationsMismatch(
                "{'" + nameof(Dog.Name) + "'}", nameof(Dog),
                "{'" + nameof(Cat.Name) + "'}", nameof(Cat),
                nameof(Animal), "FK_Animal_Person_Name"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_foreignKey_names_within_hierarchy_with_different_deferrability()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>().HasOne<Person>().WithMany().HasForeignKey(c => c.Name).HasPrincipalKey(p => p.Name)
            .HasConstraintName("FK_Animal_Person_Name").HasDeferrability(ConstraintDeferrability.InitiallyDeferred);
        modelBuilder.Entity<Dog>().HasOne<Person>().WithMany().HasForeignKey(d => d.Name).HasPrincipalKey(p => p.Name)
            .HasConstraintName("FK_Animal_Person_Name");

        VerifyError(
            RelationalStrings.DuplicateForeignKeyDeferrabilityMismatch(
                "{'" + nameof(Dog.Name) + "'}", nameof(Dog),
                "{'" + nameof(Cat.Name) + "'}", nameof(Cat),
                nameof(Animal), "FK_Animal_Person_Name",
                ConstraintDeferrability.NotDeferrable, ConstraintDeferrability.InitiallyDeferred),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_foreignKey_names_within_hierarchy_with_different_on_update_action()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>().HasOne<Person>().WithMany().HasForeignKey(c => c.Name).HasPrincipalKey(p => p.Name)
            .HasConstraintName("FK_Animal_Person_Name").OnUpdate(ReferentialAction.Cascade);
        modelBuilder.Entity<Dog>().HasOne<Person>().WithMany().HasForeignKey(d => d.Name).HasPrincipalKey(p => p.Name)
            .HasConstraintName("FK_Animal_Person_Name");

        VerifyError(
            RelationalStrings.DuplicateForeignKeyUpdateBehaviorMismatch(
                "{'" + nameof(Dog.Name) + "'}", nameof(Dog),
                "{'" + nameof(Cat.Name) + "'}", nameof(Cat),
                nameof(Animal), "FK_Animal_Person_Name",
                ReferentialAction.NoAction, ReferentialAction.Cascade),
            modelBuilder);
    }

    [Fact]
    public virtual void Passes_for_duplicate_foreignKey_names_within_hierarchy_with_same_on_update_action()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>().HasOne<Person>().WithMany().HasForeignKey(c => c.Name).HasPrincipalKey(p => p.Name)
            .HasConstraintName("FK_Animal_Person_Name").OnUpdate(ReferentialAction.SetNull);
        modelBuilder.Entity<Dog>().HasOne<Person>().WithMany().HasForeignKey(d => d.Name).HasPrincipalKey(p => p.Name)
            .HasConstraintName("FK_Animal_Person_Name").OnUpdate(ReferentialAction.SetNull);

        var model = Validate(modelBuilder);

        var constraint = model.GetRelationalModel().FindTable(nameof(Animal), null)!.ForeignKeyConstraints
            .Single(c => c.Name == "FK_Animal_Person_Name");
        Assert.Equal(ReferentialAction.SetNull, constraint.OnUpdateAction);
    }

    [Fact] // #28488
    public virtual void Passes_for_table_splitting_foreign_key_with_the_same_truncated_name_as_another_foreign_key()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Model.SetMaxIdentifierLength(9);
        modelBuilder.Entity<Customer>();
        var orderBuilder = modelBuilder.Entity<Order>();
        orderBuilder.OwnsOne(o => o.OrderDetails, ob => ob.Ignore(d => d.Customer));
        var fk = orderBuilder.HasOne(o => o.Customer).WithMany(c => c.Orders).Metadata;

        var model = Validate(modelBuilder);

        Assert.Equal("FK_Order~", fk.GetConstraintName());
        var ownership = model.FindEntityType(typeof(OrderDetails))!.FindOwnership()!;
        Assert.Equal("FK_Order~", ownership.GetConstraintName());
        Assert.Null(ownership.GetConstraintName(StoreObjectIdentifier.Table("Order"), StoreObjectIdentifier.Table("Order")));
    }

    [Fact]
    public virtual void Passes_for_incompatible_foreignKeys_within_hierarchy()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        var fk1 = modelBuilder.Entity<Cat>().HasOne<Person>().WithMany().HasForeignKey(c => c.Name).HasPrincipalKey(p => p.Name)
            .OnDelete(DeleteBehavior.Cascade).Metadata;
        var fk2 = modelBuilder.Entity<Dog>().HasOne<Person>().WithMany().HasForeignKey(d => d.Name).HasPrincipalKey(p => p.Name)
            .OnDelete(DeleteBehavior.SetNull).Metadata;

        Validate(modelBuilder);

        Assert.Equal("FK_Animal_Person_Name", fk1.GetConstraintName());
        Assert.Equal("FK_Animal_Person_Name1", fk2.GetConstraintName());

        var index1 = fk1.DeclaringEntityType.GetDeclaredIndexes().Single();
        var index2 = fk2.DeclaringEntityType.GetDeclaredIndexes().Single();
        Assert.NotSame(index1, index2);
        Assert.Equal(index1.GetDatabaseName(), index2.GetDatabaseName());
    }

    [Fact]
    public virtual void Passes_for_incompatible_foreignKeys_within_hierarchy_when_one_name_configured_explicitly()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        var fk1 = modelBuilder.Entity<Cat>().HasOne<Person>().WithMany().HasForeignKey(c => c.Name).HasPrincipalKey(p => p.Name)
            .OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_Animal_Person_Name").Metadata;
        var fk2 = modelBuilder.Entity<Dog>().HasOne<Person>().WithMany().HasForeignKey(d => d.Name).HasPrincipalKey(p => p.Name)
            .OnDelete(DeleteBehavior.SetNull).Metadata;

        Validate(modelBuilder);

        Assert.Equal("FK_Animal_Person_Name", fk1.GetConstraintName());
        Assert.Equal("FK_Animal_Person_Name1", fk2.GetConstraintName());

        var index1 = fk1.DeclaringEntityType.GetDeclaredIndexes().Single();
        var index2 = fk2.DeclaringEntityType.GetDeclaredIndexes().Single();
        Assert.NotSame(index1, index2);
        Assert.Equal(index1.GetDatabaseName(), index2.GetDatabaseName());
    }

    [Fact]
    public virtual void Passes_for_compatible_duplicate_foreignKey_names_within_hierarchy()
    {
        var modelBuilder = CreateConventionModelBuilder();
        IReadOnlyForeignKey fk1 = null!;
        IReadOnlyForeignKey fk2 = null!;

        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>(et =>
        {
            et.Property(c => c.Breed).HasColumnName("Breed");
            fk1 = et
                .HasOne(a => a.FavoritePerson)
                .WithMany()
                .HasForeignKey(c => new { c.Name, c.Breed })
                .HasPrincipalKey(p => new { p.Name, p.FavoriteBreed })
                .Metadata;
        });
        modelBuilder.Entity<Dog>(et =>
        {
            et.Property(c => c.Breed).HasColumnName("Breed");
            fk2 = et
                .HasOne(a => (Employee)a.FavoritePerson)
                .WithMany()
                .HasForeignKey(c => new { c.Name, c.Breed })
                .HasPrincipalKey(p => new { p.Name, p.FavoriteBreed })
                .Metadata;
        });

        Validate(modelBuilder);

        Assert.NotSame(fk1, fk2);
        Assert.Equal(fk1.GetConstraintName(), fk2.GetConstraintName());

        var index1 = fk1.DeclaringEntityType.GetDeclaredIndexes().Single();
        var index2 = fk2.DeclaringEntityType.GetDeclaredIndexes().Single();
        Assert.NotSame(index1, index2);
        Assert.Equal(index1.GetDatabaseName(), index2.GetDatabaseName());
    }

    [Fact]
    public virtual void Passes_for_compatible_duplicate_foreignKey_names_within_hierarchy_name_configured_explicitly()
    {
        var modelBuilder = CreateConventionModelBuilder();
        IReadOnlyForeignKey fk1 = null!;
        IReadOnlyForeignKey fk2 = null!;

        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>(et =>
        {
            et.Property(c => c.Breed).HasColumnName("Breed");
            fk1 = et
                .HasOne<Person>()
                .WithMany()
                .HasForeignKey(c => new { c.Name, c.Breed })
                .HasPrincipalKey(p => new { p.Name, p.FavoriteBreed })
                .HasConstraintName("FK")
                .Metadata;
        });
        modelBuilder.Entity<Dog>(et =>
        {
            et.Property(c => c.Breed).HasColumnName("Breed");
            fk2 = et
                .HasOne<Employee>()
                .WithMany()
                .HasForeignKey(c => new { c.Name, c.Breed })
                .HasPrincipalKey(p => new { p.Name, p.FavoriteBreed })
                .HasConstraintName("FK")
                .Metadata;
        });

        Validate(modelBuilder);

        Assert.NotSame(fk1, fk2);
        Assert.Equal(fk1.GetConstraintName(), fk2.GetConstraintName());

        var index1 = fk1.DeclaringEntityType.GetDeclaredIndexes().Single();
        var index2 = fk2.DeclaringEntityType.GetDeclaredIndexes().Single();
        Assert.NotSame(index1, index2);
        Assert.Equal(index1.GetDatabaseName(), index2.GetDatabaseName());
    }

    [Fact] // #39885
    public virtual void Passes_for_compatible_duplicate_foreignKey_names_to_entity_splitting_fragment()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Person>().SplitToTable("PersonDetails", s => s.Property(p => p.Name));
        modelBuilder.Entity<Animal>();
        var fk1 = modelBuilder.Entity<Cat>().HasOne<Person>().WithMany().HasForeignKey(c => c.Name).HasPrincipalKey(p => p.Name)
            .OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_Animal_PersonDetails_Name").Metadata;
        var fk2 = modelBuilder.Entity<Dog>().HasOne<Person>().WithMany().HasForeignKey(d => d.Name).HasPrincipalKey(p => p.Name)
            .OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_Animal_PersonDetails_Name").Metadata;

        var model = Validate(modelBuilder);

        Assert.DoesNotContain(LoggerFactory.Log, l => l.Id == RelationalEventId.ForeignKeyPropertiesMappedToUnrelatedTables);
        var constraint = model.GetRelationalModel().FindTable(nameof(Animal), null)!.ForeignKeyConstraints
            .Single(c => c.Name == "FK_Animal_PersonDetails_Name");
        Assert.Equal("PersonDetails", constraint.PrincipalTable.Name);
        Assert.Equal(2, constraint.MappedForeignKeys.Count());
        Assert.NotSame(fk1, fk2);
    }

    [Fact] // #39885
    public virtual void Passes_for_incompatible_foreignKeys_to_entity_splitting_fragment_within_hierarchy()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Person>().SplitToTable("PersonDetails", s => s.Property(p => p.Name));
        modelBuilder.Entity<Animal>();
        var fk1 = modelBuilder.Entity<Cat>().HasOne<Person>().WithMany().HasForeignKey(c => c.Name).HasPrincipalKey(p => p.Name)
            .OnDelete(DeleteBehavior.Cascade).Metadata;
        var fk2 = modelBuilder.Entity<Dog>().HasOne<Person>().WithMany().HasForeignKey(d => d.Name).HasPrincipalKey(p => p.Name)
            .OnDelete(DeleteBehavior.SetNull).Metadata;

        Validate(modelBuilder);

        var table = StoreObjectIdentifier.Table(nameof(Animal));
        var principalTable = StoreObjectIdentifier.Table("PersonDetails");
        Assert.Equal("FK_Animal_PersonDetails_Name", fk1.GetConstraintName(table, principalTable));
        Assert.Equal("FK_Animal_PersonDetails_Name1", fk2.GetConstraintName(table, principalTable));
    }

    [Fact]
    public virtual void Uniquifies_foreign_key_names_set_by_convention_within_hierarchy()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        var fk1 = modelBuilder.Entity<Cat>().HasOne<Person>().WithMany().HasForeignKey(c => c.Name).HasPrincipalKey(p => p.Name)
            .OnDelete(DeleteBehavior.Cascade).Metadata;
        var fk2 = modelBuilder.Entity<Dog>().HasOne<Person>().WithMany().HasForeignKey(d => d.Name).HasPrincipalKey(p => p.Name)
            .OnDelete(DeleteBehavior.SetNull).Metadata;
        Assert.NotNull(((IConventionForeignKey)fk1).Builder.HasConstraintName("custom_fk"));
        Assert.NotNull(((IConventionForeignKey)fk2).Builder.HasConstraintName("custom_fk"));

        var model = Validate(modelBuilder);

        // A name set by a naming convention is kept as the base of the unique name
        Assert.Equal(
            ["custom_fk", "custom_fk1"],
            model.GetRelationalModel().FindTable(nameof(Animal), null)!.ForeignKeyConstraints
                .Where(c => c.Columns.Single().Name == nameof(Animal.Name)).Select(c => c.Name).Order(StringComparer.Ordinal));
    }

    [Fact] // #39885
    public virtual void Detects_duplicate_foreignKey_names_to_entity_splitting_fragment_with_different_deferrability()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Person>().SplitToTable("PersonDetails", s => s.Property(p => p.Name));
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>().HasOne<Person>().WithMany().HasForeignKey(c => c.Name).HasPrincipalKey(p => p.Name)
            .HasConstraintName("FK_Animal_PersonDetails_Name").HasDeferrability(ConstraintDeferrability.InitiallyDeferred);
        modelBuilder.Entity<Dog>().HasOne<Person>().WithMany().HasForeignKey(d => d.Name).HasPrincipalKey(p => p.Name)
            .HasConstraintName("FK_Animal_PersonDetails_Name");

        VerifyError(
            RelationalStrings.DuplicateForeignKeyDeferrabilityMismatch(
                "{'" + nameof(Dog.Name) + "'}", nameof(Dog),
                "{'" + nameof(Cat.Name) + "'}", nameof(Cat),
                nameof(Animal), "FK_Animal_PersonDetails_Name",
                ConstraintDeferrability.NotDeferrable, ConstraintDeferrability.InitiallyDeferred),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_foreign_key_names_when_first_principal_fragment_is_redundant()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Person>(b =>
        {
            b.SplitToTable("PersonDetails", s =>
            {
                s.Property(p => p.Name);
                s.Property(p => p.FavoriteBreed);
            });
            b.SplitToTable("PersonNames", s => s.Property(p => p.Name));
            b.Property<int>("Age");

            b.HasOne<Person>().WithMany().HasForeignKey(p => p.Name).HasPrincipalKey(p => p.Name)
                .HasConstraintName("FK_Duplicate");
            b.HasOne<Person>().WithMany().HasForeignKey(p => p.FavoriteBreed).HasPrincipalKey(p => p.Name)
                .HasConstraintName("FK_Duplicate");
        });

        VerifyError(
            RelationalStrings.DuplicateForeignKeyPrincipalTableMismatch(
                "{'" + nameof(Person.Name) + "'}", nameof(Person),
                "{'" + nameof(Person.FavoriteBreed) + "'}", nameof(Person),
                "PersonDetails", "FK_Duplicate",
                "PersonNames",
                "PersonDetails"),
            modelBuilder);
    }

    [Fact]
    public virtual void Passes_for_redundant_foreign_key_to_alternate_key_on_entity_splitting_fragment()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Person>(b =>
        {
            b.SplitToTable("PersonDetails", s => s.Property(p => p.Name));
            b.HasOne<Person>().WithMany().HasForeignKey(p => p.Name).HasPrincipalKey(p => p.Name);
        });

        var model = Validate(modelBuilder);

        var foreignKey = model.FindEntityType(typeof(Person))!.GetForeignKeys()
            .Single(fk => fk.Properties.Single().Name == nameof(Person.Name));
        Assert.Empty(foreignKey.GetMappedConstraints());
        Assert.DoesNotContain(LoggerFactory.Log, l => l.Id == RelationalEventId.ForeignKeyPropertiesMappedToUnrelatedTables);
    }

    [Fact]
    public virtual void Passes_for_foreign_key_redundant_on_entity_splitting_fragment_with_alternate_key()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Owner>(b =>
        {
            b.Property<string>("Code");
            b.Property<int>("MainValue");
            b.SplitToTable("Details", table => table.Property("Code").HasColumnName("SharedCode"));
            b.OwnsOne(o => o.Owned, owned =>
            {
                owned.Property<string>("OwnerCode").IsRequired();
                owned.ToTable(nameof(Owner), table => table.Property("OwnerCode").HasColumnName("MainCode"));
                owned.SplitToTable("Details", table => table.Property("OwnerCode").HasColumnName("SharedCode"));
                owned.HasOne<Owner>().WithMany().HasForeignKey("OwnerCode").HasPrincipalKey("Code");
            });
            b.Navigation(o => o.Owned).IsRequired();
        });

        var model = Validate(modelBuilder);

        var foreignKey = model.FindEntityType(typeof(Owner))!.FindNavigation(nameof(Owner.Owned))!.TargetEntityType
            .GetForeignKeys().Single(fk => fk.Properties.Single().Name == "OwnerCode");
        var constraint = Assert.Single(foreignKey.GetMappedConstraints());
        Assert.Equal(nameof(Owner), constraint.Table.Name);
        Assert.Equal("MainCode", Assert.Single(constraint.Columns).Name);
        Assert.Equal("Details", constraint.PrincipalTable.Name);
        Assert.Equal("SharedCode", Assert.Single(constraint.PrincipalColumns).Name);
        Assert.DoesNotContain(LoggerFactory.Log, l => l.Id == RelationalEventId.ForeignKeyPropertiesMappedToUnrelatedTables);
    }

    [Fact]
    public virtual void Passes_for_foreign_key_from_entity_splitting_fragment_to_primary_key()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>(b =>
        {
            b.Property<int>("FavoritePersonId");
            b.SplitToTable("AnimalDetails", s => s.Property("FavoritePersonId"));
            b.HasOne(a => a.FavoritePerson).WithMany().HasForeignKey("FavoritePersonId");
        });

        var model = Validate(modelBuilder);

        var constraint = model.GetRelationalModel().FindTable("AnimalDetails", null)!.ForeignKeyConstraints
            .Single(c => c.PrincipalTable.Name == "Person");
        Assert.Equal("FK_AnimalDetails_Person_FavoritePersonId", constraint.Name);
        Assert.DoesNotContain(LoggerFactory.Log, l => l.Id == RelationalEventId.ForeignKeyPropertiesMappedToUnrelatedTables);
    }

    [Fact]
    public virtual void Detects_duplicate_foreignKey_names_on_entity_splitting_fragment_with_different_delete_behavior()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>(b =>
        {
            b.Property<int>("FavoritePersonId");
            b.SplitToTable("AnimalDetails", s => s.Property("FavoritePersonId"));
            b.HasOne(a => a.FavoritePerson).WithMany().HasForeignKey("FavoritePersonId")
                .OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_AnimalDetails_Person");
            b.HasOne<Employee>().WithMany().HasForeignKey("FavoritePersonId")
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_AnimalDetails_Person");
        });

        VerifyError(
            RelationalStrings.DuplicateForeignKeyDeleteBehaviorMismatch(
                "{'FavoritePersonId'}", nameof(Animal),
                "{'FavoritePersonId'}", nameof(Animal),
                "AnimalDetails", "FK_AnimalDetails_Person",
                DeleteBehavior.Cascade, DeleteBehavior.Restrict),
            modelBuilder);
    }

    [Fact]
    public virtual void Uniquifies_convention_foreign_key_names_on_entity_splitting_fragment()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>(b =>
        {
            b.Property<int>("FavoritePersonId");
            b.SplitToTable("AnimalDetails", s => s.Property("FavoritePersonId"));
            b.HasOne(a => a.FavoritePerson).WithMany().HasForeignKey("FavoritePersonId")
                .OnDelete(DeleteBehavior.Cascade);
            b.HasOne<Employee>().WithMany().HasForeignKey("FavoritePersonId")
                .OnDelete(DeleteBehavior.Restrict);
        });

        var model = Validate(modelBuilder);

        var constraints = model.GetRelationalModel().FindTable("AnimalDetails", null)!.ForeignKeyConstraints
            .Where(c => c.PrincipalTable.Name == nameof(Person))
            .OrderBy(c => c.Name, StringComparer.Ordinal);
        Assert.Collection(
            constraints,
            c => Assert.Equal("FK_AnimalDetails_Person_FavoritePersonId", c.Name),
            c => Assert.Equal("FK_AnimalDetails_Person_FavoritePersonId1", c.Name));
    }

    [Fact]
    public virtual void Uniquifies_self_referencing_foreign_key_on_entity_splitting_fragment()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Person>(b =>
        {
            b.Property<int>("Age");
            b.Property<int>("ParentPersonId");
            b.SplitToTable("PersonDetails", table =>
            {
                table.Property(p => p.Name);
                table.Property(p => p.FavoriteBreed);
                table.Property("ParentPersonId");
            });
            b.HasOne<Person>().WithMany().HasForeignKey(p => p.FavoriteBreed).HasPrincipalKey(p => p.Name);
            b.HasOne<Person>().WithMany().HasForeignKey("ParentPersonId")
                .HasConstraintName("FK_PersonDetails_PersonDetails_FavoriteBreed");
        });

        var model = Validate(modelBuilder);

        var fragment = model.GetRelationalModel().FindTable("PersonDetails", null)!;
        var selfReference = Assert.Single(fragment.ForeignKeyConstraints, c => c.PrincipalTable == fragment);
        var mainReference = Assert.Single(
            fragment.ForeignKeyConstraints, c => Assert.Single(c.Columns).Name == "ParentPersonId");
        Assert.Equal(nameof(Person.FavoriteBreed), Assert.Single(selfReference.Columns).Name);
        Assert.Equal(nameof(Person), mainReference.PrincipalTable.Name);
        Assert.NotEqual(mainReference.Name, selfReference.Name);
    }

    [Fact]
    public virtual void Does_not_share_named_entity_splitting_link_with_table_sharing_link()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Person>(b =>
        {
            b.SplitToTable("PersonDetails", s => s.Property(p => p.Name));
            b.HasOne<Person>().WithOne().HasForeignKey<Person>(p => p.Id).HasConstraintName("FK_Person_Link");
        });
        modelBuilder.Entity<Owner>(b =>
        {
            b.Ignore(o => o.Owned);
            b.ToTable(nameof(Person));
            b.HasOne<Person>().WithOne().HasForeignKey<Owner>(o => o.Id);
        });

        var model = Validate(modelBuilder);

        var relationalModel = model.GetRelationalModel();
        Assert.Empty(relationalModel.FindTable(nameof(Person), null)!.ForeignKeyConstraints);
        var link = Assert.Single(relationalModel.FindTable("PersonDetails", null)!.ForeignKeyConstraints);
        Assert.Equal("FK_Person_Link", link.Name);
        Assert.Equal(nameof(Person), link.PrincipalTable.Name);
    }

    [Fact]
    public virtual void Uniquifies_compatible_foreign_key_names_together_on_main_table_and_fragment()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>(b =>
        {
            b.Ignore(a => a.FavoritePerson);
            b.Property<int>("BothPersonId");
            b.Property<int>("SplitPersonId");
            b.Property<int>("ZMainPersonId");
            b.ToTable(nameof(Animal), t => t.Property("BothPersonId").HasColumnName("BothPersonId"));
            b.SplitToTable("AnimalDetails", t =>
            {
                t.Property("BothPersonId");
                t.Property("SplitPersonId");
            });
            b.HasOne<Person>().WithMany().HasForeignKey("BothPersonId");
            b.HasOne<Employee>().WithMany().HasForeignKey("BothPersonId");
            b.HasOne<Person>().WithMany().HasForeignKey("SplitPersonId")
                .HasConstraintName("FK_AnimalDetails_Person_BothPersonId");
            b.HasOne<Person>().WithMany().HasForeignKey("ZMainPersonId")
                .HasConstraintName("FK_AnimalDetails_Person_BothPersonId1");
        });

        var model = Validate(modelBuilder);

        var relationalModel = model.GetRelationalModel();
        foreach (var tableName in new[] { nameof(Animal), "AnimalDetails" })
        {
            var constraint = Assert.Single(
                relationalModel.FindTable(tableName, null)!.ForeignKeyConstraints,
                c => Assert.Single(c.Columns).Name == "BothPersonId");
            Assert.Equal(2, constraint.MappedForeignKeys.Count());
        }
    }

    [Theory, InlineData(false), InlineData(true)]
    public virtual void Uniquifies_compatible_foreign_key_names_together(bool onFragment)
    {
        var tableName = onFragment ? "AnimalDetails" : nameof(Animal);
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>(b =>
        {
            b.Property<int>("FavoritePersonId");
            b.Property<int>("OtherPersonId");
            if (onFragment)
            {
                b.SplitToTable(tableName, s =>
                {
                    s.Property("FavoritePersonId");
                    s.Property("OtherPersonId");
                });
            }

            b.HasOne(a => a.FavoritePerson).WithMany().HasForeignKey("FavoritePersonId");
            b.HasOne<Employee>().WithMany().HasForeignKey("FavoritePersonId");
            b.HasOne<Person>().WithMany().HasForeignKey("OtherPersonId")
                .HasConstraintName($"FK_{tableName}_Person_FavoritePersonId");
        });

        var model = Validate(modelBuilder);

        var constraints = model.GetRelationalModel().FindTable(tableName, null)!.ForeignKeyConstraints
            .Where(c => c.PrincipalTable.Name == nameof(Person))
            .OrderBy(c => c.Name, StringComparer.Ordinal);
        Assert.Collection(
            constraints,
            c =>
            {
                Assert.Equal($"FK_{tableName}_Person_FavoritePersonId", c.Name);
                Assert.Equal("OtherPersonId", Assert.Single(c.Columns).Name);
            },
            c =>
            {
                Assert.Equal($"FK_{tableName}_Person_FavoritePersonId1", c.Name);
                Assert.Equal("FavoritePersonId", Assert.Single(c.Columns).Name);
                Assert.Equal(2, c.MappedForeignKeys.Count());
            });
    }

    [Fact]
    public virtual void Shares_configured_foreign_key_name_when_principal_key_is_on_entity_splitting_fragment()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Person>().SplitToTable("PersonDetails", s => s.Property(p => p.Name));
        BuildForeignKeysSharingRow(modelBuilder, fk => fk.HasConstraintName("FK_Owner_PersonName"));

        var model = Validate(modelBuilder);

        var constraint = Assert.Single(model.GetRelationalModel().FindTable(nameof(Owner), null)!.ForeignKeyConstraints,
            fk => fk.PrincipalTable.Name == "PersonDetails");
        Assert.Equal("FK_Owner_PersonName", constraint.Name);
        Assert.Equal(2, constraint.MappedForeignKeys.Count());
    }

    // Configures a foreign key of an owner and one of its owned type, both mapped to the PersonName column of the shared table
    private static void BuildForeignKeysSharingRow(
        ModelBuilder modelBuilder,
        Action<ReferenceCollectionBuilder>? configureOwnerForeignKey = null,
        Action<ReferenceCollectionBuilder>? configureOwnedForeignKey = null)
        => modelBuilder.Entity<Owner>(b =>
        {
            b.Property<string>("PersonName").HasColumnName("PersonName");
            var ownerForeignKey = b.HasOne<Person>().WithMany().HasForeignKey("PersonName").HasPrincipalKey(p => p.Name);
            configureOwnerForeignKey?.Invoke(ownerForeignKey);
            b.OwnsOne(o => o.Owned, owned =>
            {
                owned.Property<string>("PersonName").HasColumnName("PersonName");
                var ownedForeignKey = owned.HasOne<Person>().WithMany().HasForeignKey("PersonName").HasPrincipalKey(p => p.Name);
                configureOwnedForeignKey?.Invoke(ownedForeignKey);
            });
        });

    private static (IForeignKey Owner, IForeignKey Owned) FindForeignKeysSharingRow(IModel model)
    {
        var owner = model.FindEntityType(typeof(Owner))!;
        var owned = owner.FindNavigation(nameof(Owner.Owned))!.TargetEntityType;
        return (Assert.Single(owner.GetForeignKeys(), fk => fk.Properties[0].Name == "PersonName"),
            Assert.Single(owned.GetForeignKeys(), fk => fk.Properties[0].Name == "PersonName"));
    }

    [Theory, InlineData(false), InlineData(true)]
    public virtual void Does_not_inherit_unconstrained_foreign_key_name(bool splitPrincipal)
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Person>();
        if (splitPrincipal)
        {
            modelBuilder.Entity<Person>().SplitToTable("PersonDetails", table => table.Property(p => p.Name));
        }

        BuildForeignKeysSharingRow(modelBuilder, fk => fk.IsConstrained(false).HasConstraintName("FK_Unconstrained"));

        var (ownerForeignKey, ownedForeignKey) = FindForeignKeysSharingRow(Validate(modelBuilder));

        Assert.Empty(ownerForeignKey.GetMappedConstraints());
        var constraint = Assert.Single(ownedForeignKey.GetMappedConstraints());
        var principalTableName = splitPrincipal ? "PersonDetails" : nameof(Person);
        Assert.Equal($"FK_Owner_{principalTableName}_PersonName", constraint.Name);
        Assert.Equal(principalTableName, constraint.PrincipalTable.Name);
    }

    [Fact]
    public virtual void Does_not_inherit_name_from_foreign_key_targeting_view_only_tpt_principal()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<LivingBeing>().UseTptMappingStrategy().ToTable(nameof(LivingBeing));
        modelBuilder.Entity<Person>().ToTable((string?)null).ToView("PersonView");
        modelBuilder.Entity<Owner>(b =>
        {
            b.Property<string>("PersonName").HasColumnName("PersonName");
            b.HasOne<Person>().WithMany().HasForeignKey("PersonName").HasPrincipalKey(p => p.Name).HasConstraintName("FK_ViewOnly");
            b.OwnsOne(o => o.Owned, owned =>
            {
                owned.Property<string>("PersonName").HasColumnName("PersonName");
                owned.HasOne<LivingBeing>().WithMany().HasForeignKey("PersonName").HasPrincipalKey(p => p.Name);
            });
        });

        var (ownerForeignKey, ownedForeignKey) = FindForeignKeysSharingRow(Validate(modelBuilder));

        Assert.Empty(ownerForeignKey.GetMappedConstraints());
        Assert.Equal("FK_Owner_LivingBeing_PersonName", Assert.Single(ownedForeignKey.GetMappedConstraints()).Name);
        Assert.Null(ownedForeignKey.FindSharedObjectRootForeignKey(StoreObjectIdentifier.Table(nameof(Owner))));
    }

    [Fact]
    public virtual void Does_not_inherit_name_from_foreign_key_targeting_different_principal_table()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Person>()
            .ToTable("People", table => table.Property(p => p.Name).HasColumnName("Name"))
            .SplitToTable("PersonDetails", table => table.Property(p => p.Name).HasColumnName("Name"));
        modelBuilder.Entity<SplitPersonDetails>()
            .ToTable("People")
            .SplitToTable("PersonDetails", table => table.Property(p => p.Name).HasColumnName("Name"));
        modelBuilder.Entity<SplitPersonDetails>().HasOne<Person>().WithOne().HasForeignKey<SplitPersonDetails>(p => p.Id);
        modelBuilder.Entity<Owner>(b =>
        {
            b.Property<string>("PersonName").HasColumnName("PersonName");
            b.HasOne<Person>().WithMany().HasForeignKey("PersonName").HasPrincipalKey(p => p.Name)
                .HasConstraintName("FK_TargetingPeople");
            b.OwnsOne(o => o.Owned, owned =>
            {
                owned.Property<string>("PersonName").HasColumnName("PersonName");
                owned.HasOne<SplitPersonDetails>().WithMany().HasForeignKey("PersonName").HasPrincipalKey(p => p.Name);
            });
        });

        var model = Validate(modelBuilder);

        var constraints = model.GetRelationalModel().FindTable(nameof(Owner), null)!.ForeignKeyConstraints;
        var mainConstraint = Assert.Single(constraints, fk => fk.PrincipalTable.Name == "People");
        var fragmentConstraint = Assert.Single(constraints, fk => fk.PrincipalTable.Name == "PersonDetails");
        Assert.Equal("FK_TargetingPeople", mainConstraint.Name);
        Assert.Equal("FK_Owner_PersonDetails_PersonName", fragmentConstraint.Name);
    }

    private sealed class SplitPersonDetails
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public int Value { get; set; }
    }

    [Theory, InlineData(false), InlineData(true)]
    public virtual void Constraint_name_matches_mapped_constraint_for_alternate_key_on_fragment(bool splitDependent)
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Person>().SplitToTable("PersonDetails", s => s.Property(p => p.Name));
        modelBuilder.Entity<Animal>(b =>
        {
            if (splitDependent)
            {
                b.SplitToTable("AnimalDetails", s => s.Property(a => a.Name).HasColumnName("PersonName"));
                b.Property<int>("Age");
            }
            else
            {
                b.ToTable(nameof(Animal), t => t.Property(a => a.Name).HasColumnName("PersonName"));
            }

            b.HasOne(a => a.FavoritePerson).WithMany().HasForeignKey(a => a.Name).HasPrincipalKey(p => p.Name);
        });

        var model = Validate(modelBuilder);

        var foreignKey = Assert.Single(model.FindEntityType(typeof(Animal))!.GetForeignKeys(),
            fk => fk.PrincipalEntityType.ClrType == typeof(Person));
        var constraint = Assert.Single(foreignKey.GetMappedConstraints());
        Assert.Equal("PersonDetails", constraint.PrincipalTable.Name);
        Assert.Equal(splitDependent ? "AnimalDetails" : nameof(Animal), constraint.Table.Name);
        Assert.Equal("PersonName", Assert.Single(constraint.Columns).Name);
        Assert.Equal(constraint.Name, foreignKey.GetConstraintName());
        Assert.DoesNotContain(LoggerFactory.Log, l => l.Id == RelationalEventId.ForeignKeyPropertiesMappedToUnrelatedTables);
    }

    [Theory, InlineData(null, false), InlineData(null, true), InlineData("FK_MainPerson", false)]
    public virtual void Preserves_shared_main_constraint_when_foreign_key_name_collides_on_fragment(
        string? configuredName,
        bool newNameUsedOnMainTable)
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Person>();
        modelBuilder.Entity<Owner>(b =>
        {
            b.Property<int>("PersonId").HasColumnName("PersonId");
            var ownerForeignKey = b.HasOne<Person>().WithMany().HasForeignKey("PersonId");
            if (configuredName != null)
            {
                ownerForeignKey.HasConstraintName(configuredName);
            }

            b.OwnsOne(o => o.Owned, owned =>
            {
                owned.Property<int>("AFragmentBlocker");
                owned.Property<int>("BothPersonId");
                owned.ToTable(nameof(Owner), table => table.Property("BothPersonId").HasColumnName("PersonId"));
                owned.SplitToTable("OwnedDetails", table =>
                {
                    table.Property("BothPersonId").HasColumnName("PersonId");
                    table.Property("AFragmentBlocker");
                });
                owned.HasOne<Person>().WithMany().HasForeignKey("AFragmentBlocker")
                    .HasConstraintName("FK_OwnedDetails_Person_PersonId");
                owned.HasOne<Person>().WithMany().HasForeignKey("BothPersonId");
                if (newNameUsedOnMainTable)
                {
                    owned.HasOne<Person>().WithMany().HasForeignKey("ZMainBlocker")
                        .HasConstraintName("FK_OwnedDetails_Person_PersonId1");
                }
            });
            b.Navigation(o => o.Owned).IsRequired();
        });

        var model = Validate(modelBuilder);

        var relationalModel = model.GetRelationalModel();
        var mainConstraint = Assert.Single(
            relationalModel.FindTable(nameof(Owner), null)!.ForeignKeyConstraints,
            c => Assert.Single(c.Columns).Name == "PersonId");
        Assert.Equal(2, mainConstraint.MappedForeignKeys.Count());

        var fragmentConstraint = Assert.Single(
            relationalModel.FindTable("OwnedDetails", null)!.ForeignKeyConstraints,
            c => Assert.Single(c.Columns).Name == "PersonId");
        Assert.Equal(nameof(Person), fragmentConstraint.PrincipalTable.Name);
        Assert.NotEqual("FK_OwnedDetails_Person_PersonId", fragmentConstraint.Name);
    }

    [Theory, InlineData(false), InlineData(true)]
    public virtual void Uniquifies_convention_foreign_key_inheriting_incompatible_name(bool configured)
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Person>();
        modelBuilder.Entity<Owner>(b =>
        {
            b.Property<int>("PersonId").HasColumnName("PersonId");
            var ownerForeignKey = b.HasOne<Person>().WithMany().HasForeignKey("PersonId").OnDelete(DeleteBehavior.Cascade);
            if (configured)
            {
                ownerForeignKey.HasConstraintName("FK_Owner_Person_PersonId1");
            }
            else
            {
                // The owner's foreign key is renamed to the same name instead
                b.HasOne<Person>().WithMany().HasForeignKey("AnotherPersonId").HasConstraintName("FK_Owner_Person_PersonId");
            }

            b.OwnsOne(o => o.Owned, owned =>
            {
                owned.Property<int>("PersonId").HasColumnName("PersonId");
                owned.HasOne<Person>().WithMany().HasForeignKey("PersonId")
                    .OnDelete(DeleteBehavior.Restrict);
            });
            b.Navigation(o => o.Owned).IsRequired();
        });

        var model = Validate(modelBuilder);

        // These names must not change, as that would generate a migration for existing models
        var constraints = model.GetRelationalModel().FindTable(nameof(Owner), null)!.ForeignKeyConstraints
            .Where(c => c.Columns.Single().Name == "PersonId").ToList();
        Assert.Equal(
            "FK_Owner_Person_PersonId1", Assert.Single(constraints, c => c.OnDeleteAction == ReferentialAction.Cascade).Name);
        Assert.Equal(
            "FK_Owner_Person_PersonId11", Assert.Single(constraints, c => c.OnDeleteAction == ReferentialAction.Restrict).Name);
    }

    [Fact]
    public virtual void Uniquifies_compatible_foreign_key_names_on_single_table_separately()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Person>();
        modelBuilder.Entity<ThreeOwnedOwner>(b =>
        {
            b.OwnsOne(o => o.First, owned => BuildOwned(owned, DeleteBehavior.Cascade));
            b.OwnsOne(o => o.Second, owned => BuildOwned(owned, DeleteBehavior.Restrict));
            b.OwnsOne(o => o.Third, owned => BuildOwned(owned, DeleteBehavior.Restrict));
            b.Navigation(o => o.First).IsRequired();
            b.Navigation(o => o.Second).IsRequired();
            b.Navigation(o => o.Third).IsRequired();
        });

        var model = Validate(modelBuilder);

        // The last two are compatible, but sharing a constraint would generate a migration for existing models
        var constraints = model.GetRelationalModel().FindTable(nameof(ThreeOwnedOwner), null)!.ForeignKeyConstraints.ToList();
        Assert.Equal(
            [
                "FK_ThreeOwnedOwner_Person_PersonId", "FK_ThreeOwnedOwner_Person_PersonId1",
                "FK_ThreeOwnedOwner_Person_PersonId2"
            ],
            constraints.Select(c => c.Name).Order(StringComparer.Ordinal));

        static void BuildOwned(OwnedNavigationBuilder<ThreeOwnedOwner, OwnedEntity> owned, DeleteBehavior deleteBehavior)
        {
            owned.Property<int>("PersonId").HasColumnName("PersonId");
            owned.HasOne<Person>().WithMany().HasForeignKey("PersonId").OnDelete(deleteBehavior);
        }
    }

    [Theory, InlineData(false), InlineData(true)]
    public virtual void Shares_renamed_constraint_with_foreign_key_processed_later(bool collisionOnFragment)
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Person>();
        modelBuilder.Entity<Owner>(b =>
        {
            b.Property<int>("PersonId").HasColumnName("PersonId");
            b.Property<int>("ZBlocker");
            if (collisionOnFragment)
            {
                b.ToTable(nameof(Owner), table => table.Property("PersonId"));
                b.SplitToTable("Details", table =>
                {
                    table.Property("PersonId");
                    table.Property("ZBlocker");
                });
            }

            b.HasOne<Person>().WithMany().HasForeignKey("PersonId").OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Person>().WithMany().HasForeignKey("ZBlocker").OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName(collisionOnFragment ? "FK_Details_Person_PersonId" : "FK_Owner_Person_PersonId");
            b.OwnsOne(o => o.Owned, owned =>
            {
                owned.Property<int>("PersonId").HasColumnName("PersonId");
                owned.HasOne<Person>().WithMany().HasForeignKey("PersonId").OnDelete(DeleteBehavior.Restrict);
            });
            b.Navigation(o => o.Owned).IsRequired();
        });

        var model = Validate(modelBuilder);

        var constraint = Assert.Single(
            model.GetRelationalModel().FindTable(nameof(Owner), null)!.ForeignKeyConstraints,
            c => Assert.Single(c.Columns).Name == "PersonId");
        Assert.Equal(2, constraint.MappedForeignKeys.Count());
    }

    [Fact]
    public virtual void Shares_constraint_renamed_on_fragment_with_sibling_owned_type_processed_later()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Person>();
        modelBuilder.Entity<TwoOwnedOwner>(b =>
        {
            b.OwnsOne(o => o.First, owned =>
            {
                owned.Property<int>("AFragmentBlocker");
                owned.Property<int>("PersonId");
                owned.ToTable(nameof(TwoOwnedOwner), table => table.Property("PersonId").HasColumnName("PersonId"));
                owned.SplitToTable("Details", table =>
                {
                    table.Property("PersonId").HasColumnName("PersonId");
                    table.Property("AFragmentBlocker");
                });
                owned.HasOne<Person>().WithMany().HasForeignKey("AFragmentBlocker").HasConstraintName("FK_Details_Person_PersonId");
                owned.HasOne<Person>().WithMany().HasForeignKey("PersonId");
            });
            b.OwnsOne(o => o.Second, owned =>
            {
                owned.Property<int>("PersonId").HasColumnName("PersonId");
                owned.HasOne<Person>().WithMany().HasForeignKey("PersonId");
            });
            b.Navigation(o => o.First).IsRequired();
            b.Navigation(o => o.Second).IsRequired();
        });

        var model = Validate(modelBuilder);

        var constraint = Assert.Single(model.GetRelationalModel().FindTable(nameof(TwoOwnedOwner), null)!.ForeignKeyConstraints);
        Assert.Equal(2, constraint.MappedForeignKeys.Count());
    }

    [Fact]
    public virtual void Logs_tpc_principal_warning_once_for_foreign_key_on_main_table_and_entity_splitting_fragment()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Person>().UseTpcMappingStrategy();
        modelBuilder.Entity<Employee>();
        modelBuilder.Entity<Owner>(b =>
        {
            b.Ignore(o => o.Owned);
            b.Property<int>("PersonId");
            b.Property<int>("MainValue");
            b.ToTable(nameof(Owner), table => table.Property("PersonId"));
            b.SplitToTable("Details", table => table.Property("PersonId"));
            b.HasOne<Person>().WithMany().HasForeignKey("PersonId");
        });

        Validate(modelBuilder);

        Assert.Single(LoggerFactory.Log, l => l.Id == RelationalEventId.ForeignKeyTpcPrincipalWarning);
    }

    [Theory, InlineData(null), InlineData("OwnerPersonId"), InlineData("OwnedPersonId")]
    public virtual void Does_not_rename_foreign_keys_together_when_columns_differ_on_entity_splitting_fragment(string? collidingColumn)
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Person>();
        modelBuilder.Entity<Owner>(b =>
        {
            b.Property<int>("PersonId");
            b.ToTable(nameof(Owner), table => table.Property("PersonId").HasColumnName("PersonId"));
            b.SplitToTable("Details", table => table.Property("PersonId").HasColumnName("OwnerPersonId"));
            b.HasOne<Person>().WithMany().HasForeignKey("PersonId");
            b.OwnsOne(o => o.Owned, owned =>
            {
                owned.Property<int>("AFragmentBlocker");
                owned.Property<int>("PersonId");
                owned.ToTable(nameof(Owner), table => table.Property("PersonId").HasColumnName("PersonId"));
                owned.SplitToTable("Details", table =>
                {
                    table.Property("PersonId").HasColumnName("OwnedPersonId");
                    table.Property("AFragmentBlocker");
                });
                owned.HasOne<Person>().WithMany().HasForeignKey("AFragmentBlocker")
                    .HasConstraintName("FK_Details_Person_" + (collidingColumn ?? "AFragmentBlocker"));
                owned.HasOne<Person>().WithMany().HasForeignKey("PersonId");
            });
            b.Navigation(o => o.Owned).IsRequired();
        });

        var model = Validate(modelBuilder);

        var relationalModel = model.GetRelationalModel();
        var mainConstraints = relationalModel.FindTable(nameof(Owner), null)!.ForeignKeyConstraints;
        var mainConstraint = Assert.Single(mainConstraints);
        Assert.Equal("FK_Owner_Person_PersonId", mainConstraint.Name);
        Assert.Equal(2, mainConstraint.MappedForeignKeys.Count());

        var constraints = relationalModel.FindTable("Details", null)!.ForeignKeyConstraints;
        var ownerConstraint = Assert.Single(constraints, c => Assert.Single(c.Columns).Name == "OwnerPersonId");
        var ownedConstraint = Assert.Single(constraints, c => Assert.Single(c.Columns).Name == "OwnedPersonId");
        Assert.Single(ownerConstraint.MappedForeignKeys);
        Assert.Single(ownedConstraint.MappedForeignKeys);
        Assert.NotEqual(ownerConstraint.Name, ownedConstraint.Name);
        var configuredConstraint = Assert.Single(
            constraints, c => c.Name == "FK_Details_Person_" + (collidingColumn ?? "AFragmentBlocker"));
        Assert.Equal("AFragmentBlocker", Assert.Single(configuredConstraint.MappedForeignKeys).Properties[0].Name);
    }

    [Fact]
    public virtual void Keeps_shared_constraint_on_entity_splitting_fragment_when_name_collides_on_another_fragment()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Person>();
        modelBuilder.Entity<Owner>(b =>
        {
            b.Property<int>("PersonId");
            b.ToTable(nameof(Owner), table => table.Property("PersonId").HasColumnName("PersonId"));
            b.SplitToTable("ADetails", table => table.Property("PersonId"));
            b.HasOne<Person>().WithMany().HasForeignKey("PersonId");
            b.OwnsOne(o => o.Owned, owned =>
            {
                owned.Property<int>("AFragmentBlocker");
                owned.Property<int>("BothPersonId");
                owned.Property<int>("ZPersonId");
                owned.ToTable(nameof(Owner), table => table.Property("BothPersonId").HasColumnName("PersonId"));
                owned.SplitToTable("BDetails", table =>
                {
                    table.Property("BothPersonId").HasColumnName("PersonId");
                    table.Property("AFragmentBlocker");
                });
                owned.SplitToTable("ADetails", table => table.Property("ZPersonId").HasColumnName("PersonId"));
                owned.HasOne<Person>().WithMany().HasForeignKey("AFragmentBlocker")
                    .HasConstraintName("FK_BDetails_Person_PersonId");
                owned.HasOne<Person>().WithMany().HasForeignKey("BothPersonId");
                owned.HasOne<Person>().WithMany().HasForeignKey("ZPersonId");
            });
            b.Navigation(o => o.Owned).IsRequired();
        });

        var model = Validate(modelBuilder);

        var relationalModel = model.GetRelationalModel();
        var constraint = Assert.Single(
            relationalModel.FindTable("ADetails", null)!.ForeignKeyConstraints,
            c => Assert.Single(c.Columns).Name == "PersonId");
        Assert.Equal("FK_ADetails_Person_PersonId", constraint.Name);
        Assert.Equal(2, constraint.MappedForeignKeys.Count());
        Assert.Contains(
            relationalModel.FindTable("BDetails", null)!.ForeignKeyConstraints, c => c.Name == "FK_BDetails_Person_PersonId1");

        var mainConstraint = Assert.Single(relationalModel.FindTable(nameof(Owner), null)!.ForeignKeyConstraints);
        Assert.Equal("FK_Owner_Person_PersonId", mainConstraint.Name);
        Assert.Equal(2, mainConstraint.MappedForeignKeys.Count());
    }

    [Fact]
    public virtual void Uniquifies_foreign_keys_sharing_constraints_on_different_tables_together()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Person>();
        modelBuilder.Entity<TwoOwnedOwner>(b =>
        {
            b.Property<int>("PersonId").HasColumnName("PersonId");
            b.HasOne<Person>().WithMany().HasForeignKey("PersonId");
            b.OwnsOne(o => o.First, owned =>
            {
                owned.Property<int>("PersonId");
                owned.ToTable(nameof(TwoOwnedOwner), table => table.Property("PersonId").HasColumnName("PersonId"));
                owned.SplitToTable("FirstDetails", table => table.Property("PersonId").HasColumnName("PersonId"));
                owned.HasOne<Person>().WithMany().HasForeignKey("PersonId");
            });
            b.OwnsOne(o => o.Second, owned =>
            {
                owned.Property<int>("AFragmentBlocker");
                owned.Property<int>("PersonId");
                owned.SplitToTable("FirstDetails", table => table.Property("PersonId").HasColumnName("PersonId"));
                owned.SplitToTable("SecondDetails", table =>
                {
                    table.Property("PersonId").HasColumnName("PersonId");
                    table.Property("AFragmentBlocker");
                });
                owned.HasOne<Person>().WithMany().HasForeignKey("AFragmentBlocker")
                    .HasConstraintName("FK_SecondDetails_Person_PersonId");
                owned.HasOne<Person>().WithMany().HasForeignKey("PersonId");
            });
            b.Navigation(o => o.First).IsRequired();
            b.Navigation(o => o.Second).IsRequired();
        });

        var model = Validate(modelBuilder);

        var relationalModel = model.GetRelationalModel();
        var mainConstraint = Assert.Single(relationalModel.FindTable(nameof(TwoOwnedOwner), null)!.ForeignKeyConstraints);
        Assert.Equal(2, mainConstraint.MappedForeignKeys.Count());

        var firstConstraint = Assert.Single(
            relationalModel.FindTable("FirstDetails", null)!.ForeignKeyConstraints,
            c => Assert.Single(c.Columns).Name == "PersonId");
        Assert.Equal(2, firstConstraint.MappedForeignKeys.Count());

        var secondConstraint = Assert.Single(
            relationalModel.FindTable("SecondDetails", null)!.ForeignKeyConstraints,
            c => Assert.Single(c.Columns).Name == "PersonId");
        Assert.NotEqual("FK_SecondDetails_Person_PersonId", secondConstraint.Name);
    }

    [Fact]
    public virtual void Keeps_name_of_foreign_key_not_renamed_with_foreign_key_sharing_constraint()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Person>();
        modelBuilder.Entity<ThreeOwnedOwner>(b =>
        {
            b.OwnsOne(o => o.First, owned =>
            {
                owned.Property<int>("PersonId");
                owned.ToTable(nameof(ThreeOwnedOwner), table => table.Property("PersonId").HasColumnName("PersonId"));
                owned.SplitToTable("Details", table => table.Property("PersonId").HasColumnName("PersonId"));
                owned.HasOne<Person>().WithMany().HasForeignKey("PersonId").OnDelete(DeleteBehavior.Cascade);
            });
            b.OwnsOne(o => o.Second, owned =>
            {
                owned.Property<int>("PersonId").HasColumnName("PersonId");
                owned.Property<int>("ZFragmentBlocker");
                owned.SplitToTable("Details", table => table.Property("ZFragmentBlocker"));
                owned.HasOne<Person>().WithMany().HasForeignKey("PersonId").OnDelete(DeleteBehavior.Cascade)
                    .HasConstraintName("FK_ThreeOwnedOwner_Person_PersonId");
                owned.HasOne<Person>().WithMany().HasForeignKey("ZFragmentBlocker").OnDelete(DeleteBehavior.Cascade)
                    .HasConstraintName("FK_Details_Person_PersonId");
            });
            b.OwnsOne(o => o.Third, owned =>
            {
                owned.Property<int>("PersonId").HasColumnName("PersonId");
                owned.HasOne<Person>().WithMany().HasForeignKey("PersonId").OnDelete(DeleteBehavior.Restrict);
            });
            b.Navigation(o => o.First).IsRequired();
            b.Navigation(o => o.Second).IsRequired();
            b.Navigation(o => o.Third).IsRequired();
        });

        var model = Validate(modelBuilder);

        var relationalModel = model.GetRelationalModel();
        var mainConstraints = relationalModel.FindTable(nameof(ThreeOwnedOwner), null)!.ForeignKeyConstraints;
        var secondConstraint = Assert.Single(mainConstraints, c => c.Name == "FK_ThreeOwnedOwner_Person_PersonId");
        Assert.Equal(ReferentialAction.Cascade, secondConstraint.OnDeleteAction);
        Assert.Contains(secondConstraint.MappedForeignKeys, fk => fk.DeclaringEntityType.Name.Contains(nameof(ThreeOwnedOwner.Second)));
        var thirdConstraint = Assert.Single(mainConstraints, c => c.OnDeleteAction == ReferentialAction.Restrict);
        Assert.NotEqual(secondConstraint.Name, thirdConstraint.Name);
        Assert.Equal(nameof(ThreeOwnedOwner.Third), ((IReadOnlyForeignKey)Assert.Single(thirdConstraint.MappedForeignKeys))
            .DeclaringEntityType.FindOwnership()!.PrincipalToDependent!.Name);

        var fragmentConstraint = Assert.Single(
            relationalModel.FindTable("Details", null)!.ForeignKeyConstraints, c => c.Name == "FK_Details_Person_PersonId");
        Assert.Equal("ZFragmentBlocker", Assert.Single(fragmentConstraint.Columns).Name);
    }

    [Fact]
    public virtual void Uniquifies_foreign_key_on_main_table_and_entity_splitting_fragment_with_different_names()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Person>();
        modelBuilder.Entity<Owner>(b =>
        {
            b.Property<int>("PersonId");
            b.Property<int>("OtherPersonId");
            b.ToTable(nameof(Owner), table => table.Property("PersonId").HasColumnName("PersonId"));
            b.SplitToTable("Details", table =>
            {
                table.Property("PersonId").HasColumnName("PersonId");
                table.Property("OtherPersonId");
            });
            b.HasOne<Person>().WithMany().HasForeignKey("PersonId");
            b.HasOne<Person>().WithMany().HasForeignKey("OtherPersonId").HasConstraintName("FK_Details_Person_PersonId");
            b.OwnsOne(o => o.Owned);
        });

        var model = Validate(modelBuilder);

        // The foreign key is only renamed on the fragment, where the name collides
        var relationalModel = model.GetRelationalModel();
        var mainConstraint = Assert.Single(
            relationalModel.FindTable(nameof(Owner), null)!.ForeignKeyConstraints, c => Assert.Single(c.Columns).Name == "PersonId");
        var fragmentConstraints = relationalModel.FindTable("Details", null)!.ForeignKeyConstraints;
        var fragmentConstraint = Assert.Single(fragmentConstraints, c => Assert.Single(c.Columns).Name == "PersonId");
        Assert.Equal("OtherPersonId", Assert.Single(fragmentConstraints, c => c.Name == "FK_Details_Person_PersonId").Columns.Single().Name);
        Assert.Equal("FK_Owner_Person_PersonId", mainConstraint.Name);
        Assert.Equal("FK_Details_Person_PersonId1", fragmentConstraint.Name);
    }

    [Fact]
    public virtual void Uniquifies_foreign_key_on_tpc_base_type_with_different_names_on_concrete_tables()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Owner>().OwnsOne(o => o.Owned);
        modelBuilder.Entity<LivingBeing>(b =>
        {
            b.UseTpcMappingStrategy();
            b.HasOne<Owner>().WithMany().HasForeignKey("OwnerId");
        });
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Employee>().HasOne<Owner>().WithMany().HasForeignKey("OtherOwnerId")
            .HasConstraintName("FK_Employee_Owner_OwnerId");

        var model = Validate(modelBuilder);

        var foreignKey = model.FindEntityType(typeof(LivingBeing))!.GetDeclaredForeignKeys()
            .Single(fk => fk.Properties.Single().Name == "OwnerId");
        var constraints = foreignKey.GetMappedConstraints().ToList();
        Assert.Equal(
            ["FK_Animal_Owner_OwnerId", "FK_Employee_Owner_OwnerId1", "FK_Person_Owner_OwnerId"],
            constraints.Select(c => c.Name).Order(StringComparer.Ordinal));
    }

    [Fact]
    public virtual void Uniquifies_foreign_key_of_table_sharing_entity_type_when_configured_name_collides()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Person>();
        modelBuilder.Entity<Owner>(b =>
        {
            b.Property<int>("PersonId");
            b.HasOne<Person>().WithMany().HasForeignKey("PersonId");
            b.OwnsOne(o => o.Owned, owned =>
            {
                owned.Property<int>("OtherPersonId");
                owned.HasOne<Person>().WithMany().HasForeignKey("OtherPersonId")
                    .HasConstraintName("FK_Owner_Person_PersonId");
            });
            b.Navigation(o => o.Owned).IsRequired();
        });

        var model = Validate(modelBuilder);

        var constraints = model.GetRelationalModel().FindTable(nameof(Owner), null)!.ForeignKeyConstraints;
        var ownedConstraint = Assert.Single(constraints, c => c.Name == "FK_Owner_Person_PersonId");
        Assert.Equal("Owned_OtherPersonId", Assert.Single(ownedConstraint.Columns).Name);
        var ownerConstraint = Assert.Single(constraints, c => Assert.Single(c.Columns).Name == "PersonId");
        Assert.Equal(nameof(Person), ownerConstraint.PrincipalTable.Name);
        Assert.NotEqual("FK_Owner_Person_PersonId", ownerConstraint.Name);
    }

    [Fact]
    public virtual void Finds_shared_root_foreign_key_targeting_entity_splitting_fragment()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Person>().SplitToTable("PersonDetails", s => s.Property(p => p.Name));
        modelBuilder.Entity<Owner>(b =>
        {
            b.Property<string>("OtherPersonName");
            b.HasOne<Person>().WithMany().HasForeignKey("OtherPersonName").HasPrincipalKey(p => p.Name);
        });
        BuildForeignKeysSharingRow(modelBuilder, fk => fk.HasConstraintName("FK_Owner_PersonName"));

        var (rootForeignKey, foreignKey) = FindForeignKeysSharingRow(Validate(modelBuilder));

        Assert.Same(Assert.Single(rootForeignKey.GetMappedConstraints()), Assert.Single(foreignKey.GetMappedConstraints()));
        Assert.Same(rootForeignKey, foreignKey.FindSharedObjectRootForeignKey(StoreObjectIdentifier.Table(nameof(Owner))));
    }

    [Fact]
    public virtual void Does_not_find_shared_root_for_unconstrained_foreign_keys_to_entity_splitting_fragment()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Person>().SplitToTable("PersonDetails", table => table.Property(p => p.Name));
        BuildForeignKeysSharingRow(modelBuilder, fk => fk.IsConstrained(false), fk => fk.IsConstrained(false));

        var (ownerForeignKey, ownedForeignKey) = FindForeignKeysSharingRow(Validate(modelBuilder));

        Assert.Empty(ownerForeignKey.GetMappedConstraints());
        Assert.Empty(ownedForeignKey.GetMappedConstraints());
        Assert.Null(ownedForeignKey.FindSharedObjectRootForeignKey(StoreObjectIdentifier.Table(nameof(Owner))));
    }

    [Fact]
    public virtual void Ignores_redundant_foreign_key_to_inherited_tpc_alternate_key()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<LivingBeing>().UseTpcMappingStrategy().HasAlternateKey(e => e.Name);
        modelBuilder.Entity<Person>().ToTable(nameof(Person));
        modelBuilder.Entity<Employee>(b =>
        {
            b.ToTable(nameof(Employee));
            b.HasOne<Employee>().WithMany().HasForeignKey(e => e.Name).HasPrincipalKey(e => e.Name)
                .HasConstraintName("FK_Employee_Owner");
            b.HasOne<Owner>().WithMany().HasForeignKey("OwnerId")
                .HasConstraintName("FK_Employee_Owner");
        });
        modelBuilder.Entity<Owner>().Ignore(o => o.Owned);

        var model = Validate(modelBuilder);

        var employee = model.FindEntityType(typeof(Employee))!;
        var redundantForeignKey = Assert.Single(employee.GetDeclaredForeignKeys(), fk => fk.PrincipalEntityType == employee);
        Assert.Empty(redundantForeignKey.GetMappedConstraints());
        var employeeTable = model.GetRelationalModel().FindTable(nameof(Employee), null)!;
        var constraint = Assert.Single(employeeTable.ForeignKeyConstraints);
        Assert.Equal("FK_Employee_Owner", constraint.Name);
        Assert.Equal(nameof(Owner), constraint.PrincipalTable.Name);
    }

    [Fact]
    public virtual void Finds_shared_root_foreign_key_targeting_inherited_tpc_alternate_key()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<LivingBeing>().UseTpcMappingStrategy();
        modelBuilder.Entity<Person>().ToTable(nameof(Person));
        modelBuilder.Entity<Owner>(b =>
        {
            // The abstract principal isn't mapped to a table, so this foreign key has no constraint and is skipped
            b.Property<int>("ALivingBeingId");
            b.HasOne<LivingBeing>().WithMany().HasForeignKey("ALivingBeingId");
        });
        BuildForeignKeysSharingRow(modelBuilder, fk => fk.HasConstraintName("FK_Owner_PersonName"));

        var (rootForeignKey, foreignKey) = FindForeignKeysSharingRow(Validate(modelBuilder));

        var constraint = Assert.Single(rootForeignKey.GetMappedConstraints());
        Assert.Equal(nameof(Person), constraint.PrincipalTable.Name);
        Assert.Same(constraint, Assert.Single(foreignKey.GetMappedConstraints()));
        Assert.Same(rootForeignKey, foreignKey.FindSharedObjectRootForeignKey(StoreObjectIdentifier.Table(nameof(Owner))));
    }

    // The fragment is processed before the owner's main table or after it, depending on its name
    [Theory, InlineData("Details", false), InlineData("Details", true), InlineData("ZDetails", true)]
    public virtual void Uniquifies_foreign_key_on_entity_splitting_fragment_that_is_main_table_of_another_entity_type(
        string fragment,
        bool sameColumn)
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Person>();
        modelBuilder.Entity<Owner>(b =>
        {
            b.Property<int>("PersonId");
            b.Property<int>("MainValue");
            b.SplitToTable(fragment, table => table.Property("PersonId").HasColumnName("PersonId"));
            b.HasOne<Person>().WithMany().HasForeignKey("PersonId").OnDelete(DeleteBehavior.Cascade);
            b.OwnsOne(o => o.Owned, owned =>
            {
                owned.ToTable(fragment);
                owned.Property<int>("OtherPersonId").HasColumnName(sameColumn ? "PersonId" : "OtherPersonId");
                var ownedForeignKey = owned.HasOne<Person>().WithMany().HasForeignKey("OtherPersonId").OnDelete(DeleteBehavior.Restrict);
                if (!sameColumn)
                {
                    ownedForeignKey.HasConstraintName($"FK_{fragment}_Person_PersonId");
                }
            });
            b.Navigation(o => o.Owned).IsRequired();
        });

        var model = Validate(modelBuilder);

        var constraints = model.GetRelationalModel().FindTable(fragment, null)!.ForeignKeyConstraints
            .Where(c => c.PrincipalTable.Name == nameof(Person)).ToList();
        Assert.Equal(
            [$"FK_{fragment}_Person_PersonId", $"FK_{fragment}_Person_PersonId1"],
            constraints.Select(c => c.Name).Order(StringComparer.Ordinal));
        var ownerConstraint = Assert.Single(constraints, c => c.OnDeleteAction == ReferentialAction.Cascade);
        Assert.Equal("PersonId", Assert.Single(ownerConstraint.Columns).Name);
        var ownedConstraint = Assert.Single(constraints, c => c.OnDeleteAction == ReferentialAction.Restrict);
        Assert.Equal(sameColumn ? "PersonId" : "OtherPersonId", Assert.Single(ownedConstraint.Columns).Name);
    }

    [Fact]
    public virtual void Detects_duplicate_foreign_key_names_on_entity_splitting_fragment_that_is_main_table_of_another_entity_type()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Person>();
        modelBuilder.Entity<Owner>(b =>
        {
            b.Property<int>("PersonId");
            b.Property<int>("MainValue");
            b.SplitToTable("Details", table => table.Property("PersonId"));
            b.HasOne<Person>().WithMany().HasForeignKey("PersonId").HasConstraintName("FK_Details_Person");
            b.OwnsOne(o => o.Owned, owned =>
            {
                owned.ToTable("Details");
                owned.Property<int>("OtherPersonId");
                owned.HasOne<Person>().WithMany().HasForeignKey("OtherPersonId").HasConstraintName("FK_Details_Person");
            });
            b.Navigation(o => o.Owned).IsRequired();
        });

        VerifyError(
            RelationalStrings.DuplicateForeignKeyColumnMismatch(
                "{'OtherPersonId'}", nameof(OwnedEntity),
                "{'PersonId'}", nameof(Owner),
                "Details", "FK_Details_Person",
                "{'Owned_OtherPersonId'}",
                "{'PersonId'}"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_foreignKey_names_to_inherited_tpc_alternate_key_with_different_delete_behavior()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<LivingBeing>().UseTpcMappingStrategy();
        modelBuilder.Entity<Person>().ToTable(nameof(Person));
        BuildForeignKeysSharingRow(
            modelBuilder,
            fk => fk.OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_Owner_PersonName"),
            fk => fk.OnDelete(DeleteBehavior.SetNull).HasConstraintName("FK_Owner_PersonName"));

        VerifyError(
            RelationalStrings.DuplicateForeignKeyDeleteBehaviorMismatch(
                "{'PersonName'}", nameof(Owner),
                "{'PersonName'}", nameof(OwnedEntity),
                nameof(Owner), "FK_Owner_PersonName",
                DeleteBehavior.Cascade, DeleteBehavior.SetNull),
            modelBuilder);
    }

    [Fact]
    public virtual void Uniquifies_convention_foreign_key_names_to_inherited_tpc_alternate_key()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<LivingBeing>().UseTpcMappingStrategy();
        modelBuilder.Entity<Person>().ToTable(nameof(Person));
        BuildForeignKeysSharingRow(
            modelBuilder, fk => fk.OnDelete(DeleteBehavior.Cascade), fk => fk.OnDelete(DeleteBehavior.SetNull));

        var model = Validate(modelBuilder);

        var constraints = model.GetRelationalModel().FindTable(nameof(Owner), null)!.ForeignKeyConstraints
            .OrderBy(c => c.Name, StringComparer.Ordinal);
        Assert.Collection(
            constraints,
            c =>
            {
                Assert.Equal("FK_Owner_Person_PersonName", c.Name);
                Assert.Equal(nameof(Person), c.PrincipalTable.Name);
            },
            c =>
            {
                Assert.Equal("FK_Owner_Person_PersonName1", c.Name);
                Assert.Equal(nameof(Person), c.PrincipalTable.Name);
            });
    }

    [Fact]
    public virtual void Constraint_name_matches_mapped_constraint_for_tpt_alternate_key_on_base_type()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<LivingBeing>().UseTptMappingStrategy().ToTable(nameof(LivingBeing));
        modelBuilder.Entity<Person>().ToTable(nameof(Person));
        var fk = modelBuilder.Entity<Owner>().Ignore(o => o.Owned)
            .HasOne<Person>().WithMany().HasForeignKey("PersonName").HasPrincipalKey(p => p.Name).Metadata;

        var model = Validate(modelBuilder);
        var foreignKey = model.FindEntityType(typeof(Owner))!.FindForeignKey(fk.Properties, fk.PrincipalKey, fk.PrincipalEntityType)!;

        Assert.DoesNotContain(LoggerFactory.Log, l => l.Id == RelationalEventId.ForeignKeyPropertiesMappedToUnrelatedTables);
        var constraint = Assert.Single(foreignKey.GetMappedConstraints());
        Assert.Equal(nameof(LivingBeing), constraint.PrincipalTable.Name);
        Assert.Equal("FK_Owner_LivingBeing_PersonName", constraint.Name);
    }

    [Fact]
    public virtual void Constraint_name_matches_single_mapped_constraint_for_entity_splitting_link()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Person>().SplitToTable("PersonDetails", s => s.Property(p => p.Name));

        var model = Validate(modelBuilder);
        var person = model.FindEntityType(typeof(Person))!;
        var foreignKey = Assert.Single(person.GetForeignKeys(), fk => fk.PrincipalEntityType == person);
        var constraint = Assert.Single(foreignKey.GetMappedConstraints());

        Assert.Equal("PersonDetails", constraint.Table.Name);
        Assert.Equal(nameof(Person), constraint.PrincipalTable.Name);
        Assert.Equal(constraint.Name, foreignKey.GetConstraintName());
    }

    [Fact]
    public virtual void Default_name_identifies_principal_fragment_when_constraint_is_disabled()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Person>().SplitToTable("PersonDetails", table => table.Property(p => p.Name));
        modelBuilder.Entity<Owner>().Ignore(o => o.Owned)
            .HasOne<Person>().WithMany().HasForeignKey("PersonName").HasPrincipalKey(p => p.Name)
            .IsConstrained(false);

        var model = Validate(modelBuilder);

        var foreignKey = Assert.Single(model.FindEntityType(typeof(Owner))!.GetDeclaredForeignKeys());
        Assert.Null(foreignKey.GetConstraintName());
        Assert.Empty(foreignKey.GetMappedConstraints());
        Assert.Equal("FK_Owner_PersonDetails_PersonName", foreignKey.GetDefaultName());
    }

    [Fact]
    public virtual void Detects_duplicate_index_names_within_hierarchy_with_different_column_count()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>().Property<int>("Shadow");
        modelBuilder.Entity<Cat>().HasIndex(nameof(Cat.Name), "Shadow").HasDatabaseName("IX");
        modelBuilder.Entity<Dog>().HasIndex(d => d.Name).HasDatabaseName("IX");

        VerifyError(
            RelationalStrings.DuplicateIndexColumnMismatch(
                "{'" + nameof(Dog.Name) + "'}", nameof(Dog),
                "{'" + nameof(Cat.Name) + "', 'Shadow'}", nameof(Cat),
                nameof(Animal), "IX",
                "{'" + nameof(Dog.Name) + "'}",
                "{'" + nameof(Cat.Name) + "', 'Shadow'}"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_index_names_within_hierarchy_with_different_column_order()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>(et =>
        {
            et.Property(c => c.Breed).HasColumnName("Breed");
            et.HasIndex(c => new { c.Name, c.Breed }).HasDatabaseName("IX");
        });
        modelBuilder.Entity<Dog>(et =>
        {
            et.Property(c => c.Breed).HasColumnName("Breed");
            et.HasIndex(d => new { d.Breed, d.Name }).HasDatabaseName("IX");
        });

        VerifyError(
            RelationalStrings.DuplicateIndexColumnMismatch(
                "{'" + nameof(Dog.Breed) + "', '" + nameof(Dog.Name) + "'}", nameof(Dog),
                "{'" + nameof(Cat.Name) + "', '" + nameof(Cat.Breed) + "'}", nameof(Cat),
                nameof(Animal), "IX",
                "{'" + nameof(Dog.Breed) + "', '" + nameof(Dog.Name) + "'}",
                "{'" + nameof(Cat.Name) + "', '" + nameof(Cat.Breed) + "'}"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_index_names_within_hierarchy_mapped_to_different_columns()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>().HasIndex(c => new { c.Name, c.Breed }).HasDatabaseName("IX");
        modelBuilder.Entity<Dog>().HasIndex(d => new { d.Name, d.Breed }).HasDatabaseName("IX");
        modelBuilder.Entity<Dog>().Property(d => d.Breed).HasColumnName("DogBreed");

        VerifyError(
            RelationalStrings.DuplicateIndexColumnMismatch(
                "{'" + nameof(Dog.Name) + "', '" + nameof(Dog.Breed) + "'}", nameof(Dog),
                "{'" + nameof(Cat.Name) + "', '" + nameof(Cat.Breed) + "'}", nameof(Cat),
                nameof(Animal), "IX",
                "{'" + nameof(Dog.Name) + "', 'DogBreed'}",
                "{'" + nameof(Cat.Name) + "', '" + nameof(Cat.Breed) + "'}"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_index_names_within_hierarchy_with_different_uniqueness()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>().HasIndex(c => c.Name).IsUnique().HasDatabaseName("IX_Animal_Name");
        modelBuilder.Entity<Dog>().HasIndex(d => d.Name).IsUnique(false).HasDatabaseName("IX_Animal_Name");

        VerifyError(
            RelationalStrings.DuplicateIndexUniquenessMismatch(
                "{'" + nameof(Dog.Name) + "'}", nameof(Dog),
                "{'" + nameof(Cat.Name) + "'}", nameof(Cat),
                nameof(Animal), "IX_Animal_Name"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_index_names_within_hierarchy_with_different_sort_orders()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>().HasIndex(c => c.Name).HasDatabaseName("IX_Animal_Name")
            .IsDescending(true);
        modelBuilder.Entity<Dog>().HasIndex(d => d.Name).HasDatabaseName("IX_Animal_Name")
            .IsDescending(false);

        VerifyError(
            RelationalStrings.DuplicateIndexSortOrdersMismatch(
                "{'" + nameof(Dog.Name) + "'}", nameof(Dog),
                "{'" + nameof(Cat.Name) + "'}", nameof(Cat),
                nameof(Animal), "IX_Animal_Name"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_index_names_within_hierarchy_with_different_filters()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>().HasIndex(c => c.Name).HasFilter("Foo").HasDatabaseName("IX_Animal_Name");
        modelBuilder.Entity<Dog>().HasIndex(d => d.Name).HasFilter("Bar").HasDatabaseName("IX_Animal_Name");

        VerifyError(
            RelationalStrings.DuplicateIndexFiltersMismatch(
                "{'" + nameof(Dog.Name) + "'}", nameof(Dog),
                "{'" + nameof(Cat.Name) + "'}", nameof(Cat),
                nameof(Animal), "IX_Animal_Name",
                "Bar", "Foo"),
            modelBuilder);
    }

    [Fact]
    public virtual void Passes_for_incompatible_indexes_within_hierarchy_when_one_name_configured_explicitly()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        var index1 = modelBuilder.Entity<Cat>().HasIndex(c => c.Name).IsUnique().HasDatabaseName("IX_Animal_Name").Metadata;
        var index2 = modelBuilder.Entity<Dog>().HasIndex(d => d.Name).IsUnique(false).Metadata;

        Validate(modelBuilder);

        Assert.Equal("IX_Animal_Name", index1.GetDatabaseName());
        Assert.Equal("IX_Animal_Name1", index2.GetDatabaseName());
    }

    [Fact]
    public virtual void Passes_for_compatible_duplicate_index_names_within_hierarchy()
    {
        var modelBuilder = CreateConventionModelBuilder();
        IMutableIndex index1 = null!;
        IMutableIndex index2 = null!;
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>(et =>
        {
            et.Property(c => c.Breed).HasColumnName("Breed");
            index1 = et.HasIndex(c => c.Breed, "IX_Animal_Breed").Metadata;
        });
        modelBuilder.Entity<Dog>(et =>
        {
            et.Property(c => c.Breed).HasColumnName("Breed");
            index2 = et.HasIndex(c => c.Breed, "IX_Animal_Breed").Metadata;
        });

        Validate(modelBuilder);

        Assert.NotSame(index1, index2);
        Assert.Equal(index1.GetDatabaseName(), index2.GetDatabaseName());
    }

    [Fact]
    public virtual void Passes_for_indexes_on_related_types_mapped_to_different_tables()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<PropertyBase>();
        modelBuilder.Entity<Property>();

        Validate(modelBuilder);
    }

    [Table("Objects")]
    private abstract class PropertyBase
    {
        public int Id { get; set; }

        public Organization Organization { get; set; } = null!;
    }

    private class Organization
    {
        public int Id { get; set; }
    }

    [Table("Properties")]
    private class Property : PropertyBase
    {
        public PropertyDetails Details { get; set; } = null!;
    }

    [Owned]
    private class PropertyDetails
    {
        public Address Address { get; set; } = null!;
    }

    private class Address
    {
        public int Id { get; set; }
    }

    [Fact]
    public virtual void Passes_with_missing_concurrency_token_on_the_base_type_without_convention()
    {
        var modelBuilder = CreateModelBuilderWithoutConvention<TableSharingConcurrencyTokenConvention>();
        modelBuilder.Entity<Person>().ToTable(nameof(Animal))
            .Property<byte[]>("Version").IsRowVersion().HasColumnName("Version");
        modelBuilder.Entity<Animal>().HasOne(a => a.FavoritePerson).WithOne().HasForeignKey<Person>(p => p.Id);
        modelBuilder.Entity<Cat>()
            .Property<byte[]>("Version").IsRowVersion().HasColumnName("Version");

        var model = Validate(modelBuilder);

        var animalType = model.FindEntityType(typeof(Animal))!;
        Assert.Null(animalType.GetDeclaredProperties().SingleOrDefault(p => p.IsConcurrencyToken));
    }

    [Fact]
    public virtual void Detects_missing_concurrency_token_on_the_sharing_type_without_convention()
    {
        var modelBuilder = CreateModelBuilderWithoutConvention<TableSharingConcurrencyTokenConvention>();
        modelBuilder.Entity<Person>().ToTable(nameof(Animal));
        modelBuilder.Entity<Animal>().HasOne(a => a.FavoritePerson).WithOne().HasForeignKey<Person>(p => p.Id);
        modelBuilder.Entity<Animal>().Property<byte[]>("Version").IsRowVersion().HasColumnName("Version");

        VerifyError(
            RelationalStrings.MissingConcurrencyColumn(nameof(Person), "Version", nameof(Animal)),
            modelBuilder);
    }

    [Fact]
    public virtual void Passes_for_missing_concurrency_token_property_on_the_base_type()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Person>().ToTable(nameof(Animal))
            .Property<byte[]>("Version").IsRowVersion().HasColumnName("Version");
        modelBuilder.Entity<Animal>().HasOne(a => a.FavoritePerson).WithOne().HasForeignKey<Person>(p => p.Id);
        modelBuilder.Entity<Cat>()
            .Property<byte[]>("Version").IsRowVersion().HasColumnName("Version");

        var model = Validate(modelBuilder);

        var animalType = model.FindEntityType(typeof(Animal))!;
        Assert.Null(animalType.GetDeclaredProperties().SingleOrDefault(p => p.IsConcurrencyToken));
    }

    [Fact]
    public virtual void Passes_for_missing_concurrency_token_property_on_the_base_type_when_derived_is_sharing()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Person>().ToTable(nameof(Animal))
            .Property<byte[]>("Version").IsRowVersion().HasColumnName("Version");
        modelBuilder.Entity<Animal>().Ignore(p => p.FavoritePerson);
        modelBuilder.Entity<Cat>().HasOne<Person>().WithOne().HasForeignKey<Person>(p => p.Id);
        modelBuilder.Entity<Cat>()
            .Property<byte[]>("Version").IsRowVersion().HasColumnName("Version");

        var model = Validate(modelBuilder);

        var animalType = model.FindEntityType(typeof(Animal))!;
        Assert.DoesNotContain(animalType.GetProperties(), p => p.IsConcurrencyToken);
    }

    [Fact]
    public virtual void Passes_for_missing_concurrency_token_property_on_the_sharing_type()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Person>().ToTable(nameof(Animal));
        modelBuilder.Entity<Animal>().HasOne(a => a.FavoritePerson).WithOne().HasForeignKey<Person>(p => p.Id);
        modelBuilder.Entity<Animal>().Property<ulong>("Version")
            .HasConversion<byte[]>().IsRowVersion();

        var model = Validate(modelBuilder);

        var personType = model.FindEntityType(typeof(Person))!;
        var concurrencyProperty = personType.GetDeclaredProperties().Single(p => p.IsConcurrencyToken);
        Assert.Equal("Version", concurrencyProperty.GetColumnName());
        Assert.Equal(typeof(ulong), concurrencyProperty.ClrType);
    }

    [Fact]
    public virtual void Passes_for_explicitly_mapped_concurrency_tokens_with_table_sharing()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Person>().ToTable(nameof(Animal))
            .Property<byte[]>("Version").IsRowVersion();
        modelBuilder.Entity<Animal>()
            .HasOne(a => a.FavoritePerson).WithOne().HasForeignKey<Person>(p => p.Id);
        modelBuilder.Entity<Animal>()
            .Property<byte[]>("Version").IsRowVersion();
        modelBuilder.Entity<Cat>();
        modelBuilder.Entity<Dog>();

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Passes_for_missing_concurrency_token_on_owner()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>().OwnsOne(
            a => a.FavoritePerson,
            pb => pb.Property<byte[]>("Version").IsRowVersion().HasColumnName("Version"));
        modelBuilder.Entity<Dog>().OwnsOne(a => a.FavoritePerson);

        var model = Validate(modelBuilder);

        var animalType = model.FindEntityType(typeof(Animal))!;
        Assert.Null(animalType.GetDeclaredProperties().SingleOrDefault(p => p.IsConcurrencyToken));

        var dogType = model.FindEntityType(typeof(Dog))!;
        Assert.Null(dogType.GetDeclaredProperties().SingleOrDefault(p => p.IsConcurrencyToken));
    }

    [Fact]
    public virtual void Passes_for_explicitly_mapped_concurrency_tokens_with_owned()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>().Property<byte[]>("Version").IsRowVersion();
        modelBuilder.Entity<Cat>().OwnsOne(
            a => a.FavoritePerson,
            pb => pb.Property<byte[]>("Version").IsRowVersion());
        modelBuilder.Entity<Dog>().Ignore(d => d.FavoritePerson);

        var model = Validate(modelBuilder);

        var dogType = model.FindEntityType(typeof(Dog))!;
        Assert.Null(dogType.GetDeclaredProperties().SingleOrDefault(p => p.IsConcurrencyToken));
    }

    [Fact]
    public virtual void Passes_for_non_hierarchical_model()
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        var model = modelBuilder.Model;

        var entityA = model.AddEntityType(typeof(A));
        SetPrimaryKey(entityA);
        AddProperties(entityA);

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Passes_for_missing_discriminator_value_for_abstract_class()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Abstract>();
        modelBuilder.Entity<A>().HasDiscriminator<byte>("ClassType")
            .HasValue<A>(0)
            .HasValue<C>(1)
            .HasValue<D>(2)
            .HasValue<Generic<string>>(3);

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Detects_derived_entity_type_mapped_to_a_different_SQL_query()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>().ToSqlQuery("sql");
        modelBuilder.Entity<Cat>().ToSqlQuery("sql2");

        VerifyError(
            RelationalStrings.InvalidMappedSqlQueryDerivedType(nameof(Cat), nameof(Animal)),
            modelBuilder);
    }

    [Fact]
    public virtual void Passes_for_TPT()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>().ToTable("Cat").ToView("Cat");

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Passes_for_unconfigured_entity_type_in_TPT()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>().ToTable("Cat");
        modelBuilder.Entity<Dog>();

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Detects_clashing_entity_types_in_view_TPT()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>().ToTable("Cat").ToView("Cat");
        modelBuilder.Entity<Dog>().ToTable("Dog").ToView("Cat");

        VerifyError(
            RelationalStrings.NonTphViewClash(nameof(Dog), nameof(Cat), "Cat"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_table_and_view_TPT_mismatch()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>().ToTable("Animal").ToView("Animal");
        modelBuilder.Entity<Cat>().ToTable("Animal").ToView("Cat");

        VerifyError(
            RelationalStrings.NonTphTableClash(nameof(Cat), nameof(Animal), "Animal"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_TPT_with_discriminator()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>().HasDiscriminator<int>("Discriminator");
        modelBuilder.Entity<Cat>().ToTable("Cat");

        VerifyError(
            RelationalStrings.TphTableMismatch(nameof(Cat), nameof(Cat), nameof(Animal), nameof(Animal)),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_view_TPT_with_discriminator()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>().ToView("Animal").HasDiscriminator<int>("Discriminator");
        modelBuilder.Entity<Cat>().ToView("Cat");

        VerifyError(
            RelationalStrings.TphViewMismatch(nameof(Cat), nameof(Cat), nameof(Animal), nameof(Animal)),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_TPT_with_keyless_entity_type()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>().HasNoKey();
        modelBuilder.Entity<Cat>().ToTable("Cat");

        VerifyError(
            RelationalStrings.KeylessMappingStrategy("TPT", nameof(Animal)),
            modelBuilder);
    }

    [Fact]
    public virtual void Passes_on_valid_table_sharing_with_TPT()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<Animal>()
            .Ignore(a => a.FavoritePerson);

        modelBuilder.Entity<Cat>(x =>
        {
            x.ToTable("Cat");
            x.HasOne(c => c.FavoritePerson).WithOne().HasForeignKey<Person>(c => c.Id);
        });

        modelBuilder.Entity<Person>().ToTable("Cat");

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Detects_linking_relationship_on_derived_type_in_TPT()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<Animal>()
            .Ignore(a => a.FavoritePerson);

        modelBuilder.Entity<Cat>(x =>
        {
            x.ToTable("Cat");
            x.HasOne(c => c.FavoritePerson).WithOne().HasForeignKey<Cat>(c => c.Id);
        });

        modelBuilder.Entity<Person>().ToTable("Cat");

        VerifyError(
            RelationalStrings.IncompatibleTableDerivedRelationship(
                "Cat", "Cat", "Person"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_linking_relationship_on_derived_type_in_TPT_views()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<Animal>()
            .Ignore(a => a.FavoritePerson)
            .ToView("Animal");

        modelBuilder.Entity<Cat>(x =>
        {
            x.ToView("Cat");
            x.HasOne(c => c.FavoritePerson).WithOne().HasForeignKey<Cat>(c => c.Id);
        });

        modelBuilder.Entity<Person>().ToView("Cat");

        VerifyError(
            RelationalStrings.IncompatibleViewDerivedRelationship(
                "Cat", "Cat", "Person"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_unmapped_foreign_keys_in_TPT()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>()
            .Ignore(a => a.FavoritePerson)
            .Property<int>("FavoritePersonId");
        modelBuilder.Entity<Cat>().ToTable("Cat")
            .HasOne<Person>().WithMany()
            .HasForeignKey("FavoritePersonId");

        var definition =
            RelationalResources.LogForeignKeyPropertiesMappedToUnrelatedTables(new TestLogger<TestRelationalLoggingDefinitions>());
        VerifyWarning(
            definition.GenerateMessage(l => l.Log(
                definition.Level,
                definition.EventId,
                definition.MessageFormat,
                "{'FavoritePersonId'}", nameof(Cat), nameof(Person), "{'FavoritePersonId'}", nameof(Cat), "{'Id'}",
                nameof(Person))),
            modelBuilder,
            LogLevel.Error);
    }

    [Fact]
    public virtual void Passes_for_ToTable_for_abstract_class()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Abstract>().ToTable("Abstract");
        modelBuilder.Entity<A>();
        modelBuilder.Entity<Generic<string>>();

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Passes_for_abstract_class_TPC()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Abstract>();
        modelBuilder.Entity<A>().UseTpcMappingStrategy();
        modelBuilder.Entity<Generic<string>>().ToTable("G");

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Passes_for_view_TPC()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>().ToTable((string?)null).UseTpcMappingStrategy();
        modelBuilder.Entity<Cat>().ToView("Cat");

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Detects_invalid_MappingStrategy()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>().HasAnnotation(RelationalAnnotationNames.MappingStrategy, "TTT");
        modelBuilder.Entity<Cat>();

        VerifyError(
            RelationalStrings.InvalidMappingStrategy("TTT", nameof(Animal)),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_MappingStrategy_on_derived_types()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Cat>().HasBaseType((string?)null);
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>().ToTable("Cat").ToView("Cat").UseTpcMappingStrategy().HasBaseType(typeof(Animal));

        VerifyError(
            RelationalStrings.DerivedStrategy(nameof(Cat), "TPC"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_ToTable_for_abstract_class_TPC()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Abstract>().ToTable("Abstract", "dbo").UseTpcMappingStrategy();
        modelBuilder.Entity<Generic<string>>();

        VerifyError(
            RelationalStrings.AbstractTpc(nameof(Abstract), "dbo.Abstract"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_ToView_for_abstract_class_TPC()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Abstract>().ToView("Abstract").UseTpcMappingStrategy();
        modelBuilder.Entity<Generic<string>>();

        VerifyError(
            RelationalStrings.AbstractTpc(nameof(Abstract), "Abstract"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_ToFunction_for_abstract_class_TPC()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Abstract>().ToFunction("Abstract").UseTpcMappingStrategy();
        modelBuilder.Entity<Generic<string>>();

        VerifyError(
            RelationalStrings.AbstractTpc(nameof(Abstract), "Abstract"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_UsingStoredProcedure_for_abstract_class_TPC()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Abstract>().InsertUsingStoredProcedure("Insert", s => s.HasParameter(s => s.Id))
            .UseTpcMappingStrategy();
        modelBuilder.Entity<Generic<string>>();

        VerifyError(
            RelationalStrings.AbstractTpc(nameof(Abstract), "Insert"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_clashing_entity_types_in_views_TPC()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>().UseTpcMappingStrategy();
        modelBuilder.Entity<Cat>().ToTable("Cat").ToView("Cat");
        modelBuilder.Entity<Dog>().ToTable("Dog").ToView("Cat");

        VerifyError(
            RelationalStrings.NonTphViewClash(nameof(Dog), nameof(Cat), "Cat"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_table_and_view_TPC_mismatch()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>().UseTpcMappingStrategy().ToTable("Animal").ToView("Animal");
        modelBuilder.Entity<Cat>().ToTable("Animal").ToView("Cat");

        VerifyError(
            RelationalStrings.NonTphTableClash(nameof(Cat), nameof(Animal), "Animal"),
            modelBuilder);
    }

    [Fact]
    public virtual void Passes_on_TPC_with_keyless_entity_type()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>().UseTpcMappingStrategy().HasNoKey();
        modelBuilder.Entity<Cat>().ToTable("Cat");

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Detects_view_TPC_with_discriminator()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>().ToView("Animal").UseTpcMappingStrategy().HasDiscriminator<int>("Discriminator");
        modelBuilder.Entity<Cat>().ToView("Cat");

        VerifyError(
            RelationalStrings.NonTphMappingStrategy("TPC", nameof(Animal)),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_store_generated_PK_in_TPC()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<Animal>(b =>
        {
            b.UseTpcMappingStrategy();
            b.Property(e => e.Id).ValueGeneratedOnAdd();
        });

        modelBuilder.Entity<Cat>();

        var definition =
            RelationalResources.LogTpcStoreGeneratedIdentity(new TestLogger<TestRelationalLoggingDefinitions>());
        VerifyWarning(
            definition.GenerateMessage(nameof(Animal), nameof(Animal.Id)),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_table_sharing_with_TPC_on_dependent()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<Animal>()
            .ToTable("Animal")
            .HasOne(c => c.FavoritePerson).WithOne().HasForeignKey<Person>(c => c.Id);

        modelBuilder.Entity<Person>().ToTable("Animal").UseTpcMappingStrategy();
        modelBuilder.Entity<Employee>().ToTable("Employee");

        VerifyError(
            RelationalStrings.TpcTableSharingDependent("Person", "Animal", "Employee", "Employee"),
            modelBuilder);
    }

    [Fact]
    public virtual void Passes_on_valid_view_sharing_with_TPC()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<Animal>()
            .UseTpcMappingStrategy()
            .ToView("Animal")
            .Ignore(a => a.FavoritePerson);

        modelBuilder.Entity<Cat>(x =>
        {
            x.ToView("Cat");
            x.HasOne(c => c.FavoritePerson).WithOne().HasForeignKey<Person>(c => c.Id);
        });

        modelBuilder.Entity<Person>().ToView("Cat");

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Detects_view_sharing_on_base_with_TPC()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<Animal>()
            .UseTpcMappingStrategy()
            .ToView("Animal")
            .HasOne(c => c.FavoritePerson).WithOne().HasForeignKey<Person>(c => c.Id);

        modelBuilder.Entity<Cat>(x => x.ToView("Cat"));

        modelBuilder.Entity<Person>().ToView("Animal");

        VerifyError(
            RelationalStrings.TpcTableSharing("Person", "Animal", "Animal"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_owned_table_sharing_on_abstract_class_with_TPC()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<LivingBeing>()
            .UseTpcMappingStrategy()
            .OwnsOne(b => b.Details);

        modelBuilder.Entity<Animal>();

        VerifyError(
            RelationalStrings.UnmappedNonTPHOwner("LivingBeing", "Details", "OwnedEntity", "Table"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_owned_view_sharing_on_abstract_class_with_TPT()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<LivingBeing>()
            .UseTptMappingStrategy()
            .OwnsOne(
                b => b.Details, ob => ob.ToTable((string?)null));

        modelBuilder.Entity<Animal>()
            .ToView("Animal");

        VerifyError(
            RelationalStrings.UnmappedNonTPHOwner("LivingBeing", "Details", "OwnedEntity", "View"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_linking_relationship_on_derived_type_in_TPC()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<Animal>()
            .UseTpcMappingStrategy()
            .Ignore(a => a.FavoritePerson);

        modelBuilder.Entity<Cat>(x =>
        {
            x.ToTable("Cat");
            x.HasOne(c => c.FavoritePerson).WithOne().HasForeignKey<Cat>(c => c.Id);
        });

        modelBuilder.Entity<Person>().ToTable("Cat");

        VerifyError(
            RelationalStrings.IncompatibleTableDerivedRelationship(
                "Cat", "Cat", "Person"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_linking_relationship_on_derived_type_in_TPC_views()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<Animal>()
            .UseTpcMappingStrategy()
            .Ignore(a => a.FavoritePerson)
            .ToView("Animal");

        modelBuilder.Entity<Cat>(x =>
        {
            x.ToView("Cat");
            x.HasOne(c => c.FavoritePerson).WithOne().HasForeignKey<Cat>(c => c.Id);
        });

        modelBuilder.Entity<Person>().ToView("Cat");

        VerifyError(
            RelationalStrings.IncompatibleViewDerivedRelationship(
                "Cat", "Cat", "Person"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_unmapped_foreign_keys_in_TPC()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>().UseTpcMappingStrategy()
            .Property(a => a.Id).ValueGeneratedNever();
        modelBuilder.Entity<Cat>().ToTable("Cat");
        modelBuilder.Entity<Person>()
            .HasOne<Animal>().WithOne(a => a.FavoritePerson)
            .HasForeignKey<Person>(p => p.FavoriteBreed)
            .HasPrincipalKey<Animal>(a => a.Name);

        var definition =
            RelationalResources.LogForeignKeyTpcPrincipal(new TestLogger<TestRelationalLoggingDefinitions>());
        VerifyWarning(
            definition.GenerateMessage(l => l.Log(
                definition.Level,
                definition.EventId,
                definition.MessageFormat,
                "{'FavoriteBreed'}", nameof(Person), nameof(Animal), nameof(Animal), nameof(Animal), nameof(Person),
                nameof(Animal))),
            modelBuilder);
    }

    [Fact]
    public virtual void Passes_for_valid_table_overrides()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        var property = modelBuilder.Entity<Dog>().Property(a => a.Identity).GetInfrastructure();
        modelBuilder.Entity<Dog>().ToTable("Dog");
        property.HasColumnName("DogName", StoreObjectIdentifier.Table("Dog"));

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Detects_invalid_table_overrides()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        var property = modelBuilder.Entity<Dog>().Property(a => a.Identity).GetInfrastructure();
        property.HasColumnName("DogName", StoreObjectIdentifier.Table("Dog"));

        VerifyError(
            RelationalStrings.TableOverrideMismatch("Dog.Identity", "Dog"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_column_override_on_an_inherited_property_with_TPT()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<Animal>()
            .Ignore(a => a.FavoritePerson);

        modelBuilder.Entity<Cat>().ToTable("Cat", b => b.Property(c => c.Name).HasColumnName("Name"));

        VerifyError(
            RelationalStrings.TableOverrideMismatch("Animal.Name", "Cat"),
            modelBuilder);
    }

    [Theory, InlineData(false, false), InlineData(false, true), InlineData(true, false)]
    public virtual void Detects_foreign_key_override_for_table_without_the_constraint(bool tpc, bool inKey)
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>().ToTable("Animal");
        if (inKey)
        {
            // With TPT, the key properties are also mapped to the derived tables, but the foreign key isn't
            modelBuilder.Entity<Animal>().HasKey("Id", "FavoritePersonId");
        }

        modelBuilder.Entity<Cat>().ToTable("Cat", b => b.ForeignKey(c => c.FavoritePerson).HasConstraintName("FK_Cat"));
        if (tpc)
        {
            // With TPC, the properties have a column name even for a table that isn't mapped anymore
            modelBuilder.Entity<Animal>().UseTpcMappingStrategy();
            modelBuilder.Entity<Cat>().ToTable("Cats");
        }

        VerifyError(
            RelationalStrings.TableForeignKeyOverrideMismatch("{'FavoritePersonId'}", nameof(Animal), "Cat"),
            modelBuilder);
    }

    [Fact]
    public virtual void Passes_for_colliding_foreign_key_names_on_unmapped_TPT_base_type()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Person>().Property<int>("Code");
        modelBuilder.Entity<Animal>(b =>
        {
            b.UseTptMappingStrategy().ToTable((string?)null);
            b.HasOne(a => a.FavoritePerson).WithMany().HasPrincipalKey(p => p.Id).HasForeignKey("FavoritePersonId");
            b.HasOne<Person>().WithMany().HasPrincipalKey("Code").HasForeignKey("FavoritePersonId");
        });
        modelBuilder.Entity<Cat>().ToTable("Cat");

        var model = Validate(modelBuilder);

        // The foreign keys aren't mapped to the table, so the names set by convention can't be specific to it
        Assert.Empty(model.FindEntityType(typeof(Animal))!.GetForeignKeys().SelectMany(fk => fk.GetOverrides()));
    }

    [Fact]
    public virtual void Detects_linking_foreign_key_override_for_table_that_is_not_linked()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>().ToTable("Animal");
        modelBuilder.Entity<Cat>().ToTable("Cat", b => b.ForeignKey<Animal>(a => a.Id).HasConstraintName("FK_Cat"));
        modelBuilder.Entity<Animal>().UseTpcMappingStrategy();

        VerifyError(
            RelationalStrings.TableForeignKeyOverrideMismatch("{'Id'}", nameof(Cat), "Cat"),
            modelBuilder);
    }

    [Theory, InlineData(ReferentialAction.Cascade), InlineData(ReferentialAction.SetNull), InlineData(ReferentialAction.Restrict)]
    public virtual void Detects_foreign_key_override_with_stronger_delete_action(ReferentialAction deleteAction)
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>().HasOne(a => a.FavoritePerson).WithMany().OnDelete(DeleteBehavior.ClientSetNull);
        modelBuilder.Entity<Animal>().ToTable("Animal", b => b.ForeignKey(c => c.FavoritePerson).OnDelete(deleteAction));

        if (deleteAction == ReferentialAction.Restrict)
        {
            Validate(modelBuilder);
        }
        else
        {
            VerifyError(
                RelationalStrings.ForeignKeyDeleteActionMismatch(
                    "{'FavoritePersonId'}", nameof(Animal), deleteAction, "Animal", DeleteBehavior.ClientSetNull,
                    ReferentialAction.NoAction),
                modelBuilder);
        }
    }

    [Fact]
    public virtual void Passes_for_valid_view_overrides()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        var property = modelBuilder.Entity<Dog>().Property(a => a.Identity).GetInfrastructure();
        modelBuilder.Entity<Dog>().ToView("Dog");
        property.HasColumnName("DogName", StoreObjectIdentifier.View("Dog"));

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Detects_invalid_view_overrides()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        var property = modelBuilder.Entity<Dog>().Property(a => a.Identity).GetInfrastructure();
        property.HasColumnName("DogName", StoreObjectIdentifier.View("Dog"));

        VerifyError(
            RelationalStrings.ViewOverrideMismatch("Dog.Identity", "Dog"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_invalid_sql_query_overrides()
    {
        var modelBuilder = CreateConventionModelBuilder();
        var property = modelBuilder.Entity<Animal>().Property(a => a.Name).GetInfrastructure();
        property.HasColumnName("DogName", StoreObjectIdentifier.SqlQuery("Dog"));

        VerifyError(
            RelationalStrings.SqlQueryOverrideMismatch("Animal.Name", "Dog"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_invalid_stored_procedure_overrides()
    {
        var modelBuilder = CreateConventionModelBuilder();
        var property = modelBuilder.Entity<Animal>().Property(a => a.Name).GetInfrastructure();
        property.HasColumnName("DogName", StoreObjectIdentifier.InsertStoredProcedure("Dog"));

        VerifyError(
            RelationalStrings.StoredProcedureOverrideMismatch("Animal.Name", "Dog"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_invalid_function_overrides()
    {
        var modelBuilder = CreateConventionModelBuilder();
        var property = modelBuilder.Entity<Animal>().Property(a => a.Name).GetInfrastructure();
        property.HasColumnName("DogName", StoreObjectIdentifier.DbFunction("Dog"));

        VerifyError(
            RelationalStrings.FunctionOverrideMismatch("Animal.Name", "Dog"),
            modelBuilder);
    }

    [Fact]
    public void Detects_function_with_invalid_return_type()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.HasDbFunction(TestMethods.MethodCMi);

        VerifyError(
            RelationalStrings.DbFunctionInvalidReturnType(
                "Microsoft.EntityFrameworkCore.Infrastructure.RelationalModelValidatorTest+TestMethods.MethodC()",
                typeof(TestMethods).ShortDisplayName()),
            modelBuilder);
    }

    [Fact]
    public void Detects_function_with_unmapped_return_type()
    {
        var modelBuilder = CreateConventionlessModelBuilder();

        var methodInfo
            = typeof(TestMethods)
                .GetRuntimeMethod(nameof(TestMethods.MethodA), [])!;

        modelBuilder.HasDbFunction(methodInfo);

        VerifyError(
            RelationalStrings.DbFunctionInvalidReturnEntityType(
                "Microsoft.EntityFrameworkCore.Infrastructure.RelationalModelValidatorTest+TestMethods.MethodA()",
                typeof(IQueryable<TestMethods>).ShortDisplayName(),
                typeof(TestMethods).ShortDisplayName()),
            modelBuilder);
    }

    [Fact]
    public void Detects_function_with_invalid_parameter_type()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.HasDbFunction(TestMethods.MethodDMi);

        VerifyError(
            RelationalStrings.DbFunctionInvalidParameterType(
                "methods",
                "Microsoft.EntityFrameworkCore.Infrastructure.RelationalModelValidatorTest+TestMethods.MethodD(Microsoft.EntityFrameworkCore.Infrastructure.RelationalModelValidatorTest+TestMethods)",
                typeof(TestMethods).ShortDisplayName()),
            modelBuilder);
    }

    [Fact]
    public void Passes_for_valid_entity_type_mapped_to_function()
    {
        var modelBuilder = CreateConventionModelBuilder();

        var methodInfo
            = typeof(TestMethods)
                .GetRuntimeMethod(nameof(TestMethods.MethodA), [])!;

        var function = modelBuilder.HasDbFunction(methodInfo).Metadata;

        modelBuilder.Entity<TestMethods>().HasNoKey().ToFunction(function.ModelName);

        var model = Validate(modelBuilder);

        Assert.Single(model.GetEntityTypes());
        Assert.Single(model.GetDbFunctions());
    }

    [Fact]
    public void Detects_entity_type_mapped_to_non_existent_function()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<TestMethods>().HasNoKey().ToFunction("NonExistent");

        modelBuilder.Model.RemoveDbFunction("NonExistent");

        VerifyError(
            RelationalStrings.MappedFunctionNotFound(nameof(TestMethods), "NonExistent"),
            modelBuilder);
    }

    [Fact]
    public void Detects_entity_type_mapped_to_a_scalar_function()
    {
        var modelBuilder = CreateConventionModelBuilder();

        var function = modelBuilder.HasDbFunction(TestMethods.MethodEMi).Metadata;

        modelBuilder.Entity<TestMethods>().HasNoKey().ToFunction(function.ModelName);

        VerifyError(
            RelationalStrings.InvalidMappedFunctionUnmatchedReturn(
                nameof(TestMethods),
                "Microsoft.EntityFrameworkCore.Infrastructure.RelationalModelValidatorTest+TestMethods.MethodE()",
                "int",
                nameof(TestMethods)),
            modelBuilder);
    }

    [Fact]
    public void Detects_entity_type_mapped_to_a_different_type()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<Animal>().HasNoKey().ToFunction(TestMethods.MethodAMi);
        modelBuilder.Entity<TestMethods>().HasNoKey();

        VerifyError(
            RelationalStrings.InvalidMappedFunctionUnmatchedReturn(
                nameof(Animal),
                "Microsoft.EntityFrameworkCore.Infrastructure.RelationalModelValidatorTest+TestMethods.MethodA()",
                typeof(IQueryable<TestMethods>).ShortDisplayName(),
                nameof(Animal)),
            modelBuilder);
    }

    [Fact]
    public void Detects_entity_type_mapped_to_a_function_with_parameters()
    {
        var modelBuilder = CreateConventionModelBuilder();

        ((IConventionEntityType)modelBuilder.Entity<TestMethods>().HasNoKey().Metadata)
            .Builder.ToFunction(TestMethods.MethodBMi);

        VerifyError(
            RelationalStrings.InvalidMappedFunctionWithParameters(
                nameof(TestMethods),
                "Microsoft.EntityFrameworkCore.Infrastructure.RelationalModelValidatorTest+TestMethods.MethodB(int)",
                "{'id'}"),
            modelBuilder);
    }

    [Fact]
    public void Detects_multiple_entity_types_mapped_to_the_same_function()
    {
        var modelBuilder = CreateConventionModelBuilder();

        var function = modelBuilder.HasDbFunction(TestMethods.MethodAMi).Metadata;

        modelBuilder.Entity<DerivedTestMethods>(db =>
        {
            db.HasBaseType((string?)null);
            db.OwnsOne(d => d.SomeTestMethods).ToFunction(function.ModelName);
            db.OwnsOne(d => d.OtherTestMethods).ToFunction(function.ModelName);
        });

        VerifyError(
            RelationalStrings.DbFunctionInvalidIQueryableOwnedReturnType(
                "Microsoft.EntityFrameworkCore.Infrastructure.RelationalModelValidatorTest+TestMethods.MethodA()",
                nameof(TestMethods)),
            modelBuilder);
    }

    [Fact]
    public void Detects_derived_entity_type_mapped_to_a_function()
    {
        var modelBuilder = CreateConventionModelBuilder();

        var function = modelBuilder.HasDbFunction(BaseTestMethods.MethodAMi).Metadata;

        modelBuilder.Entity<BaseTestMethods>().ToFunction(function.ModelName).HasNoKey();
        modelBuilder.Entity<TestMethods>().ToFunction(function.ModelName);

        VerifyError(
            RelationalStrings.InvalidMappedFunctionDerivedType(
                nameof(TestMethods),
                "Microsoft.EntityFrameworkCore.Infrastructure.RelationalModelValidatorTest+BaseTestMethods.MethodA()",
                nameof(BaseTestMethods)),
            modelBuilder);
    }

    [Fact]
    public void Detects_derived_entity_type_mapped_to_a_different_function()
    {
        var modelBuilder = CreateConventionModelBuilder();

        var function = modelBuilder.HasDbFunction(BaseTestMethods.MethodAMi).Metadata;
        var function2 = modelBuilder.HasDbFunction(TestMethods.MethodAMi).Metadata;

        modelBuilder.Entity<BaseTestMethods>().ToFunction(function.ModelName).HasNoKey();
        modelBuilder.Entity<TestMethods>().ToFunction(function2.ModelName);

        VerifyError(
            RelationalStrings.TphDbFunctionMismatch(
                nameof(TestMethods),
                "Microsoft.EntityFrameworkCore.Infrastructure.RelationalModelValidatorTest+TestMethods.MethodA()",
                nameof(BaseTestMethods),
                "Microsoft.EntityFrameworkCore.Infrastructure.RelationalModelValidatorTest+BaseTestMethods.MethodA()"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_multiple_entity_types_mapped_to_the_same_stored_procedure()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<DerivedTestMethods>(db =>
        {
            db.HasBaseType((string?)null);
            db.OwnsOne(d => d.SomeTestMethods).DeleteUsingStoredProcedure(
                "Delete",
                s => s.HasOriginalValueParameter("DerivedTestMethodsId"));
            db.OwnsOne(d => d.OtherTestMethods).DeleteUsingStoredProcedure(
                "Delete",
                s => s.HasOriginalValueParameter("DerivedTestMethodsId"));
        });

        VerifyError(
            RelationalStrings.StoredProcedureTableSharing(
                "DerivedTestMethods.OtherTestMethods#TestMethods",
                "DerivedTestMethods.SomeTestMethods#TestMethods",
                "Delete"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_keyless_entity_type_mapped_to_a_stored_procedure()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>()
            .Ignore(a => a.FavoritePerson)
            .HasNoKey()
            .InsertUsingStoredProcedure(s => s
                .HasParameter(c => c.Id)
                .HasParameter(c => c.Name));

        VerifyError(
            RelationalStrings.StoredProcedureKeyless(nameof(Animal), "Animal_Insert"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_tableless_entity_type_mapped_to_some_stored_procedures()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>()
            .Ignore(a => a.FavoritePerson)
            .ToTable((string?)null)
            .InsertUsingStoredProcedure(s => s.HasParameter(c => c.Id).HasParameter(c => c.Name))
            .UpdateUsingStoredProcedure(s => s.HasOriginalValueParameter(c => c.Id).HasParameter(c => c.Name))
            .Property(a => a.Id).ValueGeneratedNever();

        VerifyError(
            RelationalStrings.StoredProcedureUnmapped(nameof(Animal)),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_derived_entity_type_mapped_to_a_stored_procedure_in_TPH()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>().HasDiscriminator<int>("Discriminator");
        modelBuilder.Entity<Cat>().UpdateUsingStoredProcedure("Update", s => s.HasParameter(c => c.Breed));

        VerifyError(
            RelationalStrings.TphStoredProcedureMismatch(nameof(Cat), "Update", nameof(Animal), ""),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_derived_entity_type_mapped_to_a_different_stored_procedure_in_TPH()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>().UpdateUsingStoredProcedure("Update", s => s.HasParameter(c => c.Id))
            .HasDiscriminator<string>("Discriminator");
        modelBuilder.Entity<Cat>().UpdateUsingStoredProcedure("Update2", s => s.HasParameter(c => c.Breed));

        VerifyError(
            RelationalStrings.TphStoredProcedureMismatch(nameof(Cat), "Update2", nameof(Animal), "Update"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_derived_entity_type_mapped_to_a_different_stored_procedure_instance_in_TPH()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>().UpdateUsingStoredProcedure("Update", s => s.HasParameter(c => c.Id));
        modelBuilder.Entity<Cat>().UpdateUsingStoredProcedure("Update", s => s.HasParameter(c => c.Breed));

        VerifyError(
            RelationalStrings.StoredProcedureTphDuplicate(nameof(Cat), nameof(Animal), "Update"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_missing_generated_stored_procedure_parameters_in_TPH()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>()
            .UpdateUsingStoredProcedure(
                "Update", s => s
                    .HasOriginalValueParameter(a => a.Id, p => p.HasName("MyId"))
                    .HasParameter(a => a.Name)
                    .HasParameter((Cat c) => c.Breed)
                    .HasResultColumn(a => a.Name))
            .Property(a => a.Name).ValueGeneratedOnUpdate().Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Save);
        modelBuilder.Entity<Cat>();

        VerifyError(
            RelationalStrings.StoredProcedurePropertiesNotMapped(nameof(Animal), "Update", "{'FavoritePersonId', 'Identity'}"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_unmatched_stored_procedure_parameters_in_TPH()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>()
            .UpdateUsingStoredProcedure("Update", s => s.HasParameter("Missing"))
            .Property(a => a.Name).ValueGeneratedOnUpdate();

        VerifyError(
            RelationalStrings.StoredProcedureParameterNotFound("Missing", nameof(Animal), "Update"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_non_key_delete_stored_procedure_params_in_TPH()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>()
            .DeleteUsingStoredProcedure(s => s
                .HasOriginalValueParameter(a => a.Id)
                .HasOriginalValueParameter(a => a.Name))
            .Property(a => a.Name).ValueGeneratedOnUpdate();

        VerifyError(
            RelationalStrings.StoredProcedureDeleteNonKeyProperty(nameof(Animal), nameof(Animal.Name), "Animal_Delete"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_unmatched_stored_procedure_result_columns_in_TPH()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>()
            .UpdateUsingStoredProcedure("Update", "dbo", s => s.HasResultColumn("Missing"));

        VerifyError(
            RelationalStrings.StoredProcedureResultColumnNotFound("Missing", nameof(Animal), "dbo.Update"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_parameter()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>()
            .InsertUsingStoredProcedure(s => s
                .HasParameter(a => a.Id, p => p.IsOutput())
                .HasRowsAffectedParameter(c => c.HasName("Id"))
                .HasParameter("FavoritePersonId"));

        VerifyError(
            RelationalStrings.StoredProcedureDuplicateParameterName("Id", "Animal_Insert"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_result_column()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>()
            .InsertUsingStoredProcedure(s => s
                .HasResultColumn(a => a.Id, c => c.HasName("Id"))
                .HasRowsAffectedResultColumn(c => c.HasName("Id"))
                .HasParameter("FavoritePersonId"));

        VerifyError(
            RelationalStrings.StoredProcedureDuplicateResultColumnName("Id", "Animal_Insert"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_non_generated_insert_stored_procedure_result_columns_in_TPH()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>()
            .InsertUsingStoredProcedure(s => s.HasResultColumn(a => a.Name));
        modelBuilder.Entity<Cat>();

        VerifyError(
            RelationalStrings.StoredProcedureResultColumnNotGenerated(nameof(Animal), nameof(Animal.Name), "Animal_Insert"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_non_generated_update_stored_procedure_result_columns_in_TPT()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>()
            .Ignore(a => a.FavoritePerson)
            .UpdateUsingStoredProcedure(s => s
                .HasOriginalValueParameter(a => a.Id)
                .HasParameter(a => a.Name))
            .UseTptMappingStrategy();
        modelBuilder.Entity<Cat>()
            .UpdateUsingStoredProcedure("Update", s => s.HasResultColumn(c => c.Breed));

        VerifyError(
            RelationalStrings.StoredProcedureResultColumnNotGenerated(nameof(Cat), nameof(Cat.Breed), "Update"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_non_generated_insert_stored_procedure_output_parameter_in_TPC()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>()
            .InsertUsingStoredProcedure(s => s.HasParameter(a => a.Name, p => p.IsOutput()))
            .UseTpcMappingStrategy();
        modelBuilder.Entity<Cat>();

        VerifyError(
            RelationalStrings.StoredProcedureOutputParameterNotGenerated(nameof(Animal), nameof(Animal.Name), "Animal_Insert"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_non_generated_update_stored_procedure_input_output_parameter()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>()
            .Ignore(a => a.FavoritePerson)
            .UpdateUsingStoredProcedure(s => s
                .HasOriginalValueParameter(a => a.Id)
                .HasParameter(a => a.Name, p => p.IsInputOutput()));

        VerifyError(
            RelationalStrings.StoredProcedureOutputParameterNotGenerated(nameof(Animal), nameof(Animal.Name), "Animal_Update"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_delete_stored_procedure_result_columns_in_TPH()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>()
            .DeleteUsingStoredProcedure("Delete", s => s.HasResultColumn(a => a.Name))
            .Property(a => a.Name).ValueGeneratedOnUpdate();

        VerifyError(
            RelationalStrings.StoredProcedureResultColumnDelete(nameof(Animal), nameof(Animal.Name), "Delete"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_generated_properties_mapped_to_result_and_parameter()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>()
            .UpdateUsingStoredProcedure(s => s
                .HasOriginalValueParameter(a => a.Id)
                .HasParameter(a => a.Name, p => p.IsInputOutput())
                .HasResultColumn(a => a.Name))
            .Property(a => a.Name).ValueGeneratedOnUpdate().Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Save);

        VerifyError(
            RelationalStrings.StoredProcedureResultColumnParameterConflict(nameof(Animal), nameof(Animal.Name), "Animal_Update"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_generated_properties_mapped_to_original_and_current_parameter()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>()
            .UpdateUsingStoredProcedure(s => s
                .HasOriginalValueParameter(a => a.Id)
                .HasParameter(a => a.Name, p => p.IsOutput())
                .HasOriginalValueParameter(a => a.Name, p => p.IsInputOutput().HasName("OriginalName")))
            .Property(a => a.Name).ValueGeneratedOnUpdate();

        VerifyError(
            RelationalStrings.StoredProcedureOutputParameterConflict(nameof(Animal), nameof(Animal.Name), "Animal_Update"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_original_value_parameter_on_insert_stored_procedure()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>()
            .InsertUsingStoredProcedure(s => s
                .HasParameter(a => a.Id)
                .HasOriginalValueParameter(a => a.Name));

        VerifyError(
            RelationalStrings.StoredProcedureOriginalValueParameterOnInsert(nameof(Animal.Name) + "_Original", "Animal_Insert"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_current_value_parameter_on_delete_stored_procedure()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>()
            .DeleteUsingStoredProcedure(s => s.HasParameter(a => a.Id));

        VerifyError(
            RelationalStrings.StoredProcedureCurrentValueParameterOnDelete(nameof(Animal.Id), "Animal_Delete"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_unmapped_concurrency_token()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>()
            .UpdateUsingStoredProcedure(s => s
                .HasOriginalValueParameter(a => a.Id)
                .HasParameter("FavoritePersonId")
                .HasParameter(a => a.Name, p => p.IsOutput())
                .HasRowsAffectedReturnValue())
            .Property(a => a.Name).IsRowVersion();

        VerifyWarning(
            RelationalResources.LogStoredProcedureConcurrencyTokenNotMapped(new TestLogger<TestRelationalLoggingDefinitions>())
                .GenerateMessage(nameof(Animal), "Animal_Update", nameof(Animal.Name)), modelBuilder);
    }

    [Fact]
    public virtual void Detects_rows_affected_with_result_columns()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>()
            .UpdateUsingStoredProcedure(s => s
                .HasOriginalValueParameter(a => a.Id)
                .HasParameter("FavoritePersonId")
                .HasResultColumn(a => a.Name)
                .HasRowsAffectedReturnValue())
            .Property(a => a.Name).ValueGeneratedOnUpdate();

        VerifyError(
            RelationalStrings.StoredProcedureRowsAffectedWithResultColumns(nameof(Animal), "Animal_Update"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_rows_affected_on_insert_stored_procedure()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>()
            .InsertUsingStoredProcedure(s => s
                .HasParameter(a => a.Id, pb => pb.IsOutput())
                .HasParameter("FavoritePersonId")
                .HasParameter(a => a.Name)
                .HasRowsAffectedReturnValue());

        VerifyError(
            RelationalStrings.StoredProcedureRowsAffectedForInsert("Animal_Insert"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_stored_procedure_input_parameter_for_insert_non_save_property()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>()
            .InsertUsingStoredProcedure(
                "Insert",
                s => s
                    .HasParameter(a => a.Id, pb => pb.IsOutput())
                    .HasParameter("FavoritePersonId")
                    .HasParameter(a => a.Name))
            .Property(b => b.Name).Metadata.SetBeforeSaveBehavior(PropertySaveBehavior.Ignore);

        VerifyError(
            RelationalStrings.StoredProcedureInputParameterForInsertNonSaveProperty(
                nameof(Animal.Name), "Insert", nameof(Animal.Name), nameof(Animal), nameof(PropertySaveBehavior.Ignore)),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_stored_procedure_input_parameter_for_update_non_save_property()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>()
            .UpdateUsingStoredProcedure(
                "Update",
                s => s
                    .HasOriginalValueParameter(a => a.Id)
                    .HasParameter("FavoritePersonId")
                    .HasParameter(a => a.Name))
            .Property(b => b.Name).Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Ignore);

        VerifyError(
            RelationalStrings.StoredProcedureInputParameterForUpdateNonSaveProperty(
                nameof(Animal.Name), "Update", nameof(Animal.Name), nameof(Animal), nameof(PropertySaveBehavior.Ignore)),
            modelBuilder);
    }

    [Fact]
    public virtual void Passes_for_stored_procedure_without_parameter_for_insert_non_save_property()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>()
            .InsertUsingStoredProcedure(
                "Insert",
                s => s
                    .HasParameter(a => a.Id, pb => pb.IsOutput())
                    .HasParameter("FavoritePersonId"))
            .Property(b => b.Name).Metadata.SetBeforeSaveBehavior(PropertySaveBehavior.Ignore);

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Passes_for_stored_procedure_without_parameter_for_update_non_save_property()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>()
            .UpdateUsingStoredProcedure(
                "Update",
                s => s
                    .HasOriginalValueParameter(a => a.Id)
                    .HasParameter("FavoritePersonId"))
            .Property(b => b.Name).Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Ignore);

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Passes_on_valid_UsingDeleteStoredProcedure_in_TPT()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>()
            .UseTptMappingStrategy()
            .DeleteUsingStoredProcedure("Delete", s => s.HasOriginalValueParameter(a => a.Id))
            .Property(a => a.Name).ValueGeneratedOnUpdate();
        modelBuilder.Entity<Cat>()
            .DeleteUsingStoredProcedure(s => s.HasOriginalValueParameter(a => a.Id));

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Passes_on_derived_entity_type_mapped_to_a_stored_procedure_in_TPT()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>().UseTptMappingStrategy();
        modelBuilder.Entity<Cat>().UpdateUsingStoredProcedure(
            "Update", s => s
                .HasOriginalValueParameter(c => c.Id)
                .HasParameter(c => c.Breed)
                .HasParameter(c => c.Identity));

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Passes_on_derived_entity_type_not_mapped_to_a_stored_procedure_in_TPT()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>()
            .UseTptMappingStrategy()
            .UpdateUsingStoredProcedure(
                "Update", s => s
                    .HasOriginalValueParameter(a => a.Id, p => p.HasName("MyId"))
                    .HasParameter(a => a.Name)
                    .HasParameter("FavoritePersonId")
                    .HasResultColumn(a => a.Name))
            .Property(a => a.Name).ValueGeneratedOnUpdate().Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Save);
        modelBuilder.Entity<Cat>();

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Detects_missing_generated_stored_procedure_parameters_in_TPT()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>()
            .UseTptMappingStrategy()
            .UpdateUsingStoredProcedure(
                "Update", s => s
                    .HasOriginalValueParameter(a => a.Id, p => p.HasName("MyId"))
                    .HasParameter(a => a.Name)
                    .HasParameter("FavoritePersonId")
                    .HasResultColumn(a => a.Name))
            .Property(a => a.Name).ValueGeneratedOnUpdate().Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Save);
        modelBuilder.Entity<Cat>()
            .UpdateUsingStoredProcedure(s => s.HasParameter(c => c.Breed));

        VerifyError(
            RelationalStrings.StoredProcedurePropertiesNotMapped(nameof(Cat), "Cat_Update", "{'Identity', 'Id'}"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_missing_stored_procedure_parameters_for_abstract_properties_in_TPT()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<Abstract>().UseTptMappingStrategy();
        modelBuilder.Entity<Generic<string>>()
            .UpdateUsingStoredProcedure(
                "Update", s => s
                    .HasOriginalValueParameter(a => a.Id));

        VerifyError(
            RelationalStrings.StoredProcedurePropertiesNotMapped("Generic<string>", "Update", "{'P0', 'P1', 'P2', 'P3'}"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_unmatched_stored_procedure_parameters_in_TPT()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>()
            .UseTptMappingStrategy()
            .UpdateUsingStoredProcedure("Update", s => s.HasOriginalValueParameter((Cat c) => c.Breed));
        modelBuilder.Entity<Cat>();

        VerifyError(
            RelationalStrings.StoredProcedureParameterNotFound(nameof(Cat.Breed), nameof(Animal), "Update"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_unmatched_stored_procedure_result_columns_in_TPT()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>()
            .UpdateUsingStoredProcedure("Update", "dbo", s => s.HasResultColumn((Cat c) => c.Breed))
            .UseTptMappingStrategy();
        modelBuilder.Entity<Cat>();

        VerifyError(
            RelationalStrings.StoredProcedureResultColumnNotFound(nameof(Cat.Breed), nameof(Animal), "dbo.Update"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_InsertUsingStoredProcedure_without_a_name()
    {
        var modelBuilder = CreateConventionModelBuilder();
        var entityType = (IConventionEntityType)modelBuilder.Entity<Abstract>().UseTpcMappingStrategy().Metadata;
        modelBuilder.Entity<Generic<string>>();
        entityType.SetInsertStoredProcedure();

        VerifyError(
            RelationalStrings.StoredProcedureNoName(nameof(Abstract), "InsertStoredProcedure"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_missing_generated_stored_procedure_parameters()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>()
            .UpdateUsingStoredProcedure(
                "Update", s => s
                    .HasOriginalValueParameter(a => a.Id, p => p.HasName("MyId"))
                    .HasParameter(a => a.Name)
                    .HasParameter("FavoritePersonId")
                    .HasParameter(a => a.Name))
            .Property(a => a.Name).ValueGeneratedOnUpdate().Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Save);

        VerifyError(
            RelationalStrings.StoredProcedureGeneratedPropertiesNotMapped(
                nameof(Animal),
                "Update", "{'Name'}"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_missing_generated_stored_procedure_parameters_in_TPC()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>()
            .UseTpcMappingStrategy()
            .UpdateUsingStoredProcedure(
                "Update", s => s
                    .HasOriginalValueParameter(a => a.Id, p => p.HasName("MyId"))
                    .HasParameter(a => a.Name)
                    .HasParameter("FavoritePersonId")
                    .HasResultColumn(a => a.Name))
            .Property(a => a.Name).ValueGeneratedOnUpdate().Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Save);
        modelBuilder.Entity<Cat>()
            .UpdateUsingStoredProcedure(s => s
                .HasResultColumn(a => a.Name)
                .HasParameter(c => c.Breed)
                .HasParameter(a => a.Name));

        VerifyError(
            RelationalStrings.StoredProcedurePropertiesNotMapped(nameof(Cat), "Cat_Update", "{'Identity', 'Id', 'FavoritePersonId'}"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_unmatched_stored_procedure_parameters_in_TPC()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>()
            .UseTpcMappingStrategy()
            .UpdateUsingStoredProcedure("Update", s => s.HasParameter((Cat c) => c.Breed));
        modelBuilder.Entity<Cat>();

        VerifyError(
            RelationalStrings.StoredProcedureParameterNotFound(nameof(Cat.Breed), nameof(Animal), "Update"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_unmatched_stored_procedure_result_columns_in_TPC()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>()
            .UpdateUsingStoredProcedure("Update", "dbo", s => s.HasResultColumn((Cat c) => c.Breed))
            .UseTpcMappingStrategy();
        modelBuilder.Entity<Cat>();

        VerifyError(
            RelationalStrings.StoredProcedureResultColumnNotFound(nameof(Cat.Breed), nameof(Animal), "dbo.Update"),
            modelBuilder);
    }

    [Fact]
    public void Passes_for_unnamed_index_with_all_properties_not_mapped_to_any_table()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<Animal>().ToTable((string?)null);
        modelBuilder.Entity<Animal>().HasIndex(nameof(Animal.Id), nameof(Animal.Name));

        var definition = RelationalResources
            .LogUnnamedIndexAllPropertiesNotMappedToAnyTable(
                new TestLogger<TestRelationalLoggingDefinitions>());
        VerifyWarning(
            definition.GenerateMessage(
                nameof(Animal),
                "{'Id', 'Name'}"),
            modelBuilder);
    }

    [Fact]
    public void Passes_for_named_index_with_all_properties_not_mapped_to_any_table()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<Animal>().ToTable((string?)null);
        modelBuilder.Entity<Animal>()
            .HasIndex(
                [nameof(Animal.Id), nameof(Animal.Name)],
                "IX_AllPropertiesNotMapped");

        var definition = RelationalResources
            .LogNamedIndexAllPropertiesNotMappedToAnyTable(
                new TestLogger<TestRelationalLoggingDefinitions>());
        VerifyWarning(
            definition.GenerateMessage(
                "IX_AllPropertiesNotMapped",
                nameof(Animal),
                "{'Id', 'Name'}"),
            modelBuilder);
    }

    [Fact]
    public void Passes_for_mix_of_index_properties_declared_and_inherited_TPT()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<Animal>().ToTable((string?)null);
        modelBuilder.Entity<Cat>().ToTable("Cats")
            .HasIndex(
                [nameof(Cat.Identity), nameof(Animal.Name)],
                "IX_MixOfMappedAndUnmappedProperties");

        Validate(modelBuilder);
    }

    [Fact]
    public void Detects_mix_of_index_property_mapped_and_not_mapped_to_any_table_mapped_first()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>().ToTable((string?)null)
            .HasIndex(nameof(Animal.Name), nameof(Cat.Identity));

        var definition = RelationalResources
            .LogUnnamedIndexPropertiesBothMappedAndNotMappedToTable(
                new TestLogger<TestRelationalLoggingDefinitions>());
        VerifyWarning(
            definition.GenerateMessage(
                nameof(Cat),
                "{'Name', 'Identity'}",
                "Identity"),
            modelBuilder,
            LogLevel.Error);
    }

    [Fact]
    public void Detects_mix_of_index_property_mapped_and_not_mapped_to_any_table_unmapped_first()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>().ToTable((string?)null)
            .HasIndex(
                [nameof(Cat.Identity), nameof(Animal.Name)],
                "IX_MixOfMappedAndUnmappedProperties");

        var definition = RelationalResources
            .LogNamedIndexPropertiesBothMappedAndNotMappedToTable(
                new TestLogger<TestRelationalLoggingDefinitions>());
        VerifyWarning(
            definition.GenerateMessage(
                "IX_MixOfMappedAndUnmappedProperties",
                nameof(Cat),
                "{'Identity', 'Name'}",
                "Identity"),
            modelBuilder,
            LogLevel.Error);
    }

    [Fact]
    public void Passes_for_index_properties_mapped_to_same_table_in_TPT_hierarchy()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<Animal>().ToTable("Animals");
        modelBuilder.Entity<Cat>().ToTable("Cats")
            .HasIndex(nameof(Animal.Id), nameof(Cat.Identity));

        Validate(modelBuilder);

        Assert.DoesNotContain(
            LoggerFactory.Log,
            l => l.Level is not LogLevel.Trace and not LogLevel.Debug);
    }

    [Fact]
    public void Detects_unnamed_index_properties_mapped_to_different_tables_in_TPT_hierarchy()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<Animal>().ToTable("Animals");
        modelBuilder.Entity<Cat>().ToTable("Cats");
        modelBuilder.Entity<Cat>().HasIndex(nameof(Animal.Name), nameof(Cat.Identity));

        var definition = RelationalResources
            .LogUnnamedIndexPropertiesMappedToNonOverlappingTables(
                new TestLogger<TestRelationalLoggingDefinitions>());
        VerifyWarning(
            definition.GenerateMessage(
                nameof(Cat),
                "{'Name', 'Identity'}",
                nameof(Animal.Name),
                "{'Animals'}",
                nameof(Cat.Identity),
                "{'Cats'}"),
            modelBuilder,
            LogLevel.Error);
    }

    [Fact]
    public void Detects_named_index_properties_mapped_to_different_tables_in_TPT_hierarchy()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<Animal>().ToTable("Animals");
        modelBuilder.Entity<Cat>().ToTable("Cats");
        modelBuilder.Entity<Cat>()
            .HasIndex(
                [nameof(Animal.Name), nameof(Cat.Identity)],
                "IX_MappedToDifferentTables");

        var definition = RelationalResources
            .LogNamedIndexPropertiesMappedToNonOverlappingTables(
                new TestLogger<TestRelationalLoggingDefinitions>());
        VerifyWarning(
            definition.GenerateMessage(l => l.Log(
                definition.Level,
                definition.EventId,
                definition.MessageFormat,
                "IX_MappedToDifferentTables",
                nameof(Cat),
                "{'Name', 'Identity'}",
                nameof(Animal.Name),
                "{'Animals'}",
                nameof(Cat.Identity),
                "{'Cats'}")),
            modelBuilder,
            LogLevel.Error);
    }

    [Fact]
    public virtual void Non_TPH_as_a_result_of_DbFunction_throws()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<A>().ToTable("A").HasNoDiscriminator();
        modelBuilder.Entity<C>().ToTable("C");

        modelBuilder.HasDbFunction(TestMethods.MethodFMi);

        VerifyError(
            RelationalStrings.TableValuedFunctionNonTph(
                TestMethods.MethodFMi.DeclaringType!.FullName + "." + TestMethods.MethodFMi.Name + "()", "C"), modelBuilder);
    }

    [Fact]
    public virtual void Passes_for_relational_override_without_inheritance()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Person>(e =>
        {
            e.ToTable("foo");
            e.Property(p => p.Name).Metadata.SetColumnName("bar", StoreObjectIdentifier.Table("foo"));
        });

        Validate(modelBuilder);

        Assert.DoesNotContain(LoggerFactory.Log, l => l.Level == LogLevel.Warning);
    }

    [Fact]
    public virtual void Detects_duplicate_column_orders()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>(x =>
        {
            x.Property(a => a.Id).HasColumnOrder(0);
            x.Property(a => a.Name).HasColumnOrder(0);
        });

        var definition = RelationalResources.LogDuplicateColumnOrders(new TestLogger<TestRelationalLoggingDefinitions>());
        VerifyWarning(definition.GenerateMessage("Animal", "'Id', 'Name'"), modelBuilder, LogLevel.Error);
    }

    [Fact]
    public virtual void Throws_when_non_tph_entity_type_short_names_are_not_unique()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<TpcBase>().UseTpcMappingStrategy();
        modelBuilder.Entity<Outer.TpcDerived>().ToTable("TpcDerived1");
        modelBuilder.Entity<Outer2.TpcDerived>().ToTable("TpcDerived2");

        VerifyError(
            RelationalStrings.EntityShortNameNotUnique(
                "Microsoft.EntityFrameworkCore.Infrastructure.RelationalModelValidatorTest+Outer2+TpcDerived",
                "TpcDerived",
                "Microsoft.EntityFrameworkCore.Infrastructure.RelationalModelValidatorTest+Outer+TpcDerived"),
            modelBuilder);
    }

    [Fact]
    public virtual void Throws_when_non_tph_entity_type_discriminator_set_to_non_string()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<TpcBase>().UseTpcMappingStrategy();
        modelBuilder.Entity<Outer.TpcDerived>().ToTable("TpcDerived1");
        modelBuilder.Entity<Outer2.TpcDerived>().ToTable("TpcDerived2");
        modelBuilder.Entity<TpcBase>().Metadata.SetDiscriminatorProperty(null);
        modelBuilder.Entity<Outer2.TpcDerived>().Metadata.SetDiscriminatorValue(1);

        VerifyError(RelationalStrings.NonTphDiscriminatorValueNotString(1, "TpcDerived"), modelBuilder);
    }

    [Fact]
    public virtual void Store_generated_in_composite_key()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<CarbonComposite>(b =>
        {
            b.HasKey(e => new { e.Id1, e.Id2 });
            b.Property(e => e.Id2).ValueGeneratedOnAdd();
        });

        Validate(modelBuilder);

        var entityType = modelBuilder.Model.FindEntityType(typeof(CarbonComposite))!;
        var keyProperties = entityType.FindPrimaryKey()!.Properties;
        Assert.Equal(2, keyProperties.Count);
        Assert.Equal(nameof(CarbonComposite.Id1), keyProperties[0].Name);
        Assert.Equal(nameof(CarbonComposite.Id2), keyProperties[1].Name);
        Assert.Equal(ValueGenerated.Never, keyProperties[0].ValueGenerated);
        Assert.Equal(ValueGenerated.OnAdd, keyProperties[1].ValueGenerated);
    }

    [Fact]
    public void Detects_trigger_on_TPH_non_root()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>().ToTable(tb => tb.HasTrigger("SomeTrigger"));

        VerifyWarning(
            RelationalResources.LogTriggerOnNonRootTphEntity(new TestLogger<TestRelationalLoggingDefinitions>())
                .GenerateMessage("Cat", "Animal"), modelBuilder);
    }

    private class TpcBase
    {
        public int Id { get; set; }
    }

    private class Outer
    {
        public class TpcDerived : TpcBase
        {
            public string Value { get; set; } = null!;
        }
    }

    private class Outer2
    {
        public class TpcDerived : TpcBase
        {
            public string Value { get; set; } = null!;
        }
    }

    private class TwoOwnedOwner
    {
        public int Id { get; set; }
        public OwnedEntity? First { get; set; }
        public OwnedEntity? Second { get; set; }
    }

    private class ThreeOwnedOwner
    {
        public int Id { get; set; }
        public OwnedEntity? First { get; set; }
        public OwnedEntity? Second { get; set; }
        public OwnedEntity? Third { get; set; }
    }

    protected override void SetBaseType(IMutableEntityType entityType, IMutableEntityType baseEntityType)
    {
        base.SetBaseType(entityType, baseEntityType);

        baseEntityType.SetDiscriminatorProperty(baseEntityType.AddProperty("Discriminator", typeof(string)));
        baseEntityType.SetDiscriminatorValue(baseEntityType.Name);
        entityType.SetDiscriminatorValue(entityType.Name);
    }

    public class TestDecimalToLongConverter() : ValueConverter<decimal, long>(convertToProviderExpression, convertFromProviderExpression)
    {
        private static readonly Expression<Func<decimal, long>> convertToProviderExpression = d => (long)(d * 100);
        private static readonly Expression<Func<long, decimal>> convertFromProviderExpression = l => l / 100m;
    }

    public class TestDecimalToDecimalConverter()
        : ValueConverter<decimal, decimal>(convertToProviderExpression, convertFromProviderExpression)
    {
        private static readonly Expression<Func<decimal, decimal>> convertToProviderExpression = d => d * 100m;
        private static readonly Expression<Func<decimal, decimal>> convertFromProviderExpression = l => l / 100m;
    }

    private class BaseTestMethods
    {
        public static readonly MethodInfo MethodAMi = typeof(BaseTestMethods).GetTypeInfo().GetDeclaredMethod(nameof(MethodA))!;

        public static IQueryable<BaseTestMethods> MethodA()
            => throw new NotImplementedException();
    }

    private class DerivedTestMethods : TestMethods
    {
        public int Id { get; set; }
        public TestMethods SomeTestMethods { get; set; } = null!;
        public TestMethods OtherTestMethods { get; set; } = null!;
    }

    private class TestMethods : BaseTestMethods
    {
        public static new readonly MethodInfo MethodAMi = typeof(TestMethods).GetTypeInfo().GetDeclaredMethod(nameof(MethodA))!;
        public static readonly MethodInfo MethodBMi = typeof(TestMethods).GetTypeInfo().GetDeclaredMethod(nameof(MethodB))!;
        public static readonly MethodInfo MethodCMi = typeof(TestMethods).GetTypeInfo().GetDeclaredMethod(nameof(MethodC))!;
        public static readonly MethodInfo MethodDMi = typeof(TestMethods).GetTypeInfo().GetDeclaredMethod(nameof(MethodD))!;
        public static readonly MethodInfo MethodEMi = typeof(TestMethods).GetTypeInfo().GetDeclaredMethod(nameof(MethodE))!;
        public static readonly MethodInfo MethodFMi = typeof(TestMethods).GetTypeInfo().GetDeclaredMethod(nameof(MethodF))!;

        public static new IQueryable<TestMethods> MethodA()
            => throw new NotImplementedException();

        public static IQueryable<TestMethods> MethodB(int id)
            => throw new NotImplementedException();

        public static TestMethods MethodC()
            => throw new NotImplementedException();

        public static int MethodD(TestMethods methods)
            => throw new NotImplementedException();

        public static int MethodE()
            => throw new NotImplementedException();

        public static IQueryable<C> MethodF()
            => throw new NotImplementedException();
    }

    [Fact]
    public virtual void Detects_json_mapped_property_not_auto_loaded()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<AutoLoadJsonPrincipal>(eb => eb.OwnsOne(
            e => e.Owned, ob => ob.Property(e => e.Details)));

        var model = modelBuilder.Model;
        var ownedType = model.FindEntityType(typeof(AutoLoadJsonOwned))!;
        ownedType.SetContainerColumnName("Owned");
        var property = ownedType.FindProperty(nameof(AutoLoadJsonOwned.Details))!;
        property.IsAutoLoaded = false;

        VerifyError(
            RelationalStrings.AutoLoadedJsonProperty(nameof(AutoLoadJsonOwned.Details), ownedType.DisplayName()),
            modelBuilder);
    }

    protected class AutoLoadJsonPrincipal
    {
        public int Id { get; set; }
        public AutoLoadJsonOwned Owned { get; set; } = null!;
    }

    protected class AutoLoadJsonOwned
    {
        public string Details { get; set; } = null!;
    }

    protected virtual TestHelpers.TestModelBuilder CreateModelBuilderWithoutConvention<T>(bool sensitiveDataLoggingEnabled = false)
        => TestHelpers.CreateConventionBuilder(
            CreateModelLogger(sensitiveDataLoggingEnabled), CreateValidationLogger(sensitiveDataLoggingEnabled),
            modelConfigurationBuilder => ConventionSet.Remove(
                modelConfigurationBuilder.ConventionSet.ModelFinalizingConventions,
                typeof(T)));

    protected override TestHelpers TestHelpers
        => FakeRelationalTestHelpers.Instance;
}
