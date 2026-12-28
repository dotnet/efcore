// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Query.Associations.ComplexJson;

public class ComplexJsonMiscellaneousSqlServerTest(ComplexJsonSqlServerFixture fixture, ITestOutputHelper testOutputHelper)
    : ComplexJsonMiscellaneousRelationalTestBase<ComplexJsonSqlServerFixture>(fixture, testOutputHelper)
{
    #region Simple filters

    public override async Task Where_on_associate_scalar_property()
    {
        await base.Where_on_associate_scalar_property();

        if (Fixture.UsingJsonType)
        {
            AssertSql(
                """
SELECT [r].[Id], [r].[Name], [r].[AssociateCollection], [r].[OptionalAssociate], [r].[RequiredAssociate]
FROM [RootEntity] AS [r]
WHERE JSON_VALUE([r].[RequiredAssociate], '$.Int' RETURNING int) = 8
""");
        }
        else
        {
            AssertSql(
                """
SELECT [r].[Id], [r].[Name], [r].[AssociateCollection], [r].[OptionalAssociate], [r].[RequiredAssociate]
FROM [RootEntity] AS [r]
WHERE CAST(JSON_VALUE([r].[RequiredAssociate], '$.Int') AS int) = 8
""");
        }
    }

    public override async Task Where_on_optional_associate_scalar_property()
    {
        await base.Where_on_optional_associate_scalar_property();

        if (Fixture.UsingJsonType)
        {
            AssertSql(
                """
SELECT [r].[Id], [r].[Name], [r].[AssociateCollection], [r].[OptionalAssociate], [r].[RequiredAssociate]
FROM [RootEntity] AS [r]
WHERE JSON_VALUE([r].[OptionalAssociate], '$.Int' RETURNING int) = 8
""");
        }
        else
        {
            AssertSql(
                """
SELECT [r].[Id], [r].[Name], [r].[AssociateCollection], [r].[OptionalAssociate], [r].[RequiredAssociate]
FROM [RootEntity] AS [r]
WHERE CAST(JSON_VALUE([r].[OptionalAssociate], '$.Int') AS int) = 8
""");
        }
    }

    public override async Task Where_on_nested_associate_scalar_property()
    {
        await base.Where_on_nested_associate_scalar_property();

        if (Fixture.UsingJsonType)
        {
            AssertSql(
                """
SELECT [r].[Id], [r].[Name], [r].[AssociateCollection], [r].[OptionalAssociate], [r].[RequiredAssociate]
FROM [RootEntity] AS [r]
WHERE JSON_VALUE([r].[RequiredAssociate], '$.RequiredNestedAssociate.Int' RETURNING int) = 8
""");
        }
        else
        {
            AssertSql(
                """
SELECT [r].[Id], [r].[Name], [r].[AssociateCollection], [r].[OptionalAssociate], [r].[RequiredAssociate]
FROM [RootEntity] AS [r]
WHERE CAST(JSON_VALUE([r].[RequiredAssociate], '$.RequiredNestedAssociate.Int') AS int) = 8
""");
        }
    }

    #endregion Simple filters

    #region Value types

    public override async Task Where_property_on_non_nullable_value_type()
    {
        await base.Where_property_on_non_nullable_value_type();

        if (Fixture.UsingJsonType)
        {
            AssertSql(
                """
SELECT [v].[Id], [v].[Name], [v].[AssociateCollection], [v].[OptionalAssociate], [v].[RequiredAssociate]
FROM [ValueRootEntity] AS [v]
WHERE JSON_VALUE([v].[RequiredAssociate], '$.Int' RETURNING int) = 8
""");
        }
        else
        {
            AssertSql(
                """
SELECT [v].[Id], [v].[Name], [v].[AssociateCollection], [v].[OptionalAssociate], [v].[RequiredAssociate]
FROM [ValueRootEntity] AS [v]
WHERE CAST(JSON_VALUE([v].[RequiredAssociate], '$.Int') AS int) = 8
""");
        }
    }

    public override async Task Where_property_on_nullable_value_type_Value()
    {
        await base.Where_property_on_nullable_value_type_Value();

        if (Fixture.UsingJsonType)
        {
            AssertSql(
                """
SELECT [v].[Id], [v].[Name], [v].[AssociateCollection], [v].[OptionalAssociate], [v].[RequiredAssociate]
FROM [ValueRootEntity] AS [v]
WHERE JSON_VALUE([v].[OptionalAssociate], '$.Int' RETURNING int) = 8
""");
        }
        else
        {
            AssertSql(
                """
SELECT [v].[Id], [v].[Name], [v].[AssociateCollection], [v].[OptionalAssociate], [v].[RequiredAssociate]
FROM [ValueRootEntity] AS [v]
WHERE CAST(JSON_VALUE([v].[OptionalAssociate], '$.Int') AS int) = 8
""");
        }
    }

    public override async Task Where_HasValue_on_nullable_value_type()
    {
        await base.Where_HasValue_on_nullable_value_type();

        AssertSql(
            """
SELECT [v].[Id], [v].[Name], [v].[AssociateCollection], [v].[OptionalAssociate], [v].[RequiredAssociate]
FROM [ValueRootEntity] AS [v]
WHERE [v].[OptionalAssociate] IS NOT NULL
""");
    }

    #endregion Value types

    public override async Task FromSql_on_root()
    {
        await base.FromSql_on_root();

        AssertSql(
            """
SELECT [m].[Id], [m].[Name], [m].[AssociateCollection], [m].[OptionalAssociate], [m].[RequiredAssociate]
FROM (
    SELECT * FROM [RootEntity]
) AS [m]
""");
    }

    public override async Task FromSql_on_root_composed(bool async)
    {
        await base.FromSql_on_root_composed(async);

        if (Fixture.UsingJsonType)
        {
            AssertSql(
                """
SELECT [m].[Id], [m].[Name], [m].[AssociateCollection], [m].[OptionalAssociate], [m].[RequiredAssociate]
FROM (
    SELECT * FROM "RootEntity"
) AS [m]
WHERE JSON_VALUE([m].[RequiredAssociate], '$.Int' RETURNING int) = 8
""");
        }
        else
        {
            AssertSql(
                """
SELECT [m].[Id], [m].[Name], [m].[AssociateCollection], [m].[OptionalAssociate], [m].[RequiredAssociate]
FROM (
    SELECT * FROM "RootEntity"
) AS [m]
WHERE CAST(JSON_VALUE([m].[RequiredAssociate], '$.Int') AS int) = 8
""");
        }
    }

    #region Left join

    public override async Task Where_on_associate_scalar_property_over_left_join()
    {
        await base.Where_on_associate_scalar_property_over_left_join();

        if (Fixture.UsingJsonType)
        {
            AssertSql(
                """
SELECT [r].[Id]
FROM [RootEntity] AS [r]
LEFT JOIN [RootEntity] AS [r0] ON [r].[Id] + 1 = [r0].[Id]
WHERE JSON_VALUE([r0].[RequiredAssociate], '$.Int' RETURNING int) <> 8 OR JSON_VALUE([r0].[RequiredAssociate], '$.Int' RETURNING int) IS NULL
""");
        }
        else
        {
            AssertSql(
                """
SELECT [r].[Id]
FROM [RootEntity] AS [r]
LEFT JOIN [RootEntity] AS [r0] ON [r].[Id] + 1 = [r0].[Id]
WHERE CAST(JSON_VALUE([r0].[RequiredAssociate], '$.Int') AS int) <> 8 OR CAST(JSON_VALUE([r0].[RequiredAssociate], '$.Int') AS int) IS NULL
""");
        }
    }

    public override async Task Where_on_nested_associate_scalar_property_over_left_join()
    {
        await base.Where_on_nested_associate_scalar_property_over_left_join();

        if (Fixture.UsingJsonType)
        {
            AssertSql(
                """
SELECT [r].[Id]
FROM [RootEntity] AS [r]
LEFT JOIN [RootEntity] AS [r0] ON [r].[Id] + 1 = [r0].[Id]
WHERE JSON_VALUE([r0].[RequiredAssociate], '$.RequiredNestedAssociate.Int' RETURNING int) <> 8 OR JSON_VALUE([r0].[RequiredAssociate], '$.RequiredNestedAssociate.Int' RETURNING int) IS NULL
""");
        }
        else
        {
            AssertSql(
                """
SELECT [r].[Id]
FROM [RootEntity] AS [r]
LEFT JOIN [RootEntity] AS [r0] ON [r].[Id] + 1 = [r0].[Id]
WHERE CAST(JSON_VALUE([r0].[RequiredAssociate], '$.RequiredNestedAssociate.Int') AS int) <> 8 OR CAST(JSON_VALUE([r0].[RequiredAssociate], '$.RequiredNestedAssociate.Int') AS int) IS NULL
""");
        }
    }

    public override async Task Where_on_associate_scalar_property_over_left_join_subquery()
    {
        await base.Where_on_associate_scalar_property_over_left_join_subquery();

        if (Fixture.UsingJsonType)
        {
            AssertSql(
                """
@p='5'

SELECT [r].[Id]
FROM [RootEntity] AS [r]
LEFT JOIN (
    SELECT TOP(@p) [r0].[Id], [r0].[RequiredAssociate] AS [c1]
    FROM [RootEntity] AS [r0]
    ORDER BY [r0].[Id]
) AS [r1] ON [r].[Id] + 1 = [r1].[Id]
WHERE JSON_VALUE([r1].[c1], '$.Int' RETURNING int) <> 8 OR JSON_VALUE([r1].[c1], '$.Int' RETURNING int) IS NULL
""");
        }
        else
        {
            AssertSql(
                """
@p='5'

SELECT [r].[Id]
FROM [RootEntity] AS [r]
LEFT JOIN (
    SELECT TOP(@p) [r0].[Id], [r0].[RequiredAssociate] AS [c1]
    FROM [RootEntity] AS [r0]
    ORDER BY [r0].[Id]
) AS [r1] ON [r].[Id] + 1 = [r1].[Id]
WHERE CAST(JSON_VALUE([r1].[c1], '$.Int') AS int) <> 8 OR CAST(JSON_VALUE([r1].[c1], '$.Int') AS int) IS NULL
""");
        }
    }

    #endregion Left join

    #region GroupBy

    public override async Task GroupBy_OrderByDescending_First_on_associate_scalar_property()
    {
        await base.GroupBy_OrderByDescending_First_on_associate_scalar_property();

        if (Fixture.UsingJsonType)
        {
            AssertSql(
                """
SELECT [r1].[Id], [r1].[Name], [r1].[c], [r1].[c0], [r1].[c1]
FROM (
    SELECT [r0].[Id], [r0].[Name], [r0].[c] AS [c], [r0].[c0] AS [c0], [r0].[c1] AS [c1], ROW_NUMBER() OVER(PARTITION BY [r0].[Key] ORDER BY JSON_VALUE([r0].[c1], '$.Int' RETURNING int) DESC) AS [row]
    FROM (
        SELECT [r].[Id], [r].[Name], [r].[AssociateCollection] AS [c], [r].[OptionalAssociate] AS [c0], [r].[RequiredAssociate] AS [c1], [r].[Id] % 2 AS [Key]
        FROM [RootEntity] AS [r]
    ) AS [r0]
) AS [r1]
WHERE [r1].[row] <= 1
""");
        }
        else
        {
            AssertSql(
                """
SELECT [r1].[Id], [r1].[Name], [r1].[c], [r1].[c0], [r1].[c1]
FROM (
    SELECT [r0].[Id], [r0].[Name], [r0].[c] AS [c], [r0].[c0] AS [c0], [r0].[c1] AS [c1], ROW_NUMBER() OVER(PARTITION BY [r0].[Key] ORDER BY CAST(JSON_VALUE([r0].[c1], '$.Int') AS int) DESC) AS [row]
    FROM (
        SELECT [r].[Id], [r].[Name], [r].[AssociateCollection] AS [c], [r].[OptionalAssociate] AS [c0], [r].[RequiredAssociate] AS [c1], [r].[Id] % 2 AS [Key]
        FROM [RootEntity] AS [r]
    ) AS [r0]
) AS [r1]
WHERE [r1].[row] <= 1
""");
        }
    }

    public override async Task GroupBy_MaxBy_on_associate_scalar_property()
    {
        await base.GroupBy_MaxBy_on_associate_scalar_property();

        if (Fixture.UsingJsonType)
        {
            AssertSql(
                """
SELECT [r1].[Id], [r1].[Name], [r1].[c], [r1].[c0], [r1].[c1]
FROM (
    SELECT [r0].[Id], [r0].[Name], [r0].[c] AS [c], [r0].[c0] AS [c0], [r0].[c1] AS [c1], ROW_NUMBER() OVER(PARTITION BY [r0].[Key] ORDER BY JSON_VALUE([r0].[c1], '$.Int' RETURNING int) DESC) AS [row]
    FROM (
        SELECT [r].[Id], [r].[Name], [r].[AssociateCollection] AS [c], [r].[OptionalAssociate] AS [c0], [r].[RequiredAssociate] AS [c1], [r].[Id] % 2 AS [Key]
        FROM [RootEntity] AS [r]
    ) AS [r0]
) AS [r1]
WHERE [r1].[row] <= 1
""");
        }
        else
        {
            AssertSql(
                """
SELECT [r1].[Id], [r1].[Name], [r1].[c], [r1].[c0], [r1].[c1]
FROM (
    SELECT [r0].[Id], [r0].[Name], [r0].[c] AS [c], [r0].[c0] AS [c0], [r0].[c1] AS [c1], ROW_NUMBER() OVER(PARTITION BY [r0].[Key] ORDER BY CAST(JSON_VALUE([r0].[c1], '$.Int') AS int) DESC) AS [row]
    FROM (
        SELECT [r].[Id], [r].[Name], [r].[AssociateCollection] AS [c], [r].[OptionalAssociate] AS [c0], [r].[RequiredAssociate] AS [c1], [r].[Id] % 2 AS [Key]
        FROM [RootEntity] AS [r]
    ) AS [r0]
) AS [r1]
WHERE [r1].[row] <= 1
""");
        }
    }

    public override async Task GroupBy_Max_on_associate_scalar_property()
    {
        await base.GroupBy_Max_on_associate_scalar_property();

        if (Fixture.UsingJsonType)
        {
            AssertSql(
                """
SELECT [r0].[Key], MAX(JSON_VALUE([r0].[c1], '$.Int' RETURNING int)) AS [Max]
FROM (
    SELECT [r].[RequiredAssociate] AS [c1], [r].[Id] % 2 AS [Key]
    FROM [RootEntity] AS [r]
) AS [r0]
GROUP BY [r0].[Key]
""");
        }
        else
        {
            AssertSql(
                """
SELECT [r0].[Key], MAX(CAST(JSON_VALUE([r0].[c1], '$.Int') AS int)) AS [Max]
FROM (
    SELECT [r].[RequiredAssociate] AS [c1], [r].[Id] % 2 AS [Key]
    FROM [RootEntity] AS [r]
) AS [r0]
GROUP BY [r0].[Key]
""");
        }
    }

    public override async Task GroupBy_Count_with_predicate_on_associate_scalar_property()
    {
        await base.GroupBy_Count_with_predicate_on_associate_scalar_property();

        if (Fixture.UsingJsonType)
        {
            AssertSql(
                """
SELECT [r0].[Key], COUNT(CASE
    WHEN JSON_VALUE([r0].[c1], '$.Int' RETURNING int) = 8 THEN 1
END) AS [Count]
FROM (
    SELECT [r].[RequiredAssociate] AS [c1], [r].[Id] % 2 AS [Key]
    FROM [RootEntity] AS [r]
) AS [r0]
GROUP BY [r0].[Key]
""");
        }
        else
        {
            AssertSql(
                """
SELECT [r0].[Key], COUNT(CASE
    WHEN CAST(JSON_VALUE([r0].[c1], '$.Int') AS int) = 8 THEN 1
END) AS [Count]
FROM (
    SELECT [r].[RequiredAssociate] AS [c1], [r].[Id] % 2 AS [Key]
    FROM [RootEntity] AS [r]
) AS [r0]
GROUP BY [r0].[Key]
""");
        }
    }

    #endregion GroupBy

    #region Subquery

    public override async Task Where_on_associate_scalar_property_on_GroupBy_First()
    {
        await base.Where_on_associate_scalar_property_on_GroupBy_First();

        if (Fixture.UsingJsonType)
        {
            AssertSql(
                """
SELECT [r7].[Id], [r7].[Name], [r7].[c], [r7].[c0], [r7].[c1]
FROM (
    SELECT [r0].[Key]
    FROM (
        SELECT [r].[Id] % 2 AS [Key]
        FROM [RootEntity] AS [r]
    ) AS [r0]
    GROUP BY [r0].[Key]
    HAVING (
        SELECT TOP(1) JSON_VALUE([r3].[c1], '$.Int' RETURNING int)
        FROM (
            SELECT [r4].[Id], [r4].[RequiredAssociate] AS [c1], [r4].[Id] % 2 AS [Key]
            FROM [RootEntity] AS [r4]
        ) AS [r3]
        WHERE ([r0].[Key] = [r3].[Key] OR ([r0].[Key] IS NULL AND [r3].[Key] IS NULL)) AND [r3].[Id] > 0
        ORDER BY [r3].[Id]) = 8
) AS [r5]
LEFT JOIN (
    SELECT [r6].[Id], [r6].[Name], [r6].[c] AS [c], [r6].[c0] AS [c0], [r6].[c1] AS [c1], [r6].[Key]
    FROM (
        SELECT [r1].[Id], [r1].[Name], [r1].[c] AS [c], [r1].[c0] AS [c0], [r1].[c1] AS [c1], [r1].[Key], ROW_NUMBER() OVER(PARTITION BY [r1].[Key] ORDER BY [r1].[Id]) AS [row]
        FROM (
            SELECT [r2].[Id], [r2].[Name], [r2].[AssociateCollection] AS [c], [r2].[OptionalAssociate] AS [c0], [r2].[RequiredAssociate] AS [c1], [r2].[Id] % 2 AS [Key]
            FROM [RootEntity] AS [r2]
        ) AS [r1]
        WHERE [r1].[Id] > 0
    ) AS [r6]
    WHERE [r6].[row] <= 1
) AS [r7] ON [r5].[Key] = [r7].[Key] OR ([r5].[Key] IS NULL AND [r7].[Key] IS NULL)
""");
        }
        else
        {
            AssertSql(
                """
SELECT [r7].[Id], [r7].[Name], [r7].[c], [r7].[c0], [r7].[c1]
FROM (
    SELECT [r0].[Key]
    FROM (
        SELECT [r].[Id] % 2 AS [Key]
        FROM [RootEntity] AS [r]
    ) AS [r0]
    GROUP BY [r0].[Key]
    HAVING (
        SELECT TOP(1) CAST(JSON_VALUE([r3].[c1], '$.Int') AS int)
        FROM (
            SELECT [r4].[Id], [r4].[RequiredAssociate] AS [c1], [r4].[Id] % 2 AS [Key]
            FROM [RootEntity] AS [r4]
        ) AS [r3]
        WHERE ([r0].[Key] = [r3].[Key] OR ([r0].[Key] IS NULL AND [r3].[Key] IS NULL)) AND [r3].[Id] > 0
        ORDER BY [r3].[Id]) = 8
) AS [r5]
LEFT JOIN (
    SELECT [r6].[Id], [r6].[Name], [r6].[c] AS [c], [r6].[c0] AS [c0], [r6].[c1] AS [c1], [r6].[Key]
    FROM (
        SELECT [r1].[Id], [r1].[Name], [r1].[c] AS [c], [r1].[c0] AS [c0], [r1].[c1] AS [c1], [r1].[Key], ROW_NUMBER() OVER(PARTITION BY [r1].[Key] ORDER BY [r1].[Id]) AS [row]
        FROM (
            SELECT [r2].[Id], [r2].[Name], [r2].[AssociateCollection] AS [c], [r2].[OptionalAssociate] AS [c0], [r2].[RequiredAssociate] AS [c1], [r2].[Id] % 2 AS [Key]
            FROM [RootEntity] AS [r2]
        ) AS [r1]
        WHERE [r1].[Id] > 0
    ) AS [r6]
    WHERE [r6].[row] <= 1
) AS [r7] ON [r5].[Key] = [r7].[Key] OR ([r5].[Key] IS NULL AND [r7].[Key] IS NULL)
""");
        }
    }

    public override async Task Where_on_nested_associate_scalar_property_on_GroupBy_First()
    {
        await base.Where_on_nested_associate_scalar_property_on_GroupBy_First();

        if (Fixture.UsingJsonType)
        {
            AssertSql(
                """
SELECT [r7].[Id], [r7].[Name], [r7].[c], [r7].[c0], [r7].[c1]
FROM (
    SELECT [r0].[Key]
    FROM (
        SELECT [r].[Id] % 2 AS [Key]
        FROM [RootEntity] AS [r]
    ) AS [r0]
    GROUP BY [r0].[Key]
    HAVING (
        SELECT TOP(1) JSON_VALUE([r3].[c1], '$.RequiredNestedAssociate.Int' RETURNING int)
        FROM (
            SELECT [r4].[Id], [r4].[RequiredAssociate] AS [c1], [r4].[Id] % 2 AS [Key]
            FROM [RootEntity] AS [r4]
        ) AS [r3]
        WHERE ([r0].[Key] = [r3].[Key] OR ([r0].[Key] IS NULL AND [r3].[Key] IS NULL)) AND [r3].[Id] > 0
        ORDER BY [r3].[Id]) = 8
) AS [r5]
LEFT JOIN (
    SELECT [r6].[Id], [r6].[Name], [r6].[c] AS [c], [r6].[c0] AS [c0], [r6].[c1] AS [c1], [r6].[Key]
    FROM (
        SELECT [r1].[Id], [r1].[Name], [r1].[c] AS [c], [r1].[c0] AS [c0], [r1].[c1] AS [c1], [r1].[Key], ROW_NUMBER() OVER(PARTITION BY [r1].[Key] ORDER BY [r1].[Id]) AS [row]
        FROM (
            SELECT [r2].[Id], [r2].[Name], [r2].[AssociateCollection] AS [c], [r2].[OptionalAssociate] AS [c0], [r2].[RequiredAssociate] AS [c1], [r2].[Id] % 2 AS [Key]
            FROM [RootEntity] AS [r2]
        ) AS [r1]
        WHERE [r1].[Id] > 0
    ) AS [r6]
    WHERE [r6].[row] <= 1
) AS [r7] ON [r5].[Key] = [r7].[Key] OR ([r5].[Key] IS NULL AND [r7].[Key] IS NULL)
""");
        }
        else
        {
            AssertSql(
                """
SELECT [r7].[Id], [r7].[Name], [r7].[c], [r7].[c0], [r7].[c1]
FROM (
    SELECT [r0].[Key]
    FROM (
        SELECT [r].[Id] % 2 AS [Key]
        FROM [RootEntity] AS [r]
    ) AS [r0]
    GROUP BY [r0].[Key]
    HAVING (
        SELECT TOP(1) CAST(JSON_VALUE([r3].[c1], '$.RequiredNestedAssociate.Int') AS int)
        FROM (
            SELECT [r4].[Id], [r4].[RequiredAssociate] AS [c1], [r4].[Id] % 2 AS [Key]
            FROM [RootEntity] AS [r4]
        ) AS [r3]
        WHERE ([r0].[Key] = [r3].[Key] OR ([r0].[Key] IS NULL AND [r3].[Key] IS NULL)) AND [r3].[Id] > 0
        ORDER BY [r3].[Id]) = 8
) AS [r5]
LEFT JOIN (
    SELECT [r6].[Id], [r6].[Name], [r6].[c] AS [c], [r6].[c0] AS [c0], [r6].[c1] AS [c1], [r6].[Key]
    FROM (
        SELECT [r1].[Id], [r1].[Name], [r1].[c] AS [c], [r1].[c0] AS [c0], [r1].[c1] AS [c1], [r1].[Key], ROW_NUMBER() OVER(PARTITION BY [r1].[Key] ORDER BY [r1].[Id]) AS [row]
        FROM (
            SELECT [r2].[Id], [r2].[Name], [r2].[AssociateCollection] AS [c], [r2].[OptionalAssociate] AS [c0], [r2].[RequiredAssociate] AS [c1], [r2].[Id] % 2 AS [Key]
            FROM [RootEntity] AS [r2]
        ) AS [r1]
        WHERE [r1].[Id] > 0
    ) AS [r6]
    WHERE [r6].[row] <= 1
) AS [r7] ON [r5].[Key] = [r7].[Key] OR ([r5].[Key] IS NULL AND [r7].[Key] IS NULL)
""");
        }
    }

    public override async Task Where_on_root_property_on_GroupBy_First()
    {
        await base.Where_on_root_property_on_GroupBy_First();

        AssertSql(
            """
SELECT [r7].[Id], [r7].[Name], [r7].[c], [r7].[c0], [r7].[c1]
FROM (
    SELECT [r0].[Key]
    FROM (
        SELECT [r].[Id] % 2 AS [Key]
        FROM [RootEntity] AS [r]
    ) AS [r0]
    GROUP BY [r0].[Key]
    HAVING (
        SELECT TOP(1) [r3].[Id]
        FROM (
            SELECT [r4].[Id], [r4].[Id] % 2 AS [Key]
            FROM [RootEntity] AS [r4]
        ) AS [r3]
        WHERE ([r0].[Key] = [r3].[Key] OR ([r0].[Key] IS NULL AND [r3].[Key] IS NULL)) AND [r3].[Id] > 0
        ORDER BY [r3].[Id]) > 1
) AS [r5]
LEFT JOIN (
    SELECT [r6].[Id], [r6].[Name], [r6].[c] AS [c], [r6].[c0] AS [c0], [r6].[c1] AS [c1], [r6].[Key]
    FROM (
        SELECT [r1].[Id], [r1].[Name], [r1].[c] AS [c], [r1].[c0] AS [c0], [r1].[c1] AS [c1], [r1].[Key], ROW_NUMBER() OVER(PARTITION BY [r1].[Key] ORDER BY [r1].[Id]) AS [row]
        FROM (
            SELECT [r2].[Id], [r2].[Name], [r2].[AssociateCollection] AS [c], [r2].[OptionalAssociate] AS [c0], [r2].[RequiredAssociate] AS [c1], [r2].[Id] % 2 AS [Key]
            FROM [RootEntity] AS [r2]
        ) AS [r1]
        WHERE [r1].[Id] > 0
    ) AS [r6]
    WHERE [r6].[row] <= 1
) AS [r7] ON [r5].[Key] = [r7].[Key] OR ([r5].[Key] IS NULL AND [r7].[Key] IS NULL)
""");
    }

    public override async Task Select_multiple_associates_on_GroupBy_OrderByDescending_First()
    {
        await base.Select_multiple_associates_on_GroupBy_OrderByDescending_First();

        if (Fixture.UsingJsonType)
        {
            AssertSql(
                """
SELECT [r1].[Id], [r1].[c1], JSON_QUERY([r1].[c1], '$.RequiredNestedAssociate')
FROM (
    SELECT [r0].[Id], [r0].[c1] AS [c1], ROW_NUMBER() OVER(PARTITION BY [r0].[Key] ORDER BY [r0].[Id] DESC) AS [row]
    FROM (
        SELECT [r].[Id], [r].[RequiredAssociate] AS [c1], [r].[Id] % 2 AS [Key]
        FROM [RootEntity] AS [r]
    ) AS [r0]
) AS [r1]
WHERE [r1].[row] <= 1
ORDER BY JSON_VALUE([r1].[c1], '$.Int' RETURNING int) DESC, [r1].[Id]
""");
        }
        else
        {
            AssertSql(
                """
SELECT [r1].[Id], [r1].[c1], JSON_QUERY([r1].[c1], '$.RequiredNestedAssociate')
FROM (
    SELECT [r0].[Id], [r0].[c1] AS [c1], ROW_NUMBER() OVER(PARTITION BY [r0].[Key] ORDER BY [r0].[Id] DESC) AS [row]
    FROM (
        SELECT [r].[Id], [r].[RequiredAssociate] AS [c1], [r].[Id] % 2 AS [Key]
        FROM [RootEntity] AS [r]
    ) AS [r0]
) AS [r1]
WHERE [r1].[row] <= 1
ORDER BY CAST(JSON_VALUE([r1].[c1], '$.Int') AS int) DESC, [r1].[Id]
""");
        }
    }

    public override async Task Select_multiple_associates_on_GroupBy_MaxBy()
    {
        await base.Select_multiple_associates_on_GroupBy_MaxBy();

        if (Fixture.UsingJsonType)
        {
            AssertSql(
                """
SELECT [r1].[Id], [r1].[c1], JSON_QUERY([r1].[c1], '$.RequiredNestedAssociate')
FROM (
    SELECT [r0].[Id], [r0].[c1] AS [c1], ROW_NUMBER() OVER(PARTITION BY [r0].[Key] ORDER BY [r0].[Id] DESC) AS [row]
    FROM (
        SELECT [r].[Id], [r].[RequiredAssociate] AS [c1], [r].[Id] % 2 AS [Key]
        FROM [RootEntity] AS [r]
    ) AS [r0]
) AS [r1]
WHERE [r1].[row] <= 1
ORDER BY JSON_VALUE([r1].[c1], '$.Int' RETURNING int) DESC, [r1].[Id]
""");
        }
        else
        {
            AssertSql(
                """
SELECT [r1].[Id], [r1].[c1], JSON_QUERY([r1].[c1], '$.RequiredNestedAssociate')
FROM (
    SELECT [r0].[Id], [r0].[c1] AS [c1], ROW_NUMBER() OVER(PARTITION BY [r0].[Key] ORDER BY [r0].[Id] DESC) AS [row]
    FROM (
        SELECT [r].[Id], [r].[RequiredAssociate] AS [c1], [r].[Id] % 2 AS [Key]
        FROM [RootEntity] AS [r]
    ) AS [r0]
) AS [r1]
WHERE [r1].[row] <= 1
ORDER BY CAST(JSON_VALUE([r1].[c1], '$.Int') AS int) DESC, [r1].[Id]
""");
        }
    }

    public override async Task Where_type_test_on_optional_associate()
    {
        await base.Where_type_test_on_optional_associate();

        AssertSql(
            """
SELECT [r].[Id], [r].[Name], [r].[AssociateCollection], [r].[OptionalAssociate], [r].[RequiredAssociate]
FROM [RootEntity] AS [r]
WHERE [r].[OptionalAssociate] IS NOT NULL
""");
    }

    public override async Task Where_type_test_on_optional_associate_on_GroupBy_First()
    {
        await base.Where_type_test_on_optional_associate_on_GroupBy_First();

        AssertSql(
            """
SELECT [r7].[Id], [r7].[Name], [r7].[c], [r7].[c0], [r7].[c1]
FROM (
    SELECT [r0].[Key]
    FROM (
        SELECT [r].[Id] % 2 AS [Key]
        FROM [RootEntity] AS [r]
    ) AS [r0]
    GROUP BY [r0].[Key]
    HAVING (
        SELECT TOP(1) [r3].[c0]
        FROM (
            SELECT [r4].[Id], [r4].[OptionalAssociate] AS [c0], [r4].[Id] % 2 AS [Key]
            FROM [RootEntity] AS [r4]
        ) AS [r3]
        WHERE ([r0].[Key] = [r3].[Key] OR ([r0].[Key] IS NULL AND [r3].[Key] IS NULL)) AND [r3].[Id] >= 4
        ORDER BY [r3].[Id]) IS NOT NULL
) AS [r5]
LEFT JOIN (
    SELECT [r6].[Id], [r6].[Name], [r6].[c] AS [c], [r6].[c0] AS [c0], [r6].[c1] AS [c1], [r6].[Key]
    FROM (
        SELECT [r1].[Id], [r1].[Name], [r1].[c] AS [c], [r1].[c0] AS [c0], [r1].[c1] AS [c1], [r1].[Key], ROW_NUMBER() OVER(PARTITION BY [r1].[Key] ORDER BY [r1].[Id]) AS [row]
        FROM (
            SELECT [r2].[Id], [r2].[Name], [r2].[AssociateCollection] AS [c], [r2].[OptionalAssociate] AS [c0], [r2].[RequiredAssociate] AS [c1], [r2].[Id] % 2 AS [Key]
            FROM [RootEntity] AS [r2]
        ) AS [r1]
        WHERE [r1].[Id] >= 4
    ) AS [r6]
    WHERE [r6].[row] <= 1
) AS [r7] ON [r5].[Key] = [r7].[Key] OR ([r5].[Key] IS NULL AND [r7].[Key] IS NULL)
""");
    }

    public override async Task Where_optional_associate_is_null_on_GroupBy_First()
    {
        await base.Where_optional_associate_is_null_on_GroupBy_First();

        AssertSql(
            """
SELECT [r7].[Id], [r7].[Name], [r7].[c], [r7].[c0], [r7].[c1]
FROM (
    SELECT [r0].[Key]
    FROM (
        SELECT [r].[Id] % 2 AS [Key]
        FROM [RootEntity] AS [r]
    ) AS [r0]
    GROUP BY [r0].[Key]
    HAVING (
        SELECT TOP(1) [r3].[c0]
        FROM (
            SELECT [r4].[Id], [r4].[OptionalAssociate] AS [c0], [r4].[Id] % 2 AS [Key]
            FROM [RootEntity] AS [r4]
        ) AS [r3]
        WHERE ([r0].[Key] = [r3].[Key] OR ([r0].[Key] IS NULL AND [r3].[Key] IS NULL)) AND [r3].[Id] >= 4
        ORDER BY [r3].[Id]) IS NULL
) AS [r5]
LEFT JOIN (
    SELECT [r6].[Id], [r6].[Name], [r6].[c] AS [c], [r6].[c0] AS [c0], [r6].[c1] AS [c1], [r6].[Key]
    FROM (
        SELECT [r1].[Id], [r1].[Name], [r1].[c] AS [c], [r1].[c0] AS [c0], [r1].[c1] AS [c1], [r1].[Key], ROW_NUMBER() OVER(PARTITION BY [r1].[Key] ORDER BY [r1].[Id]) AS [row]
        FROM (
            SELECT [r2].[Id], [r2].[Name], [r2].[AssociateCollection] AS [c], [r2].[OptionalAssociate] AS [c0], [r2].[RequiredAssociate] AS [c1], [r2].[Id] % 2 AS [Key]
            FROM [RootEntity] AS [r2]
        ) AS [r1]
        WHERE [r1].[Id] >= 4
    ) AS [r6]
    WHERE [r6].[row] <= 1
) AS [r7] ON [r5].[Key] = [r7].[Key] OR ([r5].[Key] IS NULL AND [r7].[Key] IS NULL)
""");
    }

    public override async Task OrderBy_associate_scalar_property_on_GroupBy_First()
    {
        await base.OrderBy_associate_scalar_property_on_GroupBy_First();

        if (Fixture.UsingJsonType)
        {
            AssertSql(
                """
SELECT [r1].[Id], [r1].[Name], [r1].[c], [r1].[c0], [r1].[c1]
FROM (
    SELECT [r0].[Id], [r0].[Name], [r0].[c] AS [c], [r0].[c0] AS [c0], [r0].[c1] AS [c1], ROW_NUMBER() OVER(PARTITION BY [r0].[Key] ORDER BY [r0].[Id] DESC) AS [row]
    FROM (
        SELECT [r].[Id], [r].[Name], [r].[AssociateCollection] AS [c], [r].[OptionalAssociate] AS [c0], [r].[RequiredAssociate] AS [c1], [r].[Id] % 2 AS [Key]
        FROM [RootEntity] AS [r]
    ) AS [r0]
) AS [r1]
WHERE [r1].[row] <= 1
ORDER BY JSON_VALUE([r1].[c1], '$.Int' RETURNING int), [r1].[Id]
""");
        }
        else
        {
            AssertSql(
                """
SELECT [r1].[Id], [r1].[Name], [r1].[c], [r1].[c0], [r1].[c1]
FROM (
    SELECT [r0].[Id], [r0].[Name], [r0].[c] AS [c], [r0].[c0] AS [c0], [r0].[c1] AS [c1], ROW_NUMBER() OVER(PARTITION BY [r0].[Key] ORDER BY [r0].[Id] DESC) AS [row]
    FROM (
        SELECT [r].[Id], [r].[Name], [r].[AssociateCollection] AS [c], [r].[OptionalAssociate] AS [c0], [r].[RequiredAssociate] AS [c1], [r].[Id] % 2 AS [Key]
        FROM [RootEntity] AS [r]
    ) AS [r0]
) AS [r1]
WHERE [r1].[row] <= 1
ORDER BY CAST(JSON_VALUE([r1].[c1], '$.Int') AS int), [r1].[Id]
""");
        }
    }

    #endregion Subquery

    [Fact]
    public virtual void Check_all_tests_overridden()
        => TestHelpers.AssertAllMethodsOverridden(GetType());
}
