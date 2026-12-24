// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Query;

#nullable disable

public class DbFunctionTypeMappingQuerySqliteTest
    : DbFunctionTypeMappingQueryTestBase<DbFunctionTypeMappingQuerySqliteTest.DbFunctionTypeMappingQuerySqliteFixture>
{
    public DbFunctionTypeMappingQuerySqliteTest(DbFunctionTypeMappingQuerySqliteFixture fixture, ITestOutputHelper testOutputHelper)
        : base(fixture)
    {
        fixture.TestSqlLoggerFactory.Clear();
        fixture.TestSqlLoggerFactory.SetTestOutputHelper(testOutputHelper);
    }

    public override async Task Column_is_passed_as_stored()
    {
        await base.Column_is_passed_as_stored();

        AssertSql(
            """
SELECT UPPER("i"."Color")
FROM "Item" AS "i"
ORDER BY "i"."Id"
""");
    }

    public override async Task Parameter_has_the_type_mapping_of_the_function_parameter()
    {
        await base.Parameter_has_the_type_mapping_of_the_function_parameter();

        AssertSql(
            """
@color='Green' (Nullable = false) (Size = 5)

SELECT "i"."Id"
FROM "Item" AS "i"
WHERE UPPER("i"."Color") = UPPER(@color) OR (UPPER("i"."Color") IS NULL AND UPPER(@color) IS NULL)
""");
    }

    public override async Task Constant_has_the_type_mapping_of_the_function_parameter()
    {
        await base.Constant_has_the_type_mapping_of_the_function_parameter();

        AssertSql(
            """
SELECT "i"."Id"
FROM "Item" AS "i"
WHERE UPPER("i"."Color") = UPPER('Green') OR (UPPER("i"."Color") IS NULL AND UPPER('Green') IS NULL)
""");
    }

    public override async Task Parameter_of_function_with_translation_has_the_type_mapping_of_the_function_parameter()
    {
        await base.Parameter_of_function_with_translation_has_the_type_mapping_of_the_function_parameter();

        AssertSql(
            """
@color='Green' (Nullable = false) (Size = 5)

SELECT "i"."Id"
FROM "Item" AS "i"
WHERE UPPER("i"."Color") = UPPER(@color)
""");
    }

    public override async Task Parameter_of_unconfigured_function_has_the_default_type_mapping()
    {
        await base.Parameter_of_unconfigured_function_has_the_default_type_mapping();

        AssertSql(
            """
@color='1'

SELECT "i"."Id"
FROM "Item" AS "i"
WHERE "i"."Id" = ABS(@color) + 1
""");
    }

    public override async Task Parameter_of_another_type_than_the_type_mapping_has_the_default_type_mapping()
    {
        await base.Parameter_of_another_type_than_the_type_mapping_has_the_default_type_mapping();

        AssertSql(
            """
@number='2'

SELECT "i"."Id"
FROM "Item" AS "i"
WHERE UPPER(@number) = '2' AND "i"."Id" = @number
""");
    }

    [Fact]
    public virtual void Check_all_tests_overridden()
        => TestHelpers.AssertAllMethodsOverridden(GetType());

    private void AssertSql(params string[] expected)
        => Fixture.TestSqlLoggerFactory.AssertBaseline(expected);

    public class DbFunctionTypeMappingQuerySqliteFixture : DbFunctionTypeMappingQueryFixtureBase
    {
        protected override ITestStoreFactory TestStoreFactory
            => SqliteTestStoreFactory.Instance;

        protected override string TextStoreType
            => "TEXT";
    }
}
