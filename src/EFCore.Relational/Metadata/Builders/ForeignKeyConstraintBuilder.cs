// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using Microsoft.EntityFrameworkCore.Metadata.Internal;

namespace Microsoft.EntityFrameworkCore.Metadata.Builders;

/// <summary>
///     Provides an API for configuring the table-specific facets of a foreign key.
/// </summary>
/// <remarks>
///     Instances of this class are returned from methods when using the <see cref="ModelBuilder" /> API
///     and it is not designed to be directly constructed in your application code.
/// </remarks>
public class ForeignKeyConstraintBuilder
{
    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public ForeignKeyConstraintBuilder(RelationalForeignKeyOverrides overrides)
    {
        Check.DebugAssert(
            overrides.StoreObject.StoreObjectType == StoreObjectType.Table,
            "StoreObjectType should be Table, not " + overrides.StoreObject.StoreObjectType);

        InternalOverrides = overrides;
    }

    /// <summary>
    ///     The table-specific overrides being configured.
    /// </summary>
    public virtual IMutableRelationalForeignKeyOverrides Overrides
        => InternalOverrides;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    protected virtual RelationalForeignKeyOverrides InternalOverrides { get; }

    /// <summary>
    ///     Configures the name of the foreign key constraint on this table.
    /// </summary>
    /// <remarks>
    ///     If several foreign keys share the constraint, such as ones of an entity type and its owned type mapped to the same columns,
    ///     then the same name should be configured for each of them. Otherwise, separate constraints can be created.
    /// </remarks>
    /// <param name="name">
    ///     The constraint name, or <see langword="null" /> to use the name configured for the foreign key.
    /// </param>
    /// <returns>The same builder instance so that multiple calls can be chained.</returns>
    public virtual ForeignKeyConstraintBuilder HasConstraintName(string? name)
    {
        Check.NullButNotEmpty(name);

        InternalOverrides.SetConstraintName(name, ConfigurationSource.Explicit);

        return this;
    }

    /// <summary>
    ///     Configures the action that the database performs on the rows of this table when the referenced row is deleted.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This only affects the database schema. The action must be the one that corresponds to the <see cref="DeleteBehavior" />
    ///         configured for the foreign key, <see cref="ReferentialAction.NoAction" /> or <see cref="ReferentialAction.Restrict" />.
    ///     </para>
    ///     <para>
    ///         If several foreign keys share the constraint, such as ones of an entity type and its owned type mapped to the same columns,
    ///         then the same action must be configured for each of them. Otherwise, separate constraints are created.
    ///     </para>
    /// </remarks>
    /// <param name="onDeleteAction">
    ///     The action to perform, or <see langword="null" /> to use the one that corresponds to the configured <see cref="DeleteBehavior" />.
    /// </param>
    /// <returns>The same builder instance so that multiple calls can be chained.</returns>
    public virtual ForeignKeyConstraintBuilder OnDelete(ReferentialAction? onDeleteAction)
    {
        InternalOverrides.SetOnDeleteAction(onDeleteAction, ConfigurationSource.Explicit);

        return this;
    }

    /// <summary>
    ///     Configures the action that the database performs on the rows of this table when the referenced key is updated.
    /// </summary>
    /// <remarks>
    ///     If several foreign keys share the constraint, such as ones of an entity type and its owned type mapped to the same columns,
    ///     then the same action must be configured for each of them. Otherwise, separate constraints are created.
    /// </remarks>
    /// <param name="onUpdateAction">
    ///     The action to perform, or <see langword="null" /> to use the one configured for the foreign key.
    /// </param>
    /// <returns>The same builder instance so that multiple calls can be chained.</returns>
    public virtual ForeignKeyConstraintBuilder OnUpdate(ReferentialAction? onUpdateAction)
    {
        InternalOverrides.SetOnUpdateAction(onUpdateAction, ConfigurationSource.Explicit);

        return this;
    }

    /// <summary>
    ///     Adds or updates an annotation on the table-specific overrides. If an annotation with the key specified in
    ///     <paramref name="annotation" /> already exists its value will be updated.
    /// </summary>
    /// <param name="annotation">The key of the annotation to be added or updated.</param>
    /// <param name="value">The value to be stored in the annotation.</param>
    /// <returns>The same builder instance so that multiple calls can be chained.</returns>
    public virtual ForeignKeyConstraintBuilder HasAnnotation(string annotation, object? value)
    {
        Check.NotEmpty(annotation);

        InternalOverrides.Builder.HasAnnotation(annotation, value, ConfigurationSource.Explicit);

        return this;
    }

    #region Hidden System.Object members

    /// <summary>
    ///     Returns a string that represents the current object.
    /// </summary>
    /// <returns>A string that represents the current object.</returns>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public override string? ToString()
        => base.ToString();

    /// <summary>
    ///     Determines whether the specified object is equal to the current object.
    /// </summary>
    /// <param name="obj">The object to compare with the current object.</param>
    /// <returns><see langword="true" /> if the specified object is equal to the current object; otherwise, <see langword="false" />.</returns>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public override bool Equals(object? obj)
        => base.Equals(obj);

    /// <summary>
    ///     Serves as the default hash function.
    /// </summary>
    /// <returns>A hash code for the current object.</returns>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public override int GetHashCode()
        => base.GetHashCode();

    #endregion
}
