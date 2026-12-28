// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Sqlite.Internal;
using Microsoft.EntityFrameworkCore.TestModels.ExecuteMergeModel;

namespace Microsoft.EntityFrameworkCore.BulkUpdates;

#pragma warning disable EF9107 // ExecuteMerge is experimental

public class ExecuteMergeSqliteTest : ExecuteMergeRelationalTestBase<ExecuteMergeSqliteFixture>
{
    public ExecuteMergeSqliteTest(ExecuteMergeSqliteFixture fixture, ITestOutputHelper testOutputHelper)
        : base(fixture)
    {
        Fixture.TestSqlLoggerFactory.Clear();
        Fixture.TestSqlLoggerFactory.SetTestOutputHelper(testOutputHelper);
    }

    [Fact]
    public virtual void Check_all_tests_overridden()
        => TestHelpers.AssertAllMethodsOverridden(GetType());

    public override async Task Do_nothing_inserts_new_and_ignores_conflict(bool async)
    {
        await base.Do_nothing_inserts_new_and_ignores_conflict(async);

        AssertSql(
            """
@p_c0_1='1'
@p_c1_1='ignored' (Size = 7)
@p_c2_1=NULL
@p_c0_2='3'
@p_c1_2='Blog3' (Size = 5)
@p_c2_2=NULL

INSERT INTO "Blogs" ("Id", "Name", "Note")
SELECT "s"."c0", "s"."c1", "s"."c2"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1", @p_c2_1 AS "c2" UNION ALL VALUES (@p_c0_2, @p_c1_2, @p_c2_2)) AS "s"
WHERE true
ON CONFLICT ("Id") DO NOTHING;
""",
            //
            """
SELECT "b"."Id", "b"."Name", "b"."Note"
FROM "Blogs" AS "b"
ORDER BY "b"."Id"
""");
    }

    public override async Task Do_nothing_match_on_unique_column(bool async)
    {
        await base.Do_nothing_match_on_unique_column(async);

        AssertSql(
            """
@p_c0_1='Blog1' (Size = 5)
@p_c1_1='5'
@p_c2_1=NULL
@p_c0_2='Blog3' (Size = 5)
@p_c1_2='3'
@p_c2_2=NULL

INSERT INTO "Blogs" ("Id", "Name", "Note")
SELECT "s"."c1", "s"."c0", "s"."c2"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1", @p_c2_1 AS "c2" UNION ALL VALUES (@p_c0_2, @p_c1_2, @p_c2_2)) AS "s"
WHERE true
ON CONFLICT ("Name") DO NOTHING;
""",
            //
            """
SELECT "b"."Id", "b"."Name", "b"."Note"
FROM "Blogs" AS "b"
ORDER BY "b"."Id"
""");
    }

    public override async Task When_matched_updates_and_inserts(bool async)
    {
        await base.When_matched_updates_and_inserts(async);

        AssertSql(
            """
@p_c0_1='1'
@p_c1_1='mon' (Size = 3)
@p_c2_1='3'
@p_c0_2='2'
@p_c1_2='tue' (Size = 3)
@p_c2_2='7'

INSERT INTO "Visits" ("UserId", "Day", "Visits")
SELECT "s"."c0", "s"."c1", "s"."c2"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1", @p_c2_1 AS "c2" UNION ALL VALUES (@p_c0_2, @p_c1_2, @p_c2_2)) AS "s"
WHERE true
ON CONFLICT ("UserId", "Day") DO UPDATE SET
"Visits" = excluded."Visits";
""",
            //
            """
SELECT "v"."UserId", "v"."Day", "v"."Visits"
FROM "Visits" AS "v"
ORDER BY "v"."UserId"
""");
    }

    public override async Task With_multiple_match_calls(bool async)
    {
        await base.With_multiple_match_calls(async);

        AssertSql(
            """
@p_c0_1='1'
@p_c1_1='mon' (Size = 3)
@p_c2_1='3'
@p_c0_2='2'
@p_c1_2='tue' (Size = 3)
@p_c2_2='7'

INSERT INTO "Visits" ("UserId", "Day", "Visits")
SELECT "s"."c0", "s"."c1", "s"."c2"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1", @p_c2_1 AS "c2" UNION ALL VALUES (@p_c0_2, @p_c1_2, @p_c2_2)) AS "s"
WHERE true
ON CONFLICT ("UserId", "Day") DO UPDATE SET
"Visits" = excluded."Visits";
""",
            //
            """
SELECT "v"."UserId", "v"."Day", "v"."Visits"
FROM "Visits" AS "v"
ORDER BY "v"."UserId"
""");
    }

    public override async Task Match_uses_source_key_selector(bool async)
    {
        await base.Match_uses_source_key_selector(async);

        AssertSql(
            """
@p_c0_1='1'
@p_c1_1='50'
@p_c0_2='2'
@p_c1_2='70'

INSERT INTO "Accounts" ("Id", "Balance", "ExternalId")
SELECT "s"."c0", "s"."c1", "s"."c0"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1" UNION ALL VALUES (@p_c0_2, @p_c1_2)) AS "s"
WHERE true
ON CONFLICT ("Id") DO UPDATE SET
"Balance" = excluded."Balance";
""",
            //
            """
SELECT "a"."Id", "a"."Balance", "a"."ExternalId"
FROM "Accounts" AS "a"
ORDER BY "a"."Id"
""");
    }

    public override async Task When_matched_reads_custom_match_source_member(bool async)
    {
        await base.When_matched_reads_custom_match_source_member(async);

        AssertSql(
            """
@p_c0_1='1'
@p_c1_1='50'
@p_c0_2='2'
@p_c1_2='70'

INSERT INTO "Accounts" ("Id", "Balance", "ExternalId")
SELECT "s"."c0", "s"."c1", "s"."c0"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1" UNION ALL VALUES (@p_c0_2, @p_c1_2)) AS "s"
WHERE true
ON CONFLICT ("Id") DO UPDATE SET
"ExternalId" = excluded."Id";
""",
            //
            """
SELECT "a"."Id", "a"."Balance", "a"."ExternalId"
FROM "Accounts" AS "a"
ORDER BY "a"."Id"
""");
    }

    public override async Task When_not_matched_uses_explicit_insert_setters(bool async)
    {
        await base.When_not_matched_uses_explicit_insert_setters(async);

        AssertSql(
            """
@p_c0_1='1'
@p_c1_1='ignored' (Size = 7)
@p_c0_2='3'
@p_c1_2='Blog3' (Size = 5)

INSERT INTO "Blogs" ("Id", "Name")
SELECT "s"."c0", "s"."c1"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1" UNION ALL VALUES (@p_c0_2, @p_c1_2)) AS "s"
WHERE true
ON CONFLICT ("Id") DO NOTHING;
""",
            //
            """
SELECT "b"."Id", "b"."Name", "b"."Note"
FROM "Blogs" AS "b"
WHERE "b"."Id" = 3
LIMIT 2
""",
            //
            """
SELECT "b"."Id", "b"."Name", "b"."Note"
FROM "Blogs" AS "b"
WHERE "b"."Id" = 1
LIMIT 2
""");
    }

    public override async Task When_matched_and_when_not_matched_together(bool async)
    {
        await base.When_matched_and_when_not_matched_together(async);

        AssertSql(
            """
@p='INS' (Size = 3)
@p1_c0_1='1'
@p1_c1_1='Updated' (Size = 7)
@p1_c0_2='3'
@p1_c1_2='Blog3' (Size = 5)

INSERT INTO "Blogs" ("Id", "Name", "Note")
SELECT "s"."c0", "s"."c1", @p
FROM (SELECT @p1_c0_1 AS "c0", @p1_c1_1 AS "c1" UNION ALL VALUES (@p1_c0_2, @p1_c1_2)) AS "s"
WHERE true
ON CONFLICT ("Id") DO UPDATE SET
"Name" = excluded."Name";
""",
            //
            """
SELECT "b"."Id", "b"."Name", "b"."Note"
FROM "Blogs" AS "b"
WHERE "b"."Id" <> 2
ORDER BY "b"."Id"
""");
    }

    public override async Task When_matched_reads_dto_only_source_member(bool async)
    {
        await base.When_matched_reads_dto_only_source_member(async);

        AssertSql(
            """
@p_c0_1='1'
@p_c1_1='Updated' (Size = 7)
@p_c0_2='3'
@p_c1_2='Blog3' (Size = 5)

INSERT INTO "Blogs" ("Id", "Name")
SELECT "s"."c0", "s"."c1"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1" UNION ALL VALUES (@p_c0_2, @p_c1_2)) AS "s"
WHERE true
ON CONFLICT ("Id") DO UPDATE SET
"Name" = excluded."Name";
""",
            //
            """
SELECT "b"."Id", "b"."Name", "b"."Note"
FROM "Blogs" AS "b"
ORDER BY "b"."Id"
""");
    }

    public override async Task Source_member_used_for_converted_and_unconverted_properties(bool async)
    {
        await base.Source_member_used_for_converted_and_unconverted_properties(async);

        AssertSql(
            """
@p_c0_1='1'
@p_c1_1='#5' (Nullable = false) (Size = 2)
@p_c2_1='5'
@p_c0_2='2'
@p_c1_2='#7' (Nullable = false) (Size = 2)
@p_c2_2='7'

INSERT INTO "Measurements" ("Id", "ConvertedValue", "Value")
SELECT "s"."c0", "s"."c1", "s"."c2"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1", @p_c2_1 AS "c2" UNION ALL VALUES (@p_c0_2, @p_c1_2, @p_c2_2)) AS "s"
WHERE true
ON CONFLICT ("Id") DO UPDATE SET
"Value" = excluded."Value",
"ConvertedValue" = excluded."ConvertedValue";
""",
            //
            """
SELECT "m"."Id", "m"."ConvertedValue", "m"."Value"
FROM "Measurements" AS "m"
ORDER BY "m"."Id"
""");
    }

    public override async Task With_empty_when_matched_leaves_matched_rows_unchanged(bool async)
    {
        await base.With_empty_when_matched_leaves_matched_rows_unchanged(async);

        AssertSql(
            """
@p_c0_1='1'
@p_c1_1='ignored' (Size = 7)
@p_c2_1=NULL
@p_c0_2='3'
@p_c1_2='Blog3' (Size = 5)
@p_c2_2=NULL

INSERT INTO "Blogs" ("Id", "Name", "Note")
SELECT "s"."c0", "s"."c1", "s"."c2"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1", @p_c2_1 AS "c2" UNION ALL VALUES (@p_c0_2, @p_c1_2, @p_c2_2)) AS "s"
WHERE true
ON CONFLICT ("Id") DO NOTHING;
""",
            //
            """
SELECT "b"."Id", "b"."Name", "b"."Note"
FROM "Blogs" AS "b"
ORDER BY "b"."Id"
""");
    }

    public override async Task When_matched_with_constant_value(bool async)
    {
        await base.When_matched_with_constant_value(async);

        AssertSql(
            """
@p1_c0_1='1'
@p1_c1_1='mon' (Size = 3)
@p1_c2_1='3'
@p='0'

INSERT INTO "Visits" ("UserId", "Day", "Visits")
SELECT "s"."c0", "s"."c1", "s"."c2"
FROM (SELECT @p1_c0_1 AS "c0", @p1_c1_1 AS "c1", @p1_c2_1 AS "c2") AS "s"
WHERE true
ON CONFLICT ("UserId", "Day") DO UPDATE SET
"Visits" = @p;
""",
            //
            """
SELECT "v"."UserId", "v"."Day", "v"."Visits"
FROM "Visits" AS "v"
LIMIT 2
""");
    }

    public override async Task When_not_matched_with_constant_value(bool async)
    {
        await base.When_not_matched_with_constant_value(async);

        AssertSql(
            """
@p='CONST' (Size = 5)
@p1_c0_1='3'

INSERT INTO "Blogs" ("Id", "Name")
SELECT "s"."c0", @p
FROM (SELECT @p1_c0_1 AS "c0") AS "s"
WHERE true
ON CONFLICT ("Id") DO NOTHING;
""",
            //
            """
SELECT "b"."Id", "b"."Name", "b"."Note"
FROM "Blogs" AS "b"
WHERE "b"."Id" = 3
LIMIT 2
""");
    }

    public override async Task Default_insert_reads_same_named_members_from_dto_source(bool async)
    {
        await base.Default_insert_reads_same_named_members_from_dto_source(async);

        AssertSql(
            """
@p_c0_1='1'
@p_c1_1='ignored' (Size = 7)
@p_c2_1=NULL
@p_c0_2='3'
@p_c1_2='Blog3' (Size = 5)
@p_c2_2='hi' (Size = 2)

INSERT INTO "Blogs" ("Id", "Name", "Note")
SELECT "s"."c0", "s"."c1", "s"."c2"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1", @p_c2_1 AS "c2" UNION ALL VALUES (@p_c0_2, @p_c1_2, @p_c2_2)) AS "s"
WHERE true
ON CONFLICT ("Id") DO NOTHING;
""",
            //
            """
SELECT "b"."Id", "b"."Name", "b"."Note"
FROM "Blogs" AS "b"
WHERE "b"."Id" = 3
LIMIT 2
""");
    }

    public override async Task With_empty_source(bool async)
    {
        await base.With_empty_source(async);

        AssertSql(
            """
INSERT INTO "Blogs" ("Id", "Name", "Note")
SELECT "s"."c0", "s"."c1", "s"."c2"
FROM (
    SELECT NULL AS "c0", NULL AS "c1", NULL AS "c2"
    WHERE 0
) AS "s"
WHERE true
ON CONFLICT ("Id") DO NOTHING;
""",
            //
            """
SELECT COUNT(*)
FROM "Blogs" AS "b"
""");
    }

    public override async Task Reused_source_collection_uses_current_values(bool async)
    {
        await base.Reused_source_collection_uses_current_values(async);

        AssertSql(
            """
@p_c0_1='3'
@p_c1_1='Blog3' (Size = 5)
@p_c2_1=NULL

INSERT INTO "Blogs" ("Id", "Name", "Note")
SELECT "s"."c0", "s"."c1", "s"."c2"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1", @p_c2_1 AS "c2") AS "s"
WHERE true
ON CONFLICT ("Id") DO NOTHING;
""",
            //
            """
@p_c0_1='4'
@p_c1_1='Blog4' (Size = 5)
@p_c2_1=NULL
@p_c0_2='5'
@p_c1_2='Blog5' (Size = 5)
@p_c2_2=NULL

INSERT INTO "Blogs" ("Id", "Name", "Note")
SELECT "s"."c0", "s"."c1", "s"."c2"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1", @p_c2_1 AS "c2" UNION ALL VALUES (@p_c0_2, @p_c1_2, @p_c2_2)) AS "s"
WHERE true
ON CONFLICT ("Id") DO NOTHING;
""",
            //
            """
SELECT "b"."Id", "b"."Name", "b"."Note"
FROM "Blogs" AS "b"
ORDER BY "b"."Id"
""");
    }

    public override async Task Queryable_source_inserts_rows(bool async)
    {
        await base.Queryable_source_inserts_rows(async);

        AssertSql(
            """
@p_c0_1='3'
@p_c1_1='Blog3' (Size = 5)
@p_c2_1=NULL

INSERT INTO "Blogs" ("Id", "Name", "Note")
SELECT "s"."c0", "s"."c1", "s"."c2"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1", @p_c2_1 AS "c2") AS "s"
WHERE true
ON CONFLICT ("Id") DO NOTHING;
""",
            //
            """
SELECT "b"."Id", "b"."Name", "b"."Note"
FROM "Blogs" AS "b"
WHERE "b"."Id" = 3
LIMIT 2
""");
    }

    public override async Task Query_source_throws(bool async)
    {
        await base.Query_source_throws(async);

        AssertSql();
    }

    public override async Task Returning_with_queryable_source(bool async)
    {
        await base.Returning_with_queryable_source(async);

        AssertSql(
            """
@p_c0_1='3'
@p_c1_1='Blog3' (Size = 5)
@p_c2_1=NULL

INSERT INTO "Blogs" ("Id", "Name", "Note")
SELECT "s"."c0", "s"."c1", "s"."c2"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1", @p_c2_1 AS "c2") AS "s"
WHERE true
ON CONFLICT ("Id") DO NOTHING
RETURNING "Id";
""");
    }

    public override async Task Returning_does_not_enumerate_source_until_executed()
    {
        await base.Returning_does_not_enumerate_source_until_executed();

        AssertSql(
            """
@p_c0_1='3'
@p_c1_1='Blog3' (Size = 5)
@p_c2_1=NULL
@p_c0_2='4'
@p_c1_2='Blog4' (Size = 5)
@p_c2_2=NULL

INSERT INTO "Blogs" ("Id", "Name", "Note")
SELECT "s"."c0", "s"."c1", "s"."c2"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1", @p_c2_1 AS "c2" UNION ALL VALUES (@p_c0_2, @p_c1_2, @p_c2_2)) AS "s"
WHERE true
ON CONFLICT ("Id") DO NOTHING
RETURNING "Id";
""");
    }

    public override async Task Returning_can_be_enumerated_twice()
    {
        await base.Returning_can_be_enumerated_twice();

        AssertSql(
            """
@p_c0_1='1'
@p_c1_1='Updated' (Size = 7)
@p_c2_1=NULL
@p_c0_2='3'
@p_c1_2='Blog3' (Size = 5)
@p_c2_2=NULL

INSERT INTO "Blogs" ("Id", "Name", "Note")
SELECT "s"."c0", "s"."c1", "s"."c2"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1", @p_c2_1 AS "c2" UNION ALL VALUES (@p_c0_2, @p_c1_2, @p_c2_2)) AS "s"
WHERE true
ON CONFLICT ("Id") DO UPDATE SET
"Name" = excluded."Name"
RETURNING "Id";
""",
            //
            """
@p_c0_1='1'
@p_c1_1='Updated' (Size = 7)
@p_c2_1=NULL
@p_c0_2='3'
@p_c1_2='Blog3' (Size = 5)
@p_c2_2=NULL

INSERT INTO "Blogs" ("Id", "Name", "Note")
SELECT "s"."c0", "s"."c1", "s"."c2"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1", @p_c2_1 AS "c2" UNION ALL VALUES (@p_c0_2, @p_c1_2, @p_c2_2)) AS "s"
WHERE true
ON CONFLICT ("Id") DO UPDATE SET
"Name" = excluded."Name"
RETURNING "Id";
""");
    }

    public override async Task Returning_async_can_be_enumerated_twice()
    {
        await base.Returning_async_can_be_enumerated_twice();

        AssertSql(
            """
@p_c0_1='1'
@p_c1_1='Updated' (Size = 7)
@p_c2_1=NULL
@p_c0_2='3'
@p_c1_2='Blog3' (Size = 5)
@p_c2_2=NULL

INSERT INTO "Blogs" ("Id", "Name", "Note")
SELECT "s"."c0", "s"."c1", "s"."c2"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1", @p_c2_1 AS "c2" UNION ALL VALUES (@p_c0_2, @p_c1_2, @p_c2_2)) AS "s"
WHERE true
ON CONFLICT ("Id") DO UPDATE SET
"Name" = excluded."Name"
RETURNING "Id";
""",
            //
            """
@p_c0_1='1'
@p_c1_1='Updated' (Size = 7)
@p_c2_1=NULL
@p_c0_2='3'
@p_c1_2='Blog3' (Size = 5)
@p_c2_2=NULL

INSERT INTO "Blogs" ("Id", "Name", "Note")
SELECT "s"."c0", "s"."c1", "s"."c2"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1", @p_c2_1 AS "c2" UNION ALL VALUES (@p_c0_2, @p_c1_2, @p_c2_2)) AS "s"
WHERE true
ON CONFLICT ("Id") DO UPDATE SET
"Name" = excluded."Name"
RETURNING "Id";
""");
    }

    public override async Task Returning_projects_affected_rows(bool async)
    {
        await base.Returning_projects_affected_rows(async);

        AssertSql(
            """
@p_c0_1='1'
@p_c1_1='mon' (Size = 3)
@p_c2_1='3'
@p_c0_2='2'
@p_c1_2='tue' (Size = 3)
@p_c2_2='7'

INSERT INTO "Visits" ("UserId", "Day", "Visits")
SELECT "s"."c0", "s"."c1", "s"."c2"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1", @p_c2_1 AS "c2" UNION ALL VALUES (@p_c0_2, @p_c1_2, @p_c2_2)) AS "s"
WHERE true
ON CONFLICT ("UserId", "Day") DO UPDATE SET
"Visits" = excluded."Visits"
RETURNING "UserId", "Visits";
""");
    }

    public override async Task Returning_projects_scalars(bool async)
    {
        await base.Returning_projects_scalars(async);

        AssertSql(
            """
@p_c0_1='1'
@p_c1_1='Updated' (Size = 7)
@p_c2_1=NULL
@p_c0_2='3'
@p_c1_2='Blog3' (Size = 5)
@p_c2_2=NULL

INSERT INTO "Blogs" ("Id", "Name", "Note")
SELECT "s"."c0", "s"."c1", "s"."c2"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1", @p_c2_1 AS "c2" UNION ALL VALUES (@p_c0_2, @p_c1_2, @p_c2_2)) AS "s"
WHERE true
ON CONFLICT ("Id") DO UPDATE SET
"Name" = excluded."Name"
RETURNING "Id";
""",
            //
            """
SELECT "b"."Id", "b"."Name", "b"."Note"
FROM "Blogs" AS "b"
WHERE "b"."Id" = 1
LIMIT 2
""");
    }

    public override async Task Returning_with_do_nothing_returns_only_inserted_rows(bool async)
    {
        await base.Returning_with_do_nothing_returns_only_inserted_rows(async);

        AssertSql(
            """
@p_c0_1='1'
@p_c1_1='Blog1' (Size = 5)
@p_c2_1=NULL
@p_c0_2='3'
@p_c1_2='Blog3' (Size = 5)
@p_c2_2=NULL

INSERT INTO "Blogs" ("Id", "Name", "Note")
SELECT "s"."c0", "s"."c1", "s"."c2"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1", @p_c2_1 AS "c2" UNION ALL VALUES (@p_c0_2, @p_c1_2, @p_c2_2)) AS "s"
WHERE true
ON CONFLICT ("Id") DO NOTHING
RETURNING "Id";
""");
    }

    public override async Task Returning_reads_null_column_as_default(bool async)
    {
        await base.Returning_reads_null_column_as_default(async);

        AssertSql(
            """
@p_c0_1='3'
@p_c1_1='Blog3' (Size = 5)
@p_c2_1=NULL

INSERT INTO "Blogs" ("Id", "Name", "Note")
SELECT "s"."c0", "s"."c1", "s"."c2"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1", @p_c2_1 AS "c2") AS "s"
WHERE true
ON CONFLICT ("Id") DO NOTHING
RETURNING "Note";
""");
    }

    public override async Task Returning_with_buffering(bool async)
    {
        await base.Returning_with_buffering(async);

        AssertSql(
            """
@p_c0_1='1'
@p_c1_1='Updated' (Size = 7)
@p_c2_1=NULL
@p_c0_2='3'
@p_c1_2='Blog3' (Size = 5)
@p_c2_2=NULL

INSERT INTO "Blogs" ("Id", "Name", "Note")
SELECT "s"."c0", "s"."c1", "s"."c2"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1", @p_c2_1 AS "c2" UNION ALL VALUES (@p_c0_2, @p_c1_2, @p_c2_2)) AS "s"
WHERE true
ON CONFLICT ("Id") DO UPDATE SET
"Name" = excluded."Name"
RETURNING "Id", "Name", "Note";
""");
    }

    public override async Task Empty_match_throws(bool async)
    {
        await base.Empty_match_throws(async);

        AssertSql();
    }

    public override async Task Repeated_when_matched_throws(bool async)
    {
        await base.Repeated_when_matched_throws(async);

        AssertSql();
    }

    public override async Task Repeated_when_not_matched_throws(bool async)
    {
        await base.Repeated_when_not_matched_throws(async);

        AssertSql();
    }

    public override async Task Default_insert_skips_computed_columns(bool async)
    {
        await base.Default_insert_skips_computed_columns(async);

        AssertSql(
            """
@p0='1'
@p1='100'

INSERT INTO "Gadgets" ("Id", "Price")
VALUES (@p0, @p1)
RETURNING "Tax";
""",
            //
            """
@p_c0_1='1'
@p_c1_1='200'
@p_c0_2='2'
@p_c1_2='500'

INSERT INTO "Gadgets" ("Id", "Price")
SELECT "s"."c0", "s"."c1"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1" UNION ALL VALUES (@p_c0_2, @p_c1_2)) AS "s"
WHERE true
ON CONFLICT ("Id") DO UPDATE SET
"Price" = excluded."Price";
""",
            //
            """
SELECT "g"."Id", "g"."Price", "g"."Tax"
FROM "Gadgets" AS "g"
ORDER BY "g"."Id"
""");
    }

    public override async Task Match_on_computed_column_throws(bool async)
    {
        await base.Match_on_computed_column_throws(async);

        AssertSql();
    }

    public override async Task When_not_matched_with_computed_values(bool async)
    {
        await base.When_not_matched_with_computed_values(async);

        AssertSql(
            """
@p_c0_1='3'
@p_c1_1='INS-BLOG3' (Size = 9)
@p_c2_1='none' (Size = 4)
@p_c0_2='4'
@p_c1_2='INS-BLOG4' (Size = 9)
@p_c2_2='Note4' (Size = 5)

INSERT INTO "Blogs" ("Id", "Name", "Note")
SELECT "s"."c0", "s"."c1", "s"."c2"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1", @p_c2_1 AS "c2" UNION ALL VALUES (@p_c0_2, @p_c1_2, @p_c2_2)) AS "s"
WHERE true
ON CONFLICT ("Id") DO NOTHING;
""",
            //
            """
SELECT "b"."Id", "b"."Name", "b"."Note"
FROM "Blogs" AS "b"
WHERE "b"."Id" > 2
ORDER BY "b"."Id"
""");
    }

    public override async Task Match_with_computed_source_key(bool async)
    {
        await base.Match_with_computed_source_key(async);

        AssertSql(
            """
@p_c0_1='1'
@p_c1_1='7'
@p_c2_1='-99'
@p_c0_2='102'
@p_c1_2='8'
@p_c2_2='2'

INSERT INTO "Accounts" ("Id", "Balance", "ExternalId")
SELECT "s"."c0", "s"."c1", "s"."c2"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1", @p_c2_1 AS "c2" UNION ALL VALUES (@p_c0_2, @p_c1_2, @p_c2_2)) AS "s"
WHERE true
ON CONFLICT ("Id") DO NOTHING;
""",
            //
            """
SELECT "a"."Id", "a"."Balance", "a"."ExternalId"
FROM "Accounts" AS "a"
ORDER BY "a"."Id"
""");
    }

    public override async Task When_matched_with_function(bool async)
    {
        await base.When_matched_with_function(async);

        AssertSql(
            """
@p_c0_1='1'
@p_c1_1='x' (Size = 1)
@p_c2_1=NULL

INSERT INTO "Blogs" ("Id", "Name", "Note")
SELECT "s"."c0", "s"."c1", "s"."c2"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1", @p_c2_1 AS "c2") AS "s"
WHERE true
ON CONFLICT ("Id") DO UPDATE SET
"Name" = upper("Name");
""",
            //
            """
SELECT "b"."Id", "b"."Name", "b"."Note"
FROM "Blogs" AS "b"
WHERE "b"."Id" = 1
LIMIT 2
""");
    }

    public override async Task When_matched_with_operator(bool async)
    {
        await base.When_matched_with_operator(async);

        AssertSql(
            """
@p_c0_1='1'
@p_c1_1='mon' (Size = 3)
@p_c2_1='3'
@p_c0_2='2'
@p_c1_2='tue' (Size = 3)
@p_c2_2='7'

INSERT INTO "Visits" ("UserId", "Day", "Visits")
SELECT "s"."c0", "s"."c1", "s"."c2"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1", @p_c2_1 AS "c2" UNION ALL VALUES (@p_c0_2, @p_c1_2, @p_c2_2)) AS "s"
WHERE true
ON CONFLICT ("UserId", "Day") DO UPDATE SET
"Visits" = "Visits" + excluded."Visits";
""",
            //
            """
SELECT "v"."UserId", "v"."Day", "v"."Visits"
FROM "Visits" AS "v"
ORDER BY "v"."UserId"
""");
    }

    public override async Task When_matched_with_captured_variable_in_computed_value(bool async)
    {
        await base.When_matched_with_captured_variable_in_computed_value(async);

        AssertSql(
            """
@p_c0_1='1'
@p_c1_1='20'
@p_c2_1='10'
@bonus='5'

INSERT INTO "Accounts" ("Id", "Balance", "ExternalId")
SELECT "s"."c0", "s"."c1", "s"."c2"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1", @p_c2_1 AS "c2") AS "s"
WHERE true
ON CONFLICT ("Id") DO UPDATE SET
"Balance" = "Balance" + excluded."Balance" * 2 + @bonus;
""",
            //
            """
SELECT "a"."Id", "a"."Balance", "a"."ExternalId"
FROM "Accounts" AS "a"
LIMIT 2
""");
    }

    public override async Task Nested_source_members(bool async)
    {
        await base.Nested_source_members(async);

        AssertSql(
            """
@p_c0_1='1'
@p_c1_1='10'
@p_c2_1='5'
@p_c0_2='2'
@p_c1_2='20'
@p_c2_2='7'

INSERT INTO "Accounts" ("Id", "ExternalId", "Balance")
SELECT "s"."c0", "s"."c1", "s"."c2"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1", @p_c2_1 AS "c2" UNION ALL VALUES (@p_c0_2, @p_c1_2, @p_c2_2)) AS "s"
WHERE true
ON CONFLICT ("Id") DO UPDATE SET
"Balance" = "Balance" + excluded."Balance";
""",
            //
            """
SELECT "a"."Id", "a"."Balance", "a"."ExternalId"
FROM "Accounts" AS "a"
ORDER BY "a"."Id"
""");
    }

    public override async Task Nested_source_member_with_null_intermediate_throws(bool async)
    {
        await base.Nested_source_member_with_null_intermediate_throws(async);

        AssertSql(
            """
SELECT EXISTS (
    SELECT 1
    FROM "Blogs" AS "b"
    WHERE "b"."Id" > 2)
""");
    }

    public override async Task Members_of_source_values(bool async)
    {
        await base.Members_of_source_values(async);

        AssertSql(
            """
@p_c0_1='1'
@p_c1_1='mon' (Size = 3)
@p_c2_1='3'
@p_c0_2='2'
@p_c1_2='tue' (Size = 3)
@p_c2_2='7'

INSERT INTO "Visits" ("UserId", "Day", "Visits")
SELECT "s"."c0", "s"."c1", "s"."c2"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1", @p_c2_1 AS "c2" UNION ALL VALUES (@p_c0_2, @p_c1_2, @p_c2_2)) AS "s"
WHERE true
ON CONFLICT ("UserId", "Day") DO UPDATE SET
"Visits" = "Visits" + length(excluded."Day");
""",
            //
            """
SELECT "v"."UserId", "v"."Day", "v"."Visits"
FROM "Visits" AS "v"
ORDER BY "v"."UserId"
""");
    }

    public override async Task Source_member_of_type_mapped_by_value_converter(bool async)
    {
        await base.Source_member_of_type_mapped_by_value_converter(async);

        AssertSql(
            """
@p0='1'
@p1='A1' (Nullable = false) (Size = 2)
@p2='10'

INSERT INTO "Shipments" ("Id", "Code", "Weight")
VALUES (@p0, @p1, @p2);
""",
            //
            """
@p_c0_1='A1' (Nullable = false) (Size = 2)
@p_c1_1='5'
@p_c2_1='20'
@p_c0_2='B2' (Nullable = false) (Size = 2)
@p_c1_2='2'
@p_c2_2='30'

INSERT INTO "Shipments" ("Id", "Code", "Weight")
SELECT "s0"."c1", "s0"."c0", "s0"."c2"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1", @p_c2_1 AS "c2" UNION ALL VALUES (@p_c0_2, @p_c1_2, @p_c2_2)) AS "s0"
WHERE true
ON CONFLICT ("Code") DO UPDATE SET
"Weight" = "Weight" + excluded."Weight";
""",
            //
            """
SELECT "s"."Id", "s"."Code", "s"."Weight"
FROM "Shipments" AS "s"
ORDER BY "s"."Id"
""");
    }

    public override async Task When_matched_uses_csharp_null_semantics(bool async)
    {
        await base.When_matched_uses_csharp_null_semantics(async);

        AssertSql(
            """
@p_c0_1='1'
@p_c1_1='x' (Size = 1)
@p_c2_1=NULL
@p_c0_2='2'
@p_c1_2='y' (Size = 1)
@p_c2_2='Other' (Size = 5)

INSERT INTO "Blogs" ("Id", "Name", "Note")
SELECT "s"."c0", "s"."c1", "s"."c2"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1", @p_c2_1 AS "c2" UNION ALL VALUES (@p_c0_2, @p_c1_2, @p_c2_2)) AS "s"
WHERE true
ON CONFLICT ("Id") DO UPDATE SET
"Note" = CASE
    WHEN "Note" = excluded."Note" OR ("Note" IS NULL AND excluded."Note" IS NULL) THEN 'same'
    ELSE 'different'
END;
""",
            //
            """
SELECT "b"."Id", "b"."Name", "b"."Note"
FROM "Blogs" AS "b"
ORDER BY "b"."Id"
""");
    }

    public override async Task When_matched_equals_calls_compare_through_column_converter(bool async)
    {
        await base.When_matched_equals_calls_compare_through_column_converter(async);

        AssertSql(
            """
@p_c0_1='1'
@p_c1_1='1'
@p_c2_1='#1' (Nullable = false) (Size = 2)

INSERT INTO "Measurements" ("Id", "Value", "ConvertedValue")
SELECT "s"."c0", "s"."c1", "s"."c2"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1", @p_c2_1 AS "c2") AS "s"
WHERE true
ON CONFLICT ("Id") DO UPDATE SET
"Value" = CASE
    WHEN "ConvertedValue" = excluded."ConvertedValue" THEN 10
    ELSE 20
END,
"ConvertedValue" = CASE
    WHEN "ConvertedValue" = excluded."ConvertedValue" THEN '#30'
    ELSE '#40'
END;
""",
            //
            """
SELECT "m"."Id", "m"."ConvertedValue", "m"."Value"
FROM "Measurements" AS "m"
LIMIT 2
""");
    }

    public override async Task When_matched_compare_to_compares_through_column_converter(bool async)
    {
        await base.When_matched_compare_to_compares_through_column_converter(async);

        AssertSql(
            """
@p_c0_1='1'
@p_c1_1='1'
@p_c2_1='#1' (Nullable = false) (Size = 2)

INSERT INTO "Measurements" ("Id", "Value", "ConvertedValue")
SELECT "s"."c0", "s"."c1", "s"."c2"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1", @p_c2_1 AS "c2") AS "s"
WHERE true
ON CONFLICT ("Id") DO UPDATE SET
"Value" = CASE
    WHEN "ConvertedValue" = excluded."ConvertedValue" THEN 10
    ELSE 20
END;
""",
            //
            """
SELECT "m"."Id", "m"."ConvertedValue", "m"."Value"
FROM "Measurements" AS "m"
LIMIT 2
""");
    }

    public override async Task Source_values_in_functions(bool async)
    {
        await base.Source_values_in_functions(async);

        AssertSql(
            """
@p_c0_1='1'
@p_c1_1='Blog1' (Size = 5)
@p_c2_1=' n1 ' (Size = 4)
@p_c0_2='3'
@p_c1_2='Blog3' (Size = 5)
@p_c2_2=' n3 ' (Size = 4)

INSERT INTO "Blogs" ("Id", "Name", "Note")
SELECT "s"."c0", "s"."c1", "s"."c2"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1", @p_c2_1 AS "c2" UNION ALL VALUES (@p_c0_2, @p_c1_2, @p_c2_2)) AS "s"
WHERE true
ON CONFLICT ("Id") DO UPDATE SET
"Note" = upper(excluded."Note");
""",
            //
            """
SELECT "b"."Id", "b"."Name", "b"."Note"
FROM "Blogs" AS "b"
WHERE "b"."Id" <> 2
ORDER BY "b"."Id"
""");
    }

    public override async Task When_matched_source_member_in_computed_value_not_inserted_unchanged_throws(bool async)
    {
        await base.When_matched_source_member_in_computed_value_not_inserted_unchanged_throws(async);

        AssertSql();
    }

    public override async Task Shadow_and_indexer_properties(bool async)
    {
        await base.Shadow_and_indexer_properties(async);

        AssertSql(
            """
@p0='1'
@p1='3'
@p2='draft' (Size = 5)
@p3='Doc1' (Nullable = false) (Size = 4)
@p4='1'

INSERT INTO "Documents" ("Id", "Revision", "Tag", "Title", "Version")
VALUES (@p0, @p1, @p2, @p3, @p4);
""",
            //
            """
@p='1'
@unboxed_p1='new' (Size = 3)
@p2_c0_1='1'
@p2_c1_1='Doc1' (Size = 4)
@p2_c2_1='0'
@p2_c0_2='2'
@p2_c1_2='Doc2' (Size = 4)
@p2_c2_2='0'

INSERT INTO "Documents" ("Id", "Title", "Version", "Revision", "Tag")
SELECT "s"."c0", "s"."c1", "s"."c2", @p, @unboxed_p1
FROM (SELECT @p2_c0_1 AS "c0", @p2_c1_1 AS "c1", @p2_c2_1 AS "c2" UNION ALL VALUES (@p2_c0_2, @p2_c1_2, @p2_c2_2)) AS "s"
WHERE true
ON CONFLICT ("Id") DO UPDATE SET
"Revision" = "Revision" + 1,
"Tag" = COALESCE("Tag", '') || '-updated';
""",
            //
            """
SELECT "d"."Revision", "d"."Tag"
FROM "Documents" AS "d"
ORDER BY "d"."Id"
""");
    }

    public override async Task Concurrency_token_is_not_checked_and_can_be_set_explicitly(bool async)
    {
        await base.Concurrency_token_is_not_checked_and_can_be_set_explicitly(async);

        AssertSql(
            """
@p0='1'
@p1='0'
@p2=NULL
@p3='Doc1' (Nullable = false) (Size = 4)
@p4='5'

INSERT INTO "Documents" ("Id", "Revision", "Tag", "Title", "Version")
VALUES (@p0, @p1, @p2, @p3, @p4);
""",
            //
            """
@p='0'
@p1_c0_1='1'
@p1_c1_1='Doc1-updated' (Size = 12)
@p1_c2_1='1'

INSERT INTO "Documents" ("Id", "Title", "Version", "Revision")
SELECT "s"."c0", "s"."c1", "s"."c2", @p
FROM (SELECT @p1_c0_1 AS "c0", @p1_c1_1 AS "c1", @p1_c2_1 AS "c2") AS "s"
WHERE true
ON CONFLICT ("Id") DO UPDATE SET
"Title" = excluded."Title",
"Version" = "Version" + 1;
""",
            //
            """
SELECT "d"."Id", "d"."Revision", "d"."Tag", "d"."Title", "d"."Version"
FROM "Documents" AS "d"
LIMIT 2
""");
    }

    public override async Task When_matched_constant_of_incompatible_type_is_not_inlined(bool async)
    {
        await base.When_matched_constant_of_incompatible_type_is_not_inlined(async);

        AssertSql(
            """
SELECT "v"."UserId", "v"."Day", "v"."Visits"
FROM "Visits" AS "v"
LIMIT 2
""");
    }

    public override async Task When_matched_source_member_inserted_with_other_converter_throws(bool async)
    {
        await base.When_matched_source_member_inserted_with_other_converter_throws(async);

        AssertSql();
    }

    public override async Task When_not_matched_with_narrowing_conversion_is_evaluated_on_client(bool async)
    {
        await base.When_not_matched_with_narrowing_conversion_is_evaluated_on_client(async);

        AssertSql(
            """
@p_c0_1='2'
@p_c1_1='44'
@p_c2_1='#300' (Nullable = false) (Size = 4)

INSERT INTO "Measurements" ("Id", "Value", "ConvertedValue")
SELECT "s"."c0", "s"."c1", "s"."c2"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1", @p_c2_1 AS "c2") AS "s"
WHERE true
ON CONFLICT ("Id") DO NOTHING;
""",
            //
            """
SELECT "m"."Id", "m"."ConvertedValue", "m"."Value"
FROM "Measurements" AS "m"
WHERE "m"."Id" = 2
LIMIT 2
""");
    }

    public override async Task Match_with_narrowing_target_conversion_throws(bool async)
    {
        await base.Match_with_narrowing_target_conversion_throws(async);

        AssertSql();
    }

    public override async Task Match_with_constructed_key_of_type_mapped_by_value_converter(bool async)
    {
        await base.Match_with_constructed_key_of_type_mapped_by_value_converter(async);

        AssertSql(
            """
@p0='1'
@p1='A1' (Nullable = false) (Size = 2)
@p2='10'

INSERT INTO "Shipments" ("Id", "Code", "Weight")
VALUES (@p0, @p1, @p2);
""",
            //
            """
@p_c0_1='A1' (Nullable = false) (Size = 2)
@p_c1_1='5'
@p_c2_1='20'
@p_c0_2='B2' (Nullable = false) (Size = 2)
@p_c1_2='2'
@p_c2_2='30'

INSERT INTO "Shipments" ("Id", "Code", "Weight")
SELECT "s0"."c1", "s0"."c0", "s0"."c2"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1", @p_c2_1 AS "c2" UNION ALL VALUES (@p_c0_2, @p_c1_2, @p_c2_2)) AS "s0"
WHERE true
ON CONFLICT ("Code") DO UPDATE SET
"Weight" = "Weight" + excluded."Weight";
""",
            //
            """
SELECT "s"."Id", "s"."Code", "s"."Weight"
FROM "Shipments" AS "s"
ORDER BY "s"."Id"
""");
    }

    public override async Task Match_and_insert_without_source_values(bool async)
    {
        await base.Match_and_insert_without_source_values(async);

        AssertSql(
            """
@p2='3'
@p4_c0_1='1'
@p='matched' (Size = 7)

INSERT INTO "Blogs" ("Id", "Name")
SELECT @p2, 'Blog1' COLLATE "BINARY"
FROM (SELECT @p4_c0_1 AS "c0") AS "s"
WHERE true
ON CONFLICT ("Name") DO UPDATE SET
"Note" = @p;
""",
            //
            """
SELECT "b"."Id", "b"."Name", "b"."Note"
FROM "Blogs" AS "b"
ORDER BY "b"."Id"
""");
    }

    public override async Task Captured_variable_named_like_source_column_parameter(bool async)
    {
        await base.Captured_variable_named_like_source_column_parameter(async);

        AssertSql(
            """
@p_c01_1='1'
@p_c1_1='Blog1' (Size = 5)
@p_c2_1=NULL
@p_c0='captured' (Size = 8)

INSERT INTO "Blogs" ("Id", "Name", "Note")
SELECT "s"."c0", "s"."c1", "s"."c2"
FROM (SELECT @p_c01_1 AS "c0", @p_c1_1 AS "c1", @p_c2_1 AS "c2") AS "s"
WHERE true
ON CONFLICT ("Id") DO UPDATE SET
"Note" = @p_c0;
""",
            //
            """
SELECT "b"."Id", "b"."Name", "b"."Note"
FROM "Blogs" AS "b"
WHERE "b"."Id" = 1
LIMIT 2
""");
    }

    public override async Task When_matched_with_method_on_source_value(bool async)
    {
        await base.When_matched_with_method_on_source_value(async);

        AssertSql(
            """
@p_c0_1='1'
@p_c1_1='  Blog1-new  ' (Size = 13)
@p_c2_1=NULL

INSERT INTO "Blogs" ("Id", "Name", "Note")
SELECT "s"."c0", "s"."c1", "s"."c2"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1", @p_c2_1 AS "c2") AS "s"
WHERE true
ON CONFLICT ("Id") DO UPDATE SET
"Name" = trim(excluded."Name");
""",
            //
            """
SELECT "b"."Id", "b"."Name", "b"."Note"
FROM "Blogs" AS "b"
WHERE "b"."Id" = 1
LIMIT 2
""");
    }

    public override async Task When_matched_constant_parameter_of_incompatible_type_throws(bool async)
    {
        await base.When_matched_constant_parameter_of_incompatible_type_throws(async);

        AssertSql(
            """
SELECT "v"."UserId", "v"."Day", "v"."Visits"
FROM "Visits" AS "v"
LIMIT 2
""");
    }

    public override async Task When_not_matched_boxed_parameter_of_incompatible_type_throws(bool async)
    {
        await base.When_not_matched_boxed_parameter_of_incompatible_type_throws(async);

        AssertSql(
            """
SELECT COUNT(*)
FROM "Visits" AS "v"
""");
    }

    public override async Task Match_with_narrowing_source_conversion_is_evaluated_on_client(bool async)
    {
        await base.Match_with_narrowing_source_conversion_is_evaluated_on_client(async);

        AssertSql(
            """
@p_c0_1='44'
@p_c1_1='10'
@p_c2_1='300'

INSERT INTO "Accounts" ("Id", "Balance", "ExternalId")
SELECT "s"."c0", "s"."c1", "s"."c2"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1", @p_c2_1 AS "c2") AS "s"
WHERE true
ON CONFLICT ("Id") DO NOTHING;
""",
            //
            """
SELECT "a"."Id", "a"."Balance", "a"."ExternalId"
FROM "Accounts" AS "a"
WHERE "a"."Id" = 44
LIMIT 2
""");
    }

    public override async Task When_not_matched_without_setters_throws(bool async)
    {
        await base.When_not_matched_without_setters_throws(async);

        AssertSql();
    }

    public override async Task When_not_matched_duplicate_property_throws(bool async)
    {
        await base.When_not_matched_duplicate_property_throws(async);

        AssertSql();
    }

    public override async Task When_matched_duplicate_property_throws(bool async)
    {
        await base.When_matched_duplicate_property_throws(async);

        AssertSql();
    }

    public override async Task When_not_matched_computed_property_throws(bool async)
    {
        await base.When_not_matched_computed_property_throws(async);

        AssertSql();
    }

    public override async Task When_not_matched_setters_omit_match_column_throws(bool async)
    {
        await base.When_not_matched_setters_omit_match_column_throws(async);

        AssertSql();
    }

    public override async Task When_not_matched_match_column_from_other_source_member_throws(bool async)
    {
        await base.When_not_matched_match_column_from_other_source_member_throws(async);

        AssertSql();
    }

    public override async Task When_not_matched_primary_key_from_other_source_member_throws(bool async)
    {
        await base.When_not_matched_primary_key_from_other_source_member_throws(async);

        AssertSql();
    }

    public override async Task When_not_matched_match_column_from_constant_throws(bool async)
    {
        await base.When_not_matched_match_column_from_constant_throws(async);

        AssertSql();
    }

    public override async Task When_matched_source_member_not_inserted_unchanged_throws(bool async)
    {
        await base.When_matched_source_member_not_inserted_unchanged_throws(async);

        AssertSql();
    }

    public override async Task When_matched_nested_member_with_same_name_as_entity_property_throws(bool async)
    {
        await base.When_matched_nested_member_with_same_name_as_entity_property_throws(async);

        AssertSql();
    }

    public override async Task When_not_matched_nested_member_with_same_name_as_entity_property_throws(bool async)
    {
        await base.When_not_matched_nested_member_with_same_name_as_entity_property_throws(async);

        AssertSql();
    }

    public override async Task Duplicate_match_column_throws(bool async)
    {
        await base.Duplicate_match_column_throws(async);

        AssertSql();
    }

    public override async Task Returning_selector_without_target_columns_throws(bool async)
    {
        await base.Returning_selector_without_target_columns_throws(async);

        AssertSql();
    }

    public override async Task Returning_selector_with_captured_variable(bool async)
    {
        await base.Returning_selector_with_captured_variable(async);

        AssertSql(
            """
@p_c0_1='3'
@p_c1_1='Blog3' (Size = 5)
@p_c2_1=NULL
@prefix='Prefix-' (Size = 7)

INSERT INTO "Blogs" ("Id", "Name", "Note")
SELECT "s"."c0", "s"."c1", "s"."c2"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1", @p_c2_1 AS "c2") AS "s"
WHERE true
ON CONFLICT ("Id") DO NOTHING
RETURNING "Id", @prefix || "Name";
""");
    }

    public override async Task Returning_with_translated_and_client_evaluated_values(bool async)
    {
        await base.Returning_with_translated_and_client_evaluated_values(async);

        AssertSql(
            """
@p_c0_1='3'
@p_c1_1='Blog3' (Size = 5)
@p_c2_1=NULL
@p_c0_2='4'
@p_c1_2='Blog4' (Size = 5)
@p_c2_2='Note4' (Size = 5)

INSERT INTO "Blogs" ("Id", "Name", "Note")
SELECT "s"."c0", "s"."c1", "s"."c2"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1", @p_c2_1 AS "c2" UNION ALL VALUES (@p_c0_2, @p_c1_2, @p_c2_2)) AS "s"
WHERE true
ON CONFLICT ("Id") DO NOTHING
RETURNING "Id", upper("Name"), "Id" + 1, "Note" IS NOT NULL, "Name";
""");
    }

    public override async Task Returning_length_of_null_string_throws(bool async)
    {
        await base.Returning_length_of_null_string_throws(async);

        AssertSql(
            """
@p_c0_1='3'
@p_c1_1='Blog3' (Size = 5)
@p_c2_1='Note3' (Size = 5)

INSERT INTO "Blogs" ("Id", "Name", "Note")
SELECT "s"."c0", "s"."c1", "s"."c2"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1", @p_c2_1 AS "c2") AS "s"
WHERE true
ON CONFLICT ("Id") DO NOTHING
RETURNING length("Note");
""",
            //
            """
@p_c0_1='4'
@p_c1_1='Blog4' (Size = 5)
@p_c2_1=NULL

INSERT INTO "Blogs" ("Id", "Name", "Note")
SELECT "s"."c0", "s"."c1", "s"."c2"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1", @p_c2_1 AS "c2") AS "s"
WHERE true
ON CONFLICT ("Id") DO NOTHING
RETURNING length("Note");
""");
    }

    public override async Task Returning_shadow_and_indexer_properties(bool async)
    {
        await base.Returning_shadow_and_indexer_properties(async);

        AssertSql(
            """
@p='7'
@unboxed_p1='tagged' (Size = 6)
@p2_c0_1='1'
@p2_c1_1='Doc1' (Size = 4)
@p2_c2_1='1'

INSERT INTO "Documents" ("Id", "Title", "Version", "Revision", "Tag")
SELECT "s"."c0", "s"."c1", "s"."c2", @p, @unboxed_p1
FROM (SELECT @p2_c0_1 AS "c0", @p2_c1_1 AS "c1", @p2_c2_1 AS "c2") AS "s"
WHERE true
ON CONFLICT ("Id") DO NOTHING
RETURNING "Id", "Revision", "Tag";
""");
    }

    public override async Task Null_source_throws(bool async)
    {
        await base.Null_source_throws(async);

        AssertSql();
    }

    public override async Task On_filtered_target_throws(bool async)
    {
        await base.On_filtered_target_throws(async);

        AssertSql();
    }

    public override async Task On_target_with_take_throws(bool async)
    {
        await base.On_target_with_take_throws(async);

        AssertSql();
    }

    public override async Task Without_primary_key_and_no_match_throws(bool async)
    {
        await base.Without_primary_key_and_no_match_throws(async);

        AssertSql();
    }

    public override async Task Property_not_found_throws(bool async)
    {
        await base.Property_not_found_throws(async);

        AssertSql();
    }

    public override async Task Default_insert_missing_source_member_throws(bool async)
    {
        await base.Default_insert_missing_source_member_throws(async);

        AssertSql();
    }

    public override async Task Default_insert_source_member_of_incompatible_type_throws(bool async)
    {
        await base.Default_insert_source_member_of_incompatible_type_throws(async);

        AssertSql();
    }

    public override async Task Default_insert_nullable_source_member_for_non_nullable_property_throws(bool async)
    {
        await base.Default_insert_nullable_source_member_for_non_nullable_property_throws(async);

        AssertSql();
    }

    public override async Task Match_with_nullable_to_non_nullable_source_conversion_throws(bool async)
    {
        await base.Match_with_nullable_to_non_nullable_source_conversion_throws(async);

        AssertSql();
    }

    public override async Task When_not_matched_with_nullable_to_non_nullable_conversion_throws(bool async)
    {
        await base.When_not_matched_with_nullable_to_non_nullable_conversion_throws(async);

        AssertSql();
    }

    public override async Task When_matched_with_nullable_to_non_nullable_conversion_throws(bool async)
    {
        await base.When_matched_with_nullable_to_non_nullable_conversion_throws(async);

        AssertSql();
    }

    public override async Task Default_insert_reads_non_public_property_of_entity_source(bool async)
    {
        await base.Default_insert_reads_non_public_property_of_entity_source(async);

        AssertSql(
            """
@p_c0_1='1'
@p_c1_1='a' (Size = 1)

INSERT INTO "Token" ("Id", "Secret")
SELECT "s"."c0", "s"."c1"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1") AS "s"
WHERE true
ON CONFLICT ("Id") DO NOTHING;
""",
            //
            """
SELECT "t"."Id", "t"."Secret"
FROM "Token" AS "t"
LIMIT 2
""");
    }

    public override async Task When_matched_on_table_named_excluded_reads_source_values(bool async)
    {
        await base.When_matched_on_table_named_excluded_reads_source_values(async);

        AssertSql(
            """
@p_c0_1='1'
@p_c1_1='new' (Size = 3)

INSERT INTO "excluded" AS "e" ("Id", "Name")
SELECT "s"."c0", "s"."c1"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1") AS "s"
WHERE true
ON CONFLICT ("Id") DO UPDATE SET
"Name" = excluded."Name";
""",
            //
            """
SELECT "e"."Id", "e"."Name"
FROM "excluded" AS "e"
LIMIT 2
""");
    }

    public override async Task On_entity_mapped_to_table_and_view_targets_table(bool async)
    {
        await base.On_entity_mapped_to_table_and_view_targets_table(async);

        AssertSql(
            """
@p_c0_1='1'
@p_c1_1='a' (Size = 1)

INSERT INTO "Widgets" ("Id", "Name")
SELECT "s"."c0", "s"."c1"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1") AS "s"
WHERE true
ON CONFLICT ("Id") DO NOTHING;
""",
            //
            """
SELECT "w"."Id", "w"."Name"
FROM "WidgetsView" AS "w"
LIMIT 2
""");
    }

    public override async Task On_entity_mapped_to_view_with_other_column_names_reads_table_columns(bool async)
    {
        await base.On_entity_mapped_to_view_with_other_column_names_reads_table_columns(async);

        AssertSql(
            """
@p_c0_1='1'
@p_c1_1='x' (Size = 1)

INSERT INTO "Widgets" ("Id", "Name")
SELECT "s"."c0", "s"."c1"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1") AS "s"
WHERE true
ON CONFLICT ("Id") DO UPDATE SET
"Name" = "Name" || '!'
RETURNING "Name";
""",
            //
            """
SELECT "w"."Id", "w"."ViewName"
FROM "WidgetsView" AS "w"
LIMIT 2
""");
    }

    public override async Task On_entity_sharing_view_with_entity_in_other_table_reads_own_table_columns(bool async)
    {
        await base.On_entity_sharing_view_with_entity_in_other_table_reads_own_table_columns(async);

        AssertSql(
            """
@p_c0_1='1'
@p_c1_1='new' (Size = 3)

INSERT INTO "SharedViewDetails" ("Id", "Label")
SELECT "s0"."c0", "s0"."c1"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1") AS "s0"
WHERE true
ON CONFLICT ("Id") DO UPDATE SET
"Label" = excluded."Label"
RETURNING "Id";
""");
    }

    public override async Task Default_insert_skips_properties_generated_on_add_or_update(bool async)
    {
        await base.Default_insert_skips_properties_generated_on_add_or_update(async);

        AssertSql(
            """
@p_c0_1='1'
@p_c1_1='a' (Size = 1)

INSERT INTO "Stamped" ("Id", "Name")
SELECT "s0"."c0", "s0"."c1"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1") AS "s0"
WHERE true
ON CONFLICT ("Id") DO NOTHING;
""",
            //
            """
SELECT "s"."Id", "s"."Name", "s"."Version"
FROM "Stamped" AS "s"
LIMIT 2
""");
    }

    public override async Task When_not_matched_property_generated_on_add_or_update_throws(bool async)
    {
        await base.When_not_matched_property_generated_on_add_or_update_throws(async);

        AssertSql();
    }

    public override async Task Commands_report_ExecuteMerge_command_source(bool async)
    {
        await base.Commands_report_ExecuteMerge_command_source(async);

        AssertSql(
            """
@p_c0_1='1'
@p_c1_1='a' (Size = 1)

INSERT INTO "Stamped" ("Id", "Name")
SELECT "s0"."c0", "s0"."c1"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1") AS "s0"
WHERE true
ON CONFLICT ("Id") DO NOTHING;
""",
            //
            """
@p_c0_1='2'
@p_c1_1='b' (Size = 1)

INSERT INTO "Stamped" ("Id", "Name")
SELECT "s0"."c0", "s0"."c1"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1") AS "s0"
WHERE true
ON CONFLICT ("Id") DO NOTHING
RETURNING "Id";
""");
    }

    public override async Task Returning_with_nullable_provider_type_converter(bool async)
    {
        await base.Returning_with_nullable_provider_type_converter(async);

        AssertSql(
            """
@p_c0_1='1'
@p_c1_1='5' (Nullable = true)

INSERT INTO "Rated" ("Id", "Score")
SELECT "s"."c0", "s"."c1"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1") AS "s"
WHERE true
ON CONFLICT ("Id") DO NOTHING
RETURNING "Score";
""",
            //
            """
@p_c0_1='2'
@p_c1_1='7' (Nullable = true)

INSERT INTO "Rated" ("Id", "Score")
SELECT "s"."c0", "s"."c1"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1") AS "s"
WHERE true
ON CONFLICT ("Id") DO NOTHING
RETURNING "Score";
""");
    }

    public override async Task Returning_with_converter_that_converts_nulls(bool async)
    {
        await base.Returning_with_converter_that_converts_nulls(async);

        AssertSql(
            """
@p_c0_1='1'
@p_c1_1=NULL

INSERT INTO "Labeled" ("Id", "Label")
SELECT "s"."c0", "s"."c1"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1") AS "s"
WHERE true
ON CONFLICT ("Id") DO NOTHING
RETURNING "Label";
""",
            //
            """
@p_c0_1='2'
@p_c1_1=NULL

INSERT INTO "Labeled" ("Id", "Label")
SELECT "s"."c0", "s"."c1"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1") AS "s"
WHERE true
ON CONFLICT ("Id") DO NOTHING
RETURNING "Label";
""");
    }

    public override async Task On_entity_with_owned_type_throws(bool async)
    {
        await base.On_entity_with_owned_type_throws(async);

        AssertSql();
    }

    public override async Task On_entity_with_complex_property_throws(bool async)
    {
        await base.On_entity_with_complex_property_throws(async);

        AssertSql();
    }

    public override async Task When_matched_source_member_of_incompatible_type_throws(bool async)
    {
        await base.When_matched_source_member_of_incompatible_type_throws(async);

        AssertSql();
    }

    public override async Task When_matched_target_member_of_incompatible_type_throws(bool async)
    {
        await base.When_matched_target_member_of_incompatible_type_throws(async);

        AssertSql();
    }

    public override async Task Returning_selector_capturing_instance_throws(bool async)
    {
        await base.Returning_selector_capturing_instance_throws(async);

        AssertSql();
    }

    public override async Task Boxed_parameters_of_property_type(bool async)
    {
        await base.Boxed_parameters_of_property_type(async);

        AssertSql(
            """
@unboxed_p1='20' (Nullable = true)
@p2_c0_1='1'
@p2_c1_1='mon' (Size = 3)
@p2_c0_2='2'
@p2_c1_2='tue' (Size = 3)
@unboxed_p='10' (Nullable = true)

INSERT INTO "Visits" ("UserId", "Day", "Visits")
SELECT "s"."c0", "s"."c1", @unboxed_p1
FROM (SELECT @p2_c0_1 AS "c0", @p2_c1_1 AS "c1" UNION ALL VALUES (@p2_c0_2, @p2_c1_2)) AS "s"
WHERE true
ON CONFLICT ("UserId", "Day") DO UPDATE SET
"Visits" = @unboxed_p;
""",
            //
            """
SELECT "v"."UserId", "v"."Day", "v"."Visits"
FROM "Visits" AS "v"
ORDER BY "v"."UserId"
""");
    }

    public override async Task Explicit_source_members_of_entity_source_read_getters(bool async)
    {
        await base.Explicit_source_members_of_entity_source_read_getters(async);

        AssertSql(
            """
@p_c0_1='101'
@p_c1_1='new' (Size = 3)
@p_c0_2='102'
@p_c1_2='b' (Size = 1)

INSERT INTO "Ticket" ("Id", "Name")
SELECT "s"."c0", "s"."c1"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1" UNION ALL VALUES (@p_c0_2, @p_c1_2)) AS "s"
WHERE true
ON CONFLICT ("Id") DO UPDATE SET
"Name" = excluded."Name";
""",
            //
            """
SELECT "t"."Id", "t"."Name"
FROM "Ticket" AS "t"
ORDER BY "t"."Id"
""");
    }

    public override async Task Nullable_value_type_property(bool async)
    {
        await base.Nullable_value_type_property(async);

        AssertSql(
            """
@p_c0_1='1'
@p_c1_1=NULL (DbType = Int32)
@p_c0_2='2'
@p_c1_2='5'

INSERT INTO "Starred" ("Id", "Stars")
SELECT "s0"."c0", "s0"."c1"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1" UNION ALL VALUES (@p_c0_2, @p_c1_2)) AS "s0"
WHERE true
ON CONFLICT ("Id") DO UPDATE SET
"Stars" = excluded."Stars"
RETURNING "Stars";
""");
    }

    public override async Task Returning_unwrapped_nullable_value(bool async)
    {
        await base.Returning_unwrapped_nullable_value(async);

        AssertSql(
            """
@p_c0_1='1'
@p_c1_1='5'

INSERT INTO "Starred" ("Id", "Stars")
SELECT "s0"."c0", "s0"."c1"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1") AS "s0"
WHERE true
ON CONFLICT ("Id") DO UPDATE SET
"Stars" = excluded."Stars"
RETURNING "Stars";
""");
    }

    public override async Task Returning_unwrapped_null_value_throws(bool async)
    {
        await base.Returning_unwrapped_null_value_throws(async);

        AssertSql(
            """
@p_c0_1='1'
@p_c1_1=NULL (DbType = Int32)

INSERT INTO "Starred" ("Id", "Stars")
SELECT "s0"."c0", "s0"."c1"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1") AS "s0"
WHERE true
ON CONFLICT ("Id") DO UPDATE SET
"Stars" = excluded."Stars"
RETURNING "Stars";
""",
            //
            """
@p_c0_1='1'
@p_c1_1=NULL (DbType = Int32)

INSERT INTO "Starred" ("Id", "Stars")
SELECT "s0"."c0", "s0"."c1"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1") AS "s0"
WHERE true
ON CONFLICT ("Id") DO UPDATE SET
"Stars" = excluded."Stars"
RETURNING "Stars";
""",
            //
            """
@p_c0_1='1'
@p_c1_1=NULL (DbType = Int32)

INSERT INTO "Starred" ("Id", "Stars")
SELECT "s0"."c0", "s0"."c1"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1") AS "s0"
WHERE true
ON CONFLICT ("Id") DO UPDATE SET
"Stars" = excluded."Stars"
RETURNING "Stars";
""",
            //
            """
@p_c0_1='1'
@p_c1_1=NULL (DbType = Int32)

INSERT INTO "Starred" ("Id", "Stars")
SELECT "s0"."c0", "s0"."c1"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1") AS "s0"
WHERE true
ON CONFLICT ("Id") DO UPDATE SET
"Stars" = excluded."Stars"
RETURNING "Stars";
""",
            //
            """
@p_c0_1='1'
@p_c1_1=NULL (DbType = Int32)

INSERT INTO "Starred" ("Id", "Stars")
SELECT "s0"."c0", "s0"."c1"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1") AS "s0"
WHERE true
ON CONFLICT ("Id") DO UPDATE SET
"Stars" = excluded."Stars"
RETURNING "Stars";
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Returning_on_table_without_returning_clause_throws(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<WidgetWithoutReturningContext>();
        await using var context = contextFactory.CreateDbContext();

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => MergeReturning(async, context.Set<Widget>(), [new Widget { Id = 1, Name = "a" }], merge => { }, w => w.Id));

        Assert.Equal(SqliteStrings.ExecuteMergeReturningWithoutReturningClause("Widgets"), exception.InnerException!.Message);

        AssertSql();
    }

    public override async Task When_matched_with_target_and_source_values(bool async)
    {
        await base.When_matched_with_target_and_source_values(async);

        AssertSql(
            """
@p_c0_1='1'
@p_c1_1='a' (Size = 1)
@p_c2_1=NULL
@p_c0_2='2'
@p_c1_2='b' (Size = 1)
@p_c2_2='n' (Size = 1)

INSERT INTO "Blogs" ("Id", "Name", "Note")
SELECT "s"."c0", "s"."c1", "s"."c2"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1", @p_c2_1 AS "c2" UNION ALL VALUES (@p_c0_2, @p_c1_2, @p_c2_2)) AS "s"
WHERE true
ON CONFLICT ("Id") DO UPDATE SET
"Name" = "Name" || COALESCE(excluded."Name", '') || '1',
"Note" = "Name" || COALESCE(upper(excluded."Note"), '');
""",
            //
            """
SELECT "b"."Id", "b"."Name", "b"."Note"
FROM "Blogs" AS "b"
ORDER BY "b"."Id"
""");
    }

    public override async Task Source_is_enumerated_once(bool async)
    {
        await base.Source_is_enumerated_once(async);

        AssertSql(
            """
@p_c0_1='1'
@p_c1_1='x' (Size = 1)
@p_c2_1=NULL
@p_c0_2='3'
@p_c1_2='Blog3' (Size = 5)
@p_c2_2=NULL

INSERT INTO "Blogs" ("Id", "Name", "Note")
SELECT "s"."c0", "s"."c1", "s"."c2"
FROM (SELECT @p_c0_1 AS "c0", @p_c1_1 AS "c1", @p_c2_1 AS "c2" UNION ALL VALUES (@p_c0_2, @p_c1_2, @p_c2_2)) AS "s"
WHERE true
ON CONFLICT ("Id") DO NOTHING;
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Too_many_source_parameters_throws(bool async)
        => AssertMerge(
            async context =>
            {
                // 3 columns for each of 11,000 rows exceed SQLite's limit of 32,766 parameters.
                var source = Enumerable.Range(1, 11_000).Select(i => new Blog { Id = i, Name = "b" }).ToList();

                var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                    () => Merge(async, context.Blogs, source, merge => { }));

                Assert.Equal(RelationalStrings.TooManyValuesParameters(11_000, 33_000, 32_766), exception.Message);
            });

    private void AssertSql(params string[] expected)
        => Fixture.TestSqlLoggerFactory.AssertBaseline(expected);

    protected class WidgetWithoutReturningContext(DbContextOptions options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Widget>(
                b =>
                {
                    b.Property(e => e.Id).ValueGeneratedNever();
                    b.ToTable("Widgets", tb => tb.UseSqlReturningClause(false));
                });
    }
}
