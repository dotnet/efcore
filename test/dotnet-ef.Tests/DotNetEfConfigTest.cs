// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Tools;

public class DotNetEfConfigTest
{
    private static readonly string ProjectDir = Path.Combine(Path.GetTempPath(), "src", "App") + Path.DirectorySeparatorChar;

    private static readonly string ConfigPath = Path.Combine(Path.GetTempPath(), ".config", "dotnet-ef.json");

    [Fact]
    public void Load_returns_null_when_config_is_absent()
    {
        using var directory = new TestDirectory();

        Assert.Null(DotNetEfConfigLoader.Load(directory.Path));
    }

    [Fact]
    public void Load_discovers_and_applies_config_in_current_directory()
    {
        using var directory = new TestDirectory();
        var configFile = directory.CreateConfig(
            """
            {
              "project": "src/App.Infrastructure",
              "startupProject": "src/App.Api",
              "context": "AppDbContext",
              "outputDir": "Data/Migrations",
              "framework": "net9.0",
              "configuration": "Debug",
              "runtime": "win-x64",
              "verbose": true,
              "noColor": true,
              "prefixOutput": false
            }
            """);

        var config = DotNetEfConfigLoader.Load(directory.Path);

        Assert.NotNull(config);
        Assert.Equal(Path.GetFullPath(configFile), config!.Path);
        Assert.Equal(Path.Combine(directory.Path, "src", "App.Infrastructure"), config.Project);
        Assert.Equal(Path.Combine(directory.Path, "src", "App.Api"), config.StartupProject);
        Assert.Equal("AppDbContext", config.Context);
        Assert.Equal("Data/Migrations", config.OutputDir);
        Assert.Equal("net9.0", config.Framework);
        Assert.Equal("Debug", config.Configuration);
        Assert.Equal("win-x64", config.Runtime);
        Assert.True(config.Verbose);
        Assert.True(config.NoColor);
        Assert.False(config.PrefixOutput);
    }

    [Fact]
    public void Load_discovers_config_in_parent_directory()
    {
        using var directory = new TestDirectory();
        var parentConfig = directory.CreateConfig("""{ "framework": "net9.0" }""");
        var workingDirectory = Directory.CreateDirectory(Path.Combine(directory.Path, "src", "App")).FullName;

        var config = DotNetEfConfigLoader.Load(workingDirectory);

        Assert.NotNull(config);
        Assert.Equal(Path.GetFullPath(parentConfig), config!.Path);
        Assert.Equal("net9.0", config.Framework);
    }

    [Fact]
    public void Load_prefers_nearest_config()
    {
        using var directory = new TestDirectory();
        directory.CreateConfig("""{ "framework": "net8.0" }""");
        var nestedDirectory = Directory.CreateDirectory(Path.Combine(directory.Path, "src", "App")).FullName;
        var nestedConfigDirectory = Directory.CreateDirectory(Path.Combine(nestedDirectory, ".config")).FullName;
        var nestedConfigFile = Path.Combine(nestedConfigDirectory, "dotnet-ef.json");
        File.WriteAllText(nestedConfigFile, """{ "framework": "net9.0" }""");

        var config = DotNetEfConfigLoader.Load(nestedDirectory);

        Assert.NotNull(config);
        Assert.Equal(Path.GetFullPath(nestedConfigFile), config!.Path);
        Assert.Equal("net9.0", config.Framework);
    }

    [Fact]
    public void Load_resolves_relative_paths_against_config_directory()
    {
        using var directory = new TestDirectory();
        var repositoryDirectory = Directory.CreateDirectory(Path.Combine(directory.Path, "repo")).FullName;
        var currentDirectory = Directory.CreateDirectory(Path.Combine(repositoryDirectory, "tools")).FullName;
        var configFile = CreateConfig(
            repositoryDirectory,
            """
            {
              "project": "src/App.Infrastructure",
              "startupProject": "src/App.Api"
            }
            """);

        var config = DotNetEfConfigLoader.Load(currentDirectory);

        Assert.NotNull(config);
        Assert.Equal(Path.Combine(repositoryDirectory, "src", "App.Infrastructure"), config!.Project);
        Assert.Equal(Path.Combine(repositoryDirectory, "src", "App.Api"), config.StartupProject);
    }

    [Fact]
    public void Load_preserves_absolute_paths()
    {
        using var directory = new TestDirectory();
        var projectPath = Path.Combine(directory.Path, "src", "App.Infrastructure", "App.Infrastructure.csproj");
        var startupProjectPath = Path.Combine(directory.Path, "src", "App.Api", "App.Api.csproj");
        directory.CreateConfig(
            $$"""
            {
              "project": "{{projectPath.Replace("\\", "\\\\")}}",
              "startupProject": "{{startupProjectPath.Replace("\\", "\\\\")}}"
            }
            """);

        var config = DotNetEfConfigLoader.Load(directory.Path);

        Assert.NotNull(config);
        Assert.Equal(projectPath, config!.Project);
        Assert.Equal(startupProjectPath, config.StartupProject);
    }

    [Theory]
    [InlineData("", "Fix the JSON and try again.")]
    [InlineData("{", "Fix the JSON and try again.")]
    [InlineData("null", "must contain a JSON object")]
    [InlineData("[]", "must contain a JSON object")]
    [InlineData("""{ "framework": 1 }""", "must be a non-empty JSON string")]
    [InlineData("""{ "framework": "" }""", "must be a non-empty JSON string")]
    [InlineData("""{ "framework": "   " }""", "must be a non-empty JSON string")]
    [InlineData("""{ "extra": "value" }""", "Remove the unsupported 'extra' property")]
    [InlineData("""{ "extra": 1 }""", "Remove the unsupported 'extra' property")]
    [InlineData("""{ "connection": "Data Source=test.db" }""", "Remove the unsupported")]
    [InlineData("""{ "connection": 1 }""", "Remove the unsupported")]
    [InlineData("""{ "connectionString": "Data Source=test.db" }""", "Remove the unsupported")]
    [InlineData("""{ "provider": "SqlServer" }""", "Remove the unsupported")]
    [InlineData("""{ "runtime": 1 }""", "must be a non-empty JSON string")]
    [InlineData("""{ "runtime": "" }""", "must be a non-empty JSON string")]
    [InlineData("""{ "outputDir": "" }""", "must be a non-empty JSON string")]
    [InlineData("""{ "verbose": "true" }""", "must be a boolean")]
    [InlineData("""{ "noColor": "false" }""", "must be a boolean")]
    [InlineData("""{ "prefixOutput": 1 }""", "must be a boolean")]
    public void Load_rejects_invalid_config(string contents, string messageFragment)
    {
        using var directory = new TestDirectory();
        var configFile = directory.CreateConfig(contents);

        var exception = Assert.Throws<CommandException>(() => DotNetEfConfigLoader.Load(directory.Path));

        Assert.Contains(Path.GetFullPath(configFile), exception.Message);
        Assert.Contains(messageFragment, exception.Message);
    }

    [Fact]
    public void Load_rejects_unreadable_config()
    {
        using var directory = new TestDirectory();
        var configFile = directory.CreateConfig("""{ "framework": "net9.0" }""");

        using var stream = new FileStream(configFile, FileMode.Open, FileAccess.Read, FileShare.None);

        var exception = Assert.Throws<CommandException>(() => DotNetEfConfigLoader.Load(directory.Path));

        Assert.Contains(Path.GetFullPath(configFile), exception.Message);
        Assert.Contains("Ensure the file is accessible and try again.", exception.Message);
    }

    [Theory]
    [InlineData("migrations", "add", "InitialCreate")]
    [InlineData("Migrations", "Add", "InitialCreate")]
    public void Resolve_context_uses_config_for_supported_commands(params string[] args)
    {
        var context = RootCommand.ResolveContext(args, "AppDbContext");

        Assert.Equal("AppDbContext", context);
    }

    [Theory]
    [InlineData("migrations", "add", "-c", "ExplicitContext")]
    [InlineData("migrations", "add", "--context", "ExplicitContext")]
    [InlineData("dbcontext", "scaffold", "--provider", "SqlServer")]
    public void Resolve_context_does_not_apply_when_explicit_or_unsupported(
        string command,
        string subcommand,
        string optionName,
        string optionValue)
    {
        var context = RootCommand.ResolveContext([command, subcommand, optionName, optionValue], "AppDbContext");

        Assert.Null(context);
    }

    [Theory]
    [InlineData("--context=ExplicitContext")]
    [InlineData("--context:ExplicitContext")]
    [InlineData("-c=ExplicitContext")]
    [InlineData("-c:ExplicitContext")]
    public void Resolve_context_does_not_apply_when_context_is_explicit_inline(string option)
    {
        var context = RootCommand.ResolveContext(["migrations", "add", option], "AppDbContext");

        Assert.Null(context);
    }

    [Theory]
    [InlineData("Data/Migrations", false)]
    [InlineData("Data/Migrations/", false)]
    [InlineData(".", false)]
    [InlineData("./", false)]
    [InlineData("../App/Migrations", false)]
    [InlineData("Data/../Migrations", false)]
    [InlineData("../Shared/Migrations", true)]
    [InlineData("../App.Data/Migrations", true)]
    [InlineData("../AppData", true)]
    [InlineData("..", true)]
    [InlineData("../", true)]
    public void Resolve_output_dir_applies_to_remove_only_outside_the_project(string outputDir, bool expected)
    {
        var resolved = RootCommand.ResolveOutputDir(["migrations", "remove"], outputDir, ProjectDir);

        Assert.Equal(expected ? outputDir : null, resolved);
        Assert.Equal(
            expected ? outputDir : null,
            RootCommand.ResolveOutputDir(["migrations", "remove"], outputDir, Path.TrimEndingDirectorySeparator(ProjectDir)));
    }

    [Fact]
    public void Resolve_output_dir_resolves_absolute_paths_for_remove()
    {
        var inProject = Path.Combine(ProjectDir, "Data", "Migrations");
        var outsideProject = Path.Combine(Path.GetTempPath(), "src", "Shared", "Migrations");

        Assert.Null(RootCommand.ResolveOutputDir(["migrations", "remove"], inProject, ProjectDir));
        Assert.Equal(outsideProject, RootCommand.ResolveOutputDir(["migrations", "remove"], outsideProject, ProjectDir));
    }

    [Fact]
    public void Resolve_output_dir_compares_paths_for_remove_like_the_file_system()
    {
        var differentCase = Path.Combine(ProjectDir.ToUpperInvariant(), "Migrations");

        // Windows and macOS paths are case-insensitive, so this is the project directory there, and a different directory elsewhere.
        Assert.Equal(
            OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ? null : differentCase,
            RootCommand.ResolveOutputDir(["migrations", "remove"], differentCase, ProjectDir));
    }

    [Theory]
    [InlineData("dbcontext", "optimize", "MyContext")]
    [InlineData("dbcontext", "optimize", "--precompile-queries")]
    [InlineData("dbcontext", "optimize", "--context:MyContext")]
    [InlineData("dbcontext", "optimize", "--context=MyContext")]
    [InlineData("dbcontext", "optimize", "--context", "MyContext")]
    public void Should_skip_optimization_for_dbcontext_optimize_with_extra_user_args(params string[] args)
        => Assert.True(RootCommand.ShouldSkipOptimization(args));

    [Fact]
    public void Should_not_skip_optimization_for_dbcontext_optimize_without_extra_user_args()
        => Assert.False(RootCommand.ShouldSkipOptimization(["dbcontext", "optimize"]));

    [Fact]
    public void Config_injected_context_does_not_cause_skip_optimization()
    {
        var args = RootCommand.CreateRemainingArguments(["dbcontext", "optimize"], Config(context: "MyContext"), ProjectDir);

        Assert.False(RootCommand.ShouldSkipOptimization(["dbcontext", "optimize"]));
        Assert.Equal(["dbcontext", "optimize", "--context", "MyContext"], args);
    }

    [Fact]
    public void Config_injected_output_dir_does_not_cause_skip_optimization()
    {
        var args = RootCommand.CreateRemainingArguments(["dbcontext", "optimize"], Config(outputDir: "Data/Generated"), ProjectDir);

        Assert.False(RootCommand.ShouldSkipOptimization(["dbcontext", "optimize"]));
        Assert.Equal(["dbcontext", "optimize", "--output-dir", "Data/Generated"], args);
    }

    [Theory]
    [InlineData("dbcontext", "optimize", "--no-scaffold")]
    [InlineData("dbcontext", "optimize", "--no-scaffold", "--context", "MyContext")]
    [InlineData("migrations", "add", "InitialCreate")]
    public void Should_not_skip_optimization_when_conditions_are_not_met(params string[] args)
        => Assert.False(RootCommand.ShouldSkipOptimization(args));

    [Fact]
    public void Create_remaining_arguments_adds_only_missing_config_defaults()
    {
        var args = RootCommand.CreateRemainingArguments(
            ["migrations", "add", "InitialCreate"],
            Config(context: "AppDbContext", outputDir: "Data/Migrations"),
            ProjectDir);

        Assert.Equal(
        [
            "migrations",
            "add",
            "InitialCreate",
            "--context",
            "AppDbContext",
            "--output-dir",
            "Data/Migrations"
        ], args);
    }

    [Theory]
    [InlineData("migrations", "add", "InitialCreate")]
    [InlineData("Migrations", "Add", "InitialCreate")]
    [InlineData("migrations", "remove")]
    [InlineData("database", "update", "--add", "InitialCreate")]
    [InlineData("dbcontext", "scaffold", "conn", "provider")]
    [InlineData("dbcontext", "optimize")]
    public void Create_remaining_arguments_adds_output_dir_from_config(params string[] args)
    {
        // Outside the project, so that migrations remove gets it too.
        var remainingArguments = RootCommand.CreateRemainingArguments(args, Config(outputDir: "../Shared/Generated"), ProjectDir);

        Assert.Equal([.. args, "--output-dir", "../Shared/Generated"], remainingArguments);
        Assert.True(
            RootCommand.ValidateCommand(
                "dotnet ef", "Entity Framework Core .NET Command-line Tools", remainingArguments, help: false));
    }

    [Theory]
    [InlineData("migrations", "add", "InitialCreate", "-o", "Other")]
    [InlineData("migrations", "add", "InitialCreate", "--output-dir", "Other")]
    [InlineData("migrations", "add", "InitialCreate", "--output-dir=Other")]
    [InlineData("migrations", "add", "InitialCreate", "-o:Other")]
    [InlineData("migrations", "remove", "-o", "Other")]
    [InlineData("database", "update", "--add", "InitialCreate", "-o", "Other")]
    [InlineData("dbcontext", "scaffold", "conn", "provider", "-o", "Other")]
    [InlineData("dbcontext", "optimize", "--output-dir", "Other")]
    [InlineData("database", "update")]
    [InlineData("database", "update", "InitialCreate")]
    [InlineData("dbcontext", "script")]
    [InlineData("migrations", "script")]
    [InlineData("migrations", "bundle")]
    [InlineData("migrations")]
    public void Create_remaining_arguments_does_not_add_output_dir_when_explicit_or_unsupported(params string[] args)
        => Assert.Equal(args, RootCommand.CreateRemainingArguments(args, Config(outputDir: "../Shared/Generated"), ProjectDir));

    [Fact]
    public void Create_remaining_arguments_preserves_existing_arguments_when_config_is_absent()
    {
        var args = RootCommand.CreateRemainingArguments(["database", "update", "--runtime", "win-x64"], null, ProjectDir);

        Assert.Equal(["database", "update", "--runtime", "win-x64"], args);
    }

    private static DotNetEfConfig Config(string? context = null, string? outputDir = null)
        => new(
            ConfigPath,
            Project: null,
            StartupProject: null,
            Context: context,
            OutputDir: outputDir,
            Framework: null,
            Configuration: null,
            Runtime: null,
            Verbose: null,
            NoColor: null,
            PrefixOutput: null);

    private static string CreateConfig(string directory, string contents)
    {
        var configDirectory = Directory.CreateDirectory(Path.Combine(directory, ".config")).FullName;
        var configFile = Path.Combine(configDirectory, "dotnet-ef.json");
        File.WriteAllText(configFile, contents);
        return configFile;
    }

    private sealed class TestDirectory : TempDirectory
    {
        public string CreateConfig(string contents)
            => DotNetEfConfigTest.CreateConfig(Path, contents);
    }
}
