// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Metadata.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public static class RelationalEntityTypeExtensions
{
    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public const int MaxEntityTypesSharingTable = 128;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static bool IsOptionalSharingDependent(
        this IReadOnlyEntityType entityType,
        in StoreObjectIdentifier storeObject,
        int recursionDepth = 0)
    {
        if (recursionDepth++ == MaxEntityTypesSharingTable)
        {
            return true;
        }

        bool? optional = null;
        foreach (var linkingForeignKey in entityType.FindRowInternalForeignKeys(storeObject))
        {
            optional = (optional ?? true)
                && (!linkingForeignKey.IsRequiredDependent
                    || linkingForeignKey.PrincipalEntityType.IsOptionalSharingDependent(storeObject, recursionDepth));
        }

        return optional ?? (entityType.BaseType != null && entityType.FindDiscriminatorProperty() != null);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static IEnumerable<IForeignKey> FindDeclaredReferencingRowInternalForeignKeys(
        this IEntityType entityType,
        StoreObjectIdentifier storeObject)
        => entityType.IsMappedToJson()
            ? []
            : entityType.GetDeclaredReferencingForeignKeys().Where(fk => fk.IsRowInternal(storeObject));

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static bool IsMainFragment(
        this IReadOnlyTypeBase type,
        StoreObjectIdentifier storeObject)
    {
        var storeObjectType = storeObject.StoreObjectType;
        var declaredStoreObject = StoreObjectIdentifier.Create(type, storeObjectType);
        if (declaredStoreObject != null)
        {
            return storeObject == declaredStoreObject;
        }

        if (storeObjectType is StoreObjectType.Function or StoreObjectType.SqlQuery)
        {
            return false;
        }

        if (type is not IReadOnlyEntityType entityType)
        {
            return false;
        }

        foreach (var derivedType in entityType.GetDirectlyDerivedTypes())
        {
            if (derivedType.IsMainFragment(storeObject))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static ConfigurationSource? GetStoreObjectConfigurationSource(this IConventionEntityType entityType, StoreObjectType type)
        => type switch
        {
            StoreObjectType.Table => entityType.FindAnnotation(RelationalAnnotationNames.TableName)?.GetConfigurationSource(),
            StoreObjectType.View => entityType.FindAnnotation(RelationalAnnotationNames.ViewName)?.GetConfigurationSource(),
            StoreObjectType.SqlQuery => entityType.FindAnnotation(RelationalAnnotationNames.SqlQuery)?.GetConfigurationSource(),
            StoreObjectType.Function => entityType.FindAnnotation(RelationalAnnotationNames.FunctionName)?.GetConfigurationSource(),
            _ => StoredProcedure.GetStoredProcedureConfigurationSource(entityType, type),
        };

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static List<IPropertyBase> GetRequiredNonPkProperties(this IEntityType entityType)
        => [.. entityType.GetProperties().Where(p => !p.IsNullable && !p.IsPrimaryKey()),
            // The JSON column of a complex property is null exactly when the property is null, so it can identify an optional dependent
            .. entityType.GetComplexProperties().Where(p => !p.IsNullable && p.ComplexType.IsMappedToJson())];

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static List<IPropertyBase> GetNonPrincipalSharedNonPkProperties(this IEntityType entityType, ITableBase table)
    {
        var principalEntityTypes = GetPrincipalEntityTypes(entityType, table.GetMappedRowInternalForeignKeys);

        // A JSON column can't be shared with a principal, as they share a row
        var properties = entityType.GetProperties()
            .Where(p => !p.IsPrimaryKey()
                && table.FindColumn(p) is { } column
                && !column.PropertyMappings.Any(pm => principalEntityTypes.Contains(pm.TableMapping.TypeBase)))
            .Concat<IPropertyBase>(entityType.GetComplexProperties().Where(p => p.ComplexType.IsMappedToJson() && table.FindColumn(p) != null))
            .ToList();

        // A column shared with e.g. a sibling dependent, or a complex property of the principal, can hold the other's value, so it's only
        // used when there is no other. Its value can't tell the two apart, but the dependent is absent when it's null.
        var identifyingProperties = properties
            .Where(p => p is not IProperty property || !entityType.IsSharedOutsideDependentChain(property, table))
            .ToList();

        return identifyingProperties.Count != 0 ? identifyingProperties : properties;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    // The properties identifying an instance of an optional dependent sharing its principal's table, or null if the entity type isn't one.
    // The table is resolved from the tables projected for the entity type when known (entity splitting).
    public static OptionalDependentPresence? FindOptionalDependentPresence(
        this IEntityType entityType,
        IReadOnlyDictionary<ITableBase, string>? tableMap)
        => IsOptionalDependentCandidate(entityType)
            && entityType.GetProjectedQueryMappings(tableMap) switch
            {
                [var singleMapping] => singleMapping.Table,

                // For entity splitting there are multiple table mappings, and the dependent's presence is checked in the principal table
                var multipleMappings => multipleMappings.SingleOrDefault(m => m.IsSplitEntityTypePrincipal is true)?.Table
            } is { } table
                ? entityType.FindOptionalDependentPresence(table)
                : null;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static OptionalDependentPresence? FindOptionalDependentPresence(this IEntityType entityType, ITableBase table)
    {
        if (!IsOptionalDependentCandidate(entityType)
            || !table.IsOptional(entityType))
        {
            return null;
        }

        // If all the identifying properties are nullable, at least one of them must have a value. It isn't needed if a required property
        // identifies the instance.
        var identifyingProperties = entityType.GetNonPrincipalSharedNonPkProperties(table);

        return new OptionalDependentPresence(
            table,
            entityType.GetRequiredNonPkProperties(),
            identifyingProperties.Count != 0 && identifyingProperties.All(p => p.IsNullable())
                ? identifyingProperties
                : []);
    }

    // Only a root type with a key can be a dependent, and a TPC type can't be. The presence of a JSON entity is that of its document.
    private static bool IsOptionalDependentCandidate(IEntityType entityType)
        => entityType.FindPrimaryKey() != null
            && entityType.GetRootType() == entityType
            && entityType.GetMappingStrategy() != RelationalAnnotationNames.TpcMappingStrategy
            && !entityType.IsMappedToJson();

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    // Whether another instance in the row can populate the property's column when the entity type's instance is absent
    public static bool IsSharedOutsideDependentChain(this IEntityType entityType, IProperty property, ITableBase table)
        => table.FindColumn(property) is { } column
            && column.PropertyMappings.Count() > 1
            && entityType.GetTypesOutsideDependentChain(
                    column.PropertyMappings.Select(pm => pm.TableMapping.TypeBase.ContainingEntityType),
                    table.GetMappedRowInternalForeignKeys)
                .Any();

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    // The types that can have an instance in the row when the entity type's instance is absent, i.e. that aren't the entity type or one of
    // its dependents (e.g. its principal, a base or derived type of its principal, or a sibling dependent). A sibling of the principal in
    // its hierarchy, and its dependents, are in other rows.
    public static IEnumerable<IEntityType> GetTypesOutsideDependentChain(
        this IEntityType entityType,
        IEnumerable<IEntityType> types,
        Func<IEntityType, IEnumerable<IForeignKey>> getRowInternalForeignKeys)
    {
        // An instance of a base or derived type of a principal can be in the principal's row
        var principalEntityTypes = GetPrincipalEntityTypes(entityType, getRowInternalForeignKeys)
            .SelectMany(e => e.GetAllBaseTypesInclusive().Concat(e.GetDerivedTypes()))
            .ToHashSet();

        return types.Where(type => !IsSameOrDependent(type) && !IsInOtherRows(type));

        bool IsSameOrDependent(IEntityType type)
            => entityType.IsAssignableFrom(type)
                || type.IsAssignableFrom(entityType)
                || getRowInternalForeignKeys(type).Any(fk => IsSameOrDependent(fk.PrincipalEntityType));

        bool IsInOtherRows(IEntityType type)
            => (!principalEntityTypes.Contains(type) && principalEntityTypes.Contains(type.GetRootType()))
                || getRowInternalForeignKeys(type).Any(fk => IsInOtherRows(fk.PrincipalEntityType));
    }

    // The principals of the entity type in the row, transitively
    private static HashSet<IEntityType> GetPrincipalEntityTypes(
        IEntityType entityType,
        Func<IEntityType, IEnumerable<IForeignKey>> getRowInternalForeignKeys)
    {
        var principalEntityTypes = new HashSet<IEntityType>();
        AddPrincipals(entityType);
        return principalEntityTypes;

        void AddPrincipals(IEntityType type)
        {
            foreach (var foreignKey in getRowInternalForeignKeys(type))
            {
                principalEntityTypes.Add(foreignKey.PrincipalEntityType);
                AddPrincipals(foreignKey.PrincipalEntityType);
            }
        }
    }

    // A type that isn't mapped to the table, such as a TPC base type declaring a complex property, has no row-internal foreign keys in it
    private static IEnumerable<IForeignKey> GetMappedRowInternalForeignKeys(this ITableBase table, IEntityType entityType)
        => table.EntityTypeMappings.Any(m => m.TypeBase == entityType)
            ? table.GetRowInternalForeignKeys(entityType)
            : [];
}
