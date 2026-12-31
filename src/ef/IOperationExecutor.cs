// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;

namespace Microsoft.EntityFrameworkCore.Tools;

internal interface IOperationExecutor : IDisposable
{
    string? EFCoreVersion { get; }

    IDictionary AddMigration(string name, string? outputDir, string? contextType, string? @namespace);
    IEnumerable<IDictionary> AddMigrations(string name, string? outputDir, string? @namespace);
    IDictionary RemoveMigration(string? contextType, bool force, bool offline, string? connectionString, string? outputDir);
    IEnumerable<IDictionary> RemoveMigrations(bool force, bool offline, string? connectionString, string? outputDir);
    IEnumerable<IDictionary> GetMigrations(string? contextType, string? connectionString, bool noConnect);
    void DropDatabase(string? contextType, string? connectionString);
    IDictionary GetContextInfo(string? name, string? connectionString = null);
    IEnumerable<IDictionary> GetContextInfos(string? connectionString = null);
    void UpdateDatabase(string? migration, string? connectionString, string? contextType);
    IDictionary AddAndApplyMigration(string name, string? outputDir, string? contextType, string? @namespace, string? connectionString);
    IEnumerable<IDictionary> GetContextTypes();

    IEnumerable<string> OptimizeContext(
        string? outputDir,
        string? modelNamespace,
        string? contextType,
        string? suffix,
        bool scaffoldModel,
        bool precompileQueries,
        bool nativeAot,
        string? langVersion,
        bool fullyQualifyTypes);

    IDictionary ScaffoldContext(
        string provider,
        string connectionString,
        string? outputDir,
        string? outputDbContextDir,
        string? dbContextClassName,
        IEnumerable<string> schemaFilters,
        IEnumerable<string> tableFilters,
        bool useDataAnnotations,
        bool overwriteFiles,
        bool useDatabaseNames,
        string? entityNamespace,
        string? dbContextNamespace,
        bool suppressOnConfiguring,
        bool noPluralize);

    string ScriptMigration(string? fromMigration, string? toMigration, bool idempotent, bool noTransactions, string? contextType);

    string ScriptDbContext(string? contextType);
    void HasPendingModelChanges(string? contextType);
}
