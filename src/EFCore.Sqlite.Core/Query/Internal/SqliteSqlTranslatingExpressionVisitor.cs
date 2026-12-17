// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Diagnostics.CodeAnalysis;
using System.Text;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Sqlite.Storage.Internal;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using ExpressionExtensions = Microsoft.EntityFrameworkCore.Query.ExpressionExtensions;

namespace Microsoft.EntityFrameworkCore.Sqlite.Query.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public class SqliteSqlTranslatingExpressionVisitor(
    RelationalSqlTranslatingExpressionVisitorDependencies dependencies,
    QueryCompilationContext queryCompilationContext,
    QueryableMethodTranslatingExpressionVisitor queryableMethodTranslatingExpressionVisitor)
    : RelationalSqlTranslatingExpressionVisitor(dependencies, queryCompilationContext, queryableMethodTranslatingExpressionVisitor)
{
    private readonly QueryCompilationContext _queryCompilationContext = queryCompilationContext;
    private readonly ISqlExpressionFactory _sqlExpressionFactory = dependencies.SqlExpressionFactory;
    private readonly IRelationalTypeMappingSource _typeMappingSource = dependencies.TypeMappingSource;

    private static readonly MethodInfo StringStartsWithMethodInfoString
        = typeof(string).GetRuntimeMethod(nameof(string.StartsWith), [typeof(string)])!;

    private static readonly MethodInfo StringStartsWithMethodInfoChar
        = typeof(string).GetRuntimeMethod(nameof(string.StartsWith), [typeof(char)])!;

    private static readonly MethodInfo StringEndsWithMethodInfoString
        = typeof(string).GetRuntimeMethod(nameof(string.EndsWith), [typeof(string)])!;

    private static readonly MethodInfo StringEndsWithMethodInfoChar
        = typeof(string).GetRuntimeMethod(nameof(string.EndsWith), [typeof(char)])!;

    private static readonly MethodInfo EscapeLikePatternParameterMethod =
        typeof(SqliteSqlTranslatingExpressionVisitor).GetTypeInfo().GetDeclaredMethod(nameof(ConstructLikePatternParameter))!;

    private const char LikeEscapeChar = '\\';
    private const string LikeEscapeString = "\\";

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [return: NotNullIfNotNull(nameof(node))]
    public override Expression? Visit(Expression? node)
    {
        var translation = base.Visit(node);
        // Binary operands have already been validated; don't rescan unchanged non-JSON subtrees.
        if (node is BinaryExpression binary
            && translation is SqlBinaryExpression sqlBinary
            && sqlBinary.OperatorType == binary.NodeType
            && sqlBinary.Left.Type == binary.Left.Type.UnwrapNullableType()
            && sqlBinary.Right.Type == binary.Right.Type.UnwrapNullableType()
            && sqlBinary.Left.TypeMapping?.IsJson != true
            && sqlBinary.Right.TypeMapping?.IsJson != true)
        {
            return translation;
        }

        return translation is SqlExpression sqlExpression
            ? ApplyJsonResultTypeMapping(sqlExpression) ?? QueryCompilationContext.NotTranslatedExpression
            : translation;
    }

    private static readonly IReadOnlyDictionary<ExpressionType, IReadOnlyCollection<Type>> RestrictedBinaryExpressions
        = new Dictionary<ExpressionType, IReadOnlyCollection<Type>>
        {
            [ExpressionType.Add] = new HashSet<Type>
            {
                typeof(DateOnly),
                typeof(DateTime),
                typeof(DateTimeOffset),
                typeof(TimeOnly),
                typeof(TimeSpan)
            },
            [ExpressionType.Divide] = new HashSet<Type>
            {
                typeof(TimeOnly),
                typeof(TimeSpan),
                typeof(ulong)
            },
            [ExpressionType.GreaterThan] = new HashSet<Type>
            {
                typeof(DateTimeOffset),
                typeof(TimeSpan),
                typeof(ulong)
            },
            [ExpressionType.GreaterThanOrEqual] = new HashSet<Type>
            {
                typeof(DateTimeOffset),
                typeof(TimeSpan),
                typeof(ulong)
            },
            [ExpressionType.LessThan] = new HashSet<Type>
            {
                typeof(DateTimeOffset),
                typeof(TimeSpan),
                typeof(ulong)
            },
            [ExpressionType.LessThanOrEqual] = new HashSet<Type>
            {
                typeof(DateTimeOffset),
                typeof(TimeSpan),
                typeof(ulong)
            },
            [ExpressionType.Modulo] = new HashSet<Type> { typeof(ulong) },
            [ExpressionType.Multiply] = new HashSet<Type>
            {
                typeof(TimeOnly),
                typeof(TimeSpan),
                typeof(ulong)
            },
            [ExpressionType.Subtract] = new HashSet<Type>
            {
                typeof(DateOnly),
                typeof(DateTime),
                typeof(DateTimeOffset),
                typeof(TimeOnly),
                typeof(TimeSpan)
            }
        };

    private static readonly IReadOnlyDictionary<Type, string> ModuloFunctions = new Dictionary<Type, string>
    {
        { typeof(decimal), "ef_mod" },
        { typeof(double), "mod" },
        { typeof(float), "mod" }
    };

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitUnary(UnaryExpression node)
    {
        var translation = base.VisitUnary(node);

        return translation is SqlUnaryExpression { OperatorType: ExpressionType.Negate } sqlUnary
            ? GetProviderType(sqlUnary.Operand) switch
            {
                var t when t == typeof(decimal)
                    => Dependencies.SqlExpressionFactory.Function(
                        name: "ef_negate",
                        [sqlUnary.Operand],
                        nullable: true,
                        [true],
                        translation.Type),

                var t when t == typeof(TimeSpan)
                    => SqliteFactory.EfTimeSpan(
                        _sqlExpressionFactory.Negate(SqliteFactory.EfTicks(sqlUnary.Operand)),
                        sqlUnary.TypeMapping),

                var t when t == typeof(TimeOnly)
                    => QueryCompilationContext.NotTranslatedExpression,

                _ => translation
            }
            : translation == QueryCompilationContext.NotTranslatedExpression
            && node.NodeType == ExpressionType.ArrayLength
            && node.Operand.Type == typeof(byte[])
                ? Visit(node.Operand) is SqlExpression sqlExpression
                    ? Dependencies.SqlExpressionFactory.Function(
                        "length",
                        [sqlExpression],
                        nullable: true,
                        argumentsPropagateNullability: Statics.TrueArrays[1],
                        typeof(int))
                    : QueryCompilationContext.NotTranslatedExpression
                : translation;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitBinary(BinaryExpression node)
    {
        if (TryTranslateTimeSpanScaling(node) is { } scaledTimeSpan)
        {
            return scaledTimeSpan;
        }

        if (base.VisitBinary(node) is not SqlExpression translation)
        {
            return QueryCompilationContext.NotTranslatedExpression;
        }

        if (translation is SqlBinaryExpression sqlBinary)
        {
            switch (sqlBinary)
            {
                case { OperatorType: ExpressionType.ExclusiveOr }:
                    return QueryCompilationContext.NotTranslatedExpression;

                case { OperatorType: ExpressionType.Modulo }
                    when ModuloFunctions.TryGetValue(GetProviderType(sqlBinary.Left), out var function)
                    || ModuloFunctions.TryGetValue(GetProviderType(sqlBinary.Right), out function):
                {
                    return Dependencies.SqlExpressionFactory.Function(
                        function,
                        [sqlBinary.Left, sqlBinary.Right],
                        nullable: true,
                        argumentsPropagateNullability: Statics.FalseArrays[2],
                        translation.Type,
                        translation.TypeMapping);
                }

                case { } when TryTranslateTimeSpanBinary(sqlBinary) is { } timeSpanTranslation:
                    return timeSpanTranslation;

                case { } when AttemptDecimalCompare(sqlBinary):
                    return DoDecimalCompare(translation, sqlBinary.OperatorType, sqlBinary.Left, sqlBinary.Right);

                case { } when AttemptDecimalArithmetic(sqlBinary):
                    return DoDecimalArithmetics(translation, sqlBinary.OperatorType, sqlBinary.Left, sqlBinary.Right);

                case { }
                    when RestrictedBinaryExpressions.TryGetValue(sqlBinary.OperatorType, out var restrictedTypes)
                    && (restrictedTypes.Contains(GetProviderType(sqlBinary.Left))
                        || restrictedTypes.Contains(GetProviderType(sqlBinary.Right))):
                {
                    return QueryCompilationContext.NotTranslatedExpression;
                }
            }
        }

        return translation;
    }

    private SqlExpression? ApplyJsonResultTypeMapping(SqlExpression expression)
    {
        if (expression is SqlConstantExpression or SqlParameterExpression or SqlFragmentExpression or ColumnExpression)
        {
            return expression;
        }

        var visitor = new ValueConverterFindingExpressionVisitor(expression);
        visitor.Visit(expression);

        if (visitor.HasJsonResult && visitor.HasValueConverter)
        {
            return null;
        }

        var result = !visitor.HasJsonResult
            ? expression
            : _sqlExpressionFactory.ApplyTypeMapping(
                expression, _typeMappingSource.FindMapping(expression.Type)
                    ?.WithTypeMappingInfo(new RelationalTypeMappingInfo(json: true)));
        if (visitor.HasJsonResult && result.TypeMapping is { } mapping
            && (mapping.IsJson || result.Type != typeof(bool)))
        {
            if (!mapping.IsJson)
            {
                mapping = mapping.WithTypeMappingInfo(new RelationalTypeMappingInfo(json: true));
                result = new ClrTypeChangeExpression(result, result.Type, mapping);
            }
        }

        return result;
    }

    private sealed class ValueConverterFindingExpressionVisitor(SqlExpression root) : ExpressionVisitor
    {
        public bool HasJsonResult { get; private set; }
        public bool HasValueConverter { get; private set; }

        protected override Expression VisitExtension(Expression node)
        {
            if (node is ExistsExpression)
            {
                // The subquery's predicates have already been validated in their own translation scope.
                return node;
            }

            HasJsonResult |= node is SqlExpression
            {
                TypeMapping: { IsJson: true, ElementTypeMapping: null } mapping
            } && mapping is not StructuralJsonTypeMapping && !HasCustomConverter(mapping);

            if (IsNormalizedBoolean(node))
            {
                if (node is SqlBinaryExpression { OperatorType: ExpressionType.AndAlso or ExpressionType.OrElse } binary)
                {
                    ValidateBooleanOperand(binary.Left);
                    ValidateBooleanOperand(binary.Right);
                }
                else
                {
                    ValidateBooleanOperand((SqlExpression)node);
                }

                return node;
            }

            if (node is SqlExpression { TypeMapping: { ElementTypeMapping: null } typeMapping }
                && HasCustomConverter(typeMapping))
            {
                HasValueConverter = true;
            }

            if (node is SqlFunctionExpression { IsBuiltIn: true, Name: "json_extract" or "json_type" or "json_valid" })
            {
                return node;
            }

            if (node is ScalarSubqueryExpression subquery)
            {
                Visit(subquery.Subquery.Projection[0].Expression);
                return node;
            }

            if (node is CaseExpression caseExpression)
            {
                foreach (var clause in caseExpression.WhenClauses)
                {
                    var testVisitor = new ValueConverterFindingExpressionVisitor(clause.Test);
                    testVisitor.Visit(clause.Test);
                    if (testVisitor.HasJsonResult && testVisitor.HasValueConverter)
                    {
                        HasJsonResult = HasValueConverter = true;
                        return node;
                    }

                    Visit(clause.Result);
                }

                Visit(caseExpression.ElseResult);
                return node;
            }

            return HasJsonResult && HasValueConverter ? node : base.VisitExtension(node);
        }

        private void ValidateBooleanOperand(SqlExpression operand)
        {
            var visitor = new ValueConverterFindingExpressionVisitor(operand);
            visitor.Visit(operand);
            HasJsonResult |= visitor.HasJsonResult;
            HasValueConverter |= visitor.HasJsonResult && visitor.HasValueConverter;
        }

        private static bool HasCustomConverter(RelationalTypeMapping mapping)
            => mapping.Converter is { } converter
                && !(converter.GetType() is { IsGenericType: true } type
                    && type.GetGenericTypeDefinition() == typeof(EnumToNumberConverter<,>));

        private bool IsNormalizedBoolean(Expression node)
            => node is SqlExpression { TypeMapping.Converter: null, Type: var type }
                && type == typeof(bool)
                && (node is SqlBinaryExpression or SqlUnaryExpression)
                && (node != root || node is SqlBinaryExpression { OperatorType: ExpressionType.AndAlso or ExpressionType.OrElse });
    }

    private SqlExpression? TranslateJsonPath(Expression path)
    {
        var translation = Translate(path, applyDefaultTypeMapping: false);
        if (translation is null)
        {
            return null;
        }

        var visitor = new ValueConverterFindingExpressionVisitor(translation);
        visitor.Visit(translation);
        return visitor.HasValueConverter
            ? null
            : _sqlExpressionFactory.ApplyTypeMapping(translation, SqliteStringTypeMapping.Default);
    }

    /// <inheritdoc />
    protected override Expression VisitMethodCall(MethodCallExpression node)
    {
        if (base.VisitMethodCall(node) is var translation
            && translation != QueryCompilationContext.NotTranslatedExpression)
        {
            return translation;
        }

        var method = node.Method;
        var declaringType = method.DeclaringType;
        var @object = node.Object;
        var arguments = node.Arguments;

        switch (method.Name)
        {
            // https://learn.microsoft.com/dotnet/api/system.string.startswith#system-string-startswith(system-string)
            // https://learn.microsoft.com/dotnet/api/system.string.startswith#system-string-startswith(system-char)
            // https://learn.microsoft.com/dotnet/api/system.string.endswith#system-string-endswith(system-string)
            // https://learn.microsoft.com/dotnet/api/system.string.endswith#system-string-endswith(system-char)
            case nameof(string.StartsWith) or nameof(string.EndsWith)
                when node.Object is not null
                && declaringType == typeof(string)
                && arguments is [Expression value]
                && (value.Type == typeof(string) || value.Type == typeof(char)):
            {
                return TranslateStartsEndsWith(
                    node.Object,
                    value,
                    method.Name is nameof(string.StartsWith));
            }

            case nameof(SqliteDbFunctionsExtensions.JsonExtract)
                when declaringType == typeof(SqliteDbFunctionsExtensions)
                && @object is null
                && arguments is [_, var json, var paths]:
            {
                var resultType = method.ReturnType.UnwrapNullableType();
                var resultTypeMapping = method.IsGenericMethod
                    ? _typeMappingSource.FindMapping(resultType)
                    : SqliteStringTypeMapping.Default;

                if (resultTypeMapping is null || resultTypeMapping.ElementTypeMapping is not null)
                {
                    return QueryCompilationContext.NotTranslatedExpression;
                }

#pragma warning disable EF1001 // TranslateProjection() is pubternal
                var translatedJson = TranslateProjection(json) switch
                {
                    SqlExpression scalar => scalar,
                    RelationalStructuralTypeShaperExpression { ValueBufferExpression: JsonQueryExpression j }
                        => j.Path.Count == 0
                            ? j.JsonColumn
                            : new JsonScalarExpression(j.JsonColumn, j.Path, j.JsonColumn.Type, j.JsonColumn.TypeMapping, j.IsNullable),
                    _ => null
                };
#pragma warning restore EF1001

                if (translatedJson is null)
                {
                    return QueryCompilationContext.NotTranslatedExpression;
                }

                List<SqlExpression> functionArguments = [translatedJson];
                if (method.IsGenericMethod)
                {
                    if (TranslateJsonPath(paths) is not SqlExpression translatedPath)
                    {
                        return QueryCompilationContext.NotTranslatedExpression;
                    }

                    functionArguments.Add(translatedPath);
                }
                else if (paths is NewArrayExpression { NodeType: ExpressionType.NewArrayInit } newArray)
                {
                    foreach (var path in newArray.Expressions)
                    {
                        if (TranslateJsonPath(path) is not SqlExpression translatedPath)
                        {
                            return QueryCompilationContext.NotTranslatedExpression;
                        }

                        functionArguments.Add(translatedPath);
                    }
                }
                else if (paths is ConstantExpression { Value: string[] constantPaths })
                {
                    functionArguments.AddRange(
                        constantPaths.Select(p => _sqlExpressionFactory.Constant(p, typeof(string), SqliteStringTypeMapping.Default)));
                }
                else
                {
                    return QueryCompilationContext.NotTranslatedExpression;
                }

                var jsonTypeMapping = resultTypeMapping.WithTypeMappingInfo(new RelationalTypeMappingInfo(json: true));
                var function = _sqlExpressionFactory.Function(
                    "json_extract",
                    functionArguments,
                    nullable: true,
                    argumentsPropagateNullability: new bool[functionArguments.Count],
                    resultType,
                    functionArguments.Count == 2 ? resultTypeMapping : jsonTypeMapping);
                var extraction = functionArguments.Count == 2
                    ? _sqlExpressionFactory.Convert(function, resultType, jsonTypeMapping)
                    : function;
                if (resultType == typeof(bool))
                {
                    // Normalize nonzero values to true while preserving missing paths and JSON null.
                    return _sqlExpressionFactory.Case(
                        [
                            new CaseWhenClause(
                                new SqlUnaryExpression(ExpressionType.Equal, extraction, typeof(bool), jsonTypeMapping),
                                _sqlExpressionFactory.Constant(null, typeof(bool), jsonTypeMapping)),
                            new CaseWhenClause(
                                new SqlBinaryExpression(
                                    ExpressionType.Equal,
                                    extraction,
                                    _sqlExpressionFactory.Constant(false, jsonTypeMapping),
                                    typeof(bool),
                                    jsonTypeMapping),
                                _sqlExpressionFactory.Constant(false, jsonTypeMapping))
                        ],
                        _sqlExpressionFactory.Constant(true, jsonTypeMapping));
                }

                return extraction;
            }

            // We translate EF.Functions.JsonPathExists here and not in a method translator since we need to support JsonPathExists over
            // complex and owned JSON properties, which requires special handling.
            case nameof(RelationalDbFunctionsExtensions.JsonPathExists)
                when declaringType == typeof(RelationalDbFunctionsExtensions)
                && @object is null
                && arguments is [_, var json, var path]:
            {
                if (TranslateJsonPath(path) is not SqlExpression translatedPath)
                {
                    return QueryCompilationContext.NotTranslatedExpression;
                }

#pragma warning disable EF1001 // TranslateProjection() is pubternal
                var translatedJson = TranslateProjection(json) switch
                {
                    // The JSON argument is a scalar string property
                    SqlExpression scalar => scalar,

                    // The JSON argument is a complex or owned JSON property
                    RelationalStructuralTypeShaperExpression { ValueBufferExpression: JsonQueryExpression { JsonColumn: var c } } => c,
                    _ => null
                };
#pragma warning restore EF1001

                return translatedJson is null
                    ? QueryCompilationContext.NotTranslatedExpression
                    : _sqlExpressionFactory.IsNotNull(
                        _sqlExpressionFactory.Function(
                            "json_type",
                            [translatedJson, translatedPath],
                            nullable: true,
                            // Note that json_type() does propagate nullability; however, our query pipeline assumes that if arguments
                            // propagate nullability, that's the *only* reason for the function to return null; this means that if the
                            // arguments are non-nullable, the IS NOT NULL wrapping check can be optimized away.
                            argumentsPropagateNullability: [false, false],
                            typeof(int)));
            }

            // We translate EF.Functions.IsJson here and not in a method translator since we need to support IsJson over complex and
            // owned JSON properties, which requires special handling.
            case nameof(RelationalDbFunctionsExtensions.IsJson)
                when declaringType == typeof(RelationalDbFunctionsExtensions)
                && @object is null
                && arguments is [_, var value]:
            {
#pragma warning disable EF1001 // TranslateProjection() is pubternal
                var translatedValue = TranslateProjection(value) switch
                {
                    // The value argument is a scalar string property
                    SqlExpression scalar => scalar,

                    // The value argument is a complex or owned JSON property
                    RelationalStructuralTypeShaperExpression { ValueBufferExpression: JsonQueryExpression { JsonColumn: var c } } => c,

                    _ => null
                };
#pragma warning restore EF1001

                // json_valid() returns NULL for a NULL argument, but IsJson() returns a non-nullable bool where NULL means false.
                // Comparing to 1 (as on SQL Server) makes the null semantics pipeline compensate correctly, e.g. when negated.
                return translatedValue is null
                    ? QueryCompilationContext.NotTranslatedExpression
                    : _sqlExpressionFactory.Equal(
                        _sqlExpressionFactory.Function(
                            "json_valid",
                            [translatedValue],
                            nullable: true,
                            // Unlike json_type() above, json_valid() returns NULL only when its argument is NULL, so it genuinely
                            // propagates nullability and there's no wrapping check that must be preserved from optimization.
                            argumentsPropagateNullability: [true],
                            typeof(int)),
                        _sqlExpressionFactory.Constant(1));
            }
        }

        return QueryCompilationContext.NotTranslatedExpression;

        Expression TranslateStartsEndsWith(Expression instance, Expression pattern, bool startsWith)
        {
            if (Visit(instance) is not SqlExpression translatedInstance
                || Visit(pattern) is not SqlExpression translatedPattern)
            {
                return QueryCompilationContext.NotTranslatedExpression;
            }

            // A char pattern's type mapping (e.g. that of a char column) can't be applied to the string instance, so use the instance's
            // default string type mapping instead.
            var stringTypeMapping = translatedPattern.Type == typeof(char)
                ? _sqlExpressionFactory.ApplyDefaultTypeMapping(translatedInstance).TypeMapping
                : ExpressionExtensions.InferTypeMapping(translatedInstance, translatedPattern);

            translatedInstance = _sqlExpressionFactory.ApplyTypeMapping(translatedInstance, stringTypeMapping);
            translatedPattern = _sqlExpressionFactory.ApplyTypeMapping(translatedPattern, stringTypeMapping);

            switch (translatedPattern)
            {
                case SqlConstantExpression patternConstant:
                {
                    // The pattern is constant. Aside from null and empty string, we escape all special characters (%, _, \) and send a
                    // simple LIKE
                    return patternConstant.Value switch
                    {
                        null => _sqlExpressionFactory.Like(
                            translatedInstance,
                            _sqlExpressionFactory.Constant(null, typeof(string), stringTypeMapping)),

                        // In .NET, all strings start with/end with/contain the empty string, but SQL LIKE return false for empty patterns.
                        // Return % which always matches instead.
                        // Note that we don't just return a true constant, since null strings shouldn't match even an empty string
                        // (but SqlNullabilityProcess will convert this to a true constant if the instance is non-nullable)
                        "" => _sqlExpressionFactory.Like(translatedInstance, _sqlExpressionFactory.Constant("%")),

                        string s => s.Any(IsLikeWildChar)
                            ? _sqlExpressionFactory.Like(
                                translatedInstance,
                                _sqlExpressionFactory.Constant(startsWith ? $"{EscapeLikePattern(s)}%" : $"%{EscapeLikePattern(s)}"),
                                _sqlExpressionFactory.Constant(LikeEscapeString))
                            : _sqlExpressionFactory.Like(
                                translatedInstance,
                                _sqlExpressionFactory.Constant(startsWith ? $"{s}%" : $"%{s}")),

                        char s => IsLikeWildChar(s)
                            ? _sqlExpressionFactory.Like(
                                translatedInstance,
                                _sqlExpressionFactory.Constant(startsWith ? $"{LikeEscapeChar}{s}%" : $"%{LikeEscapeChar}{s}"),
                                _sqlExpressionFactory.Constant(LikeEscapeString))
                            : _sqlExpressionFactory.Like(
                                translatedInstance,
                                _sqlExpressionFactory.Constant(startsWith ? $"{s}%" : $"%{s}")),

                        _ => throw new UnreachableException()
                    };
                }

                case SqlParameterExpression patternParameter:
                {
                    // The pattern is a parameter, register a runtime parameter that will contain the rewritten LIKE pattern, where
                    // all special characters have been escaped.
                    var lambda = Expression.Lambda(
                        Expression.Call(
                            EscapeLikePatternParameterMethod,
                            QueryCompilationContext.QueryContextParameter,
                            Expression.Constant(patternParameter.Name),
                            Expression.Constant(startsWith)),
                        QueryCompilationContext.QueryContextParameter);

                    var escapedPatternParameter =
                        _queryCompilationContext.RegisterRuntimeParameter(
                            $"{patternParameter.Name}_{(startsWith ? "startswith" : "endswith")}", lambda);

                    return _sqlExpressionFactory.Like(
                        translatedInstance,
                        new SqlParameterExpression(escapedPatternParameter.Name!, escapedPatternParameter.Type, stringTypeMapping),
                        _sqlExpressionFactory.Constant(LikeEscapeString));
                }

                default:
                    // The pattern is a column or a complex expression; the possible special characters in the pattern cannot be escaped,
                    // preventing us from translating to LIKE.
                    if (startsWith)
                    {
                        // Generate: WHERE instance IS NOT NULL AND pattern IS NOT NULL AND (substr(instance, 1, length(pattern)) = pattern OR pattern = '')
                        // Note that the empty string pattern needs special handling, since in .NET it returns true for all non-null
                        // instances, but substr(instance, 0) returns the entire string in SQLite.
                        // Note that we compensate for the case where both the instance and the pattern are null (null.StartsWith(null)); a
                        // simple equality would yield true in that case, but we want false. We technically
                        return
                            _sqlExpressionFactory.AndAlso(
                                _sqlExpressionFactory.IsNotNull(translatedInstance),
                                _sqlExpressionFactory.AndAlso(
                                    _sqlExpressionFactory.IsNotNull(translatedPattern),
                                    _sqlExpressionFactory.OrElse(
                                        _sqlExpressionFactory.Equal(
                                            _sqlExpressionFactory.Function(
                                                "substr",
                                                [
                                                    translatedInstance,
                                                    _sqlExpressionFactory.Constant(1),
                                                    _sqlExpressionFactory.Function(
                                                        "length",
                                                        [translatedPattern],
                                                        nullable: true,
                                                        argumentsPropagateNullability: Statics.TrueArrays[1],
                                                        typeof(int))
                                                ],
                                                nullable: true,
                                                argumentsPropagateNullability: [true, false, false],
                                                typeof(string),
                                                stringTypeMapping),
                                            translatedPattern),
                                        _sqlExpressionFactory.Equal(
                                            translatedPattern, _sqlExpressionFactory.Constant(string.Empty, stringTypeMapping)))));
                    }

                    // Generate: WHERE instance IS NOT NULL AND pattern IS NOT NULL AND (substr(instance, -length(pattern)) = pattern OR pattern = '')
                    // Note that the empty string pattern needs special handling, since in .NET it returns true for all non-null
                    // instances, but substr(instance, 0) returns the entire string in SQLite.
                    // Note that we compensate for the case where both the instance and the pattern are null (null.StartsWith(null)); a
                    // simple equality would yield true in that case, but we want false. We technically
                    return
                        _sqlExpressionFactory.AndAlso(
                            _sqlExpressionFactory.IsNotNull(translatedInstance),
                            _sqlExpressionFactory.AndAlso(
                                _sqlExpressionFactory.IsNotNull(translatedPattern),
                                _sqlExpressionFactory.OrElse(
                                    _sqlExpressionFactory.Equal(
                                        _sqlExpressionFactory.Function(
                                            "substr",
                                            [
                                                translatedInstance,
                                                _sqlExpressionFactory.Negate(
                                                    _sqlExpressionFactory.Function(
                                                        "length",
                                                        [translatedPattern],
                                                        nullable: true,
                                                        argumentsPropagateNullability: Statics.TrueArrays[1],
                                                        typeof(int)))
                                            ],
                                            nullable: true,
                                            argumentsPropagateNullability: Statics.TrueArrays[2],
                                            typeof(string),
                                            stringTypeMapping),
                                        translatedPattern),
                                    _sqlExpressionFactory.Equal(
                                        translatedPattern, _sqlExpressionFactory.Constant(string.Empty, stringTypeMapping)))));
            }
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal] // Can be called from precompiled shapers
    public static string? ConstructLikePatternParameter(
        QueryContext queryContext,
        string baseParameterName,
        bool startsWith)
        => queryContext.Parameters[baseParameterName] switch
        {
            null => null,

            // In .NET, all strings start/end with the empty string, but SQL LIKE return false for empty patterns.
            // Return % which always matches instead.
            "" => "%",

            string s => startsWith ? $"{EscapeLikePattern(s)}%" : $"%{EscapeLikePattern(s)}",

            char s when IsLikeWildChar(s) || s == LikeEscapeChar => startsWith ? $"{LikeEscapeChar}{s}%" : $"%{LikeEscapeChar}{s}",

            char s => startsWith ? $"{s}%" : $"%{s}",

            _ => throw new UnreachableException()
        };

    // See https://www.sqlite.org/lang_expr.html
    private static bool IsLikeWildChar(char c)
        => c is '%' or '_';

    private static string EscapeLikePattern(string pattern)
    {
        var builder = new StringBuilder();
        for (var i = 0; i < pattern.Length; i++)
        {
            var c = pattern[i];
            if (IsLikeWildChar(c)
                || c == LikeEscapeChar)
            {
                builder.Append(LikeEscapeChar);
            }

            builder.Append(c);
        }

        return builder.ToString();
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public override SqlExpression GenerateGreatest(IReadOnlyList<SqlExpression> expressions, Type resultType)
    {
        // Docs: https://sqlite.org/lang_corefunc.html#max_scalar
        var resultTypeMapping = ExpressionExtensions.InferTypeMapping(expressions);

        // The multi-argument max() function returns the argument with the maximum value, or return NULL if any argument is NULL.
        return _sqlExpressionFactory.Function(
            "max", expressions, nullable: true, Enumerable.Repeat(true, expressions.Count), resultType, resultTypeMapping);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public override SqlExpression GenerateLeast(IReadOnlyList<SqlExpression> expressions, Type resultType)
    {
        // Docs: https://sqlite.org/lang_corefunc.html#min_scalar
        var resultTypeMapping = ExpressionExtensions.InferTypeMapping(expressions);

        // The multi-argument min() function returns the argument with the minimum value, or return NULL if any argument is NULL.
        return _sqlExpressionFactory.Function(
            "min", expressions, nullable: true, Enumerable.Repeat(true, expressions.Count), resultType, resultTypeMapping);
    }

    [return: NotNullIfNotNull(nameof(expression))]
    private static Type? GetProviderType(SqlExpression? expression)
        => expression == null
            ? null
            : (expression.TypeMapping?.Converter?.ProviderClrType
                ?? expression.TypeMapping?.ClrType
                ?? expression.Type);

    private static bool AreOperandsDecimals(SqlBinaryExpression sqlExpression)
        => GetProviderType(sqlExpression.Left) == typeof(decimal)
            && GetProviderType(sqlExpression.Right) == typeof(decimal);

    private SqliteSqlExpressionFactory SqliteFactory
        => (SqliteSqlExpressionFactory)_sqlExpressionFactory;

    private SqlExpression? TryTranslateTimeSpanBinary(SqlBinaryExpression sqlBinary)
    {
        var leftType = GetProviderType(sqlBinary.Left);
        var rightType = GetProviderType(sqlBinary.Right);

        if (leftType == typeof(TimeSpan) && rightType == typeof(TimeSpan))
        {
            var left = SqliteFactory.EfTicks(sqlBinary.Left);
            var right = SqliteFactory.EfTicks(sqlBinary.Right);

            return sqlBinary.OperatorType switch
            {
                ExpressionType.Add
                    => SqliteFactory.EfTimeSpan(_sqlExpressionFactory.Add(left, right), sqlBinary.TypeMapping),
                ExpressionType.Subtract
                    => SqliteFactory.EfTimeSpan(_sqlExpressionFactory.Subtract(left, right), sqlBinary.TypeMapping),
                ExpressionType.Divide
                    => _sqlExpressionFactory.Divide(ToDouble(left), ToDouble(right)),
                ExpressionType.GreaterThan => _sqlExpressionFactory.GreaterThan(left, right),
                ExpressionType.GreaterThanOrEqual => _sqlExpressionFactory.GreaterThanOrEqual(left, right),
                ExpressionType.LessThan => _sqlExpressionFactory.LessThan(left, right),
                ExpressionType.LessThanOrEqual => _sqlExpressionFactory.LessThanOrEqual(left, right),
                _ => null
            };
        }

        return null;

        // Both operands are converted, since type inference would otherwise apply the integer mapping to the CAST.
        SqlExpression ToDouble(SqlExpression ticks)
            => ticks is SqlConstantExpression { Value: long constant }
                ? _sqlExpressionFactory.Constant((double)constant)
                : _sqlExpressionFactory.Convert(ticks, typeof(double));
    }

    // Handled before the base visitor, which would infer the TimeSpan type mapping for the double operand.
    private Expression? TryTranslateTimeSpanScaling(BinaryExpression binaryExpression)
    {
        if (binaryExpression.NodeType is not (ExpressionType.Multiply or ExpressionType.Divide))
        {
            return null;
        }

        var leftType = binaryExpression.Left.Type.UnwrapNullableType();
        var rightType = binaryExpression.Right.Type.UnwrapNullableType();
        var (timeSpanOperand, factorOperand) = (leftType, rightType) switch
        {
            _ when leftType == typeof(TimeSpan) && rightType == typeof(double) => (binaryExpression.Left, binaryExpression.Right),
            _ when leftType == typeof(double) && rightType == typeof(TimeSpan) && binaryExpression.NodeType == ExpressionType.Multiply
                => (binaryExpression.Right, binaryExpression.Left),
            _ => (null, null)
        };

        if (timeSpanOperand is null
            || Visit(timeSpanOperand) is not SqlExpression timeSpan
            || GetProviderType(timeSpan) != typeof(TimeSpan)
            || Visit(factorOperand) is not SqlExpression factor)
        {
            return null;
        }

        var ticks = SqliteFactory.EfTicks(timeSpan);
        factor = _sqlExpressionFactory.ApplyDefaultTypeMapping(factor);
        var scaled = binaryExpression.NodeType == ExpressionType.Multiply
            ? _sqlExpressionFactory.Multiply(_sqlExpressionFactory.Convert(ticks, typeof(double)), factor)
            : _sqlExpressionFactory.Divide(_sqlExpressionFactory.Convert(ticks, typeof(double)), factor);

        // .NET rounds the scaled ticks to the nearest tick, half to even.
        return SqliteFactory.EfTimeSpan(
            _sqlExpressionFactory.Convert(
                _sqlExpressionFactory.Function(
                    "ef_round",
                    [scaled],
                    nullable: true,
                    argumentsPropagateNullability: Statics.TrueArrays[1],
                    typeof(double)),
                typeof(long)),
            timeSpan.TypeMapping);
    }

    private static bool AttemptDecimalCompare(SqlBinaryExpression sqlBinary)
        => AreOperandsDecimals(sqlBinary)
            && new[]
            {
                ExpressionType.GreaterThan, ExpressionType.GreaterThanOrEqual, ExpressionType.LessThan, ExpressionType.LessThanOrEqual
            }.Contains(sqlBinary.OperatorType);

    private SqlExpression DoDecimalCompare(SqlExpression visitedExpression, ExpressionType op, SqlExpression left, SqlExpression right)
    {
        var actual = Dependencies.SqlExpressionFactory.Function(
            name: "ef_compare",
            [left, right],
            nullable: true,
            [true, true],
            typeof(int));
        var oracle = Dependencies.SqlExpressionFactory.Constant(value: 0);

        return op switch
        {
            ExpressionType.GreaterThan => Dependencies.SqlExpressionFactory.GreaterThan(left: actual, right: oracle),
            ExpressionType.GreaterThanOrEqual => Dependencies.SqlExpressionFactory.GreaterThanOrEqual(left: actual, right: oracle),
            ExpressionType.LessThan => Dependencies.SqlExpressionFactory.LessThan(left: actual, right: oracle),
            ExpressionType.LessThanOrEqual => Dependencies.SqlExpressionFactory.LessThanOrEqual(left: actual, right: oracle),
            _ => visitedExpression
        };
    }

    private static bool AttemptDecimalArithmetic(SqlBinaryExpression sqlBinary)
        => AreOperandsDecimals(sqlBinary)
            && new[] { ExpressionType.Add, ExpressionType.Subtract, ExpressionType.Multiply, ExpressionType.Divide }.Contains(
                sqlBinary.OperatorType);

    private Expression DoDecimalArithmetics(SqlExpression visitedExpression, ExpressionType op, SqlExpression left, SqlExpression right)
    {
        return op switch
        {
            ExpressionType.Add => DecimalArithmeticExpressionFactoryMethod(ResolveFunctionNameFromExpressionType(op), left, right),
            ExpressionType.Divide => DecimalDivisionExpressionFactoryMethod(ResolveFunctionNameFromExpressionType(op), left, right),
            ExpressionType.Multiply => DecimalArithmeticExpressionFactoryMethod(ResolveFunctionNameFromExpressionType(op), left, right),
            ExpressionType.Subtract => DecimalSubtractExpressionFactoryMethod(left, right),
            _ => visitedExpression
        };

        static string ResolveFunctionNameFromExpressionType(ExpressionType expressionType)
            => expressionType switch
            {
                ExpressionType.Add => "ef_add",
                ExpressionType.Divide => "ef_divide",
                ExpressionType.Multiply => "ef_multiply",
                ExpressionType.Subtract => "ef_add",
                _ => throw new InvalidOperationException()
            };

        Expression DecimalArithmeticExpressionFactoryMethod(string name, SqlExpression left, SqlExpression right)
            => Dependencies.SqlExpressionFactory.Function(
                name,
                [left, right],
                nullable: true,
                [true, true],
                visitedExpression.Type);

        Expression DecimalDivisionExpressionFactoryMethod(string name, SqlExpression left, SqlExpression right)
            => Dependencies.SqlExpressionFactory.Function(
                name,
                [left, right],
                nullable: true,
                [false, false],
                visitedExpression.Type);

        Expression DecimalSubtractExpressionFactoryMethod(SqlExpression left, SqlExpression right)
        {
            var subtrahend = Dependencies.SqlExpressionFactory.Function(
                "ef_negate",
                [right],
                nullable: true,
                [true],
                visitedExpression.Type);

            return DecimalArithmeticExpressionFactoryMethod(ResolveFunctionNameFromExpressionType(op), left, subtrahend);
        }
    }
}
