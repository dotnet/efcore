// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Metadata;

/// <summary>
///     Represents foreign key facet overrides for a particular table.
/// </summary>
/// <remarks>
///     See <see href="https://aka.ms/efcore-docs-modeling">Modeling entity types and relationships</see> for more information and examples.
/// </remarks>
public interface IMutableRelationalForeignKeyOverrides : IReadOnlyRelationalForeignKeyOverrides, IMutableAnnotatable
{
    /// <summary>
    ///     Gets the foreign key that the overrides are for.
    /// </summary>
    new IMutableForeignKey ForeignKey { get; }

    /// <summary>
    ///     Gets or sets the foreign key constraint name used for the specified table.
    ///     Setting <see langword="null" /> removes the override.
    /// </summary>
    new string? ConstraintName { get; set; }

    /// <summary>
    ///     Gets or sets the action performed on the rows of the specified table when the referenced row is deleted.
    ///     Setting <see langword="null" /> removes the override.
    /// </summary>
    new ReferentialAction? OnDeleteAction { get; set; }

    /// <summary>
    ///     Gets or sets the action performed on the rows of the specified table when the referenced key is updated.
    ///     Setting <see langword="null" /> removes the override.
    /// </summary>
    new ReferentialAction? OnUpdateAction { get; set; }
}
