// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Infrastructure.Internal;

// ReSharper disable InconsistentNaming
namespace Microsoft.EntityFrameworkCore.Metadata.Conventions;

public class SharedTableConventionTest
{
    [Theory]
    [InlineData(128)]
    [InlineData(20)]
    [InlineData(12)]
    public virtual void Complex_property_columns_are_uniquified_including_nested_properties(int maxLength)
    {
        var (modelBuilder, context) = GetModelBuilder(keysUniqueAcrossSchemas: false);
        using (context)
        {
            modelBuilder.Model.SetMaxIdentifierLength(maxLength);
            var entity = modelBuilder.Entity<ColumnEntity>().ToTable("Columns");
            entity.HasKey(e => e.Id);
            var scalar = entity.Property(e => e.Details_Value).Metadata;
            var nestedScalar = entity.Property(e => e.Details_Nested_Value).Metadata;
            var complex = entity.ComplexProperty(e => e.Details).IsRequired();
            var property = complex.Property(e => e.Value).Metadata;
            var nestedProperty = complex.ComplexProperty(e => e.Nested).IsRequired().Property(e => e.Value).Metadata;

            modelBuilder.Model.FinalizeModel();

            var table = StoreObjectIdentifier.Table("Columns");
            var columnNames = new[] { scalar, nestedScalar, property, nestedProperty }
                .Select(p => p.GetColumnName(table)).ToList();
            Assert.All(columnNames, n =>
            {
                Assert.NotNull(n);
                Assert.InRange(n.Length, 1, maxLength);
            });
            Assert.Equal(4, columnNames.Distinct().Count());
            Assert.Equal(scalar.GetDefaultColumnName(table), columnNames[0]);
            Assert.Equal(nestedScalar.GetDefaultColumnName(table), columnNames[1]);
        }
    }

    [Fact]
    public virtual void Json_complex_properties_do_not_uniquify_scalar_columns()
    {
        var (modelBuilder, context) = GetModelBuilder(keysUniqueAcrossSchemas: false);
        using (context)
        {
            var entity = modelBuilder.Entity<ColumnEntity>().ToTable("Columns");
            entity.HasKey(e => e.Id);
            var scalar = entity.Property(e => e.Details_Value).Metadata;
            var complex = entity.ComplexProperty(e => e.Details).IsRequired().ToJson();
            var property = complex.Property(e => e.Value).Metadata;
            var nestedProperty = complex.ComplexProperty(e => e.Nested).IsRequired().Property(e => e.Value).Metadata;

            modelBuilder.Model.FinalizeModel();

            var table = StoreObjectIdentifier.Table("Columns");
            Assert.Equal(nameof(ColumnEntity.Details_Value), scalar.GetColumnName(table));
            Assert.Null(property.GetColumnName(table));
            Assert.Null(nestedProperty.GetColumnName(table));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public virtual void Default_json_columns_are_uniquified_against_scalar_columns(bool owned)
    {
        var (modelBuilder, context) = GetModelBuilder(keysUniqueAcrossSchemas: false);
        using (context)
        {
            var entity = modelBuilder.Entity<JsonColumnEntity>().ToTable("Columns");
            entity.HasKey(e => e.Id);
            var scalar = entity.Property(e => e.Details_Value).HasColumnName("Payload").Metadata;
            IMutableTypeBase jsonType;
            if (owned)
            {
                var builder = entity.OwnsOne<ColumnLeaf>("Payload");
                builder.Property<int>("OwnerId");
                builder.HasKey("OwnerId");
                builder.ToTable("Columns");
                jsonType = builder.ToJson().OwnedEntityType;
            }
            else
            {
                var complex = entity.ComplexProperty<ColumnLeaf>("Payload");
                complex.Property(e => e.Value);
                jsonType = complex.ToJson().Metadata.ComplexType;
            }

            modelBuilder.Model.FinalizeModel();

            var table = StoreObjectIdentifier.Table("Columns");
            Assert.Equal("Payload", scalar.GetColumnName(table));
            Assert.Equal("Payload1", jsonType.GetContainerColumnName(table));
            Assert.Equal("Payload1", jsonType.GetContainerColumnName());
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public virtual void Explicit_json_column_name_takes_precedence_over_convention_scalar_name(bool owned)
    {
        var (modelBuilder, context) = GetModelBuilder(keysUniqueAcrossSchemas: false);
        using (context)
        {
            var entity = modelBuilder.Entity<JsonColumnEntity>().ToTable("Columns");
            entity.HasKey(e => e.Id);
            var scalar = entity.Property(e => e.Details_Value).Metadata;
            ((IConventionProperty)scalar).Builder.HasColumnName("Payload");
            IMutableTypeBase jsonType;
            if (owned)
            {
                var builder = entity.OwnsOne<ColumnLeaf>("OwnedPayload");
                builder.Property<int>("OwnerId");
                builder.HasKey("OwnerId");
                builder.ToTable("Columns");
                jsonType = builder.ToJson("Payload").OwnedEntityType;
            }
            else
            {
                jsonType = entity.ComplexProperty<ColumnLeaf>("ComplexPayload").ToJson("Payload").Metadata.ComplexType;
            }

            var index = entity.HasIndex(e => e.Details_Value).Metadata;
            var otherIndex = entity.HasIndex(e => e.Id).HasDatabaseName("IX_Columns_JsonColumnEntity_Payload").Metadata;

            modelBuilder.Model.FinalizeModel();

            var table = StoreObjectIdentifier.Table("Columns");
            Assert.Equal("Payload", jsonType.GetContainerColumnName(table));
            Assert.Equal("JsonColumnEntity_Payload", scalar.GetColumnName(table));
            Assert.Equal("IX_Columns_JsonColumnEntity_Payload1", index.GetDatabaseName(table));
            Assert.Equal("IX_Columns_JsonColumnEntity_Payload", otherIndex.GetDatabaseName(table));
        }
    }

    [Fact]
    public virtual void Default_json_columns_are_uniquified_after_truncation()
    {
        var (modelBuilder, context) = GetModelBuilder(keysUniqueAcrossSchemas: false);
        using (context)
        {
            modelBuilder.Model.SetMaxIdentifierLength(12);
            var entity = modelBuilder.Entity<ColumnEntity>().ToTable("Columns");
            entity.HasKey(e => e.Id);
            var firstComplex = entity.ComplexProperty<ColumnLeaf>("LongPayloadFirst");
            firstComplex.Property(e => e.Value);
            var first = firstComplex.ToJson().Metadata.ComplexType;
            var secondComplex = entity.ComplexProperty<ColumnLeaf>("LongPayloadSecond");
            secondComplex.Property(e => e.Value);
            var second = secondComplex.ToJson().Metadata.ComplexType;

            modelBuilder.Model.FinalizeModel();

            var table = StoreObjectIdentifier.Table("Columns");
            Assert.Equal("LongPayload~", first.GetContainerColumnName(table));
            Assert.Equal("LongPayloa~1", second.GetContainerColumnName(table));
            Assert.Equal("LongPayloa~1", second.GetContainerColumnName());
        }
    }

    [Fact]
    public virtual void Owned_and_complex_json_columns_are_uniquified_against_each_other()
    {
        var (modelBuilder, context) = GetModelBuilder(keysUniqueAcrossSchemas: false);
        using (context)
        {
            modelBuilder.Model.SetMaxIdentifierLength(6);
            var entity = modelBuilder.Entity<JsonColumnEntity>().ToTable("Columns");
            entity.HasKey(e => e.Id);
            var ownedBuilder = entity.OwnsOne<ColumnLeaf>("Payload");
            ownedBuilder.Property<int>("OwnerId");
            ownedBuilder.HasKey("OwnerId");
            ownedBuilder.ToTable("Columns");
            var owned = ownedBuilder.ToJson().OwnedEntityType;
            var complexBuilder = entity.ComplexProperty<ColumnLeaf>("PayloadTwo");
            complexBuilder.Property(e => e.Value);
            var complex = complexBuilder.ToJson().Metadata.ComplexType;

            modelBuilder.Model.FinalizeModel();

            var table = StoreObjectIdentifier.Table("Columns");
            Assert.NotEqual(owned.GetContainerColumnName(table), complex.GetContainerColumnName(table));
            Assert.Equal(6, owned.GetContainerColumnName(table)!.Length);
            Assert.Equal(6, complex.GetContainerColumnName(table)!.Length);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public virtual void Default_json_columns_are_shared_by_mutually_exclusive_complex_properties(bool collection)
    {
        var (modelBuilder, context) = GetModelBuilder(keysUniqueAcrossSchemas: false);
        using (context)
        {
            modelBuilder.Entity<JsonHierarchyBase>().ToTable("Hierarchy").HasKey(e => e.Id);
            var firstEntity = modelBuilder.Entity<JsonHierarchyFirst>().HasBaseType<JsonHierarchyBase>().ToTable("Hierarchy");
            var secondEntity = modelBuilder.Entity<JsonHierarchySecond>().HasBaseType<JsonHierarchyBase>().ToTable("Hierarchy");
            var first = collection
                ? firstEntity.ComplexCollection<List<ColumnLeaf>, ColumnLeaf>("Payload").ToJson().Metadata.ComplexType
                : firstEntity.ComplexProperty<ColumnLeaf>("Payload").ToJson().Metadata.ComplexType;
            var second = collection
                ? secondEntity.ComplexCollection<List<ColumnLeaf>, ColumnLeaf>("Payload").ToJson().Metadata.ComplexType
                : secondEntity.ComplexProperty<ColumnLeaf>("Payload").ToJson().Metadata.ComplexType;

            modelBuilder.Model.FinalizeModel();

            var table = StoreObjectIdentifier.Table("Hierarchy");
            Assert.Equal("Payload", first.GetContainerColumnName(table));
            Assert.Equal("Payload", second.GetContainerColumnName(table));
        }
    }

    [Fact]
    public virtual void Default_json_reference_and_collection_on_sibling_types_have_distinct_columns()
    {
        var (modelBuilder, context) = GetModelBuilder(keysUniqueAcrossSchemas: false);
        using (context)
        {
            modelBuilder.Entity<JsonHierarchyBase>().ToTable("Hierarchy").HasKey(e => e.Id);
            var reference = modelBuilder.Entity<JsonHierarchyFirst>().HasBaseType<JsonHierarchyBase>().ToTable("Hierarchy")
                .ComplexProperty<ColumnLeaf>("Payload").ToJson().Metadata.ComplexType;
            var collection = modelBuilder.Entity<JsonHierarchySecond>().HasBaseType<JsonHierarchyBase>().ToTable("Hierarchy")
                .ComplexCollection<List<ColumnLeaf>, ColumnLeaf>("Payload").ToJson().Metadata.ComplexType;

            modelBuilder.Model.FinalizeModel();

            var table = StoreObjectIdentifier.Table("Hierarchy");
            Assert.Equal("Payload", reference.GetContainerColumnName(table));
            Assert.Equal("Payload1", collection.GetContainerColumnName(table));
        }
    }

    [Fact]
    public virtual void Default_json_columns_are_uniquified_against_sibling_scalar_columns()
    {
        var (modelBuilder, context) = GetModelBuilder(keysUniqueAcrossSchemas: false);
        using (context)
        {
            modelBuilder.Entity<JsonHierarchyBase>().ToTable("Hierarchy").HasKey(e => e.Id);
            var first = modelBuilder.Entity<JsonHierarchyFirst>().HasBaseType<JsonHierarchyBase>().ToTable("Hierarchy")
                .ComplexProperty<ColumnLeaf>("Payload").ToJson().Metadata.ComplexType;
            var second = modelBuilder.Entity<JsonHierarchySecond>().HasBaseType<JsonHierarchyBase>().ToTable("Hierarchy")
                .ComplexProperty<ColumnLeaf>("Payload").ToJson().Metadata.ComplexType;
            var scalar = modelBuilder.Entity<JsonHierarchyThird>().HasBaseType<JsonHierarchyBase>().ToTable("Hierarchy")
                .Property<int>("Collision").HasColumnName("Payload").Metadata;

            modelBuilder.Model.FinalizeModel();

            var table = StoreObjectIdentifier.Table("Hierarchy");
            Assert.Equal("Payload2", first.GetContainerColumnName(table));
            Assert.Equal("Payload1", second.GetContainerColumnName(table));
            Assert.Equal("Payload", scalar.GetColumnName(table));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public virtual void Shared_json_columns_are_preserved_when_sibling_scalar_is_uniquified(bool explicitFirst)
    {
        var (modelBuilder, context) = GetModelBuilder(keysUniqueAcrossSchemas: false);
        using (context)
        {
            modelBuilder.Entity<JsonHierarchyBase>().ToTable("Hierarchy").HasKey(e => e.Id);
            var first = modelBuilder.Entity<JsonHierarchyFirst>().HasBaseType<JsonHierarchyBase>().ToTable("Hierarchy")
                .ComplexProperty<ColumnLeaf>("Payload").ToJson().Metadata.ComplexType;
            var second = modelBuilder.Entity<JsonHierarchySecond>().HasBaseType<JsonHierarchyBase>().ToTable("Hierarchy")
                .ComplexProperty<ColumnLeaf>("Payload").ToJson().Metadata.ComplexType;
            (explicitFirst ? first : second).SetContainerColumnName("Payload");
            var scalar = modelBuilder.Entity<JsonHierarchyThird>().HasBaseType<JsonHierarchyBase>().ToTable("Hierarchy")
                .Property<int>("Collision").Metadata;
            ((IConventionProperty)scalar).Builder.HasColumnName("Payload");

            modelBuilder.Model.FinalizeModel();

            var table = StoreObjectIdentifier.Table("Hierarchy");
            Assert.Equal("Payload", first.GetContainerColumnName(table));
            Assert.Equal("Payload", second.GetContainerColumnName(table));
            Assert.Equal("JsonHierarchyThird_Payload", scalar.GetColumnName(table));
        }
    }

    [Fact]
    public virtual void Explicit_json_column_on_derived_type_preserves_sibling_column_mapping()
    {
        var (modelBuilder, context) = GetModelBuilder(keysUniqueAcrossSchemas: false);
        using (context)
        {
            modelBuilder.Entity<JsonHierarchyBase>().ToTable("Hierarchy").HasKey(e => e.Id);
            var first = modelBuilder.Entity<JsonHierarchyFirst>().HasBaseType<JsonHierarchyBase>().ToTable("Hierarchy")
                .ComplexProperty<ColumnLeaf>("Payload").ToJson().Metadata.ComplexType;
            var second = modelBuilder.Entity<JsonHierarchySecond>().HasBaseType<JsonHierarchyBase>().ToTable("Hierarchy")
                .ComplexProperty<ColumnLeaf>("Payload").ToJson().Metadata.ComplexType;
            var derived = modelBuilder.Entity<JsonHierarchyThirdDerived>().HasBaseType<JsonHierarchySecond>().ToTable("Hierarchy")
                .ComplexProperty<ColumnLeaf>("DerivedPayload").ToJson("Payload").Metadata.ComplexType;

            modelBuilder.Model.FinalizeModel();

            var table = StoreObjectIdentifier.Table("Hierarchy");
            Assert.Equal("Payload", first.GetContainerColumnName(table));
            Assert.Equal("Payload1", second.GetContainerColumnName(table));
            Assert.Equal("Payload", derived.GetContainerColumnName(table));
        }
    }

    [Fact]
    public virtual void Convention_json_columns_on_owned_types_do_not_hide_same_row_collisions()
    {
        var (modelBuilder, context) = GetModelBuilder(keysUniqueAcrossSchemas: false);
        using (context)
        {
            modelBuilder.Entity<JsonHierarchyBase>().ToTable("Hierarchy").HasKey(e => e.Id);
            var first = modelBuilder.Entity<JsonHierarchyFirst>().HasBaseType<JsonHierarchyBase>().ToTable("Hierarchy");
            var second = modelBuilder.Entity<JsonHierarchySecond>().HasBaseType<JsonHierarchyBase>().ToTable("Hierarchy");

            // Interleave the owned types from the two owners during convention processing.
            OwnedNavigationBuilder[] ownedTypes =
            [
                first.OwnsOne<ColumnLeaf>("OwnedA", nameof(JsonHierarchyBase.OwnedPayload)),
                second.OwnsOne<ColumnLeaf>("OwnedB", nameof(JsonHierarchyBase.OwnedPayload)),
                first.OwnsOne<ColumnLeaf>("OwnedC", nameof(JsonHierarchyFirst.OtherPayload))
            ];
            var jsonTypes = new List<IMutableComplexType>();
            foreach (var owned in ownedTypes)
            {
                owned.Property<int>("OwnerId");
                owned.HasKey("OwnerId");
                owned.WithOwner().HasForeignKey("OwnerId");
                owned.ToTable("Hierarchy");
                var complex = owned.ComplexProperty<ColumnLeaf>("Payload");
                complex.Property(e => e.Value);
                ((IConventionTypeBase)complex.Metadata.ComplexType).SetContainerColumnName("Shared");
                jsonTypes.Add(complex.Metadata.ComplexType);
            }

            modelBuilder.Model.FinalizeModel();

            var table = StoreObjectIdentifier.Table("Hierarchy");
            var names = jsonTypes.Select(t => t.GetContainerColumnName(table)).ToArray();
            Assert.Equal(["Shared", "Shared1"], new[] { names[0], names[2] }.OrderBy(n => n, StringComparer.Ordinal));
            Assert.Equal("Shared", names[1]);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public virtual void Default_json_columns_are_uniquified_against_derived_scalar_columns(bool reserveSuffix)
    {
        var (modelBuilder, context) = GetModelBuilder(keysUniqueAcrossSchemas: false);
        using (context)
        {
            var baseEntity = modelBuilder.Entity<JsonHierarchyBase>().ToTable("Hierarchy");
            baseEntity.HasKey(e => e.Id);
            var jsonType = baseEntity.ComplexProperty<ColumnLeaf>("Payload").ToJson().Metadata.ComplexType;
            var derivedEntity = modelBuilder.Entity<JsonHierarchyFirst>().HasBaseType<JsonHierarchyBase>().ToTable("Hierarchy");
            var scalar = derivedEntity.Property<int>("Collision").HasColumnName("Payload").Metadata;
            if (reserveSuffix)
            {
                derivedEntity.Property<int>("Reserved").HasColumnName("Payload1");
            }

            modelBuilder.Model.FinalizeModel();

            var table = StoreObjectIdentifier.Table("Hierarchy");
            Assert.Equal(reserveSuffix ? "Payload2" : "Payload1", jsonType.GetContainerColumnName(table));
            Assert.Equal("Payload", scalar.GetColumnName(table));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public virtual void Explicit_json_column_name_takes_precedence_over_inherited_default_json_name(bool owned)
    {
        var (modelBuilder, context) = GetModelBuilder(keysUniqueAcrossSchemas: false);
        using (context)
        {
            var baseEntity = modelBuilder.Entity<JsonHierarchyBase>().ToTable("Hierarchy");
            baseEntity.HasKey(e => e.Id);
            var defaultJsonType = baseEntity.ComplexProperty<ColumnLeaf>("Payload").ToJson().Metadata.ComplexType;
            var derivedEntity = modelBuilder.Entity<JsonHierarchyFirst>().HasBaseType<JsonHierarchyBase>().ToTable("Hierarchy");
            IMutableTypeBase explicitJsonType;
            if (owned)
            {
                var builder = derivedEntity.OwnsOne<ColumnLeaf>("OtherPayload");
                builder.Property<int>("OwnerId");
                builder.HasKey("OwnerId");
                builder.ToTable("Hierarchy");
                explicitJsonType = builder.ToJson("Payload").OwnedEntityType;
            }
            else
            {
                explicitJsonType = derivedEntity.ComplexProperty<ColumnLeaf>("OtherPayload").ToJson("Payload").Metadata.ComplexType;
            }

            modelBuilder.Model.FinalizeModel();

            var table = StoreObjectIdentifier.Table("Hierarchy");
            Assert.Equal("Payload1", defaultJsonType.GetContainerColumnName(table));
            Assert.Equal("Payload", explicitJsonType.GetContainerColumnName(table));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public virtual void Explicit_json_column_name_takes_precedence_over_derived_convention_scalar_name(bool owned)
    {
        var (modelBuilder, context) = GetModelBuilder(keysUniqueAcrossSchemas: false);
        using (context)
        {
            var baseEntity = modelBuilder.Entity<JsonHierarchyBase>().ToTable("Hierarchy");
            baseEntity.HasKey(e => e.Id);
            IMutableTypeBase jsonType;
            if (owned)
            {
                var builder = baseEntity.OwnsOne<ColumnLeaf>("OwnedPayload");
                builder.Property<int>("OwnerId");
                builder.HasKey("OwnerId");
                builder.ToTable("Hierarchy");
                jsonType = builder.ToJson("Payload").OwnedEntityType;
            }
            else
            {
                jsonType = baseEntity.ComplexProperty<ColumnLeaf>("Payload").ToJson("Payload").Metadata.ComplexType;
            }

            var derivedEntity = modelBuilder.Entity<JsonHierarchyFirst>().HasBaseType<JsonHierarchyBase>().ToTable("Hierarchy");
            var scalar = derivedEntity.Property<int>("Collision").Metadata;
            ((IConventionProperty)scalar).Builder.HasColumnName("Payload");
            var index = derivedEntity.HasIndex("Collision").Metadata;
            var otherIndex = derivedEntity.HasIndex("Id").HasDatabaseName("IX_Hierarchy_JsonHierarchyFirst_Payload").Metadata;

            modelBuilder.Model.FinalizeModel();

            var table = StoreObjectIdentifier.Table("Hierarchy");
            Assert.Equal("Payload", jsonType.GetContainerColumnName(table));
            Assert.Equal("JsonHierarchyFirst_Payload", scalar.GetColumnName(table));
            Assert.Equal("IX_Hierarchy_JsonHierarchyFirst_Payload1", index.GetDatabaseName(table));
            Assert.Equal("IX_Hierarchy_JsonHierarchyFirst_Payload", otherIndex.GetDatabaseName(table));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public virtual void Explicit_json_column_on_derived_type_preserves_base_index_uniquification(bool owned)
    {
        var (modelBuilder, context) = GetModelBuilder(keysUniqueAcrossSchemas: false);
        using (context)
        {
            var baseEntity = modelBuilder.Entity<JsonHierarchyBase>().ToTable("Hierarchy");
            baseEntity.HasKey(e => e.Id);
            var scalar = baseEntity.Property<int>("Collision").Metadata;
            ((IConventionProperty)scalar).Builder.HasColumnName("Payload");
            var index = baseEntity.HasIndex("Collision").Metadata;
            var otherIndex = baseEntity.HasIndex(e => e.Id).HasDatabaseName("IX_Hierarchy_JsonHierarchyBase_Payload").Metadata;
            var derivedEntity = modelBuilder.Entity<JsonHierarchyFirst>().HasBaseType<JsonHierarchyBase>().ToTable("Hierarchy");
            IMutableTypeBase jsonType;
            if (owned)
            {
                var builder = derivedEntity.OwnsOne(e => e.OtherPayload);
                builder.Property<int>("OwnerId");
                builder.HasKey("OwnerId");
                builder.ToTable("Hierarchy");
                jsonType = builder.ToJson("Payload").OwnedEntityType;
            }
            else
            {
                jsonType = derivedEntity.ComplexProperty(e => e.OtherPayload).ToJson("Payload").Metadata.ComplexType;
            }

            modelBuilder.Model.FinalizeModel();

            var table = StoreObjectIdentifier.Table("Hierarchy");
            Assert.Equal("Payload", jsonType.GetContainerColumnName(table));
            Assert.Equal("JsonHierarchyBase_Payload", scalar.GetColumnName(table));
            Assert.Equal("IX_Hierarchy_JsonHierarchyBase_Payload1", index.GetDatabaseName(table));
            Assert.Equal("IX_Hierarchy_JsonHierarchyBase_Payload", otherIndex.GetDatabaseName(table));
        }
    }

    [Fact]
    public virtual void Json_column_uniquification_is_specific_to_the_table_in_tpc()
    {
        var (modelBuilder, context) = GetModelBuilder(keysUniqueAcrossSchemas: false);
        using (context)
        {
            var entity = modelBuilder.Entity<TpcColumnBase>().UseTpcMappingStrategy().ToTable((string?)null);
            entity.HasKey(e => e.Id);
        var complex = entity.ComplexProperty(e => e.First).IsRequired();
        complex.Property(e => e.Value);
        var jsonType = complex.ToJson().Metadata.ComplexType;
            var derived = modelBuilder.Entity<TpcColumnDerived>().HasBaseType<TpcColumnBase>().ToTable("Derived");
            derived.Property<int>("Collision").HasColumnName("First");
            modelBuilder.Entity<ColumnSibling>().HasBaseType<TpcColumnBase>().ToTable("Sibling");

            modelBuilder.Model.FinalizeModel();

            Assert.Equal("First1", jsonType.GetContainerColumnName(StoreObjectIdentifier.Table("Derived")));
            Assert.Equal("First1", jsonType.GetContainerColumnName(StoreObjectIdentifier.Table("Sibling")));
        }
    }

    [Fact]
    public virtual void Json_column_uniquification_does_not_change_view_column()
    {
        var (modelBuilder, context) = GetModelBuilder(keysUniqueAcrossSchemas: false);
        using (context)
        {
            var entity = modelBuilder.Entity<ColumnEntity>().ToTable("Columns").ToView("ColumnsView");
            entity.HasKey(e => e.Id);
            var table = StoreObjectIdentifier.Table("Columns");
            entity.Property(e => e.Details_Value).Metadata.SetColumnName("Details", table);
            var complex = entity.ComplexProperty(e => e.Details).IsRequired();
            complex.Property(e => e.Value);
            var jsonType = complex.ToJson().Metadata.ComplexType;

            modelBuilder.Model.FinalizeModel();

            Assert.Equal("Details1", jsonType.GetContainerColumnName(table));
            Assert.Equal("Details1", jsonType.GetContainerColumnName(StoreObjectIdentifier.View("ColumnsView")));
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public virtual void Owned_json_default_name_depends_on_final_owner_mapping(bool sharedTable)
    {
        var (modelBuilder, context) = GetModelBuilder(keysUniqueAcrossSchemas: false);
        using (context)
        {
            var entity = modelBuilder.Entity<NestedJsonOwner>().ToTable("Owners");
            entity.HasKey(e => e.Id);
            var parent = entity.OwnsOne(e => e.Parent);
            parent.Property<int>("OwnerId");
            parent.HasKey("OwnerId");
            parent.ToTable(sharedTable ? "Other" : "Owners");
            var child = parent.OwnsOne(e => e.Child);
            child.Property<int>("ParentId");
            child.HasKey("ParentId");
            var jsonType = child.ToJson().OwnedEntityType;
            parent.ToTable(sharedTable ? "Owners" : "Other");
            child.ToTable(sharedTable ? "Owners" : "Other");

            modelBuilder.Model.FinalizeModel();

            Assert.Equal("Child", jsonType.GetContainerColumnName());
            Assert.Equal(
                sharedTable ? "Parent_Child" : "Child",
                jsonType.GetContainerColumnName(StoreObjectIdentifier.Table(sharedTable ? "Owners" : "Other")));
        }
    }

    [Fact]
    public virtual void Complex_json_overloads_distinguish_default_name_from_null()
    {
        var (modelBuilder, context) = GetModelBuilder(keysUniqueAcrossSchemas: false);
        using (context)
        {
            var entity = modelBuilder.Entity<ColumnEntity>();
            var property = entity.ComplexProperty(e => e.Details);
            var collection = entity.ComplexCollection<List<ColumnLeaf>, ColumnLeaf>("Items");

            property.ToJson();
            collection.ToJson();
            Assert.Equal("Details", property.Metadata.ComplexType.GetContainerColumnName());
            Assert.Equal("Items", collection.Metadata.ComplexType.GetContainerColumnName());

            property.ToJson(null);
            collection.ToJson(null);
            Assert.Null(property.Metadata.ComplexType.GetContainerColumnName());
            Assert.Null(collection.Metadata.ComplexType.GetContainerColumnName());

            ((ComplexPropertyBuilder)property).ToJson();
            ((ComplexCollectionBuilder)collection).ToJson();
            Assert.Equal("Details", property.Metadata.ComplexType.GetContainerColumnName());
            Assert.Equal("Items", collection.Metadata.ComplexType.GetContainerColumnName());

            ((ComplexPropertyBuilder)property).ToJson(null);
            ((ComplexCollectionBuilder)collection).ToJson(null);
            Assert.Null(property.Metadata.ComplexType.GetContainerColumnName());
            Assert.Null(collection.Metadata.ComplexType.GetContainerColumnName());
        }
    }

    [Fact]
    public virtual void Inherited_complex_properties_with_same_clr_type_have_unique_columns_in_tpc()
    {
        var (modelBuilder, context) = GetModelBuilder(keysUniqueAcrossSchemas: false);
        using (context)
        {
            var entity = modelBuilder.Entity<TpcColumnBase>().UseTpcMappingStrategy().ToTable((string?)null);
            entity.HasKey(e => e.Id);
            var firstProperty = entity.ComplexProperty(e => e.First).IsRequired().Property(e => e.Value).Metadata;
            var secondProperty = entity.ComplexProperty(e => e.Second).IsRequired().Property(e => e.Value).Metadata;
            ((IConventionProperty)firstProperty).Builder.HasColumnName("Value");
            ((IConventionProperty)secondProperty).Builder.HasColumnName("Value");
            modelBuilder.Entity<TpcColumnDerived>().HasBaseType<TpcColumnBase>().ToTable("Columns");

            modelBuilder.Model.FinalizeModel();

            var table = StoreObjectIdentifier.Table("Columns");
            var firstColumnName = firstProperty.GetColumnName(table);
            var secondColumnName = secondProperty.GetColumnName(table);
            Assert.NotNull(firstColumnName);
            Assert.NotEmpty(firstColumnName);
            Assert.NotNull(secondColumnName);
            Assert.NotEmpty(secondColumnName);
            Assert.NotEqual(firstColumnName, secondColumnName);
            Assert.Equal("Value", firstColumnName);
            Assert.Equal("TpcColumnBase_Value", secondColumnName);
        }
    }

    private abstract class TpcColumnBase
    {
        public int Id { get; set; }
        public ColumnLeaf First { get; set; } = null!;
        public ColumnLeaf Second { get; set; } = null!;
    }

    private class TpcColumnDerived : TpcColumnBase;

    private abstract class JsonHierarchyBase
    {
        public int Id { get; set; }
        public ColumnLeaf OwnedPayload { get; set; } = null!;
    }

    private class JsonHierarchyFirst : JsonHierarchyBase
    {
        public ColumnLeaf OtherPayload { get; set; } = null!;
    }

    private class JsonHierarchySecond : JsonHierarchyBase;
    private class JsonHierarchyThirdDerived : JsonHierarchySecond;
    private class JsonHierarchyThird : JsonHierarchyBase;

    private class ColumnEntity
    {
        public int Id { get; set; }
        public int Details_Value { get; set; }
        public int Details_Nested_Value { get; set; }
        public ColumnDetails Details { get; set; } = null!;
    }

    private class JsonColumnEntity
    {
        public int Id { get; set; }
        public int Details_Value { get; set; }
        public ColumnLeaf Payload { get; set; } = null!;
        public ColumnLeaf OwnedPayload { get; set; } = null!;
    }

    private class NestedJsonOwner
    {
        public int Id { get; set; }
        public NestedJsonParent Parent { get; set; } = null!;
    }

    private class NestedJsonParent
    {
        public ColumnLeaf Child { get; set; } = null!;
    }

    private class ColumnDetails
    {
        public int Value { get; set; }
        public ColumnLeaf Nested { get; set; } = null!;
    }

    private class ColumnLeaf
    {
        public int Value { get; set; }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public virtual void Concurrency_token_columns_on_same_entity_are_uniquified(bool complexDuplicate)
    {
        var (modelBuilder, context) = GetModelBuilder(keysUniqueAcrossSchemas: false);
        using (context)
        {
            IMutableProperty firstProperty;
            IMutableProperty secondProperty;
            if (complexDuplicate)
            {
                var entity = modelBuilder.Entity<TpcColumnBase>().UseTpcMappingStrategy().ToTable((string?)null);
                entity.HasKey(e => e.Id);
                firstProperty = entity.ComplexProperty(e => e.First).IsRequired()
                    .Property(e => e.Value).IsConcurrencyToken().Metadata;
                secondProperty = entity.ComplexProperty(e => e.Second).IsRequired()
                    .Property(e => e.Value).IsConcurrencyToken().Metadata;
                modelBuilder.Entity<TpcColumnDerived>().HasBaseType<TpcColumnBase>().ToTable("Columns");
            }
            else
            {
                var entity = modelBuilder.Entity<ColumnEntity>().ToTable("Columns");
                entity.HasKey(e => e.Id);
                firstProperty = entity.Property(e => e.Details_Value).IsConcurrencyToken().Metadata;
                secondProperty = entity.ComplexProperty(e => e.Details).IsRequired()
                    .Property(e => e.Value).IsConcurrencyToken().Metadata;
            }

            ((IConventionProperty)firstProperty).Builder.HasColumnName("Shared");
            ((IConventionProperty)secondProperty).Builder.HasColumnName("Shared");

            var table = StoreObjectIdentifier.Table("Columns");
            Assert.Equal(firstProperty.GetColumnName(table), secondProperty.GetColumnName(table));

            modelBuilder.Model.FinalizeModel();

            Assert.NotEqual(firstProperty.GetColumnName(table), secondProperty.GetColumnName(table));
            Assert.Equal(ValueGenerated.Never, firstProperty.ValueGenerated);
            Assert.Equal(ValueGenerated.Never, secondProperty.ValueGenerated);
        }
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public virtual void Concurrency_token_columns_are_not_uniquified_when_either_property_is_shadow(
        bool scalarShadow,
        bool complexShadow)
    {
        var (modelBuilder, context) = GetModelBuilder(keysUniqueAcrossSchemas: false);
        using (context)
        {
            var entity = modelBuilder.Entity<ColumnEntity>().ToTable("Columns");
            entity.HasKey(e => e.Id);
            var scalarProperty = (scalarShadow
                ? entity.Property<int>("Shadow")
                : entity.Property(e => e.Details_Value)).IsConcurrencyToken().ValueGeneratedOnUpdate().Metadata;
            var complex = entity.ComplexProperty(e => e.Details).IsRequired();
            var complexProperty = (complexShadow
                ? complex.Property<int>("Shadow")
                : complex.Property(e => e.Value)).IsConcurrencyToken().ValueGeneratedOnUpdate().Metadata;
            ((IConventionProperty)scalarProperty).Builder.HasColumnName("Shared");
            ((IConventionProperty)complexProperty).Builder.HasColumnName("Shared");

            modelBuilder.Model.FinalizeModel();

            var table = StoreObjectIdentifier.Table("Columns");
            Assert.Equal("Shared", scalarProperty.GetColumnName(table));
            Assert.Equal("Shared", complexProperty.GetColumnName(table));
            Assert.Equal(ValueGenerated.OnUpdate, scalarProperty.ValueGenerated);
            Assert.Equal(ValueGenerated.OnUpdate, complexProperty.ValueGenerated);
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public virtual void Complex_columns_in_entity_hierarchy_preserve_base_column(bool tpc, bool derivedExplicit)
    {
        var (modelBuilder, context) = GetModelBuilder(keysUniqueAcrossSchemas: false);
        using (context)
        {
            var entity = modelBuilder.Entity<TpcColumnBase>().ToTable("Columns");
            entity.HasKey(e => e.Id);
            var baseProperty = entity.ComplexProperty(e => e.First).IsRequired().Property(e => e.Value).Metadata;
            var derivedProperty = modelBuilder.Entity<TpcColumnDerived>().HasBaseType<TpcColumnBase>().ToTable("Columns")
                .Property<int>("Duplicate").Metadata;
            ((IConventionProperty)baseProperty).Builder.HasColumnName("Shared");
            ((IConventionProperty)derivedProperty).Builder.HasColumnName("Shared");
            if (derivedExplicit)
            {
                derivedProperty.SetColumnName("Shared");
            }

            if (tpc)
            {
                entity.UseTpcMappingStrategy().ToTable((string?)null);
                modelBuilder.Entity<TpcColumnDerived>().ToTable("Columns");
            }

            modelBuilder.Model.FinalizeModel();

            var table = StoreObjectIdentifier.Table("Columns");
            Assert.Equal(derivedExplicit ? "ColumnLeaf_Shared" : "Shared", baseProperty.GetColumnName(table));
            Assert.Equal(derivedExplicit ? "Shared" : "TpcColumnDerived_Shared", derivedProperty.GetColumnName(table));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public virtual void Composite_primary_key_columns_on_same_entity_are_uniquified(bool complexKey)
    {
        var (modelBuilder, context) = GetModelBuilder(keysUniqueAcrossSchemas: false);
        using (context)
        {
            var entity = modelBuilder.Entity<ColumnEntity>().ToTable("Columns");
            var firstProperty = entity.Property(e => e.Id).Metadata;
            var secondProperty = complexKey
                ? entity.ComplexProperty(e => e.Details).IsRequired().Property(e => e.Value).Metadata
                : entity.Property(e => e.Details_Value).Metadata;
            entity.Metadata.SetPrimaryKey([firstProperty, secondProperty]);
            ((IConventionProperty)firstProperty).Builder.HasColumnName("Shared");
            ((IConventionProperty)secondProperty).Builder.HasColumnName("Shared");

            modelBuilder.Model.FinalizeModel();

            var table = StoreObjectIdentifier.Table("Columns");
            Assert.NotEqual(firstProperty.GetColumnName(table), secondProperty.GetColumnName(table));
        }
    }

    [Fact]
    public virtual void Scalar_and_complex_properties_with_same_inherited_member_are_uniquified()
    {
        var (modelBuilder, context) = GetModelBuilder(keysUniqueAcrossSchemas: false);
        using (context)
        {
            var entity = modelBuilder.Entity<InheritedColumnBase>().ToTable("Columns");
            entity.HasKey(e => e.Id);
            entity.Ignore(e => e.Value);
            var complexProperty = entity.ComplexProperty(e => e.Details).IsRequired().Property(e => e.Value).Metadata;
            var scalarProperty = modelBuilder.Entity<InheritedColumnDerived>().HasBaseType<InheritedColumnBase>()
                .ToTable("Columns").Property(e => e.Value).Metadata;
            ((IConventionProperty)complexProperty).Builder.HasColumnName("Shared");
            ((IConventionProperty)scalarProperty).Builder.HasColumnName("Shared");

            modelBuilder.Model.FinalizeModel();

            var table = StoreObjectIdentifier.Table("Columns");
            Assert.Equal("Shared", complexProperty.GetColumnName(table));
            Assert.Equal("InheritedColumnDerived_Shared", scalarProperty.GetColumnName(table));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public virtual void Complex_concurrency_columns_on_shared_table_entities_are_not_uniquified(bool siblings)
    {
        var (modelBuilder, context) = GetModelBuilder(keysUniqueAcrossSchemas: false);
        using (context)
        {
            var first = modelBuilder.Entity<TpcColumnDerived>().ToTable("Columns");
            var second = modelBuilder.Entity<ColumnSibling>().ToTable("Columns");
            if (siblings)
            {
                modelBuilder.Entity<TpcColumnBase>().ToTable("Columns").HasKey(e => e.Id);
                first.HasBaseType<TpcColumnBase>();
                second.HasBaseType<TpcColumnBase>();
            }
            else
            {
                first.HasKey(e => e.Id);
                second.HasKey(e => e.Id);
                second.HasOne<TpcColumnDerived>().WithOne().HasForeignKey<ColumnSibling>(e => e.Id);
            }

            var firstProperty = first.ComplexProperty<ColumnLeaf>("Details").IsRequired()
                .Property(e => e.Value).IsConcurrencyToken().Metadata;
            var secondProperty = second.ComplexProperty<ColumnLeaf>("Details").IsRequired()
                .Property(e => e.Value).IsConcurrencyToken().Metadata;
            ((IConventionProperty)firstProperty).Builder.HasColumnName("Shared");
            ((IConventionProperty)secondProperty).Builder.HasColumnName("Shared");

            modelBuilder.Model.FinalizeModel();

            var table = StoreObjectIdentifier.Table("Columns");
            Assert.Equal("Shared", firstProperty.GetColumnName(table));
            Assert.Equal("Shared", secondProperty.GetColumnName(table));
            Assert.Equal(
                first.Metadata.FindProperty(nameof(TpcColumnBase.Id))!.GetColumnName(table),
                second.Metadata.FindProperty(nameof(TpcColumnBase.Id))!.GetColumnName(table));
        }
    }

    private class InheritedColumnBase : ColumnLeaf
    {
        public int Id { get; set; }
        public ColumnLeaf Details { get; set; } = null!;
    }

    private class InheritedColumnDerived : InheritedColumnBase;

    private class ColumnSibling : TpcColumnBase;

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public virtual void Complex_column_uniquification_preserves_explicit_names(bool complexExplicit, bool tableSpecific)
    {
        var (modelBuilder, context) = GetModelBuilder(keysUniqueAcrossSchemas: false);
        using (context)
        {
            var table = StoreObjectIdentifier.Table("Columns");
            var entity = modelBuilder.Entity<ColumnEntity>().ToTable(table.Name);
            entity.HasKey(e => e.Id);
            var scalarProperty = entity.Property(e => e.Details_Value).Metadata;
            var complexProperty = entity.ComplexProperty(e => e.Details).IsRequired().Property(e => e.Value).Metadata;
            var explicitProperty = complexExplicit ? complexProperty : scalarProperty;
            var conventionProperty = complexExplicit ? scalarProperty : complexProperty;
            if (tableSpecific)
            {
                explicitProperty.SetColumnName("Shared", table);
            }
            else
            {
                explicitProperty.SetColumnName("Shared");
            }

            ((IConventionProperty)conventionProperty).Builder.HasColumnName("Shared");

            modelBuilder.Model.FinalizeModel();

            Assert.Equal("Shared", explicitProperty.GetColumnName(table));
            Assert.NotEqual("Shared", conventionProperty.GetColumnName(table));
        }
    }

    [Fact]
    public virtual void Nested_complex_columns_on_different_paths_are_uniquified_after_truncation()
    {
        var (modelBuilder, context) = GetModelBuilder(keysUniqueAcrossSchemas: false);
        using (context)
        {
            modelBuilder.Model.SetMaxIdentifierLength(12);
            var customer = modelBuilder.Entity<Customer>().ToTable("Columns");
            customer.HasKey(e => e.Id);
            var order = modelBuilder.Entity<Order>().ToTable("Columns");
            order.HasKey(e => e.Id);
            order.HasOne<Customer>().WithOne().HasForeignKey<Order>(e => e.Id).IsRequired();
            var firstProperty = customer.ComplexProperty<ColumnDetails>("LongAddressBilling").IsRequired()
                .ComplexProperty(e => e.Nested).IsRequired().Property(e => e.Value).Metadata;
            var secondProperty = order.ComplexProperty<ColumnDetails>("LongAddressShipping").IsRequired()
                .ComplexProperty(e => e.Nested).IsRequired().Property(e => e.Value).Metadata;
            var table = StoreObjectIdentifier.Table("Columns");
            Assert.Equal(firstProperty.GetColumnName(table), secondProperty.GetColumnName(table));

            modelBuilder.Model.FinalizeModel();

            Assert.NotEqual(firstProperty.GetColumnName(table), secondProperty.GetColumnName(table));
            Assert.Equal(ValueGenerated.Never, firstProperty.ValueGenerated);
            Assert.Equal(ValueGenerated.Never, secondProperty.ValueGenerated);
        }
    }

    [Fact]
    public virtual void Keys_are_not_uniquified_across_schemas_when_KeysUniqueAcrossSchemas_is_false()
    {
        var (modelBuilder, context) = GetModelBuilder(keysUniqueAcrossSchemas: false);
        using (context)
        {
            modelBuilder.Entity<Order>().ToTable("MyTable", "Schema1").HasKey(e => e.Id);
            modelBuilder.Entity<Customer>().ToTable("MyTable", "Schema2").HasKey(e => e.Id);

            var finalizedModel = modelBuilder.Model.FinalizeModel();

            var orderEntityType = finalizedModel.FindEntityType(typeof(Order))!;
            var customerEntityType = finalizedModel.FindEntityType(typeof(Customer))!;

            var orderPkName = orderEntityType.FindPrimaryKey()!.GetName(
                StoreObjectIdentifier.Table("MyTable", "Schema1"));
            var customerPkName = customerEntityType.FindPrimaryKey()!.GetName(
                StoreObjectIdentifier.Table("MyTable", "Schema2"));

            Assert.Equal("PK_MyTable", orderPkName);
            Assert.Equal("PK_MyTable", customerPkName);
        }
    }

    [Fact]
    public virtual void Keys_are_uniquified_across_schemas_when_KeysUniqueAcrossSchemas_is_true()
    {
        var (modelBuilder, context) = GetModelBuilder(keysUniqueAcrossSchemas: true);
        using (context)
        {
            modelBuilder.Entity<Order>().ToTable("MyTable", "Schema1").HasKey(e => e.Id);
            modelBuilder.Entity<Customer>().ToTable("MyTable", "Schema2").HasKey(e => e.Id);

            var finalizedModel = modelBuilder.Model.FinalizeModel();

            var orderEntityType = finalizedModel.FindEntityType(typeof(Order))!;
            var customerEntityType = finalizedModel.FindEntityType(typeof(Customer))!;

            var orderPkName = orderEntityType.FindPrimaryKey()!.GetName(
                StoreObjectIdentifier.Table("MyTable", "Schema1"));
            var customerPkName = customerEntityType.FindPrimaryKey()!.GetName(
                StoreObjectIdentifier.Table("MyTable", "Schema2"));

            Assert.Equal("PK_MyTable", orderPkName);
            Assert.Equal("PK_MyTable1", customerPkName);
        }
    }

    [Theory, InlineData(false), InlineData(true)]
    public virtual void Foreign_keys_are_uniquified_across_tables_when_ForeignKeysUniqueAcrossTables_is_true(bool uniqueAcrossTables)
    {
        var modelBuilder = FakeRelationalTestHelpers.Instance.CreateConventionBuilder(
            configureConventions: c =>
            {
                if (uniqueAcrossTables)
                {
                    c.Conventions.Replace<SharedTableConvention>(_ => new ForeignKeysUniqueAcrossTablesSharedTableConvention(
                        CreateDependencies(), CreateRelationalDependencies()));
                }
            });
        modelBuilder.Entity<JsonHierarchyBase>(b =>
        {
            b.UseTpcMappingStrategy().Ignore(e => e.OwnedPayload);
            b.HasOne<Customer>().WithMany().HasForeignKey("CustomerId");
        });
        modelBuilder.Entity<JsonHierarchySecond>().ToTable("MyTable", "Schema1");
        modelBuilder.Entity<JsonHierarchyThird>().ToTable("MyTable", "Schema2");

        var model = modelBuilder.FinalizeModel();

        Assert.Equal(
            ["FK_MyTable_Customer_CustomerId", uniqueAcrossTables ? "FK_MyTable_Customer_CustomerId1" : "FK_MyTable_Customer_CustomerId"],
            model.GetRelationalModel().Tables.SelectMany(t => t.ForeignKeyConstraints).Select(c => c.Name).Order(StringComparer.Ordinal));
    }

    private class Order
    {
        public int Id { get; set; }
    }

    private class Customer
    {
        public int Id { get; set; }
    }

    private class TestSharedTableConvention(
        ProviderConventionSetBuilderDependencies dependencies,
        RelationalConventionSetBuilderDependencies relationalDependencies)
        : SharedTableConvention(dependencies, relationalDependencies)
    {
        protected override bool KeysUniqueAcrossTables
            => true;

        protected override bool KeysUniqueAcrossSchemas
            => false;
    }

    private (ModelBuilder ModelBuilder, DbContext Context) GetModelBuilder(bool keysUniqueAcrossSchemas)
    {
        var conventionSet = new ConventionSet();

        var context = new DbContext(new DbContextOptions<DbContext>());
        var dependencies = CreateDependencies()
            .With(new CurrentDbContext(context));
        var relationalDependencies = CreateRelationalDependencies();

        if (keysUniqueAcrossSchemas)
        {
            conventionSet.ModelFinalizingConventions.Add(
                new KeysUniqueAcrossTablesSharedTableConvention(dependencies, relationalDependencies));
        }
        else
        {
            conventionSet.ModelFinalizingConventions.Add(
                new TestSharedTableConvention(dependencies, relationalDependencies));
        }

        return (new ModelBuilder(conventionSet), context);
    }

    private class KeysUniqueAcrossTablesSharedTableConvention(
        ProviderConventionSetBuilderDependencies dependencies,
        RelationalConventionSetBuilderDependencies relationalDependencies)
        : SharedTableConvention(dependencies, relationalDependencies)
    {
        protected override bool KeysUniqueAcrossTables
            => true;
    }

    private class ForeignKeysUniqueAcrossTablesSharedTableConvention(
        ProviderConventionSetBuilderDependencies dependencies,
        RelationalConventionSetBuilderDependencies relationalDependencies)
        : SharedTableConvention(dependencies, relationalDependencies)
    {
        protected override bool ForeignKeysUniqueAcrossTables
            => true;
    }

    private ProviderConventionSetBuilderDependencies CreateDependencies()
        => FakeRelationalTestHelpers.Instance.CreateContextServices().GetRequiredService<ProviderConventionSetBuilderDependencies>();

    private RelationalConventionSetBuilderDependencies CreateRelationalDependencies()
        => FakeRelationalTestHelpers.Instance.CreateContextServices().GetRequiredService<RelationalConventionSetBuilderDependencies>();
}
