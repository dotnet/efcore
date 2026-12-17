// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Reflection;
using System.Runtime.Versioning;
using System.Text.Json;
using Microsoft.DotNet.Cli.CommandLine;
using Microsoft.EntityFrameworkCore.Tools.Commands;
using Microsoft.EntityFrameworkCore.Tools.Properties;
using EFCommand = Microsoft.EntityFrameworkCore.Tools.Commands.RootCommand;

namespace Microsoft.EntityFrameworkCore.Tools;

internal class RootCommand : CommandBase
{
    private CommandLineApplication? _command;
    private CommandOption? _project;
    private CommandOption? _file;
    private CommandOption? _startupProject;
    private CommandOption? _startupFile;
    private CommandOption? _framework;
    private CommandOption? _configuration;
    private CommandOption? _runtime;
    private CommandOption? _noBuild;
    private CommandOption? _help;
    private IList<string>? _args;
    private IList<string>? _applicationArgs;

    public override void Configure(CommandLineApplication command)
    {
        command.FullName = Resources.DotnetEfFullName;
        command.AllowArgumentSeparator = true;

        var options = new ProjectOptions();
        options.Configure(command);

        _project = options.Project;
        _file = options.File;
        _startupProject = options.StartupProject;
        _startupFile = options.StartupFile;
        _framework = options.Framework;
        _configuration = options.Configuration;
        _runtime = options.Runtime;
        _noBuild = options.NoBuild;

        command.VersionOption("--version", GetVersion);
        _help = command.Option("-h|--help", description: null);

        _args = command.RemainingArguments;
        _applicationArgs = command.ApplicationArguments;

        base.Configure(command);

        _command = command;
    }

    protected override int Execute(string[] args)
    {
        if (!ValidateCommand(_command!.Name, _command.FullName, _args!, _help!.HasValue()))
        {
            return 0;
        }

        var config = DotNetEfConfigLoader.Load(Directory.GetCurrentDirectory());
        var projectPath = ResolveOption(_project!, _file!, config?.Project);
        var startupProjectPath = ResolveOption(_startupProject!, _startupFile!, config?.StartupProject);
        var framework = _framework!.Value() ?? config?.Framework;
        var configuration = _configuration!.Value() ?? config?.Configuration;
        var runtime = _runtime!.Value() ?? config?.Runtime;

        if (config?.Verbose == true && !ContainsOption(_args!, "-v", "--verbose"))
        {
            Reporter.IsVerbose = true;
        }

        if (config?.NoColor == true && !ContainsOption(_args!, "--no-color"))
        {
            Reporter.NoColor = true;
        }

        if (config?.PrefixOutput == true && !ContainsOption(_args!, "--prefix-output"))
        {
            Reporter.PrefixOutput = true;
        }

        var (projectFile, startupProjectFile) = ResolveProjects(
            projectPath,
            startupProjectPath);

        Reporter.WriteVerbose(
            IsFileBasedApp(projectFile)
                ? Resources.UsingFileBasedApp(projectFile)
                : Resources.UsingProject(projectFile));
        Reporter.WriteVerbose(
            IsFileBasedApp(startupProjectFile)
                ? Resources.UsingStartupFileBasedApp(startupProjectFile)
                : Resources.UsingStartupProject(startupProjectFile));

        var project = Project.FromFile(
            projectFile,
            framework,
            configuration,
            runtime);
        var startupProject = Project.FromFile(
            startupProjectFile,
            framework,
            configuration,
            runtime);

        var remainingArguments = CreateRemainingArguments(_args!, config, project.ProjectDir!, Reporter.WriteInformation);

        if (!_noBuild!.HasValue())
        {
            Reporter.WriteInformation(Resources.BuildStarted);
            var skipOptimization = ShouldSkipOptimization(_args!);
            startupProject.Build(skipOptimization ? ["/p:EFScaffoldModelStage=none", "/p:EFPrecompileQueriesStage=none"] : null);
            Reporter.WriteInformation(Resources.BuildSucceeded);
        }

        string executable;
        var processArguments = new List<string>();

        var toolsPath = Path.Join(
            Path.GetDirectoryName(typeof(Program).Assembly.Location)!,
            "tools");

        var targetDir = Path.GetFullPath(Path.Combine(startupProject.ProjectDir!, startupProject.OutputPath!));
        var targetPath = Path.Combine(targetDir, project.TargetFileName!);
        var startupTargetPath = Path.Combine(targetDir, startupProject.TargetFileName!);
        var depsFile = ResolveFilePath(
            targetDir,
            startupProject.ProjectDepsFileName,
            startupProject.AssemblyName + ".deps.json");
        var runtimeConfig = ResolveFilePath(
            targetDir,
            startupProject.ProjectRuntimeConfigFileName,
            startupProject.AssemblyName + ".runtimeconfig.json");
        var projectAssetsFile = startupProject.ProjectAssetsFile;

        if (!string.IsNullOrEmpty(startupProject.TargetPlatformIdentifier)
            || HasPlatformInTargetFramework(startupProject.TargetFramework))
        {
            Reporter.WriteWarning(
                Resources.PlatformSpecificProject(startupProject.ProjectName, startupProject.TargetFramework));
        }

        var additionalProbingPaths = new List<string>();

        var targetFramework = new FrameworkName(startupProject.TargetFrameworkMoniker!);
        if (targetFramework.Identifier == ".NETFramework")
        {
            throw new CommandException(
                Resources.NETFrameworkStartupProject(startupProject.ProjectName));
        }

        if (targetFramework.Identifier == ".NETCoreApp")
        {
            if (targetFramework.Version < new Version(5, 0))
            {
                throw new CommandException(
                    Resources.NETCoreApp1StartupProject(startupProject.ProjectName, targetFramework.Version));
            }

            executable = "dotnet";
            processArguments.Add("exec");
            processArguments.Add("--depsfile");
            processArguments.Add(depsFile);

            if (!string.IsNullOrEmpty(projectAssetsFile))
            {
                using var file = File.OpenRead(projectAssetsFile);
                using var reader = JsonDocument.Parse(file);
                var projectAssets = reader.RootElement;
                var packageFolders = projectAssets.GetProperty("packageFolders")
                    .EnumerateObject().Select(p => Path.TrimEndingDirectorySeparator(p.Name)).ToList();

                foreach (var packageFolder in packageFolders)
                {
                    processArguments.Add("--additionalprobingpath");
                    processArguments.Add(packageFolder);
                }

                additionalProbingPaths = packageFolders;
            }

            if (File.Exists(runtimeConfig))
            {
                processArguments.Add("--runtimeconfig");
                processArguments.Add(runtimeConfig);
            }
            else if (!string.IsNullOrEmpty(startupProject.RuntimeFrameworkVersion))
            {
                processArguments.Add("--fx-version");
                processArguments.Add(startupProject.RuntimeFrameworkVersion);
            }

            processArguments.Add(Path.Join(toolsPath, "net", "ef.dll"));
        }
        else if (targetFramework.Identifier == ".NETStandard")
        {
            throw new CommandException(Resources.NETStandardStartupProject(startupProject.ProjectName));
        }
        else
        {
            throw new CommandException(
                Resources.UnsupportedFramework(startupProject.ProjectName, targetFramework.Identifier));
        }

        processArguments.AddRange(remainingArguments);
        processArguments.Add("--assembly");
        processArguments.Add(targetPath);
        processArguments.Add("--project");
        processArguments.Add(projectFile);
        processArguments.Add("--startup-assembly");
        processArguments.Add(startupTargetPath);
        processArguments.Add("--startup-project");
        processArguments.Add(startupProjectFile);
        processArguments.Add("--project-dir");
        processArguments.Add(project.ProjectDir!);
        processArguments.Add("--root-namespace");
        processArguments.Add(project.RootNamespace!);
        processArguments.Add("--language");
        processArguments.Add(project.Language!);
        processArguments.Add("--framework");
        processArguments.Add(startupProject.TargetFramework!);

        var designAssembly = startupProject.DesignAssembly;
        if (!string.IsNullOrEmpty(designAssembly))
        {
            processArguments.Add("--design-assembly");
            processArguments.Add(designAssembly);
        }

        if (configuration != null)
        {
            processArguments.Add("--configuration");
            processArguments.Add(configuration);
        }

        if (string.Equals(project.Nullable, "enable", StringComparison.OrdinalIgnoreCase)
            || string.Equals(project.Nullable, "annotations", StringComparison.OrdinalIgnoreCase))
        {
            processArguments.Add("--nullable");
        }

        processArguments.Add("--working-dir");
        processArguments.Add(Directory.GetCurrentDirectory());

        if (Reporter.IsVerbose)
        {
            processArguments.Add("--verbose");
        }

        if (Reporter.NoColor)
        {
            processArguments.Add("--no-color");
        }

        if (Reporter.PrefixOutput)
        {
            processArguments.Add("--prefix-output");
        }

        // Only `migrations bundle` understands these (it launches a child ef.dll for DbContext discovery);
        // every other ef.dll command rejects unrecognized options.
        var commands = _args!.TakeWhile(a => a[0] != '-').ToList();
        if (IsMigrationsBundle(commands))
        {
            processArguments.AddRange(GetBundleHostArgs(depsFile, runtimeConfig, startupProject.RuntimeFrameworkVersion, additionalProbingPaths));
        }

        if (_applicationArgs!.Any())
        {
            processArguments.Add("--");
            processArguments.AddRange(_applicationArgs!);
        }

        return Exe.Run(executable, processArguments, startupProject.ProjectDir);
    }

    internal static bool IsMigrationsBundle(IReadOnlyList<string> commands)
        => commands.Count >= 2
            && string.Equals(commands[0], "migrations", StringComparison.OrdinalIgnoreCase)
            && string.Equals(commands[1], "bundle", StringComparison.OrdinalIgnoreCase);

    // The startup project's host context, forwarded so `migrations bundle` can launch its out-of-process
    // discovery child the same way this tool launched ef.dll. See https://github.com/dotnet/efcore/issues/25555.
    internal static IReadOnlyList<string> GetBundleHostArgs(
        string depsFile,
        string runtimeConfig,
        string? runtimeFrameworkVersion,
        IReadOnlyList<string> additionalProbingPaths)
    {
        var args = new List<string>();

        if (File.Exists(depsFile))
        {
            args.Add("--deps-file");
            args.Add(depsFile);
        }

        if (File.Exists(runtimeConfig))
        {
            args.Add("--runtime-config");
            args.Add(runtimeConfig);
        }
        else if (!string.IsNullOrEmpty(runtimeFrameworkVersion))
        {
            // Mirrors the host --fx-version so the child can pin the same shared framework when there is
            // no runtimeconfig.json.
            args.Add("--runtime-framework-version");
            args.Add(runtimeFrameworkVersion);
        }

        foreach (var additionalProbingPath in additionalProbingPaths)
        {
            args.Add("--additional-probing-path");
            args.Add(additionalProbingPath);
        }

        return args;
    }

    private static (string ProjectPath, string StartupProjectPath) ResolveProjects(
        string? projectPath,
        string? startupProjectPath)
    {
        var projects = ResolveProjects(projectPath);
        var startupProjects = ResolveProjects(startupProjectPath);

        if (projects.Count > 1)
        {
            throw new CommandException(
                projectPath != null
                    ? Resources.MultipleProjectsInDirectory(projectPath)
                    : Resources.MultipleProjects);
        }

        if (startupProjects.Count > 1)
        {
            throw new CommandException(
                startupProjectPath != null
                    ? Resources.MultipleProjectsInDirectory(startupProjectPath)
                    : Resources.MultipleStartupProjects);
        }

        if (projectPath != null
            && projects.Count == 0)
        {
            throw new CommandException(Resources.NoProjectInDirectory(projectPath));
        }

        if (startupProjectPath != null
            && startupProjects.Count == 0)
        {
            throw new CommandException(Resources.NoProjectInDirectory(startupProjectPath));
        }

        if (projectPath == null
            && startupProjectPath == null)
        {
            return projects.Count == 0
                ? throw new CommandException(Resources.NoProject)
                : (projects[0], startupProjects[0]);
        }

        if (projects.Count == 0)
        {
            return (startupProjects[0], startupProjects[0]);
        }

        if (startupProjects.Count == 0)
        {
            return (projects[0], projects[0]);
        }

        return (projects[0], startupProjects[0]);
    }

    internal static string? ResolveOption(
        CommandOption primary,
        CommandOption alias,
        string? configValue)
        => primary.HasValue() && alias.HasValue()
            ? throw new CommandException(
                Resources.MutuallyExclusiveOptions(primary.LongName!, alias.LongName!))
            : alias.Value() ?? primary.Value() ?? configValue;

    private static List<string> ResolveProjects(string? path)
    {
        if (path == null)
        {
            path = Directory.GetCurrentDirectory();
        }
        else
        {
            path = Path.GetFullPath(path);

            if (!Directory.Exists(path)) // It's not a directory
            {
                return [path];
            }
        }

        var projectFiles = Directory.EnumerateFiles(path, "*.*proj", SearchOption.TopDirectoryOnly)
            .Where(f => !string.Equals(Path.GetExtension(f), ".xproj", StringComparison.OrdinalIgnoreCase))
            .Take(2).ToList();

        return projectFiles;
    }

    private static bool IsFileBasedApp(string file)
        => string.Equals(Path.GetExtension(file), ".cs", StringComparison.OrdinalIgnoreCase);

    internal static string? ResolveContext(IList<string> args, string? configValue)
        => configValue != null
            && AppliesToContext(args)
            && !ContainsOption(args, "-c", "--context")
                ? configValue
                : null;

    // The configured output directory is the default --output-dir for every command that has one: the commands that add a
    // migration and the dbcontext commands that generate code. The command that removes a migration only needs it to find
    // files outside the project directory: it searches the project directory anyway, and its --output-dir requires EF Core 12.
    internal static string? ResolveOutputDir(IList<string> args, string? configValue, string projectDir)
        => configValue != null
            && args.Count >= 2
            && (IsCommand(args, "migrations", "add")
                || (IsCommand(args, "migrations", "remove") && !IsInDirectory(projectDir, configValue))
                || (IsCommand(args, "database", "update") && ContainsOption(args, "--add"))
                || IsCommand(args, "dbcontext", "scaffold")
                || IsCommand(args, "dbcontext", "optimize"))
            && !ContainsOption(args, "-o", "--output-dir")
                ? configValue
                : null;

    // Resolves the path the same way as ef.dll resolves --output-dir: against the project directory.
    internal static bool IsInDirectory(string directory, string path)
    {
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
        var fullPath = Path.GetFullPath(Path.Combine(root, path));
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

        return string.Equals(fullPath, root, comparison)
            || fullPath.StartsWith(
                Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar,
                comparison);
    }

    internal static List<string> CreateRemainingArguments(
        IList<string> args,
        DotNetEfConfig? config,
        string projectDir,
        Action<string> writeInformation)
    {
        var remainingArguments = new List<string>(args);

        var context = ResolveContext(args, config?.Context);
        if (context != null)
        {
            remainingArguments.Add("--context");
            remainingArguments.Add(context);
        }

        var outputDir = ResolveOutputDir(args, config?.OutputDir, projectDir);
        if (outputDir != null)
        {
            writeInformation(Resources.UsingOutputDir(outputDir, config!.Path));
            remainingArguments.Add("--output-dir");
            remainingArguments.Add(outputDir);
        }

        return remainingArguments;
    }

    private static bool AppliesToContext(IList<string> args)
        => args.Count >= 2
            && (args[0], args[1]) switch
            {
                ("database", "drop") => true,
                ("database", "update") => true,
                ("dbcontext", "info") => true,
                ("dbcontext", "optimize") => true,
                ("dbcontext", "script") => true,
                ("migrations", "add") => true,
                ("migrations", "bundle") => true,
                ("migrations", "has-pending-model-changes") => true,
                ("migrations", "list") => true,
                ("migrations", "remove") => true,
                ("migrations", "script") => true,
                _ => false
            };

    // Command names are not case-sensitive, unlike option names.
    private static bool IsCommand(IList<string> args, string command, string subcommand)
        => string.Equals(args[0], command, StringComparison.OrdinalIgnoreCase)
            && string.Equals(args[1], subcommand, StringComparison.OrdinalIgnoreCase);

    private static bool ContainsOption(
        IList<string> args,
        params string[] names)
        => args.Any(argument => names.Any(name => string.Equals(argument, name, StringComparison.Ordinal)
            || argument.StartsWith(name + "=", StringComparison.Ordinal)
            || argument.StartsWith(name + ":", StringComparison.Ordinal)));

    internal static bool ShouldSkipOptimization(IList<string> args)
        => args.Count > 2
            && args[0] == "dbcontext"
            && args[1] == "optimize"
            && !args.Any(a => a == "--no-scaffold");

    internal static string ResolveFilePath(string directory, string? fileName, string fallbackFileName)
        => Path.Combine(
            directory,
            string.IsNullOrEmpty(fileName)
                ? fallbackFileName
                : fileName);

    private static string GetVersion()
        => typeof(RootCommand).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!
            .InformationalVersion;

    private static bool HasPlatformInTargetFramework(string? targetFramework)
    {
        if (string.IsNullOrEmpty(targetFramework))
        {
            return false;
        }

        // Check for netX.Y-Z form (e.g. net8.0-windows10.0.19041.0)
        var dashIndex = targetFramework.IndexOf('-');
        return dashIndex > 0 && dashIndex < targetFramework.Length - 1;
    }

    internal static bool ValidateCommand(
        string? name,
        string? fullName,
        IList<string> remainingArgs,
        bool help)
    {
        var app = new CommandLineApplication { Name = name };

        new EFCommand().Configure(app);

        app.FullName = fullName;

        var stack = new Stack<CommandLineApplication>();
        stack.Push(app);
        while (stack.Count > 0)
        {
            var current = stack.Pop();
            if (current.Commands.Count == 0)
            {
                current.OnExecute(_ => 0);
            }
            else
            {
                foreach (var subcommand in current.Commands)
                {
                    stack.Push(subcommand);
                }
            }
        }

        // Help only needs the command path; anything after it isn't validated, so `--help` still wins over bad options.
        var args = help
            ? [.. remainingArgs.TakeWhile(a => !a.StartsWith("-", StringComparison.Ordinal)), "--help"]
            : remainingArgs.ToArray();

        app.Execute(args);

        return !app.IsShowingInformation;
    }
}
