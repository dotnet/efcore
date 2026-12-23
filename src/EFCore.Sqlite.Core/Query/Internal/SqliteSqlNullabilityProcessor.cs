// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace Microsoft.EntityFrameworkCore.Sqlite.Query.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public class SqliteSqlNullabilityProcessor : SqlNullabilityProcessor
{
    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public SqliteSqlNullabilityProcessor(
        RelationalParameterBasedSqlProcessorDependencies dependencies,
        RelationalParameterBasedSqlProcessorParameters parameters)
        : base(dependencies, parameters)
    {
    }

    /// <inheritdoc />
    protected override SqlExpression VisitSqlBinary(
        SqlBinaryExpression sqlBinaryExpression,
        bool allowOptimizedExpansion,
        out bool nullable)
    {
        if (sqlBinaryExpression is
            {
                OperatorType: ExpressionType.GreaterThan or ExpressionType.LessThanOrEqual,
                Left: SqlParameterExpression left,
                Right: SqlParameterExpression right
            }
            && SqliteTimeOnlyMethodTranslator.IsNativeText(left)
            && SqliteTimeOnlyMethodTranslator.IsNativeText(right)
            && !ParametersDecorator.IsNull(left.Name)
            && !ParametersDecorator.IsNull(right.Name))
        {
            // Specialize the wrapping branch without caching SQL that depends on parameter values.
            var values = ParametersDecorator.GetAndDisableCaching();
            if (values[left.Name] is TimeOnly start && values[right.Name] is TimeOnly end)
            {
                nullable = false;
                return Dependencies.SqlExpressionFactory.Constant(
                    sqlBinaryExpression.OperatorType == ExpressionType.GreaterThan ? start > end : start <= end,
                    sqlBinaryExpression.TypeMapping);
            }
        }

        return base.VisitSqlBinary(sqlBinaryExpression, allowOptimizedExpansion, out nullable);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    // SQLITE_MAX_VARIABLE_NUMBER defaults to 32766 since SQLite 3.32.0.
    [Experimental(EFDiagnostics.ExecuteMergeExperimental)]
    protected override int MaxValuesParameterCount
        => 32766;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override SqlExpression VisitCustomSqlExpression(
        SqlExpression sqlExpression,
        bool allowOptimizedExpansion,
        out bool nullable)
        => sqlExpression switch
        {
            GlobExpression globExpression => VisitGlob(globExpression, allowOptimizedExpansion, out nullable),
            RegexpExpression regexpExpression => VisitRegexp(regexpExpression, allowOptimizedExpansion, out nullable),
            SqliteAggregateFunctionExpression aggregateFunctionExpression
                => VisitAggregateFunction(aggregateFunctionExpression, allowOptimizedExpansion, out nullable),
            _ => base.VisitCustomSqlExpression(sqlExpression, allowOptimizedExpansion, out nullable)
        };

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual SqlExpression VisitGlob(
        GlobExpression globExpression,
        bool allowOptimizedExpansion,
        out bool nullable)
    {
        var match = Visit(globExpression.Match, out var matchNullable);
        var pattern = Visit(globExpression.Pattern, out var patternNullable);

        nullable = matchNullable || patternNullable;

        return globExpression.Update(match, pattern);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual SqlExpression VisitRegexp(
        RegexpExpression regexpExpression,
        bool allowOptimizedExpansion,
        out bool nullable)
    {
        Check.NotNull(regexpExpression);

        var match = Visit(regexpExpression.Match, out var matchNullable);
        var pattern = Visit(regexpExpression.Pattern, out var patternNullable);

        nullable = matchNullable || patternNullable;

        return regexpExpression.Update(match, pattern);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual SqlExpression VisitAggregateFunction(
        SqliteAggregateFunctionExpression aggregateFunctionExpression,
        bool allowOptimizedExpansion,
        out bool nullable)
    {
        nullable = aggregateFunctionExpression.IsNullable;

        SqlExpression[]? arguments = null;
        for (var i = 0; i < aggregateFunctionExpression.Arguments.Count; i++)
        {
            var visitedArgument = Visit(aggregateFunctionExpression.Arguments[i], out _);
            if (visitedArgument != aggregateFunctionExpression.Arguments[i] && arguments is null)
            {
                arguments = new SqlExpression[aggregateFunctionExpression.Arguments.Count];

                for (var j = 0; j < i; j++)
                {
                    arguments[j] = aggregateFunctionExpression.Arguments[j];
                }
            }

            arguments?[i] = visitedArgument;
        }

        OrderingExpression[]? orderings = null;
        for (var i = 0; i < aggregateFunctionExpression.Orderings.Count; i++)
        {
            var ordering = aggregateFunctionExpression.Orderings[i];
            var visitedOrdering = ordering.Update(Visit(ordering.Expression, out _));
            if (visitedOrdering != aggregateFunctionExpression.Orderings[i] && orderings is null)
            {
                orderings = new OrderingExpression[aggregateFunctionExpression.Orderings.Count];

                for (var j = 0; j < i; j++)
                {
                    orderings[j] = aggregateFunctionExpression.Orderings[j];
                }
            }

            orderings?[i] = visitedOrdering;
        }

        return arguments is not null || orderings is not null
            ? aggregateFunctionExpression.Update(
                arguments ?? aggregateFunctionExpression.Arguments,
                orderings ?? aggregateFunctionExpression.Orderings)
            : aggregateFunctionExpression;
    }

    /// <inheritdoc />
    protected override SqlExpression VisitSqlFunction(
        SqlFunctionExpression sqlFunctionExpression,
        bool allowOptimizedExpansion,
        out bool nullable)
    {
        var result = base.VisitSqlFunction(sqlFunctionExpression, allowOptimizedExpansion, out nullable);

        if (result is SqlFunctionExpression resultFunctionExpression
            && resultFunctionExpression.IsBuiltIn
            && string.Equals(resultFunctionExpression.Name, "ef_sum", StringComparison.OrdinalIgnoreCase))
        {
            nullable = false;

            var sqlExpressionFactory = Dependencies.SqlExpressionFactory;
            var resultType = resultFunctionExpression.Type.UnwrapNullableType();
            return sqlExpressionFactory.Coalesce(
                result,
                sqlExpressionFactory.Constant(resultType.GetDefaultValue(), resultType, resultFunctionExpression.TypeMapping),
                resultFunctionExpression.TypeMapping);
        }

        return result;
    }

#pragma warning disable EF1001
    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override bool IsCollectionTable(TableExpressionBase table, [NotNullWhen(true)] out Expression? collection)
    {
        if (table is TableValuedFunctionExpression { Name: "json_each", Schema: null, IsBuiltIn: true, Arguments: [var argument] })
        {
            collection = argument;
            return true;
        }

        return base.IsCollectionTable(table, out collection);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override TableExpressionBase UpdateParameterCollection(
        TableExpressionBase table,
        SqlParameterExpression newCollectionParameter)
        => table is TableValuedFunctionExpression { Arguments: [SqlParameterExpression] } jsonEachExpression
            ? jsonEachExpression.Update([newCollectionParameter])
            : base.UpdateParameterCollection(table, newCollectionParameter);
#pragma warning restore EF1001
}
