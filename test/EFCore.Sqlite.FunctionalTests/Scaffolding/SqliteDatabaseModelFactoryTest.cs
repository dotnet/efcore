// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Globalization;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore.Diagnostics.Internal;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using Microsoft.EntityFrameworkCore.Scaffolding.Metadata;
using Microsoft.EntityFrameworkCore.Sqlite.Design.Internal;
using Microsoft.EntityFrameworkCore.Sqlite.Diagnostics.Internal;
using Microsoft.EntityFrameworkCore.Sqlite.Internal;

// ReSharper disable InconsistentNaming
namespace Microsoft.EntityFrameworkCore.Scaffolding;

public class SqliteDatabaseModelFactoryTest : IClassFixture<SqliteDatabaseModelFactoryTest.SqliteDatabaseModelFixture>
{
    protected SqliteDatabaseModelFixture Fixture { get; }

    public SqliteDatabaseModelFactoryTest(SqliteDatabaseModelFixture fixture)
    {
        Fixture = fixture;
        Fixture.ListLoggerFactory.Clear();
    }

    private void Test(
        string createSql,
        IEnumerable<string> tables,
        IEnumerable<string> schemas,
        Action<DatabaseModel> asserter,
        string cleanupSql)
    {
        Fixture.TestStore.ExecuteNonQuery(createSql);

        try
        {
            // NOTE: You may need to update AddEntityFrameworkDesignTimeServices() too
            var services = new ServiceCollection()
                .AddSingleton<TypeMappingSourceDependencies>()
                .AddSingleton<RelationalTypeMappingSourceDependencies>()
                .AddSingleton<ValueConverterSelectorDependencies>()
                .AddSingleton<DiagnosticSource>(new DiagnosticListener(DbLoggerCategory.Name))
                .AddSingleton<ILoggingOptions, LoggingOptions>()
                .AddSingleton<LoggingDefinitions, SqliteLoggingDefinitions>()
                .AddSingleton(typeof(IDiagnosticsLogger<>), typeof(DiagnosticsLogger<>))
                .AddSingleton<IValueConverterSelector, ValueConverterSelector>()
                .AddSingleton<ILoggerFactory>(Fixture.ListLoggerFactory)
                .AddSingleton<IDbContextLogger, NullDbContextLogger>();

            new SqliteDesignTimeServices().ConfigureDesignTimeServices(services);
            new SqliteNetTopologySuiteDesignTimeServices().ConfigureDesignTimeServices(services);

            var databaseModelFactory = services
                .BuildServiceProvider() // No scope validation; design services only resolved once
                .GetRequiredService<IDatabaseModelFactory>();

            var databaseModel = databaseModelFactory.Create(
                Fixture.TestStore.ConnectionString,
                new DatabaseModelFactoryOptions(tables, schemas));
            Assert.NotNull(databaseModel);
            asserter(databaseModel);
        }
        finally
        {
            if (!string.IsNullOrEmpty(cleanupSql))
            {
                Fixture.TestStore.ExecuteNonQuery(cleanupSql);
            }
        }
    }

    private void Test(
        string createSql,
        IEnumerable<string> tables,
        IEnumerable<string> schemas,
        Action<DatabaseModel, IScaffoldingModelFactory> asserter,
        string cleanupSql)
    {
        Fixture.TestStore.ExecuteNonQuery(createSql);

        try
        {
            var serviceProvider = SqliteTestHelpers.Instance.CreateDesignServiceProvider().CreateScope().ServiceProvider;

            var databaseModel = serviceProvider.GetRequiredService<IDatabaseModelFactory>().Create(
                Fixture.TestStore.ConnectionString,
                new DatabaseModelFactoryOptions(tables, schemas));
            Assert.NotNull(databaseModel);
            asserter(databaseModel, serviceProvider.GetRequiredService<IScaffoldingModelFactory>());
        }
        finally
        {
            if (!string.IsNullOrEmpty(cleanupSql))
            {
                Fixture.TestStore.ExecuteNonQuery(cleanupSql);
            }
        }
    }

    #region FilteringSchemaTable

    [Fact]
    public void Filter_tables()
        => Test(
            @"
CREATE TABLE Everest ( id int );
CREATE TABLE Denali ( id int );",
            ["Everest"],
            [],
            dbModel =>
            {
                var table = Assert.Single(dbModel.Tables);

                // ReSharper disable once PossibleNullReferenceException
                Assert.Equal("Everest", table.Name);
            },
            @"
DROP TABLE Everest;
DROP TABLE Denali;");

    [Fact]
    public void Filter_tables_is_case_insensitive()
        => Test(
            @"
CREATE TABLE Everest ( id int );
CREATE TABLE Denali ( id int );",
            ["eVeReSt"],
            [],
            dbModel =>
            {
                var table = Assert.Single(dbModel.Tables);

                // ReSharper disable once PossibleNullReferenceException
                Assert.Equal("Everest", table.Name);
            },
            @"
DROP TABLE Everest;
DROP TABLE Denali;");

    #endregion

    #region Table

    [Fact]
    public void Create_tables()
        => Test(
            @"
CREATE TABLE Everest ( id int );
CREATE TABLE Denali ( id int );",
            [],
            [],
            dbModel => Assert.Collection(
                dbModel.Tables.OrderBy(t => t.Name),
                d => Assert.Equal("Denali", d.Name),
                e => Assert.Equal("Everest", e.Name)),
            @"
DROP TABLE Everest;
DROP TABLE Denali;");

    [Fact]
    public void Create_columns()
        => Test(
            @"
CREATE TABLE MountainsColumns (
    Id integer primary key,
    Name text NOT NULL
);",
            [],
            [],
            dbModel =>
            {
                var table = dbModel.Tables.Single();

                Assert.Equal(2, table.Columns.Count);
                Assert.All(
                    table.Columns, c => Assert.Equal("MountainsColumns", c.Table.Name));

                Assert.Single(table.Columns, c => c.Name == "Id");
                Assert.Single(table.Columns, c => c.Name == "Name");
            },
            "DROP TABLE MountainsColumns;");

    [Fact]
    public void Create_view_columns()
        => Test(
            @"
CREATE VIEW MountainsColumnsView
 AS
SELECT
 CAST(100 AS integer) AS Id,
 CAST('' AS text) AS Name;",
            [],
            [],
            dbModel =>
            {
                var table = Assert.IsType<DatabaseView>(dbModel.Tables.Single());

                Assert.Equal(2, table.Columns.Count);
                Assert.Null(table.PrimaryKey);
                Assert.All(
                    table.Columns, c => Assert.Equal("MountainsColumnsView", c.Table.Name));

                Assert.Single(table.Columns, c => c.Name == "Id");
                Assert.Single(table.Columns, c => c.Name == "Name");
            },
            "DROP VIEW MountainsColumnsView;");

    [Fact]
    public void Create_primary_key()
        => Test(
            "CREATE TABLE Place ( Id int PRIMARY KEY );",
            [],
            [],
            dbModel =>
            {
                var pk = Assert.IsType<DatabasePrimaryKey>(dbModel.Tables.Single().PrimaryKey);

                Assert.Equal("Place", pk.Table!.Name);
                Assert.Equal(
                    ["Id"], pk.Columns.Select(ic => ic.Name).ToList());
            },
            "DROP TABLE Place;");

    [Fact]
    public void Create_unique_constraints()
        => Test(
            @"
CREATE TABLE Place (
    Id int PRIMARY KEY,
    Name int UNIQUE,
    Location int
);

CREATE INDEX IX_Location_Name ON Place (Location, Name);",
            [],
            [],
            dbModel =>
            {
                var uniqueConstraint = Assert.Single(dbModel.Tables.Single().UniqueConstraints);

                // ReSharper disable once PossibleNullReferenceException
                Assert.Equal("Place", uniqueConstraint.Table.Name);
                Assert.Equal(
                    ["Name"], uniqueConstraint.Columns.Select(ic => ic.Name).ToList());
            },
            "DROP TABLE Place;");

    [Fact]
    public void Create_indexes()
        => Test(
            @"
CREATE TABLE IndexTable (
    Id int,
    Name int,
    IndexProperty int
);

CREATE INDEX IX_NAME on IndexTable ( Name );
CREATE INDEX IX_INDEX on IndexTable ( IndexProperty );",
            [],
            [],
            dbModel =>
            {
                var table = dbModel.Tables.Single();

                Assert.Equal(2, table.Indexes.Count);
                Assert.All(
                    table.Indexes, c => Assert.Equal("IndexTable", c.Table!.Name));

                Assert.Single(table.Indexes, c => c.Name == "IX_NAME");
                Assert.Single(table.Indexes, c => c.Name == "IX_INDEX");
            },
            "DROP TABLE IndexTable;");

    [Fact]
    public void Create_foreign_keys()
        => Test(
            @"
CREATE TABLE PrincipalTable (
    Id int PRIMARY KEY
);

CREATE TABLE FirstDependent (
    Id int PRIMARY KEY,
    ForeignKeyId int,
    FOREIGN KEY (ForeignKeyId) REFERENCES PrincipalTable(Id) ON DELETE CASCADE
);

CREATE TABLE SecondDependent (
    Id int PRIMARY KEY,
    FOREIGN KEY (Id) REFERENCES PrincipalTable(Id) ON DELETE NO ACTION
);",
            [],
            [],
            dbModel =>
            {
                var firstFk = Assert.Single(dbModel.Tables.Single(t => t.Name == "FirstDependent").ForeignKeys);

                // ReSharper disable once PossibleNullReferenceException
                Assert.Equal("FirstDependent", firstFk.Table.Name);
                Assert.Equal("PrincipalTable", firstFk.PrincipalTable.Name);
                Assert.Equal(
                    ["ForeignKeyId"], firstFk.Columns.Select(ic => ic.Name).ToList());
                Assert.Equal(
                    ["Id"], firstFk.PrincipalColumns.Select(ic => ic.Name).ToList());
                Assert.Equal(ReferentialAction.Cascade, firstFk.OnDelete);

                var secondFk = Assert.Single(dbModel.Tables.Single(t => t.Name == "SecondDependent").ForeignKeys);

                // ReSharper disable once PossibleNullReferenceException
                Assert.Equal("SecondDependent", secondFk.Table.Name);
                Assert.Equal("PrincipalTable", secondFk.PrincipalTable.Name);
                Assert.Equal(
                    ["Id"], secondFk.Columns.Select(ic => ic.Name).ToList());
                Assert.Equal(
                    ["Id"], secondFk.PrincipalColumns.Select(ic => ic.Name).ToList());
                Assert.Equal(ReferentialAction.NoAction, secondFk.OnDelete);
            },
            @"
DROP TABLE SecondDependent;
DROP TABLE FirstDependent;
DROP TABLE PrincipalTable;");

    [Fact]
    public void Create_composite_foreign_key_with_default_columns()
        => Test(
            @"
                    CREATE TABLE MinimalFKTest1 (
                        Id1 INTEGER,
                        Id2 INTEGER,
                        Id3 INTEGER,
                        PRIMARY KEY (Id2, Id3, Id1)
                    );

                    CREATE TABLE MinimalFKTest2 (
                        Id3 INTEGER,
                        Id2 INTEGER,
                        Id1 INTEGER,
                        FOREIGN KEY (Id3, Id1, Id2) REFERENCES MinimalFKTest1
                    )
                ",
            [],
            [],
            dbModel =>
            {
                Assert.Equal(2, dbModel.Tables.Count);

                var table = dbModel.Tables.Single(t => t.Name == "MinimalFKTest2");

                var foreignKey = Assert.Single(table.ForeignKeys);
                Assert.Equal(["Id3", "Id1", "Id2"], foreignKey.Columns.Select(c => c.Name));
                Assert.Equal("MinimalFKTest1", foreignKey.PrincipalTable.Name);
                Assert.Equal(["Id2", "Id3", "Id1"], foreignKey.PrincipalColumns.Select(c => c.Name));
            },
            @"
                    DROP TABLE MinimalFKTest2;
                    DROP TABLE MinimalFKTest1;
                ");

    [Fact]
    public void EF_internal_tables_are_not_scaffolded()
        => Test(
            @"
CREATE TABLE ""__EFMigrationsLock"" ( ""Id"" INTEGER NOT NULL PRIMARY KEY, ""Timestamp"" TEXT NOT NULL );
CREATE TABLE ""MyTable"" ( ""Id"" INTEGER NOT NULL PRIMARY KEY );",
            [],
            [],
            dbModel =>
            {
                var table = Assert.Single(dbModel.Tables);
                Assert.Equal("MyTable", table.Name);
            },
            @"
                    DROP TABLE ""__EFMigrationsLock"";
                    DROP TABLE ""MyTable"";
                ");

    #endregion

    #region ColumnFacets

    [Fact]
    public void Column_storetype_is_set()
        => Test(
            @"
CREATE TABLE StoreType (
    IntegerProperty integer,
    RealProperty real,
    TextProperty text,
    BlobProperty blob,
    RandomProperty randomType
);",
            [],
            [],
            dbModel =>
            {
                var columns = dbModel.Tables.Single().Columns;

                Assert.Equal("integer", columns.Single(c => c.Name == "IntegerProperty").StoreType, ignoreCase: true);
                Assert.Equal("real", columns.Single(c => c.Name == "RealProperty").StoreType, ignoreCase: true);
                Assert.Equal("text", columns.Single(c => c.Name == "TextProperty").StoreType, ignoreCase: true);
                Assert.Equal("blob", columns.Single(c => c.Name == "BlobProperty").StoreType, ignoreCase: true);
                Assert.Equal("randomType", columns.Single(c => c.Name == "RandomProperty").StoreType);
            },
            "DROP TABLE StoreType;");

    [Theory, InlineData("BIT", typeof(bool)), InlineData("BIT(1)", typeof(bool)), InlineData("BOOL", typeof(bool)),
     InlineData("BOOLEAN", typeof(bool)), InlineData("LOGICAL", typeof(bool)), InlineData("YESNO", typeof(bool)),
     InlineData("TINYINT", typeof(byte)), InlineData("UINT8", typeof(byte)), InlineData("UNSIGNEDINTEGER8", typeof(byte)),
     InlineData("BYTE", typeof(byte)), InlineData("SMALLINT", typeof(short)), InlineData("INT16", typeof(short)),
     InlineData("INTEGER16", typeof(short)), InlineData("SHORT", typeof(short)), InlineData("MEDIUMINT", typeof(int)),
     InlineData("INT", typeof(int)), InlineData("INT32", typeof(int)), InlineData("INTEGER", typeof(int)),
     InlineData("INTEGER32", typeof(int)), InlineData("BIGINT", null), InlineData("INT64", null), InlineData("INTEGER64", null),
     InlineData("LONG", null), InlineData("TINYSINT", typeof(sbyte)), InlineData("INT8", typeof(sbyte)),
     InlineData("INTEGER8", typeof(sbyte)), InlineData("SBYTE", typeof(sbyte)), InlineData("SMALLUINT", typeof(ushort)),
     InlineData("UINT16", typeof(ushort)), InlineData("UNSIGNEDINTEGER16", typeof(ushort)), InlineData("USHORT", typeof(ushort)),
     InlineData("MEDIUMUINT", typeof(uint)), InlineData("UINT", typeof(uint)), InlineData("UINT32", typeof(uint)),
     InlineData("UNSIGNEDINTEGER32", typeof(uint)), InlineData("BIGUINT", typeof(ulong)), InlineData("UINT64", typeof(ulong)),
     InlineData("UNSIGNEDINTEGER", typeof(ulong)), InlineData("UNSIGNEDINTEGER64", typeof(ulong)), InlineData("ULONG", typeof(ulong)),
     InlineData("REAL", null), InlineData("DOUBLE", null), InlineData("FLOAT", null), InlineData("SINGLE", typeof(float)),
     InlineData("TEXT", null), InlineData("NTEXT", null), InlineData("CHAR(1)", null), InlineData("NCHAR(1)", null),
     InlineData("VARCHAR(1)", null), InlineData("VARCHAR2(1)", null), InlineData("NVARCHAR(1)", null), InlineData("CLOB", null),
     InlineData("STRING", typeof(string)), InlineData("JSON", typeof(string)), InlineData("XML", typeof(string)),
     InlineData("DATEONLY", typeof(DateOnly)), InlineData("DATE", typeof(DateTime)), InlineData("DATETIME", typeof(DateTime)),
     InlineData("DATETIME2", typeof(DateTime)), InlineData("SMALLDATE", typeof(DateTime)), InlineData("TIMESTAMP(7)", typeof(DateTime)),
     InlineData("DATETIMEOFFSET", typeof(DateTimeOffset)), InlineData("CURRENCY", typeof(decimal)),
     InlineData("DECIMAL(18, 0)", typeof(decimal)), InlineData("MONEY", typeof(decimal)), InlineData("SMALLMONEY", typeof(decimal)),
     InlineData("NUMBER(18, 0)", typeof(decimal)), InlineData("NUMERIC(18, 0)", typeof(decimal)), InlineData("GUID", typeof(Guid)),
     InlineData("UNIQUEIDENTIFIER", typeof(Guid)), InlineData("UUID", typeof(Guid)), InlineData("TIMEONLY", typeof(TimeOnly)),
     InlineData("TIME(7)", typeof(TimeSpan)), InlineData("TIMESPAN", typeof(TimeSpan)), InlineData("BLOB", null),
     InlineData("BINARY(10)", null), InlineData("VARBINARY(10)", null), InlineData("IMAGE", null), InlineData("RAW(10)", null),
     InlineData("GEOMETRY", null), InlineData("GEOMETRYZ", null), InlineData("GEOMETRYM", null), InlineData("GEOMETRYZM", null),
     InlineData("GEOMETRYCOLLECTION", null), InlineData("GEOMETRYCOLLECTIONZ", null), InlineData("GEOMETRYCOLLECTIONM", null),
     InlineData("GEOMETRYCOLLECTIONZM", null), InlineData("LINESTRING", null), InlineData("LINESTRINGZ", null),
     InlineData("LINESTRINGM", null), InlineData("LINESTRINGZM", null), InlineData("MULTILINESTRING", null),
     InlineData("MULTILINESTRINGZ", null), InlineData("MULTILINESTRINGM", null), InlineData("MULTILINESTRINGZM", null),
     InlineData("MULTIPOINT", null), InlineData("MULTIPOINTZ", null), InlineData("MULTIPOINTM", null), InlineData("MULTIPOINTZM", null),
     InlineData("MULTIPOLYGON", null), InlineData("MULTIPOLYGONZ", null), InlineData("MULTIPOLYGONM", null),
     InlineData("MULTIPOLYGONZM", null), InlineData("POINT", null), InlineData("POINTZ", null), InlineData("POINTM", null),
     InlineData("POINTZM", null), InlineData("POLYGON", null), InlineData("POLYGONZ", null), InlineData("POLYGONM", null),
     InlineData("POLYGONZM", null)]
    public void Column_ClrType_is_set_when_no_data(string storeType, Type? expected)
        => Test(
            $@"
CREATE TABLE ClrType (
    EmptyColumn {storeType}
);",
            [],
            [],
            model =>
            {
                var table = Assert.Single(model.Tables);
                var column = Assert.Single(table.Columns);
                Assert.Equal(expected, (Type?)column[ScaffoldingAnnotationNames.ClrType]);
            },
            "DROP TABLE ClrType");

    [Theory, InlineData("INTEGER", "1", typeof(int)), InlineData("INTEGER", "2147483648", null),
     InlineData("BIT", "1", typeof(bool)), InlineData("TINYINT", "1", typeof(byte)), InlineData("SMALLINT", "1", typeof(short)),
     InlineData("BIGINT", "1", null), InlineData("INT8", "1", typeof(sbyte)), InlineData("UINT16", "1", typeof(ushort)),
     InlineData("UINT", "1", typeof(uint)), InlineData("UINT64", "1", typeof(ulong)), InlineData("UINT64", "-1", typeof(ulong)),
     InlineData("REAL", "0.1", null), InlineData("SINGLE", "0.1", typeof(float)), InlineData("TEXT", "'A'", null),
     InlineData("TEXT", "'2023-01-20'", typeof(DateOnly)), InlineData("TEXT", "'2023-01-20 13:37:00'", typeof(DateTime)),
     InlineData("TEXT", "'2023-01-20 13:42:00-08:00'", typeof(DateTimeOffset)), InlineData("TEXT", "'0.1'", typeof(decimal)),
     InlineData("DECIMAL", "'0.1'", typeof(decimal)), InlineData("TEXT", "'00000000-0000-0000-0000-000000000000'", typeof(Guid)),
     InlineData("TEXT", "'13:44:00'", typeof(TimeSpan)), InlineData("TIMEONLY", "'14:34:00'", typeof(TimeOnly)),
     InlineData("BLOB", "x'01'", null), InlineData(
         "GEOMETRY",
         "x'00010000000000000000000000000000000000000000000000000000000000000000000000007C0100000000000000000000000000000000000000FE'",
         null), InlineData(
         "POINT",
         "x'00010000000000000000000000000000000000000000000000000000000000000000000000007C0100000000000000000000000000000000000000FE'",
         null)]
    public void Column_ClrType_is_set_when_data(string storeType, string value, Type? expected)
        => Test(
            $@"
CREATE TABLE IF NOT EXISTS ClrTypeWithData (
    ColumnWithData {storeType}
);

INSERT INTO ClrTypeWithData VALUES ({value});",
            [],
            [],
            model =>
            {
                var table = Assert.Single(model.Tables);
                var column = Assert.Single(table.Columns);
                Assert.Equal(expected, (Type?)column[ScaffoldingAnnotationNames.ClrType]);
            },
            "DROP TABLE ClrTypeWithData");

    [Theory, InlineData("INTEGER", "0.1", typeof(double)), InlineData("BIT", "2", typeof(int)),
     InlineData("TINYINT", "-1", typeof(int)), InlineData("TINYINT", "256", typeof(int)), InlineData("SMALLINT", "32768", typeof(int)),
     InlineData("MEDIUMINT", "2147483648", null), InlineData("INT8", "128", typeof(int)), InlineData("UINT16", "-1", typeof(int)),
     InlineData("UINT16", "65536", typeof(int)), InlineData("UINT", "4294967296", null), InlineData("REAL", "'A'", null),
     InlineData("SINGLE", "3.402824E+38", typeof(double)), InlineData("TEXT", "x'00'", typeof(byte[])),
     InlineData("DATE", "'A'", typeof(string)), InlineData("DATEONLY", "'A'", typeof(string)),
     InlineData("DATETIME", "'A'", typeof(string)), InlineData("DATETIMEOFFSET", "'A'", typeof(string)),
     InlineData("DECIMAL", "'A'", typeof(string)), InlineData("DECIMAL", "0.1", typeof(decimal)), InlineData("GUID", "'A'", typeof(string)),
     InlineData("TIME", "'A'", typeof(string)), InlineData("TIMEONLY", "'A'", typeof(string)),
     InlineData("TIMEONLY", "'24:00:00'", typeof(TimeSpan)), InlineData("BLOB", "1", null), InlineData("GEOMETRY", "1", null),
     InlineData("POINT", "1", null)]
    public void Column_ClrType_is_set_when_insane(string storeType, string value, Type? expected)
        => Test(
            $@"
CREATE TABLE IF NOT EXISTS ClrTypeWithData (
    ColumnWithData {storeType}
);

INSERT INTO ClrTypeWithData VALUES ({value});",
            [],
            [],
            model =>
            {
                var table = Assert.Single(model.Tables);
                var column = Assert.Single(table.Columns);
                Assert.Equal(expected, (Type?)column[ScaffoldingAnnotationNames.ClrType]);
            },
            "DROP TABLE ClrTypeWithData");

    [Fact]
    public void Column_nullability_is_set()
        => Test(
            @"
CREATE TABLE Nullable (
    Id int,
    NullableInt int NULL,
    NonNullString text NOT NULL
);",
            [],
            [],
            dbModel =>
            {
                var columns = dbModel.Tables.Single().Columns;

                Assert.True(columns.Single(c => c.Name == "NullableInt").IsNullable);
                Assert.False(columns.Single(c => c.Name == "NonNullString").IsNullable);
            },
            "DROP TABLE Nullable;");

    [Fact]
    public void Column_default_value_is_set()
        => Test(
            @"
CREATE TABLE DefaultValue (
    Id int,
    SomeText text DEFAULT 'Something',
    RealColumn real DEFAULT 3.14,
    Created datetime DEFAULT('October 20, 2015 11am')
);",
            [],
            [],
            dbModel =>
            {
                var columns = dbModel.Tables.Single().Columns;

                Assert.Equal("'Something'", columns.Single(c => c.Name == "SomeText").DefaultValueSql);
                Assert.Equal("3.14", columns.Single(c => c.Name == "RealColumn").DefaultValueSql);
                Assert.Equal("'October 20, 2015 11am'", columns.Single(c => c.Name == "Created").DefaultValueSql);
            },
            "DROP TABLE DefaultValue;");

    [Fact]
    public void Column_computed_column_sql_is_set()
        => Test(
            @"
CREATE TABLE ComputedColumnSql (
    Id int,
    GeneratedColumn AS (1 + 2),
    GeneratedColumnStored AS (1 + 2) STORED
);",
            [],
            [],
            dbModel =>
            {
                var columns = dbModel.Tables.Single().Columns;

                var generatedColumn = columns.Single(c => c.Name == "GeneratedColumn");
                Assert.NotNull(generatedColumn.ComputedColumnSql);
                Assert.Null(generatedColumn.IsStored);

                var generatedColumnStored = columns.Single(c => c.Name == "GeneratedColumnStored");
                Assert.NotNull(generatedColumnStored.ComputedColumnSql);
                Assert.True(generatedColumnStored.IsStored);
            },
            "DROP TABLE ComputedColumnSql;");

    [Fact]
    public void Simple_int_literals_are_parsed_for_HasDefaultValue()
        => Test(
            @"
CREATE TABLE MyTable (
    Id int,
    A int DEFAULT -1,
    B int DEFAULT 0,
    C int DEFAULT (0),
    D int DEFAULT (-2),
    E int DEFAULT ( 2),
    F int DEFAULT (3 ),
    G int DEFAULT ((4)));

INSERT INTO MyTable VALUES (1, 1, 1, 1, 1, 1, 1, 1);",
            [],
            [],
            dbModel =>
            {
                var columns = dbModel.Tables.Single().Columns;

                var column = columns.Single(c => c.Name == "A");
                Assert.Equal("-1", column.DefaultValueSql);
                Assert.Equal(-1, column.DefaultValue);

                column = columns.Single(c => c.Name == "B");
                Assert.Equal("0", column.DefaultValueSql);
                Assert.Equal(0, column.DefaultValue);

                column = columns.Single(c => c.Name == "C");
                Assert.Equal("0", column.DefaultValueSql);
                Assert.Equal(0, column.DefaultValue);

                column = columns.Single(c => c.Name == "D");
                Assert.Equal("-2", column.DefaultValueSql);
                Assert.Equal(-2, column.DefaultValue);

                column = columns.Single(c => c.Name == "E");
                Assert.Equal("2", column.DefaultValueSql);
                Assert.Equal(2, column.DefaultValue);

                column = columns.Single(c => c.Name == "F");
                Assert.Equal("3", column.DefaultValueSql);
                Assert.Equal(3, column.DefaultValue);

                column = columns.Single(c => c.Name == "G");
                Assert.Equal("(4)", column.DefaultValueSql);
                Assert.Equal(4, column.DefaultValue);
            },
            "DROP TABLE MyTable;");

    [Fact]
    public void Simple_short_literals_are_parsed_for_HasDefaultValue()
        => Test(
            @"
CREATE TABLE MyTable (
    Id int,
    A smallint DEFAULT -1,
    B smallint DEFAULT (0));

INSERT INTO MyTable VALUES (1, 1, 1);",
            [],
            [],
            dbModel =>
            {
                var columns = dbModel.Tables.Single().Columns;

                var column = columns.Single(c => c.Name == "A");
                Assert.Equal("-1", column.DefaultValueSql);
                Assert.Equal((short)-1, column.DefaultValue);

                column = columns.Single(c => c.Name == "B");
                Assert.Equal("0", column.DefaultValueSql);
                Assert.Equal((short)0, column.DefaultValue);
            },
            "DROP TABLE MyTable;");

    [Fact]
    public void Simple_long_literals_are_parsed_for_HasDefaultValue()
        => Test(
            @$"
CREATE TABLE MyTable (
    Id int,
    A bigint DEFAULT -1,
    B bigint DEFAULT (0));

INSERT INTO MyTable VALUES (1, {long.MaxValue}, {long.MaxValue});",
            [],
            [],
            dbModel =>
            {
                var columns = dbModel.Tables.Single().Columns;

                var column = columns.Single(c => c.Name == "A");
                Assert.Equal("-1", column.DefaultValueSql);
                Assert.Equal((long)-1, column.DefaultValue);

                column = columns.Single(c => c.Name == "B");
                Assert.Equal("0", column.DefaultValueSql);
                Assert.Equal((long)0, column.DefaultValue);
            },
            "DROP TABLE MyTable;");

    [Fact]
    public void Simple_byte_literals_are_parsed_for_HasDefaultValue()
        => Test(
            @"
CREATE TABLE MyTable (
    Id int,
    A tinyint DEFAULT 1,
    B tinyint DEFAULT (0));

INSERT INTO MyTable VALUES (1, 1, 1);",
            [],
            [],
            dbModel =>
            {
                var columns = dbModel.Tables.Single().Columns;

                var column = columns.Single(c => c.Name == "A");
                Assert.Equal("1", column.DefaultValueSql);
                Assert.Equal((byte)1, column.DefaultValue);

                column = columns.Single(c => c.Name == "B");
                Assert.Equal("0", column.DefaultValueSql);
                Assert.Equal((byte)0, column.DefaultValue);
            },
            "DROP TABLE MyTable;");

    [Fact]
    public void Simple_double_literals_are_parsed_for_HasDefaultValue()
        => Test(
            @"
CREATE TABLE MyTable (
    Id int,
    A float DEFAULT -1.1111,
    B float DEFAULT (0.0),
    C float DEFAULT (1.1000000000000001e+000));

INSERT INTO MyTable VALUES (1, 1.1, 1.2, 1.3);",
            [],
            [],
            dbModel =>
            {
                var columns = dbModel.Tables.Single().Columns;

                var column = columns.Single(c => c.Name == "A");
                Assert.Equal("-1.1111", column.DefaultValueSql);
                Assert.Equal(-1.1111, (double)column.DefaultValue!, 3);

                column = columns.Single(c => c.Name == "B");
                Assert.Equal("0.0", column.DefaultValueSql);
                Assert.Equal(0, (double)column.DefaultValue!, 3);

                column = columns.Single(c => c.Name == "C");
                Assert.Equal("1.1000000000000001e+000", column.DefaultValueSql);
                Assert.Equal(1.1000000000000001e+000, (double)column.DefaultValue!, 3);
            },
            "DROP TABLE MyTable;");

    [Fact]
    public void Simple_float_literals_are_parsed_for_HasDefaultValue()
        => Test(
            @"
CREATE TABLE MyTable (
    Id int,
    A single DEFAULT -1.1111,
    B single DEFAULT (0.0),
    C single DEFAULT (1.1000000000000001e+000));

INSERT INTO MyTable VALUES (1, '1.1', '1.2', '1.3');",
            [],
            [],
            dbModel =>
            {
                var columns = dbModel.Tables.Single().Columns;

                var column = columns.Single(c => c.Name == "A");
                Assert.Equal("-1.1111", column.DefaultValueSql);
                Assert.Equal((float)-1.1111, (float)column.DefaultValue!, 0.01);

                column = columns.Single(c => c.Name == "B");
                Assert.Equal("0.0", column.DefaultValueSql);
                Assert.Equal(0, (float)column.DefaultValue!, 0.01);

                column = columns.Single(c => c.Name == "C");
                Assert.Equal("1.1000000000000001e+000", column.DefaultValueSql);
                Assert.Equal((float)1.1000000000000001e+000, (float)column.DefaultValue!, 0.01);
            },
            "DROP TABLE MyTable;");

    [Fact]
    public void Simple_decimal_literals_are_parsed_for_HasDefaultValue()
        => Test(
            @"
CREATE TABLE MyTable (
    Id int,
    A decimal DEFAULT '-1.1111',
    B decimal DEFAULT ('0.0'),
    C decimal DEFAULT ('0'),
    D decimal DEFAULT ('10.0'));

INSERT INTO MyTable VALUES (1, '1.1', '1.2', '1.3', '1.4');",
            [],
            [],
            dbModel =>
            {
                var columns = dbModel.Tables.Single().Columns;

                var column = columns.Single(c => c.Name == "A");
                Assert.Equal("'-1.1111'", column.DefaultValueSql);
                Assert.Equal(-1.1111m, column.DefaultValue);

                column = columns.Single(c => c.Name == "B");
                Assert.Equal("'0.0'", column.DefaultValueSql);
                Assert.Equal((decimal)0, column.DefaultValue);

                column = columns.Single(c => c.Name == "C");
                Assert.Equal("'0'", column.DefaultValueSql);
                Assert.Equal((decimal)0, column.DefaultValue);

                column = columns.Single(c => c.Name == "D");
                Assert.Equal("'10.0'", column.DefaultValueSql);
                Assert.Equal((decimal)10, column.DefaultValue);
            },
            "DROP TABLE MyTable;");

    [Fact]
    public void Simple_decimal_literals_are_parsed_for_HasDefaultValue_with_Danish_locale()
    {
        var culture = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("da-DK");

            Test(
                @"
CREATE TABLE MyTable (
    Id int,
    A decimal DEFAULT '-1.1111',
    B decimal DEFAULT ('0.0'),
    C decimal DEFAULT ('0'),
    D decimal DEFAULT ('10.0'));

INSERT INTO MyTable VALUES (1, '1.1', '1.2', '1.3', '1.4');",
                [],
                [],
                dbModel =>
                {
                    var columns = dbModel.Tables.Single().Columns;

                    var column = columns.Single(c => c.Name == "A");
                    Assert.Equal("'-1.1111'", column.DefaultValueSql);
                    Assert.Equal(-1.1111m, column.DefaultValue);

                    column = columns.Single(c => c.Name == "B");
                    Assert.Equal("'0.0'", column.DefaultValueSql);
                    Assert.Equal((decimal)0, column.DefaultValue);

                    column = columns.Single(c => c.Name == "C");
                    Assert.Equal("'0'", column.DefaultValueSql);
                    Assert.Equal((decimal)0, column.DefaultValue);

                    column = columns.Single(c => c.Name == "D");
                    Assert.Equal("'10.0'", column.DefaultValueSql);
                    Assert.Equal((decimal)10, column.DefaultValue);
                },
                "DROP TABLE MyTable;");
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Fact]
    public void Simple_bool_literals_are_parsed_for_HasDefaultValue()
        => Test(
            @"
CREATE TABLE MyTable (
    Id int,
    A bit DEFAULT 0,
    B bit DEFAULT 1,
    C bit DEFAULT (0),
    D bit DEFAULT (1));

INSERT INTO MyTable VALUES (1, 1, 1, 1, 1);",
            [],
            [],
            dbModel =>
            {
                var columns = dbModel.Tables.Single().Columns;

                var column = columns.Single(c => c.Name == "A");
                Assert.Equal("0", column.DefaultValueSql);
                Assert.Equal(false, column.DefaultValue);

                column = columns.Single(c => c.Name == "B");
                Assert.Equal("1", column.DefaultValueSql);
                Assert.Equal(true, column.DefaultValue);

                column = columns.Single(c => c.Name == "C");
                Assert.Equal("0", column.DefaultValueSql);
                Assert.Equal(false, column.DefaultValue);

                column = columns.Single(c => c.Name == "D");
                Assert.Equal("1", column.DefaultValueSql);
                Assert.Equal(true, column.DefaultValue);
            },
            "DROP TABLE MyTable;");

    [Fact]
    public void Simple_DateTime_literals_are_parsed_for_HasDefaultValue()
        => Test(
            @"
CREATE TABLE MyTable (
    Id int,
    A datetime DEFAULT '1973-09-03T12:00:01.0020000',
    B datetime2 DEFAULT ('1968-10-23'));

INSERT INTO MyTable VALUES (1, '2023-01-20 13:37:00', '2023-01-20 13:37:00');",
            [],
            [],
            dbModel =>
            {
                var columns = dbModel.Tables.Single().Columns;

                var column = columns.Single(c => c.Name == "A");
                Assert.Equal("'1973-09-03T12:00:01.0020000'", column.DefaultValueSql);
                Assert.Equal(new DateTime(1973, 9, 3, 12, 0, 1, 2, DateTimeKind.Unspecified), column.DefaultValue);

                column = columns.Single(c => c.Name == "B");
                Assert.Equal("'1968-10-23'", column.DefaultValueSql);
                Assert.Equal(new DateTime(1968, 10, 23, 0, 0, 0, 0, DateTimeKind.Unspecified), column.DefaultValue);
            },
            "DROP TABLE MyTable;");

    [Fact]
    public void Non_literal_or_non_parsable_DateTime_default_values_are_passed_through()
        => Test(
            @"
CREATE TABLE MyTable (
    Id int,
    A datetime2 DEFAULT CURRENT_TIMESTAMP,
    B datetime DEFAULT CURRENT_DATE);

INSERT INTO MyTable VALUES (1, '2023-01-20 13:37:00', '2023-01-20 13:37:00');",
            [],
            [],
            dbModel =>
            {
                var columns = dbModel.Tables.Single().Columns;

                var column = columns.Single(c => c.Name == "A");
                Assert.Equal("CURRENT_TIMESTAMP", column.DefaultValueSql);
                Assert.Null(column.FindAnnotation(RelationalAnnotationNames.DefaultValue));

                column = columns.Single(c => c.Name == "B");
                Assert.Equal("CURRENT_DATE", column.DefaultValueSql);
                Assert.Null(column.FindAnnotation(RelationalAnnotationNames.DefaultValue));
            },
            "DROP TABLE MyTable;");

    [Fact]
    public void Simple_DateOnly_literals_are_parsed_for_HasDefaultValue()
        => Test(
            @"
CREATE TABLE MyTable (
    Id int,
    A date DEFAULT ('1968-10-23'),
    B date DEFAULT (('1973-09-03T01:02:03')));

INSERT INTO MyTable VALUES (1, '2023-01-20', '2023-01-20');",
            [],
            [],
            dbModel =>
            {
                var columns = dbModel.Tables.Single().Columns;

                var column = columns.Single(c => c.Name == "A");
                Assert.Equal("'1968-10-23'", column.DefaultValueSql);
                Assert.Equal(new DateOnly(1968, 10, 23), column.DefaultValue);

                column = columns.Single(c => c.Name == "B");
                Assert.Equal("('1973-09-03T01:02:03')", column.DefaultValueSql);
                Assert.Equal(new DateOnly(1973, 9, 3), column.DefaultValue);
            },
            "DROP TABLE MyTable;");

    [Fact]
    public void Simple_TimeOnly_literals_are_parsed_for_HasDefaultValue()
        => Test(
            @"
CREATE TABLE MyTable (
    Id int,
    A timeonly DEFAULT ('12:00:01.0020000'));

INSERT INTO MyTable VALUES (1, '13:37:00.0000000');",
            [],
            [],
            dbModel =>
            {
                var columns = dbModel.Tables.Single().Columns;

                var column = columns.Single(c => c.Name == "A");
                Assert.Equal("'12:00:01.0020000'", column.DefaultValueSql);
                Assert.Equal(new TimeOnly(12, 0, 1, 2), column.DefaultValue);
            },
            "DROP TABLE MyTable;");

    [Fact]
    public void Simple_DateTimeOffset_literals_are_parsed_for_HasDefaultValue()
        => Test(
            @"
CREATE TABLE MyTable (
    Id int,
    A datetimeoffset DEFAULT ('1973-09-03T12:00:01.0000000+10:00'));

INSERT INTO MyTable VALUES (1, '1973-09-03 12:00:01.0000000+10:00');",
            [],
            [],
            dbModel =>
            {
                var columns = dbModel.Tables.Single().Columns;

                var column = columns.Single(c => c.Name == "A");
                Assert.Equal("'1973-09-03T12:00:01.0000000+10:00'", column.DefaultValueSql);
                Assert.Equal(
                    new DateTimeOffset(new DateTime(1973, 9, 3, 12, 0, 1, 0, DateTimeKind.Unspecified), new TimeSpan(0, 10, 0, 0, 0)),
                    column.DefaultValue);
            },
            "DROP TABLE MyTable;");

    [Fact]
    public void Simple_date_and_time_literals_are_parsed_for_HasDefaultValue_with_Persian_locale()
    {
        var culture = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("fa-IR");

            Test(
                @"
CREATE TABLE MyTable (
    Id int,
    A datetime DEFAULT ('1968-10-23 12:00:01'),
    B date DEFAULT ('1968-10-23'),
    C datetimeoffset DEFAULT ('1973-09-03 12:00:01+10:00'));

INSERT INTO MyTable VALUES (1, '2023-01-20 13:37:00', '2023-01-20', '1973-09-03 12:00:01+10:00');",
                [],
                [],
                dbModel =>
                {
                    var columns = dbModel.Tables.Single().Columns;

                    var column = columns.Single(c => c.Name == "A");
                    Assert.Equal("'1968-10-23 12:00:01'", column.DefaultValueSql);
                    Assert.Equal(new DateTime(1968, 10, 23, 12, 0, 1, 0, DateTimeKind.Unspecified), column.DefaultValue);

                    column = columns.Single(c => c.Name == "B");
                    Assert.Equal("'1968-10-23'", column.DefaultValueSql);
                    Assert.Equal(new DateOnly(1968, 10, 23), column.DefaultValue);

                    column = columns.Single(c => c.Name == "C");
                    Assert.Equal("'1973-09-03 12:00:01+10:00'", column.DefaultValueSql);
                    Assert.Equal(
                        new DateTimeOffset(new DateTime(1973, 9, 3, 12, 0, 1, 0, DateTimeKind.Unspecified), new TimeSpan(0, 10, 0, 0, 0)),
                        column.DefaultValue);
                },
                "DROP TABLE MyTable;");
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Fact]
    public void Simple_Guid_literals_are_parsed_for_HasDefaultValue()
        => Test(
            @"
CREATE TABLE MyTable (
    Id int,
    A uniqueidentifier DEFAULT ('0E984725-C51C-4BF4-9960-E1C80E27ABA0'));

INSERT INTO MyTable VALUES (1, '993CDD7A-F4DF-4C5E-A810-8F51A11E9B6D');",
            [],
            [],
            dbModel =>
            {
                var columns = dbModel.Tables.Single().Columns;

                var column = columns.Single(c => c.Name == "A");
                Assert.Equal("'0E984725-C51C-4BF4-9960-E1C80E27ABA0'", column.DefaultValueSql);
                Assert.Equal(new Guid("0E984725-C51C-4BF4-9960-E1C80E27ABA0"), column.DefaultValue);
            },
            "DROP TABLE MyTable;");

    [Fact]
    public void Simple_string_literals_are_parsed_for_HasDefaultValue()
        => Test(
            @"
CREATE TABLE MyTable (
    Id int,
    A nvarchar DEFAULT 'Hot',
    B varchar DEFAULT ('Buttered'),
    C character(100) DEFAULT (''),
    D text DEFAULT (''),
    E nvarchar(100) DEFAULT  ( ' Toast! '));

INSERT INTO MyTable VALUES (1, 'A', 'Tale', 'Of', 'Two', 'Cities');",
            [],
            [],
            dbModel =>
            {
                var columns = dbModel.Tables.Single().Columns;

                var column = columns.Single(c => c.Name == "A");
                Assert.Equal("'Hot'", column.DefaultValueSql);
                Assert.Equal("Hot", column.DefaultValue);

                column = columns.Single(c => c.Name == "B");
                Assert.Equal("'Buttered'", column.DefaultValueSql);
                Assert.Equal("Buttered", column.DefaultValue);

                column = columns.Single(c => c.Name == "C");
                Assert.Equal("''", column.DefaultValueSql);
                Assert.Equal("", column.DefaultValue);

                column = columns.Single(c => c.Name == "D");
                Assert.Equal("''", column.DefaultValueSql);
                Assert.Equal("", column.DefaultValue);

                column = columns.Single(c => c.Name == "E");
                Assert.Equal("' Toast! '", column.DefaultValueSql);
                Assert.Equal(" Toast! ", column.DefaultValue);
            },
            "DROP TABLE MyTable;");

    [Fact]
    public void String_literals_with_escaped_quotes_are_unescaped_for_HasDefaultValue()
        => Test(
            @"
CREATE TABLE MyTable (
    Id int,
    A nvarchar DEFAULT 'It''s',
    B varchar DEFAULT ('O''Brien''s'),
    C text DEFAULT (''''));

INSERT INTO MyTable VALUES (1, 'A', 'Tale', 'Of');",
            [],
            [],
            dbModel =>
            {
                var columns = dbModel.Tables.Single().Columns;

                var column = columns.Single(c => c.Name == "A");
                Assert.Equal("'It''s'", column.DefaultValueSql);
                Assert.Equal("It's", column.DefaultValue);

                column = columns.Single(c => c.Name == "B");
                Assert.Equal("'O''Brien''s'", column.DefaultValueSql);
                Assert.Equal("O'Brien's", column.DefaultValue);

                column = columns.Single(c => c.Name == "C");
                Assert.Equal("''''", column.DefaultValueSql);
                Assert.Equal("'", column.DefaultValue);
            },
            "DROP TABLE MyTable;");

    [Fact]
    public void String_concatenation_default_values_are_passed_through()
        => Test(
            @"
CREATE TABLE MyTable (
    Id int,
    A text DEFAULT ('a' || 'b'),
    B text DEFAULT ('It''s' || '!'));",
            [],
            [],
            dbModel =>
            {
                var columns = dbModel.Tables.Single().Columns;

                var column = columns.Single(c => c.Name == "A");
                Assert.Equal("'a' || 'b'", column.DefaultValueSql);
                Assert.Null(column.DefaultValue);

                column = columns.Single(c => c.Name == "B");
                Assert.Equal("'It''s' || '!'", column.DefaultValueSql);
                Assert.Null(column.DefaultValue);
            },
            "DROP TABLE MyTable;");

    [Theory, InlineData(false), InlineData(true)]
    public void Column_ValueGenerated_is_set(bool autoIncrement)
        => Test(
            $@"
                    CREATE TABLE AutoIncTest (
                        Id INTEGER PRIMARY KEY {(autoIncrement ? "AUTOINCREMENT" : null)}
                    )
                ",
            [],
            [],
            dbModel =>
            {
                var table = Assert.Single(dbModel.Tables);
                Assert.Equal("AutoIncTest", table.Name);

                var column = Assert.Single(table.Columns);
                Assert.Equal("Id", column.Name);
                Assert.Equal(
                    autoIncrement
                        ? ValueGenerated.OnAdd
                        : default(ValueGenerated?),
                    column.ValueGenerated);
            },
            "DROP TABLE AutoIncTest");

    [Fact]
    public void Column_collation_is_set()
        => Test(
            @"
CREATE TABLE ColumnsWithCollation (
    Id int,
    DefaultCollation text,
    NonDefaultCollation text COLLATE NOCASE
);",
            [],
            [],
            dbModel =>
            {
                var columns = dbModel.Tables.Single().Columns;

                Assert.Null(columns.Single(c => c.Name == "DefaultCollation").Collation);
                Assert.Equal("NOCASE", columns.Single(c => c.Name == "NonDefaultCollation").Collation);
            },
            "DROP TABLE ColumnsWithCollation;");

    #endregion

    #region PrimaryKeyFacets

    [Fact]
    public void Create_composite_primary_key()
        => Test(
            @"
CREATE TABLE CompositePrimaryKey (
    Id1 int,
    Id2 text,
    PRIMARY KEY ( Id2, Id1 )
);",
            [],
            [],
            dbModel =>
            {
                var pk = Assert.IsType<DatabasePrimaryKey>(dbModel.Tables.Single().PrimaryKey);

                Assert.Equal("CompositePrimaryKey", pk.Table!.Name);
                Assert.Equal(
                    ["Id2", "Id1"], pk.Columns.Select(ic => ic.Name).ToList());
            },
            "DROP TABLE CompositePrimaryKey;");

    [Fact]
    public void Create_primary_key_when_integer_primary_key_aliased_to_rowid()
        => Test(
            @"
CREATE TABLE RowidPrimaryKey (
    Id integer PRIMARY KEY
);",
            [],
            [],
            dbModel =>
            {
                var pk = Assert.IsType<DatabasePrimaryKey>(dbModel.Tables.Single().PrimaryKey);

                Assert.Equal("RowidPrimaryKey", pk.Table!.Name);
                Assert.Equal(
                    ["Id"], pk.Columns.Select(ic => ic.Name).ToList());
            },
            "DROP TABLE RowidPrimaryKey;");

    [Fact(Skip = "See issue#8802")]
    public void Set_name_for_primary_key()
        => Test(
            @"
CREATE TABLE PrimaryKeyName (
    Id int,
    CONSTRAINT PK PRIMARY KEY (Id)
);",
            [],
            [],
            dbModel =>
            {
                var pk = Assert.IsType<DatabasePrimaryKey>(dbModel.Tables.Single().PrimaryKey);

                Assert.Equal("PrimaryKeyName", pk.Table!.Name);
                Assert.Equal("PK", pk.Name);
                Assert.Equal(
                    ["Id"], pk.Columns.Select(ic => ic.Name).ToList());
            },
            "DROP TABLE PrimaryKeyName;");

    #endregion

    #region UniqueConstraintFacets

    [Fact]
    public void Create_composite_unique_constraint()
        => Test(
            @"
CREATE TABLE CompositeUniqueConstraint (
    Id1 int,
    Id2 text,
    UNIQUE ( Id2, Id1 )
);",
            [],
            [],
            dbModel =>
            {
                var constraint = Assert.Single(dbModel.Tables.Single().UniqueConstraints);

                // ReSharper disable once PossibleNullReferenceException
                Assert.Equal("CompositeUniqueConstraint", constraint.Table.Name);
                Assert.Equal(
                    ["Id2", "Id1"], constraint.Columns.Select(ic => ic.Name).ToList());
            },
            "DROP TABLE CompositeUniqueConstraint;");

    [Fact(Skip = "See issue#8802")]
    public void Set_name_for_unique_constraint()
        => Test(
            @"
CREATE TABLE UniqueConstraintName (
    Id int,
    CONSTRAINT UK UNIQUE (Id)
);",
            [],
            [],
            dbModel =>
            {
                var constraint = Assert.Single(dbModel.Tables.Single().UniqueConstraints);

                // ReSharper disable once PossibleNullReferenceException
                Assert.Equal("UniqueConstraintName", constraint.Table.Name);
                Assert.Equal("UK", constraint.Name);
                Assert.Equal(
                    ["Id"], constraint.Columns.Select(ic => ic.Name).ToList());
            },
            "DROP TABLE UniqueConstraintName;");

    #endregion

    #region IndexFacets

    [Fact]
    public void Create_composite_index()
        => Test(
            @"
CREATE TABLE CompositeIndex (
    Id1 int,
    Id2 text
);

CREATE INDEX IX_COMPOSITE on CompositeIndex (Id2, Id1);",
            [],
            [],
            dbModel =>
            {
                var index = Assert.Single(dbModel.Tables.Single().Indexes);

                // ReSharper disable once PossibleNullReferenceException
                Assert.Equal("CompositeIndex", index.Table!.Name);
                Assert.Equal("IX_COMPOSITE", index.Name);
                Assert.Equal(
                    ["Id2", "Id1"], index.Columns.Select(ic => ic.Name).ToList());
            },
            "DROP TABLE CompositeIndex;");

    [Fact]
    public void Set_unique_for_unique_index()
        => Test(
            @"
CREATE TABLE UniqueIndex (
    Id1 int,
    Id2 text
);

CREATE UNIQUE INDEX IX_UNIQUE on UniqueIndex (Id2);",
            [],
            [],
            dbModel =>
            {
                var index = Assert.Single(dbModel.Tables.Single().Indexes);

                // ReSharper disable once PossibleNullReferenceException
                Assert.Equal("UniqueIndex", index.Table!.Name);
                Assert.Equal("IX_UNIQUE", index.Name);
                Assert.True(index.IsUnique);
                Assert.Equal(
                    ["Id2"], index.Columns.Select(ic => ic.Name).ToList());
            },
            "DROP TABLE UniqueIndex;");

    [Fact]
    public void Set_filter_to_null_for_index_without_filter()
        => Test(
            @"
CREATE TABLE UnfilteredIndex (
    Id1 int,
    Id2 text
);

CREATE UNIQUE INDEX IX_UNFILTERED on UnfilteredIndex (Id2);",
            [],
            [],
            dbModel => Assert.Null(Assert.Single(dbModel.Tables.Single().Indexes).Filter),
            "DROP TABLE UnfilteredIndex;");

    [Theory]
    [InlineData("WHERE Id1 = 1", "Id1 = 1")]
    [InlineData("where \"Id2\" IS NOT NULL AND \"Id2\" <> ''", "\"Id2\" IS NOT NULL AND \"Id2\" <> ''")]
    [InlineData("WHERE Id2 = ' where (x'", "Id2 = ' where (x'")]
    [InlineData("/* where */ -- where\n WHERE Id1 IS NOT NULL", "Id1 IS NOT NULL")]
    [InlineData("WHERE -- where\n Id1 IS NOT NULL", "Id1 IS NOT NULL")]
    [InlineData("WHERE Id1 IS NOT NULL -- trailing", "Id1 IS NOT NULL")]
    [InlineData("WHERE Id1 IS NOT NULL /* trailing */", "Id1 IS NOT NULL")]
    [InlineData("WHERE Id2 = '-- not a comment' /* c */", "Id2 = '-- not a comment'")]
    [InlineData("WHERE Id2 = 'it''s'", "Id2 = 'it''s'")]
    [InlineData("WHERE (Id1 > 1) ", "(Id1 > 1)")]
    public void Set_filter_for_partial_index(string whereClause, string expectedFilter)
        => Test(
            $@"
CREATE TABLE ""Filtered where"" (
    Id1 int,
    Id2 text
);

CREATE UNIQUE INDEX ""IX where"" on ""Filtered where"" (Id2) {whereClause};",
            [],
            [],
            dbModel =>
            {
                var index = Assert.Single(dbModel.Tables.Single().Indexes);

                Assert.Equal("IX where", index.Name);
                Assert.True(index.IsUnique);
                Assert.Equal(expectedFilter, index.Filter);
            },
            "DROP TABLE \"Filtered where\";");

    [Theory]
    [InlineData("CREATE UNIQUE INDEX IF NOT EXISTS IX ON T (A) WHERE A = 'it''s' -- tail", "A = 'it''s'")]
    [InlineData("CREATE INDEX main.IX ON T (A) WHERE A > 1", "A > 1")]
    [InlineData("CREATE INDEX \"main\".\"IX\" ON [T] (A) WHERE A > 1", "A > 1")]
    [InlineData("CREATE\n\tINDEX IX ON T (A)\n\tWHERE\tA > 1\n", "A > 1")]
    [InlineData("CREATE INDEX IX ON T (A) WHERE (A > 1) AND (A < 5)", "(A > 1) AND (A < 5)")]
    public void Set_filter_for_partial_index_with_different_statement_forms(string createIndexSql, string expectedFilter)
        => Test(
            $@"
CREATE TABLE T (
    A int
);

{createIndexSql};",
            [],
            [],
            dbModel =>
            {
                var index = Assert.Single(dbModel.Tables.Single().Indexes);

                Assert.Equal("IX", index.Name);
                Assert.Equal(expectedFilter, index.Filter);
            },
            "DROP TABLE T;");

    [Theory]
    [InlineData("where\u2603")]
    [InlineData("\u2603where")]
    [InlineData("where\u00e9")]
    [InlineData("where\U0001F600")]
    public void Set_filter_for_partial_index_with_unquoted_identifier_containing_where(string indexName)
        => Test(
            $@"
CREATE TABLE T (
    A int
);

CREATE UNIQUE INDEX {indexName} ON T (A) WHERE A IS NOT NULL;",
            [],
            [],
            dbModel =>
            {
                var index = Assert.Single(dbModel.Tables.Single().Indexes);

                Assert.Equal(indexName, index.Name);
                Assert.Equal("A IS NOT NULL", index.Filter);
            },
            "DROP TABLE T;");

    [Theory]
    [InlineData("WHERE IsActive = 1", false)]
    [InlineData("WHERE IsActive = 1 AND PersonId IS NOT NULL", false)]
    [InlineData("WHERE PersonId IS NOT NULL", true)]
    [InlineData("WHERE \"PersonId\" IS NOT NULL -- no nulls", true)]
    [InlineData("", true)]
    public void Foreign_key_on_filtered_unique_index_is_one_to_one_only_if_filter_just_excludes_nulls(
        string whereClause,
        bool expectedUnique)
        => Test(
            $@"
CREATE TABLE FilteredPerson (
    PersonId text PRIMARY KEY
);

CREATE TABLE FilteredPersonRole (
    PersonRoleId integer PRIMARY KEY,
    PersonId text NULL REFERENCES FilteredPerson (PersonId),
    IsActive int NOT NULL
);

CREATE UNIQUE INDEX IX_FilteredPersonRole_PersonId ON FilteredPersonRole (PersonId) {whereClause};",
            [],
            [],
            (dbModel, scaffoldingFactory) =>
            {
                var model = scaffoldingFactory.Create(dbModel, new ModelReverseEngineerOptions());

                var role = model.GetEntityTypes().Single(e => e.Name == "FilteredPersonRole");
                var index = Assert.Single(role.GetIndexes());
                Assert.True(index.IsUnique);

                var fk = Assert.Single(role.GetForeignKeys());
                Assert.Equal(expectedUnique, fk.IsUnique);
                Assert.Equal(!expectedUnique, fk.PrincipalToDependent!.IsCollection);
            },
            "DROP TABLE FilteredPersonRole; DROP TABLE FilteredPerson;");

    [Fact]
    public void Foreign_key_with_mismatched_integer_types_uses_principal_clr_type()
        => Test(
            @"
CREATE TABLE MismatchedParent (
    Id INT PRIMARY KEY
);

CREATE TABLE MismatchedChild (
    Id INTEGER PRIMARY KEY,
    ParentId BIGINT NULL REFERENCES MismatchedParent (Id)
);

INSERT INTO MismatchedParent VALUES (1);
INSERT INTO MismatchedChild VALUES (1, 1);",
            [],
            [],
            (dbModel, scaffoldingFactory) =>
            {
                // The principal column is an int because of its declared type, so the bigint column is scaffolded as an int too.
                var model = scaffoldingFactory.Create(dbModel, new ModelReverseEngineerOptions());

                var child = model.GetEntityTypes().Single(e => e.Name == "MismatchedChild");
                var fk = Assert.Single(child.GetForeignKeys());
                var property = Assert.Single(fk.Properties);
                Assert.Equal(typeof(int?), property.ClrType);
                Assert.Equal("BIGINT", property.GetColumnType());
                Assert.Equal(typeof(int), Assert.Single(fk.PrincipalKey.Properties).ClrType);
            },
            "DROP TABLE MismatchedChild; DROP TABLE MismatchedParent;");

    [Fact]
    public void Foreign_key_from_column_with_narrower_integer_type_uses_principal_clr_type()
        => Test(
            @"
CREATE TABLE MismatchedParent (
    Id BIGINT PRIMARY KEY
);

CREATE TABLE MismatchedChild (
    Id INTEGER PRIMARY KEY,
    ParentId INT NULL REFERENCES MismatchedParent (Id)
);

INSERT INTO MismatchedParent VALUES (1);
INSERT INTO MismatchedChild VALUES (1, 1);",
            [],
            [],
            (dbModel, scaffoldingFactory) =>
            {
                // Both columns have INTEGER affinity, so the int column can hold any value of the bigint principal,
                // and is scaffolded as a long to match it.
                var model = scaffoldingFactory.Create(dbModel, new ModelReverseEngineerOptions());

                var child = model.GetEntityTypes().Single(e => e.Name == "MismatchedChild");
                var fk = Assert.Single(child.GetForeignKeys());
                var property = Assert.Single(fk.Properties);
                Assert.Equal(typeof(long?), property.ClrType);
                Assert.Equal("INT", property.GetColumnType());
            },
            "DROP TABLE MismatchedChild; DROP TABLE MismatchedParent;");

    [Fact]
    public void Skip_index_on_expression_with_warning()
        => Test(
            @"
CREATE TABLE ExpressionIndexTable (
    Id integer PRIMARY KEY,
    Name text
);

CREATE INDEX IX_LOWER_NAME on ExpressionIndexTable (lower(Name));
CREATE INDEX IX_NAME on ExpressionIndexTable (Name);",
            [],
            [],
            dbModel =>
            {
                var index = Assert.Single(dbModel.Tables.Single().Indexes);
                Assert.Equal("IX_NAME", index.Name);
                Assert.Equal(["Name"], index.Columns.Select(ic => ic.Name).ToList());

                var (_, id, message, _, _) = Assert.Single(Fixture.ListLoggerFactory.Log, t => t.Level == LogLevel.Warning);

                var definition = SqliteResources.LogExpressionIndexSkipped(new TestLogger<SqliteLoggingDefinitions>());
                Assert.Equal(definition.EventId, id);
                Assert.Equal(definition.GenerateMessage("IX_LOWER_NAME", "ExpressionIndexTable"), message);
            },
            "DROP TABLE ExpressionIndexTable;");

    [Fact]
    public void Skip_index_mixing_columns_and_expressions_with_warning()
        => Test(
            @"
CREATE TABLE MixedIndexTable (
    Id integer PRIMARY KEY,
    Name text
);

CREATE UNIQUE INDEX IX_MIXED on MixedIndexTable (Name, (Name || 'x'));",
            [],
            [],
            dbModel =>
            {
                Assert.Empty(dbModel.Tables.Single().Indexes);

                var (level, id, _, _, _) = Assert.Single(Fixture.ListLoggerFactory.Log, t => t.Level == LogLevel.Warning);
                Assert.Equal(LogLevel.Warning, level);
                Assert.Equal(SqliteEventId.ExpressionIndexSkippedWarning, id);
            },
            "DROP TABLE MixedIndexTable;");

    [Fact]
    public void Skip_only_the_index_on_expression_and_keep_the_other_indexes()
        => Test(
            @"
CREATE TABLE SeveralIndexesTable (
    Id integer PRIMARY KEY,
    Name text
);

CREATE INDEX IX_NAME on SeveralIndexesTable (Name);
CREATE INDEX IX_EXPR on SeveralIndexesTable (lower(Name));
CREATE INDEX IX_OTHER on SeveralIndexesTable (Id, Name);",
            [],
            [],
            dbModel =>
            {
                Assert.Equal(["IX_NAME", "IX_OTHER"], dbModel.Tables.Single().Indexes.Select(i => i.Name).Order().ToList());

                var (_, id, message, _, _) = Assert.Single(Fixture.ListLoggerFactory.Log, t => t.Level == LogLevel.Warning);
                var definition = SqliteResources.LogExpressionIndexSkipped(new TestLogger<SqliteLoggingDefinitions>());
                Assert.Equal(definition.EventId, id);
                Assert.Equal(definition.GenerateMessage("IX_EXPR", "SeveralIndexesTable"), message);
            },
            "DROP TABLE SeveralIndexesTable;");

    [Fact]
    public void Skip_all_indexes_on_expressions_with_a_warning_for_each()
        => Test(
            @"
CREATE TABLE OnlyExpressionIndexesTable (
    Id integer PRIMARY KEY,
    Name text,
    Amount int
);

CREATE INDEX ""IX_i'q"" on OnlyExpressionIndexesTable (lower(Name));
CREATE UNIQUE INDEX IX_ABS on OnlyExpressionIndexesTable (abs(Amount));",
            [],
            [],
            dbModel =>
            {
                var table = Assert.Single(dbModel.Tables);
                Assert.Empty(table.Indexes);

                var definition = SqliteResources.LogExpressionIndexSkipped(new TestLogger<SqliteLoggingDefinitions>());
                var messages = Fixture.ListLoggerFactory.Log
                    .Where(t => t.Level == LogLevel.Warning)
                    .Select(t => t.Message!)
                    .Order()
                    .ToList();

                Assert.Equal(
                    new[]
                    {
                        definition.GenerateMessage("IX_ABS", "OnlyExpressionIndexesTable"),
                        definition.GenerateMessage("IX_i'q", "OnlyExpressionIndexesTable")
                    }.Order().ToList(),
                    messages);
            },
            "DROP TABLE OnlyExpressionIndexesTable;");

    [Fact]
    public void Skip_index_on_expression_but_keep_unique_constraint()
        => Test(
            @"
CREATE TABLE ConstraintAndExpressionTable (
    Id integer PRIMARY KEY,
    Code text,
    UNIQUE (Code)
);

CREATE INDEX IX_EXPR on ConstraintAndExpressionTable (lower(Code));",
            [],
            [],
            dbModel =>
            {
                var table = Assert.Single(dbModel.Tables);
                Assert.Empty(table.Indexes);
                Assert.Equal(["Code"], Assert.Single(table.UniqueConstraints).Columns.Select(c => c.Name).ToList());
                Assert.Single(Fixture.ListLoggerFactory.Log, t => t.Level == LogLevel.Warning);
            },
            "DROP TABLE ConstraintAndExpressionTable;");

    #endregion

    #region ForeignKeyFacets

    [Fact]
    public void Create_composite_foreign_key()
        => Test(
            @"
CREATE TABLE PrincipalTable (
    Id1 int,
    Id2 int,
    PRIMARY KEY (Id1, Id2)
);

CREATE TABLE DependentTable (
    Id int PRIMARY KEY,
    ForeignKeyId1 int,
    ForeignKeyId2 int,
    FOREIGN KEY (ForeignKeyId1, ForeignKeyId2) REFERENCES PrincipalTable(Id1, Id2) ON DELETE CASCADE
);",
            [],
            [],
            dbModel =>
            {
                var fk = Assert.Single(dbModel.Tables.Single(t => t.Name == "DependentTable").ForeignKeys);

                // ReSharper disable once PossibleNullReferenceException
                Assert.Equal("DependentTable", fk.Table.Name);
                Assert.Equal("PrincipalTable", fk.PrincipalTable.Name);
                Assert.Equal(
                    ["ForeignKeyId1", "ForeignKeyId2"], fk.Columns.Select(ic => ic.Name).ToList());
                Assert.Equal(
                    ["Id1", "Id2"], fk.PrincipalColumns.Select(ic => ic.Name).ToList());
                Assert.Equal(ReferentialAction.Cascade, fk.OnDelete);
            },
            @"
DROP TABLE DependentTable;
DROP TABLE PrincipalTable;");

    [Fact]
    public void Create_multiple_foreign_key_in_same_table()
        => Test(
            @"
CREATE TABLE PrincipalTable (
    Id int PRIMARY KEY
);

CREATE TABLE AnotherPrincipalTable (
    Id int PRIMARY KEY
);

CREATE TABLE DependentTable (
    Id int PRIMARY KEY,
    ForeignKeyId1 int,
    ForeignKeyId2 int,
    FOREIGN KEY (ForeignKeyId1) REFERENCES PrincipalTable(Id) ON DELETE CASCADE,
    FOREIGN KEY (ForeignKeyId2) REFERENCES AnotherPrincipalTable(Id) ON DELETE CASCADE
);",
            [],
            [],
            dbModel =>
            {
                var foreignKeys = dbModel.Tables.Single(t => t.Name == "DependentTable").ForeignKeys;

                Assert.Equal(2, foreignKeys.Count);

                var principalFk = Assert.Single(foreignKeys, f => f.PrincipalTable.Name == "PrincipalTable");

                // ReSharper disable once PossibleNullReferenceException
                Assert.Equal("DependentTable", principalFk.Table.Name);
                Assert.Equal("PrincipalTable", principalFk.PrincipalTable.Name);
                Assert.Equal(
                    ["ForeignKeyId1"], principalFk.Columns.Select(ic => ic.Name).ToList());
                Assert.Equal(
                    ["Id"], principalFk.PrincipalColumns.Select(ic => ic.Name).ToList());
                Assert.Equal(ReferentialAction.Cascade, principalFk.OnDelete);

                var anotherPrincipalFk = Assert.Single(foreignKeys, f => f.PrincipalTable.Name == "AnotherPrincipalTable");

                // ReSharper disable once PossibleNullReferenceException
                Assert.Equal("DependentTable", anotherPrincipalFk.Table.Name);
                Assert.Equal("AnotherPrincipalTable", anotherPrincipalFk.PrincipalTable.Name);
                Assert.Equal(
                    ["ForeignKeyId2"], anotherPrincipalFk.Columns.Select(ic => ic.Name).ToList());
                Assert.Equal(
                    ["Id"], anotherPrincipalFk.PrincipalColumns.Select(ic => ic.Name).ToList());
                Assert.Equal(ReferentialAction.Cascade, anotherPrincipalFk.OnDelete);
            },
            @"
DROP TABLE DependentTable;
DROP TABLE AnotherPrincipalTable;
DROP TABLE PrincipalTable;");

    [Fact]
    public void Create_foreign_key_with_deferrability_override()
        => Test(
            """
CREATE TABLE PrincipalTable (Id INTEGER PRIMARY KEY);
CREATE TABLE DependentTable (
    ParentId INTEGER REFERENCES PrincipalTable(Id) DEFERRABLE INITIALLY DEFERRED NOT DEFERRABLE
);
""",
            [],
            [],
            dbModel =>
            {
                var dependentTable = Assert.Single(dbModel.Tables, t => t.Name == "DependentTable");
                var foreignKey = Assert.Single(dependentTable.ForeignKeys);
                Assert.Equal(ConstraintDeferrability.NotDeferrable, foreignKey.Deferrability);
            },
            """
DROP TABLE DependentTable;
DROP TABLE PrincipalTable;
""");

    [Fact]
    public void Create_foreign_key_with_deferrability_on_following_column()
        => Test(
            """
CREATE TABLE PrincipalTable (Id INTEGER PRIMARY KEY);
CREATE TABLE DependentTable (
    FirstColumn INTEGER DEFERRABLE INITIALLY DEFERRED,
    FirstId INTEGER REFERENCES PrincipalTable(Id),
    SecondId INTEGER REFERENCES PrincipalTable(Id),
    OtherColumn INTEGER DEFERRABLE INITIALLY DEFERRED
);
""",
            [],
            [],
            dbModel =>
            {
                var dependentTable = Assert.Single(dbModel.Tables, t => t.Name == "DependentTable");
                Assert.Collection(
                    dependentTable.ForeignKeys.OrderBy(fk => fk.Columns.Single().Name),
                    fk =>
                    {
                        Assert.Equal("FirstId", Assert.Single(fk.Columns).Name);
                        Assert.Equal(ConstraintDeferrability.NotDeferrable, fk.Deferrability);
                    },
                    fk =>
                    {
                        Assert.Equal("SecondId", Assert.Single(fk.Columns).Name);
                        Assert.Equal(ConstraintDeferrability.InitiallyDeferred, fk.Deferrability);
                    });
            },
            """
DROP TABLE DependentTable;
DROP TABLE PrincipalTable;
""");

    [Fact]
    public void Create_foreign_keys_with_deferrability()
        => Test(
            @"
CREATE TABLE PrincipalTable (
    Id int PRIMARY KEY
);

CREATE TABLE ""Dependent Table"" (
    Id int PRIMARY KEY,
    NoneId int REFERENCES PrincipalTable(Id) ON DELETE CASCADE NOT NULL,
    ""Deferred Id"" int references PrincipalTable(Id) on delete cascade deferrable initially deferred,
    Name text DEFAULT 'REFERENCES PrincipalTable(Id) DEFERRABLE INITIALLY DEFERRED', -- DEFERRABLE INITIALLY DEFERRED
    ""DEFERRABLE"" int,
    ImmediateId int,
    DeferrableId int,
    NotDeferrableId int,
    FOREIGN KEY (ImmediateId) REFERENCES PrincipalTable(Id) ON DELETE SET NULL Deferrable Initially Immediate,
    FOREIGN KEY (DeferrableId) REFERENCES PrincipalTable /* DEFERRABLE INITIALLY DEFERRED */ (Id) DEFERRABLE,
    FOREIGN KEY (NotDeferrableId) References PrincipalTable(Id) Not Deferrable Initially Deferred,
    FOREIGN KEY (""DEFERRABLE"") REFERENCES PrincipalTable(Id)
);",
            [],
            [],
            dbModel =>
            {
                var foreignKeys = dbModel.Tables.Single(t => t.Name == "Dependent Table").ForeignKeys;

                Assert.Equal(6, foreignKeys.Count);
                Assert.Equal(ConstraintDeferrability.NotDeferrable, GetDeferrability("NoneId"));
                Assert.Equal(ConstraintDeferrability.InitiallyDeferred, GetDeferrability("Deferred Id"));
                Assert.Equal(ConstraintDeferrability.InitiallyImmediate, GetDeferrability("ImmediateId"));
                Assert.Equal(ConstraintDeferrability.InitiallyImmediate, GetDeferrability("DeferrableId"));
                Assert.Equal(ConstraintDeferrability.NotDeferrable, GetDeferrability("NotDeferrableId"));
                Assert.Equal(ConstraintDeferrability.NotDeferrable, GetDeferrability("DEFERRABLE"));

                ConstraintDeferrability? GetDeferrability(string columnName)
                    => Assert.Single(foreignKeys, fk => fk.Columns.Single().Name == columnName).Deferrability;
            },
            @"
DROP TABLE ""Dependent Table"";
DROP TABLE PrincipalTable;");

    [Fact]
    public void Reads_main_table_when_temp_table_has_same_name()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText =
            """
CREATE TABLE PrincipalTable (Id INTEGER PRIMARY KEY);
CREATE TABLE DependentTable (
    DeferredId INTEGER REFERENCES PrincipalTable(Id) DEFERRABLE INITIALLY DEFERRED,
    ImmediateId INTEGER REFERENCES PrincipalTable(Id),
    MainColumn INTEGER
);
CREATE INDEX IX_Main ON DependentTable (MainColumn);
CREATE TEMP TABLE DependentTable (
    ImmediateId INTEGER REFERENCES PrincipalTable(Id),
    DeferredId INTEGER REFERENCES PrincipalTable(Id) DEFERRABLE INITIALLY DEFERRED,
    TempColumn INTEGER
);
CREATE INDEX temp.IX_Temp ON DependentTable (TempColumn);
""";
        command.ExecuteNonQuery();

        using var scope = SqliteTestHelpers.Instance.CreateDesignServiceProvider().CreateScope();
        var databaseModel = scope.ServiceProvider.GetRequiredService<IDatabaseModelFactory>()
            .Create(connection, new DatabaseModelFactoryOptions());
        var dependentTable = Assert.Single(databaseModel.Tables, t => t.Name == "DependentTable");

        Assert.Equal(["DeferredId", "ImmediateId", "MainColumn"], dependentTable.Columns.Select(c => c.Name));
        Assert.Equal("IX_Main", Assert.Single(dependentTable.Indexes).Name);

        Assert.Equal(
            ConstraintDeferrability.InitiallyDeferred,
            Assert.Single(dependentTable.ForeignKeys, fk => fk.Columns.Single().Name == "DeferredId").Deferrability);
        Assert.Equal(
            ConstraintDeferrability.NotDeferrable,
            Assert.Single(dependentTable.ForeignKeys, fk => fk.Columns.Single().Name == "ImmediateId").Deferrability);
    }

    [Theory]
    [InlineData("NOT DEFERRABLE", "DEFERRABLE INITIALLY DEFERRED")]
    [InlineData("DEFERRABLE INITIALLY DEFERRED", "NOT DEFERRABLE")]
    public void Duplicate_foreign_keys_preserve_immediate_enforcement(string firstDeferrability, string secondDeferrability)
        => Test(
            $"""
CREATE TABLE PrincipalTable (Id INTEGER PRIMARY KEY);
CREATE TABLE DependentTable (
    Id INTEGER PRIMARY KEY,
    ParentId INTEGER,
    FOREIGN KEY (ParentId) REFERENCES PrincipalTable(Id) {firstDeferrability},
    FOREIGN KEY (ParentId) REFERENCES PrincipalTable(Id) {secondDeferrability}
);
""",
            [],
            [],
            (dbModel, scaffoldingFactory) =>
            {
                var model = scaffoldingFactory.Create(dbModel, new ModelReverseEngineerOptions { NoPluralize = true });
                var dependentTable = model.FindEntityType("DependentTable")!;
                var foreignKey = Assert.Single(dependentTable.GetForeignKeys());
                Assert.Equal(ConstraintDeferrability.NotDeferrable, foreignKey.GetDeferrability());
            },
            """
DROP TABLE DependentTable;
DROP TABLE PrincipalTable;
""");

    [Fact]
    public void Create_foreign_key_referencing_unique_constraint()
        => Test(
            @"
CREATE TABLE PrincipalTable (
    Id1 int,
    Id2 int UNIQUE
);

CREATE TABLE DependentTable (
    Id int PRIMARY KEY,
    ForeignKeyId int,
    FOREIGN KEY (ForeignKeyId) REFERENCES PrincipalTable(Id2) ON DELETE CASCADE
);",
            [],
            [],
            dbModel =>
            {
                var fk = Assert.Single(dbModel.Tables.Single(t => t.Name == "DependentTable").ForeignKeys);

                // ReSharper disable once PossibleNullReferenceException
                Assert.Equal("DependentTable", fk.Table.Name);
                Assert.Equal("PrincipalTable", fk.PrincipalTable.Name);
                Assert.Equal(
                    ["ForeignKeyId"], fk.Columns.Select(ic => ic.Name).ToList());
                Assert.Equal(
                    ["Id2"], fk.PrincipalColumns.Select(ic => ic.Name).ToList());
                Assert.Equal(ReferentialAction.Cascade, fk.OnDelete);
            },
            @"
DROP TABLE DependentTable;
DROP TABLE PrincipalTable;");

    [Fact(Skip = "See issue#8802")]
    public void Set_name_for_foreign_key()
        => Test(
            @"
CREATE TABLE PrincipalTable (
    Id int PRIMARY KEY
);

CREATE TABLE DependentTable (
    Id int PRIMARY KEY,
    ForeignKeyId int,
    CONSTRAINT MYFK FOREIGN KEY (ForeignKeyId) REFERENCES PrincipalTable(Id) ON DELETE CASCADE
);",
            [],
            [],
            dbModel =>
            {
                var fk = Assert.Single(dbModel.Tables.Single(t => t.Name == "DependentTable").ForeignKeys);

                // ReSharper disable once PossibleNullReferenceException
                Assert.Equal("DependentTable", fk.Table.Name);
                Assert.Equal("PrincipalTable", fk.PrincipalTable.Name);
                Assert.Equal(
                    ["ForeignKeyId"], fk.Columns.Select(ic => ic.Name).ToList());
                Assert.Equal(
                    ["Id"], fk.PrincipalColumns.Select(ic => ic.Name).ToList());
                Assert.Equal(ReferentialAction.Cascade, fk.OnDelete);
                Assert.Equal("MYFK", fk.Name);
            },
            @"
DROP TABLE DependentTable;
DROP TABLE PrincipalTable;");

    [Fact]
    public void Set_referential_action_for_foreign_key()
        => Test(
            @"
CREATE TABLE PrincipalTable (
    Id int PRIMARY KEY
);

CREATE TABLE DependentTable (
    Id int PRIMARY KEY,
    ForeignKeyId int,
    FOREIGN KEY (ForeignKeyId) REFERENCES PrincipalTable(Id) ON DELETE SET NULL ON UPDATE CASCADE
);",
            [],
            [],
            dbModel =>
            {
                var fk = Assert.Single(dbModel.Tables.Single(t => t.Name == "DependentTable").ForeignKeys);

                // ReSharper disable once PossibleNullReferenceException
                Assert.Equal("DependentTable", fk.Table.Name);
                Assert.Equal("PrincipalTable", fk.PrincipalTable.Name);
                Assert.Equal(
                    ["ForeignKeyId"], fk.Columns.Select(ic => ic.Name).ToList());
                Assert.Equal(
                    ["Id"], fk.PrincipalColumns.Select(ic => ic.Name).ToList());
                Assert.Equal(ReferentialAction.SetNull, fk.OnDelete);
                Assert.Equal(ReferentialAction.Cascade, fk.OnUpdate);
            },
            @"
DROP TABLE DependentTable;
DROP TABLE PrincipalTable;");

    #endregion

    #region Warnings

    [Fact]
    public void Warn_for_schema_filtering()
        => Test(
            "CREATE TABLE Everest ( id int );",
            [],
            ["dbo"],
            dbModel =>
            {
                var (_, Id, Message, _, _) = Assert.Single(Fixture.ListLoggerFactory.Log, t => t.Level == LogLevel.Warning);

                Assert.Equal(SqliteResources.LogUsingSchemaSelectionsWarning(new TestLogger<SqliteLoggingDefinitions>()).EventId, Id);
                Assert.Equal(
                    SqliteResources.LogUsingSchemaSelectionsWarning(new TestLogger<SqliteLoggingDefinitions>()).GenerateMessage(),
                    Message);
            },
            "DROP TABLE Everest;");

    [Fact]
    public void Warn_missing_table()
        => Test(
            "CREATE TABLE Blank ( Id int );",
            ["MyTable"],
            [],
            dbModel =>
            {
                Assert.Empty(dbModel.Tables);

                var (Level, Id, Message, _, _) = Assert.Single(Fixture.ListLoggerFactory.Log, t => t.Level == LogLevel.Warning);

                Assert.Equal(SqliteResources.LogMissingTable(new TestLogger<SqliteLoggingDefinitions>()).EventId, Id);
                Assert.Equal(
                    SqliteResources.LogMissingTable(new TestLogger<SqliteLoggingDefinitions>()).GenerateMessage("MyTable"), Message);
            },
            "DROP TABLE Blank;");

    [Fact]
    public void Warn_missing_principal_table_for_foreign_key()
        => Test(
            @"
CREATE TABLE PrincipalTable (
    Id int PRIMARY KEY
);

CREATE TABLE DependentTable (
    Id int PRIMARY KEY,
    ForeignKeyId int,
    CONSTRAINT MYFK FOREIGN KEY (ForeignKeyId) REFERENCES PrincipalTable(Id) ON DELETE CASCADE
);",
            ["DependentTable"],
            [],
            dbModel =>
            {
                var (_, Id, Message, _, _) = Assert.Single(Fixture.ListLoggerFactory.Log, t => t.Level == LogLevel.Warning);

                Assert.Equal(
                    SqliteResources.LogForeignKeyScaffoldErrorPrincipalTableNotFound(new TestLogger<SqliteLoggingDefinitions>())
                        .EventId, Id);
                Assert.Equal(
                    SqliteResources.LogForeignKeyScaffoldErrorPrincipalTableNotFound(new TestLogger<SqliteLoggingDefinitions>())
                        .GenerateMessage("0", "DependentTable", "PrincipalTable"), Message);
            },
            @"
DROP TABLE DependentTable;
DROP TABLE PrincipalTable;");

    [Fact]
    public void Warn_missing_principal_column_for_foreign_key()
        => Test(
            @"
CREATE TABLE PrincipalTable (
    Id int PRIMARY KEY
);

CREATE TABLE DependentTable (
    Id int PRIMARY KEY,
    ForeignKeyId int,
    CONSTRAINT MYFK FOREIGN KEY (ForeignKeyId) REFERENCES PrincipalTable(ImaginaryId) ON DELETE CASCADE
);",
            [],
            [],
            dbModel =>
            {
                var (_, Id, Message, _, _) = Assert.Single(Fixture.ListLoggerFactory.Log, t => t.Level == LogLevel.Warning);

                Assert.Equal(SqliteResources.LogPrincipalColumnNotFound(new TestLogger<SqliteLoggingDefinitions>()).EventId, Id);
                Assert.Equal(
                    SqliteResources.LogPrincipalColumnNotFound(new TestLogger<SqliteLoggingDefinitions>()).GenerateMessage(
                        "0", "DependentTable", "ImaginaryId", "PrincipalTable"),
                    Message);
            },
            @"
DROP TABLE DependentTable;
DROP TABLE PrincipalTable;");

    #endregion

    public class SqliteDatabaseModelFixture : SharedStoreFixtureBase<PoolableDbContext>
    {
        protected override string StoreName
            => nameof(SqliteDatabaseModelFactoryTest);

        protected override ITestStoreFactory TestStoreFactory
            => SqliteTestStoreFactory.Instance;

        public new SqliteTestStore TestStore
            => (SqliteTestStore)base.TestStore;

        protected override bool ShouldLogCategory(string logCategory)
            => logCategory == DbLoggerCategory.Scaffolding.Name;
    }
}
