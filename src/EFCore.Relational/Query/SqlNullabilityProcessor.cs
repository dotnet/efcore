// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore.Query.Internal;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage.Internal;

namespace Microsoft.EntityFrameworkCore.Query;

/// <summary>
///     <para>
///         A class that processes a SQL tree based on nullability of nodes to apply null semantics in use and
///         optimize it based on parameter values.
///     </para>
///     <para>
///         This type is typically used by database providers (and other extensions). It is generally
///         not used in application code.
///     </para>
/// </summary>
public class SqlNullabilityProcessor : ExpressionVisitor
{
    private readonly List<ColumnExpression> _nonNullableColumns;
    private readonly List<ColumnExpression> _nullValueColumns;
    private readonly ISqlExpressionFactory _sqlExpressionFactory;

    /// <summary>
    ///     Tracks parameters for collection expansion, allowing reuse.
    /// </summary>
    private readonly Dictionary<SqlParameterExpression, List<SqlParameterExpression>> _collectionParameterExpansionMap;

    /// <summary>
    ///     Creates a new instance of the <see cref="SqlNullabilityProcessor" /> class.
    /// </summary>
    /// <param name="dependencies">Parameter object containing dependencies for this class.</param>
    /// <param name="parameters">Parameter object containing parameters for this class.</param>
    public SqlNullabilityProcessor(
        RelationalParameterBasedSqlProcessorDependencies dependencies,
        RelationalParameterBasedSqlProcessorParameters parameters)
    {
        Dependencies = dependencies;
        UseRelationalNulls = parameters.UseRelationalNulls;
        CollectionParameterTranslationMode = parameters.CollectionParameterTranslationMode;

        _sqlExpressionFactory = dependencies.SqlExpressionFactory;
        _nonNullableColumns = [];
        _nullValueColumns = [];
        _collectionParameterExpansionMap = [];
        ParametersDecorator = null!;
    }

    /// <summary>
    ///     Relational provider-specific dependencies for this service.
    /// </summary>
    protected virtual RelationalParameterBasedSqlProcessorDependencies Dependencies { get; }

    /// <summary>
    ///     A bool value indicating whether relational null semantics are in use.
    /// </summary>
    protected virtual bool UseRelationalNulls { get; }

    /// <summary>
    ///     A value indicating what translation mode to use.
    /// </summary>
    public virtual ParameterTranslationMode CollectionParameterTranslationMode { get; }

    /// <summary>
    ///     Dictionary of current parameter values in use.
    /// </summary>
    protected virtual ParametersCacheDecorator ParametersDecorator { get; private set; }

    /// <summary>
    ///     Processes a query expression to apply null semantics and optimize it.
    /// </summary>
    /// <param name="queryExpression">A query expression to process.</param>
    /// <param name="parametersDecorator">A decorator allowing access to parameters in a cache-safe way.</param>
    /// <returns>An optimized query expression.</returns>
    public virtual Expression Process(Expression queryExpression, ParametersCacheDecorator parametersDecorator)
    {
        _nonNullableColumns.Clear();
        _nullValueColumns.Clear();
        _collectionParameterExpansionMap.Clear();
        ParametersDecorator = parametersDecorator;

        var result = Visit(queryExpression);

        return result;
    }

    /// <summary>
    ///     Adds a column to non nullable columns list to further optimizations can take the column as non-nullable.
    /// </summary>
    /// <param name="columnExpression">A column expression to add.</param>
    protected virtual void AddNonNullableColumn(ColumnExpression columnExpression)
        => _nonNullableColumns.Add(columnExpression);

    /// <inheritdoc />
    protected override Expression VisitExtension(Expression node)
    {
        switch (node)
        {
            case SqlExpression sqlExpression:
                return Visit(sqlExpression, allowOptimizedExpansion: false, out _);

            case SelectExpression select:
                return Visit(select);

            case MergeExpression { SourceParameterName: { } sourceParameterName } mergeExpression:
                return Visit(mergeExpression.WithSourceRows(ExpandMergeSourceRows(mergeExpression, sourceParameterName)));

            case PredicateJoinExpressionBase join:
            {
                var newTable = VisitAndConvert(join.Table, nameof(VisitExtension));
                var newJoinPredicate = ProcessJoinPredicate(join.JoinPredicate);

                return join.Update(newTable, newJoinPredicate);
            }

            case ValuesExpression { ValuesParameter: { } valuesParameter } valuesExpression:
            {
                Check.DebugAssert(valuesParameter.TypeMapping is not null);
                Check.DebugAssert(valuesParameter.TypeMapping.ElementTypeMapping is not null);
                var elementTypeMapping = (RelationalTypeMapping)valuesParameter.TypeMapping.ElementTypeMapping;
                var queryParameters = ParametersDecorator.GetAndDisableCaching();
                var values = ((IEnumerable?)queryParameters[valuesParameter.Name])?.Cast<object?>().ToList() ?? [];

                var intTypeMapping = (IntTypeMapping?)Dependencies.TypeMappingSource.FindMapping(typeof(int));
                Check.DebugAssert(intTypeMapping is not null);
                var valuesOrderingCounter = 0;

                var processedValues = new List<RowValueExpression>();

                switch (valuesParameter.TranslationMode ?? CollectionParameterTranslationMode)
                {
                    case ParameterTranslationMode.MultipleParameters:
                    {
                        var expandedParameters = _collectionParameterExpansionMap.GetOrAddNew(valuesParameter);
                        var expandedParametersCounter = 0;
                        foreach (var value in values)
                        {
                            // Create parameter for value if we didn't create it yet,
                            // otherwise reuse it.
                            ExpandParameterIfNeeded(
                                valuesParameter.Name, expandedParameters, queryParameters, expandedParametersCounter, value,
                                elementTypeMapping);

                            processedValues.Add(
                                new RowValueExpression(
                                    ProcessValuesOrderingColumn(
                                        valuesExpression,
                                        [expandedParameters[expandedParametersCounter++]],
                                        intTypeMapping,
                                        ref valuesOrderingCounter)));
                        }

                        break;
                    }

                    case ParameterTranslationMode.Constant:
                    {
                        for (var i = 0; i < values.Count; i++)
                        {
                            var value = _sqlExpressionFactory.Constant(
                                values[i],
                                values[i]?.GetType() ?? typeof(object),
                                sensitive: true,
                                elementTypeMapping);

                            // We currently add explicit conversions on the first row (but not to the _ord column), to ensure that the inferred
                            // types are properly typed. See #30605 for removing that when not needed.
                            if (i == 0)
                            {
                                value = new SqlUnaryExpression(ExpressionType.Convert, value, value.Type, value.TypeMapping);
                            }

                            processedValues.Add(
                                new RowValueExpression(
                                    ProcessValuesOrderingColumn(
                                        valuesExpression,
                                        [value],
                                        intTypeMapping,
                                        ref valuesOrderingCounter)));
                        }

                        break;
                    }

                    default:
                        throw new UnreachableException();
                }

                // We've inlined the user-provided collection from the values parameter into the SQL VALUES expression: (VALUES (1), (2)...).
                // However, if the collection happens to be empty, this doesn't work as VALUES does not support empty sets. We convert it
                // to a SELECT ... WHERE false to produce an empty result set instead.
                if (processedValues.Count == 0)
                {
                    var select = new SelectExpression(
                        valuesExpression.Alias,
                        tables: [],
                        predicate: new SqlConstantExpression(false, Dependencies.TypeMappingSource.FindMapping(typeof(bool))),
                        groupBy: [],
                        having: null,
                        projections: valuesExpression.ColumnNames
                            .Select(n => new ProjectionExpression(
                                new SqlConstantExpression(value: null, elementTypeMapping.ClrType, elementTypeMapping), n))
                            .ToList(),
                        distinct: false,
                        orderings: [],
                        offset: null,
                        limit: null,
                        tags: ReadOnlySet<string>.Empty,
                        annotations: null,
                        sqlAliasManager: null!,
                        isMutable: false);

                    return select;
                }

                return valuesExpression.Update(processedValues);
            }

            default:
                return base.VisitExtension(node);
        }

        SqlExpression ProcessJoinPredicate(SqlExpression predicate)
        {
            // In LINQ equijoins, null is not equal null, just like in SQL
            // (https://learn.microsoft.com/dotnet/csharp/language-reference/keywords/join-clause#the-equals-operator).
            // As a result, we handle top-level join predicate equality in a special way, not using the generic Visit logic
            // (which would add null compensation).
            // However, when two anonymous types are being compared, the LINQ behavior *does* treat nulls as equal.
            // As a result, we differentiate between a single top-level comparison and multiple comparisons with ANDs.
            // See additional notes in RelationalQueryableMethodTranslatingExpressionVisitor.CreateJoinPredicate().
            switch (predicate)
            {
                case SqlBinaryExpression { OperatorType: ExpressionType.Equal } binary:
                    var left = Visit(binary.Left, allowOptimizedExpansion: true, out var leftNullable);
                    var right = Visit(binary.Right, allowOptimizedExpansion: true, out var rightNullable);

                    var result = OptimizeComparison(
                        binary.Update(left, right),
                        left,
                        right,
                        leftNullable,
                        rightNullable,
                        out _);

                    // Two nulls that are how a value is stored are equal, unlike two that are the absence of one.
                    if (leftNullable
                        && rightNullable
                        && !UseRelationalNulls
                        && result.Equals(binary.Update(left, right))
                        && ParametersDecorator.StoresValueAsNull(left.TypeMapping)
                        && ParametersDecorator.StoresValueAsNull(right.TypeMapping))
                    {
                        return ProcessComparison(binary.Update(left, right), leftNullable, rightNullable, optimize: true, out _);
                    }

                    // Two values that are how a null is stored aren't equal, just like two nulls.
                    if (result.Equals(binary.Update(left, right))
                        && StoresNullAsValue(left)
                        && StoresNullAsValue(right))
                    {
                        return _sqlExpressionFactory.AndAlso(
                            result,
                            _sqlExpressionFactory.NotEqual(left, _sqlExpressionFactory.Constant(null, left.Type, left.TypeMapping)));
                    }

                    return result;

                case SqlBinaryExpression
                {
                    OperatorType:
                    ExpressionType.AndAlso
                    or ExpressionType.NotEqual
                    or ExpressionType.GreaterThan
                    or ExpressionType.GreaterThanOrEqual
                    or ExpressionType.LessThan
                    or ExpressionType.LessThanOrEqual
                } binary:
                    return Visit(binary, allowOptimizedExpansion: true, out _);

                case SqlConstantExpression { Value: bool }:
                    return predicate;

                default:
                    throw new InvalidOperationException(
                        RelationalStrings.UnhandledExpressionInVisitor(predicate, predicate.GetType(), nameof(SqlNullabilityProcessor)));
            }
        }
    }

    /// <summary>
    ///     If we still have _ord column here (it was not removed by other optimizations),
    ///     we need to add value for it.
    /// </summary>
    /// <param name="valuesExpression">Expression where to look for ordering column.</param>
    /// <param name="expressions">Expressions for <see cref="RowValueExpression" />.</param>
    /// <param name="intTypeMapping">Type mapping for integer.</param>
    /// <param name="counter">Counter for constants for ordering column.</param>
    /// <returns>Row value with ordering, if needed.</returns>
    [EntityFrameworkInternal]
    protected virtual IReadOnlyList<SqlExpression> ProcessValuesOrderingColumn(
        ValuesExpression valuesExpression,
        IReadOnlyList<SqlExpression> expressions,
        IntTypeMapping intTypeMapping,
        ref int counter)
        => RelationalQueryableMethodTranslatingExpressionVisitor.ValuesOrderingColumnName.Equals( valuesExpression.ColumnNames[0], StringComparison.Ordinal) ? [_sqlExpressionFactory.Constant(counter++, intTypeMapping), .. expressions] : expressions;

    /// <summary>
    ///     Visits a <see cref="SelectExpression" />.
    /// </summary>
    /// <param name="selectExpression">A select expression to visit.</param>
    /// <param name="visitProjection">Allows skipping visiting the projection, for when it will be visited outside.</param>
    /// <returns>An optimized select expression.</returns>
    protected virtual SelectExpression Visit(SelectExpression selectExpression, bool visitProjection = true)
    {
        var tables = this.VisitAndConvert(selectExpression.Tables);
        var predicate = Visit(selectExpression.Predicate, allowOptimizedExpansion: true, out _);
        var groupBy = this.VisitAndConvert(selectExpression.GroupBy);
        var having = Visit(selectExpression.Having, allowOptimizedExpansion: true, out _);
        var projections = visitProjection ? this.VisitAndConvert(selectExpression.Projection) : selectExpression.Projection;
        var orderings = this.VisitAndConvert(selectExpression.Orderings);
        var offset = Visit(selectExpression.Offset, out _);
        var limit = Visit(selectExpression.Limit, out _);

        return selectExpression.Update(tables, predicate, groupBy, having, projections, orderings, offset, limit);
    }

    /// <summary>
    ///     Visits a <see cref="SqlExpression" /> and computes its nullability.
    /// </summary>
    /// <param name="sqlExpression">A sql expression to visit.</param>
    /// <param name="nullable">A bool value indicating whether the sql expression is nullable.</param>
    /// <returns>An optimized sql expression.</returns>
    [return: NotNullIfNotNull(nameof(sqlExpression))]
    protected virtual SqlExpression? Visit(SqlExpression? sqlExpression, out bool nullable)
        => Visit(sqlExpression, allowOptimizedExpansion: false, out nullable);

    /// <summary>
    ///     Visits a <see cref="SqlExpression" /> and computes its nullability.
    /// </summary>
    /// <param name="sqlExpression">A sql expression to visit.</param>
    /// <param name="allowOptimizedExpansion">A bool value indicating if optimized expansion which considers null value as false value is allowed.</param>
    /// <param name="nullable">A bool value indicating whether the sql expression is nullable.</param>
    /// <returns>An optimized sql expression.</returns>
    [return: NotNullIfNotNull(nameof(sqlExpression))]
    protected virtual SqlExpression? Visit(SqlExpression? sqlExpression, bool allowOptimizedExpansion, out bool nullable)
        => Visit(sqlExpression, allowOptimizedExpansion, preserveColumnNullabilityInformation: false, out nullable);

    [return: NotNullIfNotNull(nameof(sqlExpression))]
    private SqlExpression? Visit(
        SqlExpression? sqlExpression,
        bool allowOptimizedExpansion,
        bool preserveColumnNullabilityInformation,
        out bool nullable)
    {
        if (sqlExpression == null)
        {
            nullable = false;
            return sqlExpression;
        }

        var nonNullableColumnsCount = _nonNullableColumns.Count;
        var nullValueColumnsCount = _nullValueColumns.Count;
        var result = sqlExpression switch
        {
            AggregateFunctionExpression aggregateFunctionExpression
                => VisitAggregateFunction(aggregateFunctionExpression, allowOptimizedExpansion, out nullable),
            AtTimeZoneExpression sqlAtTimeZoneExpression
                => VisitAtTimeZone(sqlAtTimeZoneExpression, allowOptimizedExpansion, out nullable),
            CaseExpression caseExpression
                => VisitCase(caseExpression, allowOptimizedExpansion, out nullable),
            ClrTypeChangeExpression clrTypeChangeExpression
                => VisitClrTypeChange(clrTypeChangeExpression, allowOptimizedExpansion, out nullable),
            CollateExpression collateExpression
                => VisitCollate(collateExpression, allowOptimizedExpansion, out nullable),
            ColumnExpression columnExpression
                => VisitColumn(columnExpression, allowOptimizedExpansion, out nullable),
            GroupingSetsExpression groupingSetsExpression
                => VisitGroupingSets(groupingSetsExpression, out nullable),
            MergeColumnReferenceExpression mergeColumnReferenceExpression
                => VisitMergeColumnReference(mergeColumnReferenceExpression, out nullable),
            DistinctExpression distinctExpression
                => VisitDistinct(distinctExpression, allowOptimizedExpansion, out nullable),
            ExistsExpression existsExpression
                => VisitExists(existsExpression, allowOptimizedExpansion, out nullable),
            InExpression inExpression
                => VisitIn(inExpression, allowOptimizedExpansion, out nullable),
            LikeExpression likeExpression
                => VisitLike(likeExpression, allowOptimizedExpansion, out nullable),
            RowNumberExpression rowNumberExpression
                => VisitRowNumber(rowNumberExpression, allowOptimizedExpansion, out nullable),
            DenseRankExpression denseRankExpression
                => VisitDenseRank(denseRankExpression, out nullable),
            RowValueExpression rowValueExpression
                => VisitRowValue(rowValueExpression, allowOptimizedExpansion, out nullable),
            ScalarSubqueryExpression scalarSubqueryExpression
                => VisitScalarSubquery(scalarSubqueryExpression, allowOptimizedExpansion, out nullable),
            SqlBinaryExpression sqlBinaryExpression
                => VisitSqlBinary(sqlBinaryExpression, allowOptimizedExpansion, out nullable),
            SqlConstantExpression sqlConstantExpression
                => VisitSqlConstant(sqlConstantExpression, allowOptimizedExpansion, out nullable),
            SqlFragmentExpression sqlFragmentExpression
                => VisitSqlFragment(sqlFragmentExpression, allowOptimizedExpansion, out nullable),
            SqlFunctionExpression sqlFunctionExpression
                => VisitSqlFunction(sqlFunctionExpression, allowOptimizedExpansion, out nullable),
            SqlParameterExpression sqlParameterExpression
                => VisitSqlParameter(sqlParameterExpression, allowOptimizedExpansion, out nullable),
            SqlUnaryExpression sqlUnaryExpression
                => VisitSqlUnary(sqlUnaryExpression, allowOptimizedExpansion, out nullable),
            JsonScalarExpression jsonScalarExpression
                => VisitJsonScalar(jsonScalarExpression, allowOptimizedExpansion, out nullable),
#pragma warning disable EF9001 // Window function support is experimental
            WindowFunctionExpression windowFunctionExpression
                => VisitWindowFunction(windowFunctionExpression, allowOptimizedExpansion, out nullable),
#pragma warning restore EF9001
            _ => VisitCustomSqlExpression(sqlExpression, allowOptimizedExpansion, out nullable)
        };

        if (!preserveColumnNullabilityInformation)
        {
            RestoreNonNullableColumnsList(nonNullableColumnsCount);
            RestoreNullValueColumnsList(nullValueColumnsCount);
        }

        return result;
    }

    /// <summary>
    ///     Visits a custom <see cref="SqlExpression" /> added by providers and computes its nullability.
    /// </summary>
    /// <param name="sqlExpression">A sql expression to visit.</param>
    /// <param name="allowOptimizedExpansion">A bool value indicating if optimized expansion which considers null value as false value is allowed.</param>
    /// <param name="nullable">A bool value indicating whether the sql expression is nullable.</param>
    /// <returns>An optimized sql expression.</returns>
    protected virtual SqlExpression VisitCustomSqlExpression(
        SqlExpression sqlExpression,
        bool allowOptimizedExpansion,
        out bool nullable)
        => throw new InvalidOperationException(
            RelationalStrings.UnhandledExpressionInVisitor(sqlExpression, sqlExpression.GetType(), nameof(SqlNullabilityProcessor)));

    /// <summary>
    ///     Visits a <see cref="MergeColumnReferenceExpression" /> in the update clause of a merge and computes its nullability.
    /// </summary>
    /// <param name="mergeColumnReferenceExpression">A merge column reference to visit.</param>
    /// <param name="nullable">A bool value indicating whether the expression is nullable.</param>
    /// <returns>The expression, unchanged.</returns>
    [Experimental(EFDiagnostics.ExecuteMergeExperimental)]
    protected virtual SqlExpression VisitMergeColumnReference(
        MergeColumnReferenceExpression mergeColumnReferenceExpression,
        out bool nullable)
    {
        nullable = true;
        return mergeColumnReferenceExpression;
    }

    private List<RowValueExpression> ExpandMergeSourceRows(MergeExpression mergeExpression, string sourceParameterName)
    {
        // The SQL depends on the number of source rows, so the generated command can't be cached.
        var parameters = ParametersDecorator.GetAndDisableCaching();
        var rows = (IEnumerable?)parameters[sourceParameterName]
            ?? throw new InvalidOperationException(RelationalStrings.ExecuteMergeNullSource);
        var template = mergeExpression.SourceRows[0].Values;

        // A setter value parameter (e.g. from SetProperty<object>) is only known now; the column's type mapping wouldn't convert a value
        // of another type, so it would be written as-is.
        for (var i = 0; i < template.Count; i++)
        {
            ValidateMergeParameterValue(template[i], mergeExpression.InsertColumns[i]);
        }

        if (mergeExpression.UpdateSetters is { } updateSetters)
        {
            foreach (var setter in updateSetters)
            {
                ValidateMergeParameterValue(setter.Value, setter.ColumnName);
            }
        }

        var sourceRows = new List<RowValueExpression>();
        var parameterCounter = 0;
        foreach (var row in rows)
        {
            var values = new SqlExpression[template.Count];
            for (var i = 0; i < template.Count; i++)
            {
                if (template[i] is MergeSourceMemberExpression sourceMember)
                {
                    var parameterName = Uniquifier.Uniquify(
                        sourceParameterName, parameters, maxLength: int.MaxValue, uniquifier: ++parameterCounter);
                    parameters.Add(parameterName, sourceMember.GetValue(row));
                    values[i] = new SqlParameterExpression(
                        parameterName, sourceMember.Member.GetMemberType(), sourceMember.TypeMapping);
                }
                else
                {
                    values[i] = template[i];
                }
            }

            sourceRows.Add(new RowValueExpression(values));
        }

        return sourceRows;

        void ValidateMergeParameterValue(SqlExpression value, string columnName)
        {
            if (value is SqlParameterExpression { TypeMapping: { } typeMapping } parameter
                && parameters[parameter.Name] is { } parameterValue
                && !typeMapping.ClrType.UnwrapNullableType().IsInstanceOfType(parameterValue))
            {
                throw new InvalidOperationException(
                    RelationalStrings.ExecuteMergeParameterTypeMismatch(
                        parameterValue.GetType().ShortDisplayName(), columnName, typeMapping.ClrType.ShortDisplayName()));
            }
        }
    }

    /// <summary>
    ///     Visits an <see cref="AggregateFunctionExpression" /> and computes its nullability.
    /// </summary>
    /// <param name="aggregateFunctionExpression">An aggregate function expression to visit.</param>
    /// <param name="allowOptimizedExpansion">A bool value indicating if optimized expansion which considers null value as false value is allowed.</param>
    /// <param name="nullable">A bool value indicating whether the sql expression is nullable.</param>
    /// <returns>An optimized sql expression.</returns>
    protected virtual SqlExpression VisitAggregateFunction(
        AggregateFunctionExpression aggregateFunctionExpression,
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

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual SqlExpression VisitAtTimeZone(
        AtTimeZoneExpression atTimeZoneExpression,
        bool allowOptimizedExpansion,
        out bool nullable)
    {
        var operand = Visit(atTimeZoneExpression.Operand, out var operandNullable);
        var timeZone = Visit(atTimeZoneExpression.TimeZone, out var timeZoneNullable);

        nullable = operandNullable || timeZoneNullable;

        return atTimeZoneExpression.Update(operand, timeZone);
    }

    /// <summary>
    ///     Visits a <see cref="CaseExpression" /> and computes its nullability.
    /// </summary>
    /// <param name="caseExpression">A case expression to visit.</param>
    /// <param name="allowOptimizedExpansion">A bool value indicating if optimized expansion which considers null value as false value is allowed.</param>
    /// <param name="nullable">A bool value indicating whether the sql expression is nullable.</param>
    /// <returns>An optimized sql expression.</returns>
    protected virtual SqlExpression VisitCase(CaseExpression caseExpression, bool allowOptimizedExpansion, out bool nullable)
    {
        nullable = false;
        var currentNonNullableColumnsCount = _nonNullableColumns.Count;
        var currentNullValueColumnsCount = _nullValueColumns.Count;

        var operand = Visit(caseExpression.Operand, out _);
        var whenClauses = new List<CaseWhenClause>();
        var testIsCondition = caseExpression.Operand == null;

        // Column nullability known to hold for the clause being visited, because all the earlier tests have failed.
        var previousTestsNonNullableColumnsCount = currentNonNullableColumnsCount;

        var testEvaluatesToTrue = false;
        foreach (var whenClause in caseExpression.WhenClauses)
        {
            // we can use column nullability information we got from visiting Test, in the Result
            var test = Visit(
                whenClause.Test, allowOptimizedExpansion: testIsCondition, preserveColumnNullabilityInformation: true, out _);

            var testCondition = testIsCondition
                ? test
                : Visit(
                    _sqlExpressionFactory.Equal(operand!, test),
                    allowOptimizedExpansion: testIsCondition, preserveColumnNullabilityInformation: true, out _);

            if (IsTrue(testCondition))
            {
                testEvaluatesToTrue = true;
            }
            else if (IsFalse(testCondition))
            {
                // if test evaluates to 'false' we can remove the WhenClause
                RestoreNonNullableColumnsList(previousTestsNonNullableColumnsCount);
                RestoreNullValueColumnsList(currentNullValueColumnsCount);

                continue;
            }

            var newResult = Visit(whenClause.Result, allowOptimizedExpansion, out var resultNullable);

            nullable |= resultNullable;
            whenClauses.Add(new CaseWhenClause(test, newResult));
            RestoreNonNullableColumnsList(previousTestsNonNullableColumnsCount);
            RestoreNullValueColumnsList(currentNullValueColumnsCount);

            if (testIsCondition)
            {
                AddColumnNonNullabilityForFailedTest(test);
                previousTestsNonNullableColumnsCount = _nonNullableColumns.Count;
            }

            // if test evaluates to 'true' we can remove every condition that comes after, including ElseResult
            if (testEvaluatesToTrue)
            {
                // if the first When clause is always satisfied, simply return its result
                if (whenClauses.Count == 1)
                {
                    return whenClauses[0].Result;
                }

                break;
            }
        }

        SqlExpression? elseResult = null;
        if (!testEvaluatesToTrue)
        {
            elseResult = Visit(caseExpression.ElseResult, allowOptimizedExpansion, out var elseResultNullable);
            nullable |= elseResultNullable;

            // if there is no 'else' there is a possibility of null, when none of the conditions are met
            // otherwise the result is nullable if any of the WhenClause results OR ElseResult is nullable
            nullable |= elseResult == null;
        }

        RestoreNonNullableColumnsList(currentNonNullableColumnsCount);
        RestoreNullValueColumnsList(currentNullValueColumnsCount);

        // if there are no whenClauses left (e.g. their tests evaluated to false):
        // - if there is Else block, return it
        // - if there is no Else block, return null
        if (whenClauses.Count == 0)
        {
            return elseResult ?? _sqlExpressionFactory.Constant(null, caseExpression.Type, caseExpression.TypeMapping);
        }

        if (IsNull(elseResult))
        {
            elseResult = null;
        }

        // optimize expressions such as expr != null ? expr : null and expr == null ? null : expr
        if (testIsCondition && whenClauses is [var clause] && (elseResult is null || IsNull(clause.Result)))
        {
            HashSet<SqlExpression> nullPropagatedOperands = [];

            var (test, expr) = elseResult is null
                ? (clause.Test, clause.Result)
                : (_sqlExpressionFactory.Not(clause.Test), elseResult);

            DetectNullPropagatingNodes(expr, nullPropagatedOperands);
            test = DropNotNullChecks(test, nullPropagatedOperands);

            if (IsTrue(test))
            {
                return expr;
            }

            if (elseResult != null)
            {
                test = _sqlExpressionFactory.Not(test);
            }

            whenClauses = [new CaseWhenClause(test, clause.Result)];
        }

        return _sqlExpressionFactory.Case(operand, whenClauses, elseResult, caseExpression);

        SqlExpression DropNotNullChecks(SqlExpression expression, HashSet<SqlExpression> nullPropagatedOperands)
            => expression switch
            {
                SqlUnaryExpression { OperatorType: ExpressionType.NotEqual } isNotNull
                    when nullPropagatedOperands.Contains(isNotNull.Operand)
                    => _sqlExpressionFactory.Constant(true, expression.Type, expression.TypeMapping),

                SqlBinaryExpression { OperatorType: ExpressionType.AndAlso } binary
                    => _sqlExpressionFactory.MakeBinary(
                        ExpressionType.AndAlso,
                        DropNotNullChecks(binary.Left, nullPropagatedOperands),
                        DropNotNullChecks(binary.Right, nullPropagatedOperands),
                        expression.TypeMapping,
                        expression)!,

                _ => expression,
            };

        // TODO: unify nullability computations
        static void DetectNullPropagatingNodes(SqlExpression expression, HashSet<SqlExpression> operands)
        {
            if (!operands.Add(expression))
            {
                return;
            }

            switch (expression)
            {
                case AtTimeZoneExpression atTimeZone:
                    DetectNullPropagatingNodes(atTimeZone.Operand, operands);
                    DetectNullPropagatingNodes(atTimeZone.TimeZone, operands);
                    break;

                case CollateExpression collate:
                    DetectNullPropagatingNodes(collate.Operand, operands);
                    break;

                case SqlUnaryExpression { OperatorType: not (ExpressionType.Equal or ExpressionType.NotEqual) } unary:
                    DetectNullPropagatingNodes(unary.Operand, operands);
                    break;

                case SqlBinaryExpression
                {
                    OperatorType: not (
                    ExpressionType.AndAlso or
                    ExpressionType.OrElse or
                    ExpressionType.Coalesce
                    )
                } binary:
                    DetectNullPropagatingNodes(binary.Left, operands);
                    DetectNullPropagatingNodes(binary.Right, operands);
                    break;

                case SqlFunctionExpression { IsNullable: true } func:
                    if (func.InstancePropagatesNullability is true)
                    {
                        DetectNullPropagatingNodes(func.Instance!, operands);
                    }

                    if (!func.IsNiladic)
                    {
                        for (var i = 0; i < func.ArgumentsPropagateNullability.Count; i++)
                        {
                            if (func.ArgumentsPropagateNullability[i])
                            {
                                DetectNullPropagatingNodes(func.Arguments[i], operands);
                            }
                        }
                    }

                    break;
            }
        }
    }

    /// <summary>
    ///     Visits a <see cref="ClrTypeChangeExpression" /> and computes its nullability.
    /// </summary>
    /// <param name="clrTypeChangeExpression">A CLR type change expression to visit.</param>
    /// <param name="allowOptimizedExpansion">Whether optimized expansion is allowed.</param>
    /// <param name="nullable">Whether the SQL expression is nullable.</param>
    /// <returns>An optimized SQL expression.</returns>
    protected virtual SqlExpression VisitClrTypeChange(
        ClrTypeChangeExpression clrTypeChangeExpression,
        bool allowOptimizedExpansion,
        out bool nullable)
        => clrTypeChangeExpression.Update(
            Visit(clrTypeChangeExpression.Operand, allowOptimizedExpansion, out nullable));

    /// <summary>
    ///     Visits a <see cref="CollateExpression" /> and computes its nullability.
    /// </summary>
    /// <param name="collateExpression">A collate expression to visit.</param>
    /// <param name="allowOptimizedExpansion">A bool value indicating if optimized expansion which considers null value as false value is allowed.</param>
    /// <param name="nullable">A bool value indicating whether the sql expression is nullable.</param>
    /// <returns>An optimized sql expression.</returns>
    protected virtual SqlExpression VisitCollate(
        CollateExpression collateExpression,
        bool allowOptimizedExpansion,
        out bool nullable)
        => collateExpression.Update(Visit(collateExpression.Operand, out nullable));

    /// <summary>
    ///     Visits a <see cref="ColumnExpression" /> and computes its nullability.
    /// </summary>
    /// <param name="columnExpression">A column expression to visit.</param>
    /// <param name="allowOptimizedExpansion">A bool value indicating if optimized expansion which considers null value as false value is allowed.</param>
    /// <param name="nullable">A bool value indicating whether the sql expression is nullable.</param>
    /// <returns>An optimized sql expression.</returns>
    protected virtual SqlExpression VisitColumn(
        ColumnExpression columnExpression,
        bool allowOptimizedExpansion,
        out bool nullable)
    {
        // The nullability of a column that isn't in the model, such as the value of an expanded collection, comes from its type.
        nullable = (columnExpression.IsNullable
                || columnExpression.Column is null && columnExpression.TypeMapping?.Converter.MayConvertToNull() == true)
            && !_nonNullableColumns.Contains(columnExpression);

        return columnExpression;
    }

    /// <summary>
    ///     Visits a <see cref="DistinctExpression" /> and computes its nullability.
    /// </summary>
    /// <param name="distinctExpression">A collate expression to visit.</param>
    /// <param name="allowOptimizedExpansion">A bool value indicating if optimized expansion which considers null value as false value is allowed.</param>
    /// <param name="nullable">A bool value indicating whether the sql expression is nullable.</param>
    /// <returns>An optimized sql expression.</returns>
    protected virtual SqlExpression VisitDistinct(
        DistinctExpression distinctExpression,
        bool allowOptimizedExpansion,
        out bool nullable)
        => distinctExpression.Update(Visit(distinctExpression.Operand, out nullable));

    /// <summary>
    ///     Visits an <see cref="ExistsExpression" /> and computes its nullability.
    /// </summary>
    /// <param name="existsExpression">An exists expression to visit.</param>
    /// <param name="allowOptimizedExpansion">A bool value indicating if optimized expansion which considers null value as false value is allowed.</param>
    /// <param name="nullable">A bool value indicating whether the sql expression is nullable.</param>
    /// <returns>An optimized sql expression.</returns>
    protected virtual SqlExpression VisitExists(
        ExistsExpression existsExpression,
        bool allowOptimizedExpansion,
        out bool nullable)
    {
        var subquery = Visit(existsExpression.Subquery);
        nullable = false;

        // if subquery has predicate which evaluates to false, we can simply return false
        // if the exists is negated we need to return true instead
        return IsFalse(subquery.Predicate)
            ? _sqlExpressionFactory.Constant(false, existsExpression.TypeMapping)
            : existsExpression.Update(subquery);
    }

    /// <summary>
    ///     Visits an <see cref="InExpression" /> and computes its nullability.
    /// </summary>
    /// <param name="inExpression">An in expression to visit.</param>
    /// <param name="allowOptimizedExpansion">A bool value indicating if optimized expansion which considers null value as false value is allowed.</param>
    /// <param name="nullable">A bool value indicating whether the sql expression is nullable.</param>
    /// <returns>An optimized sql expression.</returns>
    protected virtual SqlExpression VisitIn(InExpression inExpression, bool allowOptimizedExpansion, out bool nullable)
    {
        // SQL IN returns null when the item is null, and when the values (or subquery projection) contains NULL and no match was made.

        var item = Visit(inExpression.Item, out var itemNullable);
        inExpression = inExpression.Update(item, inExpression.Subquery, inExpression.Values, inExpression.ValuesParameter);

        if (inExpression.Subquery != null)
        {
            if (inExpression.Subquery.Projection is not [{ Expression: var subqueryProjection }])
            {
                // We don't currently support more than one projection in an IN subquery; but that's supported by SQL and may be supported
                // in the future (e.g. WHERE (x,y) IN ((1,2), (3,4))).
                throw new UnreachableException("Subqueries with multiple projections not yet supported in IN");
            }

            // There's a single column being projected out of the IN subquery; visit it separately so we get nullability info out.
            var subquery = Visit(inExpression.Subquery, visitProjection: false);

            // a IN (SELECT * FROM table WHERE false) => false
            if (IsFalse(subquery.Predicate))
            {
                nullable = false;

                return _sqlExpressionFactory.Constant(false, inExpression.TypeMapping);
            }

            // The projection is a value compared against the item rather than a predicate, so NULL can't be treated as false there
            // (e.g. FALSE IN (SELECT x > 1 ...) must match rows where x is NULL).
            var projectionExpression = Visit(subqueryProjection, allowOptimizedExpansion: false, out var projectionNullable);
            inExpression = inExpression.Update(
                item, subquery.Update(
                    subquery.Tables,
                    subquery.Predicate,
                    subquery.GroupBy,
                    subquery.Having,
                    projections: [subquery.Projection[0].Update(projectionExpression)],
                    subquery.Orderings,
                    subquery.Offset,
                    subquery.Limit));

            if (UseRelationalNulls)
            {
                nullable = itemNullable || projectionNullable;

                return inExpression;
            }

            nullable = false;

            // The elements of a parameter that are null are null in it, but the item is a value if that is how null is stored.
            if (projectionNullable
                && StoresNullAsValue(item)
                && TryMakeNonNullable(subquery, out var subqueryWithoutNulls, out var foundNulls))
            {
                inExpression = inExpression.Update(item, subqueryWithoutNulls);

                return foundNulls.Value
                    ? _sqlExpressionFactory.OrElse(
                        inExpression,
                        ItemEqualTo(
                            _sqlExpressionFactory.Constant(null, item.Type, item.TypeMapping), itemNullable, valueNullable: false))
                    : itemNullable && !allowOptimizedExpansion
                        ? _sqlExpressionFactory.AndAlso(inExpression, _sqlExpressionFactory.IsNotNull(item))
                        : inExpression;
            }

            switch ((itemNullable, projectionNullable))
            {
                // If both sides are non-nullable, IN never returns null, so is safe to use as-is.
                case (false, false):
                    return inExpression;

                case (true, false):
                    NullableItemWithNonNullableProjection:
                    // If the item is actually null (not just nullable) and the projection is non-nullable, just return false immediately:
                    // WHERE NULL IN (SELECT NonNullable FROM foo) -> false
                    if (IsNull(item))
                    {
                        return _sqlExpressionFactory.Constant(false, inExpression.TypeMapping);
                    }

                    // Otherwise, since the projection is non-nullable, NULL will only be returned if the item wasn't found. Use as-is
                    // in optimized expansion (NULL is interpreted as false anyway), or compensate for the item being possibly null:
                    // WHERE Nullable IN (SELECT NonNullable FROM foo) -> WHERE Nullable IN (SELECT NonNullable FROM foo) AND Nullable IS NOT NULL
                    // WHERE Nullable NOT IN (SELECT NonNullable FROM foo) -> WHERE Nullable NOT IN (SELECT NonNullable FROM foo) OR Nullable IS NULL
                    return allowOptimizedExpansion
                        ? inExpression
                        : _sqlExpressionFactory.AndAlso(inExpression, _sqlExpressionFactory.IsNotNull(item));

                case (false, true):
                {
                    // If the item is non-nullable but the subquery projection is nullable, NULL will only be returned if the item wasn't found
                    // (as with the above case).
                    // Use as-is in optimized expansion (NULL is interpreted as false anyway), or compensate by coalescing NULL to false:
                    // WHERE NonNullable IN (SELECT Nullable FROM foo) -> WHERE COALESCE(NonNullable IN (SELECT Nullable FROM foo), false)
                    if (allowOptimizedExpansion)
                    {
                        return inExpression;
                    }

                    // If the subquery happens to be a primitive collection (e.g. OPENJSON), pull out the null values from the parameter.
                    // Since the item is non-nullable, it can never match those null values, and all they do is cause the IN expression
                    // to return NULL if the item isn't found. So just remove them.
                    if (TryMakeNonNullable(subquery, out var nonNullableSubquery, out _))
                    {
                        return inExpression.Update(item, nonNullableSubquery);
                    }

                    // On SQL Server, EXISTS isn't less efficient than IN, and the additional COALESCE (and CASE/WHEN which it requires)
                    // add unneeded clutter (and possibly hurt perf). So allow providers to prefer EXISTS.
                    if (PreferExistsToInWithCoalesce)
                    {
                        goto TransformToExists;
                    }

                    return _sqlExpressionFactory.Coalesce(inExpression, _sqlExpressionFactory.Constant(false));
                }

                case (true, true):
                    // Worst case: both sides are nullable; that means that with IN, there's no way to distinguish between:
                    // a) The item was NULL and was found (e.g. NULL IN (1, 2, NULL) should yield true), and
                    // b) The item wasn't found (e.g. 3 IN (1, 2, NULL) should yield false)

                    // As a last resort, we can rewrite to an EXISTS subquery where we can generate a precise predicate to check for what we
                    // need. This unfortunately performs (significantly) worse than an IN expression, since it involves a correlated
                    // subquery, and can cause indexes to not get used.

                    // But before doing this, we check whether the subquery represents a simple parameterized collection (e.g. a bare
                    // OPENJSON call over a parameter in SQL Server), and if it is, rewrite the parameter to remove nulls so we can keep
                    // using IN.
                    if (TryMakeNonNullable(subquery, out var nonNullableSubquery2, out var foundNull))
                    {
                        inExpression = inExpression.Update(item, nonNullableSubquery2);

                        if (!foundNull.Value)
                        {
                            // There weren't any actual nulls inside the parameterized collection - we can jump to the case which handles
                            // that.
                            goto NullableItemWithNonNullableProjection;
                        }

                        // Nulls were found inside the parameterized collection, and removed. If the item is a null constant, just convert
                        // the whole thing to true.
                        if (IsNull(item))
                        {
                            return _sqlExpressionFactory.Constant(true, inExpression.TypeMapping);
                        }

                        // Otherwise we now need to compensate for the removed nulls outside, by adding OR item IS NULL.
                        // Note that this is safe in negated (non-optimized) contexts:
                        // WHERE item NOT IN ("foo", "bar") AND item IS NOT NULL
                        // When item is NULL, the item IS NOT NULL clause causes the whole thing to return false. Otherwise that clause
                        // can be ignored, and we have non-null item IN non-null list-of-values.
                        return _sqlExpressionFactory.OrElse(inExpression, _sqlExpressionFactory.IsNull(item));
                    }

                    TransformToExists:
                    // We unfortunately need to rewrite to EXISTS. We'll need to mutate the subquery to introduce the predicate inside it,
                    // but it might be referenced by other places in the tree, so we create a copy to work on.

                    // No need for a projection with EXISTS, clear it to get SELECT 1
                    subquery = subquery.Update(
                        subquery.Tables,
                        subquery.Predicate,
                        subquery.GroupBy,
                        subquery.Having,
                        [],
                        subquery.Orderings,
                        subquery.Offset,
                        subquery.Limit);

                    var predicate = Visit(
                        _sqlExpressionFactory.Equal(subqueryProjection, item), allowOptimizedExpansion: true, out _);
                    subquery.ApplyPredicate(predicate);
                    subquery.ClearOrdering();

                    return _sqlExpressionFactory.Exists(subquery);
            }
        }

        // Non-subquery case

        nullable = false;

        // For relational null semantics we don't need to extract null values from the array
        if (UseRelationalNulls)
        {
            inExpression = ProcessInExpressionValues(inExpression, removeNulls: false, out _, out _);

            return inExpression.Values! switch
            {
                [] => _sqlExpressionFactory.Constant(false, inExpression.TypeMapping),
                [var v] => _sqlExpressionFactory.Equal(inExpression.Item, v),
                [..] => inExpression
            };
        }

        // For all other scenarios, we need to compensate for the presence of nulls (constants/parameters) and nullables
        // (columns/arbitrary expressions) in the value list. The following visits all the values, removing nulls (but not nullables)
        // and returns the visited values with some information on what was found.
        inExpression = ProcessInExpressionValues(
            inExpression, removeNulls: true, out var valuesHasNull, out var nullableValues);

        // Do some simplifications for when the value list contains only zero or one values
        switch (inExpression.Values!)
        {
            // nullable IN (NULL) -> nullable IS NULL
            case [] when valuesHasNull && itemNullable:
                return _sqlExpressionFactory.IsNull(item);

            // a IN () -> false
            // non_nullable IN (NULL) -> false
            case []:
                return _sqlExpressionFactory.Constant(false, inExpression.TypeMapping);

            // a IN (1) -> a = 1
            // nullable IN (1, NULL) -> nullable IS NULL OR nullable = 1
            // The equality only matters when the item isn't null, so it needs no compensation for the item being null.
            case [var singleValue] when itemNullable && valuesHasNull:
                return _sqlExpressionFactory.OrElse(
                    ProcessNullNotNull(_sqlExpressionFactory.IsNull(item), operandNullable: true),
                    ItemEqualTo(singleValue, itemNullable: false, valueNullable: nullableValues.Count > 0));

            case [var singleValue]:
                return ItemEqualTo(singleValue, itemNullable, valueNullable: nullableValues.Count > 0);
        }

        // If the item is non-nullable and there are no nullables, return the expression without compensation; null has already been removed
        // as it will never match, and the expression doesn't return NULL in any case:
        // non_nullable IN (1, 2) -> non_nullable IN (1, 2)
        // non_nullable IN (1, 2, NULL) -> non_nullable IN (1, 2)
        if (!itemNullable && nullableValues.Count == 0)
        {
            return inExpression;
        }

        // If we're in optimized mode and the item isn't nullable (no matter what the values have), or there are no nulls/nullable values,
        // also return without compensation; null will only be returned if the item isn't found, and that will evaluate to false in
        // optimized mode:
        // non_nullable IN (1, 2, NULL, nullable) -> non_nullable IN (1, 2, nullable) (optimized)
        // nullable IN (1, 2) -> nullable IN (1, 2) (optimized)
        if (allowOptimizedExpansion && (!itemNullable || (!valuesHasNull && nullableValues.Count == 0)))
        {
            return inExpression;
        }

        // At this point, if there are any nullable values, we need to extract them out to create a pure, non-nullable/non-null list of
        // values. We'll add them back via separate equality checks.
        if (nullableValues.Count > 0)
        {
            var nullableValueSet = new HashSet<SqlExpression>(nullableValues, ReferenceEqualityComparer.Instance);
            inExpression = inExpression.Update(item, inExpression.Values!.Where(v => !nullableValueSet.Contains(v)).ToList());
        }

        SqlExpression result = inExpression;

        // If the item is nullable, we need to add compensation based on whether null was found in the values or not:
        // nullable IN (1, 2) -> nullable IN (1, 2) AND nullable IS NOT NULL (full)
        // nullable IN (1, 2, NULL) -> nullable IN (1, 2) OR nullable IS NULL (full)
        if (itemNullable)
        {
            result = valuesHasNull
                ? _sqlExpressionFactory.OrElse(inExpression, _sqlExpressionFactory.IsNull(item))
                : _sqlExpressionFactory.AndAlso(inExpression, _sqlExpressionFactory.IsNotNull(item));
        }

        // If there are no nullables, we're done.
        if (nullableValues.Count == 0)
        {
            return result;
        }

        // At this point we know that there are nullable values; we need to extract these out and add regular individual equality checks
        // for each one.
        // non_nullable IN (1, 2, nullable) -> non_nullable IN (1, 2) OR (non_nullable = nullable AND nullable IS NOT NULL) (full)
        // non_nullable IN (1, 2, NULL, nullable) -> non_nullable IN (1, 2) OR (non_nullable = nullable AND nullable IS NOT NULL) (full)
        return nullableValues.Aggregate(
            result,
            (expr, nullableValue) => _sqlExpressionFactory.OrElse(expr, ItemEqualTo(nullableValue, itemNullable, valueNullable: true)));

        // The item and the values have already been visited, and null compensation isn't idempotent (visiting a = b OR (a IS NULL AND
        // b IS NULL) again expands a = b a second time), so the comparison is processed from their known nullability rather than visited.
        SqlExpression ItemEqualTo(SqlExpression value, bool itemNullable, bool valueNullable)
        {
            if (allowOptimizedExpansion)
            {
                if (IsTrue(item) && item.TypeMapping!.Converter == null)
                {
                    return value;
                }

                if (IsTrue(value) && value.TypeMapping!.Converter == null)
                {
                    return item;
                }
            }

            var equal = _sqlExpressionFactory.Equal(item, value);

            return equal is SqlBinaryExpression binary
                ? ProcessComparison(binary, itemNullable, valueNullable, allowOptimizedExpansion, out _)
                : equal;
        }

        InExpression ProcessInExpressionValues(
            InExpression inExpression,
            bool removeNulls,
            out bool hasNull,
            out List<SqlExpression> nullables)
        {
            List<SqlExpression>? processedValues = null;
            (hasNull, nullables) = (false, []);

            if (inExpression.ValuesParameter is { } valuesParameter)
            {
                // The InExpression has a values parameter. Expand it out, embedding its values as constants into the SQL; disable SQL
                // caching.
                var elementTypeMapping = (RelationalTypeMapping)inExpression.ValuesParameter.TypeMapping!.ElementTypeMapping!;
                var parameters = ParametersDecorator.GetAndDisableCaching();
                var values = ((IEnumerable?)parameters[valuesParameter.Name])?.Cast<object?>().ToList() ?? [];

                processedValues = [];

                var translationMode = valuesParameter.TranslationMode ?? CollectionParameterTranslationMode;
                var expandedParameters = _collectionParameterExpansionMap.GetOrAddNew(valuesParameter);
                var expandedParametersCounter = 0;
                foreach (var value in values)
                {
                    if (removeNulls && ParametersDecorator.IsStoredAsNull(value, elementTypeMapping))
                    {
                        hasNull = true;
                        continue;
                    }

                    // A null that is stored as a value matches both that value and an item that is missing.
                    hasNull |= value is null && removeNulls && itemNullable;

                    switch (translationMode)
                    {
                        case ParameterTranslationMode.MultipleParameters:
                        // see #36311 for more info
                        case ParameterTranslationMode.Parameter:
                        {
                            // Create parameter for value if we didn't create it yet,
                            // otherwise reuse it.
                            ExpandParameterIfNeeded(
                                valuesParameter.Name, expandedParameters, parameters, expandedParametersCounter, value, elementTypeMapping);

                            processedValues.Add(expandedParameters[expandedParametersCounter++]);

                            break;
                        }

                        case ParameterTranslationMode.Constant:
                        {
                            processedValues.Add(
                                _sqlExpressionFactory.Constant(
                                    value, value?.GetType() ?? typeof(object), sensitive: true, elementTypeMapping));

                            break;
                        }

                        default:
                            throw new UnreachableException();
                    }
                }

                // Bucketization is a process used to group parameters into "buckets" of a fixed size when generating parameterized collections.
                // This helps mitigate query plan bloat by reducing the number of unique query plans generated for queries with varying numbers
                // of parameters. Instead of creating a new query plan for every possible parameter count, bucketization ensures that queries
                // with similar parameter counts share the same query plan.
                //
                // The size of each bucket is determined by the CalculateParameterBucketSize method, which dynamically calculates the bucket size
                // based on the total number of parameters and the type mapping of the collection elements. For example, smaller collections may
                // use smaller bucket sizes, while larger collections may use larger bucket sizes to balance performance and memory usage.
                //
                // If the number of parameters in the collection is not a multiple of the bucket size, padding is added to ensure the collection
                // fits into the nearest bucket. This padding uses the last value in the collection to fill the remaining slots.
                //
                // Providers can effectively disable bucketization by overriding the CalculateParameterBucketSize method to always return 1.
                //
                // Example:
                // Suppose a query has 12 parameters, and the bucket size is calculated as 10. The query will be padded with 8 additional
                // parameters (using the last value) to fit into the next bucket size of 20. This ensures that queries with 12, 13, or 19
                // parameters all share the same query plan, reducing query plan fragmentation.
                if (translationMode is ParameterTranslationMode.MultipleParameters)
                {
                    var padding = CalculateBucketPadding(values.Count, elementTypeMapping);
                    for (var i = 0; i < padding; i++)
                    {
                        // Create parameter for value if we didn't create it yet,
                        // otherwise reuse it.
                        ExpandParameterIfNeeded(
                            valuesParameter.Name, expandedParameters, parameters, values.Count + i, values[^1], elementTypeMapping);

                        processedValues.Add(expandedParameters[expandedParametersCounter++]);
                    }
                }
            }
            else
            {
                Check.DebugAssert(inExpression.Values is not null);

                for (var i = 0; i < inExpression.Values.Count; i++)
                {
                    var value = inExpression.Values[i];

                    if (IsNull(value))
                    {
                        hasNull = true;

                        if (removeNulls && processedValues is null)
                        {
                            CreateProcessedValues();
                        }

                        continue;
                    }

                    // A null that is stored as a value matches both that value and an item that is missing.
                    hasNull |= itemNullable && IsNullStoredAsValue(value);

                    var visitedValue = Visit(value, out var valueNullable);

                    if (valueNullable)
                    {
                        nullables.Add(visitedValue);
                    }

                    if (value != visitedValue && processedValues is null)
                    {
                        CreateProcessedValues();
                    }

                    processedValues?.Add(visitedValue);

                    void CreateProcessedValues()
                    {
                        processedValues = [with(inExpression.Values!.Count - 1)];
                        for (var j = 0; j < i; j++)
                        {
                            processedValues.Add(inExpression.Values[j]);
                        }
                    }
                }
            }

            return inExpression.Update(inExpression.Item, processedValues ?? inExpression.Values!);
        }
    }

    /// <summary>
    ///     Visits a <see cref="LikeExpression" /> and computes its nullability.
    /// </summary>
    /// <param name="likeExpression">A like expression to visit.</param>
    /// <param name="allowOptimizedExpansion">A bool value indicating if optimized expansion which considers null value as false value is allowed.</param>
    /// <param name="nullable">A bool value indicating whether the sql expression is nullable.</param>
    /// <returns>An optimized sql expression.</returns>
    protected virtual SqlExpression VisitLike(LikeExpression likeExpression, bool allowOptimizedExpansion, out bool nullable)
    {
        var match = Visit(likeExpression.Match, out var matchNullable);
        var pattern = Visit(likeExpression.Pattern, out var patternNullable);
        var escapeChar = Visit(likeExpression.EscapeChar, out var escapeCharNullable);

        SqlExpression result = likeExpression.Update(match, pattern, escapeChar);

        if (UseRelationalNulls)
        {
            nullable = matchNullable || patternNullable || escapeCharNullable;

            return result;
        }

        nullable = false;

        // The null semantics behavior we implement for LIKE is that it only returns true when both sides are non-null and match; any other
        // input returns false:
        // foo LIKE f% -> true
        // foo LIKE null -> false
        // null LIKE f% -> false
        // null LIKE null -> false

        if (IsNull(match) || IsNull(pattern) || IsNull(escapeChar))
        {
            return _sqlExpressionFactory.Constant(false, likeExpression.TypeMapping);
        }

        // A constant match-all pattern (%) returns true for all cases, except where the match string is null:
        // nullable_foo LIKE % -> foo IS NOT NULL
        // non_nullable_foo LIKE % -> true
        if (pattern is SqlConstantExpression { Value: "%" })
        {
            return matchNullable
                ? _sqlExpressionFactory.IsNotNull(match)
                : _sqlExpressionFactory.Constant(true, likeExpression.TypeMapping);
        }

        if (!allowOptimizedExpansion)
        {
            if (matchNullable)
            {
                result = _sqlExpressionFactory.AndAlso(result, GenerateNotNullCheck(match));
            }

            if (patternNullable)
            {
                result = _sqlExpressionFactory.AndAlso(result, GenerateNotNullCheck(pattern));
            }

            if (escapeChar is not null && escapeCharNullable)
            {
                result = _sqlExpressionFactory.AndAlso(result, GenerateNotNullCheck(escapeChar));
            }
        }

        return result;

        SqlExpression GenerateNotNullCheck(SqlExpression operand)
            => _sqlExpressionFactory.Not(
                ProcessNullNotNull(
                    _sqlExpressionFactory.IsNull(operand), operandNullable: true));
    }

    /// <summary>
    ///     Visits a <see cref="RowNumberExpression" /> and computes its nullability.
    /// </summary>
    /// <param name="rowNumberExpression">A row number expression to visit.</param>
    /// <param name="allowOptimizedExpansion">A bool value indicating if optimized expansion which considers null value as false value is allowed.</param>
    /// <param name="nullable">A bool value indicating whether the sql expression is nullable.</param>
    /// <returns>An optimized sql expression.</returns>
    protected virtual SqlExpression VisitRowNumber(
        RowNumberExpression rowNumberExpression,
        bool allowOptimizedExpansion,
        out bool nullable)
    {
        var changed = false;
        var partitions = new List<SqlExpression>();
        foreach (var partition in rowNumberExpression.Partitions)
        {
            var newPartition = Visit(partition, out _);
            changed |= newPartition != partition;
            partitions.Add(newPartition);
        }

        var orderings = new List<OrderingExpression>();
        foreach (var ordering in rowNumberExpression.Orderings)
        {
            var newOrdering = ordering.Update(Visit(ordering.Expression, out _));
            changed |= newOrdering != ordering;
            orderings.Add(newOrdering);
        }

        nullable = false;

        return changed
            ? rowNumberExpression.Update(partitions, orderings)
            : rowNumberExpression;
    }

    private SqlExpression VisitDenseRank(DenseRankExpression denseRankExpression, out bool nullable)
    {
        var changed = false;
        var orderings = new List<OrderingExpression>();
        foreach (var ordering in denseRankExpression.Orderings)
        {
            var newOrdering = ordering.Update(Visit(ordering.Expression, out _));
            changed |= newOrdering != ordering;
            orderings.Add(newOrdering);
        }

        nullable = false;

        return changed
            ? denseRankExpression.Update(orderings)
            : denseRankExpression;
    }

    /// <summary>
    ///     Visits a <see cref="WindowFunctionExpression" /> and computes its nullability.
    /// </summary>
    /// <param name="windowFunctionExpression">A window function expression to visit.</param>
    /// <param name="allowOptimizedExpansion">A bool value indicating if optimized expansion which considers null value as false value is allowed.</param>
    /// <param name="nullable">A bool value indicating whether the sql expression is nullable.</param>
    /// <returns>An optimized sql expression.</returns>
    [Experimental(EFDiagnostics.ExperimentalApi)]
    protected virtual SqlExpression VisitWindowFunction(
        WindowFunctionExpression windowFunctionExpression,
        bool allowOptimizedExpansion,
        out bool nullable)
    {
        // The window is what the function is evaluated over; it never makes a non-nullable function nullable (an aggregate always has
        // at least the current row in its partition), nor a nullable one non-nullable. So the nullability is the function's own:
        // COUNT(...) OVER (...) is never null, while AVG(x) OVER (...) is null for a partition in which every x is null.
        //
        // The aggregate's arguments are visited, but the aggregate node itself is not: SQL applies OVER to the aggregate, so nothing
        // may come between the two, whereas a provider is free to rewrite an aggregate into an expression which wraps it. Any such
        // wrapping has to go around the whole window function instead, as it does for SUM below.
        SqlExpression function;
        if (windowFunctionExpression.Function is SqlFunctionExpression sqlFunctionExpression)
        {
            var instance = sqlFunctionExpression.Instance is null ? null : Visit(sqlFunctionExpression.Instance, out _);

            List<SqlExpression>? visitedArguments = null;
            if (sqlFunctionExpression.Arguments is not null)
            {
                visitedArguments = [];
                foreach (var argument in sqlFunctionExpression.Arguments)
                {
                    visitedArguments.Add(Visit(argument, out _));
                }
            }

            function = sqlFunctionExpression.Update(instance, visitedArguments);
            nullable = sqlFunctionExpression.IsNullable;
        }
        else
        {
            function = Visit(windowFunctionExpression.Function, allowOptimizedExpansion: false, out nullable);
        }

        var changed = function != windowFunctionExpression.Function;

        var partitions = new List<SqlExpression>();
        foreach (var partition in windowFunctionExpression.Partitions)
        {
            var newPartition = Visit(partition, out _);
            changed |= newPartition != partition;
            partitions.Add(newPartition);
        }

        var orderings = new List<OrderingExpression>();
        foreach (var ordering in windowFunctionExpression.Orderings)
        {
            var newOrdering = ordering.Update(Visit(ordering.Expression, out _));
            changed |= newOrdering != ordering;
            orderings.Add(newOrdering);
        }

        var result = changed
            ? windowFunctionExpression.Update(function, partitions, orderings)
            : windowFunctionExpression;

        // SUM is null over a partition in which every value is null - the current row being in it doesn't help - whereas LINQ's Sum is
        // zero. So it gets the same COALESCE as a grouped SUM, around the window function rather than inside it.
        if (function is SqlFunctionExpression { IsBuiltIn: true } sumFunction
            && string.Equals(sumFunction.Name, "SUM", StringComparison.OrdinalIgnoreCase))
        {
            nullable = false;

            return CoalesceToZero(result);
        }

        return result;
    }

    /// <summary>
    ///     Visits a <see cref="GroupingSetsExpression" /> and computes its nullability.
    /// </summary>
    /// <param name="groupingSetsExpression">A grouping sets expression to visit.</param>
    /// <param name="nullable">A bool value indicating whether the sql expression is nullable.</param>
    /// <returns>An optimized sql expression.</returns>
    protected virtual SqlExpression VisitGroupingSets(GroupingSetsExpression groupingSetsExpression, out bool nullable)
    {
        nullable = false;

        return (SqlExpression)base.VisitExtension(groupingSetsExpression);
    }

    /// <summary>
    ///     Visits a <see cref="RowValueExpression" /> and computes its nullability.
    /// </summary>
    /// <param name="rowValueExpression">A row value expression to visit.</param>
    /// <param name="allowOptimizedExpansion">A bool value indicating if optimized expansion which considers null value as false value is allowed.</param>
    /// <param name="nullable">A bool value indicating whether the sql expression is nullable.</param>
    /// <returns>An optimized sql expression.</returns>
    protected virtual SqlExpression VisitRowValue(
        RowValueExpression rowValueExpression,
        bool allowOptimizedExpansion,
        out bool nullable)
    {
        // Note that we disallow optimized expansion, since the null vs. false distinction does matter inside the row's values
        var newValues = this.VisitAndConvert(rowValueExpression.Values);

        // The row value expression itself can never be null
        nullable = false;

        return rowValueExpression.Update(newValues);
    }

    /// <summary>
    ///     Visits a <see cref="ScalarSubqueryExpression" /> and computes its nullability.
    /// </summary>
    /// <param name="scalarSubqueryExpression">A scalar subquery expression to visit.</param>
    /// <param name="allowOptimizedExpansion">A bool value indicating if optimized expansion which considers null value as false value is allowed.</param>
    /// <param name="nullable">A bool value indicating whether the sql expression is nullable.</param>
    /// <returns>An optimized sql expression.</returns>
    protected virtual SqlExpression VisitScalarSubquery(
        ScalarSubqueryExpression scalarSubqueryExpression,
        bool allowOptimizedExpansion,
        out bool nullable)
    {
        // Note that even if the subquery's projection is non-nullable, the scalar subquery still returns NULL if no rows are found
        // (e.g. SELECT (SELECT 1 WHERE 1 = 2) IS NULL), so a scalar subquery is always nullable. Compare this with IN, where if the
        // subquery's projection is non-nullable, we can optimize based on that.
        nullable = true;

        return scalarSubqueryExpression.Update(Visit(scalarSubqueryExpression.Subquery));
    }

    /// <summary>
    ///     Visits a <see cref="SqlBinaryExpression" /> and computes its nullability.
    /// </summary>
    /// <param name="sqlBinaryExpression">A sql binary expression to visit.</param>
    /// <param name="allowOptimizedExpansion">A bool value indicating if optimized expansion which considers null value as false value is allowed.</param>
    /// <param name="nullable">A bool value indicating whether the sql expression is nullable.</param>
    /// <returns>An optimized sql expression.</returns>
    protected virtual SqlExpression VisitSqlBinary(
        SqlBinaryExpression sqlBinaryExpression,
        bool allowOptimizedExpansion,
        out bool nullable)
    {
        // Most optimizations are done in OptimizeComparison below, but this one
        // benefits from being done early.
        // Consider query: (x.NullableString == "Foo") == true
        // We recursively visit Left and Right, but when processing the left
        // side, allowOptimizedExpansion would be set to false (we only allow it
        // to trickle down to child nodes for AndAlso & OrElse operations), so
        // the comparison would get unnecessarily expanded. In order to avoid
        // this, we would need to modify the allowOptimizedExpansion calculation
        // to capture this scenario and then flow allowOptimizedExpansion to
        // OptimizeComparison. Instead, we just do the optimization right away
        // and the resulting code is clearer.
        if (allowOptimizedExpansion && sqlBinaryExpression.OperatorType == ExpressionType.Equal)
        {
            if (IsTrue(sqlBinaryExpression.Left) && sqlBinaryExpression.Left.TypeMapping!.Converter == null)
            {
                return Visit(sqlBinaryExpression.Right, allowOptimizedExpansion, out nullable);
            }

            if (IsTrue(sqlBinaryExpression.Right) && sqlBinaryExpression.Right.TypeMapping!.Converter == null)
            {
                return Visit(sqlBinaryExpression.Left, allowOptimizedExpansion, out nullable);
            }
        }

        var optimize = allowOptimizedExpansion;

        allowOptimizedExpansion = allowOptimizedExpansion
            && sqlBinaryExpression.OperatorType is ExpressionType.AndAlso or ExpressionType.OrElse;

        var currentNonNullableColumnsCount = _nonNullableColumns.Count;
        var currentNullValueColumnsCount = _nullValueColumns.Count;

        var left = Visit(
            sqlBinaryExpression.Left, allowOptimizedExpansion, preserveColumnNullabilityInformation: true, out var leftNullable);

        var leftNonNullableColumns = _nonNullableColumns.Skip(currentNonNullableColumnsCount).ToList();
        var leftNullValueColumns = _nullValueColumns.Skip(currentNullValueColumnsCount).ToList();
        if (sqlBinaryExpression.OperatorType != ExpressionType.AndAlso)
        {
            RestoreNonNullableColumnsList(currentNonNullableColumnsCount);
        }

        if (sqlBinaryExpression.OperatorType == ExpressionType.OrElse)
        {
            // in case of OrElse, we can assume all null value columns on the left side can be treated as non-nullable on the right
            // e.g. (a == null || b == null) || f(a, b)
            // f(a, b) will only be executed if a != null and b != null
            _nonNullableColumns.AddRange(_nullValueColumns.Skip(currentNullValueColumnsCount).ToList());
        }
        else
        {
            RestoreNullValueColumnsList(currentNullValueColumnsCount);
        }

        var right = Visit(
            sqlBinaryExpression.Right, allowOptimizedExpansion, preserveColumnNullabilityInformation: true, out var rightNullable);

        if (sqlBinaryExpression.OperatorType == ExpressionType.OrElse)
        {
            var intersect = leftNonNullableColumns.Intersect(_nonNullableColumns.Skip(currentNonNullableColumnsCount)).ToList();
            RestoreNonNullableColumnsList(currentNonNullableColumnsCount);
            _nonNullableColumns.AddRange(intersect);
        }
        else if (sqlBinaryExpression.OperatorType != ExpressionType.AndAlso)
        {
            // in case of AndAlso we already have what we need as the column information propagates from left to right
            RestoreNonNullableColumnsList(currentNonNullableColumnsCount);
        }

        if (sqlBinaryExpression.OperatorType == ExpressionType.AndAlso)
        {
            var intersect = leftNullValueColumns.Intersect(_nullValueColumns.Skip(currentNullValueColumnsCount)).ToList();
            RestoreNullValueColumnsList(currentNullValueColumnsCount);
            _nullValueColumns.AddRange(intersect);
        }
        else if (sqlBinaryExpression.OperatorType != ExpressionType.OrElse)
        {
            RestoreNullValueColumnsList(currentNullValueColumnsCount);
        }

        // nullableStringColumn + a -> COALESCE(nullableStringColumn, "") + a
        if (sqlBinaryExpression.OperatorType == ExpressionType.Add
            && sqlBinaryExpression.Type == typeof(string))
        {
            if (leftNullable)
            {
                left = AddNullConcatenationProtection(left, sqlBinaryExpression.TypeMapping!);
            }

            if (rightNullable)
            {
                right = AddNullConcatenationProtection(right, sqlBinaryExpression.TypeMapping!);
            }

            nullable = false;

            return sqlBinaryExpression.Update(left, right);
        }

        if (sqlBinaryExpression.OperatorType is ExpressionType.Equal or ExpressionType.NotEqual)
        {
            var processed = ProcessComparison(
                sqlBinaryExpression.Update(left, right), leftNullable, rightNullable, optimize, out nullable);

            if (processed is SqlUnaryExpression { Operand: ColumnExpression optimizedUnaryColumnOperand } optimizedUnary)
            {
                if (optimizedUnary.OperatorType == ExpressionType.NotEqual)
                {
                    _nonNullableColumns.Add(optimizedUnaryColumnOperand);
                }
                else if (optimizedUnary.OperatorType == ExpressionType.Equal)
                {
                    _nullValueColumns.Add(optimizedUnaryColumnOperand);
                }
            }

            return processed;
        }

        nullable = leftNullable || rightNullable;
        var result = sqlBinaryExpression.Update(left, right);

        if (nullable
            && !optimize
            && result.OperatorType
                is ExpressionType.GreaterThan
                or ExpressionType.GreaterThanOrEqual
                or ExpressionType.LessThan
                or ExpressionType.LessThanOrEqual)
        {
            // https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/builtin-types/nullable-value-types#lifted-operators
            // For the comparison operators <, >, <=, and >=, if one or both
            // operands are null, the result is false; otherwise, the contained
            // values of operands are compared.

            // if either operand is NULL, the SQL comparison would return NULL;
            // to match the C# semantics, replace expr with
            // CASE WHEN expr THEN TRUE ELSE FALSE

            nullable = false;
            return _sqlExpressionFactory.Case(
                [new CaseWhenClause(result, _sqlExpressionFactory.Constant(true, result.TypeMapping))],
                _sqlExpressionFactory.Constant(false, result.TypeMapping)
            );
        }

        if (result is { } sqlBinaryResult
            && sqlBinaryResult.OperatorType is ExpressionType.AndAlso or ExpressionType.OrElse)
        {
            return _sqlExpressionFactory.MakeBinary( // invoke MakeBinary simplifications
                sqlBinaryResult.OperatorType,
                sqlBinaryResult.Left,
                sqlBinaryResult.Right,
                sqlBinaryResult.TypeMapping,
                sqlBinaryResult)!;
        }

        return result;

        SqlExpression AddNullConcatenationProtection(SqlExpression argument, RelationalTypeMapping typeMapping)
            => argument is SqlConstantExpression or SqlParameterExpression
                ? _sqlExpressionFactory.Constant(string.Empty, typeMapping)
                : _sqlExpressionFactory.Coalesce(argument, _sqlExpressionFactory.Constant(string.Empty, typeMapping));
    }

    /// <summary>
    ///     Visits a <see cref="SqlConstantExpression" /> and computes its nullability.
    /// </summary>
    /// <param name="sqlConstantExpression">A sql constant expression to visit.</param>
    /// <param name="allowOptimizedExpansion">A bool value indicating if optimized expansion which considers null value as false value is allowed.</param>
    /// <param name="nullable">A bool value indicating whether the sql expression is nullable.</param>
    /// <returns>An optimized sql expression.</returns>
    protected virtual SqlExpression VisitSqlConstant(
        SqlConstantExpression sqlConstantExpression,
        bool allowOptimizedExpansion,
        out bool nullable)
    {
        nullable = IsNull(sqlConstantExpression);

        return sqlConstantExpression;
    }

    /// <summary>
    ///     Visits a <see cref="SqlFragmentExpression" /> and computes its nullability.
    /// </summary>
    /// <param name="sqlFragmentExpression">A sql fragment expression to visit.</param>
    /// <param name="allowOptimizedExpansion">A bool value indicating if optimized expansion which considers null value as false value is allowed.</param>
    /// <param name="nullable">A bool value indicating whether the sql expression is nullable.</param>
    /// <returns>An optimized sql expression.</returns>
    protected virtual SqlExpression VisitSqlFragment(
        SqlFragmentExpression sqlFragmentExpression,
        bool allowOptimizedExpansion,
        out bool nullable)
    {
        nullable = false;

        return sqlFragmentExpression;
    }

    /// <summary>
    ///     Visits a <see cref="SqlFunctionExpression" /> and computes its nullability.
    /// </summary>
    /// <param name="sqlFunctionExpression">A sql function expression to visit.</param>
    /// <param name="allowOptimizedExpansion">A bool value indicating if optimized expansion which considers null value as false value is allowed.</param>
    /// <param name="nullable">A bool value indicating whether the sql expression is nullable.</param>
    /// <returns>An optimized sql expression.</returns>
    protected virtual SqlExpression VisitSqlFunction(
        SqlFunctionExpression sqlFunctionExpression,
        bool allowOptimizedExpansion,
        out bool nullable)
    {
        if (sqlFunctionExpression is { IsBuiltIn: true, Arguments: not null }
            && string.Equals(sqlFunctionExpression.Name, "COALESCE", StringComparison.OrdinalIgnoreCase))
        {
            var coalesceArguments = new List<SqlExpression>();
            var coalesceNullable = true;
            foreach (var argument in sqlFunctionExpression.Arguments)
            {
                coalesceArguments.Add(Visit(argument, out var argumentNullable));
                if (!argumentNullable)
                {
                    coalesceNullable = false;
                    break;
                }
            }

            nullable = coalesceNullable;

            return coalesceArguments.Count == 1 ? coalesceArguments[0] : sqlFunctionExpression.Update( sqlFunctionExpression.Instance, coalesceArguments, argumentsPropagateNullability: coalesceArguments.Select(_ => false).ToArray() );
        }

        var useNullabilityPropagation = sqlFunctionExpression is { InstancePropagatesNullability: true };

        var instance = Visit(sqlFunctionExpression.Instance, out var nullableInstance);
        var hasNullableArgument = nullableInstance && sqlFunctionExpression is { InstancePropagatesNullability: true };

        if (sqlFunctionExpression.IsNiladic)
        {
            sqlFunctionExpression = sqlFunctionExpression.Update(instance, sqlFunctionExpression.Arguments);
        }
        else
        {
            var arguments = new SqlExpression[sqlFunctionExpression.Arguments.Count];
            for (var i = 0; i < arguments.Length; i++)
            {
                arguments[i] = Visit(sqlFunctionExpression.Arguments[i], out var nullableArgument);
                useNullabilityPropagation |= sqlFunctionExpression.ArgumentsPropagateNullability[i];
                hasNullableArgument |= nullableArgument && sqlFunctionExpression.ArgumentsPropagateNullability[i];
            }

            sqlFunctionExpression = sqlFunctionExpression.Update(instance, arguments);
        }

        if (sqlFunctionExpression.IsBuiltIn
            && string.Equals(sqlFunctionExpression.Name, "SUM", StringComparison.OrdinalIgnoreCase))
        {
            nullable = false;

            return CoalesceToZero(sqlFunctionExpression);
        }

        // if some of the {Instance,Arguments}PropagateNullability are true, use
        // the computed nullability information; otherwise rely only on IsNullable
        nullable = sqlFunctionExpression.IsNullable && (!useNullabilityPropagation || hasNullableArgument);
        return sqlFunctionExpression;
    }

    private SqlExpression CoalesceToZero(SqlExpression sum)
    {
        // The zero must be of the function's CLR type, since the type mapping's value converter (if any) is applied to it.
        var resultType = sum.Type.UnwrapNullableType();
        return _sqlExpressionFactory.Coalesce(
            sum,
            _sqlExpressionFactory.Constant(resultType.GetDefaultValue(), resultType, sum.TypeMapping),
            sum.TypeMapping);
    }

    /// <summary>
    ///     Visits a <see cref="SqlParameterExpression" /> and computes its nullability.
    /// </summary>
    /// <param name="sqlParameterExpression">A sql parameter expression to visit.</param>
    /// <param name="allowOptimizedExpansion">A bool value indicating if optimized expansion which considers null value as false value is allowed.</param>
    /// <param name="nullable">A bool value indicating whether the sql expression is nullable.</param>
    /// <returns>An optimized sql expression.</returns>
    protected virtual SqlExpression VisitSqlParameter(
        SqlParameterExpression sqlParameterExpression,
        bool allowOptimizedExpansion,
        out bool nullable)
    {
        if (IsNull(sqlParameterExpression))
        {
            nullable = true;

            // The value is kept if it is a converter that makes it null.
            return ParametersDecorator.IsNull(sqlParameterExpression.InvariantName)
                ? _sqlExpressionFactory.Constant(
                    null,
                    sqlParameterExpression.Type,
                    sqlParameterExpression.TypeMapping)
                : _sqlExpressionFactory.Constant(
                    ParametersDecorator.GetAndDisableCaching()[sqlParameterExpression.InvariantName],
                    sqlParameterExpression.Type,
                    sensitive: true,
                    sqlParameterExpression.TypeMapping);
        }

        nullable = false;

        if (sqlParameterExpression.TranslationMode is ParameterTranslationMode.Constant)
        {
            var parameters = ParametersDecorator.GetAndDisableCaching();

            return _sqlExpressionFactory.Constant(
                parameters[sqlParameterExpression.InvariantName],
                sqlParameterExpression.Type,
                sensitive: true,
                sqlParameterExpression.TypeMapping);
        }

        return sqlParameterExpression;
    }

    /// <summary>
    ///     Visits a <see cref="SqlUnaryExpression" /> and computes its nullability.
    /// </summary>
    /// <param name="sqlUnaryExpression">A sql unary expression to visit.</param>
    /// <param name="allowOptimizedExpansion">A bool value indicating if optimized expansion which considers null value as false value is allowed.</param>
    /// <param name="nullable">A bool value indicating whether the sql expression is nullable.</param>
    /// <returns>An optimized sql expression.</returns>
    protected virtual SqlExpression VisitSqlUnary(
        SqlUnaryExpression sqlUnaryExpression,
        bool allowOptimizedExpansion,
        out bool nullable)
    {
        var operand = Visit(sqlUnaryExpression.Operand, out var operandNullable);
        var updated = sqlUnaryExpression.Update(operand);

        if (sqlUnaryExpression.OperatorType is ExpressionType.Equal or ExpressionType.NotEqual)
        {
            var result = ProcessNullNotNull(updated, operandNullable);

            // result of IsNull/IsNotNull can never be null
            nullable = false;

            if (result is SqlUnaryExpression { Operand: ColumnExpression resultColumnOperand } resultUnary)
            {
                if (resultUnary.OperatorType == ExpressionType.NotEqual)
                {
                    _nonNullableColumns.Add(resultColumnOperand);
                }
                else if (resultUnary.OperatorType == ExpressionType.Equal)
                {
                    _nullValueColumns.Add(resultColumnOperand);
                }
            }

            return result;
        }

        nullable = operandNullable;

        return OptimizeNotExpression(updated);
    }

    /// <summary>
    ///     Visits a <see cref="JsonScalarExpression" /> and computes its nullability.
    /// </summary>
    /// <param name="jsonScalarExpression">A json scalar expression to visit.</param>
    /// <param name="allowOptimizedExpansion">A bool value indicating if optimized expansion which considers null value as false value is allowed.</param>
    /// <param name="nullable">A bool value indicating whether the sql expression is nullable.</param>
    /// <returns>An optimized sql expression.</returns>
    protected virtual SqlExpression VisitJsonScalar(
        JsonScalarExpression jsonScalarExpression,
        bool allowOptimizedExpansion,
        out bool nullable)
    {
        var json = Visit(jsonScalarExpression.Json, out var jsonNullable);

        nullable = jsonNullable || jsonScalarExpression.IsNullable;

        return jsonScalarExpression.Update(json);
    }

    /// <summary>
    ///     Determines whether an <see cref="InExpression" /> will be transformed to an <see cref="ExistsExpression" /> when it would
    ///     otherwise require complex compensation for null semantics.
    /// </summary>
    protected virtual bool PreferExistsToInWithCoalesce
        => false;

    /// <summary>
    ///     Gets the bucket size into which the parameters are padded when generating a parameterized collection
    ///     when using multiple parameters. This helps with query plan bloat.
    /// </summary>
    /// <param name="count">Number of value parameters.</param>
    /// <param name="elementTypeMapping">The type mapping for the collection element.</param>
    [EntityFrameworkInternal]
    protected virtual int CalculateParameterBucketSize(int count, RelationalTypeMapping elementTypeMapping)
        => count switch
        {
            <= 5 => 1,
            <= 150 => 10,
            <= 750 => 50,
            <= 2000 => 100,
            _ => 200,
        };

    /// <summary>
    ///     Calculates the number of padding parameters needed to align the total count to the nearest bucket size.
    /// </summary>
    /// <param name="count">Number of value parameters.</param>
    /// <param name="padFactor">Padding factor.</param>
    [EntityFrameworkInternal]
    protected virtual int CalculatePadding(int count, int padFactor)
        => (padFactor - (count % padFactor)) % padFactor;

    /// <summary>
    ///     Calculates the number of padding parameters to append to a multi-parameter collection expansion so that
    ///     parameter counts align to a shared bucket size. This is composed from <see cref="CalculateParameterBucketSize" />
    ///     and <see cref="CalculatePadding" />.
    /// </summary>
    /// <param name="count">Number of value parameters.</param>
    /// <param name="elementTypeMapping">The type mapping for the collection element.</param>
    [EntityFrameworkInternal]
    protected virtual int CalculateBucketPadding(int count, RelationalTypeMapping elementTypeMapping)
        => CalculatePadding(count, CalculateParameterBucketSize(count, elementTypeMapping));

    // Note that we can check parameter values for null since we cache by the parameter nullability; but we cannot do the same for bool.
    private bool IsNull(SqlExpression? expression)
        => expression switch
        {
            SqlConstantExpression constant => ParametersDecorator.IsStoredAsNull(constant.Value, constant.TypeMapping),
            SqlParameterExpression parameter => ParametersDecorator.IsNull(parameter.InvariantName, parameter.TypeMapping),
            _ => false
        };

    // Whether the converter of the expression stores null as a value.
    private bool StoresNullAsValue(SqlExpression expression)
        => expression.TypeMapping is { Converter.ConvertsNulls: true } typeMapping
            && !ParametersDecorator.IsStoredAsNull(null, typeMapping);

    // Whether the expression is a null that a converter stores as a value.
    private bool IsNullStoredAsValue(SqlExpression expression)
        => expression.TypeMapping?.Converter is { ConvertsNulls: true }
            && expression switch
            {
                SqlConstantExpression constant => constant.Value is null,
                SqlParameterExpression parameter => ParametersDecorator.IsNull(parameter.InvariantName),
                _ => false
            }
            && !IsNull(expression);

    private bool IsTrue(SqlExpression? expression)
        => expression is SqlConstantExpression { Value: true };

    private bool IsFalse(SqlExpression? expression)
        => expression is SqlConstantExpression { Value: false };

    private bool TryGetBool(SqlExpression? expression, out bool value)
    {
        if (expression is SqlConstantExpression { Value: bool b })
        {
            value = b;
            return true;
        }

        value = false;
        return false;
    }

    // A failed test is either false or null; only null checks are guaranteed to be false then, as they never evaluate to null.
    // A failed IS NOT NULL isn't recorded, as only OrElse consumes null value columns, and only those added within it.
    private void AddColumnNonNullabilityForFailedTest(SqlExpression test)
    {
        switch (test)
        {
            case SqlUnaryExpression { OperatorType: ExpressionType.Equal, Operand: ColumnExpression column }:
                _nonNullableColumns.Add(column);
                break;

            case SqlBinaryExpression { OperatorType: ExpressionType.OrElse } orElse:
                AddColumnNonNullabilityForFailedTest(orElse.Left);
                AddColumnNonNullabilityForFailedTest(orElse.Right);
                break;
        }
    }

    private void RestoreNonNullableColumnsList(int counter)
    {
        if (counter < _nonNullableColumns.Count)
        {
            _nonNullableColumns.RemoveRange(counter, _nonNullableColumns.Count - counter);
        }
    }

    private void RestoreNullValueColumnsList(int counter)
    {
        if (counter < _nullValueColumns.Count)
        {
            _nullValueColumns.RemoveRange(counter, _nullValueColumns.Count - counter);
        }
    }

    // Applies optimizations and null semantics to an Equal/NotEqual comparison whose operands have already been visited.
    private SqlExpression ProcessComparison(
        SqlBinaryExpression sqlBinaryExpression,
        bool leftNullable,
        bool rightNullable,
        bool optimize,
        out bool nullable)
    {
        var optimized = OptimizeComparison(
            sqlBinaryExpression,
            sqlBinaryExpression.Left,
            sqlBinaryExpression.Right,
            leftNullable,
            rightNullable,
            out nullable);

        // we assume that NullSemantics rewrite is only needed (on the current level)
        // if the optimization didn't make any changes.
        // Reason is that optimization can/will change the nullability of the resulting expression
        // and that information is not tracked/stored anywhere
        // so we can no longer rely on nullabilities that we computed earlier (leftNullable, rightNullable)
        // when performing null semantics rewrite.
        // It should be fine because current optimizations *radically* change the expression
        // (e.g. binary -> unary, or binary -> constant)
        // but we need to pay attention in the future if we introduce more subtle transformations here
        if (optimized.Equals(sqlBinaryExpression)
            && (leftNullable || rightNullable)
            && !UseRelationalNulls)
        {
            return RewriteNullSemantics(
                sqlBinaryExpression,
                sqlBinaryExpression.Left,
                sqlBinaryExpression.Right,
                leftNullable,
                rightNullable,
                optimize,
                out nullable);
        }

        return optimized;
    }

    private SqlExpression OptimizeComparison(
        SqlBinaryExpression sqlBinaryExpression,
        SqlExpression left,
        SqlExpression right,
        bool leftNullable,
        bool rightNullable,
        out bool nullable)
    {
        var leftNullValue = leftNullable && left is SqlConstantExpression or SqlParameterExpression;
        var rightNullValue = rightNullable && right is SqlConstantExpression or SqlParameterExpression;

        // a == null -> a IS NULL
        // a != null -> a IS NOT NULL
        if (rightNullValue)
        {
            var result = sqlBinaryExpression.OperatorType == ExpressionType.Equal
                ? ProcessNullNotNull(_sqlExpressionFactory.IsNull(left), leftNullable)
                : ProcessNullNotNull(_sqlExpressionFactory.IsNotNull(left), leftNullable);

            nullable = false;

            return result;
        }

        // null == a -> a IS NULL
        // null != a -> a IS NOT NULL
        if (leftNullValue)
        {
            var result = sqlBinaryExpression.OperatorType == ExpressionType.Equal
                ? ProcessNullNotNull(_sqlExpressionFactory.IsNull(right), rightNullable)
                : ProcessNullNotNull(_sqlExpressionFactory.IsNotNull(right), rightNullable);

            nullable = false;

            return result;
        }

        // A null that is stored as a value is equal both to that value and to an operand that is missing.
        // a == null -> a = 'value' OR a IS NULL
        // a != null -> a <> 'value' AND a IS NOT NULL
        if (leftNullable && IsNullStoredAsValue(right)
            || rightNullable && IsNullStoredAsValue(left))
        {
            nullable = false;

            var isNull = ProcessNullNotNull(_sqlExpressionFactory.IsNull(leftNullable ? left : right), operandNullable: true);

            return sqlBinaryExpression.OperatorType == ExpressionType.Equal
                ? _sqlExpressionFactory.OrElse(sqlBinaryExpression, isNull)
                : _sqlExpressionFactory.AndAlso(sqlBinaryExpression, _sqlExpressionFactory.Not(isNull));
        }

        if (TryGetBool(right, out var rightBoolValue)
            && !leftNullable
            && left.TypeMapping!.Converter == null)
        {
            nullable = leftNullable;

            // only correct in 2-value logic
            // a == true -> a
            // a == false -> !a
            // a != true -> !a
            // a != false -> a
            return sqlBinaryExpression.OperatorType == ExpressionType.Equal ^ rightBoolValue
                ? OptimizeNotExpression(_sqlExpressionFactory.Not(left))
                : left;
        }

        if (TryGetBool(left, out var leftBoolValue)
            && !rightNullable
            && right.TypeMapping!.Converter == null)
        {
            nullable = rightNullable;

            // only correct in 2-value logic
            // true == a -> a
            // false == a -> !a
            // true != a -> !a
            // false != a -> a
            return sqlBinaryExpression.OperatorType == ExpressionType.Equal ^ leftBoolValue
                ? OptimizeNotExpression(_sqlExpressionFactory.Not(right))
                : right;
        }

        // only correct in 2-value logic
        // a == a -> true
        // a != a -> false
        if (!leftNullable
            && left.Equals(right))
        {
            nullable = false;

            return _sqlExpressionFactory.Constant(
                sqlBinaryExpression.OperatorType == ExpressionType.Equal,
                sqlBinaryExpression.TypeMapping);
        }

        if (!leftNullable
            && !rightNullable
            && sqlBinaryExpression.OperatorType is ExpressionType.Equal or ExpressionType.NotEqual)
        {
            var leftUnary = left as SqlUnaryExpression;
            var rightUnary = right as SqlUnaryExpression;

            var leftNegated = IsLogicalNot(leftUnary);
            var rightNegated = IsLogicalNot(rightUnary);

            if (leftNegated)
            {
                left = leftUnary!.Operand;
            }

            if (rightNegated)
            {
                right = rightUnary!.Operand;
            }

            // a == b <=> !a == !b -> a == b
            // !a == b <=> a == !b -> a != b
            // a != b <=> !a != !b -> a != b
            // !a != b <=> a != !b -> a == b

            nullable = false;

            return sqlBinaryExpression.OperatorType == ExpressionType.Equal ^ leftNegated == rightNegated
                ? _sqlExpressionFactory.NotEqual(left, right)
                : _sqlExpressionFactory.Equal(left, right);
        }

        nullable = false;

        return sqlBinaryExpression.Update(left, right);
    }

    private SqlExpression RewriteNullSemantics(
        SqlBinaryExpression sqlBinaryExpression,
        SqlExpression left,
        SqlExpression right,
        bool leftNullable,
        bool rightNullable,
        bool optimize,
        out bool nullable)
    {
        var leftUnary = left as SqlUnaryExpression;
        var rightUnary = right as SqlUnaryExpression;

        var leftNegated = IsLogicalNot(leftUnary);
        var rightNegated = IsLogicalNot(rightUnary);

        if (leftNegated)
        {
            left = leftUnary!.Operand;
        }

        if (rightNegated)
        {
            right = rightUnary!.Operand;
        }

        var leftIsNull = ProcessNullNotNull(_sqlExpressionFactory.IsNull(left), leftNullable);
        var leftIsNotNull = _sqlExpressionFactory.Not(leftIsNull);

        var rightIsNull = ProcessNullNotNull(_sqlExpressionFactory.IsNull(right), rightNullable);
        var rightIsNotNull = _sqlExpressionFactory.Not(rightIsNull);

        SqlExpression body;
        if (leftNegated == rightNegated)
        {
            body = _sqlExpressionFactory.Equal(left, right);
        }
        else
        {
            // a == !b and !a == b in SQL evaluate the same as a != b
            body = _sqlExpressionFactory.NotEqual(left, right);
        }

        // optimized expansion which doesn't distinguish between null and false
        if (optimize && sqlBinaryExpression.OperatorType == ExpressionType.Equal)
        {
            nullable = leftNullable || rightNullable;

            return _sqlExpressionFactory.OrElse(body, _sqlExpressionFactory.AndAlso(leftIsNull, rightIsNull));
        }

        // doing a full null semantics rewrite - removing all nulls from truth table
        nullable = false;

        var originallyNotEqual = sqlBinaryExpression.OperatorType == ExpressionType.NotEqual;
        var bodyNotEqual = body is SqlBinaryExpression { OperatorType: ExpressionType.NotEqual };

        // Keep indexable comparisons, including expressions which may have a computed-column index.
        // A scalar subquery cannot have such an index and may be expensive to evaluate twice. An equality
        // with a column may still use the column's index, but a constant or parameter has no index.
        // Both nullable operands require the full rewrite to distinguish two nulls from one.
        // Otherwise map UNKNOWN to false without repeating the nullable expression. The final NOT below maps
        // it to true when the original comparison was an inequality.
        body = leftNullable && rightNullable
            || originallyNotEqual == bodyNotEqual
                && (leftNullable ? right : left) is not (SqlConstantExpression or SqlParameterExpression)
            || (leftNullable ? leftIsNull : rightIsNull) is not SqlUnaryExpression { Operand: ScalarSubqueryExpression }
                ? _sqlExpressionFactory.OrElse(
                    _sqlExpressionFactory.AndAlso(body, _sqlExpressionFactory.AndAlso(leftIsNotNull, rightIsNotNull)),
                    _sqlExpressionFactory.AndAlso(leftIsNull, rightIsNull))
                : _sqlExpressionFactory.Case(
                    [new(body, _sqlExpressionFactory.Constant(true, body.Type, body.TypeMapping))],
                    _sqlExpressionFactory.Constant(false, body.Type, body.TypeMapping));

        if (sqlBinaryExpression.OperatorType == ExpressionType.NotEqual)
        {
            // the factory takes care of simplifying using DeMorgan
            body = _sqlExpressionFactory.Not(body);
        }

        return body;
    }

    /// <summary>
    ///     Attempts to simplify a unary not operation.
    /// </summary>
    /// <param name="expression">The expression to simplify.</param>
    /// <returns>The simplified expression, or the original expression if it cannot be simplified.</returns>
    protected virtual SqlExpression OptimizeNotExpression(SqlExpression expression)
    {
        if (expression is not SqlUnaryExpression { OperatorType: ExpressionType.Not } sqlUnaryExpression)
        {
            return expression;
        }

        // !(a > b) -> a <= b
        // !(a >= b) -> a < b
        // !(a < b) -> a >= b
        // !(a <= b) -> a > b
        if (sqlUnaryExpression.Operand is SqlBinaryExpression sqlBinaryOperand
            && TryNegate(sqlBinaryOperand.OperatorType, out var negated))
        {
            return _sqlExpressionFactory.MakeBinary(
                negated,
                sqlBinaryOperand.Left,
                sqlBinaryOperand.Right,
                sqlBinaryOperand.TypeMapping)!;
        }

        // the factory can optimize most `NOT` expressions
        return _sqlExpressionFactory.MakeUnary(
            sqlUnaryExpression.OperatorType,
            sqlUnaryExpression.Operand,
            sqlUnaryExpression.Type,
            sqlUnaryExpression.TypeMapping,
            sqlUnaryExpression)!;

        static bool TryNegate(ExpressionType expressionType, out ExpressionType result)
        {
            var negated = expressionType switch
            {
                ExpressionType.GreaterThan => ExpressionType.LessThanOrEqual,
                ExpressionType.GreaterThanOrEqual => ExpressionType.LessThan,
                ExpressionType.LessThan => ExpressionType.GreaterThanOrEqual,
                ExpressionType.LessThanOrEqual => ExpressionType.GreaterThan,
                _ => (ExpressionType?)null
            };

            result = negated ?? default;

            return negated.HasValue;
        }
    }

    /// <summary>
    ///     Attempts to convert the given <paramref name="selectExpression" />, which has a nullable projection, to an identical expression
    ///     which does not have a nullable projection. This is used to extract NULLs out of e.g. the parameter argument of SQL Server
    ///     OPENJSON, in order to allow a more efficient translation.
    /// </summary>
    [EntityFrameworkInternal]
    protected virtual bool TryMakeNonNullable(
        SelectExpression selectExpression,
        [NotNullWhen(true)] out SelectExpression? rewrittenSelectExpression,
        [NotNullWhen(true)] out bool? foundNull)
    {
        if (selectExpression is
            {
                Tables: [var collectionTable],
                GroupBy: [],
                Having: null,
                Limit: null,
                Offset: null,
                Predicate: null,
                // Note that a orderings and distinct are OK - they don't interact with our null removal.
                // We exclude the predicate since it may actually filter out nulls
                Projection: [{ Expression: ColumnExpression projectedColumn }] projection
            }
            && projectedColumn.TableAlias == collectionTable.Alias
            && IsCollectionTable(collectionTable, out var collection)
            && collection is SqlParameterExpression collectionParameter)
        {
            // We're looking at a parameter beyond its simple nullability, so we can't use the SQL cache for this query.
            var parameters = ParametersDecorator.GetAndDisableCaching();
            if (parameters[collectionParameter.Name] is not IEnumerable enumerable)
            {
                throw new UnreachableException($"Parameter '{collectionParameter.Name}' is not an IEnumerable.");
            }

            var values = enumerable.Cast<object?>().ToList();
            var elementTypeMapping = (RelationalTypeMapping?)collectionParameter.TypeMapping?.ElementTypeMapping;
            IList? processedValues = null;

            for (var i = 0; i < values.Count; i++)
            {
                var value = values[i];

                if (value is null || ParametersDecorator.IsStoredAsNull(value, elementTypeMapping))
                {
                    if (processedValues is null)
                    {
                        // We found the first null value - we need to start copying values to a new list which will be used for the rewritten parameter.
                        // The type of the new list must match that of the original enumerable parameter, as there may be value converters involved which
                        // rely on the precise element type (see #37605). We therefore get the type of the element from the original list if it implements
                        // IEnumerable<T>, or default to object.
                        var elementClrType = enumerable.GetType().TryGetElementType(typeof(IEnumerable<>)) ?? typeof(object);
                        processedValues = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(elementClrType), values.Count)!;
                        for (var j = 0; j < i; j++)
                        {
                            processedValues.Add(values[j]!);
                        }
                    }

                    // Skip the value
                    continue;
                }

                processedValues?.Add(value);
            }

            if (processedValues is null)
            {
                // No null was found in the parameter's elements - the select expression is already non-nullable.
                // TODO: We should change the project column to be non-nullable, but it's too closed down for that.
                rewrittenSelectExpression = selectExpression;
                foundNull = false;
                return true;
            }

            foundNull = true;

            var rewrittenParameter = new SqlParameterExpression(
                collectionParameter.Name + "_without_nulls", collectionParameter.Type, collectionParameter.TypeMapping);
            parameters[rewrittenParameter.Name] = processedValues;
            var rewrittenCollectionTable = UpdateParameterCollection(collectionTable, rewrittenParameter);

            // We clone the select expression since Update below doesn't create a pure copy, mutating the original as well (because of
            // TableReferenceExpression). TODO: Remove this after SelectExpression becomes fully mutable (#32927).
            rewrittenSelectExpression = selectExpression.Clone();
            rewrittenSelectExpression = rewrittenSelectExpression.Update(
                [rewrittenCollectionTable],
                selectExpression.Predicate,
                selectExpression.GroupBy,
                selectExpression.Having,
                // TODO: We should change the project column to be non-nullable, but it's too closed down for that.
                projection,
                selectExpression.Orderings,
                selectExpression.Offset,
                selectExpression.Limit);

            return true;
        }

        rewrittenSelectExpression = null;
        foundNull = null;
        return false;
    }

    /// <summary>
    ///     A provider hook for identifying a <see cref="TableExpressionBase" /> which represents a collection, e.g. OPENJSON on SQL Server.
    /// </summary>
    [EntityFrameworkInternal]
    protected virtual bool IsCollectionTable(TableExpressionBase table, [NotNullWhen(true)] out Expression? collection)
    {
        collection = null;
        return false;
    }

    /// <summary>
    ///     Given a <see cref="TableExpressionBase" /> which was previously identified to be a parameterized collection table (e.g.
    ///     OPENJSON on SQL Server, see <see cref="IsCollectionTable" />), replaces the parameter for that table.
    /// </summary>
    [EntityFrameworkInternal]
    protected virtual TableExpressionBase UpdateParameterCollection(
        TableExpressionBase table,
        SqlParameterExpression newCollectionParameter)
        => throw new InvalidOperationException();

    private SqlExpression ProcessNullNotNull(SqlExpression sqlExpression, bool operandNullable)
    {
        if (sqlExpression is not SqlUnaryExpression sqlUnaryExpression)
        {
            return sqlExpression;
        }

        if (!operandNullable)
        {
            // when we know that operand is non-nullable:
            // not_null_operand is null-> false
            // not_null_operand is not null -> true
            return _sqlExpressionFactory.Constant(
                sqlUnaryExpression.OperatorType == ExpressionType.NotEqual,
                sqlUnaryExpression.TypeMapping);
        }

        switch (sqlUnaryExpression.Operand)
        {
            case SqlConstantExpression sqlConstantOperand:
                // null_value_constant is null -> true
                // null_value_constant is not null -> false
                // not_null_value_constant is null -> false
                // not_null_value_constant is not null -> true
                return _sqlExpressionFactory.Constant(
                    IsNull(sqlConstantOperand) ^ sqlUnaryExpression.OperatorType == ExpressionType.NotEqual,
                    sqlUnaryExpression.TypeMapping);

            case SqlParameterExpression sqlParameterOperand:
                // null_value_parameter is null -> true
                // null_value_parameter is not null -> false
                // not_null_value_parameter is null -> false
                // not_null_value_parameter is not null -> true
                return _sqlExpressionFactory.Constant(
                    IsNull(sqlParameterOperand) ^ sqlUnaryExpression.OperatorType == ExpressionType.NotEqual,
                    sqlUnaryExpression.TypeMapping);

            case ColumnExpression columnOperand
                when !columnOperand.IsNullable || _nonNullableColumns.Contains(columnOperand):
            {
                // IsNull(non_nullable_column) -> false
                // IsNotNull(non_nullable_column) -> true
                return _sqlExpressionFactory.Constant(
                    sqlUnaryExpression.OperatorType == ExpressionType.NotEqual,
                    sqlUnaryExpression.TypeMapping);
            }

            case CollateExpression collate:
            {
                // a COLLATE collation == null -> a == null
                // a COLLATE collation != null -> a != null
                return ProcessNullNotNull(
                    _sqlExpressionFactory.MakeUnary(
                        sqlUnaryExpression.OperatorType,
                        collate.Operand,
                        typeof(bool),
                        sqlUnaryExpression.TypeMapping)!,
                    operandNullable);
            }

            case SqlUnaryExpression sqlUnaryOperand:
                switch (sqlUnaryOperand.OperatorType)
                {
                    case ExpressionType.Convert:
                    case ExpressionType.Not:
                    case ExpressionType.Negate:
                        // op(a) is null -> a is null
                        // op(a) is not null -> a is not null
                        return ProcessNullNotNull(
                            sqlUnaryExpression.Update(sqlUnaryOperand.Operand),
                            operandNullable);

                    case ExpressionType.Equal:
                    case ExpressionType.NotEqual:
                        // (a is null) is null -> false
                        // (a is not null) is null -> false
                        // (a is null) is not null -> true
                        // (a is not null) is not null -> true
                        return _sqlExpressionFactory.Constant(
                            sqlUnaryExpression.OperatorType == ExpressionType.NotEqual,
                            sqlUnaryExpression.TypeMapping);
                }

                break;

            case AtTimeZoneExpression atTimeZone:
            {
                // a AT TIME ZONE b == null -> a == null || b == null
                // a AT TIME ZONE b != null -> a != null && b != null
                var left = ProcessNullNotNull(
                    _sqlExpressionFactory.MakeUnary(
                        sqlUnaryExpression.OperatorType,
                        atTimeZone.Operand,
                        typeof(bool),
                        sqlUnaryExpression.TypeMapping)!,
                    operandNullable);

                var right = ProcessNullNotNull(
                    _sqlExpressionFactory.MakeUnary(
                        sqlUnaryExpression.OperatorType,
                        atTimeZone.TimeZone,
                        typeof(bool),
                        sqlUnaryExpression.TypeMapping)!,
                    operandNullable);

                return _sqlExpressionFactory.MakeBinary(
                    sqlUnaryExpression.OperatorType == ExpressionType.Equal
                        ? ExpressionType.OrElse
                        : ExpressionType.AndAlso,
                    left,
                    right,
                    sqlUnaryExpression.TypeMapping)!;
            }

            case SqlBinaryExpression sqlBinaryOperand
                when sqlBinaryOperand.OperatorType is not ExpressionType.AndAlso
                    and not ExpressionType.OrElse:
            {
                // in general:
                // binaryOp(a, b) == null -> a == null || b == null
                // binaryOp(a, b) != null -> a != null && b != null
                // for AndAlso, OrElse we can't do this optimization
                // we could do something like this, but it seems too complicated:
                // (a && b) == null -> a == null && b != 0 || a != 0 && b == null
                // NOTE: we don't preserve nullabilities of left/right individually so we are using nullability binary expression as a whole
                // this may lead to missing some optimizations, where one of the operands (left or right) is not nullable and the other one is
                var left = ProcessNullNotNull(
                    _sqlExpressionFactory.MakeUnary(
                        sqlUnaryExpression.OperatorType,
                        sqlBinaryOperand.Left,
                        typeof(bool),
                        sqlUnaryExpression.TypeMapping)!,
                    operandNullable);

                var right = ProcessNullNotNull(
                    _sqlExpressionFactory.MakeUnary(
                        sqlUnaryExpression.OperatorType,
                        sqlBinaryOperand.Right,
                        typeof(bool),
                        sqlUnaryExpression.TypeMapping)!,
                    operandNullable);

                return _sqlExpressionFactory.MakeBinary(
                    sqlUnaryExpression.OperatorType == ExpressionType.Equal
                        ? ExpressionType.OrElse
                        : ExpressionType.AndAlso,
                    left,
                    right,
                    sqlUnaryExpression.TypeMapping)!;
            }

            case SqlFunctionExpression sqlFunctionExpression:
            {
                if (sqlFunctionExpression.IsBuiltIn
                    && string.Equals("COALESCE", sqlFunctionExpression.Name, StringComparison.OrdinalIgnoreCase)
                    && sqlFunctionExpression.Arguments != null)
                {
                    // for coalesce
                    // (a ?? b ?? c) == null -> a == null && b == null && c == null
                    // (a ?? b ?? c) != null -> a != null || b != null || c != null
                    return sqlFunctionExpression.Arguments
                        .Select(a => ProcessNullNotNull(
                            _sqlExpressionFactory.MakeUnary(
                                sqlUnaryExpression.OperatorType,
                                a,
                                typeof(bool),
                                sqlUnaryExpression.TypeMapping)!,
                            operandNullable))
                        .Aggregate((l, r) => _sqlExpressionFactory.MakeBinary(
                            sqlUnaryExpression.OperatorType == ExpressionType.Equal
                                ? ExpressionType.AndAlso
                                : ExpressionType.OrElse,
                            l,
                            r,
                            sqlUnaryExpression.TypeMapping)!);
                }

                if (!sqlFunctionExpression.IsNullable)
                {
                    // when we know that function can't be nullable:
                    // non_nullable_function() is null-> false
                    // non_nullable_function() is not null -> true
                    return _sqlExpressionFactory.Constant(
                        sqlUnaryExpression.OperatorType == ExpressionType.NotEqual,
                        sqlUnaryExpression.TypeMapping);
                }

                // see if we can derive function nullability from it's instance and/or arguments
                // rather than evaluating nullability of the entire function
                var nullabilityPropagationElements = new List<SqlExpression>();
                if (sqlFunctionExpression is { Instance: not null, InstancePropagatesNullability: true })
                {
                    nullabilityPropagationElements.Add(sqlFunctionExpression.Instance);
                }

                if (!sqlFunctionExpression.IsNiladic)
                {
                    for (var i = 0; i < sqlFunctionExpression.Arguments.Count; i++)
                    {
                        if (sqlFunctionExpression.ArgumentsPropagateNullability[i])
                        {
                            nullabilityPropagationElements.Add(sqlFunctionExpression.Arguments[i]);
                        }
                    }
                }

                // function(a, b) IS NULL -> a IS NULL || b IS NULL
                // function(a, b) IS NOT NULL -> a IS NOT NULL && b IS NOT NULL
                if (nullabilityPropagationElements.Count > 0)
                {
                    var result = nullabilityPropagationElements
                        .Select(e => ProcessNullNotNull(
                            _sqlExpressionFactory.MakeUnary(
                                sqlUnaryExpression.OperatorType,
                                e,
                                sqlUnaryExpression.Type,
                                sqlUnaryExpression.TypeMapping)!,
                            operandNullable))
                        .Aggregate((r, e) => sqlUnaryExpression.OperatorType == ExpressionType.Equal
                            ? _sqlExpressionFactory.OrElse(r, e)
                            : _sqlExpressionFactory.AndAlso(r, e));

                    return result;
                }
            }
            break;
        }

        return sqlUnaryExpression;
    }

    private static bool IsLogicalNot(SqlUnaryExpression? sqlUnaryExpression)
        => sqlUnaryExpression is { OperatorType: ExpressionType.Not } && sqlUnaryExpression.Type == typeof(bool);

    private static void ExpandParameterIfNeeded(
        string valuesParameterName,
        List<SqlParameterExpression> expandedParameters,
        Dictionary<string, object?> parameters,
        int index,
        object? value,
        RelationalTypeMapping typeMapping)
    {
        if (expandedParameters.Count <= index)
        {
            var parameterName = Uniquifier.Uniquify(valuesParameterName, parameters, maxLength: int.MaxValue, uniquifier: index + 1);
            parameters.Add(parameterName, value);
            var parameterExpression = new SqlParameterExpression(parameterName, value?.GetType() ?? typeof(object), typeMapping);
            expandedParameters.Add(parameterExpression);
        }
    }
}
