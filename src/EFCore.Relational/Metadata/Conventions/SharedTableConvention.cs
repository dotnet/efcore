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
        // Foreign key constraints are registered by table, unless they're unique across tables, with the foreign keys sharing them,
        // so that an entity splitting fragment that is also the main table of another entity type is checked as one table
        var foreignKeyConstraints =
            new Dictionary<(StoreObjectIdentifier? Table, string Name), (StoreObjectIdentifier Table, List<IConventionForeignKey> ForeignKeys)>();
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
                    UniquifyForeignKeyNames(entityType, foreignKeyConstraints, storeObject, maxLength);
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
        Dictionary<(StoreObjectIdentifier? Table, string Name), (StoreObjectIdentifier Table, List<IConventionForeignKey> ForeignKeys)>
            constraints,
        in StoreObjectIdentifier storeObject,
        int maxLength)
    {
        foreach (var foreignKey in entityType.GetForeignKeys())
        {
            if (foreignKey.DeclaringEntityType != entityType
                && StoreObjectIdentifier.Create(foreignKey.DeclaringEntityType, StoreObjectType.Table) == storeObject)
            {
                continue;
            }

            // Entity types sharing an entity splitting fragment also share the main table,
            // so the foreign keys on the fragments are uniquified here too
            var tables = foreignKey.GetMappedStoreObjects(storeObject).ToList();
            foreach (var table in tables)
            {
                Uniquify(foreignKey, table, tables);
            }
        }

        void Uniquify(IConventionForeignKey foreignKey, StoreObjectIdentifier table, List<StoreObjectIdentifier> tables)
        {
            // There's no name for a redundant foreign key to the same table
            if (foreignKey.FindConstraintName(table) is not { } foreignKeyName)
            {
                return;
            }

            if (!constraints.TryGetValue(GetKey(table, foreignKeyName), out var constraint))
            {
                Register(foreignKey, table, foreignKeyName);
                return;
            }

            var (otherTable, otherForeignKeys) = constraint;
            if (otherForeignKeys.Contains(foreignKey))
            {
                return;
            }

            // The foreign keys can share the constraint on this table even if they're not compatible on another one.
            // That only matters when they have to be renamed
            if (table == otherTable
                && otherForeignKeys.All(otherForeignKey => AreCompatible(foreignKey, otherForeignKey, table)))
            {
                otherForeignKeys.Add(foreignKey);
                return;
            }

            if (TryRename(foreignKey, foreignKeyName, tables))
            {
                // Foreign keys in the same row would otherwise take the new name
                foreach (var otherForeignKey in otherForeignKeys.Where(fk => fk.FindConstraintName(otherTable) != foreignKeyName))
                {
                    otherForeignKey.Builder.HasConstraintName(foreignKeyName);
                }

                Register(foreignKey, table, foreignKey.FindConstraintName(table)!);
                return;
            }

            // The other foreign keys can be renamed instead when they're on the same table, such as ones of another entity type
            // sharing it, or in the same hierarchy
            if ((table != otherTable
                    && otherForeignKeys.Any(otherForeignKey => !otherForeignKey.DeclaringEntityType.IsAssignableFrom(entityType)
                        && !entityType.IsAssignableFrom(otherForeignKey.DeclaringEntityType)))
                || otherForeignKeys.Any(otherForeignKey => !otherForeignKey.Builder.CanSetConstraintName(null)))
            {
                return;
            }

            // Each foreign key is renamed with the ones that can share its new name, which might not be all of them
            while (otherForeignKeys.Count > 0)
            {
                TryRename(otherForeignKeys[0], foreignKeyName, []);
            }

            Register(foreignKey, table, foreignKeyName);
        }

        void Register(IConventionForeignKey foreignKey, in StoreObjectIdentifier table, string name)
        {
            var key = GetKey(table, name);
            if (!constraints.TryGetValue(key, out var constraint))
            {
                constraints.Add(key, (table, [foreignKey]));
            }
            else if (!constraint.ForeignKeys.Contains(foreignKey))
            {
                constraint.ForeignKeys.Add(foreignKey);
            }
        }

        // The constraint name is used on every table of the foreign key, so the foreign keys sharing a constraint with it
        // on any of them are renamed together, to a name that's unique on all their tables. The ones that can't share the new name
        // on all the tables they have in common, or that have a configured name, aren't renamed.
        // Issue #27971: the tables then have constraints with the same name, which some databases don't allow.
        bool TryRename(IConventionForeignKey foreignKey, string foreignKeyName, List<StoreObjectIdentifier> unregisteredTables)
        {
            if (!foreignKey.Builder.CanSetConstraintName(null))
            {
                return false;
            }

            // The new name must also be free on the tables of the foreign key that aren't processed yet
            var renamedTables = new Dictionary<IConventionForeignKey, HashSet<StoreObjectIdentifier>>
            {
                { foreignKey, [.. GetRegisteredTables(foreignKey), .. unregisteredTables] }
            };
            var foreignKeysToProcess = new Queue<IConventionForeignKey>([foreignKey]);
            while (foreignKeysToProcess.TryDequeue(out var renamedForeignKey))
            {
                foreach (var sharingForeignKey in constraints.Values
                             .Where(c => c.ForeignKeys.Contains(renamedForeignKey))
                             .SelectMany(c => c.ForeignKeys))
                {
                    if (renamedTables.ContainsKey(sharingForeignKey)
                        || !sharingForeignKey.Builder.CanSetConstraintName(null))
                    {
                        continue;
                    }

                    var sharingTables = GetRegisteredTables(sharingForeignKey).ToHashSet();
                    if (renamedTables.All(r => r.Value.Where(sharingTables.Contains)
                            .All(table => AreCompatible(sharingForeignKey, r.Key, table))))
                    {
                        renamedTables.Add(sharingForeignKey, sharingTables);
                        foreignKeysToProcess.Enqueue(sharingForeignKey);
                    }
                }
            }

            var tables = renamedTables.Values.SelectMany(t => t).ToHashSet();
            var usedNames = constraints.Keys
                .Where(k => k.Table == null || tables.Contains(k.Table.Value))
                .Select(k => k.Name)
                .ToHashSet();
            var newName = Uniquifier.Uniquify(foreignKeyName, usedNames, maxLength);
            foreach (var renamedForeignKey in renamedTables.Keys)
            {
                renamedForeignKey.Builder.HasConstraintName(newName);
            }

            // A foreign key that isn't renamed can also get the new name on a table,
            // when it takes the name of a renamed foreign key in the same row
            foreach (var (key, (table, constraintForeignKeys)) in constraints
                         .Where(c => c.Value.ForeignKeys.Any(renamedTables.ContainsKey))
                         .ToList())
            {
                foreach (var constraintForeignKey in constraintForeignKeys.ToList())
                {
                    var name = constraintForeignKey.FindConstraintName(table)!;
                    if (name != key.Name)
                    {
                        constraintForeignKeys.Remove(constraintForeignKey);
                        Register(constraintForeignKey, table, name);
                    }
                }

                if (constraintForeignKeys.Count == 0)
                {
                    constraints.Remove(key);
                }
            }

            return true;
        }

        IEnumerable<StoreObjectIdentifier> GetRegisteredTables(IConventionForeignKey foreignKey)
            => constraints.Values.Where(c => c.ForeignKeys.Contains(foreignKey)).Select(c => c.Table);

        (StoreObjectIdentifier? Table, string Name) GetKey(in StoreObjectIdentifier table, string name)
            => (ForeignKeysUniqueAcrossTables ? null : table, name);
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
