// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using Microsoft.EntityFrameworkCore.Query.Internal;
using Microsoft.EntityFrameworkCore.Storage.Json;
using Microsoft.EntityFrameworkCore.TestModels;

// ReSharper disable UnusedMember.Local
// ReSharper disable UnusedAutoPropertyAccessor.Local
// ReSharper disable MemberHidesStaticFromOuterClass
// ReSharper disable InconsistentNaming
namespace Microsoft.EntityFrameworkCore.ChangeTracking.Internal;

public class ChangeDetectorTest
{
    [Theory]
    [InlineData(false, 0)]
    [InlineData(false, 1)]
    [InlineData(false, 2)]
    [InlineData(true, 0)]
    [InlineData(true, 1)]
    [InlineData(true, 2)]
    public void Shared_complex_foreign_key_property_fixes_up_all_relationships(bool nestedStruct, int changeMethod)
    {
        var modelBuilder = InMemoryTestHelpers.Instance.CreateConventionBuilder();
        modelBuilder.Entity<SharedForeignKeyPrincipal>();
        modelBuilder.Entity<SharedForeignKeyOtherPrincipal>();
        modelBuilder.Entity<SharedForeignKeyDependent>(b =>
        {
            var link = b.ComplexProperty(d => d.Link);
            if (nestedStruct)
            {
                link.ComplexProperty(v => v.Nested);
            }
            else
            {
                link.Ignore(v => v.Nested);
            }

            var propertyName = nestedStruct ? "Link.Nested.Value" : "Link.Value";
            b.HasOne(d => d.FirstPrincipal).WithMany().HasForeignKey(propertyName);
            b.HasOne(d => d.SecondPrincipal).WithMany().HasForeignKey(propertyName);
        });
        var contextServices = InMemoryTestHelpers.Instance.CreateContextServices(modelBuilder.FinalizeModel());
        var stateManager = contextServices.GetRequiredService<IStateManager>();
        var changeDetector = contextServices.GetRequiredService<IChangeDetector>();
        var oldPrincipal = new SharedForeignKeyPrincipal { Id = 1 };
        var newPrincipal = new SharedForeignKeyPrincipal { Id = 2 };
        var oldOtherPrincipal = new SharedForeignKeyOtherPrincipal { Id = 1 };
        var newOtherPrincipal = new SharedForeignKeyOtherPrincipal { Id = 2 };
        stateManager.GetOrCreateEntry(oldPrincipal).SetEntityState(EntityState.Unchanged);
        stateManager.GetOrCreateEntry(newPrincipal).SetEntityState(EntityState.Unchanged);
        stateManager.GetOrCreateEntry(oldOtherPrincipal).SetEntityState(EntityState.Unchanged);
        stateManager.GetOrCreateEntry(newOtherPrincipal).SetEntityState(EntityState.Unchanged);
        var dependent = new SharedForeignKeyDependent
        {
            Id = 3,
            Link = new SharedForeignKeyValue { Value = 1, Nested = new SharedForeignKeyStruct { Value = 1 } }
        };
        var entry = stateManager.GetOrCreateEntry(dependent);
        entry.SetEntityState(EntityState.Unchanged);
        Assert.Same(oldPrincipal, dependent.FirstPrincipal);
        Assert.Same(oldOtherPrincipal, dependent.SecondPrincipal);
        var property = Assert.Single(
            entry.EntityType.FindNavigation(nameof(SharedForeignKeyDependent.FirstPrincipal))!.ForeignKey.Properties);
        Assert.Same(
            property,
            Assert.Single(entry.EntityType.FindNavigation(nameof(SharedForeignKeyDependent.SecondPrincipal))!.ForeignKey.Properties));

        if (changeMethod == 2)
        {
            entry[property] = 2;
        }
        else if (changeMethod == 1)
        {
            dependent.FirstPrincipal = newPrincipal;
            changeDetector.DetectChanges(entry);
        }
        else
        {
            if (nestedStruct)
            {
                dependent.Link.Nested = new SharedForeignKeyStruct { Value = 2 };
            }
            else
            {
                dependent.Link.Value = 2;
            }

            changeDetector.DetectChanges(stateManager);
        }

        Assert.Same(newPrincipal, dependent.FirstPrincipal);
        Assert.Same(newOtherPrincipal, dependent.SecondPrincipal);
        Assert.Equal(EntityState.Modified, entry.EntityState);
        Assert.True(entry.IsModified(property));
        Assert.Equal(2, entry.GetRelationshipSnapshotValue(property));
    }

    private class SharedForeignKeyPrincipal
    {
        public int Id { get; set; }
    }

    private class SharedForeignKeyOtherPrincipal
    {
        public int Id { get; set; }
    }

    private class SharedForeignKeyDependent
    {
        public int Id { get; set; }
        public SharedForeignKeyValue Link { get; set; } = null!;
        public SharedForeignKeyPrincipal FirstPrincipal { get; set; } = null!;
        public SharedForeignKeyOtherPrincipal SecondPrincipal { get; set; } = null!;
    }

    private class SharedForeignKeyValue
    {
        public int Value { get; set; }
        public SharedForeignKeyStruct Nested { get; set; }
    }

    private struct SharedForeignKeyStruct
    {
        public int Value { get; set; }
    }

    [Fact]
    public void PropertyChanging_does_not_snapshot_if_eager_snapshots_are_in_use()
    {
        var contextServices = InMemoryTestHelpers.Instance.CreateContextServices(BuildModel());
        var entry = CreateInternalEntry<Product>(contextServices);

        Assert.True(entry.EntityType.UseEagerSnapshots());
        Assert.False(entry.HasRelationshipSnapshot);

        contextServices
            .GetRequiredService<IChangeDetector>()
            .PropertyChanging(entry, entry.EntityType.FindProperty("DependentId")!);

        Assert.False(entry.HasRelationshipSnapshot);
    }

    [Fact]
    public void PropertyChanging_snapshots_original_and_FK_value_if_lazy_snapshots_are_in_use()
    {
        var contextServices = InMemoryTestHelpers.Instance.CreateContextServices(BuildNotifyingModel());
        var entity = new NotifyingProduct { DependentId = 77 };
        var entry = CreateInternalEntry(contextServices, entity);
        entry.SetEntityState(EntityState.Unchanged);

        Assert.False(entry.EntityType.UseEagerSnapshots());
        Assert.False(entry.HasRelationshipSnapshot);

        var property = entry.EntityType.FindProperty("DependentId")!;

        contextServices
            .GetRequiredService<IChangeDetector>()
            .PropertyChanging(entry, property);

        Assert.True(entry.HasRelationshipSnapshot);

        Assert.Equal(77, entry.GetRelationshipSnapshotValue(property));
        Assert.Equal(77, entry.GetOriginalValue(property));
        Assert.Equal(77, entry.GetCurrentValue(property));

        entity.DependentId = 777;

        Assert.Equal(777, entry.GetRelationshipSnapshotValue(property)); // Because is now changed
        Assert.Equal(77, entry.GetOriginalValue(property));
        Assert.Equal(777, entry.GetCurrentValue(property));
    }

    [Fact]
    public void PropertyChanging_does_not_snapshot_original_values_for_properties_with_no_original_value_tracking()
    {
        var contextServices = InMemoryTestHelpers.Instance.CreateContextServices(BuildNotifyingModel());
        var entity = new NotifyingProduct { Name = "Cheese" };
        var entry = CreateInternalEntry(contextServices, entity);

        Assert.False(entry.EntityType.UseEagerSnapshots());

        var property = entry.EntityType.FindProperty("Name")!;

        contextServices
            .GetRequiredService<IChangeDetector>()
            .PropertyChanging(entry, property);

        Assert.Equal("Cheese", entry.GetRelationshipSnapshotValue(property));
        Assert.Equal("Cheese", entry.GetCurrentValue(property));

        entity.Name = "Pickle";

        Assert.Equal("Pickle", entry.GetRelationshipSnapshotValue(property));
        Assert.Equal("Pickle", entry.GetCurrentValue(property));
    }

    [Fact]
    public void PropertyChanging_snapshots_reference_navigations_if_lazy_snapshots_are_in_use()
    {
        var contextServices = InMemoryTestHelpers.Instance.CreateContextServices(BuildNotifyingModel());
        var category = new NotifyingCategory();
        var entity = new NotifyingProduct { Category = category };
        var entry = CreateInternalEntry(contextServices, entity);
        entry.SetEntityState(EntityState.Added);

        Assert.False(entry.EntityType.UseEagerSnapshots());
        Assert.False(entry.HasRelationshipSnapshot);

        var navigation = entry.EntityType.FindNavigation("Category")!;

        contextServices
            .GetRequiredService<IChangeDetector>()
            .PropertyChanging(entry, navigation);

        Assert.True(entry.HasRelationshipSnapshot);

        Assert.Same(category, entry.GetRelationshipSnapshotValue(navigation));
        Assert.Same(category, entry.GetCurrentValue(navigation));

        var newCategory = new NotifyingCategory { Id = 7, PrincipalId = 11 };
        entity.Category = newCategory;

        Assert.Same(newCategory, entry.GetRelationshipSnapshotValue(navigation));
        Assert.NotSame(category, entry.GetCurrentValue(navigation));
    }

    [Fact]
    public void PropertyChanging_snapshots_PK_for_relationships_if_lazy_snapshots_are_in_use()
    {
        var contextServices = InMemoryTestHelpers.Instance.CreateContextServices(BuildNotifyingModel());
        var id = Guid.NewGuid();
        var entity = new NotifyingProduct { Id = id };
        var entry = CreateInternalEntry(contextServices, entity);
        entry.SetEntityState(EntityState.Added);

        Assert.False(entry.EntityType.UseEagerSnapshots());
        Assert.False(entry.HasRelationshipSnapshot);

        var property = entry.EntityType.FindProperty("Id")!;

        contextServices
            .GetRequiredService<IChangeDetector>()
            .PropertyChanging(entry, property);

        Assert.True(entry.HasRelationshipSnapshot);

        Assert.Equal(id, entry.GetRelationshipSnapshotValue(property));
        Assert.Equal(id, entry.GetCurrentValue(property));

        var newId = Guid.NewGuid();
        entity.Id = newId;

        Assert.Equal(newId, entry.GetRelationshipSnapshotValue(property)); // Because now changed.
        Assert.Equal(newId, entry.GetCurrentValue(property));
    }

    [Fact]
    public void Detects_scalar_property_change()
    {
        var contextServices = InMemoryTestHelpers.Instance.CreateContextServices(BuildModel());

        var changeDetector = contextServices.GetRequiredService<IChangeDetector>();

        var product = new Product { Id = Guid.NewGuid(), Name = "Oculus Rift" };
        var entry = contextServices.GetRequiredService<IStateManager>().GetOrCreateEntry(product);
        entry.SetEntityState(EntityState.Unchanged);

        product.Name = "Gear VR";

        changeDetector.DetectChanges(entry);

        Assert.Equal(EntityState.Modified, entry.EntityState);
        Assert.True(entry.IsModified(entry.EntityType.FindProperty("Name")!));
    }

    [Theory, InlineData(true, true, true), InlineData(false, true, true), InlineData(true, false, true),
     InlineData(false, false, true), InlineData(true, true, false), InlineData(false, true, false), InlineData(true, false, false),
     InlineData(false, false, false)]
    public void Can_insert_with_array_comparer(bool useTypeMapping, bool useStateChange, bool nullValue)
    {
        using var context = useTypeMapping ? new BaxterWithMappingContext() : new BaxterContext();
        var value = nullValue ? null : new[] { 1, 2, 3, 4 };

        var baxter = new Baxter { Id = Guid.NewGuid(), Demands = value! };

        var entityEntry = context.Entry(baxter);

        if (useStateChange)
        {
            entityEntry.State = EntityState.Added;
        }
        else
        {
            context.Add(baxter);
        }

        Assert.Equal(EntityState.Added, entityEntry.State);
        Assert.Equal(value, entityEntry.Property(e => e.Demands).CurrentValue);

        context.SaveChanges();

        Assert.Equal(EntityState.Unchanged, entityEntry.State);

        if (nullValue)
        {
            baxter.Demands = [1, 767, 3, 4];
        }
        else
        {
            baxter.Demands![1] = 767;
        }

        context.ChangeTracker.DetectChanges();

        Assert.Equal(EntityState.Modified, entityEntry.State);
        Assert.Equal(new[] { 1, 767, 3, 4 }, entityEntry.Property(e => e.Demands).CurrentValue);
    }

    [Theory, InlineData(true), InlineData(false)]
    public void Detects_scalar_property_change_with_custom_comparer(bool useTypeMapping)
    {
        using var context = useTypeMapping ? new BaxterWithMappingContext() : new BaxterContext();
        var baxter = context.Attach(
            new Baxter { Id = Guid.NewGuid(), Demands = [1, 2, 3, 4] }).Entity;

        baxter.Demands![2] = 33;

        var entityEntry = context.Entry(baxter);
#pragma warning disable CS8620
        AssertDetected(entityEntry, entityEntry.Property(e => e.Demands));
#pragma warning restore CS8620

        context.SaveChanges();

        Assert.Equal(EntityState.Unchanged, entityEntry.State);

        baxter.Demands![1] = 767;

        context.ChangeTracker.DetectChanges();

        Assert.Equal(EntityState.Modified, entityEntry.State);
        Assert.Equal(new[] { 1, 767, 3, 4 }, entityEntry.Property(e => e.Demands).CurrentValue);
    }

    [Theory, InlineData(true), InlineData(false)]
    public void Detects_scalar_shadow_property_change_with_custom_comparer(bool useTypeMapping)
    {
        using var context = useTypeMapping ? new BaxterWithMappingContext() : new BaxterContext();
        var entityEntry = context.Entry(
            new Baxter { Id = Guid.NewGuid() });
        entityEntry.Property("ShadyDemands").CurrentValue = new[] { 1, 2, 3, 4 };
        entityEntry.State = EntityState.Unchanged;

        var propertyEntry = entityEntry.Property<int[]>("ShadyDemands");

        propertyEntry.CurrentValue[2] = 33;

        context.ChangeTracker.DetectChanges(); // Needed because array is being mutated

        AssertDetected(entityEntry, propertyEntry);

        context.SaveChanges();

        Assert.Equal(EntityState.Unchanged, entityEntry.State);

        propertyEntry.CurrentValue[1] = 767;

        context.ChangeTracker.DetectChanges();

        Assert.Equal(EntityState.Modified, entityEntry.State);
        Assert.Equal(new[] { 1, 767, 3, 4 }, propertyEntry.CurrentValue);
    }

    // ReSharper disable once ParameterOnlyUsedForPreconditionCheck.Local
    private static void AssertDetected(EntityEntry<Baxter> entityEntry, PropertyEntry<Baxter, int[]> propertyEntry)
    {
        Assert.Equal(EntityState.Modified, entityEntry.State);
        Assert.True(propertyEntry.IsModified);
        Assert.Equal(new[] { 1, 2, 3, 4 }, propertyEntry.OriginalValue);
        Assert.Equal(new[] { 1, 2, 33, 4 }, propertyEntry.CurrentValue);

        propertyEntry.IsModified = false;

        Assert.Equal(EntityState.Unchanged, entityEntry.State);
        Assert.False(propertyEntry.IsModified);
        Assert.Equal(new[] { 1, 2, 3, 4 }, propertyEntry.OriginalValue);
        Assert.Equal(new[] { 1, 2, 3, 4 }, propertyEntry.CurrentValue);
    }

    private class Baxter
    {
        public Guid Id { get; set; }
        public int[]? Demands { get; set; }
    }

    private class BaxterWithMappingContext : BaxterContext
    {
        protected override bool UseTypeMapping
            => true;
    }

    private class ConcreteTypeMapping : CoreTypeMapping
    {
        private ConcreteTypeMapping(CoreTypeMappingParameters parameters)
            : base(parameters)
        {
        }

        public ConcreteTypeMapping(Type clrType, ValueConverter converter, ValueComparer comparer)
            : base(new CoreTypeMappingParameters(clrType, converter, comparer))
        {
        }

        public override CoreTypeMapping WithComposedConverter(
            ValueConverter? converter,
            ValueComparer? comparer = null,
            ValueComparer? keyComparer = null,
            CoreTypeMapping? elementMapping = null,
            JsonValueReaderWriter? jsonValueReaderWriter = null)
            => new ConcreteTypeMapping(
                Parameters.WithComposedConverter(
                    converter, comparer, keyComparer, elementMapping, jsonValueReaderWriter));

        protected override CoreTypeMapping Clone(CoreTypeMappingParameters parameters)
            => new ConcreteTypeMapping(parameters);
    }

    private class BaxterContext : DbContext
    {
        protected virtual bool UseTypeMapping
            => false;

        protected internal override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder
                .UseInternalServiceProvider(InMemoryFixture.DefaultServiceProvider)
                .UseInMemoryDatabase(Guid.NewGuid().ToString());

        protected internal override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var intArrayComparer = new ValueComparer<int[]>(
                (l, r) => (l == null || r == null) ? (l == r) : l.SequenceEqual(r),
                v => v == null ? 0 : v.Aggregate(0, (t, e) => (t * 397) ^ e),
                v => v == null ? null! : v.ToArray());

            var intArrayConverter = new ValueConverter<int[], string>(
                v => string.Join(",", v.Select(i => i.ToString())),
                v => v.Split(new[] { ',' }, StringSplitOptions.None).Select(int.Parse).ToArray());

            var property = modelBuilder.Entity<Baxter>()
                .Property(e => e.Demands)
                .Metadata;

            var shadowProperty = modelBuilder.Entity<Baxter>()
                .Property<int[]>("ShadyDemands")
                .Metadata;

            if (UseTypeMapping)
            {
                property.SetTypeMapping(
                    new ConcreteTypeMapping(typeof(int[]), intArrayConverter, intArrayComparer));

                shadowProperty.SetTypeMapping(
                    new ConcreteTypeMapping(typeof(int[]), intArrayConverter, intArrayComparer));
            }
            else
            {
                property.SetValueConverter(intArrayConverter);
                shadowProperty.SetValueConverter(intArrayConverter);

                property.SetValueComparer(intArrayComparer);
                shadowProperty.SetValueComparer(intArrayComparer);
            }
        }
    }

    [Fact]
    public void Skips_detection_of_scalar_property_change_for_notification_entities()
    {
        var contextServices = InMemoryTestHelpers.Instance.CreateContextServices(BuildModelWithChanged());

        var stateManager = contextServices.GetRequiredService<IStateManager>();
        var changeDetector = contextServices.GetRequiredService<IChangeDetector>();

        var product = new ProductWithChanged { Id = 1, Name = "Oculus Rift" };
        var entry = contextServices.GetRequiredService<IStateManager>().GetOrCreateEntry(product);
        entry.SetEntityState(EntityState.Unchanged);

        product.Name = "Gear VR";

        changeDetector.DetectChanges(stateManager);

        Assert.Equal(EntityState.Unchanged, entry.EntityState);
        Assert.False(entry.IsModified(entry.EntityType.FindProperty("Name")!));
    }

    [Fact]
    public void Skips_local_detection_of_scalar_property_change_for_notification_entities()
    {
        var contextServices = InMemoryTestHelpers.Instance.CreateContextServices(BuildModelWithChanged());

        var changeDetector = contextServices.GetRequiredService<IChangeDetector>();

        var category = new CategoryWithChanged { Id = 1, Name = "Oculus Rift" };
        var entry = contextServices.GetRequiredService<IStateManager>().GetOrCreateEntry(category);
        entry.SetEntityState(EntityState.Unchanged);

        category.Name = "Gear VR";

        changeDetector.DetectChanges(entry);

        Assert.Equal(EntityState.Unchanged, entry.EntityState);
        Assert.False(entry.IsModified(entry.EntityType.FindProperty("Name")!));
    }

    [Fact]
    public void Detects_principal_key_change()
    {
        var contextServices = CreateContextServices();

        var stateManager = contextServices.GetRequiredService<IStateManager>();
        var changeDetector = contextServices.GetRequiredService<IChangeDetector>();

        var category = new Category { Id = -1, PrincipalId = 77 };
        var entry = stateManager.GetOrCreateEntry(category);
        entry.SetEntityState(EntityState.Added);

        category.PrincipalId = 78;

        changeDetector.DetectChanges(entry);

        Assert.Equal(78, entry.GetRelationshipSnapshotValue(entry.EntityType.FindProperty("PrincipalId")!));

        var testListener = contextServices.GetRequiredService<TestRelationshipListener>();

        Assert.Same(entry, testListener.KeyChange.Item1);
        Assert.Same(entry.EntityType.FindProperty("PrincipalId")!, testListener.KeyChange.Item2);
        Assert.Single(testListener.KeyChange.Item3);
        Assert.Empty(testListener.KeyChange.Item4);
        Assert.Equal(77, testListener.KeyChange.Item5);
        Assert.Equal(78, testListener.KeyChange.Item6);

        Assert.Null(testListener.ReferenceChange);
        Assert.Null(testListener.CollectionChange);
    }

    [Fact]
    public void Detects_principal_key_changing_back_to_original_value()
    {
        var contextServices = CreateContextServices();

        var changeDetector = contextServices.GetRequiredService<IChangeDetector>();
        var stateManager = contextServices.GetRequiredService<IStateManager>();

        var category = new Category { Id = -1, PrincipalId = 77 };
        var entry = stateManager.GetOrCreateEntry(category);
        entry.SetEntityState(EntityState.Added);

        category.PrincipalId = 78;

        changeDetector.DetectChanges(entry);

        category.PrincipalId = 77;

        changeDetector.DetectChanges(entry);

        var testListener = contextServices.GetRequiredService<TestRelationshipListener>();

        Assert.Same(entry, testListener.KeyChange.Item1);
        Assert.Same(entry.EntityType.FindProperty("PrincipalId")!, testListener.KeyChange.Item2);
        Assert.Single(testListener.KeyChange.Item3);
        Assert.Empty(testListener.KeyChange.Item4);
        Assert.Equal(78, testListener.KeyChange.Item5);
        Assert.Equal(77, testListener.KeyChange.Item6);

        Assert.Null(testListener.ReferenceChange);
        Assert.Null(testListener.CollectionChange);
    }

    [Fact]
    public void Reacts_to_principal_key_change_in_sidecar()
    {
        var contextServices = CreateContextServices();

        var changeDetector = contextServices.GetRequiredService<IChangeDetector>();
        var stateManager = contextServices.GetRequiredService<IStateManager>();

        var category = new Category { Id = -1, PrincipalId = 77 };
        var entry = stateManager.GetOrCreateEntry(category);
        entry.SetEntityState(EntityState.Added);

        var property = entry.EntityType.FindProperty("PrincipalId")!;
        entry.PrepareToSave();

        entry[property] = 78;

        changeDetector.DetectChanges(entry);

        var testListener = contextServices.GetRequiredService<TestRelationshipListener>();

        Assert.Same(entry, testListener.KeyChange.Item1);
        Assert.Same(property, testListener.KeyChange.Item2);
        Assert.Single(testListener.KeyChange.Item3);
        Assert.Empty(testListener.KeyChange.Item4);
        Assert.Equal(77, testListener.KeyChange.Item5);
        Assert.Equal(78, testListener.KeyChange.Item6);

        Assert.Null(testListener.ReferenceChange);
        Assert.Null(testListener.CollectionChange);
    }

    [Fact]
    public void Detects_primary_key_change()
    {
        var contextServices = CreateContextServices();

        var stateManager = contextServices.GetRequiredService<IStateManager>();
        var changeDetector = contextServices.GetRequiredService<IChangeDetector>();

        var category = new Category
        {
            Id = -1,
            TagId = 777,
            PrincipalId = 778
        };
        var entry = stateManager.GetOrCreateEntry(category);
        entry.SetEntityState(EntityState.Added);

        category.Id = 78;

        changeDetector.DetectChanges(entry);

        var testListener = contextServices.GetRequiredService<TestRelationshipListener>();

        Assert.Same(entry, testListener.KeyChange.Item1);
        Assert.Same(entry.EntityType.FindProperty("Id")!, testListener.KeyChange.Item2);
        Assert.Single(testListener.KeyChange.Item3);
        Assert.Empty(testListener.KeyChange.Item4);
        Assert.Equal(-1, testListener.KeyChange.Item5);
        Assert.Equal(78, testListener.KeyChange.Item6);

        Assert.Null(testListener.ReferenceChange);
        Assert.Null(testListener.CollectionChange);
    }

    [Fact]
    public void Reacts_to_primary_key_change_in_sidecar()
    {
        var contextServices = CreateContextServices();

        var stateManager = contextServices.GetRequiredService<IStateManager>();
        var changeDetector = contextServices.GetRequiredService<IChangeDetector>();

        var category = new Category
        {
            Id = -1,
            TagId = 777,
            PrincipalId = 778
        };
        var entry = stateManager.GetOrCreateEntry(category);
        entry.SetEntityState(EntityState.Added);

        var property = entry.EntityType.FindProperty("Id")!;
        entry.PrepareToSave();

        entry[property] = 78;

        changeDetector.DetectChanges(entry);

        var testListener = contextServices.GetRequiredService<TestRelationshipListener>();

        Assert.Same(entry, testListener.KeyChange.Item1);
        Assert.Same(entry.EntityType.FindProperty("Id")!, testListener.KeyChange.Item2);
        Assert.Single(testListener.KeyChange.Item3);
        Assert.Empty(testListener.KeyChange.Item4);
        Assert.Equal(-1, testListener.KeyChange.Item5);
        Assert.Equal(78, testListener.KeyChange.Item6);

        Assert.Null(testListener.ReferenceChange);
        Assert.Null(testListener.CollectionChange);
    }

    [Fact]
    public void Ignores_no_change_to_principal_key()
    {
        var contextServices = CreateContextServices();

        var stateManager = contextServices.GetRequiredService<IStateManager>();
        var changeDetector = contextServices.GetRequiredService<IChangeDetector>();

        var category = new Category { Id = -1, PrincipalId = 77 };
        var entry = stateManager.GetOrCreateEntry(category);
        entry.SetEntityState(EntityState.Added);

        category.PrincipalId = 77;

        changeDetector.DetectChanges(entry);

        var testListener = contextServices.GetRequiredService<TestRelationshipListener>();

        Assert.Null(testListener.KeyChange);
        Assert.Null(testListener.ReferenceChange);
        Assert.Null(testListener.CollectionChange);
    }

    [Fact]
    public void Ignores_no_change_to_principal_key_in_sidecar()
    {
        var contextServices = CreateContextServices();

        var changeDetector = contextServices.GetRequiredService<IChangeDetector>();
        var stateManager = contextServices.GetRequiredService<IStateManager>();

        var category = new Category { Id = -1, PrincipalId = 77 };
        var entry = stateManager.GetOrCreateEntry(category);
        entry.SetEntityState(EntityState.Added);
        entry.PrepareToSave();

        var property = entry.EntityType.FindProperty("PrincipalId")!;

        entry[property] = 77;

        changeDetector.DetectChanges(entry);

        var testListener = contextServices.GetRequiredService<TestRelationshipListener>();

        Assert.Null(testListener.KeyChange);
        Assert.Null(testListener.ReferenceChange);
        Assert.Null(testListener.CollectionChange);
    }

    [Fact]
    public void Detects_foreign_key_change()
    {
        var contextServices = CreateContextServices();

        var changeDetector = contextServices.GetRequiredService<IChangeDetector>();
        var stateManager = contextServices.GetRequiredService<IStateManager>();

        var product = new Product { Id = Guid.NewGuid(), DependentId = 77 };
        var entry = stateManager.GetOrCreateEntry(product);
        entry.SetEntityState(EntityState.Unchanged);

        product.DependentId = 78;

        changeDetector.DetectChanges(entry);

        var testListener = contextServices.GetRequiredService<TestRelationshipListener>();

        Assert.Same(entry, testListener.KeyChange.Item1);
        Assert.Same(entry.EntityType.FindProperty("DependentId")!, testListener.KeyChange.Item2);
        Assert.Empty(testListener.KeyChange.Item3);
        Assert.Single(testListener.KeyChange.Item4);
        Assert.Equal(77, testListener.KeyChange.Item5);
        Assert.Equal(78, testListener.KeyChange.Item6);

        Assert.Null(testListener.ReferenceChange);
        Assert.Null(testListener.CollectionChange);
    }

    [Fact]
    public void Detects_foreign_key_changing_back_to_original_value()
    {
        var contextServices = CreateContextServices();

        var changeDetector = contextServices.GetRequiredService<IChangeDetector>();
        var stateManager = contextServices.GetRequiredService<IStateManager>();

        var product = new Product { Id = Guid.NewGuid(), DependentId = 77 };
        var entry = stateManager.GetOrCreateEntry(product);
        entry.SetEntityState(EntityState.Unchanged);

        product.DependentId = 78;

        changeDetector.DetectChanges(entry);

        product.DependentId = 77;

        changeDetector.DetectChanges(entry);

        var testListener = contextServices.GetRequiredService<TestRelationshipListener>();

        Assert.Same(entry, testListener.KeyChange.Item1);
        Assert.Same(entry.EntityType.FindProperty("DependentId")!, testListener.KeyChange.Item2);
        Assert.Empty(testListener.KeyChange.Item3);
        Assert.Single(testListener.KeyChange.Item4);
        Assert.Equal(78, testListener.KeyChange.Item5);
        Assert.Equal(77, testListener.KeyChange.Item6);

        Assert.Null(testListener.ReferenceChange);
        Assert.Null(testListener.CollectionChange);
    }

    [Fact]
    public void Reacts_to_foreign_key_change_in_sidecar()
    {
        var contextServices = CreateContextServices();

        var changeDetector = contextServices.GetRequiredService<IChangeDetector>();
        var stateManager = contextServices.GetRequiredService<IStateManager>();

        var product = new Product { Id = Guid.NewGuid(), DependentId = 77 };
        var entry = stateManager.GetOrCreateEntry(product);
        entry.SetEntityState(EntityState.Unchanged);
        entry.PrepareToSave();

        var property = entry.EntityType.FindProperty("DependentId")!;
        entry[property] = 78;

        changeDetector.DetectChanges(entry);

        var testListener = contextServices.GetRequiredService<TestRelationshipListener>();

        Assert.Same(entry, testListener.KeyChange.Item1);
        Assert.Same(property, testListener.KeyChange.Item2);
        Assert.Empty(testListener.KeyChange.Item3);
        Assert.Single(testListener.KeyChange.Item4);
        Assert.Equal(77, testListener.KeyChange.Item5);
        Assert.Equal(78, testListener.KeyChange.Item6);

        Assert.Null(testListener.ReferenceChange);
        Assert.Null(testListener.CollectionChange);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Detection_preserves_configured_runtime_getter_exceptions(bool cascade)
    {
        var services = CreateContextServices(BuildRelationshipModel());
        var stateManager = services.GetRequiredService<IStateManager>();
        var principal = new RelationshipNode { Id = 10 };
        var node = new RelationshipNode { Id = 1, ParentId = 10 };
        principal.Children.Add(node);
        var principalEntry = stateManager.GetOrCreateEntry(principal);
        var entry = stateManager.GetOrCreateEntry(node);
        entry.SetEntityState(EntityState.Unchanged);
        var property = (RuntimeProperty)entry.EntityType.FindProperty(nameof(RelationshipNode.Id))!;
        property.SetGetter<RelationshipNode, int>(
            _ => throw new InvalidOperationException("Configured key getter failed."),
            entity => entity.Id == 0);
        var detector = services.GetRequiredService<IChangeDetector>();

        void DetectChanges()
        {
            if (cascade)
            {
                stateManager.CascadeDelete(
                    principalEntry, force: true, foreignKeys: [entry.EntityType.FindNavigation(nameof(RelationshipNode.Parent))!.ForeignKey]);
            }
            else
            {
                detector.DetectChanges(entry);
            }
        }

        Assert.Equal(
            "Configured key getter failed.",
            Assert.Throws<InvalidOperationException>(DetectChanges).Message);
        Assert.Equal(EntityState.Unchanged, entry.EntityState);
        Assert.False(entry.IsModified(property));
        Assert.Equal(1, node.Id);
        Assert.Equal(1, entry.GetRelationshipSnapshotValue(property));
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Full_detection_visits_a_shared_principal_once_in_a_cycle_and_blocks_reentrant_detection(bool selfReference)
    {
        var services = CreateContextServices(BuildRelationshipModel());
        var stateManager = services.GetRequiredService<IStateManager>();
        var root = new RelationshipNode { Id = 3, ParentId = selfReference ? 3 : 1, OtherId = selfReference ? 3 : 1 };
        var principal = selfReference ? root : new RelationshipNode { Id = 1, ParentId = 3 };
        if (!selfReference)
        {
            stateManager.GetOrCreateEntry(principal).SetEntityState(EntityState.Unchanged);
        }
        var entry = stateManager.GetOrCreateEntry(root);
        entry.SetEntityState(EntityState.Unchanged);
        var detector = services.GetRequiredService<IChangeDetector>();
        var detected = new List<object>();
        detector.DetectingEntityChanges += (_, args) =>
        {
            detected.Add(args.Entry.Entity);
            detector.DetectChanges(entry);
        };

        detector.DetectChanges(entry);

        Assert.Equal(selfReference ? 1 : 2, detected.Count);
        Assert.Same(principal, detected[0]);
        Assert.Same(root, detected[^1]);
        detected.Clear();

        detector.DetectChanges(entry);

        Assert.Equal(selfReference ? 1 : 2, detected.Count);
        Assert.Same(principal, detected[0]);
        Assert.Same(root, detected[^1]);
    }

    [Fact]
    public void Ignores_no_change_to_foreign_key()
    {
        var contextServices = CreateContextServices();

        var changeDetector = contextServices.GetRequiredService<IChangeDetector>();
        var stateManager = contextServices.GetRequiredService<IStateManager>();

        var product = new Product { Id = Guid.NewGuid(), DependentId = 77 };
        var entry = stateManager.GetOrCreateEntry(product);
        entry.SetEntityState(EntityState.Unchanged);

        product.DependentId = 77;

        changeDetector.DetectChanges(entry);

        var testListener = contextServices.GetRequiredService<TestRelationshipListener>();

        Assert.Null(testListener.KeyChange);
        Assert.Null(testListener.ReferenceChange);
        Assert.Null(testListener.CollectionChange);
    }

    [Fact]
    public void Ignores_no_change_to_foreign_key_in_sidecar()
    {
        var contextServices = CreateContextServices();

        var changeDetector = contextServices.GetRequiredService<IChangeDetector>();
        var stateManager = contextServices.GetRequiredService<IStateManager>();

        var product = new Product { Id = Guid.NewGuid(), DependentId = 77 };
        var entry = stateManager.GetOrCreateEntry(product);
        entry.SetEntityState(EntityState.Unchanged);
        entry.PrepareToSave();

        var property = entry.EntityType.FindProperty("DependentId")!;
        entry[property] = 77;

        changeDetector.DetectChanges(entry);

        var testListener = contextServices.GetRequiredService<TestRelationshipListener>();

        Assert.Null(testListener.KeyChange);
        Assert.Null(testListener.ReferenceChange);
        Assert.Null(testListener.CollectionChange);
    }

    [Fact]
    public void Detects_reference_navigation_change()
    {
        var contextServices = CreateContextServices();

        var changeDetector = contextServices.GetRequiredService<IChangeDetector>();
        var stateManager = contextServices.GetRequiredService<IStateManager>();

        var originalCategory = new Category { Id = 77, PrincipalId = 1 };
        var product = new Product
        {
            Id = Guid.NewGuid(),
            Category = originalCategory,
            DependentId = 1
        };
        var entry = stateManager.GetOrCreateEntry(product);
        entry.SetEntityState(EntityState.Unchanged);

        var newCategory = new Category { Id = 1, PrincipalId = 2 };
        product.Category = newCategory!;

        changeDetector.DetectChanges(entry);

        var testListener = contextServices.GetRequiredService<TestRelationshipListener>();

        Assert.Same(entry, testListener.ReferenceChange.Item1);
        Assert.Same(entry.EntityType.FindNavigation("Category")!, testListener.ReferenceChange.Item2);
        Assert.Equal(originalCategory, testListener.ReferenceChange.Item3);
        Assert.Equal(newCategory, testListener.ReferenceChange.Item4);

        Assert.Null(testListener.CollectionChange);

        Assert.Equal("DependentId", testListener.KeyChange.Item2.Name);
        Assert.Equal(1, testListener.KeyChange.Item5);
        Assert.Equal(2, testListener.KeyChange.Item6);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Detects_reference_navigation_changing_back_to_original_value(bool useNull)
    {
        var contextServices = CreateContextServices();

        var changeDetector = contextServices.GetRequiredService<IChangeDetector>();
        var stateManager = contextServices.GetRequiredService<IStateManager>();

        var originalCategory = new Category
        {
            Id = 77,
            PrincipalId = 1,
            TagId = 777
        };
        var product = new Product
        {
            Id = Guid.NewGuid(),
            Category = originalCategory,
            DependentId = 1
        };
        var entry = stateManager.GetOrCreateEntry(product);
        entry.SetEntityState(EntityState.Unchanged);

        var newCategory = useNull
            ? null
            : new Category
            {
                Id = 99,
                PrincipalId = 2,
                TagId = 778
            };
        product.Category = newCategory!;

        changeDetector.DetectChanges(entry);

        product.Category = originalCategory;

        changeDetector.DetectChanges(entry);

        var testListener = contextServices.GetRequiredService<TestRelationshipListener>();

        Assert.Same(entry, testListener.ReferenceChange.Item1);
        Assert.Same(entry.EntityType.FindNavigation("Category")!, testListener.ReferenceChange.Item2);
        Assert.Equal(newCategory, testListener.ReferenceChange.Item3);
        Assert.Equal(originalCategory, testListener.ReferenceChange.Item4);

        Assert.Equal("DependentId", testListener.KeyChange.Item2.Name);
        Assert.Equal(useNull ? null : 2, testListener.KeyChange.Item5);
        Assert.Equal(1, testListener.KeyChange.Item6);
    }

    [Fact]
    public void Ignores_no_change_to_reference_navigation()
    {
        var contextServices = CreateContextServices();

        var changeDetector = contextServices.GetRequiredService<IChangeDetector>();
        var stateManager = contextServices.GetRequiredService<IStateManager>();

        var category = new Category { Id = 55, PrincipalId = 1 };
        var product = new Product
        {
            Id = Guid.NewGuid(),
            Category = category,
            DependentId = 1
        };
        var entry = stateManager.GetOrCreateEntry(product);
        entry.SetEntityState(EntityState.Unchanged);

        product.Category = category;

        changeDetector.DetectChanges(entry);

        var testListener = contextServices.GetRequiredService<TestRelationshipListener>();

        Assert.Null(testListener.ReferenceChange);
        Assert.Null(testListener.CollectionChange);
        Assert.Null(testListener.KeyChange);
    }

    [Fact]
    public void Detects_adding_to_collection_navigation()
    {
        var contextServices = CreateContextServices();

        var changeDetector = contextServices.GetRequiredService<IChangeDetector>();
        var stateManager = contextServices.GetRequiredService<IStateManager>();

        var product1 = new Product { Id = Guid.NewGuid(), DependentId = 77 };
        var product2 = new Product { Id = Guid.NewGuid(), DependentId = 77 };
        var category = new Category
        {
            Id = 1,
            PrincipalId = 77,
            Products = { product1, product2 }
        };
        var entry = stateManager.GetOrCreateEntry(category);
        entry.SetEntityState(EntityState.Unchanged);

        var product3 = new Product { Id = Guid.NewGuid(), DependentId = 77 };
        category.Products.Add(product3);

        changeDetector.DetectChanges(entry);

        Assert.Equal(EntityState.Unchanged, entry.EntityState);

        var testListener = contextServices.GetRequiredService<TestRelationshipListener>();

        Assert.Same(entry, testListener.CollectionChange.Item1);
        Assert.Same(entry.EntityType.FindNavigation("Products")!, testListener.CollectionChange.Item2);
        Assert.Equal([product3], testListener.CollectionChange.Item3);
        Assert.Empty(testListener.CollectionChange.Item4);

        var productEntry = stateManager.GetOrCreateEntry(product3);
        Assert.Same(productEntry, testListener.ReferenceChange.Item1);
        Assert.Same(productEntry.EntityType.FindNavigation("Category")!, testListener.ReferenceChange.Item2);
        Assert.Null(testListener.ReferenceChange.Item3);
        Assert.Equal(category, testListener.ReferenceChange.Item4);

        Assert.Null(testListener.KeyChange);
    }

    [Fact]
    public void Detects_removing_from_collection_navigation()
    {
        var contextServices = CreateContextServices();

        var changeDetector = contextServices.GetRequiredService<IChangeDetector>();
        var stateManager = contextServices.GetRequiredService<IStateManager>();

        var product1 = new Product { Id = Guid.NewGuid(), DependentId = 77 };
        var product2 = new Product { Id = Guid.NewGuid(), DependentId = 77 };
        var category = new Category
        {
            Id = 1,
            PrincipalId = 77,
            Products = { product1, product2 }
        };
        var entry = stateManager.GetOrCreateEntry(category);
        entry.SetEntityState(EntityState.Unchanged);

        category.Products.Remove(product1);

        changeDetector.DetectChanges(entry);

        var testListener = contextServices.GetRequiredService<TestRelationshipListener>();

        Assert.Same(entry, testListener.CollectionChange.Item1);
        Assert.Same(entry.EntityType.FindNavigation("Products")!, testListener.CollectionChange.Item2);
        Assert.Empty(testListener.CollectionChange.Item3);
        Assert.Equal([product1], testListener.CollectionChange.Item4);

        Assert.Null(testListener.KeyChange);
        Assert.Null(testListener.ReferenceChange);
    }

    [Fact]
    public void Ignores_no_change_to_collection_navigation()
    {
        var contextServices = CreateContextServices();

        var changeDetector = contextServices.GetRequiredService<IChangeDetector>();
        var stateManager = contextServices.GetRequiredService<IStateManager>();

        var product1 = new Product { Id = Guid.NewGuid(), DependentId = 77 };
        var product2 = new Product { Id = Guid.NewGuid(), DependentId = 77 };
        var category = new Category
        {
            Id = 1,
            PrincipalId = 77,
            Products = { product1, product2 }
        };
        var entry = stateManager.GetOrCreateEntry(category);
        entry.SetEntityState(EntityState.Unchanged);

        category.Products.Remove(product1);
        category.Products.Add(product1);

        changeDetector.DetectChanges(entry);

        var testListener = contextServices.GetRequiredService<TestRelationshipListener>();

        Assert.Null(testListener.CollectionChange);
        Assert.Null(testListener.KeyChange);
        Assert.Null(testListener.ReferenceChange);
    }

    [Theory]
    [InlineData(0, 0, 0, false, false)]
    [InlineData(0, 0, 1, false, false)]
    [InlineData(1, 0, 0, false, false)]
    [InlineData(1, 1, 0, false, false)]
    [InlineData(1, 0, 1, false, false)]
    [InlineData(1, 1, 2, false, false)]
    [InlineData(3, 1, 0, false, false)]
    [InlineData(3, 0, 0, false, false)]
    [InlineData(3, 3, 0, false, false)]
    [InlineData(3, 3, 0, true, false)]
    [InlineData(3, 1, 2, false, false)]
    [InlineData(1, 1, 0, false, true)]
    [InlineData(0, 0, 1, false, true)]
    [InlineData(3, 3, 0, false, true)]
    [InlineData(-1, 0, 0, false, false)]
    [InlineData(-1, 0, 1, false, false)]
    [InlineData(0, -1, 0, false, false)]
    [InlineData(1, -1, 0, false, false)]
    public void Full_detection_differences_collections_by_reference_in_one_enumeration(
        int originalCount,
        int retainedCount,
        int addedCount,
        bool reverse,
        bool duplicate)
    {
        var builder = InMemoryTestHelpers.Instance.CreateConventionBuilder();
        builder.Entity<CollectionPrincipal>()
            .HasMany(e => e.Items).WithOne(e => e.Principal).HasForeignKey(e => e.PrincipalId);
        var services = CreateContextServices(builder.Model.FinalizeModel());
        var stateManager = services.GetRequiredService<IStateManager>();
        var originals = Enumerable.Range(1, Math.Max(0, originalCount))
            .Select(id => new CollectionDependent { Id = id }).ToArray();
        var additions = Enumerable.Range(10, addedCount)
            .Select(id => new CollectionDependent { Id = id }).ToArray();
        foreach (var item in originals.Concat(additions))
        {
            stateManager.GetOrCreateEntry(item).SetEntityState(EntityState.Unchanged);
        }

        var collection = new SingleEnumerationCollection<CollectionDependent>();
        foreach (var item in originals)
        {
            collection.Add(item);
        }

        var principal = new CollectionPrincipal { Id = 77, Items = originalCount < 0 ? null : collection };
        var entry = stateManager.GetOrCreateEntry(principal);
        entry.SetEntityState(EntityState.Unchanged);

        var retained = originals.Take(Math.Max(0, retainedCount)).ToArray();
        var current = retained.Concat(additions).ToList();
        if (reverse)
        {
            current.Reverse();
        }

        if (duplicate)
        {
            current.Add(current[0]);
        }

        collection.Clear();
        foreach (var item in current)
        {
            collection.Add(item);
        }

        principal.Items = retainedCount < 0 ? null : collection;
        var listener = services.GetRequiredService<TestRelationshipListener>();
        listener.CollectionChange = null!;
        collection.StartCounting();

        services.GetRequiredService<IChangeDetector>().DetectChanges(entry);

        Assert.Equal(retainedCount < 0 ? 0 : 1, collection.Enumerations);
        Assert.Equal(collection.Enumerations, collection.Disposals);
        var expectedAdded = additions.ToList();
        if (duplicate && retained.Length > 0)
        {
            // A repeated snapshot member is an addition on its second occurrence,
            // just as in the original set-based differencing algorithm.
            expectedAdded.Add(retained[0]);
        }

        var expectedRemoved = originals.Skip(Math.Max(0, retainedCount)).ToArray();
        if (expectedAdded.Count == 0 && expectedRemoved.Length == 0)
        {
            Assert.Null(listener.CollectionChange);
        }
        else
        {
            Assert.Same(entry, listener.CollectionChange.Item1);
            Assert.Equal(nameof(CollectionPrincipal.Items), listener.CollectionChange.Item2.Name);
            var actualAdded = listener.CollectionChange.Item3.ToArray();
            var actualRemoved = listener.CollectionChange.Item4.ToArray();
            Assert.Equal(expectedAdded.Count, actualAdded.Length);
            Assert.Equal(expectedRemoved.Length, actualRemoved.Length);
            Assert.All(expectedAdded, item => Assert.Contains(actualAdded, value => ReferenceEquals(item, value)));
            Assert.All(expectedRemoved, item => Assert.Contains(actualRemoved, value => ReferenceEquals(item, value)));
        }

        Assert.Equal(EntityState.Unchanged, entry.EntityState);
        foreach (var item in retained.Concat(additions))
        {
            Assert.Equal(77, item.PrincipalId);
            Assert.Same(principal, item.Principal);
        }

        foreach (var item in expectedRemoved)
        {
            Assert.Null(item.PrincipalId);
            Assert.Null(item.Principal);
        }
    }

    [Fact]
    public void Skips_detecting_changes_to_primary_principal_key_for_notification_entities()
    {
        var contextServices = CreateContextServices(BuildModelWithChanged());

        var stateManager = contextServices.GetRequiredService<IStateManager>();
        var changeDetector = contextServices.GetRequiredService<IChangeDetector>();

        var product = new ProductWithChanged { Id = 77 };
        var entry = stateManager.GetOrCreateEntry(product);
        entry.SetEntityState(EntityState.Added);

        product.Id = 78;

        changeDetector.DetectChanges(stateManager);

        var testListener = contextServices.GetRequiredService<TestRelationshipListener>();

        Assert.Null(testListener.KeyChange);
        Assert.Null(testListener.ReferenceChange);
        Assert.Null(testListener.CollectionChange);
    }

    [Fact]
    public void Skips_detecting_changes_to_foreign_key_for_notification_entities()
    {
        var contextServices = CreateContextServices(BuildModelWithChanged());

        var changeDetector = contextServices.GetRequiredService<IChangeDetector>();
        var stateManager = contextServices.GetRequiredService<IStateManager>();

        var product = new ProductWithChanged { Id = 1, DependentId = 77 };
        var entry = stateManager.GetOrCreateEntry(product);
        entry.SetEntityState(EntityState.Unchanged);

        product.DependentId = 78;

        changeDetector.DetectChanges(stateManager);

        var testListener = contextServices.GetRequiredService<TestRelationshipListener>();

        Assert.Null(testListener.KeyChange);
        Assert.Null(testListener.ReferenceChange);
        Assert.Null(testListener.CollectionChange);
        Assert.Equal(EntityState.Unchanged, entry.EntityState);
        Assert.False(entry.IsModified(entry.EntityType.FindProperty(nameof(ProductWithChanged.DependentId))!));
        Assert.Equal(77, entry.GetRelationshipSnapshotValue(entry.EntityType.FindProperty(nameof(ProductWithChanged.DependentId))!));
        Assert.Equal(78, product.DependentId);
    }

    [Fact]
    public void Skips_detecting_changes_to_reference_navigation_for_notification_entities()
    {
        var contextServices = CreateContextServices(BuildModelWithChanged());

        var changeDetector = contextServices.GetRequiredService<IChangeDetector>();
        var stateManager = contextServices.GetRequiredService<IStateManager>();

        var category = new CategoryWithChanged { Id = 1 };
        var product = new ProductWithChanged
        {
            Id = 2,
            Category = category,
            DependentId = 1
        };
        var entry = stateManager.GetOrCreateEntry(product);
        entry.SetEntityState(EntityState.Unchanged);

        var replacement = new CategoryWithChanged { Id = 2 };
        product.Category = replacement;

        changeDetector.DetectChanges(stateManager);

        var testListener = contextServices.GetRequiredService<TestRelationshipListener>();

        Assert.Null(testListener.ReferenceChange);
        Assert.Null(testListener.CollectionChange);
        Assert.Null(testListener.KeyChange);
        Assert.Equal(EntityState.Unchanged, entry.EntityState);
        Assert.Equal(1, product.DependentId);
        Assert.Same(category, entry.GetRelationshipSnapshotValue(entry.EntityType.FindNavigation(nameof(ProductWithChanged.Category))!));
        Assert.Null(stateManager.TryGetEntry(replacement));
    }

    [Fact]
    public void Skips_detecting_changes_to_notifying_collections()
    {
        var contextServices = CreateContextServices(BuildModelWithChanged());

        var stateManager = contextServices.GetRequiredService<IStateManager>();

        var product1 = new ProductWithChanged { Id = 1, DependentId = 77 };
        var product2 = new ProductWithChanged { Id = 2, DependentId = 77 };
        var category = new CategoryWithChanged { Id = 77, Products = new ObservableCollection<ProductWithChanged> { product1, product2 } };
        var entry = stateManager.GetOrCreateEntry(category);
        entry.SetEntityState(EntityState.Unchanged);

        var product3 = new ProductWithChanged { Id = 3, DependentId = 77 };
        category.Products.Add(product3);

        var testListener = contextServices.GetRequiredService<TestRelationshipListener>();

        Assert.Same(entry, testListener.CollectionChange.Item1);
        Assert.Same(entry.EntityType.FindNavigation("Products")!, testListener.CollectionChange.Item2);
        Assert.Equal([product3], testListener.CollectionChange.Item3);
        Assert.Empty(testListener.CollectionChange.Item4);

        var productEntry = stateManager.GetOrCreateEntry(product3);
        Assert.Same(productEntry, testListener.ReferenceChange.Item1);
        Assert.Same(productEntry.EntityType.FindNavigation("Category")!, testListener.ReferenceChange.Item2);
        Assert.Null(testListener.ReferenceChange.Item3);
        Assert.Equal(category, testListener.ReferenceChange.Item4);

        Assert.Null(testListener.KeyChange);
    }

    [Fact]
    public void Brings_in_single_new_entity_set_on_reference_navigation()
    {
        var contextServices = CreateContextServices();

        var changeDetector = contextServices.GetRequiredService<IChangeDetector>();
        var stateManager = contextServices.GetRequiredService<IStateManager>();

        var originalCategory = new Category { Id = 77, PrincipalId = 1 };
        var product = new Product
        {
            Id = Guid.NewGuid(),
            Category = originalCategory,
            DependentId = 1
        };
        var entry = stateManager.GetOrCreateEntry(product);
        entry.SetEntityState(EntityState.Unchanged);

        var newCategory = new Category { PrincipalId = 2, Tag = new CategoryTag() };
        product.Category = newCategory;

        changeDetector.DetectChanges(stateManager);

        var testAttacher = (TestAttacher)contextServices.GetRequiredService<IEntityGraphAttacher>();

        Assert.Same(newCategory, testAttacher.Attached.Item1.Entity);
        Assert.Equal(EntityState.Added, testAttacher.Attached.Item2);
    }

    [Fact]
    public void Brings_in_new_entity_set_on_principal_of_one_to_one_navigation()
    {
        var contextServices = CreateContextServices();

        var changeDetector = contextServices.GetRequiredService<IChangeDetector>();
        var stateManager = contextServices.GetRequiredService<IStateManager>();

        var category = new Category
        {
            Id = 1,
            TagId = 77,
            PrincipalId = 778
        };
        var entry = stateManager.GetOrCreateEntry(category);
        entry.SetEntityState(EntityState.Unchanged);

        var tag = new CategoryTag();
        category.Tag = tag;

        changeDetector.DetectChanges(stateManager);

        var testAttacher = (TestAttacher)contextServices.GetRequiredService<IEntityGraphAttacher>();

        Assert.Same(tag, testAttacher.Attached.Item1.Entity);
        Assert.Equal(EntityState.Added, testAttacher.Attached.Item2);
    }

    [Fact]
    public void Brings_in_new_entity_set_on_dependent_of_one_to_one_navigation()
    {
        var contextServices = CreateContextServices();

        var changeDetector = contextServices.GetRequiredService<IChangeDetector>();
        var stateManager = contextServices.GetRequiredService<IStateManager>();

        var tag = new CategoryTag { Id = 1 };
        var entry = stateManager.GetOrCreateEntry(tag);
        entry.SetEntityState(EntityState.Unchanged);

        var category = new Category { TagId = 77, PrincipalId = 777 };
        tag.Category = category;

        changeDetector.DetectChanges(stateManager);

        var testAttacher = (TestAttacher)contextServices.GetRequiredService<IEntityGraphAttacher>();

        Assert.Same(category, testAttacher.Attached.Item1.Entity);
        Assert.Equal(EntityState.Added, testAttacher.Attached.Item2);
    }

    [Fact]
    public void Brings_in_single_new_entity_set_on_collection_navigation()
    {
        var contextServices = CreateContextServices();

        var changeDetector = contextServices.GetRequiredService<IChangeDetector>();
        var stateManager = contextServices.GetRequiredService<IStateManager>();

        var product1 = new Product { Id = Guid.NewGuid(), DependentId = 77 };
        var product2 = new Product { Id = Guid.NewGuid(), DependentId = 77 };
        var category = new Category
        {
            Id = 1,
            PrincipalId = 77,
            Products = { product1, product2 }
        };
        var entry = stateManager.GetOrCreateEntry(category);
        entry.SetEntityState(EntityState.Unchanged);

        var product3 = new Product { Tag = new ProductTag() };
        category.Products.Add(product3);

        changeDetector.DetectChanges(stateManager);

        var testAttacher = (TestAttacher)contextServices.GetRequiredService<IEntityGraphAttacher>();

        Assert.Same(product3, testAttacher.Attached.Item1.Entity);
        Assert.Equal(EntityState.Added, testAttacher.Attached.Item2);
    }

    [Fact]
    public void Brings_in_new_entity_set_on_principal_of_one_to_one_self_ref()
    {
        var contextServices = CreateContextServices();

        var changeDetector = contextServices.GetRequiredService<IChangeDetector>();
        var stateManager = contextServices.GetRequiredService<IStateManager>();

        var wife = new Person();
        var entry = stateManager.GetOrCreateEntry(wife);
        entry.SetEntityState(EntityState.Added);

        var husband = new Person();
        wife.Husband = husband;

        changeDetector.DetectChanges(stateManager);

        var testAttacher = (TestAttacher)contextServices.GetRequiredService<IEntityGraphAttacher>();

        Assert.Same(husband, testAttacher.Attached.Item1.Entity);
        Assert.Equal(EntityState.Added, testAttacher.Attached.Item2);
    }

    [Fact]
    public void Brings_in_new_entity_set_on_dependent_of_one_to_one_self_ref()
    {
        var contextServices = CreateContextServices();

        var changeDetector = contextServices.GetRequiredService<IChangeDetector>();
        var stateManager = contextServices.GetRequiredService<IStateManager>();

        var husband = new Person();
        var entry = stateManager.GetOrCreateEntry(husband);
        entry.SetEntityState(EntityState.Added);

        var wife = new Person();
        husband.Wife = wife;

        changeDetector.DetectChanges(stateManager);

        var testAttacher = (TestAttacher)contextServices.GetRequiredService<IEntityGraphAttacher>();

        Assert.Same(wife, testAttacher.Attached.Item1.Entity);
        Assert.Equal(EntityState.Added, testAttacher.Attached.Item2);
    }

    [Fact]
    public void Handles_notification_of_principal_key_change()
    {
        var contextServices = CreateContextServices(BuildNotifyingModel());

        var stateManager = contextServices.GetRequiredService<IStateManager>();

        var category = new NotifyingCategory { Id = -1, PrincipalId = 77 };
        var entry = stateManager.GetOrCreateEntry(category);
        entry.SetEntityState(EntityState.Added);

        category.PrincipalId = 78;

        var testListener = contextServices.GetRequiredService<TestRelationshipListener>();

        Assert.Same(entry, testListener.KeyChange.Item1);
        Assert.Same(entry.EntityType.FindProperty("PrincipalId")!, testListener.KeyChange.Item2);
        Assert.Single(testListener.KeyChange.Item3);
        Assert.Empty(testListener.KeyChange.Item4);
        Assert.Equal(77, testListener.KeyChange.Item5);
        Assert.Equal(78, testListener.KeyChange.Item6);

        Assert.Null(testListener.ReferenceChange);
        Assert.Null(testListener.CollectionChange);
    }

    [Fact]
    public void Handles_notification_of_principal_key_changing_back_to_original_value()
    {
        var contextServices = CreateContextServices(BuildNotifyingModel());

        var stateManager = contextServices.GetRequiredService<IStateManager>();

        var category = new NotifyingCategory { Id = -1, PrincipalId = 77 };
        var entry = stateManager.GetOrCreateEntry(category);
        entry.SetEntityState(EntityState.Added);

        category.PrincipalId = 78;
        category.PrincipalId = 77;

        var testListener = contextServices.GetRequiredService<TestRelationshipListener>();

        Assert.Same(entry, testListener.KeyChange.Item1);
        Assert.Same(entry.EntityType.FindProperty("PrincipalId")!, testListener.KeyChange.Item2);
        Assert.Single(testListener.KeyChange.Item3);
        Assert.Empty(testListener.KeyChange.Item4);
        Assert.Equal(78, testListener.KeyChange.Item5);
        Assert.Equal(77, testListener.KeyChange.Item6);

        Assert.Null(testListener.ReferenceChange);
        Assert.Null(testListener.CollectionChange);
    }

    [Fact]
    public void Handles_notification_of_primary_key_change()
    {
        var contextServices = CreateContextServices(BuildNotifyingModel());

        var stateManager = contextServices.GetRequiredService<IStateManager>();

        var category = new NotifyingCategory
        {
            Id = -1,
            TagId = 777,
            PrincipalId = 778
        };
        var entry = stateManager.GetOrCreateEntry(category);
        entry.SetEntityState(EntityState.Added);

        category.Id = 78;

        var testListener = contextServices.GetRequiredService<TestRelationshipListener>();

        Assert.Same(entry, testListener.KeyChange.Item1);
        Assert.Same(entry.EntityType.FindProperty("Id")!, testListener.KeyChange.Item2);
        Assert.Single(testListener.KeyChange.Item3);
        Assert.Empty(testListener.KeyChange.Item4);
        Assert.Equal(-1, testListener.KeyChange.Item5);
        Assert.Equal(78, testListener.KeyChange.Item6);

        Assert.Null(testListener.ReferenceChange);
        Assert.Null(testListener.CollectionChange);
    }

    [Fact]
    public void Handles_notification_of_no_change_to_principal_key()
    {
        var contextServices = CreateContextServices(BuildNotifyingModel());

        var stateManager = contextServices.GetRequiredService<IStateManager>();

        var category = new NotifyingCategory { Id = -1, PrincipalId = 77 };
        var entry = stateManager.GetOrCreateEntry(category);
        entry.SetEntityState(EntityState.Added);

        category.PrincipalId = 77;

        var testListener = contextServices.GetRequiredService<TestRelationshipListener>();

        Assert.Null(testListener.KeyChange);
        Assert.Null(testListener.ReferenceChange);
        Assert.Null(testListener.CollectionChange);
    }

    [Fact]
    public void Handles_notification_of_foreign_key_change()
    {
        var contextServices = CreateContextServices(BuildNotifyingModel());

        var stateManager = contextServices.GetRequiredService<IStateManager>();

        var product = new NotifyingProduct { Id = Guid.NewGuid(), DependentId = 77 };
        var entry = stateManager.GetOrCreateEntry(product);
        entry.SetEntityState(EntityState.Unchanged);

        product.DependentId = 78;

        var testListener = contextServices.GetRequiredService<TestRelationshipListener>();

        Assert.Same(entry, testListener.KeyChange.Item1);
        Assert.Same(entry.EntityType.FindProperty("DependentId")!, testListener.KeyChange.Item2);
        Assert.Empty(testListener.KeyChange.Item3);
        Assert.Single(testListener.KeyChange.Item4);
        Assert.Equal(77, testListener.KeyChange.Item5);
        Assert.Equal(78, testListener.KeyChange.Item6);

        Assert.Null(testListener.ReferenceChange);
        Assert.Null(testListener.CollectionChange);
    }

    [Fact]
    public void Handles_notification_of_foreign_key_changing_back_to_original_value()
    {
        var contextServices = CreateContextServices(BuildNotifyingModel());

        var stateManager = contextServices.GetRequiredService<IStateManager>();

        var product = new NotifyingProduct { Id = Guid.NewGuid(), DependentId = 77 };
        var entry = stateManager.GetOrCreateEntry(product);
        entry.SetEntityState(EntityState.Unchanged);

        product.DependentId = 78;
        product.DependentId = 77;

        var testListener = contextServices.GetRequiredService<TestRelationshipListener>();

        Assert.Same(entry, testListener.KeyChange.Item1);
        Assert.Same(entry.EntityType.FindProperty("DependentId")!, testListener.KeyChange.Item2);
        Assert.Empty(testListener.KeyChange.Item3);
        Assert.Single(testListener.KeyChange.Item4);
        Assert.Equal(78, testListener.KeyChange.Item5);
        Assert.Equal(77, testListener.KeyChange.Item6);

        Assert.Null(testListener.ReferenceChange);
        Assert.Null(testListener.CollectionChange);
    }

    [Fact]
    public void Handles_notification_of_no_change_to_foreign_key()
    {
        var contextServices = CreateContextServices(BuildNotifyingModel());

        var stateManager = contextServices.GetRequiredService<IStateManager>();

        var product = new NotifyingProduct { Id = Guid.NewGuid(), DependentId = 77 };
        var entry = stateManager.GetOrCreateEntry(product);
        entry.SetEntityState(EntityState.Unchanged);

        product.DependentId = 77;

        var testListener = contextServices.GetRequiredService<TestRelationshipListener>();

        Assert.Null(testListener.KeyChange);
        Assert.Null(testListener.ReferenceChange);
        Assert.Null(testListener.CollectionChange);
    }

    [Fact]
    public void Handles_notification_of_reference_navigation_change()
    {
        var contextServices = CreateContextServices(BuildNotifyingModel());

        var stateManager = contextServices.GetRequiredService<IStateManager>();

        var originalCategory = new NotifyingCategory { Id = 66, PrincipalId = 1 };
        var product = new NotifyingProduct
        {
            Id = Guid.NewGuid(),
            Category = originalCategory,
            DependentId = 1
        };
        var entry = stateManager.GetOrCreateEntry(product);
        entry.SetEntityState(EntityState.Unchanged);

        var newCategory = new NotifyingCategory { Id = 67, PrincipalId = 2 };
        product.Category = newCategory;

        var testListener = contextServices.GetRequiredService<TestRelationshipListener>();

        Assert.Same(entry, testListener.ReferenceChange.Item1);
        Assert.Same(entry.EntityType.FindNavigation("Category")!, testListener.ReferenceChange.Item2);
        Assert.Equal(originalCategory, testListener.ReferenceChange.Item3);
        Assert.Equal(newCategory, testListener.ReferenceChange.Item4);

        Assert.Equal("DependentId", testListener.KeyChange.Item2.Name);
        Assert.Equal(1, testListener.KeyChange.Item5);
        Assert.Equal(2, testListener.KeyChange.Item6);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Handles_notification_of_reference_navigation_changing_back_to_original_value(bool useNull)
    {
        var contextServices = CreateContextServices(BuildNotifyingModel());

        var stateManager = contextServices.GetRequiredService<IStateManager>();

        var originalCategory = new NotifyingCategory
        {
            Id = 77,
            PrincipalId = 1,
            TagId = 777
        };
        var product = new NotifyingProduct
        {
            Id = Guid.NewGuid(),
            Category = originalCategory,
            DependentId = 1
        };
        var entry = stateManager.GetOrCreateEntry(product);
        entry.SetEntityState(EntityState.Unchanged);

        var newCategory = useNull
            ? null
            : new NotifyingCategory
            {
                Id = 78,
                PrincipalId = 2,
                TagId = 778
            };

        product.Category = newCategory!;
        product.Category = originalCategory;

        var testListener = contextServices.GetRequiredService<TestRelationshipListener>();

        Assert.Same(entry, testListener.ReferenceChange.Item1);
        Assert.Same(entry.EntityType.FindNavigation("Category")!, testListener.ReferenceChange.Item2);
        Assert.Equal(newCategory, testListener.ReferenceChange.Item3);
        Assert.Equal(originalCategory, testListener.ReferenceChange.Item4);

        Assert.Equal("DependentId", testListener.KeyChange.Item2.Name);
        Assert.Equal(useNull ? null : 2, testListener.KeyChange.Item5);
        Assert.Equal(1, testListener.KeyChange.Item6);
    }

    [Fact]
    public void Handles_notification_of_no_change_to_reference_navigation()
    {
        var contextServices = CreateContextServices(BuildNotifyingModel());

        var stateManager = contextServices.GetRequiredService<IStateManager>();

        var category = new NotifyingCategory { Id = 77, PrincipalId = 1 };
        var product = new NotifyingProduct
        {
            Id = Guid.NewGuid(),
            Category = category,
            DependentId = 1
        };
        var entry = stateManager.GetOrCreateEntry(product);
        entry.SetEntityState(EntityState.Unchanged);

        product.Category = category;

        var testListener = contextServices.GetRequiredService<TestRelationshipListener>();

        Assert.Null(testListener.ReferenceChange);
        Assert.Null(testListener.CollectionChange);
        Assert.Null(testListener.KeyChange);
    }

    [Fact]
    public void Handles_notification_of_adding_to_collection_navigation()
    {
        var contextServices = CreateContextServices(BuildNotifyingModel());

        var stateManager = contextServices.GetRequiredService<IStateManager>();

        var product1 = new NotifyingProduct { Id = Guid.NewGuid(), DependentId = 77 };
        var product2 = new NotifyingProduct { Id = Guid.NewGuid(), DependentId = 77 };
        var category = new NotifyingCategory
        {
            Id = 1,
            PrincipalId = 77,
            Products = { product1, product2 }
        };
        var entry = stateManager.GetOrCreateEntry(category);
        entry.SetEntityState(EntityState.Unchanged);

        var product3 = new NotifyingProduct { Id = Guid.NewGuid(), DependentId = 77 };
        category.Products.Add(product3);

        var testListener = contextServices.GetRequiredService<TestRelationshipListener>();

        Assert.Same(entry, testListener.CollectionChange.Item1);
        Assert.Same(entry.EntityType.FindNavigation("Products")!, testListener.CollectionChange.Item2);
        Assert.Equal([product3], testListener.CollectionChange.Item3);
        Assert.Empty(testListener.CollectionChange.Item4);

        var productEntry = stateManager.GetOrCreateEntry(product3);
        Assert.Same(productEntry, testListener.ReferenceChange.Item1);
        Assert.Same(productEntry.EntityType.FindNavigation("Category")!, testListener.ReferenceChange.Item2);
        Assert.Null(testListener.ReferenceChange.Item3);
        Assert.Equal(category, testListener.ReferenceChange.Item4);

        Assert.Null(testListener.KeyChange);
    }

    [Fact]
    public void Handles_notification_of_removing_from_collection_navigation()
    {
        var contextServices = CreateContextServices(BuildNotifyingModel());

        var stateManager = contextServices.GetRequiredService<IStateManager>();

        var product1 = new NotifyingProduct { Id = Guid.NewGuid(), DependentId = 77 };
        var product2 = new NotifyingProduct { Id = Guid.NewGuid(), DependentId = 77 };
        var category = new NotifyingCategory
        {
            Id = 1,
            PrincipalId = 77,
            Products = { product1, product2 }
        };
        var entry = stateManager.GetOrCreateEntry(category);
        entry.SetEntityState(EntityState.Unchanged);

        product1.Category = category;
        product2.Category = category;

        category.Products.Remove(product1);

        var testListener = contextServices.GetRequiredService<TestRelationshipListener>();

        Assert.Same(entry, testListener.CollectionChange.Item1);
        Assert.Same(entry.EntityType.FindNavigation("Products")!, testListener.CollectionChange.Item2);
        Assert.Empty(testListener.CollectionChange.Item3);
        Assert.Equal([product1], testListener.CollectionChange.Item4);

        Assert.Null(testListener.ReferenceChange);
        Assert.Null(testListener.KeyChange);
    }

    [Fact]
    public void Brings_in_single_new_entity_on_notification_of_set_on_reference_navigation()
    {
        var contextServices = CreateContextServices(BuildNotifyingModel());

        var stateManager = contextServices.GetRequiredService<IStateManager>();

        var originalCategory = new NotifyingCategory { PrincipalId = 1 };
        var product = new NotifyingProduct
        {
            Id = Guid.NewGuid(),
            Category = originalCategory,
            DependentId = 1
        };
        var entry = stateManager.GetOrCreateEntry(product);
        entry.SetEntityState(EntityState.Unchanged);

        var newCategory = new NotifyingCategory { PrincipalId = 2, Tag = new NotifyingCategoryTag() };
        product.Category = newCategory;

        var testAttacher = (TestAttacher)contextServices.GetRequiredService<IEntityGraphAttacher>();

        Assert.Same(newCategory, testAttacher.Attached.Item1.Entity);
        Assert.Equal(EntityState.Added, testAttacher.Attached.Item2);
    }

    [Fact]
    public void Brings_in_new_entity_on_notification_of_set_on_principal_of_one_to_one_navigation()
    {
        var contextServices = CreateContextServices(BuildNotifyingModel());

        var stateManager = contextServices.GetRequiredService<IStateManager>();

        var category = new NotifyingCategory
        {
            Id = 1,
            TagId = 77,
            PrincipalId = 777
        };
        var entry = stateManager.GetOrCreateEntry(category);
        entry.SetEntityState(EntityState.Unchanged);

        var tag = new NotifyingCategoryTag { Id = 2 };
        category.Tag = tag;

        var testAttacher = (TestAttacher)contextServices.GetRequiredService<IEntityGraphAttacher>();

        Assert.Same(tag, testAttacher.Attached.Item1.Entity);
        Assert.Equal(EntityState.Added, testAttacher.Attached.Item2);
    }

    [Fact]
    public void Brings_in_new_entity_on_notification_of_set_on_dependent_of_one_to_one_navigation()
    {
        var contextServices = CreateContextServices(BuildNotifyingModel());

        var stateManager = contextServices.GetRequiredService<IStateManager>();

        var tag = new NotifyingCategoryTag { Id = 1 };
        var entry = stateManager.GetOrCreateEntry(tag);
        entry.SetEntityState(EntityState.Unchanged);

        var category = new NotifyingCategory { PrincipalId = 777, TagId = 77 };
        tag.Category = category;

        var testAttacher = (TestAttacher)contextServices.GetRequiredService<IEntityGraphAttacher>();

        Assert.Same(category, testAttacher.Attached.Item1.Entity);
        Assert.Equal(EntityState.Added, testAttacher.Attached.Item2);
    }

    [Fact]
    public void Brings_in_single_new_entity_on_notification_of_set_on_collection_navigation()
    {
        var contextServices = CreateContextServices(BuildNotifyingModel());

        var stateManager = contextServices.GetRequiredService<IStateManager>();

        var product1 = new NotifyingProduct { Id = Guid.NewGuid(), DependentId = 77 };
        var product2 = new NotifyingProduct { Id = Guid.NewGuid(), DependentId = 77 };
        var category = new NotifyingCategory
        {
            Id = 1,
            PrincipalId = 77,
            Products = { product1, product2 }
        };
        var entry = stateManager.GetOrCreateEntry(category);
        entry.SetEntityState(EntityState.Unchanged);

        var product3 = new NotifyingProduct { Tag = new NotifyingProductTag() };
        category.Products.Add(product3);

        var testAttacher = (TestAttacher)contextServices.GetRequiredService<IEntityGraphAttacher>();

        Assert.Same(product3, testAttacher.Attached.Item1.Entity);
        Assert.Equal(EntityState.Added, testAttacher.Attached.Item2);
    }

    [Fact]
    public void Brings_in_new_entity_on_notification_of_set_on_principal_of_one_to_one_self_ref()
    {
        var contextServices = CreateContextServices(BuildNotifyingModel());

        var stateManager = contextServices.GetRequiredService<IStateManager>();

        var wife = new NotifyingPerson();
        var entry = stateManager.GetOrCreateEntry(wife);
        entry.SetEntityState(EntityState.Added);

        var husband = new NotifyingPerson();
        wife.Husband = husband;

        var testAttacher = (TestAttacher)contextServices.GetRequiredService<IEntityGraphAttacher>();

        Assert.Same(husband, testAttacher.Attached.Item1.Entity);
        Assert.Equal(EntityState.Added, testAttacher.Attached.Item2);
    }

    [Fact]
    public void Brings_in_new_entity_on_notification_of_set_on_dependent_of_one_to_one_self_ref()
    {
        var contextServices = CreateContextServices(BuildNotifyingModel());

        var stateManager = contextServices.GetRequiredService<IStateManager>();

        var husband = new NotifyingPerson();
        var entry = stateManager.GetOrCreateEntry(husband);
        entry.SetEntityState(EntityState.Added);

        var wife = new NotifyingPerson();
        husband.Wife = wife;

        var testAttacher = (TestAttacher)contextServices.GetRequiredService<IEntityGraphAttacher>();

        Assert.Same(wife, testAttacher.Attached.Item1.Entity);
        Assert.Equal(EntityState.Added, testAttacher.Attached.Item2);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Detects_change_of_nullable_collection_navigation_between_null_and_non_null(bool startNull, bool withChild)
    {
        using var context = new NullableCollectionNavigationContext();
        var parent = new NullableCollectionParent
        {
            Id = 1,
            Children = startNull ? null : withChild ? [new NullableCollectionChild { Id = 2 }] : []
        };
        context.Attach(parent);
        Assert.Equal(EntityState.Unchanged, context.Entry(parent).State);

        parent.Children = startNull ? [] : null;
        context.ChangeTracker.DetectChanges();

        Assert.Equal(EntityState.Modified, context.Entry(parent).State);
        Assert.True(NullableCollectionTestHelpers.IsChildrenModified(context, parent));
    }

    [Fact]
    public void Ignores_replacement_of_nullable_collection_navigation_by_another_non_null_collection()
    {
        using var context = new NullableCollectionNavigationContext();
        var parent = new NullableCollectionParent { Id = 1, Children = [] };
        context.Attach(parent);

        parent.Children = [new NullableCollectionChild { Id = 2 }];
        context.ChangeTracker.DetectChanges();

        Assert.Equal(EntityState.Unchanged, context.Entry(parent).State);
        Assert.False(NullableCollectionTestHelpers.IsChildrenModified(context, parent));
    }

    [Fact]
    public void Ignores_change_from_empty_to_null_of_collection_navigation_that_is_not_nullable()
    {
        using var context = new NotNullableCollectionNavigationContext();
        var parent = new NullableCollectionParent { Id = 1, Children = [] };
        context.Attach(parent);

        parent.Children = null;
        context.ChangeTracker.DetectChanges();

        Assert.Equal(EntityState.Unchanged, context.Entry(parent).State);
        Assert.False(NullableCollectionTestHelpers.IsChildrenModified(context, parent));
    }

    [Fact]
    public void Reverting_a_nullness_change_before_saving_keeps_the_modification_like_for_a_property()
    {
        using var context = new NullableCollectionNavigationContext();
        var parent = new NullableCollectionParent { Id = 1, Children = [] };
        context.Attach(parent);

        parent.Children = null;
        context.ChangeTracker.DetectChanges();
        Assert.Equal(EntityState.Modified, context.Entry(parent).State);

        parent.Children = [];
        context.ChangeTracker.DetectChanges();

        Assert.Equal(EntityState.Modified, context.Entry(parent).State);
        Assert.True(NullableCollectionTestHelpers.IsChildrenModified(context, parent));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Unmodifying_a_nullable_collection_navigation_through_the_internal_entry_reverts_and_is_not_detected_again(
        bool detectChanges)
    {
        using var context = new NullableCollectionNavigationContext();
        var children = new List<NullableCollectionChild>();
        var parent = new NullableCollectionParent { Id = 1, Children = children };
        context.Attach(parent);
        parent.Children = null;
        context.ChangeTracker.DetectChanges();
        Assert.Equal(EntityState.Modified, context.Entry(parent).State);

        var entry = context.Entry(parent);
        entry.GetInfrastructure().SetNavigationModified(
            (INavigation)entry.Metadata.FindNavigation(nameof(NullableCollectionParent.Children))!, isModified: false);
        if (detectChanges)
        {
            context.ChangeTracker.DetectChanges();
        }

        Assert.Same(children, parent.Children);
        Assert.Equal(EntityState.Unchanged, context.Entry(parent).State);
        Assert.False(NullableCollectionTestHelpers.IsChildrenModified(context, parent));
    }

    [Fact]
    public void Unmodifying_a_nullable_collection_navigation_can_accept_the_current_value_instead_of_reverting()
    {
        using var context = new NullableCollectionNavigationContext();
        var parent = new NullableCollectionParent { Id = 1, Children = [] };
        context.Attach(parent);
        parent.Children = null;
        context.ChangeTracker.DetectChanges();

        var entry = context.Entry(parent);
        entry.GetInfrastructure().SetNavigationModified(
            (INavigation)entry.Metadata.FindNavigation(nameof(NullableCollectionParent.Children))!, isModified: false, acceptChanges: true);
        context.ChangeTracker.DetectChanges();

        Assert.Null(parent.Children);
        Assert.Equal(EntityState.Unchanged, context.Entry(parent).State);
        Assert.False(NullableCollectionTestHelpers.IsChildrenModified(context, parent));
    }

    [Fact]
    public void Unmodifying_an_unrelated_property_does_not_revert_a_nullness_change()
    {
        using var context = new NullableCollectionNavigationContext();
        var parent = new NullableCollectionParent { Id = 1, Name = "A", Children = [] };
        context.Attach(parent);

        parent.Name = "B";
        parent.Children = null;
        context.ChangeTracker.DetectChanges();
        Assert.Equal(EntityState.Modified, context.Entry(parent).State);

        context.Entry(parent).Property(p => p.Name).IsModified = false;

        Assert.Equal(EntityState.Modified, context.Entry(parent).State);
        Assert.True(NullableCollectionTestHelpers.IsChildrenModified(context, parent));
    }

    [Fact]
    public void Detecting_nullness_changes_repeatedly_keeps_the_same_result()
    {
        using var context = new NullableCollectionNavigationContext();
        var parent = new NullableCollectionParent { Id = 1, Children = [] };
        context.Attach(parent);

        parent.Children = null;
        context.ChangeTracker.DetectChanges();
        context.ChangeTracker.DetectChanges();

        Assert.Equal(EntityState.Modified, context.Entry(parent).State);
        Assert.True(NullableCollectionTestHelpers.IsChildrenModified(context, parent));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Accepting_a_nullness_change_resets_the_baseline(bool save)
    {
        using var context = new NullableCollectionNavigationContext();
        var parent = new NullableCollectionParent { Id = 1, Children = [] };
        if (save)
        {
            context.Add(parent);
            context.SaveChanges();
            Assert.Equal(EntityState.Unchanged, context.Entry(parent).State);
        }
        else
        {
            context.Attach(parent);
        }

        parent.Children = null;
        context.ChangeTracker.DetectChanges();
        Assert.True(NullableCollectionTestHelpers.IsChildrenModified(context, parent));

        if (save)
        {
            context.SaveChanges();
        }
        else
        {
            context.ChangeTracker.AcceptAllChanges();
        }

        Assert.Equal(EntityState.Unchanged, context.Entry(parent).State);
        Assert.False(NullableCollectionTestHelpers.IsChildrenModified(context, parent));

        context.ChangeTracker.DetectChanges();
        Assert.Equal(EntityState.Unchanged, context.Entry(parent).State);

        parent.Children = [];
        context.ChangeTracker.DetectChanges();

        Assert.Equal(EntityState.Modified, context.Entry(parent).State);
        Assert.True(NullableCollectionTestHelpers.IsChildrenModified(context, parent));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Setting_state_to_Modified_flags_a_nullable_collection_navigation(bool empty)
    {
        using var context = new NullableCollectionNavigationContext();
        var parent = new NullableCollectionParent { Id = 1, Children = empty ? [] : null };
        context.Attach(parent);
        Assert.False(NullableCollectionTestHelpers.IsChildrenModified(context, parent));

        context.Entry(parent).State = EntityState.Modified;

        Assert.Equal(EntityState.Modified, context.Entry(parent).State);
        Assert.True(NullableCollectionTestHelpers.IsChildrenModified(context, parent));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Update_flags_a_collection_navigation_of_a_disconnected_entity_only_if_nullable(bool nullable)
    {
        using DbContext context = nullable
            ? new NullableCollectionNavigationContext()
            : new NotNullableCollectionNavigationContext();
        var parent = new NullableCollectionParent { Id = 1, Children = null };

        context.Update(parent);

        Assert.Equal(EntityState.Modified, context.Entry(parent).State);
        Assert.Equal(nullable, NullableCollectionTestHelpers.IsChildrenModified(context, parent));
    }

    [Fact]
    public void Flag_of_a_nullable_collection_navigation_set_by_an_explicit_Modified_state_survives_DetectChanges()
    {
        using var context = new NullableCollectionNavigationContext();
        var parent = new NullableCollectionParent { Id = 1, Children = null };
        context.Update(parent);

        context.ChangeTracker.DetectChanges();

        Assert.Equal(EntityState.Modified, context.Entry(parent).State);
        Assert.True(NullableCollectionTestHelpers.IsChildrenModified(context, parent));
    }

    [Theory]
    [InlineData(EntityState.Unchanged)]
    [InlineData(EntityState.Added)]
    public void Setting_state_from_Modified_clears_the_flag_of_a_nullable_collection_navigation(EntityState state)
    {
        using var context = new NullableCollectionNavigationContext();
        var parent = new NullableCollectionParent { Id = 1, Children = null };
        context.Update(parent);
        Assert.True(NullableCollectionTestHelpers.IsChildrenModified(context, parent));

        context.Entry(parent).State = state;

        Assert.Equal(state, context.Entry(parent).State);
        Assert.False(NullableCollectionTestHelpers.IsChildrenModified(context, parent));
        Assert.False(context.Entry(parent).Collection(p => p.Children!).IsModified);
    }

    [Fact]
    public void Saving_an_explicitly_modified_entity_clears_the_flag_of_a_nullable_collection_navigation()
    {
        using var context = new NullableCollectionNavigationContext();
        var parent = new NullableCollectionParent { Id = 1, Children = [] };
        context.Add(parent);
        context.SaveChanges();

        context.Entry(parent).State = EntityState.Modified;
        Assert.True(NullableCollectionTestHelpers.IsChildrenModified(context, parent));

        context.SaveChanges();

        Assert.Equal(EntityState.Unchanged, context.Entry(parent).State);
        Assert.False(NullableCollectionTestHelpers.IsChildrenModified(context, parent));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Setting_the_original_value_of_a_nullable_collection_navigation_to_null_detects_a_nullness_change(bool startNull)
    {
        using var context = new NullableCollectionNavigationContext();
        var parent = new NullableCollectionParent { Id = 1, Children = startNull ? null : [] };
        context.Attach(parent);
        Assert.False(NullableCollectionTestHelpers.IsChildrenModified(context, parent));

        var entry = context.Entry(parent);
        entry.GetInfrastructure().SetOriginalValue(entry.Metadata.FindNavigation(nameof(NullableCollectionParent.Children))!, null);

        // Setting the original value to match the current value is not a change.
        Assert.Equal(startNull ? EntityState.Unchanged : EntityState.Modified, context.Entry(parent).State);
        Assert.Equal(!startNull, NullableCollectionTestHelpers.IsChildrenModified(context, parent));
    }

    [Fact]
    public void Setting_the_original_value_of_a_nullable_collection_navigation_does_not_unmodify_a_detected_change()
    {
        using var context = new NullableCollectionNavigationContext();
        var parent = new NullableCollectionParent { Id = 1, Children = [] };
        context.Attach(parent);
        parent.Children = null;
        context.ChangeTracker.DetectChanges();
        Assert.True(NullableCollectionTestHelpers.IsChildrenModified(context, parent));

        var entry = context.Entry(parent);
        entry.GetInfrastructure().SetOriginalValue(entry.Metadata.FindNavigation(nameof(NullableCollectionParent.Children))!, null);

        // Like for properties, changing the original value does not unmodify what was already modified.
        Assert.True(NullableCollectionTestHelpers.IsChildrenModified(context, parent));
    }

    [Fact]
    public void Setting_state_to_Unchanged_after_a_detected_nullness_change_is_not_detected_again()
    {
        using var context = new NullableCollectionNavigationContext();
        var parent = new NullableCollectionParent { Id = 1, Children = [new NullableCollectionChild { Id = 2 }] };
        context.Attach(parent);
        parent.Children = null;
        context.ChangeTracker.DetectChanges();
        Assert.True(NullableCollectionTestHelpers.IsChildrenModified(context, parent));

        context.Entry(parent).State = EntityState.Unchanged;
        context.ChangeTracker.DetectChanges();

        Assert.Equal(EntityState.Unchanged, context.Entry(parent).State);
        Assert.False(NullableCollectionTestHelpers.IsChildrenModified(context, parent));
    }

    [Fact]
    public void Detects_nullness_change_of_an_entity_with_more_original_values_than_fit_in_one_snapshot()
    {
        using var context = new ManyPropertiesNullableCollectionContext();
        var parent = new NullableCollectionParent { Id = 1, Children = [] };
        context.Attach(parent);
        var entry = context.Entry(parent);
        entry.Property<int>("P27").CurrentValue = 27;
        entry.Property<int>("P27").OriginalValue = 27;

        parent.Children = null;
        context.ChangeTracker.DetectChanges();

        // The original values are split across several snapshots, and the navigation starts the second one
        Assert.Equal(EntityState.Modified, entry.State);
        Assert.True(NullableCollectionTestHelpers.IsChildrenModified(context, parent));
        Assert.NotNull(((InternalEntityEntry)entry.GetInfrastructure()).GetOriginalValue(entry.Metadata.FindNavigation("Children")!));
        Assert.Equal(27, entry.Property<int>("P27").OriginalValue);
    }

    private class ManyPropertiesNullableCollectionContext : NullableCollectionNavigationContext
    {
        protected internal override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // With Id and Name, the navigation is the 31st original value
            for (var i = 0; i < Snapshot.MaxGenericTypes - 2; i++)
            {
                modelBuilder.Entity<NullableCollectionParent>().Property<int>("P" + i);
            }
        }
    }

    [Fact]
    public void Setting_state_to_Unchanged_rejects_a_nullness_change_like_a_property_change()
    {
        using var context = new NullableCollectionNavigationContext();
        var parent = new NullableCollectionParent { Id = 1, Name = "A", Children = null };
        context.Attach(parent);

        // Neither change has been detected yet
        parent.Children = [];
        parent.Name = "B";
        context.Entry(parent).State = EntityState.Modified;
        context.Entry(parent).State = EntityState.Unchanged;
        context.ChangeTracker.DetectChanges();

        Assert.Equal("A", parent.Name);
        Assert.Null(parent.Children);
        Assert.Equal(EntityState.Unchanged, context.Entry(parent).State);
        Assert.False(NullableCollectionTestHelpers.IsChildrenModified(context, parent));
    }

    [Fact]
    public void Setting_an_Added_entity_with_a_nullness_change_to_Unchanged_accepts_the_change()
    {
        using var context = new NullableCollectionNavigationContext();
        var parent = new NullableCollectionParent { Id = 1, Children = null };
        context.Add(parent);
        parent.Children = [];
        context.ChangeTracker.DetectChanges();

        context.Entry(parent).State = EntityState.Unchanged;
        context.ChangeTracker.DetectChanges();

        Assert.NotNull(parent.Children);
        Assert.Equal(EntityState.Unchanged, context.Entry(parent).State);
        Assert.False(NullableCollectionTestHelpers.IsChildrenModified(context, parent));
    }

    [Fact]
    public void Original_value_of_a_nullable_collection_navigation_is_not_a_copy_of_the_collection()
    {
        using var context = new NullableCollectionNavigationContext();
        var children = new List<NullableCollectionChild> { new() { Id = 2 } };
        var parent = new NullableCollectionParent { Id = 1, Children = children };
        context.Attach(parent);

        var entry = context.Entry(parent);
        var original = entry.GetInfrastructure().GetOriginalValue(
            entry.Metadata.FindNavigation(nameof(NullableCollectionParent.Children))!);

        Assert.Same(children, original);
    }

    [Fact]
    public void Detects_nullness_change_of_a_navigation_declared_on_a_base_type_for_a_derived_entity()
    {
        using var context = new DerivedNullableCollectionNavigationContext();
        var parent = new DerivedNullableCollectionParent { Id = 1, Children = [], Extra = "X" };
        context.Attach(parent);
        Assert.False(NullableCollectionTestHelpers.IsChildrenModified(context, parent));

        parent.Children = null;
        context.ChangeTracker.DetectChanges();

        Assert.Equal(EntityState.Modified, context.Entry(parent).State);
        Assert.True(NullableCollectionTestHelpers.IsChildrenModified(context, parent));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Detects_nullness_change_of_a_snapshot_tracked_derived_entity_whose_base_type_uses_notifications(bool startNull)
    {
        using var context = new MixedStrategiesNullableCollectionContext();
        Assert.Equal(
            ChangeTrackingStrategy.Snapshot,
            context.Model.FindEntityType(typeof(DerivedNotifyingNullableCollectionParent))!.GetChangeTrackingStrategy());

        var parent = new DerivedNotifyingNullableCollectionParent { Id = 1, Children = startNull ? null : [] };
        context.Attach(parent);
        Assert.False(NullableCollectionTestHelpers.IsChildrenModified(context, parent));

        parent.Children = startNull ? [] : null;
        context.ChangeTracker.DetectChanges();

        Assert.Equal(EntityState.Modified, context.Entry(parent).State);
        Assert.True(NullableCollectionTestHelpers.IsChildrenModified(context, parent));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Detects_nullness_change_of_a_notifying_base_entity_whose_derived_type_uses_snapshot_tracking(bool startNull)
    {
        using var context = new MixedStrategiesNullableCollectionContext();
        var parent = new NotifyingNullableCollectionParent { Id = 1, Children = startNull ? null : [] };
        context.Attach(parent);
        Assert.False(NullableCollectionTestHelpers.IsChildrenModified(context, parent));

        parent.Children = startNull ? [] : null;

        Assert.Equal(EntityState.Modified, context.Entry(parent).State);
        Assert.True(NullableCollectionTestHelpers.IsChildrenModified(context, parent));

        // Changing it back is not a nullness change from the original value, but, like for a property, the navigation stays modified
        parent.Children = startNull ? null : [];
        context.ChangeTracker.DetectChanges();
        Assert.True(NullableCollectionTestHelpers.IsChildrenModified(context, parent));
    }

    [Fact]
    public void Nullness_change_of_a_derived_entity_does_not_affect_its_other_properties()
    {
        using var context = new DerivedNullableCollectionNavigationContext();
        var parent = new DerivedNullableCollectionParent { Id = 1, Children = [], Extra = "X" };
        context.Attach(parent);

        parent.Children = null;
        context.ChangeTracker.DetectChanges();

        var entry = context.Entry(parent);
        Assert.False(entry.Property(p => p.Extra).IsModified);
        Assert.False(entry.Property(p => p.Name).IsModified);
    }

    [Fact]
    public void Changing_the_nullness_of_an_Added_entity_does_not_flag_the_navigation()
    {
        using var context = new NullableCollectionNavigationContext();
        var parent = new NullableCollectionParent { Id = 1, Children = null };
        context.Add(parent);

        parent.Children = [];
        context.ChangeTracker.DetectChanges();

        Assert.Equal(EntityState.Added, context.Entry(parent).State);
        Assert.False(NullableCollectionTestHelpers.IsChildrenModified(context, parent));
    }

    [Fact]
    public void Deleting_an_entity_with_a_detected_nullness_change_saves_without_error()
    {
        using var context = new NullableCollectionNavigationContext();
        var parent = new NullableCollectionParent { Id = 1, Children = [] };
        context.Add(parent);
        context.SaveChanges();
        parent.Children = null;
        context.ChangeTracker.DetectChanges();
        Assert.True(NullableCollectionTestHelpers.IsChildrenModified(context, parent));

        context.Remove(parent);
        context.SaveChanges();

        Assert.Equal(EntityState.Detached, context.Entry(parent).State);
    }

    [Fact]
    public void Ignores_nullness_change_on_a_Deleted_entity()
    {
        using var context = new NullableCollectionNavigationContext();
        var parent = new NullableCollectionParent { Id = 1, Children = [] };
        context.Attach(parent);
        context.Entry(parent).State = EntityState.Deleted;

        parent.Children = null;
        context.ChangeTracker.DetectChanges();

        Assert.Equal(EntityState.Deleted, context.Entry(parent).State);
        Assert.False(NullableCollectionTestHelpers.IsChildrenModified(context, parent));
    }

    [Fact]
    public void Pending_change_from_null_to_empty_is_kept_by_a_second_DetectChanges()
    {
        using var context = new NullableCollectionNavigationContext();
        var parent = new NullableCollectionParent { Id = 1, Children = null };
        context.Attach(parent);
        parent.Children = [];
        context.ChangeTracker.DetectChanges();
        Assert.True(NullableCollectionTestHelpers.IsChildrenModified(context, parent));

        parent.Children = [new NullableCollectionChild { Id = 5 }];
        context.ChangeTracker.DetectChanges();

        Assert.Equal(EntityState.Modified, context.Entry(parent).State);
        Assert.True(NullableCollectionTestHelpers.IsChildrenModified(context, parent));
    }

    [Theory]
    [InlineData(ChangeTrackingStrategy.ChangedNotifications, false)]
    [InlineData(ChangeTrackingStrategy.ChangingAndChangedNotifications, false)]
    [InlineData(ChangeTrackingStrategy.ChangingAndChangedNotificationsWithOriginalValues, false)]
    [InlineData(ChangeTrackingStrategy.ChangedNotifications, true)]
    [InlineData(ChangeTrackingStrategy.ChangingAndChangedNotifications, true)]
    [InlineData(ChangeTrackingStrategy.ChangingAndChangedNotificationsWithOriginalValues, true)]
    public void Handles_notification_of_nullable_collection_navigation_change_between_null_and_empty(
        ChangeTrackingStrategy strategy,
        bool startNull)
    {
        using var context = NotifyingNullableCollectionContext.Create(strategy);
        var parent = new NotifyingNullableCollectionParent { Id = 1, Children = startNull ? null : [] };
        context.Attach(parent);
        Assert.Equal(EntityState.Unchanged, context.Entry(parent).State);

        parent.Children = startNull ? [] : null;

        Assert.Equal(EntityState.Modified, context.Entry(parent).State);
        Assert.True(NullableCollectionTestHelpers.IsChildrenModified(context, parent));
    }

    [Fact]
    public void Handles_notification_of_replacing_a_nullable_collection_navigation_with_another_collection_as_no_nullness_change()
    {
        using var context = NotifyingNullableCollectionContext.Create(ChangeTrackingStrategy.ChangedNotifications);
        var parent = new NotifyingNullableCollectionParent { Id = 1, Children = [] };
        context.Attach(parent);

        parent.Children = [new NotifyingNullableCollectionChild { Id = 2 }];

        Assert.Equal(EntityState.Unchanged, context.Entry(parent).State);
        Assert.False(NullableCollectionTestHelpers.IsChildrenModified(context, parent));
    }

    [Theory]
    [InlineData(ChangeTrackingStrategy.ChangedNotifications, true)]
    [InlineData(ChangeTrackingStrategy.ChangingAndChangedNotifications, true)]
    [InlineData(ChangeTrackingStrategy.ChangingAndChangedNotificationsWithOriginalValues, true)]
    [InlineData(ChangeTrackingStrategy.ChangedNotifications, false)]
    [InlineData(ChangeTrackingStrategy.ChangingAndChangedNotifications, false)]
    [InlineData(ChangeTrackingStrategy.ChangingAndChangedNotificationsWithOriginalValues, false)]
    public void Brings_in_elements_on_notification_of_a_populated_collection_assigned_to_a_nullable_collection_navigation(
        ChangeTrackingStrategy strategy,
        bool startNull)
    {
        using var context = NotifyingNullableCollectionContext.Create(strategy);
        var tracked = new NotifyingNullableCollectionChild { Id = 100 };
        var parent = new NotifyingNullableCollectionParent { Id = 1, Children = startNull ? null : [tracked] };
        context.Attach(parent);

        var child = new NotifyingNullableCollectionChild();
        parent.Children = startNull ? [child] : [tracked, child];

        Assert.Equal(EntityState.Added, context.Entry(child).State);
        Assert.Equal(1, context.Entry(child).Property<int>("NotifyingNullableCollectionParentId").CurrentValue);
        if (!startNull)
        {
            Assert.Equal(EntityState.Unchanged, context.Entry(tracked).State);
        }

        // Without original values, any assignment marks the navigation as modified
        Assert.Equal(
            startNull || strategy == ChangeTrackingStrategy.ChangingAndChangedNotifications,
            NullableCollectionTestHelpers.IsChildrenModified(context, parent));

        // Adding to the assigned collection is also tracked
        var another = new NotifyingNullableCollectionChild();
        parent.Children!.Add(another);
        Assert.Equal(EntityState.Added, context.Entry(another).State);
    }

    [Theory]
    [InlineData(ChangeTrackingStrategy.ChangedNotifications, true)]
    [InlineData(ChangeTrackingStrategy.ChangingAndChangedNotifications, true)]
    [InlineData(ChangeTrackingStrategy.ChangingAndChangedNotificationsWithOriginalValues, true)]
    [InlineData(ChangeTrackingStrategy.ChangedNotifications, false)]
    [InlineData(ChangeTrackingStrategy.ChangingAndChangedNotifications, false)]
    [InlineData(ChangeTrackingStrategy.ChangingAndChangedNotificationsWithOriginalValues, false)]
    public void Removes_elements_on_notification_of_a_populated_nullable_collection_navigation_being_replaced(
        ChangeTrackingStrategy strategy,
        bool toNull)
    {
        using var context = NotifyingNullableCollectionContext.Create(strategy);
        var removed = new NotifyingNullableCollectionChild { Id = 2 };
        var kept = new NotifyingNullableCollectionChild { Id = 3 };
        var parent = new NotifyingNullableCollectionParent { Id = 1, Children = [removed, kept] };
        context.Attach(parent);

        parent.Children = toNull ? null : [kept];

        // Like for snapshot change tracking, an owned element that is removed is deleted
        Assert.Equal(EntityState.Deleted, context.Entry(removed).State);
        Assert.Equal(toNull ? EntityState.Deleted : EntityState.Unchanged, context.Entry(kept).State);
    }

    [Theory]
    [InlineData(ChangeTrackingStrategy.ChangedNotifications)]
    [InlineData(ChangeTrackingStrategy.ChangingAndChangedNotifications)]
    [InlineData(ChangeTrackingStrategy.ChangingAndChangedNotificationsWithOriginalValues)]
    public void Removes_elements_on_notification_of_a_nullable_collection_navigation_replaced_more_than_once(
        ChangeTrackingStrategy strategy)
    {
        using var context = NotifyingNullableCollectionContext.Create(strategy);
        var parent = new NotifyingNullableCollectionParent { Id = 1, Children = [] };
        context.Attach(parent);

        var child = new NotifyingNullableCollectionChild();
        parent.Children = [child];
        Assert.Equal(EntityState.Added, context.Entry(child).State);

        // The elements of the collection that is replaced aren't the ones the navigation had originally
        parent.Children = null;
        Assert.Equal(EntityState.Detached, context.Entry(child).State);
        Assert.Single(context.ChangeTracker.Entries());
    }

    [Theory]
    [InlineData(ChangeTrackingStrategy.ChangedNotifications, false)]
    [InlineData(ChangeTrackingStrategy.ChangingAndChangedNotificationsWithOriginalValues, false)]
    [InlineData(ChangeTrackingStrategy.ChangedNotifications, true)]
    [InlineData(ChangeTrackingStrategy.ChangingAndChangedNotificationsWithOriginalValues, true)]
    public void Rejecting_a_nullness_change_on_notification_restores_the_elements_and_tracks_the_restored_collection(
        ChangeTrackingStrategy strategy,
        bool setUnchanged)
    {
        using var context = NotifyingNullableCollectionContext.Create(strategy);
        var child = new NotifyingNullableCollectionChild { Id = 2 };
        var children = new ObservableHashSet<NotifyingNullableCollectionChild> { child };
        var parent = new NotifyingNullableCollectionParent { Id = 1, Children = children };
        context.Attach(parent);

        parent.Children = null;
        Assert.Equal(EntityState.Deleted, context.Entry(child).State);

        if (setUnchanged)
        {
            context.Entry(parent).State = EntityState.Unchanged;
        }
        else
        {
            context.Entry(parent).Collection(p => p.Children!).IsModified = false;
        }

        Assert.Same(children, parent.Children);
        Assert.Equal(EntityState.Unchanged, context.Entry(parent).State);
        // Like an owned element that is removed and added back, the element is undeleted
        Assert.Equal(EntityState.Modified, context.Entry(child).State);

        var added = new NotifyingNullableCollectionChild();
        children.Add(added);
        Assert.Equal(EntityState.Added, context.Entry(added).State);
        Assert.Equal(3, context.ChangeTracker.Entries().Count());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Rejecting_a_nullness_change_restores_the_elements(bool setUnchanged)
    {
        using var context = new NullableCollectionNavigationContext();
        var child = new NullableCollectionChild { Id = 2 };
        var children = new List<NullableCollectionChild> { child };
        var parent = new NullableCollectionParent { Id = 1, Children = children };
        context.Attach(parent);

        parent.Children = null;
        context.ChangeTracker.DetectChanges();
        Assert.Equal(EntityState.Deleted, context.Entry(child).State);

        if (setUnchanged)
        {
            context.Entry(parent).State = EntityState.Unchanged;
        }
        else
        {
            context.Entry(parent).Collection(p => p.Children!).IsModified = false;
        }

        Assert.Same(children, parent.Children);
        Assert.Equal(EntityState.Unchanged, context.Entry(parent).State);
        // Like an owned element that is removed and added back, the element is undeleted
        Assert.Equal(EntityState.Modified, context.Entry(child).State);

        context.ChangeTracker.DetectChanges();
        Assert.Equal(EntityState.Unchanged, context.Entry(parent).State);
        Assert.Equal(EntityState.Modified, context.Entry(child).State);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Modified_flag_of_a_nullable_collection_whose_index_is_past_the_last_property_is_cleared(bool acceptChanges)
    {
        using var context = new ManyNullableCollectionsContext();
        var parent = new ManyNullableCollectionsParent { Id = 1, First = [], Second = [], Third = [] };
        context.Attach(parent);
        var entry = context.Entry(parent);

        // With a single property, the flag of the last navigation is stored in a slot that no property uses
        Assert.Equal(1, entry.Metadata.GetProperties().Count());
        parent.Third = null;
        context.ChangeTracker.DetectChanges();
        Assert.Equal(EntityState.Modified, entry.State);
        Assert.True(entry.Collection(p => p.Third!).IsModified);

        if (acceptChanges)
        {
            context.ChangeTracker.AcceptAllChanges();
            Assert.Null(parent.Third);
        }
        else
        {
            entry.State = EntityState.Unchanged;
            Assert.NotNull(parent.Third);
        }

        Assert.Equal(EntityState.Unchanged, entry.State);
        Assert.False(entry.Collection(p => p.Third!).IsModified);

        context.ChangeTracker.DetectChanges();
        Assert.Equal(EntityState.Unchanged, entry.State);
    }

    private class ManyNullableCollectionsParent
    {
        public int Id { get; set; }
        public List<NullableCollectionChild>? First { get; set; }
        public List<NullableCollectionChild>? Second { get; set; }
        public List<NullableCollectionChild>? Third { get; set; }
    }

    private class ManyNullableCollectionsContext : DbContext
    {
        public ManyNullableCollectionsContext()
            => ChangeTracker.AutoDetectChangesEnabled = false;

        protected internal override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .ReplaceService<IModelValidator, ModelValidator>();

        protected internal override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<ManyNullableCollectionsParent>(b =>
            {
                b.OwnsMany(p => p.First);
                b.OwnsMany(p => p.Second);
                b.OwnsMany(p => p.Third);
                b.Navigation(p => p.First).IsRequired(false);
                b.Navigation(p => p.Second).IsRequired(false);
                b.Navigation(p => p.Third).IsRequired(false);
            });
    }

    [Fact]
    public void Nullness_change_is_not_reported_as_modified_for_an_entity_that_is_not_Modified()
    {
        using var context = new NullableCollectionNavigationContext();
        var parent = new NullableCollectionParent { Id = 1, Children = [] };
        context.Attach(parent);

        parent.Children = null;
        context.ChangeTracker.DetectChanges();
        Assert.True(NullableCollectionTestHelpers.IsChildrenModified(context, parent));

        // Like for properties, the navigation of a deleted entity isn't modified
        context.Remove(parent);
        Assert.False(NullableCollectionTestHelpers.IsChildrenModified(context, parent));
        Assert.False(context.Entry(parent).Collection(p => p.Children!).IsModified);

        // Nor is the navigation of an added entity
        var added = new NullableCollectionParent { Id = 2, Children = null };
        context.Add(added);
        context.Entry(added).Collection(p => p.Children!).IsModified = true;
        Assert.False(NullableCollectionTestHelpers.IsChildrenModified(context, added));
    }

    [Theory]
    [InlineData(ChangeTrackingStrategy.ChangedNotifications)]
    [InlineData(ChangeTrackingStrategy.ChangingAndChangedNotifications)]
    [InlineData(ChangeTrackingStrategy.ChangingAndChangedNotificationsWithOriginalValues)]
    public void Update_flags_a_notifying_nullable_collection_navigation_of_a_disconnected_entity(ChangeTrackingStrategy strategy)
    {
        using var context = NotifyingNullableCollectionContext.Create(strategy);
        var parent = new NotifyingNullableCollectionParent { Id = 1, Children = null };

        context.Update(parent);

        Assert.Equal(EntityState.Modified, context.Entry(parent).State);
        Assert.True(NullableCollectionTestHelpers.IsChildrenModified(context, parent));
    }

    [Theory]
    [InlineData(ChangeTrackingStrategy.ChangedNotifications)]
    [InlineData(ChangeTrackingStrategy.ChangingAndChangedNotifications)]
    [InlineData(ChangeTrackingStrategy.ChangingAndChangedNotificationsWithOriginalValues)]
    public void Saving_a_notifying_nullness_change_resets_the_baseline(ChangeTrackingStrategy strategy)
    {
        using var context = NotifyingNullableCollectionContext.Create(strategy);
        var parent = new NotifyingNullableCollectionParent { Id = 1, Children = [] };
        context.Add(parent);
        context.SaveChanges();

        parent.Children = null;
        Assert.True(NullableCollectionTestHelpers.IsChildrenModified(context, parent));
        context.SaveChanges();

        Assert.Equal(EntityState.Unchanged, context.Entry(parent).State);
        Assert.False(NullableCollectionTestHelpers.IsChildrenModified(context, parent));

        parent.Children = [];
        Assert.Equal(EntityState.Modified, context.Entry(parent).State);
        Assert.True(NullableCollectionTestHelpers.IsChildrenModified(context, parent));
    }

    private static IModel BuildRelationshipModel()
    {
        var builder = InMemoryTestHelpers.Instance.CreateConventionBuilder();
        builder.Entity<RelationshipNode>(b =>
        {
            b.Property(e => e.Id).ValueGeneratedNever();
            b.Ignore(e => e.ThrowOnNameRead);
            b.Property(e => e.Name).UsePropertyAccessMode(PropertyAccessMode.Property);
            b.HasOne(e => e.Parent).WithMany(e => e.Children).HasForeignKey(e => e.ParentId);
            b.HasOne(e => e.Other).WithMany().HasForeignKey(e => e.OtherId);
        });

        return builder.Model.FinalizeModel();
    }

    private class RelationshipNode
    {
        private string _name = "";

        public int Id { get; set; }
        public int? ParentId { get; set; }
        public RelationshipNode? Parent { get; set; }
        public int? OtherId { get; set; }
        public RelationshipNode? Other { get; set; }
        public List<RelationshipNode> Children { get; } = [];
        public bool ThrowOnNameRead { get; set; }

        public string Name
        {
            get => ThrowOnNameRead ? throw new InvalidOperationException("Unrelated accessor was read.") : _name;
            set => _name = value;
        }
    }

    private class CollectionPrincipal
    {
        public int Id { get; set; }
        public ICollection<CollectionDependent>? Items { get; set; }
    }

    private class CollectionDependent
    {
        public int Id { get; set; }
        public int? PrincipalId { get; set; }
        public CollectionPrincipal? Principal { get; set; }

        public override bool Equals(object? obj)
            => throw new InvalidOperationException("Entity equality must not be used.");

        public override int GetHashCode()
            => throw new InvalidOperationException("Entity hashing must not be used.");
    }

    private class SingleEnumerationCollection<T> : ICollection<T>
        where T : class
    {
        private readonly List<T> _items = [];
        private bool _counting;

        public int Enumerations { get; private set; }
        public int Disposals { get; private set; }
        public int Count => _items.Count;
        public bool IsReadOnly => false;

        public void StartCounting()
            => _counting = true;

        public void Add(T item)
            => _items.Add(item);

        public void Clear()
            => _items.Clear();

        public bool Contains(T item)
            => _items.Any(value => ReferenceEquals(value, item));

        public void CopyTo(T[] array, int arrayIndex)
            => _items.CopyTo(array, arrayIndex);

        public bool Remove(T item)
        {
            var index = _items.FindIndex(value => ReferenceEquals(value, item));
            if (index < 0)
            {
                return false;
            }

            _items.RemoveAt(index);
            return true;
        }

        public IEnumerator<T> GetEnumerator()
        {
            if (_counting)
            {
                Assert.Equal(1, ++Enumerations);
            }

            return Enumerate().GetEnumerator();
        }

        private IEnumerable<T> Enumerate()
        {
            try
            {
                foreach (var item in _items)
                {
                    yield return item;
                }
            }
            finally
            {
                if (_counting)
                {
                    Disposals++;
                }
            }
        }

        IEnumerator IEnumerable.GetEnumerator()
            => GetEnumerator();
    }

    private class Category
    {
        public int Id { get; set; }
        public int? PrincipalId { get; set; }
        public string Name { get; set; } = null!;

        public virtual ICollection<Product> Products { get; } = new List<Product>();

        public int TagId { get; set; }
        public CategoryTag Tag { get; set; } = null!;
    }

    private class CategoryTag
    {
        public int Id { get; set; }

        public int CategoryId { get; set; }
        public Category Category { get; set; } = null!;
    }

    private class Product
    {
        public Guid Id { get; set; }
        public int? DependentId { get; set; }
        public string Name { get; set; } = null!;

        public virtual Category Category { get; set; } = null!;

        public int TagId { get; set; }
        public ProductTag Tag { get; set; } = null!;
    }

    private class ProductTag
    {
        public int Id { get; set; }

        public int ProductId { get; set; }
        public Product Product { get; set; } = null!;
    }

    private class Person
    {
        public int Id { get; set; }

        public int HusbandId { get; set; }
        public Person Husband { get; set; } = null!;
        public Person Wife { get; set; } = null!;
    }

    private static IModel BuildModel()
    {
        var builder = InMemoryTestHelpers.Instance.CreateConventionBuilder();

        builder.Entity<Product>(b =>
        {
            b.HasOne(e => e.Tag).WithOne(e => e.Product)
                .HasPrincipalKey<Product>(e => e.TagId)
                .HasForeignKey<ProductTag>(e => e.ProductId);
            b.Property(e => e.TagId).ValueGeneratedNever();
        });

        builder.Entity<Category>(b =>
        {
            b.HasMany(e => e.Products).WithOne(e => e.Category)
                .HasForeignKey(e => e.DependentId)
                .HasPrincipalKey(e => e.PrincipalId);
            b.Property(e => e.PrincipalId).ValueGeneratedNever();

            b.HasOne(e => e.Tag).WithOne(e => e.Category)
                .HasForeignKey<CategoryTag>(e => e.CategoryId)
                .HasPrincipalKey<Category>(e => e.TagId);
            b.Property(e => e.TagId).ValueGeneratedNever();
        });

        builder.Entity<Person>()
            .HasOne(e => e.Husband).WithOne(e => e.Wife)
            .HasForeignKey<Person>(e => e.HusbandId);

        return builder.Model.FinalizeModel();
    }

    private class NotifyingCategory : NotifyingEntity
    {
        private int _id;
        private int? _principalId;
        private string _name = null!;
        private int _tagId;
        private NotifyingCategoryTag _tag = null!;

        public int Id
        {
            get => _id;
            set => SetWithNotify(value, ref _id);
        }

        public int? PrincipalId
        {
            get => _principalId;
            set => SetWithNotify(value, ref _principalId);
        }

        public string Name
        {
            get => _name;
            set => SetWithNotify(value, ref _name);
        }

        public virtual ICollection<NotifyingProduct> Products { get; } = new ObservableCollection<NotifyingProduct>();

        public int TagId
        {
            get => _tagId;
            set => SetWithNotify(value, ref _tagId);
        }

        public NotifyingCategoryTag Tag
        {
            get => _tag;
            set => SetWithNotify(value, ref _tag);
        }
    }

    private class NotifyingCategoryTag : NotifyingEntity
    {
        private int _id;
        private int _categoryId;
        private NotifyingCategory _category = null!;

        public int Id
        {
            get => _id;
            set => SetWithNotify(value, ref _id);
        }

        public int CategoryId
        {
            get => _categoryId;
            set => SetWithNotify(value, ref _categoryId);
        }

        public NotifyingCategory Category
        {
            get => _category;
            set => SetWithNotify(value, ref _category);
        }
    }

    private class NotifyingProduct : NotifyingEntity
    {
        private Guid _id;
        private int? _dependentId;
        private string _name = null!;
        private NotifyingCategory _category = null!;
        private int _tagId;
        private NotifyingProductTag _tag = null!;

        public Guid Id
        {
            get => _id;
            set => SetWithNotify(value, ref _id);
        }

        public int? DependentId
        {
            get => _dependentId;
            set => SetWithNotify(value, ref _dependentId);
        }

        public string Name
        {
            get => _name;
            set => SetWithNotify(value, ref _name);
        }

        public NotifyingCategory Category
        {
            get => _category;
            set => SetWithNotify(value, ref _category);
        }

        public int TagId
        {
            get => _tagId;
            set => SetWithNotify(value, ref _tagId);
        }

        public NotifyingProductTag Tag
        {
            get => _tag;
            set => SetWithNotify(value, ref _tag);
        }
    }

    private class NotifyingProductTag : NotifyingEntity
    {
        private int _id;
        private int _productId;
        private NotifyingProduct _product = null!;

        public int Id
        {
            get => _id;
            set => SetWithNotify(value, ref _id);
        }

        public int ProductId
        {
            get => _productId;
            set => SetWithNotify(value, ref _productId);
        }

        public NotifyingProduct Product
        {
            get => _product;
            set => SetWithNotify(value, ref _product);
        }
    }

    private class NotifyingPerson : NotifyingEntity
    {
        private int _id;
        private int _husbandId;
        private NotifyingPerson _husband = null!;
        private NotifyingPerson _wife = null!;

        public int Id
        {
            get => _id;
            set => SetWithNotify(value, ref _id);
        }

        public int HusbandId
        {
            get => _husbandId;
            set => SetWithNotify(value, ref _husbandId);
        }

        public NotifyingPerson Husband
        {
            get => _husband;
            set => SetWithNotify(value, ref _husband);
        }

        public NotifyingPerson Wife
        {
            get => _wife;
            set => SetWithNotify(value, ref _wife);
        }
    }

    private class NotifyingEntity : INotifyPropertyChanging, INotifyPropertyChanged
    {
        protected void SetWithNotify<T>(T value, ref T field, [CallerMemberName] string propertyName = "")
        {
            // Intentionally not checking if new value is different for robustness of handler code
            NotifyChanging(propertyName);
            field = value;
            NotifyChanged(propertyName);
        }

        public event PropertyChangingEventHandler? PropertyChanging;
        public event PropertyChangedEventHandler? PropertyChanged;

        private void NotifyChanged(string propertyName)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

        private void NotifyChanging(string propertyName)
            => PropertyChanging?.Invoke(this, new PropertyChangingEventArgs(propertyName));
    }

    private static IModel BuildNotifyingModel()
    {
        var builder = InMemoryTestHelpers.Instance.CreateConventionBuilder()
            .HasChangeTrackingStrategy(ChangeTrackingStrategy.ChangingAndChangedNotifications);

        builder.Entity<NotifyingProduct>(b =>
        {
            b.HasOne(e => e.Tag).WithOne(e => e.Product)
                .HasPrincipalKey<NotifyingProduct>(e => e.TagId)
                .HasForeignKey<NotifyingProductTag>(e => e.ProductId);
            b.Property(e => e.TagId).ValueGeneratedNever();
        });

        builder.Entity<NotifyingCategory>(b =>
        {
            b.HasMany(e => e.Products).WithOne(e => e.Category)
                .HasForeignKey(e => e.DependentId)
                .HasPrincipalKey(e => e.PrincipalId);
            b.Property(e => e.PrincipalId).ValueGeneratedNever();

            b.HasOne(e => e.Tag).WithOne(e => e.Category)
                .HasForeignKey<NotifyingCategoryTag>(e => e.CategoryId)
                .HasPrincipalKey<NotifyingCategory>(e => e.TagId);
            b.Property(e => e.TagId).ValueGeneratedNever();
        });

        builder.Entity<NotifyingPerson>()
            .HasOne(e => e.Husband).WithOne(e => e.Wife)
            .HasForeignKey<NotifyingPerson>(e => e.HusbandId);

        return builder.Model.FinalizeModel();
    }

    private class CategoryWithChanged : INotifyPropertyChanged
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;

        public virtual ICollection<ProductWithChanged> Products { get; set; } = new ObservableCollection<ProductWithChanged>();

        // Actual implementation not needed for tests
#pragma warning disable 67
        public event PropertyChangedEventHandler? PropertyChanged;
#pragma warning restore 67
    }

    private class ProductWithChanged : INotifyPropertyChanged
    {
        public int Id { get; set; }
        public int? DependentId { get; set; }
        public string Name { get; set; } = null!;

        public virtual CategoryWithChanged Category { get; set; } = null!;

        // Actual implementation not needed for tests
#pragma warning disable 67
        public event PropertyChangedEventHandler? PropertyChanged;
#pragma warning restore 67
    }

    private static IModel BuildModelWithChanged()
    {
        var builder = InMemoryTestHelpers.Instance.CreateConventionBuilder()
            .HasChangeTrackingStrategy(ChangeTrackingStrategy.ChangedNotifications);

        builder.Entity<ProductWithChanged>();
        builder.Entity<CategoryWithChanged>()
            .HasMany(e => e.Products).WithOne(e => e.Category)
            .HasForeignKey(e => e.DependentId);

        return builder.Model.FinalizeModel();
    }

    private static InternalEntityEntry CreateInternalEntry<TEntity>(
        IServiceProvider contextServices,
        TEntity? entity = null)
        where TEntity : class, new()
        => contextServices.GetRequiredService<IStateManager>()
            .GetOrCreateEntry(
                entity ?? new TEntity(),
                contextServices.GetRequiredService<IModel>().FindEntityType(typeof(TEntity))!);

    private static IServiceProvider CreateContextServices(IModel? model = null)
        => InMemoryTestHelpers.Instance.CreateContextServices(
            new ServiceCollection()
                .AddScoped<TestRelationshipListener>()
                .AddScoped<IEntityGraphAttacher, TestAttacher>()
                .AddScoped<INavigationFixer>(p => p.GetRequiredService<TestRelationshipListener>()),
            model ?? BuildModel());

    private class TestAttacher(IEntityEntryGraphIterator graphIterator) : EntityGraphAttacher(graphIterator)
    {
        public Tuple<InternalEntityEntry, EntityState> Attached { get; set; } = null!;

        public override void AttachGraph(
            InternalEntityEntry rootEntry,
            EntityState targetState,
            EntityState storeGeneratedWithKeySetTargetState,
            bool forceStateWhenUnknownKey)
        {
            Attached = Tuple.Create(rootEntry, targetState);

            base.AttachGraph(rootEntry, targetState, storeGeneratedWithKeySetTargetState, forceStateWhenUnknownKey);
        }
    }

    private class TestRelationshipListener(IEntityGraphAttacher attacher) : NavigationFixer(
        attacher, new StructuralTypeMaterializerSource(
            new StructuralTypeMaterializerSourceDependencies([])))
    {
        public List<(InternalEntityEntry Entry, IProperty Property)> KeyChanges { get; } = [];

        public Tuple<InternalEntityEntry, IProperty, IEnumerable<IKey>, IEnumerable<IForeignKey>, object?, object?> KeyChange
        {
            get;
            set;
        } = null!;

        public Tuple<InternalEntityEntry, INavigationBase, object?, object?> ReferenceChange { get; set; } = null!;
        public Tuple<InternalEntityEntry, INavigationBase, IEnumerable<object>, IEnumerable<object>> CollectionChange { get; set; } = null!;

        public override void NavigationReferenceChanged(
            InternalEntityEntry entry,
            INavigationBase navigationBase,
            object? oldValue,
            object? newValue)
        {
            ReferenceChange = Tuple.Create(entry, navigationBase, oldValue, newValue);

            base.NavigationReferenceChanged(entry, navigationBase, oldValue, newValue);
        }

        public override void NavigationCollectionChanged(
            InternalEntityEntry entry,
            INavigationBase navigationBase,
            IEnumerable<object> added,
            IEnumerable<object> removed)
        {
            // ReSharper disable PossibleMultipleEnumeration
            CollectionChange = Tuple.Create(entry, navigationBase, added, removed);

            base.NavigationCollectionChanged(entry, navigationBase, added, removed);
            // ReSharper restore PossibleMultipleEnumeration
        }

        public override void KeyPropertyChanged(
            InternalEntityEntry entry,
            IProperty property,
            IEnumerable<IKey> containingPrincipalKeys,
            IEnumerable<IForeignKey> containingForeignKeys,
            object? oldValue,
            object? newValue)
        {
            KeyChanges.Add((entry, property));
            KeyChange = Tuple.Create(entry, property, containingPrincipalKeys, containingForeignKeys, oldValue, newValue);

            base.KeyPropertyChanged(entry, property, containingPrincipalKeys, containingForeignKeys, oldValue, newValue);
        }
    }
}
