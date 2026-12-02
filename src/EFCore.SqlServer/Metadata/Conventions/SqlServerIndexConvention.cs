// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Text;
using Microsoft.EntityFrameworkCore.SqlServer.Metadata.Internal;

// ReSharper disable once CheckNamespace
namespace Microsoft.EntityFrameworkCore.Metadata.Conventions;

/// <summary>
///     A convention that configures the filter for unique non-clustered indexes with nullable columns
///     to filter out null values.
/// </summary>
/// <remarks>
///     See <see href="https://aka.ms/efcore-docs-conventions">Model building conventions</see>, and
///     <see href="https://aka.ms/efcore-docs-sqlserver">Accessing SQL Server and Azure SQL databases with EF Core</see>
///     for more information and examples.
/// </remarks>
public class SqlServerIndexConvention :
    IEntityTypeBaseTypeChangedConvention,
    IDiscriminatorPropertySetConvention,
    IIndexAddedConvention,
    IIndexUniquenessChangedConvention,
    IIndexAnnotationChangedConvention,
    IPropertyNullabilityChangedConvention,
    IPropertyAnnotationChangedConvention
{
    private readonly ISqlGenerationHelper _sqlGenerationHelper;

    /// <summary>
    ///     Creates a new instance of <see cref="SqlServerIndexConvention" />.
    /// </summary>
    /// <param name="dependencies">Parameter object containing dependencies for this convention.</param>
    /// <param name="relationalDependencies"> Parameter object containing relational dependencies for this convention.</param>
    /// <param name="sqlGenerationHelper">SQL command generation helper service.</param>
    public SqlServerIndexConvention(
        ProviderConventionSetBuilderDependencies dependencies,
        RelationalConventionSetBuilderDependencies relationalDependencies,
        ISqlGenerationHelper sqlGenerationHelper)
    {
        _sqlGenerationHelper = sqlGenerationHelper;

        Dependencies = dependencies;
        RelationalDependencies = relationalDependencies;
    }

    /// <summary>
    ///     Dependencies for this service.
    /// </summary>
    protected virtual ProviderConventionSetBuilderDependencies Dependencies { get; }

    /// <summary>
    ///     Relational provider-specific dependencies for this service.
    /// </summary>
    protected virtual RelationalConventionSetBuilderDependencies RelationalDependencies { get; }

    /// <summary>
    ///     Called after the base type of an entity type changes.
    /// </summary>
    /// <param name="entityTypeBuilder">The builder for the entity type.</param>
    /// <param name="newBaseType">The new base entity type.</param>
    /// <param name="oldBaseType">The old base entity type.</param>
    /// <param name="context">Additional information associated with convention execution.</param>
    public virtual void ProcessEntityTypeBaseTypeChanged(
        IConventionEntityTypeBuilder entityTypeBuilder,
        IConventionEntityType? newBaseType,
        IConventionEntityType? oldBaseType,
        IConventionContext<IConventionEntityType> context)
    {
        if (oldBaseType == null
            || newBaseType == null)
        {
            foreach (var index in entityTypeBuilder.Metadata.GetDeclaredIndexes())
            {
                SetIndexFilter(index.Builder);
            }
        }
    }

    /// <summary>
    ///     Called after a discriminator property is set.
    /// </summary>
    /// <param name="structuralTypeBuilder">The builder for the type.</param>
    /// <param name="name">The name of the discriminator property.</param>
    /// <param name="context">Additional information associated with convention execution.</param>
    public virtual void ProcessDiscriminatorPropertySet(
        IConventionTypeBaseBuilder structuralTypeBuilder,
        string? name,
        IConventionContext<string?> context)
    {
        if (structuralTypeBuilder is not IConventionEntityTypeBuilder entityTypeBuilder)
        {
            return;
        }

        // Whether the columns of derived types are nullable depends on the mapping strategy, which is only known
        // for sure once the discriminator is removed for TPT and TPC hierarchies. Regenerate existing filters too, since
        // the set of nullable columns may have shrunk; a filter configured explicitly is still not overridden.
        foreach (var entityType in entityTypeBuilder.Metadata.GetDerivedTypesInclusive())
        {
            foreach (var index in entityType.GetDeclaredIndexes())
            {
                SetIndexFilter(index.Builder, regenerate: true);
            }
        }
    }

    /// <summary>
    ///     Called after an index is added to the entity type.
    /// </summary>
    /// <param name="indexBuilder">The builder for the index.</param>
    /// <param name="context">Additional information associated with convention execution.</param>
    public virtual void ProcessIndexAdded(
        IConventionIndexBuilder indexBuilder,
        IConventionContext<IConventionIndexBuilder> context)
        => SetIndexFilter(indexBuilder);

    /// <summary>
    ///     Called after the uniqueness for an index is changed.
    /// </summary>
    /// <param name="indexBuilder">The builder for the index.</param>
    /// <param name="context">Additional information associated with convention execution.</param>
    public virtual void ProcessIndexUniquenessChanged(
        IConventionIndexBuilder indexBuilder,
        IConventionContext<bool?> context)
        => SetIndexFilter(indexBuilder);

    /// <summary>
    ///     Called after the nullability for a property is changed.
    /// </summary>
    /// <param name="propertyBuilder">The builder for the property.</param>
    /// <param name="context">Additional information associated with convention execution.</param>
    public virtual void ProcessPropertyNullabilityChanged(
        IConventionPropertyBuilder propertyBuilder,
        IConventionContext<bool?> context)
    {
        // The set of nullable columns changed, so regenerate a filter that this convention generated. Any other filter, whether
        // it was configured explicitly or by another convention, is left as it is.
        foreach (var index in propertyBuilder.Metadata.GetContainingIndexes())
        {
            SetIndexFilter(index.Builder, regenerateGenerated: true);
        }
    }

    /// <summary>
    ///     Called after an annotation is changed on an index.
    /// </summary>
    /// <param name="indexBuilder">The builder for the index.</param>
    /// <param name="name">The annotation name.</param>
    /// <param name="annotation">The new annotation.</param>
    /// <param name="oldAnnotation">The old annotation.</param>
    /// <param name="context">Additional information associated with convention execution.</param>
    public virtual void ProcessIndexAnnotationChanged(
        IConventionIndexBuilder indexBuilder,
        string name,
        IConventionAnnotation? annotation,
        IConventionAnnotation? oldAnnotation,
        IConventionContext<IConventionAnnotation> context)
    {
        if (name == SqlServerAnnotationNames.Clustered)
        {
            SetIndexFilter(indexBuilder);
        }
    }

    /// <summary>
    ///     Called after an annotation is changed on a property.
    /// </summary>
    /// <param name="propertyBuilder">The builder for the property.</param>
    /// <param name="name">The annotation name.</param>
    /// <param name="annotation">The new annotation.</param>
    /// <param name="oldAnnotation">The old annotation.</param>
    /// <param name="context">Additional information associated with convention execution.</param>
    public virtual void ProcessPropertyAnnotationChanged(
        IConventionPropertyBuilder propertyBuilder,
        string name,
        IConventionAnnotation? annotation,
        IConventionAnnotation? oldAnnotation,
        IConventionContext<IConventionAnnotation> context)
    {
        if (name == RelationalAnnotationNames.ColumnName)
        {
            foreach (var index in propertyBuilder.Metadata.GetContainingIndexes())
            {
                SetIndexFilter(index.Builder, regenerate: true);
            }
        }
    }

    private void SetIndexFilter(IConventionIndexBuilder indexBuilder, bool regenerate = false, bool regenerateGenerated = false)
    {
        var index = indexBuilder.Metadata;
        if (index.IsUnique
            && index.IsClustered() != true
            && GetNullableColumns(index) is { Count: > 0 } nullableColumns)
        {
            if (regenerate
                || index.GetFilter() == null
                || (regenerateGenerated && IsGeneratedFilter(index)))
            {
                indexBuilder.HasFilter(CreateIndexFilter(_sqlGenerationHelper, nullableColumns));
            }
        }
        else
        {
            if (index.GetFilter() != null)
            {
                indexBuilder.HasFilter(null);
            }
        }
    }

    // Whether the filter has the form that this convention generates, which excludes the rows where some of the columns of the index
    // are null, whichever of the columns were nullable when it was generated.
    private bool IsGeneratedFilter(IConventionIndex index)
    {
        if (index.GetFilter() is not { } filter
            || index.DeclaringEntityType.GetTableName() is not { } tableName)
        {
            return false;
        }

        var table = StoreObjectIdentifier.Table(tableName, index.DeclaringEntityType.GetSchema());
        var columns = index.Properties
            .Select(p => (p as IReadOnlyProperty)?.GetColumnName(table))
            .Where(c => c != null)
            .Select(c => _sqlGenerationHelper.DelimitIdentifier(c!))
            .ToList();

        const string suffix = " IS NOT NULL";
        var position = 0;
        foreach (var clause in filter.Split(" AND "))
        {
            if (!clause.EndsWith(suffix, StringComparison.Ordinal))
            {
                return false;
            }

            var found = columns.IndexOf(clause[..^suffix.Length], position);
            if (found < 0)
            {
                return false;
            }

            position = found + 1;
        }

        return true;
    }

    internal static string CreateIndexFilter(ISqlGenerationHelper sqlGenerationHelper, IReadOnlyList<string> nullableColumns)
    {
        var builder = new StringBuilder();
        for (var i = 0; i < nullableColumns.Count; i++)
        {
            if (i != 0)
            {
                builder.Append(" AND ");
            }

            builder
                .Append(sqlGenerationHelper.DelimitIdentifier(nullableColumns[i]))
                .Append(" IS NOT NULL");
        }

        return builder.ToString();
    }

    internal static List<string>? GetNullableColumns(IReadOnlyIndex index)
    {
        var tableName = index.DeclaringEntityType.GetTableName();
        if (tableName == null)
        {
            return null;
        }

        var nullableColumns = new List<string>();
        var table = StoreObjectIdentifier.Table(tableName, index.DeclaringEntityType.GetSchema());
        foreach (var propertyBase in index.Properties)
        {
            if (propertyBase is not IReadOnlyProperty property)
            {
                // Unique indexes on complex properties are not supported
                return null;
            }

            var columnName = property.GetColumnName(table);
            if (columnName == null)
            {
                return null;
            }

            if (!property.IsColumnNullable(table))
            {
                continue;
            }

            nullableColumns.Add(columnName);
        }

        return nullableColumns;
    }
}
