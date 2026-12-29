// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Metadata;

/// <summary>
///     Represents foreign key facet overrides for a particular table.
/// </summary>
/// <remarks>
///     See <see href="https://aka.ms/efcore-docs-modeling">Modeling entity types and relationships</see> for more information and examples.
/// </remarks>
public interface IConventionRelationalForeignKeyOverrides : IReadOnlyRelationalForeignKeyOverrides, IConventionAnnotatable
{
    /// <summary>
    ///     Gets the foreign key that the overrides are for.
    /// </summary>
    new IConventionForeignKey ForeignKey { get; }

    /// <summary>
    ///     Gets the builder that can be used to configure these overrides.
    /// </summary>
    /// <exception cref="InvalidOperationException">If the overrides have been removed from the model.</exception>
    new IConventionRelationalForeignKeyOverridesBuilder Builder { get; }

    /// <summary>
    ///     Returns the configuration source for these overrides.
    /// </summary>
    /// <returns>The configuration source.</returns>
    ConfigurationSource GetConfigurationSource();

    /// <summary>
    ///     Sets the foreign key constraint name used for the specified table.
    /// </summary>
    /// <param name="name">The value to set, or <see langword="null" /> to remove the override.</param>
    /// <param name="fromDataAnnotation">Indicates whether the configuration was specified using a data annotation.</param>
    /// <returns>The configured value.</returns>
    string? SetConstraintName(string? name, bool fromDataAnnotation = false);

    /// <summary>
    ///     Returns the configuration source for <see cref="IReadOnlyRelationalForeignKeyOverrides.ConstraintName" />.
    /// </summary>
    /// <returns>The configuration source for <see cref="IReadOnlyRelationalForeignKeyOverrides.ConstraintName" />.</returns>
    ConfigurationSource? GetConstraintNameConfigurationSource();

    /// <summary>
    ///     Sets the action performed when the referenced row is deleted for the specified table.
    /// </summary>
    /// <param name="onDeleteAction">The value to set, or <see langword="null" /> to remove the override.</param>
    /// <param name="fromDataAnnotation">Indicates whether the configuration was specified using a data annotation.</param>
    /// <returns>The configured value.</returns>
    ReferentialAction? SetOnDeleteAction(ReferentialAction? onDeleteAction, bool fromDataAnnotation = false);

    /// <summary>
    ///     Returns the configuration source for <see cref="IReadOnlyRelationalForeignKeyOverrides.OnDeleteAction" />.
    /// </summary>
    /// <returns>The configuration source for <see cref="IReadOnlyRelationalForeignKeyOverrides.OnDeleteAction" />.</returns>
    ConfigurationSource? GetOnDeleteActionConfigurationSource();

    /// <summary>
    ///     Sets the action performed when the referenced key is updated for the specified table.
    /// </summary>
    /// <param name="onUpdateAction">The value to set, or <see langword="null" /> to remove the override.</param>
    /// <param name="fromDataAnnotation">Indicates whether the configuration was specified using a data annotation.</param>
    /// <returns>The configured value.</returns>
    ReferentialAction? SetOnUpdateAction(ReferentialAction? onUpdateAction, bool fromDataAnnotation = false);

    /// <summary>
    ///     Returns the configuration source for <see cref="IReadOnlyRelationalForeignKeyOverrides.OnUpdateAction" />.
    /// </summary>
    /// <returns>The configuration source for <see cref="IReadOnlyRelationalForeignKeyOverrides.OnUpdateAction" />.</returns>
    ConfigurationSource? GetOnUpdateActionConfigurationSource();
}
