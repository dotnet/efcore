// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Diagnostics.CodeAnalysis;
using Microsoft.Data.SqlTypes;
using Microsoft.EntityFrameworkCore.Diagnostics.Internal;
using Microsoft.EntityFrameworkCore.SqlServer.Diagnostics.Internal;
using Microsoft.EntityFrameworkCore.SqlServer.Internal;
using Microsoft.EntityFrameworkCore.SqlServer.Metadata.Internal;
using Microsoft.SqlServer.Types;

// ReSharper disable InconsistentNaming
namespace Microsoft.EntityFrameworkCore.Infrastructure;

public class SqlServerModelValidatorTest : RelationalModelValidatorTest
{
    [Fact] // Issue #39600
    public void Scalar_collection_warning_identifies_the_configuration_before_contains_translation_fails()
    {
        var options = new DbContextOptionsBuilder()
            .UseSqlServer()
            .UseLoggerFactory(LoggerFactory)
            .Options;
        var id = Guid.NewGuid();

        using (var context = new ScalarCollectionQueryContext(options))
        {
            Assert.Throws<InvalidOperationException>(
                () => context.Set<CollectionQueryRoom>().Where(r => r.Required.Contains(id)).ToQueryString());
            var warning = Assert.Single(LoggerFactory.Log, e => e.Id == CoreEventId.AccidentalScalarCollection);
            Assert.Contains("PrimitiveCollection()", warning.Message);
        }

        LoggerFactory.Clear();
        using var collectionContext = new PrimitiveCollectionQueryContext(options);
        var sql = collectionContext.Set<CollectionQueryRoom>().Where(r => r.Required.Contains(id)).ToQueryString();
        Assert.Contains("OPENJSON", sql);
        Assert.DoesNotContain(LoggerFactory.Log, e => e.Id == CoreEventId.AccidentalScalarCollection);
    }

    private class CollectionQueryRoom
    {
        public int Id { get; set; }
        public Guid[] Required { get; set; } = [];
    }

    private class ScalarCollectionQueryContext(DbContextOptions options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<CollectionQueryRoom>().Property(r => r.Required).IsRequired();
    }

    private class PrimitiveCollectionQueryContext(DbContextOptions options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<CollectionQueryRoom>().PrimitiveCollection(r => r.Required).IsRequired();
    }

    [Fact] // Issue #34324
    public virtual void Throws_for_nested_primitive_collections()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<WithNestedCollection>(eb =>
        {
            eb.Property(e => e.Id);
            eb.PrimitiveCollection(e => e.SomeStrings);
        });

        VerifyError(
            RelationalStrings.NestedCollectionsNotSupported(
                "string[][]", nameof(WithNestedCollection), nameof(WithNestedCollection.SomeStrings)), modelBuilder,
            sensitiveDataLoggingEnabled: false);
    }

    protected class WithNestedCollection
    {
        public int Id { get; set; }
        public string[][] SomeStrings { get; set; } = null!;
    }

    [Fact]
    public virtual void Passes_on_TPT_with_nested_owned_types()
    {
        var modelBuilder = base.CreateConventionModelBuilder();

        modelBuilder.Entity<BaseEntity>().UseTptMappingStrategy();
        modelBuilder.Entity<ChildA>();
        modelBuilder.Entity<ChildB>();
        modelBuilder.Entity<ChildC>();
        modelBuilder.Entity<ChildD>();

        Validate(modelBuilder);
    }

    public override void Detects_duplicate_columns_in_derived_types_with_different_types()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();

        modelBuilder.Entity<Cat>().Property(c => c.Type).HasColumnName("Type").IsRequired();
        modelBuilder.Entity<Dog>().Property(d => d.Type).HasColumnName("Type");

        VerifyError(
            RelationalStrings.DuplicateColumnNameDataTypeMismatch(
                nameof(Cat), nameof(Cat.Type), nameof(Dog), nameof(Dog.Type), nameof(Cat.Type), nameof(Animal), "nvarchar(max)",
                "int"), modelBuilder);
    }

    public override void Passes_for_ForeignKey_on_inherited_generated_composite_key_property()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Abstract>().Property<int>("SomeId").ValueGeneratedOnAdd();
        modelBuilder.Entity<Abstract>().Property<int>("SomeOtherId").ValueGeneratedOnAdd()
            .Metadata.SetValueGenerationStrategy(SqlServerValueGenerationStrategy.None);
        modelBuilder.Entity<Abstract>().HasAlternateKey("SomeId", "SomeOtherId");
        modelBuilder.Entity<Generic<int>>().HasOne<Abstract>().WithOne().HasForeignKey<Generic<int>>("SomeId");
        modelBuilder.Entity<Generic<string>>().Metadata.SetDiscriminatorValue("GenericString");

        Validate(modelBuilder);
    }

    public override void Detects_store_generated_PK_in_TPC()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<Animal>(b =>
        {
            b.UseTpcMappingStrategy();
            b.Property(e => e.Id).ValueGeneratedOnAdd();
        });

        modelBuilder.Entity<Cat>();

        Validate(modelBuilder);

        var keyProperty = modelBuilder.Model.FindEntityType(typeof(Animal))!.FindProperty(nameof(Animal.Id))!;
        Assert.Equal(ValueGenerated.OnAdd, keyProperty.ValueGenerated);
        Assert.Equal(SqlServerValueGenerationStrategy.Sequence, keyProperty.GetValueGenerationStrategy());
    }

    [Theory]
    [InlineData(ConstraintDeferrability.InitiallyImmediate)]
    [InlineData(ConstraintDeferrability.InitiallyDeferred)]
    public virtual void Throws_for_deferrable_foreign_key(ConstraintDeferrability deferrability)
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>().HasOne<Person>().WithMany().HasForeignKey(c => c.Name).HasPrincipalKey(p => p.Name)
            .HasDeferrability(deferrability);

        VerifyError(
            SqlServerStrings.DeferrableForeignKeysNotSupported("{'" + nameof(Cat.Name) + "'}", nameof(Cat)),
            modelBuilder);
    }

    [Fact]
    public virtual void Passes_for_foreign_key_not_deferrable()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>().HasOne<Person>().WithMany().HasForeignKey(c => c.Name).HasPrincipalKey(p => p.Name)
            .HasDeferrability(ConstraintDeferrability.NotDeferrable);
        modelBuilder.Entity<Dog>().HasOne<Person>().WithMany().HasForeignKey(d => d.Name).HasPrincipalKey(p => p.Name);

        Validate(modelBuilder);
    }

    public override void Detects_duplicate_foreignKey_names_within_hierarchy_with_different_deferrability()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>().HasOne<Person>().WithMany().HasForeignKey(c => c.Name).HasPrincipalKey(p => p.Name)
            .HasConstraintName("FK_Animal_Person_Name").HasDeferrability(ConstraintDeferrability.InitiallyDeferred);
        modelBuilder.Entity<Dog>().HasOne<Person>().WithMany().HasForeignKey(d => d.Name).HasPrincipalKey(p => p.Name)
            .HasConstraintName("FK_Animal_Person_Name");

        VerifyError(
            SqlServerStrings.DeferrableForeignKeysNotSupported("{'" + nameof(Cat.Name) + "'}", nameof(Cat)),
            modelBuilder);
    }

    [Fact]
    public virtual void Throws_for_identity_on_bad_type()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<Animal>(b => b.Property(e => e.Name).UseIdentityColumn());

        VerifyError(
            SqlServerStrings.IdentityBadType(nameof(LivingBeing.Name), nameof(Animal), "string"),
            modelBuilder);
    }

    [Fact]
    public virtual void Throws_for_sequence_on_bad_type()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<Animal>(b => b.Property(e => e.Name).UseSequence());

        VerifyError(
            SqlServerStrings.SequenceBadType(nameof(LivingBeing.Name), nameof(Animal), "string"),
            modelBuilder);
    }

    [Fact]
    public virtual void Throws_for_sequence_HiLo_on_bad_type()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<Animal>(b => b.Property(e => e.Name).UseHiLo());

        VerifyError(
            SqlServerStrings.SequenceBadType(nameof(LivingBeing.Name), nameof(Animal), "string"),
            modelBuilder);
    }

    [Fact]
    public virtual void Passes_for_duplicate_column_names_within_hierarchy_with_identity()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>().Property(a => a.Id).ValueGeneratedNever();
        modelBuilder.Entity<Cat>(cb => cb.Property(c => c.Identity).UseIdentityColumn(2, 3).HasColumnName(nameof(Cat.Identity)));
        modelBuilder.Entity<Dog>(db => db.Property(d => d.Identity).UseIdentityColumn(2, 3).HasColumnName(nameof(Dog.Identity)));

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_column_names_within_hierarchy_with_different_identity_seed()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>(cb => cb.Property(c => c.Identity).UseIdentityColumn().HasColumnName(nameof(Cat.Identity)));
        modelBuilder.Entity<Dog>(db => db.Property(d => d.Identity).UseIdentityColumn(2).HasColumnName(nameof(Dog.Identity)));

        VerifyError(
            SqlServerStrings.DuplicateColumnIdentitySeedMismatch(
                nameof(Cat), nameof(Cat.Identity), nameof(Dog), nameof(Dog.Identity), nameof(Cat.Identity), nameof(Animal)),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_column_names_within_hierarchy_with_different_identity_increment()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>(cb => cb.Property(c => c.Identity).UseIdentityColumn().HasColumnName(nameof(Cat.Identity)));
        modelBuilder.Entity<Dog>(db => db.Property(d => d.Identity).UseIdentityColumn(increment: 2).HasColumnName(nameof(Dog.Identity)));

        VerifyError(
            SqlServerStrings.DuplicateColumnIdentityIncrementMismatch(
                nameof(Cat), nameof(Cat.Identity), nameof(Dog), nameof(Dog.Identity), nameof(Cat.Identity), nameof(Animal)),
            modelBuilder);
    }

    [Fact]
    public virtual void Passes_for_identity_seed_and_increment_on_owner()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>().Property(a => a.Id).UseIdentityColumn(2, 3);
        modelBuilder.Entity<Cat>().OwnsOne(a => a.FavoritePerson);
        modelBuilder.Entity<Dog>().Ignore(d => d.FavoritePerson);

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Passes_for_duplicate_column_names_with_HiLoSequence()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Cat>(cb =>
        {
            cb.ToTable("Animal");
            cb.Property(c => c.Id).UseHiLo();
        });
        modelBuilder.Entity<Dog>(db =>
        {
            db.ToTable("Animal");
            db.Property(d => d.Id).UseHiLo();
            db.HasOne<Cat>().WithOne().HasForeignKey<Dog>(d => d.Id);
        });

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_column_names_with_different_HiLoSequence_name()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Cat>(cb =>
        {
            cb.ToTable("Animal");
            cb.Property(c => c.Id).UseHiLo("foo");
        });
        modelBuilder.Entity<Dog>(db =>
        {
            db.ToTable("Animal");
            db.Property(d => d.Id).UseHiLo();
            db.HasOne<Cat>().WithOne().HasForeignKey<Dog>(d => d.Id);
        });

        VerifyError(
            SqlServerStrings.DuplicateColumnSequenceMismatch(
                nameof(Cat), nameof(Cat.Id), nameof(Dog), nameof(Dog.Id), nameof(Cat.Id), nameof(Animal)),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_column_name_with_different_HiLoSequence_schema()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Cat>(cb =>
        {
            cb.ToTable("Animal");
            cb.Property(c => c.Id).UseHiLo("foo", "dbo");
        });
        modelBuilder.Entity<Dog>(db =>
        {
            db.ToTable("Animal");
            db.Property(d => d.Id).UseHiLo("foo", "dba");
            db.HasOne<Cat>().WithOne().HasForeignKey<Dog>(d => d.Id);
        });

        VerifyError(
            SqlServerStrings.DuplicateColumnSequenceMismatch(
                nameof(Cat), nameof(Cat.Id), nameof(Dog), nameof(Dog.Id), nameof(Cat.Id), nameof(Animal)),
            modelBuilder);
    }

    [Fact]
    public virtual void Passes_for_duplicate_column_names_with_KeySequence()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>(cb =>
        {
            cb.ToTable("Animal");
            cb.Property(c => c.Id).UseSequence();
        });
        modelBuilder.Entity<Dog>(db =>
        {
            db.ToTable("Animal");
            db.Property(d => d.Id).UseSequence();
            db.HasOne<Cat>().WithOne().HasForeignKey<Dog>(d => d.Id);
        });

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_column_names_with_different_KeySequence_name()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Cat>(cb =>
        {
            cb.ToTable("Animal");
            cb.Property(c => c.Id).HasColumnName("Id").UseSequence("foo");
        });
        modelBuilder.Entity<Dog>(db =>
        {
            db.ToTable("Animal");
            db.Property(d => d.Id).HasColumnName("Id").UseSequence("bar");
            db.HasOne<Cat>().WithOne().HasForeignKey<Dog>(d => d.Id);
        });

        VerifyError(
            RelationalStrings.DuplicateColumnNameDefaultSqlMismatch(
                nameof(Cat), nameof(Cat.Id), nameof(Dog), nameof(Dog.Id), nameof(Cat.Id), nameof(Animal),
                "NEXT VALUE FOR [foo]",
                "NEXT VALUE FOR [bar]"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_column_name_with_different_KeySequence_schema()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Cat>(cb =>
        {
            cb.ToTable("Animal");
            cb.Property(c => c.Id).UseSequence("foo", "dbo");
        });
        modelBuilder.Entity<Dog>(db =>
        {
            db.ToTable("Animal");
            db.Property(d => d.Id).UseSequence("foo", "dba");
            db.HasOne<Cat>().WithOne().HasForeignKey<Dog>(d => d.Id);
        });

        VerifyError(
            RelationalStrings.DuplicateColumnNameDefaultSqlMismatch(
                nameof(Cat), nameof(Cat.Id), nameof(Dog), nameof(Dog.Id), nameof(Cat.Id), nameof(Animal),
                "NEXT VALUE FOR [dbo].[foo]",
                "NEXT VALUE FOR [dba].[foo]"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_column_names_within_hierarchy_with_different_value_generation_strategy()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>(cb =>
        {
            cb.Property(c => c.Id).ValueGeneratedNever();
            cb.Property(c => c.Identity).UseIdentityColumn().HasColumnName(nameof(Cat.Identity));
        });
        modelBuilder.Entity<Dog>(db => db.Property(d => d.Identity).UseHiLo().HasColumnName(nameof(Dog.Identity)));

        VerifyError(
            SqlServerStrings.DuplicateColumnNameValueGenerationStrategyMismatch(
                nameof(Cat), nameof(Cat.Identity), nameof(Dog), nameof(Dog.Identity), nameof(Cat.Identity), nameof(Animal)),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_column_names_within_hierarchy_with_different_sparseness()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>(cb =>
        {
            cb.ToTable("Animal");
            cb.Property(c => c.Breed).HasColumnName(nameof(Cat.Breed)).IsSparse();
        });
        modelBuilder.Entity<Dog>(db =>
        {
            db.ToTable("Animal");
            db.Property(d => d.Breed).HasColumnName(nameof(Dog.Breed));
        });

        VerifyError(
            SqlServerStrings.DuplicateColumnSparsenessMismatch(
                nameof(Cat), nameof(Cat.Breed), nameof(Dog), nameof(Dog.Breed), nameof(Cat.Breed), nameof(Animal)),
            modelBuilder);
    }

    [Fact]
    public virtual void Passes_for_incompatible_foreignKeys_within_hierarchy_when_one_name_configured_explicitly_for_sqlServer()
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
    }

    [Fact]
    public virtual void Passes_for_compatible_duplicate_convention_indexes_for_foreign_keys()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>().HasOne<Person>().WithMany().HasForeignKey(c => c.Name).HasPrincipalKey(p => p.Name)
            .HasConstraintName("FK_Animal_Person_Name");
        modelBuilder.Entity<Dog>().HasOne<Person>().WithMany().HasForeignKey(d => d.Name).HasPrincipalKey(p => p.Name)
            .HasConstraintName("FK_Animal_Person_Name");

        var model = Validate(modelBuilder);

        Assert.Equal("IX_Animal_Name", model.FindEntityType(typeof(Cat))!.GetDeclaredIndexes().Single().GetDatabaseName());
        Assert.Equal("IX_Animal_Name", model.FindEntityType(typeof(Dog))!.GetDeclaredIndexes().Single().GetDatabaseName());
    }

    [Fact]
    public virtual void Detects_duplicate_index_names_within_hierarchy_differently_clustered()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>().HasIndex(c => c.Name).HasDatabaseName("IX_Animal_Name");
        modelBuilder.Entity<Dog>().HasIndex(d => d.Name).IsClustered().HasDatabaseName("IX_Animal_Name");

        VerifyError(
            SqlServerStrings.DuplicateIndexClusteredMismatch(
                "{'" + nameof(Dog.Name) + "'}", nameof(Dog),
                "{'" + nameof(Cat.Name) + "'}", nameof(Cat),
                nameof(Animal), "IX_Animal_Name"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_index_names_within_hierarchy_different_fill_factor()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>().HasIndex(c => c.Name).HasDatabaseName("IX_Animal_Name");
        modelBuilder.Entity<Dog>().HasIndex(d => d.Name).HasDatabaseName("IX_Animal_Name").HasFillFactor(30);

        VerifyError(
            SqlServerStrings.DuplicateIndexFillFactorMismatch(
                "{'" + nameof(Dog.Name) + "'}", nameof(Dog),
                "{'" + nameof(Cat.Name) + "'}", nameof(Cat),
                nameof(Animal), "IX_Animal_Name"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_index_names_within_hierarchy_differently_online()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>().HasIndex(c => c.Name).HasDatabaseName("IX_Animal_Name");
        modelBuilder.Entity<Dog>().HasIndex(d => d.Name).IsCreatedOnline().HasDatabaseName("IX_Animal_Name");

        VerifyError(
            SqlServerStrings.DuplicateIndexOnlineMismatch(
                "{'" + nameof(Dog.Name) + "'}", nameof(Dog),
                "{'" + nameof(Cat.Name) + "'}", nameof(Cat),
                nameof(Animal), "IX_Animal_Name"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_index_names_within_hierarchy_different_sort_in_tempdb()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>().HasIndex(c => c.Name).HasDatabaseName("IX_Animal_Name");
        modelBuilder.Entity<Dog>().HasIndex(d => d.Name).HasDatabaseName("IX_Animal_Name").SortInTempDb();

        VerifyError(
            SqlServerStrings.DuplicateIndexSortInTempDbMismatch(
                "{'" + nameof(Dog.Name) + "'}", nameof(Dog),
                "{'" + nameof(Cat.Name) + "'}", nameof(Cat),
                nameof(Animal), "IX_Animal_Name"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_index_names_within_hierarchy_different_data_compression()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>().HasIndex(c => c.Name).HasDatabaseName("IX_Animal_Name");
        modelBuilder.Entity<Dog>().HasIndex(d => d.Name).HasDatabaseName("IX_Animal_Name").UseDataCompression(DataCompressionType.Page);

        VerifyError(
            SqlServerStrings.DuplicateIndexDataCompressionMismatch(
                "{'" + nameof(Dog.Name) + "'}", nameof(Dog),
                "{'" + nameof(Cat.Name) + "'}", nameof(Cat),
                nameof(Animal), "IX_Animal_Name"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_duplicate_index_names_within_hierarchy_with_different_different_include()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Cat>().HasIndex(c => c.Name).HasDatabaseName("IX_Animal_Name");
        modelBuilder.Entity<Dog>().HasIndex(d => d.Name).HasDatabaseName("IX_Animal_Name").IncludeProperties(nameof(Dog.Identity));

        VerifyError(
            SqlServerStrings.DuplicateIndexIncludedMismatch(
                "{'" + nameof(Dog.Name) + "'}", nameof(Dog),
                "{'" + nameof(Cat.Name) + "'}", nameof(Cat),
                nameof(Animal), "IX_Animal_Name",
                "{'Dog_Identity'}", "{}"),
            modelBuilder);
    }

    [Fact]
    public void Detects_missing_include_properties()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Dog>().Property(c => c.Type);
        modelBuilder.Entity<Dog>().HasIndex(nameof(Dog.Name)).IncludeProperties(nameof(Dog.Type), "Tag");

        VerifyError(SqlServerStrings.IncludePropertyNotFound("Tag", "{'Name'}", nameof(Dog)), modelBuilder);
    }

    [Fact]
    public void Detects_duplicate_include_properties()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Dog>().Property(c => c.Type);
        modelBuilder.Entity<Dog>().HasIndex(nameof(Dog.Name)).IncludeProperties(nameof(Dog.Type), nameof(Dog.Type));

        VerifyError(SqlServerStrings.IncludePropertyDuplicated(nameof(Dog), nameof(Dog.Type), "{'Name'}"), modelBuilder);
    }

    [Fact]
    public void Detects_indexed_include_properties()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Dog>().Property(c => c.Type);
        modelBuilder.Entity<Dog>().HasIndex(nameof(Dog.Name)).IncludeProperties(nameof(Dog.Name));

        VerifyError(SqlServerStrings.IncludePropertyInIndex(nameof(Dog), nameof(Dog.Name), "{'Name'}"), modelBuilder);
    }

    [Fact]
    public void IncludeProperties_supports_dotted_paths_to_complex_type_properties()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<EntityWithIncludedComplex>(b =>
        {
            b.HasKey(e => e.Id);
            b.ComplexProperty(
                e => e.Address, cb =>
                {
                    cb.Property(a => a.City).IsRequired();
                    cb.Property(a => a.Street).IsRequired();
                });
            b.HasIndex(e => e.Id).IncludeProperties("Address.City");
        });

        var model = Validate(modelBuilder);
        var index = model.FindEntityType(typeof(EntityWithIncludedComplex))!.GetIndexes().Single();
        Assert.Equal(["Address.City"], index.GetIncludeProperties());
    }

    [Fact]
    public void IncludeProperties_lambda_supports_complex_property_chain()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<EntityWithIncludedComplex>(b =>
        {
            b.HasKey(e => e.Id);
            b.ComplexProperty(
                e => e.Address, cb =>
                {
                    cb.Property(a => a.City).IsRequired();
                    cb.Property(a => a.Street).IsRequired();
                });
            b.HasIndex(e => e.Id).IncludeProperties(e => e.Address.City);
        });

        var model = Validate(modelBuilder);
        var index = model.FindEntityType(typeof(EntityWithIncludedComplex))!.GetIndexes().Single();
        Assert.Equal(["Address.City"], index.GetIncludeProperties());
    }

    [Fact]
    public void IncludeProperties_dotted_path_not_found_throws()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<EntityWithIncludedComplex>(b =>
        {
            b.HasKey(e => e.Id);
            b.ComplexProperty(
                e => e.Address, cb =>
                {
                    cb.Property(a => a.City).IsRequired();
                    cb.Property(a => a.Street).IsRequired();
                });
            b.HasIndex(e => e.Id).IncludeProperties("Address.NotAProperty");
        });

        VerifyError(
            SqlServerStrings.IncludePropertyNotFound("Address.NotAProperty", "{'Id'}", nameof(EntityWithIncludedComplex)),
            modelBuilder);
    }

    [Fact]
    public void IncludeProperties_on_non_json_complex_property_throws()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<EntityWithIncludedComplex>(b =>
        {
            b.HasKey(e => e.Id);
            b.ComplexProperty(
                e => e.Address, cb =>
                {
                    cb.Property(a => a.City).IsRequired();
                    cb.Property(a => a.Street).IsRequired();
                });
            b.HasIndex(e => e.Id).IncludeProperties("Address");
        });

        VerifyError(
            SqlServerStrings.IncludePropertyNotFound("Address", "{'Id'}", nameof(EntityWithIncludedComplex)),
            modelBuilder);
    }

    [Fact]
    public void IncludeProperties_inside_json_complex_collection_throws()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<EntityWithIncludedComplexCollection>(b =>
        {
            b.HasKey(e => e.Id);
            b.ComplexCollection(
                e => e.Addresses, cb =>
                {
                    cb.ToJson();
                    cb.Property(a => a.City).IsRequired();
                    cb.Property(a => a.Street).IsRequired();
                });
            b.HasIndex(e => e.Id).IncludeProperties("Addresses.City");
        });

        VerifyError(
            SqlServerStrings.IncludePropertyInJsonMappedType(
                "Addresses.City", "{'Id'}", nameof(EntityWithIncludedComplexCollection)),
            modelBuilder);
    }

    [Fact]
    public void IncludeProperties_on_json_complex_collection_is_valid()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<EntityWithIncludedComplexCollection>(b =>
        {
            b.HasKey(e => e.Id);
            b.ComplexCollection(
                e => e.Addresses, cb =>
                {
                    cb.ToJson();
                    cb.Property(a => a.City).IsRequired();
                    cb.Property(a => a.Street).IsRequired();
                });
            b.HasIndex(e => e.Id).IncludeProperties("Addresses");
        });

        var model = Validate(modelBuilder);
        var index = model.FindEntityType(typeof(EntityWithIncludedComplexCollection))!.GetIndexes().Single();
        Assert.Equal(["Addresses"], index.GetIncludeProperties());
    }

    [Fact]
    public void IncludeProperties_inside_json_complex_property_throws()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<EntityWithIncludedComplexJson>(b =>
        {
            b.HasKey(e => e.Id);
            b.ComplexProperty(
                e => e.Address, cb =>
                {
                    cb.ToJson();
                    cb.Property(a => a.City).IsRequired();
                    cb.Property(a => a.Street).IsRequired();
                });
            b.HasIndex(e => e.Id).IncludeProperties("Address.City");
        });

        VerifyError(
            SqlServerStrings.IncludePropertyInJsonMappedType(
                "Address.City", "{'Id'}", nameof(EntityWithIncludedComplexJson)),
            modelBuilder);
    }

    [Fact]
    public void IncludeProperties_on_json_complex_property_is_valid()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<EntityWithIncludedComplexJson>(b =>
        {
            b.HasKey(e => e.Id);
            b.ComplexProperty(
                e => e.Address, cb =>
                {
                    cb.ToJson();
                    cb.Property(a => a.City).IsRequired();
                    cb.Property(a => a.Street).IsRequired();
                });
            b.HasIndex(e => e.Id).IncludeProperties("Address");
        });

        var model = Validate(modelBuilder);
        var index = model.FindEntityType(typeof(EntityWithIncludedComplexJson))!.GetIndexes().Single();
        Assert.Equal(["Address"], index.GetIncludeProperties());
    }

    protected class EntityWithIncludedComplexJson
    {
        public int Id { get; set; }
        public required EntityWithIncludedComplexAddress Address { get; set; }
    }

    protected class EntityWithIncludedComplex
    {
        public int Id { get; set; }
        public required EntityWithIncludedComplexAddress Address { get; set; }
    }

    protected class EntityWithIncludedComplexCollection
    {
        public int Id { get; set; }
        public required List<EntityWithIncludedComplexAddress> Addresses { get; set; }
    }

    protected class EntityWithIncludedComplexAddress
    {
        public required string City { get; set; }
        public required string Street { get; set; }
    }

    [Theory]
    [InlineData("IsUnique")]
    [InlineData("IsDescending")]
    [InlineData("Filter")]
    [InlineData("IsClustered")]
    [InlineData("IncludeProperties")]
    [InlineData("IsCreatedOnline")]
    [InlineData("SortInTempDb")]
    [InlineData("DataCompression")]
    public void Json_index_with_unsupported_option_throws(string option)
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<EntityWithIncludedComplexJson>(b =>
        {
            b.ComplexProperty(e => e.Address, cb => cb.ToJson());
            var indexBuilder = b.HasIndex("Address.City");

            switch (option)
            {
                case "IsUnique":
                    indexBuilder.IsUnique();
                    break;
                case "IsDescending":
                    indexBuilder.IsDescending();
                    break;
                case "Filter":
                    indexBuilder.HasFilter("[Id] > 0");
                    break;
                case "IsClustered":
                    indexBuilder.IsClustered();
                    break;
                case "IncludeProperties":
                    indexBuilder.IncludeProperties("Id");
                    break;
                case "IsCreatedOnline":
                    indexBuilder.IsCreatedOnline();
                    break;
                case "SortInTempDb":
                    indexBuilder.SortInTempDb();
                    break;
                case "DataCompression":
                    indexBuilder.Metadata.SetDataCompression(DataCompressionType.Page);
                    break;
                default:
                    throw new InvalidOperationException();
            }
        });

        VerifyError(
            SqlServerStrings.JsonIndexUnsupportedOption(
                "{'City'}", nameof(EntityWithIncludedComplexJson), option),
            modelBuilder);
    }

    [Theory]
    [InlineData("FillFactor")]
    [InlineData("NonClustered")]
    [InlineData("NoIncludeProperties")]
    [InlineData("CreatedOffline")]
    [InlineData("SortInTempDbDisabled")]
    public void Json_index_with_supported_option_passes(string option)
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<EntityWithIncludedComplexJson>(b =>
        {
            b.ComplexProperty(e => e.Address, cb => cb.ToJson());
            var indexBuilder = b.HasIndex("Address.City");

            _ = option switch
            {
                "FillFactor" => indexBuilder.HasFillFactor(80),
                "NonClustered" => indexBuilder.IsClustered(false),
                "NoIncludeProperties" => indexBuilder.IncludeProperties(),
                "CreatedOffline" => indexBuilder.IsCreatedOnline(false),
                "SortInTempDbDisabled" => indexBuilder.SortInTempDb(false),
                _ => throw new InvalidOperationException()
            };
        });

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Detects_incompatible_memory_optimized_shared_table()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<A>().HasOne<B>().WithOne().HasForeignKey<A>(a => a.Id).HasPrincipalKey<B>(b => b.Id).IsRequired();

        modelBuilder.Entity<A>().ToTable("Table", tb => tb.IsMemoryOptimized());

        modelBuilder.Entity<B>().ToTable("Table");

        VerifyError(
            SqlServerStrings.IncompatibleTableMemoryOptimizedMismatch("Table", nameof(A), nameof(B), nameof(A), nameof(B)),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_incompatible_sql_output_clause_shared_table()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<A>().HasOne<B>().WithOne().HasForeignKey<A>(a => a.Id).HasPrincipalKey<B>(b => b.Id).IsRequired();

        modelBuilder.Entity<A>().ToTable("Table", tb => tb.UseSqlOutputClause(false));
        modelBuilder.Entity<B>().ToTable("Table", tb => tb.UseSqlOutputClause());

        VerifyError(
            SqlServerStrings.IncompatibleSqlOutputClauseMismatch("Table", nameof(A), nameof(B), nameof(B), nameof(A)),
            modelBuilder);
    }

    [Fact]
    public virtual void Passes_for_shared_table_with_only_one_entity_trigger_definition()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<Order>().ToTable("Table", tb => tb.HasTrigger("SomeTrigger"));
        modelBuilder.Entity<Order>().OwnsOne(o => o.OrderDetails).ToTable("Table");

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Detects_incompatible_non_clustered_shared_key()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<A>().HasOne<B>().WithOne().HasForeignKey<A>(a => a.Id).HasPrincipalKey<B>(b => b.Id).IsRequired();

        modelBuilder.Entity<A>().ToTable("Table")
            .HasKey(a => a.Id).IsClustered();
        modelBuilder.Entity<B>().ToTable("Table")
            .HasKey(b => b.Id).IsClustered(false);

        VerifyError(
            SqlServerStrings.DuplicateKeyMismatchedClustering("{'Id'}", nameof(B), "{'Id'}", nameof(A), "Table", "PK_Table"),
            modelBuilder);
    }

    [Fact]
    public virtual void Detects_decimal_keys()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>()
            .Property<decimal>("Price").HasPrecision(18, 2);
        modelBuilder.Entity<Animal>().HasKey("Price");

        VerifyWarning(
            SqlServerResources.LogDecimalTypeKey(new TestLogger<SqlServerLoggingDefinitions>())
                .GenerateMessage("Price", nameof(Animal)), modelBuilder);
    }

    [Fact]
    public virtual void Detects_default_decimal_mapping()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>().Property<decimal>("Price");

        VerifyWarning(
            SqlServerResources.LogDefaultDecimalTypeColumn(new TestLogger<SqlServerLoggingDefinitions>())
                .GenerateMessage("Price", nameof(Animal)), modelBuilder);
    }

    [Fact]
    public virtual void Detects_default_nullable_decimal_mapping()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>().Property<decimal?>("Price");

        VerifyWarning(
            SqlServerResources.LogDefaultDecimalTypeColumn(new TestLogger<SqlServerLoggingDefinitions>())
                .GenerateMessage("Price", nameof(Animal)), modelBuilder);
    }

    [Fact]
    public virtual void Does_not_warn_if_decimal_column_has_precision_and_scale()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>()
            .Property<decimal>("Price").HasPrecision(18, 2);

        VerifyLogDoesNotContain(
            SqlServerResources.LogDefaultDecimalTypeColumn(new TestLogger<SqlServerLoggingDefinitions>())
                .GenerateMessage("Price", nameof(Animal)), modelBuilder);
    }

    [Fact]
    public virtual void Does_not_warn_if_default_decimal_mapping_has_non_decimal_to_decimal_value_converter()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>()
            .Property<decimal>("Price")
            .HasConversion(new TestDecimalToLongConverter());

        VerifyLogDoesNotContain(
            SqlServerResources.LogDefaultDecimalTypeColumn(new TestLogger<SqlServerLoggingDefinitions>())
                .GenerateMessage("Price", nameof(Animal)), modelBuilder);
    }

    [Fact]
    public virtual void Warn_if_default_decimal_mapping_has_decimal_to_decimal_value_converter()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>()
            .Property<decimal>("Price")
            .HasConversion(new TestDecimalToDecimalConverter());

        VerifyWarning(
            SqlServerResources.LogDefaultDecimalTypeColumn(new TestLogger<SqlServerLoggingDefinitions>())
                .GenerateMessage("Price", nameof(Animal)), modelBuilder);
    }

    [Fact]
    public void Detects_byte_identity_column()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Dog>().Property(d => d.Id).ValueGeneratedNever();
        modelBuilder.Entity<Dog>().Property<byte>("Bite").UseIdentityColumn();

        VerifyWarning(
            SqlServerResources.LogByteIdentityColumn(new TestLogger<SqlServerLoggingDefinitions>())
                .GenerateMessage("Bite", nameof(Dog)), modelBuilder);
    }

    [Fact]
    public void Detects_nullable_byte_identity_column()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Dog>().Property(d => d.Id).ValueGeneratedNever();
        modelBuilder.Entity<Dog>().Property<byte?>("Bite").UseIdentityColumn();

        VerifyWarning(
            SqlServerResources.LogByteIdentityColumn(new TestLogger<SqlServerLoggingDefinitions>())
                .GenerateMessage("Bite", nameof(Dog)), modelBuilder);
    }

    [Fact]
    public void Detects_multiple_identity_properties()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Dog>().Property(d => d.Id).ValueGeneratedNever();

        modelBuilder.Entity<Dog>().Property(c => c.Type).UseIdentityColumn();
        modelBuilder.Entity<Dog>().Property<int?>("Tag").UseIdentityColumn();

        VerifyError(SqlServerStrings.MultipleIdentityColumns("'Dog.Tag', 'Dog.Type'", nameof(Dog)), modelBuilder);
    }

    [Fact]
    public void Passes_for_non_key_identity()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Dog>().Property(d => d.Id).ValueGeneratedNever();
        modelBuilder.Entity<Dog>().Property(c => c.Type).UseIdentityColumn();

        Validate(modelBuilder);
    }

    [Fact]
    public void Passes_for_non_key_identity_on_model()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.UseIdentityColumns();

        modelBuilder.Entity<Dog>().Property(c => c.Id).ValueGeneratedNever();
        modelBuilder.Entity<Dog>().Property(c => c.Type).ValueGeneratedOnAdd();

        Validate(modelBuilder);
    }

    [Fact]
    public void Passes_for_non_key_SequenceHiLo_on_model()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.UseHiLo();

        modelBuilder.Entity<Dog>().Property(c => c.Type).ValueGeneratedOnAdd();

        Validate(modelBuilder);
    }

    [Fact]
    public void Passes_for_non_key_KeySequence_on_model()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.UseKeySequences();

        modelBuilder.Entity<Dog>().Property(c => c.Type).ValueGeneratedOnAdd();

        Validate(modelBuilder);
    }

    [Theory, InlineData("DefaultValue", "DefaultValueSql"), InlineData("DefaultValue", "ComputedColumnSql"),
     InlineData("DefaultValueSql", "ComputedColumnSql")]
    public void Metadata_throws_when_setting_conflicting_serverGenerated_values(string firstConfiguration, string secondConfiguration)
    {
        var modelBuilder = CreateConventionModelBuilder();

        var propertyBuilder = modelBuilder.Entity<Dog>().Property<int?>("NullableInt");

        ConfigureProperty(propertyBuilder.Metadata, firstConfiguration, "1");
        ConfigureProperty(propertyBuilder.Metadata, secondConfiguration, "2");

        VerifyError(
            RelationalStrings.ConflictingColumnServerGeneration(firstConfiguration, "NullableInt", secondConfiguration),
            modelBuilder);
    }

    [Theory, InlineData(SqlServerValueGenerationStrategy.IdentityColumn, "DefaultValueSql"),
     InlineData(SqlServerValueGenerationStrategy.IdentityColumn, "ComputedColumnSql"),
     InlineData(SqlServerValueGenerationStrategy.SequenceHiLo, "DefaultValueSql"),
     InlineData(SqlServerValueGenerationStrategy.SequenceHiLo, "ComputedColumnSql")]
    public void SqlServerValueGenerationStrategy_warns_when_setting_conflicting_value_generation_strategies(
        SqlServerValueGenerationStrategy sqlServerValueGenerationStrategy,
        string conflictingValueGenerationStrategy)
    {
        var modelBuilder = CreateConventionModelBuilder();

        var propertyBuilder = modelBuilder.Entity<Dog>().Property<int>("Id");

        propertyBuilder.Metadata.SetValueGenerationStrategy(sqlServerValueGenerationStrategy);
        ConfigureProperty(propertyBuilder.Metadata, conflictingValueGenerationStrategy, "NEXT VALUE FOR [Id]");

        VerifyWarning(
            SqlServerResources.LogConflictingValueGenerationStrategies(new TestLogger<SqlServerLoggingDefinitions>())
                .GenerateMessage(sqlServerValueGenerationStrategy.ToString(), conflictingValueGenerationStrategy, "Id", nameof(Dog)),
            modelBuilder);
    }

    [Theory, InlineData(SqlServerValueGenerationStrategy.IdentityColumn),
     InlineData(SqlServerValueGenerationStrategy.SequenceHiLo)]
    public void SqlServerValueGenerationStrategy_warns_when_setting_conflicting_DefaultValue(
        SqlServerValueGenerationStrategy sqlServerValueGenerationStrategy)
    {
        var modelBuilder = CreateConventionModelBuilder();

        var propertyBuilder = modelBuilder.Entity<Dog>().Property<int>("Id");

        propertyBuilder.Metadata.SetValueGenerationStrategy(sqlServerValueGenerationStrategy);
        ConfigureProperty(propertyBuilder.Metadata, "DefaultValue", "2");

        VerifyWarnings(
            [
                SqlServerResources.LogConflictingValueGenerationStrategies(new TestLogger<SqlServerLoggingDefinitions>())
                    .GenerateMessage(sqlServerValueGenerationStrategy.ToString(), "DefaultValue", "Id", nameof(Dog)),
                RelationalResources.LogKeyHasDefaultValue(new TestLogger<SqlServerLoggingDefinitions>())
                    .GenerateMessage("Id", nameof(Dog))
            ],
            modelBuilder);
    }

    protected virtual void ConfigureProperty(IMutableProperty property, string configuration, string value)
    {
        switch (configuration)
        {
            case "DefaultValue":
                property.SetDefaultValue(int.Parse(value));
                break;
            case "DefaultValueSql":
                property.SetDefaultValueSql(value);
                break;
            case "ComputedColumnSql":
                property.SetComputedColumnSql(value);
                break;
            case "SqlServerValueGenerationStrategy":
                property.SetValueGenerationStrategy(SqlServerValueGenerationStrategy.IdentityColumn);
                break;
            default:
                throw new NotImplementedException();
        }
    }

    [Fact]
    public void DefaultValue_with_explicit_constraint_name_throws_for_TPC()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>().UseTpcMappingStrategy();
        modelBuilder.Entity<Animal>().Property(x => x.Name).HasDefaultValue("Miauo", defaultConstraintName: "MyConstraint");
        modelBuilder.Entity<Cat>().HasBaseType<Animal>();
        modelBuilder.Entity<Dog>().HasBaseType<Animal>();

        VerifyError(
            RelationalStrings.ExplicitDefaultConstraintNamesNotSupportedForTpc("MyConstraint"),
            modelBuilder);
    }

    [Fact]
    public void DefaultValueSql_with_explicit_constraint_name_throws_for_TPC()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>().UseTpcMappingStrategy();
        modelBuilder.Entity<Animal>().Property(x => x.Name).HasDefaultValueSql("NEWID()", defaultConstraintName: "MyConstraint");
        modelBuilder.Entity<Cat>().HasBaseType<Animal>();
        modelBuilder.Entity<Dog>().HasBaseType<Animal>();

        VerifyError(
            RelationalStrings.ExplicitDefaultConstraintNamesNotSupportedForTpc("MyConstraint"),
            modelBuilder);
    }

    [Fact]
    public void DefaultValue_with_empty_explicit_constraint_name_throws()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.UseNamedDefaultConstraints();
        modelBuilder.Entity<Animal>().UseTpcMappingStrategy();

        Assert.Throws<ArgumentException>(()
            => modelBuilder.Entity<Animal>().Property(x => x.Name).HasDefaultValue("Miauo", defaultConstraintName: ""));
    }

    [Fact]
    public void DefaultValueSql_with_empty_explicit_constraint_name_throws()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.UseNamedDefaultConstraints();
        modelBuilder.Entity<Animal>().UseTpcMappingStrategy();

        Assert.Throws<ArgumentException>(()
            => modelBuilder.Entity<Animal>().Property(x => x.Name).HasDefaultValueSql("Miauo", defaultConstraintName: ""));
    }

    [Fact]
    public void DefaultValue_with_implicit_constraint_name_throws_for_TPC()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.UseNamedDefaultConstraints();
        modelBuilder.Entity<Animal>().UseTpcMappingStrategy();
        modelBuilder.Entity<Animal>().Property(x => x.Name).HasDefaultValue("Miauo");
        modelBuilder.Entity<Cat>().HasBaseType<Animal>();
        modelBuilder.Entity<Cat>().Property(x => x.Breed).HasDefaultValue("Ragdoll", defaultConstraintName: "DF_Cat_Name");
        modelBuilder.Entity<Dog>().HasBaseType<Animal>();

        VerifyError(
            RelationalStrings.ImplicitDefaultNamesNotSupportedForTpcWhenNamesClash("DF_Cat_Name"),
            modelBuilder);
    }

    #region Temporal tables

    [Fact]
    public void Temporal_can_only_be_specified_on_root_entities()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>();
        modelBuilder.Entity<Dog>().ToTable(tb => tb.IsTemporal());

        VerifyError(SqlServerStrings.TemporalOnlyOnRoot(nameof(Dog)), modelBuilder);
    }

    [Fact]
    public void Temporal_enitty_must_have_period_start()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Dog>().ToTable(tb => tb.IsTemporal());
        modelBuilder.Entity<Dog>().Metadata.RemoveAnnotation(SqlServerAnnotationNames.TemporalPeriodStartPropertyName);

        VerifyError(SqlServerStrings.TemporalMustDefinePeriodProperties(nameof(Dog)), modelBuilder);
    }

    [Fact]
    public void Temporal_enitty_must_have_period_end()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Dog>().ToTable(tb => tb.IsTemporal());
        modelBuilder.Entity<Dog>().Metadata.RemoveAnnotation(SqlServerAnnotationNames.TemporalPeriodEndPropertyName);

        VerifyError(SqlServerStrings.TemporalMustDefinePeriodProperties(nameof(Dog)), modelBuilder);
    }

    [Fact]
    public void Temporal_enitty_without_expected_period_start_property()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Dog>().ToTable(tb => tb.IsTemporal(ttb => ttb.HasPeriodStart("Start")));
        modelBuilder.Entity<Dog>().Metadata.RemoveProperty("Start");

        VerifyError(SqlServerStrings.TemporalExpectedPeriodPropertyNotFound(nameof(Dog), "Start"), modelBuilder);
    }

    [Fact]
    public void Temporal_period_property_mapped_to_CLR_property_is_allowed()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Human>().ToTable(tb => tb.IsTemporal(ttb => ttb.HasPeriodStart("DateOfBirth")));

        Validate(modelBuilder);
    }

    [Fact]
    public void Temporal_period_property_must_be_non_nullable_datetime()
    {
        var modelBuilder1 = CreateConventionModelBuilder();
        modelBuilder1.Entity<Dog>().Property(typeof(DateTime?), "Start");

        modelBuilder1.Entity<Dog>().ToTable(tb => tb.IsTemporal(ttb => ttb.HasPeriodStart("Start")));

        VerifyError(
            SqlServerStrings.TemporalPeriodPropertyMustBeNonNullableDateTime(nameof(Dog), "Start", nameof(DateTime)), modelBuilder1);

        var modelBuilder2 = CreateConventionModelBuilder();
        modelBuilder2.Entity<Dog>().Property(typeof(int), "Start");

        modelBuilder2.Entity<Dog>().ToTable(tb => tb.IsTemporal(ttb => ttb.HasPeriodStart("Start")));

        VerifyError(
            SqlServerStrings.TemporalPeriodPropertyMustBeNonNullableDateTime(nameof(Dog), "Start", nameof(DateTime)), modelBuilder2);
    }

    [Fact]
    public void Temporal_default_period_property_must_be_non_nullable_datetime_when_CLR_property_has_the_same_name()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<OwnerWithDateOnlyPeriodNames>(b =>
        {
            b.Ignore(e => e.Owned);
            b.ToTable(tb => tb.IsTemporal());
        });

        VerifyError(
            SqlServerStrings.TemporalPeriodPropertyMustBeNonNullableDateTime(
                nameof(OwnerWithDateOnlyPeriodNames), "PeriodStart", nameof(DateTime)), modelBuilder);
    }

    [Fact]
    public void Temporal_period_property_explicitly_mapped_to_non_DateTime_CLR_property_throws()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<OwnerWithDateOnlyPeriodNames>(b =>
        {
            b.Ignore(e => e.Owned);
            b.ToTable(tb => tb.IsTemporal(ttb =>
            {
                ttb.HasPeriodStart("PeriodStart");
                ttb.HasPeriodEnd("ValidTo");
            }));
        });

        VerifyError(
            SqlServerStrings.TemporalPeriodPropertyMustBeNonNullableDateTime(
                nameof(OwnerWithDateOnlyPeriodNames), "PeriodStart", nameof(DateTime)), modelBuilder);
    }

    [Fact]
    public void Temporal_period_property_must_be_mapped_to_datetime2()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Dog>().Property(typeof(DateTime), "Start").HasColumnType("datetime");
        modelBuilder.Entity<Dog>().ToTable(tb => tb.IsTemporal(ttb => ttb.HasPeriodStart("Start")));

        VerifyError(SqlServerStrings.TemporalPeriodPropertyMustBeMappedToDatetime2(nameof(Dog), "Start", "datetime2"), modelBuilder);
    }

    [Fact]
    public void Temporal_all_properties_mapped_to_period_column_must_have_value_generated_OnAddOrUpdate()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Dog>().ToTable(tb => tb.IsTemporal(ttb =>
            ttb.HasPeriodStart("Start").HasColumnName("StartColumn").GetInfrastructure().ValueGeneratedNever()));

        VerifyError(
            SqlServerStrings.TemporalPropertyMappedToPeriodColumnMustBeValueGeneratedOnAddOrUpdate(
                nameof(Dog), "Start", nameof(ValueGenerated.OnAddOrUpdate)), modelBuilder);
    }

    [Fact]
    public void Temporal_period_property_cant_have_default_value()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Dog>().Property(typeof(DateTime), "Start").HasDefaultValue(new DateTime(2000, 1, 1));
        modelBuilder.Entity<Dog>().ToTable(tb => tb.IsTemporal(ttb => ttb.HasPeriodStart("Start")));

        VerifyError(SqlServerStrings.TemporalPeriodPropertyCantHaveDefaultValue(nameof(Dog), "Start"), modelBuilder);
    }

    [Fact]
    public void Temporal_doesnt_work_on_TPH()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Animal>().ToTable(tb => tb.IsTemporal());
        modelBuilder.Entity<Dog>().ToTable("Dogs");
        modelBuilder.Entity<Cat>().ToTable("Cats");

        VerifyError(SqlServerStrings.TemporalOnlySupportedForTPH(nameof(Animal)), modelBuilder);
    }

    [Fact]
    public void Temporal_doesnt_work_on_table_splitting_with_inconsistent_period_mappings()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Splitting1>().ToTable("Splitting", tb => tb.IsTemporal());
        modelBuilder.Entity<Splitting2>().ToTable("Splitting", tb => tb.IsTemporal());
        modelBuilder.Entity<Splitting1>().HasOne(x => x.Details).WithOne().HasForeignKey<Splitting2>(x => x.Id);

        VerifyError(
            SqlServerStrings.TemporalNotSupportedForTableSplittingWithInconsistentPeriodMapping(
                "start", "Splitting2", "PeriodStart", "Splitting2_PeriodStart", "PeriodStart"), modelBuilder);
    }

    [Fact]
    public void Temporal_doesnt_work_on_table_splitting_when_some_types_are_temporal_and_some_are_not()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Splitting1>().ToTable("Splitting");
        modelBuilder.Entity<Splitting2>().ToTable("Splitting", tb => tb.IsTemporal());
        modelBuilder.Entity<Splitting1>().HasOne(x => x.Details).WithOne().HasForeignKey<Splitting2>(x => x.Id);

        VerifyError(SqlServerStrings.TemporalAllEntitiesMappedToSameTableMustBeTemporal("Splitting1"), modelBuilder);
    }

    [Fact]
    public void Temporal_table_with_explicit_precision_on_period_columns_passes_validation()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Human>().ToTable(tb => tb.IsTemporal(ttb =>
        {
            ttb.HasPeriodStart("Start").HasPrecision(2);
            ttb.HasPeriodEnd("End").HasPrecision(2);
        }));

        Validate(modelBuilder);

        var entity = modelBuilder.Model.FindEntityType(typeof(Human))!;

        Assert.Equal(2, entity.FindProperty("Start")!.GetPrecision());
        Assert.Equal(2, entity.FindProperty("End")!.GetPrecision());
    }

    [Fact]
    public void Temporal_table_with_owned_with_explicit_precision_on_period_columns_passes_validation()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<Owner>(b =>
        {
            b.ToTable(tb => tb.IsTemporal(ttb =>
            {
                ttb.HasPeriodStart("Start").HasColumnName("Start").HasPrecision(2);
                ttb.HasPeriodEnd("End").HasColumnName("End").HasPrecision(2);
            }));
            b.OwnsOne(x => x.Owned).ToTable(tb =>
                tb.IsTemporal(ttb =>
                {
                    ttb.HasPeriodStart("Start").HasColumnName("Start").HasPrecision(2);
                    ttb.HasPeriodEnd("End").HasColumnName("End").HasPrecision(2);
                }));
        });

        Validate(modelBuilder);

        var ownerEntity = modelBuilder.Model.FindEntityType(typeof(Owner))!;
        var ownedEntity = modelBuilder.Model.FindEntityType(typeof(OwnedEntity))!;

        Assert.Equal(2, ownerEntity.FindProperty("Start")!.GetPrecision());
        Assert.Equal(2, ownerEntity.FindProperty("End")!.GetPrecision());
        Assert.Equal(2, ownedEntity.FindProperty("Start")!.GetPrecision());
        Assert.Equal(2, ownedEntity.FindProperty("End")!.GetPrecision());
    }

    [Fact]
    public void Temporal_table_with_owned_type_with_non_DateTime_CLR_properties_named_like_default_periods_passes_validation()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<OwnerWithDateOnlyPeriodNames>(b =>
        {
            b.ToTable(tb => tb.IsTemporal(ttb =>
            {
                ttb.HasPeriodStart("ValidFrom").HasColumnName("ValidFrom");
                ttb.HasPeriodEnd("ValidTo").HasColumnName("ValidTo");
            }));
            b.OwnsOne(x => x.Owned).ToTable(tb => tb.IsTemporal(ttb =>
            {
                ttb.HasPeriodStart("ValidFrom").HasColumnName("ValidFrom");
                ttb.HasPeriodEnd("ValidTo").HasColumnName("ValidTo");
            }));
        });

        Validate(modelBuilder);

        foreach (var entityType in new[]
                 {
                     modelBuilder.Model.FindEntityType(typeof(OwnerWithDateOnlyPeriodNames))!,
                     modelBuilder.Model.FindEntityType(typeof(OwnedWithDateOnlyPeriodNames))!
                 })
        {
            Assert.True(entityType.IsTemporal());
            Assert.Equal("ValidFrom", entityType.GetPeriodStartPropertyName());
            Assert.Equal("ValidTo", entityType.GetPeriodEndPropertyName());

            foreach (var periodName in new[] { "ValidFrom", "ValidTo" })
            {
                var periodProperty = entityType.FindProperty(periodName)!;
                Assert.True(periodProperty.IsShadowProperty());
                Assert.Equal(typeof(DateTime), periodProperty.ClrType);
                Assert.Equal(ValueGenerated.OnAddOrUpdate, periodProperty.ValueGenerated);
                Assert.Equal(periodName, periodProperty.GetColumnName());
            }

            foreach (var clrName in new[] { "PeriodStart", "PeriodEnd" })
            {
                var clrProperty = entityType.FindProperty(clrName)!;
                Assert.False(clrProperty.IsShadowProperty());
                Assert.Equal(typeof(DateOnly), clrProperty.ClrType);
                Assert.Equal(ValueGenerated.Never, clrProperty.ValueGenerated);
            }
        }
    }

    [Fact]
    public void Switching_owned_type_from_temporal_to_non_temporal_resets_value_generation_of_CLR_period_properties()
    {
        var modelBuilder = CreateConventionModelBuilder();
        modelBuilder.Entity<OwnerWithPeriods>(b =>
        {
            b.ToTable(tb => tb.IsTemporal());
            b.OwnsOne(x => x.Owned).ToTable(tb => tb.IsTemporal());
        });
        modelBuilder.Entity<OwnerWithPeriods>(b =>
        {
            b.ToTable(tb => tb.IsTemporal(false));
            b.OwnsOne(x => x.Owned).ToTable(tb => tb.IsTemporal(false));
        });

        Validate(modelBuilder);

        foreach (var entityType in new[]
                 {
                     modelBuilder.Model.FindEntityType(typeof(OwnerWithPeriods))!,
                     modelBuilder.Model.FindEntityType(typeof(OwnedWithPeriods))!
                 })
        {
            Assert.False(entityType.IsTemporal());

            foreach (var clrName in new[] { "PeriodStart", "PeriodEnd" })
            {
                var clrProperty = entityType.FindProperty(clrName)!;
                Assert.False(clrProperty.IsShadowProperty());
                Assert.Equal(typeof(DateTime), clrProperty.ClrType);
                Assert.Equal(ValueGenerated.Never, clrProperty.ValueGenerated);
            }
        }
    }

    #endregion Temporal tables

    #region Vector

    [Fact]
    public virtual void Throws_for_vector_property_without_dimensions()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<VectorWithoutDimensionsEntity>();

        VerifyError(
            SqlServerStrings.VectorDimensionsMissing(nameof(VectorWithoutDimensionsEntity), nameof(VectorWithoutDimensionsEntity.Vector)),
            modelBuilder);
    }

    [Fact]
    public virtual void Throws_for_vector_property_inside_JSON_owned_entity()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<VectorInsideJsonEntity>()
            .OwnsOne(
                v => v.VectorContainer,
                n =>
                {
                    n.ToJson();
                    n.Property(v => v.Vector).HasMaxLength(3);
                });

        VerifyError(
            SqlServerStrings.VectorPropertiesNotSupportedInJson(nameof(VectorContainer), nameof(VectorContainer.Vector)),
            modelBuilder);
    }

    [Fact]
    [Experimental("EF9105")]
    public virtual void Throws_for_vector_property_inside_JSON_complex_type()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<VectorInsideJsonEntity>()
            .ComplexProperty(
                v => v.VectorContainer,
                n =>
                {
                    n.ToJson();
                    n.Property(v => v.Vector).HasMaxLength(3);
                });

        VerifyError(
            SqlServerStrings.VectorPropertiesNotSupportedInJson(
                "VectorInsideJsonEntity.VectorContainer#VectorContainer",
                nameof(VectorContainer.Vector)),
            modelBuilder);
    }

    [Fact]
    [Experimental("EF9105")]
    public virtual void Throws_for_vector_index_on_multiple_properties()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<VectorEntityWithTwoVectors>(b =>
        {
            b.Property(e => e.Vector1).HasMaxLength(3);
            b.Property(e => e.Vector2).HasMaxLength(3);
            b.HasVectorIndex(e => new { e.Vector1, e.Vector2 }).HasMetric("cosine");
        });

        VerifyError(
            SqlServerStrings.VectorIndexRequiresSingleProperty(
                "{'Vector1', 'Vector2'}",
                nameof(VectorEntityWithTwoVectors)),
            modelBuilder);
    }

    [Fact]
    [Experimental("EF9105")]
    public virtual void Throws_for_vector_index_on_non_vector_property()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<VectorEntityWithNonVector>(b => b.HasVectorIndex(e => e.NonVectorProperty).HasMetric("cosine"));

        VerifyError(
            SqlServerStrings.VectorIndexOnNonVectorProperty(
                "{'NonVectorProperty'}",
                nameof(VectorEntityWithNonVector),
                nameof(VectorEntityWithNonVector.NonVectorProperty)),
            modelBuilder);
    }

    [Fact]
    [Experimental("EF9105")]
    public virtual void Throws_for_vector_index_with_unsupported_option()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<VectorWithoutDimensionsEntity>(b =>
        {
            b.Property(e => e.Vector).HasMaxLength(3);
            var indexBuilder = b.HasVectorIndex(e => e.Vector).HasMetric("cosine");
            indexBuilder.Metadata.SetDataCompression(DataCompressionType.Page);
        });

        VerifyError(
            SqlServerStrings.VectorIndexUnsupportedOption(
                "{'Vector'}",
                nameof(VectorWithoutDimensionsEntity),
                "DataCompression"),
            modelBuilder);
    }

    public class VectorWithoutDimensionsEntity
    {
        public int Id { get; set; }
        public SqlVector<float> Vector { get; set; }
    }

    public class VectorInsideJsonEntity
    {
        public int Id { get; set; }
        public VectorContainer VectorContainer { get; set; } = null!;
    }

    public class VectorContainer
    {
        public SqlVector<float> Vector { get; set; }
    }

    public class VectorEntityWithTwoVectors
    {
        public int Id { get; set; }
        public SqlVector<float> Vector1 { get; set; }
        public SqlVector<float> Vector2 { get; set; }
    }

    public class VectorEntityWithNonVector
    {
        public int Id { get; set; }
        public string NonVectorProperty { get; set; } = null!;
    }

    [Fact]
    [Experimental("EF9105")]
    public virtual void Passes_for_vector_index_on_complex_type_property_not_mapped_to_json()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<VectorInsideJsonEntity>(b =>
        {
            b.ComplexProperty(
                v => v.VectorContainer,
                n => n.Property(v => v.Vector).HasMaxLength(3));
            b.HasVectorIndex("VectorContainer.Vector").HasMetric("cosine");
        });

        Validate(modelBuilder);
    }

    [Fact]
    [Experimental("EF9105")]
    public virtual void Throws_for_vector_index_on_complex_type_property_mapped_to_json()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<VectorInsideJsonEntity>(b =>
        {
            b.ComplexProperty(
                v => v.VectorContainer,
                n =>
                {
                    n.ToJson();
                    n.Property(v => v.Vector).HasMaxLength(3);
                });
            b.HasVectorIndex("VectorContainer.Vector").HasMetric("cosine");
        });

        VerifyError(
            SqlServerStrings.VectorPropertiesNotSupportedInJson(
                "VectorInsideJsonEntity.VectorContainer#VectorContainer",
                nameof(VectorContainer.Vector)),
            modelBuilder);
    }

    #endregion Vector

    #region Full-text search

    [Fact]
    public virtual void Throws_for_multiple_full_text_indexes_on_same_entity()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<FullTextEntityWithTwoIndexes>(b =>
        {
            b.HasFullTextIndex(e => e.Title).UseKeyIndex("PK_FullTextEntityWithTwoIndexes");
            b.HasFullTextIndex(e => e.Body).UseKeyIndex("PK_FullTextEntityWithTwoIndexes");
        });

        VerifyError(
            SqlServerStrings.FullTextIndexDuplicateOnTable(
                nameof(FullTextEntityWithTwoIndexes)),
            modelBuilder);
    }

    [Fact]
    public virtual void Throws_for_full_text_index_missing_key_index()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<FullTextEntityValid>(b =>
        {
            var indexBuilder = b.HasIndex(e => e.Title);
            // Set the annotation with a null value to simulate a missing KEY INDEX
            indexBuilder.Metadata.SetAnnotation(SqlServerAnnotationNames.FullTextIndex, null);
        });

        VerifyError(
            SqlServerStrings.FullTextIndexMissingKeyIndex(
                "{'Title'}",
                nameof(FullTextEntityValid)),
            modelBuilder);
    }

    [Fact]
    public virtual void Throws_for_full_text_index_on_invalid_column_type()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<FullTextEntityWithIntColumn>(b
            => b.HasFullTextIndex(e => e.Count).UseKeyIndex("PK_FullTextEntityWithIntColumn"));

        VerifyError(
            SqlServerStrings.FullTextIndexOnInvalidColumn(
                "{'Count'}",
                nameof(FullTextEntityWithIntColumn),
                nameof(FullTextEntityWithIntColumn.Count)),
            modelBuilder);
    }

    [Theory]
    [InlineData("nvarchar(max)")]
    [InlineData("NVARCHAR(max)")]
    [InlineData("VarCHaR(max)")]
    public virtual void Does_not_throw_for_full_text_index_on_string_column(string storeType)
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<FullTextEntityValid>(b =>
        {
            b.Property(e => e.Title).HasColumnType(storeType);
            b.HasFullTextIndex(e => e.Title).UseKeyIndex("PK_FullTextEntityValid");
        });

        Validate(modelBuilder);
    }

    [Theory]
    [InlineData("varbinary(max)")]
    [InlineData("VARBINARY(max)")]
    [InlineData("binary(32)")]
    [InlineData("BINARY(32)")]
    public virtual void Does_not_throw_for_full_text_index_on_byte_array_column(string storeType)
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<FullTextEntityWithBinary>(b =>
        {
            b.Property(e => e.Document).HasColumnType(storeType);
            b.HasFullTextIndex(e => e.Document).UseKeyIndex("PK_FullTextEntityWithBinary");
        });

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Does_not_throw_for_full_text_index_on_mixed_string_and_binary_columns()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<FullTextEntityWithMixedColumns>(b
            => b.HasFullTextIndex(e => new { e.Title, e.Document }).UseKeyIndex("PK_FullTextEntityWithMixedColumns"));

        Validate(modelBuilder);
    }

    [Fact]
    public virtual void Throws_for_full_text_index_with_mixed_valid_and_invalid_columns()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<FullTextEntityWithMixedValidInvalid>(b
            => b.HasFullTextIndex(e => new { e.Title, e.Count }).UseKeyIndex("PK_FullTextEntityWithMixedValidInvalid"));

        VerifyError(
            SqlServerStrings.FullTextIndexOnInvalidColumn(
                "{'Title', 'Count'}",
                nameof(FullTextEntityWithMixedValidInvalid),
                nameof(FullTextEntityWithMixedValidInvalid.Count)),
            modelBuilder);
    }

    [Fact]
    public virtual void Throws_for_full_text_index_with_unsupported_option()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<FullTextEntityValid>(b =>
        {
            var indexBuilder = b.HasFullTextIndex(e => e.Title).UseKeyIndex("PK_FullTextEntityValid");
            indexBuilder.Metadata.IsUnique = true;
        });

        VerifyError(
            SqlServerStrings.FullTextIndexUnsupportedOption(
                "{'Title'}",
                nameof(FullTextEntityValid),
                "IsUnique"),
            modelBuilder);
    }

    public class FullTextEntityWithTwoIndexes
    {
        public int Id { get; set; }
        public string Title { get; set; } = null!;
        public string Body { get; set; } = null!;
    }

    public class FullTextEntityWithIntColumn
    {
        public int Id { get; set; }
        public int Count { get; set; }
    }

    public class FullTextEntityValid
    {
        public int Id { get; set; }
        public string Title { get; set; } = null!;
    }

    public class FullTextEntityWithBinary
    {
        public int Id { get; set; }
        public byte[] Document { get; set; } = null!;
    }

    public class FullTextEntityWithMixedColumns
    {
        public int Id { get; set; }
        public string Title { get; set; } = null!;
        public byte[] Document { get; set; } = null!;
    }

    public class FullTextEntityWithMixedValidInvalid
    {
        public int Id { get; set; }
        public string Title { get; set; } = null!;
        public int Count { get; set; }
    }

    #endregion Full-text search

    public class Human
    {
        public int Id { get; set; }
        public DateTime DateOfBirth { get; set; }
    }

    public class OwnerWithDateOnlyPeriodNames
    {
        public int Id { get; set; }
        public DateOnly PeriodStart { get; set; }
        public DateOnly PeriodEnd { get; set; }
        public OwnedWithDateOnlyPeriodNames? Owned { get; set; }
    }

    public class OwnedWithDateOnlyPeriodNames
    {
        public string? Note { get; set; }
        public DateOnly PeriodStart { get; set; }
        public DateOnly PeriodEnd { get; set; }
    }

    public class OwnerWithPeriods
    {
        public int Id { get; set; }
        public DateTime PeriodStart { get; set; }
        public DateTime PeriodEnd { get; set; }
        public OwnedWithPeriods? Owned { get; set; }
    }

    public class OwnedWithPeriods
    {
        public string? Note { get; set; }
        public DateTime PeriodStart { get; set; }
        public DateTime PeriodEnd { get; set; }
    }

    public class Splitting1
    {
        public int Id { get; set; }
        public Splitting2 Details { get; set; } = null!;
    }

    public class Splitting2
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public DateTime Detail { get; set; }
    }

    private class Cheese
    {
        public int Id { get; set; }

        public string Name { get; set; } = null!;
    }

    [Fact]
    public void Throws_hierarchyid_message_when_hierarchyid_property_is_not_mapped()
    {
        var modelBuilder = CreateConventionlessModelBuilder();
        var entityTypeBuilder = modelBuilder.Entity(typeof(NonPrimitiveAsPropertyEntity));
        entityTypeBuilder.Property(typeof(SqlHierarchyId), "TreeNode");
        entityTypeBuilder.Ignore(nameof(NonPrimitiveAsPropertyEntity.Property));

        Assert.Equal(
            SqlServerStrings.PropertyNotMappedHierarchyId(
                typeof(SqlHierarchyId).ShortDisplayName(),
                typeof(NonPrimitiveAsPropertyEntity).ShortDisplayName(),
                "TreeNode"),
            Assert.Throws<InvalidOperationException>(() => Validate(modelBuilder)).Message);
    }

    protected override TestHelpers TestHelpers
        => SqlServerTestHelpers.Instance;
}
