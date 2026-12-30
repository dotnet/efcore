// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Dynamic;
using Microsoft.EntityFrameworkCore.Storage.Json;

namespace Microsoft.EntityFrameworkCore.Metadata.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public class ModelConfiguration
{
    private readonly Dictionary<Type, PropertyConfiguration> _properties = [];
    private readonly Dictionary<Type, PropertyConfiguration> _typeMappings = [];
    private readonly Dictionary<Type, ComplexPropertyConfiguration> _complexProperties = [];
    private readonly HashSet<Type> _ignoredTypes = [];
    private readonly Dictionary<Type, TypeConfigurationType?> _configurationTypes = [];

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual bool IsEmpty()
        => _properties.Count == 0
            && _ignoredTypes.Count == 0
            && _typeMappings.Count == 0
            && _complexProperties.Count == 0;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual ModelConfiguration Validate()
    {
        Type? configuredType = null;
        var stringType = GetConfigurationType(typeof(string), null, ref configuredType);
        if (stringType is not null
            and not TypeConfigurationType.Property)
        {
            throw new InvalidOperationException(
                CoreStrings.UnconfigurableType(
                    typeof(string).DisplayName(fullName: false),
                    stringType,
                    TypeConfigurationType.Property,
                    configuredType!.DisplayName(fullName: false)));
        }

        configuredType = null;
        var intType = GetConfigurationType(typeof(int?), null, ref configuredType);
        if (intType is not null
            and not TypeConfigurationType.Property)
        {
            throw new InvalidOperationException(
                CoreStrings.UnconfigurableType(
                    typeof(int?).DisplayName(fullName: false),
                    intType,
                    TypeConfigurationType.Property,
                    configuredType!.DisplayName(fullName: false)));
        }

        configuredType = null;
        var propertyBagType = GetConfigurationType(Model.DefaultPropertyBagType, null, ref configuredType);
        return propertyBagType != null
            && !propertyBagType.Value.IsEntityType()
                ? throw new InvalidOperationException(
                    CoreStrings.UnconfigurableType(
                        Model.DefaultPropertyBagType.DisplayName(fullName: false),
                        propertyBagType,
                        TypeConfigurationType.SharedTypeEntityType,
                        configuredType!.DisplayName(fullName: false)))
                : this;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual TypeConfigurationType? GetConfigurationType(
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] Type type)
    {
        Type? configuredType = null;
        return GetConfigurationType(type, null, ref configuredType);
    }

    private TypeConfigurationType? GetConfigurationType(
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] Type type,
        TypeConfigurationType? previousConfiguration,
        ref Type? previousType,
        bool getBaseTypes = true)
    {
        if (_configurationTypes.TryGetValue(type, out var configurationType))
        {
            if (configurationType.HasValue)
            {
                EnsureCompatible(configurationType.Value, type, previousConfiguration, previousType);
                previousType = type;
            }

            return configurationType ?? previousConfiguration;
        }

        Type? configuredType = null;

        if (type.IsNullableValueType())
        {
            configurationType = GetConfigurationType(
                Nullable.GetUnderlyingType(type)!, configurationType, ref configuredType, getBaseTypes: false);
        }

        if (type.IsConstructedGenericType)
        {
            configurationType = GetConfigurationType(
                type.GetGenericTypeDefinition(), configurationType, ref configuredType, getBaseTypes: false);
        }

        if (getBaseTypes)
        {
            if (type.BaseType != null)
            {
                configurationType = GetConfigurationType(
                    type.BaseType, configurationType, ref configuredType);
            }

            foreach (var @interface in type.GetDeclaredInterfaces())
            {
                configurationType = GetConfigurationType(
                    @interface, configurationType, ref configuredType, getBaseTypes: false);
            }
        }

        if (_ignoredTypes.Contains(type))
        {
            EnsureCompatible(TypeConfigurationType.Ignored, type, configurationType, configuredType);
            configurationType = TypeConfigurationType.Ignored;
            configuredType = type;
        }
        else if (_properties.ContainsKey(type))
        {
            EnsureCompatible(TypeConfigurationType.Property, type, configurationType, configuredType);
            configurationType = TypeConfigurationType.Property;
            configuredType = type;
        }
        else if (_complexProperties.ContainsKey(type))
        {
            EnsureCompatible(TypeConfigurationType.ComplexType, type, configurationType, configuredType);
            configurationType = TypeConfigurationType.ComplexType;
            configuredType = type;
        }

        if (configurationType.HasValue)
        {
            EnsureCompatible(configurationType.Value, configuredType!, previousConfiguration, previousType);
            previousType = configuredType;
        }

        _configurationTypes[type] = configurationType;
        return configurationType ?? previousConfiguration;
    }

    private static void EnsureCompatible(
        TypeConfigurationType configurationType,
        Type type,
        TypeConfigurationType? previousConfiguration,
        Type? previousType)
    {
        if (previousConfiguration != null
            && previousConfiguration.Value != configurationType)
        {
            throw new InvalidOperationException(
                CoreStrings.TypeConfigurationConflict(
                    type.DisplayName(fullName: false), configurationType,
                    previousType?.DisplayName(fullName: false), previousConfiguration.Value));
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual IEnumerable<ITypeMappingConfiguration> GetTypeMappingConfigurations()
        => _typeMappings.Values;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual ITypeMappingConfiguration? FindTypeMappingConfiguration(Type scalarType)
        => _typeMappings.Count == 0
            ? null
            : _typeMappings.GetValueOrDefault(scalarType);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual void ConfigureProperty(IMutableProperty property)
    {
        var types = property.ClrType.GetBaseTypesAndInterfacesInclusive();
        for (var i = types.Count - 1; i >= 0; i--)
        {
            var type = types[i];

            if (_properties.TryGetValue(type, out var configuration))
            {
                configuration.Apply(property);
            }
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual void ConfigureComplexProperty(IMutableComplexProperty property)
    {
        var types = property.ClrType.GetBaseTypesAndInterfacesInclusive();
        for (var i = types.Count - 1; i >= 0; i--)
        {
            var type = types[i];

            if (_complexProperties.TryGetValue(type, out var configuration))
            {
                configuration.Apply(property);
            }
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual PropertyConfiguration GetOrAddProperty(Type type)
    {
        var property = FindProperty(type);
        if (property == null)
        {
            RemoveIgnored(type);

            property = new PropertyConfiguration(type);
            _properties.Add(type, property);
        }

        return property;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual PropertyConfiguration? FindProperty(Type type)
        => _properties.GetValueOrDefault(type);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    /// <remarks>
    ///     Gets the property configuration with the value converter to use for the elements of the given primitive collection type.
    ///     Returns <see langword="null" /> if the collection can be mapped without it, so that the way it's stored doesn't change.
    /// </remarks>
    public virtual PropertyConfiguration? FindElementConfiguration(
        Type collectionType,
        Type elementType,
        ITypeMappingSource typeMappingSource,
        IModel model)
    {
        var configuration = FindProperty(elementType);
        if (configuration?.GetValueConverterType() == null)
        {
            configuration = FindProperty(elementType.UnwrapNullableType());
        }

        if (configuration?.GetValueConverterType() == null)
        {
            return null;
        }

        var elementMapping = typeMappingSource.FindMapping(elementType, model);
        var inferredElementMapping = typeMappingSource.FindMapping(collectionType, model)?.ElementTypeMapping;

        return (elementMapping?.JsonValueReaderWriter == null || HasReaderWriterForOtherType(elementMapping))
            && (inferredElementMapping == null || HasReaderWriterForOtherType(inferredElementMapping))
                ? configuration
                : null;

        // A default JSON reader/writer for the provider type of the converter can't be used without the converter.
        bool HasReaderWriterForOtherType(CoreTypeMapping mapping)
            => mapping.JsonValueReaderWriter?.ValueType.UnwrapNullableType().IsAssignableFrom(elementType.UnwrapNullableType()) == false;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    /// <remarks>
    ///     Gets the mapping for the elements of the given primitive collection type that uses the value converter found by
    ///     <see cref="FindElementConfiguration" /> and the JSON reader/writer configured by
    ///     <see cref="ModelConfigurationBuilder.DefaultTypeMapping(Type)" />, or <see langword="null" /> if there is no such converter.
    /// </remarks>
    public virtual CoreTypeMapping? FindElementMapping(
        Type collectionType,
        ITypeMappingSource typeMappingSource,
        IModel model)
    {
        if (collectionType.TryGetElementType(typeof(IEnumerable<>)) is not { } elementType
            || FindElementConfiguration(collectionType, elementType, typeMappingSource, model)?.GetValueConverter() is not { } converter)
        {
            return null;
        }

        // The collection type can also be mapped as a single value, for example by a custom IValueConverterSelector.
        if (typeMappingSource.FindMapping(collectionType) is { ElementTypeMapping: null })
        {
            return null;
        }

        // The defaults configured for the provider type aren't used, as for the elements of a discovered collection.
        var mapping = typeMappingSource.FindMapping(converter.ProviderClrType);
        var readerWriter = JsonValueReaderWriter.CreateFromType(
            model.FindTypeMappingConfiguration(elementType.UnwrapNullableType())?.GetJsonValueReaderWriterType());

        // The reader/writer can be for either the model type or the provider type of the converter.
        return readerWriter?.ValueType.UnwrapNullableType().IsAssignableFrom(converter.ProviderClrType.UnwrapNullableType()) == true
            ? mapping?.WithJsonValueReaderWriter(readerWriter).WithComposedConverter(converter)
            : mapping?.WithComposedConverter(converter, jsonValueReaderWriter: readerWriter);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual bool RemoveProperty(Type type)
        => _properties.Remove(type);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual PropertyConfiguration GetOrAddTypeMapping(Type type)
    {
        var typeMappingConfiguration = FindTypeMapping(type);
        if (typeMappingConfiguration == null)
        {
            if (type == typeof(object)
                || type == typeof(ExpandoObject)
                || type == typeof(SortedDictionary<string, object>)
                || type == typeof(Dictionary<string, object>)
                || type.IsNullableValueType()
                || !type.IsInstantiable())
            {
                throw new InvalidOperationException(
                    CoreStrings.UnconfigurableTypeMapping(type.DisplayName(fullName: false)));
            }

            typeMappingConfiguration = new PropertyConfiguration(type);
            _typeMappings.Add(type, typeMappingConfiguration);
        }

        return typeMappingConfiguration;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual PropertyConfiguration? FindTypeMapping(Type type)
        => _typeMappings.GetValueOrDefault(type);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual ComplexPropertyConfiguration GetOrAddComplexProperty(Type type)
    {
        var property = FindComplexProperty(type);
        if (property == null)
        {
            RemoveIgnored(type);

            property = new ComplexPropertyConfiguration(type);
            _complexProperties.Add(type, property);
        }

        return property;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual ComplexPropertyConfiguration? FindComplexProperty(Type type)
        => _complexProperties.GetValueOrDefault(type);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual bool RemoveComplexProperty(Type type)
        => _complexProperties.Remove(type);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual void AddIgnored(Type type)
    {
        RemoveProperty(type);
        RemoveComplexProperty(type);
        _ignoredTypes.Add(type);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual bool IsIgnored(Type type)
        => _ignoredTypes.Contains(type);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual bool RemoveIgnored(Type type)
        => _ignoredTypes.Remove(type);
}
