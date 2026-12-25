// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite.Properties;
using Xunit;
using static SQLitePCL.raw;

namespace Microsoft.Data.Sqlite;

public class SqliteConnectionTest
{
    [Fact]
    public void Ctor_sets_connection_string()
    {
        var connectionString = "Data Source=test.db";

        var connection = new SqliteConnection(connectionString);

        Assert.Equal(connectionString, connection.ConnectionString);
    }

    [Fact]
    public void ConnectionString_defaults_to_empty()
    {
        var connection = new SqliteConnection();

        Assert.Empty(connection.ConnectionString);
    }

    [Fact]
    public void ConnectionString_coalesces_to_empty()
    {
        var connection = new SqliteConnection { ConnectionString = null };

        Assert.NotNull(connection.ConnectionString);
        Assert.Empty(connection.ConnectionString);
    }

    [Fact]
    public void ConnectionString_setter_throws_when_open()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();

        var ex = Assert.Throws<InvalidOperationException>(() => connection.ConnectionString = "Data Source=test.db");

        Assert.Equal(Resources.ConnectionStringRequiresClosedConnection, ex.Message);
    }

    [Fact]
    public void ConnectionString_gets_and_sets_value()
    {
        var connection = new SqliteConnection();
        var connectionString = "Data Source=test.db";

        connection.ConnectionString = connectionString;

        Assert.Equal(connectionString, connection.ConnectionString);
    }

    [Fact]
    public void Database_returns_value()
    {
        var connection = new SqliteConnection();

        Assert.Equal("main", connection.Database);
    }

    [Fact]
    public void DataSource_returns_connection_string_data_source_when_closed()
    {
        var connection = new SqliteConnection("Data Source=test.db");

        Assert.Equal("test.db", connection.DataSource);
    }

    [Fact]
    public void DataSource_returns_actual_filename_when_open()
    {
        using var connection = new SqliteConnection("Data Source=test.db");
        connection.Open();

        var result = connection.DataSource;

        Assert.True(Path.IsPathRooted(result));
        Assert.Equal("test.db", Path.GetFileName(result));
    }

    [Fact]
    public void DefaultTimeout_defaults_to_30()
    {
        var connection = new SqliteConnection();

        Assert.Equal(30, connection.DefaultTimeout);
    }

    [Fact]
    public void DefaultTimeout_defaults_to_connection_string()
    {
        var connection = new SqliteConnection("Default Timeout=1");

        Assert.Equal(1, connection.DefaultTimeout);
    }

    [Fact]
    public void DefaultTimeout_throws_when_negative()
    {
        var connection = new SqliteConnection();

        Assert.Throws<ArgumentOutOfRangeException>(() => connection.DefaultTimeout = -1);
        Assert.Equal(30, connection.DefaultTimeout);
    }

    [Fact]
    public void DefaultTimeout_works()
    {
        var connection = new SqliteConnection("Default Timeout=1") { DefaultTimeout = 2 };

        Assert.Equal(2, connection.DefaultTimeout);
    }

    [Fact]
    public void ServerVersion_returns_value()
    {
        var connection = new SqliteConnection();

        var version = connection.ServerVersion;

        Assert.StartsWith("3.", version);
    }

    [Fact]
    public void State_closed_by_default()
    {
        var connection = new SqliteConnection();

        Assert.Equal(ConnectionState.Closed, connection.State);
    }

    [Fact]
    public void Open_works_when_no_connection_string()
    {
        using var connection = new SqliteConnection();

        connection.Open();
    }

    [Theory]
    [InlineData(@"|DataDirectory|\local.db")]
    [InlineData("|DataDirectory|/local.db")]
    [InlineData("|datadirectory|/local.db")]
    public void Open_adjusts_data_directory_path_when_separator_after_macro(string dataSource)
    {
        if (Path.DirectorySeparatorChar != '\\'
            && dataSource.Contains('\\'))
        {
            // A backslash is a regular file name character on Unix
            return;
        }

        var dataSubDirectory = Path.Combine(AppContext.BaseDirectory, "DataFolder");

        if (!Directory.Exists(dataSubDirectory))
        {
            Directory.CreateDirectory(dataSubDirectory);
        }

        AppDomain.CurrentDomain.SetData("DataDirectory", dataSubDirectory);

        try
        {
            using var connection = new SqliteConnection("Data Source=" + dataSource);
            connection.Open();

            Assert.Equal(Path.Combine(dataSubDirectory, "local.db"), connection.DataSource);
        }
        finally
        {
            AppDomain.CurrentDomain.SetData("DataDirectory", null);
        }
    }

    [Fact]
    public void Open_adjusts_data_directory_path()
    {
        var dataSubDirectory = Path.Combine(AppContext.BaseDirectory, "DataFolder");

        if (!Directory.Exists(dataSubDirectory))
        {
            Directory.CreateDirectory(dataSubDirectory);
        }

        AppDomain.CurrentDomain.SetData("DataDirectory", dataSubDirectory);

        try
        {
            using var connection = new SqliteConnection("Data Source=|DataDirectory|local.db");
            connection.Open();

            Assert.Equal(Path.Combine(dataSubDirectory, "local.db"), connection.DataSource);
        }
        finally
        {
            AppDomain.CurrentDomain.SetData("DataDirectory", null);
        }
    }

    [Fact]
    public void Open_adjusts_relative_path()
    {
        using var connection = new SqliteConnection("Data Source=local.db");
        connection.Open();

        Assert.Equal(Path.Combine(AppContext.BaseDirectory, "local.db"), connection.DataSource);
    }

    [Fact]
    public void Open_throws_when_error()
    {
        using var connection = new SqliteConnection("Data Source=file:data.db?mode=invalidmode");
        var ex = Assert.Throws<SqliteException>(connection.Open);

        Assert.Equal(SQLITE_ERROR, ex.SqliteErrorCode);
    }

    [Fact]
    public void Open_works()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");

        var raised = false;
        StateChangeEventHandler handler = (sender, e) =>
        {
            raised = true;

            Assert.Equal(connection, sender);
            Assert.Equal(ConnectionState.Closed, e.OriginalState);
            Assert.Equal(ConnectionState.Open, e.CurrentState);
        };

        connection.StateChange += handler;
        try
        {
            connection.Open();

            Assert.True(raised);
            Assert.Equal(ConnectionState.Open, connection.State);
        }
        finally
        {
            connection.StateChange -= handler;
        }
    }

    [Fact]
    public void Open_works_when_readonly()
    {
        using (var connection = new SqliteConnection("Data Source=readonly.db"))
        {
            connection.Open();

            connection.ExecuteNonQuery("CREATE TABLE IF NOT EXISTS Idomic (Word TEXT);");
        }

        using (var connection = new SqliteConnection("Data Source=readonly.db;Mode=ReadOnly"))
        {
            connection.Open();

            var ex = Assert.Throws<SqliteException>(() => connection.ExecuteNonQuery("INSERT INTO Idomic VALUES ('arimfexendrapuse');"));

            Assert.Equal(SQLITE_READONLY, ex.SqliteErrorCode);
        }
    }

    [Fact]
    public void Open_works_when_readwrite()
    {
        using var connection = new SqliteConnection("Data Source=readwrite.db;Mode=ReadWrite");
        var ex = Assert.Throws<SqliteException>(connection.Open);

        Assert.Equal(SQLITE_CANTOPEN, ex.SqliteErrorCode);
    }

    [Fact]
    public void Open_works_when_memory_shared()
    {
        var connectionString = "Data Source=people;Mode=Memory;Cache=Shared";

        using var connection1 = new SqliteConnection(connectionString);
        connection1.Open();

        connection1.ExecuteNonQuery(
            "CREATE TABLE Person (Name TEXT);" + "INSERT INTO Person VALUES ('Waldo');");

        using var connection2 = new SqliteConnection(connectionString);
        connection2.Open();

        var name = connection2.ExecuteScalar<string>("SELECT Name FROM Person;");
        Assert.Equal("Waldo", name);
    }

    [Fact]
    public void Open_works_when_password()
        =>
#if E_SQLITE3 || WINSQLITE3
            Open_works_when_password_unsupported();
#elif SQLITE3MC
            Open_works_when_password_supported();
#elif SQLITE3
            Open_works_when_password_might_be_supported();
#else
#error Unexpected native library
#endif

    private void Open_works_when_password_unsupported()
    {
        using var connection = new SqliteConnection("Data Source=encrypted.db;Password=password");
        var stateChangeRaised = false;
        connection.StateChange += (sender, e) => stateChangeRaised = true;

        var ex = Assert.Throws<InvalidOperationException>(connection.Open);

        Assert.Equal(Resources.EncryptionNotSupported(GetNativeLibraryName()), ex.Message);
        Assert.False(stateChangeRaised);
        Assert.Equal(ConnectionState.Closed, connection.State);
    }

    private void Open_works_when_password_supported()
    {
        using var connection1 = new SqliteConnection("Data Source=encrypted.db;Password=password");
        connection1.Open();

        // NB: The file is only encrypted after writing
        connection1.ExecuteNonQuery("CREATE TABLE IF NOT EXISTS dual (dummy)");

        using var connection2 = new SqliteConnection("Data Source=encrypted.db;Password=wrong");
        var stateChangeRaised = false;
        connection2.StateChange += (sender, e) => stateChangeRaised = true;

        var ex = Assert.Throws<SqliteException>(connection2.Open);

        Assert.Equal(SQLITE_NOTADB, ex.SqliteErrorCode);
        Assert.False(stateChangeRaised);
        Assert.Equal(ConnectionState.Closed, connection2.State);
    }

    private void Open_works_when_password_might_be_supported()
    {
        using var connection = new SqliteConnection("Data Source=encrypted.db;Password=password");
        connection.Open();
    }

#if SQLITE3MC
    [Fact]
    public void Open_decrypts_lazily_when_no_password()
    {
        try
        {
            using var connection1 = new SqliteConnection("Data Source=encrypted2.db;Password=password");
            connection1.Open();

            // NB: The file is only encrypted after writing
            connection1.ExecuteNonQuery(
                "CREATE TABLE IF NOT EXISTS data (value); INSERT INTO data (value) VALUES (1);");

            using var connection2 = new SqliteConnection("Data Source=encrypted2.db");
            connection2.Open();
            connection2.ExecuteNonQuery("PRAGMA key = 'password';");

            var value = connection2.ExecuteScalar<long>("SELECT value FROM data;");

            Assert.Equal(1L, value);
        }
        finally
        {
            SqliteConnection.ClearPool(new SqliteConnection("Data Source=encrypted2.db;Password=password"));
            SqliteConnection.ClearPool(new SqliteConnection("Data Source=encrypted2.db"));
            File.Delete("encrypted2.db");
        }
    }
#endif

    [Theory, InlineData("True", 1L), InlineData("False", 0L)]
    public void Open_works_when_foreign_keys(string foreignKeys, long expected)
    {
        using var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=" + foreignKeys);
        connection.Open();

        Assert.Equal(expected, connection.ExecuteScalar<long>("PRAGMA foreign_keys;"));
    }

    [Theory, InlineData("Off", 0L), InlineData("Normal", 1L), InlineData("Full", 2L), InlineData("Extra", 3L)]
    public void Open_works_when_synchronous(string synchronous, long expected)
    {
        using var connection = new SqliteConnection("Data Source=:memory:;Synchronous=" + synchronous);
        connection.Open();

        Assert.Equal(expected, connection.ExecuteScalar<long>("PRAGMA synchronous;"));
    }

    [Fact]
    public void Open_works_when_recursive_triggers()
    {
        using var connection = new SqliteConnection("Data Source=:memory:;Recursive Triggers=True");
        connection.Open();

        Assert.Equal(1L, connection.ExecuteScalar<long>("PRAGMA recursive_triggers;"));
    }

    [Fact]
    public void Open_works_when_vfs()
    {
        var vfs = Environment.OSVersion.Platform == PlatformID.Win32NT
            ? "win32-longpath"
            : "unix-dotfile";
        using var connection = new SqliteConnection($"Data Source=:memory:;Vfs={vfs}");
        connection.Open();
    }

    [Fact]
    public void Open_throws_when_vfs_invalid()
    {
        using var connection = new SqliteConnection("Data Source=:memory:;Vfs=invalidvfs");
        Assert.Throws<SqliteException>(connection.Open);
    }

    [Fact]
    public void BackupDatabase_works()
    {
        using var connection1 = new SqliteConnection("Data Source=:memory:");
        connection1.Open();

        connection1.ExecuteNonQuery(
            "CREATE TABLE Person (Name TEXT);" + "INSERT INTO Person VALUES ('Waldo');");

        using var connection2 = new SqliteConnection("Data Source=:memory:");
        connection2.Open();
        connection1.BackupDatabase(connection2);

        var name = connection2.ExecuteScalar<string>("SELECT Name FROM Person;");
        Assert.Equal("Waldo", name);
    }

    [Fact]
    public void BackupDatabase_works_when_destination_closed()
    {
        using var source = new SqliteConnection("Data Source=:memory:");
        using var destination = new SqliteConnection("Data Source=:memory:");
        source.Open();
        source.ExecuteNonQuery("CREATE TABLE Data (Value); INSERT INTO Data VALUES (0);");

        source.BackupDatabase(destination);
    }

    [Fact]
    public void BackupDatabase_throws_when_closed()
    {
        var source = new SqliteConnection();
        var destination = new SqliteConnection();

        var ex = Assert.Throws<InvalidOperationException>(() => source.BackupDatabase(destination));

        Assert.Equal(Resources.CallRequiresOpenConnection("BackupDatabase"), ex.Message);
    }

    [Fact]
    public void BackupDatabase_throws_when_destination_null()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();

        var ex = Assert.Throws<ArgumentNullException>(() => connection.BackupDatabase(null!));

        Assert.Equal("destination", ex.ParamName);
    }

    [Fact]
    public void BackupDatabase_throws_with_correct_message()
    {
        using var source = new SqliteConnection("Data Source=:memory:");
        using var destination = new SqliteConnection("Data Source=:memory:");
        source.Open();
        source.ExecuteNonQuery("CREATE TABLE Data (Value); INSERT INTO Data VALUES (0);");

        using (source.BeginTransaction())
        {
            source.ExecuteNonQuery("UPDATE Data SET Value = 1;");

            var ex = Assert.Throws<SqliteException>(() => source.BackupDatabase(destination));
            Assert.Equal(SQLITE_BUSY, ex.SqliteErrorCode);
        }
    }

    [Fact]
    public async System.Threading.Tasks.Task BackupDatabase_retries_until_other_connection_releases_lock()
    {
        var dbName = Path.GetRandomFileName();
        var connectionString = $"Data Source={dbName};Pooling=False";
        try
        {
            using var blocker = new SqliteConnection(connectionString);
            blocker.Open();
            blocker.ExecuteNonQuery("CREATE TABLE Data (Value); INSERT INTO Data VALUES (1);");

            blocker.ExecuteNonQuery("BEGIN EXCLUSIVE; UPDATE Data SET Value = 2;");

            var releaseTask = System.Threading.Tasks.Task.Run(
                async () =>
                {
                    await System.Threading.Tasks.Task.Delay(200);
                    blocker.ExecuteNonQuery("COMMIT;");
                });

            using var source = new SqliteConnection(connectionString);
            using var destination = new SqliteConnection("Data Source=:memory:");
            source.Open();
            destination.Open();
            source.BackupDatabase(destination);

            await releaseTask;
            if (destination.State != System.Data.ConnectionState.Open)
            {
                destination.Open();
            }

            Assert.Equal(2L, destination.ExecuteScalar<long>("SELECT Value FROM Data;"));
        }
        finally
        {
            File.Delete(dbName);
        }
    }

    [Fact]
    public void Open_works_when_uri()
    {
        using var connection = new SqliteConnection("Data Source=file:readwrite.db?mode=rw");
        var ex = Assert.Throws<SqliteException>(connection.Open);

        Assert.Equal(SQLITE_CANTOPEN, ex.SqliteErrorCode);
    }

    [Fact]
    public void Close_works()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();

        var raised = false;
        StateChangeEventHandler handler = (sender, e) =>
        {
            raised = true;

            Assert.Equal(connection, sender);
            Assert.Equal(ConnectionState.Open, e.OriginalState);
            Assert.Equal(ConnectionState.Closed, e.CurrentState);
        };

        connection.StateChange += handler;
        try
        {
            connection.Close();

            Assert.True(raised);
            Assert.Equal(ConnectionState.Closed, connection.State);
        }
        finally
        {
            connection.StateChange -= handler;
        }
    }

    [Fact]
    public void Close_can_be_called_before_open()
    {
        var connection = new SqliteConnection();

        connection.Close();
    }

    [Fact]
    public void Close_can_be_called_more_than_once()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();

        connection.Close();
        connection.Close();
    }

    [Fact]
    public void Dispose_closes_connection()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();

        connection.Dispose();

        Assert.Equal(ConnectionState.Closed, connection.State);
    }

    [Fact]
    public void Dispose_can_be_called_more_than_once()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();

        connection.Dispose();
        connection.Dispose();
    }

    [Fact]
    public void CreateCommand_returns_command()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();

        using var transaction = connection.BeginTransaction();
        var command = connection.CreateCommand();

        Assert.NotNull(command);
        Assert.Same(connection, command.Connection);
        Assert.Same(transaction, command.Transaction);
    }

    [Fact]
    public void CreateCollation_works()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        connection.CreateCollation("MY_NOCASE", (s1, s2) => string.Compare(s1, s2, StringComparison.OrdinalIgnoreCase));

        Assert.Equal(1L, connection.ExecuteScalar<long>("SELECT 'Νικοσ' = 'ΝΙΚΟΣ' COLLATE MY_NOCASE;"));
    }

    [Fact]
    public void CreateCollation_with_null_comparer_works()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        connection.CreateCollation("MY_NOCASE", (s1, s2) => string.Compare(s1, s2, StringComparison.OrdinalIgnoreCase));
        connection.CreateCollation("MY_NOCASE", null);

        var ex = Assert.Throws<SqliteException>(() => connection.ExecuteScalar<long>("SELECT 'Νικοσ' = 'ΝΙΚΟΣ' COLLATE MY_NOCASE;"));

        Assert.Equal(
            Resources.SqliteNativeError(SQLITE_ERROR, "no such collation sequence: MY_NOCASE")
            + " " + Resources.SqliteExtendedErrorCode($"{SqliteException.SQLITE_ERROR_MISSING_COLLSEQ} (SQLITE_ERROR_MISSING_COLLSEQ)"),
            ex.Message);
    }

    [Fact]
    public void CreateCollation_works_when_closed()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.CreateCollation("MY_NOCASE", (s1, s2) => string.Compare(s1, s2, StringComparison.OrdinalIgnoreCase));
        connection.Open();

        Assert.Equal(1L, connection.ExecuteScalar<long>("SELECT 'Νικοσ' = 'ΝΙΚΟΣ' COLLATE MY_NOCASE;"));
    }

    [Fact]
    public void CreateCollation_throws_with_empty_name()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var ex = Assert.Throws<ArgumentNullException>(() => connection.CreateCollation(null!, null));

        Assert.Equal("name", ex.ParamName);
    }

    [Fact]
    public void CreateCollation_works_with_state()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var list = new List<string>();
        connection.CreateCollation(
            "MY_NOCASE",
            list,
            (l, s1, s2) =>
            {
                l.Add("Invoked");
                return string.Compare(s1, s2, StringComparison.OrdinalIgnoreCase);
            });

        Assert.Equal(1L, connection.ExecuteScalar<long>("SELECT 'Νικοσ' = 'ΝΙΚΟΣ' COLLATE MY_NOCASE;"));
        var item = Assert.Single(list);
        Assert.Equal("Invoked", item);
    }

    [Fact]
    public void CreateFunction_works_when_closed()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.CreateFunction("test", 1L, (long state, long x, int y) => $"{state} {x} {y}");
        connection.Open();

        var result = connection.ExecuteScalar<string>("SELECT test(2, 3);");

        Assert.Equal("1 2 3", result);
    }

    [Fact]
    public void CreateFunction_throws_when_no_name()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var ex = Assert.Throws<ArgumentNullException>(() => connection.CreateFunction(null!, () => 1L));

        Assert.Equal("name", ex.ParamName);
    }

    [Fact]
    public void CreateFunction_works()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        connection.CreateFunction("test", 1L, (long state, long x, int y) => $"{state} {x} {y}");

        var result = connection.ExecuteScalar<string>("SELECT test(2, 3);");

        Assert.Equal("1 2 3", result);
    }

    [Fact]
    public void CreateFunction_works_when_params()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        connection.CreateFunction(
            "test",
            args => string.Join(", ", args.Select(a => a?.GetType().FullName ?? "(null)")));

        var result = connection.ExecuteScalar<string>("SELECT test(1, 3.1, 'A', X'7E57', NULL);");

        Assert.Equal("System.Int64, System.Double, System.String, System.Byte[], (null)", result);
    }

    [Fact]
    public void CreateFunction_works_when_exception()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        connection.CreateFunction<long>("test", () => throw new Exception("Test"));

        var ex = Assert.Throws<SqliteException>(() => connection.ExecuteScalar<long>("SELECT test();"));

        Assert.Equal(Resources.SqliteNativeError(SQLITE_ERROR, "Test"), ex.Message);
    }

    [Fact]
    public void CreateFunction_works_when_sqlite_exception()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        connection.CreateFunction<long>("test", () => throw new SqliteException("Test", 200));

        var ex = Assert.Throws<SqliteException>(() => connection.ExecuteScalar<long>("SELECT test();"));

        Assert.Equal(Resources.SqliteNativeError(200, "Test"), ex.Message);
    }

    [Fact]
    public void CreateFunction_works_when_null()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        connection.CreateFunction("test", () => 1L);
        connection.CreateFunction("test", default(Func<long>));

        var ex = Assert.Throws<SqliteException>(() => connection.ExecuteScalar<long>("SELECT test();"));

        Assert.Equal(Resources.SqliteNativeError(SQLITE_ERROR, "no such function: test"), ex.Message);
    }

    [Fact]
    public void CreateFunction_works_when_result_null()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        connection.CreateFunction<object?>("test", () => null);

        var result = connection.ExecuteScalar<object>("SELECT test();");

        Assert.Equal(DBNull.Value, result);
    }

    [Fact]
    public void CreateFunction_works_when_result_DBNull()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        connection.CreateFunction<object>("test", () => DBNull.Value);

        var result = connection.ExecuteScalar<object>("SELECT test();");

        Assert.Equal(DBNull.Value, result);
    }

    [Fact]
    public void CreateFunction_works_when_parameter_null_and_type_nullable()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        connection.CreateFunction("test", (long? x) => x == null);

        var result = connection.ExecuteScalar<long>("SELECT test(NULL);");

        Assert.Equal(1L, result);
    }

    [Fact]
    public void CreateFunction_works_when_parameter_null_but_type_long()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        connection.CreateFunction("test", (long x) => x);

        var ex = Assert.Throws<SqliteException>(() => connection.ExecuteScalar<long>("SELECT test(NULL);"));

        Assert.Equal(
            Resources.SqliteNativeError(SQLITE_ERROR, Resources.UDFCalledWithNull("test", 0)),
            ex.Message);
    }

    [Fact]
    public void CreateFunction_works_when_parameter_null_but_type_double()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        connection.CreateFunction("test", (double x) => x);

        var ex = Assert.Throws<SqliteException>(() => connection.ExecuteScalar<double>("SELECT test(NULL);"));

        Assert.Equal(
            Resources.SqliteNativeError(SQLITE_ERROR, Resources.UDFCalledWithNull("test", 0)),
            ex.Message);
        Assert.Equal(SQLITE_ERROR, ex.SqliteErrorCode);
    }

    [Fact]
    public void CreateFunction_works_when_parameter_null_and_type_string()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        connection.CreateFunction("test", (string? x) => x == null);

        var result = connection.ExecuteScalar<long>("SELECT test(NULL);");

        Assert.Equal(1L, result);
    }

    [Fact]
    public void CreateFunction_works_when_parameter_null_and_type_byteArray()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        connection.CreateFunction("test", (byte[] x) => x == null);

        var result = connection.ExecuteScalar<long>("SELECT test(NULL);");

        Assert.Equal(1L, result);
    }

    [Fact]
    public void CreateFunction_works_when_parameter_empty_blob()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        connection.CreateFunction("test", (byte[] x) => x?.Length == 0);

        var result = connection.ExecuteScalar<long>("SELECT test(X'');");

        Assert.Equal(1L, result);
    }

    [Fact]
    public void CreateFunction_is_non_deterministic()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();

        connection.ExecuteNonQuery("CREATE TABLE Data (Value); INSERT INTO Data VALUES (0);");
        connection.CreateFunction("test", (double x) => x);

        var ex = Assert.Throws<SqliteException>(()
            => connection.ExecuteNonQuery("CREATE INDEX InvalidIndex ON Data (Value) WHERE test(Value) = 0;"));

        Assert.Equal(
            Resources.SqliteNativeError(SQLITE_ERROR, "non-deterministic functions prohibited in partial index WHERE clauses"),
            ex.Message);
    }

    [Fact]
    public void CreateFunction_deterministic_param_works()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();

        connection.ExecuteNonQuery("CREATE TABLE Data (Value); INSERT INTO Data VALUES (0);");
        connection.CreateFunction("test", (double x) => x, true);

        Assert.Equal(0, connection.ExecuteNonQuery("CREATE INDEX InvalidIndex ON Data (Value) WHERE test(Value) = 0;"));
    }

    [Fact]
    public void CreateFunction_deterministic_param_works_when_closed()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.CreateFunction("test", (double x) => x, isDeterministic: true);
        connection.Open();

        connection.ExecuteNonQuery("CREATE TABLE Data (Value); INSERT INTO Data VALUES (0);");

        Assert.Equal(0, connection.ExecuteNonQuery("CREATE INDEX ValidIndex ON Data (Value) WHERE test(Value) = 0;"));
    }

    [Fact]
    public void CreateFunction_deterministic_param_works_after_reopen()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        connection.CreateFunction("test", (double x) => x, isDeterministic: true);
        connection.Close();
        connection.Open();

        connection.ExecuteNonQuery("CREATE TABLE Data (Value); INSERT INTO Data VALUES (0);");

        Assert.Equal(0, connection.ExecuteNonQuery("CREATE INDEX ValidIndex ON Data (Value) WHERE test(Value) = 0;"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CreateFunction_replaces_aggregate_with_same_name_after_reopen(bool createWhenClosed)
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        if (!createWhenClosed)
        {
            connection.Open();
        }

        connection.CreateAggregate("test", 0L, (long a, long x) => a + x);
        connection.CreateFunction("test", (long x) => x * 10);
        connection.Close();
        connection.Open();

        using var reader = connection.ExecuteReader("SELECT test(x) FROM (SELECT 1 AS x UNION ALL SELECT 2) ORDER BY 1;");

        Assert.True(reader.Read());
        Assert.Equal(10L, reader.GetInt64(0));
        Assert.True(reader.Read());
        Assert.Equal(20L, reader.GetInt64(0));
        Assert.False(reader.Read());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CreateAggregate_replaces_function_with_same_name_after_reopen(bool createWhenClosed)
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        if (!createWhenClosed)
        {
            connection.Open();
        }

        connection.CreateFunction("test", (long x) => x * 10);
        connection.CreateAggregate("test", 0L, (long a, long x) => a + x);
        connection.Close();
        connection.Open();

        using var reader = connection.ExecuteReader("SELECT test(x) FROM (SELECT 1 AS x UNION ALL SELECT 2);");

        Assert.True(reader.Read());
        Assert.Equal(3L, reader.GetInt64(0));
        Assert.False(reader.Read());
    }

    [Fact]
    public void CreateAggregate_deterministic_param_works_when_closed()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        if (new Version(connection.ServerVersion) < new Version(3, 30, 0))
        {
            // Skip. pragma_function_list doesn't report flags
            return;
        }

        connection.CreateAggregate("test", 0L, (long a, long x) => a + x, isDeterministic: true);
        connection.Open();

        Assert.Equal(
            (long)SQLITE_DETERMINISTIC,
            connection.ExecuteScalar<long>(
                $"SELECT flags & {SQLITE_DETERMINISTIC} FROM pragma_function_list WHERE name = 'test' AND type = 'a';"));
    }

    [Fact]
    public void CreateAggregate_works_when_closed()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.CreateAggregate(
            "test",
            "A",
            (string a, string x, int y) => a + x + y,
            a => a + "Z");
        connection.Open();
        connection.ExecuteNonQuery("CREATE TABLE dual2 (dummy1, dummy2); INSERT INTO dual2 (dummy1, dummy2) VALUES ('X', 1);");

        var result = connection.ExecuteScalar<string>("SELECT test(dummy1, dummy2) FROM dual2;");

        Assert.Equal("AX1Z", result);
    }

    [Fact]
    public void CreateAggregate_throws_when_no_name()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var ex = Assert.Throws<ArgumentNullException>(() => connection.CreateAggregate(null!, (string? _) => "A"));

        Assert.Equal("name", ex.ParamName);
    }

    [Fact]
    public void CreateAggregate_works()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        connection.ExecuteNonQuery("CREATE TABLE dual2 (dummy1, dummy2); INSERT INTO dual2 (dummy1, dummy2) VALUES ('X', 1);");
        connection.CreateAggregate(
            "test",
            "A",
            (string a, string x, int y) => a + x + y,
            a => a + "Z");

        var result = connection.ExecuteScalar<string>("SELECT test(dummy1, dummy2) FROM dual2;");

        Assert.Equal("AX1Z", result);
    }

    [Fact]
    public void CreateAggregate_works_called_twice()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        connection.ExecuteNonQuery("CREATE TABLE dual2 (dummy1, dummy2); INSERT INTO dual2 (dummy1, dummy2) VALUES ('X', 'Y');");
        connection.CreateAggregate(
            "test",
            "A",
            (string a, string x, string y) => a + x + y,
            a => a + "Z");

        var result = connection.ExecuteScalar<string>("SELECT test(dummy1, dummy2) FROM dual2;");
        Assert.Equal("AXYZ", result);

        result = connection.ExecuteScalar<string>("SELECT test(dummy1, dummy2) FROM dual2;");
        Assert.Equal("AXYZ", result);
    }

    [Fact]
    public void CreateAggregate_works_called_twice_in_same_query()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        connection.ExecuteNonQuery("CREATE TABLE dual2 (dummy1, dummy2); INSERT INTO dual2 (dummy1, dummy2) VALUES ('X', 'Y');");
        connection.CreateAggregate(
            "test",
            "A",
            (string a, string x, string y) => a + x + y,
            a => a + "Z");

        using var reader = connection.ExecuteReader("SELECT test(dummy1, dummy2), test(dummy2, dummy1) FROM dual2;");
        Assert.True(reader.Read());

        Assert.Equal("AXYZ", reader.GetString(0));
        Assert.Equal("AYXZ", reader.GetString(1));

        Assert.False(reader.Read());
    }

    [Fact]
    public void CreateAggregate_works_when_no_rows()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        connection.ExecuteNonQuery("CREATE TABLE dual2 (dummy1, dummy2);");
        connection.CreateAggregate(
            "test",
            "A",
            (string a, string x, string y) => a + x + y,
            a => a + "Z");

        var result = connection.ExecuteScalar<string>("SELECT test(dummy1, dummy2) FROM dual2;");

        Assert.Equal("AZ", result);
    }

    [Fact]
    public void CreateAggregate_works_when_params()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        connection.ExecuteNonQuery("CREATE TABLE dual (dummy); INSERT INTO dual (dummy) VALUES ('X');");
        connection.CreateAggregate("test", (string? a, object?[] args) => a + string.Join(", ", args) + "; ");

        var result = connection.ExecuteScalar<string>("SELECT test(dummy) FROM dual;");

        Assert.Equal("X; ", result);
    }

    [Fact]
    public void CreateAggregate_works_when_exception_during_step()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        connection.ExecuteNonQuery("CREATE TABLE dual (dummy); INSERT INTO dual (dummy) VALUES ('X');");
        connection.CreateAggregate("test", (string? _) => throw new Exception("Test"));

        var ex = Assert.Throws<SqliteException>(() => connection.ExecuteScalar<string>("SELECT test() FROM dual;"));

        Assert.Equal(Resources.SqliteNativeError(SQLITE_ERROR, "Test"), ex.Message);
    }

    [Fact]
    public void CreateAggregate_works_when_exception_during_final()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        connection.ExecuteNonQuery("CREATE TABLE dual (dummy); INSERT INTO dual (dummy) VALUES ('X');");
        connection.CreateAggregate<string, string>("test", "A", _ => "B", a => throw new Exception("Test"));

        var ex = Assert.Throws<SqliteException>(() => connection.ExecuteScalar<string>("SELECT test() FROM dual;"));

        Assert.Equal(Resources.SqliteNativeError(SQLITE_ERROR, "Test"), ex.Message);
    }

    [Fact]
    public void CreateAggregate_works_when_sqlite_exception()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        connection.ExecuteNonQuery("CREATE TABLE dual (dummy); INSERT INTO dual (dummy) VALUES ('X');");
        connection.CreateAggregate("test", (string? _) => throw new SqliteException("Test", 200));

        var ex = Assert.Throws<SqliteException>(() => connection.ExecuteScalar<string>("SELECT test() FROM dual;"));

        Assert.Equal(Resources.SqliteNativeError(200, "Test"), ex.Message);
    }

    [Fact]
    public void CreateAggregate_works_when_null()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        connection.ExecuteNonQuery("CREATE TABLE dual (dummy); INSERT INTO dual (dummy) VALUES ('X');");
        connection.CreateAggregate("test", (string? _) => "A");
        connection.CreateAggregate("test", default(Func<string?, string>));

        var ex = Assert.Throws<SqliteException>(() => connection.ExecuteScalar<long>("SELECT test() FROM dual;"));

        Assert.Equal(Resources.SqliteNativeError(SQLITE_ERROR, "no such function: test"), ex.Message);
    }

    [Fact]
    public void BeginTransaction_throws_when_closed()
    {
        var connection = new SqliteConnection();

        var ex = Assert.Throws<InvalidOperationException>(connection.BeginTransaction);

        Assert.Equal(Resources.CallRequiresOpenConnection("BeginTransaction"), ex.Message);
    }

    [Fact]
    public void BeginTransaction_throws_when_parallel_transaction()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();

        using (connection.BeginTransaction())
        {
            var ex = Assert.Throws<InvalidOperationException>(connection.BeginTransaction);

            Assert.Equal(Resources.ParallelTransactionsNotSupported, ex.Message);
        }
    }

    [Fact]
    public void BeginTransaction_works()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();

        using var transaction = connection.BeginTransaction(IsolationLevel.Serializable);
        Assert.NotNull(transaction);
        Assert.Equal(connection, transaction.Connection);
        Assert.Equal(IsolationLevel.Serializable, transaction.IsolationLevel);
    }

    [Fact]
    public void ChangeDatabase_not_supported()
    {
        using var connection = new SqliteConnection();
        Assert.Throws<NotSupportedException>(() => connection.ChangeDatabase("new"));
    }

    [Fact]
    public void Mars_works()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();

        var command1 = connection.CreateCommand();
        command1.CommandText = "SELECT '1A' UNION SELECT '1B';";

        using var reader1 = command1.ExecuteReader();
        reader1.Read();
        Assert.Equal("1A", reader1.GetString(0));

        var command2 = connection.CreateCommand();
        command2.CommandText = "SELECT '2A' UNION SELECT '2B';";

        using var reader2 = command2.ExecuteReader();
        reader2.Read();
        Assert.Equal("2A", reader2.GetString(0));

        reader1.Read();
        Assert.Equal("1B", reader1.GetString(0));

        reader2.Read();
        Assert.Equal("2B", reader2.GetString(0));
    }

    [Fact]
    public void EnableExtensions_works()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();

        var loadExtensionOmitted = connection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM pragma_compile_options WHERE compile_options = 'OMIT_LOAD_EXTENSION';");
        if (loadExtensionOmitted != 0L)
        {
            return;
        }

        var sql = "SELECT load_extension('unknown');";

        var ex = Assert.Throws<SqliteException>(() => connection.ExecuteNonQuery(sql));
        var originalError = ex.Message;

        connection.EnableExtensions();

        ex = Assert.Throws<SqliteException>(() => connection.ExecuteNonQuery(sql));
        var enabledError = ex.Message;

        connection.EnableExtensions(enable: false);

        ex = Assert.Throws<SqliteException>(() => connection.ExecuteNonQuery(sql));
        var disabledError = ex.Message;

        Assert.NotEqual(originalError, enabledError);
        Assert.Equal(originalError, disabledError);
    }

    [Fact]
    public void EnableExtensions_works_when_closed()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();

        var loadExtensionOmitted = connection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM pragma_compile_options WHERE compile_options = 'OMIT_LOAD_EXTENSION';");
        if (loadExtensionOmitted != 0L)
        {
            return;
        }

        var sql = "SELECT load_extension('unknown');";

        var ex = Assert.Throws<SqliteException>(() => connection.ExecuteNonQuery(sql));
        var originalError = ex.Message;

        connection.Close();
        connection.EnableExtensions();
        connection.Open();

        ex = Assert.Throws<SqliteException>(() => connection.ExecuteNonQuery(sql));
        var enabledError = ex.Message;

        Assert.NotEqual(originalError, enabledError);
    }

    [Fact]
    public void LoadExtension_works()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();

        var loadExtensionOmitted = connection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM pragma_compile_options WHERE compile_options = 'OMIT_LOAD_EXTENSION';");
        if (loadExtensionOmitted != 0L)
        {
            return;
        }

        connection.Close();
        connection.EnableExtensions(false);
        connection.Open();

        var ex = Assert.Throws<SqliteException>(() => connection.ExecuteNonQuery("SELECT load_extension('unknown');"));
        var extensionsDisabledError = ex.Message;

        ex = Assert.Throws<SqliteException>(() => connection.LoadExtension("unknown"));

        Assert.NotEqual(extensionsDisabledError, ex.Message);
    }

    [Fact]
    public void LoadExtension_works_when_closed()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();

        var loadExtensionOmitted = connection.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM pragma_compile_options WHERE compile_options = 'OMIT_LOAD_EXTENSION';");
        if (loadExtensionOmitted != 0L)
        {
            return;
        }

        connection.Close();
        connection.EnableExtensions(false);
        connection.Open();

        var ex = Assert.Throws<SqliteException>(() => connection.ExecuteNonQuery("SELECT load_extension('unknown');"));
        var extensionsDisabledError = ex.Message;

        connection.Close();

        connection.LoadExtension("unknown");

        ex = Assert.Throws<SqliteException>(connection.Open);

        Assert.NotEqual(extensionsDisabledError, ex.Message);
    }

    [Fact]
    public void DbProviderFactory_works()
    {
        var connection = new SqliteConnection();

        var result = DbProviderFactories.GetFactory(connection);

        Assert.Same(SqliteFactory.Instance, result);
    }

    [Fact]
    public void GetSchema_implements_common_ado_net_schema_collections()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");

        var dataTable = connection.GetSchema();

        Assert.Equal(DbMetaDataCollectionNames.MetaDataCollections, dataTable.TableName);
        Assert.Collection(
            dataTable.Columns.Cast<DataColumn>(),
            c => Assert.Equal(DbMetaDataColumnNames.CollectionName, c.ColumnName),
            c => Assert.Equal(DbMetaDataColumnNames.NumberOfRestrictions, c.ColumnName),
            c => Assert.Equal(DbMetaDataColumnNames.NumberOfIdentifierParts, c.ColumnName));
        Assert.Collection(
            dataTable.Rows.Cast<DataRow>().Select(r => r.ItemArray),
            r => Assert.Equal([DbMetaDataCollectionNames.DataSourceInformation, 0, 0], r),
            r => Assert.Equal([DbMetaDataCollectionNames.DataTypes, 0, 0], r),
            r => Assert.Equal([DbMetaDataCollectionNames.MetaDataCollections, 0, 0], r),
            r => Assert.Equal([DbMetaDataCollectionNames.ReservedWords, 0, 0], r),
            r => Assert.Equal([DbMetaDataCollectionNames.Restrictions, 0, 0], r),
            r => Assert.Equal(["Tables", 0, 2], r),
            r => Assert.Equal(["Columns", 0, 3], r),
            r => Assert.Equal(["Indexes", 0, 3], r));
    }

    [Fact]
    public void GetSchema_works_when_no_args()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");

        var dataTable = connection.GetSchema();

        Assert.Equal(DbMetaDataCollectionNames.MetaDataCollections, dataTable.TableName);
    }

    [Fact]
    public void GetSchema_DataSourceInformation_works()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");

        var dataTable = connection.GetSchema(DbMetaDataCollectionNames.DataSourceInformation);

        var row = Assert.Single(dataTable.Rows.Cast<DataRow>());
        Assert.Equal("SQLite", row[DbMetaDataColumnNames.DataSourceProductName]);
        Assert.Equal(2, row[DbMetaDataColumnNames.GroupByBehavior]);
        Assert.Equal("@{0}", row[DbMetaDataColumnNames.ParameterMarkerFormat]);
        Assert.Equal(@"(\?[0-9]+|\?|[@:$][\p{L}\p{N}_\x80-\uFFFF][\p{L}\p{N}_$\x80-\uFFFF]*(?:::[\p{L}\p{N}_$\x80-\uFFFF]*)*(?:\([^\s]*\))?)", row[DbMetaDataColumnNames.ParameterMarkerPattern]);
        Assert.Equal(DBNull.Value, row[DbMetaDataColumnNames.ParameterNameMaxLength]);
        Assert.Matches((string)row[DbMetaDataColumnNames.IdentifierPattern], "table$name");
        Assert.Matches((string)row[DbMetaDataColumnNames.IdentifierPattern], "テーブル");
        Assert.Matches((string)row[DbMetaDataColumnNames.ParameterMarkerPattern], "@value");
        Assert.Matches((string)row[DbMetaDataColumnNames.ParameterMarkerPattern], "@значение");
        Assert.Matches((string)row[DbMetaDataColumnNames.ParameterMarkerPattern], "?1");
        Assert.Matches((string)row[DbMetaDataColumnNames.ParameterMarkerPattern], "$value::suffix(text)");
        Assert.Matches((string)row[DbMetaDataColumnNames.ParameterNamePattern], "value::suffix(text)");
        Assert.DoesNotMatch((string)row[DbMetaDataColumnNames.ParameterMarkerPattern], "value");
        Assert.Equal(
            new Version(connection.ServerVersion) >= new Version(3, 39) ? 15 : 3,
            row[DbMetaDataColumnNames.SupportedJoinOperators]);
        Assert.Matches((string)row[DbMetaDataColumnNames.QuotedIdentifierPattern], "name");
        Assert.DoesNotMatch((string)row[DbMetaDataColumnNames.QuotedIdentifierPattern], "\"name\"");
        var version = new Version(connection.ServerVersion);
        Assert.Equal(SqliteConnection.GetNormalizedVersion(version), row[DbMetaDataColumnNames.DataSourceProductVersionNormalized]);
        Assert.Equal("name''with", Regex.Match("name''with", (string)row[DbMetaDataColumnNames.QuotedIdentifierPattern]).Groups[1].Value);
        Assert.Equal("value''with", Regex.Match("'value''with'", (string)row[DbMetaDataColumnNames.StringLiteralPattern]).Groups[1].Value);
    }

    [Theory]
    [InlineData("3.38.0", 3)]
    [InlineData("3.39.0", 15)]
    public void GetSchema_supported_join_operators_are_version_specific(string version, int expected)
        => Assert.Equal((SupportedJoinOperators)expected, SqliteConnection.GetSupportedJoinOperators(new Version(version)));

    [Theory]
    [InlineData("3.8.7", "03.008.0007.0000")]
    [InlineData("3.8.7.1", "03.008.0007.0001")]
    public void GetSchema_normalized_version_preserves_revision(string version, string expected)
        => Assert.Equal(expected, SqliteConnection.GetNormalizedVersion(new Version(version)));

    [Theory]
    [InlineData("3.36.0", false)]
    [InlineData("3.37.0", true)]
    public void GetSchema_table_list_support_is_version_specific(string version, bool expected)
        => Assert.Equal(expected, SqliteConnection.IsTableListSupported(new Version(version)));

    [Theory]
    [InlineData("3.25.0", false)]
    [InlineData("3.26.0", true)]
    public void GetSchema_table_xinfo_support_is_version_specific(string version, bool expected)
        => Assert.Equal(expected, SqliteConnection.IsTableXInfoSupported(new Version(version)));

    [Theory]
    [InlineData("SQLite Error 1: 'no such table: missing'", true)]
    [InlineData("SQLite Error 1: 'no such module: missing'", true)]
    [InlineData("SQLite Error 5: 'database is locked'", false)]
    [InlineData("SQLite Error 1: 'near WHERE: syntax error'", false)]
    public void GetSchema_unavailable_schema_object_exception_filter_is_narrow(string message, bool expected)
        => Assert.Equal(
            expected,
            SqliteConnection.IsUnavailableSchemaObjectException(
                new SqliteException(message, message.Contains("Error 5") ? SQLITE_BUSY : SQLITE_ERROR)));

    [Fact]
    public void GetSchema_DataSourceInformation_marker_can_be_consumed()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();

        var info = Assert.Single(connection.GetSchema(DbMetaDataCollectionNames.DataSourceInformation).Rows.Cast<DataRow>());
        var marker = string.Format((string)info[DbMetaDataColumnNames.ParameterMarkerFormat], "value");

        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {marker}";
        command.Parameters.Add(new SqliteParameter("value", "from-schema"));

        Assert.Equal("from-schema", command.ExecuteScalar());
    }

    [Fact]
    public void GetSchema_DataSourceInformation_supports_parameter_names_longer_than_thirty_characters()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();

        const string parameterName = "parameter_name_longer_than_thirty";
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT @" + parameterName;
        command.Parameters.Add(new SqliteParameter(parameterName, "from-schema"));

        Assert.Equal("from-schema", command.ExecuteScalar());
    }

    [Fact]
    public void GetSchema_DataTypes_works()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");

        var dataTable = connection.GetSchema(DbMetaDataCollectionNames.DataTypes);

        Assert.Equal(
            [
                DbMetaDataColumnNames.TypeName,
                DbMetaDataColumnNames.ProviderDbType,
                DbMetaDataColumnNames.DataType,
                DbMetaDataColumnNames.ColumnSize,
                DbMetaDataColumnNames.CreateFormat,
                DbMetaDataColumnNames.CreateParameters,
                DbMetaDataColumnNames.IsAutoIncrementable,
                DbMetaDataColumnNames.IsBestMatch,
                DbMetaDataColumnNames.IsCaseSensitive,
                DbMetaDataColumnNames.IsConcurrencyType,
                DbMetaDataColumnNames.IsFixedLength,
                DbMetaDataColumnNames.IsFixedPrecisionScale,
                DbMetaDataColumnNames.IsLiteralSupported,
                DbMetaDataColumnNames.IsLong,
                DbMetaDataColumnNames.IsNullable,
                DbMetaDataColumnNames.IsSearchable,
                DbMetaDataColumnNames.IsSearchableWithLike,
                DbMetaDataColumnNames.IsUnsigned,
                DbMetaDataColumnNames.LiteralPrefix,
                DbMetaDataColumnNames.LiteralSuffix,
                DbMetaDataColumnNames.MaximumScale,
                DbMetaDataColumnNames.MinimumScale
            ],
            dataTable.Columns.Cast<DataColumn>().Select(c => c.ColumnName));
        Assert.Equal(["INTEGER", "REAL", "TEXT", "BLOB"], dataTable.Rows.Cast<DataRow>().Select(r => r[DbMetaDataColumnNames.TypeName]));
        Assert.Equal(
            [SqliteType.Integer, SqliteType.Real, SqliteType.Text, SqliteType.Blob],
            dataTable.Rows.Cast<DataRow>().Select(r => (SqliteType)r.Field<int>(DbMetaDataColumnNames.ProviderDbType)));
        Assert.False((bool)dataTable.Rows.Cast<DataRow>().Single(r => (string)r[DbMetaDataColumnNames.TypeName] == "INTEGER")[DbMetaDataColumnNames.IsFixedLength]);
        Assert.False((bool)dataTable.Rows.Cast<DataRow>().Single(r => (string)r[DbMetaDataColumnNames.TypeName] == "REAL")[DbMetaDataColumnNames.IsFixedLength]);
        Assert.Equal(DBNull.Value, dataTable.Rows.Cast<DataRow>().Single(r => (string)r[DbMetaDataColumnNames.TypeName] == "TEXT")[DbMetaDataColumnNames.IsUnsigned]);
        Assert.Equal(DBNull.Value, dataTable.Rows.Cast<DataRow>().Single(r => (string)r[DbMetaDataColumnNames.TypeName] == "BLOB")[DbMetaDataColumnNames.IsUnsigned]);
        Assert.Equal(typeof(string), dataTable.Columns.Cast<DataColumn>().Single(c => c.ColumnName == DbMetaDataColumnNames.DataType).DataType);
        Assert.Equal(typeof(string).FullName, dataTable.Rows[2][DbMetaDataColumnNames.DataType]);
    }

    [Fact]
    public void GetSchema_Restrictions_works()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");

        var dataTable = connection.GetSchema(DbMetaDataCollectionNames.Restrictions);

        Assert.Empty(dataTable.Rows);
        Assert.Equal(["CollectionName", "RestrictionName", "RestrictionDefault", "RestrictionNumber"], dataTable.Columns.Cast<DataColumn>().Select(c => c.ColumnName));
        Assert.Equal(typeof(int), dataTable.Columns.Cast<DataColumn>().Single(c => c.ColumnName == "RestrictionNumber").DataType);
    }

    [Fact]
    public void GetSchema_pragma_collections_work()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        connection.ExecuteNonQuery("CREATE TABLE blogs (id INTEGER PRIMARY KEY, title TEXT NOT NULL); CREATE TABLE legacy (id TEXT PRIMARY KEY); CREATE TABLE composite (id INTEGER, part INTEGER, PRIMARY KEY (id, part)); CREATE VIEW blog_view AS SELECT title FROM blogs; CREATE INDEX ix_blogs_title ON blogs(title);");

        var tables = connection.GetSchema("Tables");
        var columns = connection.GetSchema("Columns");
        var indexes = connection.GetSchema("Indexes");

        Assert.Contains(tables.Rows.Cast<DataRow>(), r => (string)r["TABLE_NAME"] == "blogs");
        Assert.Equal("BASE TABLE", tables.Rows.Cast<DataRow>().Single(r => (string)r["TABLE_NAME"] == "blogs")["TABLE_TYPE"]);
        Assert.Equal("VIEW", tables.Rows.Cast<DataRow>().Single(r => (string)r["TABLE_NAME"] == "blog_view")["TABLE_TYPE"]);
        var titleColumn = Assert.Single(columns.Rows.Cast<DataRow>(), r => (string)r["TABLE_NAME"] == "blogs" && (string)r["COLUMN_NAME"] == "title");
        Assert.Equal("main", titleColumn["TABLE_SCHEMA"]);
        Assert.Equal("TEXT", titleColumn["DATA_TYPE"]);
        Assert.Equal("NO", titleColumn["IS_NULLABLE"]);
        Assert.Equal(1, titleColumn["ORDINAL_POSITION"]);
        Assert.Equal("NO", columns.Rows.Cast<DataRow>().Single(r => (string)r["TABLE_NAME"] == "blogs" && (string)r["COLUMN_NAME"] == "id")["IS_NULLABLE"]);
        Assert.Equal("YES", columns.Rows.Cast<DataRow>().Single(r => (string)r["TABLE_NAME"] == "legacy" && (string)r["COLUMN_NAME"] == "id")["IS_NULLABLE"]);
        Assert.Equal("YES", columns.Rows.Cast<DataRow>().Single(r => (string)r["TABLE_NAME"] == "composite" && (string)r["COLUMN_NAME"] == "id")["IS_NULLABLE"]);
        Assert.Contains(indexes.Rows.Cast<DataRow>(), r => (string)r["INDEX_NAME"] == "ix_blogs_title");
    }

    [Fact]
    public void GetSchema_pragma_columns_include_generated_columns()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        connection.ExecuteNonQuery("CREATE TABLE generated (value TEXT, virtual_value TEXT AS (upper(value)) VIRTUAL, stored_value TEXT AS (lower(value)) STORED);");

        var columns = connection.GetSchema("Columns").Rows.Cast<DataRow>()
            .Where(r => (string)r["TABLE_NAME"] == "generated")
            .ToList();

        Assert.Equal(["value", "virtual_value", "stored_value"], columns.Select(r => (string)r["COLUMN_NAME"]));
        Assert.Equal([0, 1, 2], columns.Select(r => (int)r["ORDINAL_POSITION"]));
    }

    [Fact]
    public void GetSchema_pragma_collections_include_attached_databases()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        connection.ExecuteNonQuery("ATTACH DATABASE ':memory:' AS attached; CREATE TABLE items (main_id INTEGER); CREATE INDEX ix_main_items_id ON items(main_id); CREATE TABLE attached.items (attached_id INTEGER PRIMARY KEY); CREATE INDEX attached.ix_items_id ON items(attached_id);");

        var tables = connection.GetSchema("Tables");
        var columns = connection.GetSchema("Columns");
        var indexes = connection.GetSchema("Indexes");

        Assert.Contains(tables.Rows.Cast<DataRow>(), r => (string)r["TABLE_SCHEMA"] == "attached" && (string)r["TABLE_NAME"] == "items");
        Assert.Contains(columns.Rows.Cast<DataRow>(), r => (string)r["TABLE_SCHEMA"] == "attached" && (string)r["TABLE_NAME"] == "items");
        Assert.Contains(indexes.Rows.Cast<DataRow>(), r => (string)r["TABLE_SCHEMA"] == "attached" && (string)r["INDEX_NAME"] == "ix_items_id");
        Assert.Contains(columns.Rows.Cast<DataRow>(), r => (string)r["TABLE_SCHEMA"] == "attached" && (string)r["COLUMN_NAME"] == "attached_id");
        Assert.DoesNotContain(columns.Rows.Cast<DataRow>(), r => (string)r["TABLE_SCHEMA"] == "attached" && (string)r["COLUMN_NAME"] == "main_id");
        Assert.DoesNotContain(indexes.Rows.Cast<DataRow>(), r => (string)r["TABLE_SCHEMA"] == "attached" && (string)r["INDEX_NAME"] == "ix_main_items_id");
    }

    [Fact]
    public void GetSchema_pragma_collections_exclude_internal_tables()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        connection.ExecuteNonQuery("CREATE TABLE sequence_test (id INTEGER PRIMARY KEY AUTOINCREMENT); CREATE TABLE sqliteaudit (id INTEGER); CREATE INDEX sqliteaudit_ix ON sqliteaudit(id); ANALYZE;");

        Assert.Contains(connection.GetSchema("Tables").Rows.Cast<DataRow>(), r => (string)r["TABLE_NAME"] == "sqliteaudit");
        Assert.Contains(connection.GetSchema("Columns").Rows.Cast<DataRow>(), r => (string)r["TABLE_NAME"] == "sqliteaudit");
        Assert.Contains(connection.GetSchema("Indexes").Rows.Cast<DataRow>(), r => (string)r["INDEX_NAME"] == "sqliteaudit_ix");

        foreach (var collection in new[] { "Tables", "Columns", "Indexes" })
        {
            Assert.DoesNotContain(connection.GetSchema(collection).Rows.Cast<DataRow>(), r =>
                r.Table.Columns.Contains("TABLE_NAME") && ((string)r["TABLE_NAME"]).StartsWith("sqlite_", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void GetSchema_pragma_columns_ignore_broken_views()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        connection.ExecuteNonQuery("CREATE TABLE good_table (id INTEGER); CREATE VIEW broken_view AS SELECT missing FROM missing_table;");

        var columns = connection.GetSchema("Columns");

        Assert.Contains(columns.Rows.Cast<DataRow>(), r => (string)r["TABLE_NAME"] == "good_table" && (string)r["COLUMN_NAME"] == "id");
    }

    [Fact]
    public void GetSchema_pragma_columns_ignore_views_with_missing_columns()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        connection.ExecuteNonQuery("CREATE TABLE good_table (id INTEGER); CREATE VIEW broken_view AS SELECT missing FROM good_table;");

        var columns = connection.GetSchema("Columns");

        Assert.Contains(columns.Rows.Cast<DataRow>(), r => (string)r["TABLE_NAME"] == "good_table" && (string)r["COLUMN_NAME"] == "id");
    }

    [Fact]
    public void GetSchema_pragma_collections_include_virtual_tables_without_shadow_tables()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        connection.ExecuteNonQuery("CREATE VIRTUAL TABLE docs USING fts5(body);");

        var tables = connection.GetSchema("Tables");
        var columns = connection.GetSchema("Columns");
        var indexes = connection.GetSchema("Indexes");

        Assert.Contains(tables.Rows.Cast<DataRow>(), r => (string)r["TABLE_NAME"] == "docs");
        Assert.Contains(columns.Rows.Cast<DataRow>(), r => (string)r["TABLE_NAME"] == "docs" && (string)r["COLUMN_NAME"] == "body");
        Assert.DoesNotContain(columns.Rows.Cast<DataRow>(), r => (string)r["TABLE_NAME"] == "docs" && (string)r["COLUMN_NAME"] == "rank");
        Assert.DoesNotContain(tables.Rows.Cast<DataRow>(), r => ((string)r["TABLE_NAME"]).StartsWith("docs_", StringComparison.Ordinal));
        Assert.DoesNotContain(columns.Rows.Cast<DataRow>(), r => ((string)r["TABLE_NAME"]).StartsWith("docs_", StringComparison.Ordinal));
        Assert.DoesNotContain(indexes.Rows.Cast<DataRow>(), r => ((string)r["TABLE_NAME"]).StartsWith("docs_", StringComparison.Ordinal));
    }

    [Fact]
    public void GetSchema_pragma_collections_are_empty_for_empty_database()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();

        Assert.Empty(connection.GetSchema("Tables").Rows);
        Assert.Empty(connection.GetSchema("Columns").Rows);
        Assert.Empty(connection.GetSchema("Indexes").Rows);
    }

    [Theory]
    [InlineData("datasourceinformation")]
    [InlineData("datatypes")]
    [InlineData("restrictions")]
    [InlineData("tables")]
    [InlineData("columns")]
    [InlineData("indexes")]
    public void GetSchema_ignores_case_for_supported_collections(string collectionName)
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        if (collectionName is "tables" or "columns" or "indexes")
        {
            connection.Open();
        }

        Assert.NotNull(connection.GetSchema(collectionName));
    }

    [Theory, InlineData(null), InlineData(""), InlineData(" "), InlineData("Unknown")]
    public void GetSchema_throws_when_unknown_collection(string? collectionName)
    {
        using var connection = new SqliteConnection("Data Source=:memory:");

        var ex = Assert.Throws<ArgumentException>(() => connection.GetSchema(collectionName!));

        Assert.Equal(Resources.UnknownCollection(collectionName), ex.Message);
    }

    [Fact]
    public void GetSchema_ignores_case()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");

        var dataTable = connection.GetSchema(DbMetaDataCollectionNames.MetaDataCollections.ToUpper());

        Assert.Equal(DbMetaDataCollectionNames.MetaDataCollections, dataTable.TableName);
    }

    [Theory, InlineData(nameof(DbMetaDataCollectionNames.MetaDataCollections), 0),
     InlineData(nameof(DbMetaDataCollectionNames.ReservedWords), 0),
     InlineData(nameof(DbMetaDataCollectionNames.DataSourceInformation), 0),
     InlineData(nameof(DbMetaDataCollectionNames.DataTypes), 0),
     InlineData(nameof(DbMetaDataCollectionNames.Restrictions), 0),
     InlineData("Tables", 0),
     InlineData("Columns", 0),
     InlineData("Indexes", 0)]
    public void GetSchema_throws_when_restrictions_are_not_supported(string collectionName, int maxRestrictions)
    {
        using var connection = new SqliteConnection("Data Source=:memory:");

        var ex = Assert.Throws<ArgumentException>(() => connection.GetSchema(
            collectionName,
            Enumerable.Repeat<string?>(null, maxRestrictions + 1).ToArray()));

        Assert.Equal(Resources.TooManyRestrictions(collectionName), ex.Message);
    }

    [Fact]
    public void GetSchema_allows_null()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");

        var dataTable = connection.GetSchema(DbMetaDataCollectionNames.MetaDataCollections, null!);

        Assert.Equal(DbMetaDataCollectionNames.MetaDataCollections, dataTable.TableName);
    }

    [Fact]
    public void GetSchema_ReservedWords_works()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        if (new Version(connection.ServerVersion) < new Version(3, 24, 0))
        {
            // Skip. Native functions not available
            return;
        }

        var dataTable = connection.GetSchema(DbMetaDataCollectionNames.ReservedWords);

        Assert.Equal(DbMetaDataCollectionNames.ReservedWords, dataTable.TableName);
        Assert.Single(dataTable.Columns);
        Assert.Contains(
            dataTable.Rows.Cast<DataRow>(),
            r => (string)r[DbMetaDataColumnNames.ReservedWord] == "SELECT");
    }

    [Fact]
    public void Open_releases_handle_when_constructor_fails()
    {
        var dbPath = Path.GetTempFileName();

        // Create a file with invalid database content.
        File.WriteAllText(dbPath, "this is not a database file but should still open with sqlite3_open_v2");

        // Use password to trigger the encryption path in SqliteConnectionInternal ctor.
        // This should fail during password verification when trying to decrypt the invalid file.
        var connectionString = $"Data Source={dbPath};Password=test;Mode=ReadOnly;Pooling=False";

        using (var connection = new SqliteConnection(connectionString))
        {
#if E_SQLITE3 || WINSQLITE3
            var ex = Assert.Throws<InvalidOperationException>(connection.Open);
            Assert.Equal(Resources.EncryptionNotSupported(GetNativeLibraryName()), ex.Message);
            Assert.Equal(ConnectionState.Closed, connection.State);
#elif SQLITE3MC
            var ex = Assert.Throws<SqliteException>(connection.Open);
            Assert.Equal(SQLITE_NOTADB, ex.SqliteErrorCode);
            Assert.Equal(ConnectionState.Closed, connection.State);
#else
            // No code path in SqliteConnectionInternal ctor that would trigger exception
            // and leave the handle open.
#endif
        }

        if (Environment.OSVersion.Platform == PlatformID.Win32NT)
        {
            // On Windows, this will fail if there's a file handle leak.
            File.Delete(dbPath);
        }
        else
        {
            // On Unix-like systems, we can still delete the file but cannot 
            // reliably detect handle leaks this way.
            File.Delete(dbPath);
        }
    }
}
