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

    [Theory]
    [InlineData("Data/Migrations")]
    [InlineData("../Shared/Migrations")]
    public void Load_does_not_resolve_output_dir_against_config_directory(string outputDir)
    {
        using var directory = new TestDirectory();
        var currentDirectory = Directory.CreateDirectory(Path.Combine(directory.Path, "tools")).FullName;
        directory.CreateConfig($$"""{ "outputDir": "{{outputDir}}" }""");

        var config = DotNetEfConfigLoader.Load(currentDirectory);

        Assert.NotNull(config);
        Assert.Equal(outputDir, config!.OutputDir);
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
    [InlineData("""{ "outputDir": 1 }""", "must be a non-empty JSON string")]
    [InlineData("""{ "outputDir": "" }""", "must be a non-empty JSON string")]
    [InlineData("""{ "outputDir": "   " }""", "must be a non-empty JSON string")]
    [InlineData("""{ "OutputDir": "Data/Migrations" }""", "Remove the unsupported 'OutputDir' property")]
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

    [Fact]
    public void Resolve_context_uses_config_for_supported_commands()
    {
        var context = RootCommand.ResolveContext(["migrations", "add", "InitialCreate"], "AppDbContext");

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
    [InlineData("migrations", "add", "InitialCreate")]
    [InlineData("database", "update", "--add", "InitialCreate")]
    [InlineData("Migrations", "Add", "InitialCreate")]
    [InlineData("Database", "Update", "--add", "InitialCreate")]
    [InlineData("dbcontext", "scaffold", "conn", "provider")]
    [InlineData("DbContext", "Scaffold", "conn", "provider")]
    [InlineData("dbcontext", "optimize")]
    [InlineData("DbContext", "Optimize", "--no-scaffold")]
    public void Resolve_output_dir_uses_config_for_commands_with_an_output_dir(params string[] args)
    {
        Assert.Equal("Data/Migrations", RootCommand.ResolveOutputDir(args, "Data/Migrations", ProjectDir));
        Assert.Equal("../Shared/Migrations", RootCommand.ResolveOutputDir(args, "../Shared/Migrations", ProjectDir));
    }

    [Theory]
    [InlineData("Data/Migrations")]
    [InlineData("Data/Migrations/")]
    [InlineData(".")]
    [InlineData("./")]
    [InlineData("../App/Migrations")]
    [InlineData("Data/../Migrations")]
    public void Resolve_output_dir_does_not_apply_to_remove_for_a_directory_in_the_project(string outputDir)
    {
        Assert.Null(RootCommand.ResolveOutputDir(["migrations", "remove"], outputDir, ProjectDir));
        Assert.Null(RootCommand.ResolveOutputDir(["MIGRATIONS", "REMOVE"], outputDir, ProjectDir));
    }

    [Theory]
    [InlineData("../Shared/Migrations")]
    [InlineData("../App.Data/Migrations")]
    [InlineData("../AppData")]
    [InlineData("..")]
    [InlineData("../")]
    public void Resolve_output_dir_applies_to_remove_for_a_directory_outside_the_project(string outputDir)
    {
        Assert.Equal(outputDir, RootCommand.ResolveOutputDir(["migrations", "remove"], outputDir, ProjectDir));
        Assert.Equal(outputDir, RootCommand.ResolveOutputDir(["MIGRATIONS", "REMOVE"], outputDir, ProjectDir));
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

        // Windows paths are case-insensitive, so this is the project directory there, and a different directory elsewhere.
        Assert.Equal(
            OperatingSystem.IsWindows() ? null : differentCase,
            RootCommand.ResolveOutputDir(["migrations", "remove"], differentCase, ProjectDir));
    }

    [Theory]
    [InlineData("Migrations", true)]
    [InlineData(".", true)]
    [InlineData("../App.Data", false)]
    public void Is_in_directory_ignores_a_trailing_separator_on_the_directory(string path, bool expected)
    {
        Assert.Equal(expected, RootCommand.IsInDirectory(ProjectDir, path));
        Assert.Equal(expected, RootCommand.IsInDirectory(Path.TrimEndingDirectorySeparator(ProjectDir), path));
    }

    [Theory]
    [InlineData("migrations", "add", "InitialCreate", "-o", "Other")]
    [InlineData("migrations", "add", "InitialCreate", "--output-dir", "Other")]
    [InlineData("migrations", "add", "InitialCreate", "--output-dir=Other")]
    [InlineData("migrations", "add", "InitialCreate", "-o:Other")]
    [InlineData("migrations", "remove", "-o", "Other")]
    [InlineData("database", "update", "--add", "InitialCreate", "--output-dir", "Other")]
    [InlineData("dbcontext", "scaffold", "conn", "provider", "-o", "Other")]
    [InlineData("dbcontext", "scaffold", "conn", "provider", "--output-dir=Other")]
    [InlineData("dbcontext", "optimize", "-o", "Other")]
    [InlineData("dbcontext", "optimize", "--output-dir", "Other")]
    public void Resolve_output_dir_does_not_apply_when_output_dir_is_explicit(params string[] args)
        => Assert.Null(RootCommand.ResolveOutputDir(args, "../Shared/Migrations", ProjectDir));

    [Theory]
    [InlineData("database", "update")]
    [InlineData("database", "update", "InitialCreate")]
    [InlineData("migrations", "script")]
    [InlineData("migrations", "bundle")]
    [InlineData("dbcontext", "script")]
    [InlineData("dbcontext", "info")]
    [InlineData("migrations")]
    public void Resolve_output_dir_does_not_apply_to_other_commands(params string[] args)
        => Assert.Null(RootCommand.ResolveOutputDir(args, "../Shared/Migrations", ProjectDir));

    [Fact]
    public void Resolve_output_dir_returns_null_when_config_value_is_absent()
        => Assert.Null(RootCommand.ResolveOutputDir(["migrations", "add", "InitialCreate"], null, ProjectDir));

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
        var args = RootCommand.CreateRemainingArguments(["dbcontext", "optimize"], Config(context: "MyContext"), ProjectDir, _ => { });

        Assert.False(RootCommand.ShouldSkipOptimization(["dbcontext", "optimize"]));
        Assert.Equal(["dbcontext", "optimize", "--context", "MyContext"], args);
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
        var messages = new List<string>();

        var args = RootCommand.CreateRemainingArguments(
            ["migrations", "add", "InitialCreate"],
            Config(context: "AppDbContext", outputDir: "Data/Migrations"),
            ProjectDir,
            messages.Add);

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
        Assert.Equal([$"Using output directory 'Data/Migrations' from '{ConfigPath}'."], messages);
    }

    [Theory]
    [InlineData("migrations", "add", "InitialCreate")]
    [InlineData("database", "update", "--add", "InitialCreate")]
    [InlineData("dbcontext", "scaffold", "conn", "provider")]
    [InlineData("dbcontext", "optimize")]
    public void Create_remaining_arguments_adds_output_dir_without_context(params string[] args)
    {
        var messages = new List<string>();

        var remainingArguments = RootCommand.CreateRemainingArguments(
            args, Config(outputDir: "Data/Migrations"), ProjectDir, messages.Add);

        Assert.Equal([.. args, "--output-dir", "Data/Migrations"], remainingArguments);
        Assert.Equal([$"Using output directory 'Data/Migrations' from '{ConfigPath}'."], messages);
    }

    [Theory]
    [InlineData("Data/Migrations", false)]
    [InlineData("../Shared/Migrations", true)]
    public void Create_remaining_arguments_adds_output_dir_to_remove_only_outside_the_project(string outputDir, bool expected)
    {
        var messages = new List<string>();

        var args = RootCommand.CreateRemainingArguments(["migrations", "remove"], Config(outputDir: outputDir), ProjectDir, messages.Add);

        Assert.Equal(expected ? ["migrations", "remove", "--output-dir", outputDir] : ["migrations", "remove"], args);
        Assert.Equal(expected ? 1 : 0, messages.Count);
    }

    [Theory]
    [InlineData("migrations", "add", "InitialCreate", "-o", "Other")]
    [InlineData("migrations", "add", "InitialCreate", "--output-dir=Other")]
    [InlineData("dbcontext", "scaffold", "conn", "provider", "-o", "Other")]
    [InlineData("dbcontext", "optimize", "--output-dir", "Other")]
    [InlineData("database", "update")]
    [InlineData("dbcontext", "script")]
    public void Create_remaining_arguments_does_not_add_output_dir_when_explicit_or_unsupported(params string[] args)
    {
        var messages = new List<string>();

        var remainingArguments = RootCommand.CreateRemainingArguments(
            args, Config(outputDir: "../Shared/Migrations"), ProjectDir, messages.Add);

        Assert.Equal(args, remainingArguments);
        Assert.Empty(messages);
    }

    [Fact]
    public void Create_remaining_arguments_preserves_existing_arguments_when_config_is_absent()
    {
        var messages = new List<string>();

        var args = RootCommand.CreateRemainingArguments(
            ["database", "update", "--runtime", "win-x64"],
            null,
            ProjectDir,
            messages.Add);

        Assert.Equal(["database", "update", "--runtime", "win-x64"], args);
        Assert.Empty(messages);
    }

    [Theory]
    [InlineData("migrations", "add", "InitialCreate")]
    [InlineData("migrations", "remove")]
    [InlineData("database", "update", "--add", "InitialCreate")]
    [InlineData("dbcontext", "scaffold", "conn", "provider")]
    [InlineData("dbcontext", "optimize")]
    public void Arguments_added_from_config_are_valid_for_the_command(params string[] args)
    {
        var remainingArguments = RootCommand.CreateRemainingArguments(
            args, Config(context: "AppDbContext", outputDir: "../Shared/Migrations"), ProjectDir, _ => { });

        Assert.Contains("--output-dir", remainingArguments);
        Assert.True(
            RootCommand.ValidateCommand(
                "dotnet ef", "Entity Framework Core .NET Command-line Tools", remainingArguments, help: false));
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
