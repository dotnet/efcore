// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Query;

public class BufferedQuerySqliteTest(NonSharedFixture fixture) : BufferedQueryRelationalTestBase(fixture)
{
    protected override ITestStoreFactory NonSharedTestStoreFactory
        => SqliteTestStoreFactory.Instance;

    public override async Task Projection_with_nullable_and_converted_values(bool async)
    {
        await base.Projection_with_nullable_and_converted_values(async);

        AssertSql(
            """
SELECT "r"."Id", "r"."Name", "r"."Number", "r"."Status"
FROM "Rows" AS "r"
ORDER BY "r"."Id"
""");
    }

    public override async Task FromSql_with_reordered_columns(bool async)
    {
        await base.FromSql_with_reordered_columns(async);

        AssertSql(
            """
SELECT "Status", "Number", "Name", "Id" FROM "Rows"
""");
    }

    public override async Task Split_query_with_collection(bool async)
    {
        await base.Split_query_with_collection(async);

        AssertSql(
            """
SELECT "r"."Id", "r"."Name", "r"."Number", "r"."Status"
FROM "Rows" AS "r"
ORDER BY "r"."Id"
""",
            //
            """
SELECT "c"."Id", "c"."Name", "c"."RowId", "r"."Id"
FROM "Rows" AS "r"
INNER JOIN "Child" AS "c" ON "r"."Id" = "c"."RowId"
ORDER BY "r"."Id"
""");
    }

    private void AssertSql(params string[] expected)
        => ((TestSqlLoggerFactory)ListLoggerFactory).AssertBaseline(expected);
}
