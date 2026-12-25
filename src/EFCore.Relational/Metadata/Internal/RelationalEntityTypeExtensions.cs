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
        => [.. GetNullCheckProperties(entityType)
            .Where(p => p.Required && !(p.Property is IProperty property && property.IsPrimaryKey()))
            .Select(p => p.Property)];

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static List<IPropertyBase> GetNonPrincipalSharedNonPkProperties(this IEntityType entityType, ITableBase table)
    {
        var principalEntityTypes = new HashSet<IEntityType>();
        PopulatePrincipalEntityTypes(table, entityType, principalEntityTypes);
        var properties = new List<IPropertyBase>();
        foreach (var (property, _) in GetNullCheckProperties(entityType))
        {
            switch (property)
            {
                case IProperty scalarProperty when !scalarProperty.IsPrimaryKey() && IsNotShared(scalarProperty):
                // A JSON column can't be shared with a principal, as they share a row
                case IComplexProperty complexProperty when table.FindColumn(complexProperty) != null:
                    properties.Add(property);
                    break;
            }
        }

        return properties;

        bool IsNotShared(IProperty property)
        {
            var column = table.FindColumn(property);
            if (column == null)
            {
                return false;
            }

            // The column of a property of a complex type is shared with the entity type containing it
            var propertyMappings = column.PropertyMappings;
            return propertyMappings.Count() <= 1
                || !propertyMappings.Any(pm => principalEntityTypes.Contains(pm.TableMapping.TypeBase.ContainingEntityType));
        }

        static void PopulatePrincipalEntityTypes(ITableBase table, IEntityType entityType, HashSet<IEntityType> entityTypes)
        {
            foreach (var linkingFk in table.GetRowInternalForeignKeys(entityType))
            {
                entityTypes.Add(linkingFk.PrincipalEntityType);
                PopulatePrincipalEntityTypes(table, linkingFk.PrincipalEntityType, entityTypes);
            }
        }

    }

    // The properties of the entity type and of its complex properties mapped to columns (table splitting), and its complex properties
    // mapped to JSON columns. One that's required on a path of required properties is null exactly when the entity type is, so it
    // can identify an optional dependent. The properties of complex properties that queries don't load (IsAutoLoaded) aren't read, so
    // they can't identify it.
    private static IEnumerable<(IPropertyBase Property, bool Required)> GetNullCheckProperties(IEntityType entityType)
#pragma warning disable EF1001 // Internal EF Core API usage.
        => entityType.GetNullCheckProperties(static complexType => !complexType.IsMappedToJson())
            .Where(p => p.Property is not IProperty { IsAutoLoaded: false, DeclaringType: IComplexType });
#pragma warning restore EF1001 // Internal EF Core API usage.
}
