// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

// ReSharper disable InconsistentNaming

using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore.Design.Internal;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using Microsoft.EntityFrameworkCore.Sqlite.Design.Internal;
using Microsoft.EntityFrameworkCore.Storage.Json;
using NetTopologySuite;
using NetTopologySuite.Geometries;

namespace Microsoft.EntityFrameworkCore.Scaffolding;

[ConditionalClass(typeof(SqliteTestEnvironment), nameof(SqliteTestEnvironment.SpatialiteAvailable))]
public class CompiledModelSqliteTest(NonSharedFixture fixture) : CompiledModelRelationalTestBase(fixture)
{
    protected override void BuildBigModel(ModelBuilder modelBuilder, bool jsonColumns)
    {
        base.BuildBigModel(modelBuilder, jsonColumns);

        modelBuilder.Entity<Data>(eb =>
        {
            eb.Property<int>("Id");
            eb.HasKey("Id");

            eb.Property<Point>("Point")
                .HasSrid(1101);
        });

        modelBuilder.Entity<AutoIncrementEntity>(eb =>
        {
            eb.Property<int>("Id");
            eb.HasKey("Id");
            eb.Property<string>("Name");
        });

        modelBuilder.Entity<PrincipalBase>(eb => eb.Property<Point>("Point")
            .HasColumnType("geometry")
            .HasDefaultValue(
                NtsGeometryServices.Instance.CreateGeometryFactory(srid: 0).CreatePoint(new CoordinateZM(0, 0, 0, 0)))
            .HasConversion<CastingConverter<Point, Point>, CustomValueComparer<Point>, CustomValueComparer<Point>>());
    }

    protected override void AssertBigModel(IModel model, bool jsonColumns)
    {
        base.AssertBigModel(model, jsonColumns);
        var dataEntity = model.FindEntityType(typeof(Data))!;

        Assert.Equal(typeof(Data).FullName, dataEntity.Name);
        Assert.False(dataEntity.HasSharedClrType);
        Assert.False(dataEntity.IsPropertyBag);
        Assert.False(dataEntity.IsOwned());
        Assert.IsType<ConstructorBinding>(dataEntity.ConstructorBinding);
        Assert.Null(dataEntity.FindIndexerPropertyInfo());
        Assert.Equal(ChangeTrackingStrategy.Snapshot, dataEntity.GetChangeTrackingStrategy());
        Assert.Equal("Data", dataEntity.GetTableName());
        Assert.Null(dataEntity.GetSchema());

        var point = dataEntity.FindProperty("Point")!;
        Assert.Equal(typeof(Point), point.ClrType);
        Assert.True(point.IsNullable);
        Assert.Equal(ValueGenerated.Never, point.ValueGenerated);
        Assert.Equal("Point", point.GetColumnName());
        Assert.Equal("POINT", point.GetColumnType());
        Assert.Null(point.GetValueConverter());
        Assert.IsType<GeometryValueComparer<Point>>(point.GetValueComparer());
        Assert.IsType<GeometryValueComparer<Point>>(point.GetKeyValueComparer());
        Assert.Null(point.GetSrid());

        var principalBase = model.FindEntityType(typeof(PrincipalBase))!;
        var pointProperty = principalBase.FindProperty("Point")!;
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
        Assert.Null(pointProperty[CoreAnnotationNames.PropertyAccessMode]);

        var autoIncrementEntity = model.FindEntityType(typeof(AutoIncrementEntity))!;
        var idProperty = autoIncrementEntity.FindProperty("Id")!;
        Assert.Equal(typeof(int), idProperty.ClrType);
        Assert.False(idProperty.IsNullable);
        Assert.Equal(ValueGenerated.OnAdd, idProperty.ValueGenerated);
        Assert.Equal("Id", idProperty.GetColumnName());
        Assert.Equal("INTEGER", idProperty.GetColumnType());
        Assert.Equal(SqliteValueGenerationStrategy.Autoincrement, idProperty.GetValueGenerationStrategy());
    }

    //Sprocs not supported
    public override Task ComplexTypes()
        => Task.CompletedTask;

    //Not supported
    public override Task Sequences()
        => Task.CompletedTask;

    //Sprocs not supported
    public override Task Tpc_Sprocs()
        => Task.CompletedTask;

    [Fact]
    public virtual async Task Globally_qualified_type_names()
    {
        using var _ = CSharpCodeGenerationOptions.BeginScope(new CSharpCodeGenerationOptions { FullyQualifyTypes = true });

        await Test(
            modelBuilder =>
            {
                modelBuilder.Entity<RelationalTypeNameCollisions.Table>().HasIndex(e => e.Name);
                modelBuilder.Entity<RelationalTypeNameCollisions.Column>();
                modelBuilder.Entity<RelationalTypeNameCollisions.RelationalModel>();
            },
            model => Assert.Equal(3, model.GetEntityTypes().Count()),
            options: new CompiledModelCodeGenerationOptions
            {
                ForNativeAot = true,
                ModelNamespace = typeof(RelationalTypeNameCollisions.Table).Namespace + ".CompiledModels"
            });
    }

    [Theory, InlineData(true), InlineData(false)]
    public virtual Task Element_conversion_configured_for_properties(bool forNativeAot)
        => Test<ElementConversionContext>(
            assertModel: model =>
            {
                var entityType = model.FindEntityType(typeof(EntityWithIds))!;
                var ids = entityType.FindProperty(nameof(EntityWithIds.Ids))!.GetElementType()!.GetTypeMapping();
                var prices = entityType.FindProperty(nameof(EntityWithIds.Prices))!.GetElementType()!.GetTypeMapping();
                var statuses = entityType.FindProperty(nameof(EntityWithIds.Statuses))!.GetElementType()!.GetTypeMapping();
                var tags = entityType.FindProperty(nameof(EntityWithIds.Tags))!.GetElementType()!.GetTypeMapping();
                var arrayTags = entityType.FindProperty(nameof(EntityWithIds.ArrayTags))!.GetElementType()!.GetTypeMapping();

                // The same type in the column and in JSON
                Assert.Equal(typeof(int), ids.Converter?.ProviderClrType);
                Assert.Equal("1", ids.JsonValueReaderWriter!.ToJsonString(new OrderId(1), null));
                // Stored as TEXT, but as a number in JSON
                Assert.Equal(typeof(decimal), prices.Converter?.ProviderClrType);
                Assert.Equal("1.5", prices.JsonValueReaderWriter!.ToJsonString(new Price(1.5m), null));
                // A built-in converter
                Assert.Equal(typeof(string), statuses.Converter?.ProviderClrType);
                Assert.Equal("\"Active\"", statuses.JsonValueReaderWriter!.ToJsonString(EntityStatus.Active, null));
                // Converter types that the compiled model can't access
                Assert.Equal("\"5\"", tags.JsonValueReaderWriter!.ToJsonString(5, null));
                Assert.Equal("\"6\"", arrayTags.JsonValueReaderWriter!.ToJsonString(6, null));
            },
            useContext: async c =>
            {
                c.Add(
                    new EntityWithIds
                    {
                        Id = 1,
                        Ids = [new(2), new(3)],
                        PropertyIds = [new(4)],
                        Price = new(1.5m),
                        Prices = [new(2.5m)],
                        Statuses = [EntityStatus.Active],
                        Tags = [5],
                        ArrayTags = [6]
                    });
                await c.SaveChangesAsync();
                c.ChangeTracker.Clear();

                var id = new OrderId(3);
                var entity = await c.Set<EntityWithIds>()
                    .SingleAsync(e => e.Ids.Contains(id) && e.Statuses.Contains(EntityStatus.Active));
                Assert.Equal([new(2), new(3)], entity.Ids);
                Assert.Equal([new(4)], entity.PropertyIds);
                Assert.Equal(new(1.5m), entity.Price);
                Assert.Equal([new(2.5m)], entity.Prices);
                Assert.Equal([EntityStatus.Active], entity.Statuses);
                Assert.Equal([5], entity.Tags);
                Assert.Equal([6], entity.ArrayTags);
            },
            options: new CompiledModelCodeGenerationOptions { ForNativeAot = forNativeAot },
            testName: nameof(Element_conversion_configured_for_properties) + (forNativeAot ? "" : "_no_NativeAot"));

    public class ElementConversionContext(DbContextOptions<ElementConversionContext> options) : DbContext(options)
    {
        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            configurationBuilder.Properties<OrderId>().HaveConversion<OrderIdConverter, OrderIdComparer>();
            configurationBuilder.Properties<Price>().HaveConversion<PriceConverter>();
            configurationBuilder.DefaultTypeMapping<Price>().HasJsonValueReaderWriter<JsonDecimalReaderWriter>();
            configurationBuilder.Properties<EntityStatus>().HaveConversion<string>();
            configurationBuilder.DefaultTypeMapping<EntityStatus>().HasConversion<string>();
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<EntityWithIds>(b =>
            {
                b.Property(e => e.Id).ValueGeneratedNever();
                b.Property(e => e.PropertyIds);
                b.PrimitiveCollection(e => e.Tags).ElementType().HasConversion<InternalTagConverter>();
                b.PrimitiveCollection(e => e.ArrayTags).ElementType().HasConversion<TagConverter<PrivateTag[]>>();
            });
    }

    public readonly record struct OrderId(int Value);

    public class OrderIdConverter() : ValueConverter<OrderId, int>(v => v.Value, v => new OrderId(v));

    public class OrderIdComparer() : ValueComparer<OrderId>((l, r) => l.Value == r.Value, v => v.Value);

    public class TagConverter<T>() : ValueConverter<int, string>(v => v.ToString(), v => int.Parse(v));

    // The generated code is in a different assembly, so it can't access these types.
    internal class InternalTagConverter() : TagConverter<int>;

    private class PrivateTag;

    public readonly record struct Price(decimal Amount);

    public class PriceConverter()
        : ValueConverter<Price, decimal>(v => v.Amount, v => new Price(v), new ConverterMappingHints(precision: 10, scale: 2));

    public enum EntityStatus
    {
        Pending,
        Active
    }

    public class EntityWithIds
    {
        public int Id { get; set; }
        public List<OrderId> Ids { get; set; } = [];
        public List<OrderId> PropertyIds { get; set; } = [];
        public Price Price { get; set; }
        public List<Price> Prices { get; set; } = [];
        public List<EntityStatus> Statuses { get; set; } = [];
        public List<int> Tags { get; set; } = [];
        public List<int> ArrayTags { get; set; } = [];
    }

    protected override TestHelpers TestHelpers
        => SqliteTestHelpers.Instance;

    protected override ITestStoreFactory NonSharedTestStoreFactory
        => SqliteTestStoreFactory.Instance;

    protected override DbContextOptionsBuilder AddNonSharedOptions(DbContextOptionsBuilder builder)
    {
        builder = base.AddNonSharedOptions(builder)
            .ConfigureWarnings(w => w
                .Ignore(SqliteEventId.SchemaConfiguredWarning)
                .Ignore(SqliteEventId.CompositeKeyWithValueGeneration));
        new SqliteDbContextOptionsBuilder(builder).UseNetTopologySuite();
        return builder;
    }

    protected override void AddDesignTimeServices(IServiceCollection services)
        => new SqliteNetTopologySuiteDesignTimeServices().ConfigureDesignTimeServices(services);

    protected override BuildSource AddReferences(BuildSource build, [CallerFilePath] string filePath = "")
    {
        base.AddReferences(build);
        build.References.Add(BuildReference.ByName("Microsoft.EntityFrameworkCore.Sqlite"));
        build.References.Add(BuildReference.ByName("Microsoft.EntityFrameworkCore.Sqlite.NetTopologySuite"));
        build.References.Add(BuildReference.ByName("NetTopologySuite"));
        return build;
    }

    public class AutoIncrementEntity
    {
        public int Id { get; set; }
        public string? Name { get; set; }
    }
}
