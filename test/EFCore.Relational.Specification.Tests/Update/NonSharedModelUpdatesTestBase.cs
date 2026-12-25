// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Text.Json;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query.Internal;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Storage.Json;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

// ReSharper disable MethodHasAsyncOverload

using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Runtime.CompilerServices;

namespace Microsoft.EntityFrameworkCore.Update;

public abstract class NonSharedModelUpdatesTestBase(NonSharedFixture fixture)
    : NonSharedModelTestBase(fixture), IClassFixture<NonSharedFixture>
{
    protected override string NonSharedStoreName
        => "NonSharedModelUpdatesTestBase";

    [Fact]
    public virtual async Task Json_owned_reference_with_uniquified_column_can_be_saved_and_queried()
    {
        var contextFactory = await InitializeNonSharedTest<Context39595>(
            onModelCreating: b => b.Entity<Context39595.Owner>(owner =>
            {
                owner.Property<string>("Conflicting").HasColumnName("Patch");
                owner.OwnsOne(o => o.Patch, patch => patch.ToJson());
            }));

        await using (var context = contextFactory.CreateDbContext())
        {
            var owner = new Context39595.Owner { Patch = new Context39595.Patch { Title = "original" } };
            context.Add(owner);
            context.Entry(owner).Property("Conflicting").CurrentValue = "scalar";
            await context.SaveChangesAsync();

            var jsonType = context.Model.FindEntityType(typeof(Context39595.Owner))!
                .FindNavigation(nameof(Context39595.Owner.Patch))!.TargetEntityType;
            var table = jsonType.GetTableMappings().Single().Table;
            Assert.Equal("Patch1", jsonType.GetContainerColumnName(StoreObjectIdentifier.Table(table.Name, table.Schema)));
        }

        await using (var context = contextFactory.CreateDbContext())
        {
            var owner = await context.Set<Context39595.Owner>().SingleAsync();
            Assert.Equal("original", owner.Patch.Title);
            Assert.Equal("scalar", context.Entry(owner).Property("Conflicting").CurrentValue);
            owner.Patch.Title = "updated";
            await context.SaveChangesAsync();
        }

        await using (var context = contextFactory.CreateDbContext())
        {
            var tableName = GetDelimitedTableName<Context39595.Owner>(context);
            var owner = await context.Set<Context39595.Owner>().FromSqlRaw($"SELECT * FROM {tableName}").SingleAsync();
            Assert.Equal("updated", owner.Patch.Title);
            Assert.Equal("scalar", context.Entry(owner).Property("Conflicting").CurrentValue);
        }
    }

    [Fact]
    public virtual async Task Json_owned_collection_with_uniquified_column_can_be_updated_and_cleared()
    {
        var contextFactory = await InitializeNonSharedTest<ContextJsonCollection>(
            onModelCreating: b => b.Entity<ContextJsonCollection.Owner>(owner =>
            {
                owner.Property<string>("Conflicting").HasColumnName("Items");
                owner.OwnsMany(o => o.Items, items => items.ToJson());
            }),
            onConfiguring: b => b.ConfigureWarnings(w => w.Ignore(RelationalEventId.OwnedEntityMappedToJsonCollectionWarning)));

        await using (var context = contextFactory.CreateDbContext())
        {
            context.Add(new ContextJsonCollection.Owner { Items = [new ContextJsonCollection.Item { Name = "first" }] });
            await context.SaveChangesAsync();
        }

        await using (var context = contextFactory.CreateDbContext())
        {
            var owner = await context.Set<ContextJsonCollection.Owner>().SingleAsync();
            Assert.Equal("first", Assert.Single(owner.Items).Name);
            owner.Items[0].Name = "updated";
            await context.SaveChangesAsync();
        }

        await using (var context = contextFactory.CreateDbContext())
        {
            var owner = await context.Set<ContextJsonCollection.Owner>().SingleAsync();
            Assert.Equal("updated", Assert.Single(owner.Items).Name);
            owner.Items.Clear();
            await context.SaveChangesAsync();
        }

        await using (var context = contextFactory.CreateDbContext())
        {
            Assert.Empty((await context.Set<ContextJsonCollection.Owner>().SingleAsync()).Items);
        }
    }

    [Fact]
    public virtual async Task Json_complex_property_with_uniquified_column_can_be_queried_from_sql()
    {
        var contextFactory = await InitializeNonSharedTest<Context39595>(
            onModelCreating: b => b.Entity<Context39595.Owner>(owner =>
            {
                owner.Property<string>("Conflicting").HasColumnName("Patch");
                owner.ComplexProperty(o => o.Patch, patch => patch.ToJson());
            }));

        await using (var context = contextFactory.CreateDbContext())
        {
            var owner = new Context39595.Owner { Patch = new Context39595.Patch { Title = "value" } };
            context.Add(owner);
            context.Entry(owner).Property("Conflicting").CurrentValue = "scalar";
            await context.SaveChangesAsync();
        }

        await using (var context = contextFactory.CreateDbContext())
        {
            var tableName = GetDelimitedTableName<Context39595.Owner>(context);
            var owner = await context.Set<Context39595.Owner>().FromSqlRaw($"SELECT * FROM {tableName}").SingleAsync();
            Assert.Equal("value", owner.Patch.Title);
            Assert.Equal("scalar", context.Entry(owner).Property("Conflicting").CurrentValue);
        }
    }

    [Fact]
    public virtual async Task Json_explicit_column_with_uniquified_scalar_can_be_queried()
    {
        var contextFactory = await InitializeNonSharedTest<Context39595>(
            onModelCreating: b => b.Entity<Context39595.Owner>(owner =>
            {
                var scalar = owner.Property<string>("Conflicting").Metadata;
                ((IConventionProperty)scalar).Builder.HasColumnName("Patch");
                owner.OwnsOne(o => o.Patch, patch => patch.ToJson("Patch"));
            }));

        await using (var context = contextFactory.CreateDbContext())
        {
            var owner = new Context39595.Owner { Patch = new Context39595.Patch { Title = "value" } };
            context.Add(owner);
            context.Entry(owner).Property("Conflicting").CurrentValue = "scalar";
            await context.SaveChangesAsync();
        }

        await using (var context = contextFactory.CreateDbContext())
        {
            var owner = await context.Set<Context39595.Owner>().SingleAsync();
            Assert.Equal("value", owner.Patch.Title);
            Assert.Equal("scalar", context.Entry(owner).Property("Conflicting").CurrentValue);
        }
    }

    private static string GetDelimitedTableName<TEntity>(DbContext context)
        => context.GetService<ISqlGenerationHelper>().DelimitIdentifier(
            context.Model.FindEntityType(typeof(TEntity))!.GetTableName()!);

    protected class ContextJsonCollection(DbContextOptions options) : DbContext(options)
    {
        public class Owner
        {
            public int Id { get; set; }
            public List<Item> Items { get; set; } = [];
        }

        public class Item
        {
            public string Name { get; set; } = null!;
        }
    }

    protected class Context39595(DbContextOptions options) : DbContext(options)
    {
        public class Owner
        {
            public int Id { get; set; }
            public Patch Patch { get; set; } = null!;
        }

        public class Patch
        {
            public string? Title { get; set; }
            public int? Start { get; set; }
        }
    }

    [Theory]
    [InlineData("Text", false)]
    [InlineData("Text", true)]
    [InlineData("Flag", false)]
    [InlineData("Flag", true)]
    [InlineData("Identifier", false)]
    [InlineData("Identifier", true)]
    [InlineData("Values", false)]
    [InlineData("Values", true)]
    public virtual async Task Partial_json_update_uses_executing_context(string property, bool async)
    {
        var factory = await InitializeNonSharedTest<JsonConverterContext>();
        await using (var context = factory.CreateDbContext())
        {
            context.Marker = "A";
            context.Add(new JsonConverterEntity { Document = new JsonConverterDocument() });
            await context.SaveChangesAsync();
        }

        await using (var context = factory.CreateDbContext())
        {
            context.Marker = "B";
            var entity = await context.Set<JsonConverterEntity>().SingleAsync();
            switch (property)
            {
                case "Text":
                    entity.Document.Text = "updated";
                    break;
                case "Flag":
                    entity.Document.Flag = "updated";
                    break;
                case "Identifier":
                    entity.Document.Identifier = "updated";
                    break;
                case "Values":
                    entity.Document.Values = ["updated"];
                    break;
            }

            TestSqlLoggerFactory.Clear();
            if (async)
            {
                await context.SaveChangesAsync();
            }
            else
            {
                context.SaveChanges();
            }

            Assert.Contains("$." + property, TestSqlLoggerFactory.SqlStatements.Single());
        }

        await using (var context = factory.CreateDbContext())
        {
            context.Marker = "C";
            var document = (await context.Set<JsonConverterEntity>().SingleAsync()).Document;
            Assert.Equal(property == "Text" ? "updated" : "initial", document.Text);
            Assert.Equal(property == "Flag" ? "updated" : "initial", document.Flag);
            Assert.Equal(property == "Identifier" ? "updated" : "initial", document.Identifier);
            Assert.Equal(property == "Values" ? ["updated"] : ["initial"], document.Values);

            var sql = context.GetService<ISqlGenerationHelper>();
            var json = await context.Database.SqlQueryRaw<string>(
                $"SELECT {sql.DelimitIdentifier("Document")} AS {sql.DelimitIdentifier("Value")} FROM {sql.DelimitIdentifier(nameof(JsonConverterEntity))}")
                .SingleAsync();
            using var stored = System.Text.Json.JsonDocument.Parse(json);
            Assert.Equal(property == "Text" ? "updated:B" : "initial:A", stored.RootElement.GetProperty("Text").GetString());
            Assert.Equal(property == "Flag", stored.RootElement.GetProperty("Flag").GetBoolean());
            Assert.Equal(
                property == "Identifier"
                    ? "00000000-0000-0000-0000-00000000000b"
                    : "00000000-0000-0000-0000-00000000000a",
                stored.RootElement.GetProperty("Identifier").GetString(),
                ignoreCase: true);
            Assert.Equal(
                property == "Values" ? "updated:B" : "initial:A",
                stored.RootElement.GetProperty("Values")[0].GetString());
        }
    }

    protected class JsonConverterContext(DbContextOptions options) : DbContext(options)
    {
        public string Marker { get; set; } = "";

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<JsonConverterEntity>().OwnsOne(
                e => e.Document, b =>
                {
                    b.ToJson();
                    b.Property(e => e.Text).HasConversion(new ValueConverter<string, string>(
                        (value, context) => value + ":" + ((JsonConverterContext)context!).Marker,
                        (value, context) => value.Substring(0, value.Length - 2)));
                    b.Property(e => e.Flag).HasConversion(new ValueConverter<string, bool>(
                        (value, context) => ((JsonConverterContext)context!).Marker == "B",
                        (value, context) => value ? "updated" : "initial"));
                    b.Property(e => e.Identifier).HasConversion(new ValueConverter<string, Guid>(
                        (value, context) => ((JsonConverterContext)context!).Marker == "B"
                            ? new Guid("00000000-0000-0000-0000-00000000000b")
                            : new Guid("00000000-0000-0000-0000-00000000000a"),
                        (value, context) => value == new Guid("00000000-0000-0000-0000-00000000000b") ? "updated" : "initial"));
                    b.PrimitiveCollection(e => e.Values).ElementType().HasConversion(
                        new ValueConverter<string, string>(
                            (value, context) => value + ":" + ((JsonConverterContext)context!).Marker,
                            (value, context) => value.Substring(0, value.Length - 2)));
                });
    }

    protected class JsonConverterEntity
    {
        public int Id { get; set; }
        public JsonConverterDocument Document { get; set; } = new();
    }

    protected class JsonConverterDocument
    {
        public string Text { get; set; } = "initial";
        public string Flag { get; set; } = "initial";
        public string Identifier { get; set; } = "initial";
        public List<string> Values { get; set; } = ["initial"];
    }

    [Theory, MemberData(nameof(IsAsyncData))] // Issue #39596
    public virtual async Task Optional_complex_properties_on_sibling_types_sharing_columns_can_be_set_to_null(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<DbContext>(
            onModelCreating: mb =>
            {
                mb.Entity<SharedComplexBase>().HasDiscriminator<int>("Discriminator")
                    .HasValue<SharedComplexA>(0)
                    .HasValue<SharedComplexB>(1);
                mb.Entity<SharedComplexBase>().Property(e => e.Id).ValueGeneratedNever();
                mb.Entity<SharedComplexA>().ComplexProperty(e => e.Value, ConfigureValue);
                mb.Entity<SharedComplexB>().ComplexProperty(e => e.Value, ConfigureValue);
                mb.Entity<SingleComplexBase>().HasDiscriminator<int>("Discriminator").HasValue<SingleComplex>(0);
                mb.Entity<SingleComplexBase>().Property(e => e.Id).ValueGeneratedNever();
                mb.Entity<SingleComplex>().ComplexProperty(e => e.Value, ConfigureValue);
                mb.Entity<PlainComplex>().Property(e => e.Id).ValueGeneratedNever();
                mb.Entity<PlainComplex>().ComplexProperty(e => e.Value, ConfigureValue);
            });

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                context.AddRange(
                    new SharedComplexA { Id = 1, Value = new ComplexValue(1, 2, 3) },
                    new SharedComplexB { Id = 2, Value = new ComplexValue(4, 5, 6) },
                    new SharedComplexB { Id = 3, Value = new ComplexValue(7, 8, 9) },
                    new SingleComplex { Id = 4, Value = new ComplexValue(1, 2, 3) },
                    new PlainComplex { Id = 5, Value = new ComplexValue(1, 2, 3) });
                await context.SaveChangesAsync();
            },
            async context =>
            {
                (await context.Set<SharedComplexA>().SingleAsync()).Value = null;
                (await context.Set<SharedComplexB>().SingleAsync(e => e.Id == 2)).Value = null;
                (await context.Set<SingleComplex>().SingleAsync()).Value = null;
                (await context.Set<PlainComplex>().SingleAsync()).Value = null;

                if (async)
                {
                    await context.SaveChangesAsync();
                }
                else
                {
                    context.SaveChanges();
                }
            },
            async context =>
            {
                var a = await context.Set<SharedComplexA>().SingleAsync();
                Assert.Null(a.Value);
                Assert.Null((await context.Set<SharedComplexB>().SingleAsync(e => e.Id == 2)).Value);
                Assert.Equal(new ComplexValue(7, 8, 9), (await context.Set<SharedComplexB>().SingleAsync(e => e.Id == 3)).Value);
                Assert.Null((await context.Set<SingleComplex>().SingleAsync()).Value);
                Assert.Null((await context.Set<PlainComplex>().SingleAsync()).Value);

                a.Value = new ComplexValue(10, 11, 12);
                if (async)
                {
                    await context.SaveChangesAsync();
                }
                else
                {
                    context.SaveChanges();
                }
            },
            async context =>
                Assert.Equal(new ComplexValue(10, 11, 12), (await context.Set<SharedComplexA>().SingleAsync()).Value));

        static void ConfigureValue(ComplexPropertyBuilder<ComplexValue> builder)
        {
            builder.Property(e => e.Amount).HasColumnName("Amount").HasPrecision(18, 2);
            builder.Property(e => e.Error).HasColumnName("Error").HasPrecision(18, 2);
            builder.Property(e => e.Precision).HasColumnName("Precision");
        }
    }

    private abstract class SharedComplexBase
    {
        public int Id { get; set; }
    }

    private sealed class SharedComplexA : SharedComplexBase
    {
        public ComplexValue? Value { get; set; }
    }

    private sealed class SharedComplexB : SharedComplexBase
    {
        public ComplexValue? Value { get; set; }
    }

    private abstract class SingleComplexBase
    {
        public int Id { get; set; }
    }

    private sealed class SingleComplex : SingleComplexBase
    {
        public ComplexValue? Value { get; set; }
    }

    private sealed class PlainComplex
    {
        public int Id { get; set; }
        public ComplexValue? Value { get; set; }
    }

    private sealed record ComplexValue(decimal Amount, decimal Error, short Precision);

    [Theory, InlineData(false, false), InlineData(true, false), InlineData(false, true), InlineData(true, true)]
    public virtual async Task Custom_JSON_scalar_writer_is_preserved_on_single_property_update(bool async, bool typeMappingDefault)
    {
        var contextFactory = await InitializeNonSharedTest<DbContext>(
            onModelCreating: modelBuilder =>
            {
                var entity = modelBuilder.Entity<JsonScalarOwner>();
                entity.ToTable("JsonScalarOwners");
                entity.Property(e => e.Id).ValueGeneratedNever();
                entity.OwnsOne(
                    e => e.Data, owned =>
                    {
                        owned.ToJson();
                        owned.Property(e => e.Number).HasConversion<string>();
                        owned.Property(e => e.Enabled).HasConversion(new BoolToStringConverter("no", "yes"));
                        owned.Property(e => e.Timestamp).HasConversion(
                            new ValueConverter<DateTime, long>(
                                v => new DateTimeOffset(v).ToUnixTimeMilliseconds(),
                                v => DateTimeOffset.FromUnixTimeMilliseconds(v).UtcDateTime));
                        if (!typeMappingDefault)
                        {
                            owned.Property(e => e.Number).HasJsonValueReaderWriter<JsonStringReaderWriter>();
                            owned.Property(e => e.Enabled).HasJsonValueReaderWriter<JsonStringReaderWriter>();
                            owned.Property(e => e.Timestamp).HasJsonValueReaderWriter<JsonInt64ReaderWriter>();
                        }
                    });
            },
            configureConventions: configurationBuilder =>
            {
                if (typeMappingDefault)
                {
                    configurationBuilder.DefaultTypeMapping<int>().HasJsonValueReaderWriter<JsonStringReaderWriter>();
                    configurationBuilder.DefaultTypeMapping<bool>().HasJsonValueReaderWriter<JsonStringReaderWriter>();
                    configurationBuilder.DefaultTypeMapping<DateTime>().HasJsonValueReaderWriter<JsonInt64ReaderWriter>();
                }
            },
            seed: async context =>
            {
                context.Add(
                    new JsonScalarOwner
                    {
                        Id = 1,
                        Data = new JsonScalarData
                        {
                            Number = 42, Text = "unchanged", EscapedText = "initial",
                            Timestamp = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
                        }
                    });
                await context.SaveChangesAsync();
            });

        await using (var context = contextFactory.CreateDbContext())
        {
            var entity = async
                ? await context.Set<JsonScalarOwner>().SingleAsync()
                : context.Set<JsonScalarOwner>().Single();
            await context.Database.OpenConnectionAsync();
            foreach (var smallNumber in new[] { 1E-30, 1.5E-28 })
            {
                entity.Data.SmallNumber = smallNumber;
                await Save(context);
                var scalar = context.Set<JsonScalarOwner>().AsNoTracking().Select(e => e.Data.SmallNumber);
                Assert.Equal(smallNumber, async ? await scalar.SingleAsync() : scalar.Single());
                await using var command = context.Database.GetDbConnection().CreateCommand();
                command.CommandText = ((RelationalTestStore)NonSharedTestStore)
                    .NormalizeDelimitersInRawString("SELECT [Data] FROM [JsonScalarOwners]");
                using var document = JsonDocument.Parse(
                    Assert.IsType<string>(async ? await command.ExecuteScalarAsync() : command.ExecuteScalar()));
                Assert.Equal(smallNumber, document.RootElement.GetProperty(nameof(JsonScalarData.SmallNumber)).GetDouble());
            }

            entity.Data.Number = 43;
            context.ChangeTracker.DetectChanges();

            Assert.Equal(
                nameof(JsonScalarData.Number),
                Assert.Single(context.Entry(entity.Data).Properties.Where(p => p.IsModified)).Metadata.Name);

            TestSqlLoggerFactory.Clear();
            await Save(context);
            entity.Data.Enabled = true;
            await Save(context);
            entity.Data.Timestamp = new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc);
            await Save(context);
            entity.Data.EscapedText = "a\"b\\c\n";
            await Save(context);
        }

        await using var verificationContext = contextFactory.CreateDbContext();
        await verificationContext.Database.OpenConnectionAsync();
        await using (var command = verificationContext.Database.GetDbConnection().CreateCommand())
        {
            command.CommandText = ((RelationalTestStore)NonSharedTestStore)
                .NormalizeDelimitersInRawString("SELECT [Data] FROM [JsonScalarOwners] WHERE [Id] = 1");
            var json = async ? await command.ExecuteScalarAsync() : command.ExecuteScalar();
            using var document = JsonDocument.Parse(Assert.IsType<string>(json));
            var number = document.RootElement.GetProperty(nameof(JsonScalarData.Number));
            Assert.Equal(JsonValueKind.String, number.ValueKind);
            Assert.Equal("43", number.GetString());
            Assert.Equal("unchanged", document.RootElement.GetProperty(nameof(JsonScalarData.Text)).GetString());
            Assert.Equal("yes", document.RootElement.GetProperty(nameof(JsonScalarData.Enabled)).GetString());
            Assert.Equal(1769904000000L, document.RootElement.GetProperty(nameof(JsonScalarData.Timestamp)).GetInt64());
            Assert.Equal("a\"b\\c\n", document.RootElement.GetProperty(nameof(JsonScalarData.EscapedText)).GetString());
        }

        var updated = async
            ? await verificationContext.Set<JsonScalarOwner>().SingleAsync()
            : verificationContext.Set<JsonScalarOwner>().Single();
        Assert.Equal(1, updated.Id);
        Assert.Equal(43, updated.Data.Number);
        Assert.Equal("unchanged", updated.Data.Text);
        Assert.True(updated.Data.Enabled);
        Assert.Equal(new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc), updated.Data.Timestamp);
        Assert.Equal("a\"b\\c\n", updated.Data.EscapedText);
        Assert.Equal(1.5E-28, updated.Data.SmallNumber);

        async Task Save(DbContext context)
        {
            if (async)
            {
                await context.SaveChangesAsync();
            }
            else
            {
                context.SaveChanges();
            }
        }
    }

    private class JsonScalarOwner
    {
        public int Id { get; set; }
        public JsonScalarData Data { get; set; } = null!;
    }

    private class JsonScalarData
    {
        public int Number { get; set; }
        public string Text { get; set; } = null!;
        public string EscapedText { get; set; } = null!;
        public bool Enabled { get; set; }
        public DateTime Timestamp { get; set; }
        public double SmallNumber { get; set; }
    }

    [Theory, MemberData(nameof(IsAsyncData))] // Issue #29356
    public virtual async Task Principal_and_dependent_roundtrips_with_cycle_breaking(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<DbContext>(
            onModelCreating: mb =>
            {
                mb.Entity<Author>(b => b.HasOne(a => a.AuthorsClub)
                    .WithMany()
                    .HasForeignKey(a => a.AuthorsClubId));

                mb.Entity<Book>(b => b.HasOne(book => book.Author)
                    .WithMany()
                    .HasForeignKey(book => book.AuthorId));
            });

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                context.Add(
                    new Book { Author = new Author { Name = "Alice", AuthorsClub = new AuthorsClub { Name = "AC South" } } });

                await context.SaveChangesAsync();
            },
            async context =>
            {
                AuthorsClub authorsClubNorth = new() { Name = "AC North" };
                Author authorOfTheYear2023 = new() { Name = "Author of the year 2023", AuthorsClub = authorsClubNorth };
                context.Add(authorsClubNorth);
                context.Add(authorOfTheYear2023);

                var book = await context
                    .Set<Book>()
                    .Include(b => b.Author)
                    .SingleAsync();
                var authorOfTheYear2022 = book.Author!;
                book.Author = authorOfTheYear2023;

                context.Remove(authorOfTheYear2022);

                if (async)
                {
                    await context.SaveChangesAsync();
                }
                else
                {
                    context.SaveChanges();
                }
            });
    }

    private class AuthorsClub
    {
        public int Id { get; set; }
        public string? Name { get; set; }
    }

    private class Author
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public int AuthorsClubId { get; set; }
        public AuthorsClub? AuthorsClub { get; set; }
    }

    private class Book
    {
        public int Id { get; set; }
        public string? Title { get; set; }
        public int AuthorId { get; set; }
        public Author? Author { get; set; }
    }

    [Theory, MemberData(nameof(IsAsyncData))] // Issue #29379
    public virtual async Task DbUpdateException_Entries_is_correct_with_multiple_inserts(bool async)
    {
        var contextFactory =
            await InitializeNonSharedTest<DbContext>(onModelCreating: mb => mb.Entity<Blog>().HasIndex(b => b.Name).IsUnique());

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                context.Add(new Blog { Name = "Blog2" });
                await context.SaveChangesAsync();
            },
            async context =>
            {
                context.Add(new Blog { Name = "Blog1" });
                context.Add(new Blog { Name = "Blog2" });
                context.Add(new Blog { Name = "Blog3" });

                var exception = async
                    ? await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync())
                    : Assert.Throws<DbUpdateException>(() => context.SaveChanges());

                var entry = Assert.Single(exception.Entries);

                Assert.Equal("Blog2", ((Blog)entry.Entity).Name);
            });
    }

    public class Blog
    {
        public int Id { get; set; }
        public string? Name { get; set; }
    }

    [Theory, MemberData(nameof(IsAsyncData))] // Issue #38917
    public virtual async Task Reassigning_dependent_with_unique_FK_to_attached_entity_orders_updates_correctly(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<DbContext>(
            onModelCreating: mb => mb.Entity<WorkItemGroup38917>()
                .HasOne(g => g.Color)
                .WithOne(c => c.Group)
                .HasForeignKey<RgbColor38917>("GroupId"),
            seed: async context =>
            {
                var group0 = new WorkItemGroup38917 { Name = "G0" };
                var group1 = new WorkItemGroup38917 { Name = "G1" };
                var color0 = new RgbColor38917 { Id = "0x9a79e4", DisplayName = "red" };
                var color1 = new RgbColor38917 { Id = "0xb4e6b9", DisplayName = "turquoise" };

                group0.Color = color0;
                group1.Color = color1;
                context.AddRange(group0, group1);

                await context.SaveChangesAsync();
            });

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                var g1 = await context.Set<WorkItemGroup38917>()
                    .Include(g => g.Color)
                    .SingleAsync(g => g.Name == "G1");

                var c0 = new RgbColor38917 { Id = "0x9a79e4" };
                context.Attach(c0);
                g1.Color = c0;

                if (async)
                {
                    await context.SaveChangesAsync();
                }
                else
                {
                    context.SaveChanges();
                }
            },
            async context =>
            {
                var g1 = await context.Set<WorkItemGroup38917>()
                    .Include(g => g.Color)
                    .SingleAsync(g => g.Name == "G1");
                Assert.Equal("0x9a79e4", g1.Color!.Id);

                var g0 = await context.Set<WorkItemGroup38917>()
                    .Include(g => g.Color)
                    .SingleAsync(g => g.Name == "G0");
                Assert.Null(g0.Color);
            });
    }

    public class WorkItemGroup38917
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string Name { get; set; } = "";
        public RgbColor38917? Color { get; set; }
    }

    public class RgbColor38917
    {
        public string Id { get; set; } = "";
        public string? DisplayName { get; set; }
        public WorkItemGroup38917? Group { get; set; }
    }

    [Theory, InlineData(false, false), InlineData(false, true), InlineData(true, false), InlineData(true, true)] // Issue #39617
    public virtual async Task Replacing_owned_entity_preserves_on_add_values(bool async, bool changeFloor)
    {
        var contextFactory = await InitializeNonSharedTest<DbContext>(
            onModelCreating: mb => mb.Entity<Customer39617>(b =>
            {
                b.Property(e => e.Id).ValueGeneratedNever();
                b.OwnsOne(e => e.Address, a =>
                {
                    a.Property(e => e.Floor).HasDefaultValue(1);
                    a.Property(e => e.NullableFloor).HasDefaultValue(1);
                    a.Property(e => e.Note).ValueGeneratedOnAdd();
                });
            }));

        var floor = changeFloor ? 4 : 3;
        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                context.Add(
                    new Customer39617
                    {
                        Id = 1,
                        Address = new Address39617 { City = "Paris", Floor = 3, NullableFloor = 7, Note = "back door" }
                    });
                await context.SaveChangesAsync();
            },
            async context =>
            {
                var customer = await context.Set<Customer39617>().SingleAsync();
                customer.Address = new Address39617 { City = "Lyon", Floor = floor, NullableFloor = 7, Note = "back door" };

                if (async)
                {
                    await context.SaveChangesAsync();
                }
                else
                {
                    context.SaveChanges();
                }

                Assert.Equal(floor, customer.Address.Floor);
                Assert.Equal(7, customer.Address.NullableFloor);
                Assert.Equal("back door", customer.Address.Note);
            },
            async context =>
            {
                var customer = await context.Set<Customer39617>().SingleAsync();
                Assert.Equal("Lyon", customer.Address.City);
                Assert.Equal(floor, customer.Address.Floor);
                Assert.Equal(7, customer.Address.NullableFloor);
                Assert.Equal("back door", customer.Address.Note);
            });
    }

    [Theory, InlineData(false, false), InlineData(false, true), InlineData(true, false), InlineData(true, true)] // Issue #39617
    public virtual async Task Readding_entity_with_same_key_preserves_on_add_values(bool async, bool changeQuantity)
    {
        var contextFactory = await InitializeNonSharedTest<DbContext>(
            onModelCreating: mb => mb.Entity<OrderLine39617>(b =>
            {
                b.HasKey(e => new { e.OrderId, e.ProductId });
                b.Property(e => e.Quantity).HasDefaultValue(1);
                b.Property(e => e.Note).HasDefaultValue("none");
            }));

        var quantity = changeQuantity ? 6 : 5;
        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                context.Add(new OrderLine39617 { OrderId = 1, ProductId = 10, Quantity = 5, Note = "original" });
                await context.SaveChangesAsync();
            },
            async context =>
            {
                context.Remove(await context.Set<OrderLine39617>().SingleAsync());
                var line = new OrderLine39617 { OrderId = 1, ProductId = 10, Quantity = quantity, Note = "original" };
                context.Add(line);

                if (async)
                {
                    await context.SaveChangesAsync();
                }
                else
                {
                    context.SaveChanges();
                }

                Assert.Equal(quantity, line.Quantity);
                Assert.Equal("original", line.Note);
            },
            async context =>
            {
                var line = await context.Set<OrderLine39617>().SingleAsync();
                Assert.Equal(quantity, line.Quantity);
                Assert.Equal("original", line.Note);
            });
    }

    [Theory, InlineData(false, false), InlineData(false, true), InlineData(true, false), InlineData(true, true)] // Issue #39617
    public virtual async Task Replacing_owned_entity_preserves_modified_shared_column_value(bool async, bool setNull)
    {
        var contextFactory = await InitializeNonSharedTest<DbContext>(
            onModelCreating: mb => mb.Entity<SharedCustomer39617>(b =>
            {
                b.Property(e => e.Id).ValueGeneratedNever();
                b.Property(e => e.Note).HasColumnName("Note").HasDefaultValue("none");
                b.OwnsOne(e => e.Address, a => a.Property(e => e.Note).HasColumnName("Note").HasDefaultValue("none"));
            }));

        var note = setNull ? null : "updated";
        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                context.Add(
                    new SharedCustomer39617
                    {
                        Id = 1,
                        Note = "original",
                        Address = new SharedAddress39617 { City = "Paris", Note = "original" }
                    });
                await context.SaveChangesAsync();
            },
            async context =>
            {
                var customer = await context.Set<SharedCustomer39617>().SingleAsync();
                customer.Note = note;
                customer.Address = new SharedAddress39617 { City = "Lyon", Note = "original" };

                if (async)
                {
                    await context.SaveChangesAsync();
                }
                else
                {
                    context.SaveChanges();
                }

                Assert.Equal(note, customer.Note);
                Assert.Equal(note, customer.Address.Note);
            },
            async context =>
            {
                var customer = await context.Set<SharedCustomer39617>().SingleAsync();
                Assert.Equal("Lyon", customer.Address.City);
                Assert.Equal(note, customer.Note);
                Assert.Equal(note, customer.Address.Note);
            });
    }

    private class Customer39617
    {
        public int Id { get; set; }
        public Address39617 Address { get; set; } = null!;
    }

    private class Address39617
    {
        public string City { get; set; } = "";
        public int Floor { get; set; }
        public int? NullableFloor { get; set; }
        public string? Note { get; set; }
    }

    private class OrderLine39617
    {
        public int OrderId { get; set; }
        public int ProductId { get; set; }
        public int Quantity { get; set; }
        public string? Note { get; set; }
    }

    private class SharedCustomer39617
    {
        public int Id { get; set; }
        public string? Note { get; set; }
        public SharedAddress39617 Address { get; set; } = null!;
    }

    private class SharedAddress39617
    {
        public string City { get; set; } = "";
        public string? Note { get; set; }
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Update_entity_with_not_loaded_property_excludes_column_from_SQL(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<DbContext>(
            onModelCreating: mb => mb.Entity<BlogWithDescription>(b => b.Property(e => e.Description).Metadata.IsAutoLoaded = false),
            seed: async context =>
            {
                context.Add(new BlogWithDescription { Name = "EF Blog", Description = "Original description" });
                await context.SaveChangesAsync();
            });

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                var blog = new BlogWithDescription { Id = 1, Name = "Updated Blog" };
                context.Update(blog);

                var entry = context.Entry(blog);
                // Description starts as not-loaded (IsAutoLoaded = false)
                Assert.False(entry.Property(e => e.Description).IsLoaded);
                Assert.False(entry.Property(e => e.Description).IsModified);
                if (async)
                {
                    await context.SaveChangesAsync();
                }
                else
                {
                    context.SaveChanges();
                }
            },
            async context =>
            {
                var blog = await context.Set<BlogWithDescription>().SingleAsync();
                Assert.Equal("Updated Blog", blog.Name);

                // Description is not auto-loaded, so it should be null (sentinel) in the materialized entity
                Assert.Null(blog.Description);

                // Verify the data is correct in the database by explicitly projecting the non-auto-loaded property
                var description = await context.Set<BlogWithDescription>()
                    .Where(b => b.Description == "Original description")
                    .Select(b => b.Description)
                    .SingleAsync();
                Assert.Equal("Original description", description);
            });
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Save_and_query_with_partially_loaded_primitive_collection(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<DbContext>(
            onModelCreating: mb => mb.Entity<BlogWithTags>(b =>
            {
                b.Property(e => e.Tags).Metadata.IsAutoLoaded = false;
                b.Property(e => e.Tags).Metadata.Sentinel = new List<string>();
            }),
            seed: async context =>
            {
                context.Add(new BlogWithTags { Name = "EF Blog", Tags = ["efcore", "dotnet"] });
                await context.SaveChangesAsync();
            });

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                var blog = new BlogWithTags { Id = 1, Name = "Updated Blog" };
                context.Update(blog);

                var entry = context.Entry(blog);
                Assert.False(entry.Property(e => e.Tags).IsLoaded);
                Assert.False(entry.Property(e => e.Tags).IsModified);

                if (async)
                {
                    await context.SaveChangesAsync();
                }
                else
                {
                    context.SaveChanges();
                }
            },
            async context =>
            {
                var blog = await context.Set<BlogWithTags>().SingleAsync();
                Assert.Equal("Updated Blog", blog.Name);
                // Tags is not auto-loaded, so it should be the empty sentinel in the materialized entity
                Assert.Empty(blog.Tags);
            });
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Query_with_not_auto_loaded_property_tracked(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<DbContext>(
            onModelCreating: mb => mb.Entity<BlogWithDescription>(b => b.Property(e => e.Description).Metadata.IsAutoLoaded = false),
            seed: async context =>
            {
                context.Add(new BlogWithDescription { Name = "EF Blog", Description = "Some description" });
                await context.SaveChangesAsync();
            });

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                var blog = async
                    ? await context.Set<BlogWithDescription>().SingleAsync()
                    : context.Set<BlogWithDescription>().Single();

                // The non-auto-loaded property should not have been fetched
                Assert.Null(blog.Description);

                // The change tracker should know the property is not loaded
                var entry = context.Entry(blog);
                Assert.False(entry.Property(e => e.Description).IsLoaded);
            });
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Query_with_not_auto_loaded_property_no_tracking(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<DbContext>(
            onModelCreating: mb => mb.Entity<BlogWithDescription>(b => b.Property(e => e.Description).Metadata.IsAutoLoaded = false),
            seed: async context =>
            {
                context.Add(new BlogWithDescription { Name = "EF Blog", Description = "Some description" });
                await context.SaveChangesAsync();
            });

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                var blog = async
                    ? await context.Set<BlogWithDescription>().AsNoTracking().SingleAsync()
                    : context.Set<BlogWithDescription>().AsNoTracking().Single();

                // The non-auto-loaded property should not have been fetched, and retains its default/sentinel value
                Assert.Null(blog.Description);
            });
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Explicit_select_of_not_auto_loaded_property(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<DbContext>(
            onModelCreating: mb => mb.Entity<BlogWithDescription>(b => b.Property(e => e.Description).Metadata.IsAutoLoaded = false),
            seed: async context =>
            {
                context.Add(new BlogWithDescription { Name = "EF Blog", Description = "Some description" });
                await context.SaveChangesAsync();
            });

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                // Explicitly projecting the non-auto-loaded property should still work
                var description = async
                    ? await context.Set<BlogWithDescription>().Select(b => b.Description).SingleAsync()
                    : context.Set<BlogWithDescription>().Select(b => b.Description).Single();

                Assert.Equal("Some description", description);
            });
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Where_on_not_auto_loaded_property(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<DbContext>(
            onModelCreating: mb => mb.Entity<BlogWithDescription>(b => b.Property(e => e.Description).Metadata.IsAutoLoaded = false),
            seed: async context =>
            {
                context.Add(new BlogWithDescription { Name = "EF Blog", Description = "Some description" });
                await context.SaveChangesAsync();
            });

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                // Filtering on a non-auto-loaded property should work; the property must be available in the subquery
                var blog = async
                    ? await context.Set<BlogWithDescription>().Where(b => b.Description == "Some description").SingleAsync()
                    : context.Set<BlogWithDescription>().Where(b => b.Description == "Some description").Single();

                Assert.Equal("EF Blog", blog.Name);

                // The non-auto-loaded property should still not be in the entity projection
                Assert.Null(blog.Description);
            });
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Query_with_not_auto_loaded_primitive_collection(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<DbContext>(
            onModelCreating: mb => mb.Entity<BlogWithTags>(b =>
            {
                b.Property(e => e.Tags).Metadata.IsAutoLoaded = false;
                b.Property(e => e.Tags).Metadata.Sentinel = new List<string>();
            }),
            seed: async context =>
            {
                context.Add(new BlogWithTags { Name = "EF Blog", Tags = ["efcore", "dotnet"] });
                await context.SaveChangesAsync();
            });

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                var blog = async
                    ? await context.Set<BlogWithTags>().SingleAsync()
                    : context.Set<BlogWithTags>().Single();

                // The non-auto-loaded primitive collection should not have been fetched
                Assert.Empty(blog.Tags);
            });
    }

    private class BlogWithDescription
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public string? Description { get; set; }
    }

    private class BlogWithTags
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public List<string> Tags { get; set; } = [];
    }

    [Theory, MemberData(nameof(IsAsyncData))] // Issue #36059
    public virtual async Task Replacing_owned_entity_with_FK_to_another_entity(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<DbContext>(
            onModelCreating: mb =>
            {
                mb.Entity<Document36059>(b => b.OwnsOne(
                    d => d.File, fb =>
                    {
                        fb.Property(f => f.Id).ValueGeneratedNever();
                        fb.HasOne(f => f.Content)
                            .WithMany()
                            .HasForeignKey(f => f.ContentId)
                            .IsRequired()
                            .OnDelete(DeleteBehavior.Restrict);
                    }));

                mb.Entity<Content36059>(b => b.Property(c => c.Id).ValueGeneratedNever());
            });

        var oldContentId = Guid.NewGuid();
        var newContentId = Guid.NewGuid();
        var documentId = Guid.NewGuid();
        var oldFileId = Guid.NewGuid();
        var newFileId = Guid.NewGuid();

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                context.Add(
                    new Document36059
                    {
                        Id = documentId,
                        File = new File36059
                        {
                            Id = oldFileId,
                            Name = "old.jpg",
                            ContentId = oldContentId,
                            Content = new Content36059 { Id = oldContentId, Data = "initial" }
                        }
                    });

                await context.SaveChangesAsync();
            },
            async context =>
            {
                var document = await context.Set<Document36059>()
                    .Include(d => d.File)
                    .SingleAsync(d => d.Id == documentId);

                document.File = new File36059
                {
                    Id = newFileId,
                    Name = "new.png",
                    ContentId = newContentId,
                    Content = new Content36059 { Id = newContentId, Data = "updated" }
                };

                context.Set<Content36059>().Remove(new Content36059 { Id = oldContentId });

                if (async)
                {
                    await context.SaveChangesAsync();
                }
                else
                {
                    context.SaveChanges();
                }
            },
            async context =>
            {
                var document = await context.Set<Document36059>()
                    .Include(d => d.File)
                    .SingleAsync(d => d.Id == documentId);

                Assert.NotNull(document.File);
                Assert.Equal(newFileId, document.File.Id);
                Assert.Equal("new.png", document.File.Name);
                Assert.Equal(newContentId, document.File.ContentId);

                Assert.Null(await context.Set<Content36059>().SingleOrDefaultAsync(c => c.Id == oldContentId));
                Assert.NotNull(await context.Set<Content36059>().SingleOrDefaultAsync(c => c.Id == newContentId));
            });
    }

    private class Document36059
    {
        public Guid Id { get; set; }
        public File36059? File { get; set; }
    }

    private class File36059
    {
        public Guid Id { get; set; }
        public required string Name { get; set; }
        public Guid ContentId { get; set; }
        public required Content36059 Content { get; set; }
    }

    private class Content36059
    {
        public Guid Id { get; set; }
        public string? Data { get; set; }
    }

    public enum NullableJsonCollectionValue
    {
        Null,
        Empty,
        WithElements
    }

    public enum NullableJsonCollectionQuery
    {
        Tracking,
        NoTracking,
        NoTrackingWithIdentityResolution,
        ProjectionWithEntity
    }

    public static readonly IEnumerable<object[]> IsAsyncAndNotifyingStrategyData =
        from a in new[] { false, true }
        from strategy in NotifyingStrategies
        select new object[] { a, strategy };

    public static readonly IEnumerable<object[]> IsAsyncNotifyingStrategyAndBoolData =
        from a in new[] { false, true }
        from strategy in NotifyingStrategies
        from b in new[] { false, true }
        select new object[] { a, strategy, b };

    private static ChangeTrackingStrategy[] NotifyingStrategies
        =>
        [
            ChangeTrackingStrategy.ChangedNotifications,
            ChangeTrackingStrategy.ChangingAndChangedNotifications,
            ChangeTrackingStrategy.ChangingAndChangedNotificationsWithOriginalValues
        ];

    [Theory, MemberData(nameof(NullableJsonCollectionChangeData))] // Issue #33452
    public virtual async Task Nullable_json_collection_change_is_saved(
        bool async,
        NullableJsonCollectionValue from,
        NullableJsonCollectionValue to,
        bool alsoModifyName)
    {
        var contextFactory = await InitializeNullableJsonCollectionTest();

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                // The concurrency token makes the update check it, as well as the key
                context.Add(new NullableJsonParent { Name = "A", Token = "T1", Children = CreateChildren(from) });
                await context.SaveChangesAsync();
            },
            async context =>
            {
                var parent = await context.Set<NullableJsonParent>().SingleAsync();
                AssertChildren(from, parent.Children);

                if (alsoModifyName)
                {
                    parent.Name = "B";
                }

                parent.Children = CreateChildren(to);
                await SaveChanges(context, async);
            },
            async context =>
            {
                var parent = await context.Set<NullableJsonParent>().SingleAsync();
                AssertChildren(to, parent.Children);
                Assert.Equal(alsoModifyName ? "B" : "A", parent.Name);
                Assert.Equal("T1", parent.Token);
            });

        static List<JsonChild>? CreateChildren(NullableJsonCollectionValue value)
            => value switch
            {
                NullableJsonCollectionValue.Null => null,
                NullableJsonCollectionValue.Empty => [],
                _ => [new JsonChild { Name = "C1" }]
            };

        static void AssertChildren(NullableJsonCollectionValue value, List<JsonChild>? children)
        {
            switch (value)
            {
                case NullableJsonCollectionValue.Null:
                    Assert.Null(children);
                    break;
                case NullableJsonCollectionValue.Empty:
                    Assert.NotNull(children);
                    Assert.Empty(children);
                    break;
                default:
                    Assert.Equal(["C1"], children!.Select(c => c.Name));
                    break;
            }
        }
    }

    public static readonly IEnumerable<object[]> NullableJsonCollectionChangeData =
        from a in new[] { false, true }
        from row in new object[][]
        {
            [NullableJsonCollectionValue.Empty, NullableJsonCollectionValue.Null, false],
            [NullableJsonCollectionValue.Empty, NullableJsonCollectionValue.Null, true],
            [NullableJsonCollectionValue.Null, NullableJsonCollectionValue.Empty, false],
            [NullableJsonCollectionValue.Null, NullableJsonCollectionValue.Empty, true],
            [NullableJsonCollectionValue.Null, NullableJsonCollectionValue.WithElements, false],
            [NullableJsonCollectionValue.WithElements, NullableJsonCollectionValue.Null, false]
        }
        select new object[] { a, row[0], row[1], row[2] };

    [Theory, InlineData(false, false), InlineData(false, true), InlineData(true, false), InlineData(true, true)] // Issue #33452
    public virtual async Task Nullable_json_collection_nested_in_a_json_reference_changed_from_empty_to_null_is_saved(
        bool async,
        bool alsoModifyReference)
    {
        var contextFactory = await InitializeNullableJsonCollectionTest();

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                context.Add(new NullableJsonParent { Name = "A", Reference = new JsonReference { Name = "R", Items = [] } });
                await context.SaveChangesAsync();
            },
            async context =>
            {
                var parent = await context.Set<NullableJsonParent>().SingleAsync();
                Assert.NotNull(parent.Reference!.Items);
                Assert.Empty(parent.Reference.Items);

                if (alsoModifyReference)
                {
                    parent.Reference.Name = "R2";
                }

                parent.Reference.Items = null;
                await SaveChanges(context, async);
            },
            async context =>
            {
                var parent = await context.Set<NullableJsonParent>().SingleAsync();
                Assert.Null(parent.Reference!.Items);
                Assert.Equal(alsoModifyReference ? "R2" : "R", parent.Reference.Name);
            });
    }

    [Theory, InlineData(false, false), InlineData(false, true), InlineData(true, false), InlineData(true, true)] // Issue #33452
    public virtual async Task Nullable_json_collection_nested_in_a_json_reference_changed_from_null_is_saved(bool async, bool withElements)
    {
        var contextFactory = await InitializeNullableJsonCollectionTest();

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                context.Add(new NullableJsonParent { Name = "A", Reference = new JsonReference { Name = "R", Items = null } });
                await context.SaveChangesAsync();
            },
            async context =>
            {
                var parent = await context.Set<NullableJsonParent>().SingleAsync();
                Assert.Null(parent.Reference!.Items);

                parent.Reference.Items = withElements ? [new JsonChild { Name = "C1" }] : [];
                await SaveChanges(context, async);
            },
            async context =>
            {
                var parent = await context.Set<NullableJsonParent>().SingleAsync();
                Assert.NotNull(parent.Reference!.Items);
                Assert.Equal(withElements ? ["C1"] : Array.Empty<string?>(), parent.Reference.Items.Select(c => c.Name));
                Assert.Equal("R", parent.Reference.Name);
            });
    }

    [Theory, MemberData(nameof(IsAsyncData))] // Issue #33452
    public virtual async Task Nullable_json_collection_nested_in_json_collection_elements_changed_from_empty_to_null_is_saved(bool async)
    {
        var contextFactory = await InitializeNullableJsonCollectionTest();

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                context.Add(
                    new NullableJsonParent
                    {
                        Name = "A",
                        Outer =
                        [
                            new JsonOuterItem { Name = "O1", Inner = [] },
                            new JsonOuterItem { Name = "O2", Inner = [] }
                        ]
                    });
                await context.SaveChangesAsync();
            },
            async context =>
            {
                var parent = await context.Set<NullableJsonParent>().SingleAsync();
                Assert.NotNull(parent.Outer);
                Assert.Equal(2, parent.Outer.Count);
                Assert.All(parent.Outer, i => Assert.NotNull(i.Inner));

                parent.Outer[0].Inner = null;
                await SaveChanges(context, async);
            },
            async context =>
            {
                var parent = await context.Set<NullableJsonParent>().SingleAsync();
                Assert.NotNull(parent.Outer);
                Assert.Equal(2, parent.Outer.Count);
                Assert.Null(parent.Outer[0].Inner);
                Assert.NotNull(parent.Outer[1].Inner);
                Assert.Empty(parent.Outer[1].Inner!);
            });
    }

    [Theory, InlineData(false, false), InlineData(false, true), InlineData(true, false), InlineData(true, true)] // Issue #33452
    public virtual async Task Nullable_json_collection_nested_in_json_collection_elements_changed_from_null_is_saved(
        bool async,
        bool withElements)
    {
        var contextFactory = await InitializeNullableJsonCollectionTest();

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                context.Add(
                    new NullableJsonParent
                    {
                        Name = "A",
                        Outer =
                        [
                            new JsonOuterItem { Name = "O1", Inner = null },
                            new JsonOuterItem { Name = "O2", Inner = null }
                        ]
                    });
                await context.SaveChangesAsync();
            },
            async context =>
            {
                var parent = await context.Set<NullableJsonParent>().SingleAsync();
                Assert.NotNull(parent.Outer);
                Assert.Equal(2, parent.Outer.Count);
                Assert.All(parent.Outer, i => Assert.Null(i.Inner));

                parent.Outer[0].Inner = withElements ? [new JsonChild { Name = "C1" }] : [];
                await SaveChanges(context, async);
            },
            async context =>
            {
                var parent = await context.Set<NullableJsonParent>().SingleAsync();
                Assert.NotNull(parent.Outer);
                Assert.Equal(2, parent.Outer.Count);
                Assert.NotNull(parent.Outer[0].Inner);
                Assert.Equal(withElements ? ["C1"] : Array.Empty<string?>(), parent.Outer[0].Inner!.Select(c => c.Name));
                Assert.Null(parent.Outer[1].Inner);
            });
    }

    [Theory, MemberData(nameof(IsAsyncData))] // Issue #33452
    public virtual async Task Nullable_json_collection_declared_on_a_derived_type_changed_to_null_is_saved(bool async)
    {
        var contextFactory = await InitializeNullableJsonCollectionTest();

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                context.Add(new NullableJsonParent { Name = "Base" });
                context.Add(new NullableJsonDerivedParent { Name = "Derived", DerivedChildren = [] });
                await context.SaveChangesAsync();
            },
            async context =>
            {
                var derived = await context.Set<NullableJsonDerivedParent>().SingleAsync();
                Assert.NotNull(derived.DerivedChildren);
                Assert.Empty(derived.DerivedChildren);

                derived.DerivedChildren = null;
                await SaveChanges(context, async);
            },
            async context =>
            {
                var all = await context.Set<NullableJsonParent>().OrderBy(e => e.Name).ToListAsync();
                Assert.Equal(2, all.Count);
                Assert.Equal("Base", all[0].Name);
                Assert.IsType<NullableJsonDerivedParent>(all[1]);
                Assert.Null(((NullableJsonDerivedParent)all[1]).DerivedChildren);
            });
    }

    [Theory, MemberData(nameof(IsAsyncAndQueryKindData))] // Issue #33452
    public virtual async Task Nullable_json_collection_stored_as_null_or_empty_is_loaded_as_null_or_empty(
        bool async,
        NullableJsonCollectionQuery queryKind)
    {
        var contextFactory = await InitializeNullableJsonCollectionTest();

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                // InitializedChildren is initialized to an empty collection, which must not hide a stored null
                context.Add(
                    new NullableJsonParent
                    {
                        Name = "Null",
                        Children = null,
                        InitializedChildren = null,
                        Reference = new JsonReference { Name = "R1", Items = null },
                        Outer = [new JsonOuterItem { Name = "O1", Inner = null }, new JsonOuterItem { Name = "O2", Inner = [] }]
                    });
                context.Add(
                    new NullableJsonParent
                    {
                        Name = "Empty",
                        Children = [],
                        InitializedChildren = [],
                        Reference = new JsonReference { Name = "R2", Items = [] },
                        Outer = []
                    });
                await context.SaveChangesAsync();
            },
            async context =>
            {
                var query = context.Set<NullableJsonParent>().OrderBy(p => p.Name);
                var parents = queryKind switch
                {
                    NullableJsonCollectionQuery.Tracking => await QueryList(query, async),
                    NullableJsonCollectionQuery.NoTracking => await QueryList(query.AsNoTracking(), async),
                    NullableJsonCollectionQuery.NoTrackingWithIdentityResolution
                        => await QueryList(query.AsNoTrackingWithIdentityResolution(), async),
                    _ => (await QueryList(query.Select(p => new { Parent = p, p.Name }), async)).Select(r => r.Parent).ToList()
                };

                Assert.Equal(2, parents.Count);

                Assert.Equal("Empty", parents[0].Name);
                Assert.NotNull(parents[0].Children);
                Assert.Empty(parents[0].Children!);
                Assert.NotNull(parents[0].InitializedChildren);
                Assert.Empty(parents[0].InitializedChildren!);
                Assert.NotNull(parents[0].Reference!.Items);
                Assert.Empty(parents[0].Reference!.Items!);
                Assert.NotNull(parents[0].Outer);
                Assert.Empty(parents[0].Outer!);

                Assert.Equal("Null", parents[1].Name);
                Assert.Null(parents[1].Children);
                Assert.Null(parents[1].InitializedChildren);
                Assert.Equal("R1", parents[1].Reference!.Name);
                Assert.Null(parents[1].Reference!.Items);
                Assert.Equal(["O1", "O2"], parents[1].Outer!.Select(o => o.Name));
                Assert.Null(parents[1].Outer![0].Inner);
                Assert.NotNull(parents[1].Outer![1].Inner);
                Assert.Empty(parents[1].Outer![1].Inner!);

                switch (queryKind)
                {
                    case NullableJsonCollectionQuery.Tracking:
                        // Querying the tracked entities again doesn't detect a change of the collections
                        Assert.Equal(parents, await query.ToListAsync());
                        Assert.False(context.ChangeTracker.HasChanges());
                        break;
                    case NullableJsonCollectionQuery.ProjectionWithEntity:
                        Assert.False(context.ChangeTracker.HasChanges());
                        break;
                    default:
                        Assert.Empty(context.ChangeTracker.Entries());
                        break;
                }
            });
    }

    [Theory, InlineData(false), InlineData(true)] // Issue #33452
    public virtual async Task Comparing_a_nullable_json_collection_to_null_compares_the_collection(bool async)
    {
        var contextFactory = await InitializeNullableJsonCollectionTest();

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                context.Add(
                    new NullableJsonParent
                    {
                        Name = "Null",
                        Children = null,
                        Reference = new JsonReference { Items = null },
                        Outer = [new JsonOuterItem { Inner = null }]
                    });
                context.Add(
                    new NullableJsonParent
                    {
                        Name = "Empty",
                        Children = [],
                        Reference = new JsonReference { Items = [] },
                        Outer = [new JsonOuterItem { Inner = [] }]
                    });
                await context.SaveChangesAsync();
            },
            async context =>
            {
                var set = context.Set<NullableJsonParent>();

                Assert.Equal(["Null"], await QueryList(set.Where(p => p.Children == null).Select(p => p.Name), async));
                Assert.Equal(["Empty"], await QueryList(set.Where(p => p.Children != null).Select(p => p.Name), async));
                Assert.Equal(["Null"], await QueryList(set.Where(p => p.Reference!.Items == null).Select(p => p.Name), async));
                Assert.Equal(["Empty"], await QueryList(set.Where(p => p.Reference!.Items != null).Select(p => p.Name), async));
                Assert.Equal(["Null"], await QueryList(set.Where(p => p.Outer!.Any(o => o.Inner == null)).Select(p => p.Name), async));
                Assert.Equal(["Empty"], await QueryList(set.Where(p => p.Outer!.Any(o => o.Inner != null)).Select(p => p.Name), async));
                Assert.Equal(["Null"], await QueryList(set.Where(p => null == p.Children).Select(p => p.Name), async));
                Assert.Equal(["Null"], await QueryList(set.Where(p => Equals(p.Children, null)).Select(p => p.Name), async));
                // The elements of this collection have a nested collection
                Assert.Empty(await QueryList(set.Where(p => p.Outer == null).Select(p => p.Name), async));
                Assert.Equal(
                    [false, true], await QueryList(set.OrderBy(p => p.Name).Select(p => p.Children == null), async));
            });
    }

    public static readonly IEnumerable<object[]> IsAsyncAndQueryKindData =
        from a in new[] { false, true }
        from queryKind in Enum.GetValues<NullableJsonCollectionQuery>()
        select new object[] { a, queryKind };

    [Theory, InlineData(false, false), InlineData(false, true), InlineData(true, false), InlineData(true, true)] // Issue #33452
    public virtual async Task Nullable_json_collection_missing_from_the_stored_json_is_loaded_as_null(bool async, bool tracking)
    {
        var contextFactory = await InitializeNullableJsonCollectionTest();

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                context.Add(
                    new NullableJsonParent
                    {
                        Name = "A",
                        Reference = new JsonReference { Name = "R", Items = [] },
                        Outer = [new JsonOuterItem { Name = "O1", Inner = [] }]
                    });
                await context.SaveChangesAsync();

                // Written as if by something other than EF, leaving out the properties of the collections instead of writing null
                await SetColumnValueAsync(context, "NullableJsonParent", "Reference", """'{"Name":"R"}'""");
                await SetColumnValueAsync(context, "NullableJsonParent", "Outer", """'[{"Name":"O1"}]'""");
            },
            async context =>
            {
                var query = context.Set<NullableJsonParent>();
                var parent = await QuerySingle(tracking ? query : query.AsNoTracking(), async);

                // A missing property is read the same way as a property stored as null
                Assert.Equal("R", parent.Reference!.Name);
                Assert.Null(parent.Reference.Items);
                Assert.Equal("O1", Assert.Single(parent.Outer!).Name);
                Assert.Null(parent.Outer![0].Inner);

                if (!tracking)
                {
                    Assert.Empty(context.ChangeTracker.Entries());
                    return;
                }

                Assert.False(context.ChangeTracker.HasChanges());

                // An unrelated change doesn't rewrite the columns that contain the missing collections
                parent.Name = "B";
                await SaveChanges(context, async);

                Assert.Null(parent.Reference.Items);
                Assert.Null(parent.Outer[0].Inner);
                Assert.False(context.ChangeTracker.HasChanges());
            },
            async context =>
            {
                var parent = await context.Set<NullableJsonParent>().SingleAsync();
                Assert.Equal(tracking ? "B" : "A", parent.Name);
                Assert.Null(parent.Reference!.Items);
                Assert.Null(Assert.Single(parent.Outer!).Inner);
            });
    }

    public static readonly IEnumerable<object[]> IsAsyncAndQueryTrackingBehaviorData =
        from a in new[] { false, true }
        from trackingBehavior in Enum.GetValues<QueryTrackingBehavior>()
        select new object[] { a, trackingBehavior };

    [Theory, MemberData(nameof(IsAsyncAndQueryTrackingBehaviorData))] // Issue #39060
    public virtual async Task Required_json_collection_missing_from_the_stored_json_is_loaded_as_empty(
        bool async,
        QueryTrackingBehavior trackingBehavior)
    {
        var contextFactory = await InitializeRequiredNestedJsonCollectionTest();

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                await AddRequiredNestedJsonParent(context);

                // Written as if before the collections were added to the model. The second element has the property, so this also covers
                // the collection of one element not carrying over to the next one.
                await SetColumnValueAsync(context, "RequiredNestedJsonParent", "Reference", """'{"Name":"R"}'""");
                await SetColumnValueAsync(
                    context, "RequiredNestedJsonParent", "Outer",
                    """'[{"Name":"O1"},{"Name":"O2","Inner":[{"Name":"I"}]},{"Name":"O3"}]'""");
            },
            async context => AssertRequiredNestedJsonParent(
                context,
                await QuerySingle(context.Set<RequiredNestedJsonParent>().AsTracking(trackingBehavior), async),
                trackingBehavior));
    }

    [Theory, MemberData(nameof(IsAsyncAndQueryTrackingBehaviorData))] // Issue #39060
    public virtual async Task Required_json_collection_stored_as_null_is_loaded_as_null(
        bool async,
        QueryTrackingBehavior trackingBehavior)
    {
        var contextFactory = await InitializeRequiredNestedJsonCollectionTest();

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                await AddRequiredNestedJsonParent(context);

                await SetColumnValueAsync(context, "RequiredNestedJsonParent", "Reference", """'{"Name":"R","Items":null}'""");
                await SetColumnValueAsync(
                    context, "RequiredNestedJsonParent", "Outer",
                    """'[{"Name":"O1","Inner":null},{"Name":"O2","Inner":[{"Name":"I"}]},{"Name":"O3","Inner":null}]'""");
            },
            async context =>
            {
                var parent = await QuerySingle(context.Set<RequiredNestedJsonParent>().AsTracking(trackingBehavior), async);

                // Unlike a missing property, null is a value that was stored, so it's kept
                Assert.Equal("R", parent.Reference.Name);
                Assert.Null(parent.Reference.Items);
                Assert.Equal(["O1", "O2", "O3"], parent.Outer.Select(o => o.Name));
                Assert.Null(parent.Outer[0].Inner);
                Assert.Equal("I", Assert.Single(parent.Outer[1].Inner).Name);
                Assert.Null(parent.Outer[2].Inner);
            });
    }

    [Theory, InlineData(false), InlineData(true)] // Issue #39060
    public virtual async Task Save_changes_after_loading_required_json_collection_missing_from_the_stored_json(bool async)
    {
        var contextFactory = await InitializeRequiredNestedJsonCollectionTest();

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                await AddRequiredNestedJsonParent(context);

                await SetColumnValueAsync(context, "RequiredNestedJsonParent", "Reference", """'{"Name":"R"}'""");
                await SetColumnValueAsync(context, "RequiredNestedJsonParent", "Outer", """'[{"Name":"O1"}]'""");
            },
            async context =>
            {
                var parent = await QuerySingle(context.Set<RequiredNestedJsonParent>(), async);

                // An unrelated change doesn't rewrite the columns that contain the missing collections
                parent.Name = "B";
                await SaveChanges(context, async);

                parent.Reference.Items.Add(new JsonChild { Name = "I1" });
                parent.Outer[0].Inner.Add(new JsonChild { Name = "I2" });
                await SaveChanges(context, async);
            },
            async context =>
            {
                var parent = await QuerySingle(context.Set<RequiredNestedJsonParent>(), async);

                Assert.Equal("B", parent.Name);
                Assert.Equal("I1", Assert.Single(parent.Reference.Items).Name);
                Assert.Equal("I2", Assert.Single(Assert.Single(parent.Outer).Inner).Name);
            });
    }

    [Theory, InlineData(false), InlineData(true)] // Issue #39060
    public virtual async Task Querying_again_keeps_items_added_to_required_json_collection_missing_from_the_stored_json(bool async)
    {
        var contextFactory = await InitializeRequiredNestedJsonCollectionTest();

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                await AddRequiredNestedJsonParent(context);

                await SetColumnValueAsync(context, "RequiredNestedJsonParent", "Reference", """'{"Name":"R"}'""");
                await SetColumnValueAsync(context, "RequiredNestedJsonParent", "Outer", """'[{"Name":"O1"}]'""");
            },
            async context =>
            {
                var parent = await QuerySingle(context.Set<RequiredNestedJsonParent>(), async);
                parent.Reference.Items.Add(new JsonChild { Name = "I1" });
                parent.Outer[0].Inner.Add(new JsonChild { Name = "I2" });

                // The property is still missing from the document, but the owners are already tracked
                Assert.Same(parent, await QuerySingle(context.Set<RequiredNestedJsonParent>(), async));
                Assert.Equal("I1", Assert.Single(parent.Reference.Items).Name);
                Assert.Equal("I2", Assert.Single(Assert.Single(parent.Outer).Inner).Name);

                await SaveChanges(context, async);
            },
            async context =>
            {
                var parent = await QuerySingle(context.Set<RequiredNestedJsonParent>(), async);

                Assert.Equal("I1", Assert.Single(parent.Reference.Items).Name);
                Assert.Equal("I2", Assert.Single(Assert.Single(parent.Outer).Inner).Name);
            });
    }

    private static async Task AddRequiredNestedJsonParent(DbContext context)
    {
        context.Add(
            new RequiredNestedJsonParent
            {
                Name = "A",
                Reference = new RequiredJsonReference { Name = "R", Items = [] },
                Outer = [new RequiredJsonOuterItem { Name = "O1", Inner = [] }]
            });
        await context.SaveChangesAsync();
    }

    private static void AssertRequiredNestedJsonParent(
        DbContext context,
        RequiredNestedJsonParent parent,
        QueryTrackingBehavior trackingBehavior)
    {
        Assert.Equal("R", parent.Reference.Name);
        Assert.NotNull(parent.Reference.Items);
        Assert.Empty(parent.Reference.Items);

        Assert.Equal(["O1", "O2", "O3"], parent.Outer.Select(o => o.Name));
        Assert.NotNull(parent.Outer[0].Inner);
        Assert.Empty(parent.Outer[0].Inner);
        Assert.Equal("I", Assert.Single(parent.Outer[1].Inner).Name);
        Assert.NotNull(parent.Outer[2].Inner);
        Assert.Empty(parent.Outer[2].Inner);

        if (trackingBehavior == QueryTrackingBehavior.TrackAll)
        {
            Assert.False(context.ChangeTracker.HasChanges());
        }
        else
        {
            Assert.Empty(context.ChangeTracker.Entries());
        }
    }

    [Theory, InlineData(false, false), InlineData(false, true), InlineData(true, false), InlineData(true, true)] // Issue #33452
    public virtual async Task Nullable_json_collection_projected_directly_is_loaded_as_null_or_empty(bool async, bool nested)
    {
        var contextFactory = await InitializeNullableJsonCollectionTest();

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                context.Add(
                    new NullableJsonParent { Name = "Null", Children = null, Reference = new JsonReference { Name = "R1", Items = null } });
                context.Add(new NullableJsonParent { Name = "Empty", Children = [], Reference = new JsonReference { Name = "R2", Items = [] } });
                await context.SaveChangesAsync();
            },
            async context =>
            {
                // Owned entities can only be projected without their owner by a no-tracking query
                var query = context.Set<NullableJsonParent>().AsNoTracking().OrderBy(p => p.Name);
                var collections = nested
                    ? await QueryList(query.Select(p => p.Reference!.Items), async)
                    : await QueryList(query.Select(p => p.Children), async);

                Assert.Equal(2, collections.Count);
                Assert.NotNull(collections[0]);
                Assert.Empty(collections[0]!);
                Assert.Null(collections[1]);
            });
    }

    [Theory, InlineData(false, false), InlineData(false, true), InlineData(true, false), InlineData(true, true)] // Issue #33452
    public virtual async Task Update_of_a_disconnected_entity_saves_the_nullness_of_a_nullable_json_collection(bool async, bool toNull)
    {
        var contextFactory = await InitializeNullableJsonCollectionTest();

        var id = 0;

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                var parent = new NullableJsonParent { Name = "A", Children = toNull ? [] : null };
                context.Add(parent);
                await context.SaveChangesAsync();
                id = parent.Id;
            },
            async context =>
            {
                context.Update(new NullableJsonParent { Id = id, Name = "A", Children = toNull ? null : [] });
                await SaveChanges(context, async);
            },
            async context =>
            {
                var parent = await context.Set<NullableJsonParent>().SingleAsync();
                if (toNull)
                {
                    Assert.Null(parent.Children);
                }
                else
                {
                    Assert.NotNull(parent.Children);
                    Assert.Empty(parent.Children);
                }
            });
    }

    [Theory, InlineData(false, false), InlineData(false, true), InlineData(true, false), InlineData(true, true)] // Issue #33452
    public virtual async Task Replacing_an_owner_with_the_same_key_saves_the_nullness_of_a_nullable_json_collection(bool async, bool toNull)
    {
        var contextFactory = await InitializeNullableJsonCollectionTest();

        var id = 0;

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                var parent = new NullableJsonParent { Name = "A", Children = toNull ? [] : null };
                context.Add(parent);
                await context.SaveChangesAsync();
                id = parent.Id;
            },
            async context =>
            {
                var old = await context.Set<NullableJsonParent>().SingleAsync();
                context.Remove(old);
                context.Add(new NullableJsonParent { Id = id, Name = "B", Children = toNull ? null : [] });
                await SaveChanges(context, async);
            },
            async context =>
            {
                var parent = await context.Set<NullableJsonParent>().SingleAsync();
                Assert.Equal("B", parent.Name);
                if (toNull)
                {
                    Assert.Null(parent.Children);
                }
                else
                {
                    Assert.NotNull(parent.Children);
                    Assert.Empty(parent.Children);
                }
            });
    }

    [Theory, MemberData(nameof(IsAsyncData))] // Issue #33452
    public virtual async Task Mixed_changes_of_nullable_json_collections_are_saved_in_one_batch(bool async)
    {
        var contextFactory = await InitializeNullableJsonCollectionTest();

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                context.AddRange(
                    new NullableJsonParent { Name = "ToNull", Children = [] },
                    new NullableJsonParent { Name = "ToEmpty", Children = null },
                    new NullableJsonParent { Name = "OnlyName", Children = [] },
                    new NullableJsonParent { Name = "Elements", Children = [new JsonChild { Name = "C1" }] });
                await context.SaveChangesAsync();
            },
            async context =>
            {
                var parents = await context.Set<NullableJsonParent>().ToDictionaryAsync(p => p.Name!);

                parents["ToNull"].Children = null;
                parents["ToEmpty"].Children = [];
                parents["OnlyName"].Name = "OnlyNameChanged";
                parents["Elements"].Children!.Add(new JsonChild { Name = "C2" });
                await SaveChanges(context, async);
            },
            async context =>
            {
                var parents = await context.Set<NullableJsonParent>().ToDictionaryAsync(p => p.Name!);

                Assert.Null(parents["ToNull"].Children);

                Assert.NotNull(parents["ToEmpty"].Children);
                Assert.Empty(parents["ToEmpty"].Children!);

                Assert.NotNull(parents["OnlyNameChanged"].Children);
                Assert.Empty(parents["OnlyNameChanged"].Children!);

                Assert.Equal(["C1", "C2"], parents["Elements"].Children!.Select(c => c.Name));
            });
    }

    [Theory, MemberData(nameof(IsAsyncAndTwoBoolsData))] // Issue #33452
    public virtual async Task Querying_a_tracked_entity_does_not_overwrite_a_pending_change_of_a_nullable_json_collection(
        bool async,
        bool toNull,
        bool detectChanges)
    {
        var contextFactory = await InitializeNullableJsonCollectionTest();

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                context.Add(new NullableJsonParent { Name = "A", Children = toNull ? [] : null });
                await context.SaveChangesAsync();
            },
            async context =>
            {
                var parent = await context.Set<NullableJsonParent>().SingleAsync();
                Assert.Equal(!toNull, parent.Children is null);

                parent.Children = toNull ? null : [];

                // Whether or not the change has been detected before the query, it's kept
                if (detectChanges)
                {
                    context.ChangeTracker.DetectChanges();
                    Assert.Equal(EntityState.Modified, context.Entry(parent).State);
                }

                var again = await QuerySingle(context.Set<NullableJsonParent>(), async);

                Assert.Same(parent, again);
                Assert.Equal(toNull, again.Children is null);
                Assert.Equal(!toNull, again.Children is { Count: 0 });

                await context.SaveChangesAsync();
            },
            async context =>
            {
                var parent = await context.Set<NullableJsonParent>().SingleAsync();
                if (toNull)
                {
                    Assert.Null(parent.Children);
                }
                else
                {
                    Assert.NotNull(parent.Children);
                    Assert.Empty(parent.Children);
                }
            });
    }

    public static readonly IEnumerable<object[]> IsAsyncAndTwoBoolsData =
        from a in new[] { false, true }
        from b in new[] { false, true }
        from c in new[] { false, true }
        select new object[] { a, b, c };

    [Theory, InlineData(false, false), InlineData(false, true), InlineData(true, false), InlineData(true, true)] // Issue #33452
    public virtual async Task Querying_a_tracked_entity_does_not_overwrite_a_pending_change_of_a_nested_nullable_json_collection(
        bool async,
        bool inReference)
    {
        var contextFactory = await InitializeNullableJsonCollectionTest();

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                context.Add(
                    new NullableJsonParent
                    {
                        Name = "A",
                        Reference = new JsonReference { Name = "R", Items = [] },
                        Outer = [new JsonOuterItem { Name = "O1", Inner = null }]
                    });
                await context.SaveChangesAsync();
            },
            async context =>
            {
                var parent = await context.Set<NullableJsonParent>().SingleAsync();
                Assert.NotNull(parent.Reference!.Items);
                Assert.Null(parent.Outer![0].Inner);

                // The change isn't detected before the query
                if (inReference)
                {
                    parent.Reference.Items = null;
                }
                else
                {
                    parent.Outer[0].Inner = [];
                }

                var again = await QuerySingle(context.Set<NullableJsonParent>(), async);

                Assert.Same(parent, again);
                Assert.Same(parent.Reference, again.Reference);
                Assert.Same(parent.Outer[0], again.Outer![0]);
                AssertChanged(again);

                await SaveChanges(context, async);

                AssertChanged(again);
                Assert.False(context.ChangeTracker.HasChanges());
            },
            async context => AssertChanged(await context.Set<NullableJsonParent>().SingleAsync()));

        void AssertChanged(NullableJsonParent parent)
        {
            if (inReference)
            {
                Assert.Null(parent.Reference!.Items);
                Assert.Null(parent.Outer![0].Inner);
            }
            else
            {
                Assert.NotNull(parent.Reference!.Items);
                Assert.Empty(parent.Reference.Items);
                Assert.NotNull(parent.Outer![0].Inner);
                Assert.Empty(parent.Outer[0].Inner!);
            }
        }
    }

    [Theory, MemberData(nameof(IsAsyncData))] // Issue #33452
    public virtual async Task Streamed_duplicate_of_a_tracked_entity_does_not_overwrite_a_change_to_a_nullable_json_collection(bool async)
    {
        var contextFactory = await InitializeNullableJsonCollectionTest();

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                context.AddRange(new NullableJsonParent { Name = "A", Children = null }, new NullableJsonParent { Name = "B", Children = [] });
                await context.SaveChangesAsync();
            },
            async context =>
            {
                // The same entity instance is returned twice by the query, with the stored nullness being read both times.
                var query = from p in context.Set<NullableJsonParent>().Where(p => p.Name == "A")
                            from q in context.Set<NullableJsonParent>()
                            select p;

                var results = 0;
                if (async)
                {
                    await foreach (var parent in query.AsAsyncEnumerable())
                    {
                        Visit(parent);
                    }
                }
                else
                {
                    foreach (var parent in query.AsEnumerable())
                    {
                        Visit(parent);
                    }
                }

                Assert.Equal(2, results);

                var tracked = context.ChangeTracker.Entries<NullableJsonParent>().Single(e => e.Entity.Name == "A");
                Assert.Equal(EntityState.Modified, tracked.State);

                await context.SaveChangesAsync();

                void Visit(NullableJsonParent parent)
                {
                    if (results++ == 0)
                    {
                        Assert.Null(parent.Children);
                        parent.Children = [];
                    }
                    else
                    {
                        Assert.NotNull(parent.Children);
                        Assert.Empty(parent.Children);
                    }
                }
            },
            async context =>
            {
                var parent = await context.Set<NullableJsonParent>().SingleAsync(p => p.Name == "A");
                Assert.NotNull(parent.Children);
                Assert.Empty(parent.Children);
            });
    }

    [Theory, MemberData(nameof(IsAsyncData))] // Issue #33452
    public virtual async Task Compiled_query_enumerated_twice_does_not_overwrite_a_pending_change_of_a_nullable_json_collection(bool async)
    {
        var contextFactory = await InitializeNullableJsonCollectionTest();

        var syncQuery = EF.CompileQuery((DbContext c) => c.Set<NullableJsonParent>().Where(p => p.Name == "A"));
        var asyncQuery = EF.CompileAsyncQuery((DbContext c) => c.Set<NullableJsonParent>().Where(p => p.Name == "A"));

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                context.AddRange(new NullableJsonParent { Name = "A", Children = null }, new NullableJsonParent { Name = "B", Children = [] });
                await context.SaveChangesAsync();
            },
            async context =>
            {
                // The same results of one execution of the compiled query are enumerated twice, reusing the query context
                var syncResults = async ? null : syncQuery(context);
                var asyncResults = async ? asyncQuery(context) : null;

                var parent = Assert.Single(await Enumerate());
                Assert.Null(parent.Children);

                parent.Children = [];
                context.ChangeTracker.DetectChanges();

                // The stored nullness read again must not overwrite the pending change
                var again = Assert.Single(await Enumerate());

                Assert.Same(parent, again);
                Assert.NotNull(again.Children);
                Assert.Empty(again.Children);
                Assert.Equal(EntityState.Modified, context.Entry(again).State);

                await context.SaveChangesAsync();

                async Task<List<NullableJsonParent>> Enumerate()
                {
                    if (!async)
                    {
                        return syncResults!.ToList();
                    }

                    var results = new List<NullableJsonParent>();
                    await foreach (var p in asyncResults!)
                    {
                        results.Add(p);
                    }

                    return results;
                }
            },
            async context =>
            {
                var parent = await context.Set<NullableJsonParent>().SingleAsync(p => p.Name == "A");
                Assert.NotNull(parent.Children);
                Assert.Empty(parent.Children);
            });
    }

    [Theory, MemberData(nameof(IsAsyncData))] // Issue #33452
    public virtual async Task Querying_a_tracked_entity_keeps_a_pending_null_of_a_nullable_json_collection_that_is_stored_with_elements(
        bool async)
    {
        var contextFactory = await InitializeNullableJsonCollectionTest();

        var id = 0;
        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                var parent = new NullableJsonParent { Name = "A", Children = [new JsonChild { Name = "C1" }, new JsonChild { Name = "C2" }] };
                context.Add(parent);
                await context.SaveChangesAsync();
                id = parent.Id;
            },
            async context =>
            {
                // The entity is tracked before the query with a null collection that is going to be saved, and none of the elements of
                // the stored collection are tracked.
                var tracked = new NullableJsonParent { Id = id, Name = "A", Children = null };
                context.Update(tracked);

                var queried = await QuerySingle(context.Set<NullableJsonParent>(), async);

                Assert.Same(tracked, queried);
                Assert.Null(queried.Children);
                Assert.Equal(EntityState.Modified, context.Entry(queried).State);
                Assert.Empty(context.ChangeTracker.Entries<JsonChild>());

                await context.SaveChangesAsync();

                Assert.Null(queried.Children);
            },
            async context =>
            {
                var parent = await context.Set<NullableJsonParent>().SingleAsync();
                Assert.Null(parent.Children);
            });
    }

    [Theory, InlineData(false, false), InlineData(false, true), InlineData(true, false), InlineData(true, true)] // Issue #33452
    public virtual async Task Querying_a_tracked_entity_keeps_the_in_memory_nullness_of_a_nullable_json_collection(
        bool async,
        bool inMemoryNull)
    {
        var contextFactory = await InitializeNullableJsonCollectionTest();

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                context.Add(new NullableJsonParent { Name = "A", Children = inMemoryNull ? null : [new JsonChild { Name = "C1" }] });
                await context.SaveChangesAsync();
            },
            async context =>
            {
                var parent = await context.Set<NullableJsonParent>().SingleAsync();
                Assert.Equal(inMemoryNull, parent.Children is null);

                // Changed behind the back of the context, as if by another one
                await SetColumnValueAsync(context, "NullableJsonParent", "Children", inMemoryNull ? "'[]'" : "NULL");

                var again = await QuerySingle(context.Set<NullableJsonParent>(), async);

                Assert.Same(parent, again);
                if (inMemoryNull)
                {
                    Assert.Null(parent.Children);
                }
                else
                {
                    Assert.NotNull(parent.Children);
                    Assert.Single(parent.Children);
                }

                Assert.False(context.ChangeTracker.HasChanges());
            });
    }

    [Theory, InlineData(false, false), InlineData(false, true), InlineData(true, false), InlineData(true, true)] // Issue #33452
    public virtual async Task Reloading_an_entity_discards_a_pending_change_of_a_nullable_json_collection(bool async, bool toNull)
    {
        var contextFactory = await InitializeNullableJsonCollectionTest();

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                context.Add(new NullableJsonParent { Name = "A", Children = toNull ? [] : null });
                await context.SaveChangesAsync();
            },
            async context =>
            {
                var parent = await context.Set<NullableJsonParent>().SingleAsync();
                var entry = context.Entry(parent);

                parent.Children = toNull ? null : [];
                context.ChangeTracker.DetectChanges();
                Assert.Equal(EntityState.Modified, entry.State);

                if (async)
                {
                    await entry.ReloadAsync();
                }
                else
                {
                    entry.Reload();
                }

                // Reloading discards the pending change, so the entity ends up with the collection that is stored in the database
                Assert.Equal(EntityState.Unchanged, entry.State);
                if (toNull)
                {
                    Assert.NotNull(parent.Children);
                    Assert.Empty(parent.Children);
                }
                else
                {
                    Assert.Null(parent.Children);
                }

                Assert.False(context.ChangeTracker.HasChanges());
            });
    }

    [Theory] // Issue #39979
    [InlineData(false, JsonDocumentState.Null)]
    [InlineData(false, JsonDocumentState.OnlyNullValues)]
    [InlineData(false, JsonDocumentState.NonNullValue)]
    [InlineData(true, JsonDocumentState.Null)]
    [InlineData(true, JsonDocumentState.OnlyNullValues)]
    [InlineData(true, JsonDocumentState.NonNullValue)]
    public virtual async Task Database_values_keep_the_nullness_of_an_optional_json_complex_property(bool async, JsonDocumentState state)
    {
        var contextFactory = await InitializeOptionalJsonDocumentTest();

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                context.Add(new OptionalJsonDocumentOwner { Id = 1, Document = CreateJsonDocument(state) });
                await context.SaveChangesAsync();
            },
            async context =>
            {
                var owner = await context.Set<OptionalJsonDocumentOwner>().SingleAsync();
                AssertJsonDocument(state, owner.Document);

                TestSqlLoggerFactory.Clear();

                var entry = context.Entry(owner);
                var databaseValues = async ? await entry.GetDatabaseValuesAsync() : entry.GetDatabaseValues();

                Assert.NotNull(databaseValues);
                var titleProperty = entry.Metadata.FindComplexProperty(nameof(OptionalJsonDocumentOwner.Document))!
                    .ComplexType.FindProperty(nameof(OptionalJsonDocument.Title))!;
                Assert.Equal(state == JsonDocumentState.NonNullValue ? "Value" : null, databaseValues[titleProperty]);
                AssertJsonDocument(state, ((OptionalJsonDocumentOwner)databaseValues.ToObject()).Document);
                AssertJsonDocument(state, ((OptionalJsonDocumentOwner)databaseValues.Clone().ToObject()).Document);
            });
    }

    [Theory] // Issue #39979
    [InlineData(false, JsonDocumentState.Null, false)]
    [InlineData(false, JsonDocumentState.OnlyNullValues, false)]
    [InlineData(false, JsonDocumentState.NonNullValue, false)]
    [InlineData(false, JsonDocumentState.OnlyNullValues, true)]
    [InlineData(false, JsonDocumentState.NonNullValue, true)]
    [InlineData(true, JsonDocumentState.Null, false)]
    [InlineData(true, JsonDocumentState.OnlyNullValues, false)]
    [InlineData(true, JsonDocumentState.NonNullValue, false)]
    [InlineData(true, JsonDocumentState.OnlyNullValues, true)]
    [InlineData(true, JsonDocumentState.NonNullValue, true)]
    public virtual async Task Reloading_an_entity_keeps_the_nullness_of_an_optional_json_complex_property(
        bool async,
        JsonDocumentState state,
        bool removeDocument)
    {
        var contextFactory = await InitializeOptionalJsonDocumentTest();

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                context.Add(new OptionalJsonDocumentOwner { Id = 1, Document = CreateJsonDocument(state) });
                await context.SaveChangesAsync();
            },
            async context =>
            {
                var owner = await context.Set<OptionalJsonDocumentOwner>().SingleAsync();
                var entry = context.Entry(owner);

                // A pending change that the reload discards
                if (owner.Document == null)
                {
                    owner.Document = new OptionalJsonDocument { Title = "Changed" };
                }
                else if (removeDocument)
                {
                    owner.Document = null;
                }
                else
                {
                    owner.Document.Title = "Changed";
                }

                context.ChangeTracker.DetectChanges();
                Assert.Equal(EntityState.Modified, entry.State);

                TestSqlLoggerFactory.Clear();

                if (async)
                {
                    await entry.ReloadAsync();
                }
                else
                {
                    entry.Reload();
                }

                Assert.Equal(EntityState.Unchanged, entry.State);
                AssertJsonDocument(state, owner.Document);
                Assert.False(context.ChangeTracker.HasChanges());
            });
    }

    public enum JsonDocumentState
    {
        Null,
        OnlyNullValues,
        NonNullValue
    }


    private static OptionalJsonDocument? CreateJsonDocument(JsonDocumentState state)
        => state switch
        {
            JsonDocumentState.Null => null,
            JsonDocumentState.OnlyNullValues => new OptionalJsonDocument { Title = null },
            _ => new OptionalJsonDocument { Title = "Value" }
        };

    private static void AssertJsonDocument(JsonDocumentState state, OptionalJsonDocument? document)
    {
        if (state == JsonDocumentState.Null)
        {
            Assert.Null(document);
        }
        else
        {
            Assert.NotNull(document);
            Assert.Equal(state == JsonDocumentState.NonNullValue ? "Value" : null, document.Title);
        }
    }

    /// <summary>
    ///     The model of the tests of an optional complex property mapped to JSON whose document can have only null values (issue #39979).
    /// </summary>
    protected virtual Task<ContextFactory<DbContext>> InitializeOptionalJsonDocumentTest()
        => InitializeNonSharedTest<DbContext>(
            onModelCreating: mb => mb.Entity<OptionalJsonDocumentOwner>(b =>
            {
                b.Property(e => e.Id).ValueGeneratedNever();
                b.ComplexProperty(e => e.Document, d => d.ToJson());
            }));

    private class OptionalJsonDocumentOwner
    {
        public int Id { get; set; }
        public OptionalJsonDocument? Document { get; set; }
    }

    private class OptionalJsonDocument
    {
        public string? Title { get; set; }
    }

    [Theory] // Issue #39979
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public virtual async Task Database_values_create_json_complex_objects_like_a_query(bool async, bool useDelegatingMaterializer)
    {
        var contextFactory = await InitializeJsonComplexObjectsTest(
            useDelegatingMaterializer ? AddDelegatingMaterializerSource : null);

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                context.Add(JsonComplexObjectsOwner.Create(1, "Stored document", "Stored payload"));
                await context.SaveChangesAsync();
            },
            async context =>
            {
                var owner = await context.Set<JsonComplexObjectsOwner>().SingleAsync();
                AssertOwner(owner);

                TestSqlLoggerFactory.Clear();

                var entry = context.Entry(owner);
                var databaseValues = async ? await entry.GetDatabaseValuesAsync() : entry.GetDatabaseValues();

                Assert.NotNull(databaseValues);
                AssertOwner((JsonComplexObjectsOwner)databaseValues.ToObject());
                AssertOwner((JsonComplexObjectsOwner)databaseValues.Clone().ToObject());
            });

        return;

        static void AssertOwner(JsonComplexObjectsOwner owner)
        {
            Assert.Equal("Stored document", owner.Document?.Title);
            Assert.Equal(0, owner.DocumentSetterCalls);
            Assert.Equal("Stored payload", owner.Payload.Title);
        }
    }

    /// <summary>
    ///     The model of the tests of how the complex objects mapped to JSON are created from database values (issue #39979).
    /// </summary>
    protected virtual Task<ContextFactory<DbContext>> InitializeJsonComplexObjectsTest(
        Func<IServiceCollection, IServiceCollection>? addServices = null)
        => InitializeNonSharedTest<DbContext>(
            onModelCreating: mb => mb.Entity<JsonComplexObjectsOwner>(b =>
            {
                b.Property(e => e.Id).ValueGeneratedNever();
                b.Ignore(e => e.DocumentSetterCalls);
                b.ComplexProperty(
                    e => e.Document, d =>
                    {
                        d.ToJson();
                        d.HasField("_document");
                        d.UsePropertyAccessMode(PropertyAccessMode.FieldDuringConstruction);
                    });
                b.ComplexProperty(e => e.Payload, p => p.ToJson());
            }),
            addServices: addServices);

    private class JsonComplexObjectsOwner
    {
        // Values set by the constructor mustn't be kept in place of the database values
        private OptionalJsonDocument? _document = new() { Title = "Constructor" };

        public int Id { get; set; }

        // A query sets the field, so the setter is only called by the application
        public OptionalJsonDocument? Document
        {
            get => _document;
            set
            {
                DocumentSetterCalls++;
                _document = value;
            }
        }

        public int DocumentSetterCalls { get; private set; }

        public JsonPayload Payload { get; set; } = new() { Title = "Constructor" };

        public static JsonComplexObjectsOwner Create(int id, string documentTitle, string payloadTitle)
            => new()
            {
                Id = id,
                _document = new OptionalJsonDocument { Title = documentTitle },
                Payload = new JsonPayload { Title = payloadTitle }
            };

        public struct JsonPayload
        {
            public string? Title { get; set; }
        }
    }

    [Theory, MemberData(nameof(IsAsyncData))] // Issue #39979
    public virtual async Task Database_values_create_complex_objects_only_when_converted_to_an_object(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<DbContext>(
            onModelCreating: mb => mb.Entity<CountedJsonDocumentOwner>(b =>
            {
                b.Property(e => e.Id).ValueGeneratedNever();
                b.ComplexProperty(e => e.Document, d => d.ToJson());
            }));

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                context.Add(new CountedJsonDocumentOwner { Id = 1, Document = new CountedJsonDocument { Title = "Stored" } });
                await context.SaveChangesAsync();
            },
            async context =>
            {
                var owner = await context.Set<CountedJsonDocumentOwner>().SingleAsync();
                var entry = context.Entry(owner);
                CountedJsonDocument.ConstructorCalls = 0;

                TestSqlLoggerFactory.Clear();

                var databaseValues = async ? await entry.GetDatabaseValuesAsync() : entry.GetDatabaseValues();

                Assert.NotNull(databaseValues);
                var titleProperty = entry.Metadata.FindComplexProperty(nameof(CountedJsonDocumentOwner.Document))!
                    .ComplexType.FindProperty(nameof(CountedJsonDocument.Title))!;
                Assert.Equal("Stored", databaseValues[titleProperty]);
                Assert.Equal(0, CountedJsonDocument.ConstructorCalls);

                var copy = (CountedJsonDocumentOwner)databaseValues.ToObject();
                Assert.Equal("Stored", copy.Document?.Title);
                Assert.Equal(1, CountedJsonDocument.ConstructorCalls);
            });
    }

    private class CountedJsonDocumentOwner
    {
        public int Id { get; set; }
        public CountedJsonDocument? Document { get; set; }
    }

    private class CountedJsonDocument
    {
        // Only used by Database_values_create_complex_objects_only_when_converted_to_an_object
        public static int ConstructorCalls;

        public CountedJsonDocument()
            => ConstructorCalls++;

        public string? Title { get; set; }
    }

    [Theory, MemberData(nameof(IsAsyncData))] // Issue #39979
    public virtual async Task Property_values_keep_the_complex_objects_created_by_the_materializer(bool async)
    {
        var contextFactory = await InitializeTableSplitComplexOwnerTest();

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            SeedTableSplitComplexOwner,
            async context =>
            {
                var owner = await context.Set<TableSplitComplexOwner>().SingleAsync();
                AssertDetail(owner);
                AssertPayload(owner);
                Assert.Null(owner.OptionalDetail);

                // A present optional complex object with only null values, which can't be inferred from its values
                owner.OptionalDetail = new TableSplitDetail();

                TestSqlLoggerFactory.Clear();

                var entry = context.Entry(owner);
                var databaseValues = async ? await entry.GetDatabaseValuesAsync() : entry.GetDatabaseValues();

                Assert.NotNull(databaseValues);
                var clearedValueProperty = entry.Metadata.FindComplexProperty(nameof(TableSplitComplexOwner.ClearedDetail))!
                    .ComplexType.FindProperty(nameof(TableSplitDetail.Value))!;
                Assert.Equal("Stored cleared", databaseValues[clearedValueProperty]);

                var copy = (TableSplitComplexOwner)databaseValues.ToObject();
                AssertDetail(copy);
                AssertPayload(copy);
                Assert.Null(copy.OptionalDetail);

                copy = (TableSplitComplexOwner)entry.CurrentValues.Clone().ToObject();
                AssertDetail(copy);
                AssertPayload(copy);
                Assert.NotNull(copy.OptionalDetail);
                Assert.Null(copy.OptionalDetail.Value);

                copy = (TableSplitComplexOwner)entry.OriginalValues.ToObject();
                AssertDetail(copy);
                AssertPayload(copy);
                Assert.Null(copy.OptionalDetail);
            });

        return;

        // The complex object is set once by the materializer and keeps the change made by the interceptor, as in a query
        static void AssertDetail(TableSplitComplexOwner owner)
        {
            Assert.Equal(1, owner.DetailSetterCalls);
            Assert.Equal("Intercepted Stored", owner.Detail.Value);

            // The interceptor removed it
            Assert.Null(owner.ClearedDetail);
        }

        static void AssertPayload(TableSplitComplexOwner owner)
        {
            Assert.Equal(1, owner.PayloadSetterCalls);
            Assert.Equal("Stored payload", owner.Payload.Detail?.Value);
        }
    }

    [Theory, MemberData(nameof(IsAsyncData))] // Issue #39979
    public virtual async Task Database_values_keep_the_complex_objects_created_by_a_delegating_materializer_source(bool async)
    {
        // A materializer source that isn't derived from the one provided by EF, so its materialization rules aren't known
        var contextFactory = await InitializeTableSplitComplexOwnerTest(AddDelegatingMaterializerSource);

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            SeedTableSplitComplexOwner,
            async context =>
            {
                var owner = await context.Set<TableSplitComplexOwner>().SingleAsync();
                AssertOwner(owner);

                TestSqlLoggerFactory.Clear();

                var entry = context.Entry(owner);
                var databaseValues = async ? await entry.GetDatabaseValuesAsync() : entry.GetDatabaseValues();

                Assert.NotNull(databaseValues);
                AssertOwner((TableSplitComplexOwner)databaseValues.ToObject());
            });

        // The complex objects are set once by the materializer and keep what the interceptor did, as in a query
        static void AssertOwner(TableSplitComplexOwner owner)
        {
            Assert.Equal(1, owner.DetailSetterCalls);
            Assert.Equal("Intercepted Stored", owner.Detail.Value);
            Assert.Null(owner.ClearedDetail);
            Assert.Equal(1, owner.PayloadSetterCalls);
            Assert.Equal("Stored payload", owner.Payload.Detail?.Value);
        }
    }

    private Task<ContextFactory<DbContext>> InitializeTableSplitComplexOwnerTest(
        Func<IServiceCollection, IServiceCollection>? addServices = null)
        => InitializeNonSharedTest<DbContext>(
            onModelCreating: mb => mb.Entity<TableSplitComplexOwner>(b =>
            {
                b.Property(e => e.Id).ValueGeneratedNever();
                b.Ignore(e => e.DetailSetterCalls);
                b.ComplexProperty(e => e.Detail).UsePropertyAccessMode(PropertyAccessMode.Property);
                b.ComplexProperty(e => e.OptionalDetail).HasDiscriminator();
                b.ComplexProperty(e => e.ClearedDetail).HasDiscriminator();
                b.Ignore(e => e.PayloadSetterCalls);
                b.ComplexProperty(
                    e => e.Payload, p =>
                    {
                        p.UsePropertyAccessMode(PropertyAccessMode.Property);
                        p.ComplexProperty(e => e.Detail).HasDiscriminator();
                    });
            }),
            addServices: s =>
            {
                s.AddSingleton<ISingletonInterceptor, TableSplitComplexOwnerInterceptor>();
                return addServices?.Invoke(s) ?? s;
            });

    private static Task SeedTableSplitComplexOwner(DbContext context)
    {
        context.Add(
            new TableSplitComplexOwner
            {
                Id = 1,
                Detail = new TableSplitDetail { Value = "Stored" },
                ClearedDetail = new TableSplitDetail { Value = "Stored cleared" },
                Payload = new TableSplitPayload { Detail = new TableSplitDetail { Value = "Stored payload" } }
            });
        return context.SaveChangesAsync();
    }

    private static IServiceCollection AddDelegatingMaterializerSource(IServiceCollection services)
        => services.AddSingleton<RelationalStructuralTypeMaterializerSource>()
            .AddSingleton<IStructuralTypeMaterializerSource, DelegatingStructuralTypeMaterializerSource>();

#pragma warning disable EF1001 // Internal EF Core API usage.
    private class DelegatingStructuralTypeMaterializerSource(RelationalStructuralTypeMaterializerSource materializerSource)
        : IStructuralTypeMaterializerSource
    {
        public Expression CreateMaterializeExpression(
            StructuralTypeMaterializerSourceParameters parameters,
            Expression materializationExpression)
            => materializerSource.CreateMaterializeExpression(parameters, materializationExpression);

        public Func<MaterializationContext, object> GetMaterializer(IEntityType entityType)
            => materializerSource.GetMaterializer(entityType);

        public Func<MaterializationContext, object> GetMaterializer(IComplexType complexType)
            => materializerSource.GetMaterializer(complexType);

        public Func<MaterializationContext, object> GetEmptyMaterializer(IEntityType entityType)
            => materializerSource.GetEmptyMaterializer(entityType);

        public Func<MaterializationContext, object> GetEmptyMaterializer(IComplexType complexType)
            => materializerSource.GetEmptyMaterializer(complexType);

        public bool ReadComplexTypeDirectly(IComplexType complexType)
            => ((IStructuralTypeMaterializerSource)materializerSource).ReadComplexTypeDirectly(complexType);
    }
#pragma warning restore EF1001 // Internal EF Core API usage.

    private class TableSplitComplexOwner
    {
        private TableSplitDetail _detail = new();
        private TableSplitPayload _payload;

        public int Id { get; set; }

        public TableSplitDetail Detail
        {
            get => _detail;
            set
            {
                DetailSetterCalls++;
                _detail = value;
            }
        }

        public int DetailSetterCalls { get; private set; }

        public TableSplitDetail? OptionalDetail { get; set; }

        public TableSplitDetail? ClearedDetail { get; set; }

        // A struct, which is copied when it's read
        public TableSplitPayload Payload
        {
            get => _payload;
            set
            {
                PayloadSetterCalls++;
                _payload = value;
            }
        }

        public int PayloadSetterCalls { get; private set; }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public virtual async Task Tracking_query_loads_the_discriminators_of_optional_complex_properties(
        bool async,
        bool useDelegatingMaterializer)
    {
        var contextFactory = await InitializeNonSharedTest<DbContext>(
            onModelCreating: mb => mb.Entity<DiscriminatedComplexOwner>(b =>
            {
                b.Property(e => e.Id).ValueGeneratedNever();
                b.ComplexProperty(e => e.OptionalDetail).HasDiscriminator();
                b.ComplexProperty(e => e.Payload, p => p.ComplexProperty(e => e.Detail).HasDiscriminator());
            }),
            addServices: useDelegatingMaterializer ? AddDelegatingMaterializerSource : null);

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                context.Add(
                    new DiscriminatedComplexOwner
                    {
                        Id = 1,
                        OptionalDetail = new TableSplitDetail { Value = "Stored" },
                        Payload = new TableSplitPayload { Detail = new TableSplitDetail { Value = "Stored payload" } }
                    });
                await context.SaveChangesAsync();
            },
            async context =>
            {
                var owner = async
                    ? await context.Set<DiscriminatedComplexOwner>().SingleAsync()
                    : context.Set<DiscriminatedComplexOwner>().Single();
                var entry = context.Entry(owner);

                var optionalDetailType = entry.Metadata.FindComplexProperty(nameof(DiscriminatedComplexOwner.OptionalDetail))!.ComplexType;
                var payloadDetailType = entry.Metadata.FindComplexProperty(nameof(DiscriminatedComplexOwner.Payload))!.ComplexType
                    .FindComplexProperty(nameof(TableSplitPayload.Detail))!.ComplexType;
                foreach (var complexType in new[] { optionalDetailType, payloadDetailType })
                {
                    var discriminatorProperty = complexType.FindDiscriminatorProperty()!;
                    Assert.Equal(complexType.GetDiscriminatorValue(), entry.CurrentValues[discriminatorProperty]);
                    Assert.Equal(complexType.GetDiscriminatorValue(), entry.OriginalValues[discriminatorProperty]);
                }

                Assert.False(context.ChangeTracker.HasChanges());

                AssertOwner((DiscriminatedComplexOwner)entry.CurrentValues.ToObject());
                AssertOwner((DiscriminatedComplexOwner)entry.OriginalValues.ToObject());

                owner.OptionalDetail = null;
                await context.SaveChangesAsync();
            },
            async context =>
            {
                var owner = await context.Set<DiscriminatedComplexOwner>().SingleAsync();
                Assert.Null(owner.OptionalDetail);
                Assert.Equal("Stored payload", owner.Payload.Detail?.Value);
                Assert.False(context.ChangeTracker.HasChanges());
            });

        static void AssertOwner(DiscriminatedComplexOwner owner)
        {
            Assert.Equal("Stored", owner.OptionalDetail?.Value);
            Assert.Equal("Stored payload", owner.Payload.Detail?.Value);
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public virtual async Task Reload_clears_the_original_discriminator_when_an_optional_complex_property_is_removed(
        bool async, bool useValueTypeDiscriminator)
    {
        var contextFactory = await InitializeNonSharedTest<DbContext>(
            onModelCreating: mb => mb.Entity<DiscriminatedComplexOwner>(b =>
            {
                b.Ignore(e => e.Payload);
                var detail = b.ComplexProperty(e => e.OptionalDetail);
                if (useValueTypeDiscriminator)
                {
                    detail.HasDiscriminator<int>("Discriminator").HasValue(1);
                }
                else
                {
                    detail.HasDiscriminator();
                }
            }));

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                context.Add(new DiscriminatedComplexOwner { OptionalDetail = new TableSplitDetail() });
                await context.SaveChangesAsync();
            },
            async context =>
            {
                var owner = await QuerySingle(context.Set<DiscriminatedComplexOwner>(), async);
                Assert.NotNull(owner.OptionalDetail);
                var entry = context.Entry(owner);
                var discriminator = entry.Metadata.FindComplexProperty(nameof(DiscriminatedComplexOwner.OptionalDetail))!
                    .ComplexType.FindDiscriminatorProperty()!;

                if (useValueTypeDiscriminator)
                {
                    Assert.Equal(typeof(int), discriminator.ClrType);
                    Assert.Equal(1, entry.OriginalValues[discriminator]);
                }

                await SetColumnValueAsync(context, nameof(DiscriminatedComplexOwner), "OptionalDetail_Discriminator", "NULL");
                TestSqlLoggerFactory.Clear();

                if (async)
                {
                    await entry.ReloadAsync();
                }
                else
                {
                    entry.Reload();
                }

                Assert.Null(owner.OptionalDetail);
                var expectedDiscriminator = useValueTypeDiscriminator ? (object)0 : null;
                Assert.Equal(expectedDiscriminator, entry.OriginalValues[discriminator]);
                Assert.Equal(expectedDiscriminator, entry.CurrentValues[discriminator]);
                Assert.Equal(EntityState.Unchanged, entry.State);
                Assert.False(context.ChangeTracker.HasChanges());

                // A tracking query of the same row tracks the same values
                context.ChangeTracker.Clear();
                var queried = await QuerySingle(context.Set<DiscriminatedComplexOwner>(), async);
                var queriedEntry = context.Entry(queried);
                Assert.Null(queried.OptionalDetail);
                Assert.Equal(expectedDiscriminator, queriedEntry.OriginalValues[discriminator]);
                Assert.Equal(expectedDiscriminator, queriedEntry.CurrentValues[discriminator]);
                Assert.False(context.ChangeTracker.HasChanges());
            });
    }

    private class DiscriminatedComplexOwner
    {
        public int Id { get; set; }
        public TableSplitDetail? OptionalDetail { get; set; }
        public TableSplitPayload Payload { get; set; }
    }

    public struct TableSplitPayload
    {
        public TableSplitDetail? Detail { get; set; }
    }

    public class TableSplitDetail
    {
        public string? Value { get; set; }
    }

    private class TableSplitComplexOwnerInterceptor : IMaterializationInterceptor
    {
        public object InitializedInstance(MaterializationInterceptionData materializationData, object entity)
        {
            if (entity is TableSplitComplexOwner owner)
            {
                if (owner.Detail.Value?.StartsWith("Intercepted ", StringComparison.Ordinal) == false)
                {
                    owner.Detail.Value = "Intercepted " + owner.Detail.Value;
                }

                owner.ClearedDetail = null;
            }

            return entity;
        }
    }

    [Theory, MemberData(nameof(IsAsyncData))] // Issue #33452
    public virtual async Task Json_collection_that_is_not_nullable_or_opted_out_stored_as_null_is_loaded_as_empty_with_initializer(bool async)
    {
        var contextFactory = await InitializeNotNullableJsonCollectionTest();

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                context.Add(new NotNullableJsonParent { Children = null!, OptedOutChildren = null, RequiredChildren = null });
                await context.SaveChangesAsync();
            },
            async context =>
            {
                var parent = await QuerySingle(context.Set<NotNullableJsonParent>(), async);

                Assert.NotNull(parent.Children);
                Assert.Empty(parent.Children);
                Assert.NotNull(parent.OptedOutChildren);
                Assert.Empty(parent.OptedOutChildren);
                Assert.NotNull(parent.RequiredChildren);
                Assert.Empty(parent.RequiredChildren);
                Assert.False(context.ChangeTracker.HasChanges());
            });
    }

    [Theory, MemberData(nameof(IsAsyncData))] // Issue #33452
    public virtual async Task Json_collection_that_is_opted_out_of_being_nullable_set_to_null_is_not_saved_as_null(bool async)
    {
        var contextFactory = await InitializeNotNullableJsonCollectionTest();

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                context.Add(new NotNullableJsonParent());
                await context.SaveChangesAsync();
            },
            async context =>
            {
                var parent = await context.Set<NotNullableJsonParent>().SingleAsync();
                Assert.NotNull(parent.OptedOutChildren);
                Assert.NotNull(parent.RequiredChildren);

                // Setting a collection that isn't nullable to null is not a change of the stored value
                parent.OptedOutChildren = null;
                parent.RequiredChildren = null;
                await SaveChanges(context, async);
            },
            async context =>
            {
                var parent = await context.Set<NotNullableJsonParent>().SingleAsync();

                Assert.NotNull(parent.OptedOutChildren);
                Assert.Empty(parent.OptedOutChildren);
                Assert.NotNull(parent.RequiredChildren);
                Assert.Empty(parent.RequiredChildren);
            });
    }

    [Theory, MemberData(nameof(IsAsyncData))] // Issue #33452
    public virtual async Task Nullable_json_collection_with_a_coercing_setter_loaded_as_null_has_no_changes(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<DbContext>(
            onModelCreating: mb =>
            {
                mb.Entity<CoercingNullableJsonParent>().OwnsMany(p => p.Children, b => b.ToJson());
                mb.Entity<CoercingNullableJsonParent>().Navigation(p => p.Children).UsePropertyAccessMode(PropertyAccessMode.Property);
            },
            onConfiguring: IgnoreOwnedEntityMappedToJsonCollectionWarning);

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                context.Add(new CoercingNullableJsonParent { Name = "A" });
                await context.SaveChangesAsync();
                await SetColumnValueAsync(context, "CoercingNullableJsonParent", "Children", "NULL");
            },
            async context =>
            {
                var parent = await QuerySingle(context.Set<CoercingNullableJsonParent>(), async);

                Assert.False(context.ChangeTracker.HasChanges());
                Assert.Equal(EntityState.Unchanged, context.Entry(parent).State);
            });
    }

    [Theory, MemberData(nameof(IsAsyncAndQueryKindData))] // Issue #33452
    public virtual async Task Nullable_json_collection_with_an_inverse_owner_navigation_stored_as_null_is_loaded_as_null(
        bool async,
        NullableJsonCollectionQuery queryKind)
    {
        var contextFactory = await InitializeNonSharedTest<DbContext>(
            onModelCreating: mb =>
            {
                mb.Entity<JsonOwnerParent>(b =>
                {
                    b.OwnsMany(
                        p => p.Children, c =>
                        {
                            c.ToJson();
                            c.WithOwner(x => x.Parent);
                        });
                    b.OwnsMany(
                        p => p.Outer, o =>
                        {
                            o.ToJson();
                            o.OwnsMany(x => x.Inner, i => i.WithOwner(x => x.Owner));
                        });
                });
            },
            onConfiguring: IgnoreOwnedEntityMappedToJsonCollectionWarning);

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                context.AddRange(
                    new JsonOwnerParent
                    {
                        Name = "Elements",
                        Children = [new JsonParentOwnedChild { Name = "C1" }],
                        Outer = [new JsonOwnerOuterItem { Name = "O2", Inner = [new JsonOwnerInnerItem { Name = "I1" }] }]
                    },
                    new JsonOwnerParent
                    {
                        Name = "Null",
                        Children = null,
                        Outer = [new JsonOwnerOuterItem { Name = "O1", Inner = null }]
                    });
                await context.SaveChangesAsync();
            },
            async context =>
            {
                var query = context.Set<JsonOwnerParent>().OrderBy(p => p.Name);
                var parents = queryKind switch
                {
                    NullableJsonCollectionQuery.Tracking => await QueryList(query, async),
                    NullableJsonCollectionQuery.NoTracking => await QueryList(query.AsNoTracking(), async),
                    NullableJsonCollectionQuery.NoTrackingWithIdentityResolution
                        => await QueryList(query.AsNoTrackingWithIdentityResolution(), async),
                    _ => (await QueryList(query.Select(p => new { Parent = p, p.Name }), async)).Select(r => r.Parent).ToList()
                };

                Assert.Equal(["Elements", "Null"], parents.Select(p => p.Name));

                var child = Assert.Single(parents[0].Children!);
                Assert.Same(parents[0], child.Parent);
                var outer = Assert.Single(parents[0].Outer!);
                Assert.Same(outer, Assert.Single(outer.Inner!).Owner);

                Assert.Null(parents[1].Children);
                Assert.Null(Assert.Single(parents[1].Outer!).Inner);
            });
    }

    [Theory, InlineData(false, false), InlineData(false, true), InlineData(true, false), InlineData(true, true)] // Issue #33452
    public virtual async Task Nullable_json_collection_of_an_owner_loaded_from_several_rows_is_not_changed_by_the_later_rows(
        bool async,
        bool splitQuery)
    {
        var contextFactory = await InitializeNonSharedTest<DbContext>(
            onModelCreating: mb =>
            {
                mb.Entity<NullableJsonBlog>(b =>
                {
                    b.OwnsMany(p => p.Children, c => c.ToJson());
                    b.HasMany(p => p.Posts).WithOne().HasForeignKey(p => p.BlogId);
                });
            },
            onConfiguring: IgnoreOwnedEntityMappedToJsonCollectionWarning);

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                context.AddRange(
                    new NullableJsonBlog
                    {
                        Name = "Null",
                        Children = null,
                        Posts = [new NullableJsonPost { Title = "P1" }, new NullableJsonPost { Title = "P2" }]
                    },
                    new NullableJsonBlog
                    {
                        Name = "Elements",
                        Children = [new JsonChild { Name = "C1" }],
                        Posts = [new NullableJsonPost { Title = "P3" }, new NullableJsonPost { Title = "P4" }]
                    });
                await context.SaveChangesAsync();
            },
            async context =>
            {
                // Each blog is read from one row per post in a single query
                var query = context.Set<NullableJsonBlog>().Include(b => b.Posts).OrderBy(b => b.Name);
                var blogs = await QueryList(splitQuery ? query.AsSplitQuery() : query, async);

                Assert.Equal(["Elements", "Null"], blogs.Select(b => b.Name));
                Assert.All(blogs, b => Assert.Equal(2, b.Posts.Count));
                Assert.Equal(["C1"], blogs[0].Children!.Select(c => c.Name));
                Assert.Null(blogs[1].Children);
                Assert.Single(context.ChangeTracker.Entries<JsonChild>());
                Assert.False(context.ChangeTracker.HasChanges());
            });
    }

    [Theory, MemberData(nameof(IsAsyncData))] // Issue #33452
    public virtual async Task Nullable_json_collection_with_elements_set_to_null_is_saved_when_orphans_are_deleted_on_SaveChanges(bool async)
    {
        var contextFactory = await InitializeNullableJsonCollectionTest();

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                context.Add(new NullableJsonParent { Name = "A", Children = [new JsonChild { Name = "C1" }, new JsonChild { Name = "C2" }] });
                await context.SaveChangesAsync();
            },
            async context =>
            {
                context.ChangeTracker.DeleteOrphansTiming = CascadeTiming.OnSaveChanges;

                var parent = await context.Set<NullableJsonParent>().SingleAsync();
                Assert.Equal(2, parent.Children!.Count);

                parent.Children = null;
                await SaveChanges(context, async);

                Assert.Null(parent.Children);
                Assert.Equal(EntityState.Unchanged, context.Entry(parent).State);
                Assert.Empty(context.ChangeTracker.Entries<JsonChild>());
                Assert.False(context.ChangeTracker.HasChanges());
            },
            async context =>
            {
                var parent = await context.Set<NullableJsonParent>().SingleAsync();
                Assert.Null(parent.Children);
            });
    }

    [Theory, MemberData(nameof(IsAsyncAndNotifyingStrategyData))] // Issue #33452
    public virtual async Task Nullable_json_collection_of_a_notifying_entity_changed_from_empty_to_null_is_saved(
        bool async,
        ChangeTrackingStrategy strategy)
    {
        var contextFactory = await InitializeNotifyingNullableJsonCollectionTest(strategy);

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                context.Add(new NotifyingNullableJsonParent { Name = "A", Children = [] });
                await context.SaveChangesAsync();
            },
            async context =>
            {
                var parent = await context.Set<NotifyingNullableJsonParent>().SingleAsync();
                Assert.NotNull(parent.Children);
                Assert.Empty(parent.Children);

                parent.Children = null;
                await SaveChanges(context, async);
            },
            async context =>
            {
                var parent = await context.Set<NotifyingNullableJsonParent>().SingleAsync();
                Assert.Null(parent.Children);
            });
    }

    [Theory, MemberData(nameof(IsAsyncNotifyingStrategyAndBoolData))] // Issue #33452
    public virtual async Task Nullable_json_collection_of_a_notifying_entity_replaced_between_null_and_populated_is_saved(
        bool async,
        ChangeTrackingStrategy strategy,
        bool toNull)
    {
        var contextFactory = await InitializeNotifyingNullableJsonCollectionTest(strategy);

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                context.Add(
                    new NotifyingNullableJsonParent
                    {
                        Name = "A",
                        Children = toNull ? [new NotifyingJsonChild { Name = "C1" }, new NotifyingJsonChild { Name = "C2" }] : null
                    });
                await context.SaveChangesAsync();
            },
            async context =>
            {
                var parent = await context.Set<NotifyingNullableJsonParent>().SingleAsync();
                if (toNull)
                {
                    Assert.Equal(2, parent.Children!.Count);
                    parent.Children = null;
                }
                else
                {
                    Assert.Null(parent.Children);
                    parent.Children = [new NotifyingJsonChild { Name = "C3" }, new NotifyingJsonChild { Name = "C4" }];
                }

                await SaveChanges(context, async);

                // The removed elements are no longer tracked, and the added ones are tracked as saved
                Assert.Equal(EntityState.Unchanged, context.Entry(parent).State);
                var childEntries = context.ChangeTracker.Entries<NotifyingJsonChild>().ToList();
                Assert.Equal(toNull ? 0 : 2, childEntries.Count);
                Assert.All(childEntries, e => Assert.Equal(EntityState.Unchanged, e.State));
                Assert.False(context.ChangeTracker.HasChanges());
            },
            async context =>
            {
                var parent = await context.Set<NotifyingNullableJsonParent>().SingleAsync();
                if (toNull)
                {
                    Assert.Null(parent.Children);
                }
                else
                {
                    Assert.Equal(["C3", "C4"], parent.Children!.Select(c => c.Name).Order());
                }
            });
    }

    [Theory, MemberData(nameof(IsAsyncAndNotifyingStrategyData))] // Issue #33452
    public virtual async Task Nullable_json_collection_of_a_notifying_entity_loaded_by_a_query_is_notified_of_added_and_removed_elements(
        bool async,
        ChangeTrackingStrategy strategy)
    {
        var contextFactory = await InitializeNotifyingNullableJsonCollectionTest(strategy);

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                context.Add(
                    new NotifyingNullableJsonParent
                    {
                        Name = "A", Children = [new NotifyingJsonChild { Name = "C1" }, new NotifyingJsonChild { Name = "C2" }]
                    });
                context.Add(new NotifyingNullableJsonParent { Name = "B", Children = [] });
                await context.SaveChangesAsync();
            },
            async context =>
            {
                var parents = await context.Set<NotifyingNullableJsonParent>().OrderBy(p => p.Name).ToListAsync();

                // The collections were created by the query, and no change notification was raised for them
                parents[0].Children!.Add(new NotifyingJsonChild { Name = "C3" });
                parents[0].Children!.Remove(parents[0].Children!.Single(c => c.Name == "C1"));
                parents[1].Children!.Add(new NotifyingJsonChild { Name = "D1" });

                await SaveChanges(context, async);
            },
            async context =>
            {
                var parents = await context.Set<NotifyingNullableJsonParent>().OrderBy(p => p.Name).ToListAsync();

                Assert.Equal(["C2", "C3"], parents[0].Children!.Select(c => c.Name).Order());
                Assert.Equal(["D1"], parents[1].Children!.Select(c => c.Name));
            });
    }

    [Theory, MemberData(nameof(IsAsyncAndNotifyingStrategyData))] // Issue #33452
    public virtual async Task Nullable_json_collections_of_a_notifying_entity_stored_as_null_stay_null_when_tracked(
        bool async,
        ChangeTrackingStrategy strategy)
    {
        var contextFactory = await InitializeNotifyingNullableJsonCollectionTest(strategy);

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                context.Add(
                    new NotifyingNullableJsonParent
                    {
                        Name = "A",
                        Children = null,
                        Outer = [new NotifyingJsonOuterItem { Name = "I1", Inner = null }, new NotifyingJsonOuterItem { Name = "I2", Inner = [] }]
                    });
                await context.SaveChangesAsync();
            },
            async context =>
            {
                var parent = await QuerySingle(context.Set<NotifyingNullableJsonParent>(), async);

                Assert.Null(parent.Children);
                var items = parent.Outer!.OrderBy(i => i.Name).ToList();
                Assert.Null(items[0].Inner);
                Assert.NotNull(items[1].Inner);
                Assert.Empty(items[1].Inner!);
                Assert.False(context.ChangeTracker.HasChanges());

                parent.Name = "B";
                await SaveChanges(context, async);

                Assert.Null(parent.Children);
            },
            async context =>
            {
                var parent = await context.Set<NotifyingNullableJsonParent>().SingleAsync();

                Assert.Equal("B", parent.Name);
                Assert.Null(parent.Children);
                var items = parent.Outer!.OrderBy(i => i.Name).ToList();
                Assert.Null(items[0].Inner);
                Assert.NotNull(items[1].Inner);
            });
    }

    [Theory, MemberData(nameof(IsAsyncAndNotifyingStrategyData))] // Issue #33452
    public virtual async Task Nullable_json_collection_of_a_notifying_entity_with_an_initializer_loaded_as_null_has_no_changes(
        bool async,
        ChangeTrackingStrategy strategy)
    {
        var contextFactory = await InitializeNotifyingNullableJsonCollectionTest(strategy);

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                context.Add(new NotifyingNullableJsonParent { Name = "A" });
                await context.SaveChangesAsync();
                await SetColumnValueAsync(context, "NotifyingNullableJsonParent", "InitializedChildren", "NULL");
            },
            async context =>
            {
                var parent = await QuerySingle(context.Set<NotifyingNullableJsonParent>(), async);

                Assert.Null(parent.InitializedChildren);
                Assert.False(context.ChangeTracker.HasChanges());
                Assert.Equal(EntityState.Unchanged, context.Entry(parent).State);
            });
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Optional_json_complex_property_with_an_initializer_stored_as_null_is_loaded_as_null(bool async)
    {
        var contextFactory = await InitializeInitializedJsonDocumentTest();

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                context.Add(new InitializedJsonDocumentParent { Name = "Null", Document = null, StructDocument = null });
                context.Add(
                    new InitializedJsonDocumentParent
                    {
                        Name = "Stored",
                        Document = new InitializedJsonDocument { Title = "Stored", Inner = null },
                        StructDocument = new InitializedJsonStructDocument { Title = "Stored", Inner = null }
                    });
                context.Add(
                    new InitializedJsonDocumentParent
                    {
                        Name = "StoredInner",
                        Document = new InitializedJsonDocument { Title = "StoredInner", Inner = new() { Value = "Stored" } },
                        StructDocument = new InitializedJsonStructDocument { Title = "StoredInner", Inner = new() { Value = "Stored" } }
                    });
                await context.SaveChangesAsync();
            },
            async context =>
            {
                var parents = await QueryList(context.Set<InitializedJsonDocumentParent>().OrderBy(p => p.Name), async);

                AssertLoadedFromDatabase(parents);
                Assert.False(context.ChangeTracker.HasChanges());

                foreach (var parent in parents)
                {
                    if (async)
                    {
                        await context.Entry(parent).ReloadAsync();
                    }
                    else
                    {
                        context.Entry(parent).Reload();
                    }
                }

                AssertLoadedFromDatabase(parents);
                Assert.False(context.ChangeTracker.HasChanges());
            },
            async context =>
            {
                var parents = await QueryList(
                    context.Set<InitializedJsonDocumentParent>().AsNoTracking().OrderBy(p => p.Name), async);

                AssertLoadedFromDatabase(parents);
            });

        static void AssertLoadedFromDatabase(List<InitializedJsonDocumentParent> parents)
        {
            Assert.Collection(
                parents,
                parent =>
                {
                    Assert.Equal("Null", parent.Name);
                    Assert.Null(parent.Document);
                    Assert.Null(parent.StructDocument);
                },
                parent =>
                {
                    Assert.Equal("Stored", parent.Name);
                    Assert.Equal("Stored", parent.Document!.Title);
                    Assert.Null(parent.Document.Inner);
                    Assert.Equal("Stored", parent.StructDocument!.Value.Title);
                    // The struct declares an optional JSON complex property, which is set to null on the struct itself, not a copy
                    Assert.Null(parent.StructDocument.Value.Inner);
                },
                parent =>
                {
                    Assert.Equal("StoredInner", parent.Name);
                    Assert.Equal("Stored", parent.Document!.Inner!.Value);
                    Assert.Equal("StoredInner", parent.StructDocument!.Value.Title);
                    Assert.Equal("Stored", parent.StructDocument.Value.Inner!.Value);
                });
        }
    }

    protected virtual Task<ContextFactory<DbContext>> InitializeInitializedJsonDocumentTest()
        => InitializeNonSharedTest<DbContext>(
            onModelCreating: mb => mb.Entity<InitializedJsonDocumentParent>(b =>
            {
                b.ComplexProperty(
                    p => p.Document, d =>
                    {
                        d.ToJson();
                        d.ComplexProperty(x => x.Inner);
                    });
                b.ComplexProperty<InitializedJsonStructDocument>(
                    p => p.StructDocument, d =>
                    {
                        d.ToJson();
                        d.ComplexProperty(x => x.Inner);
                    });
            }));

    private class InitializedJsonDocumentParent
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public InitializedJsonDocument? Document { get; set; } = new() { Title = "Initializer", Inner = new() { Value = "Initializer" } };
        public InitializedJsonStructDocument? StructDocument { get; set; } = new() { Title = "Initializer" };
    }

    private class InitializedJsonDocument
    {
        public string? Title { get; set; }
        public InitializedJsonInnerDocument? Inner { get; set; } = new() { Value = "Initializer" };
    }

    private class InitializedJsonInnerDocument
    {
        public string? Value { get; set; }
    }

    private struct InitializedJsonStructDocument()
    {
        public string? Title { get; set; }
        public InitializedJsonInnerDocument? Inner { get; set; } = new() { Value = "Initializer" };
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Reload_restores_json_complex_collections(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<DbContext>(
            onModelCreating: mb => mb.Entity<JsonCollectionOwner>(b =>
            {
                b.ComplexCollection(e => e.Items, i => i.ToJson());
                b.ComplexProperty(
                    e => e.Document, d =>
                    {
                        d.ToJson();
                        d.ComplexCollection(x => x.Tags);
                    });
            }));

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                context.Add(
                    new JsonCollectionOwner
                    {
                        Items = [new JsonCollectionItem { Value = "A" }, new JsonCollectionItem { Value = "B" }],
                        Document = new JsonCollectionDocument { Title = "Document", Tags = [new JsonCollectionItem { Value = "T" }] }
                    });
                await context.SaveChangesAsync();
            },
            async context =>
            {
                var owner = (await QueryList(context.Set<JsonCollectionOwner>(), async)).Single();
                owner.Items[0].Value = "Changed";
                owner.Items.Add(new JsonCollectionItem { Value = "Added" });
                owner.Document!.Tags.Clear();
                var entry = context.Entry(owner);

                var databaseValues = async ? await entry.GetDatabaseValuesAsync() : entry.GetDatabaseValues();
                Assert.Equal(["A", "B"], ((IList<JsonCollectionItem>)databaseValues!["Items"]!).Select(i => i.Value));

                if (async)
                {
                    await entry.ReloadAsync();
                }
                else
                {
                    entry.Reload();
                }

                Assert.Equal(["A", "B"], owner.Items.Select(i => i.Value));
                Assert.Equal("Document", owner.Document!.Title);
                Assert.Equal(["T"], owner.Document.Tags.Select(i => i.Value));
                Assert.Equal(EntityState.Unchanged, entry.State);
                Assert.False(context.ChangeTracker.HasChanges());
            });
    }

    private class JsonCollectionOwner
    {
        public int Id { get; set; }
        public List<JsonCollectionItem> Items { get; set; } = [];
        public JsonCollectionDocument? Document { get; set; }
    }

    private class JsonCollectionDocument
    {
        public string? Title { get; set; }
        public List<JsonCollectionItem> Tags { get; set; } = [];
    }

    private class JsonCollectionItem
    {
        public string? Value { get; set; }
    }

    private static Task<int> SaveChanges(DbContext context, bool async)
        => async ? context.SaveChangesAsync() : Task.FromResult(context.SaveChanges());

    private static Task<List<T>> QueryList<T>(IQueryable<T> query, bool async)
        => async ? query.ToListAsync() : Task.FromResult(query.ToList());

    private static Task<T> QuerySingle<T>(IQueryable<T> query, bool async)
        => async ? query.SingleAsync() : Task.FromResult(query.Single());

    /// <summary>
    ///     The model shared by the tests of nullable JSON collections (issue #33452) that don't need a particular entity shape: a root
    ///     collection with and without an initializer, a collection nested in a JSON reference, a collection nested in the elements
    ///     of a JSON collection, a collection declared on a derived type, and a concurrency token.
    /// </summary>
    protected virtual Task<ContextFactory<DbContext>> InitializeNullableJsonCollectionTest()
        => InitializeNonSharedTest<DbContext>(
            onModelCreating: mb =>
            {
                mb.Entity<NullableJsonParent>(b =>
                {
                    b.OwnsMany(p => p.Children, c => c.ToJson());
                    b.OwnsMany(p => p.InitializedChildren, c => c.ToJson());
                    b.OwnsOne(
                        p => p.Reference, r =>
                        {
                            r.ToJson();
                            r.OwnsMany(x => x.Items);
                        });
                    b.OwnsMany(
                        p => p.Outer, o =>
                        {
                            o.ToJson();
                            o.OwnsMany(x => x.Inner);
                        });
                });
                mb.Entity<NullableJsonDerivedParent>().OwnsMany(p => p.DerivedChildren, c => c.ToJson());
            },
            onConfiguring: IgnoreOwnedEntityMappedToJsonCollectionWarning);

    protected virtual Task<ContextFactory<DbContext>> InitializeRequiredNestedJsonCollectionTest()
        => InitializeNonSharedTest<DbContext>(
            onModelCreating: mb => mb.Entity<RequiredNestedJsonParent>(b =>
            {
                b.OwnsOne(
                    p => p.Reference, r =>
                    {
                        r.ToJson();
                        r.OwnsMany(x => x.Items);
                    });
                b.OwnsMany(
                    p => p.Outer, o =>
                    {
                        o.ToJson();
                        o.OwnsMany(x => x.Inner);
                    });
            }),
            onConfiguring: IgnoreOwnedEntityMappedToJsonCollectionWarning);

    /// <summary>
    ///     The model shared by the tests of JSON collections that aren't nullable (issue #33452): one that isn't annotated as nullable,
    ///     one that is opted out with <c>IsRequired()</c>, and one that is opted out with <see cref="RequiredAttribute" />.
    /// </summary>
    protected virtual Task<ContextFactory<DbContext>> InitializeNotNullableJsonCollectionTest()
        => InitializeNonSharedTest<DbContext>(
            onModelCreating: mb =>
            {
                mb.Entity<NotNullableJsonParent>(b =>
                {
                    b.OwnsMany(p => p.Children, c => c.ToJson());
                    b.OwnsMany(p => p.OptedOutChildren, c => c.ToJson());
                    b.OwnsMany(p => p.RequiredChildren, c => c.ToJson());

                    // Opts out of the nullable collection that the nullable reference type annotation would configure
                    b.Navigation(p => p.OptedOutChildren).IsRequired();
                });
            },
            onConfiguring: IgnoreOwnedEntityMappedToJsonCollectionWarning);

    /// <summary>
    ///     The model shared by the tests of nullable JSON collections (issue #33452) on entities that notify of their changes.
    /// </summary>
    protected virtual Task<ContextFactory<DbContext>> InitializeNotifyingNullableJsonCollectionTest(ChangeTrackingStrategy strategy)
        => InitializeNonSharedTest<DbContext>(
            onModelCreating: mb =>
            {
                mb.HasChangeTrackingStrategy(strategy);
                mb.Entity<NotifyingNullableJsonParent>(b =>
                {
                    b.OwnsMany(p => p.Children, c => c.ToJson());
                    b.OwnsMany(p => p.InitializedChildren, c => c.ToJson());
                    b.Navigation(p => p.InitializedChildren).UsePropertyAccessMode(PropertyAccessMode.Property);
                    b.OwnsMany(
                        p => p.Outer, o =>
                        {
                            o.ToJson();
                            o.OwnsMany(i => i.Inner);
                        });
                });
            },
            onConfiguring: IgnoreOwnedEntityMappedToJsonCollectionWarning);

    /// <summary>
    ///     Sets a column of all the rows of a table to the given SQL literal, as if done by another context.
    /// </summary>
    protected virtual Task SetColumnValueAsync(DbContext context, string table, string column, string sqlLiteral)
    {
        var sqlGenerationHelper = context.GetService<ISqlGenerationHelper>();

        // The braces of a JSON literal would otherwise be taken as the placeholders of parameters
        return context.Database.ExecuteSqlRawAsync(
            $"UPDATE {sqlGenerationHelper.DelimitIdentifier(table)} SET {sqlGenerationHelper.DelimitIdentifier(column)} = {sqlLiteral}"
                .Replace("{", "{{").Replace("}", "}}"));
    }

    private static void IgnoreOwnedEntityMappedToJsonCollectionWarning(DbContextOptionsBuilder builder)
        => builder.ConfigureWarnings(w => w.Ignore(RelationalEventId.OwnedEntityMappedToJsonCollectionWarning));

    private class NullableJsonParent
    {
        public int Id { get; set; }
        public string? Name { get; set; }

        [ConcurrencyCheck]
        public string? Token { get; set; }

        public List<JsonChild>? Children { get; set; }
        public List<JsonChild>? InitializedChildren { get; set; } = [];
        public JsonReference? Reference { get; set; }
        public List<JsonOuterItem>? Outer { get; set; }
    }

    private class NullableJsonDerivedParent : NullableJsonParent
    {
        public List<JsonChild>? DerivedChildren { get; set; }
    }

    private class JsonReference
    {
        public string? Name { get; set; }
        public List<JsonChild>? Items { get; set; }
    }

    private class JsonOuterItem
    {
        public string? Name { get; set; }
        public List<JsonChild>? Inner { get; set; }
    }

    private class JsonChild
    {
        public string? Name { get; set; }
    }

    private class RequiredNestedJsonParent
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public RequiredJsonReference Reference { get; set; } = null!;
        public List<RequiredJsonOuterItem> Outer { get; set; } = null!;
    }

    private class RequiredJsonReference
    {
        public string? Name { get; set; }
        public List<JsonChild> Items { get; set; } = null!;
    }

    private class RequiredJsonOuterItem
    {
        public string? Name { get; set; }
        public ICollection<JsonChild> Inner { get; set; } = null!;
    }

    private class NotNullableJsonParent
    {
        public int Id { get; set; }
        public List<JsonChild> Children { get; set; } = [];
        public List<JsonChild>? OptedOutChildren { get; set; } = [];

        // [Required] opts out of the nullable collection that the nullable reference type annotation would configure
        [Required]
        public List<JsonChild>? RequiredChildren { get; set; } = [];
    }

    private class NullableJsonBlog
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public List<JsonChild>? Children { get; set; }
        public List<NullableJsonPost> Posts { get; set; } = [];
    }

    private class NullableJsonPost
    {
        public int Id { get; set; }
        public int BlogId { get; set; }
        public string? Title { get; set; }
    }

    private class JsonOwnerParent
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public List<JsonParentOwnedChild>? Children { get; set; }
        public List<JsonOwnerOuterItem>? Outer { get; set; }
    }

    private class JsonParentOwnedChild
    {
        public string? Name { get; set; }
        public JsonOwnerParent? Parent { get; set; }
    }

    private class JsonOwnerOuterItem
    {
        public string? Name { get; set; }
        public List<JsonOwnerInnerItem>? Inner { get; set; }
    }

    private class JsonOwnerInnerItem
    {
        public string? Name { get; set; }
        public JsonOwnerOuterItem? Owner { get; set; }
    }

    private class CoercingNullableJsonParent
    {
        private List<JsonChild> _children = [];

        public int Id { get; set; }
        public string? Name { get; set; }

        public List<JsonChild>? Children
        {
            get => _children;
            set => _children = value ?? [];
        }
    }

    private class NotifyingNullableJsonParent : INotifyPropertyChanged, INotifyPropertyChanging
    {
        private int _id;
        private string? _name;
        private ObservableHashSet<NotifyingJsonChild>? _children;
        private ObservableHashSet<NotifyingJsonChild>? _initializedChildren = [];
        private ObservableHashSet<NotifyingJsonOuterItem>? _outer;

        public event PropertyChangedEventHandler? PropertyChanged;
        public event PropertyChangingEventHandler? PropertyChanging;

        public int Id
        {
            get => _id;
            set => SetValue(ref _id, value);
        }

        public string? Name
        {
            get => _name;
            set => SetValue(ref _name, value);
        }

        public ObservableHashSet<NotifyingJsonChild>? Children
        {
            get => _children;
            set => SetValue(ref _children, value);
        }

        public ObservableHashSet<NotifyingJsonChild>? InitializedChildren
        {
            get => _initializedChildren;
            set => SetValue(ref _initializedChildren, value);
        }

        public ObservableHashSet<NotifyingJsonOuterItem>? Outer
        {
            get => _outer;
            set => SetValue(ref _outer, value);
        }

        private void SetValue<T>(ref T field, T value, [CallerMemberName] string propertyName = "")
        {
            PropertyChanging?.Invoke(this, new PropertyChangingEventArgs(propertyName));
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    private class NotifyingJsonOuterItem : INotifyPropertyChanged, INotifyPropertyChanging
    {
        private string? _name;
        private ObservableHashSet<NotifyingJsonChild>? _inner;

        public event PropertyChangedEventHandler? PropertyChanged;
        public event PropertyChangingEventHandler? PropertyChanging;

        public string? Name
        {
            get => _name;
            set => SetValue(ref _name, value);
        }

        public ObservableHashSet<NotifyingJsonChild>? Inner
        {
            get => _inner;
            set => SetValue(ref _inner, value);
        }

        private void SetValue<T>(ref T field, T value, [CallerMemberName] string propertyName = "")
        {
            PropertyChanging?.Invoke(this, new PropertyChangingEventArgs(propertyName));
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    private class NotifyingJsonChild : INotifyPropertyChanged, INotifyPropertyChanging
    {
        private string? _name;

        public event PropertyChangedEventHandler? PropertyChanged;
        public event PropertyChangingEventHandler? PropertyChanging;

        public string? Name
        {
            get => _name;
            set
            {
                PropertyChanging?.Invoke(this, new PropertyChangingEventArgs(nameof(Name)));
                _name = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Name)));
            }
        }
    }

    protected virtual Task ExecuteWithStrategyInTransactionAsync(
        ContextFactory<DbContext> contextFactory,
        Func<DbContext, Task> testOperation,
        Func<DbContext, Task>? nestedTestOperation1 = null,
        Func<DbContext, Task>? nestedTestOperation2 = null,
        Func<DbContext, Task>? nestedTestOperation3 = null)
        => TestHelpers.ExecuteWithStrategyInTransactionAsync(
            contextFactory.CreateDbContext, UseTransaction, testOperation, nestedTestOperation1, nestedTestOperation2,
            nestedTestOperation3);

    public void UseTransaction(DatabaseFacade facade, IDbContextTransaction transaction)
        => facade.UseTransaction(transaction.GetDbTransaction());

    protected TestSqlLoggerFactory TestSqlLoggerFactory
        => (TestSqlLoggerFactory)ListLoggerFactory;
}
