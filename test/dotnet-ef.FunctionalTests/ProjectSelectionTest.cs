// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.InteropServices;
using System.Text.Json;

namespace Microsoft.EntityFrameworkCore.Tools;

public class ProjectSelectionTest(ToolingTestAssemblyFixture fixture)
{
    public static IEnumerable<TheoryDataRow<ToolingProjectLayout>> Layouts => ToolingTestData.Layouts;

    [Theory]
    [MemberData(nameof(Layouts))]
    public async Task Uses_context_from_selected_project_graph(ToolingProjectLayout layout)
    {
        await using var project = fixture.CreateProject(nameof(Uses_context_from_selected_project_graph), layout);
        await project.RestoreAsync();
        using var data = CommandData.ReadJson(await project.EfAsync(["dbcontext", "info", "--json", "--framework", fixture.TargetFramework]));
        Assert.Equal("TestApp.BlogContext", data.RootElement.GetProperty("type").GetString());
        Assert.Equal("Microsoft.EntityFrameworkCore.Sqlite", data.RootElement.GetProperty("providerName").GetString());
        Assert.Equal(project.DatabasePath, data.RootElement.GetProperty("dataSource").GetString());
        project.MarkSuccessful();
    }

    [Fact]
    public async Task No_build_uses_existing_output_and_forwards_application_arguments()
    {
        await using var project = fixture.CreateProject(
            nameof(No_build_uses_existing_output_and_forwards_application_arguments), ToolingProjectLayout.SeparateData);
        await project.RestoreAsync();
        (await project.BuildAsync()).EnsureSuccess();
        project.WriteSource(project.StartupProject, "Program.cs", "this is deliberately invalid C#");
        string[] arguments = ["argument with spaces", "--factory-option=value"];
        using var data = CommandData.ReadJson(
            await project.EfAsync(["dbcontext", "info", "--json", "--no-build", "--", .. arguments]));
        Assert.Equal("TestApp.BlogContext", data.RootElement.GetProperty("type").GetString());
        Assert.Equal(arguments, File.ReadAllLines(project.FactoryArgumentsPath));

        var rebuilt = await project.EfAsync(["dbcontext", "info", "--json"]);
        Assert.NotEqual(0, rebuilt.ExitCode);
        Assert.Contains("Build failed", rebuilt.StandardOutput);
        project.MarkSuccessful();
    }

    [Theory]
    [InlineData("--project", "--startup-project", "--context", "--verbose")]
    [InlineData("-p", "-s", "-c", "-v")]
    [InlineData(null, null, null, null)]
    public async Task Honors_project_and_reporting_options(
        string? projectOption,
        string? startupProjectOption,
        string? contextOption,
        string? verboseOption)
    {
        await using var project = fixture.CreateProject(
            nameof(Honors_project_and_reporting_options), ToolingProjectLayout.SeparateData);
        const string configuration = "ToolingTest";
        var runtime = RuntimeInformation.RuntimeIdentifier;
        foreach (var ownedProject in project.Projects)
        {
            project.SetProperty(ownedProject, "RuntimeIdentifier", runtime);
        }

        project.WriteSource(
            project.ContextProject, "SecondContext.cs", "public sealed class SecondContext : Microsoft.EntityFrameworkCore.DbContext;");
        await project.RestoreAsync();
        var useConfig = projectOption == null;
        File.WriteAllText(
            Path.Combine(project.DirectoryPath, ".config", "dotnet-ef.json"),
            JsonSerializer.Serialize(new
            {
                project = useConfig ? Path.GetRelativePath(project.DirectoryPath, project.ContextProject) : "missing.csproj",
                startupProject = useConfig ? Path.GetRelativePath(project.DirectoryPath, project.StartupProject) : "missing-startup.csproj",
                context = useConfig ? "BlogContext" : "MissingContext",
                framework = useConfig ? fixture.TargetFramework : "net1.0",
                configuration = useConfig ? configuration : "IgnoredConfiguration",
                runtime = useConfig ? runtime : "ignored-runtime",
                verbose = useConfig,
                noColor = useConfig,
                prefixOutput = useConfig
            }));

        var result = await project.RunDotNetAsync(
            useConfig
                ? ["ef", "dbcontext", "info", "--json"]
                : [
                    "ef", "dbcontext", "info", "--json",
                    projectOption!, project.ContextProject, startupProjectOption!, project.StartupProject,
                    contextOption!, "BlogContext", "--framework", fixture.TargetFramework,
                    "--configuration", configuration, "--runtime", runtime, verboseOption!, "--no-color", "--prefix-output",
                    "--msbuildprojectextensionspath", "obj"
                ]);

        using var data = CommandData.ReadJson(result);
        Assert.Equal("TestApp.BlogContext", data.RootElement.GetProperty("type").GetString());
        Assert.Contains("verbose: Using project", result.StandardOutput);
        Assert.Contains("verbose: Using startup project", result.StandardOutput);
        Assert.Contains($"/property:TargetFramework={fixture.TargetFramework}", result.StandardOutput);
        Assert.DoesNotContain('\u001b', result.StandardOutput);
        Assert.True(File.Exists(project.ProjectPath(
            project.StartupProject, "bin", configuration, fixture.TargetFramework, runtime, "Startup.dll")));
        project.MarkSuccessful();
    }
}
