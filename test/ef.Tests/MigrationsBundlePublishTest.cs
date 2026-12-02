// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.DotNet.Cli.CommandLine;
using Microsoft.EntityFrameworkCore.Tools.Commands;
using Microsoft.EntityFrameworkCore.Tools.TestUtilities;

namespace Microsoft.EntityFrameworkCore.Tools;

public class MigrationsBundlePublishTest
{
    [Theory]
    [InlineData("win-x64", ".exe")]
    [InlineData("linux-x64", null)]
    [InlineData("osx-arm64", null)]
    public void BuildPublishArguments_uses_current_runtime_by_default(string currentRid, string? expectedExe)
    {
        var (args, exe) = MigrationsBundleCommand.BuildPublishArguments(
            runtime: null,
            arch: null,
            currentRuntimeIdentifier: currentRid,
            publishPath: "/out",
            selfContained: false,
            configuration: null);

        Assert.Equal(
            new[] { "publish", "--runtime", currentRid, "--output", "/out", "--no-self-contained" },
            args);
        Assert.Equal(expectedExe, exe);
    }

    [Theory]
    [InlineData("win10-arm64", "linux-x64", ".exe")]
    [InlineData("linux-musl-arm64", "win-x64", null)]
    public void BuildPublishArguments_uses_target_runtime_when_specified(
        string targetRuntime,
        string currentRid,
        string? expectedExe)
    {
        var (args, exe) = MigrationsBundleCommand.BuildPublishArguments(
            runtime: targetRuntime,
            arch: null,
            currentRuntimeIdentifier: currentRid,
            publishPath: "/out",
            selfContained: true,
            configuration: "Release");

        Assert.Equal(
            new[]
            {
                "publish",
                "--runtime", targetRuntime,
                "--output", "/out",
                "--self-contained",
                "--configuration", "Release"
            },
            args);
        Assert.Equal(expectedExe, exe);
    }

    [Theory]
    [InlineData("arm64", "win-x64", ".exe")]
    [InlineData("arm64", "linux-x64", null)]
    [InlineData("x64", "osx-arm64", null)]
    public void BuildPublishArguments_uses_arch_without_runtime_when_arch_specified(
        string arch,
        string currentRid,
        string? expectedExe)
    {
        var (args, exe) = MigrationsBundleCommand.BuildPublishArguments(
            runtime: null,
            arch: arch,
            currentRuntimeIdentifier: currentRid,
            publishPath: "/out",
            selfContained: true,
            configuration: "Release");

        Assert.Equal(
            new[]
            {
                "publish",
                "--arch", arch,
                "--output", "/out",
                "--self-contained",
                "--configuration", "Release"
            },
            args);
        Assert.DoesNotContain("--runtime", args);
        Assert.Equal(expectedExe, exe);
    }

    [Fact]
    public void Validate_throws_when_both_target_runtime_and_arch_specified()
    {
        using var directory = new TempDirectory();
        var assembly = Path.Combine(directory.Path, "A.dll");
        var project = Path.Combine(directory.Path, "P.csproj");
        var startupProject = Path.Combine(directory.Path, "S.csproj");
        File.WriteAllText(assembly, string.Empty);
        File.WriteAllText(project, string.Empty);
        File.WriteAllText(startupProject, string.Empty);

        var app = new CommandLineApplication { Name = "ef" };
        var command = new TestValidateBundleCommand();
        command.Configure(app);

        var ex = Assert.Throws<CommandException>(
            () => app.Execute(
                "-a", assembly,
                "--project", project,
                "--startup-project", startupProject,
                "--framework", "net10.0",
                "--target-runtime", "linux-x64",
                "--arch", "arm64"));

        Assert.Equal(Properties.Resources.RuntimeArchConflict, ex.Message);
    }

    [Fact]
    public void Configure_allows_assembly_short_option_and_arch_together()
    {
        using var directory = new TempDirectory();
        var assembly = Path.Combine(directory.Path, "A.dll");
        var project = Path.Combine(directory.Path, "P.csproj");
        var startupProject = Path.Combine(directory.Path, "S.csproj");
        File.WriteAllText(assembly, string.Empty);
        File.WriteAllText(project, string.Empty);
        File.WriteAllText(startupProject, string.Empty);

        var app = new CommandLineApplication { Name = "ef" };
        var command = new TestValidateBundleCommand();
        command.Configure(app);

        var exitCode = app.Execute(
            "-a", assembly,
            "--project", project,
            "--startup-project", startupProject,
            "--framework", "net10.0",
            "--arch", "arm64");

        Assert.Equal(0, exitCode);
        Assert.True(command.Validated);
    }

    private sealed class TestValidateBundleCommand : MigrationsBundleCommand
    {
        public bool Validated { get; private set; }

        protected override void Validate()
        {
            base.Validate();
            Validated = true;
        }

        protected override int Execute(string[] args)
            => 0;
    }
}
