// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Diagnostics.Internal;

namespace Microsoft.EntityFrameworkCore.Metadata.Conventions;

/// <summary>
///     A convention that creates indexes on foreign key properties unless they are already covered by existing indexes or keys.
/// </summary>
/// <remarks>
///     See <see href="https://aka.ms/efcore-docs-conventions">Model building conventions</see> for more information and examples.
/// </remarks>
public class ForeignKeyIndexConvention :
    IForeignKeyAddedConvention,
    IForeignKeyRemovedConvention,
    IForeignKeyPropertiesChangedConvention,
    IForeignKeyUniquenessChangedConvention,
    IKeyAddedConvention,
    IKeyRemovedConvention,
    IEntityTypeBaseTypeChangedConvention,
    IIndexAddedConvention,
    IIndexRemovedConvention,
    IIndexUniquenessChangedConvention,
    IIndexAnnotationChangedConvention,
    IModelFinalizingConvention
{
    /// <summary>
    ///     Creates a new instance of <see cref="ForeignKeyIndexConvention" />.
    /// </summary>
    /// <param name="dependencies">Parameter object containing dependencies for this convention.</param>
    public ForeignKeyIndexConvention(ProviderConventionSetBuilderDependencies dependencies)
        => Dependencies = dependencies;

    /// <summary>
    ///     Dependencies for this service.
    /// </summary>
    protected virtual ProviderConventionSetBuilderDependencies Dependencies { get; }

    /// <summary>
    ///     Called after a foreign key is added to the entity type.
    /// </summary>
    /// <param name="foreignKeyBuilder">The builder for the foreign key.</param>
    /// <param name="context">Additional information associated with convention execution.</param>
    public virtual void ProcessForeignKeyAdded(
        IConventionForeignKeyBuilder foreignKeyBuilder,
        IConventionContext<IConventionForeignKeyBuilder> context)
    {
        var foreignKey = foreignKeyBuilder.Metadata;
        CreateIndex(foreignKey.Properties, foreignKey.IsUnique, foreignKey.DeclaringEntityType.Builder);
    }

    /// <summary>
    ///     Called after a foreign key is removed.
    /// </summary>
    /// <param name="entityTypeBuilder">The builder for the entity type.</param>
    /// <param name="foreignKey">The removed foreign key.</param>
    /// <param name="context">Additional information associated with convention execution.</param>
    public virtual void ProcessForeignKeyRemoved(
        IConventionEntityTypeBuilder entityTypeBuilder,
        IConventionForeignKey foreignKey,
        IConventionContext<IConventionForeignKey> context)
    {
        if (!entityTypeBuilder.Metadata.IsInModel)
        {
            return;
        }

        OnForeignKeyRemoved(foreignKey.DeclaringEntityType, foreignKey.Properties);
    }

    /// <summary>
    ///     Called after the foreign key properties or principal key are changed.
    /// </summary>
    /// <param name="relationshipBuilder">The builder for the foreign key.</param>
    /// <param name="oldDependentProperties">The old foreign key properties.</param>
    /// <param name="oldPrincipalKey">The old principal key.</param>
    /// <param name="context">Additional information associated with convention execution.</param>
    public virtual void ProcessForeignKeyPropertiesChanged(
        IConventionForeignKeyBuilder relationshipBuilder,
        IReadOnlyList<IConventionProperty> oldDependentProperties,
        IConventionKey oldPrincipalKey,
        IConventionContext<IReadOnlyList<IConventionProperty>> context)
    {
        var foreignKey = relationshipBuilder.Metadata;
        if (!foreignKey.Properties.SequenceEqual(oldDependentProperties))
        {
            OnForeignKeyRemoved(foreignKey.DeclaringEntityType, oldDependentProperties);
            if (relationshipBuilder.Metadata.IsInModel)
            {
                CreateIndex(foreignKey.Properties, foreignKey.IsUnique, foreignKey.DeclaringEntityType.Builder);
            }
        }
    }

    private static void OnForeignKeyRemoved(
        IConventionEntityType declaringType,
        IReadOnlyList<IConventionProperty> foreignKeyProperties)
    {
        var index = declaringType.FindIndex(foreignKeyProperties);
        if (index == null)
        {
            return;
        }

        var otherForeignKeys = declaringType.FindForeignKeys(foreignKeyProperties).ToList();
        if (otherForeignKeys.Count != 0)
        {
            if (index.IsUnique
                && otherForeignKeys.All(fk => !fk.IsUnique))
            {
                index.Builder.IsUnique(false);
            }

            return;
        }

        index.DeclaringEntityType.Builder.HasNoIndex(index);
    }

    /// <summary>
    ///     Called after a key is added to the entity type.
    /// </summary>
    /// <param name="keyBuilder">The builder for the key.</param>
    /// <param name="context">Additional information associated with convention execution.</param>
    public virtual void ProcessKeyAdded(IConventionKeyBuilder keyBuilder, IConventionContext<IConventionKeyBuilder> context)
    {
        var key = keyBuilder.Metadata;
        foreach (var index in key.DeclaringEntityType.GetDerivedTypesInclusive()
                     .SelectMany(t => t.GetDeclaredIndexes())
                     .Where(i => i.CollectionIndices is null && AreIndexedBy(i.Properties, i.IsUnique, key.Properties, true)).ToList())
        {
            RemoveIndex(index);
        }
    }

    /// <summary>
    ///     Called after a key is removed from the entity type.
    /// </summary>
    /// <param name="entityTypeBuilder">The builder for the entity type.</param>
    /// <param name="key">The key.</param>
    /// <param name="context">Additional information associated with convention execution.</param>
    public virtual void ProcessKeyRemoved(
        IConventionEntityTypeBuilder entityTypeBuilder,
        IConventionKey key,
        IConventionContext<IConventionKey> context)
    {
        if (!entityTypeBuilder.Metadata.IsInModel)
        {
            return;
        }

        foreach (var otherForeignKey in key.DeclaringEntityType.GetDerivedTypesInclusive()
                     .SelectMany(t => t.GetDeclaredForeignKeys())
                     .Where(fk => AreIndexedBy(fk.Properties, fk.IsUnique, key.Properties, coveringIndexUnique: true)))
        {
            CreateIndex(otherForeignKey.Properties, otherForeignKey.IsUnique, otherForeignKey.DeclaringEntityType.Builder);
        }
    }

    /// <summary>
    ///     Called after the base type of an entity type changes.
    /// </summary>
    /// <param name="entityTypeBuilder">The builder for the entity type.</param>
    /// <param name="newBaseType">The new base entity type.</param>
    /// <param name="oldBaseType">The old base entity type.</param>
    /// <param name="context">Additional information associated with convention execution.</param>
    public virtual void ProcessEntityTypeBaseTypeChanged(
        IConventionEntityTypeBuilder entityTypeBuilder,
        IConventionEntityType? newBaseType,
        IConventionEntityType? oldBaseType,
        IConventionContext<IConventionEntityType> context)
    {
        if (entityTypeBuilder.Metadata.BaseType != newBaseType)
        {
            return;
        }

        var baseKeys = newBaseType?.GetKeys().ToList();
        var baseIndexes = newBaseType?.GetIndexes().Where(i => i.CollectionIndices is null).ToList();
        foreach (var foreignKey in entityTypeBuilder.Metadata.GetDeclaredForeignKeys()
                     .Concat(entityTypeBuilder.Metadata.GetDerivedForeignKeys()))
        {
            var index = foreignKey.DeclaringEntityType.FindIndex(foreignKey.Properties);
            if (index == null)
            {
                CreateIndex(foreignKey.Properties, foreignKey.IsUnique, foreignKey.DeclaringEntityType.Builder);
            }
            else if (newBaseType != null)
            {
                var coveringKey = baseKeys!.FirstOrDefault(k => AreIndexedBy(
                    foreignKey.Properties, foreignKey.IsUnique, k.Properties, coveringIndexUnique: true));
                if (coveringKey != null)
                {
                    RemoveIndex(index);
                }
                else
                {
                    var coveringIndex = baseIndexes!.FirstOrDefault(i => AreIndexedBy(foreignKey.Properties, foreignKey.IsUnique, i));
                    if (coveringIndex != null)
                    {
                        RemoveIndex(index);
                    }
                }
            }
        }
    }

    /// <summary>
    ///     Called after an index is added to the entity type.
    /// </summary>
    /// <param name="indexBuilder">The builder for the index.</param>
    /// <param name="context">Additional information associated with convention execution.</param>
    public virtual void ProcessIndexAdded(IConventionIndexBuilder indexBuilder, IConventionContext<IConventionIndexBuilder> context)
    {
        var index = indexBuilder.Metadata;

        // Indexes that traverse complex properties neither cover nor are covered by others.
        if (index.CollectionIndices is not null)
        {
            return;
        }

        RemoveCoveredIndexes(index);
    }

    /// <summary>
    ///     Re-evaluates an index after something other than its properties or uniqueness changed which may affect whether it
    ///     covers other indexes. For example, a filter being added to or removed from the index.
    /// </summary>
    /// <remarks>
    ///     Foreign key indexes that were removed or not created because of the index are created if the index doesn't cover
    ///     them any more, and indexes that the index now covers are removed.
    /// </remarks>
    /// <param name="index">The index.</param>
    protected virtual void OnIndexCoverageChanged(IConventionIndex index)
    {
        if (!index.IsInModel
            || index.CollectionIndices is not null)
        {
            return;
        }

        CreateCoveredForeignKeyIndexes(index);
        RemoveCoveredIndexes(index);
    }

    /// <summary>
    ///     Returns a value indicating whether the given index may exclude rows of the table that an index on the given properties
    ///     would include, and so cannot be used in place of such an index. For example, an index with a filter.
    /// </summary>
    /// <remarks>
    ///     This is always <see langword="false" /> by default. Providers override this to account for what makes their indexes partial, for example
    ///     index filters.
    /// </remarks>
    /// <param name="index">The index.</param>
    /// <param name="properties">
    ///     The properties that the index would stand in for. These are the leading properties of the index, or all of them.
    /// </param>
    /// <returns><see langword="true" /> if the index may exclude rows that an index on the properties would include.</returns>
    protected virtual bool IsPartial(IConventionIndex index, IReadOnlyList<IConventionPropertyBase> properties)
        => false;

    private void RemoveCoveredIndexes(IConventionIndex index)
    {
        foreach (var otherIndex in index.DeclaringEntityType.GetDerivedTypesInclusive()
                     .SelectMany(t => t.GetDeclaredIndexes())
                     .Where(i => i != index
                         && i.CollectionIndices is null
                         && AreIndexedBy(i.Properties, i.IsUnique, index.Properties, index.IsUnique)
                         && !IsPartial(index, i.Properties)).ToList())
        {
            RemoveIndex(otherIndex);
        }
    }

    // Creates foreign key indexes for the foreign keys that the index could cover. Nothing is created if another index covers
    // them, so this is safe to call whether the index was removed or changed.
    private void CreateCoveredForeignKeyIndexes(IConventionIndex index)
    {
        foreach (var foreignKey in index.DeclaringEntityType.GetDerivedTypesInclusive()
                     .SelectMany(t => t.GetDeclaredForeignKeys())
                     .Where(fk => AreIndexedBy(fk.Properties, fk.IsUnique, index.Properties, index.IsUnique)).ToList())
        {
            CreateIndex(foreignKey.Properties, foreignKey.IsUnique, foreignKey.DeclaringEntityType.Builder);
        }
    }

    private bool AreIndexedBy(
        IReadOnlyList<IConventionPropertyBase> properties,
        bool unique,
        IConventionIndex coveringIndex)
        => coveringIndex.CollectionIndices is null
            && AreIndexedBy(properties, unique, coveringIndex.Properties, coveringIndex.IsUnique)
            && !IsPartial(coveringIndex, properties);

    /// <summary>
    ///     Called after an index is removed.
    /// </summary>
    /// <param name="entityTypeBuilder">The builder for the entity type.</param>
    /// <param name="index">The removed index.</param>
    /// <param name="context">Additional information associated with convention execution.</param>
    public virtual void ProcessIndexRemoved(
        IConventionEntityTypeBuilder entityTypeBuilder,
        IConventionIndex index,
        IConventionContext<IConventionIndex> context)
    {
        if (!entityTypeBuilder.Metadata.IsInModel)
        {
            return;
        }

        // A removed complex index never covered any FK index, so nothing to re-create.
        if (index.CollectionIndices is not null)
        {
            return;
        }

        CreateCoveredForeignKeyIndexes(index);
    }

    /// <summary>
    ///     Called after the uniqueness for a foreign key is changed.
    /// </summary>
    /// <param name="relationshipBuilder">The builder for the foreign key.</param>
    /// <param name="context">Additional information associated with convention execution.</param>
    public virtual void ProcessForeignKeyUniquenessChanged(
        IConventionForeignKeyBuilder relationshipBuilder,
        IConventionContext<bool?> context)
    {
        var foreignKey = relationshipBuilder.Metadata;
        var index = foreignKey.DeclaringEntityType.FindIndex(foreignKey.Properties);
        if (index == null)
        {
            if (foreignKey.IsUnique)
            {
                CreateIndex(foreignKey.Properties, foreignKey.IsUnique, foreignKey.DeclaringEntityType.Builder);
            }
        }
        else
        {
            if (!foreignKey.IsUnique)
            {
                var coveringKey = foreignKey.DeclaringEntityType.GetKeys()
                    .FirstOrDefault(k => AreIndexedBy(foreignKey.Properties, false, k.Properties, coveringIndexUnique: true));
                if (coveringKey != null)
                {
                    RemoveIndex(index);
                    return;
                }

                var coveringIndex = foreignKey.DeclaringEntityType.GetIndexes()
                    .FirstOrDefault(i => AreIndexedBy(foreignKey.Properties, false, i));
                if (coveringIndex != null)
                {
                    RemoveIndex(index);
                    return;
                }
            }

            index.Builder.IsUnique(foreignKey.IsUnique);
        }
    }

    /// <summary>
    ///     Called after an annotation is changed on an index.
    /// </summary>
    /// <remarks>
    ///     This does nothing by default. It is implemented here so that removing or replacing this convention by its type also
    ///     removes or replaces derived conventions that need to react to index annotations, such as those that take index
    ///     filters into account.
    /// </remarks>
    /// <param name="indexBuilder">The builder for the index.</param>
    /// <param name="name">The annotation name.</param>
    /// <param name="annotation">The new annotation.</param>
    /// <param name="oldAnnotation">The old annotation.</param>
    /// <param name="context">Additional information associated with convention execution.</param>
    public virtual void ProcessIndexAnnotationChanged(
        IConventionIndexBuilder indexBuilder,
        string name,
        IConventionAnnotation? annotation,
        IConventionAnnotation? oldAnnotation,
        IConventionContext<IConventionAnnotation> context)
    {
    }

    /// <summary>
    ///     Called after the uniqueness for an index is changed.
    /// </summary>
    /// <param name="indexBuilder">The builder for the index.</param>
    /// <param name="context">Additional information associated with convention execution.</param>
    public virtual void ProcessIndexUniquenessChanged(
        IConventionIndexBuilder indexBuilder,
        IConventionContext<bool?> context)
    {
        var index = indexBuilder.Metadata;
        if (index.CollectionIndices is not null)
        {
            return;
        }

        if (index.IsUnique)
        {
            foreach (var otherIndex in index.DeclaringEntityType.GetDerivedTypesInclusive()
                         .SelectMany(t => t.GetDeclaredIndexes())
                         .Where(i => i != index
                             && i.CollectionIndices is null
                             && AreIndexedBy(i.Properties, i.IsUnique, index.Properties, coveringIndexUnique: true)
                             && !IsPartial(index, i.Properties))
                         .ToList())
            {
                RemoveIndex(otherIndex);
            }
        }
        else
        {
            foreach (var foreignKey in index.DeclaringEntityType.GetDerivedTypesInclusive()
                         .SelectMany(t => t.GetDeclaredForeignKeys())
                         .Where(fk => fk.IsUnique
                             && AreIndexedBy(fk.Properties, fk.IsUnique, index.Properties, coveringIndexUnique: true)))
            {
                CreateIndex(foreignKey.Properties, foreignKey.IsUnique, foreignKey.DeclaringEntityType.Builder);
            }
        }
    }

    /// <summary>
    ///     Creates an <see cref="IConventionIndex" />.
    /// </summary>
    /// <param name="properties">The properties that constitute the index.</param>
    /// <param name="unique">Whether the index to create should be unique.</param>
    /// <param name="entityTypeBuilder">The builder for the entity type.</param>
    /// <returns>The created index.</returns>
    protected virtual IConventionIndex? CreateIndex(
        IReadOnlyList<IConventionProperty> properties,
        bool unique,
        IConventionEntityTypeBuilder entityTypeBuilder)
    {
        foreach (var key in entityTypeBuilder.Metadata.GetKeys())
        {
            if (AreIndexedBy(properties, unique, key.Properties, coveringIndexUnique: true))
            {
                return null;
            }
        }

        foreach (var existingIndex in entityTypeBuilder.Metadata.GetIndexes())
        {
            if (AreIndexedBy(properties, unique, existingIndex))
            {
                return null;
            }
        }

        var indexBuilder = entityTypeBuilder.HasIndex(properties);
        if (unique)
        {
            indexBuilder?.IsUnique(true);
        }

        return indexBuilder?.Metadata;
    }

    /// <summary>
    ///     Returns a value indicating whether the given properties are already covered by an existing index.
    /// </summary>
    /// <param name="properties">The properties to check.</param>
    /// <param name="unique">Whether the index to create should be unique.</param>
    /// <param name="coveringIndexProperties">The properties of an existing index.</param>
    /// <param name="coveringIndexUnique">Whether the existing index is unique.</param>
    /// <returns><see langword="true" /> if the existing index covers the given properties.</returns>
    protected virtual bool AreIndexedBy(
        IReadOnlyList<IConventionPropertyBase> properties,
        bool unique,
        IReadOnlyList<IConventionPropertyBase> coveringIndexProperties,
        bool coveringIndexUnique)
        => (!unique && coveringIndexProperties.StartsWith(properties))
            || (unique && coveringIndexUnique && coveringIndexProperties.SequenceEqual(properties));

    private static void RemoveIndex(IConventionIndex index)
        => index.DeclaringEntityType.Builder.HasNoIndex(index);

    /// <inheritdoc />
    public virtual void ProcessModelFinalizing(
        IConventionModelBuilder modelBuilder,
        IConventionContext<IConventionModelBuilder> context)
    {
        var definition = CoreResources.LogRedundantIndexRemoved(Dependencies.Logger);
        if (!Dependencies.Logger.ShouldLog(definition)
            && !Dependencies.Logger.DiagnosticSource.IsEnabled(definition.EventId.Name!))
        {
            return;
        }

        foreach (var entityType in modelBuilder.Metadata.GetEntityTypes())
        {
            foreach (var declaredForeignKey in entityType.GetDeclaredForeignKeys())
            {
                foreach (var key in entityType.GetKeys())
                {
                    if (AreIndexedBy(
                            declaredForeignKey.Properties, declaredForeignKey.IsUnique, key.Properties, coveringIndexUnique: true))
                    {
                        if (declaredForeignKey.Properties.Count != key.Properties.Count)
                        {
                            Dependencies.Logger.RedundantIndexRemoved(declaredForeignKey.Properties, key.Properties);
                        }
                    }
                }

                foreach (var existingIndex in entityType.GetIndexes())
                {
                    if (AreIndexedBy(declaredForeignKey.Properties, declaredForeignKey.IsUnique, existingIndex))
                    {
                        if (declaredForeignKey.Properties.Count != existingIndex.Properties.Count)
                        {
                            Dependencies.Logger.RedundantIndexRemoved(declaredForeignKey.Properties, existingIndex.Properties);
                        }
                    }
                }
            }
        }
    }
}
