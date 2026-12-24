// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Sqlite.Internal;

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
    ELSE CAST("c"."EnumAsString" AS INTEGER)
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
    ELSE CAST("c"."OtherEnumAsString" AS INTEGER)
END DESC, CASE "c"."EnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
    ELSE CAST("c"."EnumAsString" AS INTEGER)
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
    ELSE CAST("c"."EnumAsString" AS INTEGER)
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
    ELSE CAST("c"."EnumAsString" AS INTEGER)
END, "c"."Id"
LIMIT max(@p1, 0) OFFSET @p
""");
    }

    public override async Task Where_enum_as_string_greater_than_constant()
    {
        await base.Where_enum_as_string_greater_than_constant();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."EnumAsString" IN ('Mike', 'Bravo')
""");
    }

    public override async Task Where_enum_as_string_greater_than_parameter()
    {
        await base.Where_enum_as_string_greater_than_parameter();

        AssertSql(
            """
@value_gt1='Mike' (Size = 4)
@value_gt2='Bravo' (Size = 5)

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."EnumAsString" IN (@value_gt1, @value_gt2)
""");
    }

    public override async Task Where_parameter_less_than_or_equal_enum_as_string()
    {
        await base.Where_parameter_less_than_or_equal_enum_as_string();

        AssertSql(
            """
@value_ge1='Alpha' (Size = 5)
@value_ge2='Mike' (Size = 4)
@value_ge3='Bravo' (Size = 5)

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."EnumAsString" IN (@value_ge1, @value_ge2, @value_ge3)
""");
    }

    public override async Task Where_coalesced_nullable_enum_as_string_greater_than_parameter()
    {
        await base.Where_coalesced_nullable_enum_as_string_greater_than_parameter();

        AssertSql(
            """
@value_gt1='Mike' (Size = 4)
@value_gt2='Bravo' (Size = 5)

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE COALESCE("c"."NullableEnumAsString", 'Mike') IN (@value_gt1, @value_gt2)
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
    ELSE CAST("c"."EnumAsString" AS INTEGER)
END > CASE "c"."OtherEnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
    ELSE CAST("c"."OtherEnumAsString" AS INTEGER)
END
""");
    }

    public override async Task Where_enum_as_string_greater_than_unconverted_enum_column()
    {
        await base.Where_enum_as_string_greater_than_unconverted_enum_column();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE CASE "c"."EnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
    ELSE CAST("c"."EnumAsString" AS INTEGER)
END > "c"."UnconvertedEnum"
""");
    }

    public override async Task Where_enum_as_string_equal_to_unconverted_enum_column()
    {
        await base.Where_enum_as_string_equal_to_unconverted_enum_column();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE CASE "c"."EnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
    ELSE CAST("c"."EnumAsString" AS INTEGER)
END = "c"."UnconvertedEnum"
""");
    }

    public override async Task Where_enum_as_string_equal_to_parameter_compares_provider_values()
    {
        await base.Where_enum_as_string_equal_to_parameter_compares_provider_values();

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
    ELSE CAST("c"."EnumAsString" AS INTEGER)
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
    ELSE CAST("c"."EnumAsString" AS INTEGER)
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
    ELSE CAST("c"."NullableEnumAsString" AS INTEGER)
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
    ELSE CAST("c"."EnumAsString" AS INTEGER)
END = (
    SELECT MAX(CASE "c0"."EnumAsString"
        WHEN 'Zulu' THEN 0
        WHEN 'Alpha' THEN 1
        WHEN 'Mike' THEN 2
        WHEN 'Bravo' THEN 10
        ELSE CAST("c0"."EnumAsString" AS INTEGER)
    END)
    FROM "ConvertedValuesEntity" AS "c0")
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

    public override async Task Where_int_as_string_equal_to_parameter_compares_provider_values()
    {
        await base.Where_int_as_string_equal_to_parameter_compares_provider_values();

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

    public override async Task OrderBy_DateTimeOffset_as_string()
    {
        // SQLite holds a DateTimeOffset as text itself and has no form of it that sorts by the instant, so the text is
        // ordered, as it was before converters described their provider values.
        await AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.DateTimeOffsetAsString).Select(e => e.Id));

        Assert.Single(Fixture.ListLoggerFactory.Log, l => l.Id == CoreEventId.ProviderValueUsedInQueryWarning);

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY "c"."DateTimeOffsetAsString"
""");
    }

    public override async Task Where_DateTimeOffset_as_string_greater_than_parameter()
    {
        var value = new DateTimeOffset(2020, 1, 1, 12, 15, 0, TimeSpan.Zero);

        // The text is compared: 13:00+05:00 is after 12:15+00:00 as text and before it as an instant, and the other way
        // around for 11:00-03:00 and 10:00-08:00.
        await AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => e.DateTimeOffsetAsString > value).Select(e => e.Id),
            ss => ss.Set<ConvertedValuesEntity>().Where(e => e.DateTimeOffsetAsString.DateTime > value.DateTime).Select(e => e.Id));

        Assert.Single(Fixture.ListLoggerFactory.Log, l => l.Id == CoreEventId.ProviderValueUsedInQueryWarning);

        AssertSql(
            """
@value='2020-01-01 12:15:00+00:00' (Nullable = false) (Size = 25)

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."DateTimeOffsetAsString" > @value
""");
    }

    public override async Task OrderBy_bool_as_string()
    {
        await base.OrderBy_bool_as_string();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY CASE
    WHEN "c"."BoolAsString" LIKE 'A%' OR "c"."BoolAsString" LIKE 'a%' THEN 1
    ELSE 0
END, "c"."Id"
""");
    }

    public override async Task OrderBy_DateTime_as_ticks_orders_provider_values()
    {
        await base.OrderBy_DateTime_as_ticks_orders_provider_values();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY "c"."DateTimeAsTicks"
""");
    }

    public override async Task OrderBy_value_converted_by_default_orders_provider_values()
    {
        await base.OrderBy_value_converted_by_default_orders_provider_values();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY "c"."Address"
""");
    }

    public override async Task OrderBy_DateTime_as_binary_orders_provider_values()
    {
        await base.OrderBy_DateTime_as_binary_orders_provider_values();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY "c"."DateTimeAsBinary"
""");
    }

    public override async Task Where_DateTime_as_binary_less_than_parameter_compares_provider_values()
    {
        await base.Where_DateTime_as_binary_less_than_parameter_compares_provider_values();

        AssertSql(
            """
@value='638396640000000000'

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."DateTimeAsBinary" < @value
""");
    }

    public override async Task Max_DateTime_as_binary_takes_the_greatest_provider_value()
    {
        await base.Max_DateTime_as_binary_takes_the_greatest_provider_value();

        AssertSql(
            """
SELECT MAX("c"."DateTimeAsBinary")
FROM "ConvertedValuesEntity" AS "c"
GROUP BY "c"."Group"
""");
    }

    public override async Task Where_decimal_as_string_equal_to_parameter_of_another_scale()
    {
        await base.Where_decimal_as_string_equal_to_parameter_of_another_scale();

        AssertSql(
            """
@value='10'

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."DecimalAsString" COLLATE "EF_DECIMAL" = @value
""");
    }

    public override async Task Where_decimal_as_string_not_equal_to_constant()
    {
        await base.Where_decimal_as_string_not_equal_to_constant();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."DecimalAsString" COLLATE "EF_DECIMAL" <> '10.0'
""");
    }

    public override async Task Where_decimal_as_string_Equals_parameter()
    {
        await base.Where_decimal_as_string_Equals_parameter();

        AssertSql(
            """
@value='10'

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."DecimalAsString" COLLATE "EF_DECIMAL" = @value
""");
    }

    public override async Task Where_decimal_as_string_static_Equals_parameter()
    {
        await base.Where_decimal_as_string_static_Equals_parameter();

        AssertSql(
            """
@value='10'

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."DecimalAsString" COLLATE "EF_DECIMAL" = @value
""");
    }

    public override async Task Where_decimal_as_string_equal_to_decimal_as_string_column()
    {
        await base.Where_decimal_as_string_equal_to_decimal_as_string_column();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."DecimalAsString" COLLATE "EF_DECIMAL" = "c"."OtherDecimalAsString" COLLATE "EF_DECIMAL"
""");
    }

    public override async Task Contains_decimal_as_string_in_inline_values()
    {
        await base.Contains_decimal_as_string_in_inline_values();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."DecimalAsString" COLLATE "EF_DECIMAL" IN ('10.0', '2.125')
""");
    }

    public override async Task Contains_decimal_as_string_in_parameter_values()
    {
        await base.Contains_decimal_as_string_in_parameter_values();

        AssertSql(
            """
@values1='10'
@values2='2.1250'

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."DecimalAsString" COLLATE "EF_DECIMAL" IN (@values1, @values2)
""");
    }

    public override async Task Contains_enum_as_string_columns_in_inline_values_of_unconverted_enum()
    {
        await base.Contains_enum_as_string_columns_in_inline_values_of_unconverted_enum();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."UnconvertedEnum" IN (
    SELECT CASE "v"."Value"
        WHEN 'Zulu' THEN 0
        WHEN 'Alpha' THEN 1
        WHEN 'Mike' THEN 2
        WHEN 'Bravo' THEN 10
        ELSE CAST("v"."Value" AS INTEGER)
    END
    FROM (SELECT "c"."EnumAsString" AS "Value" UNION ALL VALUES ("c"."OtherEnumAsString")) AS "v"
)
""");
    }

    public override async Task Contains_enum_as_string_in_inline_values_of_unconverted_enum_columns()
    {
        await base.Contains_enum_as_string_in_inline_values_of_unconverted_enum_columns();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE CASE "c"."EnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
    ELSE CAST("c"."EnumAsString" AS INTEGER)
END IN ("c"."UnconvertedEnum", 1)
""");
    }

    public override async Task Contains_enum_as_string_in_inline_values_of_enum_as_string_columns()
    {
        await base.Contains_enum_as_string_in_inline_values_of_enum_as_string_columns();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."EnumAsString" IN ("c"."OtherEnumAsString", "c"."EnumWithUnnamedValuesAsString")
""");
    }

    public override async Task Contains_decimal_without_format_in_inline_values_with_decimal_as_string_column_compares_provider_values()
    {
        await base.Contains_decimal_without_format_in_inline_values_with_decimal_as_string_column_compares_provider_values();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."DecimalWithoutFormat" IN ("c"."OtherDecimalAsString", '2.125')
""");
    }

    public override async Task Contains_decimal_as_string_in_subquery()
    {
        await base.Contains_decimal_as_string_in_subquery();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."DecimalAsString" COLLATE "EF_DECIMAL" IN (
    SELECT "c0"."DecimalAsString" COLLATE "EF_DECIMAL"
    FROM "ConvertedValuesEntity" AS "c0"
    WHERE "c0"."Id" <> "c"."Id"
)
""");
    }

    public override async Task GroupBy_decimal_as_string()
    {
        await base.GroupBy_decimal_as_string();

        AssertSql(
            """
SELECT COUNT(*)
FROM (
    SELECT "c"."DecimalAsString" COLLATE "EF_DECIMAL" AS "Key"
    FROM "ConvertedValuesEntity" AS "c"
) AS "c0"
GROUP BY "c0"."Key"
""");
    }

    public override async Task GroupBy_composite_key_with_decimal_as_string()
    {
        await base.GroupBy_composite_key_with_decimal_as_string();

        AssertSql(
            """
SELECT COUNT(*)
FROM (
    SELECT "c"."BoolAsString", "c"."DecimalAsString" COLLATE "EF_DECIMAL" AS "DecimalAsString0"
    FROM "ConvertedValuesEntity" AS "c"
) AS "c0"
GROUP BY "c0"."BoolAsString", "c0"."DecimalAsString0"
""");
    }

    public override async Task Distinct_decimal_as_string()
    {
        await base.Distinct_decimal_as_string();

        AssertSql(
            """
SELECT DISTINCT "c"."DecimalAsString" COLLATE "EF_DECIMAL"
FROM "ConvertedValuesEntity" AS "c"
""");
    }

    public override async Task Union_decimal_as_string()
    {
        await base.Union_decimal_as_string();

        AssertSql(
            """
SELECT "c"."DecimalAsString" COLLATE "EF_DECIMAL" AS "c"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."Group" = 1
UNION
SELECT "c0"."DecimalAsString" COLLATE "EF_DECIMAL" AS "c"
FROM "ConvertedValuesEntity" AS "c0"
WHERE "c0"."Group" = 2
""");
    }

    public override async Task Concat_decimal_as_string_keeps_provider_values()
    {
        await base.Concat_decimal_as_string_keeps_provider_values();

        AssertSql(
            """
SELECT "c"."DecimalAsString"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."Group" = 1
UNION ALL
SELECT "c0"."DecimalAsString"
FROM "ConvertedValuesEntity" AS "c0"
WHERE "c0"."Group" = 2
""");
    }

    public override async Task Union_enum_as_string_keeps_provider_values()
    {
        await base.Union_enum_as_string_keeps_provider_values();

        AssertSql(
            """
SELECT "c"."EnumAsString"
FROM "ConvertedValuesEntity" AS "c"
UNION
SELECT "c0"."OtherEnumAsString" AS "EnumAsString"
FROM "ConvertedValuesEntity" AS "c0"
""");
    }

    public override async Task Concat_enum_as_string_and_unconverted_enum()
    {
        await base.Concat_enum_as_string_and_unconverted_enum();

        AssertSql(
            """
SELECT CASE "c"."EnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
    ELSE CAST("c"."EnumAsString" AS INTEGER)
END AS "c"
FROM "ConvertedValuesEntity" AS "c"
UNION ALL
SELECT "c0"."UnconvertedEnum" AS "c"
FROM "ConvertedValuesEntity" AS "c0"
""");
    }

    public override async Task Where_decimal_as_string_key_equal_to_parameter_compares_provider_values()
    {
        await base.Where_decimal_as_string_key_equal_to_parameter_compares_provider_values();

        AssertSql(
            """
@value='2.5' (Nullable = false) (Size = 3)

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."DecimalKeyAsString" = @value
""");
    }

    public override async Task Where_enum_as_string_Equals_parameter_compares_provider_values()
    {
        await base.Where_enum_as_string_Equals_parameter_compares_provider_values();

        AssertSql(
            """
@value='Alpha' (Nullable = false) (Size = 5)

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."EnumAsString" = @value
""");
    }

    public override async Task GroupBy_enum_as_string_groups_provider_values()
    {
        await base.GroupBy_enum_as_string_groups_provider_values();

        AssertSql(
            """
SELECT COUNT(*)
FROM "ConvertedValuesEntity" AS "c"
GROUP BY "c"."EnumAsString"
""");
    }

    public override async Task Where_DateTime_as_binary_equal_to_parameter_compares_provider_values()
    {
        await base.Where_DateTime_as_binary_equal_to_parameter_compares_provider_values();

        AssertSql(
            """
@value='637819671670000000'

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."DateTimeAsBinary" = @value
""");
    }

    public override async Task GroupBy_DateTime_as_binary_groups_provider_values()
    {
        await base.GroupBy_DateTime_as_binary_groups_provider_values();

        AssertSql(
            """
SELECT COUNT(*)
FROM "ConvertedValuesEntity" AS "c"
GROUP BY "c"."DateTimeAsBinary"
""");
    }

    public override async Task Where_value_without_preserved_equality_or_format_equal_to_parameter_compares_provider_values()
    {
        await base.Where_value_without_preserved_equality_or_format_equal_to_parameter_compares_provider_values();

        AssertSql(
            """
@value='10' (Nullable = false) (Size = 2)

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."DecimalWithoutFormat" = @value
""");
    }

    public override async Task GroupBy_value_without_preserved_equality_or_format_groups_provider_values()
    {
        await base.GroupBy_value_without_preserved_equality_or_format_groups_provider_values();

        AssertSql(
            """
SELECT COUNT(*)
FROM "ConvertedValuesEntity" AS "c"
GROUP BY "c"."DecimalWithoutFormat"
""");
    }

    public override async Task Where_enum_as_string_less_than_or_equal_constant()
    {
        await base.Where_enum_as_string_less_than_or_equal_constant();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."EnumAsString" IN ('Zulu', 'Alpha', 'Mike')
""");
    }

    public override async Task Where_enum_as_string_greater_than_greatest_constant()
    {
        await base.Where_enum_as_string_greater_than_greatest_constant();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE 0
""");
    }

    public override async Task Where_enum_as_string_between_two_parameters()
    {
        await base.Where_enum_as_string_between_two_parameters();

        AssertSql(
            """
@low_ge1='Alpha' (Size = 5)
@low_ge2='Mike' (Size = 4)
@low_ge3='Bravo' (Size = 5)
@high_lt1='Zulu' (Size = 4)
@high_lt2='Alpha' (Size = 5)
@high_lt3='Mike' (Size = 4)

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."EnumAsString" IN (@low_ge1, @low_ge2, @low_ge3) AND "c"."EnumAsString" IN (@high_lt1, @high_lt2, @high_lt3)
""");
    }

    public override async Task Where_enum_as_string_greater_than_computed_parameter()
    {
        await base.Where_enum_as_string_greater_than_computed_parameter();

        AssertSql(
            """
@p_gt1='Alpha' (Size = 5)
@p_gt2='Mike' (Size = 4)
@p_gt3='Bravo' (Size = 5)

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."EnumAsString" IN (@p_gt1, @p_gt2, @p_gt3)
""");
    }

    public override async Task Where_nullable_enum_as_string_greater_than_parameter()
    {
        await base.Where_nullable_enum_as_string_greater_than_parameter();

        AssertSql(
            """
@value_gt1='Alpha' (Size = 5)
@value_gt2='Mike' (Size = 4)
@value_gt3='Bravo' (Size = 5)

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."NullableEnumAsString" IN (@value_gt1, @value_gt2, @value_gt3)
""");
    }

    public override async Task Where_nullable_enum_as_string_greater_than_null_parameter()
    {
        await base.Where_nullable_enum_as_string_greater_than_null_parameter();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE 0
""");
    }

    public override async Task Where_enum_as_string_greater_than_parameter_executed_twice()
    {
        await base.Where_enum_as_string_greater_than_parameter_executed_twice();

        AssertSql(
            """
@value_gt1='Mike' (Size = 4)
@value_gt2='Bravo' (Size = 5)

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."EnumAsString" IN (@value_gt1, @value_gt2)
ORDER BY "c"."Id"
""",
            //
            """
@value_gt1='Bravo' (Size = 5)

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."EnumAsString" = @value_gt1
ORDER BY "c"."Id"
""");
    }

    public override async Task Where_DateTime_as_ticks_less_than_UtcNow()
    {
        await base.Where_DateTime_as_ticks_less_than_UtcNow();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."DateTimeAsTicks" < (CAST(strftime('%s', rtrim(rtrim(strftime('%Y-%m-%d %H:%M:%f', 'now'), '0'), '.')) AS INTEGER) + 62135596800) * 10000000 + CAST(substr(substr(rtrim(rtrim(strftime('%Y-%m-%d %H:%M:%f', 'now'), '0'), '.'), 21) || '0000000', 1, 7) AS INTEGER)
""");
    }

    public override async Task Where_DateTime_as_ticks_less_than_UtcNow_with_offset()
    {
        await base.Where_DateTime_as_ticks_less_than_UtcNow_with_offset();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."DateTimeAsTicks" < (CAST(strftime('%s', rtrim(rtrim(strftime('%Y-%m-%d %H:%M:%f', 'now', CAST(-30.0 AS TEXT) || ' days'), '0'), '.')) AS INTEGER) + 62135596800) * 10000000 + CAST(substr(substr(rtrim(rtrim(strftime('%Y-%m-%d %H:%M:%f', 'now', CAST(-30.0 AS TEXT) || ' days'), '0'), '.'), 21) || '0000000', 1, 7) AS INTEGER)
""");
    }

    public override async Task Where_DateTime_as_ticks_less_than_unconverted_column()
    {
        await base.Where_DateTime_as_ticks_less_than_unconverted_column();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."DateTimeAsTicks" < (CAST(strftime('%s', "c"."UnconvertedDateTime") AS INTEGER) + 62135596800) * 10000000 + CAST(substr(substr("c"."UnconvertedDateTime", 21) || '0000000', 1, 7) AS INTEGER)
""");
    }

    public override async Task Where_unconverted_column_equal_to_DateTime_as_ticks()
    {
        await base.Where_unconverted_column_equal_to_DateTime_as_ticks();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE (CAST(strftime('%s', "c"."UnconvertedDateTime") AS INTEGER) + 62135596800) * 10000000 + CAST(substr(substr("c"."UnconvertedDateTime", 21) || '0000000', 1, 7) AS INTEGER) = "c"."DateTimeAsTicks"
""");
    }

    public override async Task Contains_DateTime_as_ticks_in_unconverted_subquery()
    {
        await base.Contains_DateTime_as_ticks_in_unconverted_subquery();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."DateTimeAsTicks" IN (
    SELECT (CAST(strftime('%s', "c0"."UnconvertedDateTime") AS INTEGER) + 62135596800) * 10000000 + CAST(substr(substr("c0"."UnconvertedDateTime", 21) || '0000000', 1, 7) AS INTEGER)
    FROM "ConvertedValuesEntity" AS "c0"
)
""");
    }

    public override async Task Where_DateTime_as_ticks_less_than_parameter_compares_provider_values()
    {
        await base.Where_DateTime_as_ticks_less_than_parameter_compares_provider_values();

        AssertSql(
            """
@value='637765920000000000'

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."DateTimeAsTicks" < @value
""");
    }

    public override async Task Where_int_as_string_equal_to_computed_value()
    {
        await base.Where_int_as_string_equal_to_computed_value();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE CAST("c"."IntAsString" AS INTEGER) = "c"."Id" + 8
""");
    }

    public override async Task Where_enum_as_string_equal_to_computed_value()
    {
        await base.Where_enum_as_string_equal_to_computed_value();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE CASE "c"."EnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
    ELSE CAST("c"."EnumAsString" AS INTEGER)
END = "c"."Id" - 1
""");
    }

    public override void Where_DateTime_as_binary_equal_to_unconverted_column_logs_a_warning()
    {
        base.Where_DateTime_as_binary_equal_to_unconverted_column_logs_a_warning();

        AssertTranslatedSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."DateTimeAsBinary" = "c"."UnconvertedDateTime"
""");
    }

    public override async Task Converting_a_provider_value_is_logged_as_information()
    {
        await base.Converting_a_provider_value_is_logged_as_information();

        AssertSql(
            """
@p='2'

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY CASE "c"."EnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
    ELSE CAST("c"."EnumAsString" AS INTEGER)
END, "c"."Id"
LIMIT -1 OFFSET @p
""");
    }

    public override async Task Comparing_a_provider_value_through_a_value_list_logs_no_warning()
    {
        await base.Comparing_a_provider_value_through_a_value_list_logs_no_warning();

        AssertSql(
            """
@value_gt1='Alpha' (Size = 5)
@value_gt2='Mike' (Size = 4)
@value_gt3='Bravo' (Size = 5)

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."EnumAsString" IN (@value_gt1, @value_gt2, @value_gt3) AND "c"."Id" > 1
""");
    }

    public override async Task Where_enum_as_string_compared_with_one_parameter_in_query_and_subquery()
    {
        await base.Where_enum_as_string_compared_with_one_parameter_in_query_and_subquery();

        AssertSql(
            """
@value_gt1='Mike' (Size = 4)
@value_gt2='Bravo' (Size = 5)
@value_lt1='Zulu' (Size = 4)

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."EnumAsString" IN (@value_gt1, @value_gt2) AND EXISTS (
    SELECT 1
    FROM "ConvertedValuesEntity" AS "c0"
    WHERE "c0"."Group" = "c"."Group" AND "c0"."EnumAsString" = @value_lt1)
""");
    }

    public override async Task Where_enum_as_string_compared_with_one_parameter_twice()
    {
        await base.Where_enum_as_string_compared_with_one_parameter_twice();

        AssertSql(
            """
@value_gt1='Mike' (Size = 4)
@value_gt2='Bravo' (Size = 5)
@value_le1='Zulu' (Size = 4)
@value_le2='Alpha' (Size = 5)

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."EnumAsString" IN (@value_gt1, @value_gt2) AND "c"."OtherEnumAsString" IN (@value_le1, @value_le2)
""");
    }

    public override async Task Where_constant_less_than_enum_as_string()
    {
        await base.Where_constant_less_than_enum_as_string();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."EnumAsString" IN ('Mike', 'Bravo')
""");
    }

    public override async Task Where_parameter_greater_than_enum_as_string()
    {
        await base.Where_parameter_greater_than_enum_as_string();

        AssertSql(
            """
@value_lt1='Zulu' (Size = 4)
@value_lt2='Alpha' (Size = 5)

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."EnumAsString" IN (@value_lt1, @value_lt2)
""");
    }

    public override async Task Where_parameter_greater_than_or_equal_enum_as_string()
    {
        await base.Where_parameter_greater_than_or_equal_enum_as_string();

        AssertSql(
            """
@value_le1='Zulu' (Size = 4)
@value_le2='Alpha' (Size = 5)
@value_le3='Mike' (Size = 4)

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."EnumAsString" IN (@value_le1, @value_le2, @value_le3)
""");
    }

    public override async Task Where_not_nullable_enum_as_string_greater_than_parameter()
    {
        await base.Where_not_nullable_enum_as_string_greater_than_parameter();

        AssertSql(
            """
@value_gt1='Alpha' (Size = 5)
@value_gt2='Mike' (Size = 4)
@value_gt3='Bravo' (Size = 5)

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."NullableEnumAsString" NOT IN (@value_gt1, @value_gt2, @value_gt3) OR "c"."NullableEnumAsString" IS NULL
""");
    }

    public override async Task Where_not_decimal_as_string_Equals_parameter()
    {
        await base.Where_not_decimal_as_string_Equals_parameter();

        AssertSql(
            """
@value='10'

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."DecimalAsString" COLLATE "EF_DECIMAL" <> @value
""");
    }

    public override async Task Where_int_as_string_CompareTo_constant()
    {
        await base.Where_int_as_string_CompareTo_constant();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE CAST("c"."IntAsString" AS INTEGER) > 9
""");
    }

    public override async Task Where_decimal_as_string_CompareTo_parameter()
    {
        await base.Where_decimal_as_string_CompareTo_parameter();

        AssertSql(
            """
@value='10.000'

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."DecimalAsString" COLLATE "EF_DECIMAL" = @value
""");
    }

    public override async Task Where_enum_as_string_CompareTo_parameter()
    {
        await base.Where_enum_as_string_CompareTo_parameter();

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
    ELSE CAST("c"."EnumAsString" AS INTEGER)
END > @value
""");
    }

    public override async Task Where_flags_enum_as_string_CompareTo_parameter_is_not_translated()
    {
        await base.Where_flags_enum_as_string_CompareTo_parameter_is_not_translated();

        AssertSql();
    }

    public override async Task Where_decimal_as_string_static_Compare_parameter()
    {
        await base.Where_decimal_as_string_static_Compare_parameter();

        AssertSql(
            """
@value='9.5'

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."DecimalAsString" COLLATE "EF_DECIMAL" > @value
""");
    }

    public override void GroupBy_First_ordered_by_enum_as_string()
    {
        base.GroupBy_First_ordered_by_enum_as_string();

        AssertSql(
            """
SELECT "c0"."Id", "c0"."Address", "c0"."AddressAsBytes", "c0"."AddressWithPlainConverter", "c0"."AliasedEnumAsString", "c0"."AmountAsCents", "c0"."BoolAsNeinJa", "c0"."BoolAsSevenAndThree", "c0"."BoolAsString", "c0"."BoolAsYN", "c0"."ByteEnumAsString", "c0"."DateOnlyAsString", "c0"."DateTimeAsBinary", "c0"."DateTimeAsTicks", "c0"."DateTimeOffsetAsBinary", "c0"."DateTimeOffsetAsString", "c0"."DecimalAsString", "c0"."DecimalAsStringPrecisionOnly", "c0"."DecimalAsStringWithoutPrecision", "c0"."DecimalKeyAsString", "c0"."DecimalWithoutFormat", "c0"."DoubleAsString", "c0"."EnumAsLong", "c0"."EnumAsNonUnicodeString", "c0"."EnumAsString", "c0"."EnumWithNoNamesAsString", "c0"."EnumWithUnnamedValuesAsString", "c0"."FlagsEnumAsString", "c0"."Group", "c0"."GuidAsBytes", "c0"."GuidAsString", "c0"."IntAsLong", "c0"."IntAsString", "c0"."Level", "c0"."LongAsString", "c0"."NullableBoolAsInt", "c0"."NullableDecimalAsString", "c0"."NullableEnumAsString", "c0"."OtherDecimalAsString", "c0"."OtherEnumAsString", "c0"."OtherLevel", "c0"."OtherPrefixedText", "c0"."PlainText", "c0"."PrefixedText", "c0"."SecondEnumAsString", "c0"."TimeOnlyAsTicks", "c0"."TimeSpanAsTicks", "c0"."UlongEnumAsString", "c0"."UnconvertedDateTime", "c0"."UnconvertedEnum", "c0"."UnconvertedTimeSpan", "c0"."UndeclaredIntAsString", "c0"."Details_Amount", "c0"."Details_Status", "c0"."c", "c0"."c0"
FROM (
    SELECT "c"."Id", "c"."Address", "c"."AddressAsBytes", "c"."AddressWithPlainConverter", "c"."AliasedEnumAsString", "c"."AmountAsCents", "c"."BoolAsNeinJa", "c"."BoolAsSevenAndThree", "c"."BoolAsString", "c"."BoolAsYN", "c"."ByteEnumAsString", "c"."DateOnlyAsString", "c"."DateTimeAsBinary", "c"."DateTimeAsTicks", "c"."DateTimeOffsetAsBinary", "c"."DateTimeOffsetAsString", "c"."DecimalAsString", "c"."DecimalAsStringPrecisionOnly", "c"."DecimalAsStringWithoutPrecision", "c"."DecimalKeyAsString", "c"."DecimalWithoutFormat", "c"."DoubleAsString", "c"."EnumAsLong", "c"."EnumAsNonUnicodeString", "c"."EnumAsString", "c"."EnumWithNoNamesAsString", "c"."EnumWithUnnamedValuesAsString", "c"."FlagsEnumAsString", "c"."Group", "c"."GuidAsBytes", "c"."GuidAsString", "c"."IntAsLong", "c"."IntAsString", "c"."Level", "c"."LongAsString", "c"."NullableBoolAsInt", "c"."NullableDecimalAsString", "c"."NullableEnumAsString", "c"."OtherDecimalAsString", "c"."OtherEnumAsString", "c"."OtherLevel", "c"."OtherPrefixedText", "c"."PlainText", "c"."PrefixedText", "c"."SecondEnumAsString", "c"."TimeOnlyAsTicks", "c"."TimeSpanAsTicks", "c"."UlongEnumAsString", "c"."UnconvertedDateTime", "c"."UnconvertedEnum", "c"."UnconvertedTimeSpan", "c"."UndeclaredIntAsString", "c"."Details_Amount", "c"."Details_Status", "c"."JsonDetails" AS "c", "c"."JsonItems" AS "c0", ROW_NUMBER() OVER(PARTITION BY "c"."Group" ORDER BY CASE "c"."EnumAsString"
        WHEN 'Zulu' THEN 0
        WHEN 'Alpha' THEN 1
        WHEN 'Mike' THEN 2
        WHEN 'Bravo' THEN 10
        ELSE CAST("c"."EnumAsString" AS INTEGER)
    END) AS "row"
    FROM "ConvertedValuesEntity" AS "c"
) AS "c0"
WHERE "c0"."row" <= 1
""");
    }

    public override void GroupBy_MaxBy_enum_as_string()
    {
        base.GroupBy_MaxBy_enum_as_string();

        AssertSql(
            """
SELECT "c0"."Id", "c0"."Address", "c0"."AddressAsBytes", "c0"."AddressWithPlainConverter", "c0"."AliasedEnumAsString", "c0"."AmountAsCents", "c0"."BoolAsNeinJa", "c0"."BoolAsSevenAndThree", "c0"."BoolAsString", "c0"."BoolAsYN", "c0"."ByteEnumAsString", "c0"."DateOnlyAsString", "c0"."DateTimeAsBinary", "c0"."DateTimeAsTicks", "c0"."DateTimeOffsetAsBinary", "c0"."DateTimeOffsetAsString", "c0"."DecimalAsString", "c0"."DecimalAsStringPrecisionOnly", "c0"."DecimalAsStringWithoutPrecision", "c0"."DecimalKeyAsString", "c0"."DecimalWithoutFormat", "c0"."DoubleAsString", "c0"."EnumAsLong", "c0"."EnumAsNonUnicodeString", "c0"."EnumAsString", "c0"."EnumWithNoNamesAsString", "c0"."EnumWithUnnamedValuesAsString", "c0"."FlagsEnumAsString", "c0"."Group", "c0"."GuidAsBytes", "c0"."GuidAsString", "c0"."IntAsLong", "c0"."IntAsString", "c0"."Level", "c0"."LongAsString", "c0"."NullableBoolAsInt", "c0"."NullableDecimalAsString", "c0"."NullableEnumAsString", "c0"."OtherDecimalAsString", "c0"."OtherEnumAsString", "c0"."OtherLevel", "c0"."OtherPrefixedText", "c0"."PlainText", "c0"."PrefixedText", "c0"."SecondEnumAsString", "c0"."TimeOnlyAsTicks", "c0"."TimeSpanAsTicks", "c0"."UlongEnumAsString", "c0"."UnconvertedDateTime", "c0"."UnconvertedEnum", "c0"."UnconvertedTimeSpan", "c0"."UndeclaredIntAsString", "c0"."Details_Amount", "c0"."Details_Status", "c0"."c", "c0"."c0"
FROM (
    SELECT "c"."Id", "c"."Address", "c"."AddressAsBytes", "c"."AddressWithPlainConverter", "c"."AliasedEnumAsString", "c"."AmountAsCents", "c"."BoolAsNeinJa", "c"."BoolAsSevenAndThree", "c"."BoolAsString", "c"."BoolAsYN", "c"."ByteEnumAsString", "c"."DateOnlyAsString", "c"."DateTimeAsBinary", "c"."DateTimeAsTicks", "c"."DateTimeOffsetAsBinary", "c"."DateTimeOffsetAsString", "c"."DecimalAsString", "c"."DecimalAsStringPrecisionOnly", "c"."DecimalAsStringWithoutPrecision", "c"."DecimalKeyAsString", "c"."DecimalWithoutFormat", "c"."DoubleAsString", "c"."EnumAsLong", "c"."EnumAsNonUnicodeString", "c"."EnumAsString", "c"."EnumWithNoNamesAsString", "c"."EnumWithUnnamedValuesAsString", "c"."FlagsEnumAsString", "c"."Group", "c"."GuidAsBytes", "c"."GuidAsString", "c"."IntAsLong", "c"."IntAsString", "c"."Level", "c"."LongAsString", "c"."NullableBoolAsInt", "c"."NullableDecimalAsString", "c"."NullableEnumAsString", "c"."OtherDecimalAsString", "c"."OtherEnumAsString", "c"."OtherLevel", "c"."OtherPrefixedText", "c"."PlainText", "c"."PrefixedText", "c"."SecondEnumAsString", "c"."TimeOnlyAsTicks", "c"."TimeSpanAsTicks", "c"."UlongEnumAsString", "c"."UnconvertedDateTime", "c"."UnconvertedEnum", "c"."UnconvertedTimeSpan", "c"."UndeclaredIntAsString", "c"."Details_Amount", "c"."Details_Status", "c"."JsonDetails" AS "c", "c"."JsonItems" AS "c0", ROW_NUMBER() OVER(PARTITION BY "c"."Group" ORDER BY CASE "c"."EnumAsString"
        WHEN 'Zulu' THEN 0
        WHEN 'Alpha' THEN 1
        WHEN 'Mike' THEN 2
        WHEN 'Bravo' THEN 10
        ELSE CAST("c"."EnumAsString" AS INTEGER)
    END DESC) AS "row"
    FROM "ConvertedValuesEntity" AS "c"
) AS "c0"
WHERE "c0"."row" <= 1
""");
    }

    public override async Task Where_double_as_string_not_equal_to_constant_with_NaN()
    {
        await base.Where_double_as_string_not_equal_to_constant_with_NaN();

        AssertSql(
            """
@p0='{"Amount":"1","Status":"Zulu"}' (Nullable = false) (Size = 30)
@p1='[{"Amount":"1","Status":"Zulu"},{"Amount":"1","Status":"Zulu"}]' (Nullable = false) (Size = 63)
@p2='7'
@p3='10.0.1.2' (Size = 8)
@p4='0x0A000102' (Size = 4)
@p5='10.0.1.2' (Size = 8)
@p6='Beta' (Nullable = false) (Size = 4)
@p7='875'
@p8='ja' (Nullable = false) (Size = 2)
@p9='7'
@p10='Active' (Nullable = false) (Size = 6)
@p11='Y' (Nullable = false) (Size = 1)
@p12='Low' (Nullable = false) (Size = 3)
@p13='2023-08-01' (Nullable = false) (Size = 10)
@p14='630877431670000000'
@p15='630877431678641969'
@p16='1304853774336000420'
@p17='2020-01-01 13:00:00+01:00' (Nullable = false) (Size = 25)
@p18='1' (Nullable = false) (Size = 1)
@p19='1' (Nullable = false) (Size = 1)
@p20='1' (Nullable = false) (Size = 1)
@p21='7.5' (Nullable = false) (Size = 3)
@p22='1' (Nullable = false) (Size = 1)
@p23='NaN' (Nullable = false) (Size = 3)
@p24='0'
@p25='Zulu' (Nullable = false) (Size = 4)
@p26='Zulu' (Nullable = false) (Size = 4)
@p27='1' (Nullable = false) (Size = 1)
@p28='Zulu' (Nullable = false) (Size = 4)
@p29='Write, Read' (Nullable = false) (Size = 11)
@p30='2'
@p31='0x07000000000000000000000000000000' (Nullable = false) (Size = 16)
@p32='00000007-0000-0000-0000-000000000000' (Nullable = false) (Size = 36)
@p33='1'
@p34='1' (Nullable = false) (Size = 1)
@p35='High' (Nullable = false) (Size = 4)
@p36='21' (Nullable = false) (Size = 2)
@p37='1' (Nullable = true)
@p38='1' (Size = 1)
@p39=NULL
@p40='2' (Nullable = false) (Size = 1)
@p41='Zulu' (Nullable = false) (Size = 4)
@p42='High' (Nullable = false) (Size = 4)
@p43='x:T1' (Size = 4)
@p44='T7' (Size = 2)
@p45='x:T7' (Size = 4)
@p46='One' (Nullable = false) (Size = 3)
@p47='198000000000'
@p48='4200000000'
@p49='Apple' (Nullable = false) (Size = 5)
@p50='2000-03-04T05:06:07.8641970' (DbType = DateTime)
@p51='0'
@p52='00:00:00'
@p53='1' (Nullable = false) (Size = 1)
@p54='1' (Size = 1)
@p55='Zulu' (Size = 4)

INSERT INTO "ConvertedValuesEntity" ("JsonDetails", "JsonItems", "Id", "Address", "AddressAsBytes", "AddressWithPlainConverter", "AliasedEnumAsString", "AmountAsCents", "BoolAsNeinJa", "BoolAsSevenAndThree", "BoolAsString", "BoolAsYN", "ByteEnumAsString", "DateOnlyAsString", "DateTimeAsBinary", "DateTimeAsTicks", "DateTimeOffsetAsBinary", "DateTimeOffsetAsString", "DecimalAsString", "DecimalAsStringPrecisionOnly", "DecimalAsStringWithoutPrecision", "DecimalKeyAsString", "DecimalWithoutFormat", "DoubleAsString", "EnumAsLong", "EnumAsNonUnicodeString", "EnumAsString", "EnumWithNoNamesAsString", "EnumWithUnnamedValuesAsString", "FlagsEnumAsString", "Group", "GuidAsBytes", "GuidAsString", "IntAsLong", "IntAsString", "Level", "LongAsString", "NullableBoolAsInt", "NullableDecimalAsString", "NullableEnumAsString", "OtherDecimalAsString", "OtherEnumAsString", "OtherLevel", "OtherPrefixedText", "PlainText", "PrefixedText", "SecondEnumAsString", "TimeOnlyAsTicks", "TimeSpanAsTicks", "UlongEnumAsString", "UnconvertedDateTime", "UnconvertedEnum", "UnconvertedTimeSpan", "UndeclaredIntAsString", "Details_Amount", "Details_Status")
VALUES (@p0, @p1, @p2, @p3, @p4, @p5, @p6, @p7, @p8, @p9, @p10, @p11, @p12, @p13, @p14, @p15, @p16, @p17, @p18, @p19, @p20, @p21, @p22, @p23, @p24, @p25, @p26, @p27, @p28, @p29, @p30, @p31, @p32, @p33, @p34, @p35, @p36, @p37, @p38, @p39, @p40, @p41, @p42, @p43, @p44, @p45, @p46, @p47, @p48, @p49, @p50, @p51, @p52, @p53, @p54, @p55);
""",
            //
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."DoubleAsString" <> '9'
ORDER BY "c"."Id"
""");
    }

    public override async Task Where_byte_enum_as_string_less_than_number_out_of_its_range()
    {
        await base.Where_byte_enum_as_string_less_than_number_out_of_its_range();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."ByteEnumAsString" IN ('Low', 'High')
""");
    }

    public override async Task Where_byte_enum_as_string_greater_than_parameter_as_number()
    {
        await base.Where_byte_enum_as_string_greater_than_parameter_as_number();

        AssertSql(
            """
@value_gt1='High' (Size = 4)

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."ByteEnumAsString" = @value_gt1
""");
    }

    public override void Distinct_decimal_as_string_then_collection()
    {
        base.Distinct_decimal_as_string_then_collection();

        AssertSql(
            """
SELECT "c0"."DecimalAsString", "c0"."Group", "c1"."Id"
FROM (
    SELECT DISTINCT "c"."DecimalAsString" COLLATE "EF_DECIMAL" AS "DecimalAsString", "c"."Group"
    FROM "ConvertedValuesEntity" AS "c"
) AS "c0"
LEFT JOIN "ConvertedValuesEntity" AS "c1" ON "c0"."Group" = "c1"."Group"
ORDER BY "c0"."DecimalAsString", "c0"."Group"
""");
    }

    public override void GroupBy_decimal_as_string_then_collection()
    {
        // The collection is correlated by a comparison of converted values, which is not a join on columns.
        Assert.Equal(
            SqliteStrings.ApplyNotSupported,
            Assert.Throws<InvalidOperationException>(() => base.GroupBy_decimal_as_string_then_collection()).Message);

        AssertSql();
    }

    public override async Task Where_nullable_bool_as_int_equal_to_bool_as_string_converts_both()
    {
        await base.Where_nullable_bool_as_int_equal_to_bool_as_string_converts_both();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE CASE "c"."NullableBoolAsInt"
    WHEN 0 THEN 0
    WHEN 1 THEN 1
    ELSE CASE
        WHEN "c"."NullableBoolAsInt" IS NOT NULL THEN 0
    END
END = CASE
    WHEN "c"."BoolAsString" LIKE 'A%' OR "c"."BoolAsString" LIKE 'a%' THEN 1
    ELSE 0
END
""");
    }

    public override async Task Where_int_as_string_equal_to_int_as_string_that_declares_nothing_compares_provider_values()
    {
        await base.Where_int_as_string_equal_to_int_as_string_that_declares_nothing_compares_provider_values();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."IntAsString" = "c"."UndeclaredIntAsString"
""");
    }

    public override void Where_DateTime_as_ticks_equal_to_DateTime_as_binary_logs_a_warning()
    {
        base.Where_DateTime_as_ticks_equal_to_DateTime_as_binary_logs_a_warning();

        AssertTranslatedSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."DateTimeAsTicks" = "c"."DateTimeAsBinary"
""");
    }

    public override async Task ExecuteDelete_where_enum_as_string_greater_than_parameter()
    {
        await base.ExecuteDelete_where_enum_as_string_greater_than_parameter();

        AssertSql(
            """
@value_gt1='Mike' (Size = 4)
@value_gt2='Bravo' (Size = 5)

DELETE FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."EnumAsString" IN (@value_gt1, @value_gt2)
""",
            //
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY "c"."Id"
""");
    }

    public override async Task Where_enum_as_string_of_navigation_greater_than_parameter_joins_on_provider_values()
    {
        await base.Where_enum_as_string_of_navigation_greater_than_parameter_joins_on_provider_values();

        AssertSql(
            """
@value_gt1='Alpha' (Size = 5)
@value_gt2='Mike' (Size = 4)
@value_gt3='Bravo' (Size = 5)

SELECT "c"."Id"
FROM "ConvertedValuesChild" AS "c"
INNER JOIN "ConvertedValuesEntity" AS "c0" ON "c"."ParentKey" = "c0"."DecimalKeyAsString"
WHERE "c0"."EnumAsString" IN (@value_gt1, @value_gt2, @value_gt3)
""");
    }

    public override async Task Include_collection_through_decimal_as_string_key()
    {
        await base.Include_collection_through_decimal_as_string_key();

        AssertSql(
            """
SELECT "c"."Id", "c"."Address", "c"."AddressAsBytes", "c"."AddressWithPlainConverter", "c"."AliasedEnumAsString", "c"."AmountAsCents", "c"."BoolAsNeinJa", "c"."BoolAsSevenAndThree", "c"."BoolAsString", "c"."BoolAsYN", "c"."ByteEnumAsString", "c"."DateOnlyAsString", "c"."DateTimeAsBinary", "c"."DateTimeAsTicks", "c"."DateTimeOffsetAsBinary", "c"."DateTimeOffsetAsString", "c"."DecimalAsString", "c"."DecimalAsStringPrecisionOnly", "c"."DecimalAsStringWithoutPrecision", "c"."DecimalKeyAsString", "c"."DecimalWithoutFormat", "c"."DoubleAsString", "c"."EnumAsLong", "c"."EnumAsNonUnicodeString", "c"."EnumAsString", "c"."EnumWithNoNamesAsString", "c"."EnumWithUnnamedValuesAsString", "c"."FlagsEnumAsString", "c"."Group", "c"."GuidAsBytes", "c"."GuidAsString", "c"."IntAsLong", "c"."IntAsString", "c"."Level", "c"."LongAsString", "c"."NullableBoolAsInt", "c"."NullableDecimalAsString", "c"."NullableEnumAsString", "c"."OtherDecimalAsString", "c"."OtherEnumAsString", "c"."OtherLevel", "c"."OtherPrefixedText", "c"."PlainText", "c"."PrefixedText", "c"."SecondEnumAsString", "c"."TimeOnlyAsTicks", "c"."TimeSpanAsTicks", "c"."UlongEnumAsString", "c"."UnconvertedDateTime", "c"."UnconvertedEnum", "c"."UnconvertedTimeSpan", "c"."UndeclaredIntAsString", "c"."Details_Amount", "c"."Details_Status", "c"."JsonDetails", "c"."JsonItems", "c0"."Id", "c0"."ParentKey", "c0"."UnconvertedParentKey"
FROM "ConvertedValuesEntity" AS "c"
LEFT JOIN "ConvertedValuesChild" AS "c0" ON "c"."DecimalKeyAsString" = "c0"."ParentKey"
ORDER BY "c"."Id"
""");
    }

    public override async Task Join_on_decimal_as_string_key_and_unconverted_column_compares_provider_values()
    {
        await base.Join_on_decimal_as_string_key_and_unconverted_column_compares_provider_values();

        AssertSql(
            """
SELECT "c0"."Id"
FROM "ConvertedValuesEntity" AS "c"
INNER JOIN "ConvertedValuesChild" AS "c0" ON "c"."DecimalKeyAsString" = "c0"."UnconvertedParentKey"
""");
    }

    public override async Task OrderBy_enum_as_string_with_collection_projection()
    {
        await base.OrderBy_enum_as_string_with_collection_projection();

        AssertSql(
            """
SELECT "c"."Id", "c0"."Id"
FROM "ConvertedValuesEntity" AS "c"
LEFT JOIN "ConvertedValuesChild" AS "c0" ON "c"."DecimalKeyAsString" = "c0"."ParentKey"
ORDER BY CASE "c"."EnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
    ELSE CAST("c"."EnumAsString" AS INTEGER)
END, "c"."Id", "c0"."Id"
""");
    }

    public override async Task OrderBy_enum_as_string_with_collection_projection_split()
    {
        await base.OrderBy_enum_as_string_with_collection_projection_split();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY CASE "c"."EnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
    ELSE CAST("c"."EnumAsString" AS INTEGER)
END, "c"."Id"
""",
            //
            """
SELECT "c2"."Id", "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
INNER JOIN "ConvertedValuesChild" AS "c2" ON "c"."DecimalKeyAsString" = "c2"."ParentKey"
ORDER BY CASE "c"."EnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
    ELSE CAST("c"."EnumAsString" AS INTEGER)
END, "c"."Id", "c2"."Id"
""");
    }

    public override async Task Provider_value_events_carry_the_property_and_the_converter()
    {
        await base.Provider_value_events_carry_the_property_and_the_converter();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY CASE "c"."EnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
    ELSE CAST("c"."EnumAsString" AS INTEGER)
END DESC, "c"."Id"
""",
            //
            """
SELECT "c0"."Id"
FROM (
    SELECT DISTINCT "c"."Id", "c"."EnumAsString"
    FROM "ConvertedValuesEntity" AS "c"
) AS "c0"
ORDER BY CASE "c0"."EnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
    ELSE CAST("c0"."EnumAsString" AS INTEGER)
END DESC, "c0"."Id"
""");
    }

    public override async Task OrderBy_ulong_enum_as_string()
    {
        await base.OrderBy_ulong_enum_as_string();

        AssertProviderValueEvents(converted: false, usedAsStored: true);

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY "c"."UlongEnumAsString", "c"."Id"
""");
    }

    public override async Task Where_ulong_enum_as_string_greater_than_parameter()
    {
        await base.Where_ulong_enum_as_string_greater_than_parameter();

        AssertSql(
            """
@value_gt1='Apple' (Size = 5)
@value_gt2='Mango' (Size = 5)

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."UlongEnumAsString" IN (@value_gt1, @value_gt2)
""");
    }

    public override async Task OrderBy_enum_with_no_names_as_string()
    {
        await base.OrderBy_enum_with_no_names_as_string();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY CAST("c"."EnumWithNoNamesAsString" AS INTEGER), "c"."Id"
""");
    }

    public override async Task Where_enum_as_string_greater_than_parameter_that_has_no_name()
    {
        await base.Where_enum_as_string_greater_than_parameter_that_has_no_name();

        AssertSql(
            """
@value_gt1='Bravo' (Size = 5)

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."EnumAsString" = @value_gt1
""");
    }

    public override async Task Where_enum_as_string_greater_than_constant_that_has_no_name()
    {
        await base.Where_enum_as_string_greater_than_constant_that_has_no_name();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."EnumAsString" = 'Bravo'
""");
    }

    public override async Task Where_aliased_enum_as_string_less_than_constant()
    {
        await base.Where_aliased_enum_as_string_less_than_constant();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."AliasedEnumAsString" IN ('Zeta', 'Alias')
""");
    }

    public override async Task Where_enum_as_string_and_another_greater_than_one_parameter()
    {
        await base.Where_enum_as_string_and_another_greater_than_one_parameter();

        AssertSql(
            """
@value_gt1='Mike' (Size = 4)
@value_gt2='Bravo' (Size = 5)

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."EnumAsString" IN (@value_gt1, @value_gt2) AND "c"."OtherEnumAsString" IN (@value_gt1, @value_gt2)
""");
    }

    public override async Task Contains_nullable_decimal_as_string_in_parameter_values_with_null()
    {
        await base.Contains_nullable_decimal_as_string_in_parameter_values_with_null();

        AssertSql(
            """
@values1='10'

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."NullableDecimalAsString" IS NULL OR "c"."NullableDecimalAsString" COLLATE "EF_DECIMAL" = @values1
""");
    }

    public override async Task Where_nullable_decimal_as_string_equal_to_decimal_as_string()
    {
        await base.Where_nullable_decimal_as_string_equal_to_decimal_as_string();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."NullableDecimalAsString" COLLATE "EF_DECIMAL" = "c"."DecimalAsString" COLLATE "EF_DECIMAL"
""");
    }

    public override async Task Where_nullable_decimal_as_string_not_equal_to_decimal_as_string()
    {
        await base.Where_nullable_decimal_as_string_not_equal_to_decimal_as_string();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."NullableDecimalAsString" COLLATE "EF_DECIMAL" <> "c"."DecimalAsString" COLLATE "EF_DECIMAL" OR "c"."NullableDecimalAsString" IS NULL
""");
    }

    public override async Task Where_nullable_enum_as_string_less_than_or_equal_enum_as_string()
    {
        await base.Where_nullable_enum_as_string_less_than_or_equal_enum_as_string();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE CASE "c"."NullableEnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
    ELSE CAST("c"."NullableEnumAsString" AS INTEGER)
END <= CASE "c"."EnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
    ELSE CAST("c"."EnumAsString" AS INTEGER)
END
""");
    }

    public override async Task Select_nullable_enum_as_string_greater_than_parameter()
    {
        await base.Select_nullable_enum_as_string_greater_than_parameter();

        AssertSql(
            """
@value_gt1='Alpha' (Size = 5)
@value_gt2='Mike' (Size = 4)
@value_gt3='Bravo' (Size = 5)

SELECT "c"."Id", "c"."NullableEnumAsString" IN (@value_gt1, @value_gt2, @value_gt3) AND "c"."NullableEnumAsString" IS NOT NULL AS "Greater"
FROM "ConvertedValuesEntity" AS "c"
""");
    }

    public override async Task Select_decimal_as_string_equal_to_constant()
    {
        await base.Select_decimal_as_string_equal_to_constant();

        AssertSql(
            """
SELECT "c"."Id", "c"."DecimalAsString" COLLATE "EF_DECIMAL" = '10.0' AS "Ten"
FROM "ConvertedValuesEntity" AS "c"
""");
    }

    public override async Task GroupBy_enum_as_string_ordered_by_key()
    {
        await base.GroupBy_enum_as_string_ordered_by_key();

        AssertSql(
            """
SELECT "c"."EnumAsString"
FROM "ConvertedValuesEntity" AS "c"
GROUP BY "c"."EnumAsString"
ORDER BY CASE "c"."EnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
    ELSE CAST("c"."EnumAsString" AS INTEGER)
END
""");
    }

    public override async Task Concat_decimal_as_string_then_OrderBy()
    {
        await base.Concat_decimal_as_string_then_OrderBy();

        AssertSql(
            """
SELECT "u"."DecimalAsString"
FROM (
    SELECT "c"."DecimalAsString"
    FROM "ConvertedValuesEntity" AS "c"
    UNION ALL
    SELECT "c0"."OtherDecimalAsString" AS "DecimalAsString"
    FROM "ConvertedValuesEntity" AS "c0"
) AS "u"
ORDER BY "u"."DecimalAsString" COLLATE "EF_DECIMAL"
""");
    }

    public override async Task Union_decimal_as_string_then_Where()
    {
        await base.Union_decimal_as_string_then_Where();

        AssertSql(
            """
SELECT "u"."c"
FROM (
    SELECT "c"."DecimalAsString" COLLATE "EF_DECIMAL" AS "c"
    FROM "ConvertedValuesEntity" AS "c"
    UNION
    SELECT "c0"."OtherDecimalAsString" COLLATE "EF_DECIMAL" AS "c"
    FROM "ConvertedValuesEntity" AS "c0"
) AS "u"
WHERE ef_compare("u"."c", '9.0') > 0
""");
    }

    public override async Task OrderBy_enum_as_string_ToString_orders_the_names()
    {
        await base.OrderBy_enum_as_string_ToString_orders_the_names();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY "c"."EnumAsString", "c"."Id"
""");
    }

    public override async Task OrderBy_address_as_bytes_orders_provider_values()
    {
        await base.OrderBy_address_as_bytes_orders_provider_values();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY "c"."AddressAsBytes"
""");
    }

    public override async Task OrderBy_Guid_as_bytes_orders_provider_values()
    {
        await base.OrderBy_Guid_as_bytes_orders_provider_values();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY "c"."GuidAsBytes"
""");
    }

    public override async Task Where_Guid_as_bytes_equal_to_parameter()
    {
        await base.Where_Guid_as_bytes_equal_to_parameter();

        AssertSql(
            """
@value='0x00010000000000000000000000000000' (Nullable = false) (Size = 16)

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."GuidAsBytes" = @value
""");
    }

    public override async Task OrderBy_Guid_as_string_orders_provider_values()
    {
        await base.OrderBy_Guid_as_string_orders_provider_values();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY "c"."GuidAsString"
""");
    }

    public override async Task OrderBy_DateOnly_as_string_orders_provider_values()
    {
        await base.OrderBy_DateOnly_as_string_orders_provider_values();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY "c"."DateOnlyAsString"
""");
    }

    public override async Task OrderBy_DateTimeOffset_as_binary_orders_provider_values()
    {
        await base.OrderBy_DateTimeOffset_as_binary_orders_provider_values();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY "c"."DateTimeOffsetAsBinary"
""");
    }

    public override async Task OrderBy_bool_as_two_numbers_that_are_not_in_its_order()
    {
        await base.OrderBy_bool_as_two_numbers_that_are_not_in_its_order();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY CASE "c"."BoolAsSevenAndThree"
    WHEN 7 THEN 0
    WHEN 3 THEN 1
    ELSE 0
END, "c"."Id"
""");
    }

    public override async Task OrderBy_long_as_string()
    {
        await base.OrderBy_long_as_string();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY CAST("c"."LongAsString" AS INTEGER)
""");
    }

    public override async Task OrderBy_enum_as_long_orders_provider_values()
    {
        await base.OrderBy_enum_as_long_orders_provider_values();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY "c"."EnumAsLong", "c"."Id"
""");
    }

    public override async Task OrderBy_TimeOnly_as_ticks_orders_provider_values()
    {
        await base.OrderBy_TimeOnly_as_ticks_orders_provider_values();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY "c"."TimeOnlyAsTicks"
""");
    }

    public override void MaxBy_and_MinBy_enum_as_string()
    {
        base.MaxBy_and_MinBy_enum_as_string();

        AssertSql(
            """
SELECT "c"."Id", "c"."EnumAsString"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY CASE "c"."EnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
    ELSE CAST("c"."EnumAsString" AS INTEGER)
END DESC
LIMIT 1
""",
            //
            """
SELECT "c"."Id", "c"."EnumAsString"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY CASE "c"."EnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
    ELSE CAST("c"."EnumAsString" AS INTEGER)
END
LIMIT 1
""");
    }

    public override async Task GroupBy_Join_ordered_by_enum_as_string()
    {
        await base.GroupBy_Join_ordered_by_enum_as_string();

        AssertSql(
            """
SELECT COALESCE(group_concat(COALESCE("c"."PlainText", ''), ',' ORDER BY CASE "c"."EnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
    ELSE CAST("c"."EnumAsString" AS INTEGER)
END), '')
FROM "ConvertedValuesEntity" AS "c"
GROUP BY "c"."Group"
""");
    }

    public override void Where_unconverted_column_equal_to_DateTime_as_binary_logs_a_warning()
    {
        base.Where_unconverted_column_equal_to_DateTime_as_binary_logs_a_warning();

        AssertTranslatedSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."UnconvertedDateTime" = "c"."DateTimeAsBinary"
""");
    }

    public override void Concat_DateTime_as_binary_and_unconverted_DateTime_logs_a_warning()
    {
        base.Concat_DateTime_as_binary_and_unconverted_DateTime_logs_a_warning();

        AssertTranslatedSql(
            """
SELECT "c"."DateTimeAsBinary"
FROM "ConvertedValuesEntity" AS "c"
UNION ALL
SELECT "c0"."UnconvertedDateTime" AS "DateTimeAsBinary"
FROM "ConvertedValuesEntity" AS "c0"
""");
    }

    public override async Task ExecuteUpdate_sets_enum_as_string_to_provider_values()
    {
        await base.ExecuteUpdate_sets_enum_as_string_to_provider_values();

        AssertSql(
            """
UPDATE "ConvertedValuesEntity" AS "c"
SET "EnumAsString" = "c"."OtherEnumAsString"
WHERE "c"."Id" = 1
""",
            //
            """
@p='Bravo' (Nullable = false) (Size = 5)

UPDATE "ConvertedValuesEntity" AS "c"
SET "EnumAsString" = @p
WHERE "c"."Id" = 2
""",
            //
            """
SELECT "c"."EnumAsString"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."Id" <= 2
ORDER BY "c"."Id"
""");
    }

    public override async Task Where_nullable_decimal_as_string_is_null()
    {
        await base.Where_nullable_decimal_as_string_is_null();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."NullableDecimalAsString" IS NULL
""");
    }

    public override async Task Where_nullable_decimal_as_string_is_not_null()
    {
        await base.Where_nullable_decimal_as_string_is_not_null();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."NullableDecimalAsString" IS NOT NULL
""");
    }

    public override async Task Where_nullable_decimal_as_string_not_equal_to_parameter()
    {
        await base.Where_nullable_decimal_as_string_not_equal_to_parameter();

        AssertSql(
            """
@value='10.000' (Nullable = true)

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."NullableDecimalAsString" COLLATE "EF_DECIMAL" <> @value OR "c"."NullableDecimalAsString" IS NULL
""");
    }

    public override async Task Where_nullable_decimal_as_string_equal_to_null_parameter()
    {
        await base.Where_nullable_decimal_as_string_equal_to_null_parameter();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."NullableDecimalAsString" IS NULL
""");
    }

    public override async Task OrderBy_nullable_decimal_as_string()
    {
        await base.OrderBy_nullable_decimal_as_string();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY "c"."NullableDecimalAsString" COLLATE "EF_DECIMAL", "c"."Id"
""");
    }

    public override async Task GroupBy_nullable_decimal_as_string_with_key()
    {
        await base.GroupBy_nullable_decimal_as_string_with_key();

        AssertSql(
            """
SELECT "c0"."Key", COUNT(*) AS "Count"
FROM (
    SELECT "c"."NullableDecimalAsString" COLLATE "EF_DECIMAL" AS "Key"
    FROM "ConvertedValuesEntity" AS "c"
) AS "c0"
GROUP BY "c0"."Key"
""");
    }

    public override async Task GroupBy_decimal_as_string_with_key()
    {
        await base.GroupBy_decimal_as_string_with_key();

        AssertSql(
            """
SELECT "c0"."Key", COUNT(*) AS "Count"
FROM (
    SELECT "c"."DecimalAsString" COLLATE "EF_DECIMAL" AS "Key"
    FROM "ConvertedValuesEntity" AS "c"
) AS "c0"
GROUP BY "c0"."Key"
""");
    }

    public override async Task GroupBy_Distinct_Count_of_decimal_as_string()
    {
        await base.GroupBy_Distinct_Count_of_decimal_as_string();

        AssertSql(
            """
SELECT COUNT(DISTINCT ("c"."DecimalAsString" COLLATE "EF_DECIMAL"))
FROM "ConvertedValuesEntity" AS "c"
GROUP BY "c"."BoolAsString"
""");
    }

    public override async Task Intersect_decimal_as_string()
    {
        await base.Intersect_decimal_as_string();

        AssertSql(
            """
SELECT "c"."DecimalAsString" COLLATE "EF_DECIMAL" AS "c"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."Group" = 1
INTERSECT
SELECT "c0"."DecimalAsString" COLLATE "EF_DECIMAL" AS "c"
FROM "ConvertedValuesEntity" AS "c0"
WHERE "c0"."Group" = 2
""");
    }

    public override async Task Except_decimal_as_string()
    {
        await base.Except_decimal_as_string();

        AssertSql(
            """
SELECT "c"."DecimalAsString" COLLATE "EF_DECIMAL" AS "c"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."Group" = 1
EXCEPT
SELECT "c0"."DecimalAsString" COLLATE "EF_DECIMAL" AS "c"
FROM "ConvertedValuesEntity" AS "c0"
WHERE "c0"."Group" = 2
""");
    }

    public override async Task OrderBy_enum_as_string_with_values_that_have_no_name()
    {
        await base.OrderBy_enum_as_string_with_values_that_have_no_name();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY CASE "c"."EnumWithUnnamedValuesAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
    ELSE CAST("c"."EnumWithUnnamedValuesAsString" AS INTEGER)
END, "c"."Id"
""");
    }

    public override async Task Where_enum_as_string_greater_than_parameter_leaves_out_values_that_have_no_name()
    {
        await base.Where_enum_as_string_greater_than_parameter_leaves_out_values_that_have_no_name();

        AssertSql(
            """
@value_gt1='Mike' (Size = 4)
@value_gt2='Bravo' (Size = 5)

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."EnumWithUnnamedValuesAsString" IN (@value_gt1, @value_gt2)
""");
    }

    public override async Task Max_enum_as_string_with_values_that_have_no_name()
    {
        await base.Max_enum_as_string_with_values_that_have_no_name();

        AssertSql(
            """
SELECT MAX(CASE "c"."EnumWithUnnamedValuesAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
    ELSE CAST("c"."EnumWithUnnamedValuesAsString" AS INTEGER)
END)
FROM "ConvertedValuesEntity" AS "c"
GROUP BY "c"."Group"
""");
    }

    public override async Task ExecuteUpdate_where_enum_as_string_greater_than_parameter()
    {
        await base.ExecuteUpdate_where_enum_as_string_greater_than_parameter();

        AssertSql(
            """
@value_gt1='Mike' (Size = 4)
@value_gt2='Bravo' (Size = 5)

UPDATE "ConvertedValuesEntity" AS "c"
SET "Group" = "c"."Group"
WHERE "c"."EnumAsString" IN (@value_gt1, @value_gt2)
""");
    }

    public override async Task ExecuteUpdate_where_decimal_as_string_equal_to_parameter()
    {
        await base.ExecuteUpdate_where_decimal_as_string_equal_to_parameter();

        AssertSql(
            """
@value='10.000'

UPDATE "ConvertedValuesEntity" AS "c"
SET "Group" = "c"."Group"
WHERE "c"."DecimalAsString" COLLATE "EF_DECIMAL" = @value
""");
    }

    public override async Task ExecuteDelete_where_enum_as_string_greater_than_greatest_parameter()
    {
        await base.ExecuteDelete_where_enum_as_string_greater_than_greatest_parameter();

        AssertSql(
            """
DELETE FROM "ConvertedValuesEntity" AS "c"
WHERE 0
""");
    }

    public override async Task Compiled_query_where_enum_as_string_greater_than_parameter()
    {
        await base.Compiled_query_where_enum_as_string_greater_than_parameter();

        AssertSql(
            """
@value_gt1='Mike' (Size = 4)
@value_gt2='Bravo' (Size = 5)

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."EnumAsString" IN (@value_gt1, @value_gt2)
""",
            //
            """
@value_gt1='Bravo' (Size = 5)

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."EnumAsString" = @value_gt1
""");
    }

    public override async Task Join_on_decimal_as_string_key_compares_provider_values()
    {
        await base.Join_on_decimal_as_string_key_compares_provider_values();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
INNER JOIN "ConvertedValuesEntity" AS "c0" ON "c"."DecimalKeyAsString" = "c0"."DecimalKeyAsString"
""");
    }

    public override async Task Join_on_decimal_as_string()
    {
        await base.Join_on_decimal_as_string();

        AssertSql(
            """
SELECT "c"."Id" * 10 + "c0"."Id"
FROM "ConvertedValuesEntity" AS "c"
INNER JOIN "ConvertedValuesEntity" AS "c0" ON "c"."DecimalAsString" COLLATE "EF_DECIMAL" = "c0"."OtherDecimalAsString" COLLATE "EF_DECIMAL"
""");
    }

    public override async Task Join_on_enum_as_string_compares_provider_values()
    {
        await base.Join_on_enum_as_string_compares_provider_values();

        AssertSql(
            """
SELECT "c"."Id" * 10 + "c0"."Id"
FROM "ConvertedValuesEntity" AS "c"
INNER JOIN "ConvertedValuesEntity" AS "c0" ON "c"."EnumAsString" = "c0"."OtherEnumAsString"
""");
    }

    public override async Task OrderBy_enum_as_non_unicode_string_with_length()
    {
        await base.OrderBy_enum_as_non_unicode_string_with_length();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY CASE "c"."EnumAsNonUnicodeString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
    ELSE CAST("c"."EnumAsNonUnicodeString" AS INTEGER)
END, "c"."Id"
""");
    }

    public override async Task Where_enum_as_non_unicode_string_with_length_greater_than_parameter()
    {
        await base.Where_enum_as_non_unicode_string_with_length_greater_than_parameter();

        AssertSql(
            """
@value_gt1='Mike' (Size = 4)
@value_gt2='Bravo' (Size = 5)

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."EnumAsNonUnicodeString" IN (@value_gt1, @value_gt2)
""");
    }

    public override async Task OrderBy_enum_as_string_in_complex_type()
    {
        await base.OrderBy_enum_as_string_in_complex_type();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY CASE "c"."Details_Status"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
    ELSE CAST("c"."Details_Status" AS INTEGER)
END, "c"."Id"
""");
    }

    public override async Task Where_decimal_as_string_in_complex_type_equal_to_parameter()
    {
        await base.Where_decimal_as_string_in_complex_type_equal_to_parameter();

        AssertSql(
            """
@value='10.000'

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."Details_Amount" COLLATE "EF_DECIMAL" = @value
""");
    }

    public override async Task OrderBy_enum_as_string_in_json()
    {
        await base.OrderBy_enum_as_string_in_json();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY CASE "c"."JsonDetails" ->> 'Status'
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
    ELSE CAST("c"."JsonDetails" ->> 'Status' AS INTEGER)
END, "c"."Id"
""");
    }

    public override async Task Where_enum_as_string_in_json_greater_than_parameter()
    {
        await base.Where_enum_as_string_in_json_greater_than_parameter();

        AssertSql(
            """
@value_gt1='Mike' (Size = 4)
@value_gt2='Bravo' (Size = 5)

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."JsonDetails" ->> 'Status' IN (@value_gt1, @value_gt2)
""");
    }

    public override async Task Where_decimal_as_string_in_json_equal_to_parameter()
    {
        await base.Where_decimal_as_string_in_json_equal_to_parameter();

        AssertSql(
            """
@value='10.000'

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE ("c"."JsonDetails" ->> 'Amount') COLLATE "EF_DECIMAL" = @value
""");
    }

    public override async Task Where_not_enum_as_string_greater_than_parameter_includes_values_that_have_no_name()
    {
        await base.Where_not_enum_as_string_greater_than_parameter_includes_values_that_have_no_name();

        AssertSql(
            """
@value_gt1='Mike' (Size = 4)
@value_gt2='Bravo' (Size = 5)

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."EnumWithUnnamedValuesAsString" NOT IN (@value_gt1, @value_gt2)
""");
    }

    public override async Task Distinct_anonymous_type_with_decimal_as_string()
    {
        await base.Distinct_anonymous_type_with_decimal_as_string();

        AssertSql(
            """
SELECT DISTINCT "c"."BoolAsString", "c"."DecimalAsString" COLLATE "EF_DECIMAL" AS "DecimalAsString"
FROM "ConvertedValuesEntity" AS "c"
""");
    }

    public override async Task Union_anonymous_type_with_decimal_as_string()
    {
        await base.Union_anonymous_type_with_decimal_as_string();

        AssertSql(
            """
SELECT "c"."BoolAsString", "c"."DecimalAsString" COLLATE "EF_DECIMAL" AS "DecimalAsString"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."Group" = 1
UNION
SELECT "c0"."BoolAsString", "c0"."DecimalAsString" COLLATE "EF_DECIMAL" AS "DecimalAsString"
FROM "ConvertedValuesEntity" AS "c0"
WHERE "c0"."Group" = 2
""");
    }

    public override async Task Where_two_enums_as_string_greater_than_one_parameter()
    {
        await base.Where_two_enums_as_string_greater_than_one_parameter();

        AssertSql(
            """
@value_gt1='Mike' (Size = 4)
@value_gt2='Bravo' (Size = 5)
@value_gt_21='Two' (Size = 3)

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."EnumAsString" IN (@value_gt1, @value_gt2) OR "c"."SecondEnumAsString" = @value_gt_21
""");
    }

    public override async Task Where_and_OrderBy_value_with_converter_that_declares_nothing_compares_provider_values()
    {
        await base.Where_and_OrderBy_value_with_converter_that_declares_nothing_compares_provider_values();

        AssertSql(
            """
@value='10' (Nullable = false) (Size = 2)

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."UndeclaredIntAsString" > @value
ORDER BY "c"."UndeclaredIntAsString"
""");
    }

    public override async Task OrderBy_decimal_as_string_key_orders_model_values()
    {
        await base.OrderBy_decimal_as_string_key_orders_model_values();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY "c"."DecimalKeyAsString" COLLATE "EF_DECIMAL"
""");
    }

    public override async Task GroupBy_decimal_as_string_key_groups_provider_values()
    {
        await base.GroupBy_decimal_as_string_key_groups_provider_values();

        AssertSql(
            """
SELECT COUNT(*)
FROM "ConvertedValuesEntity" AS "c"
GROUP BY "c"."DecimalKeyAsString"
""");
    }

    public override async Task Contains_decimal_as_string_key_in_parameter_values_compares_provider_values()
    {
        await base.Contains_decimal_as_string_key_in_parameter_values_compares_provider_values();

        AssertSql(
            """
@values1='1.5' (Nullable = false) (Size = 3)
@values2='4.5' (Nullable = false) (Size = 3)

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."DecimalKeyAsString" IN (@values1, @values2)
""");
    }

    public override async Task OrderBy_value_converted_by_default_logs_no_warning()
    {
        await base.OrderBy_value_converted_by_default_logs_no_warning();

        AssertSql(
            """
@p='1'

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY "c"."Address"
LIMIT -1 OFFSET @p
""");
    }

    public override async Task Where_decimal_as_string_with_precision_only_equal_to_parameter()
    {
        await base.Where_decimal_as_string_with_precision_only_equal_to_parameter();

        AssertSql(
            """
@value='2.125'

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."DecimalAsStringPrecisionOnly" COLLATE "EF_DECIMAL" = @value
""");
    }

    public override async Task Where_int_as_long_compared_to_int_column_compares_provider_values()
    {
        await base.Where_int_as_long_compared_to_int_column_compares_provider_values();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."IntAsLong" = "c"."Id" + 8 OR "c"."IntAsLong" < "c"."Id"
""");
    }

    public override async Task OrderBy_value_with_declared_value_map()
    {
        await base.OrderBy_value_with_declared_value_map();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY CASE "c"."Level"
    WHEN 'Low' THEN 1
    WHEN 'High' THEN 2
END, "c"."Id"
""");
    }

    public override async Task Where_value_with_declared_value_map_greater_than_parameter()
    {
        await base.Where_value_with_declared_value_map_greater_than_parameter();

        AssertSql(
            """
@value_gt1='High' (Size = 4)

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."Level" = @value_gt1
""");
    }

    public override async Task Where_value_with_declared_value_map_and_enum_as_string_greater_than_one_parameter()
    {
        await base.Where_value_with_declared_value_map_and_enum_as_string_greater_than_one_parameter();

        AssertSql(
            """
@value_gt1='High' (Size = 4)
@value_gt_21='Mike' (Size = 4)
@value_gt_22='Bravo' (Size = 5)

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."Level" = @value_gt1 AND "c"."EnumAsString" IN (@value_gt_21, @value_gt_22)
""");
    }

    public override async Task OrderBy_bool_as_string_that_sorts_like_bool_orders_provider_values()
    {
        await base.OrderBy_bool_as_string_that_sorts_like_bool_orders_provider_values();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY "c"."BoolAsYN", "c"."Id"
""");
    }

    public override async Task GroupBy_DateTimeOffset_as_string_groups_equal_instants()
    {
        // SQLite has no form of a DateTimeOffset that compares by the instant, so the text is grouped, as it was before
        // converters described their provider values: the two rows with one instant are two groups.
        await AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().GroupBy(e => e.DateTimeOffsetAsString).Select(g => g.Count()),
            ss => ss.Set<ConvertedValuesEntity>().GroupBy(e => e.Id).Select(g => g.Count()));

        Assert.Single(Fixture.ListLoggerFactory.Log, l => l.Id == CoreEventId.ProviderValueUsedInQueryWarning);

        AssertSql(
            """
SELECT COUNT(*)
FROM "ConvertedValuesEntity" AS "c"
GROUP BY "c"."DateTimeOffsetAsString"
""");
    }

    // CAST('NaN' AS REAL) is 0.0 for SQLite, so the row sorts with the zero.
    protected override int[] IdsOrderedByDoubleAsStringWithNaN
        => [4, 5, 7, 1, 2, 6, 3];

    public override async Task OrderBy_bool_as_string_that_sorts_like_bool_only_by_case_is_converted()
    {
        await base.OrderBy_bool_as_string_that_sorts_like_bool_only_by_case_is_converted();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY CASE
    WHEN "c"."BoolAsNeinJa" LIKE 'J%' OR "c"."BoolAsNeinJa" LIKE 'j%' THEN 1
    ELSE 0
END, "c"."Id"
""");
    }

    public override async Task OrderBy_double_as_string_with_NaN()
    {
        await base.OrderBy_double_as_string_with_NaN();

        AssertSql(
            """
@p0='{"Amount":"1","Status":"Zulu"}' (Nullable = false) (Size = 30)
@p1='[{"Amount":"1","Status":"Zulu"},{"Amount":"1","Status":"Zulu"}]' (Nullable = false) (Size = 63)
@p2='7'
@p3='10.0.1.2' (Size = 8)
@p4='0x0A000102' (Size = 4)
@p5='10.0.1.2' (Size = 8)
@p6='Beta' (Nullable = false) (Size = 4)
@p7='875'
@p8='ja' (Nullable = false) (Size = 2)
@p9='7'
@p10='Active' (Nullable = false) (Size = 6)
@p11='Y' (Nullable = false) (Size = 1)
@p12='Low' (Nullable = false) (Size = 3)
@p13='2023-08-01' (Nullable = false) (Size = 10)
@p14='630877431670000000'
@p15='630877431678641969'
@p16='1304853774336000420'
@p17='2020-01-01 13:00:00+01:00' (Nullable = false) (Size = 25)
@p18='1' (Nullable = false) (Size = 1)
@p19='1' (Nullable = false) (Size = 1)
@p20='1' (Nullable = false) (Size = 1)
@p21='7.5' (Nullable = false) (Size = 3)
@p22='1' (Nullable = false) (Size = 1)
@p23='NaN' (Nullable = false) (Size = 3)
@p24='0'
@p25='Zulu' (Nullable = false) (Size = 4)
@p26='Zulu' (Nullable = false) (Size = 4)
@p27='1' (Nullable = false) (Size = 1)
@p28='Zulu' (Nullable = false) (Size = 4)
@p29='Write, Read' (Nullable = false) (Size = 11)
@p30='2'
@p31='0x07000000000000000000000000000000' (Nullable = false) (Size = 16)
@p32='00000007-0000-0000-0000-000000000000' (Nullable = false) (Size = 36)
@p33='1'
@p34='1' (Nullable = false) (Size = 1)
@p35='High' (Nullable = false) (Size = 4)
@p36='21' (Nullable = false) (Size = 2)
@p37='1' (Nullable = true)
@p38='1' (Size = 1)
@p39=NULL
@p40='2' (Nullable = false) (Size = 1)
@p41='Zulu' (Nullable = false) (Size = 4)
@p42='High' (Nullable = false) (Size = 4)
@p43='x:T1' (Size = 4)
@p44='T7' (Size = 2)
@p45='x:T7' (Size = 4)
@p46='One' (Nullable = false) (Size = 3)
@p47='198000000000'
@p48='4200000000'
@p49='Apple' (Nullable = false) (Size = 5)
@p50='2000-03-04T05:06:07.8641970' (DbType = DateTime)
@p51='0'
@p52='00:00:00'
@p53='1' (Nullable = false) (Size = 1)
@p54='1' (Size = 1)
@p55='Zulu' (Size = 4)

INSERT INTO "ConvertedValuesEntity" ("JsonDetails", "JsonItems", "Id", "Address", "AddressAsBytes", "AddressWithPlainConverter", "AliasedEnumAsString", "AmountAsCents", "BoolAsNeinJa", "BoolAsSevenAndThree", "BoolAsString", "BoolAsYN", "ByteEnumAsString", "DateOnlyAsString", "DateTimeAsBinary", "DateTimeAsTicks", "DateTimeOffsetAsBinary", "DateTimeOffsetAsString", "DecimalAsString", "DecimalAsStringPrecisionOnly", "DecimalAsStringWithoutPrecision", "DecimalKeyAsString", "DecimalWithoutFormat", "DoubleAsString", "EnumAsLong", "EnumAsNonUnicodeString", "EnumAsString", "EnumWithNoNamesAsString", "EnumWithUnnamedValuesAsString", "FlagsEnumAsString", "Group", "GuidAsBytes", "GuidAsString", "IntAsLong", "IntAsString", "Level", "LongAsString", "NullableBoolAsInt", "NullableDecimalAsString", "NullableEnumAsString", "OtherDecimalAsString", "OtherEnumAsString", "OtherLevel", "OtherPrefixedText", "PlainText", "PrefixedText", "SecondEnumAsString", "TimeOnlyAsTicks", "TimeSpanAsTicks", "UlongEnumAsString", "UnconvertedDateTime", "UnconvertedEnum", "UnconvertedTimeSpan", "UndeclaredIntAsString", "Details_Amount", "Details_Status")
VALUES (@p0, @p1, @p2, @p3, @p4, @p5, @p6, @p7, @p8, @p9, @p10, @p11, @p12, @p13, @p14, @p15, @p16, @p17, @p18, @p19, @p20, @p21, @p22, @p23, @p24, @p25, @p26, @p27, @p28, @p29, @p30, @p31, @p32, @p33, @p34, @p35, @p36, @p37, @p38, @p39, @p40, @p41, @p42, @p43, @p44, @p45, @p46, @p47, @p48, @p49, @p50, @p51, @p52, @p53, @p54, @p55);
""",
            //
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY CAST("c"."DoubleAsString" AS REAL), "c"."Id"
""");
    }

    public override void Where_TimeSpan_as_ticks_equal_to_unconverted_column_logs_a_warning()
    {
        base.Where_TimeSpan_as_ticks_equal_to_unconverted_column_logs_a_warning();

        AssertTranslatedSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."TimeSpanAsTicks" = "c"."UnconvertedTimeSpan"
""");
    }

    public override async Task OrderBy_double_as_string()
    {
        await base.OrderBy_double_as_string();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY CAST("c"."DoubleAsString" AS REAL), "c"."Id"
""");
    }

    public override async Task Where_conditional_enum_as_string_greater_than_parameter()
    {
        await base.Where_conditional_enum_as_string_greater_than_parameter();

        AssertSql(
            """
@value_gt1='Mike' (Size = 4)
@value_gt2='Bravo' (Size = 5)

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE CASE
    WHEN "c"."Group" = 1 THEN "c"."EnumAsString"
    ELSE "c"."OtherEnumAsString"
END IN (@value_gt1, @value_gt2)
""");
    }

    public override async Task Where_DateTime_as_ticks_less_than_coalesced_parameters()
    {
        await base.Where_DateTime_as_ticks_less_than_coalesced_parameters();

        AssertSql(
            """
@second='637896384000000000' (Nullable = true)

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."DateTimeAsTicks" < @second
""");
    }

    public override async Task OrderBy_enum_as_string_with_two_names_for_one_value()
    {
        await base.OrderBy_enum_as_string_with_two_names_for_one_value();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY CASE "c"."AliasedEnumAsString"
    WHEN 'Zeta' THEN 1
    WHEN 'Alias' THEN 1
    WHEN 'Beta' THEN 2
    WHEN 'Alpha' THEN 3
    ELSE CAST("c"."AliasedEnumAsString" AS INTEGER)
END, "c"."Id"
""");
    }

    public override async Task Where_enum_as_string_with_two_names_for_one_value_greater_than_or_equal_to_parameter()
    {
        await base.Where_enum_as_string_with_two_names_for_one_value_greater_than_or_equal_to_parameter();

        AssertSql(
            """
@value_ge1='Beta' (Size = 4)
@value_ge2='Alpha' (Size = 5)

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."AliasedEnumAsString" IN (@value_ge1, @value_ge2)
""");
    }

    public override async Task OrderBy_flags_enum_as_string_orders_provider_values()
    {
        await base.OrderBy_flags_enum_as_string_orders_provider_values();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY "c"."FlagsEnumAsString"
""");
    }

    public override async Task OrderBy_Group_ThenBy_decimal_as_string()
    {
        await base.OrderBy_Group_ThenBy_decimal_as_string();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY "c"."Group", "c"."DecimalAsString" COLLATE "EF_DECIMAL", "c"."Id"
""");
    }

    public override async Task Max_enum_as_string_with_no_grouping()
    {
        await base.Max_enum_as_string_with_no_grouping();

        AssertSql(
            """
SELECT MAX(CASE "c"."EnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
    ELSE CAST("c"."EnumAsString" AS INTEGER)
END)
FROM "ConvertedValuesEntity" AS "c"
""");
    }

    public override async Task Union_value_without_preserved_equality_or_format_logs_a_warning()
    {
        await base.Union_value_without_preserved_equality_or_format_logs_a_warning();

        AssertSql(
            """
SELECT "c"."DecimalWithoutFormat"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."Group" = 1
UNION
SELECT "c0"."DecimalWithoutFormat"
FROM "ConvertedValuesEntity" AS "c0"
WHERE "c0"."Group" = 2
""");
    }

    public override void Function_named_Compare_is_not_translated_as_a_comparison()
    {
        base.Function_named_Compare_is_not_translated_as_a_comparison();

        AssertTranslatedSql(
            """
SELECT "c"."Id", "c"."OtherTag", "c"."Tag"
FROM "ConvertedValuesTagged" AS "c"
WHERE "Compare"("c"."Tag", "c"."OtherTag") > 0
""");
    }

    public override async Task OrderBy_value_converted_like_the_default_by_a_plain_converter_logs_no_warning()
    {
        await base.OrderBy_value_converted_like_the_default_by_a_plain_converter_logs_no_warning();

        AssertSql(
            """
@p='1'

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY "c"."AddressWithPlainConverter"
LIMIT -1 OFFSET @p
""");
    }

    public override async Task Converting_a_provider_value_that_comes_out_of_a_subquery_is_logged()
    {
        await base.Converting_a_provider_value_that_comes_out_of_a_subquery_is_logged();

        AssertSql(
            """
SELECT "c0"."Id"
FROM (
    SELECT DISTINCT "c"."Id", "c"."EnumAsString"
    FROM "ConvertedValuesEntity" AS "c"
) AS "c0"
ORDER BY CASE "c0"."EnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
    ELSE CAST("c0"."EnumAsString" AS INTEGER)
END, "c0"."Id"
""");
    }

    public override async Task OrderBy_enum_as_string_with_text_that_is_not_a_name_or_a_number()
    {
        await base.OrderBy_enum_as_string_with_text_that_is_not_a_name_or_a_number();

        AssertSql(
            """
UPDATE "ConvertedValuesEntity" SET "OtherEnumAsString" = 'Retired' WHERE "Id" = 6
""",
            //
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY CASE "c"."OtherEnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
    ELSE CAST("c"."OtherEnumAsString" AS INTEGER)
END, "c"."Id"
""");
    }

    public override async Task OrderBy_bool_as_string_with_text_that_is_not_one_of_the_two_values()
    {
        await base.OrderBy_bool_as_string_with_text_that_is_not_one_of_the_two_values();

        AssertSql(
            """
UPDATE "ConvertedValuesEntity" SET "BoolAsString" = 'act' WHERE "Id" = 1
""",
            //
            """
UPDATE "ConvertedValuesEntity" SET "BoolAsString" = 'None' WHERE "Id" = 2
""",
            //
            """
UPDATE "ConvertedValuesEntity" SET "BoolAsString" = 'A' WHERE "Id" = 3
""",
            //
            """
SELECT "c"."Id", "c"."BoolAsString"
FROM "ConvertedValuesEntity" AS "c"
""",
            //
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY CASE
    WHEN "c"."BoolAsString" LIKE 'A%' OR "c"."BoolAsString" LIKE 'a%' THEN 1
    ELSE 0
END, "c"."Id"
""");
    }

    public override async Task Where_nullable_bool_as_int_equal_to_computed_bool()
    {
        await base.Where_nullable_bool_as_int_equal_to_computed_bool();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE CASE "c"."NullableBoolAsInt"
    WHEN 0 THEN 0
    WHEN 1 THEN 1
    ELSE CASE
        WHEN "c"."NullableBoolAsInt" IS NOT NULL THEN 0
    END
END = ("c"."Group" > 100)
""");
    }

    public override async Task Union_decimal_as_string_without_precision_and_with_precision()
    {
        await base.Union_decimal_as_string_without_precision_and_with_precision();

        AssertSql(
            """
SELECT "c"."DecimalAsStringWithoutPrecision" COLLATE "EF_DECIMAL" AS "c"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."Id" <= 5
UNION
SELECT "c0"."DecimalAsString" COLLATE "EF_DECIMAL" AS "c"
FROM "ConvertedValuesEntity" AS "c0"
WHERE "c0"."Id" <= 5
""");
    }

    // The amount is compared as the number of cents that is stored, so the 30 cents of the first row are greater than 0.5.
    protected override int[] IdsWithAmountAsCentsGreaterThanHalfOfId
        => [1, 2, 3, 4, 5, 6];

    // SQLite reads text that is no number as zero, which is the first value of the enum.
    protected override int[] IdsOrderedByEnumAsStringWithTextThatIsNotAName
        => [4, 6, 1, 2, 5, 3];

    // SQLite has no number that holds every ulong, so the names are ordered as they are stored.
    protected override int[] IdsOrderedByUlongEnumAsString
        => [1, 4, 2, 5, 3, 6];

    public override async Task Where_complex_type_equal_to_parameter()
    {
        await base.Where_complex_type_equal_to_parameter();

        AssertSql(
            """
@entity_equality_details_Amount='10.000' (Size = 6)
@entity_equality_details_Status='Zulu' (Size = 4)

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."Details_Amount" COLLATE "EF_DECIMAL" = @entity_equality_details_Amount COLLATE "EF_DECIMAL" AND "c"."Details_Status" = @entity_equality_details_Status
""");
    }

    public override async Task Where_json_collection_has_enum_as_string_greater_than_parameter()
    {
        await base.Where_json_collection_has_enum_as_string_greater_than_parameter();

        AssertSql(
            """
@value_gt1='Bravo' (Size = 5)

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE EXISTS (
    SELECT 1
    FROM (
        SELECT "j"."value" ->> 'Status' AS "Status"
        FROM json_each("c"."JsonItems", '$') AS "j"
    ) AS "j0"
    WHERE "j0"."Status" = @value_gt1)
""");
    }

    public override async Task Where_json_collection_has_decimal_as_string_equal_to_parameter()
    {
        await base.Where_json_collection_has_decimal_as_string_equal_to_parameter();

        AssertSql(
            """
@value='10.000'

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE EXISTS (
    SELECT 1
    FROM (
        SELECT "j"."value" ->> 'Amount' AS "Amount"
        FROM json_each("c"."JsonItems", '$') AS "j"
    ) AS "j0"
    WHERE "j0"."Amount" COLLATE "EF_DECIMAL" = @value)
""");
    }

    public override async Task Select_first_of_json_collection_ordered_by_enum_as_string()
    {
        await base.Select_first_of_json_collection_ordered_by_enum_as_string();

        AssertSql(
            """
SELECT (
    SELECT "j0"."Amount"
    FROM (
        SELECT "j"."value" ->> 'Amount' AS "Amount", "j"."value" ->> 'Status' AS "Status"
        FROM json_each("c"."JsonItems", '$') AS "j"
    ) AS "j0"
    ORDER BY CASE "j0"."Status"
        WHEN 'Zulu' THEN 0
        WHEN 'Alpha' THEN 1
        WHEN 'Mike' THEN 2
        WHEN 'Bravo' THEN 10
        ELSE CAST("j0"."Status" AS INTEGER)
    END, "j0"."Amount" COLLATE "EF_DECIMAL"
    LIMIT 1)
FROM "ConvertedValuesEntity" AS "c"
""");
    }

    public override async Task Where_two_enums_as_string_greater_than_the_same_parameter()
    {
        await base.Where_two_enums_as_string_greater_than_the_same_parameter();

        AssertSql(
            """
@value_gt1='Mike' (Size = 4)
@value_gt2='Bravo' (Size = 5)

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."EnumAsString" IN (@value_gt1, @value_gt2) AND "c"."OtherEnumAsString" IN (@value_gt1, @value_gt2)
""");
    }

    public override async Task Where_two_values_with_equal_maps_greater_than_the_same_parameter()
    {
        await base.Where_two_values_with_equal_maps_greater_than_the_same_parameter();

        AssertSql(
            """
@value_gt1='High' (Size = 4)

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."Level" = @value_gt1 AND "c"."OtherLevel" = @value_gt1
""");
    }

    public override async Task Where_enum_as_string_greater_than_parameter_with_another_parameter_named_like_its_list()
    {
        await base.Where_enum_as_string_greater_than_parameter_with_another_parameter_named_like_its_list();

        AssertSql(
            """
@value_gt_21='Mike' (Size = 4)
@value_gt_22='Bravo' (Size = 5)
@value_gt='2'

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."EnumAsString" IN (@value_gt_21, @value_gt_22) AND "c"."Id" >= @value_gt
""");
    }

    public override async Task Where_enum_as_string_greater_than_parameter_in_subquery_with_another_parameter_named_like_its_list()
    {
        await base.Where_enum_as_string_greater_than_parameter_in_subquery_with_another_parameter_named_like_its_list();

        AssertSql(
            """
@value_gt_21='Mike' (Size = 4)
@value_gt_22='Bravo' (Size = 5)
@value_gt='2'

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE EXISTS (
    SELECT 1
    FROM "ConvertedValuesEntity" AS "c0"
    WHERE "c0"."Group" = "c"."Group" AND "c0"."EnumAsString" IN (@value_gt_21, @value_gt_22)) AND "c"."Id" >= @value_gt
""");
    }

    public override async Task ExecuteUpdate_sets_unconverted_enum_to_enum_as_string()
    {
        await base.ExecuteUpdate_sets_unconverted_enum_to_enum_as_string();

        AssertSql(
            """
UPDATE "ConvertedValuesEntity" AS "c"
SET "UnconvertedEnum" = "c"."EnumAsString"
WHERE "c"."Id" = 1
""");
    }

    public override async Task ExecuteUpdate_sets_enum_as_string_to_unconverted_enum()
    {
        await base.ExecuteUpdate_sets_enum_as_string_to_unconverted_enum();

        AssertSql(
            """
UPDATE "ConvertedValuesEntity" AS "c"
SET "EnumAsString" = "c"."UnconvertedEnum"
WHERE "c"."Id" = 1
""");
    }

    public override async Task ExecuteUpdate_sets_DateTime_as_ticks_to_unconverted_DateTime()
    {
        await base.ExecuteUpdate_sets_DateTime_as_ticks_to_unconverted_DateTime();

        AssertSql(
            """
UPDATE "ConvertedValuesEntity" AS "c"
SET "DateTimeAsTicks" = "c"."UnconvertedDateTime"
WHERE "c"."Id" = 1
""");
    }

    public override async Task Where_decimal_as_string_with_more_decimals_than_its_scale_equal_to_parameter()
    {
        await base.Where_decimal_as_string_with_more_decimals_than_its_scale_equal_to_parameter();

        AssertSql(
            """
@value='1.000001'

SELECT "c"."Id"
FROM "ConvertedValuesEdge" AS "c"
WHERE "c"."DecimalAsString" COLLATE "EF_DECIMAL" = @value
ORDER BY "c"."Id"
""");
    }

    public override async Task GroupBy_decimal_as_string_with_more_decimals_than_its_scale()
    {
        await base.GroupBy_decimal_as_string_with_more_decimals_than_its_scale();

        AssertSql(
            """
SELECT COUNT(*)
FROM (
    SELECT "c"."DecimalAsString" COLLATE "EF_DECIMAL" AS "Key"
    FROM "ConvertedValuesEdge" AS "c"
) AS "c0"
GROUP BY "c0"."Key"
""");
    }

    public override async Task Where_DateTime_as_ticks_equal_to_unconverted_column_with_few_fraction_digits()
    {
        await base.Where_DateTime_as_ticks_equal_to_unconverted_column_with_few_fraction_digits();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEdge" AS "c"
WHERE "c"."DateTimeAsTicks" = (CAST(strftime('%s', "c"."UnconvertedDateTime") AS INTEGER) + 62135596800) * 10000000 + CAST(substr(substr("c"."UnconvertedDateTime", 21) || '0000000', 1, 7) AS INTEGER)
""");
    }

    public override async Task Where_DateTime_as_ticks_greater_than_or_equal_to_unconverted_column_with_few_fraction_digits()
    {
        await base.Where_DateTime_as_ticks_greater_than_or_equal_to_unconverted_column_with_few_fraction_digits();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEdge" AS "c"
WHERE "c"."DateTimeAsTicks" >= (CAST(strftime('%s', "c"."UnconvertedDateTime") AS INTEGER) + 62135596800) * 10000000 + CAST(substr(substr("c"."UnconvertedDateTime", 21) || '0000000', 1, 7) AS INTEGER)
""");
    }

    public override async Task Where_DateTime_as_ticks_equal_to_column_of_whole_milliseconds()
    {
        await base.Where_DateTime_as_ticks_equal_to_column_of_whole_milliseconds();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEdge" AS "c"
WHERE "c"."DateTimeAsTicks" = (CAST(strftime('%s', "c"."MillisecondDateTime") AS INTEGER) + 62135596800) * 10000000 + CAST(substr(substr("c"."MillisecondDateTime", 21) || '0000000', 1, 7) AS INTEGER)
""");
    }

    public override async Task Where_DateTime_as_ticks_equal_to_column_of_whole_minutes()
    {
        await base.Where_DateTime_as_ticks_equal_to_column_of_whole_minutes();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEdge" AS "c"
WHERE "c"."DateTimeAsTicks" = (CAST(strftime('%s', "c"."MinuteDateTime") AS INTEGER) + 62135596800) * 10000000 + CAST(substr(substr("c"."MinuteDateTime", 21) || '0000000', 1, 7) AS INTEGER)
""");
    }

    public override async Task Where_DateTime_as_ticks_equal_to_column_of_coarse_fractions()
    {
        await base.Where_DateTime_as_ticks_equal_to_column_of_coarse_fractions();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEdge" AS "c"
WHERE "c"."DateTimeAsTicks" = (CAST(strftime('%s', "c"."CoarseDateTime") AS INTEGER) + 62135596800) * 10000000 + CAST(substr(substr("c"."CoarseDateTime", 21) || '0000000', 1, 7) AS INTEGER)
""");
    }

    protected override string OrdinalCollation
        => "BINARY";

    public override async Task OrderBy_enum_as_string_with_collation_orders_provider_values()
    {
        await base.OrderBy_enum_as_string_with_collation_orders_provider_values();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY "c"."EnumAsString" COLLATE "BINARY", "c"."Id"
""");
    }

    public override async Task Where_number_stored_as_another_number_greater_than_computed_value_logs_a_warning()
    {
        await base.Where_number_stored_as_another_number_greater_than_computed_value_logs_a_warning();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."AmountAsCents" > ef_multiply(CAST("c"."Id" AS TEXT), '0.5')
ORDER BY "c"."Id"
""");
    }

    public override async Task Where_text_stored_as_other_text_equal_to_text_column_logs_a_warning()
    {
        await base.Where_text_stored_as_other_text_equal_to_text_column_logs_a_warning();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."PrefixedText" = "c"."PlainText" OR ("c"."PrefixedText" IS NULL AND "c"."PlainText" IS NULL)
""");
    }

    public override async Task Where_two_values_with_the_same_conversion_are_compared_as_stored()
    {
        await base.Where_two_values_with_the_same_conversion_are_compared_as_stored();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."PrefixedText" = "c"."OtherPrefixedText" OR ("c"."PrefixedText" IS NULL AND "c"."OtherPrefixedText" IS NULL)
""");
    }

    public override async Task Where_enum_as_string_with_collation_greater_than_parameter_compares_provider_values()
    {
        await base.Where_enum_as_string_with_collation_greater_than_parameter_compares_provider_values();

        AssertSql(
            """
@value='Bravo' (Nullable = false) (Size = 5)

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."EnumAsString" COLLATE "BINARY" > @value
""");
    }

    public override async Task Where_map_of_values_with_no_order_less_than_parameter_compares_provider_values()
    {
        await base.Where_map_of_values_with_no_order_less_than_parameter_compares_provider_values();

        AssertSql(
            """
@value='Low' (Size = 3)

SELECT "c"."Id"
FROM "ConvertedValuesOwner" AS "c"
WHERE "c"."Rank" < @value
""");
    }

    public override async Task Distinct_decimal_as_string_with_first_child()
    {
        await base.Distinct_decimal_as_string_with_first_child();

        AssertSql(
            """
SELECT "c1"."c", "c3"."Id", "c3"."ParentKey", "c3"."UnconvertedParentKey"
FROM (
    SELECT DISTINCT "c"."DecimalAsString" COLLATE "EF_DECIMAL" AS "c", "c"."DecimalKeyAsString"
    FROM "ConvertedValuesEntity" AS "c"
    WHERE "c"."Id" IN (1, 6)
) AS "c1"
LEFT JOIN (
    SELECT "c2"."Id", "c2"."ParentKey", "c2"."UnconvertedParentKey"
    FROM (
        SELECT "c0"."Id", "c0"."ParentKey", "c0"."UnconvertedParentKey", ROW_NUMBER() OVER(PARTITION BY "c0"."ParentKey" ORDER BY "c0"."Id") AS "row"
        FROM "ConvertedValuesChild" AS "c0"
    ) AS "c2"
    WHERE "c2"."row" <= 1
) AS "c3" ON "c1"."DecimalKeyAsString" = "c3"."ParentKey"
""");
    }

    public override async Task OrderBy_enum_as_string_of_TPH_hierarchy()
    {
        await base.OrderBy_enum_as_string_of_TPH_hierarchy();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesTphRoot" AS "c"
ORDER BY CASE "c"."EnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
    ELSE CAST("c"."EnumAsString" AS INTEGER)
END, "c"."Id"
""");
    }

    public override async Task Where_decimal_as_string_of_TPH_derived_type_equal_to_parameter()
    {
        await base.Where_decimal_as_string_of_TPH_derived_type_equal_to_parameter();

        AssertSql(
            """
@value='10'

SELECT "c"."Id"
FROM "ConvertedValuesTphRoot" AS "c"
WHERE "c"."Discriminator" = 'ConvertedValuesTphLeaf' AND "c"."DecimalAsString" COLLATE "EF_DECIMAL" = @value
""");
    }

    public override async Task Where_enum_as_string_of_TPH_hierarchy_greater_than_parameter()
    {
        await base.Where_enum_as_string_of_TPH_hierarchy_greater_than_parameter();

        AssertSql(
            """
@value_gt1='Mike' (Size = 4)
@value_gt2='Bravo' (Size = 5)

SELECT "c"."Id"
FROM "ConvertedValuesTphRoot" AS "c"
WHERE "c"."EnumAsString" IN (@value_gt1, @value_gt2)
""");
    }

    public override async Task OrderBy_enum_as_string_of_TPT_hierarchy()
    {
        await base.OrderBy_enum_as_string_of_TPT_hierarchy();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesTptRoot" AS "c"
ORDER BY CASE "c"."EnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
    ELSE CAST("c"."EnumAsString" AS INTEGER)
END, "c"."Id"
""");
    }

    public override async Task Where_decimal_as_string_of_TPT_derived_type_equal_to_parameter()
    {
        await base.Where_decimal_as_string_of_TPT_derived_type_equal_to_parameter();

        AssertSql(
            """
@value='10'

SELECT "c"."Id"
FROM "ConvertedValuesTptRoot" AS "c"
LEFT JOIN "ConvertedValuesTptLeaf" AS "c0" ON "c"."Id" = "c0"."Id"
WHERE "c0"."Id" IS NOT NULL AND "c0"."DecimalAsString" COLLATE "EF_DECIMAL" = @value
""");
    }

    public override async Task Where_enum_as_string_of_TPT_hierarchy_greater_than_parameter()
    {
        await base.Where_enum_as_string_of_TPT_hierarchy_greater_than_parameter();

        AssertSql(
            """
@value_gt1='Mike' (Size = 4)
@value_gt2='Bravo' (Size = 5)

SELECT "c"."Id"
FROM "ConvertedValuesTptRoot" AS "c"
WHERE "c"."EnumAsString" IN (@value_gt1, @value_gt2)
""");
    }

    public override async Task OrderBy_enum_as_string_of_TPC_hierarchy()
    {
        await base.OrderBy_enum_as_string_of_TPC_hierarchy();

        AssertSql(
            """
SELECT "u"."Id"
FROM (
    SELECT "c"."Id", "c"."EnumAsString"
    FROM "ConvertedValuesTpcRoot" AS "c"
    UNION ALL
    SELECT "c0"."Id", "c0"."EnumAsString"
    FROM "ConvertedValuesTpcLeaf" AS "c0"
) AS "u"
ORDER BY CASE "u"."EnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
    ELSE CAST("u"."EnumAsString" AS INTEGER)
END, "u"."Id"
""");
    }

    public override async Task Where_decimal_as_string_of_TPC_derived_type_equal_to_parameter()
    {
        await base.Where_decimal_as_string_of_TPC_derived_type_equal_to_parameter();

        AssertSql(
            """
@value='10'

SELECT "u"."Id"
FROM (
    SELECT "c"."Id", "c"."DecimalAsString"
    FROM "ConvertedValuesTpcLeaf" AS "c"
) AS "u"
WHERE "u"."DecimalAsString" COLLATE "EF_DECIMAL" = @value
""");
    }

    public override async Task Where_enum_as_string_of_TPC_hierarchy_greater_than_parameter()
    {
        await base.Where_enum_as_string_of_TPC_hierarchy_greater_than_parameter();

        AssertSql(
            """
@value_gt1='Mike' (Size = 4)
@value_gt2='Bravo' (Size = 5)

SELECT "u"."Id"
FROM (
    SELECT "c"."Id", "c"."EnumAsString"
    FROM "ConvertedValuesTpcRoot" AS "c"
    UNION ALL
    SELECT "c0"."Id", "c0"."EnumAsString"
    FROM "ConvertedValuesTpcLeaf" AS "c0"
) AS "u"
WHERE "u"."EnumAsString" IN (@value_gt1, @value_gt2)
""");
    }

    public override async Task OrderBy_enum_as_string_of_owned_type()
    {
        await base.OrderBy_enum_as_string_of_owned_type();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesOwner" AS "c"
ORDER BY CASE "c"."Owned_EnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
    ELSE CAST("c"."Owned_EnumAsString" AS INTEGER)
END, "c"."Id"
""");
    }

    public override async Task Where_decimal_as_string_of_owned_type_equal_to_parameter()
    {
        await base.Where_decimal_as_string_of_owned_type_equal_to_parameter();

        AssertSql(
            """
@value='10'

SELECT "c"."Id"
FROM "ConvertedValuesOwner" AS "c"
WHERE "c"."Owned_DecimalAsString" COLLATE "EF_DECIMAL" = @value
""");
    }

    public override async Task Where_owned_collection_has_enum_as_string_greater_than_parameter()
    {
        await base.Where_owned_collection_has_enum_as_string_greater_than_parameter();

        AssertSql(
            """
@value_gt1='Mike' (Size = 4)
@value_gt2='Bravo' (Size = 5)

SELECT "c"."Id"
FROM "ConvertedValuesOwner" AS "c"
WHERE EXISTS (
    SELECT 1
    FROM "ConvertedValuesOwner_OwnedItems" AS "c0"
    WHERE "c"."Id" = "c0"."ConvertedValuesOwnerId" AND "c0"."EnumAsString" IN (@value_gt1, @value_gt2))
""");
    }

    public override async Task Select_max_decimal_as_string_of_owned_collection()
    {
        await base.Select_max_decimal_as_string_of_owned_collection();

        AssertSql(
            """
SELECT (
    SELECT ef_max("c0"."DecimalAsString" COLLATE "EF_DECIMAL")
    FROM "ConvertedValuesOwner_OwnedItems" AS "c0"
    WHERE "c"."Id" = "c0"."ConvertedValuesOwnerId")
FROM "ConvertedValuesOwner" AS "c"
ORDER BY "c"."Id"
""");
    }

    public override async Task Where_decimal_as_string_key_of_TPC_hierarchy_equal_to_parameter()
    {
        await base.Where_decimal_as_string_key_of_TPC_hierarchy_equal_to_parameter();

        AssertSql(
            """
@value='1.5'

SELECT "u"."Group"
FROM (
    SELECT "c"."Key", "c"."Group"
    FROM "ConvertedValuesTpcKeyRoot" AS "c"
    UNION ALL
    SELECT "c0"."Key", "c0"."Group"
    FROM "ConvertedValuesTpcKeyLeaf" AS "c0"
) AS "u"
WHERE "u"."Key" COLLATE "EF_DECIMAL" = @value
""");
    }

    public override async Task Join_TPC_hierarchy_on_decimal_as_string_key()
    {
        await base.Join_TPC_hierarchy_on_decimal_as_string_key();

        AssertSql(
            """
SELECT "u"."Group" + "u0"."Group"
FROM (
    SELECT "c"."Key", "c"."Group"
    FROM "ConvertedValuesTpcKeyRoot" AS "c"
    UNION ALL
    SELECT "c0"."Key", "c0"."Group"
    FROM "ConvertedValuesTpcKeyLeaf" AS "c0"
) AS "u"
INNER JOIN (
    SELECT "c1"."Key", "c1"."Group"
    FROM "ConvertedValuesTpcKeyRoot" AS "c1"
    UNION ALL
    SELECT "c2"."Key", "c2"."Group"
    FROM "ConvertedValuesTpcKeyLeaf" AS "c2"
) AS "u0" ON "u"."Key" COLLATE "EF_DECIMAL" = "u0"."Key" COLLATE "EF_DECIMAL"
""");
    }

    public override async Task Inline_collection_of_enum_as_string_and_unconverted_enum_Contains_constant()
    {
        await base.Inline_collection_of_enum_as_string_and_unconverted_enum_Contains_constant();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE 1 IN (CASE "c"."EnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
    ELSE CAST("c"."EnumAsString" AS INTEGER)
END, "c"."UnconvertedEnum")
""");
    }

    public override async Task Inline_collection_of_unconverted_enum_and_enum_as_string_Contains_parameter()
    {
        await base.Inline_collection_of_unconverted_enum_and_enum_as_string_Contains_parameter();

        AssertSql(
            """
@value='1'

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE @value IN ("c"."UnconvertedEnum", CASE "c"."EnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
    ELSE CAST("c"."EnumAsString" AS INTEGER)
END)
""");
    }

    public override async Task Inline_collection_of_enums_as_string_Contains_compares_provider_values()
    {
        await base.Inline_collection_of_enums_as_string_Contains_compares_provider_values();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE 'Alpha' IN ("c"."EnumAsString", "c"."OtherEnumAsString")
""");
    }

    public override async Task Inline_collection_of_enum_as_string_and_unconverted_enum_Any_greater_than_constant()
    {
        await base.Inline_collection_of_enum_as_string_and_unconverted_enum_Any_greater_than_constant();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE EXISTS (
    SELECT 1
    FROM (SELECT CASE "c"."EnumAsString"
        WHEN 'Zulu' THEN 0
        WHEN 'Alpha' THEN 1
        WHEN 'Mike' THEN 2
        WHEN 'Bravo' THEN 10
        ELSE CAST("c"."EnumAsString" AS INTEGER)
    END AS "Value" UNION ALL VALUES ("c"."UnconvertedEnum")) AS "v"
    WHERE "v"."Value" > 2)
""");
    }

    public override async Task Inline_collection_of_bools_stored_differently_Contains_constant()
    {
        await base.Inline_collection_of_bools_stored_differently_Contains_constant();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE 1 IN (CASE
    WHEN "c"."BoolAsString" LIKE 'A%' OR "c"."BoolAsString" LIKE 'a%' THEN 1
    ELSE 0
END, CASE "c"."BoolAsSevenAndThree"
    WHEN 7 THEN 0
    WHEN 3 THEN 1
    ELSE 0
END)
""");
    }

    public override async Task Max_over_inline_collection_of_enums_as_string()
    {
        await base.Max_over_inline_collection_of_enums_as_string();

        AssertSql(
            """
SELECT max(CASE "c"."EnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
    ELSE CAST("c"."EnumAsString" AS INTEGER)
END, CASE "c"."OtherEnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
    ELSE CAST("c"."OtherEnumAsString" AS INTEGER)
END)
FROM "ConvertedValuesEntity" AS "c"
ORDER BY "c"."Id"
""");
    }

    public override async Task Min_over_inline_collection_of_enum_as_string_and_constant()
    {
        await base.Min_over_inline_collection_of_enum_as_string_and_constant();

        AssertSql(
            """
SELECT min(CASE "c"."EnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
    ELSE CAST("c"."EnumAsString" AS INTEGER)
END, 2)
FROM "ConvertedValuesEntity" AS "c"
ORDER BY "c"."Id"
""");
    }

    public override async Task Max_over_inline_collection_of_enum_as_string_and_unconverted_enum()
    {
        await base.Max_over_inline_collection_of_enum_as_string_and_unconverted_enum();

        AssertSql(
            """
SELECT max(CASE "c"."EnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
    ELSE CAST("c"."EnumAsString" AS INTEGER)
END, "c"."UnconvertedEnum")
FROM "ConvertedValuesEntity" AS "c"
ORDER BY "c"."Id"
""");
    }

    public override async Task Math_Max_of_int_as_string_and_unconverted_int()
    {
        await base.Math_Max_of_int_as_string_and_unconverted_int();

        AssertSql(
            """
SELECT max(CAST("c"."IntAsString" AS INTEGER), "c"."Id")
FROM "ConvertedValuesEntity" AS "c"
ORDER BY "c"."Id"
""");
    }

    public override async Task Math_Min_of_int_as_string_and_parameter()
    {
        await base.Math_Min_of_int_as_string_and_parameter();

        AssertSql(
            """
@value='9'

SELECT min(CAST("c"."IntAsString" AS INTEGER), @value)
FROM "ConvertedValuesEntity" AS "c"
ORDER BY "c"."Id"
""");
    }

    public override async Task Max_over_inline_collection_of_nullable_enum_as_string_logs_what_is_converted_in_the_query()
    {
        await base.Max_over_inline_collection_of_nullable_enum_as_string_logs_what_is_converted_in_the_query();

        AssertSql(
            """
SELECT (
    SELECT MAX(CASE "v"."Value"
        WHEN 'Zulu' THEN 0
        WHEN 'Alpha' THEN 1
        WHEN 'Mike' THEN 2
        WHEN 'Bravo' THEN 10
        ELSE CAST("v"."Value" AS INTEGER)
    END)
    FROM (SELECT "c"."NullableEnumAsString" AS "Value" UNION ALL VALUES ("c"."OtherEnumAsString")) AS "v")
FROM "ConvertedValuesEntity" AS "c"
ORDER BY "c"."Id"
""");
    }

    public override async Task Where_int_as_string_plus_constant_greater_than_constant()
    {
        await base.Where_int_as_string_plus_constant_greater_than_constant();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE CAST("c"."IntAsString" AS INTEGER) + 1 > 10
""");
    }

    public override async Task Select_int_as_string_plus_itself()
    {
        await base.Select_int_as_string_plus_itself();

        AssertSql(
            """
SELECT CAST("c"."IntAsString" AS INTEGER) + CAST("c"."IntAsString" AS INTEGER)
FROM "ConvertedValuesEntity" AS "c"
ORDER BY "c"."Id"
""");
    }

    public override async Task Select_text_concatenated_with_int_as_string()
    {
        await base.Select_text_concatenated_with_int_as_string();

        AssertSql(
            """
SELECT COALESCE("c"."PlainText", '') || "c"."IntAsString"
FROM "ConvertedValuesEntity" AS "c"
ORDER BY "c"."Id"
""");
    }

    public override void Where_decimal_without_format_plus_constant_logs_a_warning()
    {
        base.Where_decimal_without_format_plus_constant_logs_a_warning();

        Assert.Contains("DecimalWithoutFormat", TranslatedSql);
    }

    public override async Task Concat_enum_as_long_and_unconverted_enum()
    {
        await base.Concat_enum_as_long_and_unconverted_enum();

        AssertSql(
            """
SELECT "c"."EnumAsLong"
FROM "ConvertedValuesEntity" AS "c"
UNION ALL
SELECT "c0"."UnconvertedEnum" AS "EnumAsLong"
FROM "ConvertedValuesEntity" AS "c0"
""");
    }

    public override async Task Where_double_as_string_equal_to_parameter()
    {
        await base.Where_double_as_string_equal_to_parameter();

        AssertSql(
            """
@value='1E+300' (Nullable = false) (Size = 6)

SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE "c"."DoubleAsString" = @value
""");
    }

    protected override int ConversionsOfMaxOverTwoNullableValues
        => 1;

    public override async Task Greatest_of_enum_as_string_and_unconverted_enum()
    {
        await base.Greatest_of_enum_as_string_and_unconverted_enum();

        AssertSql(
            """
SELECT max(CASE "c"."EnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
    ELSE CAST("c"."EnumAsString" AS INTEGER)
END, "c"."UnconvertedEnum")
FROM "ConvertedValuesEntity" AS "c"
ORDER BY "c"."Id"
""");
    }

    public override async Task Least_of_enums_as_string()
    {
        await base.Least_of_enums_as_string();

        AssertSql(
            """
SELECT min(CASE "c"."EnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
    ELSE CAST("c"."EnumAsString" AS INTEGER)
END, CASE "c"."OtherEnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
    ELSE CAST("c"."OtherEnumAsString" AS INTEGER)
END)
FROM "ConvertedValuesEntity" AS "c"
ORDER BY "c"."Id"
""");
    }

    public override async Task Conditional_with_enum_as_string_and_unconverted_enum()
    {
        await base.Conditional_with_enum_as_string_and_unconverted_enum();

        AssertSql(
            """
SELECT CASE
    WHEN "c"."Id" > 3 THEN CASE "c"."EnumAsString"
        WHEN 'Zulu' THEN 0
        WHEN 'Alpha' THEN 1
        WHEN 'Mike' THEN 2
        WHEN 'Bravo' THEN 10
        ELSE CAST("c"."EnumAsString" AS INTEGER)
    END
    ELSE "c"."UnconvertedEnum"
END
FROM "ConvertedValuesEntity" AS "c"
ORDER BY "c"."Id"
""");
    }

    public override async Task Conditional_with_enum_as_string_and_unconverted_enum_equal_to_constant()
    {
        await base.Conditional_with_enum_as_string_and_unconverted_enum_equal_to_constant();

        AssertSql(
            """
SELECT "c"."Id"
FROM "ConvertedValuesEntity" AS "c"
WHERE CASE
    WHEN "c"."Id" > 3 THEN CASE "c"."EnumAsString"
        WHEN 'Zulu' THEN 0
        WHEN 'Alpha' THEN 1
        WHEN 'Mike' THEN 2
        WHEN 'Bravo' THEN 10
        ELSE CAST("c"."EnumAsString" AS INTEGER)
    END
    ELSE "c"."UnconvertedEnum"
END = 1
""");
    }

    public override async Task Conditional_with_enums_as_string_keeps_provider_values()
    {
        await base.Conditional_with_enums_as_string_keeps_provider_values();

        AssertSql(
            """
SELECT CASE
    WHEN "c"."Id" > 3 THEN "c"."EnumAsString"
    ELSE "c"."OtherEnumAsString"
END
FROM "ConvertedValuesEntity" AS "c"
ORDER BY "c"."Id"
""");
    }

    public override async Task Conditional_with_enum_as_string_and_constant_keeps_provider_values()
    {
        await base.Conditional_with_enum_as_string_and_constant_keeps_provider_values();

        AssertSql(
            """
SELECT CASE
    WHEN "c"."Id" > 3 THEN "c"."EnumAsString"
    ELSE 'Mike'
END
FROM "ConvertedValuesEntity" AS "c"
ORDER BY "c"."Id"
""");
    }

    public override async Task Coalesce_of_nullable_enum_as_string_and_unconverted_enum()
    {
        await base.Coalesce_of_nullable_enum_as_string_and_unconverted_enum();

        AssertSql(
            """
SELECT COALESCE(CASE "c"."NullableEnumAsString"
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
    ELSE CAST("c"."NullableEnumAsString" AS INTEGER)
END, "c"."UnconvertedEnum")
FROM "ConvertedValuesEntity" AS "c"
ORDER BY "c"."Id"
""");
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
