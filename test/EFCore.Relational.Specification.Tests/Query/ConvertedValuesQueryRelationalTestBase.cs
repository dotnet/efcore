// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Globalization;
using System.Net;
using Microsoft.EntityFrameworkCore.Diagnostics.Internal;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Microsoft.EntityFrameworkCore.Query;

#nullable disable

public abstract class ConvertedValuesQueryRelationalTestBase<TFixture>(TFixture fixture) : QueryTestBase<TFixture>(fixture)
    where TFixture : ConvertedValuesQueryRelationalTestBase<TFixture>.ConvertedValuesQueryFixtureBase, new()
{
    [Fact]
    public virtual Task OrderBy_enum_as_string()
        => AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.EnumAsString).ThenBy(e => e.Id).Select(e => e.Id), assertOrder: true);

    [Fact]
    public virtual Task OrderByDescending_ThenBy_enum_as_string()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().OrderByDescending(e => e.OtherEnumAsString).ThenBy(e => e.EnumAsString).ThenBy(e => e.Id)
                .Select(e => e.Id),
            assertOrder: true);

    [Fact]
    public virtual Task OrderBy_enum_as_string_after_projection()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Select(e => new { e.Id, Value = e.EnumAsString }).OrderBy(e => e.Value).ThenBy(e => e.Id)
                .Select(e => e.Id),
            assertOrder: true);

    [Fact]
    public virtual Task OrderBy_enum_as_string_Skip_Take()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.EnumAsString).ThenBy(e => e.Id).Skip(1).Take(3).Select(e => e.Id),
            assertOrder: true);

    [Fact]
    public virtual Task Where_enum_as_string_greater_than_constant()
        => AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => e.EnumAsString > ConvertedEnum.Alpha).Select(e => e.Id));

    [Fact]
    public virtual Task Where_enum_as_string_greater_than_parameter()
    {
        var value = ConvertedEnum.Alpha;

        return AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => e.EnumAsString > value).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Where_parameter_less_than_or_equal_enum_as_string()
    {
        var value = ConvertedEnum.Alpha;

        return AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => value <= e.EnumAsString).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Where_coalesced_nullable_enum_as_string_greater_than_parameter()
    {
        var value = ConvertedEnum.Alpha;

        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => (e.NullableEnumAsString ?? ConvertedEnum.Mike) > value).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Where_enum_as_string_greater_than_enum_as_string_column()
        => AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => e.EnumAsString > e.OtherEnumAsString).Select(e => e.Id));

    [Fact]
    public virtual Task Where_enum_as_string_greater_than_unconverted_enum_column()
        => AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => e.EnumAsString > e.UnconvertedEnum).Select(e => e.Id));

    [Fact]
    public virtual Task Where_enum_as_string_equal_to_unconverted_enum_column()
        => AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => e.EnumAsString == e.UnconvertedEnum).Select(e => e.Id));

    [Fact]
    public virtual Task Where_enum_as_string_equal_to_parameter_compares_provider_values()
    {
        var value = ConvertedEnum.Alpha;

        return AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => e.EnumAsString == value).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Max_enum_as_string()
        => AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().GroupBy(e => e.Group).Select(g => g.Max(e => e.EnumAsString)));

    [Fact]
    public virtual Task Min_enum_as_string()
        => AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().GroupBy(e => e.Group).Select(g => g.Min(e => e.EnumAsString)));

    [Fact]
    public virtual Task Max_nullable_enum_as_string()
        => AssertQueryScalar<ConvertedEnum>(
            async: true, ss => ss.Set<ConvertedValuesEntity>().GroupBy(e => e.Group).Select(g => g.Max(e => e.NullableEnumAsString)));

    [Fact]
    public virtual Task Where_enum_as_string_equal_to_Max_subquery()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>()
                .Where(e => e.EnumAsString == ss.Set<ConvertedValuesEntity>().Select(o => o.EnumAsString).Max())
                .Select(e => e.Id));

    [Fact]
    public virtual Task OrderBy_int_as_string()
        => AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.IntAsString).Select(e => e.Id), assertOrder: true);

    [Fact]
    public virtual Task Where_int_as_string_greater_than_parameter()
    {
        var value = 9;

        return AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => e.IntAsString > value).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Where_int_as_string_equal_to_parameter_compares_provider_values()
    {
        var value = 9;

        return AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => e.IntAsString == value).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Max_int_as_string()
        => AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().GroupBy(e => e.Group).Select(g => g.Max(e => e.IntAsString)));

    [Fact]
    public virtual Task OrderBy_decimal_as_string()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.DecimalAsString).ThenBy(e => e.Id).Select(e => e.Id), assertOrder: true);

    [Fact]
    public virtual Task Where_decimal_as_string_greater_than_parameter()
    {
        var value = 10.0m;

        return AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => e.DecimalAsString > value).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Max_decimal_as_string()
        => AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().GroupBy(e => e.Group).Select(g => g.Max(e => e.DecimalAsString)));

    [Fact]
    public virtual Task OrderBy_decimal_as_string_without_precision()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.DecimalAsStringWithoutPrecision).ThenBy(e => e.Id).Select(e => e.Id),
            assertOrder: true);

    [Fact]
    public virtual Task OrderBy_DateTimeOffset_as_string()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.DateTimeOffsetAsString).ThenBy(e => e.Id).Select(e => e.Id),
            assertOrder: true);

    [Fact]
    public virtual Task GroupBy_DateTimeOffset_as_string_groups_equal_instants()
        // Two of the rows have one instant at two offsets, which are equal values and different text.
        => AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().GroupBy(e => e.DateTimeOffsetAsString).Select(g => g.Count()));

    [Fact]
    public virtual Task Where_DateTimeOffset_as_string_greater_than_parameter()
    {
        var value = new DateTimeOffset(2020, 1, 1, 12, 15, 0, TimeSpan.Zero);

        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => e.DateTimeOffsetAsString > value).Select(e => e.Id));
    }

    [Fact]
    public virtual Task OrderBy_bool_as_string()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.BoolAsString).ThenBy(e => e.Id).Select(e => e.Id), assertOrder: true);

    [Fact]
    public virtual async Task OrderBy_DateTime_as_ticks_orders_provider_values()
    {
        await AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.DateTimeAsTicks).Select(e => e.Id), assertOrder: true);

        AssertProviderValueEvents(converted: false, usedAsStored: false);
    }

    [Fact]
    public virtual Task OrderBy_value_converted_by_default_orders_provider_values()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.Address).Select(e => e.Id),
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.Address.ToString(), StringComparer.Ordinal).Select(e => e.Id),
            assertOrder: true);

    [Fact]
    public virtual async Task OrderBy_DateTime_as_binary_orders_provider_values()
    {
        // The provider cannot convert the binary form, so the query is translated as it was before converters described their
        // provider values. These values all have the same kind, for which the binary form happens to sort like them.
        await AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.DateTimeAsBinary).Select(e => e.Id), assertOrder: true);

        var (level, _, message, _, _) = Assert.Single(
            Fixture.ListLoggerFactory.Log, l => l.Id == CoreEventId.ProviderValueUsedInQueryWarning);

        Assert.Equal(LogLevel.Warning, level);
        Assert.Equal(
            CoreResources.LogProviderValueUsedInQuery(new TestLogger<TestRelationalLoggingDefinitions>())
                .GenerateMessage("ConvertedValuesEntity.DateTimeAsBinary", nameof(DateTimeToBinaryConverter), nameof(DateTime)),
            message);
    }

    [Fact]
    public virtual async Task Where_DateTime_as_binary_less_than_parameter_compares_provider_values()
    {
        var value = new DateTime(2024, 1, 1);

        await AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => e.DateTimeAsBinary < value).Select(e => e.Id));

        AssertProviderValueEvents(converted: false, usedAsStored: true);
    }

    [Fact]
    public virtual async Task Max_DateTime_as_binary_takes_the_greatest_provider_value()
    {
        await AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().GroupBy(e => e.Group).Select(g => g.Max(e => e.DateTimeAsBinary)));

        AssertProviderValueEvents(converted: false, usedAsStored: true);
    }

    [Fact]
    public virtual Task Where_complex_type_equal_to_parameter()
    {
        var details = new ConvertedValuesDetails { Status = ConvertedEnum.Zulu, Amount = 10.000m };

        // The comparison of the complex type is one comparison for each of its properties, each in the form that compares.
        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => e.Details == details).Select(e => e.Id),
            ss => ss.Set<ConvertedValuesEntity>()
                .Where(e => e.Details.Status == details.Status && e.Details.Amount == details.Amount).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Where_json_collection_has_enum_as_string_greater_than_parameter()
    {
        var value = ConvertedEnum.Mike;

        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => e.JsonItems.Any(i => i.Status > value)).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Where_json_collection_has_decimal_as_string_equal_to_parameter()
    {
        var value = 10.000m;

        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => e.JsonItems.Any(i => i.Amount == value)).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Select_first_of_json_collection_ordered_by_enum_as_string()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>()
                .Select(e => e.JsonItems.OrderBy(i => i.Status).ThenBy(i => i.Amount).Select(i => i.Amount).First()));

    [Fact]
    public virtual Task Where_two_enums_as_string_greater_than_the_same_parameter()
    {
        var value = ConvertedEnum.Alpha;

        // Both comparisons need the same names, which are found once.
        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => e.EnumAsString > value && e.OtherEnumAsString > value).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Where_two_values_with_equal_maps_greater_than_the_same_parameter()
    {
        var value = 1;

        // The maps are two that were declared with the same entries, so the provider values are also found once.
        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => e.Level > value && e.OtherLevel > value).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Where_enum_as_string_greater_than_parameter_with_another_parameter_named_like_its_list()
    {
        var value = ConvertedEnum.Alpha;
        var value_gt = 2;

        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => e.EnumAsString > value && e.Id >= value_gt).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Where_enum_as_string_greater_than_parameter_in_subquery_with_another_parameter_named_like_its_list()
    {
        var value = ConvertedEnum.Alpha;
        var value_gt = 2;

        // The list is made in the subquery, before the other parameter is translated.
        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>()
                .Where(
                    e => ss.Set<ConvertedValuesEntity>().Any(o => o.Group == e.Group && o.EnumAsString > value)
                        && e.Id >= value_gt)
                .Select(e => e.Id));
    }

    // A value that is set is stored and not compared, so nothing converts it: the three tests that follow set a column to a
    // value in another form. What the database does with it depends on the database.
    [Fact]
    public virtual Task ExecuteUpdate_sets_unconverted_enum_to_enum_as_string()
        => ExecuteInTransactionAsync(
            context => context.Set<ConvertedValuesEntity>().Where(e => e.Id == 1)
                .ExecuteUpdateAsync(s => s.SetProperty(e => e.UnconvertedEnum, e => e.EnumAsString)));

    [Fact]
    public virtual Task ExecuteUpdate_sets_enum_as_string_to_unconverted_enum()
        => ExecuteInTransactionAsync(
            context => context.Set<ConvertedValuesEntity>().Where(e => e.Id == 1)
                .ExecuteUpdateAsync(s => s.SetProperty(e => e.EnumAsString, e => e.UnconvertedEnum)));

    [Fact]
    public virtual Task ExecuteUpdate_sets_DateTime_as_ticks_to_unconverted_DateTime()
        => ExecuteInTransactionAsync(
            context => context.Set<ConvertedValuesEntity>().Where(e => e.Id == 1)
                .ExecuteUpdateAsync(s => s.SetProperty(e => e.DateTimeAsTicks, e => e.UnconvertedDateTime)));

    [Fact]
    public virtual async Task Where_decimal_as_string_with_more_decimals_than_its_scale_equal_to_parameter()
    {
        var value = 1.000001m;
        using var context = Fixture.CreateContext();

        var ids = await context.Set<ConvertedValuesEdge>().Where(e => e.DecimalAsString == value).OrderBy(e => e.Id)
            .Select(e => e.Id).ToListAsync();

        Assert.Equal(EdgeIdsWithDecimalAsStringEqualToOneAndAMillionth, ids);
    }

    // The text has the decimals that the value had. A database that converts it to a number of the scale of the property
    // rounds them away.
    protected virtual int[] EdgeIdsWithDecimalAsStringEqualToOneAndAMillionth
        => [1];

    [Fact]
    public virtual async Task GroupBy_decimal_as_string_with_more_decimals_than_its_scale()
    {
        using var context = Fixture.CreateContext();

        var counts = await context.Set<ConvertedValuesEdge>().GroupBy(e => e.DecimalAsString).Select(g => g.Count()).ToListAsync();

        Assert.Equal(EdgeCountsByDecimalAsString, counts.OrderBy(c => c));
    }

    protected virtual int[] EdgeCountsByDecimalAsString
        => [1, 1, 1, 1];

    [Fact]
    public virtual Task Where_DateTime_as_ticks_equal_to_unconverted_column_with_few_fraction_digits()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEdge>().Where(e => e.DateTimeAsTicks == e.UnconvertedDateTime).Select(e => e.Id));

    [Fact]
    public virtual Task Where_DateTime_as_ticks_greater_than_or_equal_to_unconverted_column_with_few_fraction_digits()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEdge>().Where(e => e.DateTimeAsTicks >= e.UnconvertedDateTime).Select(e => e.Id));

    [Fact]
    public virtual Task Where_DateTime_as_ticks_equal_to_column_of_whole_milliseconds()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEdge>().Where(e => e.DateTimeAsTicks == e.MillisecondDateTime).Select(e => e.Id));

    [Fact]
    public virtual Task Where_DateTime_as_ticks_equal_to_column_of_whole_minutes()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEdge>().Where(e => e.DateTimeAsTicks == e.MinuteDateTime).Select(e => e.Id));

    [Fact]
    public virtual Task Where_DateTime_as_ticks_equal_to_column_of_coarse_fractions()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEdge>().Where(e => e.DateTimeAsTicks == e.CoarseDateTime).Select(e => e.Id));

    // The transaction is not committed, so the other tests find the rows as they were seeded.
    protected Task ExecuteInTransactionAsync(Func<ConvertedValuesContext, Task> operation)
        => TestHelpers.ExecuteWithStrategyInTransactionAsync(Fixture.CreateContext, UseTransaction, operation);

    protected virtual void UseTransaction(DatabaseFacade facade, IDbContextTransaction transaction)
        => facade.UseTransaction(transaction.GetDbTransaction());

    // The SQL of a query that is translated and not run, which is not in the log of the commands that were.
    protected string TranslatedSql { get; private set; }

    protected void AssertTranslatedSql(string expected)
        => Assert.Equal(expected, TranslatedSql, ignoreLineEndingDifferences: true);

    // What the query logged about provider values: whether one was converted, and whether one was used as it is stored.
    protected void AssertProviderValueEvents(bool converted, bool usedAsStored)
    {
        Assert.Equal(converted, Fixture.ListLoggerFactory.Log.Any(l => l.Id == CoreEventId.ProviderValueConvertedInQuery));
        Assert.Equal(usedAsStored, Fixture.ListLoggerFactory.Log.Any(l => l.Id == CoreEventId.ProviderValueUsedInQueryWarning));
    }

    [Fact]
    public virtual Task Where_decimal_as_string_equal_to_parameter_of_another_scale()
    {
        var value = 10m;

        return AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => e.DecimalAsString == value).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Where_decimal_as_string_not_equal_to_constant()
    {
        return AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => e.DecimalAsString != 10m).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Where_decimal_as_string_Equals_parameter()
    {
        var value = 10m;

        return AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => e.DecimalAsString.Equals(value)).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Where_decimal_as_string_static_Equals_parameter()
    {
        var value = 10m;

        return AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => Equals(e.DecimalAsString, value)).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Where_decimal_as_string_equal_to_decimal_as_string_column()
    {
        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => e.DecimalAsString == e.OtherDecimalAsString).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Contains_decimal_as_string_in_inline_values()
    {
        return AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => new[] { 10m, 2.1250m }.Contains(e.DecimalAsString)).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Contains_decimal_as_string_in_parameter_values()
    {
        var values = new[] { 10m, 2.1250m };

        return AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => values.Contains(e.DecimalAsString)).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Contains_decimal_as_string_in_subquery()
    {
        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>()
                .Where(e => ss.Set<ConvertedValuesEntity>().Where(o => o.Id != e.Id).Select(o => o.DecimalAsString).Contains(e.DecimalAsString))
                .Select(e => e.Id));
    }

    // Inline values that are not constants: the values are columns, so they carry their own type mappings.
    [Fact]
    public virtual Task Contains_enum_as_string_columns_in_inline_values_of_unconverted_enum()
    {
        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>()
                .Where(e => new[] { e.EnumAsString, e.OtherEnumAsString }.Contains(e.UnconvertedEnum))
                .Select(e => e.Id));
    }

    [Fact]
    public virtual Task Contains_enum_as_string_in_inline_values_of_unconverted_enum_columns()
    {
        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>()
                .Where(e => new[] { e.UnconvertedEnum, ConvertedEnum.Alpha }.Contains(e.EnumAsString))
                .Select(e => e.Id));
    }

    [Fact]
    public virtual Task Contains_enum_as_string_in_inline_values_of_enum_as_string_columns()
    {
        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>()
                .Where(e => new[] { e.OtherEnumAsString, e.EnumWithUnnamedValuesAsString }.Contains(e.EnumAsString))
                .Select(e => e.Id));
    }

    [Fact]
    public virtual async Task Contains_decimal_without_format_in_inline_values_with_decimal_as_string_column_compares_provider_values()
    {
        // The item cannot be converted, so the column among the values is not converted either: the strings are compared, and
        // 10.0 is not the string 10.000. Only the row with 2.125 has the text of one of the values.
        await AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>()
                .Where(e => new[] { e.OtherDecimalAsString, 2.125m }.Contains(e.DecimalWithoutFormat))
                .Select(e => e.Id),
            ss => ss.Set<ConvertedValuesEntity>().Where(e => e.Id == 3).Select(e => e.Id));

        Assert.Contains(Fixture.ListLoggerFactory.Log, l => l.Id == CoreEventId.ProviderValueUsedInQueryWarning);
        Assert.DoesNotContain(Fixture.ListLoggerFactory.Log, l => l.Id == CoreEventId.ProviderValueConvertedInQuery);
    }

    [Fact]
    public virtual Task GroupBy_decimal_as_string()
    {
        return AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().GroupBy(e => e.DecimalAsString).Select(g => g.Count()));
    }

    [Fact]
    public virtual Task GroupBy_composite_key_with_decimal_as_string()
    {
        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().GroupBy(e => new { e.BoolAsString, e.DecimalAsString }).Select(g => g.Count()));
    }

    [Fact]
    public virtual Task Distinct_decimal_as_string()
    {
        return AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Select(e => e.DecimalAsString).Distinct());
    }

    [Fact]
    public virtual Task Union_decimal_as_string()
    {
        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => e.Group == 1).Select(e => e.DecimalAsString)
                .Union(ss.Set<ConvertedValuesEntity>().Where(e => e.Group == 2).Select(e => e.DecimalAsString)));
    }

    [Fact]
    public virtual Task Concat_decimal_as_string_keeps_provider_values()
    {
        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => e.Group == 1).Select(e => e.DecimalAsString)
                .Concat(ss.Set<ConvertedValuesEntity>().Where(e => e.Group == 2).Select(e => e.DecimalAsString)));
    }

    [Fact]
    public virtual async Task Union_enum_as_string_keeps_provider_values()
    {
        await AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Select(e => e.EnumAsString)
                .Union(ss.Set<ConvertedValuesEntity>().Select(e => e.OtherEnumAsString)));

        AssertProviderValueEvents(converted: false, usedAsStored: false);
    }

    [Fact]
    public virtual Task Concat_enum_as_string_and_unconverted_enum()
    {
        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Select(e => e.EnumAsString).Concat(ss.Set<ConvertedValuesEntity>().Select(e => e.UnconvertedEnum)));
    }

    [Fact]
    public virtual Task Where_decimal_as_string_key_equal_to_parameter_compares_provider_values()
    {
        var value = 2.5m;

        return AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => e.DecimalKeyAsString == value).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Where_enum_as_string_Equals_parameter_compares_provider_values()
    {
        var value = ConvertedEnum.Alpha;

        return AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => e.EnumAsString.Equals(value)).Select(e => e.Id));
    }

    [Fact]
    public virtual Task GroupBy_enum_as_string_groups_provider_values()
    {
        return AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().GroupBy(e => e.EnumAsString).Select(g => g.Count()));
    }

    [Fact]
    public virtual Task Where_DateTime_as_binary_equal_to_parameter_compares_provider_values()
    {
        var value = new DateTime(2022, 3, 4, 5, 6, 7);

        return AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => e.DateTimeAsBinary == value).Select(e => e.Id));
    }

    [Fact]
    public virtual Task GroupBy_DateTime_as_binary_groups_provider_values()
        => AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().GroupBy(e => e.DateTimeAsBinary).Select(g => g.Count()));

    [Fact]
    public virtual async Task Where_value_without_preserved_equality_or_format_equal_to_parameter_compares_provider_values()
    {
        var value = 10m;

        // The strings are compared, and 10.00 and 10.0 are not the string 10.
        await AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => e.DecimalWithoutFormat == value).Select(e => e.Id),
            ss => ss.Set<ConvertedValuesEntity>().Where(e => false).Select(e => e.Id),
            assertEmpty: true);

        var message = Assert.Single(Fixture.ListLoggerFactory.Log, l => l.Id == CoreEventId.ProviderValueUsedInQueryWarning)
            .Message;

        Assert.Equal(
            CoreResources.LogProviderValueUsedInQuery(new TestLogger<TestRelationalLoggingDefinitions>())
                .GenerateMessage("ConvertedValuesEntity.DecimalWithoutFormat", "ValueConverter<decimal, string>", "decimal"),
            message);
    }

    [Fact]
    public virtual async Task GroupBy_value_without_preserved_equality_or_format_groups_provider_values()
    {
        // The strings are grouped, and 10.00 and 10.0 are two of them.
        await AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().GroupBy(e => e.DecimalWithoutFormat).Select(g => g.Count()),
            ss => ss.Set<ConvertedValuesEntity>().GroupBy(e => e.Id).Select(g => g.Count()));

        AssertProviderValueEvents(converted: false, usedAsStored: true);
    }

    [Fact]
    public virtual Task Where_enum_as_string_less_than_or_equal_constant()
    {
        return AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => e.EnumAsString <= ConvertedEnum.Mike).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Where_enum_as_string_greater_than_greatest_constant()
    {
        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => e.EnumAsString > ConvertedEnum.Bravo).Select(e => e.Id), assertEmpty: true);
    }

    [Fact]
    public virtual Task Where_enum_as_string_between_two_parameters()
    {
        var low = ConvertedEnum.Alpha;
        var high = ConvertedEnum.Bravo;

        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => e.EnumAsString >= low && e.EnumAsString < high).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Where_enum_as_string_greater_than_computed_parameter()
    {
        var value = (ConvertedEnum)1;

        return AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => e.EnumAsString > value - 1).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Where_nullable_enum_as_string_greater_than_parameter()
    {
        ConvertedEnum? value = ConvertedEnum.Zulu;

        return AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => e.NullableEnumAsString > value).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Where_nullable_enum_as_string_greater_than_null_parameter()
    {
        ConvertedEnum? value = null;

        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => e.NullableEnumAsString > value).Select(e => e.Id), assertEmpty: true);
    }

    [Fact]
    public virtual Task Where_enum_as_string_greater_than_parameter_executed_twice()
    {
        var value = ConvertedEnum.Alpha;
        Expression<Func<ConvertedValuesEntity, bool>> predicate = e => e.EnumAsString > value;

        using var context = Fixture.CreateContext();
        Assert.Equal([3, 4, 6], context.Set<ConvertedValuesEntity>().Where(predicate).Select(e => e.Id).OrderBy(e => e).ToList());

        value = ConvertedEnum.Mike;
        Assert.Equal([4], context.Set<ConvertedValuesEntity>().Where(predicate).Select(e => e.Id).OrderBy(e => e).ToList());

        return Task.CompletedTask;
    }

    [Fact]
    public virtual Task Where_DateTime_as_ticks_less_than_UtcNow()
    {
        return AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => e.DateTimeAsTicks < DateTime.UtcNow).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Where_DateTime_as_ticks_less_than_UtcNow_with_offset()
    {
        return AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => e.DateTimeAsTicks < DateTime.UtcNow.AddDays(-30)).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Where_DateTime_as_ticks_less_than_unconverted_column()
    {
        return AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => e.DateTimeAsTicks < e.UnconvertedDateTime).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Where_unconverted_column_equal_to_DateTime_as_ticks()
    {
        return AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => e.UnconvertedDateTime == e.DateTimeAsTicks).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Contains_DateTime_as_ticks_in_unconverted_subquery()
    {
        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => ss.Set<ConvertedValuesEntity>().Select(o => o.UnconvertedDateTime).Contains(e.DateTimeAsTicks)).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Where_DateTime_as_ticks_less_than_parameter_compares_provider_values()
    {
        var value = new DateTime(2022, 1, 1);

        return AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => e.DateTimeAsTicks < value).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Where_int_as_string_equal_to_computed_value()
    {
        return AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => e.IntAsString == e.Id + 8).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Where_enum_as_string_equal_to_computed_value()
    {
        return AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => e.EnumAsString == (ConvertedEnum)(e.Id - 1)).Select(e => e.Id));
    }

    [Fact]
    public virtual void Where_DateTime_as_binary_equal_to_unconverted_column_logs_a_warning()
    {
        using var context = Fixture.CreateContext();

        // Neither side can be converted to the form of the other, so they are compared as they are. Whether the database can
        // do that depends on the database, so the query is only translated here.
        TranslatedSql = context.Set<ConvertedValuesEntity>().Where(e => e.DateTimeAsBinary == e.UnconvertedDateTime).Select(e => e.Id).ToQueryString();

        var message = Assert.Single(Fixture.ListLoggerFactory.Log, l => l.Id == CoreEventId.ProviderValueUsedInQueryWarning)
            .Message;

        Assert.Equal(
            CoreResources.LogProviderValueUsedInQuery(new TestLogger<TestRelationalLoggingDefinitions>())
                .GenerateMessage("ConvertedValuesEntity.DateTimeAsBinary", nameof(DateTimeToBinaryConverter), nameof(DateTime)),
            message);
    }

    [Fact]
    public virtual Task Where_enum_as_string_compared_with_one_parameter_in_query_and_subquery()
    {
        var value = ConvertedEnum.Alpha;

        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>()
                .Where(
                    e => e.EnumAsString > value
                        && ss.Set<ConvertedValuesEntity>().Any(o => o.Group == e.Group && o.EnumAsString < value))
                .Select(e => e.Id));
    }

    [Fact]
    public virtual Task Where_enum_as_string_compared_with_one_parameter_twice()
    {
        var value = ConvertedEnum.Alpha;

        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => e.EnumAsString > value && e.OtherEnumAsString <= value).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Where_constant_less_than_enum_as_string()
        => AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => ConvertedEnum.Alpha < e.EnumAsString).Select(e => e.Id));

    [Fact]
    public virtual Task Where_parameter_greater_than_enum_as_string()
    {
        var value = ConvertedEnum.Mike;

        return AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => value > e.EnumAsString).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Where_parameter_greater_than_or_equal_enum_as_string()
    {
        var value = ConvertedEnum.Mike;

        return AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => value >= e.EnumAsString).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Where_not_nullable_enum_as_string_greater_than_parameter()
    {
        ConvertedEnum? value = ConvertedEnum.Zulu;

        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => !(e.NullableEnumAsString > value)).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Where_not_decimal_as_string_Equals_parameter()
    {
        var value = 10m;

        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => !e.DecimalAsString.Equals(value)).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Where_int_as_string_CompareTo_constant()
        => AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => e.IntAsString.CompareTo(9) > 0).Select(e => e.Id));

    [Fact]
    public virtual Task Where_decimal_as_string_CompareTo_parameter()
    {
        var value = 10.000m;

        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => e.DecimalAsString.CompareTo(value) == 0).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Where_enum_as_string_CompareTo_parameter()
    {
        var value = ConvertedEnum.Alpha;

        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => e.EnumAsString.CompareTo(value) > 0).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Where_flags_enum_as_string_CompareTo_parameter_is_not_translated()
    {
        var value = FlagsEnum.Read;

        // Enum.CompareTo takes an object, which was never translated. The names of a combination of flags cannot be converted,
        // so nothing is changed for it, where an enum with a map is compared by its values.
        return AssertTranslationFailed(
            () => AssertQueryScalar(
                ss => ss.Set<ConvertedValuesEntity>().Where(e => e.FlagsEnumAsString.CompareTo(value) > 0).Select(e => e.Id)));
    }

    [Fact]
    public virtual Task Where_decimal_as_string_static_Compare_parameter()
    {
        var value = 9.5m;

        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => decimal.Compare(e.DecimalAsString, value) > 0).Select(e => e.Id));
    }

    [Fact]
    public virtual void MaxBy_and_MinBy_enum_as_string()
    {
        using var context = Fixture.CreateContext();

        Assert.Equal(4, context.Set<ConvertedValuesEntity>().Select(e => new { e.Id, e.EnumAsString }).MaxBy(e => e.EnumAsString)!.Id);
        Assert.Equal(1, context.Set<ConvertedValuesEntity>().Select(e => new { e.Id, e.EnumAsString }).MinBy(e => e.EnumAsString)!.Id);
    }

    [Fact]
    public virtual async Task Where_nullable_bool_as_int_equal_to_bool_as_string_converts_both()
    {
        // Two maps, one of numbers and one of text: each side becomes the bool that it stands for.
        await AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => e.NullableBoolAsInt == e.BoolAsString).Select(e => e.Id));

        AssertProviderValueEvents(converted: true, usedAsStored: false);
    }

    [Fact]
    public virtual async Task Where_int_as_string_equal_to_int_as_string_that_declares_nothing_compares_provider_values()
    {
        // The converter that says nothing cannot be converted, so neither side is.
        await AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => e.IntAsString == e.UndeclaredIntAsString).Select(e => e.Id));

        AssertProviderValueEvents(converted: false, usedAsStored: true);
    }

    [Fact]
    public virtual void Where_DateTime_as_ticks_equal_to_DateTime_as_binary_logs_a_warning()
    {
        using var context = Fixture.CreateContext();

        // Two numbers that are different forms of a date and time, of which the binary one cannot be converted.
        TranslatedSql = context.Set<ConvertedValuesEntity>().Where(e => e.DateTimeAsTicks == e.DateTimeAsBinary).Select(e => e.Id).ToQueryString();

        AssertProviderValueEvents(converted: false, usedAsStored: true);
    }

    [Fact]
    public virtual async Task Where_enum_as_string_of_navigation_greater_than_parameter_joins_on_provider_values()
    {
        var value = ConvertedEnum.Zulu;

        // The foreign key and the key that it references are joined as they are stored. The enum is compared by its values.
        await AssertQueryScalar(
            ss => ss.Set<ConvertedValuesChild>().Where(c => c.Parent.EnumAsString > value).Select(c => c.Id));

        AssertProviderValueEvents(converted: false, usedAsStored: false);
    }

    [Fact]
    public virtual async Task Include_collection_through_decimal_as_string_key()
    {
        using var context = Fixture.CreateContext();

        var parents = await context.Set<ConvertedValuesEntity>().Include(e => e.Children).OrderBy(e => e.Id).ToListAsync();

        Assert.Equal([2, 1, 0, 0, 3, 0], parents.Select(e => e.Children.Count));
        AssertProviderValueEvents(converted: false, usedAsStored: false);
    }

    [Fact]
    public virtual async Task Join_on_decimal_as_string_key_and_unconverted_column_compares_provider_values()
    {
        // A key is compared as it is stored, also with a value that is stored differently.
        await AssertQueryScalar(
            ss => from e in ss.Set<ConvertedValuesEntity>()
                  join c in ss.Set<ConvertedValuesChild>() on e.DecimalKeyAsString equals c.UnconvertedParentKey
                  select c.Id);

        AssertProviderValueEvents(converted: false, usedAsStored: false);
    }

    [Fact]
    public virtual Task OrderBy_enum_as_string_with_collection_projection()
        => OrderBy_enum_as_string_with_collection_projection(split: false);

    [Fact]
    public virtual Task OrderBy_enum_as_string_with_collection_projection_split()
        => OrderBy_enum_as_string_with_collection_projection(split: true);

    private async Task OrderBy_enum_as_string_with_collection_projection(bool split)
    {
        using var context = Fixture.CreateContext();

        var query = context.Set<ConvertedValuesEntity>().OrderBy(e => e.EnumAsString).ThenBy(e => e.Id)
            .Select(e => new { e.Id, Children = e.Children.OrderBy(c => c.Id).Select(c => c.Id).ToList() });

        var results = await (split ? query.AsSplitQuery() : query.AsSingleQuery()).ToListAsync();

        Assert.Equal([1, 2, 5, 3, 6, 4], results.Select(e => e.Id));
        Assert.Equal([2, 1, 3, 0, 0, 0], results.Select(e => e.Children.Count));
    }

    [Fact]
    public virtual async Task OrderBy_ulong_enum_as_string()
    {
        using var context = Fixture.CreateContext();

        var ids = await context.Set<ConvertedValuesEntity>().OrderBy(e => e.UlongEnumAsString).ThenBy(e => e.Id).Select(e => e.Id)
            .ToListAsync();

        Assert.Equal(IdsOrderedByUlongEnumAsString, ids);
    }

    protected virtual int[] IdsOrderedByUlongEnumAsString
        => [3, 6, 1, 4, 2, 5];

    [Fact]
    public virtual async Task Where_ulong_enum_as_string_greater_than_parameter()
    {
        var value = UlongEnum.Zebra;

        // The names of the greater values are compared, which needs no number to be read out of the text.
        await AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => e.UlongEnumAsString > value).Select(e => e.Id));

        AssertProviderValueEvents(converted: false, usedAsStored: false);
    }

    [Fact]
    public virtual Task OrderBy_enum_with_no_names_as_string()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.EnumWithNoNamesAsString).ThenBy(e => e.Id).Select(e => e.Id),
            assertOrder: true);

    [Fact]
    public virtual Task Where_enum_as_string_greater_than_parameter_that_has_no_name()
    {
        var value = (ConvertedEnum)5;

        return AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => e.EnumAsString > value).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Where_enum_as_string_greater_than_constant_that_has_no_name()
        => AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => e.EnumAsString > (ConvertedEnum)5).Select(e => e.Id));

    [Fact]
    public virtual Task Where_aliased_enum_as_string_less_than_constant()
        // Both names of the least value are looked for.
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => e.AliasedEnumAsString < AliasedEnum.Beta).Select(e => e.Id));

    [Fact]
    public virtual Task Where_enum_as_string_and_another_greater_than_one_parameter()
    {
        var value = ConvertedEnum.Alpha;

        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => e.EnumAsString > value && e.OtherEnumAsString > value).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Contains_nullable_decimal_as_string_in_parameter_values_with_null()
    {
        var values = new decimal?[] { 10m, null };

        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => values.Contains(e.NullableDecimalAsString)).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Where_nullable_decimal_as_string_equal_to_decimal_as_string()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => e.NullableDecimalAsString == e.DecimalAsString).Select(e => e.Id));

    [Fact]
    public virtual Task Where_nullable_decimal_as_string_not_equal_to_decimal_as_string()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => e.NullableDecimalAsString != e.DecimalAsString).Select(e => e.Id));

    [Fact]
    public virtual Task Where_nullable_enum_as_string_less_than_or_equal_enum_as_string()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => e.NullableEnumAsString <= e.EnumAsString).Select(e => e.Id));

    [Fact]
    public virtual Task Select_nullable_enum_as_string_greater_than_parameter()
    {
        ConvertedEnum? value = ConvertedEnum.Zulu;

        // A null is not greater than anything.
        return AssertQuery(
            ss => ss.Set<ConvertedValuesEntity>().Select(e => new { e.Id, Greater = e.NullableEnumAsString > value }),
            elementSorter: e => e.Id);
    }

    [Fact]
    public virtual Task Select_decimal_as_string_equal_to_constant()
        => AssertQuery(
            ss => ss.Set<ConvertedValuesEntity>().Select(e => new { e.Id, Ten = e.DecimalAsString == 10m }),
            elementSorter: e => e.Id);

    [Fact]
    public virtual Task GroupBy_enum_as_string_ordered_by_key()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().GroupBy(e => e.EnumAsString).OrderBy(g => g.Key).Select(g => g.Key),
            assertOrder: true);

    [Fact]
    public virtual Task Concat_decimal_as_string_then_OrderBy()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Select(e => e.DecimalAsString)
                .Concat(ss.Set<ConvertedValuesEntity>().Select(e => e.OtherDecimalAsString)).OrderBy(v => v),
            assertOrder: true);

    [Fact]
    public virtual Task Union_decimal_as_string_then_Where()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Select(e => e.DecimalAsString)
                .Union(ss.Set<ConvertedValuesEntity>().Select(e => e.OtherDecimalAsString)).Where(v => v > 9m));

    [Fact]
    public virtual async Task OrderBy_enum_as_string_ToString_orders_the_names()
    {
        // The way to keep the order of the names, which is that of the column.
        await AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.EnumAsString.ToString()).ThenBy(e => e.Id).Select(e => e.Id),
            assertOrder: true);

        AssertProviderValueEvents(converted: false, usedAsStored: false);
    }

    [Fact]
    public virtual async Task OrderBy_address_as_bytes_orders_provider_values()
    {
        using var context = Fixture.CreateContext();

        await context.Set<ConvertedValuesEntity>().OrderBy(e => e.AddressAsBytes).Select(e => e.Id).ToListAsync();

        AssertProviderValueEvents(converted: false, usedAsStored: true);
    }

    [Fact]
    public virtual async Task OrderBy_Guid_as_bytes_orders_provider_values()
    {
        using var context = Fixture.CreateContext();

        // The bytes of a Guid do not sort as the Guid does, and no provider converts them.
        var ids = await context.Set<ConvertedValuesEntity>().OrderBy(e => e.GuidAsBytes).Select(e => e.Id).ToListAsync();

        Assert.Equal([6, 1, 2, 3, 4, 5], ids);
        AssertProviderValueEvents(converted: false, usedAsStored: true);
    }

    [Fact]
    public virtual async Task Where_Guid_as_bytes_equal_to_parameter()
    {
        var value = new Guid(256, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

        await AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => e.GuidAsBytes == value).Select(e => e.Id));

        AssertProviderValueEvents(converted: false, usedAsStored: false);
    }

    [Fact]
    public virtual async Task OrderBy_Guid_as_string_orders_provider_values()
    {
        await AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.GuidAsString).Select(e => e.Id), assertOrder: true);

        AssertProviderValueEvents(converted: false, usedAsStored: false);
    }

    [Fact]
    public virtual async Task OrderBy_DateOnly_as_string_orders_provider_values()
    {
        await AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.DateOnlyAsString).Select(e => e.Id), assertOrder: true);

        AssertProviderValueEvents(converted: false, usedAsStored: false);
    }

    [Fact]
    public virtual async Task OrderBy_DateTimeOffset_as_binary_orders_provider_values()
    {
        using var context = Fixture.CreateContext();

        // The binary form has the offset in its low bits and the local time above them, so it does not sort as the instant.
        await context.Set<ConvertedValuesEntity>().OrderBy(e => e.DateTimeOffsetAsBinary).Select(e => e.Id).ToListAsync();

        AssertProviderValueEvents(converted: false, usedAsStored: true);
    }

    [Fact]
    public virtual async Task OrderBy_bool_as_two_numbers_that_are_not_in_its_order()
    {
        await AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.BoolAsSevenAndThree).ThenBy(e => e.Id).Select(e => e.Id),
            assertOrder: true);

        AssertProviderValueEvents(converted: true, usedAsStored: false);
    }

    [Fact]
    public virtual async Task OrderBy_long_as_string()
    {
        await AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.LongAsString).Select(e => e.Id), assertOrder: true);

        AssertProviderValueEvents(converted: true, usedAsStored: false);
    }

    [Fact]
    public virtual async Task OrderBy_enum_as_long_orders_provider_values()
    {
        await AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.EnumAsLong).ThenBy(e => e.Id).Select(e => e.Id), assertOrder: true);

        AssertProviderValueEvents(converted: false, usedAsStored: false);
    }

    [Fact]
    public virtual async Task OrderBy_TimeOnly_as_ticks_orders_provider_values()
    {
        await AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.TimeOnlyAsTicks).Select(e => e.Id), assertOrder: true);

        AssertProviderValueEvents(converted: false, usedAsStored: false);
    }

    [Fact]
    public virtual Task Where_byte_enum_as_string_less_than_number_out_of_its_range()
        // 256 is not a value of the enum, and every value of it is less.
        => AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => (int)e.ByteEnumAsString < 256).Select(e => e.Id));

    [Fact]
    public virtual Task Where_byte_enum_as_string_greater_than_parameter_as_number()
    {
        var value = 100;

        return AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => (int)e.ByteEnumAsString > value).Select(e => e.Id));
    }

    [Fact]
    public virtual void Distinct_decimal_as_string_then_collection()
    {
        using var context = Fixture.CreateContext();

        var results = context.Set<ConvertedValuesEntity>().Select(e => new { e.DecimalAsString, e.Group }).Distinct()
            .Select(
                x => new
                {
                    x.DecimalAsString,
                    Ids = context.Set<ConvertedValuesEntity>().Where(l => l.Group == x.Group).Select(l => l.Id).ToList()
                })
            .ToList();

        Assert.Equal(6, results.Count);
        Assert.All(results, r => Assert.Equal(3, r.Ids.Count));
    }

    [Fact]
    public virtual void GroupBy_decimal_as_string_then_collection()
    {
        using var context = Fixture.CreateContext();

        var results = context.Set<ConvertedValuesEntity>().GroupBy(e => e.DecimalAsString)
            .Select(
                g => new
                {
                    g.Key,
                    Ids = context.Set<ConvertedValuesEntity>().Where(l => l.DecimalAsString == g.Key).Select(l => l.Id).ToList()
                })
            .ToList();

        // 10.00 and 10.0 are one group.
        Assert.Equal(5, results.Count);
        Assert.Equal([1, 6], results.Single(r => r.Key == 10m).Ids.Order());
    }

    [Fact]
    public virtual void GroupBy_First_ordered_by_enum_as_string()
    {
        using var context = Fixture.CreateContext();

        // By their text the first of the first group would be Alpha, in row 2.
        Assert.Equal(
            [1, 5],
            context.Set<ConvertedValuesEntity>().GroupBy(e => e.Group).Select(g => g.OrderBy(e => e.EnumAsString).First()).ToList()
                .Select(e => e.Id).Order());
    }

    [Fact]
    public virtual void GroupBy_MaxBy_enum_as_string()
    {
        using var context = Fixture.CreateContext();

        // By their text the greatest would be Zulu in row 1 and Mike in row 6.
        Assert.Equal(
            [3, 4],
            context.Set<ConvertedValuesEntity>().GroupBy(e => e.Group).Select(g => g.MaxBy(e => e.EnumAsString)).ToList()
                .Select(e => e!.Id).Order());
    }

    [Fact]
    public virtual Task GroupBy_Join_ordered_by_enum_as_string()
        => AssertQuery(
            ss => ss.Set<ConvertedValuesEntity>().GroupBy(e => e.Group)
                .Select(g => string.Join(",", g.OrderBy(e => e.EnumAsString).Select(e => e.PlainText))));

    [Fact]
    public virtual void Where_unconverted_column_equal_to_DateTime_as_binary_logs_a_warning()
    {
        using var context = Fixture.CreateContext();

        TranslatedSql = context.Set<ConvertedValuesEntity>().Where(e => e.UnconvertedDateTime == e.DateTimeAsBinary).Select(e => e.Id).ToQueryString();

        var message = Assert.Single(Fixture.ListLoggerFactory.Log, l => l.Id == CoreEventId.ProviderValueUsedInQueryWarning)
            .Message;

        Assert.Equal(
            CoreResources.LogProviderValueUsedInQuery(new TestLogger<TestRelationalLoggingDefinitions>())
                .GenerateMessage("ConvertedValuesEntity.DateTimeAsBinary", nameof(DateTimeToBinaryConverter), nameof(DateTime)),
            message);
    }

    [Fact]
    public virtual void Concat_DateTime_as_binary_and_unconverted_DateTime_logs_a_warning()
    {
        using var context = Fixture.CreateContext();

        // The rows of the two sides would be in two forms. Whether the database accepts that depends on the database, so the
        // query is only translated here.
        TranslatedSql = context.Set<ConvertedValuesEntity>().Select(e => e.DateTimeAsBinary)
            .Concat(context.Set<ConvertedValuesEntity>().Select(e => e.UnconvertedDateTime)).ToQueryString();

        Assert.Contains(Fixture.ListLoggerFactory.Log, l => l.Id == CoreEventId.ProviderValueUsedInQueryWarning);
    }

    [Fact]
    public virtual async Task ExecuteUpdate_sets_enum_as_string_to_provider_values()
    {
        await ExecuteInTransactionAsync(
            async context =>
            {
                // A value that is set is stored, not compared: it stays the provider value.
                await context.Set<ConvertedValuesEntity>().Where(e => e.Id == 1)
                    .ExecuteUpdateAsync(s => s.SetProperty(e => e.EnumAsString, e => e.OtherEnumAsString));
                await context.Set<ConvertedValuesEntity>().Where(e => e.Id == 2)
                    .ExecuteUpdateAsync(s => s.SetProperty(e => e.EnumAsString, ConvertedEnum.Bravo));

                Assert.Equal(
                    [ConvertedEnum.Alpha, ConvertedEnum.Bravo],
                    await context.Set<ConvertedValuesEntity>().Where(e => e.Id <= 2).OrderBy(e => e.Id).Select(e => e.EnumAsString)
                        .ToListAsync());
            });
    }

    [Fact]
    public virtual Task Where_nullable_decimal_as_string_is_null()
        => AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => e.NullableDecimalAsString == null).Select(e => e.Id));

    [Fact]
    public virtual Task Where_nullable_decimal_as_string_is_not_null()
        => AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => e.NullableDecimalAsString != null).Select(e => e.Id));

    [Fact]
    public virtual Task Where_nullable_decimal_as_string_not_equal_to_parameter()
    {
        decimal? value = 10.000m;

        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => e.NullableDecimalAsString != value).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Where_nullable_decimal_as_string_equal_to_null_parameter()
    {
        decimal? value = null;

        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => e.NullableDecimalAsString == value).Select(e => e.Id));
    }

    [Fact]
    public virtual Task OrderBy_nullable_decimal_as_string()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.NullableDecimalAsString).ThenBy(e => e.Id).Select(e => e.Id),
            assertOrder: true);

    [Fact]
    public virtual Task GroupBy_nullable_decimal_as_string_with_key()
        => AssertQuery(
            ss => ss.Set<ConvertedValuesEntity>().GroupBy(e => e.NullableDecimalAsString).Select(g => new { g.Key, Count = g.Count() }),
            elementSorter: e => e.Key);

    [Fact]
    public virtual Task GroupBy_decimal_as_string_with_key()
        => AssertQuery(
            ss => ss.Set<ConvertedValuesEntity>().GroupBy(e => e.DecimalAsString).Select(g => new { g.Key, Count = g.Count() }),
            elementSorter: e => e.Key);

    [Fact]
    public virtual Task GroupBy_Distinct_Count_of_decimal_as_string()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().GroupBy(e => e.BoolAsString)
                .Select(g => g.Select(e => e.DecimalAsString).Distinct().Count()));

    [Fact]
    public virtual Task Intersect_decimal_as_string()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => e.Group == 1).Select(e => e.DecimalAsString)
                .Intersect(ss.Set<ConvertedValuesEntity>().Where(e => e.Group == 2).Select(e => e.DecimalAsString)));

    [Fact]
    public virtual Task Except_decimal_as_string()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => e.Group == 1).Select(e => e.DecimalAsString)
                .Except(ss.Set<ConvertedValuesEntity>().Where(e => e.Group == 2).Select(e => e.DecimalAsString)));

    [Fact]
    public virtual Task OrderBy_enum_as_string_with_values_that_have_no_name()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.EnumWithUnnamedValuesAsString).ThenBy(e => e.Id).Select(e => e.Id),
            assertOrder: true);

    [Fact]
    public virtual Task Where_enum_as_string_greater_than_parameter_leaves_out_values_that_have_no_name()
    {
        var value = ConvertedEnum.Alpha;

        // The comparison is a test for the names of the values that satisfy it, so that it can use an index. 5 and 30 are
        // greater than Alpha and are stored as the text of the number, which is not one of those names.
        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => e.EnumWithUnnamedValuesAsString > value).Select(e => e.Id),
            ss => ss.Set<ConvertedValuesEntity>()
                .Where(e => e.EnumWithUnnamedValuesAsString > value && Enum.IsDefined(e.EnumWithUnnamedValuesAsString))
                .Select(e => e.Id));
    }

    [Fact]
    public virtual Task Max_enum_as_string_with_values_that_have_no_name()
        => AssertQueryScalar<ConvertedEnum>(
            ss => ss.Set<ConvertedValuesEntity>().GroupBy(e => e.Group).Select(g => g.Max(e => e.EnumWithUnnamedValuesAsString)));

    [Fact]
    public virtual async Task ExecuteUpdate_where_enum_as_string_greater_than_parameter()
    {
        var value = ConvertedEnum.Alpha;
        using var context = Fixture.CreateContext();

        // Sets a column to itself, so that the rows the predicate selects are counted and nothing changes.
        var updated = await context.Set<ConvertedValuesEntity>().Where(e => e.EnumAsString > value)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.Group, e => e.Group));

        Assert.Equal(3, updated);
    }

    [Fact]
    public virtual async Task ExecuteUpdate_where_decimal_as_string_equal_to_parameter()
    {
        var value = 10.000m;
        using var context = Fixture.CreateContext();

        var updated = await context.Set<ConvertedValuesEntity>().Where(e => e.DecimalAsString == value)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.Group, e => e.Group));

        Assert.Equal(2, updated);
    }

    [Fact]
    public virtual async Task ExecuteDelete_where_enum_as_string_greater_than_greatest_parameter()
    {
        var value = ConvertedEnum.Bravo;
        using var context = Fixture.CreateContext();

        var deleted = await context.Set<ConvertedValuesEntity>().Where(e => e.EnumAsString > value).ExecuteDeleteAsync();

        Assert.Equal(0, deleted);
    }

    [Fact]
    public virtual async Task ExecuteDelete_where_enum_as_string_greater_than_parameter()
    {
        var value = ConvertedEnum.Alpha;
        await ExecuteInTransactionAsync(
            async context =>
            {
                // Mike and Bravo, which as text are not both after Alpha.
                Assert.Equal(3, await context.Set<ConvertedValuesEntity>().Where(e => e.EnumAsString > value).ExecuteDeleteAsync());
                Assert.Equal([1, 2, 5], await context.Set<ConvertedValuesEntity>().OrderBy(e => e.Id).Select(e => e.Id).ToListAsync());
            });
    }

    private static readonly Func<ConvertedValuesContext, ConvertedEnum, IAsyncEnumerable<int>> CompiledEnumComparison
        = EF.CompileAsyncQuery(
            (ConvertedValuesContext context, ConvertedEnum value)
                => context.Set<ConvertedValuesEntity>().Where(e => e.EnumAsString > value).Select(e => e.Id));

    [Fact]
    public virtual async Task Compiled_query_where_enum_as_string_greater_than_parameter()
    {
        using var context = Fixture.CreateContext();

        Assert.Equal([3, 4, 6], (await CompiledEnumComparison(context, ConvertedEnum.Alpha).ToListAsync()).Order());
        Assert.Equal([4], await CompiledEnumComparison(context, ConvertedEnum.Mike).ToListAsync());
    }

    [Fact]
    public virtual async Task Join_on_decimal_as_string_key_compares_provider_values()
    {
        await AssertQueryScalar(
            ss => from e in ss.Set<ConvertedValuesEntity>()
                  join o in ss.Set<ConvertedValuesEntity>() on e.DecimalKeyAsString equals o.DecimalKeyAsString
                  select e.Id);

        AssertProviderValueEvents(converted: false, usedAsStored: false);
    }

    [Fact]
    public virtual Task Join_on_decimal_as_string()
        => AssertQueryScalar(
            ss => from e in ss.Set<ConvertedValuesEntity>()
                  join o in ss.Set<ConvertedValuesEntity>() on e.DecimalAsString equals o.OtherDecimalAsString
                  select e.Id * 10 + o.Id);

    [Fact]
    public virtual async Task Join_on_enum_as_string_compares_provider_values()
    {
        await AssertQueryScalar(
            ss => from e in ss.Set<ConvertedValuesEntity>()
                  join o in ss.Set<ConvertedValuesEntity>() on e.EnumAsString equals o.OtherEnumAsString
                  select e.Id * 10 + o.Id);

        AssertProviderValueEvents(converted: false, usedAsStored: false);
    }

    [Fact]
    public virtual Task OrderBy_enum_as_non_unicode_string_with_length()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.EnumAsNonUnicodeString).ThenBy(e => e.Id).Select(e => e.Id),
            assertOrder: true);

    [Fact]
    public virtual Task Where_enum_as_non_unicode_string_with_length_greater_than_parameter()
    {
        var value = ConvertedEnum.Alpha;

        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => e.EnumAsNonUnicodeString > value).Select(e => e.Id));
    }

    [Fact]
    public virtual Task OrderBy_enum_as_string_in_complex_type()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.Details.Status).ThenBy(e => e.Id).Select(e => e.Id),
            assertOrder: true);

    [Fact]
    public virtual Task Where_decimal_as_string_in_complex_type_equal_to_parameter()
    {
        var value = 10.000m;

        return AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => e.Details.Amount == value).Select(e => e.Id));
    }

    [Fact]
    public virtual Task OrderBy_enum_as_string_in_json()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.JsonDetails.Status).ThenBy(e => e.Id).Select(e => e.Id),
            assertOrder: true);

    [Fact]
    public virtual Task Where_enum_as_string_in_json_greater_than_parameter()
    {
        var value = ConvertedEnum.Alpha;

        return AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => e.JsonDetails.Status > value).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Where_decimal_as_string_in_json_equal_to_parameter()
    {
        var value = 10.000m;

        return AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => e.JsonDetails.Amount == value).Select(e => e.Id));
    }

    [Fact]
    public virtual async Task Converting_a_provider_value_is_logged_as_information()
    {
        await AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.EnumAsString).ThenBy(e => e.Id).Skip(2).Select(e => e.Id), assertOrder: true);

        // The result is right and only an index is lost, so this does not throw where warnings are errors.
        var (level, _, message, _, _) = Assert.Single(
            Fixture.ListLoggerFactory.Log, l => l.Id == CoreEventId.ProviderValueConvertedInQuery);

        Assert.Equal(LogLevel.Information, level);
        Assert.Equal(
            CoreResources.LogProviderValueConvertedInQuery(new TestLogger<TestRelationalLoggingDefinitions>())
                .GenerateMessage("ConvertedValuesEntity.EnumAsString", "EnumToStringConverter<ConvertedEnum>"),
            message);
    }

    [Fact]
    public virtual async Task Comparing_a_provider_value_through_a_value_list_logs_no_warning()
    {
        var value = ConvertedEnum.Zulu;

        await AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => e.EnumAsString > value && e.Id > 1).Select(e => e.Id));

        AssertProviderValueEvents(converted: false, usedAsStored: false);
    }

    [Fact]
    public virtual Task Where_not_enum_as_string_greater_than_parameter_includes_values_that_have_no_name()
    {
        var value = ConvertedEnum.Alpha;

        // The negation of a test for the names of the values that satisfy the comparison holds for every value that has no name.
        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => !(e.EnumWithUnnamedValuesAsString > value)).Select(e => e.Id),
            ss => ss.Set<ConvertedValuesEntity>()
                .Where(e => !(e.EnumWithUnnamedValuesAsString > value && Enum.IsDefined(e.EnumWithUnnamedValuesAsString)))
                .Select(e => e.Id));
    }

    [Fact]
    public virtual Task Distinct_anonymous_type_with_decimal_as_string()
        => AssertQuery(
            ss => ss.Set<ConvertedValuesEntity>().Select(e => new { e.BoolAsString, e.DecimalAsString }).Distinct(),
            elementSorter: e => (e.BoolAsString, e.DecimalAsString));

    [Fact]
    public virtual Task Union_anonymous_type_with_decimal_as_string()
        => AssertQuery(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => e.Group == 1).Select(e => new { e.BoolAsString, e.DecimalAsString })
                .Union(ss.Set<ConvertedValuesEntity>().Where(e => e.Group == 2).Select(e => new { e.BoolAsString, e.DecimalAsString })),
            elementSorter: e => (e.BoolAsString, e.DecimalAsString));

    [Fact]
    public virtual Task Where_two_enums_as_string_greater_than_one_parameter()
    {
        var value = 1;

        // One parameter compared with two enums has a list of names for each.
        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>()
                .Where(e => (int)e.EnumAsString > value || (int)e.SecondEnumAsString > value).Select(e => e.Id));
    }

    [Fact]
    public virtual async Task Where_and_OrderBy_value_with_converter_that_declares_nothing_compares_provider_values()
    {
        var value = 10;
        using var context = Fixture.CreateContext();

        // The text is compared and ordered as text, as it always was, and nothing is logged.
        await context.Set<ConvertedValuesEntity>().Where(e => e.UndeclaredIntAsString > value).OrderBy(e => e.UndeclaredIntAsString)
            .Select(e => e.Id).ToListAsync();

        Assert.DoesNotContain(
            Fixture.ListLoggerFactory.Log,
            l => l.Id == CoreEventId.ProviderValueConvertedInQuery
                || l.Id == CoreEventId.ProviderValueUsedInQueryWarning);
    }

    [Fact]
    public virtual Task OrderBy_decimal_as_string_key_orders_model_values()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.DecimalKeyAsString).Select(e => e.Id), assertOrder: true);

    [Fact]
    public virtual async Task GroupBy_decimal_as_string_key_groups_provider_values()
    {
        await AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().GroupBy(e => e.DecimalKeyAsString).Select(g => g.Count()));

        AssertProviderValueEvents(converted: false, usedAsStored: false);
    }

    [Fact]
    public virtual async Task Contains_decimal_as_string_key_in_parameter_values_compares_provider_values()
    {
        var values = new[] { 1.5m, 4.5m };

        await AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => values.Contains(e.DecimalKeyAsString)).Select(e => e.Id));

        AssertProviderValueEvents(converted: false, usedAsStored: false);
    }

    [Fact]
    public virtual async Task OrderBy_value_converted_by_default_logs_no_warning()
    {
        using var context = Fixture.CreateContext();

        await context.Set<ConvertedValuesEntity>().OrderBy(e => e.Address).Skip(1).Select(e => e.Id).ToListAsync();

        Assert.DoesNotContain(
            Fixture.ListLoggerFactory.Log,
            l => l.Id == CoreEventId.ProviderValueConvertedInQuery
                || l.Id == CoreEventId.ProviderValueUsedInQueryWarning);
    }

    [Fact]
    public virtual async Task OrderBy_value_converted_like_the_default_by_a_plain_converter_logs_no_warning()
    {
        using var context = Fixture.CreateContext();

        // A compiled model has every converter as a plain ValueConverter<,>, also the one that the provider uses by default.
        await context.Set<ConvertedValuesEntity>().OrderBy(e => e.AddressWithPlainConverter).Skip(1).Select(e => e.Id).ToListAsync();

        Assert.DoesNotContain(
            Fixture.ListLoggerFactory.Log,
            l => l.Id == CoreEventId.ProviderValueConvertedInQuery
                || l.Id == CoreEventId.ProviderValueUsedInQueryWarning);
    }

    [Fact]
    public virtual Task Where_decimal_as_string_with_precision_only_equal_to_parameter()
    {
        var value = 2.125m;

        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => e.DecimalAsStringPrecisionOnly == value).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Where_int_as_long_compared_to_int_column_compares_provider_values()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => e.IntAsLong == e.Id + 8 || e.IntAsLong < e.Id).Select(e => e.Id));

    [Fact]
    public virtual Task OrderBy_value_with_declared_value_map()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.Level).ThenBy(e => e.Id).Select(e => e.Id), assertOrder: true);

    [Fact]
    public virtual Task Where_value_with_declared_value_map_greater_than_parameter()
    {
        var value = 1;

        return AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => e.Level > value).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Where_value_with_declared_value_map_and_enum_as_string_greater_than_one_parameter()
    {
        var value = 1;

        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => e.Level > value && (int)e.EnumAsString > value).Select(e => e.Id));
    }

    [Fact]
    public virtual async Task OrderBy_bool_as_string_that_sorts_like_bool_orders_provider_values()
    {
        await AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.BoolAsYN).ThenBy(e => e.Id).Select(e => e.Id), assertOrder: true);

        Assert.DoesNotContain(
            Fixture.ListLoggerFactory.Log,
            l => l.Id == CoreEventId.ProviderValueConvertedInQuery
                || l.Id == CoreEventId.ProviderValueUsedInQueryWarning);
    }

    [Fact]
    public virtual async Task OrderBy_bool_as_string_that_sorts_like_bool_only_by_case_is_converted()
    {
        // "Nein" is before "ja" only where upper case sorts before lower case, which is not so for most collations.
        await AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.BoolAsNeinJa).ThenBy(e => e.Id).Select(e => e.Id), assertOrder: true);

        Assert.Contains(Fixture.ListLoggerFactory.Log, l => l.Id == CoreEventId.ProviderValueConvertedInQuery);
    }

    [Fact]
    public virtual async Task OrderBy_double_as_string_with_NaN()
    {
        await ExecuteInTransactionAsync(
            async context =>
            {
                var entity = ConvertedValuesData.Create(
                    7, 2, ConvertedEnum.Zulu, null, ConvertedEnum.Zulu, ConvertedEnum.Zulu, 1, 1m, true, 2000);
                entity.DoubleAsString = double.NaN;
                context.Add(entity);
                await context.SaveChangesAsync();

                Assert.Equal(
                    IdsOrderedByDoubleAsStringWithNaN,
                    await context.Set<ConvertedValuesEntity>().OrderBy(e => e.DoubleAsString).ThenBy(e => e.Id).Select(e => e.Id)
                        .ToListAsync());
            });
    }

    [Fact]
    public virtual async Task Where_double_as_string_not_equal_to_constant_with_NaN()
    {
        await ExecuteInTransactionAsync(
            async context =>
            {
                var entity = ConvertedValuesData.Create(
                    7, 2, ConvertedEnum.Zulu, null, ConvertedEnum.Zulu, ConvertedEnum.Zulu, 1, 1m, true, 2000);
                entity.DoubleAsString = double.NaN;
                context.Add(entity);
                await context.SaveChangesAsync();

                // NaN is not equal to 9, also where the database reads its text as a null.
                Assert.Equal(
                    [2, 3, 4, 5, 6, 7],
                    await context.Set<ConvertedValuesEntity>().Where(e => e.DoubleAsString != 9.0).OrderBy(e => e.Id)
                        .Select(e => e.Id).ToListAsync());
            });
    }

    // NaN is before every other number, as it is for double.CompareTo. The row with -0.0 sorts as zero.
    protected virtual int[] IdsOrderedByDoubleAsStringWithNaN
        => [7, 4, 5, 1, 2, 6, 3];

    [Fact]
    public virtual void Where_TimeSpan_as_ticks_equal_to_unconverted_column_logs_a_warning()
    {
        using var context = Fixture.CreateContext();

        // Ticks are translated for a DateTime only. Whether the database can compare a number with a time depends on the
        // database, so the query is only translated here.
        TranslatedSql = context.Set<ConvertedValuesEntity>().Where(e => e.TimeSpanAsTicks == e.UnconvertedTimeSpan).Select(e => e.Id).ToQueryString();

        Assert.Contains(Fixture.ListLoggerFactory.Log, l => l.Id == CoreEventId.ProviderValueUsedInQueryWarning);
    }

    [Fact]
    public virtual Task OrderBy_double_as_string()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.DoubleAsString).ThenBy(e => e.Id).Select(e => e.Id), assertOrder: true);

    [Fact]
    public virtual Task Where_conditional_enum_as_string_greater_than_parameter()
    {
        var value = ConvertedEnum.Alpha;

        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => (e.Group == 1 ? e.EnumAsString : e.OtherEnumAsString) > value)
                .Select(e => e.Id));
    }

    [Fact]
    public virtual Task Where_DateTime_as_ticks_less_than_coalesced_parameters()
    {
        DateTime? first = null;
        DateTime? second = new DateTime(2022, 6, 1);

        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => e.DateTimeAsTicks < (first ?? second)).Select(e => e.Id));
    }

    [Fact]
    public virtual Task OrderBy_enum_as_string_with_two_names_for_one_value()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.AliasedEnumAsString).ThenBy(e => e.Id).Select(e => e.Id),
            assertOrder: true);

    [Fact]
    public virtual Task Where_enum_as_string_with_two_names_for_one_value_greater_than_or_equal_to_parameter()
    {
        var value = AliasedEnum.Beta;

        return AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => e.AliasedEnumAsString >= value).Select(e => e.Id));
    }

    [Fact]
    public virtual async Task OrderBy_flags_enum_as_string_orders_provider_values()
    {
        using var context = Fixture.CreateContext();

        // A combination of flags is stored as a list of names, which no map covers, so the text is ordered as it is.
        await context.Set<ConvertedValuesEntity>().OrderBy(e => e.FlagsEnumAsString).Select(e => e.Id).ToListAsync();

        Assert.Single(Fixture.ListLoggerFactory.Log, l => l.Id == CoreEventId.ProviderValueUsedInQueryWarning);
    }

    [Fact]
    public virtual Task OrderBy_Group_ThenBy_decimal_as_string()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.Group).ThenBy(e => e.DecimalAsString).ThenBy(e => e.Id).Select(e => e.Id),
            assertOrder: true);

    [Fact]
    public virtual Task Max_enum_as_string_with_no_grouping()
        => AssertMax(async: true, ss => ss.Set<ConvertedValuesEntity>().Select(e => e.EnumAsString));

    [Fact]
    public virtual Task Inline_collection_of_enum_as_string_and_unconverted_enum_Contains_constant()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => new[] { e.EnumAsString, e.UnconvertedEnum }.Contains(ConvertedEnum.Alpha)).Select(e => e.Id));

    [Fact]
    public virtual Task Inline_collection_of_unconverted_enum_and_enum_as_string_Contains_parameter()
    {
        var value = ConvertedEnum.Alpha;

        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => new[] { e.UnconvertedEnum, e.EnumAsString }.Contains(value)).Select(e => e.Id));
    }

    [Fact]
    public virtual async Task Inline_collection_of_enums_as_string_Contains_compares_provider_values()
    {
        await AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => new[] { e.EnumAsString, e.OtherEnumAsString }.Contains(ConvertedEnum.Alpha)).Select(e => e.Id));

        AssertProviderValueEvents(converted: false, usedAsStored: false);
    }

    [Fact]
    public virtual Task Inline_collection_of_enum_as_string_and_unconverted_enum_Any_greater_than_constant()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => new[] { e.EnumAsString, e.UnconvertedEnum }.Any(v => v > ConvertedEnum.Mike)).Select(e => e.Id));

    [Fact]
    public virtual Task Inline_collection_of_bools_stored_differently_Contains_constant()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => new[] { e.BoolAsString, e.BoolAsSevenAndThree }.Contains(true)).Select(e => e.Id));

    [Fact]
    public virtual Task Max_over_inline_collection_of_enums_as_string()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.Id).Select(e => new[] { e.EnumAsString, e.OtherEnumAsString }.Max()),
            assertOrder: true);

    [Fact]
    public virtual Task Min_over_inline_collection_of_enum_as_string_and_constant()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.Id).Select(e => new[] { e.EnumAsString, ConvertedEnum.Mike }.Min()),
            assertOrder: true);

    [Fact]
    public virtual Task Max_over_inline_collection_of_enum_as_string_and_unconverted_enum()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.Id).Select(e => new[] { e.EnumAsString, e.UnconvertedEnum }.Max()),
            assertOrder: true);

    [Fact]
    public virtual Task Math_Max_of_int_as_string_and_unconverted_int()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.Id).Select(e => Math.Max(e.IntAsString, e.Id)),
            assertOrder: true);

    [Fact]
    public virtual Task Math_Min_of_int_as_string_and_parameter()
    {
        var value = 9;

        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.Id).Select(e => Math.Min(e.IntAsString, value)),
            assertOrder: true);
    }

    [Fact]
    public virtual async Task Max_over_inline_collection_of_nullable_enum_as_string_logs_what_is_converted_in_the_query()
    {
        // Some databases have no function that ignores nulls, and then the function that was tried first is not in the query.
        await AssertQuery(
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.Id)
                .Select(e => new[] { e.NullableEnumAsString, (ConvertedEnum?)e.OtherEnumAsString }.Max()),
            assertOrder: true);

        Assert.Equal(
            ConversionsOfMaxOverTwoNullableValues,
            Fixture.ListLoggerFactory.Log.Count(l => l.Id == CoreEventId.ProviderValueConvertedInQuery));
    }

    // One for each argument of a function, or one for the aggregate over a column that has both.
    protected abstract int ConversionsOfMaxOverTwoNullableValues { get; }

    [Fact]
    public virtual Task Where_int_as_string_plus_constant_greater_than_constant()
        // As text, 9 and 1 make 91.
        => AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => e.IntAsString + 1 > 10).Select(e => e.Id));

    [Fact]
    public virtual Task Select_int_as_string_plus_itself()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.Id).Select(e => e.IntAsString + e.IntAsString), assertOrder: true);

    [Fact]
    public virtual async Task Select_text_concatenated_with_int_as_string()
    {
        // The text of the number is what is stored.
        await AssertQuery(
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.Id).Select(e => e.PlainText + e.IntAsString), assertOrder: true);

        AssertProviderValueEvents(converted: false, usedAsStored: false);
    }

    [Fact]
    public virtual void Where_decimal_without_format_plus_constant_logs_a_warning()
    {
        using var context = Fixture.CreateContext();

        TranslatedSql = context.Set<ConvertedValuesEntity>().Where(e => e.DecimalWithoutFormat + 1 > 10).ToQueryString();

        AssertProviderValueEvents(converted: false, usedAsStored: true);
    }

    [Fact]
    public virtual async Task Concat_enum_as_long_and_unconverted_enum()
    {
        await AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Select(e => e.EnumAsLong).Concat(ss.Set<ConvertedValuesEntity>().Select(e => e.UnconvertedEnum)));

        AssertProviderValueEvents(converted: false, usedAsStored: false);
    }

    [Fact]
    public virtual async Task Where_double_as_string_equal_to_parameter()
    {
        var value = 1e300;

        await AssertQueryScalar(ss => ss.Set<ConvertedValuesEntity>().Where(e => e.DoubleAsString == value).Select(e => e.Id));

        AssertProviderValueEvents(converted: false, usedAsStored: false);
    }

    [Fact]
    public virtual Task Greatest_of_enum_as_string_and_unconverted_enum()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.Id).Select(e => EF.Functions.Greatest(e.EnumAsString, e.UnconvertedEnum)),
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.Id).Select(e => e.EnumAsString > e.UnconvertedEnum ? e.EnumAsString : e.UnconvertedEnum),
            assertOrder: true);

    [Fact]
    public virtual Task Least_of_enums_as_string()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.Id).Select(e => EF.Functions.Least(e.EnumAsString, e.OtherEnumAsString)),
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.Id).Select(e => e.EnumAsString < e.OtherEnumAsString ? e.EnumAsString : e.OtherEnumAsString),
            assertOrder: true);

    [Fact]
    public virtual Task Conditional_with_enum_as_string_and_unconverted_enum()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.Id).Select(e => e.Id > 3 ? e.EnumAsString : e.UnconvertedEnum),
            assertOrder: true);

    [Fact]
    public virtual Task Conditional_with_enum_as_string_and_unconverted_enum_equal_to_constant()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => (e.Id > 3 ? e.EnumAsString : e.UnconvertedEnum) == ConvertedEnum.Alpha).Select(e => e.Id));

    [Fact]
    public virtual async Task Conditional_with_enums_as_string_keeps_provider_values()
    {
        await AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.Id).Select(e => e.Id > 3 ? e.EnumAsString : e.OtherEnumAsString),
            assertOrder: true);

        AssertProviderValueEvents(converted: false, usedAsStored: false);
    }

    [Fact]
    public virtual async Task Conditional_with_enum_as_string_and_constant_keeps_provider_values()
    {
        await AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.Id).Select(e => e.Id > 3 ? e.EnumAsString : ConvertedEnum.Mike),
            assertOrder: true);

        AssertProviderValueEvents(converted: false, usedAsStored: false);
    }

    [Fact]
    public virtual Task Coalesce_of_nullable_enum_as_string_and_unconverted_enum()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.Id).Select(e => e.NullableEnumAsString ?? e.UnconvertedEnum),
            assertOrder: true);

    [Fact]
    public virtual async Task Union_value_without_preserved_equality_or_format_logs_a_warning()
    {
        using var context = Fixture.CreateContext();

        await context.Set<ConvertedValuesEntity>().Where(e => e.Group == 1).Select(e => e.DecimalWithoutFormat)
            .Union(context.Set<ConvertedValuesEntity>().Where(e => e.Group == 2).Select(e => e.DecimalWithoutFormat)).ToListAsync();

        Assert.Contains(Fixture.ListLoggerFactory.Log, l => l.Id == CoreEventId.ProviderValueUsedInQueryWarning);
    }

    [Fact]
    public virtual void Function_named_Compare_is_not_translated_as_a_comparison()
    {
        using var context = Fixture.CreateContext();

        // The function has the shape of a Compare method, and the order of the provider values is not that of the tags. A
        // comparison of the two columns would log that they are compared as they are stored.
        TranslatedSql = context.Set<ConvertedValuesTagged>().Where(e => ConvertedValuesTag.Compare(e.Tag, e.OtherTag) > 0)
            .ToQueryString();

        Assert.Contains("Compare", TranslatedSql);
        Assert.DoesNotContain(Fixture.ListLoggerFactory.Log, l => l.Id == CoreEventId.ProviderValueUsedInQueryWarning);
    }

    [Fact]
    public virtual async Task Converting_a_provider_value_that_comes_out_of_a_subquery_is_logged()
    {
        await AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Select(e => new { e.Id, e.EnumAsString }).Distinct().OrderBy(e => e.EnumAsString)
                .ThenBy(e => e.Id).Select(e => e.Id),
            assertOrder: true);

        Assert.Contains(Fixture.ListLoggerFactory.Log, l => l.Id == CoreEventId.ProviderValueConvertedInQuery);
    }

    [Fact]
    public virtual async Task Provider_value_events_carry_the_property_and_the_converter()
    {
        using var context = Fixture.CreateContext();
        var observer = new ProviderValueEventObserver();
        using var subscription = ((DiagnosticListener)context.GetService<DiagnosticSource>()).Subscribe(observer);

        await context.Set<ConvertedValuesEntity>().OrderByDescending(e => e.EnumAsString).ThenBy(e => e.Id).Select(e => e.Id)
            .ToListAsync();

        Assert.NotEmpty(observer.Events);
        Assert.All(
            observer.Events, e =>
            {
                Assert.Equal(nameof(ConvertedValuesEntity.EnumAsString), e.Property?.Name);
                Assert.IsType<EnumToStringConverter<ConvertedEnum>>(e.ValueConverter);
                Assert.IsType<ColumnExpression>(e.Expression);
            });

        observer.Events.Clear();

        // The property is found for a value that comes out of a subquery too.
        await context.Set<ConvertedValuesEntity>().Select(e => new { e.Id, e.EnumAsString }).Distinct()
            .OrderByDescending(e => e.EnumAsString).ThenBy(e => e.Id).Select(e => e.Id).ToListAsync();

        Assert.NotEmpty(observer.Events);
        Assert.All(observer.Events, e => Assert.Equal(nameof(ConvertedValuesEntity.EnumAsString), e.Property?.Name));
    }

    private sealed class ProviderValueEventObserver : IObserver<KeyValuePair<string, object>>
    {
        public List<ProviderValueConversionEventData> Events { get; } = [];

        public void OnNext(KeyValuePair<string, object> value)
        {
            if (value.Value is ProviderValueConversionEventData eventData)
            {
                Events.Add(eventData);
            }
        }

        public void OnCompleted()
        {
        }

        public void OnError(Exception error)
        {
        }
    }

    [Fact]
    public virtual async Task OrderBy_enum_as_string_with_text_that_is_not_a_name_or_a_number()
    {
        await ExecuteInTransactionAsync(
            async context =>
            {
                // A name that the enum had once. The column is ordered by and not read, so the query has to run as it always did.
                var helper = context.GetService<ISqlGenerationHelper>();
                var entityType = context.Model.FindEntityType(typeof(ConvertedValuesEntity))!;
                var update = "UPDATE " + helper.DelimitIdentifier(entityType.GetTableName()!, entityType.GetSchema())
                    + " SET " + helper.DelimitIdentifier(nameof(ConvertedValuesEntity.OtherEnumAsString)) + " = 'Retired'"
                    + " WHERE " + helper.DelimitIdentifier(nameof(ConvertedValuesEntity.Id)) + " = 6";

                await context.Database.ExecuteSqlRawAsync(update);

                var ids = await context.Set<ConvertedValuesEntity>().OrderBy(e => e.OtherEnumAsString).ThenBy(e => e.Id)
                    .Select(e => e.Id).ToListAsync();

                Assert.Equal(IdsOrderedByEnumAsStringWithTextThatIsNotAName, ids);
            });
    }

    [Fact]
    public virtual async Task OrderBy_bool_as_string_with_text_that_is_not_one_of_the_two_values()
    {
        await ExecuteInTransactionAsync(
            async context =>
            {
                // The converter reads any text that starts like the value for true as true, whatever its case.
                var helper = context.GetService<ISqlGenerationHelper>();
                var entityType = context.Model.FindEntityType(typeof(ConvertedValuesEntity))!;
                foreach (var (id, text) in new[] { (1, "act"), (2, "None"), (3, "A") })
                {
                    await context.Database.ExecuteSqlRawAsync(
                        "UPDATE " + helper.DelimitIdentifier(entityType.GetTableName()!, entityType.GetSchema())
                        + " SET " + helper.DelimitIdentifier(nameof(ConvertedValuesEntity.BoolAsString)) + " = '" + text + "'"
                        + " WHERE " + helper.DelimitIdentifier(nameof(ConvertedValuesEntity.Id)) + " = " + id);
                }

                var read = await context.Set<ConvertedValuesEntity>().Select(e => new { e.Id, e.BoolAsString }).ToListAsync();
                Assert.Equal([true, false, true], read.OrderBy(e => e.Id).Take(3).Select(e => e.BoolAsString));

                var ids = await context.Set<ConvertedValuesEntity>().OrderBy(e => e.BoolAsString).ThenBy(e => e.Id)
                    .Select(e => e.Id).ToListAsync();

                Assert.Equal(read.OrderBy(e => e.BoolAsString).ThenBy(e => e.Id).Select(e => e.Id), ids);
            });
    }

    // The text that is no name is no value, and sorts first.
    protected virtual int[] IdsOrderedByEnumAsStringWithTextThatIsNotAName
        => [6, 4, 1, 2, 5, 3];

    [Fact]
    public virtual Task Where_nullable_bool_as_int_equal_to_computed_bool()
        // A null is not false.
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => e.NullableBoolAsInt == (e.Group > 100)).Select(e => e.Id));

    [Fact]
    public virtual async Task Union_decimal_as_string_without_precision_and_with_precision()
    {
        await AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => e.Id <= 5).Select(e => e.DecimalAsStringWithoutPrecision)
                .Union(ss.Set<ConvertedValuesEntity>().Where(e => e.Id <= 5).Select(e => e.DecimalAsString)));

        // Where one side cannot be converted neither is, and then no conversion is logged for the side that could be.
        if (Fixture.ListLoggerFactory.Log.Any(l => l.Id == CoreEventId.ProviderValueUsedInQueryWarning))
        {
            Assert.DoesNotContain(Fixture.ListLoggerFactory.Log, l => l.Id == CoreEventId.ProviderValueConvertedInQuery);
        }
    }

    [Fact]
    public virtual Task OrderBy_enum_as_string_with_collation_orders_provider_values()
    {
        // The collation is asked for the text, so the text is what is ordered.
        var parameter = Expression.Parameter(typeof(ConvertedValuesEntity), "e");
        var keySelector = Expression.Lambda<Func<ConvertedValuesEntity, ConvertedEnum>>(
            Expression.Call(
                typeof(RelationalDbFunctionsExtensions), nameof(RelationalDbFunctionsExtensions.Collate), [typeof(ConvertedEnum)],
                Expression.Constant(EF.Functions),
                Expression.Property(parameter, nameof(ConvertedValuesEntity.EnumAsString)),
                Expression.Constant(OrdinalCollation)),
            parameter);

        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(keySelector).ThenBy(e => e.Id).Select(e => e.Id),
            ss => ss.Set<ConvertedValuesEntity>().OrderBy(e => e.EnumAsString.ToString(), StringComparer.Ordinal).ThenBy(e => e.Id)
                .Select(e => e.Id),
            assertOrder: true);
    }

    protected abstract string OrdinalCollation { get; }

    [Fact]
    public virtual Task Where_enum_as_string_with_collation_greater_than_parameter_compares_provider_values()
    {
        // The collation is asked for the text, so the text is what is compared, and not the list of the names that are greater.
        var value = ConvertedEnum.Bravo;
        var parameter = Expression.Parameter(typeof(ConvertedValuesEntity), "e");
        var predicate = Expression.Lambda<Func<ConvertedValuesEntity, bool>>(
            // Two enum values are compared as their numbers, as the compiler writes it.
            Expression.GreaterThan(
                Expression.Convert(
                    Expression.Call(
                        typeof(RelationalDbFunctionsExtensions), nameof(RelationalDbFunctionsExtensions.Collate), [typeof(ConvertedEnum)],
                        Expression.Constant(EF.Functions),
                        Expression.Property(parameter, nameof(ConvertedValuesEntity.EnumAsString)),
                        Expression.Constant(OrdinalCollation)),
                    typeof(int)),
                Expression.Convert(Expression.Property(Expression.Constant(new { value }), "value"), typeof(int))),
            parameter);

        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(predicate).Select(e => e.Id),
            ss => ss.Set<ConvertedValuesEntity>()
                .Where(e => string.CompareOrdinal(e.EnumAsString.ToString(), value.ToString()) > 0).Select(e => e.Id));
    }

    [Fact]
    public virtual async Task Where_map_of_values_with_no_order_less_than_parameter_compares_provider_values()
    {
        // The model values of the map cannot be compared here, so the provider values that satisfy the comparison are not found.
        // No rank is less than the lowest, and the text of the highest is.
        var value = ConvertedValuesRank.Low;

        await AssertQueryScalar(
            ss => ss.Set<ConvertedValuesOwner>().Where(e => e.Rank < value).Select(e => e.Id),
            ss => ss.Set<ConvertedValuesOwner>().Where(e => string.CompareOrdinal(e.Rank.Name, value.Name) < 0).Select(e => e.Id));

        Assert.Contains(Fixture.ListLoggerFactory.Log, l => l.Id == CoreEventId.ProviderValueUsedInQueryWarning);
    }

    [Fact]
    public virtual async Task Distinct_decimal_as_string_with_first_child()
    {
        using var context = Fixture.CreateContext();

        // The values are made distinct with an entity beside them, which is projected in another way than values alone are.
        var results = await context.Set<ConvertedValuesEntity>().Where(e => e.Id == 1 || e.Id == 6)
            .Select(e => new { e.DecimalAsString, Child = e.Children.OrderBy(c => c.Id).FirstOrDefault() })
            .Distinct().ToListAsync();

        Assert.Equal(2, results.Count);
    }

    [Fact]
    public virtual Task OrderBy_enum_as_string_of_TPH_hierarchy()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesTphRoot>().OrderBy(e => e.EnumAsString).ThenBy(e => e.Id).Select(e => e.Id), assertOrder: true);

    [Fact]
    public virtual Task Where_decimal_as_string_of_TPH_derived_type_equal_to_parameter()
    {
        var value = 10m;

        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesTphRoot>().OfType<ConvertedValuesTphLeaf>().Where(e => e.DecimalAsString == value)
                .Select(e => e.Id));
    }

    [Fact]
    public virtual Task Where_enum_as_string_of_TPH_hierarchy_greater_than_parameter()
    {
        var value = ConvertedEnum.Alpha;

        return AssertQueryScalar(ss => ss.Set<ConvertedValuesTphRoot>().Where(e => e.EnumAsString > value).Select(e => e.Id));
    }

    [Fact]
    public virtual Task OrderBy_enum_as_string_of_TPT_hierarchy()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesTptRoot>().OrderBy(e => e.EnumAsString).ThenBy(e => e.Id).Select(e => e.Id), assertOrder: true);

    [Fact]
    public virtual Task Where_decimal_as_string_of_TPT_derived_type_equal_to_parameter()
    {
        var value = 10m;

        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesTptRoot>().OfType<ConvertedValuesTptLeaf>().Where(e => e.DecimalAsString == value)
                .Select(e => e.Id));
    }

    [Fact]
    public virtual Task Where_enum_as_string_of_TPT_hierarchy_greater_than_parameter()
    {
        var value = ConvertedEnum.Alpha;

        return AssertQueryScalar(ss => ss.Set<ConvertedValuesTptRoot>().Where(e => e.EnumAsString > value).Select(e => e.Id));
    }

    [Fact]
    public virtual Task OrderBy_enum_as_string_of_TPC_hierarchy()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesTpcRoot>().OrderBy(e => e.EnumAsString).ThenBy(e => e.Id).Select(e => e.Id), assertOrder: true);

    [Fact]
    public virtual Task Where_decimal_as_string_of_TPC_derived_type_equal_to_parameter()
    {
        var value = 10m;

        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesTpcRoot>().OfType<ConvertedValuesTpcLeaf>().Where(e => e.DecimalAsString == value)
                .Select(e => e.Id));
    }

    [Fact]
    public virtual Task Where_enum_as_string_of_TPC_hierarchy_greater_than_parameter()
    {
        var value = ConvertedEnum.Alpha;

        return AssertQueryScalar(ss => ss.Set<ConvertedValuesTpcRoot>().Where(e => e.EnumAsString > value).Select(e => e.Id));
    }

    // A key is compared as it is stored, which is how the database compares it. In a TPC hierarchy the key is read through
    // the union of the tables, where it is not known to be a key, so it is compared like any other value.
    [Fact]
    public virtual Task Where_decimal_as_string_key_of_TPC_hierarchy_equal_to_parameter()
    {
        var value = 1.5m;

        return AssertQueryScalar(ss => ss.Set<ConvertedValuesTpcKeyRoot>().Where(e => e.Key == value).Select(e => e.Group));
    }

    [Fact]
    public virtual Task Join_TPC_hierarchy_on_decimal_as_string_key()
        => AssertQueryScalar(
            ss => from first in ss.Set<ConvertedValuesTpcKeyRoot>()
                  join second in ss.Set<ConvertedValuesTpcKeyRoot>() on first.Key equals second.Key
                  select first.Group + second.Group);

    [Fact]
    public virtual Task OrderBy_enum_as_string_of_owned_type()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesOwner>().OrderBy(e => e.Owned.EnumAsString).ThenBy(e => e.Id).Select(e => e.Id),
            assertOrder: true);

    [Fact]
    public virtual Task Where_decimal_as_string_of_owned_type_equal_to_parameter()
    {
        var value = 10m;

        return AssertQueryScalar(ss => ss.Set<ConvertedValuesOwner>().Where(e => e.Owned.DecimalAsString == value).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Where_owned_collection_has_enum_as_string_greater_than_parameter()
    {
        var value = ConvertedEnum.Alpha;

        return AssertQueryScalar(
            ss => ss.Set<ConvertedValuesOwner>().Where(e => e.OwnedItems.Any(i => i.EnumAsString > value)).Select(e => e.Id));
    }

    [Fact]
    public virtual Task Select_max_decimal_as_string_of_owned_collection()
        => AssertQueryScalar(
            ss => ss.Set<ConvertedValuesOwner>().OrderBy(e => e.Id).Select(e => e.OwnedItems.Max(i => i.DecimalAsString)),
            assertOrder: true);

    [Fact]
    public virtual async Task Where_number_stored_as_another_number_greater_than_computed_value_logs_a_warning()
    {
        using var context = Fixture.CreateContext();

        // An amount that is stored as a number of cents is not the number that the database computes, and nothing says how
        // one becomes the other, so they are compared as they always were.
        var ids = await context.Set<ConvertedValuesEntity>().Where(e => e.AmountAsCents > e.Id * 0.5m).OrderBy(e => e.Id)
            .Select(e => e.Id).ToListAsync();

        Assert.Equal(IdsWithAmountAsCentsGreaterThanHalfOfId, ids);
        AssertProviderValueEvents(converted: false, usedAsStored: true);
    }

    // The first amount is 0.30, which is not greater than 0.5. Its 30 cents are, where the other side is not made cents too.
    protected virtual int[] IdsWithAmountAsCentsGreaterThanHalfOfId
        => [2, 3, 4, 5, 6];

    [Fact]
    public virtual async Task Where_text_stored_as_other_text_equal_to_text_column_logs_a_warning()
    {
        using var context = Fixture.CreateContext();

        // Both are stored as text, but not as the same text, and nothing says how one becomes the other.
        await context.Set<ConvertedValuesEntity>().Where(e => e.PrefixedText == e.PlainText).Select(e => e.Id).ToListAsync();

        Assert.Contains(Fixture.ListLoggerFactory.Log, l => l.Id == CoreEventId.ProviderValueUsedInQueryWarning);
    }

    [Fact]
    public virtual async Task Where_two_values_with_the_same_conversion_are_compared_as_stored()
    {
        await AssertQueryScalar(
            ss => ss.Set<ConvertedValuesEntity>().Where(e => e.PrefixedText == e.OtherPrefixedText).Select(e => e.Id));

        Assert.DoesNotContain(Fixture.ListLoggerFactory.Log, l => l.Id == CoreEventId.ProviderValueUsedInQueryWarning);
    }

    public abstract class ConvertedValuesQueryFixtureBase : QueryFixtureBase<ConvertedValuesContext>
    {
        private ConvertedValuesData _expectedData;

        protected override string StoreName
            => "ConvertedValuesQueryTest";

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            base.ConfigureConventions(configurationBuilder);

            configurationBuilder.Properties<ConvertedValuesTag>().HaveConversion<ConvertedValuesTagConverter>();
            configurationBuilder.DefaultTypeMapping<ConvertedValuesTag>().HasConversion<ConvertedValuesTagConverter>();
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
        {
            modelBuilder.Entity<ConvertedValuesTagged>().Property(e => e.Id).ValueGeneratedNever();
            modelBuilder.Entity<ConvertedValuesChild>(
                b =>
                {
                    b.Property(e => e.Id).ValueGeneratedNever();
                    b.Property(e => e.ParentKey).HasConversion<string>().HasPrecision(10, 2);
                    b.Property(e => e.UnconvertedParentKey).HasPrecision(10, 2);
                });
            modelBuilder.HasDbFunction(typeof(ConvertedValuesTag).GetMethod(nameof(ConvertedValuesTag.Compare))!);

            modelBuilder.Entity<ConvertedValuesEntity>(
                b =>
                {
                    b.Property(e => e.Id).ValueGeneratedNever();
                    b.Property(e => e.EnumAsString).HasConversion<string>();
                    b.Property(e => e.NullableEnumAsString).HasConversion<string>();
                    b.Property(e => e.OtherEnumAsString).HasConversion(new EnumToStringConverter<ConvertedEnum>());
                    b.Property(e => e.EnumWithUnnamedValuesAsString).HasConversion<string>();
                    b.Property(e => e.IntAsString).HasConversion<string>();
                    b.Property(e => e.DecimalAsString).HasConversion<string>().HasPrecision(30, 5);
                    b.Property(e => e.NullableDecimalAsString).HasConversion<string>().HasPrecision(30, 5);
                    b.Property(e => e.DecimalAsStringWithoutPrecision).HasConversion<string>();
                    b.Property(e => e.DateTimeOffsetAsString).HasConversion<string>();
                    b.Property(e => e.OtherDecimalAsString).HasConversion<string>().HasPrecision(30, 5);
                    b.Property(e => e.DecimalKeyAsString).HasConversion<string>().HasPrecision(10, 2);
                    b.HasAlternateKey(e => e.DecimalKeyAsString);
                    b.HasMany(e => e.Children).WithOne(c => c.Parent).HasForeignKey(c => c.ParentKey)
                        .HasPrincipalKey(e => e.DecimalKeyAsString);
                    b.Property(e => e.DecimalWithoutFormat).HasConversion(
                        v => v.ToString(CultureInfo.InvariantCulture),
                        v => decimal.Parse(v, CultureInfo.InvariantCulture),
                        new ProviderValueSemantics(preservesEquality: false, preservesOrder: false));
                    b.Property(e => e.BoolAsString).HasConversion(new BoolToStringConverter("Off", "Active"));
                    b.Property(e => e.DateTimeAsTicks).HasConversion<DateTimeToTicksConverter>();
                    b.Property(e => e.DateTimeAsBinary).HasConversion<long>();
                    b.Property(e => e.EnumAsNonUnicodeString).HasConversion<string>().HasMaxLength(20).IsUnicode(false);
                    b.Property(e => e.AliasedEnumAsString).HasConversion<string>();
                    b.Property(e => e.FlagsEnumAsString).HasConversion<string>();
                    b.Property(e => e.SecondEnumAsString).HasConversion<string>();
                    b.Property(e => e.ByteEnumAsString).HasConversion<string>();
                    b.Property(e => e.UlongEnumAsString).HasConversion<string>();
                    b.Property(e => e.EnumWithNoNamesAsString).HasConversion<string>();
                    b.Property(e => e.AddressAsBytes).HasConversion<byte[]>();
                    b.Property(e => e.GuidAsBytes).HasConversion<byte[]>();
                    b.Property(e => e.GuidAsString).HasConversion<string>();
                    b.Property(e => e.DateOnlyAsString).HasConversion<string>();
                    b.Property(e => e.DateTimeOffsetAsBinary).HasConversion<long>();
                    b.Property(e => e.BoolAsSevenAndThree).HasConversion(new BoolToTwoValuesConverter<int>(7, 3));
                    b.Property(e => e.LongAsString).HasConversion<string>();
                    b.Property(e => e.EnumAsLong).HasConversion<long>();
                    b.Property(e => e.TimeOnlyAsTicks).HasConversion<long>();
                    b.Property(e => e.UndeclaredIntAsString).HasConversion(
                        v => v.ToString(CultureInfo.InvariantCulture), v => int.Parse(v, CultureInfo.InvariantCulture));
                    b.Property(e => e.Level).HasConversion(
                        v => v == 1 ? "Low" : "High",
                        v => v == "Low" ? 1 : 2,
                        new ProviderValueSemantics(
                            preservesEquality: true,
                            preservesOrder: false,
                            new ProviderValueMapFormat(
                                [new KeyValuePair<object, object>("Low", 1), new KeyValuePair<object, object>("High", 2)])));
                    b.Property(e => e.AddressWithPlainConverter).HasConversion(
                        new ValueConverter<IPAddress, string>(
                            v => v.ToString(),
                            v => IPAddress.Parse(v),
                            mappingHints: null,
                            new ProviderValueSemantics(preservesEquality: true, preservesOrder: false)));
                    b.Property(e => e.DecimalAsStringPrecisionOnly).HasConversion<string>().HasPrecision(30);
                    b.Property(e => e.IntAsLong).HasConversion<long>();
                    b.Property(e => e.DoubleAsString).HasConversion<string>();
                    b.Property(e => e.BoolAsYN).HasConversion(new BoolToStringConverter("N", "Y"));
                    b.Property(e => e.BoolAsNeinJa).HasConversion(new BoolToStringConverter("Nein", "ja"));
                    b.Property(e => e.TimeSpanAsTicks).HasConversion<long>();
                    b.Property(e => e.NullableBoolAsInt).HasConversion<int>();
                    b.Property(e => e.PrefixedText).HasConversion(
                        v => "x:" + v,
                        v => v.Substring(2),
                        new ProviderValueSemantics(preservesEquality: true, preservesOrder: true));
                    b.Property(e => e.OtherPrefixedText).HasConversion(
                        v => "x:" + v,
                        v => v.Substring(2),
                        new ProviderValueSemantics(preservesEquality: true, preservesOrder: true));
                    b.Property(e => e.AmountAsCents).HasConversion(
                        v => (long)(v * 100m),
                        v => v / 100m,
                        new ProviderValueSemantics(preservesEquality: true, preservesOrder: true));
                    b.ComplexProperty(
                        e => e.Details, c =>
                        {
                            c.Property(d => d.Status).HasConversion<string>();
                            c.Property(d => d.Amount).HasConversion<string>().HasPrecision(30, 5);
                        });
                    b.ComplexProperty(
                        e => e.JsonDetails, c =>
                        {
                            c.ToJson();
                            c.Property(d => d.Status).HasConversion<string>();
                            c.Property(d => d.Amount).HasConversion<string>().HasPrecision(30, 5);
                        });
                    b.ComplexCollection(
                        e => e.JsonItems, c =>
                        {
                            c.ToJson();
                            c.Property(d => d.Status).HasConversion<string>();

                            // The builder of a property of a complex collection has no method for the precision.
                            var amount = c.Property(d => d.Amount).HasConversion<string>().Metadata;
                            amount.SetPrecision(30);
                            amount.SetScale(5);
                        });
                    b.Property(e => e.OtherLevel).HasConversion(
                        v => v == 1 ? "Low" : "High",
                        v => v == "Low" ? 1 : 2,
                        new ProviderValueSemantics(
                            preservesEquality: true,
                            preservesOrder: false,
                            new ProviderValueMapFormat(
                                [new KeyValuePair<object, object>("Low", 1), new KeyValuePair<object, object>("High", 2)])));
                });

            modelBuilder.Entity<ConvertedValuesEdge>(
                b =>
                {
                    b.Property(e => e.Id).ValueGeneratedNever();
                    b.Property(e => e.DecimalAsString).HasConversion<string>().HasPrecision(30, 5);
                    b.Property(e => e.DateTimeAsTicks).HasConversion<DateTimeToTicksConverter>();
                });

            modelBuilder.Entity<ConvertedValuesTphRoot>(
                b =>
                {
                    b.Property(e => e.Id).ValueGeneratedNever();
                    b.Property(e => e.EnumAsString).HasConversion<string>();
                });
            modelBuilder.Entity<ConvertedValuesTphLeaf>().Property(e => e.DecimalAsString).HasConversion<string>().HasPrecision(30, 5);

            modelBuilder.Entity<ConvertedValuesTptRoot>(
                b =>
                {
                    b.UseTptMappingStrategy();
                    b.Property(e => e.Id).ValueGeneratedNever();
                    b.Property(e => e.EnumAsString).HasConversion<string>();
                });
            modelBuilder.Entity<ConvertedValuesTptLeaf>().Property(e => e.DecimalAsString).HasConversion<string>().HasPrecision(30, 5);

            modelBuilder.Entity<ConvertedValuesTpcRoot>(
                b =>
                {
                    b.UseTpcMappingStrategy();
                    b.Property(e => e.Id).ValueGeneratedNever();
                    b.Property(e => e.EnumAsString).HasConversion<string>();
                });
            modelBuilder.Entity<ConvertedValuesTpcLeaf>().Property(e => e.DecimalAsString).HasConversion<string>().HasPrecision(30, 5);

            modelBuilder.Entity<ConvertedValuesTpcKeyRoot>(
                b =>
                {
                    b.UseTpcMappingStrategy();
                    b.HasKey(e => e.Key);
                    b.Property(e => e.Key).HasConversion<string>().HasPrecision(10, 2);
                });
            modelBuilder.Entity<ConvertedValuesTpcKeyLeaf>();

            modelBuilder.Entity<ConvertedValuesOwner>(
                b =>
                {
                    b.Property(e => e.Id).ValueGeneratedNever();
                    b.Property(e => e.Rank).HasConversion(
                        v => v.Name,
                        v => ConvertedValuesRank.FromName(v),
                        new ProviderValueSemantics(
                            preservesEquality: true,
                            preservesOrder: false,
                            new ProviderValueMapFormat(
                            [
                                new KeyValuePair<object, object>("Low", ConvertedValuesRank.Low),
                                new KeyValuePair<object, object>("High", ConvertedValuesRank.High)
                            ])));
                    b.OwnsOne(
                        e => e.Owned, ob =>
                        {
                            ob.Property(e => e.EnumAsString).HasConversion<string>();
                            ob.Property(e => e.DecimalAsString).HasConversion<string>().HasPrecision(30, 5);
                        });
                    b.OwnsMany(
                        e => e.OwnedItems, ob =>
                        {
                            // A key of one column, which every database can generate.
                            ob.Property<int>("Id");
                            ob.HasKey("Id");
                            ob.Property(e => e.EnumAsString).HasConversion<string>();
                            ob.Property(e => e.DecimalAsString).HasConversion<string>().HasPrecision(30, 5);
                        });
                });
        }

        protected override bool ShouldLogCategory(string logCategory)
            => logCategory == DbLoggerCategory.Query.Name;

        public override DbContextOptionsBuilder AddOptions(DbContextOptionsBuilder builder)
            => base.AddOptions(builder).ConfigureWarnings(
                w => w.Log(CoreEventId.ProviderValueUsedInQueryWarning));

        protected override Task SeedAsync(ConvertedValuesContext context)
        {
            var data = new ConvertedValuesData();
            context.AddRange(data.Entities);
            context.AddRange(data.Edges);
            context.AddRange(data.TphRoots);
            context.AddRange(data.TptRoots);
            context.AddRange(data.TpcRoots);
            context.AddRange(data.TpcKeyRoots);
            context.AddRange(data.Owners);
            return context.SaveChangesAsync();
        }

        public override ISetSource GetExpectedData()
            => _expectedData ??= new ConvertedValuesData();

        public override IReadOnlyDictionary<Type, object> EntitySorters { get; } = new Dictionary<Type, Func<object, object>>
        {
            { typeof(ConvertedValuesEntity), e => ((ConvertedValuesEntity)e)?.Id }
        }.ToDictionary(e => e.Key, e => (object)e.Value);

        public override IReadOnlyDictionary<Type, object> EntityAsserters { get; } = new Dictionary<Type, Action<object, object>>
        {
            { typeof(ConvertedValuesEntity), (e, a) => Assert.Equal(((ConvertedValuesEntity)e)?.Id, ((ConvertedValuesEntity)a)?.Id) }
        }.ToDictionary(e => e.Key, e => (object)e.Value);
    }

    public class ConvertedValuesContext(DbContextOptions options) : PoolableDbContext(options);

    // The names are deliberately not in the order of the values.
    public enum ConvertedEnum
    {
        Zulu = 0,
        Alpha = 1,
        Mike = 2,
        Bravo = 10
    }

    // Zeta and Alias are two names for one value.
    public enum AliasedEnum
    {
        Zeta = 1,
        Alias = 1,
        Beta = 2,
        Alpha = 3
    }

    [Flags]
    public enum FlagsEnum
    {
        None = 0,
        Write = 1,
        Read = 2
    }

    public enum SecondEnum
    {
        Two = 2,
        One = 1,
        Zero = 0
    }

    // The names are not in the order of the values, and the greatest value is not a long.
    public enum UlongEnum : ulong
    {
        Zebra = 1,
        Apple = 2,
        Mango = ulong.MaxValue
    }

    public enum EnumWithNoNames;

    public enum ByteEnum : byte
    {
        Low = 1,
        High = 200
    }

    public class ConvertedValuesEntity
    {
        public int Id { get; set; }
        public int Group { get; set; }
        public ConvertedEnum EnumAsString { get; set; }
        public ConvertedEnum? NullableEnumAsString { get; set; }
        public ConvertedEnum OtherEnumAsString { get; set; }
        public ConvertedEnum EnumAsNonUnicodeString { get; set; }
        public ConvertedEnum EnumWithUnnamedValuesAsString { get; set; }
        public ConvertedEnum UnconvertedEnum { get; set; }
        public AliasedEnum AliasedEnumAsString { get; set; }
        public FlagsEnum FlagsEnumAsString { get; set; }
        public SecondEnum SecondEnumAsString { get; set; }
        public ByteEnum ByteEnumAsString { get; set; }
        public UlongEnum UlongEnumAsString { get; set; }
        public EnumWithNoNames EnumWithNoNamesAsString { get; set; }
        public IPAddress AddressAsBytes { get; set; }
        public Guid GuidAsBytes { get; set; }
        public Guid GuidAsString { get; set; }
        public DateOnly DateOnlyAsString { get; set; }
        public DateTimeOffset DateTimeOffsetAsBinary { get; set; }
        public bool BoolAsSevenAndThree { get; set; }
        public long LongAsString { get; set; }
        public ConvertedEnum EnumAsLong { get; set; }
        public TimeOnly TimeOnlyAsTicks { get; set; }
        public int UndeclaredIntAsString { get; set; }
        public int Level { get; set; }
        public int OtherLevel { get; set; }
        public decimal DecimalAsStringPrecisionOnly { get; set; }
        public int IntAsLong { get; set; }
        public double DoubleAsString { get; set; }
        public bool BoolAsYN { get; set; }
        public bool BoolAsNeinJa { get; set; }
        public TimeSpan TimeSpanAsTicks { get; set; }
        public TimeSpan UnconvertedTimeSpan { get; set; }
        public bool? NullableBoolAsInt { get; set; }
        public string PrefixedText { get; set; }
        public string OtherPrefixedText { get; set; }
        public string PlainText { get; set; }
        public decimal AmountAsCents { get; set; }
        public int IntAsString { get; set; }
        public decimal DecimalAsString { get; set; }
        public decimal? NullableDecimalAsString { get; set; }
        public decimal DecimalAsStringWithoutPrecision { get; set; }
        public decimal OtherDecimalAsString { get; set; }
        public decimal DecimalKeyAsString { get; set; }
        public decimal DecimalWithoutFormat { get; set; }
        public bool BoolAsString { get; set; }
        public DateTimeOffset DateTimeOffsetAsString { get; set; }
        public DateTime DateTimeAsTicks { get; set; }
        public DateTime DateTimeAsBinary { get; set; }
        public DateTime UnconvertedDateTime { get; set; }
        public IPAddress Address { get; set; }
        public IPAddress AddressWithPlainConverter { get; set; }
        public ConvertedValuesDetails Details { get; set; }
        public ConvertedValuesDetails JsonDetails { get; set; }
        public List<ConvertedValuesDetails> JsonItems { get; set; }
        public List<ConvertedValuesChild> Children { get; } = [];
    }

    public class ConvertedValuesChild
    {
        public int Id { get; set; }
        public decimal ParentKey { get; set; }
        public decimal UnconvertedParentKey { get; set; }
        public ConvertedValuesEntity Parent { get; set; }
    }

    // Rows for values at the edge of what a converted form holds.
    public class ConvertedValuesEdge
    {
        public int Id { get; set; }
        public decimal DecimalAsString { get; set; }
        public DateTime DateTimeAsTicks { get; set; }
        public DateTime UnconvertedDateTime { get; set; }
        public DateTime MillisecondDateTime { get; set; }
        public DateTime MinuteDateTime { get; set; }
        public DateTime CoarseDateTime { get; set; }
    }

    public class ConvertedValuesTphRoot
    {
        public int Id { get; set; }
        public ConvertedEnum EnumAsString { get; set; }
    }

    public class ConvertedValuesTphLeaf : ConvertedValuesTphRoot
    {
        public decimal DecimalAsString { get; set; }
    }

    public class ConvertedValuesTptRoot
    {
        public int Id { get; set; }
        public ConvertedEnum EnumAsString { get; set; }
    }

    public class ConvertedValuesTptLeaf : ConvertedValuesTptRoot
    {
        public decimal DecimalAsString { get; set; }
    }

    public class ConvertedValuesTpcRoot
    {
        public int Id { get; set; }
        public ConvertedEnum EnumAsString { get; set; }
    }

    public class ConvertedValuesTpcLeaf : ConvertedValuesTpcRoot
    {
        public decimal DecimalAsString { get; set; }
    }

    public class ConvertedValuesTpcKeyRoot
    {
        public decimal Key { get; set; }
        public int Group { get; set; }
    }

    public class ConvertedValuesTpcKeyLeaf : ConvertedValuesTpcKeyRoot;

    public class ConvertedValuesOwner
    {
        public int Id { get; set; }
        public ConvertedValuesRank Rank { get; set; }
        public ConvertedValuesOwned Owned { get; set; }
        public List<ConvertedValuesOwned> OwnedItems { get; set; }
    }

    public class ConvertedValuesOwned
    {
        public ConvertedEnum EnumAsString { get; set; }
        public decimal DecimalAsString { get; set; }
    }

    // A type with an order that is its own: it has the operators, and no IComparable for anything else to order it by.
    public sealed class ConvertedValuesRank
    {
        public static readonly ConvertedValuesRank Low = new("Low", 1);
        public static readonly ConvertedValuesRank High = new("High", 2);

        private readonly int _value;

        private ConvertedValuesRank(string name, int value)
        {
            Name = name;
            _value = value;
        }

        public string Name { get; }

        public static ConvertedValuesRank FromName(string name)
            => name == "Low" ? Low : High;

        public static bool operator >(ConvertedValuesRank left, ConvertedValuesRank right)
            => left._value > right._value;

        public static bool operator <(ConvertedValuesRank left, ConvertedValuesRank right)
            => left._value < right._value;
    }

    public class ConvertedValuesTagged
    {
        public int Id { get; set; }
        public ConvertedValuesTag Tag { get; set; }
        public ConvertedValuesTag OtherTag { get; set; }
    }

    public class ConvertedValuesTag(string text)
    {
        public string Text { get; } = text;

        // Mapped to a database function. It is not the comparison of two tags that its name and parameters suggest.
        public static int Compare(ConvertedValuesTag first, ConvertedValuesTag second)
            => throw new InvalidOperationException();
    }

    public class ConvertedValuesTagConverter() : ValueConverter<ConvertedValuesTag, string>(
        v => v.Text,
        v => new ConvertedValuesTag(v),
        mappingHints: null,
        new ProviderValueSemantics(preservesEquality: true, preservesOrder: false));

    public class ConvertedValuesDetails
    {
        public ConvertedEnum Status { get; set; }
        public decimal Amount { get; set; }
    }

    public class ConvertedValuesData : ISetSource
    {
        public IReadOnlyList<ConvertedValuesEntity> Entities { get; } =
        [
            Create(1, 1, ConvertedEnum.Zulu, null, ConvertedEnum.Alpha, ConvertedEnum.Zulu, 9, 10.00m, true, 2021),
            Create(2, 1, ConvertedEnum.Alpha, ConvertedEnum.Bravo, ConvertedEnum.Alpha, ConvertedEnum.Mike, 10, 9m, false, 2022),
            Create(3, 1, ConvertedEnum.Mike, ConvertedEnum.Zulu, ConvertedEnum.Bravo, ConvertedEnum.Alpha, 100, 2.125m, true, 2023),
            Create(4, 2, ConvertedEnum.Bravo, null, ConvertedEnum.Zulu, ConvertedEnum.Bravo, -5, 12345678901234567890.5m, false, 1999),
            Create(5, 2, ConvertedEnum.Alpha, ConvertedEnum.Mike, ConvertedEnum.Mike, ConvertedEnum.Bravo, 256, -3m, false, 2090),
            Create(6, 2, ConvertedEnum.Mike, null, ConvertedEnum.Mike, ConvertedEnum.Zulu, 7, 10.0m, true, 987)
        ];

        public IReadOnlyList<ConvertedValuesChild> Children { get; }

        // The first two decimals differ after the scale of the property. The dates have no fraction of a second, or one of few
        // digits, and each of the other columns holds the same instant where its type can.
        public IReadOnlyList<ConvertedValuesEdge> Edges { get; } =
        [
            CreateEdge(1, 1.000001m, new DateTime(2020, 1, 2, 3, 4, 0), unconvertedOffset: 0),
            CreateEdge(2, 1.000002m, new DateTime(2020, 1, 2, 3, 4, 5).AddTicks(5_000_000), unconvertedOffset: 0),
            CreateEdge(3, 1m, new DateTime(2020, 1, 2, 3, 4, 5), unconvertedOffset: 1),
            CreateEdge(4, 2m, new DateTime(2020, 1, 2, 3, 4, 5).AddTicks(2_500_000), unconvertedOffset: 0)
        ];

        // In each hierarchy the names are not in the order of the values, and two of the decimals are one number written twice.
        public IReadOnlyList<ConvertedValuesTphRoot> TphRoots { get; } =
        [
            new() { Id = 1, EnumAsString = ConvertedEnum.Zulu },
            new() { Id = 2, EnumAsString = ConvertedEnum.Bravo },
            new ConvertedValuesTphLeaf { Id = 3, EnumAsString = ConvertedEnum.Alpha, DecimalAsString = 10.00m },
            new ConvertedValuesTphLeaf { Id = 4, EnumAsString = ConvertedEnum.Mike, DecimalAsString = 10.0m },
            new ConvertedValuesTphLeaf { Id = 5, EnumAsString = ConvertedEnum.Zulu, DecimalAsString = 9m }
        ];

        public IReadOnlyList<ConvertedValuesTptRoot> TptRoots { get; } =
        [
            new() { Id = 1, EnumAsString = ConvertedEnum.Zulu },
            new() { Id = 2, EnumAsString = ConvertedEnum.Bravo },
            new ConvertedValuesTptLeaf { Id = 3, EnumAsString = ConvertedEnum.Alpha, DecimalAsString = 10.00m },
            new ConvertedValuesTptLeaf { Id = 4, EnumAsString = ConvertedEnum.Mike, DecimalAsString = 10.0m },
            new ConvertedValuesTptLeaf { Id = 5, EnumAsString = ConvertedEnum.Zulu, DecimalAsString = 9m }
        ];

        public IReadOnlyList<ConvertedValuesTpcRoot> TpcRoots { get; } =
        [
            new() { Id = 1, EnumAsString = ConvertedEnum.Zulu },
            new() { Id = 2, EnumAsString = ConvertedEnum.Bravo },
            new ConvertedValuesTpcLeaf { Id = 3, EnumAsString = ConvertedEnum.Alpha, DecimalAsString = 10.00m },
            new ConvertedValuesTpcLeaf { Id = 4, EnumAsString = ConvertedEnum.Mike, DecimalAsString = 10.0m },
            new ConvertedValuesTpcLeaf { Id = 5, EnumAsString = ConvertedEnum.Zulu, DecimalAsString = 9m }
        ];

        public IReadOnlyList<ConvertedValuesTpcKeyRoot> TpcKeyRoots { get; } =
        [
            new() { Key = 1.5m, Group = 1 },
            new ConvertedValuesTpcKeyLeaf { Key = 2.5m, Group = 2 },
            new ConvertedValuesTpcKeyLeaf { Key = 10.5m, Group = 3 }
        ];

        public IReadOnlyList<ConvertedValuesOwner> Owners { get; } =
        [
            CreateOwner(1, ConvertedValuesRank.Low, ConvertedEnum.Zulu, 10.00m),
            CreateOwner(2, ConvertedValuesRank.High, ConvertedEnum.Bravo, 10.0m),
            CreateOwner(3, ConvertedValuesRank.High, ConvertedEnum.Alpha, 9m),
            CreateOwner(4, ConvertedValuesRank.Low, ConvertedEnum.Mike, 100m)
        ];

        private static ConvertedValuesOwner CreateOwner(int id, ConvertedValuesRank rank, ConvertedEnum enumValue, decimal decimalValue)
            => new()
            {
                Id = id,
                Rank = rank,
                Owned = new ConvertedValuesOwned { EnumAsString = enumValue, DecimalAsString = decimalValue },
                OwnedItems =
                [
                    new ConvertedValuesOwned { EnumAsString = enumValue, DecimalAsString = decimalValue },
                    new ConvertedValuesOwned { EnumAsString = ConvertedEnum.Alpha, DecimalAsString = id * 3 }
                ]
            };

        private static ConvertedValuesEdge CreateEdge(int id, decimal decimalValue, DateTime dateTime, int unconvertedOffset)
            => new()
            {
                Id = id,
                DecimalAsString = decimalValue,
                DateTimeAsTicks = dateTime,
                UnconvertedDateTime = dateTime.AddTicks(unconvertedOffset),
                MillisecondDateTime = dateTime,
                MinuteDateTime = new DateTime(2020, 1, 2, 3, 4, 0),
                CoarseDateTime = dateTime
            };

        public ConvertedValuesData()
        {
            // The parents are ones that no test deletes.
            var children = new List<ConvertedValuesChild>();
            foreach (var (id, parentId) in new[] { (1, 1), (2, 1), (3, 2), (4, 5), (5, 5), (6, 5) })
            {
                var parent = Entities[parentId - 1];
                var child = new ConvertedValuesChild
                {
                    Id = id,
                    ParentKey = parent.DecimalKeyAsString,
                    UnconvertedParentKey = parent.DecimalKeyAsString,
                    Parent = parent
                };
                parent.Children.Add(child);
                children.Add(child);
            }

            Children = children;
        }

        public IQueryable<TEntity> Set<TEntity>()
            where TEntity : class
            => typeof(TEntity) == typeof(ConvertedValuesEntity)
                ? (IQueryable<TEntity>)Entities.AsQueryable()
                : typeof(TEntity) == typeof(ConvertedValuesChild)
                    ? (IQueryable<TEntity>)Children.AsQueryable()
                    : typeof(TEntity) == typeof(ConvertedValuesEdge)
                        ? (IQueryable<TEntity>)Edges.AsQueryable()
                        : typeof(TEntity) == typeof(ConvertedValuesTphRoot)
                            ? (IQueryable<TEntity>)TphRoots.AsQueryable()
                            : typeof(TEntity) == typeof(ConvertedValuesTptRoot)
                                ? (IQueryable<TEntity>)TptRoots.AsQueryable()
                                : typeof(TEntity) == typeof(ConvertedValuesTpcRoot)
                                    ? (IQueryable<TEntity>)TpcRoots.AsQueryable()
                                    : typeof(TEntity) == typeof(ConvertedValuesTpcKeyRoot)
                                        ? (IQueryable<TEntity>)TpcKeyRoots.AsQueryable()
                                    : typeof(TEntity) == typeof(ConvertedValuesOwner)
                                        ? (IQueryable<TEntity>)Owners.AsQueryable()
                        : throw new InvalidOperationException("Invalid entity type: " + typeof(TEntity));

        public static ConvertedValuesEntity Create(
            int id,
            int group,
            ConvertedEnum enumValue,
            ConvertedEnum? nullableEnumValue,
            ConvertedEnum otherEnumValue,
            ConvertedEnum unconvertedEnumValue,
            int intValue,
            decimal decimalValue,
            bool boolValue,
            int year)
            => new()
            {
                Id = id,
                Group = group,
                EnumAsString = enumValue,
                NullableEnumAsString = nullableEnumValue,
                OtherEnumAsString = otherEnumValue,
                EnumAsNonUnicodeString = enumValue,

                // 5 and 30 have no name and are stored as the text of the number.
                EnumWithUnnamedValuesAsString = id == 2 ? (ConvertedEnum)5 : id == 5 ? (ConvertedEnum)30 : enumValue,
                UnconvertedEnum = unconvertedEnumValue,
                AliasedEnumAsString = (AliasedEnum)(id % 3 + 1),
                FlagsEnumAsString = (FlagsEnum)(id % 4),
                SecondEnumAsString = (SecondEnum)(id % 3),
                ByteEnumAsString = id % 2 == 0 ? ByteEnum.High : ByteEnum.Low,
                UlongEnumAsString = id % 3 == 0 ? UlongEnum.Zebra : id % 3 == 1 ? UlongEnum.Apple : UlongEnum.Mango,
                // Numbers as text, of which 10 is before 2.
                EnumWithNoNamesAsString = (EnumWithNoNames)(id == 6 ? 10 : id % 3),
                AddressAsBytes = IPAddress.Parse($"10.0.{id % 3}.{9 - id}"),
                // The bytes of the last one are before those of the others, and the Guid is after them.
                GuidAsBytes = new Guid(id == 6 ? 256 : id, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
                GuidAsString = new Guid(id == 6 ? 256 : id, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
                DateOnlyAsString = new DateOnly(2030 - id, 1 + id, 1),
                DateTimeOffsetAsBinary = new DateTimeOffset(2020, 1, 1 + id % 3, 12, 0, 0, TimeSpan.FromHours(id)),
                BoolAsSevenAndThree = id % 2 == 0,
                // The last one is before the others as text.
                LongAsString = id == 6 ? 10_000_000_000L : id * 3,
                EnumAsLong = enumValue,
                TimeOnlyAsTicks = new TimeOnly(12 - id, 30),
                UndeclaredIntAsString = intValue,
                Level = id % 2 + 1,
                OtherLevel = id % 3 == 0 ? 1 : 2,
                DecimalAsStringPrecisionOnly = decimalValue,
                IntAsLong = intValue,
                DoubleAsString = id switch { 1 => 9, 2 => 10, 3 => 1e300, 4 => -5.5, 5 => -0.0, _ => 100 },
                BoolAsYN = boolValue,
                BoolAsNeinJa = boolValue,
                TimeSpanAsTicks = TimeSpan.FromMinutes(id),
                UnconvertedTimeSpan = TimeSpan.FromMinutes(7 - id),
                NullableBoolAsInt = id % 3 == 0 ? null : boolValue,
                PrefixedText = "T" + id,
                OtherPrefixedText = "T" + id % 2,
                PlainText = "T" + id,
                AmountAsCents = id == 1 ? 0.30m : id * 1.25m,
                IntAsString = intValue,
                DecimalAsString = decimalValue,
                NullableDecimalAsString = id is 2 or 4 ? null : decimalValue,
                DecimalAsStringWithoutPrecision = decimalValue,
                OtherDecimalAsString = id % 2 == 0 ? decimalValue + 0.000m : decimalValue + 1,
                // The last key is before the others as text.
                DecimalKeyAsString = id == 6 ? 10.5m : id + 0.5m,
                DecimalWithoutFormat = decimalValue,
                BoolAsString = boolValue,

                // The offsets put the instants in a different order from the text.
                DateTimeOffsetAsString = id switch
                {
                    1 => new DateTimeOffset(2020, 1, 1, 12, 0, 0, TimeSpan.Zero),
                    2 => new DateTimeOffset(2020, 1, 1, 13, 0, 0, TimeSpan.FromHours(5)),
                    3 => new DateTimeOffset(2020, 1, 1, 11, 0, 0, TimeSpan.FromHours(-3)),
                    4 => new DateTimeOffset(2020, 1, 1, 12, 30, 0, TimeSpan.Zero),
                    5 => new DateTimeOffset(2020, 1, 1, 10, 0, 0, TimeSpan.FromHours(-8)),
                    // The instant of the first row at another offset.
                    _ => new DateTimeOffset(2020, 1, 1, 13, 0, 0, TimeSpan.FromHours(1))
                },
                DateTimeAsTicks = new DateTime(year, 3, 4, 5, 6, 7).AddTicks(id * 1234567),
                DateTimeAsBinary = new DateTime(year, 3, 4, 5, 6, 7),
                UnconvertedDateTime = new DateTime(year, 3, 4, 5, 6, 7).AddTicks(id * 1234567 + (id % 3 == 0 ? 0 : id % 3 == 1 ? 1 : -1)),
                // The last address is before the third as text, and after it as an address.
                Address = IPAddress.Parse(id == 6 ? "10.0.0.10" : $"10.0.{id % 3}.{9 - id}"),
                AddressWithPlainConverter = IPAddress.Parse($"10.0.{id % 3}.{9 - id}"),
                Details = new ConvertedValuesDetails { Status = enumValue, Amount = decimalValue },
                JsonDetails = new ConvertedValuesDetails { Status = enumValue, Amount = decimalValue },
                JsonItems =
                [
                    new ConvertedValuesDetails { Status = enumValue, Amount = decimalValue },
                    new ConvertedValuesDetails { Status = otherEnumValue, Amount = intValue }
                ]
            };
    }
}
