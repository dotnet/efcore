// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Update;

public class ComplexCollectionJsonUpdateSqlServerTest : ComplexCollectionJsonUpdateTestBase<
    ComplexCollectionJsonUpdateSqlServerTest.ComplexCollectionJsonUpdateSqlServerFixture>
{
    public ComplexCollectionJsonUpdateSqlServerTest(ComplexCollectionJsonUpdateSqlServerFixture fixture)
        : base(fixture)
        => ClearLog();

    public override async Task Save_nested_complex_collection_with_nullable_property(bool async)
    {
        await base.Save_nested_complex_collection_with_nullable_property(async);

        AssertSql(
            """
@p0='[{"Revisions":[{"PublishedOn":"2001-02-03"}]},{"Revisions":[{"PublishedOn":null}]}]' (Nullable = false) (Size = 4000)
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [Blog] SET [Posts] = @p0
OUTPUT 1
WHERE [Id] = @p1;
""");
    }

    public override async Task Prepend_and_evict_json_complex_collection_element_after_detect_changes()
    {
        await base.Prepend_and_evict_json_complex_collection_element_after_detect_changes().ConfigureAwait(false);

        AssertSql(
            """
@p0='[{"Name":"new","PhoneNumbers":[]},{"Name":"t0","PhoneNumbers":[]},{"Name":"t1","PhoneNumbers":[]},{"Name":"t2","PhoneNumbers":[]}]' (Nullable = false) (Size = 4000)
@p1='1'
@p2='{"Mid":{"Items":[{"Title":"new","Inner":[],"Others":[]},{"Title":"t0","Inner":[],"Others":[]},{"Title":"t1","Inner":[],"Others":[]},{"Title":"t2","Inner":[],"Others":[]}]}}' (Nullable = false) (Size = 4000)
@p3='1'

SET NOCOUNT ON;
UPDATE [Companies] SET [Contacts] = @p0
OUTPUT 1
WHERE [Id] = @p1;
UPDATE [Widgets] SET [Deep] = @p2
OUTPUT 1
WHERE [Id] = @p3;
""");
    }

    public override async Task Save_complex_collection_mapped_to_json_with_null_element_and_nested_collection(bool async)
    {
        await base.Save_complex_collection_mapped_to_json_with_null_element_and_nested_collection(async);

        AssertSql(
            """
@p0='[{"Name":"First","PhoneNumbers":["555-0001"]},null]' (Nullable = false) (Size = 4000)
@p1=NULL (Nullable = false) (Size = 4000)
@p2=NULL (Nullable = false) (Size = 4000)
@p3='100'
@p4='Null element' (Nullable = false) (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [Companies] ([Contacts], [Department], [Employees], [Id], [Name])
VALUES (@p0, @p1, @p2, @p3, @p4);
""");
    }

    public override async Task Save_complex_collection_mapped_to_json_with_null_element_and_required_complex_property()
    {
        await base.Save_complex_collection_mapped_to_json_with_null_element_and_required_complex_property();

        AssertSql(
            """
@p0=NULL (Nullable = false) (Size = 4000)
@p1=NULL (Nullable = false) (Size = 4000)
@p2='[null,{"Name":"Second","PhoneNumbers":["555-0002"],"Address":{"City":"Springfield","Country":"USA","PostalCode":"12345","Street":"1 Main St"}}]' (Nullable = false) (Size = 4000)
@p3='101'
@p4='Null element' (Nullable = false) (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [Companies] ([Contacts], [Department], [Employees], [Id], [Name])
VALUES (@p0, @p1, @p2, @p3, @p4);
""");
    }

    public override async Task Add_null_element_to_complex_collection_mapped_to_json()
    {
        await base.Add_null_element_to_complex_collection_mapped_to_json();

        AssertSql(
            """
@p0='[{"Name":"First Contact","PhoneNumbers":["555-1234","555-5678"]},{"Name":"Second Contact","PhoneNumbers":["555-9876","555-5432"]},null]' (Nullable = false) (Size = 4000)
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [Companies] SET [Contacts] = @p0
OUTPUT 1
WHERE [Id] = @p1;
""");
    }

    public override async Task Add_element_to_complex_collection_mapped_to_json()
    {
        await base.Add_element_to_complex_collection_mapped_to_json();

        AssertSql(
            """
@p0='[{"Name":"First Contact","PhoneNumbers":["555-1234","555-5678"]},{"Name":"Second Contact","PhoneNumbers":["555-9876","555-5432"]},{"Name":"New Contact","PhoneNumbers":["555-0000"]}]' (Nullable = false) (Size = 4000)
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [Companies] SET [Contacts] = @p0
OUTPUT 1
WHERE [Id] = @p1;
""");
    }

    public override async Task Remove_element_from_complex_collection_mapped_to_json()
    {
        await base.Remove_element_from_complex_collection_mapped_to_json();

        AssertSql(
            """
@p0='[{"Name":"Second Contact","PhoneNumbers":["555-9876","555-5432"]}]' (Nullable = false) (Size = 4000)
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [Companies] SET [Contacts] = @p0
OUTPUT 1
WHERE [Id] = @p1;
""");
    }

    public override async Task Delete_complex_collection_owner_entity_mapped_to_json()
    {
        await base.Delete_complex_collection_owner_entity_mapped_to_json();

        AssertSql(
            """
@p0='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
DELETE FROM [Companies]
OUTPUT 1
WHERE [Id] = @p0;
""");
    }

    public override async Task Modify_element_in_complex_collection_mapped_to_json()
    {
        await base.Modify_element_in_complex_collection_mapped_to_json();

        AssertSql(
            """
@p0='[{"Name":"First Contact - Modified","PhoneNumbers":["555-1234","555-5678"]},{"Name":"Second Contact","PhoneNumbers":["555-9876","555-5432"]}]' (Nullable = false) (Size = 4000)
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [Companies] SET [Contacts] = @p0
OUTPUT 1
WHERE [Id] = @p1;
""");
    }

    public override async Task Move_elements_in_complex_collection_mapped_to_json()
    {
        await base.Move_elements_in_complex_collection_mapped_to_json();

        AssertSql(
            """
@p0='[{"Name":"Second Contact","PhoneNumbers":["555-9876","555-5432"]},{"Name":"First Contact","PhoneNumbers":["555-1234","555-5678"]}]' (Nullable = false) (Size = 4000)
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [Companies] SET [Contacts] = @p0
OUTPUT 1
WHERE [Id] = @p1;
""");
    }

    public override async Task Change_complex_collection_mapped_to_json_to_null_and_to_empty()
    {
        await base.Change_complex_collection_mapped_to_json_to_null_and_to_empty();

        AssertSql(
            """
@p0='[]' (Nullable = false) (Size = 4000)
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [Companies] SET [Contacts] = @p0
OUTPUT 1
WHERE [Id] = @p1;
""",
            //
            """
@p0=NULL (Nullable = false) (Size = 4000)
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [Companies] SET [Contacts] = @p0
OUTPUT 1
WHERE [Id] = @p1;
""");
    }

    public override async Task Complex_collection_with_nested_complex_type_mapped_to_json()
    {
        await base.Complex_collection_with_nested_complex_type_mapped_to_json();

        AssertSql(
            """
@p0='[{"Name":"John Doe","PhoneNumbers":["555-1234","555-5678"],"Address":{"City":"Seattle","Country":"USA","PostalCode":"98101","Street":"123 Main St"}},{"Name":"Jane Smith","PhoneNumbers":["555-9876"],"Address":{"City":"Portland","Country":"USA","PostalCode":"97201","Street":"456 Oak Ave"}}]' (Nullable = false) (Size = 4000)
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [Companies] SET [Employees] = @p0
OUTPUT 1
WHERE [Id] = @p1;
""");
    }

    public override async Task Modify_multiple_complex_properties_mapped_to_json()
    {
        await base.Modify_multiple_complex_properties_mapped_to_json();

        AssertSql(
            """
@p0='[{"Name":"Contact 1","PhoneNumbers":["555-1111"]}]' (Nullable = false) (Size = 4000)
@p1='{"Budget":50000.00,"Name":"Department A"}' (Nullable = false) (Size = 4000)
@p2='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [Companies] SET [Contacts] = @p0, [Department] = @p1
OUTPUT 1
WHERE [Id] = @p2;
""");
    }

    public override async Task Clear_complex_collection_mapped_to_json()
    {
        await base.Clear_complex_collection_mapped_to_json();

        AssertSql(
            """
@p0='[]' (Nullable = false) (Size = 4000)
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [Companies] SET [Contacts] = @p0
OUTPUT 1
WHERE [Id] = @p1;
""");
    }

    public override async Task Replace_entire_complex_collection_mapped_to_json()
    {
        await base.Replace_entire_complex_collection_mapped_to_json();

        AssertSql(
            """
@p0='[{"Name":"Replacement Contact 1","PhoneNumbers":["999-1111"]},{"Name":"Replacement Contact 2","PhoneNumbers":["999-2222","999-3333"]}]' (Nullable = false) (Size = 4000)
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [Companies] SET [Contacts] = @p0
OUTPUT 1
WHERE [Id] = @p1;
""");
    }

    public override async Task Add_element_to_nested_complex_collection_mapped_to_json()
    {
        await base.Add_element_to_nested_complex_collection_mapped_to_json();

        AssertSql(
            """
@p0='[{"Name":"Initial Employee","PhoneNumbers":["555-0001","555-9999"],"Address":{"City":"Initial City","Country":"USA","PostalCode":"00001","Street":"100 First St"}}]' (Nullable = false) (Size = 4000)
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [Companies] SET [Employees] = @p0
OUTPUT 1
WHERE [Id] = @p1;
""");
    }

    public override async Task Modify_nested_complex_property_in_complex_collection_mapped_to_json()
    {
        await base.Modify_nested_complex_property_in_complex_collection_mapped_to_json();

        AssertSql(
            """
@p0='[{"Name":"Initial Employee","PhoneNumbers":["555-0001"],"Address":{"City":"Modified City","Country":"USA","PostalCode":"99999","Street":"100 First St"}}]' (Nullable = false) (Size = 4000)
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [Companies] SET [Employees] = @p0
OUTPUT 1
WHERE [Id] = @p1;
""");
    }

    public override async Task Set_complex_collection_to_null_mapped_to_json()
    {
        await base.Set_complex_collection_to_null_mapped_to_json();

        AssertSql(
            """
@p0=NULL (Nullable = false) (Size = 4000)
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [Companies] SET [Employees] = @p0
OUTPUT 1
WHERE [Id] = @p1;
""");
    }

    public override async Task Set_null_complex_collection_to_non_empty_mapped_to_json()
    {
        await base.Set_null_complex_collection_to_non_empty_mapped_to_json();

        AssertSql(
            """
@p0='[{"Name":"New Employee","PhoneNumbers":["555-1111"],"Address":{"City":"New City","Country":"USA","PostalCode":"12345","Street":"123 New St"}}]' (Nullable = false) (Size = 4000)
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [Companies] SET [Employees] = @p0
OUTPUT 1
WHERE [Id] = @p1;
""");
    }

    public override async Task Replace_complex_collection_element_mapped_to_json()
    {
        await base.Replace_complex_collection_element_mapped_to_json();

        AssertSql(
            """
@p0='[{"Name":"Replacement Employee","PhoneNumbers":["555-7777","555-8888"],"Address":{"City":"Replace City","Country":"Canada","PostalCode":"54321","Street":"789 Replace St"}}]' (Nullable = false) (Size = 4000)
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [Companies] SET [Employees] = @p0
OUTPUT 1
WHERE [Id] = @p1;
""");
    }

    public override async Task Complex_collection_with_empty_nested_collections_mapped_to_json()
    {
        await base.Complex_collection_with_empty_nested_collections_mapped_to_json();

        AssertSql(
            """
@p0='[{"Name":"Initial Employee","PhoneNumbers":["555-0001"],"Address":{"City":"Initial City","Country":"USA","PostalCode":"00001","Street":"100 First St"}},{"Name":"Employee No Phone","PhoneNumbers":[],"Address":{"City":"Quiet City","Country":"USA","PostalCode":"00000","Street":"456 No Phone St"}}]' (Nullable = false) (Size = 4000)
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [Companies] SET [Employees] = @p0
OUTPUT 1
WHERE [Id] = @p1;
""");
    }

    public override async Task Set_complex_property_mapped_to_json_to_null()
    {
        await base.Set_complex_property_mapped_to_json_to_null();

        AssertSql(
            """
@p0=NULL (Nullable = false) (Size = 4000)
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [Companies] SET [Department] = @p0
OUTPUT 1
WHERE [Id] = @p1;
""");
    }

    public override async Task Set_null_complex_property_to_non_null_mapped_to_json()
    {
        await base.Set_null_complex_property_to_non_null_mapped_to_json();

        AssertSql(
            """
@p0='{"Budget":25000.00,"Name":"New Department"}' (Nullable = false) (Size = 4000)
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [Companies] SET [Department] = @p0
OUTPUT 1
WHERE [Id] = @p1;
""");
    }

    public override async Task Replace_complex_property_mapped_to_json()
    {
        await base.Replace_complex_property_mapped_to_json();

        AssertSql(
            """
@p0='{"Budget":99999.99,"Name":"Replacement Department"}' (Nullable = false) (Size = 4000)
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [Companies] SET [Department] = @p0
OUTPUT 1
WHERE [Id] = @p1;
""");
    }

    public override async Task Set_nullable_complex_property_with_nested_collection_to_null()
    {
        await base.Set_nullable_complex_property_with_nested_collection_to_null();

        AssertSql(
            """
@p0='[{"Name":"Item1","Meta":null}]' (Nullable = false) (Size = 4000)
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [EntitiesWithNullableMeta] SET [Items] = @p0
OUTPUT 1
WHERE [Id] = @p1;
""");
    }

    public override async Task Modify_elements_in_nested_complex_collection_mapped_to_json()
    {
        await base.Modify_elements_in_nested_complex_collection_mapped_to_json();

        AssertSql(
            """
@p0='[{"Title":"Item1","Inner":[{"Value":"inner-new"},{"Value":"inner-0"},{"Value":"inner-1-modified"}],"Others":[]},{"Title":"Item2","Inner":[],"Others":[]},{"Title":"Item3","Inner":[{"Value":"inner-3"}],"Others":[]}]' (Nullable = false) (Size = 4000)
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [EntitiesWithNestedCollections] SET [Items] = @p0
OUTPUT 1
WHERE [Id] = @p1;
""");
    }

    public override async Task Remove_element_with_nested_complex_collection_mapped_to_json()
    {
        await base.Remove_element_with_nested_complex_collection_mapped_to_json();

        AssertSql(
            """
@p0='[{"Title":"Item2","Inner":[{"Value":"inner-2"},{"Value":"inner-3"}],"Others":[]}]' (Nullable = false) (Size = 4000)
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [EntitiesWithNestedCollections] SET [Items] = @p0
OUTPUT 1
WHERE [Id] = @p1;
""");
    }

    public override async Task Save_changes_after_loading_row_with_complex_collection_absent_from_json()
    {
        await base.Save_changes_after_loading_row_with_complex_collection_absent_from_json();

        AssertSql(
            """
@p0='{"Mid":{"Items":[{"Title":"Item1-updated","Inner":[{"Value":"inner-0"}],"Others":[]}]}}' (Nullable = false) (Size = 4000)
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [Widgets] SET [Deep] = @p0
OUTPUT 1
WHERE [Id] = @p1;
""");
    }

    public override async Task Save_changes_after_loading_row_with_primitive_collection_absent_from_json()
    {
        await base.Save_changes_after_loading_row_with_primitive_collection_absent_from_json();

        AssertSql(
            """
@p0='{"Items":[{"ArrayCodes":[],"Codes":[],"CustomCodes":[],"InterfaceCodes":[],"Label":"C1-updated","OptionalCodes":null,"ReadOnlyCodes":[],"TextCodes":[]}]}' (Nullable = false) (Size = 4000)
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [CodeWidgets] SET [Data] = @p0
OUTPUT 1
WHERE [Id] = @p1;
""");
    }

    public override async Task Set_optional_table_split_complex_property_with_json_complex_properties_to_non_null_and_to_null()
    {
        await base.Set_optional_table_split_complex_property_with_json_complex_properties_to_non_null_and_to_null();

        AssertSql(
            """
@p0=NULL (Nullable = false) (Size = 4000)
@p1='{"City":"Old City","Country":"USA","PostalCode":"00003","Street":"3 Old St"}' (Nullable = false) (Size = 4000)
@p2='[{"Name":"Former Team","PhoneNumbers":[]}]' (Nullable = false) (Size = 4000)
@p5='1'
@p3='500.00' (Nullable = true) (Precision = 18) (Scale = 2)
@p4='Former Department' (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [CompaniesWithSplitDepartments] SET [FormerDepartment_Annex] = @p0, [FormerDepartment_Location] = @p1, [FormerDepartment_Teams] = @p2, [FormerDepartment_Budget] = @p3, [FormerDepartment_Name] = @p4
OUTPUT 1
WHERE [Id] = @p5;
""");
    }

    public override async Task Modify_json_complex_property_nested_in_value_type_table_split_complex_property()
    {
        await base.Modify_json_complex_property_nested_in_value_type_table_split_complex_property();

        AssertSql(
            """
@p0='{"Label":"Modified","Tags":[{"Value":"t-0"},{"Value":"t-1"}]}' (Nullable = false) (Size = 4000)
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [CompaniesWithSplitDepartments] SET [Division_Data] = @p0
OUTPUT 1
WHERE [Id] = @p1;
""");
    }

    public class ComplexCollectionJsonUpdateSqlServerFixture : ComplexCollectionJsonUpdateFixtureBase
    {
        protected override ITestStoreFactory TestStoreFactory
            => SqlServerTestStoreFactory.Instance;
    }
}
