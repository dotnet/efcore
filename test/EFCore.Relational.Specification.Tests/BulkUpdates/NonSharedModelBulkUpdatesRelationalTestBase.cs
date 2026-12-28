// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel.DataAnnotations.Schema;
using System.Globalization;
using System.Linq.Expressions;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.Storage.Json;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Microsoft.EntityFrameworkCore.BulkUpdates;

public abstract class NonSharedModelBulkUpdatesRelationalTestBase(NonSharedFixture fixture) : NonSharedModelBulkUpdatesTestBase(fixture)
{
    protected override string NonSharedStoreName
        => "NonSharedModelBulkUpdatesTests";

    [Theory]
    [InlineData(false, false, false), InlineData(true, false, false)]
    [InlineData(false, true, false), InlineData(true, true, false)]
    [InlineData(false, false, true), InlineData(true, false, true)]
    [InlineData(false, true, true), InlineData(true, true, true)]
    public virtual async Task Update_JSON_numeric_null_sentinel(bool async, bool executeUpdate, bool converted)
    {
        var factory = await InitializeNonSharedTest<PoolableDbContext>(
            onModelCreating: b =>
            {
                var entity = b.Entity<JsonNullNumberItem>();
                entity.Property(e => e.Id).ValueGeneratedNever();
                var property = executeUpdate
                    ? entity.ComplexProperty(e => e.Data).ToJson().Property(e => e.Number).Metadata
                    : entity.OwnsOne(e => e.Data).ToJson().Property(e => e.Number).Metadata;
                property.SetJsonValueReaderWriterType(typeof(NullNumberJsonReaderWriter));
                if (converted)
                {
#pragma warning disable EF1001 // Internal EF Core API usage.
                    property.SetValueConverter(
                        new ValueConverter<decimal?, decimal?>(
                            v => v == -2m ? null : v,
                            v => v ?? -2m,
                            convertsNulls: true));
#pragma warning restore EF1001
                }
            },
            seed: context =>
            {
                context.Add(new JsonNullNumberItem { Id = 1, Data = new JsonNullNumberData { Number = 0m } });
                return context.SaveChangesAsync();
            });
        await using var context = factory.CreateDbContext();
        await context.Database.OpenConnectionAsync();
        var query = context.Set<JsonNullNumberItem>();
        var item = async ? await query.SingleAsync() : query.Single();
        ClearLog();

        foreach (var number in new decimal?[] { converted ? -2m : null, 12345678901234567890.12345678m })
        {
            if (executeUpdate)
            {
                Assert.Equal(
                    1, async
                        ? await query.ExecuteUpdateAsync(s => s.SetProperty(e => e.Data.Number, number))
                        : query.ExecuteUpdate(s => s.SetProperty(e => e.Data.Number, number)));
            }
            else
            {
                item.Data.Number = number;
                Assert.Equal(1, async ? await context.SaveChangesAsync() : context.SaveChanges());
            }

            await using var command = context.Database.GetDbConnection().CreateCommand();
            command.CommandText = ((RelationalTestStore)NonSharedTestStore)
                .NormalizeDelimitersInRawString("SELECT [Data] FROM [JsonNullNumberItem]");
            using var document = JsonDocument.Parse(
                Assert.IsType<string>(async ? await command.ExecuteScalarAsync() : command.ExecuteScalar()));
            Assert.Equal(
                number is null or -2m ? -1m : number,
                document.RootElement.GetProperty(nameof(JsonNullNumberData.Number)).GetDecimal());
            var reloaded = async ? await query.AsNoTracking().SingleAsync() : query.AsNoTracking().Single();
            Assert.Equal(number, reloaded.Data.Number);
        }
    }

    protected class JsonNullNumberItem
    {
        public int Id { get; set; }
        public JsonNullNumberData Data { get; set; } = null!;
    }

    protected class JsonNullNumberData
    {
        public decimal? Number { get; set; }
    }

    public sealed class NullNumberJsonReaderWriter : JsonValueReaderWriter<decimal?>
    {
        public override bool HandlesNullWrites
            => true;

        public override decimal? FromJsonTyped(ref Utf8JsonReaderManager manager, DbContext? context = null, object? existingObject = null)
        {
            var number = manager.CurrentReader.GetDecimal();
            return number == -1m ? null : number;
        }

        public override void ToJsonTyped(Utf8JsonWriter writer, decimal? value, DbContext? context = null)
            => writer.WriteNumberValue(value ?? -1m);

        public override Expression ConstructorExpression
            => Expression.New(typeof(NullNumberJsonReaderWriter));
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Update_JSON_quoted_number_rejects_row_dependent_assignments(bool async)
    {
        var factory = await InitializeNonSharedTest<PoolableDbContext>(
            onModelCreating: b =>
            {
                var entity = b.Entity<JsonTextItem>();
                entity.Property(e => e.Id).ValueGeneratedNever();
                entity.ComplexProperty(e => e.Data).ToJson().Property(e => e.Number)
                    .HasJsonValueReaderWriter<QuotedNumberJsonReaderWriter>();
            },
            seed: context =>
            {
                context.Add(new JsonTextItem { Id = 1, Data = new JsonTextData { Text = "text", Number = 42 } });
                return context.SaveChangesAsync();
            });
        await using var context = factory.CreateDbContext();
        var query = context.Set<JsonTextItem>();

        foreach (var (source, error) in new (Expression<Func<JsonTextItem, int>>, string)[]
                 {
                     (e => e.Id, RelationalStrings.ExecuteUpdateCannotSetJsonPropertyToNonJsonColumn),
                     (e => e.Data.Number, RelationalStrings.ExecuteUpdateCannotSetJsonPropertyToArbitraryExpression)
                 })
        {
            await AssertTranslationFailedWithDetails(
                error,
                () => async
                    ? query.ExecuteUpdateAsync(s => s.SetProperty(e => e.Data.Number, source))
                    : Task.FromResult(query.ExecuteUpdate(s => s.SetProperty(e => e.Data.Number, source))));
        }

        var number = 43;
        ClearLog();
        Assert.Equal(
            1, async
                ? await query.ExecuteUpdateAsync(s => s.SetProperty(e => e.Data.Number, number))
                : query.ExecuteUpdate(s => s.SetProperty(e => e.Data.Number, number)));
        var result = query.AsNoTracking().Select(e => e.Data.Number);
        Assert.Equal(number, async ? await result.SingleAsync() : result.Single());
    }

    public sealed class QuotedNumberJsonReaderWriter : JsonValueReaderWriter<int>
    {
        public override int FromJsonTyped(ref Utf8JsonReaderManager manager, DbContext? context = null, object? existingObject = null)
            => int.Parse(manager.CurrentReader.GetString()!, CultureInfo.InvariantCulture);

        public override void ToJsonTyped(Utf8JsonWriter writer, int value, DbContext? context = null)
            => writer.WriteStringValue(value.ToString(CultureInfo.InvariantCulture));

        public override Expression ConstructorExpression
            => Expression.New(typeof(QuotedNumberJsonReaderWriter));
    }

    [Theory]
    [InlineData(false, false, false), InlineData(true, false, false)]
    [InlineData(false, true, false), InlineData(true, true, false)]
    [InlineData(false, false, true), InlineData(true, false, true)]
    [InlineData(false, true, true), InlineData(true, true, true)]
    public virtual async Task Update_JSON_strings_of_different_lengths(bool async, bool executeUpdate, bool converted)
    {
        var factory = await InitializeNonSharedTest<PoolableDbContext>(
            onModelCreating: b =>
            {
                var entity = b.Entity<JsonTextItem>();
                entity.Property(e => e.Id).ValueGeneratedNever();
                var property = executeUpdate
                    ? entity.ComplexProperty(e => e.Data).ToJson().Property(e => e.Text).Metadata
                    : entity.OwnsOne(e => e.Data).ToJson().Property(e => e.Text).Metadata;
                if (converted)
                {
                    property.SetValueConverter(new ValueConverter<string, string>(v => v + "!", v => v.Substring(0, v.Length - 1)));
                }
            },
            seed: async context =>
            {
                context.Add(new JsonTextItem { Id = 1, Data = new JsonTextData { Text = "before" } });
                await context.SaveChangesAsync();
            });
        await using var context = factory.CreateDbContext();
        var query = context.Set<JsonTextItem>();
        var item = async ? await query.SingleAsync() : query.Single();
        ClearLog();

        foreach (var text in new[] { "a", new string('b', 3999), new string('c', 4001) })
        {
            if (executeUpdate)
            {
                Assert.Equal(
                    1, async
                        ? await query.ExecuteUpdateAsync(s => s.SetProperty(e => e.Data.Text, text))
                        : query.ExecuteUpdate(s => s.SetProperty(e => e.Data.Text, text)));
            }
            else
            {
                item.Data.Text = text;
                Assert.Equal(1, async ? await context.SaveChangesAsync() : context.SaveChanges());
            }

            var reloaded = async ? await query.AsNoTracking().SingleAsync() : query.AsNoTracking().Single();
            Assert.Equal(text, reloaded.Data.Text);
        }
    }

    protected class JsonTextItem
    {
        public int Id { get; set; }
        public JsonTextData Data { get; set; } = null!;
    }

    protected class JsonTextData
    {
        public string Text { get; set; } = null!;
        public int Number { get; set; }
    }

    [Theory, InlineData(false), InlineData(true)]
    public virtual async Task Update_JSON_enum_from_equally_mapped_member(bool async)
    {
        var factory = await InitializeNonSharedTest<PoolableDbContext>(
            configureConventions: c => c.DefaultTypeMapping<DayOfWeek>()
                .HasJsonValueReaderWriter<JsonSignedEnumReaderWriter<DayOfWeek>>(),
            onModelCreating: b =>
            {
                var entity = b.Entity<JsonEnumItem>();
                entity.Property(e => e.Id).ValueGeneratedNever();
                entity.ComplexProperty(e => e.Data).ToJson();
            },
            seed: context =>
            {
                context.Add(new JsonEnumItem { Id = 1, Day = DayOfWeek.Friday, Data = new JsonEnumData() });
                return context.SaveChangesAsync();
            });
        await using var context = factory.CreateDbContext();
        ClearLog();
        var query = context.Set<JsonEnumItem>();
        Assert.Equal(
            1, async
                ? await query.ExecuteUpdateAsync(s => s.SetProperty(e => e.Data.Day, e => e.Day))
                : query.ExecuteUpdate(s => s.SetProperty(e => e.Data.Day, e => e.Day)));
        Assert.Equal(DayOfWeek.Friday, async
            ? await query.Select(e => e.Data.Day).SingleAsync()
            : query.Select(e => e.Data.Day).Single());
    }

    protected class JsonEnumItem
    {
        public int Id { get; set; }
        public DayOfWeek Day { get; set; }
        public JsonEnumData Data { get; set; } = null!;
    }

    protected class JsonEnumData
    {
        public DayOfWeek Day { get; set; }
    }

    [Theory, InlineData(false, false), InlineData(true, false), InlineData(false, true), InlineData(true, true)]
    public virtual async Task Update_JSON_scalar_with_custom_reader_writer(bool async, bool typeMappingDefault)
    {
        var factory = await InitializeNonSharedTest<PoolableDbContext>(
            onModelCreating: b =>
            {
                var entity = b.Entity<JsonWriterItem>().ToTable("JsonWriterItems");
                entity.Property(e => e.Id).ValueGeneratedNever();
                var data = entity.ComplexProperty(e => e.Data).ToJson();
                data.Property(e => e.Number).HasConversion<string>();
                data.Property(e => e.Timestamp).HasConversion(
                    new ValueConverter<DateTime, long>(
                        v => new DateTimeOffset(v).ToUnixTimeMilliseconds(),
                        v => DateTimeOffset.FromUnixTimeMilliseconds(v).UtcDateTime));
                data.Property(e => e.Enabled).HasConversion(new BoolToStringConverter("no", "yes"));
                data.PrimitiveCollection(e => e.Numbers).ElementType().HasJsonValueReaderWriter<JsonInt32ReaderWriter>();
                data.PrimitiveCollection(e => e.EncodedNumbers).ElementType()
                    .HasConversion<string>().HasJsonValueReaderWriter<JsonStringReaderWriter>();
                data.PrimitiveCollection(e => e.OtherEncodedNumbers).ElementType()
                    .HasConversion<string>().HasJsonValueReaderWriter<JsonStringReaderWriter>();
                if (!typeMappingDefault)
                {
                    data.Property(e => e.Number).HasJsonValueReaderWriter<JsonStringReaderWriter>();
                    data.Property(e => e.Timestamp).HasJsonValueReaderWriter<JsonInt64ReaderWriter>();
                    data.Property(e => e.Enabled).HasJsonValueReaderWriter<JsonStringReaderWriter>();
                }
            },
            configureConventions: c =>
            {
                if (typeMappingDefault)
                {
                    c.DefaultTypeMapping<int>().HasJsonValueReaderWriter<JsonStringReaderWriter>();
                    c.DefaultTypeMapping<DateTime>().HasJsonValueReaderWriter<JsonInt64ReaderWriter>();
                    c.DefaultTypeMapping<bool>().HasJsonValueReaderWriter<JsonStringReaderWriter>();
                }
            },
            seed: context =>
            {
                context.Add(
                    new JsonWriterItem
                    {
                        Id = 1, NativeNumber = 7,
                        Data = new JsonWriterData
                        {
                            Number = 1, Timestamp = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                            Numbers = [42], EncodedNumbers = [1], OtherEncodedNumbers = [7]
                        }
                    });
                return context.SaveChangesAsync();
            });
        await using var context = factory.CreateDbContext();
        await context.Database.OpenConnectionAsync();
        var query = context.Set<JsonWriterItem>();
        var expectedEnabled = false;
        var expectedNativeNumber = 7;
        var expectedPreciseNumber = 0m;
        List<int> encodedNumbers = [2, 3];
        Assert.Equal(
            1, async
                ? await query.ExecuteUpdateAsync(s => s.SetProperty(e => e.Data.EncodedNumbers, encodedNumbers))
                : query.ExecuteUpdate(s => s.SetProperty(e => e.Data.EncodedNumbers, encodedNumbers)));
        Assert.Equal(
            new[] { 2, 3 }, async
                ? await query.Select(e => e.Data.EncodedNumbers).SingleAsync()
                : query.Select(e => e.Data.EncodedNumbers).Single());
        Assert.Equal(
            1, async
                ? await query.ExecuteUpdateAsync(s => s.SetProperty(e => e.Data.EncodedNumbers, new List<int> { 4, 5 }))
                : query.ExecuteUpdate(s => s.SetProperty(e => e.Data.EncodedNumbers, new List<int> { 4, 5 })));
        Assert.Equal(
            new[] { 4, 5 }, async
                ? await query.Select(e => e.Data.EncodedNumbers).SingleAsync()
                : query.Select(e => e.Data.EncodedNumbers).Single());
        await AssertTranslationFailedWithDetails(
            RelationalStrings.ExecuteUpdateCannotSetJsonPropertyToArbitraryExpression,
            async () =>
            {
                if (async)
                {
                    await query.ExecuteUpdateAsync(s => s.SetProperty(e => e.Data.EncodedNumbers, e => e.Data.Numbers));
                }
                else
                {
                    query.ExecuteUpdate(s => s.SetProperty(e => e.Data.EncodedNumbers, e => e.Data.Numbers));
                }
            });
        Assert.Equal(
            1, async
                ? await query.ExecuteUpdateAsync(s => s.SetProperty(e => e.Data.EncodedNumbers, e => e.Data.OtherEncodedNumbers))
                : query.ExecuteUpdate(s => s.SetProperty(e => e.Data.EncodedNumbers, e => e.Data.OtherEncodedNumbers)));
        foreach (var smallNumber in new[] { 1E-30, 1.5E-28 })
        {
            Assert.Equal(
                1, async
                    ? await query.ExecuteUpdateAsync(s => s.SetProperty(e => e.Data.SmallNumber, smallNumber))
                    : query.ExecuteUpdate(s => s.SetProperty(e => e.Data.SmallNumber, smallNumber)));
            var scalar = query.AsNoTracking().Select(e => e.Data.SmallNumber);
            Assert.Equal(smallNumber, async ? await scalar.SingleAsync() : scalar.Single());
            await using var command = context.Database.GetDbConnection().CreateCommand();
            command.CommandText = ((RelationalTestStore)NonSharedTestStore)
                .NormalizeDelimitersInRawString("SELECT [Data] FROM [JsonWriterItems]");
            using var document = JsonDocument.Parse(
                Assert.IsType<string>(async ? await command.ExecuteScalarAsync() : command.ExecuteScalar()));
            Assert.Equal(smallNumber, document.RootElement.GetProperty(nameof(JsonWriterData.SmallNumber)).GetDouble());
        }

        Assert.Equal(
            1, async
                ? await query.ExecuteUpdateAsync(s => s.SetProperty(e => e.Data.Number, 42))
                : query.ExecuteUpdate(s => s.SetProperty(e => e.Data.Number, 42)));
        await AssertData(42, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));

        var timestamp = new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc);
        Assert.Equal(
            1, async
                ? await query.ExecuteUpdateAsync(s => s.SetProperty(e => e.Data.Timestamp, timestamp))
                : query.ExecuteUpdate(s => s.SetProperty(e => e.Data.Timestamp, timestamp)));
        await AssertData(42, timestamp);

        expectedPreciseNumber = 12345678901234567890.12345678m;
        Assert.Equal(
            1, async
                ? await query.ExecuteUpdateAsync(s => s.SetProperty(e => e.Data.PreciseNumber, expectedPreciseNumber))
                : query.ExecuteUpdate(s => s.SetProperty(e => e.Data.PreciseNumber, expectedPreciseNumber)));
        await AssertData(42, timestamp);

        Assert.Equal(
            1, async
                ? await query.ExecuteUpdateAsync(s => s.SetProperty(e => e.Data.Enabled, false))
                : query.ExecuteUpdate(s => s.SetProperty(e => e.Data.Enabled, false)));
        await AssertData(42, timestamp);
        var enabled = true;
        Assert.Equal(
            1, async
                ? await query.ExecuteUpdateAsync(s => s.SetProperty(e => e.Data.Enabled, enabled))
                : query.ExecuteUpdate(s => s.SetProperty(e => e.Data.Enabled, enabled)));
        expectedEnabled = enabled;
        await AssertData(42, timestamp);

        for (var number = 43; number <= 44; number++)
        {
            ClearLog();
            Assert.Equal(
                1, async
                    ? await query.ExecuteUpdateAsync(s => s
                        .SetProperty(e => e.NativeNumber, number)
                        .SetProperty(e => e.Data.Number, number))
                    : query.ExecuteUpdate(s => s
                        .SetProperty(e => e.NativeNumber, number)
                        .SetProperty(e => e.Data.Number, number)));
            expectedNativeNumber = number;
            await AssertData(number, timestamp);
        }

        await AssertTranslationFailedWithDetails(
            RelationalStrings.ExecuteUpdateCannotSetJsonPropertyToArbitraryExpression,
            async () =>
            {
                if (async)
                {
                    await query.ExecuteUpdateAsync(s => s.SetProperty(e => e.Data.Number, e => e.Data.Number + 1));
                }
                else
                {
                    query.ExecuteUpdate(s => s.SetProperty(e => e.Data.Number, e => e.Data.Number + 1));
                }
            });
        await AssertTranslationFailedWithDetails(
            RelationalStrings.ExecuteUpdateCannotSetJsonPropertyToNonJsonColumn,
            async () =>
            {
                if (async)
                {
                    await query.ExecuteUpdateAsync(s => s.SetProperty(e => e.Data.Number, e => e.NativeNumber));
                }
                else
                {
                    query.ExecuteUpdate(s => s.SetProperty(e => e.Data.Number, e => e.NativeNumber));
                }
            });

        async Task AssertData(int expectedNumber, DateTime expectedTimestamp)
        {
            var item = async ? await query.AsNoTracking().SingleAsync() : query.AsNoTracking().Single();
            Assert.Equal(expectedNumber, item.Data.Number);
            Assert.Equal(expectedTimestamp, item.Data.Timestamp);
            Assert.Equal(expectedEnabled, item.Data.Enabled);
            Assert.Equal(expectedNativeNumber, item.NativeNumber);
            Assert.Equal(1.5E-28, item.Data.SmallNumber);
            Assert.Equal(expectedPreciseNumber, item.Data.PreciseNumber);
            Assert.Equal(new[] { 42 }, item.Data.Numbers);
            Assert.Equal(new[] { 7 }, item.Data.EncodedNumbers);
            await using var command = context.Database.GetDbConnection().CreateCommand();
            command.CommandText = ((RelationalTestStore)NonSharedTestStore)
                .NormalizeDelimitersInRawString("SELECT [Data] FROM [JsonWriterItems]");
            var json = async ? await command.ExecuteScalarAsync() : command.ExecuteScalar();
            using var document = JsonDocument.Parse(Assert.IsType<string>(json));
            Assert.Equal(expectedNumber.ToString(CultureInfo.InvariantCulture), document.RootElement.GetProperty("Number").GetString());
            Assert.Equal(expectedEnabled ? "yes" : "no", document.RootElement.GetProperty("Enabled").GetString());
            Assert.Equal("7", Assert.Single(document.RootElement.GetProperty("EncodedNumbers").EnumerateArray()).GetString());
            Assert.Equal(
                new DateTimeOffset(expectedTimestamp).ToUnixTimeMilliseconds(),
                document.RootElement.GetProperty("Timestamp").GetInt64());
        }
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Update_JSON_columns_with_same_parameter_and_different_conversions(bool async)
    {
        var factory = await InitializeNonSharedTest<PoolableDbContext>(
            onModelCreating: b =>
            {
                var entity = b.Entity<JsonPairItem>();
                entity.Property(e => e.Id).ValueGeneratedNever();
                entity.ComplexProperty(e => e.First).ToJson();
                entity.ComplexProperty(e => e.Second).ToJson().Property(e => e.Number).HasConversion<string>();
            },
            seed: context =>
            {
                context.Add(
                    new JsonPairItem { Id = 1, First = new JsonPairData { Number = 1 }, Second = new JsonPairData { Number = 2 } });
                return context.SaveChangesAsync();
            });
        await using var context = factory.CreateDbContext();
        var query = context.Set<JsonPairItem>();
        var p = new JsonPairData { Number = 42 };
        ClearLog();

        Assert.Equal(
            1, async
                ? await query.ExecuteUpdateAsync(s => s.SetProperty(e => e.First, p).SetProperty(e => e.Second, p))
                : query.ExecuteUpdate(s => s.SetProperty(e => e.First, p).SetProperty(e => e.Second, p)));
        var item = async ? await query.AsNoTracking().SingleAsync() : query.AsNoTracking().Single();
        Assert.Equal(42, item.First.Number);
        Assert.Equal(42, item.Second.Number);
    }

    [Theory, InlineData(false, false), InlineData(true, false), InlineData(false, true), InlineData(true, true)]
    public virtual async Task Update_JSON_with_parameter_name_collision(bool async, bool wholeDocument)
    {
        var factory = await InitializeNonSharedTest<PoolableDbContext>(
            onModelCreating: b =>
            {
                var entity = b.Entity<JsonPairItem>();
                entity.Property(e => e.Id).ValueGeneratedNever();
                entity.ComplexProperty(e => e.First).ToJson();
                entity.ComplexProperty(e => e.Second).ToJson();
            },
            seed: context =>
            {
                context.AddRange(
                    new JsonPairItem { Id = 1, First = new JsonPairData { Number = 1 }, Second = new JsonPairData { Number = 2 } },
                    new JsonPairItem { Id = 2, First = new JsonPairData { Number = 3 }, Second = new JsonPairData { Number = 4 } });
                return context.SaveChangesAsync();
            });
        await using var context = factory.CreateDbContext();
        var json_number = 1;
        var json_p = 1;
        var query = context.Set<JsonPairItem>().Where(e => e.Id == json_number && e.Id == json_p);
        var number = 42;
        var p = new JsonPairData { Number = number };
        ClearLog();

        var affected = wholeDocument
            ? async
                ? await query.ExecuteUpdateAsync(s => s.SetProperty(e => e.First, p))
                : query.ExecuteUpdate(s => s.SetProperty(e => e.First, p))
            : async
                ? await query.ExecuteUpdateAsync(s => s.SetProperty(e => e.First.Number, e => number))
                : query.ExecuteUpdate(s => s.SetProperty(e => e.First.Number, e => number));
        Assert.Equal(1, affected);

        var results = context.Set<JsonPairItem>().AsNoTracking().OrderBy(e => e.Id);
        var items = async ? await results.ToListAsync() : results.ToList();
        Assert.Collection(
            items,
            item =>
            {
                Assert.Equal(1, item.Id);
                Assert.Equal(42, item.First.Number);
                Assert.Equal(2, item.Second.Number);
            },
            item =>
            {
                Assert.Equal(2, item.Id);
                Assert.Equal(3, item.First.Number);
                Assert.Equal(4, item.Second.Number);
            });
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Update_complex_type_with_flattened_parameter_name_collision(bool async)
    {
        var factory = await InitializeNonSharedTest<PoolableDbContext>(
            onModelCreating: b =>
            {
                var entity = b.Entity<FlattenedNameCustomer>();
                entity.Property(e => e.Id).ValueGeneratedNever();
                entity.ComplexProperty(
                    e => e.Billing, cb =>
                    {
                        // Billing.Address_City and Billing.Address.City would otherwise both map to Billing_Address_City
                        cb.Property(e => e.Address_City).HasColumnName("LegacyCity");
                        cb.ComplexProperty(e => e.Address);
                    });
            },
            seed: context =>
            {
                context.Add(
                    new FlattenedNameCustomer
                    {
                        Id = 1,
                        Billing = new FlattenedNameDetails { Address_City = "Calliaqua", Address = new FlattenedNameAddress { City = "Kingstown" } }
                    });
                return context.SaveChangesAsync();
            });
        await using var context = factory.CreateDbContext();
        var query = context.Set<FlattenedNameCustomer>();
        // Both properties are set from runtime parameters named complex_type_{parameter}_Address_City
        var details = new FlattenedNameDetails { Address_City = "Kingstown", Address = new FlattenedNameAddress { City = "Calliaqua" } };
        ClearLog();

        Assert.Equal(
            1, async
                ? await query.ExecuteUpdateAsync(s => s.SetProperty(e => e.Billing, details))
                : query.ExecuteUpdate(s => s.SetProperty(e => e.Billing, details)));
        var customer = async ? await query.AsNoTracking().SingleAsync() : query.AsNoTracking().Single();
        Assert.Equal("Kingstown", customer.Billing.Address_City);
        Assert.Equal("Calliaqua", customer.Billing.Address.City);
    }

    protected class FlattenedNameCustomer
    {
        public int Id { get; set; }
        public FlattenedNameDetails Billing { get; set; } = null!;
    }

    protected class FlattenedNameDetails
    {
        public string Address_City { get; set; } = null!;
        public FlattenedNameAddress Address { get; set; } = null!;
    }

    protected class FlattenedNameAddress
    {
        public string City { get; set; } = null!;
    }

    protected class JsonPairItem
    {
        public int Id { get; set; }
        public JsonPairData First { get; set; } = null!;
        public JsonPairData Second { get; set; } = null!;
    }

    protected class JsonPairData
    {
        public int Number { get; set; }
    }

    protected class JsonWriterItem
    {
        public int Id { get; set; }
        public int NativeNumber { get; set; }
        public JsonWriterData Data { get; set; } = null!;
    }

    protected class JsonWriterData
    {
        public int Number { get; set; }
        public DateTime Timestamp { get; set; }
        public bool Enabled { get; set; }
        public double SmallNumber { get; set; }
        public decimal PreciseNumber { get; set; }
        public List<int> Numbers { get; set; } = [];
        public List<int> EncodedNumbers { get; set; } = [];
        public List<int> OtherEncodedNumbers { get; set; } = [];
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Delete_aggregate_root_when_table_sharing_with_non_owned_throws(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<Context28671>(
            onModelCreating: mb =>
            {
                mb.Entity<Owner>().HasOne<OtherReference>().WithOne().HasForeignKey<OtherReference>(e => e.Id);
                mb.Entity<OtherReference>().ToTable(nameof(Owner));
            });

        await AssertTranslationFailedWithDetails(
            RelationalStrings.ExecuteDeleteOnTableSplitting(nameof(Owner)),
            () => AssertDelete(
                async, contextFactory.CreateDbContext,
                context => context.Set<Owner>(), rowsAffectedCount: 0));
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Update_main_table_in_entity_with_entity_splitting(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<DbContext>(
            onModelCreating: mb => mb.Entity<Blog>()
                .ToTable("Blogs")
                .SplitToTable(
                    "BlogsPart1", tb =>
                    {
                        tb.Property(b => b.Title);
                        tb.Property(b => b.Rating);
                    }),
            seed: async context =>
            {
                context.Set<Blog>().Add(new Blog { Title = "SomeBlog" });
                await context.SaveChangesAsync();
            });

        await AssertUpdate(
            async,
            contextFactory.CreateDbContext,
            ss => ss.Set<Blog>(),
            s => s.SetProperty(b => b.CreationTimestamp, b => new DateTime(2020, 1, 1)),
            rowsAffectedCount: 1);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Update_non_main_table_in_entity_with_entity_splitting(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<DbContext>(
            onModelCreating: mb => mb.Entity<Blog>()
                .ToTable("Blogs")
                .SplitToTable(
                    "BlogsPart1", tb =>
                    {
                        tb.Property(b => b.Title);
                        tb.Property(b => b.Rating);
                    }),
            seed: async context =>
            {
                context.Set<Blog>().Add(new Blog { Title = "SomeBlog" });
                await context.SaveChangesAsync();
            });

        await AssertUpdate(
            async,
            contextFactory.CreateDbContext,
            ss => ss.Set<Blog>(),
            s => s
                .SetProperty(b => b.Title, b => b.Rating.ToString())
                .SetProperty(b => b.Rating, b => b.Title!.Length),
            rowsAffectedCount: 1);
    }

    [Theory, MemberData(nameof(IsAsyncData))] // #34677
    public virtual async Task Delete_with_view_mapping(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<Context34677>(seed: async context => await context.Seed());

        await AssertDelete(
            async,
            contextFactory.CreateDbContext,
            ss => ss.Foos,
            rowsAffectedCount: 1);
    }

    [Theory, MemberData(nameof(IsAsyncData))] // #34677
    public virtual async Task Update_with_view_mapping(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<Context34677>(seed: async context => await context.Seed());

        await AssertUpdate(
            async,
            contextFactory.CreateDbContext,
            ss => ss.Foos,
            s => s.SetProperty(f => f.Data, "Updated"),
            rowsAffectedCount: 1);
    }

    [Theory, MemberData(nameof(IsAsyncData))] // #34677
    public virtual async Task Update_complex_type_with_view_mapping(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<Context34677>(seed: async context => await context.Seed());

        await AssertUpdate(
            async,
            contextFactory.CreateDbContext,
            ss => ss.Foos,
            s => s.SetProperty(f => f.ComplexThing, new Context34677.ComplexThing { Prop1 = 3, Prop2 = 4 }),
            rowsAffectedCount: 1);
    }

    [Theory, MemberData(nameof(IsAsyncData))] // #34677
    public virtual async Task Update_complex_type_property_with_view_mapping(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<Context34677>(seed: async context => await context.Seed());

        await AssertUpdate(
            async,
            contextFactory.CreateDbContext,
            ss => ss.Foos,
            s => s.SetProperty(f => f.ComplexThing.Prop1, 6),
            rowsAffectedCount: 1);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Update_complex_type_with_nested_complex_types_to_parameter(bool async)
    {
        var factory = await InitializeNonSharedTest<PoolableDbContext>(
            onModelCreating: b =>
            {
                var entity = b.Entity<NestedComplexCustomer>();
                entity.Property(e => e.Id).ValueGeneratedNever();
                entity.ComplexProperty(
                    e => e.Billing, bb => bb.ComplexProperty(d => d.Address, ab => ab.ComplexProperty(a => a.Region)));
            },
            seed: context =>
            {
                context.AddRange(
                    new NestedComplexCustomer
                    {
                        Id = 1,
                        Billing = new NestedComplexDetails
                        {
                            Recipient = "First",
                            Address = new NestedComplexAddress { City = "Sydney", Region = new NestedComplexRegion { State = "NSW" } }
                        }
                    },
                    new NestedComplexCustomer
                    {
                        Id = 2,
                        Billing = new NestedComplexDetails
                        {
                            Recipient = "Second",
                            Address = new NestedComplexAddress { City = "Sydney", Region = new NestedComplexRegion { State = "NSW" } }
                        }
                    });
                return context.SaveChangesAsync();
            });
        await using var context = factory.CreateDbContext();
        var query = context.Set<NestedComplexCustomer>().Where(c => c.Id == 2);
        var details = new NestedComplexDetails
        {
            Recipient = "Updated",
            Address = new NestedComplexAddress { City = "Perth", Region = new NestedComplexRegion { State = "WA" } }
        };
        ClearLog();

        Assert.Equal(
            1, async
                ? await query.ExecuteUpdateAsync(s => s.SetProperty(c => c.Billing, details))
                : query.ExecuteUpdate(s => s.SetProperty(c => c.Billing, details)));

        var results = context.Set<NestedComplexCustomer>().AsNoTracking().OrderBy(c => c.Id);
        var customers = async ? await results.ToListAsync() : results.ToList();
        Assert.Collection(
            customers,
            c =>
            {
                Assert.Equal("First", c.Billing.Recipient);
                Assert.Equal("Sydney", c.Billing.Address.City);
                Assert.Equal("NSW", c.Billing.Address.Region.State);
            },
            c =>
            {
                Assert.Equal("Updated", c.Billing.Recipient);
                Assert.Equal("Perth", c.Billing.Address.City);
                Assert.Equal("WA", c.Billing.Address.Region.State);
            });
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Update_complex_type_preserves_distinct_paths_with_underscores(bool async)
    {
        var factory = await InitializeNonSharedTest<PoolableDbContext>(
            onModelCreating: b =>
            {
                var entity = b.Entity<RegionCustomer>();
                entity.Property(c => c.Id).ValueGeneratedNever();
                var billing = entity.ComplexProperty(c => c.Billing);
                billing.Property(d => d.Address_Region_State).HasColumnName("ReportedState");
                billing.ComplexProperty(d => d.Address).ComplexProperty(a => a.Region)
                    .Property(r => r.State).HasColumnName("ActualState");
            },
            seed: context =>
            {
                context.Add(new RegionCustomer
                {
                    Id = 1,
                    Billing = new RegionDetails
                    {
                        Address_Region_State = "NSW",
                        Address = new NestedComplexAddress { City = "Sydney", Region = new NestedComplexRegion { State = "NSW" } }
                    }
                });
                return context.SaveChangesAsync();
            });

        await using var context = factory.CreateDbContext();
        var customers = context.Set<RegionCustomer>();
        var details = new RegionDetails
        {
            Address_Region_State = "VIC",
            Address = new NestedComplexAddress { City = "Perth", Region = new NestedComplexRegion { State = "WA" } }
        };
        ClearLog();

        Assert.Equal(
            1, async
                ? await customers.ExecuteUpdateAsync(s => s.SetProperty(c => c.Billing, details))
                : customers.ExecuteUpdate(s => s.SetProperty(c => c.Billing, details)));

        var customer = async ? await customers.AsNoTracking().SingleAsync() : customers.AsNoTracking().Single();
        Assert.Equal("VIC", customer.Billing.Address_Region_State);
        Assert.Equal("WA", customer.Billing.Address.Region.State);
    }

    protected class RegionCustomer
    {
        public int Id { get; set; }
        public RegionDetails Billing { get; set; } = null!;
    }

    protected class RegionDetails
    {
        public string Address_Region_State { get; set; } = "";
        public NestedComplexAddress Address { get; set; } = null!;
    }

    protected class NestedComplexCustomer
    {
        public int Id { get; set; }
        public NestedComplexDetails Billing { get; set; } = null!;
    }

    protected class NestedComplexDetails
    {
        public string Recipient { get; set; } = "";
        public NestedComplexAddress Address { get; set; } = null!;
    }

    protected class NestedComplexAddress
    {
        public string City { get; set; } = "";
        public NestedComplexRegion Region { get; set; } = null!;
    }

    protected class NestedComplexRegion
    {
        public string State { get; set; } = "";
    }

    [Fact]
    public virtual async Task ExecuteUpdate_complex_property_of_json_owned_reference()
    {
        var contextFactory = await InitializeNonSharedTest<ContextOwnedComplexProperties>(
            onModelCreating: mb => mb.Entity<ContextOwnedComplexProperties.Owner>().OwnsOne(e => e.Owned, ob => ob.ToJson()),
            seed: c => c.SeedAsync());

        using var context = contextFactory.CreateDbContext();

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => context.Owners.ExecuteUpdateAsync(s => s.SetProperty(e => e.Owned.Address.City, "Melbourne")));

        Assert.Equal(
            RelationalStrings.ExecuteOperationOnOwnedJsonIsNotSupported("ExecuteUpdate", "Owned"),
            Assert.IsType<InvalidOperationException>(exception.InnerException).Message);
    }

    protected class Context34677(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Foo> Foos
            => Set<Foo>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Foo>(eb => eb
                .ToTable("Blogs")
                .ToView("BlogsView")
                .ComplexProperty(b => b.ComplexThing).IsRequired());

        public async Task Seed()
        {
            Add(
                new Foo
                {
                    Id = 1,
                    Data = "Data",
                    ComplexThing = new ComplexThing { Prop1 = 1, Prop2 = 2 }
                });
            await SaveChangesAsync();
        }

        public class Foo
        {
            [DatabaseGenerated(DatabaseGeneratedOption.None)]
            public int Id { get; set; }

            public string? Data { get; set; }
            public ComplexThing ComplexThing { get; set; } = null!;
        }

        public class ComplexThing
        {
            public int Prop1 { get; set; }
            public int Prop2 { get; set; }
        }
    }

    #region HelperMethods

    protected static async Task AssertTranslationFailedWithDetails(string details, Func<Task> query)
    {
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(query);
        Assert.StartsWith(CoreStrings.NonQueryTranslationFailed("")[..^1], exception.Message);
        var innerException = Assert.IsType<InvalidOperationException>(exception.InnerException);
        Assert.Equal(details, innerException.Message);
    }

    public override void UseTransaction(DatabaseFacade facade, IDbContextTransaction transaction)
        => facade.UseTransaction(transaction.GetDbTransaction());

    protected TestSqlLoggerFactory TestSqlLoggerFactory
        => (TestSqlLoggerFactory)ListLoggerFactory;

    #endregion
}
