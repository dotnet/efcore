// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Internal;
using Microsoft.EntityFrameworkCore.Tools.Properties;

namespace Microsoft.EntityFrameworkCore.Tools.Commands;

// ReSharper disable once ArrangeTypeModifiers
internal partial class DatabaseDropCommand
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

            if (_dryRun!.HasValue() || !_force!.HasValue())
            {
                var infos = executor.GetContextInfos(_connection!.Value()).ToList();

                if (_dryRun.HasValue())
                {
                    foreach (var info in infos)
                    {
                        Reporter.WriteInformation(
                            Resources.DatabaseDropDryRun(info["DatabaseName"] as string, info["DataSource"] as string));
                    }

                    return 0;
                }

                if (infos.Count == 1)
                {
                    Reporter.WriteInformation(
                        Resources.DatabaseDropPrompt(infos[0]["DatabaseName"] as string, infos[0]["DataSource"] as string));
                }
                else
                {
                    foreach (var info in infos)
                    {
                        Reporter.WriteInformation(
                            Resources.DatabaseDropDryRun(info["DatabaseName"] as string, info["DataSource"] as string));
                    }

                    Reporter.WriteInformation(
                        Resources.DatabaseDropPrompt("*", _connection!.Value() ?? infos[0]["DataSource"] as string));
                }

                var response = Console.ReadLine()!.Trim().ToUpperInvariant();
                if (response != "Y")
                {
                    return 1;
                }
            }
        }
        else
        {
            void LogDropCommand(Func<object?, object?, string> resource)
            {
                var result = executor.GetContextInfo(Context!.Value(), _connection!.Value());
                var databaseName = result["DatabaseName"] as string;
                var dataSource = result["DataSource"] as string;
                Reporter.WriteInformation(resource(databaseName, dataSource));
            }

            if (_dryRun!.HasValue())
            {
                LogDropCommand(Resources.DatabaseDropDryRun);

                return 0;
            }

            if (!_force!.HasValue())
            {
                LogDropCommand(Resources.DatabaseDropPrompt);
                var response = Console.ReadLine()!.Trim().ToUpperInvariant();
                if (response != "Y")
                {
                    return 1;
                }
            }
        }

        executor.DropDatabase(Context!.Value(), _connection!.Value());

        return base.Execute(args);
    }
}
