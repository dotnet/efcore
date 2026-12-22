// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Storage;

public class RelationalSqlGenerationHelperTest
{
    [Fact]
    public void GenerateParameterName_returns_parameter_name()
        => Assert.Equal("@name", CreateSqlGenerationHelper().GenerateParameterName("name"));

    [Fact]
    public void GenerateParameterName_does_not_double_an_existing_prefix()
        => Assert.Equal("@name", CreateSqlGenerationHelper().GenerateParameterName("@name"));

    [Fact]
    public void GenerateParameterName_to_StringBuilder_writes_parameter_name()
    {
        var builder = new StringBuilder();
        CreateSqlGenerationHelper().GenerateParameterName(builder, "name");
        Assert.Equal("@name", builder.ToString());
    }

    [Fact]
    public void GenerateParameterName_to_StringBuilder_does_not_double_an_existing_prefix()
    {
        var builder = new StringBuilder();
        CreateSqlGenerationHelper().GenerateParameterName(builder, "@name");
        Assert.Equal("@name", builder.ToString());
    }

    [Fact]
    public void Default_BatchCommandSeparator_is_semicolon()
        => Assert.Equal(";", CreateSqlGenerationHelper().StatementTerminator);

    [Fact]
    public void BatchSeparator_returns_separator()
        => Assert.Equal(Environment.NewLine, CreateSqlGenerationHelper().BatchTerminator);

    [Theory]
    [InlineData("\u540D\u79F0", "\"\u540D\u79F0\"")]
    [InlineData("a'b", "\"a'b\"")]
    [InlineData("a\"b", "\"a\\\"b\"")]
    [InlineData("a\\b", "\"a\\\\b\"")]
    public void DelimitJsonPathElement_escapes_property_names(string name, string expected)
        => Assert.Equal(expected, CreateSqlGenerationHelper().DelimitJsonPathElement(name));

    [Theory]
    [InlineData("\u540D\u79F0", "\"\u540D\u79F0\"")]
    [InlineData("a'b", "\"a'b\"")]
    [InlineData("a\"b", "\"a\\\"b\"")]
    [InlineData("a\\b", "\"a\\\\b\"")]
    public void DelimitJsonPathElement_to_StringBuilder_appends_property_names(string name, string expected)
    {
        var builder = new StringBuilder("prefix");

        CreateSqlGenerationHelper().DelimitJsonPathElement(builder, name);

        Assert.Equal("prefix" + expected, builder.ToString());
    }

    [Fact]
    public void GenerateJsonPath_to_StringBuilder_uses_string_overload_overrides()
    {
        var builder = new StringBuilder("prefix");

        new CustomSqlGenerationHelper(
                new RelationalSqlGenerationHelperDependencies(
                    new Microsoft.EntityFrameworkCore.Infrastructure.Internal.CoreSingletonOptions()))
            .GenerateJsonPath(builder, new StructuredJsonPath([new("name")], []));

        Assert.Equal("prefix'$.<name>'", builder.ToString());
    }

    [Fact]
    public void GenerateJsonPath_delimits_property_names_and_escapes_SQL_literals()
        => Assert.Equal(
            """'$.a[2]."a''b"."名"'""",
            CreateSqlGenerationHelper().GenerateJsonPath(
                new StructuredJsonPath(
                    [new("a"), StructuredJsonPathSegment.Array, new("a'b"), new("名")],
                    [2])));

    [Fact]
    public void GenerateJsonPath_to_StringBuilder_appends_SQL_literal()
    {
        var builder = new StringBuilder("prefix");

        CreateSqlGenerationHelper().GenerateJsonPath(
            builder,
            new StructuredJsonPath([new("a'b")], []));

        Assert.Equal("prefix'$.\"a''b\"'", builder.ToString());
    }

    private ISqlGenerationHelper CreateSqlGenerationHelper()
        => new RelationalSqlGenerationHelper(new RelationalSqlGenerationHelperDependencies(new Microsoft.EntityFrameworkCore.Infrastructure.Internal.CoreSingletonOptions()));

    private sealed class CustomSqlGenerationHelper(RelationalSqlGenerationHelperDependencies dependencies)
        : RelationalSqlGenerationHelper(dependencies)
    {
        public override string DelimitJsonPathElement(string pathElement)
            => $"<{pathElement}>";
    }
}
