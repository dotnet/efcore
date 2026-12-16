// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.BulkUpdates;

public class NonSharedModelBulkUpdatesSqliteTest(NonSharedFixture fixture) : NonSharedModelBulkUpdatesRelationalTestBase(fixture)
{
    protected override ITestStoreFactory NonSharedTestStoreFactory
        => SqliteTestStoreFactory.Instance;

    public override async Task Update_JSON_enum_from_equally_mapped_member(bool async)
    {
        await base.Update_JSON_enum_from_equally_mapped_member(async);

        AssertSql(
            """
UPDATE "JsonEnumItem" AS "j"
SET "Data" = json_set("j"."Data", '$.Day', "j"."Day")
""",
            """
SELECT "j"."Data" ->> 'Day'
FROM "JsonEnumItem" AS "j"
LIMIT 2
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

        var updateSql = executeUpdate
            ? """
UPDATE "JsonTextItem" AS "j"
SET "Data" = json_set("j"."Data", '$.Text', json(@p))
"""
            : """
UPDATE "JsonTextItem" SET "Data" = json_set("Data", '$.Text', json(@p0))
WHERE "Id" = @p1
RETURNING 1;
""";
        Assert.Equal(
            Enumerable.Repeat(updateSql, 3),
            TestSqlLoggerFactory.SqlStatements
                .Where(s => s.Contains("UPDATE ", StringComparison.Ordinal))
                .Select(s => s[s.IndexOf("UPDATE ", StringComparison.Ordinal)..]));
    }

    public override async Task Update_JSON_quoted_number_rejects_row_dependent_assignments(bool async)
    {
        await base.Update_JSON_quoted_number_rejects_row_dependent_assignments(async);

        AssertSql(
            """
@p='"43"' (Size = 4)

UPDATE "JsonTextItem" AS "j"
SET "Data" = json_set("j"."Data", '$.Number', json(@p))
""",
            //
            """
SELECT "j"."Data" ->> 'Number'
FROM "JsonTextItem" AS "j"
LIMIT 2
""");
    }

    public override async Task Update_JSON_scalar_with_custom_reader_writer(bool async, bool typeMappingDefault)
    {
        await base.Update_JSON_scalar_with_custom_reader_writer(async, typeMappingDefault);
        AssertSql(
            """
@p='44'
@p0='"44"' (Size = 4)

UPDATE "JsonWriterItems" AS "j"
SET "NativeNumber" = @p,
    "Data" = json_set("j"."Data", '$.Number', json(@p0))
""",
            //
            """
SELECT "j"."Id", "j"."NativeNumber", "j"."Data"
FROM "JsonWriterItems" AS "j"
LIMIT 2
""");
    }

    public override async Task Update_JSON_columns_with_same_parameter_and_different_conversions(bool async)
    {
        await base.Update_JSON_columns_with_same_parameter_and_different_conversions(async);
        AssertSql(
            """
@p='{"Number":42}' (Size = 13)
@p0='{"Number":"42"}' (Size = 15)

UPDATE "JsonPairItem" AS "j"
SET "First" = @p,
    "Second" = @p0
""",
            //
            """
SELECT "j"."Id", "j"."First", "j"."Second"
FROM "JsonPairItem" AS "j"
LIMIT 2
""");
    }

    public override async Task Update_JSON_with_parameter_name_collision(bool async, bool wholeDocument)
    {
        await base.Update_JSON_with_parameter_name_collision(async, wholeDocument);
        AssertSql(
            wholeDocument
                ? """
@p='{"Number":42}' (Size = 13)
@json_number='1'
@json_p='1'

UPDATE "JsonPairItem" AS "j"
SET "First" = @p
WHERE "j"."Id" = @json_number AND "j"."Id" = @json_p
"""
                : """
@number='42' (Size = 2)
@json_number='1'
@json_p='1'

UPDATE "JsonPairItem" AS "j"
SET "First" = json_set("j"."First", '$.Number', json(@number))
WHERE "j"."Id" = @json_number AND "j"."Id" = @json_p
""",
            //
            """
SELECT "j"."Id", "j"."First", "j"."Second"
FROM "JsonPairItem" AS "j"
ORDER BY "j"."Id"
""");
    }

    public override async Task Update_complex_type_with_flattened_parameter_name_collision(bool async)
    {
        await base.Update_complex_type_with_flattened_parameter_name_collision(async);

        AssertSql(
            """
@complex_type_p_Address_City='Kingstown' (Size = 9)
@complex_type_p_Address_City1='Calliaqua' (Size = 9)

UPDATE "FlattenedNameCustomer" AS "f"
SET "LegacyCity" = @complex_type_p_Address_City,
    "Billing_Address_City" = @complex_type_p_Address_City1
""",
            //
            """
SELECT "f"."Id", "f"."LegacyCity", "f"."Billing_Address_City"
FROM "FlattenedNameCustomer" AS "f"
LIMIT 2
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
DELETE FROM "Owner" AS "o"
""");
    }

    public override async Task Delete_with_owned_collection_and_non_natively_translatable_query(bool async)
    {
        await base.Delete_with_owned_collection_and_non_natively_translatable_query(async);

        AssertSql(
            """
@p='1'

DELETE FROM "Owner" AS "o"
WHERE "o"."Id" IN (
    SELECT "o0"."Id"
    FROM "Owner" AS "o0"
    ORDER BY "o0"."Title"
    LIMIT -1 OFFSET @p
)
""");
    }

    public override async Task Delete_aggregate_root_when_table_sharing_with_owned(bool async)
    {
        await base.Delete_aggregate_root_when_table_sharing_with_owned(async);

        AssertSql(
            """
DELETE FROM "Owner" AS "o"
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
@p='SomeValue' (Size = 9)

UPDATE "OwnedCollection" AS "o0"
SET "Value" = @p
FROM "Owner" AS "o"
WHERE "o"."Id" = "o0"."OwnerId"
""");
    }

    public override async Task Update_non_owned_property_on_entity_with_owned(bool async)
    {
        await base.Update_non_owned_property_on_entity_with_owned(async);

        AssertSql(
            """
@p='SomeValue' (Size = 9)

UPDATE "Owner" AS "o"
SET "Title" = @p
""");
    }

    public override async Task Update_non_owned_property_on_entity_with_owned2(bool async)
    {
        await base.Update_non_owned_property_on_entity_with_owned2(async);

        AssertSql(
            """
UPDATE "Owner" AS "o"
SET "Title" = COALESCE("o"."Title", '') || '_Suffix'
""");
    }

    public override async Task Update_non_owned_property_on_entity_with_owned_in_join(bool async)
    {
        await base.Update_non_owned_property_on_entity_with_owned_in_join(async);

        AssertSql(
            """
@p='NewValue' (Size = 8)

UPDATE "Owner" AS "o"
SET "Title" = @p
FROM "Owner" AS "o0"
WHERE "o"."Id" = "o0"."Id"
""");
    }

    public override async Task Update_owned_and_non_owned_properties_with_table_sharing(bool async)
    {
        await base.Update_owned_and_non_owned_properties_with_table_sharing(async);

        AssertSql(
            """
UPDATE "Owner" AS "o"
SET "Title" = COALESCE(CAST("o"."OwnedReference_Number" AS TEXT), ''),
    "OwnedReference_Number" = length("o"."Title")
""");
    }

    public override async Task Update_main_table_in_entity_with_entity_splitting(bool async)
    {
        await base.Update_main_table_in_entity_with_entity_splitting(async);

        AssertSql(
            """
UPDATE "Blogs" AS "b"
SET "CreationTimestamp" = '2020-01-01 00:00:00'
FROM "BlogsPart1" AS "b0"
WHERE "b"."Id" = "b0"."Id"
""");
    }

    public override async Task Update_non_main_table_in_entity_with_entity_splitting(bool async)
    {
        await base.Update_non_main_table_in_entity_with_entity_splitting(async);

        AssertSql(
            """
UPDATE "BlogsPart1" AS "b0"
SET "Title" = CAST("b0"."Rating" AS TEXT),
    "Rating" = length("b0"."Title")
FROM "Blogs" AS "b"
WHERE "b"."Id" = "b0"."Id"
""");
    }

    public override async Task Delete_entity_with_auto_include(bool async)
    {
        await base.Delete_entity_with_auto_include(async);

        AssertSql(
            """
DELETE FROM "Context30572_Principal" AS "c"
WHERE "c"."Id" IN (
    SELECT "c0"."Id"
    FROM "Context30572_Principal" AS "c0"
)
""");
    }

    public override async Task Delete_entity_with_many_to_many_auto_include(bool async)
    {
        await base.Delete_entity_with_many_to_many_auto_include(async);

        AssertSql(
            """
DELETE FROM "Context35523_Left" AS "c"
""");
    }

    public override async Task Delete_entity_with_many_to_many_explicit_include(bool async)
    {
        await base.Delete_entity_with_many_to_many_explicit_include(async);

        AssertSql(
            """
DELETE FROM "Context35523_Right" AS "c"
""");
    }

    public override async Task Update_entity_with_many_to_many_auto_include(bool async)
    {
        await base.Update_entity_with_many_to_many_auto_include(async);

        AssertSql(
            """
@p='SomeValue' (Size = 9)

UPDATE "Context35523_Left" AS "c"
SET "Title" = @p
""");
    }

    public override async Task Update_entity_with_many_to_many_explicit_include(bool async)
    {
        await base.Update_entity_with_many_to_many_explicit_include(async);

        AssertSql(
            """
@p='SomeValue' (Size = 9)

UPDATE "Context35523_Right" AS "c"
SET "Title" = @p
""");
    }

    public override async Task Delete_predicate_based_on_optional_navigation(bool async)
    {
        await base.Delete_predicate_based_on_optional_navigation(async);

        AssertSql(
            """
DELETE FROM "Posts" AS "p"
WHERE "p"."Id" IN (
    SELECT "p0"."Id"
    FROM "Posts" AS "p0"
    LEFT JOIN "Blogs" AS "b" ON "p0"."BlogId" = "b"."Id"
    WHERE "b"."Title" LIKE 'Arthur%'
)
""");
    }

    public override async Task Update_with_alias_uniquification_in_setter_subquery(bool async)
    {
        await base.Update_with_alias_uniquification_in_setter_subquery(async);

        AssertSql(
            """
UPDATE "Orders" AS "o"
SET "Total" = (
    SELECT COALESCE(SUM("o0"."Amount"), 0)
    FROM "OrderProduct" AS "o0"
    WHERE "o"."Id" = "o0"."OrderId")
WHERE "o"."Id" = 1
""");
    }

    public override async Task Delete_with_view_mapping(bool async)
    {
        await base.Delete_with_view_mapping(async);

        AssertSql(
            """
DELETE FROM "Blogs" AS "b"
""");
    }

    public override async Task Update_with_view_mapping(bool async)
    {
        await base.Update_with_view_mapping(async);

        AssertSql(
            """
@p='Updated' (Size = 7)

UPDATE "Blogs" AS "b"
SET "Data" = @p
""");
    }

    public override async Task Update_complex_type_with_view_mapping(bool async)
    {
        await base.Update_complex_type_with_view_mapping(async);

        AssertSql(
            """
@complex_type_p_Prop1='3' (Nullable = true)
@complex_type_p_Prop2='4' (Nullable = true)

UPDATE "Blogs" AS "b"
SET "ComplexThing_Prop1" = @complex_type_p_Prop1,
    "ComplexThing_Prop2" = @complex_type_p_Prop2
""");
    }

    public override async Task Update_complex_type_property_with_view_mapping(bool async)
    {
        await base.Update_complex_type_property_with_view_mapping(async);

        AssertSql(
            """
@p='6'

UPDATE "Blogs" AS "b"
SET "ComplexThing_Prop1" = @p
""");
    }

    public override async Task Update_complex_type_preserves_distinct_paths_with_underscores(bool async)
    {
        await base.Update_complex_type_preserves_distinct_paths_with_underscores(async);

        AssertSql(
            """
@complex_type_p_Address_Region_State='VIC' (Size = 3)
@complex_type_p_Address_City='Perth' (Size = 5)
@complex_type_p_Address_Region_State1='WA' (Size = 2)

UPDATE "RegionCustomer" AS "r"
SET "ReportedState" = @complex_type_p_Address_Region_State,
    "Billing_Address_City" = @complex_type_p_Address_City,
    "ActualState" = @complex_type_p_Address_Region_State1
""",
            //
            """
SELECT "r"."Id", "r"."ReportedState", "r"."Billing_Address_City", "r"."ActualState"
FROM "RegionCustomer" AS "r"
LIMIT 2
""");
    }

    public override async Task Update_complex_type_with_nested_complex_types_to_parameter(bool async)
    {
        await base.Update_complex_type_with_nested_complex_types_to_parameter(async);

        AssertSql(
            """
@complex_type_p_Recipient='Updated' (Size = 7)
@complex_type_p_Address_City='Perth' (Size = 5)
@complex_type_p_Address_Region_State='WA' (Size = 2)

UPDATE "NestedComplexCustomer" AS "n"
SET "Billing_Recipient" = @complex_type_p_Recipient,
    "Billing_Address_City" = @complex_type_p_Address_City,
    "Billing_Address_Region_State" = @complex_type_p_Address_Region_State
WHERE "n"."Id" = 2
""",
            //
            """
SELECT "n"."Id", "n"."Billing_Recipient", "n"."Billing_Address_City", "n"."Billing_Address_Region_State"
FROM "NestedComplexCustomer" AS "n"
ORDER BY "n"."Id"
""");
    }

    protected override DbContextOptionsBuilder AddNonSharedOptions(DbContextOptionsBuilder builder)
        => base.AddNonSharedOptions(builder).ConfigureWarnings(wcb => wcb.Log(SqliteEventId.CompositeKeyWithValueGeneration));

    public override async Task ExecuteUpdate_complex_property_of_owned_reference()
    {
        await base.ExecuteUpdate_complex_property_of_owned_reference();

        AssertSql(
            """
@p='Melbourne' (Size = 9)

UPDATE "Owners" AS "o"
SET "Owned_Address_City" = @p
WHERE "o"."Id" = 1
""",
            //
            """
SELECT "o"."Id", "o"."Name", "o"."Owned_Name", "o"."Owned_Address_City", "o"."Owned_Address_Street", "o"."Owned_Address_Country_Code", "o"."Owned_Address_Country_Name"
FROM "Owners" AS "o"
WHERE "o"."Id" = 1
LIMIT 2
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
