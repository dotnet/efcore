// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Query.Internal;
using Microsoft.EntityFrameworkCore.Storage.Json;
using Microsoft.EntityFrameworkCore.TestUtilities.FakeProvider;

namespace Microsoft.EntityFrameworkCore.Query;

public class RelationalShapedQueryCompilingExpressionVisitorTest
{
    [Theory]
    [InlineData("Single", false)]
    [InlineData("Single", true)]
    [InlineData("Split", false)]
    [InlineData("Split", true)]
    [InlineData("FromSql", false)]
    [InlineData("FromSql", true)]
    [InlineData("GroupBySingle", false)]
    [InlineData("GroupBySingle", true)]
    [InlineData("GroupBySplit", false)]
    [InlineData("GroupBySplit", true)]
    public async Task GetAsyncEnumerator_only_replaces_cancellation_token_when_provided(string enumerableType, bool provideToken)
    {
        using var context = FakeRelationalTestHelpers.Instance.CreateContext();
        using var originalTokenSource = new CancellationTokenSource();
        using var providedTokenSource = new CancellationTokenSource();
        var queryContext = (RelationalQueryContext)context.GetService<IQueryContextFactory>().Create();
        queryContext.CancellationToken = originalTokenSource.Token;

        IAsyncEnumerable<object> enumerable = enumerableType switch
        {
            "Single" => new SingleQueryingEnumerable<object>(
                queryContext, null!, null, null!, typeof(DbContext), false, false, false, CommandSource.LinqQuery),
            "Split" => new SplitQueryingEnumerable<object>(
                queryContext, null!, null, null!, null, null, typeof(DbContext), false, false, false),
            "FromSql" => new FromSqlQueryingEnumerable<object>(
                queryContext, null!, null, [], null!, typeof(DbContext), false, false, false),
            "GroupBySingle" => new GroupBySingleQueryingEnumerable<object, object>(
                queryContext, null!, null, null!, null!, [], null!, typeof(DbContext), false, false, false),
            "GroupBySplit" => new GroupBySplitQueryingEnumerable<object, object>(
                queryContext, null!, null, null!, null!, [], null!, null, null, typeof(DbContext), false, false, false),
            _ => throw new ArgumentOutOfRangeException(nameof(enumerableType))
        };

        await using var enumerator = provideToken
            ? enumerable.GetAsyncEnumerator(providedTokenSource.Token)
            : enumerable.GetAsyncEnumerator();

        Assert.Equal(
            provideToken ? providedTokenSource.Token : originalTokenSource.Token,
            queryContext.CancellationToken);
    }

    [Fact]
    public void Materializes_primitive_collection_with_native_collection_mapping()
    {
        using var context = CreateContext(
            ["Id", "Enums"],
            [1, new[] { 1, 2 }]);

        var entity = context.Entities.Single();

        Assert.Equal([TestEnum.One, TestEnum.Two], entity.Enums);
    }

    [Fact]
    public void Projects_primitive_collection_with_native_collection_mapping()
    {
        using var context = CreateContext(
            ["Enums"],
            [new[] { 1, 2 }]);

        var enums = context.Entities.Select(e => e.Enums).Single();

        Assert.Equal([TestEnum.One, TestEnum.Two], enums);
    }

    [Fact]
    public void Native_collection_mapping_default_provider_value_is_empty_collection()
        => Assert.Empty(Assert.IsType<int[]>(NativeCollectionTypeMapping.Default.GetDefaultProviderValue()));

    [Fact]
    public void Optional_dependent_sharing_table_with_non_auto_loaded_required_property()
    {
        var connection = new FakeDbConnection(
            "Database=Fake",
            new FakeCommandExecutor(
                executeReader: (_, _) => new FakeDbDataReader(
                    ["Id", "Id", "Marker"],
                    [
                        [1, 1, "Present"],
                        [2, 2, DBNull.Value]
                    ])));

        using var context = new OptionalDependentContext(
            new DbContextOptionsBuilder<OptionalDependentContext>()
                .UseFakeRelational(connection)
                .Options);

        var orders = context.Orders.Include(o => o.Billing).OrderBy(o => o.Id).ToList();

        Assert.Equal(2, orders.Count);
        Assert.NotNull(orders[0].Billing);
        Assert.Equal("Present", orders[0].Billing!.Marker);
        Assert.Null(orders[0].Billing!.Payload);
        Assert.Null(orders[1].Billing);
    }

    private sealed class OptionalDependentContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<OrderWithOptionalDependent> Orders
            => Set<OrderWithOptionalDependent>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<OrderWithOptionalDependent>(b =>
            {
                b.Property(o => o.Id).ValueGeneratedNever();
                b.HasOne(o => o.Billing).WithOne().HasForeignKey<OptionalBilling>(x => x.Id);
            });
            modelBuilder.Entity<OptionalBilling>(b =>
            {
                b.ToTable("Orders");
                b.Property(x => x.Payload).IsRequired().Metadata.IsAutoLoaded = false;
            });
        }
    }

    private sealed class OrderWithOptionalDependent
    {
        public int Id { get; set; }
        public OptionalBilling? Billing { get; set; }
    }

    private sealed class OptionalBilling
    {
        public int Id { get; set; }
        public string Marker { get; set; } = null!;
        public string? Payload { get; set; }
    }

    private static NativeCollectionContext CreateContext(string[] columnNames, object[] row)
    {
        var connection = new FakeDbConnection(
            "Database=Fake",
            new FakeCommandExecutor(
                executeReader: (_, _) => new FakeDbDataReader(columnNames, [row])));

        return new NativeCollectionContext(
            new DbContextOptionsBuilder<NativeCollectionContext>()
                .UseFakeRelational(connection)
                .ReplaceService<IRelationalTypeMappingSource, NativeCollectionTypeMappingSource>()
                .Options);
    }

    private sealed class NativeCollectionContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<NativeCollectionEntity> Entities
            => Set<NativeCollectionEntity>();
    }

    private sealed class NativeCollectionEntity
    {
        public int Id { get; set; }
        public TestEnum[] Enums { get; set; } = [];
    }

    private enum TestEnum
    {
        One = 1,
        Two
    }

    private sealed class NativeCollectionTypeMappingSource(
        TypeMappingSourceDependencies dependencies,
        RelationalTypeMappingSourceDependencies relationalDependencies)
        : TestRelationalTypeMappingSource(dependencies, relationalDependencies)
    {
        protected override RelationalTypeMapping? FindMapping(in RelationalTypeMappingInfo mappingInfo)
            => mappingInfo.ClrType == typeof(TestEnum[])
                ? NativeCollectionTypeMapping.Default
                : base.FindMapping(mappingInfo);
    }

    private sealed class NativeCollectionTypeMapping : RelationalTypeMapping
    {
        public static NativeCollectionTypeMapping Default { get; } = new();

        private NativeCollectionTypeMapping()
            : base(CreateParameters())
        {
        }

        private NativeCollectionTypeMapping(RelationalTypeMappingParameters parameters)
            : base(parameters)
        {
        }

        private static RelationalTypeMappingParameters CreateParameters()
        {
            var elementConverter = new EnumToNumberConverter<TestEnum, int>();
            var elementMapping = new IntTypeMapping("int").WithComposedConverter(elementConverter);

            return new RelationalTypeMappingParameters(
                new CoreTypeMappingParameters(
                    typeof(TestEnum[]),
                    new ValueConverter<TestEnum[], int[]>(
                        values => values.Select(value => (int)value).ToArray(),
                        values => values.Select(value => (TestEnum)value).ToArray()),
                    new ValueComparer<TestEnum[]>(
                        (left, right) => left.SequenceEqual(right),
                        values => values.Aggregate(0, (hash, value) => HashCode.Combine(hash, value)),
                        values => values.ToArray()),
                    elementMapping: elementMapping,
                    jsonValueReaderWriter: new JsonCollectionOfStructsReaderWriter<TestEnum[], TestEnum>(
                        new JsonConvertedValueReaderWriter<TestEnum, int>(
                            JsonInt32ReaderWriter.Instance,
                            elementConverter))),
                "int[]");
        }

        protected override RelationalTypeMapping Clone(RelationalTypeMappingParameters parameters)
            => new NativeCollectionTypeMapping(parameters);
    }
}
