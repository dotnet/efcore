// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Microsoft.Data.Sqlite.Properties;
using Microsoft.Data.Sqlite.Utilities;
using SQLitePCL;
using static Microsoft.Data.Sqlite.Utilities.IsBusyHelper;
using static SQLitePCL.raw;

namespace Microsoft.Data.Sqlite;

internal class SqliteDataRecord(
    sqlite3_stmt stmt,
    int fieldCount,
    bool hasRows,
    SqliteConnection connection,
    Action<int> addChanges,
    int totalChangesBefore)
    : SqliteValueReader, IDisposable
{
    internal class RowIdInfo(int ordinal, string tableName)
    {
        public int Ordinal { get; set; } = ordinal;
        public string TableName { get; set; } = tableName;
    }

    private byte[][]? _blobCache;
    private int?[]? _typeCache;
    private Dictionary<string, int>? _columnNameOrdinalCache;
    private string[]? _columnNameCache;
    private bool _stepped;
    private readonly Dictionary<string, RowIdInfo> RowIds = [];

    private bool _alreadyThrown;
    private bool _alreadyAddedChanges;
    private bool? _databaseEncodingIsUtf8;

    public virtual object this[string name]
        => GetValue(GetOrdinal(name));

    public virtual object this[int ordinal]
        => GetValue(ordinal);

    public override int FieldCount { get; } = fieldCount;

    public sqlite3_stmt Handle { get; } = stmt;

    public bool HasRows { get; } = hasRows;

    public override bool IsDBNull(int ordinal)
        => !_stepped || sqlite3_data_count(Handle) == 0
            ? throw new InvalidOperationException(Resources.NoData)
            : base.IsDBNull(ordinal);

    public override object GetValue(int ordinal)
        => !_stepped || sqlite3_data_count(Handle) == 0
            ? throw new InvalidOperationException(Resources.NoData)
            : base.GetValue(ordinal)!;

    public override int GetValues(object?[] values)
        => !_stepped || sqlite3_data_count(Handle) == 0
            ? throw new InvalidOperationException(Resources.NoData)
            : base.GetValues(values);

    protected override double GetDoubleCore(int ordinal)
        => sqlite3_column_double(Handle, ordinal);

    protected override long GetInt64Core(int ordinal)
        => sqlite3_column_int64(Handle, ordinal);

    protected override string GetStringCore(int ordinal)
        => sqlite3_column_text(Handle, ordinal).utf8_to_string();

    public override T GetFieldValue<T>(int ordinal)
        => typeof(T) == typeof(Stream)
            ? (T)(object)GetStream(ordinal)
            : typeof(T) == typeof(TextReader)
                ? (T)(object)GetTextReader(ordinal)
                : base.GetFieldValue<T>(ordinal)!;

    protected override byte[] GetBlob(int ordinal)
        => base.GetBlob(ordinal)!;

    protected override byte[] GetBlobCore(int ordinal)
        => sqlite3_column_blob(Handle, ordinal).ToArray();

    protected override int GetSqliteType(int ordinal)
    {
        var type = sqlite3_column_type(Handle, ordinal);
        if (type == SQLITE_NULL
            && (ordinal < 0 || ordinal >= FieldCount))
        {
            // NB: Message is provided by the framework
            throw new ArgumentOutOfRangeException(nameof(ordinal), ordinal, message: null);
        }

        return type;
    }

    protected override T GetNull<T>(int ordinal)
        => typeof(T) == typeof(DBNull) || typeof(T) == typeof(object)
            ? (T)(object)DBNull.Value
            : throw new InvalidOperationException(GetOnNullErrorMsg(ordinal));

    public virtual string GetName(int ordinal)
    {
        var name = _columnNameCache?[ordinal] ?? sqlite3_column_name(Handle, ordinal).utf8_to_string();
        if (name == null
            && (ordinal < 0 || ordinal >= FieldCount))
        {
            // NB: Message is provided by the framework
            throw new ArgumentOutOfRangeException(nameof(ordinal), ordinal, message: null);
        }

        _columnNameCache ??= new string[FieldCount];
        _columnNameCache[ordinal] = name!;

        return name!;
    }

    public virtual int GetOrdinal(string name)
    {
        if (_columnNameOrdinalCache == null)
        {
            _columnNameOrdinalCache = [];
            for (var i = 0; i < FieldCount; i++)
            {
                _columnNameOrdinalCache.TryAdd(GetName(i), i);
            }
        }

        if (_columnNameOrdinalCache.TryGetValue(name, out var ordinal))
        {
            return ordinal;
        }

        KeyValuePair<string, int>? match = null;
        foreach (var item in _columnNameOrdinalCache)
        {
            if (string.Equals(name, item.Key, StringComparison.OrdinalIgnoreCase))
            {
                if (match != null
                    && match.Value.Value != item.Value)
                {
                    throw new InvalidOperationException(
                        Resources.AmbiguousColumnName(name, match.Value.Key, item.Key));
                }

                match = item;
            }
        }

        if (match != null)
        {
            _columnNameOrdinalCache.Add(name, match.Value.Value);

            return match.Value.Value;
        }

        // IDataRecord.GetOrdinal: "If the index of the named field is not found, an IndexOutOfRangeException is thrown."
        throw new IndexOutOfRangeException(name);
    }

    public virtual string GetDataTypeName(int ordinal)
    {
        var typeName = sqlite3_column_decltype(Handle, ordinal).utf8_to_string();
        if (typeName != null)
        {
            var i = typeName.IndexOf('(');

            return i == -1
                ? typeName
                : typeName[..i];
        }

        var sqliteType = GetSqliteType(ordinal);
        switch (sqliteType)
        {
            case SQLITE_INTEGER:
                return "INTEGER";

            case SQLITE_FLOAT:
                return "REAL";

            case SQLITE_TEXT:
                return "TEXT";

            default:
                Debug.Assert(sqliteType is SQLITE_BLOB or SQLITE_NULL, "Unexpected column type: " + sqliteType);
                return "BLOB";
        }
    }

    [return: DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicFields)]
    public virtual Type GetFieldType(int ordinal)
    {
        var sqliteType = GetSqliteType(ordinal);
        if (sqliteType == SQLITE_NULL)
        {
            sqliteType = _typeCache?[ordinal] ?? Sqlite3AffinityType(GetDataTypeName(ordinal));
        }
        else
        {
            _typeCache ??= new int?[FieldCount];
            _typeCache[ordinal] = sqliteType;
        }

        return GetFieldTypeFromSqliteType(sqliteType);
    }

    [return: DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicFields)]
    internal static Type GetFieldTypeFromSqliteType(int sqliteType)
    {
        switch (sqliteType)
        {
            case SQLITE_INTEGER:
                return typeof(long);

            case SQLITE_FLOAT:
                return typeof(double);

            case SQLITE_TEXT:
                return typeof(string);

            default:
                Debug.Assert(sqliteType is SQLITE_BLOB or SQLITE_NULL, "Unexpected column type: " + sqliteType);
                return typeof(byte[]);
        }
    }

    [return: DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicFields)]
    public static Type GetFieldType(string type)
    {
        switch (type)
        {
            case "integer":
                return typeof(long);

            case "real":
                return typeof(double);

            case "text":
                return typeof(string);

            default:
                Debug.Assert(type is "blob" or null, "Unexpected column type: " + type);
                return typeof(byte[]);
        }
    }

    public virtual long GetBytes(int ordinal, long dataOffset, byte[]? buffer, int bufferOffset, int length)
    {
        using var stream = GetStream(ordinal);

        if (buffer == null)
        {
            return stream.Length;
        }

        stream.Position = dataOffset;

        return stream.Read(buffer, bufferOffset, length);
    }

    public virtual long GetChars(int ordinal, long dataOffset, char[]? buffer, int bufferOffset, int length)
    {
        using var reader = CreateTextReader(ordinal);

        if (buffer == null)
        {
            // TODO: Consider using a stackalloc buffer and reading blocks instead
            var charCount = 0;
            while (reader.Read() != -1)
            {
                charCount++;
            }

            return charCount;
        }

        for (var position = 0; position < dataOffset; position++)
        {
            if (reader.Read() == -1)
            {
                // NB: Message is provided by the framework
                throw new ArgumentOutOfRangeException(nameof(dataOffset), dataOffset, message: null);
            }
        }

        return reader.Read(buffer, bufferOffset, length);
    }

    public virtual Stream GetStream(int ordinal)
    {
        if (ordinal < 0
            || ordinal >= FieldCount)
        {
            throw new ArgumentOutOfRangeException(nameof(ordinal), ordinal, message: null);
        }

        var blobDatabaseName = sqlite3_column_database_name(Handle, ordinal).utf8_to_string();
        var blobTableName = sqlite3_column_table_name(Handle, ordinal).utf8_to_string();

        if (blobDatabaseName == null
            || blobTableName == null)
        {
            // The value came from an expression, so there is no row to open a blob on. Looking for a rowid
            // column would also hand these nulls to sqlite3_table_column_metadata, which is misuse
            return new MemoryStream(GetCachedBlob(ordinal), false);
        }

        var rowidkey = $"{blobDatabaseName}_{blobTableName}";
        if (!RowIds.TryGetValue(rowidkey, out var rowIdForOrdinal))
        {
            var pkColumns = -1L;
            for (var i = 0; i < FieldCount; i++)
            {
                if (i == ordinal)
                {
                    continue;
                }

                var databaseName = sqlite3_column_database_name(Handle, i).utf8_to_string();
                if (databaseName != blobDatabaseName)
                {
                    continue;
                }

                var tableName = sqlite3_column_table_name(Handle, i).utf8_to_string();
                if (tableName != blobTableName)
                {
                    continue;
                }

                var columnName = sqlite3_column_origin_name(Handle, i).utf8_to_string();
                if (columnName == "rowid")
                {
                    rowIdForOrdinal = new RowIdInfo(i, tableName);
                    RowIds.Add(rowidkey, rowIdForOrdinal);
                    break;
                }

                var rc = sqlite3_table_column_metadata(
                    connection.Handle,
                    databaseName,
                    tableName,
                    columnName,
                    out var dataType,
                    out var collSeq,
                    out var notNull,
                    out var primaryKey,
                    out var autoInc);
                SqliteException.ThrowExceptionForRC(rc, connection.Handle);
                if (string.Equals(dataType, "INTEGER", StringComparison.OrdinalIgnoreCase)
                    && primaryKey != 0)
                {
                    if (pkColumns < 0L)
                    {
                        using var command = connection.CreateCommand();

                        // SQLite only creates an index for a primary key that is not an alias for the rowid, for example
                        // in WITHOUT ROWID tables or with INTEGER PRIMARY KEY DESC, so the key columns count only without one
                        command.CommandText =
                            "SELECT COUNT(*) FROM pragma_table_info($table, $schema) WHERE pk != 0 "
                            + "AND NOT EXISTS (SELECT 1 FROM pragma_index_list($table, $schema) WHERE origin = 'pk');";
                        command.Parameters.AddWithValue("$table", tableName);
                        command.Parameters.AddWithValue("$schema", databaseName);

                        pkColumns = (long)command.ExecuteScalar()!;
                    }

                    if (pkColumns == 1L)
                    {
                        rowIdForOrdinal = new RowIdInfo(i, tableName);
                        RowIds.Add(rowidkey, rowIdForOrdinal);
                        break;
                    }
                }
            }

            //Debug.Assert(rowIdForOrdinal!=null);
            //debug assertion no more needed:
            //rowIdForOrdinal == null => matching rowid not found, MemoryStream returned
            //rowIdForOrdinal != null => matching rowid found, SqliteBlob returned
        }

        if (rowIdForOrdinal == null)
        {
            return new MemoryStream(GetCachedBlob(ordinal), false);
        }

        var blobColumnName = sqlite3_column_origin_name(Handle, ordinal).utf8_to_string();
        var rowid = GetInt64(rowIdForOrdinal.Ordinal);

        return new SqliteBlob(connection, blobDatabaseName, blobTableName, blobColumnName, rowid, readOnly: true);
    }

    public virtual TextReader GetTextReader(int ordinal)
        => IsDBNull(ordinal)
            ? new StringReader(string.Empty)
            : CreateTextReader(ordinal);

    private TextReader CreateTextReader(int ordinal)
        // A stream exposes text in the database encoding. SQLite only converts it when it's read as a string.
        => GetSqliteType(ordinal) == SQLITE_TEXT && !DatabaseEncodingIsUtf8()
            ? new StringReader(GetString(ordinal))
            : new StreamReader(GetStream(ordinal), Encoding.UTF8);

    private bool DatabaseEncodingIsUtf8()
        => _databaseEncodingIsUtf8 ??= connection.ExecuteScalar<string>("PRAGMA encoding;") == "UTF-8";

    public bool Read()
    {
        if (!_stepped)
        {
            _stepped = true;

            return HasRows;
        }

        if (sqlite3_data_count(Handle) == 0)
        {
            return false;
        }

        int rc;
        try
        {
            rc = sqlite3_step(Handle);
            SqliteException.ThrowExceptionForRC(rc, connection.Handle);
        }
        catch
        {
            _alreadyThrown = true;

            throw;
        }

        if (_blobCache != null)
        {
            Array.Clear(_blobCache, 0, _blobCache.Length);
        }

        if (rc != SQLITE_DONE)
        {
            return true;
        }

        AddChanges();
        _alreadyAddedChanges = true;

        return false;
    }

    public void Dispose()
        => DisposeWithBusyHandling(timeout: -1, totalElapsedTime: default);

    internal void DisposeWithBusyHandling(int timeout, TimeSpan totalElapsedTime)
    {
        int rc;

        var timer = SharedStopwatch.StartNew();

        // A write that has not been stepped to the end commits when it is reset. If that commit is busy,
        // sqlite3_reset reports it only once: resetting again returns SQLITE_OK while the write has been
        // rolled back. So retry by stepping, which retries the commit, and reset only once at the end.
        if (timeout != -1
            && !_alreadyThrown
            && sqlite3_stmt_readonly(Handle) == 0
            && sqlite3_stmt_busy(Handle) != 0)
        {
            // The statement is already mid-write and so already holds the write lock, which means this commit can't
            // fail with SQLITE_BUSY_SNAPSHOT. Hence the overload that doesn't check for it.
            while ((rc = sqlite3_step(Handle)) == SQLITE_ROW
                || IsBusy(rc))
            {
                if (rc == SQLITE_ROW)
                {
                    continue;
                }

                if (timeout != 0
                    && (totalElapsedTime + timer.Elapsed).TotalMilliseconds >= timeout * 1000L)
                {
                    break;
                }

                Thread.Sleep(150);
            }
        }

        rc = sqlite3_reset(Handle);

        if (!_alreadyThrown)
        {
            SqliteException.ThrowExceptionForRC(rc, connection.Handle);
        }

        if (!_alreadyAddedChanges)
        {
            AddChanges();
        }
    }

    private void AddChanges()
    {
        if (sqlite3_stmt_readonly(Handle) != 0)
        {
            return;
        }

        // sqlite3_changes() keeps returning the row count of the most recent INSERT, UPDATE, or DELETE when
        // the statement didn't change any rows itself (e.g. PRAGMA journal_mode), so only use it when
        // sqlite3_total_changes() shows that this statement actually changed something.
        var changes = sqlite3_total_changes(connection.Handle) - totalChangesBefore > 0
            ? sqlite3_changes(connection.Handle)
            : 0;
        addChanges(changes);
    }

    private byte[] GetCachedBlob(int ordinal)
    {
        if (ordinal < 0
            || ordinal >= FieldCount)
        {
            // NB: Message is provided by the framework
            throw new ArgumentOutOfRangeException(nameof(ordinal), ordinal, message: null);
        }

        var blob = _blobCache?[ordinal];
        if (blob == null)
        {
            blob = GetBlob(ordinal);
            _blobCache ??= new byte[FieldCount][];
            _blobCache[ordinal] = blob;
        }

        return blob;
    }

    internal static int Sqlite3AffinityType(string dataTypeName)
    {
        if (dataTypeName == null)
        {
            // if no type is specified then the column has affinity BLOB
            return SQLITE_BLOB;
        }

        var typeRules = new Func<string, int?>[]
        {
            name => Contains(name, "INT") ? SQLITE_INTEGER : null,
            name => Contains(name, "CHAR")
                || Contains(name, "CLOB")
                || Contains(name, "TEXT")
                    ? SQLITE_TEXT
                    : null,
            name => Contains(name, "BLOB") ? SQLITE_BLOB : null,
            name => Contains(name, "REAL")
                || Contains(name, "FLOA")
                || Contains(name, "DOUB")
                    ? SQLITE_FLOAT
                    : null
        };

        return typeRules.Select(r => r(dataTypeName)).FirstOrDefault(r => r != null) ?? SQLITE_TEXT; // code NUMERICAL affinity as TEXT
    }

    private static bool Contains(string haystack, string needle)
        => haystack.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;
}
