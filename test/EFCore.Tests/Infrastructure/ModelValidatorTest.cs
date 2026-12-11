// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.Collections.ObjectModel;
using System.ComponentModel;
using Microsoft.EntityFrameworkCore.Diagnostics.Internal;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using Microsoft.EntityFrameworkCore.TestModels.ConcurrencyModel;

// ReSharper disable UnusedMember.Local
// ReSharper disable InconsistentNaming
namespace Microsoft.EntityFrameworkCore.Infrastructure;

public partial class ModelValidatorTest : ModelValidatorTestBase
{
    [Fact] // Issue #33913
    public virtual void Detects_well_known_concrete_collections_mapped_as_entity_type()
    {
        Detects_well_known_concrete_collections_mapped_as_entity_type_implementation<List<Customer>>();
        Detects_well_known_concrete_collections_mapped_as_entity_type_implementation<HashSet<Customer>>();
        Detects_well_known_concrete_collections_mapped_as_entity_type_implementation<Collection<Customer>>();
        Detects_well_known_concrete_collections_mapped_as_entity_type_implementation<ObservableCollection<Customer>>();
    }

    public virtual void Detects_well_known_concrete_collections_mapped_as_entity_type_implementation<T>()
        where T : class
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<T>().HasNoKey();

        VerifyError(
            CoreStrings.WarningAsErrorTemplate(
                CoreEventId.AccidentalEntityType.ToString(),
                CoreResources.LogAccidentalEntityType(new TestLogger<TestLoggingDefinitions>())
                    .GenerateMessage(typeof(T).ShortDisplayName()),
                "CoreEventId.AccidentalEntityType"),
            modelBuilder);

        LoggerFactory.Clear();
    }

    [Fact]
    public void Logs_warning_when_non_collection_complex_property_has_collection_type()
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        var entityTypeBuilder = modelBuilder.Entity<WithStructCollection>();
        entityTypeBuilder.Property(e => e.Id);
        entityTypeBuilder.HasKey(e => e.Id);

        var complexPropertyBuilder = entityTypeBuilder.ComplexProperty(e => e.Foo);

        VerifyWarning(
            CoreResources.LogAccidentalComplexPropertyCollection(new TestLogger<TestLoggingDefinitions>())
                .GenerateMessage(nameof(WithStructCollection), nameof(WithStructCollection.Foo), "List<StructTag>"),
            modelBuilder);
    }

    [Theory] // Issue #39600
    [InlineData(nameof(ScalarCollectionEntity.Array), "Guid[]")]
    [InlineData(nameof(ScalarCollectionEntity.List), "List<int>")]
    public void Logs_warning_when_collection_is_mapped_as_scalar(string propertyName, string typeName)
    {
        var modelBuilder = CreateConventionModelBuilder();
        var entity = modelBuilder.Entity<ScalarCollectionEntity>();
        entity.Ignore(e => e.Array);
        entity.Ignore(e => e.List);
        entity.Property(propertyName);

        VerifyWarning(
            CoreResources.LogAccidentalScalarCollection(new TestLogger<TestLoggingDefinitions>())
                .GenerateMessage(nameof(ScalarCollectionEntity), propertyName, typeName),
            modelBuilder);

        Assert.Equal(CoreEventId.AccidentalScalarCollection, LoggerFactory.Log.Single(e => e.Level == LogLevel.Warning).Id);
    }

    [Fact]
    public void Does_not_warn_for_primitive_collections_binary_strings_or_converted_collections()
    {
        var modelBuilder = CreateConventionModelBuilder();
        var entity = modelBuilder.Entity<ScalarCollectionEntity>();
        entity.PrimitiveCollection(e => e.Array);
        entity.Property(e => e.List).HasConversion(
            v => string.Join(",", v),
            v => v.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToList());
        entity.Property(e => e.Bytes);
        entity.Property(e => e.Text);

        VerifyLogDoesNotContain("mapped as a scalar property", modelBuilder);
    }

    [Fact]
    public void Logs_warning_when_complex_type_collection_is_mapped_as_scalar()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ScalarCollectionOwner>().ComplexProperty(e => e.Complex, complex => complex.Property(e => e.Array));

        VerifyWarning(
            CoreResources.LogAccidentalScalarCollection(new TestLogger<TestLoggingDefinitions>())
                .GenerateMessage("ScalarCollectionOwner.Complex#ScalarCollectionComplex", nameof(ScalarCollectionComplex.Array), "Guid[]"),
            modelBuilder);
    }

    [Fact]
    public void Logs_warning_for_shadow_collection_mapped_as_scalar()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<ScalarCollectionEntity>().Property<Guid[]>("Shadow");

        VerifyWarning(
            CoreResources.LogAccidentalScalarCollection(new TestLogger<TestLoggingDefinitions>())
                .GenerateMessage(nameof(ScalarCollectionEntity), "Shadow", "Guid[]"),
            modelBuilder);
    }

    [Fact]
    public void Scalar_collection_warning_can_be_suppressed_or_configured_to_throw()
    {
        var options = new DbContextOptionsBuilder<ScalarCollectionContext>()
            .UseInMemoryDatabase(nameof(ScalarCollectionContext))
            .ConfigureWarnings(w => w.Throw(CoreEventId.AccidentalScalarCollection))
            .Options;

        using (var context = new ScalarCollectionContext(options))
        {
            var message = Assert.Throws<InvalidOperationException>(() => context.Model).Message;
            Assert.Contains(nameof(CoreEventId.AccidentalScalarCollection), message);
            Assert.Contains("PrimitiveCollection()", message);
        }

        options = new DbContextOptionsBuilder<ScalarCollectionContext>()
            .UseInMemoryDatabase(nameof(ScalarCollectionContext))
            .UseLoggerFactory(LoggerFactory)
            .ConfigureWarnings(w => w.Ignore(CoreEventId.AccidentalScalarCollection))
            .Options;

        using var suppressedContext = new ScalarCollectionContext(options);
        _ = suppressedContext.Model;
        Assert.DoesNotContain(LoggerFactory.Log, e => e.Id == CoreEventId.AccidentalScalarCollection);
    }

    private class ScalarCollectionContext(DbContextOptions<ScalarCollectionContext> options) : DbContext(options)
    {
        protected internal override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<ScalarCollectionEntity>().Property(e => e.Array);
        }
    }

    private class ScalarCollectionEntity
    {
        public int Id { get; set; }
        public Guid[] Array { get; set; } = [];
        public List<int> List { get; set; } = [];
        public byte[] Bytes { get; set; } = [];
        public string Text { get; set; } = "";
    }

    private class ScalarCollectionOwner
    {
        public int Id { get; set; }
        public ScalarCollectionComplex Complex { get; set; } = new();
    }

    private class ScalarCollectionComplex
    {
        public Guid[] Array { get; set; } = [];
    }

    [Fact] // Issue #33913
    public virtual void Detects_well_known_concrete_collections_mapped_as_owned_entity_type()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<MyEntity<List<JsonbField>>>().OwnsMany(x => x.JsonbFields, r => r.ToJson());

        VerifyError(
            CoreStrings.WarningAsErrorTemplate(
                CoreEventId.AccidentalEntityType.ToString(),
                CoreResources.LogAccidentalEntityType(new TestLogger<TestLoggingDefinitions>()).GenerateMessage("List<JsonbField>"),
                "CoreEventId.AccidentalEntityType"),
            modelBuilder);
    }

    protected class MyEntity<T>
    {
        public int Id { get; set; }
        public List<T> JsonbFields { get; set; } = null!;
    }

    protected class JsonbField
    {
        public required string Key { get; set; }
        public required string Value { get; set; }
    }

    [Fact]
    public virtual void Detects_key_property_which_cannot_be_compared()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<WithNonComparableKey>(eb =>
        {
            eb.Property(e => e.Id);
            eb.HasKey(e => e.Id);
        });

        VerifyError(
            CoreStrings.NonComparableKeyType(nameof(WithNonComparableKey), nameof(WithNonComparableKey.Id), nameof(NotComparable)),
            modelBuilder);
    }

    protected class WithNonComparableKey
    {
        public NotComparable Id { get; set; }
    }

    [Fact]
    public virtual void Detects_noncomparable_key_property_with_comparer()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<WithNonComparableKey>(eb =>
        {
            eb.Property(e => e.Id).HasConversion(typeof(NotComparable), typeof(CustomValueComparer<NotComparable>));
            eb.HasKey(e => e.Id);
        });

        VerifyError(
            CoreStrings.NonComparableKeyType(nameof(WithNonComparableKey), nameof(WithNonComparableKey.Id), nameof(NotComparable)),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_noncomparable_key_property_with_provider_comparer()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<WithNonComparableKey>(eb =>
        {
            eb.Property(e => e.Id).HasConversion(
                typeof(CastingConverter<NotComparable, NotComparable>), null, typeof(CustomValueComparer<NotComparable>));
            eb.HasKey(e => e.Id);
        });

        VerifyError(
            CoreStrings.NonComparableKeyTypes(
                nameof(WithNonComparableKey), nameof(WithNonComparableKey.Id), nameof(NotComparable), nameof(NotComparable)),
            modelBuilder);
    }

    public class CustomValueComparer<T>() : ValueComparer<T>(false); // Doesn't implement IComparer

    [Fact]
    public virtual void Detects_unique_index_property_which_cannot_be_compared()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<WithNonComparableUniqueIndex>(eb =>
        {
            eb.HasIndex(e => e.Index).IsUnique();
        });

        VerifyError(
            CoreStrings.NonComparableKeyType(
                nameof(WithNonComparableUniqueIndex), nameof(WithNonComparableUniqueIndex.Index), nameof(NotComparable)),
            modelBuilder);
    }

    protected class WithNonComparableUniqueIndex
    {
        public int Id { get; set; }
        public NotComparable Index { get; set; }
    }

    [Fact]
    public virtual void Ignores_normal_property_which_cannot_be_compared()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<WithNonComparableNormalProperty>(eb =>
        {
            eb.Property(e => e.Id);
            eb.HasKey(e => e.Id);
            eb.Property(e => e.Foo);
        });

        Validate(modelBuilder);
    }

    protected class WithNonComparableNormalProperty
    {
        public int Id { get; set; }
        public NotComparable Foo { get; set; }
    }

    protected struct NotComparable;

    [Fact]
    public virtual void Detects_custom_converter_for_collection_type_without_comparer()
    {
        var modelBuilder = CreateConventionModelBuilder();

        IMutableProperty convertedProperty = null!;
        modelBuilder.Entity<WithCollectionConversion>(eb =>
        {
            eb.Property(e => e.Id);
            convertedProperty = eb.Property(e => e.SomeStrings).Metadata;
            convertedProperty.SetValueConverter(
                new ValueConverter<string[], string>(
                    v => string.Join(',', v),
                    v => v.Split(',', StringSplitOptions.None)));
        });

        VerifyWarning(
            CoreResources.LogCollectionWithoutComparer(
                new TestLogger<TestLoggingDefinitions>()).GenerateMessage("WithCollectionConversion", "SomeStrings"),
            modelBuilder);
    }

    [Fact]
    public virtual void Ignores_custom_converter_for_collection_type_with_comparer()
    {
        var modelBuilder = CreateConventionModelBuilder();

        IMutableProperty convertedProperty = null!;
        modelBuilder.Entity<WithCollectionConversion>(eb =>
        {
            eb.Property(e => e.Id);
            convertedProperty = eb.Property(e => e.SomeStrings).Metadata;
            convertedProperty.SetValueConverter(
                new ValueConverter<string[], string>(
                    v => string.Join(',', v),
                    v => v.Split(',', StringSplitOptions.None)));
        });

        convertedProperty.SetValueComparer(
            new ValueComparer<string[]>(
                (v1, v2) => v1.SequenceEqual(v2),
                v => v.GetHashCode()));

        Validate(modelBuilder);

        Assert.DoesNotContain(LoggerFactory.Log, l => l.Level == LogLevel.Warning);
    }

    protected class WithCollectionConversion
    {
        public int Id { get; set; }
        public string[] SomeStrings { get; set; } = null!;
    }

    [Fact]
    public virtual void Throws_when_mapping_concrete_sealed_type_that_does_not_implement_IList()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<WithStringCollection>(eb =>
        {
            eb.Property(e => e.Id);
            eb.PrimitiveCollection(e => e.SomeString);
        });

        VerifyError(CoreStrings.BadListType("string", "IList<char>"), modelBuilder, sensitiveDataLoggingEnabled: false);
    }

    protected class WithStringCollection
    {
        public int Id { get; set; }
        public string SomeString { get; set; } = null!;
    }

    [Fact]
    public virtual void Does_not_throw_when_mapping_an_IReadOnlyCollection()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<WithReadOnlyIntCollection>(eb =>
        {
            eb.Property(e => e.Id);
            eb.PrimitiveCollection(e => e.Tags);
        });

        Validate(modelBuilder);
    }

    protected class WithReadOnlyIntCollection
    {
        public int Id { get; set; }
        public IReadOnlyCollection<int> Tags { get; set; } = null!;
    }

    [Fact]
    public virtual void Does_not_throw_when_mapping_an_IReadOnlyList()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<WithReadOnlyList>(eb =>
        {
            eb.Property(e => e.Id);
            eb.PrimitiveCollection(e => e.Tags);
        });

        Validate(modelBuilder);
    }

    protected class WithReadOnlyList
    {
        public int Id { get; set; }
        public IReadOnlyList<char> Tags { get; set; } = null!;
    }

    [Fact]
    public virtual void Does_not_throw_for_non_generic_collection()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<WithNonGenericCollection>(eb =>
        {
            eb.Property(e => e.Id);
            eb.PrimitiveCollection(e => e.Tags);
        });

        Validate(modelBuilder);
    }

    protected class MyCollection : IList<int>
    {
        private readonly List<int> _list = [];

        public IEnumerator<int> GetEnumerator()
            => _list.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator()
            => GetEnumerator();

        public void Add(int item)
            => _list.Add(item);

        public void Clear()
            => _list.Clear();

        public bool Contains(int item)
            => _list.Contains(item);

        public void CopyTo(int[] array, int arrayIndex)
            => _list.CopyTo(array, arrayIndex);

        public bool Remove(int item)
            => _list.Remove(item);

        public int Count
            => _list.Count;

        public bool IsReadOnly
            => ((ICollection<int>)_list).IsReadOnly;

        public int IndexOf(int item)
            => _list.IndexOf(item);

        public void Insert(int index, int item)
            => _list.Insert(index, item);

        public void RemoveAt(int index)
            => _list.RemoveAt(index);

        public int this[int index]
        {
            get => _list[index];
            set => _list[index] = value;
        }
    }

    protected class WithNonGenericCollection
    {
        public int Id { get; set; }
        public MyCollection Tags { get; set; } = null!;
    }

    [Fact]
    public virtual void Ignores_binary_keys_and_strings_without_custom_comparer()
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        var model = modelBuilder.Model;

        var entityType = model.AddEntityType(typeof(WithStringAndBinaryKey));

        var keyProperty = entityType.AddProperty(nameof(WithStringAndBinaryKey.Id), typeof(byte[]));
        keyProperty.IsNullable = false;
        entityType.SetPrimaryKey(keyProperty);
        keyProperty.SetValueConverter(
            new ValueConverter<byte[], byte[]>(v => v, v => v));

        var stringProperty = entityType.AddProperty(nameof(WithStringAndBinaryKey.AString), typeof(string));
        stringProperty.SetValueConverter(
            new ValueConverter<string, string>(v => v, v => v));

        Validate(modelBuilder);

        Assert.DoesNotContain(LoggerFactory.Log, l => l.Level == LogLevel.Warning);
    }

    protected class WithStringAndBinaryKey
    {
        public byte[] Id { get; set; } = null!;
        public string AString { get; set; } = null!;
    }

    [Fact]
    public virtual void Detects_filter_on_derived_type()
    {
        var modelBuilder = CreateConventionModelBuilder();
        var entityTypeA = modelBuilder.Entity<A>().Metadata;
        var entityTypeD = modelBuilder.Entity<D>().Metadata;

        entityTypeD.SetQueryFilter((Expression<Func<D, bool>>)(_ => true));

        VerifyError(
            CoreStrings.BadFilterDerivedType(
                entityTypeD.FindDeclaredQueryFilter(null)!.Expression, entityTypeD.DisplayName(), entityTypeA.DisplayName()),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_filter_on_owned_type()
    {
        var modelBuilder = CreateConventionModelBuilder();
        var queryFilter = (Expression<Func<ReferencedEntity, bool>>)(_ => true);
        modelBuilder.Entity<SampleEntity>()
            .OwnsOne(
                s => s.ReferencedEntity, eb =>
                {
                    eb.OwnedEntityType.SetQueryFilter(queryFilter);
                });

        VerifyError(CoreStrings.BadFilterOwnedType(queryFilter, nameof(ReferencedEntity)), modelBuilder);
    }

    [Fact]
    public virtual void Passes_on_shadow_key_created_explicitly()
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        var model = modelBuilder.Model;

        var entityType = model.AddEntityType(typeof(A));
        SetPrimaryKey(entityType);
        AddProperties(entityType);

        var keyProperty = ((IConventionEntityType)entityType).AddProperty("Key", typeof(int))!;
        ((IConventionEntityType)entityType).AddKey(keyProperty);

        VerifyWarning(
            CoreResources.LogShadowPropertyCreated(new TestLogger<TestLoggingDefinitions>()).GenerateMessage("A", "Key"), modelBuilder,
            LogLevel.Debug);
    }

    [Fact]
    public virtual void Passes_on_shadow_primary_key_created_by_convention_in_dependent_type()
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        var model = (IConventionModel)modelBuilder.Model;

        var entityType = model.AddEntityType(typeof(A))!;
        AddProperties((IMutableEntityType)entityType);
        entityType.AddProperty(nameof(A.Id), typeof(int));

        var keyProperty = entityType.AddProperty("Key", typeof(int));
        entityType.SetPrimaryKey(keyProperty);

        VerifyWarning(
            CoreResources.LogShadowPropertyCreated(new TestLogger<TestLoggingDefinitions>())
                .GenerateMessage("A", "Key"), modelBuilder, LogLevel.Debug);
    }

    [Fact]
    public virtual void Warns_on_shadow_property_name_that_is_not_a_valid_identifier()
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        var model = modelBuilder.Model;

        var entityType = model.AddEntityType(typeof(A));
        SetPrimaryKey(entityType);
        AddProperties(entityType);

        entityType.AddProperty("NOT VALID !!!1", typeof(string));

        VerifyWarning(
            CoreResources.LogShadowPropertyNameNotValidIdentifier(new TestLogger<TestLoggingDefinitions>())
                .GenerateMessage("A", "NOT VALID !!!1"), modelBuilder);
    }

    [Fact]
    public virtual void Does_not_warn_on_shadow_property_with_valid_identifier_name()
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        var model = modelBuilder.Model;

        var entityType = model.AddEntityType(typeof(A));
        SetPrimaryKey(entityType);
        AddProperties(entityType);

        entityType.AddProperty("ValidName", typeof(string));

        VerifyLogDoesNotContain(
            CoreResources.LogShadowPropertyNameNotValidIdentifier(new TestLogger<TestLoggingDefinitions>())
                .GenerateMessage("A", "ValidName"), modelBuilder);
    }

    [Fact] // Issue #33484
    public virtual void Does_not_log_for_shadow_property_when_creating_indexer_property()
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        var model = (IConventionModel)modelBuilder.Model;

        var entityType = model.AddEntityType("Bag", typeof(Dictionary<string, object>))!;
        entityType.SetIsKeyless(true);
        entityType.AddIndexerProperty("Foo", typeof(int));

        VerifyLogDoesNotContain(
            CoreResources.LogShadowPropertyCreated(new TestLogger<TestLoggingDefinitions>())
                .GenerateMessage("Bag (Dictionary<string, object>)", "Foo"), modelBuilder);
    }

    [Fact]
    public virtual void Warns_on_uniquified_shadow_key_due_to_wrong_type()
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        var model = modelBuilder.Model;

        var principalType = model.AddEntityType(typeof(PrincipalOne));
        SetPrimaryKey(principalType);

        var dependentType = model.AddEntityType(typeof(DependentOne));
        SetPrimaryKey(dependentType);
        dependentType.AddProperty(DependentOne.PrincipalOneIdProperty);

        modelBuilder
            .Entity<PrincipalOne>()
            .HasMany(e => e.DependentsOnes)
            .WithOne(e => e.PrincipalOne);

        VerifyWarning(
            CoreResources.LogShadowForeignKeyPropertyCreated(
                new TestLogger<TestLoggingDefinitions>()).GenerateMessage(
                nameof(DependentOne),
                nameof(DependentOne.PrincipalOneId) + "1",
                nameof(DependentOne.PrincipalOneId)),
            modelBuilder);
    }

    [Fact]
    public virtual void Warns_on_uniquified_shadow_key_due_to_unmapped_property()
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        var model = modelBuilder.Model;

        var principalType = model.AddEntityType(typeof(PrincipalTwo));
        SetPrimaryKey(principalType);

        var dependentType = model.AddEntityType(typeof(DependentTwo));
        SetPrimaryKey(dependentType);
        dependentType.AddIgnored(nameof(DependentTwo.PrincipalTwoId));

        modelBuilder
            .Entity<PrincipalTwo>()
            .HasMany(e => e.DependentsTwos)
            .WithOne(e => e.PrincipalTwo);

        VerifyWarning(
            CoreResources.LogShadowForeignKeyPropertyCreated(
                new TestLogger<TestLoggingDefinitions>()).GenerateMessage(
                nameof(DependentTwo),
                nameof(DependentTwo.PrincipalTwoId) + "1",
                nameof(DependentTwo.PrincipalTwoId)),
            modelBuilder);
    }

    [Fact]
    public virtual void Warns_on_uniquified_shadow_key_due_to_use_in_another_relationship()
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        var model = modelBuilder.Model;

        var principalType = model.AddEntityType(typeof(PrincipalThree));
        SetPrimaryKey(principalType);

        var dependentType = model.AddEntityType(typeof(DependentThree));
        SetPrimaryKey(dependentType);
        dependentType.AddProperty(DependentThree.PrincipalThreeIdProperty);

        modelBuilder
            .Entity<PrincipalThree>()
            .HasMany(e => e.DependentsThreesA)
            .WithOne(e => e.PrincipalThreeA)
            .HasForeignKey(e => e.PrincipalThreeId);

        modelBuilder
            .Entity<PrincipalThree>()
            .HasMany(e => e.DependentsThreesB)
            .WithOne(e => e.PrincipalThreeB);

        VerifyWarning(
            CoreResources.LogShadowForeignKeyPropertyCreated(
                new TestLogger<TestLoggingDefinitions>()).GenerateMessage(
                nameof(DependentThree),
                nameof(DependentThree.PrincipalThreeId) + "1",
                nameof(DependentThree.PrincipalThreeId)),
            modelBuilder);
    }

    [Fact]
    public virtual void Warns_on_double_uniquified_shadow_key_due_to_wrong_type()
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        var model = modelBuilder.Model;

        var principalType = model.AddEntityType(typeof(PrincipalFour));
        SetPrimaryKey(principalType);

        var dependentType = model.AddEntityType(typeof(DependentFour));
        SetPrimaryKey(dependentType);
        dependentType.AddProperty(DependentFour.PrincipalFourIdProperty);
        dependentType.AddProperty(DependentFour.PrincipalFourId1Property);

        modelBuilder
            .Entity<PrincipalFour>()
            .HasMany(e => e.DependentsFours)
            .WithOne(e => e.PrincipalFour);

        VerifyWarning(
            CoreResources.LogShadowForeignKeyPropertyCreated(
                new TestLogger<TestLoggingDefinitions>()).GenerateMessage(
                nameof(DependentFour),
                nameof(DependentFour.PrincipalFourId) + "2",
                nameof(DependentFour.PrincipalFourId)),
            modelBuilder);
    }

    [Fact]
    public virtual void Passes_on_foreign_key_with_matching_model_type_and_mismatched_provider_type()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<A>().HasOne<B>().WithMany().HasForeignKey(a => a.P0).HasPrincipalKey(b => b.Id);
        modelBuilder.Entity<A>().Property(a => a.P0).HasConversion<long>();
        modelBuilder.Entity<B>().Property(b => b.Id).HasConversion<short>();

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Detects_shadow_key_referenced_by_foreign_key_by_convention()
    {
        var builder = CreateConventionlessModelBuilder();
        var modelBuilder = (InternalModelBuilder)builder.GetInfrastructure();
        var dependentEntityBuilder = modelBuilder.Entity(typeof(SampleEntityMinimal), ConfigurationSource.Convention)!;
        dependentEntityBuilder.Property(typeof(int), "Id", ConfigurationSource.Convention);
        dependentEntityBuilder.Ignore(nameof(SampleEntityMinimal.ReferencedEntity), ConfigurationSource.Explicit);

        dependentEntityBuilder.PrimaryKey(
            new List<string> { "Id" }, ConfigurationSource.Convention);

        var principalEntityBuilder = modelBuilder.Entity(typeof(ReferencedEntityMinimal), ConfigurationSource.Convention)!;
        principalEntityBuilder.Property(typeof(int), "Id", ConfigurationSource.Convention);
        principalEntityBuilder.PrimaryKey(
            new List<string> { "Id" }, ConfigurationSource.Convention);

        dependentEntityBuilder.Property(typeof(string), "Foo", ConfigurationSource.Convention);
        principalEntityBuilder.Property(typeof(string), "ReferencedFoo", ConfigurationSource.Convention);

        dependentEntityBuilder.HasRelationship(
            principalEntityBuilder.Metadata,
            dependentEntityBuilder.GetOrCreateProperties(
                new List<string> { "Foo" }, ConfigurationSource.Convention)!,
            principalEntityBuilder.HasKey(["ReferencedFoo"], ConfigurationSource.Convention)!.Metadata,
            ConfigurationSource.Convention);

        VerifyError(
            CoreStrings.ReferencedShadowKey(
                typeof(SampleEntityMinimal).Name,
                typeof(ReferencedEntityMinimal).Name,
                "{'Foo' : string}",
                "{'Id' : int}"),
            builder);
    }

    [Fact]
    public virtual void Detects_a_null_primary_key()
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        modelBuilder.Entity<A>(b =>
        {
            b.Property(e => e.Id);
            b.Property(e => e.P0);
            b.Property(e => e.P1);
            b.Property(e => e.P2);
            b.Property(e => e.P3);
        });

        VerifyError(CoreStrings.EntityRequiresKey(nameof(A)), modelBuilder);
    }

    [Fact]
    public virtual void Detects_key_property_with_value_generated_on_update()
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        var model = modelBuilder.Model;
        var entityTypeA = model.AddEntityType(typeof(A));
        SetPrimaryKey(entityTypeA);
        AddProperties(entityTypeA);
        entityTypeA.FindPrimaryKey()!.Properties.Single().ValueGenerated = ValueGenerated.OnUpdate;

        VerifyError(CoreStrings.MutableKeyProperty(nameof(A.Id)), modelBuilder);
    }

    [Fact]
    public virtual void Detects_key_property_with_value_generated_on_add_or_update()
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        var model = modelBuilder.Model;

        var entityTypeA = model.AddEntityType(typeof(A));
        SetPrimaryKey(entityTypeA);
        AddProperties(entityTypeA);
        entityTypeA.FindPrimaryKey()!.Properties.Single().ValueGenerated = ValueGenerated.OnAddOrUpdate;

        VerifyError(CoreStrings.MutableKeyProperty(nameof(A.Id)), modelBuilder);
    }

    [Fact]
    public virtual void Detects_identifying_relationship_cycle()
    {
        var modelBuilder = base.CreateConventionModelBuilder();

        modelBuilder.Entity<C>().HasBaseType((string?)null);
        modelBuilder.Entity<A>().HasOne<B>().WithOne().HasForeignKey<A>(a => a.Id).HasPrincipalKey<B>(b => b.Id).IsRequired();
        modelBuilder.Entity<A>().HasOne<C>().WithOne().HasForeignKey<C>(a => a.Id).HasPrincipalKey<A>(b => b.Id).IsRequired();
        modelBuilder.Entity<C>().HasOne<B>().WithOne().HasForeignKey<B>(a => a.Id).HasPrincipalKey<C>(b => b.Id).IsRequired();

        VerifyError(CoreStrings.IdentifyingRelationshipCycle("A -> B -> C"), modelBuilder);
    }

    [Fact]
    public virtual void Passes_on_relationship_cycle_for_property_configuration()
    {
        var modelBuilder = base.CreateConventionModelBuilder();

        modelBuilder.Entity<C>().HasBaseType((string?)null);
        modelBuilder.Entity<D>().HasBaseType((string?)null);
        modelBuilder.Entity<A>().HasOne<B>().WithOne().HasForeignKey<A>(a => a.Id).HasPrincipalKey<B>(b => b.Id).IsRequired();
        modelBuilder.Entity<A>().HasOne<C>().WithOne().HasForeignKey<C>(c => c.Id).HasPrincipalKey<A>(a => a.Id).IsRequired();
        modelBuilder.Entity<C>().HasOne<B>().WithOne().HasForeignKey<B>(b => b.Id).HasPrincipalKey<C>(c => c.Id).IsRequired();
        modelBuilder.Entity<D>().HasOne<B>().WithOne().HasForeignKey<D>(d => d.Id).HasPrincipalKey<B>(b => b.Id).IsRequired();

        var dId = modelBuilder.Model.FindEntityType(typeof(D))!.FindProperty(nameof(D.Id))!;

        Assert.Null(dId.GetValueConverter());
        Assert.Null(dId.GetProviderClrType());
    }

    [Fact]
    public virtual void Passes_on_multiple_relationship_cycles_for_property_configuration()
    {
        var modelBuilder = base.CreateConventionModelBuilder();

        modelBuilder.Entity<C>().HasBaseType((string?)null);
        modelBuilder.Entity<D>().HasBaseType((string?)null);
        modelBuilder.Entity<A>().HasOne<B>().WithOne().HasForeignKey<A>(a => a.Id).HasPrincipalKey<B>(b => b.Id).IsRequired();
        modelBuilder.Entity<A>().HasOne<C>().WithOne().HasForeignKey<C>(c => c.Id).HasPrincipalKey<A>(a => a.Id).IsRequired();
        modelBuilder.Entity<C>().HasOne<B>().WithOne().HasForeignKey<B>(b => b.Id).HasPrincipalKey<C>(c => c.Id).IsRequired();
        modelBuilder.Entity<C>().HasOne<D>().WithOne().HasForeignKey<D>(d => d.Id).HasPrincipalKey<C>(c => c.Id).IsRequired();
        modelBuilder.Entity<D>().HasOne<E>().WithOne().HasForeignKey<E>(e => e.Id).HasPrincipalKey<D>(d => d.Id).IsRequired();
        modelBuilder.Entity<C>().HasOne<E>().WithOne().HasForeignKey<C>(c => c.Id).HasPrincipalKey<E>(e => e.Id).IsRequired();

        var aId = modelBuilder.Model.FindEntityType(typeof(A))!.FindProperty(nameof(A.Id))!;

        Assert.Null(aId.GetValueConverter());
        Assert.Null(aId.GetProviderClrType());
    }

    [Fact]
    public virtual void Detects_conflicting_converter_and_provider_type_with_relationship_cycle()
    {
        var modelBuilder = base.CreateConventionModelBuilder();

        modelBuilder.Entity<C>().HasBaseType((string?)null);
        modelBuilder.Entity<D>().HasBaseType((string?)null);
        modelBuilder.Entity<A>().Property(b => b.Id).HasConversion<string>();
        modelBuilder.Entity<B>().Property(b => b.Id).HasConversion<CastingConverter<int, int>>();

        modelBuilder.Entity<B>().HasOne<C>().WithOne().HasForeignKey<B>(b => b.Id).HasPrincipalKey<C>(c => c.Id).IsRequired();
        modelBuilder.Entity<B>().HasOne<C>().WithOne().HasForeignKey<C>(c => c.Id).HasPrincipalKey<B>(b => b.Id).IsRequired();
        modelBuilder.Entity<A>().HasOne<D>().WithOne().HasForeignKey<D>(d => d.Id).HasPrincipalKey<A>(a => a.Id).IsRequired();
        modelBuilder.Entity<D>().HasOne<C>().WithOne().HasForeignKey<D>(d => d.Id).HasPrincipalKey<C>(c => c.Id).IsRequired();

        var dId = modelBuilder.Model.FindEntityType(typeof(D))!.FindProperty(nameof(D.Id))!;

        Assert.Equal(
            CoreStrings.ConflictingRelationshipConversions("D", "Id", "string", "CastingConverter<int, int>"),
            Assert.Throws<InvalidOperationException>(dId.GetValueConverter).Message);
        Assert.Equal(
            CoreStrings.ConflictingRelationshipConversions("D", "Id", "string", "CastingConverter<int, int>"),
            Assert.Throws<InvalidOperationException>(dId.GetProviderClrType).Message);
    }

    [Fact]
    public virtual void Detects_conflicting_provider_types_with_relationship_cycle()
    {
        var modelBuilder = base.CreateConventionModelBuilder();

        modelBuilder.Entity<C>().HasBaseType((string?)null);
        modelBuilder.Entity<D>().HasBaseType((string?)null);
        modelBuilder.Entity<C>().Property(c => c.Id).HasConversion<long>();
        modelBuilder.Entity<A>().Property(a => a.Id).HasConversion<string>();

        modelBuilder.Entity<B>().HasOne<C>().WithOne().HasForeignKey<B>(b => b.Id).HasPrincipalKey<C>(c => c.Id).IsRequired();
        modelBuilder.Entity<B>().HasOne<C>().WithOne().HasForeignKey<C>(c => c.Id).HasPrincipalKey<B>(b => b.Id).IsRequired();
        modelBuilder.Entity<A>().HasOne<D>().WithOne().HasForeignKey<D>(d => d.Id).HasPrincipalKey<A>(a => a.Id).IsRequired();
        modelBuilder.Entity<D>().HasOne<C>().WithOne().HasForeignKey<D>(d => d.Id).HasPrincipalKey<C>(c => c.Id).IsRequired();

        var dId = modelBuilder.Model.FindEntityType(typeof(D))!.FindProperty(nameof(D.Id))!;

        Assert.Equal(
            CoreStrings.ConflictingRelationshipConversions("D", "Id", "string", "long"),
            Assert.Throws<InvalidOperationException>(dId.GetValueConverter).Message);
        Assert.Equal(
            CoreStrings.ConflictingRelationshipConversions("D", "Id", "string", "long"),
            Assert.Throws<InvalidOperationException>(dId.GetProviderClrType).Message);
    }

    [Fact]
    public virtual void Detects_relationship_cycle_for_explicit_property_configuration()
    {
        var modelBuilder = base.CreateConventionModelBuilder();

        modelBuilder.Entity<C>().HasBaseType((string?)null);
        modelBuilder.Entity<A>().HasOne<B>().WithOne().HasForeignKey<A>(a => a.Id).HasPrincipalKey<B>(b => b.Id).IsRequired();
        modelBuilder.Entity<A>().HasOne<C>().WithOne().HasForeignKey<C>(a => a.Id).HasPrincipalKey<A>(b => b.Id).IsRequired();
        modelBuilder.Entity<C>().HasOne<B>().WithOne().HasForeignKey<B>(a => a.Id).HasPrincipalKey<C>(b => b.Id).IsRequired();
        modelBuilder.Entity<D>().HasBaseType((string?)null);
        modelBuilder.Entity<D>().HasOne<B>().WithOne().HasForeignKey<D>(a => a.Id).HasPrincipalKey<B>(b => b.Id).IsRequired();

        var aId = modelBuilder.Model.FindEntityType(typeof(A))!.FindProperty(nameof(A.Id))!;
        aId.SetValueConverter((ValueConverter?)null);
        aId.SetProviderClrType(null);

        var dId = modelBuilder.Model.FindEntityType(typeof(D))!.FindProperty(nameof(D.Id))!;
        Assert.Null(dId.GetValueConverter());
        Assert.Null(dId.GetProviderClrType());

        VerifyError(
            CoreStrings.IdentifyingRelationshipCycle("A -> B -> C"),
            modelBuilder);
    }

    [Fact]
    public virtual void Passes_on_multiple_relationship_paths()
    {
        var modelBuilder = base.CreateConventionModelBuilder();

        modelBuilder.Entity<A>();
        modelBuilder.Entity<B>();
        modelBuilder.Entity<C>().HasBaseType((string?)null);
        modelBuilder.Entity<A>().HasOne<B>().WithOne().HasForeignKey<A>(a => a.Id).HasPrincipalKey<B>(b => b.Id).IsRequired();
        modelBuilder.Entity<A>().HasOne<C>().WithOne().HasForeignKey<A>(a => a.Id).HasPrincipalKey<C>(b => b.Id).IsRequired();
        modelBuilder.Entity<C>().HasOne<B>().WithOne().HasForeignKey<B>(a => a.Id).HasPrincipalKey<C>(b => b.Id).IsRequired();

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Passes_on_redundant_foreign_key()
    {
        var modelBuilder = base.CreateConventionModelBuilder();

        modelBuilder.Entity<A>().HasOne<A>().WithOne().IsRequired().HasForeignKey<A>(a => a.Id).HasPrincipalKey<A>(b => b.Id);

        VerifyWarning(
            CoreResources.LogRedundantForeignKey(new TestLogger<TestLoggingDefinitions>()).GenerateMessage("{'Id'}", "A"),
            modelBuilder);
    }

    [Fact]
    public virtual void Passes_on_escapable_foreign_key_cycles()
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        var model = modelBuilder.Model;

        var entityA = model.AddEntityType(typeof(A));
        SetPrimaryKey(entityA);
        AddProperties(entityA);
        var keyA1 = CreateKey(entityA);
        var keyA2 = CreateKey(entityA, startingPropertyIndex: 0, propertyCount: 2);

        var entityB = model.AddEntityType(typeof(B));
        SetPrimaryKey(entityB);
        AddProperties(entityB);

        entityB.AddIgnored(nameof(B.A));
        entityB.AddIgnored(nameof(B.AnotherA));
        entityB.AddIgnored(nameof(B.ManyAs));

        var keyB1 = CreateKey(entityB);
        var keyB2 = CreateKey(entityB, startingPropertyIndex: 1, propertyCount: 2);

        CreateForeignKey(keyA1, keyB1);
        CreateForeignKey(keyB1, keyA1);
        CreateForeignKey(keyA2, keyB2);

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Passes_on_escapable_foreign_key_cycles_not_starting_at_hub()
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        var model = modelBuilder.Model;

        var entityA = model.AddEntityType(typeof(A));
        SetPrimaryKey(entityA);
        AddProperties(entityA);

        var keyA1 = CreateKey(entityA);
        var keyA2 = CreateKey(entityA, startingPropertyIndex: 1, propertyCount: 2);

        var entityB = model.AddEntityType(typeof(B));
        SetPrimaryKey(entityB);
        AddProperties(entityB);

        entityB.AddIgnored(nameof(B.A));
        entityB.AddIgnored(nameof(B.AnotherA));
        entityB.AddIgnored(nameof(B.ManyAs));

        var keyB1 = CreateKey(entityB);
        var keyB2 = CreateKey(entityB, startingPropertyIndex: 0, propertyCount: 2);

        CreateForeignKey(keyA1, keyB1);
        CreateForeignKey(keyB1, keyA1);
        CreateForeignKey(keyB2, keyA2);

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Passes_on_foreign_key_cycle_with_one_GenerateOnAdd()
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        var model = modelBuilder.Model;

        var entityA = model.AddEntityType(typeof(A));
        SetPrimaryKey(entityA);
        AddProperties(entityA);

        var keyA = CreateKey(entityA);

        var entityB = model.AddEntityType(typeof(B));
        AddProperties(entityB);
        SetPrimaryKey(entityB);

        entityB.AddIgnored(nameof(B.A));
        entityB.AddIgnored(nameof(B.AnotherA));
        entityB.AddIgnored(nameof(B.ManyAs));

        var keyB = CreateKey(entityB);

        CreateForeignKey(keyA, keyB);
        CreateForeignKey(keyB, keyA);

        keyA.Properties[0].ValueGenerated = ValueGenerated.OnAdd;

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Passes_on_double_reference_to_root_principal_property()
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        var model = modelBuilder.Model;

        var entityA = model.AddEntityType(typeof(A));
        SetPrimaryKey(entityA);
        AddProperties(entityA);

        var keyA1 = CreateKey(entityA);
        var keyA2 = CreateKey(entityA, startingPropertyIndex: 0, propertyCount: 2);

        var entityB = model.AddEntityType(typeof(B));
        SetPrimaryKey(entityB);
        AddProperties(entityB);

        entityB.AddIgnored(nameof(B.A));
        entityB.AddIgnored(nameof(B.AnotherA));
        entityB.AddIgnored(nameof(B.ManyAs));

        var keyB1 = CreateKey(entityB);
        var keyB2 = CreateKey(entityB, startingPropertyIndex: 0, propertyCount: 2);

        CreateForeignKey(keyA1, keyB1);
        CreateForeignKey(keyA2, keyB2);

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Passes_on_diamond_path_to_root_principal_property()
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        var model = modelBuilder.Model;

        var entityA = model.AddEntityType(typeof(A));
        SetPrimaryKey(entityA);
        AddProperties(entityA);

        var keyA1 = CreateKey(entityA);
        var keyA2 = CreateKey(entityA, startingPropertyIndex: 0, propertyCount: 2);
        var keyA3 = CreateKey(entityA);
        var keyA4 = CreateKey(entityA, startingPropertyIndex: 2, propertyCount: 2);

        var entityB = model.AddEntityType(typeof(B));

        SetPrimaryKey(entityB);
        AddProperties(entityB);
        entityB.AddIgnored(nameof(B.A));
        entityB.AddIgnored(nameof(B.AnotherA));
        entityB.AddIgnored(nameof(B.ManyAs));

        var keyB1 = CreateKey(entityB);
        var keyB2 = CreateKey(entityB, startingPropertyIndex: 1, propertyCount: 2);

        CreateForeignKey(keyA1, keyB1);
        CreateForeignKey(keyA2, keyB2);

        CreateForeignKey(keyB1, keyA3);
        CreateForeignKey(keyB2, keyA4);

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Passes_on_correct_inheritance()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<A>();
        modelBuilder.Entity<D>();

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Detects_skipped_base_type()
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        var model = modelBuilder.Model;

        var entityA = model.AddEntityType(typeof(A));
        SetPrimaryKey(entityA);
        AddProperties(entityA);

        var entityD = modelBuilder.Entity<D>();
        entityD.HasBaseType<A>();

        var entityF = modelBuilder.Entity<F>();
        entityF.HasBaseType<A>();

        entityA.SetDiscriminatorProperty(entityA.AddProperty("Disc", typeof(string)));
        entityA.SetDiscriminatorValue("A");
        entityD.Metadata.SetDiscriminatorValue("D");
        entityF.Metadata.SetDiscriminatorValue("F");

        VerifyError(CoreStrings.InconsistentInheritance(nameof(F), nameof(A), nameof(D)), modelBuilder);
    }

    [Fact]
    public virtual void Detects_abstract_leaf_type()
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        var model = modelBuilder.Model;

        var entityA = model.AddEntityType(typeof(A));
        SetPrimaryKey(entityA);
        AddProperties(entityA);

        var entityAbstract = model.AddEntityType(typeof(Abstract));
        SetBaseType(entityAbstract, entityA);

        entityA.SetDiscriminatorProperty(entityA.AddProperty("Disc", typeof(string)));
        entityA.SetDiscriminatorValue("A");

        VerifyError(CoreStrings.AbstractLeafEntityType(entityAbstract.DisplayName()), modelBuilder);
    }

    [Fact]
    public virtual void Detects_generic_leaf_type()
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        var model = modelBuilder.Model;

        var entityAbstract = model.AddEntityType(typeof(Abstract));
        SetPrimaryKey(entityAbstract);
        AddProperties(entityAbstract);

        var entityGeneric = model.AddEntityType(typeof(Generic<>));
        SetBaseType(entityGeneric, entityAbstract);

        entityAbstract.SetDiscriminatorProperty(entityAbstract.AddProperty("Disc", typeof(string)));

        VerifyError(CoreStrings.AbstractLeafEntityType(entityGeneric.DisplayName()), modelBuilder);
    }

    [Fact]
    public virtual void Passes_on_valid_many_to_many_navigations()
    {
        var modelBuilder = CreateConventionModelBuilder();

        var model = modelBuilder.Model;
        var orderProductEntity = model.AddEntityType(typeof(OrderProduct));
        var orderEntity = model.FindEntityType(typeof(Order))!;
        var productEntity = model.FindEntityType(typeof(Product))!;
        var orderProductForeignKey = orderProductEntity
            .GetForeignKeys().Single(fk => fk.PrincipalEntityType == orderEntity);
        var productOrderForeignKey = orderProductEntity
            .GetForeignKeys().Single(fk => fk.PrincipalEntityType == productEntity);
        orderProductEntity.SetPrimaryKey(
            [orderProductForeignKey.Properties.Single(), productOrderForeignKey.Properties.Single()]);

        var productsNavigation = orderEntity.AddSkipNavigation(
            nameof(Order.Products), null, productEntity, true, false);
        productsNavigation.SetForeignKey(orderProductForeignKey);

        var ordersNavigation = productEntity.AddSkipNavigation(
            nameof(Product.Orders), null, orderEntity, true, false);
        ordersNavigation.SetForeignKey(productOrderForeignKey);

        productsNavigation.SetInverse(ordersNavigation);
        ordersNavigation.SetInverse(productsNavigation);

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Detects_missing_foreign_key_for_skip_navigations()
    {
        var modelBuilder = CreateConventionModelBuilder();

        var model = modelBuilder.Model;
        var orderProductEntity = model.AddEntityType(typeof(OrderProduct));
        var orderEntity = model.FindEntityType(typeof(Order))!;
        var productEntity = model.FindEntityType(typeof(Product))!;
        var orderProductForeignKey = orderProductEntity
            .GetForeignKeys().Single(fk => fk.PrincipalEntityType == orderEntity);
        var productOrderForeignKey = orderProductEntity
            .GetForeignKeys().Single(fk => fk.PrincipalEntityType == productEntity);
        orderProductEntity.SetPrimaryKey(
            [orderProductForeignKey.Properties.Single(), productOrderForeignKey.Properties.Single()]);

        var productsNavigation = orderEntity.AddSkipNavigation(
            nameof(Order.Products), null, productEntity, true, false);

        VerifyError(
            CoreStrings.SkipNavigationNoForeignKey(nameof(Order.Products), nameof(Order)),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_missing_inverse_skip_navigations()
    {
        var modelBuilder = CreateConventionModelBuilder();

        var model = modelBuilder.Model;
        var orderProductEntity = model.AddEntityType(typeof(OrderProduct));
        var orderEntity = model.FindEntityType(typeof(Order))!;
        var productEntity = model.FindEntityType(typeof(Product))!;
        var orderProductForeignKey = orderProductEntity
            .GetForeignKeys().Single(fk => fk.PrincipalEntityType == orderEntity);
        var productOrderForeignKey = orderProductEntity
            .GetForeignKeys().Single(fk => fk.PrincipalEntityType == productEntity);
        orderProductEntity.SetPrimaryKey(
            [orderProductForeignKey.Properties.Single(), productOrderForeignKey.Properties.Single()]);

        var productsNavigation = orderEntity.AddSkipNavigation(
            nameof(Order.Products), null, productEntity, true, false);
        productsNavigation.SetForeignKey(orderProductForeignKey);

        VerifyError(
            CoreStrings.SkipNavigationNoInverse(nameof(Order.Products), nameof(Order)),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_nonCollection_skip_navigations()
    {
        var modelBuilder = CreateConventionModelBuilder();

        var model = modelBuilder.Model;
        var customerEntity = model.AddEntityType(typeof(Customer));
        var orderEntity = model.FindEntityType(typeof(Order));
        var orderDetailsEntity = model.FindEntityType(typeof(OrderDetails))!;
        new EntityTypeBuilder<OrderDetails>(orderDetailsEntity).Ignore(e => e.Customer);

        var productsNavigation = orderDetailsEntity.AddSkipNavigation(
            nameof(OrderDetails.Customer), null, customerEntity, false, false);
        orderDetailsEntity.RemoveIgnored(nameof(OrderDetails.Customer));

        VerifyError(
            CoreStrings.SkipNavigationNonCollection(nameof(OrderDetails.Customer), nameof(OrderDetails)),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_nullable_navigation_that_is_not_a_collection()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Order>().HasOne(o => o.Customer).WithMany(c => c.Orders);
        modelBuilder.Model.FindEntityType(typeof(Order))!.FindNavigation(nameof(Order.Customer))!.SetIsNullable(true);

        VerifyError(
            CoreStrings.NullableNavigationNotCollection(nameof(Order.Customer), nameof(Order)),
            modelBuilder);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public virtual void Detects_IsRequired_on_a_collection_navigation_that_is_not_owned(bool required)
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>().HasMany(c => c.Orders).WithOne(o => o.Customer);
        modelBuilder.Entity<Customer>().Navigation(c => c.Orders).IsRequired(required);

        VerifyError(
            CoreStrings.NonOwnedCollectionNavigationIsRequired(nameof(Customer.Orders), nameof(Customer)),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_value_type_complex_collection()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<WithStructCollection>().ComplexCollection(e => e.Foo);

        VerifyError(
            CoreStrings.ComplexValueTypeCollection(nameof(WithStructCollection), nameof(WithStructCollection.Foo)),
            modelBuilder);
    }

    protected class WithStructCollection
    {
        public int Id { get; set; }
        public List<StructTag> Foo { get; set; } = null!;
    }

    [Fact]
    public virtual void Detects_union_mapped_as_entity_type()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity(typeof(UnionEntity));

        VerifyError(
            CoreStrings.UnionTypeNotSupported(nameof(UnionEntity)),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_union_mapped_as_complex_type()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<WithUnionComplexProperty>().ComplexProperty(e => e.Union);

        VerifyError(
            CoreStrings.UnionTypeNotSupported(
                nameof(WithUnionComplexProperty) + "." + nameof(WithUnionComplexProperty.Union) + "#" + nameof(UnionEntity)),
            modelBuilder);
    }

    protected union UnionEntity(int);

    protected class WithUnionComplexProperty
    {
        public int Id { get; set; }
        public UnionEntity Union { get; set; }
    }

    [Fact]
    public virtual void Detects_non_list_complex_collection()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<WithReadOnlyCollection>(eb =>
        {
            eb.Property(e => e.Id);
            eb.ComplexCollection(
                e => e.Tags,
                cb => cb.Property(p => p.Key).IsRequired());
        });

        VerifyError(
            CoreStrings.NonListCollection(
                nameof(WithReadOnlyCollection), nameof(WithReadOnlyCollection.Tags), "IReadOnlyCollection<JsonbField>",
                "IList<JsonbField>"),
            modelBuilder);
    }

    protected class WithReadOnlyCollection
    {
        public int Id { get; set; }
        public IReadOnlyCollection<JsonbField> Tags { get; set; } = null!;
    }

    [Fact]
    public virtual void Detects_shadow_complex_properties()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Ignore(typeof(Order));

        var model = modelBuilder.Model;
        var customerEntity = model.AddEntityType(typeof(Customer));
        customerEntity.AddComplexProperty("CustomerDetails", typeof(SponsorDetails), typeof(SponsorDetails));

        VerifyError(
            CoreStrings.ComplexPropertyShadow(nameof(Customer), "CustomerDetails"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_shadow_properties_on_value_type_complex_types()
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        var model = modelBuilder.Model;
        var entityType = model.AddEntityType(typeof(SampleEntity));
        entityType.AddProperty(nameof(SampleEntity.Id), typeof(int));

        var complexProperty = entityType.AddComplexProperty("Tag", typeof(StructTag), typeof(StructTag));

        complexProperty.ComplexType.AddProperty("ShadowProperty", typeof(string));

        VerifyError(
            CoreStrings.ComplexValueTypeShadowProperty("SampleEntity.Tag#StructTag", "ShadowProperty"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_shadow_properties_on_complex_types()
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        var model = modelBuilder.Model;
        var entityType = model.AddEntityType(typeof(SampleEntity));
        entityType.AddProperty(nameof(SampleEntity.Id), typeof(int));

        var complexProperty = entityType.AddComplexProperty("ReferencedEntity", typeof(ReferencedEntity), typeof(ReferencedEntity));

        complexProperty.ComplexType.AddProperty("ShadowProperty", typeof(string));

        VerifyError(
            CoreStrings.ComplexTypeShadowProperty("SampleEntity.ReferencedEntity#ReferencedEntity", "ShadowProperty"),
            modelBuilder);
    }

    [Fact]
    public virtual void Passes_for_discriminator_shadow_property_on_complex_types()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<SampleEntity>(eb =>
        {
            eb.ComplexProperty(
                e => e.ReferencedEntity, cpb =>
                {
                    cpb.HasDiscriminator();
                });
            eb.Ignore(e => e.AnotherReferencedEntity);
        });

        var model = Validate(modelBuilder);
        var complexType = model.FindEntityType(typeof(SampleEntity))!
            .FindComplexProperty(nameof(SampleEntity.ReferencedEntity))!.ComplexType;
        var discriminatorProperty = complexType.FindDiscriminatorProperty()!;

        Assert.True(discriminatorProperty.IsShadowProperty());
    }

    [Fact]
    public virtual void Detects_discriminator_property_on_complex_collection()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<SampleEntity>(eb =>
        {
            eb.ComplexCollection(
                e => e.OtherSamples, ccb =>
                {
                    var complexType = ccb.Metadata.ComplexType;
                    var discriminatorProperty = complexType.AddProperty("Discriminator", typeof(string));
                    complexType.SetDiscriminatorProperty(discriminatorProperty);
                });
        });

        VerifyError(
            CoreStrings.DiscriminatorPropertyNotAllowedOnComplexCollection(
                "SampleEntity.OtherSamples#SampleEntity",
                "SampleEntity.OtherSamples#SampleEntity"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_indexer_complex_properties()
    {
        var modelBuilder = CreateConventionModelBuilder();

        var model = modelBuilder.Model;
        var customerEntity = model.AddEntityType("Customer");
        customerEntity.AddComplexProperty(
            "CustomerDetails", typeof(SponsorDetails), customerEntity.FindIndexerPropertyInfo()!, typeof(SponsorDetails));

        VerifyError(
            CoreStrings.ComplexPropertyIndexer("Customer (Dictionary<string, object>)", "CustomerDetails"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_key_traversing_nullable_complex_property()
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
            b.HasAlternateKey("ReferencedEntity.SampleEntityId");
            b.ComplexProperty(e => e.ReferencedEntity).IsRequired(false);
        });

        VerifyError(
            CoreStrings.KeyOnNullableComplexProperty(
                "{'SampleEntityId'}", nameof(SampleEntity), nameof(SampleEntity.ReferencedEntity)),
            modelBuilder);
    }

    [Fact]
    public virtual void Passes_on_index_traversing_nullable_complex_property()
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
            b.HasIndex("ReferencedEntity.SampleEntityId");
            b.ComplexProperty(e => e.ReferencedEntity).IsRequired(false);
        });

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Detects_index_on_complex_collection_property()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<EntityWithComplexCollection>(b =>
        {
            b.HasKey(e => e.Id);
            b.ComplexCollection(e => e.Items);
        });

        var entityType = (EntityType)modelBuilder.Model.FindEntityType(typeof(EntityWithComplexCollection))!;
        var collectionProperty = entityType.FindComplexProperty(nameof(EntityWithComplexCollection.Items))!;
        entityType.AddIndex([collectionProperty], [[null]], ConfigurationSource.Explicit);

        VerifyError(
            CoreStrings.IndexOnComplexProperty(
                "{'Items'}", nameof(EntityWithComplexCollection), nameof(EntityWithComplexCollection.Items)),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_index_traversing_complex_collection()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<EntityWithComplexCollection>(b =>
        {
            b.HasKey(e => e.Id);
            b.ComplexCollection(e => e.Items);
        });

        var entityType = (EntityType)modelBuilder.Model.FindEntityType(typeof(EntityWithComplexCollection))!;
        var collectionProperty = entityType.FindComplexProperty(nameof(EntityWithComplexCollection.Items))!;
        var leaf = collectionProperty.ComplexType.FindProperty(nameof(ComplexCollectionItem.Value))!;
        entityType.AddIndex([leaf], [[null]], ConfigurationSource.Explicit);

        VerifyError(
            CoreStrings.IndexOnComplexCollection(
                "{'Value'}", nameof(EntityWithComplexCollection), nameof(EntityWithComplexCollection.Items)),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_key_traversing_complex_collection()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<EntityWithComplexCollection>(b =>
        {
            b.HasKey(e => e.Id);
            b.ComplexCollection(e => e.Items);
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

    [Fact]
    public virtual void Detects_foreign_key_traversing_complex_collection()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<EntityWithComplexCollection>(b =>
        {
            b.HasKey(e => e.Id);
            b.ComplexCollection(e => e.Items);
        });

        var entityType = (EntityType)modelBuilder.Model.FindEntityType(typeof(EntityWithComplexCollection))!;
        var collectionProperty = entityType.FindComplexProperty(nameof(EntityWithComplexCollection.Items))!;
        var leaf = collectionProperty.ComplexType.FindProperty(nameof(ComplexCollectionItem.Value))!;
        entityType.AddForeignKey(
            [leaf], entityType.FindPrimaryKey()!, entityType, ConfigurationSource.Explicit, ConfigurationSource.Explicit);

        VerifyError(
            CoreStrings.ForeignKeyOnComplexCollection(
                "{'Value'}", nameof(EntityWithComplexCollection), nameof(EntityWithComplexCollection.Items)),
            modelBuilder);
    }

    [Theory, InlineData(false), InlineData(true)]
    public virtual void Detects_non_nullable_foreign_key_property_traversing_optional_complex_property(bool relationshipRequired)
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<EntityWithNestedComplex>(b =>
        {
            b.HasKey(e => e.Id);
            b.ComplexProperty(e => e.Outer, c =>
            {
                c.IsRequired(false);
                c.ComplexProperty(o => o.Inner);
            });
            b.HasOne<EntityWithNestedComplex>()
                .WithMany()
                .HasForeignKey("Outer.Inner.InnerValue")
                .IsRequired(relationshipRequired);
        });

        VerifyError(
            CoreStrings.ForeignKeyOnNullableComplexProperty(
                "{'InnerValue'}", nameof(EntityWithNestedComplex), nameof(InnerComplex.InnerValue), nameof(EntityWithNestedComplex.Outer)),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_required_foreign_key_traversing_optional_complex_property()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<EntityWithNullableComplexForeignKey>(b =>
        {
            b.HasKey(e => e.Id);
            b.ComplexProperty(e => e.Link).IsRequired(false);
            b.HasOne<EntityWithNullableComplexForeignKey>()
                .WithMany()
                .HasForeignKey("Link.Value")
                .IsRequired();
        });

        VerifyError(
            CoreStrings.ForeignKeyOnNullableComplexProperty(
                "{'Value'}",
                nameof(EntityWithNullableComplexForeignKey),
                nameof(NullableComplexForeignKey.Value),
                nameof(EntityWithNullableComplexForeignKey.Link)),
            modelBuilder);
    }

    private class EntityWithNullableComplexForeignKey
    {
        public int Id { get; set; }
        public NullableComplexForeignKey? Link { get; set; }
    }

    private class NullableComplexForeignKey
    {
        public int? Value { get; set; }
    }

    protected class EntityWithComplexCollection
    {
        public int Id { get; set; }
        public List<ComplexCollectionItem> Items { get; set; } = null!;
    }

    protected class ComplexCollectionItem
    {
        public int Value { get; set; }
    }

    [Fact]
    public virtual void Detects_composite_index_with_scalar_and_complex_properties()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<SampleEntity>(b =>
        {
            b.HasKey(e => e.Id);
            b.Ignore(e => e.OtherSamples);
            b.Ignore(e => e.AnotherReferencedEntity);
            b.Ignore(e => e.Number);
            b.ComplexProperty(e => e.ReferencedEntity);
            b.HasIndex(e => new { e.Name, e.ReferencedEntity });
        });

        VerifyError(
            CoreStrings.IndexOnComplexProperty(
                "{'Name', 'ReferencedEntity'}",
                nameof(SampleEntity),
                nameof(SampleEntity.ReferencedEntity)),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_index_on_complex_property()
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
            CoreStrings.IndexOnComplexProperty(
                "{'ReferencedEntity'}",
                nameof(SampleEntity),
                nameof(SampleEntity.ReferencedEntity)),
            modelBuilder);
    }

    private class EntityWithNestedComplex
    {
        public int Id { get; set; }
        public OuterComplex Outer { get; set; } = null!;
    }

    private class OuterComplex
    {
        public int OuterValue { get; set; }
        public InnerComplex Inner { get; set; } = null!;
    }

    private class InnerComplex
    {
        public int InnerValue { get; set; }
    }

    [Fact]
    public virtual void Passes_on_valid_owned_entity_types()
    {
        var builder = CreateConventionlessModelBuilder();
        var modelBuilder = (InternalModelBuilder)builder.GetInfrastructure();
        var entityTypeBuilder = modelBuilder.Entity(typeof(SampleEntity), ConfigurationSource.Convention)!;
        entityTypeBuilder.PrimaryKey([nameof(SampleEntity.Id)], ConfigurationSource.Convention);
        entityTypeBuilder.Ignore(nameof(SampleEntity.Name), ConfigurationSource.Explicit);
        entityTypeBuilder.Ignore(nameof(SampleEntity.Number), ConfigurationSource.Explicit);
        entityTypeBuilder.Ignore(nameof(SampleEntity.OtherSamples), ConfigurationSource.Explicit);
        entityTypeBuilder.Ignore(nameof(SampleEntity.AnotherReferencedEntity), ConfigurationSource.Explicit);

        var ownershipBuilder = entityTypeBuilder.HasOwnership(
            typeof(ReferencedEntity), nameof(SampleEntity.ReferencedEntity), ConfigurationSource.Convention)!;

        var ownedTypeBuilder = ownershipBuilder.Metadata.DeclaringEntityType.Builder!;
        ownedTypeBuilder.PrimaryKey(ownershipBuilder.Metadata.Properties.Select(p => p.Name).ToList(), ConfigurationSource.Convention);
        ownedTypeBuilder.Ignore(nameof(ReferencedEntity.Id), ConfigurationSource.Explicit);
        ownedTypeBuilder.Ignore(nameof(ReferencedEntity.SampleEntityId), ConfigurationSource.Explicit);

        Validate(builder);
    }

    [Fact]
    public virtual void Detects_entity_type_with_multiple_ownerships()
    {
        var builder = CreateConventionlessModelBuilder();
        var modelBuilder = (InternalModelBuilder)builder.GetInfrastructure();

        var entityTypeBuilder = modelBuilder.Entity(typeof(SampleEntity), ConfigurationSource.Convention)!;
        entityTypeBuilder.PrimaryKey([nameof(SampleEntity.Id)], ConfigurationSource.Convention);
        entityTypeBuilder.Ignore(nameof(SampleEntity.Number), ConfigurationSource.Explicit);
        entityTypeBuilder.Ignore(nameof(SampleEntity.Name), ConfigurationSource.Explicit);
        entityTypeBuilder.Ignore(nameof(SampleEntity.OtherSamples), ConfigurationSource.Explicit);

        var ownershipBuilder = entityTypeBuilder.HasOwnership(
            typeof(ReferencedEntity), nameof(SampleEntity.ReferencedEntity), ConfigurationSource.Convention)!;

        var ownedTypeBuilder = ownershipBuilder.Metadata.DeclaringEntityType.Builder!;
        ownedTypeBuilder.PrimaryKey(ownershipBuilder.Metadata.Properties.Select(p => p.Name).ToList(), ConfigurationSource.Convention);

        ownedTypeBuilder.HasRelationship(
                entityTypeBuilder.Metadata, null, nameof(SampleEntity.AnotherReferencedEntity), ConfigurationSource.Convention,
            setTargetAsPrincipal: true)!
            .Metadata.IsOwnership = true;

        ownedTypeBuilder.Ignore(nameof(ReferencedEntity.Id), ConfigurationSource.Explicit);
        ownedTypeBuilder.Ignore(nameof(ReferencedEntity.SampleEntityId), ConfigurationSource.Explicit);

        VerifyError(
            CoreStrings.MultipleOwnerships(
                nameof(ReferencedEntity), "'SampleEntity.ReferencedEntity', 'SampleEntity.AnotherReferencedEntity'"),
            builder);
    }

    [Fact]
    public virtual void Detects_ownership_with_non_cascade_delete_behavior()
    {
        var builder = CreateConventionlessModelBuilder();
        var modelBuilder = (InternalModelBuilder)builder.GetInfrastructure();
        var entityTypeBuilder = modelBuilder.Entity(typeof(SampleEntity), ConfigurationSource.Convention)!;
        entityTypeBuilder.PrimaryKey([nameof(SampleEntity.Id)], ConfigurationSource.Convention);
        entityTypeBuilder.Ignore(nameof(SampleEntity.Name), ConfigurationSource.Explicit);
        entityTypeBuilder.Ignore(nameof(SampleEntity.Number), ConfigurationSource.Explicit);
        entityTypeBuilder.Ignore(nameof(SampleEntity.OtherSamples), ConfigurationSource.Explicit);
        entityTypeBuilder.Ignore(nameof(SampleEntity.AnotherReferencedEntity), ConfigurationSource.Explicit);

        var ownershipBuilder = entityTypeBuilder.HasOwnership(
            typeof(ReferencedEntity), nameof(SampleEntity.ReferencedEntity), ConfigurationSource.Convention)!;

        var ownedTypeBuilder = ownershipBuilder.Metadata.DeclaringEntityType.Builder!;
        ownedTypeBuilder.PrimaryKey(ownershipBuilder.Metadata.Properties.Select(p => p.Name).ToList(), ConfigurationSource.Convention);
        ownedTypeBuilder.Ignore(nameof(ReferencedEntity.Id), ConfigurationSource.Explicit);
        ownedTypeBuilder.Ignore(nameof(ReferencedEntity.SampleEntityId), ConfigurationSource.Explicit);

        ownershipBuilder.Metadata.DeleteBehavior = DeleteBehavior.Restrict;

        VerifyError(
            CoreStrings.OwnershipNotCascadeDelete(
                nameof(SampleEntity), nameof(ReferencedEntity), DeleteBehavior.Restrict, DeleteBehavior.Cascade),
            builder);
    }

    [Fact]
    public virtual void Detects_optional_ownership()
    {
        var builder = CreateConventionlessModelBuilder();
        var modelBuilder = (InternalModelBuilder)builder.GetInfrastructure();
        var entityTypeBuilder = modelBuilder.Entity(typeof(SampleEntity), ConfigurationSource.Convention)!;
        entityTypeBuilder.PrimaryKey([nameof(SampleEntity.Id)], ConfigurationSource.Convention);
        entityTypeBuilder.Ignore(nameof(SampleEntity.Name), ConfigurationSource.Explicit);
        entityTypeBuilder.Ignore(nameof(SampleEntity.Number), ConfigurationSource.Explicit);
        entityTypeBuilder.Ignore(nameof(SampleEntity.OtherSamples), ConfigurationSource.Explicit);
        entityTypeBuilder.Ignore(nameof(SampleEntity.AnotherReferencedEntity), ConfigurationSource.Explicit);

        var ownershipBuilder = entityTypeBuilder.HasOwnership(
            typeof(ReferencedEntity), nameof(SampleEntity.ReferencedEntity), ConfigurationSource.Convention)!;

        var ownedTypeBuilder = ownershipBuilder.Metadata.DeclaringEntityType.Builder!;
        ownedTypeBuilder.PrimaryKey(ownershipBuilder.Metadata.Properties.Select(p => p.Name).ToList(), ConfigurationSource.Convention);
        ownedTypeBuilder.Ignore(nameof(ReferencedEntity.Id), ConfigurationSource.Explicit);
        ownedTypeBuilder.Ignore(nameof(ReferencedEntity.SampleEntityId), ConfigurationSource.Explicit);

        ownershipBuilder.Metadata.IsRequired = false;

        VerifyError(
            CoreStrings.OwnershipNotRequired(nameof(SampleEntity), nameof(ReferencedEntity)),
            builder);
    }

    [Fact]
    public virtual void Detects_principal_owned_entity_type()
    {
        var builder = CreateConventionlessModelBuilder();
        var modelBuilder = (InternalModelBuilder)builder.GetInfrastructure();

        var entityTypeBuilder = modelBuilder.Entity(typeof(SampleEntity), ConfigurationSource.Convention)!;
        entityTypeBuilder.PrimaryKey([nameof(SampleEntity.Id)], ConfigurationSource.Convention);
        entityTypeBuilder.Ignore(nameof(SampleEntity.Number), ConfigurationSource.Explicit);
        entityTypeBuilder.Ignore(nameof(SampleEntity.Name), ConfigurationSource.Explicit);
        entityTypeBuilder.Ignore(nameof(SampleEntity.OtherSamples), ConfigurationSource.Explicit);
        entityTypeBuilder.Ignore(nameof(SampleEntity.AnotherReferencedEntity), ConfigurationSource.Explicit);

        var ownershipBuilder = entityTypeBuilder.HasOwnership(
            typeof(ReferencedEntity), nameof(SampleEntity.ReferencedEntity), ConfigurationSource.Convention)!;

        var ownedTypeBuilder = ownershipBuilder.Metadata.DeclaringEntityType.Builder!;
        ownedTypeBuilder.Ignore(nameof(ReferencedEntity.Id), ConfigurationSource.Explicit);
        ownedTypeBuilder.Ignore(nameof(ReferencedEntity.SampleEntityId), ConfigurationSource.Explicit);
        ownedTypeBuilder.PrimaryKey(ownershipBuilder.Metadata.Properties.Select(p => p.Name).ToList(), ConfigurationSource.Convention);

        var anotherEntityTypeBuilder = modelBuilder.Entity(typeof(AnotherSampleEntity), ConfigurationSource.Convention)!;
        anotherEntityTypeBuilder.PrimaryKey([nameof(AnotherSampleEntity.Id)], ConfigurationSource.Convention);

        anotherEntityTypeBuilder.HasRelationship(
            ownedTypeBuilder.Metadata, nameof(AnotherSampleEntity.ReferencedEntity), ConfigurationSource.Convention,
            targetIsPrincipal: true);

        VerifyError(
            CoreStrings.PrincipalOwnedType(
                nameof(AnotherSampleEntity) + "." + nameof(AnotherSampleEntity.ReferencedEntity),
                nameof(ReferencedEntity),
                nameof(ReferencedEntity)),
            builder);
    }

    [Fact]
    public virtual void Detects_non_owner_navigation_to_owned_entity_type()
    {
        var builder = CreateConventionlessModelBuilder();
        var modelBuilder = (InternalModelBuilder)builder.GetInfrastructure();

        var entityTypeBuilder = modelBuilder.Entity(typeof(SampleEntity), ConfigurationSource.Convention)!;
        entityTypeBuilder.PrimaryKey([nameof(SampleEntity.Id)], ConfigurationSource.Convention);
        entityTypeBuilder.Ignore(nameof(SampleEntity.Number), ConfigurationSource.Explicit);
        entityTypeBuilder.Ignore(nameof(SampleEntity.Name), ConfigurationSource.Explicit);
        entityTypeBuilder.Ignore(nameof(SampleEntity.OtherSamples), ConfigurationSource.Explicit);
        entityTypeBuilder.Ignore(nameof(SampleEntity.AnotherReferencedEntity), ConfigurationSource.Explicit);

        var ownershipBuilder = entityTypeBuilder.HasOwnership(
            typeof(ReferencedEntity), nameof(SampleEntity.ReferencedEntity), ConfigurationSource.Convention)!;

        var ownedTypeBuilder = ownershipBuilder.Metadata.DeclaringEntityType.Builder!;
        ownedTypeBuilder.PrimaryKey(ownershipBuilder.Metadata.Properties.Select(p => p.Name).ToList(), ConfigurationSource.Convention);
        ownedTypeBuilder.Ignore(nameof(ReferencedEntity.Id), ConfigurationSource.Explicit);
        ownedTypeBuilder.Ignore(nameof(ReferencedEntity.SampleEntityId), ConfigurationSource.Explicit);

        var anotherEntityTypeBuilder = modelBuilder.Entity(typeof(AnotherSampleEntity), ConfigurationSource.Convention)!;
        anotherEntityTypeBuilder.PrimaryKey([nameof(AnotherSampleEntity.Id)], ConfigurationSource.Convention);

        anotherEntityTypeBuilder.HasRelationship(
            ownedTypeBuilder.Metadata, nameof(AnotherSampleEntity.ReferencedEntity), ConfigurationSource.Convention)!
            .HasEntityTypes(anotherEntityTypeBuilder.Metadata, ownedTypeBuilder.Metadata, ConfigurationSource.Convention);

        VerifyError(
            CoreStrings.InverseToOwnedType(
                nameof(AnotherSampleEntity), nameof(SampleEntity.ReferencedEntity), nameof(ReferencedEntity), nameof(SampleEntity)),
            builder);
    }

    [Fact]
    public virtual void Detects_derived_owned_entity_type()
    {
        var builder = CreateConventionlessModelBuilder();
        var modelBuilder = (InternalModelBuilder)builder.GetInfrastructure();

        var entityTypeBuilder = modelBuilder.Entity(typeof(B), ConfigurationSource.Convention)!;
        entityTypeBuilder.PrimaryKey([nameof(B.Id)], ConfigurationSource.Convention);
        entityTypeBuilder.Property(typeof(int?), nameof(B.P0), ConfigurationSource.Explicit);
        entityTypeBuilder.Property(typeof(int?), nameof(B.P1), ConfigurationSource.Explicit);
        entityTypeBuilder.Property(typeof(int?), nameof(B.P2), ConfigurationSource.Explicit);
        entityTypeBuilder.Property(typeof(int?), nameof(B.P3), ConfigurationSource.Explicit);
        entityTypeBuilder.Ignore(nameof(B.AnotherA), ConfigurationSource.Explicit);
        entityTypeBuilder.Ignore(nameof(B.ManyAs), ConfigurationSource.Explicit);

        var ownershipBuilder = entityTypeBuilder.HasOwnership(typeof(D), nameof(B.A), ConfigurationSource.Convention)!;
        var ownedTypeBuilder = ownershipBuilder.Metadata.DeclaringEntityType.Builder!;
        ownedTypeBuilder.PrimaryKey(ownershipBuilder.Metadata.Properties.Select(p => p.Name).ToList(), ConfigurationSource.Convention);
        ownedTypeBuilder.HasNoRelationship(ownershipBuilder.Metadata, ConfigurationSource.Convention);

        var baseOwnershipBuilder = entityTypeBuilder.HasOwnership(typeof(A), nameof(B.A), ConfigurationSource.Convention)!;
        var anotherEntityTypeBuilder = baseOwnershipBuilder.Metadata.DeclaringEntityType.Builder!;
        anotherEntityTypeBuilder = modelBuilder.Entity(typeof(A), ConfigurationSource.Convention)!;
        anotherEntityTypeBuilder.PrimaryKey([nameof(A.Id)], ConfigurationSource.Convention);
        anotherEntityTypeBuilder.Property(typeof(int?), nameof(A.P0), ConfigurationSource.Explicit);
        anotherEntityTypeBuilder.Property(typeof(int?), nameof(A.P1), ConfigurationSource.Explicit);
        anotherEntityTypeBuilder.Property(typeof(int?), nameof(A.P2), ConfigurationSource.Explicit);
        anotherEntityTypeBuilder.Property(typeof(int?), nameof(A.P3), ConfigurationSource.Explicit);

        Assert.NotNull(ownedTypeBuilder.HasBaseType(typeof(A), ConfigurationSource.DataAnnotation));

        var entityA = (IMutableEntityType)anotherEntityTypeBuilder.Metadata;
        entityA.SetDiscriminatorProperty(entityA.AddProperty("Disc", typeof(string)));
        entityA.SetDiscriminatorValue("A");
        ((IMutableEntityType)ownedTypeBuilder.Metadata).SetDiscriminatorValue("D");

        VerifyError(CoreStrings.OwnedDerivedType(nameof(D)), builder);
    }

    [Fact]
    public virtual void Detects_owned_entity_type_without_ownership()
    {
        var builder = CreateConventionlessModelBuilder();
        var modelBuilder = (InternalModelBuilder)builder.GetInfrastructure();
        modelBuilder.Owned(typeof(A), ConfigurationSource.Convention);
        var aBuilder = modelBuilder.Entity(typeof(A), ConfigurationSource.Convention)!;
        aBuilder.Ignore(nameof(A.Id), ConfigurationSource.Explicit);
        aBuilder.Ignore(nameof(A.P0), ConfigurationSource.Explicit);
        aBuilder.Ignore(nameof(A.P1), ConfigurationSource.Explicit);
        aBuilder.Ignore(nameof(A.P2), ConfigurationSource.Explicit);
        aBuilder.Ignore(nameof(A.P3), ConfigurationSource.Explicit);

        VerifyError(CoreStrings.OwnerlessOwnedType(nameof(A)), builder);
    }

    [Fact]
    public virtual void Detects_ForeignKey_on_inherited_generated_key_property()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Abstract>().Property<int>("SomeId").ValueGeneratedOnAdd();
        modelBuilder.Entity<Abstract>().HasAlternateKey("SomeId");
        modelBuilder.Entity<Generic<int>>().HasOne<Abstract>().WithOne().HasForeignKey<Generic<int>>("SomeId");
        modelBuilder.Entity<Generic<string>>().Metadata.SetDiscriminatorValue("GenericString");

        VerifyError(
            CoreStrings.ForeignKeyPropertyInKey(
                "SomeId",
                "Generic<int>",
                "{'SomeId'}",
                nameof(Abstract)), modelBuilder);
    }

    [Fact]
    public virtual void Passes_for_ForeignKey_on_inherited_generated_key_property_abstract_base()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Abstract>().Property(e => e.Id).ValueGeneratedOnAdd();
        modelBuilder.Entity<Generic<int>>().HasOne<Abstract>().WithOne().HasForeignKey<Generic<int>>(e => e.Id);

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Passes_for_ForeignKey_on_inherited_generated_composite_key_property()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Abstract>().Property<int>("SomeId").ValueGeneratedOnAdd();
        modelBuilder.Entity<Abstract>().Property<int>("SomeOtherId").ValueGeneratedOnAdd();
        modelBuilder.Entity<Abstract>().HasAlternateKey("SomeId", "SomeOtherId");
        modelBuilder.Entity<Generic<int>>().HasOne<Abstract>().WithOne().HasForeignKey<Generic<int>>("SomeId");
        modelBuilder.Entity<Generic<string>>();

        Validate(modelBuilder);
    }

    [Theory, InlineData(ChangeTrackingStrategy.ChangedNotifications),
     InlineData(ChangeTrackingStrategy.ChangingAndChangedNotifications),
     InlineData(ChangeTrackingStrategy.ChangingAndChangedNotificationsWithOriginalValues)]
    public virtual void Detects_non_notifying_entities(ChangeTrackingStrategy changeTrackingStrategy)
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        var model = modelBuilder.Model;

        var entityType = model.AddEntityType(typeof(NonNotifyingEntity));
        var id = entityType.AddProperty("Id");
        entityType.SetPrimaryKey(id);

        model.SetChangeTrackingStrategy(changeTrackingStrategy);

        VerifyError(
            CoreStrings.ChangeTrackingInterfaceMissing("NonNotifyingEntity", changeTrackingStrategy, "INotifyPropertyChanged"),
            modelBuilder);
    }

    [Theory, InlineData(ChangeTrackingStrategy.ChangingAndChangedNotifications),
     InlineData(ChangeTrackingStrategy.ChangingAndChangedNotificationsWithOriginalValues)]
    public virtual void Detects_changed_only_notifying_entities(ChangeTrackingStrategy changeTrackingStrategy)
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        var model = modelBuilder.Model;

        var entityType = model.AddEntityType(typeof(ChangedOnlyEntity));
        var id = entityType.AddProperty("Id");
        entityType.SetPrimaryKey(id);

        model.SetChangeTrackingStrategy(changeTrackingStrategy);

        VerifyError(
            CoreStrings.ChangeTrackingInterfaceMissing("ChangedOnlyEntity", changeTrackingStrategy, "INotifyPropertyChanging"),
            modelBuilder);
    }

    [Theory, InlineData(ChangeTrackingStrategy.ChangedNotifications),
     InlineData(ChangeTrackingStrategy.ChangingAndChangedNotifications),
     InlineData(ChangeTrackingStrategy.ChangingAndChangedNotificationsWithOriginalValues)]
    public virtual void Detects_complex_collections_with_notifications(ChangeTrackingStrategy changeTrackingStrategy)
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        var model = modelBuilder.Model;

        var entityType = model.AddEntityType(typeof(WithFullNotificationCollection));
        var id = entityType.AddProperty("Id");
        entityType.SetPrimaryKey(id);
        entityType.AddComplexProperty("Foo");

        model.SetChangeTrackingStrategy(changeTrackingStrategy);

        VerifyError(
            CoreStrings.ChangeTrackingInterfaceMissing("WithFullNotificationCollection", changeTrackingStrategy, "INotifyPropertyChanged"),
            modelBuilder);
    }

    protected class WithFullNotificationCollection
    {
        public int Id { get; set; }
        public List<FullNotificationEntity> Foo { get; set; } = null!;
    }

    [Theory, InlineData(ChangeTrackingStrategy.ChangedNotifications),
     InlineData(ChangeTrackingStrategy.ChangingAndChangedNotifications),
     InlineData(ChangeTrackingStrategy.ChangingAndChangedNotificationsWithOriginalValues)]
    public virtual void Detects_complex_properties_with_notifications(ChangeTrackingStrategy changeTrackingStrategy)
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        var model = modelBuilder.Model;

        var entityType = model.AddEntityType(typeof(WithFullNotificationProperty));
        var id = entityType.AddProperty("Id");
        entityType.SetPrimaryKey(id);
        entityType.AddComplexProperty("Foo");

        model.SetChangeTrackingStrategy(changeTrackingStrategy);

        VerifyError(
            CoreStrings.ChangeTrackingInterfaceMissing("WithFullNotificationProperty", changeTrackingStrategy, "INotifyPropertyChanged"),
            modelBuilder);
    }

    protected class WithFullNotificationProperty
    {
        public int Id { get; set; }
        public FullNotificationEntity Foo { get; set; } = null!;
    }

    [Theory, InlineData(ChangeTrackingStrategy.Snapshot), InlineData(ChangeTrackingStrategy.ChangedNotifications),
     InlineData(ChangeTrackingStrategy.ChangingAndChangedNotifications),
     InlineData(ChangeTrackingStrategy.ChangingAndChangedNotificationsWithOriginalValues)]
    public virtual void Passes_for_fully_notifying_entities(ChangeTrackingStrategy changeTrackingStrategy)
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        var model = modelBuilder.Model;

        var entityType = model.AddEntityType(typeof(FullNotificationEntity));
        var id = entityType.AddProperty("Id");
        entityType.SetPrimaryKey(id);

        model.SetChangeTrackingStrategy(changeTrackingStrategy);

        Validate(modelBuilder);
    }

    [Theory, InlineData(ChangeTrackingStrategy.Snapshot), InlineData(ChangeTrackingStrategy.ChangedNotifications)]
    public virtual void Passes_for_changed_only_entities_with_snapshot_or_changed_only_tracking(
        ChangeTrackingStrategy changeTrackingStrategy)
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        var model = modelBuilder.Model;

        var entityType = model.AddEntityType(typeof(ChangedOnlyEntity));
        var id = entityType.AddProperty("Id");
        entityType.SetPrimaryKey(id);

        model.SetChangeTrackingStrategy(changeTrackingStrategy);

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Passes_for_non_notifying_entities_with_snapshot_tracking()
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        var model = modelBuilder.Model;

        var entityType = model.AddEntityType(typeof(NonNotifyingEntity));
        var id = entityType.AddProperty("Id");
        entityType.SetPrimaryKey(id);

        model.SetChangeTrackingStrategy(ChangeTrackingStrategy.Snapshot);

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Passes_for_valid_seeds()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<A>().HasData(
            new A { Id = 1 });
        modelBuilder.Entity<D>().HasData(
            new D { Id = 2, P0 = 3 });

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Passes_for_ignored_invalid_seeded_properties()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<EntityWithInvalidProperties>(eb =>
        {
            eb.Ignore(e => e.NotImplemented);

            eb.HasData(
                new EntityWithInvalidProperties { Id = -1 });

            eb.HasData(
                new
                {
                    Id = -2,
                    NotImplemented = true,
                    Static = 1,
                    WriteOnly = 1,
                    ReadOnly = 1,
                    PrivateGetter = 1
                });
        });

        Validate(modelBuilder);

        var data = modelBuilder.Model.GetEntityTypes().Single().GetSeedData();
        Assert.Equal(-1, data.First().Values.Single());
        Assert.Equal(-2, data.Last().Values.Single());
    }

    [Fact]
    public virtual void Detects_derived_seeds()
    {
        var modelBuilder = CreateConventionModelBuilder();

        Assert.Equal(
            CoreStrings.SeedDatumDerivedType(nameof(A), nameof(D)),
            Assert.Throws<InvalidOperationException>(() => modelBuilder.Entity<A>().HasData(
                new D { Id = 2, P0 = 3 })).Message);
    }

    [Fact]
    public virtual void Detects_derived_seeds_for_owned_types()
    {
        var modelBuilder = CreateConventionModelBuilder();

        Assert.Equal(
            CoreStrings.SeedDatumDerivedType(nameof(A), nameof(D)),
            Assert.Throws<InvalidOperationException>(() => modelBuilder.Entity<B>()
                .OwnsOne(
                    b => b.A, a => a.HasData(
                        new D { Id = 2, P0 = 3 }))
                .OwnsOne(b => b.AnotherA)).Message);
    }

    [Fact]
    public virtual void Detects_missing_required_values_in_seeds()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<A>(e =>
        {
            e.Property(a => a.P0).IsRequired();
            e.HasData(
                new A { Id = 1 });
        });

        VerifyError(
            CoreStrings.SeedDatumMissingValue(nameof(A), nameof(A.P0)),
            modelBuilder);
    }

    [Fact]
    public virtual void Passes_on_missing_required_store_generated_values_in_seeds()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<A>(e =>
        {
            e.Property(a => a.P0).IsRequired().ValueGeneratedOnAddOrUpdate();
            e.HasData(
                new A { Id = 1 });
        });

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Detects_missing_key_values_in_seeds()
    {
        var entity = new NonSignedIntegerKeyEntity();
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<NonSignedIntegerKeyEntity>(e => e.HasData(entity));

        Assert.Equal(
            ValueGenerated.OnAdd,
            modelBuilder.Model.FindEntityType(typeof(NonSignedIntegerKeyEntity))!.FindProperty(nameof(NonSignedIntegerKeyEntity.Id))!
                .ValueGenerated);
        VerifyError(
            CoreStrings.SeedDatumDefaultValue(nameof(NonSignedIntegerKeyEntity), nameof(NonSignedIntegerKeyEntity.Id), entity.Id),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_missing_signed_integer_key_values_in_seeds()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<A>(e => e.HasData(new A()));

        VerifyError(
            CoreStrings.SeedDatumSignedNumericValue(nameof(A), nameof(A.Id)),
            modelBuilder);
    }

    [Theory, InlineData(true), InlineData(false)]
    public virtual void Detects_duplicate_seeds(bool sensitiveDataLoggingEnabled)
    {
        var modelBuilder = CreateConventionModelBuilder(sensitiveDataLoggingEnabled: sensitiveDataLoggingEnabled);
        modelBuilder.Entity<A>().HasData(
            new A { Id = 1 });
        modelBuilder.Entity<D>().HasData(
            new D { Id = 1 });

        VerifyError(
            sensitiveDataLoggingEnabled
                ? CoreStrings.SeedDatumDuplicateSensitive(nameof(D), $"{nameof(A.Id)}:1")
                : CoreStrings.SeedDatumDuplicate(nameof(D), $"{{'{nameof(A.Id)}'}}"),
            modelBuilder,
            sensitiveDataLoggingEnabled);
    }

    [Theory, InlineData(true), InlineData(false)]
    public virtual void Detects_incompatible_values(bool sensitiveDataLoggingEnabled)
    {
        var modelBuilder = CreateConventionModelBuilder(sensitiveDataLoggingEnabled: sensitiveDataLoggingEnabled);
        modelBuilder.Entity<A>(e =>
        {
            e.HasData(
                new { Id = 1, P0 = "invalid" });
        });

        VerifyError(
            sensitiveDataLoggingEnabled
                ? CoreStrings.SeedDatumIncompatibleValueSensitive(nameof(A), "invalid", nameof(A.P0), "int?")
                : CoreStrings.SeedDatumIncompatibleValue(nameof(A), nameof(A.P0), "int?"),
            modelBuilder,
            sensitiveDataLoggingEnabled);
    }

    [Theory, InlineData(true), InlineData(false)]
    public virtual void Detects_reference_navigations_in_seeds(bool sensitiveDataLoggingEnabled)
    {
        var modelBuilder = CreateConventionModelBuilder(sensitiveDataLoggingEnabled: sensitiveDataLoggingEnabled);
        modelBuilder.Entity<SampleEntity>(e =>
        {
            e.HasData(
                new SampleEntity { Id = 1, ReferencedEntity = new ReferencedEntity { Id = 2 } });
        });

        VerifyError(
            sensitiveDataLoggingEnabled
                ? CoreStrings.SeedDatumNavigationSensitive(
                    nameof(SampleEntity),
                    $"{nameof(SampleEntity.Id)}:1",
                    nameof(SampleEntity.ReferencedEntity),
                    nameof(ReferencedEntity),
                    $"{{'{nameof(ReferencedEntity.SampleEntityId)}'}}")
                : CoreStrings.SeedDatumNavigation(
                    nameof(SampleEntity),
                    nameof(SampleEntity.ReferencedEntity),
                    nameof(ReferencedEntity),
                    $"{{'{nameof(ReferencedEntity.SampleEntityId)}'}}"),
            modelBuilder,
            sensitiveDataLoggingEnabled);
    }

    [Theory, InlineData(true), InlineData(false)]
    public virtual void Detects_reference_navigations_in_seeds2(bool sensitiveDataLoggingEnabled)
    {
        var modelBuilder = CreateConventionModelBuilder(sensitiveDataLoggingEnabled: sensitiveDataLoggingEnabled);
        modelBuilder.Entity<Order>(e =>
        {
            e.HasMany(o => o.Products)
                .WithMany(p => p.Orders);
            e.HasData(
                new Order { Id = 1, Products = new List<Product> { new() } });
        });

        VerifyError(
            sensitiveDataLoggingEnabled
                ? CoreStrings.SeedDatumNavigationSensitive(
                    nameof(Order),
                    $"{nameof(Order.Id)}:1",
                    nameof(Order.Products),
                    "OrderProduct (Dictionary<string, object>)",
                    "{'OrdersId'}")
                : CoreStrings.SeedDatumNavigation(
                    nameof(Order),
                    nameof(Order.Products),
                    "OrderProduct (Dictionary<string, object>)",
                    "{'OrdersId'}"),
            modelBuilder,
            sensitiveDataLoggingEnabled);
    }

    [Theory, InlineData(true), InlineData(false)]
    public virtual void Detects_collection_navigations_in_seeds(bool sensitiveDataLoggingEnabled)
    {
        var modelBuilder = CreateConventionModelBuilder(sensitiveDataLoggingEnabled: sensitiveDataLoggingEnabled);
        modelBuilder.Entity<SampleEntity>(e =>
        {
            e.HasData(
                new SampleEntity
                {
                    Id = 1,
                    OtherSamples = new HashSet<SampleEntity>(
                        [new SampleEntity { Id = 2 }])
                });
        });

        VerifyError(
            sensitiveDataLoggingEnabled
                ? CoreStrings.SeedDatumNavigationSensitive(
                    nameof(SampleEntity),
                    $"{nameof(SampleEntity.Id)}:1",
                    nameof(SampleEntity.OtherSamples),
                    nameof(SampleEntity),
                    "{'SampleEntityId'}")
                : CoreStrings.SeedDatumNavigation(
                    nameof(SampleEntity),
                    nameof(SampleEntity.OtherSamples),
                    nameof(SampleEntity),
                    "{'SampleEntityId'}"),
            modelBuilder,
            sensitiveDataLoggingEnabled);
    }

    [Theory, InlineData(true), InlineData(false)]
    public virtual void Detects_complex_properties_in_seeds(bool sensitiveDataLoggingEnabled)
    {
        var modelBuilder = CreateConventionModelBuilder(sensitiveDataLoggingEnabled: sensitiveDataLoggingEnabled);
        modelBuilder.Entity<SampleEntity>(e =>
        {
            e.HasData(
                new SampleEntity { Id = 1, ReferencedEntity = new ReferencedEntity { Id = 2 } });
            e.ComplexProperty(s => s.ReferencedEntity).IsRequired();
        });

        VerifyError(
            sensitiveDataLoggingEnabled
                ? CoreStrings.SeedDatumComplexPropertySensitive(
                    nameof(SampleEntity),
                    $"{nameof(SampleEntity.Id)}:1",
                    nameof(SampleEntity.ReferencedEntity))
                : CoreStrings.SeedDatumComplexProperty(
                    nameof(SampleEntity),
                    nameof(SampleEntity.ReferencedEntity)),
            modelBuilder,
            sensitiveDataLoggingEnabled);
    }

    [Fact]
    public virtual void Throws_on_two_properties_sharing_a_field()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>().Property(c => c.PartitionId).HasField("_name");

        VerifyError(
            CoreStrings.ConflictingFieldProperty(
                nameof(Customer), nameof(Customer.PartitionId), "_name", nameof(Customer), nameof(Customer.Name)),
            modelBuilder);
    }

    [Fact]
    public virtual void Throws_on_property_using_a_field_mapped_as_another_property()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>().Property(c => c.PartitionId).HasField("OtherName");
        modelBuilder.Entity<Customer>().Property(c => c.OtherName);

        VerifyError(
            CoreStrings.ConflictingFieldProperty(
                nameof(Customer), nameof(Customer.PartitionId), nameof(Customer.OtherName), nameof(Customer), nameof(Customer.OtherName)),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_missing_discriminator_property()
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        var model = modelBuilder.Model;

        var entityA = model.AddEntityType(typeof(A));
        SetPrimaryKey(entityA);
        AddProperties(entityA);

        var entityC = model.AddEntityType(typeof(C));
        entityC.BaseType = entityA;

        VerifyError(CoreStrings.NoDiscriminatorProperty(entityA.DisplayName()), modelBuilder);
    }

    [Fact]
    public virtual void Detects_incompatible_discriminator_value()
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        var model = modelBuilder.Model;

        var entityA = model.AddEntityType(typeof(A));
        SetPrimaryKey(entityA);
        AddProperties(entityA);

        var entityC = model.AddEntityType(typeof(C));
        SetBaseType(entityC, entityA);

        entityA.SetDiscriminatorProperty(entityA.AddProperty("D", typeof(int)));
        entityA.SetDiscriminatorValue("1");

        entityC.SetDiscriminatorValue(1);

        VerifyError(CoreStrings.DiscriminatorValueIncompatible("1", nameof(A), "int"), modelBuilder);
    }

    [Fact]
    public virtual void Detects_missing_discriminator_value_on_base()
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        var model = modelBuilder.Model;

        var entityA = model.AddEntityType(typeof(A));
        SetPrimaryKey(entityA);
        AddProperties(entityA);

        var entityC = model.AddEntityType(typeof(C));
        SetBaseType(entityC, entityA);

        entityA.SetDiscriminatorProperty(entityA.AddProperty("D", typeof(int)));
        entityA.RemoveDiscriminatorValue();

        entityC.SetDiscriminatorValue(1);

        VerifyError(CoreStrings.NoDiscriminatorValue(entityA.DisplayName()), modelBuilder);
    }

    [Fact]
    public virtual void Detects_missing_discriminator_value_on_leaf()
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        var model = modelBuilder.Model;

        var entityAbstract = model.AddEntityType(typeof(Abstract));
        SetPrimaryKey(entityAbstract);
        AddProperties(entityAbstract);

        var entityGeneric = model.AddEntityType(typeof(Generic<string>));
        SetBaseType(entityGeneric, entityAbstract);

        entityAbstract.SetDiscriminatorProperty(entityAbstract.AddProperty("D", typeof(int)));
        entityAbstract.SetDiscriminatorValue(0);

        entityGeneric.RemoveDiscriminatorValue();

        VerifyError(CoreStrings.NoDiscriminatorValue(entityGeneric.DisplayName()), modelBuilder);
    }

    [Fact]
    public virtual void Detects_missing_non_hierarchy_discriminator_value()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<A>().HasDiscriminator<byte>("ClassType");

        VerifyError(CoreStrings.NoDiscriminatorValue(typeof(A).Name), modelBuilder);
    }

    [Fact]
    public virtual void Detects_missing_non_string_discriminator_values()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<C>();
        modelBuilder.Entity<A>().HasDiscriminator<byte>("ClassType")
            .HasValue<A>(0)
            .HasValue<D>(1);

        VerifyError(CoreStrings.NoDiscriminatorValue(typeof(C).Name), modelBuilder);
    }

    [Fact]
    public virtual void Does_not_detect_missing_discriminator_values_when_using_default_discriminator_name_with_non_string_type()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<C>();
        modelBuilder.Entity<A>().HasDiscriminator<byte>("Discriminator")
            .HasValue<A>(0)
            .HasValue<C>(1)
            .HasValue<D>(2);
        modelBuilder.Entity<D>();

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Detects_missing_complex_type_discriminator_values()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<B>().ComplexProperty(b => b.A)
            .HasDiscriminator<int?>("Type");

        VerifyError(CoreStrings.NoDiscriminatorValue("B.A#A"), modelBuilder);
    }

    [Fact]
    public virtual void Detects_incompatible_complex_type_discriminator_value()
    {
        var modelBuilder = CreateConventionModelBuilder();
        var complexPropertyBuilder = modelBuilder.Entity<B>().ComplexProperty(b => b.A);
        complexPropertyBuilder.HasDiscriminator<int?>("P0");

        complexPropertyBuilder.Metadata.ComplexType.SetDiscriminatorValue("1");

        VerifyError(CoreStrings.DiscriminatorValueIncompatible("1", "B.A#A", "int?"), modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_discriminator_values()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<A>().HasDiscriminator<byte>("ClassType")
            .HasValue<A>(1)
            .HasValue<C>(1)
            .HasValue<D>(2);

        VerifyError(CoreStrings.DuplicateDiscriminatorValue(typeof(C).Name, 1, typeof(A).Name), modelBuilder);
    }

    [Fact]
    public virtual void Required_navigation_with_query_filter_on_one_side_issues_a_warning()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>().HasMany(x => x.Orders).WithOne(x => x.Customer).IsRequired();
        modelBuilder.Entity<Customer>().HasQueryFilter(x => x.Id > 5);
        modelBuilder.Ignore<OrderDetails>();

        var message = CoreResources.LogPossibleIncorrectRequiredNavigationWithQueryFilterInteraction(
            CreateValidationLogger()).GenerateMessage(nameof(Customer), nameof(Order));

        VerifyWarning(message, modelBuilder);
    }

    [Fact]
    public virtual void Optional_navigation_with_query_filter_on_one_side_doesnt_issue_a_warning()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>().HasMany(x => x.Orders).WithOne(x => x.Customer).IsRequired(false);
        modelBuilder.Entity<Customer>().HasQueryFilter(x => x.Id > 5);

        var message = CoreResources.LogPossibleIncorrectRequiredNavigationWithQueryFilterInteraction(
            CreateValidationLogger()).GenerateMessage(nameof(Customer), nameof(Order));

        VerifyLogDoesNotContain(message, modelBuilder);
    }

    [Fact]
    public virtual void Required_navigation_with_query_filter_on_both_sides_doesnt_issue_a_warning()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Customer>().HasMany(x => x.Orders).WithOne(x => x.Customer).IsRequired();
        modelBuilder.Entity<Customer>().HasQueryFilter(x => x.Id > 5);
        modelBuilder.Entity<Order>().HasQueryFilter(x => x.Customer!.Id > 5);

        var message = CoreResources.LogPossibleIncorrectRequiredNavigationWithQueryFilterInteraction(
            CreateValidationLogger()).GenerateMessage(nameof(Customer), nameof(Order));

        VerifyLogDoesNotContain(message, modelBuilder);
    }

    [Fact]
    public virtual void Required_navigation_on_derived_type_with_query_filter_on_both_sides_doesnt_issue_a_warning()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Blog>().HasMany(x => x.PicturePosts).WithOne(x => x.Blog).IsRequired();
        modelBuilder.Entity<Blog>(e => e.HasQueryFilter(b => b.IsDeleted == false));
        modelBuilder.Entity<Post>(e => e.HasQueryFilter(p => p.IsDeleted == false));

        var message = CoreResources.LogPossibleIncorrectRequiredNavigationWithQueryFilterInteraction(
            CreateValidationLogger()).GenerateMessage(nameof(Blog), nameof(PicturePost));

        VerifyLogDoesNotContain(message, modelBuilder);
    }

    [Fact]
    public virtual void Required_navigation_targeting_derived_type_with_no_query_filter_issues_a_warning()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Post>(e => e.HasQueryFilter(p => p.IsDeleted == false).Ignore(e => e.Blog));
        modelBuilder.Entity<PicturePost>().HasMany(e => e.Pictures).WithOne(e => e.PicturePost).IsRequired();

        var message = CoreResources.LogPossibleIncorrectRequiredNavigationWithQueryFilterInteraction(
            CreateValidationLogger()).GenerateMessage(nameof(PicturePost), nameof(Picture));

        VerifyWarning(message, modelBuilder);
    }

    [Fact]
    public virtual void Required_navigation_on_owned_type_with_query_filter_on_owner_doesnt_issue_a_warning()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Blog>(e =>
        {
            e.Ignore(i => i.PicturePosts);
            e.HasQueryFilter(b => b.IsDeleted == false);
            e.OwnsMany(i => i.BlogOwnedEntities);
        });

        var message = CoreResources.LogPossibleIncorrectRequiredNavigationWithQueryFilterInteraction(
            CreateValidationLogger()).GenerateMessage(nameof(Blog), nameof(BlogOwnedEntity));

        VerifyLogDoesNotContain(message, modelBuilder);
    }

    [Fact]
    public virtual void Shared_type_inheritance_throws()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.SharedTypeEntity<A>("Shared1");
        modelBuilder.SharedTypeEntity<C>("Shared2").HasBaseType("Shared1");

        VerifyError(CoreStrings.SharedTypeDerivedType("Shared2 (C)"), modelBuilder);
    }

    [Fact]
    public virtual void Seeding_keyless_entity_throws()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<KeylessSeed>(e =>
        {
            e.HasNoKey();
            e.HasData(
                new KeylessSeed { Species = "Apple" });
        });

        VerifyError(CoreStrings.SeedKeylessEntity(nameof(KeylessSeed)), modelBuilder);
    }

    // INotify interfaces not really implemented; just marking the classes to test metadata construction
    protected class FullNotificationEntity : INotifyPropertyChanging, INotifyPropertyChanged
    {
        public int Id { get; set; }

#pragma warning disable 67
        public event PropertyChangingEventHandler? PropertyChanging;
        public event PropertyChangedEventHandler? PropertyChanged;
#pragma warning restore 67
    }

    // INotify interfaces not really implemented; just marking the classes to test metadata construction
    protected class ChangedOnlyEntity : INotifyPropertyChanged
    {
        public int Id { get; set; }

#pragma warning disable 67
        public event PropertyChangedEventHandler? PropertyChanged;
#pragma warning restore 67
    }

    protected class NonNotifyingEntity
    {
        public int Id { get; set; }
    }

    protected class NonSignedIntegerKeyEntity
    {
        public uint Id { get; set; }
    }

    [Fact]
    public virtual void Detects_key_property_not_auto_loaded()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<AutoLoadEntity>(eb =>
        {
            eb.Property(e => e.Id);
            eb.Property(e => e.Name);
        });

        var model = modelBuilder.Model;
        var property = model.FindEntityType(typeof(AutoLoadEntity))!.FindProperty(nameof(AutoLoadEntity.Id))!;
        property.IsAutoLoaded = false;

        VerifyError(
            CoreStrings.AutoLoadedKeyProperty(nameof(AutoLoadEntity.Id), nameof(AutoLoadEntity)),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_alternate_key_property_not_auto_loaded()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<AutoLoadEntity>(eb =>
        {
            eb.Property(e => e.Id);
            eb.Property(e => e.Name);
            eb.HasAlternateKey(e => e.Name);
        });

        var model = modelBuilder.Model;
        var property = model.FindEntityType(typeof(AutoLoadEntity))!.FindProperty(nameof(AutoLoadEntity.Name))!;
        property.IsAutoLoaded = false;

        VerifyError(
            CoreStrings.AutoLoadedKeyProperty(nameof(AutoLoadEntity.Name), nameof(AutoLoadEntity)),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_foreign_key_property_not_auto_loaded()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<AutoLoadPrincipal>(eb =>
        {
            eb.HasKey(e => e.Id);
            eb.Property(e => e.Name);
        });
        modelBuilder.Entity<AutoLoadDependent>(eb =>
        {
            eb.HasKey(e => e.Id);
            eb.Property(e => e.PrincipalId);
            eb.HasOne<AutoLoadPrincipal>().WithMany().HasForeignKey(e => e.PrincipalId);
        });

        var model = modelBuilder.Model;
        var property = model.FindEntityType(typeof(AutoLoadDependent))!.FindProperty(nameof(AutoLoadDependent.PrincipalId))!;
        property.IsAutoLoaded = false;

        VerifyError(
            CoreStrings.AutoLoadedForeignKeyProperty(nameof(AutoLoadDependent.PrincipalId), nameof(AutoLoadDependent)),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_concurrency_token_not_auto_loaded()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<AutoLoadEntity>(eb =>
        {
            eb.Property(e => e.Id);
            eb.Property(e => e.Name).IsConcurrencyToken();
        });

        var model = modelBuilder.Model;
        var property = model.FindEntityType(typeof(AutoLoadEntity))!.FindProperty(nameof(AutoLoadEntity.Name))!;
        property.IsAutoLoaded = false;

        VerifyError(
            CoreStrings.AutoLoadedConcurrencyTokenProperty(nameof(AutoLoadEntity.Name), nameof(AutoLoadEntity)),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_discriminator_not_auto_loaded()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<AutoLoadEntity>(eb =>
        {
            eb.Property(e => e.Id);
            eb.Property(e => e.Name);
            eb.HasDiscriminator(e => e.Name);
        });

        var model = modelBuilder.Model;
        var property = model.FindEntityType(typeof(AutoLoadEntity))!.FindProperty(nameof(AutoLoadEntity.Name))!;
        property.IsAutoLoaded = false;

        VerifyError(
            CoreStrings.AutoLoadedDiscriminatorProperty(nameof(AutoLoadEntity.Name), nameof(AutoLoadEntity)),
            modelBuilder);
    }

    [Fact]
    public virtual void Allows_non_key_property_not_auto_loaded()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<AutoLoadEntity>(eb =>
        {
            eb.Property(e => e.Id);
            eb.Property(e => e.Name);
        });

        var model = modelBuilder.Model;
        var property = model.FindEntityType(typeof(AutoLoadEntity))!.FindProperty(nameof(AutoLoadEntity.Name))!;
        property.IsAutoLoaded = false;

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Detects_constructor_bound_property_not_auto_loaded()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<AutoLoadEntityWithConstructor>(eb =>
        {
            eb.Property(e => e.Id);
            eb.Property(e => e.Name);
        });

        var model = modelBuilder.Model;
        var property =
            model.FindEntityType(typeof(AutoLoadEntityWithConstructor))!.FindProperty(nameof(AutoLoadEntityWithConstructor.Name))!;
        property.IsAutoLoaded = false;

        VerifyError(
            CoreStrings.AutoLoadedConstructorProperty(nameof(AutoLoadEntityWithConstructor.Name), nameof(AutoLoadEntityWithConstructor)),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_derived_constructor_bound_property_not_auto_loaded()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<AutoLoadBaseEntity>(eb =>
        {
            eb.Property(e => e.Id);
            eb.Property(e => e.Name);
        });
        modelBuilder.Entity<AutoLoadDerivedEntityWithConstructor>();

        var model = modelBuilder.Model;
        var property = model.FindEntityType(typeof(AutoLoadBaseEntity))!.FindProperty(nameof(AutoLoadBaseEntity.Name))!;
        property.IsAutoLoaded = false;

        VerifyError(
            CoreStrings.AutoLoadedConstructorProperty(nameof(AutoLoadBaseEntity.Name), nameof(AutoLoadDerivedEntityWithConstructor)),
            modelBuilder);
    }

    protected class AutoLoadEntity
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
    }

    protected class AutoLoadEntityWithConstructor
    {
        public AutoLoadEntityWithConstructor(string name)
            => Name = name;

        public int Id { get; set; }
        public string Name { get; set; }
    }

    protected class AutoLoadPrincipal
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
    }

    protected class AutoLoadDependent
    {
        public int Id { get; set; }
        public int PrincipalId { get; set; }
    }

    protected class AutoLoadBaseEntity
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
    }

    protected class AutoLoadDerivedEntityWithConstructor : AutoLoadBaseEntity
    {
        public AutoLoadDerivedEntityWithConstructor(string name)
            => Name = name;
    }
}
