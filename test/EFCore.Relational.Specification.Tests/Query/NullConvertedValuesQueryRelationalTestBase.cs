// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Microsoft.EntityFrameworkCore.Query;

#nullable disable

/// <summary>
///     Queries over values that are stored as null, and over nulls that are stored as values.
/// </summary>
public abstract class NullConvertedValuesQueryRelationalTestBase<TFixture>(TFixture fixture) : QueryTestBase<TFixture>(fixture)
    where TFixture : NullConvertedValuesQueryRelationalTestBase<TFixture>.NullConvertedValuesQueryFixtureBase, new()
{
    [Fact]
    public virtual Task Value_stored_as_null_equal_constant()
        => AssertQueryScalar(
            ss => ss.Set<Cat>().Where(e => e.Breed == Breed.Unknown).Select(e => e.Id));

    [Fact]
    public virtual Task Value_stored_as_null_not_equal_constant()
        => AssertQueryScalar(
            ss => ss.Set<Cat>().Where(e => e.Breed != Breed.Unknown).Select(e => e.Id));

    [Fact]
    public virtual Task Value_stored_as_null_not_equal_other_constant()
        => AssertQueryScalar(
            ss => ss.Set<Cat>().Where(e => e.Breed != Breed.Burmese).Select(e => e.Id));

    [Fact]
    public virtual Task Negated_value_stored_as_null_equal_other_constant()
        => AssertQueryScalar(
            ss => ss.Set<Cat>().Where(e => !(e.Breed == Breed.Burmese)).Select(e => e.Id));

    [Fact]
    public virtual Task Value_stored_as_null_equal_column()
        => AssertQueryScalar(
            ss => ss.Set<Cat>().Where(e => e.Breed == e.OtherBreed).Select(e => e.Id));

    [Fact]
    public virtual Task Value_stored_as_null_not_equal_column()
        => AssertQueryScalar(
            ss => ss.Set<Cat>().Where(e => e.Breed != e.OtherBreed).Select(e => e.Id));

    [Fact]
    public virtual Task Null_stored_as_value_equal_null()
        => AssertQueryScalar(
            ss => ss.Set<Cat>().Where(e => e.OwnerId == null).Select(e => e.Id));

    [Fact]
    public virtual Task Null_stored_as_value_not_equal_null()
        => AssertQueryScalar(
            ss => ss.Set<Cat>().Where(e => e.OwnerId != null).Select(e => e.Id));

    [Fact]
    public virtual Task Null_stored_as_value_HasValue()
        => AssertQueryScalar(
            ss => ss.Set<Cat>().Where(e => e.OwnerId.HasValue).Select(e => e.Id));

    [Fact]
    public virtual Task Null_stored_as_value_not_HasValue()
        => AssertQueryScalar(
            ss => ss.Set<Cat>().Where(e => !e.OwnerId.HasValue).Select(e => e.Id));

    [Fact]
    public virtual Task Null_stored_as_value_equal_column()
        => AssertQueryScalar(
            ss => ss.Set<Cat>().Where(e => e.OwnerId == e.OtherOwnerId).Select(e => e.Id));

    [Fact]
    public virtual Task Null_stored_as_value_not_equal_column()
        => AssertQueryScalar(
            ss => ss.Set<Cat>().Where(e => e.OwnerId != e.OtherOwnerId).Select(e => e.Id));

    [Fact]
    public virtual Task Null_text_stored_as_text_equal_null()
        => AssertQueryScalar(
            ss => ss.Set<Cat>().Where(e => e.Name == null).Select(e => e.Id));

    [Fact]
    public virtual Task Null_text_stored_as_text_not_equal_null()
        => AssertQueryScalar(
            ss => ss.Set<Cat>().Where(e => e.Name != null).Select(e => e.Id));

    [Fact]
    public virtual Task Null_text_stored_as_text_not_equal_constant()
        => AssertQueryScalar(
            ss => ss.Set<Cat>().Where(e => e.Name != "Tom").Select(e => e.Id));

    [Fact]
    public virtual Task Value_stored_as_null_in_parameter_collection()
    {
        Breed[] breeds = [Breed.Unknown, Breed.Burmese];

        return AssertQueryScalar(
            ss => ss.Set<Cat>().Where(e => breeds.Contains(e.Breed)).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Value_stored_as_null_not_in_parameter_collection()
    {
        Breed[] breeds = [Breed.Unknown, Breed.Burmese];

        return AssertQueryScalar(
            ss => ss.Set<Cat>().Where(e => !breeds.Contains(e.Breed)).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Value_stored_as_null_in_inline_collection()
        => AssertQueryScalar(
            ss => ss.Set<Cat>().Where(e => new[] { Breed.Unknown, Breed.Burmese }.Contains(e.Breed)).Select(e => e.Id));

    [Fact]
    public virtual Task Value_stored_as_null_not_in_collection_without_it()
        => AssertQueryScalar(
            ss => ss.Set<Cat>().Where(e => !new[] { Breed.Tonkinese, Breed.Burmese }.Contains(e.Breed)).Select(e => e.Id));

    [Fact]
    public virtual Task Value_stored_as_null_in_single_value_collection()
    {
        Breed[] breeds = [Breed.Unknown];

        return AssertQueryScalar(
            ss => ss.Set<Cat>().Where(e => breeds.Contains(e.Breed)).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Value_stored_as_null_in_constant_collection()
    {
        Breed[] breeds = [Breed.Unknown, Breed.Burmese];

        return AssertQueryScalar(
            ss => ss.Set<Cat>().Where(e => EF.Constant(breeds).Contains(e.Breed)).Select(e => e.Id),
            ss => ss.Set<Cat>().Where(e => breeds.Contains(e.Breed)).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Value_stored_as_null_in_single_parameter_collection()
    {
        Breed[] breeds = [Breed.Unknown, Breed.Burmese];

        return AssertQueryScalar(
            ss => ss.Set<Cat>().Where(e => EF.Parameter(breeds).Contains(e.Breed)).Select(e => e.Id),
            ss => ss.Set<Cat>().Where(e => breeds.Contains(e.Breed)).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Value_stored_as_null_not_in_single_parameter_collection()
    {
        Breed[] breeds = [Breed.Unknown, Breed.Burmese];

        return AssertQueryScalar(
            ss => ss.Set<Cat>().Where(e => !EF.Parameter(breeds).Contains(e.Breed)).Select(e => e.Id),
            ss => ss.Set<Cat>().Where(e => !breeds.Contains(e.Breed)).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Null_stored_as_value_in_parameter_collection()
    {
        int?[] ownerIds = [null, 5];

        return AssertQueryScalar(
            ss => ss.Set<Cat>().Where(e => ownerIds.Contains(e.OwnerId)).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Null_stored_as_value_not_in_parameter_collection()
    {
        int?[] ownerIds = [null, 5];

        return AssertQueryScalar(
            ss => ss.Set<Cat>().Where(e => !ownerIds.Contains(e.OwnerId)).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Null_stored_as_value_in_single_parameter_collection()
    {
        int?[] ownerIds = [null, 5];

        return AssertQueryScalar(
            ss => ss.Set<Cat>().Where(e => EF.Parameter(ownerIds).Contains(e.OwnerId)).Select(e => e.Id),
            ss => ss.Set<Cat>().Where(e => ownerIds.Contains(e.OwnerId)).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Value_stored_as_null_in_subquery()
        => AssertQueryScalar(
            ss => ss.Set<Cat>().Where(e => ss.Set<Cat>().Where(i => i.Id == 1).Select(i => i.Breed).Contains(e.Breed)).Select(e => e.Id));

    [Fact]
    public virtual Task Value_stored_as_null_not_in_subquery()
        => AssertQueryScalar(
            ss => ss.Set<Cat>().Where(e => !ss.Set<Cat>().Where(i => i.Id == 2).Select(i => i.Breed).Contains(e.Breed)).Select(e => e.Id));

    // The same query is run with values that are stored as null and as text: the SQL depends on which it is.
    [Fact]
    public virtual async Task Value_stored_as_null_equal_parameter()
    {
        foreach (var breed in new[] { Breed.Burmese, Breed.Unknown, Breed.Burmese })
        {
            await AssertQueryScalar(ss => ss.Set<Cat>().Where(e => e.Breed == breed).Select(e => e.Id));
        }
    }

    [Fact]
    public virtual async Task Value_stored_as_null_not_equal_parameter()
    {
        foreach (var breed in new[] { Breed.Burmese, Breed.Unknown, Breed.Burmese })
        {
            await AssertQueryScalar(ss => ss.Set<Cat>().Where(e => e.Breed != breed).Select(e => e.Id));
        }
    }

    [Fact]
    public virtual async Task Null_stored_as_value_equal_parameter()
    {
        foreach (var ownerId in new int?[] { 5, null, 5 })
        {
            await AssertQueryScalar(ss => ss.Set<Cat>().Where(e => e.OwnerId == ownerId).Select(e => e.Id));
        }
    }

    [Fact]
    public virtual async Task Null_stored_as_value_not_equal_parameter()
    {
        foreach (var ownerId in new int?[] { 5, null, 5 })
        {
            await AssertQueryScalar(ss => ss.Set<Cat>().Where(e => e.OwnerId != ownerId).Select(e => e.Id));
        }
    }

    [Fact]
    public virtual Task Value_stored_as_null_with_forced_constant()
    {
        var breed = Breed.Unknown;

        return AssertQueryScalar(
            ss => ss.Set<Cat>().Where(e => e.Breed == EF.Constant(breed)).Select(e => e.Id),
            ss => ss.Set<Cat>().Where(e => e.Breed == breed).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Join_on_value_stored_as_null()
        => AssertQuery(
            ss => ss.Set<Cat>().Join(ss.Set<Cat>(), o => o.Breed, i => i.Breed, (o, i) => new { Outer = o.Id, Inner = i.Id }),
            elementSorter: e => (e.Outer, e.Inner));

    // Cats without an owner don't have the same owner, whatever is stored for them.
    [Fact]
    public virtual Task Join_on_null_stored_as_value()
        => AssertQuery(
            ss => ss.Set<Cat>().Join(ss.Set<Cat>(), o => o.OwnerId, i => i.OtherOwnerId, (o, i) => new { Outer = o.Id, Inner = i.Id }),
            elementSorter: e => (e.Outer, e.Inner));

    [Fact]
    public virtual Task Join_on_null_text_stored_as_text()
        => AssertQuery(
            ss => ss.Set<Cat>().Join(ss.Set<Cat>(), o => o.Name, i => i.Name, (o, i) => new { Outer = o.Id, Inner = i.Id }),
            elementSorter: e => (e.Outer, e.Inner));

    [Fact]
    public virtual Task Value_stored_as_null_equal_element_of_parameter_collection()
    {
        Breed[] breeds = [Breed.Unknown, Breed.Burmese];

        return AssertQueryScalar(ss => ss.Set<Cat>().Where(e => breeds.Count(b => b == e.Breed) == 1).Select(e => e.Id));
    }

    // A cat without a next one has no owner id either, whatever is stored for a cat that has none.
    [Fact]
    public virtual Task Null_stored_as_value_of_optional_entity_equal_null()
        => AssertQueryScalar(
            ss => from e in ss.Set<Cat>()
                  join n in ss.Set<Cat>() on e.Id + 1 equals n.Id into next
                  from n in next.DefaultIfEmpty()
                  where n.OwnerId == null
                  select e.Id,
            ss => from e in ss.Set<Cat>()
                  join n in ss.Set<Cat>() on e.Id + 1 equals n.Id into next
                  from n in next.DefaultIfEmpty()
                  where n == null || n.OwnerId == null
                  select e.Id);

    [Fact]
    public virtual Task Null_stored_as_value_of_optional_entity_not_equal_null()
        => AssertQueryScalar(
            ss => from e in ss.Set<Cat>()
                  join n in ss.Set<Cat>() on e.Id + 1 equals n.Id into next
                  from n in next.DefaultIfEmpty()
                  where n.OwnerId != null
                  select e.Id,
            ss => from e in ss.Set<Cat>()
                  join n in ss.Set<Cat>() on e.Id + 1 equals n.Id into next
                  from n in next.DefaultIfEmpty()
                  where n != null && n.OwnerId != null
                  select e.Id);

    [Fact]
    public virtual Task Null_stored_as_value_of_optional_entity_in_collection()
    {
        int?[] ownerIds = [null, 5];

        return AssertQueryScalar(
            ss => from e in ss.Set<Cat>()
                  join n in ss.Set<Cat>() on e.Id + 1 equals n.Id into next
                  from n in next.DefaultIfEmpty()
                  where ownerIds.Contains(n.OwnerId)
                  select e.Id,
            ss => from e in ss.Set<Cat>()
                  join n in ss.Set<Cat>() on e.Id + 1 equals n.Id into next
                  from n in next.DefaultIfEmpty()
                  where ownerIds.Contains(n == null ? null : n.OwnerId)
                  select e.Id);
    }

    // No owner is stored as -1, which is not the default value of the type.
    [Fact]
    public virtual Task Select_null_stored_as_value_of_optional_entity()
        => AssertQuery(
            ss => from e in ss.Set<Cat>()
                  join n in ss.Set<Cat>() on e.Id + 1 equals n.Id into next
                  from n in next.DefaultIfEmpty()
                  orderby e.Id
                  select new { e.Id, n.VetId },
            ss => from e in ss.Set<Cat>()
                  join n in ss.Set<Cat>() on e.Id + 1 equals n.Id into next
                  from n in next.DefaultIfEmpty()
                  orderby e.Id
                  select new { e.Id, VetId = n == null ? null : n.VetId },
            assertOrder: true);

    [Fact]
    public virtual Task Select_value_stored_as_null()
        => AssertQueryScalar(ss => ss.Set<Cat>().OrderBy(e => e.Id).Select(e => e.Breed), assertOrder: true);

    [Fact]
    public virtual Task Select_null_stored_as_value()
        => AssertQuery(ss => ss.Set<Cat>().OrderBy(e => e.Id).Select(e => new { e.OwnerId }), assertOrder: true);

    [Fact]
    public virtual Task Select_comparison_with_null_stored_as_value()
        => AssertQueryScalar(ss => ss.Set<Cat>().OrderBy(e => e.Id).Select(e => e.OwnerId == null), assertOrder: true);

    [Fact]
    public virtual Task Select_comparison_with_value_stored_as_null()
        => AssertQueryScalar(ss => ss.Set<Cat>().OrderBy(e => e.Id).Select(e => e.Breed == Breed.Unknown), assertOrder: true);

    [Fact]
    public virtual Task Select_entity()
        => AssertQuery(ss => ss.Set<Cat>());

    [Fact]
    public virtual Task GroupBy_value_stored_as_null()
        => AssertQuery(
            ss => ss.Set<Cat>().GroupBy(e => e.Breed).Select(g => new { g.Key, Count = g.Count() }),
            elementSorter: e => e.Key);

    [Fact]
    public virtual Task Json_value_stored_as_null_equal_constant()
        => AssertQueryScalar(ss => ss.Set<Cat>().Where(e => e.Details.Breed == Breed.Unknown).Select(e => e.Id));

    [Fact]
    public virtual Task Json_value_stored_as_null_not_equal_constant()
        => AssertQueryScalar(ss => ss.Set<Cat>().Where(e => e.Details.Breed != Breed.Burmese).Select(e => e.Id));

    [Fact]
    public virtual Task Json_null_stored_as_value_equal_null()
        => AssertQueryScalar(ss => ss.Set<Cat>().Where(e => e.Details.OwnerId == null).Select(e => e.Id));

    [Fact]
    public virtual Task Select_json_value_stored_as_null()
        => AssertQueryScalar(ss => ss.Set<Cat>().OrderBy(e => e.Id).Select(e => e.Details.Breed), assertOrder: true);

    public abstract class NullConvertedValuesQueryFixtureBase : QueryFixtureBase<PoolableDbContext>
    {
        private CatData _expectedData;

        protected override string StoreName
            => "NullConvertedValuesQueryTest";

        protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
            => modelBuilder.Entity<Cat>(
                b =>
                {
                    b.Property(e => e.Id).ValueGeneratedNever();
                    b.Property(e => e.Breed).HasConversion<UnknownBreedToNullConverter>();
                    b.Property(e => e.OtherBreed).HasConversion<UnknownBreedToNullConverter>();
                    b.Property(e => e.OwnerId).HasConversion<NullToZeroConverter>();
                    b.Property(e => e.OtherOwnerId).HasConversion<NullToZeroConverter>();
                    b.Property(e => e.VetId).HasConversion<NullToMinusOneConverter>();
                    b.Property(e => e.Name).HasConversion<NullToTextConverter>();
                    b.ComplexProperty(
                        e => e.Details, c =>
                        {
                            c.ToJson();
                            c.Property(d => d.Breed).HasConversion<UnknownBreedToNullConverter>();
                            c.Property(d => d.OwnerId).HasConversion<NullToZeroConverter>();
                        });
                });

        protected override Task SeedAsync(PoolableDbContext context)
        {
            context.AddRange(new CatData().Cats);
            return context.SaveChangesAsync();
        }

        public override ISetSource GetExpectedData()
            => _expectedData ??= new CatData();

        public override IReadOnlyDictionary<Type, object> EntitySorters { get; } = new Dictionary<Type, Func<object, object>>
        {
            { typeof(Cat), e => ((Cat)e)?.Id }
        }.ToDictionary(e => e.Key, e => (object)e.Value);

        public override IReadOnlyDictionary<Type, object> EntityAsserters { get; } = new Dictionary<Type, Action<object, object>>
        {
            {
                typeof(Cat), (e, a) =>
                {
                    var (expected, actual) = ((Cat)e, (Cat)a);
                    Assert.Equal(expected.Id, actual.Id);
                    Assert.Equal(expected.Breed, actual.Breed);
                    Assert.Equal(expected.OtherBreed, actual.OtherBreed);
                    Assert.Equal(expected.OwnerId, actual.OwnerId);
                    Assert.Equal(expected.OtherOwnerId, actual.OtherOwnerId);
                    Assert.Equal(expected.VetId, actual.VetId);
                    Assert.Equal(expected.Name, actual.Name);
                    Assert.Equal(expected.Details.Breed, actual.Details.Breed);
                    Assert.Equal(expected.Details.OwnerId, actual.Details.OwnerId);
                }
            }
        }.ToDictionary(e => e.Key, e => (object)e.Value);
    }

    public enum Breed
    {
        Unknown,
        Burmese,
        Tonkinese
    }

    public class Cat
    {
        public int Id { get; set; }
        public Breed Breed { get; set; }
        public Breed OtherBreed { get; set; }
        public int? OwnerId { get; set; }
        public int? OtherOwnerId { get; set; }
        public int? VetId { get; set; }
        public string Name { get; set; }
        public CatDetails Details { get; set; }
    }

    public class CatDetails
    {
        public Breed Breed { get; set; }
        public int? OwnerId { get; set; }
    }

#pragma warning disable EF1001 // Internal EF Core API usage.
    public class UnknownBreedToNullConverter() : ValueConverter<Breed, string>(
        v => v == Breed.Unknown ? null : v.ToString(),
        v => v == null ? Breed.Unknown : Enum.Parse<Breed>(v),
        convertsNulls: true);

    public class NullToZeroConverter() : ValueConverter<int?, int>(v => v ?? 0, v => v == 0 ? null : v, convertsNulls: true);

    public class NullToMinusOneConverter() : ValueConverter<int?, int>(v => v ?? -1, v => v == -1 ? null : v, convertsNulls: true);

    public class NullToTextConverter() : ValueConverter<string, string>(
        v => v ?? "<none>", v => v == "<none>" ? null : v, convertsNulls: true);
#pragma warning restore EF1001

    public class CatData : ISetSource
    {
        public IReadOnlyList<Cat> Cats { get; } =
        [
            Create(1, Breed.Unknown, Breed.Unknown, null, null, null, null),
            Create(2, Breed.Burmese, Breed.Unknown, 5, null, 0, "Tom"),
            Create(3, Breed.Tonkinese, Breed.Tonkinese, 7, 7, 3, "Mia"),
            Create(4, Breed.Unknown, Breed.Burmese, null, 5, null, null)
        ];

        public IQueryable<TEntity> Set<TEntity>()
            where TEntity : class
            => typeof(TEntity) == typeof(Cat)
                ? (IQueryable<TEntity>)Cats.AsQueryable()
                : throw new InvalidOperationException("Invalid entity type: " + typeof(TEntity));

        private static Cat Create(int id, Breed breed, Breed otherBreed, int? ownerId, int? otherOwnerId, int? vetId, string name)
            => new()
            {
                Id = id,
                Breed = breed,
                OtherBreed = otherBreed,
                OwnerId = ownerId,
                OtherOwnerId = otherOwnerId,
                VetId = vetId,
                Name = name,
                Details = new CatDetails { Breed = breed, OwnerId = ownerId }
            };
    }
}
