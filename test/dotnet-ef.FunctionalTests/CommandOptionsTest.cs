// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Diagnostics;

namespace Microsoft.EntityFrameworkCore.Tools;

public class CommandOptionsTest(ToolingTestAssemblyFixture fixture)
{
    public static TheoryData<string, string, string[]> CommandOptions
    {
        get
        {
            var data = new TheoryData<string, string, string[]>();
            Add("database", "drop", "--context|-c BlogContext --force|-f --dry-run --connection Database");
            Add("database", "update", "--context|-c BlogContext --connection Database --add --output-dir|-o Migrations --namespace|-n App --json");
            Add("dbcontext", "info", "--context|-c BlogContext --json");
            Add("dbcontext", "list", "--json");
            Add("dbcontext", "optimize",
                "--context|-c BlogContext --output-dir|-o Models --namespace|-n App --suffix Model"
                + " --precompile-queries --nativeaot --lang-version|--langversion preview --fully-qualify-types|-q");
            Add("dbcontext", "optimize", "--no-scaffold --precompile-queries");
            Add("dbcontext", "scaffold", "Database Sqlite --data-annotations|-d --context|-c BlogContext --context-dir Contexts"
                + " --force|-f --output-dir|-o Models --schema Main --table|-t Blogs --use-database-names --json"
                + " --namespace|-n App --context-namespace Contexts --no-onconfiguring --no-pluralize");
            Add("dbcontext", "script", "--context|-c BlogContext --output|-o schema.sql");
            Add("migrations", "add", "Initial --context|-c BlogContext --output-dir|-o Migrations --namespace|-n App --json");
            Add("migrations", "bundle", "--context|-c BlogContext --output|-o bundle --force|-f --self-contained --target-runtime|-r win-x64");
            Add("migrations", "has-pending-model-changes", "--context|-c BlogContext");
            Add("migrations", "list", "--context|-c BlogContext --connection Database --no-connect --json");
            Add("migrations", "remove", "--context|-c BlogContext --force|-f --connection Database --output-dir|-o Migrations --json");
            Add("migrations", "remove", "--offline");
            Add("migrations", "script", "--context|-c BlogContext --output|-o migration.sql --idempotent|-i --no-transactions");
            return data;

            void Add(string group, string command, string arguments)
            {
                var tokens = arguments.Split(' ').Select(token => token.Split('|')).ToArray();
                data.Add(group, command, tokens.Select(forms => forms[0]).ToArray());
                if (tokens.Any(forms => forms.Length > 1))
                {
                    data.Add(group, command, tokens.Select(forms => forms[^1]).ToArray());
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(CommandOptions))]
    public Task Command_options_reach_dotnet_ef(string group, string command, string[] arguments)
        => AssertProjectLookupAsync("--project", "missing.csproj", [group, command, .. arguments]);

    [Theory]
    [InlineData("--file")]
    [InlineData("--startup-file")]
    public Task File_based_project_options_reach_dotnet_ef(string option)
        => AssertProjectLookupAsync(option, "missing.cs", ["dbcontext", "info"]);

    [Theory]
    [InlineData("--help")]
    [InlineData("-h")]
    public async Task Dotnet_ef_shows_command_help(string option)
    {
        await using var project = fixture.CreateProject(nameof(Dotnet_ef_shows_command_help));
        var result = await project.RunDotNetAsync(["ef", "migrations", "add", option]);
        result.EnsureSuccess();
        var output = result.StandardOutput + result.StandardError;
        Assert.Contains("Usage: dotnet ef migrations add", output);
        Assert.Contains("--output-dir", output);
        project.MarkSuccessful();
    }

    [Fact]
    public async Task Dotnet_ef_shows_tool_version()
    {
        await using var project = fixture.CreateProject(nameof(Dotnet_ef_shows_tool_version));
        var result = await project.RunDotNetAsync(["ef", "--version"]);
        result.EnsureSuccess();
        var output = result.StandardOutput + result.StandardError;
        Assert.Contains("Entity Framework Core .NET Command-line Tools", output);
        Assert.Contains(FileVersionInfo.GetVersionInfo(fixture.CliAssembly).ProductVersion!, output);
        project.MarkSuccessful();
    }

    private async Task AssertProjectLookupAsync(string option, string fileName, string[] arguments)
    {
        await using var project = fixture.CreateProject(nameof(AssertProjectLookupAsync));
        var missingProject = Path.Combine(project.DirectoryPath, fileName);
        var result = await project.RunDotNetAsync(["ef", .. arguments, option, missingProject, "--prefix-output", "--no-color"]);

        // EF validates the command line before resolving projects, so no restore or build is needed.
        Assert.Equal(1, result.ExitCode);
        Assert.Contains($"error:   The file '{missingProject}' could not be found.", result.StandardOutput);
        project.MarkSuccessful();
    }
}
