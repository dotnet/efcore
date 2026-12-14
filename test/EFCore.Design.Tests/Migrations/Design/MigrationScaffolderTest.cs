// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Diagnostics;
using Microsoft.EntityFrameworkCore.Design.Internal;
using Microsoft.EntityFrameworkCore.Infrastructure.Internal;
using Microsoft.EntityFrameworkCore.Internal;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using Microsoft.EntityFrameworkCore.Migrations.Design.@event;
using Microsoft.EntityFrameworkCore.Migrations.Internal;
using Microsoft.EntityFrameworkCore.SqlServer.Design.Internal;
using Microsoft.EntityFrameworkCore.SqlServer.Infrastructure.Internal;
using Microsoft.EntityFrameworkCore.SqlServer.Storage.Internal;
using Microsoft.EntityFrameworkCore.TestUtilities.FakeProvider;
using Microsoft.EntityFrameworkCore.Update.Internal;

// ReSharper disable InconsistentNaming
namespace Microsoft.EntityFrameworkCore.Migrations.Design;

public class MigrationsScaffolderTest
{
    [Fact]
    public void ScaffoldMigration_reuses_model_snapshot()
    {
        var scaffolder = CreateMigrationScaffolder<ContextWithSnapshot>();

        var migration = scaffolder.ScaffoldMigration("EmptyMigration", "WebApplication1");

        Assert.Equal(nameof(ContextWithSnapshotModelSnapshot), migration.SnapshotName);
        Assert.Equal(typeof(ContextWithSnapshotModelSnapshot).Namespace, migration.SnapshotSubnamespace);
    }

    [Fact]
    public void ScaffoldMigration_handles_generic_contexts()
    {
        var scaffolder = CreateMigrationScaffolder<GenericContext<int>>();

        var migration = scaffolder.ScaffoldMigration("EmptyMigration", "WebApplication1");

        Assert.Equal("GenericContextModelSnapshot", migration.SnapshotName);
    }

    [Fact]
    public void ScaffoldMigration_can_override_namespace()
    {
        var scaffolder = CreateMigrationScaffolder<ContextWithSnapshot>();

        var migration = scaffolder.ScaffoldMigration("EmptyMigration", null, "OverrideNamespace.OverrideSubNamespace");

        Assert.Contains("namespace OverrideNamespace.OverrideSubNamespace", migration.MigrationCode);
        Assert.Equal("OverrideNamespace.OverrideSubNamespace", migration.MigrationSubNamespace);

        Assert.Contains("namespace OverrideNamespace.OverrideSubNamespace", migration.SnapshotCode);
        Assert.Equal("OverrideNamespace.OverrideSubNamespace", migration.SnapshotSubnamespace);
    }

    [Fact]
    public void ScaffoldMigration_uses_migration_id_as_type_name()
    {
        var scaffolder = CreateMigrationScaffolder<ContextWithSnapshot>();

        var migration = scaffolder.ScaffoldMigration("DateTime", "WebApplication1");

        Assert.Contains($"public partial class _{migration.MigrationId} : Migration", migration.MigrationCode);
        Assert.Contains($"partial class _{migration.MigrationId}", migration.MetadataCode);
        Assert.Contains($"[Migration(\"{migration.MigrationId}\")]", migration.MetadataCode);
    }

    [Fact]
    public void ScaffoldMigration_diffs_against_snapshot_finalized_by_migrator()
    {
        var scaffolder = CreateMigrationScaffolder<ContextWithTableSnapshot>(out var migrationsAssembly);

        // Migrator.HasPendingModelChanges() and Migrate() finalize the model of the snapshot instance that the context's
        // IMigrationsAssembly caches, which is the instance the scaffolder reads.
        ((IMutableModel)migrationsAssembly.ModelSnapshot!.Model).FinalizeModel();

        var migration = scaffolder.ScaffoldMigration("DropBlogs", "WebApplication1");

        Assert.Contains("migrationBuilder.DropTable(", migration.MigrationCode);
        Assert.Contains("name: \"Blogs\"", migration.MigrationCode);
    }

    [Fact]
    public void RemoveMigration_works_with_snapshot_finalized_by_migrator()
    {
        var scaffolder = CreateMigrationScaffolder<ContextWithMigration>(out var migrationsAssembly);

        ((IMutableModel)migrationsAssembly.ModelSnapshot!.Model).FinalizeModel();

        using var project = new TempDirectory();
        var migrationFile = CreateFile(project, "Migrations", "20200101000000_Initial.cs");
        var snapshotFile = CreateSnapshotFile(project, "Migrations", "ContextWithMigrationModelSnapshot.cs");

        var files = scaffolder.RemoveMigration(
            project, rootNamespace: null, force: false, language: null, dryRun: true, offline: true, outputDir: null);

        Assert.Equal(migrationFile, files.MigrationFile);
        Assert.Equal(snapshotFile, files.SnapshotFile);
    }

    [Fact]
    public void ScaffoldMigration_uses_snapshot_without_parameterless_constructor_when_finalized()
    {
        var scaffolder = CreateMigrationScaffolder<ContextWithTableSnapshot>(
            out var migrationsAssembly,
            _ => new FakeMigrationsAssembly(
                new ConstructorStateModelSnapshot(
                    modelBuilder => modelBuilder.Entity(
                        "Blog", b =>
                        {
                            b.Property<int>("Id");
                            b.HasKey("Id");
                            b.ToTable("Blogs");
                        }))));

        ((IMutableModel)migrationsAssembly.ModelSnapshot!.Model).FinalizeModel();

        var migration = scaffolder.ScaffoldMigration("EmptyMigration", "WebApplication1");

        Assert.Equal(nameof(ConstructorStateModelSnapshot), migration.SnapshotName);
    }

    [Fact]
    public void ScaffoldMigration_diffs_against_snapshot_with_constructor_state()
    {
        var scaffolder = CreateMigrationScaffolder<ContextWithTableSnapshot>(
            out _,
            _ => new FakeMigrationsAssembly(
                new ConstructorStateModelSnapshot(
                    modelBuilder => modelBuilder.Entity(
                        "Blog", b =>
                        {
                            b.Property<int>("Id");
                            b.HasKey("Id");
                            b.ToTable("Blogs");
                        }))));

        var migration = scaffolder.ScaffoldMigration("DropBlogs", "WebApplication1");

        Assert.Contains("migrationBuilder.DropTable(", migration.MigrationCode);
    }

    [Fact]
    public void Save_writes_snapshot_to_output_dir_and_leaves_the_existing_snapshot_alone()
    {
        using var project = new TempDirectory();
        var oldFile = CreateSnapshotFile(project, "Migrations/Old");
        var oldContent = File.ReadAllText(oldFile);
        var scaffolder = CreateMigrationScaffolder<ContextWithSnapshot>();
        var migration = scaffolder.ScaffoldMigration("M", "WebApplication1");

        var files = scaffolder.Save(project, migration, "Migrations/New", dryRun: false);

        var newFile = Path.Combine(project, "Migrations", "New", SnapshotFileName);
        Assert.Equal(newFile, files.SnapshotFile);
        Assert.Equal(migration.SnapshotCode, File.ReadAllText(newFile));
        Assert.Equal(oldContent, File.ReadAllText(oldFile));
    }

    [Fact]
    public void Save_overwrites_snapshot_already_in_output_dir()
    {
        using var project = new TempDirectory();
        var existing = CreateSnapshotFile(project, "Migrations/New");
        var scaffolder = CreateMigrationScaffolder<ContextWithSnapshot>();
        var migration = scaffolder.ScaffoldMigration("M", "WebApplication1");

        scaffolder.Save(project, migration, "Migrations/New", dryRun: false);

        Assert.Equal(migration.SnapshotCode, File.ReadAllText(existing));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Save_does_not_overwrite_existing_file_when_the_context_has_no_snapshot(bool dryRun)
    {
        using var project = new TempDirectory();
        var otherFile = CreateSnapshotFile(project, "Migrations/New", nameof(GenericContext<int>) + "ModelSnapshot.cs");
        var originalContent = File.ReadAllText(otherFile);
        var scaffolder = CreateMigrationScaffolder<GenericContext<int>>();
        var migration = scaffolder.ScaffoldMigration("M", "WebApplication1");

        var ex = Assert.Throws<OperationException>(
            () => scaffolder.Save(project, migration, "Migrations/New", dryRun));

        Assert.Equal(DesignStrings.SnapshotFileBelongsToAnotherType(otherFile, migration.SnapshotName), ex.Message);
        Assert.Equal(originalContent, File.ReadAllText(otherFile));
        Assert.Single(Directory.EnumerateFiles(Path.Combine(project, "Migrations", "New")));
    }

    [Fact]
    public void Save_dry_run_writes_nothing()
    {
        using var project = new TempDirectory();
        var oldFile = CreateSnapshotFile(project, "Migrations/Old");
        var scaffolder = CreateMigrationScaffolder<ContextWithSnapshot>();
        var migration = scaffolder.ScaffoldMigration("M", "WebApplication1");

        var files = scaffolder.Save(project, migration, "Migrations/New", dryRun: true);

        Assert.Equal(Path.Combine(project, "Migrations", "New", SnapshotFileName), files.SnapshotFile);
        Assert.True(File.Exists(oldFile));
        Assert.False(Directory.Exists(Path.Combine(project, "Migrations", "New")));
    }

    [Fact]
    public void RemoveMigration_finds_snapshot_in_output_dir_outside_project()
    {
        using var root = new TempDirectory();
        var project = Path.Combine(root, "proj");
        Directory.CreateDirectory(project);
        var snapshotFile = CreateSnapshotFile(root, "other/Migrations");
        var scaffolder = CreateMigrationScaffolder<ContextWithSnapshot>();

        var files = scaffolder.RemoveMigration(
            project, "WebApplication1", force: false, language: null, dryRun: false, offline: false, outputDir: "../other/Migrations");

        Assert.Equal(snapshotFile, files.SnapshotFile);
        Assert.False(File.Exists(snapshotFile));
    }

    [Fact]
    public void RemoveMigration_finds_snapshot_through_overridden_TryGetProjectFile()
    {
        using var root = new TempDirectory();
        var project = Path.Combine(root, "proj");
        Directory.CreateDirectory(project);
        var snapshotFile = CreateSnapshotFile(root, "shared");
        var scaffolder = CreateMigrationScaffolder<ContextWithSnapshot>(
            out _, createScaffolder: dependencies => new LinkedFileMigrationsScaffolder(dependencies, snapshotFile));

        var files = scaffolder.RemoveMigration(
            project, "WebApplication1", force: false, language: null, dryRun: false, offline: false, outputDir: null);

        Assert.Equal(snapshotFile, files.SnapshotFile);
        Assert.False(File.Exists(snapshotFile));
    }

    [Fact]
    public void RemoveMigration_does_not_count_a_snapshot_reached_through_a_symbolic_link_twice()
    {
        using var root = new TempDirectory();
        var project = Path.Combine(root, "proj");
        var snapshotFile = CreateSnapshotFile(project, "Migrations");
        var link = Path.Combine(root, "link");

        var target = Path.Combine(project, "Migrations");
        try
        {
            Directory.CreateSymbolicLink(link, target);
        }
        catch (Exception e) when (e is UnauthorizedAccessException or IOException or PlatformNotSupportedException)
        {
            // Creating symbolic links needs a privilege on Windows, but junctions don't.
            if (!OperatingSystem.IsWindows()
                || !CreateJunction(link, target))
            {
                Assert.Skip("Symbolic links can't be created: " + e.Message);
            }
        }

        var scaffolder = CreateMigrationScaffolder<ContextWithSnapshot>();

        scaffolder.RemoveMigration(
            project, "WebApplication1", force: false, language: null, dryRun: false, offline: false, outputDir: "../link");

        Assert.False(File.Exists(snapshotFile));
    }

    [Fact]
    public void RemoveMigration_throws_and_removes_nothing_when_no_files_are_found()
    {
        using var root = new TempDirectory();
        var project = Path.Combine(root, "proj");
        Directory.CreateDirectory(project);
        var migrationFile = CreateFile(root, "other/Migrations", SecondMigrationFileName);
        var snapshotFile = CreateSnapshotFile(root, "other/Migrations", ContextWithMigrationsSnapshotFileName);
        var scaffolder = CreateMigrationScaffolder<ContextWithMigrations>();

        var ex = Assert.Throws<OperationException>(
            () => scaffolder.RemoveMigration(
                project, "WebApplication1", force: false, language: null, dryRun: false, offline: true, outputDir: null));

        Assert.Equal(
            DesignStrings.RemoveMigrationFilesNotFound(SecondMigrationFileName, ContextWithMigrationsSnapshotFileName),
            ex.Message);
        Assert.True(File.Exists(migrationFile));
        Assert.True(File.Exists(snapshotFile));
        Assert.Empty(Directory.EnumerateFiles(project, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public void RemoveMigration_does_not_revert_the_database_when_no_files_are_found()
    {
        using var root = new TempDirectory();
        var project = Path.Combine(root, "proj");
        Directory.CreateDirectory(project);
        var migrationFile = CreateFile(root, "other/Migrations", SecondMigrationFileName);
        var snapshotFile = CreateSnapshotFile(root, "other/Migrations", ContextWithMigrationsSnapshotFileName);
        var scaffolder = CreateMigrationScaffolder<ContextWithMigrations>(
            out _, appliedMigrations: [new HistoryRow("20200102000000_Second", "1.0")]);

        // The migration is applied, so removing it with force would revert it. That must not happen if the files can't be removed.
        var ex = Assert.Throws<OperationException>(
            () => scaffolder.RemoveMigration(
                project, "WebApplication1", force: true, language: null, dryRun: false, offline: false, outputDir: null));

        Assert.Equal(
            DesignStrings.RemoveMigrationFilesNotFound(SecondMigrationFileName, ContextWithMigrationsSnapshotFileName),
            ex.Message);
        Assert.True(File.Exists(migrationFile));
        Assert.True(File.Exists(snapshotFile));
    }

    [Fact]
    public void RemoveMigration_finds_snapshot_declared_in_a_namespace_with_escaped_identifiers()
    {
        using var project = new TempDirectory();
        var snapshotFile = Path.Combine(project, nameof(EscapedNamespaceContextModelSnapshot) + ".cs");
        File.WriteAllText(
            snapshotFile,
            $"namespace {typeof(EscapedNamespaceContextModelSnapshot).Namespace!.Replace(".event", ".@event")};"
            + $"{Environment.NewLine}class {nameof(EscapedNamespaceContextModelSnapshot)} {{ }}");
        var scaffolder = CreateMigrationScaffolder<EscapedNamespaceContext>();

        var files = scaffolder.RemoveMigration(
            project, "WebApplication1", force: false, language: null, dryRun: true, offline: true, outputDir: null);

        Assert.Equal(snapshotFile, files.SnapshotFile);
    }

    [Theory]
    [InlineData( // Nested namespace blocks
        "namespace Microsoft.EntityFrameworkCore { namespace Migrations.Design { class ContextWithSnapshotModelSnapshot { } } }")]
    [InlineData(
        "namespace Microsoft { namespace EntityFrameworkCore.Migrations { namespace Design {\n"
        + "class ContextWithSnapshotModelSnapshot { } } } }")]
    [InlineData( // The class is declared in the second of two namespace blocks
        "namespace Other.Migrations { class Other { } }\n"
        + "namespace Microsoft.EntityFrameworkCore.Migrations.Design { class ContextWithSnapshotModelSnapshot { } }")]
    [InlineData( // Escaped identifiers
        "namespace @Microsoft.EntityFrameworkCore { namespace Migrations.@Design { class @ContextWithSnapshotModelSnapshot { } } }")]
    [InlineData( // Commented-out declarations of another namespace
        "// namespace Other.Migrations;\n/* namespace Other.Migrations { */\n"
        + "namespace Microsoft.EntityFrameworkCore.Migrations.Design;\nclass ContextWithSnapshotModelSnapshot { }")]
    [InlineData( // Declared in a conditionally compiled branch that is disabled without symbols
        "namespace Microsoft.EntityFrameworkCore.Migrations.Design;\n\n#if DEBUG\nclass ContextWithSnapshotModelSnapshot { }\n#endif")]
    [InlineData( // Declared in the #else branch
        "namespace Microsoft.EntityFrameworkCore.Migrations.Design;\n#if DEBUG\nclass Other { }\n#else\n"
        + "class ContextWithSnapshotModelSnapshot { }\n#endif")]
    [InlineData( // Namespace and class are inside the guarded block
        "#if !DEBUG\nnamespace Microsoft.EntityFrameworkCore.Migrations.Design { class ContextWithSnapshotModelSnapshot { } }\n#endif")]
    public void RemoveMigration_finds_snapshot_declared_in_its_namespace(string code)
    {
        using var project = new TempDirectory();
        var snapshotFile = CreateFile(project, "Migrations", SnapshotFileName, code);
        var scaffolder = CreateMigrationScaffolder<ContextWithSnapshot>();

        var files = scaffolder.RemoveMigration(
            project, "WebApplication1", force: false, language: null, dryRun: true, offline: true, outputDir: null);

        Assert.Equal(snapshotFile, files.SnapshotFile);
    }

    [Theory]
    [InlineData( // The declaration of the snapshot's namespace is commented out
        "/*\nnamespace Microsoft.EntityFrameworkCore.Migrations.Design;\n*/\n"
        + "namespace Other.Migrations;\nclass ContextWithMigrationsModelSnapshot { }")]
    [InlineData( // The snapshot's namespace and the class are in two unrelated namespace blocks
        "namespace Microsoft.EntityFrameworkCore.Migrations.Design { class Other { } }\n"
        + "namespace Other.Migrations { class ContextWithMigrationsModelSnapshot { } }")]
    [InlineData(
        "namespace Other.Migrations { class ContextWithMigrationsModelSnapshot { } }\n"
        + "namespace Microsoft.EntityFrameworkCore.Migrations.Design { class Other { } }")]
    [InlineData( // The class is nested in a namespace inside the snapshot's namespace
        "namespace Microsoft.EntityFrameworkCore.Migrations.Design { namespace Old { class ContextWithMigrationsModelSnapshot { } } }")]
    [InlineData( // The class declaration is commented out
        "namespace Microsoft.EntityFrameworkCore.Migrations.Design;\n// class ContextWithMigrationsModelSnapshot { }\nclass Other { }")]
    [InlineData( // The class is in the global namespace
        "class ContextWithMigrationsModelSnapshot { }")]
    public void RemoveMigration_ignores_file_that_does_not_declare_the_snapshot_in_its_namespace(string code)
    {
        using var project = new TempDirectory();
        var migrationFile = CreateFile(project, "Migrations", SecondMigrationFileName);
        var otherFile = CreateFile(project, "Other", ContextWithMigrationsSnapshotFileName, code);
        var snapshotFile = CreateSnapshotFile(project, "Migrations", ContextWithMigrationsSnapshotFileName);
        var scaffolder = CreateMigrationScaffolder<ContextWithMigrations>();

        var files = scaffolder.RemoveMigration(
            project, "WebApplication1", force: false, language: null, dryRun: false, offline: true, outputDir: null);

        Assert.Equal(migrationFile, files.MigrationFile);
        Assert.False(File.Exists(migrationFile));
        Assert.DoesNotContain("// existing snapshot", File.ReadAllText(snapshotFile));
        Assert.Equal(code, File.ReadAllText(otherFile));
    }

    [Fact]
    public void RemoveMigration_does_not_delete_file_that_declares_the_snapshot_class_in_another_namespace()
    {
        using var project = new TempDirectory();
        var code = "/*\nnamespace Microsoft.EntityFrameworkCore.Migrations.Design;\n*/\n"
            + "namespace Other.Migrations;\nclass ContextWithSnapshotModelSnapshot { }";
        var otherFile = CreateFile(project, "Other", SnapshotFileName, code);
        var scaffolder = CreateMigrationScaffolder<ContextWithSnapshot>();

        var files = scaffolder.RemoveMigration(
            project, "WebApplication1", force: false, language: null, dryRun: false, offline: true, outputDir: null);

        Assert.Null(files.SnapshotFile);
        Assert.Equal(code, File.ReadAllText(otherFile));
    }

    [Fact]
    public void RemoveMigration_finds_files_by_name_for_code_generators_of_other_languages()
    {
        using var project = new TempDirectory();
        var migrationFile = CreateFile(project, "Migrations", "20200102000000_Second.vb");
        var snapshotFile = CreateFile(project, "Migrations", nameof(ContextWithMigrationsModelSnapshot) + ".vb");
        File.WriteAllText(snapshotFile, $"Partial Class {nameof(ContextWithMigrationsModelSnapshot)}{Environment.NewLine}End Class");
        var scaffolder = CreateMigrationScaffolder<ContextWithMigrations>();

        var files = scaffolder.RemoveMigration(
            project, "WebApplication1", force: false, language: "VB", dryRun: false, offline: true, outputDir: null);

        Assert.Equal(migrationFile, files.MigrationFile);
        Assert.False(File.Exists(migrationFile));

        // The snapshot is reverted in place, not written to a new file
        Assert.DoesNotContain("Partial Class", File.ReadAllText(snapshotFile));
        Assert.Equal(snapshotFile, Assert.Single(Directory.EnumerateFiles(project, "*Snapshot*", SearchOption.AllDirectories)));
    }

    [Fact]
    public void RemoveMigration_finds_migration_and_snapshot_through_output_dir_outside_project()
    {
        using var root = new TempDirectory();
        var project = Path.Combine(root, "proj");
        Directory.CreateDirectory(project);
        var migrationFile = CreateFile(root, "other/Migrations", SecondMigrationFileName);
        var designerFile = CreateFile(root, "other/Migrations", SecondMigrationFileName.Replace(".cs", ".Designer.cs"));
        var snapshotFile = CreateSnapshotFile(root, "other/Migrations", ContextWithMigrationsSnapshotFileName);
        var scaffolder = CreateMigrationScaffolder<ContextWithMigrations>();

        var files = scaffolder.RemoveMigration(
            project, "WebApplication1", force: false, language: null, dryRun: false, offline: true, outputDir: "../other/Migrations");

        Assert.Equal(migrationFile, files.MigrationFile);
        Assert.Equal(designerFile, files.MetadataFile);
        Assert.False(File.Exists(migrationFile));
        Assert.False(File.Exists(designerFile));

        // The snapshot is reverted in place
        Assert.DoesNotContain("// existing snapshot", File.ReadAllText(snapshotFile));
        Assert.Empty(Directory.EnumerateFiles(project, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public void RemoveMigration_throws_when_the_snapshot_is_declared_in_several_files()
    {
        using var project = new TempDirectory();
        var migrationFile = CreateFile(project, "Migrations", SecondMigrationFileName);
        var first = CreateSnapshotFile(project, "Archive", ContextWithMigrationsSnapshotFileName);
        var second = CreateSnapshotFile(project, "Migrations", ContextWithMigrationsSnapshotFileName);
        var scaffolder = CreateMigrationScaffolder<ContextWithMigrations>();

        var ex = Assert.Throws<OperationException>(
            () => scaffolder.RemoveMigration(
                project, "WebApplication1", force: false, language: null, dryRun: false, offline: true, outputDir: null));

        Assert.Contains(first, ex.Message);
        Assert.Contains(second, ex.Message);
        Assert.True(File.Exists(migrationFile));
    }

    [Fact]
    public void RemoveMigration_warns_when_the_snapshot_is_missing_and_a_new_one_is_written()
    {
        using var project = new TempDirectory();
        var migrationFile = CreateFile(project, "Migrations", SecondMigrationFileName);
        var reporter = new TestOperationReporter();
        var scaffolder = CreateMigrationScaffolder<ContextWithMigrations>(reporter);

        scaffolder.RemoveMigration(
            project, "WebApplication1", force: false, language: null, dryRun: false, offline: true, outputDir: null);

        Assert.False(File.Exists(migrationFile));
        var newSnapshotFile = Assert.Single(
            Directory.EnumerateFiles(project, ContextWithMigrationsSnapshotFileName, SearchOption.AllDirectories));
        Assert.Contains(
            reporter.Messages,
            m => m.Level == LogLevel.Warning
                && m.Message == DesignStrings.SnapshotFileNotFoundCreatingNew(ContextWithMigrationsSnapshotFileName, newSnapshotFile));
    }

    [Fact]
    public void RemoveMigration_throws_and_writes_nothing_when_the_last_migration_was_deleted_and_the_snapshot_is_not_found()
    {
        using var root = new TempDirectory();
        var project = Path.Combine(root, "proj");
        Directory.CreateDirectory(project);
        var migrationFile = CreateFile(root, "other/Migrations", "20200101000000_First.cs");
        var snapshotFile = CreateSnapshotFile(root, "other/Migrations", ContextWithDeletedMigrationSnapshotFileName);
        var snapshotContent = File.ReadAllText(snapshotFile);
        var scaffolder = CreateMigrationScaffolder<ContextWithDeletedMigration>();

        var ex = Assert.Throws<OperationException>(
            () => scaffolder.RemoveMigration(
                project, "WebApplication1", force: false, language: null, dryRun: false, offline: true, outputDir: null));

        Assert.Equal(DesignStrings.RemoveMigrationSnapshotFileNotFound(ContextWithDeletedMigrationSnapshotFileName), ex.Message);
        Assert.True(File.Exists(migrationFile));
        Assert.Equal(snapshotContent, File.ReadAllText(snapshotFile));
        Assert.Empty(Directory.EnumerateFiles(project, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public void RemoveMigration_reverts_snapshot_in_output_dir_when_the_last_migration_was_deleted()
    {
        using var root = new TempDirectory();
        var project = Path.Combine(root, "proj");
        Directory.CreateDirectory(project);
        var migrationFile = CreateFile(root, "other/Migrations", "20200101000000_First.cs");
        var snapshotFile = CreateSnapshotFile(root, "other/Migrations", ContextWithDeletedMigrationSnapshotFileName);
        var scaffolder = CreateMigrationScaffolder<ContextWithDeletedMigration>();

        var files = scaffolder.RemoveMigration(
            project, "WebApplication1", force: false, language: null, dryRun: false, offline: true, outputDir: "../other/Migrations");

        Assert.Null(files.MigrationFile);
        Assert.True(File.Exists(migrationFile));

        // The snapshot is reverted in place, to the target model of the remaining migration
        Assert.DoesNotContain("// existing snapshot", File.ReadAllText(snapshotFile));
        Assert.DoesNotContain("Blogs", File.ReadAllText(snapshotFile));
        Assert.Empty(Directory.EnumerateFiles(project, "*", SearchOption.AllDirectories));
    }

    private static bool CreateJunction(string link, string target)
    {
        using var process = Process.Start(
            new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{target}\"") { CreateNoWindow = true, RedirectStandardOutput = true })!;
        process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return process.ExitCode == 0;
    }

    private const string SecondMigrationFileName = "20200102000000_Second.cs";
    private static readonly string ContextWithMigrationsSnapshotFileName = nameof(ContextWithMigrationsModelSnapshot) + ".cs";

    private static readonly string ContextWithDeletedMigrationSnapshotFileName =
        nameof(ContextWithDeletedMigrationModelSnapshot) + ".cs";

    private static string CreateFile(string projectDir, string relativeDir, string fileName, string content = "// migration")
    {
        var directory = Path.Combine(projectDir, relativeDir.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(directory);
        var file = Path.Combine(directory, fileName);
        File.WriteAllText(file, content);
        return file;
    }

    private static readonly string SnapshotFileName = nameof(ContextWithSnapshotModelSnapshot) + ".cs";

    private static string CreateSnapshotFile(string projectDir, string relativeDir, string? fileName = null)
    {
        var directory = Path.Combine(projectDir, relativeDir.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(directory);
        var file = Path.Combine(directory, fileName ?? SnapshotFileName);
        File.WriteAllText(
            file,
            $"// existing snapshot{Environment.NewLine}namespace {typeof(ContextWithSnapshotModelSnapshot).Namespace};"
            + $"{Environment.NewLine}class {Path.GetFileNameWithoutExtension(file)} {{ }}");
        return file;
    }

    private IMigrationsScaffolder CreateMigrationScaffolder<TContext>(TestOperationReporter? reporter = null)
        where TContext : DbContext, new()
        => CreateMigrationScaffolder<TContext>(out _, reporter: reporter);

    private IMigrationsScaffolder CreateMigrationScaffolder<TContext>(
        out IMigrationsAssembly migrationsAssembly,
        Func<IMigrationsAssembly, IMigrationsAssembly>? decorateMigrationsAssembly = null,
        TestOperationReporter? reporter = null,
        IReadOnlyList<HistoryRow>? appliedMigrations = null,
        Func<MigrationsScaffolderDependencies, MigrationsScaffolder>? createScaffolder = null)
        where TContext : DbContext, new()
    {
        var currentContext = new CurrentDbContext(new TContext());
        var idGenerator = new MigrationsIdGenerator();
        var sqlServerTypeMappingSource = new SqlServerTypeMappingSource(
            TestServiceFactory.Instance.Create<TypeMappingSourceDependencies>(),
            TestServiceFactory.Instance.Create<RelationalTypeMappingSourceDependencies>(),
            TestServiceFactory.Instance.Create<SqlServerSingletonOptions>());
        var sqlServerAnnotationCodeGenerator = new SqlServerAnnotationCodeGenerator(
            new AnnotationCodeGeneratorDependencies(sqlServerTypeMappingSource));
        var code = new CSharpHelper(sqlServerTypeMappingSource);
        reporter ??= new TestOperationReporter();
        var migrationAssembly
            = new MigrationsAssembly(
                currentContext,
                new DbContextOptions<TContext>().WithExtension(new FakeRelationalOptionsExtension()),
                idGenerator,
                new FakeDiagnosticsLogger<DbLoggerCategory.Migrations>());
        migrationsAssembly = decorateMigrationsAssembly?.Invoke(migrationAssembly) ?? migrationAssembly;
        var scaffolderMigrationsAssembly = migrationsAssembly;
        var historyRepository = new MockHistoryRepository(appliedMigrations);

        var services = FakeRelationalTestHelpers.Instance.CreateContextServices();
        var model = new Model().FinalizeModel();
        model.AddRuntimeAnnotation(RelationalAnnotationNames.RelationalModel, new RelationalModel(model));

        createScaffolder ??= dependencies => new MigrationsScaffolder(dependencies);

        return createScaffolder(
            new MigrationsScaffolderDependencies(
                currentContext,
                model,
                scaffolderMigrationsAssembly,
                new MigrationsModelDiffer(
                    new TestRelationalTypeMappingSource(
                        TestServiceFactory.Instance.Create<TypeMappingSourceDependencies>(),
                        TestServiceFactory.Instance.Create<RelationalTypeMappingSourceDependencies>()),
                    new MigrationsAnnotationProvider(
                        new MigrationsAnnotationProviderDependencies()),
                    new RelationalAnnotationProvider(
                        new RelationalAnnotationProviderDependencies()),
                    services.GetRequiredService<IRowIdentityMapFactory>(),
                    services.GetRequiredService<CommandBatchPreparerDependencies>(),
                    new FakeDiagnosticsLogger<DbLoggerCategory.Migrations>()),
                idGenerator,
                new MigrationsCodeGeneratorSelector(
                [
                    new CSharpMigrationsGenerator(
                        new MigrationsCodeGeneratorDependencies(
                            sqlServerAnnotationCodeGenerator),
                        new CSharpMigrationsGeneratorDependencies(
                            code,
                            new CSharpMigrationOperationGenerator(
                                new CSharpMigrationOperationGeneratorDependencies(
                                    code)),
                            new CSharpSnapshotGenerator(
                                new CSharpSnapshotGeneratorDependencies(
                                    code, sqlServerTypeMappingSource, sqlServerAnnotationCodeGenerator)))),
                    new VisualBasicTestMigrationsGenerator(
                        new MigrationsCodeGeneratorDependencies(
                            sqlServerAnnotationCodeGenerator),
                        new CSharpMigrationsGeneratorDependencies(
                            code,
                            new CSharpMigrationOperationGenerator(
                                new CSharpMigrationOperationGeneratorDependencies(
                                    code)),
                            new CSharpSnapshotGenerator(
                                new CSharpSnapshotGeneratorDependencies(
                                    code, sqlServerTypeMappingSource, sqlServerAnnotationCodeGenerator))))
                ]),
                historyRepository,
                reporter,
                new MockProvider(),
                new SnapshotModelProcessor(reporter, services.GetRequiredService<IModelRuntimeInitializer>()),
                new Migrator(
                    migrationAssembly,
                    historyRepository,
                    services.GetRequiredService<IDatabaseCreator>(),
                    services.GetRequiredService<IMigrationsSqlGenerator>(),
                    services.GetRequiredService<IRawSqlCommandBuilder>(),
                    services.GetRequiredService<IMigrationCommandExecutor>(),
                    services.GetRequiredService<IRelationalConnection>(),
                    services.GetRequiredService<ISqlGenerationHelper>(),
                    services.GetRequiredService<ICurrentDbContext>(),
                    services.GetRequiredService<IModelRuntimeInitializer>(),
                    services.GetRequiredService<IDiagnosticsLogger<DbLoggerCategory.Migrations>>(),
                    services.GetRequiredService<IRelationalCommandDiagnosticsLogger>(),
                    services.GetRequiredService<IDatabaseProvider>(),
                    services.GetRequiredService<IMigrationsModelDiffer>(),
                    services.GetRequiredService<IDesignTimeModel>(),
                    services.GetRequiredService<IDbContextOptions>(),
                    services.GetRequiredService<IExecutionStrategy>())));
    }

    // Resolves a file that's linked into the project from somewhere else.
    private class LinkedFileMigrationsScaffolder(MigrationsScaffolderDependencies dependencies, string linkedFile)
        : MigrationsScaffolder(dependencies)
    {
        protected override string? TryGetProjectFile(string projectDir, string fileName)
            => fileName == Path.GetFileName(linkedFile)
                ? linkedFile
                : base.TryGetProjectFile(projectDir, fileName);
    }

    // ReSharper disable once UnusedTypeParameter
    private class GenericContext<T> : DbContext;

    private class ContextWithMigrations : DbContext;

    [DbContext(typeof(ContextWithMigrations))]
    private class ContextWithMigrationsModelSnapshot : ModelSnapshot
    {
        protected override void BuildModel(ModelBuilder modelBuilder)
        {
        }
    }

    [DbContext(typeof(ContextWithMigrations))]
    [Migration("20200101000000_First")]
    private class FirstMigration : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
        }
    }

    [DbContext(typeof(ContextWithMigrations))]
    [Migration("20200102000000_Second")]
    private class SecondMigration : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
        }
    }

    private class ContextWithDeletedMigration : DbContext;

    // Still has the table added by a later migration that was deleted manually, so it differs from the target model of the
    // remaining migration
    [DbContext(typeof(ContextWithDeletedMigration))]
    private class ContextWithDeletedMigrationModelSnapshot : ModelSnapshot
    {
        protected override void BuildModel(ModelBuilder modelBuilder)
            => ContextWithMigrationInitial.BuildBlogs(modelBuilder);
    }

    [DbContext(typeof(ContextWithDeletedMigration))]
    [Migration("20200101000000_First")]
    private class ContextWithDeletedMigrationFirst : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
        }
    }

    private class ContextWithSnapshot : DbContext;

    [DbContext(typeof(ContextWithSnapshot))]
    private class ContextWithSnapshotModelSnapshot : ModelSnapshot
    {
        protected override void BuildModel(ModelBuilder modelBuilder)
        {
        }
    }

    private class ContextWithTableSnapshot : DbContext;

    [DbContext(typeof(ContextWithTableSnapshot))]
    private class ContextWithTableSnapshotModelSnapshot : ModelSnapshot
    {
        protected override void BuildModel(ModelBuilder modelBuilder)
            => modelBuilder.Entity(
                "Blog", b =>
                {
                    b.Property<int>("Id");
                    b.HasKey("Id");
                    b.ToTable("Blogs");
                });
    }

    private class ContextWithMigration : DbContext;

    [DbContext(typeof(ContextWithMigration))]
    private class ContextWithMigrationModelSnapshot : ModelSnapshot
    {
        protected override void BuildModel(ModelBuilder modelBuilder)
            => ContextWithMigrationInitial.BuildBlogs(modelBuilder);
    }

    [DbContext(typeof(ContextWithMigration))]
    [Migration("20200101000000_Initial")]
    private class ContextWithMigrationInitial : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
        }

        protected override void BuildTargetModel(ModelBuilder modelBuilder)
            => BuildBlogs(modelBuilder);

        public static void BuildBlogs(ModelBuilder modelBuilder)
            => modelBuilder.Entity(
                "Blog", b =>
                {
                    b.Property<int>("Id");
                    b.HasKey("Id");
                    b.ToTable("Blogs");
                });
    }

    private class ConstructorStateModelSnapshot(Action<ModelBuilder> buildModel) : ModelSnapshot
    {
        protected override void BuildModel(ModelBuilder modelBuilder)
            => buildModel(modelBuilder);
    }

    private class FakeMigrationsAssembly(ModelSnapshot modelSnapshot) : IMigrationsAssembly
    {
        public IReadOnlyDictionary<string, TypeInfo> Migrations { get; } = new Dictionary<string, TypeInfo>();

        public ModelSnapshot? ModelSnapshot { get; } = modelSnapshot;

        public Assembly Assembly => typeof(FakeMigrationsAssembly).Assembly;

        public string? FindMigrationId(string nameOrId)
            => null;

        public Migration CreateMigration(TypeInfo migrationClass, string activeProvider)
            => throw new NotSupportedException();

        public void AddMigrations(Assembly additionalMigrationsAssembly)
            => throw new NotSupportedException();
    }

    // Generates C# code, but pretends to be a generator for another language, with the file extension of that language
    private class VisualBasicTestMigrationsGenerator(
        MigrationsCodeGeneratorDependencies dependencies,
        CSharpMigrationsGeneratorDependencies csharpDependencies)
        : CSharpMigrationsGenerator(dependencies, csharpDependencies)
    {
        public override string Language
            => "VB";

        public override string FileExtension
            => ".vb";
    }

    private class MockHistoryRepository(IReadOnlyList<HistoryRow>? appliedMigrations = null) : IHistoryRepository
    {
        public virtual LockReleaseBehavior LockReleaseBehavior
            => LockReleaseBehavior.Explicit;

        public string GetBeginIfExistsScript(string migrationId)
            => null!;

        public string GetBeginIfNotExistsScript(string migrationId)
            => null!;

        public string GetCreateScript()
            => null!;

        public string GetCreateIfNotExistsScript()
            => null!;

        public string GetEndIfScript()
            => null!;

        public bool Exists()
            => false;

        public Task<bool> ExistsAsync(CancellationToken cancellationToken)
            => Task.FromResult(false);

        public IReadOnlyList<HistoryRow> GetAppliedMigrations()
            => appliedMigrations!;

        public Task<IReadOnlyList<HistoryRow>> GetAppliedMigrationsAsync(CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<HistoryRow>>(appliedMigrations!);

        public string GetDeleteScript(string migrationId)
            => null!;

        public string GetInsertScript(HistoryRow row)
            => null!;

        public void Create()
            => throw new NotImplementedException();

        public Task CreateAsync(CancellationToken cancellationToken = default)
            => throw new NotImplementedException();

        public IMigrationsDatabaseLock AcquireDatabaseLock()
            => throw new NotImplementedException();

        public Task<IMigrationsDatabaseLock> AcquireDatabaseLockAsync(CancellationToken cancellationToken = default)
            => throw new NotImplementedException();
    }

    private class MockProvider : IDatabaseProvider
    {
        public string Name
            => "Mock.Provider";

        public bool IsConfigured(IDbContextOptions options)
            => true;
    }
}
