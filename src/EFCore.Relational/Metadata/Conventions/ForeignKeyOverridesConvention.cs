// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Metadata.Internal;

namespace Microsoft.EntityFrameworkCore.Metadata.Conventions;

/// <summary>
///     A convention that ensures that the table-specific overrides reference the current foreign key after it's recreated,
///     merged into another one or replaced with one on the base type, and that the ones for a foreign key linking the tables
///     of an entity type are moved to it after it's added.
/// </summary>
/// <remarks>
///     See <see href="https://aka.ms/efcore-docs-conventions">Model building conventions</see> for more information and examples.
/// </remarks>
public class ForeignKeyOverridesConvention :
    IForeignKeyAddedConvention,
    IForeignKeyRemovedConvention,
    IForeignKeyAnnotationChangedConvention,
    IModelFinalizingConvention
{
    /// <summary>
    ///     Creates a new instance of <see cref="ForeignKeyOverridesConvention" />.
    /// </summary>
    /// <param name="dependencies">Parameter object containing dependencies for this convention.</param>
    /// <param name="relationalDependencies"> Parameter object containing relational dependencies for this convention.</param>
    public ForeignKeyOverridesConvention(
        ProviderConventionSetBuilderDependencies dependencies,
        RelationalConventionSetBuilderDependencies relationalDependencies)
    {
        Dependencies = dependencies;
        RelationalDependencies = relationalDependencies;
    }

    /// <summary>
    ///     Dependencies for this service.
    /// </summary>
    protected virtual ProviderConventionSetBuilderDependencies Dependencies { get; }

    /// <summary>
    ///     Relational provider-specific dependencies for this service.
    /// </summary>
    protected virtual RelationalConventionSetBuilderDependencies RelationalDependencies { get; }

    /// <inheritdoc />
    public virtual void ProcessForeignKeyAdded(
        IConventionForeignKeyBuilder foreignKeyBuilder,
        IConventionContext<IConventionForeignKeyBuilder> context)
        => ReattachOverrides(foreignKeyBuilder.Metadata);

    /// <inheritdoc />
    public virtual void ProcessForeignKeyRemoved(
        IConventionEntityTypeBuilder entityTypeBuilder,
        IConventionForeignKey foreignKey,
        IConventionContext<IConventionForeignKey> context)
    {
        // A foreign key on a derived type is removed when an equivalent one is added to the base type
        if (foreignKey.GetOverrides().Any()
            && entityTypeBuilder.Metadata is { IsInModel: true } entityType
            && FindReplacement(entityType, foreignKey) is { } newForeignKey)
        {
            AttachOverrides(newForeignKey, foreignKey.GetOverrides());
        }
    }

    /// <inheritdoc />
    public virtual void ProcessForeignKeyAnnotationChanged(
        IConventionForeignKeyBuilder relationshipBuilder,
        string name,
        IConventionAnnotation? annotation,
        IConventionAnnotation? oldAnnotation,
        IConventionContext<IConventionAnnotation> context)
    {
        if (name != RelationalAnnotationNames.RelationalOverrides
            || annotation == null)
        {
            return;
        }

        var foreignKey = relationshipBuilder.Metadata;
        ReattachOverrides(foreignKey);

        // When foreign keys are merged the new value replaces the existing one, which can have overrides for other tables
        if (oldAnnotation?.Value is IReadOnlyStoreObjectDictionary<IReadOnlyRelationalForeignKeyOverrides> oldOverrides)
        {
            AttachOverrides(foreignKey, oldOverrides.GetValues());
        }
    }

    /// <inheritdoc />
    public virtual void ProcessModelFinalizing(
        IConventionModelBuilder modelBuilder,
        IConventionContext<IConventionModelBuilder> context)
    {
        foreach (var entityType in modelBuilder.Metadata.GetEntityTypes())
        {
            var linkingOverrides = RelationalForeignKeyOverrides.Get(entityType);
            if (linkingOverrides == null
                || entityType.GetDeclaredForeignKeys().FirstOrDefault(fk => fk.IsBaseLinking()) is not { } linkingForeignKey)
            {
                // Overrides that are left on the entity type are detected during validation
                continue;
            }

            AttachOverrides(linkingForeignKey, linkingOverrides);
            entityType.RemoveAnnotation(RelationalAnnotationNames.RelationalOverrides);
        }
    }

    private static IConventionForeignKey? FindReplacement(IConventionEntityType entityType, IConventionForeignKey removedForeignKey)
    {
        // The properties can have different names when they're in shadow state
        if (removedForeignKey.DependentToPrincipal is { } removedNavigation
            && entityType.FindNavigation(removedNavigation.Name) is { IsOnDependent: true } navigation)
        {
            return navigation.ForeignKey;
        }

        // An ownership is replaced when the owner's base type is configured, and often only has a navigation on the principal
        if (removedForeignKey.PrincipalToDependent is { } removedInverse
            && removedForeignKey.PrincipalEntityType is { IsInModel: true } principalEntityType
            && principalEntityType.FindNavigation(removedInverse.Name) is { IsOnDependent: false } inverse
            && inverse.ForeignKey.DeclaringEntityType.IsAssignableFrom(entityType))
        {
            return inverse.ForeignKey;
        }

        return entityType.FindProperties(removedForeignKey.Properties.Select(p => p.Name).ToList()) is { } properties
            ? entityType.FindForeignKey(properties, removedForeignKey.PrincipalKey, removedForeignKey.PrincipalEntityType)
            : null;
    }

    private static void ReattachOverrides(IConventionForeignKey foreignKey)
        => AttachOverrides(foreignKey, foreignKey.GetOverrides().Where(o => o.ForeignKey != foreignKey));

    // The facets that the foreign key already has for a table are kept
    private static void AttachOverrides(IConventionForeignKey foreignKey, IEnumerable<IReadOnlyRelationalForeignKeyOverrides> overrides)
    {
        foreach (var detachedOverrides in overrides.Cast<IConventionRelationalForeignKeyOverrides>().ToList())
        {
            var existingOverrides = foreignKey.RemoveOverrides(detachedOverrides.StoreObject);
            RelationalForeignKeyOverrides.Attach(foreignKey, detachedOverrides);
            if (existingOverrides != null
                && existingOverrides != detachedOverrides)
            {
                RelationalForeignKeyOverrides.Attach(foreignKey, existingOverrides);
            }
        }
    }
}
