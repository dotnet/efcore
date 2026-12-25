// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Query;

public class ToSqlQuerySqlServerTest(NonSharedFixture fixture) : ToSqlQueryTestBase(fixture)
{
    protected override ITestStoreFactory NonSharedTestStoreFactory
        => SqlServerTestStoreFactory.Instance;

    [Fact]
    public virtual void Check_all_tests_overridden()
        => TestHelpers.AssertAllMethodsOverridden(GetType());

    public override async Task Entity_type_with_navigation_mapped_to_SqlQuery(bool async)
    {
        await base.Entity_type_with_navigation_mapped_to_SqlQuery(async);

        AssertSql(
            """
SELECT [a].[Id], [a].[Name], [a].[PostStatAuthorId], [m].[Count] AS [PostCount]
FROM [Authors] AS [a]
LEFT JOIN (
    SELECT * FROM PostStats
) AS [m] ON [a].[PostStatAuthorId] = [m].[AuthorId]
""");
    }

    public override async Task FromSql_uses_the_same_owner_key_for_projection_and_owned_navigation_join(bool async)
    {
        await base.FromSql_uses_the_same_owner_key_for_projection_and_owned_navigation_join(async);

        AssertSql(
            """
SELECT [m].[Id], [o].[StoredId], [o].[Details_Value]
FROM (
    SELECT StoredId AS Id FROM OwnedRows
) AS [m]
LEFT JOIN [OwnedRows] AS [o] ON [m].[Id] = [o].[StoredId]
""");
    }

    private void AssertSql(params string[] expected)
        => TestSqlLoggerFactory.AssertBaseline(expected);
}
