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
@p0='"updated:B"' (Nullable = false) (Size = 11)
@p1='1'

UPDATE "JsonConverterEntity" SET "Document" = json_set("Document", '$.Text', json(@p0))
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
@p0='"00000000-0000-0000-0000-00000000000B"' (Nullable = false) (Size = 38)
@p1='1'

UPDATE "JsonConverterEntity" SET "Document" = json_set("Document", '$.Identifier', json(@p0))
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
    public async Task Tracking_query_preserves_first_owned_reference(bool json)
    {
        var contextFactory = await InitializeNonSharedTest<Context39595>(
            onModelCreating: b =>
            {
                b.Entity<Context39595.Owner>().OwnsOne(
                    o => o.Patch, p =>
                    {
                        p.Property(e => e.Title).IsRequired();
                        if (json)
                        {
                            p.ToJson();
                        }
                    });
                b.Entity<Context39595.Owner>().Navigation(o => o.Patch).IsRequired(false);
            });

        await using (var context = contextFactory.CreateDbContext())
        {
            context.Add(new Context39595.Owner());
            await context.SaveChangesAsync();
        }

        await using (var context = contextFactory.CreateDbContext())
        {
            var owner = await context.Set<Context39595.Owner>().SingleAsync();
            Assert.Null(owner.Patch);

            owner.Patch = new Context39595.Patch { Title = "new title", Start = 5 };
            context.ChangeTracker.DetectChanges();
            Assert.Equal(EntityState.Added, context.Entry(owner.Patch).State);

            Assert.Same(owner, await context.Set<Context39595.Owner>().SingleAsync());

            Assert.Equal(EntityState.Added, context.Entry(owner.Patch).State);
            await context.SaveChangesAsync();
        }

        await using (var context = contextFactory.CreateDbContext())
        {
            var owner = await context.Set<Context39595.Owner>().SingleAsync();
            Assert.Equal("new title", owner.Patch.Title);
            Assert.Equal(5, owner.Patch.Start);
        }
    }

    [Theory, InlineData(false, false), InlineData(true, false), InlineData(false, true)]
    public async Task Tracking_query_replaces_untracked_owned_reference(bool separateTable, bool json)
    {
        var contextFactory = await InitializeNonSharedTest<Context39595>(
            onModelCreating: b => b.Entity<Context39595.Owner>().OwnsOne(
                o => o.Patch, p =>
                {
                    if (separateTable)
                    {
                        p.ToTable("Patches");
                    }

                    if (json)
                    {
                        p.ToJson();
                    }
                }));

        int ownerId;
        await using (var context = contextFactory.CreateDbContext())
        {
            var owner = new Context39595.Owner { Patch = new Context39595.Patch { Title = "old title", Start = 1 } };
            context.Add(owner);
            await context.SaveChangesAsync();
            ownerId = owner.Id;
        }

        await using (var context = contextFactory.CreateDbContext())
        {
            var owner = new Context39595.Owner { Id = ownerId };
            context.Attach(owner);
            var patch = new Context39595.Patch { Title = "new title" };
            owner.Patch = patch;
            context.ChangeTracker.DetectChanges();
            Assert.Equal(EntityState.Added, context.Entry(patch).State);

            var trackedEvents = new List<EntityTrackedEventArgs>();
            context.ChangeTracker.Tracked += (_, args) => trackedEvents.Add(args);

            Assert.Same(owner, await context.Set<Context39595.Owner>().SingleAsync());
            Assert.Same(patch, owner.Patch);
            Assert.Equal(EntityState.Added, context.Entry(patch).State);
            var original = Assert.Single(context.ChangeTracker.Entries<Context39595.Patch>(), e => e.State == EntityState.Deleted);
            Assert.Equal("old title", original.Entity.Title);
            Assert.Equal(1, original.Entity.Start);
            Assert.Same(original.GetInfrastructure(), context.Entry(patch).GetInfrastructure().SharedIdentityEntry);
            Assert.True(Assert.Single(trackedEvents).FromQuery);

            Assert.Same(owner, await context.Set<Context39595.Owner>().SingleAsync());
            Assert.Equal(2, context.ChangeTracker.Entries<Context39595.Patch>().Count());
            await context.SaveChangesAsync();
        }

        await using (var context = contextFactory.CreateDbContext())
        {
            var owner = await context.Set<Context39595.Owner>().SingleAsync();
            Assert.Equal("new title", owner.Patch.Title);
            Assert.Null(owner.Patch.Start);
        }
    }

    [Fact]
    public async Task Tracking_query_projection_returns_added_owned_reference()
    {
        var contextFactory = await InitializeNonSharedTest<Context39595>(
            onModelCreating: b =>
            {
                b.Entity<Context39595.Owner>().OwnsOne(
                    o => o.Patch, p => p.Property(e => e.Title).IsRequired());
                b.Entity<Context39595.Owner>().Navigation(o => o.Patch).IsRequired(false);
            });

        int ownerId;
        await using (var context = contextFactory.CreateDbContext())
        {
            var owner = new Context39595.Owner { Patch = new Context39595.Patch { Title = "old title", Start = 1 } };
            context.Add(owner);
            await context.SaveChangesAsync();
            ownerId = owner.Id;
        }

        await using (var context = contextFactory.CreateDbContext())
        {
            var owner = new Context39595.Owner { Id = ownerId };
            context.Attach(owner);
            var patch = new Context39595.Patch { Title = "new title" };
            owner.Patch = patch;
            context.ChangeTracker.DetectChanges();

            var projection = await context.Set<Context39595.Owner>()
                .Select(o => new { Owner = o, Patch = o.Patch })
                .SingleAsync();

            Assert.Same(owner, projection.Owner);
            Assert.Same(patch, projection.Patch);
            Assert.Same(patch, owner.Patch);

            projection.Patch!.Title = "edited title";

            projection = await context.Set<Context39595.Owner>()
                .Select(o => new { Owner = o, Patch = o.Patch })
                .SingleAsync();

            Assert.Same(owner, projection.Owner);
            Assert.Same(patch, projection.Patch);
            await context.SaveChangesAsync();
        }

        await using (var context = contextFactory.CreateDbContext())
        {
            var owner = await context.Set<Context39595.Owner>().SingleAsync();
            Assert.Equal("edited title", owner.Patch.Title);
            Assert.Null(owner.Patch.Start);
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

    public override async Task Custom_JSON_scalar_writer_is_preserved_on_single_property_update(bool async, bool typeMappingDefault)
    {
        await base.Custom_JSON_scalar_writer_is_preserved_on_single_property_update(async, typeMappingDefault);

        AssertSql(
            """
@p0='"43"' (Nullable = false) (Size = 4)
@p1='1'

UPDATE "JsonScalarOwners" SET "Data" = json_set("Data", '$.Number', json(@p0))
WHERE "Id" = @p1
RETURNING 1;
""",
            //
            """
@p0='"yes"' (Nullable = false) (Size = 5)
@p1='1'

UPDATE "JsonScalarOwners" SET "Data" = json_set("Data", '$.Enabled', json(@p0))
WHERE "Id" = @p1
RETURNING 1;
""",
            //
            """
@p0='1769904000000' (Nullable = false) (Size = 13)
@p1='1'

UPDATE "JsonScalarOwners" SET "Data" = json_set("Data", '$.Timestamp', json(@p0))
WHERE "Id" = @p1
RETURNING 1;
""",
            //
            """
@p0='"a\u0022b\\c\n"' (Nullable = false) (Size = 15)
@p1='1'

UPDATE "JsonScalarOwners" SET "Data" = json_set("Data", '$.EscapedText', json(@p0))
WHERE "Id" = @p1
RETURNING 1;
""",
            //
            """
SELECT "j"."Id", "j"."Data"
FROM "JsonScalarOwners" AS "j"
LIMIT 2
""");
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

    public override async Task Nullable_json_collection_change_is_saved(
        bool async,
        NullableJsonCollectionValue from,
        NullableJsonCollectionValue to,
        bool alsoModifyName)
    {
        await base.Nullable_json_collection_change_is_saved(async, from, to, alsoModifyName);

        if (to == NullableJsonCollectionValue.WithElements)
        {
            AssertSql(
                """
@p0='[]' (Nullable = false) (Size = 2)
@p1='NullableJsonParent' (Nullable = false) (Size = 18)
@p2='A' (Size = 1)
@p3='T1' (Size = 2)

INSERT INTO "NullableJsonParent" ("InitializedChildren", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3)
RETURNING "Id";
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""",
                //
                """
@p0='[{"Name":"C1"}]' (Nullable = false) (Size = 15)
@p1='[]' (Nullable = false) (Size = 2)
@p2='1'
@p3='T1' (Size = 2)

UPDATE "NullableJsonParent" SET "Children" = @p0, "InitializedChildren" = @p1
WHERE "Id" = @p2 AND "Token" = @p3
RETURNING 1;
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""");
        }
        else if (from == NullableJsonCollectionValue.Empty && !alsoModifyName)
        {
            AssertSql(
                """
@p0='[]' (Nullable = false) (Size = 2)
@p1='[]' (Nullable = false) (Size = 2)
@p2='NullableJsonParent' (Nullable = false) (Size = 18)
@p3='A' (Size = 1)
@p4='T1' (Size = 2)

INSERT INTO "NullableJsonParent" ("Children", "InitializedChildren", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3, @p4)
RETURNING "Id";
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""",
                //
                """
@p0=NULL (Nullable = false)
@p1='[]' (Nullable = false) (Size = 2)
@p2='1'
@p3='T1' (Size = 2)

UPDATE "NullableJsonParent" SET "Children" = @p0, "InitializedChildren" = @p1
WHERE "Id" = @p2 AND "Token" = @p3
RETURNING 1;
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""");
        }
        else if (from == NullableJsonCollectionValue.Empty)
        {
            AssertSql(
                """
@p0='[]' (Nullable = false) (Size = 2)
@p1='[]' (Nullable = false) (Size = 2)
@p2='NullableJsonParent' (Nullable = false) (Size = 18)
@p3='A' (Size = 1)
@p4='T1' (Size = 2)

INSERT INTO "NullableJsonParent" ("Children", "InitializedChildren", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3, @p4)
RETURNING "Id";
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""",
                //
                """
@p0=NULL (Nullable = false)
@p1='[]' (Nullable = false) (Size = 2)
@p3='1'
@p2='B' (Size = 1)
@p4='T1' (Size = 2)

UPDATE "NullableJsonParent" SET "Children" = @p0, "InitializedChildren" = @p1, "Name" = @p2
WHERE "Id" = @p3 AND "Token" = @p4
RETURNING 1;
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""");
        }
        else if (from == NullableJsonCollectionValue.Null && !alsoModifyName)
        {
            AssertSql(
                """
@p0='[]' (Nullable = false) (Size = 2)
@p1='NullableJsonParent' (Nullable = false) (Size = 18)
@p2='A' (Size = 1)
@p3='T1' (Size = 2)

INSERT INTO "NullableJsonParent" ("InitializedChildren", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3)
RETURNING "Id";
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""",
                //
                """
@p0='[]' (Nullable = false) (Size = 2)
@p1='[]' (Nullable = false) (Size = 2)
@p2='1'
@p3='T1' (Size = 2)

UPDATE "NullableJsonParent" SET "Children" = @p0, "InitializedChildren" = @p1
WHERE "Id" = @p2 AND "Token" = @p3
RETURNING 1;
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""");
        }
        else if (from == NullableJsonCollectionValue.Null)
        {
            AssertSql(
                """
@p0='[]' (Nullable = false) (Size = 2)
@p1='NullableJsonParent' (Nullable = false) (Size = 18)
@p2='A' (Size = 1)
@p3='T1' (Size = 2)

INSERT INTO "NullableJsonParent" ("InitializedChildren", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3)
RETURNING "Id";
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""",
                //
                """
@p0='[]' (Nullable = false) (Size = 2)
@p1='[]' (Nullable = false) (Size = 2)
@p3='1'
@p2='B' (Size = 1)
@p4='T1' (Size = 2)

UPDATE "NullableJsonParent" SET "Children" = @p0, "InitializedChildren" = @p1, "Name" = @p2
WHERE "Id" = @p3 AND "Token" = @p4
RETURNING 1;
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""");
        }
        else
        {
            AssertSql(
                """
@p0='[{"Name":"C1"}]' (Nullable = false) (Size = 15)
@p1='[]' (Nullable = false) (Size = 2)
@p2='NullableJsonParent' (Nullable = false) (Size = 18)
@p3='A' (Size = 1)
@p4='T1' (Size = 2)

INSERT INTO "NullableJsonParent" ("Children", "InitializedChildren", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3, @p4)
RETURNING "Id";
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""",
                //
                """
@p0=NULL (Nullable = false)
@p1='[]' (Nullable = false) (Size = 2)
@p2='1'
@p3='T1' (Size = 2)

UPDATE "NullableJsonParent" SET "Children" = @p0, "InitializedChildren" = @p1
WHERE "Id" = @p2 AND "Token" = @p3
RETURNING 1;
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""");
        }
    }

    public override async Task Nullable_json_collection_nested_in_a_json_reference_changed_from_empty_to_null_is_saved(
        bool async,
        bool alsoModifyReference)
    {
        await base.Nullable_json_collection_nested_in_a_json_reference_changed_from_empty_to_null_is_saved(async, alsoModifyReference);

        if (alsoModifyReference)
        {
            AssertSql(
                """
@p0='{"Name":"R","Items":[]}' (Nullable = false) (Size = 23)
@p1='[]' (Nullable = false) (Size = 2)
@p2='NullableJsonParent' (Nullable = false) (Size = 18)
@p3='A' (Size = 1)
@p4=NULL

INSERT INTO "NullableJsonParent" ("Reference", "InitializedChildren", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3, @p4)
RETURNING "Id";
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""",
                //
                """
@p0='{"Name":"R2","Items":null}' (Nullable = false) (Size = 26)
@p1='[]' (Nullable = false) (Size = 2)
@p2='1'
@p3=NULL

UPDATE "NullableJsonParent" SET "Reference" = @p0, "InitializedChildren" = @p1
WHERE "Id" = @p2 AND "Token" IS NULL
RETURNING 1;
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""");
        }
        else
        {
            AssertSql(
                """
@p0='{"Name":"R","Items":[]}' (Nullable = false) (Size = 23)
@p1='[]' (Nullable = false) (Size = 2)
@p2='NullableJsonParent' (Nullable = false) (Size = 18)
@p3='A' (Size = 1)
@p4=NULL

INSERT INTO "NullableJsonParent" ("Reference", "InitializedChildren", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3, @p4)
RETURNING "Id";
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""",
                //
                """
@p0='{"Name":"R","Items":null}' (Nullable = false) (Size = 25)
@p1='[]' (Nullable = false) (Size = 2)
@p2='1'
@p3=NULL

UPDATE "NullableJsonParent" SET "Reference" = @p0, "InitializedChildren" = @p1
WHERE "Id" = @p2 AND "Token" IS NULL
RETURNING 1;
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""");
        }
    }

    public override async Task Nullable_json_collection_nested_in_a_json_reference_changed_from_null_is_saved(bool async, bool withElements)
    {
        await base.Nullable_json_collection_nested_in_a_json_reference_changed_from_null_is_saved(async, withElements);

        if (withElements)
        {
            AssertSql(
                """
@p0='{"Name":"R","Items":null}' (Nullable = false) (Size = 25)
@p1='[]' (Nullable = false) (Size = 2)
@p2='NullableJsonParent' (Nullable = false) (Size = 18)
@p3='A' (Size = 1)
@p4=NULL

INSERT INTO "NullableJsonParent" ("Reference", "InitializedChildren", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3, @p4)
RETURNING "Id";
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""",
                //
                """
@p0='{"Name":"R","Items":[{"Name":"C1"}]}' (Nullable = false) (Size = 36)
@p1='[]' (Nullable = false) (Size = 2)
@p2='1'
@p3=NULL

UPDATE "NullableJsonParent" SET "Reference" = @p0, "InitializedChildren" = @p1
WHERE "Id" = @p2 AND "Token" IS NULL
RETURNING 1;
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""");
        }
        else
        {
            AssertSql(
                """
@p0='{"Name":"R","Items":null}' (Nullable = false) (Size = 25)
@p1='[]' (Nullable = false) (Size = 2)
@p2='NullableJsonParent' (Nullable = false) (Size = 18)
@p3='A' (Size = 1)
@p4=NULL

INSERT INTO "NullableJsonParent" ("Reference", "InitializedChildren", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3, @p4)
RETURNING "Id";
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""",
                //
                """
@p0='{"Name":"R","Items":[]}' (Nullable = false) (Size = 23)
@p1='[]' (Nullable = false) (Size = 2)
@p2='1'
@p3=NULL

UPDATE "NullableJsonParent" SET "Reference" = @p0, "InitializedChildren" = @p1
WHERE "Id" = @p2 AND "Token" IS NULL
RETURNING 1;
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""");
        }
    }

    public override async Task Nullable_json_collection_nested_in_json_collection_elements_changed_from_empty_to_null_is_saved(bool async)
    {
        await base.Nullable_json_collection_nested_in_json_collection_elements_changed_from_empty_to_null_is_saved(async);

        AssertSql(
            """
@p0='[{"Name":"O1","Inner":[]},{"Name":"O2","Inner":[]}]' (Nullable = false) (Size = 51)
@p1='[]' (Nullable = false) (Size = 2)
@p2='NullableJsonParent' (Nullable = false) (Size = 18)
@p3='A' (Size = 1)
@p4=NULL

INSERT INTO "NullableJsonParent" ("Outer", "InitializedChildren", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3, @p4)
RETURNING "Id";
""",
            //
            """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""",
            //
            """
@p0='{"Name":"O1","Inner":null}' (Nullable = false) (Size = 26)
@p1='[]' (Nullable = false) (Size = 2)
@p2='1'
@p3=NULL

UPDATE "NullableJsonParent" SET "Outer" = json_set("Outer", '$[0]', json(@p0)), "InitializedChildren" = @p1
WHERE "Id" = @p2 AND "Token" IS NULL
RETURNING 1;
""",
            //
            """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""");
    }

    public override async Task Nullable_json_collection_nested_in_json_collection_elements_changed_from_null_is_saved(
        bool async,
        bool withElements)
    {
        await base.Nullable_json_collection_nested_in_json_collection_elements_changed_from_null_is_saved(async, withElements);

        if (withElements)
        {
            AssertSql(
                """
@p0='[{"Name":"O1","Inner":null},{"Name":"O2","Inner":null}]' (Nullable = false) (Size = 55)
@p1='[]' (Nullable = false) (Size = 2)
@p2='NullableJsonParent' (Nullable = false) (Size = 18)
@p3='A' (Size = 1)
@p4=NULL

INSERT INTO "NullableJsonParent" ("Outer", "InitializedChildren", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3, @p4)
RETURNING "Id";
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""",
                //
                """
@p0='{"Name":"O1","Inner":[{"Name":"C1"}]}' (Nullable = false) (Size = 37)
@p1='[]' (Nullable = false) (Size = 2)
@p2='1'
@p3=NULL

UPDATE "NullableJsonParent" SET "Outer" = json_set("Outer", '$[0]', json(@p0)), "InitializedChildren" = @p1
WHERE "Id" = @p2 AND "Token" IS NULL
RETURNING 1;
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""");
        }
        else
        {
            AssertSql(
                """
@p0='[{"Name":"O1","Inner":null},{"Name":"O2","Inner":null}]' (Nullable = false) (Size = 55)
@p1='[]' (Nullable = false) (Size = 2)
@p2='NullableJsonParent' (Nullable = false) (Size = 18)
@p3='A' (Size = 1)
@p4=NULL

INSERT INTO "NullableJsonParent" ("Outer", "InitializedChildren", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3, @p4)
RETURNING "Id";
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""",
                //
                """
@p0='{"Name":"O1","Inner":[]}' (Nullable = false) (Size = 24)
@p1='[]' (Nullable = false) (Size = 2)
@p2='1'
@p3=NULL

UPDATE "NullableJsonParent" SET "Outer" = json_set("Outer", '$[0]', json(@p0)), "InitializedChildren" = @p1
WHERE "Id" = @p2 AND "Token" IS NULL
RETURNING 1;
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""");
        }
    }

    public override async Task Nullable_json_collection_declared_on_a_derived_type_changed_to_null_is_saved(bool async)
    {
        await base.Nullable_json_collection_declared_on_a_derived_type_changed_to_null_is_saved(async);

        AssertSql(
            """
@p0='[]' (Nullable = false) (Size = 2)
@p1='[]' (Nullable = false) (Size = 2)
@p2='NullableJsonDerivedParent' (Nullable = false) (Size = 25)
@p3='Derived' (Size = 7)
@p4=NULL

INSERT INTO "NullableJsonParent" ("InitializedChildren", "DerivedChildren", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3, @p4)
RETURNING "Id";
""",
            //
            """
@p0='[]' (Nullable = false) (Size = 2)
@p1='NullableJsonParent' (Nullable = false) (Size = 18)
@p2='Base' (Size = 4)
@p3=NULL

INSERT INTO "NullableJsonParent" ("InitializedChildren", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3)
RETURNING "Id";
""",
            //
            """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
WHERE "n"."Discriminator" = 'NullableJsonDerivedParent'
LIMIT 2
""",
            //
            """
@p0='[]' (Nullable = false) (Size = 2)
@p1=NULL (Nullable = false)
@p2='1'
@p3=NULL

UPDATE "NullableJsonParent" SET "InitializedChildren" = @p0, "DerivedChildren" = @p1
WHERE "Id" = @p2 AND "Token" IS NULL
RETURNING 1;
""",
            //
            """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
ORDER BY "n"."Name"
""");
    }

    public override async Task Comparing_a_nullable_json_collection_to_null_compares_the_collection(bool async)
    {
        await base.Comparing_a_nullable_json_collection_to_null_compares_the_collection(async);

        AssertSql(
            """
@p0='[{"Name":null,"Inner":null}]' (Nullable = false) (Size = 28)
@p1='{"Name":null,"Items":null}' (Nullable = false) (Size = 26)
@p2='[]' (Nullable = false) (Size = 2)
@p3='NullableJsonParent' (Nullable = false) (Size = 18)
@p4='Null' (Size = 4)
@p5=NULL

INSERT INTO "NullableJsonParent" ("Outer", "Reference", "InitializedChildren", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3, @p4, @p5)
RETURNING "Id";
""",
            //
            """
@p0='[{"Name":null,"Inner":[]}]' (Nullable = false) (Size = 26)
@p1='{"Name":null,"Items":[]}' (Nullable = false) (Size = 24)
@p2='[]' (Nullable = false) (Size = 2)
@p3='[]' (Nullable = false) (Size = 2)
@p4='NullableJsonParent' (Nullable = false) (Size = 18)
@p5='Empty' (Size = 5)
@p6=NULL

INSERT INTO "NullableJsonParent" ("Outer", "Reference", "Children", "InitializedChildren", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3, @p4, @p5, @p6)
RETURNING "Id";
""",
            //
            """
SELECT "n"."Name"
FROM "NullableJsonParent" AS "n"
WHERE "n"."Children" IS NULL
""",
            //
            """
SELECT "n"."Name"
FROM "NullableJsonParent" AS "n"
WHERE "n"."Children" IS NOT NULL
""",
            //
            """
SELECT "n"."Name"
FROM "NullableJsonParent" AS "n"
WHERE "n"."Reference" ->> 'Items' IS NULL
""",
            //
            """
SELECT "n"."Name"
FROM "NullableJsonParent" AS "n"
WHERE "n"."Reference" ->> 'Items' IS NOT NULL
""",
            //
            """
SELECT "n"."Name"
FROM "NullableJsonParent" AS "n"
WHERE EXISTS (
    SELECT 1
    FROM (
        SELECT "o"."value" ->> 'Inner' AS "Inner"
        FROM json_each("n"."Outer", '$') AS "o"
    ) AS "o0"
    WHERE "o0"."Inner" IS NULL)
""",
            //
            """
SELECT "n"."Name"
FROM "NullableJsonParent" AS "n"
WHERE EXISTS (
    SELECT 1
    FROM (
        SELECT "o"."value" ->> 'Inner' AS "Inner"
        FROM json_each("n"."Outer", '$') AS "o"
    ) AS "o0"
    WHERE "o0"."Inner" IS NOT NULL)
""",
            //
            """
SELECT "n"."Name"
FROM "NullableJsonParent" AS "n"
WHERE "n"."Children" IS NULL
""",
            //
            """
SELECT "n"."Name"
FROM "NullableJsonParent" AS "n"
WHERE "n"."Children" IS NULL
""",
            //
            """
SELECT "n"."Name"
FROM "NullableJsonParent" AS "n"
WHERE "n"."Outer" IS NULL
""",
            //
            """
SELECT "n"."Children" IS NULL
FROM "NullableJsonParent" AS "n"
ORDER BY "n"."Name"
""");
    }

    public override async Task Nullable_json_collection_stored_as_null_or_empty_is_loaded_as_null_or_empty(
        bool async,
        NullableJsonCollectionQuery queryKind)
    {
        await base.Nullable_json_collection_stored_as_null_or_empty_is_loaded_as_null_or_empty(async, queryKind);

        if (queryKind == NullableJsonCollectionQuery.Tracking)
        {
            AssertSql(
                """
@p0='[{"Name":"O1","Inner":null},{"Name":"O2","Inner":[]}]' (Nullable = false) (Size = 53)
@p1='{"Name":"R1","Items":null}' (Nullable = false) (Size = 26)
@p2='NullableJsonParent' (Nullable = false) (Size = 18)
@p3='Null' (Size = 4)
@p4=NULL

INSERT INTO "NullableJsonParent" ("Outer", "Reference", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3, @p4)
RETURNING "Id";
""",
                //
                """
@p0='{"Name":"R2","Items":[]}' (Nullable = false) (Size = 24)
@p1='[]' (Nullable = false) (Size = 2)
@p2='[]' (Nullable = false) (Size = 2)
@p3='[]' (Nullable = false) (Size = 2)
@p4='NullableJsonParent' (Nullable = false) (Size = 18)
@p5='Empty' (Size = 5)
@p6=NULL

INSERT INTO "NullableJsonParent" ("Reference", "Children", "InitializedChildren", "Outer", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3, @p4, @p5, @p6)
RETURNING "Id";
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
ORDER BY "n"."Name"
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
ORDER BY "n"."Name"
""");
        }
        else
        {
            AssertSql(
                """
@p0='[{"Name":"O1","Inner":null},{"Name":"O2","Inner":[]}]' (Nullable = false) (Size = 53)
@p1='{"Name":"R1","Items":null}' (Nullable = false) (Size = 26)
@p2='NullableJsonParent' (Nullable = false) (Size = 18)
@p3='Null' (Size = 4)
@p4=NULL

INSERT INTO "NullableJsonParent" ("Outer", "Reference", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3, @p4)
RETURNING "Id";
""",
                //
                """
@p0='{"Name":"R2","Items":[]}' (Nullable = false) (Size = 24)
@p1='[]' (Nullable = false) (Size = 2)
@p2='[]' (Nullable = false) (Size = 2)
@p3='[]' (Nullable = false) (Size = 2)
@p4='NullableJsonParent' (Nullable = false) (Size = 18)
@p5='Empty' (Size = 5)
@p6=NULL

INSERT INTO "NullableJsonParent" ("Reference", "Children", "InitializedChildren", "Outer", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3, @p4, @p5, @p6)
RETURNING "Id";
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
ORDER BY "n"."Name"
""");
        }
    }

    public override async Task Nullable_json_collection_missing_from_the_stored_json_is_loaded_as_null(bool async, bool tracking)
    {
        await base.Nullable_json_collection_missing_from_the_stored_json_is_loaded_as_null(async, tracking);

        if (tracking)
        {
            AssertSql(
                """
@p0='[{"Name":"O1","Inner":[]}]' (Nullable = false) (Size = 26)
@p1='{"Name":"R","Items":[]}' (Nullable = false) (Size = 23)
@p2='[]' (Nullable = false) (Size = 2)
@p3='NullableJsonParent' (Nullable = false) (Size = 18)
@p4='A' (Size = 1)
@p5=NULL

INSERT INTO "NullableJsonParent" ("Outer", "Reference", "InitializedChildren", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3, @p4, @p5)
RETURNING "Id";
""",
                //
                """
UPDATE "NullableJsonParent" SET "Reference" = '{"Name":"R"}'
""",
                //
                """
UPDATE "NullableJsonParent" SET "Outer" = '[{"Name":"O1"}]'
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""",
                //
                """
@p0='[]' (Nullable = false) (Size = 2)
@p2='1'
@p1='B' (Size = 1)
@p3=NULL

UPDATE "NullableJsonParent" SET "InitializedChildren" = @p0, "Name" = @p1
WHERE "Id" = @p2 AND "Token" IS NULL
RETURNING 1;
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""");
        }
        else
        {
            AssertSql(
                """
@p0='[{"Name":"O1","Inner":[]}]' (Nullable = false) (Size = 26)
@p1='{"Name":"R","Items":[]}' (Nullable = false) (Size = 23)
@p2='[]' (Nullable = false) (Size = 2)
@p3='NullableJsonParent' (Nullable = false) (Size = 18)
@p4='A' (Size = 1)
@p5=NULL

INSERT INTO "NullableJsonParent" ("Outer", "Reference", "InitializedChildren", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3, @p4, @p5)
RETURNING "Id";
""",
                //
                """
UPDATE "NullableJsonParent" SET "Reference" = '{"Name":"R"}'
""",
                //
                """
UPDATE "NullableJsonParent" SET "Outer" = '[{"Name":"O1"}]'
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""");
        }
    }

    public override async Task Save_changes_after_loading_required_json_collection_missing_from_the_stored_json(bool async)
    {
        await base.Save_changes_after_loading_required_json_collection_missing_from_the_stored_json(async);

        AssertSql(
            """
@p0='[{"Name":"O1","Inner":[]}]' (Nullable = false) (Size = 26)
@p1='{"Name":"R","Items":[]}' (Nullable = false) (Size = 23)
@p2='A' (Size = 1)

INSERT INTO "RequiredNestedJsonParent" ("Outer", "Reference", "Name")
VALUES (@p0, @p1, @p2)
RETURNING "Id";
""",
            //
            """
UPDATE "RequiredNestedJsonParent" SET "Reference" = '{"Name":"R"}'
""",
            //
            """
UPDATE "RequiredNestedJsonParent" SET "Outer" = '[{"Name":"O1"}]'
""",
            //
            """
SELECT "r"."Id", "r"."Name", "r"."Outer", "r"."Reference"
FROM "RequiredNestedJsonParent" AS "r"
LIMIT 2
""",
            //
            """
@p1='1'
@p0='B' (Size = 1)

UPDATE "RequiredNestedJsonParent" SET "Name" = @p0
WHERE "Id" = @p1
RETURNING 1;
""",
            //
            """
@p0='[{"Name":"I2"}]' (Nullable = false) (Size = 15)
@p1='[{"Name":"I1"}]' (Nullable = false) (Size = 15)
@p2='1'

UPDATE "RequiredNestedJsonParent" SET "Outer" = json_set("Outer", '$[0].Inner', json(@p0)), "Reference" = json_set("Reference", '$.Items', json(@p1))
WHERE "Id" = @p2
RETURNING 1;
""",
            //
            """
SELECT "r"."Id", "r"."Name", "r"."Outer", "r"."Reference"
FROM "RequiredNestedJsonParent" AS "r"
LIMIT 2
""");
    }

    public override async Task Nullable_json_collection_projected_directly_is_loaded_as_null_or_empty(bool async, bool nested)
    {
        await base.Nullable_json_collection_projected_directly_is_loaded_as_null_or_empty(async, nested);

        if (nested)
        {
            AssertSql(
                """
@p0='{"Name":"R1","Items":null}' (Nullable = false) (Size = 26)
@p1='[]' (Nullable = false) (Size = 2)
@p2='NullableJsonParent' (Nullable = false) (Size = 18)
@p3='Null' (Size = 4)
@p4=NULL

INSERT INTO "NullableJsonParent" ("Reference", "InitializedChildren", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3, @p4)
RETURNING "Id";
""",
                //
                """
@p0='{"Name":"R2","Items":[]}' (Nullable = false) (Size = 24)
@p1='[]' (Nullable = false) (Size = 2)
@p2='[]' (Nullable = false) (Size = 2)
@p3='NullableJsonParent' (Nullable = false) (Size = 18)
@p4='Empty' (Size = 5)
@p5=NULL

INSERT INTO "NullableJsonParent" ("Reference", "Children", "InitializedChildren", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3, @p4, @p5)
RETURNING "Id";
""",
                //
                """
SELECT "n"."Reference" ->> 'Items', "n"."Id"
FROM "NullableJsonParent" AS "n"
ORDER BY "n"."Name"
""");
        }
        else
        {
            AssertSql(
                """
@p0='{"Name":"R1","Items":null}' (Nullable = false) (Size = 26)
@p1='[]' (Nullable = false) (Size = 2)
@p2='NullableJsonParent' (Nullable = false) (Size = 18)
@p3='Null' (Size = 4)
@p4=NULL

INSERT INTO "NullableJsonParent" ("Reference", "InitializedChildren", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3, @p4)
RETURNING "Id";
""",
                //
                """
@p0='{"Name":"R2","Items":[]}' (Nullable = false) (Size = 24)
@p1='[]' (Nullable = false) (Size = 2)
@p2='[]' (Nullable = false) (Size = 2)
@p3='NullableJsonParent' (Nullable = false) (Size = 18)
@p4='Empty' (Size = 5)
@p5=NULL

INSERT INTO "NullableJsonParent" ("Reference", "Children", "InitializedChildren", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3, @p4, @p5)
RETURNING "Id";
""",
                //
                """
SELECT "n"."Children", "n"."Id"
FROM "NullableJsonParent" AS "n"
ORDER BY "n"."Name"
""");
        }
    }

    public override async Task Update_of_a_disconnected_entity_saves_the_nullness_of_a_nullable_json_collection(bool async, bool toNull)
    {
        await base.Update_of_a_disconnected_entity_saves_the_nullness_of_a_nullable_json_collection(async, toNull);

        if (toNull)
        {
            AssertSql(
                """
@p0='[]' (Nullable = false) (Size = 2)
@p1='[]' (Nullable = false) (Size = 2)
@p2='NullableJsonParent' (Nullable = false) (Size = 18)
@p3='A' (Size = 1)
@p4=NULL

INSERT INTO "NullableJsonParent" ("Children", "InitializedChildren", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3, @p4)
RETURNING "Id";
""",
                //
                """
@p0=NULL (Nullable = false)
@p1='[]' (Nullable = false) (Size = 2)
@p2=NULL (Nullable = false)
@p5='1'
@p3='A' (Size = 1)
@p4=NULL
@p6=NULL

UPDATE "NullableJsonParent" SET "Children" = @p0, "InitializedChildren" = @p1, "Outer" = @p2, "Name" = @p3, "Token" = @p4
WHERE "Id" = @p5 AND "Token" IS NULL
RETURNING 1;
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""");
        }
        else
        {
            AssertSql(
                """
@p0='[]' (Nullable = false) (Size = 2)
@p1='NullableJsonParent' (Nullable = false) (Size = 18)
@p2='A' (Size = 1)
@p3=NULL

INSERT INTO "NullableJsonParent" ("InitializedChildren", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3)
RETURNING "Id";
""",
                //
                """
@p0='[]' (Nullable = false) (Size = 2)
@p1='[]' (Nullable = false) (Size = 2)
@p2=NULL (Nullable = false)
@p5='1'
@p3='A' (Size = 1)
@p4=NULL
@p6=NULL

UPDATE "NullableJsonParent" SET "Children" = @p0, "InitializedChildren" = @p1, "Outer" = @p2, "Name" = @p3, "Token" = @p4
WHERE "Id" = @p5 AND "Token" IS NULL
RETURNING 1;
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""");
        }
    }

    public override async Task Replacing_an_owner_with_the_same_key_saves_the_nullness_of_a_nullable_json_collection(
        bool async,
        bool toNull)
    {
        await base.Replacing_an_owner_with_the_same_key_saves_the_nullness_of_a_nullable_json_collection(async, toNull);

        if (toNull)
        {
            AssertSql(
                """
@p0='[]' (Nullable = false) (Size = 2)
@p1='[]' (Nullable = false) (Size = 2)
@p2='NullableJsonParent' (Nullable = false) (Size = 18)
@p3='A' (Size = 1)
@p4=NULL

INSERT INTO "NullableJsonParent" ("Children", "InitializedChildren", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3, @p4)
RETURNING "Id";
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""",
                //
                """
@p0=NULL (Nullable = false)
@p1='[]' (Nullable = false) (Size = 2)
@p2=NULL (Nullable = false)
@p4='1'
@p3='B' (Size = 1)
@p5=NULL

UPDATE "NullableJsonParent" SET "Children" = @p0, "InitializedChildren" = @p1, "Outer" = @p2, "Name" = @p3
WHERE "Id" = @p4 AND "Token" IS NULL
RETURNING 1;
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""");
        }
        else
        {
            AssertSql(
                """
@p0='[]' (Nullable = false) (Size = 2)
@p1='NullableJsonParent' (Nullable = false) (Size = 18)
@p2='A' (Size = 1)
@p3=NULL

INSERT INTO "NullableJsonParent" ("InitializedChildren", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3)
RETURNING "Id";
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""",
                //
                """
@p0='[]' (Nullable = false) (Size = 2)
@p1='[]' (Nullable = false) (Size = 2)
@p2=NULL (Nullable = false)
@p4='1'
@p3='B' (Size = 1)
@p5=NULL

UPDATE "NullableJsonParent" SET "Children" = @p0, "InitializedChildren" = @p1, "Outer" = @p2, "Name" = @p3
WHERE "Id" = @p4 AND "Token" IS NULL
RETURNING 1;
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""");
        }
    }

    public override async Task Mixed_changes_of_nullable_json_collections_are_saved_in_one_batch(bool async)
    {
        await base.Mixed_changes_of_nullable_json_collections_are_saved_in_one_batch(async);

        AssertSql(
            """
@p0='[]' (Nullable = false) (Size = 2)
@p1='[]' (Nullable = false) (Size = 2)
@p2='NullableJsonParent' (Nullable = false) (Size = 18)
@p3='ToNull' (Size = 6)
@p4=NULL

INSERT INTO "NullableJsonParent" ("Children", "InitializedChildren", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3, @p4)
RETURNING "Id";
""",
            //
            """
@p0='[]' (Nullable = false) (Size = 2)
@p1='NullableJsonParent' (Nullable = false) (Size = 18)
@p2='ToEmpty' (Size = 7)
@p3=NULL

INSERT INTO "NullableJsonParent" ("InitializedChildren", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3)
RETURNING "Id";
""",
            //
            """
@p0='[]' (Nullable = false) (Size = 2)
@p1='[]' (Nullable = false) (Size = 2)
@p2='NullableJsonParent' (Nullable = false) (Size = 18)
@p3='OnlyName' (Size = 8)
@p4=NULL

INSERT INTO "NullableJsonParent" ("Children", "InitializedChildren", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3, @p4)
RETURNING "Id";
""",
            //
            """
@p0='[{"Name":"C1"}]' (Nullable = false) (Size = 15)
@p1='[]' (Nullable = false) (Size = 2)
@p2='NullableJsonParent' (Nullable = false) (Size = 18)
@p3='Elements' (Size = 8)
@p4=NULL

INSERT INTO "NullableJsonParent" ("Children", "InitializedChildren", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3, @p4)
RETURNING "Id";
""",
            //
            """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
""",
            //
            """
@p0=NULL (Nullable = false)
@p1='[]' (Nullable = false) (Size = 2)
@p2='1'
@p3=NULL

UPDATE "NullableJsonParent" SET "Children" = @p0, "InitializedChildren" = @p1
WHERE "Id" = @p2 AND "Token" IS NULL
RETURNING 1;
""",
            //
            """
@p0='[]' (Nullable = false) (Size = 2)
@p1='[]' (Nullable = false) (Size = 2)
@p2='2'
@p3=NULL

UPDATE "NullableJsonParent" SET "Children" = @p0, "InitializedChildren" = @p1
WHERE "Id" = @p2 AND "Token" IS NULL
RETURNING 1;
""",
            //
            """
@p0='[]' (Nullable = false) (Size = 2)
@p1='[]' (Nullable = false) (Size = 2)
@p3='3'
@p2='OnlyNameChanged' (Size = 15)
@p4=NULL

UPDATE "NullableJsonParent" SET "Children" = @p0, "InitializedChildren" = @p1, "Name" = @p2
WHERE "Id" = @p3 AND "Token" IS NULL
RETURNING 1;
""",
            //
            """
@p0='[{"Name":"C1"},{"Name":"C2"}]' (Nullable = false) (Size = 29)
@p1='[]' (Nullable = false) (Size = 2)
@p2='4'
@p3=NULL

UPDATE "NullableJsonParent" SET "Children" = @p0, "InitializedChildren" = @p1
WHERE "Id" = @p2 AND "Token" IS NULL
RETURNING 1;
""",
            //
            """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
""");
    }

    public override async Task Querying_a_tracked_entity_does_not_overwrite_a_pending_change_of_a_nullable_json_collection(
        bool async,
        bool toNull,
        bool detectChanges)
    {
        await base.Querying_a_tracked_entity_does_not_overwrite_a_pending_change_of_a_nullable_json_collection(async, toNull, detectChanges);

        if (toNull)
        {
            AssertSql(
                """
@p0='[]' (Nullable = false) (Size = 2)
@p1='[]' (Nullable = false) (Size = 2)
@p2='NullableJsonParent' (Nullable = false) (Size = 18)
@p3='A' (Size = 1)
@p4=NULL

INSERT INTO "NullableJsonParent" ("Children", "InitializedChildren", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3, @p4)
RETURNING "Id";
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""",
                //
                """
@p0=NULL (Nullable = false)
@p1='[]' (Nullable = false) (Size = 2)
@p2='1'
@p3=NULL

UPDATE "NullableJsonParent" SET "Children" = @p0, "InitializedChildren" = @p1
WHERE "Id" = @p2 AND "Token" IS NULL
RETURNING 1;
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""");
        }
        else
        {
            AssertSql(
                """
@p0='[]' (Nullable = false) (Size = 2)
@p1='NullableJsonParent' (Nullable = false) (Size = 18)
@p2='A' (Size = 1)
@p3=NULL

INSERT INTO "NullableJsonParent" ("InitializedChildren", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3)
RETURNING "Id";
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""",
                //
                """
@p0='[]' (Nullable = false) (Size = 2)
@p1='[]' (Nullable = false) (Size = 2)
@p2='1'
@p3=NULL

UPDATE "NullableJsonParent" SET "Children" = @p0, "InitializedChildren" = @p1
WHERE "Id" = @p2 AND "Token" IS NULL
RETURNING 1;
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""");
        }
    }

    public override async Task Querying_a_tracked_entity_does_not_overwrite_a_pending_change_of_a_nested_nullable_json_collection(
        bool async,
        bool inReference)
    {
        await base.Querying_a_tracked_entity_does_not_overwrite_a_pending_change_of_a_nested_nullable_json_collection(async, inReference);

        if (inReference)
        {
            AssertSql(
                """
@p0='[{"Name":"O1","Inner":null}]' (Nullable = false) (Size = 28)
@p1='{"Name":"R","Items":[]}' (Nullable = false) (Size = 23)
@p2='[]' (Nullable = false) (Size = 2)
@p3='NullableJsonParent' (Nullable = false) (Size = 18)
@p4='A' (Size = 1)
@p5=NULL

INSERT INTO "NullableJsonParent" ("Outer", "Reference", "InitializedChildren", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3, @p4, @p5)
RETURNING "Id";
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""",
                //
                """
@p0='{"Name":"R","Items":null}' (Nullable = false) (Size = 25)
@p1='[]' (Nullable = false) (Size = 2)
@p2='1'
@p3=NULL

UPDATE "NullableJsonParent" SET "Reference" = @p0, "InitializedChildren" = @p1
WHERE "Id" = @p2 AND "Token" IS NULL
RETURNING 1;
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""");
        }
        else
        {
            AssertSql(
                """
@p0='[{"Name":"O1","Inner":null}]' (Nullable = false) (Size = 28)
@p1='{"Name":"R","Items":[]}' (Nullable = false) (Size = 23)
@p2='[]' (Nullable = false) (Size = 2)
@p3='NullableJsonParent' (Nullable = false) (Size = 18)
@p4='A' (Size = 1)
@p5=NULL

INSERT INTO "NullableJsonParent" ("Outer", "Reference", "InitializedChildren", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3, @p4, @p5)
RETURNING "Id";
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""",
                //
                """
@p0='{"Name":"O1","Inner":[]}' (Nullable = false) (Size = 24)
@p1='[]' (Nullable = false) (Size = 2)
@p2='1'
@p3=NULL

UPDATE "NullableJsonParent" SET "Outer" = json_set("Outer", '$[0]', json(@p0)), "InitializedChildren" = @p1
WHERE "Id" = @p2 AND "Token" IS NULL
RETURNING 1;
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""");
        }
    }

    public override async Task Streamed_duplicate_of_a_tracked_entity_does_not_overwrite_a_change_to_a_nullable_json_collection(bool async)
    {
        await base.Streamed_duplicate_of_a_tracked_entity_does_not_overwrite_a_change_to_a_nullable_json_collection(async);

        AssertSql(
            """
@p0='[]' (Nullable = false) (Size = 2)
@p1='NullableJsonParent' (Nullable = false) (Size = 18)
@p2='A' (Size = 1)
@p3=NULL

INSERT INTO "NullableJsonParent" ("InitializedChildren", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3)
RETURNING "Id";
""",
            //
            """
@p0='[]' (Nullable = false) (Size = 2)
@p1='[]' (Nullable = false) (Size = 2)
@p2='NullableJsonParent' (Nullable = false) (Size = 18)
@p3='B' (Size = 1)
@p4=NULL

INSERT INTO "NullableJsonParent" ("Children", "InitializedChildren", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3, @p4)
RETURNING "Id";
""",
            //
            """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
CROSS JOIN "NullableJsonParent" AS "n0"
WHERE "n"."Name" = 'A'
""",
            //
            """
@p0='[]' (Nullable = false) (Size = 2)
@p1='[]' (Nullable = false) (Size = 2)
@p2='1'
@p3=NULL

UPDATE "NullableJsonParent" SET "Children" = @p0, "InitializedChildren" = @p1
WHERE "Id" = @p2 AND "Token" IS NULL
RETURNING 1;
""",
            //
            """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
WHERE "n"."Name" = 'A'
LIMIT 2
""");
    }

    public override async Task Compiled_query_enumerated_twice_does_not_overwrite_a_pending_change_of_a_nullable_json_collection(bool async)
    {
        await base.Compiled_query_enumerated_twice_does_not_overwrite_a_pending_change_of_a_nullable_json_collection(async);

        AssertSql(
            """
@p0='[]' (Nullable = false) (Size = 2)
@p1='NullableJsonParent' (Nullable = false) (Size = 18)
@p2='A' (Size = 1)
@p3=NULL

INSERT INTO "NullableJsonParent" ("InitializedChildren", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3)
RETURNING "Id";
""",
            //
            """
@p0='[]' (Nullable = false) (Size = 2)
@p1='[]' (Nullable = false) (Size = 2)
@p2='NullableJsonParent' (Nullable = false) (Size = 18)
@p3='B' (Size = 1)
@p4=NULL

INSERT INTO "NullableJsonParent" ("Children", "InitializedChildren", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3, @p4)
RETURNING "Id";
""",
            //
            """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
WHERE "n"."Name" = 'A'
""",
            //
            """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
WHERE "n"."Name" = 'A'
""",
            //
            """
@p0='[]' (Nullable = false) (Size = 2)
@p1='[]' (Nullable = false) (Size = 2)
@p2='1'
@p3=NULL

UPDATE "NullableJsonParent" SET "Children" = @p0, "InitializedChildren" = @p1
WHERE "Id" = @p2 AND "Token" IS NULL
RETURNING 1;
""",
            //
            """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
WHERE "n"."Name" = 'A'
LIMIT 2
""");
    }

    public override async Task Querying_a_tracked_entity_keeps_a_pending_null_of_a_nullable_json_collection_that_is_stored_with_elements(
        bool async)
    {
        await base.Querying_a_tracked_entity_keeps_a_pending_null_of_a_nullable_json_collection_that_is_stored_with_elements(async);

        AssertSql(
            """
@p0='[{"Name":"C1"},{"Name":"C2"}]' (Nullable = false) (Size = 29)
@p1='[]' (Nullable = false) (Size = 2)
@p2='NullableJsonParent' (Nullable = false) (Size = 18)
@p3='A' (Size = 1)
@p4=NULL

INSERT INTO "NullableJsonParent" ("Children", "InitializedChildren", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3, @p4)
RETURNING "Id";
""",
            //
            """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""",
            //
            """
@p0=NULL (Nullable = false)
@p1='[]' (Nullable = false) (Size = 2)
@p2=NULL (Nullable = false)
@p5='1'
@p3='A' (Size = 1)
@p4=NULL
@p6=NULL

UPDATE "NullableJsonParent" SET "Children" = @p0, "InitializedChildren" = @p1, "Outer" = @p2, "Name" = @p3, "Token" = @p4
WHERE "Id" = @p5 AND "Token" IS NULL
RETURNING 1;
""",
            //
            """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""");
    }

    public override async Task Querying_a_tracked_entity_keeps_the_in_memory_nullness_of_a_nullable_json_collection(
        bool async,
        bool inMemoryNull)
    {
        await base.Querying_a_tracked_entity_keeps_the_in_memory_nullness_of_a_nullable_json_collection(async, inMemoryNull);

        if (inMemoryNull)
        {
            AssertSql(
                """
@p0='[]' (Nullable = false) (Size = 2)
@p1='NullableJsonParent' (Nullable = false) (Size = 18)
@p2='A' (Size = 1)
@p3=NULL

INSERT INTO "NullableJsonParent" ("InitializedChildren", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3)
RETURNING "Id";
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""",
                //
                """
UPDATE "NullableJsonParent" SET "Children" = '[]'
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""");
        }
        else
        {
            AssertSql(
                """
@p0='[{"Name":"C1"}]' (Nullable = false) (Size = 15)
@p1='[]' (Nullable = false) (Size = 2)
@p2='NullableJsonParent' (Nullable = false) (Size = 18)
@p3='A' (Size = 1)
@p4=NULL

INSERT INTO "NullableJsonParent" ("Children", "InitializedChildren", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3, @p4)
RETURNING "Id";
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""",
                //
                """
UPDATE "NullableJsonParent" SET "Children" = NULL
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""");
        }
    }

    public override async Task Reloading_an_entity_discards_a_pending_change_of_a_nullable_json_collection(bool async, bool toNull)
    {
        await base.Reloading_an_entity_discards_a_pending_change_of_a_nullable_json_collection(async, toNull);

        if (toNull)
        {
            AssertSql(
                """
@p0='[]' (Nullable = false) (Size = 2)
@p1='[]' (Nullable = false) (Size = 2)
@p2='NullableJsonParent' (Nullable = false) (Size = 18)
@p3='A' (Size = 1)
@p4=NULL

INSERT INTO "NullableJsonParent" ("Children", "InitializedChildren", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3, @p4)
RETURNING "Id";
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""",
                //
                """
@p='1'

SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token"
FROM "NullableJsonParent" AS "n"
WHERE "n"."Id" = @p
LIMIT 1
""");
        }
        else
        {
            AssertSql(
                """
@p0='[]' (Nullable = false) (Size = 2)
@p1='NullableJsonParent' (Nullable = false) (Size = 18)
@p2='A' (Size = 1)
@p3=NULL

INSERT INTO "NullableJsonParent" ("InitializedChildren", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3)
RETURNING "Id";
""",
                //
                """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""",
                //
                """
@p='1'

SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token"
FROM "NullableJsonParent" AS "n"
WHERE "n"."Id" = @p
LIMIT 1
""");
        }
    }

    public override async Task Database_values_keep_the_nullness_of_an_optional_json_complex_property(bool async, JsonDocumentState state)
    {
        await base.Database_values_keep_the_nullness_of_an_optional_json_complex_property(async, state);

        AssertSql(
            """
@p='1'

SELECT "o"."Id", "o"."Document" ->> 'Title', "o"."Document" IS NULL
FROM "OptionalJsonDocumentOwner" AS "o"
WHERE "o"."Id" = @p
LIMIT 1
""");
    }

    public override async Task Reloading_an_entity_keeps_the_nullness_of_an_optional_json_complex_property(
        bool async,
        JsonDocumentState state,
        bool removeDocument)
    {
        await base.Reloading_an_entity_keeps_the_nullness_of_an_optional_json_complex_property(async, state, removeDocument);

        AssertSql(
            """
@p='1'

SELECT "o"."Id", "o"."Document" ->> 'Title', "o"."Document" IS NULL
FROM "OptionalJsonDocumentOwner" AS "o"
WHERE "o"."Id" = @p
LIMIT 1
""");
    }

    public override async Task Database_values_create_json_complex_objects_like_a_query(bool async, bool useDelegatingMaterializer)
    {
        await base.Database_values_create_json_complex_objects_like_a_query(async, useDelegatingMaterializer);

        AssertSql(
            """
@p='1'

SELECT "j"."Id", "j"."Document" ->> 'Title', "j"."Payload" ->> 'Title', "j"."Document" IS NULL
FROM "JsonComplexObjectsOwner" AS "j"
WHERE "j"."Id" = @p
LIMIT 1
""");
    }

    public override async Task Database_values_create_complex_objects_only_when_converted_to_an_object(bool async)
    {
        await base.Database_values_create_complex_objects_only_when_converted_to_an_object(async);

        AssertSql(
            """
@p='1'

SELECT "c"."Id", "c"."Document" ->> 'Title', "c"."Document" IS NULL
FROM "CountedJsonDocumentOwner" AS "c"
WHERE "c"."Id" = @p
LIMIT 1
""");
    }

    public override async Task Tracking_query_loads_the_discriminators_of_optional_complex_properties(
        bool async,
        bool useDelegatingMaterializer)
    {
        await base.Tracking_query_loads_the_discriminators_of_optional_complex_properties(async, useDelegatingMaterializer);

        AssertSql(
            """
@p0='1'
@p1='TableSplitDetail' (Size = 16)
@p2='Stored' (Size = 6)
@p3='TableSplitDetail' (Size = 16)
@p4='Stored payload' (Size = 14)

INSERT INTO "DiscriminatedComplexOwner" ("Id", "OptionalDetail_Discriminator", "OptionalDetail_Value", "Payload_Detail_Discriminator", "Payload_Detail_Value")
VALUES (@p0, @p1, @p2, @p3, @p4);
""",
            //
            """
SELECT "d"."Id", "d"."OptionalDetail_Discriminator", "d"."OptionalDetail_Value", "d"."Payload_Detail_Discriminator", "d"."Payload_Detail_Value"
FROM "DiscriminatedComplexOwner" AS "d"
LIMIT 2
""",
            //
            """
@p2='1'
@p0=NULL
@p1=NULL

UPDATE "DiscriminatedComplexOwner" SET "OptionalDetail_Discriminator" = @p0, "OptionalDetail_Value" = @p1
WHERE "Id" = @p2
RETURNING 1;
""",
            //
            """
SELECT "d"."Id", "d"."OptionalDetail_Discriminator", "d"."OptionalDetail_Value", "d"."Payload_Detail_Discriminator", "d"."Payload_Detail_Value"
FROM "DiscriminatedComplexOwner" AS "d"
LIMIT 2
""");
    }

    public override async Task Property_values_keep_the_complex_objects_created_by_the_materializer(bool async)
    {
        await base.Property_values_keep_the_complex_objects_created_by_the_materializer(async);

        AssertSql(
            """
@p='1'

SELECT "t"."Id", "t"."ClearedDetail_Discriminator", "t"."ClearedDetail_Value", "t"."Detail_Value", "t"."OptionalDetail_Discriminator", "t"."OptionalDetail_Value", "t"."Payload_Detail_Discriminator", "t"."Payload_Detail_Value", "t"."ClearedDetail_Discriminator" IS NULL, "t"."OptionalDetail_Discriminator" IS NULL, "t"."Payload_Detail_Discriminator" IS NULL
FROM "TableSplitComplexOwner" AS "t"
WHERE "t"."Id" = @p
LIMIT 1
""");
    }

    public override async Task Reload_restores_json_complex_collections(bool async)
    {
        await base.Reload_restores_json_complex_collections(async);

        AssertSql(
            """
@p0='{"Title":"Document","Tags":[{"Value":"T"}]}' (Nullable = false) (Size = 43)
@p1='[{"Value":"A"},{"Value":"B"}]' (Nullable = false) (Size = 29)

INSERT INTO "JsonCollectionOwner" ("Document", "Items")
VALUES (@p0, @p1)
RETURNING "Id";
""",
            //
            """
SELECT "j"."Id", "j"."Document", "j"."Items"
FROM "JsonCollectionOwner" AS "j"
""",
            //
            """
@p='1'

SELECT "j"."Id", "j"."Document" ->> 'Title', "j"."Document" IS NULL, "j"."Document" ->> 'Tags', "j"."Items"
FROM "JsonCollectionOwner" AS "j"
WHERE "j"."Id" = @p
LIMIT 1
""",
            //
            """
@p='1'

SELECT "j"."Id", "j"."Document" ->> 'Title', "j"."Document" IS NULL, "j"."Document" ->> 'Tags', "j"."Items"
FROM "JsonCollectionOwner" AS "j"
WHERE "j"."Id" = @p
LIMIT 1
""");
    }

    public override async Task Reload_clears_the_original_discriminator_when_an_optional_complex_property_is_removed(
        bool async, bool useValueTypeDiscriminator)
    {
        await base.Reload_clears_the_original_discriminator_when_an_optional_complex_property_is_removed(
            async, useValueTypeDiscriminator);

        AssertSql(
            """
@p='1'

SELECT "d"."Id", "d"."OptionalDetail_Discriminator", "d"."OptionalDetail_Value", "d"."OptionalDetail_Discriminator" IS NULL
FROM "DiscriminatedComplexOwner" AS "d"
WHERE "d"."Id" = @p
LIMIT 1
""",
            //
            """
SELECT "d"."Id", "d"."OptionalDetail_Discriminator", "d"."OptionalDetail_Value"
FROM "DiscriminatedComplexOwner" AS "d"
LIMIT 2
""");
    }

    public override async Task Database_values_keep_the_complex_objects_created_by_a_delegating_materializer_source(bool async)
    {
        await base.Database_values_keep_the_complex_objects_created_by_a_delegating_materializer_source(async);

        AssertSql(
            """
@p='1'

SELECT "t"."Id", "t"."ClearedDetail_Discriminator", "t"."ClearedDetail_Value", "t"."Detail_Value", "t"."OptionalDetail_Discriminator", "t"."OptionalDetail_Value", "t"."Payload_Detail_Discriminator", "t"."Payload_Detail_Value", "t"."ClearedDetail_Discriminator" IS NULL, "t"."OptionalDetail_Discriminator" IS NULL, "t"."Payload_Detail_Discriminator" IS NULL
FROM "TableSplitComplexOwner" AS "t"
WHERE "t"."Id" = @p
LIMIT 1
""");
    }

    public override async Task Json_collection_that_is_not_nullable_or_opted_out_stored_as_null_is_loaded_as_empty_with_initializer(
        bool async)
    {
        await base.Json_collection_that_is_not_nullable_or_opted_out_stored_as_null_is_loaded_as_empty_with_initializer(async);

        AssertSql(
            """
INSERT INTO "NotNullableJsonParent"
DEFAULT VALUES
RETURNING "Id";
""",
            //
            """
SELECT "n"."Id", "n"."Children", "n"."OptedOutChildren", "n"."RequiredChildren"
FROM "NotNullableJsonParent" AS "n"
LIMIT 2
""");
    }

    public override async Task Json_collection_that_is_opted_out_of_being_nullable_set_to_null_is_not_saved_as_null(bool async)
    {
        await base.Json_collection_that_is_opted_out_of_being_nullable_set_to_null_is_not_saved_as_null(async);

        AssertSql(
            """
@p0='[]' (Nullable = false) (Size = 2)
@p1='[]' (Nullable = false) (Size = 2)
@p2='[]' (Nullable = false) (Size = 2)

INSERT INTO "NotNullableJsonParent" ("Children", "OptedOutChildren", "RequiredChildren")
VALUES (@p0, @p1, @p2)
RETURNING "Id";
""",
            //
            """
SELECT "n"."Id", "n"."Children", "n"."OptedOutChildren", "n"."RequiredChildren"
FROM "NotNullableJsonParent" AS "n"
LIMIT 2
""",
            //
            """
SELECT "n"."Id", "n"."Children", "n"."OptedOutChildren", "n"."RequiredChildren"
FROM "NotNullableJsonParent" AS "n"
LIMIT 2
""");
    }

    public override async Task Nullable_json_collection_with_a_coercing_setter_loaded_as_null_has_no_changes(bool async)
    {
        await base.Nullable_json_collection_with_a_coercing_setter_loaded_as_null_has_no_changes(async);

        AssertSql(
            """
@p0='[]' (Nullable = false) (Size = 2)
@p1='A' (Size = 1)

INSERT INTO "CoercingNullableJsonParent" ("Children", "Name")
VALUES (@p0, @p1)
RETURNING "Id";
""",
            //
            """
UPDATE "CoercingNullableJsonParent" SET "Children" = NULL
""",
            //
            """
SELECT "c"."Id", "c"."Name", "c"."Children"
FROM "CoercingNullableJsonParent" AS "c"
LIMIT 2
""");
    }

    public override async Task Nullable_json_collection_with_an_inverse_owner_navigation_stored_as_null_is_loaded_as_null(
        bool async,
        NullableJsonCollectionQuery queryKind)
    {
        await base.Nullable_json_collection_with_an_inverse_owner_navigation_stored_as_null_is_loaded_as_null(async, queryKind);

        AssertSql(
            """
@p0='[{"Name":"O2","Inner":[{"Name":"I1"}]}]' (Nullable = false) (Size = 39)
@p1='[{"Name":"C1"}]' (Nullable = false) (Size = 15)
@p2='Elements' (Size = 8)

INSERT INTO "JsonOwnerParent" ("Outer", "Children", "Name")
VALUES (@p0, @p1, @p2)
RETURNING "Id";
""",
            //
            """
@p0='[{"Name":"O1","Inner":null}]' (Nullable = false) (Size = 28)
@p1='Null' (Size = 4)

INSERT INTO "JsonOwnerParent" ("Outer", "Name")
VALUES (@p0, @p1)
RETURNING "Id";
""",
            //
            """
SELECT "j"."Id", "j"."Name", "j"."Children", "j"."Outer"
FROM "JsonOwnerParent" AS "j"
ORDER BY "j"."Name"
""");
    }

    public override async Task Nullable_json_collection_of_an_owner_loaded_from_several_rows_is_not_changed_by_the_later_rows(
        bool async,
        bool splitQuery)
    {
        await base.Nullable_json_collection_of_an_owner_loaded_from_several_rows_is_not_changed_by_the_later_rows(async, splitQuery);

        if (splitQuery)
        {
            AssertSql(
                """
@p0='Null' (Size = 4)

INSERT INTO "NullableJsonBlog" ("Name")
VALUES (@p0)
RETURNING "Id";
""",
                //
                """
@p0='[{"Name":"C1"}]' (Nullable = false) (Size = 15)
@p1='Elements' (Size = 8)

INSERT INTO "NullableJsonBlog" ("Children", "Name")
VALUES (@p0, @p1)
RETURNING "Id";
""",
                //
                """
@p2='1'
@p3='P1' (Size = 2)

INSERT INTO "NullableJsonPost" ("BlogId", "Title")
VALUES (@p2, @p3)
RETURNING "Id";
""",
                //
                """
@p0='1'
@p1='P2' (Size = 2)

INSERT INTO "NullableJsonPost" ("BlogId", "Title")
VALUES (@p0, @p1)
RETURNING "Id";
""",
                //
                """
@p0='2'
@p1='P3' (Size = 2)

INSERT INTO "NullableJsonPost" ("BlogId", "Title")
VALUES (@p0, @p1)
RETURNING "Id";
""",
                //
                """
@p0='2'
@p1='P4' (Size = 2)

INSERT INTO "NullableJsonPost" ("BlogId", "Title")
VALUES (@p0, @p1)
RETURNING "Id";
""",
                //
                """
SELECT "n"."Id", "n"."Name", "n"."Children"
FROM "NullableJsonBlog" AS "n"
ORDER BY "n"."Name", "n"."Id"
""",
                //
                """
SELECT "n0"."Id", "n0"."BlogId", "n0"."Title", "n"."Id"
FROM "NullableJsonBlog" AS "n"
INNER JOIN "NullableJsonPost" AS "n0" ON "n"."Id" = "n0"."BlogId"
ORDER BY "n"."Name", "n"."Id"
""");
        }
        else
        {
            AssertSql(
                """
@p0='Null' (Size = 4)

INSERT INTO "NullableJsonBlog" ("Name")
VALUES (@p0)
RETURNING "Id";
""",
                //
                """
@p0='[{"Name":"C1"}]' (Nullable = false) (Size = 15)
@p1='Elements' (Size = 8)

INSERT INTO "NullableJsonBlog" ("Children", "Name")
VALUES (@p0, @p1)
RETURNING "Id";
""",
                //
                """
@p2='1'
@p3='P1' (Size = 2)

INSERT INTO "NullableJsonPost" ("BlogId", "Title")
VALUES (@p2, @p3)
RETURNING "Id";
""",
                //
                """
@p0='1'
@p1='P2' (Size = 2)

INSERT INTO "NullableJsonPost" ("BlogId", "Title")
VALUES (@p0, @p1)
RETURNING "Id";
""",
                //
                """
@p0='2'
@p1='P3' (Size = 2)

INSERT INTO "NullableJsonPost" ("BlogId", "Title")
VALUES (@p0, @p1)
RETURNING "Id";
""",
                //
                """
@p0='2'
@p1='P4' (Size = 2)

INSERT INTO "NullableJsonPost" ("BlogId", "Title")
VALUES (@p0, @p1)
RETURNING "Id";
""",
                //
                """
SELECT "n"."Id", "n"."Name", "n"."Children", "n0"."Id", "n0"."BlogId", "n0"."Title"
FROM "NullableJsonBlog" AS "n"
LEFT JOIN "NullableJsonPost" AS "n0" ON "n"."Id" = "n0"."BlogId"
ORDER BY "n"."Name", "n"."Id"
""");
        }
    }

    public override async Task Nullable_json_collection_with_elements_set_to_null_is_saved_when_orphans_are_deleted_on_SaveChanges(
        bool async)
    {
        await base.Nullable_json_collection_with_elements_set_to_null_is_saved_when_orphans_are_deleted_on_SaveChanges(async);

        AssertSql(
            """
@p0='[{"Name":"C1"},{"Name":"C2"}]' (Nullable = false) (Size = 29)
@p1='[]' (Nullable = false) (Size = 2)
@p2='NullableJsonParent' (Nullable = false) (Size = 18)
@p3='A' (Size = 1)
@p4=NULL

INSERT INTO "NullableJsonParent" ("Children", "InitializedChildren", "Discriminator", "Name", "Token")
VALUES (@p0, @p1, @p2, @p3, @p4)
RETURNING "Id";
""",
            //
            """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""",
            //
            """
@p0=NULL (Nullable = false)
@p1='[]' (Nullable = false) (Size = 2)
@p2='1'
@p3=NULL

UPDATE "NullableJsonParent" SET "Children" = @p0, "InitializedChildren" = @p1
WHERE "Id" = @p2 AND "Token" IS NULL
RETURNING 1;
""",
            //
            """
SELECT "n"."Id", "n"."Discriminator", "n"."Name", "n"."Token", "n"."Children", "n"."InitializedChildren", "n"."Outer", "n"."Reference", "n"."DerivedChildren"
FROM "NullableJsonParent" AS "n"
LIMIT 2
""");
    }

    public override async Task Nullable_json_collection_of_a_notifying_entity_changed_from_empty_to_null_is_saved(
        bool async,
        ChangeTrackingStrategy strategy)
    {
        await base.Nullable_json_collection_of_a_notifying_entity_changed_from_empty_to_null_is_saved(async, strategy);

        AssertSql(
            """
@p0='[]' (Nullable = false) (Size = 2)
@p1='[]' (Nullable = false) (Size = 2)
@p2='A' (Size = 1)

INSERT INTO "NotifyingNullableJsonParent" ("Children", "InitializedChildren", "Name")
VALUES (@p0, @p1, @p2)
RETURNING "Id";
""",
            //
            """
SELECT "n"."Id", "n"."Name", "n"."Children", "n"."InitializedChildren", "n"."Outer"
FROM "NotifyingNullableJsonParent" AS "n"
LIMIT 2
""",
            //
            """
@p0=NULL (Nullable = false)
@p1='[]' (Nullable = false) (Size = 2)
@p2='1'

UPDATE "NotifyingNullableJsonParent" SET "Children" = @p0, "InitializedChildren" = @p1
WHERE "Id" = @p2
RETURNING 1;
""",
            //
            """
SELECT "n"."Id", "n"."Name", "n"."Children", "n"."InitializedChildren", "n"."Outer"
FROM "NotifyingNullableJsonParent" AS "n"
LIMIT 2
""");
    }

    public override async Task Nullable_json_collection_of_a_notifying_entity_replaced_between_null_and_populated_is_saved(
        bool async,
        ChangeTrackingStrategy strategy,
        bool toNull)
    {
        await base.Nullable_json_collection_of_a_notifying_entity_replaced_between_null_and_populated_is_saved(async, strategy, toNull);

        if (toNull)
        {
            AssertSql(
                """
@p0='[{"Name":"C1"},{"Name":"C2"}]' (Nullable = false) (Size = 29)
@p1='[]' (Nullable = false) (Size = 2)
@p2='A' (Size = 1)

INSERT INTO "NotifyingNullableJsonParent" ("Children", "InitializedChildren", "Name")
VALUES (@p0, @p1, @p2)
RETURNING "Id";
""",
                //
                """
SELECT "n"."Id", "n"."Name", "n"."Children", "n"."InitializedChildren", "n"."Outer"
FROM "NotifyingNullableJsonParent" AS "n"
LIMIT 2
""",
                //
                """
@p0=NULL (Nullable = false)
@p1='[]' (Nullable = false) (Size = 2)
@p2='1'

UPDATE "NotifyingNullableJsonParent" SET "Children" = @p0, "InitializedChildren" = @p1
WHERE "Id" = @p2
RETURNING 1;
""",
                //
                """
SELECT "n"."Id", "n"."Name", "n"."Children", "n"."InitializedChildren", "n"."Outer"
FROM "NotifyingNullableJsonParent" AS "n"
LIMIT 2
""");
        }
        else
        {
            AssertSql(
                """
@p0='[]' (Nullable = false) (Size = 2)
@p1='A' (Size = 1)

INSERT INTO "NotifyingNullableJsonParent" ("InitializedChildren", "Name")
VALUES (@p0, @p1)
RETURNING "Id";
""",
                //
                """
SELECT "n"."Id", "n"."Name", "n"."Children", "n"."InitializedChildren", "n"."Outer"
FROM "NotifyingNullableJsonParent" AS "n"
LIMIT 2
""",
                //
                """
@p0='[{"Name":"C3"},{"Name":"C4"}]' (Nullable = false) (Size = 29)
@p1='[]' (Nullable = false) (Size = 2)
@p2='1'

UPDATE "NotifyingNullableJsonParent" SET "Children" = @p0, "InitializedChildren" = @p1
WHERE "Id" = @p2
RETURNING 1;
""",
                //
                """
SELECT "n"."Id", "n"."Name", "n"."Children", "n"."InitializedChildren", "n"."Outer"
FROM "NotifyingNullableJsonParent" AS "n"
LIMIT 2
""");
        }
    }

    public override async Task Nullable_json_collection_of_a_notifying_entity_loaded_by_a_query_is_notified_of_added_and_removed_elements(
        bool async,
        ChangeTrackingStrategy strategy)
    {
        await base.Nullable_json_collection_of_a_notifying_entity_loaded_by_a_query_is_notified_of_added_and_removed_elements(async, strategy);

        AssertSql(
            """
@p0='[{"Name":"C1"},{"Name":"C2"}]' (Nullable = false) (Size = 29)
@p1='[]' (Nullable = false) (Size = 2)
@p2='A' (Size = 1)

INSERT INTO "NotifyingNullableJsonParent" ("Children", "InitializedChildren", "Name")
VALUES (@p0, @p1, @p2)
RETURNING "Id";
""",
            //
            """
@p0='[]' (Nullable = false) (Size = 2)
@p1='[]' (Nullable = false) (Size = 2)
@p2='B' (Size = 1)

INSERT INTO "NotifyingNullableJsonParent" ("Children", "InitializedChildren", "Name")
VALUES (@p0, @p1, @p2)
RETURNING "Id";
""",
            //
            """
SELECT "n"."Id", "n"."Name", "n"."Children", "n"."InitializedChildren", "n"."Outer"
FROM "NotifyingNullableJsonParent" AS "n"
ORDER BY "n"."Name"
""",
            //
            """
@p0='[{"Name":"C2"},{"Name":"C3"}]' (Nullable = false) (Size = 29)
@p1='[]' (Nullable = false) (Size = 2)
@p2='1'

UPDATE "NotifyingNullableJsonParent" SET "Children" = @p0, "InitializedChildren" = @p1
WHERE "Id" = @p2
RETURNING 1;
""",
            //
            """
@p0='[{"Name":"D1"}]' (Nullable = false) (Size = 15)
@p1='[]' (Nullable = false) (Size = 2)
@p2='2'

UPDATE "NotifyingNullableJsonParent" SET "Children" = @p0, "InitializedChildren" = @p1
WHERE "Id" = @p2
RETURNING 1;
""",
            //
            """
SELECT "n"."Id", "n"."Name", "n"."Children", "n"."InitializedChildren", "n"."Outer"
FROM "NotifyingNullableJsonParent" AS "n"
ORDER BY "n"."Name"
""");
    }

    public override async Task Nullable_json_collections_of_a_notifying_entity_stored_as_null_stay_null_when_tracked(
        bool async,
        ChangeTrackingStrategy strategy)
    {
        await base.Nullable_json_collections_of_a_notifying_entity_stored_as_null_stay_null_when_tracked(async, strategy);

        AssertSql(
            """
@p0='[{"Name":"I1","Inner":null},{"Name":"I2","Inner":[]}]' (Nullable = false) (Size = 53)
@p1='[]' (Nullable = false) (Size = 2)
@p2='A' (Size = 1)

INSERT INTO "NotifyingNullableJsonParent" ("Outer", "InitializedChildren", "Name")
VALUES (@p0, @p1, @p2)
RETURNING "Id";
""",
            //
            """
SELECT "n"."Id", "n"."Name", "n"."Children", "n"."InitializedChildren", "n"."Outer"
FROM "NotifyingNullableJsonParent" AS "n"
LIMIT 2
""",
            //
            """
@p0='[]' (Nullable = false) (Size = 2)
@p2='1'
@p1='B' (Size = 1)

UPDATE "NotifyingNullableJsonParent" SET "InitializedChildren" = @p0, "Name" = @p1
WHERE "Id" = @p2
RETURNING 1;
""",
            //
            """
SELECT "n"."Id", "n"."Name", "n"."Children", "n"."InitializedChildren", "n"."Outer"
FROM "NotifyingNullableJsonParent" AS "n"
LIMIT 2
""");
    }

    public override async Task Nullable_json_collection_of_a_notifying_entity_with_an_initializer_loaded_as_null_has_no_changes(
        bool async,
        ChangeTrackingStrategy strategy)
    {
        await base.Nullable_json_collection_of_a_notifying_entity_with_an_initializer_loaded_as_null_has_no_changes(async, strategy);

        AssertSql(
            """
@p0='[]' (Nullable = false) (Size = 2)
@p1='A' (Size = 1)

INSERT INTO "NotifyingNullableJsonParent" ("InitializedChildren", "Name")
VALUES (@p0, @p1)
RETURNING "Id";
""",
            //
            """
UPDATE "NotifyingNullableJsonParent" SET "InitializedChildren" = NULL
""",
            //
            """
SELECT "n"."Id", "n"."Name", "n"."Children", "n"."InitializedChildren", "n"."Outer"
FROM "NotifyingNullableJsonParent" AS "n"
LIMIT 2
""");
    }

    public override async Task Optional_json_complex_property_with_an_initializer_stored_as_null_is_loaded_as_null(bool async)
    {
        await base.Optional_json_complex_property_with_an_initializer_stored_as_null_is_loaded_as_null(async);

        AssertSql(
            """
@p0=NULL (Nullable = false)
@p1=NULL (Nullable = false)
@p2='Null' (Size = 4)

INSERT INTO "InitializedJsonDocumentParent" ("Document", "StructDocument", "Name")
VALUES (@p0, @p1, @p2)
RETURNING "Id";
""",
            //
            """
@p0='{"Title":"Stored","Inner":null}' (Nullable = false) (Size = 31)
@p1='{"Title":"Stored","Inner":null}' (Nullable = false) (Size = 31)
@p2='Stored' (Size = 6)

INSERT INTO "InitializedJsonDocumentParent" ("Document", "StructDocument", "Name")
VALUES (@p0, @p1, @p2)
RETURNING "Id";
""",
            //
            """
@p0='{"Title":"StoredInner","Inner":{"Value":"Stored"}}' (Nullable = false) (Size = 50)
@p1='{"Title":"StoredInner","Inner":{"Value":"Stored"}}' (Nullable = false) (Size = 50)
@p2='StoredInner' (Size = 11)

INSERT INTO "InitializedJsonDocumentParent" ("Document", "StructDocument", "Name")
VALUES (@p0, @p1, @p2)
RETURNING "Id";
""",
            //
            """
SELECT "i"."Id", "i"."Name", "i"."Document", "i"."StructDocument"
FROM "InitializedJsonDocumentParent" AS "i"
ORDER BY "i"."Name"
""",
            //
            """
@p='1'

SELECT "i"."Id", "i"."Name", "i"."Document" ->> 'Title', "i"."Document" ->> '$.Inner.Value', "i"."StructDocument" ->> 'Title', "i"."StructDocument" ->> '$.Inner.Value', "i"."Document" IS NULL, "i"."Document" ->> 'Inner' IS NULL, "i"."StructDocument" IS NULL, "i"."StructDocument" ->> 'Inner' IS NULL
FROM "InitializedJsonDocumentParent" AS "i"
WHERE "i"."Id" = @p
LIMIT 1
""",
            //
            """
@p='2'

SELECT "i"."Id", "i"."Name", "i"."Document" ->> 'Title', "i"."Document" ->> '$.Inner.Value', "i"."StructDocument" ->> 'Title', "i"."StructDocument" ->> '$.Inner.Value', "i"."Document" IS NULL, "i"."Document" ->> 'Inner' IS NULL, "i"."StructDocument" IS NULL, "i"."StructDocument" ->> 'Inner' IS NULL
FROM "InitializedJsonDocumentParent" AS "i"
WHERE "i"."Id" = @p
LIMIT 1
""",
            //
            """
@p='3'

SELECT "i"."Id", "i"."Name", "i"."Document" ->> 'Title', "i"."Document" ->> '$.Inner.Value', "i"."StructDocument" ->> 'Title', "i"."StructDocument" ->> '$.Inner.Value', "i"."Document" IS NULL, "i"."Document" ->> 'Inner' IS NULL, "i"."StructDocument" IS NULL, "i"."StructDocument" ->> 'Inner' IS NULL
FROM "InitializedJsonDocumentParent" AS "i"
WHERE "i"."Id" = @p
LIMIT 1
""",
            //
            """
SELECT "i"."Id", "i"."Name", "i"."Document", "i"."StructDocument"
FROM "InitializedJsonDocumentParent" AS "i"
ORDER BY "i"."Name"
""");
    }

    protected override ITestStoreFactory NonSharedTestStoreFactory
        => SqliteTestStoreFactory.Instance;
}
