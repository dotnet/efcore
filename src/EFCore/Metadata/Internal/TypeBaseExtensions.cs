// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Metadata.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public static class TypeBaseExtensions
{
    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static bool UseEagerSnapshots(this IReadOnlyTypeBase complexType)
        => complexType.GetChangeTrackingStrategy() is ChangeTrackingStrategy.Snapshot or ChangeTrackingStrategy.ChangedNotifications;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static string ShortNameChain(this IReadOnlyTypeBase structuralType)
        => (structuralType is IReadOnlyComplexType { ComplexProperty: var complexProperty })
            ? complexProperty.DeclaringType.ShortNameChain() + (complexProperty.IsCollection ? "[]" : ".") + structuralType.ShortName()
            : structuralType.ShortName();

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static T CheckContains<T>(this IReadOnlyTypeBase structuralType, T property)
        where T : IReadOnlyPropertyBase
    {
        Check.NotNull(property);

        return !property.DeclaringType.IsAssignableFrom(structuralType)
            && (!((IRuntimeTypeBase)property.DeclaringType).ContainingEntryType.IsAssignableFrom(structuralType)
                || property.DeclaringType is IComplexType { ComplexProperty.IsCollection: true })
            && structuralType.ClrType != typeof(object) // For testing
                ? throw new InvalidOperationException(
                    CoreStrings.PropertyDoesNotBelong(property.Name, property.DeclaringType.DisplayName(), structuralType.DisplayName()))
                : property;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    /// <remarks>
    ///     Gets the properties of the type, including those of its complex properties whose types are flattened, and whether each is
    ///     required on a path of required properties, which makes it null exactly when the type is. A complex property whose type isn't
    ///     flattened (e.g. one mapped to JSON) is returned as a whole.
    /// </remarks>
    public static IEnumerable<(IPropertyBase Property, bool Required)> GetNullCheckProperties(
        this ITypeBase structuralType,
        Func<IComplexType, bool> isFlattened,
        bool requiredPath = true)
    {
        foreach (var property in structuralType.GetProperties())
        {
            yield return (property, requiredPath && !property.IsNullable);
        }

        foreach (var complexProperty in structuralType.GetComplexProperties())
        {
            var required = requiredPath && !complexProperty.IsNullable;
            if (!isFlattened(complexProperty.ComplexType))
            {
                yield return (complexProperty, required);
                continue;
            }

            if (complexProperty.IsCollection)
            {
                continue;
            }

            foreach (var nested in complexProperty.ComplexType.GetNullCheckProperties(isFlattened, required))
            {
                yield return nested;
            }
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    /// <remarks>
    ///     Finds a required property on a path of required complex properties, which is null exactly when the complex type is,
    ///     unlike one in an optional nested complex property.
    /// </remarks>
    public static IProperty? FindIdentifyingProperty(this IComplexType complexType)
        => (IProperty?)complexType.GetNullCheckProperties(static _ => true).FindIdentifyingProperty();

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    /// <remarks>
    ///     Finds a property from <see cref="GetNullCheckProperties" /> that's null exactly when the type is. One that queries load is
    ///     preferred, as the values of the others may not be available.
    /// </remarks>
    public static IPropertyBase? FindIdentifyingProperty(
        this IEnumerable<(IPropertyBase Property, bool Required)> nullCheckProperties)
    {
        IPropertyBase? notLoadedProperty = null;
        foreach (var (property, required) in nullCheckProperties)
        {
            if (!required)
            {
                continue;
            }

            if (property is not IProperty { IsAutoLoaded: false })
            {
                return property;
            }

            notLoadedProperty ??= property;
        }

        return notLoadedProperty;
    }
}
