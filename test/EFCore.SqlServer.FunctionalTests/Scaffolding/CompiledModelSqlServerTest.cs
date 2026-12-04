// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

// ReSharper disable InconsistentNaming

using System.Runtime.CompilerServices;
using Microsoft.Data.SqlTypes;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using Microsoft.EntityFrameworkCore.SqlServer.Design.Internal;
using Microsoft.EntityFrameworkCore.SqlServer.Metadata.Internal;
using NetTopologySuite;
using NetTopologySuite.Geometries;
using Xunit.Sdk;

namespace Microsoft.EntityFrameworkCore.Scaffolding;

public class CompiledModelSqlServerTest(NonSharedFixture fixture) : CompiledModelRelationalTestBase(fixture)
{
    protected override void BuildBigModel(ModelBuilder modelBuilder, bool jsonColumns)
    {
        base.BuildBigModel(modelBuilder, jsonColumns);

        modelBuilder
            .UseCollation("Latin1_General_CS_AS")
            .UseIdentityColumns(3, 2);

        modelBuilder.Entity<PrincipalBase>(eb =>
        {
            if (!jsonColumns)
            {
                eb.Property(e => e.Id).UseIdentityColumn(2, 3).ValueGeneratedOnAdd();
            }

            eb.HasKey(e => new { e.Id, e.AlternateId })
                .IsClustered();

            eb.OwnsOne(
                e => e.Owned, ob =>
                {
                    ob.Property(e => e.Details)
                        .IsSparse()
                        .UseCollation("Latin1_General_CI_AI");

                    if (!jsonColumns)
                    {
                        ob.ToTable(
                            "PrincipalBase", "mySchema",
                            t => t.Property("PrincipalBaseId").UseIdentityColumn(2, 3));
                    }
                });
        });

        modelBuilder.Entity<PrincipalDerived<DependentBase<byte?>>>(eb => eb.HasMany(e => e.Principals)
            .WithMany(e => (ICollection<PrincipalDerived<DependentBase<byte?>>>)e.Deriveds)
            .UsingEntity(jb => jb.ToTable(tb => tb.IsMemoryOptimized())));

        modelBuilder.Entity<ManyTypes>(eb => eb.Property(m => m.CharToStringConverterProperty)
            .IsFixedLength());
    }

    protected override void AssertBigModel(IModel model, bool jsonColumns)
    {
        base.AssertBigModel(model, jsonColumns);
        Assert.Equal(
            [RelationalAnnotationNames.MaxIdentifierLength, SqlServerAnnotationNames.ValueGenerationStrategy],
            model.GetAnnotations().Select(a => a.Name));
        Assert.Equal(SqlServerValueGenerationStrategy.IdentityColumn, model.GetValueGenerationStrategy());
        Assert.Equal(
            CoreStrings.RuntimeModelMissingData,
            Assert.Throws<InvalidOperationException>(() => model.GetPropertyAccessMode()).Message);
        Assert.Null(model[SqlServerAnnotationNames.IdentitySeed]);
        Assert.Equal(
            CoreStrings.RuntimeModelMissingData,
            Assert.Throws<InvalidOperationException>(() => model.GetIdentitySeed()).Message);
        Assert.Null(model[SqlServerAnnotationNames.IdentityIncrement]);
        Assert.Equal(
            CoreStrings.RuntimeModelMissingData,
            Assert.Throws<InvalidOperationException>(() => model.GetIdentityIncrement()).Message);

        var principalBase = model.FindEntityType(typeof(PrincipalBase))!;
        var principalId = principalBase.FindProperty(nameof(PrincipalBase.Id))!;
        Assert.Equal("bigint", principalId.GetColumnType());
        if (jsonColumns)
        {
            Assert.Equal(
                [SqlServerAnnotationNames.ValueGenerationStrategy],
                principalId.GetAnnotations().Select(a => a.Name));
            Assert.Equal(SqlServerValueGenerationStrategy.None, principalId.GetValueGenerationStrategy());
        }
        else
        {
            Assert.Equal(
                [RelationalAnnotationNames.RelationalOverrides, SqlServerAnnotationNames.ValueGenerationStrategy],
                principalId.GetAnnotations().Select(a => a.Name));
            Assert.Equal(SqlServerValueGenerationStrategy.IdentityColumn, principalId.GetValueGenerationStrategy());
        }

        Assert.Null(principalId[SqlServerAnnotationNames.IdentitySeed]);
        Assert.Equal(
            CoreStrings.RuntimeModelMissingData,
            Assert.Throws<InvalidOperationException>(() => principalId.GetIdentitySeed()).Message);
        Assert.Null(principalId[SqlServerAnnotationNames.IdentityIncrement]);
        Assert.Equal(
            CoreStrings.RuntimeModelMissingData,
            Assert.Throws<InvalidOperationException>(() => principalId.GetIdentityIncrement()).Message);

        var principalKey = principalBase.GetKeys().Last();
        Assert.Null(principalKey[SqlServerAnnotationNames.Clustered]);
        Assert.Equal(
            CoreStrings.RuntimeModelMissingData,
            Assert.Throws<InvalidOperationException>(() => principalKey.IsClustered()).Message);

        var referenceOwnedNavigation = principalBase.GetNavigations().Single();
        var referenceOwnedType = referenceOwnedNavigation.TargetEntityType;
        Assert.False(referenceOwnedType.IsMemoryOptimized());

        var principalTable = StoreObjectIdentifier.Create(referenceOwnedType, StoreObjectType.Table)!.Value;
        if (jsonColumns)
        {
            Assert.Equal(
                SqlServerValueGenerationStrategy.None,
                principalId.GetValueGenerationStrategy(principalTable));
        }
        else
        {
            Assert.Equal(
                SqlServerValueGenerationStrategy.IdentityColumn,
                principalId.GetValueGenerationStrategy(principalTable));
        }

        Assert.Equal(
            CoreStrings.RuntimeModelMissingData,
            Assert.Throws<InvalidOperationException>(() => principalId.GetIdentityIncrement(principalTable)).Message);
        Assert.Equal(
            CoreStrings.RuntimeModelMissingData,
            Assert.Throws<InvalidOperationException>(() => principalId.GetIdentitySeed(principalTable)).Message);

        var detailsProperty = referenceOwnedType.FindProperty(nameof(OwnedType.Details))!;
        Assert.Null(detailsProperty[SqlServerAnnotationNames.Sparse]);
        Assert.Equal(
            CoreStrings.RuntimeModelMissingData,
            Assert.Throws<InvalidOperationException>(() => detailsProperty.IsSparse()).Message);

        var principalDerived = model.FindEntityType(typeof(PrincipalDerived<DependentBase<byte?>>))!;
        var ownedCollectionNavigation = principalDerived.GetDeclaredNavigations().Last();
        var collectionOwnedType = ownedCollectionNavigation.TargetEntityType;
        Assert.False(collectionOwnedType.IsMemoryOptimized());

        var derivedSkipNavigation = principalDerived.GetDeclaredSkipNavigations().Single();
        var joinType = derivedSkipNavigation.JoinEntityType;
        Assert.True(joinType.IsMemoryOptimized());

        var rowid = joinType.GetProperties().Single(p => !p.IsForeignKey());
        Assert.Equal("rowversion", rowid.GetColumnType());
        Assert.Equal(SqlServerValueGenerationStrategy.None, rowid.GetValueGenerationStrategy());

        var manyTypesType = model.FindEntityType(typeof(ManyTypes))!;
        var stringProperty = manyTypesType.FindProperty(nameof(ManyTypes.String))!;
        Assert.True(stringProperty.FindRelationalTypeMapping()!.IsUnicode);
        Assert.False(stringProperty.FindRelationalTypeMapping()!.IsFixedLength);
        var charToStringConverterProperty = manyTypesType.FindProperty(nameof(ManyTypes.CharToStringConverterProperty))!;
        Assert.True(charToStringConverterProperty.FindRelationalTypeMapping()!.IsUnicode);
        Assert.True(charToStringConverterProperty.FindRelationalTypeMapping()!.IsFixedLength);

        var dependentNavigation = principalDerived.GetDeclaredNavigations().First();
        var dependentBase = dependentNavigation.TargetEntityType;
        var dependentDerived = dependentBase.GetDerivedTypes().Single();

        var dependentData = dependentDerived.GetDeclaredProperties().First();
        Assert.Equal("char(20)", dependentData.GetColumnType());

        var dependentMoney = dependentDerived.GetDeclaredProperties().Last();
        Assert.Equal("decimal(9,3)", dependentMoney.GetColumnType());
        Assert.Equal(
            [
                dependentBase,
                dependentDerived,
                manyTypesType,
                principalBase,
                referenceOwnedType,
                principalDerived,
                collectionOwnedType,
                joinType
            ],
            model.GetEntityTypes());
    }

    [Fact]
    public virtual Task Vector_index()
        => Test(
            modelBuilder =>
            {
#pragma warning disable EF9105
                modelBuilder.Entity<VectorIndexEntity>(b =>
                {
                    b.Property(e => e.Vector).HasColumnType("vector(3)");
                    b.HasVectorIndex(e => e.Vector)
                        .HasMetric("cosine")
                        .HasType("DiskANN");
                });
#pragma warning restore EF9105
            },
            model =>
            {
                var entityType = model.FindEntityType(typeof(VectorIndexEntity))!;
                var vectorProperty = entityType.FindProperty(nameof(VectorIndexEntity.Vector))!;
                Assert.False(vectorProperty.IsAutoLoaded);

                var index = entityType.GetIndexes().Single();
                Assert.Equal("cosine", index[SqlServerAnnotationNames.VectorIndexMetric]);
                Assert.Equal("DiskANN", index[SqlServerAnnotationNames.VectorIndexType]);
            },
            useContext: null,
            additionalSourceFiles: []);

    [Fact]
    public virtual Task Full_text_index()
        => Test(
            modelBuilder =>
            {
                modelBuilder.HasFullTextCatalog("MyCatalog");

                modelBuilder.Entity<FullTextEntity>(b => b.HasFullTextIndex(e => e.Title)
                    .UseKeyIndex("PK_FullTextEntity")
                    .UseCatalog("MyCatalog")
                    .HasChangeTracking(FullTextChangeTracking.Manual)
                    .UseLanguage("Title", "English"));
            },
            model =>
            {
                var entityType = model.FindEntityType(typeof(FullTextEntity))!;
                var index = entityType.GetIndexes().Single();
                // Full-text index annotations are not used at runtime, so they are not included in the compiled model
                Assert.Null(index[SqlServerAnnotationNames.FullTextIndex]);
                Assert.Null(index[SqlServerAnnotationNames.FullTextCatalog]);
                Assert.Null(index[SqlServerAnnotationNames.FullTextChangeTracking]);
                Assert.Null(index[SqlServerAnnotationNames.FullTextLanguages]);
                // Full-text catalogs should also be absent at runtime
                Assert.Null(model[SqlServerAnnotationNames.FullTextCatalogs]);
            },
            useContext: null,
            additionalSourceFiles: []);

    [Fact]
    public virtual Task Temporal_table()
        => Test(
            modelBuilder => modelBuilder.Entity<TemporalEntity>(eb => eb.ToTable(tb => tb.IsTemporal(ttb =>
            {
                ttb.HasPeriodStart("ValidFrom");
                ttb.HasPeriodEnd("ValidTo");
            }))),
            model =>
            {
                var entityType = model.FindEntityType(typeof(TemporalEntity))!;
                Assert.True(entityType.IsTemporal());
                Assert.Equal("ValidFrom", entityType.GetPeriodStartPropertyName());
                Assert.Equal("ValidTo", entityType.GetPeriodEndPropertyName());

                var periodStart = entityType.FindProperty("ValidFrom")!;
                Assert.True(periodStart.IsShadowProperty());
                Assert.Equal(typeof(DateTime), periodStart.ClrType);
                Assert.Equal(ValueGenerated.OnAddOrUpdate, periodStart.ValueGenerated);

                // A CLR property named like the default period property, but of another type (#27316)
                var clrPeriodStart = entityType.FindProperty(nameof(TemporalEntity.PeriodStart))!;
                Assert.False(clrPeriodStart.IsShadowProperty());
                Assert.Equal(typeof(DateOnly), clrPeriodStart.ClrType);
                Assert.Equal(ValueGenerated.Never, clrPeriodStart.ValueGenerated);
                Assert.Equal(
                    CoreStrings.RuntimeModelMissingData,
                    Assert.Throws<InvalidOperationException>(() => entityType.GetHistoryTableName()).Message);
            },
            async context =>
            {
                var entity = new TemporalEntity { Name = "Initial", PeriodStart = new DateOnly(2020, 1, 1) };
                context.Add(entity);
                await context.SaveChangesAsync();

                // Versions saved within the same clock tick get a zero-length period, which FOR SYSTEM_TIME filters out.
                await Task.Delay(100);
                entity.Name = "Updated";
                await context.SaveChangesAsync();

                var versions = await context.Set<TemporalEntity>().TemporalAll().AsNoTracking().ToListAsync();
                Assert.Equal(["Initial", "Updated"], versions.Select(v => v.Name).Order());
                Assert.All(versions, v => Assert.Equal(new DateOnly(2020, 1, 1), v.PeriodStart));
            });

    protected override bool UseSprocReturnValue
        => true;

    protected override void BuildTpcSprocsModel(ModelBuilder modelBuilder)
    {
        base.BuildTpcSprocsModel(modelBuilder);

        modelBuilder
            .HasDatabaseMaxSize("20TB")
            .HasPerformanceLevel("High")
            .HasServiceTier("AB");

        modelBuilder.Entity<PrincipalBase>(eb =>
        {
            eb.ToTable("PrincipalBase");

            eb.HasIndex(["PrincipalBaseId"], "PrincipalIndex")
                .IsUnique()
                .IsClustered()
                .IsCreatedOnline()
                .HasFillFactor(40)
                .IncludeProperties(e => e.Id)
                .SortInTempDb()
                .UseDataCompression(DataCompressionType.Page);
        });
    }

    protected override void AssertTpcSprocs(IModel model)
    {
        base.AssertTpcSprocs(model);

        Assert.Null(model[SqlServerAnnotationNames.MaxDatabaseSize]);
        Assert.Equal(
            CoreStrings.RuntimeModelMissingData,
            Assert.Throws<InvalidOperationException>(model.GetDatabaseMaxSize).Message);
        Assert.Null(model[SqlServerAnnotationNames.PerformanceLevelSql]);
        Assert.Equal(
            CoreStrings.RuntimeModelMissingData,
            Assert.Throws<InvalidOperationException>(model.GetPerformanceLevelSql).Message);
        Assert.Null(model[SqlServerAnnotationNames.ServiceTierSql]);
        Assert.Equal(
            CoreStrings.RuntimeModelMissingData,
            Assert.Throws<InvalidOperationException>(model.GetServiceTierSql).Message);

        var principalBase = model.FindEntityType(typeof(PrincipalBase))!;

        var id = principalBase.FindProperty("Id")!;

        Assert.Equal("Id", id.GetColumnName());
        Assert.Equal("PrincipalBase", principalBase.GetTableName());
        Assert.Equal("TPC", principalBase.GetSchema());
        Assert.Equal("Id", id.GetColumnName(StoreObjectIdentifier.Create(principalBase, StoreObjectType.Table)!.Value));
        Assert.Null(id.FindOverrides(StoreObjectIdentifier.Create(principalBase, StoreObjectType.Table)!.Value));

        var principalBaseId = principalBase.FindProperty("PrincipalBaseId")!;

        var alternateIndex = principalBase.GetIndexes().Last();
        Assert.Same(principalBaseId, alternateIndex.Properties.Single());
        Assert.True(alternateIndex.IsUnique);
        Assert.Null(alternateIndex[SqlServerAnnotationNames.Clustered]);
        Assert.Equal(
            CoreStrings.RuntimeModelMissingData,
            Assert.Throws<InvalidOperationException>(() => alternateIndex.IsClustered()).Message);
        Assert.Null(alternateIndex[SqlServerAnnotationNames.CreatedOnline]);
        Assert.Equal(
            CoreStrings.RuntimeModelMissingData,
            Assert.Throws<InvalidOperationException>(() => alternateIndex.IsCreatedOnline()).Message);
        Assert.Null(alternateIndex[SqlServerAnnotationNames.FillFactor]);
        Assert.Equal(
            CoreStrings.RuntimeModelMissingData,
            Assert.Throws<InvalidOperationException>(() => alternateIndex.GetFillFactor()).Message);
        Assert.Null(alternateIndex[SqlServerAnnotationNames.Include]);
        Assert.Equal(
            CoreStrings.RuntimeModelMissingData,
            Assert.Throws<InvalidOperationException>(alternateIndex.GetIncludeProperties).Message);
        Assert.Null(alternateIndex[SqlServerAnnotationNames.SortInTempDb]);
        Assert.Equal(
            CoreStrings.RuntimeModelMissingData,
            Assert.Throws<InvalidOperationException>(() => alternateIndex.GetSortInTempDb()).Message);
        Assert.Null(alternateIndex[SqlServerAnnotationNames.DataCompression]);
        Assert.Equal(
            CoreStrings.RuntimeModelMissingData,
            Assert.Throws<InvalidOperationException>(() => alternateIndex.GetDataCompression()).Message);

        Assert.Equal(
            [Assert.Single(principalBaseId.GetContainingIndexes(), i => i != alternateIndex), alternateIndex],
            principalBaseId.GetContainingIndexes());
    }

    // ConditionalFact does not work on overridden test methods (xunit discovers the override via
    // the base method's [Fact] and the conditional attribute is ignored). Use [Fact] + a runtime
    // skip so the condition is honored when the override actually runs.
    [Fact]
    public override Task ComplexTypes()
        => !SqlServerTestEnvironment.IsJsonTypeSupported
            ? throw SkipException.ForSkip("Requires IsJsonTypeSupported")
            : base.ComplexTypes();

    protected override void BuildComplexTypesModel(ModelBuilder modelBuilder)
    {
        base.BuildComplexTypesModel(modelBuilder);

        modelBuilder.Entity<PrincipalBase>(eb => eb.ComplexProperty(
            e => e.Owned, eb =>
            {
                eb.Ignore(c => c.Context);

                eb.Property(c => c.Details)
                    .IsSparse()
                    .UseCollation("Latin1_General_CI_AI");
            }));

        modelBuilder.Entity<PrincipalDerived<DependentBase<byte?>>>(eb =>
        {
            eb.ComplexProperty(p => p.Dependent, cb => cb.HasColumnType("json"));
            eb.ComplexCollection<IList<OwnedType>, OwnedType>("ManyOwned", cb => cb.HasColumnType("json"));
        });
    }

    protected override void AssertComplexTypes(IModel model)
    {
        base.AssertComplexTypes(model);

        var principalBase = model.FindEntityType(typeof(PrincipalBase))!;
        var complexProperty = principalBase.GetComplexProperties().Single();
        var complexType = complexProperty.ComplexType;
        var detailsProperty = complexType.FindProperty(nameof(OwnedType.Details))!;
        Assert.Equal(
            [
                CoreAnnotationNames.MaxLength,
                CoreAnnotationNames.Precision,
                RelationalAnnotationNames.ColumnName,
                RelationalAnnotationNames.ColumnType,
                CoreAnnotationNames.Scale,
                SqlServerAnnotationNames.ValueGenerationStrategy,
                CoreAnnotationNames.Unicode,
                "foo"
            ],
            detailsProperty.GetAnnotations().Select(a => a.Name));

        var dbFunction = model.FindDbFunction("PrincipalBaseTvf")!;
        Assert.Equal("dbo", dbFunction.Schema);

        Assert.Equal(SqlServerValueGenerationStrategy.None, detailsProperty.GetValueGenerationStrategy());
        Assert.Equal(
            CoreStrings.RuntimeModelMissingData,
            Assert.Throws<InvalidOperationException>(() => detailsProperty.GetIdentitySeed()).Message);
        Assert.Equal(
            CoreStrings.RuntimeModelMissingData,
            Assert.Throws<InvalidOperationException>(() => detailsProperty.GetIdentityIncrement()).Message);
        Assert.Equal(
            CoreStrings.RuntimeModelMissingData,
            Assert.Throws<InvalidOperationException>(() => detailsProperty.IsSparse()).Message);
    }

    [Fact]
    public virtual Task Key_HiLo_sequence()
        => Test(
            modelBuilder => modelBuilder.Entity<Data>(eb =>
            {
                eb.Property<int>("Id").UseHiLo("HL", "S");
                eb.HasKey("Id");
            }),
            model =>
            {
                Assert.Equal(1, model.GetSequences().Count());

                var hiLo = model.FindSequence("HL", "S")!;
                Assert.Same(model, ((IReadOnlySequence)hiLo).Model);
                Assert.Equal("HL", hiLo.Name);
                Assert.Equal("S", hiLo.Schema);
                Assert.False(hiLo.IsCyclic);
                Assert.Equal(1, hiLo.StartValue);
                Assert.Null(hiLo.MinValue);
                Assert.Null(hiLo.MaxValue);
                Assert.Equal(10, hiLo.IncrementBy);
                Assert.NotNull(hiLo.ToString());

                Assert.Single(model.GetEntityTypes());
                var dataEntity = model.FindEntityType(typeof(Data))!;
                Assert.Same(hiLo, dataEntity.FindPrimaryKey()!.Properties.Single().FindHiLoSequence());
            });

    [Fact]
    public virtual Task Key_sequence()
        => Test(
            modelBuilder => modelBuilder.Entity<Data>(eb =>
            {
                eb.Property<int>("Id").UseSequence("KeySeq", "KeySeqSchema");
                eb.HasKey("Id");
            }),
            model =>
            {
                Assert.Single(model.GetSequences());

                var keySequence = model.FindSequence("KeySeq", "KeySeqSchema")!;
                Assert.Same(model, ((IReadOnlySequence)keySequence).Model);
                Assert.Equal("KeySeq", keySequence.Name);
                Assert.Equal("KeySeqSchema", keySequence.Schema);
                Assert.False(keySequence.IsCyclic);
                Assert.Equal(1, keySequence.StartValue);
                Assert.Null(keySequence.MinValue);
                Assert.Null(keySequence.MaxValue);
                Assert.Equal(1, keySequence.IncrementBy);
                Assert.NotNull(keySequence.ToString());

                Assert.Single(model.GetEntityTypes());
                var dataEntity = model.FindEntityType(typeof(Data));
                Assert.Same(keySequence, dataEntity!.FindPrimaryKey()!.Properties.Single().FindSequence());
            });

    [ConditionalFact(typeof(SqlServerTestEnvironment), nameof(SqlServerTestEnvironment.IsSqlClrSupported))]
    public virtual Task SpatialTypesTest()
        => Test(
            modelBuilder => modelBuilder.Entity<SpatialTypes>(eb => eb.Property<Point>("Point")
                .HasColumnType("geometry")
                .HasDefaultValue(
                    NtsGeometryServices.Instance.CreateGeometryFactory(srid: 0).CreatePoint(new CoordinateZM(0, 0, 0, 0)))
                .HasConversion<CastingConverter<Point, Point>, CustomValueComparer<Point>, CustomValueComparer<Point>>()),
            model =>
            {
                var entityType = model.FindEntityType(typeof(SpatialTypes))!;
                var pointProperty = entityType.FindProperty("Point")!;
                Assert.Equal(typeof(Point), pointProperty.ClrType);
                Assert.True(pointProperty.IsNullable);
                Assert.Equal(ValueGenerated.OnAdd, pointProperty.ValueGenerated);
                Assert.Equal("Point", pointProperty.GetColumnName());
                Assert.Equal("geometry", pointProperty.GetColumnType());
                Assert.Equal(0, ((Point)pointProperty.GetDefaultValue()!).SRID);
                Assert.IsType<CastingConverter<Point, Point>>(pointProperty.GetValueConverter());
                Assert.IsType<CustomValueComparer<Point>>(pointProperty.GetValueComparer());
                Assert.IsType<CustomValueComparer<Point>>(pointProperty.GetKeyValueComparer());
                Assert.IsType<CustomValueComparer<Point>>(pointProperty.GetProviderValueComparer());
                Assert.Equal(SqlServerValueGenerationStrategy.None, pointProperty.GetValueGenerationStrategy());
                Assert.Null(pointProperty[CoreAnnotationNames.PropertyAccessMode]);
            },
            options: new CompiledModelCodeGenerationOptions { UseNullableReferenceTypes = true, ForNativeAot = true });

    protected override TestHelpers TestHelpers
        => SqlServerTestHelpers.Instance;

    protected override ITestStoreFactory NonSharedTestStoreFactory
        => SqlServerTestStoreFactory.Instance;

    protected override DbContextOptionsBuilder AddNonSharedOptions(DbContextOptionsBuilder builder)
    {
        builder = base.AddNonSharedOptions(builder)
            .ConfigureWarnings(w => w.Ignore(SqlServerEventId.DecimalTypeDefaultWarning));
        new SqlServerDbContextOptionsBuilder(builder).UseNetTopologySuite();
        return builder;
    }

    protected override void AddDesignTimeServices(IServiceCollection services)
        => new SqlServerNetTopologySuiteDesignTimeServices().ConfigureDesignTimeServices(services);

    protected override BuildSource AddReferences(BuildSource build, [CallerFilePath] string filePath = "")
    {
        base.AddReferences(build);
        build.References.Add(BuildReference.ByName("Microsoft.EntityFrameworkCore.SqlServer"));
        build.References.Add(BuildReference.ByName("Microsoft.EntityFrameworkCore.SqlServer.NetTopologySuite"));
        build.References.Add(BuildReference.ByName("Microsoft.Data.SqlClient"));
        build.References.Add(BuildReference.ByName("NetTopologySuite"));
        return build;
    }

    public class VectorIndexEntity
    {
        public int Id { get; set; }
        public SqlVector<float>? Vector { get; set; }
    }

    public class FullTextEntity
    {
        public int Id { get; set; }
        public string? Title { get; set; }
    }

    public class TemporalEntity
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public DateOnly PeriodStart { get; set; }
    }
}
