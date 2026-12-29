// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using Microsoft.EntityFrameworkCore.Metadata.Internal;

namespace Microsoft.EntityFrameworkCore.Metadata.Builders;

/// <summary>
///     Instances of this class are returned from methods when using the <see cref="ModelBuilder" /> API
///     and it is not designed to be directly constructed in your application code.
/// </summary>
public class OwnedNavigationSplitTableBuilder : IInfrastructure<OwnedNavigationBuilder>
{
    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public OwnedNavigationSplitTableBuilder(in StoreObjectIdentifier storeObject, OwnedNavigationBuilder ownedNavigationBuilder)
    {
        Check.DebugAssert(
            storeObject.StoreObjectType == StoreObjectType.Table,
            "StoreObjectType should be Table, not " + storeObject.StoreObjectType);

        InternalMappingFragment = EntityTypeMappingFragment.GetOrCreate(
            ownedNavigationBuilder.OwnedEntityType, storeObject, ConfigurationSource.Explicit);
        OwnedNavigationBuilder = ownedNavigationBuilder;
    }

    /// <summary>
    ///     The specified table name.
    /// </summary>
    public virtual string Name
        => MappingFragment.StoreObject.Name;

    /// <summary>
    ///     The specified table schema.
    /// </summary>
    public virtual string? Schema
        => MappingFragment.StoreObject.Schema;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    protected virtual EntityTypeMappingFragment InternalMappingFragment { get; }

    /// <summary>
    ///     The mapping fragment being configured.
    /// </summary>
    public virtual IMutableEntityTypeMappingFragment MappingFragment
        => InternalMappingFragment;

    /// <summary>
    ///     The entity type being configured.
    /// </summary>
    public virtual IMutableEntityType Metadata
        => OwnedNavigationBuilder.OwnedEntityType;

    private OwnedNavigationBuilder OwnedNavigationBuilder { get; }

    /// <summary>
    ///     Configures the table to be ignored by migrations.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-migrations">Database migrations</see> for more information.
    /// </remarks>
    /// <param name="excluded">A value indicating whether the table should be managed by migrations.</param>
    /// <returns>The same builder instance so that multiple calls can be chained.</returns>
    public virtual OwnedNavigationSplitTableBuilder ExcludeFromMigrations(bool excluded = true)
    {
        MappingFragment.IsTableExcludedFromMigrations = excluded;

        return this;
    }

    /// <summary>
    ///     Configures whether a row for this table might not exist even when the principal row exists in the main table
    ///     for the entity type.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         When a fragment is optional, a row is only created for it when at least one non-key property mapped to the
    ///         fragment has a non-<see langword="null" /> value. All non-key properties mapped to an optional fragment
    ///         must be configured as nullable for that table.
    ///     </para>
    ///     <para>
    ///         See <see href="https://aka.ms/efcore-docs-table-splitting">Table splitting</see> for more information and examples.
    ///     </para>
    /// </remarks>
    /// <param name="optional">A value indicating whether a row for this table is optional.</param>
    /// <returns>The same builder instance so that multiple calls can be chained.</returns>
    public virtual OwnedNavigationSplitTableBuilder IsOptional(bool optional = true)
    {
        MappingFragment.IsOptional = optional;

        return this;
    }

    /// <summary>
    ///     Configures a database trigger on the table.
    /// </summary>
    /// <param name="modelName">The name of the trigger.</param>
    /// <returns>A builder that can be used to configure the database trigger.</returns>
    /// <remarks>
    ///     <para>
    ///         This method only registers the trigger in the EF model; it does not create the trigger in the database.
    ///         The trigger must be created separately (for example, by adding trigger DDL to a migration using <c>migrationBuilder.Sql(...)</c>).
    ///     </para>
    ///     <para>
    ///         See <see href="https://aka.ms/efcore-docs-triggers">Database triggers</see> for more information and examples.
    ///     </para>
    /// </remarks>
    public virtual TableTriggerBuilder HasTrigger(string modelName)
    {
        var trigger = EntityTypeBuilder.HasTrigger(OwnedNavigationBuilder.OwnedEntityType, modelName).Metadata;
        trigger.SetTableName(Name);
        trigger.SetTableSchema(Schema);

        return new TableTriggerBuilder(trigger);
    }

    /// <summary>
    ///     Maps the property to a column on the current table and returns an object that can be used
    ///     to provide table-specific configuration if the property is mapped to more than one table.
    /// </summary>
    /// <param name="propertyName">The name of the property to be configured.</param>
    /// <returns>An object that can be used to configure the property.</returns>
    public virtual ColumnBuilder Property(string propertyName)
        => new(MappingFragment.StoreObject, OwnedNavigationBuilder.Property(propertyName));

    /// <summary>
    ///     Maps the property to a column on the current table and returns an object that can be used
    ///     to provide table-specific configuration if the property is mapped to more than one table.
    /// </summary>
    /// <typeparam name="TProperty">The type of the property to be configured.</typeparam>
    /// <param name="propertyName">The name of the property to be configured.</param>
    /// <returns>An object that can be used to configure the property.</returns>
    public virtual ColumnBuilder<TProperty> Property<TProperty>(string propertyName)
        => new(MappingFragment.StoreObject, OwnedNavigationBuilder.Property<TProperty>(propertyName));

    /// <summary>
    ///     Returns an object that can be used to provide table-specific configuration for an existing foreign key
    ///     that has a constraint on the current table.
    /// </summary>
    /// <param name="propertyOrNavigationNames">
    ///     The names of the foreign key properties, or the name of a navigation using the foreign key.
    /// </param>
    /// <returns>An object that can be used to configure the foreign key constraint.</returns>
    public virtual ForeignKeyConstraintBuilder ForeignKey(params string[] propertyOrNavigationNames)
    {
        Check.NotEmpty(propertyOrNavigationNames);

        return new ForeignKeyConstraintBuilder(
            TableForeignKeyFinder.FindOverrides(Metadata, MappingFragment.StoreObject, propertyOrNavigationNames));
    }

    /// <summary>
    ///     Returns an object that can be used to provide table-specific configuration for an existing foreign key
    ///     that has a constraint on the current table.
    /// </summary>
    /// <param name="principalEntityTypeName">The name of the principal entity type.</param>
    /// <param name="propertyNames">The names of the foreign key properties.</param>
    /// <param name="principalKeyPropertyNames">
    ///     The names of the referenced properties, or <see langword="null" /> if there's only one matching foreign key.
    /// </param>
    /// <returns>An object that can be used to configure the foreign key constraint.</returns>
    public virtual ForeignKeyConstraintBuilder ForeignKey(
        string principalEntityTypeName,
        string[] propertyNames,
        string[]? principalKeyPropertyNames = null)
    {
        Check.NotEmpty(principalEntityTypeName);
        Check.NotEmpty(propertyNames);

        return new ForeignKeyConstraintBuilder(
            TableForeignKeyFinder.FindOverrides(
                Metadata, MappingFragment.StoreObject, principalEntityTypeName, propertyNames, principalKeyPropertyNames));
    }

    /// <summary>
    ///     Adds or updates an annotation on the table. If an annotation with the key specified in <paramref name="annotation" />
    ///     already exists, its value will be updated.
    /// </summary>
    /// <param name="annotation">The key of the annotation to be added or updated.</param>
    /// <param name="value">The value to be stored in the annotation.</param>
    /// <returns>The same builder instance so that multiple configuration calls can be chained.</returns>
    public virtual OwnedNavigationSplitTableBuilder HasAnnotation(string annotation, object? value)
    {
        Check.NotEmpty(annotation);

        InternalMappingFragment.Builder.HasAnnotation(annotation, value, ConfigurationSource.Explicit);

        return this;
    }

    OwnedNavigationBuilder IInfrastructure<OwnedNavigationBuilder>.Instance
        => OwnedNavigationBuilder;

    #region Hidden System.Object members

    /// <summary>
    ///     Returns a string that represents the current object.
    /// </summary>
    /// <returns>A string that represents the current object.</returns>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public override string? ToString()
        => base.ToString();

    /// <summary>
    ///     Determines whether the specified object is equal to the current object.
    /// </summary>
    /// <param name="obj">The object to compare with the current object.</param>
    /// <returns><see langword="true" /> if the specified object is equal to the current object; otherwise, <see langword="false" />.</returns>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public override bool Equals(object? obj)
        => base.Equals(obj);

    /// <summary>
    ///     Serves as the default hash function.
    /// </summary>
    /// <returns>A hash code for the current object.</returns>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public override int GetHashCode()
        => base.GetHashCode();

    #endregion
}
