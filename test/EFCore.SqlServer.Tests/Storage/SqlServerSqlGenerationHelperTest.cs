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

    [Theory]
    [InlineData(true, "\u540D\u00E9", "N'$.\"\u540D\\u00E9\"'")]
    [InlineData(false, "Name", "'$.\"\\u004E\\u0061\\u006D\\u0065\"'")]
    public void GenerateJsonPath_uses_custom_encoder(bool allowBasicLatin, string propertyName, string expected)
        => Assert.Equal(
            expected,
            CreateSqlGenerationHelper(
                    allowBasicLatin
                        ? JavaScriptEncoder.Create(UnicodeRanges.BasicLatin, UnicodeRanges.CjkUnifiedIdeographs)
                        : JavaScriptEncoder.Create(UnicodeRanges.CjkUnifiedIdeographs))
                .GenerateJsonPath(new StructuredJsonPath([new(propertyName)], [])));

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
