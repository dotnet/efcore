// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.EntityFrameworkCore.Internal;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using Microsoft.EntityFrameworkCore.Migrations.Internal;

namespace Microsoft.EntityFrameworkCore.Migrations.Design;

/// <summary>
///     Used to scaffold new migrations.
/// </summary>
/// <remarks>
///     See <see href="https://aka.ms/efcore-docs-migrations">Database migrations</see>, and
///     <see href="https://aka.ms/efcore-docs-design-time-services">EF Core design-time services</see> for more information and examples.
/// </remarks>
public class MigrationsScaffolder : IMigrationsScaffolder
{
    private readonly Type _contextType;
    private readonly string _activeProvider;

    /// <summary>
    ///     Initializes a new instance of the <see cref="MigrationsScaffolder" /> class.
    /// </summary>
    /// <param name="dependencies">The dependencies.</param>
    public MigrationsScaffolder(MigrationsScaffolderDependencies dependencies)
    {
        _contextType = dependencies.CurrentContext.Context.GetType();
        _activeProvider = dependencies.DatabaseProvider.Name;
        Dependencies = dependencies;
    }

    /// <summary>
    ///     Dependencies for this service.
    /// </summary>
    protected virtual MigrationsScaffolderDependencies Dependencies { get; }

    /// <summary>
    ///     Scaffolds a new migration.
    /// </summary>
    /// <param name="migrationName">The migration's name.</param>
    /// <param name="rootNamespace">The project's root namespace.</param>
    /// <param name="subNamespace">The migration's sub-namespace.</param>
    /// <returns>The scaffolded migration.</returns>
    public virtual ScaffoldedMigration ScaffoldMigration(
        string migrationName,
        string? rootNamespace,
        string? subNamespace)
        => ScaffoldMigration(migrationName, rootNamespace, subNamespace, language: null);

    /// <summary>
    ///     Scaffolds a new migration.
    /// </summary>
    /// <param name="migrationName">The migration's name.</param>
    /// <param name="rootNamespace">
    ///     The project's root namespace, <see langword="null" /> to indicate no automatic
    ///     namespace generation, just use sub-namespace as is.
    /// </param>
    /// <param name="subNamespace">
    ///     The migration's sub-namespace. Note: the root-namespace and
    ///     the sub-namespace should not both be empty.
    /// </param>
    /// <param name="language">The project's language.</param>
    /// <param name="dryRun">If <see langword="true" />, then nothing is actually written to disk.</param>
    /// <returns>The scaffolded migration.</returns>
    public virtual ScaffoldedMigration ScaffoldMigration(
        string migrationName,
        string? rootNamespace,
        string? subNamespace = null,
        string? language = null,
        bool dryRun = false)
    {
        if (string.Equals(migrationName, "migration", StringComparison.OrdinalIgnoreCase))
        {
            throw new OperationException(DesignStrings.CircularBaseClassDependency);
        }

        if (Dependencies.MigrationsAssembly.FindMigrationId(migrationName) != null)
        {
            throw new OperationException(DesignStrings.DuplicateMigrationName(migrationName));
        }

        var overrideNamespace = rootNamespace == null;
        var subNamespaceDefaulted = false;
        if (string.IsNullOrEmpty(subNamespace) && !overrideNamespace)
        {
            subNamespaceDefaulted = true;
            subNamespace = "Migrations";
        }

        var (key, typeInfo) = Dependencies.MigrationsAssembly.Migrations.LastOrDefault();

        var migrationNamespace =
            (!string.IsNullOrEmpty(rootNamespace) && !string.IsNullOrEmpty(subNamespace)) ? rootNamespace + "." + subNamespace : !string.IsNullOrEmpty(rootNamespace) ? rootNamespace : subNamespace;

        if (subNamespaceDefaulted)
        {
            migrationNamespace = GetNamespace(typeInfo?.AsType(), migrationNamespace!);
        }

        var sanitizedContextName = _contextType.Name;
        var genericMarkIndex = sanitizedContextName.IndexOf('`');
        if (genericMarkIndex != -1)
        {
            sanitizedContextName = sanitizedContextName[..genericMarkIndex];
        }

        if (ContainsForeignMigrations(migrationNamespace!))
        {
            if (subNamespaceDefaulted)
            {
                var builder = new StringBuilder();
                if (!string.IsNullOrEmpty(rootNamespace))
                {
                    builder.Append(rootNamespace);
                    builder.Append('.');
                }

                builder.Append("Migrations.");

                if (sanitizedContextName.EndsWith("Context", StringComparison.Ordinal))
                {
                    builder.Append(sanitizedContextName, 0, sanitizedContextName.Length - 7);
                }
                else
                {
                    builder
                        .Append(sanitizedContextName)
                        .Append("Migrations");
                }

                migrationNamespace = builder.ToString();
            }
            else
            {
                Dependencies.OperationReporter.WriteWarning(DesignStrings.ForeignMigrations(migrationNamespace));
            }
        }

        var modelSnapshot = GetModelSnapshot();
        var lastModel = Dependencies.SnapshotModelProcessor.Process(modelSnapshot?.Model)?.GetRelationalModel();
        var upOperations = Dependencies.MigrationsModelDiffer
            .GetDifferences(lastModel, Dependencies.Model.GetRelationalModel());
        var downOperations = upOperations.Count > 0
            ? Dependencies.MigrationsModelDiffer.GetDifferences(Dependencies.Model.GetRelationalModel(), lastModel)
            : [];
        var migrationId = Dependencies.MigrationsIdGenerator.GenerateId(migrationName);
        var modelSnapshotNamespace = overrideNamespace
            ? migrationNamespace
            : GetNamespace(modelSnapshot?.GetType(), migrationNamespace!);

        var modelSnapshotName = sanitizedContextName + "ModelSnapshot";
        if (modelSnapshot != null)
        {
            var lastModelSnapshotName = modelSnapshot.GetType().Name;
            if (lastModelSnapshotName != modelSnapshotName)
            {
                Dependencies.OperationReporter.WriteVerbose(DesignStrings.ReusingSnapshotName(lastModelSnapshotName));

                modelSnapshotName = lastModelSnapshotName;
            }
        }

        if (upOperations.Any(o => o.IsDestructiveChange))
        {
            Dependencies.OperationReporter.WriteWarning(DesignStrings.DestructiveOperation);
        }

        var codeGenerator = Dependencies.MigrationsCodeGeneratorSelector.Select(language);
        var migrationCode = codeGenerator.GenerateMigration(
            migrationNamespace,
            migrationId,
            upOperations,
            downOperations);
        var migrationMetadataCode = codeGenerator.GenerateMetadata(
            migrationNamespace,
            _contextType,
            migrationId,
            migrationId,
            Dependencies.Model);
        var modelSnapshotCode = codeGenerator.GenerateSnapshot(
            modelSnapshotNamespace,
            _contextType,
            modelSnapshotName,
            Dependencies.Model,
            migrationId);

        return new ScaffoldedMigration(
            codeGenerator.FileExtension,
            key,
            migrationCode,
            migrationId,
            migrationMetadataCode,
            GetSubNamespace(rootNamespace, migrationNamespace!),
            modelSnapshotCode,
            modelSnapshotName,
            GetSubNamespace(rootNamespace, modelSnapshotNamespace!));
    }

    /// <summary>
    ///     Gets a sub-namespace.
    /// </summary>
    /// <param name="rootNamespace">The root namespace.</param>
    /// <param name="namespace">The full namespace.</param>
    /// <returns>The sub-namespace.</returns>
    protected virtual string GetSubNamespace(string? rootNamespace, string @namespace)
    {
        rootNamespace ??= string.Empty;

        return @namespace == rootNamespace
            ? string.Empty
            : @namespace.StartsWith(rootNamespace + '.', StringComparison.Ordinal)
                ? @namespace[(rootNamespace.Length + 1)..]
                : @namespace;
    }

    /// <summary>
    ///     Removes the previous migration.
    /// </summary>
    /// <param name="projectDir">The project's root directory.</param>
    /// <param name="rootNamespace">The project's root namespace.</param>
    /// <param name="force">Revert the migration if it has been applied to the database.</param>
    /// <param name="dryRun">If <see langword="true" />, then nothing is actually written to disk.</param>
    /// <returns>The removed migration files.</returns>
    public virtual MigrationFiles RemoveMigration(string projectDir, string rootNamespace, bool force, bool dryRun)
#pragma warning disable CS0618 // Type or member is obsolete
        => RemoveMigration(projectDir, rootNamespace, force, language: null, dryRun: dryRun, offline: false);
#pragma warning restore CS0618 // Type or member is obsolete

    /// <summary>
    ///     Removes the previous migration.
    /// </summary>
    /// <param name="projectDir">The project's root directory.</param>
    /// <param name="rootNamespace">The project's root namespace.</param>
    /// <param name="force">Revert the migration if it has been applied to the database.</param>
    /// <param name="language">The project's language.</param>
    /// <param name="dryRun">If <see langword="true" />, then nothing is actually written to disk.</param>
    /// <param name="offline">Remove the migration without connecting to the database.</param>
    /// <returns>The removed migration files.</returns>
    [Obsolete("Use the overload that accepts an output directory instead.")]
    public virtual MigrationFiles RemoveMigration(
        string projectDir,
        string? rootNamespace,
        bool force,
        string? language,
        bool dryRun = false,
        bool offline = false)
        => RemoveMigration(projectDir, rootNamespace, force, language, dryRun, offline, outputDir: null);

    /// <summary>
    ///     Removes the previous migration.
    /// </summary>
    /// <param name="projectDir">The project's root directory.</param>
    /// <param name="rootNamespace">The project's root namespace.</param>
    /// <param name="force">Revert the migration if it has been applied to the database.</param>
    /// <param name="language">The project's language.</param>
    /// <param name="dryRun">If <see langword="true" />, then nothing is actually written to disk.</param>
    /// <param name="offline">Remove the migration without connecting to the database.</param>
    /// <param name="outputDir">
    ///     An additional directory to look for the migration files in, for when they are not under the project directory.
    ///     Paths are relative to the project directory.
    /// </param>
    /// <returns>The removed migration files.</returns>
    public virtual MigrationFiles RemoveMigration(
        string projectDir,
        string? rootNamespace,
        bool force,
        string? language,
        bool dryRun,
        bool offline,
        string? outputDir)
    {
        var files = new MigrationFiles();

        if (outputDir != null)
        {
            outputDir = Path.GetFullPath(Path.Combine(projectDir, outputDir));
        }

        var modelSnapshot = GetModelSnapshot();
        if (modelSnapshot == null)
        {
            throw new OperationException(DesignStrings.NoSnapshot);
        }

        var codeGenerator = Dependencies.MigrationsCodeGeneratorSelector.Select(language);

        var modelSnapshotName = modelSnapshot.GetType().Name;
        var modelSnapshotFileName = modelSnapshotName + codeGenerator.FileExtension;
        var modelSnapshotFiles = FindSnapshotFiles(
            projectDir, outputDir, modelSnapshotFileName, modelSnapshot.GetType().Namespace, modelSnapshotName);
        if (modelSnapshotFiles.Count > 1)
        {
            throw new OperationException(
                DesignStrings.MultipleExistingSnapshotFiles(
                    modelSnapshotName, string.Join(", ", modelSnapshotFiles.Select(f => $"'{f}'"))));
        }

        var modelSnapshotFile = modelSnapshotFiles.FirstOrDefault();

        IModel? model = null;
        var migrations = Dependencies.MigrationsAssembly.Migrations
            .Select(m => Dependencies.MigrationsAssembly.CreateMigration(m.Value, _activeProvider))
            .ToList();
        if (migrations.Count != 0)
        {
            var migration = migrations[^1];
            model = Dependencies.SnapshotModelProcessor.Process(migration.TargetModel);

            if (!Dependencies.MigrationsModelDiffer.HasDifferences(
                    model.GetRelationalModel(),
                    Dependencies.SnapshotModelProcessor.Process(modelSnapshot.Model, resetVersion: true).GetRelationalModel()))
            {
                // Look for the files before anything is reverted, so that nothing is rolled back if the removal can't be completed.
                var migrationFileName = migration.GetId() + codeGenerator.FileExtension;
                var migrationFile = TryFindFile(projectDir, outputDir, migrationFileName);
                if (migrationFile == null && modelSnapshotFile == null)
                {
                    // Nothing can be removed or restored safely; most likely the files are outside the project directory.
                    throw new OperationException(DesignStrings.RemoveMigrationFilesNotFound(migrationFileName, modelSnapshotFileName));
                }

                var applied = false;

                if (!offline)
                {
                    try
                    {
                        applied = Dependencies.HistoryRepository.GetAppliedMigrations().Any(e => e.MigrationId.Equals(
                            migration.GetId(), StringComparison.OrdinalIgnoreCase));
                    }
                    catch (Exception ex) when (force)
                    {
                        Dependencies.OperationReporter.WriteVerbose(ex.ToString());
                        Dependencies.OperationReporter.WriteWarning(
                            DesignStrings.ForceRemoveMigration(migration.GetId(), ex.Message));
                    }
                }

                if (applied)
                {
                    if (force)
                    {
                        Dependencies.Migrator.Migrate(
                            targetMigration: migrations.Count > 1
                                ? migrations[^2].GetId()
                                : Migration.InitialDatabase);
                    }
                    else
                    {
                        throw new OperationException(DesignStrings.RevertMigration(migration.GetId()));
                    }
                }

                if (migrationFile != null)
                {
                    Dependencies.OperationReporter.WriteInformation(DesignStrings.RemovingMigration(migration.GetId()));
                    if (!dryRun)
                    {
                        File.Delete(migrationFile);
                    }

                    files.MigrationFile = migrationFile;
                }
                else
                {
                    Dependencies.OperationReporter.WriteWarning(
                        DesignStrings.NoMigrationFile(migrationFileName, migration.GetType().ShortDisplayName()));
                }

                var migrationMetadataFileName = migration.GetId() + ".Designer" + codeGenerator.FileExtension;
                var migrationMetadataFile = TryFindFile(projectDir, outputDir, migrationMetadataFileName);
                if (migrationMetadataFile != null)
                {
                    if (!dryRun)
                    {
                        File.Delete(migrationMetadataFile);
                    }

                    files.MetadataFile = migrationMetadataFile;
                }
                else
                {
                    Dependencies.OperationReporter.WriteVerbose(
                        DesignStrings.NoMigrationMetadataFile(migrationMetadataFile));
                }

                model = migrations.Count > 1
                    ? Dependencies.SnapshotModelProcessor.Process(migrations[^2].TargetModel, resetVersion: true)
                    : null;
            }
            else
            {
                Dependencies.OperationReporter.WriteVerbose(DesignStrings.ManuallyDeleted);

                // Only the snapshot is reverted on this path, so writing a new one would most likely duplicate the existing one.
                if (modelSnapshotFile == null)
                {
                    throw new OperationException(DesignStrings.RemoveMigrationSnapshotFileNotFound(modelSnapshotFileName));
                }
            }
        }

        var latestMigrationId = migrations.Count > 1 ? migrations[^2].GetId() : null;

        if (model == null)
        {
            if (modelSnapshotFile != null)
            {
                Dependencies.OperationReporter.WriteInformation(DesignStrings.RemovingSnapshot);
                if (!dryRun)
                {
                    File.Delete(modelSnapshotFile);
                }

                files.SnapshotFile = modelSnapshotFile;
            }
            else
            {
                Dependencies.OperationReporter.WriteWarning(
                    DesignStrings.NoSnapshotFile(
                        modelSnapshotFileName,
                        modelSnapshot.GetType().ShortDisplayName()));
            }
        }
        else
        {
            var modelSnapshotNamespace = modelSnapshot.GetType().Namespace;
            Check.DebugAssert(!string.IsNullOrEmpty(modelSnapshotNamespace), "modelSnapshotNamespace is null or empty");

            var modelSnapshotCode = codeGenerator.GenerateSnapshot(
                modelSnapshotNamespace,
                _contextType,
                modelSnapshotName,
                model,
                latestMigrationId);

            if (modelSnapshotFile == null)
            {
                modelSnapshotFile = Path.Combine(
                    GetDirectory(projectDir, null, GetSubNamespace(rootNamespace, modelSnapshotNamespace)),
                    modelSnapshotFileName);

                Dependencies.OperationReporter.WriteWarning(
                    DesignStrings.SnapshotFileNotFoundCreatingNew(modelSnapshotFileName, modelSnapshotFile));
            }

            Dependencies.OperationReporter.WriteInformation(DesignStrings.RevertingSnapshot);

            if (!dryRun)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(modelSnapshotFile)!);
                File.WriteAllText(modelSnapshotFile, modelSnapshotCode, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            }
        }

        return files;
    }

    /// <summary>
    ///     Saves a scaffolded migration to files.
    /// </summary>
    /// <param name="projectDir">The project's root directory.</param>
    /// <param name="migration">The scaffolded migration.</param>
    /// <param name="outputDir">The directory to put files in. Paths are relative to the project directory.</param>
    /// <param name="dryRun">If <see langword="true" />, then nothing is actually written to disk.</param>
    /// <returns>The saved migrations files.</returns>
    public virtual MigrationFiles Save(string projectDir, ScaffoldedMigration migration, string? outputDir, bool dryRun)
    {
        if (outputDir != null)
        {
            outputDir = Path.GetFullPath(Path.Combine(projectDir, outputDir));
        }

        var lastMigrationFileName = migration.PreviousMigrationId + migration.FileExtension;
        var migrationDirectory = outputDir ?? GetDirectory(projectDir, lastMigrationFileName, migration.MigrationSubNamespace);
        var migrationFile = Path.Combine(migrationDirectory, migration.MigrationId + migration.FileExtension);
        var migrationMetadataFile = Path.Combine(migrationDirectory, migration.MigrationId + ".Designer" + migration.FileExtension);
        var modelSnapshotFileName = migration.SnapshotName + migration.FileExtension;
        var modelSnapshotDirectory = outputDir ?? GetDirectory(projectDir, modelSnapshotFileName, migration.SnapshotSubnamespace);
        var modelSnapshotFile = Path.Combine(modelSnapshotDirectory, modelSnapshotFileName);

        // Snapshot file names are not unique across contexts, so don't overwrite a file that can't be this context's snapshot.
        if (File.Exists(modelSnapshotFile)
            && Dependencies.MigrationsAssembly.ModelSnapshot == null)
        {
            throw new OperationException(DesignStrings.SnapshotFileBelongsToAnotherType(modelSnapshotFile, migration.SnapshotName));
        }

        Dependencies.OperationReporter.WriteVerbose(DesignStrings.WritingMigration(migrationFile));

        if (!dryRun)
        {
            Directory.CreateDirectory(migrationDirectory);
            Directory.CreateDirectory(modelSnapshotDirectory);

            File.WriteAllText(migrationFile, migration.MigrationCode, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            File.WriteAllText(migrationMetadataFile, migration.MetadataCode, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

            Dependencies.OperationReporter.WriteVerbose(DesignStrings.WritingSnapshot(modelSnapshotFile));
            File.WriteAllText(modelSnapshotFile, migration.SnapshotCode, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }

        return new MigrationFiles
        {
            MigrationFile = migrationFile,
            MetadataFile = migrationMetadataFile,
            SnapshotFile = modelSnapshotFile,
            Migration = migration
        };
    }

    /// <summary>
    ///     Gets the namespace of a sibling type. If none, the default namespace is used.
    /// </summary>
    /// <param name="siblingType">The sibling type.</param>
    /// <param name="defaultNamespace">The default namespace.</param>
    /// <returns>The namespace.</returns>
    protected virtual string GetNamespace(Type? siblingType, string defaultNamespace)
    {
        if (siblingType != null)
        {
            var lastNamespace = siblingType.Namespace ?? string.Empty;
            if (lastNamespace != defaultNamespace)
            {
                Dependencies.OperationReporter.WriteVerbose(DesignStrings.ReusingNamespace(siblingType.ShortDisplayName()));

                return lastNamespace;
            }
        }

        return defaultNamespace;
    }

    /// <summary>
    ///     Gets the directory of a sibling file. If none, the directory corresponding to the sub-namespace is used.
    /// </summary>
    /// <param name="projectDir">The project's root directory.</param>
    /// <param name="siblingFileName">The sibling file's name.</param>
    /// <param name="subnamespace">The sub-namespace.</param>
    /// <returns>The directory path.</returns>
    protected virtual string GetDirectory(
        string projectDir,
        string? siblingFileName,
        string subnamespace)
    {
        var defaultDirectory = Path.Combine(projectDir, Path.Combine(subnamespace.Split('.')));

        if (siblingFileName != null)
        {
            var siblingPath = TryGetProjectFile(projectDir, siblingFileName);
            if (siblingPath != null)
            {
                var lastDirectory = Path.GetDirectoryName(siblingPath)!;
                if (!defaultDirectory.Equals(lastDirectory, StringComparison.OrdinalIgnoreCase))
                {
                    Dependencies.OperationReporter.WriteVerbose(DesignStrings.ReusingNamespace(siblingFileName));

                    return lastDirectory;
                }
            }
        }

        return defaultDirectory;
    }

    private static bool IsSameFile(string file1, string file2)
        => ResolveLinks(file1).Equals(
            ResolveLinks(file2),
            OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

    // The output directory can reach the project's files through a symbolic link, so the full path doesn't identify a file.
    // Resolves each path segment that is a link (symbolic link or junction), so that all paths to a file give the same result.
    private static string ResolveLinks(string path, int depth = 0)
    {
        path = Path.GetFullPath(path);
        var root = Path.GetPathRoot(path)!;
        var resolved = root;
        foreach (var segment in path[root.Length..].Split(
                     [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries))
        {
            resolved = Path.Combine(resolved, segment);

            try
            {
                FileSystemInfo info = Directory.Exists(resolved) ? new DirectoryInfo(resolved) : new FileInfo(resolved);
                if (info.LinkTarget != null
                    && depth < 16
                    && info.ResolveLinkTarget(returnFinalTarget: true) is { } target)
                {
                    resolved = ResolveLinks(target.FullName, depth + 1);
                }
            }
            catch (IOException)
            {
                // A link that can't be resolved, such as a cycle, is compared by its own path.
            }
        }

        return resolved;
    }

    // C# files are parsed, so that comments are ignored, a class is only matched with the namespace blocks that enclose it,
    // nested namespace blocks are combined, and escaped identifiers (@event) are compared by their value.
    // The project's preprocessor symbols aren't known here, so conditional directives are ignored and every branch is searched.
    // Snapshots in other languages are found by file name only; when there are several, removal fails as ambiguous.
    private static bool DeclaresSnapshot(string file, string? snapshotNamespace, string snapshotClassName)
    {
        if (!string.Equals(Path.GetExtension(file), ".cs", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        snapshotNamespace ??= string.Empty;

        var text = File.ReadAllText(file);
        var root = CSharpSyntaxTree.ParseText(text).GetRoot();
        if (root.ContainsDirectives)
        {
            // Blank out the conditional directives (keeping the layout), so that the code in all branches is parsed.
            var builder = new StringBuilder(text);
            foreach (var directive in root.DescendantTrivia()
                         .Where(t => t.GetStructure() is IfDirectiveTriviaSyntax or ElifDirectiveTriviaSyntax or ElseDirectiveTriviaSyntax or EndIfDirectiveTriviaSyntax))
            {
                for (var i = directive.Span.Start; i < directive.Span.End; i++)
                {
                    builder[i] = ' ';
                }
            }

            root = CSharpSyntaxTree.ParseText(builder.ToString()).GetRoot();
        }

        return root
            .DescendantNodes()
            .OfType<ClassDeclarationSyntax>()
            .Any(c => c.Identifier.ValueText == snapshotClassName && GetNamespace(c) == snapshotNamespace);

        static string GetNamespace(SyntaxNode declaration)
            => string.Join(
                '.',
                declaration.Ancestors()
                    .OfType<BaseNamespaceDeclarationSyntax>()
                    .Reverse()
                    .SelectMany(n => n.Name.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>())
                    .Select(i => i.Identifier.ValueText));
    }

    /// <summary>
    ///     Finds the files declaring the current model snapshot: directly in the output directory, anywhere under the project directory, and
    ///     wherever <see cref="TryGetProjectFile" /> finds it.
    /// </summary>
    private List<string> FindSnapshotFiles(
        string projectDir,
        string? outputDir,
        string snapshotFileName,
        string? snapshotNamespace,
        string snapshotClassName)
    {
        var candidates = new List<string>();
        if (outputDir != null)
        {
            var inOutputDir = Path.Combine(outputDir, snapshotFileName);
            if (File.Exists(inOutputDir))
            {
                candidates.Add(inOutputDir);
            }
        }

        if (Directory.Exists(projectDir))
        {
            candidates.AddRange(Directory.EnumerateFiles(projectDir, snapshotFileName, SearchOption.AllDirectories));
        }

        // An override can locate a file that's outside the project directory, such as a linked file.
        var projectFile = TryGetProjectFile(projectDir, snapshotFileName);
        if (projectFile != null)
        {
            candidates.Add(projectFile);
        }

        var found = new List<string>();
        foreach (var candidate in candidates)
        {
            if (!found.Any(f => IsSameFile(f, candidate))
                && DeclaresSnapshot(candidate, snapshotNamespace, snapshotClassName))
            {
                found.Add(candidate);
            }
        }

        return found;
    }

    /// <summary>
    ///     Tries to find a file in the output directory, then anywhere under the project directory.
    /// </summary>
    private string? TryFindFile(string projectDir, string? outputDir, string fileName)
    {
        if (outputDir != null)
        {
            var inOutputDir = Path.Combine(outputDir, fileName);
            if (File.Exists(inOutputDir))
            {
                return inOutputDir;
            }
        }

        return TryGetProjectFile(projectDir, fileName);
    }

    /// <summary>
    ///     Tries to find a file under the project directory.
    /// </summary>
    /// <param name="projectDir">The project directory.</param>
    /// <param name="fileName">The filename.</param>
    /// <returns>The file path or null if none.</returns>
    protected virtual string? TryGetProjectFile(string projectDir, string fileName)
        => Directory.Exists(projectDir)
            ? Directory.EnumerateFiles(projectDir, fileName, SearchOption.AllDirectories).FirstOrDefault()
            : null;

    // The snapshot instance is cached on the context's IMigrationsAssembly and shared with its IMigrator, whose
    // HasPendingModelChanges() and Migrate() finalize its model. ISnapshotModelProcessor returns null for a finalized
    // model, which made the scaffolder diff against no model at all (#36016), so process a new instance instead.
    // IMigrationsAssembly is a public contract, so a snapshot that can't be re-created without arguments (its model may
    // depend on constructor state) is used as supplied.
    private ModelSnapshot? GetModelSnapshot()
    {
        var modelSnapshot = Dependencies.MigrationsAssembly.ModelSnapshot;
        return modelSnapshot?.Model is Model { IsReadOnly: true }
            && modelSnapshot.GetType().GetConstructor(Type.EmptyTypes) != null
                ? (ModelSnapshot)Activator.CreateInstance(modelSnapshot.GetType())!
                : modelSnapshot;
    }

    private bool ContainsForeignMigrations(string migrationsNamespace)
        => (from t in Dependencies.MigrationsAssembly.Assembly.GetConstructibleTypes()
            where t.Namespace == migrationsNamespace
                && t.IsSubclassOf(typeof(Migration))
            let contextTypeAttribute = t.GetCustomAttribute<DbContextAttribute>()
            where contextTypeAttribute != null
                && contextTypeAttribute.ContextType != _contextType
            select t).Any();
}
