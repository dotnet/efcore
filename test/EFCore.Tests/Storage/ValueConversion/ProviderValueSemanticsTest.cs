// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.Net;
using System.Net.NetworkInformation;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion.Internal;

namespace Microsoft.EntityFrameworkCore.Storage.ValueConversion;

public class ProviderValueSemanticsTest
{
    private enum Fruit
    {
        Pear = 0,
        Apple = 1,
        Fig = 2,
        Banana = 10
    }

    [Flags]
    private enum Toppings
    {
        None = 0,
        Nuts = 1,
        Sauce = 2
    }

    private enum Distance : ulong
    {
        Near = 0,
        Far = 10,
        Beyond = (ulong)long.MaxValue + 1,
        Edge = ulong.MaxValue
    }

    private static readonly DateTime[] DateTimes =
    [
        new(2020, 1, 2, 3, 4, 5, DateTimeKind.Utc),
        new(2020, 1, 2, 3, 4, 5, DateTimeKind.Unspecified),
        new(2020, 1, 2, 3, 4, 5, 600, DateTimeKind.Utc),
        new DateTime(2020, 1, 2, 3, 4, 5, 600, DateTimeKind.Utc).AddTicks(1),
        new(1999, 12, 31, 23, 59, 59, DateTimeKind.Local),
        new(9, 10, 11, 0, 0, 0, DateTimeKind.Utc)
    ];

    private static readonly DateTimeOffset[] DateTimeOffsets =
    [
        new(2020, 1, 2, 3, 4, 5, TimeSpan.Zero),
        new(2020, 1, 2, 5, 4, 5, TimeSpan.FromHours(2)),
        new(2020, 1, 2, 1, 4, 5, TimeSpan.FromHours(-3)),
        new DateTimeOffset(2020, 1, 2, 3, 4, 5, TimeSpan.Zero).AddTicks(1),
        new(1999, 12, 31, 23, 59, 59, TimeSpan.FromHours(14))
    ];

    private static readonly DateTime[] DateTimesWithoutEqualInstants =
    [
        new(2020, 1, 2, 3, 4, 5, DateTimeKind.Utc),
        new(2020, 1, 2, 3, 4, 5, 600, DateTimeKind.Utc),
        new(1999, 12, 31, 23, 59, 59, DateTimeKind.Utc),
        new(9, 10, 11, 0, 0, 0, DateTimeKind.Utc),
        new(2021, 1, 1, 0, 0, 0, DateTimeKind.Unspecified)
    ];

    private static readonly DateTimeOffset[] DateTimeOffsetsWithoutEqualInstants =
    [
        new(2020, 1, 2, 3, 4, 5, TimeSpan.FromHours(2)),
        new(1999, 12, 31, 23, 59, 59, TimeSpan.FromHours(2)),
        new(9, 10, 11, 0, 0, 0, TimeSpan.FromHours(2)),
        new(3000, 10, 11, 0, 0, 0, TimeSpan.FromHours(2)),
        new(2020, 1, 2, 2, 0, 0, TimeSpan.Zero)
    ];

    private static readonly TimeSpan[] TimeSpans =
    [
        TimeSpan.Zero, TimeSpan.FromHours(23), TimeSpan.FromDays(1), TimeSpan.FromDays(10.5), TimeSpan.FromHours(-2), TimeSpan.FromTicks(1)
    ];

    private static readonly Guid[] Guids =
    [
        Guid.Empty,
        new("01020304-0506-0708-090a-0b0c0d0e0f10"),
        new("10020304-0506-0708-090a-0b0c0d0e0f01"),
        new("00000001-ff00-0000-0000-000000000000"),
        new("ff000000-0000-0001-0000-000000000000"),
        new("abcdef01-0000-0000-ff00-000000000000")
    ];

    public static readonly TheoryData<ValueConverter, IEnumerable> Converters = new()
    {
        { new BoolToZeroOneConverter<int>(), new[] { false, true } },
        { new BoolToStringConverter("N", "Y"), new[] { false, true } },
        { new BoolToStringConverter("Off", "Active"), new[] { false, true } },
        // The values differ by case only.
        { new BoolToStringConverter("y", "Y"), new[] { false, true } },
        { new BoolToTwoValuesConverter<int>(7, 3), new[] { false, true } },
        { new EnumToNumberConverter<Fruit, long>(), Enum.GetValues<Fruit>() },
        { new EnumToNumberConverter<Distance, ulong>(), Enum.GetValues<Distance>() },
        { new EnumToNumberConverter<Distance, decimal>(), Enum.GetValues<Distance>() },
        { new EnumToStringConverter<Distance>(), Enum.GetValues<Distance>() },
        { new EnumToStringConverter<Fruit>(), Enum.GetValues<Fruit>() },
        { new EnumToStringConverter<Toppings>(), new[] { Toppings.None, Toppings.Nuts, Toppings.Sauce, Toppings.Nuts | Toppings.Sauce } },
        { new CastingConverter<int, long>(), new[] { int.MinValue, -1, 0, 9, 10, int.MaxValue } },
        { new CastingConverter<int, double>(), new[] { int.MinValue, -1, 0, 9, 10, int.MaxValue } },
        { new CastingConverter<float, double>(), new[] { float.MinValue, -1.5f, 0f, 0.1f, float.MaxValue } },
        { new CastingConverter<long, decimal>(), new[] { long.MinValue, -1, 0, 9, 10, long.MaxValue } },
        { new CastingConverter<uint, long>(), new[] { 0u, 9u, 10u, (uint)int.MaxValue + 1, uint.MaxValue } },
        { new CastingConverter<ulong, decimal>(), new[] { 0ul, 9ul, 10ul, (ulong)long.MaxValue + 1, ulong.MaxValue } },
        { new NumberToStringConverter<int>(), new[] { int.MinValue, -10, -9, 0, 9, 10, 100, int.MaxValue } },
        { new NumberToStringConverter<ulong>(), new[] { 0ul, 9ul, 10ul, ulong.MaxValue } },
        { new NumberToStringConverter<decimal>(), new[] { -3m, 0m, 1m, 1.0m, 1.00m, 9m, 10m } },
        { new NumberToStringConverter<double>(), new[] { -3.5, 0.0, 9, 10, 1e300 } },
        { new NumberToBytesConverter<byte>(), new byte[] { 0, 1, 127, 128, 255 } },
        { new NumberToBytesConverter<sbyte>(), new sbyte[] { sbyte.MinValue, -1, 0, 1, sbyte.MaxValue } },
        { new NumberToBytesConverter<char>(), new[] { '\0', 'A', 'a', '\u00ff', '\u0100', '\uffff' } },
        { new NumberToBytesConverter<short>(), new short[] { short.MinValue, -1, 0, 1, 255, 256, short.MaxValue } },
        { new NumberToBytesConverter<ushort>(), new ushort[] { 0, 1, 255, 256, ushort.MaxValue } },
        { new NumberToBytesConverter<uint>(), new[] { 0u, 1u, 255u, 256u, uint.MaxValue } },
        { new NumberToBytesConverter<ulong>(), new[] { 0ul, 1ul, 255ul, 256ul, ulong.MaxValue } },
        { new NumberToBytesConverter<int>(), new[] { int.MinValue, -1, 0, 1, 255, 256, int.MaxValue } },
        { new NumberToBytesConverter<long>(), new[] { long.MinValue, -1, 0, 1, 255, 256, long.MaxValue } },
        { new NumberToBytesConverter<double>(), new[] { -3.5, 0.0, 1, 2, 1e300 } },
        { new NumberToBytesConverter<decimal>(), new[] { -3m, 0m, 1m, 1.0m, 1.00m, 9m, 10m } },
        { new DateTimeToTicksConverter(), DateTimes },
        { new DateTimeToStringConverter(), DateTimes },
        { new DateTimeToBinaryConverter(), DateTimesWithoutEqualInstants },
        { new DateTimeOffsetToStringConverter(), DateTimeOffsets },
        { new DateTimeOffsetToBinaryConverter(), DateTimeOffsetsWithoutEqualInstants },
        { new DateTimeOffsetToBytesConverter(), DateTimeOffsetsWithoutEqualInstants },
        { new DateOnlyToStringConverter(), new[] { new DateOnly(9, 10, 11), new DateOnly(1999, 12, 31), new DateOnly(2020, 1, 2) } },
        {
            new TimeOnlyToStringConverter(),
            new[] { TimeOnly.MinValue, new TimeOnly(9, 0), new TimeOnly(10, 0, 0, 5), new TimeOnly(10, 0, 0, 50), TimeOnly.MaxValue }
        },
        { new TimeOnlyToTicksConverter(), new[] { TimeOnly.MinValue, new TimeOnly(9, 0), new TimeOnly(10, 0, 0, 5), TimeOnly.MaxValue } },
        { new TimeSpanToTicksConverter(), TimeSpans },
        { new TimeSpanToTicksConverter().ComposeWith(new NumberToBytesConverter<long>()), TimeSpans },
        { new GuidToStringConverter(), Guids },
        { new GuidToBytesConverter(), Guids },
        { new CharToStringConverter(), new[] { 'A', 'Z', 'a', 'z', '0', 'é', '￿' } },
        { new BytesToStringConverter(), new[] { Array.Empty<byte>(), [0], [1, 2], [255] } },
        { new IPAddressToStringConverter(), new[] { IPAddress.Loopback, IPAddress.Parse("10.0.0.9"), IPAddress.IPv6Loopback } },
        { new IPAddressToBytesConverter(), new[] { IPAddress.Loopback, IPAddress.Parse("10.0.0.9"), IPAddress.IPv6Loopback } },
        {
            new PhysicalAddressToStringConverter(),
            new[] { PhysicalAddress.Parse("001A2B3C4D5E"), PhysicalAddress.Parse("001A2B3C4D5F"), PhysicalAddress.Parse("FF1A2B3C4D5E") }
        },
        {
            new PhysicalAddressToBytesConverter(),
            new[] { PhysicalAddress.Parse("001A2B3C4D5E"), PhysicalAddress.Parse("001A2B3C4D5F"), PhysicalAddress.Parse("FF1A2B3C4D5E") }
        }
    };

    [Theory]
    [MemberData(nameof(Converters))]
    public void Claims_hold_for_sample_values(ValueConverter converter, IEnumerable sampleValues)
    {
        var semantics = converter.ProviderValueSemantics;
        Assert.NotNull(semantics);

        var values = sampleValues.Cast<object>().ToList();
        var equalityCounterexample = false;
        var orderCounterexample = false;
        var ordered = values[0] is IComparable;

        foreach (var left in values)
        {
            foreach (var right in values)
            {
                var providerLeft = converter.ConvertToProvider(left, null)!;
                var providerRight = converter.ConvertToProvider(right, null)!;
                var equalityAgrees = ModelEquals(left, right) == (CompareProvider(providerLeft, providerRight) == 0);
                var orderAgrees = !ordered
                    || Math.Sign(((IComparable)left).CompareTo(right)) == Math.Sign(CompareProvider(providerLeft, providerRight));

                Assert.True(equalityAgrees || !semantics.PreservesEquality, $"Equality of {left} and {right}.");
                Assert.True(orderAgrees || !semantics.PreservesOrder, $"Order of {left} and {right}.");

                equalityCounterexample |= !equalityAgrees;
                orderCounterexample |= !orderAgrees;
            }
        }

        // A claim that is weaker than it needs to be costs a conversion in every query, so each one has to be shown necessary.
        Assert.Equal(!semantics.PreservesEquality, equalityCounterexample);
        if (ordered)
        {
            Assert.Equal(!semantics.PreservesOrder, orderCounterexample);
        }
    }

    [Theory]
    [MemberData(nameof(Converters))]
    public void Value_map_matches_converter(ValueConverter converter, IEnumerable sampleValues)
    {
        if (converter.ProviderValueSemantics!.Format is not ProviderValueMapFormat table)
        {
            return;
        }

        foreach (var (provider, model) in table.Entries)
        {
            Assert.Equal(model, converter.ConvertFromProvider(provider, null));
        }

        foreach (var value in sampleValues)
        {
            Assert.Contains(table.Entries, e => Equals(e.Key, converter.ConvertToProvider(value, null)) && Equals(e.Value, value));
        }
    }

    [Fact]
    public void Value_map_says_how_other_values_are_read()
    {
        var enumTable = Assert.IsType<ProviderValueMapFormat>(new EnumToStringConverter<DayOfWeek>().ProviderValueSemantics!.Format);
        Assert.Same(ProviderValueFormat.InvariantText, enumTable.OtherValuesFormat);
        Assert.Null(enumTable.OtherValuesModelValue);
        Assert.Equal((DayOfWeek)42, new EnumToStringConverter<DayOfWeek>().ConvertFromProvider("42", null));

        var boolConverter = new BoolToTwoValuesConverter<string>("N", "Y");
        var boolTable = Assert.IsType<ProviderValueMapFormat>(boolConverter.ProviderValueSemantics!.Format);
        Assert.Null(boolTable.OtherValuesFormat);
        Assert.Equal(false, boolTable.OtherValuesModelValue);
        Assert.Equal(false, boolConverter.ConvertFromProvider("Yes", null));
    }

    [Fact]
    public void Bool_as_string_is_read_by_the_first_character_of_the_true_value()
    {
        var converter = new BoolToStringConverter("Off", "Active");

        var format = Assert.IsType<ProviderValueFirstCharacterFormat>(converter.ProviderValueSemantics!.Format);
        Assert.Equal('A', format.TrueCharacter);
        Assert.Equal(true, converter.ConvertFromProvider("act", null));
        Assert.Equal(false, converter.ConvertFromProvider("Inactive", null));
    }

    [Theory]
    [InlineData("%")]
    [InlineData("_")]
    [InlineData("")]
    public void Bool_as_string_has_a_value_map_when_the_true_value_does_not_start_with_a_letter_or_digit(string trueValue)
        => Assert.IsType<ProviderValueMapFormat>(new BoolToStringConverter("Off", trueValue).ProviderValueSemantics!.Format);

    [Theory]
    [MemberData(nameof(Converters))]
    public void Constructor_expression_keeps_semantics(ValueConverter converter, IEnumerable sampleValues)
    {
        var expected = converter.ProviderValueSemantics!;

        // The type mapping of a compiled model and the converter of a property leave out the mapping hints, not the semantics.
        AssertSemanticsKept(expected, converter.ConstructorExpression);
        AssertSemanticsKept(expected, converter.ConstructorExpressionWithoutMappingHints);

        // The copy that a compiled model makes for reading and writing JSON only converts values, so it describes nothing.
        Assert.Null(
            Expression.Lambda<Func<ValueConverter>>(converter.ConstructorExpressionForConversionOnly).Compile()()
                .ProviderValueSemantics);

        Assert.NotEmpty(sampleValues);
    }

    private static void AssertSemanticsKept(ProviderValueSemantics expected, Expression constructorExpression)
    {
        var actual = Expression.Lambda<Func<ValueConverter>>(constructorExpression).Compile()().ProviderValueSemantics;

        Assert.NotNull(actual);
        Assert.Equal(expected.PreservesEquality, actual.PreservesEquality);
        Assert.Equal(expected.PreservesOrder, actual.PreservesOrder);
        Assert.Equal(expected.Format?.GetType(), actual.Format?.GetType());
        Assert.Equal((expected.Format as ProviderValueMapFormat)?.Entries, (actual.Format as ProviderValueMapFormat)?.Entries);
        Assert.Same(
            (expected.Format as ProviderValueMapFormat)?.OtherValuesFormat,
            (actual.Format as ProviderValueMapFormat)?.OtherValuesFormat);
        Assert.Equal(
            (expected.Format as ProviderValueMapFormat)?.OtherValuesModelValue,
            (actual.Format as ProviderValueMapFormat)?.OtherValuesModelValue);
        Assert.Equal(
            (expected.Format as ProviderValueFirstCharacterFormat)?.TrueCharacter,
            (actual.Format as ProviderValueFirstCharacterFormat)?.TrueCharacter);
    }

    [Fact]
    public void Equality_is_claimed_for_binary_date_converters_although_kind_and_offset_are_stored()
    {
        // An accepted miss: the claim keeps equality on these converters translating as it always has.
        var dateTimeConverter = new DateTimeToBinaryConverter();
        Assert.True(dateTimeConverter.ProviderValueSemantics!.PreservesEquality);
        Assert.Equal(DateTimes[0], DateTimes[1]);
        Assert.NotEqual(dateTimeConverter.ConvertToProvider(DateTimes[0], null), dateTimeConverter.ConvertToProvider(DateTimes[1], null));

        var binaryConverter = new DateTimeOffsetToBinaryConverter();
        Assert.True(binaryConverter.ProviderValueSemantics!.PreservesEquality);
        Assert.Equal(DateTimeOffsets[0], DateTimeOffsets[1]);
        Assert.NotEqual(binaryConverter.ConvertToProvider(DateTimeOffsets[0], null), binaryConverter.ConvertToProvider(DateTimeOffsets[1], null));

        var bytesConverter = new DateTimeOffsetToBytesConverter();
        Assert.True(bytesConverter.ProviderValueSemantics!.PreservesEquality);
        Assert.NotEqual(bytesConverter.ConvertToProvider(DateTimeOffsets[0], null), bytesConverter.ConvertToProvider(DateTimeOffsets[1], null));
    }

    [Fact]
    public void Flags_enum_as_string_has_no_value_map()
        => Assert.Null(new EnumToStringConverter<Toppings>().ProviderValueSemantics!.Format);

    [Fact]
    public void Nothing_is_claimed_for_a_cast_that_can_lose_values()
    {
        Assert.Null(new CastingConverter<long, int>().ProviderValueSemantics);
        Assert.Null(new CastingConverter<decimal, double>().ProviderValueSemantics);
        Assert.Null(new CastingConverter<ulong, long>().ProviderValueSemantics);
        Assert.Null(new CastingConverter<long, double>().ProviderValueSemantics);
        Assert.Null(new EnumToNumberConverter<Fruit, byte>().ProviderValueSemantics);
    }

    [Fact]
    public void Value_map_has_every_name_of_an_enum_value_with_two_names()
    {
        var table = Assert.IsType<ProviderValueMapFormat>(new EnumToStringConverter<Aliased>().ProviderValueSemantics!.Format);

        Assert.Equal(
            [
                new KeyValuePair<object, object>("First", Aliased.First),
                new KeyValuePair<object, object>("Alias", Aliased.First),
                new KeyValuePair<object, object>("Second", Aliased.Second)
            ],
            table.Entries.OrderBy(e => (int)(Aliased)e.Value));
    }

    [Fact]
    public void Equality_of_floating_point_numbers_leaves_the_sign_of_zero_out_of_account()
    {
        ValueConverter[] converters =
        [
            new NumberToStringConverter<double>(), new NumberToStringConverter<float>(),
            new NumberToBytesConverter<double>(), new NumberToBytesConverter<float>()
        ];

        Assert.All(converters, c => Assert.True(c.ProviderValueSemantics!.PreservesEquality));
        Assert.Equal("-0", new NumberToStringConverter<double>().ConvertToProvider(-0.0, null));
    }

    [Fact]
    public void Value_map_cannot_have_one_provider_value_twice()
        => Assert.StartsWith(
            CoreStrings.ProviderValueMapDuplicateProviderValue("A"),
            Assert.Throws<ArgumentException>(
                () => new ProviderValueMapFormat(
                    [new KeyValuePair<object, object>("A", 1), new KeyValuePair<object, object>("A", 2)])).Message);

    [Fact]
    public void Value_map_cannot_read_other_values_in_two_ways()
        => Assert.StartsWith(
            CoreStrings.ProviderValueMapOtherValuesAmbiguous,
            Assert.Throws<ArgumentException>(
                () => new ProviderValueMapFormat(
                    [new KeyValuePair<object, object>("A", 1)], ProviderValueFormat.InvariantText, otherValuesModelValue: 0)).Message);

    [Fact]
    public void Value_map_must_have_values_of_the_types_that_the_converter_converts()
    {
        Assert.StartsWith(
            CoreStrings.ProviderValueMapWrongType("Low", 1L, "string", "int"),
            Assert.Throws<ArgumentException>(
                () => new ValueConverter<int, string>(
                    v => v == 1 ? "Low" : "High",
                    v => v == "Low" ? 1 : 2,
                    mappingHints: null,
                    new ProviderValueSemantics(
                        preservesEquality: true,
                        preservesOrder: false,
                        new ProviderValueMapFormat([new KeyValuePair<object, object>("Low", 1L)])))).Message);

        Assert.StartsWith(
            CoreStrings.ProviderValueMapWrongType(1, 1, "string", "int"),
            Assert.Throws<ArgumentException>(
                () => new ValueConverter<int, string>(
                    v => v == 1 ? "Low" : "High",
                    v => v == "Low" ? 1 : 2,
                    mappingHints: null,
                    new ProviderValueSemantics(
                        preservesEquality: true,
                        preservesOrder: false,
                        new ProviderValueMapFormat([new KeyValuePair<object, object>(1, 1)])))).Message);
    }

    [Fact]
    public void Value_map_must_give_other_values_a_model_value_of_the_type_that_the_converter_converts()
        => Assert.StartsWith(
            CoreStrings.ProviderValueMapWrongOtherValuesType("Other", "int"),
            Assert.Throws<ArgumentException>(
                () => new ValueConverter<int, string>(
                    v => v == 1 ? "Low" : "High",
                    v => v == "Low" ? 1 : 2,
                    mappingHints: null,
                    new ProviderValueSemantics(
                        preservesEquality: true,
                        preservesOrder: false,
                        new ProviderValueMapFormat(
                            [new KeyValuePair<object, object>("Low", 1)], otherValuesModelValue: "Other")))).Message);

    [Fact]
    public void Value_map_of_a_nullable_model_type_has_values_of_the_underlying_type()
        => Assert.NotNull(
            new ValueConverter<int?, string>(
                v => v == 1 ? "Low" : "High",
                v => v == "Low" ? 1 : 2,
                mappingHints: null,
                new ProviderValueSemantics(
                    preservesEquality: true,
                    preservesOrder: false,
                    new ProviderValueMapFormat([new KeyValuePair<object, object>("Low", 1)]))).ProviderValueSemantics);

    private enum Aliased
    {
        First = 1,
        Alias = 1,
        Second = 2
    }

    [Fact]
    public void Nothing_is_claimed_by_a_converter_that_says_nothing()
    {
        Assert.Null(new ValueConverter<int, string>(v => v.ToString(), v => int.Parse(v)).ProviderValueSemantics);
        Assert.Null(new TimeSpanToStringConverter().ProviderValueSemantics);
        Assert.Null(new UriToStringConverter().ProviderValueSemantics);
        Assert.Null(new StringToNumberConverter<int>().ProviderValueSemantics);
    }

    [Fact]
    public void Composed_converter_claims_only_what_both_parts_do()
    {
        var composed = new EnumToNumberConverter<Fruit, int>().ComposeWith(new NumberToStringConverter<int>())!.ProviderValueSemantics;

        Assert.NotNull(composed);
        Assert.True(composed.PreservesEquality);
        Assert.False(composed.PreservesOrder);
        Assert.Null(composed.Format);

        Assert.Null(
            new EnumToNumberConverter<Fruit, int>()
                .ComposeWith(new ValueConverter<int, string>(v => v.ToString(), v => int.Parse(v)))!.ProviderValueSemantics);
    }

    private static bool ModelEquals(object left, object right)
        => left is byte[] leftBytes ? leftBytes.SequenceEqual((byte[])right) : Equals(left, right);

    private static int CompareProvider(object left, object right)
        => (left, right) switch
        {
            (string l, string r) => string.CompareOrdinal(l, r),
            (byte[] l, byte[] r) => l.AsSpan().SequenceCompareTo(r),
            _ => ((IComparable)left).CompareTo(right)
        };
}
