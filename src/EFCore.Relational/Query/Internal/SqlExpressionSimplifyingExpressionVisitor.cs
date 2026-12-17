// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace Microsoft.EntityFrameworkCore.Query.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public class SqlExpressionSimplifyingExpressionVisitor(
    ISqlExpressionFactory _sqlExpressionFactory,
    bool _useRelationalNulls) : ExpressionVisitor
{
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
            case ShapedQueryExpression shapedQueryExpression:
            {
                var newQueryExpression = Visit(shapedQueryExpression.QueryExpression);
                var newShaperExpression = Visit(shapedQueryExpression.ShaperExpression);

                return shapedQueryExpression.Update(newQueryExpression, newShaperExpression);
            }

            case ProjectionExpression projectionExpression:
            {
                var expression = ConvertProjectedConstant((SqlExpression)Visit(projectionExpression.Expression));

                // Preserve the projection's converter semantics when simplification strips a no-op CAST.
                if (expression.TypeMapping?.Converter != projectionExpression.Expression.TypeMapping?.Converter)
                {
                    expression = _sqlExpressionFactory.Convert(
                        expression, projectionExpression.Expression.Type, projectionExpression.Expression.TypeMapping);
                }
                else if (expression.Type != projectionExpression.Expression.Type)
                {
                    expression = new ClrTypeChangeExpression(
                        expression, projectionExpression.Expression.Type, projectionExpression.Expression.TypeMapping);
                }

                return projectionExpression.Update(expression);
            }

            // Strip no-op SQL CASTs: when the Convert's store type matches the operand's store type,
            // the CAST would be a no-op in SQL (e.g. CAST(column AS nvarchar(max)) when column is already nvarchar(max)).
            // This can occur in various situations, e.g. when a C# implicit conversion exists for a value-converted type
            // (see #36247 for more context on why we don't refrain from creating the CAST node during translation).
            // However, CASTs around constants are preserved: they serve to explicitly type the constant in SQL
            // (e.g. CAST(100 AS int)), which is important for some queries.
            // If the CLR type or type mapping changes though (e.g. an enum column with a string converter becoming a string),
            // retain them on a wrapper that doesn't affect the generated SQL.
            // Conversions between JSON-bound and native values must retain their SQL conversion.
            case SqlUnaryExpression
            {
                OperatorType: ExpressionType.Convert,
                Operand: not SqlConstantExpression and { TypeMapping.StoreType: var operandStoreType } operand,
                TypeMapping.StoreType: var convertStoreType
            } convertExpression when convertStoreType == operandStoreType
                && operand.TypeMapping.IsJson == convertExpression.TypeMapping.IsJson:
            {
                var visitedOperand = (SqlExpression)Visit(operand);

                return visitedOperand.Type == convertExpression.Type
                    && Equals(visitedOperand.TypeMapping, convertExpression.TypeMapping)
                        ? visitedOperand
                        : new ClrTypeChangeExpression(visitedOperand, convertExpression.Type, convertExpression.TypeMapping);
            }

            // Some providers render literals of these types as plain strings (e.g. '0001-01-01T00:00:00.0000000'), which the
            // database returns as text when projected; an explicit CAST makes it return the mapped store type instead.
            case SqlBinaryExpression sqlBinaryExpression:
                return SimplifySqlBinary(sqlBinaryExpression);

            case SqlFunctionExpression sqlFunctionExpression when IsCoalesce(sqlFunctionExpression):
            {
                var arguments = new List<SqlExpression>();
                foreach (var argument in sqlFunctionExpression.Arguments!)
                {
                    var newArgument = (SqlExpression)Visit(argument);
                    if (IsCoalesce(newArgument))
                    {
                        arguments.AddRange(((SqlFunctionExpression)newArgument).Arguments!);
                    }
                    else
                    {
                        arguments.Add(newArgument);
                    }
                }

                var distinctArguments = arguments.Distinct().ToList();

                return distinctArguments.Count > 1
                    ? new SqlFunctionExpression(
                        sqlFunctionExpression.Name,
                        distinctArguments,
                        sqlFunctionExpression.IsNullable,
                        argumentsPropagateNullability: distinctArguments.Select(_ => false).ToArray(),
                        sqlFunctionExpression.Type,
                        sqlFunctionExpression.TypeMapping)
                    : distinctArguments[0];
            }

            default:
                return base.VisitExtension(node);
        }

        static SqlExpression ConvertProjectedConstant(SqlExpression expression)
            => expression switch
            {
                SqlConstantExpression { Value: not null } constant when RequiresExplicitConvert(constant.Type)
                    => new SqlUnaryExpression(ExpressionType.Convert, constant, constant.Type, constant.TypeMapping),

                // The type of a CASE or of MIN/MAX is derived from their operands, so those must carry the type too.
                CaseExpression caseExpression
                    => caseExpression.Update(
                        caseExpression.Operand,
                        caseExpression.WhenClauses
                            .Select(c => new CaseWhenClause(c.Test, ConvertProjectedConstant(c.Result)))
                            .ToList(),
                        caseExpression.ElseResult is null ? null : ConvertProjectedConstant(caseExpression.ElseResult)),

                SqlFunctionExpression { IsBuiltIn: true, Instance: null, Arguments: [var argument] } function
                    when string.Equals(function.Name, "MIN", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(function.Name, "MAX", StringComparison.OrdinalIgnoreCase)
                    => function.Update(instance: null, [ConvertProjectedConstant(argument)]),

                _ => expression
            };

        static bool RequiresExplicitConvert(Type type)
            => type == typeof(Guid)
                || type == typeof(DateTime)
                || type == typeof(DateOnly)
                || type == typeof(TimeOnly)
                || type == typeof(TimeSpan)
                || type == typeof(DateTimeOffset);

        static bool IsCoalesce(SqlExpression sqlExpression)
            => sqlExpression is SqlFunctionExpression { IsBuiltIn: true, Instance: null } sqlFunctionExpression
                && string.Equals(sqlFunctionExpression.Name, "COALESCE", StringComparison.OrdinalIgnoreCase)
                && sqlFunctionExpression.Arguments?.Count > 1;
    }

    private static bool IsCompareTo([NotNullWhen(true)] CaseExpression? caseExpression)
    {
        if (caseExpression is { Operand: null, ElseResult: null, WhenClauses.Count: 3 }
            && caseExpression.WhenClauses.All(c => c is { Test: SqlBinaryExpression, Result: SqlConstantExpression { Value: int } }))
        {
            var whenClauses = caseExpression.WhenClauses.Select(c
                => new { Test = (SqlBinaryExpression)c.Test, ResultValue = (int)((SqlConstantExpression)c.Result).Value! }).ToList();

            if (whenClauses[0].Test.Left.Equals(whenClauses[1].Test.Left)
                && whenClauses[1].Test.Left.Equals(whenClauses[2].Test.Left)
                && whenClauses[0].Test.Right.Equals(whenClauses[1].Test.Right)
                && whenClauses[1].Test.Right.Equals(whenClauses[2].Test.Right)
                && whenClauses[0].Test.OperatorType == ExpressionType.Equal
                && whenClauses[1].Test.OperatorType == ExpressionType.GreaterThan
                && whenClauses[2].Test.OperatorType == ExpressionType.LessThan
                && whenClauses[0].ResultValue == 0
                && whenClauses[1].ResultValue == 1
                && whenClauses[2].ResultValue == -1)
            {
                return true;
            }
        }

        return false;
    }

    private SqlExpression OptimizeCompareTo(
        SqlBinaryExpression sqlBinaryExpression,
        int intValue,
        CaseExpression caseExpression)
    {
        var testLeft = ((SqlBinaryExpression)caseExpression.WhenClauses[0].Test).Left;
        var testRight = ((SqlBinaryExpression)caseExpression.WhenClauses[0].Test).Right;
        var operatorType = sqlBinaryExpression.Right is SqlConstantExpression
            ? sqlBinaryExpression.OperatorType
            : sqlBinaryExpression.OperatorType switch
            {
                ExpressionType.GreaterThan => ExpressionType.LessThan,
                ExpressionType.GreaterThanOrEqual => ExpressionType.LessThanOrEqual,
                ExpressionType.LessThan => ExpressionType.GreaterThan,
                ExpressionType.LessThanOrEqual => ExpressionType.GreaterThanOrEqual,
                _ => sqlBinaryExpression.OperatorType
            };

        return operatorType switch
        {
            // CompareTo(a, b) == 0 -> a == b
            // CompareTo(a, b) == 1 -> a > b
            // CompareTo(a, b) = -1 -> a < b
            ExpressionType.Equal => (SqlExpression)Visit(
                intValue switch
                {
                    0 => _sqlExpressionFactory.Equal(testLeft, testRight),
                    1 => _sqlExpressionFactory.GreaterThan(testLeft, testRight),
                    _ => _sqlExpressionFactory.LessThan(testLeft, testRight)
                }),
            // CompareTo(a, b) != 0 -> a != b
            // CompareTo(a, b) != 1 -> a <= b
            // CompareTo(a, b) != -1 -> a >= b
            ExpressionType.NotEqual => (SqlExpression)Visit(
                intValue switch
                {
                    0 => _sqlExpressionFactory.NotEqual(testLeft, testRight),
                    1 => _sqlExpressionFactory.LessThanOrEqual(testLeft, testRight),
                    _ => _sqlExpressionFactory.GreaterThanOrEqual(testLeft, testRight)
                }),
            // CompareTo(a, b) > 0 -> a > b
            // CompareTo(a, b) > 1 -> false
            // CompareTo(a, b) > -1 -> a >= b
            ExpressionType.GreaterThan => (SqlExpression)Visit(
                intValue switch
                {
                    0 => _sqlExpressionFactory.GreaterThan(testLeft, testRight),
                    1 => _sqlExpressionFactory.Constant(false, sqlBinaryExpression.TypeMapping),
                    _ => _sqlExpressionFactory.GreaterThanOrEqual(testLeft, testRight)
                }),
            // CompareTo(a, b) >= 0 -> a >= b
            // CompareTo(a, b) >= 1 -> a > b
            // CompareTo(a, b) >= -1 -> true
            ExpressionType.GreaterThanOrEqual => (SqlExpression)Visit(
                intValue switch
                {
                    0 => _sqlExpressionFactory.GreaterThanOrEqual(testLeft, testRight),
                    1 => _sqlExpressionFactory.GreaterThan(testLeft, testRight),
                    _ => _sqlExpressionFactory.Constant(true, sqlBinaryExpression.TypeMapping)
                }),
            // CompareTo(a, b) < 0 -> a < b
            // CompareTo(a, b) < 1 -> a <= b
            // CompareTo(a, b) < -1 -> false
            ExpressionType.LessThan => (SqlExpression)Visit(
                intValue switch
                {
                    0 => _sqlExpressionFactory.LessThan(testLeft, testRight),
                    1 => _sqlExpressionFactory.LessThanOrEqual(testLeft, testRight),
                    _ => _sqlExpressionFactory.Constant(false, sqlBinaryExpression.TypeMapping)
                }),

            _ => (SqlExpression)Visit(
                intValue switch
                {
                    0 => _sqlExpressionFactory.LessThanOrEqual(testLeft, testRight),
                    1 => _sqlExpressionFactory.Constant(true, sqlBinaryExpression.TypeMapping),
                    _ => _sqlExpressionFactory.LessThan(testLeft, testRight)
                })
        };
    }

    private Expression SimplifySqlBinary(SqlBinaryExpression sqlBinaryExpression)
    {
        var sqlConstantComponent =
            sqlBinaryExpression.Left as SqlConstantExpression ?? sqlBinaryExpression.Right as SqlConstantExpression;
        var caseComponent = sqlBinaryExpression.Left as CaseExpression ?? sqlBinaryExpression.Right as CaseExpression;

        // CompareTo specific optimizations
        if (sqlConstantComponent != null
            && IsCompareTo(caseComponent)
            && sqlConstantComponent.Value is int intValue and > -2 and < 2
            && sqlBinaryExpression.OperatorType
                is ExpressionType.Equal
                or ExpressionType.NotEqual
                or ExpressionType.GreaterThan
                or ExpressionType.GreaterThanOrEqual
                or ExpressionType.LessThan
                or ExpressionType.LessThanOrEqual)
        {
            return OptimizeCompareTo(
                sqlBinaryExpression,
                intValue,
                caseComponent);
        }

        var left = (SqlExpression)Visit(sqlBinaryExpression.Left);
        var right = (SqlExpression)Visit(sqlBinaryExpression.Right);

        if (sqlBinaryExpression.OperatorType is not (ExpressionType.AndAlso or ExpressionType.OrElse)
            || !TryGetInExpressionCandidateInfo(left, out var leftCandidateInfo)
            || !TryGetInExpressionCandidateInfo(right, out var rightCandidateInfo)
            || leftCandidateInfo.ColumnExpression != rightCandidateInfo.ColumnExpression
            || leftCandidateInfo.OperationType != rightCandidateInfo.OperationType)
        {
            return sqlBinaryExpression.Update(left, right);
        }

        // for relational nulls we can't combine comparisons that contain null
        // a != 1 && a != null would be converted to a NOT IN (1, null), which never returns any results
        // we need to keep it in the original form so that a != null gets converted to a IS NOT NULL instead
        // for c# null semantics it's fine because null semantics visitor extracts null back into proper null checks
        var leftValues = leftCandidateInfo.ValueOrValues switch
        {
            IReadOnlyList<SqlExpression> v => v,
            SqlConstantExpression c when !_useRelationalNulls || c.Value is not null => [c],
            _ => null
        };

        var rightValues = rightCandidateInfo.ValueOrValues switch
        {
            IReadOnlyList<SqlExpression> v => v,
            SqlConstantExpression c when !_useRelationalNulls || c.Value is not null => [c],
            _ => null
        };

        if (leftValues is not null && rightValues is not null)
        {
            // Union:
            // a IN (1, 2) || a IN (2, 3) -> a IN (1, 2, 3)
            // a IN (1, 2) || a = 3 -> a IN (1, 2, 3)
            // a NOT IN (1, 2) && a <> 3 -> a NOT IN (1, 2, 3)

            // Intersection:
            // a IN (1, 2, 3) && a IN (2, 3, 4) -> a IN (2, 3)
            var inExpression = _sqlExpressionFactory.In(
                leftCandidateInfo.ColumnExpression,
                (leftCandidateInfo.OperationType, sqlBinaryExpression.OperatorType) is
                (ExpressionType.Equal, ExpressionType.OrElse) or (ExpressionType.NotEqual, ExpressionType.AndAlso)
                    ? leftValues.Union(rightValues).ToArray()
                    : leftValues.Intersect(rightValues).ToArray());

            return leftCandidateInfo.OperationType switch
            {
                ExpressionType.Equal => inExpression,
                ExpressionType.NotEqual => _sqlExpressionFactory.Not(inExpression),
                _ => throw new UnreachableException()
            };
        }

        return sqlBinaryExpression.Update(left, right);
    }

    private static bool TryGetInExpressionCandidateInfo(
        SqlExpression sqlExpression,
        out (ColumnExpression ColumnExpression, object ValueOrValues, ExpressionType OperationType) candidateInfo)
    {
        switch (sqlExpression)
        {
            case SqlUnaryExpression { OperatorType: ExpressionType.Not } sqlUnaryExpression
                when TryGetInExpressionCandidateInfo(sqlUnaryExpression.Operand, out var inner):
            {
                candidateInfo = (inner.ColumnExpression, inner.ValueOrValues,
                    inner.OperationType == ExpressionType.Equal ? ExpressionType.NotEqual : ExpressionType.Equal);

                return true;
            }

            case SqlBinaryExpression { OperatorType: ExpressionType.Equal or ExpressionType.NotEqual } sqlBinaryExpression:
            {
                var column = sqlBinaryExpression.Left as ColumnExpression ?? sqlBinaryExpression.Right as ColumnExpression;
                var constant = sqlBinaryExpression.Left as SqlConstantExpression ?? sqlBinaryExpression.Right as SqlConstantExpression;

                if (column != null && constant != null)
                {
                    candidateInfo = (column, constant, sqlBinaryExpression.OperatorType);
                    return true;
                }

                goto default;
            }

            case InExpression { Item: ColumnExpression column, Subquery: null, Values: { } values }:
            {
                candidateInfo = (column, values, ExpressionType.Equal);

                return true;
            }

            default:
                candidateInfo = default;
                return false;
        }
    }
}
