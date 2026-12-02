// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Storage.ValueConversion;

public class EnumToNumberConverterTest
{
    private static readonly ValueConverter<Beatles, int> _enumToNumber
        = new EnumToNumberConverter<Beatles, int>();

    [Fact]
    public void Can_convert_enums_to_numbers()
    {
        var converter = _enumToNumber.ConvertToProviderExpression.Compile().WithoutContext();

        Assert.Equal(7, converter(Beatles.John));
        Assert.Equal(4, converter(Beatles.Paul));
        Assert.Equal(1, converter(Beatles.George));
        Assert.Equal(-1, converter(Beatles.Ringo));
        Assert.Equal(77, converter((Beatles)77));
        Assert.Equal(0, converter(default));
    }

    [Fact]
    public void Can_convert_enums_to_numbers_object()
    {
        var converter = _enumToNumber.ConvertToProvider.WithoutContext();

        Assert.Equal(7, converter(Beatles.John));
        Assert.Equal(4, converter(Beatles.Paul));
        Assert.Equal(1, converter(Beatles.George));
        Assert.Equal(-1, converter(Beatles.Ringo));
        Assert.Equal(77, converter((Beatles)77));
        Assert.Equal(0, converter(default(Beatles)));
        Assert.Null(converter(null));
    }

    [Fact]
    public void Can_convert_numbers_to_enums()
    {
        var converter = _enumToNumber.ConvertFromProviderExpression.Compile().WithoutContext();

        Assert.Equal(Beatles.John, converter(7));
        Assert.Equal(Beatles.Paul, converter(4));
        Assert.Equal(Beatles.George, converter(1));
        Assert.Equal(Beatles.Ringo, converter(-1));
        Assert.Equal((Beatles)77, converter(77));
        Assert.Equal(default, converter(0));
    }

    [Fact]
    public void Can_convert_numbers_to_enums_object()
    {
        var converter = _enumToNumber.ConvertFromProvider.WithoutContext();

        Assert.Equal(Beatles.John, converter(7));
        Assert.Equal(Beatles.Paul, converter(4));
        Assert.Equal(Beatles.George, converter(1));
        Assert.Equal(Beatles.Ringo, converter(-1));
        Assert.Equal((Beatles)77, converter(77));
        Assert.Equal(default(Beatles), converter(0));
        Assert.Null(converter(null));
    }

    [Fact]
    public void Ordering_preserved_for_enums_to_numbers()
        => ValueConverterTest.OrderingTest(_enumToNumber, Beatles.Ringo, Beatles.George, Beatles.Paul, Beatles.John);

    private static readonly ValueConverter<Beatles, double> _enumToDouble
        = new EnumToNumberConverter<Beatles, double>();

    [Fact]
    public void Can_convert_enums_to_doubles()
    {
        var converter = _enumToDouble.ConvertToProviderExpression.Compile().WithoutContext();

        Assert.Equal(7, converter(Beatles.John));
        Assert.Equal(4, converter(Beatles.Paul));
        Assert.Equal(1, converter(Beatles.George));
        Assert.Equal(-1, converter(Beatles.Ringo));
        Assert.Equal(77, converter((Beatles)77));
        Assert.Equal(0, converter(default));
    }

    [Fact]
    public void Can_convert_doubles_to_enums()
    {
        var converter = _enumToDouble.ConvertFromProviderExpression.Compile().WithoutContext();

        Assert.Equal(Beatles.John, converter(7));
        Assert.Equal(Beatles.Paul, converter(4));
        Assert.Equal(Beatles.George, converter(1));
        Assert.Equal(Beatles.Ringo, converter(-1));
        Assert.Equal((Beatles)77, converter(77));
        Assert.Equal(default, converter(0));
    }

    private static readonly ValueConverter<Beatles, decimal> _enumToDecimal
        = new EnumToNumberConverter<Beatles, decimal>();

    [Fact]
    public void Can_convert_enums_to_decimals()
    {
        var converter = _enumToDecimal.ConvertToProviderExpression.Compile().WithoutContext();

        Assert.Equal(7, converter(Beatles.John));
        Assert.Equal(4, converter(Beatles.Paul));
        Assert.Equal(1, converter(Beatles.George));
        Assert.Equal(-1, converter(Beatles.Ringo));
        Assert.Equal(77, converter((Beatles)77));
        Assert.Equal(0, converter(default));
    }

    [Fact]
    public void Can_convert_decimals_to_enums()
    {
        var converter = _enumToDecimal.ConvertFromProviderExpression.Compile().WithoutContext();

        Assert.Equal(Beatles.John, converter(7));
        Assert.Equal(Beatles.Paul, converter(4));
        Assert.Equal(Beatles.George, converter(1));
        Assert.Equal(Beatles.Ringo, converter(-1));
        Assert.Equal((Beatles)77, converter(77));
        Assert.Equal(default, converter(0));
    }

    private static readonly ValueConverter<Planets, decimal> _unsignedEnumToDecimal
        = new EnumToNumberConverter<Planets, decimal>();

    [Fact]
    public void Can_convert_unsigned_enums_to_decimals()
    {
        var converter = _unsignedEnumToDecimal.ConvertToProviderExpression.Compile().WithoutContext();

        Assert.Equal(1m, converter(Planets.Mercury));
        Assert.Equal(9223372036854775808m, converter(Planets.Venus));
        Assert.Equal(18446744073709551615m, converter(Planets.Earth));
        Assert.Equal(0m, converter(default));
    }

    [Fact]
    public void Can_convert_decimals_to_unsigned_enums()
    {
        var converter = _unsignedEnumToDecimal.ConvertFromProviderExpression.Compile().WithoutContext();

        Assert.Equal(Planets.Mercury, converter(1m));
        Assert.Equal(Planets.Venus, converter(9223372036854775808m));
        Assert.Equal(Planets.Earth, converter(18446744073709551615m));
        Assert.Equal(default, converter(0m));
    }

    private static readonly ValueConverter<Beatles, float> _enumToFloat
        = new EnumToNumberConverter<Beatles, float>();

    [Fact]
    public void Can_convert_enums_to_floats()
    {
        var converter = _enumToFloat.ConvertToProviderExpression.Compile().WithoutContext();

        Assert.Equal(7, converter(Beatles.John));
        Assert.Equal(4, converter(Beatles.Paul));
        Assert.Equal(1, converter(Beatles.George));
        Assert.Equal(-1, converter(Beatles.Ringo));
        Assert.Equal(77, converter((Beatles)77));
        Assert.Equal(0, converter(default));
    }

    [Fact]
    public void Can_convert_floats_to_enums()
    {
        var converter = _enumToFloat.ConvertFromProviderExpression.Compile().WithoutContext();

        Assert.Equal(Beatles.John, converter(7));
        Assert.Equal(Beatles.Paul, converter(4));
        Assert.Equal(Beatles.George, converter(1));
        Assert.Equal(Beatles.Ringo, converter(-1));
        Assert.Equal((Beatles)77, converter(77));
        Assert.Equal(default, converter(0));
    }

    private static readonly ValueConverter<Beatles, byte> _enumToByte
        = new EnumToNumberConverter<Beatles, byte>();

    [Fact]
    public void Can_convert_enums_to_bytes()
    {
        var converter = _enumToByte.ConvertToProviderExpression.Compile().WithoutContext();

        Assert.Equal(7, converter(Beatles.John));
        Assert.Equal(4, converter(Beatles.Paul));
        Assert.Equal(1, converter(Beatles.George));
        Assert.Equal(77, converter((Beatles)77));
        Assert.Equal(0, converter(default));
    }

    [Fact]
    public void Can_convert_bytes_to_enums()
    {
        var converter = _enumToByte.ConvertFromProviderExpression.Compile().WithoutContext();

        Assert.Equal(Beatles.John, converter(7));
        Assert.Equal(Beatles.Paul, converter(4));
        Assert.Equal(Beatles.George, converter(1));
        Assert.Equal((Beatles)77, converter(77));
        Assert.Equal(default, converter(0));
    }

    private static readonly ValueConverter<Beatles, sbyte> _enumToSByte
        = new EnumToNumberConverter<Beatles, sbyte>();

    [Fact]
    public void Can_convert_enums_to_sbytes()
    {
        var converter = _enumToSByte.ConvertToProviderExpression.Compile().WithoutContext();

        Assert.Equal(7, converter(Beatles.John));
        Assert.Equal(4, converter(Beatles.Paul));
        Assert.Equal(1, converter(Beatles.George));
        Assert.Equal(-1, converter(Beatles.Ringo));
        Assert.Equal(77, converter((Beatles)77));
        Assert.Equal(0, converter(default));
    }

    [Fact]
    public void Can_convert_sbytes_to_enums()
    {
        var converter = _enumToSByte.ConvertFromProviderExpression.Compile().WithoutContext();

        Assert.Equal(Beatles.John, converter(7));
        Assert.Equal(Beatles.Paul, converter(4));
        Assert.Equal(Beatles.George, converter(1));
        Assert.Equal(Beatles.Ringo, converter(-1));
        Assert.Equal((Beatles)77, converter(77));
        Assert.Equal(default, converter(0));
    }

    private static readonly ValueConverter<Beatles, long> _enumToLong
        = new EnumToNumberConverter<Beatles, long>();

    [Fact]
    public void Can_convert_enums_to_longs()
    {
        var converter = _enumToLong.ConvertToProviderExpression.Compile().WithoutContext();

        Assert.Equal(7, converter(Beatles.John));
        Assert.Equal(4, converter(Beatles.Paul));
        Assert.Equal(1, converter(Beatles.George));
        Assert.Equal(-1, converter(Beatles.Ringo));
        Assert.Equal(77, converter((Beatles)77));
        Assert.Equal(0, converter(default));
    }

    [Fact]
    public void Can_convert_longs_to_enums()
    {
        var converter = _enumToLong.ConvertFromProviderExpression.Compile().WithoutContext();

        Assert.Equal(Beatles.John, converter(7));
        Assert.Equal(Beatles.Paul, converter(4));
        Assert.Equal(Beatles.George, converter(1));
        Assert.Equal(Beatles.Ringo, converter(-1));
        Assert.Equal((Beatles)77, converter(77));
        Assert.Equal(default, converter(0));
    }

    private static readonly ValueConverter<Beatles, ulong> _enumToULong
        = new EnumToNumberConverter<Beatles, ulong>();

    [Fact]
    public void Can_convert_enums_to_ulongs()
    {
        var converter = _enumToULong.ConvertToProviderExpression.Compile().WithoutContext();

        Assert.Equal((ulong)7, converter(Beatles.John));
        Assert.Equal((ulong)4, converter(Beatles.Paul));
        Assert.Equal((ulong)1, converter(Beatles.George));
        Assert.Equal((ulong)77, converter((Beatles)77));
        Assert.Equal((ulong)0, converter(default));
    }

    [Fact]
    public void Can_convert_ulongs_to_enums()
    {
        var converter = _enumToULong.ConvertFromProviderExpression.Compile().WithoutContext();

        Assert.Equal(Beatles.John, converter(7));
        Assert.Equal(Beatles.Paul, converter(4));
        Assert.Equal(Beatles.George, converter(1));
        Assert.Equal((Beatles)77, converter(77));
        Assert.Equal(default, converter(0));
    }

    private enum Beatles
    {
        John = 7,
        Paul = 4,
        George = 1,
        Ringo = -1
    }

    private enum Planets : ulong
    {
        Mercury = 1,
        Venus = 9223372036854775808,
        Earth = ulong.MaxValue
    }
}
