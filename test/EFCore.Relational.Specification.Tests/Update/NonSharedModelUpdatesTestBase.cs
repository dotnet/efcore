// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

// ReSharper disable MethodHasAsyncOverload

using System.Text.Encodings.Web;
using System.Text.Json;

namespace Microsoft.EntityFrameworkCore.Update;

public abstract class NonSharedModelUpdatesTestBase(NonSharedFixture fixture)
    : NonSharedModelTestBase(fixture), IClassFixture<NonSharedFixture>
{
    protected override string NonSharedStoreName
        => "NonSharedModelUpdatesTestBase";

    [Theory, InlineData(false, false), InlineData(true, false), InlineData(false, true)]
    public virtual async Task Json_serialization_uses_configured_options_consistently(bool escapeCharacters, bool indented)
    {
        const string jsonPropertyName = "\u540D'\"\u79F0\\";
        var writerOptions = new JsonWriterOptions
        {
            Encoder = escapeCharacters ? JavaScriptEncoder.Default : JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            Indented = indented
        };
        var contextFactory = await InitializeNonSharedTest<DbContext>(
            onModelCreating: b => b.Entity<JsonEscapingEntity>(e =>
            {
                e.ToTable("JsonEscaping");
                e.Property(x => x.Id).ValueGeneratedNever();
                e.ComplexProperty(x => x.Value, p =>
                {
                    p.ToJson("Document");
                    p.Property(x => x.Text).HasJsonPropertyName(jsonPropertyName);
                });
                e.ComplexCollection(x => x.Values, p =>
                {
                    p.ToJson("Documents");
                    p.Property(x => x.Text).HasJsonPropertyName(jsonPropertyName);
                });
            }),
            onConfiguring: b =>
            {
                if (escapeCharacters || indented)
                {
                    b.UseJsonWriterOptions(writerOptions);
                }
            });

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                context.Add(
                    new JsonEscapingEntity
                    {
                        Id = 1,
                        Tags = ["\u503C"],
                        Value = new JsonEscapingValue { Text = "\u6D4B\u8BD5", Character = '\u540D', Strings = ["\u503C"] },
                        Values = [new JsonEscapingValue { Text = "\u6D4B\u8BD5", Character = '\u540D', Strings = ["\u503C"] }]
                    });
                await context.SaveChangesAsync();
                await AssertDocument(context, "\u6D4B\u8BD5");
                Assert.Equal(
                    1,
                    await context.Set<JsonEscapingEntity>().CountAsync(e => e.Values[e.Id - 1].Text == "\u6D4B\u8BD5"));
            },
            async context =>
            {
                var entity = await context.Set<JsonEscapingEntity>().SingleAsync(e => e.Value.Text == "\u6D4B\u8BD5");
                entity.Value.Text = "\u66F4\u65B0";
                await context.SaveChangesAsync();
                await AssertDocument(context, "\u66F4\u65B0", verifySerialization: false);
            },
            async context =>
            {
                var value = new JsonEscapingValue { Text = "\u53C2\u6570", Character = '\u540D', Strings = ["\u503C"] };
                await context.Set<JsonEscapingEntity>().ExecuteUpdateAsync(s => s.SetProperty(e => e.Value, value));
                await AssertDocument(context, "\u53C2\u6570");
            },
            async context =>
            {
                await context.Set<JsonEscapingEntity>().ExecuteUpdateAsync(
                    s => s.SetProperty(
                        e => e.Value,
                        new JsonEscapingValue { Text = "\u5E38\u91CF", Character = '\u540D', Strings = new List<string> { "\u503C" } }));
                await AssertDocument(context, "\u5E38\u91CF");
            });

        async Task AssertDocument(DbContext context, string text, bool verifySerialization = true)
        {
            var helper = context.GetService<ISqlGenerationHelper>();
            var json = await context.Database.SqlQueryRaw<string>(
                    $"SELECT {helper.DelimitIdentifier("Document")} AS {helper.DelimitIdentifier("Value")} "
                    + $"FROM {helper.DelimitIdentifier("JsonEscaping")}")
                .SingleAsync();

            using var document = JsonDocument.Parse(json);
            Assert.Equal(text, document.RootElement.GetProperty(jsonPropertyName).GetString());
            Assert.Equal("\u540D", document.RootElement.GetProperty("Character").GetString());
            Assert.Equal("\u503C", document.RootElement.GetProperty("Strings")[0].GetString());
            if (verifySerialization)
            {
                var encodedName = JsonEncodedText.Encode(jsonPropertyName, writerOptions.Encoder).Value;
                var encodedText = JsonEncodedText.Encode(text, writerOptions.Encoder).Value;
                Assert.Contains($"\"{encodedName}\":", json);
                Assert.Contains($"\"{encodedText}\"", json);
                Assert.Equal(indented, json.Contains('\n'));
            }

            Assert.Equal(text, await context.Set<JsonEscapingEntity>().Select(e => e.Value.Text).SingleAsync());
            Assert.Equal(new[] { "\u503C" }, (await context.Set<JsonEscapingEntity>().SingleAsync()).Tags);
        }
    }

    [Fact]
    public virtual async Task Json_reader_options_apply_to_structural_and_primitive_collections()
    {
        var contextFactory = await InitializeNonSharedTest<DbContext>(
            onModelCreating: b => b.Entity<JsonEscapingEntity>(e =>
            {
                e.ComplexProperty(x => x.Value, p => p.ToJson("Document"));
                e.Ignore(x => x.Values);
            }),
            onConfiguring: b => b.UseJsonReaderOptions(
                new JsonReaderOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip }));

        await using var context = contextFactory.CreateDbContext();
        var helper = context.GetService<ISqlGenerationHelper>();
        var entity = await context.Set<JsonEscapingEntity>().FromSqlRaw(
                $"SELECT 1 AS {helper.DelimitIdentifier("Id")}, "
                + $"{{0}} AS {helper.DelimitIdentifier("Document")}, {{1}} AS {helper.DelimitIdentifier("Tags")}",
                """{"Text":"value","Character":"X","Strings":["nested", /* comment */],}""",
                """["root", /* comment */]""")
            .SingleAsync();

        Assert.Equal("value", entity.Value.Text);
        Assert.Equal('X', entity.Value.Character);
        Assert.Equal(new[] { "nested" }, entity.Value.Strings);
        Assert.Equal(new[] { "root" }, entity.Tags);
        Assert.Equal(
            new[] { "root" },
            await context.Set<JsonEscapingEntity>().FromSqlRaw(
                    $"SELECT 1 AS {helper.DelimitIdentifier("Id")}, "
                    + $"{{0}} AS {helper.DelimitIdentifier("Document")}, {{1}} AS {helper.DelimitIdentifier("Tags")}",
                    """{"Text":"value","Character":"X","Strings":[]}""",
                    """["root",]""")
                .Select(e => e.Tags).SingleAsync());
    }

    public class JsonEscapingEntity
    {
        public int Id { get; set; }
        public List<string> Tags { get; set; } = [];
        public JsonEscapingValue Value { get; set; } = null!;
        public List<JsonEscapingValue> Values { get; set; } = [];
    }

    public class JsonEscapingValue
    {
        public string Text { get; set; } = null!;
        public char Character { get; set; }
        public List<string> Strings { get; set; } = [];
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
