// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Globalization;
using Microsoft.EntityFrameworkCore.Internal;

namespace Microsoft.EntityFrameworkCore.Metadata.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public abstract class InternalTypeBaseBuilder :
    AnnotatableBuilder<TypeBase, InternalModelBuilder>,
    IConventionTypeBaseBuilder
{
    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public InternalTypeBaseBuilder(TypeBase metadata, InternalModelBuilder modelBuilder)
        : base(metadata, modelBuilder)
    {
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static bool IsCompatible(MemberInfo? newMemberInfo, PropertyBase existingProperty)
    {
        if (newMemberInfo == null)
        {
            return true;
        }

        var existingMemberInfo = existingProperty.GetIdentifyingMemberInfo();
        if (existingMemberInfo == null)
        {
            return newMemberInfo == existingProperty.DeclaringType.FindIndexerPropertyInfo();
        }

        if (newMemberInfo == existingMemberInfo)
        {
            return true;
        }

        if (!newMemberInfo.DeclaringType!.IsAssignableFrom(existingProperty.DeclaringType.ClrType))
        {
            return existingMemberInfo.IsOverriddenBy(newMemberInfo);
        }

        IMutableEntityType? existingMemberDeclaringEntityType = null;
        if (existingProperty.DeclaringType is IMutableEntityType declaringType)
        {
            foreach (var baseType in declaringType.GetAllBaseTypes())
            {
                if (newMemberInfo.DeclaringType == baseType.ClrType)
                {
                    return existingMemberDeclaringEntityType != null
                        && existingMemberInfo.IsOverriddenBy(newMemberInfo);
                }

                if (existingMemberDeclaringEntityType == null
                    && existingMemberInfo.DeclaringType == baseType.ClrType)
                {
                    existingMemberDeclaringEntityType = baseType;
                }
            }
        }

        // newMemberInfo is declared on an unmapped base type, existingMemberInfo should be kept
        return newMemberInfo.IsOverriddenBy(existingMemberInfo);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual InternalPropertyBuilder? Property(
        Type? propertyType,
        string propertyName,
        ConfigurationSource? configurationSource,
        bool skipTypeCheck = false)
        => Property(
            propertyType, propertyName, memberInfo: null,
            typeConfigurationSource: configurationSource,
            configurationSource: configurationSource,
            skipTypeCheck,
            collection: false);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual InternalPropertyBuilder? Property(
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] Type? propertyType,
        string propertyName,
        ConfigurationSource? typeConfigurationSource,
        ConfigurationSource? configurationSource,
        bool skipTypeCheck = false)
        => Property(
            propertyType, propertyName, memberInfo: null,
            typeConfigurationSource,
            configurationSource,
            skipTypeCheck,
            collection: false);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual InternalPropertyBuilder? Property(string propertyName, ConfigurationSource? configurationSource)
        => Property(
            propertyType: null, propertyName, memberInfo: null, typeConfigurationSource: null, configurationSource, collection: false);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual InternalPropertyBuilder? Property(MemberInfo memberInfo, ConfigurationSource? configurationSource)
        => Property(
            memberInfo.GetMemberType(), memberInfo.GetSimpleMemberName(), memberInfo, configurationSource, configurationSource,
            collection: false);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual InternalPropertyBuilder? IndexerProperty(
        [DynamicallyAccessedMembers(IProperty.DynamicallyAccessedMemberTypes)] Type? propertyType,
        string propertyName,
        ConfigurationSource? configurationSource,
        bool skipTypeCheck = false)
    {
        var indexerPropertyInfo = Metadata.FindIndexerPropertyInfo();
        return indexerPropertyInfo == null
            ? throw new InvalidOperationException(
                CoreStrings.NonIndexerEntityType(propertyName, Metadata.DisplayName(), typeof(string).ShortDisplayName()))
            : Property(
                propertyType, propertyName, indexerPropertyInfo, configurationSource, configurationSource, skipTypeCheck,
                collection: false);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual InternalPropertyBuilder? Property(
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] Type? propertyType,
        string propertyName,
        MemberInfo? memberInfo,
        ConfigurationSource? typeConfigurationSource,
        ConfigurationSource? configurationSource,
        bool skipTypeCheck = false,
        Type? elementType = null,
        bool? collection = null)
    {
        Check.DebugAssert(
            collection == true || elementType == null,
            $"An element type was supplied for non-collection property '{propertyName}'.");

        var structuralType = Metadata;
        List<Property>? propertiesToDetach = null;
        var existingProperty = structuralType.FindProperty(propertyName);
        if (existingProperty != null)
        {
            if (existingProperty.DeclaringType != Metadata)
            {
                if (!IsIgnored(propertyName, configurationSource))
                {
                    Metadata.RemoveIgnored(propertyName);
                }

                structuralType = existingProperty.DeclaringType;
            }

            var typeCompatible = IsCompatible(memberInfo, existingProperty)
                && (propertyType == null || propertyType == existingProperty.ClrType);
            var collectionCompatible = collection == false
                ? existingProperty.GetElementType() == null
                : elementType == null || elementType == existingProperty.GetElementType()?.ClrType;

            if (typeCompatible && collectionCompatible)
            {
                if (configurationSource.HasValue)
                {
                    existingProperty.UpdateConfigurationSource(configurationSource.Value);
                }

                if (propertyType != null
                    && typeConfigurationSource.HasValue)
                {
                    existingProperty.UpdateTypeConfigurationSource(typeConfigurationSource.Value);
                }

                return existingProperty.Builder;
            }

            if (!typeCompatible)
            {
                // The existing property is incompatible, so it has to be recreated. This is only allowed when the
                // requested configuration source can override the existing one. For shadow and indexer properties
                // the type is governed by the type configuration source instead.
                if (memberInfo == null
                    || (memberInfo is PropertyInfo propertyInfo && propertyInfo.IsIndexerProperty()))
                {
                    if (existingProperty.GetTypeConfigurationSource() is { } existingTypeConfigurationSource
                        && typeConfigurationSource != null
                        && !typeConfigurationSource.Overrides(existingTypeConfigurationSource))
                    {
                        return null;
                    }

                    memberInfo ??= existingProperty.PropertyInfo ?? (MemberInfo?)existingProperty.FieldInfo;
                    if (DeclinesClrMemberTypeChange(propertyType, memberInfo, typeConfigurationSource, configurationSource))
                    {
                        return null;
                    }
                }
                else if (!configurationSource.Overrides(existingProperty.GetConfigurationSource()))
                {
                    return null;
                }
            }

            if (!collectionCompatible
                && !configurationSource.Overrides(existingProperty.GetConfigurationSource()))
            {
                return null;
            }

            propertyType ??= existingProperty.ClrType;
            if (collection != false)
            {
                elementType ??= existingProperty.GetElementType()?.ClrType;
            }

            propertiesToDetach = [existingProperty];
        }
        else
        {
            if (configurationSource != ConfigurationSource.Explicit
                && (!configurationSource.HasValue
                    || !CanAddProperty(
                        propertyType ?? memberInfo?.GetMemberType(),
                        propertyName, configurationSource.Value, skipTypeCheck: skipTypeCheck)))
            {
                return null;
            }

            memberInfo ??= FindClrMember(propertyName);

            if (DeclinesClrMemberTypeChange(propertyType, memberInfo, typeConfigurationSource, configurationSource))
            {
                return null;
            }

            if (propertyType == null)
            {
                if (memberInfo == null)
                {
                    throw new InvalidOperationException(CoreStrings.NoPropertyType(propertyName, Metadata.DisplayName()));
                }

                propertyType = memberInfo.GetMemberType();
                typeConfigurationSource = ConfigurationSource.Explicit;
            }

            foreach (var derivedType in Metadata.GetDerivedTypes())
            {
                var derivedProperty = derivedType.FindDeclaredProperty(propertyName);
                if (derivedProperty != null)
                {
                    propertiesToDetach ??= [];

                    propertiesToDetach.Add(derivedProperty);
                }
            }
        }

        Check.DebugAssert(configurationSource is not null, "configurationSource is null");

        InternalPropertyBuilder builder;
        using (Metadata.Model.DelayConventions())
        {
            var detachedProperties = propertiesToDetach == null ? null : DetachProperties(propertiesToDetach);

            if (existingProperty == null)
            {
                Metadata.RemoveIgnored(propertyName);

                RemoveMembersInHierarchy(propertyName, configurationSource.Value);
            }

            builder = structuralType.AddProperty(
                propertyName, propertyType, memberInfo, typeConfigurationSource, configurationSource.Value, elementType)!.Builder;

            detachedProperties?.Attach(this);
        }

        return builder.Metadata.IsInModel
            ? builder
            : Metadata.FindProperty(propertyName)?.Builder;
    }

    // The type of a property backed by a CLR member can't be changed, so a non-explicit request for another type is
    // declined instead of throwing. This way a convention doesn't fail on a CLR member that happens to have the same name,
    // e.g. the default temporal period properties. A request with an explicit type or an explicit configuration source
    // still throws in TypeBase.AddProperty: the caller of an explicit configuration expects a property, so it shouldn't
    // get null back even if the type was chosen by a convention. A request without a type configuration source uses the
    // member type.
    private static bool DeclinesClrMemberTypeChange(
        Type? propertyType,
        MemberInfo? clrMember,
        ConfigurationSource? typeConfigurationSource,
        ConfigurationSource? configurationSource)
        => propertyType != null
            && typeConfigurationSource is not null and not ConfigurationSource.Explicit
            && configurationSource != ConfigurationSource.Explicit
            && IsClrMemberTypeMismatch(propertyType, clrMember);

    private MemberInfo? FindClrMember(string name)
        => Metadata.IsPropertyBag
            ? null
            : Metadata.ClrType.GetMembersInHierarchy(name).FirstOrDefault();

    private static bool IsClrMemberTypeMismatch(Type propertyType, [NotNullWhen(true)] MemberInfo? clrMember)
        => clrMember != null
            && propertyType != clrMember.GetMemberType()
            && !(clrMember is PropertyInfo propertyInfo && propertyInfo.IsIndexerProperty());

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual InternalPropertyBuilder? PrimitiveCollection(
        Type? propertyType,
        string propertyName,
        ConfigurationSource? configurationSource)
        => PrimitiveCollection(
            propertyType, propertyName, typeConfigurationSource: configurationSource, configurationSource: configurationSource);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual InternalPropertyBuilder? PrimitiveCollection(
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] Type? propertyType,
        string propertyName,
        ConfigurationSource? typeConfigurationSource,
        ConfigurationSource? configurationSource)
        => PrimitiveCollection(
            propertyType, propertyName, memberInfo: null,
            typeConfigurationSource,
            configurationSource);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual InternalPropertyBuilder? PrimitiveCollection(string propertyName, ConfigurationSource? configurationSource)
        => PrimitiveCollection(propertyType: null, propertyName, memberInfo: null, typeConfigurationSource: null, configurationSource);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual InternalPropertyBuilder? PrimitiveCollection(MemberInfo memberInfo, ConfigurationSource? configurationSource)
        => PrimitiveCollection(
            memberInfo.GetMemberType(), memberInfo.GetSimpleMemberName(), memberInfo, configurationSource, configurationSource);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual InternalPropertyBuilder? PrimitiveCollection(
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] Type? propertyType,
        string propertyName,
        MemberInfo? memberInfo,
        ConfigurationSource? typeConfigurationSource,
        ConfigurationSource? configurationSource,
        Type? elementType = null)
    {
        // Resolve the element type up front so it is set when the property is created.
        var effectiveType = propertyType
            ?? memberInfo?.GetMemberType()
            ?? FindClrMember(propertyName)?.GetMemberType();
        elementType ??= effectiveType?.TryGetElementType(typeof(IEnumerable<>));
        return elementType == null
            && effectiveType != null
                ? throw new InvalidOperationException(CoreStrings.NotCollection(effectiveType.ShortDisplayName(), propertyName))
                : Property(
                    propertyType, propertyName, memberInfo, typeConfigurationSource, configurationSource, elementType: elementType,
                    collection: true);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual InternalPropertyBuilder? CreateUniqueProperty(
        Type propertyType,
        string propertyName,
        bool required,
        bool checkType = false)
        => CreateUniqueProperties(
            [propertyType],
            [propertyName],
            required,
            checkTypes: checkType)?.First().Builder;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual IReadOnlyList<Property>? CreateUniqueProperties(
        IReadOnlyList<Type> propertyTypes,
        IReadOnlyList<string> propertyNames,
        bool isRequired,
        bool checkTypes = false)
        => TryCreateUniqueProperties(
            propertyNames.Count,
            null,
            propertyTypes,
            propertyNames,
            isRequired,
            "",
            checkTypes: checkTypes).Properties;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual IReadOnlyList<Property>? CreateUniqueProperties(
        IReadOnlyList<Property> principalProperties,
        bool isRequired,
        string baseName,
        bool checkTypes = false)
        => TryCreateUniqueProperties(
            principalProperties.Count,
            null,
            principalProperties.Select(p => p.ClrType),
            principalProperties.Select(p => p.Name),
            isRequired,
            baseName,
            checkTypes: checkTypes).Properties;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual (bool CanReuniquify, IReadOnlyList<Property>? Properties) TryCreateUniqueProperties(
        int propertyCount,
        IReadOnlyList<Property>? currentProperties,
        IEnumerable<Type> principalPropertyTypes,
        IEnumerable<string> principalPropertyNames,
        bool isRequired,
        string baseName,
        bool checkTypes = false)
    {
        var newProperties = currentProperties == null ? new Property[propertyCount] : null;
        var clrProperties = Metadata.GetRuntimeProperties();
        var clrFields = Metadata.GetRuntimeFields();
        var canReuniquify = false;
        using var principalPropertyNamesEnumerator = principalPropertyNames.GetEnumerator();
        using var principalPropertyTypesEnumerator = principalPropertyTypes.GetEnumerator();
        for (var i = 0;
             i < propertyCount
             && principalPropertyNamesEnumerator.MoveNext()
             && principalPropertyTypesEnumerator.MoveNext();
             i++)
        {
            var keyPropertyName = principalPropertyNamesEnumerator.Current;
            var keyPropertyType = principalPropertyTypesEnumerator.Current;

            var keyModifiedBaseName = keyPropertyName.StartsWith(baseName, StringComparison.OrdinalIgnoreCase)
                ? keyPropertyName
                : baseName + keyPropertyName;
            string propertyName;
            var clrType = keyPropertyType.MakeNullable(!isRequired);
            var index = -1;
            while (true)
            {
                propertyName = keyModifiedBaseName + (++index > 0 ? index.ToString(CultureInfo.InvariantCulture) : "");
                if (!Metadata.FindPropertiesInHierarchy(propertyName).Any()
                    && !clrProperties.ContainsKey(propertyName)
                    && !clrFields.ContainsKey(propertyName)
                    && !IsIgnored(propertyName, ConfigurationSource.Convention))
                {
                    if (currentProperties == null)
                    {
                        var propertyBuilder = Property(
                            clrType,
                            propertyName,
                            typeConfigurationSource: null,
                            configurationSource: ConfigurationSource.Convention,
                            skipTypeCheck: !checkTypes);

                        if (propertyBuilder == null)
                        {
                            return (false, null);
                        }

                        if (index > 0)
                        {
                            propertyBuilder.HasAnnotation(
                                CoreAnnotationNames.PreUniquificationName,
                                keyModifiedBaseName,
                                ConfigurationSource.Convention);
                        }

                        if (clrType.IsNullableType())
                        {
                            propertyBuilder.IsRequired(isRequired, ConfigurationSource.Convention);
                        }

                        newProperties![i] = propertyBuilder.Metadata;
                    }
                    else if (Metadata.Model.Builder.CanBeConfigured(
                                 clrType, TypeConfigurationType.Property, ConfigurationSource.Convention))
                    {
                        canReuniquify = true;
                    }

                    break;
                }

                var currentProperty = currentProperties?.SingleOrDefault(p => p.Name == propertyName);
                if (currentProperty != null)
                {
                    if (((IConventionProperty)currentProperty).IsImplicitlyCreated()
                        && currentProperty.ClrType != clrType
                        && isRequired)
                    {
                        canReuniquify = true;
                    }

                    break;
                }
            }
        }

        return (canReuniquify, newProperties);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual IReadOnlyList<Property>? GetOrCreateProperties(
        IReadOnlyList<string>? propertyNames,
        ConfigurationSource? configurationSource,
        IReadOnlyList<Property>? referencedProperties = null,
        bool required = false,
        bool useDefaultType = false)
    {
        if (propertyNames == null)
        {
            return null;
        }

        if (referencedProperties != null
            && referencedProperties.Count != propertyNames.Count)
        {
            referencedProperties = null;
        }

        var propertyList = new List<Property>();
        for (var i = 0; i < propertyNames.Count; i++)
        {
            var propertyName = propertyNames[i];

            var (Builder, FinalName) = ResolveComplexChainByName(propertyName);
            var typeBuilder = Builder;
            var leafName = FinalName;
            var property = typeBuilder.Metadata.FindProperty(leafName);
            if (property == null)
            {
                var type = referencedProperties == null
                    ? useDefaultType
                        ? typeof(int)
                        : null
                    : referencedProperties[i].ClrType;

                if (!configurationSource.HasValue)
                {
                    return null;
                }

                var elementType = referencedProperties?[i].GetElementType()?.ClrType;
                var propertyBuilder = typeBuilder.Property(
                    required
                        ? type
                        : type?.MakeNullable(),
                    leafName,
                    memberInfo: null,
                    typeConfigurationSource: null,
                    configurationSource.Value,
                    elementType: elementType,
                    collection: elementType != null);

                if (propertyBuilder == null)
                {
                    return null;
                }

                property = propertyBuilder.Metadata;
            }
            else if (configurationSource.HasValue)
            {
                Type? propertyType = null;
                if (ConfigurationSource.Convention.Overrides(property.GetTypeConfigurationSource())
                    && (property.IsShadowProperty() || property.IsIndexerProperty())
                    && (!property.IsNullable || (required && property.GetIsNullableConfigurationSource() == null))
                    && property.ClrType.IsNullableType())
                {
                    // The (shadow/indexer) property needs to become non-nullable, so recreate it with the non-nullable
                    // type and elevate the type configuration source accordingly.
                    propertyType = property.ClrType.MakeNullable(false);
                }

                property = property.DeclaringType.Builder.Property(
                        propertyType,
                        property.Name,
                        memberInfo: null,
                        typeConfigurationSource: configurationSource,
                        configurationSource: configurationSource.Value,
                        elementType: property.GetElementType()?.ClrType,
                        collection: property.IsCollection)!
                    .Metadata;
            }

            propertyList.Add(property);
        }

        return propertyList;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual IReadOnlyList<Property>? GetOrCreateProperties(
        IEnumerable<MemberInfo>? clrMembers,
        ConfigurationSource? configurationSource)
    {
        if (clrMembers == null)
        {
            return null;
        }

        var list = new List<Property>();
        foreach (var propertyInfo in clrMembers)
        {
            var existing = Metadata.FindProperty(propertyInfo.GetSimpleMemberName());
            var propertyBuilder = existing is { IsPrimitiveCollection: true }
                ? PrimitiveCollection(propertyInfo, configurationSource)
                : Property(propertyInfo, configurationSource);
            if (propertyBuilder == null)
            {
                return null;
            }

            list.Add(propertyBuilder.Metadata);
        }

        return list;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual IReadOnlyList<Property>? GetOrCreateProperties(
        IReadOnlyList<IReadOnlyList<MemberInfo>>? memberChains,
        ConfigurationSource? configurationSource)
    {
        if (memberChains == null)
        {
            return null;
        }

        var list = new List<Property>(memberChains.Count);
        foreach (var memberChain in memberChains)
        {
            var (ownerBuilder, finalMember) = ResolveComplexChain(memberChain);
            var existing = ownerBuilder.Metadata.FindProperty(finalMember.GetSimpleMemberName());
            var propertyBuilder = existing is { IsPrimitiveCollection: true }
                ? ownerBuilder.PrimitiveCollection(finalMember, configurationSource)
                : ownerBuilder.Property(finalMember, configurationSource);
            if (propertyBuilder == null)
            {
                return null;
            }

            list.Add(propertyBuilder.Metadata);
        }

        return list;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    /// <remarks>
    ///     Resolves one <see cref="PropertyBase" /> per chain, walking intermediate complex properties
    ///     (creating them when missing) and resolving the leaf as either an existing complex property or
    ///     a get-or-created scalar property.
    ///     <paramref name="collection" /> describes, for each chain, whether each member of the chain
    ///     (including the leaf) is reached as a collection; it is <see langword="null" />
    ///     when no chain traverses a complex collection.
    /// </remarks>
    public virtual IReadOnlyList<PropertyBase>? GetOrCreateProperties(
        IReadOnlyList<IReadOnlyList<MemberInfo>> memberChains,
        IReadOnlyList<IReadOnlyList<bool>>? collection,
        ConfigurationSource? configurationSource)
    {
        var properties = new List<PropertyBase>(memberChains.Count);
        for (var memberIndex = 0; memberIndex < memberChains.Count; memberIndex++)
        {
            var chain = memberChains[memberIndex];
            if (chain.Count == 0)
            {
                return null;
            }

            var chainIsCollection = collection?[memberIndex];
            Check.DebugAssert(
                chainIsCollection is null || chainIsCollection.Count == chain.Count,
                $"collection length {chainIsCollection?.Count} doesn't match chain length {chain.Count}.");

            var currentBuilder = this;
            for (var i = 0; i < chain.Count - 1; i++)
            {
                var complexBuilder = currentBuilder.ComplexProperty(
                    chain[i].ResolveMemberForType(currentBuilder.Metadata.ClrType), complexTypeName: null,
                    collection: chainIsCollection?[i] ?? false, configurationSource);
                if (complexBuilder is null)
                {
                    return null;
                }

                currentBuilder = complexBuilder.Metadata.ComplexType.Builder;
            }

            var leafMember = chain[^1].ResolveMemberForType(currentBuilder.Metadata.ClrType);
            var existing = currentBuilder.Metadata.FindMember(leafMember.GetSimpleMemberName());
            if (existing is ComplexProperty complexProperty)
            {
                properties.Add(complexProperty);
                continue;
            }

            var propertyBuilder = existing is Property { IsPrimitiveCollection: true }
                ? currentBuilder.PrimitiveCollection(leafMember, configurationSource)
                : currentBuilder.Property(leafMember, configurationSource);
            if (propertyBuilder is null)
            {
                return null;
            }

            properties.Add(propertyBuilder.Metadata);
        }

        return properties;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    /// <remarks>
    ///     Resolves one <see cref="PropertyBase" /> per name chain. Behaves like the
    ///     <see cref="MemberInfo" />-based overload but resolves intermediate members by name.
    /// </remarks>
    public virtual IReadOnlyList<PropertyBase>? GetOrCreateProperties(
        IReadOnlyList<IReadOnlyList<string>> propertyPaths,
        IReadOnlyList<IReadOnlyList<bool>>? collection,
        ConfigurationSource? configurationSource)
    {
        var properties = new List<PropertyBase>(propertyPaths.Count);
        for (var leafIndex = 0; leafIndex < propertyPaths.Count; leafIndex++)
        {
            var names = propertyPaths[leafIndex];
            if (names.Count == 0)
            {
                return null;
            }

            var chainIsCollection = collection?[leafIndex];
            Check.DebugAssert(
                chainIsCollection is null || chainIsCollection.Count == names.Count,
                $"collection length {chainIsCollection?.Count} doesn't match chain length {names.Count}.");

            var currentBuilder = this;
            for (var i = 0; i < names.Count - 1; i++)
            {
                // Use FindMember (this type + base types) rather than FindMembersInHierarchy: a property
                // declared on a derived type isn't reachable from `this` and can't be used in an index/key
                // defined on `this`. Falls back to reflection on the CLR type when there is no model member
                // yet (e.g. shared-type / shadow entities), then materializes the complex property.
                var existingMember = currentBuilder.Metadata.FindMember(names[i]);
                if (existingMember is ComplexProperty existingComplex)
                {
                    currentBuilder = existingComplex.ComplexType.Builder;
                    continue;
                }

                var memberInfo = currentBuilder.Metadata.ClrType.GetMembersInHierarchy(names[i]).FirstOrDefault();
                if (memberInfo is null)
                {
                    return null;
                }

                var complexBuilder = currentBuilder.ComplexProperty(
                    propertyType: null, names[i], memberInfo, complexTypeName: null,
                    complexType: null, collection: chainIsCollection?[i] ?? false, configurationSource);
                if (complexBuilder is null)
                {
                    return null;
                }

                currentBuilder = complexBuilder.Metadata.ComplexType.Builder;
            }

            var leafName = names[^1];
            var existing = currentBuilder.Metadata.FindMember(leafName);
            if (existing is ComplexProperty leafComplex)
            {
                properties.Add(leafComplex);
                continue;
            }

            var leafProperty = existing is Property { IsPrimitiveCollection: true }
                ? currentBuilder.PrimitiveCollection(leafName, configurationSource)
                : currentBuilder.Property(leafName, configurationSource);
            if (leafProperty is null)
            {
                return null;
            }

            properties.Add(leafProperty.Metadata);
        }

        return properties;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Parses a dotted property path that may include complex-collection indexer tokens, e.g.
    ///         <c>"Posts[].Title"</c> / <c>"Posts[*].Title"</c> (all elements) or <c>"Posts[0].Title"</c>
    ///         (fixed element); a leaf may also carry a bracket (e.g. <c>"Posts[]"</c>) to indicate the leaf
    ///         itself is a complex collection.
    ///     </para>
    ///     <para>
    ///         <c>MemberNames</c> contains one entry per dotted segment. <c>IsCollection</c> runs parallel to
    ///         <c>MemberNames</c> (length equal to <c>MemberNames.Count</c>): <see langword="true" /> at a
    ///         given position means the corresponding member was reached as a complex-collection traversal
    ///         (i.e. carried a bracket token). <c>CollectionIndices</c> has one entry per bracket token in
    ///         the path — ordered to match the <see langword="true" /> entries in <c>IsCollection</c>;
    ///         <see langword="null" /> means "all elements" (<c>[]</c> or <c>[*]</c>) and a non-
    ///         <see langword="null" /> <see cref="int" /> means the fixed element index. The top-level
    ///         <c>CollectionIndices</c> is itself <see langword="null" /> when no segment uses a bracket.
    ///     </para>
    ///     <para>
    ///         Returns <see langword="null" /> when the path is empty, whitespace, or otherwise malformed.
    ///     </para>
    /// </remarks>
    public static (IReadOnlyList<string> MemberNames,
        IReadOnlyList<bool> IsCollection,
        IReadOnlyList<int?>? CollectionIndices)?
        MatchComplexPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        var names = new List<string>();
        var collectionFlags = new List<bool>();
        var indices = new List<int?>();
        var hasBrackets = false;

        foreach (var rawSegment in path.Split('.'))
        {
            var segment = rawSegment.Trim();
            var bracketStart = segment.IndexOf('[');
            if (bracketStart < 0)
            {
                if (segment.Length == 0)
                {
                    return null;
                }

                names.Add(segment);
                collectionFlags.Add(false);
                continue;
            }

            if (!segment.EndsWith(']') || bracketStart == 0)
            {
                return null;
            }

            var memberName = segment[..bracketStart].Trim();
            if (memberName.Length == 0)
            {
                return null;
            }

            // Only a single trailing `[...]` is supported per dotted segment: nested forms such as
            // `Name[0][1]` fall through to the int.TryParse below (on "0][1") and are rejected there.
            var inner = segment.Substring(bracketStart + 1, segment.Length - bracketStart - 2).Trim();
            int? index;
            if (inner.Length == 0 || inner == "*")
            {
                index = null;
            }
            else if (int.TryParse(inner, NumberStyles.Integer, CultureInfo.InvariantCulture, out var b) && b >= 0)
            {
                index = b;
            }
            else
            {
                return null;
            }

            names.Add(memberName);
            collectionFlags.Add(true);
            indices.Add(index);
            hasBrackets = true;
        }

        return (names, collectionFlags, hasBrackets ? indices : null);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    /// <remarks>
    ///     Parses each string path via <see cref="MatchComplexPath" /> and aggregates the per-chain results.
    ///     Returns <see langword="null" /> if any path is malformed. Each per-chain entry follows the shape
    ///     described on <see cref="MatchComplexPath" />. The top-level <c>IsCollection</c> is
    ///     <see langword="null" /> only when every parsed chain is a single non-collection member; the
    ///     top-level <c>CollectionIndices</c> is <see langword="null" /> when no path uses a bracket token.
    /// </remarks>
    public static (IReadOnlyList<IReadOnlyList<string>> Names,
        IReadOnlyList<IReadOnlyList<bool>>? IsCollection,
        IReadOnlyList<IReadOnlyList<int?>?>? CollectionIndices)?
        MatchComplexPathList(IReadOnlyList<string> propertyNames)
    {
        var names = new List<IReadOnlyList<string>>(propertyNames.Count);
        var isCollection = new List<IReadOnlyList<bool>>(propertyNames.Count);
        var indices = new List<IReadOnlyList<int?>?>(propertyNames.Count);
        var anyIndices = false;
        var anyComplexChain = false;

        foreach (var path in propertyNames)
        {
            var parsed = MatchComplexPath(path);
            if (parsed is null)
            {
                return null;
            }

            var (chainNames, chainIsCollection, chainIndices) = parsed.Value;
            names.Add(chainNames);
            isCollection.Add(chainIsCollection);
            indices.Add(chainIndices);
            if (ContainsMultipleOrTrue(chainIsCollection))
            {
                anyComplexChain = true;
            }

            if (chainIndices is not null)
            {
                anyIndices = true;
            }
        }

        return (names, anyComplexChain ? isCollection : null, anyIndices ? indices : null);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    /// <remarks>
    ///     Returns whether the given per-member <c>IsCollection</c> flags describe a chain with complex-property
    ///     structure — i.e. more than one member, or a single member that is itself a complex collection.
    ///     Single non-collection members are entity-level scalar leaves whose flag list can be omitted.
    /// </remarks>
    public static bool ContainsMultipleOrTrue(IReadOnlyList<bool> flags)
    {
        if (flags.Count > 1)
        {
            return true;
        }

        for (var i = 0; i < flags.Count; i++)
        {
            if (flags[i])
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
    /// <remarks>
    ///     Counts the complex-collection segments on the path from the entity root down to (and including)
    ///     <paramref name="property" /> — i.e. the number of indexer slots a fully-qualified path would have.
    /// </remarks>
    public static int CountComplexCollectionsInPath(IReadOnlyPropertyBase property)
    {
        var count = property is IReadOnlyComplexProperty { IsCollection: true } ? 1 : 0;
        for (var declaringType = property.DeclaringType;
             declaringType is IReadOnlyComplexType complexType;
             declaringType = complexType.ComplexProperty.DeclaringType)
        {
            if (complexType.ComplexProperty.IsCollection)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual IReadOnlyList<Property>? GetActualProperties(
        IReadOnlyList<Property>? properties,
        ConfigurationSource? configurationSource,
        IReadOnlyList<Property>? referencedProperties = null)
    {
        var actual = GetActualProperties((IReadOnlyList<PropertyBase>?)properties, configurationSource, referencedProperties);
        if (actual == null)
        {
            return null;
        }

        if (actual is IReadOnlyList<Property> typed)
        {
            return typed;
        }

        var result = new Property[actual.Count];
        for (var i = 0; i < result.Length; i++)
        {
            if (actual[i] is not Property property)
            {
                return null;
            }

            result[i] = property;
        }

        return result;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual IReadOnlyList<PropertyBase>? GetActualProperties(
        IReadOnlyList<PropertyBase>? properties,
        ConfigurationSource? configurationSource,
        IReadOnlyList<Property>? referencedProperties = null)
    {
        if (properties == null)
        {
            return null;
        }

        if (properties.Count == 0)
        {
            return properties;
        }

        PropertyBase[]? actualProperties = null;
        for (var i = 0; i < properties.Count; i++)
        {
            var member = properties[i];
            var shouldBeCollection = ShouldBeCollection(referencedProperties, i);
            if (shouldBeCollection == null
                && member is not Property _)
            {
                if (!IsActual(member))
                {
                    var resolved = Metadata.FindMembersInHierarchy(member.Name)
                        .FirstOrDefault(m => m.GetType() == member.GetType());
                    if (resolved == null)
                    {
                        return null;
                    }

                    member = resolved;
                }
            }
            else
            {
                if (!IsActual(member)
                    || shouldBeCollection != null)
                {
                    var typeConfigurationSource = (member as Property)?.GetTypeConfigurationSource();
                    var typeBuilder = member.DeclaringType is not ComplexType ownerComplex
                        ? this
                        : member.IsInModel && ownerComplex.ContainingEntityType.IsAssignableFrom(Metadata)
                            ? ownerComplex.Builder
                            : FindComplexType(Metadata, ownerComplex)?.Builder;

                    var builder = typeBuilder?.Property(
                        typeConfigurationSource.Overrides(ConfigurationSource.DataAnnotation)
                        || (member.IsInModel && typeBuilder.Metadata.IsAssignableFrom(member.DeclaringType))
                            ? member.ClrType
                            : null,
                        member.Name,
                        member.GetIdentifyingMemberInfo(),
                        typeConfigurationSource.Overrides(ConfigurationSource.DataAnnotation) ? typeConfigurationSource : null,
                        configurationSource,
                        collection: shouldBeCollection);

                    if (builder == null)
                    {
                        return null;
                    }

                    member = builder.Metadata;
                }
            }

            if (actualProperties == null)
            {
                if (member == properties[i])
                {
                    continue;
                }

                actualProperties = new PropertyBase[properties.Count];
                for (var j = 0; j < i; j++)
                {
                    actualProperties[j] = properties[j];
                }
            }

            actualProperties[i] = member;
        }

        return actualProperties ?? properties;
    }

    private static bool? ShouldBeCollection(
        IReadOnlyList<Property>? referencedProperties,
        int index)
    {
        if (referencedProperties == null
            || index >= referencedProperties.Count)
        {
            return null;
        }

        var referenced = referencedProperties[index];
        var declaringType = referenced.DeclaringType;
        var actualReferenced = declaringType.IsInModel && declaringType.Builder.IsActual(referenced)
            ? referenced
            : declaringType.FindProperty(referenced.Name);
        return actualReferenced == null ? null : actualReferenced.GetElementType() != null;
    }

    private bool IsActual(PropertyBase property)
        => ((IConventionPropertyBase)property).IsInModel
            && (property.DeclaringType.IsAssignableFrom(Metadata)
                || (property.DeclaringType is ComplexType complexType
                    && complexType.ContainingEntityType.IsAssignableFrom(Metadata)));

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    /// <remarks>
    ///     Finds the complex type corresponding to a detached one through the same complex properties on the given type
    /// </remarks>
    public static TypeBase? FindComplexType(TypeBase typeBase, ComplexType detachedComplexType)
    {
        var declaringType = detachedComplexType.ComplexProperty.DeclaringType is ComplexType declaringComplexType
            ? FindComplexType(typeBase, declaringComplexType)
            : typeBase;
        return declaringType?.FindComplexProperty(detachedComplexType.ComplexProperty.Name)?.ComplexType;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static PropertiesSnapshot? DetachProperties(IReadOnlyList<Property> propertiesToDetach)
    {
        if (propertiesToDetach.Count == 0)
        {
            return null;
        }

        List<RelationshipSnapshot>? detachedRelationships = null;
        foreach (var propertyToDetach in propertiesToDetach)
        {
            foreach (var relationship in propertyToDetach.GetContainingForeignKeys().ToList())
            {
                detachedRelationships ??= [];

                detachedRelationships.Add(InternalEntityTypeBuilder.DetachRelationship(relationship));
            }
        }

        var detachedIndexes =
            InternalEntityTypeBuilder.DetachIndexes(propertiesToDetach.SelectMany(p => p.GetContainingIndexes()).Distinct());

        var keysToDetach = propertiesToDetach.SelectMany(p => p.GetContainingKeys()).Distinct().ToList();
        foreach (var key in keysToDetach)
        {
            foreach (var referencingForeignKey in key.GetReferencingForeignKeys().ToList())
            {
                detachedRelationships ??= [];

                detachedRelationships.Add(InternalEntityTypeBuilder.DetachRelationship(referencingForeignKey));
            }
        }

        var detachedKeys = InternalEntityTypeBuilder.DetachKeys(keysToDetach);

        var detachedProperties = new List<InternalPropertyBuilder>();
        foreach (var propertyToDetach in propertiesToDetach)
        {
            var property = propertyToDetach.DeclaringType.FindDeclaredProperty(propertyToDetach.Name);
            if (property != null)
            {
                var propertyBuilder = property.Builder;
                // Reset convention configuration
                propertyBuilder.ValueGenerated(null, ConfigurationSource.Convention);
                propertyBuilder.AfterSave(null, ConfigurationSource.Convention);
                propertyBuilder.BeforeSave(null, ConfigurationSource.Convention);
                ConfigurationSource? removedConfigurationSource;
                if (property.DeclaringType.IsInModel)
                {
                    removedConfigurationSource = property.DeclaringType.Builder
                        .RemoveProperty(property, property.GetConfigurationSource());
                }
                else
                {
                    removedConfigurationSource = property.GetConfigurationSource();
                    property.DeclaringType.RemoveProperty(property.Name);
                }

                Check.DebugAssert(removedConfigurationSource.HasValue, "removedConfigurationSource.HasValue is false");
                detachedProperties.Add(propertyBuilder);
            }
        }

        return new PropertiesSnapshot(detachedProperties, detachedIndexes, detachedKeys, detachedRelationships);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual List<T>? FindConflictingMembers<T>(
        TypeBase baseType,
        ConfigurationSource configurationSource,
        IEnumerable<T> derivedMembers,
        Dictionary<string, ConfigurationSource?> baseMemberNames,
        Func<T, bool> compatibleWithBaseMember,
        Action<T> removeMember)
        where T : PropertyBase
    {
        List<T>? membersToBeDetached = null;
        List<T>? membersToBeRemoved = null;
        foreach (var member in derivedMembers)
        {
            ConfigurationSource? baseConfigurationSource = null;
            if ((!member.GetConfigurationSource().OverridesStrictly(
                        baseType.FindIgnoredConfigurationSource(member.Name))
                    && member.GetConfigurationSource() != ConfigurationSource.Explicit)
                || (baseMemberNames.TryGetValue(member.Name, out baseConfigurationSource)
                    && baseConfigurationSource.Overrides(member.GetConfigurationSource())
                    && !compatibleWithBaseMember(member)))
            {
                if (baseConfigurationSource == ConfigurationSource.Explicit
                    && configurationSource == ConfigurationSource.Explicit
                    && member.GetConfigurationSource() == ConfigurationSource.Explicit)
                {
                    throw new InvalidOperationException(
                        CoreStrings.DuplicatePropertiesOnBase(
                            Metadata.DisplayName(),
                            baseType.DisplayName(),
                            ((IReadOnlyTypeBase)member.DeclaringType).DisplayName(),
                            member.Name,
                            baseType.DisplayName(),
                            member.Name));
                }

                membersToBeRemoved ??= [];

                membersToBeRemoved.Add(member);
                continue;
            }

            if (baseConfigurationSource != null)
            {
                membersToBeDetached ??= [];

                membersToBeDetached.Add(member);
            }
        }

        if (membersToBeRemoved != null)
        {
            foreach (var memberToBeRemoved in membersToBeRemoved)
            {
                removeMember(memberToBeRemoved);
            }
        }

        return membersToBeDetached;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual bool CanSetBaseTypeForMembers(TypeBase baseType, ConfigurationSource configurationSourceForRemoval)
    {
        foreach (var complexProperty in Metadata.GetDerivedTypesInclusive()
                     .SelectMany(t => t.GetDeclaredComplexProperties()))
        {
            var source = complexProperty.GetConfigurationSource();
            var baseMember = baseType.FindMember(complexProperty.Name);
            if (((source != ConfigurationSource.Explicit
                        && !source.OverridesStrictly(baseType.FindIgnoredConfigurationSource(complexProperty.Name)))
                    || (baseMember != null
                        && baseMember.GetConfigurationSource().Overrides(source)
                        && baseType.FindComplexProperty(complexProperty.Name) == null))
                && !complexProperty.DeclaringType.Builder.CanRemoveComplexProperty(complexProperty, configurationSourceForRemoval))
            {
                return false;
            }
        }

        var baseMembers = baseType.GetMembers()
            .Where(m => m.GetConfigurationSource() == ConfigurationSource.Explicit)
            .ToDictionary(m => m.Name);

        foreach (var derivedMember in Metadata.GetDerivedTypesInclusive().SelectMany(et => et.GetDeclaredMembers()))
        {
            if (derivedMember.GetConfigurationSource() == ConfigurationSource.Explicit
                && baseMembers.TryGetValue(derivedMember.Name, out var baseMember))
            {
                switch (derivedMember)
                {
                    case IReadOnlyProperty:
                        return baseMember is IReadOnlyProperty;
                    case IReadOnlyNavigation derivedNavigation:
                        return baseMember is IReadOnlyNavigation baseNavigation
                            && derivedNavigation.TargetEntityType == baseNavigation.TargetEntityType;
                    case IReadOnlyComplexProperty:
                        return baseMember is IReadOnlyComplexProperty;
                    case IReadOnlyServiceProperty:
                        return baseMember is IReadOnlyServiceProperty;
                    case IReadOnlySkipNavigation derivedSkipNavigation:
                        return baseMember is IReadOnlySkipNavigation baseSkipNavigation
                            && derivedSkipNavigation.TargetEntityType == baseSkipNavigation.TargetEntityType;
                }
            }
        }

        return true;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual void RemoveMembersInHierarchy(string propertyName, ConfigurationSource configurationSource)
    {
        foreach (var conflictingProperty in Metadata.FindPropertiesInHierarchy(propertyName))
        {
            if (conflictingProperty.GetConfigurationSource() != ConfigurationSource.Explicit)
            {
                conflictingProperty.DeclaringType.Builder.RemoveProperty(conflictingProperty, configurationSource);
            }
        }

        foreach (var conflictingComplexProperty in Metadata.FindComplexPropertiesInHierarchy(propertyName))
        {
            if (conflictingComplexProperty.GetConfigurationSource() != ConfigurationSource.Explicit)
            {
                conflictingComplexProperty.DeclaringType.Builder.HasNoComplexProperty(
                    conflictingComplexProperty, configurationSource);
            }
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual bool CanHaveProperty(
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] Type? propertyType,
        string propertyName,
        MemberInfo? memberInfo,
        ConfigurationSource? typeConfigurationSource,
        ConfigurationSource? configurationSource,
        bool checkClrProperty = false)
    {
        var existingProperty = Metadata.FindProperty(propertyName);
        if (existingProperty == null)
        {
            if (DeclinesClrMemberTypeChange(
                propertyType, memberInfo ?? FindClrMember(propertyName), typeConfigurationSource, configurationSource))
            {
                return false;
            }

            return configurationSource.HasValue
                && CanAddProperty(
                    propertyType ?? memberInfo?.GetMemberType(), propertyName, configurationSource.Value,
                    checkClrProperty: checkClrProperty);
        }

        if (IsCompatible(memberInfo, existingProperty)
            && (propertyType == null || propertyType == existingProperty.ClrType))
        {
            return true;
        }

        if (memberInfo == null
            && DeclinesClrMemberTypeChange(
                propertyType, existingProperty.PropertyInfo ?? (MemberInfo?)existingProperty.FieldInfo,
                typeConfigurationSource, configurationSource))
        {
            return false;
        }

        return ((memberInfo == null || (memberInfo is PropertyInfo propertyInfo && propertyInfo.IsIndexerProperty()))
                && (existingProperty.GetTypeConfigurationSource() is not { } existingTypeConfigurationSource
                    || typeConfigurationSource.Overrides(existingTypeConfigurationSource)))
            || configurationSource.Overrides(existingProperty.GetConfigurationSource());
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected abstract bool CanAddProperty(
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] Type? propertyType,
        string propertyName,
        ConfigurationSource configurationSource,
        bool checkClrProperty = false,
        bool skipTypeCheck = false);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual bool CanRemoveProperty(
        Property property,
        ConfigurationSource configurationSource,
        bool canOverrideSameSource = true)
    {
        Check.NotNull(property);
        Check.DebugAssert(property.DeclaringType == Metadata, "property.DeclaringEntityType != Metadata");

        var currentConfigurationSource = property.GetConfigurationSource();
        return configurationSource.Overrides(currentConfigurationSource)
            && (canOverrideSameSource || (configurationSource != currentConfigurationSource));
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual ConfigurationSource? RemoveProperty(
        Property property,
        ConfigurationSource configurationSource,
        bool canOverrideSameSource = true)
    {
        var currentConfigurationSource = property.GetConfigurationSource();
        if (!configurationSource.Overrides(currentConfigurationSource)
            || !(canOverrideSameSource || (configurationSource != currentConfigurationSource)))
        {
            return null;
        }

        using (Metadata.Model.DelayConventions())
        {
            var detachedRelationships = property.GetContainingForeignKeys().ToList()
                .Select(InternalEntityTypeBuilder.DetachRelationship).ToList();

            foreach (var key in property.GetContainingKeys().ToList())
            {
                detachedRelationships.AddRange(
                    key.GetReferencingForeignKeys().ToList()
                        .Select(InternalEntityTypeBuilder.DetachRelationship));
                var removed = key.DeclaringEntityType.Builder.HasNoKey(key, configurationSource);
                Check.DebugAssert(removed != null, "removed is null");
            }

            foreach (var index in property.GetContainingIndexes().ToList())
            {
                var removed = index.DeclaringEntityType.Builder.HasNoIndex(index, configurationSource);
                Check.DebugAssert(removed != null, "removed is null");
            }

            if (property.IsInModel)
            {
                var removedProperty = Metadata.RemoveProperty(property.Name);
                Check.DebugAssert(removedProperty == property, "removedProperty != property");
            }

            foreach (var relationshipSnapshot in detachedRelationships)
            {
                relationshipSnapshot.Attach();
            }
        }

        return currentConfigurationSource;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual InternalTypeBaseBuilder RemoveUnusedImplicitProperties(IReadOnlyList<IConventionProperty> properties)
    {
        foreach (var property in properties)
        {
            if (property.IsInModel && property.IsImplicitlyCreated())
            {
                RemovePropertyIfUnused((Property)property, ConfigurationSource.Convention);
            }
        }

        return this;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual void RemovePropertyIfUnused(Property property, ConfigurationSource configurationSource)
    {
        if (!property.IsInModel
            || !property.DeclaringType.Builder.CanRemoveProperty(property, configurationSource)
            || property.GetContainingIndexes().Any()
            || property.GetContainingForeignKeys().Any()
            || property.GetContainingKeys().Any())
        {
            return;
        }

        var removedProperty = property.DeclaringType.RemoveProperty(property.Name);
        Check.DebugAssert(removedProperty == property, "removedProperty != property");
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual InternalComplexPropertyBuilder? ComplexIndexerProperty(
        [DynamicallyAccessedMembers(IProperty.DynamicallyAccessedMemberTypes)] Type? propertyType,
        string propertyName,
        [DynamicallyAccessedMembers(IProperty.DynamicallyAccessedMemberTypes)] Type? complexType,
        bool? collection,
        ConfigurationSource? configurationSource)
    {
        var indexerPropertyInfo = Metadata.FindIndexerPropertyInfo();
        return indexerPropertyInfo == null
            ? throw new InvalidOperationException(
                CoreStrings.NonIndexerEntityType(propertyName, Metadata.DisplayName(), typeof(string).ShortDisplayName()))
            : ComplexProperty(
                propertyType, propertyName, indexerPropertyInfo, complexTypeName: null, complexType, collection, configurationSource);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual InternalComplexPropertyBuilder? ComplexProperty(
        MemberInfo memberInfo,
        string? complexTypeName,
        bool? collection,
        ConfigurationSource? configurationSource)
        => ComplexProperty(
            memberInfo.GetMemberType(), memberInfo.Name, memberInfo, complexTypeName,
            complexType: null, collection, configurationSource);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual InternalComplexPropertyBuilder? ComplexProperty(
        [DynamicallyAccessedMembers(IProperty.DynamicallyAccessedMemberTypes)] Type? propertyType,
        string propertyName,
        string? complexTypeName,
        bool? collection,
        ConfigurationSource? configurationSource)
        => ComplexProperty(
            propertyType, propertyName, memberInfo: null, complexTypeName, complexType: null, collection, configurationSource);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual InternalComplexPropertyBuilder? ComplexProperty(
        [DynamicallyAccessedMembers(IProperty.DynamicallyAccessedMemberTypes)] Type? propertyType,
        string propertyName,
        MemberInfo? memberInfo,
        string? complexTypeName,
        [DynamicallyAccessedMembers(IProperty.DynamicallyAccessedMemberTypes)] Type? complexType,
        bool? collection,
        ConfigurationSource? configurationSource)
    {
        var typeBase = Metadata;
        List<ComplexProperty>? propertiesToDetach = null;
        var existingComplexProperty = Metadata.FindComplexProperty(propertyName);
        if (existingComplexProperty != null)
        {
            if (existingComplexProperty.DeclaringType != Metadata)
            {
                if (!IsIgnored(propertyName, configurationSource))
                {
                    Metadata.RemoveIgnored(propertyName);
                }

                typeBase = existingComplexProperty.DeclaringType;
            }

            var existingComplexType = existingComplexProperty.ComplexType;
            if (IsCompatible(memberInfo, existingComplexProperty)
                && (propertyType == null
                    || existingComplexProperty.ClrType == propertyType)
                && (complexType == null
                    || existingComplexType.ClrType == complexType)
                && (collection == null
                    || collection.Value == existingComplexProperty.IsCollection))
            {
                if (configurationSource.HasValue)
                {
                    existingComplexProperty.UpdateConfigurationSource(configurationSource.Value);
                }

                return existingComplexProperty.Builder;
            }

            if (!configurationSource.Overrides(existingComplexProperty.GetConfigurationSource()))
            {
                return null;
            }

            Debug.Assert(configurationSource.HasValue);

            memberInfo ??= existingComplexProperty.PropertyInfo ?? (MemberInfo?)existingComplexProperty.FieldInfo;

            propertiesToDetach = [existingComplexProperty];
        }
        else
        {
            if (configurationSource != ConfigurationSource.Explicit
                && (!configurationSource.HasValue
                    || !CanAddComplexProperty(
                        propertyName, propertyType ?? memberInfo?.GetMemberType(), complexType, collection, configurationSource.Value)))
            {
                return null;
            }

            foreach (var derivedType in Metadata.GetDerivedTypes())
            {
                var derivedProperty = derivedType.FindDeclaredComplexProperty(propertyName);
                if (derivedProperty != null)
                {
                    propertiesToDetach ??= [];

                    propertiesToDetach.Add(derivedProperty);
                }
            }

            memberInfo ??= FindClrMember(propertyName);
        }

        if (propertyType == null)
        {
            if (memberInfo == null)
            {
                throw new InvalidOperationException(CoreStrings.NoPropertyType(propertyName, Metadata.DisplayName()));
            }

            propertyType = memberInfo.GetMemberType();
        }

        if (collection == false)
        {
            complexType = propertyType.UnwrapNullableType();
        }

        if (collection == null
            || complexType == null)
        {
            var elementType = propertyType.TryGetSequenceType();
            collection ??= elementType != null;
            complexType ??= (collection.Value ? elementType : propertyType)?.UnwrapNullableType();
        }

        var model = Metadata.Model;
        ComplexProperty complexProperty;
        using (model.DelayConventions())
        {
            var detachedProperties = propertiesToDetach == null ? null : DetachProperties(propertiesToDetach);
            if (existingComplexProperty == null)
            {
                Metadata.RemoveIgnored(propertyName);

                RemoveMembersInHierarchy(propertyName, configurationSource.Value);
            }

            complexProperty = typeBase.AddComplexProperty(
                propertyName, propertyType, memberInfo, complexTypeName, complexType!, collection.Value, configurationSource.Value)!;

            if (detachedProperties != null)
            {
                foreach (var detachedProperty in detachedProperties)
                {
                    detachedProperty.Attach(this);
                }
            }
        }

        return complexProperty.IsInModel
            ? complexProperty.Builder
            : Metadata.FindComplexProperty(propertyName)?.Builder;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual bool CanHaveComplexProperty(
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] Type? propertyType,
        string propertyName,
        MemberInfo? memberInfo,
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] Type? complexType,
        bool? collection,
        ConfigurationSource? configurationSource)
    {
        propertyType ??= memberInfo?.GetMemberType();
        var existingComplexProperty = Metadata.FindComplexProperty(propertyName);
        var existingComplexType = existingComplexProperty?.ComplexType;
        return existingComplexProperty != null ? (IsCompatible(memberInfo, existingComplexProperty) && (propertyType == null || existingComplexProperty.ClrType == propertyType) && (complexType == null || existingComplexType!.ClrType == complexType) && (collection == null || collection.Value == existingComplexProperty.IsCollection)) || configurationSource.Overrides(existingComplexProperty.GetConfigurationSource()) : configurationSource.HasValue && CanAddComplexProperty(propertyName, propertyType, complexType, collection, configurationSource.Value);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public abstract bool CanAddComplexProperty(
        string propertyName,
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] Type? propertyType,
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] Type? targetType,
        bool? collection,
        ConfigurationSource configurationSource,
        bool checkClrProperty = false);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual InternalTypeBaseBuilder? HasNoComplexProperty(
        ComplexProperty complexProperty,
        ConfigurationSource configurationSource)
    {
        if (!CanRemoveComplexProperty(complexProperty, configurationSource))
        {
            return null;
        }

        using (Metadata.Model.DelayConventions())
        {
            var members = GetComplexPropertyMembers(complexProperty).ToList();
            var properties = members.OfType<Property>().ToList();
            var detachedRelationships = properties
                .SelectMany(p => p.GetContainingForeignKeys())
                .Distinct()
                .ToList()
                .Select(InternalEntityTypeBuilder.DetachRelationship)
                .ToList();

            foreach (var key in properties.SelectMany(p => p.GetContainingKeys()).Distinct().ToList())
            {
                detachedRelationships.AddRange(
                    key.GetReferencingForeignKeys().ToList()
                        .Select(InternalEntityTypeBuilder.DetachRelationship));

                if (key.IsInModel)
                {
                    var removed = key.DeclaringEntityType.Builder.HasNoKey(key, configurationSource);
                    Check.DebugAssert(removed != null, "removed is null");
                }
            }

            foreach (var index in members.SelectMany(p => p.GetContainingIndexes()).Distinct().ToList())
            {
                var removed = index.DeclaringEntityType.Builder.HasNoIndex(index, configurationSource);
                Check.DebugAssert(removed != null, "removed is null");
            }

            Metadata.RemoveComplexProperty(complexProperty);

            foreach (var relationship in detachedRelationships)
            {
                relationship.Attach();
            }
        }

        return this;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual bool CanRemoveComplexProperty(ComplexProperty complexProperty, ConfigurationSource configurationSource)
        => configurationSource.Overrides(complexProperty.GetConfigurationSource());

    internal static IEnumerable<PropertyBase> GetComplexPropertyMembers(ComplexProperty complexProperty)
    {
        yield return complexProperty;

        foreach (var member in complexProperty.ComplexType.GetDeclaredMembers())
        {
            if (member is ComplexProperty nestedComplexProperty)
            {
                foreach (var nestedMember in GetComplexPropertyMembers(nestedComplexProperty))
                {
                    yield return nestedMember;
                }
            }
            else
            {
                yield return member;
            }
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static List<ComplexPropertySnapshot>? DetachProperties(IReadOnlyList<ComplexProperty> propertiesToDetach)
    {
        if (propertiesToDetach.Count == 0)
        {
            return null;
        }

        var detachedProperties = new List<ComplexPropertySnapshot>();
        foreach (var propertyToDetach in propertiesToDetach)
        {
            var snapshot = InternalComplexPropertyBuilder.Detach(propertyToDetach);
            if (snapshot == null)
            {
                continue;
            }

            detachedProperties.Add(snapshot);
        }

        return detachedProperties;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual bool IsIgnored(string name, ConfigurationSource? configurationSource)
    {
        Check.NotEmpty(name);

        return configurationSource != ConfigurationSource.Explicit
            && !configurationSource.OverridesStrictly(Metadata.FindIgnoredConfigurationSource(name));
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public abstract InternalTypeBaseBuilder? Ignore(string name, ConfigurationSource configurationSource);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual bool CanIgnore(string name, ConfigurationSource configurationSource)
        => CanIgnore(name, configurationSource, shouldThrow: false);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected abstract bool CanIgnore(string name, ConfigurationSource configurationSource, bool shouldThrow);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual InternalTypeBaseBuilder? HasChangeTrackingStrategy(
        ChangeTrackingStrategy? changeTrackingStrategy,
        ConfigurationSource configurationSource)
    {
        if (CanSetChangeTrackingStrategy(changeTrackingStrategy, configurationSource))
        {
            Metadata.SetChangeTrackingStrategy(changeTrackingStrategy, configurationSource);

            return this;
        }

        return null;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual bool CanSetChangeTrackingStrategy(
        ChangeTrackingStrategy? changeTrackingStrategy,
        ConfigurationSource configurationSource)
        => configurationSource.Overrides(Metadata.GetChangeTrackingStrategyConfigurationSource())
            || Metadata.GetChangeTrackingStrategy() == changeTrackingStrategy;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual InternalTypeBaseBuilder? UsePropertyAccessMode(
        PropertyAccessMode? propertyAccessMode,
        ConfigurationSource configurationSource)
    {
        if (CanSetPropertyAccessMode(propertyAccessMode, configurationSource))
        {
            Metadata.SetPropertyAccessMode(propertyAccessMode, configurationSource);

            return this;
        }

        return null;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual bool CanSetPropertyAccessMode(PropertyAccessMode? propertyAccessMode, ConfigurationSource configurationSource)
        => configurationSource.Overrides(((IConventionTypeBase)Metadata).GetPropertyAccessModeConfigurationSource())
            || ((IConventionTypeBase)Metadata).GetPropertyAccessMode() == propertyAccessMode;

    private const string DefaultDiscriminatorName = "Discriminator";

    private static readonly Type DefaultDiscriminatorType = typeof(string);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual InternalTypeBaseBuilder? HasNoDiscriminator(ConfigurationSource configurationSource)
    {
        if (Metadata[CoreAnnotationNames.DiscriminatorProperty] == null)
        {
            return this;
        }

        if (!configurationSource.Overrides(Metadata.GetDiscriminatorPropertyConfigurationSource()))
        {
            return null;
        }

        if (((IReadOnlyTypeBase)Metadata).FindDiscriminatorProperty()?.DeclaringType == Metadata)
        {
            RemoveUnusedDiscriminatorProperty(null, configurationSource);
        }

        Metadata.SetDiscriminatorProperty(null, configurationSource);

        RemoveIncompatibleDiscriminatorValues(Metadata, null, configurationSource);

        return this;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual InternalPropertyBuilder? GetOrCreateDiscriminatorProperty(
        Type? type,
        string? name,
        MemberInfo? memberInfo,
        ConfigurationSource configurationSource)
    {
        if (memberInfo != null)
        {
            type ??= memberInfo.GetMemberType();
            name ??= memberInfo.Name;
        }
        else
        {
            var existingDiscriminatorProperty = ((IReadOnlyTypeBase)Metadata).FindDiscriminatorProperty();
            if ((name == null || (existingDiscriminatorProperty?.Name) == name)
                && (type == null || (existingDiscriminatorProperty?.ClrType) == type))
            {
                type ??= existingDiscriminatorProperty?.ClrType;
                name ??= existingDiscriminatorProperty?.Name;
            }

            type ??= DefaultDiscriminatorType;
            name ??= DefaultDiscriminatorName;
        }

        var rootType = Metadata.GetRootType();
        var discriminatorPropertyBuilder = rootType.Builder.Property(
            type,
            name,
            memberInfo,
            typeConfigurationSource: ConfigurationSource.Convention,
            ConfigurationSource.Convention);

        if (discriminatorPropertyBuilder == null)
        {
            if (configurationSource != ConfigurationSource.Convention)
            {
                // Removing a property backed by a CLR member doesn't allow it to be recreated with another type
                var clrMember = memberInfo ?? rootType.Builder.FindClrMember(name);
                if (IsClrMemberTypeMismatch(type, clrMember))
                {
                    if (configurationSource == ConfigurationSource.Explicit)
                    {
                        throw new InvalidOperationException(
                            CoreStrings.PropertyWrongClrType(
                                name, rootType.DisplayName(), clrMember.GetMemberType().ShortDisplayName(), type.ShortDisplayName()));
                    }

                    return null;
                }

                var existingProperty = rootType.FindProperty(name);
                if (existingProperty != null)
                {
                    rootType.Builder.RemoveProperty(existingProperty, configurationSource);
                }
                else if (!rootType.Builder.IsIgnored(name, configurationSource))
                {
                    rootType.RemoveIgnored(name);
                }

                discriminatorPropertyBuilder = rootType.Builder.Property(
                    type,
                    name,
                    memberInfo,
                    typeConfigurationSource: ConfigurationSource.Convention,
                    ConfigurationSource.Convention);
            }

            if (discriminatorPropertyBuilder == null)
            {
                return null;
            }
        }

        var discriminatorProperty = discriminatorPropertyBuilder.Metadata;
        RemoveUnusedDiscriminatorProperty(discriminatorProperty, configurationSource);

        rootType.SetDiscriminatorProperty(discriminatorProperty, configurationSource);

        RemoveIncompatibleDiscriminatorValues(Metadata, discriminatorProperty, configurationSource);

        discriminatorPropertyBuilder.AfterSave(PropertySaveBehavior.Throw, ConfigurationSource.Convention);
        discriminatorPropertyBuilder.IsRequired(true, ConfigurationSource.Convention);
        discriminatorPropertyBuilder.HasValueGeneratorFactory(
            typeof(DiscriminatorValueGeneratorFactory), ConfigurationSource.Convention);

        return discriminatorPropertyBuilder;
    }

    private void RemoveUnusedDiscriminatorProperty(Property? newDiscriminatorProperty, ConfigurationSource configurationSource)
    {
        var oldDiscriminatorProperty = ((IReadOnlyTypeBase)Metadata).FindDiscriminatorProperty() as Property;
        if (oldDiscriminatorProperty?.IsInModel == true
            && oldDiscriminatorProperty != newDiscriminatorProperty)
        {
            oldDiscriminatorProperty.DeclaringType.Builder.RemoveUnusedImplicitProperties([oldDiscriminatorProperty]);

            if (oldDiscriminatorProperty.IsInModel)
            {
                // TODO: Remove this once layering is implemented, #15898
                oldDiscriminatorProperty.Builder.AfterSave(null, ConfigurationSource.Convention);
                oldDiscriminatorProperty.Builder.IsRequired(null, ConfigurationSource.Convention);
                oldDiscriminatorProperty.Builder.HasValueGenerator((Type?)null, ConfigurationSource.Convention);
            }
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual bool CanSetDiscriminator(string? name, Type? type, ConfigurationSource configurationSource)
        => name == null && type == null
            ? CanRemoveDiscriminator(configurationSource)
            : CanSetDiscriminator(((IReadOnlyTypeBase)Metadata).FindDiscriminatorProperty(), name, type, configurationSource);

    private bool CanSetDiscriminator(
        IReadOnlyProperty? discriminatorProperty,
        string? name,
        Type? discriminatorType,
        ConfigurationSource configurationSource)
        => ((name == null && discriminatorType == null)
                || ((name == null || discriminatorProperty?.Name == name)
                    && (discriminatorType == null || discriminatorProperty?.ClrType == discriminatorType))
                || configurationSource.Overrides(Metadata.GetRootType().GetDiscriminatorPropertyConfigurationSource()))
            && (discriminatorProperty != null
                || Metadata.GetRootType().Builder.CanAddDiscriminatorProperty(
                    discriminatorType ?? DefaultDiscriminatorType,
                    name ?? DefaultDiscriminatorName,
                    configurationSource));

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual bool CanRemoveDiscriminator(ConfigurationSource configurationSource)
        => CanSetAnnotation(CoreAnnotationNames.DiscriminatorProperty, null, configurationSource);

    private bool CanAddDiscriminatorProperty(
        Type propertyType,
        string name,
        ConfigurationSource configurationSource)
    {
        var conflictingProperty = Metadata.FindPropertiesInHierarchy(name).FirstOrDefault();
        if (conflictingProperty != null
            && (conflictingProperty.IsShadowProperty() || conflictingProperty.IsIndexerProperty())
            && conflictingProperty.ClrType != propertyType
            && !configurationSource.Overrides(conflictingProperty.GetTypeConfigurationSource()))
        {
            return false;
        }

        // GetOrCreateDiscriminatorProperty always adds the property with a Convention type configuration source,
        // so only an explicit call gets past a CLR member of another type (and then throws)
        return configurationSource == ConfigurationSource.Explicit
            || (!IsIgnored(name, configurationSource)
                && !IsClrMemberTypeMismatch(propertyType, FindClrMember(name)));
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual void RemoveIncompatibleDiscriminatorValues(
        TypeBase structuralType,
        Property? newDiscriminatorProperty,
        ConfigurationSource configurationSource)
    {
        if ((newDiscriminatorProperty != null || structuralType.BaseType != null)
            && (newDiscriminatorProperty == null
                || newDiscriminatorProperty.ClrType.IsInstanceOfType(((IReadOnlyTypeBase)structuralType).GetDiscriminatorValue())))
        {
            return;
        }

        if (configurationSource.Overrides(((IConventionTypeBase)structuralType).GetDiscriminatorValueConfigurationSource()))
        {
            ((IMutableTypeBase)structuralType).RemoveDiscriminatorValue();
        }

        if (structuralType.BaseType == null)
        {
            foreach (var derivedType in structuralType.GetDerivedTypes())
            {
                if (configurationSource.Overrides(((IConventionTypeBase)derivedType).GetDiscriminatorValueConfigurationSource()))
                {
                    ((IMutableTypeBase)derivedType).RemoveDiscriminatorValue();
                }
            }
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual (InternalTypeBaseBuilder Builder, MemberInfo FinalMember) ResolveComplexChain(
        IReadOnlyList<MemberInfo> memberChain)
    {
        if (memberChain.Count == 1)
        {
            return (this, memberChain[0].ResolveMemberForType(Metadata.ClrType));
        }

        var builder = this;
        for (var i = 0; i < memberChain.Count - 1; i++)
        {
            var member = memberChain[i].ResolveMemberForType(builder.Metadata.ClrType);
            var memberName = member.GetSimpleMemberName();
            var metadata = builder.Metadata;

            var conflictingMember = metadata.FindMembersInHierarchy(memberName).FirstOrDefault();
            builder = conflictingMember switch
            {
                ComplexProperty { IsCollection: true } =>
                    throw new InvalidOperationException(
                        CoreStrings.ComplexPropertyChainOnCollection(memberName, ((IReadOnlyTypeBase)metadata).DisplayName())),
                not null and not Internal.ComplexProperty when conflictingMember.GetConfigurationSource() == ConfigurationSource.Explicit =>
                    throw new InvalidOperationException(
                        CoreStrings.ComplexPropertyChainInvalidMember(memberName, ((IReadOnlyTypeBase)metadata).DisplayName())),
                _ => builder.ComplexProperty(
                    member,
                    complexTypeName: null,
                    collection: false,
                    ConfigurationSource.Explicit)!.Metadata.ComplexType.Builder
            };
        }

        return (builder, memberChain[^1].ResolveMemberForType(builder.Metadata.ClrType));
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual (InternalTypeBaseBuilder Builder, string FinalName) ResolveComplexChainByName(string dottedName)
    {
        var segments = dottedName.Split('.');
        if (segments.Length == 1)
        {
            return (this, dottedName);
        }

        // Validate no empty segments (including the final one, e.g. "Address." or "Address..Street")
        foreach (var segment in segments)
        {
            if (string.IsNullOrEmpty(segment))
            {
                throw new InvalidOperationException(
                    CoreStrings.ComplexPropertyChainInvalidSegment(dottedName));
            }
        }

        var builder = this;
        for (var i = 0; i < segments.Length - 1; i++)
        {
            var segment = segments[i];
            var metadata = builder.Metadata;

            var conflictingMember = metadata.FindMembersInHierarchy(segment).FirstOrDefault();
            switch (conflictingMember)
            {
                case ComplexProperty { IsCollection: true }:
                    throw new InvalidOperationException(
                        CoreStrings.ComplexPropertyChainOnCollection(segment, ((IReadOnlyTypeBase)metadata).DisplayName()));
                case not null and not Internal.ComplexProperty
                    when conflictingMember.GetConfigurationSource() == ConfigurationSource.Explicit:
                    throw new InvalidOperationException(
                        CoreStrings.ComplexPropertyChainInvalidMember(segment, ((IReadOnlyTypeBase)metadata).DisplayName()));
            }

            var memberInfo = metadata.ClrType.GetMembersInHierarchy(segment).FirstOrDefault();
            if (conflictingMember is ComplexProperty complexProperty)
            {
                complexProperty.UpdateConfigurationSource(ConfigurationSource.Explicit);

                builder = complexProperty.ComplexType.Builder;
                continue;
            }

            if (memberInfo == null)
            {
                throw new InvalidOperationException(
                    CoreStrings.ComplexPropertyChainIntermediateNotFound(segment, ((IReadOnlyTypeBase)metadata).DisplayName()));
            }

            var complexBuilder = builder.ComplexProperty(
                propertyType: null, segment, memberInfo, complexTypeName: null,
                complexType: null, collection: false, ConfigurationSource.Explicit);

            builder = complexBuilder!.Metadata.ComplexType.Builder;
        }

        return (builder, segments[^1]);
    }

    IConventionTypeBase IConventionTypeBaseBuilder.Metadata
    {
        [DebuggerStepThrough]
        get => Metadata;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [DebuggerStepThrough]
    IConventionTypeBaseBuilder? IConventionTypeBaseBuilder.HasAnnotation(string name, object? value, bool fromDataAnnotation)
        => (IConventionTypeBaseBuilder?)base.HasAnnotation(
            name, value, fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [DebuggerStepThrough]
    IConventionTypeBaseBuilder? IConventionTypeBaseBuilder.HasNonNullAnnotation(string name, object? value, bool fromDataAnnotation)
        => (IConventionTypeBaseBuilder?)base.HasNonNullAnnotation(
            name, value, fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [DebuggerStepThrough]
    IConventionTypeBaseBuilder? IConventionTypeBaseBuilder.HasNoAnnotation(string name, bool fromDataAnnotation)
        => (IConventionTypeBaseBuilder?)base.HasNoAnnotation(
            name, fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [DebuggerStepThrough]
    bool IConventionTypeBaseBuilder.CanRemoveDiscriminator(bool fromDataAnnotation)
        => CanRemoveDiscriminator(fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [DebuggerStepThrough]
    IConventionPropertyBuilder? IConventionTypeBaseBuilder.Property(MemberInfo memberInfo, bool fromDataAnnotation)
        => Property(memberInfo, fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [DebuggerStepThrough]
    IConventionPropertyBuilder? IConventionTypeBaseBuilder.Property(
        Type propertyType,
        string propertyName,
        bool setTypeConfigurationSource,
        bool fromDataAnnotation)
        => Property(
            propertyType,
            propertyName, setTypeConfigurationSource
                ? fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention
                : null, fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [DebuggerStepThrough]
    bool IConventionTypeBaseBuilder.CanHaveProperty(
        Type? propertyType,
        string propertyName,
        bool fromDataAnnotation)
        => CanHaveProperty(
            propertyType,
            propertyName,
            null,
            propertyType != null
                ? fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention
                : null,
            fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [DebuggerStepThrough]
    bool IConventionTypeBaseBuilder.CanHaveProperty(MemberInfo memberInfo, bool fromDataAnnotation)
        => CanHaveProperty(
            memberInfo.GetMemberType(),
            memberInfo.Name,
            memberInfo,
            fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention,
            fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [DebuggerStepThrough]
    IConventionPropertyBuilder? IConventionTypeBaseBuilder.PrimitiveCollection(
        Type propertyType,
        string propertyName,
        Type? elementType,
        bool setTypeConfigurationSource,
        bool fromDataAnnotation)
        => PrimitiveCollection(
            propertyType,
            propertyName,
            memberInfo: null,
            setTypeConfigurationSource
                ? fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention
                : null,
            fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention,
            elementType);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [DebuggerStepThrough]
    IConventionPropertyBuilder? IConventionTypeBaseBuilder.PrimitiveCollection(
        MemberInfo memberInfo,
        Type? elementType,
        bool fromDataAnnotation)
        => PrimitiveCollection(
            memberInfo.GetMemberType(),
            memberInfo.GetSimpleMemberName(),
            memberInfo,
            fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention,
            fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention,
            elementType);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [DebuggerStepThrough]
    bool IConventionTypeBaseBuilder.CanHavePrimitiveCollection(
        Type? propertyType,
        string propertyName,
        Type? elementType,
        bool fromDataAnnotation)
    {
        var configurationSource = fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention;
        var existingProperty = Metadata.FindProperty(propertyName);
        if (existingProperty?.GetElementType()?.ClrType is { } configuredElementType)
        {
            // The property is already a primitive collection; a requested element type must match the configured one
            // unless this configuration source can override the existing configuration.
            if (elementType != null
                && elementType != configuredElementType
                && !configurationSource.Overrides(existingProperty.GetConfigurationSource()))
            {
                return false;
            }
        }
        else
        {
            var effectiveType = propertyType
                ?? FindClrMember(propertyName)?.GetMemberType();
            if (elementType == null
                && effectiveType != null
                && effectiveType.TryGetElementType(typeof(IEnumerable<>)) == null)
            {
                return false;
            }
        }

        return CanHaveProperty(
            propertyType,
            propertyName,
            null,
            propertyType != null
                ? configurationSource
                : null,
            configurationSource);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [DebuggerStepThrough]
    bool IConventionTypeBaseBuilder.CanHavePrimitiveCollection(MemberInfo memberInfo, Type? elementType, bool fromDataAnnotation)
    {
        var configurationSource = fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention;
        var existingProperty = Metadata.FindProperty(memberInfo.GetSimpleMemberName());
        if (existingProperty?.GetElementType()?.ClrType is { } configuredElementType)
        {
            if (elementType != null
                && elementType != configuredElementType
                && !configurationSource.Overrides(existingProperty.GetConfigurationSource()))
            {
                return false;
            }
        }
        else if (elementType == null
                 && memberInfo.GetMemberType().TryGetElementType(typeof(IEnumerable<>)) == null)
        {
            return false;
        }

        return CanHaveProperty(
            memberInfo.GetMemberType(),
            memberInfo.Name,
            memberInfo,
            configurationSource,
            configurationSource);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [DebuggerStepThrough]
    IConventionPropertyBuilder? IConventionTypeBaseBuilder.IndexerProperty(
        Type propertyType,
        string propertyName,
        bool fromDataAnnotation)
        => Property(
            propertyType,
            propertyName,
            Metadata.FindIndexerPropertyInfo(),
            fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention,
            fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention,
            collection: false);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [DebuggerStepThrough]
    bool IConventionTypeBaseBuilder.CanHaveIndexerProperty(
        Type propertyType,
        string propertyName,
        bool fromDataAnnotation)
        => CanHaveProperty(
            propertyType,
            propertyName,
            Metadata.FindIndexerPropertyInfo(),
            fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention,
            fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [DebuggerStepThrough]
    IConventionPropertyBuilder? IConventionTypeBaseBuilder.CreateUniqueProperty(
        Type propertyType,
        string basePropertyName,
        bool required)
        => CreateUniqueProperty(propertyType, basePropertyName, required);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [DebuggerStepThrough]
    IReadOnlyList<IConventionProperty>? IConventionTypeBaseBuilder.GetOrCreateProperties(
        IReadOnlyList<string>? propertyNames,
        bool fromDataAnnotation)
        => GetOrCreateProperties(
            propertyNames, fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [DebuggerStepThrough]
    IReadOnlyList<IConventionProperty>? IConventionTypeBaseBuilder.GetOrCreateProperties(
        IEnumerable<MemberInfo>? memberInfos,
        bool fromDataAnnotation)
        => GetOrCreateProperties(memberInfos, fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [DebuggerStepThrough]
    IConventionTypeBaseBuilder IConventionTypeBaseBuilder.RemoveUnusedImplicitProperties(
        IReadOnlyList<IConventionProperty> properties)
        => RemoveUnusedImplicitProperties(properties);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [DebuggerStepThrough]
    IConventionTypeBaseBuilder? IConventionTypeBaseBuilder.HasNoProperty(IConventionProperty property, bool fromDataAnnotation)
        => RemoveProperty(
                (Property)property,
                fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention)
            == null
                ? null
                : this;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [DebuggerStepThrough]
    bool IConventionTypeBaseBuilder.CanRemoveProperty(IConventionProperty property, bool fromDataAnnotation)
        => CanRemoveProperty(
            (Property)property,
            fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [DebuggerStepThrough]
    IConventionComplexPropertyBuilder? IConventionTypeBaseBuilder.ComplexProperty(
        Type propertyType,
        string propertyName,
        Type? complexType,
        bool fromDataAnnotation)
        => ComplexProperty(
            propertyType,
            propertyName,
            memberInfo: null,
            complexTypeName: null,
            complexType: complexType,
            collection: false,
            configurationSource: fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [DebuggerStepThrough]
    IConventionComplexPropertyBuilder? IConventionTypeBaseBuilder.ComplexProperty(
        MemberInfo memberInfo,
        Type? complexType,
        bool fromDataAnnotation)
        => ComplexProperty(
            propertyType: memberInfo.GetMemberType(),
            propertyName: memberInfo.Name,
            memberInfo: memberInfo,
            complexTypeName: null,
            complexType: complexType,
            collection: false,
            configurationSource: fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [DebuggerStepThrough]
    bool IConventionTypeBaseBuilder.CanHaveComplexProperty(
        Type? propertyType,
        string propertyName,
        Type? complexType,
        bool fromDataAnnotation)
        => CanHaveComplexProperty(
            propertyType,
            propertyName,
            memberInfo: null,
            complexType,
            collection: false,
            configurationSource: fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [DebuggerStepThrough]
    bool IConventionTypeBaseBuilder.CanHaveComplexProperty(MemberInfo memberInfo, Type? complexType, bool fromDataAnnotation)
        => CanHaveComplexProperty(
            memberInfo.GetMemberType(),
            memberInfo.Name,
            memberInfo,
            complexType,
            collection: false,
            configurationSource: fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [DebuggerStepThrough]
    public IConventionComplexPropertyBuilder? ComplexCollection(
        Type propertyType,
        string propertyName,
        Type? complexType = null,
        bool fromDataAnnotation = false)
        => ComplexProperty(
            propertyType,
            propertyName,
            memberInfo: null,
            complexTypeName: null,
            complexType: complexType,
            collection: true,
            configurationSource: fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [DebuggerStepThrough]
    public IConventionComplexPropertyBuilder? ComplexCollection(
        MemberInfo memberInfo,
        Type? complexType = null,
        bool fromDataAnnotation = false)
        => ComplexProperty(
            propertyType: memberInfo.GetMemberType(),
            propertyName: memberInfo.Name,
            memberInfo: memberInfo,
            complexTypeName: null,
            complexType: complexType,
            collection: true,
            configurationSource: fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention);

    bool IConventionTypeBaseBuilder.CanHaveComplexCollection(
        Type? propertyType,
        string propertyName,
        Type? complexType,
        bool fromDataAnnotation)
        => CanHaveComplexProperty(
            propertyType,
            propertyName,
            memberInfo: null,
            complexType,
            collection: true,
            configurationSource: fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention);

    bool IConventionTypeBaseBuilder.CanHaveComplexCollection(MemberInfo memberInfo, Type? complexType, bool fromDataAnnotation)
        => CanHaveComplexProperty(
            memberInfo.GetMemberType(),
            memberInfo.Name,
            memberInfo,
            complexType,
            collection: true,
            configurationSource: fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [DebuggerStepThrough]
    IConventionComplexPropertyBuilder? IConventionTypeBaseBuilder.ComplexIndexerProperty(
        Type propertyType,
        string propertyName,
        Type? complexType,
        bool fromDataAnnotation)
        => ComplexIndexerProperty(
            propertyType,
            propertyName,
            complexType,
            collection: false,
            fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [DebuggerStepThrough]
    bool IConventionTypeBaseBuilder.CanHaveComplexIndexerProperty(
        Type propertyType,
        string propertyName,
        Type? complexType,
        bool fromDataAnnotation)
        => CanHaveComplexProperty(
            propertyType,
            propertyName,
            Metadata.FindIndexerPropertyInfo(),
            complexType,
            collection: false,
            configurationSource: fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [DebuggerStepThrough]
    IConventionTypeBaseBuilder? IConventionTypeBaseBuilder.HasNoComplexProperty(
        IConventionComplexProperty complexProperty,
        bool fromDataAnnotation)
        => HasNoComplexProperty(
            (ComplexProperty)complexProperty,
            fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [DebuggerStepThrough]
    bool IConventionTypeBaseBuilder.CanRemoveComplexProperty(IConventionComplexProperty complexProperty, bool fromDataAnnotation)
        => CanRemoveComplexProperty(
            (ComplexProperty)complexProperty,
            fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    bool IConventionTypeBaseBuilder.IsIgnored(string memberName, bool fromDataAnnotation)
        => IsIgnored(memberName, fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [DebuggerStepThrough]
    IConventionTypeBaseBuilder? IConventionTypeBaseBuilder.Ignore(string memberName, bool fromDataAnnotation)
        => Ignore(memberName, fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [DebuggerStepThrough]
    bool IConventionTypeBaseBuilder.CanIgnore(string memberName, bool fromDataAnnotation)
        => CanIgnore(memberName, fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [DebuggerStepThrough]
    IConventionTypeBaseBuilder? IConventionTypeBaseBuilder.HasChangeTrackingStrategy(
        ChangeTrackingStrategy? changeTrackingStrategy,
        bool fromDataAnnotation)
        => HasChangeTrackingStrategy(
            changeTrackingStrategy, fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [DebuggerStepThrough]
    bool IConventionTypeBaseBuilder.CanSetChangeTrackingStrategy(ChangeTrackingStrategy? changeTrackingStrategy, bool fromDataAnnotation)
        => CanSetChangeTrackingStrategy(
            changeTrackingStrategy, fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [DebuggerStepThrough]
    IConventionTypeBaseBuilder? IConventionTypeBaseBuilder.UsePropertyAccessMode(
        PropertyAccessMode? propertyAccessMode,
        bool fromDataAnnotation)
        => UsePropertyAccessMode(
            propertyAccessMode, fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [DebuggerStepThrough]
    bool IConventionTypeBaseBuilder.CanSetPropertyAccessMode(PropertyAccessMode? propertyAccessMode, bool fromDataAnnotation)
        => CanSetPropertyAccessMode(
            propertyAccessMode, fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [DebuggerStepThrough]
    bool IConventionTypeBaseBuilder.CanSetDiscriminator(string name, bool fromDataAnnotation)
        => CanSetDiscriminator(
            name, type: null,
            fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [DebuggerStepThrough]
    bool IConventionTypeBaseBuilder.CanSetDiscriminator(Type type, bool fromDataAnnotation)
        => CanSetDiscriminator(
            name: null, type,
            fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [DebuggerStepThrough]
    bool IConventionTypeBaseBuilder.CanSetDiscriminator(string name, Type type, bool fromDataAnnotation)
        => CanSetDiscriminator(
            name, type,
            fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [DebuggerStepThrough]
    bool IConventionTypeBaseBuilder.CanSetDiscriminator(MemberInfo memberInfo, bool fromDataAnnotation)
        => CanSetDiscriminator(
            Check.NotNull(memberInfo).GetSimpleMemberName(), memberInfo.GetMemberType(),
            fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention);
}
