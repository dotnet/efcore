// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#if !NET
using System.Configuration;
#endif
using System.Reflection;
using Microsoft.DotNet.Cli.CommandLine;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Internal;
using Microsoft.EntityFrameworkCore.Tools.Properties;

namespace Microsoft.EntityFrameworkCore.Tools.Commands;

internal abstract class ProjectCommandBase : EFCommandBase
{
    private CommandOption? _dataDir;
    private CommandOption? _projectDir;
    private CommandOption? _rootNamespace;
    private CommandOption? _language;
    private CommandOption? _nullable;
    private CommandOption? _designAssembly;

    protected CommandOption? Assembly { get; private set; }
    protected CommandOption? Project { get; private set; }
    protected CommandOption? StartupAssembly { get; private set; }
    protected CommandOption? StartupProject { get; private set; }
    protected CommandOption? WorkingDir { get; private set; }

    // Relative --output paths are resolved against the working directory (the directory the tool was invoked from),
    // unlike --output-dir, which is resolved against the project directory.
    internal static string ResolveOutputPath(string output, string? workingDir)
        => Path.GetFullPath(string.IsNullOrEmpty(workingDir) ? output : Path.Combine(workingDir, output));
    protected CommandOption? Framework { get; private set; }
    protected CommandOption? StartupFramework { get; private set; }
    protected CommandOption? Configuration { get; private set; }

    public override void Configure(CommandLineApplication command)
    {
        command.AllowArgumentSeparator = true;

        Assembly = command.Option("-a|--assembly <PATH>", Resources.AssemblyDescription);
        Project = command.Option("--project <PATH>", Resources.ProjectDescription);
        StartupAssembly = command.Option("-s|--startup-assembly <PATH>", Resources.StartupAssemblyDescription);
        StartupProject = command.Option("--startup-project <PATH>", Resources.StartupProjectDescription);
        _dataDir = command.Option("--data-dir <PATH>", Resources.DataDirDescription);
        _projectDir = command.Option("--project-dir <PATH>", Resources.ProjectDirDescription);
        _rootNamespace = command.Option("--root-namespace <NAMESPACE>", Resources.RootNamespaceDescription);
        _language = command.Option("--language <LANGUAGE>", Resources.LanguageDescription);
        _nullable = command.Option("--nullable", Resources.NullableDescription);
        WorkingDir = command.Option("--working-dir <PATH>", Resources.WorkingDirDescription);
        Framework = command.Option("--framework <FRAMEWORK>", Resources.FrameworkDescription);
        StartupFramework = command.Option("--startup-framework <FRAMEWORK>", Resources.StartupFrameworkDescription);
        Configuration = command.Option("--configuration <CONFIGURATION>", Resources.ConfigurationDescription);
        _designAssembly = command.Option("--design-assembly <PATH>", Resources.DesignAssemblyDescription);

        base.Configure(command);
    }

    protected IReadOnlyList<string> GetCommonProjectArgs()
    {
        var args = new List<string>();

        void AddValue(CommandOption? option, string name)
        {
            if (option!.HasValue())
            {
                args.Add(name);
                args.Add(option.Value()!);
            }
        }

        AddValue(Assembly, "--assembly");
        AddValue(StartupAssembly, "--startup-assembly");
        AddValue(Project, "--project");
        AddValue(StartupProject, "--startup-project");
        AddValue(_dataDir, "--data-dir");
        AddValue(_projectDir, "--project-dir");
        AddValue(_rootNamespace, "--root-namespace");
        AddValue(_language, "--language");
        if (_nullable!.HasValue())
        {
            args.Add("--nullable");
        }

        AddValue(WorkingDir, "--working-dir");
        AddValue(Framework, "--framework");
        AddValue(StartupFramework, "--startup-framework");
        AddValue(Configuration, "--configuration");
        AddValue(_designAssembly, "--design-assembly");

        return args;
    }

    protected override void Validate()
    {
        base.Validate();

        if (!Assembly!.HasValue())
        {
            throw new CommandException(Resources.MissingOption(Assembly.LongName));
        }

        if (!File.Exists(Assembly.Value()))
        {
            throw new CommandException(Resources.FileNotFound(Assembly.Value()));
        }

        if (StartupAssembly!.HasValue() && !File.Exists(StartupAssembly.Value()))
        {
            throw new CommandException(Resources.FileNotFound(StartupAssembly.Value()));
        }

        if (StartupFramework!.HasValue() && !StartupProject!.HasValue())
        {
            throw new CommandException(Resources.MissingOption(StartupProject.LongName));
        }
    }

    protected IOperationExecutor CreateExecutor(string[] remainingArguments)
    {
        try
        {
            var reportHandler = new OperationReportHandler(
                Reporter.WriteError,
                Reporter.WriteWarning,
                Reporter.WriteInformation,
                Reporter.WriteVerbose);

            var executor = new ReflectionOperationExecutor(
                Assembly!.Value()!,
                StartupAssembly!.Value(),
                _designAssembly!.Value(),
                Project!.Value(),
                _projectDir!.Value(),
                _dataDir!.Value(),
                _rootNamespace!.Value(),
                _language!.Value(),
                _nullable!.HasValue(),
                Framework!.Value(),
                remainingArguments,
                reportHandler);

            if (StartupFramework!.HasValue()
                && new SemanticVersionComparer().Compare(executor.EFCoreVersion, "12.0.0") < 0)
            {
                executor.Dispose();
                throw new CommandException(Resources.VersionRequired("12.0.0"));
            }

            return executor;
        }
        catch (FileNotFoundException ex)
            when (ex.FileName != null
                  && new AssemblyName(ex.FileName).Name == OperationExecutorBase.DesignAssemblyName)
        {
            throw new CommandException(
                Resources.DesignNotFound(
                    Path.GetFileNameWithoutExtension(
                        StartupAssembly!.HasValue() ? StartupAssembly.Value() : Assembly!.Value())),
                ex);
        }
    }
}
