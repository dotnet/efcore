// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Text;
using Microsoft.EntityFrameworkCore.Internal;
using Microsoft.EntityFrameworkCore.Metadata.Internal;

// ReSharper disable once CheckNamespace
namespace Microsoft.EntityFrameworkCore;

/// <summary>
///     Foreign key extension methods for relational database metadata.
/// </summary>
/// <remarks>
///     See <see href="https://aka.ms/efcore-docs-modeling">Modeling entity types and relationships</see> for more information and examples.
/// </remarks>
public static class RelationalForeignKeyExtensions
{
    /// <summary>
    ///     Returns the foreign key constraint name.
    /// </summary>
    /// <param name="foreignKey">The foreign key.</param>
    /// <returns>The foreign key constraint name.</returns>
    public static string? GetConstraintName(this IReadOnlyForeignKey foreignKey)
    {
        if (!foreignKey.IsConstrained)
        {
            return null;
        }

        var tableName = foreignKey.DeclaringEntityType.GetTableName();
        if (tableName == null)
        {
            return null;
        }

        var annotation = foreignKey.FindAnnotation(RelationalAnnotationNames.Name);
        return annotation != null
            ? (string?)annotation.Value
            : foreignKey.GetDefaultName();
    }

    /// <summary>
    ///     Returns the foreign key constraint name.
    /// </summary>
    /// <param name="foreignKey">The foreign key.</param>
    /// <param name="storeObject">The identifier of the containing store object.</param>
    /// <param name="principalStoreObject">The identifier of the principal store object.</param>
    /// <returns>The foreign key constraint name.</returns>
    public static string? GetConstraintName(
        this IReadOnlyForeignKey foreignKey,
        in StoreObjectIdentifier storeObject,
        in StoreObjectIdentifier principalStoreObject)
        => foreignKey.GetConstraintName(storeObject, principalStoreObject, null);

    /// <summary>
    ///     Returns the default constraint name that would be used for this foreign key.
    /// </summary>
    /// <param name="foreignKey">The foreign key.</param>
    /// <returns>The default constraint name that would be used for this foreign key.</returns>
    public static string? GetDefaultName(this IReadOnlyForeignKey foreignKey)
    {
        var tableName = foreignKey.DeclaringEntityType.GetTableName();
        var principalTableName = foreignKey.PrincipalEntityType.GetTableName();
        if (tableName == null
            || principalTableName == null)
        {
            return null;
        }

        if (foreignKey.PrincipalEntityType.GetMappingStrategy() == RelationalAnnotationNames.TpcMappingStrategy
            && foreignKey.PrincipalEntityType.GetDerivedTypes().Any(et => StoreObjectIdentifier.Create(et, StoreObjectType.Table) != null))
        {
            return null;
        }

        if (foreignKey.DeclaringEntityType.GetMappingFragments(StoreObjectType.Table).Any()
            || foreignKey.PrincipalEntityType.GetMappingFragments(StoreObjectType.Table).Any())
        {
            // With entity splitting, use the name of the constraint when the foreign key is mapped to a single one
            var fkTable = StoreObjectIdentifier.Table(tableName, foreignKey.DeclaringEntityType.GetSchema());
            string? tableSpecificName = null;
            var constraintCount = 0;
            foreach (var dependentTable in foreignKey.GetMappedStoreObjects(fkTable))
            {
                if (foreignKey.FindPrincipalStoreObject(dependentTable) is { } principalTable
                    && foreignKey.GetDefaultName(dependentTable, principalTable) is { } constraintName)
                {
                    tableSpecificName = constraintName;
                    constraintCount++;
                }
            }

            if (constraintCount == 1)
            {
                return tableSpecificName;
            }
        }

        var name = new StringBuilder()
            .Append("FK_")
            .Append(tableName)
            .Append('_')
            .Append(principalTableName)
            .Append('_')
            .AppendJoin(foreignKey.Properties.Select(p => p.GetColumnName()), "_")
            .ToString();

        return Uniquifier.Truncate(name, foreignKey.DeclaringEntityType.Model.GetMaxIdentifierLength());
    }

    /// <summary>
    ///     Returns the default constraint name that would be used for this foreign key.
    /// </summary>
    /// <param name="foreignKey">The foreign key.</param>
    /// <param name="storeObject">The identifier of the containing store object.</param>
    /// <param name="principalStoreObject">The identifier of the principal store object.</param>
    /// <returns>The default constraint name that would be used for this foreign key.</returns>
    public static string? GetDefaultName(
        this IReadOnlyForeignKey foreignKey,
        in StoreObjectIdentifier storeObject,
        in StoreObjectIdentifier principalStoreObject)
        => foreignKey.GetDefaultName(storeObject, principalStoreObject, null);

    /// <summary>
    ///     Sets the foreign key constraint name.
    /// </summary>
    /// <param name="foreignKey">The foreign key.</param>
    /// <param name="value">The value to set.</param>
    public static void SetConstraintName(this IMutableForeignKey foreignKey, string? value)
        => foreignKey.SetOrRemoveAnnotation(
            RelationalAnnotationNames.Name,
            Check.NullButNotEmpty(value));

    /// <summary>
    ///     Sets the foreign key constraint name.
    /// </summary>
    /// <param name="foreignKey">The foreign key.</param>
    /// <param name="value">The value to set.</param>
    /// <param name="fromDataAnnotation">Indicates whether the configuration was specified using a data annotation.</param>
    /// <returns>The configured name.</returns>
    public static string? SetConstraintName(
        this IConventionForeignKey foreignKey,
        string? value,
        bool fromDataAnnotation = false)
        => (string?)foreignKey.SetOrRemoveAnnotation(
            RelationalAnnotationNames.Name,
            Check.NullButNotEmpty(value),
            fromDataAnnotation)?.Value;

    /// <summary>
    ///     Gets the <see cref="ConfigurationSource" /> for the constraint name.
    /// </summary>
    /// <param name="foreignKey">The foreign key.</param>
    /// <returns>The <see cref="ConfigurationSource" /> for the constraint name.</returns>
    public static ConfigurationSource? GetConstraintNameConfigurationSource(this IConventionForeignKey foreignKey)
        => foreignKey.FindAnnotation(RelationalAnnotationNames.Name)
            ?.GetConfigurationSource();

    /// <summary>
    ///     Gets the foreign key constraints to which the foreign key is mapped.
    /// </summary>
    /// <param name="foreignKey">The foreign key.</param>
    /// <returns>The foreign key constraints to which the foreign key is mapped.</returns>
    public static IEnumerable<IForeignKeyConstraint> GetMappedConstraints(this IForeignKey foreignKey)
    {
        foreignKey.DeclaringEntityType.Model.EnsureRelationalModel();
        return (IEnumerable<IForeignKeyConstraint>?)foreignKey.FindRuntimeAnnotationValue(
                RelationalAnnotationNames.ForeignKeyMappings)
            ?? [];
    }

    /// <summary>
    ///     <para>
    ///         Finds the first <see cref="IForeignKey" /> that is mapped to the same constraint in a shared table-like object.
    ///     </para>
    ///     <para>
    ///         This method is typically used by database providers (and other extensions). It is generally
    ///         not used in application code.
    ///     </para>
    /// </summary>
    /// <param name="foreignKey">The foreign key.</param>
    /// <param name="storeObject">The identifier of the containing store object.</param>
    /// <returns>The foreign key if found, or <see langword="null" /> if none was found.</returns>
    public static IReadOnlyForeignKey? FindSharedObjectRootForeignKey(
        this IReadOnlyForeignKey foreignKey,
        in StoreObjectIdentifier storeObject)
    {
        if (FindPrincipalTable(foreignKey, storeObject) is not { } principalTable)
        {
            return null;
        }

        // A foreign key without a constraint in the table only shares the row. Providers use the ownership, which
        // has no constraint in the shared table, to find the owner sharing the row, even if it's unconstrained.
        // Other foreign keys without a constraint, such as unconstrained ones, don't share anything
        var foreignKeyName = foreignKey.GetConstraintName(storeObject, principalTable);
        if (foreignKeyName == null
            && !foreignKey.IsRowInternal(storeObject))
        {
            return null;
        }

        var rootForeignKey = foreignKey;

        // Limit traversal to avoid getting stuck in a cycle (validation will throw for these later)
        // Using a hashset is detrimental to the perf when there are no cycles
        for (var i = 0; i < Metadata.Internal.RelationalEntityTypeExtensions.MaxEntityTypesSharingTable; i++)
        {
            IReadOnlyForeignKey? linkedForeignKey = null;
            foreach (var otherForeignKey in rootForeignKey.DeclaringEntityType
                         .FindRowInternalForeignKeys(storeObject)
                         .SelectMany(fk => fk.PrincipalEntityType.GetForeignKeys()))
            {
                if (foreignKeyName == null
                        ? !otherForeignKey.IsRowInternal(storeObject)
                        : !otherForeignKey.IsConstrained)
                {
                    continue;
                }

                // A foreign key to a principal that isn't mapped to a table, such as an abstract TPC type, has no constraint
                if (FindPrincipalTable(otherForeignKey, storeObject) is not { } otherPrincipalTable)
                {
                    continue;
                }

                if (otherForeignKey.GetConstraintName(storeObject, otherPrincipalTable) == foreignKeyName)
                {
                    linkedForeignKey = otherForeignKey;
                    break;
                }
            }

            if (linkedForeignKey == null)
            {
                break;
            }

            rootForeignKey = linkedForeignKey;
        }

        return rootForeignKey == foreignKey ? null : rootForeignKey;

        // The principal key can be on an entity splitting fragment of the principal table
        static StoreObjectIdentifier? FindPrincipalTable(IReadOnlyForeignKey foreignKey, in StoreObjectIdentifier storeObject)
            => storeObject.StoreObjectType == StoreObjectType.Table
                ? foreignKey.FindPrincipalStoreObject(storeObject)
                : StoreObjectIdentifier.Create(foreignKey.PrincipalEntityType, StoreObjectType.Table);
    }

    /// <summary>
    ///     Returns a value indicating whether this foreign key is between two entity types
    ///     sharing the same table-like store object.
    /// </summary>
    /// <param name="foreignKey">The foreign key.</param>
    /// <param name="storeObject">The identifier of the store object.</param>
    public static bool IsRowInternal(
        this IReadOnlyForeignKey foreignKey,
        StoreObjectIdentifier storeObject)
    {
        var entityType = foreignKey.DeclaringEntityType;
        var primaryKey = entityType.FindPrimaryKey();
        return primaryKey != null
            && !entityType.IsMappedToJson()
            && foreignKey.PrincipalKey.IsPrimaryKey()
            && !foreignKey.PrincipalEntityType.IsAssignableFrom(foreignKey.DeclaringEntityType)
            && foreignKey.Properties.SequenceEqual(primaryKey.Properties)
            && IsMapped(foreignKey, storeObject);

        static bool IsMapped(IReadOnlyForeignKey foreignKey, StoreObjectIdentifier storeObject)
            => (StoreObjectIdentifier.Create(foreignKey.DeclaringEntityType, storeObject.StoreObjectType) == storeObject
                    || foreignKey.DeclaringEntityType.GetMappingFragments(storeObject.StoreObjectType)
                        .Any(f => f.StoreObject == storeObject))
                && (StoreObjectIdentifier.Create(foreignKey.PrincipalEntityType, storeObject.StoreObjectType) == storeObject
                    || foreignKey.PrincipalEntityType.GetMappingFragments(storeObject.StoreObjectType)
                        .Any(f => f.StoreObject == storeObject));
    }

    /// <summary>
    ///     <para>
    ///         Finds the first <see cref="IMutableForeignKey" /> that is mapped to the same constraint in a shared table-like object.
    ///     </para>
    ///     <para>
    ///         This method is typically used by database providers (and other extensions). It is generally
    ///         not used in application code.
    ///     </para>
    /// </summary>
    /// <param name="foreignKey">The foreign key.</param>
    /// <param name="storeObject">The identifier of the containing store object.</param>
    /// <returns>The foreign key if found, or <see langword="null" /> if none was found.</returns>
    public static IMutableForeignKey? FindSharedObjectRootForeignKey(
        this IMutableForeignKey foreignKey,
        in StoreObjectIdentifier storeObject)
        => (IMutableForeignKey?)((IReadOnlyForeignKey)foreignKey).FindSharedObjectRootForeignKey(storeObject);

    /// <summary>
    ///     <para>
    ///         Finds the first <see cref="IConventionForeignKey" /> that is mapped to the same constraint in a shared table-like object.
    ///     </para>
    ///     <para>
    ///         This method is typically used by database providers (and other extensions). It is generally
    ///         not used in application code.
    ///     </para>
    /// </summary>
    /// <param name="foreignKey">The foreign key.</param>
    /// <param name="storeObject">The identifier of the containing store object.</param>
    /// <returns>The foreign key if found, or <see langword="null" /> if none was found.</returns>
    public static IConventionForeignKey? FindSharedObjectRootForeignKey(
        this IConventionForeignKey foreignKey,
        in StoreObjectIdentifier storeObject)
        => (IConventionForeignKey?)((IReadOnlyForeignKey)foreignKey).FindSharedObjectRootForeignKey(storeObject);

    /// <summary>
    ///     <para>
    ///         Finds the first <see cref="IForeignKey" /> that is mapped to the same constraint in a shared table-like object.
    ///     </para>
    ///     <para>
    ///         This method is typically used by database providers (and other extensions). It is generally
    ///         not used in application code.
    ///     </para>
    /// </summary>
    /// <param name="foreignKey">The foreign key.</param>
    /// <param name="storeObject">The identifier of the containing store object.</param>
    /// <returns>The foreign key if found, or <see langword="null" /> if none was found.</returns>
    public static IForeignKey? FindSharedObjectRootForeignKey(
        this IForeignKey foreignKey,
        in StoreObjectIdentifier storeObject)
        => (IForeignKey?)((IReadOnlyForeignKey)foreignKey).FindSharedObjectRootForeignKey(storeObject);

    /// <summary>
    ///     Returns a value indicating whether the foreign key constraint is excluded from migrations.
    /// </summary>
    /// <param name="foreignKey">The foreign key.</param>
    /// <returns><see langword="true" /> if the foreign key constraint is excluded from migrations.</returns>
    public static bool IsExcludedFromMigrations(this IReadOnlyForeignKey foreignKey)
        => foreignKey is RuntimeForeignKey
            ? throw new InvalidOperationException(CoreStrings.RuntimeModelMissingData)
            : (bool?)foreignKey[RelationalAnnotationNames.IsForeignKeyExcludedFromMigrations] ?? false;

    /// <summary>
    ///     Sets a value indicating whether the foreign key constraint is excluded from migrations.
    /// </summary>
    /// <param name="foreignKey">The foreign key.</param>
    /// <param name="excluded">The value to set.</param>
    public static void SetIsExcludedFromMigrations(this IMutableForeignKey foreignKey, bool? excluded)
        => foreignKey.SetOrRemoveAnnotation(RelationalAnnotationNames.IsForeignKeyExcludedFromMigrations, excluded);

    /// <summary>
    ///     Sets a value indicating whether the foreign key constraint is excluded from migrations.
    /// </summary>
    /// <param name="foreignKey">The foreign key.</param>
    /// <param name="excluded">The value to set.</param>
    /// <param name="fromDataAnnotation">Indicates whether the configuration was specified using a data annotation.</param>
    /// <returns>The configured value.</returns>
    public static bool? SetIsExcludedFromMigrations(
        this IConventionForeignKey foreignKey,
        bool? excluded,
        bool fromDataAnnotation = false)
        => (bool?)foreignKey.SetOrRemoveAnnotation(
            RelationalAnnotationNames.IsForeignKeyExcludedFromMigrations,
            excluded,
            fromDataAnnotation)?.Value;

    /// <summary>
    ///     Gets the <see cref="ConfigurationSource" /> for the foreign key exclusion from migrations.
    /// </summary>
    /// <param name="foreignKey">The foreign key.</param>
    /// <returns>The <see cref="ConfigurationSource" /> for the foreign key exclusion from migrations.</returns>
    public static ConfigurationSource? GetIsExcludedFromMigrationsConfigurationSource(this IConventionForeignKey foreignKey)
        => foreignKey.FindAnnotation(RelationalAnnotationNames.IsForeignKeyExcludedFromMigrations)
            ?.GetConfigurationSource();

    /// <summary>
    ///     Returns a value indicating whether checking of the foreign key constraint can be deferred until the end of the transaction.
    /// </summary>
    /// <param name="foreignKey">The foreign key.</param>
    /// <returns>The deferrability of the foreign key constraint.</returns>
    public static ConstraintDeferrability GetDeferrability(this IReadOnlyForeignKey foreignKey)
        => foreignKey is RuntimeForeignKey
            ? throw new InvalidOperationException(CoreStrings.RuntimeModelMissingData)
            : (ConstraintDeferrability?)foreignKey[RelationalAnnotationNames.Deferrability] ?? ConstraintDeferrability.NotDeferrable;

    /// <summary>
    ///     Sets a value indicating whether checking of the foreign key constraint can be deferred until the end of the transaction.
    /// </summary>
    /// <param name="foreignKey">The foreign key.</param>
    /// <param name="deferrability">The value to set.</param>
    public static void SetDeferrability(this IMutableForeignKey foreignKey, ConstraintDeferrability? deferrability)
        => foreignKey.SetOrRemoveAnnotation(RelationalAnnotationNames.Deferrability, deferrability);

    /// <summary>
    ///     Sets a value indicating whether checking of the foreign key constraint can be deferred until the end of the transaction.
    /// </summary>
    /// <param name="foreignKey">The foreign key.</param>
    /// <param name="deferrability">The value to set.</param>
    /// <param name="fromDataAnnotation">Indicates whether the configuration was specified using a data annotation.</param>
    /// <returns>The configured value.</returns>
    public static ConstraintDeferrability? SetDeferrability(
        this IConventionForeignKey foreignKey,
        ConstraintDeferrability? deferrability,
        bool fromDataAnnotation = false)
        => (ConstraintDeferrability?)foreignKey.SetOrRemoveAnnotation(
            RelationalAnnotationNames.Deferrability,
            deferrability,
            fromDataAnnotation)?.Value;

    /// <summary>
    ///     Gets the <see cref="ConfigurationSource" /> for the deferrability of the foreign key constraint.
    /// </summary>
    /// <param name="foreignKey">The foreign key.</param>
    /// <returns>The <see cref="ConfigurationSource" /> for the deferrability of the foreign key constraint.</returns>
    public static ConfigurationSource? GetDeferrabilityConfigurationSource(this IConventionForeignKey foreignKey)
        => foreignKey.FindAnnotation(RelationalAnnotationNames.Deferrability)?.GetConfigurationSource();

    /// <summary>
    ///     Returns the action performed by the database when a value of the referenced key is updated.
    /// </summary>
    /// <remarks>
    ///     This only affects the database schema. EF itself never updates key values of tracked entities.
    /// </remarks>
    /// <param name="foreignKey">The foreign key.</param>
    /// <returns>The action performed by the database when a value of the referenced key is updated.</returns>
    public static ReferentialAction GetOnUpdateAction(this IReadOnlyForeignKey foreignKey)
        => foreignKey is RuntimeForeignKey
            ? throw new InvalidOperationException(CoreStrings.RuntimeModelMissingData)
            : (ReferentialAction?)foreignKey[RelationalAnnotationNames.OnUpdateAction] ?? ReferentialAction.NoAction;

    /// <summary>
    ///     Sets the action performed by the database when a value of the referenced key is updated.
    /// </summary>
    /// <param name="foreignKey">The foreign key.</param>
    /// <param name="onUpdateAction">The value to set.</param>
    public static void SetOnUpdateAction(this IMutableForeignKey foreignKey, ReferentialAction? onUpdateAction)
        => foreignKey.SetOrRemoveAnnotation(RelationalAnnotationNames.OnUpdateAction, onUpdateAction);

    /// <summary>
    ///     Sets the action performed by the database when a value of the referenced key is updated.
    /// </summary>
    /// <param name="foreignKey">The foreign key.</param>
    /// <param name="onUpdateAction">The value to set.</param>
    /// <param name="fromDataAnnotation">Indicates whether the configuration was specified using a data annotation.</param>
    /// <returns>The configured value.</returns>
    public static ReferentialAction? SetOnUpdateAction(
        this IConventionForeignKey foreignKey,
        ReferentialAction? onUpdateAction,
        bool fromDataAnnotation = false)
        => (ReferentialAction?)foreignKey.SetOrRemoveAnnotation(
            RelationalAnnotationNames.OnUpdateAction,
            onUpdateAction,
            fromDataAnnotation)?.Value;

    /// <summary>
    ///     Gets the <see cref="ConfigurationSource" /> for the action performed by the database when a value of the referenced key
    ///     is updated.
    /// </summary>
    /// <param name="foreignKey">The foreign key.</param>
    /// <returns>The <see cref="ConfigurationSource" /> for the action performed when a value of the referenced key is updated.</returns>
    public static ConfigurationSource? GetOnUpdateActionConfigurationSource(this IConventionForeignKey foreignKey)
        => foreignKey.FindAnnotation(RelationalAnnotationNames.OnUpdateAction)?.GetConfigurationSource();

    /// <summary>
    ///     Sets the foreign key constraint name for a particular table.
    /// </summary>
    /// <param name="foreignKey">The foreign key.</param>
    /// <param name="value">The value to set.</param>
    /// <param name="storeObject">The identifier of the table.</param>
    public static void SetConstraintName(
        this IMutableForeignKey foreignKey,
        string? value,
        in StoreObjectIdentifier storeObject)
        => foreignKey.GetOrCreateOverrides(storeObject).ConstraintName = Check.NullButNotEmpty(value);

    /// <summary>
    ///     Sets the foreign key constraint name for a particular table.
    /// </summary>
    /// <param name="foreignKey">The foreign key.</param>
    /// <param name="value">The value to set.</param>
    /// <param name="storeObject">The identifier of the table.</param>
    /// <param name="fromDataAnnotation">Indicates whether the configuration was specified using a data annotation.</param>
    /// <returns>The configured name.</returns>
    public static string? SetConstraintName(
        this IConventionForeignKey foreignKey,
        string? value,
        in StoreObjectIdentifier storeObject,
        bool fromDataAnnotation = false)
        => foreignKey.GetOrCreateOverrides(storeObject, fromDataAnnotation)
            .SetConstraintName(Check.NullButNotEmpty(value), fromDataAnnotation);

    /// <summary>
    ///     Gets the <see cref="ConfigurationSource" /> for the constraint name for a particular table.
    /// </summary>
    /// <param name="foreignKey">The foreign key.</param>
    /// <param name="storeObject">The identifier of the table.</param>
    /// <returns>The <see cref="ConfigurationSource" /> for the constraint name for a particular table.</returns>
    public static ConfigurationSource? GetConstraintNameConfigurationSource(
        this IConventionForeignKey foreignKey,
        in StoreObjectIdentifier storeObject)
        => foreignKey.FindOverrides(storeObject)?.GetConstraintNameConfigurationSource();

    /// <summary>
    ///     Gets the action that the database performs on the rows of a particular table when the referenced row is deleted.
    /// </summary>
    /// <param name="foreignKey">The foreign key.</param>
    /// <param name="storeObject">The identifier of the table.</param>
    /// <returns>The action that the database performs when the referenced row is deleted.</returns>
    public static ReferentialAction GetOnDeleteAction(this IReadOnlyForeignKey foreignKey, in StoreObjectIdentifier storeObject)
        => foreignKey.FindOverrides(storeObject)?.OnDeleteAction
            ?? RelationalModel.ToReferentialAction(foreignKey.DeleteBehavior);

    /// <summary>
    ///     Gets the action that the database performs on the rows of a particular table when the referenced key is updated.
    /// </summary>
    /// <param name="foreignKey">The foreign key.</param>
    /// <param name="storeObject">The identifier of the table.</param>
    /// <returns>The action that the database performs when the referenced key is updated.</returns>
    public static ReferentialAction GetOnUpdateAction(this IReadOnlyForeignKey foreignKey, in StoreObjectIdentifier storeObject)
        => foreignKey is RuntimeForeignKey
            ? throw new InvalidOperationException(CoreStrings.RuntimeModelMissingData)
            : foreignKey.FindOverrides(storeObject)?.OnUpdateAction
            ?? foreignKey.GetOnUpdateAction();

    /// <summary>
    ///     Returns all the table-specific facet overrides for the foreign key.
    /// </summary>
    /// <param name="foreignKey">The foreign key.</param>
    /// <returns>The facet overrides, ordered by table name.</returns>
    public static IEnumerable<IReadOnlyRelationalForeignKeyOverrides> GetOverrides(this IReadOnlyForeignKey foreignKey)
        => RelationalForeignKeyOverrides.Get(foreignKey) ?? [];

    /// <summary>
    ///     Returns all the table-specific facet overrides for the foreign key.
    /// </summary>
    /// <param name="foreignKey">The foreign key.</param>
    /// <returns>The facet overrides, ordered by table name.</returns>
    public static IEnumerable<IMutableRelationalForeignKeyOverrides> GetOverrides(this IMutableForeignKey foreignKey)
        => RelationalForeignKeyOverrides.Get(foreignKey)?.Cast<IMutableRelationalForeignKeyOverrides>() ?? [];

    /// <summary>
    ///     Returns all the table-specific facet overrides for the foreign key.
    /// </summary>
    /// <param name="foreignKey">The foreign key.</param>
    /// <returns>The facet overrides, ordered by table name.</returns>
    public static IEnumerable<IConventionRelationalForeignKeyOverrides> GetOverrides(this IConventionForeignKey foreignKey)
        => RelationalForeignKeyOverrides.Get(foreignKey)?.Cast<IConventionRelationalForeignKeyOverrides>() ?? [];

    /// <summary>
    ///     Returns all the table-specific facet overrides for the foreign key.
    /// </summary>
    /// <param name="foreignKey">The foreign key.</param>
    /// <returns>The facet overrides, ordered by table name.</returns>
    public static IEnumerable<IRelationalForeignKeyOverrides> GetOverrides(this IForeignKey foreignKey)
        => RelationalForeignKeyOverrides.Get(foreignKey)?.Cast<IRelationalForeignKeyOverrides>() ?? [];

    /// <summary>
    ///     Returns the foreign key facet overrides for a particular table.
    /// </summary>
    /// <param name="foreignKey">The foreign key.</param>
    /// <param name="storeObject">The identifier of the table.</param>
    /// <returns>The facet overrides, or <see langword="null" /> if none have been configured for the table.</returns>
    public static IReadOnlyRelationalForeignKeyOverrides? FindOverrides(
        this IReadOnlyForeignKey foreignKey,
        in StoreObjectIdentifier storeObject)
        => RelationalForeignKeyOverrides.Find(foreignKey, storeObject);

    /// <summary>
    ///     Returns the foreign key facet overrides for a particular table.
    /// </summary>
    /// <param name="foreignKey">The foreign key.</param>
    /// <param name="storeObject">The identifier of the table.</param>
    /// <returns>The facet overrides, or <see langword="null" /> if none have been configured for the table.</returns>
    public static IMutableRelationalForeignKeyOverrides? FindOverrides(
        this IMutableForeignKey foreignKey,
        in StoreObjectIdentifier storeObject)
        => (IMutableRelationalForeignKeyOverrides?)RelationalForeignKeyOverrides.Find(foreignKey, storeObject);

    /// <summary>
    ///     Returns the foreign key facet overrides for a particular table.
    /// </summary>
    /// <param name="foreignKey">The foreign key.</param>
    /// <param name="storeObject">The identifier of the table.</param>
    /// <returns>The facet overrides, or <see langword="null" /> if none have been configured for the table.</returns>
    public static IConventionRelationalForeignKeyOverrides? FindOverrides(
        this IConventionForeignKey foreignKey,
        in StoreObjectIdentifier storeObject)
        => (IConventionRelationalForeignKeyOverrides?)RelationalForeignKeyOverrides.Find(foreignKey, storeObject);

    /// <summary>
    ///     Returns the foreign key facet overrides for a particular table.
    /// </summary>
    /// <param name="foreignKey">The foreign key.</param>
    /// <param name="storeObject">The identifier of the table.</param>
    /// <returns>The facet overrides, or <see langword="null" /> if none have been configured for the table.</returns>
    public static IRelationalForeignKeyOverrides? FindOverrides(this IForeignKey foreignKey, in StoreObjectIdentifier storeObject)
        => (IRelationalForeignKeyOverrides?)RelationalForeignKeyOverrides.Find(foreignKey, storeObject);

    /// <summary>
    ///     Returns the foreign key facet overrides for a particular table, creating them if they don't exist.
    /// </summary>
    /// <param name="foreignKey">The foreign key.</param>
    /// <param name="storeObject">The identifier of the table.</param>
    /// <returns>The facet overrides.</returns>
    public static IMutableRelationalForeignKeyOverrides GetOrCreateOverrides(
        this IMutableForeignKey foreignKey,
        in StoreObjectIdentifier storeObject)
        => RelationalForeignKeyOverrides.GetOrCreate(foreignKey, storeObject, ConfigurationSource.Explicit);

    /// <summary>
    ///     Returns the foreign key facet overrides for a particular table, creating them if they don't exist.
    /// </summary>
    /// <param name="foreignKey">The foreign key.</param>
    /// <param name="storeObject">The identifier of the table.</param>
    /// <param name="fromDataAnnotation">Indicates whether the configuration was specified using a data annotation.</param>
    /// <returns>The facet overrides.</returns>
    public static IConventionRelationalForeignKeyOverrides GetOrCreateOverrides(
        this IConventionForeignKey foreignKey,
        in StoreObjectIdentifier storeObject,
        bool fromDataAnnotation = false)
        => RelationalForeignKeyOverrides.GetOrCreate(
            (IMutableForeignKey)foreignKey, storeObject,
            fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention);

    /// <summary>
    ///     Removes the foreign key facet overrides for a particular table.
    /// </summary>
    /// <param name="foreignKey">The foreign key.</param>
    /// <param name="storeObject">The identifier of the table.</param>
    /// <returns>The removed overrides, or <see langword="null" /> if none have been configured for the table.</returns>
    public static IMutableRelationalForeignKeyOverrides? RemoveOverrides(
        this IMutableForeignKey foreignKey,
        in StoreObjectIdentifier storeObject)
        => RelationalForeignKeyOverrides.Remove(foreignKey, storeObject);

    /// <summary>
    ///     Removes the foreign key facet overrides for a particular table.
    /// </summary>
    /// <param name="foreignKey">The foreign key.</param>
    /// <param name="storeObject">The identifier of the table.</param>
    /// <returns>The removed overrides, or <see langword="null" /> if none have been configured for the table.</returns>
    public static IConventionRelationalForeignKeyOverrides? RemoveOverrides(
        this IConventionForeignKey foreignKey,
        in StoreObjectIdentifier storeObject)
        => RelationalForeignKeyOverrides.Remove((IMutableForeignKey)foreignKey, storeObject);
}
