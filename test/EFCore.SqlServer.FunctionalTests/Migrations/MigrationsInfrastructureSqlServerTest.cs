// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections.Concurrent;
using System.Data.Common;
using Identity30.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore.Diagnostics.Internal;
using Microsoft.EntityFrameworkCore.Migrations.Internal;
using Microsoft.EntityFrameworkCore.SqlServer.Migrations.Internal;
using Microsoft.EntityFrameworkCore.SqlServer.Storage.Internal;
using Microsoft.EntityFrameworkCore.TestModels.AspNetIdentity;
using static Microsoft.EntityFrameworkCore.Migrations.MigrationsInfrastructureFixtureBase;

// ReSharper disable InconsistentNaming
namespace Microsoft.EntityFrameworkCore.Migrations
{
    [ConditionalClass(typeof(SqlServerTestEnvironment), nameof(SqlServerTestEnvironment.IsNotAzureSql)), SkipOnCI("Flaky on CI")]
    public class MigrationsInfrastructureSqlServerTest(
        MigrationsInfrastructureSqlServerTest.MigrationsInfrastructureSqlServerFixture fixture)
        : MigrationsInfrastructureTestBase<MigrationsInfrastructureSqlServerTest.MigrationsInfrastructureSqlServerFixture>(fixture)
    {
        public override void Can_apply_range_of_migrations()
        {
            base.Can_apply_range_of_migrations();

            var sql = @"CREATE DATABASE TransactionSuppressed;" + Environment.NewLine;

            Assert.Equal(
                RelationalResources.LogNonTransactionalMigrationOperationWarning(new TestLogger<TestRelationalLoggingDefinitions>())
                    .GenerateMessage(sql, "Migration3"),
                Fixture.TestSqlLoggerFactory.Log.Single(l => l.Id == RelationalEventId.NonTransactionalMigrationOperationWarning).Message);
        }

        public override async Task Can_generate_migration_from_initial_database_to_initial()
        {
            await base.Can_generate_migration_from_initial_database_to_initial();

            Assert.Equal(
                """
IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO


""",
                Sql,
                ignoreLineEndingDifferences: true);
        }

        public override async Task Can_generate_no_migration_script()
        {
            await base.Can_generate_no_migration_script();

            Assert.Equal(
                """
IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO


""",
                Sql,
                ignoreLineEndingDifferences: true);
        }

        public override async Task Can_generate_up_and_down_scripts()
        {
            await base.Can_generate_up_and_down_scripts();

            Assert.Equal(
                """
IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
CREATE TABLE [Table1] (
    [Id] int NOT NULL,
    [Foo] int NOT NULL,
    [Description] nvarchar(max) NOT NULL,
    CONSTRAINT [PK_Table1] PRIMARY KEY ([Id])
);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'00000000000001_Migration1', N'7.0.0-test');

COMMIT;
GO

BEGIN TRANSACTION;
EXEC sp_rename N'[Table1].[Foo]', N'Bar', 'COLUMN';

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'00000000000002_Migration2', N'7.0.0-test');

COMMIT;
GO

CREATE DATABASE TransactionSuppressed;
GO

DROP DATABASE TransactionSuppressed;
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'00000000000003_Migration3', N'7.0.0-test');
GO

CREATE PROCEDURE [dbo].[GotoReproduction]
AS
BEGIN
    DECLARE @Counter int;
    SET @Counter = 1;
    WHILE @Counter < 10
    BEGIN
        SELECT @Counter
        SET @Counter = @Counter + 1
        IF @Counter = 4 GOTO Branch_One --Jumps to the first branch.
        IF @Counter = 5 GOTO Branch_Two --This will never execute.
    END
    Branch_One:
        SELECT 'Jumping To Branch One.'
        GOTO Branch_Three; --This will prevent Branch_Two from executing.'
    Branch_Two:
        SELECT 'Jumping To Branch Two.'
    Branch_Three:
        SELECT 'Jumping To Branch Three.'
END;

GO
SELECT GetDate();
--GO
SELECT GetDate()
GO
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'00000000000004_Migration4', N'7.0.0-test');
GO

BEGIN TRANSACTION;
INSERT INTO Table1 (Id, Bar, Description) VALUES (-1, 3, 'Value With

Empty Lines')

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'00000000000005_Migration5', N'7.0.0-test');

COMMIT;
GO

BEGIN TRANSACTION;
INSERT INTO Table1 (Id, Bar, Description) VALUES (-2, 4, 'GO
Value With

Empty Lines')

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'00000000000006_Migration6', N'7.0.0-test');

COMMIT;
GO

BEGIN TRANSACTION;
INSERT INTO Table1 (Id, Bar, Description) VALUES (-3, 5, '--Start
GO
Value With

GO

Empty Lines;
GO
')

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'00000000000007_Migration7', N'7.0.0-test');

COMMIT;
GO

BEGIN TRANSACTION;
DELETE FROM [__EFMigrationsHistory]
WHERE [MigrationId] = N'00000000000007_Migration7';

COMMIT;
GO

BEGIN TRANSACTION;
DELETE FROM [__EFMigrationsHistory]
WHERE [MigrationId] = N'00000000000006_Migration6';

COMMIT;
GO

BEGIN TRANSACTION;
DELETE FROM [__EFMigrationsHistory]
WHERE [MigrationId] = N'00000000000005_Migration5';

COMMIT;
GO

BEGIN TRANSACTION;
DELETE FROM [__EFMigrationsHistory]
WHERE [MigrationId] = N'00000000000004_Migration4';

COMMIT;
GO

BEGIN TRANSACTION;
DELETE FROM [__EFMigrationsHistory]
WHERE [MigrationId] = N'00000000000003_Migration3';

COMMIT;
GO

BEGIN TRANSACTION;
EXEC sp_rename N'[Table1].[Bar]', N'Foo', 'COLUMN';

DELETE FROM [__EFMigrationsHistory]
WHERE [MigrationId] = N'00000000000002_Migration2';

COMMIT;
GO

BEGIN TRANSACTION;
DROP TABLE [Table1];

DELETE FROM [__EFMigrationsHistory]
WHERE [MigrationId] = N'00000000000001_Migration1';

COMMIT;
GO


""",
                Sql,
                ignoreLineEndingDifferences: true);
        }

        public override async Task Can_generate_up_and_down_scripts_noTransactions()
        {
            await base.Can_generate_up_and_down_scripts_noTransactions();

            Assert.Equal(
                """
IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

CREATE TABLE [Table1] (
    [Id] int NOT NULL,
    [Foo] int NOT NULL,
    [Description] nvarchar(max) NOT NULL,
    CONSTRAINT [PK_Table1] PRIMARY KEY ([Id])
);
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'00000000000001_Migration1', N'7.0.0-test');
GO

EXEC sp_rename N'[Table1].[Foo]', N'Bar', 'COLUMN';
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'00000000000002_Migration2', N'7.0.0-test');
GO

CREATE DATABASE TransactionSuppressed;
GO

DROP DATABASE TransactionSuppressed;
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'00000000000003_Migration3', N'7.0.0-test');
GO

CREATE PROCEDURE [dbo].[GotoReproduction]
AS
BEGIN
    DECLARE @Counter int;
    SET @Counter = 1;
    WHILE @Counter < 10
    BEGIN
        SELECT @Counter
        SET @Counter = @Counter + 1
        IF @Counter = 4 GOTO Branch_One --Jumps to the first branch.
        IF @Counter = 5 GOTO Branch_Two --This will never execute.
    END
    Branch_One:
        SELECT 'Jumping To Branch One.'
        GOTO Branch_Three; --This will prevent Branch_Two from executing.'
    Branch_Two:
        SELECT 'Jumping To Branch Two.'
    Branch_Three:
        SELECT 'Jumping To Branch Three.'
END;

GO
SELECT GetDate();
--GO
SELECT GetDate()
GO
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'00000000000004_Migration4', N'7.0.0-test');
GO

INSERT INTO Table1 (Id, Bar, Description) VALUES (-1, 3, 'Value With

Empty Lines')
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'00000000000005_Migration5', N'7.0.0-test');
GO

INSERT INTO Table1 (Id, Bar, Description) VALUES (-2, 4, 'GO
Value With

Empty Lines')
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'00000000000006_Migration6', N'7.0.0-test');
GO

INSERT INTO Table1 (Id, Bar, Description) VALUES (-3, 5, '--Start
GO
Value With

GO

Empty Lines;
GO
')
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'00000000000007_Migration7', N'7.0.0-test');
GO

DELETE FROM [__EFMigrationsHistory]
WHERE [MigrationId] = N'00000000000007_Migration7';
GO

DELETE FROM [__EFMigrationsHistory]
WHERE [MigrationId] = N'00000000000006_Migration6';
GO

DELETE FROM [__EFMigrationsHistory]
WHERE [MigrationId] = N'00000000000005_Migration5';
GO

DELETE FROM [__EFMigrationsHistory]
WHERE [MigrationId] = N'00000000000004_Migration4';
GO

DELETE FROM [__EFMigrationsHistory]
WHERE [MigrationId] = N'00000000000003_Migration3';
GO

EXEC sp_rename N'[Table1].[Bar]', N'Foo', 'COLUMN';
GO

DELETE FROM [__EFMigrationsHistory]
WHERE [MigrationId] = N'00000000000002_Migration2';
GO

DROP TABLE [Table1];
GO

DELETE FROM [__EFMigrationsHistory]
WHERE [MigrationId] = N'00000000000001_Migration1';
GO


""",
                Sql,
                ignoreLineEndingDifferences: true);
        }

        public override async Task Can_generate_one_up_and_down_script()
        {
            await base.Can_generate_one_up_and_down_script();

            Assert.Equal(
                """
BEGIN TRANSACTION;
EXEC sp_rename N'[Table1].[Foo]', N'Bar', 'COLUMN';

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'00000000000002_Migration2', N'7.0.0-test');

COMMIT;
GO

BEGIN TRANSACTION;
EXEC sp_rename N'[Table1].[Bar]', N'Foo', 'COLUMN';

DELETE FROM [__EFMigrationsHistory]
WHERE [MigrationId] = N'00000000000002_Migration2';

COMMIT;
GO


""",
                Sql,
                ignoreLineEndingDifferences: true);
        }

        public override async Task Can_generate_up_and_down_script_using_names()
        {
            await base.Can_generate_up_and_down_script_using_names();

            Assert.Equal(
                """
BEGIN TRANSACTION;
EXEC sp_rename N'[Table1].[Foo]', N'Bar', 'COLUMN';

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'00000000000002_Migration2', N'7.0.0-test');

COMMIT;
GO

BEGIN TRANSACTION;
EXEC sp_rename N'[Table1].[Bar]', N'Foo', 'COLUMN';

DELETE FROM [__EFMigrationsHistory]
WHERE [MigrationId] = N'00000000000002_Migration2';

COMMIT;
GO


""",
                Sql,
                ignoreLineEndingDifferences: true);
        }

        public override async Task Can_generate_idempotent_up_and_down_scripts()
        {
            await base.Can_generate_idempotent_up_and_down_scripts();

            Assert.Equal(
                """
IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'00000000000001_Migration1'
)
BEGIN
    CREATE TABLE [Table1] (
        [Id] int NOT NULL,
        [Foo] int NOT NULL,
        [Description] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_Table1] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'00000000000001_Migration1'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'00000000000001_Migration1', N'7.0.0-test');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'00000000000002_Migration2'
)
BEGIN
    EXEC sp_rename N'[Table1].[Foo]', N'Bar', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'00000000000002_Migration2'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'00000000000002_Migration2', N'7.0.0-test');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'00000000000002_Migration2'
)
BEGIN
    EXEC sp_rename N'[Table1].[Bar]', N'Foo', 'COLUMN';
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'00000000000002_Migration2'
)
BEGIN
    DELETE FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'00000000000002_Migration2';
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'00000000000001_Migration1'
)
BEGIN
    DROP TABLE [Table1];
END;

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'00000000000001_Migration1'
)
BEGIN
    DELETE FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'00000000000001_Migration1';
END;

COMMIT;
GO


""",
                Sql,
                ignoreLineEndingDifferences: true);
        }

        public override async Task Can_generate_idempotent_up_and_down_scripts_noTransactions()
        {
            await base.Can_generate_idempotent_up_and_down_scripts_noTransactions();

            Assert.Equal(
                """
IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'00000000000001_Migration1'
)
BEGIN
    CREATE TABLE [Table1] (
        [Id] int NOT NULL,
        [Foo] int NOT NULL,
        [Description] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_Table1] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'00000000000001_Migration1'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'00000000000001_Migration1', N'7.0.0-test');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'00000000000002_Migration2'
)
BEGIN
    EXEC sp_rename N'[Table1].[Foo]', N'Bar', 'COLUMN';
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'00000000000002_Migration2'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'00000000000002_Migration2', N'7.0.0-test');
END;
GO

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'00000000000002_Migration2'
)
BEGIN
    EXEC sp_rename N'[Table1].[Bar]', N'Foo', 'COLUMN';
END;
GO

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'00000000000002_Migration2'
)
BEGIN
    DELETE FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'00000000000002_Migration2';
END;
GO

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'00000000000001_Migration1'
)
BEGIN
    DROP TABLE [Table1];
END;
GO

IF EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'00000000000001_Migration1'
)
BEGIN
    DELETE FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'00000000000001_Migration1';
END;
GO


""",
                Sql,
                ignoreLineEndingDifferences: true);
        }

        public override void Can_get_active_provider()
        {
            base.Can_get_active_provider();

            Assert.Equal("Microsoft.EntityFrameworkCore.SqlServer", ActiveProvider);
        }

        [Fact]
        public void Throws_when_no_migrations()
        {
            using var context = new DbContext(
                Fixture.TestStore.AddProviderOptions(
                    new DbContextOptionsBuilder().EnableServiceProviderCaching(false)).Options);

            context.Database.EnsureDeleted();
            GiveMeSomeTime(context);

            Assert.Equal(
                CoreStrings.WarningAsErrorTemplate(
                    RelationalEventId.MigrationsNotFound.ToString(),
                    RelationalResources.LogNoMigrationsFound(new TestLogger<TestRelationalLoggingDefinitions>())
                        .GenerateMessage(typeof(DbContext).Assembly.GetName().Name!),
                    "RelationalEventId.MigrationsNotFound"),
                Assert.Throws<InvalidOperationException>(context.Database.Migrate).Message);
        }

        [Fact]
        public async Task Throws_when_no_migrations_async()
        {
            using var context = new DbContext(
                Fixture.TestStore.AddProviderOptions(
                    new DbContextOptionsBuilder().EnableServiceProviderCaching(false)).Options);

            await context.Database.EnsureDeletedAsync();
            await GiveMeSomeTimeAsync(context);

            Assert.Equal(
                CoreStrings.WarningAsErrorTemplate(
                    RelationalEventId.MigrationsNotFound.ToString(),
                    RelationalResources.LogNoMigrationsFound(new TestLogger<TestRelationalLoggingDefinitions>())
                        .GenerateMessage(typeof(DbContext).Assembly.GetName().Name!),
                    "RelationalEventId.MigrationsNotFound"),
                (await Assert.ThrowsAsync<InvalidOperationException>(() => context.Database.MigrateAsync())).Message);
        }

        [Fact]
        public void Throws_when_no_snapshot()
        {
            using var context = new MigrationsContext(
                Fixture.TestStore.AddProviderOptions(
                    new DbContextOptionsBuilder().EnableServiceProviderCaching(false)
                        .ConfigureWarnings(e => e.Throw(RelationalEventId.ModelSnapshotNotFound))).Options);

            context.Database.EnsureDeleted();
            GiveMeSomeTime(context);

            Assert.Equal(
                CoreStrings.WarningAsErrorTemplate(
                    RelationalEventId.ModelSnapshotNotFound.ToString(),
                    RelationalResources.LogNoModelSnapshotFound(new TestLogger<TestRelationalLoggingDefinitions>())
                        .GenerateMessage(typeof(MigrationsContext).Assembly.GetName().Name!),
                    "RelationalEventId.ModelSnapshotNotFound"),
                Assert.Throws<InvalidOperationException>(context.Database.Migrate).Message);
        }

        [Fact]
        public async Task Throws_when_no_snapshot_async()
        {
            using var context = new MigrationsContext(
                Fixture.TestStore.AddProviderOptions(
                    new DbContextOptionsBuilder().EnableServiceProviderCaching(false)
                        .ConfigureWarnings(e => e.Throw(RelationalEventId.ModelSnapshotNotFound))).Options);

            await context.Database.EnsureDeletedAsync();
            await GiveMeSomeTimeAsync(context);

            Assert.Equal(
                CoreStrings.WarningAsErrorTemplate(
                    RelationalEventId.ModelSnapshotNotFound.ToString(),
                    RelationalResources.LogNoModelSnapshotFound(new TestLogger<TestRelationalLoggingDefinitions>())
                        .GenerateMessage(typeof(MigrationsContext).Assembly.GetName().Name!),
                    "RelationalEventId.ModelSnapshotNotFound"),
                (await Assert.ThrowsAsync<InvalidOperationException>(() => context.Database.MigrateAsync())).Message);
        }

        [Fact]
        public void Throws_for_old_migration_version()
        {
            using var context = new BloggingContext(
                Fixture.TestStore.AddProviderOptions(
                    new DbContextOptionsBuilder().EnableServiceProviderCaching(false)
                        .ConfigureWarnings(e => e.Throw(RelationalEventId.OldMigrationVersionWarning))).Options,
                randomData: false);

            context.Database.EnsureDeleted();
            GiveMeSomeTime(context);

            Assert.Equal(
                CoreStrings.WarningAsErrorTemplate(
                    RelationalEventId.OldMigrationVersionWarning.ToString(),
                    RelationalResources.LogOldMigrationVersion(new TestLogger<TestRelationalLoggingDefinitions>())
                        .GenerateMessage(nameof(BloggingContext), "9.0.0"),
                    "RelationalEventId.OldMigrationVersionWarning"),
                Assert.Throws<InvalidOperationException>(context.Database.Migrate).Message);
        }

        [Fact]
        public async Task Throws_for_old_migration_version_async()
        {
            using var context = new BloggingContext(
                Fixture.TestStore.AddProviderOptions(
                    new DbContextOptionsBuilder().EnableServiceProviderCaching(false)
                        .ConfigureWarnings(e => e.Throw(RelationalEventId.OldMigrationVersionWarning))).Options,
                randomData: false);

            await context.Database.EnsureDeletedAsync();
            await GiveMeSomeTimeAsync(context);

            Assert.Equal(
                CoreStrings.WarningAsErrorTemplate(
                    RelationalEventId.OldMigrationVersionWarning.ToString(),
                    RelationalResources.LogOldMigrationVersion(new TestLogger<TestRelationalLoggingDefinitions>())
                        .GenerateMessage(nameof(BloggingContext), "9.0.0"),
                    "RelationalEventId.OldMigrationVersionWarning"),
                (await Assert.ThrowsAsync<InvalidOperationException>(() => context.Database.MigrateAsync())).Message);
        }

        [Fact]
        public void Throws_for_nondeterministic_HasData()
        {
            using var context = new BloggingContext(
                Fixture.TestStore.AddProviderOptions(
                    new DbContextOptionsBuilder().EnableServiceProviderCaching(false)).Options,
                randomData: true);

            context.Database.EnsureDeleted();
            GiveMeSomeTime(context);

            Assert.Equal(
                CoreStrings.WarningAsErrorTemplate(
                    RelationalEventId.PendingModelChangesWarning.ToString(),
                    RelationalResources.LogNonDeterministicModel(new TestLogger<TestRelationalLoggingDefinitions>())
                        .GenerateMessage(nameof(BloggingContext)),
                    "RelationalEventId.PendingModelChangesWarning"),
                Assert.Throws<InvalidOperationException>(context.Database.Migrate).Message);
        }

        [Fact]
        public async Task Throws_for_nondeterministic_HasData_async()
        {
            using var context = new BloggingContext(
                Fixture.TestStore.AddProviderOptions(
                    new DbContextOptionsBuilder().EnableServiceProviderCaching(false)).Options,
                randomData: true);

            await context.Database.EnsureDeletedAsync();
            await GiveMeSomeTimeAsync(context);

            Assert.Equal(
                CoreStrings.WarningAsErrorTemplate(
                    RelationalEventId.PendingModelChangesWarning.ToString(),
                    RelationalResources.LogNonDeterministicModel(new TestLogger<TestRelationalLoggingDefinitions>())
                        .GenerateMessage(nameof(BloggingContext)),
                    "RelationalEventId.PendingModelChangesWarning"),
                (await Assert.ThrowsAsync<InvalidOperationException>(() => context.Database.MigrateAsync())).Message);
        }

        [Fact]
        public async Task Empty_Migration_Creates_Database()
        {
            using var context = new BloggingContext(
                Fixture.TestStore.AddProviderOptions(
                    new DbContextOptionsBuilder().EnableServiceProviderCaching(false)).Options);

            context.Database.EnsureDeleted();
            GiveMeSomeTime(context);

            var creator = (SqlServerDatabaseCreator)context.GetService<IRelationalDatabaseCreator>();
            creator.RetryTimeout = TimeSpan.FromMinutes(10);

            await context.Database.MigrateAsync("Empty");

            Assert.True(creator.Exists());
        }

        [Fact]
        public void Non_transactional_migration_is_retried()
        {
            using var context = new BloggingContext(
                Fixture.TestStore.AddProviderOptions(
                        new DbContextOptionsBuilder().EnableServiceProviderCaching(false))
                    .ConfigureWarnings(e => e.Log(
                        RelationalEventId.PendingModelChangesWarning, RelationalEventId.NonTransactionalMigrationOperationWarning))
                    .UseLoggerFactory(Fixture.TestSqlLoggerFactory).Options);

            context.Database.EnsureDeleted();
            GiveMeSomeTime(context);

            Fixture.TestSqlLoggerFactory.Clear();

            var creator = (SqlServerDatabaseCreator)context.GetService<IRelationalDatabaseCreator>();
            creator.RetryTimeout = TimeSpan.FromMinutes(10);

            context.Database.Migrate();

            Assert.Equal(
                """
CREATE DATABASE [MigrationsTest];

IF SERVERPROPERTY('EngineEdition') <> 5
BEGIN
    ALTER DATABASE [MigrationsTest] SET READ_COMMITTED_SNAPSHOT ON;
END;

SELECT 1

DECLARE @result int;
EXEC @result = sp_getapplock @Resource = '__EFMigrationsLock', @LockOwner = 'Session', @LockMode = 'Exclusive';
SELECT @result

IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;

SELECT 1

SELECT OBJECT_ID(N'[__EFMigrationsHistory]');

SELECT [MigrationId], [ProductVersion]
FROM [__EFMigrationsHistory]
ORDER BY [MigrationId];

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'00000000000000_Empty', N'7.0.0-test');

--Before

IF OBJECT_ID(N'Blogs', N'U') IS NULL
BEGIN
    CREATE TABLE [Blogs] (
        [Id] int NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_Blogs] PRIMARY KEY ([Id])
    );

    THROW 65536, 'Test', 0;
END

DECLARE @result int = 0;
IF APPLOCK_MODE('public', '__EFMigrationsLock', 'Session') <> 'NoLock'
    EXEC @result = sp_releaseapplock @Resource = '__EFMigrationsLock', @LockOwner = 'Session';
SELECT @result

DECLARE @result int;
EXEC @result = sp_getapplock @Resource = '__EFMigrationsLock', @LockOwner = 'Session', @LockMode = 'Exclusive';
SELECT @result

SELECT 1

SELECT OBJECT_ID(N'[__EFMigrationsHistory]');

SELECT [MigrationId], [ProductVersion]
FROM [__EFMigrationsHistory]
ORDER BY [MigrationId];

IF OBJECT_ID(N'Blogs', N'U') IS NULL
BEGIN
    CREATE TABLE [Blogs] (
        [Id] int NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_Blogs] PRIMARY KEY ([Id])
    );

    THROW 65536, 'Test', 0;
END

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'00000000000001_Migration1', N'7.0.0-test');

--After

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'00000000000002_Migration2', N'7.0.0-test');

DECLARE @result int = 0;
IF APPLOCK_MODE('public', '__EFMigrationsLock', 'Session') <> 'NoLock'
    EXEC @result = sp_releaseapplock @Resource = '__EFMigrationsLock', @LockOwner = 'Session';
SELECT @result
""",
                Fixture.TestSqlLoggerFactory.Sql.Replace(ProductInfo.GetVersion(), "7.0.0-test"),
                ignoreLineEndingDifferences: true);
        }

        [Fact]
        public async Task Non_transactional_migration_is_retried_async()
        {
            using var context = new BloggingContext(
                Fixture.TestStore.AddProviderOptions(
                        new DbContextOptionsBuilder().EnableServiceProviderCaching(false))
                    .ConfigureWarnings(e => e.Log(
                        RelationalEventId.PendingModelChangesWarning, RelationalEventId.NonTransactionalMigrationOperationWarning))
                    .UseLoggerFactory(Fixture.TestSqlLoggerFactory).Options);

            context.Database.EnsureDeleted();
            GiveMeSomeTime(context);

            Fixture.TestSqlLoggerFactory.Clear();

            var creator = (SqlServerDatabaseCreator)context.GetService<IRelationalDatabaseCreator>();
            creator.RetryTimeout = TimeSpan.FromMinutes(10);

            await context.Database.MigrateAsync();

            Assert.Equal(
                """
CREATE DATABASE [MigrationsTest];

IF SERVERPROPERTY('EngineEdition') <> 5
BEGIN
    ALTER DATABASE [MigrationsTest] SET READ_COMMITTED_SNAPSHOT ON;
END;

SELECT 1

DECLARE @result int;
EXEC @result = sp_getapplock @Resource = '__EFMigrationsLock', @LockOwner = 'Session', @LockMode = 'Exclusive';
SELECT @result

IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;

SELECT 1

SELECT OBJECT_ID(N'[__EFMigrationsHistory]');

SELECT [MigrationId], [ProductVersion]
FROM [__EFMigrationsHistory]
ORDER BY [MigrationId];

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'00000000000000_Empty', N'7.0.0-test');

--Before

IF OBJECT_ID(N'Blogs', N'U') IS NULL
BEGIN
    CREATE TABLE [Blogs] (
        [Id] int NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_Blogs] PRIMARY KEY ([Id])
    );

    THROW 65536, 'Test', 0;
END

DECLARE @result int = 0;
IF APPLOCK_MODE('public', '__EFMigrationsLock', 'Session') <> 'NoLock'
    EXEC @result = sp_releaseapplock @Resource = '__EFMigrationsLock', @LockOwner = 'Session';
SELECT @result

DECLARE @result int;
EXEC @result = sp_getapplock @Resource = '__EFMigrationsLock', @LockOwner = 'Session', @LockMode = 'Exclusive';
SELECT @result

SELECT 1

SELECT OBJECT_ID(N'[__EFMigrationsHistory]');

SELECT [MigrationId], [ProductVersion]
FROM [__EFMigrationsHistory]
ORDER BY [MigrationId];

IF OBJECT_ID(N'Blogs', N'U') IS NULL
BEGIN
    CREATE TABLE [Blogs] (
        [Id] int NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_Blogs] PRIMARY KEY ([Id])
    );

    THROW 65536, 'Test', 0;
END

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'00000000000001_Migration1', N'7.0.0-test');

--After

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'00000000000002_Migration2', N'7.0.0-test');

DECLARE @result int = 0;
IF APPLOCK_MODE('public', '__EFMigrationsLock', 'Session') <> 'NoLock'
    EXEC @result = sp_releaseapplock @Resource = '__EFMigrationsLock', @LockOwner = 'Session';
SELECT @result
""",
                Fixture.TestSqlLoggerFactory.Sql.Replace(ProductInfo.GetVersion(), "7.0.0-test"),
                ignoreLineEndingDifferences: true);
        }

        private class BloggingContext(DbContextOptions options, bool? randomData = null) : DbContext(options)
        {
            // ReSharper disable once UnusedMember.Local
            public DbSet<Blog> Blogs { get; set; } = null!;

            // ReSharper disable once ClassNeverInstantiated.Local
            public class Blog
            {
                // ReSharper disable UnusedMember.Local
                public int Id { get; set; }

                public string? Name { get; set; }
                // ReSharper restore UnusedMember.Local
            }

            protected override void OnModelCreating(ModelBuilder modelBuilder)
            {
                if (randomData != null)
                {
                    modelBuilder.Entity<Blog>().HasData(
                        new Blog { Id = randomData.Value ? (int)new Random().NextInt64(int.MaxValue) : 1, Name = "HalfADonkey" });
                }
            }
        }

        [DbContext(typeof(BloggingContext))]
        private class BloggingContextSnapshot : ModelSnapshot
        {
            protected override void BuildModel(ModelBuilder modelBuilder)
            {
#pragma warning disable 612, 618
                modelBuilder
                    .HasAnnotation("ProductVersion", "9.0.0")
                    .HasAnnotation("Relational:MaxIdentifierLength", 128);

                modelBuilder.UseIdentityColumns();

                modelBuilder.Entity(
                    "Microsoft.EntityFrameworkCore.Migrations.MigrationsInfrastructureSqlServerTest+BloggingContext+Blog", b =>
                    {
                        b.Property<int>("Id")
                            .ValueGeneratedOnAdd()
                            .HasColumnType("int");

                        b.Property<int>("Id").UseIdentityColumn();

                        b.Property<string>("Name")
                            .HasColumnType("nvarchar(max)");

                        b.HasKey("Id");

                        b.ToTable("Blogs");
                    });
#pragma warning restore 612, 618
            }
        }

        [DbContext(typeof(BloggingContext)), Migration("00000000000000_Empty")]
        private class EmptyMigration : Migration
        {
            protected override void Up(MigrationBuilder migrationBuilder)
            {
            }
        }

        [DbContext(typeof(BloggingContext)), Migration("00000000000001_Migration1")]
        private class BloggingMigration1 : Migration
        {
            protected override void Up(MigrationBuilder migrationBuilder)
            {
                migrationBuilder.Sql("--Before", suppressTransaction: true);
                migrationBuilder.Sql(
                    """
IF OBJECT_ID(N'Blogs', N'U') IS NULL
BEGIN
    CREATE TABLE [Blogs] (
        [Id] int NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_Blogs] PRIMARY KEY ([Id])
    );

    THROW 65536, 'Test', 0;
END
""", suppressTransaction: true);
            }

            protected override void Down(MigrationBuilder migrationBuilder)
            {
            }
        }

        [DbContext(typeof(BloggingContext)), Migration("00000000000002_Migration2")]
        private class BloggingMigration2 : Migration
        {
            protected override void Up(MigrationBuilder migrationBuilder)
                => migrationBuilder.Sql("--After");

            protected override void Down(MigrationBuilder migrationBuilder)
            {
            }
        }

        public override void Can_diff_against_2_2_model()
        {
            using var context = new ModelSnapshot22.BloggingContext();
            DiffSnapshot(new BloggingContextModelSnapshot22(), context);
        }

        public class BloggingContextModelSnapshot22 : ModelSnapshot
        {
            protected override void BuildModel(ModelBuilder modelBuilder)
            {
#pragma warning disable 612, 618
                modelBuilder
                    .HasAnnotation("ProductVersion", "2.2.4-servicing-10062")
                    .HasAnnotation("Relational:MaxIdentifierLength", 128)
                    .HasAnnotation("SqlServer:ValueGenerationStrategy", SqlServerValueGenerationStrategy.IdentityColumn);

                modelBuilder.Entity(
                    "ModelSnapshot22.Blog", b =>
                    {
                        b.Property<int>("Id")
                            .ValueGeneratedOnAdd()
                            .HasAnnotation("SqlServer:ValueGenerationStrategy", SqlServerValueGenerationStrategy.IdentityColumn);

                        b.Property<string>("Name");

                        b.HasKey("Id");

                        b.ToTable("Blogs");

                        b.HasData(
                            new { Id = 1, Name = "HalfADonkey" });
                    });

                modelBuilder.Entity(
                    "ModelSnapshot22.Post", b =>
                    {
                        b.Property<int>("Id")
                            .ValueGeneratedOnAdd()
                            .HasAnnotation("SqlServer:ValueGenerationStrategy", SqlServerValueGenerationStrategy.IdentityColumn);

                        b.Property<int?>("BlogId");

                        b.Property<string>("Content");

                        b.Property<DateTime>("EditDate");

                        b.Property<string>("Title");

                        b.HasKey("Id");

                        b.HasIndex("BlogId");

                        b.ToTable("Post");
                    });

                modelBuilder.Entity(
                    "ModelSnapshot22.Post", b => b.HasOne("ModelSnapshot22.Blog", "Blog")
                        .WithMany("Posts")
                        .HasForeignKey("BlogId"));
#pragma warning restore 612, 618
            }
        }

        public override void Can_diff_against_2_1_ASP_NET_Identity_model()
        {
            using var context = new ApplicationDbContext();
            DiffSnapshot(new AspNetIdentity21ModelSnapshot(), context);
        }

        public class AspNetIdentity21ModelSnapshot : ModelSnapshot
        {
            protected override void BuildModel(ModelBuilder modelBuilder)
            {
#pragma warning disable 612, 618
                modelBuilder
                    .HasAnnotation("ProductVersion", "2.1.0")
                    .HasAnnotation("Relational:MaxIdentifierLength", 128)
                    .HasAnnotation("SqlServer:ValueGenerationStrategy", SqlServerValueGenerationStrategy.IdentityColumn);

                modelBuilder.Entity(
                    "Microsoft.AspNetCore.Identity.IdentityRole", b =>
                    {
                        b.Property<string>("Id")
                            .ValueGeneratedOnAdd();

                        b.Property<string>("ConcurrencyStamp")
                            .IsConcurrencyToken();

                        b.Property<string>("Name")
                            .HasMaxLength(256);

                        b.Property<string>("NormalizedName")
                            .HasMaxLength(256);

                        b.HasKey("Id");

                        b.HasIndex("NormalizedName")
                            .IsUnique()
                            .HasName("RoleNameIndex") // Don't change to HasDatabaseName
                            .HasFilter("[NormalizedName] IS NOT NULL");

                        b.ToTable("AspNetRoles");
                    });

                modelBuilder.Entity(
                    "Microsoft.AspNetCore.Identity.IdentityRoleClaim<string>", b =>
                    {
                        b.Property<int>("Id")
                            .ValueGeneratedOnAdd()
                            .HasAnnotation("SqlServer:ValueGenerationStrategy", SqlServerValueGenerationStrategy.IdentityColumn);

                        b.Property<string>("ClaimType");

                        b.Property<string>("ClaimValue");

                        b.Property<string>("RoleId")
                            .IsRequired();

                        b.HasKey("Id");

                        b.HasIndex("RoleId");

                        b.ToTable("AspNetRoleClaims");
                    });

                modelBuilder.Entity(
                    "Microsoft.AspNetCore.Identity.IdentityUser", b =>
                    {
                        b.Property<string>("Id")
                            .ValueGeneratedOnAdd();

                        b.Property<int>("AccessFailedCount");

                        b.Property<string>("ConcurrencyStamp")
                            .IsConcurrencyToken();

                        b.Property<string>("Email")
                            .HasMaxLength(256);

                        b.Property<bool>("EmailConfirmed");

                        b.Property<bool>("LockoutEnabled");

                        b.Property<DateTimeOffset?>("LockoutEnd");

                        b.Property<string>("NormalizedEmail")
                            .HasMaxLength(256);

                        b.Property<string>("NormalizedUserName")
                            .HasMaxLength(256);

                        b.Property<string>("PasswordHash");

                        b.Property<string>("PhoneNumber");

                        b.Property<bool>("PhoneNumberConfirmed");

                        b.Property<string>("SecurityStamp");

                        b.Property<bool>("TwoFactorEnabled");

                        b.Property<string>("UserName")
                            .HasMaxLength(256);

                        b.HasKey("Id");

                        b.HasIndex("NormalizedEmail")
                            .HasName("EmailIndex");

                        b.HasIndex("NormalizedUserName")
                            .IsUnique()
                            .HasName("UserNameIndex")
                            .HasFilter("[NormalizedUserName] IS NOT NULL");

                        b.ToTable("AspNetUsers");
                    });

                modelBuilder.Entity(
                    "Microsoft.AspNetCore.Identity.IdentityUserClaim<string>", b =>
                    {
                        b.Property<int>("Id")
                            .ValueGeneratedOnAdd()
                            .HasAnnotation("SqlServer:ValueGenerationStrategy", SqlServerValueGenerationStrategy.IdentityColumn);

                        b.Property<string>("ClaimType");

                        b.Property<string>("ClaimValue");

                        b.Property<string>("UserId")
                            .IsRequired();

                        b.HasKey("Id");

                        b.HasIndex("UserId");

                        b.ToTable("AspNetUserClaims");
                    });

                modelBuilder.Entity(
                    "Microsoft.AspNetCore.Identity.IdentityUserLogin<string>", b =>
                    {
                        b.Property<string>("LoginProvider")
                            .HasMaxLength(128);

                        b.Property<string>("ProviderKey")
                            .HasMaxLength(128);

                        b.Property<string>("ProviderDisplayName");

                        b.Property<string>("UserId")
                            .IsRequired();

                        b.HasKey("LoginProvider", "ProviderKey");

                        b.HasIndex("UserId");

                        b.ToTable("AspNetUserLogins");
                    });

                modelBuilder.Entity(
                    "Microsoft.AspNetCore.Identity.IdentityUserRole<string>", b =>
                    {
                        b.Property<string>("UserId");

                        b.Property<string>("RoleId");

                        b.HasKey("UserId", "RoleId");

                        b.HasIndex("RoleId");

                        b.ToTable("AspNetUserRoles");
                    });

                modelBuilder.Entity(
                    "Microsoft.AspNetCore.Identity.IdentityUserToken<string>", b =>
                    {
                        b.Property<string>("UserId");

                        b.Property<string>("LoginProvider")
                            .HasMaxLength(128);

                        b.Property<string>("Name")
                            .HasMaxLength(128);

                        b.Property<string>("Value");

                        b.HasKey("UserId", "LoginProvider", "Name");

                        b.ToTable("AspNetUserTokens");
                    });

                modelBuilder.Entity(
                    "Microsoft.AspNetCore.Identity.IdentityRoleClaim<string>", b => b.HasOne("Microsoft.AspNetCore.Identity.IdentityRole")
                        .WithMany()
                        .HasForeignKey("RoleId")
                        .OnDelete(DeleteBehavior.Cascade));

                modelBuilder.Entity(
                    "Microsoft.AspNetCore.Identity.IdentityUserClaim<string>", b => b.HasOne("Microsoft.AspNetCore.Identity.IdentityUser")
                        .WithMany()
                        .HasForeignKey("UserId")
                        .OnDelete(DeleteBehavior.Cascade));

                modelBuilder.Entity(
                    "Microsoft.AspNetCore.Identity.IdentityUserLogin<string>", b => b.HasOne("Microsoft.AspNetCore.Identity.IdentityUser")
                        .WithMany()
                        .HasForeignKey("UserId")
                        .OnDelete(DeleteBehavior.Cascade));

                modelBuilder.Entity(
                    "Microsoft.AspNetCore.Identity.IdentityUserRole<string>", b =>
                    {
                        b.HasOne("Microsoft.AspNetCore.Identity.IdentityRole")
                            .WithMany()
                            .HasForeignKey("RoleId")
                            .OnDelete(DeleteBehavior.Cascade);

                        b.HasOne("Microsoft.AspNetCore.Identity.IdentityUser")
                            .WithMany()
                            .HasForeignKey("UserId")
                            .OnDelete(DeleteBehavior.Cascade);
                    });

                modelBuilder.Entity(
                    "Microsoft.AspNetCore.Identity.IdentityUserToken<string>", b => b.HasOne("Microsoft.AspNetCore.Identity.IdentityUser")
                        .WithMany()
                        .HasForeignKey("UserId")
                        .OnDelete(DeleteBehavior.Cascade));
#pragma warning restore 612, 618
            }
        }

        public override void Can_diff_against_2_2_ASP_NET_Identity_model()
        {
            using var context = new ApplicationDbContext();
            DiffSnapshot(new AspNetIdentity22ModelSnapshot(), context);
        }

        public class AspNetIdentity22ModelSnapshot : ModelSnapshot
        {
            protected override void BuildModel(ModelBuilder modelBuilder)
            {
#pragma warning disable 612, 618
                modelBuilder
                    .HasAnnotation("ProductVersion", "2.2.0-preview1")
                    .HasAnnotation("Relational:MaxIdentifierLength", 128)
                    .HasAnnotation("SqlServer:ValueGenerationStrategy", SqlServerValueGenerationStrategy.IdentityColumn);

                modelBuilder.Entity(
                    "Microsoft.AspNetCore.Identity.IdentityRole", b =>
                    {
                        b.Property<string>("Id")
                            .ValueGeneratedOnAdd();

                        b.Property<string>("ConcurrencyStamp")
                            .IsConcurrencyToken();

                        b.Property<string>("Name")
                            .HasMaxLength(256);

                        b.Property<string>("NormalizedName")
                            .HasMaxLength(256);

                        b.HasKey("Id");

                        b.HasIndex("NormalizedName")
                            .IsUnique()
                            .HasName("RoleNameIndex")
                            .HasFilter("[NormalizedName] IS NOT NULL");

                        b.ToTable("AspNetRoles");
                    });

                modelBuilder.Entity(
                    "Microsoft.AspNetCore.Identity.IdentityRoleClaim<string>", b =>
                    {
                        b.Property<int>("Id")
                            .ValueGeneratedOnAdd()
                            .HasAnnotation("SqlServer:ValueGenerationStrategy", SqlServerValueGenerationStrategy.IdentityColumn);

                        b.Property<string>("ClaimType");

                        b.Property<string>("ClaimValue");

                        b.Property<string>("RoleId")
                            .IsRequired();

                        b.HasKey("Id");

                        b.HasIndex("RoleId");

                        b.ToTable("AspNetRoleClaims");
                    });

                modelBuilder.Entity(
                    "Microsoft.AspNetCore.Identity.IdentityUser", b =>
                    {
                        b.Property<string>("Id")
                            .ValueGeneratedOnAdd();

                        b.Property<int>("AccessFailedCount");

                        b.Property<string>("ConcurrencyStamp")
                            .IsConcurrencyToken();

                        b.Property<string>("Email")
                            .HasMaxLength(256);

                        b.Property<bool>("EmailConfirmed");

                        b.Property<bool>("LockoutEnabled");

                        b.Property<DateTimeOffset?>("LockoutEnd");

                        b.Property<string>("NormalizedEmail")
                            .HasMaxLength(256);

                        b.Property<string>("NormalizedUserName")
                            .HasMaxLength(256);

                        b.Property<string>("PasswordHash");

                        b.Property<string>("PhoneNumber");

                        b.Property<bool>("PhoneNumberConfirmed");

                        b.Property<string>("SecurityStamp");

                        b.Property<bool>("TwoFactorEnabled");

                        b.Property<string>("UserName")
                            .HasMaxLength(256);

                        b.HasKey("Id");

                        b.HasIndex("NormalizedEmail")
                            .HasName("EmailIndex");

                        b.HasIndex("NormalizedUserName")
                            .IsUnique()
                            .HasName("UserNameIndex")
                            .HasFilter("[NormalizedUserName] IS NOT NULL");

                        b.ToTable("AspNetUsers");
                    });

                modelBuilder.Entity(
                    "Microsoft.AspNetCore.Identity.IdentityUserClaim<string>", b =>
                    {
                        b.Property<int>("Id")
                            .ValueGeneratedOnAdd()
                            .HasAnnotation("SqlServer:ValueGenerationStrategy", SqlServerValueGenerationStrategy.IdentityColumn);

                        b.Property<string>("ClaimType");

                        b.Property<string>("ClaimValue");

                        b.Property<string>("UserId")
                            .IsRequired();

                        b.HasKey("Id");

                        b.HasIndex("UserId");

                        b.ToTable("AspNetUserClaims");
                    });

                modelBuilder.Entity(
                    "Microsoft.AspNetCore.Identity.IdentityUserLogin<string>", b =>
                    {
                        b.Property<string>("LoginProvider")
                            .HasMaxLength(128);

                        b.Property<string>("ProviderKey")
                            .HasMaxLength(128);

                        b.Property<string>("ProviderDisplayName");

                        b.Property<string>("UserId")
                            .IsRequired();

                        b.HasKey("LoginProvider", "ProviderKey");

                        b.HasIndex("UserId");

                        b.ToTable("AspNetUserLogins");
                    });

                modelBuilder.Entity(
                    "Microsoft.AspNetCore.Identity.IdentityUserRole<string>", b =>
                    {
                        b.Property<string>("UserId");

                        b.Property<string>("RoleId");

                        b.HasKey("UserId", "RoleId");

                        b.HasIndex("RoleId");

                        b.ToTable("AspNetUserRoles");
                    });

                modelBuilder.Entity(
                    "Microsoft.AspNetCore.Identity.IdentityUserToken<string>", b =>
                    {
                        b.Property<string>("UserId");

                        b.Property<string>("LoginProvider")
                            .HasMaxLength(128);

                        b.Property<string>("Name")
                            .HasMaxLength(128);

                        b.Property<string>("Value");

                        b.HasKey("UserId", "LoginProvider", "Name");

                        b.ToTable("AspNetUserTokens");
                    });

                modelBuilder.Entity(
                    "Microsoft.AspNetCore.Identity.IdentityRoleClaim<string>", b => b.HasOne("Microsoft.AspNetCore.Identity.IdentityRole")
                        .WithMany()
                        .HasForeignKey("RoleId")
                        .OnDelete(DeleteBehavior.Cascade));

                modelBuilder.Entity(
                    "Microsoft.AspNetCore.Identity.IdentityUserClaim<string>", b => b.HasOne("Microsoft.AspNetCore.Identity.IdentityUser")
                        .WithMany()
                        .HasForeignKey("UserId")
                        .OnDelete(DeleteBehavior.Cascade));

                modelBuilder.Entity(
                    "Microsoft.AspNetCore.Identity.IdentityUserLogin<string>", b => b.HasOne("Microsoft.AspNetCore.Identity.IdentityUser")
                        .WithMany()
                        .HasForeignKey("UserId")
                        .OnDelete(DeleteBehavior.Cascade));

                modelBuilder.Entity(
                    "Microsoft.AspNetCore.Identity.IdentityUserRole<string>", b =>
                    {
                        b.HasOne("Microsoft.AspNetCore.Identity.IdentityRole")
                            .WithMany()
                            .HasForeignKey("RoleId")
                            .OnDelete(DeleteBehavior.Cascade);

                        b.HasOne("Microsoft.AspNetCore.Identity.IdentityUser")
                            .WithMany()
                            .HasForeignKey("UserId")
                            .OnDelete(DeleteBehavior.Cascade);
                    });

                modelBuilder.Entity(
                    "Microsoft.AspNetCore.Identity.IdentityUserToken<string>", b => b.HasOne("Microsoft.AspNetCore.Identity.IdentityUser")
                        .WithMany()
                        .HasForeignKey("UserId")
                        .OnDelete(DeleteBehavior.Cascade));
#pragma warning restore 612, 618
            }
        }

        public override void Can_diff_against_3_0_ASP_NET_Identity_model()
        {
            using var context = new ApplicationDbContext();
            DiffSnapshot(new AspNetIdentity30ModelSnapshot(), context);
        }

        protected override Task ExecuteSqlAsync(string value)
        {
            ((SqlServerTestStore)Fixture.TestStore).ExecuteScript(value);
            return Task.CompletedTask;
        }

        public class AspNetIdentity30ModelSnapshot : ModelSnapshot
        {
            protected override void BuildModel(ModelBuilder modelBuilder)
            {
#pragma warning disable 612, 618
                modelBuilder
                    .HasAnnotation("ProductVersion", "3.0.0")
                    .HasAnnotation("Relational:MaxIdentifierLength", 128)
                    .HasAnnotation("SqlServer:ValueGenerationStrategy", SqlServerValueGenerationStrategy.IdentityColumn);

                modelBuilder.Entity(
                    "Microsoft.AspNetCore.Identity.IdentityRole", b =>
                    {
                        b.Property<string>("Id")
                            .HasColumnType("nvarchar(450)");

                        b.Property<string>("ConcurrencyStamp")
                            .IsConcurrencyToken()
                            .HasColumnType("nvarchar(max)");

                        b.Property<string>("Name")
                            .HasColumnType("nvarchar(256)")
                            .HasMaxLength(256);

                        b.Property<string>("NormalizedName")
                            .HasColumnType("nvarchar(256)")
                            .HasMaxLength(256);

                        b.HasKey("Id");

                        b.HasIndex("NormalizedName")
                            .IsUnique()
                            .HasName("RoleNameIndex")
                            .HasFilter("[NormalizedName] IS NOT NULL");

                        b.ToTable("AspNetRoles");
                    });

                modelBuilder.Entity(
                    "Microsoft.AspNetCore.Identity.IdentityRoleClaim<string>", b =>
                    {
                        b.Property<int>("Id")
                            .ValueGeneratedOnAdd()
                            .HasColumnType("int")
                            .HasAnnotation("SqlServer:ValueGenerationStrategy", SqlServerValueGenerationStrategy.IdentityColumn);

                        b.Property<string>("ClaimType")
                            .HasColumnType("nvarchar(max)");

                        b.Property<string>("ClaimValue")
                            .HasColumnType("nvarchar(max)");

                        b.Property<string>("RoleId")
                            .IsRequired()
                            .HasColumnType("nvarchar(450)");

                        b.HasKey("Id");

                        b.HasIndex("RoleId");

                        b.ToTable("AspNetRoleClaims");
                    });

                modelBuilder.Entity(
                    "Microsoft.AspNetCore.Identity.IdentityUser", b =>
                    {
                        b.Property<string>("Id")
                            .HasColumnType("nvarchar(450)");

                        b.Property<int>("AccessFailedCount")
                            .HasColumnType("int");

                        b.Property<string>("ConcurrencyStamp")
                            .IsConcurrencyToken()
                            .HasColumnType("nvarchar(max)");

                        b.Property<string>("Email")
                            .HasColumnType("nvarchar(256)")
                            .HasMaxLength(256);

                        b.Property<bool>("EmailConfirmed")
                            .HasColumnType("bit");

                        b.Property<bool>("LockoutEnabled")
                            .HasColumnType("bit");

                        b.Property<DateTimeOffset?>("LockoutEnd")
                            .HasColumnType("datetimeoffset");

                        b.Property<string>("NormalizedEmail")
                            .HasColumnType("nvarchar(256)")
                            .HasMaxLength(256);

                        b.Property<string>("NormalizedUserName")
                            .HasColumnType("nvarchar(256)")
                            .HasMaxLength(256);

                        b.Property<string>("PasswordHash")
                            .HasColumnType("nvarchar(max)");

                        b.Property<string>("PhoneNumber")
                            .HasColumnType("nvarchar(max)");

                        b.Property<bool>("PhoneNumberConfirmed")
                            .HasColumnType("bit");

                        b.Property<string>("SecurityStamp")
                            .HasColumnType("nvarchar(max)");

                        b.Property<bool>("TwoFactorEnabled")
                            .HasColumnType("bit");

                        b.Property<string>("UserName")
                            .HasColumnType("nvarchar(256)")
                            .HasMaxLength(256);

                        b.HasKey("Id");

                        b.HasIndex("NormalizedEmail")
                            .HasName("EmailIndex");

                        b.HasIndex("NormalizedUserName")
                            .IsUnique()
                            .HasName("UserNameIndex")
                            .HasFilter("[NormalizedUserName] IS NOT NULL");

                        b.ToTable("AspNetUsers");
                    });

                modelBuilder.Entity(
                    "Microsoft.AspNetCore.Identity.IdentityUserClaim<string>", b =>
                    {
                        b.Property<int>("Id")
                            .ValueGeneratedOnAdd()
                            .HasColumnType("int")
                            .HasAnnotation("SqlServer:ValueGenerationStrategy", SqlServerValueGenerationStrategy.IdentityColumn);

                        b.Property<string>("ClaimType")
                            .HasColumnType("nvarchar(max)");

                        b.Property<string>("ClaimValue")
                            .HasColumnType("nvarchar(max)");

                        b.Property<string>("UserId")
                            .IsRequired()
                            .HasColumnType("nvarchar(450)");

                        b.HasKey("Id");

                        b.HasIndex("UserId");

                        b.ToTable("AspNetUserClaims");
                    });

                modelBuilder.Entity(
                    "Microsoft.AspNetCore.Identity.IdentityUserLogin<string>", b =>
                    {
                        b.Property<string>("LoginProvider")
                            .HasColumnType("nvarchar(128)")
                            .HasMaxLength(128);

                        b.Property<string>("ProviderKey")
                            .HasColumnType("nvarchar(128)")
                            .HasMaxLength(128);

                        b.Property<string>("ProviderDisplayName")
                            .HasColumnType("nvarchar(max)");

                        b.Property<string>("UserId")
                            .IsRequired()
                            .HasColumnType("nvarchar(450)");

                        b.HasKey("LoginProvider", "ProviderKey");

                        b.HasIndex("UserId");

                        b.ToTable("AspNetUserLogins");
                    });

                modelBuilder.Entity(
                    "Microsoft.AspNetCore.Identity.IdentityUserRole<string>", b =>
                    {
                        b.Property<string>("UserId")
                            .HasColumnType("nvarchar(450)");

                        b.Property<string>("RoleId")
                            .HasColumnType("nvarchar(450)");

                        b.HasKey("UserId", "RoleId");

                        b.HasIndex("RoleId");

                        b.ToTable("AspNetUserRoles");
                    });

                modelBuilder.Entity(
                    "Microsoft.AspNetCore.Identity.IdentityUserToken<string>", b =>
                    {
                        b.Property<string>("UserId")
                            .HasColumnType("nvarchar(450)");

                        b.Property<string>("LoginProvider")
                            .HasColumnType("nvarchar(128)")
                            .HasMaxLength(128);

                        b.Property<string>("Name")
                            .HasColumnType("nvarchar(128)")
                            .HasMaxLength(128);

                        b.Property<string>("Value")
                            .HasColumnType("nvarchar(max)");

                        b.HasKey("UserId", "LoginProvider", "Name");

                        b.ToTable("AspNetUserTokens");
                    });

                modelBuilder.Entity(
                    "Microsoft.AspNetCore.Identity.IdentityRoleClaim<string>", b => b
                        .HasOne("Microsoft.AspNetCore.Identity.IdentityRole", null)
                        .WithMany()
                        .HasForeignKey("RoleId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired());

                modelBuilder.Entity(
                    "Microsoft.AspNetCore.Identity.IdentityUserClaim<string>", b => b
                        .HasOne("Microsoft.AspNetCore.Identity.IdentityUser", null)
                        .WithMany()
                        .HasForeignKey("UserId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired());

                modelBuilder.Entity(
                    "Microsoft.AspNetCore.Identity.IdentityUserLogin<string>", b => b
                        .HasOne("Microsoft.AspNetCore.Identity.IdentityUser", null)
                        .WithMany()
                        .HasForeignKey("UserId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired());

                modelBuilder.Entity(
                    "Microsoft.AspNetCore.Identity.IdentityUserRole<string>", b =>
                    {
                        b.HasOne("Microsoft.AspNetCore.Identity.IdentityRole", null)
                            .WithMany()
                            .HasForeignKey("RoleId")
                            .OnDelete(DeleteBehavior.Cascade)
                            .IsRequired();

                        b.HasOne("Microsoft.AspNetCore.Identity.IdentityUser", null)
                            .WithMany()
                            .HasForeignKey("UserId")
                            .OnDelete(DeleteBehavior.Cascade)
                            .IsRequired();
                    });

                modelBuilder.Entity(
                    "Microsoft.AspNetCore.Identity.IdentityUserToken<string>", b => b
                        .HasOne("Microsoft.AspNetCore.Identity.IdentityUser", null)
                        .WithMany()
                        .HasForeignKey("UserId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired());
#pragma warning restore 612, 618
            }
        }

        public class MigrationsInfrastructureSqlServerFixture : MigrationsInfrastructureFixtureBase
        {
            protected override ITestStoreFactory TestStoreFactory
                => SqlServerTestStoreFactory.Instance;

            public override async ValueTask InitializeAsync()
            {
                await base.InitializeAsync();
                await ((SqlServerTestStore)TestStore).ExecuteNonQueryAsync(
                    @"USE master
IF EXISTS(select * from sys.databases where name='TransactionSuppressed')
DROP DATABASE TransactionSuppressed");
            }

            public override MigrationsContext CreateContext()
            {
                var options = AddOptions(TestStore.AddProviderOptions(new DbContextOptionsBuilder()))
                    .UseSqlServer(
                        TestStore.ConnectionString, b => b
                            .ApplyConfiguration())
                    .UseInternalServiceProvider(ServiceProvider)
                    .Options;
                return new MigrationsContext(options);
            }

            protected override bool ShouldLogCategory(string logCategory)
                => base.ShouldLogCategory(logCategory);
        }

        [Theory, InlineData(false), InlineData(true)]
        public async Task Replans_after_another_migrator_acquires_the_transaction_lock(bool async)
        {
            await using var store = SqlServerTestStore.Create(nameof(MigrationsInfrastructureSqlServerTest) + Guid.NewGuid().ToString("N"));
            var coordinator = new LockCoordinator();
            var seedTransactions = new ConcurrentQueue<bool>();
            var options = CreateOptions(store.ConnectionString, seedTransactions: seedTransactions);
            await using var setup = new ConcurrentContext(options, null, false);
            await setup.GetService<IRelationalDatabaseCreator>().CreateAsync();

            try
            {
                await setup.GetService<IHistoryRepository>().CreateIfNotExistsAsync();

                var first = Task.Run(async () =>
                {
                    await using var context = new ConcurrentContext(options, coordinator, true);
                    if (async)
                    {
                        await context.Database.MigrateAsync();
                    }
                    else
                    {
                        context.Database.Migrate();
                    }
                });

                await coordinator.FirstAcquired.Task.WaitAsync(TimeSpan.FromSeconds(30));
                var second = Task.Run(async () =>
                {
                    await using var context = new ConcurrentContext(options, coordinator, false);
                    if (async)
                    {
                        await context.Database.MigrateAsync();
                    }
                    else
                    {
                        context.Database.Migrate();
                    }
                });

                await Task.WhenAll(first, second).WaitAsync(TimeSpan.FromSeconds(60));

                Assert.Equal(
                    ["20260101000001_First", "20260101000002_Second", "20260101000003_Third"],
                    (await setup.GetService<IHistoryRepository>().GetAppliedMigrationsAsync()).Select(m => m.MigrationId));
                Assert.Equal([true, true], seedTransactions);

                await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => Task.Run(async () =>
                {
                    await using var context = new ConcurrentContext(options, null, false);
                    if (async)
                    {
                        await context.GetService<IMigrator>().MigrateAsync(Migration.InitialDatabase);
                    }
                    else
                    {
                        context.GetService<IMigrator>().Migrate(Migration.InitialDatabase);
                    }
                }))).WaitAsync(TimeSpan.FromSeconds(60));

                Assert.Empty(await setup.GetService<IHistoryRepository>().GetAppliedMigrationsAsync());
            }
            finally
            {
                await setup.Database.EnsureDeletedAsync();
            }
        }

        [Theory]
        [InlineData(false, 0), InlineData(false, 1), InlineData(false, 3)]
        [InlineData(true, 0), InlineData(true, 1), InlineData(true, 3)]
        public async Task Suppressed_operations_hold_history_lock_and_wrap_partial_failures(bool async, int failOnId)
        {
            await using var store = SqlServerTestStore.Create(nameof(MigrationsInfrastructureSqlServerTest) + Guid.NewGuid().ToString("N"));
            var options = CreateOptions(store.ConnectionString);
            await using var context = new SuppressedContext(options);
            await context.GetService<IRelationalDatabaseCreator>().CreateAsync();

            try
            {
                if (async)
                {
                    await context.GetService<IMigrator>().MigrateAsync("20260201000001_Create");
                }
                else
                {
                    context.GetService<IMigrator>().Migrate("20260201000001_Create");
                }

                if (failOnId != 0)
                {
                    await context.Database.ExecuteSqlRawAsync(
                        $"""
    CREATE TRIGGER [FailThirdInsert] ON [Entries] AFTER INSERT AS
    IF EXISTS (SELECT 1 FROM inserted WHERE [Id] = {failOnId})
        THROW 50000, 'Third insert failed', 1;
    """);
                }

                if (failOnId != 0)
                {
                    if (failOnId == 3)
                    {
                        var exception = async
                            ? await Assert.ThrowsAsync<InvalidOperationException>(() => context.Database.MigrateAsync())
                            : Assert.Throws<InvalidOperationException>(() => context.Database.Migrate());
                        Assert.IsType<SqlException>(exception.InnerException);
                    }
                    else
                    {
                        if (async)
                        {
                            var exception = await Assert.ThrowsAnyAsync<Exception>(() => context.Database.MigrateAsync());
                            Assert.IsNotType<InvalidOperationException>(exception);
                        }
                        else
                        {
                            var exception = Assert.ThrowsAny<Exception>(() => context.Database.Migrate());
                            Assert.IsNotType<InvalidOperationException>(exception);
                        }
                    }
                }
                else if (async)
                {
                    await context.Database.MigrateAsync();
                }
                else
                {
                    context.Database.Migrate();
                }

                Assert.Equal(
                    failOnId != 0 ? ["20260201000001_Create"] : ["20260201000001_Create", "20260201000002_Insert"],
                    (await context.GetService<IHistoryRepository>().GetAppliedMigrationsAsync()).Select(m => m.MigrationId));
                Assert.Equal(
                    failOnId == 1 ? [] : failOnId == 3 ? [1, 2] : [1, 2, 3],
                    await context.Database.SqlQueryRaw<int>("SELECT [Id] AS [Value] FROM [Entries] ORDER BY [Id]").ToListAsync());
            }
            finally
            {
                await context.Database.EnsureDeletedAsync();
            }
        }

        [Theory, InlineData(false), InlineData(true)]
        public async Task Suppressed_migration_requires_an_independent_provider_connection(bool async)
        {
            await using var store = SqlServerTestStore.Create(nameof(MigrationsInfrastructureSqlServerTest) + Guid.NewGuid().ToString("N"));
            await using var connection = new SqlConnection(store.ConnectionString);
            var options = new DbContextOptionsBuilder()
                .UseSqlServer(connection, b => b.CommandTimeout(20))
                .ReplaceService<IHistoryRepository, TransactionLockHistoryRepository>()
                .ConfigureWarnings(w => w.Log(RelationalEventId.NonTransactionalMigrationOperationWarning))
                .Options;
            await using var context = new SuppressedContext(options);
            context.Database.SetConnectionString(connection.ConnectionString);
            await context.GetService<IRelationalDatabaseCreator>().CreateAsync();
            try
            {
                var exception = async
                    ? await Assert.ThrowsAsync<InvalidOperationException>(() => context.Database.MigrateAsync())
                    : Assert.Throws<InvalidOperationException>(() => context.Database.Migrate());

                Assert.Equal(RelationalStrings.TransactionSuppressedMigrationLockConnectionUnavailable, exception.Message);
                Assert.Equal(
                    ["20260201000001_Create"],
                    (await context.GetService<IHistoryRepository>().GetAppliedMigrationsAsync()).Select(m => m.MigrationId));
                Assert.Empty(await context.Database.SqlQueryRaw<int>("SELECT [Id] AS [Value] FROM [Entries]").ToListAsync());
            }
            finally
            {
                await context.Database.EnsureDeletedAsync();
            }
        }

        [Theory, InlineData(false), InlineData(true)]
        public async Task Suppressed_migration_rejects_a_changed_database(bool async)
        {
            await using var configuredStore =
                SqlServerTestStore.Create(nameof(MigrationsInfrastructureSqlServerTest) + Guid.NewGuid().ToString("N"));
            await using var activeStore =
                SqlServerTestStore.Create(nameof(MigrationsInfrastructureSqlServerTest) + Guid.NewGuid().ToString("N"));
            await using var configuredContext = new SuppressedContext(CreateOptions(configuredStore.ConnectionString));
            await using var activeContext = new SuppressedContext(CreateOptions(activeStore.ConnectionString));
            await configuredContext.GetService<IRelationalDatabaseCreator>().CreateAsync();
            await activeContext.GetService<IRelationalDatabaseCreator>().CreateAsync();
            try
            {
                await activeContext.GetService<IMigrator>().MigrateAsync("20260201000001_Create");

                await using (var context = new SuppressedContext(CreateOptions(configuredStore.ConnectionString)))
                {
                    await context.Database.OpenConnectionAsync();
                    await context.Database.GetDbConnection().ChangeDatabaseAsync(activeStore.Name);

                    var exception = async
                        ? await Assert.ThrowsAsync<InvalidOperationException>(() => context.Database.MigrateAsync())
                        : Assert.Throws<InvalidOperationException>(() => context.Database.Migrate());

                    Assert.Equal(RelationalStrings.TransactionSuppressedMigrationLockConnectionUnavailable, exception.Message);
                }

                Assert.False(await configuredContext.GetService<IHistoryRepository>().ExistsAsync());
                Assert.Equal(
                    ["20260201000001_Create"],
                    (await activeContext.GetService<IHistoryRepository>().GetAppliedMigrationsAsync()).Select(m => m.MigrationId));
                Assert.Empty(await activeContext.Database.SqlQueryRaw<int>("SELECT [Id] AS [Value] FROM [Entries]").ToListAsync());
            }
            finally
            {
                await activeContext.Database.EnsureDeletedAsync();
                await configuredContext.Database.EnsureDeletedAsync();
            }
        }

        [Theory, InlineData(false), InlineData(true)]
        public async Task Suppressed_migration_uses_custom_command_executor(bool async)
        {
            await using var store = SqlServerTestStore.Create(nameof(MigrationsInfrastructureSqlServerTest) + Guid.NewGuid().ToString("N"));
            var options = new DbContextOptionsBuilder()
                .UseSqlServer(store.ConnectionString, b => b.CommandTimeout(20))
                .ReplaceService<IHistoryRepository, TransactionLockHistoryRepository>()
                .ReplaceService<IMigrationCommandExecutor, CustomMigrationCommandExecutor>()
                .ConfigureWarnings(w => w.Log(RelationalEventId.NonTransactionalMigrationOperationWarning))
                .Options;
            await using var context = new SuppressedContext(options);
            await context.GetService<IRelationalDatabaseCreator>().CreateAsync();
            try
            {
                if (async)
                {
                    await context.Database.MigrateAsync();
                }
                else
                {
                    context.Database.Migrate();
                }

                Assert.Equal(
                    ["20260201000001_Create", "20260201000002_Insert"],
                    (await context.GetService<IHistoryRepository>().GetAppliedMigrationsAsync()).Select(m => m.MigrationId));
                Assert.Equal(
                    [1, 2, 3],
                    await context.Database.SqlQueryRaw<int>("SELECT [Id] AS [Value] FROM [Entries] ORDER BY [Id]").ToListAsync());
            }
            finally
            {
                await context.Database.EnsureDeletedAsync();
            }
        }

        [Theory, InlineData(false), InlineData(true)]
        public async Task Custom_command_executor_rolls_back_history_when_execution_fails_after_it(bool async)
        {
            await using var store = SqlServerTestStore.Create(nameof(MigrationsInfrastructureSqlServerTest) + Guid.NewGuid().ToString("N"));
            var options = new DbContextOptionsBuilder()
                .UseSqlServer(store.ConnectionString, b => b.CommandTimeout(20))
                .ReplaceService<IHistoryRepository, TransactionLockHistoryRepository>()
                .ReplaceService<IMigrationCommandExecutor, CustomMigrationCommandExecutor>()
                .AddInterceptors(new FailAfterHistoryInterceptor())
                .ConfigureWarnings(w => w.Log(RelationalEventId.NonTransactionalMigrationOperationWarning))
                .Options;
            await using var context = new SuppressedContext(options);
            await context.GetService<IRelationalDatabaseCreator>().CreateAsync();
            try
            {
                var exception = async
                    ? await Assert.ThrowsAsync<InvalidOperationException>(() => context.Database.MigrateAsync())
                    : Assert.Throws<InvalidOperationException>(() => context.Database.Migrate());
                Assert.IsType<SimulatedTransientException>(exception.InnerException);

                Assert.Equal(
                    ["20260201000001_Create"],
                    (await context.GetService<IHistoryRepository>().GetAppliedMigrationsAsync()).Select(m => m.MigrationId));
                Assert.Equal(
                    [1, 2, 3],
                    await context.Database.SqlQueryRaw<int>("SELECT [Id] AS [Value] FROM [Entries] ORDER BY [Id]").ToListAsync());
            }
            finally
            {
                await context.Database.EnsureDeletedAsync();
            }
        }

        [Theory, InlineData(false), InlineData(true)]
        public async Task Suppressed_down_migration_updates_history_under_the_lock(bool async)
        {
            await using var store = SqlServerTestStore.Create(nameof(MigrationsInfrastructureSqlServerTest) + Guid.NewGuid().ToString("N"));
            var options = CreateOptions(store.ConnectionString);
            await using var context = new SuppressedContext(options);
            await context.GetService<IRelationalDatabaseCreator>().CreateAsync();
            try
            {
                await context.Database.MigrateAsync();
                if (async)
                {
                    await context.GetService<IMigrator>().MigrateAsync("20260201000001_Create");
                }
                else
                {
                    context.GetService<IMigrator>().Migrate("20260201000001_Create");
                }

                Assert.Equal(
                    ["20260201000001_Create"],
                    (await context.GetService<IHistoryRepository>().GetAppliedMigrationsAsync()).Select(m => m.MigrationId));
                Assert.Empty(await context.Database.SqlQueryRaw<int>("SELECT [Id] AS [Value] FROM [Entries]").ToListAsync());
            }
            finally
            {
                await context.Database.EnsureDeletedAsync();
            }
        }

        [Theory, InlineData(false), InlineData(true)]
        public async Task Concurrent_migrators_do_not_repeat_suppressed_operations(bool async)
        {
            await using var store = SqlServerTestStore.Create(nameof(MigrationsInfrastructureSqlServerTest) + Guid.NewGuid().ToString("N"));
            var interceptor = new BlockSuppressedCommandInterceptor();
            var options = new DbContextOptionsBuilder()
                .UseSqlServer(store.ConnectionString, b => b.CommandTimeout(20))
                .ReplaceService<IHistoryRepository, TransactionLockHistoryRepository>()
                .AddInterceptors(interceptor)
                .ConfigureWarnings(w => w.Log(RelationalEventId.NonTransactionalMigrationOperationWarning))
                .Options;
            await using var setup = new SuppressedContext(options);
            await setup.GetService<IRelationalDatabaseCreator>().CreateAsync();
            try
            {
                await setup.GetService<IMigrator>().MigrateAsync("20260201000001_Create");

                var first = Task.Run(async () =>
                {
                    await using var context = new SuppressedContext(options);
                    if (async)
                    {
                        await context.Database.MigrateAsync();
                    }
                    else
                    {
                        context.Database.Migrate();
                    }
                });

                await interceptor.Started.Task.WaitAsync(TimeSpan.FromSeconds(30));
                var secondAttempted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                var second = Task.Run(async () =>
                {
                    await using var context = new SuppressedContext(options, () => secondAttempted.TrySetResult());
                    if (async)
                    {
                        await context.Database.MigrateAsync();
                    }
                    else
                    {
                        context.Database.Migrate();
                    }
                });

                try
                {
                    await secondAttempted.Task.WaitAsync(TimeSpan.FromSeconds(30));
                    Assert.False(second.IsCompleted);
                }
                finally
                {
                    interceptor.Release.TrySetResult();
                }

                await Task.WhenAll(first, second).WaitAsync(TimeSpan.FromSeconds(60));
                Assert.Equal(
                    ["20260201000001_Create", "20260201000002_Insert"],
                    (await setup.GetService<IHistoryRepository>().GetAppliedMigrationsAsync()).Select(m => m.MigrationId));
                Assert.Equal(
                    [1, 2, 3],
                    await setup.Database.SqlQueryRaw<int>("SELECT [Id] AS [Value] FROM [Entries] ORDER BY [Id]").ToListAsync());
            }
            finally
            {
                interceptor.Release.TrySetResult();
                await setup.Database.EnsureDeletedAsync();
            }
        }

        [Theory, InlineData(false), InlineData(true)]
        public async Task Partial_failure_is_wrapped_before_execution_strategy_can_retry(bool async)
        {
            await using var store = SqlServerTestStore.Create(nameof(MigrationsInfrastructureSqlServerTest) + Guid.NewGuid().ToString("N"));
            var interceptor = new FailOnceInterceptor();
            var options = new DbContextOptionsBuilder()
                .UseSqlServer(store.ConnectionString, b => b.CommandTimeout(20).ExecutionStrategy(d => new RetryOnceStrategy(d)))
                .ReplaceService<IHistoryRepository, TransactionLockHistoryRepository>()
                .AddInterceptors(interceptor)
                .ConfigureWarnings(w => w.Log(RelationalEventId.NonTransactionalMigrationOperationWarning))
                .Options;
            await using var context = new SuppressedContext(options);
            await context.GetService<IRelationalDatabaseCreator>().CreateAsync();
            try
            {
                if (async)
                {
                    var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => context.Database.MigrateAsync());
                    Assert.IsType<SimulatedTransientException>(exception.InnerException);
                }
                else
                {
                    var exception = Assert.Throws<InvalidOperationException>(() => context.Database.Migrate());
                    Assert.IsType<SimulatedTransientException>(exception.InnerException);
                }

                Assert.Equal(1, interceptor.Failures);
                Assert.Equal(
                    ["20260201000001_Create"],
                    (await context.GetService<IHistoryRepository>().GetAppliedMigrationsAsync()).Select(m => m.MigrationId));
                Assert.Equal(
                    [1, 2],
                    await context.Database.SqlQueryRaw<int>("SELECT [Id] AS [Value] FROM [Entries] ORDER BY [Id]").ToListAsync());
            }
            finally
            {
                await context.Database.EnsureDeletedAsync();
            }
        }

        [Fact]
        public async Task Cancellation_rolls_back_history_and_wraps_committed_operations()
        {
            await using var store = SqlServerTestStore.Create(nameof(MigrationsInfrastructureSqlServerTest) + Guid.NewGuid().ToString("N"));
            using var cancellation = new CancellationTokenSource();
            var interceptor = new FailOnceInterceptor(cancellation);
            var options = new DbContextOptionsBuilder()
                .UseSqlServer(store.ConnectionString, b => b.CommandTimeout(20))
                .ReplaceService<IHistoryRepository, TransactionLockHistoryRepository>()
                .AddInterceptors(interceptor)
                .ConfigureWarnings(w => w.Log(RelationalEventId.NonTransactionalMigrationOperationWarning))
                .Options;
            await using var context = new SuppressedContext(options);
            await context.GetService<IRelationalDatabaseCreator>().CreateAsync();
            try
            {
                var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                    () => context.Database.MigrateAsync(cancellation.Token));
                Assert.IsType<OperationCanceledException>(exception.InnerException);

                Assert.Equal(
                    ["20260201000001_Create"],
                    (await context.GetService<IHistoryRepository>().GetAppliedMigrationsAsync()).Select(m => m.MigrationId));
                Assert.Equal(
                    [1, 2],
                    await context.Database.SqlQueryRaw<int>("SELECT [Id] AS [Value] FROM [Entries] ORDER BY [Id]").ToListAsync());
            }
            finally
            {
                await context.Database.EnsureDeletedAsync();
            }
        }

        [Theory, InlineData(false), InlineData(true)]
        public async Task History_update_is_rolled_back_when_execution_fails_after_it(bool async)
        {
            await using var store = SqlServerTestStore.Create(nameof(MigrationsInfrastructureSqlServerTest) + Guid.NewGuid().ToString("N"));
            var options = new DbContextOptionsBuilder()
                .UseSqlServer(store.ConnectionString, b => b.CommandTimeout(20))
                .ReplaceService<IHistoryRepository, TransactionLockHistoryRepository>()
                .AddInterceptors(new FailAfterHistoryInterceptor())
                .ConfigureWarnings(w => w.Log(RelationalEventId.NonTransactionalMigrationOperationWarning))
                .Options;
            await using var context = new SuppressedContext(options);
            await context.GetService<IRelationalDatabaseCreator>().CreateAsync();
            try
            {
                if (async)
                {
                    var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => context.Database.MigrateAsync());
                    Assert.IsType<SimulatedTransientException>(exception.InnerException);
                }
                else
                {
                    var exception = Assert.Throws<InvalidOperationException>(() => context.Database.Migrate());
                    Assert.IsType<SimulatedTransientException>(exception.InnerException);
                }

                Assert.Equal(
                    ["20260201000001_Create"],
                    (await context.GetService<IHistoryRepository>().GetAppliedMigrationsAsync()).Select(m => m.MigrationId));
                Assert.Equal(
                    [1, 2, 3],
                    await context.Database.SqlQueryRaw<int>("SELECT [Id] AS [Value] FROM [Entries] ORDER BY [Id]").ToListAsync());
            }
            finally
            {
                await context.Database.EnsureDeletedAsync();
            }
        }

        [Theory, InlineData(false), InlineData(true)]
        public async Task Failure_within_first_suppressed_command_reports_possible_partial_changes(bool async)
        {
            await using var store = SqlServerTestStore.Create(nameof(MigrationsInfrastructureSqlServerTest) + Guid.NewGuid().ToString("N"));
            var options = CreateOptions(store.ConnectionString);
            await using var context = new FailingSuppressedContext(options);
            await context.GetService<IRelationalDatabaseCreator>().CreateAsync();
            try
            {
                await context.Database.ExecuteSqlRawAsync("CREATE TABLE [Entries] ([Id] int NOT NULL);");
                if (async)
                {
                    var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => context.Database.MigrateAsync());
                    Assert.IsType<SqlException>(exception.InnerException);
                }
                else
                {
                    var exception = Assert.Throws<InvalidOperationException>(() => context.Database.Migrate());
                    Assert.IsType<SqlException>(exception.InnerException);
                }

                Assert.Empty(await context.GetService<IHistoryRepository>().GetAppliedMigrationsAsync());
                Assert.Equal([1], await context.Database.SqlQueryRaw<int>("SELECT [Id] AS [Value] FROM [Entries]").ToListAsync());
            }
            finally
            {
                await context.Database.EnsureDeletedAsync();
            }
        }

        [Theory, InlineData(false), InlineData(true)]
        public async Task Failure_in_user_transaction_does_not_wrap_the_original_exception(bool async)
        {
            await using var store = SqlServerTestStore.Create(nameof(MigrationsInfrastructureSqlServerTest) + Guid.NewGuid().ToString("N"));
            var options = new DbContextOptionsBuilder()
                .UseSqlServer(store.ConnectionString, b => b.CommandTimeout(20))
                .ReplaceService<IHistoryRepository, TransactionLockHistoryRepository>()
                .ConfigureWarnings(w => w.Log(RelationalEventId.MigrationsUserTransactionWarning))
                .Options;
            await using var context = new FailingTransactionalContext(options);
            await context.GetService<IRelationalDatabaseCreator>().CreateAsync();
            try
            {
                await context.Database.ExecuteSqlRawAsync("CREATE TABLE [Entries] ([Id] int NOT NULL);");
                await context.GetService<IHistoryRepository>().CreateIfNotExistsAsync();
                await using var transaction = await context.Database.BeginTransactionAsync();
                if (async)
                {
                    var exception = await Assert.ThrowsAnyAsync<Exception>(() => context.Database.MigrateAsync());
                    Assert.IsNotType<InvalidOperationException>(exception);
                }
                else
                {
                    var exception = Assert.ThrowsAny<Exception>(() => context.Database.Migrate());
                    Assert.IsNotType<InvalidOperationException>(exception);
                }

                await transaction.RollbackAsync();
                Assert.Empty(await context.Database.SqlQueryRaw<int>("SELECT [Id] AS [Value] FROM [Entries]").ToListAsync());
            }
            finally
            {
                await context.Database.EnsureDeletedAsync();
            }
        }

        private static DbContextOptions CreateOptions(
            string connectionString,
            ConcurrentQueue<bool>? seedTransactions = null)
        {
            var builder = new DbContextOptionsBuilder()
                .UseSqlServer(connectionString, b => b.CommandTimeout(20))
                .ReplaceService<IHistoryRepository, TransactionLockHistoryRepository>()
                .ConfigureWarnings(w => w.Log(RelationalEventId.NonTransactionalMigrationOperationWarning));

            if (seedTransactions != null)
            {
                builder.UseSeeding((context, _) => seedTransactions.Enqueue(context.Database.CurrentTransaction != null))
                    .UseAsyncSeeding((context, _, _) =>
                    {
                        seedTransactions.Enqueue(context.Database.CurrentTransaction != null);
                        return Task.CompletedTask;
                    });
            }

            return builder.Options;
        }

        public sealed class LockCoordinator
        {
            public TaskCompletionSource FirstAcquired { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
            public TaskCompletionSource SecondAcquired { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        public class ConcurrentContext(DbContextOptions options, LockCoordinator? coordinator, bool first) : DbContext(options)
        {
            private int _lockCount;

            public async Task BeforeLock(bool async, CancellationToken cancellationToken)
            {
                if (coordinator != null && first && ++_lockCount == 2)
                {
                    if (async)
                    {
                        await coordinator.SecondAcquired.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
                    }
                    else
                    {
                        coordinator.SecondAcquired.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken).GetAwaiter().GetResult();
                    }
                }
            }

            public void AfterLock()
            {
                if (coordinator != null)
                {
                    (first ? coordinator.FirstAcquired : coordinator.SecondAcquired).TrySetResult();
                }
            }
        }

        public class SuppressedContext(DbContextOptions options, Action? beforeLock = null) : DbContext(options)
        {
            public int? SeparateConnectionCommandTimeout { get; set; }

            public void BeforeLock()
                => beforeLock?.Invoke();
        }

        public class FailingSuppressedContext(DbContextOptions options) : DbContext(options);

        public class FailingTransactionalContext(DbContextOptions options) : DbContext(options);

        private sealed class RetryOnceStrategy(ExecutionStrategyDependencies dependencies)
            : ExecutionStrategy(dependencies, 1, TimeSpan.Zero)
        {
            protected override bool ShouldRetryOn(Exception exception)
                => exception is SimulatedTransientException;
        }

        private sealed class SimulatedTransientException : Exception;

        private sealed class CustomMigrationCommandExecutor(IExecutionStrategy executionStrategy)
            : MigrationCommandExecutor(executionStrategy);

        private sealed class FailOnceInterceptor(CancellationTokenSource? cancellation = null) : DbCommandInterceptor
        {
            public int Failures { get; private set; }

            public override InterceptionResult<int> NonQueryExecuting(
                DbCommand command, CommandEventData eventData, InterceptionResult<int> result)
            {
                FailOnce(command);
                return result;
            }

            public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
                DbCommand command,
                CommandEventData eventData,
                InterceptionResult<int> result,
                CancellationToken cancellationToken = default)
            {
                FailOnce(command);
                return new ValueTask<InterceptionResult<int>>(result);
            }

            private void FailOnce(DbCommand command)
            {
                if (Failures == 0 && command.CommandText.Contains("VALUES (3)"))
                {
                    Failures++;
                    if (cancellation != null)
                    {
                        cancellation.Cancel();
                        throw new OperationCanceledException(cancellation.Token);
                    }

                    throw new SimulatedTransientException();
                }
            }
        }

        private sealed class FailAfterHistoryInterceptor : DbCommandInterceptor
        {
            public override int NonQueryExecuted(DbCommand command, CommandExecutedEventData eventData, int result)
            {
                FailAfterHistory(command);
                return result;
            }

            public override ValueTask<int> NonQueryExecutedAsync(
                DbCommand command,
                CommandExecutedEventData eventData,
                int result,
                CancellationToken cancellationToken = default)
            {
                FailAfterHistory(command);
                return new ValueTask<int>(result);
            }

            private static void FailAfterHistory(DbCommand command)
            {
                if (command.CommandText.Contains("20260201000002_Insert"))
                {
                    throw new SimulatedTransientException();
                }
            }
        }

        private sealed class BlockSuppressedCommandInterceptor : DbCommandInterceptor
        {
            private int _blocked;

            public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
            public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

            public override InterceptionResult<int> NonQueryExecuting(
                DbCommand command, CommandEventData eventData, InterceptionResult<int> result)
            {
                if (ShouldBlock(command))
                {
                    Started.TrySetResult();
                    Release.Task.WaitAsync(TimeSpan.FromSeconds(30)).GetAwaiter().GetResult();
                }

                return result;
            }

            public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
                DbCommand command,
                CommandEventData eventData,
                InterceptionResult<int> result,
                CancellationToken cancellationToken = default)
            {
                if (ShouldBlock(command))
                {
                    Started.TrySetResult();
                    await Release.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
                }

                return result;
            }

            private bool ShouldBlock(DbCommand command)
                => command.CommandText.Contains("VALUES (2)") && Interlocked.Exchange(ref _blocked, 1) == 0;
        }

        [DbContext(typeof(ConcurrentContext)), Migration("20260101000001_First")]
        public class First : Migration
        {
            protected override void Up(MigrationBuilder migrationBuilder)
                => migrationBuilder.Sql("CREATE TABLE [ConcurrentEntries] ([Id] int NOT NULL);");

            protected override void Down(MigrationBuilder migrationBuilder)
                => migrationBuilder.Sql("DROP TABLE [ConcurrentEntries];");
        }

        [DbContext(typeof(ConcurrentContext)), Migration("20260101000002_Second")]
        public class Second : Migration
        {
            protected override void Up(MigrationBuilder migrationBuilder)
                => migrationBuilder.Sql("ALTER TABLE [ConcurrentEntries] ADD [Second] int NULL;");

            protected override void Down(MigrationBuilder migrationBuilder)
                => migrationBuilder.Sql("ALTER TABLE [ConcurrentEntries] DROP COLUMN [Second];");
        }

        [DbContext(typeof(ConcurrentContext)), Migration("20260101000003_Third")]
        public class Third : Migration
        {
            protected override void Up(MigrationBuilder migrationBuilder)
                => migrationBuilder.Sql("ALTER TABLE [ConcurrentEntries] ADD [Third] int NULL;");

            protected override void Down(MigrationBuilder migrationBuilder)
                => migrationBuilder.Sql("ALTER TABLE [ConcurrentEntries] DROP COLUMN [Third];");
        }

        [DbContext(typeof(SuppressedContext)), Migration("20260201000001_Create")]
        public class Create : Migration
        {
            protected override void Up(MigrationBuilder migrationBuilder)
                => migrationBuilder.Sql("CREATE TABLE [Entries] ([Id] int NOT NULL PRIMARY KEY);");

            protected override void Down(MigrationBuilder migrationBuilder)
                => migrationBuilder.Sql("DROP TABLE [Entries];");
        }

        [DbContext(typeof(SuppressedContext)), Migration("20260201000002_Insert")]
        public class Insert : Migration
        {
            protected override void Up(MigrationBuilder migrationBuilder)
            {
                migrationBuilder.Sql("INSERT INTO [Entries] ([Id]) VALUES (1);");
                migrationBuilder.Sql("INSERT INTO [Entries] ([Id]) VALUES (2);", suppressTransaction: true);
                migrationBuilder.Sql("INSERT INTO [Entries] ([Id]) VALUES (3);");
            }

            protected override void Down(MigrationBuilder migrationBuilder)
            {
                migrationBuilder.Sql("DELETE FROM [Entries] WHERE [Id] = 3;");
                migrationBuilder.Sql("DELETE FROM [Entries] WHERE [Id] = 2;", suppressTransaction: true);
                migrationBuilder.Sql("DELETE FROM [Entries] WHERE [Id] = 1;");
            }
        }

        [DbContext(typeof(FailingSuppressedContext)), Migration("20260301000001_PartialFailure")]
        public class PartialFailure : Migration
        {
            protected override void Up(MigrationBuilder migrationBuilder)
                => migrationBuilder.Sql("INSERT INTO [Entries] VALUES (1); THROW 50000, 'Failure after insert', 1;", suppressTransaction: true);

            protected override void Down(MigrationBuilder migrationBuilder)
                => migrationBuilder.Sql("DELETE FROM [Entries];");
        }

        [DbContext(typeof(FailingTransactionalContext)), Migration("20260401000001_TransactionalFailure")]
        public class TransactionalFailure : Migration
        {
            protected override void Up(MigrationBuilder migrationBuilder)
            {
                migrationBuilder.Sql("INSERT INTO [Entries] VALUES (1);");
                migrationBuilder.Sql("THROW 50000, 'Failure after insert', 1;");
            }

            protected override void Down(MigrationBuilder migrationBuilder)
                => migrationBuilder.Sql("DELETE FROM [Entries];");
        }

#pragma warning disable EF1001 // Internal EF Core API usage.
        public class TransactionLockHistoryRepository(HistoryRepositoryDependencies dependencies) : SqlServerHistoryRepository(dependencies)
        {
            public override LockReleaseBehavior LockReleaseBehavior
                => LockReleaseBehavior.Transaction;

            public override IMigrationsDatabaseLock AcquireDatabaseLock()
            {
                if (Dependencies.CurrentContext.Context is SuppressedContext suppressedContext)
                {
                    if (!ReferenceEquals(Dependencies.Connection.DbConnection, suppressedContext.Database.GetDbConnection()))
                    {
                        suppressedContext.SeparateConnectionCommandTimeout = Dependencies.Connection.CommandTimeout;
                    }

                    suppressedContext.BeforeLock();
                }

                if (Dependencies.CurrentContext.Context is ConcurrentContext context)
                {
                    context.BeforeLock(async: false, CancellationToken.None).GetAwaiter().GetResult();
                }

                CreateLockCommand().ExecuteNonQuery(CreateParameters());
                if (Dependencies.CurrentContext.Context is ConcurrentContext concurrentContext)
                {
                    concurrentContext.AfterLock();
                }

                return new TransactionLock(this);
            }

            public override async Task<IMigrationsDatabaseLock> AcquireDatabaseLockAsync(CancellationToken cancellationToken = default)
            {
                if (Dependencies.CurrentContext.Context is SuppressedContext suppressedContext)
                {
                    if (!ReferenceEquals(Dependencies.Connection.DbConnection, suppressedContext.Database.GetDbConnection()))
                    {
                        suppressedContext.SeparateConnectionCommandTimeout = Dependencies.Connection.CommandTimeout;
                    }

                    suppressedContext.BeforeLock();
                }

                if (Dependencies.CurrentContext.Context is ConcurrentContext context)
                {
                    await context.BeforeLock(async: true, cancellationToken);
                }

                await CreateLockCommand().ExecuteNonQueryAsync(CreateParameters(), cancellationToken);
                if (Dependencies.CurrentContext.Context is ConcurrentContext concurrentContext)
                {
                    concurrentContext.AfterLock();
                }

                return new TransactionLock(this);
            }

            private IRelationalCommand CreateLockCommand()
                => Dependencies.RawSqlCommandBuilder.Build("SELECT [MigrationId] FROM [__EFMigrationsHistory] WITH (TABLOCKX, HOLDLOCK);");

            private RelationalCommandParameterObject CreateParameters()
                => new(
                    Dependencies.Connection, null, null, Dependencies.CurrentContext.Context,
                    Dependencies.CommandLogger, CommandSource.Migrations);
        }
#pragma warning restore EF1001

        private sealed class TransactionLock(IHistoryRepository history) : IMigrationsDatabaseLock
        {
            public IHistoryRepository HistoryRepository => history;
            public void Dispose() { }
            public ValueTask DisposeAsync() => default;
        }
    }
}

namespace Microsoft.EntityFrameworkCore.Migrations
{
    public class TransactionLockExecutionSqlServerTest
    {
        [ConditionalTheory(typeof(SqlServerTestEnvironment), nameof(SqlServerTestEnvironment.IsNotAzureSql)),
         InlineData(false), InlineData(true)]
        public async Task Seeder_is_retried_when_final_migration_transaction_commit_fails(bool async)
        {
            await using var store = SqlServerTestStore.Create(nameof(TransactionLockExecutionSqlServerTest) + Guid.NewGuid().ToString("N"));
            var interceptor = new FailSeedCommitInterceptor();
            var seedingCalls = 0;
            var options = new DbContextOptionsBuilder()
                .UseSqlServer(
                    store.ConnectionString,
                    b => b.CommandTimeout(20).ExecutionStrategy(d => new RetryOnceStrategy(d)))
                .ReplaceService<IHistoryRepository, MigrationsInfrastructureSqlServerTest.TransactionLockHistoryRepository>()
                .AddInterceptors(interceptor)
                .UseSeeding((context, _) => Seed(context))
                .UseAsyncSeeding((context, _, cancellationToken) => SeedAsync(context, cancellationToken))
                .ConfigureWarnings(w => w.Log(RelationalEventId.NonTransactionalMigrationOperationWarning))
                .Options;
            await using var context = new MigrationsInfrastructureSqlServerTest.SuppressedContext(options);
            await context.GetService<IRelationalDatabaseCreator>().CreateAsync();

            try
            {
                if (async)
                {
                    await context.Database.MigrateAsync();
                }
                else
                {
                    context.Database.Migrate();
                }

                Assert.Equal(2, seedingCalls);
                Assert.Equal(1, interceptor.Failures);
                Assert.Equal(
                    [1, 2, 3, 4],
                    await context.Database.SqlQueryRaw<int>("SELECT [Id] AS [Value] FROM [Entries] ORDER BY [Id]").ToListAsync());
            }
            finally
            {
                await context.Database.EnsureDeletedAsync();
            }

            void Seed(DbContext dbContext)
            {
                Interlocked.Increment(ref seedingCalls);
                dbContext.Database.ExecuteSqlRaw("INSERT INTO [Entries] ([Id]) VALUES (4);");
                interceptor.SeedingStarted = true;
            }

            async Task SeedAsync(DbContext dbContext, CancellationToken cancellationToken)
            {
                Interlocked.Increment(ref seedingCalls);
                await dbContext.Database.ExecuteSqlRawAsync(
                    "INSERT INTO [Entries] ([Id]) VALUES (4);", cancellationToken);
                interceptor.SeedingStarted = true;
            }
        }

        [ConditionalFact(typeof(SqlServerTestEnvironment), nameof(SqlServerTestEnvironment.IsNotAzureSql))]
        public async Task Runtime_command_timeout_is_applied_to_the_separate_lock_connection()
        {
            await using var store = SqlServerTestStore.Create(nameof(TransactionLockExecutionSqlServerTest) + Guid.NewGuid().ToString("N"));
            var options = new DbContextOptionsBuilder()
                .UseSqlServer(store.ConnectionString, b => b.CommandTimeout(20))
                .ReplaceService<IHistoryRepository, MigrationsInfrastructureSqlServerTest.TransactionLockHistoryRepository>()
                .ConfigureWarnings(w => w.Log(RelationalEventId.NonTransactionalMigrationOperationWarning))
                .Options;
            await using var context = new MigrationsInfrastructureSqlServerTest.SuppressedContext(options);
            await context.GetService<IRelationalDatabaseCreator>().CreateAsync();
            context.Database.SetCommandTimeout(73);

            try
            {
                await context.Database.MigrateAsync();

                Assert.Equal(73, context.SeparateConnectionCommandTimeout);
            }
            finally
            {
                await context.Database.EnsureDeletedAsync();
            }
        }

        private sealed class RetryOnceStrategy(ExecutionStrategyDependencies dependencies)
            : ExecutionStrategy(dependencies, 1, TimeSpan.Zero)
        {
            protected override bool ShouldRetryOn(Exception exception)
                => exception is SimulatedTransientException;
        }

        private sealed class SimulatedTransientException : Exception;

        private sealed class FailSeedCommitInterceptor : DbTransactionInterceptor
        {
            public bool SeedingStarted { get; set; }
            public int Failures { get; private set; }

            public override InterceptionResult TransactionCommitting(
                DbTransaction transaction,
                TransactionEventData eventData,
                InterceptionResult result)
            {
                FailIfNeeded();
                return result;
            }

            public override ValueTask<InterceptionResult> TransactionCommittingAsync(
                DbTransaction transaction,
                TransactionEventData eventData,
                InterceptionResult result,
                CancellationToken cancellationToken = default)
            {
                FailIfNeeded();
                return ValueTask.FromResult(result);
            }

            private void FailIfNeeded()
            {
                if (SeedingStarted && Failures == 0)
                {
                    Failures++;
                    throw new SimulatedTransientException();
                }
            }
        }
    }
}

namespace Microsoft.EntityFrameworkCore.Migrations
{
    public class MigrationsLockSqlServerTest
    {
        [ConditionalTheory(typeof(SqlServerTestEnvironment), nameof(SqlServerTestEnvironment.IsNotAzureSql)),
         InlineData(false, false), InlineData(false, true), InlineData(true, false), InlineData(true, true)]
        public async Task Losing_the_session_surfaces_the_original_exception_instead_of_failing_to_release_the_lock(
            bool async,
            bool duringMigration)
        {
            await using var store = SqlServerTestStore.Create(nameof(MigrationsLockSqlServerTest) + Guid.NewGuid().ToString("N"));
            var interceptor = new KillSessionInterceptor(duringMigration);
            await using var context = new SessionLossContext(
                new DbContextOptionsBuilder()
                    .UseSqlServer(store.ConnectionString, b => b.CommandTimeout(20))
                    .AddInterceptors(interceptor)
                    .Options);
            await using var verificationContext = new SessionLossContext(
                new DbContextOptionsBuilder()
                    .UseSqlServer(store.ConnectionString, b => b.CommandTimeout(20))
                    .Options);
            await context.GetService<IRelationalDatabaseCreator>().CreateAsync();

            try
            {
                var exception = async
                    ? await Assert.ThrowsAsync<SqlException>(() => context.Database.MigrateAsync())
                    : Assert.Throws<SqlException>(() => context.Database.Migrate());

                Assert.True(interceptor.Killed);
                Assert.NotEqual(1223, exception.Number);
                Assert.DoesNotContain("__EFMigrationsLock", exception.Message);

                await verificationContext.Database.MigrateAsync();
                Assert.Equal(
                    ["20260301000001_First", "20260301000002_Second"],
                    await verificationContext.Database.GetAppliedMigrationsAsync());
            }
            finally
            {
                await verificationContext.Database.EnsureDeletedAsync();
            }
        }

        [ConditionalTheory(typeof(SqlServerTestEnvironment), nameof(SqlServerTestEnvironment.IsNotAzureSql)),
         InlineData(false), InlineData(true)]
        public async Task Failure_to_release_the_lock_does_not_hide_the_migration_failure(bool async)
        {
            await using var store = SqlServerTestStore.Create(nameof(MigrationsLockSqlServerTest) + Guid.NewGuid().ToString("N"));
            var interceptor = new FailLockReleaseInterceptor();
            await using var context = new FailingMigrationContext(
                new DbContextOptionsBuilder()
                    .UseSqlServer(store.ConnectionString, b => b.CommandTimeout(20))
                    .AddInterceptors(interceptor)
                    .Options);
            await context.GetService<IRelationalDatabaseCreator>().CreateAsync();

            try
            {
                var exception = async
                    ? await Assert.ThrowsAsync<SqlException>(() => context.Database.MigrateAsync())
                    : Assert.Throws<SqlException>(() => context.Database.Migrate());

                Assert.Equal(50000, exception.Number);
                Assert.True(interceptor.Failures > 0);
            }
            finally
            {
                await context.Database.EnsureDeletedAsync();
            }
        }

        public class SessionLossContext(DbContextOptions options) : DbContext(options);

        public class FailingMigrationContext(DbContextOptions options) : DbContext(options);

        [DbContext(typeof(FailingMigrationContext)), Migration("20260301000001_Failing")]
        public class Failing : Migration
        {
            protected override void Up(MigrationBuilder migrationBuilder)
                => migrationBuilder.Sql("THROW 50000, 'Migration failed', 0;");
        }

        [DbContext(typeof(SessionLossContext)), Migration("20260301000001_First")]
        public class First : Migration
        {
            protected override void Up(MigrationBuilder migrationBuilder)
                => migrationBuilder.Sql("CREATE TABLE [First] ([Id] int NOT NULL);");
        }

        [DbContext(typeof(SessionLossContext)), Migration("20260301000002_Second")]
        public class Second : Migration
        {
            protected override void Up(MigrationBuilder migrationBuilder)
                => migrationBuilder.Sql("CREATE TABLE [Second] ([Id] int NOT NULL);");
        }

        private sealed class FailLockReleaseInterceptor : DbCommandInterceptor
        {
            public int Failures { get; private set; }

            public override InterceptionResult<object> ScalarExecuting(
                DbCommand command,
                CommandEventData eventData,
                InterceptionResult<object> result)
            {
                FailLockRelease(command);
                return result;
            }

            public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(
                DbCommand command,
                CommandEventData eventData,
                InterceptionResult<object> result,
                CancellationToken cancellationToken = default)
            {
                FailLockRelease(command);
                return new ValueTask<InterceptionResult<object>>(result);
            }

            private void FailLockRelease(DbCommand command)
            {
                if (command.CommandText.Contains("sp_releaseapplock"))
                {
                    Failures++;
                    throw new InvalidOperationException("Lock release failed");
                }
            }
        }

        private sealed class KillSessionInterceptor(bool duringMigration) : IDbCommandInterceptor, IDbTransactionInterceptor
        {
            public bool Killed { get; private set; }

            public InterceptionResult<int> NonQueryExecuting(
                DbCommand command,
                CommandEventData eventData,
                InterceptionResult<int> result)
            {
                if (duringMigration && command.CommandText.Contains("CREATE TABLE [Second]"))
                {
                    KillOnce((SqlConnection)command.Connection!);
                }

                return result;
            }

            public ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
                DbCommand command,
                CommandEventData eventData,
                InterceptionResult<int> result,
                CancellationToken cancellationToken = default)
                => new(NonQueryExecuting(command, eventData, result));

            public void TransactionCommitted(DbTransaction transaction, TransactionEndEventData eventData)
            {
                if (!duringMigration)
                {
                    KillOnce((SqlConnection)eventData.Context!.Database.GetDbConnection());
                }
            }

            public Task TransactionCommittedAsync(
                DbTransaction transaction,
                TransactionEndEventData eventData,
                CancellationToken cancellationToken = default)
            {
                TransactionCommitted(transaction, eventData);
                return Task.CompletedTask;
            }

            private void KillOnce(SqlConnection connection)
            {
                if (Killed)
                {
                    return;
                }

                Killed = true;
                using var master = new SqlConnection(SqlServerTestStore.CreateConnectionString("master"));
                master.Open();
                using var command = master.CreateCommand();
                command.CommandText = $"KILL {connection.ServerProcessId};";
                command.ExecuteNonQuery();

                // KILL returns before the session is gone, wait for it so that the next command fails right away
                command.CommandText = $"SELECT COUNT(*) FROM sys.dm_exec_sessions WHERE session_id = {connection.ServerProcessId};";
                var stopwatch = Stopwatch.StartNew();
                while ((int)command.ExecuteScalar()! != 0
                       && stopwatch.Elapsed < TimeSpan.FromSeconds(10))
                {
                    Thread.Sleep(50);
                }
            }
        }
    }
}

namespace ModelSnapshot22
{
    public class Blog
    {
        public int Id { get; set; }
        public string? Name { get; set; }

        public ICollection<Post> Posts { get; set; } = null!;
    }

    public class Post
    {
        public int Id { get; set; }
        public string? Title { get; set; }
        public string? Content { get; set; }
        public DateTime EditDate { get; set; }

        public Blog? Blog { get; set; }
    }

    public class BloggingContext : DbContext
    {
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder.UseSqlServer(@"Server=(localdb)\mssqllocaldb;Database=Test;ConnectRetryCount=0");

        public DbSet<Blog> Blogs { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Blog>().HasData(
                new Blog { Id = 1, Name = "HalfADonkey" });
    }


}

namespace Identity30.Data
{
    public class ApplicationDbContext : IdentityDbContext
    {
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder.UseSqlServer(@"Server=(localdb)\mssqllocaldb;Database=Test;ConnectRetryCount=0");

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<IdentityUser>(b =>
            {
                b.HasIndex(u => u.NormalizedUserName).HasDatabaseName("UserNameIndex").IsUnique();
                b.HasIndex(u => u.NormalizedEmail).HasDatabaseName("EmailIndex");
                b.ToTable("AspNetUsers");
            });

            modelBuilder.Entity<IdentityUserClaim<string>>(b => b.ToTable("AspNetUserClaims"));

            modelBuilder.Entity<IdentityUserLogin<string>>(b => b.ToTable("AspNetUserLogins"));

            modelBuilder.Entity<IdentityUserToken<string>>(b => b.ToTable("AspNetUserTokens"));

            modelBuilder.Entity<IdentityRole>(b =>
            {
                b.HasIndex(r => r.NormalizedName).HasDatabaseName("RoleNameIndex").IsUnique();
                b.ToTable("AspNetRoles");
            });

            modelBuilder.Entity<IdentityRoleClaim<string>>(b => b.ToTable("AspNetRoleClaims"));

            modelBuilder.Entity<IdentityUserRole<string>>(b => b.ToTable("AspNetUserRoles"));
        }
    }
}
