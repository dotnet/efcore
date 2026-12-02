// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Storage.ValueConversion;

public class CharToStringConverterTest
{
    private static readonly CharToStringConverter _charToString = new();

    [Fact]
    public void Can_convert_chars_to_strings()
    {
        var converter = _charToString.ConvertToProviderExpression.Compile().WithoutContext();

        Assert.Equal("A", converter('A'));
        Assert.Equal("!", converter('!'));
    }

    [Fact]
    public void Can_convert_chars_to_strings_object()
    {
        var converter = _charToString.ConvertToProvider.WithoutContext();

        Assert.Equal("A", converter('A'));
        Assert.Equal("!", converter('!'));
        Assert.Equal("A", converter((char?)'A'));
        Assert.Equal("!", converter((char?)'!'));
        Assert.Null(converter(null));
    }

    [Fact]
    public void Can_convert_strings_to_chars()
    {
        var converter = _charToString.ConvertFromProviderExpression.Compile().WithoutContext();

        Assert.Equal('A', converter("A"));
        Assert.Equal('z', converter("z"));
        Assert.Equal('F', converter("Funkadelic"));
        Assert.Equal('\0', converter(""));

        Assert.Throws<NullReferenceException>(() => converter(null!));
    }

    [Fact]
    public void Can_convert_strings_to_chars_object()
    {
        var converter = _charToString.ConvertFromProvider.WithoutContext();

        Assert.Equal('A', converter("A"));
        Assert.Equal('z', converter("z"));
        Assert.Equal('F', converter("Funkadelic"));
        Assert.Null(converter(null));
    }
}
