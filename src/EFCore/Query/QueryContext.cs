// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Text.Json;
using Microsoft.EntityFrameworkCore.ChangeTracking.Internal;
using Microsoft.EntityFrameworkCore.Metadata.Internal;

namespace Microsoft.EntityFrameworkCore.Query;

/// <summary>
///     <para>
///         The principal data structure used by a compiled query during execution.
///     </para>
///     <para>
///         This type is typically used by database providers (and other extensions). It is generally
///         not used in application code.
///     </para>
/// </summary>
/// <remarks>
///     See <see href="https://aka.ms/efcore-docs-providers">Implementation of database providers and extensions</see>
///     and <see href="https://aka.ms/efcore-docs-how-query-works">How EF Core queries work</see> for more information and examples.
/// </remarks>
public abstract class QueryContext
{
    private IStateManager? _stateManager;
    private HashSet<(InternalEntityEntry, INavigation)>? _pendingCollectionNullness;

    /// <summary>
    ///     <para>
    ///         Creates a new <see cref="QueryContext" /> instance.
    ///     </para>
    ///     <para>
    ///         This type is typically used by database providers (and other extensions). It is generally
    ///         not used in application code.
    ///     </para>
    /// </summary>
    /// <param name="dependencies">The dependencies to use.</param>
    protected QueryContext(QueryContextDependencies dependencies)
    {
        Dependencies = dependencies;
        Context = dependencies.CurrentContext.Context;
        JsonReaderOptions = Context.GetService<ICoreSingletonOptions>().JsonReaderOptions;
    }

    /// <summary>
    ///     The current <see cref="DbContext" /> in using while executing the query.
    /// </summary>
    public virtual DbContext Context { get; }

    /// <summary>
    ///     The options used to read JSON values.
    /// </summary>
    public virtual JsonReaderOptions JsonReaderOptions { get; }

    /// <summary>
    ///     The query parameter used in the query.
    /// </summary>
    public virtual Dictionary<string, object?> Parameters { get; } = [];

    /// <summary>
    ///     Dependencies for this service.
    /// </summary>
    protected virtual QueryContextDependencies Dependencies { get; }

    /// <summary>
    ///     Sets the navigation for given entity as loaded.
    /// </summary>
    /// <param name="entity">The entity instance.</param>
    /// <param name="navigation">The navigation property.</param>
    public virtual void SetNavigationIsLoaded(object entity, INavigationBase navigation)
        // InitializeStateManager will populate the field before calling here
        => _stateManager!.TryGetEntry(entity)!.SetIsLoaded(navigation);

    /// <summary>
    ///     The execution strategy to use while executing the query.
    /// </summary>
    public virtual IExecutionStrategy ExecutionStrategy
        => Dependencies.ExecutionStrategy;

    /// <summary>
    ///     The concurrency detector to use while executing the query.
    /// </summary>
    public virtual IConcurrencyDetector ConcurrencyDetector
        => Dependencies.ConcurrencyDetector;

    /// <summary>
    ///     The exception detector to use while executing the query.
    /// </summary>
    public virtual IExceptionDetector ExceptionDetector
        => Dependencies.ExceptionDetector;

    /// <summary>
    ///     The cancellation token to use while executing the query.
    /// </summary>
    public virtual CancellationToken CancellationToken { get; set; }

    /// <summary>
    ///     The command logger to use while executing the query.
    /// </summary>
    public virtual IDiagnosticsLogger<DbLoggerCategory.Database.Command> CommandLogger
        => Dependencies.CommandLogger;

    /// <summary>
    ///     The query logger to use while executing the query.
    /// </summary>
    public virtual IDiagnosticsLogger<DbLoggerCategory.Query> QueryLogger
        => Dependencies.QueryLogger;

    /// <summary>
    ///     Initializes the <see cref="IStateManager" /> to be used with this QueryContext.
    /// </summary>
    /// <param name="standAlone">Whether a stand-alone <see cref="IStateManager" /> should be created to perform identity resolution.</param>
    public virtual void InitializeStateManager(bool standAlone = false)
    {
        _stateManager ??= standAlone
            ? new StateManager(Dependencies.StateManager.Dependencies)
            : Dependencies.StateManager;

        // This is called each time the query is executed. Entities that were started being tracked by an earlier execution
        // are tracked by then, and can have unsaved changes.
        _pendingCollectionNullness?.Clear();
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public virtual InternalEntityEntry? TryGetEntry(
        IKey key,
        object[] keyValues,
        bool throwOnNullKey,
        out bool hasNullKey)
    {
        // InitializeStateManager will populate the field before calling here
        var entry = _stateManager!.TryGetEntry(key, keyValues, throwOnNullKey, out hasNullKey);

        // An entity returned by a tracking query provably exists in the store, so an entry that is being tracked as
        // Added (e.g. a new entity whose key matches an existing row, possibly created during an Add graph traversal)
        // must be corrected to Unchanged unless it replaces a deleted entry. Otherwise it would be re-inserted,
        // causing a duplicate key. See #35762.
        if (entry is { EntityState: EntityState.Added, SharedIdentityEntry: not { EntityState: EntityState.Deleted } })
        {
            if (entry.EntityType.FindOwnership() is { IsUnique: true })
            {
                // A shared row's key does not establish that an optional owned reference exists in the store.
                return null;
            }

            entry.SetEntityState(EntityState.Unchanged);
        }

        return entry;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public virtual InternalEntityEntry StartTracking(
            IEntityType entityType,
            object entity,
            in ISnapshot snapshot)
    {
        // InitializeStateManager will populate the field before calling here
        var entry = _stateManager!.StartTrackingFromQuery(entityType, entity, snapshot);

        // The null-ness of the nullable collections of an entity is only loaded once, by the query that starts tracking it. Otherwise,
        // the current values are kept, including an unsaved change between null and a non-null collection.
        if (entityType is IRuntimeEntityType { NullableCollectionCount: > 0 })
        {
            foreach (var navigation in entityType.GetNavigations())
            {
                if (navigation.IsNullableCollection())
                {
                    (_pendingCollectionNullness ??= []).Add((entry, navigation));
                }
            }
        }

        return entry.EntityState == EntityState.Deleted
            && entry.EntityType.FindOwnership() is { IsUnique: true }
            && entry.SharedIdentityEntry is { EntityState: EntityState.Added } addedEntry
            ? addedEntry
            : entry;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    /// <remarks>
    ///     Gets a value indicating whether the stored null-ness of a nullable collection navigation is applied to the entity with the
    ///     given entry: for an entity that is not tracked, or that was started being tracked by this query and whose null-ness hasn't
    ///     been loaded yet. Otherwise, the current values of the entity are kept, including an unsaved change between null and a
    ///     non-null collection, and the caller doesn't change the collection.
    /// </remarks>
    [EntityFrameworkInternal]
    public virtual bool CanLoadCollectionNullness(INavigation navigation, InternalEntityEntry? entry)
        => entry == null
            || _pendingCollectionNullness?.Contains((entry, navigation)) == true;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    /// <remarks>
    ///     Sets the loaded null-ness of a nullable collection navigation and records it as the value that was read from the
    ///     database. If <paramref name="storedAsNull" /> is <see langword="false" />, the caller has already created and populated
    ///     the collection. Must only be called if <see cref="CanLoadCollectionNullness" /> returns <see langword="true" />.
    /// </remarks>
    [EntityFrameworkInternal]
    public virtual void SetCollectionNullnessLoaded(INavigation navigation, object entity, InternalEntityEntry? entry, bool storedAsNull)
    {
        if (entry == null)
        {
            if (storedAsNull)
            {
                ((IRuntimePropertyBase)navigation).MaterializationSetter.SetClrValue(entity, null);
            }

            return;
        }

        // If the query returns the same entity again, changes made to the navigation in the meantime aren't overwritten
        _pendingCollectionNullness!.Remove((entry, navigation));

        var recordOriginal = navigation.GetOriginalValueIndex() >= 0;
        if (storedAsNull)
        {
            // The original value is recorded first so that a setter raising notifications isn't seen as a change.
            if (recordOriginal)
            {
                entry.SetOriginalValue(navigation, null, skipChangeDetection: true);
            }

            ((IRuntimePropertyBase)navigation).MaterializationSetter.SetClrValue(entity, null);
        }

        // A setter can have replaced null, in which case that is the value that has been loaded.
        if (recordOriginal)
        {
            var currentValue = navigation.GetGetter().GetClrValue(entity);
            if (!storedAsNull
                || currentValue != null)
            {
                entry.SetOriginalValue(navigation, currentValue, skipChangeDetection: true);
            }
        }

        // The collection of an entity that uses notifications can have been created by the query after the entity started being
        // tracked, in which case nothing has subscribed to it. Subscribing is idempotent.
        if (!storedAsNull
            && entry.EntityType.GetChangeTrackingStrategy() != ChangeTrackingStrategy.Snapshot
            && navigation.GetGetter().GetClrValue(entity) != null)
        {
            var subscriber = entry.StateManager.Dependencies.InternalEntityEntrySubscriber;
            subscriber.SubscribeCollectionChanged(entry, navigation);
        }

        // Loading the collection must not leave the navigation looking modified because of a change notification that was
        // raised by the entity while the collection was set. The navigation was known not to be modified before it was loaded.
        if (entry.IsModified(navigation))
        {
            entry.SetNavigationModified(navigation, isModified: false, acceptChanges: true);
        }

    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public virtual InternalEntityEntry? TryGetEntry(object entity)
        // InitializeStateManager will populate the field before calling here
        => _stateManager!.TryGetEntry(entity, throwOnNonUniqueness: false);
}
