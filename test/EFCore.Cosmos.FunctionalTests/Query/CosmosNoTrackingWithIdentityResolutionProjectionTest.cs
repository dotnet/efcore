// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Cosmos.Internal;

namespace Microsoft.EntityFrameworkCore.Query;

public class CosmosNoTrackingWithIdentityResolutionQueryTest
    : QueryTestBase<CosmosNoTrackingWithIdentityResolutionQueryTest.ProjectionFixture>
{
    public CosmosNoTrackingWithIdentityResolutionQueryTest(ProjectionFixture fixture, ITestOutputHelper testOutputHelper)
        : base(fixture)
    {
        Fixture.TestSqlLoggerFactory.Clear();
        Fixture.TestSqlLoggerFactory.SetTestOutputHelper(testOutputHelper);
    }

    [Fact]
    public async Task Owned_reference_with_owner_key_after_owned_reference_projects_owner_key_first()
    {
        await AssertQuery(
            ss => ss.Set<Owner>()
                .Select(owner => new { owner.OwnedReference, owner.Id })
                .AsNoTrackingWithIdentityResolution(),
            elementSorter: result => result.Id,
            elementAsserter: (expected, actual) =>
            {
                Assert.Equal(expected.Id, actual.Id);
                AssertOwnedReference(expected.OwnedReference, actual.OwnedReference);
            });

        AssertSql(
            """
SELECT VALUE
{
    "Id" : c["id"],
    "OwnedReference" : c["OwnedReference"]
}
FROM root c
""");
    }

    [Fact]
    public async Task Owned_collection_with_owner_key_after_owned_collection_projects_owner_key_first()
    {
        // https://github.com/Azure/azure-cosmos-db-emulator-docker/issues/335
        CosmosTestEnvironment.SkipOnLinuxEmulator();

        await AssertQuery(
            ss => ss.Set<Owner>()
                .Select(owner => new { owner.OwnedCollection, owner.Id })
                .AsNoTrackingWithIdentityResolution(),
            elementSorter: result => result.Id,
            elementAsserter: (expected, actual) =>
            {
                Assert.Equal(expected.Id, actual.Id);
                AssertOwnedCollection(expected.OwnedCollection, actual.OwnedCollection);
            });

        AssertSql(
            """
SELECT c["id"], c["OwnedCollection"]
FROM root c
""");
    }

    [Fact]
    public async Task Owned_reference_without_owner_key_is_not_tracked()
    {
        await AssertQuery(
            ss => ss.Set<Owner>()
                .Select(owner => owner.OwnedReference)
                .AsNoTrackingWithIdentityResolution(),
            elementSorter: result => result.Id,
            elementAsserter: AssertOwnedReference);
    }

    [Fact]
    public void Owned_reference_without_owner_key_throws_configurable_warning_by_default()
    {
        using var context = CreateContext();

        var exception = Assert.Throws<InvalidOperationException>(
            () => context.Owners.Select(owner => owner.OwnedReference).AsTracking().ToQueryString());

        Assert.Equal(
            CoreStrings.WarningAsErrorTemplate(
                CoreEventId.OwnedEntitiesWithoutOwnerWarning,
                CoreStrings.OwnedEntitiesCannotBeTrackedWithoutTheirOwner,
                "CoreEventId.OwnedEntitiesWithoutOwnerWarning"),
            exception.Message);
    }

    [Fact]
    public async Task Owned_collection_without_owner_key_is_not_tracked()
    {
        await AssertQuery(
            ss => ss.Set<Owner>()
                .Select(owner => owner.OwnedCollection)
                .AsNoTrackingWithIdentityResolution(),
            elementSorter: result => result.First().Id,
            elementAsserter: (expected, actual) => AssertOwnedCollection(expected, actual));
    }

    [Fact]
    public async Task SelectMany_owned_collection_without_owner_key_is_not_tracked()
    {
        await AssertQuery(
            ss => ss.Set<Owner>()
                .SelectMany(owner => owner.OwnedCollection)
                .AsNoTrackingWithIdentityResolution(),
            elementSorter: result => result.Id,
            elementAsserter: (expected, actual) =>
            {
                Assert.Equal(expected.Id, actual.Id);
                Assert.Equal(expected.Name, actual.Name);
            });
    }

    [Fact]
    public void SelectMany_owned_collection_with_owner_key_throws()
    {
        using var context = CreateContext();

        var exception = Assert.Throws<InvalidOperationException>(() => Translate(
            context,
            context.Owners
                .SelectMany(e => e.OwnedCollection.Select(o => new { e.Id, o }))
                .AsNoTrackingWithIdentityResolution()));

        Assert.Equal(CosmosStrings.ComplexProjectionInSubqueryNotSupported, exception.Message);
    }

    [Fact]
    public async Task Root_entity_projection_with_owned_reference_resolves_identity()
    {
        await AssertQuery(
            ss => ss.Set<Owner>()
                .Select(owner => new { owner.OwnedReference, Owner = owner })
                .AsNoTrackingWithIdentityResolution(),
            elementSorter: result => result.Owner.Id,
            elementAsserter: (expected, actual) =>
            {
                AssertOwner(expected.Owner, actual.Owner);
                Assert.Same(actual.Owner.OwnedReference, actual.OwnedReference);
            });

        AssertSql(
            """
SELECT c AS Owner
FROM root c
""");
    }

    private ValidationContext CreateContext()
        => Fixture.CreateContext();

    public class NonSharedModel(NonSharedFixture fixture) : NonSharedModelTestBase(fixture), IClassFixture<NonSharedFixture>
    {
        protected override string NonSharedStoreName
            => nameof(CosmosNoTrackingWithIdentityResolutionQueryTest) + nameof(NonSharedModel);

        protected override ITestStoreFactory NonSharedTestStoreFactory
            => CosmosTestStoreFactory.Instance;

        [Theory]
        [InlineData(QueryTrackingBehavior.TrackAll, false)]
        [InlineData(QueryTrackingBehavior.TrackAll, true)]
        [InlineData(QueryTrackingBehavior.NoTrackingWithIdentityResolution, false)]
        [InlineData(QueryTrackingBehavior.NoTrackingWithIdentityResolution, true)]
        public async Task Double_owned_reference_with_owner_key(QueryTrackingBehavior trackingBehavior, bool projectKey)
        {
            var contextFactory = await InitializeNonSharedTest<ValidationContext>(
                onConfiguring: options => options.ConfigureWarnings(w => w.Ignore(CoreEventId.OwnedEntitiesWithoutOwnerWarning)));

            await using (var context = contextFactory.CreateDbContext())
            {
                for (var i = 0; i < 2; i++)
                {
                    context.Add(
                        new Owner
                        {
                            Id = Guid.NewGuid(),
                            Name = "Owner" + i,
                            OwnedReference = new OwnedReference { Id = Guid.NewGuid(), Name = "OwnedReference" }
                        });
                }

                await context.SaveChangesAsync();
            }

            await using (var context = contextFactory.CreateDbContext())
            {
                var owners = context.Owners.AsTracking(trackingBehavior);
                var query = projectKey
                    ? owners.Select(owner => new
                    {
                        first = owner.OwnedReference,
                        second = owner.OwnedReference,
                        owner.Id
                    })
                    : owners.Select(owner => new
                    {
                        first = owner.OwnedReference,
                        second = owner.OwnedReference,
                        Id = Guid.Empty
                    });
                var results = await query.ToListAsync();

                Assert.Equal(2, results.Count);

                for (var i = 0; i < results.Count; i++)
                {
                    var result = results[i];
                    AssertOwnedReference(result.first, result.second);
                    if (projectKey && trackingBehavior == QueryTrackingBehavior.NoTrackingWithIdentityResolution)
                    {
                        Assert.Same(result.first, result.second);
                    }
                    else
                    {
                        Assert.NotSame(result.first, result.second);
                    }

                    if (i > 0)
                    {
                        var otherResult = results[i - 1];
                        Assert.NotSame(otherResult.first, result.first);
                    }
                }

                Assert.Empty(context.ChangeTracker.Entries());
            }
        }

        [Fact]
        public async Task Owned_collection_with_projected_key_resolves_duplicates()
        {
            // https://github.com/Azure/azure-cosmos-db-emulator-docker/issues/335
            CosmosTestEnvironment.SkipOnLinuxEmulator();

            var contextFactory = await InitializeNonSharedTest<ValidationContext>();

            await using (var context = contextFactory.CreateDbContext())
            {
                for (var i = 0; i < 2; i++)
                {
                    var ownedCollectionElement = new OwnedCollectionElement { Id = Guid.NewGuid(), Name = "OwnedCollection" };
                    var owner = new Owner
                    {
                        Id = Guid.NewGuid(),
                        Name = "Owner" + i,
                        OwnedCollection =
                        [
                            ownedCollectionElement,
                            ownedCollectionElement
                        ]
                    };
                    context.Add(owner);
                }

                await context.SaveChangesAsync();
            }

            await using (var context = contextFactory.CreateDbContext())
            {
                var results = await context.Owners.Select(x => new { x.Id, x.OwnedCollection })
                    .AsNoTrackingWithIdentityResolution()
                    .ToListAsync();

                Assert.Equal(2, results.Count);
                for (var i = 0; i < results.Count; i++)
                {
                    var result = results[i];
                    Assert.Equal(2, result.OwnedCollection.Count);
                    Assert.Same(result.OwnedCollection[0], result.OwnedCollection[1]);
                    Assert.Equal(result.OwnedCollection[0].Id, result.OwnedCollection[1].Id);
                    if (i > 0)
                    {
                        var otherResult = results[i - 1];
                        Assert.NotSame(otherResult.OwnedCollection[0], result.OwnedCollection[0]);
                        Assert.NotSame(otherResult.OwnedCollection[1], result.OwnedCollection[1]);
                    }
                }
            }
        }

        [Fact]
        public async Task Owned_collection_concat_with_projected_key_resolves_duplicates()
        {
            // https://github.com/Azure/azure-cosmos-db-emulator-docker/issues/335
            CosmosTestEnvironment.SkipOnLinuxEmulator();

            var contextFactory = await InitializeNonSharedTest<ValidationContext>();

            await using (var context = contextFactory.CreateDbContext())
            {
                for (var i = 0; i < 2; i++)
                {
                    var owner = new Owner
                    {
                        Id = Guid.NewGuid(),
                        Name = "Owner" + i,
                        OwnedCollection =
                        [
                            new OwnedCollectionElement { Id = Guid.NewGuid(), Name = "OwnedCollection1" },
                            new OwnedCollectionElement { Id = Guid.NewGuid(), Name = "OwnedCollection2" }
                        ]
                    };
                    context.Add(owner);
                }

                await context.SaveChangesAsync();
            }

            await using (var context = contextFactory.CreateDbContext())
            {
                var results = await context.Owners
                    .Select(x => new { x.Id, OwnedCollection = x.OwnedCollection.Concat(x.OwnedCollection).ToList() })
                    .AsNoTrackingWithIdentityResolution()
                    .ToListAsync();

                Assert.Equal(2, results.Count);

                for (var i = 0; i < results.Count; i++)
                {
                    var result = results[i];
                    Assert.Equal(4, result.OwnedCollection.Count);
                    for (var j = 0; j < result.OwnedCollection.Count / 2; j++)
                    {
                        Assert.Same(result.OwnedCollection[j], result.OwnedCollection[j + 2]);
                        Assert.Equal(result.OwnedCollection[j].Id, result.OwnedCollection[j + 2].Id);
                        if (j > 0)
                        {
                            Assert.NotSame(result.OwnedCollection[j], result.OwnedCollection[j - 1]);
                        }
                    }
                }
            }
        }

        [Fact]
        public async Task Duplicate_owned_collection_reuses_materialized_collection()
        {
            // https://github.com/Azure/azure-cosmos-db-emulator-docker/issues/335
            CosmosTestEnvironment.SkipOnLinuxEmulator();

            var contextFactory = await InitializeNonSharedTest<ValidationContext>();

            await using (var context = contextFactory.CreateDbContext())
            {
                for (var i = 0; i < 2; i++)
                {
                    var owner = new Owner
                    {
                        Id = Guid.NewGuid(),
                        Name = "Owner" + i,
                        OwnedCollection =
                        [
                            new OwnedCollectionElement { Id = Guid.NewGuid(), Name = "OwnedCollection1" },
                            new OwnedCollectionElement { Id = Guid.NewGuid(), Name = "OwnedCollection2" }
                        ]
                    };
                    context.Add(owner);
                }

                await context.SaveChangesAsync();
            }

            await using (var context = contextFactory.CreateDbContext())
            {
                var results = await context.Owners
                    .Select(x => new
                    {
                        x.Id,
                        First = x.OwnedCollection,
                        Second = x.OwnedCollection
                    })
                    .AsNoTrackingWithIdentityResolution()
                    .ToListAsync();

                Assert.Equal(2, results.Count);

                for (var i = 0; i < results.Count; i++)
                {
                    var result = results[i];
                    Assert.Equal(result.First.Count, result.Second.Count);
                    for (var j = 0; j < result.First.Count; j++)
                    {
                        Assert.Same(result.First[j], result.Second[j]);
                    }

                    if (i > 0)
                    {
                        var otherResult = results[i - 1];
                        for (var j = 0; j < result.First.Count; j++)
                        {
                            Assert.NotSame(otherResult.First[j], result.First[j]);
                            Assert.NotSame(otherResult.Second[j], result.Second[j]);
                        }
                    }
                }
            }
        }

        [Theory]
        [InlineData(false, false, QueryTrackingBehavior.NoTrackingWithIdentityResolution)]
        [InlineData(false, true, QueryTrackingBehavior.NoTrackingWithIdentityResolution)]
        [InlineData(true, false, QueryTrackingBehavior.NoTrackingWithIdentityResolution)]
        [InlineData(true, true, QueryTrackingBehavior.NoTrackingWithIdentityResolution)]
        [InlineData(false, true, QueryTrackingBehavior.TrackAll)]
        [InlineData(true, true, QueryTrackingBehavior.TrackAll)]
        public async Task Overlapping_ordinal_owned_collections_resolve_only_preserved_positions(
            bool skip,
            bool projectOwner,
            QueryTrackingBehavior trackingBehavior)
        {
            // https://github.com/Azure/azure-cosmos-db-emulator-docker/issues/335
            CosmosTestEnvironment.SkipOnLinuxEmulator();

            var contextFactory = await InitializeNonSharedTest<ValidationContext>(
                onConfiguring: options => options.ConfigureWarnings(w => w.Throw(CoreEventId.OwnedEntitiesWithoutOwnerWarning)),
                seed: async context =>
                {
                    for (var i = 0; i < 2; i++)
                    {
                        context.Add(new Owner
                        {
                            OrdinalOwnedCollection =
                            [
                                new() { Name = "First" },
                                new() { Name = "Second" }
                            ]
                        });
                    }

                    await context.SaveChangesAsync();
                });

            using var context = contextFactory.CreateDbContext();
            var owners = context.Owners.AsTracking(trackingBehavior);
            var query = skip
                ? owners.Select(owner => new
                {
                    owner.Id,
                    All = owner.OrdinalOwnedCollection,
                    Window = owner.OrdinalOwnedCollection.Skip(1).ToList(),
                    Owner = owner
                })
                : owners.Select(owner => new
                {
                    owner.Id,
                    All = owner.OrdinalOwnedCollection,
                    Window = owner.OrdinalOwnedCollection.Take(1).ToList(),
                    Owner = owner
                });
            if (!projectOwner)
            {
                query = query.Select(result => new { result.Id, result.All, result.Window, Owner = (Owner)null! });
            }

            var results = await query.ToListAsync();

            Assert.Equal(2, results.Count);
            foreach (var result in results)
            {
                Assert.Equal(new[] { "First", "Second" }, result.All.Select(item => item.Name));
                if (projectOwner)
                {
                    Assert.Same(result.Owner.OrdinalOwnedCollection, result.All);
                }

                var item = Assert.Single(result.Window);
                Assert.Equal(skip ? "Second" : "First", item.Name);
                if (skip || trackingBehavior == QueryTrackingBehavior.TrackAll)
                {
                    Assert.NotSame(result.All[skip ? 1 : 0], item);
                }
                else
                {
                    Assert.Same(result.All[0], item);
                }

                if (trackingBehavior == QueryTrackingBehavior.TrackAll)
                {
                    Assert.Equal(EntityState.Unchanged, context.Entry(result.Owner).State);
                    Assert.Equal(EntityState.Detached, context.Entry(item).State);
                }
            }

            Assert.NotSame(results[0].All[0], results[1].All[0]);
            if (trackingBehavior == QueryTrackingBehavior.NoTrackingWithIdentityResolution)
            {
                Assert.Empty(context.ChangeTracker.Entries());
            }
        }

        [Fact(Skip = "Fails on main, and also: #37954")]
        public async Task Ordinal_owned_collection_concat_returns_same()
        {
            var contextFactory = await InitializeNonSharedTest<ValidationContext>();

            await using (var context = contextFactory.CreateDbContext())
            {
                for (var i = 0; i < 2; i++)
                {
                    var owner = new Owner
                    {
                        Id = Guid.NewGuid(),
                        Name = "Owner" + i,
                        OrdinalOwnedCollection =
                        [
                            new OrdinalOwnedCollectionElement { Name = "OrdinalOwnedCollection1" },
                            new OrdinalOwnedCollectionElement { Name = "OrdinalOwnedCollection2" }
                        ]
                    };
                    context.Add(owner);
                }

                await context.SaveChangesAsync();
            }

            await using (var context = contextFactory.CreateDbContext())
            {
                var results = await context.Owners
                    .Select(x => new { x.Id, OrdinalOwnedCollection = x.OrdinalOwnedCollection.Concat(x.OrdinalOwnedCollection).ToList() })
                    .AsNoTrackingWithIdentityResolution()
                    .ToListAsync();

                Assert.Equal(2, results.Count);

                for (var i = 0; i < results.Count; i++)
                {
                    var result = results[i];
                    Assert.Equal(4, result.OrdinalOwnedCollection.Count);
                    for (var j = 0; j < result.OrdinalOwnedCollection.Count / 2; j++)
                    {
                        Assert.Same(result.OrdinalOwnedCollection[j], result.OrdinalOwnedCollection[j + 2]);
                        if (j > 0)
                        {
                            Assert.NotSame(result.OrdinalOwnedCollection[j], result.OrdinalOwnedCollection[j - 1]);
                        }
                    }
                }
            }
        }

        [Fact]
        public async Task Duplicate_ordinal_owned_collection_reuses_materialized_collection()
        {
            // https://github.com/Azure/azure-cosmos-db-emulator-docker/issues/335
            CosmosTestEnvironment.SkipOnLinuxEmulator();

            var contextFactory = await InitializeNonSharedTest<ValidationContext>();

            await using (var context = contextFactory.CreateDbContext())
            {
                for (var i = 0; i < 2; i++)
                {
                    var owner = new Owner
                    {
                        Id = Guid.NewGuid(),
                        Name = "Owner" + i,
                        OrdinalOwnedCollection =
                        [
                            new OrdinalOwnedCollectionElement { Name = "OrdinalOwnedCollection1" },
                            new OrdinalOwnedCollectionElement { Name = "OrdinalOwnedCollection2" }
                        ]
                    };
                    context.Add(owner);
                }

                await context.SaveChangesAsync();
            }

            await using (var context = contextFactory.CreateDbContext())
            {
                var results = await context.Owners
                    .Select(x => new
                    {
                        x.Id,
                        First = x.OrdinalOwnedCollection,
                        Second = x.OrdinalOwnedCollection
                    })
                    .AsNoTrackingWithIdentityResolution()
                    .ToListAsync();

                Assert.Equal(2, results.Count);

                for (var i = 0; i < results.Count; i++)
                {
                    var result = results[i];
                    Assert.Equal(result.First.Count, result.Second.Count);
                    for (var j = 0; j < result.First.Count; j++)
                    {
                        Assert.Same(result.First[j], result.Second[j]);
                    }

                    if (i > 0)
                    {
                        var otherResult = results[i - 1];
                        for (var j = 0; j < result.First.Count; j++)
                        {
                            Assert.NotSame(otherResult.First[j], result.First[j]);
                            Assert.NotSame(otherResult.Second[j], result.Second[j]);
                        }
                    }
                }
            }
        }
    }

    private void AssertSql(params string[] expected)
        => Fixture.TestSqlLoggerFactory.AssertBaseline(expected);

    private static void AssertOwner(Owner expected, Owner actual)
    {
        Assert.Equal(expected.Id, actual.Id);
        Assert.Equal(expected.Name, actual.Name);
        AssertOwnedReference(expected.OwnedReference, actual.OwnedReference);
        AssertOwnedCollection(expected.OwnedCollection, actual.OwnedCollection);
        Assert.Equal(expected.ComplexReference.Name, actual.ComplexReference.Name);
        AssertComplexCollection(expected.ComplexCollection, actual.ComplexCollection);
    }

    private static void AssertOwnedReference(OwnedReference expected, OwnedReference actual)
    {
        Assert.Equal(expected.Id, actual.Id);
        Assert.Equal(expected.Name, actual.Name);
    }

    private static void AssertOwnedCollection(IEnumerable<OwnedCollectionElement> expected, IEnumerable<OwnedCollectionElement> actual)
        => Assert.Collection(
            actual,
            expected.ToList().Select<OwnedCollectionElement, Action<OwnedCollectionElement>>(expectedElement => actualElement =>
            {
                Assert.Equal(expectedElement.Id, actualElement.Id);
                Assert.Equal(expectedElement.Name, actualElement.Name);
            }).ToArray());

    private static void AssertComplexCollection(
        IEnumerable<ComplexCollectionElement> expected,
        IEnumerable<ComplexCollectionElement> actual)
        => Assert.Collection(
            actual,
            expected.ToList().Select<ComplexCollectionElement, Action<ComplexCollectionElement>>(expectedElement
                => actualElement => Assert.Equal(expectedElement.Name, actualElement.Name)).ToArray());

    private static ShapedQueryExpression Translate<T>(ValidationContext context, IQueryable<T> query)
    {
        var queryCompilationContext = context.GetService<IQueryCompilationContextFactory>().Create(async: false);
        var preprocessedQuery = context.GetService<IQueryTranslationPreprocessorFactory>()
            .Create(queryCompilationContext)
            .Process(query.Expression);

        var translatedQuery = context.GetService<IQueryableMethodTranslatingExpressionVisitorFactory>()
            .Create(queryCompilationContext)
            .Translate(preprocessedQuery);

        return Assert.IsType<ShapedQueryExpression>(
            context.GetService<IQueryTranslationPostprocessorFactory>()
                .Create(queryCompilationContext)
                .Process(translatedQuery));
    }

    public class ProjectionFixture : QueryFixtureBase<ValidationContext>
    {
        private ProjectionData? _expectedData;

        protected override string StoreName
            => nameof(CosmosNoTrackingWithIdentityResolutionQueryTest);

        protected override ITestStoreFactory TestStoreFactory
            => CosmosTestStoreFactory.Instance;

        public TestSqlLoggerFactory TestSqlLoggerFactory
            => (TestSqlLoggerFactory)ListLoggerFactory;

        protected override Task SeedAsync(ValidationContext context)
        {
            var data = (ProjectionData)GetExpectedData();
            context.AddRange(data.Owners);
            return context.SaveChangesAsync();
        }

        public override ISetSource GetExpectedData()
            => _expectedData ??= new ProjectionData();

        public override IReadOnlyDictionary<Type, object> EntitySorters { get; } =
            new Dictionary<Type, Func<object?, object?>> { { typeof(Owner), e => ((Owner?)e)?.Id } }.ToDictionary(
                e => e.Key, e => (object)e.Value);

        public override IReadOnlyDictionary<Type, object> EntityAsserters { get; } = new Dictionary<Type, Action<object?, object?>>
        {
            {
                typeof(Owner), (e, a) =>
                {
                    Assert.Equal(e is null, a is null);

                    if (a is not null)
                    {
                        AssertOwner((Owner)e!, (Owner)a);
                    }
                }
            }
        }.ToDictionary(e => e.Key, e => (object)e.Value);
    }

    public class ProjectionData : ISetSource
    {
        public IReadOnlyList<Owner> Owners { get; } =
        [
            new()
            {
                Id = Guid.NewGuid(),
                Name = "Owner",
                OwnedReference = new OwnedReference { Id = Guid.NewGuid(), Name = "OwnedReference" },
                OwnedCollection =
                [
                    new OwnedCollectionElement { Id = Guid.NewGuid(), Name = "OwnedCollection" }
                ],
                ComplexReference = new ComplexReference { Name = "ComplexReference" },
                ComplexCollection =
                [
                    new ComplexCollectionElement { Name = "ComplexCollection" }
                ]
            },
            new()
            {
                Id = Guid.NewGuid(),
                Name = "Owner",
                OwnedReference = new OwnedReference { Id = Guid.NewGuid(), Name = "OwnedReference" },
                OwnedCollection =
                [
                    new OwnedCollectionElement { Id = Guid.NewGuid(), Name = "OwnedCollection" }
                ],
                ComplexReference = new ComplexReference { Name = "ComplexReference" },
                ComplexCollection =
                [
                    new ComplexCollectionElement { Name = "ComplexCollection" }
                ]
            }
        ];

        public IQueryable<TEntity> Set<TEntity>()
            where TEntity : class
            => typeof(TEntity) == typeof(Owner)
                ? (IQueryable<TEntity>)Owners.AsQueryable()
                : throw new InvalidOperationException("Invalid entity type: " + typeof(TEntity));
    }

    public class Owner
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string Name { get; set; } = "Owner";
        public OwnedReference OwnedReference { get; set; } = new();
        public List<OwnedCollectionElement> OwnedCollection { get; set; } = [];
        public List<OrdinalOwnedCollectionElement> OrdinalOwnedCollection { get; set; } = [];
        public ComplexReference ComplexReference { get; set; } = new();
        public List<ComplexCollectionElement> ComplexCollection { get; set; } = [];
    }

    public class OwnedReference
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string Name { get; set; } = "OwnedReference";
    }

    public class OwnedCollectionElement
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string Name { get; set; } = "OwnedCollection";
    }

    public class OrdinalOwnedCollectionElement
    {
        public string Name { get; set; } = "OrdinalOwnedCollection";
    }

    public class ComplexReference
    {
        public string Name { get; set; } = "ComplexReference";
    }

    public class ComplexCollectionElement
    {
        public string Name { get; set; } = "ComplexCollection";
    }

    public class ValidationContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Owner> Owners
            => Set<Owner>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Owner>(builder =>
            {
                builder.HasPartitionKey(owner => owner.Id);
                builder.OwnsOne(owner => owner.OwnedReference);
                builder.OwnsMany(owner => owner.OwnedCollection);
                builder.OwnsMany(owner => owner.OrdinalOwnedCollection);
                builder.ComplexProperty(owner => owner.ComplexReference);
                builder.ComplexCollection(owner => owner.ComplexCollection);
            });
    }
}
