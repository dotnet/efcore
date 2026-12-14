// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.TestUtilities.FakeProvider;

// ReSharper disable InconsistentNaming
namespace Microsoft.EntityFrameworkCore.Infrastructure;

public class RelationalExceptionLoggingTest
{
    private static readonly EventId[] FailureEventIds =
    [
        RelationalEventId.CommandError,
        RelationalEventId.ConnectionError,
        RelationalEventId.TransactionError,
        RelationalEventId.BatchExecutorFailedToRollbackToSavepoint,
        RelationalEventId.BatchExecutorFailedToReleaseSavepoint
    ];

    [Theory, InlineData(false), InlineData(true)]
    public void Failure_events_include_exception_only_when_exception_logging_enabled(bool exceptionLoggingEnabled)
    {
        using var loggerFactory = new ListLoggerFactory();
        var simpleLogMessages = new List<string>();
        var dbConnection = new FakeDbConnection("Database=Fake");
        using var context = new DbContext(
            new DbContextOptionsBuilder()
                .UseFakeRelational(dbConnection)
                .UseLoggerFactory(loggerFactory)
                .LogTo(simpleLogMessages.Add, FailureEventIds)
                .EnableExceptionLogging(exceptionLoggingEnabled)
                .Options);

        var services = ((IInfrastructure<IServiceProvider>)context).Instance;
        var connection = services.GetRequiredService<IRelationalConnection>();
        var exception = new InvalidOperationException("Transient failure detail");

        services.GetRequiredService<IRelationalCommandDiagnosticsLogger>().CommandError(
            connection,
            new FakeDbCommand(),
            "SELECT 1",
            context,
            DbCommandMethod.ExecuteNonQuery,
            Guid.NewGuid(),
            connection.ConnectionId,
            exception,
            DateTimeOffset.UtcNow,
            TimeSpan.Zero,
            CommandSource.Unknown);

        services.GetRequiredService<IRelationalConnectionDiagnosticsLogger>().ConnectionError(
            connection, exception, DateTimeOffset.UtcNow, TimeSpan.Zero, logErrorAsDebug: false);

        services.GetRequiredService<IDiagnosticsLogger<DbLoggerCategory.Database.Transaction>>().TransactionError(
            connection, new FakeDbTransaction(dbConnection), Guid.NewGuid(), "Commit", exception, DateTimeOffset.UtcNow, TimeSpan.Zero);

        var updateLogger = services.GetRequiredService<IDiagnosticsLogger<DbLoggerCategory.Update>>();
        updateLogger.BatchExecutorFailedToRollbackToSavepoint(typeof(DbContext), exception);
        updateLogger.BatchExecutorFailedToReleaseSavepoint(typeof(DbContext), exception);

        foreach (var eventId in FailureEventIds)
        {
            var entry = Assert.Single(loggerFactory.Log, _ => _.Id == eventId);
            if (exceptionLoggingEnabled)
            {
                Assert.Same(exception, entry.Exception);
            }
            else
            {
                Assert.Null(entry.Exception);
            }

            Assert.DoesNotContain(exception.Message, entry.Message);
        }

        Assert.Equal(FailureEventIds.Length, simpleLogMessages.Count);
        Assert.All(simpleLogMessages, _ => Assert.Equal(exceptionLoggingEnabled, _.Contains(exception.Message)));
    }
}
