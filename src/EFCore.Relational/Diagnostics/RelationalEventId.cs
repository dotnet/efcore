// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Diagnostics;

/// <summary>
///     Event IDs for relational events that correspond to messages logged to an <see cref="ILogger" />
///     and events sent to a <see cref="DiagnosticSource" />.
/// </summary>
/// <remarks>
///     <para>
///         These IDs are also used with <see cref="WarningsConfigurationBuilder" /> to configure the
///         behavior of warnings.
///     </para>
///     <para>
///         See <see href="https://aka.ms/efcore-docs-diagnostics">Logging, events, and diagnostics</see> for more information and examples.
///     </para>
/// </remarks>
public static class RelationalEventId
{
    // Warning: These values must not change between releases.
    // Only add new values to the end of sections, never in the middle.
    // Try to use <Noun><Verb> naming and be consistent with existing names.
    private enum Id
    {
        // Connection events
        ConnectionOpening = CoreEventId.RelationalBaseId,
        ConnectionOpened = CoreEventId.RelationalBaseId + 1,
        ConnectionClosing = CoreEventId.RelationalBaseId + 2,
        ConnectionClosed = CoreEventId.RelationalBaseId + 3,
        ConnectionError = CoreEventId.RelationalBaseId + 4,
        ConnectionCreating = CoreEventId.RelationalBaseId + 5,
        ConnectionCreated = CoreEventId.RelationalBaseId + 6,
        ConnectionDisposing = CoreEventId.RelationalBaseId + 7,
        ConnectionDisposed = CoreEventId.RelationalBaseId + 8,
        ConnectionCanceled = CoreEventId.RelationalBaseId + 9,

        // Command events
        CommandExecuting = CoreEventId.RelationalBaseId + 100,
        CommandExecuted = CoreEventId.RelationalBaseId + 101,
        CommandError = CoreEventId.RelationalBaseId + 102,
        CommandCreating = CoreEventId.RelationalBaseId + 103,
        CommandCreated = CoreEventId.RelationalBaseId + 104,
        CommandCanceled = CoreEventId.RelationalBaseId + 105,
        CommandInitialized = CoreEventId.RelationalBaseId + 106,

        // Transaction events
        TransactionStarted = CoreEventId.RelationalBaseId + 200,
        TransactionUsed = CoreEventId.RelationalBaseId + 201,
        TransactionCommitted = CoreEventId.RelationalBaseId + 202,
        TransactionRolledBack = CoreEventId.RelationalBaseId + 203,
        TransactionDisposed = CoreEventId.RelationalBaseId + 204,
        TransactionError = CoreEventId.RelationalBaseId + 205,
        AmbientTransactionWarning = CoreEventId.RelationalBaseId + 206,
        AmbientTransactionEnlisted = CoreEventId.RelationalBaseId + 207,
        ExplicitTransactionEnlisted = CoreEventId.RelationalBaseId + 208,
        TransactionStarting = CoreEventId.RelationalBaseId + 209,
        TransactionCommitting = CoreEventId.RelationalBaseId + 210,
        TransactionRollingBack = CoreEventId.RelationalBaseId + 211,
        CreatingTransactionSavepoint = CoreEventId.RelationalBaseId + 212,
        CreatedTransactionSavepoint = CoreEventId.RelationalBaseId + 213,
        RollingBackToTransactionSavepoint = CoreEventId.RelationalBaseId + 214,
        RolledBackToTransactionSavepoint = CoreEventId.RelationalBaseId + 215,
        ReleasingTransactionSavepoint = CoreEventId.RelationalBaseId + 216,
        ReleasedTransactionSavepoint = CoreEventId.RelationalBaseId + 217,

        // DataReader events
        DataReaderDisposing = CoreEventId.RelationalBaseId + 300,
        DataReaderClosing = CoreEventId.RelationalBaseId + 301,

        // Migrations events
        MigrateUsingConnection = CoreEventId.RelationalBaseId + 400,
        MigrationReverting = CoreEventId.RelationalBaseId + 401,
        MigrationApplying = CoreEventId.RelationalBaseId + 402,
        MigrationGeneratingDownScript = CoreEventId.RelationalBaseId + 403,
        MigrationGeneratingUpScript = CoreEventId.RelationalBaseId + 404,
        MigrationsNotApplied = CoreEventId.RelationalBaseId + 405,
        MigrationsNotFound = CoreEventId.RelationalBaseId + 406,
        MigrationAttributeMissingWarning = CoreEventId.RelationalBaseId + 407,
        ColumnOrderIgnoredWarning = CoreEventId.RelationalBaseId + 408,
        PendingModelChangesWarning = CoreEventId.RelationalBaseId + 409,
        NonTransactionalMigrationOperationWarning = CoreEventId.RelationalBaseId + 410,
        AcquiringMigrationLock = CoreEventId.RelationalBaseId + 411,
        MigrationsUserTransactionWarning = CoreEventId.RelationalBaseId + 412,
        ModelSnapshotNotFound = CoreEventId.RelationalBaseId + 413,
        OldMigrationVersionWarning = CoreEventId.RelationalBaseId + 414,
        EntitySplittingFragmentOptionalityChangedWarning = CoreEventId.RelationalBaseId + 415,

        // Query events
        QueryClientEvaluationWarning = CoreEventId.RelationalBaseId + 500,
        QueryPossibleUnintendedUseOfEqualsWarning = CoreEventId.RelationalBaseId + 501,

        // ReSharper disable twice InconsistentNaming
        Obsolete_QueryPossibleExceptionWithAggregateOperatorWarning = CoreEventId.RelationalBaseId + 502,
        Obsolete_ValueConversionSqlLiteralWarning = CoreEventId.RelationalBaseId + 503,
        MultipleCollectionIncludeWarning = CoreEventId.RelationalBaseId + 504,
        NonQueryOperationFailed = CoreEventId.RelationalBaseId + 505,
        ExecuteDeleteFailed = CoreEventId.RelationalBaseId + 506,
        ExecuteUpdateFailed = CoreEventId.RelationalBaseId + 507,
        ProviderValueConvertedInQueryWarning = CoreEventId.RelationalBaseId + 508,
        ProviderValueComparedInQueryWarning = CoreEventId.RelationalBaseId + 509,

        // Model validation events
        ModelValidationKeyDefaultValueWarning = CoreEventId.RelationalBaseId + 600,
        BoolWithDefaultWarning = CoreEventId.RelationalBaseId + 601,
        AllIndexPropertiesNotMappedToAnyTable = CoreEventId.RelationalBaseId + 602,
        IndexPropertiesBothMappedAndNotMappedToTable = CoreEventId.RelationalBaseId + 603,
        IndexPropertiesMappedToNonOverlappingTables = CoreEventId.RelationalBaseId + 604,
        ForeignKeyPropertiesMappedToUnrelatedTables = CoreEventId.RelationalBaseId + 605,
        OptionalDependentWithoutIdentifyingPropertyWarning = CoreEventId.RelationalBaseId + 606,
        DuplicateColumnOrders = CoreEventId.RelationalBaseId + 607,
        ForeignKeyTpcPrincipalWarning = CoreEventId.RelationalBaseId + 608,
        TpcStoreGeneratedIdentityWarning = CoreEventId.RelationalBaseId + 609,
        KeyPropertiesNotMappedToTable = CoreEventId.RelationalBaseId + 610,
        StoredProcedureConcurrencyTokenNotMapped = CoreEventId.RelationalBaseId + 611,
        TriggerOnNonRootTphEntity = CoreEventId.RelationalBaseId + 612,
        OwnedEntityMappedToJsonCollectionWarning = CoreEventId.RelationalBaseId + 613,

        // Update events
        BatchReadyForExecution = CoreEventId.RelationalBaseId + 700,
        BatchSmallerThanMinBatchSize = CoreEventId.RelationalBaseId + 701,
        BatchExecutorFailedToRollbackToSavepoint = CoreEventId.RelationalBaseId + 702,
        BatchExecutorFailedToReleaseSavepoint = CoreEventId.RelationalBaseId + 703,
        OptionalDependentWithAllNullPropertiesWarning = CoreEventId.RelationalBaseId + 704,
        UnexpectedTrailingResultSetWhenSaving = CoreEventId.RelationalBaseId + 705,
    }

    private static readonly string _connectionPrefix = DbLoggerCategory.Database.Connection.Name + ".";

    private static EventId MakeConnectionId(Id id)
        => new((int)id, _connectionPrefix + id);

    /// <summary>
    ///     A database connection is opening.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Database.Connection" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="ConnectionEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId ConnectionOpening = MakeConnectionId(Id.ConnectionOpening);

    /// <summary>
    ///     A database connection has been opened.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Database.Connection" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="ConnectionEndEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId ConnectionOpened = MakeConnectionId(Id.ConnectionOpened);

    /// <summary>
    ///     A database connection is closing.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Database.Connection" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="ConnectionEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId ConnectionClosing = MakeConnectionId(Id.ConnectionClosing);

    /// <summary>
    ///     A database connection has been closed.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Database.Connection" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="ConnectionEndEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId ConnectionClosed = MakeConnectionId(Id.ConnectionClosed);

    /// <summary>
    ///     A database connection is going to be disposed. This event is only triggered when Entity Framework is responsible for
    ///     disposing the connection.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Database.Connection" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="ConnectionEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId ConnectionDisposing = MakeConnectionId(Id.ConnectionDisposing);

    /// <summary>
    ///     A database connection has been disposed. This event is only triggered when Entity Framework is responsible for
    ///     disposing the connection.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Database.Connection" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="ConnectionEndEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId ConnectionDisposed = MakeConnectionId(Id.ConnectionDisposed);

    /// <summary>
    ///     An error occurred while opening or using a database connection.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Database.Connection" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="ConnectionErrorEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId ConnectionError = MakeConnectionId(Id.ConnectionError);

    /// <summary>
    ///     A <see cref="DbConnection" /> open operation has been canceled.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Database.Connection" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="ConnectionEndEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId ConnectionCanceled = MakeConnectionId(Id.ConnectionCanceled);

    /// <summary>
    ///     A <see cref="DbConnection" /> is about to be created by EF.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Database.Connection" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="ConnectionCreatingEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId ConnectionCreating = MakeConnectionId(Id.ConnectionCreating);

    /// <summary>
    ///     A <see cref="DbConnection" /> has been created by EF.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Database.Connection" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="ConnectionCreatedEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId ConnectionCreated = MakeConnectionId(Id.ConnectionCreated);

    private static readonly string _sqlPrefix = DbLoggerCategory.Database.Command.Name + ".";

    private static EventId MakeCommandId(Id id)
        => new((int)id, _sqlPrefix + id);

    /// <summary>
    ///     A <see cref="DbCommand" /> has been canceled.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Database.Command" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="CommandEndEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId CommandCanceled = MakeCommandId(Id.CommandCanceled);

    /// <summary>
    ///     A <see cref="DbCommand" /> is being created.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Database.Command" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="CommandCorrelatedEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId CommandCreating = MakeCommandId(Id.CommandCreating);

    /// <summary>
    ///     A <see cref="DbCommand" /> has been created.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Database.Command" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="CommandEndEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId CommandCreated = MakeCommandId(Id.CommandCreated);

    /// <summary>
    ///     A <see cref="DbCommand" /> has been initialized with command text and other parameters.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Database.Command" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="CommandEndEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId CommandInitialized = MakeCommandId(Id.CommandInitialized);

    /// <summary>
    ///     A database command is executing.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Database.Command" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="CommandEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId CommandExecuting = MakeCommandId(Id.CommandExecuting);

    /// <summary>
    ///     A database command has been executed.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Database.Command" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="CommandExecutedEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId CommandExecuted = MakeCommandId(Id.CommandExecuted);

    /// <summary>
    ///     An error occurred while a database command was executing.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Database.Command" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="CommandErrorEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId CommandError = MakeCommandId(Id.CommandError);

    private static readonly string _transactionPrefix = DbLoggerCategory.Database.Transaction.Name + ".";

    private static EventId MakeTransactionId(Id id)
        => new((int)id, _transactionPrefix + id);

    /// <summary>
    ///     A database transaction has been started.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Database.Transaction" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="TransactionEndEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId TransactionStarted = MakeTransactionId(Id.TransactionStarted);

    /// <summary>
    ///     A database transaction is starting.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Database.Transaction" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="TransactionStartingEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId TransactionStarting = MakeTransactionId(Id.TransactionStarting);

    /// <summary>
    ///     Entity Framework started using an already existing database transaction.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Database.Transaction" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="TransactionEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId TransactionUsed = MakeTransactionId(Id.TransactionUsed);

    /// <summary>
    ///     A database transaction is being committed.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Database.Transaction" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="TransactionEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId TransactionCommitting = MakeTransactionId(Id.TransactionCommitting);

    /// <summary>
    ///     A database transaction has been committed.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Database.Transaction" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="TransactionEndEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId TransactionCommitted = MakeTransactionId(Id.TransactionCommitted);

    /// <summary>
    ///     A database transaction is being rolled back.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Database.Transaction" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="TransactionEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId TransactionRollingBack = MakeTransactionId(Id.TransactionRollingBack);

    /// <summary>
    ///     A database transaction has been rolled back.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Database.Transaction" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="TransactionEndEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId TransactionRolledBack = MakeTransactionId(Id.TransactionRolledBack);

    /// <summary>
    ///     A database transaction savepoint is being created.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Database.Transaction" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="TransactionEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId CreatingTransactionSavepoint = MakeTransactionId(Id.CreatingTransactionSavepoint);

    /// <summary>
    ///     A database transaction savepoint has been created.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Database.Transaction" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="TransactionEndEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId CreatedTransactionSavepoint = MakeTransactionId(Id.CreatedTransactionSavepoint);

    /// <summary>
    ///     A database transaction is being rolled back to a savepoint.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Database.Transaction" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="TransactionEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId RollingBackToTransactionSavepoint = MakeTransactionId(Id.RollingBackToTransactionSavepoint);

    /// <summary>
    ///     A database transaction has been rolled back to a savepoint.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Database.Transaction" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="TransactionEndEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId RolledBackToTransactionSavepoint = MakeTransactionId(Id.RolledBackToTransactionSavepoint);

    /// <summary>
    ///     A database transaction savepoint is being released.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Database.Transaction" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="TransactionEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId ReleasingTransactionSavepoint = MakeTransactionId(Id.ReleasingTransactionSavepoint);

    /// <summary>
    ///     A database transaction savepoint has been released.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Database.Transaction" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="TransactionEndEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId ReleasedTransactionSavepoint = MakeTransactionId(Id.ReleasedTransactionSavepoint);

    /// <summary>
    ///     A database transaction has been disposed.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Database.Transaction" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="TransactionEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId TransactionDisposed = MakeTransactionId(Id.TransactionDisposed);

    /// <summary>
    ///     An error has occurred while using. committing, or rolling back a database transaction.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Database.Transaction" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="TransactionErrorEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId TransactionError = MakeTransactionId(Id.TransactionError);

    /// <summary>
    ///     An application may have expected an ambient transaction to be used when it was actually ignored.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Database.Transaction" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="ConnectionEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId AmbientTransactionWarning = MakeTransactionId(Id.AmbientTransactionWarning);

    /// <summary>
    ///     Entity Framework enlisted the connection in an ambient transaction.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Database.Transaction" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="TransactionEnlistedEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId AmbientTransactionEnlisted = MakeTransactionId(Id.AmbientTransactionEnlisted);

    /// <summary>
    ///     The connection was explicitly enlisted in a transaction.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Database.Transaction" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="TransactionEnlistedEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId ExplicitTransactionEnlisted = MakeTransactionId(Id.ExplicitTransactionEnlisted);

    /// <summary>
    ///     A database data reader has been disposed.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Database.Command" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="DataReaderDisposingEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId DataReaderDisposing = MakeCommandId(Id.DataReaderDisposing);

    /// <summary>
    ///     A database data reader is about to be closed.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Database.Command" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="DataReaderClosingEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId DataReaderClosing = MakeCommandId(Id.DataReaderClosing);

    private static readonly string _migrationsPrefix = DbLoggerCategory.Migrations.Name + ".";

    private static EventId MakeMigrationsId(Id id)
        => new((int)id, _migrationsPrefix + id);

    /// <summary>
    ///     Migrations is using a database connection.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Migrations" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="MigratorConnectionEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId MigrateUsingConnection = MakeMigrationsId(Id.MigrateUsingConnection);

    /// <summary>
    ///     A migration is being reverted.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Migrations" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="MigrationEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId MigrationReverting = MakeMigrationsId(Id.MigrationReverting);

    /// <summary>
    ///     A migration is being applied.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Migrations" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="MigrationEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId MigrationApplying = MakeMigrationsId(Id.MigrationApplying);

    /// <summary>
    ///     Migrations is generating a "down" script.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Migrations" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="MigrationScriptingEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId MigrationGeneratingDownScript = MakeMigrationsId(Id.MigrationGeneratingDownScript);

    /// <summary>
    ///     Migrations is generating an "up" script.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Migrations" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="MigrationScriptingEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId MigrationGeneratingUpScript = MakeMigrationsId(Id.MigrationGeneratingUpScript);

    /// <summary>
    ///     Migrations weren't applied.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Migrations" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="MigratorEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId MigrationsNotApplied = MakeMigrationsId(Id.MigrationsNotApplied);

    /// <summary>
    ///     Migrations weren't found.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Migrations" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="MigrationAssemblyEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId MigrationsNotFound = MakeMigrationsId(Id.MigrationsNotFound);

    /// <summary>
    ///     A MigrationAttribute isn't specified on the class.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Migrations" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="MigrationTypeEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId MigrationAttributeMissingWarning = MakeMigrationsId(Id.MigrationAttributeMissingWarning);

    /// <summary>
    ///     Column order was ignored.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Migrations" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="MigrationColumnOperationEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId ColumnOrderIgnoredWarning = MakeMigrationsId(Id.ColumnOrderIgnoredWarning);

    /// <summary>
    ///     The model contains changes compared to the last migration.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Migrations" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="DbContextTypeEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId PendingModelChangesWarning = MakeMigrationsId(Id.PendingModelChangesWarning);

    /// <summary>
    ///     A migration contains a non-transactional operation.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Migrations" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="MigrationCommandEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId NonTransactionalMigrationOperationWarning =
        MakeMigrationsId(Id.NonTransactionalMigrationOperationWarning);

    /// <summary>
    ///     A migration lock is being acquired.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Migrations" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="EventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId AcquiringMigrationLock = MakeMigrationsId(Id.AcquiringMigrationLock);

    /// <summary>
    ///     A migration lock is being acquired.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Migrations" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="EventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId MigrationsUserTransactionWarning = MakeMigrationsId(Id.MigrationsUserTransactionWarning);

    /// <summary>
    ///     Model snapshot was not found.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Migrations" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="MigrationAssemblyEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId ModelSnapshotNotFound = MakeMigrationsId(Id.ModelSnapshotNotFound);

    /// <summary>
    ///     The last migration was created with an older version of EF Core.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Migrations" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="MigrationVersionEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId OldMigrationVersionWarning = MakeMigrationsId(Id.OldMigrationVersionWarning);

    /// <summary>
    ///     The optionality of an entity-splitting fragment changed since the last migration.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Migrations" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="EntityTypeMappingFragmentEventData" /> payload when used with a
    ///         <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId EntitySplittingFragmentOptionalityChangedWarning =
        MakeMigrationsId(Id.EntitySplittingFragmentOptionalityChangedWarning);

    private static readonly string _queryPrefix = DbLoggerCategory.Query.Name + ".";

    private static EventId MakeQueryId(Id id)
        => new((int)id, _queryPrefix + id);

    /// <summary>
    ///     A query is using equals comparisons in a possibly unintended way.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Query" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="TwoSqlExpressionsEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId QueryPossibleUnintendedUseOfEqualsWarning =
        MakeQueryId(Id.QueryPossibleUnintendedUseOfEqualsWarning);

    /// <summary>
    ///     A query converts the provider value of a value-converted value in the database so that it can be compared or ordered
    ///     by its model value, which prevents the use of an index on the provider value.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Query" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="ProviderValueConversionEventData" /> payload when used with a
    ///         <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId ProviderValueConvertedInQueryWarning = MakeQueryId(Id.ProviderValueConvertedInQueryWarning);

    /// <summary>
    ///     A query compares or orders a value-converted value by its provider value although that does not compare or sort like
    ///     the model value, because the database provider cannot convert it in the database. The result can differ from
    ///     comparing or ordering the model values.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Query" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="ProviderValueConversionEventData" /> payload when used with a
    ///         <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId ProviderValueComparedInQueryWarning = MakeQueryId(Id.ProviderValueComparedInQueryWarning);

    /// <summary>
    ///     A query is loading multiple related collections without configuring a <see cref="QuerySplittingBehavior" />.
    /// </summary>
    /// <remarks>
    ///     This event is in the <see cref="DbLoggerCategory.Query" /> category.
    /// </remarks>
    public static readonly EventId MultipleCollectionIncludeWarning = MakeQueryId(Id.MultipleCollectionIncludeWarning);

    /// <summary>
    ///     An error occurred while executing a non-query operation.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Query" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="DbContextTypeErrorEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId NonQueryOperationFailed = MakeQueryId(Id.NonQueryOperationFailed);

    /// <summary>
    ///     An error occurred while executing an 'ExecuteDelete' operation.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Query" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="DbContextTypeErrorEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId ExecuteDeleteFailed = MakeQueryId(Id.ExecuteDeleteFailed);

    /// <summary>
    ///     An error occurred while executing an 'ExecuteUpdate' operation.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Query" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="DbContextTypeErrorEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId ExecuteUpdateFailed = MakeQueryId(Id.ExecuteUpdateFailed);

    private static readonly string _validationPrefix = DbLoggerCategory.Model.Validation.Name + ".";

    private static EventId MakeValidationId(Id id)
        => new((int)id, _validationPrefix + id);

    /// <summary>
    ///     A single database default column value has been set on a key column.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Model.Validation" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="PropertyEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId ModelValidationKeyDefaultValueWarning = MakeValidationId(Id.ModelValidationKeyDefaultValueWarning);

    /// <summary>
    ///     A bool property is configured with a store-generated default.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Model.Validation" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="PropertyEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId BoolWithDefaultWarning = MakeValidationId(Id.BoolWithDefaultWarning);

    /// <summary>
    ///     An index specifies properties all of which are not mapped to a column in any table.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Model.Validation" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="IndexEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId AllIndexPropertiesNotMappedToAnyTable =
        MakeValidationId(Id.AllIndexPropertiesNotMappedToAnyTable);

    /// <summary>
    ///     An index specifies properties some of which are mapped and some of which are not mapped to a column in a table.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Model.Validation" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="IndexWithPropertyEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId IndexPropertiesBothMappedAndNotMappedToTable =
        MakeValidationId(Id.IndexPropertiesBothMappedAndNotMappedToTable);

    /// <summary>
    ///     An index specifies properties which map to columns on non-overlapping tables.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Model.Validation" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="IndexWithPropertiesEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId IndexPropertiesMappedToNonOverlappingTables =
        MakeValidationId(Id.IndexPropertiesMappedToNonOverlappingTables);

    /// <summary>
    ///     A key specifies properties which don't map to a single table.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Model.Validation" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="KeyEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId KeyPropertiesNotMappedToTable =
        MakeValidationId(Id.KeyPropertiesNotMappedToTable);

    /// <summary>
    ///     An entity type is mapped to the stored procedure with a concurrency token not mapped to any original value parameter.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Model.Validation" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="StoredProcedurePropertyEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId StoredProcedureConcurrencyTokenNotMapped =
        MakeValidationId(Id.StoredProcedureConcurrencyTokenNotMapped);

    /// <summary>
    ///     Can't configure a trigger on the non-root entity type in a TPH hierarchy.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Model.Validation" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="EntityTypeEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId TriggerOnNonRootTphEntity =
        MakeValidationId(Id.TriggerOnNonRootTphEntity);

    /// <summary>
    ///     An owned entity type is mapped to JSON as a collection, which uses a synthesized ordinal key. This mapping is obsolete; map
    ///     the type as a complex type collection instead.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Model.Validation" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="EntityTypeEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId OwnedEntityMappedToJsonCollectionWarning =
        MakeValidationId(Id.OwnedEntityMappedToJsonCollectionWarning);

    /// <summary>
    ///     A foreign key specifies properties which don't map to the related tables.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Model.Validation" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="ForeignKeyEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId ForeignKeyPropertiesMappedToUnrelatedTables =
        MakeValidationId(Id.ForeignKeyPropertiesMappedToUnrelatedTables);

    /// <summary>
    ///     A foreign key specifies properties which don't map to the related tables.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Model.Validation" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="ForeignKeyEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId ForeignKeyTpcPrincipalWarning =
        MakeValidationId(Id.ForeignKeyTpcPrincipalWarning);

    /// <summary>
    ///     The PK is using store-generated values in TPC.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Model.Validation" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="PropertyEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId TpcStoreGeneratedIdentityWarning =
        MakeValidationId(Id.TpcStoreGeneratedIdentityWarning);

    /// <summary>
    ///     The entity does not have any property with a non-default value to identify whether the entity exists.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Model.Validation" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="EntityTypeEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId OptionalDependentWithoutIdentifyingPropertyWarning
        = MakeValidationId(Id.OptionalDependentWithoutIdentifyingPropertyWarning);

    /// <summary>
    ///     The configured column orders for a table contains duplicates.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Model.Validation" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="ColumnsEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId DuplicateColumnOrders = MakeValidationId(Id.DuplicateColumnOrders);

    private static readonly string _updatePrefix = DbLoggerCategory.Update.Name + ".";

    private static EventId MakeUpdateId(Id id)
        => new((int)id, _updatePrefix + id);

    /// <summary>
    ///     Update commands were batched and are now ready for execution
    ///     <see cref="RelationalDbContextOptionsBuilder{TBuilder,TExtension}.MinBatchSize" />.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Update" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="BatchEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId BatchReadyForExecution = MakeUpdateId(Id.BatchReadyForExecution);

    /// <summary>
    ///     Update commands were not batched because there were fewer than
    ///     <see cref="RelationalDbContextOptionsBuilder{TBuilder,TExtension}.MinBatchSize" />.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Update" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="MinBatchSizeEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId BatchSmallerThanMinBatchSize = MakeUpdateId(Id.BatchSmallerThanMinBatchSize);

    /// <summary>
    ///     An error occurred while the batch executor was rolling back the transaction to a savepoint, after an exception occurred.
    /// </summary>
    /// <remarks>
    ///     This event is in the <see cref="DbLoggerCategory.Update" /> category.
    /// </remarks>
    public static readonly EventId BatchExecutorFailedToRollbackToSavepoint = MakeUpdateId(Id.BatchExecutorFailedToRollbackToSavepoint);

    /// <summary>
    ///     An error occurred while the batch executor was releasing a transaction savepoint.
    /// </summary>
    /// <remarks>
    ///     This event is in the <see cref="DbLoggerCategory.Update" /> category.
    /// </remarks>
    public static readonly EventId BatchExecutorFailedToReleaseSavepoint = MakeUpdateId(Id.BatchExecutorFailedToReleaseSavepoint);

    /// <summary>
    ///     The entity does not have any property with a non-default value to identify whether the entity exists.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Update" /> category.
    ///     </para>
    ///     <para>
    ///         This event uses the <see cref="UpdateEntryEventData" /> payload when used with a <see cref="DiagnosticSource" />.
    ///     </para>
    /// </remarks>
    public static readonly EventId OptionalDependentWithAllNullPropertiesWarning
        = MakeUpdateId(Id.OptionalDependentWithAllNullPropertiesWarning);

    /// <summary>
    ///     An unexpected trailing result set was found when reading the results of a SaveChanges operation; this may indicate that a stored
    ///     procedure returned a result set without being configured for it in the EF model. Check your stored procedure definitions.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This event is in the <see cref="DbLoggerCategory.Update" /> category.
    ///     </para>
    /// </remarks>
    public static readonly EventId UnexpectedTrailingResultSetWhenSaving =
        MakeUpdateId(Id.UnexpectedTrailingResultSetWhenSaving);
}
