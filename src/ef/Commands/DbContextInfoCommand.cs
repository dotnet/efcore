// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using Microsoft.EntityFrameworkCore.Internal;
using Microsoft.EntityFrameworkCore.Tools.Properties;

namespace Microsoft.EntityFrameworkCore.Tools.Commands;

// ReSharper disable once ArrangeTypeModifiers
internal partial class DbContextInfoCommand
{
    protected override int Execute(string[] args)
    {
        using var executor = CreateExecutor(args);
        if (Context!.Value() == "*")
        {
            if (new SemanticVersionComparer().Compare(executor.EFCoreVersion, "12.0.0") < 0)
            {
                throw new CommandException(Resources.VersionRequired("12.0.0"));
            }

            var results = executor.GetContextInfos().ToList();

            if (_json!.HasValue())
            {
                ReportJsonArray(results);
            }
            else
            {
                for (var i = 0; i < results.Count; i++)
                {
                    if (i > 0)
                    {
                        Reporter.WriteData("");
                    }

                    ReportResult(results[i]);
                }
            }
        }
        else
        {
            var result = executor.GetContextInfo(Context!.Value());

            if (_json!.HasValue())
            {
                ReportJsonResult(result);
            }
            else
            {
                ReportResult(result);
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
            Reporter.WriteData("    \"type\": " + Json.Literal(result["Type"] as string) + ",");
            Reporter.WriteData("    \"providerName\": " + Json.Literal(result["ProviderName"] as string) + ",");
            Reporter.WriteData("    \"databaseName\": " + Json.Literal(result["DatabaseName"] as string) + ",");
            Reporter.WriteData("    \"dataSource\": " + Json.Literal(result["DataSource"] as string) + ",");
            Reporter.WriteData("    \"options\": " + Json.Literal(result["Options"] as string));
            Reporter.WriteData("  }" + (i + 1 < results.Count ? "," : ""));
        }

        Reporter.WriteData("]");
    }

    private static void ReportJsonResult(IDictionary result)
    {
        Reporter.WriteData("{");
        Reporter.WriteData("  \"type\": " + Json.Literal(result["Type"] as string) + ",");
        Reporter.WriteData("  \"providerName\": " + Json.Literal(result["ProviderName"] as string) + ",");
        Reporter.WriteData("  \"databaseName\": " + Json.Literal(result["DatabaseName"] as string) + ",");
        Reporter.WriteData("  \"dataSource\": " + Json.Literal(result["DataSource"] as string) + ",");
        Reporter.WriteData("  \"options\": " + Json.Literal(result["Options"] as string));
        Reporter.WriteData("}");
    }

    private static void ReportResult(IDictionary result)
    {
        Reporter.WriteData(Resources.DbContextType(result["Type"]));
        Reporter.WriteData(Resources.ProviderName(result["ProviderName"]));
        Reporter.WriteData(Resources.DatabaseName(result["DatabaseName"]));
        Reporter.WriteData(Resources.DataSource(result["DataSource"]));
        Reporter.WriteData(Resources.Options(result["Options"]));
    }
}
