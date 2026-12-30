// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Internal;
using Microsoft.EntityFrameworkCore.Tools.Properties;

namespace Microsoft.EntityFrameworkCore.Tools.Commands;

// ReSharper disable once ArrangeTypeModifiers
internal partial class DbContextOptimizeCommand
{
    protected override void Validate()
    {
        base.Validate();

        if (_noScaffold!.HasValue()
            && !_precompileQueries!.HasValue())
        {
            throw new CommandException(Resources.MissingConditionalOption(_precompileQueries.LongName, _noScaffold.LongName));
        }

        if (_noScaffold.HasValue()
            && _fullyQualifyTypes!.HasValue())
        {
            throw new CommandException(Resources.NoScaffoldFullyQualifyTypesConflict);
        }

        if (_allowPartial!.HasValue()
            && !_precompileQueries!.HasValue())
        {
            throw new CommandException(Resources.MissingConditionalOption(_precompileQueries.LongName, _allowPartial.LongName));
        }

        if (_precompileQueries!.HasValue())
        {
            Reporter.WriteWarning(Resources.PrecompileQueriesWarning);
        }

        if (_nativeAot!.HasValue())
        {
            Reporter.WriteWarning(Resources.NativeAotWarning);
        }
    }

    protected override int Execute(string[] args)
    {
        using var executor = CreateExecutor(args);
        if (new SemanticVersionComparer().Compare(executor.EFCoreVersion, "6.0.0") < 0)
        {
            throw new CommandException(Resources.VersionRequired("6.0.0"));
        }

        if ((_precompileQueries!.HasValue() || _nativeAot!.HasValue())
            && new SemanticVersionComparer().Compare(executor.EFCoreVersion, "9.0.0") < 0)
        {
            throw new CommandException(Resources.VersionRequired("9.0.0"));
        }

        if ((_fullyQualifyTypes!.HasValue() || _allowPartial!.HasValue())
            && new SemanticVersionComparer().Compare(executor.EFCoreVersion, "12.0.0") < 0)
        {
            throw new CommandException(Resources.VersionRequired("12.0.0"));
        }

        var result = executor.OptimizeContext(
            _outputDir!.Value(),
            _namespace!.Value(),
            Context!.Value(),
            _suffix!.Value() ?? "",
            !_noScaffold!.HasValue(),
            _precompileQueries!.HasValue(),
            _nativeAot!.HasValue(),
            _langVersion!.Value(),
            _fullyQualifyTypes.HasValue(),
            _allowPartial!.HasValue());

        if (result != null)
        {
            ReportResults(result);
        }

        return base.Execute(args);
    }

    private static void ReportResults(IEnumerable<string> generatedFiles)
    {
        foreach (var file in generatedFiles)
        {
            Reporter.WriteData(file);
        }
    }
}
