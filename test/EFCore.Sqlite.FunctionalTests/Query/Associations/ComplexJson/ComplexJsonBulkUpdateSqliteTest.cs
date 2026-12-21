// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Query.Associations.ComplexJson;

public class ComplexJsonBulkUpdateSqliteTest(
    ComplexJsonSqliteFixture fixture,
    ITestOutputHelper testOutputHelper)
    : ComplexJsonBulkUpdateRelationalTestBase<ComplexJsonSqliteFixture>(fixture, testOutputHelper)
{
    public override async Task Update_property_inside_optional_associate_filtered_not_null()
    {
        await base.Update_property_inside_optional_associate_filtered_not_null();

        AssertExecuteUpdateSql(
            """
@p='"foo_updated"' (Size = 13)

UPDATE "RootEntity" AS "r"
SET "OptionalAssociate" = json_set("r"."OptionalAssociate", '$.String', json(@p))
WHERE "r"."OptionalAssociate" IS NOT NULL
""");
    }

    public override async Task Update_property_inside_optional_associate_filtered_property_not_null()
    {
        await base.Update_property_inside_optional_associate_filtered_property_not_null();

        AssertExecuteUpdateSql(
            """
@p='"foo_updated"' (Size = 13)

UPDATE "RootEntity" AS "r"
SET "OptionalAssociate" = json_set("r"."OptionalAssociate", '$.String', json(@p))
WHERE "r"."OptionalAssociate" ->> 'String' IS NOT NULL
""");
    }

    public override async Task Update_property_inside_optional_associate_filtered_null_not_equal_property()
    {
        await base.Update_property_inside_optional_associate_filtered_null_not_equal_property();

        AssertExecuteUpdateSql(
            """
@p='"foo_updated"' (Size = 13)

UPDATE "RootEntity" AS "r"
SET "OptionalAssociate" = json_set("r"."OptionalAssociate", '$.String', json(@p))
WHERE "r"."OptionalAssociate" ->> 'String' IS NOT NULL
""");
    }

    public override async Task Update_property_inside_optional_associate_filter_not_ruling_out_null()
    {
        await base.Update_property_inside_optional_associate_filter_not_ruling_out_null();

        AssertExecuteUpdateSql(
            """
@p='"foo_updated"' (Size = 13)

UPDATE "RootEntity" AS "r"
SET "OptionalAssociate" = json_set("r"."OptionalAssociate", '$.String', json(@p))
WHERE "r"."OptionalAssociate" IS NOT NULL OR "r"."Id" > 0
""");
    }

    public override async Task Update_property_inside_optional_associate_with_null_rows()
    {
        await base.Update_property_inside_optional_associate_with_null_rows();

        AssertExecuteUpdateSql(
            """
@p='"foo_updated"' (Size = 13)

UPDATE "RootEntity" AS "r"
SET "OptionalAssociate" = json_set("r"."OptionalAssociate", '$.String', json(@p))
""");
    }
}
