// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.Data.SqlClient;

namespace Microsoft.EntityFrameworkCore.Query;

#nullable disable

public class ConvertedValuesQuerySqlServerTest : ConvertedValuesQueryRelationalTestBase<ConvertedValuesQuerySqlServerTest.ConvertedValuesQuerySqlServerFixture>
{
    public ConvertedValuesQuerySqlServerTest(ConvertedValuesQuerySqlServerFixture fixture, ITestOutputHelper testOutputHelper)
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
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY CASE [c].[EnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[EnumAsString])
END, [c].[Id]
""");
    }

    public override async Task OrderByDescending_ThenBy_enum_as_string()
    {
        await base.OrderByDescending_ThenBy_enum_as_string();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY CASE [c].[OtherEnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[OtherEnumAsString])
END DESC, CASE [c].[EnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[EnumAsString])
END, [c].[Id]
""");
    }

    public override async Task OrderBy_enum_as_string_after_projection()
    {
        await base.OrderBy_enum_as_string_after_projection();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY CASE [c].[EnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[EnumAsString])
END, [c].[Id]
""");
    }

    public override async Task OrderBy_enum_as_string_Skip_Take()
    {
        await base.OrderBy_enum_as_string_Skip_Take();

        AssertSql(
            """
@p='1'
@p1='3'

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY CASE [c].[EnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[EnumAsString])
END, [c].[Id]
OFFSET @p ROWS FETCH NEXT @p1 ROWS ONLY
""");
    }

    public override async Task Where_enum_as_string_greater_than_constant()
    {
        await base.Where_enum_as_string_greater_than_constant();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[EnumAsString] IN (N'Mike', N'Bravo')
""");
    }

    public override async Task Where_enum_as_string_greater_than_parameter()
    {
        await base.Where_enum_as_string_greater_than_parameter();

        AssertSql(
            """
@value_gt1='Mike' (Size = 4000)
@value_gt2='Bravo' (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[EnumAsString] IN (@value_gt1, @value_gt2)
""");
    }

    public override async Task Where_parameter_less_than_or_equal_enum_as_string()
    {
        await base.Where_parameter_less_than_or_equal_enum_as_string();

        AssertSql(
            """
@value_ge1='Alpha' (Size = 4000)
@value_ge2='Mike' (Size = 4000)
@value_ge3='Bravo' (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[EnumAsString] IN (@value_ge1, @value_ge2, @value_ge3)
""");
    }

    public override async Task Where_coalesced_nullable_enum_as_string_greater_than_parameter()
    {
        await base.Where_coalesced_nullable_enum_as_string_greater_than_parameter();

        AssertSql(
            """
@value_gt1='Mike' (Size = 4000)
@value_gt2='Bravo' (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE COALESCE([c].[NullableEnumAsString], N'Mike') IN (@value_gt1, @value_gt2)
""");
    }

    public override async Task Where_enum_as_string_greater_than_enum_as_string_column()
    {
        await base.Where_enum_as_string_greater_than_enum_as_string_column();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE CASE [c].[EnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[EnumAsString])
END > CASE [c].[OtherEnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[OtherEnumAsString])
END
""");
    }

    public override async Task Where_enum_as_string_greater_than_unconverted_enum_column()
    {
        await base.Where_enum_as_string_greater_than_unconverted_enum_column();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE CASE [c].[EnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[EnumAsString])
END > [c].[UnconvertedEnum]
""");
    }

    public override async Task Where_enum_as_string_equal_to_unconverted_enum_column()
    {
        await base.Where_enum_as_string_equal_to_unconverted_enum_column();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE CASE [c].[EnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[EnumAsString])
END = [c].[UnconvertedEnum]
""");
    }

    public override async Task Where_enum_as_string_equal_to_parameter_compares_provider_values()
    {
        await base.Where_enum_as_string_equal_to_parameter_compares_provider_values();

        AssertSql(
            """
@value='Alpha' (Nullable = false) (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[EnumAsString] = @value
""");
    }

    public override async Task Max_enum_as_string()
    {
        await base.Max_enum_as_string();

        AssertSql(
            """
SELECT MAX(CASE [c].[EnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[EnumAsString])
END)
FROM [ConvertedValuesEntity] AS [c]
GROUP BY [c].[Group]
""");
    }

    public override async Task Min_enum_as_string()
    {
        await base.Min_enum_as_string();

        AssertSql(
            """
SELECT MIN(CASE [c].[EnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[EnumAsString])
END)
FROM [ConvertedValuesEntity] AS [c]
GROUP BY [c].[Group]
""");
    }

    public override async Task Max_nullable_enum_as_string()
    {
        await base.Max_nullable_enum_as_string();

        AssertSql(
            """
SELECT MAX(CASE [c].[NullableEnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[NullableEnumAsString])
END)
FROM [ConvertedValuesEntity] AS [c]
GROUP BY [c].[Group]
""");
    }

    public override async Task Where_enum_as_string_equal_to_Max_subquery()
    {
        await base.Where_enum_as_string_equal_to_Max_subquery();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE CASE [c].[EnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[EnumAsString])
END = (
    SELECT MAX(CASE [c0].[EnumAsString]
        WHEN N'Zulu' THEN 0
        WHEN N'Alpha' THEN 1
        WHEN N'Mike' THEN 2
        WHEN N'Bravo' THEN 10
        ELSE TRY_CONVERT(int, [c0].[EnumAsString])
    END)
    FROM [ConvertedValuesEntity] AS [c0])
""");
    }

    public override async Task OrderBy_int_as_string()
    {
        await base.OrderBy_int_as_string();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY TRY_CONVERT(int, [c].[IntAsString])
""");
    }

    public override async Task Where_int_as_string_greater_than_parameter()
    {
        await base.Where_int_as_string_greater_than_parameter();

        AssertSql(
            """
@value='9'

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE TRY_CONVERT(int, [c].[IntAsString]) > @value
""");
    }

    public override async Task Where_int_as_string_equal_to_parameter_compares_provider_values()
    {
        await base.Where_int_as_string_equal_to_parameter_compares_provider_values();

        AssertSql(
            """
@value='9' (Nullable = false) (Size = 64)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[IntAsString] = @value
""");
    }

    public override async Task Max_int_as_string()
    {
        await base.Max_int_as_string();

        AssertSql(
            """
SELECT MAX(TRY_CONVERT(int, [c].[IntAsString]))
FROM [ConvertedValuesEntity] AS [c]
GROUP BY [c].[Group]
""");
    }

    public override async Task OrderBy_decimal_as_string()
    {
        await base.OrderBy_decimal_as_string();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY TRY_CONVERT(decimal(30,5), [c].[DecimalAsString]), [c].[Id]
""");
    }

    public override async Task Where_decimal_as_string_greater_than_parameter()
    {
        await base.Where_decimal_as_string_greater_than_parameter();

        AssertSql(
            """
@value='10.0' (Precision = 30) (Scale = 5)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE TRY_CONVERT(decimal(30,5), [c].[DecimalAsString]) > @value
""");
    }

    public override async Task Max_decimal_as_string()
    {
        await base.Max_decimal_as_string();

        AssertSql(
            """
SELECT MAX(TRY_CONVERT(decimal(30,5), [c].[DecimalAsString]))
FROM [ConvertedValuesEntity] AS [c]
GROUP BY [c].[Group]
""");
    }

    public override async Task OrderBy_decimal_as_string_without_precision()
    {
        // A cast to decimal needs a precision and scale, and guessing them would round or overflow the values. Without them
        // the strings are ordered, as they were before converters described their provider values.
        await AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.DecimalAsStringWithoutPrecision).ThenBy(e => e.Id).Select(e => e.Id));

        Assert.Single(Fixture.ListLoggerFactory.Log, l => l.Id == CoreEventId.ProviderValueUsedInQueryWarning);

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY [c].[DecimalAsStringWithoutPrecision], [c].[Id]
""");
    }

    public override async Task OrderBy_DateTimeOffset_as_string()
    {
        await base.OrderBy_DateTimeOffset_as_string();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY TRY_CONVERT(datetimeoffset, [c].[DateTimeOffsetAsString]), [c].[Id]
""");
    }

    public override async Task Where_DateTimeOffset_as_string_greater_than_parameter()
    {
        await base.Where_DateTimeOffset_as_string_greater_than_parameter();

        AssertSql(
            """
@value='2020-01-01T12:15:00.0000000+00:00'

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE TRY_CONVERT(datetimeoffset, [c].[DateTimeOffsetAsString]) > @value
""");
    }

    public override async Task OrderBy_bool_as_string()
    {
        await base.OrderBy_bool_as_string();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY CASE
    WHEN [c].[BoolAsString] LIKE N'A%' OR [c].[BoolAsString] LIKE N'a%' THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END, [c].[Id]
""");
    }

    public override async Task OrderBy_DateTime_as_ticks_orders_provider_values()
    {
        await base.OrderBy_DateTime_as_ticks_orders_provider_values();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY [c].[DateTimeAsTicks]
""");
    }

    public override async Task OrderBy_value_converted_by_default_orders_provider_values()
    {
        await base.OrderBy_value_converted_by_default_orders_provider_values();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY [c].[Address]
""");
    }

    public override async Task OrderBy_DateTime_as_binary_orders_provider_values()
    {
        await base.OrderBy_DateTime_as_binary_orders_provider_values();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY [c].[DateTimeAsBinary]
""");
    }

    public override async Task Where_DateTime_as_binary_less_than_parameter_compares_provider_values()
    {
        await base.Where_DateTime_as_binary_less_than_parameter_compares_provider_values();

        AssertSql(
            """
@value='638396640000000000'

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[DateTimeAsBinary] < @value
""");
    }

    public override async Task Max_DateTime_as_binary_takes_the_greatest_provider_value()
    {
        await base.Max_DateTime_as_binary_takes_the_greatest_provider_value();

        AssertSql(
            """
SELECT MAX([c].[DateTimeAsBinary])
FROM [ConvertedValuesEntity] AS [c]
GROUP BY [c].[Group]
""");
    }

    public override async Task Where_decimal_as_string_equal_to_parameter_of_another_scale()
    {
        await base.Where_decimal_as_string_equal_to_parameter_of_another_scale();

        AssertSql(
            """
@value='10' (Precision = 30) (Scale = 5)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE TRY_CONVERT(decimal(30,5), [c].[DecimalAsString]) = @value
""");
    }

    public override async Task Where_decimal_as_string_not_equal_to_constant()
    {
        await base.Where_decimal_as_string_not_equal_to_constant();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE TRY_CONVERT(decimal(30,5), [c].[DecimalAsString]) <> 10.0
""");
    }

    public override async Task Where_decimal_as_string_Equals_parameter()
    {
        await base.Where_decimal_as_string_Equals_parameter();

        AssertSql(
            """
@value='10' (Precision = 30) (Scale = 5)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE TRY_CONVERT(decimal(30,5), [c].[DecimalAsString]) = @value
""");
    }

    public override async Task Where_decimal_as_string_static_Equals_parameter()
    {
        await base.Where_decimal_as_string_static_Equals_parameter();

        AssertSql(
            """
@value='10' (Precision = 30) (Scale = 5)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE TRY_CONVERT(decimal(30,5), [c].[DecimalAsString]) = @value
""");
    }

    public override async Task Where_decimal_as_string_equal_to_decimal_as_string_column()
    {
        await base.Where_decimal_as_string_equal_to_decimal_as_string_column();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE TRY_CONVERT(decimal(30,5), [c].[DecimalAsString]) = TRY_CONVERT(decimal(30,5), [c].[OtherDecimalAsString])
""");
    }

    public override async Task Contains_decimal_as_string_in_inline_values()
    {
        await base.Contains_decimal_as_string_in_inline_values();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE TRY_CONVERT(decimal(30,5), [c].[DecimalAsString]) IN (10.0, 2.125)
""");
    }

    public override async Task Contains_decimal_as_string_in_parameter_values()
    {
        await base.Contains_decimal_as_string_in_parameter_values();

        AssertSql(
            """
@values1='10' (Precision = 30) (Scale = 5)
@values2='2.1250' (Precision = 30) (Scale = 5)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE TRY_CONVERT(decimal(30,5), [c].[DecimalAsString]) IN (@values1, @values2)
""");
    }

    public override async Task Contains_enum_as_string_columns_in_inline_values_of_unconverted_enum()
    {
        await base.Contains_enum_as_string_columns_in_inline_values_of_unconverted_enum();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[UnconvertedEnum] IN (
    SELECT CASE [v].[Value]
        WHEN N'Zulu' THEN 0
        WHEN N'Alpha' THEN 1
        WHEN N'Mike' THEN 2
        WHEN N'Bravo' THEN 10
        ELSE TRY_CONVERT(int, [v].[Value])
    END
    FROM (VALUES ([c].[EnumAsString]), ([c].[OtherEnumAsString])) AS [v]([Value])
)
""");
    }

    public override async Task Contains_enum_as_string_in_inline_values_of_unconverted_enum_columns()
    {
        await base.Contains_enum_as_string_in_inline_values_of_unconverted_enum_columns();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE CASE [c].[EnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[EnumAsString])
END IN ([c].[UnconvertedEnum], 1)
""");
    }

    public override async Task Contains_enum_as_string_in_inline_values_of_enum_as_string_columns()
    {
        await base.Contains_enum_as_string_in_inline_values_of_enum_as_string_columns();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[EnumAsString] IN ([c].[OtherEnumAsString], [c].[EnumWithUnnamedValuesAsString])
""");
    }

    public override async Task Contains_decimal_without_format_in_inline_values_with_decimal_as_string_column_compares_provider_values()
    {
        await base.Contains_decimal_without_format_in_inline_values_with_decimal_as_string_column_compares_provider_values();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[DecimalWithoutFormat] IN ([c].[OtherDecimalAsString], N'2.125')
""");
    }

    public override async Task Contains_decimal_as_string_in_subquery()
    {
        await base.Contains_decimal_as_string_in_subquery();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE TRY_CONVERT(decimal(30,5), [c].[DecimalAsString]) IN (
    SELECT TRY_CONVERT(decimal(30,5), [c0].[DecimalAsString])
    FROM [ConvertedValuesEntity] AS [c0]
    WHERE [c0].[Id] <> [c].[Id]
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
    SELECT TRY_CONVERT(decimal(30,5), [c].[DecimalAsString]) AS [Key]
    FROM [ConvertedValuesEntity] AS [c]
) AS [c0]
GROUP BY [c0].[Key]
""");
    }

    public override async Task GroupBy_composite_key_with_decimal_as_string()
    {
        await base.GroupBy_composite_key_with_decimal_as_string();

        AssertSql(
            """
SELECT COUNT(*)
FROM (
    SELECT [c].[BoolAsString], TRY_CONVERT(decimal(30,5), [c].[DecimalAsString]) AS [DecimalAsString0]
    FROM [ConvertedValuesEntity] AS [c]
) AS [c0]
GROUP BY [c0].[BoolAsString], [c0].[DecimalAsString0]
""");
    }

    public override async Task Distinct_decimal_as_string()
    {
        await base.Distinct_decimal_as_string();

        AssertSql(
            """
SELECT DISTINCT TRY_CONVERT(decimal(30,5), [c].[DecimalAsString])
FROM [ConvertedValuesEntity] AS [c]
""");
    }

    public override async Task Union_decimal_as_string()
    {
        await base.Union_decimal_as_string();

        AssertSql(
            """
SELECT TRY_CONVERT(decimal(30,5), [c].[DecimalAsString]) AS [c]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[Group] = 1
UNION
SELECT TRY_CONVERT(decimal(30,5), [c0].[DecimalAsString]) AS [c]
FROM [ConvertedValuesEntity] AS [c0]
WHERE [c0].[Group] = 2
""");
    }

    public override async Task Concat_decimal_as_string_keeps_provider_values()
    {
        await base.Concat_decimal_as_string_keeps_provider_values();

        AssertSql(
            """
SELECT [c].[DecimalAsString]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[Group] = 1
UNION ALL
SELECT [c0].[DecimalAsString]
FROM [ConvertedValuesEntity] AS [c0]
WHERE [c0].[Group] = 2
""");
    }

    public override async Task Union_enum_as_string_keeps_provider_values()
    {
        await base.Union_enum_as_string_keeps_provider_values();

        AssertSql(
            """
SELECT [c].[EnumAsString]
FROM [ConvertedValuesEntity] AS [c]
UNION
SELECT [c0].[OtherEnumAsString] AS [EnumAsString]
FROM [ConvertedValuesEntity] AS [c0]
""");
    }

    public override async Task Concat_enum_as_string_and_unconverted_enum()
    {
        await base.Concat_enum_as_string_and_unconverted_enum();

        AssertSql(
            """
SELECT CASE [c].[EnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[EnumAsString])
END AS [c]
FROM [ConvertedValuesEntity] AS [c]
UNION ALL
SELECT [c0].[UnconvertedEnum] AS [c]
FROM [ConvertedValuesEntity] AS [c0]
""");
    }

    public override async Task Where_decimal_as_string_key_equal_to_parameter_compares_provider_values()
    {
        await base.Where_decimal_as_string_key_equal_to_parameter_compares_provider_values();

        AssertSql(
            """
@value='2.5' (Nullable = false) (Size = 64)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[DecimalKeyAsString] = @value
""");
    }

    public override async Task Where_enum_as_string_Equals_parameter_compares_provider_values()
    {
        await base.Where_enum_as_string_Equals_parameter_compares_provider_values();

        AssertSql(
            """
@value='Alpha' (Nullable = false) (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[EnumAsString] = @value
""");
    }

    public override async Task GroupBy_enum_as_string_groups_provider_values()
    {
        await base.GroupBy_enum_as_string_groups_provider_values();

        AssertSql(
            """
SELECT COUNT(*)
FROM [ConvertedValuesEntity] AS [c]
GROUP BY [c].[EnumAsString]
""");
    }

    public override async Task Where_DateTime_as_binary_equal_to_parameter_compares_provider_values()
    {
        await base.Where_DateTime_as_binary_equal_to_parameter_compares_provider_values();

        AssertSql(
            """
@value='637819671670000000'

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[DateTimeAsBinary] = @value
""");
    }

    public override async Task GroupBy_DateTime_as_binary_groups_provider_values()
    {
        await base.GroupBy_DateTime_as_binary_groups_provider_values();

        AssertSql(
            """
SELECT COUNT(*)
FROM [ConvertedValuesEntity] AS [c]
GROUP BY [c].[DateTimeAsBinary]
""");
    }

    public override async Task Where_value_without_preserved_equality_or_format_equal_to_parameter_compares_provider_values()
    {
        await base.Where_value_without_preserved_equality_or_format_equal_to_parameter_compares_provider_values();

        AssertSql(
            """
@value='10' (Nullable = false) (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[DecimalWithoutFormat] = @value
""");
    }

    public override async Task GroupBy_value_without_preserved_equality_or_format_groups_provider_values()
    {
        await base.GroupBy_value_without_preserved_equality_or_format_groups_provider_values();

        AssertSql(
            """
SELECT COUNT(*)
FROM [ConvertedValuesEntity] AS [c]
GROUP BY [c].[DecimalWithoutFormat]
""");
    }

    public override async Task Where_enum_as_string_less_than_or_equal_constant()
    {
        await base.Where_enum_as_string_less_than_or_equal_constant();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[EnumAsString] IN (N'Zulu', N'Alpha', N'Mike')
""");
    }

    public override async Task Where_enum_as_string_greater_than_greatest_constant()
    {
        await base.Where_enum_as_string_greater_than_greatest_constant();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE 0 = 1
""");
    }

    public override async Task Where_enum_as_string_between_two_parameters()
    {
        await base.Where_enum_as_string_between_two_parameters();

        AssertSql(
            """
@low_ge1='Alpha' (Size = 4000)
@low_ge2='Mike' (Size = 4000)
@low_ge3='Bravo' (Size = 4000)
@high_lt1='Zulu' (Size = 4000)
@high_lt2='Alpha' (Size = 4000)
@high_lt3='Mike' (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[EnumAsString] IN (@low_ge1, @low_ge2, @low_ge3) AND [c].[EnumAsString] IN (@high_lt1, @high_lt2, @high_lt3)
""");
    }

    public override async Task Where_enum_as_string_greater_than_computed_parameter()
    {
        await base.Where_enum_as_string_greater_than_computed_parameter();

        AssertSql(
            """
@p_gt1='Alpha' (Size = 4000)
@p_gt2='Mike' (Size = 4000)
@p_gt3='Bravo' (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[EnumAsString] IN (@p_gt1, @p_gt2, @p_gt3)
""");
    }

    public override async Task Where_nullable_enum_as_string_greater_than_parameter()
    {
        await base.Where_nullable_enum_as_string_greater_than_parameter();

        AssertSql(
            """
@value_gt1='Alpha' (Size = 4000)
@value_gt2='Mike' (Size = 4000)
@value_gt3='Bravo' (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[NullableEnumAsString] IN (@value_gt1, @value_gt2, @value_gt3)
""");
    }

    public override async Task Where_nullable_enum_as_string_greater_than_null_parameter()
    {
        await base.Where_nullable_enum_as_string_greater_than_null_parameter();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE 0 = 1
""");
    }

    public override async Task Where_enum_as_string_greater_than_parameter_executed_twice()
    {
        await base.Where_enum_as_string_greater_than_parameter_executed_twice();

        AssertSql(
            """
@value_gt1='Mike' (Size = 4000)
@value_gt2='Bravo' (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[EnumAsString] IN (@value_gt1, @value_gt2)
ORDER BY [c].[Id]
""",
            //
            """
@value_gt1='Bravo' (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[EnumAsString] = @value_gt1
ORDER BY [c].[Id]
""");
    }

    public override async Task Where_DateTime_as_ticks_less_than_UtcNow()
    {
        await base.Where_DateTime_as_ticks_less_than_UtcNow();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[DateTimeAsTicks] < DATEDIFF_BIG(microsecond, CAST('0001-01-01' AS datetime2), GETUTCDATE()) * CAST(10 AS bigint) + (DATEPART(nanosecond, GETUTCDATE()) % 1000) / 100
""");
    }

    public override async Task Where_DateTime_as_ticks_less_than_UtcNow_with_offset()
    {
        await base.Where_DateTime_as_ticks_less_than_UtcNow_with_offset();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[DateTimeAsTicks] < DATEDIFF_BIG(microsecond, CAST('0001-01-01' AS datetime2), DATEADD(day, CAST(-30.0E0 AS int), GETUTCDATE())) * CAST(10 AS bigint) + (DATEPART(nanosecond, DATEADD(day, CAST(-30.0E0 AS int), GETUTCDATE())) % 1000) / 100
""");
    }

    public override async Task Where_DateTime_as_ticks_less_than_unconverted_column()
    {
        await base.Where_DateTime_as_ticks_less_than_unconverted_column();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[DateTimeAsTicks] < DATEDIFF_BIG(microsecond, CAST('0001-01-01' AS datetime2), [c].[UnconvertedDateTime]) * CAST(10 AS bigint) + (DATEPART(nanosecond, [c].[UnconvertedDateTime]) % 1000) / 100
""");
    }

    public override async Task Where_unconverted_column_equal_to_DateTime_as_ticks()
    {
        await base.Where_unconverted_column_equal_to_DateTime_as_ticks();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE DATEDIFF_BIG(microsecond, CAST('0001-01-01' AS datetime2), [c].[UnconvertedDateTime]) * CAST(10 AS bigint) + (DATEPART(nanosecond, [c].[UnconvertedDateTime]) % 1000) / 100 = [c].[DateTimeAsTicks]
""");
    }

    public override async Task Contains_DateTime_as_ticks_in_unconverted_subquery()
    {
        await base.Contains_DateTime_as_ticks_in_unconverted_subquery();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[DateTimeAsTicks] IN (
    SELECT DATEDIFF_BIG(microsecond, CAST('0001-01-01' AS datetime2), [c0].[UnconvertedDateTime]) * CAST(10 AS bigint) + (DATEPART(nanosecond, [c0].[UnconvertedDateTime]) % 1000) / 100
    FROM [ConvertedValuesEntity] AS [c0]
)
""");
    }

    public override async Task Where_DateTime_as_ticks_less_than_parameter_compares_provider_values()
    {
        await base.Where_DateTime_as_ticks_less_than_parameter_compares_provider_values();

        AssertSql(
            """
@value='637765920000000000'

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[DateTimeAsTicks] < @value
""");
    }

    public override async Task Where_int_as_string_equal_to_computed_value()
    {
        await base.Where_int_as_string_equal_to_computed_value();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE TRY_CONVERT(int, [c].[IntAsString]) = [c].[Id] + 8
""");
    }

    public override async Task Where_enum_as_string_equal_to_computed_value()
    {
        await base.Where_enum_as_string_equal_to_computed_value();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE CASE [c].[EnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[EnumAsString])
END = [c].[Id] - 1
""");
    }

    public override void Where_DateTime_as_binary_equal_to_unconverted_column_logs_a_warning()
    {
        base.Where_DateTime_as_binary_equal_to_unconverted_column_logs_a_warning();

        AssertTranslatedSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[DateTimeAsBinary] = [c].[UnconvertedDateTime]
""");
    }

    public override async Task Converting_a_provider_value_is_logged_as_information()
    {
        await base.Converting_a_provider_value_is_logged_as_information();

        AssertSql(
            """
@p='2'

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY CASE [c].[EnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[EnumAsString])
END, [c].[Id]
OFFSET @p ROWS
""");
    }

    public override async Task Comparing_a_provider_value_through_a_value_list_logs_no_warning()
    {
        await base.Comparing_a_provider_value_through_a_value_list_logs_no_warning();

        AssertSql(
            """
@value_gt1='Alpha' (Size = 4000)
@value_gt2='Mike' (Size = 4000)
@value_gt3='Bravo' (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[EnumAsString] IN (@value_gt1, @value_gt2, @value_gt3) AND [c].[Id] > 1
""");
    }

    public override async Task Where_enum_as_string_compared_with_one_parameter_in_query_and_subquery()
    {
        await base.Where_enum_as_string_compared_with_one_parameter_in_query_and_subquery();

        AssertSql(
            """
@value_gt1='Mike' (Size = 4000)
@value_gt2='Bravo' (Size = 4000)
@value_lt1='Zulu' (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[EnumAsString] IN (@value_gt1, @value_gt2) AND EXISTS (
    SELECT 1
    FROM [ConvertedValuesEntity] AS [c0]
    WHERE [c0].[Group] = [c].[Group] AND [c0].[EnumAsString] = @value_lt1)
""");
    }

    public override async Task Where_enum_as_string_compared_with_one_parameter_twice()
    {
        await base.Where_enum_as_string_compared_with_one_parameter_twice();

        AssertSql(
            """
@value_gt1='Mike' (Size = 4000)
@value_gt2='Bravo' (Size = 4000)
@value_le1='Zulu' (Size = 4000)
@value_le2='Alpha' (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[EnumAsString] IN (@value_gt1, @value_gt2) AND [c].[OtherEnumAsString] IN (@value_le1, @value_le2)
""");
    }

    public override async Task Where_constant_less_than_enum_as_string()
    {
        await base.Where_constant_less_than_enum_as_string();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[EnumAsString] IN (N'Mike', N'Bravo')
""");
    }

    public override async Task Where_parameter_greater_than_enum_as_string()
    {
        await base.Where_parameter_greater_than_enum_as_string();

        AssertSql(
            """
@value_lt1='Zulu' (Size = 4000)
@value_lt2='Alpha' (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[EnumAsString] IN (@value_lt1, @value_lt2)
""");
    }

    public override async Task Where_parameter_greater_than_or_equal_enum_as_string()
    {
        await base.Where_parameter_greater_than_or_equal_enum_as_string();

        AssertSql(
            """
@value_le1='Zulu' (Size = 4000)
@value_le2='Alpha' (Size = 4000)
@value_le3='Mike' (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[EnumAsString] IN (@value_le1, @value_le2, @value_le3)
""");
    }

    public override async Task Where_not_nullable_enum_as_string_greater_than_parameter()
    {
        await base.Where_not_nullable_enum_as_string_greater_than_parameter();

        AssertSql(
            """
@value_gt1='Alpha' (Size = 4000)
@value_gt2='Mike' (Size = 4000)
@value_gt3='Bravo' (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[NullableEnumAsString] NOT IN (@value_gt1, @value_gt2, @value_gt3) OR [c].[NullableEnumAsString] IS NULL
""");
    }

    public override async Task Where_not_decimal_as_string_Equals_parameter()
    {
        await base.Where_not_decimal_as_string_Equals_parameter();

        AssertSql(
            """
@value='10' (Precision = 30) (Scale = 5)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE TRY_CONVERT(decimal(30,5), [c].[DecimalAsString]) <> @value
""");
    }

    public override async Task Where_int_as_string_CompareTo_constant()
    {
        await base.Where_int_as_string_CompareTo_constant();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE TRY_CONVERT(int, [c].[IntAsString]) > 9
""");
    }

    public override async Task Where_decimal_as_string_CompareTo_parameter()
    {
        await base.Where_decimal_as_string_CompareTo_parameter();

        AssertSql(
            """
@value='10.000' (Precision = 30) (Scale = 5)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE TRY_CONVERT(decimal(30,5), [c].[DecimalAsString]) = @value
""");
    }

    public override async Task Where_enum_as_string_CompareTo_parameter()
    {
        await base.Where_enum_as_string_CompareTo_parameter();

        AssertSql(
            """
@value='1'

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE CASE [c].[EnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[EnumAsString])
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
@value='9.5' (Precision = 30) (Scale = 5)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE TRY_CONVERT(decimal(30,5), [c].[DecimalAsString]) > @value
""");
    }

    public override void GroupBy_First_ordered_by_enum_as_string()
    {
        base.GroupBy_First_ordered_by_enum_as_string();

        AssertSql(
            """
SELECT [c0].[Id], [c0].[Address], [c0].[AddressAsBytes], [c0].[AddressWithPlainConverter], [c0].[AliasedEnumAsString], [c0].[AmountAsCents], [c0].[BoolAsNeinJa], [c0].[BoolAsSevenAndThree], [c0].[BoolAsString], [c0].[BoolAsYN], [c0].[ByteEnumAsString], [c0].[DateOnlyAsString], [c0].[DateTimeAsBinary], [c0].[DateTimeAsTicks], [c0].[DateTimeOffsetAsBinary], [c0].[DateTimeOffsetAsString], [c0].[Day], [c0].[DecimalAsString], [c0].[DecimalAsStringPrecisionOnly], [c0].[DecimalAsStringWithoutPrecision], [c0].[DecimalKeyAsString], [c0].[DecimalWithoutFormat], [c0].[DoubleAsString], [c0].[EnumAsLong], [c0].[EnumAsNonUnicodeString], [c0].[EnumAsString], [c0].[EnumWithNoNamesAsString], [c0].[EnumWithUnnamedValuesAsString], [c0].[FlagsEnumAsString], [c0].[Group], [c0].[GuidAsBytes], [c0].[GuidAsString], [c0].[IntAsLong], [c0].[IntAsString], [c0].[Level], [c0].[LongAsString], [c0].[NullableBoolAsInt], [c0].[NullableDecimalAsString], [c0].[NullableEnumAsString], [c0].[OtherDecimalAsString], [c0].[OtherEnumAsString], [c0].[OtherLevel], [c0].[OtherPrefixedText], [c0].[PlainText], [c0].[PrefixedText], [c0].[SecondEnumAsString], [c0].[TimeOnlyAsTicks], [c0].[TimeSpanAsTicks], [c0].[UlongEnumAsString], [c0].[UnconvertedDateTime], [c0].[UnconvertedEnum], [c0].[UnconvertedTimeSpan], [c0].[UndeclaredIntAsString], [c0].[Details_Amount], [c0].[Details_Status], [c0].[c], [c0].[c0]
FROM (
    SELECT [c].[Id], [c].[Address], [c].[AddressAsBytes], [c].[AddressWithPlainConverter], [c].[AliasedEnumAsString], [c].[AmountAsCents], [c].[BoolAsNeinJa], [c].[BoolAsSevenAndThree], [c].[BoolAsString], [c].[BoolAsYN], [c].[ByteEnumAsString], [c].[DateOnlyAsString], [c].[DateTimeAsBinary], [c].[DateTimeAsTicks], [c].[DateTimeOffsetAsBinary], [c].[DateTimeOffsetAsString], [c].[Day], [c].[DecimalAsString], [c].[DecimalAsStringPrecisionOnly], [c].[DecimalAsStringWithoutPrecision], [c].[DecimalKeyAsString], [c].[DecimalWithoutFormat], [c].[DoubleAsString], [c].[EnumAsLong], [c].[EnumAsNonUnicodeString], [c].[EnumAsString], [c].[EnumWithNoNamesAsString], [c].[EnumWithUnnamedValuesAsString], [c].[FlagsEnumAsString], [c].[Group], [c].[GuidAsBytes], [c].[GuidAsString], [c].[IntAsLong], [c].[IntAsString], [c].[Level], [c].[LongAsString], [c].[NullableBoolAsInt], [c].[NullableDecimalAsString], [c].[NullableEnumAsString], [c].[OtherDecimalAsString], [c].[OtherEnumAsString], [c].[OtherLevel], [c].[OtherPrefixedText], [c].[PlainText], [c].[PrefixedText], [c].[SecondEnumAsString], [c].[TimeOnlyAsTicks], [c].[TimeSpanAsTicks], [c].[UlongEnumAsString], [c].[UnconvertedDateTime], [c].[UnconvertedEnum], [c].[UnconvertedTimeSpan], [c].[UndeclaredIntAsString], [c].[Details_Amount], [c].[Details_Status], [c].[JsonDetails] AS [c], [c].[JsonItems] AS [c0], ROW_NUMBER() OVER(PARTITION BY [c].[Group] ORDER BY CASE [c].[EnumAsString]
        WHEN N'Zulu' THEN 0
        WHEN N'Alpha' THEN 1
        WHEN N'Mike' THEN 2
        WHEN N'Bravo' THEN 10
        ELSE TRY_CONVERT(int, [c].[EnumAsString])
    END) AS [row]
    FROM [ConvertedValuesEntity] AS [c]
) AS [c0]
WHERE [c0].[row] <= 1
""");
    }

    public override void GroupBy_MaxBy_enum_as_string()
    {
        base.GroupBy_MaxBy_enum_as_string();

        AssertSql(
            """
SELECT [c0].[Id], [c0].[Address], [c0].[AddressAsBytes], [c0].[AddressWithPlainConverter], [c0].[AliasedEnumAsString], [c0].[AmountAsCents], [c0].[BoolAsNeinJa], [c0].[BoolAsSevenAndThree], [c0].[BoolAsString], [c0].[BoolAsYN], [c0].[ByteEnumAsString], [c0].[DateOnlyAsString], [c0].[DateTimeAsBinary], [c0].[DateTimeAsTicks], [c0].[DateTimeOffsetAsBinary], [c0].[DateTimeOffsetAsString], [c0].[Day], [c0].[DecimalAsString], [c0].[DecimalAsStringPrecisionOnly], [c0].[DecimalAsStringWithoutPrecision], [c0].[DecimalKeyAsString], [c0].[DecimalWithoutFormat], [c0].[DoubleAsString], [c0].[EnumAsLong], [c0].[EnumAsNonUnicodeString], [c0].[EnumAsString], [c0].[EnumWithNoNamesAsString], [c0].[EnumWithUnnamedValuesAsString], [c0].[FlagsEnumAsString], [c0].[Group], [c0].[GuidAsBytes], [c0].[GuidAsString], [c0].[IntAsLong], [c0].[IntAsString], [c0].[Level], [c0].[LongAsString], [c0].[NullableBoolAsInt], [c0].[NullableDecimalAsString], [c0].[NullableEnumAsString], [c0].[OtherDecimalAsString], [c0].[OtherEnumAsString], [c0].[OtherLevel], [c0].[OtherPrefixedText], [c0].[PlainText], [c0].[PrefixedText], [c0].[SecondEnumAsString], [c0].[TimeOnlyAsTicks], [c0].[TimeSpanAsTicks], [c0].[UlongEnumAsString], [c0].[UnconvertedDateTime], [c0].[UnconvertedEnum], [c0].[UnconvertedTimeSpan], [c0].[UndeclaredIntAsString], [c0].[Details_Amount], [c0].[Details_Status], [c0].[c], [c0].[c0]
FROM (
    SELECT [c].[Id], [c].[Address], [c].[AddressAsBytes], [c].[AddressWithPlainConverter], [c].[AliasedEnumAsString], [c].[AmountAsCents], [c].[BoolAsNeinJa], [c].[BoolAsSevenAndThree], [c].[BoolAsString], [c].[BoolAsYN], [c].[ByteEnumAsString], [c].[DateOnlyAsString], [c].[DateTimeAsBinary], [c].[DateTimeAsTicks], [c].[DateTimeOffsetAsBinary], [c].[DateTimeOffsetAsString], [c].[Day], [c].[DecimalAsString], [c].[DecimalAsStringPrecisionOnly], [c].[DecimalAsStringWithoutPrecision], [c].[DecimalKeyAsString], [c].[DecimalWithoutFormat], [c].[DoubleAsString], [c].[EnumAsLong], [c].[EnumAsNonUnicodeString], [c].[EnumAsString], [c].[EnumWithNoNamesAsString], [c].[EnumWithUnnamedValuesAsString], [c].[FlagsEnumAsString], [c].[Group], [c].[GuidAsBytes], [c].[GuidAsString], [c].[IntAsLong], [c].[IntAsString], [c].[Level], [c].[LongAsString], [c].[NullableBoolAsInt], [c].[NullableDecimalAsString], [c].[NullableEnumAsString], [c].[OtherDecimalAsString], [c].[OtherEnumAsString], [c].[OtherLevel], [c].[OtherPrefixedText], [c].[PlainText], [c].[PrefixedText], [c].[SecondEnumAsString], [c].[TimeOnlyAsTicks], [c].[TimeSpanAsTicks], [c].[UlongEnumAsString], [c].[UnconvertedDateTime], [c].[UnconvertedEnum], [c].[UnconvertedTimeSpan], [c].[UndeclaredIntAsString], [c].[Details_Amount], [c].[Details_Status], [c].[JsonDetails] AS [c], [c].[JsonItems] AS [c0], ROW_NUMBER() OVER(PARTITION BY [c].[Group] ORDER BY CASE [c].[EnumAsString]
        WHEN N'Zulu' THEN 0
        WHEN N'Alpha' THEN 1
        WHEN N'Mike' THEN 2
        WHEN N'Bravo' THEN 10
        ELSE TRY_CONVERT(int, [c].[EnumAsString])
    END DESC) AS [row]
    FROM [ConvertedValuesEntity] AS [c]
) AS [c0]
WHERE [c0].[row] <= 1
""");
    }

    public override async Task Where_double_as_string_not_equal_to_constant_with_NaN()
    {
        await base.Where_double_as_string_not_equal_to_constant_with_NaN();

        AssertSql(
            """
@p0='{"Amount":"1","Status":"Zulu"}' (Nullable = false) (Size = 4000)
@p1='[{"Amount":"1","Status":"Zulu"},{"Amount":"1","Status":"Zulu"}]' (Nullable = false) (Size = 4000)
@p2='7'
@p3='10.0.1.2' (Size = 45)
@p4='0x0A000102' (Size = 16)
@p5='10.0.1.2' (Size = 4000)
@p6='Beta' (Nullable = false) (Size = 4000)
@p7='875'
@p8='ja' (Nullable = false) (Size = 4)
@p9='7'
@p10='Active' (Nullable = false) (Size = 6)
@p11='Y' (Nullable = false) (Size = 1)
@p12='Low' (Nullable = false) (Size = 4000)
@p13='2023-08-01' (Nullable = false) (Size = 10)
@p14='630877431670000000'
@p15='630877431678641969'
@p16='1304853774336000420'
@p17='2020-01-01 13:00:00+01:00' (Nullable = false) (Size = 48)
@p18='0001-01-01T00:00:00.0000000' (DbType = Date)
@p19='1' (Nullable = false) (Size = 64)
@p20='1' (Nullable = false) (Size = 64)
@p21='1' (Nullable = false) (Size = 64)
@p22='7.5' (Nullable = false) (Size = 64)
@p23='1' (Nullable = false) (Size = 4000)
@p24='NaN' (Nullable = false) (Size = 64)
@p25='0'
@p26='Zulu' (Nullable = false) (Size = 20) (DbType = AnsiString)
@p27='Zulu' (Nullable = false) (Size = 4000)
@p28='1' (Nullable = false) (Size = 4000)
@p29='Zulu' (Nullable = false) (Size = 4000)
@p30='Write, Read' (Nullable = false) (Size = 4000)
@p31='2'
@p32='0x07000000000000000000000000000000' (Nullable = false) (Size = 16)
@p33='00000007-0000-0000-0000-000000000000' (Nullable = false) (Size = 36)
@p34='1'
@p35='1' (Nullable = false) (Size = 64)
@p36='High' (Nullable = false) (Size = 4000)
@p37='21' (Nullable = false) (Size = 64)
@p38='1' (Nullable = true)
@p39='1' (Size = 64)
@p40=NULL (Size = 4000)
@p41='2' (Nullable = false) (Size = 64)
@p42='Zulu' (Nullable = false) (Size = 4000)
@p43='High' (Nullable = false) (Size = 4000)
@p44='x:T1' (Size = 4000)
@p45='T7' (Size = 4000)
@p46='x:T7' (Size = 4000)
@p47='One' (Nullable = false) (Size = 4000)
@p48='198000000000'
@p49='4200000000'
@p50='Apple' (Nullable = false) (Size = 4000)
@p51='2000-03-04T05:06:07.8641970'
@p52='0'
@p53='00:00:00'
@p54='1' (Nullable = false) (Size = 4000)
@p55='1' (Size = 64)
@p56='Zulu' (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [ConvertedValuesEntity] ([JsonDetails], [JsonItems], [Id], [Address], [AddressAsBytes], [AddressWithPlainConverter], [AliasedEnumAsString], [AmountAsCents], [BoolAsNeinJa], [BoolAsSevenAndThree], [BoolAsString], [BoolAsYN], [ByteEnumAsString], [DateOnlyAsString], [DateTimeAsBinary], [DateTimeAsTicks], [DateTimeOffsetAsBinary], [DateTimeOffsetAsString], [Day], [DecimalAsString], [DecimalAsStringPrecisionOnly], [DecimalAsStringWithoutPrecision], [DecimalKeyAsString], [DecimalWithoutFormat], [DoubleAsString], [EnumAsLong], [EnumAsNonUnicodeString], [EnumAsString], [EnumWithNoNamesAsString], [EnumWithUnnamedValuesAsString], [FlagsEnumAsString], [Group], [GuidAsBytes], [GuidAsString], [IntAsLong], [IntAsString], [Level], [LongAsString], [NullableBoolAsInt], [NullableDecimalAsString], [NullableEnumAsString], [OtherDecimalAsString], [OtherEnumAsString], [OtherLevel], [OtherPrefixedText], [PlainText], [PrefixedText], [SecondEnumAsString], [TimeOnlyAsTicks], [TimeSpanAsTicks], [UlongEnumAsString], [UnconvertedDateTime], [UnconvertedEnum], [UnconvertedTimeSpan], [UndeclaredIntAsString], [Details_Amount], [Details_Status])
VALUES (@p0, @p1, @p2, @p3, @p4, @p5, @p6, @p7, @p8, @p9, @p10, @p11, @p12, @p13, @p14, @p15, @p16, @p17, @p18, @p19, @p20, @p21, @p22, @p23, @p24, @p25, @p26, @p27, @p28, @p29, @p30, @p31, @p32, @p33, @p34, @p35, @p36, @p37, @p38, @p39, @p40, @p41, @p42, @p43, @p44, @p45, @p46, @p47, @p48, @p49, @p50, @p51, @p52, @p53, @p54, @p55, @p56);
""",
            //
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[DoubleAsString] <> N'9'
ORDER BY [c].[Id]
""");
    }

    public override async Task Where_byte_enum_as_string_less_than_number_out_of_its_range()
    {
        await base.Where_byte_enum_as_string_less_than_number_out_of_its_range();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[ByteEnumAsString] IN (N'Low', N'High')
""");
    }

    public override async Task Where_byte_enum_as_string_greater_than_parameter_as_number()
    {
        await base.Where_byte_enum_as_string_greater_than_parameter_as_number();

        AssertSql(
            """
@value_gt1='High' (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[ByteEnumAsString] = @value_gt1
""");
    }

    public override void Distinct_decimal_as_string_then_collection()
    {
        base.Distinct_decimal_as_string_then_collection();

        AssertSql(
            """
SELECT [c0].[DecimalAsString], [c0].[Group], [c1].[Id]
FROM (
    SELECT DISTINCT TRY_CONVERT(decimal(30,5), [c].[DecimalAsString]) AS [DecimalAsString], [c].[Group]
    FROM [ConvertedValuesEntity] AS [c]
) AS [c0]
LEFT JOIN [ConvertedValuesEntity] AS [c1] ON [c0].[Group] = [c1].[Group]
ORDER BY [c0].[DecimalAsString], [c0].[Group]
""");
    }

    public override void GroupBy_decimal_as_string_then_collection()
    {
        base.GroupBy_decimal_as_string_then_collection();

        AssertSql(
            """
SELECT [c2].[Key], [c3].[Id]
FROM (
    SELECT [c0].[Key]
    FROM (
        SELECT TRY_CONVERT(decimal(30,5), [c].[DecimalAsString]) AS [Key]
        FROM [ConvertedValuesEntity] AS [c]
    ) AS [c0]
    GROUP BY [c0].[Key]
) AS [c2]
OUTER APPLY (
    SELECT [c1].[Id]
    FROM [ConvertedValuesEntity] AS [c1]
    WHERE TRY_CONVERT(decimal(30,5), [c1].[DecimalAsString]) = [c2].[Key]
) AS [c3]
ORDER BY [c2].[Key]
""");
    }

    public override async Task Where_nullable_bool_as_int_equal_to_bool_as_string_converts_both()
    {
        await base.Where_nullable_bool_as_int_equal_to_bool_as_string_converts_both();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE CASE [c].[NullableBoolAsInt]
    WHEN 0 THEN CAST(0 AS bit)
    WHEN 1 THEN CAST(1 AS bit)
    ELSE CASE
        WHEN [c].[NullableBoolAsInt] IS NOT NULL THEN CAST(0 AS bit)
    END
END = CASE
    WHEN [c].[BoolAsString] LIKE N'A%' OR [c].[BoolAsString] LIKE N'a%' THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END
""");
    }

    public override async Task Where_int_as_string_equal_to_int_as_string_that_declares_nothing_compares_provider_values()
    {
        await base.Where_int_as_string_equal_to_int_as_string_that_declares_nothing_compares_provider_values();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[IntAsString] = [c].[UndeclaredIntAsString]
""");
    }

    public override void Where_DateTime_as_ticks_equal_to_DateTime_as_binary_logs_a_warning()
    {
        base.Where_DateTime_as_ticks_equal_to_DateTime_as_binary_logs_a_warning();

        AssertTranslatedSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[DateTimeAsTicks] = [c].[DateTimeAsBinary]
""");
    }

    public override async Task ExecuteDelete_where_enum_as_string_greater_than_parameter()
    {
        await base.ExecuteDelete_where_enum_as_string_greater_than_parameter();

        AssertSql(
            """
@value_gt1='Mike' (Size = 4000)
@value_gt2='Bravo' (Size = 4000)

SET NOCOUNT OFF;
DELETE FROM [c]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[EnumAsString] IN (@value_gt1, @value_gt2)
""",
            //
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY [c].[Id]
""");
    }

    public override async Task Where_enum_as_string_of_navigation_greater_than_parameter_joins_on_provider_values()
    {
        await base.Where_enum_as_string_of_navigation_greater_than_parameter_joins_on_provider_values();

        AssertSql(
            """
@value_gt1='Alpha' (Size = 4000)
@value_gt2='Mike' (Size = 4000)
@value_gt3='Bravo' (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesChild] AS [c]
INNER JOIN [ConvertedValuesEntity] AS [c0] ON [c].[ParentKey] = [c0].[DecimalKeyAsString]
WHERE [c0].[EnumAsString] IN (@value_gt1, @value_gt2, @value_gt3)
""");
    }

    public override async Task Include_collection_through_decimal_as_string_key()
    {
        await base.Include_collection_through_decimal_as_string_key();

        AssertSql(
            """
SELECT [c].[Id], [c].[Address], [c].[AddressAsBytes], [c].[AddressWithPlainConverter], [c].[AliasedEnumAsString], [c].[AmountAsCents], [c].[BoolAsNeinJa], [c].[BoolAsSevenAndThree], [c].[BoolAsString], [c].[BoolAsYN], [c].[ByteEnumAsString], [c].[DateOnlyAsString], [c].[DateTimeAsBinary], [c].[DateTimeAsTicks], [c].[DateTimeOffsetAsBinary], [c].[DateTimeOffsetAsString], [c].[Day], [c].[DecimalAsString], [c].[DecimalAsStringPrecisionOnly], [c].[DecimalAsStringWithoutPrecision], [c].[DecimalKeyAsString], [c].[DecimalWithoutFormat], [c].[DoubleAsString], [c].[EnumAsLong], [c].[EnumAsNonUnicodeString], [c].[EnumAsString], [c].[EnumWithNoNamesAsString], [c].[EnumWithUnnamedValuesAsString], [c].[FlagsEnumAsString], [c].[Group], [c].[GuidAsBytes], [c].[GuidAsString], [c].[IntAsLong], [c].[IntAsString], [c].[Level], [c].[LongAsString], [c].[NullableBoolAsInt], [c].[NullableDecimalAsString], [c].[NullableEnumAsString], [c].[OtherDecimalAsString], [c].[OtherEnumAsString], [c].[OtherLevel], [c].[OtherPrefixedText], [c].[PlainText], [c].[PrefixedText], [c].[SecondEnumAsString], [c].[TimeOnlyAsTicks], [c].[TimeSpanAsTicks], [c].[UlongEnumAsString], [c].[UnconvertedDateTime], [c].[UnconvertedEnum], [c].[UnconvertedTimeSpan], [c].[UndeclaredIntAsString], [c].[Details_Amount], [c].[Details_Status], [c].[JsonDetails], [c].[JsonItems], [c0].[Id], [c0].[ParentKey], [c0].[UnconvertedParentKey]
FROM [ConvertedValuesEntity] AS [c]
LEFT JOIN [ConvertedValuesChild] AS [c0] ON [c].[DecimalKeyAsString] = [c0].[ParentKey]
ORDER BY [c].[Id]
""");
    }

    public override async Task Join_on_decimal_as_string_key_and_unconverted_column_compares_provider_values()
    {
        await base.Join_on_decimal_as_string_key_and_unconverted_column_compares_provider_values();

        AssertSql(
            """
SELECT [c0].[Id]
FROM [ConvertedValuesEntity] AS [c]
INNER JOIN [ConvertedValuesChild] AS [c0] ON [c].[DecimalKeyAsString] = [c0].[UnconvertedParentKey]
""");
    }

    public override async Task OrderBy_enum_as_string_with_collection_projection()
    {
        await base.OrderBy_enum_as_string_with_collection_projection();

        AssertSql(
            """
SELECT [c].[Id], [c0].[Id]
FROM [ConvertedValuesEntity] AS [c]
LEFT JOIN [ConvertedValuesChild] AS [c0] ON [c].[DecimalKeyAsString] = [c0].[ParentKey]
ORDER BY CASE [c].[EnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[EnumAsString])
END, [c].[Id], [c0].[Id]
""");
    }

    public override async Task OrderBy_enum_as_string_with_collection_projection_split()
    {
        await base.OrderBy_enum_as_string_with_collection_projection_split();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY CASE [c].[EnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[EnumAsString])
END, [c].[Id]
""",
            //
            """
SELECT [c2].[Id], [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
INNER JOIN [ConvertedValuesChild] AS [c2] ON [c].[DecimalKeyAsString] = [c2].[ParentKey]
ORDER BY CASE [c].[EnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[EnumAsString])
END, [c].[Id], [c2].[Id]
""");
    }

    public override async Task Provider_value_events_carry_the_property_and_the_converter()
    {
        await base.Provider_value_events_carry_the_property_and_the_converter();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY CASE [c].[EnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[EnumAsString])
END DESC, [c].[Id]
""",
            //
            """
SELECT [c0].[Id]
FROM (
    SELECT DISTINCT [c].[Id], [c].[EnumAsString]
    FROM [ConvertedValuesEntity] AS [c]
) AS [c0]
ORDER BY CASE [c0].[EnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c0].[EnumAsString])
END DESC, [c0].[Id]
""");
    }

    public override async Task OrderBy_ulong_enum_as_string()
    {
        await base.OrderBy_ulong_enum_as_string();

        AssertProviderValueEvents(converted: true, usedAsStored: false);

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY CASE [c].[UlongEnumAsString]
    WHEN N'Zebra' THEN 1.0
    WHEN N'Apple' THEN 2.0
    WHEN N'Mango' THEN 18446744073709551615.0
    ELSE TRY_CONVERT(decimal(20,0), [c].[UlongEnumAsString])
END, [c].[Id]
""");
    }

    public override async Task Where_ulong_enum_as_string_greater_than_parameter()
    {
        await base.Where_ulong_enum_as_string_greater_than_parameter();

        AssertSql(
            """
@value_gt1='Apple' (Size = 4000)
@value_gt2='Mango' (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[UlongEnumAsString] IN (@value_gt1, @value_gt2)
""");
    }

    public override async Task OrderBy_enum_with_no_names_as_string()
    {
        await base.OrderBy_enum_with_no_names_as_string();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY TRY_CONVERT(int, [c].[EnumWithNoNamesAsString]), [c].[Id]
""");
    }

    public override async Task Where_enum_as_string_greater_than_parameter_that_has_no_name()
    {
        await base.Where_enum_as_string_greater_than_parameter_that_has_no_name();

        AssertSql(
            """
@value_gt1='Bravo' (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[EnumAsString] = @value_gt1
""");
    }

    public override async Task Where_enum_as_string_greater_than_constant_that_has_no_name()
    {
        await base.Where_enum_as_string_greater_than_constant_that_has_no_name();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[EnumAsString] = N'Bravo'
""");
    }

    public override async Task Where_aliased_enum_as_string_less_than_constant()
    {
        await base.Where_aliased_enum_as_string_less_than_constant();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[AliasedEnumAsString] IN (N'Zeta', N'Alias')
""");
    }

    public override async Task Where_enum_as_string_and_another_greater_than_one_parameter()
    {
        await base.Where_enum_as_string_and_another_greater_than_one_parameter();

        AssertSql(
            """
@value_gt1='Mike' (Size = 4000)
@value_gt2='Bravo' (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[EnumAsString] IN (@value_gt1, @value_gt2) AND [c].[OtherEnumAsString] IN (@value_gt1, @value_gt2)
""");
    }

    public override async Task Contains_nullable_decimal_as_string_in_parameter_values_with_null()
    {
        await base.Contains_nullable_decimal_as_string_in_parameter_values_with_null();

        AssertSql(
            """
@values1='10' (Precision = 30) (Scale = 5)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[NullableDecimalAsString] IS NULL OR TRY_CONVERT(decimal(30,5), [c].[NullableDecimalAsString]) = @values1
""");
    }

    public override async Task Where_nullable_decimal_as_string_equal_to_decimal_as_string()
    {
        await base.Where_nullable_decimal_as_string_equal_to_decimal_as_string();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE TRY_CONVERT(decimal(30,5), [c].[NullableDecimalAsString]) = TRY_CONVERT(decimal(30,5), [c].[DecimalAsString])
""");
    }

    public override async Task Where_nullable_decimal_as_string_not_equal_to_decimal_as_string()
    {
        await base.Where_nullable_decimal_as_string_not_equal_to_decimal_as_string();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE TRY_CONVERT(decimal(30,5), [c].[NullableDecimalAsString]) <> TRY_CONVERT(decimal(30,5), [c].[DecimalAsString]) OR [c].[NullableDecimalAsString] IS NULL
""");
    }

    public override async Task Where_nullable_enum_as_string_less_than_or_equal_enum_as_string()
    {
        await base.Where_nullable_enum_as_string_less_than_or_equal_enum_as_string();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE CASE [c].[NullableEnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[NullableEnumAsString])
END <= CASE [c].[EnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[EnumAsString])
END
""");
    }

    public override async Task Select_nullable_enum_as_string_greater_than_parameter()
    {
        await base.Select_nullable_enum_as_string_greater_than_parameter();

        AssertSql(
            """
@value_gt1='Alpha' (Size = 4000)
@value_gt2='Mike' (Size = 4000)
@value_gt3='Bravo' (Size = 4000)

SELECT [c].[Id], CASE
    WHEN [c].[NullableEnumAsString] IN (@value_gt1, @value_gt2, @value_gt3) AND [c].[NullableEnumAsString] IS NOT NULL THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END AS [Greater]
FROM [ConvertedValuesEntity] AS [c]
""");
    }

    public override async Task Select_decimal_as_string_equal_to_constant()
    {
        await base.Select_decimal_as_string_equal_to_constant();

        AssertSql(
            """
SELECT [c].[Id], CASE
    WHEN TRY_CONVERT(decimal(30,5), [c].[DecimalAsString]) = 10.0 THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END AS [Ten]
FROM [ConvertedValuesEntity] AS [c]
""");
    }

    public override async Task GroupBy_enum_as_string_ordered_by_key()
    {
        await base.GroupBy_enum_as_string_ordered_by_key();

        AssertSql(
            """
SELECT [c].[EnumAsString]
FROM [ConvertedValuesEntity] AS [c]
GROUP BY [c].[EnumAsString]
ORDER BY CASE [c].[EnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[EnumAsString])
END
""");
    }

    public override async Task Concat_decimal_as_string_then_OrderBy()
    {
        await base.Concat_decimal_as_string_then_OrderBy();

        AssertSql(
            """
SELECT [u].[DecimalAsString]
FROM (
    SELECT [c].[DecimalAsString]
    FROM [ConvertedValuesEntity] AS [c]
    UNION ALL
    SELECT [c0].[OtherDecimalAsString] AS [DecimalAsString]
    FROM [ConvertedValuesEntity] AS [c0]
) AS [u]
ORDER BY TRY_CONVERT(decimal(30,5), [u].[DecimalAsString])
""");
    }

    public override async Task Union_decimal_as_string_then_Where()
    {
        await base.Union_decimal_as_string_then_Where();

        AssertSql(
            """
SELECT [u].[c]
FROM (
    SELECT TRY_CONVERT(decimal(30,5), [c].[DecimalAsString]) AS [c]
    FROM [ConvertedValuesEntity] AS [c]
    UNION
    SELECT TRY_CONVERT(decimal(30,5), [c0].[OtherDecimalAsString]) AS [c]
    FROM [ConvertedValuesEntity] AS [c0]
) AS [u]
WHERE [u].[c] > 9.0
""");
    }

    public override async Task OrderBy_enum_as_string_ToString_orders_the_names()
    {
        await base.OrderBy_enum_as_string_ToString_orders_the_names();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY [c].[EnumAsString], [c].[Id]
""");
    }

    public override async Task OrderBy_address_as_bytes_orders_provider_values()
    {
        await base.OrderBy_address_as_bytes_orders_provider_values();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY [c].[AddressAsBytes]
""");
    }

    public override async Task OrderBy_Guid_as_bytes_orders_provider_values()
    {
        await base.OrderBy_Guid_as_bytes_orders_provider_values();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY [c].[GuidAsBytes]
""");
    }

    public override async Task Where_Guid_as_bytes_equal_to_parameter()
    {
        await base.Where_Guid_as_bytes_equal_to_parameter();

        AssertSql(
            """
@value='0x00010000000000000000000000000000' (Nullable = false) (Size = 16)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[GuidAsBytes] = @value
""");
    }

    public override async Task OrderBy_Guid_as_string_orders_provider_values()
    {
        await base.OrderBy_Guid_as_string_orders_provider_values();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY [c].[GuidAsString]
""");
    }

    public override async Task OrderBy_DateOnly_as_string_orders_provider_values()
    {
        await base.OrderBy_DateOnly_as_string_orders_provider_values();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY [c].[DateOnlyAsString]
""");
    }

    public override async Task OrderBy_DateTimeOffset_as_binary_orders_provider_values()
    {
        await base.OrderBy_DateTimeOffset_as_binary_orders_provider_values();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY [c].[DateTimeOffsetAsBinary]
""");
    }

    public override async Task OrderBy_bool_as_two_numbers_that_are_not_in_its_order()
    {
        await base.OrderBy_bool_as_two_numbers_that_are_not_in_its_order();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY CASE [c].[BoolAsSevenAndThree]
    WHEN 7 THEN CAST(0 AS bit)
    WHEN 3 THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END, [c].[Id]
""");
    }

    public override async Task OrderBy_long_as_string()
    {
        await base.OrderBy_long_as_string();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY TRY_CONVERT(bigint, [c].[LongAsString])
""");
    }

    public override async Task OrderBy_enum_as_long_orders_provider_values()
    {
        await base.OrderBy_enum_as_long_orders_provider_values();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY [c].[EnumAsLong], [c].[Id]
""");
    }

    public override async Task OrderBy_TimeOnly_as_ticks_orders_provider_values()
    {
        await base.OrderBy_TimeOnly_as_ticks_orders_provider_values();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY [c].[TimeOnlyAsTicks]
""");
    }

    public override void MaxBy_and_MinBy_enum_as_string()
    {
        base.MaxBy_and_MinBy_enum_as_string();

        AssertSql(
            """
SELECT TOP(1) [c].[Id], [c].[EnumAsString]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY CASE [c].[EnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[EnumAsString])
END DESC
""",
            //
            """
SELECT TOP(1) [c].[Id], [c].[EnumAsString]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY CASE [c].[EnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[EnumAsString])
END
""");
    }

    public override async Task GroupBy_Join_ordered_by_enum_as_string()
    {
        await base.GroupBy_Join_ordered_by_enum_as_string();

        AssertSql(
            """
SELECT ISNULL(STRING_AGG(ISNULL([c].[PlainText], N''), N',') WITHIN GROUP (ORDER BY CASE [c].[EnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[EnumAsString])
END), N'')
FROM [ConvertedValuesEntity] AS [c]
GROUP BY [c].[Group]
""");
    }

    public override void Where_unconverted_column_equal_to_DateTime_as_binary_logs_a_warning()
    {
        base.Where_unconverted_column_equal_to_DateTime_as_binary_logs_a_warning();

        AssertTranslatedSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[UnconvertedDateTime] = [c].[DateTimeAsBinary]
""");
    }

    public override void Concat_DateTime_as_binary_and_unconverted_DateTime_logs_a_warning()
    {
        base.Concat_DateTime_as_binary_and_unconverted_DateTime_logs_a_warning();

        AssertTranslatedSql(
            """
SELECT [c].[DateTimeAsBinary]
FROM [ConvertedValuesEntity] AS [c]
UNION ALL
SELECT [c0].[UnconvertedDateTime] AS [DateTimeAsBinary]
FROM [ConvertedValuesEntity] AS [c0]
""");
    }

    public override async Task ExecuteUpdate_sets_enum_as_string_to_provider_values()
    {
        await base.ExecuteUpdate_sets_enum_as_string_to_provider_values();

        AssertSql(
            """
SET NOCOUNT OFF;
UPDATE [c]
SET [c].[EnumAsString] = [c].[OtherEnumAsString]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[Id] = 1
""",
            //
            """
@p='Bravo' (Nullable = false) (Size = 4000)

SET NOCOUNT OFF;
UPDATE [c]
SET [c].[EnumAsString] = @p
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[Id] = 2
""",
            //
            """
SELECT [c].[EnumAsString]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[Id] <= 2
ORDER BY [c].[Id]
""");
    }

    public override async Task Where_nullable_decimal_as_string_is_null()
    {
        await base.Where_nullable_decimal_as_string_is_null();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[NullableDecimalAsString] IS NULL
""");
    }

    public override async Task Where_nullable_decimal_as_string_is_not_null()
    {
        await base.Where_nullable_decimal_as_string_is_not_null();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[NullableDecimalAsString] IS NOT NULL
""");
    }

    public override async Task Where_nullable_decimal_as_string_not_equal_to_parameter()
    {
        await base.Where_nullable_decimal_as_string_not_equal_to_parameter();

        AssertSql(
            """
@value='10.000' (Nullable = true) (Precision = 30) (Scale = 5)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE TRY_CONVERT(decimal(30,5), [c].[NullableDecimalAsString]) <> @value OR [c].[NullableDecimalAsString] IS NULL
""");
    }

    public override async Task Where_nullable_decimal_as_string_equal_to_null_parameter()
    {
        await base.Where_nullable_decimal_as_string_equal_to_null_parameter();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[NullableDecimalAsString] IS NULL
""");
    }

    public override async Task OrderBy_nullable_decimal_as_string()
    {
        await base.OrderBy_nullable_decimal_as_string();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY TRY_CONVERT(decimal(30,5), [c].[NullableDecimalAsString]), [c].[Id]
""");
    }

    public override async Task GroupBy_nullable_decimal_as_string_with_key()
    {
        await base.GroupBy_nullable_decimal_as_string_with_key();

        AssertSql(
            """
SELECT [c0].[Key], COUNT(*) AS [Count]
FROM (
    SELECT TRY_CONVERT(decimal(30,5), [c].[NullableDecimalAsString]) AS [Key]
    FROM [ConvertedValuesEntity] AS [c]
) AS [c0]
GROUP BY [c0].[Key]
""");
    }

    public override async Task GroupBy_decimal_as_string_with_key()
    {
        await base.GroupBy_decimal_as_string_with_key();

        AssertSql(
            """
SELECT [c0].[Key], COUNT(*) AS [Count]
FROM (
    SELECT TRY_CONVERT(decimal(30,5), [c].[DecimalAsString]) AS [Key]
    FROM [ConvertedValuesEntity] AS [c]
) AS [c0]
GROUP BY [c0].[Key]
""");
    }

    public override async Task GroupBy_Distinct_Count_of_decimal_as_string()
    {
        await base.GroupBy_Distinct_Count_of_decimal_as_string();

        AssertSql(
            """
SELECT COUNT(DISTINCT (TRY_CONVERT(decimal(30,5), [c].[DecimalAsString]))) + COUNT(DISTINCT (CAST(NULL AS int)))
FROM [ConvertedValuesEntity] AS [c]
GROUP BY [c].[BoolAsString]
""");
    }

    public override async Task Intersect_decimal_as_string()
    {
        await base.Intersect_decimal_as_string();

        AssertSql(
            """
SELECT TRY_CONVERT(decimal(30,5), [c].[DecimalAsString]) AS [c]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[Group] = 1
INTERSECT
SELECT TRY_CONVERT(decimal(30,5), [c0].[DecimalAsString]) AS [c]
FROM [ConvertedValuesEntity] AS [c0]
WHERE [c0].[Group] = 2
""");
    }

    public override async Task Except_decimal_as_string()
    {
        await base.Except_decimal_as_string();

        AssertSql(
            """
SELECT TRY_CONVERT(decimal(30,5), [c].[DecimalAsString]) AS [c]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[Group] = 1
EXCEPT
SELECT TRY_CONVERT(decimal(30,5), [c0].[DecimalAsString]) AS [c]
FROM [ConvertedValuesEntity] AS [c0]
WHERE [c0].[Group] = 2
""");
    }

    [Fact]
    public virtual async Task Rowversion_mapped_to_a_number_is_ordered_and_compared_as_it_is()
    {
        using var context = Fixture.CreateContext();
        var entities = context.Set<RowVersionEntity>();
        var first = await entities.OrderBy(e => e.Version).Select(e => e.Version).FirstAsync();
        var version = 0L;

        Assert.True(first > version);
        Assert.Equal(2, await entities.CountAsync(e => e.Version > version));
        Assert.Equal(
            await entities.MaxAsync(e => e.Version), await entities.OrderByDescending(e => e.Version).Select(e => e.Version).FirstAsync());

        // The bytes of a row version sort as the number, which the type mapping says where the converter does not.
        AssertProviderValueEvents(converted: false, usedAsStored: false);

        AssertSql(
            """
SELECT TOP(1) [r].[Version]
FROM [RowVersionEntity] AS [r]
ORDER BY [r].[Version]
""",
            //
            """
@version='0x0000000000000000' (Nullable = false) (Size = 8)

SELECT COUNT(*)
FROM [RowVersionEntity] AS [r]
WHERE [r].[Version] > @version
""",
            //
            """
SELECT MAX([r].[Version])
FROM [RowVersionEntity] AS [r]
""",
            //
            """
SELECT TOP(1) [r].[Version]
FROM [RowVersionEntity] AS [r]
ORDER BY [r].[Version] DESC
""");
    }

    [Fact]
    public virtual async Task Rowversion_as_a_number_by_default_is_ordered_and_compared_as_it_is()
    {
        using var context = Fixture.CreateContext();

        // Both ways of mapping a row version to a number say that its bytes sort as the number.
        foreach (var entityType in new[] { typeof(RowVersionEntity), typeof(DefaultRowVersionEntity) })
        {
            var typeMapping = context.Model.FindEntityType(entityType)!.FindProperty("Version")!.GetRelationalTypeMapping();

            Assert.Equal("rowversion", typeMapping.StoreType);
            Assert.NotNull(typeMapping.Converter);
            Assert.True(typeMapping.ProviderValueSemantics!.PreservesOrder);
        }

        // A long with the store type of a row version is a signed number, whose bytes do not sort as it does by themselves.
        var longMapping = context.GetService<IRelationalTypeMappingSource>().FindMapping(typeof(long), "rowversion")!;

        Assert.IsType<NumberToBytesConverter<long>>(longMapping.Converter);
        Assert.False(longMapping.Converter.ProviderValueSemantics!.PreservesOrder);
        Assert.True(longMapping.ProviderValueSemantics!.PreservesOrder);

        // A ulong, because a long that is a row version with no conversion configured is mapped to bigint.
        var entities = context.Set<DefaultRowVersionEntity>();
        var version = 0UL;

        Assert.Equal(2, await entities.CountAsync(e => e.Version > version));
        Assert.Equal(
            await entities.MaxAsync(e => e.Version), await entities.OrderByDescending(e => e.Version).Select(e => e.Version).FirstAsync());

        Assert.DoesNotContain(
            Fixture.ListLoggerFactory.Log,
            l => l.Id == CoreEventId.ProviderValueConvertedInQuery
                || l.Id == CoreEventId.ProviderValueUsedInQueryWarning);

        AssertSql(
            """
@version='0x0000000000000000' (Nullable = false) (Size = 8)

SELECT COUNT(*)
FROM [DefaultRowVersionEntity] AS [d]
WHERE [d].[Version] > @version
""",
            //
            """
SELECT MAX([d].[Version])
FROM [DefaultRowVersionEntity] AS [d]
""",
            //
            """
SELECT TOP(1) [d].[Version]
FROM [DefaultRowVersionEntity] AS [d]
ORDER BY [d].[Version] DESC
""");
    }

    public override async Task OrderBy_enum_as_string_with_values_that_have_no_name()
    {
        await base.OrderBy_enum_as_string_with_values_that_have_no_name();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY CASE [c].[EnumWithUnnamedValuesAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[EnumWithUnnamedValuesAsString])
END, [c].[Id]
""");
    }

    public override async Task Where_enum_as_string_greater_than_parameter_leaves_out_values_that_have_no_name()
    {
        await base.Where_enum_as_string_greater_than_parameter_leaves_out_values_that_have_no_name();

        AssertSql(
            """
@value_gt1='Mike' (Size = 4000)
@value_gt2='Bravo' (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[EnumWithUnnamedValuesAsString] IN (@value_gt1, @value_gt2)
""");
    }

    public override async Task Max_enum_as_string_with_values_that_have_no_name()
    {
        await base.Max_enum_as_string_with_values_that_have_no_name();

        AssertSql(
            """
SELECT MAX(CASE [c].[EnumWithUnnamedValuesAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[EnumWithUnnamedValuesAsString])
END)
FROM [ConvertedValuesEntity] AS [c]
GROUP BY [c].[Group]
""");
    }

    public override async Task ExecuteUpdate_where_enum_as_string_greater_than_parameter()
    {
        await base.ExecuteUpdate_where_enum_as_string_greater_than_parameter();

        AssertSql(
            """
@value_gt1='Mike' (Size = 4000)
@value_gt2='Bravo' (Size = 4000)

SET NOCOUNT OFF;
UPDATE [c]
SET [c].[Group] = [c].[Group]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[EnumAsString] IN (@value_gt1, @value_gt2)
""");
    }

    public override async Task ExecuteUpdate_where_decimal_as_string_equal_to_parameter()
    {
        await base.ExecuteUpdate_where_decimal_as_string_equal_to_parameter();

        AssertSql(
            """
@value='10.000' (Precision = 30) (Scale = 5)

SET NOCOUNT OFF;
UPDATE [c]
SET [c].[Group] = [c].[Group]
FROM [ConvertedValuesEntity] AS [c]
WHERE TRY_CONVERT(decimal(30,5), [c].[DecimalAsString]) = @value
""");
    }

    public override async Task ExecuteDelete_where_enum_as_string_greater_than_greatest_parameter()
    {
        await base.ExecuteDelete_where_enum_as_string_greater_than_greatest_parameter();

        AssertSql(
            """
SET NOCOUNT OFF;
DELETE FROM [c]
FROM [ConvertedValuesEntity] AS [c]
WHERE 0 = 1
""");
    }

    public override async Task Compiled_query_where_enum_as_string_greater_than_parameter()
    {
        await base.Compiled_query_where_enum_as_string_greater_than_parameter();

        AssertSql(
            """
@value_gt1='Mike' (Size = 4000)
@value_gt2='Bravo' (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[EnumAsString] IN (@value_gt1, @value_gt2)
""",
            //
            """
@value_gt1='Bravo' (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[EnumAsString] = @value_gt1
""");
    }

    public override async Task Join_on_decimal_as_string_key_compares_provider_values()
    {
        await base.Join_on_decimal_as_string_key_compares_provider_values();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
INNER JOIN [ConvertedValuesEntity] AS [c0] ON [c].[DecimalKeyAsString] = [c0].[DecimalKeyAsString]
""");
    }

    public override async Task Join_on_decimal_as_string()
    {
        await base.Join_on_decimal_as_string();

        AssertSql(
            """
SELECT [c].[Id] * 10 + [c0].[Id]
FROM [ConvertedValuesEntity] AS [c]
INNER JOIN [ConvertedValuesEntity] AS [c0] ON TRY_CONVERT(decimal(30,5), [c].[DecimalAsString]) = TRY_CONVERT(decimal(30,5), [c0].[OtherDecimalAsString])
""");
    }

    public override async Task Join_on_enum_as_string_compares_provider_values()
    {
        await base.Join_on_enum_as_string_compares_provider_values();

        AssertSql(
            """
SELECT [c].[Id] * 10 + [c0].[Id]
FROM [ConvertedValuesEntity] AS [c]
INNER JOIN [ConvertedValuesEntity] AS [c0] ON [c].[EnumAsString] = [c0].[OtherEnumAsString]
""");
    }

    public override async Task OrderBy_enum_as_non_unicode_string_with_length()
    {
        await base.OrderBy_enum_as_non_unicode_string_with_length();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY CASE [c].[EnumAsNonUnicodeString]
    WHEN 'Zulu' THEN 0
    WHEN 'Alpha' THEN 1
    WHEN 'Mike' THEN 2
    WHEN 'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[EnumAsNonUnicodeString])
END, [c].[Id]
""");
    }

    public override async Task Where_enum_as_non_unicode_string_with_length_greater_than_parameter()
    {
        await base.Where_enum_as_non_unicode_string_with_length_greater_than_parameter();

        AssertSql(
            """
@value_gt1='Mike' (Size = 20) (DbType = AnsiString)
@value_gt2='Bravo' (Size = 20) (DbType = AnsiString)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[EnumAsNonUnicodeString] IN (@value_gt1, @value_gt2)
""");
    }

    public override async Task OrderBy_enum_as_string_in_complex_type()
    {
        await base.OrderBy_enum_as_string_in_complex_type();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY CASE [c].[Details_Status]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[Details_Status])
END, [c].[Id]
""");
    }

    public override async Task Where_decimal_as_string_in_complex_type_equal_to_parameter()
    {
        await base.Where_decimal_as_string_in_complex_type_equal_to_parameter();

        AssertSql(
            """
@value='10.000' (Precision = 30) (Scale = 5)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE TRY_CONVERT(decimal(30,5), [c].[Details_Amount]) = @value
""");
    }

    public override async Task OrderBy_enum_as_string_in_json()
    {
        await base.OrderBy_enum_as_string_in_json();

        if (SqlServerTestEnvironment.IsJsonTypeSupported)
        {
            AssertSql(
                """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY CASE JSON_VALUE([c].[JsonDetails], '$.Status' RETURNING nvarchar(max))
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, JSON_VALUE([c].[JsonDetails], '$.Status' RETURNING nvarchar(max)))
END, [c].[Id]
""");
        }
        else
        {
            AssertSql(
                """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY CASE JSON_VALUE([c].[JsonDetails], '$.Status')
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, JSON_VALUE([c].[JsonDetails], '$.Status'))
END, [c].[Id]
""");
        }
    }

    public override async Task Where_enum_as_string_in_json_greater_than_parameter()
    {
        await base.Where_enum_as_string_in_json_greater_than_parameter();

        if (SqlServerTestEnvironment.IsJsonTypeSupported)
        {
            AssertSql(
                """
@value_gt1='Mike' (Size = 4000)
@value_gt2='Bravo' (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE JSON_VALUE([c].[JsonDetails], '$.Status' RETURNING nvarchar(max)) IN (@value_gt1, @value_gt2)
""");
        }
        else
        {
            AssertSql(
                """
@value_gt1='Mike' (Size = 4000)
@value_gt2='Bravo' (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE JSON_VALUE([c].[JsonDetails], '$.Status') IN (@value_gt1, @value_gt2)
""");
        }
    }

    public override async Task Where_decimal_as_string_in_json_equal_to_parameter()
    {
        await base.Where_decimal_as_string_in_json_equal_to_parameter();

        if (SqlServerTestEnvironment.IsJsonTypeSupported)
        {
            AssertSql(
                """
@value='10.000' (Precision = 30) (Scale = 5)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE TRY_CONVERT(decimal(30,5), JSON_VALUE([c].[JsonDetails], '$.Amount' RETURNING nvarchar(64))) = @value
""");
        }
        else
        {
            AssertSql(
                """
@value='10.000' (Precision = 30) (Scale = 5)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE TRY_CONVERT(decimal(30,5), JSON_VALUE([c].[JsonDetails], '$.Amount')) = @value
""");
        }
    }

    [Fact]
    public virtual async Task Where_DateTime_as_ticks_less_than_date_column()
    {
        using var context = Fixture.CreateContext();

        // The column holds the default date for every row.
        Assert.Equal(
            0, await context.Set<ConvertedValuesEntity>().CountAsync(e => e.DateTimeAsTicks < EF.Property<DateTime>(e, "Day")));

        AssertSql(
            """
SELECT COUNT(*)
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[DateTimeAsTicks] < DATEDIFF_BIG(microsecond, CAST('0001-01-01' AS datetime2), [c].[Day]) * CAST(10 AS bigint)
""");
    }

    public override async Task Where_not_enum_as_string_greater_than_parameter_includes_values_that_have_no_name()
    {
        await base.Where_not_enum_as_string_greater_than_parameter_includes_values_that_have_no_name();

        AssertSql(
            """
@value_gt1='Mike' (Size = 4000)
@value_gt2='Bravo' (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[EnumWithUnnamedValuesAsString] NOT IN (@value_gt1, @value_gt2)
""");
    }

    public override async Task Distinct_anonymous_type_with_decimal_as_string()
    {
        await base.Distinct_anonymous_type_with_decimal_as_string();

        AssertSql(
            """
SELECT DISTINCT [c].[BoolAsString], TRY_CONVERT(decimal(30,5), [c].[DecimalAsString]) AS [DecimalAsString]
FROM [ConvertedValuesEntity] AS [c]
""");
    }

    public override async Task Union_anonymous_type_with_decimal_as_string()
    {
        await base.Union_anonymous_type_with_decimal_as_string();

        AssertSql(
            """
SELECT [c].[BoolAsString], TRY_CONVERT(decimal(30,5), [c].[DecimalAsString]) AS [DecimalAsString]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[Group] = 1
UNION
SELECT [c0].[BoolAsString], TRY_CONVERT(decimal(30,5), [c0].[DecimalAsString]) AS [DecimalAsString]
FROM [ConvertedValuesEntity] AS [c0]
WHERE [c0].[Group] = 2
""");
    }

    public override async Task Where_two_enums_as_string_greater_than_one_parameter()
    {
        await base.Where_two_enums_as_string_greater_than_one_parameter();

        AssertSql(
            """
@value_gt1='Mike' (Size = 4000)
@value_gt2='Bravo' (Size = 4000)
@value_gt_21='Two' (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[EnumAsString] IN (@value_gt1, @value_gt2) OR [c].[SecondEnumAsString] = @value_gt_21
""");
    }

    public override async Task Where_and_OrderBy_value_with_converter_that_declares_nothing_compares_provider_values()
    {
        await base.Where_and_OrderBy_value_with_converter_that_declares_nothing_compares_provider_values();

        AssertSql(
            """
@value='10' (Nullable = false) (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[UndeclaredIntAsString] > @value
ORDER BY [c].[UndeclaredIntAsString]
""");
    }

    public override async Task OrderBy_decimal_as_string_key_orders_model_values()
    {
        await base.OrderBy_decimal_as_string_key_orders_model_values();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY TRY_CONVERT(decimal(10,2), [c].[DecimalKeyAsString])
""");
    }

    public override async Task GroupBy_decimal_as_string_key_groups_provider_values()
    {
        await base.GroupBy_decimal_as_string_key_groups_provider_values();

        AssertSql(
            """
SELECT COUNT(*)
FROM [ConvertedValuesEntity] AS [c]
GROUP BY [c].[DecimalKeyAsString]
""");
    }

    public override async Task Contains_decimal_as_string_key_in_parameter_values_compares_provider_values()
    {
        await base.Contains_decimal_as_string_key_in_parameter_values_compares_provider_values();

        AssertSql(
            """
@values1='1.5' (Nullable = false) (Size = 64)
@values2='4.5' (Nullable = false) (Size = 64)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[DecimalKeyAsString] IN (@values1, @values2)
""");
    }

    public override async Task OrderBy_value_converted_by_default_logs_no_warning()
    {
        await base.OrderBy_value_converted_by_default_logs_no_warning();

        AssertSql(
            """
@p='1'

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY [c].[Address]
OFFSET @p ROWS
""");
    }

    public override async Task Where_decimal_as_string_with_precision_only_equal_to_parameter()
    {
        await base.Where_decimal_as_string_with_precision_only_equal_to_parameter();

        AssertSql(
            """
@value='2.125' (Nullable = false) (Size = 64)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[DecimalAsStringPrecisionOnly] = @value
""");
    }

    public override async Task Where_int_as_long_compared_to_int_column_compares_provider_values()
    {
        await base.Where_int_as_long_compared_to_int_column_compares_provider_values();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[IntAsLong] = [c].[Id] + 8 OR [c].[IntAsLong] < [c].[Id]
""");
    }

    public override async Task OrderBy_value_with_declared_value_map()
    {
        await base.OrderBy_value_with_declared_value_map();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY CASE [c].[Level]
    WHEN N'Low' THEN 1
    WHEN N'High' THEN 2
END, [c].[Id]
""");
    }

    public override async Task Where_value_with_declared_value_map_greater_than_parameter()
    {
        await base.Where_value_with_declared_value_map_greater_than_parameter();

        AssertSql(
            """
@value_gt1='High' (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[Level] = @value_gt1
""");
    }

    public override async Task Where_value_with_declared_value_map_and_enum_as_string_greater_than_one_parameter()
    {
        await base.Where_value_with_declared_value_map_and_enum_as_string_greater_than_one_parameter();

        AssertSql(
            """
@value_gt1='High' (Size = 4000)
@value_gt_21='Mike' (Size = 4000)
@value_gt_22='Bravo' (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[Level] = @value_gt1 AND [c].[EnumAsString] IN (@value_gt_21, @value_gt_22)
""");
    }

    public override async Task OrderBy_bool_as_string_that_sorts_like_bool_orders_provider_values()
    {
        await base.OrderBy_bool_as_string_that_sorts_like_bool_orders_provider_values();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY [c].[BoolAsYN], [c].[Id]
""");
    }

    public override async Task GroupBy_DateTimeOffset_as_string_groups_equal_instants()
    {
        await base.GroupBy_DateTimeOffset_as_string_groups_equal_instants();

        AssertSql(
            """
SELECT COUNT(*)
FROM (
    SELECT TRY_CONVERT(datetimeoffset, [c].[DateTimeOffsetAsString]) AS [Key]
    FROM [ConvertedValuesEntity] AS [c]
) AS [c0]
GROUP BY [c0].[Key]
""");
    }

    public override async Task OrderBy_bool_as_string_that_sorts_like_bool_only_by_case_is_converted()
    {
        await base.OrderBy_bool_as_string_that_sorts_like_bool_only_by_case_is_converted();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY CASE
    WHEN [c].[BoolAsNeinJa] LIKE N'J%' OR [c].[BoolAsNeinJa] LIKE N'j%' THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END, [c].[Id]
""");
    }

    public override async Task OrderBy_double_as_string_with_NaN()
    {
        await base.OrderBy_double_as_string_with_NaN();

        AssertSql(
            """
@p0='{"Amount":"1","Status":"Zulu"}' (Nullable = false) (Size = 4000)
@p1='[{"Amount":"1","Status":"Zulu"},{"Amount":"1","Status":"Zulu"}]' (Nullable = false) (Size = 4000)
@p2='7'
@p3='10.0.1.2' (Size = 45)
@p4='0x0A000102' (Size = 16)
@p5='10.0.1.2' (Size = 4000)
@p6='Beta' (Nullable = false) (Size = 4000)
@p7='875'
@p8='ja' (Nullable = false) (Size = 4)
@p9='7'
@p10='Active' (Nullable = false) (Size = 6)
@p11='Y' (Nullable = false) (Size = 1)
@p12='Low' (Nullable = false) (Size = 4000)
@p13='2023-08-01' (Nullable = false) (Size = 10)
@p14='630877431670000000'
@p15='630877431678641969'
@p16='1304853774336000420'
@p17='2020-01-01 13:00:00+01:00' (Nullable = false) (Size = 48)
@p18='0001-01-01T00:00:00.0000000' (DbType = Date)
@p19='1' (Nullable = false) (Size = 64)
@p20='1' (Nullable = false) (Size = 64)
@p21='1' (Nullable = false) (Size = 64)
@p22='7.5' (Nullable = false) (Size = 64)
@p23='1' (Nullable = false) (Size = 4000)
@p24='NaN' (Nullable = false) (Size = 64)
@p25='0'
@p26='Zulu' (Nullable = false) (Size = 20) (DbType = AnsiString)
@p27='Zulu' (Nullable = false) (Size = 4000)
@p28='1' (Nullable = false) (Size = 4000)
@p29='Zulu' (Nullable = false) (Size = 4000)
@p30='Write, Read' (Nullable = false) (Size = 4000)
@p31='2'
@p32='0x07000000000000000000000000000000' (Nullable = false) (Size = 16)
@p33='00000007-0000-0000-0000-000000000000' (Nullable = false) (Size = 36)
@p34='1'
@p35='1' (Nullable = false) (Size = 64)
@p36='High' (Nullable = false) (Size = 4000)
@p37='21' (Nullable = false) (Size = 64)
@p38='1' (Nullable = true)
@p39='1' (Size = 64)
@p40=NULL (Size = 4000)
@p41='2' (Nullable = false) (Size = 64)
@p42='Zulu' (Nullable = false) (Size = 4000)
@p43='High' (Nullable = false) (Size = 4000)
@p44='x:T1' (Size = 4000)
@p45='T7' (Size = 4000)
@p46='x:T7' (Size = 4000)
@p47='One' (Nullable = false) (Size = 4000)
@p48='198000000000'
@p49='4200000000'
@p50='Apple' (Nullable = false) (Size = 4000)
@p51='2000-03-04T05:06:07.8641970'
@p52='0'
@p53='00:00:00'
@p54='1' (Nullable = false) (Size = 4000)
@p55='1' (Size = 64)
@p56='Zulu' (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [ConvertedValuesEntity] ([JsonDetails], [JsonItems], [Id], [Address], [AddressAsBytes], [AddressWithPlainConverter], [AliasedEnumAsString], [AmountAsCents], [BoolAsNeinJa], [BoolAsSevenAndThree], [BoolAsString], [BoolAsYN], [ByteEnumAsString], [DateOnlyAsString], [DateTimeAsBinary], [DateTimeAsTicks], [DateTimeOffsetAsBinary], [DateTimeOffsetAsString], [Day], [DecimalAsString], [DecimalAsStringPrecisionOnly], [DecimalAsStringWithoutPrecision], [DecimalKeyAsString], [DecimalWithoutFormat], [DoubleAsString], [EnumAsLong], [EnumAsNonUnicodeString], [EnumAsString], [EnumWithNoNamesAsString], [EnumWithUnnamedValuesAsString], [FlagsEnumAsString], [Group], [GuidAsBytes], [GuidAsString], [IntAsLong], [IntAsString], [Level], [LongAsString], [NullableBoolAsInt], [NullableDecimalAsString], [NullableEnumAsString], [OtherDecimalAsString], [OtherEnumAsString], [OtherLevel], [OtherPrefixedText], [PlainText], [PrefixedText], [SecondEnumAsString], [TimeOnlyAsTicks], [TimeSpanAsTicks], [UlongEnumAsString], [UnconvertedDateTime], [UnconvertedEnum], [UnconvertedTimeSpan], [UndeclaredIntAsString], [Details_Amount], [Details_Status])
VALUES (@p0, @p1, @p2, @p3, @p4, @p5, @p6, @p7, @p8, @p9, @p10, @p11, @p12, @p13, @p14, @p15, @p16, @p17, @p18, @p19, @p20, @p21, @p22, @p23, @p24, @p25, @p26, @p27, @p28, @p29, @p30, @p31, @p32, @p33, @p34, @p35, @p36, @p37, @p38, @p39, @p40, @p41, @p42, @p43, @p44, @p45, @p46, @p47, @p48, @p49, @p50, @p51, @p52, @p53, @p54, @p55, @p56);
""",
            //
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY TRY_CONVERT(float, [c].[DoubleAsString]), [c].[Id]
""");
    }

    public override void Where_TimeSpan_as_ticks_equal_to_unconverted_column_logs_a_warning()
    {
        base.Where_TimeSpan_as_ticks_equal_to_unconverted_column_logs_a_warning();

        AssertTranslatedSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[TimeSpanAsTicks] = [c].[UnconvertedTimeSpan]
""");
    }

    public override async Task OrderBy_double_as_string()
    {
        await base.OrderBy_double_as_string();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY TRY_CONVERT(float, [c].[DoubleAsString]), [c].[Id]
""");
    }

    public override async Task Where_conditional_enum_as_string_greater_than_parameter()
    {
        await base.Where_conditional_enum_as_string_greater_than_parameter();

        AssertSql(
            """
@value_gt1='Mike' (Size = 4000)
@value_gt2='Bravo' (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE CASE
    WHEN [c].[Group] = 1 THEN [c].[EnumAsString]
    ELSE [c].[OtherEnumAsString]
END IN (@value_gt1, @value_gt2)
""");
    }

    public override async Task Where_DateTime_as_ticks_less_than_coalesced_parameters()
    {
        await base.Where_DateTime_as_ticks_less_than_coalesced_parameters();

        AssertSql(
            """
@second='637896384000000000' (Nullable = true)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[DateTimeAsTicks] < @second
""");
    }

    public override async Task OrderBy_enum_as_string_with_two_names_for_one_value()
    {
        await base.OrderBy_enum_as_string_with_two_names_for_one_value();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY CASE [c].[AliasedEnumAsString]
    WHEN N'Zeta' THEN 1
    WHEN N'Alias' THEN 1
    WHEN N'Beta' THEN 2
    WHEN N'Alpha' THEN 3
    ELSE TRY_CONVERT(int, [c].[AliasedEnumAsString])
END, [c].[Id]
""");
    }

    public override async Task Where_enum_as_string_with_two_names_for_one_value_greater_than_or_equal_to_parameter()
    {
        await base.Where_enum_as_string_with_two_names_for_one_value_greater_than_or_equal_to_parameter();

        AssertSql(
            """
@value_ge1='Beta' (Size = 4000)
@value_ge2='Alpha' (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[AliasedEnumAsString] IN (@value_ge1, @value_ge2)
""");
    }

    public override async Task OrderBy_flags_enum_as_string_orders_provider_values()
    {
        await base.OrderBy_flags_enum_as_string_orders_provider_values();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY [c].[FlagsEnumAsString]
""");
    }

    public override async Task OrderBy_Group_ThenBy_decimal_as_string()
    {
        await base.OrderBy_Group_ThenBy_decimal_as_string();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY [c].[Group], TRY_CONVERT(decimal(30,5), [c].[DecimalAsString]), [c].[Id]
""");
    }

    public override async Task Max_enum_as_string_with_no_grouping()
    {
        await base.Max_enum_as_string_with_no_grouping();

        AssertSql(
            """
SELECT MAX(CASE [c].[EnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[EnumAsString])
END)
FROM [ConvertedValuesEntity] AS [c]
""");
    }

    public override async Task Union_value_without_preserved_equality_or_format_logs_a_warning()
    {
        await base.Union_value_without_preserved_equality_or_format_logs_a_warning();

        AssertSql(
            """
SELECT [c].[DecimalWithoutFormat]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[Group] = 1
UNION
SELECT [c0].[DecimalWithoutFormat]
FROM [ConvertedValuesEntity] AS [c0]
WHERE [c0].[Group] = 2
""");
    }

    public override void Function_named_Compare_is_not_translated_as_a_comparison()
    {
        base.Function_named_Compare_is_not_translated_as_a_comparison();

        AssertTranslatedSql(
            """
SELECT [c].[Id], [c].[OtherTag], [c].[Tag]
FROM [ConvertedValuesTagged] AS [c]
WHERE [dbo].[Compare]([c].[Tag], [c].[OtherTag]) > 0
""");
    }

    public override async Task OrderBy_value_converted_like_the_default_by_a_plain_converter_logs_no_warning()
    {
        await base.OrderBy_value_converted_like_the_default_by_a_plain_converter_logs_no_warning();

        AssertSql(
            """
@p='1'

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY [c].[AddressWithPlainConverter]
OFFSET @p ROWS
""");
    }

    public override async Task Converting_a_provider_value_that_comes_out_of_a_subquery_is_logged()
    {
        await base.Converting_a_provider_value_that_comes_out_of_a_subquery_is_logged();

        AssertSql(
            """
SELECT [c0].[Id]
FROM (
    SELECT DISTINCT [c].[Id], [c].[EnumAsString]
    FROM [ConvertedValuesEntity] AS [c]
) AS [c0]
ORDER BY CASE [c0].[EnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c0].[EnumAsString])
END, [c0].[Id]
""");
    }

    public override async Task OrderBy_enum_as_string_with_text_that_is_not_a_name_or_a_number()
    {
        await base.OrderBy_enum_as_string_with_text_that_is_not_a_name_or_a_number();

        AssertSql(
            """
UPDATE [ConvertedValuesEntity] SET [OtherEnumAsString] = 'Retired' WHERE [Id] = 6
""",
            //
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY CASE [c].[OtherEnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[OtherEnumAsString])
END, [c].[Id]
""");
    }

    public override async Task OrderBy_bool_as_string_with_text_that_is_not_one_of_the_two_values()
    {
        await base.OrderBy_bool_as_string_with_text_that_is_not_one_of_the_two_values();

        AssertSql(
            """
UPDATE [ConvertedValuesEntity] SET [BoolAsString] = 'act' WHERE [Id] = 1
""",
            //
            """
UPDATE [ConvertedValuesEntity] SET [BoolAsString] = 'None' WHERE [Id] = 2
""",
            //
            """
UPDATE [ConvertedValuesEntity] SET [BoolAsString] = 'A' WHERE [Id] = 3
""",
            //
            """
SELECT [c].[Id], [c].[BoolAsString]
FROM [ConvertedValuesEntity] AS [c]
""",
            //
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY CASE
    WHEN [c].[BoolAsString] LIKE N'A%' OR [c].[BoolAsString] LIKE N'a%' THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END, [c].[Id]
""");
    }

    public override async Task Where_nullable_bool_as_int_equal_to_computed_bool()
    {
        await base.Where_nullable_bool_as_int_equal_to_computed_bool();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE CASE [c].[NullableBoolAsInt]
    WHEN 0 THEN CAST(0 AS bit)
    WHEN 1 THEN CAST(1 AS bit)
    ELSE CASE
        WHEN [c].[NullableBoolAsInt] IS NOT NULL THEN CAST(0 AS bit)
    END
END = CASE
    WHEN [c].[Group] > 100 THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END
""");
    }

    public override async Task Union_decimal_as_string_without_precision_and_with_precision()
    {
        await base.Union_decimal_as_string_without_precision_and_with_precision();

        AssertSql(
            """
SELECT [c].[DecimalAsStringWithoutPrecision]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[Id] <= 5
UNION
SELECT [c0].[DecimalAsString] AS [DecimalAsStringWithoutPrecision]
FROM [ConvertedValuesEntity] AS [c0]
WHERE [c0].[Id] <= 5
""");
    }

    public override async Task Where_complex_type_equal_to_parameter()
    {
        await base.Where_complex_type_equal_to_parameter();

        AssertSql(
            """
@entity_equality_details_Amount='10.000' (Size = 64)
@entity_equality_details_Status='Zulu' (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE TRY_CONVERT(decimal(30,5), [c].[Details_Amount]) = TRY_CONVERT(decimal(30,5), @entity_equality_details_Amount) AND [c].[Details_Status] = @entity_equality_details_Status
""");
    }

    public override async Task Where_json_collection_has_enum_as_string_greater_than_parameter()
    {
        await base.Where_json_collection_has_enum_as_string_greater_than_parameter();

        AssertSql(
            """
@value_gt1='Bravo' (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE EXISTS (
    SELECT 1
    FROM OPENJSON([c].[JsonItems], '$') WITH ([Status] nvarchar(max) '$.Status') AS [j]
    WHERE [j].[Status] = @value_gt1)
""");
    }

    public override async Task Where_json_collection_has_decimal_as_string_equal_to_parameter()
    {
        await base.Where_json_collection_has_decimal_as_string_equal_to_parameter();

        AssertSql(
            """
@value='10.000' (Precision = 30) (Scale = 5)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE EXISTS (
    SELECT 1
    FROM OPENJSON([c].[JsonItems], '$') WITH ([Amount] nvarchar(64) '$.Amount') AS [j]
    WHERE TRY_CONVERT(decimal(30,5), [j].[Amount]) = @value)
""");
    }

    public override async Task Select_first_of_json_collection_ordered_by_enum_as_string()
    {
        await base.Select_first_of_json_collection_ordered_by_enum_as_string();

        AssertSql(
            """
SELECT (
    SELECT TOP(1) [j].[Amount]
    FROM OPENJSON([c].[JsonItems], '$') WITH (
        [Amount] nvarchar(64) '$.Amount',
        [Status] nvarchar(max) '$.Status'
    ) AS [j]
    ORDER BY CASE [j].[Status]
        WHEN N'Zulu' THEN 0
        WHEN N'Alpha' THEN 1
        WHEN N'Mike' THEN 2
        WHEN N'Bravo' THEN 10
        ELSE TRY_CONVERT(int, [j].[Status])
    END, TRY_CONVERT(decimal(30,5), [j].[Amount]))
FROM [ConvertedValuesEntity] AS [c]
""");
    }

    public override async Task Where_two_enums_as_string_greater_than_the_same_parameter()
    {
        await base.Where_two_enums_as_string_greater_than_the_same_parameter();

        AssertSql(
            """
@value_gt1='Mike' (Size = 4000)
@value_gt2='Bravo' (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[EnumAsString] IN (@value_gt1, @value_gt2) AND [c].[OtherEnumAsString] IN (@value_gt1, @value_gt2)
""");
    }

    public override async Task Where_two_values_with_equal_maps_greater_than_the_same_parameter()
    {
        await base.Where_two_values_with_equal_maps_greater_than_the_same_parameter();

        AssertSql(
            """
@value_gt1='High' (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[Level] = @value_gt1 AND [c].[OtherLevel] = @value_gt1
""");
    }

    public override async Task Where_enum_as_string_greater_than_parameter_with_another_parameter_named_like_its_list()
    {
        await base.Where_enum_as_string_greater_than_parameter_with_another_parameter_named_like_its_list();

        AssertSql(
            """
@value_gt_21='Mike' (Size = 4000)
@value_gt_22='Bravo' (Size = 4000)
@value_gt='2'

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[EnumAsString] IN (@value_gt_21, @value_gt_22) AND [c].[Id] >= @value_gt
""");
    }

    public override async Task Where_enum_as_string_greater_than_parameter_in_subquery_with_another_parameter_named_like_its_list()
    {
        await base.Where_enum_as_string_greater_than_parameter_in_subquery_with_another_parameter_named_like_its_list();

        AssertSql(
            """
@value_gt_21='Mike' (Size = 4000)
@value_gt_22='Bravo' (Size = 4000)
@value_gt='2'

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE EXISTS (
    SELECT 1
    FROM [ConvertedValuesEntity] AS [c0]
    WHERE [c0].[Group] = [c].[Group] AND [c0].[EnumAsString] IN (@value_gt_21, @value_gt_22)) AND [c].[Id] >= @value_gt
""");
    }

    public override async Task ExecuteUpdate_sets_unconverted_enum_to_enum_as_string()
    {
        // The text is not converted to the number that the column holds.
        var exception = await Assert.ThrowsAsync<SqlException>(() => base.ExecuteUpdate_sets_unconverted_enum_to_enum_as_string());

        Assert.Equal("Conversion failed when converting the nvarchar value 'Zulu' to data type int.", exception.Message);

        AssertSql();
    }

    public override async Task ExecuteUpdate_sets_enum_as_string_to_unconverted_enum()
    {
        await base.ExecuteUpdate_sets_enum_as_string_to_unconverted_enum();

        AssertSql(
            """
SET NOCOUNT OFF;
UPDATE [c]
SET [c].[EnumAsString] = [c].[UnconvertedEnum]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[Id] = 1
""");
    }

    public override async Task ExecuteUpdate_sets_DateTime_as_ticks_to_unconverted_DateTime()
    {
        // The date and time is not converted to the ticks that the column holds.
        var exception = await Assert.ThrowsAsync<SqlException>(() => base.ExecuteUpdate_sets_DateTime_as_ticks_to_unconverted_DateTime());

        Assert.Equal("Operand type clash: datetime2 is incompatible with bigint", exception.Message);

        AssertSql();
    }

    public override async Task Where_decimal_as_string_with_more_decimals_than_its_scale_equal_to_parameter()
    {
        await base.Where_decimal_as_string_with_more_decimals_than_its_scale_equal_to_parameter();

        AssertSql(
            """
@value='1.000001' (Precision = 30) (Scale = 5)

SELECT [c].[Id]
FROM [ConvertedValuesEdge] AS [c]
WHERE TRY_CONVERT(decimal(30,5), [c].[DecimalAsString]) = @value
ORDER BY [c].[Id]
""");
    }

    public override async Task GroupBy_decimal_as_string_with_more_decimals_than_its_scale()
    {
        await base.GroupBy_decimal_as_string_with_more_decimals_than_its_scale();

        AssertSql(
            """
SELECT COUNT(*)
FROM (
    SELECT TRY_CONVERT(decimal(30,5), [c].[DecimalAsString]) AS [Key]
    FROM [ConvertedValuesEdge] AS [c]
) AS [c0]
GROUP BY [c0].[Key]
""");
    }

    public override async Task Where_DateTime_as_ticks_equal_to_unconverted_column_with_few_fraction_digits()
    {
        await base.Where_DateTime_as_ticks_equal_to_unconverted_column_with_few_fraction_digits();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEdge] AS [c]
WHERE [c].[DateTimeAsTicks] = DATEDIFF_BIG(microsecond, CAST('0001-01-01' AS datetime2), [c].[UnconvertedDateTime]) * CAST(10 AS bigint) + (DATEPART(nanosecond, [c].[UnconvertedDateTime]) % 1000) / 100
""");
    }

    public override async Task Where_DateTime_as_ticks_greater_than_or_equal_to_unconverted_column_with_few_fraction_digits()
    {
        await base.Where_DateTime_as_ticks_greater_than_or_equal_to_unconverted_column_with_few_fraction_digits();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEdge] AS [c]
WHERE [c].[DateTimeAsTicks] >= DATEDIFF_BIG(microsecond, CAST('0001-01-01' AS datetime2), [c].[UnconvertedDateTime]) * CAST(10 AS bigint) + (DATEPART(nanosecond, [c].[UnconvertedDateTime]) % 1000) / 100
""");
    }

    public override async Task Where_DateTime_as_ticks_equal_to_column_of_whole_milliseconds()
    {
        await base.Where_DateTime_as_ticks_equal_to_column_of_whole_milliseconds();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEdge] AS [c]
WHERE [c].[DateTimeAsTicks] = DATEDIFF_BIG(microsecond, CAST('0001-01-01' AS datetime2), [c].[MillisecondDateTime]) * CAST(10 AS bigint) + (DATEPART(nanosecond, [c].[MillisecondDateTime]) % 1000) / 100
""");
    }

    public override async Task Where_DateTime_as_ticks_equal_to_column_of_whole_minutes()
    {
        await base.Where_DateTime_as_ticks_equal_to_column_of_whole_minutes();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEdge] AS [c]
WHERE [c].[DateTimeAsTicks] = DATEDIFF_BIG(microsecond, CAST('0001-01-01' AS datetime2), [c].[MinuteDateTime]) * CAST(10 AS bigint) + (DATEPART(nanosecond, [c].[MinuteDateTime]) % 1000) / 100
""");
    }

    public override async Task Where_DateTime_as_ticks_equal_to_column_of_coarse_fractions()
    {
        await base.Where_DateTime_as_ticks_equal_to_column_of_coarse_fractions();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEdge] AS [c]
WHERE [c].[DateTimeAsTicks] = DATEDIFF_BIG(microsecond, CAST('0001-01-01' AS datetime2), [c].[CoarseDateTime]) * CAST(10 AS bigint) + (DATEPART(nanosecond, [c].[CoarseDateTime]) % 1000) / 100
""");
    }

    // The text is converted to a decimal of the scale of the property, which rounds the sixth decimal away.
    protected override int[] EdgeIdsWithDecimalAsStringEqualToOneAndAMillionth
        => [1, 2, 3];

    protected override int[] EdgeCountsByDecimalAsString
        => [1, 3];

    protected override string OrdinalCollation
        => "Latin1_General_100_BIN2";

    public override async Task OrderBy_enum_as_string_with_collation_orders_provider_values()
    {
        await base.OrderBy_enum_as_string_with_collation_orders_provider_values();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY [c].[EnumAsString] COLLATE Latin1_General_100_BIN2, [c].[Id]
""");
    }

    public override async Task Where_number_stored_as_another_number_greater_than_computed_value_logs_a_warning()
    {
        await base.Where_number_stored_as_another_number_greater_than_computed_value_logs_a_warning();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[AmountAsCents] > CAST([c].[Id] AS bigint) * CAST(50 AS bigint)
ORDER BY [c].[Id]
""");
    }

    public override async Task Where_text_stored_as_other_text_equal_to_text_column_logs_a_warning()
    {
        await base.Where_text_stored_as_other_text_equal_to_text_column_logs_a_warning();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[PrefixedText] = [c].[PlainText] OR ([c].[PrefixedText] IS NULL AND [c].[PlainText] IS NULL)
""");
    }

    public override async Task Where_two_values_with_the_same_conversion_are_compared_as_stored()
    {
        await base.Where_two_values_with_the_same_conversion_are_compared_as_stored();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[PrefixedText] = [c].[OtherPrefixedText] OR ([c].[PrefixedText] IS NULL AND [c].[OtherPrefixedText] IS NULL)
""");
    }

    public override async Task Where_enum_as_string_with_collation_greater_than_parameter_compares_provider_values()
    {
        await base.Where_enum_as_string_with_collation_greater_than_parameter_compares_provider_values();

        AssertSql(
            """
@value='Bravo' (Nullable = false) (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[EnumAsString] COLLATE Latin1_General_100_BIN2 > @value
""");
    }

    public override async Task Where_map_of_values_with_no_order_less_than_parameter_compares_provider_values()
    {
        await base.Where_map_of_values_with_no_order_less_than_parameter_compares_provider_values();

        AssertSql(
            """
@value='Low' (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesOwner] AS [c]
WHERE [c].[Rank] < @value
""");
    }

    public override async Task Distinct_decimal_as_string_with_first_child()
    {
        await base.Distinct_decimal_as_string_with_first_child();

        AssertSql(
            """
SELECT [c1].[c], [c3].[Id], [c3].[ParentKey], [c3].[UnconvertedParentKey]
FROM (
    SELECT DISTINCT TRY_CONVERT(decimal(30,5), [c].[DecimalAsString]) AS [c], [c].[DecimalKeyAsString]
    FROM [ConvertedValuesEntity] AS [c]
    WHERE [c].[Id] IN (1, 6)
) AS [c1]
LEFT JOIN (
    SELECT [c2].[Id], [c2].[ParentKey], [c2].[UnconvertedParentKey]
    FROM (
        SELECT [c0].[Id], [c0].[ParentKey], [c0].[UnconvertedParentKey], ROW_NUMBER() OVER(PARTITION BY [c0].[ParentKey] ORDER BY [c0].[Id]) AS [row]
        FROM [ConvertedValuesChild] AS [c0]
    ) AS [c2]
    WHERE [c2].[row] <= 1
) AS [c3] ON [c1].[DecimalKeyAsString] = [c3].[ParentKey]
""");
    }

    public override async Task OrderBy_enum_as_string_of_TPH_hierarchy()
    {
        await base.OrderBy_enum_as_string_of_TPH_hierarchy();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesTphRoot] AS [c]
ORDER BY CASE [c].[EnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[EnumAsString])
END, [c].[Id]
""");
    }

    public override async Task Where_decimal_as_string_of_TPH_derived_type_equal_to_parameter()
    {
        await base.Where_decimal_as_string_of_TPH_derived_type_equal_to_parameter();

        AssertSql(
            """
@value='10' (Precision = 30) (Scale = 5)

SELECT [c].[Id]
FROM [ConvertedValuesTphRoot] AS [c]
WHERE [c].[Discriminator] = N'ConvertedValuesTphLeaf' AND TRY_CONVERT(decimal(30,5), [c].[DecimalAsString]) = @value
""");
    }

    public override async Task Where_enum_as_string_of_TPH_hierarchy_greater_than_parameter()
    {
        await base.Where_enum_as_string_of_TPH_hierarchy_greater_than_parameter();

        AssertSql(
            """
@value_gt1='Mike' (Size = 4000)
@value_gt2='Bravo' (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesTphRoot] AS [c]
WHERE [c].[EnumAsString] IN (@value_gt1, @value_gt2)
""");
    }

    public override async Task OrderBy_enum_as_string_of_TPT_hierarchy()
    {
        await base.OrderBy_enum_as_string_of_TPT_hierarchy();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesTptRoot] AS [c]
ORDER BY CASE [c].[EnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[EnumAsString])
END, [c].[Id]
""");
    }

    public override async Task Where_decimal_as_string_of_TPT_derived_type_equal_to_parameter()
    {
        await base.Where_decimal_as_string_of_TPT_derived_type_equal_to_parameter();

        AssertSql(
            """
@value='10' (Precision = 30) (Scale = 5)

SELECT [c].[Id]
FROM [ConvertedValuesTptRoot] AS [c]
LEFT JOIN [ConvertedValuesTptLeaf] AS [c0] ON [c].[Id] = [c0].[Id]
WHERE [c0].[Id] IS NOT NULL AND TRY_CONVERT(decimal(30,5), [c0].[DecimalAsString]) = @value
""");
    }

    public override async Task Where_enum_as_string_of_TPT_hierarchy_greater_than_parameter()
    {
        await base.Where_enum_as_string_of_TPT_hierarchy_greater_than_parameter();

        AssertSql(
            """
@value_gt1='Mike' (Size = 4000)
@value_gt2='Bravo' (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesTptRoot] AS [c]
WHERE [c].[EnumAsString] IN (@value_gt1, @value_gt2)
""");
    }

    public override async Task OrderBy_enum_as_string_of_TPC_hierarchy()
    {
        await base.OrderBy_enum_as_string_of_TPC_hierarchy();

        AssertSql(
            """
SELECT [u].[Id]
FROM (
    SELECT [c].[Id], [c].[EnumAsString]
    FROM [ConvertedValuesTpcRoot] AS [c]
    UNION ALL
    SELECT [c0].[Id], [c0].[EnumAsString]
    FROM [ConvertedValuesTpcLeaf] AS [c0]
) AS [u]
ORDER BY CASE [u].[EnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [u].[EnumAsString])
END, [u].[Id]
""");
    }

    public override async Task Where_decimal_as_string_of_TPC_derived_type_equal_to_parameter()
    {
        await base.Where_decimal_as_string_of_TPC_derived_type_equal_to_parameter();

        AssertSql(
            """
@value='10' (Precision = 30) (Scale = 5)

SELECT [u].[Id]
FROM (
    SELECT [c].[Id], [c].[DecimalAsString]
    FROM [ConvertedValuesTpcLeaf] AS [c]
) AS [u]
WHERE TRY_CONVERT(decimal(30,5), [u].[DecimalAsString]) = @value
""");
    }

    public override async Task Where_enum_as_string_of_TPC_hierarchy_greater_than_parameter()
    {
        await base.Where_enum_as_string_of_TPC_hierarchy_greater_than_parameter();

        AssertSql(
            """
@value_gt1='Mike' (Size = 4000)
@value_gt2='Bravo' (Size = 4000)

SELECT [u].[Id]
FROM (
    SELECT [c].[Id], [c].[EnumAsString]
    FROM [ConvertedValuesTpcRoot] AS [c]
    UNION ALL
    SELECT [c0].[Id], [c0].[EnumAsString]
    FROM [ConvertedValuesTpcLeaf] AS [c0]
) AS [u]
WHERE [u].[EnumAsString] IN (@value_gt1, @value_gt2)
""");
    }

    public override async Task OrderBy_enum_as_string_of_owned_type()
    {
        await base.OrderBy_enum_as_string_of_owned_type();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesOwner] AS [c]
ORDER BY CASE [c].[Owned_EnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[Owned_EnumAsString])
END, [c].[Id]
""");
    }

    public override async Task Where_decimal_as_string_of_owned_type_equal_to_parameter()
    {
        await base.Where_decimal_as_string_of_owned_type_equal_to_parameter();

        AssertSql(
            """
@value='10' (Precision = 30) (Scale = 5)

SELECT [c].[Id]
FROM [ConvertedValuesOwner] AS [c]
WHERE TRY_CONVERT(decimal(30,5), [c].[Owned_DecimalAsString]) = @value
""");
    }

    public override async Task Where_owned_collection_has_enum_as_string_greater_than_parameter()
    {
        await base.Where_owned_collection_has_enum_as_string_greater_than_parameter();

        AssertSql(
            """
@value_gt1='Mike' (Size = 4000)
@value_gt2='Bravo' (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesOwner] AS [c]
WHERE EXISTS (
    SELECT 1
    FROM [ConvertedValuesOwner_OwnedItems] AS [c0]
    WHERE [c].[Id] = [c0].[ConvertedValuesOwnerId] AND [c0].[EnumAsString] IN (@value_gt1, @value_gt2))
""");
    }

    public override async Task Select_max_decimal_as_string_of_owned_collection()
    {
        await base.Select_max_decimal_as_string_of_owned_collection();

        AssertSql(
            """
SELECT (
    SELECT MAX(TRY_CONVERT(decimal(30,5), [c0].[DecimalAsString]))
    FROM [ConvertedValuesOwner_OwnedItems] AS [c0]
    WHERE [c].[Id] = [c0].[ConvertedValuesOwnerId])
FROM [ConvertedValuesOwner] AS [c]
ORDER BY [c].[Id]
""");
    }

    public override async Task Where_decimal_as_string_key_of_TPC_hierarchy_equal_to_parameter()
    {
        await base.Where_decimal_as_string_key_of_TPC_hierarchy_equal_to_parameter();

        AssertSql(
            """
@value='1.5' (Precision = 10) (Scale = 2)

SELECT [u].[Group]
FROM (
    SELECT [c].[Key], [c].[Group]
    FROM [ConvertedValuesTpcKeyRoot] AS [c]
    UNION ALL
    SELECT [c0].[Key], [c0].[Group]
    FROM [ConvertedValuesTpcKeyLeaf] AS [c0]
) AS [u]
WHERE TRY_CONVERT(decimal(10,2), [u].[Key]) = @value
""");
    }

    public override async Task Join_TPC_hierarchy_on_decimal_as_string_key()
    {
        await base.Join_TPC_hierarchy_on_decimal_as_string_key();

        AssertSql(
            """
SELECT [u].[Group] + [u0].[Group]
FROM (
    SELECT [c].[Key], [c].[Group]
    FROM [ConvertedValuesTpcKeyRoot] AS [c]
    UNION ALL
    SELECT [c0].[Key], [c0].[Group]
    FROM [ConvertedValuesTpcKeyLeaf] AS [c0]
) AS [u]
INNER JOIN (
    SELECT [c1].[Key], [c1].[Group]
    FROM [ConvertedValuesTpcKeyRoot] AS [c1]
    UNION ALL
    SELECT [c2].[Key], [c2].[Group]
    FROM [ConvertedValuesTpcKeyLeaf] AS [c2]
) AS [u0] ON TRY_CONVERT(decimal(10,2), [u].[Key]) = TRY_CONVERT(decimal(10,2), [u0].[Key])
""");
    }

    public override async Task Inline_collection_of_enum_as_string_and_unconverted_enum_Contains_constant()
    {
        await base.Inline_collection_of_enum_as_string_and_unconverted_enum_Contains_constant();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE 1 IN (CASE [c].[EnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[EnumAsString])
END, [c].[UnconvertedEnum])
""");
    }

    public override async Task Inline_collection_of_unconverted_enum_and_enum_as_string_Contains_parameter()
    {
        await base.Inline_collection_of_unconverted_enum_and_enum_as_string_Contains_parameter();

        AssertSql(
            """
@value='1'

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE @value IN ([c].[UnconvertedEnum], CASE [c].[EnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[EnumAsString])
END)
""");
    }

    public override async Task Inline_collection_of_enums_as_string_Contains_compares_provider_values()
    {
        await base.Inline_collection_of_enums_as_string_Contains_compares_provider_values();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE N'Alpha' IN ([c].[EnumAsString], [c].[OtherEnumAsString])
""");
    }

    public override async Task Inline_collection_of_enum_as_string_and_unconverted_enum_Any_greater_than_constant()
    {
        await base.Inline_collection_of_enum_as_string_and_unconverted_enum_Any_greater_than_constant();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE EXISTS (
    SELECT 1
    FROM (VALUES (CASE [c].[EnumAsString]
        WHEN N'Zulu' THEN 0
        WHEN N'Alpha' THEN 1
        WHEN N'Mike' THEN 2
        WHEN N'Bravo' THEN 10
        ELSE TRY_CONVERT(int, [c].[EnumAsString])
    END), ([c].[UnconvertedEnum])) AS [v]([Value])
    WHERE [v].[Value] > 2)
""");
    }

    public override async Task Inline_collection_of_bools_stored_differently_Contains_constant()
    {
        await base.Inline_collection_of_bools_stored_differently_Contains_constant();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE CAST(1 AS bit) IN (CASE
    WHEN [c].[BoolAsString] LIKE N'A%' OR [c].[BoolAsString] LIKE N'a%' THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END, CASE [c].[BoolAsSevenAndThree]
    WHEN 7 THEN CAST(0 AS bit)
    WHEN 3 THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END)
""");
    }

    public override async Task Max_over_inline_collection_of_enums_as_string()
    {
        await base.Max_over_inline_collection_of_enums_as_string();

        if (SqlServerTestEnvironment.IsFunctions2022Supported)
        {
            AssertSql(
                """
SELECT GREATEST(CASE [c].[EnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[EnumAsString])
END, CASE [c].[OtherEnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[OtherEnumAsString])
END)
FROM [ConvertedValuesEntity] AS [c]
ORDER BY [c].[Id]
""");
        }
        else
        {
            AssertSql(
                """
SELECT (
    SELECT MAX(CASE [v].[Value]
        WHEN N'Zulu' THEN 0
        WHEN N'Alpha' THEN 1
        WHEN N'Mike' THEN 2
        WHEN N'Bravo' THEN 10
        ELSE TRY_CONVERT(int, [v].[Value])
    END)
    FROM (VALUES ([c].[EnumAsString]), ([c].[OtherEnumAsString])) AS [v]([Value]))
FROM [ConvertedValuesEntity] AS [c]
ORDER BY [c].[Id]
""");
        }
    }

    public override async Task Min_over_inline_collection_of_enum_as_string_and_constant()
    {
        await base.Min_over_inline_collection_of_enum_as_string_and_constant();

        if (SqlServerTestEnvironment.IsFunctions2022Supported)
        {
            AssertSql(
                """
SELECT LEAST(CASE [c].[EnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[EnumAsString])
END, 2)
FROM [ConvertedValuesEntity] AS [c]
ORDER BY [c].[Id]
""");
        }
        else
        {
            AssertSql(
                """
SELECT (
    SELECT MIN(CASE [v].[Value]
        WHEN N'Zulu' THEN 0
        WHEN N'Alpha' THEN 1
        WHEN N'Mike' THEN 2
        WHEN N'Bravo' THEN 10
        ELSE TRY_CONVERT(int, [v].[Value])
    END)
    FROM (VALUES ([c].[EnumAsString]), (N'Mike')) AS [v]([Value]))
FROM [ConvertedValuesEntity] AS [c]
ORDER BY [c].[Id]
""");
        }
    }

    public override async Task Max_over_inline_collection_of_enum_as_string_and_unconverted_enum()
    {
        await base.Max_over_inline_collection_of_enum_as_string_and_unconverted_enum();

        if (SqlServerTestEnvironment.IsFunctions2022Supported)
        {
            AssertSql(
                """
SELECT GREATEST(CASE [c].[EnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[EnumAsString])
END, [c].[UnconvertedEnum])
FROM [ConvertedValuesEntity] AS [c]
ORDER BY [c].[Id]
""");
        }
        else
        {
            AssertSql(
                """
SELECT (
    SELECT MAX([v].[Value])
    FROM (VALUES (CASE [c].[EnumAsString]
        WHEN N'Zulu' THEN 0
        WHEN N'Alpha' THEN 1
        WHEN N'Mike' THEN 2
        WHEN N'Bravo' THEN 10
        ELSE TRY_CONVERT(int, [c].[EnumAsString])
    END), ([c].[UnconvertedEnum])) AS [v]([Value]))
FROM [ConvertedValuesEntity] AS [c]
ORDER BY [c].[Id]
""");
        }
    }

    public override async Task Math_Max_of_int_as_string_and_unconverted_int()
    {
        await base.Math_Max_of_int_as_string_and_unconverted_int();

        if (SqlServerTestEnvironment.IsFunctions2022Supported)
        {
            AssertSql(
                """
SELECT GREATEST(TRY_CONVERT(int, [c].[IntAsString]), [c].[Id])
FROM [ConvertedValuesEntity] AS [c]
ORDER BY [c].[Id]
""");
        }
        else
        {
            AssertSql(
                """
SELECT [c].[IntAsString], [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY [c].[Id]
""");
        }
    }

    public override async Task Math_Min_of_int_as_string_and_parameter()
    {
        await base.Math_Min_of_int_as_string_and_parameter();

        if (SqlServerTestEnvironment.IsFunctions2022Supported)
        {
            AssertSql(
                """
@value='9'

SELECT LEAST(TRY_CONVERT(int, [c].[IntAsString]), @value)
FROM [ConvertedValuesEntity] AS [c]
ORDER BY [c].[Id]
""");
        }
        else
        {
            AssertSql(
                """
SELECT [c].[IntAsString]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY [c].[Id]
""");
        }
    }

    public override async Task Max_over_inline_collection_of_nullable_enum_as_string_logs_what_is_converted_in_the_query()
    {
        await base.Max_over_inline_collection_of_nullable_enum_as_string_logs_what_is_converted_in_the_query();

        if (SqlServerTestEnvironment.IsFunctions2022Supported)
        {
            AssertSql(
                """
SELECT GREATEST(CASE [c].[NullableEnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[NullableEnumAsString])
END, CASE [c].[OtherEnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[OtherEnumAsString])
END)
FROM [ConvertedValuesEntity] AS [c]
ORDER BY [c].[Id]
""");
        }
        else
        {
            AssertSql(
                """
SELECT (
    SELECT MAX(CASE [v].[Value]
        WHEN N'Zulu' THEN 0
        WHEN N'Alpha' THEN 1
        WHEN N'Mike' THEN 2
        WHEN N'Bravo' THEN 10
        ELSE TRY_CONVERT(int, [v].[Value])
    END)
    FROM (VALUES ([c].[NullableEnumAsString]), ([c].[OtherEnumAsString])) AS [v]([Value]))
FROM [ConvertedValuesEntity] AS [c]
ORDER BY [c].[Id]
""");
        }
    }

    public override async Task Where_int_as_string_plus_constant_greater_than_constant()
    {
        await base.Where_int_as_string_plus_constant_greater_than_constant();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE TRY_CONVERT(int, [c].[IntAsString]) + 1 > 10
""");
    }

    public override async Task Select_int_as_string_plus_itself()
    {
        await base.Select_int_as_string_plus_itself();

        AssertSql(
            """
SELECT TRY_CONVERT(int, [c].[IntAsString]) + TRY_CONVERT(int, [c].[IntAsString])
FROM [ConvertedValuesEntity] AS [c]
ORDER BY [c].[Id]
""");
    }

    public override async Task Select_text_concatenated_with_int_as_string()
    {
        await base.Select_text_concatenated_with_int_as_string();

        AssertSql(
            """
SELECT ISNULL([c].[PlainText], N'') + CAST([c].[IntAsString] AS nvarchar(max))
FROM [ConvertedValuesEntity] AS [c]
ORDER BY [c].[Id]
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
SELECT [c].[EnumAsLong]
FROM [ConvertedValuesEntity] AS [c]
UNION ALL
SELECT [c0].[UnconvertedEnum] AS [EnumAsLong]
FROM [ConvertedValuesEntity] AS [c0]
""");
    }

    public override async Task Where_double_as_string_equal_to_parameter()
    {
        await base.Where_double_as_string_equal_to_parameter();

        AssertSql(
            """
@value='1E+300' (Nullable = false) (Size = 64)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[DoubleAsString] = @value
""");
    }

    protected override int ConversionsOfMaxOverTwoNullableValues
        => SqlServerTestEnvironment.IsFunctions2022Supported ? 2 : 1;

    public override async Task Greatest_of_enum_as_string_and_unconverted_enum()
    {
        if (SqlServerTestEnvironment.IsFunctions2022Supported)
        {
            await base.Greatest_of_enum_as_string_and_unconverted_enum();

            AssertSql(
                """
SELECT GREATEST(CASE [c].[EnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[EnumAsString])
END, [c].[UnconvertedEnum])
FROM [ConvertedValuesEntity] AS [c]
ORDER BY [c].[Id]
""");
        }
        else
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => base.Greatest_of_enum_as_string_and_unconverted_enum());
        }
    }

    public override async Task Least_of_enums_as_string()
    {
        if (SqlServerTestEnvironment.IsFunctions2022Supported)
        {
            await base.Least_of_enums_as_string();

            AssertSql(
                """
SELECT LEAST(CASE [c].[EnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[EnumAsString])
END, CASE [c].[OtherEnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[OtherEnumAsString])
END)
FROM [ConvertedValuesEntity] AS [c]
ORDER BY [c].[Id]
""");
        }
        else
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => base.Least_of_enums_as_string());
        }
    }

    public override async Task Conditional_with_enum_as_string_and_unconverted_enum()
    {
        await base.Conditional_with_enum_as_string_and_unconverted_enum();

        AssertSql(
            """
SELECT CASE
    WHEN [c].[Id] > 3 THEN CASE [c].[EnumAsString]
        WHEN N'Zulu' THEN 0
        WHEN N'Alpha' THEN 1
        WHEN N'Mike' THEN 2
        WHEN N'Bravo' THEN 10
        ELSE TRY_CONVERT(int, [c].[EnumAsString])
    END
    ELSE [c].[UnconvertedEnum]
END
FROM [ConvertedValuesEntity] AS [c]
ORDER BY [c].[Id]
""");
    }

    public override async Task Conditional_with_enum_as_string_and_unconverted_enum_equal_to_constant()
    {
        await base.Conditional_with_enum_as_string_and_unconverted_enum_equal_to_constant();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE CASE
    WHEN [c].[Id] > 3 THEN CASE [c].[EnumAsString]
        WHEN N'Zulu' THEN 0
        WHEN N'Alpha' THEN 1
        WHEN N'Mike' THEN 2
        WHEN N'Bravo' THEN 10
        ELSE TRY_CONVERT(int, [c].[EnumAsString])
    END
    ELSE [c].[UnconvertedEnum]
END = 1
""");
    }

    public override async Task Conditional_with_enums_as_string_keeps_provider_values()
    {
        await base.Conditional_with_enums_as_string_keeps_provider_values();

        AssertSql(
            """
SELECT CASE
    WHEN [c].[Id] > 3 THEN [c].[EnumAsString]
    ELSE [c].[OtherEnumAsString]
END
FROM [ConvertedValuesEntity] AS [c]
ORDER BY [c].[Id]
""");
    }

    public override async Task Conditional_with_enum_as_string_and_constant_keeps_provider_values()
    {
        await base.Conditional_with_enum_as_string_and_constant_keeps_provider_values();

        AssertSql(
            """
SELECT CASE
    WHEN [c].[Id] > 3 THEN [c].[EnumAsString]
    ELSE N'Mike'
END
FROM [ConvertedValuesEntity] AS [c]
ORDER BY [c].[Id]
""");
    }

    public override async Task Coalesce_of_nullable_enum_as_string_and_unconverted_enum()
    {
        await base.Coalesce_of_nullable_enum_as_string_and_unconverted_enum();

        AssertSql(
            """
SELECT COALESCE(CASE [c].[NullableEnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE TRY_CONVERT(int, [c].[NullableEnumAsString])
END, [c].[UnconvertedEnum])
FROM [ConvertedValuesEntity] AS [c]
ORDER BY [c].[Id]
""");
    }

    [Fact]
    public virtual void Check_all_tests_overridden()
        => TestHelpers.AssertAllMethodsOverridden(GetType());

    private void AssertSql(params string[] expected)
        => Fixture.TestSqlLoggerFactory.AssertBaseline(expected);

    public class ConvertedValuesQuerySqlServerFixture : ConvertedValuesQueryFixtureBase, ITestSqlLoggerFactory
    {
        public TestSqlLoggerFactory TestSqlLoggerFactory
            => (TestSqlLoggerFactory)ListLoggerFactory;

        protected override ITestStoreFactory TestStoreFactory
            => SqlServerTestStoreFactory.Instance;

        public override DbContextOptionsBuilder AddOptions(DbContextOptionsBuilder builder)
            => SqlServerTestEnvironment.SetCompatibilityLevelFromEnvironment(base.AddOptions(builder));

        protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
        {
            base.OnModelCreating(modelBuilder, context);

            modelBuilder.Entity<RowVersionEntity>().Property(e => e.Version).IsRowVersion().HasConversion<byte[]>();
            modelBuilder.Entity<DefaultRowVersionEntity>().Property(e => e.Version).IsRowVersion();
            modelBuilder.Entity<ConvertedValuesEntity>().Property<DateTime>("Day").HasColumnType("date");
            modelBuilder.Entity<ConvertedValuesEdge>(
                b =>
                {
                    b.Property(e => e.MillisecondDateTime).HasColumnType("datetime2(3)");
                    b.Property(e => e.MinuteDateTime).HasColumnType("smalldatetime");
                    b.Property(e => e.CoarseDateTime).HasColumnType("datetime");
                });
        }

        protected override async Task SeedAsync(ConvertedValuesContext context)
        {
            await base.SeedAsync(context);

            context.AddRange(new RowVersionEntity(), new RowVersionEntity());
            context.AddRange(new DefaultRowVersionEntity(), new DefaultRowVersionEntity());
            await context.SaveChangesAsync();
        }
    }

    public class RowVersionEntity
    {
        public int Id { get; set; }
        public long Version { get; set; }
    }

    public class DefaultRowVersionEntity
    {
        public int Id { get; set; }
        public ulong Version { get; set; }
    }
}
