// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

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
    ELSE CAST([c].[EnumAsString] AS int)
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
    ELSE CAST([c].[OtherEnumAsString] AS int)
END DESC, CASE [c].[EnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE CAST([c].[EnumAsString] AS int)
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
    ELSE CAST([c].[EnumAsString] AS int)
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
    ELSE CAST([c].[EnumAsString] AS int)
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
@value_gt1='Mike' (Nullable = false) (Size = 4000)
@value_gt2='Bravo' (Nullable = false) (Size = 4000)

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
@value_ge1='Alpha' (Nullable = false) (Size = 4000)
@value_ge2='Mike' (Nullable = false) (Size = 4000)
@value_ge3='Bravo' (Nullable = false) (Size = 4000)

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
@value_gt1='Mike' (Nullable = false) (Size = 4000)
@value_gt2='Bravo' (Nullable = false) (Size = 4000)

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
    ELSE CAST([c].[EnumAsString] AS int)
END > CASE [c].[OtherEnumAsString]
    WHEN N'Zulu' THEN 0
    WHEN N'Alpha' THEN 1
    WHEN N'Mike' THEN 2
    WHEN N'Bravo' THEN 10
    ELSE CAST([c].[OtherEnumAsString] AS int)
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
    ELSE CAST([c].[EnumAsString] AS int)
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
    ELSE CAST([c].[EnumAsString] AS int)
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
    ELSE CAST([c].[EnumAsString] AS int)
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
    ELSE CAST([c].[EnumAsString] AS int)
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
    ELSE CAST([c].[NullableEnumAsString] AS int)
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
    ELSE CAST([c].[EnumAsString] AS int)
END = (
    SELECT MAX(CASE [c0].[EnumAsString]
        WHEN N'Zulu' THEN 0
        WHEN N'Alpha' THEN 1
        WHEN N'Mike' THEN 2
        WHEN N'Bravo' THEN 10
        ELSE CAST([c0].[EnumAsString] AS int)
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
ORDER BY CAST([c].[IntAsString] AS int)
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
WHERE CAST([c].[IntAsString] AS int) > @value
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
SELECT MAX(CAST([c].[IntAsString] AS int))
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
ORDER BY CAST([c].[DecimalAsString] AS decimal(30,5)), [c].[Id]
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
WHERE CAST([c].[DecimalAsString] AS decimal(30,5)) > @value
""");
    }

    public override async Task Max_decimal_as_string()
    {
        await base.Max_decimal_as_string();

        AssertSql(
            """
SELECT MAX(CAST([c].[DecimalAsString] AS decimal(30,5)))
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

        Assert.Single(Fixture.ListLoggerFactory.Log, l => l.Id == RelationalEventId.ProviderValueComparedInQueryWarning);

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
ORDER BY CAST([c].[DateTimeOffsetAsString] AS datetimeoffset)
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
WHERE CAST([c].[DateTimeOffsetAsString] AS datetimeoffset) > @value
""");
    }

    public override async Task OrderBy_bool_as_string()
    {
        await base.OrderBy_bool_as_string();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
ORDER BY CASE [c].[BoolAsString]
    WHEN N'Off' THEN CAST(0 AS bit)
    WHEN N'Active' THEN CAST(1 AS bit)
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
WHERE CAST([c].[DecimalAsString] AS decimal(30,5)) = @value
""");
    }

    public override async Task Where_decimal_as_string_not_equal_to_constant()
    {
        await base.Where_decimal_as_string_not_equal_to_constant();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE CAST([c].[DecimalAsString] AS decimal(30,5)) <> 10.0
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
WHERE CAST([c].[DecimalAsString] AS decimal(30,5)) = @value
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
WHERE CAST([c].[DecimalAsString] AS decimal(30,5)) = @value
""");
    }

    public override async Task Where_decimal_as_string_equal_to_decimal_as_string_column()
    {
        await base.Where_decimal_as_string_equal_to_decimal_as_string_column();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE CAST([c].[DecimalAsString] AS decimal(30,5)) = CAST([c].[OtherDecimalAsString] AS decimal(30,5))
""");
    }

    public override async Task Contains_decimal_as_string_in_inline_values()
    {
        await base.Contains_decimal_as_string_in_inline_values();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE CAST([c].[DecimalAsString] AS decimal(30,5)) IN (10.0, 2.125)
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
WHERE CAST([c].[DecimalAsString] AS decimal(30,5)) IN (@values1, @values2)
""");
    }

    public override async Task Contains_decimal_as_string_in_subquery()
    {
        await base.Contains_decimal_as_string_in_subquery();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE CAST([c].[DecimalAsString] AS decimal(30,5)) IN (
    SELECT CAST([c0].[DecimalAsString] AS decimal(30,5))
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
    SELECT CAST([c].[DecimalAsString] AS decimal(30,5)) AS [Key]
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
    SELECT [c].[BoolAsString], CAST([c].[DecimalAsString] AS decimal(30,5)) AS [DecimalAsString0]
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
SELECT DISTINCT CAST([c].[DecimalAsString] AS decimal(30,5))
FROM [ConvertedValuesEntity] AS [c]
""");
    }

    public override async Task Union_decimal_as_string()
    {
        await base.Union_decimal_as_string();

        AssertSql(
            """
SELECT CAST([c].[DecimalAsString] AS decimal(30,5)) AS [c]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[Group] = 1
UNION
SELECT CAST([c0].[DecimalAsString] AS decimal(30,5)) AS [c]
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
    ELSE CAST([c].[EnumAsString] AS int)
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
@low_ge1='Alpha' (Nullable = false) (Size = 4000)
@low_ge2='Mike' (Nullable = false) (Size = 4000)
@low_ge3='Bravo' (Nullable = false) (Size = 4000)
@high_lt1='Zulu' (Nullable = false) (Size = 4000)
@high_lt2='Alpha' (Nullable = false) (Size = 4000)
@high_lt3='Mike' (Nullable = false) (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[EnumAsString] IN (@low_ge1, @low_ge2, @low_ge3) AND [c].[EnumAsString] IN (@high_lt1, @high_lt2, @high_lt3)
""");
    }

    public override async Task Where_enum_as_string_greater_than_parameter_without_a_name()
    {
        await base.Where_enum_as_string_greater_than_parameter_without_a_name();

        AssertSql(
            """
@p_gt1='Alpha' (Nullable = false) (Size = 4000)
@p_gt2='Mike' (Nullable = false) (Size = 4000)
@p_gt3='Bravo' (Nullable = false) (Size = 4000)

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
@value_gt1='Alpha' (Nullable = false) (Size = 4000)
@value_gt2='Mike' (Nullable = false) (Size = 4000)
@value_gt3='Bravo' (Nullable = false) (Size = 4000)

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
@value_gt1='Mike' (Nullable = false) (Size = 4000)
@value_gt2='Bravo' (Nullable = false) (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[EnumAsString] IN (@value_gt1, @value_gt2)
ORDER BY [c].[Id]
""",
            //
            """
@value_gt1='Bravo' (Nullable = false) (Size = 4000)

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
WHERE CAST([c].[IntAsString] AS int) = [c].[Id] + 8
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
    ELSE CAST([c].[EnumAsString] AS int)
END = [c].[Id] - 1
""");
    }

    public override void Where_DateTime_as_binary_equal_to_unconverted_column_logs_a_warning()
    {
        base.Where_DateTime_as_binary_equal_to_unconverted_column_logs_a_warning();

        AssertSql();
    }

    public override async Task Converting_a_provider_value_logs_a_warning()
    {
        await base.Converting_a_provider_value_logs_a_warning();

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
    ELSE CAST([c].[EnumAsString] AS int)
END, [c].[Id]
OFFSET @p ROWS
""");
    }

    public override async Task Comparing_a_provider_value_through_a_value_list_logs_no_warning()
    {
        await base.Comparing_a_provider_value_through_a_value_list_logs_no_warning();

        AssertSql(
            """
@value_gt1='Alpha' (Nullable = false) (Size = 4000)
@value_gt2='Mike' (Nullable = false) (Size = 4000)
@value_gt3='Bravo' (Nullable = false) (Size = 4000)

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
@value_gt1='Mike' (Nullable = false) (Size = 4000)
@value_gt2='Bravo' (Nullable = false) (Size = 4000)
@value_lt1='Zulu' (Nullable = false) (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[EnumAsString] IN (@value_gt1, @value_gt2) AND EXISTS (
    SELECT 1
    FROM [ConvertedValuesEntity] AS [c0]
    WHERE [c0].[Id] <> [c].[Id] AND [c0].[EnumAsString] = @value_lt1)
""");
    }

    public override async Task Where_enum_as_string_compared_with_one_parameter_twice()
    {
        await base.Where_enum_as_string_compared_with_one_parameter_twice();

        AssertSql(
            """
@value_gt1='Mike' (Nullable = false) (Size = 4000)
@value_gt2='Bravo' (Nullable = false) (Size = 4000)
@value_lt1='Zulu' (Nullable = false) (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[EnumAsString] IN (@value_gt1, @value_gt2) OR [c].[OtherEnumAsString] = @value_lt1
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
@value_lt1='Zulu' (Nullable = false) (Size = 4000)
@value_lt2='Alpha' (Nullable = false) (Size = 4000)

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
@value_le1='Zulu' (Nullable = false) (Size = 4000)
@value_le2='Alpha' (Nullable = false) (Size = 4000)
@value_le3='Mike' (Nullable = false) (Size = 4000)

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
@value_gt1='Alpha' (Nullable = false) (Size = 4000)
@value_gt2='Mike' (Nullable = false) (Size = 4000)
@value_gt3='Bravo' (Nullable = false) (Size = 4000)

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
WHERE CAST([c].[DecimalAsString] AS decimal(30,5)) <> @value
""");
    }

    public override async Task Where_int_as_string_CompareTo_constant()
    {
        await base.Where_int_as_string_CompareTo_constant();

        AssertSql(
            """
SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE CAST([c].[IntAsString] AS int) > 9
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
WHERE CAST([c].[DecimalAsString] AS decimal(30,5)) = @value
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
WHERE CAST([c].[NullableDecimalAsString] AS decimal(30,5)) <> @value OR [c].[NullableDecimalAsString] IS NULL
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
ORDER BY CAST([c].[NullableDecimalAsString] AS decimal(30,5)), [c].[Id]
""");
    }

    public override async Task GroupBy_nullable_decimal_as_string_with_key()
    {
        await base.GroupBy_nullable_decimal_as_string_with_key();

        AssertSql(
            """
SELECT [c0].[Key], COUNT(*) AS [Count]
FROM (
    SELECT CAST([c].[NullableDecimalAsString] AS decimal(30,5)) AS [Key]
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
    SELECT CAST([c].[DecimalAsString] AS decimal(30,5)) AS [Key]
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
SELECT COUNT(DISTINCT (CAST([c].[DecimalAsString] AS decimal(30,5))))
FROM [ConvertedValuesEntity] AS [c]
GROUP BY [c].[BoolAsString]
""");
    }

    public override async Task Intersect_decimal_as_string()
    {
        await base.Intersect_decimal_as_string();

        AssertSql(
            """
SELECT CAST([c].[DecimalAsString] AS decimal(30,5)) AS [c]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[Group] = 1
INTERSECT
SELECT CAST([c0].[DecimalAsString] AS decimal(30,5)) AS [c]
FROM [ConvertedValuesEntity] AS [c0]
WHERE [c0].[Group] = 2
""");
    }

    public override async Task Except_decimal_as_string()
    {
        await base.Except_decimal_as_string();

        AssertSql(
            """
SELECT CAST([c].[DecimalAsString] AS decimal(30,5)) AS [c]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[Group] = 1
EXCEPT
SELECT CAST([c0].[DecimalAsString] AS decimal(30,5)) AS [c]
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
        Assert.Equal(await entities.MaxAsync(e => e.Version), await entities.OrderByDescending(e => e.Version).Select(e => e.Version).FirstAsync());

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
    ELSE CAST([c].[EnumWithUnnamedValuesAsString] AS int)
END, [c].[Id]
""");
    }

    public override async Task Where_enum_as_string_greater_than_parameter_leaves_out_values_that_have_no_name()
    {
        await base.Where_enum_as_string_greater_than_parameter_leaves_out_values_that_have_no_name();

        AssertSql(
            """
@value_gt1='Mike' (Nullable = false) (Size = 4000)
@value_gt2='Bravo' (Nullable = false) (Size = 4000)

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
    ELSE CAST([c].[EnumWithUnnamedValuesAsString] AS int)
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
@value_gt1='Mike' (Nullable = false) (Size = 4000)
@value_gt2='Bravo' (Nullable = false) (Size = 4000)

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
WHERE CAST([c].[DecimalAsString] AS decimal(30,5)) = @value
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
@value_gt1='Mike' (Nullable = false) (Size = 4000)
@value_gt2='Bravo' (Nullable = false) (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE [c].[EnumAsString] IN (@value_gt1, @value_gt2)
""",
            //
            """
@value_gt1='Bravo' (Nullable = false) (Size = 4000)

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
INNER JOIN [ConvertedValuesEntity] AS [c0] ON CAST([c].[DecimalAsString] AS decimal(30,5)) = CAST([c0].[OtherDecimalAsString] AS decimal(30,5))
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
    ELSE CAST([c].[EnumAsNonUnicodeString] AS int)
END, [c].[Id]
""");
    }

    public override async Task Where_enum_as_non_unicode_string_with_length_greater_than_parameter()
    {
        await base.Where_enum_as_non_unicode_string_with_length_greater_than_parameter();

        AssertSql(
            """
@value_gt1='Mike' (Nullable = false) (Size = 20) (DbType = AnsiString)
@value_gt2='Bravo' (Nullable = false) (Size = 20) (DbType = AnsiString)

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
    ELSE CAST([c].[Details_Status] AS int)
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
WHERE CAST([c].[Details_Amount] AS decimal(30,5)) = @value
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
    ELSE CAST(JSON_VALUE([c].[JsonDetails], '$.Status' RETURNING nvarchar(max)) AS int)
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
    ELSE CAST(JSON_VALUE([c].[JsonDetails], '$.Status') AS int)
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
@value_gt1='Mike' (Nullable = false) (Size = 4000)
@value_gt2='Bravo' (Nullable = false) (Size = 4000)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE JSON_VALUE([c].[JsonDetails], '$.Status' RETURNING nvarchar(max)) IN (@value_gt1, @value_gt2)
""");
        }
        else
        {
            AssertSql(
                """
@value_gt1='Mike' (Nullable = false) (Size = 4000)
@value_gt2='Bravo' (Nullable = false) (Size = 4000)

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
WHERE CAST(JSON_VALUE([c].[JsonDetails], '$.Amount' RETURNING nvarchar(64)) AS decimal(30,5)) = @value
""");
        }
        else
        {
            AssertSql(
                """
@value='10.000' (Precision = 30) (Scale = 5)

SELECT [c].[Id]
FROM [ConvertedValuesEntity] AS [c]
WHERE CAST(JSON_VALUE([c].[JsonDetails], '$.Amount') AS decimal(30,5)) = @value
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
            modelBuilder.Entity<ConvertedValuesEntity>().Property<DateTime>("Day").HasColumnType("date");
        }

        protected override async Task SeedAsync(ConvertedValuesContext context)
        {
            await base.SeedAsync(context);

            context.AddRange(new RowVersionEntity(), new RowVersionEntity());
            await context.SaveChangesAsync();
        }
    }

    public class RowVersionEntity
    {
        public int Id { get; set; }
        public long Version { get; set; }
    }
}
