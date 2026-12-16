// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Data;
using Microsoft.EntityFrameworkCore.TestUtilities.FakeProvider;

namespace Microsoft.EntityFrameworkCore.Update;

public class BatchExecutorTest
{
    [Theory, InlineData(true), InlineData(false)]
    public async Task ExecuteAsync_calls_Commit_if_no_transaction(bool async)
    {
        using var context = new TestContext();
        var connection = SetupConnection(context);

        await context.AddAsync(new Foo { Id = "1" });
        await context.AddAsync(new Bar { Id = "1" });

        if (async)
        {
            await context.SaveChangesAsync();
        }
        else
        {
            context.SaveChanges();
        }

        Assert.Equal(1, connection.DbTransactions.Single().CommitCount);
    }

    [Theory, InlineData(true), InlineData(false)]
    public async Task ExecuteAsync_does_not_call_Commit_if_existing_transaction(bool async)
    {
        using var context = new TestContext();
        var connection = SetupConnection(context);
        var transaction = new FakeDbTransaction(connection);
        context.Database.UseTransaction(transaction);

        await context.AddAsync(
            new Foo { Id = "1" });

        if (async)
        {
            await context.SaveChangesAsync();
        }
        else
        {
            context.SaveChanges();
        }

        Assert.Empty(connection.DbTransactions);
        Assert.Equal(0, transaction.CommitCount);
    }

    [Theory, InlineData(true), InlineData(false)]
    public async Task ExecuteAsync_leaves_connection_opened_by_caller_open_if_transaction_cannot_be_started(bool async)
    {
        using var context = new TestContext();
        var connection = new BeginTransactionFailingDbConnection();
        ((FakeRelationalConnection)context.GetService<IRelationalConnection>()).UseConnection(connection);

        context.Database.OpenConnection();

        await context.AddAsync(new Foo { Id = "1" });
        await context.AddAsync(new Bar { Id = "1" });

        var exception = async
            ? await Assert.ThrowsAsync<InvalidOperationException>(() => context.SaveChangesAsync())
            : Assert.Throws<InvalidOperationException>(() => context.SaveChanges());

        Assert.Same(connection.Exception, exception);
        Assert.Equal(ConnectionState.Open, connection.State);
        Assert.Equal(0, connection.CloseCount);

        context.Database.CloseConnection();

        Assert.Equal(ConnectionState.Closed, connection.State);
        Assert.Equal(1, connection.OpenCount);
        Assert.Equal(1, connection.CloseCount);
    }

    private class BeginTransactionFailingDbConnection() : FakeDbConnection("A=B")
    {
        public InvalidOperationException Exception { get; } = new("Boom");

        protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel)
            => throw Exception;
    }

    private static FakeDbConnection SetupConnection(TestContext context)
    {
        var dataReader = new FakeDbDataReader(
            ["RowsAffected"], [new object[] { 1 }]);

        var connection = new FakeDbConnection(
            "A=B", new FakeCommandExecutor(
                executeReader: (c, b) => dataReader,
                executeReaderAsync: (c, b, ct) => Task.FromResult<DbDataReader>(dataReader)));

        ((FakeRelationalConnection)context.GetService<IRelationalConnection>()).UseConnection(connection);
        return connection;
    }

    private class TestContext() : DbContext(FakeRelationalTestHelpers.Instance.CreateOptions(_serviceProvider))
    {
        private static readonly IServiceProvider _serviceProvider
            = FakeRelationalOptionsExtension.AddEntityFrameworkRelationalDatabase(
                    new ServiceCollection())
                .BuildServiceProvider(validateScopes: true);

        public DbSet<Foo> Foos { get; set; } = null!;
        public DbSet<Bar> Bars { get; set; } = null!;
    }

    private class Foo
    {
        public string Id { get; set; } = null!;
    }

    private class Bar
    {
        public string Id { get; set; } = null!;
    }
}
