// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore.Sqlite.Internal;
using Microsoft.EntityFrameworkCore.Sqlite.Metadata.Internal;
using Microsoft.EntityFrameworkCore.Sqlite.Storage.Internal;

namespace Microsoft.EntityFrameworkCore.Migrations;

/// <summary>
///     SQLite-specific implementation of <see cref="MigrationsSqlGenerator" />.
/// </summary>
/// <remarks>
///     <para>
///         The service lifetime is <see cref="ServiceLifetime.Scoped" />. This means that each
///         <see cref="DbContext" /> instance will use its own instance of this service.
///         The implementation may depend on other services registered with any lifetime.
///         The implementation does not need to be thread-safe.
///     </para>
///     <para>
///         See <see href="https://aka.ms/efcore-docs-migrations">Database migrations</see>, and
///         <see href="https://aka.ms/efcore-docs-sqlite">Accessing SQLite databases with EF Core</see> for more information and examples.
///     </para>
/// </remarks>
public class SqliteMigrationsSqlGenerator : MigrationsSqlGenerator
{
    /// <summary>
    ///     Creates a new <see cref="SqliteMigrationsSqlGenerator" /> instance.
    /// </summary>
    /// <param name="dependencies">Parameter object containing dependencies for this service.</param>
    /// <param name="migrationsAnnotations">Provider-specific Migrations annotations to use.</param>
    public SqliteMigrationsSqlGenerator(
        MigrationsSqlGeneratorDependencies dependencies,
        IRelationalAnnotationProvider migrationsAnnotations)
        : base(dependencies)
    {
    }

    /// <summary>
    ///     Generates commands from a list of operations.
    /// </summary>
    /// <param name="operations">The operations.</param>
    /// <param name="model">The target model which may be <see langword="null" /> if the operations exist without a model.</param>
    /// <param name="options">The options to use when generating commands.</param>
    /// <returns>The list of commands to be executed or scripted.</returns>
    public override IReadOnlyList<MigrationCommand> Generate(
        IReadOnlyList<MigrationOperation> operations,
        IModel? model = null,
        MigrationsSqlGenerationOptions options = MigrationsSqlGenerationOptions.Default)
        => base.Generate(RewriteOperations(operations, model), model, options);

    private bool IsSpatialiteColumn(AddColumnOperation operation, IModel? model)
        => SqliteTypeMappingSource.IsSpatialiteType(
            operation.ColumnType
            ?? GetColumnType(
                operation.Schema,
                operation.Table,
                operation.Name,
                operation,
                model));

    private IReadOnlyList<MigrationOperation> RewriteOperations(
        IReadOnlyList<MigrationOperation> migrationOperations,
        IModel? model)
    {
        var operations = new List<MigrationOperation>();
        var rebuilds = new Dictionary<(string Table, string? Schema), RebuildContext>();

        // The current names of the columns added in this migration, by table
        var addedColumns = new Dictionary<(string Table, string? Schema), HashSet<string>>();

        void AddCreateIndex(CreateIndexOperation createIndexOperation)
        {
            if (rebuilds.TryGetValue((createIndexOperation.Table, createIndexOperation.Schema), out var rebuild)
                && rebuild.RequiresRebuild(createIndexOperation))
            {
                rebuild.OperationsToReplace.Add(createIndexOperation);
                rebuild.CreateIndexesDeferred.Add(createIndexOperation.Name);
            }

            operations.Add(createIndexOperation);
        }

        foreach (var operation in migrationOperations)
        {
            switch (operation)
            {
                case AddPrimaryKeyOperation:
                case AddUniqueConstraintOperation:
                case AddCheckConstraintOperation:
                case AlterTableOperation:
                case DropCheckConstraintOperation:
                case DropForeignKeyOperation:
                case DropPrimaryKeyOperation:
                case DropUniqueConstraintOperation:
                {
                    var tableOperation = (ITableMigrationOperation)operation;
                    var rebuild = rebuilds.GetOrAddNew((tableOperation.Table, tableOperation.Schema));
                    rebuild.OperationsToReplace.Add(operation);

                    operations.Add(operation);

                    break;
                }

                case DropColumnOperation dropColumnOperation:
                {
                    var rebuild = rebuilds.GetOrAddNew((dropColumnOperation.Table, dropColumnOperation.Schema));
                    rebuild.OperationsToReplace.Add(dropColumnOperation);
                    rebuild.DropColumnsDeferred.Add(dropColumnOperation.Name);

                    // The dropped column's pending operations mustn't apply to a column that later takes its name
                    if (rebuild.AddColumnsDeferred.Remove(dropColumnOperation.Name, out var droppedAddColumnOperation))
                    {
                        rebuild.PendingComputedColumns.Remove(droppedAddColumnOperation);
                    }

                    rebuild.RenameColumnsDeferred.Remove(dropColumnOperation.Name);
                    rebuild.AlterColumnsDeferred.Remove(dropColumnOperation.Name);
                    rebuild.ColumnsWithUnsupportedAlterations.Remove(dropColumnOperation.Name);
                    rebuild.ColumnAffinityChanges.Remove(dropColumnOperation.Name);
                    addedColumns.GetValueOrDefault((dropColumnOperation.Table, dropColumnOperation.Schema))
                        ?.Remove(dropColumnOperation.Name);

                    operations.Add(dropColumnOperation);

                    break;
                }

                case AddForeignKeyOperation foreignKeyOperation:
                {
                    var table = operations
                        .OfType<CreateTableOperation>()
                        .FirstOrDefault(o => o.Name == foreignKeyOperation.Table);

                    if (table != null)
                    {
                        table.ForeignKeys.Add(foreignKeyOperation);
                    }
                    else
                    {
                        var rebuild = rebuilds.GetOrAddNew((foreignKeyOperation.Table, foreignKeyOperation.Schema));
                        rebuild.OperationsToReplace.Add(foreignKeyOperation);

                        operations.Add(foreignKeyOperation);
                    }

                    break;
                }

                case AlterColumnOperation alterColumnOperation:
                {
                    var rebuild = rebuilds.GetOrAddNew((alterColumnOperation.Table, alterColumnOperation.Schema));
                    rebuild.OperationsToReplace.Add(alterColumnOperation);

                    // The rebuild copies a column's values from the original table, which computes them with the original SQL
                    if (alterColumnOperation.ComputedColumnSql != null
                        && alterColumnOperation.ComputedColumnSql != alterColumnOperation.OldColumn.ComputedColumnSql)
                    {
                        rebuild.ColumnsWithUnsupportedAlterations.Add(alterColumnOperation.Name);
                    }

                    // Changing a column's type affinity converts its values. The rebuild converts the original values to the final
                    // affinity, which only gives the same values as the alterations if the affinity changes at most once.
                    rebuild.ColumnAffinityChanges.TryGetValue(alterColumnOperation.Name, out var affinityChanges);
                    if (GetAffinity(alterColumnOperation.OldColumn) is { } oldAffinity
                        && GetAffinity(alterColumnOperation) is { } newAffinity
                        && oldAffinity != newAffinity)
                    {
                        affinityChanges++;
                    }

                    rebuild.ColumnAffinityChanges[alterColumnOperation.Name] = affinityChanges;
                    if (affinityChanges > 1)
                    {
                        rebuild.ColumnsWithUnsupportedAlterations.Add(alterColumnOperation.Name);
                    }

                    // A computed column added in the rebuild that's made an ordinary column keeps the values computed at this
                    // point, which later operations don't change. Any other alteration may change the values or type of a column
                    // that the SQL of the computed columns added in the rebuild refers to, before they're made ordinary columns.
                    var alteredAddColumnOperation = rebuild.FindAddColumnDeferred(alterColumnOperation.Name);
                    var computedColumnMadeOrdinary = alterColumnOperation.ComputedColumnSql == null
                        && alteredAddColumnOperation != null
                        && rebuild.PendingComputedColumns.Remove(alteredAddColumnOperation);
                    if (!computedColumnMadeOrdinary)
                    {
                        rebuild.InvalidatePendingComputedColumns(except: alteredAddColumnOperation);
                    }

                    // A computed column of the original table that's made an ordinary column is copied from the original table,
                    // which computes its values from the original values of the columns that its SQL may refer to. That's only
                    // correct if those columns have the same names and values there as they have now.
                    if (alteredAddColumnOperation == null
                        && alterColumnOperation.ComputedColumnSql == null
                        && alterColumnOperation.OldColumn.ComputedColumnSql != null
                        && rebuild.HasPendingValueChanges(except: alterColumnOperation.Name))
                    {
                        rebuild.ColumnsWithUnsupportedAlterations.Add(alterColumnOperation.Name);
                    }

                    // When a column is altered more than once, the rebuild creates it from the target model, so only the backfill
                    // of NULL values matters. The first alteration that makes the column required is the one that backfills them.
                    if (!rebuild.AlterColumnsDeferred.TryGetValue(alterColumnOperation.Name, out var previousAlterColumnOperation)
                        || !RequiresBackfill(previousAlterColumnOperation))
                    {
                        rebuild.AlterColumnsDeferred[alterColumnOperation.Name] = alterColumnOperation;
                    }

                    operations.Add(alterColumnOperation);

                    break;
                }

                case CreateIndexOperation createIndexOperation:
                {
                    AddCreateIndex(createIndexOperation);

                    break;
                }

                case RenameIndexOperation renameIndexOperation:
                {
                    // Index names are unique in a SQLite database, which ignores schemas, so the index is found by its name
                    var rebuild = rebuilds.Values.FirstOrDefault(r => r.CreateIndexesDeferred.Contains(renameIndexOperation.Name));
                    if (rebuild != null
                        && rebuild.CreateIndexesDeferred.Remove(renameIndexOperation.Name))
                    {
                        // The index is only created in the rebuild, which creates it from the target model with its new name
                        rebuild.OperationsToReplace.Add(renameIndexOperation);
                        rebuild.CreateIndexesDeferred.Add(renameIndexOperation.NewName);
                        operations.Add(renameIndexOperation);

                        break;
                    }

                    var index = renameIndexOperation.Table != null
                        ? model?.GetRelationalModel().FindTable(renameIndexOperation.Table, renameIndexOperation.Schema)
                            ?.Indexes.FirstOrDefault(i => i.Name == renameIndexOperation.NewName)
                        : null;
                    if (index != null)
                    {
                        operations.Add(
                            new DropIndexOperation
                            {
                                Table = renameIndexOperation.Table,
                                Schema = renameIndexOperation.Schema,
                                Name = renameIndexOperation.Name
                            });

                        // The index may refer to columns that only get their names in the rebuild
                        AddCreateIndex(CreateIndexOperation.CreateFrom(index));
                    }
                    else
                    {
                        operations.Add(renameIndexOperation);
                    }

                    break;
                }

                case AddColumnOperation addColumnOperation:
                {
                    if (!addedColumns.TryGetValue((addColumnOperation.Table, addColumnOperation.Schema), out var tableAddedColumns))
                    {
                        tableAddedColumns = new HashSet<string>(SqliteIdentifierComparer.Instance);
                        addedColumns.Add((addColumnOperation.Table, addColumnOperation.Schema), tableAddedColumns);
                    }

                    tableAddedColumns.Add(addColumnOperation.Name);

                    // The column's name may still be taken by a column that's only dropped in the rebuild. A computed column's SQL may
                    // refer to columns by names that they only get in the rebuild, and SQLite can't add a stored computed column.
                    if (rebuilds.TryGetValue((addColumnOperation.Table, addColumnOperation.Schema), out var rebuild)
                        && (rebuild.DropColumnsDeferred.Contains(addColumnOperation.Name)
                            || (addColumnOperation.ComputedColumnSql != null
                                && (addColumnOperation.IsStored == true
                                    || rebuild.AddColumnsDeferred.Count > 0
                                    || rebuild.RenameColumnsDeferred.Count > 0))))
                    {
                        rebuild.OperationsToReplace.Add(addColumnOperation);

                        // The added column takes the place of a column that the SQL of the computed columns added in the rebuild
                        // may refer to
                        rebuild.InvalidatePendingComputedColumns();

                        if (addColumnOperation.ComputedColumnSql != null)
                        {
                            // The rebuild evaluates the computed column's SQL against the original table. That's only correct if the
                            // columns it may refer to have the same names and values there as they have now.
                            rebuild.PendingComputedColumns.Add(addColumnOperation);
                            if (rebuild.RenameColumnsDeferred.Count > 0
                                || rebuild.AddColumnsDeferred.Count > 0
                                || rebuild.AlterColumnsDeferred.Count > 0)
                            {
                                rebuild.UnsupportedComputedColumns.Add(addColumnOperation);
                            }
                        }

                        rebuild.AddColumnsDeferred[addColumnOperation.Name] = addColumnOperation;
                    }
                    else if (addColumnOperation.Comment != null)
                    {
                        rebuilds.GetOrAddNew((addColumnOperation.Table, addColumnOperation.Schema));
                    }

                    operations.Add(addColumnOperation);

                    break;
                }

                case RenameColumnOperation renameColumnOperation:
                {
                    if (addedColumns.TryGetValue((renameColumnOperation.Table, renameColumnOperation.Schema), out var tableAddedColumns)
                        && tableAddedColumns.Remove(renameColumnOperation.Name))
                    {
                        tableAddedColumns.Add(renameColumnOperation.NewName);
                    }

                    if (rebuilds.TryGetValue((renameColumnOperation.Table, renameColumnOperation.Schema), out var rebuild))
                    {
                        if (rebuild.ColumnsWithUnsupportedAlterations.Remove(renameColumnOperation.Name))
                        {
                            rebuild.ColumnsWithUnsupportedAlterations.Add(renameColumnOperation.NewName);
                        }

                        if (rebuild.ColumnAffinityChanges.Remove(renameColumnOperation.Name, out var affinityChanges))
                        {
                            rebuild.ColumnAffinityChanges[renameColumnOperation.NewName] = affinityChanges;
                        }

                        // Pending alterations move with the column
                        if (rebuild.AlterColumnsDeferred.Remove(renameColumnOperation.Name, out var alterColumnOperation))
                        {
                            rebuild.AlterColumnsDeferred[renameColumnOperation.NewName] = alterColumnOperation;
                        }

                        if (rebuild.RenameColumnsDeferred.Remove(renameColumnOperation.Name, out var sourceColumn))
                        {
                            // The column only gets its current name in the rebuild, so it must be renamed again there
                            rebuild.OperationsToReplace.Add(renameColumnOperation);
                            rebuild.RenameColumnsDeferred[renameColumnOperation.NewName] = sourceColumn;
                        }
                        else if (rebuild.AddColumnsDeferred.Remove(renameColumnOperation.Name, out var addColumnOperation))
                        {
                            // The column is only added in the rebuild, so it must be added there with its new name
                            rebuild.OperationsToReplace.Add(renameColumnOperation);
                            rebuild.AddColumnsDeferred[renameColumnOperation.NewName] = addColumnOperation;
                        }
                        else if (rebuild.DropColumnsDeferred.Contains(renameColumnOperation.NewName)
                                 || rebuild.AddColumnsDeferred.Values.Any(c => c.ComputedColumnSql != null))
                        {
                            // The new name is still taken by a column that is only dropped in the rebuild, or the SQL of a computed
                            // column added in the rebuild, which is evaluated against the original table, may refer to the column by
                            // its old name
                            rebuild.OperationsToReplace.Add(renameColumnOperation);
                            rebuild.DropColumnsDeferred.Add(renameColumnOperation.Name);
                            rebuild.RenameColumnsDeferred[renameColumnOperation.NewName] = renameColumnOperation.Name;
                        }
                    }

                    operations.Add(renameColumnOperation);

                    break;
                }

                case RenameTableOperation renameTableOperation:
                {
                    if (rebuilds.Remove((renameTableOperation.Name, renameTableOperation.Schema), out var rebuild))
                    {
                        rebuilds.Add(
                            (renameTableOperation.NewName ?? renameTableOperation.Name, renameTableOperation.NewSchema), rebuild);
                    }

                    if (addedColumns.Remove((renameTableOperation.Name, renameTableOperation.Schema), out var tableAddedColumns))
                    {
                        addedColumns[(renameTableOperation.NewName ?? renameTableOperation.Name, renameTableOperation.NewSchema)] =
                            tableAddedColumns;
                    }

                    operations.Add(renameTableOperation);

                    break;
                }

                case DropIndexOperation dropIndexOperation:
                {
                    // Index names are unique in a SQLite database, which ignores schemas, so the index is found by its name
                    var rebuild = rebuilds.Values.FirstOrDefault(r => r.CreateIndexesDeferred.Contains(dropIndexOperation.Name));
                    if (rebuild != null
                        && rebuild.CreateIndexesDeferred.Remove(dropIndexOperation.Name))
                    {
                        // The index is only created in the rebuild, so there's no index to drop
                        rebuild.OperationsToReplace.Add(dropIndexOperation);
                    }

                    operations.Add(dropIndexOperation);

                    break;
                }

                case AlterSequenceOperation:
                case CreateSequenceOperation:
                case CreateTableOperation:
                case DropSchemaOperation:
                case DropSequenceOperation:
                case DropTableOperation:
                case EnsureSchemaOperation:
                case RenameSequenceOperation:
                case RestartSequenceOperation:
                {
                    operations.Add(operation);

                    break;
                }

                case DeleteDataOperation:
                case InsertDataOperation:
                case UpdateDataOperation:
                {
                    var tableOperation = (ITableMigrationOperation)operation;
                    if (rebuilds.TryGetValue((tableOperation.Table, tableOperation.Schema), out var rebuild))
                    {
                        rebuild.OperationsToWarnFor.Add(operation);
                    }

                    operations.Add(operation);

                    break;
                }

                default:
                {
                    foreach (var rebuild in rebuilds.Values)
                    {
                        rebuild.OperationsToWarnFor.Add(operation);
                    }

                    operations.Add(operation);

                    break;
                }
            }
        }

        var skippedRebuilds = new List<(string Table, string? Schema)>();
        var indexesToRebuild = new List<ITableIndex>();
        var hasIgnoredDropForeignKey = false;
        foreach (var (key, rebuildContext) in rebuilds)
        {
            var table = model?.GetRelationalModel().FindTable(key.Table, key.Schema);
            if (table == null)
            {
                skippedRebuilds.Add(key);

                if (operations.OfType<DropTableOperation>().Any(d => d.Name == key.Table && d.Schema == key.Schema))
                {
                    foreach (var operationToReplace in rebuildContext.OperationsToReplace)
                    {
                        if (operationToReplace is DropForeignKeyOperation)
                        {
                            hasIgnoredDropForeignKey = true;
                        }

                        operations.Remove(operationToReplace);
                    }
                }

                continue;
            }

            foreach (var operationToWarnFor in rebuildContext.OperationsToWarnFor)
            {
                // TODO: Consider warning once per table--list all operation types we're warning for
                // TODO: Consider listing which operations required a rebuild
                Dependencies.MigrationsLogger.TableRebuildPendingWarning(operationToWarnFor.GetType(), table.Name);
            }

            foreach (var operationToReplace in rebuildContext.OperationsToReplace)
            {
                operations.Remove(operationToReplace);
            }

            var createTableOperation = new CreateTableOperation
            {
                Name = "ef_temp_" + table.Name,
                Schema = table.Schema,
                Comment = table.Comment
            };

            var primaryKey = table.PrimaryKey;
            if (primaryKey != null)
            {
                createTableOperation.PrimaryKey = AddPrimaryKeyOperation.CreateFrom(primaryKey);
            }

            foreach (var column in table.Columns.Where(c => c.Order.HasValue).OrderBy(c => c.Order!.Value)
                         .Concat(table.Columns.Where(c => !c.Order.HasValue)))
            {
                if (!column.TryGetDefaultValue(out var defaultValue))
                {
                    defaultValue = null;
                }

                var addColumnOperation = new AddColumnOperation
                {
                    Name = column.Name,
                    ColumnType = column.StoreType,
                    IsNullable = column.IsNullable,
                    DefaultValue = defaultValue,
                    DefaultValueSql = column.DefaultValueSql,
                    ComputedColumnSql = column.ComputedColumnSql,
                    IsStored = column.IsStored,
                    Comment = column.Comment,
                    Collation = column.Collation,
                    Table = createTableOperation.Name
                };
                addColumnOperation.AddAnnotations(column.GetAnnotations());
                createTableOperation.Columns.Add(addColumnOperation);
            }

            foreach (var foreignKey in table.ForeignKeyConstraints)
            {
                createTableOperation.ForeignKeys.Add(AddForeignKeyOperation.CreateFrom(foreignKey));
            }

            foreach (var uniqueConstraint in table.UniqueConstraints.Where(c => !c.GetIsPrimaryKey()))
            {
                createTableOperation.UniqueConstraints.Add(AddUniqueConstraintOperation.CreateFrom(uniqueConstraint));
            }

            foreach (var checkConstraint in table.CheckConstraints)
            {
                createTableOperation.CheckConstraints.Add(AddCheckConstraintOperation.CreateFrom(checkConstraint));
            }

            createTableOperation.AddAnnotations(table.GetAnnotations());
            operations.Add(createTableOperation);

            foreach (var index in table.Indexes)
            {
                if (index.IsUnique && rebuildContext.CreateIndexesDeferred.Contains(index.Name))
                {
                    var createIndexOperation = CreateIndexOperation.CreateFrom(index);
                    createIndexOperation.Table = createTableOperation.Name;
                    operations.Add(createIndexOperation);
                }
                else
                {
                    indexesToRebuild.Add(index);
                }
            }

            var intoBuilder = new StringBuilder();
            var selectBuilder = new StringBuilder();
            var first = true;
            foreach (var column in table.Columns)
            {
                if (column.ComputedColumnSql != null)
                {
                    continue;
                }

                if (rebuildContext.ColumnsWithUnsupportedAlterations.Contains(column.Name))
                {
                    // The alterations changed the column's values in a way that copying them from the original table doesn't
                    throw new NotSupportedException(SqliteStrings.InvalidMigrationOperation(nameof(AlterColumnOperation)));
                }

                // Skip autoincrement primary key columns that are being added in this migration, so that they're generated
                if ((column.FindAnnotation(SqliteAnnotationNames.Autoincrement)?.Value as bool?) == true
                    && column.Table.PrimaryKey?.Columns.Contains(column) == true
                    && addedColumns.TryGetValue(key, out var tableAddedColumns)
                    && tableAddedColumns.Contains(column.Name))
                {
                    continue;
                }

                var backfillValue = rebuildContext.AlterColumnsDeferred.TryGetValue(column.Name, out var alterColumnOperation)
                    && RequiresBackfill(alterColumnOperation)
                        ? alterColumnOperation.DefaultValue
                        : null;

                // A column that's only added in the rebuild has no values to copy. The existing rows get the values they would have
                // gotten from adding the column and then altering it: the column's computed values if it's no longer computed, or
                // else its default, and the backfill value instead of NULL if it's made required.
                string? addedColumnSql = null;
                if (rebuildContext.AddColumnsDeferred.TryGetValue(column.Name, out var addColumnOperation))
                {
                    if (addColumnOperation.ComputedColumnSql != null
                        && rebuildContext.UnsupportedComputedColumns.Contains(addColumnOperation))
                    {
                        throw new NotSupportedException(SqliteStrings.InvalidMigrationOperation(nameof(AlterColumnOperation)));
                    }

                    var addedValueSql = addColumnOperation.ComputedColumnSql != null
                        ? "(" + addColumnOperation.ComputedColumnSql + ")"
                        : addColumnOperation.DefaultValueSql != null
                            ? "(" + addColumnOperation.DefaultValueSql + ")"
                            : addColumnOperation.DefaultValue != null
                                ? GenerateSqlLiteral(column, addColumnOperation.DefaultValue)
                                : null;

                    // SQLite converts the values to the column's type affinity when the column is added. Inserting them into the
                    // rebuilt column converts them to its final affinity instead, which may give different values.
                    if (addedValueSql != null
                        && rebuildContext.ColumnAffinityChanges.TryGetValue(column.Name, out var affinityChanges)
                        && affinityChanges > 0)
                    {
                        throw new NotSupportedException(SqliteStrings.InvalidMigrationOperation(nameof(AlterColumnOperation)));
                    }

                    if (addedValueSql == null)
                    {
                        if (backfillValue == null)
                        {
                            continue;
                        }

                        addedColumnSql = GenerateSqlLiteral(column, backfillValue);
                    }
                    else
                    {
                        addedColumnSql = backfillValue == null
                            || (addColumnOperation.ComputedColumnSql == null && addColumnOperation.DefaultValueSql == null)
                                ? addedValueSql
                                : "IFNULL(" + addedValueSql + ", " + GenerateSqlLiteral(column, backfillValue) + ")";
                    }
                }

                if (first)
                {
                    first = false;
                }
                else
                {
                    intoBuilder.Append(", ");
                    selectBuilder.Append(", ");
                }

                intoBuilder.Append(Dependencies.SqlGenerationHelper.DelimitIdentifier(column.Name));

                if (addedColumnSql != null)
                {
                    selectBuilder.Append(addedColumnSql);

                    continue;
                }

                if (backfillValue != null)
                {
                    selectBuilder.Append("IFNULL(");
                }

                selectBuilder.Append(
                    Dependencies.SqlGenerationHelper.DelimitIdentifier(
                        rebuildContext.RenameColumnsDeferred.TryGetValue(column.Name, out var sourceColumn)
                            ? sourceColumn
                            : column.Name));

                if (backfillValue != null)
                {
                    selectBuilder
                        .Append(", ")
                        .Append(GenerateSqlLiteral(column, backfillValue))
                        .Append(')');
                }
            }

            operations.Add(
                new SqlOperation
                {
                    Sql = new StringBuilder()
                        .Append("INSERT INTO ")
                        .Append(Dependencies.SqlGenerationHelper.DelimitIdentifier(createTableOperation.Name))
                        .Append(" (")
                        .Append(intoBuilder)
                        .AppendLine(")")
                        .Append("SELECT ")
                        .Append(selectBuilder)
                        .AppendLine()
                        .Append("FROM ")
                        .Append(Dependencies.SqlGenerationHelper.DelimitIdentifier(table.Name))
                        .Append(Dependencies.SqlGenerationHelper.StatementTerminator)
                        .ToString()
                });
        }

        foreach (var skippedRebuild in skippedRebuilds)
        {
            rebuilds.Remove(skippedRebuild);
        }

        // If a table rebuild removes a foreign key, a DROP TABLE in the same migration must wait until the
        // rebuild has finished. Otherwise the DROP TABLE is emitted in place, while foreign key enforcement
        // is still on and the old foreign key still exists, so dropping a principal table fails with
        // "FOREIGN KEY constraint failed" on databases holding data. See #39876.
        // DropForeignKeyOperation doesn't carry the principal table, so any table drop in a migration where
        // a rebuild removes a foreign key is deferred into the "PRAGMA foreign_keys = 0" section below,
        // where the drop is safe regardless of which foreign key was removed. A drop is not deferred if the
        // table is rebuilt in the same migration (the rebuild renames the new table to its name).
        var deferredDropTables = new List<DropTableOperation>();
        var dropDependencies = new List<((string Name, string? Schema) DroppedTable, int BarrierIndex)>();
        var firstDeferredDropIndex = int.MaxValue;
        if (hasIgnoredDropForeignKey
            || rebuilds.Values.Any(rebuild => rebuild.OperationsToReplace.OfType<DropForeignKeyOperation>().Any()))
        {
            var deferredDropIndices = new List<(DropTableOperation Operation, int Index)>();
            for (var i = operations.Count - 1; i >= 0; i--)
            {
                if (operations[i] is DropTableOperation dropTableOperation
                    && !rebuilds.ContainsKey((dropTableOperation.Name, dropTableOperation.Schema)))
                {
                    deferredDropIndices.Add((dropTableOperation, i));
                }
            }

            var barrierOperations = new List<((string Name, string? Schema) DroppedTable, MigrationOperation BarrierOperation)>();
            foreach (var (dropTableOperation, dropIndex) in deferredDropIndices)
            {
                var droppedTable = (dropTableOperation.Name, dropTableOperation.Schema);
                var barrierIndex = operations.FindIndex(
                    dropIndex + 1,
                    o => o is CreateTableOperation createTableOperation
                        && (createTableOperation.Name, createTableOperation.Schema) == droppedTable
                        || o is RenameTableOperation renameTableOperation
                        && (renameTableOperation.NewName, renameTableOperation.NewSchema) == droppedTable);
                if (barrierIndex >= 0)
                {
                    barrierOperations.Add((droppedTable, operations[barrierIndex]));
                }

                firstDeferredDropIndex = Math.Min(firstDeferredDropIndex, dropIndex);
                deferredDropTables.Add(dropTableOperation);
                operations.RemoveAt(dropIndex);
            }

            foreach (var (droppedTable, barrierOperation) in barrierOperations)
            {
                dropDependencies.Add((droppedTable, operations.IndexOf(barrierOperation)));
            }

            deferredDropTables.Reverse();
        }

        // A deferred drop must still run before any operation that depends on the table being gone, such as
        // recreating the table under the same name, renaming another table to that name, or creating an index
        // that may reuse a database-wide index name from a dropped table. Those operations, along with operations
        // on the recreated table and raw SQL (which may reference it), are deferred with the drop and emitted
        // after it, so the drop stays after the rebuild while the drop-before-create dependency is preserved. See #39876.
        var deferredOperations = new List<MigrationOperation>();
        var deferredTables = new HashSet<(string Name, string? Schema)>();
        var hasActiveDeferredSqlDependency = false;

        var remainingOperations = new List<MigrationOperation>(operations.Count);
        for (var i = 0; i < operations.Count; i++)
        {
            var operation = operations[i];
            foreach (var d in dropDependencies)
            {
                if (i >= d.BarrierIndex)
                {
                    deferredTables.Add(d.DroppedTable);
                    hasActiveDeferredSqlDependency = true;
                }
            }

            if (i >= firstDeferredDropIndex
                && operation is CreateIndexOperation createIndex
                && !createIndex.Table.StartsWith("ef_temp_", StringComparison.Ordinal))
            {
                deferredTables.Add((createIndex.Table, createIndex.Schema));
            }

            if (operation is SqlOperation sqlOperation
                && sqlOperation.Sql.Contains("\"ef_temp_", StringComparison.Ordinal))
            {
                // The INSERT INTO "ef_temp_..." statements generated for the rebuilds above; they must stay
                // in place, before the rebuilds' DROP TABLE/RENAME pairs.
                remainingOperations.Add(operation);
                continue;
            }

            if ((hasActiveDeferredSqlDependency && operation is SqlOperation)
                || deferredTables.Any(t => ReferencesTable(operation, t)))
            {
                deferredOperations.Add(operation);
                if (operation is RenameTableOperation renameTableOperation
                    && renameTableOperation.NewName != null)
                {
                    deferredTables.Add((renameTableOperation.NewName, renameTableOperation.NewSchema));
                }
            }
            else
            {
                remainingOperations.Add(operation);
            }
        }

        operations = remainingOperations;

        var disableForeignKeys = rebuilds.Any() || deferredDropTables.Any();
        if (disableForeignKeys)
        {
            operations.Add(
                new SqlOperation { Sql = "PRAGMA foreign_keys = 0;", SuppressTransaction = true });
        }

        foreach (var ((table, schema), _) in rebuilds)
        {
            operations.Add(
                new DropTableOperation { Name = table, Schema = schema });
            operations.Add(
                new RenameTableOperation
                {
                    Name = "ef_temp_" + table,
                    Schema = schema,
                    NewName = table,
                    NewSchema = schema
                });
        }

        foreach (var dropTableOperation in deferredDropTables)
        {
            operations.Add(dropTableOperation);
        }

        if (disableForeignKeys)
        {
            operations.Add(
                new SqlOperation { Sql = "PRAGMA foreign_keys = 1;", SuppressTransaction = true });
        }

        foreach (var deferredOperation in deferredOperations)
        {
            operations.Add(deferredOperation);
        }

        foreach (var index in indexesToRebuild)
        {
            if (deferredOperations.OfType<CreateIndexOperation>().Any(
                    op => op.Name == index.Name
                        && op.Table == index.Table.Name
                        && op.Schema == index.Table.Schema))
            {
                continue;
            }

            operations.Add(CreateIndexOperation.CreateFrom(index));
        }

        return operations;
    }

    private static bool ReferencesTable(MigrationOperation operation, (string Name, string? Schema) table)
        => operation switch
        {
            CreateTableOperation createTableOperation
                => (createTableOperation.Name, createTableOperation.Schema) == table,
            RenameTableOperation renameTableOperation
                => (renameTableOperation.Name, renameTableOperation.Schema) == table
                || (renameTableOperation.NewName, renameTableOperation.NewSchema) == table,
            RenameIndexOperation renameIndexOperation
                => (renameIndexOperation.Table, renameIndexOperation.Schema) == table,
            AddForeignKeyOperation addForeignKeyOperation
                => (addForeignKeyOperation.Table, addForeignKeyOperation.Schema) == table
                || (addForeignKeyOperation.PrincipalTable, addForeignKeyOperation.PrincipalSchema) == table,
            ITableMigrationOperation tableOperation
                => (tableOperation.Table, tableOperation.Schema) == table,
            _ => false
        };

    /// <summary>
    ///     Builds commands for the given <see cref="AlterDatabaseOperation" /> by making calls on the given
    ///     <see cref="MigrationCommandListBuilder" />.
    /// </summary>
    /// <param name="operation">The operation.</param>
    /// <param name="model">The target model which may be <see langword="null" /> if the operations exist without a model.</param>
    /// <param name="builder">The command builder to use to build the commands.</param>
    protected override void Generate(AlterDatabaseOperation operation, IModel? model, MigrationCommandListBuilder builder)
    {
        if ((operation[SqliteAnnotationNames.InitSpatialMetaData] as bool?) != true
            || (operation.OldDatabase[SqliteAnnotationNames.InitSpatialMetaData] as bool?) == true)
        {
            return;
        }

        builder
            .Append("SELECT InitSpatialMetaData()")
            .AppendLine(Dependencies.SqlGenerationHelper.StatementTerminator);
        EndStatement(builder);
    }

    /// <summary>
    ///     Builds commands for the given <see cref="AddColumnOperation" /> by making calls on the given
    ///     <see cref="MigrationCommandListBuilder" />.
    /// </summary>
    /// <param name="operation">The operation.</param>
    /// <param name="model">The target model which may be <see langword="null" /> if the operations exist without a model.</param>
    /// <param name="builder">The command builder to use to build the commands.</param>
    /// <param name="terminate">Indicates whether or not to terminate the command after generating SQL for the operation.</param>
    protected override void Generate(AddColumnOperation operation, IModel? model, MigrationCommandListBuilder builder, bool terminate)
    {
        if (!IsSpatialiteColumn(operation, model))
        {
            base.Generate(operation, model, builder, terminate);

            return;
        }

        var stringTypeMapping = Dependencies.TypeMappingSource.GetMapping(typeof(string));
        var longTypeMapping = Dependencies.TypeMappingSource.GetMapping(typeof(long));

        var srid = operation[SqliteAnnotationNames.Srid] as int? ?? 0;

        var geometryType = operation.ColumnType
            ?? GetColumnType(
                operation.Schema,
                operation.Table,
                operation.Name,
                operation,
                model);

        builder
            .Append("SELECT AddGeometryColumn(")
            .Append(stringTypeMapping.GenerateSqlLiteral(operation.Table))
            .Append(", ")
            .Append(stringTypeMapping.GenerateSqlLiteral(operation.Name))
            .Append(", ")
            .Append(longTypeMapping.GenerateSqlLiteral(srid))
            .Append(", ")
            .Append(stringTypeMapping.GenerateSqlLiteral(geometryType))
            .Append(", -1, ")
            .Append(operation.IsNullable ? "0" : "1")
            .Append(")");

        if (terminate)
        {
            builder.AppendLine(Dependencies.SqlGenerationHelper.StatementTerminator);
            EndStatement(builder);
        }
        else
        {
            Debug.Fail("I have a bad feeling about this. Geometry columns don't compose well.");
        }
    }

    /// <summary>
    ///     Builds commands for the given <see cref="DropIndexOperation" />
    ///     by making calls on the given <see cref="MigrationCommandListBuilder" />.
    /// </summary>
    /// <param name="operation">The operation.</param>
    /// <param name="model">The target model which may be <see langword="null" /> if the operations exist without a model.</param>
    /// <param name="builder">The command builder to use to build the commands.</param>
    /// <param name="terminate">Indicates whether or not to terminate the command after generating SQL for the operation.</param>
    protected override void Generate(
        DropIndexOperation operation,
        IModel? model,
        MigrationCommandListBuilder builder,
        bool terminate)
    {
        builder
            .Append("DROP INDEX ")
            .Append(Dependencies.SqlGenerationHelper.DelimitIdentifier(operation.Name));

        if (terminate)
        {
            builder
                .AppendLine(Dependencies.SqlGenerationHelper.StatementTerminator)
                .EndCommand();
        }
    }

    /// <summary>
    ///     Returns a SQL fragment for the column list of an index from a <see cref="CreateIndexOperation" />.
    /// </summary>
    /// <param name="operation">The operation.</param>
    /// <param name="model">The target model which may be <see langword="null" /> if the operations exist without a model.</param>
    /// <param name="builder">The command builder to use to build the commands.</param>
    protected override void GenerateIndexColumnList(
        CreateIndexOperation operation,
        IModel? model,
        MigrationCommandListBuilder builder)
    {
        var jsonIndex = operation[RelationalAnnotationNames.JsonIndex] as RelationalJsonIndex
            ?? model?.GetRelationalModel()
                .FindTable(operation.Table, operation.Schema)?
                .Indexes.FirstOrDefault(i => i.Name == operation.Name)?[RelationalAnnotationNames.JsonIndex] as RelationalJsonIndex;
        if (jsonIndex is null)
        {
            base.GenerateIndexColumnList(operation, model, builder);
            return;
        }

        var stringTypeMapping = Dependencies.TypeMappingSource.GetMapping(typeof(string));
        for (var i = 0; i < jsonIndex.Elements.Count; i++)
        {
            if (i > 0)
            {
                builder.Append(", ");
            }

            var element = jsonIndex.Elements[i];
            builder.Append(Dependencies.SqlGenerationHelper.DelimitIdentifier(element.ContainingColumn.Name));

            var isArray = element is IRelationalJsonArray;
            if (element.Path.Count > 0 || isArray)
            {
                builder.Append(" ->> ");

                if (!isArray
                    && element.Path is [{ IsArray: false, PropertyName: { } propertyName }])
                {
                    builder.Append(
                        stringTypeMapping.GenerateSqlLiteral(
                            Dependencies.SqlGenerationHelper.DelimitJsonPathElement(propertyName)));
                }
                else if (element.Path.Count == 0
                         && isArray)
                {
                    builder.Append(jsonIndex.CollectionIndices![i]![0]!.Value.ToString(CultureInfo.InvariantCulture));
                }
                else
                {
                    var path = new StringBuilder("$");
                    var collectionIndex = 0;
                    foreach (var segment in element.Path)
                    {
                        if (segment.IsArray)
                        {
                            path.Append('[')
                                .Append(jsonIndex.CollectionIndices?[i]?[collectionIndex++]?.ToString() ?? "*")
                                .Append(']');
                        }
                        else
                        {
                            path.Append('.')
                                .Append(Dependencies.SqlGenerationHelper.DelimitJsonPathElement(segment.PropertyName!));
                        }
                    }

                    if (isArray)
                    {
                        path.Append('[')
                            .Append(jsonIndex.CollectionIndices![i]![collectionIndex]!.Value)
                            .Append(']');
                    }

                    builder.Append(stringTypeMapping.GenerateSqlLiteral(path.ToString()));
                }
            }

            if (jsonIndex.IsElementDescending(i))
            {
                builder.Append(" DESC");
            }
        }
    }

    /// <summary>
    ///     Builds commands for the given <see cref="RenameIndexOperation" />
    ///     by making calls on the given <see cref="MigrationCommandListBuilder" />.
    /// </summary>
    /// <param name="operation">The operation.</param>
    /// <param name="model">The target model which may be <see langword="null" /> if the operations exist without a model.</param>
    /// <param name="builder">The command builder to use to build the commands.</param>
    protected override void Generate(RenameIndexOperation operation, IModel? model, MigrationCommandListBuilder builder)
        => throw new NotSupportedException(
            SqliteStrings.InvalidMigrationOperation(operation.GetType().ShortDisplayName()));

    /// <summary>
    ///     Builds commands for the given <see cref="RenameTableOperation" />
    ///     by making calls on the given <see cref="MigrationCommandListBuilder" />.
    /// </summary>
    /// <param name="operation">The operation.</param>
    /// <param name="model">The target model which may be <see langword="null" /> if the operations exist without a model.</param>
    /// <param name="builder">The command builder to use to build the commands.</param>
    protected override void Generate(RenameTableOperation operation, IModel? model, MigrationCommandListBuilder builder)
    {
        if (operation.NewName != null
            && operation.NewName != operation.Name)
        {
            builder
                .Append("ALTER TABLE ")
                .Append(Dependencies.SqlGenerationHelper.DelimitIdentifier(operation.Name))
                .Append(" RENAME TO ")
                .Append(Dependencies.SqlGenerationHelper.DelimitIdentifier(operation.NewName))
                .AppendLine(Dependencies.SqlGenerationHelper.StatementTerminator)
                .EndCommand();
        }
    }

    /// <summary>
    ///     Builds commands for the given <see cref="RenameTableOperation" />
    ///     by making calls on the given <see cref="MigrationCommandListBuilder" />.
    /// </summary>
    /// <param name="operation">The operation.</param>
    /// <param name="model">The target model which may be <see langword="null" /> if the operations exist without a model.</param>
    /// <param name="builder">The command builder to use to build the commands.</param>
    protected override void Generate(RenameColumnOperation operation, IModel? model, MigrationCommandListBuilder builder)
        => builder
            .Append("ALTER TABLE ")
            .Append(Dependencies.SqlGenerationHelper.DelimitIdentifier(operation.Table))
            .Append(" RENAME COLUMN ")
            .Append(Dependencies.SqlGenerationHelper.DelimitIdentifier(operation.Name))
            .Append(" TO ")
            .Append(Dependencies.SqlGenerationHelper.DelimitIdentifier(operation.NewName))
            .AppendLine(Dependencies.SqlGenerationHelper.StatementTerminator)
            .EndCommand();

    /// <summary>
    ///     Builds commands for the given <see cref="CreateTableOperation" /> by making calls on the given
    ///     <see cref="MigrationCommandListBuilder" />.
    /// </summary>
    /// <param name="operation">The operation.</param>
    /// <param name="model">The target model which may be <see langword="null" /> if the operations exist without a model.</param>
    /// <param name="builder">The command builder to use to build the commands.</param>
    /// <param name="terminate">Indicates whether or not to terminate the command after generating SQL for the operation.</param>
    protected override void Generate(
        CreateTableOperation operation,
        IModel? model,
        MigrationCommandListBuilder builder,
        bool terminate = true)
    {
        var spatialiteColumns = new Stack<AddColumnOperation>();
        for (var i = operation.Columns.Count - 1; i >= 0; i--)
        {
            var addColumnOperation = operation.Columns[i];

            if (IsSpatialiteColumn(addColumnOperation, model))
            {
                spatialiteColumns.Push(addColumnOperation);
                operation.Columns.RemoveAt(i);
            }
        }

        // Lifts a primary key definition into the typename.
        // This handles the quirks of creating integer primary keys using autoincrement, not default rowid behavior.
        if (operation.PrimaryKey?.Columns.Length == 1)
        {
            var columnOp = operation.Columns.FirstOrDefault(o => o.Name == operation.PrimaryKey.Columns[0]);
            if (columnOp != null)
            {
                columnOp.AddAnnotation(SqliteAnnotationNames.InlinePrimaryKey, true);
                if (!string.IsNullOrEmpty(operation.PrimaryKey.Name))
                {
                    columnOp.AddAnnotation(SqliteAnnotationNames.InlinePrimaryKeyName, operation.PrimaryKey.Name);
                }

                operation.PrimaryKey = null;
            }
        }

        builder
            .Append("CREATE TABLE ")
            .Append(Dependencies.SqlGenerationHelper.DelimitIdentifier(operation.Name, operation.Schema))
            .AppendLine(" (");

        using (builder.Indent())
        {
            if (!string.IsNullOrEmpty(operation.Comment))
            {
                builder
                    .AppendLines(Dependencies.SqlGenerationHelper.GenerateComment(operation.Comment))
                    .AppendLine();
            }

            CreateTableColumns(operation, model, builder);
            CreateTableConstraints(operation, model, builder);
            builder.AppendLine();
        }

        builder.Append(")");

        if (spatialiteColumns.Any())
        {
            builder.AppendLine(Dependencies.SqlGenerationHelper.StatementTerminator);

            while (spatialiteColumns.TryPop(out var spatialiteColumn))
            {
                Generate(spatialiteColumn, model, builder, spatialiteColumns.Any() || terminate);
            }
        }
        else if (terminate)
        {
            builder.AppendLine(Dependencies.SqlGenerationHelper.StatementTerminator);
            EndStatement(builder);
        }
    }

    /// <summary>
    ///     Generates a SQL fragment for the column definitions in a <see cref="CreateTableOperation" />.
    /// </summary>
    /// <param name="operation">The operation.</param>
    /// <param name="model">The target model which may be <see langword="null" /> if the operations exist without a model.</param>
    /// <param name="builder">The command builder to use to add the SQL fragment.</param>
    protected override void CreateTableColumns(
        CreateTableOperation operation,
        IModel? model,
        MigrationCommandListBuilder builder)
    {
        if (operation.Columns.All(c => string.IsNullOrEmpty(c.Comment)))
        {
            base.CreateTableColumns(operation, model, builder);
        }
        else
        {
            CreateTableColumnsWithComments(operation, model, builder);
        }
    }

    private void CreateTableColumnsWithComments(
        CreateTableOperation operation,
        IModel? model,
        MigrationCommandListBuilder builder)
    {
        for (var i = 0; i < operation.Columns.Count; i++)
        {
            var column = operation.Columns[i];

            if (i > 0)
            {
                builder.AppendLine();
            }

            if (!string.IsNullOrEmpty(column.Comment))
            {
                builder.AppendLines(Dependencies.SqlGenerationHelper.GenerateComment(column.Comment));
            }

            ColumnDefinition(column, model, builder);

            if (i != operation.Columns.Count - 1)
            {
                builder.AppendLine(",");
            }
        }
    }

    /// <summary>
    ///     Generates a SQL fragment for a column definition for the given column metadata.
    /// </summary>
    /// <param name="schema">The schema that contains the table, or <see langword="null" /> to use the default schema.</param>
    /// <param name="table">The table that contains the column.</param>
    /// <param name="name">The column name.</param>
    /// <param name="operation">The column metadata.</param>
    /// <param name="model">The target model which may be <see langword="null" /> if the operations exist without a model.</param>
    /// <param name="builder">The command builder to use to add the SQL fragment.</param>
    protected override void ColumnDefinition(
        string? schema,
        string table,
        string name,
        ColumnOperation operation,
        IModel? model,
        MigrationCommandListBuilder builder)
    {
        base.ColumnDefinition(schema, table, name, operation, model, builder);

        var inlinePk = operation[SqliteAnnotationNames.InlinePrimaryKey] as bool?;
        if (inlinePk == true)
        {
            var inlinePkName = operation[
                SqliteAnnotationNames.InlinePrimaryKeyName] as string;
            if (!string.IsNullOrEmpty(inlinePkName))
            {
                builder
                    .Append(" CONSTRAINT ")
                    .Append(Dependencies.SqlGenerationHelper.DelimitIdentifier(inlinePkName));
            }

            builder.Append(" PRIMARY KEY");
            var autoincrement = operation[SqliteAnnotationNames.Autoincrement] as bool?
                // NB: Migrations scaffolded with version 1.0.0 don't have the prefix. See #6461
                ?? operation[SqliteAnnotationNames.LegacyAutoincrement] as bool?;
            if (autoincrement == true)
            {
                builder.Append(" AUTOINCREMENT");
            }
        }
    }

    #region Invalid migration operations

    /// <summary>
    ///     Throws <see cref="NotSupportedException" /> since this operation requires table rebuilds, which
    ///     are not yet supported.
    /// </summary>
    /// <param name="operation">The operation.</param>
    /// <param name="model">The target model which may be <see langword="null" /> if the operations exist without a model.</param>
    /// <param name="builder">The command builder to use to build the commands.</param>
    /// <param name="terminate">Indicates whether or not to terminate the command after generating SQL for the operation.</param>
    protected override void Generate(
        AddForeignKeyOperation operation,
        IModel? model,
        MigrationCommandListBuilder builder,
        bool terminate = true)
        => throw new NotSupportedException(
            SqliteStrings.InvalidMigrationOperation(operation.GetType().ShortDisplayName()));

    /// <summary>
    ///     Throws <see cref="NotSupportedException" /> since this operation requires table rebuilds, which
    ///     are not yet supported.
    /// </summary>
    /// <param name="operation">The operation.</param>
    /// <param name="model">The target model which may be <see langword="null" /> if the operations exist without a model.</param>
    /// <param name="builder">The command builder to use to build the commands.</param>
    /// <param name="terminate">Indicates whether or not to terminate the command after generating SQL for the operation.</param>
    protected override void Generate(
        AddPrimaryKeyOperation operation,
        IModel? model,
        MigrationCommandListBuilder builder,
        bool terminate = true)
        => throw new NotSupportedException(
            SqliteStrings.InvalidMigrationOperation(operation.GetType().ShortDisplayName()));

    /// <summary>
    ///     Throws <see cref="NotSupportedException" /> since this operation requires table rebuilds, which
    ///     are not yet supported.
    /// </summary>
    /// <param name="operation">The operation.</param>
    /// <param name="model">The target model which may be <see langword="null" /> if the operations exist without a model.</param>
    /// <param name="builder">The command builder to use to build the commands.</param>
    protected override void Generate(AddUniqueConstraintOperation operation, IModel? model, MigrationCommandListBuilder builder)
        => throw new NotSupportedException(
            SqliteStrings.InvalidMigrationOperation(operation.GetType().ShortDisplayName()));

    /// <summary>
    ///     Throws <see cref="NotSupportedException" /> since this operation requires table rebuilds, which
    ///     are not yet supported.
    /// </summary>
    /// <param name="operation">The operation.</param>
    /// <param name="model">The target model which may be <see langword="null" /> if the operations exist without a model.</param>
    /// <param name="builder">The command builder to use to build the commands.</param>
    protected override void Generate(AddCheckConstraintOperation operation, IModel? model, MigrationCommandListBuilder builder)
        => throw new NotSupportedException(
            SqliteStrings.InvalidMigrationOperation(operation.GetType().ShortDisplayName()));

    /// <summary>
    ///     Throws <see cref="NotSupportedException" /> since this operation requires table rebuilds, which
    ///     are not yet supported.
    /// </summary>
    /// <param name="operation">The operation.</param>
    /// <param name="model">The target model which may be <see langword="null" /> if the operations exist without a model.</param>
    /// <param name="builder">The command builder to use to build the commands.</param>
    /// <param name="terminate">Indicates whether or not to terminate the command after generating SQL for the operation.</param>
    protected override void Generate(
        DropColumnOperation operation,
        IModel? model,
        MigrationCommandListBuilder builder,
        bool terminate = true)
        => throw new NotSupportedException(
            SqliteStrings.InvalidMigrationOperation(operation.GetType().ShortDisplayName()));

    /// <summary>
    ///     Throws <see cref="NotSupportedException" /> since this operation requires table rebuilds, which
    ///     are not yet supported.
    /// </summary>
    /// <param name="operation">The operation.</param>
    /// <param name="model">The target model which may be <see langword="null" /> if the operations exist without a model.</param>
    /// <param name="builder">The command builder to use to build the commands.</param>
    /// <param name="terminate">Indicates whether or not to terminate the command after generating SQL for the operation.</param>
    protected override void Generate(
        DropForeignKeyOperation operation,
        IModel? model,
        MigrationCommandListBuilder builder,
        bool terminate = true)
        => throw new NotSupportedException(
            SqliteStrings.InvalidMigrationOperation(operation.GetType().ShortDisplayName()));

    /// <summary>
    ///     Throws <see cref="NotSupportedException" /> since this operation requires table rebuilds, which
    ///     are not yet supported.
    /// </summary>
    /// <param name="operation">The operation.</param>
    /// <param name="model">The target model which may be <see langword="null" /> if the operations exist without a model.</param>
    /// <param name="builder">The command builder to use to build the commands.</param>
    /// <param name="terminate">Indicates whether or not to terminate the command after generating SQL for the operation.</param>
    protected override void Generate(
        DropPrimaryKeyOperation operation,
        IModel? model,
        MigrationCommandListBuilder builder,
        bool terminate = true)
        => throw new NotSupportedException(
            SqliteStrings.InvalidMigrationOperation(operation.GetType().ShortDisplayName()));

    /// <summary>
    ///     Throws <see cref="NotSupportedException" /> since this operation requires table rebuilds, which
    ///     are not yet supported.
    /// </summary>
    /// <param name="operation">The operation.</param>
    /// <param name="model">The target model which may be <see langword="null" /> if the operations exist without a model.</param>
    /// <param name="builder">The command builder to use to build the commands.</param>
    protected override void Generate(DropUniqueConstraintOperation operation, IModel? model, MigrationCommandListBuilder builder)
        => throw new NotSupportedException(
            SqliteStrings.InvalidMigrationOperation(operation.GetType().ShortDisplayName()));

    /// <summary>
    ///     Throws <see cref="NotSupportedException" /> since this operation requires table rebuilds, which
    ///     are not yet supported.
    /// </summary>
    /// <param name="operation">The operation.</param>
    /// <param name="model">The target model which may be <see langword="null" /> if the operations exist without a model.</param>
    /// <param name="builder">The command builder to use to build the commands.</param>
    protected override void Generate(DropCheckConstraintOperation operation, IModel? model, MigrationCommandListBuilder builder)
        => throw new NotSupportedException(
            SqliteStrings.InvalidMigrationOperation(operation.GetType().ShortDisplayName()));

    /// <summary>
    ///     Throws <see cref="NotSupportedException" /> since this operation requires table rebuilds, which
    ///     are not yet supported.
    /// </summary>
    /// <param name="operation">The operation.</param>
    /// <param name="model">The target model which may be <see langword="null" /> if the operations exist without a model.</param>
    /// <param name="builder">The command builder to use to build the commands.</param>
    protected override void Generate(AlterColumnOperation operation, IModel? model, MigrationCommandListBuilder builder)
        => throw new NotSupportedException(
            SqliteStrings.InvalidMigrationOperation(operation.GetType().ShortDisplayName()));

    /// <summary>
    ///     Generates a SQL fragment for a computed column definition for the given column metadata.
    /// </summary>
    /// <param name="schema">The schema that contains the table, or <see langword="null" /> to use the default schema.</param>
    /// <param name="table">The table that contains the column.</param>
    /// <param name="name">The column name.</param>
    /// <param name="operation">The column metadata.</param>
    /// <param name="model">The target model which may be <see langword="null" /> if the operations exist without a model.</param>
    /// <param name="builder">The command builder to use to add the SQL fragment.</param>
    protected override void ComputedColumnDefinition(
        string? schema,
        string table,
        string name,
        ColumnOperation operation,
        IModel? model,
        MigrationCommandListBuilder builder)
    {
        builder.Append(Dependencies.SqlGenerationHelper.DelimitIdentifier(name));

        builder
            .Append(" AS (")
            .Append(operation.ComputedColumnSql!)
            .Append(")");

        if (operation.IsStored == true)
        {
            builder.Append(" STORED");
        }

        if (operation.Collation != null)
        {
            builder
                .Append(" COLLATE ")
                .Append(Dependencies.SqlGenerationHelper.DelimitIdentifier(operation.Collation));
        }
    }

    #endregion

    #region Ignored schema operations

    /// <summary>
    ///     Ignored, since schemas are not supported by SQLite and are silently ignored to improve testing compatibility.
    /// </summary>
    /// <param name="operation">The operation.</param>
    /// <param name="model">The target model which may be <see langword="null" /> if the operations exist without a model.</param>
    /// <param name="builder">The command builder to use to build the commands.</param>
    protected override void Generate(EnsureSchemaOperation operation, IModel? model, MigrationCommandListBuilder builder)
    {
    }

    /// <summary>
    ///     Ignored, since schemas are not supported by SQLite and are silently ignored to improve testing compatibility.
    /// </summary>
    /// <param name="operation">The operation.</param>
    /// <param name="model">The target model which may be <see langword="null" /> if the operations exist without a model.</param>
    /// <param name="builder">The command builder to use to build the commands.</param>
    protected override void Generate(DropSchemaOperation operation, IModel? model, MigrationCommandListBuilder builder)
    {
    }

    #endregion

    #region Sequences not supported

    /// <summary>
    ///     Throws <see cref="NotSupportedException" /> since SQLite does not support sequences.
    /// </summary>
    /// <param name="operation">The operation.</param>
    /// <param name="model">The target model which may be <see langword="null" /> if the operations exist without a model.</param>
    /// <param name="builder">The command builder to use to build the commands.</param>
    protected override void Generate(RestartSequenceOperation operation, IModel? model, MigrationCommandListBuilder builder)
        => throw new NotSupportedException(SqliteStrings.SequencesNotSupported);

    /// <summary>
    ///     Throws <see cref="NotSupportedException" /> since SQLite does not support sequences.
    /// </summary>
    /// <param name="operation">The operation.</param>
    /// <param name="model">The target model which may be <see langword="null" /> if the operations exist without a model.</param>
    /// <param name="builder">The command builder to use to build the commands.</param>
    protected override void Generate(CreateSequenceOperation operation, IModel? model, MigrationCommandListBuilder builder)
        => throw new NotSupportedException(SqliteStrings.SequencesNotSupported);

    /// <summary>
    ///     Throws <see cref="NotSupportedException" /> since SQLite does not support sequences.
    /// </summary>
    /// <param name="operation">The operation.</param>
    /// <param name="model">The target model which may be <see langword="null" /> if the operations exist without a model.</param>
    /// <param name="builder">The command builder to use to build the commands.</param>
    protected override void Generate(RenameSequenceOperation operation, IModel? model, MigrationCommandListBuilder builder)
        => throw new NotSupportedException(SqliteStrings.SequencesNotSupported);

    /// <summary>
    ///     Throws <see cref="NotSupportedException" /> since SQLite does not support sequences.
    /// </summary>
    /// <param name="operation">The operation.</param>
    /// <param name="model">The target model which may be <see langword="null" /> if the operations exist without a model.</param>
    /// <param name="builder">The command builder to use to build the commands.</param>
    protected override void Generate(AlterSequenceOperation operation, IModel? model, MigrationCommandListBuilder builder)
        => throw new NotSupportedException(SqliteStrings.SequencesNotSupported);

    /// <summary>
    ///     Throws <see cref="NotSupportedException" /> since SQLite does not support sequences.
    /// </summary>
    /// <param name="operation">The operation.</param>
    /// <param name="model">The target model which may be <see langword="null" /> if the operations exist without a model.</param>
    /// <param name="builder">The command builder to use to build the commands.</param>
    protected override void Generate(DropSequenceOperation operation, IModel? model, MigrationCommandListBuilder builder)
        => throw new NotSupportedException(SqliteStrings.SequencesNotSupported);

    #endregion

    private static bool RequiresBackfill(AlterColumnOperation operation)
        => operation is { IsNullable: false, OldColumn.IsNullable: true };

    // See https://www.sqlite.org/datatype3.html#determination_of_column_affinity
    private SqliteAffinity? GetAffinity(ColumnOperation column)
    {
        var storeType = column.ColumnType ?? Dependencies.TypeMappingSource.FindMapping(column.ClrType)?.StoreType;
        if (storeType == null)
        {
            return null;
        }

        return storeType.Contains("INT", StringComparison.OrdinalIgnoreCase)
            ? SqliteAffinity.Integer
            : storeType.Contains("CHAR", StringComparison.OrdinalIgnoreCase)
            || storeType.Contains("CLOB", StringComparison.OrdinalIgnoreCase)
            || storeType.Contains("TEXT", StringComparison.OrdinalIgnoreCase)
                ? SqliteAffinity.Text
                : storeType.Contains("BLOB", StringComparison.OrdinalIgnoreCase)
                || storeType.Length == 0
                    ? SqliteAffinity.Blob
                    : storeType.Contains("REAL", StringComparison.OrdinalIgnoreCase)
                    || storeType.Contains("FLOA", StringComparison.OrdinalIgnoreCase)
                    || storeType.Contains("DOUB", StringComparison.OrdinalIgnoreCase)
                        ? SqliteAffinity.Real
                        : SqliteAffinity.Numeric;
    }

    private enum SqliteAffinity
    {
        Integer,
        Text,
        Blob,
        Real,
        Numeric
    }

    private string GenerateSqlLiteral(IColumn column, object value)
        => ((column.StoreType == null
                    ? null
                    : Dependencies.TypeMappingSource.FindMapping(value.GetType(), column.StoreType))
                ?? Dependencies.TypeMappingSource.GetMappingForValue(value))
            .GenerateSqlLiteral(value);

    private sealed class RebuildContext
    {
        // SQLite compares column and index names case-insensitively, so the names tracked here are compared the same way
        private static readonly IEqualityComparer<string> NameComparer = SqliteIdentifierComparer.Instance;

        public ICollection<MigrationOperation> OperationsToReplace { get; } = [];

        public IDictionary<string, AddColumnOperation> AddColumnsDeferred { get; } =
            new Dictionary<string, AddColumnOperation>(NameComparer);

        public ICollection<string> DropColumnsDeferred { get; } = new HashSet<string>(NameComparer);

        public readonly IDictionary<string, AlterColumnOperation> AlterColumnsDeferred =
            new Dictionary<string, AlterColumnOperation>(NameComparer);

        // Maps the name of a column after the rebuild to the name of the column in the original table that it's copied from
        public readonly IDictionary<string, string> RenameColumnsDeferred = new Dictionary<string, string>(NameComparer);

        public ICollection<string> CreateIndexesDeferred { get; } = new HashSet<string>(NameComparer);

        // Columns whose values the rebuild can't produce by copying them from the original table: columns made computed, or whose
        // computed SQL changed, and columns whose type affinity changed more than once
        public ISet<string> ColumnsWithUnsupportedAlterations { get; } = new HashSet<string>(NameComparer);

        // The number of times each altered column's type affinity changed
        public IDictionary<string, int> ColumnAffinityChanges { get; } = new Dictionary<string, int>(NameComparer);

        // Computed columns added in the rebuild that haven't been made ordinary columns yet
        public ISet<AddColumnOperation> PendingComputedColumns { get; } = new HashSet<AddColumnOperation>();

        // Computed columns added in the rebuild whose SQL can't be evaluated against the original table, because a column it may
        // refer to has a different name or different values there than when the computed column was made an ordinary column
        public ISet<AddColumnOperation> UnsupportedComputedColumns { get; } = new HashSet<AddColumnOperation>();
        public ICollection<MigrationOperation> OperationsToWarnFor { get; } = [];

        public static bool Intersects(IEnumerable<string> left, IEnumerable<string> right)
            => left.Intersect(right, NameComparer).Any();

        // Whether the index refers to a column that only gets its name in the rebuild. The index's filter may refer to any column.
        public bool RequiresRebuild(CreateIndexOperation createIndexOperation)
            => Intersects(AddColumnsDeferred.Keys, createIndexOperation.Columns)
                || Intersects(RenameColumnsDeferred.Keys, createIndexOperation.Columns)
                || (createIndexOperation.Filter != null && (AddColumnsDeferred.Count > 0 || RenameColumnsDeferred.Count > 0));

        // Whether a column other than the given one has a different name or different values in the original table than it has
        // at this point of the migration
        public bool HasPendingValueChanges(string except)
            => AddColumnsDeferred.Keys.Any(c => !NameComparer.Equals(c, except))
                || RenameColumnsDeferred.Keys.Any(c => !NameComparer.Equals(c, except))
                || AlterColumnsDeferred.Any(a => !NameComparer.Equals(a.Key, except) && RequiresBackfill(a.Value))
                || ColumnAffinityChanges.Any(c => !NameComparer.Equals(c.Key, except) && c.Value > 0)
                || ColumnsWithUnsupportedAlterations.Any(c => !NameComparer.Equals(c, except));

        public AddColumnOperation? FindAddColumnDeferred(string name)
            => AddColumnsDeferred.TryGetValue(name, out var addColumnOperation) ? addColumnOperation : null;

        public void InvalidatePendingComputedColumns(AddColumnOperation? except = null)
        {
            foreach (var pendingComputedColumn in PendingComputedColumns)
            {
                if (pendingComputedColumn != except)
                {
                    UnsupportedComputedColumns.Add(pendingComputedColumn);
                }
            }
        }
    }

    /// <summary>
    ///     Compares identifiers the way SQLite does: case-insensitively for ASCII letters only
    /// </summary>
    private sealed class SqliteIdentifierComparer : IEqualityComparer<string>
    {
        public static readonly SqliteIdentifierComparer Instance = new();

        private SqliteIdentifierComparer()
        {
        }

        public bool Equals(string? x, string? y)
        {
            if (ReferenceEquals(x, y))
            {
                return true;
            }

            if (x is null
                || y is null
                || x.Length != y.Length)
            {
                return false;
            }

            for (var i = 0; i < x.Length; i++)
            {
                if (ToLowerAscii(x[i]) != ToLowerAscii(y[i]))
                {
                    return false;
                }
            }

            return true;
        }

        public int GetHashCode(string obj)
        {
            var hash = new HashCode();
            foreach (var c in obj)
            {
                hash.Add(ToLowerAscii(c));
            }

            return hash.ToHashCode();
        }

        private static char ToLowerAscii(char c)
            => char.IsAsciiLetterUpper(c) ? (char)(c | 0x20) : c;
    }
}
