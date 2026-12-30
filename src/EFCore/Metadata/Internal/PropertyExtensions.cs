// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Storage.Json;

namespace Microsoft.EntityFrameworkCore.Metadata.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public static class PropertyExtensions
{
    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static bool ForAdd(this ValueGenerated valueGenerated)
        => (valueGenerated & ValueGenerated.OnAdd) != 0;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static bool ForUpdate(this ValueGenerated valueGenerated)
        => (valueGenerated & ValueGenerated.OnUpdate) != 0;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    /// <remarks>
    ///     Gets the conversion to use for the elements of a primitive collection: the one configured on the element type or, if there is
    ///     none, the one configured by <see cref="ModelConfigurationBuilder.DefaultTypeMapping(Type)" /> for its CLR type.
    ///     The default isn't used if the JSON reader/writer handles the CLR type itself, unless the conversion keeps the type, as the
    ///     reader/writer can't handle the converted values.
    /// </remarks>
    public static (ValueConverter? Converter, Type? ProviderClrType) GetConversion(this IElementType elementType)
    {
        var converter = elementType.GetValueConverter();
        var providerClrType = elementType.GetProviderClrType();
        if (converter != null
            || providerClrType != null)
        {
            return (converter, providerClrType);
        }

        var clrType = elementType.ClrType.UnwrapNullableType();
        var defaultConfiguration = elementType.CollectionProperty.DeclaringType.Model.FindTypeMappingConfiguration(clrType);
        converter = defaultConfiguration?.GetValueConverter();
        providerClrType = defaultConfiguration?.GetProviderClrType()?.UnwrapNullableType();

        return elementType.GetConfiguredJsonValueReaderWriter()?.ValueType.UnwrapNullableType().IsAssignableFrom(clrType) == true
            && (converter?.ProviderClrType.UnwrapNullableType() ?? providerClrType) != clrType
                ? (null, null)
                : (converter, providerClrType);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    /// <remarks>
    ///     Gets the JSON reader/writer configured on the element type or, if there is none, the one configured by
    ///     <see cref="ModelConfigurationBuilder.DefaultTypeMapping(Type)" /> for its CLR type. Unlike
    ///     <see cref="IReadOnlyElementType.GetJsonValueReaderWriter" />, this never resolves or uses the type mapping.
    /// </remarks>
    public static JsonValueReaderWriter? GetConfiguredJsonValueReaderWriter(this IElementType elementType)
        => elementType switch
            {
                RuntimeElementType runtimeElementType => runtimeElementType.ConfiguredJsonValueReaderWriter,
                _ when elementType[CoreAnnotationNames.JsonValueReaderWriterType] != null => elementType.GetJsonValueReaderWriter(),
                _ => null
            }
            ?? JsonValueReaderWriter.CreateFromType(
                elementType.CollectionProperty.DeclaringType.Model
                    .FindTypeMappingConfiguration(elementType.ClrType.UnwrapNullableType())?.GetJsonValueReaderWriterType());

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    /// <remarks>
    ///     Gets the mapping to use for the elements of a primitive collection that was configured as a regular property, so has no
    ///     <see cref="IElementType" />, and can't be mapped without the value converter configured by
    ///     <see cref="ModelConfigurationBuilder.Properties(Type)" /> for its elements. Returns <see langword="null" /> otherwise.
    /// </remarks>
    public static CoreTypeMapping? FindConfiguredElementMapping(this IProperty property, ITypeMappingSource typeMappingSource)
        => property.GetElementType() == null
            && property.GetValueConverter() == null
            && property.GetProviderClrType() == null
            && property.DeclaringType.Model is Model { Configuration: { } configuration } model
                ? configuration.FindElementMapping(property.ClrType, typeMappingSource, model)
                : null;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static IReadOnlyProperty? FindFirstDifferentPrincipal(this IReadOnlyProperty property)
    {
        var principal = property.FindFirstPrincipal();

        return principal != property ? principal : null;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static IProperty? FindGenerationProperty(this IProperty property)
    {
        var traversalList = new List<IProperty> { property };

        var index = 0;
        while (index < traversalList.Count)
        {
            var currentProperty = traversalList[index];

            if (currentProperty.RequiresValueGenerator())
            {
                return currentProperty;
            }

            foreach (var foreignKey in currentProperty.GetContainingForeignKeys())
            {
                for (var propertyIndex = 0; propertyIndex < foreignKey.Properties.Count; propertyIndex++)
                {
                    if (currentProperty == foreignKey.Properties[propertyIndex])
                    {
                        var nextProperty = foreignKey.PrincipalKey.Properties[propertyIndex];
                        if (!traversalList.Contains(nextProperty))
                        {
                            traversalList.Add(nextProperty);
                        }
                    }
                }
            }

            index++;
        }

        return null;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static bool RequiresValueGenerator(this IReadOnlyProperty property)
        => (property.ValueGenerated.ForAdd()
                && property.IsKey()
                && (!property.IsForeignKey()
                    || property.IsForeignKeyToSelf()
                    || property.GetContainingForeignKeys().All(fk => fk.Properties.Any(p => p != property && p.IsNullable))))
            || property.GetValueGeneratorFactory() != null;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static bool IsForeignKeyToSelf(this IReadOnlyProperty property)
    {
        Check.DebugAssert(property.IsKey(), "Only call this method for properties known to be part of a key.");

        foreach (var foreignKey in property.GetContainingForeignKeys())
        {
            var propertyIndex = foreignKey.Properties.IndexOf(property);
            if (propertyIndex == foreignKey.PrincipalKey.Properties.IndexOf(property))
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
    public static bool IsKey(this Property property)
        => property.Keys != null;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static bool MayBeStoreGenerated(this IProperty property)
    {
        if (property.ValueGenerated != ValueGenerated.Never
            || property.IsForeignKey())
        {
            return true;
        }

        if (property.IsKey())
        {
            var generationProperty = property.FindGenerationProperty();
            return (generationProperty != null)
                && (generationProperty.ValueGenerated != ValueGenerated.Never);
        }

        return false;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static bool RequiresOriginalValue(this IReadOnlyProperty property)
        => property.DeclaringType.GetChangeTrackingStrategy() != ChangeTrackingStrategy.ChangingAndChangedNotifications
            || property.IsConcurrencyToken
            || property.IsKey()
            || property.IsForeignKey()
            || property.IsUniqueIndex();

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static bool RequiresOriginalValue(this IReadOnlyComplexProperty property)
        => property.ComplexType.ContainingEntityType.GetChangeTrackingStrategy() != ChangeTrackingStrategy.ChangingAndChangedNotifications;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static object? ConvertToProviderValue(this IProperty property, object? value, DbContext? context = null)
    {
        var typeMapping = property.GetTypeMapping();
        value = value?.GetType().IsInteger() == true && typeMapping.ClrType.UnwrapNullableType().IsEnum
            ? Enum.ToObject(typeMapping.ClrType.UnwrapNullableType(), value)
            : value;

        var converter = typeMapping.Converter;
        if (converter != null)
        {
            value = converter.ConvertToProvider(value, context);
        }

        return value;
    }
}
