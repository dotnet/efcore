// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Text;

namespace Microsoft.EntityFrameworkCore.Metadata;

/// <summary>
///     Represents foreign key facet overrides for a particular table.
/// </summary>
/// <remarks>
///     See <see href="https://aka.ms/efcore-docs-modeling">Modeling entity types and relationships</see> for more information and examples.
/// </remarks>
public interface IReadOnlyRelationalForeignKeyOverrides : IReadOnlyAnnotatable
{
    /// <summary>
    ///     Gets the foreign key that the overrides are for.
    /// </summary>
    IReadOnlyForeignKey ForeignKey { get; }

    /// <summary>
    ///     Gets the id of the table that these overrides are for.
    /// </summary>
    StoreObjectIdentifier StoreObject { get; }

    /// <summary>
    ///     Gets the foreign key constraint name used for the specified table,
    ///     or <see langword="null" /> if it isn't overridden.
    /// </summary>
    string? ConstraintName { get; }

    /// <summary>
    ///     Gets the action performed on the rows of the specified table when the referenced row is deleted,
    ///     or <see langword="null" /> if it isn't overridden.
    /// </summary>
    ReferentialAction? OnDeleteAction { get; }

    /// <summary>
    ///     Gets the action performed on the rows of the specified table when the referenced key is updated,
    ///     or <see langword="null" /> if it isn't overridden.
    /// </summary>
    ReferentialAction? OnUpdateAction { get; }

    /// <summary>
    ///     <para>
    ///         Creates a human-readable representation of the given metadata.
    ///     </para>
    ///     <para>
    ///         Warning: Do not rely on the format of the returned string.
    ///         It is designed for debugging only and may change arbitrarily between releases.
    ///     </para>
    /// </summary>
    /// <param name="options">Options for generating the string.</param>
    /// <param name="indent">The number of indent spaces to use before each new line.</param>
    /// <returns>A human-readable representation.</returns>
    string ToDebugString(MetadataDebugStringOptions options = MetadataDebugStringOptions.ShortDefault, int indent = 0)
    {
        var builder = new StringBuilder();
        var indentString = new string(' ', indent);

        builder
            .Append(indentString)
            .Append("Override: ")
            .Append(StoreObject.DisplayName());

        if (ConstraintName != null)
        {
            builder.Append(" ConstraintName: ")
                .Append(ConstraintName);
        }

        if (OnDeleteAction != null)
        {
            builder.Append(" OnDelete: ")
                .Append(OnDeleteAction);
        }

        // The update action isn't available in the runtime model
        if (this is not RuntimeRelationalForeignKeyOverrides
            && OnUpdateAction != null)
        {
            builder.Append(" OnUpdate: ")
                .Append(OnUpdateAction);
        }

        if ((options & MetadataDebugStringOptions.SingleLine) == 0)
        {
            if ((options & MetadataDebugStringOptions.IncludeAnnotations) != 0)
            {
                builder.Append(AnnotationsToDebugString(indent: indent + 2));
            }
        }

        return builder.ToString();
    }
}
