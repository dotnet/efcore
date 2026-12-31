// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using Microsoft.EntityFrameworkCore.Internal;
using Microsoft.EntityFrameworkCore.Tools.Properties;

namespace Microsoft.EntityFrameworkCore.Tools.Commands;

// ReSharper disable once ArrangeTypeModifiers
internal partial class MigrationsRemoveCommand
{
    protected override void Validate()
    {
        base.Validate();

        if (_offline!.HasValue() && _force!.HasValue())
        {
            throw new CommandException(Resources.OfflineForceConflict);
        }
    }

    protected override int Execute(string[] args)
    {
        using var executor = CreateExecutor(args);
        if ((_outputDir!.HasValue() || Context!.Value() == "*")
            && new SemanticVersionComparer().Compare(executor.EFCoreVersion, "12.0.0") < 0)
        {
            throw new CommandException(Resources.VersionRequired("12.0.0"));
        }

        if (Context!.Value() == "*")
        {
            var results = executor.RemoveMigrations(
                _force!.HasValue(), _offline!.HasValue(), _connection!.Value(), _outputDir!.Value()).ToList();

            if (_json!.HasValue())
            {
                ReportJsonArray(results);
            }
        }
        else
        {
            var result = executor.RemoveMigration(
                Context!.Value(), _force!.HasValue(), _offline!.HasValue(), _connection!.Value(), _outputDir!.Value());

            if (_json!.HasValue())
            {
                ReportJsonResults(result);
            }
        }

        return base.Execute(args);
    }

    private static void ReportJsonArray(IReadOnlyList<IDictionary> results)
    {
        Reporter.WriteData("[");
        for (var i = 0; i < results.Count; i++)
        {
            var result = results[i];
            Reporter.WriteData("  {");
            Reporter.WriteData("    \"context\": " + Json.Literal(result["Context"] as string) + ",");
            Reporter.WriteData("    \"migrationFile\": " + Json.Literal(result["MigrationFile"] as string) + ",");
            Reporter.WriteData("    \"metadataFile\": " + Json.Literal(result["MetadataFile"] as string) + ",");
            Reporter.WriteData("    \"snapshotFile\": " + Json.Literal(result["SnapshotFile"] as string));
            Reporter.WriteData("  }" + (i + 1 < results.Count ? "," : ""));
        }

        Reporter.WriteData("]");
    }

    private static void ReportJsonResults(IDictionary result)
    {
        Reporter.WriteData("{");
        Reporter.WriteData("  \"migrationFile\": " + Json.Literal(result["MigrationFile"] as string) + ",");
        Reporter.WriteData("  \"metadataFile\": " + Json.Literal(result["MetadataFile"] as string) + ",");
        Reporter.WriteData("  \"snapshotFile\": " + Json.Literal(result["SnapshotFile"] as string));
        Reporter.WriteData("}");
    }
}
