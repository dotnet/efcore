// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.Collections.Frozen;
using System.Collections.Immutable;

namespace Microsoft.EntityFrameworkCore.Query;

public abstract class PrimitiveCollectionsQueryTestBase<TFixture>(TFixture fixture) : QueryTestBase<TFixture>(fixture)
    where TFixture : PrimitiveCollectionsQueryTestBase<TFixture>.PrimitiveCollectionsQueryFixtureBase, new()
{
    // List<T> is a regular class
    protected static readonly List<int> StaticReadonlyList = [10, 999];

    // FrozenSet<T> is an abstract class
    protected static readonly FrozenSet<int> StaticReadonlyFrozenSet = [10, 999];

    // ImmutableArray<T> is a struct
    protected static readonly ImmutableArray<int> StaticReadonlyImmutableArray = [10, 999];

    public virtual int? NumberOfValuesForHugeParameterCollectionTests { get; } = null;

    [Fact]
    public virtual Task Inline_collection_of_ints_Contains()
        => AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => new[] { 10, 999 }.Contains(c.Int)));

    [Fact]
    public virtual Task Inline_collection_of_nullable_ints_Contains()
        => AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => new int?[] { 10, 999 }.Contains(c.NullableInt)));

    [Fact]
    public virtual Task Inline_collection_of_nullable_ints_Contains_null()
        => AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => new int?[] { null, 999 }.Contains(c.NullableInt)));

    [Fact]
    public virtual Task Inline_collection_Count_with_zero_values()
        => AssertQuery(
            // ReSharper disable once UseArrayEmptyMethod
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => new int[0].Count(i => i > c.Id) == 1),
            assertEmpty: true);

    [Fact]
    public virtual Task Inline_collection_Count_with_one_value()
        => AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => new[] { 2 }.Count(i => i > c.Id) == 1));

    [Fact]
    public virtual Task Inline_collection_Count_with_two_values()
        => AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => new[] { 2, 999 }.Count(i => i > c.Id) == 1));

    [Fact]
    public virtual Task Inline_collection_Count_with_three_values()
        => AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => new[] { 2, 999, 1000 }.Count(i => i > c.Id) == 2));

    [Fact]
    public virtual Task Inline_collection_Contains_with_zero_values()
        => AssertQuery(
            // ReSharper disable once UseArrayEmptyMethod
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => new int[0].Contains(c.Id)),
            assertEmpty: true);

    [Fact]
    public virtual Task Inline_collection_Contains_with_one_value()
        => AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => new[] { 2 }.Contains(c.Id)));

    [Fact]
    public virtual Task Inline_collection_Contains_with_two_values()
        => AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => new[] { 2, 999 }.Contains(c.Id)));

    [Fact]
    public virtual Task Inline_collection_Contains_with_three_values()
        => AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => new[] { 2, 999, 1000 }.Contains(c.Id)));

    [Fact]
    public virtual Task Inline_collection_Contains_with_all_parameters()
    {
        var (i, j) = (2, 999);

        return AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => new[] { i, j }.Contains(c.Id)));
    }

    [Fact]
    public virtual Task Inline_collection_Contains_with_constant_and_parameter()
    {
        var j = 999;

        return AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => new[] { 2, j }.Contains(c.Id)));
    }

    [Fact]
    public virtual async Task Inline_collection_Contains_with_mixed_value_types()
    {
        // Note: see many nullability-related variations on this in NullSemanticsQueryTestBase

        var i = 11;

        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => new[] { 999, i, c.Id, c.Id + c.Int }.Contains(c.Int)));
    }

    [Fact]
    public virtual async Task Inline_collection_List_Contains_with_mixed_value_types()
    {
        var i = 11;

        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => new List<int>
        {
            999,
            i,
            c.Id,
            c.Id + c.Int
        }.Contains(c.Int)));
    }

    [Fact]
    public virtual Task Inline_collection_Contains_as_Any_with_predicate()
        => AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => new[] { 2, 999 }.Any(i => i == c.Id)));

    [Fact]
    public virtual Task Inline_collection_negated_Contains_as_All()
        => AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => new[] { 2, 999 }.All(i => i != c.Id)));

    [Fact]
    public virtual async Task Inline_collection_Min_with_two_values()
        => await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => new[] { 30, c.Int }.Min() == 30));

    [Fact]
    public virtual async Task Inline_collection_List_Min_with_two_values()
        => await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => new List<int> { 30, c.Int }.Min() == 30));

    [Fact]
    public virtual async Task Inline_collection_Max_with_two_values()
        => await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => new[] { 30, c.Int }.Max() == 30));

    [Fact]
    public virtual async Task Inline_collection_List_Max_with_two_values()
        => await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => new List<int> { 30, c.Int }.Max() == 30));

    [Fact]
    public virtual async Task Inline_collection_Min_with_three_values()
    {
        var i = 25;

        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => new[] { 30, c.Int, i }.Min() == 25));
    }

    [Fact]
    public virtual async Task Inline_collection_List_Min_with_three_values()
    {
        var i = 25;

        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => new List<int>
            {
                30,
                c.Int,
                i
            }.Min()
            == 25));
    }

    [Fact]
    public virtual async Task Inline_collection_Max_with_three_values()
    {
        var i = 35;

        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => new[] { 30, c.Int, i }.Max() == 35));
    }

    [Fact]
    public virtual async Task Inline_collection_List_Max_with_three_values()
    {
        var i = 35;

        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => new List<int>
            {
                30,
                c.Int,
                i
            }.Max()
            == 35));
    }

    [Fact]
    public virtual async Task Inline_collection_of_nullable_value_type_Min()
    {
        int? i = 25;

        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => new[] { 30, c.Int, i }.Min() == 25));
    }

    [Fact]
    public virtual async Task Inline_collection_of_nullable_value_type_Max()
    {
        int? i = 35;

        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => new[] { 30, c.Int, i }.Max() == 35));
    }

    [Fact]
    public virtual async Task Inline_collection_of_nullable_value_type_with_null_Min()
    {
        int? i = null;

        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => new[] { 30, c.NullableInt, i }.Min() == 30));
    }

    [Fact]
    public virtual async Task Inline_collection_of_nullable_value_type_with_null_Max()
    {
        int? i = null;

        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => new[] { 30, c.NullableInt, i }.Max() == 30));
    }

    [Fact]
    public virtual Task Inline_collection_with_single_parameter_element_Contains()
    {
        var i = 2;

        return AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => new[] { i }.Contains(c.Id)),
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => new[] { i }.Contains(c.Id)));
    }

    [Fact]
    public virtual Task Inline_collection_with_single_parameter_element_Count()
    {
        var i = 2;

        return AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => new[] { i }.Count(i => i > c.Id) == 1),
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => new[] { i }.Count(i => i > c.Id) == 1));
    }

    [Fact]
    public virtual Task Inline_collection_Contains_with_EF_Parameter()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => EF.Parameter(new[] { 2, 999, 1000 }).Contains(c.Id)),
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => new[] { 2, 999, 1000 }.Contains(c.Id)));

    [Fact]
    public virtual Task Inline_collection_Contains_with_IEnumerable_EF_Parameter()
    {
        List<string?> data = ["10", "a", "aa",];

        return AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => EF.Parameter(data.Select(x => x)).Contains(c.NullableString)),
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => data.Select(x => x).Contains(c.NullableString)));
    }

    [Fact]
    public virtual Task Inline_collection_Count_with_column_predicate_with_EF_Parameter()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => EF.Parameter(new[] { 2, 999, 1000 }).Count(i => i > c.Id) == 2),
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => new[] { 2, 999, 1000 }.Count(i => i > c.Id) == 2));

    [Fact]
    public virtual async Task Inline_collection_in_query_filter()
    {
        var contextFactory = await InitializeNonSharedTest<TestContext>(
            onModelCreating: mb => mb.Entity<TestEntity>().HasQueryFilter(t => new[] { 1, 2, 3 }.Count(i => i > t.Id) == 1),
            seed: context =>
            {
                context.AddRange(
                    new TestEntity { Id = 1 },
                    new TestEntity { Id = 2 });
                return context.SaveChangesAsync();
            });

        await using var context = contextFactory.CreateDbContext();

        var result = await context.Set<TestEntity>().SingleAsync();
        Assert.Equal(2, result.Id);
    }

    [Fact] // #38285
    public virtual Task Inline_collection_SelectMany_with_unreferenced_collection_value()
        => AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().SelectMany(e => new[] { "a", "b" }.Select(k => e)));

    [Fact]
    public virtual Task Parameter_collection_Count()
    {
        var ids = new[] { 2, 999 };

        return AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => ids.Count(i => i > c.Id) == 1));
    }

    [Fact]
    public virtual async Task Parameter_collection_of_ints_Contains_int()
    {
        var ints = new[] { 10, 999 };

        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => ints.Contains(c.Int)));
        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => !ints.Contains(c.Int)));
    }

    [Fact]
    public virtual async Task Parameter_collection_HashSet_of_ints_Contains_int()
    {
        var ints = new HashSet<int> { 10, 999 };

        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => ints.Contains(c.Int)));
        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => !ints.Contains(c.Int)));
    }

    [Fact]
    public virtual async Task Parameter_collection_FrozenSet_of_ints_Contains_int()
    {
        var ints = FrozenSet.Create(10, 999);

        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => ints.Contains(c.Int)));
        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => !ints.Contains(c.Int)));
    }

    [Fact]
    public virtual async Task Parameter_collection_ImmutableArray_of_ints_Contains_int()
    {
        var ints = ImmutableArray.Create(10, 999);

        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => ints.Contains(c.Int)));
        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => !ints.Contains(c.Int)));
    }

    [Fact]
    public virtual async Task Parameter_collection_IReadOnlySet_of_ints_Contains_int()
    {
        // IReadOnlySet<T> has Contains defined directly on itself
        IReadOnlySet<int> ints = new HashSet<int> { 10, 999 };

        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => ints.Contains(c.Int)));
        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => !ints.Contains(c.Int)));
    }

    [Fact]
    public virtual async Task Parameter_collection_ReadOnlyCollectionWithContains_of_ints_Contains_int()
    {
        var ints = new ReadOnlyCollectionWithContains<int>(10, 999);

        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => ints.Contains(c.Int)));
        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => !ints.Contains(c.Int)));
    }

    [Fact]
    public virtual async Task Parameter_collection_KeyedCollectionWithContains_of_ints_Contains_int()
    {
        var ints = new KeyedCollectionWithContains<string, int>(10, 999);

        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => ints.Contains(c.Int)));
        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => !ints.Contains(c.Int)));
    }

    [Fact]
    public virtual async Task Parameter_collection_of_ints_Contains_nullable_int()
    {
        var ints = new[] { 10, 999 };

        await AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => ints.Contains(c.NullableInt!.Value)),
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => c.NullableInt != null && ints.Contains(c.NullableInt!.Value)));
        await AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => !ints.Contains(c.NullableInt!.Value)),
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => c.NullableInt == null || !ints.Contains(c.NullableInt!.Value)));
    }

    [Fact]
    public virtual async Task Parameter_collection_of_nullable_ints_Contains_int()
    {
        var nullableInts = new int?[] { 10, 999 };

        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => nullableInts.Contains(c.Int)));
        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => !nullableInts.Contains(c.Int)));
    }

    [Fact]
    public virtual async Task Parameter_collection_of_nullable_ints_Contains_nullable_int()
    {
        var nullableInts = new int?[] { null, 999 };

        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => nullableInts.Contains(c.NullableInt)));
        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => !nullableInts.Contains(c.NullableInt)));
    }

    [Fact] // #37605
    public virtual async Task Parameter_collection_of_nullable_ints_Contains_nullable_int_with_EF_Parameter()
    {
        var nullableInts = new int?[] { null, 999 };

        await AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => EF.Parameter(nullableInts).Contains(c.NullableInt)),
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => nullableInts.Contains(c.NullableInt)));
    }

    [Fact]
    public virtual async Task Parameter_collection_of_structs_Contains_struct()
    {
        var values = new List<WrappedId> { new(22), new(33) };

        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => values.Contains(c.WrappedId)));

        values = [new(11), new(44)];

        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => !values.Contains(c.WrappedId)));
    }

    [Fact]
    public virtual async Task Parameter_collection_of_structs_Contains_nullable_struct()
    {
        var values = new List<WrappedId> { new(22), new(33) };

        await AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => values.Contains(c.NullableWrappedId!.Value)),
            ss => ss.Set<PrimitiveCollectionsEntity>()
                .Where(c => c.NullableWrappedId != null && values.Contains(c.NullableWrappedId.Value)));

        values = [new(11), new(44)];

        await AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => !values.Contains(c.NullableWrappedId!.Value)),
            ss => ss.Set<PrimitiveCollectionsEntity>()
                .Where(c => c.NullableWrappedId == null || !values.Contains(c.NullableWrappedId!.Value)));
    }

    [Fact] // Issue #35117
    public virtual async Task Parameter_collection_of_structs_Contains_nullable_struct_with_nullable_comparer()
    {
        var values = new List<WrappedId> { new(22), new(33) };

        await AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => values.Contains(c.NullableWrappedIdWithNullableComparer!.Value)),
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c
                => c.NullableWrappedIdWithNullableComparer != null && values.Contains(c.NullableWrappedIdWithNullableComparer.Value)));

        values = [new(11), new(44)];

        await AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => !values.Contains(c.NullableWrappedId!.Value)),
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c
                => c.NullableWrappedIdWithNullableComparer == null || !values.Contains(c.NullableWrappedIdWithNullableComparer!.Value)));
    }

    [Fact]
    public virtual async Task Parameter_collection_of_nullable_structs_Contains_struct()
    {
        var values = new List<WrappedId?> { null, new WrappedId(22) };

        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => values.Contains(c.WrappedId)));

        values = [new WrappedId(11), new WrappedId(44)];

        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => !values.Contains(c.WrappedId)));
    }

    [Fact]
    public virtual async Task Parameter_collection_of_nullable_structs_Contains_nullable_struct()
    {
        var values = new List<WrappedId?> { null, new WrappedId(22) };

        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => values.Contains(c.NullableWrappedId)));

        values = [new WrappedId(11), new WrappedId(44)];

        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => !values.Contains(c.NullableWrappedId)));
    }

    [Fact]
    public virtual async Task Parameter_collection_of_nullable_structs_Contains_nullable_struct_with_nullable_comparer()
    {
        var values = new List<WrappedId?> { null, new WrappedId(22) };

        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => values.Contains(c.NullableWrappedIdWithNullableComparer)));

        values = [new WrappedId(11), new WrappedId(44)];

        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => !values.Contains(c.NullableWrappedIdWithNullableComparer)));
    }

    [Fact]
    public virtual async Task Parameter_collection_of_strings_Contains_string()
    {
        var strings = new[] { "10", "999" };

        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => strings.Contains(c.String)));
        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => !strings.Contains(c.String)));
    }

    [Fact]
    public virtual async Task Parameter_collection_of_strings_Contains_nullable_string()
    {
        string?[] strings = ["10", "999"];

        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => strings.Contains(c.NullableString)));
        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => !strings.Contains(c.NullableString)));
    }

    [Fact]
    public virtual async Task Parameter_collection_of_nullable_strings_Contains_string()
    {
        var strings = new[] { "10", null };

        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => strings.Contains(c.String)));
        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => !strings.Contains(c.String)));
    }

    [Fact]
    public virtual async Task Parameter_collection_of_nullable_strings_Contains_nullable_string()
    {
        var strings = new[] { "999", null };

        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => strings.Contains(c.NullableString)));
        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => !strings.Contains(c.NullableString)));
    }

    // See more nullability-related tests in NullSemanticsQueryTestBase

    [Fact]
    public virtual Task Parameter_collection_of_DateTimes_Contains()
    {
        var dateTimes = new[]
        {
            new DateTime(2020, 1, 10, 12, 30, 0, DateTimeKind.Utc), new DateTime(9999, 1, 1, 0, 0, 0, DateTimeKind.Utc)
        };

        return AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => dateTimes.Contains(c.DateTime)));
    }

    [Fact]
    public virtual Task Parameter_collection_of_bools_Contains()
    {
        var bools = new[] { true };

        return AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => bools.Contains(c.Bool)));
    }

    [Fact]
    public virtual Task Parameter_collection_of_enums_Contains()
    {
        var enums = new[] { MyEnum.Value1, MyEnum.Value4 };

        return AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => enums.Contains(c.Enum)));
    }

    [Fact]
    public virtual async Task Parameter_collection_null_Contains()
    {
        int[]? ints = null;

        await AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => ints!.Contains(c.Int)),
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => false),
            assertEmpty: true);
    }

    [Fact]
    public virtual async Task Parameter_collection_empty_Contains()
    {
        int[] ints = [];

        await AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => ints.Contains(c.Int)),
            assertEmpty: true);
    }

    [Fact] // #37216
    public virtual async Task Parameter_collection_empty_Join()
    {
        int[] ints = [];

        await AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Join(ints, e => e.Id, i => i, (e, i) => e),
            assertEmpty: true);
    }

    [Fact]
    public virtual Task Parameter_collection_Contains_with_EF_Constant()
    {
        var ids = new[] { 2, 999, 1000 };

        return AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => EF.Constant(ids).Contains(c.Id)),
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => ids.Contains(c.Id)));
    }

    [Fact]
    public virtual Task Parameter_collection_Where_with_EF_Constant_Where_Any()
    {
        var ids = new[] { 2, 999, 1000 };

        return AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => EF.Constant(ids).Where(x => x > 0).Any()),
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => ids.Where(x => x > 0).Any()));
    }

    [Fact]
    public virtual Task Parameter_collection_Count_with_column_predicate_with_EF_Constant()
    {
        var ids = new[] { 2, 999, 1000 };

        return AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => EF.Constant(ids).Count(i => i > c.Id) == 2),
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => ids.Count(i => i > c.Id) == 2));
    }

    [Fact]
    public virtual Task Parameter_collection_Count_with_huge_number_of_values()
    {
        if (NumberOfValuesForHugeParameterCollectionTests is null)
        {
            return Task.CompletedTask;
        }

        var extra = Enumerable.Range(1000, (int)NumberOfValuesForHugeParameterCollectionTests);
        var ids = new[] { 2, 999 }.Concat(extra).ToArray();

        return AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => ids.Count(i => i > c.Id) > 0));
    }

    [Fact]
    public virtual Task Parameter_collection_Count_with_huge_number_of_values_over_5_operations()
    {
        if (NumberOfValuesForHugeParameterCollectionTests is null)
        {
            return Task.CompletedTask;
        }

        var extra1 = Enumerable.Range(1000, (int)NumberOfValuesForHugeParameterCollectionTests / 5);
        var extra2 = Enumerable.Range(1000, (int)NumberOfValuesForHugeParameterCollectionTests / 5);
        var extra3 = Enumerable.Range(1000, (int)NumberOfValuesForHugeParameterCollectionTests / 5);
        var extra4 = Enumerable.Range(1000, (int)NumberOfValuesForHugeParameterCollectionTests / 5);
        var extra5 = Enumerable.Range(1000, (int)NumberOfValuesForHugeParameterCollectionTests / 5);
        var ids = new[] { 2, 999 };

        return AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>()
            .Where(c => ids.Count(i => i > c.Id) > 0)
            .Where(c => extra1.Count(i => i > c.Id) > 0)
            .Where(c => extra2.Count(i => i > c.Id) > 0)
            .Where(c => extra3.Count(i => i > c.Id) > 0)
            .Where(c => extra4.Count(i => i > c.Id) > 0)
            .Where(c => extra5.Count(i => i > c.Id) > 0));
    }

    [Fact]
    public virtual Task Parameter_collection_Count_with_huge_number_of_values_over_5_operations_same_parameter()
    {
        if (NumberOfValuesForHugeParameterCollectionTests is null)
        {
            return Task.CompletedTask;
        }

        var extra = Enumerable.Range(1000, (int)NumberOfValuesForHugeParameterCollectionTests / 5);
        var ids = new[] { 2, 999 };

        return AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>()
            .Where(c => ids.Count(i => i > c.Id) > 0)
            .Where(c => extra.Count(i => i > c.Id) > 0)
            .Where(c => extra.Count(i => i > c.Id) > 0)
            .Where(c => extra.Count(i => i > c.Id) > 0)
            .Where(c => extra.Count(i => i > c.Id) > 0)
            .Where(c => extra.Count(i => i > c.Id) > 0));
    }

    [Fact]
    public virtual Task Parameter_collection_Count_with_huge_number_of_values_over_2_operations_same_parameter_different_property()
    {
        if (NumberOfValuesForHugeParameterCollectionTests is null)
        {
            return Task.CompletedTask;
        }

        var extra = Enumerable.Range(1000, (int)NumberOfValuesForHugeParameterCollectionTests / 3);
        var ids = new[] { 2, 999 };

        return AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>()
            .Where(c => ids.Count(i => i > c.Id) > 0)
            .Where(c => extra.Count(i => i > c.Id) > 0)
            .Where(c => extra.Count(i => i > c.Int) > 0));
    }

    [Fact]
    public virtual Task Parameter_collection_Count_with_huge_number_of_values_over_5_operations_forced_constants()
    {
        if (NumberOfValuesForHugeParameterCollectionTests is null)
        {
            return Task.CompletedTask;
        }

        var extra1 = Enumerable.Range(1000, (int)NumberOfValuesForHugeParameterCollectionTests / 5);
        var extra2 = Enumerable.Range(1000, (int)NumberOfValuesForHugeParameterCollectionTests / 5);
        var extra3 = Enumerable.Range(1000, (int)NumberOfValuesForHugeParameterCollectionTests / 5);
        var extra4 = Enumerable.Range(1000, (int)NumberOfValuesForHugeParameterCollectionTests / 5);
        var extra5 = Enumerable.Range(1000, (int)NumberOfValuesForHugeParameterCollectionTests / 5);
        var ids = new[] { 2, 999 };

        return AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>()
                .Where(c => ids.Count(i => i > c.Id) > 0)
                .Where(c => EF.Constant(extra1).Count(i => i > c.Id) > 0)
                .Where(c => EF.Constant(extra2).Count(i => i > c.Id) > 0)
                .Where(c => EF.Constant(extra3).Count(i => i > c.Id) > 0)
                .Where(c => EF.Constant(extra4).Count(i => i > c.Id) > 0)
                .Where(c => EF.Constant(extra5).Count(i => i > c.Id) > 0),
            ss => ss.Set<PrimitiveCollectionsEntity>()
                .Where(c => ids.Count(i => i > c.Id) > 0)
                .Where(c => extra1.Count(i => i > c.Id) > 0)
                .Where(c => extra2.Count(i => i > c.Id) > 0)
                .Where(c => extra3.Count(i => i > c.Id) > 0)
                .Where(c => extra4.Count(i => i > c.Id) > 0)
                .Where(c => extra5.Count(i => i > c.Id) > 0));
    }

    [Fact]
    public virtual Task Parameter_collection_Count_with_huge_number_of_values_over_5_operations_mixed_parameters_constants()
    {
        if (NumberOfValuesForHugeParameterCollectionTests is null)
        {
            return Task.CompletedTask;
        }

        var extra1 = Enumerable.Range(1000, (int)NumberOfValuesForHugeParameterCollectionTests / 5);
        var extra2 = Enumerable.Range(1000, (int)NumberOfValuesForHugeParameterCollectionTests / 5);
        var extra3 = Enumerable.Range(1000, (int)NumberOfValuesForHugeParameterCollectionTests / 5);
        var extra4 = Enumerable.Range(1000, (int)NumberOfValuesForHugeParameterCollectionTests / 5);
        var extra5 = Enumerable.Range(1000, (int)NumberOfValuesForHugeParameterCollectionTests / 5);
        var ids = new[] { 2, 999 };

        return AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>()
                .Where(c => ids.Count(i => i > c.Id) > 0)
                // This is intentional. We want to "see" the constant parameters first
                // and only then the non-constant parameters to verify the counting
                // work as expected.
                .Where(c => EF.Constant(extra1).Count(i => i > c.Id) > 0)
                .Where(c => EF.Constant(extra2).Count(i => i > c.Id) > 0)
                .Where(c => EF.Constant(extra3).Count(i => i > c.Id) > 0)
                .Where(c => EF.Constant(extra4).Count(i => i > c.Id) > 0)
                .Where(c => EF.Constant(extra5).Count(i => i > c.Id) > 0)
                .Where(c => extra1.Count(i => i > c.Id) > 0)
                .Where(c => extra2.Count(i => i > c.Id) > 0)
                .Where(c => extra3.Count(i => i > c.Id) > 0)
                .Where(c => extra4.Count(i => i > c.Id) > 0)
                .Where(c => extra5.Count(i => i > c.Id) > 0),
            ss => ss.Set<PrimitiveCollectionsEntity>()
                .Where(c => ids.Count(i => i > c.Id) > 0)
                // This is intentional. We want to "see" the constant parameters first
                // and only then the non-constant parameters to verify the counting
                // work as expected.
                .Where(c => extra1.Count(i => i > c.Id) > 0)
                .Where(c => extra2.Count(i => i > c.Id) > 0)
                .Where(c => extra3.Count(i => i > c.Id) > 0)
                .Where(c => extra4.Count(i => i > c.Id) > 0)
                .Where(c => extra5.Count(i => i > c.Id) > 0)
                .Where(c => extra1.Count(i => i > c.Id) > 0)
                .Where(c => extra2.Count(i => i > c.Id) > 0)
                .Where(c => extra3.Count(i => i > c.Id) > 0)
                .Where(c => extra4.Count(i => i > c.Id) > 0)
                .Where(c => extra5.Count(i => i > c.Id) > 0));
    }

    [Fact]
    public virtual async Task Parameter_collection_of_ints_Contains_int_with_huge_number_of_values()
    {
        if (NumberOfValuesForHugeParameterCollectionTests is null)
        {
            return;
        }

        var extra = Enumerable.Range(1000, (int)NumberOfValuesForHugeParameterCollectionTests);
        var ints = new[] { 10, 999 }.Concat(extra).ToArray();

        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => ints.Contains(c.Int)));
        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => !ints.Contains(c.Int)));
    }

    [Fact]
    public virtual async Task Parameter_collection_of_ints_Contains_int_with_huge_number_of_values_over_5_operations()
    {
        if (NumberOfValuesForHugeParameterCollectionTests is null)
        {
            return;
        }

        var extra1 = Enumerable.Range(10, (int)NumberOfValuesForHugeParameterCollectionTests / 5);
        var extra2 = Enumerable.Range(10, (int)NumberOfValuesForHugeParameterCollectionTests / 5);
        var extra3 = Enumerable.Range(10, (int)NumberOfValuesForHugeParameterCollectionTests / 5);
        var extra4 = Enumerable.Range(10, (int)NumberOfValuesForHugeParameterCollectionTests / 5);
        var extra5 = Enumerable.Range(10, (int)NumberOfValuesForHugeParameterCollectionTests / 5);
        var ints = new[] { 10, 999 };

        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>()
            .Where(c => ints.Contains(c.Int))
            .Where(c => extra1.Contains(c.Int))
            .Where(c => extra2.Contains(c.Int))
            .Where(c => extra3.Contains(c.Int))
            .Where(c => extra4.Contains(c.Int))
            .Where(c => extra5.Contains(c.Int)));
        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>()
            .Where(c => !ints.Contains(c.Int))
            .Where(c => !extra1.Contains(c.Int))
            .Where(c => !extra2.Contains(c.Int))
            .Where(c => !extra3.Contains(c.Int))
            .Where(c => !extra4.Contains(c.Int))
            .Where(c => !extra5.Contains(c.Int)));
    }

    [Fact]
    public virtual async Task Parameter_collection_of_ints_Contains_int_with_huge_number_of_values_over_5_operations_same_parameter()
    {
        if (NumberOfValuesForHugeParameterCollectionTests is null)
        {
            return;
        }

        var extra = Enumerable.Range(10, (int)NumberOfValuesForHugeParameterCollectionTests / 5);
        var ints = new[] { 10, 999 };

        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>()
            .Where(c => ints.Contains(c.Int))
            .Where(c => extra.Contains(c.Int))
            .Where(c => extra.Contains(c.Int))
            .Where(c => extra.Contains(c.Int))
            .Where(c => extra.Contains(c.Int))
            .Where(c => extra.Contains(c.Int)));
        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>()
            .Where(c => !ints.Contains(c.Int))
            .Where(c => !extra.Contains(c.Int))
            .Where(c => !extra.Contains(c.Int))
            .Where(c => !extra.Contains(c.Int))
            .Where(c => !extra.Contains(c.Int))
            .Where(c => !extra.Contains(c.Int)));
    }

    [Fact]
    public virtual async Task
        Parameter_collection_of_ints_Contains_int_with_huge_number_of_values_over_2_operations_same_parameter_different_property()
    {
        if (NumberOfValuesForHugeParameterCollectionTests is null)
        {
            return;
        }

        var extra = Enumerable.Range(10, (int)NumberOfValuesForHugeParameterCollectionTests / 3).Append(1);
        var ints = new[] { 10, 999 };

        // Reusing the same large collection across predicates summed over occurrences triggers fallback; see #37185.
        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>()
            .Where(c => ints.Contains(c.Int))
            .Where(c => extra.Contains(c.Int))
            .Where(c => extra.Contains(c.Id)));
        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>()
            .Where(c => !ints.Contains(c.Int))
            .Where(c => !extra.Contains(c.Int))
            .Where(c => !extra.Contains(c.Id)));
    }

    [Fact]
    public virtual async Task Parameter_collection_of_ints_Contains_int_with_huge_number_of_values_over_5_operations_forced_constants()
    {
        if (NumberOfValuesForHugeParameterCollectionTests is null)
        {
            return;
        }

        var extra1 = Enumerable.Range(10, (int)NumberOfValuesForHugeParameterCollectionTests / 5);
        var extra2 = Enumerable.Range(10, (int)NumberOfValuesForHugeParameterCollectionTests / 5);
        var extra3 = Enumerable.Range(10, (int)NumberOfValuesForHugeParameterCollectionTests / 5);
        var extra4 = Enumerable.Range(10, (int)NumberOfValuesForHugeParameterCollectionTests / 5);
        var extra5 = Enumerable.Range(10, (int)NumberOfValuesForHugeParameterCollectionTests / 5);
        var ints = new[] { 10, 999 };

        await AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>()
                .Where(c => ints.Contains(c.Int))
                .Where(c => EF.Constant(extra1).Contains(c.Int))
                .Where(c => EF.Constant(extra2).Contains(c.Int))
                .Where(c => EF.Constant(extra3).Contains(c.Int))
                .Where(c => EF.Constant(extra4).Contains(c.Int))
                .Where(c => EF.Constant(extra5).Contains(c.Int)),
            ss => ss.Set<PrimitiveCollectionsEntity>()
                .Where(c => ints.Contains(c.Int))
                .Where(c => extra1.Contains(c.Int))
                .Where(c => extra2.Contains(c.Int))
                .Where(c => extra3.Contains(c.Int))
                .Where(c => extra4.Contains(c.Int))
                .Where(c => extra5.Contains(c.Int)));
        await AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>()
                .Where(c => !ints.Contains(c.Int))
                .Where(c => !EF.Constant(extra1).Contains(c.Int))
                .Where(c => !EF.Constant(extra2).Contains(c.Int))
                .Where(c => !EF.Constant(extra3).Contains(c.Int))
                .Where(c => !EF.Constant(extra4).Contains(c.Int))
                .Where(c => !EF.Constant(extra5).Contains(c.Int)),
            ss => ss.Set<PrimitiveCollectionsEntity>()
                .Where(c => !ints.Contains(c.Int))
                .Where(c => !extra1.Contains(c.Int))
                .Where(c => !extra2.Contains(c.Int))
                .Where(c => !extra3.Contains(c.Int))
                .Where(c => !extra4.Contains(c.Int))
                .Where(c => !extra5.Contains(c.Int)));
    }

    [Fact]
    public virtual async Task
        Parameter_collection_of_ints_Contains_int_with_huge_number_of_values_over_5_operations_mixed_parameters_constants()
    {
        if (NumberOfValuesForHugeParameterCollectionTests is null)
        {
            return;
        }

        var extra1 = Enumerable.Range(10, (int)NumberOfValuesForHugeParameterCollectionTests / 5);
        var extra2 = Enumerable.Range(10, (int)NumberOfValuesForHugeParameterCollectionTests / 5);
        var extra3 = Enumerable.Range(10, (int)NumberOfValuesForHugeParameterCollectionTests / 5);
        var extra4 = Enumerable.Range(10, (int)NumberOfValuesForHugeParameterCollectionTests / 5);
        var extra5 = Enumerable.Range(10, (int)NumberOfValuesForHugeParameterCollectionTests / 5);
        var ints = new[] { 10, 999 };

        await AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>()
                .Where(c => ints.Contains(c.Int))
                // This is intentional. We want to "see" the constant parameters first
                // and only then the non-constant parameters to verify the counting
                // work as expected.
                .Where(c => EF.Constant(extra1).Contains(c.Int))
                .Where(c => EF.Constant(extra2).Contains(c.Int))
                .Where(c => EF.Constant(extra3).Contains(c.Int))
                .Where(c => EF.Constant(extra4).Contains(c.Int))
                .Where(c => EF.Constant(extra5).Contains(c.Int))
                .Where(c => extra1.Contains(c.Int))
                .Where(c => extra2.Contains(c.Int))
                .Where(c => extra3.Contains(c.Int))
                .Where(c => extra4.Contains(c.Int))
                .Where(c => extra5.Contains(c.Int)),
            ss => ss.Set<PrimitiveCollectionsEntity>()
                .Where(c => ints.Contains(c.Int))
                .Where(c => extra1.Contains(c.Int))
                .Where(c => extra2.Contains(c.Int))
                .Where(c => extra3.Contains(c.Int))
                .Where(c => extra4.Contains(c.Int))
                .Where(c => extra5.Contains(c.Int))
                .Where(c => extra1.Contains(c.Int))
                .Where(c => extra2.Contains(c.Int))
                .Where(c => extra3.Contains(c.Int))
                .Where(c => extra4.Contains(c.Int))
                .Where(c => extra5.Contains(c.Int)));
        await AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>()
                .Where(c => !ints.Contains(c.Int))
                // This is intentional. We want to "see" the constant parameters first
                // and only then the non-constant parameters to verify the counting
                // work as expected.
                .Where(c => !EF.Constant(extra1).Contains(c.Int))
                .Where(c => !EF.Constant(extra2).Contains(c.Int))
                .Where(c => !EF.Constant(extra3).Contains(c.Int))
                .Where(c => !EF.Constant(extra4).Contains(c.Int))
                .Where(c => !EF.Constant(extra5).Contains(c.Int))
                .Where(c => !extra1.Contains(c.Int))
                .Where(c => !extra2.Contains(c.Int))
                .Where(c => !extra3.Contains(c.Int))
                .Where(c => !extra4.Contains(c.Int))
                .Where(c => !extra5.Contains(c.Int)),
            ss => ss.Set<PrimitiveCollectionsEntity>()
                .Where(c => !ints.Contains(c.Int))
                .Where(c => !extra1.Contains(c.Int))
                .Where(c => !extra2.Contains(c.Int))
                .Where(c => !extra3.Contains(c.Int))
                .Where(c => !extra4.Contains(c.Int))
                .Where(c => !extra5.Contains(c.Int))
                .Where(c => !extra1.Contains(c.Int))
                .Where(c => !extra2.Contains(c.Int))
                .Where(c => !extra3.Contains(c.Int))
                .Where(c => !extra4.Contains(c.Int))
                .Where(c => !extra5.Contains(c.Int)));
    }

    [Fact]
    public virtual async Task Static_readonly_collection_List_of_ints_Contains_int()
    {
        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => StaticReadonlyList.Contains(c.Int)));
        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => !StaticReadonlyList.Contains(c.Int)));
    }

    [Fact]
    public virtual async Task Static_readonly_collection_FrozenSet_of_ints_Contains_int()
    {
        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => StaticReadonlyFrozenSet.Contains(c.Int)));
        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => !StaticReadonlyFrozenSet.Contains(c.Int)));
    }

    [Fact]
    public virtual async Task Static_readonly_collection_ImmutableArray_of_ints_Contains_int()
    {
        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => StaticReadonlyImmutableArray.Contains(c.Int)));
        await AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => !StaticReadonlyImmutableArray.Contains(c.Int)));
    }

    [Fact]
    public virtual Task Column_collection_of_ints_Contains()
        => AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => c.Ints.Contains(10)));

    [Fact]
    public virtual Task Column_collection_of_nullable_ints_Contains()
        => AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => c.NullableInts.Contains(10)));

    [Fact]
    public virtual Task Column_collection_of_nullable_ints_Contains_null()
        => AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => c.NullableInts.Contains(null)));

    [Fact]
    public virtual Task Column_collection_of_strings_Contains()
        => AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => c.Strings.Contains("10")));

    [Fact]
    public virtual Task Column_collection_of_strings_Contains_null()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => ((string?[])c.Strings).Contains(null)),
            assertEmpty: true);

    [Fact]
    public virtual Task Column_collection_of_nullable_strings_contains_null()
        => AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => c.NullableStrings.Contains(null)));

    [Fact]
    public virtual Task Column_collection_of_bools_Contains()
        => AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => c.Bools.Contains(true)));

    [Fact]
    public virtual async Task Column_with_custom_converter()
    {
        var contextFactory = await InitializeNonSharedTest<TestContext>(
            onModelCreating: mb => mb.Entity<TestEntity>()
                .Property(m => m.Ints)
                .HasConversion(
                    i => string.Join(",", i!),
                    s => s.Split(",", StringSplitOptions.None).Select(int.Parse).ToArray(),
                    new ValueComparer<int[]>(favorStructuralComparisons: true)),
            seed: context =>
            {
                context.AddRange(
                    new TestEntity { Id = 1, Ints = [1, 2, 3] },
                    new TestEntity { Id = 2, Ints = [1, 2, 4] });
                return context.SaveChangesAsync();
            });

        await using var context = contextFactory.CreateDbContext();

        var ints = new[] { 1, 2, 3 };
        var result = await context.Set<TestEntity>().SingleAsync(m => m.Ints == ints);
        Assert.Equal(1, result.Id);

        // Custom converters allow reading/writing, but not querying, as we have no idea about the internal representation
        await AssertTranslationFailed(() => context.Set<TestEntity>().SingleAsync(m => m.Ints!.Length == 2));
    }

    [Fact(
        Skip =
            "Currently fails because we don't use the element mapping when serializing to JSON, but just do JsonSerializer.Serialize, #30677")]
    public virtual async Task Parameter_with_inferred_value_converter()
    {
        var contextFactory = await InitializeNonSharedTest<TestContext>(
            onModelCreating: mb => mb
                .Entity<TestEntity>()
                .Property<IntWrapper>("PropertyWithValueConverter")
                .HasConversion(w => w.Value, i => new IntWrapper(i)),
            seed: context =>
            {
                var entry1 = context.Add(new TestEntity { Id = 1 });
                entry1.Property("PropertyWithValueConverter").CurrentValue = new IntWrapper(8);
                var entry2 = context.Add(new TestEntity { Id = 2 });
                entry2.Property("PropertyWithValueConverter").CurrentValue = new IntWrapper(9);
                return context.SaveChangesAsync();
            });

        await using var context = contextFactory.CreateDbContext();

        var ints = new IntWrapper[] { new(1), new(8) };
        var result = await context.Set<TestEntity>()
            .SingleAsync(m => ints.Count(i => i == EF.Property<IntWrapper>(m, "PropertyWithValueConverter")) == 1);
        Assert.Equal(1, result.Id);
    }

    [Fact]
    public virtual async Task Constant_with_inferred_value_converter()
    {
        var contextFactory = await InitializeNonSharedTest<TestContext>(
            onModelCreating: mb => mb
                .Entity<TestEntity>()
                .Property<IntWrapper>("PropertyWithValueConverter")
                .HasConversion(w => w.Value, i => new IntWrapper(i)),
            seed: context =>
            {
                var entry1 = context.Add(new TestEntity { Id = 1 });
                entry1.Property("PropertyWithValueConverter").CurrentValue = new IntWrapper(8);
                var entry2 = context.Add(new TestEntity { Id = 2 });
                entry2.Property("PropertyWithValueConverter").CurrentValue = new IntWrapper(9);
                return context.SaveChangesAsync();
            });

        await using var context = contextFactory.CreateDbContext();

        var result = await context.Set<TestEntity>()
            .SingleAsync(m
                => new IntWrapper[] { new(1), new(8) }.Count(i => i == EF.Property<IntWrapper>(m, "PropertyWithValueConverter")) == 1);
        Assert.Equal(1, result.Id);
    }

    [Fact]
    public virtual async Task Multidimensional_array_is_not_supported()
    {
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => InitializeNonSharedTest<TestContext>(
            onModelCreating: mb => mb.Entity<TestEntity>().Property(typeof(int[,]), "MultidimensionalArray")));
        Assert.Equal(CoreStrings.PropertyNotMapped("int[,]", "TestEntity", "MultidimensionalArray"), exception.Message);
    }

    // C# 14 first-class spans caused MemoryExtensions.Contains to get resolved instead of Enumerable.Contains.
    // The following tests that the various overloads are all supported.
    [Fact]
    [MemberData(nameof(IsAsyncData))]
    public virtual Task Contains_on_Enumerable()
        => AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => Enumerable.Contains(new[] { 10, 999 }, c.Int)));

    // C# 14 first-class spans caused MemoryExtensions.Contains to get resolved instead of Enumerable.Contains.
    // The following tests that the various overloads are all supported.
    [Fact]
    [MemberData(nameof(IsAsyncData))]
    public virtual Task Contains_on_MemoryExtensions()
        => AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => MemoryExtensions.Contains(new[] { 10, 999 }, c.Int)));

    [Fact]
    [MemberData(nameof(IsAsyncData))]
    public virtual Task Contains_with_MemoryExtensions_with_null_comparer()
        => AssertQuery(ss
            => ss.Set<PrimitiveCollectionsEntity>().Where(c => MemoryExtensions.Contains(new[] { 10, 999 }, c.Int, comparer: null)));

    // .NET 11 first-class spans caused MemoryExtensions.Min to get resolved instead of Enumerable.Min.
    // The following tests that the various overloads are all supported.
    [Fact]
    public virtual Task Min_on_MemoryExtensions()
        => AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => MemoryExtensions.Min(new[] { 30, c.Int }) == 30));

    // .NET 11 first-class spans caused MemoryExtensions.Max to get resolved instead of Enumerable.Max.
    // The following tests that the various overloads are all supported.
    [Fact]
    public virtual Task Max_on_MemoryExtensions()
        => AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => MemoryExtensions.Max(new[] { 30, c.Int }) == 30));

    [Fact]
    public virtual Task Column_collection_Count_method()
        => AssertQuery(
            // ReSharper disable once UseCollectionCountProperty
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => c.Ints.Count() == 2));

    [Fact]
    public virtual Task Column_collection_Length()
        => AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => c.Ints.Length == 2));

    [Fact]
    public virtual Task Column_collection_Count_with_predicate()
        => AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => c.Ints.Count(i => i > 1) == 2));

    [Fact] // #33932
    public virtual Task Column_collection_Where_Count()
        => AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => c.Ints.Where(i => i > 1).Count() == 2));

    [Fact]
    public virtual Task Column_collection_index_int()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => c.Ints[1] == 10),
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => (c.Ints.Length >= 2 ? c.Ints[1] : -1) == 10));

    [Fact]
    public virtual Task Column_collection_index_string()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => c.Strings[1] == "10"),
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => (c.Strings.Length >= 2 ? c.Strings[1] : "-1") == "10"));

    [Fact]
    public virtual Task Column_collection_index_datetime()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => c.DateTimes[1] == new DateTime(2020, 1, 10, 12, 30, 0, DateTimeKind.Utc)),
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c
                => (c.DateTimes.Length >= 2 ? c.DateTimes[1] : default) == new DateTime(2020, 1, 10, 12, 30, 0, DateTimeKind.Utc)));

    [Fact]
    public virtual Task Column_collection_index_beyond_end()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => c.Ints[999] == 10),
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => false),
            assertEmpty: true);

    // TODO: This test is incorrect, see #33784
    [Fact]
    public virtual Task Nullable_reference_column_collection_index_equals_nullable_column()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>()
                .Where(c => c.NullableStrings[2] == c.NullableString),
            ss => ss.Set<PrimitiveCollectionsEntity>()
                .Where(c => (c.NullableStrings.Length > 2 ? c.NullableStrings[2] : default) == c.NullableString));

    [Fact]
    public virtual Task Non_nullable_reference_column_collection_index_equals_nullable_column()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>()
                .Where(c => c.Strings.Any() && c.Strings[1] == c.NullableString),
            ss => ss.Set<PrimitiveCollectionsEntity>()
                .Where(c => c.Strings.Any() && (c.Strings.Length > 1 ? c.Strings[1] : default) == c.NullableString));

    [Fact]
    public virtual Task Inline_collection_index_Column()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => new[] { 1, 2, 3 }[c.Int] == 1),
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => (c.Int <= 2 ? new[] { 1, 2, 3 }[c.Int] : -1) == 1));

    [Fact]
    public virtual Task Inline_collection_index_Column_with_EF_Constant()
    {
        int[] ints = [1, 2, 3];

        return AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => EF.Constant(ints)[c.Int] == 1),
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => (c.Int <= 2 ? ints[c.Int] : -1) == 1));
    }

    [Fact]
    public virtual Task Inline_collection_value_index_Column()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => new[] { 1, c.Int, 3 }[c.Int] == 1),
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => (c.Int <= 2 ? new[] { 1, c.Int, 3 }[c.Int] : -1) == 1));

    [Fact]
    public virtual Task Inline_collection_List_value_index_Column()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => new List<int>
                {
                    1,
                    c.Int,
                    3
                }[c.Int]
                == 1),
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => (c.Int <= 2
                    ? new List<int>
                    {
                        1,
                        c.Int,
                        3
                    }[c.Int]
                    : -1)
                == 1));

    // The JsonScalarExpression (ints[c.Int]) should get inferred from the column on the other side (c.Int), and that should propagate to
    // ints
    [Fact]
    public virtual Task Parameter_collection_index_Column_equal_Column()
    {
        var ints = new[] { 0, 2, 3 };

        return AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => ints[c.Int] == c.Int),
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => (c.Int <= 2 ? ints[c.Int] : -1) == c.Int));
    }

    // Since the JsonScalarExpression (ints[c.Int]) is being compared to a constant, there's nothing to infer the type mapping from.
    // ints should get the default type mapping for based on its CLR type.
    [Fact]
    public virtual Task Parameter_collection_index_Column_equal_constant()
    {
        var ints = new[] { 1, 2, 3 };

        return AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => ints[c.Int] == 1),
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => (c.Int <= 2 ? ints[c.Int] : -1) == 1));
    }

    [Fact]
    public virtual Task Column_collection_ElementAt()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => c.Ints.ElementAt(1) == 10),
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => (c.Ints.Length >= 2 ? c.Ints.ElementAt(1) : -1) == 10));

    [Fact]
    public virtual Task Column_collection_First()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => c.Ints.First() == 1),
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => (c.Ints.Length >= 1 ? c.Ints.First() : -1) == 1));

    [Fact]
    public virtual Task Column_collection_FirstOrDefault()
        => AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => c.Ints.FirstOrDefault() == 1));

    [Fact]
    public virtual Task Column_collection_Single()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => c.Ints.Single() == 1),
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => (c.Ints.Length >= 1 ? c.Ints.First() : -1) == 1));

    [Fact]
    public virtual Task Column_collection_SingleOrDefault()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => c.Ints.SingleOrDefault() == 1),
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => (c.Ints.Length >= 1 ? c.Ints[0] : -1) == 1));

    [Fact]
    public virtual Task Column_collection_Skip()
        => AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => c.Ints.Skip(1).Count() == 2));

    [Fact]
    public virtual Task Column_collection_Take()
        => AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => c.Ints.Take(2).Contains(11)));

    [Fact]
    public virtual Task Column_collection_Skip_Take()
        => AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => c.Ints.Skip(1).Take(2).Contains(11)));

    [Fact]
    public virtual Task Column_collection_Where_Skip()
        => AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => c.Ints.Where(i => i > 1).Skip(1).Count() == 3));

    [Fact]
    public virtual Task Column_collection_Where_Take()
        => AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => c.Ints.Where(i => i > 1).Take(2).Count() == 2));

    [Fact]
    public virtual Task Column_collection_Where_Skip_Take()
        => AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => c.Ints.Where(i => i > 1).Skip(1).Take(2).Count() == 1));

    [Fact]
    public virtual Task Column_collection_Contains_over_subquery()
        => AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => c.Ints.Where(i => i > 1).Contains(11)));

    [Fact]
    public virtual Task Column_collection_OrderByDescending_ElementAt()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>()
                .Where(c => c.Ints.OrderByDescending(i => i).ElementAt(0) == 111),
            ss => ss.Set<PrimitiveCollectionsEntity>()
                .Where(c => c.Ints.Length > 0 && c.Ints.OrderByDescending(i => i).ElementAt(0) == 111));

    [Fact]
    public virtual Task Column_collection_Where_ElementAt()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>()
                .Where(c => c.Ints.Where(i => i > 1).ElementAt(0) == 11),
            ss => ss.Set<PrimitiveCollectionsEntity>()
                .Where(c => c.Ints.Where(i => i > 1).FirstOrDefault(0) == 11));

    [Fact]
    public virtual Task Column_collection_Any()
        => AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => c.Ints.Any()));

    [Fact] // #39351
    public virtual Task Column_collection_Any_with_predicate_referencing_lambda_parameter_on_both_sides()
        => AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => c.Ints.Any(i => i == c.Int - i)));

    [Fact] // #39351
    public virtual Task Column_collection_All_with_predicate_referencing_lambda_parameter_on_both_sides()
        => AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => c.Ints.All(i => i != c.Int - i)));

    [Fact]
    public virtual Task Column_collection_Array_Exists()
        => AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => Array.Exists(c.Ints, i => i > 10)));

    [Fact]
    public virtual Task Parameter_collection_Array_Exists()
    {
        var ints = new[] { 10, 999 };

        return AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => Array.Exists(ints, i => i == c.Int)));
    }

    [Fact]
    public virtual Task Column_collection_Array_Exists_covariant()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => Array.Exists<object>(c.Strings, s => (string)s == "10")));

    [Fact]
    public virtual Task Parameter_collection_Array_Exists_covariant()
    {
        var strings = new[] { "10", "999" };

        return AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => Array.Exists<object>(strings, s => (string)s == c.String)));
    }

    // If this test is failing because of DistinctAfterOrderByWithoutRowLimitingOperatorWarning, this is because EF warns/errors by
    // default for Distinct after OrderBy (without Skip/Take); but you likely have a naturally-ordered JSON collection, where the
    // ordering has been added by the provider as part of the collection translation.
    // Consider overriding RelationalQueryableMethodTranslatingExpressionVisitor.IsNaturallyOrdered() to identify such naturally-ordered
    // collections, exempting them from the warning.
    [Fact]
    public virtual Task Column_collection_Distinct()
        => AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => c.Ints.Distinct().Count() == 3));

    [Fact] // #32505
    public virtual Task Column_collection_SelectMany()
        => AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().SelectMany(c => c.Ints));

    [Fact]
    public virtual Task Column_collection_SelectMany_with_filter()
        => AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().SelectMany(c => c.Ints.Where(i => i > 1)));

    [Fact]
    public virtual Task Column_collection_SelectMany_with_Select_to_anonymous_type()
        => AssertQuery(ss
            => ss.Set<PrimitiveCollectionsEntity>().SelectMany(c => c.Ints.Select(i => new { Original = i, Incremented = i + 1 })));

    [Fact]
    public virtual Task Column_collection_projection_from_top_level()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().OrderBy(c => c.Id).Select(c => c.Ints),
            elementAsserter: (a, b) => Assert.Equivalent(a, b),
            assertOrder: true);

    [Fact]
    public virtual Task Column_collection_Join_parameter_collection()
    {
        var ints = new[] { 11, 111 };

        return AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>()
            .Where(c => c.Ints.Join(ints, i => i, j => j, (i, j) => new { I = i, J = j }).Count() == 2));
    }

    [Fact]
    public virtual Task Inline_collection_Join_ordered_column_collection()
        => AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>()
            .Where(c => new[] { 11, 111 }.Join(c.Ints, i => i, j => j, (i, j) => new { I = i, J = j }).Count() == 2));

    [Fact] // #33258
    public virtual Task Concat_of_column_collections_then_Contains()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Select(c => c.Ints)
                .Concat(ss.Set<PrimitiveCollectionsEntity>().Select(c => c.Ints))
                .Where(x => x.Contains(10)),
            elementSorter: e => string.Join(",", e),
            elementAsserter: (e, a) => Assert.Equal(e, a));

    [Fact] // #33258
    public virtual Task Union_of_column_collections_then_Contains()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Select(c => c.Ints)
                .Union(ss.Set<PrimitiveCollectionsEntity>().Select(c => c.Ints))
                .Where(x => x.Contains(10)),
            elementSorter: e => string.Join(",", e),
            elementAsserter: (e, a) => Assert.Equal(e, a));

    [Fact] // #33258
    public virtual Task Concat_of_anonymous_types_with_column_collection_then_Contains()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Select(c => new { c.Id, c.Ints })
                .Concat(ss.Set<PrimitiveCollectionsEntity>().Select(c => new { c.Id, c.Ints }))
                .Where(x => x.Ints.Contains(10)),
            elementSorter: e => e.Id,
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.Id, a.Id);
                Assert.Equal(e.Ints, a.Ints);
            });

    [Fact] // #33258
    public virtual Task Concat_of_column_collections_then_Where_Count()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Select(c => c.Ints)
                .Concat(ss.Set<PrimitiveCollectionsEntity>().Select(c => c.Ints))
                .Where(x => x.Count(i => i > 10) == 2),
            elementSorter: e => string.Join(",", e),
            elementAsserter: (e, a) => Assert.Equal(e, a));

    [Fact] // #33258
    public virtual Task Concat_of_string_column_collections_then_Contains()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Select(c => c.Strings)
                .Concat(ss.Set<PrimitiveCollectionsEntity>().Select(c => c.Strings))
                .Where(x => x.Contains("10")),
            elementSorter: e => string.Join(",", e),
            elementAsserter: (e, a) => Assert.Equal(e, a));

    [Fact] // #33258
    public virtual Task Concat_of_column_collections_then_Contains_parameter()
    {
        var value = 10;

        return AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Select(c => c.Ints)
                .Concat(ss.Set<PrimitiveCollectionsEntity>().Select(c => c.Ints))
                .Where(x => x.Contains(value)),
            elementSorter: e => string.Join(",", e),
            elementAsserter: (e, a) => Assert.Equal(e, a));
    }

    [Fact] // #33258
    public virtual Task Concat_of_column_collections_then_Contains_then_Select_Count()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Select(c => c.Ints)
                .Concat(ss.Set<PrimitiveCollectionsEntity>().Select(c => c.Ints))
                .Where(x => x.Contains(10))
                .Select(x => x.Count(i => i > 1)));

    [Fact] // #33258
    public virtual Task Concat_of_column_collections_then_Select_subquery_with_Contains_on_projected_collection()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Select(c => c.Ints)
                .Concat(ss.Set<PrimitiveCollectionsEntity>().Select(c => c.Ints))
                .Select(xs => ss.Set<PrimitiveCollectionsEntity>().Count(e => xs.Contains(e.Id))));

    [Fact] // #33258
    public virtual Task Distinct_of_projected_parameter_collection_then_Contains()
    {
        var values = new[] { 1, 10, 111 };

        return AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Select(e => new { e.Id, Values = values }).Distinct()
                .Where(x => x.Values.Contains(x.Id)),
            elementSorter: e => e.Id,
            elementAsserter: (e, a) => Assert.Equal(e.Id, a.Id));
    }

    [Fact] // #33258
    public virtual Task Distinct_of_column_collection_then_Contains()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Select(c => c.Ints).Distinct()
                .Where(x => x.Contains(10)),
            elementSorter: e => string.Join(",", e),
            elementAsserter: (e, a) => Assert.Equal(e, a));

    [Fact] // #33258
    public virtual Task Concat_of_column_collections_then_Select_Contains_with_client_argument()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Select(c => c.Ints)
                .Concat(ss.Set<PrimitiveCollectionsEntity>().Select(c => c.Ints))
                .Select(x => x.Contains(ClientValue(x.Length))));

    [Fact] // #33258
    public virtual Task Concat_of_column_collections_then_Select_TakeLast()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Select(c => c.Ints)
                .Concat(ss.Set<PrimitiveCollectionsEntity>().Select(c => c.Ints))
                .Select(x => x.TakeLast(1).Count()));

    [Fact] // #33258
    public virtual Task Concat_of_anonymous_types_with_entity_and_column_collection_then_Contains()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Select(c => new { Entity = c, c.Ints })
                .Concat(ss.Set<PrimitiveCollectionsEntity>().Select(c => new { Entity = c, c.Ints }))
                .Where(x => x.Ints.Contains(10))
                .Select(x => x.Entity.Id));

    [Fact] // #33258
    public virtual Task Concat_of_nullable_column_collections_then_Contains_null()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Select(c => c.NullableInts)
                .Concat(ss.Set<PrimitiveCollectionsEntity>().Select(c => c.NullableInts))
                .Where(x => x.Contains(null)),
            elementSorter: e => string.Join(",", e),
            elementAsserter: (e, a) => Assert.Equal(e, a));

    [Fact] // #33258
    public virtual Task Concat_of_nullable_column_collections_then_Contains_nullable_parameter()
    {
        int? value = 10;

        return AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Select(c => c.NullableInts)
                .Concat(ss.Set<PrimitiveCollectionsEntity>().Select(c => c.NullableInts))
                .Where(x => x.Contains(value)),
            elementSorter: e => string.Join(",", e),
            elementAsserter: (e, a) => Assert.Equal(e, a));
    }

    [Fact] // #33258
    public virtual Task Except_of_column_collections_then_Contains()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Select(c => c.Ints)
                .Except(ss.Set<PrimitiveCollectionsEntity>().Where(c => c.Id == 1).Select(c => c.Ints))
                .Where(x => x.Contains(10)),
            elementSorter: e => string.Join(",", e),
            elementAsserter: (e, a) => Assert.Equal(e, a));

    [Fact] // #33258
    public virtual Task Intersect_of_column_collections_then_Contains()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Select(c => c.Ints)
                .Intersect(ss.Set<PrimitiveCollectionsEntity>().Where(c => c.Id != 1).Select(c => c.Ints))
                .Where(x => x.Contains(10)),
            elementSorter: e => string.Join(",", e),
            elementAsserter: (e, a) => Assert.Equal(e, a));

    // The collections below aren't columns, but are projected out of a subquery in the same way, e.g. by Distinct (#33258)
    [Fact] // #33258
    public virtual Task Distinct_of_projection_with_parameter_collection_then_Contains()
    {
        int[] values = [1, 2, 3];

        return AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Select(c => new { c.Id, Values = values }).Distinct()
                .Where(x => x.Values.Contains(x.Id))
                .Select(x => x.Id));
    }

    [Fact] // #33258
    public virtual Task Distinct_of_projection_with_parameter_collection_then_Any_with_predicate()
    {
        int[] values = [1, 2, 3];

        return AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Select(c => new { c.Id, Values = values }).Distinct()
                .Where(x => x.Values.Any(v => v == x.Id))
                .Select(x => x.Id));
    }

    [Fact] // #33258
    public virtual Task Distinct_of_projection_with_parameter_collection_then_Count_with_predicate()
    {
        int[] values = [2, 3, 4];

        return AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Select(c => new { c.Id, Values = values }).Distinct()
                .Where(x => x.Values.Count(v => v > x.Id) == 2)
                .Select(x => x.Id));
    }

    [Fact] // #33258
    public virtual Task Distinct_of_projection_with_inline_collection_then_Contains()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Select(c => new { c.Id, Values = new[] { 1, 2 } }).Distinct()
                .Where(x => x.Values.Contains(x.Id))
                .Select(x => x.Id));

    [Fact] // #33258
    public virtual Task DefaultIfEmpty_of_projection_with_parameter_collection_then_Contains()
    {
        int[] values = [1, 2, 3];

        return AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Select(c => new { c.Id, Values = values }).DefaultIfEmpty()
                .Where(x => x!.Values.Contains(x.Id))
                .Select(x => x!.Id));
    }

    [Fact] // #33258
    public virtual Task GroupBy_result_selector_with_parameter_collection_then_Contains()
    {
        int[] values = [1, 2, 3];

        return AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().GroupBy(c => c.Id, (k, g) => new { Key = k, Values = values })
                .Where(x => x.Values.Contains(x.Key))
                .Select(x => x.Key));
    }

    [Fact] // #33258
    public virtual async Task Concat_of_List_column_collections_then_Contains()
    {
        var contextFactory = await InitializeNonSharedTest<TestContext>(
            onModelCreating: mb => mb.Entity<TestEntityWithList>().Property(e => e.Id).ValueGeneratedNever(),
            seed: context =>
            {
                context.AddRange(
                    new TestEntityWithList { Id = 1, Ints = [1, 2] },
                    new TestEntityWithList { Id = 2, Ints = [3, 4] });
                return context.SaveChangesAsync();
            });

        await using var context = contextFactory.CreateDbContext();

        var results = await context.Set<TestEntityWithList>().Select(e => e.Ints)
            .Concat(context.Set<TestEntityWithList>().Select(e => e.Ints))
            .Where(x => x.Contains(3))
            .ToListAsync();

        Assert.Equal(2, results.Count);
        Assert.All(results, r => Assert.Equal([3, 4], r));
    }

    [Fact]
    public virtual Task Parameter_collection_Concat_column_collection()
    {
        int[] ints = [11, 111];

        return AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => ((IEnumerable<int>)ints).Concat(c.Ints).Count() == 2));
    }

    [Fact] // #33582
    public virtual Task Parameter_collection_with_type_inference_for_JsonScalarExpression()
    {
        string[] values = ["one", "two"];

        return AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Select(c => c.Id != 0 ? values[c.Int % 2] : "foo"));
    }

    [Fact]
    public virtual Task Column_collection_Union_parameter_collection()
    {
        var ints = new[] { 11, 111 };

        return AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => c.Ints.Union(ints).Count() == 2));
    }

    [Fact]
    public virtual Task Column_collection_Intersect_inline_collection()
        => AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => c.Ints.Intersect(new[] { 11, 111 }).Count() == 2));

    [Fact]
    public virtual Task Inline_collection_Except_column_collection()
        // Note that in relational, since the VALUES is on the left side of the set operation, it must assign column names, otherwise the
        // column coming out of the set operation has undetermined naming.
        => AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => new[] { 11, 111 }.Except(c.Ints).Count(i => i % 2 == 1) == 2));

    [Fact]
    public virtual Task Column_collection_Where_Union()
        => AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => c.Ints.Where(i => i > 100).Union(new[] { 50 }).Count() == 2));

    [Fact]
    public virtual Task Column_collection_equality_parameter_collection()
    {
        var ints = new[] { 1, 10 };

        return AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => c.Ints == ints),
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => c.Ints.SequenceEqual(ints)));
    }

    [Fact]
    public virtual async Task Column_collection_Concat_parameter_collection_equality_inline_collection()
    {
        var ints = new[] { 1, 10 };

        await AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => c.Ints.Concat(ints) == new[] { 1, 11, 111, 1, 10 }),
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => c.Ints.Concat(ints).SequenceEqual(new[] { 1, 11, 111, 1, 10 })));
    }

    [Fact]
    public virtual Task Column_collection_equality_inline_collection()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => c.Ints == new[] { 1, 10 }),
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => c.Ints.SequenceEqual(new[] { 1, 10 })));

    [Fact]
    public virtual async Task Column_collection_equality_inline_collection_with_parameters()
    {
        var (i, j) = (1, 10);

        await AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => c.Ints == new[] { i, j }),
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => c.Ints.SequenceEqual(new[] { i, j })));
    }

    [Fact]
    public virtual Task Column_collection_Where_equality_inline_collection()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => c.Ints.Where(i => i != 11) == new[] { 1, 111 }),
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => c.Ints.Where(i => i != 11).SequenceEqual(new[] { 1, 111 })));

    [Fact]
    public virtual async Task Parameter_collection_in_subquery_Count_as_compiled_query()
    {
        // The Skip causes a pushdown into a subquery before the Union, and so the projection on the left side of the union points to the
        // subquery as its table, and not directly to the parameter's table.
        // This creates an initially untyped ColumnExpression referencing the pushed-down subquery; it must also be inferred.
        // Note that this must be a compiled query, since with normal queries the Skip(1) gets client-evaluated.
        var compiledQuery = EF.CompileQuery((PrimitiveCollectionsContext context, int[] ints)
            => context.Set<PrimitiveCollectionsEntity>().Where(p => ints.Skip(1).Count(i => i > p.Id) == 1).Count());

        await using var context = Fixture.CreateContext();
        var ints = new[] { 10, 111 };

        // TODO: Complete
        var results = compiledQuery(context, ints);
    }

    [Fact]
    public virtual async Task Parameter_collection_in_subquery_Union_column_collection_as_compiled_query()
    {
        // The Skip causes a pushdown into a subquery before the Union, and so the projection on the left side of the union points to the
        // subquery as its table, and not directly to the parameter's table.
        // This creates an initially untyped ColumnExpression referencing the pushed-down subquery; it must also be inferred.
        // Note that this must be a compiled query, since with normal queries the Skip(1) gets client-evaluated.
        var compiledQuery = EF.CompileQuery((PrimitiveCollectionsContext context, int[] ints)
            => context.Set<PrimitiveCollectionsEntity>().Where(p => ints.Skip(1).Union(p.Ints).Count() == 3));

        await using var context = Fixture.CreateContext();
        var ints = new[] { 10, 111 };

        // TODO: Complete
        var results = compiledQuery(context, ints).ToList();
    }

    [Fact]
    public virtual Task Parameter_collection_in_subquery_Union_column_collection()
    {
        var ints = new[] { 10, 111 };

        return AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(p => ints.Skip(1).Union(p.Ints).Count() == 3));
    }

    [Fact]
    public virtual Task Parameter_collection_in_subquery_Union_column_collection_nested()
    {
        var ints = new[] { 10, 111 };

        return AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(p
            => ints.Skip(1).Union(p.Ints.OrderBy(x => x).Skip(1).Distinct().OrderByDescending(x => x).Take(20)).Count() == 3));
    }

    [Fact]
    public virtual void Parameter_collection_in_subquery_and_Convert_as_compiled_query()
    {
        var query = EF.CompileQuery((PrimitiveCollectionsContext context, object[] parameters)
            => context.Set<PrimitiveCollectionsEntity>().Where(p => p.String == (string)parameters[0]));

        using var context = Fixture.CreateContext();

        _ = query(context, ["foo"]).ToList();
    }

    [Fact]
    public virtual async Task Parameter_collection_in_subquery_Union_another_parameter_collection_as_compiled_query()
    {
        var compiledQuery = EF.CompileQuery((PrimitiveCollectionsContext context, int[] ints1, int[] ints2)
            => context.Set<PrimitiveCollectionsEntity>().Where(p => ints1.Skip(1).Union(ints2).Count() == 3));

        await using var context = Fixture.CreateContext();
        var ints1 = new[] { 10, 111 };
        var ints2 = new[] { 7, 42 };

        _ = compiledQuery(context, ints1, ints2).ToList();
    }

    [Fact] // #37370
    public virtual async Task Compiled_query_with_uncorrelated_parameter_collection_expression()
    {
        var func = EF.CompileAsyncQuery((PrimitiveCollectionsContext context, int[] ids)
            => context.Set<PrimitiveCollectionsEntity>().Where(e => ids.Any()));

        await using var context = Fixture.CreateContext();
        _ = await func(context, []).ToListAsync();
    }

    [Fact]
    public virtual Task Column_collection_in_subquery_Union_parameter_collection()
    {
        var ints = new[] { 10, 111 };

        // The Skip causes a pushdown into a subquery before the Union. This creates an initially untyped ColumnExpression referencing the
        // pushed-down subquery; it must also be inferred
        return AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(c => c.Ints.Skip(1).Union(ints).Count() == 3));
    }

    [Fact]
    public virtual Task Project_collection_of_ints_simple()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().OrderBy(x => x.Id).Select(x => x.Ints),
            assertOrder: true,
            elementAsserter: (e, a) => AssertCollection(e, a, ordered: true));

    [Fact]
    public virtual Task Project_collection_of_ints_ordered()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().OrderBy(x => x.Id).Select(x => x.Ints.OrderByDescending(xx => xx).ToList()),
            assertOrder: true,
            elementAsserter: (e, a) => AssertCollection(e, a, ordered: true));

    [Fact]
    public virtual Task Project_collection_of_datetimes_filtered()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().OrderBy(x => x.Id).Select(x => x.DateTimes.Where(xx => xx.Day != 1).ToList()),
            assertOrder: true,
            elementAsserter: (e, a) => AssertCollection(e, a, elementSorter: ee => ee));

    [Fact]
    public virtual Task Project_collection_of_nullable_ints_with_paging()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().OrderBy(x => x.Id).Select(x => x.NullableInts.Take(20).ToList()),
            assertOrder: true,
            elementAsserter: (e, a) => AssertCollection(e, a, elementSorter: ee => ee));

    [Fact]
    public virtual Task Project_collection_of_nullable_ints_with_paging2()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().OrderBy(x => x.Id).Select(x => x.NullableInts.OrderBy(x => x).Skip(1).ToList()),
            assertOrder: true,
            elementAsserter: (e, a) => AssertCollection(e, a, elementSorter: ee => ee));

    [Fact]
    public virtual Task Project_collection_of_nullable_ints_with_paging3()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().OrderBy(x => x.Id).Select(x => x.NullableInts.Skip(2).ToList()),
            assertOrder: true,
            elementAsserter: (e, a) => AssertCollection(e, a, elementSorter: ee => ee));

    [Fact]
    public virtual Task Project_collection_of_ints_with_distinct()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().OrderBy(x => x.Id).Select(x => x.Ints.Distinct().ToList()),
            assertOrder: true,
            elementAsserter: (e, a) => AssertCollection(e, a, elementSorter: ee => ee));

    [Fact(Skip = "issue #31277")]
    public virtual Task Project_collection_of_nullable_ints_with_distinct()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().OrderBy(x => x.Id).Select(x => x.NullableInts.Distinct().ToList()),
            assertOrder: true,
            elementAsserter: (e, a) => AssertCollection(e, a, elementSorter: ee => ee));

    [Fact]
    public virtual Task Project_collection_of_ints_with_ToList_and_FirstOrDefault()
        => AssertFirstOrDefault(
            ss => ss.Set<PrimitiveCollectionsEntity>().OrderBy(x => x.Id).Select(x => x.Ints.ToList()),
            asserter: (e, a) => AssertCollection(e, a, elementSorter: ee => ee));

    [Fact]
    public virtual Task Project_empty_collection_of_nullables_and_collection_only_containing_nulls()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().OrderBy(x => x.Id).Select(x => new
            {
                Empty = x.NullableInts.Where(x => false).ToList(),
                OnlyNull = x.NullableInts.Where(x => x == null).ToList(),
            }),
            assertOrder: true,
            elementAsserter: (e, a) =>
            {
                AssertCollection(e.Empty, a.Empty, ordered: true);
                AssertCollection(e.OnlyNull, a.OnlyNull, ordered: true);
            });

    [Fact]
    public virtual Task Project_multiple_collections()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().OrderBy(x => x.Id).Select(x => new
            {
                Ints = x.Ints.ToList(),
                OrderedInts = x.Ints.OrderByDescending(xx => xx).ToList(),
                FilteredDateTimes = x.DateTimes.Where(xx => xx.Day != 1).ToList(),
                FilteredDateTimes2 = x.DateTimes.Where(xx => xx > new DateTime(2000, 1, 1)).ToList()
            }),
            elementAsserter: (e, a) =>
            {
                AssertCollection(e.Ints, a.Ints, ordered: true);
                AssertCollection(e.OrderedInts, a.OrderedInts, ordered: true);
                AssertCollection(e.FilteredDateTimes, a.FilteredDateTimes, elementSorter: ee => ee);
                AssertCollection(e.FilteredDateTimes2, a.FilteredDateTimes2, elementSorter: ee => ee);
            },
            assertOrder: true);

    [Fact]
    public virtual Task Project_primitive_collections_element()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Where(x => x.Id < 4).OrderBy(x => x.Id).Select(x
                => new
                {
                    Indexer = x.Ints[0],
                    EnumerableElementAt = x.DateTimes.ElementAt(0),
                    QueryableElementAt = x.Strings.AsQueryable().ElementAt(1)
                }),
            elementAsserter: (e, a) =>
            {
                AssertEqual(e.Indexer, a.Indexer);
                AssertEqual(e.EnumerableElementAt, a.EnumerableElementAt);
                AssertEqual(e.QueryableElementAt, a.QueryableElementAt);
            },
            assertOrder: true);

    [Fact]
    public virtual Task Project_inline_collection()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>().Select(x => new[] { x.String, "foo" }),
            elementAsserter: (e, a) => AssertCollection(e, a, ordered: true),
            assertOrder: true);

    [Fact]
    public virtual Task Project_inline_collection_with_Union()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>()
                .Select(x => new
                {
                    x.Id,
                    Values = new[] { x.String }
                        .Union(ss.Set<PrimitiveCollectionsEntity>().OrderBy(xx => xx.Id).Select(xx => xx.String)).ToList()
                })
                .OrderBy(x => x.Id),
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.Id, a.Id);
                AssertCollection(e.Values, a.Values, ordered: false);
            },
            assertOrder: true);

    [Fact]
    public virtual Task Project_inline_collection_with_Concat()
        => AssertQuery(
            ss => ss.Set<PrimitiveCollectionsEntity>()
                .Select(x => new
                {
                    x.Id,
                    Values = new[] { x.String }
                        .Concat(ss.Set<PrimitiveCollectionsEntity>().OrderBy(xx => xx.Id).Select(xx => xx.String)).ToList()
                })
                .OrderBy(x => x.Id),
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.Id, a.Id);
                AssertCollection(e.Values, a.Values, ordered: false);
            },
            assertOrder: true);

    [Fact] // #32208, #32215
    public virtual Task Nested_contains_with_Lists_and_no_inferred_type_mapping()
    {
        var ints = new List<int>
        {
            1,
            2,
            3
        };
        var strings = new List<string>
        {
            "one",
            "two",
            "three"
        };

        // Note that in this query, the outer Contains really has no type mapping, neither for its source (collection parameter), nor
        // for its item (the conditional expression returns constants). The default type mapping must be applied.
        return AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(e => strings.Contains(ints.Contains(e.Int) ? "one" : "two")));
    }

    [Fact] // #32208, #32215
    public virtual Task Nested_contains_with_arrays_and_no_inferred_type_mapping()
    {
        var ints = new[] { 1, 2, 3 };
        var strings = new[] { "one", "two", "three" };

        // Note that in this query, the outer Contains really has no type mapping, neither for its source (collection parameter), nor
        // for its item (the conditional expression returns constants). The default type mapping must be applied.
        return AssertQuery(ss => ss.Set<PrimitiveCollectionsEntity>().Where(e => strings.Contains(ints.Contains(e.Int) ? "one" : "two")));
    }

    [Fact]
    public virtual async Task Project_collection_from_entity_type_with_owned()
    {
        var contextFactory = await InitializeNonSharedTest<TestContext>(
            onModelCreating: mb => mb.Entity<TestEntityWithOwned>(b =>
            {
                b.Property(b => b.Id).ValueGeneratedNever();
                b.OwnsOne(b => b.Owned);
            }),
            seed: context =>
            {
                context.AddRange(
                    new TestEntityWithOwned
                    {
                        Id = 1,
                        Ints = [1, 2],
                        Owned = new Owned { Foo = 0 }
                    },
                    new TestEntityWithOwned
                    {
                        Id = 2,
                        Ints = [3, 4],
                        Owned = new Owned { Foo = 1 }
                    });
                return context.SaveChangesAsync();
            });

        await using var context = contextFactory.CreateDbContext();

        var results = await context.Set<TestEntityWithOwned>().Select(t => t.Ints).ToListAsync();
        Assert.Contains(results, r => r?.SequenceEqual([1, 2]) ?? false);
        Assert.Contains(results, r => r?.SequenceEqual([3, 4]) ?? false);
    }

    [Fact] // #37478
    public virtual async Task Subquery_over_primitive_collection_on_inheritance_derived_type()
    {
        var contextFactory = await InitializeNonSharedTest<TestContext>(
            onModelCreating: mb =>
            {
                mb.Entity<BaseType>();
                mb.Entity<SubType>();
            });

        await using var context = contextFactory.CreateDbContext();

        _ = await context.Set<BaseType>()
            .Where(x => ((SubType)x).Ints.Any())
            .ToListAsync();
    }

    [Fact]
    public virtual Task Values_of_enum_casted_to_underlying_value()
        => AssertQuery(ss
            => ss.Set<PrimitiveCollectionsEntity>().Where(x => Enum.GetValues<MyEnum>().Cast<int>().Count(y => y == x.Int) > 0));

    public abstract class PrimitiveCollectionsQueryFixtureBase : QueryFixtureBase<PrimitiveCollectionsContext>
    {
        private PrimitiveCollectionsData? _expectedData;

        protected override string StoreName
            => "PrimitiveCollectionsTest";

        protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
            => modelBuilder.Entity<PrimitiveCollectionsEntity>(b =>
            {
                b.Property(e => e.Id).ValueGeneratedNever();
                b.Property(e => e.WrappedId).HasConversion<WrappedIdConverter>();
                b.Property(e => e.NullableWrappedId).HasConversion<WrappedIdConverter>();
                b.Property(e => e.NullableWrappedIdWithNullableComparer).HasConversion<NullableWrappedIdConverter>();
            });

        protected class WrappedIdConverter() : ValueConverter<WrappedId, int>(v => v.Value, v => new WrappedId(v));

        // Note that value comparers over nullable value types are not a good idea, unless the comparer is handling nulls itself.
        protected class NullableWrappedIdConverter() : ValueConverter<WrappedId?, int?>(
            id => id == null ? null : id.Value.Value,
            value => value == null ? null : new WrappedId(value.Value));

        protected override Task SeedAsync(PrimitiveCollectionsContext context)
        {
            context.AddRange(new PrimitiveCollectionsData().PrimitiveArrayEntities);
            return context.SaveChangesAsync();
        }

        public override ISetSource GetExpectedData()
            => _expectedData ??= new PrimitiveCollectionsData();

        public override IReadOnlyDictionary<Type, object> EntitySorters { get; } = new Dictionary<Type, Func<object?, object?>>
        {
            { typeof(PrimitiveCollectionsEntity), e => ((PrimitiveCollectionsEntity?)e)?.Id }
        }.ToDictionary(e => e.Key, e => (object)e.Value);

        public override IReadOnlyDictionary<Type, object> EntityAsserters { get; } = new Dictionary<Type, Action<object?, object?>>
        {
            {
                typeof(PrimitiveCollectionsEntity), (e, a) =>
                {
                    Assert.Equal(e == null, a == null);

                    if (a != null)
                    {
                        var ee = (PrimitiveCollectionsEntity)e!;
                        var aa = (PrimitiveCollectionsEntity)a;

                        Assert.Equal(ee.Id, aa.Id);
                        Assert.Equivalent(ee.Ints, aa.Ints, strict: true);
                        Assert.Equivalent(ee.Strings, aa.Strings, strict: true);
                        Assert.Equivalent(ee.DateTimes, aa.DateTimes, strict: true);
                        Assert.Equivalent(ee.Bools, aa.Bools, strict: true);
                        // TODO: Complete
                    }
                }
            }
        }.ToDictionary(e => e.Key, e => (object)e.Value);
    }

    public class PrimitiveCollectionsContext(DbContextOptions options) : PoolableDbContext(options);

    public class PrimitiveCollectionsEntity
    {
        public int Id { get; set; }

        public required string String { get; set; }
        public int Int { get; set; }
        public DateTime DateTime { get; set; }
        public bool Bool { get; set; }
        public WrappedId WrappedId { get; set; }
        public MyEnum Enum { get; set; }
        public int? NullableInt { get; set; }
        public string? NullableString { get; set; }
        public WrappedId? NullableWrappedId { get; set; }
        public WrappedId? NullableWrappedIdWithNullableComparer { get; set; }

        public required string[] Strings { get; set; }
        public required int[] Ints { get; set; }
        public required DateTime[] DateTimes { get; set; }
        public required bool[] Bools { get; set; }
        public required MyEnum[] Enums { get; set; }
        public required int?[] NullableInts { get; set; }
        public required string?[] NullableStrings { get; set; }
    }

    public readonly record struct WrappedId(int Value);

    public enum MyEnum { Value1, Value2, Value3, Value4 }

    public class PrimitiveCollectionsData : ISetSource
    {
        public IReadOnlyList<PrimitiveCollectionsEntity> PrimitiveArrayEntities { get; }

        public PrimitiveCollectionsData(PrimitiveCollectionsContext? context = null)
            => PrimitiveArrayEntities = CreatePrimitiveArrayEntities();

        public IQueryable<TEntity> Set<TEntity>()
            where TEntity : class
            => typeof(TEntity) == typeof(PrimitiveCollectionsEntity)
                ? (IQueryable<TEntity>)PrimitiveArrayEntities.AsQueryable()
                : throw new InvalidOperationException("Invalid entity type: " + typeof(TEntity));

        private static IReadOnlyList<PrimitiveCollectionsEntity> CreatePrimitiveArrayEntities()
            =>
            [
                new()
                {
                    Id = 1,
                    Int = 10,
                    String = "10",
                    DateTime = new DateTime(2020, 1, 10, 12, 30, 0, DateTimeKind.Utc),
                    Bool = true,
                    Enum = MyEnum.Value1,
                    WrappedId = new WrappedId(22),
                    NullableInt = 10,
                    NullableString = "10",
                    NullableWrappedId = new WrappedId(22),
                    NullableWrappedIdWithNullableComparer = new WrappedId(22),
                    Ints = [1, 10],
                    Strings = ["1", "10"],
                    DateTimes =
                    [
                        new DateTime(2020, 1, 1, 12, 30, 0, DateTimeKind.Utc), new DateTime(2020, 1, 10, 12, 30, 0, DateTimeKind.Utc)
                    ],
                    Bools = [true, false],
                    Enums = [MyEnum.Value1, MyEnum.Value2],
                    NullableInts = [1, 10],
                    NullableStrings = ["1", "10"],
                },
                new()
                {
                    Id = 2,
                    Int = 11,
                    String = "11",
                    DateTime = new DateTime(2020, 1, 11, 12, 30, 0, DateTimeKind.Utc),
                    Bool = false,
                    Enum = MyEnum.Value2,
                    WrappedId = new WrappedId(22),
                    NullableInt = null,
                    NullableString = null,
                    NullableWrappedId = null,
                    NullableWrappedIdWithNullableComparer = null,
                    Ints = [1, 11, 111],
                    Strings = ["1", "11", "111"],
                    DateTimes =
                    [
                        new DateTime(2020, 1, 1, 12, 30, 0, DateTimeKind.Utc),
                        new DateTime(2020, 1, 11, 12, 30, 0, DateTimeKind.Utc),
                        new DateTime(2020, 1, 31, 12, 30, 0, DateTimeKind.Utc)
                    ],
                    Bools = [false],
                    Enums = [MyEnum.Value2, MyEnum.Value3],
                    NullableInts = [1, 11, null],
                    NullableStrings = ["1", "11", null]
                },
                new()
                {
                    Id = 3,
                    Int = 20,
                    String = "20",
                    DateTime = new DateTime(2022, 1, 10, 12, 30, 0, DateTimeKind.Utc),
                    Bool = true,
                    Enum = MyEnum.Value1,
                    WrappedId = new WrappedId(22),
                    NullableInt = 20,
                    NullableString = "20",
                    NullableWrappedId = new WrappedId(22),
                    NullableWrappedIdWithNullableComparer = new WrappedId(22),
                    Ints = [1, 1, 10, 10, 10, 1, 10],
                    Strings = ["1", "10", "10", "1", "1"],
                    DateTimes =
                    [
                        new DateTime(2020, 1, 1, 12, 30, 0, DateTimeKind.Utc),
                        new DateTime(2020, 1, 10, 12, 30, 0, DateTimeKind.Utc),
                        new DateTime(2020, 1, 1, 12, 30, 0, DateTimeKind.Utc),
                        new DateTime(2020, 1, 1, 12, 30, 0, DateTimeKind.Utc),
                        new DateTime(2020, 1, 10, 12, 30, 0, DateTimeKind.Utc)
                    ],
                    Bools = [true, false],
                    Enums = [MyEnum.Value1, MyEnum.Value2],
                    NullableInts = [1, 1, 10, 10, null, 1],
                    NullableStrings = ["1", "1", "10", "10", null, "1"]
                },
                new()
                {
                    Id = 4,
                    Int = 41,
                    String = "41",
                    DateTime = new DateTime(2024, 1, 11, 12, 30, 0, DateTimeKind.Utc),
                    Bool = false,
                    Enum = MyEnum.Value2,
                    WrappedId = new WrappedId(22),
                    NullableInt = null,
                    NullableString = null,
                    NullableWrappedId = null,
                    NullableWrappedIdWithNullableComparer = null,
                    Ints = [1, 1, 111, 11, 1, 111],
                    Strings = ["1", "11", "111", "11"],
                    DateTimes =
                    [
                        new DateTime(2020, 1, 1, 12, 30, 0, DateTimeKind.Utc),
                        new DateTime(2020, 1, 11, 12, 30, 0, DateTimeKind.Utc),
                        new DateTime(2020, 1, 1, 12, 30, 0, DateTimeKind.Utc),
                        new DateTime(2020, 1, 11, 12, 30, 0, DateTimeKind.Utc),
                        new DateTime(2020, 1, 31, 12, 30, 0, DateTimeKind.Utc),
                        new DateTime(2020, 1, 1, 12, 30, 0, DateTimeKind.Utc),
                        new DateTime(2020, 1, 31, 12, 30, 0, DateTimeKind.Utc),
                        new DateTime(2020, 1, 31, 12, 30, 0, DateTimeKind.Utc)
                    ],
                    Bools = [false],
                    Enums = [MyEnum.Value2, MyEnum.Value3],
                    NullableInts = [null, null],
                    NullableStrings = [null, null],
                },
                new()
                {
                    Id = 5,
                    Int = 0,
                    String = "",
                    DateTime = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                    Bool = false,
                    Enum = MyEnum.Value1,
                    WrappedId = new WrappedId(22),
                    NullableWrappedIdWithNullableComparer = null,
                    NullableInt = null,
                    NullableString = null,
                    NullableWrappedId = null,
                    Ints = [],
                    Strings = [],
                    DateTimes = [],
                    Bools = [],
                    Enums = [],
                    NullableInts = [],
                    NullableStrings = []
                }
            ];
    }

    #region Non-shared test resources

    protected class TestContext(DbContextOptions options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<TestEntity>().Property(e => e.Id).ValueGeneratedNever();
    }

    protected class TestEntity
    {
        public int Id { get; set; }
        public int[]? Ints { get; set; }
    }

    protected class TestEntityWithList
    {
        public int Id { get; set; }
        public List<int> Ints { get; set; } = null!;
    }

    protected class TestEntityWithConvertedInts
    {
        public int Id { get; set; }
        public int[] Ints { get; set; } = null!;
    }

    private static int ClientValue(int i)
        => i;

    private class IntWrapper(int value)
    {
        public int Value { get; } = value;
    }

    private class TestEntityWithOwned
    {
        public int Id { get; set; }
        public int[]? Ints { get; set; }
        public Owned Owned { get; set; } = default!;
    }

    private class Owned
    {
        public int Foo { get; set; }
    }

    public abstract class BaseType
    {
        public int Id { get; set; }
    }

    public class SubType : BaseType
    {
        public required int[] Ints { get; set; }
    }

    #endregion
}

// Keep it outside so it does not inherit the TFixture.
internal class ReadOnlyCollectionWithContains<T>(params T[] items) : IReadOnlyCollection<T>
{
    public int Count
        => items.Length;

    public bool Contains(T item)
        => items.Contains(item);

    public IEnumerator<T> GetEnumerator()
        => items.AsEnumerable().GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator()
        => GetEnumerator();
}

internal class KeyedCollectionWithContains<TKey, TItem>(params TItem[] items) : ICollection<TItem>
{
    private readonly List<TItem> _items = [..items];

    public int Count
        => _items.Count;

    public bool IsReadOnly
        => true;

    public void Add(TItem item)
        => throw new NotSupportedException();

    public void Clear()
        => throw new NotSupportedException();

    public bool Contains(TItem item)
        => _items.Contains(item);

    public void CopyTo(TItem[] array, int arrayIndex)
        => _items.CopyTo(array, arrayIndex);

    public bool Remove(TItem item)
        => throw new NotSupportedException();

    public IEnumerator<TItem> GetEnumerator()
        => _items.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator()
        => GetEnumerator();
}
