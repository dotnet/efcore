// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Update;

public class NonSharedModelUpdatesSqliteTest(NonSharedFixture fixture) : NonSharedModelUpdatesTestBase(fixture)
{
    protected class ComplexForeignKeyContext(DbContextOptions options) : DbContext(options)
    {
        public class Principal
        {
            public int Id { get; set; }
            public Dependent Dependent { get; set; } = null!;
        }

        public class Dependent
        {
            public OuterKey Key { get; set; } = null!;
            public Principal Principal { get; set; } = null!;
        }

        public class CollectionPrincipal
        {
            public int Id { get; set; }
            public List<CollectionDependent> Dependents { get; } = [];
        }

        public class CollectionDependent
        {
            public int Id { get; set; }
            public int Value { get; set; }
            public OuterKey Link { get; set; } = null!;
            public CollectionPrincipal Principal { get; set; } = null!;
        }

        public class CompositePrincipal
        {
            public int Id { get; set; }
            public string Name { get; set; } = null!;
            public List<CompositeDependent> Dependents { get; } = [];
        }

        public class CompositeDependent
        {
            public int Id { get; set; }
            public string Name { get; set; } = null!;
            public OuterKey Link { get; set; } = null!;
            public CompositePrincipal Principal { get; set; } = null!;
        }

        public class OptionalPrincipal
        {
            public int Id { get; set; }
        }

        public class OptionalDependent
        {
            public int Id { get; set; }
            public OptionalLink? Link { get; set; }
            public OptionalPrincipal? Principal { get; set; }
        }

        public class OptionalLink
        {
            public int? PrincipalId { get; set; }
            public string Marker { get; set; } = null!;
        }

        public class OuterKey
        {
            public InnerKey Inner { get; set; } = null!;
        }

        public class InnerKey
        {
            public int Value { get; set; }
        }
    }

    [Fact]
    public async Task Foreign_key_on_json_complex_property_supports_navigation_queries()
    {
        var contextFactory = await InitializeNonSharedTest<ComplexForeignKeyContext>(
            onModelCreating: b => b.Entity<ComplexForeignKeyContext.CollectionDependent>(e =>
            {
                e.ComplexProperty(d => d.Link, c =>
                {
                    c.ToJson();
                    c.ComplexProperty(x => x.Inner);
                });
                e.HasOne(d => d.Principal).WithMany(p => p.Dependents).HasForeignKey("Link.Inner.Value").IsConstrained(false);
            }));

        await using (var context = contextFactory.CreateDbContext())
        {
            context.AddRange(
                new ComplexForeignKeyContext.CollectionPrincipal { Id = 1 },
                new ComplexForeignKeyContext.CollectionDependent
                {
                    Id = 2,
                    Link = new ComplexForeignKeyContext.OuterKey { Inner = new ComplexForeignKeyContext.InnerKey { Value = 1 } }
                },
                new ComplexForeignKeyContext.CollectionDependent
                {
                    Id = 3,
                    Link = new ComplexForeignKeyContext.OuterKey { Inner = new ComplexForeignKeyContext.InnerKey { Value = 999 } }
                });
            await context.SaveChangesAsync();
        }

        await using (var context = contextFactory.CreateDbContext())
        {
            var dependents = await context.Set<ComplexForeignKeyContext.CollectionDependent>()
                .Include(d => d.Principal).OrderBy(d => d.Id).ToListAsync();
            Assert.Collection(
                dependents,
                dependent => Assert.Equal(1, dependent.Principal.Id),
                dependent => Assert.Null(dependent.Principal));
        }
    }

    [Fact]
    public async Task Optional_foreign_key_on_optional_complex_property_supports_navigation_queries()
    {
        var contextFactory = await InitializeNonSharedTest<ComplexForeignKeyContext>(
            onModelCreating: b => b.Entity<ComplexForeignKeyContext.OptionalDependent>(e =>
            {
                e.ComplexProperty(d => d.Link).IsRequired(false);
                e.HasOne(d => d.Principal).WithMany().HasForeignKey("Link.PrincipalId");
            }));

        await using (var context = contextFactory.CreateDbContext())
        {
            context.AddRange(
                new ComplexForeignKeyContext.OptionalPrincipal { Id = 1 },
                new ComplexForeignKeyContext.OptionalDependent { Id = 1 },
                new ComplexForeignKeyContext.OptionalDependent
                {
                    Id = 2,
                    Link = new ComplexForeignKeyContext.OptionalLink { PrincipalId = 1, Marker = "linked" }
                },
                new ComplexForeignKeyContext.OptionalDependent
                {
                    Id = 3,
                    Link = new ComplexForeignKeyContext.OptionalLink { Marker = "unlinked" }
                });
            await context.SaveChangesAsync();
        }

        await using (var context = contextFactory.CreateDbContext())
        {
            var dependents = await context.Set<ComplexForeignKeyContext.OptionalDependent>()
                .Include(d => d.Principal).OrderBy(d => d.Id).ToListAsync();
            Assert.Null(dependents[0].Link);
            Assert.Null(dependents[0].Principal);
            Assert.Equal(1, dependents[1].Principal!.Id);
            Assert.Equal("linked", dependents[1].Link!.Marker);
            Assert.Null(dependents[2].Principal);
            Assert.Equal("unlinked", dependents[2].Link!.Marker);

            var principal = dependents[1].Principal;
            dependents[0].Link = new ComplexForeignKeyContext.OptionalLink { PrincipalId = 1, Marker = "new link" };
            dependents[1].Link = null;
            context.ChangeTracker.DetectChanges();
            Assert.Same(principal, dependents[0].Principal);
            Assert.Null(dependents[1].Principal);
            await context.SaveChangesAsync();
        }

        await using (var context = contextFactory.CreateDbContext())
        {
            var dependents = await context.Set<ComplexForeignKeyContext.OptionalDependent>()
                .Include(d => d.Principal).OrderBy(d => d.Id).ToListAsync();
            Assert.Equal(1, dependents[0].Principal!.Id);
            Assert.Equal("new link", dependents[0].Link!.Marker);
            Assert.Null(dependents[1].Link);
            Assert.Null(dependents[1].Principal);
        }
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task Tracking_query_preserves_replaced_owned_reference(bool json)
    {
        var contextFactory = await InitializeNonSharedTest<Context39595>(
            onModelCreating: b => b.Entity<Context39595.Owner>().OwnsOne(
                o => o.Patch, p =>
                {
                    if (json)
                    {
                        p.ToJson();
                    }
                }));

        await using (var context = contextFactory.CreateDbContext())
        {
            var owner = new Context39595.Owner { Patch = new Context39595.Patch { Start = 5 } };
            context.Add(owner);
            await context.SaveChangesAsync();

            var original = owner.Patch;
            owner.Patch = new Context39595.Patch { Title = "new title", Start = 5 };
            Assert.Equal(EntityState.Added, context.Entry(owner).Reference(o => o.Patch).TargetEntry!.State);
            Assert.Equal(EntityState.Deleted, context.Entry(original).State);

            Assert.Same(owner, await context.Set<Context39595.Owner>().SingleAsync());

            Assert.Equal(EntityState.Added, context.Entry(owner.Patch).State);
            Assert.Equal(EntityState.Deleted, context.Entry(original).State);
            await context.SaveChangesAsync();
        }

        await using (var context = contextFactory.CreateDbContext())
        {
            var owner = await context.Set<Context39595.Owner>().SingleAsync();
            Assert.Equal("new title", owner.Patch.Title);
            Assert.Equal(5, owner.Patch.Start);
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

    public override async Task Principal_and_dependent_roundtrips_with_cycle_breaking(bool async)
    {
        await base.Principal_and_dependent_roundtrips_with_cycle_breaking(async);

        AssertSql(
            """
@p0='AC South' (Size = 8)

INSERT INTO "AuthorsClub" ("Name")
VALUES (@p0)
RETURNING "Id";
""",
            //
            """
@p1='1'
@p2='Alice' (Size = 5)

INSERT INTO "Author" ("AuthorsClubId", "Name")
VALUES (@p1, @p2)
RETURNING "Id";
""",
            //
            """
@p3='1'
@p4=NULL

INSERT INTO "Book" ("AuthorId", "Title")
VALUES (@p3, @p4)
RETURNING "Id";
""",
            //
            """
SELECT "b"."Id", "b"."AuthorId", "b"."Title", "a"."Id", "a"."AuthorsClubId", "a"."Name"
FROM "Book" AS "b"
INNER JOIN "Author" AS "a" ON "b"."AuthorId" = "a"."Id"
LIMIT 2
""",
            //
            """
@p0='AC North' (Size = 8)

INSERT INTO "AuthorsClub" ("Name")
VALUES (@p0)
RETURNING "Id";
""",
            //
            """
@p1='2'
@p2='Author of the year 2023' (Size = 23)

INSERT INTO "Author" ("AuthorsClubId", "Name")
VALUES (@p1, @p2)
RETURNING "Id";
""",
            //
            """
@p4='1'
@p3='2'

UPDATE "Book" SET "AuthorId" = @p3
WHERE "Id" = @p4
RETURNING 1;
""",
            //
            """
@p0='1'

DELETE FROM "Author"
WHERE "Id" = @p0
RETURNING 1;
""");
    }

    public override async Task DbUpdateException_Entries_is_correct_with_multiple_inserts(bool async)
    {
        await base.DbUpdateException_Entries_is_correct_with_multiple_inserts(async);

        AssertSql(
            """
@p0='Blog2' (Size = 5)

INSERT INTO "Blog" ("Name")
VALUES (@p0)
RETURNING "Id";
""",
            //
            """
@p0='Blog1' (Size = 5)

INSERT INTO "Blog" ("Name")
VALUES (@p0)
RETURNING "Id";
""",
            //
            """
@p0='Blog2' (Size = 5)

INSERT INTO "Blog" ("Name")
VALUES (@p0)
RETURNING "Id";
""");
    }

    private void AssertSql(params string[] expected)
        => TestSqlLoggerFactory.AssertBaseline(expected);

    protected override ITestStoreFactory NonSharedTestStoreFactory
        => SqliteTestStoreFactory.Instance;
}
