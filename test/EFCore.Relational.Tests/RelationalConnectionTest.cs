// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Data;
using System.Transactions;
using Microsoft.EntityFrameworkCore.TestUtilities.FakeProvider;
using IsolationLevel = System.Data.IsolationLevel;

namespace Microsoft.EntityFrameworkCore;

public class RelationalConnectionTest
{
    [Fact]
    public void Throws_with_new_when_no_EF_services_use_Database()
    {
        var options = new DbContextOptionsBuilder<ConstructorTestContext1A>()
            .UseInternalServiceProvider(new ServiceCollection().BuildServiceProvider(validateScopes: true))
            .Options;

        Assert.Equal(
            CoreStrings.NoEfServices,
            Assert.Throws<InvalidOperationException>(() => new ConstructorTestContext1A(options)).Message);
    }

    [Fact]
    public void Throws_with_add_when_no_EF_services_use_Database()
    {
        var appServiceProvider = new ServiceCollection()
            .AddDbContext<ConstructorTestContext1A>((p, b) => b.UseInternalServiceProvider(p))
            .BuildServiceProvider(validateScopes: true);

        using var serviceScope = appServiceProvider
            .GetRequiredService<IServiceScopeFactory>()
            .CreateScope();
        Assert.Equal(
            CoreStrings.NoEfServices,
            Assert.Throws<InvalidOperationException>(() => serviceScope.ServiceProvider.GetService<ConstructorTestContext1A>()).Message);
    }

    [Fact]
    public void Throws_with_new_when_no_provider_use_Database()
    {
        var serviceCollection = new ServiceCollection();
        new EntityFrameworkServicesBuilder(serviceCollection).TryAddCoreServices();
        var serviceProvider = serviceCollection.BuildServiceProvider(validateScopes: true);

        var options = new DbContextOptionsBuilder<ConstructorTestContext1A>()
            .UseInternalServiceProvider(serviceProvider)
            .Options;

        using var context = new ConstructorTestContext1A(options);
        Assert.Equal(
            CoreStrings.NoProviderConfigured,
            Assert.Throws<InvalidOperationException>(context.Database.GetDbConnection).Message);
    }

    [Fact]
    public void Throws_with_add_when_no_provider_use_Database()
    {
        var serviceCollection = new ServiceCollection();
        new EntityFrameworkServicesBuilder(serviceCollection).TryAddCoreServices();

        var appServiceProvider = serviceCollection
            .AddDbContext<ConstructorTestContext1A>((p, b) => b.UseInternalServiceProvider(p))
            .BuildServiceProvider(validateScopes: true);

        using var serviceScope = appServiceProvider
            .GetRequiredService<IServiceScopeFactory>()
            .CreateScope();
        var context = serviceScope.ServiceProvider.GetService<ConstructorTestContext1A>()!;

        Assert.Equal(
            CoreStrings.NoProviderConfigured,
            Assert.Throws<InvalidOperationException>(context.Database.GetDbConnection).Message);
    }

    [Fact]
    public void Throws_with_new_when_no_EF_services_because_parameterless_constructor_use_Database()
    {
        using var context = new ConstructorTestContextNoConfiguration();
        Assert.Equal(
            CoreStrings.NoProviderConfigured,
            Assert.Throws<InvalidOperationException>(context.Database.GetDbConnection).Message);
    }

    [Fact]
    public void Throws_with_add_when_no_EF_services_because_parameterless_constructor_use_Database()
    {
        var appServiceProvider = new ServiceCollection()
            .AddDbContext<ConstructorTestContextNoConfiguration>()
            .BuildServiceProvider(validateScopes: true);

        using var serviceScope = appServiceProvider
            .GetRequiredService<IServiceScopeFactory>()
            .CreateScope();
        var context = serviceScope.ServiceProvider.GetService<ConstructorTestContextNoConfiguration>()!;

        Assert.Equal(
            CoreStrings.NoProviderConfigured,
            Assert.Throws<InvalidOperationException>(context.Database.GetDbConnection).Message);
    }

    private class ConstructorTestContext1A(DbContextOptions options) : DbContext(options);

    private class ConstructorTestContextNoConfiguration : DbContext
    {
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder.UseInternalServiceProvider(
                new ServiceCollection().AddEntityFrameworkInMemoryDatabase().BuildServiceProvider(validateScopes: true));
    }

    [Fact]
    public void Can_create_new_connection_lazily_using_given_connection_string()
    {
        using var connection = new FakeRelationalConnection(
            CreateOptions(new FakeRelationalOptionsExtension().WithConnectionString("Database=FrodoLives")));
        Assert.Equal(0, connection.DbConnections.Count);

        var dbConnection = connection.DbConnection;

        Assert.Equal(1, connection.DbConnections.Count);
        Assert.Equal("Database=FrodoLives", dbConnection.ConnectionString);
    }

    [Fact]
    public void Can_change_or_reset_connection_string()
    {
        using var connection = new FakeRelationalConnection(
            CreateOptions(new FakeRelationalOptionsExtension().WithConnectionString("Database=FrodoLives")));

        connection.ConnectionString = null;
        Assert.Null(connection.ConnectionString);

        connection.ConnectionString = "Database=SamLives";
        Assert.Equal("Database=SamLives", connection.ConnectionString);

        Assert.Equal(0, connection.DbConnections.Count);

        var dbConnection = connection.DbConnection;

        Assert.Equal(1, connection.DbConnections.Count);
        Assert.Equal("Database=SamLives", connection.ConnectionString);
        Assert.Equal("Database=SamLives", dbConnection.ConnectionString);

        connection.ConnectionString = null;

        Assert.Equal(1, connection.DbConnections.Count);
        Assert.Null(connection.ConnectionString);
        Assert.Null(dbConnection.ConnectionString);

        connection.ConnectionString = "Database=MerryLives";

        dbConnection = connection.DbConnection;

        Assert.Equal(1, connection.DbConnections.Count);
        Assert.Equal("Database=MerryLives", connection.ConnectionString);
        Assert.Equal("Database=MerryLives", dbConnection.ConnectionString);
    }

    [Fact]
    public void Lazy_connection_is_opened_and_closed_when_necessary()
    {
        using var connection = new FakeRelationalConnection(
            CreateOptions(new FakeRelationalOptionsExtension().WithConnectionString("Database=FrodoLives")));
        Assert.Equal(0, connection.DbConnections.Count);

        Assert.True(connection.Open());

        Assert.Equal(1, connection.DbConnections.Count);

        var dbConnection = connection.DbConnections[0];
        Assert.Equal(1, dbConnection.OpenCount);

        Assert.False(connection.Open());
        Assert.False(connection.Open());

        Assert.Equal(1, dbConnection.OpenCount);

        Assert.False(connection.Close());
        Assert.False(connection.Close());

        Assert.Equal(1, dbConnection.OpenCount);
        Assert.Equal(0, dbConnection.CloseCount);

        Assert.True(connection.Close());

        Assert.Equal(1, dbConnection.OpenCount);
        Assert.Equal(1, dbConnection.CloseCount);

        Assert.True(connection.Open());

        Assert.Equal(2, dbConnection.OpenCount);

        Assert.True(connection.Close());

        Assert.Equal(2, dbConnection.OpenCount);
        Assert.Equal(2, dbConnection.CloseCount);
    }

    [Fact]
    public async Task Lazy_connection_is_async_opened_and_closed_when_necessary()
    {
        using var connection = new FakeRelationalConnection(
            CreateOptions(new FakeRelationalOptionsExtension().WithConnectionString("Database=FrodoLives")));
        Assert.Equal(0, connection.DbConnections.Count);

        var cancellationToken = new CancellationTokenSource().Token;
        Assert.True(await connection.OpenAsync(cancellationToken));

        Assert.Equal(1, connection.DbConnections.Count);

        var dbConnection = connection.DbConnections[0];
        Assert.Equal(1, dbConnection.OpenAsyncCount);

        Assert.False(await connection.OpenAsync(cancellationToken));
        Assert.False(await connection.OpenAsync(cancellationToken));

        Assert.Equal(1, dbConnection.OpenAsyncCount);

        Assert.False(connection.Close());
        Assert.False(connection.Close());

        Assert.Equal(1, dbConnection.OpenAsyncCount);
        Assert.Equal(0, dbConnection.CloseCount);

        Assert.True(connection.Close());

        Assert.Equal(1, dbConnection.OpenAsyncCount);
        Assert.Equal(1, dbConnection.CloseCount);

        Assert.True(await connection.OpenAsync(cancellationToken));

        Assert.Equal(2, dbConnection.OpenAsyncCount);

        Assert.True(connection.Close());

        Assert.Equal(2, dbConnection.OpenAsyncCount);
        Assert.Equal(2, dbConnection.CloseCount);
    }

    [Fact]
    public void Lazy_connection_is_recreated_if_used_again_after_being_disposed()
    {
        var connection = new FakeRelationalConnection(
            CreateOptions(new FakeRelationalOptionsExtension().WithConnectionString("Database=FrodoLives")));

        Assert.Equal(0, connection.DbConnections.Count);
        var dbConnection = (FakeDbConnection)connection.DbConnection;
        Assert.Equal(1, connection.DbConnections.Count);

        connection.Open();
        Assert.Equal(1, dbConnection.OpenCount);

        connection.Close();
        Assert.Equal(1, dbConnection.CloseCount);

        connection.Dispose();
        Assert.Equal(1, dbConnection.DisposeCount);

        Assert.Equal(1, connection.DbConnections.Count);
        dbConnection = (FakeDbConnection)connection.DbConnection;
        Assert.Equal(2, connection.DbConnections.Count);

        connection.Open();
        Assert.Equal(1, dbConnection.OpenCount);

        connection.Close();
        Assert.Equal(1, dbConnection.CloseCount);

        connection.Dispose();
        Assert.Equal(1, dbConnection.DisposeCount);
    }

    [Fact]
    public void Lazy_connection_is_not_created_just_so_it_can_be_disposed()
    {
        var connection = new FakeRelationalConnection(
            CreateOptions(new FakeRelationalOptionsExtension().WithConnectionString("Database=FrodoLives")));

        connection.Dispose();

        Assert.Equal(0, connection.DbConnections.Count);
    }

    [Fact]
    public void Can_create_new_connection_from_existing_DbConnection()
    {
        var dbConnection = new FakeDbConnection("Database=FrodoLives");

        using var connection = new FakeRelationalConnection(
            CreateOptions(new FakeRelationalOptionsExtension().WithConnection(dbConnection)));
        Assert.Equal(0, connection.DbConnections.Count);

        Assert.Same(dbConnection, connection.DbConnection);

        Assert.Equal(0, connection.DbConnections.Count);
    }

    [Fact]
    public void Existing_connection_is_opened_and_closed_when_necessary()
    {
        var dbConnection = new FakeDbConnection("Database=FrodoLives");

        using var connection = new FakeRelationalConnection(
            CreateOptions(new FakeRelationalOptionsExtension().WithConnection(dbConnection)));
        Assert.Equal(0, connection.DbConnections.Count);

        connection.Open();

        Assert.Equal(0, connection.DbConnections.Count);

        Assert.Equal(1, dbConnection.OpenCount);

        connection.Open();
        connection.Open();

        Assert.Equal(1, dbConnection.OpenCount);

        connection.Close();
        connection.Close();

        Assert.Equal(1, dbConnection.OpenCount);
        Assert.Equal(0, dbConnection.CloseCount);

        connection.Close();

        Assert.Equal(1, dbConnection.OpenCount);
        Assert.Equal(1, dbConnection.CloseCount);

        connection.Open();

        Assert.Equal(2, dbConnection.OpenCount);

        connection.Close();

        Assert.Equal(2, dbConnection.OpenCount);
        Assert.Equal(2, dbConnection.CloseCount);
    }

    [Fact]
    public void Existing_connection_can_start_in_opened_state()
    {
        var dbConnection = new FakeDbConnection(
            "Database=FrodoLives",
            state: ConnectionState.Open);

        using var connection = new FakeRelationalConnection(
            CreateOptions(new FakeRelationalOptionsExtension().WithConnection(dbConnection)));
        Assert.Equal(0, connection.DbConnections.Count);

        connection.Open();

        Assert.Equal(0, connection.DbConnections.Count);

        Assert.Equal(0, dbConnection.OpenCount);

        connection.Open();
        connection.Open();

        Assert.Equal(0, dbConnection.OpenCount);

        connection.Close();
        connection.Close();

        Assert.Equal(0, dbConnection.OpenCount);
        Assert.Equal(0, dbConnection.CloseCount);

        connection.Close();

        Assert.Equal(0, dbConnection.OpenCount);
        Assert.Equal(0, dbConnection.CloseCount);

        connection.Open();

        Assert.Equal(0, dbConnection.OpenCount);

        connection.Close();

        Assert.Equal(0, dbConnection.OpenCount);
        Assert.Equal(0, dbConnection.CloseCount);
    }

    [Fact]
    public void Existing_connection_can_be_opened_and_closed_externally()
    {
        var dbConnection = new FakeDbConnection(
            "Database=FrodoLives");

        using var connection = new FakeRelationalConnection(
            CreateOptions(new FakeRelationalOptionsExtension().WithConnection(dbConnection)));
        Assert.Equal(0, connection.DbConnections.Count);

        connection.Open();

        Assert.Equal(0, connection.DbConnections.Count);

        Assert.Equal(1, dbConnection.OpenCount);

        connection.Close();

        Assert.Equal(1, dbConnection.OpenCount);
        Assert.Equal(1, dbConnection.CloseCount);

        dbConnection.SetState(ConnectionState.Open);

        connection.Open();

        Assert.Equal(1, dbConnection.OpenCount);
        Assert.Equal(1, dbConnection.CloseCount);

        connection.Close();

        Assert.Equal(1, dbConnection.OpenCount);
        Assert.Equal(1, dbConnection.CloseCount);

        dbConnection.SetState(ConnectionState.Closed);

        connection.Open();

        Assert.Equal(2, dbConnection.OpenCount);
        Assert.Equal(1, dbConnection.CloseCount);

        connection.Close();

        Assert.Equal(2, dbConnection.OpenCount);
        Assert.Equal(2, dbConnection.CloseCount);

        dbConnection.SetState(ConnectionState.Open);

        connection.Open();

        Assert.Equal(2, dbConnection.OpenCount);
        Assert.Equal(2, dbConnection.CloseCount);

        dbConnection.SetState(ConnectionState.Closed);

        connection.Close();

        Assert.Equal(2, dbConnection.OpenCount);
        Assert.Equal(2, dbConnection.CloseCount);

        connection.Open();
        connection.Open();

        Assert.Equal(3, dbConnection.OpenCount);

        dbConnection.SetState(ConnectionState.Closed);

        connection.Open();

        Assert.Equal(4, dbConnection.OpenCount);
        Assert.Equal(2, dbConnection.CloseCount);

        dbConnection.SetState(ConnectionState.Closed);

        connection.Close();

        Assert.Equal(4, dbConnection.OpenCount);
        Assert.Equal(2, dbConnection.CloseCount);
    }

    [Fact]
    public void Existing_connection_can_be_changed_and_reset()
    {
        var dbConnection = new FakeDbConnection("Database=FrodoLives");

        using var connection = new FakeRelationalConnection(
            CreateOptions(new FakeRelationalOptionsExtension().WithConnection(dbConnection)));

        Assert.Equal(0, connection.DbConnections.Count);

        connection.DbConnection = null;
        Assert.Null(connection.ConnectionString);

        dbConnection = new FakeDbConnection("Database=SamLives");
        connection.DbConnection = dbConnection;

        Assert.Equal("Database=SamLives", connection.ConnectionString);

        Assert.Equal(0, connection.DbConnections.Count);
        Assert.Same(dbConnection, connection.DbConnection);
        Assert.Equal(0, connection.DbConnections.Count);
        Assert.Equal("Database=SamLives", connection.ConnectionString);

        connection.DbConnection = null;

        Assert.Equal(0, connection.DbConnections.Count);
        Assert.Null(connection.ConnectionString);

        connection.ConnectionString = "Database=MerryLives";

        dbConnection = new FakeDbConnection("Database=MerryLives");
        connection.DbConnection = dbConnection;

        Assert.Equal(0, connection.DbConnections.Count);
        Assert.Same(dbConnection, connection.DbConnection);
        Assert.Equal(0, connection.DbConnections.Count);
        Assert.Equal("Database=MerryLives", connection.ConnectionString);
    }

    [Fact]
    public async Task Existing_connection_can_be_opened_and_closed_externally_async()
    {
        var dbConnection = new FakeDbConnection(
            "Database=FrodoLives");

        using var connection = new FakeRelationalConnection(
            CreateOptions(new FakeRelationalOptionsExtension().WithConnection(dbConnection)));
        Assert.Equal(0, connection.DbConnections.Count);

        await connection.OpenAsync(default);

        Assert.Equal(0, connection.DbConnections.Count);

        Assert.Equal(1, dbConnection.OpenCount);

        await connection.CloseAsync();

        Assert.Equal(1, dbConnection.OpenCount);
        Assert.Equal(1, dbConnection.CloseCount);

        dbConnection.SetState(ConnectionState.Open);

        await connection.OpenAsync(default);

        Assert.Equal(1, dbConnection.OpenCount);
        Assert.Equal(1, dbConnection.CloseCount);

        await connection.CloseAsync();

        Assert.Equal(1, dbConnection.OpenCount);
        Assert.Equal(1, dbConnection.CloseCount);

        dbConnection.SetState(ConnectionState.Closed);

        await connection.OpenAsync(default);

        Assert.Equal(2, dbConnection.OpenCount);
        Assert.Equal(1, dbConnection.CloseCount);

        await connection.CloseAsync();

        Assert.Equal(2, dbConnection.OpenCount);
        Assert.Equal(2, dbConnection.CloseCount);

        dbConnection.SetState(ConnectionState.Open);

        await connection.OpenAsync(default);

        Assert.Equal(2, dbConnection.OpenCount);
        Assert.Equal(2, dbConnection.CloseCount);

        dbConnection.SetState(ConnectionState.Closed);

        await connection.CloseAsync();

        Assert.Equal(2, dbConnection.OpenCount);
        Assert.Equal(2, dbConnection.CloseCount);

        await connection.OpenAsync(default);
        await connection.OpenAsync(default);

        Assert.Equal(3, dbConnection.OpenCount);

        dbConnection.SetState(ConnectionState.Closed);

        await connection.OpenAsync(default);

        Assert.Equal(4, dbConnection.OpenCount);
        Assert.Equal(2, dbConnection.CloseCount);

        dbConnection.SetState(ConnectionState.Closed);

        await connection.CloseAsync();

        Assert.Equal(4, dbConnection.OpenCount);
        Assert.Equal(2, dbConnection.CloseCount);
    }

    [Fact]
    public void Existing_connection_is_not_disposed_even_after_being_opened_and_closed()
    {
        var dbConnection = new FakeDbConnection("Database=FrodoLives");
        var connection = new FakeRelationalConnection(
            CreateOptions(new FakeRelationalOptionsExtension().WithConnection(dbConnection)));

        Assert.Equal(0, connection.DbConnections.Count);
        Assert.Same(dbConnection, connection.DbConnection);

        connection.Open();
        connection.Close();
        connection.Dispose();

        Assert.Equal(1, dbConnection.OpenCount);
        Assert.Equal(1, dbConnection.CloseCount);
        Assert.Equal(0, dbConnection.DisposeCount);

        Assert.Equal(0, connection.DbConnections.Count);
        Assert.Same(dbConnection, connection.DbConnection);

        connection.Open();
        connection.Close();
        connection.Dispose();

        Assert.Equal(2, dbConnection.OpenCount);
        Assert.Equal(2, dbConnection.CloseCount);
        Assert.Equal(0, dbConnection.DisposeCount);
    }

    [Fact]
    public void Existing_connection_is_disposed_after_being_opened_and_closed_if_owned()
    {
        var dbConnection = new FakeDbConnection("Database=FrodoLives");
        var connection = new FakeRelationalConnection(
            CreateOptions(new FakeRelationalOptionsExtension().WithConnection(dbConnection, owned: true)));

        Assert.Equal(0, connection.DbConnections.Count);
        Assert.Same(dbConnection, connection.DbConnection);

        connection.Open();
        connection.Close();
        connection.Dispose();

        Assert.Equal(1, dbConnection.OpenCount);
        Assert.Equal(2, dbConnection.CloseCount);
        Assert.Equal(1, dbConnection.DisposeCount);

        Assert.Equal(0, connection.DbConnections.Count);
    }

    [Theory, InlineData(false, false, false), InlineData(false, false, true), InlineData(false, true, false),
     InlineData(false, true, true), InlineData(true, false, false), InlineData(true, false, true),
     InlineData(true, true, false), InlineData(true, true, true)]
    public async Task Reset_connection_clears_open_state(bool async, bool owned, bool startsOpen)
    {
        var dbConnection = new FakeDbConnection(
            "Database=FrodoLives", state: startsOpen ? ConnectionState.Open : ConnectionState.Closed);
        using var connection = new FakeRelationalConnection(
            CreateOptions(new FakeRelationalOptionsExtension().WithConnection(dbConnection, owned)));

        if (async)
        {
            await connection.OpenAsync(default);
            await connection.OpenAsync(default);
            await ((IResettableService)connection).ResetStateAsync();
        }
        else
        {
            connection.Open();
            connection.Open();
            ((IResettableService)connection).ResetState();
        }

        Assert.Equal(owned ? ConnectionState.Closed : ConnectionState.Open, dbConnection.State);
        Assert.Equal(0, dbConnection.DisposeCount);
        Assert.Same(dbConnection, connection.DbConnection);

        for (var i = 0; i < 2; i++)
        {
            if (async)
            {
                await connection.OpenAsync(default);
                Assert.Equal(owned, await connection.CloseAsync());
            }
            else
            {
                connection.Open();
                Assert.Equal(owned, connection.Close());
            }

            Assert.Equal(owned ? ConnectionState.Closed : ConnectionState.Open, dbConnection.State);
        }
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Replacing_external_connection_clears_open_state(bool startsOpen)
    {
        var dbConnection = new FakeDbConnection("Database=FrodoLives");
        using var connection = new FakeRelationalConnection(
            CreateOptions(new FakeRelationalOptionsExtension().WithConnection(dbConnection)));

        connection.Open();
        connection.Open();
        connection.SetDbConnection(null, contextOwnsConnection: true);

        var replacement = new FakeDbConnection(
            "Database=SamLives", state: startsOpen ? ConnectionState.Open : ConnectionState.Closed);
        connection.SetDbConnection(replacement, contextOwnsConnection: false);

        Assert.Equal(ConnectionState.Open, dbConnection.State);
        Assert.Equal(0, dbConnection.DisposeCount);

        connection.Open();
        Assert.Equal(!startsOpen, connection.Close());
        Assert.Equal(startsOpen ? ConnectionState.Open : ConnectionState.Closed, replacement.State);
    }

    [Fact]
    public void Existing_connection_is_disposed_if_owned_and_replaced()
    {
        var dbConnection1 = new FakeDbConnection("Database=FrodoLives");
        var connection = new FakeRelationalConnection(
            CreateOptions(new FakeRelationalOptionsExtension().WithConnection(dbConnection1, owned: true)));

        Assert.Equal(0, connection.DbConnections.Count);
        Assert.Same(dbConnection1, connection.DbConnection);

        Assert.Equal(0, dbConnection1.OpenCount);
        Assert.Equal(0, dbConnection1.CloseCount);
        Assert.Equal(0, dbConnection1.DisposeCount);

        Assert.Equal(0, connection.DbConnections.Count);

        var dbConnection2 = new FakeDbConnection("Database=FrodoLives");
        connection.SetDbConnection(dbConnection2, contextOwnsConnection: true);

        Assert.Equal(0, dbConnection1.OpenCount);
        Assert.Equal(1, dbConnection1.CloseCount);
        Assert.Equal(1, dbConnection1.DisposeCount);

        Assert.Equal(0, dbConnection2.OpenCount);
        Assert.Equal(0, dbConnection2.CloseCount);
        Assert.Equal(0, dbConnection2.DisposeCount);

        Assert.Equal(0, connection.DbConnections.Count);

        connection.Dispose();

        Assert.Equal(0, dbConnection1.OpenCount);
        Assert.Equal(1, dbConnection1.CloseCount);
        Assert.Equal(1, dbConnection1.DisposeCount);

        Assert.Equal(0, dbConnection2.OpenCount);
        Assert.Equal(1, dbConnection2.CloseCount);
        Assert.Equal(1, dbConnection2.DisposeCount);

        Assert.Equal(0, connection.DbConnections.Count);
    }

    [Theory, InlineData(true), InlineData(false)]
    public async Task Connection_is_opened_and_closed_by_using_transaction(bool async)
    {
        using var connection = new FakeRelationalConnection(
            CreateOptions(new FakeRelationalOptionsExtension().WithConnectionString("Database=FrodoLives")));
        Assert.Equal(0, connection.DbConnections.Count);

        Assert.Null(connection.CurrentTransaction);

        var transaction = async
            ? await connection.BeginTransactionAsync()
            : connection.BeginTransaction();

        Assert.Same(transaction, connection.CurrentTransaction);

        Assert.Equal(1, connection.DbConnections.Count);
        var dbConnection = connection.DbConnections[0];

        Assert.Equal(1, dbConnection.DbTransactions.Count);
        var dbTransaction = dbConnection.DbTransactions[0];

        Assert.Equal(1, dbConnection.OpenCount);
        Assert.Equal(0, dbConnection.CloseCount);
        Assert.Equal(IsolationLevel.Unspecified, dbTransaction.IsolationLevel);

        transaction.Dispose();

        Assert.Null(connection.CurrentTransaction);

        Assert.Equal(1, dbConnection.OpenCount);
        Assert.Equal(1, dbConnection.CloseCount);
    }

    [Theory, InlineData(true), InlineData(false)]
    public async Task Transaction_can_begin_with_isolation_level(bool async)
    {
        using var connection = new FakeRelationalConnection(
            CreateOptions(new FakeRelationalOptionsExtension().WithConnectionString("Database=FrodoLives")));
        Assert.Equal(0, connection.DbConnections.Count);

        Assert.Null(connection.CurrentTransaction);

        var transaction = async
            ? await connection.BeginTransactionAsync(IsolationLevel.Chaos)
            : connection.BeginTransaction(IsolationLevel.Chaos);

        using (transaction)
        {
            Assert.Same(transaction, connection.CurrentTransaction);

            Assert.Equal(1, connection.DbConnections.Count);
            var dbConnection = connection.DbConnections[0];

            Assert.Equal(1, dbConnection.DbTransactions.Count);
            var dbTransaction = dbConnection.DbTransactions[0];

            Assert.Equal(IsolationLevel.Chaos, dbTransaction.IsolationLevel);
        }

        Assert.Null(connection.CurrentTransaction);
    }

    [Fact]
    public void Current_transaction_is_disposed_when_connection_is_disposed()
    {
        var connection = new FakeRelationalConnection(
            CreateOptions(
                new FakeRelationalOptionsExtension().WithConnectionString("Database=FrodoLives")));

        Assert.Equal(0, connection.DbConnections.Count);

        Assert.Null(connection.CurrentTransaction);

        var transaction = connection.BeginTransaction();

        Assert.Same(transaction, connection.CurrentTransaction);

        Assert.Equal(1, connection.DbConnections.Count);
        var dbConnection = connection.DbConnections[0];

        Assert.Equal(1, dbConnection.DbTransactions.Count);
        var dbTransaction = dbConnection.DbTransactions[0];

        connection.Dispose();

        Assert.Equal(1, dbTransaction.DisposeCount);
        Assert.Null(connection.CurrentTransaction);
    }

    [Fact]
    public void Can_use_existing_transaction()
    {
        var dbConnection = new FakeDbConnection("Database=FrodoLives");

        var dbTransaction = dbConnection.BeginTransaction(IsolationLevel.Unspecified);

        using var connection = new FakeRelationalConnection(
            CreateOptions(new FakeRelationalOptionsExtension().WithConnection(dbConnection)));
        Assert.Null(connection.CurrentTransaction);

        using (connection.UseTransaction(dbTransaction))
        {
            Assert.Equal(dbTransaction, connection.CurrentTransaction!.GetDbTransaction());
        }

        Assert.Null(connection.CurrentTransaction);
    }

    [Fact]
    public void Can_use_existing_transaction_identifier()
    {
        var dbConnection = new FakeDbConnection("Database=FrodoLives");

        var dbTransaction = dbConnection.BeginTransaction(IsolationLevel.Unspecified);

        using var connection = new FakeRelationalConnection(
            CreateOptions(new FakeRelationalOptionsExtension().WithConnection(dbConnection)));
        Assert.Null(connection.CurrentTransaction);

        var transactionId = Guid.NewGuid();

        using (var transaction = connection.UseTransaction(dbTransaction, transactionId))
        {
            Assert.Equal(dbTransaction, connection.CurrentTransaction!.GetDbTransaction());
            Assert.Equal(transactionId, transaction.TransactionId);
        }

        Assert.Null(connection.CurrentTransaction);
    }

    [Theory, InlineData(true), InlineData(false)]
    public async Task BeginTransaction_closes_connection_when_DbTransaction_cannot_be_started(bool async)
    {
        using var connection = new BeginTransactionFailingRelationalConnection(
            CreateOptions(new FakeRelationalOptionsExtension().WithConnectionString("Database=FrodoLives")));

        var exception = async
            ? await Assert.ThrowsAsync<InvalidOperationException>(() => connection.BeginTransactionAsync())
            : Assert.Throws<InvalidOperationException>(() => connection.BeginTransaction());

        Assert.Same(connection.Exception, exception);
        Assert.Null(connection.CurrentTransaction);

        var dbConnection = connection.DbConnections[0];
        Assert.Equal(ConnectionState.Closed, dbConnection.State);
        Assert.Equal(1, dbConnection.OpenCount);
        Assert.Equal(1, dbConnection.CloseCount);
    }

    [Theory, InlineData(true), InlineData(false)]
    public async Task BeginTransaction_releases_connection_when_TransactionStarting_interceptor_throws(bool async)
    {
        var interceptor = new ThrowingTransactionInterceptor();
        using var dbConnection = new FakeDbConnection("Database=FrodoLives");
        using var context = FakeRelationalTestHelpers.Instance.CreateContext(
            new DbContextOptionsBuilder().UseFakeRelational(dbConnection).AddInterceptors(interceptor).Options);
        using var connection = new InterceptedRelationalConnection(context.GetService<RelationalConnectionDependencies>());

        connection.Open();

        var exception = async
            ? await Assert.ThrowsAsync<InvalidOperationException>(() => connection.BeginTransactionAsync())
            : Assert.Throws<InvalidOperationException>(() => connection.BeginTransaction());

        Assert.Same(interceptor.Exception, exception);
        Assert.Null(connection.CurrentTransaction);
        Assert.Equal(ConnectionState.Open, dbConnection.State);

        connection.Close();

        Assert.Equal(ConnectionState.Closed, dbConnection.State);
        Assert.Equal(1, dbConnection.OpenCount);
        Assert.Equal(1, dbConnection.CloseCount);
    }

    [Theory, InlineData(true), InlineData(false)]
    public async Task BeginTransaction_releases_connection_when_transaction_already_started(bool async)
    {
        using var connection = new FakeRelationalConnection(
            CreateOptions(new FakeRelationalOptionsExtension().WithConnectionString("Database=FrodoLives")));

        var transaction = async
            ? await connection.BeginTransactionAsync()
            : connection.BeginTransaction();

        var exception = async
            ? await Assert.ThrowsAsync<InvalidOperationException>(() => connection.BeginTransactionAsync())
            : Assert.Throws<InvalidOperationException>(() => connection.BeginTransaction());

        Assert.Equal(RelationalStrings.TransactionAlreadyStarted, exception.Message);
        Assert.Same(transaction, connection.CurrentTransaction);

        var dbConnection = connection.DbConnections[0];
        Assert.Equal(ConnectionState.Open, dbConnection.State);

        transaction.Dispose();

        Assert.Null(connection.CurrentTransaction);
        Assert.Equal(ConnectionState.Closed, dbConnection.State);
        Assert.Equal(1, dbConnection.OpenCount);
        Assert.Equal(1, dbConnection.CloseCount);
    }

    [Theory, InlineData(true), InlineData(false)]
    public async Task UseTransaction_releases_connection_when_TransactionUsed_interceptor_throws(bool async)
    {
        var interceptor = new ThrowingTransactionInterceptor();
        using var dbConnection = new FakeDbConnection("Database=FrodoLives");
        using var context = FakeRelationalTestHelpers.Instance.CreateContext(
            new DbContextOptionsBuilder().UseFakeRelational(dbConnection).AddInterceptors(interceptor).Options);
        using var connection = new InterceptedRelationalConnection(context.GetService<RelationalConnectionDependencies>());

        connection.Open();

        var dbTransaction = dbConnection.BeginTransaction();

        var exception = async
            ? await Assert.ThrowsAsync<InvalidOperationException>(() => connection.UseTransactionAsync(dbTransaction))
            : Assert.Throws<InvalidOperationException>(() => connection.UseTransaction(dbTransaction));

        Assert.Same(interceptor.Exception, exception);
        Assert.Null(connection.CurrentTransaction);
        Assert.Equal(ConnectionState.Open, dbConnection.State);

        connection.Close();

        Assert.Equal(ConnectionState.Closed, dbConnection.State);
        Assert.Equal(1, dbConnection.OpenCount);
        Assert.Equal(1, dbConnection.CloseCount);
    }

    [Theory, InlineData(true), InlineData(false)]
    public async Task BeginTransaction_does_not_close_externally_opened_connection_when_it_fails(bool async)
    {
        var interceptor = new ThrowingTransactionInterceptor();
        using var dbConnection = new FakeDbConnection("Database=FrodoLives", state: ConnectionState.Open);
        using var context = FakeRelationalTestHelpers.Instance.CreateContext(
            new DbContextOptionsBuilder().UseFakeRelational(dbConnection).AddInterceptors(interceptor).Options);
        using var connection = new InterceptedRelationalConnection(context.GetService<RelationalConnectionDependencies>());

        var exception = async
            ? await Assert.ThrowsAsync<InvalidOperationException>(() => connection.BeginTransactionAsync())
            : Assert.Throws<InvalidOperationException>(() => connection.BeginTransaction());

        Assert.Same(interceptor.Exception, exception);
        Assert.Null(connection.CurrentTransaction);
        Assert.Equal(ConnectionState.Open, dbConnection.State);
        Assert.Equal(0, dbConnection.OpenCount);
        Assert.Equal(0, dbConnection.CloseCount);
    }

    [Theory, InlineData(true), InlineData(false)]
    public async Task BeginTransaction_throws_original_exception_when_closing_the_connection_also_fails(bool async)
    {
        var interceptor = new ThrowingTransactionInterceptor();
        var closeInterceptor = new ThrowingCloseInterceptor();
        using var dbConnection = new FakeDbConnection("Database=FrodoLives");
        using var context = FakeRelationalTestHelpers.Instance.CreateContext(
            new DbContextOptionsBuilder().UseFakeRelational(dbConnection).AddInterceptors(interceptor, closeInterceptor).Options);
        using var connection = new InterceptedRelationalConnection(context.GetService<RelationalConnectionDependencies>());

        var exception = async
            ? await Assert.ThrowsAsync<InvalidOperationException>(() => connection.BeginTransactionAsync())
            : Assert.Throws<InvalidOperationException>(() => connection.BeginTransaction());

        Assert.Same(interceptor.Exception, exception);
        Assert.Equal(1, closeInterceptor.CloseAttempts);
        Assert.Null(connection.CurrentTransaction);
    }

    [Theory, InlineData(true), InlineData(false)]
    public async Task UseTransaction_throws_original_exception_when_closing_the_connection_also_fails(bool async)
    {
        var interceptor = new ThrowingTransactionInterceptor();
        var closeInterceptor = new ThrowingCloseInterceptor();
        using var dbConnection = new FakeDbConnection("Database=FrodoLives");
        using var context = FakeRelationalTestHelpers.Instance.CreateContext(
            new DbContextOptionsBuilder().UseFakeRelational(dbConnection).AddInterceptors(interceptor, closeInterceptor).Options);
        using var connection = new InterceptedRelationalConnection(context.GetService<RelationalConnectionDependencies>());

        var dbTransaction = dbConnection.BeginTransaction();

        var exception = async
            ? await Assert.ThrowsAsync<InvalidOperationException>(() => connection.UseTransactionAsync(dbTransaction))
            : Assert.Throws<InvalidOperationException>(() => connection.UseTransaction(dbTransaction));

        Assert.Same(interceptor.Exception, exception);
        Assert.Equal(1, closeInterceptor.CloseAttempts);
        Assert.Null(connection.CurrentTransaction);
    }

    [Theory, InlineData(true), InlineData(false)]
    public async Task BeginTransaction_disposes_DbTransaction_when_TransactionStarted_interceptor_throws(bool async)
    {
        var interceptor = new ThrowingTransactionStartedInterceptor();
        using var dbConnection = new FakeDbConnection("Database=FrodoLives");
        using var context = FakeRelationalTestHelpers.Instance.CreateContext(
            new DbContextOptionsBuilder().UseFakeRelational(dbConnection).AddInterceptors(interceptor).Options);
        using var connection = new InterceptedRelationalConnection(context.GetService<RelationalConnectionDependencies>());

        connection.Open();

        var exception = async
            ? await Assert.ThrowsAsync<InvalidOperationException>(() => connection.BeginTransactionAsync())
            : Assert.Throws<InvalidOperationException>(() => connection.BeginTransaction());

        Assert.Same(interceptor.Exception, exception);
        Assert.Null(connection.CurrentTransaction);
        Assert.Equal(ConnectionState.Open, dbConnection.State);
        Assert.Equal(1, Assert.Single(dbConnection.DbTransactions).DisposeCount);
        Assert.Null(dbConnection.ActiveTransaction);
    }

    [Theory, InlineData(true), InlineData(false)]
    public async Task BeginTransaction_throws_original_exception_when_disposing_the_DbTransaction_also_fails(bool async)
    {
        var interceptor = new ThrowingTransactionStartedInterceptor();
        using var dbConnection = new DisposeFailingTransactionDbConnection();
        using var context = FakeRelationalTestHelpers.Instance.CreateContext(
            new DbContextOptionsBuilder().UseFakeRelational(dbConnection).AddInterceptors(interceptor).Options);
        using var connection = new InterceptedRelationalConnection(context.GetService<RelationalConnectionDependencies>());

        var exception = async
            ? await Assert.ThrowsAsync<InvalidOperationException>(() => connection.BeginTransactionAsync())
            : Assert.Throws<InvalidOperationException>(() => connection.BeginTransaction());

        Assert.Same(interceptor.Exception, exception);
        Assert.Equal(1, dbConnection.DisposeAttempts);
        Assert.Null(connection.CurrentTransaction);
        Assert.Equal(ConnectionState.Closed, dbConnection.State);
        Assert.Equal(1, dbConnection.OpenCount);
        Assert.Equal(1, dbConnection.CloseCount);
    }

    [Theory, InlineData(true), InlineData(false)]
    public async Task Open_releases_connection_when_handling_ambient_transactions_throws(bool async)
    {
        using var connection = new FakeRelationalConnection(
            CreateOptions(new FakeRelationalOptionsExtension().WithConnectionString("Database=FrodoLives")));

        using (new TransactionScope(TransactionScopeAsyncFlowOption.Enabled))
        {
            connection.Open();

            using (new TransactionScope(TransactionScopeOption.Suppress, TransactionScopeAsyncFlowOption.Enabled))
            {
                var exception = async
                    ? await Assert.ThrowsAsync<InvalidOperationException>(() => connection.OpenAsync(default))
                    : Assert.Throws<InvalidOperationException>(() => connection.Open());

                Assert.Equal(RelationalStrings.PendingAmbientTransaction, exception.Message);
            }

            var dbConnection = connection.DbConnections[0];
            Assert.Equal(ConnectionState.Open, dbConnection.State);

            connection.Close();

            Assert.Equal(ConnectionState.Closed, dbConnection.State);
            Assert.Equal(1, dbConnection.OpenCount);
            Assert.Equal(1, dbConnection.CloseCount);
        }
    }

    private class BeginTransactionFailingRelationalConnection(IDbContextOptions options) : FakeRelationalConnection(options)
    {
        public InvalidOperationException Exception { get; } = new("Boom");

        protected override DbTransaction ConnectionBeginTransaction(IsolationLevel isolationLevel)
            => throw Exception;

        protected override ValueTask<DbTransaction> ConnectionBeginTransactionAsync(
            IsolationLevel isolationLevel,
            CancellationToken cancellationToken = default)
            => ValueTask.FromException<DbTransaction>(Exception);
    }

    private class InterceptedRelationalConnection(RelationalConnectionDependencies dependencies)
        : RelationalConnection(dependencies)
    {
        protected override DbConnection CreateDbConnection()
            => throw new NotImplementedException();
    }

    private class ThrowingTransactionInterceptor : DbTransactionInterceptor
    {
        public InvalidOperationException Exception { get; } = new("Boom");

        public override InterceptionResult<DbTransaction> TransactionStarting(
            DbConnection connection,
            TransactionStartingEventData eventData,
            InterceptionResult<DbTransaction> result)
            => throw Exception;

        public override ValueTask<InterceptionResult<DbTransaction>> TransactionStartingAsync(
            DbConnection connection,
            TransactionStartingEventData eventData,
            InterceptionResult<DbTransaction> result,
            CancellationToken cancellationToken = default)
            => ValueTask.FromException<InterceptionResult<DbTransaction>>(Exception);

        public override DbTransaction TransactionUsed(DbConnection connection, TransactionEventData eventData, DbTransaction result)
            => throw Exception;

        public override ValueTask<DbTransaction> TransactionUsedAsync(
            DbConnection connection,
            TransactionEventData eventData,
            DbTransaction result,
            CancellationToken cancellationToken = default)
            => ValueTask.FromException<DbTransaction>(Exception);
    }

    private class ThrowingTransactionStartedInterceptor : DbTransactionInterceptor
    {
        public InvalidOperationException Exception { get; } = new("Boom");

        public override DbTransaction TransactionStarted(DbConnection connection, TransactionEndEventData eventData, DbTransaction result)
            => throw Exception;

        public override ValueTask<DbTransaction> TransactionStartedAsync(
            DbConnection connection,
            TransactionEndEventData eventData,
            DbTransaction result,
            CancellationToken cancellationToken = default)
            => ValueTask.FromException<DbTransaction>(Exception);
    }

    private class DisposeFailingTransactionDbConnection() : FakeDbConnection("Database=FrodoLives")
    {
        public int DisposeAttempts { get; private set; }

        protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel)
            => new DisposeFailingDbTransaction(this);

        private class DisposeFailingDbTransaction(FakeDbConnection connection) : FakeDbTransaction(connection)
        {
            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    ((DisposeFailingTransactionDbConnection)Connection!).DisposeAttempts++;

                    throw new InvalidOperationException("Dispose failed");
                }
            }
        }
    }

    private class ThrowingCloseInterceptor : DbConnectionInterceptor
    {
        public int CloseAttempts { get; private set; }

        public override InterceptionResult ConnectionClosing(
            DbConnection connection,
            ConnectionEventData eventData,
            InterceptionResult result)
        {
            CloseAttempts++;

            throw new InvalidOperationException("Close failed");
        }

        public override ValueTask<InterceptionResult> ConnectionClosingAsync(
            DbConnection connection,
            ConnectionEventData eventData,
            InterceptionResult result)
        {
            CloseAttempts++;

            return ValueTask.FromException<InterceptionResult>(new InvalidOperationException("Close failed"));
        }
    }

    [Theory, InlineData(true), InlineData(false)]
    public async Task Commit_calls_Commit_on_DbTransaction(bool async)
    {
        using var connection = new FakeRelationalConnection(
            CreateOptions(new FakeRelationalOptionsExtension().WithConnectionString("Database=FrodoLives")));
        Assert.Equal(0, connection.DbConnections.Count);

        Assert.Null(connection.CurrentTransaction);

        using (var transaction = connection.BeginTransaction())
        {
            Assert.Same(transaction, connection.CurrentTransaction);

            Assert.Equal(1, connection.DbConnections.Count);
            var dbConnection = connection.DbConnections[0];

            Assert.Equal(1, dbConnection.DbTransactions.Count);
            var dbTransaction = dbConnection.DbTransactions[0];

            if (async)
            {
                await connection.CommitTransactionAsync();
            }
            else
            {
                connection.CommitTransaction();
            }

            Assert.Equal(1, dbTransaction.CommitCount);
        }

        Assert.Null(connection.CurrentTransaction);
    }

    [Theory, InlineData(true), InlineData(false)]
    public async Task Rollback_calls_Rollback_on_DbTransaction(bool async)
    {
        using var connection = new FakeRelationalConnection(
            CreateOptions(new FakeRelationalOptionsExtension().WithConnectionString("Database=FrodoLives")));
        Assert.Equal(0, connection.DbConnections.Count);

        Assert.Null(connection.CurrentTransaction);

        using (var transaction = connection.BeginTransaction())
        {
            Assert.Same(transaction, connection.CurrentTransaction);

            Assert.Equal(1, connection.DbConnections.Count);
            var dbConnection = connection.DbConnections[0];

            Assert.Equal(1, dbConnection.DbTransactions.Count);
            var dbTransaction = dbConnection.DbTransactions[0];

            if (async)
            {
                await connection.RollbackTransactionAsync();
            }
            else
            {
                connection.RollbackTransaction();
            }

            Assert.Equal(1, dbTransaction.RollbackCount);
        }

        Assert.Null(connection.CurrentTransaction);
    }

    [Fact]
    public void Can_create_new_connection_with_CommandTimeout()
    {
        using var connection = new FakeRelationalConnection(
            CreateOptions(
                new FakeRelationalOptionsExtension()
                    .WithConnectionString("Database=FrodoLives")
                    .WithCommandTimeout(99)));
        Assert.Equal(99, connection.CommandTimeout);
    }

    [Fact]
    public void Can_create_new_connection_with_CommandTimeout_set_to_zero()
    {
        using var connection = new FakeRelationalConnection(
            CreateOptions(
                new FakeRelationalOptionsExtension()
                    .WithConnectionString("Database=FrodoLives")
                    .WithCommandTimeout(0)));
        Assert.Equal(0, connection.CommandTimeout);
    }

    [Fact]
    public void Throws_if_create_new_connection_with_CommandTimeout_negative()
        => Assert.Throws<InvalidOperationException>(() => new FakeRelationalOptionsExtension()
            .WithConnectionString("Database=FrodoLives")
            .WithCommandTimeout(-1));

    [Fact]
    public void Can_set_CommandTimeout()
    {
        using var connection = new FakeRelationalConnection(
            CreateOptions(new FakeRelationalOptionsExtension().WithConnectionString("Database=FrodoLives")));
        connection.CommandTimeout = 88;

        Assert.Equal(88, connection.CommandTimeout);
    }

    [Fact]
    public void Can_set_CommandTimeout_to_zero()
    {
        using var connection = new FakeRelationalConnection(
            CreateOptions(new FakeRelationalOptionsExtension().WithConnectionString("Database=FrodoLives")));
        connection.CommandTimeout = 0;

        Assert.Equal(0, connection.CommandTimeout);
    }

    [Fact]
    public void Throws_if_CommandTimeout_out_of_range()
    {
        using var connection = new FakeRelationalConnection(
            CreateOptions(new FakeRelationalOptionsExtension().WithConnectionString("Database=FrodoLives")));
        Assert.Throws<ArgumentException>(() => connection.CommandTimeout = -1);
    }

    [Fact]
    public void Throws_if_no_relational_store_configured()
        => Assert.Equal(
            RelationalStrings.NoProviderConfigured,
            Assert.Throws<InvalidOperationException>(() => new FakeRelationalConnection(CreateOptions())).Message);

    [Fact]
    public void Throws_if_multiple_relational_stores_configured()
        => Assert.Equal(
            RelationalStrings.MultipleProvidersConfigured,
            Assert.Throws<InvalidOperationException>(() => new FakeRelationalConnection(
                CreateOptions(
                    new FakeRelationalOptionsExtension(),
                    new AnotherFakeRelationalOptionsExtension()))).Message);

    private class AnotherFakeRelationalOptionsExtension : RelationalOptionsExtension
    {
        private DbContextOptionsExtensionInfo? _info;

        public AnotherFakeRelationalOptionsExtension()
        {
        }

        protected AnotherFakeRelationalOptionsExtension(AnotherFakeRelationalOptionsExtension copyFrom)
            : base(copyFrom)
        {
        }

        public override DbContextOptionsExtensionInfo Info
            => _info ??= new ExtensionInfo(this);

        protected override RelationalOptionsExtension Clone()
            => new AnotherFakeRelationalOptionsExtension(this);

        public override void ApplyServices(IServiceCollection services)
            => AddEntityFrameworkRelationalDatabase(services);

        public static IServiceCollection AddEntityFrameworkRelationalDatabase(IServiceCollection serviceCollection)
        {
            var builder = new EntityFrameworkRelationalServicesBuilder(serviceCollection);

            builder.TryAddCoreServices();

            return serviceCollection;
        }

        private sealed class ExtensionInfo(IDbContextOptionsExtension extension) : RelationalExtensionInfo(extension)
        {
            public override void PopulateDebugInfo(IDictionary<string, string> debugInfo)
            {
            }
        }
    }

    [Fact]
    public void Puts_connection_string_on_connection_if_both_are_specified()
    {
        var connection = new FakeRelationalConnection(
            CreateOptions(
                new FakeRelationalOptionsExtension()
                    .WithConnection(new FakeDbConnection("Database=FrodoLives"))
                    .WithConnectionString("Database=SamLives")));

        Assert.Equal("Database=SamLives", connection.DbConnection.ConnectionString);
    }

    [Fact]
    public void Throws_when_commit_is_called_without_active_transaction()
    {
        using var connection = new FakeRelationalConnection(
            CreateOptions(new FakeRelationalOptionsExtension().WithConnectionString("Database=FrodoLives")));
        Assert.Equal(0, connection.DbConnections.Count);

        Assert.Equal(
            RelationalStrings.NoActiveTransaction,
            Assert.Throws<InvalidOperationException>(connection.CommitTransaction).Message);
    }

    [Fact]
    public void Throws_when_rollback_is_called_without_active_transaction()
    {
        using var connection = new FakeRelationalConnection(
            CreateOptions(new FakeRelationalOptionsExtension().WithConnectionString("Database=FrodoLives")));
        Assert.Equal(0, connection.DbConnections.Count);

        Assert.Equal(
            RelationalStrings.NoActiveTransaction,
            Assert.Throws<InvalidOperationException>(connection.RollbackTransaction).Message);
    }

    [Fact]
    public void Throws_when_changing_DbConnection_if_current_is_open_and_owned()
    {
        using var connection = new FakeRelationalConnection(
            CreateOptions(new FakeRelationalOptionsExtension().WithConnectionString("Database=FrodoLives")));
        Assert.Equal(0, connection.DbConnections.Count);

        connection.Open();

        Assert.Equal(
            RelationalStrings.CannotChangeWhenOpen,
            Assert.Throws<InvalidOperationException>(() => connection.DbConnection = new FakeDbConnection("Fake")).Message);
    }

    [Fact]
    public void Disposes_when_changing_DbConnection_if_current_is_owned_and_not_open()
    {
        using var connection = new FakeRelationalConnection(
            CreateOptions(new FakeRelationalOptionsExtension().WithConnectionString("Database=FrodoLives")));
        Assert.Equal(0, connection.DbConnections.Count);

        var dbConnection = connection.DbConnection;

        Assert.Raises<EventArgs>(
            h => dbConnection.Disposed += h.Invoke,
            h => dbConnection.Disposed -= h.Invoke,
            () => connection.DbConnection = new FakeDbConnection("Fake"));
    }

    [Fact]
    public void Does_not_dispose_when_changing_DbConnection_if_current_is_open_and_not_owned()
    {
        using var connection = new FakeRelationalConnection();
        Assert.Equal(0, connection.DbConnections.Count);

        var dbConnection = new FakeDbConnection("Database=FrodoLives");
        connection.DbConnection = dbConnection;
        connection.Open();

        connection.DbConnection = new FakeDbConnection("Database=FrodoLives");

        Assert.Equal(ConnectionState.Open, dbConnection.State);
    }

    [Fact]
    public async Task Reports_command_diagnostic_on_cancellation()
    {
        var exception = new OperationCanceledException();

        var connection = new FakeRelationalConnection(
            CreateOptions(new FakeRelationalOptionsExtension().WithConnectionString("Database=FrodoLives")));

        var diagnostics = connection.ConnectionDiagnosticEvents;

        await Assert.ThrowsAsync<OperationCanceledException>(async () => await connection.OpenAsync(new CancellationToken(canceled: true)));

        Assert.Collection(
            diagnostics,
            d => Assert.Equal(RelationalEventId.ConnectionCreating.Name, d.Item1),
            d => Assert.Equal(RelationalEventId.ConnectionCreated.Name, d.Item1),
            d => Assert.Equal(RelationalEventId.ConnectionOpening.Name, d.Item1),
            d =>
            {
                Assert.Equal(RelationalEventId.ConnectionCanceled.Name, d.Item1);
                var eventData = (ConnectionEndEventData)d.Item2;
                Assert.Same(connection.DbConnection, eventData.Connection);
                Assert.True(eventData.IsAsync);
            });
    }

    [Theory]
    [InlineData(typeof(IDbCommandInterceptor), typeof(Diagnostics.Internal.DbCommandInterceptorAggregator))]
    [InlineData(typeof(IDbConnectionInterceptor), typeof(Diagnostics.Internal.DbConnectionInterceptorAggregator))]
    [InlineData(typeof(IDbTransactionInterceptor), typeof(Diagnostics.Internal.DbTransactionInterceptorAggregator))]
    [InlineData(typeof(ISaveChangesInterceptor), typeof(Diagnostics.Internal.SaveChangesInterceptorAggregator))]
    [InlineData(typeof(IIdentityResolutionInterceptor), typeof(Diagnostics.Internal.IdentityResolutionInterceptorAggregator))]
    [InlineData(typeof(IMaterializationInterceptor), typeof(Diagnostics.Internal.MaterializationInterceptorAggregator))]
    [InlineData(typeof(IQueryExpressionInterceptor), typeof(Diagnostics.Internal.QueryExpressionInterceptorAggregator))]
    public void Interceptor_aggregators_implement_all_interface_methods(Type interceptorType, Type aggregatorType)
    {
        var compositeType = Assert.Single(
            aggregatorType.GetNestedTypes(BindingFlags.NonPublic), interceptorType.IsAssignableFrom);

        Assert.All(
            compositeType.GetInterfaceMap(interceptorType).TargetMethods,
            method => Assert.Equal(compositeType, method.DeclaringType));
    }

    [Theory]
    [InlineData(false, 1, false)]
    [InlineData(false, 2, false)]
    [InlineData(true, 1, false)]
    [InlineData(true, 2, false)]
    [InlineData(true, 1, true)]
    [InlineData(true, 2, true)]
    public async Task Reports_connection_cancellation_to_interceptors(bool async, int interceptorCount, bool cancelWhileOpening)
    {
        var callbacks = new List<CancellationInterceptor>();
        var interceptors = Enumerable.Range(0, interceptorCount).Select(_ => new CancellationInterceptor(callbacks)).ToArray();
        using var cancellationTokenSource = new CancellationTokenSource();
        using var dbConnection = new CancelingDbConnection(cancelWhileOpening ? cancellationTokenSource : null);
        using var context = FakeRelationalTestHelpers.Instance.CreateContext(
            new DbContextOptionsBuilder().UseFakeRelational(dbConnection).AddInterceptors(interceptors).Options);
        using var connection = new CancelingRelationalConnection(
            context.GetService<RelationalConnectionDependencies>());

        var exception = async
            ? await Assert.ThrowsAsync<OperationCanceledException>(() => connection.OpenAsync(cancellationTokenSource.Token))
            : Assert.Throws<OperationCanceledException>(() => connection.Open());

        Assert.Same(dbConnection.Exception, exception);
        Assert.Equal(ConnectionState.Closed, dbConnection.State);
        Assert.Equal(interceptors, callbacks);
        foreach (var interceptor in interceptors)
        {
            Assert.Equal(async, interceptor.AsyncCalled);
            Assert.NotEqual(async, interceptor.SyncCalled);
            Assert.Equal(async ? cancellationTokenSource.Token : default, interceptor.CancellationToken);
            var eventData = Assert.IsType<ConnectionEndEventData>(interceptor.EventData);
            Assert.Equal(async, eventData.IsAsync);
            Assert.Same(dbConnection, eventData.Connection);
            Assert.Same(context, eventData.Context);
            Assert.Equal(connection.ConnectionId, eventData.ConnectionId);
            Assert.Same(interceptors[0].EventData, eventData);
        }
    }

    private class CancelingRelationalConnection(RelationalConnectionDependencies dependencies)
        : RelationalConnection(dependencies)
    {
        protected override DbConnection CreateDbConnection()
            => throw new NotImplementedException();
    }

    private class CancelingDbConnection(CancellationTokenSource? cancellationTokenSource) : FakeDbConnection("Database=FrodoLives")
    {
        public OperationCanceledException Exception { get; } = new();

        public override void Open()
            => throw Exception;

        public override Task OpenAsync(CancellationToken cancellationToken)
        {
            cancellationTokenSource?.Cancel();
            return Task.FromException(Exception);
        }
    }

    private class CancellationInterceptor(List<CancellationInterceptor> callbacks) : DbConnectionInterceptor
    {
        public bool SyncCalled { get; private set; }
        public bool AsyncCalled { get; private set; }
        public CancellationToken CancellationToken { get; private set; }
        public ConnectionEndEventData? EventData { get; private set; }

        public override void ConnectionCanceled(DbConnection connection, ConnectionEndEventData eventData)
        {
            Assert.Same(connection, eventData.Connection);
            SyncCalled = true;
            EventData = eventData;
            callbacks.Add(this);
        }

        public override async Task ConnectionCanceledAsync(
            DbConnection connection,
            ConnectionEndEventData eventData,
            CancellationToken cancellationToken = default)
        {
            await Task.Yield();
            Assert.Same(connection, eventData.Connection);
            AsyncCalled = true;
            CancellationToken = cancellationToken;
            EventData = eventData;
            callbacks.Add(this);
        }

        public override void ConnectionFailed(DbConnection connection, ConnectionErrorEventData eventData)
            => Assert.Fail("Cancellation should not be reported as a failure.");

        public override Task ConnectionFailedAsync(
            DbConnection connection,
            ConnectionErrorEventData eventData,
            CancellationToken cancellationToken = default)
        {
            Assert.Fail("Cancellation should not be reported as a failure.");
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task HandleTransactionCompleted_with_concurrent_ClearTransactions_is_thread_safe()
    {
        // This test verifies the fix for the race condition where HandleTransactionCompleted
        // could be called on a different thread while ClearTransactions is executing.

        // Test with scope.Complete() before ResetState()
        for (var i = 0; i < Environment.ProcessorCount; i++)
        {
            var connection = new FakeRelationalConnection(
                CreateOptions(new FakeRelationalOptionsExtension().WithConnectionString("Database=ConcurrencyTest")));

            var scope = new TransactionScope();
            connection.Open();
            scope.Complete();

            // Start the reset task first, which will yield and then try to reset
            var resetTask = Task.Run(async () =>
            {
                await Task.Yield();
                // ResetState calls ClearTransactions which might race with HandleTransactionCompleted
                ((IResettableService)connection).ResetState();
            });

            // Dispose the scope on the main thread, which will trigger the TransactionCompleted event
            // The event handler (HandleTransactionCompleted) may execute on a different thread and race
            // with the ClearTransactions call in resetTask
            scope.Dispose();

            await resetTask;
        }

        // Test with ResetState() before scope.Complete()
        for (var i = 0; i < Environment.ProcessorCount; i++)
        {
            var connection = new FakeRelationalConnection(
                CreateOptions(new FakeRelationalOptionsExtension().WithConnectionString("Database=ConcurrencyTest")));

            var scope = new TransactionScope();
            connection.Open();

            // Start the reset task first
            var resetTask = Task.Run(async () =>
            {
                // Small delay to increase chance of race condition
                await Task.Yield();

                // ResetState calls ClearTransactions which might race with HandleTransactionCompleted
                ((IResettableService)connection).ResetState();
            });

            // Complete and dispose the scope, which will trigger the TransactionCompleted event
            scope.Complete();
            scope.Dispose();

            await resetTask;
        }
    }

    private static IDbContextOptions CreateOptions(params RelationalOptionsExtension[] optionsExtensions)
    {
        var optionsBuilder = new DbContextOptionsBuilder();

        foreach (var optionsExtension in optionsExtensions)
        {
            ((IDbContextOptionsBuilderInfrastructure)optionsBuilder).AddOrUpdateExtension(optionsExtension);
        }

        return optionsBuilder.Options;
    }

    private class FakeLoggingOptions(bool sensitiveDataLoggingEnabled, bool detailedErrorsEnabled = false) : ILoggingOptions
    {
        public void Initialize(IDbContextOptions options)
        {
        }

        public void Validate(IDbContextOptions options)
        {
        }

        public bool IsSensitiveDataLoggingEnabled { get; } = sensitiveDataLoggingEnabled;
        public bool IsSensitiveDataLoggingWarned { get; set; }

        public bool DetailedErrorsEnabled { get; } = detailedErrorsEnabled;

        public WarningsConfiguration WarningsConfiguration
            => null!;

        public virtual bool ShouldWarnForStringEnumValueInJson(Type enumType)
            => true;
    }
}
