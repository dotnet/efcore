// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

// ReSharper disable once CheckNamespace
namespace Microsoft.EntityFrameworkCore.Metadata.Conventions;

/// <summary>
///     A SQL Server-specific convention inheriting from <see cref="RelationalForeignKeyIndexConvention" /> that doesn't treat
///     the filter added by <see cref="SqlServerIndexConvention" /> as making an index partial when it excludes only rows that a
///     lookup on the foreign key doesn't need.
/// </summary>
/// <remarks>
///     <para>
///         <see cref="SqlServerIndexConvention" /> adds a filter to unique indexes over nullable columns that excludes the rows
///         where any of those columns is null. This doesn't stop the index covering a foreign key if every one of those columns is
///         a foreign key column, since a lookup on the foreign key's values never needs the rows with nulls in them. Otherwise,
///         the index is partial.
///     </para>
///     <para>
///         The filter is recognized by its value and the nullability of the columns, not by how it was configured, so the same
///         filter set explicitly is treated in the same way. The value can also be in the form that SQL Server returns for the
///         filter of an existing index, which has the filter in parentheses and is what scaffolding generates.
///     </para>
///     <para>
///         See <see href="https://aka.ms/efcore-docs-conventions">Model building conventions</see>, and
///         <see href="https://aka.ms/efcore-docs-sqlserver">Accessing SQL Server and Azure SQL databases with EF Core</see>
///         for more information and examples.
///     </para>
/// </remarks>
public class SqlServerForeignKeyIndexConvention : RelationalForeignKeyIndexConvention
{
    private readonly ISqlGenerationHelper _sqlGenerationHelper;

    /// <summary>
    ///     Creates a new instance of <see cref="SqlServerForeignKeyIndexConvention" />.
    /// </summary>
    /// <param name="dependencies">Parameter object containing dependencies for this convention.</param>
    /// <param name="relationalDependencies"> Parameter object containing relational dependencies for this convention.</param>
    /// <param name="sqlGenerationHelper">SQL command generation helper service.</param>
    public SqlServerForeignKeyIndexConvention(
        ProviderConventionSetBuilderDependencies dependencies,
        RelationalConventionSetBuilderDependencies relationalDependencies,
        ISqlGenerationHelper sqlGenerationHelper)
        : base(dependencies, relationalDependencies)
        => _sqlGenerationHelper = sqlGenerationHelper;

    /// <inheritdoc />
    protected override bool IsPartial(IConventionIndex index, IReadOnlyList<IConventionPropertyBase> properties)
    {
        if (!base.IsPartial(index, properties))
        {
            return false;
        }

        if (!index.IsUnique
            || index.IsClustered() == true
            || SqlServerIndexConvention.GetNullableColumns(index) is not { Count: > 0 } nullableColumns)
        {
            return true;
        }

        // SQL Server returns the filter of an existing index in parentheses, and that is what scaffolding generates
        var generatedFilter = SqlServerIndexConvention.CreateIndexFilter(_sqlGenerationHelper, nullableColumns);
        if (index.GetFilter() != generatedFilter
            && index.GetFilter() != "(" + generatedFilter + ")")
        {
            return true;
        }

        var table = StoreObjectIdentifier.Table(index.DeclaringEntityType.GetTableName()!, index.DeclaringEntityType.GetSchema());
        var foreignKeyColumns = properties.Select(p => (p as IReadOnlyProperty)?.GetColumnName(table)).ToList();

        return nullableColumns.Any(c => !foreignKeyColumns.Contains(c));
    }
}
