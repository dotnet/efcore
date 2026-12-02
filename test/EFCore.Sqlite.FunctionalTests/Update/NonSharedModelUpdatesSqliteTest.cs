// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Microsoft.EntityFrameworkCore.Update;

public class NonSharedModelUpdatesSqliteTest(NonSharedFixture fixture) : NonSharedModelUpdatesTestBase(fixture)
{
    [Fact]
    public async Task Json_owned_reference_with_uniquified_column_can_be_saved_and_queried()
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
            var owner = await context.Set<Context39595.Owner>().SingleAsync();
            Assert.Equal("updated", owner.Patch.Title);
            Assert.Equal("scalar", context.Entry(owner).Property("Conflicting").CurrentValue);
        }

        await using (var context = contextFactory.CreateDbContext())
        {
            var tableName = context.Model.FindEntityType(typeof(Context39595.Owner))!.GetTableName();
            var owner = await context.Set<Context39595.Owner>().FromSqlRaw($"SELECT * FROM \"{tableName}\"").SingleAsync();
            Assert.Equal("updated", owner.Patch.Title);
            Assert.Equal("scalar", context.Entry(owner).Property("Conflicting").CurrentValue);
        }
    }

    [Fact]
    public async Task Json_owned_collection_with_uniquified_column_can_be_updated_and_cleared()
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
    public async Task Json_complex_property_with_uniquified_column_can_be_queried_from_sql()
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
            var tableName = context.Model.FindEntityType(typeof(Context39595.Owner))!.GetTableName();
            var owner = await context.Set<Context39595.Owner>().FromSqlRaw($"SELECT * FROM \"{tableName}\"").SingleAsync();
            Assert.Equal("value", owner.Patch.Title);
            Assert.Equal("scalar", context.Entry(owner).Property("Conflicting").CurrentValue);
        }
    }

    [Fact]
    public async Task Json_explicit_column_with_uniquified_scalar_can_be_queried_from_sql()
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
            var tableName = context.Model.FindEntityType(typeof(Context39595.Owner))!.GetTableName();
            var owner = await context.Set<Context39595.Owner>().FromSqlRaw($"SELECT * FROM \"{tableName}\"").SingleAsync();
            Assert.Equal("value", owner.Patch.Title);
            Assert.Equal("scalar", context.Entry(owner).Property("Conflicting").CurrentValue);
        }
    }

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
