// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.Azure.Cosmos;
using Microsoft.Azure.Cosmos.Scripts;
using Microsoft.EntityFrameworkCore.Cosmos.Internal;
using Microsoft.EntityFrameworkCore.Storage.Json;
using JsonFloatArrayReaderWriter = Microsoft.EntityFrameworkCore.Cosmos.Storage.Internal.CosmosTypeMappingSourceTest.JsonFloatArrayReaderWriter;

namespace Microsoft.EntityFrameworkCore.Infrastructure;

public class CosmosModelValidatorTest : ModelValidatorTestBase
{
    [Theory, InlineData(false), InlineData(true)]
    public void Rejects_reader_writer_on_primitive_collection(bool typeMappingDefault)
    {
        var builder = CosmosTestHelpers.Instance.CreateConventionBuilder(configureConventions: c =>
        {
            if (typeMappingDefault)
            {
                c.DefaultTypeMapping<float[]>().HasJsonValueReaderWriter<JsonFloatArrayReaderWriter>();
            }
        });
        var collection = builder.Entity<A>().PrimitiveCollection<float[]>("Numbers");
        if (!typeMappingDefault)
        {
            collection.Metadata.SetJsonValueReaderWriterType(typeof(JsonFloatArrayReaderWriter));
        }

        VerifyError(CoreStrings.JsonValueReaderWriterOnPrimitiveCollection(nameof(A), "Numbers"), builder);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Does_not_validate_default_reader_writer_on_non_persisted_property(bool persisted)
    {
        var builder = CosmosTestHelpers.Instance.CreateConventionBuilder(configureConventions: c =>
            c.DefaultTypeMapping<int>().HasJsonValueReaderWriter<JsonStringReaderWriter>());
        builder.Entity<A>().Property(e => e.Id).HasConversion<string>();
        builder.Entity<A>().Ignore(e => e.P1).Ignore(e => e.P2).Ignore(e => e.P3);
        builder.Entity<A>().Property(e => e.P0).ToJsonProperty(persisted ? "P0" : "");

        if (persisted)
        {
            VerifyError(
                CoreStrings.JsonValueReaderWriterPropertyMismatch(nameof(A), nameof(A.P0), nameof(JsonStringReaderWriter), "string", "int"),
                builder);
        }
        else
        {
            var model = Validate(builder);
            Assert.Equal("", model.FindEntityType(typeof(A))!.FindProperty(nameof(A.P0))!.GetJsonPropertyName());
        }
    }

    [Fact]
    public void Accepts_member_reader_writer_without_relational_JSON_mapping()
    {
        var builder = CreateConventionModelBuilder();
        builder.Entity<A>().Property(e => e.P0).HasJsonValueReaderWriter<JsonInt32ReaderWriter>();

        var model = Validate(builder);
        var property = model.FindEntityType(typeof(A))!.FindProperty(nameof(A.P0))!;
        Assert.Same(JsonInt32ReaderWriter.Instance, property.GetTypeMapping().JsonValueReaderWriter);
    }

    [Fact]
    public void Rejects_member_reader_writer_with_incompatible_store_type()
    {
        var builder = CreateConventionModelBuilder();
        builder.Entity<A>().Property(e => e.P0).HasJsonValueReaderWriter<JsonStringReaderWriter>();

        VerifyError(
            CoreStrings.JsonValueReaderWriterPropertyMismatch(nameof(A), nameof(A.P0), nameof(JsonStringReaderWriter), "string", "int"),
            builder);
    }

    [Fact]
    public void Accepts_member_reader_writer_matching_converted_store_type()
    {
        var builder = CreateConventionModelBuilder();
        builder.Entity<A>().Property(e => e.P0).HasConversion<string>().HasJsonValueReaderWriter<JsonStringReaderWriter>();

        var model = Validate(builder);
        var readerWriter = model.FindEntityType(typeof(A))!.FindProperty(nameof(A.P0))!.GetTypeMapping().JsonValueReaderWriter!;
        Assert.Equal("\"42\"", readerWriter.ToJsonString(42, context: null));
        Assert.Equal(42, readerWriter.FromJsonString("\"42\""));
    }

    [Fact]
    public virtual void Passes_on_valid_model()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>();

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Owned_collection_annotated_as_nullable_is_not_configured_as_nullable()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<NullableItemsOwner>().OwnsMany(o => o.Items);

        var model = Validate(modelBuilder);

        // Only relational providers configure owned collections annotated as nullable as nullable
        Assert.True(model.FindEntityType(typeof(NullableItemsOwner))!.FindNavigation(nameof(NullableItemsOwner.Items))!.ForeignKey.IsRequiredDependent);
    }

    [Fact]
    public virtual void Detects_nullable_owned_collection_navigation()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>(b =>
        {
            b.OwnsMany(c => c.Orders, ob => ob.Ignore(o => o.Customer));
            b.Navigation(c => c.Orders).IsRequired(false);
        });

        VerifyError(
            CosmosStrings.NullableCollectionNavigationNotSupported(nameof(Customer.Orders), nameof(Customer)),
            modelBuilder);
    }

    [Fact]
    public virtual void Passes_on_valid_keyless_entity_type()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>().HasPartitionKey(c => c.PartitionId).HasNoKey();

        var model = Validate(modelBuilder);

        Assert.Empty(model.FindEntityType(typeof(Customer))!.GetKeys());
    }

    [Fact]
    public virtual void Detects_missing_id_property()
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        modelBuilder.Entity<Order>(b =>
        {
            b.Property(o => o.Id);
            b.HasKey(o => o.Id);
            b.Ignore(o => o.PartitionId);
            b.Ignore(o => o.Customer);
            b.Ignore(o => o.OrderDetails);
            b.Ignore(o => o.Products);
        });

        VerifyError(CosmosStrings.NoIdProperty(nameof(Order)), modelBuilder);
    }

    [Fact]
    public virtual void Detects_non_string_id_property()
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        modelBuilder.Entity<Order>(b =>
        {
            b.Property(o => o.Id);
            b.HasKey(o => o.Id);
            b.Property<int>("id");
            b.HasKey("id");
            b.Ignore(o => o.PartitionId);
            b.Ignore(o => o.Customer);
            b.Ignore(o => o.OrderDetails);
            b.Ignore(o => o.Products);
        });

        VerifyError(CosmosStrings.IdNonStringStoreType("id", nameof(Order), "int"), modelBuilder);
    }

    [Fact]
    public virtual void Passes_on_valid_partition_keys()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>().ToContainer("Orders").HasPartitionKey(c => c.PartitionId)
            .HasAnalyticalStoreTimeToLive(-1)
            .HasDefaultTimeToLive(100)
            .HasAutoscaleThroughput(200);
        modelBuilder.Entity<Order>().ToContainer("Orders").HasPartitionKey(o => o.PartitionId)
            .Property(o => o.PartitionId).HasConversion<string>();

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Passes_PK_partition_key()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Order>(b =>
        {
            b.HasKey(o => o.PartitionId);
            b.Ignore(o => o.Customer);
            b.Ignore(o => o.OrderDetails);
            b.Ignore(o => o.Products);
        });

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Detects_missing_partition_key_property()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>();
        modelBuilder.Entity<Order>().HasPartitionKey("PartitionKey");

        VerifyError(CosmosStrings.PartitionKeyMissingProperty(nameof(Order), "PartitionKey"), modelBuilder);
    }

    [Fact]
    public virtual void Detects_missing_partition_key_on_first_type()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>().ToContainer("Orders");
        modelBuilder.Entity<Order>().ToContainer("Orders").HasPartitionKey(c => c.PartitionId);

        VerifyError(CosmosStrings.NoPartitionKey(nameof(Customer), "", nameof(Order), "PartitionId", "Orders"), modelBuilder);
    }

    [Fact] // Issue #34176
    public virtual void Partition_keys_do_not_need_to_be_explicitly_configured_on_non_root_types()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<A>().HasPartitionKey(e => e.P0).ToContainer("As");
        modelBuilder.Entity<B>().HasPartitionKey(e => e.P0).ToContainer("As");
        modelBuilder.Entity<C>();
        modelBuilder.Entity<D>();
        modelBuilder.Entity<F>();

        Validate(modelBuilder);
    }

    [Fact] // Issue #34176
    public virtual void Partition_keys_can_only_be_defined_on_the_root_of_a_hierarchy()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<A>(b =>
        {
            b.HasPartitionKey(e => e.P0);
            b.ToContainer("As");
            b.HasKey(e => new { e.P0, e.P1 });
        });

        modelBuilder.Entity<B>().HasPartitionKey(e => e.P0).ToContainer("As");
        modelBuilder.Entity<C>().ToContainer("As");
        modelBuilder.Entity<D>().HasPartitionKey(e => e.P1).ToContainer("As");
        modelBuilder.Entity<F>().ToContainer("As");

        VerifyError(CosmosStrings.PartitionKeyNotOnRoot(nameof(D), nameof(A)), modelBuilder);
    }

    [Fact] // Issue #34176
    public virtual void Container_does_not_need_to_be_explicitly_configured_on_non_root_types()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<A>().HasPartitionKey(e => e.P0).ToContainer("As");
        modelBuilder.Entity<B>().HasPartitionKey(e => e.P0).ToContainer("As");
        modelBuilder.Entity<C>();
        modelBuilder.Entity<D>();
        modelBuilder.Entity<F>();

        Validate(modelBuilder);
    }

    [Fact] // Issue #34176
    public virtual void Container_can_only_be_defined_on_the_root_of_a_hierarchy()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<A>().HasPartitionKey(e => e.P0).ToContainer("As");
        modelBuilder.Entity<B>().HasPartitionKey(e => e.P0).ToContainer("As");
        modelBuilder.Entity<C>();
        modelBuilder.Entity<D>().ToContainer("Ds");
        modelBuilder.Entity<F>();

        VerifyError(CosmosStrings.ContainerNotOnRoot(nameof(D), nameof(A)), modelBuilder);
    }

    [Fact]
    public virtual void Detects_missing_partition_keys_one_last_type()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>().ToContainer("Orders").HasPartitionKey(c => c.PartitionId);
        modelBuilder.Entity<Order>().ToContainer("Orders");

        VerifyError(CosmosStrings.NoPartitionKey(nameof(Customer), "PartitionId", nameof(Order), "", "Orders"), modelBuilder);
    }

    [Fact]
    public virtual void Detects_missing_partition_key_properties_composite_less_first()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>().ToContainer("Orders").HasPartitionKey(c => new
        {
            c.PartitionId,
            c.Id,
            c.Name
        });
        modelBuilder.Entity<Order>().ToContainer("Orders").HasPartitionKey(c => new { c.PartitionId, c.Id });

        VerifyError(
            CosmosStrings.NoPartitionKey(nameof(Customer), "PartitionId,Id,Name", nameof(Order), "PartitionId,Id", "Orders"), modelBuilder);
    }

    [Fact]
    public virtual void Detects_missing_partition_key_properties_composite_less_last()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>().ToContainer("Orders").HasPartitionKey(c => new { c.PartitionId });
        modelBuilder.Entity<Order>().ToContainer("Orders").HasPartitionKey(c => new { c.PartitionId, c.Id });

        VerifyError(CosmosStrings.NoPartitionKey(nameof(Customer), "PartitionId", nameof(Order), "PartitionId,Id", "Orders"), modelBuilder);
    }

    [Fact]
    public virtual void Detects_missing_partition_key_properties_composite_three()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>().ToContainer("Orders").HasPartitionKey(c => new { c.PartitionId, c.Id });
        modelBuilder.Entity<Order>().ToContainer("Orders").HasPartitionKey(c => new { c.PartitionId, c.Id });
        modelBuilder.Entity<OrderProduct>(b =>
        {
            b.HasKey(e => e.OrderId);
            b.ToContainer("Orders").HasPartitionKey(c => new { c.OrderId });
        });

        VerifyError(
            CosmosStrings.NoPartitionKey(nameof(Customer), "PartitionId,Id", nameof(OrderProduct), "OrderId", "Orders"), modelBuilder);
    }

    [Fact]
    public virtual void Detects_partition_keys_mapped_to_different_properties()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>().ToContainer("Orders").HasPartitionKey(c => c.PartitionId)
            .Property(c => c.PartitionId).ToJsonProperty("pk");
        modelBuilder.Entity<Order>().ToContainer("Orders").HasPartitionKey(c => c.PartitionId);

        VerifyError(
            CosmosStrings.PartitionKeyStoreNameMismatch(
                nameof(Customer.PartitionId), nameof(Customer), "pk", nameof(Order.PartitionId), nameof(Order),
                nameof(Order.PartitionId)), modelBuilder);
    }

    [Fact]
    public virtual void Detects_partition_key_of_different_type()
    {
        var modelBuilder = TestHelpers.CreateConventionBuilder(
            CreateModelLogger(),
            CreateValidationLogger(),
            configurationBuilder => configurationBuilder.RemoveAllConventions());

        modelBuilder.Entity<Customer>(b =>
        {
            b.ToContainer("Orders");
            b.Property(e => e.Id).HasConversion<string>().ToJsonProperty("id");
            b.Ignore(e => e.Name);
            b.Ignore(e => e.PartitionId);
            b.Ignore(e => e.Orders);
            b.Property<double[]>("foo");
            b.HasPartitionKey("foo");
            b.HasKey(e => e.Id);
        });

        VerifyError(CosmosStrings.PartitionKeyBadStoreType("foo", nameof(Customer), "double[]"), modelBuilder);
    }

    [Fact]
    public virtual void Detects_conflicting_IsDiscriminatorMappingCompleteMismatch()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>().ToContainer("Orders")
            .Metadata.SetDiscriminatorMappingComplete(true);
        modelBuilder.Entity<Order>().ToContainer("Orders")
            .Metadata.SetDiscriminatorMappingComplete(false);

        VerifyError(
            CosmosStrings.IsDiscriminatorMappingCompleteMismatch(true, nameof(Customer), nameof(Order), false, "Orders"), modelBuilder);
    }

    [Fact]
    public virtual void Detects_conflicting_analytical_ttl()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>().ToContainer("Orders")
            .HasAnalyticalStoreTimeToLive(-1);
        modelBuilder.Entity<Order>().ToContainer("Orders")
            .HasAnalyticalStoreTimeToLive(60);

        VerifyError(CosmosStrings.AnalyticalTTLMismatch(-1, nameof(Customer), nameof(Order), 60, "Orders"), modelBuilder);
    }

    [Fact]
    public virtual void Detects_conflicting_default_ttl()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>().ToContainer("Orders")
            .HasDefaultTimeToLive(100);
        modelBuilder.Entity<Order>().ToContainer("Orders")
            .HasDefaultTimeToLive(60);

        VerifyError(CosmosStrings.DefaultTTLMismatch(100, nameof(Customer), nameof(Order), 60, "Orders"), modelBuilder);
    }

    [Fact]
    public virtual void Detects_conflicting_throughput()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>().ToContainer("Orders")
            .HasAutoscaleThroughput(200);
        modelBuilder.Entity<Order>().ToContainer("Orders")
            .HasAutoscaleThroughput(60);

        VerifyError(CosmosStrings.ThroughputMismatch(200, nameof(Customer), nameof(Order), 60, "Orders"), modelBuilder);
    }

    [Fact]
    public virtual void Detects_conflicting_throughput_type()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>().ToContainer("Orders")
            .HasManualThroughput(200);
        modelBuilder.Entity<Order>().ToContainer("Orders")
            .HasAutoscaleThroughput(200);

        VerifyError(CosmosStrings.ThroughputTypeMismatch(nameof(Customer), nameof(Order), "Orders"), modelBuilder);
    }

    [Fact]
    public virtual void Detects_properties_mapped_to_same_property()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>();
        modelBuilder.Entity<Order>(ob =>
        {
            ob.Property(o => o.Id).ToJsonProperty("Details");
            ob.Property(o => o.PartitionId).ToJsonProperty("Details");
        });

        VerifyError(
            CosmosStrings.JsonPropertyCollision(
                nameof(Order.PartitionId), nameof(Order.Id), nameof(Order), "Details"), modelBuilder);
    }

    [Fact]
    public virtual void Detects_property_and_embedded_type_mapped_to_same_property()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>();
        modelBuilder.Entity<Order>(ob =>
        {
            ob.Property(o => o.PartitionId).ToJsonProperty("Details");
            ob.OwnsOne(o => o.OrderDetails).ToJsonProperty("Details");
        });

        VerifyError(
            CosmosStrings.JsonPropertyCollision(
                nameof(Order.OrderDetails), nameof(Order.PartitionId), nameof(Order), "Details"), modelBuilder);
    }

    [Fact]
    public virtual void Detects_owned_type_mapped_to_a_container()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>();
        modelBuilder.Entity<Order>(ob => ob.OwnsOne(
            o => o.OrderDetails, b => b.Property<string>(CosmosJsonIdConvention.DefaultIdPropertyName)
                .ToJsonProperty(CosmosJsonIdConvention.IdPropertyJsonName)));

        modelBuilder.Model
            .GetEntityTypes()
            .Single(e => e.ClrType == typeof(OrderDetails))
            .SetContainer("Details");

        VerifyError(
            CosmosStrings.OwnedTypeDifferentContainer(
                nameof(OrderDetails), nameof(Order), "Details"), modelBuilder);
    }

    [Fact]
    public virtual void Detects_conflicting_containing_property()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>().ToContainer("Orders");
        modelBuilder.Entity<Order>().ToContainer("Orders").Metadata.SetContainingPropertyName("Prop");

        VerifyError(CosmosStrings.ContainerContainingPropertyConflict(nameof(Order), "Orders", "Prop"), modelBuilder);
    }

    [Fact]
    public virtual void Passes_on_composite_index_with_descending()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>(b => b.HasIndex(e => new { e.Name, e.OtherName }).IsDescending(false, true));

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Passes_on_single_property_index()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>(b => b.HasIndex(e => e.Name));

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Passes_on_global_indexing_with_exceptions()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>(b => b.HasAutomaticIndexing()
            .Except("/Notes/?")
            .Except("/OtherName/?"));

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Passes_on_automatic_indexing_with_explicit_index()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>(b =>
        {
            b.HasAutomaticIndexing();
            b.HasIndex(e => e.Name);
        });

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Passes_on_global_indexing_with_vector_index()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<EntityWithVectorInComplexType>(b =>
        {
            b.HasAutomaticIndexing();
            b.ComplexProperty(e => e.Details, cb => cb.Property(d => d.Embedding));
            b.HasIndex("Details.Embedding").IsVectorIndex(VectorIndexType.Flat);
        });

        var entityType = modelBuilder.Model.FindEntityType(typeof(EntityWithVectorInComplexType))!;
        var complexType = entityType.FindComplexProperty(nameof(EntityWithVectorInComplexType.Details))!.ComplexType;
        var embeddingProperty = complexType.FindProperty(nameof(EmbeddingDetails.Embedding))!;
        embeddingProperty.SetVectorDistanceFunction(DistanceFunction.Cosine);
        embeddingProperty.SetVectorDimensions(8);

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Detects_inconsistent_global_indexing_across_container()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>(b =>
        {
            b.ToContainer("Shared");
            b.HasAutomaticIndexing();
        });
        modelBuilder.Entity<Order>(b =>
        {
            b.ToContainer("Shared");
            b.HasAutomaticIndexing(false);
        });

        VerifyError(
            CosmosStrings.InconsistentAutomaticIndexingEnabled("Shared", nameof(Customer), nameof(Order)),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_inconsistent_global_indexing_excludes_across_container()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>(b =>
        {
            b.ToContainer("Shared");
            b.HasAutomaticIndexing().Except("/Notes/?");
        });
        modelBuilder.Entity<Order>(b =>
        {
            b.ToContainer("Shared");
            b.HasAutomaticIndexing().Except("/Other/?");
        });

        VerifyError(
            CosmosStrings.InconsistentAutomaticIndexing("Shared", nameof(Customer), nameof(Order)),
            modelBuilder);
    }

    [Fact]
    public virtual void Passes_on_different_exceptions_when_automatic_indexing_disabled_across_container()
    {
        // Exceptions only affect the indexing policy when automatic indexing is enabled, so differing exception lists
        // are not a conflict when it is disabled for the container.
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>(b =>
        {
            b.ToContainer("Shared");
            b.HasAutomaticIndexing(enabled: false);
            b.Metadata.SetAutomaticIndexingExceptions(["/Notes/?"]);
        });
        modelBuilder.Entity<Order>(b =>
        {
            b.ToContainer("Shared");
            b.HasAutomaticIndexing(enabled: false);
            b.Metadata.SetAutomaticIndexingExceptions(["/Other/?"]);
        });

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Detects_index_on_owned_type()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<EntityWithOwnedIndexed>(b => b.OwnsOne(e => e.Owned, ob => ob.HasIndex(o => o.Note)));

        VerifyError(
            CosmosStrings.IndexOnOwnedType(
                "Note",
                nameof(OwnedNoteHolder),
                nameof(EntityWithOwnedIndexed)),
            modelBuilder);
    }

    [Fact]
    public virtual void Passes_on_composite_index_with_automatic_indexing()
    {
        // Composite indexes are additive and should not conflict with HasAutomaticIndexing().
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>(b =>
        {
            b.HasAutomaticIndexing();
            b.HasIndex(e => new { e.Name, e.OtherName });
        });

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Passes_on_automatic_indexing_disabled()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>(b => b.HasAutomaticIndexing(enabled: false));

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Passes_on_automatic_indexing_disabled_with_explicit_index()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>(b =>
        {
            b.HasAutomaticIndexing(enabled: false);
            b.HasIndex(e => e.Name);
        });

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Detects_inconsistent_automatic_indexing_enabled_across_container()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>(b =>
        {
            b.ToContainer("Shared");
            b.HasAutomaticIndexing();
        });
        modelBuilder.Entity<Order>(b =>
        {
            b.ToContainer("Shared");
            b.HasAutomaticIndexing(enabled: false);
        });

        VerifyError(
            CosmosStrings.InconsistentAutomaticIndexingEnabled("Shared", nameof(Customer), nameof(Order)),
            modelBuilder);
    }

    [Fact]
    public virtual void Set_automatic_indexing_throws_on_derived_type()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>();
        modelBuilder.Entity<SpecialCustomer>(b => b.HasBaseType<Customer>());

        var derived = modelBuilder.Model.FindEntityType(typeof(SpecialCustomer))!;
        var rootName = derived.GetRootType().DisplayName();

        derived.SetAutomaticIndexingEnabled(false);

        VerifyError(
            CosmosStrings.AutomaticIndexingNotOnRoot(derived.DisplayName(), rootName),
            modelBuilder);
    }

    [Fact]
    public virtual void Passes_on_vector_index_on_owned_type()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<EntityWithOwnedVector>(b =>
            b.OwnsOne(
                e => e.Owned, ob =>
                {
                    ob.HasIndex(o => o.Vector).IsVectorIndex(VectorIndexType.Flat);
                    ob.Property(o => o.Vector).IsVectorProperty(DistanceFunction.Cosine, 8);
                }));

        Validate(modelBuilder);
    }

    private class EntityWithOwnedVector
    {
        public string Id { get; set; } = null!;
        public OwnedVectorHolder Owned { get; set; } = null!;
    }

    private class OwnedVectorHolder
    {
        public ReadOnlyMemory<float> Vector { get; set; }
    }

    private class EntityWithOwnedIndexed
    {
        public string Id { get; set; } = null!;
        public OwnedNoteHolder Owned { get; set; } = null!;
    }

    private class OwnedNoteHolder
    {
        public string Note { get; set; } = null!;
    }

    [Fact]
    public virtual void Detects_missing_discriminator()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>().ToContainer("Orders").HasNoDiscriminator();
        modelBuilder.Entity<Order>().ToContainer("Orders");

        VerifyError(CosmosStrings.NoDiscriminatorProperty(nameof(Customer), "Orders"), modelBuilder);
    }

    [Fact]
    public virtual void Detects_missing_discriminator_value()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>().ToContainer("Orders").HasDiscriminator().HasValue(null);
        modelBuilder.Entity<Order>().ToContainer("Orders");

        VerifyError(CoreStrings.NoDiscriminatorValue(nameof(Customer)), modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_discriminator_values()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>().ToContainer("Orders").HasDiscriminator().HasValue("type");
        modelBuilder.Entity<Order>().ToContainer("Orders").HasDiscriminator().HasValue("type");

        VerifyError(
            CosmosStrings.DuplicateDiscriminatorValue(nameof(Order), "type", nameof(Customer), "Orders"), modelBuilder);
    }

    [Fact]
    public virtual void Passes_on_valid_concurrency_token()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>()
            .ToContainer("Orders")
            .Property<string>("_etag")
            .IsConcurrencyToken();
    }

    [Fact]
    public virtual void Detects_invalid_concurrency_token()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>()
            .ToContainer("Orders")
            .Property<string>("_not_etag")
            .IsConcurrencyToken();

        VerifyError(CosmosStrings.NonETagConcurrencyToken(nameof(Customer), "_not_etag"), modelBuilder);
    }

    [Fact]
    public virtual void Detects_nonString_concurrency_token()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>()
            .ToContainer("Orders")
            .Property<int>("_etag")
            .IsConcurrencyToken();

        VerifyError(CosmosStrings.ETagNonStringStoreType("_etag", nameof(Customer), "int"), modelBuilder);
    }

    [Fact]
    public virtual void Detects_full_text_index_without_full_text_property()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>(b => b.HasIndex(e => e.Name).IsFullTextIndex());

        VerifyError(
            CosmosStrings.FullTextIndexOnNonFullTextProperty(
                nameof(Customer),
                nameof(Customer.Name),
                nameof(CosmosPropertyBuilderExtensions.EnableFullTextSearch)),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_vector_index_on_non_vector_property()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>(b => b.HasIndex(e => e.Name).IsVectorIndex(VectorIndexType.Flat));

        VerifyError(CosmosStrings.VectorIndexOnNonVector(nameof(Customer), "Name"), modelBuilder);
    }

    [Fact]
    public virtual void Detects_vector_property_with_unknown_data_type()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<NonVector>(b => b.Property(e => e.Vector).IsVectorProperty(DistanceFunction.Cosine, dimensions: 10));

        VerifyError(CosmosStrings.BadVectorDataType("double[]"), modelBuilder);
    }

    private class NonVector
    {
        public Guid Id { get; set; }
        public double[] Vector { get; set; } = null!;
    }

    [Fact]
    public virtual void Detects_unmappable_property()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<RememberMyName<Memory<float>>>().ToContainer("Orders");

        VerifyError(
            CoreStrings.PropertyNotAdded(
                typeof(RememberMyName<Memory<float>>).ShortDisplayName(),
                nameof(RememberMyName<float>.ForgetMeNot),
                typeof(Memory<float>).ShortDisplayName()), modelBuilder);
    }

    [Fact]
    public virtual void Detects_unmappable_list_property()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<RememberMyName<Memory<float>[]>>().ToContainer("Orders");

        VerifyError(
            CoreStrings.PropertyNotAdded(
                typeof(RememberMyName<Memory<float>[]>).ShortDisplayName(),
                nameof(RememberMyName<float>.ForgetMeNot),
                typeof(Memory<float>[]).ShortDisplayName()), modelBuilder);
    }

    [Fact]
    public virtual void Detects_complex_type_collection()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<EntityWithComplexTypeCollection>(b => b.ComplexCollection(e => e.ComplexTypes));

        Validate(modelBuilder);
    }

    private class EntityWithComplexTypeCollection
    {
        public string Id { get; set; } = null!;
        public List<ComplexTypeInCollection> ComplexTypes { get; set; } = null!;
    }

    private class ComplexTypeInCollection
    {
        public string Value { get; set; } = null!;
    }

    [Fact]
    public virtual void Passes_on_vector_index_on_complex_type_property()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<EntityWithVectorInComplexType>(b =>
        {
            b.ComplexProperty(e => e.Details, cb => cb.Property(d => d.Embedding));
            b.HasIndex("Details.Embedding").IsVectorIndex(VectorIndexType.Flat);
        });

        var entityType = modelBuilder.Model.FindEntityType(typeof(EntityWithVectorInComplexType))!;
        var complexType = entityType.FindComplexProperty(nameof(EntityWithVectorInComplexType.Details))!.ComplexType;
        var embeddingProperty = complexType.FindProperty(nameof(EmbeddingDetails.Embedding))!;
        embeddingProperty.SetVectorDistanceFunction(DistanceFunction.Cosine);
        embeddingProperty.SetVectorDimensions(128);

        Validate(modelBuilder);
    }

    private class EntityWithVectorInComplexType
    {
        public string Id { get; set; } = null!;
        public EmbeddingDetails Details { get; set; } = null!;
    }

    private class EmbeddingDetails
    {
        public ReadOnlyMemory<float> Embedding { get; set; }
    }

    [Fact]
    public virtual void Passes_on_vector_index_through_complex_collection()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<EntityWithVectorsInComplexCollection>(b =>
        {
            b.ComplexCollection(e => e.Items, cb => cb.Property(d => d.Embedding));
            b.HasIndex("Items[].Embedding").IsVectorIndex(VectorIndexType.Flat);
        });

        var entityType = modelBuilder.Model.FindEntityType(typeof(EntityWithVectorsInComplexCollection))!;
        var complexType = entityType.FindComplexProperty(nameof(EntityWithVectorsInComplexCollection.Items))!.ComplexType;
        var embeddingProperty = complexType.FindProperty(nameof(EmbeddingDetails.Embedding))!;
        embeddingProperty.SetVectorDistanceFunction(DistanceFunction.Cosine);
        embeddingProperty.SetVectorDimensions(128);

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Passes_on_full_text_index_through_complex_collection()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<EntityWithStringsInComplexCollection>(b =>
        {
            b.ComplexCollection(e => e.Items, cb => cb.Property(d => d.Description));
            b.HasIndex("Items[].Description").IsFullTextIndex();
        });

        var entityType = modelBuilder.Model.FindEntityType(typeof(EntityWithStringsInComplexCollection))!;
        var complexType = entityType.FindComplexProperty(nameof(EntityWithStringsInComplexCollection.Items))!.ComplexType;
        complexType.FindProperty(nameof(DescriptionItem.Description))!.SetIsFullTextSearchEnabled(true);

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Passes_on_composite_index_through_complex_collection()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<EntityWithStringsInComplexCollection>(b =>
        {
            b.ComplexCollection(e => e.Items, cb => cb.Property(d => d.Description));
            b.HasIndex("Items[].Description", "Id");
        });

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Detects_vector_index_on_non_vector_property_in_complex_collection()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<EntityWithStringsInComplexCollection>(b =>
        {
            b.ComplexCollection(e => e.Items, cb => cb.Property(d => d.Description));
            b.HasIndex("Items[].Description").IsVectorIndex(VectorIndexType.Flat);
        });

        VerifyError(
            CosmosStrings.VectorIndexOnNonVector(nameof(EntityWithStringsInComplexCollection), "Description"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_full_text_index_on_non_enabled_property_in_complex_collection()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<EntityWithStringsInComplexCollection>(b =>
        {
            b.ComplexCollection(e => e.Items, cb => cb.Property(d => d.Description));
            b.HasIndex("Items[].Description").IsFullTextIndex();
        });

        VerifyError(
            CosmosStrings.FullTextIndexOnNonFullTextProperty(
                nameof(EntityWithStringsInComplexCollection),
                "Description",
                nameof(CosmosPropertyBuilderExtensions.EnableFullTextSearch)),
            modelBuilder);
    }

    private class EntityWithVectorsInComplexCollection
    {
        public string Id { get; set; } = null!;
        public List<EmbeddingDetails> Items { get; set; } = null!;
    }

    private class EntityWithStringsInComplexCollection
    {
        public string Id { get; set; } = null!;
        public List<DescriptionItem> Items { get; set; } = null!;
    }

    private class DescriptionItem
    {
        public string Description { get; set; } = null!;
    }

    [Fact]
    public virtual void Detects_trigger_on_derived_type()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>();
        modelBuilder.Entity<SpecialCustomer>().HasTrigger("TestTrigger", TriggerType.Pre, TriggerOperation.Create);

        VerifyError(
            CosmosStrings.TriggerOnDerivedType("TestTrigger", nameof(SpecialCustomer), nameof(Customer)),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_trigger_without_type()
    {
        var modelBuilder = CreateConventionModelBuilder();
        var entityType = modelBuilder.Entity<Customer>().Metadata;

        entityType.AddTrigger("TestTrigger");

        VerifyError(
            CosmosStrings.TriggerMissingType("TestTrigger", nameof(Customer)),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_trigger_missing_operation()
    {
        var modelBuilder = CreateConventionModelBuilder();
        var entityType = modelBuilder.Entity<Customer>().Metadata;

        var trigger = entityType.AddTrigger("TestTrigger");
        trigger.SetTriggerType(TriggerType.Pre);

        VerifyError(
            CosmosStrings.TriggerMissingOperation("TestTrigger", nameof(Customer)),
            modelBuilder);
    }

    [Fact]
    public virtual void Passes_with_valid_triggers()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>()
            .HasTrigger("PreTrigger", TriggerType.Pre, TriggerOperation.Create);
        modelBuilder.Entity<Customer>()
            .HasTrigger("PostTrigger", TriggerType.Post, TriggerOperation.Replace);

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Detects_cosmos_property_not_auto_loaded()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<Customer>(eb =>
        {
            eb.Property(e => e.Name);
            eb.Property(e => e.PartitionId);
        });

        var model = modelBuilder.Model;
        var property = model.FindEntityType(typeof(Customer))!.FindProperty(nameof(Customer.Name))!;
        property.IsAutoLoaded = false;

        VerifyError(
            CosmosStrings.AutoLoadedCosmosProperty(nameof(Customer.Name), nameof(Customer)),
            modelBuilder);
    }

    protected class SpecialCustomer : Customer
    {
        public string SpecialProperty { get; set; } = null!;
    }

    private class RememberMyName<T>
    {
        public string Id { get; set; } = null!;
        public T ForgetMeNot { get; set; } = default!;
    }

    protected override TestHelpers TestHelpers
        => CosmosTestHelpers.Instance;

    protected class NullableItemsOwner
    {
        public int Id { get; set; }
        public List<NullableItemsElement>? Items { get; set; }
    }

    protected class NullableItemsElement
    {
        public string? Name { get; set; }
    }
}
