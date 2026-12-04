// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Metadata.Internal;

namespace Microsoft.EntityFrameworkCore.Metadata.Conventions;

/// <summary>
///     A convention that manipulates names of database objects for entity types that share a table to avoid clashes.
/// </summary>
/// <remarks>
///     See <see href="https://aka.ms/efcore-docs-conventions">Model building conventions</see> for more information and examples.
/// </remarks>
public class SharedTableConvention : IModelFinalizingConvention
{
    /// <summary>
    ///     Creates a new instance of <see cref="SharedTableConvention" />.
    /// </summary>
    /// <param name="dependencies">Parameter object containing dependencies for this convention.</param>
    /// <param name="relationalDependencies"> Parameter object containing relational dependencies for this convention.</param>
    public SharedTableConvention(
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
    public virtual void ProcessModelFinalizing(
        IConventionModelBuilder modelBuilder,
        IConventionContext<IConventionModelBuilder> context)
    {
        var maxLength = modelBuilder.Metadata.GetMaxIdentifierLength();
        var tables = new Dictionary<(string TableName, string? Schema), List<IConventionEntityType>>();

        TryUniquifyTableNames(modelBuilder.Metadata, tables, maxLength);

        var columns = new Dictionary<string, IConventionPropertyBase>();
        var keys = new Dictionary<string, (IConventionKey Key, StoreObjectIdentifier StoreObject)>();
        var foreignKeys = new Dictionary<string, (IConventionForeignKey ForeignKey, StoreObjectIdentifier StoreObject)>();
        var fragmentForeignKeys = new Dictionary<StoreObjectIdentifier, Dictionary<string, (IConventionForeignKey ForeignKey, StoreObjectIdentifier StoreObject)>>();
        var sharedForeignKeys = new Dictionary<IConventionForeignKey, List<IConventionForeignKey>>();
        var indexes = new Dictionary<string, (IConventionIndex Index, StoreObjectIdentifier StoreObject)>();
        var checkConstraints = new Dictionary<(string Name, string? Schema), (IConventionCheckConstraint Constraint, StoreObjectIdentifier StoreObject)>();
        var defaultConstraints = new Dictionary<(string Name, string? Schema), (IConventionProperty Property, StoreObjectIdentifier StoreObject)>();
        var triggers = new Dictionary<string, (IConventionTrigger Trigger, StoreObjectIdentifier StoreObject)>();
        foreach (var schemaGroup in tables.GroupBy(t => t.Key.Schema).OrderBy(g => g.Key))
        {
            if (!KeysUniqueAcrossSchemas)
            {
                keys.Clear();
            }

            foreach (var ((tableName, schema), conventionEntityTypes) in schemaGroup.OrderBy(t => t.Key.TableName))
            {
                columns.Clear();

                if (!KeysUniqueAcrossTables)
                {
                    keys.Clear();
                }

                if (!ForeignKeysUniqueAcrossTables)
                {
                    foreignKeys.Clear();
                    fragmentForeignKeys.Clear();
                    sharedForeignKeys.Clear();
                }

                if (!IndexesUniqueAcrossTables)
                {
                    indexes.Clear();
                }

                if (!CheckConstraintsUniqueAcrossTables)
                {
                    checkConstraints.Clear();
                }

                if (!DefaultConstraintsUniqueAcrossTables)
                {
                    defaultConstraints.Clear();
                }

                if (!TriggersUniqueAcrossTables)
                {
                    triggers.Clear();
                }

                var storeObject = StoreObjectIdentifier.Table(tableName, schema);

                foreach (var entityType in conventionEntityTypes)
                {
                    UniquifyColumnNames(entityType, columns, storeObject, maxLength);
                    UniquifyJsonColumnNames(entityType, columns, storeObject, maxLength);
                }

                foreach (var entityType in conventionEntityTypes)
                {
                    UniquifyKeyNames(entityType, keys, storeObject, maxLength);
                    UniquifyForeignKeyNames(entityType, foreignKeys, fragmentForeignKeys, sharedForeignKeys, storeObject, maxLength);
                    UniquifyIndexNames(entityType, indexes, storeObject, maxLength);
                    UniquifyCheckConstraintNames(entityType, checkConstraints, storeObject, maxLength);
                    UniquifyDefaultConstraintNames(entityType, defaultConstraints, storeObject, maxLength);
                    UniquifyTriggerNames(entityType, triggers, storeObject, maxLength);
                }
            }
        }
    }

    /// <summary>
    ///     Gets a value indicating whether key names should be unique across tables.
    /// </summary>
    protected virtual bool KeysUniqueAcrossTables
        => false;

    /// <summary>
    ///     Gets a value indicating whether key names should be unique across schemas.
    /// </summary>
    protected virtual bool KeysUniqueAcrossSchemas
        => true;

    /// <summary>
    ///     Gets a value indicating whether foreign key names should be unique across tables.
    /// </summary>
    protected virtual bool ForeignKeysUniqueAcrossTables
        => false;

    /// <summary>
    ///     Gets a value indicating whether index names should be unique across tables.
    /// </summary>
    protected virtual bool IndexesUniqueAcrossTables
        => true;

    /// <summary>
    ///     Gets a value indicating whether check constraint names should be unique across tables.
    /// </summary>
    protected virtual bool CheckConstraintsUniqueAcrossTables
        => true;

    /// <summary>
    ///     Gets a value indicating whether trigger names should be unique across tables.
    /// </summary>
    protected virtual bool TriggersUniqueAcrossTables
        => true;

    /// <summary>
    ///     Gets a value indicating whether default constraint names should be unique across tables.
    /// </summary>
    protected virtual bool DefaultConstraintsUniqueAcrossTables
        => false;

    private static void TryUniquifyTableNames(
        IConventionModel model,
        Dictionary<(string Name, string? Schema), List<IConventionEntityType>> tables,
        int maxLength)
    {
        Dictionary<(string Name, string? Schema), Dictionary<(string Name, string? Schema), List<IConventionEntityType>>>?
            clashingTables = null;
        foreach (var entityType in model.GetEntityTypes())
        {
            var tableName = entityType.GetTableName();
            if (tableName == null
                || entityType.FindPrimaryKey() == null)
            {
                continue;
            }

            var table = (Name: tableName, Schema: entityType.GetSchema());

            if (!tables.TryGetValue(table, out var entityTypes))
            {
                entityTypes = [];
                tables[table] = entityTypes;
            }

            if (entityTypes.Count > 0
                && !entityType.FindRowInternalForeignKeys(StoreObjectIdentifier.Table(table.Name, table.Schema)).Any()
                && !entityTypes.Any(t => t.IsAssignableFrom(entityType)))
            {
                entityTypes.Insert(0, entityType);
            }
            else
            {
                entityTypes.Add(entityType);
            }

            if (table.Name.Length == maxLength)
            {
                var originalName = entityType.GetDefaultTableName(truncate: false)!;
                if (originalName.Length == maxLength)
                {
                    continue;
                }

                clashingTables ??=
                    [];

                if (!clashingTables.TryGetValue(table, out var clashingSubTables))
                {
                    clashingSubTables = [];
                    clashingTables[table] = clashingSubTables;
                }

                if (!clashingSubTables.TryGetValue((originalName, table.Schema), out var subTable))
                {
                    subTable = [];
                    clashingSubTables[(originalName, table.Schema)] = subTable;
                }

                subTable.Add(entityType);
            }
        }

        if (clashingTables == null)
        {
            return;
        }

        // Some entity types might end up mapped to the same table after the table name is truncated,
        // so we need to map them to different tables as was intended initially
        foreach (var (table, value) in clashingTables)
        {
            var oldTable = tables[table];
            foreach (var subTable in value.Values.Skip(1))
            {
                var uniqueName = Uniquifier.Uniquify(table.Name, tables, n => (n, table.Schema), maxLength);
                tables[(uniqueName, table.Schema)] = subTable;
                foreach (var entityType in subTable)
                {
                    entityType.Builder.ToTable(uniqueName);
                    oldTable.Remove(entityType);
                }
            }
        }
    }

    private static void UniquifyColumnNames(
        IConventionTypeBase type,
        Dictionary<string, IConventionPropertyBase> columns,
        in StoreObjectIdentifier storeObject,
        int maxLength)
    {
        foreach (var property in type.GetProperties())
        {
            var columnName = property.GetColumnName(storeObject);
            if (columnName == null)
            {
                continue;
            }

            if (!columns.TryGetValue(columnName, out var otherPropertyBase))
            {
                columns[columnName] = property;
                continue;
            }

            if (property == otherPropertyBase)
            {
                continue;
            }

            if (otherPropertyBase is not IConventionProperty otherProperty)
            {
                if (TryUniquifyColumnName(otherPropertyBase, property, columnName, columns, storeObject, prefix: null, maxLength))
                {
                    columns[columnName] = property;
                }
                else if (CanUniquifyScalarColumn(property, columnName, storeObject))
                {
                    TryUniquifyColumnName(
                        property, otherPropertyBase, columnName, columns, storeObject, property.DeclaringType.ShortName(), maxLength);
                }

                continue;
            }

            var declaringEntityType = property.DeclaringType.ContainingEntityType;
            var otherDeclaringEntityType = otherProperty.DeclaringType.ContainingEntityType;
            var sameHierarchy = declaringEntityType.IsAssignableFrom(otherDeclaringEntityType)
                || otherDeclaringEntityType.IsAssignableFrom(declaringEntityType);
#pragma warning disable EF1001 // Internal EF Core API usage.
            var identifyingMemberInfo = property.GetIdentifyingMemberInfo();
            var isInheritedSharedMember =
                !sameHierarchy
                && type is not IConventionComplexType
                && otherProperty.DeclaringType is IConventionEntityType
                && identifyingMemberInfo != null
                && identifyingMemberInfo.DeclaringType != type.ClrType
                && identifyingMemberInfo.IsSameAs(otherProperty.GetIdentifyingMemberInfo());
#pragma warning restore EF1001 // Internal EF Core API usage.
            if (isInheritedSharedMember
                || (!sameHierarchy && property.IsPrimaryKey() && otherProperty.IsPrimaryKey())
                || (property.IsConcurrencyToken && otherProperty.IsConcurrencyToken
                    && (!sameHierarchy || property.IsShadowProperty() || otherProperty.IsShadowProperty()))
                || (!property.Builder.CanSetColumnName(null) && !otherProperty.Builder.CanSetColumnName(null)))
            {
                // Handle this with a default value convention #9329
                if (property.GetAfterSaveBehavior() == PropertySaveBehavior.Save
                    && property.ValueGenerated is ValueGenerated.Never or ValueGenerated.OnUpdateSometimes)
                {
                    property.Builder.ValueGenerated(ValueGenerated.OnUpdateSometimes);
                }

                if (otherProperty.GetAfterSaveBehavior() == PropertySaveBehavior.Save
                    && otherProperty.ValueGenerated is ValueGenerated.Never or ValueGenerated.OnUpdateSometimes)
                {
                    otherProperty.Builder.ValueGenerated(ValueGenerated.OnUpdateSometimes);
                }

                continue;
            }

            var differentTypes = declaringEntityType != otherDeclaringEntityType;
            var complexPropertyCollision = property.DeclaringType is IConventionComplexType
                || otherProperty.DeclaringType is IConventionComplexType;
            if (!differentTypes
                || !sameHierarchy
                || (complexPropertyCollision
                    && (declaringEntityType.IsStrictlyDerivedFrom(otherDeclaringEntityType)
                        || !otherProperty.Builder.CanSetColumnName(null)
                        || !otherProperty.Builder.CanSetColumnName(null, storeObject)))
                || declaringEntityType.FindRowInternalForeignKeys(storeObject).Any())
            {
                var prefix = CreatePrefix(property.DeclaringType, otherProperty.DeclaringType);
                if (TryUniquifyColumnName(property, otherProperty, columnName, columns, storeObject, prefix, maxLength))
                {
                    continue;
                }
            }

            if (!differentTypes
                || !sameHierarchy
                || (complexPropertyCollision
                    && (otherDeclaringEntityType.IsStrictlyDerivedFrom(declaringEntityType)
                        || !property.Builder.CanSetColumnName(null)
                        || !property.Builder.CanSetColumnName(null, storeObject)))
                || otherDeclaringEntityType.FindRowInternalForeignKeys(storeObject).Any())
            {
                var prefix = CreatePrefix(otherProperty.DeclaringType, property.DeclaringType);
                if (TryUniquifyColumnName(otherProperty, property, columnName, columns, storeObject, prefix, maxLength))
                {
                    columns[columnName] = property;
                }
            }
        }

        foreach (var complexProperty in type.GetComplexProperties())
        {
            UniquifyColumnNames(complexProperty.ComplexType, columns, storeObject, maxLength);
        }

        static string CreatePrefix(IReadOnlyTypeBase type, IReadOnlyTypeBase otherType)
        {
            var prefix = type.ShortName();
            return prefix == otherType.ShortName()
                && type is IComplexType complexType
                && otherType is IComplexType othertComplexType
                    ? CreatePrefix(complexType.ComplexProperty.DeclaringType, othertComplexType.ComplexProperty.DeclaringType)
                    : prefix;
        }
    }

    private static void UniquifyJsonColumnNames(
        IConventionTypeBase type,
        Dictionary<string, IConventionPropertyBase> columns,
        in StoreObjectIdentifier storeObject,
        int maxLength)
    {
        foreach (var (property, columnName) in GetColumnMappings(type, storeObject))
        {
            if (property is IConventionProperty)
            {
                continue;
            }

            if (!columns.TryGetValue(columnName, out var otherProperty)
                || property == otherProperty
                || HaveCompatibleJsonMappings(property, otherProperty))
            {
                columns[columnName] = property;
                continue;
            }

            if (TryUniquifyColumnName(property, otherProperty, columnName, columns, storeObject, prefix: null, maxLength))
            {
                continue;
            }

            if (otherProperty is IConventionProperty scalarProperty
                && !CanUniquifyScalarColumn(scalarProperty, columnName, storeObject))
            {
                continue;
            }

            var prefix = otherProperty is IConventionProperty ? otherProperty.DeclaringType.ShortName() : null;
            if (TryUniquifyColumnName(otherProperty, property, columnName, columns, storeObject, prefix, maxLength))
            {
                columns[columnName] = property;
            }
        }
    }

    private static bool HaveCompatibleJsonMappings(IConventionPropertyBase property, IConventionPropertyBase otherProperty)
        => property is IConventionComplexProperty complexProperty
            && otherProperty is IConventionComplexProperty otherComplexProperty
            && complexProperty.IsCollection == otherComplexProperty.IsCollection
            && complexProperty.ComplexType.IsInDisjointHierarchyBranch(otherComplexProperty.ComplexType);

    private static IEnumerable<(IConventionPropertyBase Property, string Name)> GetColumnMappings(
        IConventionTypeBase type,
        StoreObjectIdentifier storeObject)
    {
        if (type.IsMappedToJson())
        {
            IConventionPropertyBase? property = type is IConventionComplexType complexType
                ? complexType.ComplexProperty
                : ((IConventionEntityType)type).FindOwnership()?.PrincipalToDependent;
            if (property != null
                && !property.DeclaringType.IsMappedToJson()
                && type.GetContainerColumnName(storeObject) is { Length: > 0 } columnName)
            {
                yield return (property, columnName);
            }

            yield break;
        }

        foreach (var member in type.GetMembers())
        {
            if (member is IConventionProperty property)
            {
                if (property.GetColumnName(storeObject) is { } columnName)
                {
                    yield return (property, columnName);
                }

                continue;
            }

            IConventionTypeBase? nestedType = member switch
            {
                IConventionComplexProperty complexProperty => complexProperty.ComplexType,
                IConventionNavigation { IsOnDependent: false, ForeignKey.IsOwnership: true } navigation
                    => navigation.TargetEntityType,
                _ => null
            };

            if (nestedType != null)
            {
                foreach (var mapping in GetColumnMappings(nestedType, storeObject))
                {
                    yield return mapping;
                }
            }
        }
    }

    private static bool CanUniquifyScalarColumn(
        IConventionProperty property,
        string columnName,
        StoreObjectIdentifier storeObject)
        => !property.IsPrimaryKey()
            && !property.IsConcurrencyToken
            && property.DeclaringType.Model.GetEntityTypes()
                .SelectMany(e => GetColumnMappings(e, storeObject))
                .All(m => m.Property is not IConventionProperty || m.Name != columnName || m.Property == property);

    private static bool TryUniquifyColumnName(
        IConventionPropertyBase property,
        IConventionPropertyBase otherProperty,
        string columnName,
        Dictionary<string, IConventionPropertyBase> properties,
        in StoreObjectIdentifier storeObject,
        string? prefix,
        int maxLength)
    {
        if (property is IConventionProperty scalarProperty)
        {
            if (!scalarProperty.Builder.CanSetColumnName(null)
                || !scalarProperty.Builder.CanSetColumnName(null, storeObject))
            {
                return false;
            }

            if (prefix != null)
            {
                columnName = prefix + "_" + columnName;
            }

            columnName = Uniquifier.Uniquify(columnName, properties, maxLength);
            if (scalarProperty.Builder.HasColumnName(columnName, storeObject) == null)
            {
                return false;
            }
        }
        else
        {
            if (!CanUniquifyJsonColumn(property))
            {
                return false;
            }

            var table = storeObject;
            var reservedNames = properties.Keys.ToHashSet();
            var jsonProperties = new List<IConventionPropertyBase> { property };
            foreach (var (columnProperty, name) in property.DeclaringType.Model.GetEntityTypes()
                         .SelectMany(e => GetColumnMappings(e, table)))
            {
                reservedNames.Add(name);
                if (name != columnName
                    || !HaveCompatibleJsonMappings(property, columnProperty)
                    || HaveCompatibleJsonMappings(otherProperty, columnProperty)
                    || jsonProperties.Contains(columnProperty))
                {
                    continue;
                }

                if (!CanUniquifyJsonColumn(columnProperty))
                {
                    return false;
                }

                jsonProperties.Add(columnProperty);
            }

            if (properties.TryGetValue(columnName, out var existingProperty)
                && jsonProperties.Contains(existingProperty))
            {
                properties.Remove(columnName);
            }

            foreach (var jsonProperty in jsonProperties)
            {
                var name = Uniquifier.Uniquify(columnName, reservedNames, maxLength);
                ((IMutableTypeBase)GetTargetType(jsonProperty)).SetContainerColumnName(name);
                reservedNames.Add(name);
                properties[name] = jsonProperty;
            }

            return true;
        }

        properties[columnName] = property;
        return true;

        static bool CanUniquifyJsonColumn(IConventionPropertyBase property)
        {
            var annotation = GetTargetType(property).FindAnnotation(RelationalAnnotationNames.ContainerColumnName);
            return annotation?.Value is string name
                && (name.Length == 0 || annotation.GetConfigurationSource() == ConfigurationSource.Convention);
        }

        static IConventionTypeBase GetTargetType(IConventionPropertyBase property)
            => property is IConventionComplexProperty complexProperty
                ? complexProperty.ComplexType
                : ((IConventionNavigation)property).TargetEntityType;
    }

    private void UniquifyKeyNames(
        IConventionEntityType entityType,
        Dictionary<string, (IConventionKey Key, StoreObjectIdentifier StoreObject)> keys,
        in StoreObjectIdentifier storeObject,
        int maxLength)
    {
        foreach (var key in entityType.GetDeclaredKeys())
        {
            var keyName = key.GetName(storeObject);
            if (keyName == null)
            {
                continue;
            }

            if (!keys.TryGetValue(keyName, out var otherKeyPair))
            {
                keys[keyName] = (key, storeObject);
                continue;
            }

            var (otherKey, otherStoreObject) = otherKeyPair;
            if (storeObject == otherStoreObject
                && ((key.IsPrimaryKey()
                        && otherKey.IsPrimaryKey())
                    || AreCompatible(key, otherKey, storeObject)))
            {
                continue;
            }

            var newKeyName = TryUniquify(key, keyName, keys, maxLength);
            if (newKeyName != null)
            {
                keys[newKeyName] = (key, storeObject);
                continue;
            }

            var newOtherKeyName = TryUniquify(otherKey, keyName, keys, maxLength);
            if (newOtherKeyName != null)
            {
                keys[keyName] = (key, storeObject);
                keys[newOtherKeyName] = otherKeyPair;
            }
        }
    }

    /// <summary>
    ///     Gets a value indicating whether two key mapped to the same constraint are compatible.
    /// </summary>
    /// <param name="key">A key.</param>
    /// <param name="duplicateKey">Another key.</param>
    /// <param name="storeObject">The identifier of the store object.</param>
    /// <returns><see langword="true" /> if compatible</returns>
    protected virtual bool AreCompatible(
        IReadOnlyKey key,
        IReadOnlyKey duplicateKey,
        in StoreObjectIdentifier storeObject)
        => key.AreCompatible(duplicateKey, storeObject, shouldThrow: false);

    private static string? TryUniquify(
        IConventionKey key,
        string keyName,
        Dictionary<string, (IConventionKey Key, StoreObjectIdentifier StoreObject)> keys,
        int maxLength)
    {
        if (key.Builder.CanSetName(null))
        {
            keyName = Uniquifier.Uniquify(keyName, keys, maxLength);
            key.Builder.HasName(keyName);
            return keyName;
        }

        return null;
    }

    private void UniquifyIndexNames(
        IConventionEntityType entityType,
        Dictionary<string, (IConventionIndex Index, StoreObjectIdentifier StoreObject)> indexes,
        in StoreObjectIdentifier storeObject,
        int maxLength)
    {
        foreach (var index in entityType.GetDeclaredIndexes())
        {
            var indexName = index.GetDatabaseName(storeObject);
            if (indexName == null)
            {
                continue;
            }

            if (!indexes.TryGetValue(indexName, out var otherIndexPair))
            {
                indexes[indexName] = (index, storeObject);
                continue;
            }

            var (otherIndex, otherStoreObject) = otherIndexPair;
            if (storeObject == otherStoreObject
                && AreCompatible(index, otherIndex, storeObject))
            {
                continue;
            }

            var newIndexName = TryUniquify(index, indexName, indexes, maxLength);
            if (newIndexName != null)
            {
                indexes[newIndexName] = (index, storeObject);
                continue;
            }

            var newOtherIndexName = TryUniquify(otherIndex, indexName, indexes, maxLength);
            if (newOtherIndexName != null)
            {
                indexes[indexName] = (index, storeObject);
                indexes[newOtherIndexName] = otherIndexPair;
            }
        }
    }

    /// <summary>
    ///     Gets a value indicating whether two indexes mapped to the same table index are compatible.
    /// </summary>
    /// <param name="index">An index.</param>
    /// <param name="duplicateIndex">Another index.</param>
    /// <param name="storeObject">The identifier of the store object.</param>
    /// <returns><see langword="true" /> if compatible</returns>
    protected virtual bool AreCompatible(
        IReadOnlyIndex index,
        IReadOnlyIndex duplicateIndex,
        in StoreObjectIdentifier storeObject)
        => index.AreCompatible(duplicateIndex, storeObject, shouldThrow: false);

    private static string? TryUniquify(
        IConventionIndex index,
        string indexName,
        Dictionary<string, (IConventionIndex Index, StoreObjectIdentifier StoreObject)> indexes,
        int maxLength)
    {
        if (index.Builder.CanSetDatabaseName(null))
        {
            indexName = Uniquifier.Uniquify(indexName, indexes, maxLength);
            index.Builder.HasDatabaseName(indexName);
            return indexName;
        }

        return null;
    }

    private void UniquifyForeignKeyNames(
        IConventionEntityType entityType,
        Dictionary<string, (IConventionForeignKey ForeignKey, StoreObjectIdentifier StoreObject)> foreignKeys,
        Dictionary<StoreObjectIdentifier, Dictionary<string, (IConventionForeignKey ForeignKey, StoreObjectIdentifier StoreObject)>> fragmentForeignKeys,
        Dictionary<IConventionForeignKey, List<IConventionForeignKey>> sharedForeignKeys,
        in StoreObjectIdentifier storeObject,
        int maxLength)
    {
        var mainTable = storeObject;
        foreach (var foreignKey in entityType.GetForeignKeys())
        {
            if (foreignKey.DeclaringEntityType != entityType
                && StoreObjectIdentifier.Create(foreignKey.DeclaringEntityType, StoreObjectType.Table) == storeObject)
            {
                continue;
            }

            // Entity types sharing an entity splitting fragment also share the main table,
            // so the foreign keys on the fragments are uniquified here too
            foreach (var table in foreignKey.GetMappedStoreObjects(storeObject))
            {
                Uniquify(foreignKey, table);
            }
        }

        void Uniquify(IConventionForeignKey foreignKey, in StoreObjectIdentifier storeObject)
        {
            var principalTable = foreignKey.FindPrincipalStoreObject(storeObject);
            if (principalTable == null)
            {
                return;
            }

            // There's no name for a redundant foreign key to the same table
            var foreignKeyName = foreignKey.GetConstraintName(storeObject, principalTable.Value);
            if (foreignKeyName == null)
            {
                return;
            }

            var tableForeignKeys = GetTableForeignKeys(storeObject);
            if (!tableForeignKeys.TryGetValue(foreignKeyName, out var otherForeignKeyPair))
            {
                tableForeignKeys.Add(foreignKeyName, (foreignKey, storeObject));
                return;
            }

            var (otherForeignKey, otherStoreObject) = otherForeignKeyPair;
            if (storeObject == otherStoreObject
                && AreCompatible(foreignKey, otherForeignKey, storeObject))
            {
                // Only the first foreign key is registered, so track the others to rename them together. Foreign keys can share
                // constraints on different tables, so their groups are merged. They're renamed to the same name,
                // so only when they can share the constraint on all their common tables
                var sharingForeignKeys = sharedForeignKeys.GetValueOrDefault(otherForeignKey) ?? [otherForeignKey];
                var foreignKeySharingForeignKeys = sharedForeignKeys.GetValueOrDefault(foreignKey) ?? [foreignKey];
                if (sharingForeignKeys != foreignKeySharingForeignKeys
                    && sharingForeignKeys.All(fk => foreignKeySharingForeignKeys.All(other => AreCompatibleOnCommonTables(fk, other))))
                {
                    sharingForeignKeys.AddRange(foreignKeySharingForeignKeys);
                    foreach (var sharingForeignKey in sharingForeignKeys)
                    {
                        sharedForeignKeys[sharingForeignKey] = sharingForeignKeys;
                    }
                }

                return;
            }

            if (TryUniquifyShared(foreignKey, foreignKeyName, storeObject, tableForeignKeys))
            {
                return;
            }

            // The other foreign key can be renamed instead when it's on the same table, such as one of another entity type
            // sharing it, or in the same hierarchy
            if (storeObject != otherStoreObject
                && !otherForeignKey.DeclaringEntityType.IsAssignableFrom(entityType)
                && !entityType.IsAssignableFrom(otherForeignKey.DeclaringEntityType))
            {
                return;
            }

            if (TryUniquifyShared(otherForeignKey, foreignKeyName, otherStoreObject, tableForeignKeys))
            {
                tableForeignKeys.Add(foreignKeyName, (foreignKey, storeObject));
            }
        }

        bool AreCompatibleOnCommonTables(IConventionForeignKey foreignKey, IConventionForeignKey otherForeignKey)
        {
            var otherTables = otherForeignKey.GetMappedStoreObjects(mainTable).ToList();
            foreach (var table in foreignKey.GetMappedStoreObjects(mainTable))
            {
                if (otherTables.Contains(table)
                    && !AreCompatible(foreignKey, otherForeignKey, table))
                {
                    return false;
                }
            }

            return true;
        }

        // The constraint name is used on every table of the foreign key, so the foreign keys sharing a constraint with it
        // on any of them are renamed together, to a name that's unique on all their tables
        bool TryUniquifyShared(
            IConventionForeignKey foreignKey,
            string foreignKeyName,
            in StoreObjectIdentifier storeObject,
            Dictionary<string, (IConventionForeignKey ForeignKey, StoreObjectIdentifier StoreObject)> tableForeignKeys)
        {
            List<IConventionForeignKey> sharingForeignKeys = [foreignKey];
            if (sharedForeignKeys.TryGetValue(foreignKey, out var otherForeignKeys))
            {
                sharingForeignKeys.AddRange(otherForeignKeys.Where(fk => fk != foreignKey));
            }

            // The foreign keys registered on each table the foreign keys are mapped to, starting with the given table,
            // and the foreign keys mapped to it
            var foreignKeyTables = new List<ForeignKeyTable> { new(storeObject, tableForeignKeys, [foreignKey]) };
            foreach (var sharingForeignKey in sharingForeignKeys)
            {
                foreach (var table in sharingForeignKey.GetMappedStoreObjects(mainTable))
                {
                    var otherTableForeignKeys = GetTableForeignKeys(table);
                    var foreignKeyTable = foreignKeyTables.Find(t => t.ForeignKeys == otherTableForeignKeys);
                    if (foreignKeyTable == null)
                    {
                        foreignKeyTables.Add(new ForeignKeyTable(table, otherTableForeignKeys, [sharingForeignKey]));
                    }
                    else if (!foreignKeyTable.MappedForeignKeys.Contains(sharingForeignKey))
                    {
                        foreignKeyTable.MappedForeignKeys.Add(sharingForeignKey);
                    }
                }
            }

            if (TryUniquify(sharingForeignKeys, foreignKeyName, foreignKeyTables, maxLength) is not { } renamedForeignKeys)
            {
                return false;
            }

            // The foreign keys that couldn't be renamed keep the previous name, so they no longer share constraints with the others
            if (renamedForeignKeys.Count < sharingForeignKeys.Count)
            {
                Regroup(renamedForeignKeys);
                Regroup(sharingForeignKeys.Except(renamedForeignKeys).ToList());
            }

            return true;
        }

        void Regroup(List<IConventionForeignKey> group)
        {
            foreach (var foreignKey in group)
            {
                if (group.Count > 1)
                {
                    sharedForeignKeys[foreignKey] = group;
                }
                else
                {
                    sharedForeignKeys.Remove(foreignKey);
                }
            }
        }

        Dictionary<string, (IConventionForeignKey ForeignKey, StoreObjectIdentifier StoreObject)> GetTableForeignKeys(StoreObjectIdentifier table)
        {
            if (table == mainTable
                || ForeignKeysUniqueAcrossTables)
            {
                return foreignKeys;
            }

            if (!fragmentForeignKeys.TryGetValue(table, out var tableForeignKeys))
            {
                tableForeignKeys = [];
                fragmentForeignKeys.Add(table, tableForeignKeys);
            }

            return tableForeignKeys;
        }
    }

    /// <summary>
    ///     Gets a value indicating whether two foreign keys mapped to the same foreign key constraint are compatible.
    /// </summary>
    /// <param name="foreignKey">A foreign key.</param>
    /// <param name="duplicateForeignKey">Another foreign key.</param>
    /// <param name="storeObject">The identifier of the store object.</param>
    /// <returns><see langword="true" /> if compatible</returns>
    protected virtual bool AreCompatible(
        IReadOnlyForeignKey foreignKey,
        IReadOnlyForeignKey duplicateForeignKey,
        in StoreObjectIdentifier storeObject)
        => foreignKey.AreCompatible(duplicateForeignKey, storeObject, shouldThrow: false);

    private static List<IConventionForeignKey>? TryUniquify(
        List<IConventionForeignKey> sharingForeignKeys,
        string foreignKeyName,
        List<ForeignKeyTable> foreignKeyTables,
        int maxLength)
    {
        var foreignKey = sharingForeignKeys[0];
        if (!foreignKey.Builder.CanSetConstraintName(null))
        {
            return null;
        }

        // The constraint name is used on every table the foreign key is mapped to, so it must be unique on all of them
        var foreignKeys = foreignKeyTables[0].ForeignKeys;
        if (foreignKeyTables.Count > 1)
        {
            foreignKeys = new Dictionary<string, (IConventionForeignKey ForeignKey, StoreObjectIdentifier StoreObject)>(foreignKeys);
            foreach (var (_, tableForeignKeys, _) in foreignKeyTables.Skip(1))
            {
                foreach (var (name, value) in tableForeignKeys)
                {
                    foreignKeys.TryAdd(name, value);
                }
            }
        }

        foreignKeyName = Uniquifier.Uniquify(foreignKeyName, foreignKeys, maxLength);
        var renamedForeignKeys = sharingForeignKeys
            .Where(fk => fk.Builder.HasConstraintName(foreignKeyName) != null)
            .ToList();

        // Register the new name on all the tables, including those where the foreign keys shared another constraint
        foreach (var (table, tableForeignKeys, mappedForeignKeys) in foreignKeyTables)
        {
            foreach (var (name, (_, storeObject)) in tableForeignKeys.Where(p => renamedForeignKeys.Contains(p.Value.ForeignKey)).ToList())
            {
                tableForeignKeys.Remove(name);

                // A foreign key that couldn't be renamed still uses the previous name, so it's registered instead
                if (sharingForeignKeys.FirstOrDefault(fk => !renamedForeignKeys.Contains(fk)
                        && fk.FindPrincipalStoreObject(storeObject) is { } principalStoreObject
                        && fk.GetConstraintName(storeObject, principalStoreObject) == name) is { } remainingForeignKey)
                {
                    tableForeignKeys.Add(name, (remainingForeignKey, storeObject));
                }
            }

            // Register a foreign key that has the constraint on the table, to check the compatibility of the others with it
            if (mappedForeignKeys.FirstOrDefault(renamedForeignKeys.Contains) is { } mappedForeignKey)
            {
                tableForeignKeys.Add(foreignKeyName, (mappedForeignKey, table));
            }
        }

        return renamedForeignKeys;
    }

    private sealed record ForeignKeyTable(
        StoreObjectIdentifier Table,
        Dictionary<string, (IConventionForeignKey ForeignKey, StoreObjectIdentifier StoreObject)> ForeignKeys,
        List<IConventionForeignKey> MappedForeignKeys);

    private void UniquifyCheckConstraintNames(
        IConventionEntityType entityType,
        Dictionary<(string Name, string? Schema), (IConventionCheckConstraint Constraint, StoreObjectIdentifier StoreObject)> checkConstraints,
        in StoreObjectIdentifier storeObject,
        int maxLength)
    {
        foreach (var checkConstraint in entityType.GetDeclaredCheckConstraints())
        {
            var constraintName = checkConstraint.GetName(storeObject);
            if (constraintName == null)
            {
                continue;
            }

            if (!checkConstraints.TryGetValue((constraintName, storeObject.Schema), out var otherCheckConstraintPair))
            {
                checkConstraints[(constraintName, storeObject.Schema)] = (checkConstraint, storeObject);
                continue;
            }

            var (otherCheckConstraint, otherStoreObject) = otherCheckConstraintPair;
            if (storeObject == otherStoreObject
                && AreCompatible(checkConstraint, otherCheckConstraint, storeObject))
            {
                continue;
            }

            var newConstraintName = TryUniquify(checkConstraint, constraintName, storeObject.Schema, checkConstraints, maxLength);
            if (newConstraintName != null)
            {
                checkConstraints[(newConstraintName, storeObject.Schema)] = (checkConstraint, storeObject);
                continue;
            }

            var newOtherConstraintName = TryUniquify(otherCheckConstraint, constraintName, storeObject.Schema, checkConstraints, maxLength);
            if (newOtherConstraintName != null)
            {
                checkConstraints[(constraintName, storeObject.Schema)] = (checkConstraint, storeObject);
                checkConstraints[(newOtherConstraintName, otherStoreObject.Schema)] = otherCheckConstraintPair;
            }
        }
    }

    /// <summary>
    ///     Gets a value indicating whether two check constraints with the same name are compatible.
    /// </summary>
    /// <param name="checkConstraint">An check constraints.</param>
    /// <param name="duplicateCheckConstraint">Another check constraints.</param>
    /// <param name="storeObject">The identifier of the store object.</param>
    /// <returns><see langword="true" /> if compatible</returns>
    protected virtual bool AreCompatible(
        IReadOnlyCheckConstraint checkConstraint,
        IReadOnlyCheckConstraint duplicateCheckConstraint,
        in StoreObjectIdentifier storeObject)
        => CheckConstraint.AreCompatible(checkConstraint, duplicateCheckConstraint, storeObject, shouldThrow: false);

    private static string? TryUniquify(
        IConventionCheckConstraint checkConstraint,
        string checkConstraintName,
        string? schema,
        Dictionary<(string Name, string? Schema), (IConventionCheckConstraint Constraint, StoreObjectIdentifier StoreObject)> checkConstraints,
        int maxLength)
    {
        if (checkConstraint.Builder.CanSetName(null))
        {
            checkConstraintName = Uniquifier.Uniquify(checkConstraintName, checkConstraints, n => (n, schema), maxLength);
            checkConstraint.Builder.HasName(checkConstraintName);
            return checkConstraintName;
        }

        return null;
    }

    private void UniquifyDefaultConstraintNames(
        IConventionEntityType entityType,
        Dictionary<(string Name, string? Schema), (IConventionProperty Property, StoreObjectIdentifier StoreObject)> defaultConstraints,
        in StoreObjectIdentifier storeObject,
        int maxLength)
    {
        foreach (var property in entityType.GetProperties())
        {
            var constraintName = property.GetDefaultConstraintName(storeObject);
            if (constraintName == null)
            {
                continue;
            }

            var columnName = property.GetColumnName(storeObject);
            if (columnName == null)
            {
                continue;
            }

            if (!defaultConstraints.TryGetValue((constraintName, storeObject.Schema), out var otherPropertyPair))
            {
                defaultConstraints[(constraintName, storeObject.Schema)] = (property, storeObject);
                continue;
            }

            var (otherProperty, otherStoreObject) = otherPropertyPair;
            if (storeObject == otherStoreObject
                && columnName == otherProperty.GetColumnName(storeObject)
                && AreCompatibleDefaultConstraints(property, otherProperty, storeObject))
            {
                continue;
            }

            var newConstraintName = TryUniquifyDefaultConstraint(
                property, constraintName, storeObject.Schema, defaultConstraints, storeObject, maxLength);
            if (newConstraintName != null)
            {
                defaultConstraints[(newConstraintName, storeObject.Schema)] = (property, storeObject);
                continue;
            }

            var newOtherConstraintName = TryUniquifyDefaultConstraint(
                otherProperty, constraintName, storeObject.Schema, defaultConstraints, otherStoreObject, maxLength);
            if (newOtherConstraintName != null)
            {
                defaultConstraints[(constraintName, storeObject.Schema)] = (property, storeObject);
                defaultConstraints[(newOtherConstraintName, otherStoreObject.Schema)] = otherPropertyPair;
            }
        }
    }

    /// <summary>
    ///     Gets a value indicating whether two default constraints with the same name are compatible.
    /// </summary>
    /// <param name="property">A property with a default constraint.</param>
    /// <param name="duplicateProperty">Another property with a default constraint.</param>
    /// <param name="storeObject">The identifier of the store object.</param>
    /// <returns><see langword="true" /> if compatible</returns>
    protected virtual bool AreCompatibleDefaultConstraints(
        IReadOnlyProperty property,
        IReadOnlyProperty duplicateProperty,
        in StoreObjectIdentifier storeObject)
        => property.GetDefaultValue(storeObject) == duplicateProperty.GetDefaultValue(storeObject)
            && property.GetDefaultValueSql(storeObject) == duplicateProperty.GetDefaultValueSql(storeObject);

    private static string? TryUniquifyDefaultConstraint(
        IConventionProperty property,
        string constraintName,
        string? schema,
        Dictionary<(string Name, string? Schema), (IConventionProperty Property, StoreObjectIdentifier StoreObject)> defaultConstraints,
        in StoreObjectIdentifier storeObject,
        int maxLength)
    {
        var mappedTables = property.GetMappedStoreObjects(StoreObjectType.Table);
        if (mappedTables.Count() > 1)
        {
            // For TPC and some entity splitting scenarios we end up with multiple tables having to define the constraint.
            // Since constraint name has to be unique, we can't keep the same name for all
            // Disabling this scenario until we have better way to configure the constraint name
            // see issue #27970
            if (property.GetDefaultConstraintNameConfigurationSource() == null)
            {
                throw new InvalidOperationException(
                    RelationalStrings.ImplicitDefaultNamesNotSupportedForTpcWhenNamesClash(constraintName));
            }

            throw new InvalidOperationException(
                RelationalStrings.ExplicitDefaultConstraintNamesNotSupportedForTpc(constraintName));
        }

        if (property.Builder.CanSetAnnotation(RelationalAnnotationNames.DefaultConstraintName, null))
        {
            constraintName = Uniquifier.Uniquify(constraintName, defaultConstraints, n => (n, schema), maxLength);
            property.Builder.HasAnnotation(RelationalAnnotationNames.DefaultConstraintName, constraintName);
            return constraintName;
        }

        return null;
    }

    private void UniquifyTriggerNames(
        IConventionEntityType entityType,
        Dictionary<string, (IConventionTrigger Trigger, StoreObjectIdentifier StoreObject)> triggers,
        in StoreObjectIdentifier storeObject,
        int maxLength)
    {
        foreach (var trigger in entityType.GetDeclaredTriggers())
        {
            var triggerName = trigger.GetDatabaseName(storeObject);
            if (triggerName == null)
            {
                continue;
            }

            if (!triggers.TryGetValue(triggerName, out var otherTriggerPair))
            {
                triggers[triggerName] = (trigger, storeObject);
                continue;
            }

            var (otherTrigger, otherStoreObject) = otherTriggerPair;
            if (otherStoreObject == storeObject
                && AreCompatible(trigger, otherTrigger, storeObject))
            {
                continue;
            }

            var newTriggerName = TryUniquify(trigger, triggerName, triggers, maxLength);
            if (newTriggerName != null)
            {
                triggers[newTriggerName] = (trigger, storeObject);
                continue;
            }

            var newOtherTrigger = TryUniquify(otherTrigger, triggerName, triggers, maxLength);
            if (newOtherTrigger != null)
            {
                triggers[triggerName] = (trigger, storeObject);
                triggers[newOtherTrigger] = otherTriggerPair;
            }
        }
    }

    /// <summary>
    ///     Gets a value indicating whether two triggers with the same name are compatible.
    /// </summary>
    /// <param name="trigger">A trigger.</param>
    /// <param name="duplicateTrigger">Another trigger.</param>
    /// <param name="storeObject">The identifier of the store object.</param>
    /// <returns><see langword="true" /> if compatible</returns>
    protected virtual bool AreCompatible(
        IReadOnlyTrigger trigger,
        IReadOnlyTrigger duplicateTrigger,
        in StoreObjectIdentifier storeObject)
        => true;

    private static string? TryUniquify(
        IConventionTrigger trigger,
        string triggerName,
        Dictionary<string, (IConventionTrigger Trigger, StoreObjectIdentifier StoreObject)> triggers,
        int maxLength)
    {
        if (trigger.Builder.CanSetDatabaseName(null))
        {
            triggerName = Uniquifier.Uniquify(triggerName, triggers, maxLength);
            trigger.Builder.HasDatabaseName(triggerName);
            return triggerName;
        }

        return null;
    }
}
