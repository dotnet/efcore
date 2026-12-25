// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Query;

public abstract class PrimitiveCollectionsQueryRelationalTestBase<TFixture>(TFixture fixture)
    : PrimitiveCollectionsQueryTestBase<TFixture>(fixture)
    where TFixture : PrimitiveCollectionsQueryTestBase<TFixture>.PrimitiveCollectionsQueryFixtureBase, new()
{
    protected abstract DbContextOptionsBuilder SetParameterizedCollectionMode(
        DbContextOptionsBuilder optionsBuilder,
        ParameterTranslationMode parameterizedCollectionMode);

    [Fact] // #33258
    public virtual async Task Concat_of_column_collections_with_same_element_conversion_then_Contains()
    {
        var contextFactory = await InitializeNonSharedTest<TestContext>(
            onModelCreating: mb => mb.Entity<TestEntityWithConvertedInts>(b =>
            {
                b.Property(e => e.Id).ValueGeneratedNever();
                b.PrimitiveCollection(e => e.Ints).ElementType().HasConversion<string>();
            }),
            seed: context =>
            {
                context.AddRange(
                    new TestEntityWithConvertedInts { Id = 1, Ints = [1, 10] },
                    new TestEntityWithConvertedInts { Id = 2, Ints = [2, 20] });
                return context.SaveChangesAsync();
            });

        await using var context = contextFactory.CreateDbContext();

        var results = await context.Set<TestEntityWithConvertedInts>().Select(e => e.Ints)
            .Concat(context.Set<TestEntityWithConvertedInts>().Select(e => e.Ints))
            .Where(x => x.Contains(10))
            .ToListAsync();

        Assert.Equal(2, results.Count);
        Assert.All(results, r => Assert.Equal([1, 10], r));
    }

    [Fact] // #33258
    public virtual async Task Concat_of_column_collections_with_different_element_conversions_throws()
    {
        var contextFactory = await InitializeNonSharedTest<TestContext>(
            onModelCreating: mb =>
            {
                mb.Entity<TestEntity>().Property(e => e.Id).ValueGeneratedNever();
                mb.Entity<TestEntityWithConvertedInts>(b =>
                {
                    b.Property(e => e.Id).ValueGeneratedNever();
                    b.PrimitiveCollection(e => e.Ints).ElementType().HasConversion<string>();
                });
            },
            seed: context =>
            {
                context.AddRange(
                    new TestEntity { Id = 1, Ints = [1] },
                    new TestEntityWithConvertedInts { Id = 1, Ints = [1] });
                return context.SaveChangesAsync();
            });

        await using var context = contextFactory.CreateDbContext();

        // The two collections are stored differently ([1] and ["1"]), so the set operation result has no single element mapping.
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => context.Set<TestEntity>().Select(e => e.Ints!)
                .Concat(context.Set<TestEntityWithConvertedInts>().Select(e => e.Ints))
                .Where(x => x.Contains(1))
                .ToListAsync());

        Assert.Contains("aren't compatible", exception.Message);
    }

    [Fact] // #33258
    public virtual async Task Concat_of_column_collections_with_different_element_provider_types_throws()
    {
        var contextFactory = await InitializeNonSharedTest<TestContext>(
            onModelCreating: mb =>
            {
                mb.Entity<TestEntity>().Property(e => e.Id).ValueGeneratedNever();
                mb.Entity<TestEntityWithConvertedInts>(b =>
                {
                    b.Property(e => e.Id).ValueGeneratedNever();
                    b.PrimitiveCollection(e => e.Ints).ElementType().HasConversion<long>();
                });
            },
            seed: context =>
            {
                context.AddRange(
                    new TestEntity { Id = 1, Ints = [1] },
                    new TestEntityWithConvertedInts { Id = 1, Ints = [1] });
                return context.SaveChangesAsync();
            });

        await using var context = contextFactory.CreateDbContext();

        var query = context.Set<TestEntity>().Select(e => e.Ints!)
            .Concat(context.Set<TestEntityWithConvertedInts>().Select(e => e.Ints));

        // The collections can still be read, as long as they aren't queried
        Assert.Equal(2, (await query.ToListAsync()).Count);

        // The stored values have different types, even if the store type is the same (e.g. INTEGER on Sqlite)
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => query.Where(x => x.Contains(1)).ToListAsync());

        Assert.Contains("aren't compatible", exception.Message);
    }

    [Fact] // #33258
    public virtual async Task Concat_of_column_collections_with_element_converter_on_one_side_throws()
    {
        var contextFactory = await InitializeNonSharedTest<TestContext>(
            onModelCreating: mb =>
            {
                mb.Entity<TestEntity>().Property(e => e.Id).ValueGeneratedNever();
                mb.Entity<TestEntityWithConvertedInts>(b =>
                {
                    b.Property(e => e.Id).ValueGeneratedNever();
                    b.PrimitiveCollection(e => e.Ints).ElementType().HasConversion(CreateOffsetConverter());
                });
            },
            seed: context =>
            {
                context.AddRange(
                    new TestEntity { Id = 1, Ints = [1] },
                    new TestEntityWithConvertedInts { Id = 1, Ints = [1] });
                return context.SaveChangesAsync();
            });

        await using var context = contextFactory.CreateDbContext();

        // The stored types are the same, but the stored values aren't ([1] and [101])
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => context.Set<TestEntity>().Select(e => e.Ints!)
                .Concat(context.Set<TestEntityWithConvertedInts>().Select(e => e.Ints))
                .Where(x => x.Contains(1))
                .ToListAsync());

        Assert.Contains("aren't compatible", exception.Message);
    }

    [Theory, InlineData(true), InlineData(false)] // #33258
    public virtual async Task Concat_of_column_collections_with_element_converters_on_both_sides(bool sameInstance)
    {
        var converter = CreateOffsetConverter();
        var otherConverter = sameInstance ? converter : CreateOffsetConverter();

        var contextFactory = await InitializeNonSharedTest<TestContext>(
            onModelCreating: mb =>
            {
                mb.Entity<TestEntityWithConvertedInts>(b =>
                {
                    b.Property(e => e.Id).ValueGeneratedNever();
                    b.PrimitiveCollection(e => e.Ints).ElementType().HasConversion(converter);
                });
                mb.Entity<OtherTestEntityWithConvertedInts>(b =>
                {
                    b.Property(e => e.Id).ValueGeneratedNever();
                    b.PrimitiveCollection(e => e.Ints).ElementType().HasConversion(otherConverter);
                });
            },
            seed: context =>
            {
                context.AddRange(
                    new TestEntityWithConvertedInts { Id = 1, Ints = [1] },
                    new OtherTestEntityWithConvertedInts { Id = 1, Ints = [1] });
                return context.SaveChangesAsync();
            });

        await using var context = contextFactory.CreateDbContext();

        var query = context.Set<TestEntityWithConvertedInts>().Select(e => e.Ints)
            .Concat(context.Set<OtherTestEntityWithConvertedInts>().Select(e => e.Ints))
            .Where(x => x.Contains(1));

        if (sameInstance)
        {
            Assert.Equal(2, (await query.ToListAsync()).Count);
        }
        else
        {
            // Separate instances may convert differently, which EF can't check. Warnings are errors in tests.
            var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => query.ToListAsync());

            Assert.Contains(nameof(RelationalEventId.SetOperationOverUnverifiedElementConvertersWarning), exception.Message);
        }
    }

    [Fact] // #33258
    public virtual async Task Concat_of_column_collections_with_the_same_built_in_element_conversion_does_not_warn()
    {
        var contextFactory = await InitializeNonSharedTest<TestContext>(
            onModelCreating: mb =>
            {
                mb.Entity<TestEntityWithConvertedInts>(b =>
                {
                    b.Property(e => e.Id).ValueGeneratedNever();
                    b.PrimitiveCollection(e => e.Ints).ElementType().HasConversion<string>();
                });
                mb.Entity<OtherTestEntityWithConvertedInts>(b =>
                {
                    b.Property(e => e.Id).ValueGeneratedNever();
                    b.PrimitiveCollection(e => e.Ints).ElementType().HasConversion<string>();
                });
            },
            onConfiguring: b => b.ConfigureWarnings(
                w => w.Throw(RelationalEventId.SetOperationOverUnverifiedElementConvertersWarning)),
            seed: context =>
            {
                context.AddRange(
                    new TestEntityWithConvertedInts { Id = 1, Ints = [1] },
                    new OtherTestEntityWithConvertedInts { Id = 1, Ints = [2] });
                return context.SaveChangesAsync();
            });

        await using var context = contextFactory.CreateDbContext();

        var results = await context.Set<TestEntityWithConvertedInts>().Select(e => e.Ints)
            .Concat(context.Set<OtherTestEntityWithConvertedInts>().Select(e => e.Ints))
            .Where(x => x.Contains(1))
            .ToListAsync();

        Assert.Single(results);
    }

    private static ValueConverter<int, int> CreateOffsetConverter()
        => new(v => v + 100, v => v - 100);

    protected class OtherTestEntityWithConvertedInts
    {
        public int Id { get; set; }
        public int[] Ints { get; set; } = null!;
    }

    [Fact] // #33258
    public virtual async Task Concat_of_byte_array_columns_then_Contains()
    {
        var contextFactory = await InitializeNonSharedTest<TestContext>(
            onModelCreating: mb => mb.Entity<TestEntityWithBytes>().Property(e => e.Id).ValueGeneratedNever(),
            seed: context =>
            {
                context.AddRange(
                    new TestEntityWithBytes { Id = 1, Bytes = [1, 2] },
                    new TestEntityWithBytes { Id = 2, Bytes = [3, 4] });
                return context.SaveChangesAsync();
            });

        await using var context = contextFactory.CreateDbContext();

        // A byte[] is a single value, not a primitive collection, so it keeps being translated as such
        var results = await context.Set<TestEntityWithBytes>().Select(e => e.Bytes)
            .Concat(context.Set<TestEntityWithBytes>().Select(e => e.Bytes))
            .Where(x => x.Contains((byte)3))
            .ToListAsync();

        Assert.Equal(2, results.Count);
        Assert.All(results, r => Assert.Equal([3, 4], r));
    }

    protected class TestEntityWithBytes
    {
        public int Id { get; set; }
        public byte[] Bytes { get; set; } = null!;
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Project_collection_with_identity_select_split_query(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<PrimitiveCollectionsEntity>().AsSplitQuery().OrderBy(x => x.Id)
                .Select(x => new { x.Id, Strings = x.Strings.Select(s => s) }),
            assertOrder: true,
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.Id, a.Id);
                AssertCollection(e.Strings, a.Strings, ordered: true);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Project_collection_with_identity_select_split_query_with_converter(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<TestContext>(
            onModelCreating: mb => mb.Entity<TestEntity>().PrimitiveCollection(e => e.Ints).ElementType()
                .HasConversion<string>().HasMaxLength(10000),
            seed: context =>
            {
                context.AddRange(
                    new TestEntity { Id = 1, Ints = [1, 10, 1] },
                    new TestEntity { Id = 2, Ints = [] });
                return context.SaveChangesAsync();
            });

        await using var context = contextFactory.CreateDbContext();

        var query = context.Set<TestEntity>().AsSplitQuery().OrderBy(x => x.Id)
            .Select(x => new { x.Id, Ints = x.Ints!.Select(i => i) });
        var results = async ? await query.ToListAsync() : query.ToList();

        Assert.Collection(
            results,
            result =>
            {
                Assert.Equal(1, result.Id);
                Assert.Equal([1, 10, 1], result.Ints);
            },
            result =>
            {
                Assert.Equal(2, result.Id);
                Assert.Empty(result.Ints);
            });
    }

    [Fact]
    public override async Task Inline_collection_Count_with_zero_values()
    {
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(base.Inline_collection_Count_with_zero_values);

        Assert.Equal(RelationalStrings.EmptyCollectionNotSupportedAsInlineQueryRoot, exception.Message);
    }

    protected static IEnumerable<object[]> ParameterTranslationModeValues()
        => Enum.GetValues<ParameterTranslationMode>().Select<ParameterTranslationMode, object[]>(x => [x]);

    [Theory, MemberData(nameof(ParameterTranslationModeValues))]
    public virtual async Task Parameter_collection_Count_with_column_predicate_with_default_mode(ParameterTranslationMode mode)
    {
        var contextFactory = await InitializeNonSharedTest<TestContext>(
            onConfiguring: b => SetParameterizedCollectionMode(b, mode),
            seed: context =>
            {
                context.AddRange(
                    new TestEntity { Id = 1 },
                    new TestEntity { Id = 100 });
                return context.SaveChangesAsync();
            });

        await using var context = contextFactory.CreateDbContext();

        var ids = new[] { 2, 999 };
        var result = await context.Set<TestEntity>().Where(c => ids.Count(i => i > c.Id) == 1).Select(x => x.Id).ToListAsync();
        Assert.Equivalent(new[] { 100 }, result);
    }

    [Theory, MemberData(nameof(ParameterTranslationModeValues))]
    public virtual async Task Parameter_collection_Contains_with_default_mode(ParameterTranslationMode mode)
    {
        var contextFactory = await InitializeNonSharedTest<TestContext>(
            onConfiguring: b => SetParameterizedCollectionMode(b, mode),
            seed: context =>
            {
                context.AddRange(
                    new TestEntity { Id = 1 },
                    new TestEntity { Id = 2 },
                    new TestEntity { Id = 100 });
                return context.SaveChangesAsync();
            });

        await using var context = contextFactory.CreateDbContext();

        var ints = new[] { 2, 999 };
        var result = await context.Set<TestEntity>().Where(c => ints.Contains(c.Id)).Select(x => x.Id).ToListAsync();
        Assert.Equivalent(new[] { 2 }, result);
    }

    [Theory, MemberData(nameof(ParameterTranslationModeValues))]
    public virtual async Task Parameter_collection_Count_with_column_predicate_with_default_mode_EF_Constant(ParameterTranslationMode mode)
    {
        var contextFactory = await InitializeNonSharedTest<TestContext>(
            onConfiguring: b => SetParameterizedCollectionMode(b, mode),
            seed: context =>
            {
                context.AddRange(
                    new TestEntity { Id = 1 },
                    new TestEntity { Id = 100 });
                return context.SaveChangesAsync();
            });

        await using var context = contextFactory.CreateDbContext();

        var ids = new[] { 2, 999 };
        var result = await context.Set<TestEntity>().Where(c => EF.Constant(ids).Count(i => i > c.Id) == 1).Select(x => x.Id).ToListAsync();
        Assert.Equivalent(new[] { 100 }, result);
    }

    [Theory, MemberData(nameof(ParameterTranslationModeValues))]
    public virtual async Task Parameter_collection_Contains_with_default_mode_EF_Constant(ParameterTranslationMode mode)
    {
        var contextFactory = await InitializeNonSharedTest<TestContext>(
            onConfiguring: b => SetParameterizedCollectionMode(b, mode),
            seed: context =>
            {
                context.AddRange(
                    new TestEntity { Id = 1 },
                    new TestEntity { Id = 2 },
                    new TestEntity { Id = 100 });
                return context.SaveChangesAsync();
            });

        await using var context = contextFactory.CreateDbContext();

        var ints = new[] { 2, 999 };
        var result = await context.Set<TestEntity>().Where(c => EF.Constant(ints).Contains(c.Id)).Select(x => x.Id).ToListAsync();
        Assert.Equivalent(new[] { 2 }, result);
    }

    [Theory, MemberData(nameof(ParameterTranslationModeValues))]
    public virtual async Task Parameter_collection_Count_with_column_predicate_with_default_mode_EF_Parameter(ParameterTranslationMode mode)
    {
        var contextFactory = await InitializeNonSharedTest<TestContext>(
            onConfiguring: b => SetParameterizedCollectionMode(b, mode),
            seed: context =>
            {
                context.AddRange(
                    new TestEntity { Id = 1 },
                    new TestEntity { Id = 100 });
                return context.SaveChangesAsync();
            });

        await using var context = contextFactory.CreateDbContext();

        var ids = new[] { 2, 999 };
        var result = await context.Set<TestEntity>().Where(c => EF.Parameter(ids).Count(i => i > c.Id) == 1).Select(x => x.Id)
            .ToListAsync();
        Assert.Equivalent(new[] { 100 }, result);
    }

    [Theory, MemberData(nameof(ParameterTranslationModeValues))]
    public virtual async Task Parameter_collection_Contains_with_default_mode_EF_Parameter(ParameterTranslationMode mode)
    {
        var contextFactory = await InitializeNonSharedTest<TestContext>(
            onConfiguring: b => SetParameterizedCollectionMode(b, mode),
            seed: context =>
            {
                context.AddRange(
                    new TestEntity { Id = 1 },
                    new TestEntity { Id = 2 },
                    new TestEntity { Id = 100 });
                return context.SaveChangesAsync();
            });

        await using var context = contextFactory.CreateDbContext();

        var ints = new[] { 2, 999 };
        var result = await context.Set<TestEntity>().Where(c => EF.Parameter(ints).Contains(c.Id)).Select(x => x.Id).ToListAsync();
        Assert.Equivalent(new[] { 2 }, result);
    }

    [Theory, MemberData(nameof(ParameterTranslationModeValues))]
    public virtual async Task Parameter_collection_Count_with_column_predicate_with_default_mode_EF_MultipleParameters(
        ParameterTranslationMode mode)
    {
        var contextFactory = await InitializeNonSharedTest<TestContext>(
            onConfiguring: b => SetParameterizedCollectionMode(b, mode),
            seed: context =>
            {
                context.AddRange(
                    new TestEntity { Id = 1 },
                    new TestEntity { Id = 100 });
                return context.SaveChangesAsync();
            });

        await using var context = contextFactory.CreateDbContext();

        var ids = new[] { 2, 999 };
        var result = await context.Set<TestEntity>().Where(c => EF.MultipleParameters(ids).Count(i => i > c.Id) == 1).Select(x => x.Id)
            .ToListAsync();
        Assert.Equivalent(new[] { 100 }, result);
    }

    [Theory, MemberData(nameof(ParameterTranslationModeValues))]
    public virtual async Task Parameter_collection_Contains_with_default_mode_EF_MultipleParameters(ParameterTranslationMode mode)
    {
        var contextFactory = await InitializeNonSharedTest<TestContext>(
            onConfiguring: b => SetParameterizedCollectionMode(b, mode),
            seed: context =>
            {
                context.AddRange(
                    new TestEntity { Id = 1 },
                    new TestEntity { Id = 2 },
                    new TestEntity { Id = 100 });
                return context.SaveChangesAsync();
            });

        await using var context = contextFactory.CreateDbContext();

        var ints = new[] { 2, 999 };
        var result = await context.Set<TestEntity>().Where(c => EF.MultipleParameters(ints).Contains(c.Id)).Select(x => x.Id).ToListAsync();
        Assert.Equivalent(new[] { 2 }, result);
    }

    [Fact]
    public virtual async Task Parameter_collection_Contains_parameter_bucketization()
    {
        var contextFactory = await InitializeNonSharedTest<TestContext>(
            onConfiguring: b => SetParameterizedCollectionMode(b, ParameterTranslationMode.MultipleParameters),
            seed: context =>
            {
                context.AddRange(
                    new TestEntity { Id = 1 },
                    new TestEntity { Id = 2 },
                    new TestEntity { Id = 100 });
                return context.SaveChangesAsync();
            });

        await using var context = contextFactory.CreateDbContext();

        var ints = new[] { 2, 999, 2, 2, 2, 2, 2, 2, 2, 2, 2, 2 };
        var result = await context.Set<TestEntity>().Where(c => ints.Contains(c.Id)).Select(c => c.Id).ToListAsync();
        Assert.Equivalent(new[] { 2 }, result);
    }

    [Fact]
    public virtual async Task Column_collection_inside_json_owned_entity()
    {
        var contextFactory = await InitializeNonSharedTest<TestContext>(
            onModelCreating: mb => mb.Entity<TestOwner>().OwnsOne(t => t.Owned, b => b.ToJson()),
            seed: context =>
            {
                context.AddRange(
                    new TestOwner { Owned = new TestOwned { Strings = ["foo", "bar"] } },
                    new TestOwner { Owned = new TestOwned { Strings = ["baz"] } });
                return context.SaveChangesAsync();
            });

        await using var context = contextFactory.CreateDbContext();

        var result = await context.Set<TestOwner>().SingleAsync(o => o.Owned.Strings.Count() == 2);
        Assert.Equivalent(new[] { "foo", "bar" }, result.Owned.Strings);

        result = await context.Set<TestOwner>().SingleAsync(o => o.Owned.Strings[1] == "bar");
        Assert.Equivalent(new[] { "foo", "bar" }, result.Owned.Strings);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Column_collections_Contains_with_non_json_scalar_types(bool async)
    {
        var id = new Guid("12345678-1234-1234-1234-123456789abc");
        var date = new DateTime(2026, 1, 2, 12, 30, 0);
        var dateOffset = new DateTimeOffset(date, TimeSpan.Zero);
        var time = new TimeOnly(12, 30);

        var contextFactory = await InitializeNonSharedTest<TestContext>(
            onModelCreating: mb =>
            {
                mb.Entity<ContainsOwner>().OwnsOne(e => e.Owned, b => b.ToJson());
                mb.Entity<ContainsOwner>().Property(e => e.Id).ValueGeneratedNever();
                mb.Entity<ContainsOwner>().PrimitiveCollection(e => e.ConvertedInts).ElementType().HasConversion<string>();
            },
            seed: context =>
            {
                context.AddRange(
                    new ContainsOwner
                    {
                        Id = 1, Guids = [id], GuidValue = id, Dates = [date],
                        DateOffsets = [dateOffset], DateOffset = dateOffset, Times = [time], Time = time,
                        Ints = [42], ConvertedInts = [42],
                        Owned = new ContainsOwned { Guids = [id], Dates = [date] }
                    },
                    new ContainsOwner
                    {
                        Id = 2, Guids = [], GuidValue = Guid.Empty, Dates = [],
                        DateOffsets = [], DateOffset = DateTimeOffset.MinValue, Times = [], Time = TimeOnly.MinValue,
                        Ints = [], ConvertedInts = [],
                        Owned = new ContainsOwned { Guids = [], Dates = [] }
                    },
                    new ContainsOwner
                    {
                        Id = 3, Guids = [Guid.Empty], GuidValue = id, Dates = [date.AddDays(1)],
                        DateOffsets = [dateOffset.AddDays(1)], DateOffset = dateOffset,
                        Times = [time.AddHours(1)], Time = time, Ints = [41], ConvertedInts = [41],
                        Owned = new ContainsOwned { Guids = [Guid.Empty], Dates = [date.AddDays(1)] }
                    });
                return context.SaveChangesAsync();
            });

        await using var context = contextFactory.CreateDbContext();

        await AssertIds(context.Set<ContainsOwner>().Where(e => e.Guids.Contains(id)));
        await AssertIds(context.Set<ContainsOwner>().Where(e => e.Guids.Contains(e.GuidValue)));
        await AssertIds(context.Set<ContainsOwner>().Where(e => e.Dates.Contains(date)));
        await AssertIds(context.Set<ContainsOwner>().Where(e => e.DateOffsets.Contains(e.DateOffset)));
        await AssertIds(context.Set<ContainsOwner>().Where(e => e.Times.Contains(e.Time)));
        await AssertIds(context.Set<ContainsOwner>().Where(e => e.Owned.Guids.Contains(id)));
        await AssertIds(context.Set<ContainsOwner>().Where(e => e.Owned.Dates.Any(d => d == date)));
        await AssertIds(context.Set<ContainsOwner>().Where(e => e.Ints.Contains(42)));
        await AssertIds(context.Set<ContainsOwner>().Where(e => e.ConvertedInts.Contains(42)));

        async Task AssertIds(IQueryable<ContainsOwner> query)
            => Assert.Equal([1], async ? await query.Select(e => e.Id).ToListAsync() : query.Select(e => e.Id).ToList());
    }

    public override Task Column_collection_Concat_parameter_collection_equality_inline_collection()
        => AssertTranslationFailed(base.Column_collection_Concat_parameter_collection_equality_inline_collection);

    public override Task Column_collection_equality_inline_collection_with_parameters()
        => AssertTranslationFailed(base.Column_collection_equality_inline_collection_with_parameters);

    // TODO: Requires converting the results of a subquery (relational rowset) to a primitive collection for comparison,
    // not yet supported (#33792)
    public override async Task Column_collection_Where_equality_inline_collection()
        => await AssertTranslationFailed(base.Column_collection_Where_equality_inline_collection);

    [Fact]
    public override void Parameter_collection_in_subquery_and_Convert_as_compiled_query()
    {
        // The array indexing is translated as a subquery over e.g. OPENJSON with LIMIT/OFFSET.
        // Since there's a CAST over that, the type mapping inference from the other side (p.String) doesn't propagate inside to the
        // subquery. In this case, the CAST operand gets the default CLR type mapping, but that's object in this case.
        // We should apply the default type mapping to the parameter, but need to figure out the exact rules when to do this.
        var exception =
            Assert.Throws<InvalidOperationException>(base.Parameter_collection_in_subquery_and_Convert_as_compiled_query);

        Assert.Contains("in the SQL tree does not have a type mapping assigned", exception.Message);
    }

    public override async Task Parameter_collection_in_subquery_Union_another_parameter_collection_as_compiled_query()
    {
        var message = (await Assert.ThrowsAsync<InvalidOperationException>(
            base.Parameter_collection_in_subquery_Union_another_parameter_collection_as_compiled_query)).Message;

        Assert.Equal(RelationalStrings.SetOperationsRequireAtLeastOneSideWithValidTypeMapping("Union"), message);
    }

    public override async Task Project_inline_collection_with_Concat()
    {
        var message = (await Assert.ThrowsAsync<InvalidOperationException>(base.Project_inline_collection_with_Concat)).Message;

        Assert.Equal(RelationalStrings.InsufficientInformationToIdentifyElementOfCollectionJoin, message);
    }

    // #38008
    [Theory, MemberData(nameof(ParameterTranslationModeValues))]
    public virtual async Task Parameter_collection_of_enum_Cast_from_different_enum_type(ParameterTranslationMode mode)
    {
        var contextFactory = await InitializeNonSharedTest<Context38008>(
            onConfiguring: b => SetParameterizedCollectionMode(b, mode),
            seed: context =>
            {
                context.AddRange(
                    new Context38008.TestEntity38008 { Id = 1, Status = Context38008.EntityEnum.Clean },
                    new Context38008.TestEntity38008 { Id = 2, Status = Context38008.EntityEnum.Malware });
                return context.SaveChangesAsync();
            });

        await using var context = contextFactory.CreateDbContext();

        // Cast<EntityEnum>() returns a lazy IEnumerable whose boxed values retain the ViewModelEnum runtime type.
        var filter = new[] { Context38008.ViewModelEnum.Malware }.Cast<Context38008.EntityEnum>();
        var result = await context.Set<Context38008.TestEntity38008>()
            .Where(a => filter.Any(f => f == a.Status))
            .Select(a => a.Id)
            .ToListAsync();

        Assert.Equivalent(new[] { 2 }, result);
    }

    protected class Context38008(DbContextOptions options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<TestEntity38008>().Property(e => e.Id).ValueGeneratedNever();

        public class TestEntity38008
        {
            public int Id { get; set; }
            public EntityEnum Status { get; set; }
        }

        [Flags]
        public enum EntityEnum
        {
            Clean = 1,
            Malware = 2
        }

        [Flags]
        public enum ViewModelEnum
        {
            Clean = 1,
            Malware = 2
        }
    }

    protected class TestOwner
    {
        public int Id { get; set; }
        public TestOwned Owned { get; set; } = null!;
    }

    [Owned]
    protected class TestOwned
    {
        public string[] Strings { get; set; } = null!;
    }

    protected class ContainsOwner
    {
        public int Id { get; set; }
        public Guid[] Guids { get; set; } = null!;
        public Guid GuidValue { get; set; }
        public DateTime[] Dates { get; set; } = null!;
        public DateTimeOffset[] DateOffsets { get; set; } = null!;
        public DateTimeOffset DateOffset { get; set; }
        public TimeOnly[] Times { get; set; } = null!;
        public TimeOnly Time { get; set; }
        public int[] Ints { get; set; } = null!;
        public int[] ConvertedInts { get; set; } = null!;
        public ContainsOwned Owned { get; set; } = null!;
    }

    protected class ContainsOwned
    {
        public Guid[] Guids { get; set; } = null!;
        public DateTime[] Dates { get; set; } = null!;
    }
}
