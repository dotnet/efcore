// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using Microsoft.EntityFrameworkCore.Metadata.Internal;

namespace Microsoft.EntityFrameworkCore.ChangeTracking.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public class ChangeDetector : IChangeDetector
{
    private readonly IDiagnosticsLogger<DbLoggerCategory.ChangeTracking> _logger;
    private readonly ILoggingOptions _loggingOptions;
    private readonly Stack<(InternalEntityEntry Entry, IEnumerator<IForeignKey> ForeignKeys)> _pendingPrincipalEntries = [];
    private bool _inCascadeDelete;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public ChangeDetector(
        IDiagnosticsLogger<DbLoggerCategory.ChangeTracking> logger,
        ILoggingOptions loggingOptions)
    {
        _logger = logger;
        _loggingOptions = loggingOptions;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual void PropertyChanged(IInternalEntry entry, IPropertyBase propertyBase, bool setModified)
    {
        if (entry.EntityState is EntityState.Detached
            || propertyBase is IServiceProperty)
        {
            return;
        }

        switch (propertyBase)
        {
            case IProperty property:
                if (entry.EntityState is not EntityState.Deleted)
                {
                    entry.SetPropertyModified(property, setModified);
                }
                else
                {
                    ThrowIfKeyChanged(entry, property);
                }

                DetectKeyChange(entry, property);
                break;

            case IComplexProperty { IsCollection: false } complexProperty:
                // TODO: This requires notification change tracking for complex types
                // Issue #36175
                if (entry.EntityState is not EntityState.Deleted
                    && setModified
                    && entry is InternalEntryBase entryBase
                    && complexProperty.IsNullable
                    && complexProperty.GetOriginalValueIndex() >= 0)
                {
                    DetectComplexPropertyChange(entryBase, complexProperty);
                }

                break;

            case INavigationBase navigation when propertyBase.GetRelationshipIndex() != -1:
                var navigationEntry = entry as InternalEntityEntry
                    ?? throw new UnreachableException("Complex type entry with a navigation");
                DetectNavigationChange(navigationEntry, navigation);

                // ChangingAndChangedNotifications: no original value is kept, so, like for properties, any change notification
                // marks a nullable collection navigation as modified.
                if (setModified
                    && navigation is INavigation nullableCollection && nullableCollection.IsNullableCollection()
                    && nullableCollection.GetOriginalValueIndex() < 0
                    && entry.EntityState is EntityState.Unchanged or EntityState.Modified)
                {
                    navigationEntry.SetNavigationModified(nullableCollection);
                }

                break;
        }
    }

    private static void ThrowIfKeyChanged(IInternalEntry entry, IProperty property)
    {
        if (property.IsKey()
            && property.GetAfterSaveBehavior() == PropertySaveBehavior.Throw)
        {
            throw new InvalidOperationException(CoreStrings.KeyReadOnly(property.Name, entry.StructuralType.DisplayName()));
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual void PropertyChanging(IInternalEntry entry, IPropertyBase propertyBase)
    {
        if (entry.EntityState == EntityState.Detached
            || propertyBase is IServiceProperty)
        {
            return;
        }

        if (!entry.StructuralType.UseEagerSnapshots())
        {
            if (propertyBase is IProperty asProperty
                && asProperty.GetOriginalValueIndex() != -1)
            {
                entry.EnsureOriginalValues();
            }
            else if (propertyBase is INavigation nullableCollection && nullableCollection.IsNullableCollection()
                     && nullableCollection.GetOriginalValueIndex() != -1)
            {
                // The null-ness of a nullable collection is compared with its original value, so, like for properties, the
                // original values must be captured before the first change, even when that change is not to a property.
                entry.EnsureOriginalValues();
            }

            if (propertyBase.GetRelationshipIndex() != -1)
            {
                var entityEntry = entry as InternalEntityEntry ?? throw new UnreachableException("Complex type entry with a navigation");
                entityEntry.EnsureRelationshipSnapshot();
            }
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual void DetectChanges(IStateManager stateManager)
    {
        if (_inCascadeDelete)
        {
            return;
        }

        try
        {
            _inCascadeDelete = true;

            OnDetectingAllChanges(stateManager);
            var changesFound = false;

            _logger.DetectChangesStarting(stateManager.Context);

            foreach (var entry in stateManager.ToList()) // Might be too big, but usually _all_ entities are using Snapshot tracking
            {
                switch (entry.EntityState)
                {
                    case EntityState.Detached:
                        break;
                    case EntityState.Deleted:
                        if (entry.SharedIdentityEntry != null)
                        {
                            continue;
                        }

                        goto default;
                    default:
                        if (LocalDetectChanges(entry))
                        {
                            changesFound = true;
                        }

                        break;
                }
            }

            _logger.DetectChangesCompleted(stateManager.Context);

            OnDetectedAllChanges(stateManager, changesFound);
        }
        finally
        {
            _inCascadeDelete = false;
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual void DetectChanges(InternalEntityEntry entry)
    {
        if (_inCascadeDelete)
        {
            return;
        }

        try
        {
            _inCascadeDelete = true;
            DetectChanges(entry, visited: null);
        }
        finally
        {
            _inCascadeDelete = false;
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual void DetectRelationshipChanges(InternalEntityEntry entry, IForeignKey foreignKey)
    {
        if (GetType() != typeof(ChangeDetector)
            || DetectingEntityChanges != null
            || DetectedEntityChanges != null)
        {
            DetectChanges(entry);
            return;
        }

        if (_inCascadeDelete)
        {
            return;
        }

        Check.DebugAssert(
            foreignKey.DeclaringEntityType.IsAssignableFrom(entry.EntityType),
            "The foreign key must be declared on the entry's entity type.");

        try
        {
            _inCascadeDelete = true;
            if (entry.EntityState != EntityState.Detached)
            {
                HashSet<InternalEntityEntry>? visited = null;
                var principalEntry = entry.StateManager.FindPrincipal(entry, foreignKey);
                if (principalEntry != null && principalEntry != entry)
                {
                    visited = [entry, principalEntry];
                    DetectChangesIterative(principalEntry, visited);
                }

                // Principal detection can register observers before this entry is processed.
                if (DetectingEntityChanges != null
                    || DetectedEntityChanges != null)
                {
                    DetectChanges(entry, visited);
                }
                else
                {
                    LocalDetectRelationshipChanges(entry, foreignKey);
                }
            }
        }
        finally
        {
            _inCascadeDelete = false;
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual void DetectChanges(InternalComplexEntry entry)
    {
        if (entry.EntityState == EntityState.Detached)
        {
            return;
        }

        LocalDetectChanges(entry);
    }

    private void DetectChanges(InternalEntityEntry entry, HashSet<InternalEntityEntry>? visited)
    {
        if (entry.EntityState == EntityState.Detached)
        {
            return;
        }

        foreach (var foreignKey in entry.EntityType.GetForeignKeys())
        {
            var principalEntry = entry.StateManager.FindPrincipal(entry, foreignKey);
            if (principalEntry != null && principalEntry != entry)
            {
                visited ??= [entry];
                if (visited.Add(principalEntry))
                {
                    DetectChangesIterative(principalEntry, visited);
                }
            }
        }

        LocalDetectChanges(entry);
    }

    private void DetectChangesIterative(InternalEntityEntry entry, HashSet<InternalEntityEntry> visited)
    {
        _pendingPrincipalEntries.Push((entry, entry.EntityType.GetForeignKeys().GetEnumerator()));

        try
        {
            while (_pendingPrincipalEntries.TryPeek(out var current))
            {
                if (current.ForeignKeys.MoveNext())
                {
                    var principalEntry = current.Entry.StateManager.FindPrincipal(current.Entry, current.ForeignKeys.Current);
                    if (principalEntry != null
                        && visited.Add(principalEntry)
                        && principalEntry.EntityState != EntityState.Detached)
                    {
                        _pendingPrincipalEntries.Push((principalEntry, principalEntry.EntityType.GetForeignKeys().GetEnumerator()));
                    }
                }
                else
                {
                    _pendingPrincipalEntries.Pop().ForeignKeys.Dispose();
                    LocalDetectChanges(current.Entry);
                }
            }
        }
        finally
        {
            while (_pendingPrincipalEntries.TryPop(out var current))
            {
                current.ForeignKeys.Dispose();
            }
        }
    }

    private bool LocalDetectChanges(InternalEntityEntry entry)
    {
        var changesFound = false;

        var entityType = entry.EntityType;
        if (entityType.GetChangeTrackingStrategy() != ChangeTrackingStrategy.Snapshot)
        {
            return false;
        }

        OnDetectingEntityChanges(entry);

        changesFound |= LocalDetectChanges((InternalEntryBase)entry);

        if (entry.HasRelationshipSnapshot)
        {
            foreach (var navigation in entityType.GetNavigations())
            {
                if (DetectNavigationChange(entry, navigation))
                {
                    changesFound = true;
                }
            }

            foreach (var navigation in entityType.GetSkipNavigations())
            {
                if (DetectNavigationChange(entry, navigation))
                {
                    changesFound = true;
                }
            }
        }

        OnDetectedEntityChanges(entry, changesFound);

        return changesFound;
    }

    private bool LocalDetectChanges(InternalEntryBase entry)
    {
        var changesFound = false;
        foreach (var property in entry.StructuralType.GetFlattenedProperties())
        {
            changesFound |= DetectPropertyChange(entry, property);
        }

        foreach (var complexProperty in entry.StructuralType.GetFlattenedComplexProperties())
        {
            if (complexProperty.IsCollection)
            {
                if (DetectComplexCollectionChanges(entry, complexProperty))
                {
                    changesFound = true;
                }
            }
            else if (complexProperty.IsNullable && complexProperty.GetOriginalValueIndex() >= 0)
            {
                if (DetectComplexPropertyChange(entry, complexProperty))
                {
                    changesFound = true;
                }
            }
        }

        return changesFound;
    }

    private bool DetectPropertyChange(InternalEntryBase entry, IProperty property)
    {
        if (!entry.IsLoaded(property))
        {
            if (!property.GetValueComparer().Equals(entry[property], property.Sentinel))
            {
                entry.SetPropertyModified(property);
                return true;
            }

            return false;
        }

        var changesFound = false;
        if (property.GetOriginalValueIndex() >= 0
            && !entry.IsModified(property)
            && !entry.IsConceptualNull(property))
        {
            changesFound = DetectValueChange(entry, property);
        }

        changesFound |= DetectKeyChange(entry, property);
        return changesFound;
    }

    private bool LocalDetectRelationshipChanges(InternalEntityEntry entry, IForeignKey foreignKey)
    {
        if (entry.EntityType.GetChangeTrackingStrategy() != ChangeTrackingStrategy.Snapshot)
        {
            return false;
        }

        OnDetectingEntityChanges(entry);
        var changesFound = false;
        var properties = foreignKey.Properties;
        if (properties.Count == 1)
        {
            changesFound = DetectPropertyChange(entry, properties[0]);
        }
        else
        {
            foreach (var property in entry.EntityType.GetProperties())
            {
                if (properties.Contains(property))
                {
                    changesFound |= DetectPropertyChange(entry, property);
                }
            }
        }

        if (entry.HasRelationshipSnapshot
            && foreignKey.DependentToPrincipal is { } navigation)
        {
            changesFound |= DetectNavigationChange(entry, navigation);
        }

        OnDetectedEntityChanges(entry, changesFound);
        return changesFound;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual bool DetectComplexPropertyChange(InternalEntryBase entry, IComplexProperty complexProperty)
    {
        Check.DebugAssert(!complexProperty.IsCollection, $"Expected {complexProperty.Name} to not be a collection.");

        var currentValue = entry[complexProperty];
        var originalValue = entry.GetOriginalValue(complexProperty);

        if ((currentValue is null) != (originalValue is null))
        {
            // Set the discriminator value for the complex type when transitioning from null to non-null or vice versa.
            // The discriminator is a shadow property whose value needs to be updated to reflect the new state.
            var discriminatorProperty = complexProperty.ComplexType.FindDiscriminatorProperty();
            if (discriminatorProperty != null)
            {
                if (currentValue is not null)
                {
                    entry[discriminatorProperty] = complexProperty.ComplexType.GetDiscriminatorValue();
                }
                else if (discriminatorProperty.IsShadowProperty())
                {
                    entry[discriminatorProperty] = discriminatorProperty.ClrType.GetDefaultValue();
                }
            }

            // If it changed from null to non-null or from non-null to null, mark all inner properties as modified
            // to ensure the entity is detected as modified and the complex type properties are persisted
            foreach (var innerProperty in complexProperty.ComplexType.GetFlattenedProperties())
            {
                // Only mark properties that are tracked, can be modified, and are loaded
                if (innerProperty.GetOriginalValueIndex() >= 0
                    && innerProperty.GetAfterSaveBehavior() == PropertySaveBehavior.Save
                    && entry.IsLoaded(innerProperty))
                {
                    entry.SetPropertyModified(innerProperty);
                }
            }

            return true;
        }

        return false;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public bool DetectComplexCollectionChanges(InternalEntryBase entry, IComplexProperty complexProperty)
    {
        Check.DebugAssert(complexProperty.IsCollection, $"Expected {complexProperty.Name} to be a collection.");

        if (!entry.HasOriginalValuesSnapshot || complexProperty.GetOriginalValueIndex() < 0)
        {
            foreach (var complexEntry in entry.GetComplexCollectionEntries(complexProperty))
            {
                if (complexEntry != null)
                {
                    LocalDetectChanges(complexEntry);
                }
            }

            return false;
        }

        Check.DebugAssert(
            !complexProperty.ComplexType.ClrType.IsValueType, $"Expected {complexProperty.Name} to be a collection of reference types.");

        var originalEntries = new Dictionary<object, InternalComplexEntry>(ReferenceEqualityComparer.Instance);
        var currentCollection = (IList?)entry[complexProperty];
        // The elements in the original collection might be the same instances as in the current collection, so their properties shouldn't be used for comparison.
        var originalCollection = (IList?)entry.GetOriginalValue(complexProperty);
        var changesFound = currentCollection == null != (originalCollection == null);

        entry.EnsureComplexCollectionEntriesCapacity(
            complexProperty, currentCollection?.Count ?? 0, originalCollection?.Count ?? 0, trim: false);
        var originalNulls = new HashSet<int>();
        var removed = new Dictionary<object, int>(ReferenceEqualityComparer.Instance);
        if (originalCollection != null
            && entry.EntityState != EntityState.Added)
        {
            var originalEntriesList = entry.GetComplexCollectionOriginalEntries(complexProperty);
            for (var i = 0; i < originalCollection.Count; i++)
            {
                var element = originalCollection[i];
                if (element == null)
                {
                    originalNulls.Add(i);
                    continue;
                }

                removed[element] = i;

                var originalEntry = originalEntriesList[i];
                if (originalEntry == null)
                {
                    // The entry hasn't been created for this element yet, so assuming it's going to be deleted
                    // unless it's matched with a current element below.
                    originalEntry = entry.GetComplexCollectionOriginalEntry(complexProperty, i);
                    originalEntry.SetEntityState(EntityState.Deleted);
                }

                Check.DebugAssert(
                    originalEntry.OriginalOrdinal == i, $"Expected original ordinal {originalEntry.OriginalOrdinal} to be equal to {i}.");

                originalEntries[element] = originalEntry;
            }
        }

        var currentNulls = new HashSet<int>();
        var added = new List<int>();
        var currentEntries = entry.GetComplexCollectionEntries(complexProperty);
        if (entry.EntityState != EntityState.Added
            && entry.EntityState != EntityState.Deleted
            && currentCollection != null)
        {
            for (var i = 0; i < currentCollection.Count; i++)
            {
                var element = currentCollection[i];
                if (element == null)
                {
                    currentNulls.Add(i);
                    continue;
                }

                if (removed.TryGetAndRemove(element, out int originalOrdinal))
                {
                    // Existing instance found, fix ordinal and check for changes.
                    var originalEntry = originalEntries[element];

                    Check.DebugAssert(
                        originalEntry.OriginalOrdinal == originalOrdinal,
                        $"The OriginalOrdinal for entry of the element at original ordinal {originalOrdinal} is {originalEntry.OriginalOrdinal}.");
                    if (originalEntry.Ordinal != i)
                    {
                        if (originalEntry.EntityState is EntityState.Detached or EntityState.Deleted)
                        {
                            var currentEntry = entry.GetComplexCollectionEntry(complexProperty, i);
                            if (currentEntry.EntityState is EntityState.Added)
                            {
                                // Prefer to use the current entry if possible
                                currentEntry.OriginalOrdinal = originalEntry.OriginalOrdinal;
                                originalEntry.SetEntityState(EntityState.Detached);
                                currentEntry.SetEntityState(EntityState.Unchanged);
                                originalEntry = currentEntry;
                            }
                            else
                            {
                                originalEntry.Ordinal = i;
                                originalEntry.SetEntityState(EntityState.Unchanged);
                            }
                        }
                        else
                        {
                            // An earlier slot keeps its entry when the current element there is null or was added
                            Check.DebugAssert(
                                originalEntry.Ordinal > i
                                || currentNulls.Contains(originalEntry.Ordinal)
                                || added.Contains(originalEntry.Ordinal),
                                $"Expected the entry that was previously at {originalEntry.Ordinal} to have been encountered at an ordinal before {i}.");
                            var previousOrdinal = originalEntry.Ordinal;
                            entry.MoveComplexCollectionEntry(complexProperty, previousOrdinal, i);
                            if (previousOrdinal < i - 1)
                            {
                                // Swap with the earlier unmatched slot without shifting entries already matched in between.
                                entry.MoveComplexCollectionEntry(complexProperty, i - 1, previousOrdinal);
                            }

                            changesFound = true;
                        }
                    }

                    if (LocalDetectChanges(originalEntry))
                    {
                        if (originalEntry.EntityState == EntityState.Unchanged)
                        {
                            originalEntry.SetEntityState(EntityState.Modified);
                            changesFound = true;
                        }
                    }
                }
                else
                {
                    // The instance was not found in the original collection, so it could be a replacement or an addition.
                    var currentEntry = entry.GetComplexCollectionEntry(complexProperty, i);
                    if (originalNulls.Remove(currentEntry.OriginalOrdinal))
                    {
                        var nullEntry = entry.GetComplexCollectionOriginalEntry(complexProperty, currentEntry.OriginalOrdinal);
                        if (nullEntry != currentEntry)
                        {
                            currentEntry.SetEntityState(EntityState.Detached);
                        }

                        if (nullEntry.Ordinal == -1)
                        {
                            nullEntry.Ordinal = i;
                        }
                        else
                        {
                            entry.MoveComplexCollectionEntry(complexProperty, nullEntry.Ordinal, i);
                        }

                        nullEntry.SetEntityState(EntityState.Modified);
                        changesFound = true;
                    }
                    else
                    {
                        added.Add(i);
                        if (currentEntry.EntityState is not EntityState.Detached and not EntityState.Added)
                        {
                            // If the element was newly added then there should be a null entry at some ordinal,
                            // otherwise it will be treated as a replacement.
                            var nullEntryOrdinal = -1;
                            for (var j = originalCollection?.Count ?? (i + 1); j < currentEntries.Count; j++)
                            {
                                var newEntry = currentEntries[j];
                                if (newEntry == null)
                                {
                                    nullEntryOrdinal = j;
                                    break;
                                }

                                if (newEntry.OriginalOrdinal >= (originalCollection?.Count ?? 0)
                                    || newEntry.EntityState == EntityState.Detached)
                                {
                                    nullEntryOrdinal = j;
                                    newEntry.SetEntityState(EntityState.Detached);
                                    break;
                                }
                            }

                            if (nullEntryOrdinal != -1)
                            {
                                entry.MoveComplexCollectionEntry(complexProperty, nullEntryOrdinal, i);
                            }
                        }
                    }
                }
            }
        }

        // Try to match up the added entries with the original nulls or removed elements.
        foreach (var addedOrdinal in added)
        {
            var currentEntry = entry.GetComplexCollectionEntry(complexProperty, addedOrdinal);
            if (currentEntry.EntityState is EntityState.Detached or EntityState.Added)
            {
                var originalOrdinal = -1;
                var originalWasNull = false;
                if (originalNulls.Count > 0)
                {
                    originalWasNull = true;
                    originalOrdinal = originalNulls.First();
                    originalNulls.Remove(originalOrdinal);
                }
                else if (removed.Count > 0)
                {
                    (var removedElement, originalOrdinal) = removed.First();
                    removed.Remove(removedElement);
                }
                else
                {
                    currentEntry.SetEntityState(EntityState.Added);
                    continue;
                }

                if (originalOrdinal != -1)
                {
                    // An unmatched null or original element was found, so use it as the original and discard the extra entry.
                    var originalEntry = entry.GetComplexCollectionOriginalEntry(complexProperty, originalOrdinal);
                    if (originalEntry != currentEntry)
                    {
                        if (currentEntry.EntityState is EntityState.Detached)
                        {
                            currentEntry = originalEntry;
                            if (currentEntry.Ordinal == -1)
                            {
                                currentEntry.Ordinal = addedOrdinal;
                            }
                            else
                            {
                                entry.MoveComplexCollectionEntry(complexProperty, currentEntry.Ordinal, addedOrdinal);
                            }
                        }
                        else
                        {
                            originalEntry.SetEntityState(EntityState.Detached);
                            if (currentEntry.OriginalOrdinal == -1)
                            {
                                currentEntry.OriginalOrdinal = originalOrdinal;
                            }
                            else
                            {
                                entry.MoveComplexCollectionEntry(
                                    complexProperty, currentEntry.OriginalOrdinal, originalOrdinal, original: true);
                            }
                        }
                    }

                    currentEntry.SetEntityState(originalWasNull ? EntityState.Modified : EntityState.Unchanged);
                }
            }
            else if (!originalNulls.Remove(currentEntry.OriginalOrdinal))
            {
                var removedPair = removed.FirstOrDefault(r => r.Value == currentEntry.OriginalOrdinal);
                if (removedPair.Key != null)
                {
                    removed.Remove(removedPair.Key);
                }
                else if (removed.Count > 0)
                {
                    var (removedElement, originalOrdinal) = removed.First();
                    removed.Remove(removedElement);

                    if (currentEntry.OriginalOrdinal != originalOrdinal)
                    {
                        var movedEntry = entry.GetComplexCollectionOriginalEntry(complexProperty, currentEntry.OriginalOrdinal);
                        var movedOrdinal = movedEntry.OriginalOrdinal;
                        entry.MoveComplexCollectionEntry(complexProperty, movedEntry.Ordinal, addedOrdinal);
                        movedEntry.SetEntityState(EntityState.Unchanged);
                        entry.MoveComplexCollectionEntry(complexProperty, currentEntry.Ordinal, movedOrdinal);
                    }
                    else
                    {
                        currentEntry.SetEntityState(EntityState.Unchanged);
                    }
                }
                else
                {
                    Check.DebugAssert(
                        false,
                        $"Expected the entry at {addedOrdinal} to have been removed or matched with a null entry. Current state: {currentEntry.EntityState}.");

                    currentEntry.SetEntityState(EntityState.Added);
                }
            }

            if (currentEntry.EntityState is EntityState.Unchanged or EntityState.Modified)
            {
                if (LocalDetectChanges(currentEntry))
                {
                    currentEntry.SetEntityState(EntityState.Modified);
                    changesFound = true;
                }
            }
        }

        if (entry.EntityState != EntityState.Added
            && removed.Count > 0)
        {
            foreach (var (removedElement, originalOrdinal) in removed)
            {
                var originalEntry = originalEntries[removedElement];
                Check.DebugAssert(
                    originalEntry.OriginalOrdinal == originalOrdinal,
                    $"The OriginalOrdinal for entry of the element at original ordinal {originalOrdinal} is {originalEntry.OriginalOrdinal}.");
                var newCurrentOrdinal = originalEntry.Ordinal;
                if (originalEntry.EntityState is EntityState.Unchanged or EntityState.Modified or EntityState.Detached)
                {
                    // Try to match removed elements with nulls to mark the entry as modified
                    if (!currentNulls.Remove(newCurrentOrdinal))
                    {
                        if (currentNulls.Count > 0)
                        {
                            newCurrentOrdinal = currentNulls.First();
                            currentNulls.Remove(newCurrentOrdinal);
                        }
                        else
                        {
                            newCurrentOrdinal = -1;
                        }
                    }
                }
                else
                {
                    newCurrentOrdinal = -1;
                }

                if (newCurrentOrdinal == -1
                    || newCurrentOrdinal >= (currentCollection?.Count ?? 0))
                {
                    // If the are no unmatched nulls left, treat the original entry as deleted
                    originalEntry.SetEntityState(EntityState.Deleted);
                }
                else
                {
                    var existingEntry = entry.GetComplexCollectionEntry(complexProperty, newCurrentOrdinal);
                    if (existingEntry != originalEntry)
                    {
                        existingEntry.SetEntityState(EntityState.Detached);
                    }

                    if (originalEntry.EntityState is EntityState.Deleted or EntityState.Detached)
                    {
                        originalEntry.Ordinal = newCurrentOrdinal;
                        originalEntry.SetEntityState(EntityState.Modified);
                    }
                    else
                    {
                        originalEntry.SetEntityState(EntityState.Modified);
                        entry.MoveComplexCollectionEntry(complexProperty, originalEntry.Ordinal, newCurrentOrdinal);
                    }
                }
            }

            changesFound = true;
        }

        if (originalNulls.Count > 0)
        {
            // If there are any unmatched original nulls left, they should be treated as deleted
            // unless they can be matched with a current null.
            foreach (var originalNull in originalNulls)
            {
                var nullEntry = entry.GetComplexCollectionOriginalEntry(complexProperty, originalNull);
                if (currentNulls.Contains(nullEntry.Ordinal))
                {
                    currentNulls.Remove(nullEntry.Ordinal);
                    nullEntry.SetEntityState(EntityState.Unchanged);
                    changesFound |= nullEntry.Ordinal != nullEntry.OriginalOrdinal;
                    continue;
                }

                if (currentNulls.Count > 0)
                {
                    var currentNullOrdinal = currentNulls.First();
                    currentNulls.Remove(currentNullOrdinal);
                    if (nullEntry.Ordinal != -1)
                    {
                        entry.MoveComplexCollectionEntry(complexProperty, nullEntry.Ordinal, currentNullOrdinal);
                        nullEntry.SetEntityState(EntityState.Unchanged);
                    }
                    else
                    {
                        entry.GetComplexCollectionEntry(complexProperty, currentNullOrdinal).SetEntityState(EntityState.Detached);
                        nullEntry.Ordinal = currentNullOrdinal;
                    }

                    changesFound |= nullEntry.Ordinal != nullEntry.OriginalOrdinal;
                    continue;
                }

                Check.DebugAssert(
                    nullEntry.EntityState is EntityState.Deleted or EntityState.Detached,
                    $"Expected null entry at {originalNull} to be deleted or detached, current state {nullEntry.EntityState}.");
                nullEntry.SetEntityState(EntityState.Deleted);
                changesFound = true;
            }
        }

        if (currentNulls.Count > 0)
        {
            // If there are any unmatched current nulls left, they should be treated as added.
            foreach (var currentNull in currentNulls)
            {
                var nullEntry = entry.GetComplexCollectionEntry(complexProperty, currentNull);
                if (nullEntry.EntityState is EntityState.Added)
                {
                    continue;
                }

                Check.DebugAssert(
                    nullEntry.EntityState is EntityState.Added or EntityState.Detached,
                    $"Expected null entry at {currentNull} to be added or detached, current state {nullEntry.EntityState}.");
                nullEntry.SetEntityState(EntityState.Added);
                changesFound = true;
            }
        }

        // Trim excess entries
        entry.EnsureComplexCollectionEntriesCapacity(
            complexProperty, currentCollection?.Count ?? 0, originalCollection?.Count ?? 0, trim: true);

        if (changesFound)
        {
            entry.SetPropertyModified(complexProperty);
        }

        return changesFound;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public bool DetectValueChange(IInternalEntry entry, IProperty property)
    {
        if (!entry.IsLoaded(property))
        {
            return false;
        }

        var current = entry[property];
        var original = entry.GetOriginalValue(property);

        if (!property.GetValueComparer().Equals(current, original))
        {
            if (entry.EntityState == EntityState.Deleted)
            {
                ThrowIfKeyChanged(entry, property);
            }
            else
            {
                LogChangeDetected(entry, property, original, current);
                entry.SetPropertyModified(property);
                return true;
            }
        }

        return false;
    }

    private void LogChangeDetected(IInternalEntry entry, IProperty property, object? original, object? current)
    {
        if (_loggingOptions.IsSensitiveDataLoggingEnabled)
        {
            if (entry is InternalEntityEntry entityEntry)
            {
                _logger.PropertyChangeDetectedSensitive(entityEntry, property, original, current);
            }
            else
            {
                _logger.ComplexElementPropertyChangeDetectedSensitive((InternalComplexEntry)entry, property, original, current);
            }
        }
        else
        {
            if (entry is InternalEntityEntry entityEntry)
            {
                _logger.PropertyChangeDetected(entityEntry, property, original, current);
            }
            else
            {
                _logger.ComplexElementPropertyChangeDetected((InternalComplexEntry)entry, property, original, current);
            }
        }
    }

    private bool DetectKeyChange(IInternalEntry entry, IProperty property)
    {
        if (property.GetRelationshipIndex() < 0)
        {
            return false;
        }

        var entityEntry = entry as InternalEntityEntry ?? throw new UnreachableException("Complex type entry with a navigation");
        var snapshotValue = entityEntry.GetRelationshipSnapshotValue(property);
        var currentValue = entityEntry[property];

        var comparer = property.GetKeyValueComparer();

        // Note that mutation of a byte[] key is not supported or detected, but two different instances
        // of byte[] with the same content must be detected as equal.
        if (!comparer.Equals(currentValue, snapshotValue))
        {
            var keys = property.GetContainingKeys();
            var foreignKeys = property.GetContainingForeignKeys()
                .Where(fk => fk.DeclaringEntityType.IsAssignableFrom(entityEntry.EntityType));

            if (_loggingOptions.IsSensitiveDataLoggingEnabled)
            {
                _logger.ForeignKeyChangeDetectedSensitive(entityEntry, property, snapshotValue, currentValue);
            }
            else
            {
                _logger.ForeignKeyChangeDetected(entityEntry, property, snapshotValue, currentValue);
            }

            entityEntry.StateManager.InternalEntityEntryNotifier.KeyPropertyChanged(
                entityEntry, property, keys, foreignKeys, snapshotValue, currentValue);

            return true;
        }

        return false;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public bool DetectNavigationChange(InternalEntityEntry entry, INavigationBase navigationBase)
    {
        var snapshotValue = entry.GetRelationshipSnapshotValue(navigationBase);
        var currentValue = entry[navigationBase];
        var stateManager = entry.StateManager;

        if (navigationBase.IsCollection)
        {
            var snapshotCollection = (IEnumerable?)snapshotValue;
            var currentCollection = (IEnumerable?)currentValue;

            HashSet<object>? removed = null;
            object? singleRemoved = null;
            var hasSingleRemoved = false;
            if (snapshotCollection != null)
            {
                foreach (var entity in snapshotCollection)
                {
                    if (!hasSingleRemoved)
                    {
                        singleRemoved = entity;
                        hasSingleRemoved = true;
                        continue;
                    }

                    removed ??= new HashSet<object>(ReferenceEqualityComparer.Instance) { singleRemoved! };
                    removed.Add(entity);
                }
            }

            HashSet<object>? added = null;
            if (currentCollection != null)
            {
                foreach (var entity in currentCollection)
                {
                    if (removed != null)
                    {
                        if (removed.Remove(entity))
                        {
                            continue;
                        }
                    }
                    else if (hasSingleRemoved && ReferenceEquals(singleRemoved, entity))
                    {
                        hasSingleRemoved = false;
                        continue;
                    }

                    (added ??= new HashSet<object>(ReferenceEqualityComparer.Instance)).Add(entity);
                }
            }

            if (removed == null && hasSingleRemoved)
            {
                removed = new HashSet<object>(ReferenceEqualityComparer.Instance) { singleRemoved! };
            }

            if (added == null && removed is not { Count: > 0 })
            {
                return navigationBase is INavigation nullableCollection && nullableCollection.IsNullableCollection()
                    && DetectCollectionNullnessChange(entry, nullableCollection);
            }

            added ??= new HashSet<object>(ReferenceEqualityComparer.Instance);
            removed ??= new HashSet<object>(ReferenceEqualityComparer.Instance);
            if (_loggingOptions.IsSensitiveDataLoggingEnabled)
            {
                if (navigationBase is INavigation navigation)
                {
                    _logger.CollectionChangeDetectedSensitive(entry, navigation, added, removed);
                }
                else if (navigationBase is ISkipNavigation skipNavigation)
                {
                    _logger.SkipCollectionChangeDetectedSensitive(entry, skipNavigation, added, removed);
                }
            }
            else
            {
                if (navigationBase is INavigation navigation)
                {
                    _logger.CollectionChangeDetected(entry, navigation, added, removed);
                }
                else if (navigationBase is ISkipNavigation skipNavigation)
                {
                    _logger.SkipCollectionChangeDetected(entry, skipNavigation, added, removed);
                }
            }

            stateManager.InternalEntityEntryNotifier.NavigationCollectionChanged(entry, navigationBase, added, removed);

            if (navigationBase is INavigation changedNullableCollection && changedNullableCollection.IsNullableCollection())
            {
                DetectCollectionNullnessChange(entry, changedNullableCollection);
            }

            return true;
        }

        if (!ReferenceEquals(currentValue, snapshotValue))
        {
            Check.DebugAssert(navigationBase is INavigation, "Issue #21673. Non-collection skip navigations not supported.");

            var navigation = (INavigation)navigationBase;
            if (_loggingOptions.IsSensitiveDataLoggingEnabled)
            {
                _logger.ReferenceChangeDetectedSensitive(entry, navigation, snapshotValue, currentValue);
            }
            else
            {
                _logger.ReferenceChangeDetected(entry, navigation, snapshotValue, currentValue);
            }

            stateManager.InternalEntityEntryNotifier.NavigationReferenceChanged(entry, navigation, snapshotValue, currentValue);

            return true;
        }

        return false;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual bool DetectCollectionNullnessChange(InternalEntityEntry entry, INavigation navigation)
    {
        // For nullable collections, a change between null and a non-null collection is tracked against the
        // original value, like other properties. Added entries write the whole collection anyway.
        if (!navigation.IsNullableCollection()
            || navigation.GetOriginalValueIndex() < 0
            || entry.EntityState is not (EntityState.Unchanged or EntityState.Modified)
            || !entry.HasOriginalValuesSnapshot)
        {
            return false;
        }

        // Like for properties, once the navigation is modified, whether by detecting a change or because the state was
        // explicitly set to Modified, it stays modified until the changes are saved or the state is reset.
        if (entry.IsModified(navigation)
            || (entry[navigation] is null) == (entry.GetOriginalValue(navigation) is null))
        {
            return false;
        }

        entry.SetNavigationModified(navigation, true);

        return true;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual (EventHandler<DetectChangesEventArgs>? DetectingAllChanges,
        EventHandler<DetectedChangesEventArgs>? DetectedAllChanges,
        EventHandler<DetectEntityChangesEventArgs>? DetectingEntityChanges,
        EventHandler<DetectedEntityChangesEventArgs>? DetectedEntityChanges) CaptureEvents()
        => (DetectingAllChanges, DetectedAllChanges, DetectingEntityChanges, DetectedEntityChanges);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual void SetEvents(
        EventHandler<DetectChangesEventArgs>? detectingAllChanges,
        EventHandler<DetectedChangesEventArgs>? detectedAllChanges,
        EventHandler<DetectEntityChangesEventArgs>? detectingEntityChanges,
        EventHandler<DetectedEntityChangesEventArgs>? detectedEntityChanges)
    {
        DetectingAllChanges = detectingAllChanges;
        DetectedAllChanges = detectedAllChanges;
        DetectingEntityChanges = detectingEntityChanges;
        DetectedEntityChanges = detectedEntityChanges;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public event EventHandler<DetectEntityChangesEventArgs>? DetectingEntityChanges;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual void OnDetectingEntityChanges(InternalEntityEntry internalEntityEntry)
    {
        var @event = DetectingEntityChanges;
        if (@event != null)
        {
            var changeTracker = internalEntityEntry.StateManager.Context.ChangeTracker;
            var detectChangesEnabled = changeTracker.AutoDetectChangesEnabled;
            try
            {
                changeTracker.AutoDetectChangesEnabled = false;
                @event(changeTracker, new DetectEntityChangesEventArgs(internalEntityEntry));
            }
            finally
            {
                changeTracker.AutoDetectChangesEnabled = detectChangesEnabled;
            }
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public event EventHandler<DetectChangesEventArgs>? DetectingAllChanges;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual void OnDetectingAllChanges(IStateManager stateManager)
    {
        var @event = DetectingAllChanges;

        if (@event != null)
        {
            var changeTracker = stateManager.Context.ChangeTracker;
            var detectChangesEnabled = changeTracker.AutoDetectChangesEnabled;
            try
            {
                changeTracker.AutoDetectChangesEnabled = false;
                @event(changeTracker, new DetectChangesEventArgs());
            }
            finally
            {
                changeTracker.AutoDetectChangesEnabled = detectChangesEnabled;
            }
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public event EventHandler<DetectedEntityChangesEventArgs>? DetectedEntityChanges;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual void OnDetectedEntityChanges(InternalEntityEntry internalEntityEntry, bool changesFound)
    {
        var @event = DetectedEntityChanges;

        if (@event != null)
        {
            var changeTracker = internalEntityEntry.StateManager.Context.ChangeTracker;
            var detectChangesEnabled = changeTracker.AutoDetectChangesEnabled;
            try
            {
                changeTracker.AutoDetectChangesEnabled = false;
                @event(changeTracker, new DetectedEntityChangesEventArgs(internalEntityEntry, changesFound));
            }
            finally
            {
                changeTracker.AutoDetectChangesEnabled = detectChangesEnabled;
            }
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public event EventHandler<DetectedChangesEventArgs>? DetectedAllChanges;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual void OnDetectedAllChanges(IStateManager stateManager, bool changesFound)
    {
        var @event = DetectedAllChanges;

        if (@event != null)
        {
            var changeTracker = stateManager.Context.ChangeTracker;
            var detectChangesEnabled = changeTracker.AutoDetectChangesEnabled;
            try
            {
                changeTracker.AutoDetectChangesEnabled = false;
                @event(changeTracker, new DetectedChangesEventArgs(changesFound));
            }
            finally
            {
                changeTracker.AutoDetectChangesEnabled = detectChangesEnabled;
            }
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual void ResetState()
    {
        DetectingEntityChanges = null;
        DetectedEntityChanges = null;
        DetectingAllChanges = null;
        DetectedAllChanges = null;
    }
}
