// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Data.Common;
using Microsoft.EntityFrameworkCore.Sqlite.Internal;
using Microsoft.EntityFrameworkCore.Sqlite.Scaffolding.Internal;

namespace Microsoft.EntityFrameworkCore.Migrations;

public class MigrationsSqliteTest : MigrationsTestBase<MigrationsSqliteTest.MigrationsSqliteFixture>
{
    public MigrationsSqliteTest(MigrationsSqliteFixture fixture, ITestOutputHelper testOutputHelper)
        : base(fixture)
    {
        Fixture.TestSqlLoggerFactory.Clear();
        Fixture.TestSqlLoggerFactory.SetTestOutputHelper(testOutputHelper);
    }

    public override async Task Create_table()
    {
        await base.Create_table();

        AssertSql(
            """
CREATE TABLE "People" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_People" PRIMARY KEY AUTOINCREMENT,
    "Name" TEXT NULL
);
""");
    }

    public override async Task Create_table_all_settings()
    {
        await base.Create_table_all_settings();

        AssertSql(
            """
CREATE TABLE "People" (
    -- Table comment

    "CustomId" INTEGER NOT NULL CONSTRAINT "PK_People" PRIMARY KEY AUTOINCREMENT,

    -- Employer ID comment
    "EmployerId" INTEGER NOT NULL,

    "SSN" TEXT COLLATE "NOCASE" NOT NULL,
    CONSTRAINT "AK_People_SSN" UNIQUE ("SSN"),
    CONSTRAINT "CK_People_EmployerId" CHECK ("EmployerId" > 0),
    CONSTRAINT "FK_People_Employers_EmployerId" FOREIGN KEY ("EmployerId") REFERENCES "Employers" ("Id") ON DELETE CASCADE
);
""",
            //
            """
CREATE INDEX "IX_People_EmployerId" ON "People" ("EmployerId");
""");
    }

    public override async Task Create_table_with_comments()
    {
        await base.Create_table_with_comments();

        AssertSql(
            """
CREATE TABLE "People" (
    -- Table comment

    "Id" INTEGER NOT NULL CONSTRAINT "PK_People" PRIMARY KEY AUTOINCREMENT,

    -- Column comment
    "Name" TEXT NULL
);
""");
    }

    public override async Task Create_table_with_multiline_comments()
    {
        await base.Create_table_with_multiline_comments();

        AssertSql(
            """
CREATE TABLE "People" (
    -- This is a multi-line
    -- table comment.
    -- More information can
    -- be found in the docs.

    "Id" INTEGER NOT NULL CONSTRAINT "PK_People" PRIMARY KEY AUTOINCREMENT,

    -- This is a multi-line
    -- column comment.
    -- More information can
    -- be found in the docs.
    "Name" TEXT NULL
);
""");
    }

    public override async Task Create_table_with_computed_column(bool? stored)
    {
        await base.Create_table_with_computed_column(stored);

        var computedColumnTypeSql = stored == true ? " STORED" : "";

        AssertSql(
            $"""
CREATE TABLE "People" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_People" PRIMARY KEY AUTOINCREMENT,
    "Sum" AS ("X" + "Y"){computedColumnTypeSql},
    "X" INTEGER NOT NULL,
    "Y" INTEGER NOT NULL
);
""");
    }

    public override async Task Create_table_with_json_column()
    {
        await base.Create_table_with_json_column();

        AssertSql(
            """
CREATE TABLE "Entity" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Entity" PRIMARY KEY AUTOINCREMENT,
    "Name" TEXT NULL,
    "OwnedCollection" TEXT NULL,
    "OwnedReference" TEXT NULL,
    "OwnedRequiredReference" TEXT NOT NULL
);
""");
    }

    public override async Task Create_table_with_json_column_explicit_json_column_names()
    {
        await base.Create_table_with_json_column_explicit_json_column_names();

        AssertSql(
            """
CREATE TABLE "Entity" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Entity" PRIMARY KEY AUTOINCREMENT,
    "Name" TEXT NULL,
    "json_collection" TEXT NULL,
    "json_reference" TEXT NULL
);
""");
    }

    public override async Task Alter_table_add_comment()
    {
        await base.Alter_table_add_comment();

        AssertSql(
            """
CREATE TABLE "ef_temp_People" (
    -- Table comment

    "Id" INTEGER NOT NULL CONSTRAINT "PK_People" PRIMARY KEY AUTOINCREMENT
);
""",
            //
            """
INSERT INTO "ef_temp_People" ("Id")
SELECT "Id"
FROM "People";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "People";
""",
            //
            """
ALTER TABLE "ef_temp_People" RENAME TO "People";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    public override async Task Alter_table_add_comment_non_default_schema()
    {
        await base.Alter_table_add_comment_non_default_schema();

        AssertSql(
            """
CREATE TABLE "ef_temp_People" (
    -- Table comment

    "Id" INTEGER NOT NULL CONSTRAINT "PK_People" PRIMARY KEY AUTOINCREMENT
);
""",
            //
            """
INSERT INTO "ef_temp_People" ("Id")
SELECT "Id"
FROM "People";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "People";
""",
            //
            """
ALTER TABLE "ef_temp_People" RENAME TO "People";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    public override async Task Alter_table_change_comment()
    {
        await base.Alter_table_change_comment();

        AssertSql(
            """
CREATE TABLE "ef_temp_People" (
    -- Table comment2

    "Id" INTEGER NOT NULL CONSTRAINT "PK_People" PRIMARY KEY AUTOINCREMENT
);
""",
            //
            """
INSERT INTO "ef_temp_People" ("Id")
SELECT "Id"
FROM "People";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "People";
""",
            //
            """
ALTER TABLE "ef_temp_People" RENAME TO "People";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    public override async Task Alter_table_remove_comment()
    {
        await base.Alter_table_remove_comment();

        AssertSql(
            """
CREATE TABLE "ef_temp_People" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_People" PRIMARY KEY AUTOINCREMENT
);
""",
            //
            """
INSERT INTO "ef_temp_People" ("Id")
SELECT "Id"
FROM "People";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "People";
""",
            //
            """
ALTER TABLE "ef_temp_People" RENAME TO "People";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    public override async Task Rename_table()
    {
        await base.Rename_table();

        AssertSql(
            """
ALTER TABLE "People" RENAME TO "Persons";
""",
            //
            """
CREATE TABLE "ef_temp_Persons" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Persons" PRIMARY KEY AUTOINCREMENT
);
""",
            //
            """
INSERT INTO "ef_temp_Persons" ("Id")
SELECT "Id"
FROM "Persons";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "Persons";
""",
            //
            """
ALTER TABLE "ef_temp_Persons" RENAME TO "Persons";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    public override async Task Rename_table_with_primary_key()
    {
        await base.Rename_table_with_primary_key();

        AssertSql(
            """
ALTER TABLE "People" RENAME TO "Persons";
""",
            //
            """
CREATE TABLE "ef_temp_Persons" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Persons" PRIMARY KEY AUTOINCREMENT
);
""",
            //
            """
INSERT INTO "ef_temp_Persons" ("Id")
SELECT "Id"
FROM "Persons";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "Persons";
""",
            //
            """
ALTER TABLE "ef_temp_Persons" RENAME TO "Persons";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    public override async Task Rename_table_with_json_column()
    {
        await base.Rename_table_with_json_column();

        AssertSql(
            """
ALTER TABLE "Entities" RENAME TO "NewEntities";
""",
            //
            """
CREATE TABLE "ef_temp_NewEntities" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_NewEntities" PRIMARY KEY AUTOINCREMENT,
    "Name" TEXT NULL,
    "OwnedCollection" TEXT NULL,
    "OwnedReference" TEXT NULL
);
""",
            //
            """
INSERT INTO "ef_temp_NewEntities" ("Id", "Name", "OwnedCollection", "OwnedReference")
SELECT "Id", "Name", "OwnedCollection", "OwnedReference"
FROM "NewEntities";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "NewEntities";
""",
            //
            """
ALTER TABLE "ef_temp_NewEntities" RENAME TO "NewEntities";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    // SQLite does not support schemas.
    public override async Task Move_table()
    {
        await base.Move_table();

        AssertSql();
    }

    // SQLite does not support schemas
    public override async Task Create_schema()
    {
        await base.Create_schema();

        AssertSql(
            """
CREATE TABLE "People" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_People" PRIMARY KEY AUTOINCREMENT
);
""");
    }

    public override async Task Add_column_with_defaultValue_datetime()
    {
        await base.Add_column_with_defaultValue_datetime();

        AssertSql(
            """
ALTER TABLE "People" ADD "Birthday" TEXT NOT NULL DEFAULT '2015-04-12 17:05:00';
""");
    }

    public override async Task Add_column_with_defaultValueSql()
    {
        await base.Add_column_with_defaultValueSql();

        AssertSql(
            """
ALTER TABLE "People" ADD "Sum" INTEGER NOT NULL DEFAULT (1 + 2);
""");
    }

    public override async Task Add_json_columns_to_existing_table()
    {
        await base.Add_json_columns_to_existing_table();

        AssertSql(
            """
ALTER TABLE "Entity" ADD "OwnedCollection" TEXT NULL;
""",
            //
            """
ALTER TABLE "Entity" ADD "OwnedReference" TEXT NULL;
""",
            //
            """
ALTER TABLE "Entity" ADD "OwnedRequiredReference" TEXT NOT NULL DEFAULT '{}';
""");
    }

    public override async Task Add_column_with_computedSql(bool? stored)
    {
        await base.Add_column_with_computedSql(stored);

        var storedSql = stored == true ? " STORED" : "";

        AssertSql(
            $"""
ALTER TABLE "People" ADD "Sum" AS ("X" + "Y"){storedSql};
""");
    }

    public override async Task Add_column_with_max_length()
    {
        await base.Add_column_with_max_length();

        // See issue #3698
        AssertSql(
            """
ALTER TABLE "People" ADD "Name" TEXT NULL;
""");
    }

    public override async Task Add_column_with_comment()
    {
        await base.Add_column_with_comment();

        AssertSql(
            """
ALTER TABLE "People" ADD "FullName" TEXT NULL;
""",
            //
            """
CREATE TABLE "ef_temp_People" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_People" PRIMARY KEY AUTOINCREMENT,

    -- My comment
    "FullName" TEXT NULL
);
""",
            //
            """
INSERT INTO "ef_temp_People" ("Id", "FullName")
SELECT "Id", "FullName"
FROM "People";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "People";
""",
            //
            """
ALTER TABLE "ef_temp_People" RENAME TO "People";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    public override async Task Add_column_with_collation()
    {
        await base.Add_column_with_collation();

        AssertSql(
            """
ALTER TABLE "People" ADD "Name" TEXT COLLATE "NOCASE" NULL;
""");
    }

    public override async Task Add_column_computed_with_collation(bool stored)
    {
        await base.Add_column_computed_with_collation(stored);

        AssertSql(
            stored
                ? """ALTER TABLE "People" ADD "Name" AS ('hello') STORED COLLATE "NOCASE";"""
                : """ALTER TABLE "People" ADD "Name" AS ('hello') COLLATE "NOCASE";""");
    }

    public override async Task Add_column_with_check_constraint()
    {
        await base.Add_column_with_check_constraint();

        AssertSql(
            """
ALTER TABLE "People" ADD "DriverLicense" INTEGER NOT NULL DEFAULT 0;
""",
            //
            """
CREATE TABLE "ef_temp_People" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_People" PRIMARY KEY AUTOINCREMENT,
    "DriverLicense" INTEGER NOT NULL,
    CONSTRAINT "CK_People_Foo" CHECK ("DriverLicense" > 0)
);
""",
            //
            """
INSERT INTO "ef_temp_People" ("Id", "DriverLicense")
SELECT "Id", "DriverLicense"
FROM "People";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "People";
""",
            //
            """
ALTER TABLE "ef_temp_People" RENAME TO "People";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    public override async Task Alter_column_make_required()
    {
        await base.Alter_column_make_required();

        AssertSql(
            """
CREATE TABLE "ef_temp_People" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_People" PRIMARY KEY AUTOINCREMENT,
    "SomeColumn" TEXT NOT NULL
);
""",
            //
            """
INSERT INTO "ef_temp_People" ("Id", "SomeColumn")
SELECT "Id", IFNULL("SomeColumn", '')
FROM "People";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "People";
""",
            //
            """
ALTER TABLE "ef_temp_People" RENAME TO "People";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    public override async Task Alter_column_make_required_with_index()
    {
        await base.Alter_column_make_required_with_index();

        AssertSql(
            """
CREATE TABLE "ef_temp_People" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_People" PRIMARY KEY AUTOINCREMENT,
    "SomeColumn" TEXT NOT NULL
);
""",
            //
            """
INSERT INTO "ef_temp_People" ("Id", "SomeColumn")
SELECT "Id", IFNULL("SomeColumn", '')
FROM "People";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "People";
""",
            //
            """
ALTER TABLE "ef_temp_People" RENAME TO "People";
""",
            //
            """
PRAGMA foreign_keys = 1;
""",
            //
            """
CREATE INDEX "IX_People_SomeColumn" ON "People" ("SomeColumn");
""");
    }

    public override async Task Alter_column_make_required_with_composite_index()
    {
        await base.Alter_column_make_required_with_composite_index();

        AssertSql(
            """
CREATE TABLE "ef_temp_People" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_People" PRIMARY KEY AUTOINCREMENT,
    "FirstName" TEXT NOT NULL,
    "LastName" TEXT NULL
);
""",
            //
            """
INSERT INTO "ef_temp_People" ("Id", "FirstName", "LastName")
SELECT "Id", IFNULL("FirstName", ''), "LastName"
FROM "People";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "People";
""",
            //
            """
ALTER TABLE "ef_temp_People" RENAME TO "People";
""",
            //
            """
PRAGMA foreign_keys = 1;
""",
            //
            """
CREATE INDEX "IX_People_FirstName_LastName" ON "People" ("FirstName", "LastName");
""");
    }

    public override async Task Alter_column_make_computed(bool? stored)
    {
        await base.Alter_column_make_computed(stored);

        var storedSql = stored == true ? " STORED" : "";

        AssertSql(
            $"""
CREATE TABLE "ef_temp_People" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_People" PRIMARY KEY AUTOINCREMENT,
    "Sum" AS ("X" + "Y"){storedSql},
    "X" INTEGER NOT NULL,
    "Y" INTEGER NOT NULL
);
""",
            //
            """
INSERT INTO "ef_temp_People" ("Id", "X", "Y")
SELECT "Id", "X", "Y"
FROM "People";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "People";
""",
            //
            """
ALTER TABLE "ef_temp_People" RENAME TO "People";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    public override async Task Alter_column_change_computed()
    {
        await base.Alter_column_change_computed();

        AssertSql(
            """
CREATE TABLE "ef_temp_People" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_People" PRIMARY KEY AUTOINCREMENT,
    "Sum" AS ("X" - "Y"),
    "X" INTEGER NOT NULL,
    "Y" INTEGER NOT NULL
);
""",
            //
            """
INSERT INTO "ef_temp_People" ("Id", "X", "Y")
SELECT "Id", "X", "Y"
FROM "People";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "People";
""",
            //
            """
ALTER TABLE "ef_temp_People" RENAME TO "People";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    public override async Task Alter_column_change_computed_recreates_indexes()
    {
        await base.Alter_column_change_computed_recreates_indexes();

        AssertSql(
            """
CREATE TABLE "ef_temp_People" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_People" PRIMARY KEY AUTOINCREMENT,
    "Sum" AS ("X" - "Y"),
    "X" INTEGER NOT NULL,
    "Y" INTEGER NOT NULL
);
""",
            //
            """
INSERT INTO "ef_temp_People" ("Id", "X", "Y")
SELECT "Id", "X", "Y"
FROM "People";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "People";
""",
            //
            """
ALTER TABLE "ef_temp_People" RENAME TO "People";
""",
            //
            """
PRAGMA foreign_keys = 1;
""",
            //
            """
CREATE INDEX "IX_People_Sum" ON "People" ("Sum");
""");
    }

    public override async Task Alter_column_change_computed_type()
    {
        await base.Alter_column_change_computed_type();

        AssertSql(
            """
CREATE TABLE "ef_temp_People" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_People" PRIMARY KEY AUTOINCREMENT,
    "Sum" AS ("X" + "Y") STORED,
    "X" INTEGER NOT NULL,
    "Y" INTEGER NOT NULL
);
""",
            //
            """
INSERT INTO "ef_temp_People" ("Id", "X", "Y")
SELECT "Id", "X", "Y"
FROM "People";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "People";
""",
            //
            """
ALTER TABLE "ef_temp_People" RENAME TO "People";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    public override async Task Alter_column_make_non_computed()
    {
        await base.Alter_column_make_non_computed();

        AssertSql(
            """
CREATE TABLE "ef_temp_People" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_People" PRIMARY KEY AUTOINCREMENT,
    "Sum" INTEGER NOT NULL,
    "X" INTEGER NOT NULL,
    "Y" INTEGER NOT NULL
);
""",
            //
            """
INSERT INTO "ef_temp_People" ("Id", "Sum", "X", "Y")
SELECT "Id", "Sum", "X", "Y"
FROM "People";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "People";
""",
            //
            """
ALTER TABLE "ef_temp_People" RENAME TO "People";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    public override async Task Alter_column_add_comment()
    {
        await base.Alter_column_add_comment();

        AssertSql(
            """
CREATE TABLE "ef_temp_People" (
    -- Some comment
    "Id" INTEGER NOT NULL CONSTRAINT "PK_People" PRIMARY KEY AUTOINCREMENT
);
""",
            //
            """
INSERT INTO "ef_temp_People" ("Id")
SELECT "Id"
FROM "People";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "People";
""",
            //
            """
ALTER TABLE "ef_temp_People" RENAME TO "People";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    public override async Task Alter_computed_column_add_comment()
    {
        await base.Alter_computed_column_add_comment();

        AssertSql(
            """
CREATE TABLE "ef_temp_People" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_People" PRIMARY KEY AUTOINCREMENT,

    -- Some comment
    "SomeColumn" AS (42)
);
""",
            //
            """
INSERT INTO "ef_temp_People" ("Id")
SELECT "Id"
FROM "People";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "People";
""",
            //
            """
ALTER TABLE "ef_temp_People" RENAME TO "People";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    public override async Task Alter_column_change_comment()
    {
        await base.Alter_column_change_comment();

        AssertSql(
            """
CREATE TABLE "ef_temp_People" (
    -- Some comment2
    "Id" INTEGER NOT NULL CONSTRAINT "PK_People" PRIMARY KEY AUTOINCREMENT
);
""",
            //
            """
INSERT INTO "ef_temp_People" ("Id")
SELECT "Id"
FROM "People";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "People";
""",
            //
            """
ALTER TABLE "ef_temp_People" RENAME TO "People";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    public override async Task Alter_column_remove_comment()
    {
        await base.Alter_column_remove_comment();

        AssertSql(
            """
CREATE TABLE "ef_temp_People" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_People" PRIMARY KEY AUTOINCREMENT
);
""",
            //
            """
INSERT INTO "ef_temp_People" ("Id")
SELECT "Id"
FROM "People";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "People";
""",
            //
            """
ALTER TABLE "ef_temp_People" RENAME TO "People";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    public override async Task Alter_column_set_collation()
    {
        await base.Alter_column_set_collation();

        AssertSql(
            """
CREATE TABLE "ef_temp_People" (
    "Name" TEXT COLLATE "NOCASE" NULL
);
""",
            //
            """
INSERT INTO "ef_temp_People" ("Name")
SELECT "Name"
FROM "People";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "People";
""",
            //
            """
ALTER TABLE "ef_temp_People" RENAME TO "People";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    public override async Task Alter_column_reset_collation()
    {
        await base.Alter_column_reset_collation();

        AssertSql(
            """
CREATE TABLE "ef_temp_People" (
    "Name" TEXT NULL
);
""",
            //
            """
INSERT INTO "ef_temp_People" ("Name")
SELECT "Name"
FROM "People";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "People";
""",
            //
            """
ALTER TABLE "ef_temp_People" RENAME TO "People";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    public override async Task Convert_owned_entity_with_no_schema_to_regular_entity()
    {
        await base.Convert_owned_entity_with_no_schema_to_regular_entity();

        AssertSql(
            """
CREATE TABLE "ef_temp_Owned" (
    "EntityId" INTEGER NOT NULL CONSTRAINT "PK_Owned" PRIMARY KEY,
    "Date" TEXT NOT NULL
);
""",
            //
            """
INSERT INTO "ef_temp_Owned" ("EntityId", "Date")
SELECT "EntityId", "Date"
FROM "Owned";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "Owned";
""",
            //
            """
ALTER TABLE "ef_temp_Owned" RENAME TO "Owned";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    public override async Task Convert_json_entities_to_regular_owned()
    {
        await base.Convert_json_entities_to_regular_owned();

        AssertSql(
            """
ALTER TABLE "Entity" RENAME COLUMN "OwnedReference" TO "OwnedReference_Date";
""",
            //
            """
ALTER TABLE "Entity" ADD "OwnedReference_NestedReference_Number" INTEGER NULL;
""",
            //
            """
CREATE TABLE "Entity_NestedCollection" (
    "OwnedEntityId" INTEGER NOT NULL,
    "Id" INTEGER NOT NULL,
    "Number2" INTEGER NOT NULL,
    CONSTRAINT "PK_Entity_NestedCollection" PRIMARY KEY ("OwnedEntityId", "Id"),
    CONSTRAINT "FK_Entity_NestedCollection_Entity_OwnedEntityId" FOREIGN KEY ("OwnedEntityId") REFERENCES "Entity" ("Id") ON DELETE CASCADE
);
""",
            //
            """
CREATE TABLE "Entity_OwnedCollection" (
    "EntityId" INTEGER NOT NULL,
    "Id" INTEGER NOT NULL,
    "Date2" TEXT NOT NULL,
    "NestedReference2_Number3" INTEGER NULL,
    CONSTRAINT "PK_Entity_OwnedCollection" PRIMARY KEY ("EntityId", "Id"),
    CONSTRAINT "FK_Entity_OwnedCollection_Entity_EntityId" FOREIGN KEY ("EntityId") REFERENCES "Entity" ("Id") ON DELETE CASCADE
);
""",
            //
            """
CREATE TABLE "Entity_OwnedCollection_NestedCollection2" (
    "Owned2EntityId" INTEGER NOT NULL,
    "Owned2Id" INTEGER NOT NULL,
    "Id" INTEGER NOT NULL,
    "Number4" INTEGER NOT NULL,
    CONSTRAINT "PK_Entity_OwnedCollection_NestedCollection2" PRIMARY KEY ("Owned2EntityId", "Owned2Id", "Id"),
    CONSTRAINT "FK_Entity_OwnedCollection_NestedCollection2_Entity_OwnedCollection_Owned2EntityId_Owned2Id" FOREIGN KEY ("Owned2EntityId", "Owned2Id") REFERENCES "Entity_OwnedCollection" ("EntityId", "Id") ON DELETE CASCADE
);
""",
            //
            """
CREATE TABLE "ef_temp_Entity" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Entity" PRIMARY KEY AUTOINCREMENT,
    "Name" TEXT NULL,
    "OwnedReference_Date" TEXT NULL,
    "OwnedReference_NestedReference_Number" INTEGER NULL
);
""",
            //
            """
INSERT INTO "ef_temp_Entity" ("Id", "Name", "OwnedReference_Date", "OwnedReference_NestedReference_Number")
SELECT "Id", "Name", "OwnedReference_Date", "OwnedReference_NestedReference_Number"
FROM "Entity";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "Entity";
""",
            //
            """
ALTER TABLE "ef_temp_Entity" RENAME TO "Entity";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    public override async Task Convert_regular_owned_entities_to_json()
    {
        await base.Convert_regular_owned_entities_to_json();

        AssertSql(
            """
DROP TABLE "Entity_NestedCollection";
""",
            //
            """
DROP TABLE "Entity_OwnedCollection_NestedCollection2";
""",
            //
            """
DROP TABLE "Entity_OwnedCollection";
""",
            //
            """
ALTER TABLE "Entity" RENAME COLUMN "OwnedReference_Date" TO "OwnedReference";
""",
            //
            """
ALTER TABLE "Entity" ADD "OwnedCollection" TEXT NULL;
""",
            //
            """
CREATE TABLE "ef_temp_Entity" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Entity" PRIMARY KEY AUTOINCREMENT,
    "Name" TEXT NULL,
    "OwnedCollection" TEXT NULL,
    "OwnedReference" TEXT NULL
);
""",
            //
            """
INSERT INTO "ef_temp_Entity" ("Id", "Name", "OwnedCollection", "OwnedReference")
SELECT "Id", "Name", "OwnedCollection", "OwnedReference"
FROM "Entity";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "Entity";
""",
            //
            """
ALTER TABLE "ef_temp_Entity" RENAME TO "Entity";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    public override async Task Convert_string_column_to_a_json_column_containing_reference()
    {
        await base.Convert_string_column_to_a_json_column_containing_reference();

        AssertSql();
    }

    public override async Task Convert_string_column_to_a_json_column_containing_required_reference()
    {
        await base.Convert_string_column_to_a_json_column_containing_required_reference();

        AssertSql(
            """
CREATE TABLE "ef_temp_Entity" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Entity" PRIMARY KEY AUTOINCREMENT,
    "Name" TEXT NOT NULL
);
""",
            //
            """
INSERT INTO "ef_temp_Entity" ("Id", "Name")
SELECT "Id", IFNULL("Name", '{}')
FROM "Entity";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "Entity";
""",
            //
            """
ALTER TABLE "ef_temp_Entity" RENAME TO "Entity";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    public override async Task Convert_string_column_to_a_json_column_containing_collection()
    {
        await base.Convert_string_column_to_a_json_column_containing_collection();

        AssertSql();
    }

    public override async Task Drop_column()
    {
        await base.Drop_column();

        AssertSql(
            """
CREATE TABLE "ef_temp_People" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_People" PRIMARY KEY AUTOINCREMENT
);
""",
            //
            """
INSERT INTO "ef_temp_People" ("Id")
SELECT "Id"
FROM "People";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "People";
""",
            //
            """
ALTER TABLE "ef_temp_People" RENAME TO "People";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    public override async Task Drop_column_primary_key()
    {
        await base.Drop_column_primary_key();

        AssertSql(
            """
CREATE TABLE "ef_temp_People" (
    "SomeColumn" INTEGER NOT NULL
);
""",
            //
            """
INSERT INTO "ef_temp_People" ("SomeColumn")
SELECT "SomeColumn"
FROM "People";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "People";
""",
            //
            """
ALTER TABLE "ef_temp_People" RENAME TO "People";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    public override async Task Drop_json_columns_from_existing_table()
    {
        await base.Drop_json_columns_from_existing_table();

        AssertSql(
            """
CREATE TABLE "ef_temp_Entity" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Entity" PRIMARY KEY AUTOINCREMENT,
    "Name" TEXT NULL
);
""",
            //
            """
INSERT INTO "ef_temp_Entity" ("Id", "Name")
SELECT "Id", "Name"
FROM "Entity";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "Entity";
""",
            //
            """
ALTER TABLE "ef_temp_Entity" RENAME TO "Entity";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    public override async Task Rename_column()
    {
        await base.Rename_column();

        AssertSql(
            """
ALTER TABLE "People" RENAME COLUMN "SomeColumn" TO "SomeOtherColumn";
""");
    }

    public override async Task Rename_json_column()
    {
        await base.Rename_json_column();

        AssertSql(
            """
ALTER TABLE "Entity" RENAME COLUMN "json_reference" TO "new_json_reference";
""",
            //
            """
ALTER TABLE "Entity" RENAME COLUMN "json_collection" TO "new_json_collection";
""");
    }

    public override async Task Create_index_with_filter()
    {
        await base.Create_index_with_filter();

        AssertSql(
            """
CREATE INDEX "IX_People_Name" ON "People" ("Name") WHERE "Name" IS NOT NULL;
""");
    }

    public override async Task Create_unique_index_with_filter()
    {
        await base.Create_unique_index_with_filter();

        AssertSql(
            """
CREATE UNIQUE INDEX "IX_People_Name" ON "People" ("Name") WHERE "Name" IS NOT NULL AND "Name" <> '';
""");
    }

    public override async Task Rename_index()
    {
        await base.Rename_index();

        AssertSql(
            """
DROP INDEX "Foo";
""",
            //
            """
CREATE INDEX "foo" ON "People" ("FirstName");
""");
    }

    public override async Task Add_primary_key_int()
    {
        await base.Add_primary_key_int();

        AssertSql(
            """
CREATE TABLE "ef_temp_People" (
    "SomeField" INTEGER NOT NULL CONSTRAINT "PK_People" PRIMARY KEY AUTOINCREMENT
);
""",
            //
            """
INSERT INTO "ef_temp_People" ("SomeField")
SELECT "SomeField"
FROM "People";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "People";
""",
            //
            """
ALTER TABLE "ef_temp_People" RENAME TO "People";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    public override async Task Add_primary_key_string()
    {
        await base.Add_primary_key_string();

        AssertSql(
            """
CREATE TABLE "ef_temp_People" (
    "SomeField" TEXT NOT NULL CONSTRAINT "PK_People" PRIMARY KEY
);
""",
            //
            """
INSERT INTO "ef_temp_People" ("SomeField")
SELECT "SomeField"
FROM "People";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "People";
""",
            //
            """
ALTER TABLE "ef_temp_People" RENAME TO "People";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    public override async Task Add_primary_key_with_name()
    {
        await base.Add_primary_key_with_name();

        AssertSql(
            """
CREATE TABLE "ef_temp_People" (
    "SomeField" TEXT NOT NULL CONSTRAINT "PK_Foo" PRIMARY KEY
);
""",
            //
            """
INSERT INTO "ef_temp_People" ("SomeField")
SELECT IFNULL("SomeField", '')
FROM "People";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "People";
""",
            //
            """
ALTER TABLE "ef_temp_People" RENAME TO "People";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    public override async Task Add_primary_key_composite_with_name()
    {
        await base.Add_primary_key_composite_with_name();

        AssertSql(
            """
CREATE TABLE "ef_temp_People" (
    "SomeField1" INTEGER NOT NULL,
    "SomeField2" INTEGER NOT NULL,
    CONSTRAINT "PK_Foo" PRIMARY KEY ("SomeField1", "SomeField2")
);
""",
            //
            """
INSERT INTO "ef_temp_People" ("SomeField1", "SomeField2")
SELECT "SomeField1", "SomeField2"
FROM "People";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "People";
""",
            //
            """
ALTER TABLE "ef_temp_People" RENAME TO "People";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    public override async Task Drop_primary_key_int()
    {
        await base.Drop_primary_key_int();

        AssertSql(
            """
CREATE TABLE "ef_temp_People" (
    "SomeField" INTEGER NOT NULL
);
""",
            //
            """
INSERT INTO "ef_temp_People" ("SomeField")
SELECT "SomeField"
FROM "People";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "People";
""",
            //
            """
ALTER TABLE "ef_temp_People" RENAME TO "People";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    public override async Task Drop_primary_key_string()
    {
        await base.Drop_primary_key_string();

        AssertSql(
            """
CREATE TABLE "ef_temp_People" (
    "SomeField" TEXT NOT NULL
);
""",
            //
            """
INSERT INTO "ef_temp_People" ("SomeField")
SELECT "SomeField"
FROM "People";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "People";
""",
            //
            """
ALTER TABLE "ef_temp_People" RENAME TO "People";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    public override async Task Add_foreign_key()
    {
        await base.Add_foreign_key();

        AssertSql(
            """
CREATE INDEX "IX_Orders_CustomerId" ON "Orders" ("CustomerId");
""",
            //
            """
CREATE TABLE "ef_temp_Orders" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Orders" PRIMARY KEY AUTOINCREMENT,
    "CustomerId" INTEGER NOT NULL,
    CONSTRAINT "FK_Orders_Customers_CustomerId" FOREIGN KEY ("CustomerId") REFERENCES "Customers" ("Id") ON DELETE CASCADE
);
""",
            //
            """
INSERT INTO "ef_temp_Orders" ("Id", "CustomerId")
SELECT "Id", "CustomerId"
FROM "Orders";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "Orders";
""",
            //
            """
ALTER TABLE "ef_temp_Orders" RENAME TO "Orders";
""",
            //
            """
PRAGMA foreign_keys = 1;
""",
            //
            """
CREATE INDEX "IX_Orders_CustomerId" ON "Orders" ("CustomerId");
""");
    }

    public override async Task Add_foreign_key_with_name()
    {
        await base.Add_foreign_key_with_name();

        AssertSql(
            """
CREATE INDEX "IX_Orders_CustomerId" ON "Orders" ("CustomerId");
""",
            //
            """
CREATE TABLE "ef_temp_Orders" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Orders" PRIMARY KEY AUTOINCREMENT,
    "CustomerId" INTEGER NOT NULL,
    CONSTRAINT "FK_Foo" FOREIGN KEY ("CustomerId") REFERENCES "Customers" ("Id") ON DELETE CASCADE
);
""",
            //
            """
INSERT INTO "ef_temp_Orders" ("Id", "CustomerId")
SELECT "Id", "CustomerId"
FROM "Orders";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "Orders";
""",
            //
            """
ALTER TABLE "ef_temp_Orders" RENAME TO "Orders";
""",
            //
            """
PRAGMA foreign_keys = 1;
""",
            //
            """
CREATE INDEX "IX_Orders_CustomerId" ON "Orders" ("CustomerId");
""");
    }

    public override async Task Drop_foreign_key()
    {
        await base.Drop_foreign_key();

        AssertSql(
            """
DROP INDEX "IX_Orders_CustomerId";
""",
            //
            """
CREATE TABLE "ef_temp_Orders" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Orders" PRIMARY KEY AUTOINCREMENT,
    "CustomerId" INTEGER NOT NULL
);
""",
            //
            """
INSERT INTO "ef_temp_Orders" ("Id", "CustomerId")
SELECT "Id", "CustomerId"
FROM "Orders";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "Orders";
""",
            //
            """
ALTER TABLE "ef_temp_Orders" RENAME TO "Orders";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    public override async Task Add_foreign_key_excluded_from_migrations()
    {
        await base.Add_foreign_key_excluded_from_migrations();

        AssertSql(
            """
CREATE INDEX "IX_Orders_CustomerId" ON "Orders" ("CustomerId");
""");
    }

    public override async Task Add_deferrable_foreign_key()
    {
        await base.Add_deferrable_foreign_key();

        AssertSql(
            """
CREATE INDEX "IX_Orders_CustomerId" ON "Orders" ("CustomerId");
""",
            //
            """
CREATE TABLE "ef_temp_Orders" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Orders" PRIMARY KEY AUTOINCREMENT,
    "CustomerId" INTEGER NOT NULL,
    CONSTRAINT "FK_Orders_Customers_CustomerId" FOREIGN KEY ("CustomerId") REFERENCES "Customers" ("Id") ON DELETE CASCADE DEFERRABLE INITIALLY DEFERRED
);
""",
            //
            """
INSERT INTO "ef_temp_Orders" ("Id", "CustomerId")
SELECT "Id", "CustomerId"
FROM "Orders";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "Orders";
""",
            //
            """
ALTER TABLE "ef_temp_Orders" RENAME TO "Orders";
""",
            //
            """
PRAGMA foreign_keys = 1;
""",
            //
            """
CREATE INDEX "IX_Orders_CustomerId" ON "Orders" ("CustomerId");
""");
    }

    public override async Task Add_unique_constraint()
    {
        await base.Add_unique_constraint();

        AssertSql(
            """
CREATE TABLE "ef_temp_People" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_People" PRIMARY KEY AUTOINCREMENT,
    "AlternateKeyColumn" INTEGER NOT NULL,
    CONSTRAINT "AK_People_AlternateKeyColumn" UNIQUE ("AlternateKeyColumn")
);
""",
            //
            """
INSERT INTO "ef_temp_People" ("Id", "AlternateKeyColumn")
SELECT "Id", "AlternateKeyColumn"
FROM "People";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "People";
""",
            //
            """
ALTER TABLE "ef_temp_People" RENAME TO "People";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    public override async Task Add_unique_constraint_composite_with_name()
    {
        await base.Add_unique_constraint_composite_with_name();

        AssertSql(
            """
CREATE TABLE "ef_temp_People" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_People" PRIMARY KEY AUTOINCREMENT,
    "AlternateKeyColumn1" INTEGER NOT NULL,
    "AlternateKeyColumn2" INTEGER NOT NULL,
    CONSTRAINT "AK_Foo" UNIQUE ("AlternateKeyColumn1", "AlternateKeyColumn2")
);
""",
            //
            """
INSERT INTO "ef_temp_People" ("Id", "AlternateKeyColumn1", "AlternateKeyColumn2")
SELECT "Id", "AlternateKeyColumn1", "AlternateKeyColumn2"
FROM "People";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "People";
""",
            //
            """
ALTER TABLE "ef_temp_People" RENAME TO "People";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    public override async Task Drop_unique_constraint()
    {
        await base.Drop_unique_constraint();

        AssertSql(
            """
CREATE TABLE "ef_temp_People" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_People" PRIMARY KEY AUTOINCREMENT,
    "AlternateKeyColumn" INTEGER NOT NULL
);
""",
            //
            """
INSERT INTO "ef_temp_People" ("Id", "AlternateKeyColumn")
SELECT "Id", "AlternateKeyColumn"
FROM "People";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "People";
""",
            //
            """
ALTER TABLE "ef_temp_People" RENAME TO "People";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    public override async Task Add_check_constraint_with_name()
    {
        await base.Add_check_constraint_with_name();

        AssertSql(
            """
CREATE TABLE "ef_temp_People" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_People" PRIMARY KEY AUTOINCREMENT,
    "DriverLicense" INTEGER NOT NULL,
    CONSTRAINT "CK_People_Foo" CHECK ("DriverLicense" > 0)
);
""",
            //
            """
INSERT INTO "ef_temp_People" ("Id", "DriverLicense")
SELECT "Id", "DriverLicense"
FROM "People";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "People";
""",
            //
            """
ALTER TABLE "ef_temp_People" RENAME TO "People";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    public override async Task Alter_check_constraint()
    {
        await base.Alter_check_constraint();

        AssertSql(
            """
CREATE TABLE "ef_temp_People" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_People" PRIMARY KEY AUTOINCREMENT,
    "DriverLicense" INTEGER NOT NULL,
    CONSTRAINT "CK_People_Foo" CHECK ("DriverLicense" > 1)
);
""",
            //
            """
INSERT INTO "ef_temp_People" ("Id", "DriverLicense")
SELECT "Id", "DriverLicense"
FROM "People";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "People";
""",
            //
            """
ALTER TABLE "ef_temp_People" RENAME TO "People";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    public override async Task Drop_check_constraint()
    {
        await base.Drop_check_constraint();

        AssertSql(
            """
CREATE TABLE "ef_temp_People" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_People" PRIMARY KEY AUTOINCREMENT,
    "DriverLicense" INTEGER NOT NULL
);
""",
            //
            """
INSERT INTO "ef_temp_People" ("Id", "DriverLicense")
SELECT "Id", "DriverLicense"
FROM "People";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "People";
""",
            //
            """
ALTER TABLE "ef_temp_People" RENAME TO "People";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    [Fact]
    public virtual async Task ValueGeneratedOnAdd_on_properties()
    {
        await Test(
            builder => { },
            builder => { },
            builder => builder.Entity(
                "Person", e =>
                {
                    e.Property<int>("Id").ValueGeneratedOnAdd();
                    e.Property<string>("Name");
                    e.Property<int>("Age").HasDefaultValue(18);
                    e.HasKey("Id");
                }),
            model =>
            {
                var personTable = Assert.Single(model.Tables);
                Assert.Equal(ValueGenerated.OnAdd, personTable.Columns.Single(c => c.Name == "Id").ValueGenerated);
                Assert.Null(personTable.Columns.Single(c => c.Name == "Age").ValueGenerated);
                Assert.NotNull(personTable.Columns.Single(c => c.Name == "Age").DefaultValueSql);
            });

        AssertSql(
            """
CREATE TABLE "Person" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Person" PRIMARY KEY AUTOINCREMENT,
    "Age" INTEGER NOT NULL DEFAULT 18,
    "Name" TEXT NULL
);
""");
    }

    public override async Task Create_table_with_complex_type_with_required_properties_on_derived_entity_in_TPH()
    {
        await base.Create_table_with_complex_type_with_required_properties_on_derived_entity_in_TPH();

        AssertSql(
            """
CREATE TABLE "Contacts" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Contacts" PRIMARY KEY AUTOINCREMENT,
    "Discriminator" TEXT NOT NULL,
    "Name" TEXT NULL,
    "Number" INTEGER NULL,
    "MyComplex_Prop" TEXT NULL,
    "MyComplex_Nested_Foo" INTEGER NULL,
    "MyComplex_Nested_Bar" TEXT NULL,
    "MyComplex_MyNestedComplex_Foo" INTEGER NULL,
    "MyComplex_MyNestedComplex_Bar" TEXT NULL,
    "NestedCollection" TEXT NULL
);
""");
    }

    public override async Task Create_tables_with_complex_properties_on_owned_types()
    {
        await base.Create_tables_with_complex_properties_on_owned_types();

        AssertSql(
            """
CREATE TABLE "Owner" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Owner" PRIMARY KEY AUTOINCREMENT,
    "Owned_Name" TEXT NULL,
    "Owned_Complex_Value" TEXT NULL,
    "Owned_Complex_Date" TEXT NULL,
    "Owned_Complex_Nested_Foo" INTEGER NULL,
    "Owned_Complex_Nested_Bar" TEXT NULL,
    "NestedCollection" TEXT NULL
);
""",
            //
            """
CREATE TABLE "OwnedItems" (
    "OwnerId" INTEGER NOT NULL,
    "Id" INTEGER NOT NULL,
    "Complex_Foo" INTEGER NULL,
    "Complex_Bar" TEXT NULL,
    CONSTRAINT "PK_OwnedItems" PRIMARY KEY ("OwnerId", "Id"),
    CONSTRAINT "FK_OwnedItems_Owner_OwnerId" FOREIGN KEY ("OwnerId") REFERENCES "Owner" ("Id") ON DELETE CASCADE
);
""");
    }

    public override async Task Create_table_with_optional_complex_type_with_required_properties()
    {
        await base.Create_table_with_optional_complex_type_with_required_properties();

        AssertSql(
            """
CREATE TABLE "Suppliers" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Suppliers" PRIMARY KEY AUTOINCREMENT,
    "Number" INTEGER NOT NULL,
    "MyComplex_Prop" TEXT NULL,
    "MyComplex_Nested_Foo" INTEGER NULL,
    "MyComplex_Nested_Bar" TEXT NULL,
    "MyComplex_MyNestedComplex_Foo" INTEGER NULL,
    "MyComplex_MyNestedComplex_Bar" TEXT NULL,
    "NestedCollection" TEXT NULL
);
""");
    }

    public override Task Create_sequence()
        => AssertNotSupportedAsync(base.Create_sequence, SqliteStrings.SequencesNotSupported);

    public override Task Create_sequence_long()
        => AssertNotSupportedAsync(base.Create_sequence_long, SqliteStrings.SequencesNotSupported);

    public override Task Create_sequence_short()
        => AssertNotSupportedAsync(base.Create_sequence_short, SqliteStrings.SequencesNotSupported);

    public override Task Create_sequence_all_settings()
        => AssertNotSupportedAsync(base.Create_sequence_all_settings, SqliteStrings.SequencesNotSupported);

    public override Task Alter_sequence_all_settings()
        => AssertNotSupportedAsync(base.Alter_sequence_all_settings, SqliteStrings.SequencesNotSupported);

    public override Task Alter_sequence_increment_by()
        => AssertNotSupportedAsync(base.Alter_sequence_increment_by, SqliteStrings.SequencesNotSupported);

    public override Task Alter_sequence_restart_with()
        => AssertNotSupportedAsync(base.Alter_sequence_restart_with, SqliteStrings.SequencesNotSupported);

    public override Task Drop_sequence()
        => AssertNotSupportedAsync(base.Drop_sequence, SqliteStrings.SequencesNotSupported);

    public override Task Rename_sequence()
        => AssertNotSupportedAsync(base.Rename_sequence, SqliteStrings.SequencesNotSupported);

    public override Task Move_sequence()
        => AssertNotSupportedAsync(base.Move_sequence, SqliteStrings.SequencesNotSupported);

    [Fact]
    public override async Task Add_required_primitve_collection_to_existing_table()
    {
        await base.Add_required_primitve_collection_to_existing_table();

        AssertSql(
            """
ALTER TABLE "Customers" ADD "Numbers" TEXT NOT NULL DEFAULT '[]';
""");
    }

    [Fact]
    public override async Task Add_required_primitve_collection_with_custom_default_value_to_existing_table()
    {
        await base.Add_required_primitve_collection_with_custom_default_value_to_existing_table();

        AssertSql(
            """
ALTER TABLE "Customers" ADD "Numbers" TEXT NOT NULL DEFAULT '[1,2,3]';
""");
    }

    [Fact]
    public override async Task Add_required_primitve_collection_with_custom_default_value_sql_to_existing_table()
    {
        await base.Add_required_primitve_collection_with_custom_default_value_sql_to_existing_table_core("'[3, 2, 1]'");

        AssertSql(
            """
ALTER TABLE "Customers" ADD "Numbers" TEXT NOT NULL DEFAULT ('[3, 2, 1]');
""");
    }

    [Fact(Skip = "issue #33038")]
    public override async Task Add_required_primitve_collection_with_custom_converter_to_existing_table()
    {
        await base.Add_required_primitve_collection_with_custom_converter_to_existing_table();

        AssertSql(
            """
ALTER TABLE [Customers] ADD [Numbers] nvarchar(max) NOT NULL DEFAULT N'nothing';
""");
    }

    [Fact]
    public override async Task Add_required_primitve_collection_with_custom_converter_and_custom_default_value_to_existing_table()
    {
        await base.Add_required_primitve_collection_with_custom_converter_and_custom_default_value_to_existing_table();

        AssertSql(
            """
ALTER TABLE "Customers" ADD "Numbers" TEXT NOT NULL DEFAULT 'some numbers';
""");
    }

    [Fact]
    public override async Task Add_required_primitive_collection_to_existing_table()
    {
        await base.Add_required_primitive_collection_to_existing_table();

        AssertSql(
            """
ALTER TABLE "Customers" ADD "Numbers" TEXT NOT NULL DEFAULT '[]';
""");
    }

    [Fact]
    public override async Task Add_required_primitive_collection_with_custom_default_value_to_existing_table()
    {
        await base.Add_required_primitive_collection_with_custom_default_value_to_existing_table();

        AssertSql(
            """
ALTER TABLE "Customers" ADD "Numbers" TEXT NOT NULL DEFAULT '[1,2,3]';
""");
    }

    [Fact]
    public override async Task Add_required_primitive_collection_with_custom_default_value_sql_to_existing_table()
    {
        await base.Add_required_primitive_collection_with_custom_default_value_sql_to_existing_table_core("'[3, 2, 1]'");

        AssertSql(
            """
ALTER TABLE "Customers" ADD "Numbers" TEXT NOT NULL DEFAULT ('[3, 2, 1]');
""");
    }

    [Fact(Skip = "issue #33038")]
    public override async Task Add_required_primitive_collection_with_custom_converter_to_existing_table()
    {
        await base.Add_required_primitive_collection_with_custom_converter_to_existing_table();

        AssertSql(
            """
ALTER TABLE [Customers] ADD [Numbers] nvarchar(max) NOT NULL DEFAULT N'nothing';
""");
    }

    [Fact]
    public override async Task Add_required_primitive_collection_with_custom_converter_and_custom_default_value_to_existing_table()
    {
        await base.Add_required_primitive_collection_with_custom_converter_and_custom_default_value_to_existing_table();

        AssertSql(
            """
ALTER TABLE "Customers" ADD "Numbers" TEXT NOT NULL DEFAULT 'some numbers';
""");
    }

    [Fact]
    public override async Task Add_optional_primitive_collection_to_existing_table()
    {
        await base.Add_optional_primitive_collection_to_existing_table();

        AssertSql(
            """
ALTER TABLE "Customers" ADD "Numbers" TEXT NULL;
""");
    }

    [Fact]
    public override async Task Create_table_with_required_primitive_collection()
    {
        await base.Create_table_with_required_primitive_collection();

        AssertSql(
            """
CREATE TABLE "Customers" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Customers" PRIMARY KEY AUTOINCREMENT,
    "Name" TEXT NULL,
    "Numbers" TEXT NOT NULL
);
""");
    }

    [Fact]
    public override async Task Create_table_with_optional_primitive_collection()
    {
        await base.Create_table_with_optional_primitive_collection();

        AssertSql(
            """
CREATE TABLE "Customers" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Customers" PRIMARY KEY AUTOINCREMENT,
    "Name" TEXT NULL,
    "Numbers" TEXT NULL
);
""");
    }

    // SQLite does not support schemas
    protected override bool AssertSchemaNames
        => false;

    // Reverse-engineering of comments isn't supported in Sqlite
    protected override bool AssertComments
        => false;

    // Reverse engineering of computed columns isn't fully supported on SQLite
    protected override bool AssertComputedColumns
        => false;

    // Our current version Sqlite doesn't seem to support scaffolding collations
    protected override bool AssertCollations
        => false;

    // Reverse engineering of constraint names isn't supported in SQLite
    protected override bool AssertConstraintNames
        => false;

    protected override string NonDefaultCollation
        => "NOCASE";

    [Fact]
    public virtual async Task Replace_string_primary_key_with_autoincrement_identity()
    {
        await Test(
            builder => builder.Entity(
                "Person", e =>
                {
                    e.Property<string>("Ssn");
                    e.HasKey("Ssn");
                }),
            builder => { },
            builder => builder.Entity(
                "Person", e =>
                {
                    e.Property<int>("Id").ValueGeneratedOnAdd();
                    e.Property<string>("Ssn");
                    e.HasKey("Id");
                    e.HasIndex("Ssn").IsUnique();
                }),
            model =>
            {
                var table = Assert.Single(model.Tables);
                Assert.Equal("Person", table.Name);
                Assert.Equal(2, table.Columns.Count());

                var idColumn = Assert.Single(table.Columns, c => c.Name == "Id");
                Assert.False(idColumn.IsNullable);
            });

        // Expectation: the INSERT should NOT include the Id column because it's AUTOINCREMENT
        AssertSql(
            """
ALTER TABLE "Person" ADD "Id" INTEGER NOT NULL DEFAULT 0;
""",
            //
            """
CREATE UNIQUE INDEX "IX_Person_Ssn" ON "Person" ("Ssn");
""",
            //
            """
CREATE TABLE "ef_temp_Person" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Person" PRIMARY KEY AUTOINCREMENT,
    "Ssn" TEXT NULL
);
""",
            //
            """
INSERT INTO "ef_temp_Person" ("Ssn")
SELECT "Ssn"
FROM "Person";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "Person";
""",
            //
            """
ALTER TABLE "ef_temp_Person" RENAME TO "Person";
""",
            //
            """
PRAGMA foreign_keys = 1;
""",
            //
            """
CREATE UNIQUE INDEX "IX_Person_Ssn" ON "Person" ("Ssn");
""");
    }

    [Fact]
    public virtual async Task Create_table_with_autoincrement_and_value_converter()
    {
        await Test(
            builder => { },
            builder => builder.Entity<ProductWithStrongId>(x =>
            {
                x.Property(e => e.Id).HasConversion(
                    v => v.Value,
                    v => new ProductId(v)).UseAutoincrement();
                x.HasKey(e => e.Id);
                x.Property(e => e.Name);
            }),
            model =>
            {
                var table = Assert.Single(model.Tables);
                Assert.Equal("ProductWithStrongId", table.Name);
                Assert.Equal(2, table.Columns.Count());

                var idColumn = Assert.Single(table.Columns, c => c.Name == "Id");
                Assert.False(idColumn.IsNullable);
            });

        AssertSql(
            """
CREATE TABLE "ProductWithStrongId" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_ProductWithStrongId" PRIMARY KEY AUTOINCREMENT,
    "Name" TEXT NULL
);
""");
    }

    [Fact]
    public virtual async Task Create_table_with_autoincrement_and_value_converter_by_convention()
    {
        await Test(
            builder => { },
            builder => builder.Entity<ProductWithStrongId>(x =>
            {
                x.Property(e => e.Id).HasConversion(
                    v => v.Value,
                    v => new ProductId(v));
                x.HasKey(e => e.Id);
                x.Property(e => e.Name);
            }),
            model =>
            {
                var table = Assert.Single(model.Tables);
                Assert.Equal("ProductWithStrongId", table.Name);
                Assert.Equal(2, table.Columns.Count());

                var idColumn = Assert.Single(table.Columns, c => c.Name == "Id");
                Assert.False(idColumn.IsNullable);
            });

        AssertSql(
            """
CREATE TABLE "ProductWithStrongId" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_ProductWithStrongId" PRIMARY KEY,
    "Name" TEXT NULL
);
""");
    }

    [Fact]
    public virtual async Task Create_table_with_composite_primary_key_ignores_autoincrement()
    {
        await Test(
            builder => { },
            builder => builder.Entity(
                "CompositeEntity",
                x =>
                {
                    x.Property<int>("Id1").UseAutoincrement();
                    x.Property<int>("Id2");
                    x.HasKey("Id1", "Id2");
                }),
            model =>
            {
                var table = Assert.Single(model.Tables);
                Assert.Equal("CompositeEntity", table.Name);
                Assert.Equal(2, table.Columns.Count());

                var id1Column = Assert.Single(table.Columns, c => c.Name == "Id1");
                Assert.False(id1Column.IsNullable);
                var id2Column = Assert.Single(table.Columns, c => c.Name == "Id2");
                Assert.False(id2Column.IsNullable);
            });

        AssertSql(
            """
CREATE TABLE "CompositeEntity" (
    "Id1" INTEGER NOT NULL,
    "Id2" INTEGER NOT NULL,
    CONSTRAINT "PK_CompositeEntity" PRIMARY KEY ("Id1", "Id2")
);
""");
    }

    [Fact]
    public virtual async Task Alter_column_remove_autoincrement()
    {
        await Test(
            builder => builder.Entity(
                "Product",
                x =>
                {
                    x.Property<int>("Id").UseAutoincrement();
                    x.HasKey("Id");
                    x.Property<string>("Name");
                }),
            builder => builder.Entity(
                "Product",
                x =>
                {
                    x.Property<int>("Id").ValueGeneratedNever();
                    x.HasKey("Id");
                    x.Property<string>("Name");
                }),
            model =>
            {
                var table = Assert.Single(model.Tables);
                Assert.Equal("Product", table.Name);
                Assert.Equal(2, table.Columns.Count());

                var idColumn = Assert.Single(table.Columns, c => c.Name == "Id");
                Assert.False(idColumn.IsNullable);
            });

        AssertSql(
            """
CREATE TABLE "ef_temp_Product" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Product" PRIMARY KEY,
    "Name" TEXT NULL
);
""",
            //
            """
INSERT INTO "ef_temp_Product" ("Id", "Name")
SELECT "Id", "Name"
FROM "Product";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "Product";
""",
            //
            """
ALTER TABLE "ef_temp_Product" RENAME TO "Product";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    [Fact]
    public virtual async Task Rename_column_to_name_of_dropped_column_in_other_case()
    {
        var sourceModel = BuildModel(
            builder => builder.Entity(
                "Rows",
                e =>
                {
                    e.Property<int>("Id");
                    e.Property<string>("Old");
                    e.Property<string>("Payload");
                    e.HasData(
                        new
                        {
                            Id = 1,
                            Old = "Old value",
                            Payload = "Payload value"
                        });
                }));

        var targetModel = BuildModel(
            builder => builder.Entity(
                "Rows",
                e =>
                {
                    e.Property<int>("Id");
                    e.Property<string>("Old").HasColumnName("payload");
                }));

        await Test(
            sourceModel,
            targetModel,
            [
                new DropColumnOperation { Table = "Rows", Name = "Payload" },
                new RenameColumnOperation
                {
                    Table = "Rows",
                    Name = "Old",
                    NewName = "payload"
                }
            ],
            model =>
            {
                var table = Assert.Single(model.Tables);
                Assert.Equal("Rows", table.Name);
                Assert.Collection(
                    table.Columns,
                    c => Assert.Equal("Id", c.Name),
                    c => Assert.Equal("payload", c.Name));

                Assert.Equal(["Old value"], QuerySingleRow("""SELECT "payload" FROM "Rows" WHERE "Id" = 1;"""));
            });

        AssertSql(
            """
CREATE TABLE "ef_temp_Rows" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Rows" PRIMARY KEY AUTOINCREMENT,
    "payload" TEXT NULL
);
""",
            //
            """
INSERT INTO "ef_temp_Rows" ("Id", "payload")
SELECT "Id", "Old"
FROM "Rows";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "Rows";
""",
            //
            """
ALTER TABLE "ef_temp_Rows" RENAME TO "Rows";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    [Fact]
    public virtual async Task Rename_column_to_name_of_dropped_column_keeps_column_whose_name_differs_by_non_ascii_case()
    {
        // SQLite folds only ASCII letters when comparing identifiers, so "Ä" and "ä" are distinct columns
        await Test(
            BuildModel(BuildNonAsciiCaseVariantsModel),
            BuildModel(
                builder => builder.Entity(
                    "Rows",
                    e =>
                    {
                        e.Property<int>("Id");
                        e.Property<string>("Old").HasColumnName("Ä");
                        e.Property<string>("Lower").HasColumnName("ä");
                    })),
            [
                new DropColumnOperation { Table = "Rows", Name = "Ä" },
                new RenameColumnOperation
                {
                    Table = "Rows",
                    Name = "Old",
                    NewName = "Ä"
                }
            ],
            model =>
            {
                var table = Assert.Single(model.Tables);
                Assert.Equal(["Id", "Ä", "ä"], table.Columns.Select(c => c.Name).Order(StringComparer.Ordinal));
                Assert.Equal(
                    ["Old value", "Retained value"],
                    QuerySingleRow("""SELECT "Ä", "ä" FROM "Rows" WHERE "Id" = 1;"""));
            });

        AssertSql(
            """
CREATE TABLE "ef_temp_Rows" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Rows" PRIMARY KEY AUTOINCREMENT,
    "Ä" TEXT NULL,
    "ä" TEXT NULL
);
""",
            //
            """
INSERT INTO "ef_temp_Rows" ("Id", "Ä", "ä")
SELECT "Id", "Old", "ä"
FROM "Rows";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "Rows";
""",
            //
            """
ALTER TABLE "ef_temp_Rows" RENAME TO "Rows";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    [Fact]
    public virtual async Task Add_column_with_name_of_dropped_column_keeps_column_whose_name_differs_by_non_ascii_case()
    {
        // SQLite folds only ASCII letters when comparing identifiers, so "Ä" and "ä" are distinct columns
        await Test(
            BuildModel(BuildNonAsciiCaseVariantsModel),
            BuildModel(
                builder => builder.Entity(
                    "Rows",
                    e =>
                    {
                        e.Property<int>("Id");
                        e.Property<string>("Old");
                        e.Property<string>("New").HasColumnName("Ä");
                        e.Property<string>("Lower").HasColumnName("ä");
                    })),
            [
                new DropColumnOperation { Table = "Rows", Name = "Ä" },
                new AddColumnOperation
                {
                    Table = "Rows",
                    Name = "Ä",
                    ClrType = typeof(string),
                    ColumnType = "TEXT",
                    IsNullable = true
                }
            ],
            model =>
            {
                var table = Assert.Single(model.Tables);
                Assert.Equal(["Id", "Old", "Ä", "ä"], table.Columns.Select(c => c.Name).Order(StringComparer.Ordinal));
                Assert.Equal(
                    [DBNull.Value, "Retained value", "Old value"],
                    QuerySingleRow("""SELECT "Ä", "ä", "Old" FROM "Rows" WHERE "Id" = 1;"""));
            });

        AssertSql(
            """
CREATE TABLE "ef_temp_Rows" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Rows" PRIMARY KEY AUTOINCREMENT,
    "Old" TEXT NULL,
    "Ä" TEXT NULL,
    "ä" TEXT NULL
);
""",
            //
            """
INSERT INTO "ef_temp_Rows" ("Id", "Old", "ä")
SELECT "Id", "Old", "ä"
FROM "Rows";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "Rows";
""",
            //
            """
ALTER TABLE "ef_temp_Rows" RENAME TO "Rows";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    [Fact]
    public virtual async Task Create_unique_index_on_deferred_renamed_column_referenced_in_other_case()
    {
        await Test(
            BuildModel(
                builder => builder.Entity(
                    "Rows",
                    e =>
                    {
                        e.Property<int>("Id");
                        e.Property<string>("Old");
                        e.Property<string>("Payload");
                        e.HasData(
                            new
                            {
                                Id = 1,
                                Old = "First",
                                Payload = "Duplicate"
                            },
                            new
                            {
                                Id = 2,
                                Old = "Second",
                                Payload = "Duplicate"
                            });
                    })),
            BuildModel(
                builder => builder.Entity(
                    "Rows",
                    e =>
                    {
                        e.Property<int>("Id");
                        e.Property<string>("Old").HasColumnName("Payload");
                        e.HasIndex("Old").IsUnique();
                    })),
            [
                new DropColumnOperation { Table = "Rows", Name = "Payload" },
                new RenameColumnOperation
                {
                    Table = "Rows",
                    Name = "Old",
                    NewName = "Payload"
                },
                new CreateIndexOperation
                {
                    Table = "Rows",
                    Name = "IX_Rows_Payload",
                    Columns = ["PAYLOAD"],
                    IsUnique = true
                }
            ],
            model =>
            {
                var table = Assert.Single(model.Tables);
                Assert.Equal(["Id", "Payload"], table.Columns.Select(c => c.Name));
                var index = Assert.Single(table.Indexes);
                Assert.True(index.IsUnique);
                Assert.Equal("Payload", Assert.Single(index.Columns).Name);
                Assert.Equal(["First"], QuerySingleRow("""SELECT "Payload" FROM "Rows" WHERE "Id" = 1;"""));
                Assert.Equal(["Second"], QuerySingleRow("""SELECT "Payload" FROM "Rows" WHERE "Id" = 2;"""));
            });

        AssertSql(
            """
CREATE TABLE "ef_temp_Rows" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Rows" PRIMARY KEY AUTOINCREMENT,
    "Payload" TEXT NULL
);
""",
            //
            """
CREATE UNIQUE INDEX "IX_Rows_Payload" ON "ef_temp_Rows" ("Payload");
""",
            //
            """
INSERT INTO "ef_temp_Rows" ("Id", "Payload")
SELECT "Id", "Old"
FROM "Rows";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "Rows";
""",
            //
            """
ALTER TABLE "ef_temp_Rows" RENAME TO "Rows";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    [Theory]
    [InlineData("Payload")]
    [InlineData("payload")]
    public virtual async Task Rename_column_again_after_renaming_it_to_name_of_dropped_column(string intermediateName)
    {
        var migrationBuilder = new MigrationBuilder(ActiveProvider);
        migrationBuilder.DropColumn(name: "Payload", table: "Rows");
        migrationBuilder.RenameColumn(name: "Old", table: "Rows", newName: intermediateName);
        migrationBuilder.RenameColumn(name: intermediateName, table: "Rows", newName: "Final");

        await Test(
            BuildModel(
                builder => builder.Entity(
                    "Rows",
                    e =>
                    {
                        e.Property<int>("Id");
                        e.Property<string>("Old");
                        e.Property<string>("Payload");
                        e.HasData(
                            new
                            {
                                Id = 1,
                                Old = "Old value",
                                Payload = "Dropped value"
                            });
                    })),
            BuildModel(
                builder => builder.Entity(
                    "Rows",
                    e =>
                    {
                        e.Property<int>("Id");
                        e.Property<string>("Final");
                    })),
            migrationBuilder.Operations,
            model =>
            {
                var table = Assert.Single(model.Tables);
                Assert.Equal(["Id", "Final"], table.Columns.Select(c => c.Name));
                Assert.Equal(["Old value"], QuerySingleRow("""SELECT "Final" FROM "Rows" WHERE "Id" = 1;"""));
            });

        AssertSql(
            """
CREATE TABLE "ef_temp_Rows" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Rows" PRIMARY KEY AUTOINCREMENT,
    "Final" TEXT NULL
);
""",
            //
            """
INSERT INTO "ef_temp_Rows" ("Id", "Final")
SELECT "Id", "Old"
FROM "Rows";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "Rows";
""",
            //
            """
ALTER TABLE "ef_temp_Rows" RENAME TO "Rows";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    [Theory]
    [InlineData("Payload")]
    [InlineData("payload")]
    public virtual async Task Alter_and_rename_column_then_add_column_with_old_name(string addedName)
    {
        var migrationBuilder = new MigrationBuilder(ActiveProvider);
        migrationBuilder.AlterColumn<string>(
            name: "Payload",
            table: "Rows",
            nullable: false,
            defaultValue: "Backfill",
            oldClrType: typeof(string),
            oldNullable: true);
        migrationBuilder.RenameColumn(name: "Payload", table: "Rows", newName: "Archived");
        migrationBuilder.AddColumn<string>(name: addedName, table: "Rows", nullable: true);

        await Test(
            BuildModel(
                builder => builder.Entity(
                    "Rows",
                    e =>
                    {
                        e.Property<int>("Id");
                        e.Property<string>("Payload");
                        e.HasData(
                            new { Id = 1, Payload = "Kept value" },
                            new { Id = 2, Payload = (string?)null });
                    })),
            BuildModel(
                builder => builder.Entity(
                    "Rows",
                    e =>
                    {
                        e.Property<int>("Id");
                        e.Property<string>("Archived").IsRequired().HasDefaultValue("Backfill");
                        e.Property<string>("New").HasColumnName(addedName);
                    })),
            migrationBuilder.Operations,
            model =>
            {
                var table = Assert.Single(model.Tables);
                Assert.Equal(["Id", "Archived", addedName], table.Columns.Select(c => c.Name));
                Assert.Equal(
                    ["Kept value", DBNull.Value],
                    QuerySingleRow($"""SELECT "Archived", "{addedName}" FROM "Rows" WHERE "Id" = 1;"""));
                Assert.Equal(
                    ["Backfill", DBNull.Value],
                    QuerySingleRow($"""SELECT "Archived", "{addedName}" FROM "Rows" WHERE "Id" = 2;"""));
            });

        AssertSql(
            $$"""
ALTER TABLE "Rows" RENAME COLUMN "Payload" TO "Archived";
""",
            //
            $$"""
ALTER TABLE "Rows" ADD "{{addedName}}" TEXT NULL;
""",
            //
            $$"""
CREATE TABLE "ef_temp_Rows" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Rows" PRIMARY KEY AUTOINCREMENT,
    "Archived" TEXT NOT NULL DEFAULT 'Backfill',
    "{{addedName}}" TEXT NULL
);
""",
            //
            $$"""
INSERT INTO "ef_temp_Rows" ("Id", "Archived", "{{addedName}}")
SELECT "Id", IFNULL("Archived", 'Backfill'), "{{addedName}}"
FROM "Rows";
""",
            //
            $$"""
PRAGMA foreign_keys = 0;
""",
            //
            $$"""
DROP TABLE "Rows";
""",
            //
            $$"""
ALTER TABLE "ef_temp_Rows" RENAME TO "Rows";
""",
            //
            $$"""
PRAGMA foreign_keys = 1;
""");
    }

    [Theory]
    [InlineData("Payload")]
    [InlineData("payload")]
    public virtual async Task Alter_column_twice(string secondName)
    {
        var migrationBuilder = new MigrationBuilder(ActiveProvider);
        migrationBuilder.AlterColumn<string>(
            name: "Payload",
            table: "Rows",
            type: "VARCHAR(32)",
            nullable: true,
            oldClrType: typeof(string),
            oldType: "VARCHAR(16)",
            oldNullable: true);
        migrationBuilder.AlterColumn<string>(
            name: secondName,
            table: "Rows",
            type: "VARCHAR(64)",
            nullable: true,
            oldClrType: typeof(string),
            oldType: "VARCHAR(32)",
            oldNullable: true);

        await Test(
            BuildModel(
                builder => builder.Entity(
                    "Rows",
                    e =>
                    {
                        e.Property<int>("Id");
                        e.Property<string>("Payload").HasColumnType("VARCHAR(16)");
                        e.HasData(new { Id = 1, Payload = "Kept value" });
                    })),
            BuildModel(
                builder => builder.Entity(
                    "Rows",
                    e =>
                    {
                        e.Property<int>("Id");
                        e.Property<string>("Payload").HasColumnType("VARCHAR(64)");
                    })),
            migrationBuilder.Operations,
            model =>
            {
                var table = Assert.Single(model.Tables);
                Assert.Equal("VARCHAR(64)", Assert.Single(table.Columns, c => c.Name == "Payload").StoreType);
                Assert.Equal(["Kept value"], QuerySingleRow("""SELECT "Payload" FROM "Rows" WHERE "Id" = 1;"""));
            });

        AssertSql(
            """
CREATE TABLE "ef_temp_Rows" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Rows" PRIMARY KEY AUTOINCREMENT,
    "Payload" VARCHAR(64) NULL
);
""",
            //
            """
INSERT INTO "ef_temp_Rows" ("Id", "Payload")
SELECT "Id", "Payload"
FROM "Rows";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "Rows";
""",
            //
            """
ALTER TABLE "ef_temp_Rows" RENAME TO "Rows";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    [Theory]
    [InlineData("Payload")]
    [InlineData("payload")]
    public virtual async Task Rename_column_to_name_of_altered_and_dropped_column(string newName)
    {
        var migrationBuilder = new MigrationBuilder(ActiveProvider);
        migrationBuilder.AlterColumn<string>(
            name: "Payload",
            table: "Rows",
            nullable: false,
            defaultValue: "Backfill",
            oldClrType: typeof(string),
            oldNullable: true);
        migrationBuilder.DropColumn(name: "Payload", table: "Rows");
        migrationBuilder.RenameColumn(name: "Old", table: "Rows", newName: newName);

        await Test(
            BuildModel(
                builder => builder.Entity(
                    "Rows",
                    e =>
                    {
                        e.Property<int>("Id");
                        e.Property<string>("Old");
                        e.Property<string>("Payload");
                        e.HasData(
                            new
                            {
                                Id = 1,
                                Old = (string?)null,
                                Payload = (string?)null
                            });
                    })),
            BuildModel(
                builder => builder.Entity(
                    "Rows",
                    e =>
                    {
                        e.Property<int>("Id");
                        e.Property<string>("Old").HasColumnName(newName);
                    })),
            migrationBuilder.Operations,
            model =>
            {
                var table = Assert.Single(model.Tables);
                Assert.Equal(["Id", newName], table.Columns.Select(c => c.Name));
                Assert.Equal([DBNull.Value], QuerySingleRow($"""SELECT "{newName}" FROM "Rows" WHERE "Id" = 1;"""));
            });

        AssertSql(
            $$"""
CREATE TABLE "ef_temp_Rows" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Rows" PRIMARY KEY AUTOINCREMENT,
    "{{newName}}" TEXT NULL
);
""",
            //
            $$"""
INSERT INTO "ef_temp_Rows" ("Id", "{{newName}}")
SELECT "Id", "Old"
FROM "Rows";
""",
            //
            $$"""
PRAGMA foreign_keys = 0;
""",
            //
            $$"""
DROP TABLE "Rows";
""",
            //
            $$"""
ALTER TABLE "ef_temp_Rows" RENAME TO "Rows";
""",
            //
            $$"""
PRAGMA foreign_keys = 1;
""");
    }

    [Theory]
    [InlineData("Payload")]
    [InlineData("payload")]
    public virtual async Task Rename_column_after_adding_it_with_name_of_dropped_column(string addedName)
    {
        var migrationBuilder = new MigrationBuilder(ActiveProvider);
        migrationBuilder.DropColumn(name: "Payload", table: "Rows");
        migrationBuilder.AddColumn<string>(name: addedName, table: "Rows", nullable: true);
        migrationBuilder.RenameColumn(name: addedName, table: "Rows", newName: "New");

        await Test(
            BuildModel(
                builder => builder.Entity(
                    "Rows",
                    e =>
                    {
                        e.Property<int>("Id");
                        e.Property<string>("Payload");
                        e.HasData(new { Id = 1, Payload = "Dropped value" });
                    })),
            BuildModel(
                builder => builder.Entity(
                    "Rows",
                    e =>
                    {
                        e.Property<int>("Id");
                        e.Property<string>("New");
                    })),
            migrationBuilder.Operations,
            model =>
            {
                var table = Assert.Single(model.Tables);
                Assert.Equal(["Id", "New"], table.Columns.Select(c => c.Name));
                Assert.Equal([DBNull.Value], QuerySingleRow("""SELECT "New" FROM "Rows" WHERE "Id" = 1;"""));
            });

        AssertSql(
            """
CREATE TABLE "ef_temp_Rows" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Rows" PRIMARY KEY AUTOINCREMENT,
    "New" TEXT NULL
);
""",
            //
            """
INSERT INTO "ef_temp_Rows" ("Id")
SELECT "Id"
FROM "Rows";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "Rows";
""",
            //
            """
ALTER TABLE "ef_temp_Rows" RENAME TO "Rows";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    [Theory]
    [InlineData("Payload")]
    [InlineData("payload")]
    public virtual async Task Rename_column_to_name_of_dropped_column_that_was_added_in_rebuild(string addedName)
    {
        var migrationBuilder = new MigrationBuilder(ActiveProvider);
        migrationBuilder.DropColumn(name: "Payload", table: "Rows");
        migrationBuilder.AddColumn<string>(name: addedName, table: "Rows", nullable: true);
        migrationBuilder.RenameColumn(name: addedName, table: "Rows", newName: "Final");
        migrationBuilder.DropColumn(name: "Final", table: "Rows");
        migrationBuilder.RenameColumn(name: "Keep", table: "Rows", newName: "Final");

        await Test(
            BuildModel(BuildKeepAndPayloadModel),
            BuildModel(
                builder => builder.Entity(
                    "Rows",
                    e =>
                    {
                        e.Property<int>("Id");
                        e.Property<string>("Final");
                    })),
            migrationBuilder.Operations,
            model =>
            {
                var table = Assert.Single(model.Tables);
                Assert.Equal(["Id", "Final"], table.Columns.Select(c => c.Name));
                Assert.Equal(["Kept value"], QuerySingleRow("""SELECT "Final" FROM "Rows" WHERE "Id" = 1;"""));
            });

        AssertSql(
            """
CREATE TABLE "ef_temp_Rows" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Rows" PRIMARY KEY AUTOINCREMENT,
    "Final" TEXT NULL
);
""",
            //
            """
INSERT INTO "ef_temp_Rows" ("Id", "Final")
SELECT "Id", "Keep"
FROM "Rows";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "Rows";
""",
            //
            """
ALTER TABLE "ef_temp_Rows" RENAME TO "Rows";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    [Theory]
    [InlineData("Payload")]
    [InlineData("payload")]
    public virtual async Task Add_and_rename_column_with_name_of_dropped_column_that_was_renamed_in_rebuild(string name)
    {
        var migrationBuilder = new MigrationBuilder(ActiveProvider);
        migrationBuilder.DropColumn(name: "Payload", table: "Rows");
        migrationBuilder.RenameColumn(name: "Keep", table: "Rows", newName: name);
        migrationBuilder.DropColumn(name: name, table: "Rows");
        migrationBuilder.AddColumn<string>(name: name, table: "Rows", nullable: true);
        migrationBuilder.RenameColumn(name: name, table: "Rows", newName: "Final");

        await Test(
            BuildModel(BuildKeepAndPayloadModel),
            BuildModel(
                builder => builder.Entity(
                    "Rows",
                    e =>
                    {
                        e.Property<int>("Id");
                        e.Property<string>("Final");
                    })),
            migrationBuilder.Operations,
            model =>
            {
                var table = Assert.Single(model.Tables);
                Assert.Equal(["Id", "Final"], table.Columns.Select(c => c.Name));
                Assert.Equal([DBNull.Value], QuerySingleRow("""SELECT "Final" FROM "Rows" WHERE "Id" = 1;"""));
            });

        AssertSql(
            """
CREATE TABLE "ef_temp_Rows" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Rows" PRIMARY KEY AUTOINCREMENT,
    "Final" TEXT NULL
);
""",
            //
            """
INSERT INTO "ef_temp_Rows" ("Id")
SELECT "Id"
FROM "Rows";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "Rows";
""",
            //
            """
ALTER TABLE "ef_temp_Rows" RENAME TO "Rows";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    [Theory]
    [InlineData("Payload")]
    [InlineData("PAYLOAD")]
    public virtual async Task Drop_index_created_on_column_renamed_in_rebuild(string indexColumn)
    {
        var migrationBuilder = new MigrationBuilder(ActiveProvider);
        migrationBuilder.DropColumn(name: "Payload", table: "Rows");
        migrationBuilder.RenameColumn(name: "Keep", table: "Rows", newName: "Payload");
        migrationBuilder.CreateIndex(name: "IX_Rows_Payload", table: "Rows", column: indexColumn);
        migrationBuilder.DropIndex(name: "IX_Rows_Payload", table: "Rows");

        await Test(
            BuildModel(BuildKeepAndPayloadModel),
            BuildModel(
                builder => builder.Entity(
                    "Rows",
                    e =>
                    {
                        e.Property<int>("Id");
                        e.Property<string>("Keep").HasColumnName("Payload");
                    })),
            migrationBuilder.Operations,
            model =>
            {
                var table = Assert.Single(model.Tables);
                Assert.Equal(["Id", "Payload"], table.Columns.Select(c => c.Name));
                Assert.Empty(table.Indexes);
                Assert.Equal(["Kept value"], QuerySingleRow("""SELECT "Payload" FROM "Rows" WHERE "Id" = 1;"""));
            });

        AssertSql(
            """
CREATE TABLE "ef_temp_Rows" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Rows" PRIMARY KEY AUTOINCREMENT,
    "Payload" TEXT NULL
);
""",
            //
            """
INSERT INTO "ef_temp_Rows" ("Id", "Payload")
SELECT "Id", "Keep"
FROM "Rows";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "Rows";
""",
            //
            """
ALTER TABLE "ef_temp_Rows" RENAME TO "Rows";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    [Theory]
    [InlineData("Payload")]
    [InlineData("PAYLOAD")]
    public virtual async Task Rename_index_created_on_column_renamed_in_rebuild(string indexColumn)
    {
        var migrationBuilder = new MigrationBuilder(ActiveProvider);
        migrationBuilder.DropColumn(name: "Payload", table: "Rows");
        migrationBuilder.RenameColumn(name: "Keep", table: "Rows", newName: "Payload");
        migrationBuilder.CreateIndex(name: "IX_Rows_Old", table: "Rows", column: indexColumn);
        migrationBuilder.RenameIndex(name: "IX_Rows_Old", table: "Rows", newName: "IX_Rows_Payload");

        await Test(
            BuildModel(BuildKeepAndPayloadModel),
            BuildModel(
                builder => builder.Entity(
                    "Rows",
                    e =>
                    {
                        e.Property<int>("Id");
                        e.Property<string>("Keep").HasColumnName("Payload");
                        e.HasIndex("Keep").HasDatabaseName("IX_Rows_Payload");
                    })),
            migrationBuilder.Operations,
            model =>
            {
                var table = Assert.Single(model.Tables);
                Assert.Equal(["Id", "Payload"], table.Columns.Select(c => c.Name));
                var index = Assert.Single(table.Indexes);
                Assert.Equal("IX_Rows_Payload", index.Name);
                Assert.Equal("Payload", Assert.Single(index.Columns).Name);
                Assert.Equal(["Kept value"], QuerySingleRow("""SELECT "Payload" FROM "Rows" WHERE "Id" = 1;"""));
            });

        AssertSql(
            """
CREATE TABLE "ef_temp_Rows" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Rows" PRIMARY KEY AUTOINCREMENT,
    "Payload" TEXT NULL
);
""",
            //
            """
INSERT INTO "ef_temp_Rows" ("Id", "Payload")
SELECT "Id", "Keep"
FROM "Rows";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "Rows";
""",
            //
            """
ALTER TABLE "ef_temp_Rows" RENAME TO "Rows";
""",
            //
            """
PRAGMA foreign_keys = 1;
""",
            //
            """
CREATE INDEX "IX_Rows_Payload" ON "Rows" ("Payload");
""");
    }

    [Theory]
    [InlineData("Payload")]
    [InlineData("payload")]
    public virtual async Task Alter_column_added_in_rebuild_to_required(string addedName)
    {
        var migrationBuilder = new MigrationBuilder(ActiveProvider);
        migrationBuilder.DropColumn(name: "Payload", table: "Rows");
        migrationBuilder.AddColumn<string>(name: addedName, table: "Rows", nullable: true);
        migrationBuilder.RenameColumn(name: addedName, table: "Rows", newName: "Final");
        migrationBuilder.AlterColumn<string>(
            name: "Final",
            table: "Rows",
            nullable: false,
            defaultValue: "Backfill",
            oldClrType: typeof(string),
            oldNullable: true);

        await Test(
            BuildModel(BuildKeepAndPayloadModel),
            BuildModel(
                builder => builder.Entity(
                    "Rows",
                    e =>
                    {
                        e.Property<int>("Id");
                        e.Property<string>("Keep");
                        e.Property<string>("Final").IsRequired();
                    })),
            migrationBuilder.Operations,
            model =>
            {
                var table = Assert.Single(model.Tables);
                var finalColumn = Assert.Single(table.Columns, c => c.Name == "Final");
                Assert.False(finalColumn.IsNullable);
                Assert.Null(finalColumn.DefaultValueSql);
                Assert.Equal(
                    ["Backfill", "Kept value"],
                    QuerySingleRow("""SELECT "Final", "Keep" FROM "Rows" WHERE "Id" = 1;"""));
            });

        AssertSql(
            """
CREATE TABLE "ef_temp_Rows" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Rows" PRIMARY KEY AUTOINCREMENT,
    "Final" TEXT NOT NULL,
    "Keep" TEXT NULL
);
""",
            //
            """
INSERT INTO "ef_temp_Rows" ("Id", "Final", "Keep")
SELECT "Id", 'Backfill', "Keep"
FROM "Rows";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "Rows";
""",
            //
            """
ALTER TABLE "ef_temp_Rows" RENAME TO "Rows";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    [Theory]
    [InlineData("Payload", null)]
    [InlineData("PAYLOAD", null)]
    [InlineData("Payload", "app")]
    public virtual async Task Drop_index_without_table_created_on_column_renamed_in_rebuild(string indexColumn, string? schema)
    {
        // SQLite ignores schemas, so the index is dropped by its name alone
        var migrationBuilder = new MigrationBuilder(ActiveProvider);
        migrationBuilder.DropColumn(name: "Payload", table: "Rows", schema: schema);
        migrationBuilder.RenameColumn(name: "Keep", table: "Rows", newName: "Payload", schema: schema);
        migrationBuilder.CreateIndex(name: "IX_Rows_Payload", table: "Rows", column: indexColumn, schema: schema);
        migrationBuilder.DropIndex(name: "IX_Rows_Payload");

        await Test(
            BuildModel(
                builder =>
                {
                    BuildKeepAndPayloadModel(builder);
                    builder.Entity("Rows").ToTable("Rows", schema);
                }),
            BuildModel(
                builder => builder.Entity(
                    "Rows",
                    e =>
                    {
                        e.ToTable("Rows", schema);
                        e.Property<int>("Id");
                        e.Property<string>("Keep").HasColumnName("Payload");
                    })),
            migrationBuilder.Operations,
            model =>
            {
                var table = Assert.Single(model.Tables);
                Assert.Equal(["Id", "Payload"], table.Columns.Select(c => c.Name));
                Assert.Empty(table.Indexes);
                Assert.Equal(["Kept value"], QuerySingleRow("""SELECT "Payload" FROM "Rows" WHERE "Id" = 1;"""));
            });

        AssertSql(
            """
CREATE TABLE "ef_temp_Rows" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Rows" PRIMARY KEY AUTOINCREMENT,
    "Payload" TEXT NULL
);
""",
            //
            """
INSERT INTO "ef_temp_Rows" ("Id", "Payload")
SELECT "Id", "Keep"
FROM "Rows";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "Rows";
""",
            //
            """
ALTER TABLE "ef_temp_Rows" RENAME TO "Rows";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    [Theory]
    [InlineData("Payload")]
    [InlineData("payload")]
    public virtual async Task Alter_column_added_in_rebuild_with_default_value_sql_to_required(string addedName)
    {
        var migrationBuilder = new MigrationBuilder(ActiveProvider);
        migrationBuilder.DropColumn(name: "Payload", table: "Rows");
        migrationBuilder.AddColumn<string>(name: addedName, table: "Rows", nullable: true, defaultValueSql: "'Added'");
        migrationBuilder.AlterColumn<string>(
            name: addedName,
            table: "Rows",
            nullable: false,
            defaultValue: "Backfill",
            oldClrType: typeof(string),
            oldNullable: true,
            oldDefaultValueSql: "'Added'");

        await Test(
            BuildModel(BuildKeepAndPayloadModel),
            BuildModel(
                builder => builder.Entity(
                    "Rows",
                    e =>
                    {
                        e.Property<int>("Id");
                        e.Property<string>("Keep");
                        e.Property<string>("New").HasColumnName(addedName).IsRequired().HasDefaultValueSql("'Added'");
                    })),
            migrationBuilder.Operations,
            model =>
            {
                var table = Assert.Single(model.Tables);
                var addedColumn = Assert.Single(table.Columns, c => c.Name == addedName);
                Assert.False(addedColumn.IsNullable);
                Assert.Equal("'Added'", addedColumn.DefaultValueSql);
                Assert.Equal(
                    ["Added", "Kept value"],
                    QuerySingleRow($"""SELECT "{addedName}", "Keep" FROM "Rows" WHERE "Id" = 1;"""));
            });

        AssertSql(
            $$"""
CREATE TABLE "ef_temp_Rows" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Rows" PRIMARY KEY AUTOINCREMENT,
    "Keep" TEXT NULL,
    "{{addedName}}" TEXT NOT NULL DEFAULT ('Added')
);
""",
            //
            $$"""
INSERT INTO "ef_temp_Rows" ("Id", "Keep", "{{addedName}}")
SELECT "Id", "Keep", IFNULL(('Added'), 'Backfill')
FROM "Rows";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "Rows";
""",
            //
            """
ALTER TABLE "ef_temp_Rows" RENAME TO "Rows";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    [Theory]
    [InlineData("Payload")]
    [InlineData("payload")]
    public virtual async Task Rename_column_added_in_rebuild_and_make_it_autoincrement_primary_key(string addedName)
    {
        var migrationBuilder = new MigrationBuilder(ActiveProvider);
        migrationBuilder.DropColumn(name: "Payload", table: "Rows");
        migrationBuilder.AddColumn<int>(name: addedName, table: "Rows", nullable: true);
        migrationBuilder.RenameColumn(name: addedName, table: "Rows", newName: "NewId");
        migrationBuilder.DropPrimaryKey(name: "PK_Rows", table: "Rows");
        migrationBuilder.AlterColumn<int>(
            name: "NewId",
            table: "Rows",
            nullable: false,
            defaultValue: 0,
            oldClrType: typeof(int),
            oldNullable: true);
        migrationBuilder.AddPrimaryKey(name: "PK_Rows", table: "Rows", column: "NewId");

        await Test(
            BuildModel(BuildStringKeyModel),
            BuildModel(
                builder => builder.Entity(
                    "Rows",
                    e =>
                    {
                        e.Property<int>("NewId").UseAutoincrement();
                        e.HasKey("NewId");
                        e.Property<string>("Key");
                    })),
            migrationBuilder.Operations,
            model =>
            {
                var table = Assert.Single(model.Tables);
                Assert.Equal(["NewId", "Key"], table.Columns.Select(c => c.Name));
                Assert.Equal(
                    ["A,B", 2L, 1L],
                    QuerySingleRow(
                        """
                        SELECT group_concat("Key", ','), COUNT(DISTINCT "NewId"), MIN("NewId")
                        FROM (SELECT * FROM "Rows" ORDER BY "Key");
                        """));
            });

        AssertSql(
            """
CREATE TABLE "ef_temp_Rows" (
    "NewId" INTEGER NOT NULL CONSTRAINT "PK_Rows" PRIMARY KEY AUTOINCREMENT,
    "Key" TEXT NULL
);
""",
            //
            """
INSERT INTO "ef_temp_Rows" ("Key")
SELECT "Key"
FROM "Rows";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "Rows";
""",
            //
            """
ALTER TABLE "ef_temp_Rows" RENAME TO "Rows";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    [Fact]
    public virtual async Task Rename_added_column_and_make_it_autoincrement_primary_key()
    {
        var migrationBuilder = new MigrationBuilder(ActiveProvider);
        migrationBuilder.AddColumn<int>(name: "Added", table: "Rows", nullable: true);
        migrationBuilder.RenameColumn(name: "Added", table: "Rows", newName: "NewId");
        migrationBuilder.DropPrimaryKey(name: "PK_Rows", table: "Rows");
        migrationBuilder.AlterColumn<int>(
            name: "NewId",
            table: "Rows",
            nullable: false,
            defaultValue: 0,
            oldClrType: typeof(int),
            oldNullable: true);
        migrationBuilder.AddPrimaryKey(name: "PK_Rows", table: "Rows", column: "NewId");

        await Test(
            BuildModel(BuildStringKeyModel),
            BuildModel(
                builder => builder.Entity(
                    "Rows",
                    e =>
                    {
                        e.Property<int>("NewId").UseAutoincrement();
                        e.HasKey("NewId");
                        e.Property<string>("Key");
                        e.Property<string>("Payload");
                    })),
            migrationBuilder.Operations,
            model =>
            {
                var table = Assert.Single(model.Tables);
                Assert.Equal(["NewId", "Key", "Payload"], table.Columns.Select(c => c.Name));
                Assert.Equal(
                    ["A,B", "x,y", 2L, 1L],
                    QuerySingleRow(
                        """
                        SELECT group_concat("Key", ','), group_concat("Payload", ','), COUNT(DISTINCT "NewId"), MIN("NewId")
                        FROM (SELECT * FROM "Rows" ORDER BY "Key");
                        """));
            });

        AssertSql(
            """
ALTER TABLE "Rows" ADD "Added" INTEGER NULL;
""",
            //
            """
ALTER TABLE "Rows" RENAME COLUMN "Added" TO "NewId";
""",
            //
            """
CREATE TABLE "ef_temp_Rows" (
    "NewId" INTEGER NOT NULL CONSTRAINT "PK_Rows" PRIMARY KEY AUTOINCREMENT,
    "Key" TEXT NULL,
    "Payload" TEXT NULL
);
""",
            //
            """
INSERT INTO "ef_temp_Rows" ("Key", "Payload")
SELECT "Key", "Payload"
FROM "Rows";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "Rows";
""",
            //
            """
ALTER TABLE "ef_temp_Rows" RENAME TO "Rows";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    [Theory]
    [InlineData("Payload")]
    [InlineData("payload")]
    public virtual async Task Alter_column_added_as_computed_in_rebuild_to_required(string addedName)
    {
        var migrationBuilder = new MigrationBuilder(ActiveProvider);
        migrationBuilder.DropColumn(name: "Payload", table: "Rows");
        migrationBuilder.AddColumn<string>(name: addedName, table: "Rows", nullable: true, computedColumnSql: "\"Keep\" || '!'");
        migrationBuilder.AlterColumn<string>(
            name: addedName,
            table: "Rows",
            nullable: false,
            defaultValue: "Backfill",
            oldClrType: typeof(string),
            oldNullable: true,
            oldComputedColumnSql: "\"Keep\" || '!'");

        await Test(
            BuildModel(BuildKeepAndPayloadModelWithNull),
            BuildModel(
                builder => builder.Entity(
                    "Rows",
                    e =>
                    {
                        e.Property<int>("Id");
                        e.Property<string>("Keep");
                        e.Property<string>("New").HasColumnName(addedName).IsRequired();
                    })),
            migrationBuilder.Operations,
            model =>
            {
                var table = Assert.Single(model.Tables);
                var addedColumn = Assert.Single(table.Columns, c => c.Name == addedName);
                Assert.False(addedColumn.IsNullable);
                Assert.Null(addedColumn.ComputedColumnSql);
                Assert.Equal(["Kept value!"], QuerySingleRow($"""SELECT "{addedName}" FROM "Rows" WHERE "Id" = 1;"""));
                Assert.Equal(["Backfill"], QuerySingleRow($"""SELECT "{addedName}" FROM "Rows" WHERE "Id" = 2;"""));
            });

        AssertSql(
            $$"""
CREATE TABLE "ef_temp_Rows" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Rows" PRIMARY KEY AUTOINCREMENT,
    "Keep" TEXT NULL,
    "{{addedName}}" TEXT NOT NULL
);
""",
            //
            $$"""
INSERT INTO "ef_temp_Rows" ("Id", "Keep", "{{addedName}}")
SELECT "Id", "Keep", IFNULL(("Keep" || '!'), 'Backfill')
FROM "Rows";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "Rows";
""",
            //
            """
ALTER TABLE "ef_temp_Rows" RENAME TO "Rows";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    [Theory]
    [InlineData("Payload")]
    [InlineData("payload")]
    public virtual async Task Alter_column_added_as_computed_in_rebuild_to_not_computed(string addedName)
    {
        var migrationBuilder = new MigrationBuilder(ActiveProvider);
        migrationBuilder.DropColumn(name: "Payload", table: "Rows");
        migrationBuilder.AddColumn<string>(name: addedName, table: "Rows", nullable: true, computedColumnSql: "\"Keep\" || '!'");
        migrationBuilder.AlterColumn<string>(
            name: addedName,
            table: "Rows",
            nullable: true,
            oldClrType: typeof(string),
            oldNullable: true,
            oldComputedColumnSql: "\"Keep\" || '!'");

        await Test(
            BuildModel(BuildKeepAndPayloadModelWithNull),
            BuildModel(
                builder => builder.Entity(
                    "Rows",
                    e =>
                    {
                        e.Property<int>("Id");
                        e.Property<string>("Keep");
                        e.Property<string>("New").HasColumnName(addedName);
                    })),
            migrationBuilder.Operations,
            model =>
            {
                var table = Assert.Single(model.Tables);
                Assert.Null(Assert.Single(table.Columns, c => c.Name == addedName).ComputedColumnSql);
                Assert.Equal(["Kept value!"], QuerySingleRow($"""SELECT "{addedName}" FROM "Rows" WHERE "Id" = 1;"""));
                Assert.Equal([DBNull.Value], QuerySingleRow($"""SELECT "{addedName}" FROM "Rows" WHERE "Id" = 2;"""));
            });

        AssertSql(
            $$"""
CREATE TABLE "ef_temp_Rows" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Rows" PRIMARY KEY AUTOINCREMENT,
    "Keep" TEXT NULL,
    "{{addedName}}" TEXT NULL
);
""",
            //
            $$"""
INSERT INTO "ef_temp_Rows" ("Id", "Keep", "{{addedName}}")
SELECT "Id", "Keep", ("Keep" || '!')
FROM "Rows";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "Rows";
""",
            //
            """
ALTER TABLE "ef_temp_Rows" RENAME TO "Rows";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    [Fact]
    public virtual async Task Alter_column_added_as_computed_in_rebuild_after_renaming_column_in_rebuild_throws()
    {
        // The computed column's SQL refers to "Payload", which in the original table is the dropped column rather than the
        // renamed "Keep", so it can't be evaluated against the original table
        var migrationBuilder = new MigrationBuilder(ActiveProvider);
        migrationBuilder.DropColumn(name: "Payload", table: "Rows");
        migrationBuilder.RenameColumn(name: "Keep", table: "Rows", newName: "Payload");
        migrationBuilder.AddColumn<string>(name: "Keep", table: "Rows", nullable: true, computedColumnSql: "\"Payload\" || '!'");
        migrationBuilder.AlterColumn<string>(
            name: "Keep",
            table: "Rows",
            nullable: true,
            oldClrType: typeof(string),
            oldNullable: true,
            oldComputedColumnSql: "\"Payload\" || '!'");

        await AssertAlterColumnNotSupported(
            BuildModel(BuildKeepAndPayloadModel),
            BuildModel(
                builder => builder.Entity(
                    "Rows",
                    e =>
                    {
                        e.Property<int>("Id");
                        e.Property<string>("Old").HasColumnName("Payload");
                        e.Property<string>("New").HasColumnName("Keep");
                    })),
            migrationBuilder.Operations);
    }

    [Fact]
    public virtual async Task Alter_computed_column_sql_and_make_it_not_computed_throws()
    {
        // The column's values would have to be computed with its new SQL, rather than copied from the original table
        var migrationBuilder = new MigrationBuilder(ActiveProvider);
        migrationBuilder.AlterColumn<int>(
            name: "Sum",
            table: "Rows",
            computedColumnSql: "\"X\" - \"Y\"",
            oldClrType: typeof(int),
            oldComputedColumnSql: "\"X\" + \"Y\"");
        migrationBuilder.AlterColumn<int>(
            name: "Sum",
            table: "Rows",
            oldClrType: typeof(int),
            oldComputedColumnSql: "\"X\" - \"Y\"");

        await AssertAlterColumnNotSupported(
            BuildModel(
                builder => builder.Entity(
                    "Rows",
                    e =>
                    {
                        e.Property<int>("Id");
                        e.Property<int>("X");
                        e.Property<int>("Y");
                        e.Property<int>("Sum").HasComputedColumnSql("\"X\" + \"Y\"");
                    })),
            BuildModel(
                builder => builder.Entity(
                    "Rows",
                    e =>
                    {
                        e.Property<int>("Id");
                        e.Property<int>("X");
                        e.Property<int>("Y");
                        e.Property<int>("Sum");
                    })),
            migrationBuilder.Operations);
    }

    [Fact]
    public virtual async Task Alter_column_added_as_computed_in_rebuild_change_its_sql_and_make_it_not_computed_throws()
    {
        var migrationBuilder = new MigrationBuilder(ActiveProvider);
        migrationBuilder.DropColumn(name: "Payload", table: "Rows");
        migrationBuilder.AddColumn<string>(name: "Payload", table: "Rows", nullable: true, computedColumnSql: "\"Keep\" || '!'");
        migrationBuilder.AlterColumn<string>(
            name: "Payload",
            table: "Rows",
            nullable: true,
            computedColumnSql: "\"Keep\" || '?'",
            oldClrType: typeof(string),
            oldNullable: true,
            oldComputedColumnSql: "\"Keep\" || '!'");
        migrationBuilder.AlterColumn<string>(
            name: "Payload",
            table: "Rows",
            nullable: true,
            oldClrType: typeof(string),
            oldNullable: true,
            oldComputedColumnSql: "\"Keep\" || '?'");

        await AssertAlterColumnNotSupported(
            BuildModel(BuildKeepAndPayloadModel),
            BuildModel(BuildKeepAndPayloadModelWithoutData),
            migrationBuilder.Operations);
    }

    [Fact]
    public virtual async Task Alter_column_added_as_computed_in_rebuild_referring_to_column_added_in_rebuild_throws()
    {
        // The computed column's SQL refers to "Keep", which in the original table is the dropped column rather than the added one
        var migrationBuilder = new MigrationBuilder(ActiveProvider);
        migrationBuilder.DropColumn(name: "Keep", table: "Rows");
        migrationBuilder.AddColumn<string>(name: "Keep", table: "Rows", nullable: true, defaultValue: "New");
        migrationBuilder.DropColumn(name: "Payload", table: "Rows");
        migrationBuilder.AddColumn<string>(name: "Payload", table: "Rows", nullable: true, computedColumnSql: "\"Keep\" || '!'");
        migrationBuilder.AlterColumn<string>(
            name: "Payload",
            table: "Rows",
            nullable: true,
            oldClrType: typeof(string),
            oldNullable: true,
            oldComputedColumnSql: "\"Keep\" || '!'");

        await AssertAlterColumnNotSupported(
            BuildModel(BuildKeepAndPayloadModel),
            BuildModel(BuildKeepAndPayloadModelWithoutData),
            migrationBuilder.Operations);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public virtual async Task Alter_column_added_as_computed_in_rebuild_referring_to_column_with_pending_backfill_throws(
        bool alterBeforeAdd)
    {
        // The computed column's SQL refers to "Keep", whose NULL values would have been backfilled when the column is made not computed
        var migrationBuilder = new MigrationBuilder(ActiveProvider);
        if (alterBeforeAdd)
        {
            AlterKeepToRequired(migrationBuilder);
        }

        migrationBuilder.DropColumn(name: "Payload", table: "Rows");
        migrationBuilder.AddColumn<string>(name: "Payload", table: "Rows", nullable: true, computedColumnSql: "\"Keep\" || '!'");
        if (!alterBeforeAdd)
        {
            AlterKeepToRequired(migrationBuilder);
        }

        migrationBuilder.AlterColumn<string>(
            name: "Payload",
            table: "Rows",
            nullable: true,
            oldClrType: typeof(string),
            oldNullable: true,
            oldComputedColumnSql: "\"Keep\" || '!'");

        await AssertAlterColumnNotSupported(
            BuildModel(BuildKeepAndPayloadModelWithNull),
            BuildModel(
                builder => builder.Entity(
                    "Rows",
                    e =>
                    {
                        e.Property<int>("Id");
                        e.Property<string>("Keep").IsRequired();
                        e.Property<string>("Payload");
                    })),
            migrationBuilder.Operations);
    }

    [Fact]
    public virtual async Task Alter_column_added_as_computed_in_rebuild_to_not_computed_then_alter_referenced_column()
    {
        // "Keep" is only backfilled after the computed column is made not computed, so the computed values use its original values
        var migrationBuilder = new MigrationBuilder(ActiveProvider);
        migrationBuilder.DropColumn(name: "Payload", table: "Rows");
        migrationBuilder.AddColumn<string>(name: "Payload", table: "Rows", nullable: true, computedColumnSql: "\"Keep\" || '!'");
        migrationBuilder.AlterColumn<string>(
            name: "Payload",
            table: "Rows",
            nullable: true,
            oldClrType: typeof(string),
            oldNullable: true,
            oldComputedColumnSql: "\"Keep\" || '!'");
        AlterKeepToRequired(migrationBuilder);

        await Test(
            BuildModel(BuildKeepAndPayloadModelWithNull),
            BuildModel(
                builder => builder.Entity(
                    "Rows",
                    e =>
                    {
                        e.Property<int>("Id");
                        e.Property<string>("Keep").IsRequired();
                        e.Property<string>("Payload");
                    })),
            migrationBuilder.Operations,
            model =>
            {
                var table = Assert.Single(model.Tables);
                Assert.Null(Assert.Single(table.Columns, c => c.Name == "Payload").ComputedColumnSql);
                Assert.Equal(
                    ["Kept value", "Kept value!"],
                    QuerySingleRow("""SELECT "Keep", "Payload" FROM "Rows" WHERE "Id" = 1;"""));
                Assert.Equal(
                    ["Backfill", DBNull.Value],
                    QuerySingleRow("""SELECT "Keep", "Payload" FROM "Rows" WHERE "Id" = 2;"""));
            });

        AssertSql(
            """
CREATE TABLE "ef_temp_Rows" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Rows" PRIMARY KEY AUTOINCREMENT,
    "Keep" TEXT NOT NULL,
    "Payload" TEXT NULL
);
""",
            //
            """
INSERT INTO "ef_temp_Rows" ("Id", "Keep", "Payload")
SELECT "Id", IFNULL("Keep", 'Backfill'), ("Keep" || '!')
FROM "Rows";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "Rows";
""",
            //
            """
ALTER TABLE "ef_temp_Rows" RENAME TO "Rows";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public virtual async Task Rename_column_referred_to_by_column_added_as_computed_in_rebuild(bool renameAfterMakingNotComputed)
    {
        // The computed column's SQL is evaluated against the original table, so the renamed column keeps its name there until the
        // rebuild
        var migrationBuilder = new MigrationBuilder(ActiveProvider);
        migrationBuilder.DropColumn(name: "Payload", table: "Rows");
        migrationBuilder.AddColumn<string>(name: "Payload", table: "Rows", nullable: true, computedColumnSql: "\"Keep\" || '!'");
        if (renameAfterMakingNotComputed)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Payload",
                table: "Rows",
                nullable: true,
                oldClrType: typeof(string),
                oldNullable: true,
                oldComputedColumnSql: "\"Keep\" || '!'");
            migrationBuilder.RenameColumn(name: "Keep", table: "Rows", newName: "Archived");
        }
        else
        {
            migrationBuilder.RenameColumn(name: "Keep", table: "Rows", newName: "Archived");
            migrationBuilder.AlterColumn<string>(
                name: "Payload",
                table: "Rows",
                nullable: true,
                oldClrType: typeof(string),
                oldNullable: true,
                oldComputedColumnSql: "\"Archived\" || '!'");
        }

        await Test(
            BuildModel(BuildKeepAndPayloadModelWithNull),
            BuildModel(
                builder => builder.Entity(
                    "Rows",
                    e =>
                    {
                        e.Property<int>("Id");
                        e.Property<string>("Keep").HasColumnName("Archived");
                        e.Property<string>("Payload");
                    })),
            migrationBuilder.Operations,
            model =>
            {
                var table = Assert.Single(model.Tables);
                Assert.Equal(["Id", "Archived", "Payload"], table.Columns.Select(c => c.Name));
                Assert.Equal(
                    ["Kept value", "Kept value!"],
                    QuerySingleRow("""SELECT "Archived", "Payload" FROM "Rows" WHERE "Id" = 1;"""));
                Assert.Equal(
                    [DBNull.Value, DBNull.Value],
                    QuerySingleRow("""SELECT "Archived", "Payload" FROM "Rows" WHERE "Id" = 2;"""));
            });

        AssertSql(
            """
CREATE TABLE "ef_temp_Rows" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Rows" PRIMARY KEY AUTOINCREMENT,
    "Archived" TEXT NULL,
    "Payload" TEXT NULL
);
""",
            //
            """
INSERT INTO "ef_temp_Rows" ("Id", "Archived", "Payload")
SELECT "Id", "Keep", ("Keep" || '!')
FROM "Rows";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "Rows";
""",
            //
            """
ALTER TABLE "ef_temp_Rows" RENAME TO "Rows";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    [Fact]
    public virtual async Task Alter_column_type_and_back_throws()
    {
        // Converting the values to INTEGER and back to TEXT changes them (e.g. '00123' to '123'), which the rebuild, copying them from
        // the original table, can't do
        var migrationBuilder = new MigrationBuilder(ActiveProvider);
        migrationBuilder.AlterColumn<string>(
            name: "Payload",
            table: "Rows",
            type: "INTEGER",
            nullable: true,
            oldClrType: typeof(string),
            oldType: "TEXT",
            oldNullable: true);
        migrationBuilder.AlterColumn<string>(
            name: "Payload",
            table: "Rows",
            type: "TEXT",
            nullable: true,
            oldClrType: typeof(string),
            oldType: "INTEGER",
            oldNullable: true);

        await AssertAlterColumnNotSupported(
            BuildModel(BuildKeepAndPayloadModel),
            BuildModel(BuildKeepAndPayloadModelWithoutData),
            migrationBuilder.Operations);
    }

    [Fact]
    public virtual async Task Alter_column_type_twice_with_one_affinity_change()
    {
        var migrationBuilder = new MigrationBuilder(ActiveProvider);
        migrationBuilder.AlterColumn<string>(
            name: "Payload",
            table: "Rows",
            type: "INTEGER",
            nullable: true,
            oldClrType: typeof(string),
            oldType: "TEXT",
            oldNullable: true);
        migrationBuilder.AlterColumn<string>(
            name: "Payload",
            table: "Rows",
            type: "BIGINT",
            nullable: true,
            oldClrType: typeof(string),
            oldType: "INTEGER",
            oldNullable: true);

        await Test(
            BuildModel(
                builder => builder.Entity(
                    "Rows",
                    e =>
                    {
                        e.Property<int>("Id");
                        e.Property<string>("Payload").HasColumnType("TEXT");
                        e.HasData(new { Id = 1, Payload = "00123" });
                    })),
            BuildModel(
                builder => builder.Entity(
                    "Rows",
                    e =>
                    {
                        e.Property<int>("Id");
                        e.Property<string>("Payload").HasColumnType("BIGINT");
                    })),
            migrationBuilder.Operations,
            model =>
            {
                var table = Assert.Single(model.Tables);
                Assert.Equal("BIGINT", Assert.Single(table.Columns, c => c.Name == "Payload").StoreType);
                Assert.Equal([123L], QuerySingleRow("""SELECT "Payload" FROM "Rows" WHERE "Id" = 1;"""));
            });

        AssertSql(
            """
CREATE TABLE "ef_temp_Rows" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Rows" PRIMARY KEY AUTOINCREMENT,
    "Payload" BIGINT NULL
);
""",
            //
            """
INSERT INTO "ef_temp_Rows" ("Id", "Payload")
SELECT "Id", "Payload"
FROM "Rows";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "Rows";
""",
            //
            """
ALTER TABLE "ef_temp_Rows" RENAME TO "Rows";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    [Fact]
    public virtual async Task Add_computed_column_referring_to_column_renamed_in_rebuild()
    {
        // "Keep" is only renamed in the rebuild, so "Extra", which refers to it by its new name, can only be added there
        var migrationBuilder = new MigrationBuilder(ActiveProvider);
        AddComputedPayloadAndRenameKeep(migrationBuilder);
        migrationBuilder.AddColumn<string>(name: "Extra", table: "Rows", nullable: true, computedColumnSql: "\"Archived\" || '?'");

        await Test(
            BuildModel(BuildKeepAndPayloadModelWithNull),
            BuildModel(
                builder => builder.Entity(
                    "Rows",
                    e =>
                    {
                        e.Property<int>("Id");
                        e.Property<string>("Keep").HasColumnName("Archived");
                        e.Property<string>("Payload").HasComputedColumnSql("\"Archived\" || '!'");
                        e.Property<string>("Extra").HasComputedColumnSql("\"Archived\" || '?'");
                    })),
            migrationBuilder.Operations,
            model =>
            {
                var table = Assert.Single(model.Tables);
                Assert.Equal(["Archived", "Extra", "Id", "Payload"], table.Columns.Select(c => c.Name).Order(StringComparer.Ordinal));
                Assert.Equal(
                    ["Kept value", "Kept value!", "Kept value?"],
                    QuerySingleRow("""SELECT "Archived", "Payload", "Extra" FROM "Rows" WHERE "Id" = 1;"""));
            });

        AssertSql(
            """
CREATE TABLE "ef_temp_Rows" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Rows" PRIMARY KEY AUTOINCREMENT,
    "Archived" TEXT NULL,
    "Extra" AS ("Archived" || '?'),
    "Payload" AS ("Archived" || '!')
);
""",
            //
            """
INSERT INTO "ef_temp_Rows" ("Id", "Archived")
SELECT "Id", "Keep"
FROM "Rows";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "Rows";
""",
            //
            """
ALTER TABLE "ef_temp_Rows" RENAME TO "Rows";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    [Fact]
    public virtual async Task Add_computed_column_referring_to_column_renamed_in_rebuild_and_make_it_not_computed_throws()
    {
        // "Extra"'s SQL refers to "Archived", which isn't a column of the original table, so its values can't be computed there
        var migrationBuilder = new MigrationBuilder(ActiveProvider);
        AddComputedPayloadAndRenameKeep(migrationBuilder);
        migrationBuilder.AddColumn<string>(name: "Extra", table: "Rows", nullable: true, computedColumnSql: "\"Archived\" || '?'");
        migrationBuilder.AlterColumn<string>(
            name: "Extra",
            table: "Rows",
            nullable: true,
            oldClrType: typeof(string),
            oldNullable: true,
            oldComputedColumnSql: "\"Archived\" || '?'");

        await AssertAlterColumnNotSupported(
            BuildModel(BuildKeepAndPayloadModelWithNull),
            BuildModel(
                builder => builder.Entity(
                    "Rows",
                    e =>
                    {
                        e.Property<int>("Id");
                        e.Property<string>("Keep").HasColumnName("Archived");
                        e.Property<string>("Payload").HasComputedColumnSql("\"Archived\" || '!'");
                        e.Property<string>("Extra");
                    })),
            migrationBuilder.Operations);
    }

    private static void AddComputedPayloadAndRenameKeep(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "Payload", table: "Rows");
        migrationBuilder.AddColumn<string>(name: "Payload", table: "Rows", nullable: true, computedColumnSql: "\"Keep\" || '!'");
        migrationBuilder.RenameColumn(name: "Keep", table: "Rows", newName: "Archived");
    }

    private static void AlterKeepToRequired(MigrationBuilder migrationBuilder)
        => migrationBuilder.AlterColumn<string>(
            name: "Keep",
            table: "Rows",
            nullable: false,
            defaultValue: "Backfill",
            oldClrType: typeof(string),
            oldNullable: true);

    private async Task AssertAlterColumnNotSupported(
        IModel sourceModel,
        IModel targetModel,
        IReadOnlyList<MigrationOperation> operations)
    {
        var exception = await Assert.ThrowsAsync<NotSupportedException>(
            () => Test(sourceModel, targetModel, operations, asserter: null));

        Assert.Equal(SqliteStrings.InvalidMigrationOperation(nameof(AlterColumnOperation)), exception.Message);
    }

    [Theory]
    [InlineData("Payload")]
    [InlineData("payload")]
    public virtual async Task Alter_column_added_in_rebuild_with_default_value_and_default_value_sql_to_nullable_and_required(
        string addedName)
    {
        var migrationBuilder = new MigrationBuilder(ActiveProvider);
        migrationBuilder.DropColumn(name: "Payload", table: "Rows");
        migrationBuilder.AddColumn<string>(
            name: addedName, table: "Rows", nullable: false, defaultValue: "", defaultValueSql: "'Added'");
        migrationBuilder.AlterColumn<string>(
            name: addedName,
            table: "Rows",
            nullable: true,
            defaultValueSql: "'Added'",
            oldClrType: typeof(string),
            oldNullable: false,
            oldDefaultValueSql: "'Added'");
        migrationBuilder.AlterColumn<string>(
            name: addedName,
            table: "Rows",
            nullable: false,
            defaultValue: "Backfill",
            oldClrType: typeof(string),
            oldNullable: true,
            oldDefaultValueSql: "'Added'");

        await Test(
            BuildModel(BuildKeepAndPayloadModel),
            BuildModel(
                builder => builder.Entity(
                    "Rows",
                    e =>
                    {
                        e.Property<int>("Id");
                        e.Property<string>("Keep");
                        e.Property<string>("New").HasColumnName(addedName).IsRequired().HasDefaultValueSql("'Added'");
                    })),
            migrationBuilder.Operations,
            model =>
            {
                var table = Assert.Single(model.Tables);
                Assert.False(Assert.Single(table.Columns, c => c.Name == addedName).IsNullable);
                Assert.Equal(["Added"], QuerySingleRow($"""SELECT "{addedName}" FROM "Rows" WHERE "Id" = 1;"""));
            });

        AssertSql(
            $$"""
CREATE TABLE "ef_temp_Rows" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Rows" PRIMARY KEY AUTOINCREMENT,
    "Keep" TEXT NULL,
    "{{addedName}}" TEXT NOT NULL DEFAULT ('Added')
);
""",
            //
            $$"""
INSERT INTO "ef_temp_Rows" ("Id", "Keep", "{{addedName}}")
SELECT "Id", "Keep", IFNULL(('Added'), 'Backfill')
FROM "Rows";
""",
            //
            """
PRAGMA foreign_keys = 0;
""",
            //
            """
DROP TABLE "Rows";
""",
            //
            """
ALTER TABLE "ef_temp_Rows" RENAME TO "Rows";
""",
            //
            """
PRAGMA foreign_keys = 1;
""");
    }

    [Fact]
    public virtual async Task Sql_can_read_computed_column_added_after_unrelated_drop()
    {
        var migrationBuilder = new MigrationBuilder(ActiveProvider);
        migrationBuilder.DropColumn(name: "Payload", table: "Rows");
        migrationBuilder.AddColumn<string>(name: "Extra", table: "Rows", nullable: true, computedColumnSql: "Keep || '!'");
        migrationBuilder.Sql("UPDATE Rows SET Keep = Extra;");

        await AssertMigrationRow(
            BuildModel(
                builder => builder.Entity(
                    "Rows",
                    e =>
                    {
                        e.Property<int>("Id");
                        e.Property<string>("Keep");
                        e.Property<string>("Extra").HasComputedColumnSql("Keep || '!'");
                    })),
            migrationBuilder.Operations,
            "SELECT Keep, Extra FROM Rows WHERE Id = 1;",
            ["Kept value!", "Kept value!!"]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public virtual async Task Rename_existing_index_on_column_renamed_after_adding_computed_column(bool replacePayload)
    {
        // Replacing the dropped column defers adding the computed column, and so renaming the column, to the rebuild
        var migrationBuilder = new MigrationBuilder(ActiveProvider);
        migrationBuilder.DropColumn(name: "Payload", table: "Rows");
        if (replacePayload)
        {
            migrationBuilder.AddColumn<string>(name: "Payload", table: "Rows", nullable: true);
        }

        migrationBuilder.AddColumn<string>(name: "Extra", table: "Rows", nullable: true, computedColumnSql: "Id || '!'");
        migrationBuilder.RenameColumn(name: "Keep", table: "Rows", newName: "Archived");
        migrationBuilder.RenameIndex(name: "IX_Rows_Keep", newName: "IX_Rows_Archived", table: "Rows");

        await Test(
            BuildModel(
                builder =>
                {
                    BuildKeepAndPayloadModel(builder);
                    builder.Entity("Rows").HasIndex("Keep");
                }),
            BuildModel(
                builder => builder.Entity(
                    "Rows",
                    e =>
                    {
                        e.Property<int>("Id");
                        e.Property<string>("Archived");
                        if (replacePayload)
                        {
                            e.Property<string>("Payload");
                        }

                        e.Property<string>("Extra").HasComputedColumnSql("Id || '!'");
                        e.HasIndex("Archived");
                    })),
            migrationBuilder.Operations,
            model =>
            {
                var index = Assert.Single(Assert.Single(model.Tables).Indexes);
                Assert.Equal("IX_Rows_Archived", index.Name);
                Assert.Equal("Archived", Assert.Single(index.Columns).Name);
                Assert.Equal(["Kept value"], QuerySingleRow("SELECT Archived FROM Rows WHERE Id = 1;"));
            });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public virtual async Task Create_index_with_filter_on_computed_column_added_after_drop(bool replacePayload)
    {
        // Replacing the dropped column defers adding the computed column to the rebuild
        var migrationBuilder = new MigrationBuilder(ActiveProvider);
        migrationBuilder.DropColumn(name: "Payload", table: "Rows");
        if (replacePayload)
        {
            migrationBuilder.AddColumn<string>(name: "Payload", table: "Rows", nullable: true);
        }

        migrationBuilder.AddColumn<string>(name: "Extra", table: "Rows", nullable: true, computedColumnSql: "Keep || '!'");
        migrationBuilder.CreateIndex(name: "IX_Rows_Keep", table: "Rows", column: "Keep", filter: "Extra IS NOT NULL");

        await Test(
            BuildModel(BuildKeepAndPayloadModel),
            BuildModel(
                builder => builder.Entity(
                    "Rows",
                    e =>
                    {
                        e.Property<int>("Id");
                        e.Property<string>("Keep");
                        if (replacePayload)
                        {
                            e.Property<string>("Payload");
                        }

                        e.Property<string>("Extra").HasComputedColumnSql("Keep || '!'");
                        e.HasIndex("Keep").HasFilter("Extra IS NOT NULL");
                    })),
            migrationBuilder.Operations,
            model =>
            {
                var index = Assert.Single(Assert.Single(model.Tables).Indexes);
                Assert.Equal("IX_Rows_Keep", index.Name);
                Assert.Equal("Keep", Assert.Single(index.Columns).Name);
                Assert.Equal("Extra IS NOT NULL", index.Filter);
                Assert.Equal(["Kept value!"], QuerySingleRow("SELECT Extra FROM Rows WHERE Id = 1;"));
            });
    }

    [Fact]
    public virtual async Task Deferred_add_default_with_affinity_changed_by_altering_column_throws()
    {
        // SQLite converts the default to the added column's integer affinity, which inserting it into the rebuilt text column
        // doesn't
        var migrationBuilder = new MigrationBuilder(ActiveProvider);
        migrationBuilder.DropColumn(name: "Payload", table: "Rows");
        migrationBuilder.AddColumn<string>(name: "Payload", table: "Rows", type: "INTEGER", nullable: true, defaultValue: "00123");
        migrationBuilder.AlterColumn<string>(
            name: "Payload",
            table: "Rows",
            type: "TEXT",
            nullable: false,
            defaultValue: "Backfill",
            oldClrType: typeof(string),
            oldType: "INTEGER",
            oldNullable: true,
            oldDefaultValue: "00123");

        await AssertAlterColumnNotSupported(
            BuildModel(BuildKeepAndPayloadModel),
            BuildModel(
                builder => builder.Entity(
                    "Rows",
                    e =>
                    {
                        e.Property<int>("Id");
                        e.Property<string>("Keep");
                        e.Property<string>("Payload").IsRequired();
                    })),
            migrationBuilder.Operations);
    }

    [Theory]
    [InlineData("Payload")]
    [InlineData("payload")]
    public virtual async Task Deferred_add_of_nullable_column_with_default_gives_existing_rows_the_default(string addedName)
    {
        // Adding a nullable column with a default gives the existing rows the default, rather than NULL
        var migrationBuilder = new MigrationBuilder(ActiveProvider);
        migrationBuilder.DropColumn(name: "Payload", table: "Rows");
        migrationBuilder.AddColumn<string>(name: addedName, table: "Rows", nullable: true, defaultValue: "Default");

        await Test(
            BuildModel(BuildKeepAndPayloadModel),
            BuildModel(
                builder => builder.Entity(
                    "Rows",
                    e =>
                    {
                        e.Property<int>("Id");
                        e.Property<string>("Keep");
                        e.Property<string>("New").HasColumnName(addedName);
                    })),
            migrationBuilder.Operations,
            model =>
            {
                var column = Assert.Single(Assert.Single(model.Tables).Columns, c => c.Name == addedName);
                Assert.True(column.IsNullable);
                Assert.Null(column.DefaultValueSql);
                Assert.Equal(["Default"], QuerySingleRow($"""SELECT "{addedName}" FROM "Rows" WHERE "Id" = 1;"""));
            });
    }

    [Fact]
    public virtual async Task Deferred_add_keeps_original_values_and_final_default_after_rename_and_alter()
    {
        var migrationBuilder = new MigrationBuilder(ActiveProvider);
        migrationBuilder.DropColumn(name: "Payload", table: "Rows");
        migrationBuilder.AddColumn<string>(name: "Payload", table: "Rows", defaultValue: "Original");
        migrationBuilder.RenameColumn(name: "Payload", table: "Rows", newName: "Replacement");
        migrationBuilder.AlterColumn<string>(
            name: "Replacement", table: "Rows", defaultValue: "Final", oldClrType: typeof(string), oldDefaultValue: "Original");

        await Test(
            BuildModel(BuildKeepAndPayloadModel),
            BuildModel(
                builder => builder.Entity(
                    "Rows",
                    e =>
                    {
                        e.Property<int>("Id");
                        e.Property<string>("Keep");
                        e.Property<string>("Replacement").IsRequired().HasDefaultValue("Final");
                    })),
            migrationBuilder.Operations,
            model =>
            {
                Assert.Equal(["Original"], QuerySingleRow("SELECT Replacement FROM Rows WHERE Id = 1;"));
                var column = Assert.Single(Assert.Single(model.Tables).Columns, c => c.Name == "Replacement");
                Assert.Equal("'Final'", column.DefaultValueSql);
            });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public virtual async Task Alter_computed_column_to_not_computed_after_backfilling_referenced_column_throws(bool addInMigration)
    {
        // The computed column is copied from the original table, where "Keep" hasn't been backfilled yet
        var migrationBuilder = new MigrationBuilder(ActiveProvider);
        if (addInMigration)
        {
            migrationBuilder.DropColumn(name: "Payload", table: "Rows");
            migrationBuilder.AddColumn<string>(name: "Extra", table: "Rows", nullable: true, computedColumnSql: "\"Keep\" || '!'");
        }

        AlterKeepToRequired(migrationBuilder);
        migrationBuilder.AlterColumn<string>(
            name: "Extra",
            table: "Rows",
            nullable: true,
            oldClrType: typeof(string),
            oldNullable: true,
            oldComputedColumnSql: "\"Keep\" || '!'");

        await AssertAlterColumnNotSupported(
            BuildModel(
                builder =>
                {
                    BuildKeepAndPayloadModelWithNull(builder);
                    if (!addInMigration)
                    {
                        builder.Entity("Rows").Property<string>("Extra").HasComputedColumnSql("\"Keep\" || '!'");
                    }
                }),
            BuildModel(
                builder => builder.Entity(
                    "Rows",
                    e =>
                    {
                        e.Property<int>("Id");
                        e.Property<string>("Keep").IsRequired();
                        if (!addInMigration)
                        {
                            e.Property<string>("Payload");
                        }

                        e.Property<string>("Extra");
                    })),
            migrationBuilder.Operations);
    }

    [Fact]
    public virtual async Task Alter_computed_column_to_not_computed_then_backfill_referenced_column()
    {
        // The computed column is made not computed before "Keep" is backfilled, so copying it from the original table is correct
        var migrationBuilder = new MigrationBuilder(ActiveProvider);
        migrationBuilder.DropColumn(name: "Payload", table: "Rows");
        migrationBuilder.AddColumn<string>(name: "Extra", table: "Rows", nullable: true, computedColumnSql: "\"Keep\" || '!'");
        migrationBuilder.AlterColumn<string>(
            name: "Extra",
            table: "Rows",
            nullable: true,
            oldClrType: typeof(string),
            oldNullable: true,
            oldComputedColumnSql: "\"Keep\" || '!'");
        AlterKeepToRequired(migrationBuilder);

        await Test(
            BuildModel(BuildKeepAndPayloadModelWithNull),
            BuildModel(
                builder => builder.Entity(
                    "Rows",
                    e =>
                    {
                        e.Property<int>("Id");
                        e.Property<string>("Keep").IsRequired();
                        e.Property<string>("Extra");
                    })),
            migrationBuilder.Operations,
            model =>
            {
                Assert.Equal(["Kept value", "Kept value!"], QuerySingleRow("""SELECT "Keep", "Extra" FROM "Rows" WHERE "Id" = 1;"""));
                Assert.Equal(["Backfill", DBNull.Value], QuerySingleRow("""SELECT "Keep", "Extra" FROM "Rows" WHERE "Id" = 2;"""));
            });
    }

    private static void BuildKeepAndPayloadModelWithoutData(ModelBuilder builder)
        => builder.Entity(
            "Rows",
            e =>
            {
                e.Property<int>("Id");
                e.Property<string>("Keep");
                e.Property<string>("Payload");
            });

    private static void BuildStringKeyModel(ModelBuilder builder)
        => builder.Entity(
            "Rows",
            e =>
            {
                e.Property<string>("Key");
                e.HasKey("Key");
                e.Property<string>("Payload");
                e.HasData(
                    new { Key = "A", Payload = "x" },
                    new { Key = "B", Payload = "y" });
            });

    private static void BuildKeepAndPayloadModelWithNull(ModelBuilder builder)
        => builder.Entity(
            "Rows",
            e =>
            {
                e.Property<int>("Id");
                e.Property<string>("Keep");
                e.Property<string>("Payload");
                e.HasData(
                    new
                    {
                        Id = 1,
                        Keep = "Kept value",
                        Payload = "Dropped value"
                    },
                    new
                    {
                        Id = 2,
                        Keep = (string?)null,
                        Payload = "Dropped value"
                    });
            });

    private static void BuildKeepAndPayloadModel(ModelBuilder builder)
        => builder.Entity(
            "Rows",
            e =>
            {
                e.Property<int>("Id");
                e.Property<string>("Keep");
                e.Property<string>("Payload");
                e.HasData(
                    new
                    {
                        Id = 1,
                        Keep = "Kept value",
                        Payload = "Dropped value"
                    });
            });

    private const string ActiveProvider = "Microsoft.EntityFrameworkCore.Sqlite";

    private static void BuildNonAsciiCaseVariantsModel(ModelBuilder builder)
        => builder.Entity(
            "Rows",
            e =>
            {
                e.Property<int>("Id");
                e.Property<string>("Old");
                e.Property<string>("Upper").HasColumnName("Ä");
                e.Property<string>("Lower").HasColumnName("ä");
                e.HasData(
                    new
                    {
                        Id = 1,
                        Old = "Old value",
                        Upper = "Dropped value",
                        Lower = "Retained value"
                    });
            });

    private object[] QuerySingleRow(string sql)
    {
        using var context = CreateContext();
        context.Database.OpenConnection();
        return QuerySingleRow(context.Database.GetDbConnection(), sql);
    }

    private static async Task AssertMigrationRow(
        IModel targetModel,
        IReadOnlyList<MigrationOperation> operations,
        string sql,
        object[] expected)
    {
        await using var context = new DbContext(new DbContextOptionsBuilder().UseSqlite("Data Source=:memory:").Options);
        await context.Database.OpenConnectionAsync();
        await context.Database.ExecuteSqlRawAsync(
            """
            CREATE TABLE Rows (Id INTEGER NOT NULL PRIMARY KEY, Keep TEXT, Payload TEXT);
            INSERT INTO Rows (Id, Keep, Payload) VALUES (1, 'Kept value', 'Dropped value');
            """);

        var commands = context.GetService<IMigrationsSqlGenerator>().Generate(operations, targetModel);
        await context.GetService<IMigrationCommandExecutor>().ExecuteNonQueryAsync(commands, context.GetService<IRelationalConnection>());

        Assert.Equal(expected, QuerySingleRow(context.Database.GetDbConnection(), sql));
    }

    private static object[] QuerySingleRow(DbConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        using var reader = command.ExecuteReader();
        Assert.True(reader.Read());
        var values = new object[reader.FieldCount];
        reader.GetValues(values);
        Assert.False(reader.Read());
        return values;
    }

    private IModel BuildModel(Action<ModelBuilder> buildAction)
    {
        var modelBuilder = Fixture.TestHelpers.CreateConventionBuilder();
        buildAction(modelBuilder);

        using var context = CreateContext();
        return context.GetService<IModelRuntimeInitializer>().Initialize(
            (IModel)modelBuilder.Model, designTime: true, validationLogger: null);
    }

    // Test entities for autoincrement tests
    public record struct ProductId(int Value);

    public class ProductWithStrongId
    {
        public ProductId Id { get; set; }
        public string? Name { get; set; }
    }

    [Fact]
    public virtual async Task Drop_table_with_foreign_key_cycle()
    {
        var context = CreateContext();
        var serviceProvider = ((IInfrastructure<IServiceProvider>)context).Instance;
        var migrationsSqlGenerator = serviceProvider.GetRequiredService<IMigrationsSqlGenerator>();
        var modelDiffer = serviceProvider.GetRequiredService<IMigrationsModelDiffer>();
        var migrationsCommandExecutor = serviceProvider.GetRequiredService<IMigrationCommandExecutor>();
        var connection = serviceProvider.GetRequiredService<IRelationalConnection>();
        var databaseModelFactory = serviceProvider.GetRequiredService<IDatabaseModelFactory>();
        var modelRuntimeInitializer = context.GetService<IModelRuntimeInitializer>();

        var sourceModelBuilder = Fixture.TestHelpers.CreateConventionBuilder();
        sourceModelBuilder.Entity(
            "Revision", e =>
            {
                e.Property<int>("Id");
                e.Property<int>("OwnerId");
                e.HasKey("Id");
                e.HasOne("Owner").WithMany().HasForeignKey("OwnerId").OnDelete(DeleteBehavior.Restrict);
            });
        sourceModelBuilder.Entity(
            "Owner", e =>
            {
                e.Property<int>("Id");
                e.Property<int>("CurrentRevisionId");
                e.HasKey("Id");
                e.HasOne("Revision").WithMany().HasForeignKey("CurrentRevisionId").OnDelete(DeleteBehavior.Restrict);
            });

        var sourceModel = modelRuntimeInitializer.Initialize(
            (IModel)sourceModelBuilder.Model, designTime: true, validationLogger: null);

        var targetModelBuilder = Fixture.TestHelpers.CreateConventionBuilder();
        var targetModel = modelRuntimeInitializer.Initialize(
            (IModel)targetModelBuilder.Model, designTime: true, validationLogger: null);

        var operations = modelDiffer.GetDifferences(sourceModel.GetRelationalModel(), targetModel.GetRelationalModel());

        try
        {
            await migrationsCommandExecutor.ExecuteNonQueryAsync(
                migrationsSqlGenerator.Generate(
                    modelDiffer.GetDifferences(null, sourceModel.GetRelationalModel()),
                    sourceModel),
                connection);

            await context.Database.ExecuteSqlRawAsync(
                """
PRAGMA foreign_keys = 0;
INSERT INTO "Owner" ("Id", "CurrentRevisionId") VALUES (1, 1);
INSERT INTO "Revision" ("Id", "OwnerId") VALUES (1, 1);
PRAGMA foreign_keys = 1;
""");

            await migrationsCommandExecutor.ExecuteNonQueryAsync(
                migrationsSqlGenerator.Generate(operations, targetModel),
                connection);

            var scaffoldedModel = databaseModelFactory.Create(
                context.Database.GetDbConnection(),
                new DatabaseModelFactoryOptions());

            Assert.Empty(scaffoldedModel.Tables);
        }
        finally
        {
            await Fixture.TestStore.CleanAsync(context);
        }
    }

    protected virtual async Task AssertNotSupportedAsync(Func<Task> action, string? message = null)
    {
        var ex = await Assert.ThrowsAsync<NotSupportedException>(action);
        if (message != null)
        {
            Assert.Equal(message, ex.Message);
        }
    }

    public class MigrationsSqliteFixture : MigrationsFixtureBase
    {
        protected override string StoreName
            => nameof(MigrationsSqliteTest);

        protected override ITestStoreFactory TestStoreFactory
            => SqliteTestStoreFactory.Instance;

        public override RelationalTestHelpers TestHelpers
            => SqliteTestHelpers.Instance;

        protected override IServiceCollection AddServices(IServiceCollection serviceCollection)
            => base.AddServices(serviceCollection)
                .AddScoped<IDatabaseModelFactory, SqliteDatabaseModelFactory>();
    }
}
