// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System;
using System.Data;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite.Properties;
using Xunit;
using static SQLitePCL.raw;

namespace Microsoft.Data.Sqlite;

public class SqliteCommandTest
{
    private const string InfiniteQuery = "WITH RECURSIVE c(x) AS (SELECT 1 UNION ALL SELECT x + 1 FROM c) SELECT count(*) FROM c;";

    [Theory, InlineData(true), InlineData(false)]
    public async Task Correct_error_code_is_returned_when_parameter_is_too_long(bool async) // Issue #27597
    {
        using var connection = new SqliteConnection("Data Source=:memory:");

        if (async)
        {
            await connection.OpenAsync();
        }
        else
        {
            connection.Open();
        }

        using var command = connection.CreateCommand();
        command.CommandText = """
CREATE TABLE "Products" (
          "Id" INTEGER NOT NULL CONSTRAINT "PK_Products" PRIMARY KEY AUTOINCREMENT,
          "Name" TEXT NOT NULL
      );
""";
        _ = async ? await command.ExecuteNonQueryAsync() : command.ExecuteNonQuery();

        sqlite3_limit(connection.Handle!, 0, 10);

        command.CommandText = @"INSERT INTO ""Products"" (""Name"")  VALUES (@p0);";
        command.Parameters.Add("@p0", SqliteType.Text);
        command.Parameters[0].Value = new string('A', 15);

        try
        {
            _ = async ? await command.ExecuteReaderAsync() : command.ExecuteReader();
        }
        catch (SqliteException ex)
        {
            Assert.Equal(18, ex.SqliteErrorCode);
        }
        finally
        {
            if (async)
            {
                await connection.CloseAsync();
            }
            else
            {
                connection.Close();
            }
        }
    }

    [Fact]
    public void Ctor_sets_values()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();

        using var transaction = connection.BeginTransaction();
        var command = new SqliteCommand("SELECT 1;", connection, transaction);

        Assert.Equal("SELECT 1;", command.CommandText);
        Assert.Same(connection, command.Connection);
        Assert.Same(transaction, command.Transaction);
    }

    [Fact]
    public void CommandText_defaults_to_empty()
    {
        var command = new SqliteCommand();

        Assert.Empty(command.CommandText);
    }

    [Fact]
    public void CommandText_coalesces_to_empty()
    {
        var command = new SqliteCommand { CommandText = null };

        Assert.NotNull(command.CommandText);
        Assert.Empty(command.CommandText);
    }

    [Fact]
    public void CommandText_throws_when_set_when_open_reader()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();

        var command = connection.CreateCommand();
        command.CommandText = "SELECT 1;";

        using var reader = command.ExecuteReader();
        reader.Read();

        var ex = Assert.Throws<InvalidOperationException>(() => command.CommandText = "SELECT 2;");

        Assert.Equal(Resources.SetRequiresNoOpenReader("CommandText"), ex.Message);
    }

    [Fact]
    public void CommandTimeout_works()
    {
        var command = new SqliteCommand
        {
            Connection = new SqliteConnection("Command Timeout=1") { DefaultTimeout = 2 },
            CommandTimeout = 3
        };

        Assert.Equal(3, command.CommandTimeout);
    }

    [Fact]
    public void CommandTimeout_defaults_to_connection()
    {
        var command = new SqliteCommand { Connection = new SqliteConnection("Default Timeout=1") { DefaultTimeout = 2 } };

        Assert.Equal(2, command.CommandTimeout);
    }

    [Fact]
    public void CommandTimeout_defaults_to_connection_string()
    {
        var command = new SqliteCommand { Connection = new SqliteConnection("Default Timeout=1") };

        Assert.Equal(1, command.CommandTimeout);
    }

    [Fact]
    public void CommandTimeout_throws_when_negative()
    {
        var command = new SqliteCommand();

        Assert.Throws<ArgumentOutOfRangeException>(() => command.CommandTimeout = -1);
        Assert.Equal(30, command.CommandTimeout);
    }

    [Fact]
    public void CommandTimeout_defaults_to_30()
    {
        var command = new SqliteCommand();

        Assert.Equal(30, command.CommandTimeout);
    }

    [Fact]
    public void Connection_can_be_unset()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();

        var command = connection.CreateCommand();
        command.CommandText = "SELECT 1;";
        command.Prepare();

        command.Connection = null;
        Assert.Null(command.Connection);
    }

    [Fact]
    public void Connection_throws_when_set_when_open_reader()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();

        var command = connection.CreateCommand();
        command.CommandText = "SELECT 1;";

        using var reader = command.ExecuteReader();
        reader.Read();

        var ex = Assert.Throws<InvalidOperationException>(() => command.Connection = new SqliteConnection());

        Assert.Equal(Resources.SetRequiresNoOpenReader("Connection"), ex.Message);
    }

    [Fact]
    public void CommandType_text_by_default()
        => Assert.Equal(CommandType.Text, new SqliteCommand().CommandType);

    [Theory, InlineData(CommandType.StoredProcedure), InlineData(CommandType.TableDirect)]
    public void CommandType_validates_value(CommandType commandType)
    {
        var ex = Assert.Throws<ArgumentException>(() => new SqliteCommand().CommandType = commandType);

        Assert.Equal(Resources.InvalidCommandType(commandType), ex.Message);
    }

    [Fact]
    public void Parameters_works()
    {
        var command = new SqliteCommand();

        var result = command.Parameters;

        Assert.NotNull(result);
        Assert.Same(result, command.Parameters);
    }

    [Fact]
    public void CreateParameter_works()
        => Assert.NotNull(new SqliteCommand().CreateParameter());

    [Fact]
    public void Prepare_throws_when_no_connection()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => new SqliteCommand().Prepare());

        Assert.Equal(Resources.CallRequiresOpenConnection("Prepare"), ex.Message);
    }

    [Fact]
    public void Prepare_throws_when_connection_closed()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        var ex = Assert.Throws<InvalidOperationException>(() => connection.CreateCommand().Prepare());

        Assert.Equal(Resources.CallRequiresOpenConnection("Prepare"), ex.Message);
    }

    [Fact]
    public void Prepare_works_when_no_command_text()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();

        connection.CreateCommand().Prepare();
    }

    [Fact]
    public void Prepare_throws_when_command_text_contains_dependent_commands()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var command = connection.CreateCommand();
        command.CommandText = "CREATE TABLE Data (Value); SELECT * FROM Data;";
        var ex = Assert.Throws<SqliteException>(command.Prepare);

        Assert.Equal(Resources.SqliteNativeError(SQLITE_ERROR, "no such table: Data"), ex.Message);
    }

    [Fact]
    private void Multiple_command_executes_works()
    {
        const int INSERTS = 3;

        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        connection.ExecuteNonQuery("CREATE TABLE Data (ID integer PRIMARY KEY, Value integer);");

        using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO Data (Value) VALUES (@value);";
        var valueParam = command.Parameters.AddWithValue("@value", -1);

        Assert.Equal(1, command.ExecuteNonQuery());

        for (var i = 0; i < INSERTS; i++)
        {
            valueParam.Value = i;
            Assert.Equal(1, command.ExecuteNonQuery());
        }

        Assert.Equal(1, command.ExecuteNonQuery());

        command.CommandText = "SELECT Value FROM Data ORDER BY ID";
        using var reader = command.ExecuteReader();
        Assert.True(reader.Read());
        Assert.Equal(-1, reader.GetInt32(0));

        for (var i = 0; i < INSERTS; i++)
        {
            Assert.True(reader.Read());
            Assert.Equal(i, reader.GetInt32(0));
        }

        Assert.True(reader.Read());
        Assert.Equal(INSERTS - 1, reader.GetInt32(0));
    }

    [Fact]
    public void ExecuteReader_throws_when_no_connection()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => new SqliteCommand().ExecuteReader());

        Assert.Equal(Resources.CallRequiresOpenConnection("ExecuteReader"), ex.Message);
    }

    [Fact]
    public void ExecuteReader_throws_when_connection_closed()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        var ex = Assert.Throws<InvalidOperationException>(() => connection.CreateCommand().ExecuteReader());

        Assert.Equal(Resources.CallRequiresOpenConnection("ExecuteReader"), ex.Message);
    }

    [Fact]
    public void ExecuteReader_works_when_no_command_text()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();

        using var reader = connection.CreateCommand().ExecuteReader();

        Assert.False(reader.HasRows);
        Assert.Equal(-1, reader.RecordsAffected);
    }

    [Fact]
    public void ExecuteReader_throws_on_error()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        var command = connection.CreateCommand();
        command.CommandText = "INVALID";
        connection.Open();

        var ex = Assert.Throws<SqliteException>(command.ExecuteReader);

        Assert.Equal(SQLITE_ERROR, ex.SqliteErrorCode);
    }

    [Fact]
    public void ExecuteScalar_throws_when_no_connection()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => new SqliteCommand().ExecuteScalar());

        Assert.Equal(Resources.CallRequiresOpenConnection("ExecuteScalar"), ex.Message);
    }

    [Fact]
    public void ExecuteScalar_throws_when_connection_closed()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        var ex = Assert.Throws<InvalidOperationException>(() => connection.CreateCommand().ExecuteScalar());

        Assert.Equal(Resources.CallRequiresOpenConnection("ExecuteScalar"), ex.Message);
    }

    [Fact]
    public void ExecuteReader_throws_when_transaction_required()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        var command = connection.CreateCommand();
        command.CommandText = "SELECT 1;";
        connection.Open();

        using (connection.BeginTransaction())
        {
            var ex = Assert.Throws<InvalidOperationException>(command.ExecuteReader);

            Assert.Equal(Resources.TransactionRequired, ex.Message);
        }
    }

    [Fact]
    public void ExecuteScalar_throws_when_no_command_text()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();

        var result = connection.CreateCommand().ExecuteScalar();

        Assert.Null(result);
    }

    [Fact]
    public void ExecuteScalar_processes_dependent_commands()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var command = connection.CreateCommand();
        command.CommandText = "CREATE TABLE Data (Value); SELECT * FROM Data;";

        Assert.Null(command.ExecuteScalar());
    }

    [Fact]
    public void ExecuteScalar_returns_null_when_empty()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        var command = connection.CreateCommand();
        command.CommandText = "SELECT 1 WHERE 0 = 1;";
        connection.Open();

        Assert.Null(command.ExecuteScalar());
    }

    [Fact]
    public void ExecuteScalar_returns_null_when_non_query()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        var command = connection.CreateCommand();
        command.CommandText = "CREATE TABLE Data (Value);";
        connection.Open();

        Assert.Null(command.ExecuteScalar());
    }

    [Fact]
    public void ExecuteScalar_returns_long_when_integer()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        var command = connection.CreateCommand();
        command.CommandText = "SELECT 1;";
        connection.Open();

        Assert.Equal(1L, command.ExecuteScalar());
    }

    [Fact]
    public void ExecuteScalar_returns_double_when_real()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        var command = connection.CreateCommand();
        command.CommandText = "SELECT 3.14;";
        connection.Open();

        Assert.Equal(3.14, command.ExecuteScalar());
    }

    [Fact]
    public void ExecuteScalar_returns_string_when_text()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        var command = connection.CreateCommand();
        command.CommandText = "SELECT 'test';";
        connection.Open();

        Assert.Equal("test", command.ExecuteScalar());
    }

    [Fact]
    public void ExecuteScalar_returns_byte_array_when_blob()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        var command = connection.CreateCommand();
        command.CommandText = "SELECT x'7e57';";
        connection.Open();

        Assert.Equal(new byte[] { 0x7e, 0x57 }, command.ExecuteScalar());
    }

    [Fact]
    public void ExecuteScalar_returns_DBNull_when_null()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        var command = connection.CreateCommand();
        command.CommandText = "SELECT NULL;";
        connection.Open();

        Assert.Equal(DBNull.Value, command.ExecuteScalar());
    }

    [Fact]
    public void ExecuteReader_binds_parameters()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        var command = connection.CreateCommand();
        command.CommandText = "SELECT @Parameter;";
        command.Parameters.AddWithValue("@Parameter", 1);
        connection.Open();

        Assert.Equal(1L, command.ExecuteScalar());
    }

    [Fact]
    public void ExecuteReader_throws_when_parameter_unset()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        var command = connection.CreateCommand();
        command.CommandText = "SELECT @Parameter, @Parameter2;";
        command.Parameters.AddWithValue("@Parameter", 1);
        connection.Open();

        var ex = Assert.Throws<InvalidOperationException>(command.ExecuteScalar);
        Assert.Equal(Resources.MissingParameters("@Parameter2"), ex.Message);
    }

    [Theory]
    [InlineData("@Parameter")]
    [InlineData("$Parameter")]
    [InlineData(":Parameter")]
    public void ExecuteReader_throws_when_parameter_unset_without_prefix(string parameterName)
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        var command = connection.CreateCommand();
        command.CommandText = $"SELECT {parameterName}, @Parameter2;";
        command.Parameters.AddWithValue("Parameter", 1);
        connection.Open();

        var ex = Assert.Throws<InvalidOperationException>(command.ExecuteScalar);
        Assert.Equal(Resources.MissingParameters("@Parameter2"), ex.Message);
    }

    [Fact]
    public void ExecuteReader_throws_when_parameter_with_prefix_unset()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        var command = connection.CreateCommand();
        command.CommandText = "SELECT $p, @$p;";
        command.Parameters.AddWithValue("$p", 1);
        connection.Open();

        var ex = Assert.Throws<InvalidOperationException>(command.ExecuteScalar);
        Assert.Equal(Resources.MissingParameters("@$p"), ex.Message);
    }

    [Fact]
    public void ExecuteReader_throws_when_parameters_collection_null()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        var command = connection.CreateCommand();
        command.CommandText = "SELECT @Parameter;";
        connection.Open();

        var ex = Assert.Throws<InvalidOperationException>(command.ExecuteScalar);
        Assert.Equal(Resources.MissingParameters("@Parameter"), ex.Message);
    }

    [Fact]
    public void ExecuteReader_throws_when_positional_parameter_unset()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        var command = connection.CreateCommand();
        command.CommandText = "SELECT ?;";
        connection.Open();

        var ex = Assert.Throws<InvalidOperationException>(command.ExecuteScalar);
        Assert.Equal(Resources.MissingParameters("?"), ex.Message);
    }

    [Fact]
    public void ExecuteReader_throws_when_reader_open()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        var command = connection.CreateCommand();
        command.CommandText = "SELECT 1;";
        connection.Open();

        using var reader = command.ExecuteReader();
        var ex = Assert.Throws<InvalidOperationException>(command.ExecuteReader);
        Assert.Equal(Resources.DataReaderOpen, ex.Message);
    }

    [Fact]
    public void ExecuteScalar_returns_long_when_batching()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        var command = connection.CreateCommand();
        command.CommandText = "SELECT 42; SELECT 43;";
        connection.Open();

        Assert.Equal(42L, command.ExecuteScalar());
    }

    [Fact]
    public void ExecuteScalar_returns_long_when_multiple_columns()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        var command = connection.CreateCommand();
        command.CommandText = "SELECT 42, 43;";
        connection.Open();

        Assert.Equal(42L, command.ExecuteScalar());
    }

    [Fact]
    public void ExecuteScalar_returns_long_when_multiple_rows()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        var command = connection.CreateCommand();
        command.CommandText = "SELECT 42 UNION SELECT 43;";
        connection.Open();

        Assert.Equal(42L, command.ExecuteScalar());
    }

    [Fact]
    public void ExecuteNonQuery_throws_when_no_connection()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => new SqliteCommand().ExecuteNonQuery());

        Assert.Equal(Resources.CallRequiresOpenConnection("ExecuteNonQuery"), ex.Message);
    }

    [Fact]
    public void ExecuteNonQuery_throws_when_connection_closed()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        var ex = Assert.Throws<InvalidOperationException>(() => connection.CreateCommand().ExecuteNonQuery());

        Assert.Equal(Resources.CallRequiresOpenConnection("ExecuteNonQuery"), ex.Message);
    }

    [Fact]
    public void ExecuteNonQuery_works_when_no_command_text()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();

        var result = connection.CreateCommand().ExecuteNonQuery();

        Assert.Equal(-1, result);
    }

    [Fact]
    public void ExecuteReader_throws_when_transaction_mismatched()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        var command = connection.CreateCommand();
        command.CommandText = "SELECT 1;";
        connection.Open();

        using var otherConnection = new SqliteConnection("Data Source=:memory:");
        otherConnection.Open();

        using var transaction = otherConnection.BeginTransaction();
        command.Transaction = transaction;

        var ex = Assert.Throws<InvalidOperationException>(command.ExecuteReader);

        Assert.Equal(Resources.TransactionConnectionMismatch, ex.Message);
    }

    [Fact]
    public void ExecuteReader_throws_when_transaction_completed_externally()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();

        using var transaction = connection.BeginTransaction();
        connection.ExecuteNonQuery("ROLLBACK;");

        var ex = Assert.Throws<InvalidOperationException>(() => connection.ExecuteNonQuery("SELECT 1;"));

        Assert.Equal(Resources.TransactionCompleted, ex.Message);
    }

    [Fact]
    public void ExecuteNonQuery_works()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        var command = connection.CreateCommand();
        command.CommandText = "SELECT 1;";
        connection.Open();

        Assert.Equal(-1, command.ExecuteNonQuery());
    }

    [Fact]
    public void ExecuteNonQuery_throws_when_statement_after_query_fails()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        connection.ExecuteNonQuery("CREATE TABLE Data (Id INTEGER PRIMARY KEY); INSERT INTO Data VALUES (1);");

        var ex = Assert.Throws<SqliteException>(
            () => connection.ExecuteNonQuery("SELECT 1; INSERT INTO Data VALUES (1);"));

        Assert.Equal(SQLITE_CONSTRAINT, ex.SqliteErrorCode);
    }

    [Fact]
    public void ExecuteNonQuery_does_not_lose_rows_silently_when_statement_after_query_fails()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        connection.ExecuteNonQuery("CREATE TABLE Data (Id INTEGER PRIMARY KEY); INSERT INTO Data VALUES (1);");

        // The COMMIT never runs, so the insert of 2 is rolled back. That must not look like success
        Assert.Throws<SqliteException>(
            () => connection.ExecuteNonQuery(
                "BEGIN; SELECT 1; INSERT INTO Data VALUES (2); INSERT INTO Data VALUES (1); COMMIT;"));
    }

    [Fact]
    public void ExecuteScalar_throws_when_statement_after_query_fails()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        connection.ExecuteNonQuery("CREATE TABLE Data (Id INTEGER PRIMARY KEY); INSERT INTO Data VALUES (1);");

        var ex = Assert.Throws<SqliteException>(
            () => connection.ExecuteScalar<long>("SELECT 1; INSERT INTO Data VALUES (1);"));

        Assert.Equal(SQLITE_CONSTRAINT, ex.SqliteErrorCode);
    }

    [Fact]
    public void ExecuteReader_works_on_EXPLAIN()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        var command = connection.CreateCommand();
        command.CommandText = " EXPLAIN SELECT 1 WHERE 1 = @a;";
        connection.Open();

        if (new Version(connection.ServerVersion) < new Version(3, 28, 0))
        {
            command.Parameters.AddWithValue("@a", 1);
        }

        using var reader = command.ExecuteReader();
        var hasData = reader.Read();
        Assert.True(hasData);
        Assert.Equal(8, reader.FieldCount);
        Assert.Equal("Init", reader.GetString(1));
    }

    [Fact]
    public void ExecuteReader_works()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        var command = connection.CreateCommand();
        command.CommandText = "SELECT 1;";
        connection.Open();

        using var reader = command.ExecuteReader();
        Assert.NotNull(reader);
    }

    [Fact]
    public void ExecuteReader_skips_DML_statements()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        connection.ExecuteNonQuery("CREATE TABLE Test(Value);");

        var command = connection.CreateCommand();
        command.CommandText = @"
                    INSERT INTO Test VALUES(1);
                    SELECT 1;";

        using var reader = command.ExecuteReader();
        var hasData = reader.Read();
        Assert.True(hasData);

        Assert.Equal(1L, reader.GetInt64(0));
    }

    [Fact]
    public void ExecuteReader_works_when_comments()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        var command = connection.CreateCommand();
        command.CommandText = "-- TODO: Write SQL";
        connection.Open();

        using var reader = command.ExecuteReader();
        Assert.False(reader.HasRows);
        Assert.Equal(-1, reader.RecordsAffected);
    }

    [Fact]
    public void ExecuteReader_works_when_trailing_comments()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        var command = connection.CreateCommand();
        command.CommandText = "SELECT 0; -- My favorite number";
        connection.Open();

        using var reader = command.ExecuteReader();
        var hasResult = reader.NextResult();
        Assert.False(hasResult);
    }

    [Fact]
    public void Cancel_does_nothing_when_no_connection()
        => new SqliteCommand().Cancel();

    [Fact]
    public void Cancel_does_nothing_when_not_executing()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var command = connection.CreateCommand();
        command.CommandText = "SELECT 1;";

        command.Cancel();

        Assert.Equal(1L, command.ExecuteScalar());
    }

    [Fact]
    public async Task Cancel_interrupts_running_command()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var command = connection.CreateCommand();
        command.CommandText = InfiniteQuery;

        var task = Task.Run(() => command.ExecuteScalar());

        // Cancel is a no-op if called before the statement starts running, so keep calling it
        while (!task.IsCompleted)
        {
            command.Cancel();
            await Task.Delay(50);
        }

        var ex = await Assert.ThrowsAsync<SqliteException>(() => task);
        Assert.Equal(SQLITE_INTERRUPT, ex.SqliteErrorCode);

        command.CommandText = "SELECT 1;";
        Assert.Equal(1L, command.ExecuteScalar());
    }

    [Fact]
    public async Task ExecuteScalarAsync_throws_when_canceled_while_running()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var command = connection.CreateCommand();
        command.CommandText = InfiniteQuery;
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        var ex = await Assert.ThrowsAsync<OperationCanceledException>(() => command.ExecuteScalarAsync(cts.Token));
        Assert.Equal(cts.Token, ex.CancellationToken);
        Assert.Equal(SQLITE_INTERRUPT, Assert.IsType<SqliteException>(ex.InnerException).SqliteErrorCode);

        command.CommandText = "SELECT 1;";
        Assert.Equal(1L, await command.ExecuteScalarAsync());
    }

    [Fact]
    public async Task ExecuteNonQueryAsync_throws_when_canceled_while_running()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var command = connection.CreateCommand();
        command.CommandText = InfiniteQuery;
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAsync<OperationCanceledException>(() => command.ExecuteNonQueryAsync(cts.Token));
    }

    [Fact]
    public async Task ExecuteReaderAsync_throws_when_canceled_while_running()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var command = connection.CreateCommand();
        command.CommandText = InfiniteQuery;
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAsync<OperationCanceledException>(() => command.ExecuteReaderAsync(cts.Token));

        Assert.Null(command.DataReader);
    }

    [Fact]
    public async Task ExecuteNonQueryAsync_does_not_run_remaining_statements_when_canceled()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using var cts = new CancellationTokenSource();
        connection.CreateFunction(
            "cancel", () =>
            {
                cts.Cancel();
                return 1;
            });
        var command = connection.CreateCommand();
        command.CommandText = "SELECT cancel(); CREATE TABLE Data (Value);";

        await Assert.ThrowsAsync<OperationCanceledException>(() => command.ExecuteNonQueryAsync(cts.Token));

        command.CommandText = "SELECT count(*) FROM sqlite_master WHERE name = 'Data';";
        Assert.Equal(0L, command.ExecuteScalar());
    }

    [Fact]
    public async Task ExecuteNonQueryAsync_throws_when_already_canceled()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var command = connection.CreateCommand();
        command.CommandText = "CREATE TABLE Data (Value);";

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => command.ExecuteNonQueryAsync(new CancellationToken(canceled: true)));

        command.CommandText = "SELECT count(*) FROM sqlite_master WHERE name = 'Data';";
        Assert.Equal(0L, command.ExecuteScalar());
    }

    [Fact]
    public async Task ReadAsync_throws_when_canceled_while_running()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var command = connection.CreateCommand();
        command.CommandText = "WITH RECURSIVE c(x) AS (SELECT 1 UNION ALL SELECT x + 1 FROM c) "
            + "SELECT 1 UNION ALL SELECT count(*) FROM c;";

        using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());

        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        await Assert.ThrowsAsync<OperationCanceledException>(() => reader.ReadAsync(cts.Token));
    }

    [Fact]
    public async Task NextResultAsync_throws_when_canceled_while_running()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var command = connection.CreateCommand();
        command.CommandText = "SELECT 1; " + InfiniteQuery;

        using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());

        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        var ex = await Assert.ThrowsAsync<OperationCanceledException>(() => reader.NextResultAsync(cts.Token));
        Assert.Equal(cts.Token, ex.CancellationToken);
        Assert.Equal(SQLITE_INTERRUPT, Assert.IsType<SqliteException>(ex.InnerException).SqliteErrorCode);
        Assert.True(reader.IsClosed);

        command.CommandText = "SELECT 1;";
        Assert.Equal(1L, await command.ExecuteScalarAsync());
    }

    [Fact]
    public async Task NextResultAsync_does_not_run_later_statements_when_canceled_between_statements()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        connection.ExecuteNonQuery("CREATE TABLE Log (Value);");
        using var cts = new CancellationTokenSource();
        connection.CreateFunction(
            "cancel", () =>
            {
                cts.Cancel();
                return 1;
            });

        // Cancel() doesn't interrupt, so the statement calling cancel() completes and only the check before the
        // next statement can stop the batch
        using var command = new NonInterruptingCommand
        {
            Connection = connection,
            CommandText = "SELECT 1; INSERT INTO Log VALUES (cancel()); CREATE TABLE Data (Value);"
        };

        using var reader = await command.ExecuteReaderAsync();
        var ex = await Assert.ThrowsAsync<OperationCanceledException>(() => reader.NextResultAsync(cts.Token));
        Assert.Equal(cts.Token, ex.CancellationToken);
        Assert.True(reader.IsClosed);
        Assert.Equal(1L, connection.ExecuteScalar<long>("SELECT count(*) FROM Log;"));
        Assert.Equal(0L, connection.ExecuteScalar<long>("SELECT count(*) FROM sqlite_master WHERE name = 'Data';"));
    }

    [Fact]
    public async Task NextResultAsync_throws_when_already_canceled()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var command = connection.CreateCommand();
        command.CommandText = "SELECT 1; CREATE TABLE Data (Value);";

        using var reader = await command.ExecuteReaderAsync();
        await Assert.ThrowsAsync<OperationCanceledException>(() => reader.NextResultAsync(new CancellationToken(canceled: true)));
        Assert.False(reader.IsClosed);

        Assert.False(await reader.NextResultAsync());
        Assert.Equal(1L, connection.ExecuteScalar<long>("SELECT count(*) FROM sqlite_master WHERE name = 'Data';"));
    }

    private class NonInterruptingCommand : SqliteCommand
    {
        public override void Cancel()
        {
        }
    }

    [Fact]
    public void ExecuteReader_supports_SequentialAccess()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        var command = connection.CreateCommand();
        command.CommandText = "SELECT 0;";
        connection.Open();

        using var reader = command.ExecuteReader(CommandBehavior.SequentialAccess);
        var hasResult = reader.NextResult();
        Assert.False(hasResult);
    }

    [Fact]
    public void ExecuteReader_supports_SingleResult()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        var command = connection.CreateCommand();
        command.CommandText = "SELECT 0;";
        connection.Open();

        using var reader = command.ExecuteReader(CommandBehavior.SingleResult);
        var hasResult = reader.NextResult();
        Assert.False(hasResult);
    }

    [Fact]
    public void ExecuteReader_supports_SingleRow()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        var command = connection.CreateCommand();
        command.CommandText = "SELECT 0;";
        connection.Open();

        using var reader = command.ExecuteReader(CommandBehavior.SingleRow);
        var hasResult = reader.NextResult();
        Assert.False(hasResult);
    }

    [Fact]
    public void ExecuteReader_supports_CloseConnection()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        var command = connection.CreateCommand();
        command.CommandText = "SELECT 0;";
        connection.Open();

        using (var reader = command.ExecuteReader(CommandBehavior.CloseConnection))
        {
            var hasResult = reader.NextResult();
            Assert.False(hasResult);
        }

        Assert.Equal(ConnectionState.Closed, connection.State);
    }

    [Fact]
    public void Dispose_leaves_open_reader_usable()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var command = connection.CreateCommand();
        command.CommandText = "SELECT 1 UNION ALL SELECT 2; SELECT 3;";

        using var reader = command.ExecuteReader();
        command.Dispose();

        Assert.False(reader.IsClosed);
        Assert.True(reader.Read());
        Assert.Equal(1L, reader.GetInt64(0));
        Assert.True(reader.Read());
        Assert.Equal(2L, reader.GetInt64(0));
        Assert.False(reader.Read());
        Assert.True(reader.NextResult());
        Assert.True(reader.Read());
        Assert.Equal(3L, reader.GetInt64(0));
    }

    [Fact]
    public void Dispose_with_open_reader_completes_when_reader_closes()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var command = connection.CreateCommand();
        connection.Handle!.enable_sqlite3_next_stmt(true);
        command.CommandText = "SELECT 1 UNION ALL SELECT 2;";
        var disposedCount = 0;
        command.Disposed += (_, _) => disposedCount++;

        var reader = command.ExecuteReader();
        command.Dispose();
        Assert.Equal(0, disposedCount);
        Assert.NotNull(sqlite3_next_stmt(connection.Handle, null));

        reader.Dispose();
        Assert.Equal(1, disposedCount);
        Assert.Null(sqlite3_next_stmt(connection.Handle, null));
    }

    [Fact]
    public void Dispose_with_open_reader_works_with_CloseConnection()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var command = connection.CreateCommand();
        command.CommandText = "SELECT 1;";
        command.Disposed += (_, _) => command.Connection = null;

        var reader = command.ExecuteReader(CommandBehavior.CloseConnection);
        command.Dispose();
        Assert.True(reader.Read());
        Assert.Equal(1L, reader.GetInt64(0));

        reader.Dispose();
        Assert.Equal(ConnectionState.Closed, connection.State);
    }

    [Fact]
    public void Connection_Close_closes_reader_of_disposed_command()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var command = connection.CreateCommand();
        command.CommandText = "SELECT 1;";
        var disposedCount = 0;
        command.Disposed += (_, _) => disposedCount++;

        var reader = command.ExecuteReader();
        command.Dispose();
        connection.Close();

        Assert.True(reader.IsClosed);
        Assert.Equal(1, disposedCount);
    }

    [Theory,
     InlineData(true, false),
     InlineData(true, true),
     InlineData(false, false),
     InlineData(false, true)]
    public void Connection_Close_closes_CloseConnection_reader(bool disposeCommand, bool otherCommand)
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        if (otherCommand)
        {
            connection.CreateCommand();
        }

        var command = connection.CreateCommand();
        command.CommandText = "SELECT 1;";
        var disposedCount = 0;
        command.Disposed += (_, _) => disposedCount++;
        var stateChanges = 0;
        connection.StateChange += (_, e) => stateChanges += e.CurrentState == ConnectionState.Closed ? 1 : 0;

        var reader = command.ExecuteReader(CommandBehavior.CloseConnection);
        if (disposeCommand)
        {
            command.Dispose();
        }

        connection.Close();

        Assert.True(reader.IsClosed);
        Assert.Equal(ConnectionState.Closed, connection.State);
        Assert.Equal(1, disposedCount);
        Assert.Equal(1, stateChanges);
    }

    [Fact]
    public void Connection_Close_disposes_command_when_closing_its_reader_failed()
    {
        var connectionString = $"Data Source={Guid.NewGuid()}.db";

        try
        {
            using var readerConnection = new SqliteConnection(connectionString);
            if (new Version(readerConnection.ServerVersion) < new Version(3, 35, 0))
            {
                // Skip. RETURNING clause not supported
                return;
            }

            readerConnection.Open();
            readerConnection.ExecuteNonQuery("CREATE TABLE Data (Value); INSERT INTO Data VALUES (0);");

            // An open reader keeps a read lock, so the insert below can run but cannot commit
            using var lockingReader = readerConnection.ExecuteReader("SELECT * FROM Data;");
            Assert.True(lockingReader.Read());

            using var connection = new SqliteConnection(connectionString);
            connection.Open();
            var command = connection.CreateCommand();
            command.CommandText = "INSERT INTO Data VALUES (1), (2) RETURNING rowid;";
            var disposedCount = 0;
            command.Disposed += (_, _) => disposedCount++;

            var reader = command.ExecuteReader();
            Assert.True(reader.Read());
            command.Dispose();

            var ex = Assert.Throws<SqliteException>(() => reader.Dispose());
            AssertBusy(ex.SqliteErrorCode);

            connection.Close();

            Assert.Equal(ConnectionState.Closed, connection.State);
            Assert.Equal(1, disposedCount);
        }
        finally
        {
            SqliteConnection.ClearPool(new SqliteConnection(connectionString));
            File.Delete(connectionString["Data Source=".Length..]);
        }
    }

    [Theory, InlineData(true), InlineData(false)]
    public Task ExecuteReader_retries_when_locked(bool extendedErrorCode)
    {
        var connectionString = $"Data Source=locked_{Guid.NewGuid():N};Mode=Memory;Cache=Shared";

        var selectedSignal = new AutoResetEvent(initialState: false);

        return Task.WhenAll(
            Task.Run(async () =>
            {
                using var connection = new SqliteConnection(connectionString);
                connection.Open();
                if (extendedErrorCode)
                {
                    sqlite3_extended_result_codes(connection.Handle, 1);
                }

                connection.ExecuteNonQuery(
                    "CREATE TABLE Data (Value); INSERT INTO Data VALUES (0);");

                using (connection.ExecuteReader("SELECT * FROM Data;"))
                {
                    selectedSignal.Set();

                    await Task.Delay(5000);
                }
            }),
            Task.Run(async () =>
            {
                await Task.Delay(1000);
                using var connection = new SqliteConnection(connectionString);
                connection.Open();
                if (extendedErrorCode)
                {
                    sqlite3_extended_result_codes(connection.Handle, 1);
                }

                selectedSignal.WaitOne();

                var command = connection.CreateCommand();
                command.CommandText = "DROP TABLE Data;";

                command.ExecuteNonQuery();
            }));
    }

    [Fact]
    public async Task ExecuteReader_retries_when_busy()
    {
        var dbName = $"busy_{Guid.NewGuid():N}.db";
        var connectionString = $"Data Source={dbName}";

        var selectedSignal = new AutoResetEvent(initialState: false);

        try
        {
            await Task.WhenAll(
                Task.Run(async () =>
                {
                    using var connection = new SqliteConnection(connectionString);
                    connection.Open();

                    connection.ExecuteNonQuery(
                        "CREATE TABLE Data (Value); INSERT INTO Data VALUES (0);");

                    using (connection.ExecuteReader("SELECT * FROM Data;"))
                    {
                        selectedSignal.Set();

                        await Task.Delay(5000);
                    }
                }),
                Task.Run(async () =>
                {
                    await Task.Delay(1000);
                    using var connection = new SqliteConnection(connectionString);
                    connection.Open();

                    selectedSignal.WaitOne();

                    var command = connection.CreateCommand();
                    command.CommandText = "DROP TABLE Data;";

                    command.ExecuteNonQuery();
                }));
        }
        finally
        {
            SqliteConnection.ClearPool(new SqliteConnection(connectionString));
            File.Delete(dbName);
        }
    }

    [Fact]
    public Task ExecuteScalar_throws_when_busy_with_returning()
        => Execute_throws_when_busy_with_returning(command =>
        {
            // Shorter than the five seconds the reader is held for, so this still times out
            command.CommandTimeout = 1;

            var ex = Assert.Throws<SqliteException>(() => command.ExecuteScalar());

            AssertBusy(ex.SqliteErrorCode);
        });

    [Fact]
    public Task ExecuteNonQuery_throws_when_busy_with_returning()
        => Execute_throws_when_busy_with_returning(command =>
        {
            // Shorter than the five seconds the reader is held for, so this still times out
            command.CommandTimeout = 1;

            var ex = Assert.Throws<SqliteException>(() => command.ExecuteNonQuery());

            AssertBusy(ex.SqliteErrorCode);
        });

    [Fact]
    public Task ExecuteReader_throws_when_busy_with_returning()
        => Execute_throws_when_busy_with_returning(command =>
        {
            var reader = command.ExecuteReader();
            try
            {
                Assert.True(reader.Read());
                Assert.Equal(2L, reader.GetInt64(0));
            }
            finally
            {
                var ex = Assert.Throws<SqliteException>(() => reader.Dispose());

                AssertBusy(ex.SqliteErrorCode);
            }
        });

    [Fact]
    public Task ExecuteReader_throws_when_busy_with_returning_while_draining()
        => Execute_throws_when_busy_with_returning(command =>
        {
            using var reader = command.ExecuteReader();
            Assert.True(reader.Read());
            Assert.Equal(2L, reader.GetInt64(0));
            Assert.True(reader.Read());
            Assert.Equal(3L, reader.GetInt64(0));

            var ex = Assert.Throws<SqliteException>(() => reader.Read());

            AssertBusy(ex.SqliteErrorCode);
        });

    [Fact]
    public void NextResult_throws_instead_of_losing_the_write_when_commit_stays_busy_with_returning()
        => Execute_with_returning_while_reader_is_open(
            releaseReader: false,
            (command, startRelease) =>
            {
                command.CommandTimeout = 1;

                using var reader = command.ExecuteReader();
                Assert.True(reader.Read());

                startRelease();
                var timer = Stopwatch.StartNew();

                var ex = Assert.Throws<SqliteException>(() => reader.NextResult());

                AssertBusy(ex.SqliteErrorCode);

                // It waited for the command timeout instead of giving up on the first busy
                Assert.True(timer.Elapsed >= TimeSpan.FromMilliseconds(900), $"Threw after {timer.Elapsed}");
            },
            expectedCount: 1);

    [Fact]
    public void NextResult_waits_for_the_commit_when_busy_with_returning()
        => Execute_with_returning_while_reader_is_open(
            releaseReader: true,
            (command, startRelease) =>
            {
                using var reader = command.ExecuteReader();
                Assert.True(reader.Read());

                startRelease();
                var timer = Stopwatch.StartNew();

                Assert.False(reader.NextResult());

                // The commit could only succeed once the reader was gone, so it has to have waited for it
                Assert.True(timer.Elapsed >= ReaderReleaseDelay, $"Returned after {timer.Elapsed}");
            },
            expectedCount: 2);

    [Fact]
    public void ExecuteNonQuery_waits_for_the_commit_when_busy_with_returning()
        => Execute_with_returning_while_reader_is_open(
            releaseReader: true,
            (command, startRelease) =>
            {
                startRelease();
                var timer = Stopwatch.StartNew();

                Assert.Equal(1, command.ExecuteNonQuery());

                Assert.True(timer.Elapsed >= ReaderReleaseDelay, $"Returned after {timer.Elapsed}");
            },
            expectedCount: 2);

    private static readonly TimeSpan ReaderReleaseDelay = TimeSpan.FromMilliseconds(500);

    private static void Execute_with_returning_while_reader_is_open(
        bool releaseReader,
        Action<SqliteCommand, Action> action,
        long expectedCount)
    {
        var connectionString = $"Data Source={Guid.NewGuid()}.db";

        try
        {
            using var readerConnection = new SqliteConnection(connectionString);
            if (new Version(readerConnection.ServerVersion) < new Version(3, 35, 0))
            {
                // Skip. RETURNING clause not supported
                return;
            }

            readerConnection.Open();
            readerConnection.ExecuteNonQuery("CREATE TABLE Data (Value); INSERT INTO Data VALUES (0);");

            // An open reader keeps a read lock, so the insert below can run but cannot commit
            var reader = readerConnection.ExecuteReader("SELECT * FROM Data;");
            Assert.True(reader.Read());

            // The action starts this just before the call that has to wait, so the wait is not spent
            // opening the second connection
            Task? release = null;
            var startRelease = () =>
            {
                if (releaseReader)
                {
                    release = Task.Run(
                        async () =>
                        {
                            await Task.Delay(ReaderReleaseDelay);
                            reader.Dispose();
                        });
                }
            };

            using (var connection = new SqliteConnection(connectionString))
            {
                connection.Open();
                var command = connection.CreateCommand();
                command.CommandText = "INSERT INTO Data VALUES (1) RETURNING rowid;";

                action(command, startRelease);
            }

            release?.Wait();
            reader.Dispose();

            Assert.Equal(expectedCount, readerConnection.ExecuteScalar<long>("SELECT COUNT(*) FROM Data;"));
        }
        finally
        {
            SqliteConnection.ClearPool(new SqliteConnection(connectionString));
            File.Delete(connectionString["Data Source=".Length..]);
        }
    }

    private static void AssertBusy(int rc)
        => Assert.True(rc is SQLITE_LOCKED or SQLITE_BUSY or SQLITE_LOCKED_SHAREDCACHE);

    private static async Task Execute_throws_when_busy_with_returning(Action<SqliteCommand> action)
    {
        var dbName = $"returning_{Guid.NewGuid():N}.db";
        var connectionString = $"Data Source={dbName}";

        var selectedSignal = new AutoResetEvent(initialState: false);

        try
        {
            using var connection1 = new SqliteConnection(connectionString);

            if (new Version(connection1.ServerVersion) < new Version(3, 35, 0))
            {
                // Skip. RETURNING clause not supported
                return;
            }

            connection1.Open();

            connection1.ExecuteNonQuery(
                "CREATE TABLE Data (Value); INSERT INTO Data VALUES (0);");

            await Task.WhenAll(
                Task.Run(async () =>
                {
                    using var connection = new SqliteConnection(connectionString);
                    connection.Open();

                    using (connection.ExecuteReader("SELECT * FROM Data;"))
                    {
                        selectedSignal.Set();

                        await Task.Delay(5000);
                    }
                }),
                Task.Run(async () =>
                {
                    await Task.Delay(1000);
                    using var connection = new SqliteConnection(connectionString);
                    connection.Open();

                    selectedSignal.WaitOne();

                    var command = connection.CreateCommand();
                    command.CommandText = "INSERT INTO Data VALUES (1),(2) RETURNING rowid;";

                    action(command);
                }));

            var count = connection1.ExecuteScalar<long>("SELECT COUNT(*) FROM Data;");
            Assert.Equal(1L, count);
        }
        finally
        {
            SqliteConnection.ClearPool(new SqliteConnection(connectionString));
            File.Delete(dbName);
        }
    }

    [Fact]
    public void ExecuteReader_honors_CommandTimeout()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();

        connection.ExecuteNonQuery("CREATE TABLE Data (Value); INSERT INTO Data VALUES (0);");

        using (connection.ExecuteReader("SELECT * FROM Data;"))
        {
            var command = connection.CreateCommand();
            command.CommandText = "DROP TABLE Data;";
            command.CommandTimeout = 1;

            var stopwatch = Stopwatch.StartNew();
            Assert.Throws<SqliteException>(() => command.ExecuteNonQuery());
            stopwatch.Stop();

            Assert.InRange(stopwatch.ElapsedMilliseconds, 1000, 1999);
        }
    }

    [Fact]
    public async Task ExecuteNonQueryAsync_with_returning_honors_cancellation_and_releases_locks()
    {
        var dbName = Path.GetRandomFileName();
        var connectionString = $"Data Source={dbName};Pooling=False";
        try
        {
            using var blocker = new SqliteConnection(connectionString);
            blocker.Open();
            blocker.ExecuteNonQuery("CREATE TABLE Data (Value); INSERT INTO Data VALUES (0);");

            using (blocker.ExecuteReader("SELECT * FROM Data;"))
            {
                using var connection = new SqliteConnection(connectionString);
                connection.Open();

                var command = connection.CreateCommand();
                command.CommandText = "INSERT INTO Data VALUES (1) RETURNING rowid;";
                command.CommandTimeout = 5;

                using var cts = new CancellationTokenSource(200);
                await Assert.ThrowsAsync<OperationCanceledException>(() => command.ExecuteNonQueryAsync(cts.Token));
            }

            Assert.Equal(1L, blocker.ExecuteScalar<long>("SELECT COUNT(*) FROM Data;"));
        }
        finally
        {
            File.Delete(dbName);
        }
    }

    [Fact]
    public Task Write_fails_immediately_when_read_snapshot_is_stale()
        => TempDatabase.WithStaleReadSnapshot(
            connection =>
            {
                var ex = Assert.Throws<SqliteException>(() => connection.ExecuteNonQuery("INSERT INTO Data VALUES (4)"));

                Assert.Equal(SQLITE_BUSY, ex.SqliteErrorCode);
                Assert.Equal(SQLITE_BUSY_SNAPSHOT, ex.SqliteExtendedErrorCode);
                return Task.CompletedTask;
            });

    [Fact]
    public Task Async_write_fails_immediately_when_read_snapshot_is_stale()
        => TempDatabase.WithStaleReadSnapshot(
            async connection =>
            {
                var command = connection.CreateCommand();
                command.CommandText = "INSERT INTO Data VALUES (4)";

                var ex = await Assert.ThrowsAsync<SqliteException>(() => command.ExecuteNonQueryAsync());

                Assert.Equal(SQLITE_BUSY, ex.SqliteErrorCode);
                Assert.Equal(SQLITE_BUSY_SNAPSHOT, ex.SqliteExtendedErrorCode);
            });

    // A command timeout of zero means to retry forever, which previously never returned for a stale snapshot.
    // The cancellation token turns a regression into a test failure instead of a hang.
    [Fact]
    public Task Write_fails_immediately_when_read_snapshot_is_stale_and_timeout_is_zero()
        => TempDatabase.WithStaleReadSnapshot(
            async connection =>
            {
                var command = connection.CreateCommand();
                command.CommandText = "INSERT INTO Data VALUES (4)";
                command.CommandTimeout = 0;

                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                var ex = await Assert.ThrowsAsync<SqliteException>(() => command.ExecuteNonQueryAsync(cts.Token));

                Assert.Equal(SQLITE_BUSY, ex.SqliteErrorCode);
                Assert.Equal(SQLITE_BUSY_SNAPSHOT, ex.SqliteExtendedErrorCode);
            });

    // Contrast with a stale snapshot: waiting for another writer can succeed, so this must still be retried.
    [Fact]
    public async Task Write_is_retried_when_another_connection_holds_write_lock_in_wal_mode()
    {
        using var database = new TempDatabase();
        using var connection = database.Open();
        connection.ExecuteNonQuery("CREATE TABLE Data (Value); INSERT INTO Data VALUES (1);");

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Value FROM Data";
        using var reader = command.ExecuteReader();
        Assert.True(reader.Read());

        using var other = database.Open();
        using var transaction = other.BeginTransaction();
        other.ExecuteNonQuery("INSERT INTO Data VALUES (2)");
        var release = Task.Run(
            async () =>
            {
                await Task.Delay(1000);
                transaction.Rollback();
            });

        var stopwatch = Stopwatch.StartNew();
        try
        {
            connection.ExecuteNonQuery("INSERT INTO Data VALUES (3)");
        }
        finally
        {
            // Don't leave the rollback running against a connection that is about to be disposed
            await release;
        }

        Assert.True(stopwatch.Elapsed >= TimeSpan.FromMilliseconds(500), $"Took {stopwatch.Elapsed}");
    }

    [Fact]
    public void Write_is_retried_until_timeout_when_another_connection_holds_write_lock_in_wal_mode()
    {
        using var database = new TempDatabase("Default Timeout=1");
        using var connection = database.Open();
        connection.ExecuteNonQuery("CREATE TABLE Data (Value); INSERT INTO Data VALUES (1);");

        using var other = database.Open();
        using var transaction = other.BeginTransaction();
        other.ExecuteNonQuery("INSERT INTO Data VALUES (2)");

        var stopwatch = Stopwatch.StartNew();
        var ex = Assert.Throws<SqliteException>(() => connection.ExecuteNonQuery("INSERT INTO Data VALUES (3)"));

        Assert.Equal(SQLITE_BUSY, ex.SqliteErrorCode);
        Assert.Equal(SQLITE_BUSY, ex.SqliteExtendedErrorCode);
        Assert.True(stopwatch.Elapsed >= TimeSpan.FromMilliseconds(900), $"Took {stopwatch.Elapsed}");
    }

    [Fact]
    public void Can_get_results_from_nonreadonly_statements()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();

        var result = connection.ExecuteScalar<string>("PRAGMA journal_mode;");

        Assert.NotNull(result);
    }

    [Fact]
    public void ExecuteReader_works_when_subsequent_DML()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        connection.ExecuteNonQuery(
            @"
                    CREATE TABLE Test(Value);
                    INSERT INTO Test VALUES(1), (2);");

        var command = connection.CreateCommand();
        command.CommandText = @"
                    SELECT Value FROM Test;
                    DELETE FROM Test";

        using var reader = command.ExecuteReader();
        var hasData = reader.Read();
        Assert.True(hasData);

        Assert.Equal(1L, reader.GetInt64(0));

        hasData = reader.Read();
        Assert.True(hasData);

        Assert.Equal(2L, reader.GetInt64(0));
    }

    [Fact]
    public void ExecuteReader_works_after_failure()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();

        var command = connection.CreateCommand();
        command.CommandText = "SELECT 1 FROM dual";

        var ex = Assert.Throws<SqliteException>(command.ExecuteScalar);
        Assert.Equal(SQLITE_ERROR, ex.SqliteErrorCode);

        connection.ExecuteNonQuery("CREATE TABLE dual (dummy); INSERT INTO dual (dummy) VALUES ('X');");

        var result = command.ExecuteScalar();

        Assert.Equal(1L, result);
    }
}
