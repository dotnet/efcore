// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using Microsoft.EntityFrameworkCore.Infrastructure.Internal;
using Microsoft.EntityFrameworkCore.SqlServer.Storage.Internal;

namespace Microsoft.EntityFrameworkCore.Storage;

public class SqlServerSqlGenerationHelperTest
{
    [Fact]
    public void BatchSeparator_returns_separator()
        => Assert.Equal("GO" + Environment.NewLine + Environment.NewLine, CreateSqlGenerationHelper().BatchTerminator);

    [Theory]
    [InlineData("Name", false, "'$.Name'")]
    [InlineData("\u540D", false, "N'$.\"\u540D\"'")]
    [InlineData("\u540D", true, "N'$.\"\\u540D\"'")]
    [InlineData("a'b", false, "'$.\"a''b\"'")]
    [InlineData("a'b", true, "'$.\"a\\u0027b\"'")]
    public void GenerateJsonPath_uses_SQL_Server_literal_syntax(string propertyName, bool escapeCharacters, string expected)
        => Assert.Equal(
            expected,
            CreateSqlGenerationHelper(escapeCharacters ? JavaScriptEncoder.Default : null).GenerateJsonPath(
                new StructuredJsonPath([new(propertyName)], [])));

    [Fact]
    public void GenerateJsonPath_uses_custom_encoder()
        => Assert.Equal(
            "N'$.\"\u540D\\u00E9\"'",
            CreateSqlGenerationHelper(JavaScriptEncoder.Create(UnicodeRanges.BasicLatin, UnicodeRanges.CjkUnifiedIdeographs))
                .GenerateJsonPath(new StructuredJsonPath([new("\u540D\u00E9")], [])));

    private ISqlGenerationHelper CreateSqlGenerationHelper(JavaScriptEncoder? encoder = null)
    {
        var builder = new DbContextOptionsBuilder();
        if (encoder is not null)
        {
            builder.UseJsonWriterOptions(new JsonWriterOptions { Encoder = encoder });
        }

        var options = new CoreSingletonOptions();
        options.Initialize(builder.Options);

        return new SqlServerSqlGenerationHelper(new RelationalSqlGenerationHelperDependencies(options));
    }
}
