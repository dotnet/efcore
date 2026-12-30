// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Metadata.Internal;

namespace Microsoft.EntityFrameworkCore.Metadata.Conventions;

/// <summary>
///     A convention that configures the elements of a primitive collection to use the value converter configured by
///     <see cref="ModelConfigurationBuilder.Properties(Type)" /> for their type if the collection can't be mapped without it.
/// </summary>
/// <remarks>
///     Elements of a type that can be mapped without the converter, such as an enum, are not changed by this convention.
///     See <see href="https://aka.ms/efcore-docs-conventions">Model building conventions</see> for more information and examples.
/// </remarks>
public class ElementConversionConvention : IPropertyAddedConvention
{
    /// <summary>
    ///     Creates a new instance of <see cref="ElementConversionConvention" />.
    /// </summary>
    /// <param name="dependencies">Parameter object containing dependencies for this convention.</param>
    public ElementConversionConvention(ProviderConventionSetBuilderDependencies dependencies)
        => Dependencies = dependencies;

    /// <summary>
    ///     Dependencies for this service.
    /// </summary>
    protected virtual ProviderConventionSetBuilderDependencies Dependencies { get; }

    /// <inheritdoc />
    public virtual void ProcessPropertyAdded(
        IConventionPropertyBuilder propertyBuilder,
        IConventionContext<IConventionPropertyBuilder> context)
    {
        var property = propertyBuilder.Metadata;
        var elementType = property.GetElementType();
        if (elementType == null
            || elementType.GetProviderClrTypeConfigurationSource() != null)
        {
            return;
        }

        var model = (Model)property.DeclaringType.Model;
        var configuration = model.Configuration?.FindElementConfiguration(
            property.ClrType, elementType.ClrType, Dependencies.TypeMappingSource, model);
        if (configuration != null)
        {
            elementType.Builder.HasConverter(configuration.GetValueConverterType())
                ?.HasValueComparer(configuration.GetValueComparerType());
        }
    }
}
