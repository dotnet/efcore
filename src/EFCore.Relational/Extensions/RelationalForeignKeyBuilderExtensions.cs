// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

// ReSharper disable once CheckNamespace

namespace Microsoft.EntityFrameworkCore;

/// <summary>
///     Relational database specific extension methods for relationship builders.
/// </summary>
/// <remarks>
///     See <see href="https://aka.ms/efcore-docs-modeling">Modeling entity types and relationships</see> for more information and examples.
/// </remarks>
public static class RelationalForeignKeyBuilderExtensions
{
    /// <summary>
    ///     Configures the foreign key constraint name for this relationship when targeting a relational database.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-modeling">Modeling entity types and relationships</see> for more information and examples.
    /// </remarks>
    /// <param name="referenceCollectionBuilder">The builder being used to configure the relationship.</param>
    /// <param name="name">The name of the foreign key constraint.</param>
    /// <returns>The same builder instance so that multiple calls can be chained.</returns>
    public static ReferenceCollectionBuilder HasConstraintName(
        this ReferenceCollectionBuilder referenceCollectionBuilder,
        string? name)
    {
        Check.NullButNotEmpty(name);

        referenceCollectionBuilder.Metadata.SetConstraintName(name);

        return referenceCollectionBuilder;
    }

    /// <summary>
    ///     Configures the foreign key constraint name for this relationship when targeting a relational database.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-modeling">Modeling entity types and relationships</see> for more information and examples.
    /// </remarks>
    /// <param name="referenceCollectionBuilder">The builder being used to configure the relationship.</param>
    /// <param name="name">The name of the foreign key constraint.</param>
    /// <returns>The same builder instance so that multiple calls can be chained.</returns>
    /// <typeparam name="TEntity">The principal entity type in this relationship.</typeparam>
    /// <typeparam name="TRelatedEntity">The dependent entity type in this relationship.</typeparam>
    public static ReferenceCollectionBuilder<TEntity, TRelatedEntity> HasConstraintName<TEntity, TRelatedEntity>(
        this ReferenceCollectionBuilder<TEntity, TRelatedEntity> referenceCollectionBuilder,
        string? name)
        where TEntity : class
        where TRelatedEntity : class
        => (ReferenceCollectionBuilder<TEntity, TRelatedEntity>)((ReferenceCollectionBuilder)referenceCollectionBuilder).HasConstraintName(
            name);

    /// <summary>
    ///     Configures the foreign key constraint name for this relationship when targeting a relational database.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-modeling">Modeling entity types and relationships</see> for more information and examples.
    /// </remarks>
    /// <param name="referenceReferenceBuilder">The builder being used to configure the relationship.</param>
    /// <param name="name">The name of the foreign key constraint.</param>
    /// <returns>The same builder instance so that multiple calls can be chained.</returns>
    public static ReferenceReferenceBuilder HasConstraintName(
        this ReferenceReferenceBuilder referenceReferenceBuilder,
        string? name)
    {
        Check.NullButNotEmpty(name);

        referenceReferenceBuilder.Metadata.SetConstraintName(name);

        return referenceReferenceBuilder;
    }

    /// <summary>
    ///     Configures the foreign key constraint name for this relationship when targeting a relational database.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-modeling">Modeling entity types and relationships</see> for more information and examples.
    /// </remarks>
    /// <param name="referenceReferenceBuilder">The builder being used to configure the relationship.</param>
    /// <param name="name">The name of the foreign key constraint.</param>
    /// <returns>The same builder instance so that multiple calls can be chained.</returns>
    /// <typeparam name="TEntity">The entity type on one end of the relationship.</typeparam>
    /// <typeparam name="TRelatedEntity">The entity type on the other end of the relationship.</typeparam>
    public static ReferenceReferenceBuilder<TEntity, TRelatedEntity> HasConstraintName<TEntity, TRelatedEntity>(
        this ReferenceReferenceBuilder<TEntity, TRelatedEntity> referenceReferenceBuilder,
        string? name)
        where TEntity : class
        where TRelatedEntity : class
        => (ReferenceReferenceBuilder<TEntity, TRelatedEntity>)((ReferenceReferenceBuilder)referenceReferenceBuilder).HasConstraintName(
            name);

    /// <summary>
    ///     Configures the foreign key constraint name for this relationship when targeting a relational database.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-modeling">Modeling entity types and relationships</see> for more information and examples.
    /// </remarks>
    /// <param name="ownershipBuilder">The builder being used to configure the relationship.</param>
    /// <param name="name">The name of the foreign key constraint.</param>
    /// <returns>The same builder instance so that multiple calls can be chained.</returns>
    public static OwnershipBuilder HasConstraintName(
        this OwnershipBuilder ownershipBuilder,
        string? name)
    {
        Check.NullButNotEmpty(name);

        ownershipBuilder.Metadata.SetConstraintName(name);

        return ownershipBuilder;
    }

    /// <summary>
    ///     Configures the foreign key constraint name for this relationship when targeting a relational database.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-modeling">Modeling entity types and relationships</see> for more information and examples.
    /// </remarks>
    /// <param name="ownershipBuilder">The builder being used to configure the relationship.</param>
    /// <param name="name">The name of the foreign key constraint.</param>
    /// <returns>The same builder instance so that multiple calls can be chained.</returns>
    /// <typeparam name="TEntity">The entity type on one end of the relationship.</typeparam>
    /// <typeparam name="TDependentEntity">The entity type on the other end of the relationship.</typeparam>
    public static OwnershipBuilder<TEntity, TDependentEntity> HasConstraintName<TEntity, TDependentEntity>(
        this OwnershipBuilder<TEntity, TDependentEntity> ownershipBuilder,
        string? name)
        where TEntity : class
        where TDependentEntity : class
        => (OwnershipBuilder<TEntity, TDependentEntity>)((OwnershipBuilder)ownershipBuilder).HasConstraintName(name);

    /// <summary>
    ///     Configures the foreign key constraint name for this relationship when targeting a relational database.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-modeling">Modeling entity types and relationships</see> for more information and examples.
    /// </remarks>
    /// <param name="relationship">The builder being used to configure the relationship.</param>
    /// <param name="name">The name of the foreign key constraint.</param>
    /// <param name="fromDataAnnotation">Indicates whether the configuration was specified using a data annotation.</param>
    /// <returns>
    ///     The same builder instance if the configuration was applied,
    ///     <see langword="null" /> otherwise.
    /// </returns>
    public static IConventionForeignKeyBuilder? HasConstraintName(
        this IConventionForeignKeyBuilder relationship,
        string? name,
        bool fromDataAnnotation = false)
    {
        if (!relationship.CanSetConstraintName(name, fromDataAnnotation))
        {
            return null;
        }

        relationship.Metadata.SetConstraintName(name, fromDataAnnotation);
        return relationship;
    }

    /// <summary>
    ///     Returns a value indicating whether the foreign key constraint name can be set for this relationship
    ///     from the current configuration source
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-modeling">Modeling entity types and relationships</see> for more information and examples.
    /// </remarks>
    /// <param name="relationship">The builder being used to configure the relationship.</param>
    /// <param name="name">The name of the foreign key constraint.</param>
    /// <param name="fromDataAnnotation">Indicates whether the configuration was specified using a data annotation.</param>
    /// <returns><see langword="true" /> if the configuration can be applied.</returns>
    public static bool CanSetConstraintName(
        this IConventionForeignKeyBuilder relationship,
        string? name,
        bool fromDataAnnotation = false)
        => relationship.CanSetAnnotation(RelationalAnnotationNames.Name, name, fromDataAnnotation);

    /// <summary>
    ///     Configures the foreign key constraint name for a particular table.
    /// </summary>
    /// <param name="relationship">The builder being used to configure the relationship.</param>
    /// <param name="name">The name of the foreign key constraint.</param>
    /// <param name="storeObject">The identifier of the table.</param>
    /// <param name="fromDataAnnotation">Indicates whether the configuration was specified using a data annotation.</param>
    /// <returns>
    ///     The same builder instance if the configuration was applied,
    ///     <see langword="null" /> otherwise.
    /// </returns>
    public static IConventionForeignKeyBuilder? HasConstraintName(
        this IConventionForeignKeyBuilder relationship,
        string? name,
        in StoreObjectIdentifier storeObject,
        bool fromDataAnnotation = false)
    {
        if (!relationship.CanSetConstraintName(name, storeObject, fromDataAnnotation))
        {
            return null;
        }

        relationship.Metadata.SetConstraintName(name, storeObject, fromDataAnnotation);
        return relationship;
    }

    /// <summary>
    ///     Returns a value indicating whether the foreign key constraint name for a particular table can be set
    ///     from the current configuration source.
    /// </summary>
    /// <remarks>
    ///     A name configured for all the tables from a higher configuration source can't be overridden for a particular table.
    /// </remarks>
    /// <param name="relationship">The builder being used to configure the relationship.</param>
    /// <param name="name">The name of the foreign key constraint.</param>
    /// <param name="storeObject">The identifier of the table.</param>
    /// <param name="fromDataAnnotation">Indicates whether the configuration was specified using a data annotation.</param>
    /// <returns><see langword="true" /> if the configuration can be applied.</returns>
    public static bool CanSetConstraintName(
        this IConventionForeignKeyBuilder relationship,
        string? name,
        in StoreObjectIdentifier storeObject,
        bool fromDataAnnotation = false)
        => relationship.Metadata.FindOverrides(storeObject) is { ConstraintName: not null } overrides
            ? overrides.ConstraintName == name
            || (fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention)
            .Overrides(overrides.GetConstraintNameConfigurationSource())
            : relationship.CanSetConstraintName(name, fromDataAnnotation);

    /// <summary>
    ///     Configures whether the foreign key constraint is excluded from migrations
    ///     when targeting a relational database.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-modeling">Modeling entity types and relationships</see> for more information and examples.
    /// </remarks>
    /// <param name="referenceCollectionBuilder">The builder being used to configure the relationship.</param>
    /// <param name="excluded">A value indicating whether the foreign key constraint is excluded from migrations.</param>
    /// <returns>The same builder instance so that multiple calls can be chained.</returns>
    public static ReferenceCollectionBuilder ExcludeForeignKeyFromMigrations(
        this ReferenceCollectionBuilder referenceCollectionBuilder,
        bool excluded = true)
    {
        referenceCollectionBuilder.Metadata.SetIsExcludedFromMigrations(excluded);

        return referenceCollectionBuilder;
    }

    /// <summary>
    ///     Configures whether the foreign key constraint is excluded from migrations
    ///     when targeting a relational database.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-modeling">Modeling entity types and relationships</see> for more information and examples.
    /// </remarks>
    /// <param name="referenceCollectionBuilder">The builder being used to configure the relationship.</param>
    /// <param name="excluded">A value indicating whether the foreign key constraint is excluded from migrations.</param>
    /// <returns>The same builder instance so that multiple calls can be chained.</returns>
    /// <typeparam name="TEntity">The principal entity type in this relationship.</typeparam>
    /// <typeparam name="TRelatedEntity">The dependent entity type in this relationship.</typeparam>
    public static ReferenceCollectionBuilder<TEntity, TRelatedEntity> ExcludeForeignKeyFromMigrations<TEntity, TRelatedEntity>(
        this ReferenceCollectionBuilder<TEntity, TRelatedEntity> referenceCollectionBuilder,
        bool excluded = true)
        where TEntity : class
        where TRelatedEntity : class
        => (ReferenceCollectionBuilder<TEntity, TRelatedEntity>)((ReferenceCollectionBuilder)referenceCollectionBuilder)
            .ExcludeForeignKeyFromMigrations(excluded);

    /// <summary>
    ///     Configures whether the foreign key constraint is excluded from migrations
    ///     when targeting a relational database.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-modeling">Modeling entity types and relationships</see> for more information and examples.
    /// </remarks>
    /// <param name="referenceReferenceBuilder">The builder being used to configure the relationship.</param>
    /// <param name="excluded">A value indicating whether the foreign key constraint is excluded from migrations.</param>
    /// <returns>The same builder instance so that multiple calls can be chained.</returns>
    public static ReferenceReferenceBuilder ExcludeForeignKeyFromMigrations(
        this ReferenceReferenceBuilder referenceReferenceBuilder,
        bool excluded = true)
    {
        referenceReferenceBuilder.Metadata.SetIsExcludedFromMigrations(excluded);

        return referenceReferenceBuilder;
    }

    /// <summary>
    ///     Configures whether the foreign key constraint is excluded from migrations
    ///     when targeting a relational database.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-modeling">Modeling entity types and relationships</see> for more information and examples.
    /// </remarks>
    /// <param name="referenceReferenceBuilder">The builder being used to configure the relationship.</param>
    /// <param name="excluded">A value indicating whether the foreign key constraint is excluded from migrations.</param>
    /// <returns>The same builder instance so that multiple calls can be chained.</returns>
    /// <typeparam name="TEntity">The entity type on one end of the relationship.</typeparam>
    /// <typeparam name="TRelatedEntity">The entity type on the other end of the relationship.</typeparam>
    public static ReferenceReferenceBuilder<TEntity, TRelatedEntity> ExcludeForeignKeyFromMigrations<TEntity, TRelatedEntity>(
        this ReferenceReferenceBuilder<TEntity, TRelatedEntity> referenceReferenceBuilder,
        bool excluded = true)
        where TEntity : class
        where TRelatedEntity : class
        => (ReferenceReferenceBuilder<TEntity, TRelatedEntity>)((ReferenceReferenceBuilder)referenceReferenceBuilder)
            .ExcludeForeignKeyFromMigrations(excluded);

    /// <summary>
    ///     Configures whether the foreign key constraint is excluded from migrations
    ///     when targeting a relational database.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-modeling">Modeling entity types and relationships</see> for more information and examples.
    /// </remarks>
    /// <param name="ownershipBuilder">The builder being used to configure the relationship.</param>
    /// <param name="excluded">A value indicating whether the foreign key constraint is excluded from migrations.</param>
    /// <returns>The same builder instance so that multiple calls can be chained.</returns>
    public static OwnershipBuilder ExcludeForeignKeyFromMigrations(
        this OwnershipBuilder ownershipBuilder,
        bool excluded = true)
    {
        ownershipBuilder.Metadata.SetIsExcludedFromMigrations(excluded);

        return ownershipBuilder;
    }

    /// <summary>
    ///     Configures whether the foreign key constraint is excluded from migrations
    ///     when targeting a relational database.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-modeling">Modeling entity types and relationships</see> for more information and examples.
    /// </remarks>
    /// <param name="ownershipBuilder">The builder being used to configure the relationship.</param>
    /// <param name="excluded">A value indicating whether the foreign key constraint is excluded from migrations.</param>
    /// <returns>The same builder instance so that multiple calls can be chained.</returns>
    /// <typeparam name="TEntity">The entity type on one end of the relationship.</typeparam>
    /// <typeparam name="TDependentEntity">The entity type on the other end of the relationship.</typeparam>
    public static OwnershipBuilder<TEntity, TDependentEntity> ExcludeForeignKeyFromMigrations<TEntity, TDependentEntity>(
        this OwnershipBuilder<TEntity, TDependentEntity> ownershipBuilder,
        bool excluded = true)
        where TEntity : class
        where TDependentEntity : class
        => (OwnershipBuilder<TEntity, TDependentEntity>)((OwnershipBuilder)ownershipBuilder).ExcludeForeignKeyFromMigrations(excluded);

    /// <summary>
    ///     Configures whether the foreign key constraint is excluded from migrations
    ///     when targeting a relational database.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-modeling">Modeling entity types and relationships</see> for more information and examples.
    /// </remarks>
    /// <param name="relationship">The builder being used to configure the relationship.</param>
    /// <param name="excluded">A value indicating whether the foreign key constraint is excluded from migrations.</param>
    /// <param name="fromDataAnnotation">Indicates whether the configuration was specified using a data annotation.</param>
    /// <returns>
    ///     The same builder instance if the configuration was applied,
    ///     <see langword="null" /> otherwise.
    /// </returns>
    public static IConventionForeignKeyBuilder? ExcludeForeignKeyFromMigrations(
        this IConventionForeignKeyBuilder relationship,
        bool? excluded,
        bool fromDataAnnotation = false)
    {
        if (!relationship.CanSetExcludeForeignKeyFromMigrations(excluded, fromDataAnnotation))
        {
            return null;
        }

        relationship.Metadata.SetIsExcludedFromMigrations(excluded, fromDataAnnotation);
        return relationship;
    }

    /// <summary>
    ///     Returns a value indicating whether the foreign key constraint exclusion from migrations can be set
    ///     from the current configuration source.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-modeling">Modeling entity types and relationships</see> for more information and examples.
    /// </remarks>
    /// <param name="relationship">The builder being used to configure the relationship.</param>
    /// <param name="excluded">A value indicating whether the foreign key constraint is excluded from migrations.</param>
    /// <param name="fromDataAnnotation">Indicates whether the configuration was specified using a data annotation.</param>
    /// <returns><see langword="true" /> if the configuration can be applied.</returns>
    public static bool CanSetExcludeForeignKeyFromMigrations(
        this IConventionForeignKeyBuilder relationship,
        bool? excluded,
        bool fromDataAnnotation = false)
        => relationship.CanSetAnnotation(RelationalAnnotationNames.IsForeignKeyExcludedFromMigrations, excluded, fromDataAnnotation);

    /// <summary>
    ///     Configures whether checking of the foreign key constraint can be deferred until the end of the transaction
    ///     when targeting a relational database.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-modeling">Modeling entity types and relationships</see> for more information and examples.
    /// </remarks>
    /// <param name="referenceCollectionBuilder">The builder being used to configure the relationship.</param>
    /// <param name="deferrability">A value indicating whether checking of the foreign key constraint can be deferred.</param>
    /// <returns>The same builder instance so that multiple calls can be chained.</returns>
    public static ReferenceCollectionBuilder HasDeferrability(
        this ReferenceCollectionBuilder referenceCollectionBuilder,
        ConstraintDeferrability deferrability)
    {
        referenceCollectionBuilder.Metadata.SetDeferrability(deferrability);

        return referenceCollectionBuilder;
    }

    /// <summary>
    ///     Configures whether checking of the foreign key constraint can be deferred until the end of the transaction
    ///     when targeting a relational database.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-modeling">Modeling entity types and relationships</see> for more information and examples.
    /// </remarks>
    /// <param name="referenceCollectionBuilder">The builder being used to configure the relationship.</param>
    /// <param name="deferrability">A value indicating whether checking of the foreign key constraint can be deferred.</param>
    /// <returns>The same builder instance so that multiple calls can be chained.</returns>
    /// <typeparam name="TEntity">The principal entity type in this relationship.</typeparam>
    /// <typeparam name="TRelatedEntity">The dependent entity type in this relationship.</typeparam>
    public static ReferenceCollectionBuilder<TEntity, TRelatedEntity> HasDeferrability<TEntity, TRelatedEntity>(
        this ReferenceCollectionBuilder<TEntity, TRelatedEntity> referenceCollectionBuilder,
        ConstraintDeferrability deferrability)
        where TEntity : class
        where TRelatedEntity : class
        => (ReferenceCollectionBuilder<TEntity, TRelatedEntity>)((ReferenceCollectionBuilder)referenceCollectionBuilder)
            .HasDeferrability(deferrability);

    /// <summary>
    ///     Configures whether checking of the foreign key constraint can be deferred until the end of the transaction
    ///     when targeting a relational database.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-modeling">Modeling entity types and relationships</see> for more information and examples.
    /// </remarks>
    /// <param name="referenceReferenceBuilder">The builder being used to configure the relationship.</param>
    /// <param name="deferrability">A value indicating whether checking of the foreign key constraint can be deferred.</param>
    /// <returns>The same builder instance so that multiple calls can be chained.</returns>
    public static ReferenceReferenceBuilder HasDeferrability(
        this ReferenceReferenceBuilder referenceReferenceBuilder,
        ConstraintDeferrability deferrability)
    {
        referenceReferenceBuilder.Metadata.SetDeferrability(deferrability);

        return referenceReferenceBuilder;
    }

    /// <summary>
    ///     Configures whether checking of the foreign key constraint can be deferred until the end of the transaction
    ///     when targeting a relational database.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-modeling">Modeling entity types and relationships</see> for more information and examples.
    /// </remarks>
    /// <param name="referenceReferenceBuilder">The builder being used to configure the relationship.</param>
    /// <param name="deferrability">A value indicating whether checking of the foreign key constraint can be deferred.</param>
    /// <returns>The same builder instance so that multiple calls can be chained.</returns>
    /// <typeparam name="TEntity">The entity type on one end of the relationship.</typeparam>
    /// <typeparam name="TRelatedEntity">The entity type on the other end of the relationship.</typeparam>
    public static ReferenceReferenceBuilder<TEntity, TRelatedEntity> HasDeferrability<TEntity, TRelatedEntity>(
        this ReferenceReferenceBuilder<TEntity, TRelatedEntity> referenceReferenceBuilder,
        ConstraintDeferrability deferrability)
        where TEntity : class
        where TRelatedEntity : class
        => (ReferenceReferenceBuilder<TEntity, TRelatedEntity>)((ReferenceReferenceBuilder)referenceReferenceBuilder)
            .HasDeferrability(deferrability);

    /// <summary>
    ///     Configures whether checking of the foreign key constraint can be deferred until the end of the transaction
    ///     when targeting a relational database.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-modeling">Modeling entity types and relationships</see> for more information and examples.
    /// </remarks>
    /// <param name="ownershipBuilder">The builder being used to configure the relationship.</param>
    /// <param name="deferrability">A value indicating whether checking of the foreign key constraint can be deferred.</param>
    /// <returns>The same builder instance so that multiple calls can be chained.</returns>
    public static OwnershipBuilder HasDeferrability(
        this OwnershipBuilder ownershipBuilder,
        ConstraintDeferrability deferrability)
    {
        ownershipBuilder.Metadata.SetDeferrability(deferrability);

        return ownershipBuilder;
    }

    /// <summary>
    ///     Configures whether checking of the foreign key constraint can be deferred until the end of the transaction
    ///     when targeting a relational database.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-modeling">Modeling entity types and relationships</see> for more information and examples.
    /// </remarks>
    /// <param name="ownershipBuilder">The builder being used to configure the relationship.</param>
    /// <param name="deferrability">A value indicating whether checking of the foreign key constraint can be deferred.</param>
    /// <returns>The same builder instance so that multiple calls can be chained.</returns>
    /// <typeparam name="TEntity">The entity type on one end of the relationship.</typeparam>
    /// <typeparam name="TDependentEntity">The entity type on the other end of the relationship.</typeparam>
    public static OwnershipBuilder<TEntity, TDependentEntity> HasDeferrability<TEntity, TDependentEntity>(
        this OwnershipBuilder<TEntity, TDependentEntity> ownershipBuilder,
        ConstraintDeferrability deferrability)
        where TEntity : class
        where TDependentEntity : class
        => (OwnershipBuilder<TEntity, TDependentEntity>)((OwnershipBuilder)ownershipBuilder).HasDeferrability(deferrability);

    /// <summary>
    ///     Configures whether checking of the foreign key constraint can be deferred until the end of the transaction
    ///     when targeting a relational database.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-modeling">Modeling entity types and relationships</see> for more information and examples.
    /// </remarks>
    /// <param name="relationship">The builder being used to configure the relationship.</param>
    /// <param name="deferrability">A value indicating whether checking of the foreign key constraint can be deferred.</param>
    /// <param name="fromDataAnnotation">Indicates whether the configuration was specified using a data annotation.</param>
    /// <returns>
    ///     The same builder instance if the configuration was applied,
    ///     <see langword="null" /> otherwise.
    /// </returns>
    public static IConventionForeignKeyBuilder? HasDeferrability(
        this IConventionForeignKeyBuilder relationship,
        ConstraintDeferrability? deferrability,
        bool fromDataAnnotation = false)
    {
        if (!relationship.CanSetDeferrability(deferrability, fromDataAnnotation))
        {
            return null;
        }

        relationship.Metadata.SetDeferrability(deferrability, fromDataAnnotation);
        return relationship;
    }

    /// <summary>
    ///     Returns a value indicating whether the deferrability of the foreign key constraint can be set
    ///     from the current configuration source.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-modeling">Modeling entity types and relationships</see> for more information and examples.
    /// </remarks>
    /// <param name="relationship">The builder being used to configure the relationship.</param>
    /// <param name="deferrability">A value indicating whether checking of the foreign key constraint can be deferred.</param>
    /// <param name="fromDataAnnotation">Indicates whether the configuration was specified using a data annotation.</param>
    /// <returns><see langword="true" /> if the configuration can be applied.</returns>
    public static bool CanSetDeferrability(
        this IConventionForeignKeyBuilder relationship,
        ConstraintDeferrability? deferrability,
        bool fromDataAnnotation = false)
        => relationship.CanSetAnnotation(RelationalAnnotationNames.Deferrability, deferrability, fromDataAnnotation);

    /// <summary>
    ///     Configures the action performed by the database when a value of the referenced key is updated.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This only affects the database schema. EF itself never updates key values of tracked entities.
    ///     </para>
    ///     <para>
    ///         See <see href="https://aka.ms/efcore-docs-modeling">Modeling entity types and relationships</see> for more information and examples.
    ///     </para>
    /// </remarks>
    /// <param name="referenceCollectionBuilder">The builder being used to configure the relationship.</param>
    /// <param name="onUpdateAction">The action to perform.</param>
    /// <returns>The same builder instance so that multiple calls can be chained.</returns>
    public static ReferenceCollectionBuilder OnUpdate(
        this ReferenceCollectionBuilder referenceCollectionBuilder,
        ReferentialAction onUpdateAction)
    {
        referenceCollectionBuilder.Metadata.SetOnUpdateAction(onUpdateAction);

        return referenceCollectionBuilder;
    }

    /// <summary>
    ///     Configures the action performed by the database when a value of the referenced key is updated.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This only affects the database schema. EF itself never updates key values of tracked entities.
    ///     </para>
    ///     <para>
    ///         See <see href="https://aka.ms/efcore-docs-modeling">Modeling entity types and relationships</see> for more information and examples.
    ///     </para>
    /// </remarks>
    /// <param name="referenceCollectionBuilder">The builder being used to configure the relationship.</param>
    /// <param name="onUpdateAction">The action to perform.</param>
    /// <returns>The same builder instance so that multiple calls can be chained.</returns>
    /// <typeparam name="TEntity">The principal entity type in this relationship.</typeparam>
    /// <typeparam name="TRelatedEntity">The dependent entity type in this relationship.</typeparam>
    public static ReferenceCollectionBuilder<TEntity, TRelatedEntity> OnUpdate<TEntity, TRelatedEntity>(
        this ReferenceCollectionBuilder<TEntity, TRelatedEntity> referenceCollectionBuilder,
        ReferentialAction onUpdateAction)
        where TEntity : class
        where TRelatedEntity : class
        => (ReferenceCollectionBuilder<TEntity, TRelatedEntity>)((ReferenceCollectionBuilder)referenceCollectionBuilder).OnUpdate(onUpdateAction);

    /// <summary>
    ///     Configures the action performed by the database when a value of the referenced key is updated.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This only affects the database schema. EF itself never updates key values of tracked entities.
    ///     </para>
    ///     <para>
    ///         See <see href="https://aka.ms/efcore-docs-modeling">Modeling entity types and relationships</see> for more information and examples.
    ///     </para>
    /// </remarks>
    /// <param name="referenceReferenceBuilder">The builder being used to configure the relationship.</param>
    /// <param name="onUpdateAction">The action to perform.</param>
    /// <returns>The same builder instance so that multiple calls can be chained.</returns>
    public static ReferenceReferenceBuilder OnUpdate(
        this ReferenceReferenceBuilder referenceReferenceBuilder,
        ReferentialAction onUpdateAction)
    {
        referenceReferenceBuilder.Metadata.SetOnUpdateAction(onUpdateAction);

        return referenceReferenceBuilder;
    }

    /// <summary>
    ///     Configures the action performed by the database when a value of the referenced key is updated.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This only affects the database schema. EF itself never updates key values of tracked entities.
    ///     </para>
    ///     <para>
    ///         See <see href="https://aka.ms/efcore-docs-modeling">Modeling entity types and relationships</see> for more information and examples.
    ///     </para>
    /// </remarks>
    /// <param name="referenceReferenceBuilder">The builder being used to configure the relationship.</param>
    /// <param name="onUpdateAction">The action to perform.</param>
    /// <returns>The same builder instance so that multiple calls can be chained.</returns>
    /// <typeparam name="TEntity">The entity type on one end of the relationship.</typeparam>
    /// <typeparam name="TRelatedEntity">The entity type on the other end of the relationship.</typeparam>
    public static ReferenceReferenceBuilder<TEntity, TRelatedEntity> OnUpdate<TEntity, TRelatedEntity>(
        this ReferenceReferenceBuilder<TEntity, TRelatedEntity> referenceReferenceBuilder,
        ReferentialAction onUpdateAction)
        where TEntity : class
        where TRelatedEntity : class
        => (ReferenceReferenceBuilder<TEntity, TRelatedEntity>)((ReferenceReferenceBuilder)referenceReferenceBuilder).OnUpdate(onUpdateAction);

    /// <summary>
    ///     Configures the action performed by the database when a value of the referenced key is updated.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This only affects the database schema. EF itself never updates key values of tracked entities.
    ///     </para>
    ///     <para>
    ///         See <see href="https://aka.ms/efcore-docs-modeling">Modeling entity types and relationships</see> for more information and examples.
    ///     </para>
    /// </remarks>
    /// <param name="ownershipBuilder">The builder being used to configure the relationship.</param>
    /// <param name="onUpdateAction">The action to perform.</param>
    /// <returns>The same builder instance so that multiple calls can be chained.</returns>
    public static OwnershipBuilder OnUpdate(
        this OwnershipBuilder ownershipBuilder,
        ReferentialAction onUpdateAction)
    {
        ownershipBuilder.Metadata.SetOnUpdateAction(onUpdateAction);

        return ownershipBuilder;
    }

    /// <summary>
    ///     Configures the action performed by the database when a value of the referenced key is updated.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This only affects the database schema. EF itself never updates key values of tracked entities.
    ///     </para>
    ///     <para>
    ///         See <see href="https://aka.ms/efcore-docs-modeling">Modeling entity types and relationships</see> for more information and examples.
    ///     </para>
    /// </remarks>
    /// <param name="ownershipBuilder">The builder being used to configure the relationship.</param>
    /// <param name="onUpdateAction">The action to perform.</param>
    /// <returns>The same builder instance so that multiple calls can be chained.</returns>
    /// <typeparam name="TEntity">The entity type on one end of the relationship.</typeparam>
    /// <typeparam name="TDependentEntity">The entity type on the other end of the relationship.</typeparam>
    public static OwnershipBuilder<TEntity, TDependentEntity> OnUpdate<TEntity, TDependentEntity>(
        this OwnershipBuilder<TEntity, TDependentEntity> ownershipBuilder,
        ReferentialAction onUpdateAction)
        where TEntity : class
        where TDependentEntity : class
        => (OwnershipBuilder<TEntity, TDependentEntity>)((OwnershipBuilder)ownershipBuilder).OnUpdate(onUpdateAction);

    /// <summary>
    ///     Configures the action performed by the database when a value of the referenced key is updated.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-modeling">Modeling entity types and relationships</see> for more information and examples.
    /// </remarks>
    /// <param name="relationship">The builder being used to configure the relationship.</param>
    /// <param name="onUpdateAction">The action to perform.</param>
    /// <param name="fromDataAnnotation">Indicates whether the configuration was specified using a data annotation.</param>
    /// <returns>
    ///     The same builder instance if the configuration was applied,
    ///     <see langword="null" /> otherwise.
    /// </returns>
    public static IConventionForeignKeyBuilder? OnUpdate(
        this IConventionForeignKeyBuilder relationship,
        ReferentialAction? onUpdateAction,
        bool fromDataAnnotation = false)
    {
        if (!relationship.CanSetOnUpdate(onUpdateAction, fromDataAnnotation))
        {
            return null;
        }

        relationship.Metadata.SetOnUpdateAction(onUpdateAction, fromDataAnnotation);
        return relationship;
    }

    /// <summary>
    ///     Returns a value indicating whether the action performed by the database when a value of the referenced key is updated
    ///     can be set from the current configuration source.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-modeling">Modeling entity types and relationships</see> for more information and examples.
    /// </remarks>
    /// <param name="relationship">The builder being used to configure the relationship.</param>
    /// <param name="onUpdateAction">The action to perform.</param>
    /// <param name="fromDataAnnotation">Indicates whether the configuration was specified using a data annotation.</param>
    /// <returns><see langword="true" /> if the configuration can be applied.</returns>
    public static bool CanSetOnUpdate(
        this IConventionForeignKeyBuilder relationship,
        ReferentialAction? onUpdateAction,
        bool fromDataAnnotation = false)
        => relationship.CanSetAnnotation(RelationalAnnotationNames.OnUpdateAction, onUpdateAction, fromDataAnnotation);
}
