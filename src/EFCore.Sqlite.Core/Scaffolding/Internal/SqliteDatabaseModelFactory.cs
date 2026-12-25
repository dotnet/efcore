// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Data;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore.Scaffolding.Metadata;
using Microsoft.EntityFrameworkCore.Sqlite.Internal;
using Microsoft.EntityFrameworkCore.Sqlite.Migrations.Internal;
using static SQLitePCL.raw;

namespace Microsoft.EntityFrameworkCore.Sqlite.Scaffolding.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public class SqliteDatabaseModelFactory : DatabaseModelFactory
{
    private static readonly HashSet<Type?> _defaultClrTypes =
    [
        typeof(long),
        typeof(string),
        typeof(byte[]),
        typeof(double)
    ];

    private static readonly HashSet<string> _boolTypes =
    [
        with(StringComparer.OrdinalIgnoreCase),
        "BIT",
        "BOOL",
        "BOOLEAN",
        "LOGICAL",
        "YESNO"
    ];

    private static readonly HashSet<string> _uintTypes =
    [
        with(StringComparer.OrdinalIgnoreCase),
        "MEDIUMUINT",
        "UINT",
        "UINT32",
        "UNSIGNEDINTEGER32"
    ];

    private static readonly HashSet<string> _ulongTypes =
    [
        with(StringComparer.OrdinalIgnoreCase),
        "BIGUINT",
        "UINT64",
        "ULONG",
        "UNSIGNEDINTEGER",
        "UNSIGNEDINTEGER64"
    ];

    private static readonly HashSet<string> _byteTypes =
    [
        with(StringComparer.OrdinalIgnoreCase),
        "BYTE",
        "TINYINT",
        "UINT8",
        "UNSIGNEDINTEGER8"
    ];

    private static readonly HashSet<string> _shortTypes =
    [
        with(StringComparer.OrdinalIgnoreCase),
        "INT16",
        "INTEGER16",
        "SHORT",
        "SMALLINT"
    ];

    private static readonly HashSet<string> _longTypes =
    [
        with(StringComparer.OrdinalIgnoreCase),
        "BIGINT",
        "INT64",
        "INTEGER64",
        "LONG"
    ];

    private static readonly HashSet<string> _sbyteTypes =
    [
        with(StringComparer.OrdinalIgnoreCase),
        "INT8",
        "INTEGER8",
        "SBYTE",
        "TINYSINT"
    ];

    private static readonly HashSet<string> _floatTypes = [with(StringComparer.OrdinalIgnoreCase), "SINGLE"];

    private static readonly HashSet<string> _halfTypes = [with(StringComparer.OrdinalIgnoreCase), "HALF"];

    private static readonly HashSet<string> _decimalTypes = [with(StringComparer.OrdinalIgnoreCase), "DECIMAL"];

    private static readonly HashSet<string> _ushortTypes =
    [
        with(StringComparer.OrdinalIgnoreCase),
        "SMALLUINT",
        "UINT16",
        "UNSIGNEDINTEGER16",
        "USHORT"
    ];

    private static readonly HashSet<string> _timeOnlyTypes = [with(StringComparer.OrdinalIgnoreCase), "TIMEONLY"];

    private static readonly Dictionary<string, Type> _typesByName = new Dictionary<string, Type>
        {
            { "CURRENCY", typeof(decimal) },
            { "DATE", typeof(DateTime) },
            { "DATEONLY", typeof(DateOnly) },
            { "DATETIME", typeof(DateTime) },
            { "DATETIME2", typeof(DateTime) },
            { "DATETIMEOFFSET", typeof(DateTimeOffset) },
            { "GUID", typeof(Guid) },
            { "JSON", typeof(string) },
            { "MONEY", typeof(decimal) },
            { "NUMBER", typeof(decimal) },
            { "NUMERIC", typeof(decimal) },
            { "SMALLDATE", typeof(DateTime) },
            { "SMALLMONEY", typeof(decimal) },
            { "STRING", typeof(string) },
            { "TIME", typeof(TimeSpan) },
            { "TIMESPAN", typeof(TimeSpan) },
            { "TIMESTAMP", typeof(DateTime) },
            { "UNIQUEIDENTIFIER", typeof(Guid) },
            { "UUID", typeof(Guid) },
            { "XML", typeof(string) }
        }
        .Concat(_boolTypes.Select(t => KeyValuePair.Create(t, typeof(bool))))
        .Concat(_byteTypes.Select(t => KeyValuePair.Create(t, typeof(byte))))
        .Concat(_shortTypes.Select(t => KeyValuePair.Create(t, typeof(short))))
        .Concat(_sbyteTypes.Select(t => KeyValuePair.Create(t, typeof(sbyte))))
        .Concat(_floatTypes.Select(t => KeyValuePair.Create(t, typeof(float))))
        .Concat(_decimalTypes.Select(t => KeyValuePair.Create(t, typeof(decimal))))
        .Concat(_timeOnlyTypes.Select(t => KeyValuePair.Create(t, typeof(TimeOnly))))
        .Concat(_halfTypes.Select(t => KeyValuePair.Create(t, typeof(Half))))
        .Concat(_ushortTypes.Select(t => KeyValuePair.Create(t, typeof(ushort))))
        .Concat(_uintTypes.Select(t => KeyValuePair.Create(t, typeof(uint))))
        .Concat(_ulongTypes.Select(t => KeyValuePair.Create(t, typeof(ulong))))
        .ToDictionary(i => i.Key, i => i.Value, StringComparer.OrdinalIgnoreCase);

    private readonly IDiagnosticsLogger<DbLoggerCategory.Scaffolding> _logger;
    private readonly IRelationalTypeMappingSource _typeMappingSource;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public SqliteDatabaseModelFactory(
        IDiagnosticsLogger<DbLoggerCategory.Scaffolding> logger,
        IRelationalTypeMappingSource typeMappingSource)
    {
        _logger = logger;
        _typeMappingSource = typeMappingSource;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public override DatabaseModel Create(string connectionString, DatabaseModelFactoryOptions options)
    {
        using var connection = new SqliteConnection(connectionString);
        return Create(connection, options);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public override DatabaseModel Create(DbConnection connection, DatabaseModelFactoryOptions options)
    {
        if (options.Schemas.Any())
        {
            _logger.SchemasNotSupportedWarning();
        }

        var databaseModel = new DatabaseModel();

        var connectionStartedOpen = connection.State == ConnectionState.Open;
        if (!connectionStartedOpen)
        {
            connection.Open();

            if (HasGeometryColumns(connection))
            {
                SpatialiteLoader.TryLoad(connection);
            }
        }

        try
        {
            databaseModel.DatabaseName = GetDatabaseName(connection);

            var createTableStatements = GetTables(connection, databaseModel, options.Tables);

            foreach (var table in databaseModel.Tables)
            {
                GetForeignKeys(connection, table, databaseModel.Tables, createTableStatements.GetValueOrDefault(table));
            }

            var nullableKeyColumns = databaseModel.Tables
                .SelectMany(t => t.PrimaryKey?.Columns ?? [])
                .Concat(databaseModel.Tables.SelectMany(t => t.ForeignKeys).SelectMany(fk => fk.PrincipalColumns))
                .Where(c => c.IsNullable)
                .Distinct();
            foreach (var column in nullableKeyColumns)
            {
                // TODO: Consider warning
                column.IsNullable = false;
            }
        }
        finally
        {
            if (!connectionStartedOpen)
            {
                connection.Close();
            }
        }

        return databaseModel;
    }

    private static bool HasGeometryColumns(DbConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText =
            """
SELECT COUNT(*)
FROM "sqlite_master"
WHERE "name" = 'geometry_columns' AND "type" = 'table'
""";

        return (long)command.ExecuteScalar()! != 0L;
    }

    private static string GetDatabaseName(DbConnection connection)
    {
        var name = Path.GetFileNameWithoutExtension(connection.DataSource);
        if (string.IsNullOrEmpty(name))
        {
            name = "Main";
        }

        return name;
    }

    // Returns the CREATE TABLE statement of each table, as SQLite stores it.
    // sqlite_master only lists the tables in the main schema, so the queries reading their details specify the main schema:
    // without it, they would read a temporary table with the same name instead.
    private Dictionary<DatabaseTable, string> GetTables(DbConnection connection, DatabaseModel databaseModel, IEnumerable<string> tables)
    {
        var tablesToSelect = new HashSet<string>(tables.ToList(), StringComparer.OrdinalIgnoreCase);
        var selectedTables = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var createTableStatements = new Dictionary<DatabaseTable, string>();

        using (var command = connection.CreateCommand())
        {
            command.CommandText =
                $"""
SELECT "name", "type", "sql"
FROM "sqlite_master"
WHERE "type" IN ('table', 'view') AND instr("name", 'sqlite_') <> 1 AND "name" NOT IN (
'{HistoryRepository.DefaultTableName}', '{SqliteHistoryRepository.DefaultLockTableName}',
'ElementaryGeometries', 'geometry_columns', 'geometry_columns_auth',
'geometry_columns_field_infos', 'geometry_columns_statistics', 'geometry_columns_time',
'spatial_ref_sys', 'spatial_ref_sys_aux', 'SpatialIndex', 'spatialite_history',
'sql_statements_log', 'vector_layers', 'vector_layers_auth', 'vector_layers_statistics',
'vector_layers_field_infos', 'views_geometry_columns', 'views_geometry_columns_auth',
'views_geometry_columns_field_infos', 'views_geometry_columns_statistics',
'virts_geometry_columns', 'virts_geometry_columns_auth',
'geom_cols_ref_sys', 'spatial_ref_sys_all',
'virts_geometry_columns_field_infos', 'virts_geometry_columns_statistics')
""";

            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                var name = reader.GetString(0);
                if (!AllowsTable(tablesToSelect, selectedTables, name))
                {
                    continue;
                }

                _logger.TableFound(name);

                var type = reader.GetString(1);
                var table = type == "table"
                    ? new DatabaseTable { Database = databaseModel, Name = name }
                    : new DatabaseView { Database = databaseModel, Name = name };

                GetColumns(connection, table);
                GetPrimaryKey(connection, table);
                GetUniqueConstraints(connection, table);
                GetIndexes(connection, table);

                databaseModel.Tables.Add(table);

                if (type == "table" && !reader.IsDBNull(2))
                {
                    createTableStatements[table] = reader.GetString(2);
                }
            }
        }

        foreach (var table in tablesToSelect.Except(selectedTables, StringComparer.OrdinalIgnoreCase))
        {
            _logger.MissingTableWarning(table);
        }

        return createTableStatements;
    }

    private static bool AllowsTable(HashSet<string> tables, HashSet<string> selectedTables, string name)
    {
        if (tables.Count == 0)
        {
            return true;
        }

        if (tables.Contains(name))
        {
            selectedTables.Add(name);
            return true;
        }

        return false;
    }

    private void GetColumns(DbConnection connection, DatabaseTable table)
    {
        using var command = connection.CreateCommand();
        command.CommandText =
            """
SELECT "name", "type", "notnull", "dflt_value", "hidden"
FROM pragma_table_xinfo(@table, 'main')
WHERE "hidden" IN (0, 2, 3)
ORDER BY "cid"
""";

        var parameter = command.CreateParameter();
        parameter.ParameterName = "@table";
        parameter.Value = table.Name;
        command.Parameters.Add(parameter);

        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var columnName = reader.GetString(0);
            var dataType = reader.GetString(1);
            var notNull = reader.GetBoolean(2);
            var defaultValueSql = !reader.IsDBNull(3) ? reader.GetString(3) : null;
            var hidden = reader.GetInt64(4);

            _logger.ColumnFound(table.Name, columnName, dataType, notNull, defaultValueSql);

            string? collation = null;
            var autoIncrement = 0;
            if (connection is SqliteConnection sqliteConnection
                && table is not DatabaseView)
            {
                var db = sqliteConnection.Handle;
                var rc = sqlite3_table_column_metadata(
                    db,
                    connection.Database,
                    table.Name,
                    columnName,
                    out _,
                    out collation,
                    out _,
                    out _,
                    out autoIncrement);
                SqliteException.ThrowExceptionForRC(rc, db);
            }

            table.Columns.Add(
                new DatabaseColumn
                {
                    Table = table,
                    Name = columnName,
                    StoreType = dataType,
                    IsNullable = !notNull,
                    DefaultValueSql = defaultValueSql,
                    ValueGenerated = autoIncrement != 0
                        ? ValueGenerated.OnAdd
                        : default(ValueGenerated?),
                    ComputedColumnSql = hidden is not 2L and not 3L
                        ? null
                        : string.Empty,
                    IsStored = hidden != 3L
                        ? default(bool?)
                        : true,
                    Collation = string.Equals(collation, "BINARY", StringComparison.OrdinalIgnoreCase)
                        ? null
                        : collation
                });
        }

        InferClrTypes(connection, table);

        ParseClrDefaults(table);
    }

    private void ParseClrDefaults(DatabaseTable table)
    {
        foreach (var column in table.Columns)
        {
            var defaultValueSql = column.DefaultValueSql;
            defaultValueSql = defaultValueSql?.Trim();
            if (string.IsNullOrEmpty(defaultValueSql))
            {
                continue;
            }

            var typeHint = (Type?)column["ClrType"];
            var type = typeHint is null
                ? _typeMappingSource.FindMapping(column.StoreType!)?.ClrType
                : _typeMappingSource.FindMapping(typeHint, column.StoreType)?.ClrType;
            if (type == null)
            {
                continue;
            }

            Unwrap();

            if (defaultValueSql.Equals("NULL", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (type == typeof(bool)
                && int.TryParse(defaultValueSql, out var intValue))
            {
                column.DefaultValue = intValue != 0;
            }
            else if (type.IsInteger()
                     || type == typeof(float)
                     || type == typeof(double))
            {
                try
                {
                    column.DefaultValue = Convert.ChangeType(defaultValueSql, type, CultureInfo.InvariantCulture);
                }
                catch
                {
                    // Ignored
                }
            }
            else if (type == typeof(Half)
                     && double.TryParse(defaultValueSql, NumberStyles.Float, CultureInfo.InvariantCulture, out var halfValue))
            {
                column.DefaultValue = (Half)halfValue;
            }
            else if (defaultValueSql.StartsWith('\'')
                     && defaultValueSql.EndsWith('\'')
                     // Not a single string literal, e.g. 'a' || 'b'
                     && !defaultValueSql[1..^1].Replace("''", "").Contains('\''))
            {
                defaultValueSql = defaultValueSql[1..^1].Replace("''", "'");

                if (type == typeof(string))
                {
                    column.DefaultValue = defaultValueSql;
                }
                else if (type == typeof(Guid)
                         && Guid.TryParse(defaultValueSql, out var guid))
                {
                    column.DefaultValue = guid;
                }
                else if (type == typeof(DateTime)
                         && DateTime.TryParse(defaultValueSql, CultureInfo.InvariantCulture, out var dateTime))
                {
                    column.DefaultValue = dateTime;
                }
                else if (type == typeof(DateOnly)
                         && DateOnly.TryParse(defaultValueSql, CultureInfo.InvariantCulture, out var dateOnly))
                {
                    column.DefaultValue = dateOnly;
                }
                else if (type == typeof(TimeOnly)
                         && TimeOnly.TryParse(defaultValueSql, CultureInfo.InvariantCulture, out var timeOnly))
                {
                    column.DefaultValue = timeOnly;
                }
                else if (type == typeof(DateTimeOffset)
                         && DateTimeOffset.TryParse(defaultValueSql, CultureInfo.InvariantCulture, out var dateTimeOffset))
                {
                    column.DefaultValue = dateTimeOffset;
                }
                else if (type == typeof(decimal)
                         && decimal.TryParse(defaultValueSql, CultureInfo.InvariantCulture, out var decimalValue))
                {
                    column.DefaultValue = decimalValue;
                }
            }

            void Unwrap()
            {
                while (defaultValueSql.StartsWith('(') && defaultValueSql.EndsWith(')'))
                {
                    defaultValueSql = defaultValueSql[1..^1].Trim();
                }
            }
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual void InferClrTypes(DbConnection connection, DatabaseTable table)
    {
        var command = connection.CreateCommand();
        var commandText = new StringBuilder();
        commandText.Append("SELECT");

        var i = 0;
        var dictionary = new Dictionary<DatabaseColumn, (int Offset, Type? DefaultClrType)>();
        foreach (var column in table.Columns)
        {
            if (string.Equals(column.StoreType, "BLOB", StringComparison.OrdinalIgnoreCase)
                || string.Equals(column.StoreType, "REAL", StringComparison.OrdinalIgnoreCase))
            {
                // Trust the column type (for perf)
                continue;
            }

            var defaultClrType = _typeMappingSource.FindMapping(column.StoreType!)?.ClrType;
            if (!_defaultClrTypes.Contains(defaultClrType))
            {
                // Handled by a plugin
                continue;
            }

            if (i != 0)
            {
                commandText.Append(",");
            }

            var columnIdentifier = DelimitIdentifier(column.Name);
            commandText
                .Append(" typeof(max(")
                .Append(columnIdentifier)
                .Append(")), min(")
                .Append(columnIdentifier)
                .Append("), max(")
                .Append(columnIdentifier)
                .Append(")");

            dictionary.Add(column, (i, defaultClrType));
            i += 3;
        }

        if (dictionary.Count == 0)
        {
            return;
        }

        commandText
            .Append(" FROM (SELECT * FROM \"main\".")
            .Append(DelimitIdentifier(table.Name))
            .Append(" LIMIT 65537)");

        command.CommandText = commandText.ToString();

        _logger.InferringTypes(table.Name);

        using var reader = command.ExecuteReader();
        var read = reader.Read();
        Check.DebugAssert(read, "No results");

        foreach (var (column, (offset, defaultClrTpe)) in dictionary)
        {
            var valueType = reader.GetString(offset + 0);

            var index = column.StoreType!.IndexOf("(", StringComparison.OrdinalIgnoreCase);
            var baseColumnType = index == -1
                ? column.StoreType
                : column.StoreType[..index];

            if (string.Equals(valueType, "INTEGER", StringComparison.OrdinalIgnoreCase))
            {
                var min = reader.GetInt64(offset + 1);
                var max = reader.GetInt64(offset + 2);

                if (_boolTypes.Contains(baseColumnType))
                {
                    if (min >= 0L
                        && max <= 1L)
                    {
                        column["ClrType"] = typeof(bool);

                        continue;
                    }

                    _logger.OutOfRangeWarning(column.Name, table.Name, "bool");
                }

                if (_byteTypes.Contains(baseColumnType))
                {
                    if (min >= byte.MinValue
                        && max <= byte.MaxValue)
                    {
                        column["ClrType"] = typeof(byte);

                        continue;
                    }

                    _logger.OutOfRangeWarning(column.Name, table.Name, "byte");
                }

                if (_shortTypes.Contains(baseColumnType))
                {
                    if (min >= short.MinValue
                        && max <= short.MaxValue)
                    {
                        column["ClrType"] = typeof(short);

                        continue;
                    }

                    _logger.OutOfRangeWarning(column.Name, table.Name, "short");
                }

                if (_longTypes.Contains(baseColumnType))
                {
                    if (defaultClrTpe != typeof(long))
                    {
                        column["ClrType"] = typeof(long);
                    }

                    continue;
                }

                if (_sbyteTypes.Contains(baseColumnType))
                {
                    if (min >= sbyte.MinValue
                        && max <= sbyte.MaxValue)
                    {
                        column["ClrType"] = typeof(sbyte);

                        continue;
                    }

                    _logger.OutOfRangeWarning(column.Name, table.Name, "sbyte");
                }

                if (_ushortTypes.Contains(baseColumnType))
                {
                    if (min >= ushort.MinValue
                        && max <= ushort.MaxValue)
                    {
                        column["ClrType"] = typeof(ushort);

                        continue;
                    }

                    _logger.OutOfRangeWarning(column.Name, table.Name, "ushort");
                }

                if (_uintTypes.Contains(baseColumnType))
                {
                    if (min >= uint.MinValue
                        && max <= uint.MaxValue)
                    {
                        column["ClrType"] = typeof(uint);

                        continue;
                    }

                    _logger.OutOfRangeWarning(column.Name, table.Name, "uint");
                }

                if (_ulongTypes.Contains(baseColumnType))
                {
                    column["ClrType"] = typeof(ulong);

                    continue;
                }

                if (min < int.MinValue
                    || max > int.MaxValue)
                {
                    if (defaultClrTpe != typeof(long))
                    {
                        column["ClrType"] = typeof(long);
                    }

                    continue;
                }

                column["ClrType"] = typeof(int);

                continue;
            }

            if (string.Equals(valueType, "TEXT", StringComparison.OrdinalIgnoreCase))
            {
                var min = reader.GetString(offset + 1);
                var max = reader.GetString(offset + 2);

                if (Regex.IsMatch(max, @"^\d{4}-\d{2}-\d{2}$", default, TimeSpan.FromMilliseconds(1000.0)))
                {
                    column["ClrType"] = typeof(DateOnly);

                    continue;
                }

                if (Regex.IsMatch(max, @"^\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}(\.\d{1,7})?$", default, TimeSpan.FromMilliseconds(1000.0)))
                {
                    column["ClrType"] = typeof(DateTime);

                    continue;
                }

                if (Regex.IsMatch(
                        max, @"^\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}(\.\d{1,7})?[-+]\d{2}:\d{2}$", default,
                        TimeSpan.FromMilliseconds(1000.0)))
                {
                    column["ClrType"] = typeof(DateTimeOffset);

                    continue;
                }

                if (Regex.IsMatch(max, @"^-?\d+\.\d{1,28}$", default, TimeSpan.FromMilliseconds(1000.0)))
                {
                    column["ClrType"] = typeof(decimal);

                    continue;
                }

                if (Regex.IsMatch(
                        max, @"^(\d|[A-F]){8}-(\d|[A-F]){4}-(\d|[A-F]){4}-(\d|[A-F]){4}-(\d|[A-F]){12}$", default,
                        TimeSpan.FromMilliseconds(1000.0)))
                {
                    column["ClrType"] = typeof(Guid);

                    continue;
                }

                if (Regex.IsMatch(max, @"^-?(\d+\.)?\d{2}:\d{2}:\d{2}(\.\d{1,7})?$", default, TimeSpan.FromMilliseconds(1000.0)))
                {
                    if (_timeOnlyTypes.Contains(baseColumnType))
                    {
                        if (TimeSpan.TryParse(min, out var minTimeSpan)
                            && TimeSpan.TryParse(max, out var maxTimeSpan)
                            && minTimeSpan >= TimeOnly.MinValue.ToTimeSpan()
                            && maxTimeSpan <= TimeOnly.MaxValue.ToTimeSpan())
                        {
                            column["ClrType"] = typeof(TimeOnly);

                            continue;
                        }

                        _logger.OutOfRangeWarning(column.Name, table.Name, "TimeOnly");
                    }

                    column["ClrType"] = typeof(TimeSpan);

                    continue;
                }

                if (DateOnly.TryParse(max, out _))
                {
                    _logger.FormatWarning(column.Name, table.Name, "DateOnly");
                }
                else if (DateTime.TryParse(max, out _))
                {
                    _logger.FormatWarning(column.Name, table.Name, "DateTime");
                }
                else if (DateTimeOffset.TryParse(max, out _))
                {
                    _logger.FormatWarning(column.Name, table.Name, "DateTimeOffset");
                }
                else if (decimal.TryParse(max, out _))
                {
                    _logger.FormatWarning(column.Name, table.Name, "decimal");
                }
                else if (Guid.TryParse(max, out _))
                {
                    _logger.FormatWarning(column.Name, table.Name, "Guid");
                }
                else if (TimeSpan.TryParse(max, out _))
                {
                    _logger.FormatWarning(
                        column.Name,
                        table.Name,
                        _timeOnlyTypes.Contains(baseColumnType)
                            ? "TimeOnly"
                            : "TimeSpan");
                }

                if (defaultClrTpe != typeof(string))
                {
                    column["ClrType"] = typeof(string);
                }

                continue;
            }

            if (string.Equals(valueType, "BLOB", StringComparison.OrdinalIgnoreCase))
            {
                if (defaultClrTpe != typeof(byte[]))
                {
                    column["ClrType"] = typeof(byte[]);
                }

                continue;
            }

            if (string.Equals(valueType, "REAL", StringComparison.OrdinalIgnoreCase))
            {
                var min = reader.GetDouble(offset + 1);
                var max = reader.GetDouble(offset + 2);

                if (_floatTypes.Contains(baseColumnType))
                {
                    if (min >= float.MinValue
                        && max <= float.MaxValue)
                    {
                        column["ClrType"] = typeof(float);

                        continue;
                    }

                    _logger.OutOfRangeWarning(column.Name, table.Name, "float");
                }

                if (_decimalTypes.Contains(baseColumnType))
                {
                    column["ClrType"] = typeof(decimal);

                    continue;
                }

                if (_halfTypes.Contains(baseColumnType))
                {
                    if (min >= (double)Half.MinValue
                        && max <= (double)Half.MaxValue)
                    {
                        column["ClrType"] = typeof(Half);

                        continue;
                    }

                    _logger.OutOfRangeWarning(column.Name, table.Name, "Half");
                }

                if (defaultClrTpe != typeof(double))
                {
                    column["ClrType"] = typeof(double);
                }

                continue;
            }

            Check.DebugAssert(
                string.Equals(valueType, "NULL", StringComparison.OrdinalIgnoreCase),
                "Unexpected type: " + valueType);

            if (_typesByName.TryGetValue(baseColumnType, out var type))
            {
                Check.DebugAssert(defaultClrTpe != type, "Unnecessary mapping for " + baseColumnType);

                column["ClrType"] = type;

                continue;
            }

            if (baseColumnType.Contains("INT", StringComparison.OrdinalIgnoreCase)
                && !_longTypes.Contains(baseColumnType))
            {
                column["ClrType"] = typeof(int);
            }
        }

        static string DelimitIdentifier(string name)
            => @$"""{name.Replace(@"""", @"""""")}""";
    }

    private void GetPrimaryKey(DbConnection connection, DatabaseTable table)
    {
        using var command = connection.CreateCommand();
        command.CommandText =
            """
SELECT "name"
FROM pragma_index_list(@table, 'main')
WHERE "origin" = 'pk'
ORDER BY "seq"
""";

        var parameter = command.CreateParameter();
        parameter.ParameterName = "@table";
        parameter.Value = table.Name;
        command.Parameters.Add(parameter);

        var name = (string?)command.ExecuteScalar();
        if (name == null)
        {
            GetRowidPrimaryKey(connection, table);
            return;
        }

        var primaryKey = new DatabasePrimaryKey
        {
            Table = table,
            Name = name.StartsWith("sqlite_", StringComparison.Ordinal) ? string.Empty : name
        };

        _logger.PrimaryKeyFound(name, table.Name);

        command.CommandText =
            """
SELECT "name"
FROM pragma_index_info(@index, 'main')
ORDER BY "seqno"
""";

        parameter.ParameterName = "@index";
        parameter.Value = name;

        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var columnName = reader.GetString(0);
            var column = table.Columns.FirstOrDefault(c => c.Name == columnName)
                ?? table.Columns.FirstOrDefault(c => c.Name.Equals(columnName, StringComparison.OrdinalIgnoreCase));
            Check.DebugAssert(column != null, "column is null.");

            primaryKey.Columns.Add(column);
        }

        table.PrimaryKey = primaryKey;
    }

    private static void GetRowidPrimaryKey(
        DbConnection connection,
        DatabaseTable table)
    {
        using var command = connection.CreateCommand();
        command.CommandText =
            """
SELECT "name"
FROM pragma_table_info(@table, 'main')
WHERE "pk" = 1
""";

        var parameter = command.CreateParameter();
        parameter.ParameterName = "@table";
        parameter.Value = table.Name;
        command.Parameters.Add(parameter);

        using var reader = command.ExecuteReader();
        if (!reader.Read())
        {
            return;
        }

        var columnName = reader.GetString(0);
        var column = table.Columns.FirstOrDefault(c => c.Name == columnName)
            ?? table.Columns.FirstOrDefault(c => c.Name.Equals(columnName, StringComparison.OrdinalIgnoreCase));
        Check.DebugAssert(column != null, "column is null.");

        Check.DebugAssert(!reader.Read(), "Unexpected composite primary key.");

        table.PrimaryKey = new DatabasePrimaryKey
        {
            Table = table,
            Name = string.Empty,
            Columns = { column }
        };
    }

    private void GetUniqueConstraints(DbConnection connection, DatabaseTable table)
    {
        using var command1 = connection.CreateCommand();
        command1.CommandText =
            """
SELECT "name"
FROM pragma_index_list(@table, 'main')
WHERE "origin" = 'u'
ORDER BY "seq"
""";

        var parameter1 = command1.CreateParameter();
        parameter1.ParameterName = "@table";
        parameter1.Value = table.Name;
        command1.Parameters.Add(parameter1);

        using var reader1 = command1.ExecuteReader();
        while (reader1.Read())
        {
            var constraintName = reader1.GetString(0);
            var uniqueConstraint = new DatabaseUniqueConstraint
            {
                Table = table,
                Name = constraintName.StartsWith("sqlite_", StringComparison.Ordinal) ? string.Empty : constraintName
            };

            _logger.UniqueConstraintFound(constraintName, table.Name);

            using (var command2 = connection.CreateCommand())
            {
                command2.CommandText =
                    """
SELECT "name"
FROM pragma_index_info(@index, 'main')
ORDER BY "seqno"
""";

                var parameter2 = command2.CreateParameter();
                parameter2.ParameterName = "@index";
                parameter2.Value = constraintName;
                command2.Parameters.Add(parameter2);

                using var reader2 = command2.ExecuteReader();
                while (reader2.Read())
                {
                    var columnName = reader2.GetString(0);
                    var column = table.Columns.FirstOrDefault(c => c.Name == columnName)
                        ?? table.Columns.FirstOrDefault(c => c.Name.Equals(columnName, StringComparison.OrdinalIgnoreCase));
                    Check.DebugAssert(column != null, "column is null.");

                    uniqueConstraint.Columns.Add(column);
                }
            }

            table.UniqueConstraints.Add(uniqueConstraint);
        }
    }

    private void GetIndexes(DbConnection connection, DatabaseTable table)
    {
        using var command1 = connection.CreateCommand();
        command1.CommandText =
            """
SELECT "name", "unique", "partial"
FROM pragma_index_list(@table, 'main')
WHERE "origin" = 'c' AND instr("name", 'sqlite_') <> 1
ORDER BY "seq"
""";

        var parameter1 = command1.CreateParameter();
        parameter1.ParameterName = "@table";
        parameter1.Value = table.Name;
        command1.Parameters.Add(parameter1);

        using var reader1 = command1.ExecuteReader();
        while (reader1.Read())
        {
            var index = new DatabaseIndex
            {
                Table = table,
                Name = reader1.GetString(0),
                IsUnique = reader1.GetBoolean(1)
            };

            if (reader1.GetBoolean(2))
            {
                using var command3 = connection.CreateCommand();
                command3.CommandText =
                    """
SELECT "sql"
FROM "sqlite_master"
WHERE "type" = 'index' AND "name" = @index AND "tbl_name" = @table
""";

                var parameter3 = command3.CreateParameter();
                parameter3.ParameterName = "@index";
                parameter3.Value = index.Name;
                command3.Parameters.Add(parameter3);

                var parameter4 = command3.CreateParameter();
                parameter4.ParameterName = "@table";
                parameter4.Value = table.Name;
                command3.Parameters.Add(parameter4);

                index.Filter = GetIndexFilter(command3.ExecuteScalar() as string);
            }

            _logger.IndexFound(index.Name, table.Name, index.IsUnique);

            var isExpressionIndex = false;
            using (var command2 = connection.CreateCommand())
            {
                command2.CommandText =
                    """
SELECT "name", "desc"
FROM pragma_index_xinfo(@index, 'main')
WHERE key = 1
ORDER BY "seqno"
""";

                var parameter2 = command2.CreateParameter();
                parameter2.ParameterName = "@index";
                parameter2.Value = index.Name;
                command2.Parameters.Add(parameter2);

                using var reader2 = command2.ExecuteReader();
                while (reader2.Read())
                {
                    if (reader2.IsDBNull(0))
                    {
                        // The key is an expression rather than a column, which can't be represented in the model
                        isExpressionIndex = true;
                        break;
                    }

                    var name = reader2.GetString(0);
                    var column = table.Columns.FirstOrDefault(c => c.Name == name)
                        ?? table.Columns.FirstOrDefault(c => c.Name.Equals(name, StringComparison.Ordinal));
                    Check.DebugAssert(column != null, "column is null.");

                    index.Columns.Add(column);
                    index.IsDescending.Add(reader2.GetBoolean(1));
                }
            }

            if (isExpressionIndex)
            {
                _logger.ExpressionIndexSkippedWarning(index.Name, table.Name);
                continue;
            }

            table.Indexes.Add(index);
        }
    }

    // SQLite stores the CREATE INDEX statement as written, so the filter is the text following the first WHERE keyword that is
    // outside of quotes, comments and parentheses. Nothing before the filter can be an unquoted WHERE (it is a reserved word),
    // and parentheses only occur in the column list, so this doesn't need to understand the rest of the statement.
    // Comments are dropped from the filter, since they are not part of the expression and a line comment could otherwise
    // swallow whatever is appended to the filter later. Callers should only call this for indexes that SQLite reports as partial.
    private static string? GetIndexFilter(string? sql)
    {
        if (sql == null)
        {
            return null;
        }

        StringBuilder? filter = null;
        var depth = 0;
        for (var i = 0; i < sql.Length; i++)
        {
            var start = i;
            switch (SkipQuotedOrComment(sql, ref i))
            {
                case SkippedText.UnterminatedQuote:
                    return null;
                case SkippedText.Quoted:
                    filter?.Append(sql, start, i - start + 1);
                    continue;
                case SkippedText.Comment:
                    filter?.Append(' ');
                    continue;
            }

            var c = sql[i];
            switch (c)
            {
                case 'W' or 'w' when filter == null
                    && depth == 0
                    && (i == 0 || !IsIdentifierChar(sql[i - 1]))
                    && string.Compare(sql, i, "WHERE", 0, 5, StringComparison.OrdinalIgnoreCase) == 0
                    && (i + 5 == sql.Length || !IsIdentifierChar(sql[i + 5])):
                    filter = new StringBuilder();
                    i += 4;
                    break;
                default:
                    if (filter != null)
                    {
                        filter.Append(c);
                    }
                    else if (c == '(')
                    {
                        depth++;
                    }
                    else if (c == ')')
                    {
                        depth--;
                    }

                    break;
            }
        }

        return filter?.ToString().Trim() is { Length: > 0 } result ? result : null;
    }

    // pragma_foreign_key_list doesn't include deferrability, so it's read from the CREATE TABLE statement,
    // which SQLite stores as written. Returns the deferrability of each foreign key clause (REFERENCES ...)
    // in the order they are declared, or null if the statement can't be read. Only the clauses directly in
    // the column definitions and table constraints are considered, so nothing in quotes, comments or nested
    // parentheses (column lists, CHECK and DEFAULT expressions) can be mistaken for one. Like SQLite,
    // a [NOT] DEFERRABLE clause applies to the last foreign key declared before it, even in a later
    // column definition, and a later clause overrides an earlier one.
    private static List<ConstraintDeferrability>? ParseForeignKeyDeferrabilities(string? sql)
    {
        if (sql == null)
        {
            return null;
        }

        var deferrabilities = new List<ConstraintDeferrability>();
        var depth = 0;
        string? previousWord = null;
        string? expectedWord = null;
        for (var i = 0; i < sql.Length; i++)
        {
            switch (SkipQuotedOrComment(sql, ref i))
            {
                case SkippedText.UnterminatedQuote:
                    return null;
                case SkippedText.Quoted:
                    previousWord = null;
                    expectedWord = null;
                    continue;
                case SkippedText.Comment:
                    continue;
            }

            var c = sql[i];
            switch (c)
            {
                case ',' when depth == 1:
                case ')' when depth == 1:
                    // The end of a column definition or table constraint
                    if (c == ')')
                    {
                        depth--;
                    }

                    previousWord = null;
                    expectedWord = null;
                    break;
                case '(':
                    depth++;
                    break;
                case ')':
                    depth--;
                    break;
                default:
                    if (!IsIdentifierChar(c))
                    {
                        if (!char.IsWhiteSpace(c))
                        {
                            previousWord = null;
                            expectedWord = null;
                        }

                        break;
                    }

                    var start = i;
                    while (i + 1 < sql.Length && IsIdentifierChar(sql[i + 1]))
                    {
                        i++;
                    }

                    if (depth != 1)
                    {
                        break;
                    }

                    var word = sql.Substring(start, i - start + 1);
                    if (StrEquals(word, "REFERENCES"))
                    {
                        deferrabilities.Add(ConstraintDeferrability.NotDeferrable);
                        expectedWord = null;
                    }
                    else if (deferrabilities.Count > 0
                             && StrEquals(word, "DEFERRABLE"))
                    {
                        // DEFERRABLE on its own is initially immediate. NOT DEFERRABLE INITIALLY DEFERRED is immediate in SQLite.
                        if (StrEquals("NOT", previousWord))
                        {
                            deferrabilities[^1] = ConstraintDeferrability.NotDeferrable;
                            expectedWord = null;
                        }
                        else
                        {
                            deferrabilities[^1] = ConstraintDeferrability.InitiallyImmediate;
                            expectedWord = "INITIALLY";
                        }
                    }
                    else if (expectedWord != null
                             && StrEquals(word, expectedWord))
                    {
                        expectedWord = expectedWord == "INITIALLY" ? "DEFERRED" : null;
                        if (expectedWord == null)
                        {
                            deferrabilities[^1] = ConstraintDeferrability.InitiallyDeferred;
                        }
                    }
                    else
                    {
                        expectedWord = null;
                    }

                    previousWord = word;
                    break;
            }
        }

        return deferrabilities;

        static bool StrEquals(string? a, string? b) => StringComparer.OrdinalIgnoreCase.Equals(a, b);
    }

    // SQLite allows every non-ASCII character in an unquoted identifier, not just letters and digits.
    private static bool IsIdentifierChar(char c)
        => c >= '\u0080' || char.IsLetterOrDigit(c) || c is '_' or '$';

    private enum SkippedText
    {
        None,
        Quoted,
        Comment,
        UnterminatedQuote
    }

    // If a string literal, quoted identifier or comment starts at index i, moves i to its last character and returns which it was.
    // The line break ending a line comment is left for the caller, and an unterminated comment runs to the end of the statement.
    // Returns UnterminatedQuote, without moving i, if a quote has no closing quote, since the statement can't be read then.
    private static SkippedText SkipQuotedOrComment(string sql, ref int i)
    {
        switch (sql[i])
        {
            case '[':
            {
                var end = sql.IndexOf(']', i + 1);
                if (end < 0)
                {
                    return SkippedText.UnterminatedQuote;
                }

                i = end;
                return SkippedText.Quoted;
            }
            case '\'' or '"' or '`':
            {
                // A doubled quote is an escaped quote
                var quote = sql[i];
                for (var end = i + 1; end < sql.Length; end++)
                {
                    if (sql[end] != quote)
                    {
                        continue;
                    }

                    if (end + 1 < sql.Length && sql[end + 1] == quote)
                    {
                        end++;
                        continue;
                    }

                    i = end;
                    return SkippedText.Quoted;
                }

                return SkippedText.UnterminatedQuote;
            }
            case '-' when i + 1 < sql.Length && sql[i + 1] == '-':
            {
                var end = sql.IndexOf('\n', i + 2);
                i = end < 0 ? sql.Length - 1 : end - 1;
                return SkippedText.Comment;
            }
            case '/' when i + 1 < sql.Length && sql[i + 1] == '*':
            {
                var end = sql.IndexOf("*/", i + 2, StringComparison.Ordinal);
                i = end < 0 ? sql.Length - 1 : end + 1;
                return SkippedText.Comment;
            }
            default:
                return SkippedText.None;
        }
    }

    private void GetForeignKeys(DbConnection connection, DatabaseTable table, IList<DatabaseTable> tables, string? createTableStatement)
    {
        using var command1 = connection.CreateCommand();
        command1.CommandText =
            """
SELECT DISTINCT "id", "table", "on_delete", "on_update"
FROM pragma_foreign_key_list(@table, 'main')
ORDER BY "id"
""";

        var parameter1 = command1.CreateParameter();
        parameter1.ParameterName = "@table";
        parameter1.Value = table.Name;
        command1.Parameters.Add(parameter1);

        var foreignKeyCount = 0;
        var foreignKeys = new List<(long Id, DatabaseForeignKey ForeignKey)>();
        using var reader1 = command1.ExecuteReader();
        while (reader1.Read())
        {
            foreignKeyCount++;
            var id = reader1.GetInt64(0);
            var principalTableName = reader1.GetString(1);
            var onDelete = reader1.GetString(2);
            var onUpdate = reader1.GetString(3);
            var principalTable = tables.FirstOrDefault(t => t.Name == principalTableName)
                ?? tables.FirstOrDefault(t => t.Name.Equals(principalTableName, StringComparison.OrdinalIgnoreCase));

            _logger.ForeignKeyFound(table.Name, id, principalTableName, onDelete);

            if (principalTable == null)
            {
                _logger.ForeignKeyReferencesMissingTableWarning(id.ToString(), table.Name, principalTableName);
                continue;
            }

            var foreignKey = new DatabaseForeignKey
            {
                Table = table,
                Name = string.Empty,
                PrincipalTable = principalTable,
                OnDelete = ConvertToReferentialAction(onDelete),
                OnUpdate = ConvertToReferentialAction(onUpdate)
            };

            using var command2 = connection.CreateCommand();
            command2.CommandText =
                """
SELECT "seq", "from", "to"
FROM pragma_foreign_key_list(@table, 'main')
WHERE "id" = @id
ORDER BY "seq"
""";

            var parameter2 = command2.CreateParameter();
            parameter2.ParameterName = "@table";
            parameter2.Value = table.Name;
            command2.Parameters.Add(parameter2);

            var parameter3 = command2.CreateParameter();
            parameter3.ParameterName = "@id";
            parameter3.Value = id;
            command2.Parameters.Add(parameter3);

            var invalid = false;

            using (var reader2 = command2.ExecuteReader())
            {
                while (reader2.Read())
                {
                    var columnName = reader2.GetString(1);
                    var column = table.Columns.FirstOrDefault(c => c.Name == columnName)
                        ?? table.Columns.FirstOrDefault(c => c.Name.Equals(columnName, StringComparison.OrdinalIgnoreCase));
                    Check.DebugAssert(column != null, "column is null.");

                    var principalColumnName = reader2.IsDBNull(2) ? null : reader2.GetString(2);
                    DatabaseColumn? principalColumn = null;
                    if (principalColumnName != null)
                    {
                        principalColumn =
                            foreignKey.PrincipalTable.Columns.FirstOrDefault(c => c.Name == principalColumnName)
                            ?? foreignKey.PrincipalTable.Columns.FirstOrDefault(c => c.Name.Equals(
                                principalColumnName, StringComparison.OrdinalIgnoreCase));
                    }
                    else if (principalTable?.PrimaryKey != null)
                    {
                        var seq = reader2.GetInt32(0);
                        principalColumn = principalTable.PrimaryKey.Columns[seq];
                    }

                    if (principalColumn == null)
                    {
                        invalid = true;
                        _logger.ForeignKeyPrincipalColumnMissingWarning(
                            id.ToString(), table.Name, principalColumnName, principalTableName);
                        break;
                    }

                    foreignKey.Columns.Add(column);
                    foreignKey.PrincipalColumns.Add(principalColumn);
                }
            }

            if (!invalid)
            {
                table.ForeignKeys.Add(foreignKey);
                foreignKeys.Add((id, foreignKey));
            }
        }

        // pragma_foreign_key_list doesn't report constraint names, so the parsed clauses are matched to the foreign keys by position.
        // SQLite numbers the foreign keys in the reverse order of their declaration, since it adds each one to the front of the
        // table's list. This is an implementation detail rather than documented behavior, so the deferrability is only used
        // if the CREATE TABLE statement declares as many foreign keys as SQLite reports.
        if (foreignKeys.Count > 0
            && ParseForeignKeyDeferrabilities(createTableStatement) is { } deferrabilities
            && deferrabilities.Count == foreignKeyCount)
        {
            foreach (var (id, foreignKey) in foreignKeys)
            {
                foreignKey.Deferrability = deferrabilities[foreignKeyCount - 1 - (int)id];
            }
        }
    }

    private static ReferentialAction? ConvertToReferentialAction(string value)
        => value switch
        {
            "RESTRICT" => ReferentialAction.Restrict,
            "CASCADE" => ReferentialAction.Cascade,
            "SET NULL" => ReferentialAction.SetNull,
            "SET DEFAULT" => ReferentialAction.SetDefault,
            "NO ACTION" => ReferentialAction.NoAction,
            _ => null
        };
}
