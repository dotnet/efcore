// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Transactions;
using Microsoft.EntityFrameworkCore.Diagnostics.Internal;
using Microsoft.EntityFrameworkCore.Internal;
using IsolationLevel = System.Data.IsolationLevel;

namespace Microsoft.EntityFrameworkCore.Migrations.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public class Migrator : IMigrator
{
    private readonly IMigrationsAssembly _migrationsAssembly;
    private readonly IHistoryRepository _historyRepository;
    private readonly IRelationalDatabaseCreator _databaseCreator;
    private readonly IMigrationsSqlGenerator _migrationsSqlGenerator;
    private readonly IRawSqlCommandBuilder _rawSqlCommandBuilder;
    private readonly IMigrationCommandExecutor _migrationCommandExecutor;
    private readonly IRelationalConnection _connection;
    private readonly ISqlGenerationHelper _sqlGenerationHelper;
    private readonly ICurrentDbContext _currentContext;
    private readonly IModelRuntimeInitializer _modelRuntimeInitializer;
    private readonly IDiagnosticsLogger<DbLoggerCategory.Migrations> _logger;
    private readonly IRelationalCommandDiagnosticsLogger _commandLogger;
    private readonly IMigrationsModelDiffer _migrationsModelDiffer;
    private readonly IDesignTimeModel _designTimeModel;
    private readonly string _activeProvider;
    private readonly IDbContextOptions _contextOptions;
    private readonly IExecutionStrategy _executionStrategy;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public Migrator(
        IMigrationsAssembly migrationsAssembly,
        IHistoryRepository historyRepository,
        IDatabaseCreator databaseCreator,
        IMigrationsSqlGenerator migrationsSqlGenerator,
        IRawSqlCommandBuilder rawSqlCommandBuilder,
        IMigrationCommandExecutor migrationCommandExecutor,
        IRelationalConnection connection,
        ISqlGenerationHelper sqlGenerationHelper,
        ICurrentDbContext currentContext,
        IModelRuntimeInitializer modelRuntimeInitializer,
        IDiagnosticsLogger<DbLoggerCategory.Migrations> logger,
        IRelationalCommandDiagnosticsLogger commandLogger,
        IDatabaseProvider databaseProvider,
        IMigrationsModelDiffer migrationsModelDiffer,
        IDesignTimeModel designTimeModel,
        IDbContextOptions contextOptions,
        IExecutionStrategy executionStrategy)
    {
        _migrationsAssembly = migrationsAssembly;
        _historyRepository = historyRepository;
        _databaseCreator = (IRelationalDatabaseCreator)databaseCreator;
        _migrationsSqlGenerator = migrationsSqlGenerator;
        _rawSqlCommandBuilder = rawSqlCommandBuilder;
        _migrationCommandExecutor = migrationCommandExecutor;
        _connection = connection;
        _sqlGenerationHelper = sqlGenerationHelper;
        _currentContext = currentContext;
        _modelRuntimeInitializer = modelRuntimeInitializer;
        _logger = logger;
        _commandLogger = commandLogger;
        _migrationsModelDiffer = migrationsModelDiffer;
        _designTimeModel = designTimeModel;
        _activeProvider = databaseProvider.Name;
        _contextOptions = contextOptions;
        _executionStrategy = executionStrategy;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual IsolationLevel? MigrationTransactionIsolationLevel
        => null;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual void Migrate(string? targetMigration)
    {
        var useTransaction = _connection.CurrentTransaction is null;
        ValidateMigrations(useTransaction, targetMigration);

        using var transactionScope = new TransactionScope(TransactionScopeOption.Suppress, TransactionScopeAsyncFlowOption.Enabled);

        if (!_databaseCreator.Exists())
        {
            _databaseCreator.Create();
        }

        _connection.Open();
        try
        {
            var state = new MigrationExecutionState();
            try
            {
                if (_historyRepository.LockReleaseBehavior != LockReleaseBehavior.Transaction
                    && useTransaction)
                {
                    state.DatabaseLock = _historyRepository.AcquireDatabaseLock();
                }

                _executionStrategy.Execute(
                    this,
                    static (_, migrator) =>
                    {
                        migrator._connection.Open();
                        try
                        {
                            return migrator._historyRepository.CreateIfNotExists();
                        }
                        finally
                        {
                            migrator._connection.Close();
                        }
                    },
                    verifySucceeded: null);

                _executionStrategy.Execute(
                    (Migrator: this,
                        TargetMigration: targetMigration,
                        State: state,
                        UseTransaction: useTransaction),
                    static (c, s) => s.Migrator.MigrateImplementation(c, s.TargetMigration, s.State, s.UseTransaction),
                    static (_, s) => new ExecutionResult<bool>(
                        successful: s.Migrator.VerifyMigrationSucceeded(s.TargetMigration, s.State),
                        result: true));
            }
            catch
            {
                ReleaseDatabaseLockAfterFailure(state);
                throw;
            }
            finally
            {
                state.DatabaseLock?.Dispose();
            }
        }
        finally
        {
            _connection.Close();
        }
    }

    private bool MigrateImplementation(
        DbContext context,
        string? targetMigration,
        MigrationExecutionState state,
        bool useTransaction)
    {
        var connectionOpened = _connection.Open();
        try
        {
            var replan = useTransaction && _historyRepository.LockReleaseBehavior == LockReleaseBehavior.Transaction;
            var migrationExecuted = false;
            while (true)
            {
                if (useTransaction)
                {
                    state.Transaction = MigrationTransactionIsolationLevel == null
                        ? _connection.BeginTransaction()
                        : _connection.BeginTransaction(MigrationTransactionIsolationLevel.Value);

                    state.DatabaseLock = state.DatabaseLock == null
                        ? _historyRepository.AcquireDatabaseLock()
                        : state.DatabaseLock.ReacquireIfNeeded(connectionOpened, transactionRestarted: true);
                }

                PopulateMigrations(
                    _historyRepository.GetAppliedMigrations().Select(t => t.MigrationId),
                    targetMigration,
                    out var migratorData);

                var commandLists = GetMigrationCommandLists(migratorData, logNoMigrations: !migrationExecuted);
                var executed = false;
                foreach (var (id, getCommands) in commandLists)
                {
                    var commands = getCommands(!replan);
                    if (replan
                        && commands.Any(c => c.TransactionSuppressed)
                        && CanExecuteWithSeparateLock(commands))
                    {
                        migrationExecuted |= ExecuteWithSeparateLock(context, targetMigration, id, state);
                        executed = true;
                        break;
                    }

                    if (replan)
                    {
                        commands = getCommands(true);
                    }

                    InitializeMigrationState(id, state);

                    try
                    {
                        _migrationCommandExecutor.ExecuteNonQuery(
                            commands, _connection, state, commitTransaction: useTransaction, MigrationTransactionIsolationLevel);
                    }
                    catch (Exception exception) when (
                        replan && GetPartialMigrationFailureMessage(commands, state) is { } message)
                    {
                        throw new InvalidOperationException(message, exception);
                    }

                    migrationExecuted = executed = true;
                    if (replan)
                    {
                        break;
                    }
                }

                if (!replan || !executed)
                {
                    break;
                }
            }

            var coreOptionsExtension =
                _contextOptions.FindExtension<CoreOptionsExtension>()
                ?? new CoreOptionsExtension();

            var seed = coreOptionsExtension.Seeder;
            var seeded = false;
            if (seed != null)
            {
                if (!state.SeedingCompleted)
                {
                    seed(context, state.AnyOperationPerformed);
                    seeded = true;
                }
            }
            else if (coreOptionsExtension.AsyncSeeder != null)
            {
                throw new InvalidOperationException(CoreStrings.MissingSeeder);
            }

            state.Transaction?.Commit();
            state.SeedingCompleted |= seeded;
            return state.AnyOperationPerformed;
        }
        catch
        {
            ReleaseDatabaseLockAfterFailure(state);
            throw;
        }
        finally
        {
            state.DatabaseLock?.Dispose();
            state.DatabaseLock = null;
            state.Transaction?.Dispose();
            state.Transaction = null;
            _connection.Close();
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual async Task MigrateAsync(
        string? targetMigration,
        CancellationToken cancellationToken = default)
    {
        var useTransaction = _connection.CurrentTransaction is null;
        ValidateMigrations(useTransaction, targetMigration);

        using var transactionScope = new TransactionScope(TransactionScopeOption.Suppress, TransactionScopeAsyncFlowOption.Enabled);

        if (!await _databaseCreator.ExistsAsync(cancellationToken).ConfigureAwait(false))
        {
            await _databaseCreator.CreateAsync(cancellationToken).ConfigureAwait(false);
        }

        await _connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var state = new MigrationExecutionState();
            try
            {
                if (_historyRepository.LockReleaseBehavior != LockReleaseBehavior.Transaction
                    && useTransaction)
                {
                    state.DatabaseLock = await _historyRepository.AcquireDatabaseLockAsync(cancellationToken).ConfigureAwait(false);
                }

                await _executionStrategy.ExecuteAsync(
                    this,
                    static async (_, migrator, ct) =>
                    {
                        await migrator._connection.OpenAsync(ct).ConfigureAwait(false);
                        try
                        {
                            return await migrator._historyRepository.CreateIfNotExistsAsync(ct).ConfigureAwait(false);
                        }
                        finally
                        {
                            await migrator._connection.CloseAsync().ConfigureAwait(false);
                        }
                    },
                    verifySucceeded: null,
                    cancellationToken).ConfigureAwait(false);

                await _executionStrategy.ExecuteAsync(
                        (Migrator: this,
                            TargetMigration: targetMigration,
                            State: state,
                            UseTransaction: useTransaction),
                        async static (c, s, ct) => await s.Migrator.MigrateImplementationAsync(
                            c, s.TargetMigration, s.State, s.UseTransaction, ct).ConfigureAwait(false),
                        async static (_, s, ct) => new ExecutionResult<bool>(
                            successful: await s.Migrator.VerifyMigrationSucceededAsync(s.TargetMigration, s.State, ct)
                                .ConfigureAwait(false),
                            result: true),
                        cancellationToken)
                    .ConfigureAwait(false);
            }
            catch
            {
                await ReleaseDatabaseLockAfterFailureAsync(state).ConfigureAwait(false);
                throw;
            }
            finally
            {
                if (state.DatabaseLock != null)
                {
                    await state.DatabaseLock.DisposeAsync().ConfigureAwait(false);
                }
            }
        }
        finally
        {
            await _connection.CloseAsync().ConfigureAwait(false);
        }
    }

    private async Task<bool> MigrateImplementationAsync(
        DbContext context,
        string? targetMigration,
        MigrationExecutionState state,
        bool useTransaction,
        CancellationToken cancellationToken = default)
    {
        var connectionOpened = await _connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var replan = useTransaction && _historyRepository.LockReleaseBehavior == LockReleaseBehavior.Transaction;
            var migrationExecuted = false;
            while (true)
            {
                if (useTransaction)
                {
                    state.Transaction = await (MigrationTransactionIsolationLevel == null
                            ? _connection.BeginTransactionAsync(cancellationToken)
                            : _connection.BeginTransactionAsync(MigrationTransactionIsolationLevel.Value, cancellationToken))
                        .ConfigureAwait(false);

                    state.DatabaseLock = state.DatabaseLock == null
                        ? await _historyRepository.AcquireDatabaseLockAsync(cancellationToken).ConfigureAwait(false)
                        : await state.DatabaseLock.ReacquireIfNeededAsync(connectionOpened, transactionRestarted: true, cancellationToken)
                            .ConfigureAwait(false);
                }

                PopulateMigrations(
                    (await _historyRepository.GetAppliedMigrationsAsync(cancellationToken).ConfigureAwait(false)).Select(t => t.MigrationId),
                    targetMigration,
                    out var migratorData);

                var commandLists = GetMigrationCommandLists(migratorData, logNoMigrations: !migrationExecuted);
                var executed = false;
                foreach (var (id, getCommands) in commandLists)
                {
                    var commands = getCommands(!replan);
                    if (replan
                        && commands.Any(c => c.TransactionSuppressed)
                        && CanExecuteWithSeparateLock(commands))
                    {
                        migrationExecuted |= await ExecuteWithSeparateLockAsync(
                                context, targetMigration, id, state, cancellationToken)
                            .ConfigureAwait(false);
                        executed = true;
                        break;
                    }

                    if (replan)
                    {
                        commands = getCommands(true);
                    }

                    InitializeMigrationState(id, state);

                    try
                    {
                        await _migrationCommandExecutor.ExecuteNonQueryAsync(
                                commands, _connection, state, commitTransaction: useTransaction, MigrationTransactionIsolationLevel,
                                cancellationToken)
                            .ConfigureAwait(false);
                    }
                    catch (Exception exception) when (
                        replan && GetPartialMigrationFailureMessage(commands, state) is { } message)
                    {
                        throw new InvalidOperationException(message, exception);
                    }

                    migrationExecuted = executed = true;
                    if (replan)
                    {
                        break;
                    }
                }

                if (!replan || !executed)
                {
                    break;
                }
            }

            var coreOptionsExtension =
                _contextOptions.FindExtension<CoreOptionsExtension>()
                ?? new CoreOptionsExtension();

            var seedAsync = coreOptionsExtension.AsyncSeeder;
            var seeded = false;
            if (seedAsync != null)
            {
                if (!state.SeedingCompleted)
                {
                    await seedAsync(context, state.AnyOperationPerformed, cancellationToken).ConfigureAwait(false);
                    seeded = true;
                }
            }
            else if (coreOptionsExtension.Seeder != null)
            {
                throw new InvalidOperationException(CoreStrings.MissingSeeder);
            }

            if (state.Transaction != null)
            {
                await state.Transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            }

            state.SeedingCompleted |= seeded;
            return state.AnyOperationPerformed;
        }
        catch
        {
            ReleaseDatabaseLockAfterFailure(state);
            throw;
        }
        finally
        {
            state.DatabaseLock?.Dispose();
            state.DatabaseLock = null;

            if (state.Transaction != null)
            {
                await state.Transaction.DisposeAsync().ConfigureAwait(false);
                state.Transaction = null;
            }

            await _connection.CloseAsync().ConfigureAwait(false);
        }
    }

    private static void ReleaseDatabaseLockAfterFailure(MigrationExecutionState state)
    {
        // The lock may not be releasable when the migration failed because the connection was lost,
        // don't let that hide the original exception
        try
        {
            state.DatabaseLock?.Dispose();
        }
        catch
        {
        }

        state.DatabaseLock = null;
    }

    private static async Task ReleaseDatabaseLockAfterFailureAsync(MigrationExecutionState state)
    {
        // The lock may not be releasable when the migration failed because the connection was lost,
        // don't let that hide the original exception
        try
        {
            if (state.DatabaseLock != null)
            {
                await state.DatabaseLock.DisposeAsync().ConfigureAwait(false);
            }
        }
        catch
        {
        }

        state.DatabaseLock = null;
    }

    private bool ExecuteWithSeparateLock(
        DbContext context,
        string? targetMigration,
        string migrationId,
        MigrationExecutionState state)
    {
        state.DatabaseLock?.Dispose();
        state.DatabaseLock = null;
        state.Transaction?.Dispose();
        state.Transaction = null;

        using var scope = CreateLockScope(context);
        var connection = scope.ServiceProvider.GetRequiredService<IRelationalConnection>();
        var history = scope.ServiceProvider.GetRequiredService<IHistoryRepository>();
        using var transaction = MigrationTransactionIsolationLevel == null
            ? connection.BeginTransaction()
            : connection.BeginTransaction(MigrationTransactionIsolationLevel.Value);
        using var databaseLock = history.AcquireDatabaseLock();

        var commands = GetNextMigrationCommands(history.GetAppliedMigrations(), targetMigration, migrationId);
        if (commands == null)
        {
            return false;
        }

        InitializeMigrationState(migrationId, state);
        state.HistoryConnection = connection;
        try
        {
            _migrationCommandExecutor.ExecuteNonQuery(
                commands, _connection, state, commitTransaction: true, MigrationTransactionIsolationLevel);
            transaction.Commit();
        }
        catch (Exception exception) when (GetPartialMigrationFailureMessage(commands, state) is { } message)
        {
            throw new InvalidOperationException(message, exception);
        }
        finally
        {
            state.HistoryConnection = null;
        }

        return true;
    }

    private async Task<bool> ExecuteWithSeparateLockAsync(
        DbContext context,
        string? targetMigration,
        string migrationId,
        MigrationExecutionState state,
        CancellationToken cancellationToken)
    {
        if (state.DatabaseLock != null)
        {
            await state.DatabaseLock.DisposeAsync().ConfigureAwait(false);
            state.DatabaseLock = null;
        }

        if (state.Transaction != null)
        {
            await state.Transaction.DisposeAsync().ConfigureAwait(false);
            state.Transaction = null;
        }

        var scope = new AsyncServiceScope(CreateLockScope(context));
        await using var scopeDisposable = scope.ConfigureAwait(false);
        var connection = scope.ServiceProvider.GetRequiredService<IRelationalConnection>();
        var history = scope.ServiceProvider.GetRequiredService<IHistoryRepository>();
        var transaction = await (MigrationTransactionIsolationLevel == null
                ? connection.BeginTransactionAsync(cancellationToken)
                : connection.BeginTransactionAsync(MigrationTransactionIsolationLevel.Value, cancellationToken))
            .ConfigureAwait(false);
        await using var transactionDisposable = transaction.ConfigureAwait(false);
        var databaseLock = await history.AcquireDatabaseLockAsync(cancellationToken).ConfigureAwait(false);
        await using var databaseLockDisposable = databaseLock.ConfigureAwait(false);

        var commands = GetNextMigrationCommands(
            await history.GetAppliedMigrationsAsync(cancellationToken).ConfigureAwait(false),
            targetMigration,
            migrationId);
        if (commands == null)
        {
            return false;
        }

        InitializeMigrationState(migrationId, state);
        state.HistoryConnection = connection;
        try
        {
            await _migrationCommandExecutor.ExecuteNonQueryAsync(
                    commands, _connection, state, commitTransaction: true, MigrationTransactionIsolationLevel, cancellationToken)
                .ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (GetPartialMigrationFailureMessage(commands, state) is { } message)
        {
            throw new InvalidOperationException(message, exception);
        }
        finally
        {
            state.HistoryConnection = null;
        }

        return true;
    }

    private IServiceScope CreateLockScope(DbContext context)
    {
        if (RelationalOptionsExtension.Extract(_contextOptions).Connection != null)
        {
            throw new InvalidOperationException(RelationalStrings.TransactionSuppressedMigrationLockConnectionUnavailable);
        }

        var scope = context.GetService<IServiceScopeFactory>().CreateScope();
        try
        {
            var services = scope.ServiceProvider;
#pragma warning disable EF1001 // Internal EF Core API usage.
            services.GetRequiredService<IDbContextServices>().Initialize(services, (DbContextOptions)_contextOptions, context);
#pragma warning restore EF1001 // Internal EF Core API usage.
            var connection = services.GetRequiredService<IRelationalConnection>();
            if (ReferenceEquals(connection.DbConnection, _connection.DbConnection)
                || !string.Equals(connection.ConnectionString, _connection.ConnectionString, StringComparison.Ordinal)
                || !string.Equals(connection.DbConnection.Database, _connection.DbConnection.Database, StringComparison.Ordinal)
                || !string.Equals(connection.DbConnection.DataSource, _connection.DbConnection.DataSource, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(RelationalStrings.TransactionSuppressedMigrationLockConnectionUnavailable);
            }

            connection.CommandTimeout = _connection.CommandTimeout;
            return scope;
        }
        catch
        {
            scope.Dispose();
            throw;
        }
    }

    private IReadOnlyList<MigrationCommand>? GetNextMigrationCommands(
        IEnumerable<HistoryRow> appliedMigrations,
        string? targetMigration,
        string migrationId)
    {
        PopulateMigrations(appliedMigrations.Select(t => t.MigrationId), targetMigration, out var data);
        var next = GetMigrationCommandLists(data, logNoMigrations: false).FirstOrDefault();
        return next.MigrationId == migrationId ? next.Commands(true) : null;
    }

    private static void InitializeMigrationState(string migrationId, MigrationExecutionState state)
    {
        if (migrationId != state.CurrentMigrationId)
        {
            state.CurrentMigrationId = migrationId;
            state.LastCommittedCommandIndex = 0;
        }
    }

    private static bool CanExecuteWithSeparateLock(IReadOnlyList<MigrationCommand> commands)
        => commands.Count(c => c.AffectsHistory) == 1;

    private static string? GetPartialMigrationFailureMessage(
        IReadOnlyList<MigrationCommand> commands,
        MigrationExecutionState state)
        => state.CurrentMigrationId != null
            && ((state.LastCommittedCommandIndex < commands.Count
                    && commands[state.LastCommittedCommandIndex].TransactionSuppressed
                    && !commands[state.LastCommittedCommandIndex].AffectsHistory)
                || commands.Take(state.LastCommittedCommandIndex).Any(c => !c.AffectsHistory))
                    ? RelationalStrings.MigrationFailedWithPartialChanges(state.CurrentMigrationId)
                    : null;

    private void ValidateMigrations(bool useTransaction, string? targetMigration)
    {
        if (!useTransaction
            && _executionStrategy.RetriesOnFailure)
        {
            throw new NotSupportedException(RelationalStrings.TransactionSuppressedMigrationInUserTransaction);
        }

        if (_migrationsAssembly.Migrations.Count == 0)
        {
            _logger.MigrationsNotFound(this, _migrationsAssembly);
        }
        else if (_migrationsAssembly.ModelSnapshot == null)
        {
            _logger.ModelSnapshotNotFound(this, _migrationsAssembly);
        }
        else if (targetMigration == null
                 && RelationalResources.LogPendingModelChanges(_logger).WarningBehavior != WarningBehavior.Ignore
                 && HasPendingModelChanges())
        {
            var modelSource = (ModelSource)_currentContext.Context.GetService<IModelSource>();
#pragma warning disable EF1001 // Internal EF Core API usage.
            var newDesignTimeModel = modelSource.CreateModel(
                _currentContext.Context, _currentContext.Context.GetService<ModelCreationDependencies>(), designTime: true);
#pragma warning restore EF1001 // Internal EF Core API usage.
            if (_migrationsModelDiffer.HasDifferences(newDesignTimeModel.GetRelationalModel(), _designTimeModel.Model.GetRelationalModel()))
            {
                _logger.NonDeterministicModel(_currentContext.Context.GetType());
            }
            else
            {
                var snapshotVersion = _migrationsAssembly.ModelSnapshot.Model.GetProductVersion();
                var currentVersion = ProductInfo.GetVersion();

                // When the snapshot was generated with an older major version, emit
                // OldMigrationVersionWarning instead of PendingModelChangesWarning because
                // the detected changes may be caused by snapshot-generation improvements
                // in the newer EF Core version rather than actual model changes.
                if (snapshotVersion != null
                    && TryGetMajorVersion(currentVersion, out var currentMajorVersion)
                    && TryGetMajorVersion(snapshotVersion, out var snapshotMajorVersion)
                    && snapshotMajorVersion < currentMajorVersion)
                {
                    _logger.OldMigrationVersionWarning(_currentContext.Context.GetType(), snapshotVersion);
                }
                else
                {
                    _logger.PendingModelChangesWarning(_currentContext.Context.GetType());
                }
            }
        }

        if (!useTransaction)
        {
            _logger.MigrationsUserTransactionWarning();
        }

        _logger.MigrateUsingConnection(this, _connection);

        static bool TryGetMajorVersion(string? version, out int majorVersion)
        {
            majorVersion = default;
            if (string.IsNullOrEmpty(version))
            {
                return false;
            }

            var separatorIndex = version.IndexOf('.');
            return separatorIndex > 0
                && int.TryParse(version.AsSpan(0, separatorIndex), out majorVersion);
        }
    }

    private IEnumerable<(string MigrationId, Func<bool, IReadOnlyList<MigrationCommand>> Commands)> GetMigrationCommandLists(
        MigratorData migratorData,
        bool logNoMigrations = true)
    {
        var migrationsToApply = migratorData.AppliedMigrations;
        var migrationsToRevert = migratorData.RevertedMigrations;
        Migration? previousMigration = null;
        for (var i = 0; i < migrationsToRevert.Count; i++)
        {
            var (id, migrationType) = migrationsToRevert[i];
            var migration = previousMigration ?? _migrationsAssembly.CreateMigration(migrationType, _activeProvider);
            previousMigration = i != migrationsToRevert.Count - 1
                ? _migrationsAssembly.CreateMigration(migrationsToRevert[i + 1].Value, _activeProvider)
                : migratorData.TargetMigration == null
                    ? null
                    : _migrationsAssembly.CreateMigration(migratorData.TargetMigration, _activeProvider);

            var targetMigration = previousMigration;
            IReadOnlyList<MigrationCommand>? commands = null;
            yield return (id, log =>
                    {
                        if (log)
                        {
                            _logger.MigrationReverting(this, migration);
                        }

                        commands ??= GenerateDownSql(migration, targetMigration);
                        if (log
                            && migration.DownOperations.Count > 1
                            && commands.FirstOrDefault(c => c.TransactionSuppressed) is { } nonTransactionalCommand)
                        {
                            _logger.NonTransactionalMigrationOperationWarning(this, migration, nonTransactionalCommand);
                        }

                        return commands;
                    }
            );
        }

        foreach (var (id, migrationType) in migrationsToApply)
        {
            var migration = _migrationsAssembly.CreateMigration(migrationType, _activeProvider);
            IReadOnlyList<MigrationCommand>? commands = null;
            yield return (id, log =>
                    {
                        if (log)
                        {
                            _logger.MigrationApplying(this, migration);
                        }

                        commands ??= GenerateUpSql(migration);
                        if (log
                            && migration.UpOperations.Count > 1
                            && commands.FirstOrDefault(c => c.TransactionSuppressed) is { } nonTransactionalCommand)
                        {
                            _logger.NonTransactionalMigrationOperationWarning(this, migration, nonTransactionalCommand);
                        }

                        return commands;
                    }
            );
        }

        if (logNoMigrations && migrationsToRevert.Count + migrationsToApply.Count == 0)
        {
            _logger.MigrationsNotApplied(this);
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual void PopulateMigrations(
        IEnumerable<string> appliedMigrationEntries,
        string? targetMigration,
        out MigratorData parameters)
    {
        var appliedMigrations = new Dictionary<string, TypeInfo>();
        var unappliedMigrations = new Dictionary<string, TypeInfo>();
        var appliedMigrationEntrySet = new HashSet<string>(appliedMigrationEntries, StringComparer.OrdinalIgnoreCase);

        foreach (var (key, typeInfo) in _migrationsAssembly.Migrations)
        {
            if (appliedMigrationEntrySet.Contains(key))
            {
                appliedMigrations.Add(key, typeInfo);
            }
            else
            {
                unappliedMigrations.Add(key, typeInfo);
            }
        }

        IReadOnlyList<KeyValuePair<string, TypeInfo>> migrationsToApply;
        IReadOnlyList<KeyValuePair<string, TypeInfo>> migrationsToRevert;
        TypeInfo? actualTargetMigration = null;
        if (string.IsNullOrEmpty(targetMigration))
        {
            migrationsToApply = unappliedMigrations
                .OrderBy(m => m.Key)
                .ToList();
            migrationsToRevert = [];
        }
        else if (targetMigration == Migration.InitialDatabase)
        {
            migrationsToApply = [];
            migrationsToRevert = appliedMigrations
                .OrderByDescending(m => m.Key)
                .ToList();
        }
        else
        {
            targetMigration = _migrationsAssembly.GetMigrationId(targetMigration);
            migrationsToApply = unappliedMigrations
                .Where(m => string.Compare(m.Key, targetMigration, StringComparison.OrdinalIgnoreCase) <= 0)
                .OrderBy(m => m.Key)
                .ToList();
            migrationsToRevert = appliedMigrations
                .Where(m => string.Compare(m.Key, targetMigration, StringComparison.OrdinalIgnoreCase) > 0)
                .OrderByDescending(m => m.Key)
                .ToList();
            actualTargetMigration = appliedMigrations
                .Where(m => string.Compare(m.Key, targetMigration, StringComparison.OrdinalIgnoreCase) == 0)
                .Select(p => p.Value)
                .SingleOrDefault();
        }

        parameters = new MigratorData(migrationsToApply, migrationsToRevert, actualTargetMigration);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual bool VerifyMigrationSucceeded(
        string? targetMigration,
        MigrationExecutionState state)
        => false;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual Task<bool> VerifyMigrationSucceededAsync(
        string? targetMigration,
        MigrationExecutionState state,
        CancellationToken cancellationToken)
        => Task.FromResult(false);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual string GenerateScript(
        string? fromMigration = null,
        string? toMigration = null,
        MigrationsSqlGenerationOptions options = MigrationsSqlGenerationOptions.Default)
    {
        options |= MigrationsSqlGenerationOptions.Script;

        var idempotent = options.HasFlag(MigrationsSqlGenerationOptions.Idempotent);
        var noTransactions = options.HasFlag(MigrationsSqlGenerationOptions.NoTransactions);

        IEnumerable<string> appliedMigrations;
        if (string.IsNullOrEmpty(fromMigration)
            || fromMigration == Migration.InitialDatabase)
        {
            appliedMigrations = [];
        }
        else
        {
            var fromMigrationId = _migrationsAssembly.GetMigrationId(fromMigration);
            appliedMigrations = _migrationsAssembly.Migrations
                .Where(t => string.Compare(t.Key, fromMigrationId, StringComparison.OrdinalIgnoreCase) <= 0)
                .Select(t => t.Key);
        }

        PopulateMigrations(appliedMigrations, toMigration, out var migratorData);
        var migrationsToApply = migratorData.AppliedMigrations;
        var migrationsToRevert = migratorData.RevertedMigrations;

        var builder = new IndentedStringBuilder();

        if (fromMigration == Migration.InitialDatabase
            || string.IsNullOrEmpty(fromMigration))
        {
            builder
                .Append(_historyRepository.GetCreateIfNotExistsScript())
                .Append(_sqlGenerationHelper.BatchTerminator);
        }

        var idempotencyEnd = idempotent
            ? _historyRepository.GetEndIfScript()
            : null;
        Migration? previousMigration = null;
        for (var i = 0; i < migrationsToRevert.Count; i++)
        {
            var (id, migrationType) = migrationsToRevert[i];
            var migration = previousMigration ?? _migrationsAssembly.CreateMigration(migrationType, _activeProvider);
            previousMigration = i != migrationsToRevert.Count - 1
                ? _migrationsAssembly.CreateMigration(migrationsToRevert[i + 1].Value, _activeProvider)
                : migratorData.TargetMigration == null
                    ? null
                    : _migrationsAssembly.CreateMigration(migratorData.TargetMigration, _activeProvider);

            _logger.MigrationGeneratingDownScript(this, migration, fromMigration, toMigration, idempotent);

            var idempotencyCondition = idempotent
                ? _historyRepository.GetBeginIfExistsScript(id)
                : null;

            GenerateSqlScript(
                GenerateDownSql(migration, previousMigration, options),
                builder, _sqlGenerationHelper, noTransactions, idempotencyCondition, idempotencyEnd);
        }

        foreach (var (id, migrationType) in migrationsToApply)
        {
            var migration = _migrationsAssembly.CreateMigration(migrationType, _activeProvider);
            _logger.MigrationGeneratingUpScript(this, migration, fromMigration, toMigration, idempotent);

            var idempotencyCondition = idempotent
                ? _historyRepository.GetBeginIfNotExistsScript(id)
                : null;

            GenerateSqlScript(
                GenerateUpSql(migration, options),
                builder, _sqlGenerationHelper, noTransactions, idempotencyCondition, idempotencyEnd);
        }

        return builder.ToString();
    }

    private static void GenerateSqlScript(
        IEnumerable<MigrationCommand> commands,
        IndentedStringBuilder builder,
        ISqlGenerationHelper sqlGenerationHelper,
        bool noTransactions = false,
        string? idempotencyCondition = null,
        string? idempotencyEnd = null)
    {
        var transactionStarted = false;
        foreach (var command in commands)
        {
            if (!noTransactions)
            {
                if (!transactionStarted && !command.TransactionSuppressed)
                {
                    builder
                        .AppendLine(sqlGenerationHelper.StartTransactionStatement);
                    transactionStarted = true;
                }

                if (transactionStarted && command.TransactionSuppressed)
                {
                    builder
                        .AppendLine(sqlGenerationHelper.CommitTransactionStatement)
                        .Append(sqlGenerationHelper.BatchTerminator);
                    transactionStarted = false;
                }
            }

            if (idempotencyCondition != null
                && idempotencyEnd != null)
            {
                builder.AppendLine(idempotencyCondition);
                using (builder.Indent())
                {
                    builder.AppendLines(command.CommandText);
                }

                builder.Append(idempotencyEnd);
            }
            else
            {
                builder.Append(command.CommandText);
            }

            if (!transactionStarted)
            {
                builder.Append(sqlGenerationHelper.BatchTerminator);
            }
            else
            {
                builder.Append(Environment.NewLine);
            }
        }

        if (transactionStarted)
        {
            builder
                .AppendLine(sqlGenerationHelper.CommitTransactionStatement)
                .Append(sqlGenerationHelper.BatchTerminator);
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual IReadOnlyList<MigrationCommand> GenerateUpSql(
        Migration migration,
        MigrationsSqlGenerationOptions options = MigrationsSqlGenerationOptions.Default)
    {
        var insertCommand = _rawSqlCommandBuilder.Build(
            _historyRepository.GetInsertScript(new HistoryRow(migration.GetId(), ProductInfo.GetVersion())));

        var operations = _migrationsSqlGenerator
            .Generate(
                migration.UpOperations,
                FinalizeModel(migration.TargetModel),
                options);

        return
        [
            .. operations,
            new MigrationCommand(
                insertCommand, _currentContext.Context, _commandLogger,
                transactionSuppressed: operations.Any(o => o.TransactionSuppressed))
            {
                AffectsHistory = true
            },
            // With a transaction-scoped lock, the history command is instead executed in the separate lock transaction.
        ];
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual IReadOnlyList<MigrationCommand> GenerateDownSql(
        Migration migration,
        Migration? previousMigration,
        MigrationsSqlGenerationOptions options = MigrationsSqlGenerationOptions.Default)
    {
        var deleteCommand = _rawSqlCommandBuilder.Build(
            _historyRepository.GetDeleteScript(migration.GetId()));

        var operations = _migrationsSqlGenerator
            .Generate(
                migration.DownOperations,
                previousMigration == null ? null : FinalizeModel(previousMigration.TargetModel),
                options);

        return
        [
            .. operations,
            new MigrationCommand(
                deleteCommand, _currentContext.Context, _commandLogger,
                transactionSuppressed: operations.Any(o => o.TransactionSuppressed))
            {
                AffectsHistory = true
            }
            // With a transaction-scoped lock, the history command is instead executed in the separate lock transaction.
        ];
    }

    private IModel? FinalizeModel(IModel? model)
        => model == null
            ? null
            : _modelRuntimeInitializer.Initialize(model);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public bool HasPendingModelChanges()
        => _migrationsModelDiffer.HasDifferences(
            FinalizeModel(_migrationsAssembly.ModelSnapshot?.Model)?.GetRelationalModel(),
            _designTimeModel.Model.GetRelationalModel());
}
