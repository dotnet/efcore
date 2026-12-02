// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.InteropServices;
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

        if (_runtime!.HasValue() && _arch!.HasValue())
        {
            throw new CommandException(Resources.RuntimeArchConflict);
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

            var publishPath = Path.Combine(directory, "publish");
            var (publishArgs, exe) = BuildPublishArguments(
                _runtime!.HasValue() ? _runtime.Value() : null,
                _arch!.HasValue() ? _arch.Value() : null,
                (string?)AppContext.GetData("RUNTIME_IDENTIFIER"),
                publishPath,
                _selfContained!.HasValue(),
                Configuration!.Value());

            var outputPath = _output!.HasValue()
                ? _output!.Value()!
                : "efbundle" + exe;
            var bundleName = Path.GetFileNameWithoutExtension(outputPath);

            File.WriteAllText(
                Path.Combine(directory, bundleName + ".csproj"),
                projectGenerator.TransformText());

            File.WriteAllText(
                Path.Combine(directory, "Program.cs"),
                programGenerator.TransformText());

            Directory.CreateDirectory(publishPath);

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

    internal static (List<string> PublishArgs, string? ExecutableExtension) BuildPublishArguments(
        string? runtime,
        string? arch,
        string? currentRuntimeIdentifier,
        string publishPath,
        bool selfContained,
        string? configuration)
    {
        var publishArgs = new List<string> { "publish" };

        string? targetRuntimeForOsCheck;
        if (!string.IsNullOrEmpty(arch))
        {
            publishArgs.Add("--arch");
            publishArgs.Add(arch!);
            targetRuntimeForOsCheck = currentRuntimeIdentifier;
        }
        else
        {
            var effectiveRuntime = !string.IsNullOrEmpty(runtime)
                ? runtime!
                : currentRuntimeIdentifier!;
            publishArgs.Add("--runtime");
            publishArgs.Add(effectiveRuntime);
            targetRuntimeForOsCheck = effectiveRuntime;
        }

        string? exe;
        if (targetRuntimeForOsCheck != null)
        {
            var baseLength = targetRuntimeForOsCheck.IndexOfAny(['-', '.', '1', '2', '3', '4', '5', '6', '7', '8', '9', '0']);
            var baseRid = baseLength < 0 ? targetRuntimeForOsCheck : targetRuntimeForOsCheck.Substring(0, baseLength);
            exe = string.Equals(baseRid, "win", StringComparison.OrdinalIgnoreCase)
                ? ".exe"
                : null;
        }
        else
        {
            exe = RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
                ? ".exe"
                : null;
        }

        publishArgs.Add("--output");
        publishArgs.Add(publishPath);

        publishArgs.Add(
            selfContained
                ? "--self-contained"
                : "--no-self-contained");

        if (!string.IsNullOrEmpty(configuration))
        {
            publishArgs.Add("--configuration");
            publishArgs.Add(configuration!);
        }

        return (publishArgs, exe);
    }
}
