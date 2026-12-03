// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Microsoft.EntityFrameworkCore.Query.SqlExpressions;

public class SqlConstantExpressionTest
{
    [Fact]
    public void Printing_a_converted_constant_uses_the_converted_sql_literal()
    {
        var converter = new ValueConverter<string, string>(
            (value, _) => value + "!",
            (value, _) => value);
        var mapping = new StringTypeMapping("text", null).Clone(converter: converter);
        var expression = new SqlConstantExpression("value", mapping);

        Assert.Equal("'value!'", ExpressionPrinter.Print(expression));
    }

    [Fact]
    public void Printing_a_converted_constant_describes_converter_exceptions()
    {
        var converter = new ValueConverter<string, string>(
            (value, _) => ThrowConverterException(),
            (value, context) => value);
        var mapping = new StringTypeMapping("text", null).Clone(converter: converter);
        var expression = new SqlConstantExpression("value", mapping);

        Assert.Equal(
            "<exception: InvalidOperationException: Context is required.>",
            ExpressionPrinter.Print(expression));
    }

    private static string ThrowConverterException()
        => throw new InvalidOperationException("Context is required.");

    [Fact]
    public void Printing_a_converted_constant_truncates_long_exception_messages()
    {
        var converter = new ValueConverter<string, string>(
            (value, _) => ThrowLongConverterException(),
            (value, _) => value);
        var mapping = new StringTypeMapping("text", null).Clone(converter: converter);
        var expression = new SqlConstantExpression("value", mapping);

        Assert.Equal(
            $"<exception: InvalidOperationException: {new string('x', 80)}...>",
            ExpressionPrinter.Print(expression));
    }

    private static string ThrowLongConverterException()
        => throw new InvalidOperationException(new string('x', 100));

    [Fact]
    public void Equals_of_IList_uses_deep_equality()
    {
        int[] x = [1, 2, 3];

        var a = new SqlConstantExpression(new[] { x.ToList() }, null);
        var b = new SqlConstantExpression(new[] { x.ToList() }, null);

        Assert.True(a.Equals(b));
    }

    [Fact]
    public void GetHashCode_of_IList_is_consistent_with_Equals()
    {
        int[] x = [1, 2, 3];

        var a = new SqlConstantExpression(x.ToList(), null);
        var b = new SqlConstantExpression(x.ToList(), null);

        Assert.True(a.Equals(b));
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
    }
}
