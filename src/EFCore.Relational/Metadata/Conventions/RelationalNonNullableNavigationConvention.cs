// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Metadata.Internal;

#pragma warning disable EF1001 // Internal EF Core API usage.

namespace Microsoft.EntityFrameworkCore.Metadata.Conventions;

/// <summary>
///     A convention that configures owned collection navigations mapped to a JSON column as nullable when the
///     navigation is annotated as nullable, so that <see langword="null" /> and an empty collection are different values.
/// </summary>
/// <remarks>
///     See <see href="https://aka.ms/efcore-docs-conventions">Model building conventions</see> for more information and examples.
/// </remarks>
public class RelationalNonNullableNavigationConvention(ProviderConventionSetBuilderDependencies dependencies)
    : NonNullableNavigationConvention(dependencies),
        INavigationFieldChangedConvention,
        IForeignKeyOwnershipChangedConvention,
        IForeignKeyRemovedConvention,
        IEntityTypeAnnotationChangedConvention
{
    // TODO: React to access mode changes when a convention interface is added (#28883).

    /// <inheritdoc />
    public virtual void ProcessNavigationFieldChanged(
        IConventionNavigationBuilder navigationBuilder,
        FieldInfo? newFieldInfo,
        FieldInfo? oldFieldInfo,
        IConventionContext<FieldInfo> context)
    {
        ProcessNavigation(navigationBuilder);
        context.StopProcessingIfChanged(navigationBuilder.Metadata.FieldInfo);
    }

    /// <inheritdoc />
    public virtual void ProcessForeignKeyOwnershipChanged(
        IConventionForeignKeyBuilder relationshipBuilder,
        IConventionContext<bool?> context)
    {
        if (relationshipBuilder.Metadata.PrincipalToDependent is { } navigation)
        {
            ProcessNavigation(navigation.Builder);
        }

        ProcessOwnedTypes(relationshipBuilder.Metadata.DeclaringEntityType);
    }

    /// <inheritdoc />
    public override void ProcessForeignKeyPrincipalEndChanged(
        IConventionForeignKeyBuilder relationshipBuilder,
        IConventionContext<IConventionForeignKeyBuilder> context)
    {
        base.ProcessForeignKeyPrincipalEndChanged(relationshipBuilder, context);
        if (relationshipBuilder.Metadata.IsInModel)
        {
            ProcessOwnedTypes(relationshipBuilder.Metadata.DeclaringEntityType);
        }
    }

    /// <inheritdoc />
    public virtual void ProcessForeignKeyRemoved(
        IConventionEntityTypeBuilder entityTypeBuilder,
        IConventionForeignKey foreignKey,
        IConventionContext<IConventionForeignKey> context)
    {
        if (foreignKey.IsOwnership)
        {
            ProcessOwnedTypes(entityTypeBuilder.Metadata);
        }
    }

    /// <inheritdoc />
    public virtual void ProcessEntityTypeAnnotationChanged(
        IConventionEntityTypeBuilder entityTypeBuilder,
        string name,
        IConventionAnnotation? annotation,
        IConventionAnnotation? oldAnnotation,
        IConventionContext<IConventionAnnotation> context)
    {
        if (name == RelationalAnnotationNames.ContainerColumnName)
        {
            ProcessEntityType(entityTypeBuilder.Metadata);
        }
    }

    /// <inheritdoc />
    protected override void ProcessNavigation(IConventionNavigationBuilder navigationBuilder)
    {
        var navigation = navigationBuilder.Metadata;
        if (!navigation.IsCollection
            || !navigation.ForeignKey.IsOwnership)
        {
            base.ProcessNavigation(navigationBuilder);
            return;
        }

        var nullable = navigation.TargetEntityType.IsMappedToJson()
            && navigation.GetIdentifyingMemberInfo() is { } memberInfo
            && TryGetNullabilityInfo(navigationBuilder.ModelBuilder, memberInfo, out var nullabilityInfo)
            && nullabilityInfo.ReadState == NullabilityState.Nullable
            && ((IPropertyBase)navigation).HasMaterializationSetter();

        navigation.ForeignKey.Builder.IsRequiredDependent(nullable ? false : null);
    }

    private void ProcessEntityType(IConventionEntityType entityType)
    {
        if (entityType.FindOwnership()?.PrincipalToDependent is { } navigation)
        {
            ProcessNavigation(navigation.Builder);
        }

        ProcessOwnedTypes(entityType);
    }

    private void ProcessOwnedTypes(IConventionEntityType ownerType)
    {
        foreach (var foreignKey in ownerType.GetDeclaredReferencingForeignKeys())
        {
            if (foreignKey.IsOwnership)
            {
                ProcessEntityType(foreignKey.DeclaringEntityType);
            }
        }
    }
}
