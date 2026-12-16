// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Tools.Commands;

namespace Microsoft.EntityFrameworkCore.Tools;

public class MigrationsBundleCommandTest
{
    [Theory]
    [InlineData("win-x64", ".exe")]
    [InlineData("win10-arm64", ".exe")]
    [InlineData("WIN-x86", ".exe")]
    [InlineData("linux-x64", null)]
    [InlineData("osx-arm64", null)]
    public void GetExecutableExtension_returns_expected_extension(string runtime, string? expected)
        => Assert.Equal(expected, MigrationsBundleCommand.GetExecutableExtension(runtime));

    [Fact]
    public void Dotted_output_name_without_exe_is_not_truncated_on_non_windows()
    {
        var project = Path.Combine("src", "ProjectName.Infrastructure", "ProjectName.Infrastructure.csproj");
        var startupProject = Path.Combine("src", "ProjectName.Web", "ProjectName.Web.csproj");
        var output = Path.Combine("deploy", "ProjectName.Web.Migrations", "ProjectName.Web.Migrations");

        Assert.Equal(
            "ProjectName.Web.Migrations",
            MigrationsBundleCommand.GetBundleName(output, executableExtension: null, project, startupProject));
    }

    [Theory]
    [InlineData("ProjectName.Web.Migrations.exe", ".exe", "ProjectName.Web.Migrations")]
    [InlineData("ProjectName.Web.Migrations.EXE", ".exe", "ProjectName.Web.Migrations")]
    [InlineData("ProjectName.Web.Migrations", ".exe", "ProjectName.Web.Migrations")]
    [InlineData("efbundle.exe", ".exe", "efbundle")]
    [InlineData("efbundle", null, "efbundle")]
    [InlineData(".exe", ".exe", ".exe")]
    public void GetBundleName_strips_only_matching_executable_extension(
        string outputPath,
        string? executableExtension,
        string expected)
    {
        var project = Path.Combine("src", "ProjectName.Infrastructure", "ProjectName.Infrastructure.csproj");
        var startupProject = Path.Combine("src", "ProjectName.Web", "ProjectName.Web.csproj");

        Assert.Equal(
            expected,
            MigrationsBundleCommand.GetBundleName(outputPath, executableExtension, project, startupProject));
    }

    [Theory]
    [InlineData("ProjectName.Web", null, "ProjectName.Web.Bundle")]
    [InlineData("projectname.web.exe", ".exe", "projectname.web.Bundle")]
    [InlineData("ProjectName.Infrastructure", null, "ProjectName.Infrastructure.Bundle")]
    public void GetBundleName_avoids_project_name_collisions(
        string outputPath,
        string? executableExtension,
        string expected)
    {
        var project = Path.Combine("src", "ProjectName.Infrastructure", "ProjectName.Infrastructure.csproj");
        var startupProject = Path.Combine("src", "ProjectName.Web", "ProjectName.Web.csproj");

        Assert.Equal(
            expected,
            MigrationsBundleCommand.GetBundleName(outputPath, executableExtension, project, startupProject));
    }
}
