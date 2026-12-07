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
        var principalEntityTypes = GetPrincipalEntityTypes(table, entityType);
        var properties = new List<IPropertyBase>();
        foreach (var property in entityType.GetProperties())
        {
            if (property.IsPrimaryKey())
            {
                continue;
            }

            var column = table.FindColumn(property);
            if (column == null
                || IsSharedWithPrincipal(column, principalEntityTypes))
            {
                continue;
            }

            properties.Add(property);
        }

        // A JSON column can't be shared with a principal, as they share a row
        properties.AddRange(entityType.GetComplexProperties().Where(p =>
            p.ComplexType.IsMappedToJson()
            && table.FindColumn(p) != null));

        return properties;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    // Whether another instance in the row can populate the property's column when the entity type's instance is absent, because the
    // column is also mapped for a type that isn't the entity type or one of its dependents in the row (e.g. its principal, a type in its
    // principal's hierarchy, or a sibling dependent).
    public static bool IsSharedWithIndependentType(this IEntityType entityType, IProperty property, ITableBase table)
        => table.FindColumn(property) is { } column
            && column.PropertyMappings.Count() > 1
            && column.PropertyMappings.Any(pm => !IsSameOrDependent(table, pm.TableMapping.TypeBase.ContainingEntityType, entityType));

    // A type that isn't mapped to the table, such as a TPC base type declaring a complex property, has no row-internal foreign keys in it
    private static bool IsSameOrDependent(ITableBase table, IEntityType type, IEntityType entityType)
        => entityType.IsAssignableFrom(type)
            || type.IsAssignableFrom(entityType)
            || (table.EntityTypeMappings.Any(m => m.TypeBase == type)
                && table.GetRowInternalForeignKeys(type).Any(fk => IsSameOrDependent(table, fk.PrincipalEntityType, entityType)));

    // A principal's column can be mapped through one of its base or derived types, or through a complex property, whose mapping is for
    // the complex type. A sibling of the principal in its hierarchy can't populate the column in the principal's rows.
    private static bool IsSharedWithPrincipal(IColumnBase column, HashSet<IEntityType> principalEntityTypes)
        => column.PropertyMappings.Count() > 1
            && column.PropertyMappings.Any(pm => principalEntityTypes.Contains(pm.TableMapping.TypeBase.ContainingEntityType));

    private static HashSet<IEntityType> GetPrincipalEntityTypes(ITableBase table, IEntityType entityType)
    {
        var principalEntityTypes = new HashSet<IEntityType>();
        PopulatePrincipalEntityTypes(table, entityType, principalEntityTypes);
        return principalEntityTypes;

        static void PopulatePrincipalEntityTypes(ITableBase table, IEntityType entityType, HashSet<IEntityType> entityTypes)
        {
            foreach (var linkingFk in table.GetRowInternalForeignKeys(entityType))
            {
                var principalEntityType = linkingFk.PrincipalEntityType;
                entityTypes.UnionWith(principalEntityType.GetAllBaseTypesInclusive());
                entityTypes.UnionWith(principalEntityType.GetDerivedTypes());
                PopulatePrincipalEntityTypes(table, principalEntityType, entityTypes);
            }
        }
    }
}
