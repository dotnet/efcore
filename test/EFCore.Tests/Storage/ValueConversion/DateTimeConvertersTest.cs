// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Storage.ValueConversion.Internal;

namespace Microsoft.EntityFrameworkCore.Storage.ValueConversion;

public class DateTimeConvertersTest
{
    private static readonly DateTimeToTicksConverter _dateTimeToTicks = new();

    [Fact]
    public void Can_convert_DateTime_to_ticks()
    {
        var converter = _dateTimeToTicks.ConvertToProviderExpression.Compile().WithoutContext();

        Assert.Equal(622514598150000000, converter(new DateTime(1973, 9, 3, 0, 10, 15, DateTimeKind.Utc)));
        Assert.Equal(622514598150000000, converter(new DateTime(1973, 9, 3, 0, 10, 15)));
        Assert.Equal(0, converter(new DateTime()));
    }

    [Fact]
    public void Can_convert_ticks_to_DateTime()
    {
        var converter = _dateTimeToTicks.ConvertFromProviderExpression.Compile().WithoutContext();

        // Kind is not preserved, but value is ticks
        Assert.Equal(new DateTime(1973, 9, 3, 0, 10, 15, DateTimeKind.Unspecified), converter(622514598150000000));
        Assert.Equal(DateTimeKind.Unspecified, converter(622514598150000000).Kind);
        Assert.Equal(new DateTime(), converter(0));
    }

    [Fact]
    public void Can_convert_DateTime_to_ticks_object()
    {
        var converter = _dateTimeToTicks.ConvertToProvider.WithoutContext();

        Assert.Equal(622514598150000000, converter(new DateTime(1973, 9, 3, 0, 10, 15, DateTimeKind.Utc)));
        Assert.Equal(622514598150000000, converter(new DateTime(1973, 9, 3, 0, 10, 15)));
        Assert.Equal(0L, converter(new DateTime()));
        Assert.Null(converter(null));
    }

    [Fact]
    public void Can_convert_ticks_to_DateTime_object()
    {
        var converter = _dateTimeToTicks.ConvertFromProvider.WithoutContext();

        // Kind is not preserved, but value is ticks
        Assert.Equal(new DateTime(1973, 9, 3, 0, 10, 15, DateTimeKind.Unspecified), converter(622514598150000000));
        Assert.Equal(DateTimeKind.Unspecified, ((DateTime)converter(622514598150000000)!).Kind);
        Assert.Equal(new DateTime(), converter(0));
        Assert.Null(converter(null));
    }

    private static readonly DateTimeToBinaryConverter _dateTimeToBinary = new();

    [Fact]
    public void Can_convert_DateTime_to_binary()
    {
        var converter = _dateTimeToBinary.ConvertToProviderExpression.Compile().WithoutContext();

        Assert.Equal(5234200616577387904, converter(new DateTime(1973, 9, 3, 0, 10, 15, DateTimeKind.Utc)));
        Assert.Equal(622514598150000000, converter(new DateTime(1973, 9, 3, 0, 10, 15)));
        Assert.Equal(0, converter(new DateTime()));
    }

    [Fact]
    public void Can_convert_binary_to_DateTime()
    {
        var converter = _dateTimeToBinary.ConvertFromProviderExpression.Compile().WithoutContext();

        // Kind is preserved, but value is not ticks, however value is ticks if kind is unspecified
        Assert.Equal(new DateTime(1973, 9, 3, 0, 10, 15, DateTimeKind.Utc), converter(5234200616577387904));
        Assert.Equal(DateTimeKind.Utc, converter(5234200616577387904).Kind);
        Assert.Equal(new DateTime(1973, 9, 3, 0, 10, 15, DateTimeKind.Unspecified), converter(622514598150000000));
        Assert.Equal(DateTimeKind.Unspecified, converter(622514598150000000).Kind);
        Assert.Equal(new DateTime(), converter(0));
    }

    [Fact]
    public void Can_convert_DateTime_to_binary_object()
    {
        var converter = _dateTimeToBinary.ConvertToProvider.WithoutContext();

        Assert.Equal(5234200616577387904, converter(new DateTime(1973, 9, 3, 0, 10, 15, DateTimeKind.Utc)));
        Assert.Equal(622514598150000000, converter(new DateTime(1973, 9, 3, 0, 10, 15)));
        Assert.Equal(0L, converter(new DateTime()));
        Assert.Null(converter(null));
    }

    [Fact]
    public void Can_convert_binary_to_DateTime_object()
    {
        var converter = _dateTimeToBinary.ConvertFromProvider.WithoutContext();

        // Kind is preserved, but value is not ticks, however value is ticks if kind is unspecified
        Assert.Equal(new DateTime(1973, 9, 3, 0, 10, 15, DateTimeKind.Utc), converter(5234200616577387904));
        Assert.Equal(DateTimeKind.Utc, ((DateTime)converter(5234200616577387904)!).Kind);
        Assert.Equal(new DateTime(1973, 9, 3, 0, 10, 15, DateTimeKind.Unspecified), converter(622514598150000000));
        Assert.Equal(DateTimeKind.Unspecified, ((DateTime)converter(622514598150000000)!).Kind);
        Assert.Equal(new DateTime(), converter(0));
        Assert.Null(converter(null));
    }

    private static readonly CompositeValueConverter<DateTime, long, ulong> _dateTimeToUTicks
        = (CompositeValueConverter<DateTime, long, ulong>)new DateTimeToTicksConverter().ComposeWith(
            new CastingConverter<long, ulong>());

    [Fact]
    public void Can_convert_DateTime_to_unsigned_ticks()
    {
        var converter = _dateTimeToUTicks.ConvertToProviderExpression.Compile().WithoutContext();

        Assert.Equal((ulong)622514598150000000, converter(new DateTime(1973, 9, 3, 0, 10, 15, DateTimeKind.Utc)));
        Assert.Equal((ulong)622514598150000000, converter(new DateTime(1973, 9, 3, 0, 10, 15)));
        Assert.Equal((ulong)0, converter(new DateTime()));
    }

    [Fact]
    public void Can_convert_unsigned_ticks_to_DateTime()
    {
        var converter = _dateTimeToUTicks.ConvertFromProviderExpression.Compile().WithoutContext();

        Assert.Equal(new DateTime(1973, 9, 3, 0, 10, 15, DateTimeKind.Unspecified), converter(622514598150000000));
        Assert.Equal(new DateTime(), converter(0));
    }

    [Fact]
    public void Can_convert_DateTime_to_unsigned_ticks_object()
    {
        var converter = _dateTimeToUTicks.ConvertToProvider.WithoutContext();

        Assert.Equal((ulong)622514598150000000, converter(new DateTime(1973, 9, 3, 0, 10, 15, DateTimeKind.Utc)));
        Assert.Equal((ulong)622514598150000000, converter(new DateTime(1973, 9, 3, 0, 10, 15)));
        Assert.Equal((ulong)0, converter(new DateTime()));
        Assert.Null(converter(null));
    }

    [Fact]
    public void Can_convert_unsigned_ticks_to_DateTime_object()
    {
        var converter = _dateTimeToUTicks.ConvertFromProvider.WithoutContext();

        Assert.Equal(new DateTime(1973, 9, 3, 0, 10, 15, DateTimeKind.Unspecified), converter(622514598150000000));
        Assert.Equal(new DateTime(), converter(0));
        Assert.Null(converter(null));
    }

    private static readonly CompositeValueConverter<DateTime, long, ulong> _dateTimeToUBinary
        = (CompositeValueConverter<DateTime, long, ulong>)new DateTimeToBinaryConverter().ComposeWith(
            new CastingConverter<long, ulong>());

    [Fact]
    public void Can_convert_DateTime_to_unsigned_binary()
    {
        var converter = _dateTimeToUBinary.ConvertToProviderExpression.Compile().WithoutContext();

        Assert.Equal((ulong)5234200616577387904, converter(new DateTime(1973, 9, 3, 0, 10, 15, DateTimeKind.Utc)));
        Assert.Equal((ulong)622514598150000000, converter(new DateTime(1973, 9, 3, 0, 10, 15)));
        Assert.Equal((ulong)0, converter(new DateTime()));
    }

    [Fact]
    public void Can_convert_unsigned_binary_to_DateTime()
    {
        var converter = _dateTimeToUBinary.ConvertFromProviderExpression.Compile().WithoutContext();

        Assert.Equal(new DateTime(1973, 9, 3, 0, 10, 15, DateTimeKind.Utc), converter(5234200616577387904));
        Assert.Equal(DateTimeKind.Utc, converter(5234200616577387904).Kind);
        Assert.Equal(new DateTime(1973, 9, 3, 0, 10, 15, DateTimeKind.Unspecified), converter(622514598150000000));
        Assert.Equal(DateTimeKind.Unspecified, converter(622514598150000000).Kind);
        Assert.Equal(new DateTime(), converter(0));
    }

    [Fact]
    public void Can_convert_DateTime_to_unsigned_binary_object()
    {
        var converter = _dateTimeToUBinary.ConvertToProvider.WithoutContext();

        Assert.Equal((ulong)5234200616577387904, converter(new DateTime(1973, 9, 3, 0, 10, 15, DateTimeKind.Utc)));
        Assert.Equal((ulong)622514598150000000, converter(new DateTime(1973, 9, 3, 0, 10, 15)));
        Assert.Equal((ulong)0, converter(new DateTime()));
        Assert.Null(converter(null));
    }

    [Fact]
    public void Can_convert_unsigned_binary_to_DateTime_object()
    {
        var converter = _dateTimeToUBinary.ConvertFromProvider.WithoutContext();

        Assert.Equal(new DateTime(1973, 9, 3, 0, 10, 15, DateTimeKind.Utc), converter(5234200616577387904));
        Assert.Equal(DateTimeKind.Utc, ((DateTime)converter(5234200616577387904)!).Kind);
        Assert.Equal(new DateTime(1973, 9, 3, 0, 10, 15, DateTimeKind.Unspecified), converter(622514598150000000));
        Assert.Equal(DateTimeKind.Unspecified, ((DateTime)converter(622514598150000000)!).Kind);
        Assert.Equal(new DateTime(), converter(0));
        Assert.Null(converter(null));
    }

    private static readonly DateTimeToStringConverter _dateTimeToString = new();

    [Fact]
    public void Can_convert_DateTime_to_string()
    {
        var converter = _dateTimeToString.ConvertToProviderExpression.Compile().WithoutContext();

        Assert.Equal("1973-09-03 00:10:15", converter(new DateTime(1973, 9, 3, 0, 10, 15, DateTimeKind.Utc)));
        Assert.Equal("1973-09-03 00:10:15", converter(new DateTime(1973, 9, 3, 0, 10, 15)));
        Assert.Equal("0001-01-01 00:00:00", converter(new DateTime()));
    }

    [Fact]
    public void Can_convert_string_to_DateTime()
    {
        var converter = _dateTimeToString.ConvertFromProviderExpression.Compile().WithoutContext();

        Assert.Equal(new DateTime(1973, 9, 3, 0, 10, 15), converter("1973-09-03 00:10:15"));
        Assert.Equal(new DateTime(1973, 9, 3, 0, 10, 15), converter("1973-09-03 00:10:15"));
        // Kind is not preserved
        Assert.NotEqual(DateTimeKind.Utc, converter("1973-09-03 00:10:15").Kind);
        Assert.Equal(new DateTime(), converter("0001-01-01 00:00:00"));

        Assert.Throws<ArgumentNullException>(() => converter(null!));
        Assert.Throws<FormatException>(() => converter("Not a DateTime"));
    }

    [Fact]
    public void Can_convert_DateTime_to_string_object()
    {
        var converter = _dateTimeToString.ConvertToProvider.WithoutContext();

        Assert.Equal("1973-09-03 00:10:15", converter(new DateTime(1973, 9, 3, 0, 10, 15, DateTimeKind.Utc)));
        Assert.Equal("1973-09-03 00:10:15", converter(new DateTime(1973, 9, 3, 0, 10, 15)));
        Assert.Equal("0001-01-01 00:00:00", converter(new DateTime()));
        Assert.Null(converter(null));
    }

    [Fact]
    public void Can_convert_string_to_DateTime_object()
    {
        var converter = _dateTimeToString.ConvertFromProvider.WithoutContext();

        Assert.Equal(new DateTime(1973, 9, 3, 0, 10, 15), converter("1973-09-03 00:10:15"));
        Assert.Equal(new DateTime(1973, 9, 3, 0, 10, 15), converter("1973-09-03 00:10:15"));
        // Kind is not preserved
        Assert.NotEqual(DateTimeKind.Utc, ((DateTime)converter("1973-09-03 00:10:15")!).Kind);
        Assert.Equal(new DateTime(), converter("0001-01-01 00:00:00"));

        Assert.Throws<FormatException>(() => converter("Not a DateTime"));
        Assert.Null(converter(null));
    }

    private static readonly CompositeValueConverter<DateTime, long, byte[]> _dateTimeToBytes
        = (CompositeValueConverter<DateTime, long, byte[]>)new DateTimeToBinaryConverter().ComposeWith(
            new NumberToBytesConverter<long>());

    [Fact]
    public void Can_convert_DateTime_to_bytes()
    {
        var converter = _dateTimeToBytes.ConvertToProviderExpression.Compile().WithoutContext();

        Assert.Equal(
            new byte[] { 72, 163, 157, 186, 146, 57, 205, 128 },
            converter(new DateTime(1973, 9, 3, 0, 10, 15, DateTimeKind.Utc)));

        Assert.Equal(
            new byte[] { 8, 163, 157, 186, 146, 57, 205, 128 },
            converter(new DateTime(1973, 9, 3, 0, 10, 15)));

        Assert.Equal(
            new byte[] { 0, 0, 0, 0, 0, 0, 0, 0 },
            converter(new DateTime()));
    }

    [Fact]
    public void Can_convert_bytes_to_DateTime()
    {
        var converter = _dateTimeToBytes.ConvertFromProviderExpression.Compile().WithoutContext();

        var utcKind = converter([72, 163, 157, 186, 146, 57, 205, 128]);
        Assert.Equal(new DateTime(1973, 9, 3, 0, 10, 15, DateTimeKind.Utc), utcKind);
        Assert.Equal(DateTimeKind.Utc, utcKind.Kind);

        var unspecifiedKind = converter([8, 163, 157, 186, 146, 57, 205, 128]);
        Assert.Equal(new DateTime(1973, 9, 3, 0, 10, 15, DateTimeKind.Unspecified), unspecifiedKind);
        Assert.Equal(DateTimeKind.Unspecified, unspecifiedKind.Kind);

        Assert.Equal(new DateTime(), converter([0, 0, 0, 0, 0, 0, 0, 0]));
    }

    [Fact]
    public void Can_convert_DateTime_to_bytes_object()
    {
        var converter = _dateTimeToBytes.ConvertToProvider.WithoutContext();

        Assert.Equal(
            new byte[] { 72, 163, 157, 186, 146, 57, 205, 128 },
            converter(new DateTime(1973, 9, 3, 0, 10, 15, DateTimeKind.Utc)));

        Assert.Equal(
            new byte[] { 8, 163, 157, 186, 146, 57, 205, 128 },
            converter(new DateTime(1973, 9, 3, 0, 10, 15)));

        Assert.Equal(
            new byte[] { 0, 0, 0, 0, 0, 0, 0, 0 },
            converter(new DateTime()));

        Assert.Null(converter(null));
    }

    [Fact]
    public void Can_convert_bytes_to_DateTime_object()
    {
        var converter = _dateTimeToBytes.ConvertFromProvider.WithoutContext();

        var utcKind = (DateTime)converter(new byte[] { 72, 163, 157, 186, 146, 57, 205, 128 })!;
        Assert.Equal(new DateTime(1973, 9, 3, 0, 10, 15, DateTimeKind.Utc), utcKind);
        Assert.Equal(DateTimeKind.Utc, utcKind.Kind);

        var unspecifiedKind = (DateTime)converter(new byte[] { 8, 163, 157, 186, 146, 57, 205, 128 })!;
        Assert.Equal(new DateTime(1973, 9, 3, 0, 10, 15, DateTimeKind.Unspecified), unspecifiedKind);
        Assert.Equal(DateTimeKind.Unspecified, unspecifiedKind.Kind);

        Assert.Equal(new DateTime(), converter(new byte[] { 0, 0, 0, 0, 0, 0, 0, 0 }));

        Assert.Null(converter(null));
    }
}
