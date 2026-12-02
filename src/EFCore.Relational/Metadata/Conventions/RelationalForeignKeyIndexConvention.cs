// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Metadata.Conventions;

/// <summary>
///     A relational-specific convention inheriting from <see cref="ForeignKeyIndexConvention" /> that takes index filters
///     into account.
/// </summary>
/// <remarks>
///     <para>
///         An index with a filter only includes some of the rows in the table, so it cannot be used in place of the
///         index on the foreign key properties that would otherwise be created by convention. The exception is an unnamed index on
///         exactly the foreign key properties, which is always the foreign key's index, whatever its filter, since the model can't
///         hold a second unnamed index on the same properties. A named index on exactly the foreign key properties is partial like
///         any other, and the foreign key gets its own index as well.
///     </para>
///     <para>
///         Providers that add filters to indexes by convention can override <see cref="IsPartial" /> to say which of those
///         filters don't exclude any rows that a lookup on a foreign key needs.
///     </para>
///     <para>
///         See <see href="https://aka.ms/efcore-docs-conventions">Model building conventions</see> for more information and examples.
///     </para>
/// </remarks>
public class RelationalForeignKeyIndexConvention : ForeignKeyIndexConvention
{
    /// <summary>
    ///     Creates a new instance of <see cref="RelationalForeignKeyIndexConvention" />.
    /// </summary>
    /// <param name="dependencies">Parameter object containing dependencies for this convention.</param>
    /// <param name="relationalDependencies"> Parameter object containing relational dependencies for this convention.</param>
    public RelationalForeignKeyIndexConvention(
        ProviderConventionSetBuilderDependencies dependencies,
        RelationalConventionSetBuilderDependencies relationalDependencies)
        : base(dependencies)
        => RelationalDependencies = relationalDependencies;

    /// <summary>
    ///     Relational provider-specific dependencies for this service.
    /// </summary>
    protected virtual RelationalConventionSetBuilderDependencies RelationalDependencies { get; }

    /// <summary>
    ///     Called after an annotation is changed on an index.
    /// </summary>
    /// <param name="indexBuilder">The builder for the index.</param>
    /// <param name="name">The annotation name.</param>
    /// <param name="annotation">The new annotation.</param>
    /// <param name="oldAnnotation">The old annotation.</param>
    /// <param name="context">Additional information associated with convention execution.</param>
    public override void ProcessIndexAnnotationChanged(
        IConventionIndexBuilder indexBuilder,
        string name,
        IConventionAnnotation? annotation,
        IConventionAnnotation? oldAnnotation,
        IConventionContext<IConventionAnnotation> context)
    {
        if (name == RelationalAnnotationNames.Filter)
        {
            OnIndexCoverageChanged(indexBuilder.Metadata);
        }
    }

    /// <inheritdoc />
    /// <remarks>
    ///     An index with a filter is partial, unless it is an unnamed index on exactly the given properties. The filter is read from
    ///     the index itself, so a filter that only applies to a specific table because of table sharing is not taken into account.
    /// </remarks>
    protected override bool IsPartial(IConventionIndex index, IReadOnlyList<IConventionPropertyBase> properties)
        => index.GetFilter() != null
            && (index.Properties.Count != properties.Count
                || index.Name != null);
}
