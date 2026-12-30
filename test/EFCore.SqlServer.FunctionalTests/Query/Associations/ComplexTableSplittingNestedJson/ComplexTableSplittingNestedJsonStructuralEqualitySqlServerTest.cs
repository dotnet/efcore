// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Query.Associations.ComplexTableSplittingNestedJson;

public class ComplexTableSplittingNestedJsonStructuralEqualitySqlServerTest(ComplexTableSplittingNestedJsonSqlServerFixture fixture, ITestOutputHelper testOutputHelper)
    : ComplexTableSplittingNestedJsonStructuralEqualityRelationalTestBase<ComplexTableSplittingNestedJsonSqlServerFixture>(fixture, testOutputHelper)
{
    public override async Task Two_associates()
    {
        await base.Two_associates();

        if (Fixture.UsingJsonType)
        {
            AssertSql(
                """
SELECT [r].[Id], [r].[Name], [r].[AssociateCollection], [r].[OptionalAssociate_Id], [r].[OptionalAssociate_Int], [r].[OptionalAssociate_Ints], [r].[OptionalAssociate_Name], [r].[OptionalAssociate_String], [r].[OptionalAssociate_NestedCollection], [r].[OptionalAssociate_OptionalNestedAssociate], [r].[OptionalAssociate_RequiredNestedAssociate], [r].[RequiredAssociate_Id], [r].[RequiredAssociate_Int], [r].[RequiredAssociate_Ints], [r].[RequiredAssociate_Name], [r].[RequiredAssociate_String], [r].[RequiredAssociate_NestedCollection], [r].[RequiredAssociate_OptionalNestedAssociate], [r].[RequiredAssociate_RequiredNestedAssociate]
FROM [RootEntity] AS [r]
WHERE [r].[RequiredAssociate_Id] = [r].[OptionalAssociate_Id] AND [r].[RequiredAssociate_Int] = [r].[OptionalAssociate_Int] AND CAST([r].[RequiredAssociate_Ints] AS nvarchar(max)) = CAST([r].[OptionalAssociate_Ints] AS nvarchar(max)) AND [r].[RequiredAssociate_Name] = [r].[OptionalAssociate_Name] AND [r].[RequiredAssociate_String] = [r].[OptionalAssociate_String] AND CAST([r].[RequiredAssociate_NestedCollection] AS nvarchar(max)) = CAST([r].[OptionalAssociate_NestedCollection] AS nvarchar(max)) AND (CAST([r].[RequiredAssociate_OptionalNestedAssociate] AS nvarchar(max)) = CAST([r].[OptionalAssociate_OptionalNestedAssociate] AS nvarchar(max)) OR ([r].[RequiredAssociate_OptionalNestedAssociate] IS NULL AND [r].[OptionalAssociate_OptionalNestedAssociate] IS NULL)) AND CAST([r].[RequiredAssociate_RequiredNestedAssociate] AS nvarchar(max)) = CAST([r].[OptionalAssociate_RequiredNestedAssociate] AS nvarchar(max))
""");
        }
        else
        {
            AssertSql(
                """
SELECT [r].[Id], [r].[Name], [r].[AssociateCollection], [r].[OptionalAssociate_Id], [r].[OptionalAssociate_Int], [r].[OptionalAssociate_Ints], [r].[OptionalAssociate_Name], [r].[OptionalAssociate_String], [r].[OptionalAssociate_NestedCollection], [r].[OptionalAssociate_OptionalNestedAssociate], [r].[OptionalAssociate_RequiredNestedAssociate], [r].[RequiredAssociate_Id], [r].[RequiredAssociate_Int], [r].[RequiredAssociate_Ints], [r].[RequiredAssociate_Name], [r].[RequiredAssociate_String], [r].[RequiredAssociate_NestedCollection], [r].[RequiredAssociate_OptionalNestedAssociate], [r].[RequiredAssociate_RequiredNestedAssociate]
FROM [RootEntity] AS [r]
WHERE [r].[RequiredAssociate_Id] = [r].[OptionalAssociate_Id] AND [r].[RequiredAssociate_Int] = [r].[OptionalAssociate_Int] AND [r].[RequiredAssociate_Ints] = [r].[OptionalAssociate_Ints] AND [r].[RequiredAssociate_Name] = [r].[OptionalAssociate_Name] AND [r].[RequiredAssociate_String] = [r].[OptionalAssociate_String] AND [r].[RequiredAssociate_NestedCollection] = [r].[OptionalAssociate_NestedCollection] AND ([r].[RequiredAssociate_OptionalNestedAssociate] = [r].[OptionalAssociate_OptionalNestedAssociate] OR ([r].[RequiredAssociate_OptionalNestedAssociate] IS NULL AND [r].[OptionalAssociate_OptionalNestedAssociate] IS NULL)) AND [r].[RequiredAssociate_RequiredNestedAssociate] = [r].[OptionalAssociate_RequiredNestedAssociate]
""");
        }
    }

    public override async Task Two_nested_associates()
    {
        await base.Two_nested_associates();

        if (Fixture.UsingJsonType)
        {
            AssertSql(
                """
SELECT [r].[Id], [r].[Name], [r].[AssociateCollection], [r].[OptionalAssociate_Id], [r].[OptionalAssociate_Int], [r].[OptionalAssociate_Ints], [r].[OptionalAssociate_Name], [r].[OptionalAssociate_String], [r].[OptionalAssociate_NestedCollection], [r].[OptionalAssociate_OptionalNestedAssociate], [r].[OptionalAssociate_RequiredNestedAssociate], [r].[RequiredAssociate_Id], [r].[RequiredAssociate_Int], [r].[RequiredAssociate_Ints], [r].[RequiredAssociate_Name], [r].[RequiredAssociate_String], [r].[RequiredAssociate_NestedCollection], [r].[RequiredAssociate_OptionalNestedAssociate], [r].[RequiredAssociate_RequiredNestedAssociate]
FROM [RootEntity] AS [r]
WHERE CAST([r].[RequiredAssociate_RequiredNestedAssociate] AS nvarchar(max)) = CAST([r].[OptionalAssociate_RequiredNestedAssociate] AS nvarchar(max))
""");
        }
        else
        {
            AssertSql(
                """
SELECT [r].[Id], [r].[Name], [r].[AssociateCollection], [r].[OptionalAssociate_Id], [r].[OptionalAssociate_Int], [r].[OptionalAssociate_Ints], [r].[OptionalAssociate_Name], [r].[OptionalAssociate_String], [r].[OptionalAssociate_NestedCollection], [r].[OptionalAssociate_OptionalNestedAssociate], [r].[OptionalAssociate_RequiredNestedAssociate], [r].[RequiredAssociate_Id], [r].[RequiredAssociate_Int], [r].[RequiredAssociate_Ints], [r].[RequiredAssociate_Name], [r].[RequiredAssociate_String], [r].[RequiredAssociate_NestedCollection], [r].[RequiredAssociate_OptionalNestedAssociate], [r].[RequiredAssociate_RequiredNestedAssociate]
FROM [RootEntity] AS [r]
WHERE [r].[RequiredAssociate_RequiredNestedAssociate] = [r].[OptionalAssociate_RequiredNestedAssociate]
""");
        }
    }

    public override async Task Not_equals()
    {
        await base.Not_equals();

        if (Fixture.UsingJsonType)
        {
            AssertSql(
                """
SELECT [r].[Id], [r].[Name], [r].[AssociateCollection], [r].[OptionalAssociate_Id], [r].[OptionalAssociate_Int], [r].[OptionalAssociate_Ints], [r].[OptionalAssociate_Name], [r].[OptionalAssociate_String], [r].[OptionalAssociate_NestedCollection], [r].[OptionalAssociate_OptionalNestedAssociate], [r].[OptionalAssociate_RequiredNestedAssociate], [r].[RequiredAssociate_Id], [r].[RequiredAssociate_Int], [r].[RequiredAssociate_Ints], [r].[RequiredAssociate_Name], [r].[RequiredAssociate_String], [r].[RequiredAssociate_NestedCollection], [r].[RequiredAssociate_OptionalNestedAssociate], [r].[RequiredAssociate_RequiredNestedAssociate]
FROM [RootEntity] AS [r]
WHERE [r].[RequiredAssociate_Id] <> [r].[OptionalAssociate_Id] OR [r].[OptionalAssociate_Id] IS NULL OR [r].[RequiredAssociate_Int] <> [r].[OptionalAssociate_Int] OR [r].[OptionalAssociate_Int] IS NULL OR CAST([r].[RequiredAssociate_Ints] AS nvarchar(max)) <> CAST([r].[OptionalAssociate_Ints] AS nvarchar(max)) OR [r].[OptionalAssociate_Ints] IS NULL OR [r].[RequiredAssociate_Name] <> [r].[OptionalAssociate_Name] OR [r].[OptionalAssociate_Name] IS NULL OR [r].[RequiredAssociate_String] <> [r].[OptionalAssociate_String] OR [r].[OptionalAssociate_String] IS NULL OR CAST([r].[RequiredAssociate_NestedCollection] AS nvarchar(max)) <> CAST([r].[OptionalAssociate_NestedCollection] AS nvarchar(max)) OR [r].[OptionalAssociate_NestedCollection] IS NULL OR ((CAST([r].[RequiredAssociate_OptionalNestedAssociate] AS nvarchar(max)) <> CAST([r].[OptionalAssociate_OptionalNestedAssociate] AS nvarchar(max)) OR [r].[RequiredAssociate_OptionalNestedAssociate] IS NULL OR [r].[OptionalAssociate_OptionalNestedAssociate] IS NULL) AND ([r].[RequiredAssociate_OptionalNestedAssociate] IS NOT NULL OR [r].[OptionalAssociate_OptionalNestedAssociate] IS NOT NULL)) OR CAST([r].[RequiredAssociate_RequiredNestedAssociate] AS nvarchar(max)) <> CAST([r].[OptionalAssociate_RequiredNestedAssociate] AS nvarchar(max)) OR [r].[OptionalAssociate_RequiredNestedAssociate] IS NULL
""");
        }
        else
        {
            AssertSql(
                """
SELECT [r].[Id], [r].[Name], [r].[AssociateCollection], [r].[OptionalAssociate_Id], [r].[OptionalAssociate_Int], [r].[OptionalAssociate_Ints], [r].[OptionalAssociate_Name], [r].[OptionalAssociate_String], [r].[OptionalAssociate_NestedCollection], [r].[OptionalAssociate_OptionalNestedAssociate], [r].[OptionalAssociate_RequiredNestedAssociate], [r].[RequiredAssociate_Id], [r].[RequiredAssociate_Int], [r].[RequiredAssociate_Ints], [r].[RequiredAssociate_Name], [r].[RequiredAssociate_String], [r].[RequiredAssociate_NestedCollection], [r].[RequiredAssociate_OptionalNestedAssociate], [r].[RequiredAssociate_RequiredNestedAssociate]
FROM [RootEntity] AS [r]
WHERE [r].[RequiredAssociate_Id] <> [r].[OptionalAssociate_Id] OR [r].[OptionalAssociate_Id] IS NULL OR [r].[RequiredAssociate_Int] <> [r].[OptionalAssociate_Int] OR [r].[OptionalAssociate_Int] IS NULL OR [r].[RequiredAssociate_Ints] <> [r].[OptionalAssociate_Ints] OR [r].[OptionalAssociate_Ints] IS NULL OR [r].[RequiredAssociate_Name] <> [r].[OptionalAssociate_Name] OR [r].[OptionalAssociate_Name] IS NULL OR [r].[RequiredAssociate_String] <> [r].[OptionalAssociate_String] OR [r].[OptionalAssociate_String] IS NULL OR [r].[RequiredAssociate_NestedCollection] <> [r].[OptionalAssociate_NestedCollection] OR [r].[OptionalAssociate_NestedCollection] IS NULL OR (([r].[RequiredAssociate_OptionalNestedAssociate] <> [r].[OptionalAssociate_OptionalNestedAssociate] OR [r].[RequiredAssociate_OptionalNestedAssociate] IS NULL OR [r].[OptionalAssociate_OptionalNestedAssociate] IS NULL) AND ([r].[RequiredAssociate_OptionalNestedAssociate] IS NOT NULL OR [r].[OptionalAssociate_OptionalNestedAssociate] IS NOT NULL)) OR [r].[RequiredAssociate_RequiredNestedAssociate] <> [r].[OptionalAssociate_RequiredNestedAssociate] OR [r].[OptionalAssociate_RequiredNestedAssociate] IS NULL
""");
        }
    }

    public override async Task Associate_with_inline_null()
    {
        await base.Associate_with_inline_null();

        AssertSql(
            """
SELECT [r].[Id], [r].[Name], [r].[AssociateCollection], [r].[OptionalAssociate_Id], [r].[OptionalAssociate_Int], [r].[OptionalAssociate_Ints], [r].[OptionalAssociate_Name], [r].[OptionalAssociate_String], [r].[OptionalAssociate_NestedCollection], [r].[OptionalAssociate_OptionalNestedAssociate], [r].[OptionalAssociate_RequiredNestedAssociate], [r].[RequiredAssociate_Id], [r].[RequiredAssociate_Int], [r].[RequiredAssociate_Ints], [r].[RequiredAssociate_Name], [r].[RequiredAssociate_String], [r].[RequiredAssociate_NestedCollection], [r].[RequiredAssociate_OptionalNestedAssociate], [r].[RequiredAssociate_RequiredNestedAssociate]
FROM [RootEntity] AS [r]
WHERE [r].[OptionalAssociate_Id] IS NULL
""");
    }

    public override async Task Associate_with_parameter_null()
    {
        await base.Associate_with_parameter_null();

        if (Fixture.UsingJsonType)
        {
            AssertSql(
                """
SELECT [r].[Id], [r].[Name], [r].[AssociateCollection], [r].[OptionalAssociate_Id], [r].[OptionalAssociate_Int], [r].[OptionalAssociate_Ints], [r].[OptionalAssociate_Name], [r].[OptionalAssociate_String], [r].[OptionalAssociate_NestedCollection], [r].[OptionalAssociate_OptionalNestedAssociate], [r].[OptionalAssociate_RequiredNestedAssociate], [r].[RequiredAssociate_Id], [r].[RequiredAssociate_Int], [r].[RequiredAssociate_Ints], [r].[RequiredAssociate_Name], [r].[RequiredAssociate_String], [r].[RequiredAssociate_NestedCollection], [r].[RequiredAssociate_OptionalNestedAssociate], [r].[RequiredAssociate_RequiredNestedAssociate]
FROM [RootEntity] AS [r]
WHERE [r].[OptionalAssociate_Id] IS NULL AND [r].[OptionalAssociate_Int] IS NULL AND (CAST([r].[OptionalAssociate_Ints] AS nvarchar(max)) = CAST(NULL AS nvarchar(max)) OR [r].[OptionalAssociate_Ints] IS NULL) AND [r].[OptionalAssociate_Name] IS NULL AND [r].[OptionalAssociate_String] IS NULL AND (CAST([r].[OptionalAssociate_NestedCollection] AS nvarchar(max)) = CAST(NULL AS nvarchar(max)) OR [r].[OptionalAssociate_NestedCollection] IS NULL) AND (CAST([r].[OptionalAssociate_OptionalNestedAssociate] AS nvarchar(max)) = CAST(NULL AS nvarchar(max)) OR [r].[OptionalAssociate_OptionalNestedAssociate] IS NULL) AND (CAST([r].[OptionalAssociate_RequiredNestedAssociate] AS nvarchar(max)) = CAST(NULL AS nvarchar(max)) OR [r].[OptionalAssociate_RequiredNestedAssociate] IS NULL)
""");
        }
        else
        {
            AssertSql(
                """
SELECT [r].[Id], [r].[Name], [r].[AssociateCollection], [r].[OptionalAssociate_Id], [r].[OptionalAssociate_Int], [r].[OptionalAssociate_Ints], [r].[OptionalAssociate_Name], [r].[OptionalAssociate_String], [r].[OptionalAssociate_NestedCollection], [r].[OptionalAssociate_OptionalNestedAssociate], [r].[OptionalAssociate_RequiredNestedAssociate], [r].[RequiredAssociate_Id], [r].[RequiredAssociate_Int], [r].[RequiredAssociate_Ints], [r].[RequiredAssociate_Name], [r].[RequiredAssociate_String], [r].[RequiredAssociate_NestedCollection], [r].[RequiredAssociate_OptionalNestedAssociate], [r].[RequiredAssociate_RequiredNestedAssociate]
FROM [RootEntity] AS [r]
WHERE [r].[OptionalAssociate_Id] IS NULL AND [r].[OptionalAssociate_Int] IS NULL AND [r].[OptionalAssociate_Ints] IS NULL AND [r].[OptionalAssociate_Name] IS NULL AND [r].[OptionalAssociate_String] IS NULL AND [r].[OptionalAssociate_NestedCollection] IS NULL AND [r].[OptionalAssociate_OptionalNestedAssociate] IS NULL AND [r].[OptionalAssociate_RequiredNestedAssociate] IS NULL
""");
        }
    }

    public override async Task Nested_associate_with_inline_null()
    {
        await base.Nested_associate_with_inline_null();

        AssertSql(
            """
SELECT [r].[Id], [r].[Name], [r].[AssociateCollection], [r].[OptionalAssociate_Id], [r].[OptionalAssociate_Int], [r].[OptionalAssociate_Ints], [r].[OptionalAssociate_Name], [r].[OptionalAssociate_String], [r].[OptionalAssociate_NestedCollection], [r].[OptionalAssociate_OptionalNestedAssociate], [r].[OptionalAssociate_RequiredNestedAssociate], [r].[RequiredAssociate_Id], [r].[RequiredAssociate_Int], [r].[RequiredAssociate_Ints], [r].[RequiredAssociate_Name], [r].[RequiredAssociate_String], [r].[RequiredAssociate_NestedCollection], [r].[RequiredAssociate_OptionalNestedAssociate], [r].[RequiredAssociate_RequiredNestedAssociate]
FROM [RootEntity] AS [r]
WHERE [r].[RequiredAssociate_OptionalNestedAssociate] IS NULL
""");
    }

    public override async Task Nested_associate_with_inline()
    {
        await base.Nested_associate_with_inline();

        if (Fixture.UsingJsonType)
        {
            AssertSql(
                """
SELECT [r].[Id], [r].[Name], [r].[AssociateCollection], [r].[OptionalAssociate_Id], [r].[OptionalAssociate_Int], [r].[OptionalAssociate_Ints], [r].[OptionalAssociate_Name], [r].[OptionalAssociate_String], [r].[OptionalAssociate_NestedCollection], [r].[OptionalAssociate_OptionalNestedAssociate], [r].[OptionalAssociate_RequiredNestedAssociate], [r].[RequiredAssociate_Id], [r].[RequiredAssociate_Int], [r].[RequiredAssociate_Ints], [r].[RequiredAssociate_Name], [r].[RequiredAssociate_String], [r].[RequiredAssociate_NestedCollection], [r].[RequiredAssociate_OptionalNestedAssociate], [r].[RequiredAssociate_RequiredNestedAssociate]
FROM [RootEntity] AS [r]
WHERE CAST([r].[RequiredAssociate_RequiredNestedAssociate] AS nvarchar(max)) = N'{"Id":1000,"Int":8,"Ints":[1,2,3],"Name":"Root1_RequiredAssociate_RequiredNestedAssociate","String":"foo"}'
""");
        }
        else
        {
            AssertSql(
                """
SELECT [r].[Id], [r].[Name], [r].[AssociateCollection], [r].[OptionalAssociate_Id], [r].[OptionalAssociate_Int], [r].[OptionalAssociate_Ints], [r].[OptionalAssociate_Name], [r].[OptionalAssociate_String], [r].[OptionalAssociate_NestedCollection], [r].[OptionalAssociate_OptionalNestedAssociate], [r].[OptionalAssociate_RequiredNestedAssociate], [r].[RequiredAssociate_Id], [r].[RequiredAssociate_Int], [r].[RequiredAssociate_Ints], [r].[RequiredAssociate_Name], [r].[RequiredAssociate_String], [r].[RequiredAssociate_NestedCollection], [r].[RequiredAssociate_OptionalNestedAssociate], [r].[RequiredAssociate_RequiredNestedAssociate]
FROM [RootEntity] AS [r]
WHERE [r].[RequiredAssociate_RequiredNestedAssociate] = '{"Id":1000,"Int":8,"Ints":[1,2,3],"Name":"Root1_RequiredAssociate_RequiredNestedAssociate","String":"foo"}'
""");
        }
    }

    public override async Task Nested_associate_with_parameter()
    {
        await base.Nested_associate_with_parameter();

        if (Fixture.UsingJsonType)
        {
            AssertSql(
                """
@entity_equality_nested='{"Id":1000,"Int":8,"Ints":[1,2,3],"Name":"Root1_RequiredAssociate_RequiredNestedAssociate","String":"foo"}' (Size = 4000)

SELECT [r].[Id], [r].[Name], [r].[AssociateCollection], [r].[OptionalAssociate_Id], [r].[OptionalAssociate_Int], [r].[OptionalAssociate_Ints], [r].[OptionalAssociate_Name], [r].[OptionalAssociate_String], [r].[OptionalAssociate_NestedCollection], [r].[OptionalAssociate_OptionalNestedAssociate], [r].[OptionalAssociate_RequiredNestedAssociate], [r].[RequiredAssociate_Id], [r].[RequiredAssociate_Int], [r].[RequiredAssociate_Ints], [r].[RequiredAssociate_Name], [r].[RequiredAssociate_String], [r].[RequiredAssociate_NestedCollection], [r].[RequiredAssociate_OptionalNestedAssociate], [r].[RequiredAssociate_RequiredNestedAssociate]
FROM [RootEntity] AS [r]
WHERE CAST([r].[RequiredAssociate_RequiredNestedAssociate] AS nvarchar(max)) = CAST(@entity_equality_nested AS nvarchar(max))
""");
        }
        else
        {
            AssertSql(
                """
@entity_equality_nested='{"Id":1000,"Int":8,"Ints":[1,2,3],"Name":"Root1_RequiredAssociate_RequiredNestedAssociate","String":"foo"}' (Size = 4000)

SELECT [r].[Id], [r].[Name], [r].[AssociateCollection], [r].[OptionalAssociate_Id], [r].[OptionalAssociate_Int], [r].[OptionalAssociate_Ints], [r].[OptionalAssociate_Name], [r].[OptionalAssociate_String], [r].[OptionalAssociate_NestedCollection], [r].[OptionalAssociate_OptionalNestedAssociate], [r].[OptionalAssociate_RequiredNestedAssociate], [r].[RequiredAssociate_Id], [r].[RequiredAssociate_Int], [r].[RequiredAssociate_Ints], [r].[RequiredAssociate_Name], [r].[RequiredAssociate_String], [r].[RequiredAssociate_NestedCollection], [r].[RequiredAssociate_OptionalNestedAssociate], [r].[RequiredAssociate_RequiredNestedAssociate]
FROM [RootEntity] AS [r]
WHERE [r].[RequiredAssociate_RequiredNestedAssociate] = @entity_equality_nested
""");
        }
    }

    public override async Task Two_nested_collections()
    {
        await base.Two_nested_collections();

        if (Fixture.UsingJsonType)
        {
            AssertSql(
                """
SELECT [r].[Id], [r].[Name], [r].[AssociateCollection], [r].[OptionalAssociate_Id], [r].[OptionalAssociate_Int], [r].[OptionalAssociate_Ints], [r].[OptionalAssociate_Name], [r].[OptionalAssociate_String], [r].[OptionalAssociate_NestedCollection], [r].[OptionalAssociate_OptionalNestedAssociate], [r].[OptionalAssociate_RequiredNestedAssociate], [r].[RequiredAssociate_Id], [r].[RequiredAssociate_Int], [r].[RequiredAssociate_Ints], [r].[RequiredAssociate_Name], [r].[RequiredAssociate_String], [r].[RequiredAssociate_NestedCollection], [r].[RequiredAssociate_OptionalNestedAssociate], [r].[RequiredAssociate_RequiredNestedAssociate]
FROM [RootEntity] AS [r]
WHERE CAST([r].[RequiredAssociate_NestedCollection] AS nvarchar(max)) = CAST([r].[OptionalAssociate_NestedCollection] AS nvarchar(max))
""");
        }
        else
        {
            AssertSql(
                """
SELECT [r].[Id], [r].[Name], [r].[AssociateCollection], [r].[OptionalAssociate_Id], [r].[OptionalAssociate_Int], [r].[OptionalAssociate_Ints], [r].[OptionalAssociate_Name], [r].[OptionalAssociate_String], [r].[OptionalAssociate_NestedCollection], [r].[OptionalAssociate_OptionalNestedAssociate], [r].[OptionalAssociate_RequiredNestedAssociate], [r].[RequiredAssociate_Id], [r].[RequiredAssociate_Int], [r].[RequiredAssociate_Ints], [r].[RequiredAssociate_Name], [r].[RequiredAssociate_String], [r].[RequiredAssociate_NestedCollection], [r].[RequiredAssociate_OptionalNestedAssociate], [r].[RequiredAssociate_RequiredNestedAssociate]
FROM [RootEntity] AS [r]
WHERE [r].[RequiredAssociate_NestedCollection] = [r].[OptionalAssociate_NestedCollection]
""");
        }
    }

    public override async Task Nested_collection_with_inline()
    {
        await base.Nested_collection_with_inline();

        if (Fixture.UsingJsonType)
        {
            AssertSql(
                """
SELECT [r].[Id], [r].[Name], [r].[AssociateCollection], [r].[OptionalAssociate_Id], [r].[OptionalAssociate_Int], [r].[OptionalAssociate_Ints], [r].[OptionalAssociate_Name], [r].[OptionalAssociate_String], [r].[OptionalAssociate_NestedCollection], [r].[OptionalAssociate_OptionalNestedAssociate], [r].[OptionalAssociate_RequiredNestedAssociate], [r].[RequiredAssociate_Id], [r].[RequiredAssociate_Int], [r].[RequiredAssociate_Ints], [r].[RequiredAssociate_Name], [r].[RequiredAssociate_String], [r].[RequiredAssociate_NestedCollection], [r].[RequiredAssociate_OptionalNestedAssociate], [r].[RequiredAssociate_RequiredNestedAssociate]
FROM [RootEntity] AS [r]
WHERE CAST([r].[RequiredAssociate_NestedCollection] AS nvarchar(max)) = N'[{"Id":1002,"Int":8,"Ints":[1,2,3],"Name":"Root1_RequiredAssociate_NestedCollection_1","String":"foo"},{"Id":1003,"Int":8,"Ints":[1,2,3],"Name":"Root1_RequiredAssociate_NestedCollection_2","String":"foo"}]'
""");
        }
        else
        {
            AssertSql(
                """
SELECT [r].[Id], [r].[Name], [r].[AssociateCollection], [r].[OptionalAssociate_Id], [r].[OptionalAssociate_Int], [r].[OptionalAssociate_Ints], [r].[OptionalAssociate_Name], [r].[OptionalAssociate_String], [r].[OptionalAssociate_NestedCollection], [r].[OptionalAssociate_OptionalNestedAssociate], [r].[OptionalAssociate_RequiredNestedAssociate], [r].[RequiredAssociate_Id], [r].[RequiredAssociate_Int], [r].[RequiredAssociate_Ints], [r].[RequiredAssociate_Name], [r].[RequiredAssociate_String], [r].[RequiredAssociate_NestedCollection], [r].[RequiredAssociate_OptionalNestedAssociate], [r].[RequiredAssociate_RequiredNestedAssociate]
FROM [RootEntity] AS [r]
WHERE [r].[RequiredAssociate_NestedCollection] = '[{"Id":1002,"Int":8,"Ints":[1,2,3],"Name":"Root1_RequiredAssociate_NestedCollection_1","String":"foo"},{"Id":1003,"Int":8,"Ints":[1,2,3],"Name":"Root1_RequiredAssociate_NestedCollection_2","String":"foo"}]'
""");
        }
    }

    public override async Task Nested_collection_with_parameter()
    {
        await base.Nested_collection_with_parameter();

        if (Fixture.UsingJsonType)
        {
            AssertSql(
                """
@entity_equality_nestedCollection='[{"Id":1002,"Int":8,"Ints":[1,2,3],"Name":"Root1_RequiredAssociate_NestedCollection_1","String":"foo"},{"Id":1003,"Int":8,"Ints":[1,2,3],"Name":"Root1_RequiredAssociate_NestedCollection_2","String":"foo"}]' (Size = 4000)

SELECT [r].[Id], [r].[Name], [r].[AssociateCollection], [r].[OptionalAssociate_Id], [r].[OptionalAssociate_Int], [r].[OptionalAssociate_Ints], [r].[OptionalAssociate_Name], [r].[OptionalAssociate_String], [r].[OptionalAssociate_NestedCollection], [r].[OptionalAssociate_OptionalNestedAssociate], [r].[OptionalAssociate_RequiredNestedAssociate], [r].[RequiredAssociate_Id], [r].[RequiredAssociate_Int], [r].[RequiredAssociate_Ints], [r].[RequiredAssociate_Name], [r].[RequiredAssociate_String], [r].[RequiredAssociate_NestedCollection], [r].[RequiredAssociate_OptionalNestedAssociate], [r].[RequiredAssociate_RequiredNestedAssociate]
FROM [RootEntity] AS [r]
WHERE CAST([r].[RequiredAssociate_NestedCollection] AS nvarchar(max)) = CAST(@entity_equality_nestedCollection AS nvarchar(max))
""");
        }
        else
        {
            AssertSql(
                """
@entity_equality_nestedCollection='[{"Id":1002,"Int":8,"Ints":[1,2,3],"Name":"Root1_RequiredAssociate_NestedCollection_1","String":"foo"},{"Id":1003,"Int":8,"Ints":[1,2,3],"Name":"Root1_RequiredAssociate_NestedCollection_2","String":"foo"}]' (Size = 4000)

SELECT [r].[Id], [r].[Name], [r].[AssociateCollection], [r].[OptionalAssociate_Id], [r].[OptionalAssociate_Int], [r].[OptionalAssociate_Ints], [r].[OptionalAssociate_Name], [r].[OptionalAssociate_String], [r].[OptionalAssociate_NestedCollection], [r].[OptionalAssociate_OptionalNestedAssociate], [r].[OptionalAssociate_RequiredNestedAssociate], [r].[RequiredAssociate_Id], [r].[RequiredAssociate_Int], [r].[RequiredAssociate_Ints], [r].[RequiredAssociate_Name], [r].[RequiredAssociate_String], [r].[RequiredAssociate_NestedCollection], [r].[RequiredAssociate_OptionalNestedAssociate], [r].[RequiredAssociate_RequiredNestedAssociate]
FROM [RootEntity] AS [r]
WHERE [r].[RequiredAssociate_NestedCollection] = @entity_equality_nestedCollection
""");
        }
    }

    public override async Task Contains_with_inline()
    {
        await base.Contains_with_inline();

        if (Fixture.UsingJsonType)
        {
            AssertSql(
                """
SELECT [r].[Id], [r].[Name], [r].[AssociateCollection], [r].[OptionalAssociate_Id], [r].[OptionalAssociate_Int], [r].[OptionalAssociate_Ints], [r].[OptionalAssociate_Name], [r].[OptionalAssociate_String], [r].[OptionalAssociate_NestedCollection], [r].[OptionalAssociate_OptionalNestedAssociate], [r].[OptionalAssociate_RequiredNestedAssociate], [r].[RequiredAssociate_Id], [r].[RequiredAssociate_Int], [r].[RequiredAssociate_Ints], [r].[RequiredAssociate_Name], [r].[RequiredAssociate_String], [r].[RequiredAssociate_NestedCollection], [r].[RequiredAssociate_OptionalNestedAssociate], [r].[RequiredAssociate_RequiredNestedAssociate]
FROM [RootEntity] AS [r]
WHERE EXISTS (
    SELECT 1
    FROM OPENJSON([r].[RequiredAssociate_NestedCollection], '$') WITH (
        [Id] int '$.Id',
        [Int] int '$.Int',
        [Ints] json '$.Ints' AS JSON,
        [Name] nvarchar(max) '$.Name',
        [String] nvarchar(max) '$.String'
    ) AS [r0]
    WHERE [r0].[Id] = 1002 AND [r0].[Int] = 8 AND CAST([r0].[Ints] AS nvarchar(max)) = N'[1,2,3]' AND [r0].[Name] = N'Root1_RequiredAssociate_NestedCollection_1' AND [r0].[String] = N'foo')
""");
        }
        else
        {
            AssertSql(
                """
SELECT [r].[Id], [r].[Name], [r].[AssociateCollection], [r].[OptionalAssociate_Id], [r].[OptionalAssociate_Int], [r].[OptionalAssociate_Ints], [r].[OptionalAssociate_Name], [r].[OptionalAssociate_String], [r].[OptionalAssociate_NestedCollection], [r].[OptionalAssociate_OptionalNestedAssociate], [r].[OptionalAssociate_RequiredNestedAssociate], [r].[RequiredAssociate_Id], [r].[RequiredAssociate_Int], [r].[RequiredAssociate_Ints], [r].[RequiredAssociate_Name], [r].[RequiredAssociate_String], [r].[RequiredAssociate_NestedCollection], [r].[RequiredAssociate_OptionalNestedAssociate], [r].[RequiredAssociate_RequiredNestedAssociate]
FROM [RootEntity] AS [r]
WHERE EXISTS (
    SELECT 1
    FROM OPENJSON([r].[RequiredAssociate_NestedCollection], '$') WITH (
        [Id] int '$.Id',
        [Int] int '$.Int',
        [Ints] nvarchar(max) '$.Ints' AS JSON,
        [Name] nvarchar(max) '$.Name',
        [String] nvarchar(max) '$.String'
    ) AS [r0]
    WHERE [r0].[Id] = 1002 AND [r0].[Int] = 8 AND [r0].[Ints] = N'[1,2,3]' AND [r0].[Name] = N'Root1_RequiredAssociate_NestedCollection_1' AND [r0].[String] = N'foo')
""");
        }
    }

    public override async Task Contains_with_parameter()
    {
        await base.Contains_with_parameter();

        if (Fixture.UsingJsonType)
        {
            AssertSql(
                """
@entity_equality_nested_Id='1002' (Nullable = true)
@entity_equality_nested_Int='8' (Nullable = true)
@entity_equality_nested_Ints='[1,2,3]' (Size = 7)
@entity_equality_nested_Name='Root1_RequiredAssociate_NestedCollection_1' (Size = 4000)
@entity_equality_nested_String='foo' (Size = 4000)

SELECT [r].[Id], [r].[Name], [r].[AssociateCollection], [r].[OptionalAssociate_Id], [r].[OptionalAssociate_Int], [r].[OptionalAssociate_Ints], [r].[OptionalAssociate_Name], [r].[OptionalAssociate_String], [r].[OptionalAssociate_NestedCollection], [r].[OptionalAssociate_OptionalNestedAssociate], [r].[OptionalAssociate_RequiredNestedAssociate], [r].[RequiredAssociate_Id], [r].[RequiredAssociate_Int], [r].[RequiredAssociate_Ints], [r].[RequiredAssociate_Name], [r].[RequiredAssociate_String], [r].[RequiredAssociate_NestedCollection], [r].[RequiredAssociate_OptionalNestedAssociate], [r].[RequiredAssociate_RequiredNestedAssociate]
FROM [RootEntity] AS [r]
WHERE EXISTS (
    SELECT 1
    FROM OPENJSON([r].[RequiredAssociate_NestedCollection], '$') WITH (
        [Id] int '$.Id',
        [Int] int '$.Int',
        [Ints] json '$.Ints' AS JSON,
        [Name] nvarchar(max) '$.Name',
        [String] nvarchar(max) '$.String'
    ) AS [r0]
    WHERE [r0].[Id] = @entity_equality_nested_Id AND [r0].[Int] = @entity_equality_nested_Int AND CAST([r0].[Ints] AS nvarchar(max)) = CAST(@entity_equality_nested_Ints AS nvarchar(max)) AND [r0].[Name] = @entity_equality_nested_Name AND [r0].[String] = @entity_equality_nested_String)
""");
        }
        else
        {
            AssertSql(
                """
@entity_equality_nested_Id='1002' (Nullable = true)
@entity_equality_nested_Int='8' (Nullable = true)
@entity_equality_nested_Ints='[1,2,3]' (Size = 4000)
@entity_equality_nested_Name='Root1_RequiredAssociate_NestedCollection_1' (Size = 4000)
@entity_equality_nested_String='foo' (Size = 4000)

SELECT [r].[Id], [r].[Name], [r].[AssociateCollection], [r].[OptionalAssociate_Id], [r].[OptionalAssociate_Int], [r].[OptionalAssociate_Ints], [r].[OptionalAssociate_Name], [r].[OptionalAssociate_String], [r].[OptionalAssociate_NestedCollection], [r].[OptionalAssociate_OptionalNestedAssociate], [r].[OptionalAssociate_RequiredNestedAssociate], [r].[RequiredAssociate_Id], [r].[RequiredAssociate_Int], [r].[RequiredAssociate_Ints], [r].[RequiredAssociate_Name], [r].[RequiredAssociate_String], [r].[RequiredAssociate_NestedCollection], [r].[RequiredAssociate_OptionalNestedAssociate], [r].[RequiredAssociate_RequiredNestedAssociate]
FROM [RootEntity] AS [r]
WHERE EXISTS (
    SELECT 1
    FROM OPENJSON([r].[RequiredAssociate_NestedCollection], '$') WITH (
        [Id] int '$.Id',
        [Int] int '$.Int',
        [Ints] nvarchar(max) '$.Ints' AS JSON,
        [Name] nvarchar(max) '$.Name',
        [String] nvarchar(max) '$.String'
    ) AS [r0]
    WHERE [r0].[Id] = @entity_equality_nested_Id AND [r0].[Int] = @entity_equality_nested_Int AND [r0].[Ints] = @entity_equality_nested_Ints AND [r0].[Name] = @entity_equality_nested_Name AND [r0].[String] = @entity_equality_nested_String)
""");
        }
    }

    public override async Task Contains_with_operators_composed_on_the_collection()
    {
        await base.Contains_with_operators_composed_on_the_collection();

        if (Fixture.UsingJsonType)
        {
            AssertSql(
                """
@get_Item_Int='106'
@entity_equality_get_Item_Id='3003' (Nullable = true)
@entity_equality_get_Item_Int='108' (Nullable = true)
@entity_equality_get_Item_Ints='[8,9,109]' (Size = 9)
@entity_equality_get_Item_Name='Root3_RequiredAssociate_NestedCollection_2' (Size = 4000)
@entity_equality_get_Item_String='foo104' (Size = 4000)

SELECT [r].[Id], [r].[Name], [r].[AssociateCollection], [r].[OptionalAssociate_Id], [r].[OptionalAssociate_Int], [r].[OptionalAssociate_Ints], [r].[OptionalAssociate_Name], [r].[OptionalAssociate_String], [r].[OptionalAssociate_NestedCollection], [r].[OptionalAssociate_OptionalNestedAssociate], [r].[OptionalAssociate_RequiredNestedAssociate], [r].[RequiredAssociate_Id], [r].[RequiredAssociate_Int], [r].[RequiredAssociate_Ints], [r].[RequiredAssociate_Name], [r].[RequiredAssociate_String], [r].[RequiredAssociate_NestedCollection], [r].[RequiredAssociate_OptionalNestedAssociate], [r].[RequiredAssociate_RequiredNestedAssociate]
FROM [RootEntity] AS [r]
WHERE EXISTS (
    SELECT 1
    FROM OPENJSON([r].[RequiredAssociate_NestedCollection], '$') WITH (
        [Id] int '$.Id',
        [Int] int '$.Int',
        [Ints] json '$.Ints' AS JSON,
        [Name] nvarchar(max) '$.Name',
        [String] nvarchar(max) '$.String'
    ) AS [r0]
    WHERE [r0].[Int] > @get_Item_Int AND [r0].[Id] = @entity_equality_get_Item_Id AND [r0].[Int] = @entity_equality_get_Item_Int AND CAST([r0].[Ints] AS nvarchar(max)) = CAST(@entity_equality_get_Item_Ints AS nvarchar(max)) AND [r0].[Name] = @entity_equality_get_Item_Name AND [r0].[String] = @entity_equality_get_Item_String)
""");
        }
        else
        {
            AssertSql(
                """
@get_Item_Int='106'
@entity_equality_get_Item_Id='3003' (Nullable = true)
@entity_equality_get_Item_Int='108' (Nullable = true)
@entity_equality_get_Item_Ints='[8,9,109]' (Size = 4000)
@entity_equality_get_Item_Name='Root3_RequiredAssociate_NestedCollection_2' (Size = 4000)
@entity_equality_get_Item_String='foo104' (Size = 4000)

SELECT [r].[Id], [r].[Name], [r].[AssociateCollection], [r].[OptionalAssociate_Id], [r].[OptionalAssociate_Int], [r].[OptionalAssociate_Ints], [r].[OptionalAssociate_Name], [r].[OptionalAssociate_String], [r].[OptionalAssociate_NestedCollection], [r].[OptionalAssociate_OptionalNestedAssociate], [r].[OptionalAssociate_RequiredNestedAssociate], [r].[RequiredAssociate_Id], [r].[RequiredAssociate_Int], [r].[RequiredAssociate_Ints], [r].[RequiredAssociate_Name], [r].[RequiredAssociate_String], [r].[RequiredAssociate_NestedCollection], [r].[RequiredAssociate_OptionalNestedAssociate], [r].[RequiredAssociate_RequiredNestedAssociate]
FROM [RootEntity] AS [r]
WHERE EXISTS (
    SELECT 1
    FROM OPENJSON([r].[RequiredAssociate_NestedCollection], '$') WITH (
        [Id] int '$.Id',
        [Int] int '$.Int',
        [Ints] nvarchar(max) '$.Ints' AS JSON,
        [Name] nvarchar(max) '$.Name',
        [String] nvarchar(max) '$.String'
    ) AS [r0]
    WHERE [r0].[Int] > @get_Item_Int AND [r0].[Id] = @entity_equality_get_Item_Id AND [r0].[Int] = @entity_equality_get_Item_Int AND [r0].[Ints] = @entity_equality_get_Item_Ints AND [r0].[Name] = @entity_equality_get_Item_Name AND [r0].[String] = @entity_equality_get_Item_String)
""");
        }
    }

    public override async Task Contains_with_nested_and_composed_operators()
    {
        await base.Contains_with_nested_and_composed_operators();

        if (Fixture.UsingJsonType)
        {
            AssertSql(
                """
@get_Item_Id='302'
@entity_equality_get_Item_Id='303' (Nullable = true)
@entity_equality_get_Item_Int='130' (Nullable = true)
@entity_equality_get_Item_Ints='[8,9,131]' (Size = 9)
@entity_equality_get_Item_Name='Root3_AssociateCollection_2' (Size = 4000)
@entity_equality_get_Item_String='foo115' (Size = 4000)
@entity_equality_get_Item_NestedCollection='[{"Id":3014,"Int":136,"Ints":[8,9,137],"Name":"Root3_AssociateCollection_2_NestedCollection_1","String":"foo118"},{"Id":3015,"Int":138,"Ints":[8,9,139],"Name":"Root3_Root1_AssociateCollection_2_NestedCollection_2","String":"foo119"}]' (Size = 4000)
@entity_equality_get_Item_OptionalNestedAssociate='{"Id":3013,"Int":134,"Ints":[8,9,135],"Name":"Root3_AssociateCollection_2_OptionalNestedAssociate","String":"foo117"}' (Size = 4000)
@entity_equality_get_Item_RequiredNestedAssociate='{"Id":3012,"Int":132,"Ints":[8,9,133],"Name":"Root3_AssociateCollection_2_RequiredNestedAssociate","String":"foo116"}' (Size = 4000)

SELECT [r].[Id], [r].[Name], [r].[AssociateCollection], [r].[OptionalAssociate_Id], [r].[OptionalAssociate_Int], [r].[OptionalAssociate_Ints], [r].[OptionalAssociate_Name], [r].[OptionalAssociate_String], [r].[OptionalAssociate_NestedCollection], [r].[OptionalAssociate_OptionalNestedAssociate], [r].[OptionalAssociate_RequiredNestedAssociate], [r].[RequiredAssociate_Id], [r].[RequiredAssociate_Int], [r].[RequiredAssociate_Ints], [r].[RequiredAssociate_Name], [r].[RequiredAssociate_String], [r].[RequiredAssociate_NestedCollection], [r].[RequiredAssociate_OptionalNestedAssociate], [r].[RequiredAssociate_RequiredNestedAssociate]
FROM [RootEntity] AS [r]
WHERE EXISTS (
    SELECT 1
    FROM OPENJSON([r].[AssociateCollection], '$') WITH (
        [Id] int '$.Id',
        [Int] int '$.Int',
        [Ints] json '$.Ints' AS JSON,
        [Name] nvarchar(max) '$.Name',
        [String] nvarchar(max) '$.String',
        [NestedCollection] json '$.NestedCollection' AS JSON,
        [OptionalNestedAssociate] json '$.OptionalNestedAssociate' AS JSON,
        [RequiredNestedAssociate] json '$.RequiredNestedAssociate' AS JSON
    ) AS [a]
    WHERE [a].[Id] > @get_Item_Id AND [a].[Id] = @entity_equality_get_Item_Id AND [a].[Int] = @entity_equality_get_Item_Int AND CAST([a].[Ints] AS nvarchar(max)) = CAST(@entity_equality_get_Item_Ints AS nvarchar(max)) AND [a].[Name] = @entity_equality_get_Item_Name AND [a].[String] = @entity_equality_get_Item_String AND CAST([a].[NestedCollection] AS nvarchar(max)) = CAST(@entity_equality_get_Item_NestedCollection AS nvarchar(max)) AND CAST([a].[OptionalNestedAssociate] AS nvarchar(max)) = CAST(@entity_equality_get_Item_OptionalNestedAssociate AS nvarchar(max)) AND CAST([a].[RequiredNestedAssociate] AS nvarchar(max)) = CAST(@entity_equality_get_Item_RequiredNestedAssociate AS nvarchar(max)))
""");
        }
        else
        {
            AssertSql(
                """
@get_Item_Id='302'
@entity_equality_get_Item_Id='303' (Nullable = true)
@entity_equality_get_Item_Int='130' (Nullable = true)
@entity_equality_get_Item_Ints='[8,9,131]' (Size = 4000)
@entity_equality_get_Item_Name='Root3_AssociateCollection_2' (Size = 4000)
@entity_equality_get_Item_String='foo115' (Size = 4000)
@entity_equality_get_Item_NestedCollection='[{"Id":3014,"Int":136,"Ints":[8,9,137],"Name":"Root3_AssociateCollection_2_NestedCollection_1","String":"foo118"},{"Id":3015,"Int":138,"Ints":[8,9,139],"Name":"Root3_Root1_AssociateCollection_2_NestedCollection_2","String":"foo119"}]' (Size = 4000)
@entity_equality_get_Item_OptionalNestedAssociate='{"Id":3013,"Int":134,"Ints":[8,9,135],"Name":"Root3_AssociateCollection_2_OptionalNestedAssociate","String":"foo117"}' (Size = 4000)
@entity_equality_get_Item_RequiredNestedAssociate='{"Id":3012,"Int":132,"Ints":[8,9,133],"Name":"Root3_AssociateCollection_2_RequiredNestedAssociate","String":"foo116"}' (Size = 4000)

SELECT [r].[Id], [r].[Name], [r].[AssociateCollection], [r].[OptionalAssociate_Id], [r].[OptionalAssociate_Int], [r].[OptionalAssociate_Ints], [r].[OptionalAssociate_Name], [r].[OptionalAssociate_String], [r].[OptionalAssociate_NestedCollection], [r].[OptionalAssociate_OptionalNestedAssociate], [r].[OptionalAssociate_RequiredNestedAssociate], [r].[RequiredAssociate_Id], [r].[RequiredAssociate_Int], [r].[RequiredAssociate_Ints], [r].[RequiredAssociate_Name], [r].[RequiredAssociate_String], [r].[RequiredAssociate_NestedCollection], [r].[RequiredAssociate_OptionalNestedAssociate], [r].[RequiredAssociate_RequiredNestedAssociate]
FROM [RootEntity] AS [r]
WHERE EXISTS (
    SELECT 1
    FROM OPENJSON([r].[AssociateCollection], '$') WITH (
        [Id] int '$.Id',
        [Int] int '$.Int',
        [Ints] nvarchar(max) '$.Ints' AS JSON,
        [Name] nvarchar(max) '$.Name',
        [String] nvarchar(max) '$.String',
        [NestedCollection] nvarchar(max) '$.NestedCollection' AS JSON,
        [OptionalNestedAssociate] nvarchar(max) '$.OptionalNestedAssociate' AS JSON,
        [RequiredNestedAssociate] nvarchar(max) '$.RequiredNestedAssociate' AS JSON
    ) AS [a]
    WHERE [a].[Id] > @get_Item_Id AND [a].[Id] = @entity_equality_get_Item_Id AND [a].[Int] = @entity_equality_get_Item_Int AND [a].[Ints] = @entity_equality_get_Item_Ints AND [a].[Name] = @entity_equality_get_Item_Name AND [a].[String] = @entity_equality_get_Item_String AND [a].[NestedCollection] = @entity_equality_get_Item_NestedCollection AND [a].[OptionalNestedAssociate] = @entity_equality_get_Item_OptionalNestedAssociate AND [a].[RequiredNestedAssociate] = @entity_equality_get_Item_RequiredNestedAssociate)
""");
        }
    }

    public override async Task Nullable_value_type_with_null()
    {
        await base.Nullable_value_type_with_null();

        AssertSql(
            """
SELECT [v].[Id], [v].[Name], [v].[AssociateCollection], [v].[OptionalAssociate_Id], [v].[OptionalAssociate_Int], [v].[OptionalAssociate_Name], [v].[OptionalAssociate_String], [v].[OptionalAssociate_NestedCollection], [v].[OptionalAssociate_OptionalNested], [v].[OptionalAssociate_RequiredNested], [v].[RequiredAssociate_Id], [v].[RequiredAssociate_Int], [v].[RequiredAssociate_Name], [v].[RequiredAssociate_String], [v].[RequiredAssociate_NestedCollection], [v].[RequiredAssociate_OptionalNested], [v].[RequiredAssociate_RequiredNested]
FROM [ValueRootEntity] AS [v]
WHERE [v].[OptionalAssociate_Id] IS NULL
""");
    }

    [Fact]
    public virtual void Check_all_tests_overridden()
        => TestHelpers.AssertAllMethodsOverridden(GetType());
}
