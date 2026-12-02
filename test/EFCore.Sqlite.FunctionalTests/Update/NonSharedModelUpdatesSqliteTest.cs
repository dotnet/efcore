// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Update;

public class NonSharedModelUpdatesSqliteTest(NonSharedFixture fixture) : NonSharedModelUpdatesTestBase(fixture)
{
    public override async Task Partial_json_update_uses_executing_context(string property, bool async)
    {
        await base.Partial_json_update_uses_executing_context(property, async);

        switch (property)
        {
            case "Text":
                AssertSql(
                    """
@p0='updated:B' (Nullable = false) (Size = 9)
@p1='1'

UPDATE "JsonConverterEntity" SET "Document" = json_set("Document", '$.Text', @p0)
WHERE "Id" = @p1
RETURNING 1;
""",
                    //
                    """
SELECT "j"."Id", "j"."Document"
FROM "JsonConverterEntity" AS "j"
LIMIT 2
""",
                    //
                    """
SELECT "s"."Value"
FROM (
    SELECT "Document" AS "Value" FROM "JsonConverterEntity"
) AS "s"
LIMIT 2
""");
                break;
            case "Flag":
                AssertSql(
                    """
@p0='true' (Nullable = false) (Size = 4)
@p1='1'

UPDATE "JsonConverterEntity" SET "Document" = json_set("Document", '$.Flag', json(@p0))
WHERE "Id" = @p1
RETURNING 1;
""",
                    //
                    """
SELECT "j"."Id", "j"."Document"
FROM "JsonConverterEntity" AS "j"
LIMIT 2
""",
                    //
                    """
SELECT "s"."Value"
FROM (
    SELECT "Document" AS "Value" FROM "JsonConverterEntity"
) AS "s"
LIMIT 2
""");
                break;
            case "Identifier":
                AssertSql(
                    """
@p0='00000000-0000-0000-0000-00000000000B' (Nullable = false) (Size = 36)
@p1='1'

UPDATE "JsonConverterEntity" SET "Document" = json_set("Document", '$.Identifier', @p0)
WHERE "Id" = @p1
RETURNING 1;
""",
                    //
                    """
SELECT "j"."Id", "j"."Document"
FROM "JsonConverterEntity" AS "j"
LIMIT 2
""",
                    //
                    """
SELECT "s"."Value"
FROM (
    SELECT "Document" AS "Value" FROM "JsonConverterEntity"
) AS "s"
LIMIT 2
""");
                break;
            case "Values":
                AssertSql(
                    """
@p0='["updated:B"]' (Nullable = false) (Size = 13)
@p1='1'

UPDATE "JsonConverterEntity" SET "Document" = json_set("Document", '$.Values', json(@p0))
WHERE "Id" = @p1
RETURNING 1;
""",
                    //
                    """
SELECT "j"."Id", "j"."Document"
FROM "JsonConverterEntity" AS "j"
LIMIT 2
""",
                    //
                    """
SELECT "s"."Value"
FROM (
    SELECT "Document" AS "Value" FROM "JsonConverterEntity"
) AS "s"
LIMIT 2
""");
                break;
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
