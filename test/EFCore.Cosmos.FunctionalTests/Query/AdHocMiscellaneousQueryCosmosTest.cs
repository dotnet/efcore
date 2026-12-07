// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel.DataAnnotations.Schema;
using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.Cosmos.Storage.Internal;
using Microsoft.EntityFrameworkCore.Storage.Json;

namespace Microsoft.EntityFrameworkCore.Query;

public class AdHocMiscellaneousQueryCosmosTest(NonSharedFixture fixture) : NonSharedModelTestBase(fixture), IClassFixture<NonSharedFixture>
{
    #region 21006

    [Fact]
    public virtual async Task Project_all_types_entity_with_missing_scalars()
    {
        var contextFactory = await InitializeNonSharedTest<JsonContext21006>(
            onModelCreating: OnModelCreating21006,
            seed: Seed21006);

        await using var context = contextFactory.CreateDbContext();

        var query = context.Set<JsonContext21006.Entity>();

        var result = await query.ToListAsync();
    }

    public void OnModelCreating21006(ModelBuilder modelBuilder)
        => modelBuilder.Entity<JsonContext21006.Entity>(b =>
        {
            b.Property(x => x.Id).ValueGeneratedNever();
            b.ToContainer("Entities");
            b.Property(x => x.TestDecimal).HasPrecision(18, 3);
            b.OwnsOne(
                x => x.Reference, bb =>
                {
                    bb.Property(x => x.TestDecimal).HasPrecision(18, 3);
                    bb.Property(x => x.TestEnumWithIntConverter).HasConversion<int>();
                });
        });

    protected async Task Seed21006(JsonContext21006 context)
    {
        var wrapper = (CosmosClientWrapper)context.GetService<ICosmosClientWrapper>();
        var singletonWrapper = context.GetService<ISingletonCosmosClientWrapper>();
        var entitiesContainer = singletonWrapper.Client.GetContainer(context.Database.GetCosmosDatabaseId(), containerId: "Entities");

        var missingTopLevel =
            """
{
  "Id": 1,
  "$type": "Entity",
  "id": "1",
  "Reference": {
    "Text": "e2 or"
  }
}
""";

        await AdHocCosmosTestHelpers.CreateCustomEntityHelperAsync(
            entitiesContainer,
            missingTopLevel,
            CancellationToken.None);
    }

    protected class JsonContext21006(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Entity> Entities
            => Set<Entity>();

        public class Entity
        {
            public int Id { get; set; }

            public short TestInt16 { get; set; }
            public int TestInt32 { get; set; }
            public long TestInt64 { get; set; }
            public double TestDouble { get; set; }
            public decimal TestDecimal { get; set; }
            public DateTime TestDateTime { get; set; }
            public DateTimeOffset TestDateTimeOffset { get; set; }
            public TimeSpan TestTimeSpan { get; set; }
            public DateOnly TestDateOnly { get; set; }
            public TimeOnly TestTimeOnly { get; set; }
            public float TestSingle { get; set; }
            public bool TestBoolean { get; set; }
            public byte TestByte { get; set; }

            public byte[] TestByteArray { get; set; } = null!;
            public Guid TestGuid { get; set; }
            public ushort TestUnsignedInt16 { get; set; }
            public uint TestUnsignedInt32 { get; set; }
            public ulong TestUnsignedInt64 { get; set; }
            public char TestCharacter { get; set; }
            public sbyte TestSignedByte { get; set; }
            public int? TestNullableInt32 { get; set; }
            public JsonEnum TestEnum { get; set; }
            public byte[] TestByteCollection { get; set; } = null!;
            public IList<ushort> TestUnsignedInt16Collection { get; set; } = null!;
            public uint[] TestUnsignedInt32Collection { get; set; } = null!;
            public sbyte[] TestSignedByteCollection { get; set; } = null!;
            public JsonEntity Reference { get; set; } = null!;
        }

        public class JsonEntity
        {
            public string Text { get; set; } = null!;

            public short TestInt16 { get; set; }
            public int TestInt32 { get; set; }
            public long TestInt64 { get; set; }
            public double TestDouble { get; set; }
            public decimal TestDecimal { get; set; }
            public DateTime TestDateTime { get; set; }
            public DateTimeOffset TestDateTimeOffset { get; set; }
            public TimeSpan TestTimeSpan { get; set; }
            public DateOnly TestDateOnly { get; set; }
            public TimeOnly TestTimeOnly { get; set; }
            public float TestSingle { get; set; }
            public bool TestBoolean { get; set; }
            public byte TestByte { get; set; }
            public byte[] TestByteArray { get; set; } = null!;
            public Guid TestGuid { get; set; }
            public ushort TestUnsignedInt16 { get; set; }
            public uint TestUnsignedInt32 { get; set; }
            public ulong TestUnsignedInt64 { get; set; }
            public char TestCharacter { get; set; }
            public sbyte TestSignedByte { get; set; }
            public int? TestNullableInt32 { get; set; }
            public JsonEnum TestEnum { get; set; }
            public JsonEnum TestEnumWithIntConverter { get; set; }

            public byte[] TestByteCollection { get; set; } = null!;
            public IList<ushort> TestUnsignedInt16Collection { get; set; } = null!;
            public uint[] TestUnsignedInt32Collection { get; set; } = null!;

            public sbyte[] TestSignedByteCollection { get; set; } = null!;
        }

        public enum JsonEnum
        {
            One = -1,
            Two = 2,
            Three = -3
        }
    }

    #endregion

    #region MissingOptionalMember

    // A type test on an optional member is false when the member is null or missing from the document
    [Fact]
    public virtual async Task Type_test_on_optional_complex_property_and_owned_navigation_missing_from_document()
    {
        var contextFactory = await InitializeNonSharedTest<MissingOptionalMemberContext>(
            onModelCreating: b => b.Entity<MissingOptionalMemberContext.Entity>(e =>
            {
                e.Property(x => x.Id).ValueGeneratedNever();
                e.ToContainer("Entities");
                e.ComplexProperty(x => x.OptionalComplex);
                e.ComplexProperty(x => x.OptionalStruct);
                e.OwnsOne(x => x.OptionalOwned);
            }),
            seed: SeedMissingOptionalMember);

        await using var context = contextFactory.CreateDbContext();

        var complexFlags = await context.Entities
            .OrderBy(e => e.Id)
            .Select(e => new { e.Id, IsComplex = e.OptionalComplex is MissingOptionalMemberContext.ComplexInfo })
            .ToListAsync();
        Assert.Equal([false, false, true], complexFlags.Select(e => e.IsComplex));

        var ownedFlags = await context.Entities
            .OrderBy(e => e.Id)
            .Select(e => new { e.Id, IsOwned = e.OptionalOwned is MissingOptionalMemberContext.OwnedInfo })
            .ToListAsync();
        Assert.Equal([false, false, true], ownedFlags.Select(e => e.IsOwned));

        // Boxing the struct keeps it nullable, but converting it to the struct itself doesn't
        var structFlags = await context.Entities
            .OrderBy(e => e.Id)
            .Select(e => new { e.Id, IsStruct = (object?)e.OptionalStruct is MissingOptionalMemberContext.StructInfo })
            .ToListAsync();
        Assert.Equal([false, false, true], structFlags.Select(e => e.IsStruct));

#pragma warning disable CS0183 // The expression is always of the provided type
        var unwrappedStruct = await context.Entities
            .Where(e => e.Id == 3 && (MissingOptionalMemberContext.StructInfo)e.OptionalStruct! is MissingOptionalMemberContext.StructInfo)
            .Select(e => e.Id)
            .ToListAsync();
#pragma warning restore CS0183
        Assert.Equal([3], unwrappedStruct);

        var withoutComplex = await context.Entities
            .Where(e => !(e.OptionalComplex is MissingOptionalMemberContext.ComplexInfo))
            .OrderBy(e => e.Id)
            .Select(e => e.Id)
            .ToListAsync();
        Assert.Equal([1, 2], withoutComplex);

        var withoutOwned = await context.Entities
            .Where(e => !(e.OptionalOwned is MissingOptionalMemberContext.OwnedInfo))
            .OrderBy(e => e.Id)
            .Select(e => e.Id)
            .ToListAsync();
        Assert.Equal([1, 2], withoutOwned);
    }

    protected async Task SeedMissingOptionalMember(MissingOptionalMemberContext context)
    {
        var container = context.GetService<ISingletonCosmosClientWrapper>().Client
            .GetContainer(context.Database.GetCosmosDatabaseId(), containerId: "Entities");

        string[] documents =
        [
            """{ "id": "1", "Id": 1, "$type": "Entity" }""",
            """{ "id": "2", "Id": 2, "$type": "Entity", "OptionalComplex": null, "OptionalStruct": null, "OptionalOwned": null }""",
            """{ "id": "3", "Id": 3, "$type": "Entity", "OptionalComplex": { "Name": "c" }, "OptionalStruct": { "Name": "s" }, "OptionalOwned": { "Name": "o" } }"""
        ];

        foreach (var document in documents)
        {
            await AdHocCosmosTestHelpers.CreateCustomEntityHelperAsync(container, document, CancellationToken.None);
        }
    }

    protected class MissingOptionalMemberContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Entity> Entities
            => Set<Entity>();

        public class Entity
        {
            public int Id { get; set; }
            public ComplexInfo? OptionalComplex { get; set; }
            public StructInfo? OptionalStruct { get; set; }
            public OwnedInfo? OptionalOwned { get; set; }
        }

        public struct StructInfo
        {
            public string? Name { get; set; }
        }

        public class ComplexInfo
        {
            public string? Name { get; set; }
        }

        public class OwnedInfo
        {
            public string? Name { get; set; }
        }
    }

    #endregion

    #region 34911

    [Fact]
    public virtual async Task Enum_partition_key()
    {
        var contextFactory = await InitializeNonSharedTest<Context34911>(
            onModelCreating: b => b.Entity<Context34911.Member>().HasPartitionKey(d => d.MemberType),
            seed: async context =>
            {
                context.Members.Add(new Context34911.Member { MemberType = Context34911.MemberType.Admin, Name = "Some Admin" });
                await context.SaveChangesAsync();
            });

        await using (var context = contextFactory.CreateDbContext())
        {
            var admin = await context.Members.Where(p => p.MemberType == Context34911.MemberType.Admin).SingleAsync();
            Assert.Equal("Some Admin", admin.Name);
        }
    }

    protected class Context34911(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Member> Members
            => Set<Member>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Member>().HasData(new Member { Id = 1, Name = "Product 1" });

        public class Member
        {
            public int Id { get; set; }
            public MemberType MemberType { get; set; }
            public string Name { get; set; } = null!;
        }

        public enum MemberType
        {
            User,
            Admin
        }
    }

    #endregion 34911

    #region 39113

    [Fact]
    public virtual async Task DateTime_with_and_without_fractional_seconds_orders_and_filters_correctly()
    {
        var contextFactory = await InitializeNonSharedTest<Context39113>(
            seed: async context =>
            {
                context.Items.AddRange(
                    new Context39113.Item
                    {
                        Id = 1, Name = "exact-second", Timestamp = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
                    },
                    new Context39113.Item
                    {
                        Id = 2, Name = "fractional-second", Timestamp = new DateTime(2026, 1, 1, 0, 0, 0, 123, DateTimeKind.Utc)
                    });
                await context.SaveChangesAsync();
            });

        await using var context = contextFactory.CreateDbContext();

        var ordered = await context.Items.OrderBy(x => x.Timestamp).ToListAsync();
        Assert.Equal(new[] { "exact-second", "fractional-second" }, ordered.Select(x => x.Name).ToArray());

        var boundary = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var filtered = await context.Items.Where(x => x.Timestamp > boundary).ToListAsync();
        Assert.Equal(new[] { "fractional-second" }, filtered.Select(x => x.Name).ToArray());
    }

    [Fact]
    public virtual async Task DateTime_in_legacy_short_format_is_read_correctly()
    {
        var contextFactory = await InitializeNonSharedTest<Context39113>(
            seed: async context =>
            {
                var client = context.Database.GetCosmosClient();
                var container = client.GetContainer(
                    context.Database.GetCosmosDatabaseId(),
                    context.Model.FindEntityType(typeof(Context39113.Item))!.GetContainer()!);

                // Documents written before #39113 omit trailing zero fractional seconds.
                await AdHocCosmosTestHelpers.CreateCustomEntityHelperAsync(
                    container,
                    """{ "id": "1", "$type": "Item", "Id": 1, "Name": "legacy", "Timestamp": "2026-01-01T00:00:00Z" }""",
                    CancellationToken.None);
            });

        await using var context = contextFactory.CreateDbContext();

        var expected = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        var item = await context.Items.SingleAsync();
        Assert.Equal(expected, item.Timestamp);
        Assert.Equal(DateTimeKind.Utc, item.Timestamp.Kind);

        var scalar = await context.Items.Select(x => x.Timestamp).SingleAsync();
        Assert.Equal(expected, scalar);
        Assert.Equal(DateTimeKind.Utc, scalar.Kind);

        var anonymous = await context.Items.Select(x => new { x.Name, x.Timestamp }).SingleAsync();
        Assert.Equal("legacy", anonymous.Name);
        Assert.Equal(expected, anonymous.Timestamp);
        Assert.Equal(DateTimeKind.Utc, anonymous.Timestamp.Kind);
    }

    [Fact]
    public virtual async Task DateTime_in_List_of_object_Contains_matches_exact_second_value()
    {
        var contextFactory = await Initialize39113ItemsAsync();
        await using var context = contextFactory.CreateDbContext();

        var dates = new List<object> { new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) };
        var result = await context.Items.Where(x => dates.Contains(x.Timestamp)).ToListAsync();

        Assert.Equal(new[] { "exact-second" }, result.Select(x => x.Name).ToArray());
    }

    [Fact]
    public virtual async Task DateTime_in_object_array_Contains_matches_exact_second_value()
    {
        var contextFactory = await Initialize39113ItemsAsync();
        await using var context = contextFactory.CreateDbContext();

        var dates = new object[] { new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) };
        var result = await context.Items.Where(x => dates.Contains(x.Timestamp)).ToListAsync();

        Assert.Equal(new[] { "exact-second" }, result.Select(x => x.Name).ToArray());
    }

    [Fact]
    public virtual async Task DateTime_parameter_in_FromSql_matches_exact_second_value()
    {
        var contextFactory = await Initialize39113ItemsAsync();
        await using var context = contextFactory.CreateDbContext();

        var timestamp = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var result = await context.Items
            .FromSqlRaw("""SELECT * FROM root c WHERE c["Timestamp"] = {0}""", timestamp)
            .ToListAsync();

        Assert.Equal(new[] { "exact-second" }, result.Select(x => x.Name).ToArray());
    }

    [Fact]
    public virtual async Task DateTime_interpolated_parameter_in_FromSql_matches_exact_second_value()
    {
        var contextFactory = await Initialize39113ItemsAsync();
        await using var context = contextFactory.CreateDbContext();

        var timestamp = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var result = await context.Items
            .FromSql($"""SELECT * FROM root c WHERE c["Timestamp"] = {timestamp}""")
            .ToListAsync();

        Assert.Equal(new[] { "exact-second" }, result.Select(x => x.Name).ToArray());
    }

    [Fact]
    public virtual async Task DateTime_in_List_of_nullable_object_Contains_matches_exact_second_value()
    {
        var contextFactory = await Initialize39113ItemsAsync();
        await using var context = contextFactory.CreateDbContext();

        var dates = new List<object?> { new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), null };
        var result = await context.Items.Where(x => dates.Contains(x.Timestamp)).ToListAsync();

        Assert.Equal(new[] { "exact-second" }, result.Select(x => x.Name).ToArray());
    }

    [Fact]
    public virtual async Task DateTime_in_heterogeneous_object_array_Contains_matches_exact_second_value()
    {
        var contextFactory = await Initialize39113ItemsAsync();
        await using var context = contextFactory.CreateDbContext();

        var dates = new object?[] { "not a date", null, 42, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) };
        var result = await context.Items.Where(x => dates.Contains(x.Timestamp)).ToListAsync();

        Assert.Equal(new[] { "exact-second" }, result.Select(x => x.Name).ToArray());
    }

    [Fact]
    public virtual async Task Mixed_object_collection_of_references_Contains_does_not_throw()
    {
        var contextFactory = await Initialize39113ItemsAsync();
        await using var context = contextFactory.CreateDbContext();

        var names = new List<object> { "exact-second", 1 };
        var result = await context.Items.Where(x => names.Contains(x.Name)).ToListAsync();

        Assert.Equal(new[] { "exact-second" }, result.Select(x => x.Name).ToArray());
    }

    [Fact]
    public virtual async Task FromSql_parameter_uses_model_level_default_type_mapping_conversion()
    {
        var contextFactory = await InitializeNonSharedTest<Context39113Converted>(
            seed: async context =>
            {
                context.Items.Add(new Context39113Converted.Item { Id = 1, Name = "converted", Value = new Context39113Converted.Wrapped(42) });
                context.Items.Add(new Context39113Converted.Item { Id = 2, Name = "other", Value = new Context39113Converted.Wrapped(43) });
                await context.SaveChangesAsync();
            });
        await using var context = contextFactory.CreateDbContext();

        var result = await context.Items
            .FromSqlRaw("""SELECT * FROM root c WHERE c["Value"] = {0}""", new Context39113Converted.Wrapped(42))
            .ToListAsync();

        Assert.Equal(new[] { "converted" }, result.Select(x => x.Name).ToArray());
    }

    protected class Context39113Converted(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Item> Items
            => Set<Item>();

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            configurationBuilder.DefaultTypeMapping<Wrapped>().HasConversion<WrappedConverter>();
            configurationBuilder.Properties<Wrapped>().HaveConversion<WrappedConverter>();
        }

        public readonly record struct Wrapped(int Number);

        public class WrappedConverter() : ValueConverter<Wrapped, int>(v => v.Number, v => new Wrapped(v));

        public class Item
        {
            public int Id { get; set; }
            public string Name { get; set; } = null!;
            public Wrapped Value { get; set; }
        }
    }

    private Task<ContextFactory<Context39113>> Initialize39113ItemsAsync()
        => InitializeNonSharedTest<Context39113>(
            seed: async context =>
            {
                context.Items.AddRange(
                    new Context39113.Item
                    {
                        Id = 1, Name = "exact-second", Timestamp = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
                    },
                    new Context39113.Item
                    {
                        Id = 2, Name = "fractional-second", Timestamp = new DateTime(2026, 1, 1, 0, 0, 0, 123, DateTimeKind.Utc)
                    });
                await context.SaveChangesAsync();
            });

    protected class Context39113(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Item> Items
            => Set<Item>();

        public class Item
        {
            public int Id { get; set; }
            public string Name { get; set; } = null!;
            public DateTime Timestamp { get; set; }
        }
    }

    #endregion 39113

    #region 31316

    [Theory]
    [InlineData(DateTimeKind.Utc)]
    [InlineData(DateTimeKind.Unspecified)]
    public virtual async Task Legacy_datetime_format_is_used_for_server_comparisons(DateTimeKind kind)
    {
        var timestamps = new[]
        {
            new DateTime(2026, 1, 1, 0, 0, 0, kind),
            new DateTime(2026, 1, 1, 0, 0, 0, 123, kind),
            new DateTime(2026, 1, 1, 0, 0, 0, 999, kind),
            new DateTime(2026, 1, 1, 0, 0, 1, kind),
            new DateTime(2026, 1, 2, 0, 0, 0, kind)
        };
        var contextFactory = await InitializeNonSharedTest<LegacyDateTimeContext>(
            onConfiguring: options => options.EnableSensitiveDataLogging(),
            seed: async context =>
            {
                for (var i = 0; i < timestamps.Length; i++)
                {
                    context.Items.Add(
                        new LegacyDateTimeContext.Item
                        {
                            Id = i + 1,
                            Timestamp = timestamps[i],
                            OptionalTimestamp = i == 2 ? null : timestamps[i],
                            Timestamps = [timestamps[i]],
                            DefaultTimestamp = timestamps[i]
                        });
                }

                await context.SaveChangesAsync();
            });

        await using var context = contextFactory.CreateDbContext();
        var suffix = kind == DateTimeKind.Utc ? "Z" : "";
        var container = context.Database.GetCosmosClient().GetContainer(
            context.Database.GetCosmosDatabaseId(), "Entities");

        for (var i = 0; i < 2; i++)
        {
            using var response = await container.ReadItemStreamAsync(
                (i + 1).ToString(CultureInfo.InvariantCulture), Azure.Cosmos.PartitionKey.None);
            response.EnsureSuccessStatusCode();
            using var document = await JsonDocument.ParseAsync(response.Content);
            var expected = i == 0 ? $"2026-01-01T00:00:00.000{suffix}" : $"2026-01-01T00:00:00.123{suffix}";
            var expectedDefault = i == 0 ? $"2026-01-01T00:00:00.0000000{suffix}" : $"2026-01-01T00:00:00.1230000{suffix}";

            Assert.Equal(expected, document.RootElement.GetProperty("Timestamp").GetString());
            Assert.Equal(expected, document.RootElement.GetProperty("OptionalTimestamp").GetString());
            Assert.Equal(expected, document.RootElement.GetProperty("Timestamps")[0].GetString());
            Assert.Equal(expectedDefault, document.RootElement.GetProperty("DefaultTimestamp").GetString());
        }

        var boundary = timestamps[1];
        var upper = timestamps[3];

        Assert.Equal(
            new[] { 2 },
            await context.Items.Where(x => x.Timestamp == boundary).Select(x => x.Id).ToArrayAsync());

        var constantQuery = kind == DateTimeKind.Utc
            ? context.Items.Where(x => x.Timestamp == new DateTime(2026, 1, 1, 0, 0, 0, 123, DateTimeKind.Utc))
            : context.Items.Where(x => x.Timestamp == new DateTime(2026, 1, 1, 0, 0, 0, 123, DateTimeKind.Unspecified));
        Assert.Equal(new[] { 2 }, await constantQuery.Select(x => x.Id).ToArrayAsync());

        Assert.Equal(
            new[] { 1 },
            await context.Items.Where(x => x.Timestamp < boundary).Select(x => x.Id).ToArrayAsync());
        Assert.Equal(
            new[] { 4, 5 },
            (await context.Items.Where(x => x.Timestamp >= upper).Select(x => x.Id).ToArrayAsync()).Order().ToArray());
        Assert.Equal(
            new[] { 2, 3 },
            (await context.Items.Where(x => x.Timestamp >= boundary && x.Timestamp < upper).Select(x => x.Id).ToArrayAsync())
            .Order().ToArray());
        Assert.Equal(
            new[] { 2 },
            await context.Items.Where(x => x.OptionalTimestamp == boundary).Select(x => x.Id).ToArrayAsync());
        Assert.Equal(
            new[] { 3 },
            await context.Items.Where(x => x.OptionalTimestamp == null).Select(x => x.Id).ToArrayAsync());
        Assert.Equal(
            new[] { 2 },
            await context.Items.Where(x => x.Timestamps.Contains(boundary)).Select(x => x.Id).ToArrayAsync());
        Assert.Equal(
            new[] { 2 },
            await context.Items.Where(x => x.DefaultTimestamp == boundary).Select(x => x.Id).ToArrayAsync());
        Assert.Equal(
            new[] { 2 },
            await context.Items.Where(x => x.Timestamp == boundary && x.DefaultTimestamp == boundary).Select(x => x.Id).ToArrayAsync());
        Assert.Equal(
            new[] { 2 },
            await context.Items.Where(x => x.DefaultTimestamp == boundary && x.Timestamp == boundary).Select(x => x.Id).ToArrayAsync());

        var constantRangeQuery = kind == DateTimeKind.Utc
            ? context.Items.Where(x => x.Timestamp >= new DateTime(2026, 1, 1, 0, 0, 1, DateTimeKind.Utc))
            : context.Items.Where(x => x.Timestamp >= new DateTime(2026, 1, 1, 0, 0, 1, DateTimeKind.Unspecified));
        Assert.Equal(
            new[] { 4, 5 },
            (await constantRangeQuery.Select(x => x.Id).ToArrayAsync()).Order().ToArray());

        var items = (await context.Items.ToListAsync()).OrderBy(x => x.Id).ToArray();
        Assert.Equal([1, 2, 3, 4, 5], items.Select(x => x.Id).ToArray());
        for (var i = 0; i < items.Length; i++)
        {
            Assert.Equal(timestamps[i], items[i].Timestamp);
            Assert.Equal(kind, items[i].Timestamp.Kind);
            Assert.Equal(i == 2 ? (DateTime?)null : timestamps[i], items[i].OptionalTimestamp);
            Assert.Equal([timestamps[i]], items[i].Timestamps);
            Assert.Equal(kind, items[i].Timestamps[0].Kind);
            Assert.Equal(timestamps[i], items[i].DefaultTimestamp);
        }

        AssertSql(
            $"""
@boundary='2026-01-01T00:00:00.123{suffix}'

SELECT VALUE c["Id"]
FROM root c
WHERE (c["Timestamp"] = @boundary)
""",
            //
            $"""
SELECT VALUE c["Id"]
FROM root c
WHERE (c["Timestamp"] = "2026-01-01T00:00:00.123{suffix}")
""",
            //
            $"""
@boundary='2026-01-01T00:00:00.123{suffix}'

SELECT VALUE c["Id"]
FROM root c
WHERE (c["Timestamp"] < @boundary)
""",
            //
            $"""
@upper='2026-01-01T00:00:01.000{suffix}'

SELECT VALUE c["Id"]
FROM root c
WHERE (c["Timestamp"] >= @upper)
""",
            //
            $"""
@boundary='2026-01-01T00:00:00.123{suffix}'
@upper='2026-01-01T00:00:01.000{suffix}'

SELECT VALUE c["Id"]
FROM root c
WHERE ((c["Timestamp"] >= @boundary) AND (c["Timestamp"] < @upper))
""",
            //
            $"""
@boundary='2026-01-01T00:00:00.123{suffix}'

SELECT VALUE c["Id"]
FROM root c
WHERE (c["OptionalTimestamp"] = @boundary)
""",
            //
            """
SELECT VALUE c["Id"]
FROM root c
WHERE (c["OptionalTimestamp"] = null)
""",
            //
            $"""
@boundary='2026-01-01T00:00:00.123{suffix}'

SELECT VALUE c["Id"]
FROM root c
WHERE ARRAY_CONTAINS(c["Timestamps"], @boundary)
""",
            //
            $"""
@boundary='2026-01-01T00:00:00.1230000{suffix}'

SELECT VALUE c["Id"]
FROM root c
WHERE (c["DefaultTimestamp"] = @boundary)
""",
            //
            $"""
@boundary='2026-01-01T00:00:00.123{suffix}'
@boundary0='2026-01-01T00:00:00.1230000{suffix}'

SELECT VALUE c["Id"]
FROM root c
WHERE ((c["Timestamp"] = @boundary) AND (c["DefaultTimestamp"] = @boundary0))
""",
            //
            $"""
@boundary='2026-01-01T00:00:00.1230000{suffix}'
@boundary0='2026-01-01T00:00:00.123{suffix}'

SELECT VALUE c["Id"]
FROM root c
WHERE ((c["DefaultTimestamp"] = @boundary) AND (c["Timestamp"] = @boundary0))
""",
            //
            $"""
SELECT VALUE c["Id"]
FROM root c
WHERE (c["Timestamp"] >= "2026-01-01T00:00:01.000{suffix}")
""",
            //
            """
SELECT VALUE c
FROM root c
""");
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task Contains_uses_collection_element_reader_writer_override(bool legacyDefault)
    {
        var timestamp = new DateTime(2026, 1, 1, 0, 0, 0, 123, DateTimeKind.Utc);
        var factory = await InitializeNonSharedTest<PoolableDbContext>(
            onConfiguring: options => options.EnableSensitiveDataLogging(),
            onModelCreating: b =>
            {
                var entity = b.Entity<LegacyDateTimeContext.Item>().ToContainer("Entities").HasNoDiscriminator();
                entity.PrimitiveCollection(e => e.Timestamps).ElementType().HasJsonValueReaderWriter(
                    legacyDefault ? typeof(JsonDateTimeReaderWriter) : typeof(LegacyDateTimeJsonReaderWriter));
            },
            configureConventions: c => c.DefaultTypeMapping<DateTime>().HasJsonValueReaderWriter(
                legacyDefault ? typeof(LegacyDateTimeJsonReaderWriter) : typeof(JsonDateTimeReaderWriter)),
            seed: async context =>
            {
                context.Add(new LegacyDateTimeContext.Item { Id = 1, Timestamps = [timestamp] });
                await context.SaveChangesAsync();
            });
        await using var context = factory.CreateDbContext();
        TestSqlLoggerFactory.Clear();
        Assert.Equal(
            new[] { 1 },
            await context.Set<LegacyDateTimeContext.Item>().Where(e => e.Timestamps.Contains(timestamp)).Select(e => e.Id).ToArrayAsync());
        var expectedTimestamp = legacyDefault ? "2026-01-01T00:00:00.1230000Z" : "2026-01-01T00:00:00.123Z";
        AssertSql(
            $"""
@timestamp='{expectedTimestamp}'

SELECT VALUE c["Id"]
FROM root c
WHERE ARRAY_CONTAINS(c["Timestamps"], @timestamp)
""");
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, false)]
    [InlineData(false, false, true)]
    [InlineData(false, true, true)]
    [InlineData(true, false, true)]
    [InlineData(true, true, true)]
    public async Task Contains_uses_property_reader_writer(bool legacyDefault, bool memberOverride, bool collectionDefault)
    {
        var timestamp = new DateTime(2026, 1, 1, 0, 0, 0, 123, DateTimeKind.Utc);
        var legacyMember = memberOverride ? !legacyDefault : legacyDefault;
        var factory = await InitializeNonSharedTest<PoolableDbContext>(
            onConfiguring: options => options.EnableSensitiveDataLogging(),
            configureConventions: c =>
            {
                c.DefaultTypeMapping<DateTime>().HasJsonValueReaderWriter(
                    legacyDefault ? typeof(LegacyDateTimeJsonReaderWriter) : typeof(JsonDateTimeReaderWriter));
                if (collectionDefault)
                {
                    c.DefaultTypeMapping<DateTime[]>().HasJsonValueReaderWriter<LegacyDateTimeArrayReaderWriter>();
                }
            },
            onModelCreating: b =>
            {
                var entity = b.Entity<LegacyDateTimeContext.Item>().ToContainer("Entities").HasNoDiscriminator();
                if (memberOverride)
                {
                    entity.Property(e => e.Timestamp).HasJsonValueReaderWriter(
                        legacyMember ? typeof(LegacyDateTimeJsonReaderWriter) : typeof(JsonDateTimeReaderWriter));
                }
            },
            seed: async context =>
            {
                context.Add(new LegacyDateTimeContext.Item { Id = 1, Timestamp = timestamp });
                await context.SaveChangesAsync();
            });
        await using var context = factory.CreateDbContext();
        TestSqlLoggerFactory.Clear();
        Assert.Equal(
            new[] { 1 },
            await context.Set<LegacyDateTimeContext.Item>()
                .Where(e => new[] { e.Timestamp }.AsQueryable().Contains(timestamp))
                .Select(e => e.Id).ToArrayAsync());
        var timestamps = new[] { timestamp };
        Assert.Equal(
            new[] { 1 },
            await context.Set<LegacyDateTimeContext.Item>()
                .Where(e => EF.Parameter(timestamps).AsQueryable().Contains(e.Timestamp))
                .Select(e => e.Id).ToArrayAsync());
        foreach (var singleValue in new[] { true, false })
        {
            var inlineQuery = singleValue
                ? context.Set<LegacyDateTimeContext.Item>()
                    .Where(e => new[] { new DateTime(2026, 1, 1, 0, 0, 0, 123, DateTimeKind.Utc) }.AsQueryable().Contains(e.Timestamp))
                : context.Set<LegacyDateTimeContext.Item>()
                    .Where(e => new[]
                    {
                        new DateTime(2026, 1, 1, 0, 0, 0, 123, DateTimeKind.Utc),
                        new DateTime(2026, 1, 2, 0, 0, 0, 123, DateTimeKind.Utc)
                    }.AsQueryable().Contains(e.Timestamp));
            Assert.Equal(
                new[] { 1 },
                await inlineQuery.Select(e => e.Id).ToArrayAsync());
        }
        var expectedTimestamp = legacyMember ? "2026-01-01T00:00:00.123Z" : "2026-01-01T00:00:00.1230000Z";
        AssertSql(
            $"""
@timestamp='{expectedTimestamp}'

SELECT VALUE c["Id"]
FROM root c
WHERE (@timestamp = c["Timestamp"])
""",
            //
            $"""
@timestamps='["{expectedTimestamp}"]'

SELECT VALUE c["Id"]
FROM root c
WHERE ARRAY_CONTAINS(@timestamps, c["Timestamp"])
""",
            $"""
SELECT VALUE c["Id"]
FROM root c
WHERE (c["Timestamp"] = "{expectedTimestamp}")
""",
            $"""
SELECT VALUE c["Id"]
FROM root c
WHERE c["Timestamp"] IN ("{expectedTimestamp}", "{(legacyMember ? "2026-01-02T00:00:00.123Z" : "2026-01-02T00:00:00.1230000Z")}")
""");
    }

    protected class LegacyDateTimeContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Item> Items
            => Set<Item>();

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
            => configurationBuilder.DefaultTypeMapping<DateTime>()
                .HasJsonValueReaderWriter<LegacyDateTimeJsonReaderWriter>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Item>().ToContainer("Entities").HasNoDiscriminator();
            modelBuilder.Entity<Item>().Property(x => x.DefaultTimestamp)
                .HasJsonValueReaderWriter<JsonDateTimeReaderWriter>();
        }

        public class Item
        {
            public int Id { get; set; }
            public DateTime Timestamp { get; set; }
            public DateTime? OptionalTimestamp { get; set; }
            public List<DateTime> Timestamps { get; set; } = [];
            public DateTime DefaultTimestamp { get; set; }
        }
    }

    public sealed class LegacyDateTimeJsonReaderWriter : JsonValueReaderWriter<DateTime>
    {
        private static readonly JsonDateTimeReaderWriter ReaderWriter = new("yyyy-MM-dd'T'HH:mm:ss.fffK");

        public static LegacyDateTimeJsonReaderWriter Instance { get; } = new();

        public override DateTime FromJsonTyped(ref Utf8JsonReaderManager manager, DbContext? context = null, object? existingObject = null)
            => ReaderWriter.FromJsonTyped(ref manager, context, existingObject);

        public override void ToJsonTyped(Utf8JsonWriter writer, DateTime value, DbContext? context = null)
            => ReaderWriter.ToJsonTyped(writer, value, context);

        public override Expression ConstructorExpression
            => Expression.Property(null, typeof(LegacyDateTimeJsonReaderWriter), nameof(Instance));
    }

    public sealed class LegacyDateTimeArrayReaderWriter : JsonValueReaderWriter<DateTime[]>
    {
        private static readonly JsonCollectionOfStructsReaderWriter<DateTime[], DateTime> Reader =
            new(LegacyDateTimeJsonReaderWriter.Instance);

        public override DateTime[] FromJsonTyped(ref Utf8JsonReaderManager manager, DbContext? context = null, object? existingObject = null)
            => (DateTime[])Reader.FromJsonTyped(ref manager, context, existingObject);

        public override void ToJsonTyped(Utf8JsonWriter writer, DateTime[] value, DbContext? context = null)
            => Reader.ToJsonTyped(writer, value, context);

        public override Expression ConstructorExpression
            => Expression.New(typeof(LegacyDateTimeArrayReaderWriter));
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task Nullable_converted_partition_uses_document_reader_null_policy(bool typeMappingDefault)
    {
        var factory = await InitializeNonSharedTest<PoolableDbContext>(
            onModelCreating: b =>
            {
                var entity = b.Entity<NullablePartitionKeyItem>().ToContainer("Entities").HasNoDiscriminator();
                entity.HasKey(e => e.Id);
                entity.HasPartitionKey(e => e.Partition);
                var property = entity.Property(e => e.Partition)
                    .HasConversion(new ValueConverter<string?, string?>(v => v, v => v));
                if (!typeMappingDefault)
                {
                    property.HasJsonValueReaderWriter<NullPartitionReaderWriter>();
                }
            },
            configureConventions: c =>
            {
                if (typeMappingDefault)
                {
                    c.DefaultTypeMapping<string>().HasJsonValueReaderWriter<NullPartitionReaderWriter>();
                }
            },
            seed: context =>
            {
                context.Add(new NullablePartitionKeyItem { Id = 1, Partition = null, Name = "initial" });
                return context.SaveChangesAsync();
            });
        await using (var context = factory.CreateDbContext())
        {
            var item = await context.Set<NullablePartitionKeyItem>().SingleAsync(e => e.Partition == null);
            Assert.Null(item.Partition);
            Assert.Equal("initial", item.Name);
            item.Name = "updated";
            await context.SaveChangesAsync();
        }

        await using (var context = factory.CreateDbContext())
        {
            var item = await context.Set<NullablePartitionKeyItem>().SingleAsync(e => e.Partition == null);
            Assert.Equal("updated", item.Name);
            context.Remove(item);
            await context.SaveChangesAsync();
        }

        await using (var context = factory.CreateDbContext())
        {
            Assert.False(await context.Set<NullablePartitionKeyItem>().AnyAsync(e => e.Partition == null));
        }
    }

    private sealed class NullablePartitionKeyItem
    {
        public int Id { get; set; }
        public string? Partition { get; set; }
        public string Name { get; set; } = null!;
    }

    public sealed class NullPartitionReaderWriter : JsonValueReaderWriter<string>
    {
        public static NullPartitionReaderWriter Instance { get; } = new();
        public override bool HandlesNullWrites => true;
        public override string FromJsonTyped(ref Utf8JsonReaderManager manager, DbContext? context = null, object? existingObject = null)
            => manager.CurrentReader.GetString()!;
        public override void ToJsonTyped(Utf8JsonWriter writer, string value, DbContext? context = null)
            => writer.WriteStringValue(value ?? "sentinel");
        public override Expression ConstructorExpression
            => Expression.Property(null, typeof(NullPartitionReaderWriter), nameof(Instance));
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task Custom_partition_reader_writer_is_used_for_save_read_query_update_and_delete(bool typeMappingDefault)
    {
        var factory = await InitializeNonSharedTest<PoolableDbContext>(
            onModelCreating: b =>
            {
                b.Entity<FormattedPartitionKeyItem>().ToContainer("Entities").HasNoDiscriminator();
                b.Entity<FormattedPartitionKeyItem>().HasPartitionKey(e => e.Partition);
                if (!typeMappingDefault)
                {
                    b.Entity<FormattedPartitionKeyItem>().Property(e => e.Partition)
                        .HasJsonValueReaderWriter<Int32AsStringReaderWriter>();
                }
            },
            configureConventions: c =>
            {
                if (typeMappingDefault)
                {
                    c.DefaultTypeMapping<int>().HasJsonValueReaderWriter<Int32AsStringReaderWriter>();
                }
            },
            seed: context =>
            {
                context.AddRange(
                    new FormattedPartitionKeyItem { Id = 1, Partition = 42, Name = "initial" },
                    new FormattedPartitionKeyItem { Id = 1, Partition = 43, Name = "other" });
                return context.SaveChangesAsync();
            });
        var partition = 42;
        await using (var context = factory.CreateDbContext())
        {
            var count = 1;
            var page = await context.Set<FormattedPartitionKeyItem>().Where(e => e.Id == count)
                .OrderBy(e => e.Partition).Skip(count).Take(count).ToListAsync();
            Assert.Equal(43, Assert.Single(page).Partition);
            page = await context.Set<FormattedPartitionKeyItem>().Where(e => e.Id == count)
                .OrderBy(e => e.Partition).Skip(count - 1).Take(count).ToListAsync();
            Assert.Equal(42, Assert.Single(page).Partition);

            var item = await context.Set<FormattedPartitionKeyItem>().SingleAsync(e => e.Id == 1 && e.Partition == partition);
            Assert.Equal("initial", item.Name);
            item.Name = "updated";
            await context.SaveChangesAsync();
        }

        await using (var context = factory.CreateDbContext())
        {
            var item = await context.Set<FormattedPartitionKeyItem>().WithPartitionKey(partition)
                .SingleAsync(e => e.Name == "updated");
            Assert.Equal(42, item.Partition);
            context.Remove(item);
            await context.SaveChangesAsync();
        }

        await using (var context = factory.CreateDbContext())
        {
            Assert.False(await context.Set<FormattedPartitionKeyItem>().WithPartitionKey(partition).AnyAsync());
            Assert.Equal("other", (await context.Set<FormattedPartitionKeyItem>().WithPartitionKey(43).SingleAsync()).Name);
        }
    }

    private sealed class FormattedPartitionKeyItem
    {
        public int Id { get; set; }
        public int Partition { get; set; }
        public string Name { get; set; } = null!;
        public List<int> Numbers { get; set; } = [];
    }

    [Fact]
    public async Task Pagination_and_array_indexes_use_native_numbers_with_JSON_reader_writer_defaults()
    {
        var factory = await InitializeNonSharedTest<PoolableDbContext>(
            onConfiguring: options => options.EnableSensitiveDataLogging(),
            onModelCreating: b =>
            {
                b.Entity<FormattedPartitionKeyItem>().ToContainer("Entities").HasNoDiscriminator();
                b.Entity<FormattedPartitionKeyItem>().HasPartitionKey(e => e.Partition);
            },
            configureConventions: c => c.DefaultTypeMapping<int>().HasJsonValueReaderWriter<Int32AsStringReaderWriter>(),
            seed: context =>
            {
                context.AddRange(
                    new FormattedPartitionKeyItem { Id = 1, Partition = 42, Name = "first", Numbers = [10, 20, 30] },
                    new FormattedPartitionKeyItem { Id = 1, Partition = 43, Name = "second", Numbers = [40, 50, 60] });
                return context.SaveChangesAsync();
            });

        await using var context = factory.CreateDbContext();
        var count = 1;
        var query = context.Set<FormattedPartitionKeyItem>().Where(e => e.Id == count).OrderBy(e => e.Partition);

        var page = await query.Skip(count).Take(count)
            .Select(e => e.Numbers.Skip((e.Id == count ? count : 0) + count - count).Take(count).ToArray()).ToArrayAsync();
        Assert.Equal([50], Assert.Single(page));

        page = await query.Skip(count - 1).Take(count)
            .Select(e => e.Numbers.Take(count + 1).Skip(count).ToArray()).ToArrayAsync();
        Assert.Equal([20], Assert.Single(page));

        Assert.Equal(
            42,
            (await query.Where(e => e.Numbers.ElementAt(count) == 20).FirstAsync()).Partition);

        AssertSql(
            """
@count='1'
@count0='1'
@p='1'

SELECT VALUE ARRAY_SLICE(c["Numbers"], ((((c["Id"] = @count) ? @count0 : 0) + @count0) - @count0), @count0)
FROM root c
WHERE (c["Id"] = @count)
ORDER BY c["Partition"]
OFFSET @p LIMIT @p
""",
            //
            """
@p3='2'
@count='1'
@count0='1'
@p='0'
@p2='1'

SELECT VALUE ARRAY_SLICE(ARRAY_SLICE(c["Numbers"], 0, @p3), @count)
FROM root c
WHERE (c["Id"] = @count0)
ORDER BY c["Partition"]
OFFSET @p LIMIT @p2
""",
            //
            """
@count='1'
@count0='1'

SELECT VALUE c
FROM root c
WHERE ((c["Id"] = @count) AND (c["Numbers"][@count0] = "20"))
ORDER BY c["Partition"]
OFFSET 0 LIMIT 1
""");
    }

    [Fact]
    public async Task Count_and_LongCount_use_native_numbers_with_JSON_reader_writer_defaults()
    {
        var factory = await InitializeNonSharedTest<PoolableDbContext>(
            onConfiguring: options => options.EnableSensitiveDataLogging(),
            onModelCreating: b =>
            {
                b.Entity<FormattedPartitionKeyItem>().ToContainer("Entities").HasNoDiscriminator();
                b.Entity<FormattedPartitionKeyItem>().HasPartitionKey(e => e.Partition);
            },
            configureConventions: c => c.DefaultTypeMapping<int>().HasJsonValueReaderWriter<Int32AsStringReaderWriter>(),
            seed: context =>
            {
                context.AddRange(
                    new FormattedPartitionKeyItem { Id = 1, Partition = 42, Name = "first" },
                    new FormattedPartitionKeyItem { Id = 2, Partition = 43, Name = "second" });
                return context.SaveChangesAsync();
            });

        await using var context = factory.CreateDbContext();
        var query = context.Set<FormattedPartitionKeyItem>();
        var id = 1;

        Assert.Equal(2, await query.CountAsync());
        Assert.Equal(1, await query.CountAsync(e => e.Id == id));
        Assert.Equal(0, await query.CountAsync(e => e.Id == 0));
        Assert.Equal(2L, await query.LongCountAsync());
        Assert.Equal(1L, await query.LongCountAsync(e => e.Id == id));
        Assert.Equal(0L, await query.LongCountAsync(e => e.Id == 0));

        AssertSql(
            """
SELECT VALUE COUNT(1)
FROM root c
""",
            //
            """
@id='1'

SELECT VALUE COUNT(1)
FROM root c
WHERE (c["Id"] = @id)
""",
            //
            """
SELECT VALUE COUNT(1)
FROM root c
WHERE (c["Id"] = "0")
""",
            //
            """
SELECT VALUE COUNT(1)
FROM root c
""",
            //
            """
@id='1'

SELECT VALUE COUNT(1)
FROM root c
WHERE (c["Id"] = @id)
""",
            //
            """
SELECT VALUE COUNT(1)
FROM root c
WHERE (c["Id"] = "0")
""");
    }

    [Fact]
    public async Task Computed_boolean_projections_use_native_JSON_with_reader_writer_defaults()
    {
        var factory = await InitializeNonSharedTest<PoolableDbContext>(
            onModelCreating: b =>
            {
                b.Entity<FormattedBooleanItem>().ToContainer("Entities").HasNoDiscriminator();
                b.Entity<FormattedBooleanItem>().Property(e => e.Enabled)
                    .HasConversion(new Storage.ValueConversion.BoolToStringConverter("no", "yes"));
            },
            configureConventions: c => c.DefaultTypeMapping<bool>().HasJsonValueReaderWriter<JsonStringReaderWriter>(),
            seed: context =>
            {
                context.AddRange(
                    new FormattedBooleanItem { Id = 1, Enabled = true, Numbers = [1, 2] },
                    new FormattedBooleanItem { Id = 2, Enabled = false, Numbers = [] });
                return context.SaveChangesAsync();
            });
        await using var context = factory.CreateDbContext();
        var values = await context.Set<FormattedBooleanItem>().OrderBy(e => e.Id)
            .Select(e => new
            {
                e.Enabled,
                Comparison = e.Id > 1,
                IsContained = new[] { 1, 3 }.Contains(e.Id),
                HasElements = e.Numbers.Any(n => n > 1),
                StartsWith = e.Name.StartsWith("a")
            }).ToArrayAsync();
        Assert.Collection(
            values,
            v =>
            {
                Assert.True(v.Enabled);
                Assert.False(v.Comparison);
                Assert.True(v.IsContained);
                Assert.True(v.HasElements);
                Assert.True(v.StartsWith);
            },
            v =>
            {
                Assert.False(v.Enabled);
                Assert.True(v.Comparison);
                Assert.False(v.IsContained);
                Assert.False(v.HasElements);
                Assert.True(v.StartsWith);
            });
        AssertSql(
            """
SELECT c["Enabled"], (c["Id"] > 1) AS Comparison, c["Id"] IN (1, 3) AS IsContained, EXISTS (
    SELECT 1
    FROM n IN c["Numbers"]
    WHERE (n > 1)) AS HasElements, STARTSWITH(c["Name"], "a") AS StartsWith
FROM root c
ORDER BY c["Id"]
""");
    }

    private sealed class FormattedBooleanItem
    {
        public int Id { get; set; }
        public bool Enabled { get; set; }
        public string Name { get; set; } = "abc";
        public List<int> Numbers { get; set; } = [];
    }

    [Theory,
     InlineData(false, false, false), InlineData(false, true, false), InlineData(true, false, false), InlineData(true, true, false),
     InlineData(false, false, true), InlineData(false, true, true), InlineData(true, false, true), InlineData(true, true, true)]
    public async Task Custom_string_reader_writer_preserves_resource_IDs(bool typeMappingDefault, bool shadowId, bool convertedKey)
    {
        var factory = await InitializeNonSharedTest<PoolableDbContext>(
            onModelCreating: b =>
            {
                var entity = b.Entity<FormattedIdItem>();
                entity.ToContainer("Entities").HasNoDiscriminator();
                entity.HasPartitionKey(e => e.Partition);
                if (convertedKey)
                {
                    entity.Property(e => e.Id).HasConversion(v => "converted:" + v, v => v.Substring("converted:".Length));
                }

                if (shadowId)
                {
                    entity.HasShadowId();
                }

                if (!typeMappingDefault)
                {
                    if (shadowId)
                    {
                        entity.Property<string>("__id").HasJsonValueReaderWriter<PrefixedStringReaderWriter>();
                    }
                    else
                    {
                        entity.Property(e => e.Id).HasJsonValueReaderWriter<PrefixedStringReaderWriter>();
                    }
                }
            },
            configureConventions: c =>
            {
                if (typeMappingDefault)
                {
                    c.DefaultTypeMapping<string>().HasJsonValueReaderWriter<PrefixedStringReaderWriter>();
                }
            },
            seed: context =>
            {
                context.Add(new FormattedIdItem { Id = "42", Partition = "tenant", Name = "initial" });
                return context.SaveChangesAsync();
            });

        await using (var context = factory.CreateDbContext())
        {
            var item = await context.Set<FormattedIdItem>().SingleAsync(e => e.Id == "42" && e.Partition == "tenant");
            Assert.Equal("initial", item.Name);
            Assert.Contains("ReadItem", TestSqlLoggerFactory.SqlStatements.Last());
            item.Name = "updated";
            await context.SaveChangesAsync();
        }

        await using (var context = factory.CreateDbContext())
        {
            var item = await context.Set<FormattedIdItem>().SingleAsync(e => e.Id == "42" && e.Partition == "tenant");
            Assert.Equal("updated", item.Name);
            context.Remove(item);
            await context.SaveChangesAsync();
        }

        await using (var context = factory.CreateDbContext())
        {
            Assert.False(await context.Set<FormattedIdItem>().AnyAsync());
        }
    }

    private sealed class FormattedIdItem
    {
        public string Id { get; set; } = null!;
        public string Partition { get; set; } = null!;
        public string Name { get; set; } = null!;
    }

    public sealed class PrefixedStringReaderWriter : JsonValueReaderWriter<string>
    {
        public override string FromJsonTyped(ref Utf8JsonReaderManager manager, DbContext? context = null, object? existingObject = null)
            => manager.CurrentReader.GetString()!["prefix:".Length..];

        public override void ToJsonTyped(Utf8JsonWriter writer, string value, DbContext? context = null)
            => writer.WriteStringValue("prefix:" + value);

        public override Expression ConstructorExpression
            => Expression.New(typeof(PrefixedStringReaderWriter));
    }

    public sealed class Int32AsStringReaderWriter : JsonValueReaderWriter<int>
    {
        public override int FromJsonTyped(ref Utf8JsonReaderManager manager, DbContext? context = null, object? existingObject = null)
            => int.Parse(manager.CurrentReader.GetString()!, CultureInfo.InvariantCulture);

        public override void ToJsonTyped(Utf8JsonWriter writer, int value, DbContext? context = null)
            => writer.WriteStringValue(value.ToString(CultureInfo.InvariantCulture));

        public override Expression ConstructorExpression
            => Expression.New(typeof(Int32AsStringReaderWriter));
    }

    #endregion 31316

    #region 35094

    // TODO: Move these tests to a better location. They require nullable properties with nulls in the database.

    [Fact]
    public virtual async Task Min_over_value_type_containing_nulls()
    {
        await using var context = (await InitializeNonSharedTest<Context35094>()).CreateDbContext();
        Assert.Null(await context.Set<Context35094.Product>().MinAsync(p => p.NullableVal));
    }

    [Fact]
    public virtual async Task Min_over_value_type_containing_all_nulls()
    {
        await using var context = (await InitializeNonSharedTest<Context35094>()).CreateDbContext();
        Assert.Null(await context.Set<Context35094.Product>().Where(e => e.NullableVal == null).MinAsync(p => p.NullableVal));
    }

    [Fact]
    public virtual async Task Min_over_reference_type_containing_nulls()
    {
        await using var context = (await InitializeNonSharedTest<Context35094>()).CreateDbContext();
        Assert.Null(await context.Set<Context35094.Product>().MinAsync(p => p.NullableRef));
    }

    [Fact]
    public virtual async Task Min_over_reference_type_containing_all_nulls()
    {
        await using var context = (await InitializeNonSharedTest<Context35094>()).CreateDbContext();
        Assert.Null(await context.Set<Context35094.Product>().Where(e => e.NullableRef == null).MinAsync(p => p.NullableRef));
    }

    [Fact]
    public virtual async Task Min_over_reference_type_containing_no_data()
    {
        await using var context = (await InitializeNonSharedTest<Context35094>()).CreateDbContext();
        Assert.Null(await context.Set<Context35094.Product>().Where(e => e.Id < 0).MinAsync(p => p.NullableRef));
    }

    [Fact]
    public virtual async Task Max_over_value_type_containing_nulls()
    {
        await using var context = (await InitializeNonSharedTest<Context35094>()).CreateDbContext();
        Assert.Equal(3.14, await context.Set<Context35094.Product>().MaxAsync(p => p.NullableVal));
    }

    [Fact]
    public virtual async Task Max_over_value_type_containing_all_nulls()
    {
        await using var context = (await InitializeNonSharedTest<Context35094>()).CreateDbContext();
        Assert.Null(await context.Set<Context35094.Product>().Where(e => e.NullableVal == null).MaxAsync(p => p.NullableVal));
    }

    [Fact]
    public virtual async Task Max_over_reference_type_containing_nulls()
    {
        await using var context = (await InitializeNonSharedTest<Context35094>()).CreateDbContext();
        Assert.Equal("Value", await context.Set<Context35094.Product>().MaxAsync(p => p.NullableRef));
    }

    [Fact]
    public virtual async Task Max_over_reference_type_containing_all_nulls()
    {
        await using var context = (await InitializeNonSharedTest<Context35094>()).CreateDbContext();
        Assert.Null(await context.Set<Context35094.Product>().Where(e => e.NullableRef == null).MaxAsync(p => p.NullableRef));
    }

    [Fact]
    public virtual async Task Max_over_reference_type_containing_no_data()
    {
        await using var context = (await InitializeNonSharedTest<Context35094>()).CreateDbContext();
        Assert.Null(await context.Set<Context35094.Product>().Where(e => e.Id < 0).MaxAsync(p => p.NullableRef));
    }

    [Fact]
    public virtual async Task Average_over_value_type_containing_nulls()
    {
        await using var context = (await InitializeNonSharedTest<Context35094>()).CreateDbContext();
        Assert.Null(await context.Set<Context35094.Product>().AverageAsync(p => p.NullableVal));
    }

    [Fact]
    public virtual async Task Average_over_value_type_containing_all_nulls()
    {
        await using var context = (await InitializeNonSharedTest<Context35094>()).CreateDbContext();
        Assert.Null(await context.Set<Context35094.Product>().Where(e => e.NullableVal == null).AverageAsync(p => p.NullableVal));
    }

    protected class Context35094(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Product> Products
            => Set<Product>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Product>().HasData(
                new Product
                {
                    Id = 1,
                    NullableRef = "Value",
                    NullableVal = 3.14
                },
                new Product { Id = 2, NullableVal = 3.14 },
                new Product { Id = 3, NullableRef = "Value" });

        public class Product
        {
            [DatabaseGenerated(DatabaseGeneratedOption.None)]
            public int Id { get; set; }

            public double? NullableVal { get; set; }
            public string? NullableRef { get; set; }
        }
    }

    #endregion 35094

    #region 36329

    [Fact]
    public virtual async Task Enum_discriminator_with_value_converter_on_derived_dbset()
    {
        var contextFactory = await InitializeNonSharedTest<EnumDiscriminatorContext36329>(
            onModelCreating: OnModelCreating36329,
            seed: Seed36329);

        await using var context = contextFactory.CreateDbContext();

        // This should not throw an InvalidCastException
        var dog = await context.Dogs.SingleAsync(x => x.Id == "123");
        Assert.Equal("Rover", dog.Name);
        Assert.Equal(PetType36329.Dog, dog.PetType);
    }

    public void OnModelCreating36329(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Pet36329>()
            .ToContainer(nameof(Pet36329))
            .HasPartitionKey(x => x.Id)
            .HasKey(x => x.Id);

        modelBuilder.Entity<Pet36329>().Property(e => e.PetType)
            .HasConversion(new EnumToStringConverter<PetType36329>());

        modelBuilder.Entity<Pet36329>()
            .HasDiscriminator(x => x.PetType)
            .HasValue<Dog36329>(PetType36329.Dog);

        modelBuilder.Entity<Dog36329>()
            .HasBaseType<Pet36329>();
    }

    protected async Task Seed36329(EnumDiscriminatorContext36329 context)
    {
        var dog = new Dog36329
        {
            Id = "123",
            Name = "Rover",
            PetType = PetType36329.Dog,
            DogProperty = "test"
        };

        await context.Dogs.AddAsync(dog);
        await context.SaveChangesAsync();
    }

    public class EnumDiscriminatorContext36329 : DbContext
    {
        public EnumDiscriminatorContext36329(DbContextOptions options)
            : base(options)
        {
        }

        public DbSet<Dog36329> Dogs
            => Set<Dog36329>();

        public DbSet<Pet36329> Pets
            => Set<Pet36329>();
    }

    public abstract record Pet36329
    {
        public string Id { get; set; } = null!;
        public PetType36329 PetType { get; set; }
        public string Name { get; set; } = null!;
    }

    public record Dog36329 : Pet36329
    {
        public string DogProperty { get; set; } = null!;
    }

    public enum PetType36329
    {
        Dog,
        Cat
    }

    #endregion 36329

    #region 37653

    [Fact]
    public virtual async Task Coalesce_in_conditional_with_value_conversion()
    {
        var contextFactory = await InitializeNonSharedTest<Context37653>();
        using var context = contextFactory.CreateDbContext();

        var query = context.Set<Context37653.Data>()
            .OrderBy(e => e.Id)
            .Select(e => new
            {
                e.Id,
                Foo = e.Foo ?? false ? 'A' : 'B',
            });

        var result = await query.ToListAsync();
        Assert.Equal('A', result[0].Foo);
        Assert.Equal('B', result[1].Foo);
        Assert.Equal('B', result[2].Foo);
    }

    // Protected so that it can be used by inheriting tests, and so that things like unused setters are not removed.
    protected class Context37653(DbContextOptions options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Data>(builder =>
            {
                builder.Property(a => a.Foo).HasConversion<FooConverter>();
                builder.HasData(
                    new Data { Id = 1, Foo = true },
                    new Data { Id = 2, Foo = false },
                    new Data { Id = 3, Foo = null });
            });

        public class Data
        {
            public int Id { get; set; }
            public bool? Foo { get; set; }
        }

        public class FooConverter : ValueConverter<bool?, short?>
        {
            public FooConverter()
                : base(
                    x => x == true ? 10 : (short?)99,
                    x => x == 10 ? true : x == 99 ? false : null,
                    convertsNulls: true)
            {
            }
        }
    }

    #endregion

    #region 34567

    [Fact]
    public virtual async Task Html_unsafe_character_scalar()
    {
        var contextFactory = await InitializeNonSharedTest<Context34567>();
        using var context = contextFactory.CreateDbContext();

        var result = await context.Set<Context34567.Data>()
            .Where(x => x.Text == "\"")
            .ToListAsync();

        Assert.Equal(1, result.Count);

        Assert.Equal("\"", result.Single().Text);

        AssertSql(
            """
SELECT VALUE c
FROM root c
WHERE (c["Text"] = "\"")
""");
    }

    [Fact]
    public virtual async Task Html_unsafe_character_id()
    {
        var contextFactory = await InitializeNonSharedTest<Context34567>();
        using var context = contextFactory.CreateDbContext();

        var result = await context.Set<Context34567.Data>()
            .Where(x => x.Id == "\"")
            .ToListAsync();

        Assert.Equal(1, result.Count);

        Assert.Equal("\"", result.Single().Text);

        AssertSql(
            """
ReadItem(?, ?)
""");
    }

    [Fact]
    public virtual async Task Html_unsafe_character_partition_key()
    {
        var contextFactory = await InitializeNonSharedTest<Context34567>();
        using var context = contextFactory.CreateDbContext();

        var result = await context.Set<Context34567.Data>()
            .WithPartitionKey("\"")
            .ToListAsync();

        Assert.Equal(1, result.Count);

        Assert.Equal("\"", result.Single().Text);

        AssertSql(
            """
SELECT VALUE c
FROM root c
""");
    }

    protected class Context34567(DbContextOptions options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Data>(builder =>
            {
                builder.HasPartitionKey(x => x.Id);
                builder.HasData([new()]);
            });

        public class Data
        {
            public string Id { get; set; } = "\"" + "";
            public string Text { get; set; } = "\"" + "";
        }
    }

    #endregion

    protected override string NonSharedStoreName
        => "AdHocMiscellaneousQueryTests";

    protected override DbContextOptionsBuilder AddNonSharedOptions(DbContextOptionsBuilder builder)
        => builder.ConfigureWarnings(b => b.Ignore(CosmosEventId.NoPartitionKeyDefined));

    protected override ITestStoreFactory NonSharedTestStoreFactory
        => CosmosTestStoreFactory.Instance;

    protected TestSqlLoggerFactory TestSqlLoggerFactory
        => (TestSqlLoggerFactory)ListLoggerFactory;

    private void AssertSql(params string[] expected)
        => TestSqlLoggerFactory.AssertBaseline(expected);
}
