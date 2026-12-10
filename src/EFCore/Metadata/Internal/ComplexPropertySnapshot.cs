// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Metadata.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public class ComplexPropertySnapshot
{
    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public ComplexPropertySnapshot(
        InternalComplexPropertyBuilder complexPropertyBuilder,
        PropertiesSnapshot properties,
        InternalTypeBaseBuilder? typeBaseBuilder = null)
    {
        ComplexPropertyBuilder = complexPropertyBuilder;
        ComplexTypeBuilder = ComplexProperty.ComplexType.Builder;
        Properties = properties;
        TypeBaseBuilder = typeBaseBuilder;
    }

    private InternalComplexPropertyBuilder ComplexPropertyBuilder { [DebuggerStepThrough] get; }
    private InternalComplexTypeBuilder ComplexTypeBuilder { [DebuggerStepThrough] get; }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual InternalTypeBaseBuilder? TypeBaseBuilder { [DebuggerStepThrough] get; set; }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual ComplexProperty ComplexProperty
        => ComplexPropertyBuilder.Metadata;

    private ComplexType ComplexType
        => ComplexTypeBuilder.Metadata;

    private PropertiesSnapshot Properties { [DebuggerStepThrough] get; }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual InternalComplexPropertyBuilder? Attach(InternalTypeBaseBuilder typeBaseBuilder)
    {
        var attachment = new PropertiesSnapshot.Attachment();
        var complexPropertyBuilder = AttachCore(typeBaseBuilder, attachment);
        attachment.Complete();
        return complexPropertyBuilder;
    }

    internal InternalComplexPropertyBuilder? AttachCore(
        InternalTypeBaseBuilder typeBaseBuilder,
        PropertiesSnapshot.Attachment attachment)
    {
        typeBaseBuilder = TypeBaseBuilder ?? typeBaseBuilder;
        var newProperty = typeBaseBuilder.Metadata.FindComplexProperty(ComplexProperty.Name);
        if (newProperty == ComplexProperty)
        {
            return newProperty.Builder;
        }

        InternalComplexPropertyBuilder? complexPropertyBuilder;
        var configurationSource = ComplexProperty.GetConfigurationSource();
        if (newProperty != null
            && (newProperty.GetConfigurationSource().Overrides(configurationSource)
                || (ComplexProperty.ClrType == newProperty.ClrType
                    && ComplexProperty.Name == newProperty.Name
                    && ComplexProperty.GetIdentifyingMemberInfo() == newProperty.GetIdentifyingMemberInfo())))
        {
            complexPropertyBuilder = newProperty.Builder;
            newProperty.UpdateConfigurationSource(configurationSource);
        }
        else
        {
            // Default names are derived from the declaring type, so regenerate them for the new one.
            // Also regenerate names still used by the original type, e.g. when copying an inherited complex property.
            var complexTypeName = ComplexType.Name ==
                ComplexProperty.GetDefaultComplexTypeName(ComplexProperty.DeclaringType, ComplexProperty.Name, ComplexType.ClrType)
                || typeBaseBuilder.Metadata.Model.FindComplexType(ComplexType.Name) != null
                    ? null
                    : ComplexType.Name;

            complexPropertyBuilder = ComplexProperty.IsIndexerProperty()
                ? typeBaseBuilder.ComplexIndexerProperty(
                    ComplexProperty.ClrType,
                    ComplexProperty.Name,
                    ComplexType.ClrType,
                    ComplexProperty.IsCollection,
                    configurationSource)
                : typeBaseBuilder.ComplexProperty(
                    ComplexProperty.ClrType,
                    ComplexProperty.Name,
                    ComplexProperty.GetIdentifyingMemberInfo(),
                    complexTypeName,
                    ComplexType.ClrType,
                    ComplexProperty.IsCollection,
                    configurationSource);

            if (complexPropertyBuilder is null)
            {
                return null;
            }
        }

        if (complexPropertyBuilder.Metadata.IsCollection != ComplexProperty.IsCollection)
        {
            attachment.AddRelationships(Properties, typeBaseBuilder);
            return complexPropertyBuilder;
        }

        return MergeConfiguration(complexPropertyBuilder, attachment);
    }

    private InternalComplexPropertyBuilder MergeConfiguration(
        InternalComplexPropertyBuilder complexPropertyBuilder,
        PropertiesSnapshot.Attachment attachment)
    {
        complexPropertyBuilder.MergeAnnotationsFrom(ComplexProperty);

        var oldIsNullableConfigurationSource = ComplexProperty.GetIsNullableConfigurationSource();
        if (oldIsNullableConfigurationSource.HasValue
            && oldIsNullableConfigurationSource.Value != ConfigurationSource.Convention)
        {
            complexPropertyBuilder.IsRequired(!ComplexProperty.IsNullable, oldIsNullableConfigurationSource.Value);
        }

        var oldPropertyAccessModeConfigurationSource = ComplexProperty.GetPropertyAccessModeConfigurationSource();
        if (oldPropertyAccessModeConfigurationSource.HasValue
            && oldPropertyAccessModeConfigurationSource.Value != ConfigurationSource.Convention)
        {
            complexPropertyBuilder.UsePropertyAccessMode(
                ((IReadOnlyPropertyBase)ComplexProperty).GetPropertyAccessMode(), oldPropertyAccessModeConfigurationSource.Value);
        }

        var oldFieldInfoConfigurationSource = ComplexProperty.GetFieldInfoConfigurationSource();
        if (oldFieldInfoConfigurationSource.HasValue
            && oldFieldInfoConfigurationSource.Value != ConfigurationSource.Convention
            && complexPropertyBuilder.CanSetField(ComplexProperty.FieldInfo, oldFieldInfoConfigurationSource))
        {
            complexPropertyBuilder.HasField(ComplexProperty.FieldInfo, oldFieldInfoConfigurationSource.Value);
        }

        var complexTypeBuilder = complexPropertyBuilder.Metadata.ComplexType.Builder;
        complexTypeBuilder.MergeAnnotationsFrom(ComplexType);

        foreach (var ignoredMember in ComplexType.GetIgnoredMembers())
        {
            var ignoredConfigurationSource = ComplexType.FindDeclaredIgnoredConfigurationSource(ignoredMember);
            if (ignoredConfigurationSource.HasValue
                && ignoredConfigurationSource.Value != ConfigurationSource.Convention)
            {
                complexTypeBuilder.Ignore(ignoredMember, ignoredConfigurationSource.Value);
            }
        }

        if (ComplexType.GetChangeTrackingStrategyConfigurationSource() is not (null or ConfigurationSource.Convention))
        {
            complexTypeBuilder.Metadata.SetChangeTrackingStrategy(
                ComplexType.GetChangeTrackingStrategy(), ComplexType.GetChangeTrackingStrategyConfigurationSource()!.Value);
        }

        attachment.Add(Properties, complexTypeBuilder);
        Properties.AttachCore(complexTypeBuilder, attachment);

        if (ComplexType.GetConstructorBindingConfigurationSource() is not (null or ConfigurationSource.Convention))
        {
            complexTypeBuilder.Metadata.SetConstructorBinding(
                Create(ComplexType.ConstructorBinding, complexTypeBuilder.Metadata),
                ComplexType.GetConstructorBindingConfigurationSource()!.Value);
        }

        if (ComplexType.GetServiceOnlyConstructorBindingConfigurationSource() is not (null or ConfigurationSource.Convention))
        {
            complexTypeBuilder.Metadata.SetServiceOnlyConstructorBinding(
                Create(ComplexType.ServiceOnlyConstructorBinding, complexTypeBuilder.Metadata),
                ComplexType.GetServiceOnlyConstructorBindingConfigurationSource()!.Value);
        }

        return complexPropertyBuilder;
    }

    private static InstantiationBinding? Create(InstantiationBinding? instantiationBinding, ComplexType complexType)
        => instantiationBinding?.With(
            instantiationBinding.ParameterBindings.Select(binding => Create(binding, complexType)).ToList());

    private static ParameterBinding Create(ParameterBinding parameterBinding, ComplexType complexType)
        => parameterBinding.With(
            parameterBinding.ConsumedProperties.Select(property =>
                (IPropertyBase?)complexType.FindProperty(property.Name)
                ?? complexType.FindComplexProperty(property.Name)!).ToArray());
}
