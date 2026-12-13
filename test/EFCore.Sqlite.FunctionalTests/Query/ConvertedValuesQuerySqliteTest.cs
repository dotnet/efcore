// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Query;

#nullable disable

public class ConvertedValuesQuerySqliteTest : ConvertedValuesQueryRelationalTestBase<ConvertedValuesQuerySqliteTest.ConvertedValuesQuerySqliteFixture>
{
    public ConvertedValuesQuerySqliteTest(ConvertedValuesQuerySqliteFixture fixture, ITestOutputHelper testOutputHelper)
        : base(fixture)
    {
        Fixture.TestSqlLoggerFactory.Clear();
        Fixture.TestSqlLoggerFactory.SetTestOutputHelper(testOutputHelper);
    }

    public override async Task OrderBy_enum_as_string()
    {
        await base.OrderBy_enum_as_string();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY CASE "c"."EnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
END, "c"."Id"
""");
    }

    public override async Task OrderByDescending_ThenBy_enum_as_string()
    {
        await base.OrderByDescending_ThenBy_enum_as_string();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY CASE "c"."OtherEnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
END DESC, CASE "c"."EnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
END, "c"."Id"
""");
    }

    public override async Task OrderBy_enum_as_string_after_projection()
    {
        await base.OrderBy_enum_as_string_after_projection();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY CASE "c"."EnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
END, "c"."Id"
""");
    }

    public override async Task OrderBy_enum_as_string_Skip_Take()
    {
        await base.OrderBy_enum_as_string_Skip_Take();

        AssertSql(
            """
@p1='3'
@p='1'

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY CASE "c"."EnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
END, "c"."Id"
LIMIT @p1 OFFSET @p
""");
    }

    public override async Task Where_enum_as_string_greater_than_constant()
    {
        await base.Where_enum_as_string_greater_than_constant();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE CASE "c"."EnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
END > 1
""");
    }

    public override async Task Where_enum_as_string_greater_than_parameter()
    {
        await base.Where_enum_as_string_greater_than_parameter();

        AssertSql(
            """
@value='1'

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE CASE "c"."EnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
END > @value
""");
    }

    public override async Task Where_parameter_less_than_or_equal_enum_as_string()
    {
        await base.Where_parameter_less_than_or_equal_enum_as_string();

        AssertSql(
            """
@value='1'

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE @value <= CASE "c"."EnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
END
""");
    }

    public override async Task Where_coalesced_nullable_enum_as_string_greater_than_parameter()
    {
        await base.Where_coalesced_nullable_enum_as_string_greater_than_parameter();

        AssertSql(
            """
@value='1'

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE CASE COALESCE("c"."NullableEnumAsString", 'Mike')
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
END > @value
""");
    }

    public override async Task Where_enum_as_string_greater_than_enum_as_string_column()
    {
        await base.Where_enum_as_string_greater_than_enum_as_string_column();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE CASE "c"."EnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
END > CASE "c"."OtherEnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
END
""");
    }

    public override async Task Where_enum_as_string_greater_than_native_enum_column()
    {
        await base.Where_enum_as_string_greater_than_native_enum_column();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE CASE "c"."EnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
END > "c"."NativeEnum"
""");
    }

    public override async Task Where_enum_as_string_equal_to_native_enum_column()
    {
        await base.Where_enum_as_string_equal_to_native_enum_column();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE CASE "c"."EnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
END = "c"."NativeEnum"
""");
    }

    public override async Task Where_enum_as_string_equal_to_parameter_compares_stored_values()
    {
        await base.Where_enum_as_string_equal_to_parameter_compares_stored_values();

        AssertSql(
            """
@value='Alpha' (Nullable = false) (Size = 5)

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."EnumAsString" = @value
""");
    }

    public override async Task Max_enum_as_string()
    {
        await base.Max_enum_as_string();

        AssertSql(
            """
SELECT MAX(CASE "c"."EnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
END)
FROM "ConvertedValuesEntity" AS "c"
GROUP BY "c"."Group"
""");
    }

    public override async Task Min_enum_as_string()
    {
        await base.Min_enum_as_string();

        AssertSql(
            """
SELECT MIN(CASE "c"."EnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
END)
FROM "ConvertedValuesEntity" AS "c"
GROUP BY "c"."Group"
""");
    }

    public override async Task Max_nullable_enum_as_string()
    {
        await base.Max_nullable_enum_as_string();

        AssertSql(
            """
SELECT MAX(CASE "c"."NullableEnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
END)
FROM "ConvertedValuesEntity" AS "c"
GROUP BY "c"."Group"
""");
    }

    public override async Task Where_enum_as_string_equal_to_Max_subquery()
    {
        await base.Where_enum_as_string_equal_to_Max_subquery();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE CASE "c"."EnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
END = (
    SELECT MAX(CASE "c0"."EnumAsString"
        WHEN 'Zulu' THEN 0
        WHEN 'Alpha' THEN 1
        WHEN 'Mike' THEN 2
        WHEN 'Bravo' THEN 10
    END)
    FROM "ConvertedValuesEntity" AS "c0") OR (CASE "c"."EnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
END IS NULL AND (
    SELECT MAX(CASE "c0"."EnumAsString"
        WHEN 'Zulu' THEN 0
        WHEN 'Alpha' THEN 1
        WHEN 'Mike' THEN 2
        WHEN 'Bravo' THEN 10
    END)
    FROM "ConvertedValuesEntity" AS "c0") IS NULL)
""");
    }

    public override async Task OrderBy_int_as_string()
    {
        await base.OrderBy_int_as_string();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY CAST("c"."IntAsString" AS INTEGER)
""");
    }

    public override async Task Where_int_as_string_greater_than_parameter()
    {
        await base.Where_int_as_string_greater_than_parameter();

        AssertSql(
            """
@value='9'

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE CAST("c"."IntAsString" AS INTEGER) > @value
""");
    }

    public override async Task Where_int_as_string_equal_to_parameter_compares_stored_values()
    {
        await base.Where_int_as_string_equal_to_parameter_compares_stored_values();

        AssertSql(
            """
@value='9' (Nullable = false) (Size = 1)

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."IntAsString" = @value
""");
    }

    public override async Task Max_int_as_string()
    {
        await base.Max_int_as_string();

        AssertSql(
            """
SELECT MAX(CAST("c"."IntAsString" AS INTEGER))
FROM "ConvertedValuesEntity" AS "c"
GROUP BY "c"."Group"
""");
    }

    public override async Task OrderBy_decimal_as_string()
    {
        await base.OrderBy_decimal_as_string();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY "c"."DecimalAsString" COLLATE "EF_DECIMAL", "c"."Id"
""");
    }

    public override async Task Where_decimal_as_string_greater_than_parameter()
    {
        await base.Where_decimal_as_string_greater_than_parameter();

        AssertSql(
            """
@value='10.0'

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE ef_compare("c"."DecimalAsString" COLLATE "EF_DECIMAL", @value) > 0
""");
    }

    public override async Task Max_decimal_as_string()
    {
        await base.Max_decimal_as_string();

        AssertSql(
            """
SELECT ef_max("c"."DecimalAsString" COLLATE "EF_DECIMAL")
FROM "ConvertedValuesEntity" AS "c"
GROUP BY "c"."Group"
""");
    }

    public override async Task OrderBy_decimal_as_string_without_precision()
    {
        await base.OrderBy_decimal_as_string_without_precision();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY "c"."DecimalAsStringWithoutPrecision" COLLATE "EF_DECIMAL", "c"."Id"
""");
    }

    public override async Task OrderBy_bool_as_string()
    {
        await base.OrderBy_bool_as_string();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY CASE "c"."BoolAsString"
    WHEN 'Off' THEN 0
    WHEN 'Active' THEN 1
END, "c"."Id"
""");
    }

    public override async Task OrderBy_DateTime_as_ticks_orders_stored_values()
    {
        await base.OrderBy_DateTime_as_ticks_orders_stored_values();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY "c"."DateTimeAsTicks"
""");
    }

    public override async Task OrderBy_value_converted_by_default_orders_stored_values()
    {
        await base.OrderBy_value_converted_by_default_orders_stored_values();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY "c"."Address"
""");
    }

    public override async Task OrderBy_DateTime_as_binary_throws()
    {
        await base.OrderBy_DateTime_as_binary_throws();

        AssertSql();
    }

    public override async Task Where_DateTime_as_binary_less_than_parameter_throws()
    {
        await base.Where_DateTime_as_binary_less_than_parameter_throws();

        AssertSql();
    }

    public override async Task Max_DateTime_as_binary_throws()
    {
        await base.Max_DateTime_as_binary_throws();

        AssertSql();
    }

    [Fact]
    public virtual void Check_all_tests_overridden()
        => TestHelpers.AssertAllMethodsOverridden(GetType());

    private void AssertSql(params string[] expected)
        => Fixture.TestSqlLoggerFactory.AssertBaseline(expected);

    public class ConvertedValuesQuerySqliteFixture : ConvertedValuesQueryFixtureBase, ITestSqlLoggerFactory
    {
        public TestSqlLoggerFactory TestSqlLoggerFactory
            => (TestSqlLoggerFactory)ListLoggerFactory;

        protected override ITestStoreFactory TestStoreFactory
            => SqliteTestStoreFactory.Instance;
    }
}
