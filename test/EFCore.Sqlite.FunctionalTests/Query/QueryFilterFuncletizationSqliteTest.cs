// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Query;

public class QueryFilterFuncletizationSqliteTest : QueryFilterFuncletizationTestBase<
    QueryFilterFuncletizationSqliteTest.QueryFilterFuncletizationSqliteFixture>
{
    public QueryFilterFuncletizationSqliteTest(
        QueryFilterFuncletizationSqliteFixture fixture,
        ITestOutputHelper testOutputHelper)
        : base(fixture)
    {
        Fixture.TestSqlLoggerFactory.Clear();
        Fixture.TestSqlLoggerFactory.SetTestOutputHelper(testOutputHelper);
    }

    public override void DbContext_property_coalesce_with_nullable_value_type_is_parameterized()
    {
        base.DbContext_property_coalesce_with_nullable_value_type_is_parameterized();

        AssertSql(
            """
@ef_filter__p='1'

SELECT "c"."Id", "c"."Tenant"
FROM "CoalesceValueFilter" AS "c"
WHERE "c"."Tenant" = @ef_filter__p
""",
            //
            """
@ef_filter__p='2'

SELECT "c"."Id", "c"."Tenant"
FROM "CoalesceValueFilter" AS "c"
WHERE "c"."Tenant" = @ef_filter__p
""",
            //
            """
@ef_filter__p='1'

SELECT "c"."Id", "c"."Tenant"
FROM "CoalesceValueFilter" AS "c"
WHERE "c"."Tenant" = @ef_filter__p
""");
    }

    public override void DbContext_property_coalesce_with_nullable_reference_type_is_parameterized()
    {
        base.DbContext_property_coalesce_with_nullable_reference_type_is_parameterized();

        AssertSql(
            """
@ef_filter__p='A' (Size = 1)

SELECT "c"."Id", "c"."Code"
FROM "CoalesceReferenceFilter" AS "c"
WHERE "c"."Code" = @ef_filter__p
""",
            //
            """
@ef_filter__p='B' (Size = 1)

SELECT "c"."Id", "c"."Code"
FROM "CoalesceReferenceFilter" AS "c"
WHERE "c"."Code" = @ef_filter__p
""",
            //
            """
@ef_filter__p='A' (Size = 1)

SELECT "c"."Id", "c"."Code"
FROM "CoalesceReferenceFilter" AS "c"
WHERE "c"."Code" = @ef_filter__p
""");
    }

    public override void DbContext_property_coalesce_in_named_filter_is_parameterized()
    {
        base.DbContext_property_coalesce_in_named_filter_is_parameterized();

        AssertSql(
            """
@ef_filter__p='1'

SELECT "c"."Id", "c"."Tenant"
FROM "CoalesceNamedFilter" AS "c"
WHERE "c"."Tenant" = @ef_filter__p
""",
            //
            """
@ef_filter__p='2'

SELECT "c"."Id", "c"."Tenant"
FROM "CoalesceNamedFilter" AS "c"
WHERE "c"."Tenant" = @ef_filter__p
""",
            //
            """
@ef_filter__p='1'

SELECT "c"."Id", "c"."Tenant"
FROM "CoalesceNamedFilter" AS "c"
WHERE "c"."Tenant" = @ef_filter__p
""");
    }

    public override void DbContext_property_coalesce_in_compiled_query_is_parameterized()
    {
        base.DbContext_property_coalesce_in_compiled_query_is_parameterized();

        AssertSql(
            """
@ef_filter__p='1'

SELECT "c"."Id", "c"."Tenant"
FROM "CoalesceValueFilter" AS "c"
WHERE "c"."Tenant" = @ef_filter__p
""",
            //
            """
@ef_filter__p='2'

SELECT "c"."Id", "c"."Tenant"
FROM "CoalesceValueFilter" AS "c"
WHERE "c"."Tenant" = @ef_filter__p
""",
            //
            """
@ef_filter__p='1'

SELECT "c"."Id", "c"."Tenant"
FROM "CoalesceValueFilter" AS "c"
WHERE "c"."Tenant" = @ef_filter__p
""");
    }

    public override void DbContext_property_coalesce_with_column_is_parameterized()
    {
        base.DbContext_property_coalesce_with_column_is_parameterized();

        AssertSql(
            """
SELECT "c"."Id", "c"."DefaultTenant", "c"."Tenant"
FROM "CoalesceColumnFilter" AS "c"
WHERE "c"."Tenant" = COALESCE(NULL, "c"."DefaultTenant")
""",
            //
            """
@ef_filter__NullableTenant1='2' (Nullable = true)

SELECT "c"."Id", "c"."DefaultTenant", "c"."Tenant"
FROM "CoalesceColumnFilter" AS "c"
WHERE "c"."Tenant" = @ef_filter__NullableTenant1
""",
            //
            """
SELECT "c"."Id", "c"."DefaultTenant", "c"."Tenant"
FROM "CoalesceColumnFilter" AS "c"
WHERE "c"."Tenant" = COALESCE(NULL, "c"."DefaultTenant")
""");
    }

    public override void Using_multiple_entities_with_filters_reuses_parameters()
    {
        base.Using_multiple_entities_with_filters_reuses_parameters();

        AssertSql(
            """
@ef_filter__Tenant='1'
@ef_filter__Tenant0='1' (DbType = Int16)
@ef_filter__Tenant1='1'

SELECT "d"."Id", "d"."Tenant", "d0"."Id", "d0"."DeDupeFilter1Id", "d0"."TenantX", "d1"."Id", "d1"."DeDupeFilter1Id", "d1"."Tenant"
FROM "DeDupeFilter1" AS "d"
LEFT JOIN "DeDupeFilter2" AS "d0" ON "d"."Id" = "d0"."DeDupeFilter1Id" AND "d0"."TenantX" = @ef_filter__Tenant
LEFT JOIN "DeDupeFilter3" AS "d1" ON "d"."Id" = "d1"."DeDupeFilter1Id" AND "d1"."Tenant" = @ef_filter__Tenant0
WHERE "d"."Tenant" = @ef_filter__Tenant1
ORDER BY "d"."Id", "d0"."Id"
""");
    }

    private void AssertSql(params string[] expected)
        => Fixture.TestSqlLoggerFactory.AssertBaseline(expected);

    public class QueryFilterFuncletizationSqliteFixture : QueryFilterFuncletizationRelationalFixture
    {
        protected override ITestStoreFactory TestStoreFactory
            => SqliteTestStoreFactory.Instance;
    }
}
