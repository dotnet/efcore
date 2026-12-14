// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore.Metadata.Internal;

namespace Microsoft.EntityFrameworkCore.Metadata.Conventions;

/// <summary>
///     A convention that configures the principal side of the relationship as required if the
///     <see cref="RequiredAttribute" /> is applied on the navigation property to the principal entity type, and configures an owned
///     collection navigation with the <see cref="RequiredAttribute" /> as required, see <see cref="IReadOnlyForeignKey.IsRequiredDependent" />.
/// </summary>
/// <remarks>
///     See <see href="https://aka.ms/efcore-docs-conventions">Model building conventions</see> for more information and examples.
/// </remarks>
public class RequiredNavigationAttributeConvention :
    NavigationAttributeConventionBase<RequiredAttribute>,
    INavigationAddedConvention,
    INavigationFieldChangedConvention,
    ISkipNavigationAddedConvention,
    IForeignKeyPrincipalEndChangedConvention,
    IForeignKeyOwnershipChangedConvention,
    IModelFinalizedConvention
{
    /// <summary>
    ///     Creates a new instance of <see cref="RequiredNavigationAttributeConvention" />.
    /// </summary>
    /// <param name="dependencies">Parameter object containing dependencies for this convention.</param>
    public RequiredNavigationAttributeConvention(ProviderConventionSetBuilderDependencies dependencies)
        : base(dependencies)
    {
    }

    /// <inheritdoc />
    public override void ProcessNavigationAdded(
        IConventionNavigationBuilder navigationBuilder,
        RequiredAttribute attribute,
        IConventionContext<IConventionNavigationBuilder> context)
    {
        ProcessNavigation(navigationBuilder);
        context.StopProcessingIfChanged(navigationBuilder.Metadata.Builder);
    }

    /// <inheritdoc />
    public override void ProcessNavigationFieldChanged(
        IConventionNavigationBuilder navigationBuilder,
        RequiredAttribute attribute,
        IConventionContext<FieldInfo> context)
        => ProcessNavigation(navigationBuilder);

    /// <inheritdoc />
    public override void ProcessForeignKeyPrincipalEndChanged(
        IConventionForeignKeyBuilder relationshipBuilder,
        IEnumerable<RequiredAttribute>? dependentToPrincipalAttributes,
        IEnumerable<RequiredAttribute>? principalToDependentAttributes,
        IConventionContext<IConventionForeignKeyBuilder> context)
    {
        var fk = relationshipBuilder.Metadata;
        if (dependentToPrincipalAttributes != null
            && dependentToPrincipalAttributes.Any())
        {
            ProcessNavigation(fk.DependentToPrincipal!.Builder);
        }

        if (fk.PrincipalToDependent is { IsCollection: false } principalToDependent
            && principalToDependentAttributes?.Any() == true)
        {
            ProcessNavigation(principalToDependent.Builder);
        }

        context.StopProcessingIfChanged(relationshipBuilder.Metadata.Builder);
    }

    /// <inheritdoc />
    public virtual void ProcessForeignKeyOwnershipChanged(
        IConventionForeignKeyBuilder relationshipBuilder,
        IConventionContext<bool?> context)
    {
        if (relationshipBuilder.Metadata.PrincipalToDependent is { IsCollection: true } navigation
            && GetAttributes<RequiredAttribute>(navigation.DeclaringEntityType, navigation).Any())
        {
            ProcessNavigation(navigation.Builder);
        }
    }

    private void ProcessNavigation(IConventionNavigationBuilder navigationBuilder)
    {
        var navigation = navigationBuilder.Metadata;
        var foreignKey = navigation.ForeignKey;
        if (navigation.IsCollection)
        {
            if (foreignKey.IsOwnership)
            {
                foreignKey.Builder.IsRequiredDependent(true, fromDataAnnotation: true);
            }
            return;
        }

        if (navigation.IsOnDependent)
        {
            foreignKey.Builder.IsRequired(true, fromDataAnnotation: true);
        }
        else
        {
            foreignKey.Builder.IsRequiredDependent(true, fromDataAnnotation: true);
        }
    }

    /// <inheritdoc />
    public virtual IModel ProcessModelFinalized(IModel model)
    {
        foreach (var entityType in model.GetEntityTypes())
        {
            foreach (var navigation in entityType.GetDeclaredNavigations())
            {
                if (navigation.IsCollection
                    && !navigation.ForeignKey.IsOwnership
                    && navigation.GetIdentifyingMemberInfo() is { } memberInfo
                    && Attribute.IsDefined(memberInfo, typeof(RequiredAttribute), inherit: true))
                {
                    Dependencies.Logger.RequiredAttributeOnCollection(navigation);
                }
            }
        }

        return model;
    }

    /// <inheritdoc />
    public override void ProcessSkipNavigationAdded(
        IConventionSkipNavigationBuilder skipNavigationBuilder,
        RequiredAttribute attribute,
        IConventionContext<IConventionSkipNavigationBuilder> context)
        => Dependencies.Logger.RequiredAttributeOnSkipNavigation(skipNavigationBuilder.Metadata);
}
