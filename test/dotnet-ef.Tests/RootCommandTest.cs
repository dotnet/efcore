// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.DotNet.Cli.CommandLine;

namespace Microsoft.EntityFrameworkCore.Tools;

public class RootCommandTest
{
    [Theory]
    [InlineData("update")]
    [InlineData("foo")]
    [InlineData("database", "foo")]
    [InlineData("migrations", "foo")]
    [InlineData("dbcontext", "foo")]
    public void ValidateCommand_throws_for_unrecognized_command(params string[] args)
    {
        var ex = Assert.Throws<CommandParsingException>(
            () => RootCommand.ValidateCommand("dotnet ef", "Entity Framework Core .NET Command-line Tools", args, help: false));

        Assert.Contains("Unrecognized command or argument", ex.Message);
    }

    [Theory]
    [InlineData("migrations", "add", "--bogus")]
    [InlineData("database", "update", "--unknown")]
    [InlineData("migrations", "add", "-f")]
    [InlineData("--bogus", "migrations", "add")]
    public void ValidateCommand_throws_for_unrecognized_option(params string[] args)
    {
        var ex = Assert.Throws<CommandParsingException>(
            () => RootCommand.ValidateCommand("dotnet ef", "Entity Framework Core .NET Command-line Tools", args, help: false));

        Assert.Contains("Unrecognized option", ex.Message);
    }

    [Theory]
    [InlineData("migrations", "add", "Initial", "Extra")]
    [InlineData("migrations", "list", "Extra")]
    public void ValidateCommand_throws_for_unexpected_extra_argument(params string[] args)
    {
        var ex = Assert.Throws<CommandParsingException>(
            () => RootCommand.ValidateCommand("dotnet ef", "Entity Framework Core .NET Command-line Tools", args, help: false));

        Assert.Contains("Unrecognized command or argument", ex.Message);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [InlineData(false, "database")]
    [InlineData(true, "database")]
    [InlineData(false, "dbcontext")]
    [InlineData(true, "dbcontext")]
    [InlineData(false, "migrations")]
    [InlineData(true, "migrations")]
    [InlineData(true, "migrations", "add")]
    public void ValidateCommand_returns_false_for_help_and_group_commands(bool help, params string[] args)
        => Assert.False(
            RootCommand.ValidateCommand("dotnet ef", "Entity Framework Core .NET Command-line Tools", args, help));

    [Theory]
    [InlineData("migrations", "add", "--bogus")]
    [InlineData("migrations", "add", "Initial", "--context")]
    [InlineData("--bogus")]
    public void ValidateCommand_ignores_options_when_showing_help(params string[] args)
        => Assert.False(
            RootCommand.ValidateCommand("dotnet ef", "Entity Framework Core .NET Command-line Tools", args, help: true));

    [Theory]
    [InlineData("migrations", "add", "Initial")]
    [InlineData("database", "update")]
    [InlineData("database", "update", "-c", "MyContext")]
    [InlineData("migrations", "bundle", "-r", "win-x64")]
    [InlineData("dbcontext", "scaffold", "conn", "SqlServer", "--no-pluralize")]
    public void ValidateCommand_returns_true_for_valid_leaf_commands(params string[] args)
        => Assert.True(
            RootCommand.ValidateCommand("dotnet ef", "Entity Framework Core .NET Command-line Tools", args, help: false));

    [Fact]
    public void ValidateCommand_rejects_repeating_a_single_value_option_using_its_alias()
    {
        var exception = Assert.Throws<CommandParsingException>(
            () => RootCommand.ValidateCommand(
                "dotnet ef",
                "Entity Framework Core .NET Command-line Tools",
                ["dbcontext", "optimize", "--lang-version=preview", "--langversion=latest"],
                help: false));

        Assert.Contains("Unexpected value 'latest'", exception.Message);
    }

    [Theory]
    [InlineData("-p", "nonexistent.csproj", "update")]
    [InlineData("-v", "foo")]
    [InlineData("migrations", "add", "--bogus")]
    public void RootCommand_rejects_invalid_commands_before_resolving_projects(params string[] args)
    {
        var app = new CommandLineApplication(throwOnUnexpectedArg: false) { Name = "dotnet ef" };
        new RootCommand().Configure(app);

        Assert.Throws<CommandParsingException>(() => app.Execute(args));
    }

    [Fact]
    public void RootCommand_shows_help_without_resolving_projects()
    {
        var app = new CommandLineApplication(throwOnUnexpectedArg: false) { Name = "dotnet ef" };
        new RootCommand().Configure(app);

        Assert.Equal(0, app.Execute("-p", "nonexistent.csproj", "migrations", "add", "--help"));
    }

    [Fact]
    public void RootCommand_shows_help_when_unrecognized_option_follows_help()
    {
        var app = new CommandLineApplication(throwOnUnexpectedArg: false) { Name = "dotnet ef" };
        new RootCommand().Configure(app);

        Assert.Equal(0, app.Execute("migrations", "add", "--help", "--bogus"));
    }
}
