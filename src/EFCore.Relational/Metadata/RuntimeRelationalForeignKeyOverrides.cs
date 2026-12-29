// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Metadata.Internal;

namespace Microsoft.EntityFrameworkCore.Metadata;

/// <summary>
///     Represents foreign key facet overrides for a particular table.
/// </summary>
/// <remarks>
///     See <see href="https://aka.ms/efcore-docs-modeling">Modeling entity types and relationships</see> for more information and examples.
/// </remarks>
public class RuntimeRelationalForeignKeyOverrides : AnnotatableBase, IRelationalForeignKeyOverrides
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="RuntimeRelationalForeignKeyOverrides" /> class.
    /// </summary>
    /// <param name="foreignKey">The foreign key for which the overrides are applied.</param>
    /// <param name="storeObject">The table for which the configuration is applied.</param>
    /// <param name="constraintName">The constraint name, or <see langword="null" /> if it isn't overridden.</param>
    /// <param name="onDeleteAction">The delete action, or <see langword="null" /> if it isn't overridden.</param>
    public RuntimeRelationalForeignKeyOverrides(
        RuntimeForeignKey foreignKey,
        in StoreObjectIdentifier storeObject,
        string? constraintName,
        ReferentialAction? onDeleteAction)
    {
        ForeignKey = foreignKey;
        StoreObject = storeObject;
        ConstraintName = constraintName;
        OnDeleteAction = onDeleteAction;
    }

    /// <summary>
    ///     Gets the foreign key for which the overrides are applied.
    /// </summary>
    public virtual RuntimeForeignKey ForeignKey { get; }

    /// <inheritdoc />
    public virtual StoreObjectIdentifier StoreObject { get; }

    /// <inheritdoc />
    public virtual string? ConstraintName { get; }

    /// <inheritdoc />
    public virtual ReferentialAction? OnDeleteAction { get; }

    /// <inheritdoc />
    public override string ToString()
        => ((IRelationalForeignKeyOverrides)this).ToDebugString(MetadataDebugStringOptions.SingleLineDefault);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public virtual DebugView DebugView
        => new(
            () => ((IRelationalForeignKeyOverrides)this).ToDebugString(),
            () => ((IRelationalForeignKeyOverrides)this).ToDebugString(MetadataDebugStringOptions.LongDefault));

    /// <inheritdoc />
    IForeignKey IRelationalForeignKeyOverrides.ForeignKey
    {
        [DebuggerStepThrough]
        get => ForeignKey;
    }

    /// <inheritdoc />
    IReadOnlyForeignKey IReadOnlyRelationalForeignKeyOverrides.ForeignKey
    {
        [DebuggerStepThrough]
        get => ForeignKey;
    }

    /// <inheritdoc />
    ReferentialAction? IReadOnlyRelationalForeignKeyOverrides.OnUpdateAction
        => throw new InvalidOperationException(CoreStrings.RuntimeModelMissingData);
}
