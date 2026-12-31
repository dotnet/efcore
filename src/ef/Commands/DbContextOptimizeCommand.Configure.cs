// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.DotNet.Cli.CommandLine;
using Microsoft.EntityFrameworkCore.Tools.Properties;

namespace Microsoft.EntityFrameworkCore.Tools.Commands;

internal partial class DbContextOptimizeCommand : ContextCommandBase
{
    private CommandOption? _outputDir;
    private CommandOption? _namespace;
    private CommandOption? _suffix;
    private CommandOption? _noScaffold;
    private CommandOption? _precompileQueries;
    private CommandOption? _nativeAot;
    private CommandOption? _langVersion;
    private CommandOption? _fullyQualifyTypes;
    private CommandOption? _allowPartial;

    public override void Configure(CommandLineApplication command)
    {
        command.Description = Resources.DbContextOptimizeDescription;

        _outputDir = command.Option("-o|--output-dir <PATH>", Resources.OutputDirDescription);
        _namespace = command.Option("-n|--namespace <NAMESPACE>", Resources.NamespaceDescription);
        _suffix = command.Option("--suffix <SUFFIX>", Resources.SuffixDescription);
        _noScaffold = command.Option("--no-scaffold", Resources.NoScaffoldDescription);
        _precompileQueries = command.Option("--precompile-queries", Resources.PrecompileQueriesDescription);
        _nativeAot = command.Option("--nativeaot", Resources.NativeAotDescription);
        _langVersion = command.Option("--lang-version|--langversion <VERSION>", Resources.LanguageVersionDescription);
        _fullyQualifyTypes = command.Option("-q|--fully-qualify-types", Resources.FullyQualifyTypesDescription);
        _allowPartial = command.Option("--allow-partial", Resources.AllowPartialDescription);

        base.Configure(command);
    }
}
