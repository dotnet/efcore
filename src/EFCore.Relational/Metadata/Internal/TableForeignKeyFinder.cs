// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Internal;

namespace Microsoft.EntityFrameworkCore.Metadata.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public static class TableForeignKeyFinder
{
    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static RelationalForeignKeyOverrides FindOverrides(
        IMutableEntityType entityType,
        in StoreObjectIdentifier storeObject,
        IReadOnlyList<string> propertyOrNavigationNames)
    {
        if (propertyOrNavigationNames.Count == 1
            && entityType.FindNavigation(propertyOrNavigationNames[0]) is { } navigation
            && navigation.ForeignKey.DeclaringEntityType.IsAssignableFrom(entityType))
        {
            return GetOrCreateOverrides(navigation.ForeignKey, storeObject);
        }

        return FindByProperties(entityType, storeObject, propertyOrNavigationNames, static _ => true, principalKeyPropertyNames: null);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static RelationalForeignKeyOverrides FindOverrides(
        IMutableEntityType entityType,
        in StoreObjectIdentifier storeObject,
        string principalEntityTypeName,
        IReadOnlyList<string> propertyNames,
        IReadOnlyList<string>? principalKeyPropertyNames)
        => FindByProperties(
            entityType, storeObject, propertyNames, p => p.Name == principalEntityTypeName, principalKeyPropertyNames);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static RelationalForeignKeyOverrides FindOverrides(
        IMutableEntityType entityType,
        in StoreObjectIdentifier storeObject,
        LambdaExpression expression)
        => FindOverrides(entityType, storeObject, GetNames(expression));

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static RelationalForeignKeyOverrides FindOverrides(
        IMutableEntityType entityType,
        in StoreObjectIdentifier storeObject,
        Type principalType,
        LambdaExpression expression)
    {
        var names = GetNames(expression);
        if (names.Count == 1)
        {
            var foreignKeys = entityType.Model.FindEntityTypes(principalType)
                .Select(p => p.FindNavigation(names[0])?.ForeignKey)
                .Where(fk => fk != null
                    && fk.DeclaringEntityType.IsAssignableFrom(entityType)
                    && fk.PrincipalEntityType.ClrType.IsAssignableFrom(principalType))
                .Distinct()
                .ToList();
            if (foreignKeys.Count > 0)
            {
                return foreignKeys.Count == 1
                    ? GetOrCreateOverrides(foreignKeys[0]!, storeObject)
                    : throw Ambiguous(entityType, storeObject, names);
            }
        }

        // The properties are the ones of the dependent, so the principal type can only be the entity type itself or a base type
        return principalType.IsAssignableFrom(entityType.ClrType)
            ? FindByProperties(entityType, storeObject, names, p => p.ClrType == principalType, principalKeyPropertyNames: null)
            : throw NotFound(entityType, storeObject, names);
    }

    private static RelationalForeignKeyOverrides FindByProperties(
        IMutableEntityType entityType,
        in StoreObjectIdentifier storeObject,
        IReadOnlyList<string> propertyNames,
        Func<IReadOnlyEntityType, bool> principalPredicate,
        IReadOnlyList<string>? principalKeyPropertyNames)
    {
        var foreignKeys = entityType.GetForeignKeys()
            .Where(fk => IsMatch(fk.Properties, fk.PrincipalEntityType, fk.PrincipalKey))
            .ToList();

        // The foreign key linking the tables of an entity type is only added when the model is finalized
        var linkedEntityType = FindLinkedEntityType(entityType, storeObject);
        if (linkedEntityType != null
            && entityType.FindPrimaryKey() is { } primaryKey
            && !IsMatch(primaryKey.Properties, linkedEntityType, primaryKey))
        {
            linkedEntityType = null;
        }

        if (foreignKeys.Count > (linkedEntityType == null ? 1 : 0))
        {
            RemoveForeignKeysOfBaseTables(foreignKeys, entityType, storeObject);
        }

        return (foreignKeys.Count, linkedEntityType) switch
        {
            (0, null) => throw NotFound(entityType, storeObject, propertyNames),
            (0, _) => GetOrCreateLinkingOverrides(entityType, linkedEntityType, storeObject),
            (1, null) => GetOrCreateOverrides(foreignKeys[0], storeObject),
            _ => throw Ambiguous(entityType, storeObject, propertyNames)
        };

        bool IsMatch(IReadOnlyList<IReadOnlyProperty> properties, IReadOnlyEntityType principalEntityType, IReadOnlyKey principalKey)
            => HasPaths(properties, propertyNames)
                && principalPredicate(principalEntityType)
                && (principalKeyPropertyNames == null || HasPaths(principalKey.Properties, principalKeyPropertyNames));
    }

    // With TPT, an inherited foreign key only has a constraint on the table of the type declaring it. If the mapping strategy isn't
    // configured yet it could still be TPC, but an inherited foreign key linking the TPT tables wouldn't apply to this table then.
    private static void RemoveForeignKeysOfBaseTables(
        List<IMutableForeignKey> foreignKeys,
        IMutableEntityType entityType,
        StoreObjectIdentifier storeObject)
    {
        var isTpt = GetConfiguredMappingStrategy(entityType) == RelationalAnnotationNames.TptMappingStrategy;
        foreignKeys.RemoveAll(
            fk => fk.DeclaringEntityType != entityType
                && (isTpt || fk.IsBaseLinking())
                && StoreObjectIdentifier.Create(fk.DeclaringEntityType, StoreObjectType.Table) != storeObject);
    }

    private static string? GetConfiguredMappingStrategy(IReadOnlyEntityType entityType)
        => (string?)entityType[RelationalAnnotationNames.MappingStrategy]
            ?? (string?)entityType.GetRootType()[RelationalAnnotationNames.MappingStrategy];

    // Returns the principal of the linking foreign key that EntitySplittingConvention or EntityTypeHierarchyMappingConvention
    // would add, or null if there wouldn't be one or it already exists
    private static IMutableEntityType? FindLinkedEntityType(IMutableEntityType entityType, in StoreObjectIdentifier storeObject)
    {
        if (entityType.FindPrimaryKey() is not { } primaryKey)
        {
            return null;
        }

        IMutableEntityType? linkedEntityType;
        if (entityType.FindMappingFragment(storeObject) != null)
        {
            linkedEntityType = entityType;
        }
        else
        {
            if (GetConfiguredMappingStrategy(entityType) is not (null or RelationalAnnotationNames.TptMappingStrategy))
            {
                return null;
            }

            linkedEntityType = entityType.BaseType;
            while (linkedEntityType != null
                   && linkedEntityType.GetTableName() == null)
            {
                linkedEntityType = linkedEntityType.BaseType;
            }

            if (linkedEntityType == null
                || StoreObjectIdentifier.Create(linkedEntityType, StoreObjectType.Table) == storeObject)
            {
                return null;
            }
        }

        return entityType.FindDeclaredForeignKeys(primaryKey.Properties)
            .Any(fk => fk.PrincipalKey.IsPrimaryKey()
                && fk.PrincipalEntityType.IsAssignableFrom(entityType)
                && (fk.PrincipalEntityType != entityType || linkedEntityType == entityType))
            ? null
            : linkedEntityType;
    }

    private static RelationalForeignKeyOverrides GetOrCreateOverrides(
        IMutableForeignKey foreignKey,
        in StoreObjectIdentifier storeObject)
        => RelationalForeignKeyOverrides.GetOrCreate(foreignKey, storeObject, ConfigurationSource.Explicit);

    // The foreign key created here isn't added to the model. The overrides are stored on the entity type, and
    // ForeignKeyOverridesConvention moves them to the actual foreign key.
    private static RelationalForeignKeyOverrides GetOrCreateLinkingOverrides(
        IMutableEntityType entityType,
        IMutableEntityType linkedEntityType,
        in StoreObjectIdentifier storeObject)
    {
#pragma warning disable EF1001 // Internal EF Core API usage.
        var primaryKey = (Key)entityType.FindPrimaryKey()!;
        var foreignKey = new ForeignKey(
            primaryKey.Properties, primaryKey, (EntityType)entityType, (EntityType)linkedEntityType, ConfigurationSource.Convention);
#pragma warning restore EF1001 // Internal EF Core API usage.

        return RelationalForeignKeyOverrides.GetOrCreate(entityType, foreignKey, storeObject, ConfigurationSource.Explicit);
    }

    private static List<string> GetNames(LambdaExpression expression)
#pragma warning disable EF1001 // Internal EF Core API usage.
        => expression.GetMemberAccessChainList().Select(chain => string.Join(".", chain.Select(m => m.GetSimpleMemberName()))).ToList();
#pragma warning restore EF1001 // Internal EF Core API usage.

    private static bool HasPaths(IReadOnlyList<IReadOnlyProperty> properties, IReadOnlyList<string> paths)
        => properties.Select(GetPath).SequenceEqual(paths);

    private static string GetPath(IReadOnlyProperty property)
    {
        var path = property.Name;
        var declaringType = property.DeclaringType;
        while (declaringType is IReadOnlyComplexType { ComplexProperty: var complexProperty })
        {
            path = complexProperty.Name + "." + path;
            declaringType = complexProperty.DeclaringType;
        }

        return path;
    }

    private static InvalidOperationException NotFound(
        IReadOnlyEntityType entityType,
        in StoreObjectIdentifier storeObject,
        IReadOnlyList<string> names)
        => new(RelationalStrings.TableForeignKeyNotFound(Format(names), entityType.DisplayName(), storeObject.DisplayName()));

    private static InvalidOperationException Ambiguous(
        IReadOnlyEntityType entityType,
        in StoreObjectIdentifier storeObject,
        IReadOnlyList<string> names)
        => new(RelationalStrings.TableForeignKeyAmbiguous(Format(names), entityType.DisplayName(), storeObject.DisplayName()));

    private static string Format(IReadOnlyList<string> names)
        => "{" + string.Join(", ", names.Select(n => "'" + n + "'")) + "}";
}
