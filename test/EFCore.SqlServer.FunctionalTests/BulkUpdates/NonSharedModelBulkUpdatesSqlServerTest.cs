// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.BulkUpdates;

public class NonSharedModelBulkUpdatesSqlServerTest(NonSharedFixture fixture) : NonSharedModelBulkUpdatesRelationalTestBase(fixture)
{
    protected override ITestStoreFactory NonSharedTestStoreFactory
        => SqlServerTestStoreFactory.Instance;

    public override async Task Update_JSON_enum_from_equally_mapped_member(bool async)
    {
        await base.Update_JSON_enum_from_equally_mapped_member(async);

        AssertSql(
            """
SET NOCOUNT OFF;
UPDATE [j]
SET [j].[Data] = JSON_MODIFY([j].[Data], '$.Day', [j].[Day])
FROM [JsonEnumItem] AS [j]
""",
            """
SELECT TOP(2) CAST(JSON_VALUE([j].[Data], '$.Day') AS int)
FROM [JsonEnumItem] AS [j]
""");
    }

    public override async Task Update_JSON_numeric_null_sentinel(bool async, bool executeUpdate, bool converted)
    {
        await base.Update_JSON_numeric_null_sentinel(async, executeUpdate, converted);

        Assert.Collection(
            TestSqlLoggerFactory.Parameters,
            p => Assert.Contains("'-1'", p),
            p => Assert.Contains("'12345678901234567890.12345678'", p));
    }

    public override async Task Update_JSON_strings_of_different_lengths(bool async, bool executeUpdate, bool converted)
    {
        await base.Update_JSON_strings_of_different_lengths(async, executeUpdate, converted);

        Assert.Collection(
            TestSqlLoggerFactory.Parameters,
            p => Assert.Contains("(Size = 4000)", p),
            p => Assert.Contains("(Size = 4000)", p),
            p => Assert.Contains("(Size = -1)", p));
    }

    public override async Task Update_JSON_quoted_number_rejects_row_dependent_assignments(bool async)
    {
        await base.Update_JSON_quoted_number_rejects_row_dependent_assignments(async);

        AssertSql(
            """
@p='43' (Size = 4000)

SET NOCOUNT OFF;
UPDATE [j]
SET [j].[Data] = JSON_MODIFY([j].[Data], '$.Number', @p)
FROM [JsonTextItem] AS [j]
""",
            //
            """
SELECT TOP(2) CAST(JSON_VALUE([j].[Data], '$.Number') AS int)
FROM [JsonTextItem] AS [j]
""");
    }

    public override async Task Update_JSON_scalar_with_custom_reader_writer(bool async, bool typeMappingDefault)
    {
        await base.Update_JSON_scalar_with_custom_reader_writer(async, typeMappingDefault);
        AssertSql(
            """
@p='44'
@p0='44' (Size = 4000)

SET NOCOUNT OFF;
UPDATE [j]
SET [j].[NativeNumber] = @p,
    [j].[Data] = JSON_MODIFY([j].[Data], '$.Number', @p0)
FROM [JsonWriterItems] AS [j]
""",
            //
            """
SELECT TOP(2) [j].[Id], [j].[NativeNumber], [j].[Data]
FROM [JsonWriterItems] AS [j]
""");
    }

    public override async Task Update_JSON_columns_with_same_parameter_and_different_conversions(bool async)
    {
        await base.Update_JSON_columns_with_same_parameter_and_different_conversions(async);
        AssertSql(
            """
@p='{"Number":42}' (Size = 4000)
@p0='{"Number":"42"}' (Size = 4000)

SET NOCOUNT OFF;
UPDATE [j]
SET [j].[First] = @p,
    [j].[Second] = @p0
FROM [JsonPairItem] AS [j]
""",
            //
            """
SELECT TOP(2) [j].[Id], [j].[First], [j].[Second]
FROM [JsonPairItem] AS [j]
""");
    }

    public override async Task Update_JSON_with_parameter_name_collision(bool async, bool wholeDocument)
    {
        await base.Update_JSON_with_parameter_name_collision(async, wholeDocument);
        AssertSql(
            wholeDocument
                ? """
@p='{"Number":42}' (Size = 4000)
@json_number='1'
@json_p='1'

SET NOCOUNT OFF;
UPDATE [j]
SET [j].[First] = @p
FROM [JsonPairItem] AS [j]
WHERE [j].[Id] = @json_number AND [j].[Id] = @json_p
"""
                : """
@number='42' (Nullable = true)
@json_number='1'
@json_p='1'

SET NOCOUNT OFF;
UPDATE [j]
SET [j].[First] = JSON_MODIFY([j].[First], '$.Number', @number)
FROM [JsonPairItem] AS [j]
WHERE [j].[Id] = @json_number AND [j].[Id] = @json_p
""",
            //
            """
SELECT [j].[Id], [j].[First], [j].[Second]
FROM [JsonPairItem] AS [j]
ORDER BY [j].[Id]
""");
    }

    public override async Task Update_complex_type_with_flattened_parameter_name_collision(bool async)
    {
        await base.Update_complex_type_with_flattened_parameter_name_collision(async);

        AssertSql(
            """
@complex_type_p_Address_City='Kingstown' (Size = 4000)
@complex_type_p_Address_City1='Calliaqua' (Size = 4000)

SET NOCOUNT OFF;
UPDATE [f]
SET [f].[LegacyCity] = @complex_type_p_Address_City,
    [f].[Billing_Address_City] = @complex_type_p_Address_City1
FROM [FlattenedNameCustomer] AS [f]
""",
            //
            """
SELECT TOP(2) [f].[Id], [f].[LegacyCity], [f].[Billing_Address_City]
FROM [FlattenedNameCustomer] AS [f]
""");
    }

    [Fact]
    public virtual void Check_all_tests_overridden()
        => TestHelpers.AssertAllMethodsOverridden(GetType());

    public override async Task Delete_aggregate_root_when_eager_loaded_owned_collection(bool async)
    {
        await base.Delete_aggregate_root_when_eager_loaded_owned_collection(async);

        AssertSql(
            """
SET NOCOUNT OFF;
DELETE FROM [o]
FROM [Owner] AS [o]
""");
    }

    public override async Task Delete_with_owned_collection_and_non_natively_translatable_query(bool async)
    {
        await base.Delete_with_owned_collection_and_non_natively_translatable_query(async);

        AssertSql(
            """
@p='1'

SET NOCOUNT OFF;
DELETE FROM [o]
FROM [Owner] AS [o]
WHERE [o].[Id] IN (
    SELECT [o0].[Id]
    FROM [Owner] AS [o0]
    ORDER BY [o0].[Title]
    OFFSET @p ROWS
)
""");
    }

    public override async Task Delete_aggregate_root_when_table_sharing_with_owned(bool async)
    {
        await base.Delete_aggregate_root_when_table_sharing_with_owned(async);

        AssertSql(
            """
SET NOCOUNT OFF;
DELETE FROM [o]
FROM [Owner] AS [o]
""");
    }

    public override async Task Delete_aggregate_root_when_table_sharing_with_non_owned_throws(bool async)
    {
        await base.Delete_aggregate_root_when_table_sharing_with_non_owned_throws(async);

        AssertSql();
    }

    public override async Task Replace_ColumnExpression_in_column_setter(bool async)
    {
        await base.Replace_ColumnExpression_in_column_setter(async);

        AssertSql(
            """
@p='SomeValue' (Size = 4000)

SET NOCOUNT OFF;
UPDATE [o0]
SET [o0].[Value] = @p
FROM [Owner] AS [o]
INNER JOIN [OwnedCollection] AS [o0] ON [o].[Id] = [o0].[OwnerId]
""");
    }

    public override async Task Update_non_owned_property_on_entity_with_owned(bool async)
    {
        await base.Update_non_owned_property_on_entity_with_owned(async);

        AssertSql(
            """
@p='SomeValue' (Size = 4000)

SET NOCOUNT OFF;
UPDATE [o]
SET [o].[Title] = @p
FROM [Owner] AS [o]
""");
    }

    public override async Task Update_non_owned_property_on_entity_with_owned2(bool async)
    {
        await base.Update_non_owned_property_on_entity_with_owned2(async);

        AssertSql(
            """
SET NOCOUNT OFF;
UPDATE [o]
SET [o].[Title] = ISNULL([o].[Title], N'') + N'_Suffix'
FROM [Owner] AS [o]
""");
    }

    public override async Task Update_non_owned_property_on_entity_with_owned_in_join(bool async)
    {
        await base.Update_non_owned_property_on_entity_with_owned_in_join(async);

        AssertSql(
            """
@p='NewValue' (Size = 4000)

SET NOCOUNT OFF;
UPDATE [o]
SET [o].[Title] = @p
FROM [Owner] AS [o]
INNER JOIN [Owner] AS [o0] ON [o].[Id] = [o0].[Id]
""");
    }

    public override async Task Update_owned_and_non_owned_properties_with_table_sharing(bool async)
    {
        await base.Update_owned_and_non_owned_properties_with_table_sharing(async);

        AssertSql(
            """
SET NOCOUNT OFF;
UPDATE [o]
SET [o].[Title] = COALESCE(CONVERT(varchar(11), [o].[OwnedReference_Number]), ''),
    [o].[OwnedReference_Number] = CAST(LEN([o].[Title]) AS int)
FROM [Owner] AS [o]
""");
    }

    public override async Task Update_main_table_in_entity_with_entity_splitting(bool async)
    {
        await base.Update_main_table_in_entity_with_entity_splitting(async);

        AssertSql(
            """
SET NOCOUNT OFF;
UPDATE [b]
SET [b].[CreationTimestamp] = '2020-01-01T00:00:00.0000000'
FROM [Blogs] AS [b]
""");
    }

    public override async Task Update_non_main_table_in_entity_with_entity_splitting(bool async)
    {
        await base.Update_non_main_table_in_entity_with_entity_splitting(async);

        AssertSql(
            """
SET NOCOUNT OFF;
UPDATE [b0]
SET [b0].[Title] = CONVERT(varchar(11), [b0].[Rating]),
    [b0].[Rating] = CAST(LEN([b0].[Title]) AS int)
FROM [Blogs] AS [b]
INNER JOIN [BlogsPart1] AS [b0] ON [b].[Id] = [b0].[Id]
""");
    }

    public override async Task Delete_entity_with_auto_include(bool async)
    {
        await base.Delete_entity_with_auto_include(async);

        AssertSql(
            """
SET NOCOUNT OFF;
DELETE FROM [c]
FROM [Context30572_Principal] AS [c]
""");
    }

    public override async Task Delete_entity_with_many_to_many_auto_include(bool async)
    {
        await base.Delete_entity_with_many_to_many_auto_include(async);

        AssertSql(
            """
SET NOCOUNT OFF;
DELETE FROM [c]
FROM [Context35523_Left] AS [c]
""");
    }

    public override async Task Delete_entity_with_many_to_many_explicit_include(bool async)
    {
        await base.Delete_entity_with_many_to_many_explicit_include(async);

        AssertSql(
            """
SET NOCOUNT OFF;
DELETE FROM [c]
FROM [Context35523_Right] AS [c]
""");
    }

    public override async Task Update_entity_with_many_to_many_auto_include(bool async)
    {
        await base.Update_entity_with_many_to_many_auto_include(async);

        AssertSql(
            """
@p='SomeValue' (Size = 4000)

SET NOCOUNT OFF;
UPDATE [c]
SET [c].[Title] = @p
FROM [Context35523_Left] AS [c]
""");
    }

    public override async Task Update_entity_with_many_to_many_explicit_include(bool async)
    {
        await base.Update_entity_with_many_to_many_explicit_include(async);

        AssertSql(
            """
@p='SomeValue' (Size = 4000)

SET NOCOUNT OFF;
UPDATE [c]
SET [c].[Title] = @p
FROM [Context35523_Right] AS [c]
""");
    }

    public override async Task Delete_predicate_based_on_optional_navigation(bool async)
    {
        await base.Delete_predicate_based_on_optional_navigation(async);

        AssertSql(
            """
SET NOCOUNT OFF;
DELETE FROM [p]
FROM [Posts] AS [p]
LEFT JOIN [Blogs] AS [b] ON [p].[BlogId] = [b].[Id]
WHERE [b].[Title] LIKE N'Arthur%'
""");
    }

    public override async Task Update_with_alias_uniquification_in_setter_subquery(bool async)
    {
        await base.Update_with_alias_uniquification_in_setter_subquery(async);

        AssertSql(
            """
SET NOCOUNT OFF;
UPDATE [o]
SET [o].[Total] = (
    SELECT ISNULL(SUM([o0].[Amount]), 0)
    FROM [OrderProduct] AS [o0]
    WHERE [o].[Id] = [o0].[OrderId])
FROM [Orders] AS [o]
WHERE [o].[Id] = 1
""");
    }

    public override async Task Delete_with_view_mapping(bool async)
    {
        await base.Delete_with_view_mapping(async);

        AssertSql(
            """
SET NOCOUNT OFF;
DELETE FROM [b]
FROM [Blogs] AS [b]
""");
    }

    public override async Task Update_with_view_mapping(bool async)
    {
        await base.Update_with_view_mapping(async);

        AssertSql(
            """
@p='Updated' (Size = 4000)

SET NOCOUNT OFF;
UPDATE [b]
SET [b].[Data] = @p
FROM [Blogs] AS [b]
""");
    }

    public override async Task Update_complex_type_with_view_mapping(bool async)
    {
        await base.Update_complex_type_with_view_mapping(async);

        AssertSql(
            """
@complex_type_p_Prop1='3' (Nullable = true)
@complex_type_p_Prop2='4' (Nullable = true)

SET NOCOUNT OFF;
UPDATE [b]
SET [b].[ComplexThing_Prop1] = @complex_type_p_Prop1,
    [b].[ComplexThing_Prop2] = @complex_type_p_Prop2
FROM [Blogs] AS [b]
""");
    }

    public override async Task Update_complex_type_property_with_view_mapping(bool async)
    {
        await base.Update_complex_type_property_with_view_mapping(async);

        AssertSql(
            """
@p='6'

SET NOCOUNT OFF;
UPDATE [b]
SET [b].[ComplexThing_Prop1] = @p
FROM [Blogs] AS [b]
""");
    }

    public override async Task Update_complex_type_preserves_distinct_paths_with_underscores(bool async)
    {
        await base.Update_complex_type_preserves_distinct_paths_with_underscores(async);

        AssertSql(
            """
@complex_type_p_Address_Region_State='VIC' (Size = 4000)
@complex_type_p_Address_City='Perth' (Size = 4000)
@complex_type_p_Address_Region_State1='WA' (Size = 4000)

SET NOCOUNT OFF;
UPDATE [r]
SET [r].[ReportedState] = @complex_type_p_Address_Region_State,
    [r].[Billing_Address_City] = @complex_type_p_Address_City,
    [r].[ActualState] = @complex_type_p_Address_Region_State1
FROM [RegionCustomer] AS [r]
""",
            //
            """
SELECT TOP(2) [r].[Id], [r].[ReportedState], [r].[Billing_Address_City], [r].[ActualState]
FROM [RegionCustomer] AS [r]
""");
    }

    public override async Task Update_complex_type_with_nested_complex_types_to_parameter(bool async)
    {
        await base.Update_complex_type_with_nested_complex_types_to_parameter(async);

        AssertSql(
            """
@complex_type_p_Recipient='Updated' (Size = 4000)
@complex_type_p_Address_City='Perth' (Size = 4000)
@complex_type_p_Address_Region_State='WA' (Size = 4000)

SET NOCOUNT OFF;
UPDATE [n]
SET [n].[Billing_Recipient] = @complex_type_p_Recipient,
    [n].[Billing_Address_City] = @complex_type_p_Address_City,
    [n].[Billing_Address_Region_State] = @complex_type_p_Address_Region_State
FROM [NestedComplexCustomer] AS [n]
WHERE [n].[Id] = 2
""",
            //
            """
SELECT [n].[Id], [n].[Billing_Recipient], [n].[Billing_Address_City], [n].[Billing_Address_Region_State]
FROM [NestedComplexCustomer] AS [n]
ORDER BY [n].[Id]
""");
    }

    public override async Task ExecuteUpdate_complex_property_of_owned_reference()
    {
        await base.ExecuteUpdate_complex_property_of_owned_reference();

        AssertSql(
            """
@p='Melbourne' (Size = 4000)

SET NOCOUNT OFF;
UPDATE [o]
SET [o].[Owned_Address_City] = @p
FROM [Owners] AS [o]
WHERE [o].[Id] = 1
""",
            //
            """
SELECT TOP(2) [o].[Id], [o].[Name], [o].[Owned_Name], [o].[Owned_Address_City], [o].[Owned_Address_Street], [o].[Owned_Address_Country_Code], [o].[Owned_Address_Country_Name]
FROM [Owners] AS [o]
WHERE [o].[Id] = 1
""");
    }

    public override async Task ExecuteUpdate_complex_property_of_json_owned_reference()
    {
        await base.ExecuteUpdate_complex_property_of_json_owned_reference();

        AssertSql();
    }

    private void AssertSql(params string[] expected)
        => TestSqlLoggerFactory.AssertBaseline(expected);

    private void AssertExecuteUpdateSql(params string[] expected)
        => TestSqlLoggerFactory.AssertBaseline(expected, forUpdate: true);
}
