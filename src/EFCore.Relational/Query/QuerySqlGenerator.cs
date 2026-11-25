// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore.Query.Internal;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage.Internal;

namespace Microsoft.EntityFrameworkCore.Query;

/// <summary>
///     <para>
///         A query SQL generator to get <see cref="IRelationalCommand" /> for given <see cref="SelectExpression" />.
///     </para>
///     <para>
///         This type is typically used by database providers (and other extensions). It is generally
///         not used in application code.
///     </para>
/// </summary>
/// <param name="dependencies">Parameter object containing dependencies for this class.</param>
public class QuerySqlGenerator(QuerySqlGeneratorDependencies dependencies) : ExpressionVisitor
{
    private readonly IRelationalCommandBuilderFactory _relationalCommandBuilderFactory = dependencies.RelationalCommandBuilderFactory;
    private readonly ISqlGenerationHelper _sqlGenerationHelper = dependencies.SqlGenerationHelper;
    private readonly HashSet<string> _parameterNames = [];
    private IRelationalCommandBuilder _relationalCommandBuilder = default!;
    private DbContext? _conversionContext;
    private Dictionary<SelectExpression, string>? _commonTableNames;

    /// <summary>
    ///     Relational provider-specific dependencies for this service.
    /// </summary>
    protected virtual QuerySqlGeneratorDependencies Dependencies { get; } = dependencies;

    /// <summary>
    ///     Gets the context to use for value conversion while generating SQL, if available.
    /// </summary>
    protected virtual DbContext? ConversionContext
        => _conversionContext;

    internal IRelationalCommand GetCommand(Expression queryExpression, DbContext? context = null)
    {
        var previousContext = _conversionContext;
        _conversionContext = context;
        try
        {
            return GetCommand(queryExpression);
        }
        finally
        {
            _conversionContext = previousContext;
        }
    }

    /// <summary>
    ///     Gets a relational command for a query expression.
    /// </summary>
    /// <param name="queryExpression">A query expression to print in command text.</param>
    /// <returns>A relational command with a SQL represented by the query expression.</returns>
    public virtual IRelationalCommand GetCommand(Expression queryExpression)
    {
        _relationalCommandBuilder = _relationalCommandBuilderFactory.Create();
        _commonTableNames = null;

        GenerateRootCommand(queryExpression);

        return _relationalCommandBuilder.Build();
    }

    /// <summary>
    ///     Generates the command for the given top-level query expression. This allows providers to intercept if an expression
    ///     requires different processing when it is at top-level.
    /// </summary>
    /// <param name="queryExpression">A query expression to print in command.</param>
    protected virtual void GenerateRootCommand(Expression queryExpression)
    {
        switch (queryExpression)
        {
            case SelectExpression selectExpression:
                GenerateTagsHeaderComment(selectExpression.Tags);
                GenerateCommonTables(selectExpression);

                if (selectExpression.IsNonComposedFromSql())
                {
                    GenerateFromSql((FromSqlExpression)selectExpression.Tables[0]);
                }
                else
                {
                    VisitSelect(selectExpression);
                }

                break;

            case UpdateExpression updateExpression:
                GenerateTagsHeaderComment(updateExpression.Tags);
                GenerateCommonTables(updateExpression);
                VisitUpdate(updateExpression);
                break;

            case DeleteExpression deleteExpression:
                GenerateTagsHeaderComment(deleteExpression.Tags);
                GenerateCommonTables(deleteExpression);
                VisitDelete(deleteExpression);
                break;

            case MergeExpression mergeExpression:
                GenerateTagsHeaderComment(mergeExpression.Tags);
                VisitMerge(mergeExpression);
                break;

            default:
                base.Visit(queryExpression);
                break;
        }
    }

    /// <summary>
    ///     Generates the WITH clause for all common table expressions (CTEs) referenced anywhere in the given top-level query expression.
    ///     CTEs are always hoisted to the top-level statement, since some databases (e.g. SQL Server) don't support them in subqueries.
    /// </summary>
    /// <param name="queryExpression">The top-level query expression.</param>
    protected virtual void GenerateCommonTables(Expression queryExpression)
    {
        var collector = new CommonTableCollector();
        collector.Visit(queryExpression);

        if (collector.CommonTables.Count == 0)
        {
            return;
        }

        // An unqualified table reference with the same name as a CTE would bind to the CTE instead, so give clashing CTEs another name.
        // References with the same name may still differ (e.g. one projecting more columns), so each distinct definition gets its own CTE.
        var usedNames = collector.UsedNames;
        var definitions = new List<(string Name, string OriginalName, SelectExpression Normalized, SelectExpression Definition)>();
        _commonTableNames = new Dictionary<SelectExpression, string>(ReferenceEqualityComparer.Instance);
        foreach (var (name, select) in collector.CommonTables)
        {
            // Each reference is translated separately, so the same definition can come with different table aliases.
            var normalized = CommonTableAliasNormalizer.Normalize(select);
            var existing = definitions.FindIndex(
                d => string.Equals(d.OriginalName, name, StringComparison.Ordinal) && d.Normalized.Equals(normalized));
            if (existing >= 0)
            {
                _commonTableNames[select] = definitions[existing].Name;
                continue;
            }

            var uniqueName = Uniquifier.Uniquify(name, usedNames, maxLength: int.MaxValue);
            usedNames.Add(uniqueName);
            _commonTableNames[select] = uniqueName;
            definitions.Add((uniqueName, name, normalized, select));
        }

        _relationalCommandBuilder.Append("WITH ");
        var first = true;
        foreach (var (name, _, _, definition) in definitions)
        {
            if (!first)
            {
                _relationalCommandBuilder.AppendLine(",");
            }

            first = false;
            GenerateCommonTable(name, definition);
        }

        _relationalCommandBuilder.AppendLine();
    }

    /// <summary>
    ///     Generates a single common table expression (CTE) definition within the WITH clause.
    /// </summary>
    /// <param name="name">The name of the common table expression.</param>
    /// <param name="definition">The query defining the common table expression.</param>
    protected virtual void GenerateCommonTable(string name, SelectExpression definition)
    {
        _relationalCommandBuilder
            .Append(_sqlGenerationHelper.DelimitIdentifier(name))
            .AppendLine(" AS (");

        // Without an alias, the definition is generated as a plain SELECT instead of a reference to the common table.
        using (_relationalCommandBuilder.Indent())
        {
            Visit(definition.WithAlias(null!));
        }

        _relationalCommandBuilder.AppendLine().Append(")");
    }

    private sealed class CommonTableAliasNormalizer : ExpressionVisitor
    {
        private readonly Dictionary<string, string> _aliases = [];
        private bool _rewriting;

        public static SelectExpression Normalize(SelectExpression select)
        {
            // Aliases are numbered in visiting order, which is the same for definitions differing only in their aliases.
            var normalizer = new CommonTableAliasNormalizer();
            normalizer.Visit(select);
            normalizer._rewriting = true;
            return (SelectExpression)normalizer.Visit(select);
        }

        protected override Expression VisitExtension(Expression node)
        {
            switch (node)
            {
                case TableExpressionBase { Alias: { } alias } table:
                    if (!_rewriting)
                    {
                        _aliases.TryAdd(alias, "t" + _aliases.Count);
                        return base.VisitExtension(node);
                    }

                    return base.VisitExtension(table.WithAlias(_aliases[alias]));

                case ColumnExpression column when _rewriting && _aliases.TryGetValue(column.TableAlias, out var newTableAlias):
                    return new ColumnExpression(column.Name, newTableAlias, column.Type, column.TypeMapping, column.IsNullable);

                default:
                    return base.VisitExtension(node);
            }
        }
    }

    private sealed class CommonTableCollector : ExpressionVisitor
    {
        public List<(string Name, SelectExpression Select)> CommonTables { get; } = [];

        public HashSet<string> UsedNames { get; } = new(StringComparer.OrdinalIgnoreCase);

        [return: NotNullIfNotNull(nameof(node))]
        public override Expression? Visit(Expression? node)
        {
            // A CTE named like a table alias would be ambiguous (e.g. SQL Server's "DELETE FROM [o] FROM ... AS [o]").
            if (node is TableExpressionBase { Alias: { } alias })
            {
                UsedNames.Add(alias);
            }

            switch (node)
            {
                case SelectExpression { CommonTableName: { } name } select:
                    // Visit the definition first, so that CTEs it references are defined before it.
                    base.Visit(node);
                    CommonTables.Add((name, select));
                    return node;

                case TableExpression table:
                    UsedNames.Add(table.Name);
                    return node;

                // Raw SQL can't be parsed, so any identifier in it is treated as a possible table reference.
                case FromSqlExpression fromSql:
                    UsedNames.UnionWith(Regex.Matches(fromSql.Sql, @"[\w@#$]+").Select(m => m.Value));
                    return node;

                // A CTE would shadow a table-valued function with the same name.
                case TableValuedFunctionExpression function:
                    UsedNames.Add(function.Name);
                    return base.Visit(node);

                default:
                    return base.Visit(node);
            }
        }
    }

    /// <summary>
    ///     Generates SQL for a <see cref="MergeExpression" /> (an upsert). The base implementation throws; providers that support merge
    ///     override this to emit provider-specific SQL.
    /// </summary>
    /// <param name="mergeExpression">The merge expression to generate SQL for.</param>
    [Experimental(EFDiagnostics.ExecuteMergeExperimental)]
    protected virtual void VisitMerge(MergeExpression mergeExpression)
        => throw new InvalidOperationException(RelationalStrings.ExecuteMergeNotSupportedByProvider);

    /// <summary>
    ///     The default alias separator.
    /// </summary>
    protected virtual string AliasSeparator
        => " AS ";

    /// <summary>
    ///     The current SQL command builder.
    /// </summary>
    protected virtual IRelationalCommandBuilder Sql
        => _relationalCommandBuilder;

    /// <summary>
    ///     Generates the head comment for tags.
    /// </summary>
    /// <param name="tags">A set of tags to print as comment.</param>
    protected virtual void GenerateTagsHeaderComment(ISet<string> tags)
    {
        if (tags.Count > 0)
        {
            foreach (var tag in tags)
            {
                _relationalCommandBuilder.AppendLines(_sqlGenerationHelper.GenerateComment(tag));
            }

            _relationalCommandBuilder.AppendLine();
        }
    }

    /// <inheritdoc />
    protected override Expression VisitExtension(Expression node)
        => node switch
        {
            ShapedQueryExpression e => e.UpdateQueryExpression(Visit(e.QueryExpression)),
            AggregateFunctionExpression e => VisitAggregateFunction(e),
            AtTimeZoneExpression e => VisitAtTimeZone(e),
            CaseExpression e => VisitCase(e),
            ClrTypeChangeExpression e => VisitClrTypeChange(e),
            CollateExpression e => VisitCollate(e),
            ColumnExpression e => VisitColumn(e),
            CrossApplyExpression e => VisitCrossApply(e),
            CrossJoinExpression e => VisitCrossJoin(e),
            DeleteExpression e => VisitDelete(e),
            DistinctExpression e => VisitDistinct(e),
            ExceptExpression e => VisitExcept(e),
            ExistsExpression e => VisitExists(e),
            FromSqlExpression e => VisitFromSql(e),
            InExpression e => VisitIn(e),
            IntersectExpression e => VisitIntersect(e),
            InnerJoinExpression e => VisitInnerJoin(e),
            LeftJoinExpression e => VisitLeftJoin(e),
            LikeExpression e => VisitLike(e),
            OrderingExpression e => VisitOrdering(e),
            OuterApplyExpression e => VisitOuterApply(e),
            ProjectionExpression e => VisitProjection(e),
            TableValuedFunctionExpression e => VisitTableValuedFunction(e),
            RightJoinExpression e => VisitRightJoin(e),
            FullJoinExpression e => VisitFullJoin(e),
            RowNumberExpression e => VisitRowNumber(e),
            DenseRankExpression e => VisitDenseRank(e),
            GroupingSetsExpression e => VisitGroupingSets(e),
            RowValueExpression e => VisitRowValue(e),
            ScalarSubqueryExpression e => VisitScalarSubquery(e),
            SelectExpression e => VisitSelect(e),
            SqlBinaryExpression e => VisitSqlBinary(e),
            SqlConstantExpression e => VisitSqlConstant(e),
            SqlFragmentExpression e => VisitSqlFragment(e),
            SqlFunctionExpression e => VisitSqlFunction(e),
            SqlParameterExpression e => VisitSqlParameter(e),
            SqlUnaryExpression e => VisitSqlUnary(e),
            TableExpression e => VisitTable(e),
            UnionExpression e => VisitUnion(e),
            UpdateExpression e => VisitUpdate(e),
            JsonScalarExpression e => VisitJsonScalar(e),
            ValuesExpression e => VisitValues(e),
#pragma warning disable EF9001 // Window function support is experimental
            WindowFunctionExpression e => VisitWindowFunction(e),
#pragma warning restore EF9001

            _ => throw new InvalidOperationException(
                RelationalStrings.UnhandledExpressionInVisitor(node, node.GetType(), nameof(QuerySqlGenerator))),
        };

    /// <summary>
    ///     Generates SQL for a CLR type change expression. The type change has no SQL representation,
    ///     so only the operand is generated.
    /// </summary>
    /// <param name="clrTypeChangeExpression">The expression for which to generate SQL.</param>
    protected virtual Expression VisitClrTypeChange(ClrTypeChangeExpression clrTypeChangeExpression)
    {
        Visit(clrTypeChangeExpression.Operand);

        return clrTypeChangeExpression;
    }

    /// <summary>
    ///     Generates SQL for an arbitrary fragment.
    /// </summary>
    /// <param name="sqlFragmentExpression">The <see cref="SqlFragmentExpression" /> for which to generate SQL.</param>
    protected virtual Expression VisitSqlFragment(SqlFragmentExpression sqlFragmentExpression)
    {
        _relationalCommandBuilder.Append(sqlFragmentExpression.Sql);

        return sqlFragmentExpression;
    }

    private static bool TryUnwrapBareSetOperation(SelectExpression selectExpression, [NotNullWhen(true)] out SetOperationBase? setOperation)
    {
        if (selectExpression is
            {
                Tables: [SetOperationBase s],
                Predicate: null,
                Orderings: [],
                Offset: null,
                Limit: null,
                IsDistinct: false,
                Having: null,
                GroupBy: []
            }
            && selectExpression.Projection.Count == s.Source1.Projection.Count
            && selectExpression.Projection.Select((pe, index) => pe.Expression is ColumnExpression column
                    && column.TableAlias == s.Alias
                    && column.Name == s.Source1.Projection[index].Alias)
                .All(e => e))
        {
            setOperation = s;
            return true;
        }

        setOperation = null;
        return false;
    }

    /// <summary>
    ///     Generates SQL for a DELETE expression
    /// </summary>
    /// <param name="deleteExpression">The <see cref="DeleteExpression" /> for which to generate SQL.</param>
    protected virtual Expression VisitDelete(DeleteExpression deleteExpression)
    {
        var selectExpression = deleteExpression.SelectExpression;

        if (selectExpression is
            {
                Tables: [var table],
                GroupBy: [],
                Having: null,
                Projection: [],
                Orderings: [],
                Offset: null,
                Limit: null
            }
            && table.Equals(deleteExpression.Table))
        {
            _relationalCommandBuilder.Append("DELETE FROM ");
            Visit(deleteExpression.Table);

            if (selectExpression.Predicate != null)
            {
                _relationalCommandBuilder.AppendLine().Append("WHERE ");
                Visit(selectExpression.Predicate);
            }

            return deleteExpression;
        }

        throw new InvalidOperationException(
            RelationalStrings.ExecuteOperationWithUnsupportedOperatorInSqlGeneration(
                nameof(EntityFrameworkQueryableExtensions.ExecuteDelete)));
    }

    /// <summary>
    ///     Generates SQL for a SELECT expression.
    /// </summary>
    /// <param name="selectExpression">The <see cref="SelectExpression" /> for which to generate SQL.</param>
    protected virtual Expression VisitSelect(SelectExpression selectExpression)
    {
        if (_commonTableNames?.TryGetValue(selectExpression, out var commonTableName) == true)
        {
            _relationalCommandBuilder
                .Append(_sqlGenerationHelper.DelimitIdentifier(commonTableName))
                .Append(AliasSeparator)
                .Append(_sqlGenerationHelper.DelimitIdentifier(selectExpression.Alias!));

            return selectExpression;
        }

        IDisposable? subQueryIndent = null;
        if (selectExpression.Alias != null)
        {
            _relationalCommandBuilder.AppendLine("(");
            subQueryIndent = _relationalCommandBuilder.Indent();
        }

        if (!TryGenerateWithoutWrappingSelect(selectExpression))
        {
            _relationalCommandBuilder.Append("SELECT ");

            if (selectExpression.IsDistinct)
            {
                _relationalCommandBuilder.Append("DISTINCT ");
            }

            GenerateTop(selectExpression);
            GenerateProjection(selectExpression);
            GenerateFrom(selectExpression);

            if (selectExpression.Predicate != null)
            {
                _relationalCommandBuilder.AppendLine().Append("WHERE ");

                Visit(selectExpression.Predicate);
            }

            if (selectExpression.GroupBy.Count > 0)
            {
                _relationalCommandBuilder.AppendLine().Append("GROUP BY ");

                GenerateList(selectExpression.GroupBy, e => Visit(e));
            }

            if (selectExpression.Having != null)
            {
                _relationalCommandBuilder.AppendLine().Append("HAVING ");

                Visit(selectExpression.Having);
            }

            GenerateOrderings(selectExpression);
            GenerateLimitOffset(selectExpression);
        }

        if (selectExpression.Alias != null)
        {
            subQueryIndent!.Dispose();

            _relationalCommandBuilder.AppendLine()
                .Append(")")
                .Append(AliasSeparator)
                .Append(_sqlGenerationHelper.DelimitIdentifier(selectExpression.Alias));
        }

        return selectExpression;
    }

    /// <summary>
    ///     If possible, generates the expression contained within the provided <paramref name="selectExpression" /> without the wrapping
    ///     SELECT. This can be done for set operations and VALUES, which can appear as top-level statements without needing to be wrapped
    ///     in SELECT.
    /// </summary>
    protected virtual bool TryGenerateWithoutWrappingSelect(SelectExpression selectExpression)
    {
        if (TryUnwrapBareSetOperation(selectExpression, out var setOperation))
        {
            GenerateSetOperation(setOperation);
            return true;
        }

        if (selectExpression is
            {
                Tables: [ValuesExpression valuesExpression],
                Offset: null,
                Limit: null,
                IsDistinct: false,
                Predicate: null,
                Having: null,
                Orderings.Count: 0,
                GroupBy.Count: 0,
            }
            && selectExpression.Projection.Count == valuesExpression.ColumnNames.Count
            && selectExpression.Projection.Select((pe, index) => pe.Expression is ColumnExpression column
                    && column.Name == valuesExpression.ColumnNames[index])
                .All(e => e))
        {
            GenerateValues(valuesExpression);
            return true;
        }

        return false;
    }

    /// <summary>
    ///     Generates SQL for a pseudo FROM clause. This is required by some providers when a query has no actual FROM clause.
    /// </summary>
    protected virtual void GeneratePseudoFromClause()
    {
    }

    /// <summary>
    ///     Generates SQL for an empty projection for a SELECT expression. This is typically a single <c>1</c> literal, but can be
    ///     overridden for providers which require a different format.
    /// </summary>
    /// <param name="selectExpression">SelectExpression for which the empty projection will be generated.</param>
    protected virtual void GenerateEmptyProjection(SelectExpression selectExpression)
        => _relationalCommandBuilder.Append("1");

    /// <summary>
    ///     Generates SQL for a single projection in a SELECT expression.
    /// </summary>
    /// <param name="projectionExpression">The <see cref="ProjectionExpression" /> for which to generate SQL.</param>
    protected virtual Expression VisitProjection(ProjectionExpression projectionExpression)
    {
        Visit(projectionExpression.Expression);

        // ClrTypeChangeExpression doesn't affect the generated SQL, so look through it when checking whether the alias is redundant
        var projectedExpression = projectionExpression.Expression;
        while (projectedExpression is ClrTypeChangeExpression clrTypeChangeExpression)
        {
            projectedExpression = clrTypeChangeExpression.Operand;
        }

        if (projectionExpression.Alias != string.Empty
            && !(projectedExpression is ColumnExpression column && column.Name == projectionExpression.Alias))
        {
            _relationalCommandBuilder
                .Append(AliasSeparator)
                .Append(_sqlGenerationHelper.DelimitIdentifier(projectionExpression.Alias));
        }

        return projectionExpression;
    }

    /// <summary>
    ///     Generates SQL for a function invocation.
    /// </summary>
    /// <param name="sqlFunctionExpression">The <see cref="SqlFunctionExpression" /> for which to generate SQL.</param>
    protected virtual Expression VisitSqlFunction(SqlFunctionExpression sqlFunctionExpression)
    {
        if (sqlFunctionExpression.IsBuiltIn)
        {
            if (sqlFunctionExpression.Instance != null)
            {
                Visit(sqlFunctionExpression.Instance);
                _relationalCommandBuilder.Append(".");
            }

            _relationalCommandBuilder.Append(sqlFunctionExpression.Name);
        }
        else
        {
            if (!string.IsNullOrEmpty(sqlFunctionExpression.Schema))
            {
                _relationalCommandBuilder
                    .Append(_sqlGenerationHelper.DelimitIdentifier(sqlFunctionExpression.Schema))
                    .Append(".");
            }

            _relationalCommandBuilder
                .Append(_sqlGenerationHelper.DelimitIdentifier(sqlFunctionExpression.Name));
        }

        if (!sqlFunctionExpression.IsNiladic)
        {
            _relationalCommandBuilder.Append("(");
            GenerateList(sqlFunctionExpression.Arguments, e => Visit(e));
            _relationalCommandBuilder.Append(")");
        }

        return sqlFunctionExpression;
    }

    /// <summary>
    ///     Generates SQL for an aggregate function invocation.
    /// </summary>
    /// <param name="aggregateFunctionExpression">The <see cref="AggregateFunctionExpression" /> for which to generate SQL.</param>
    protected virtual Expression VisitAggregateFunction(AggregateFunctionExpression aggregateFunctionExpression)
    {
        _relationalCommandBuilder.Append(aggregateFunctionExpression.Name);

        _relationalCommandBuilder.Append("(");
        GenerateList(aggregateFunctionExpression.Arguments, e => Visit(e));

        if (aggregateFunctionExpression.Orderings.Count > 0)
        {
            GenerateAggregateFunctionOrderings(aggregateFunctionExpression, insideArgumentList: true);
        }

        _relationalCommandBuilder.Append(")");

        if (aggregateFunctionExpression.Orderings.Count > 0)
        {
            GenerateAggregateFunctionOrderings(aggregateFunctionExpression, insideArgumentList: false);
        }

        return aggregateFunctionExpression;
    }

    /// <summary>
    ///     Generates SQL for the orderings of an aggregate function invocation. This is called twice: once just before the closing
    ///     parenthesis of the argument list, and once just after it. By default, generates <c>ORDER BY</c> inside the argument list,
    ///     as specified by the SQL standard; providers can override this to generate e.g. a <c>WITHIN GROUP</c> clause instead.
    /// </summary>
    /// <param name="aggregateFunctionExpression">The <see cref="AggregateFunctionExpression" /> for which to generate SQL.</param>
    /// <param name="insideArgumentList">Whether the SQL is generated inside the argument list or after it.</param>
    protected virtual void GenerateAggregateFunctionOrderings(
        AggregateFunctionExpression aggregateFunctionExpression,
        bool insideArgumentList)
    {
        if (insideArgumentList)
        {
            _relationalCommandBuilder.Append(" ORDER BY ");
            GenerateList(aggregateFunctionExpression.Orderings, e => Visit(e));
        }
    }

    /// <summary>
    ///     Generates SQL for a table-valued function invocation.
    /// </summary>
    /// <param name="tableValuedFunctionExpression">The <see cref="TableValuedFunctionExpression" /> for which to generate SQL.</param>
    protected virtual Expression VisitTableValuedFunction(TableValuedFunctionExpression tableValuedFunctionExpression)
    {
        if (!string.IsNullOrEmpty(tableValuedFunctionExpression.Schema))
        {
            _relationalCommandBuilder
                .Append(_sqlGenerationHelper.DelimitIdentifier(tableValuedFunctionExpression.Schema))
                .Append(".");
        }

        var name = tableValuedFunctionExpression.IsBuiltIn
            ? tableValuedFunctionExpression.Name
            : _sqlGenerationHelper.DelimitIdentifier(tableValuedFunctionExpression.Name);

        _relationalCommandBuilder
            .Append(name)
            .Append("(");

        GenerateList(tableValuedFunctionExpression.Arguments, e => Visit(e));

        _relationalCommandBuilder
            .Append(")")
            .Append(AliasSeparator)
            .Append(_sqlGenerationHelper.DelimitIdentifier(tableValuedFunctionExpression.Alias));

        return tableValuedFunctionExpression;
    }

    /// <summary>
    ///     Generates SQL for a column.
    /// </summary>
    /// <param name="columnExpression">The <see cref="ColumnExpression" /> for which to generate SQL.</param>
    protected virtual Expression VisitColumn(ColumnExpression columnExpression)
    {
        _relationalCommandBuilder
            .Append(_sqlGenerationHelper.DelimitIdentifier(columnExpression.TableAlias))
            .Append(".")
            .Append(_sqlGenerationHelper.DelimitIdentifier(columnExpression.Name));

        return columnExpression;
    }

    /// <summary>
    ///     Generates SQL for a column.
    /// </summary>
    /// <param name="tableExpression">The <see cref="TableExpression" /> for which to generate SQL.</param>
    protected virtual Expression VisitTable(TableExpression tableExpression)
    {
        _relationalCommandBuilder
            .Append(_sqlGenerationHelper.DelimitIdentifier(tableExpression.Name, tableExpression.Schema))
            .Append(AliasSeparator)
            .Append(_sqlGenerationHelper.DelimitIdentifier(tableExpression.Alias));

        return tableExpression;
    }

    private void GenerateFromSql(FromSqlExpression fromSqlExpression)
    {
        var sql = fromSqlExpression.Sql;
        string[]? substitutions;

        switch (fromSqlExpression.Arguments)
        {
            case ConstantExpression { Value: CompositeRelationalParameter compositeRelationalParameter }:
            {
                var subParameters = compositeRelationalParameter.RelationalParameters;
                substitutions = new string[subParameters.Count];
                for (var i = 0; i < subParameters.Count; i++)
                {
                    substitutions[i] = _sqlGenerationHelper.GenerateParameterNamePlaceholder(subParameters[i].InvariantName);
                }

                _relationalCommandBuilder.AddParameter(compositeRelationalParameter);

                break;
            }

            case ConstantExpression { Value: object[] constantValues }:
            {
                substitutions = new string[constantValues.Length];
                for (var i = 0; i < constantValues.Length; i++)
                {
                    switch (constantValues[i])
                    {
                        case RawRelationalParameter rawRelationalParameter:
                            substitutions[i] = _sqlGenerationHelper.GenerateParameterNamePlaceholder(rawRelationalParameter.InvariantName);
                            _relationalCommandBuilder.AddParameter(rawRelationalParameter);
                            break;
                        case SqlConstantExpression sqlConstantExpression:
                            substitutions[i] = sqlConstantExpression.TypeMapping!.GenerateSqlLiteral(
                                sqlConstantExpression.Value, ConversionContext);
                            break;
                    }
                }

                break;
            }

            default:
                throw new ArgumentOutOfRangeException(
                    nameof(fromSqlExpression),
                    fromSqlExpression.Arguments,
                    RelationalStrings.InvalidFromSqlArguments(
                        fromSqlExpression.Arguments.GetType(),
                        fromSqlExpression.Arguments is ConstantExpression constantExpression
                            ? constantExpression.Value?.GetType()
                            : null));
        }

        // ReSharper disable once CoVariantArrayConversion
        // InvariantCulture not needed since substitutions are all strings
        sql = string.Format(sql, substitutions);

        _relationalCommandBuilder.AppendLines(sql);
    }

    /// <summary>
    ///     Generates SQL for a user-provided SQL query.
    /// </summary>
    /// <param name="fromSqlExpression">The <see cref="FromSqlExpression" /> for which to generate SQL.</param>
    protected virtual Expression VisitFromSql(FromSqlExpression fromSqlExpression)
    {
        _relationalCommandBuilder.AppendLine("(");

        CheckComposableSql(fromSqlExpression.Sql);

        using (_relationalCommandBuilder.Indent())
        {
            GenerateFromSql(fromSqlExpression);
        }

        _relationalCommandBuilder.Append(")")
            .Append(AliasSeparator)
            .Append(_sqlGenerationHelper.DelimitIdentifier(fromSqlExpression.Alias));

        return fromSqlExpression;
    }

    /// <summary>
    ///     Checks whether a given SQL string is composable, i.e. can be embedded as a subquery within a
    ///     larger SQL query.
    /// </summary>
    /// <param name="sql">An SQL string to be checked for composability.</param>
    /// <exception cref="InvalidOperationException">The given SQL isn't composable.</exception>
    protected virtual void CheckComposableSql(string sql)
    {
        var span = sql.AsSpan().TrimStart();

        while (true)
        {
            // SQL -- comment
            if (span.StartsWith("--"))
            {
                var i = span.IndexOf('\n');
                span = i > 0
                    ? span[(i + 1)..].TrimStart()
                    : throw new InvalidOperationException(RelationalStrings.FromSqlNonComposable);
                continue;
            }

            // SQL /* */ comment
            if (span.StartsWith("/*"))
            {
                var i = span.IndexOf("*/");
                span = i > 0
                    ? span[(i + 2)..].TrimStart()
                    : throw new InvalidOperationException(RelationalStrings.FromSqlNonComposable);
                continue;
            }

            break;
        }

        CheckComposableSqlTrimmed(span);
    }

    /// <summary>
    ///     Checks whether a given SQL string is composable, i.e. can be embedded as a subquery within a
    ///     larger SQL query. The provided <paramref name="sql" /> is already trimmed for whitespace and comments.
    /// </summary>
    /// <param name="sql">An trimmed SQL string to be checked for composability.</param>
    /// <exception cref="InvalidOperationException">The given SQL isn't composable.</exception>
    protected virtual void CheckComposableSqlTrimmed(ReadOnlySpan<char> sql)
    {
        sql = sql.StartsWith("SELECT", StringComparison.OrdinalIgnoreCase)
            ? sql["SELECT".Length..]
            : sql.StartsWith("WITH", StringComparison.OrdinalIgnoreCase)
                ? sql["WITH".Length..]
                : throw new InvalidOperationException(RelationalStrings.FromSqlNonComposable);

        if (sql.Length > 0
            && (char.IsWhiteSpace(sql[0]) || sql.StartsWith("--") || sql.StartsWith("/*")))
        {
            return;
        }

        throw new InvalidOperationException(RelationalStrings.FromSqlNonComposable);
    }

    /// <summary>
    ///     Generates SQL for a binary expression.
    /// </summary>
    /// <param name="sqlBinaryExpression">The <see cref="SqlBinaryExpression" /> for which to generate SQL.</param>
    protected virtual Expression VisitSqlBinary(SqlBinaryExpression sqlBinaryExpression)
    {
        var requiresParentheses = RequiresParentheses(sqlBinaryExpression, sqlBinaryExpression.Left);

        if (requiresParentheses)
        {
            _relationalCommandBuilder.Append("(");
        }

        Visit(sqlBinaryExpression.Left);

        if (requiresParentheses)
        {
            _relationalCommandBuilder.Append(")");
        }

        _relationalCommandBuilder.Append(GetOperator(sqlBinaryExpression));

        requiresParentheses = RequiresParentheses(sqlBinaryExpression, sqlBinaryExpression.Right);

        if (requiresParentheses)
        {
            _relationalCommandBuilder.Append("(");
        }

        Visit(sqlBinaryExpression.Right);

        if (requiresParentheses)
        {
            _relationalCommandBuilder.Append(")");
        }

        return sqlBinaryExpression;
    }

    /// <summary>
    ///     Generates SQL for a constant.
    /// </summary>
    /// <param name="sqlConstantExpression">The <see cref="SqlConstantExpression" /> for which to generate SQL.</param>
    protected virtual Expression VisitSqlConstant(SqlConstantExpression sqlConstantExpression)
    {
        if (sqlConstantExpression.TypeMapping is null)
        {
            throw new UnreachableException(
                "SqlConstantExpression has no type mapping. "
                + "Please file a bug report at https://github.com/dotnet/efcore.");
        }

        _relationalCommandBuilder
            .Append(
                sqlConstantExpression.TypeMapping.GenerateSqlLiteral(sqlConstantExpression.Value, ConversionContext),
                sqlConstantExpression.IsSensitive);

        return sqlConstantExpression;
    }

    /// <summary>
    ///     Generates SQL for a parameter.
    /// </summary>
    /// <param name="sqlParameterExpression">The <see cref="SqlParameterExpression" /> for which to generate SQL.</param>
    protected virtual Expression VisitSqlParameter(SqlParameterExpression sqlParameterExpression)
    {
        if (sqlParameterExpression.TypeMapping is null)
        {
            throw new UnreachableException(
                $"SqlParameterExpression '{sqlParameterExpression.Name}' has no type mapping. "
                + "Please file a bug report at https://github.com/dotnet/efcore.");
        }

        var name = sqlParameterExpression.Name;

        // Only add the parameter to the command the first time we see its (non-invariant) name, even though we may need to add its
        // placeholder multiple times.
        if (!_parameterNames.Contains(name))
        {
            _relationalCommandBuilder.AddParameter(
                sqlParameterExpression.InvariantName,
                _sqlGenerationHelper.GenerateParameterName(name),
                sqlParameterExpression.TypeMapping,
                sqlParameterExpression.IsNullable);
            _parameterNames.Add(name);
        }

        _relationalCommandBuilder.Append(_sqlGenerationHelper.GenerateParameterNamePlaceholder(name));

        return sqlParameterExpression;
    }

    /// <summary>
    ///     Generates SQL for a single ordering in a SELECT ORDER BY clause.
    /// </summary>
    /// <param name="orderingExpression">The <see cref="OrderingExpression" /> for which to generate SQL.</param>
    protected virtual Expression VisitOrdering(OrderingExpression orderingExpression)
    {
        if (orderingExpression.Expression is SqlConstantExpression or SqlParameterExpression)
        {
            _relationalCommandBuilder.Append("(SELECT 1)");
        }
        else
        {
            Visit(orderingExpression.Expression);
        }

        if (!orderingExpression.IsAscending)
        {
            _relationalCommandBuilder.Append(" DESC");
        }

        return orderingExpression;
    }

    private LikeExpression VisitLike(LikeExpression likeExpression)
    {
        GenerateLike(likeExpression, negated: false);

        return likeExpression;
    }

    /// <summary>
    ///     Generates SQL for the LIKE expression.
    /// </summary>
    /// <param name="likeExpression">The <see cref="LikeExpression" /> for which to generate SQL.</param>
    /// <param name="negated">Whether the given <paramref name="likeExpression" /> is negated.</param>
    protected virtual void GenerateLike(LikeExpression likeExpression, bool negated)
    {
        Visit(likeExpression.Match);

        if (negated)
        {
            _relationalCommandBuilder.Append(" NOT");
        }

        _relationalCommandBuilder.Append(" LIKE ");

        Visit(likeExpression.Pattern);

        if (likeExpression.EscapeChar != null)
        {
            _relationalCommandBuilder.Append(" ESCAPE ");
            Visit(likeExpression.EscapeChar);
        }
    }

    /// <summary>
    ///     Generates SQL for a COLLATE expression.
    /// </summary>
    /// <param name="collateExpression">The <see cref="CollateExpression" /> for which to generate SQL.</param>
    protected virtual Expression VisitCollate(CollateExpression collateExpression)
    {
        Visit(collateExpression.Operand);

        // In some databases (e.g. SQL Server), collations aren't regular identifiers (like column or table names), and so shouldn't be
        // quoted. However, we still default to quoting to prevent cases where arbitrary collation name inputs get integrated into the SQL.
        // Providers which don't support quoting of collation names should override this method to provide sanitization logic,
        // e.g. throwing if the name contains any but a restricted set of characters.
        _relationalCommandBuilder
            .Append(" COLLATE ")
            .Append(_sqlGenerationHelper.DelimitIdentifier(collateExpression.Collation));

        return collateExpression;
    }

    /// <summary>
    ///     Generates SQL for a DISTINCT () clause in an aggregate function invocation.
    /// </summary>
    /// <param name="distinctExpression">The <see cref="DistinctExpression" /> for which to generate SQL.</param>
    protected virtual Expression VisitDistinct(DistinctExpression distinctExpression)
    {
        _relationalCommandBuilder.Append("DISTINCT (");
        Visit(distinctExpression.Operand);
        _relationalCommandBuilder.Append(")");

        return distinctExpression;
    }

    /// <summary>
    ///     Generates SQL for a CASE clause CASE/WHEN construct.
    /// </summary>
    /// <param name="caseExpression">The <see cref="CaseExpression" /> for which to generate SQL.</param>
    protected virtual Expression VisitCase(CaseExpression caseExpression)
    {
        _relationalCommandBuilder.Append("CASE");

        if (caseExpression.Operand != null)
        {
            _relationalCommandBuilder.Append(" ");
            Visit(caseExpression.Operand);
        }

        using (_relationalCommandBuilder.Indent())
        {
            foreach (var whenClause in caseExpression.WhenClauses)
            {
                _relationalCommandBuilder
                    .AppendLine()
                    .Append("WHEN ");
                Visit(whenClause.Test);
                _relationalCommandBuilder.Append(" THEN ");
                Visit(whenClause.Result);
            }

            if (caseExpression.ElseResult != null)
            {
                _relationalCommandBuilder
                    .AppendLine()
                    .Append("ELSE ");
                Visit(caseExpression.ElseResult);
            }
        }

        _relationalCommandBuilder
            .AppendLine()
            .Append("END");

        return caseExpression;
    }

    /// <summary>
    ///     Generates SQL for a unary expression.
    /// </summary>
    /// <param name="sqlUnaryExpression">The <see cref="SqlUnaryExpression" /> for which to generate SQL.</param>
    protected virtual Expression VisitSqlUnary(SqlUnaryExpression sqlUnaryExpression)
    {
        switch (sqlUnaryExpression.OperatorType)
        {
            case ExpressionType.Convert:
            {
                _relationalCommandBuilder.Append("CAST(");
                var requiresParentheses = RequiresParentheses(sqlUnaryExpression, sqlUnaryExpression.Operand);
                if (requiresParentheses)
                {
                    _relationalCommandBuilder.Append("(");
                }

                Visit(sqlUnaryExpression.Operand);
                if (requiresParentheses)
                {
                    _relationalCommandBuilder.Append(")");
                }

                _relationalCommandBuilder.Append(" AS ");
                _relationalCommandBuilder.Append(sqlUnaryExpression.TypeMapping!.StoreType);
                _relationalCommandBuilder.Append(")");
                break;
            }

            case ExpressionType.Not
                when sqlUnaryExpression.Type == typeof(bool):
            {
                switch (sqlUnaryExpression.Operand)
                {
                    case InExpression inExpression:
                        GenerateIn(inExpression, negated: true);
                        break;

                    case ExistsExpression existsExpression:
                        GenerateExists(existsExpression, negated: true);
                        break;

                    case LikeExpression likeExpression:
                        GenerateLike(likeExpression, negated: true);
                        break;

                    default:
                        _relationalCommandBuilder.Append("NOT (");
                        Visit(sqlUnaryExpression.Operand);
                        _relationalCommandBuilder.Append(")");
                        break;
                }

                break;
            }

            case ExpressionType.OnesComplement:
            case ExpressionType.Not:
            {
                _relationalCommandBuilder.Append("~");

                var requiresBrackets = RequiresParentheses(sqlUnaryExpression, sqlUnaryExpression.Operand);
                if (requiresBrackets)
                {
                    _relationalCommandBuilder.Append("(");
                }

                Visit(sqlUnaryExpression.Operand);
                if (requiresBrackets)
                {
                    _relationalCommandBuilder.Append(")");
                }

                break;
            }

            case ExpressionType.Equal:
            {
                var requiresBrackets = RequiresParentheses(sqlUnaryExpression, sqlUnaryExpression.Operand);
                if (requiresBrackets)
                {
                    _relationalCommandBuilder.Append("(");
                }

                Visit(sqlUnaryExpression.Operand);
                if (requiresBrackets)
                {
                    _relationalCommandBuilder.Append(")");
                }

                _relationalCommandBuilder.Append(" IS NULL");
                break;
            }

            case ExpressionType.NotEqual:
            {
                var requiresBrackets = RequiresParentheses(sqlUnaryExpression, sqlUnaryExpression.Operand);
                if (requiresBrackets)
                {
                    _relationalCommandBuilder.Append("(");
                }

                Visit(sqlUnaryExpression.Operand);
                if (requiresBrackets)
                {
                    _relationalCommandBuilder.Append(")");
                }

                _relationalCommandBuilder.Append(" IS NOT NULL");
                break;
            }

            case ExpressionType.Negate:
            {
                _relationalCommandBuilder.Append("-");
                var requiresBrackets = RequiresParentheses(sqlUnaryExpression, sqlUnaryExpression.Operand);
                if (requiresBrackets)
                {
                    _relationalCommandBuilder.Append("(");
                }

                Visit(sqlUnaryExpression.Operand);
                if (requiresBrackets)
                {
                    _relationalCommandBuilder.Append(")");
                }

                break;
            }
        }

        return sqlUnaryExpression;
    }

    private ExistsExpression VisitExists(ExistsExpression existsExpression)
    {
        GenerateExists(existsExpression, negated: false);

        return existsExpression;
    }

    /// <summary>
    ///     Generates SQL for an EXISTS expression.
    /// </summary>
    /// <param name="existsExpression">The <see cref="ExistsExpression" /> for which to generate SQL.</param>
    /// <param name="negated">Whether the given <paramref name="existsExpression" /> is negated.</param>
    protected virtual void GenerateExists(ExistsExpression existsExpression, bool negated)
    {
        if (negated)
        {
            _relationalCommandBuilder.Append("NOT ");
        }

        _relationalCommandBuilder.AppendLine("EXISTS (");

        using (_relationalCommandBuilder.Indent())
        {
            Visit(existsExpression.Subquery);
        }

        _relationalCommandBuilder.Append(")");
    }

    private InExpression VisitIn(InExpression inExpression)
    {
        GenerateIn(inExpression, negated: false);

        return inExpression;
    }

    /// <summary>
    ///     Generates SQL for an IN expression.
    /// </summary>
    /// <param name="inExpression">The <see cref="InExpression" /> for which to generate SQL.</param>
    /// <param name="negated">Whether the given <paramref name="inExpression" /> is negated.</param>
    protected virtual void GenerateIn(InExpression inExpression, bool negated)
    {
        Visit(inExpression.Item);
        _relationalCommandBuilder.Append(negated ? " NOT IN (" : " IN (");

        switch (inExpression)
        {
            case { Values: IReadOnlyList<SqlExpression> values }:
                GenerateList(values, e => Visit(e));
                break;

            case { Subquery: SelectExpression subquery }:
                _relationalCommandBuilder.AppendLine();

                using (_relationalCommandBuilder.Indent())
                {
                    Visit(inExpression.Subquery);
                }

                _relationalCommandBuilder.AppendLine();
                break;

            case { ValuesParameter: not null }:
                throw new UnreachableException(
                    "InExpression.ValuesParameter must have been expanded to constants before SQL generation (i.e. in SqlNullabilityProcessor)");

            default:
                throw new UnreachableException();
        }

        _relationalCommandBuilder.Append(")");
    }

    /// <summary>
    ///     Generates SQL for an AT TIME ZONE expression.
    /// </summary>
    /// <param name="atTimeZoneExpression">The <see cref="AtTimeZoneExpression" /> for which to generate SQL.</param>
    protected virtual Expression VisitAtTimeZone(AtTimeZoneExpression atTimeZoneExpression)
    {
        var requiresBrackets = RequiresParentheses(atTimeZoneExpression, atTimeZoneExpression.Operand);

        if (requiresBrackets)
        {
            _relationalCommandBuilder.Append("(");
        }

        Visit(atTimeZoneExpression.Operand);

        if (requiresBrackets)
        {
            _relationalCommandBuilder.Append(")");
        }

        _relationalCommandBuilder.Append(" AT TIME ZONE ");

        requiresBrackets = RequiresParentheses(atTimeZoneExpression, atTimeZoneExpression.TimeZone);

        if (requiresBrackets)
        {
            _relationalCommandBuilder.Append("(");
        }

        Visit(atTimeZoneExpression.TimeZone);

        if (requiresBrackets)
        {
            _relationalCommandBuilder.Append(")");
        }

        return atTimeZoneExpression;
    }

    /// <summary>
    ///     Gets the SQL operator for a SQL binary operation.
    /// </summary>
    /// <param name="binaryExpression">A SQL binary operation.</param>
    /// <returns>A string representation of the binary operator.</returns>
    protected virtual string GetOperator(SqlBinaryExpression binaryExpression)
        => binaryExpression.OperatorType switch
        {
            ExpressionType.Equal => " = ",
            ExpressionType.NotEqual => " <> ",
            ExpressionType.GreaterThan => " > ",
            ExpressionType.GreaterThanOrEqual => " >= ",
            ExpressionType.LessThan => " < ",
            ExpressionType.LessThanOrEqual => " <= ",
            ExpressionType.AndAlso => " AND ",
            ExpressionType.OrElse => " OR ",
            ExpressionType.Add => " + ",
            ExpressionType.Subtract => " - ",
            ExpressionType.Multiply => " * ",
            ExpressionType.Divide => " / ",
            ExpressionType.Modulo => " % ",
            ExpressionType.And => " & ",
            ExpressionType.Or => " | ",
            ExpressionType.ExclusiveOr => " ^ ",

            _ => throw new UnreachableException($"Unsupported binary OperatorType: {binaryExpression.OperatorType}")
        };

    /// <summary>
    ///     Generates SQL for the TOP clause of the given SELECT expression.
    /// </summary>
    /// <param name="selectExpression">The <see cref="SelectExpression" /> for whose TOP clause to generate SQL.</param>
    protected virtual void GenerateTop(SelectExpression selectExpression)
    {
    }

    /// <summary>
    ///     Generates SQL for the projection clause of the given SELECT expression.
    /// </summary>
    /// <param name="selectExpression">The <see cref="SelectExpression" /> for whose projection to generate SQL.</param>
    protected virtual void GenerateProjection(SelectExpression selectExpression)
    {
        if (selectExpression.Projection.Any())
        {
            GenerateList(selectExpression.Projection, e => Visit(e));
        }
        else
        {
            GenerateEmptyProjection(selectExpression);
        }
    }

    /// <summary>
    ///     Generates SQL for the FROM clause of the given SELECT expression.
    /// </summary>
    /// <param name="selectExpression">The <see cref="SelectExpression" /> for whose FROM clause to generate SQL.</param>
    protected virtual void GenerateFrom(SelectExpression selectExpression)
    {
        if (selectExpression.Tables.Any())
        {
            _relationalCommandBuilder.AppendLine().Append("FROM ");

            GenerateList(selectExpression.Tables, e => Visit(e), sql => sql.AppendLine());
        }
        else
        {
            GeneratePseudoFromClause();
        }
    }

    /// <summary>
    ///     Generates SQL for the ORDER BY clause of the given SELECT expression.
    /// </summary>
    /// <param name="selectExpression">The <see cref="SelectExpression" /> for whose ORDER BY clause to generate SQL.</param>
    protected virtual void GenerateOrderings(SelectExpression selectExpression)
    {
        if (selectExpression.Orderings.Any())
        {
            var orderings = selectExpression.Orderings.ToList();

            if (selectExpression.Limit == null
                && selectExpression.Offset == null)
            {
                orderings.RemoveAll(oe => oe.Expression is SqlConstantExpression or SqlParameterExpression);
            }

            if (orderings.Count > 0)
            {
                _relationalCommandBuilder.AppendLine()
                    .Append("ORDER BY ");

                GenerateList(orderings, e => Visit(e));
            }
        }
    }

    /// <summary>
    ///     Generates SQL for the LIMIT/OFFSET clauses of the given SELECT expression.
    /// </summary>
    /// <param name="selectExpression">The <see cref="SelectExpression" /> for whose LIMIT/OFFSET clauses to generate SQL.</param>
    protected virtual void GenerateLimitOffset(SelectExpression selectExpression)
    {
        if (selectExpression.Offset != null)
        {
            _relationalCommandBuilder.AppendLine()
                .Append("OFFSET ");

            Visit(selectExpression.Offset);

            _relationalCommandBuilder.Append(" ROWS");

            if (selectExpression.Limit != null)
            {
                _relationalCommandBuilder.Append(" FETCH NEXT ");

                Visit(selectExpression.Limit);

                _relationalCommandBuilder.Append(" ROWS ONLY");
            }
        }
        else if (selectExpression.Limit != null)
        {
            _relationalCommandBuilder.AppendLine()
                .Append("FETCH FIRST ");

            Visit(selectExpression.Limit);

            _relationalCommandBuilder.Append(" ROWS ONLY");
        }
    }

    private void GenerateList<T>(
        IReadOnlyList<T> items,
        Action<T> generationAction,
        Action<IRelationalCommandBuilder>? joinAction = null)
    {
        joinAction ??= (isb => isb.Append(", "));

        for (var i = 0; i < items.Count; i++)
        {
            if (i > 0)
            {
                joinAction(_relationalCommandBuilder);
            }

            generationAction(items[i]);
        }
    }

    /// <summary>
    ///     Generates SQL for a cross join.
    /// </summary>
    /// <param name="crossJoinExpression">The <see cref="CrossJoinExpression" /> for which to generate SQL.</param>
    protected virtual Expression VisitCrossJoin(CrossJoinExpression crossJoinExpression)
    {
        _relationalCommandBuilder.Append("CROSS JOIN ");
        Visit(crossJoinExpression.Table);

        return crossJoinExpression;
    }

    /// <summary>
    ///     Generates SQL for a cross apply.
    /// </summary>
    /// <param name="crossApplyExpression">The <see cref="CrossApplyExpression" /> for which to generate SQL.</param>
    protected virtual Expression VisitCrossApply(CrossApplyExpression crossApplyExpression)
    {
        _relationalCommandBuilder.Append("CROSS APPLY ");
        Visit(crossApplyExpression.Table);

        return crossApplyExpression;
    }

    /// <summary>
    ///     Generates SQL for an outer apply.
    /// </summary>
    /// <param name="outerApplyExpression">The <see cref="OuterApplyExpression" /> for which to generate SQL.</param>
    protected virtual Expression VisitOuterApply(OuterApplyExpression outerApplyExpression)
    {
        _relationalCommandBuilder.Append("OUTER APPLY ");
        Visit(outerApplyExpression.Table);

        return outerApplyExpression;
    }

    /// <summary>
    ///     Generates SQL for an inner join.
    /// </summary>
    /// <param name="innerJoinExpression">The <see cref="InnerJoinExpression" /> for which to generate SQL.</param>
    protected virtual Expression VisitInnerJoin(InnerJoinExpression innerJoinExpression)
    {
        _relationalCommandBuilder.Append("INNER JOIN ");
        Visit(innerJoinExpression.Table);
        _relationalCommandBuilder.Append(" ON ");
        Visit(innerJoinExpression.JoinPredicate);

        return innerJoinExpression;
    }

    /// <summary>
    ///     Generates SQL for a left join.
    /// </summary>
    /// <param name="leftJoinExpression">The <see cref="LeftJoinExpression" /> for which to generate SQL.</param>
    protected virtual Expression VisitLeftJoin(LeftJoinExpression leftJoinExpression)
    {
        _relationalCommandBuilder.Append("LEFT JOIN ");
        Visit(leftJoinExpression.Table);
        _relationalCommandBuilder.Append(" ON ");
        Visit(leftJoinExpression.JoinPredicate);

        return leftJoinExpression;
    }

    /// <summary>
    ///     Generates SQL for a right join.
    /// </summary>
    /// <param name="rightJoinExpression">The <see cref="RightJoinExpression" /> for which to generate SQL.</param>
    protected virtual Expression VisitRightJoin(RightJoinExpression rightJoinExpression)
    {
        _relationalCommandBuilder.Append("RIGHT JOIN ");
        Visit(rightJoinExpression.Table);
        _relationalCommandBuilder.Append(" ON ");
        Visit(rightJoinExpression.JoinPredicate);

        return rightJoinExpression;
    }

    /// <summary>
    ///     Generates SQL for a full join.
    /// </summary>
    /// <param name="fullJoinExpression">The <see cref="FullJoinExpression" /> for which to generate SQL.</param>
    protected virtual Expression VisitFullJoin(FullJoinExpression fullJoinExpression)
    {
        _relationalCommandBuilder.Append("FULL JOIN ");
        Visit(fullJoinExpression.Table);
        _relationalCommandBuilder.Append(" ON ");
        Visit(fullJoinExpression.JoinPredicate);

        return fullJoinExpression;
    }

    /// <summary>
    ///     Generates SQL for a scalar subquery.
    /// </summary>
    /// <param name="scalarSubqueryExpression">The <see cref="ScalarSubqueryExpression" /> for which to generate SQL.</param>
    protected virtual Expression VisitScalarSubquery(ScalarSubqueryExpression scalarSubqueryExpression)
    {
        _relationalCommandBuilder.AppendLine("(");
        using (_relationalCommandBuilder.Indent())
        {
            Visit(scalarSubqueryExpression.Subquery);
        }

        _relationalCommandBuilder.Append(")");

        return scalarSubqueryExpression;
    }

    /// <summary>
    ///     Generates SQL for a row number expression.
    /// </summary>
    /// <param name="rowNumberExpression">The <see cref="RowNumberExpression" /> for which to generate SQL.</param>
    protected virtual Expression VisitRowNumber(RowNumberExpression rowNumberExpression)
    {
        _relationalCommandBuilder.Append("ROW_NUMBER()");
        GenerateOver(rowNumberExpression.Partitions, rowNumberExpression.Orderings);

        return rowNumberExpression;
    }

    private Expression VisitDenseRank(DenseRankExpression denseRankExpression)
    {
        _relationalCommandBuilder.Append("DENSE_RANK() OVER(ORDER BY ");
        GenerateList(denseRankExpression.Orderings, e => Visit(e));
        _relationalCommandBuilder.Append(")");

        return denseRankExpression;
    }

    /// <summary>
    ///     Generates SQL for a window function expression.
    /// </summary>
    /// <param name="windowFunctionExpression">The <see cref="WindowFunctionExpression" /> for which to generate SQL.</param>
    [Experimental(EFDiagnostics.ExperimentalApi)]
    protected virtual Expression VisitWindowFunction(WindowFunctionExpression windowFunctionExpression)
    {
        Visit(windowFunctionExpression.Function);
        GenerateOver(windowFunctionExpression.Partitions, windowFunctionExpression.Orderings);

        return windowFunctionExpression;
    }

    private void GenerateOver(IReadOnlyList<SqlExpression> partitions, IReadOnlyList<OrderingExpression> orderings)
    {
        _relationalCommandBuilder.Append(" OVER(");
        if (partitions.Count > 0)
        {
            _relationalCommandBuilder.Append("PARTITION BY ");
            GenerateList(partitions, e => Visit(e));

            if (orderings.Count > 0)
            {
                _relationalCommandBuilder.Append(" ");
            }
        }

        if (orderings.Count > 0)
        {
            _relationalCommandBuilder.Append("ORDER BY ");
            GenerateList(orderings, e => Visit(e));
        }

        _relationalCommandBuilder.Append(")");
    }

    /// <summary>
    ///     Generates SQL for a grouping sets expression.
    /// </summary>
    /// <param name="groupingSetsExpression">The <see cref="GroupingSetsExpression" /> for which to generate SQL.</param>
    protected virtual Expression VisitGroupingSets(GroupingSetsExpression groupingSetsExpression)
    {
        Sql.Append("GROUPING SETS (");

        var sets = groupingSetsExpression.Sets;
        for (var i = 0; i < sets.Count; i++)
        {
            if (i > 0)
            {
                Sql.Append(", ");
            }

            Sql.Append("(");
            GenerateList(sets[i], e => Visit(e));
            Sql.Append(")");
        }

        Sql.Append(")");

        return groupingSetsExpression;
    }

    /// <summary>
    ///     Generates SQL for a row value expression.
    /// </summary>
    /// <param name="rowValueExpression">The <see cref="RowValueExpression" /> for which to generate SQL.</param>
    protected virtual Expression VisitRowValue(RowValueExpression rowValueExpression)
    {
        Sql.Append("(");

        var values = rowValueExpression.Values;
        var count = values.Count;
        for (var i = 0; i < count; i++)
        {
            if (i > 0)
            {
                Sql.Append(", ");
            }

            Visit(values[i]);
        }

        Sql.Append(")");

        return rowValueExpression;
    }

    /// <summary>
    ///     Generates SQL for a set operation.
    /// </summary>
    /// <param name="setOperation">The <see cref="SetOperationBase" /> for which to generate SQL.</param>
    protected virtual void GenerateSetOperation(SetOperationBase setOperation)
    {
        GenerateSetOperationOperand(setOperation, setOperation.Source1);
        _relationalCommandBuilder
            .AppendLine()
            .Append(GetSetOperation(setOperation))
            .AppendLine(setOperation.IsDistinct ? string.Empty : " ALL");
        GenerateSetOperationOperand(setOperation, setOperation.Source2);

        static string GetSetOperation(SetOperationBase operation)
            => operation switch
            {
                ExceptExpression => "EXCEPT",
                IntersectExpression => "INTERSECT",
                UnionExpression => "UNION",
                _ => throw new InvalidOperationException(CoreStrings.UnknownEntity("SetOperationType"))
            };
    }

    /// <summary>
    ///     Generates SQL for an operand within a set operation.
    /// </summary>
    /// <param name="setOperation">The set operation containing the operand to be generated.</param>
    /// <param name="operand">The operand for which to generate SQL.</param>
    protected virtual void GenerateSetOperationOperand(SetOperationBase setOperation, SelectExpression operand)
    {
        // INTERSECT has higher precedence over UNION and EXCEPT, but otherwise evaluation is left-to-right.
        // To preserve evaluation order, add parentheses whenever a set operation is nested within a different set operation
        // - including different distinctness.
        // In addition, EXCEPT is non-commutative (unlike UNION/INTERSECT), so add parentheses for that case too (see #36105).
        if (TryUnwrapBareSetOperation(operand, out var nestedSetOperation)
            && (nestedSetOperation is ExceptExpression
                || nestedSetOperation.GetType() != setOperation.GetType()
                || nestedSetOperation.IsDistinct != setOperation.IsDistinct))
        {
            _relationalCommandBuilder.AppendLine("(");

            using (_relationalCommandBuilder.Indent())
            {
                Visit(operand);
            }

            _relationalCommandBuilder.AppendLine().Append(")");
        }
        else
        {
            Visit(operand);
        }
    }

    private void GenerateSetOperationHelper(SetOperationBase setOperation)
    {
        _relationalCommandBuilder.AppendLine("(");
        using (_relationalCommandBuilder.Indent())
        {
            GenerateSetOperation(setOperation);
        }

        _relationalCommandBuilder.AppendLine()
            .Append(")")
            .Append(AliasSeparator)
            .Append(_sqlGenerationHelper.DelimitIdentifier(setOperation.Alias));
    }

    /// <summary>
    ///     Generates SQL for an EXCEPT set operation.
    /// </summary>
    /// <param name="exceptExpression">The <see cref="ExceptExpression" /> for which to generate SQL.</param>
    protected virtual Expression VisitExcept(ExceptExpression exceptExpression)
    {
        GenerateSetOperationHelper(exceptExpression);

        return exceptExpression;
    }

    /// <summary>
    ///     Generates SQL for an INTERSECT set operation.
    /// </summary>
    /// <param name="intersectExpression">The <see cref="IntersectExpression" /> for which to generate SQL.</param>
    protected virtual Expression VisitIntersect(IntersectExpression intersectExpression)
    {
        GenerateSetOperationHelper(intersectExpression);

        return intersectExpression;
    }

    /// <summary>
    ///     Generates SQL for a UNION set operation.
    /// </summary>
    /// <param name="unionExpression">The <see cref="UnionExpression" /> for which to generate SQL.</param>
    protected virtual Expression VisitUnion(UnionExpression unionExpression)
    {
        GenerateSetOperationHelper(unionExpression);

        return unionExpression;
    }

    /// <summary>
    ///     Generates SQL for an UPDATE expression.
    /// </summary>
    /// <param name="updateExpression">The <see cref="UpdateExpression" /> for which to generate SQL.</param>
    protected virtual Expression VisitUpdate(UpdateExpression updateExpression)
    {
        var selectExpression = updateExpression.SelectExpression;

        if (selectExpression is
            {
                Offset: null,
                Limit: null,
                Having: null,
                Orderings: [],
                GroupBy: [],
                Projection: [],
            }
            && (selectExpression.Tables.Count == 1
                || !ReferenceEquals(selectExpression.Tables[0], updateExpression.Table)
                || selectExpression.Tables[1] is InnerJoinExpression
                || selectExpression.Tables[1] is CrossJoinExpression))
        {
            _relationalCommandBuilder.Append("UPDATE ");

            Visit(updateExpression.Table);

            _relationalCommandBuilder.AppendLine();
            _relationalCommandBuilder.Append("SET ");

            for (var i = 0; i < updateExpression.ColumnValueSetters.Count; i++)
            {
                if (i == 1)
                {
                    Sql.IncrementIndent();
                }

                if (i > 0)
                {
                    _relationalCommandBuilder.AppendLine(",");
                }

                var (column, value) = updateExpression.ColumnValueSetters[i];

                _relationalCommandBuilder.Append(_sqlGenerationHelper.DelimitIdentifier(column.Name)).Append(" = ");
                Visit(value);
            }

            if (updateExpression.ColumnValueSetters.Count > 1)
            {
                Sql.DecrementIndent();
            }

            var predicate = selectExpression.Predicate;
            var firstTablePrinted = false;
            if (selectExpression.Tables.Count > 1)
            {
                _relationalCommandBuilder.AppendLine().Append("FROM ");
                for (var i = 0; i < selectExpression.Tables.Count; i++)
                {
                    var table = selectExpression.Tables[i];
                    var joinExpression = table as JoinExpressionBase;

                    if (updateExpression.Table.Alias == (joinExpression?.Table.Alias ?? table.Alias))
                    {
                        LiftPredicate(table);
                        continue;
                    }

                    if (firstTablePrinted)
                    {
                        _relationalCommandBuilder.AppendLine();
                    }
                    else
                    {
                        firstTablePrinted = true;
                        LiftPredicate(table);
                        table = joinExpression?.Table ?? table;
                    }

                    Visit(table);

                    void LiftPredicate(TableExpressionBase joinTable)
                    {
                        if (joinTable is PredicateJoinExpressionBase predicateJoinExpression)
                        {
                            predicate = predicate == null
                                ? predicateJoinExpression.JoinPredicate
                                : new SqlBinaryExpression(
                                    ExpressionType.AndAlso,
                                    predicateJoinExpression.JoinPredicate,
                                    predicate,
                                    typeof(bool),
                                    predicate.TypeMapping);
                        }
                    }
                }
            }

            if (predicate != null)
            {
                _relationalCommandBuilder.AppendLine().Append("WHERE ");
                Visit(predicate);
            }

            return updateExpression;
        }

        throw new InvalidOperationException(
            RelationalStrings.ExecuteOperationWithUnsupportedOperatorInSqlGeneration(
                nameof(EntityFrameworkQueryableExtensions.ExecuteUpdate)));
    }

    /// <summary>
    ///     Generates SQL for a VALUES expression.
    /// </summary>
    /// <param name="valuesExpression">The <see cref="ValuesExpression" /> for which to generate SQL.</param>
    protected virtual Expression VisitValues(ValuesExpression valuesExpression)
    {
        _relationalCommandBuilder.Append("(");

        GenerateValues(valuesExpression);

        _relationalCommandBuilder
            .Append(")")
            .Append(AliasSeparator)
            .Append(_sqlGenerationHelper.DelimitIdentifier(valuesExpression.Alias));

        return valuesExpression;
    }

    /// <summary>
    ///     Generates SQL for a VALUES expression.
    /// </summary>
    /// <param name="valuesExpression">The <see cref="ValuesExpression" /> for which to generate SQL.</param>
    protected virtual void GenerateValues(ValuesExpression valuesExpression)
    {
        var rowValues = valuesExpression switch
        {
            { RowValues.Count: 0 }
                => throw new InvalidOperationException(RelationalStrings.EmptyCollectionNotSupportedAsInlineQueryRoot),

            { ValuesParameter: not null }
                => throw new UnreachableException(
                    "ValuesExpression.ValuesParameter has to be expanded to constants before SQL generation (i.e. in SqlNullabilityProcessor)"),

            { RowValues: not null } => valuesExpression.RowValues,

            _ => throw new UnreachableException()
        };

        // Some databases support providing the names of columns projected out of VALUES, e.g.
        // SQL Server/PG: (VALUES (1, 3), (2, 4)) AS x(a, b). Others unfortunately don't; so by default, we extract out the first row,
        // and generate a SELECT for it with the names, and a UNION ALL over the rest of the values.
        _relationalCommandBuilder.Append("SELECT ");

        Check.DebugAssert(rowValues.Count > 0);
        var firstRowValues = rowValues[0].Values;
        for (var i = 0; i < firstRowValues.Count; i++)
        {
            if (i > 0)
            {
                _relationalCommandBuilder.Append(", ");
            }

            Visit(firstRowValues[i]);

            _relationalCommandBuilder
                .Append(AliasSeparator)
                .Append(_sqlGenerationHelper.DelimitIdentifier(valuesExpression.ColumnNames[i]));
        }

        if (rowValues.Count > 1)
        {
            _relationalCommandBuilder.Append(" UNION ALL VALUES ");

            for (var i = 1; i < rowValues.Count; i++)
            {
                if (i > 1)
                {
                    _relationalCommandBuilder.Append(", ");
                }

                Visit(valuesExpression.RowValues[i]);
            }
        }
    }

    /// <summary>
    ///     Generates SQL for a JSON scalar lookup expression.
    /// </summary>
    /// <param name="jsonScalarExpression">The <see cref="JsonScalarExpression" /> for which to generate SQL.</param>
    protected virtual Expression VisitJsonScalar(JsonScalarExpression jsonScalarExpression)
        => throw new InvalidOperationException(
            RelationalStrings.JsonNodeMustBeHandledByProviderSpecificVisitor);

    /// <summary>
    ///     Returns a bool value indicating if the inner SQL expression required to be put inside parenthesis when generating SQL for outer
    ///     SQL expression.
    /// </summary>
    /// <param name="outerExpression">The outer expression which provides context in which SQL is being generated.</param>
    /// <param name="innerExpression">The inner expression which may need to be put inside parenthesis.</param>
    /// <returns>A bool value indicating that parenthesis is required or not. </returns>
    protected virtual bool RequiresParentheses(SqlExpression outerExpression, SqlExpression innerExpression)
    {
        while (innerExpression is ClrTypeChangeExpression clrTypeChangeExpression)
        {
            innerExpression = clrTypeChangeExpression.Operand;
        }

        int outerPrecedence, innerPrecedence;

        // Convert is rendered as a function (CAST()) and not as an operator, so we never need to add parentheses around the inner
        if (outerExpression is SqlUnaryExpression { OperatorType: ExpressionType.Convert })
        {
            return false;
        }

        switch (innerExpression)
        {
            case SqlUnaryExpression innerUnaryExpression:
            {
                // If the same unary operator is used in both outer and inner (e.g. NOT NOT), no parentheses are needed
                if (outerExpression is SqlUnaryExpression outerUnary
                    && innerUnaryExpression.OperatorType == outerUnary.OperatorType)
                {
                    // ... except for double negative (--), which is interpreted as a comment in SQL
                    return innerUnaryExpression.OperatorType == ExpressionType.Negate;
                }

                // If the provider defined precedence for the two expression, use that
                if (TryGetOperatorInfo(outerExpression, out outerPrecedence, out _)
                    && TryGetOperatorInfo(innerExpression, out innerPrecedence, out _))
                {
                    return outerPrecedence >= innerPrecedence;
                }

                // Otherwise, wrap IS (NOT) NULL operation, except if it's in a logical operator
                return innerUnaryExpression.OperatorType is ExpressionType.Equal or ExpressionType.NotEqual
                    && outerExpression is not SqlBinaryExpression
                    {
                        OperatorType: ExpressionType.AndAlso or ExpressionType.OrElse or ExpressionType.Not
                    };
            }

            case SqlBinaryExpression innerBinaryExpression:
            {
                // Precedence-wise AND is above OR but we still add parenthesis for ease of understanding
                if (innerBinaryExpression.OperatorType is ExpressionType.AndAlso or ExpressionType.And
                    && outerExpression is SqlBinaryExpression { OperatorType: ExpressionType.OrElse or ExpressionType.Or })
                {
                    return true;
                }

                // If the provider defined precedence for the two expression, use that
                if (TryGetOperatorInfo(outerExpression, out outerPrecedence, out var isOuterAssociative)
                    && TryGetOperatorInfo(innerExpression, out innerPrecedence, out _))
                {
                    return outerPrecedence.CompareTo(innerPrecedence) switch
                    {
                        > 0 => true,
                        < 0 => false,

                        // If both operators have the same precedence, add parentheses unless they're the same operator, and
                        // that operator is associative (e.g. a + b + c)
                        _ => outerExpression is not SqlBinaryExpression outerBinary
                            || outerBinary.OperatorType != innerBinaryExpression.OperatorType
                            || !isOuterAssociative
                            // Arithmetic operators on floating points aren't associative, because of rounding errors.
                            || outerExpression.Type == typeof(float)
                            || outerExpression.Type == typeof(double)
                            || innerExpression.Type == typeof(float)
                            || innerExpression.Type == typeof(double)
                    };
                }

                // Even if the provider doesn't define precedence, assume that AND has less precedence than any other binary operator
                // except for OR. This is universal, was our behavior before introducing provider precedence and removes the need for many
                // parentheses. Do the same for OR (though here we add parentheses around inner AND just for readability).
                if (outerExpression is SqlBinaryExpression outerBinary2)
                {
                    if (outerBinary2.OperatorType == ExpressionType.AndAlso)
                    {
                        return innerBinaryExpression.OperatorType == ExpressionType.OrElse;
                    }

                    if (outerBinary2.OperatorType == ExpressionType.OrElse)
                    {
                        // Precedence-wise AND is above OR but we still add parentheses for ease of understanding
                        return innerBinaryExpression.OperatorType == ExpressionType.AndAlso;
                    }
                }

                // Otherwise always parenthesize for safety
                return true;
            }

            case CollateExpression or LikeExpression or AtTimeZoneExpression or JsonScalarExpression:
                return !TryGetOperatorInfo(outerExpression, out outerPrecedence, out _)
                    || !TryGetOperatorInfo(innerExpression, out innerPrecedence, out _)
                    || outerPrecedence >= innerPrecedence;

            default:
                return false;
        }
    }

    /// <summary>
    ///     Returns a numeric value representing the precedence of the given <paramref name="expression" />, as well as its associativity.
    ///     These control whether parentheses are generated around the expression.
    /// </summary>
    /// <param name="expression">The expression for which to get the precedence and associativity.</param>
    /// <param name="precedence">
    ///     If the method returned <see langword="true" />, contains the precedence of the provided <paramref name="expression" />.
    ///     Otherwise, contains default values.
    /// </param>
    /// <param name="isAssociative">
    ///     If the method returned <see langword="true" />, contains the associativity of the provided <paramref name="expression" />.
    ///     Otherwise, contains default values.
    /// </param>
    /// <returns>
    ///     <see langword="true" /> if the expression operator info is known and was returned in <paramref name="precedence" /> and
    ///     <paramref name="isAssociative" />. Otherwise, <see langword="false" />.
    /// </returns>
    /// <remarks>
    ///     The default implementation always returns false, so that parentheses almost always get added. Providers can override this method
    ///     to remove parentheses where they aren't necessary.
    /// </remarks>
    protected virtual bool TryGetOperatorInfo(SqlExpression expression, out int precedence, out bool isAssociative)
    {
        (precedence, isAssociative) = (default, default);
        return false;
    }
}
