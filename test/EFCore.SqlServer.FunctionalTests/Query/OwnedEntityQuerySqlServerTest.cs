// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

// ReSharper disable InconsistentNaming

using System.ComponentModel.DataAnnotations.Schema;

namespace Microsoft.EntityFrameworkCore.Query;

public class OwnedEntityQuerySqlServerTest(NonSharedFixture fixture) : OwnedEntityQueryRelationalTestBase(fixture)
{
    [Theory, InlineData(false), InlineData(true)]
    public override async Task JSON_reader_writer_with_value_converter_server_comparisons_and_projections(bool async)
    {
        await base.JSON_reader_writer_with_value_converter_server_comparisons_and_projections(async);

        AssertSql(
            """
@number='430'

SELECT [i].[Id]
FROM [Items] AS [i]
WHERE CAST(JSON_VALUE([i].[Data], '$.Number') AS int) = @number
ORDER BY [i].[Id]
""",
            //
            """
@date='1767225600000'

SELECT [i].[Id]
FROM [Items] AS [i]
WHERE CAST(JSON_VALUE([i].[Data], '$.Timestamp') AS bigint) = @date
ORDER BY [i].[Id]
""",
            //
            """
SELECT CAST(JSON_VALUE([i].[Data], '$.Number') AS int) AS [Number], CAST(JSON_VALUE([i].[Data], '$.UpperNumber') AS int) AS [UpperNumber], CAST(JSON_VALUE([i].[Data], '$.OptionalNumber') AS int) AS [OptionalNumber], CAST(JSON_VALUE([i].[Data], '$.Timestamp') AS bigint) AS [Timestamp], CAST(JSON_VALUE([i].[Data], '$.OptionalTimestamp') AS bigint) AS [OptionalTimestamp]
FROM [Items] AS [i]
ORDER BY [i].[Id]
""");
    }

    [Theory, InlineData(false, DateTimeKind.Utc), InlineData(true, DateTimeKind.Utc),
     InlineData(false, DateTimeKind.Unspecified), InlineData(true, DateTimeKind.Unspecified)]
    public override async Task Legacy_DateTime_reader_writer_server_comparisons(bool async, DateTimeKind kind)
    {
        await base.Legacy_DateTime_reader_writer_server_comparisons(async, kind);

        var suffix = kind == DateTimeKind.Utc ? "Z" : "";
        AssertSql(
            $"""
@boundary='2026-01-01T00:00:00.1230000{suffix}'

SELECT [i].[Id]
FROM [Items] AS [i]
WHERE [i].[NativeTimestamp] = @boundary
ORDER BY [i].[Id]
""",
            //
            $"""
@boundary='2026-01-01T00:00:00.1230000{suffix}'

SELECT [i].[Id]
FROM [Items] AS [i]
WHERE CAST(JSON_VALUE([i].[Data], '$.Timestamp') AS datetime2) = @boundary
ORDER BY [i].[Id]
""");
    }

    protected override ITestStoreFactory NonSharedTestStoreFactory
        => SqlServerTestStoreFactory.Instance;

    #region 22054

    [Fact]
    public virtual async Task Optional_dependent_is_null_when_sharing_required_column_with_principal()
    {
        var contextFactory = await InitializeNonSharedTest<Context22054>(seed: c => c.SeedAsync());
        using var context = contextFactory.CreateDbContext();
        var query = context.Set<Context22054.User22054>().OrderByDescending(e => e.Id).ToList();
        Assert.Equal(3, query.Count);
        Assert.Null(query[0].Contact);
        Assert.Null(query[0].Data);
        Assert.NotNull(query[1].Data);
        Assert.NotNull(query[1].Contact);
        Assert.Null(query[1].Contact!.Address);
        Assert.NotNull(query[2].Data);
        Assert.NotNull(query[2].Contact);
        Assert.NotNull(query[2].Contact!.Address);

        AssertSql(
            """
SELECT [u].[Id], [u].[RowVersion], [u].[Contact_MobileNumber], [u].[SharedProperty], [u].[Contact_Address_City], [u].[Contact_Address_Zip], [u].[Data_Data], [u].[Data_Exists], [u].[RowVersion]
FROM [User22054] AS [u]
ORDER BY [u].[Id] DESC
""");
    }

    protected class Context22054(DbContextOptions options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<User22054>(builder =>
            {
                builder.HasKey(x => x.Id);

                builder.OwnsOne(
                    x => x.Contact, contact =>
                    {
                        contact.Property(e => e.SharedProperty).IsRequired().HasColumnName("SharedProperty");

                        contact.OwnsOne(
                            c => c.Address,
                            address => address.Property<string>("SharedProperty").IsRequired().HasColumnName("SharedProperty"));
                    });

                builder.OwnsOne(e => e.Data)
                    .Property<byte[]>("RowVersion")
                    .IsRowVersion()
                    .IsRequired()
                    .HasColumnType("TIMESTAMP")
                    .HasColumnName("RowVersion");

                builder.Property(x => x.RowVersion)
                    .HasColumnType("TIMESTAMP")
                    .IsRowVersion()
                    .IsRequired()
                    .HasColumnName("RowVersion");
            });

        public Task SeedAsync()
        {
            AddRange(
                new User22054
                {
                    Data = new Data22054 { Data = "Data1" },
                    Contact = new Contact22054
                    {
                        MobileNumber = "123456",
                        SharedProperty = "Value1",
                        Address = new Address22054
                        {
                            City = "Seattle",
                            Zip = 12345,
                            SharedProperty = "Value1"
                        }
                    }
                },
                new User22054
                {
                    Data = new Data22054 { Data = "Data2" },
                    Contact = new Contact22054
                    {
                        MobileNumber = "654321",
                        SharedProperty = "Value2",
                        Address = null
                    }
                },
                new User22054 { Contact = null, Data = null });

            return SaveChangesAsync();
        }

        public class User22054
        {
            public int Id { get; set; }
            public Data22054? Data { get; set; }
            public Contact22054? Contact { get; set; }
            public byte[] RowVersion { get; set; } = null!;
        }

        public class Data22054
        {
            public string? Data { get; set; }
            public bool Exists { get; set; }
        }

        public class Contact22054
        {
            public string? MobileNumber { get; set; }
            public string? SharedProperty { get; set; }
            public Address22054? Address { get; set; }
        }

        public class Address22054
        {
            public string? City { get; set; }
            public string? SharedProperty { get; set; }
            public int Zip { get; set; }
        }
    }

    #endregion

    #region 22340

    [Fact]
    public virtual async Task Owned_entity_mapped_to_separate_table()
    {
        var contextFactory = await InitializeNonSharedTest<Context22340>(seed: c => c.SeedAsync());
        using var context = contextFactory.CreateDbContext();
        var masterTrunk = context.MasterTrunk.OrderBy(e => EF.Property<string>(e, "Id")).FirstOrDefault();

        Assert.NotNull(masterTrunk);

        AssertSql(
            """
SELECT [s1].[Id], [s1].[MasterTrunk22340Id], [s1].[MasterTrunk22340Id0], [f0].[CurrencyBag22340MasterTrunk22340Id], [f0].[Id], [f0].[Amount], [f0].[Code], [s0].[CurrencyBag22340MasterTrunk22340Id], [s0].[Id], [s0].[Amount], [s0].[Code]
FROM (
    SELECT TOP(1) [m].[Id], [f].[MasterTrunk22340Id], [s].[MasterTrunk22340Id] AS [MasterTrunk22340Id0]
    FROM [MasterTrunk] AS [m]
    LEFT JOIN [FungibleBag] AS [f] ON [m].[Id] = [f].[MasterTrunk22340Id]
    LEFT JOIN [StaticBag] AS [s] ON [m].[Id] = [s].[MasterTrunk22340Id]
    ORDER BY [m].[Id]
) AS [s1]
LEFT JOIN [FungibleBag_Currencies] AS [f0] ON [s1].[MasterTrunk22340Id] = [f0].[CurrencyBag22340MasterTrunk22340Id]
LEFT JOIN [StaticBag_Currencies] AS [s0] ON [s1].[MasterTrunk22340Id0] = [s0].[CurrencyBag22340MasterTrunk22340Id]
ORDER BY [s1].[Id], [s1].[MasterTrunk22340Id], [s1].[MasterTrunk22340Id0], [f0].[CurrencyBag22340MasterTrunk22340Id], [f0].[Id], [s0].[CurrencyBag22340MasterTrunk22340Id], [s0].[Id]
""");
    }

    protected class Context22340(DbContextOptions options) : DbContext(options)
    {
        public DbSet<MasterTrunk22340> MasterTrunk { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var builder = modelBuilder.Entity<MasterTrunk22340>();
            builder.Property<string>("Id").ValueGeneratedOnAdd();
            builder.HasKey("Id");

            builder.OwnsOne(
                p => p.FungibleBag, p =>
                {
                    p.OwnsMany(
                        p => p.Currencies, p => p.Property(p => p.Amount).IsConcurrencyToken());

                    p.ToTable("FungibleBag");
                });

            builder.OwnsOne(
                p => p.StaticBag, p =>
                {
                    p.OwnsMany(
                        p => p.Currencies, p => p.Property(p => p.Amount).IsConcurrencyToken());
                    p.ToTable("StaticBag");
                });
        }

        public Task SeedAsync()
        {
            var masterTrunk = new MasterTrunk22340
            {
                FungibleBag = new CurrencyBag22340 { Currencies = [new Currency22340 { Amount = 10, Code = 999 }] },
                StaticBag = new CurrencyBag22340 { Currencies = [new Currency22340 { Amount = 555, Code = 111 }] }
            };
            Add(masterTrunk);

            return SaveChangesAsync();
        }

        public class MasterTrunk22340
        {
            public CurrencyBag22340? FungibleBag { get; set; }
            public CurrencyBag22340? StaticBag { get; set; }
        }

        public class CurrencyBag22340
        {
            public IEnumerable<Currency22340> Currencies { get; set; } = null!;
        }

        public class Currency22340
        {
            [Column(TypeName = "decimal(18,2)")]
            public decimal Amount { get; set; }

            [Column(TypeName = "decimal(18,2)")]
            public decimal Code { get; set; }
        }
    }

    #endregion

    #region 23211

    [Fact]
    public virtual async Task Collection_include_on_owner_with_owned_type_mapped_to_different_table()
    {
        var contextFactory = await InitializeNonSharedTest<Context23211>(seed: c => c.SeedAsync());
        using (var context = contextFactory.CreateDbContext())
        {
            var owner = context.Set<Context23211.Owner23211>().Include(e => e.Dependents).AsSplitQuery().OrderBy(e => e.Id).Single();
            Assert.NotNull(owner.Dependents);
            Assert.Equal(2, owner.Dependents.Count);
            Assert.NotNull(owner.Owned1);
            Assert.Equal("A", owner.Owned1!.Value);
            Assert.NotNull(owner.Owned2);
            Assert.Equal("B", owner.Owned2!.Value);

            AssertSql(
                """
SELECT TOP(2) [o].[Id], [o0].[Owner23211Id], [o0].[Value], [o1].[Owner23211Id], [o1].[Value]
FROM [Owner23211] AS [o]
LEFT JOIN [Owned1_23211] AS [o0] ON [o].[Id] = [o0].[Owner23211Id]
LEFT JOIN [Owned2_23211] AS [o1] ON [o].[Id] = [o1].[Owner23211Id]
ORDER BY [o].[Id], [o0].[Owner23211Id], [o1].[Owner23211Id]
""",
                //
                """
SELECT [d].[Id], [d].[Owner23211Id], [s].[Id], [s].[Owner23211Id], [s].[Owner23211Id0]
FROM (
    SELECT TOP(1) [o].[Id], [o0].[Owner23211Id], [o1].[Owner23211Id] AS [Owner23211Id0]
    FROM [Owner23211] AS [o]
    LEFT JOIN [Owned1_23211] AS [o0] ON [o].[Id] = [o0].[Owner23211Id]
    LEFT JOIN [Owned2_23211] AS [o1] ON [o].[Id] = [o1].[Owner23211Id]
    ORDER BY [o].[Id], [o0].[Owner23211Id], [o1].[Owner23211Id]
) AS [s]
INNER JOIN [Dependent23211] AS [d] ON [s].[Id] = [d].[Owner23211Id]
ORDER BY [s].[Id], [s].[Owner23211Id], [s].[Owner23211Id0]
""");
        }

        using (var context = contextFactory.CreateDbContext())
        {
            ClearLog();
            var owner = context.Set<Context23211.SecondOwner23211>().Include(e => e.Dependents).AsSplitQuery().OrderBy(e => e.Id)
                .Single();
            Assert.NotNull(owner.Dependents);
            Assert.Equal(2, owner.Dependents.Count);
            Assert.NotNull(owner.Owned);
            Assert.Equal("A", owner.Owned!.Value);

            AssertSql(
                """
SELECT TOP(2) [s].[Id], [o].[SecondOwner23211Id], [o].[Value]
FROM [SecondOwner23211] AS [s]
LEFT JOIN [Owned23211] AS [o] ON [s].[Id] = [o].[SecondOwner23211Id]
ORDER BY [s].[Id], [o].[SecondOwner23211Id]
""",
                //
                """
SELECT [s0].[Id], [s0].[SecondOwner23211Id], [s1].[Id], [s1].[SecondOwner23211Id]
FROM (
    SELECT TOP(1) [s].[Id], [o].[SecondOwner23211Id]
    FROM [SecondOwner23211] AS [s]
    LEFT JOIN [Owned23211] AS [o] ON [s].[Id] = [o].[SecondOwner23211Id]
    ORDER BY [s].[Id], [o].[SecondOwner23211Id]
) AS [s1]
INNER JOIN [SecondDependent23211] AS [s0] ON [s1].[Id] = [s0].[SecondOwner23211Id]
ORDER BY [s1].[Id], [s1].[SecondOwner23211Id]
""");
        }
    }

    protected class Context23211(DbContextOptions options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Owner23211>().OwnsOne(e => e.Owned1, b => b.ToTable("Owned1_23211"));
            modelBuilder.Entity<Owner23211>().OwnsOne(e => e.Owned2, b => b.ToTable("Owned2_23211"));
            modelBuilder.Entity<SecondOwner23211>().OwnsOne(e => e.Owned, b => b.ToTable("Owned23211"));
        }

        public Task SeedAsync()
        {
            Add(
                new Owner23211
                {
                    Dependents = [new Dependent23211(), new Dependent23211()],
                    Owned1 = new OwnedType23211 { Value = "A" },
                    Owned2 = new OwnedType23211 { Value = "B" }
                });

            Add(
                new SecondOwner23211
                {
                    Dependents = [new SecondDependent23211(), new SecondDependent23211()],
                    Owned = new OwnedType23211 { Value = "A" }
                });

            return SaveChangesAsync();
        }

        public class Owner23211
        {
            public int Id { get; set; }
            public List<Dependent23211> Dependents { get; set; } = null!;
            public OwnedType23211? Owned1 { get; set; }
            public OwnedType23211? Owned2 { get; set; }
        }

        public class OwnedType23211
        {
            public string? Value { get; set; }
        }

        public class Dependent23211
        {
            public int Id { get; set; }
        }

        public class SecondOwner23211
        {
            public int Id { get; set; }
            public List<SecondDependent23211> Dependents { get; set; } = null!;
            public OwnedType23211? Owned { get; set; }
        }

        public class SecondDependent23211
        {
            public int Id { get; set; }
        }
    }

    #endregion

    public override async Task Include_collection_for_entity_with_owned_type_works()
    {
        await base.Include_collection_for_entity_with_owned_type_works();

        AssertSql(
            """
SELECT [m].[Id], [m].[Title], [m].[Details_Info], [m].[Details_Rating], [a].[Id], [a].[MovieId], [a].[Name], [a].[Details_Info], [a].[Details_Rating]
FROM [Movies] AS [m]
LEFT JOIN [Actors] AS [a] ON [m].[Id] = [a].[MovieId]
ORDER BY [m].[Id]
""",
            //
            """
SELECT [m].[Id], [m].[Title], [m].[Details_Info], [m].[Details_Rating], [a].[Id], [a].[MovieId], [a].[Name], [a].[Details_Info], [a].[Details_Rating]
FROM [Movies] AS [m]
LEFT JOIN [Actors] AS [a] ON [m].[Id] = [a].[MovieId]
ORDER BY [m].[Id]
""");
    }

    public override async Task Multilevel_owned_entities_determine_correct_nullability()
    {
        await base.Multilevel_owned_entities_determine_correct_nullability();

        AssertSql(
            """
@p0='BaseEntity' (Nullable = false) (Size = 13)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [BaseEntities] ([Discriminator])
OUTPUT INSERTED.[Id]
VALUES (@p0);
""");
    }

    public override async Task Correlated_subquery_with_owned_navigation_being_compared_to_null_works()
    {
        await base.Correlated_subquery_with_owned_navigation_being_compared_to_null_works();

        AssertSql(
            """
SELECT [p].[Id], CASE
    WHEN [a].[Turnovers_AmountIn] IS NULL THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END, [a].[Turnovers_AmountIn], [a].[Id]
FROM [Partners] AS [p]
LEFT JOIN [Address] AS [a] ON [p].[Id] = [a].[PartnerId]
ORDER BY [p].[Id]
""");
    }

    public override async Task Owned_entity_multiple_level_in_aggregate()
    {
        await base.Owned_entity_multiple_level_in_aggregate();

        AssertSql(
            """
SELECT [a0].[Id], [a0].[FirstValueObject_Value], [s2].[Id], [s2].[AggregateId], [s2].[FourthValueObject_Value], [s2].[Id0], [s2].[AnyValue], [s2].[SecondValueObjectId], [s2].[Id1], [s2].[SecondValueObjectId0], [s2].[FourthValueObject_Value0], [s2].[Id00], [s2].[AnyValue0], [s2].[ThirdValueObjectId]
FROM (
    SELECT TOP(1) [a].[Id], [a].[FirstValueObject_Value]
    FROM [Aggregate] AS [a]
    ORDER BY [a].[Id] DESC
) AS [a0]
LEFT JOIN (
    SELECT [s].[Id], [s].[AggregateId], [s].[FourthValueObject_Value], [s0].[Id] AS [Id0], [s0].[AnyValue], [s0].[SecondValueObjectId], [s1].[Id] AS [Id1], [s1].[SecondValueObjectId] AS [SecondValueObjectId0], [s1].[FourthValueObject_Value] AS [FourthValueObject_Value0], [s1].[Id0] AS [Id00], [s1].[AnyValue] AS [AnyValue0], [s1].[ThirdValueObjectId]
    FROM [SecondValueObject] AS [s]
    LEFT JOIN [SecondValueObject_FifthValueObjects] AS [s0] ON CASE
        WHEN [s].[FourthValueObject_Value] IS NOT NULL THEN [s].[Id]
    END = [s0].[SecondValueObjectId]
    LEFT JOIN (
        SELECT [t].[Id], [t].[SecondValueObjectId], [t].[FourthValueObject_Value], [t0].[Id] AS [Id0], [t0].[AnyValue], [t0].[ThirdValueObjectId]
        FROM [ThirdValueObject] AS [t]
        LEFT JOIN [ThirdValueObject_FifthValueObjects] AS [t0] ON CASE
            WHEN [t].[FourthValueObject_Value] IS NOT NULL THEN [t].[Id]
        END = [t0].[ThirdValueObjectId]
    ) AS [s1] ON [s].[Id] = [s1].[SecondValueObjectId]
) AS [s2] ON CASE
    WHEN [a0].[FirstValueObject_Value] IS NOT NULL THEN [a0].[Id]
END = [s2].[AggregateId]
ORDER BY [a0].[Id] DESC, [s2].[Id], [s2].[Id0], [s2].[Id1]
""");
    }

    public override async Task Multiple_single_result_in_projection_containing_owned_types(bool async)
    {
        await base.Multiple_single_result_in_projection_containing_owned_types(async);

        AssertSql(
            """
SELECT [e].[Id], [c2].[Id], [c2].[EntityId], [c2].[Owned_IsDeleted], [c2].[Owned_Value], [c2].[Type], [c2].[c], [c4].[Id], [c4].[EntityId], [c4].[Owned_IsDeleted], [c4].[Owned_Value], [c4].[Type], [c4].[c]
FROM [Entities] AS [e]
LEFT JOIN (
    SELECT [c1].[Id], [c1].[EntityId], [c1].[Owned_IsDeleted], [c1].[Owned_Value], [c1].[Type], [c1].[c]
    FROM (
        SELECT [c].[Id], [c].[EntityId], [c].[Owned_IsDeleted], [c].[Owned_Value], [c].[Type], 1 AS [c], ROW_NUMBER() OVER(PARTITION BY [c].[EntityId] ORDER BY [c].[EntityId], [c].[Id]) AS [row]
        FROM [Child] AS [c]
        WHERE [c].[Type] = 1
    ) AS [c1]
    WHERE [c1].[row] <= 1
) AS [c2] ON [e].[Id] = [c2].[EntityId]
LEFT JOIN (
    SELECT [c3].[Id], [c3].[EntityId], [c3].[Owned_IsDeleted], [c3].[Owned_Value], [c3].[Type], [c3].[c]
    FROM (
        SELECT [c0].[Id], [c0].[EntityId], [c0].[Owned_IsDeleted], [c0].[Owned_Value], [c0].[Type], 1 AS [c], ROW_NUMBER() OVER(PARTITION BY [c0].[EntityId] ORDER BY [c0].[EntityId], [c0].[Id]) AS [row]
        FROM [Child] AS [c0]
        WHERE [c0].[Type] = 2
    ) AS [c3]
    WHERE [c3].[row] <= 1
) AS [c4] ON [e].[Id] = [c4].[EntityId]
""");
    }

    public override async Task Can_auto_include_navigation_from_model()
    {
        await base.Can_auto_include_navigation_from_model();

        AssertSql(
            """
SELECT [p].[Id], [c].[Id], [c].[ParentId], [p].[OwnedReference_Id], [r].[Id], [r].[ParentId], [s].[Id], [s].[ParentId], [s].[OtherSideId]
FROM [Parents] AS [p]
LEFT JOIN [Reference] AS [r] ON [p].[Id] = [r].[ParentId]
LEFT JOIN [Collection] AS [c] ON [p].[Id] = [c].[ParentId]
LEFT JOIN (
    SELECT [o].[Id], [j].[ParentId], [j].[OtherSideId]
    FROM [JoinEntity] AS [j]
    INNER JOIN [OtherSide] AS [o] ON [j].[OtherSideId] = [o].[Id]
) AS [s] ON [p].[Id] = [s].[ParentId]
ORDER BY [p].[Id], [c].[Id], [s].[ParentId], [s].[OtherSideId]
""",
            //
            """
SELECT [p].[Id], [p].[OwnedReference_Id]
FROM [Parents] AS [p]
""");
    }

    public override async Task Nested_owned_required_dependents_are_materialized()
    {
        await base.Nested_owned_required_dependents_are_materialized();

        AssertSql(
            """
SELECT [e].[Id], [e].[Contact_Name], [e].[Contact_Address_City], [e].[Contact_Address_State], [e].[Contact_Address_Street], [e].[Contact_Address_Zip]
FROM [Entity] AS [e]
""");
    }

    public override async Task Multiple_owned_reference_mapped_to_own_table_containing_owned_collection_in_split_query(bool async)
    {
        await base.Multiple_owned_reference_mapped_to_own_table_containing_owned_collection_in_split_query(async);

        AssertSql(
            """
SELECT TOP(2) [r].[Id], [m].[Id], [m].[Enabled], [m].[RootId], [m0].[Id], [m0].[RootId]
FROM [Root] AS [r]
LEFT JOIN [MiddleB] AS [m] ON [r].[Id] = [m].[RootId]
LEFT JOIN [ModdleA] AS [m0] ON [r].[Id] = [m0].[RootId]
WHERE [r].[Id] = 3
ORDER BY [r].[Id], [m].[Id], [m0].[Id]
""",
            //
            """
SELECT [l0].[ModdleAId], [l0].[UnitThreshold], [s].[Id], [s].[Id0], [s].[Id1]
FROM (
    SELECT TOP(1) [r].[Id], [m].[Id] AS [Id0], [m0].[Id] AS [Id1]
    FROM [Root] AS [r]
    LEFT JOIN [MiddleB] AS [m] ON [r].[Id] = [m].[RootId]
    LEFT JOIN [ModdleA] AS [m0] ON [r].[Id] = [m0].[RootId]
    WHERE [r].[Id] = 3
    ORDER BY [r].[Id], [m].[Id], [m0].[Id]
) AS [s]
INNER JOIN [Leaf] AS [l0] ON [s].[Id1] = [l0].[ModdleAId]
ORDER BY [s].[Id], [s].[Id0], [s].[Id1]
""");
    }

    public override async Task Projecting_owned_collection_and_aggregate(bool async)
    {
        await base.Projecting_owned_collection_and_aggregate(async);

        AssertSql(
            """
SELECT [b].[Id], (
    SELECT ISNULL(SUM([p].[CommentsCount]), 0)
    FROM [Post] AS [p]
    WHERE [b].[Id] = [p].[BlogId]), [p0].[Title], [p0].[CommentsCount], [p0].[BlogId], [p0].[Id]
FROM [Blog] AS [b]
LEFT JOIN [Post] AS [p0] ON [b].[Id] = [p0].[BlogId]
ORDER BY [b].[Id], [p0].[BlogId], [p0].[Id]
""");
    }

    public override async Task Projecting_correlated_collection_property_for_owned_entity(bool async)
    {
        await base.Projecting_correlated_collection_property_for_owned_entity(async);

        AssertSql(
            """
SELECT [w].[WarehouseCode], [w].[Id], [w0].[CountryCode], [w0].[WarehouseCode], [w0].[Id]
FROM [Warehouses] AS [w]
LEFT JOIN [WarehouseDestinationCountry] AS [w0] ON [w].[WarehouseCode] = [w0].[WarehouseCode]
ORDER BY [w].[Id], [w0].[WarehouseCode], [w0].[Id]
""");
    }

    public override async Task Accessing_scalar_property_in_derived_type_projection_does_not_load_owned_navigations()
    {
        await base.Accessing_scalar_property_in_derived_type_projection_does_not_load_owned_navigations();

        AssertSql(
            """
SELECT [o1].[Id], [o1].[OtherEntityData]
FROM [BaseEntities] AS [b]
LEFT JOIN (
    SELECT [o0].[Id], [o0].[OtherEntityData]
    FROM (
        SELECT [o].[Id], [o].[OtherEntityData], ROW_NUMBER() OVER(PARTITION BY [o].[OtherEntityData] ORDER BY [o].[Id]) AS [row]
        FROM [OtherEntities] AS [o]
    ) AS [o0]
    WHERE [o0].[row] <= 1
) AS [o1] ON [b].[Data] = [o1].[OtherEntityData]
""");
    }

    public override async Task Owned_collection_basic_split_query(bool async)
    {
        await base.Owned_collection_basic_split_query(async);

        AssertSql(
            """
@id='6c1ae3e5-30b9-4c77-8d98-f02075974a0a'

SELECT TOP(1) [l].[Id]
FROM [Location25680] AS [l]
WHERE [l].[Id] = @id
ORDER BY [l].[Id]
""");
    }

    public override async Task Owned_reference_mapped_to_different_table_updated_correctly_after_subquery_pushdown(bool async)
    {
        await base.Owned_reference_mapped_to_different_table_updated_correctly_after_subquery_pushdown(async);

        AssertSql(
            """
@p='10'

SELECT TOP(@p) [c].[Id], [c].[Name], [c0].[CompanyId], [c0].[AdditionalCustomerData], [c0].[Id], [s].[CompanyId], [s].[AdditionalSupplierData], [s].[Id]
FROM [Companies] AS [c]
LEFT JOIN [CustomerData] AS [c0] ON [c].[Id] = [c0].[CompanyId]
LEFT JOIN [SupplierData] AS [s] ON [c].[Id] = [s].[CompanyId]
WHERE [c0].[CompanyId] IS NOT NULL
ORDER BY [c].[Id]
""");
    }

    public override async Task Owned_reference_mapped_to_different_table_nested_updated_correctly_after_subquery_pushdown(bool async)
    {
        await base.Owned_reference_mapped_to_different_table_nested_updated_correctly_after_subquery_pushdown(async);

        AssertSql(
            """
@p='10'

SELECT TOP(@p) [o].[Id], [o].[Name], [i].[OwnerId], [i].[Id], [i].[Name], [i0].[IntermediateOwnedEntityOwnerId], [i0].[AdditionalCustomerData], [i0].[Id], [i1].[IntermediateOwnedEntityOwnerId], [i1].[AdditionalSupplierData], [i1].[Id]
FROM [Owners] AS [o]
LEFT JOIN [IntermediateOwnedEntity] AS [i] ON [o].[Id] = [i].[OwnerId]
LEFT JOIN [IM_CustomerData] AS [i0] ON [i].[OwnerId] = [i0].[IntermediateOwnedEntityOwnerId]
LEFT JOIN [IM_SupplierData] AS [i1] ON [i].[OwnerId] = [i1].[IntermediateOwnedEntityOwnerId]
WHERE [i0].[IntermediateOwnedEntityOwnerId] IS NOT NULL
ORDER BY [o].[Id]
""");
    }

    public override async Task Owned_entity_with_all_null_properties_materializes_when_not_containing_another_owned_entity(bool async)
    {
        await base.Owned_entity_with_all_null_properties_materializes_when_not_containing_another_owned_entity(async);

        AssertSql(
            """
SELECT [r].[Id], [r].[Buyer], [r].[Rot_ApartmentNo], [r].[Rot_ServiceType], [r].[Rut_Value]
FROM [RotRutCases] AS [r]
ORDER BY [r].[Buyer]
""");
    }

    public override async Task Owned_entity_with_all_null_properties_entity_equality_when_not_containing_another_owned_entity(bool async)
    {
        await base.Owned_entity_with_all_null_properties_entity_equality_when_not_containing_another_owned_entity(async);

        AssertSql(
            """
SELECT [r].[Id], [r].[Rot_ApartmentNo], [r].[Rot_ServiceType]
FROM [RotRutCases] AS [r]
WHERE [r].[Rot_ApartmentNo] IS NOT NULL OR [r].[Rot_ServiceType] IS NOT NULL
""");
    }

    public override async Task Owned_entity_with_all_null_properties_in_compared_to_null_in_conditional_projection(bool async)
    {
        await base.Owned_entity_with_all_null_properties_in_compared_to_null_in_conditional_projection(async);

        AssertSql(
            """
SELECT CASE
    WHEN [r].[Rot_ApartmentNo] IS NULL AND [r].[Rot_ServiceType] IS NULL THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END, [r].[Rot_ApartmentNo], [r].[Rot_ServiceType]
FROM [RotRutCases] AS [r]
ORDER BY [r].[Id]
""");
    }

    public override async Task Owned_entity_with_all_null_properties_in_compared_to_non_null_in_conditional_projection(bool async)
    {
        await base.Owned_entity_with_all_null_properties_in_compared_to_non_null_in_conditional_projection(async);

        AssertSql(
            """
SELECT CASE
    WHEN [r].[Rot_ApartmentNo] IS NOT NULL OR [r].[Rot_ServiceType] IS NOT NULL THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END, [r].[Rot_ApartmentNo], [r].[Rot_ServiceType]
FROM [RotRutCases] AS [r]
ORDER BY [r].[Id]
""");
    }

    public override async Task Owned_entity_with_all_null_properties_property_access_when_not_containing_another_owned_entity(bool async)
    {
        await base.Owned_entity_with_all_null_properties_property_access_when_not_containing_another_owned_entity(async);

        AssertSql(
            """
SELECT [r].[Rot_ApartmentNo]
FROM [RotRutCases] AS [r]
""");
    }

    public override async Task Join_selects_with_duplicating_aliases_and_owned_expansion_uniquifies_correctly(bool async)
    {
        await base.Join_selects_with_duplicating_aliases_and_owned_expansion_uniquifies_correctly(async);

        AssertSql(
            """
SELECT [m].[Id], [m].[Name], [m].[RulerOf], [m1].[Id], [m1].[Affiliation], [m1].[Name], [m1].[MagusId], [m1].[Name0]
FROM [Monarchs] AS [m]
INNER JOIN (
    SELECT [m0].[Id], [m0].[Affiliation], [m0].[Name], [m2].[MagusId], [m2].[Name] AS [Name0]
    FROM [Magi] AS [m0]
    LEFT JOIN [MagicTools] AS [m2] ON [m0].[Id] = [m2].[MagusId]
    WHERE [m0].[Name] LIKE N'%Bayaz%'
) AS [m1] ON [m].[RulerOf] = [m1].[Affiliation]
""");
    }

    public override async Task GroupBy_aggregate_on_owned_navigation_mapped_to_its_own_table(bool async)
    {
        await base.GroupBy_aggregate_on_owned_navigation_mapped_to_its_own_table(async);

        AssertSql(
            """
SELECT [i].[Region] AS [Key], (
    SELECT ISNULL(SUM([s].[Amount]), 0)
    FROM [Invoice] AS [i0]
    LEFT JOIN [Summaries] AS [s] ON [i0].[Id] = [s].[InvoiceId]
    WHERE [i].[Region] = [i0].[Region]) AS [Total]
FROM [Invoice] AS [i]
GROUP BY [i].[Region]
""");
    }

    public override async Task GroupBy_aggregate_on_owned_navigation_split_over_two_tables(bool async)
    {
        await base.GroupBy_aggregate_on_owned_navigation_split_over_two_tables(async);

        AssertSql(
            """
SELECT [o].[Region] AS [Key], ISNULL(SUM([o].[Total_Net]), 0) AS [Total], ISNULL(SUM(CASE
    WHEN [o].[Total_Net] IS NOT NULL THEN [o0].[Tax]
END), 0) AS [Tax]
FROM [Order] AS [o]
LEFT JOIN [OrderTotalTax] AS [o0] ON [o].[Id] = [o0].[OrderId]
GROUP BY [o].[Region]
""");
    }

    public override async Task Optional_owned_property_sharing_owner_column_on_GroupBy_element(bool async)
    {
        await base.Optional_owned_property_sharing_owner_column_on_GroupBy_element(async);

        AssertSql(
            """
SELECT (
    SELECT TOP(1) [p1].[Category]
    FROM [Product] AS [p1]
    WHERE [p].[Category] = [p1].[Category] AND [p1].[Id] > 0
    ORDER BY [p1].[Id])
FROM [Product] AS [p]
GROUP BY [p].[Category]
HAVING (
    SELECT TOP(1) CASE
        WHEN [p0].[Details_Weight] IS NOT NULL THEN [p0].[Name]
    END
    FROM [Product] AS [p0]
    WHERE [p].[Category] = [p0].[Category] AND [p0].[Id] > 0
    ORDER BY [p0].[Id]) = N'Shared'
""");
    }

    public override async Task Optional_owned_json_compared_to_null_on_GroupBy_element(bool async)
    {
        await base.Optional_owned_json_compared_to_null_on_GroupBy_element(async);

        AssertSql(
            """
SELECT (
    SELECT TOP(1) [p1].[Category]
    FROM [Product] AS [p1]
    WHERE [p].[Category] = [p1].[Category] AND [p1].[Id] > 0
    ORDER BY [p1].[Id])
FROM [Product] AS [p]
GROUP BY [p].[Category]
HAVING (
    SELECT TOP(1) [p0].[JsonDetails]
    FROM [Product] AS [p0]
    WHERE [p].[Category] = [p0].[Category] AND [p0].[Id] > 0
    ORDER BY [p0].[Id]) IS NULL
""",
            //
            """
SELECT (
    SELECT TOP(1) [p1].[Category]
    FROM [Product] AS [p1]
    WHERE [p].[Category] = [p1].[Category] AND [p1].[Id] > 0
    ORDER BY [p1].[Id])
FROM [Product] AS [p]
GROUP BY [p].[Category]
HAVING (
    SELECT TOP(1) [p0].[JsonDetails]
    FROM [Product] AS [p0]
    WHERE [p].[Category] = [p0].[Category] AND [p0].[Id] > 0
    ORDER BY [p0].[Id]) IS NOT NULL
""");
    }

    public override async Task Optional_owned_complex_property_sharing_owner_column(bool async)
    {
        await base.Optional_owned_complex_property_sharing_owner_column(async);

        AssertSql(
            """
SELECT [p].[Category]
FROM [Product] AS [p]
WHERE CASE
    WHEN [p].[Details_Weight] IS NOT NULL THEN [p].[Name]
END = N'Shared'
""");
    }

    public override async Task Optional_owned_complex_property_sharing_owner_column_on_GroupBy_element(bool async)
    {
        await base.Optional_owned_complex_property_sharing_owner_column_on_GroupBy_element(async);

        AssertSql(
            """
SELECT (
    SELECT TOP(1) [p1].[Category]
    FROM [Product] AS [p1]
    WHERE [p].[Category] = [p1].[Category] AND [p1].[Id] > 0
    ORDER BY [p1].[Id])
FROM [Product] AS [p]
GROUP BY [p].[Category]
HAVING (
    SELECT TOP(1) CASE
        WHEN [p0].[Details_Weight] IS NOT NULL THEN [p0].[Name]
    END
    FROM [Product] AS [p0]
    WHERE [p].[Category] = [p0].[Category] AND [p0].[Id] > 0
    ORDER BY [p0].[Id]) = N'Shared'
""");
    }

    public override async Task Optional_owned_property_sharing_column_with_owner_complex_property(bool async)
    {
        await base.Optional_owned_property_sharing_column_with_owner_complex_property(async);

        AssertSql(
            """
SELECT [p].[Category]
FROM [Product] AS [p]
WHERE CASE
    WHEN [p].[Details_Weight] IS NOT NULL THEN [p].[Code]
END = N'Shared'
""",
            //
            """
SELECT [p].[Category]
FROM [Product] AS [p]
WHERE CASE
    WHEN [p].[Details_Weight] IS NOT NULL THEN [p].[Name]
END = N'Shared'
""");
    }

    public override async Task Optional_owned_property_sharing_column_with_owner_complex_property_on_GroupBy_element(bool async)
    {
        await base.Optional_owned_property_sharing_column_with_owner_complex_property_on_GroupBy_element(async);

        AssertSql(
            """
SELECT (
    SELECT TOP(1) [p1].[Category]
    FROM [Product] AS [p1]
    WHERE [p].[Category] = [p1].[Category] AND [p1].[Id] > 0
    ORDER BY [p1].[Id])
FROM [Product] AS [p]
GROUP BY [p].[Category]
HAVING (
    SELECT TOP(1) CASE
        WHEN [p0].[Details_Weight] IS NOT NULL THEN [p0].[Code]
    END
    FROM [Product] AS [p0]
    WHERE [p].[Category] = [p0].[Category] AND [p0].[Id] > 0
    ORDER BY [p0].[Id]) = N'Shared'
""",
            //
            """
SELECT (
    SELECT TOP(1) [p1].[Category]
    FROM [Product] AS [p1]
    WHERE [p].[Category] = [p1].[Category] AND [p1].[Id] > 0
    ORDER BY [p1].[Id])
FROM [Product] AS [p]
GROUP BY [p].[Category]
HAVING (
    SELECT TOP(1) CASE
        WHEN [p0].[Details_Weight] IS NOT NULL THEN [p0].[Name]
    END
    FROM [Product] AS [p0]
    WHERE [p].[Category] = [p0].[Category] AND [p0].[Id] > 0
    ORDER BY [p0].[Id]) = N'Shared'
""");
    }

    public override async Task Optional_owned_complex_property_sharing_inherited_owner_column(bool async)
    {
        await base.Optional_owned_complex_property_sharing_inherited_owner_column(async);

        AssertSql(
            """
SELECT [p].[Category]
FROM [Product] AS [p]
WHERE [p].[Discriminator] = N'SpecialProduct' AND CASE
    WHEN [p].[Details_Weight] IS NOT NULL THEN [p].[SharedName]
END = N'Shared'
""",
            //
            """
SELECT (
    SELECT TOP(1) [p1].[Category]
    FROM [Product] AS [p1]
    WHERE [p1].[Discriminator] = N'SpecialProduct' AND [p].[Category] = [p1].[Category] AND [p1].[Id] > 0
    ORDER BY [p1].[Id])
FROM [Product] AS [p]
WHERE [p].[Discriminator] = N'SpecialProduct'
GROUP BY [p].[Category]
HAVING (
    SELECT TOP(1) CASE
        WHEN [p0].[Details_Weight] IS NOT NULL THEN [p0].[SharedName]
    END
    FROM [Product] AS [p0]
    WHERE [p0].[Discriminator] = N'SpecialProduct' AND [p].[Category] = [p0].[Category] AND [p0].[Id] > 0
    ORDER BY [p0].[Id]) = N'Shared'
""");
    }

    public override async Task Optional_owned_complex_property_sharing_sibling_column(bool async)
    {
        await base.Optional_owned_complex_property_sharing_sibling_column(async);

        AssertSql(
            """
SELECT [p].[Category]
FROM [Product] AS [p]
WHERE [p].[Discriminator] = N'SpecialProduct' AND CASE
    WHEN [p].[Details_Weight] IS NOT NULL THEN [p].[SharedCode]
END = N'Shared'
""",
            //
            """
SELECT (
    SELECT TOP(1) [p1].[Category]
    FROM [Product] AS [p1]
    WHERE [p1].[Discriminator] = N'SpecialProduct' AND [p].[Category] = [p1].[Category] AND [p1].[Id] > 0
    ORDER BY [p1].[Id])
FROM [Product] AS [p]
WHERE [p].[Discriminator] = N'SpecialProduct'
GROUP BY [p].[Category]
HAVING (
    SELECT TOP(1) CASE
        WHEN [p0].[Details_Weight] IS NOT NULL THEN [p0].[SharedCode]
    END
    FROM [Product] AS [p0]
    WHERE [p0].[Discriminator] = N'SpecialProduct' AND [p].[Category] = [p0].[Category] AND [p0].[Id] > 0
    ORDER BY [p0].[Id]) = N'Shared'
""");
    }

    public override async Task Optional_owned_complex_property_sharing_inherited_owner_column_with_TPC(bool async)
    {
        await base.Optional_owned_complex_property_sharing_inherited_owner_column_with_TPC(async);

        AssertSql(
            """
SELECT [s].[Category]
FROM [SpecialProduct] AS [s]
WHERE CASE
    WHEN [s].[Details_Weight] IS NOT NULL THEN [s].[SharedName]
END = N'Shared'
""",
            //
            """
SELECT (
    SELECT TOP(1) [s1].[Category]
    FROM [SpecialProduct] AS [s1]
    WHERE [s].[Category] = [s1].[Category] AND [s1].[Id] > 0
    ORDER BY [s1].[Id])
FROM [SpecialProduct] AS [s]
GROUP BY [s].[Category]
HAVING (
    SELECT TOP(1) CASE
        WHEN [s0].[Details_Weight] IS NOT NULL THEN [s0].[SharedName]
    END
    FROM [SpecialProduct] AS [s0]
    WHERE [s].[Category] = [s0].[Category] AND [s0].[Id] > 0
    ORDER BY [s0].[Id]) = N'Shared'
""");
    }

    public override async Task Optional_owned_identified_by_column_shared_with_owner_sibling(bool async)
    {
        await base.Optional_owned_identified_by_column_shared_with_owner_sibling(async);

        AssertSql(
            """
SELECT [p].[Id], [p].[Category], [p].[Discriminator], [p].[SharedCode]
FROM [Product] AS [p]
WHERE [p].[Discriminator] = N'DetailedProduct'
ORDER BY [p].[Id]
""",
            //
            """
SELECT [p].[Category]
FROM [Product] AS [p]
WHERE [p].[Discriminator] = N'DetailedProduct' AND [p].[SharedCode] IS NOT NULL
""",
            //
            """
SELECT (
    SELECT TOP(1) [p1].[Category]
    FROM [Product] AS [p1]
    WHERE [p1].[Discriminator] = N'DetailedProduct' AND [p].[Category] = [p1].[Category] AND [p1].[Id] > 0
    ORDER BY [p1].[Id])
FROM [Product] AS [p]
WHERE [p].[Discriminator] = N'DetailedProduct'
GROUP BY [p].[Category]
HAVING (
    SELECT TOP(1) [p0].[SharedCode]
    FROM [Product] AS [p0]
    WHERE [p0].[Discriminator] = N'DetailedProduct' AND [p].[Category] = [p0].[Category] AND [p0].[Id] > 0
    ORDER BY [p0].[Id]) IS NOT NULL
""");
    }

    public override async Task Optional_owned_identified_by_column_not_shared_with_sibling_owned(bool async)
    {
        await base.Optional_owned_identified_by_column_not_shared_with_sibling_owned(async);

        AssertSql(
            """
SELECT [p].[Id], [p].[Category], [p].[SharedCode], [p].[Details_Name], [p].[Category]
FROM [Product] AS [p]
ORDER BY [p].[Id]
""",
            //
            """
SELECT [p].[Category]
FROM [Product] AS [p]
WHERE [p].[Details_Name] IS NOT NULL
""",
            //
            """
SELECT (
    SELECT TOP(1) [p1].[Category]
    FROM [Product] AS [p1]
    WHERE [p].[Category] = [p1].[Category] AND [p1].[Id] > 0
    ORDER BY [p1].[Id])
FROM [Product] AS [p]
GROUP BY [p].[Category]
HAVING (
    SELECT TOP(1) [p0].[Details_Name]
    FROM [Product] AS [p0]
    WHERE [p].[Category] = [p0].[Category] AND [p0].[Id] > 0
    ORDER BY [p0].[Id]) IS NOT NULL
""",
            //
            """
SELECT CASE
    WHEN [p].[SharedCode] IS NULL THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END AS [IsNull], CASE
    WHEN [p].[SharedCode] IS NOT NULL THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END AS [IsSibling], CAST(1 AS bit) AS [IsLabels]
FROM [Product] AS [p]
ORDER BY [p].[Id]
""",
            //
            """
SELECT (
    SELECT TOP(1) [p2].[Category]
    FROM [Product] AS [p2]
    WHERE [p].[Category] = [p2].[Category] AND [p2].[Id] > 0
    ORDER BY [p2].[Id])
FROM [Product] AS [p]
GROUP BY [p].[Category]
HAVING (
    SELECT TOP(1) [p0].[SharedCode]
    FROM [Product] AS [p0]
    WHERE [p].[Category] = [p0].[Category] AND [p0].[Id] > 0
    ORDER BY [p0].[Id]) IS NULL AND (
    SELECT TOP(1) [p1].[SharedCode]
    FROM [Product] AS [p1]
    WHERE [p].[Category] = [p1].[Category] AND [p1].[Id] > 0
    ORDER BY [p1].[Id]) IS NULL
""");
    }

    public override async Task Type_test_on_optional_owned_navigation(bool async)
    {
        await base.Type_test_on_optional_owned_navigation(async);

        AssertSql(
            """
SELECT [p].[Category]
FROM [Product] AS [p]
WHERE [p].[Details_Weight] IS NOT NULL
""",
            //
            """
SELECT [p].[Category]
FROM [Product] AS [p]
WHERE [p].[JsonDetails] IS NOT NULL
""",
            //
            """
SELECT (
    SELECT TOP(1) [p1].[Category]
    FROM [Product] AS [p1]
    WHERE [p].[Category] = [p1].[Category] AND [p1].[Id] > 0
    ORDER BY [p1].[Id])
FROM [Product] AS [p]
GROUP BY [p].[Category]
HAVING (
    SELECT TOP(1) [p0].[Details_Weight]
    FROM [Product] AS [p0]
    WHERE [p].[Category] = [p0].[Category] AND [p0].[Id] > 0
    ORDER BY [p0].[Id]) IS NOT NULL
""",
            //
            """
SELECT (
    SELECT TOP(1) [p1].[Category]
    FROM [Product] AS [p1]
    WHERE [p].[Category] = [p1].[Category] AND [p1].[Id] > 0
    ORDER BY [p1].[Id])
FROM [Product] AS [p]
GROUP BY [p].[Category]
HAVING (
    SELECT TOP(1) [p0].[JsonDetails]
    FROM [Product] AS [p0]
    WHERE [p].[Category] = [p0].[Category] AND [p0].[Id] > 0
    ORDER BY [p0].[Id]) IS NOT NULL
""");
    }

    public override async Task Optional_owned_identified_by_required_json_complex_collection_compared_to_null(bool async)
    {
        await base.Optional_owned_identified_by_required_json_complex_collection_compared_to_null(async);

        AssertSql(
            """
SELECT [p].[Category]
FROM [Product] AS [p]
WHERE [p].[Details_Payloads] IS NOT NULL
""",
            //
            """
SELECT (
    SELECT TOP(1) [p1].[Category]
    FROM [Product] AS [p1]
    WHERE [p].[Category] = [p1].[Category] AND [p1].[Id] > 0
    ORDER BY [p1].[Id])
FROM [Product] AS [p]
GROUP BY [p].[Category]
HAVING (
    SELECT TOP(1) [p0].[Details_Payloads]
    FROM [Product] AS [p0]
    WHERE [p].[Category] = [p0].[Category] AND [p0].[Id] > 0
    ORDER BY [p0].[Id]) IS NOT NULL
""");
    }

    public override async Task Optional_owned_identified_by_optional_json_complex_collection_compared_to_null(bool async)
    {
        await base.Optional_owned_identified_by_optional_json_complex_collection_compared_to_null(async);

        AssertSql(
            """
SELECT [p].[Category]
FROM [Product] AS [p]
WHERE [p].[Details_Payloads] IS NOT NULL
""",
            //
            """
SELECT (
    SELECT TOP(1) [p1].[Category]
    FROM [Product] AS [p1]
    WHERE [p].[Category] = [p1].[Category] AND [p1].[Id] > 0
    ORDER BY [p1].[Id])
FROM [Product] AS [p]
GROUP BY [p].[Category]
HAVING (
    SELECT TOP(1) [p0].[Details_Payloads]
    FROM [Product] AS [p0]
    WHERE [p].[Category] = [p0].[Category] AND [p0].[Id] > 0
    ORDER BY [p0].[Id]) IS NOT NULL
""");
    }

    public override async Task Type_test_on_missing_GroupBy_element(bool async)
    {
        await base.Type_test_on_missing_GroupBy_element(async);

        AssertSql(
            """
SELECT (
    SELECT TOP(1) [p1].[Category]
    FROM [Product] AS [p1]
    WHERE [p].[Category] = [p1].[Category] AND [p1].[Id] < 0
    ORDER BY [p1].[Id])
FROM [Product] AS [p]
GROUP BY [p].[Category]
HAVING (
    SELECT TOP(1) [p0].[Id]
    FROM [Product] AS [p0]
    WHERE [p].[Category] = [p0].[Category] AND [p0].[Id] < 0
    ORDER BY [p0].[Id]) IS NOT NULL
""");
    }

    public override async Task Type_test_on_GroupBy_element_with_owned_type()
    {
        await base.Type_test_on_GroupBy_element_with_owned_type();

        AssertSql(
            """
SELECT CASE
    WHEN EXISTS (
        SELECT 1
        FROM (
            SELECT TOP(1) [d].[Id] AS [Id0]
            FROM [Animal36296] AS [a0]
            LEFT JOIN [Dog36296] AS [d] ON [a0].[Id] = [d].[Id]
            WHERE [a].[Group] = [a0].[Group] AND [a0].[Id] > 0
            ORDER BY [a0].[Id]
        ) AS [s]
        WHERE [s].[Id0] IS NOT NULL) THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END AS [IsDog], (
    SELECT TOP(1) [a1].[Id]
    FROM [Animal36296] AS [a1]
    WHERE [a].[Group] = [a1].[Group] AND [a1].[Id] > 0
    ORDER BY [a1].[Id]) AS [Id]
FROM [Animal36296] AS [a]
GROUP BY [a].[Group]
""",
            //
            """
SELECT (
    SELECT TOP(1) [a1].[Id]
    FROM [Animal36296] AS [a1]
    WHERE [a].[Group] = [a1].[Group] AND [a1].[Id] > 0
    ORDER BY [a1].[Id])
FROM [Animal36296] AS [a]
GROUP BY [a].[Group]
HAVING EXISTS (
    SELECT 1
    FROM (
        SELECT TOP(1) [d].[Id] AS [Id0]
        FROM [Animal36296] AS [a0]
        LEFT JOIN [Dog36296] AS [d] ON [a0].[Id] = [d].[Id]
        WHERE [a].[Group] = [a0].[Group] AND [a0].[Id] > 0
        ORDER BY [a0].[Id]
    ) AS [s]
    WHERE [s].[Id0] IS NOT NULL)
""",
            //
            """
SELECT (
    SELECT TOP(1) [a1].[Id]
    FROM [Animal36296] AS [a1]
    WHERE [a].[Group] = [a1].[Group] AND [a1].[Id] > 0
    ORDER BY [a1].[Id])
FROM [Animal36296] AS [a]
GROUP BY [a].[Group]
HAVING EXISTS (
    SELECT 1
    FROM (
        SELECT TOP(1) [d].[Id] AS [Id0]
        FROM [Animal36296] AS [a0]
        LEFT JOIN [Dog36296] AS [d] ON [a0].[Id] = [d].[Id]
        WHERE [a].[Group] = [a0].[Group] AND [a0].[Id] > 0
        ORDER BY [a0].[Id]
    ) AS [s]
    WHERE [s].[Id0] IS NOT NULL)
""",
            //
            """
SELECT [s2].[Id], [s2].[Group], [s2].[Discriminator], [s2].[Tag_Name]
FROM (
    SELECT TOP(2) [a].[Group]
    FROM [Animal36296] AS [a]
    GROUP BY [a].[Group]
    HAVING EXISTS (
        SELECT 1
        FROM (
            SELECT TOP(1) [d0].[Id] AS [Id0]
            FROM [Animal36296] AS [a1]
            LEFT JOIN [Dog36296] AS [d0] ON [a1].[Id] = [d0].[Id]
            WHERE [a].[Group] = [a1].[Group] AND [a1].[Id] > 0
            ORDER BY [a1].[Id]
        ) AS [s]
        WHERE [s].[Id0] IS NOT NULL)
) AS [s0]
LEFT JOIN (
    SELECT [s1].[Id], [s1].[Group], [s1].[Discriminator], [s1].[Tag_Name]
    FROM (
        SELECT [a0].[Id], [a0].[Group], CASE
            WHEN [d].[Id] IS NOT NULL THEN N'Dog36296'
        END AS [Discriminator], [a0].[Tag_Name], ROW_NUMBER() OVER(PARTITION BY [a0].[Group] ORDER BY [a0].[Id]) AS [row]
        FROM [Animal36296] AS [a0]
        LEFT JOIN [Dog36296] AS [d] ON [a0].[Id] = [d].[Id]
        WHERE [a0].[Id] > 0
    ) AS [s1]
    WHERE [s1].[row] <= 1
) AS [s2] ON [s0].[Group] = [s2].[Group]
""");
    }

    // The function is called on the column itself, and only matches when the owned type is present. Full-text search isn't available on
    // every test server, so only the translation is checked.
    [Fact]
    public virtual async Task Full_text_search_on_optional_owned_property_sharing_column()
    {
        var contextFactory = await InitializeNonSharedTest<SiblingOwnedPresenceContext36296>();
        using var context = contextFactory.CreateDbContext();
        var products = context.Set<SiblingOwnedPresenceContext36296.Product>();

        Assert.Equal(
            """
SELECT [p].[Id]
FROM [Product] AS [p]
WHERE ([p].[Details_Name] IS NOT NULL AND CONTAINS([p].[SharedCode], N'a')) OR [p].[Details_Name] IS NULL OR NOT (FREETEXT([p].[SharedCode], N'b'))
""",
            products
                .Where(e => EF.Functions.Contains(e.Details!.Code!, "a") || !EF.Functions.FreeText(e.Details!.Code!, "b"))
                .Select(e => e.Id)
                .ToQueryString(),
            ignoreLineEndingDifferences: true);

        Assert.EndsWith(
            "FROM FREETEXTTABLE([Product], [SharedCode], @p) AS [f]",
            products.FreeTextTable<SiblingOwnedPresenceContext36296.Product, int>("a", e => e.Details!.Code!).ToQueryString());
    }

    public override async Task Type_test_for_only_concrete_TPC_type_on_missing_GroupBy_element(bool async)
    {
        await base.Type_test_for_only_concrete_TPC_type_on_missing_GroupBy_element(async);

        AssertSql(
            """
SELECT (
    SELECT TOP(1) [s1].[Category]
    FROM [SpecialProduct] AS [s1]
    WHERE [s].[Category] = [s1].[Category] AND [s1].[Id] = 1
    ORDER BY [s1].[Id])
FROM [SpecialProduct] AS [s]
GROUP BY [s].[Category]
HAVING (
    SELECT TOP(1) [s0].[Id]
    FROM [SpecialProduct] AS [s0]
    WHERE [s].[Category] = [s0].[Category] AND [s0].[Id] = 1
    ORDER BY [s0].[Id]) IS NOT NULL
""");
    }

    public override async Task Key_of_optional_owned_json_navigation(bool async)
    {
        await base.Key_of_optional_owned_json_navigation(async);

        AssertSql(
            """
SELECT [p].[Category]
FROM [Product] AS [p]
WHERE CASE
    WHEN [p].[JsonDetails] IS NOT NULL THEN [p].[Id]
END IS NOT NULL
""",
            //
            """
SELECT [p].[Category]
FROM [Product] AS [p]
WHERE CASE
    WHEN [p].[JsonDetails] IS NOT NULL THEN [p].[Id]
END IS NULL
""",
            //
            """
SELECT [p].[Category]
FROM [Product] AS [p]
WHERE CASE
    WHEN [p].[JsonDetails] IS NOT NULL THEN [p].[Id]
END IS NOT NULL
""",
            //
            """
SELECT (
    SELECT TOP(1) [p1].[Category]
    FROM [Product] AS [p1]
    WHERE [p].[Category] = [p1].[Category] AND [p1].[Id] > 0
    ORDER BY [p1].[Id])
FROM [Product] AS [p]
GROUP BY [p].[Category]
HAVING (
    SELECT TOP(1) CASE
        WHEN [p0].[JsonDetails] IS NOT NULL THEN [p0].[Id]
    END
    FROM [Product] AS [p0]
    WHERE [p].[Category] = [p0].[Category] AND [p0].[Id] > 0
    ORDER BY [p0].[Id]) IS NOT NULL
""",
            //
            """
SELECT (
    SELECT TOP(1) [p1].[Category]
    FROM [Product] AS [p1]
    WHERE [p].[Category] = [p1].[Category] AND [p1].[Id] > 0
    ORDER BY [p1].[Id])
FROM [Product] AS [p]
GROUP BY [p].[Category]
HAVING (
    SELECT TOP(1) CASE
        WHEN [p0].[JsonDetails] IS NOT NULL THEN [p0].[Id]
    END
    FROM [Product] AS [p0]
    WHERE [p].[Category] = [p0].[Category] AND [p0].[Id] > 0
    ORDER BY [p0].[Id]) IS NULL
""",
            //
            """
SELECT (
    SELECT TOP(1) [p1].[Category]
    FROM [Product] AS [p1]
    WHERE [p].[Category] = [p1].[Category] AND [p1].[Id] > 0
    ORDER BY [p1].[Id])
FROM [Product] AS [p]
GROUP BY [p].[Category]
HAVING (
    SELECT TOP(1) CASE
        WHEN [p0].[JsonDetails] IS NOT NULL THEN [p0].[Id]
    END
    FROM [Product] AS [p0]
    WHERE [p].[Category] = [p0].[Category] AND [p0].[Id] > 0
    ORDER BY [p0].[Id]) IS NOT NULL
""");
    }

    public override async Task Type_test_on_filtered_owned_json_collection_element(bool async)
    {
        await base.Type_test_on_filtered_owned_json_collection_element(async);

        AssertSql(
            """
SELECT [r].[ItemIndex]
FROM [Row] AS [r]
WHERE EXISTS (
    SELECT 1
    FROM OPENJSON([r].[Items], '$') WITH ([Child] nvarchar(max) '$.Child' AS JSON) AS [i]
    WHERE CAST(JSON_VALUE([i].[Child], '$.Value') AS int) > 2)
""");
    }

    public override async Task Type_test_on_keyless_result_of_DefaultIfEmpty(bool async)
    {
        await base.Type_test_on_keyless_result_of_DefaultIfEmpty(async);

        AssertSql(
            """
SELECT [k].[Value]
FROM (
    SELECT 1 AS empty
) AS [e]
LEFT JOIN [KeylessRows] AS [k] ON 1 = 1
""");
    }

    public override async Task Optional_owned_identified_by_required_json_complex_property_compared_to_null(bool async)
    {
        await base.Optional_owned_identified_by_required_json_complex_property_compared_to_null(async);

        AssertSql(
            """
SELECT [p].[Category]
FROM [Product] AS [p]
WHERE [p].[Details_Payload] IS NOT NULL
""",
            //
            """
SELECT (
    SELECT TOP(1) [p1].[Category]
    FROM [Product] AS [p1]
    WHERE [p].[Category] = [p1].[Category] AND [p1].[Id] > 0
    ORDER BY [p1].[Id])
FROM [Product] AS [p]
GROUP BY [p].[Category]
HAVING (
    SELECT TOP(1) [p0].[Details_Payload]
    FROM [Product] AS [p0]
    WHERE [p].[Category] = [p0].[Category] AND [p0].[Id] > 0
    ORDER BY [p0].[Id]) IS NOT NULL
""",
            //
            """
SELECT (
    SELECT TOP(1) [p1].[Category]
    FROM [Product] AS [p1]
    WHERE [p].[Category] = [p1].[Category] AND [p1].[Id] > 0
    ORDER BY [p1].[Id])
FROM [Product] AS [p]
GROUP BY [p].[Category]
HAVING (
    SELECT TOP(1) [p0].[Details_Payload]
    FROM [Product] AS [p0]
    WHERE [p].[Category] = [p0].[Category] AND [p0].[Id] > 0
    ORDER BY [p0].[Id]) IS NOT NULL
""");
    }

    public override async Task Where_on_owned_json_collection_element_indexed_by_column_on_GroupBy_element(bool async)
    {
        await base.Where_on_owned_json_collection_element_indexed_by_column_on_GroupBy_element(async);

        AssertSql(
            """
SELECT COUNT(*)
FROM (
    SELECT 1 AS empty
    FROM [Row] AS [r]
    GROUP BY [r].[Category]
    HAVING (
        SELECT TOP(1) CAST(JSON_VALUE([r0].[Items], '$[' + CAST([r0].[ItemIndex] AS nvarchar(max)) + '].Child.Value') AS int)
        FROM [Row] AS [r0]
        WHERE [r].[Category] = [r0].[Category]
        ORDER BY [r0].[Id]) = 2
) AS [r1]
""");
    }

    public override async Task Owned_collection_select_many_without_result_selector(bool async)
    {
        await base.Owned_collection_select_many_without_result_selector(async);
        AssertSql(
            """
SELECT [v0].[Id], [v0].[PrintMargin_Foo], [v0].[Id0], [v0].[DocumentTestId], [v0].[Number]
FROM [DocumentTest] AS [d]
CROSS APPLY (
    SELECT [d].[Id], [v].[Id] AS [Id0], [v].[DocumentTestId], [v].[Number], [d].[PrintMargin_Foo]
    FROM [VersionTest] AS [v]
    WHERE [d].[Id] = [v].[DocumentTestId]
) AS [v0]
""");
    }

    public override async Task Owned_collection_select_many_with_result_selector(bool async)
    {
        await base.Owned_collection_select_many_with_result_selector(async);
        AssertSql(
            """
SELECT [d].[Id], [d].[PrintMargin_Foo], [v].[Id], [v].[DocumentTestId], [v].[Number]
FROM [DocumentTest] AS [d]
INNER JOIN [VersionTest] AS [v] ON [d].[Id] = [v].[DocumentTestId]
""");
    }

    public override async Task Owned_collection_select_many_without_result_selector_owned_in_separate_table(bool async)
    {
        await base.Owned_collection_select_many_without_result_selector_owned_in_separate_table(async);
        AssertSql(
            """
SELECT [v0].[Id], [p].[DocumentTestId], [p].[Foo], [v0].[Id0], [v0].[DocumentTestId], [v0].[Number]
FROM [DocumentTest] AS [d]
CROSS APPLY (
    SELECT [d].[Id], [v].[Id] AS [Id0], [v].[DocumentTestId], [v].[Number]
    FROM [VersionTest] AS [v]
    WHERE [d].[Id] = [v].[DocumentTestId]
) AS [v0]
LEFT JOIN [PrintMargins] AS [p] ON [d].[Id] = [p].[DocumentTestId]
""");
    }

    public override async Task Owned_entity_where_after_include(bool async)
    {
        await base.Owned_entity_where_after_include(async);
        AssertSql(
            """
SELECT [b].[Id], [b].[BaseEntityProperty], [b].[Information_Boolean], [b].[Information_NavId], [n].[Id]
FROM [BaseMyClass] AS [b]
LEFT JOIN [Nav] AS [n] ON [b].[Information_NavId] = [n].[Id]
WHERE [b].[Id] = 1 AND [b].[Information_Boolean] = CAST(1 AS bit)
""");
    }

    public override async Task Owned_entity_where_before_include(bool async)
    {
        await base.Owned_entity_where_before_include(async);
        AssertSql(
            """
SELECT [b].[Id], [b].[BaseEntityProperty], [b].[Information_Boolean], [b].[Information_NavId], [n].[Id]
FROM [BaseMyClass] AS [b]
LEFT JOIN [Nav] AS [n] ON [b].[Information_NavId] = [n].[Id]
WHERE [b].[Id] = 1 AND [b].[Information_Boolean] = CAST(1 AS bit)
""");
    }

    public override async Task Update_complex_property_of_owned_reference()
    {
        await base.Update_complex_property_of_owned_reference();

        AssertSql(
            """
@p2='1'
@p0='Melbourne' (Nullable = false) (Size = 4000)
@p1='Oz' (Nullable = false) (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [Owners] SET [Owned_Address_City] = @p0, [Owned_Address_Country_Name] = @p1
OUTPUT 1
WHERE [Id] = @p2;
""",
            //
            """
SELECT TOP(2) [o].[Id], [o].[Name], [o].[Owned_Name], [o].[Owned_Address_City], [o].[Owned_Address_Street], [o].[Owned_Address_Country_Code], [o].[Owned_Address_Country_Name]
FROM [Owners] AS [o]
WHERE [o].[Id] = 1
""");
    }

    public override async Task Update_complex_property_of_owned_collection_element()
    {
        await base.Update_complex_property_of_owned_collection_element();

        AssertSql(
            """
@p1='Owned1b' (Nullable = false) (Size = 450)
@p2='1'
@p0='Fremantle' (Nullable = false) (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [Owned] SET [Address_City] = @p0
OUTPUT 1
WHERE [Name] = @p1 AND [OwnerId] = @p2;
""",
            //
            """
SELECT [o1].[Id], [o1].[Name], [o0].[OwnerId], [o0].[Name], [o0].[Address_City], [o0].[Address_Street], [o0].[Address_Country_Code], [o0].[Address_Country_Name]
FROM (
    SELECT TOP(2) [o].[Id], [o].[Name]
    FROM [Owners] AS [o]
    WHERE [o].[Id] = 1
) AS [o1]
LEFT JOIN [Owned] AS [o0] ON [o1].[Id] = [o0].[OwnerId]
ORDER BY [o1].[Id], [o0].[OwnerId], [o0].[Name]
""");
    }

    public override async Task Replace_complex_property_of_owned_reference()
    {
        await base.Replace_complex_property_of_owned_reference();

        AssertSql(
            """
@p2='1'
@p0='Brisbane' (Nullable = false) (Size = 4000)
@p1='5 Queen St' (Nullable = false) (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [Owners] SET [Owned_Address_City] = @p0, [Owned_Address_Street] = @p1
OUTPUT 1
WHERE [Id] = @p2;
""",
            //
            """
SELECT TOP(2) [o].[Id], [o].[Name], [o].[Owned_Name], [o].[Owned_Address_City], [o].[Owned_Address_Street], [o].[Owned_Address_Country_Code], [o].[Owned_Address_Country_Name]
FROM [Owners] AS [o]
WHERE [o].[Id] = 1
""");
    }

    public override async Task Replace_owned_reference_with_complex_property()
    {
        await base.Replace_owned_reference_with_complex_property();

        AssertSql(
            """
@p3='1'
@p0='Owned1New' (Nullable = false) (Size = 4000)
@p1='Brisbane' (Nullable = false) (Size = 4000)
@p2='5 Queen St' (Nullable = false) (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [Owners] SET [Owned_Name] = @p0, [Owned_Address_City] = @p1, [Owned_Address_Street] = @p2
OUTPUT 1
WHERE [Id] = @p3;
""",
            //
            """
SELECT TOP(2) [o].[Id], [o].[Name], [o].[Owned_Name], [o].[Owned_Address_City], [o].[Owned_Address_Street], [o].[Owned_Address_Country_Code], [o].[Owned_Address_Country_Name]
FROM [Owners] AS [o]
WHERE [o].[Id] = 1
""");
    }

    public override async Task Delete_owner_with_owned_complex_property()
    {
        await base.Delete_owner_with_owned_complex_property();

        AssertSql(
            """
@p0='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
DELETE FROM [Owners]
OUTPUT 1
WHERE [Id] = @p0;
""",
            //
            """
SELECT TOP(2) [o].[Id], [o].[Name], [o].[Owned_Name], [o].[Owned_Address_City], [o].[Owned_Address_Street], [o].[Owned_Address_Country_Code], [o].[Owned_Address_Country_Name]
FROM [Owners] AS [o]
""");
    }

    public override async Task Owned_reference_separate_table()
    {
        await base.Owned_reference_separate_table();

        AssertSql(
            """
SELECT [o].[Id], [o].[Name], [o0].[OwnerId], [o0].[Name], [o0].[Address_City], [o0].[Address_Street], [o0].[Address_Country_Code], [o0].[Address_Country_Name]
FROM [Owners] AS [o]
LEFT JOIN [Owned] AS [o0] ON [o].[Id] = [o0].[OwnerId]
ORDER BY [o].[Id]
""");
    }

    public override async Task Owned_reference_separate_table_with_key_on_complex_property()
    {
        await base.Owned_reference_separate_table_with_key_on_complex_property();

        AssertSql(
            """
SELECT [o].[Id], [o].[Name], [o0].[Name], [o0].[OwnerId], [o0].[Address_City], [o0].[Address_Street], [o0].[Address_Country_Code], [o0].[Address_Country_Name]
FROM [Owners] AS [o]
LEFT JOIN [Owned] AS [o0] ON [o].[Id] = [o0].[OwnerId]
ORDER BY [o].[Id]
""");
    }

    public override async Task Owned_reference_separate_table_with_key_on_complex_property_and_nested_owned_reference()
    {
        await base.Owned_reference_separate_table_with_key_on_complex_property_and_nested_owned_reference();

        AssertSql(
            """
SELECT TOP(2) [o].[Id], [o0].[OwnerOfNestedId], [o0].[Address_City], [o0].[Address_Street], [o0].[Address_Country_Code], [o0].[Address_Country_Name], [o0].[City_Name]
FROM [OwnerOfNested] AS [o]
LEFT JOIN [Owned] AS [o0] ON [o].[Id] = [o0].[OwnerOfNestedId]
""");
    }

    public override async Task Owned_reference_with_key_on_nested_complex_property_equals_parameter()
    {
        await base.Owned_reference_with_key_on_nested_complex_property_equals_parameter();

        AssertSql(
            """
@entity_equality_owned_Address_Country_Code='DE' (Size = 450)

SELECT TOP(2) [o].[Id], [o].[Name], [o0].[Name], [o0].[OwnerId], [o0].[Address_City], [o0].[Address_Street], [o0].[Address_Country_Code], [o0].[Address_Country_Name]
FROM [Owners] AS [o]
LEFT JOIN [Owned] AS [o0] ON [o].[Id] = [o0].[OwnerId]
WHERE [o0].[Address_Country_Code] = @entity_equality_owned_Address_Country_Code
""");
    }

    public override async Task Owned_reference_with_key_on_nested_complex_property_in_local_collection()
    {
        await base.Owned_reference_with_key_on_nested_complex_property_in_local_collection();

        AssertSql(
            """
@entity_equality_owned_Code1='DE' (Size = 450)

SELECT TOP(2) [o].[Id], [o].[Name], [o0].[Name], [o0].[OwnerId], [o0].[Address_City], [o0].[Address_Street], [o0].[Address_Country_Code], [o0].[Address_Country_Name]
FROM [Owners] AS [o]
LEFT JOIN [Owned] AS [o0] ON [o].[Id] = [o0].[OwnerId]
WHERE [o0].[Address_Country_Code] = @entity_equality_owned_Code1
""");
    }

    public override async Task Owned_reference_json()
    {
        await base.Owned_reference_json();

        AssertSql(
            """
SELECT [o].[Id], [o].[Name], [o].[Owned]
FROM [Owners] AS [o]
ORDER BY [o].[Id]
""");
    }

    public override async Task Update_complex_property_of_owned_reference_separate_table()
    {
        await base.Update_complex_property_of_owned_reference_separate_table();

        AssertSql(
            """
@p2='1'
@p0='Melbourne' (Nullable = false) (Size = 4000)
@p1='Oz' (Nullable = false) (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [Owned] SET [Address_City] = @p0, [Address_Country_Name] = @p1
OUTPUT 1
WHERE [OwnerId] = @p2;
""",
            //
            """
SELECT TOP(2) [o].[Id], [o].[Name], [o0].[OwnerId], [o0].[Name], [o0].[Address_City], [o0].[Address_Street], [o0].[Address_Country_Code], [o0].[Address_Country_Name]
FROM [Owners] AS [o]
LEFT JOIN [Owned] AS [o0] ON [o].[Id] = [o0].[OwnerId]
WHERE [o].[Id] = 1
""");
    }

    public override async Task Update_json_complex_property_of_owned_reference()
    {
        await base.Update_json_complex_property_of_owned_reference();

        AssertSql(
            """
@p0='{"City":"Melbourne","Street":"1 Main St","Country":{"Code":"AU","Name":"Australia"}}' (Nullable = false) (Size = 4000)
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [Owners] SET [Owned_Address] = @p0
OUTPUT 1
WHERE [Id] = @p1;
""",
            //
            """
SELECT TOP(2) [o].[Id], [o].[Name], [o].[Owned_Name], [o].[Owned_Address]
FROM [Owners] AS [o]
WHERE [o].[Id] = 1
""");
    }

    public override async Task Update_complex_property_of_json_owned_reference()
    {
        await base.Update_complex_property_of_json_owned_reference();

        AssertSql(
            """
@p0='Melbourne' (Nullable = false) (Size = 4000)
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [Owners] SET [Owned] = JSON_MODIFY([Owned], 'strict $.Address.City', @p0)
OUTPUT 1
WHERE [Id] = @p1;
""",
            //
            """
SELECT TOP(2) [o].[Id], [o].[Name], [o].[Owned]
FROM [Owners] AS [o]
WHERE [o].[Id] = 1
""");
    }

    public override async Task Update_complex_properties_of_json_owned_reference()
    {
        await base.Update_complex_properties_of_json_owned_reference();

        AssertSql(
            """
@p0='{"Name":"Owned1","Address":{"City":"Melbourne","Street":"1 Main St","Country":{"Code":"AU","Name":"Oz"}}}' (Nullable = false) (Size = 4000)
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [Owners] SET [Owned] = @p0
OUTPUT 1
WHERE [Id] = @p1;
""",
            //
            """
SELECT TOP(2) [o].[Id], [o].[Name], [o].[Owned]
FROM [Owners] AS [o]
WHERE [o].[Id] = 1
""");
    }

    public override async Task Update_complex_property_and_nested_owned_reference_with_same_json_name()
    {
        await base.Update_complex_property_and_nested_owned_reference_with_same_json_name();

        AssertSql(
            """
@p0='{"Address":{"City":"Melbourne","Street":"1 Main St","Country":{"Code":"AU","Name":"Australia"}},"City":{"Name":"Brisbane"}}' (Nullable = false) (Size = 4000)
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [OwnerOfNested] SET [Owned] = @p0
OUTPUT 1
WHERE [Id] = @p1;
""",
            //
            """
SELECT TOP(2) [o].[Id], [o].[Owned]
FROM [OwnerOfNested] AS [o]
""");
    }

    public override async Task Update_complex_property_and_nested_owned_reference_with_same_configured_json_name()
    {
        await base.Update_complex_property_and_nested_owned_reference_with_same_configured_json_name();

        AssertSql(
            """
@p0='{"Address":{"Place":"Melbourne","Street":"1 Main St","Country":{"Code":"AU","Name":"Australia"}},"Place":{"Name":"Brisbane"}}' (Nullable = false) (Size = 4000)
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [OwnerOfNested] SET [Owned] = @p0
OUTPUT 1
WHERE [Id] = @p1;
""",
            //
            """
SELECT TOP(2) [o].[Id], [o].[Owned]
FROM [OwnerOfNested] AS [o]
""");
    }

    public override async Task Complex_property_of_owned_reference_after_pushdown()
    {
        await base.Complex_property_of_owned_reference_after_pushdown();

        AssertSql(
            """
@p='5'

SELECT [o0].[Id], [o0].[Name], [o0].[Owned_Name], [o0].[Owned_Address_City], [o0].[Owned_Address_Street], [o0].[Owned_Address_Country_Code], [o0].[Owned_Address_Country_Name]
FROM (
    SELECT TOP(@p) [o].[Id], [o].[Name], [o].[Owned_Name], [o].[Owned_Address_City], [o].[Owned_Address_Street], [o].[Owned_Address_Country_Code], [o].[Owned_Address_Country_Name]
    FROM [Owners] AS [o]
    WHERE [o].[Owned_Name] <> N'X'
    ORDER BY [o].[Id]
) AS [o0]
WHERE [o0].[Owned_Address_City] = N'Berlin'
ORDER BY [o0].[Id]
""");
    }

    public override async Task Filter_on_json_complex_property_of_owned_reference_in_left_joined_subquery()
    {
        await base.Filter_on_json_complex_property_of_owned_reference_in_left_joined_subquery();

        AssertSql(
            """
@p='5'

SELECT [o].[Id]
FROM [Owners] AS [o]
LEFT JOIN (
    SELECT TOP(@p) [o0].[Id], [o0].[Owned_Address] AS [c]
    FROM [Owners] AS [o0]
    ORDER BY [o0].[Id]
) AS [o1] ON [o].[Id] + 1 = [o1].[Id]
WHERE JSON_VALUE([o1].[c], '$.City') <> N'Berlin' OR JSON_VALUE([o1].[c], '$.City') IS NULL
""");
    }

    public override async Task Nested_complex_property_of_optional_owned_reference_after_pushdown()
    {
        await base.Nested_complex_property_of_optional_owned_reference_after_pushdown();

        AssertSql(
            """
@p='5'

SELECT [o0].[Holder_Address_Country_Name]
FROM (
    SELECT TOP(@p) [o].[Id], [o].[Holder_Address_Country_Name]
    FROM [OwnerOfOptional] AS [o]
    ORDER BY [o].[Id]
) AS [o0]
WHERE [o0].[Id] > 0
ORDER BY [o0].[Id]
""",
            //
            """
@p='5'

SELECT [o1].[Holder_Address_Country_Code]
FROM (
    SELECT DISTINCT [o0].[Id], [o0].[Holder_Note], [o0].[Holder_Address_City], [o0].[Holder_Address_Street], [o0].[Holder_Address_Country_Code], [o0].[Holder_Address_Country_Name]
    FROM (
        SELECT TOP(@p) [o].[Id], [o].[Holder_Note], [o].[Holder_Address_City], [o].[Holder_Address_Street], [o].[Holder_Address_Country_Code], [o].[Holder_Address_Country_Name]
        FROM [OwnerOfOptional] AS [o]
        ORDER BY [o].[Id]
    ) AS [o0]
    WHERE [o0].[Holder_Address_Country_Code] <> N'DE' OR [o0].[Holder_Address_Country_Code] IS NULL
) AS [o1]
ORDER BY [o1].[Id]
""");
    }

    public override async Task Remove_optional_owned_reference_with_json_complex_property()
    {
        await base.Remove_optional_owned_reference_with_json_complex_property();

        AssertSql(
            """
@p0=NULL (Size = 4000)
@p2='1'
@p1=NULL (Size = 4000)
@p3='3'

SET NOCOUNT ON;
UPDATE [OwnerOfOptional] SET [Holder_Address] = @p0, [Holder_Note] = @p1
OUTPUT 1
WHERE [Id] = @p2;
INSERT INTO [OwnerOfOptional] ([Id])
VALUES (@p3);
""",
            //
            """
SELECT [o].[Holder_Address]
FROM [OwnerOfOptional] AS [o]
ORDER BY [o].[Id]
""");
    }

    public override async Task Update_scalar_and_complex_collection_of_json_owned_reference()
    {
        await base.Update_scalar_and_complex_collection_of_json_owned_reference();

        AssertSql(
            """
@p0='{"Tag":{"Code":"A","Id":1,"Label":"Uno","RelatedIds":"5,6"},"Tags":[{"Code":"A","Id":10,"Label":"Ten","RelatedIds":""},{"Code":"E","Id":11,"Label":"Eleven","RelatedIds":""}]}' (Nullable = false) (Size = 4000)
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [OwnerWithTag] SET [Owned] = @p0
OUTPUT 1
WHERE [Id] = @p1;
""",
            //
            """
SELECT TOP(2) [o].[Id], [o].[Owned]
FROM [OwnerWithTag] AS [o]
WHERE [o].[Id] = 1
""");
    }

    public override async Task Set_nullable_complex_property_of_json_owned_reference()
    {
        await base.Set_nullable_complex_property_of_json_owned_reference();

        AssertSql(
            """
@p0='{"Name":"Owned","Outer":{"Inner":{"Flag":true,"Value":"New"}}}' (Nullable = false) (Size = 4000)
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [OwnerOfNullableComplex] SET [Owned] = @p0
OUTPUT 1
WHERE [Id] = @p1;
""",
            //
            """
SELECT TOP(2) [o].[Id], [o].[Owned]
FROM [OwnerOfNullableComplex] AS [o]
""");
    }

    public override async Task Clear_nullable_complex_property_of_json_owned_reference()
    {
        await base.Clear_nullable_complex_property_of_json_owned_reference();

        AssertSql(
            """
@p0='{"Name":"Owned","Outer":null}' (Nullable = false) (Size = 4000)
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [OwnerOfNullableComplex] SET [Owned] = @p0
OUTPUT 1
WHERE [Id] = @p1;
""",
            //
            """
SELECT TOP(2) [o].[Id], [o].[Owned]
FROM [OwnerOfNullableComplex] AS [o]
""");
    }

    public override async Task Update_property_in_nullable_complex_property_of_json_owned_reference()
    {
        await base.Update_property_in_nullable_complex_property_of_json_owned_reference();

        AssertSql(
            """
@p0='New' (Nullable = false) (Size = 4000)
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [OwnerOfNullableComplex] SET [Owned] = JSON_MODIFY([Owned], 'strict $.Outer.Inner.Value', @p0)
OUTPUT 1
WHERE [Id] = @p1;
""",
            //
            """
SELECT TOP(2) [o].[Id], [o].[Owned]
FROM [OwnerOfNullableComplex] AS [o]
""");
    }

    public override async Task Clear_nullable_bool_in_nullable_complex_property_of_json_owned_reference()
    {
        await base.Clear_nullable_bool_in_nullable_complex_property_of_json_owned_reference();

        AssertSql(
            """
@p0=NULL (Nullable = false) (Size = 4000)
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [OwnerOfNullableComplex] SET [Owned] = JSON_MODIFY([Owned], 'strict $.Outer.Inner.Flag', @p0)
OUTPUT 1
WHERE [Id] = @p1;
""",
            //
            """
SELECT TOP(2) [o].[Id], [o].[Owned]
FROM [OwnerOfNullableComplex] AS [o]
""");
    }

    public override async Task Value_converter_in_complex_type_on_json_owned_reference()
    {
        await base.Value_converter_in_complex_type_on_json_owned_reference();

        AssertSql(
            """
@p0='{"Tag":{"Code":"A","Id":3,"Label":"One","RelatedIds":[5,6,7]},"Tags":[{"Code":"A","Id":30,"Label":"Ten","RelatedIds":[]}]}' (Nullable = false) (Size = 4000)
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [OwnerWithTag] SET [Owned] = @p0
OUTPUT 1
WHERE [Id] = @p1;
""",
            //
            """
SELECT TOP(2) [o].[Id], [o].[Owned]
FROM [OwnerWithTag] AS [o]
WHERE CAST(JSON_VALUE([o].[Owned], '$.Tag.Id') AS int) = 3
""");
    }

    public override async Task Value_converter_in_json_complex_type_on_owned_reference()
    {
        await base.Value_converter_in_json_complex_type_on_owned_reference();

        AssertSql(
            """
@p0='{"Code":"A","Id":3,"Label":"One","RelatedIds":[5,6,7]}' (Nullable = false) (Size = 4000)
@p1='[{"Code":"A","Id":30,"Label":"Ten","RelatedIds":[]}]' (Nullable = false) (Size = 4000)
@p2='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [OwnerWithTag] SET [Owned_Tag] = @p0, [Owned_Tags] = @p1
OUTPUT 1
WHERE [Id] = @p2;
""",
            //
            """
SELECT TOP(2) [o].[Id], [o].[Owned_Tag], [o].[Owned_Tags]
FROM [OwnerWithTag] AS [o]
WHERE CAST(JSON_VALUE([o].[Owned_Tag], '$.Id') AS int) = 3
""");
    }

    public override async Task Value_comparer_in_complex_type_on_json_owned_reference()
    {
        await base.Value_comparer_in_complex_type_on_json_owned_reference();

        AssertSql(
            """
SELECT TOP(2) [o].[Id], [o].[Owned]
FROM [OwnerWithTag] AS [o]
WHERE [o].[Id] = 1
""",
            //
            """
@p0='5,6,7' (Nullable = false) (Size = 4000)
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [OwnerWithTag] SET [Owned] = JSON_MODIFY([Owned], 'strict $.Tag.RelatedIds', @p0)
OUTPUT 1
WHERE [Id] = @p1;
""",
            //
            """
SELECT TOP(2) [o].[Id], [o].[Owned]
FROM [OwnerWithTag] AS [o]
WHERE [o].[Id] = 1
""");
    }

    public override async Task Value_comparer_in_json_complex_type_on_owned_reference()
    {
        await base.Value_comparer_in_json_complex_type_on_owned_reference();

        AssertSql(
            """
SELECT TOP(2) [o].[Id], [o].[Owned_Tag], [o].[Owned_Tags]
FROM [OwnerWithTag] AS [o]
WHERE [o].[Id] = 1
""",
            //
            """
@p0='{"Code":"A","Id":1,"Label":"One","RelatedIds":"5,6,7"}' (Nullable = false) (Size = 4000)
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [OwnerWithTag] SET [Owned_Tag] = @p0
OUTPUT 1
WHERE [Id] = @p1;
""",
            //
            """
SELECT TOP(2) [o].[Id], [o].[Owned_Tag], [o].[Owned_Tags]
FROM [OwnerWithTag] AS [o]
WHERE [o].[Id] = 1
""");
    }

    public override async Task Json_value_reader_writer_in_complex_type_on_json_owned_reference()
    {
        await base.Json_value_reader_writer_in_complex_type_on_json_owned_reference();

        AssertSql(
            """
@p0='#C' (Nullable = false) (Size = 4000)
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [OwnerWithTag] SET [Owned] = JSON_MODIFY([Owned], 'strict $.Tag.Code', @p0)
OUTPUT 1
WHERE [Id] = @p1;
""",
            //
            """
SELECT TOP(2) [o].[Id], [o].[Owned]
FROM [OwnerWithTag] AS [o]
WHERE [o].[Id] = 1
""");
    }

    public override async Task Json_value_reader_writer_in_json_complex_type_on_owned_reference()
    {
        await base.Json_value_reader_writer_in_json_complex_type_on_owned_reference();

        AssertSql(
            """
@p0='{"Code":"#C","Id":1,"Label":"One","RelatedIds":"5,6"}' (Nullable = false) (Size = 4000)
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [OwnerWithTag] SET [Owned_Tag] = @p0
OUTPUT 1
WHERE [Id] = @p1;
""",
            //
            """
SELECT TOP(2) [o].[Id], [o].[Owned_Tag], [o].[Owned_Tags]
FROM [OwnerWithTag] AS [o]
WHERE [o].[Id] = 1
""");
    }

    public override async Task Delete_owner_with_owned_complex_property_separate_table()
    {
        await base.Delete_owner_with_owned_complex_property_separate_table();

        AssertSql(
            """
@p0='1'
@p1='1'

SET NOCOUNT ON;
DELETE FROM [Owned]
OUTPUT 1
WHERE [OwnerId] = @p0;
DELETE FROM [Owners]
OUTPUT 1
WHERE [Id] = @p1;
""",
            //
            """
SELECT TOP(2) [o].[Id], [o].[Name], [o0].[OwnerId], [o0].[Name], [o0].[Address_City], [o0].[Address_Street], [o0].[Address_Country_Code], [o0].[Address_Country_Name]
FROM [Owners] AS [o]
LEFT JOIN [Owned] AS [o0] ON [o].[Id] = [o0].[OwnerId]
""");
    }
}
