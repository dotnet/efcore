// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Sqlite.Storage.Internal;

namespace Microsoft.EntityFrameworkCore.Sqlite.Query.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public class SqliteQuerySqlGenerator(QuerySqlGeneratorDependencies dependencies) : QuerySqlGenerator(dependencies)
{
    private string? _mergeTargetAlias;
    private (string SourceAlias, Dictionary<string, string> TargetColumns)? _excludedColumns;

    /// <inheritdoc />
    protected override void GenerateExists(ExistsExpression existsExpression, bool negated)
    {
        // Two singleton projections intersect exactly when the values compare equal, including two nulls.
        // Comparing the same mapped column preserves the set operation's affinity and collation.
        if (existsExpression.Subquery is
            {
                Predicate: null, Having: null, GroupBy: [], Offset: null, Limit: null,
                Projection: [] or [{ Expression: ColumnExpression }],
                Tables: [IntersectExpression { Source1: var left, Source2: var right }]
            }
            && SingletonValue(left) is ColumnExpression { Column: IColumn column } key
            && SingletonValue(right) is ScalarSubqueryExpression { Subquery.Projection: [{ Expression: ColumnExpression innerKey }] } value
            && innerKey.Column == column)
        {
            Sql.Append("(");
            Visit(key);
            Sql.Append(negated ? " IS NOT " : " IS ");
            Visit(value);
            Sql.Append(")");
            return;
        }

        base.GenerateExists(existsExpression, negated);

        static SqlExpression? SingletonValue(SelectExpression select)
            => select is { Tables: [], Predicate: null, Having: null, GroupBy: [], Offset: null, Limit: null, Projection: [var projection] }
                ? projection.Expression
                : null;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitExtension(Expression node)
    {
        switch (node)
        {
            case GlobExpression globExpression:
                GenerateGlob(globExpression);
                return node;

            case RegexpExpression regexpExpression:
                GenerateRegexp(regexpExpression);
                return node;

            case JsonEachExpression jsonEachExpression:
                GenerateJsonEach(jsonEachExpression);
                return node;

            case SqliteAggregateFunctionExpression aggregateFunctionExpression:
                GenerateAggregateFunction(aggregateFunctionExpression);
                return node;

            default:
                return base.VisitExtension(node);
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override void VisitMerge(MergeExpression mergeExpression)
    {
        _mergeTargetAlias = mergeExpression.Table.Alias;
        try
        {
            GenerateMerge(mergeExpression);
        }
        finally
        {
            _mergeTargetAlias = null;
            _excludedColumns = null;
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitColumn(ColumnExpression columnExpression)
    {
        // Within an upsert, the target row's columns are referenced unqualified: in DO UPDATE and RETURNING they refer to the target
        // table.
        if (_mergeTargetAlias is not null && columnExpression.TableAlias == _mergeTargetAlias)
        {
            Sql.Append(Dependencies.SqlGenerationHelper.DelimitIdentifier(columnExpression.Name));
            return columnExpression;
        }

        // DO UPDATE can't read the source row, only the "excluded" row that failed to insert, which contains the source column in the
        // target column it was inserted into.
        if (_excludedColumns is { } excludedColumns
            && columnExpression.TableAlias == excludedColumns.SourceAlias
            && excludedColumns.TargetColumns.TryGetValue(columnExpression.Name, out var targetColumn))
        {
            Sql.Append("excluded.").Append(Dependencies.SqlGenerationHelper.DelimitIdentifier(targetColumn));
            return columnExpression;
        }

        return base.VisitColumn(columnExpression);
    }

    private void GenerateMerge(MergeExpression mergeExpression)
    {
        var helper = Dependencies.SqlGenerationHelper;

        Sql.Append("INSERT INTO ")
            .Append(helper.DelimitIdentifier(mergeExpression.Table.Name, mergeExpression.Table.Schema));

        // A target table named "excluded" would shadow the excluded pseudo-row in DO UPDATE, so give it another name.
        if (string.Equals(mergeExpression.Table.Name, "excluded", StringComparison.OrdinalIgnoreCase))
        {
            var alias = mergeExpression.Table.Alias is { } tableAlias
                && !string.Equals(tableAlias, "excluded", StringComparison.OrdinalIgnoreCase)
                    ? tableAlias
                    : "t";
            Sql.Append(AliasSeparator).Append(helper.DelimitIdentifier(alias));
        }

        Sql.Append(" (");
        AppendList(mergeExpression.WhenNotMatched, s => Sql.Append(helper.DelimitIdentifier(s.Column.Name)));
        Sql.AppendLine(")");

        Sql.Append("SELECT ");
        AppendList(mergeExpression.WhenNotMatched, s => Visit(s.Value));
        Sql.AppendLine().Append("FROM ");
        Visit(mergeExpression.Source);

        // Without a WHERE clause, ON CONFLICT would be parsed as a join constraint.
        Sql.AppendLine().Append("WHERE true");

        Sql.AppendLine().Append("ON CONFLICT (");
        AppendList(mergeExpression.Match, s => Sql.Append(helper.DelimitIdentifier(s.Column.Name)));
        Sql.Append(")");

        if (mergeExpression.WhenMatched is null)
        {
            Sql.Append(" DO NOTHING");
        }
        else
        {
            var targetColumns = new Dictionary<string, string>();
            foreach (var insert in mergeExpression.WhenNotMatched)
            {
                if (insert.Value is ColumnExpression column && column.TableAlias == mergeExpression.Source.Alias)
                {
                    targetColumns.TryAdd(column.Name, insert.Column.Name);
                }
            }

            _excludedColumns = (mergeExpression.Source.Alias!, targetColumns);

            Sql.AppendLine(" DO UPDATE SET");
            AppendList(
                mergeExpression.WhenMatched,
                s =>
                {
                    Sql.Append(helper.DelimitIdentifier(s.Column.Name)).Append(" = ");
                    Visit(s.Value);
                },
                newLines: true);

            _excludedColumns = null;
        }

        if (mergeExpression.Returning is not null)
        {
            Sql.AppendLine().Append("RETURNING ");
            AppendList(mergeExpression.Returning, p => Visit(p.Expression));
        }

        Sql.Append(helper.StatementTerminator);

        void AppendList<T>(IReadOnlyList<T> items, Action<T> append, bool newLines = false)
        {
            for (var i = 0; i < items.Count; i++)
            {
                if (i > 0 && newLines)
                {
                    Sql.Append(",").AppendLine();
                }
                else if (i > 0)
                {
                    Sql.Append(", ");
                }

                append(items[i]);
            }
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override string GetOperator(SqlBinaryExpression binaryExpression)
        => binaryExpression.OperatorType == ExpressionType.Add
            && binaryExpression.Type == typeof(string)
                ? " || "
                : base.GetOperator(binaryExpression);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override void GenerateLimitOffset(SelectExpression selectExpression)
    {
        if (selectExpression.Limit != null
            || selectExpression.Offset != null)
        {
            Sql.AppendLine()
                .Append("LIMIT ");

            if (selectExpression.Limit is SqlConstantExpression { Value: int limitValue } constantLimit)
            {
                Visit(new SqlConstantExpression(Math.Max(limitValue, 0), constantLimit.IsSensitive, constantLimit.TypeMapping));
            }
            else if (selectExpression.Limit is { } limit)
            {
                Sql.Append("max(");
                Visit(limit);
                Sql.Append(", 0)");
            }
            else
            {
                Visit(new SqlConstantExpression(-1, selectExpression.Offset!.TypeMapping));
            }

            if (selectExpression.Offset != null)
            {
                Sql.Append(" OFFSET ");

                Visit(selectExpression.Offset);
            }
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override void GenerateSetOperationOperand(SetOperationBase setOperation, SelectExpression operand)
    {
        // Most databases support parentheses around set operations to determine evaluation order, but SQLite does not;
        // however, we can instead wrap the nested set operation in a SELECT * FROM () to achieve the same effect.
        // The following is a copy-paste of the base implementation from QuerySqlGenerator, adding the SELECT.

        if (
            // INTERSECT has higher precedence over UNION and EXCEPT, but otherwise evaluation is left-to-right.
            // To preserve evaluation order, add parentheses whenever a set operation is nested within a different set operation
            // - including different distinctness.
            // In addition, EXCEPT is non-commutative (unlike UNION/INTERSECT), so add parentheses for that case too (see #36105).
            (TryUnwrapBareSetOperation(operand, out var nestedSetOperation)
                && (nestedSetOperation is ExceptExpression
                    || nestedSetOperation.GetType() != setOperation.GetType()
                    || nestedSetOperation.IsDistinct != setOperation.IsDistinct))
            ||
            // ValuesExpression with multiple rows uses UNION ALL by default.
            // We wrap it in a SELECT * FROM () to ensure that the rows are treated as a single set operation.
            (operand is { Tables: [ValuesExpression { RowValues.Count: > 1 }] }))
        {
            Sql.AppendLine("SELECT * FROM (");

            using (Sql.Indent())
            {
                Visit(operand);
            }

            Sql.AppendLine().Append(")");
        }
        else
        {
            Visit(operand);
        }

        static bool TryUnwrapBareSetOperation(SelectExpression selectExpression, [NotNullWhen(true)] out SetOperationBase? setOperation)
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
    }

    private void GenerateGlob(GlobExpression globExpression, bool negated = false)
    {
        Visit(globExpression.Match);

        if (negated)
        {
            Sql.Append(" NOT");
        }

        Sql.Append(" GLOB ");
        Visit(globExpression.Pattern);
    }

    private void GenerateRegexp(RegexpExpression regexpExpression, bool negated = false)
    {
        Visit(regexpExpression.Match);

        if (negated)
        {
            Sql.Append(" NOT");
        }

        Sql.Append(" REGEXP ");
        Visit(regexpExpression.Pattern);
    }

    private void GenerateAggregateFunction(SqliteAggregateFunctionExpression aggregateFunctionExpression)
    {
        Sql.Append(aggregateFunctionExpression.Name).Append("(");

        for (var i = 0; i < aggregateFunctionExpression.Arguments.Count; i++)
        {
            if (i > 0)
            {
                Sql.Append(", ");
            }

            Visit(aggregateFunctionExpression.Arguments[i]);
        }

        // Unlike SQL Server's "WITHIN GROUP (ORDER BY ...)", SQLite renders the ordering inside the function
        // parentheses: group_concat(value, separator ORDER BY ...). Supported since SQLite 3.44.0.
        if (aggregateFunctionExpression.Orderings.Count > 0)
        {
            Sql.Append(" ORDER BY ");

            for (var i = 0; i < aggregateFunctionExpression.Orderings.Count; i++)
            {
                if (i > 0)
                {
                    Sql.Append(", ");
                }

                Visit(aggregateFunctionExpression.Orderings[i]);
            }
        }

        Sql.Append(")");
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual void GenerateJsonEach(JsonEachExpression jsonEachExpression)
    {
        // json_each docs: https://www.sqlite.org/json1.html#jeach

        // json_each is a regular table-valued function; however, since it accepts an (optional) JSONPATH argument - which we represent
        // as IReadOnlyList<PathSegment>, and that can only be rendered as a string here in the QuerySqlGenerator, we have a special
        // expression type for it.
        Sql.Append("json_each(");

        Visit(jsonEachExpression.Json);

        var path = jsonEachExpression.Path;

        if (path is not null)
        {
            Sql.Append(", ");

            GenerateJsonPath(path);
        }

        Sql.Append(")");

        Sql.Append(AliasSeparator).Append(Dependencies.SqlGenerationHelper.DelimitIdentifier(jsonEachExpression.Alias));
    }

    private void GenerateJsonPath(IReadOnlyList<PathSegment> path)
    {
        Sql.Append("'$");

        for (var i = 0; i < path.Count; i++)
        {
            switch (path[i])
            {
                case { PropertyName: { } propertyName }:
                    Sql.Append(".").Append(Dependencies.SqlGenerationHelper.DelimitJsonPathElement(propertyName));
                    break;

                case { ArrayIndex: { } arrayIndex }:
                    Sql.Append("[");

                    if (arrayIndex is SqlConstantExpression)
                    {
                        Visit(arrayIndex);
                    }
                    else
                    {
                        Sql.Append("' || ");
                        Visit(arrayIndex);
                        Sql.Append(" || '");
                    }

                    Sql.Append("]");
                    break;

                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

        Sql.Append("'");
    }

    /// <summary>
    ///     Generates SQL for a constant.
    /// </summary>
    /// <param name="sqlConstantExpression">The <see cref="SqlConstantExpression" /> for which to generate SQL.</param>
    protected override Expression VisitSqlConstant(SqlConstantExpression sqlConstantExpression)
    {
        // Certain JSON functions (e.g. json_set()) accept a JSONPATH argument - this is (currently) flown here as a SqlConstantExpression
        // over IReadOnlyList<PathSegment>. Render that to a string here.
        if (sqlConstantExpression is { Value: IReadOnlyList<PathSegment> path })
        {
            GenerateJsonPath(path);
            return sqlConstantExpression;
        }

        return base.VisitSqlConstant(sqlConstantExpression);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitJsonScalar(JsonScalarExpression jsonScalarExpression)
    {
        Visit(jsonScalarExpression.Json);

        // TODO: Stop producing empty JsonScalarExpressions, #30768
        var path = jsonScalarExpression.Path;
        if (path.Count == 0)
        {
            return jsonScalarExpression;
        }

        var inJsonpathString = false;

        for (var i = 0; i < path.Count; i++)
        {
            // Note that we don't use GenerateJsonPath() to generate the JSONPATH string here, since we take advantage of SQLite's ->> operator
            // for JsonScalarExpression.
            var pathSegment = path[i];
            var isLast = i == path.Count - 1;

            switch (pathSegment)
            {
                case { PropertyName: { } propertyName }:
                    if (inJsonpathString)
                    {
                        Sql.Append(".").Append(Dependencies.SqlGenerationHelper.DelimitJsonPathElement(propertyName));
                        continue;
                    }

                    Sql.Append(" ->> ");

                    var delimitedPropertyName = Dependencies.SqlGenerationHelper.DelimitJsonPathElement(propertyName);

                    // No need to start a $. JSONPATH string if we're the last segment or the next segment isn't a constant
                    if (isLast || path[i + 1] is { ArrayIndex: not null and not SqlConstantExpression })
                    {
                        // A plain label is matched literally by SQLite, so a name that had to be quoted needs a full JSONPATH;
                        // otherwise the quotes become part of the key being looked up.
                        Sql.Append(delimitedPropertyName == propertyName ? "'" : "'$.").Append(delimitedPropertyName).Append("'");
                        continue;
                    }

                    Sql.Append("'$.").Append(delimitedPropertyName);
                    inJsonpathString = true;
                    continue;

                case { ArrayIndex: SqlConstantExpression arrayIndex }:
                    if (inJsonpathString)
                    {
                        Sql.Append("[");
                        Visit(pathSegment.ArrayIndex);
                        Sql.Append("]");
                        continue;
                    }

                    Sql.Append(" ->> ");

                    // No need to start a $. JSONPATH string if we're the last segment or the next segment isn't a constant
                    if (isLast || path[i + 1] is { ArrayIndex: not null and not SqlConstantExpression })
                    {
                        Visit(arrayIndex);
                        continue;
                    }

                    Sql.Append("'$[");
                    Visit(arrayIndex);
                    Sql.Append("]");
                    inJsonpathString = true;
                    continue;

                default:
                    if (inJsonpathString)
                    {
                        Sql.Append("'");
                        inJsonpathString = false;
                    }

                    Sql.Append(" ->> ");

                    Check.DebugAssert(pathSegment.ArrayIndex is not null);

                    var requiresParentheses = RequiresParentheses(jsonScalarExpression, pathSegment.ArrayIndex);
                    if (requiresParentheses)
                    {
                        Sql.Append("(");
                    }

                    Visit(pathSegment.ArrayIndex);

                    if (requiresParentheses)
                    {
                        Sql.Append(")");
                    }

                    continue;
            }
        }

        if (inJsonpathString)
        {
            Sql.Append("'");
        }

        return jsonScalarExpression;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitSqlUnary(SqlUnaryExpression sqlUnaryExpression)
    {
        switch (sqlUnaryExpression.OperatorType)
        {
            case ExpressionType.Convert:
                if (sqlUnaryExpression.Operand.Type == typeof(char)
                    && sqlUnaryExpression.Type.IsInteger())
                {
                    Sql.Append("unicode(");
                    Visit(sqlUnaryExpression.Operand);
                    Sql.Append(")");

                    return sqlUnaryExpression;
                }

                if (sqlUnaryExpression.Operand.Type.IsInteger()
                    && sqlUnaryExpression.Type == typeof(char))
                {
                    Sql.Append("char(");
                    Visit(sqlUnaryExpression.Operand);
                    Sql.Append(")");

                    return sqlUnaryExpression;
                }

                goto default;

            case ExpressionType.Not when sqlUnaryExpression.Type == typeof(bool):
                switch (sqlUnaryExpression.Operand)
                {
                    case GlobExpression globExpression:
                        GenerateGlob(globExpression, negated: true);
                        return sqlUnaryExpression;

                    case RegexpExpression regexpExpression:
                        GenerateRegexp(regexpExpression, negated: true);
                        return sqlUnaryExpression;
                }

                goto default;

            default:
                return base.VisitSqlUnary(sqlUnaryExpression);
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override bool TryGetOperatorInfo(SqlExpression expression, out int precedence, out bool isAssociative)
    {
        // See https://sqlite.org/lang_expr.html#operators_and_parse_affecting_attributes
        (precedence, isAssociative) = expression switch
        {
            SqlBinaryExpression sqlBinaryExpression => sqlBinaryExpression.OperatorType switch
            {
                ExpressionType.Multiply => (900, true),
                ExpressionType.Divide => (900, false),
                ExpressionType.Modulo => (900, false),
                ExpressionType.Add when sqlBinaryExpression.Type == typeof(string) => (1000, true),
                ExpressionType.Add when sqlBinaryExpression.Type != typeof(string) => (800, true),
                ExpressionType.Subtract => (800, false),
                ExpressionType.And => (600, true),
                ExpressionType.Or => (600, true),
                ExpressionType.LessThan => (500, false),
                ExpressionType.LessThanOrEqual => (500, false),
                ExpressionType.GreaterThan => (500, false),
                ExpressionType.GreaterThanOrEqual => (500, false),
                ExpressionType.Equal => (500, false),
                ExpressionType.NotEqual => (500, false),
                ExpressionType.AndAlso => (200, true),
                ExpressionType.OrElse => (100, true),

                _ => default,
            },

            SqlUnaryExpression sqlUnaryExpression => sqlUnaryExpression.OperatorType switch
            {
                ExpressionType.Convert => (1300, false),
                ExpressionType.Not when sqlUnaryExpression.Type != typeof(bool) => (1200, false),
                ExpressionType.Negate => (1200, false),
                ExpressionType.Equal => (500, false), // IS NULL
                ExpressionType.NotEqual => (500, false), // IS NOT NULL
                ExpressionType.Not when sqlUnaryExpression.Type == typeof(bool) => (300, false),

                _ => default,
            },

            CollateExpression => (1100, false),
            LikeExpression => (500, false),
            JsonScalarExpression => (1000, true),

            _ => default,
        };

        return precedence != default;
    }
}
