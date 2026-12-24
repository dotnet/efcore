// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Query;

#nullable disable

public class NullConvertedValuesQuerySqlServerTest
    : NullConvertedValuesQueryRelationalTestBase<NullConvertedValuesQuerySqlServerTest.NullConvertedValuesQuerySqlServerFixture>
{
    public NullConvertedValuesQuerySqlServerTest(NullConvertedValuesQuerySqlServerFixture fixture, ITestOutputHelper testOutputHelper)
        : base(fixture)
    {
        Fixture.TestSqlLoggerFactory.Clear();
        Fixture.TestSqlLoggerFactory.SetTestOutputHelper(testOutputHelper);
    }

    public override async Task Value_stored_as_null_equal_constant()
    {
        await base.Value_stored_as_null_equal_constant();

        AssertSql(
            """
SELECT [c].[Id]
FROM [Cat] AS [c]
WHERE [c].[Breed] IS NULL
""");
    }

    public override async Task Value_stored_as_null_not_equal_constant()
    {
        await base.Value_stored_as_null_not_equal_constant();

        AssertSql(
            """
SELECT [c].[Id]
FROM [Cat] AS [c]
WHERE [c].[Breed] IS NOT NULL
""");
    }

    public override async Task Value_stored_as_null_not_equal_other_constant()
    {
        await base.Value_stored_as_null_not_equal_other_constant();

        AssertSql(
            """
SELECT [c].[Id]
FROM [Cat] AS [c]
WHERE [c].[Breed] <> N'Burmese' OR [c].[Breed] IS NULL
""");
    }

    public override async Task Negated_value_stored_as_null_equal_other_constant()
    {
        await base.Negated_value_stored_as_null_equal_other_constant();

        AssertSql(
            """
SELECT [c].[Id]
FROM [Cat] AS [c]
WHERE [c].[Breed] <> N'Burmese' OR [c].[Breed] IS NULL
""");
    }

    public override async Task Value_stored_as_null_equal_column()
    {
        await base.Value_stored_as_null_equal_column();

        AssertSql(
            """
SELECT [c].[Id]
FROM [Cat] AS [c]
WHERE [c].[Breed] = [c].[OtherBreed] OR ([c].[Breed] IS NULL AND [c].[OtherBreed] IS NULL)
""");
    }

    public override async Task Value_stored_as_null_not_equal_column()
    {
        await base.Value_stored_as_null_not_equal_column();

        AssertSql(
            """
SELECT [c].[Id]
FROM [Cat] AS [c]
WHERE ([c].[Breed] <> [c].[OtherBreed] OR [c].[Breed] IS NULL OR [c].[OtherBreed] IS NULL) AND ([c].[Breed] IS NOT NULL OR [c].[OtherBreed] IS NOT NULL)
""");
    }

    public override async Task Null_stored_as_value_equal_null()
    {
        await base.Null_stored_as_value_equal_null();

        AssertSql(
            """
SELECT [c].[Id]
FROM [Cat] AS [c]
WHERE [c].[OwnerId] = 0
""");
    }

    public override async Task Null_stored_as_value_not_equal_null()
    {
        await base.Null_stored_as_value_not_equal_null();

        AssertSql(
            """
SELECT [c].[Id]
FROM [Cat] AS [c]
WHERE [c].[OwnerId] <> 0
""");
    }

    public override async Task Null_stored_as_value_HasValue()
    {
        await base.Null_stored_as_value_HasValue();

        AssertSql(
            """
SELECT [c].[Id]
FROM [Cat] AS [c]
WHERE [c].[OwnerId] <> 0
""");
    }

    public override async Task Null_stored_as_value_not_HasValue()
    {
        await base.Null_stored_as_value_not_HasValue();

        AssertSql(
            """
SELECT [c].[Id]
FROM [Cat] AS [c]
WHERE [c].[OwnerId] = 0
""");
    }

    public override async Task Null_stored_as_value_equal_column()
    {
        await base.Null_stored_as_value_equal_column();

        AssertSql(
            """
SELECT [c].[Id]
FROM [Cat] AS [c]
WHERE [c].[OwnerId] = [c].[OtherOwnerId]
""");
    }

    public override async Task Null_stored_as_value_not_equal_column()
    {
        await base.Null_stored_as_value_not_equal_column();

        AssertSql(
            """
SELECT [c].[Id]
FROM [Cat] AS [c]
WHERE [c].[OwnerId] <> [c].[OtherOwnerId]
""");
    }

    public override async Task Null_text_stored_as_text_equal_null()
    {
        await base.Null_text_stored_as_text_equal_null();

        AssertSql(
            """
SELECT [c].[Id]
FROM [Cat] AS [c]
WHERE [c].[Name] = N'<none>' OR [c].[Name] IS NULL
""");
    }

    public override async Task Null_text_stored_as_text_not_equal_null()
    {
        await base.Null_text_stored_as_text_not_equal_null();

        AssertSql(
            """
SELECT [c].[Id]
FROM [Cat] AS [c]
WHERE [c].[Name] <> N'<none>' AND [c].[Name] IS NOT NULL
""");
    }

    public override async Task Null_text_stored_as_text_not_equal_constant()
    {
        await base.Null_text_stored_as_text_not_equal_constant();

        AssertSql(
            """
SELECT [c].[Id]
FROM [Cat] AS [c]
WHERE [c].[Name] <> N'Tom' OR [c].[Name] IS NULL
""");
    }

    public override async Task Value_stored_as_null_in_parameter_collection()
    {
        await base.Value_stored_as_null_in_parameter_collection();

        AssertSql(
            """
@breeds1='Burmese' (Nullable = false) (Size = 4000)

SELECT [c].[Id]
FROM [Cat] AS [c]
WHERE [c].[Breed] IS NULL OR [c].[Breed] = @breeds1
""");
    }

    public override async Task Value_stored_as_null_not_in_parameter_collection()
    {
        await base.Value_stored_as_null_not_in_parameter_collection();

        AssertSql(
            """
@breeds1='Burmese' (Nullable = false) (Size = 4000)

SELECT [c].[Id]
FROM [Cat] AS [c]
WHERE [c].[Breed] IS NOT NULL AND [c].[Breed] <> @breeds1
""");
    }

    public override async Task Value_stored_as_null_in_inline_collection()
    {
        await base.Value_stored_as_null_in_inline_collection();

        AssertSql(
            """
SELECT [c].[Id]
FROM [Cat] AS [c]
WHERE [c].[Breed] IS NULL OR [c].[Breed] = N'Burmese'
""");
    }

    public override async Task Value_stored_as_null_not_in_collection_without_it()
    {
        await base.Value_stored_as_null_not_in_collection_without_it();

        AssertSql(
            """
SELECT [c].[Id]
FROM [Cat] AS [c]
WHERE [c].[Breed] NOT IN (N'Tonkinese', N'Burmese') OR [c].[Breed] IS NULL
""");
    }

    public override async Task Value_stored_as_null_in_single_value_collection()
    {
        await base.Value_stored_as_null_in_single_value_collection();

        AssertSql(
            """
SELECT [c].[Id]
FROM [Cat] AS [c]
WHERE [c].[Breed] IS NULL
""");
    }

    public override async Task Value_stored_as_null_in_constant_collection()
    {
        await base.Value_stored_as_null_in_constant_collection();

        AssertSql(
            """
SELECT [c].[Id]
FROM [Cat] AS [c]
WHERE [c].[Breed] IS NULL OR [c].[Breed] = N'Burmese'
""");
    }

    public override async Task Value_stored_as_null_in_single_parameter_collection()
    {
        await base.Value_stored_as_null_in_single_parameter_collection();

        AssertSql(
            """
@breeds_without_nulls='["Burmese"]' (Size = 4000)

SELECT [c].[Id]
FROM [Cat] AS [c]
WHERE [c].[Breed] IN (
    SELECT [b].[value]
    FROM OPENJSON(@breeds_without_nulls) AS [b]
) OR [c].[Breed] IS NULL
""");
    }

    public override async Task Value_stored_as_null_not_in_single_parameter_collection()
    {
        await base.Value_stored_as_null_not_in_single_parameter_collection();

        AssertSql(
            """
@breeds_without_nulls='["Burmese"]' (Size = 4000)

SELECT [c].[Id]
FROM [Cat] AS [c]
WHERE [c].[Breed] NOT IN (
    SELECT [b].[value]
    FROM OPENJSON(@breeds_without_nulls) AS [b]
) AND [c].[Breed] IS NOT NULL
""");
    }

    public override async Task Null_stored_as_value_in_parameter_collection()
    {
        await base.Null_stored_as_value_in_parameter_collection();

        AssertSql(
            """
@ownerIds1='0' (Nullable = true)
@ownerIds2='5'

SELECT [c].[Id]
FROM [Cat] AS [c]
WHERE [c].[OwnerId] IN (@ownerIds1, @ownerIds2)
""");
    }

    public override async Task Null_stored_as_value_not_in_parameter_collection()
    {
        await base.Null_stored_as_value_not_in_parameter_collection();

        AssertSql(
            """
@ownerIds1='0' (Nullable = true)
@ownerIds2='5'

SELECT [c].[Id]
FROM [Cat] AS [c]
WHERE [c].[OwnerId] NOT IN (@ownerIds1, @ownerIds2)
""");
    }

    public override async Task Null_stored_as_value_in_single_parameter_collection()
    {
        await base.Null_stored_as_value_in_single_parameter_collection();

        AssertSql(
            """
@ownerIds_without_nulls='[5]' (Size = 4000)

SELECT [c].[Id]
FROM [Cat] AS [c]
WHERE [c].[OwnerId] IN (
    SELECT [o].[value]
    FROM OPENJSON(@ownerIds_without_nulls) AS [o]
) OR [c].[OwnerId] = 0
""");
    }

    public override async Task Value_stored_as_null_in_subquery()
    {
        await base.Value_stored_as_null_in_subquery();

        AssertSql(
            """
SELECT [c].[Id]
FROM [Cat] AS [c]
WHERE EXISTS (
    SELECT 1
    FROM [Cat] AS [c0]
    WHERE [c0].[Id] = 1 AND ([c0].[Breed] = [c].[Breed] OR ([c0].[Breed] IS NULL AND [c].[Breed] IS NULL)))
""");
    }

    public override async Task Value_stored_as_null_not_in_subquery()
    {
        await base.Value_stored_as_null_not_in_subquery();

        AssertSql(
            """
SELECT [c].[Id]
FROM [Cat] AS [c]
WHERE NOT EXISTS (
    SELECT 1
    FROM [Cat] AS [c0]
    WHERE [c0].[Id] = 2 AND ([c0].[Breed] = [c].[Breed] OR ([c0].[Breed] IS NULL AND [c].[Breed] IS NULL)))
""");
    }

    public override async Task Value_stored_as_null_equal_parameter()
    {
        await base.Value_stored_as_null_equal_parameter();

        AssertSql(
            """
@breed='Burmese' (Nullable = false) (Size = 4000)

SELECT [c].[Id]
FROM [Cat] AS [c]
WHERE [c].[Breed] = @breed
""",
            //
            """
SELECT [c].[Id]
FROM [Cat] AS [c]
WHERE [c].[Breed] IS NULL
""",
            //
            """
@breed='Burmese' (Nullable = false) (Size = 4000)

SELECT [c].[Id]
FROM [Cat] AS [c]
WHERE [c].[Breed] = @breed
""");
    }

    public override async Task Value_stored_as_null_not_equal_parameter()
    {
        await base.Value_stored_as_null_not_equal_parameter();

        AssertSql(
            """
@breed='Burmese' (Nullable = false) (Size = 4000)

SELECT [c].[Id]
FROM [Cat] AS [c]
WHERE [c].[Breed] <> @breed OR [c].[Breed] IS NULL
""",
            //
            """
SELECT [c].[Id]
FROM [Cat] AS [c]
WHERE [c].[Breed] IS NOT NULL
""",
            //
            """
@breed='Burmese' (Nullable = false) (Size = 4000)

SELECT [c].[Id]
FROM [Cat] AS [c]
WHERE [c].[Breed] <> @breed OR [c].[Breed] IS NULL
""");
    }

    public override async Task Null_stored_as_value_equal_parameter()
    {
        await base.Null_stored_as_value_equal_parameter();

        AssertSql(
            """
@ownerId='5' (Nullable = true)

SELECT [c].[Id]
FROM [Cat] AS [c]
WHERE [c].[OwnerId] = @ownerId
""",
            //
            """
@ownerId='0' (Nullable = true)

SELECT [c].[Id]
FROM [Cat] AS [c]
WHERE [c].[OwnerId] = @ownerId
""",
            //
            """
@ownerId='5' (Nullable = true)

SELECT [c].[Id]
FROM [Cat] AS [c]
WHERE [c].[OwnerId] = @ownerId
""");
    }

    public override async Task Null_stored_as_value_not_equal_parameter()
    {
        await base.Null_stored_as_value_not_equal_parameter();

        AssertSql(
            """
@ownerId='5' (Nullable = true)

SELECT [c].[Id]
FROM [Cat] AS [c]
WHERE [c].[OwnerId] <> @ownerId
""",
            //
            """
@ownerId='0' (Nullable = true)

SELECT [c].[Id]
FROM [Cat] AS [c]
WHERE [c].[OwnerId] <> @ownerId
""",
            //
            """
@ownerId='5' (Nullable = true)

SELECT [c].[Id]
FROM [Cat] AS [c]
WHERE [c].[OwnerId] <> @ownerId
""");
    }

    public override async Task Value_stored_as_null_with_forced_constant()
    {
        await base.Value_stored_as_null_with_forced_constant();

        AssertSql(
            """
SELECT [c].[Id]
FROM [Cat] AS [c]
WHERE [c].[Breed] IS NULL
""");
    }

    public override async Task Join_on_value_stored_as_null()
    {
        await base.Join_on_value_stored_as_null();

        AssertSql(
            """
SELECT [c].[Id] AS [Outer], [c0].[Id] AS [Inner]
FROM [Cat] AS [c]
INNER JOIN [Cat] AS [c0] ON [c].[Breed] = [c0].[Breed] OR ([c].[Breed] IS NULL AND [c0].[Breed] IS NULL)
""");
    }

    public override async Task Join_on_null_stored_as_value()
    {
        await base.Join_on_null_stored_as_value();

        AssertSql(
            """
SELECT [c].[Id] AS [Outer], [c0].[Id] AS [Inner]
FROM [Cat] AS [c]
INNER JOIN [Cat] AS [c0] ON [c].[OwnerId] = [c0].[OtherOwnerId] AND [c].[OwnerId] <> 0
""");
    }

    public override async Task Join_on_null_text_stored_as_text()
    {
        await base.Join_on_null_text_stored_as_text();

        AssertSql(
            """
SELECT [c].[Id] AS [Outer], [c0].[Id] AS [Inner]
FROM [Cat] AS [c]
INNER JOIN [Cat] AS [c0] ON [c].[Name] = [c0].[Name] AND [c].[Name] <> N'<none>'
""");
    }

    public override async Task Value_stored_as_null_equal_element_of_parameter_collection()
    {
        await base.Value_stored_as_null_equal_element_of_parameter_collection();

        AssertSql(
            """
@breeds1=NULL (Nullable = false) (Size = 4000)
@breeds2='Burmese' (Nullable = false) (Size = 4000)

SELECT [c].[Id]
FROM [Cat] AS [c]
WHERE (
    SELECT COUNT(*)
    FROM (VALUES (@breeds1), (@breeds2)) AS [b]([Value])
    WHERE [b].[Value] = [c].[Breed] OR ([b].[Value] IS NULL AND [c].[Breed] IS NULL)) = 1
""");
    }

    public override async Task Null_stored_as_value_of_optional_entity_equal_null()
    {
        await base.Null_stored_as_value_of_optional_entity_equal_null();

        AssertSql(
            """
SELECT [c].[Id]
FROM [Cat] AS [c]
LEFT JOIN [Cat] AS [c0] ON [c].[Id] + 1 = [c0].[Id]
WHERE [c0].[OwnerId] = 0 OR [c0].[OwnerId] IS NULL
""");
    }

    public override async Task Null_stored_as_value_of_optional_entity_not_equal_null()
    {
        await base.Null_stored_as_value_of_optional_entity_not_equal_null();

        AssertSql(
            """
SELECT [c].[Id]
FROM [Cat] AS [c]
LEFT JOIN [Cat] AS [c0] ON [c].[Id] + 1 = [c0].[Id]
WHERE [c0].[OwnerId] <> 0 AND [c0].[OwnerId] IS NOT NULL
""");
    }

    public override async Task Null_stored_as_value_of_optional_entity_in_collection()
    {
        await base.Null_stored_as_value_of_optional_entity_in_collection();

        AssertSql(
            """
@ownerIds1='0' (Nullable = true)
@ownerIds2='5'

SELECT [c].[Id]
FROM [Cat] AS [c]
LEFT JOIN [Cat] AS [c0] ON [c].[Id] + 1 = [c0].[Id]
WHERE [c0].[OwnerId] IN (@ownerIds1, @ownerIds2) OR [c0].[OwnerId] IS NULL
""");
    }

    public override async Task Select_null_stored_as_value_of_optional_entity()
    {
        await base.Select_null_stored_as_value_of_optional_entity();

        AssertSql(
            """
SELECT [c].[Id], [c0].[VetId]
FROM [Cat] AS [c]
LEFT JOIN [Cat] AS [c0] ON [c].[Id] + 1 = [c0].[Id]
ORDER BY [c].[Id]
""");
    }

    public override async Task Select_value_stored_as_null()
    {
        await base.Select_value_stored_as_null();

        AssertSql(
            """
SELECT [c].[Breed]
FROM [Cat] AS [c]
ORDER BY [c].[Id]
""");
    }

    public override async Task Select_null_stored_as_value()
    {
        await base.Select_null_stored_as_value();

        AssertSql(
            """
SELECT [c].[OwnerId]
FROM [Cat] AS [c]
ORDER BY [c].[Id]
""");
    }

    public override async Task Select_comparison_with_null_stored_as_value()
    {
        await base.Select_comparison_with_null_stored_as_value();

        AssertSql(
            """
SELECT ~CAST([c].[OwnerId] ^ 0 AS bit)
FROM [Cat] AS [c]
ORDER BY [c].[Id]
""");
    }

    public override async Task Select_comparison_with_value_stored_as_null()
    {
        await base.Select_comparison_with_value_stored_as_null();

        AssertSql(
            """
SELECT CASE
    WHEN [c].[Breed] IS NULL THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END
FROM [Cat] AS [c]
ORDER BY [c].[Id]
""");
    }

    public override async Task Select_entity()
    {
        await base.Select_entity();

        AssertSql(
            """
SELECT [c].[Id], [c].[Breed], [c].[Name], [c].[OtherBreed], [c].[OtherOwnerId], [c].[OwnerId], [c].[VetId], [c].[Details]
FROM [Cat] AS [c]
""");
    }

    public override async Task GroupBy_value_stored_as_null()
    {
        await base.GroupBy_value_stored_as_null();

        AssertSql(
            """
SELECT [c].[Breed] AS [Key], COUNT(*) AS [Count]
FROM [Cat] AS [c]
GROUP BY [c].[Breed]
""");
    }

    public override async Task Json_value_stored_as_null_equal_constant()
    {
        await base.Json_value_stored_as_null_equal_constant();

        AssertSql(
            """
SELECT [c].[Id]
FROM [Cat] AS [c]
WHERE JSON_VALUE([c].[Details], '$.Breed') IS NULL
""");
    }

    public override async Task Json_value_stored_as_null_not_equal_constant()
    {
        await base.Json_value_stored_as_null_not_equal_constant();

        AssertSql(
            """
SELECT [c].[Id]
FROM [Cat] AS [c]
WHERE JSON_VALUE([c].[Details], '$.Breed') <> N'Burmese' OR JSON_VALUE([c].[Details], '$.Breed') IS NULL
""");
    }

    public override async Task Json_null_stored_as_value_equal_null()
    {
        await base.Json_null_stored_as_value_equal_null();

        AssertSql(
            """
SELECT [c].[Id]
FROM [Cat] AS [c]
WHERE CAST(JSON_VALUE([c].[Details], '$.OwnerId') AS int) = 0 OR CAST(JSON_VALUE([c].[Details], '$.OwnerId') AS int) IS NULL
""");
    }

    public override async Task Select_json_value_stored_as_null()
    {
        await base.Select_json_value_stored_as_null();

        AssertSql(
            """
SELECT JSON_VALUE([c].[Details], '$.Breed')
FROM [Cat] AS [c]
ORDER BY [c].[Id]
""");
    }

    [Fact]
    public virtual void Check_all_tests_overridden()
        => TestHelpers.AssertAllMethodsOverridden(GetType());

    private void AssertSql(params string[] expected)
        => Fixture.TestSqlLoggerFactory.AssertBaseline(expected);

    public class NullConvertedValuesQuerySqlServerFixture : NullConvertedValuesQueryFixtureBase, ITestSqlLoggerFactory
    {
        public TestSqlLoggerFactory TestSqlLoggerFactory
            => (TestSqlLoggerFactory)ListLoggerFactory;

        protected override ITestStoreFactory TestStoreFactory
            => SqlServerTestStoreFactory.Instance;
    }
}
