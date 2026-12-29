// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Metadata.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public class InternalRelationalForeignKeyOverridesBuilder :
    AnnotatableBuilder<RelationalForeignKeyOverrides, IConventionModelBuilder>,
    IConventionRelationalForeignKeyOverridesBuilder
{
    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public InternalRelationalForeignKeyOverridesBuilder(
        RelationalForeignKeyOverrides overrides,
        IConventionModelBuilder modelBuilder)
        : base(overrides, modelBuilder)
    {
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual InternalRelationalForeignKeyOverridesBuilder? HasConstraintName(string? name, ConfigurationSource configurationSource)
    {
        if (!configurationSource.Overrides(Metadata.GetConstraintNameConfigurationSource())
            && Metadata.ConstraintName != name)
        {
            return null;
        }

        Metadata.SetConstraintName(name, configurationSource);

        return this;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual InternalRelationalForeignKeyOverridesBuilder? OnDelete(
        ReferentialAction? onDeleteAction,
        ConfigurationSource configurationSource)
    {
        if (!configurationSource.Overrides(Metadata.GetOnDeleteActionConfigurationSource())
            && Metadata.OnDeleteAction != onDeleteAction)
        {
            return null;
        }

        Metadata.SetOnDeleteAction(onDeleteAction, configurationSource);

        return this;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual InternalRelationalForeignKeyOverridesBuilder? OnUpdate(
        ReferentialAction? onUpdateAction,
        ConfigurationSource configurationSource)
    {
        if (!configurationSource.Overrides(Metadata.GetOnUpdateActionConfigurationSource())
            && Metadata.OnUpdateAction != onUpdateAction)
        {
            return null;
        }

        Metadata.SetOnUpdateAction(onUpdateAction, configurationSource);

        return this;
    }

    /// <inheritdoc />
    IConventionRelationalForeignKeyOverrides IConventionRelationalForeignKeyOverridesBuilder.Metadata
    {
        [DebuggerStepThrough]
        get => Metadata;
    }

    /// <inheritdoc />
    [DebuggerStepThrough]
    IConventionRelationalForeignKeyOverridesBuilder? IConventionRelationalForeignKeyOverridesBuilder.HasAnnotation(
        string name,
        object? value,
        bool fromDataAnnotation)
        => (IConventionRelationalForeignKeyOverridesBuilder?)base.HasAnnotation(
            name, value, fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention);

    /// <inheritdoc />
    [DebuggerStepThrough]
    IConventionRelationalForeignKeyOverridesBuilder? IConventionRelationalForeignKeyOverridesBuilder.HasNonNullAnnotation(
        string name,
        object? value,
        bool fromDataAnnotation)
        => (IConventionRelationalForeignKeyOverridesBuilder?)base.HasNonNullAnnotation(
            name, value, fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention);

    /// <inheritdoc />
    [DebuggerStepThrough]
    IConventionRelationalForeignKeyOverridesBuilder? IConventionRelationalForeignKeyOverridesBuilder.HasNoAnnotation(
        string name,
        bool fromDataAnnotation)
        => (IConventionRelationalForeignKeyOverridesBuilder?)base.HasNoAnnotation(
            name, fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention);
}
