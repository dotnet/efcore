// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.DotNet.Cli.CommandLine;
using Microsoft.EntityFrameworkCore.Internal;
using Microsoft.EntityFrameworkCore.Tools.Generators;
using Microsoft.EntityFrameworkCore.Tools.Properties;

namespace Microsoft.EntityFrameworkCore.Tools.Commands;

internal partial class MigrationsBundleCommand
{
    private CommandOption? _depsFile;
    private CommandOption? _runtimeConfig;
    private CommandOption? _fxVersion;
    private CommandOption? _additionalProbingPaths;

    // Host context forwarded by dotnet-ef so the out-of-process DbContext discovery child can be
    // launched the same way as this process. See https://github.com/dotnet/efcore/issues/25555.
    partial void ConfigureHostOptions(CommandLineApplication command)
    {
        _depsFile = command.Option("--deps-file <PATH>", Resources.DepsFileDescription);
        _runtimeConfig = command.Option("--runtime-config <PATH>", Resources.RuntimeConfigDescription);
        _fxVersion = command.Option("--runtime-framework-version <VERSION>", Resources.RuntimeFrameworkVersionDescription);
        _additionalProbingPaths = command.Option(
            "--additional-probing-path <PATH>", Resources.AdditionalProbingPathDescription, CommandOptionType.MultipleValue);
    }

    protected override void Validate()
    {
        base.Validate();

        if (!Project!.HasValue())
        {
            throw new CommandException(Resources.MissingOption(Project.LongName));
        }

        if (!StartupProject!.HasValue())
        {
            throw new CommandException(Resources.MissingOption(StartupProject.LongName));
        }

        if (!Framework!.HasValue())
        {
            throw new CommandException(Resources.MissingOption(Framework.LongName));
        }
    }

    protected override int Execute(string[] args)
    {
        string? version;
        using (var executor = CreateExecutor(args))
        {
            // Reads the design assembly only (NuGet cache); does not load — or lock — the app assembly.
            version = executor.EFCoreVersion;
            if (new SemanticVersionComparer().Compare(version, "6.0.0") < 0)
            {
                throw new CommandException(Resources.VersionRequired("6.0.0"));
            }
        }

        if (Context!.Value() == "*")
        {
            throw new CommandException(Resources.WildcardNotSupported);
        }

        // Discover the DbContext type in a SEPARATE process so the target assembly is not loaded
        // (and on Windows, not locked) by this process when it later runs `dotnet publish`.
        // See https://github.com/dotnet/efcore/issues/25555.
        var context = DiscoverContextType(args);

        Reporter.WriteInformation(Resources.BuildBundleStarted);

        var projectGenerator = new BundleProjectGenerator
        {
            Session = new Dictionary<string, object>
            {
                ["TargetFramework"] = Framework!.Value()!,
                ["EFCoreVersion"] = version!,
                ["Project"] = Project!.Value()!,
                ["StartupProject"] = StartupProject!.Value()!
            }
        };
        projectGenerator.Initialize();

        var assembly = Path.GetFileNameWithoutExtension(Assembly!.Value()!);
        var startupAssembly = StartupAssembly!.HasValue()
            ? Path.GetFileNameWithoutExtension(StartupAssembly.Value()!)
            : assembly;

        var programGenerator = new BundleProgramGenerator
        {
            Session = new Dictionary<string, object>
            {
                ["ContextType"] = context,
                ["Assembly"] = assembly,
                ["StartupAssembly"] = startupAssembly
            }
        };
        programGenerator.Initialize();

#if NET10_0_OR_GREATER
        var tempDirectory = Directory.CreateTempSubdirectory().FullName;
#else
        var tempDirectory = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(tempDirectory);
#endif
        try
        {
            var directory = tempDirectory;

            var globalJson = default(string);
            var nugetConfigs = new Stack<string>();

            var searchPath = WorkingDir!.Value()!;
            do
            {
                foreach (var file in Directory.EnumerateFiles(searchPath))
                {
                    var fileName = Path.GetFileName(file);
                    if (fileName.Equals("NuGet.Config", StringComparison.OrdinalIgnoreCase))
                    {
                        nugetConfigs.Push(file);
                    }
                    else if (globalJson == null
                             && fileName.Equals("global.json", StringComparison.OrdinalIgnoreCase))
                    {
                        globalJson = file;
                    }
                }

                searchPath = Path.GetDirectoryName(searchPath);
            }
            while (searchPath != null);

            while (nugetConfigs.Count > 1)
            {
                var nugetConfig = nugetConfigs.Pop();
                File.Copy(nugetConfig, Path.Combine(directory, Path.GetFileName(nugetConfig)));

                directory = Path.Combine(directory, Path.GetRandomFileName());
                Directory.CreateDirectory(directory);
            }

            if (globalJson != null)
            {
                File.Copy(globalJson, Path.Combine(directory, Path.GetFileName(globalJson)));
            }

            if (nugetConfigs.Count > 0)
            {
                var nugetConfig = nugetConfigs.Pop();
                File.Copy(nugetConfig, Path.Combine(directory, Path.GetFileName(nugetConfig)));
            }

            var publishArgs = new List<string> { "publish" };

            var runtime = _runtime!.HasValue()
                ? _runtime!.Value()!
                : (string)AppContext.GetData("RUNTIME_IDENTIFIER")!;
            publishArgs.Add("--runtime");
            publishArgs.Add(runtime);

            var exe = GetExecutableExtension(runtime);

            var outputPath = _output!.HasValue()
                ? _output!.Value()!
                : "efbundle" + exe;
            var bundleName = GetBundleName(outputPath, exe, Project!.Value()!, StartupProject.Value()!);

            File.WriteAllText(
                Path.Combine(directory, bundleName + ".csproj"),
                projectGenerator.TransformText());

            File.WriteAllText(
                Path.Combine(directory, "Program.cs"),
                programGenerator.TransformText());

            var publishPath = Path.Combine(directory, "publish");
            publishArgs.Add("--output");
            publishArgs.Add(publishPath);
            Directory.CreateDirectory(publishPath);

            publishArgs.Add(
                _selfContained!.HasValue()
                    ? "--self-contained"
                    : "--no-self-contained");

            var configuration = Configuration!.Value();
            if (!string.IsNullOrEmpty(configuration))
            {
                publishArgs.Add("--configuration");
                publishArgs.Add(configuration!);
            }

            if (_publishArgs!.HasValue())
            {
                publishArgs.AddRange(Exe.SplitArguments(_publishArgs.Value()!, WorkingDir!.Value()!));
            }

            var exitCode = Exe.Run("dotnet", publishArgs, directory, handleOutput: Reporter.WriteVerbose);
            if (exitCode != 0)
            {
                throw new CommandException(Resources.BuildBundleFailed);
            }

            var destination = Path.GetFullPath(Path.Combine(WorkingDir!.Value()!, outputPath));
            if (File.Exists(destination))
            {
                if (!_force!.HasValue())
                {
                    throw new CommandException(Resources.FileExists(destination));
                }

                File.Delete(destination);
            }

            var destinationDir = Path.GetDirectoryName(destination);
            if (!string.IsNullOrWhiteSpace(destinationDir))
            {
                Directory.CreateDirectory(destinationDir);
            }

            File.Move(
                Path.Combine(publishPath, bundleName + exe),
                destination);

            Reporter.WriteInformation(Resources.BuildBundleSucceeded(destination));

            var startupProjectDir = Path.GetDirectoryName(StartupProject.Value())!;
            if (File.Exists(Path.Combine(startupProjectDir, "appsettings.json")))
            {
                Reporter.WriteWarning(Resources.AppSettingsTip);
            }
        }
        finally
        {
            Directory.Delete(tempDirectory, recursive: true);
        }

        return base.Execute(args);
    }

    internal static string? GetExecutableExtension(string runtime)
    {
        var baseLength = runtime.IndexOfAny(['-', '.', '1', '2', '3', '4', '5', '6', '7', '8', '9', '0']);
        var baseRid = baseLength < 0 ? runtime : runtime.Substring(0, baseLength);
        return string.Equals(baseRid, "win", StringComparison.OrdinalIgnoreCase)
            ? ".exe"
            : null;
    }

    internal static string GetBundleName(
        string outputPath,
        string? executableExtension,
        string project,
        string startupProject)
    {
        var bundleName = Path.GetFileName(outputPath);
        if (executableExtension != null
            && bundleName.EndsWith(executableExtension, StringComparison.OrdinalIgnoreCase)
            && bundleName.Length > executableExtension.Length)
        {
            bundleName = bundleName.Substring(0, bundleName.Length - executableExtension.Length);
        }

        var projectName = Path.GetFileNameWithoutExtension(project);
        var startupProjectName = Path.GetFileNameWithoutExtension(startupProject);
        while (string.Equals(bundleName, projectName, StringComparison.OrdinalIgnoreCase)
            || string.Equals(bundleName, startupProjectName, StringComparison.OrdinalIgnoreCase))
        {
            bundleName += ".Bundle";
        }

        return bundleName;
    }
}
