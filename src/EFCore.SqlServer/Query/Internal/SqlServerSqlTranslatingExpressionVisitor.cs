// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.SqlServer.Infrastructure.Internal;
using Microsoft.EntityFrameworkCore.SqlServer.Internal;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using ExpressionExtensions = Microsoft.EntityFrameworkCore.Query.ExpressionExtensions;

namespace Microsoft.EntityFrameworkCore.SqlServer.Query.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public class SqlServerSqlTranslatingExpressionVisitor(
    RelationalSqlTranslatingExpressionVisitorDependencies dependencies,
    SqlServerQueryCompilationContext queryCompilationContext,
    QueryableMethodTranslatingExpressionVisitor queryableMethodTranslatingExpressionVisitor,
    ISqlServerSingletonOptions sqlServerSingletonOptions)
    : RelationalSqlTranslatingExpressionVisitor(dependencies, queryCompilationContext, queryableMethodTranslatingExpressionVisitor)
{
    private readonly SqlServerQueryCompilationContext _queryCompilationContext = queryCompilationContext;
    private readonly ISqlExpressionFactory _sqlExpressionFactory = dependencies.SqlExpressionFactory;
    private readonly IRelationalTypeMappingSource _typeMappingSource = dependencies.TypeMappingSource;
    private readonly ISqlServerSingletonOptions _sqlServerSingletonOptions = sqlServerSingletonOptions;

    private static readonly HashSet<Type> DateTimeClrTypes =
    [
        typeof(TimeOnly),
        typeof(DateOnly),
        typeof(TimeSpan),
        typeof(DateTime),
        typeof(DateTimeOffset)
    ];

    private static readonly HashSet<ExpressionType> ArithmeticOperatorTypes =
    [
        ExpressionType.Add,
        ExpressionType.Subtract,
        ExpressionType.Multiply,
        ExpressionType.Divide,
        ExpressionType.Modulo
    ];

    private static readonly MethodInfo EscapeLikePatternParameterMethod =
        typeof(SqlServerSqlTranslatingExpressionVisitor).GetTypeInfo().GetDeclaredMethod(nameof(ConstructLikePatternParameter))!;

    private static readonly MethodInfo TimeSpanToSwitchOffsetMethod =
        typeof(SqlServerSqlTranslatingExpressionVisitor).GetTypeInfo().GetDeclaredMethod(nameof(ConstructSwitchOffsetParameter))!;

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

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitMember(MemberExpression node)
    {
        switch (node)
        {
            // Translate DateTimeOffset.Offset.TotalMinutes to DATEPART(tz, <dateTimeOffset>), which returns the offset
            // in whole minutes. We cannot translate DateTimeOffset.Offset alone since DATEPART(tz) returns an int (minutes),
            // not a TimeSpan.
            case
            {
                Member: { Name: nameof(TimeSpan.TotalMinutes), DeclaringType: var totalMinutesType },
                Expression: MemberExpression
                {
                    Member: { Name: nameof(DateTimeOffset.Offset), DeclaringType: var offsetType },
                    Expression: { } dateTimeOffsetExpression
                }
            } when totalMinutesType == typeof(TimeSpan) && offsetType == typeof(DateTimeOffset):
            {
                return Visit(dateTimeOffsetExpression) is not SqlExpression translatedInstance
                    ? QueryCompilationContext.NotTranslatedExpression
                    : _sqlExpressionFactory.Convert(
                        _sqlExpressionFactory.Function(
                            "DATEPART",
                            arguments: [_sqlExpressionFactory.Fragment("tz"), translatedInstance],
                            nullable: true,
                            argumentsPropagateNullability: Statics.FalseTrue,
                            typeof(int)),
                        typeof(double));
            }

            // For standalone DateTimeOffset.Offset (not followed by TotalMinutes), provide a helpful error message.
            case { Member: { Name: nameof(DateTimeOffset.Offset), DeclaringType: var offsetType } }
                when offsetType == typeof(DateTimeOffset):
            {
                AddTranslationErrorDetails(SqlServerStrings.DateTimeOffsetOffsetRequiresTotalMinutes);
                return QueryCompilationContext.NotTranslatedExpression;
            }

            default:
                return base.VisitMember(node);
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitNew(NewExpression node)
    {
        if (base.VisitNew(node) is var translation
            && translation != QueryCompilationContext.NotTranslatedExpression)
        {
            return translation;
        }

        // Translate new DateTimeOffset(DateTime) and new DateTimeOffset(DateTime, TimeSpan) to
        // TODATETIMEOFFSET(datetime, offset).
        switch (node)
        {
            case { Constructor.DeclaringType: var type, Arguments: [var dateTimeArg, var offsetArg] }
                when type == typeof(DateTimeOffset)
                && dateTimeArg.Type == typeof(DateTime)
                && offsetArg.Type == typeof(TimeSpan):
            {
                if (Visit(dateTimeArg) is not SqlExpression translatedDateTime
                    || Visit(offsetArg) is not SqlExpression translatedOffset)
                {
                    return QueryCompilationContext.NotTranslatedExpression;
                }

                var offsetExpression = TranslateTimeSpanToOffsetExpression(translatedOffset);
                return offsetExpression is null
                    ? QueryCompilationContext.NotTranslatedExpression
                    : _sqlExpressionFactory.Function(
                        "TODATETIMEOFFSET",
                        [translatedDateTime, offsetExpression],
                        nullable: true,
                        argumentsPropagateNullability: Statics.TrueArrays[2],
                        typeof(DateTimeOffset));
            }

            case { Constructor.DeclaringType: var type, Arguments: [var dateTimeArg] }
                when type == typeof(DateTimeOffset) && dateTimeArg.Type == typeof(DateTime):
            {
                if (Visit(dateTimeArg) is not SqlExpression translatedDateTime)
                {
                    return QueryCompilationContext.NotTranslatedExpression;
                }

                var varcharTypeMapping = _typeMappingSource.FindMapping("varchar");
                return _sqlExpressionFactory.Function(
                    "TODATETIMEOFFSET",
                    [translatedDateTime, _sqlExpressionFactory.Constant("+00:00", varcharTypeMapping)],
                    nullable: true,
                    argumentsPropagateNullability: Statics.TrueArrays[2],
                    typeof(DateTimeOffset));
            }

            default:
                return QueryCompilationContext.NotTranslatedExpression;
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitBinary(BinaryExpression node)
    {
        var translation = base.VisitBinary(node);

        if (translation is SqlBinaryExpression translatedBinary
            && ArithmeticOperatorTypes.Contains(translatedBinary.OperatorType))
        {
            var inferredProviderType = GetProviderType(translatedBinary.Left) ?? GetProviderType(translatedBinary.Right);
            if (inferredProviderType is not null)
            {
                if (inferredProviderType is "time" or "date" or "datetime" or "datetime2" or "datetimeoffset")
                {
                    return QueryCompilationContext.NotTranslatedExpression;
                }
            }
            else if (DateTimeClrTypes.Contains(translatedBinary.Left.Type)
                     || DateTimeClrTypes.Contains(translatedBinary.Right.Type))
            {
                return QueryCompilationContext.NotTranslatedExpression;
            }
        }

        return translation == QueryCompilationContext.NotTranslatedExpression
            && node.NodeType == ExpressionType.ArrayIndex
            && node.Left.Type == typeof(byte[])
                ? TranslateByteArrayElementAccess(
                    node.Left,
                    node.Right,
                    node.Type)
                : translation;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitUnary(UnaryExpression node)
    {
        if (base.VisitUnary(node) is var translation
            && translation != QueryCompilationContext.NotTranslatedExpression)
        {
            return translation;
        }

        if (node.NodeType == ExpressionType.ArrayLength
            && node.Operand.Type == typeof(byte[]))
        {
            if (base.Visit(node.Operand) is not SqlExpression sqlExpression)
            {
                return QueryCompilationContext.NotTranslatedExpression;
            }

            var isBinaryMaxDataType = GetProviderType(sqlExpression) == "varbinary(max)" || sqlExpression is SqlParameterExpression;
            var dataLengthSqlFunction = Dependencies.SqlExpressionFactory.Function(
                "DATALENGTH",
                [sqlExpression],
                nullable: true,
                argumentsPropagateNullability: Statics.TrueArrays[1],
                isBinaryMaxDataType ? typeof(long) : typeof(int));

            return isBinaryMaxDataType
                ? Dependencies.SqlExpressionFactory.Convert(dataLengthSqlFunction, typeof(int))
                : dataLengthSqlFunction;
        }

        return QueryCompilationContext.NotTranslatedExpression;
    }

    private SqlExpression? ApplyJsonResultTypeMapping(SqlExpression expression)
    {
        if (expression is SqlConstantExpression or SqlParameterExpression or SqlFragmentExpression or ColumnExpression)
        {
            return expression;
        }

        var visitor = new JsonResultValueConverterFindingExpressionVisitor(expression);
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

    private SqlExpression? TranslateJsonPath(Expression path)
    {
        var translation = Translate(path, applyDefaultTypeMapping: false);
        if (translation is null)
        {
            return null;
        }

        var visitor = new JsonResultValueConverterFindingExpressionVisitor(translation);
        visitor.Visit(translation);
        return visitor.HasValueConverter
            ? null
            : _sqlExpressionFactory.ApplyTypeMapping(translation, _typeMappingSource.FindMapping(typeof(string)));
    }

    private sealed class JsonResultValueConverterFindingExpressionVisitor(SqlExpression root) : ExpressionVisitor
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

            if (node is SqlFunctionExpression
                {
                    IsBuiltIn: true, Name: "JSON_VALUE" or "JSON_QUERY" or "JSON_PATH_EXISTS" or "JSON_CONTAINS" or "ISJSON"
                })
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
                    var testVisitor = new JsonResultValueConverterFindingExpressionVisitor(clause.Test);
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
            var visitor = new JsonResultValueConverterFindingExpressionVisitor(operand);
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

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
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
            // https://learn.microsoft.com/dotnet/api/system.linq.enumerable.elementat#system-linq-enumerable-elementat-1(system-collections-generic-ienumerable((-0))-system-int32)
            case nameof(Enumerable.ElementAt)
                when declaringType == typeof(Enumerable)
                && @object is null
                && arguments is [Expression source, Expression index]
                && source.Type == typeof(byte[])
                && index.Type == typeof(int):
                return TranslateByteArrayElementAccess(source, index, node.Type);

            // https://learn.microsoft.com/dotnet/api/system.string.startswith#system-string-startswith(system-string)
            // https://learn.microsoft.com/dotnet/api/system.string.startswith#system-string-startswith(system-char)
            // https://learn.microsoft.com/dotnet/api/system.string.endswith#system-string-endswith(system-string)
            // https://learn.microsoft.com/dotnet/api/system.string.endswith#system-string-endswith(system-char)
            // https://learn.microsoft.com/dotnet/api/system.string.contains#system-string-contains(system-string)
            // https://learn.microsoft.com/dotnet/api/system.string.contains#system-string-contains(system-char)
            case nameof(string.StartsWith) or nameof(string.EndsWith) or nameof(string.Contains)
                when declaringType == typeof(string)
                && @object is not null
                && arguments is [Expression value]
                && (value.Type == typeof(string) || value.Type == typeof(char)):
            {
                return TranslateStartsEndsWithContains(
                    @object,
                    value,
                    method.Name switch
                    {
                        nameof(string.StartsWith) => StartsEndsWithContains.StartsWith,
                        nameof(string.EndsWith) => StartsEndsWithContains.EndsWith,
                        nameof(string.Contains) => StartsEndsWithContains.Contains,
                        _ => throw new UnreachableException()
                    });
            }

            // Translate non-aggregate string.Join to CONCAT_WS (for aggregate string.Join, see SqlServerStringAggregateMethodTranslator)
            // https://learn.microsoft.com/dotnet/api/system.string.join#system-string-join(system-string-system-string())
            case nameof(string.Join)
                when declaringType == typeof(string)
                && @object is null
                && arguments is [Expression separator, NewArrayExpression value]
                && separator.Type == typeof(string)
                && value.Type == typeof(string[])
                && _sqlServerSingletonOptions.EngineType switch
                {
                    SqlServerEngineType.SqlServer => _sqlServerSingletonOptions.SqlServerCompatibilityLevel >= 140,
                    SqlServerEngineType.AzureSql => _sqlServerSingletonOptions.AzureSqlCompatibilityLevel >= 140,
                    SqlServerEngineType.AzureSynapse => true,
                    _ => throw new UnreachableException()
                }:
            {
                if (TranslationFailed(separator, Visit(separator), out var translatedSeparator))
                {
                    return QueryCompilationContext.NotTranslatedExpression;
                }

                var translatedArguments = new SqlExpression[value.Expressions.Count + 1];
                translatedArguments[0] = translatedSeparator!;

                var isUnicode = translatedSeparator!.TypeMapping?.IsUnicode == true;

                for (var i = 0; i < value.Expressions.Count; i++)
                {
                    var argument = value.Expressions[i];
                    if (TranslationFailed(argument, Visit(argument), out var sqlArgument))
                    {
                        return QueryCompilationContext.NotTranslatedExpression;
                    }

                    // CONCAT_WS returns a type with a length that varies based on actual inputs (i.e. the sum of all argument lengths, plus
                    // the length needed for the delimiters). We don't know column values (or even parameter values, so we always return max.
                    // We do vary return varchar(max) or nvarchar(max) based on whether we saw any nvarchar mapping.
                    if (sqlArgument!.TypeMapping?.IsUnicode == true)
                    {
                        isUnicode = true;
                    }

                    // CONCAT_WS filters out nulls, but string.Join treats them as empty strings; so coalesce (which is a no-op for non-nullable
                    // arguments).
                    translatedArguments[i + 1] = Dependencies.SqlExpressionFactory.Coalesce(
                        sqlArgument, _sqlExpressionFactory.Constant(string.Empty));
                }

                // CONCAT_WS never returns null; a null delimiter is interpreted as an empty string, and null arguments are skipped
                // (but we coalesce them above in any case).
                return Dependencies.SqlExpressionFactory.Function(
                    "CONCAT_WS",
                    translatedArguments,
                    nullable: false,
                    argumentsPropagateNullability: new bool[translatedArguments.Length],
                    typeof(string),
                    _typeMappingSource.FindMapping(isUnicode ? "nvarchar(max)" : "varchar(max)"));
            }

            // We translate EF.Functions.JsonContains here and not in a method translator since we need to support JsonContains over
            // complex and owned JSON properties, which requires special handling.
            case nameof(SqlServerDbFunctionsExtensions.JsonContains)
                when declaringType == typeof(SqlServerDbFunctionsExtensions)
                && @object is null
                && arguments is [_, var json, var searchValue, var path, var searchMode]:
            {
                if (Translate(searchValue) is not SqlExpression translatedSearchValue)
                {
                    return QueryCompilationContext.NotTranslatedExpression;
                }

                SqlExpression? translatedPath = null;
                if (path is not ConstantExpression { Value: null })
                {
                    if (TranslateJsonPath(path) is not SqlExpression pathExpression)
                    {
                        return QueryCompilationContext.NotTranslatedExpression;
                    }

                    translatedPath = pathExpression;
                }

                SqlExpression? translatedSearchMode = null;
                if (searchMode is not ConstantExpression { Value: null })
                {
                    if (Translate(searchMode) is not SqlExpression searchModeExpression)
                    {
                        return QueryCompilationContext.NotTranslatedExpression;
                    }

                    translatedSearchMode = searchModeExpression;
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

                if (translatedJson is null)
                {
                    return QueryCompilationContext.NotTranslatedExpression;
                }

                List<SqlExpression> functionArguments = [translatedJson, translatedSearchValue];
                List<bool> argumentsPropagateNullability = [true, false];

                if (translatedPath is not null)
                {
                    functionArguments.Add(translatedPath);
                    argumentsPropagateNullability.Add(true);
                }

                if (translatedSearchMode is not null)
                {
                    functionArguments.Add(translatedSearchMode);
                    argumentsPropagateNullability.Add(true);
                }

                return _sqlExpressionFactory.Function(
                    "JSON_CONTAINS",
                    functionArguments,
                    nullable: true,
                    argumentsPropagateNullability: argumentsPropagateNullability,
                    typeof(int));
            }

            case nameof(RelationalDbFunctionsExtensions.JsonValue) or nameof(RelationalDbFunctionsExtensions.JsonQuery)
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

                var scalarResult = method.Name == nameof(RelationalDbFunctionsExtensions.JsonValue);
                var resultMapping = _typeMappingSource.FindMapping(scalarResult ? "nvarchar(4000)" : "nvarchar(max)")!
                    .WithTypeMappingInfo(new RelationalTypeMappingInfo(json: true));
                var nativeJsonResult = !scalarResult
                    && translatedJson.TypeMapping?.StoreTypeNameBase.Equals("json", StringComparison.OrdinalIgnoreCase) == true;
                var function = _sqlExpressionFactory.Function(
                    scalarResult ? "JSON_VALUE" : "JSON_QUERY",
                    [translatedJson, translatedPath],
                    nullable: true,
                    argumentsPropagateNullability: [false, false],
                    typeof(string),
                    scalarResult
                        ? resultMapping
                        : _typeMappingSource.FindMapping(typeof(string), storeTypeName: nativeJsonResult ? "json" : "nvarchar(max)"));
                // JSON_QUERY's SQL return type depends on the document type, but the API always returns text.
                return scalarResult ? function : _sqlExpressionFactory.Convert(function, typeof(string), resultMapping);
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
                    : _sqlExpressionFactory.Equal(
                        _sqlExpressionFactory.Function(
                            "JSON_PATH_EXISTS",
                            [translatedJson, translatedPath],
                            nullable: true,
                            // Note that JSON_PATH_EXISTS() does propagate nullability; however, our query pipeline assumes that if
                            // arguments propagate nullability, that's the *only* reason for the function to return null; this means that
                            // if the arguments are non-nullable, the IS NOT NULL wrapping check can be optimized away.
                            argumentsPropagateNullability: [false, false],
                            typeof(int),
                            _typeMappingSource.FindMapping(typeof(int))),
                        _sqlExpressionFactory.Constant(1));
            }

            // We translate EF.Functions.IsJson here and not in a method translator since we need to support IsJson over complex and
            // owned JSON properties, which requires special handling.
            // ISJSON() was introduced in SQL Server 2016 (compatibility level 130).
            case nameof(RelationalDbFunctionsExtensions.IsJson)
                when declaringType == typeof(RelationalDbFunctionsExtensions)
                && @object is null
                && arguments is [_, var value]
                && _sqlServerSingletonOptions.EngineType switch
                {
                    SqlServerEngineType.SqlServer => _sqlServerSingletonOptions.SqlServerCompatibilityLevel >= 130,
                    SqlServerEngineType.AzureSql => _sqlServerSingletonOptions.AzureSqlCompatibilityLevel >= 130,
                    SqlServerEngineType.AzureSynapse => true,
                    _ => throw new UnreachableException()
                }:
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

                return translatedValue is null
                    ? QueryCompilationContext.NotTranslatedExpression
                    : _sqlExpressionFactory.Equal(
                        _sqlExpressionFactory.Function(
                            "ISJSON",
                            [translatedValue],
                            nullable: true,
                            // Unlike JSON_PATH_EXISTS() above, ISJSON() returns NULL only when its argument is NULL, so it genuinely
                            // propagates nullability and there's no wrapping check that must be preserved from optimization.
                            argumentsPropagateNullability: [true],
                            typeof(int)),
                        _sqlExpressionFactory.Constant(1));
            }

            // https://learn.microsoft.com/dotnet/api/system.datetimeoffset.tooffset
            case nameof(DateTimeOffset.ToOffset)
                when declaringType == typeof(DateTimeOffset)
                && @object is not null
                && arguments is [{ Type: var argType } offsetArgument]
                && argType == typeof(TimeSpan):
            {
                if (Visit(@object) is not SqlExpression translatedInstance
                    || Visit(offsetArgument) is not SqlExpression translatedOffset)
                {
                    return QueryCompilationContext.NotTranslatedExpression;
                }

                var offsetExpression = TranslateTimeSpanToOffsetExpression(translatedOffset);
                return offsetExpression is null
                    ? QueryCompilationContext.NotTranslatedExpression
                    : _sqlExpressionFactory.Function(
                        "SWITCHOFFSET",
                        [translatedInstance, offsetExpression],
                        nullable: true,
                        argumentsPropagateNullability: Statics.TrueArrays[2],
                        typeof(DateTimeOffset),
                        translatedInstance.TypeMapping);
            }

            default:
                return QueryCompilationContext.NotTranslatedExpression;
        }

        Expression TranslateStartsEndsWithContains(Expression instance, Expression pattern, StartsEndsWithContains methodType)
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

                        string s when !s.Any(IsLikeWildChar)
                            => _sqlExpressionFactory.Like(
                                translatedInstance,
                                _sqlExpressionFactory.Constant(
                                    methodType switch
                                    {
                                        StartsEndsWithContains.StartsWith => $"{s}%",
                                        StartsEndsWithContains.EndsWith => $"%{s}",
                                        StartsEndsWithContains.Contains => $"%{s}%",

                                        _ => throw new ArgumentOutOfRangeException(nameof(methodType), methodType, null)
                                    })),

                        // Azure Synapse does not support ESCAPE clause in LIKE
                        // fallback to translation like with column/expression
                        string when _sqlServerSingletonOptions.EngineType is SqlServerEngineType.AzureSynapse
                            => TranslateWithoutLike(patternIsNonEmptyConstantString: true),

                        string s => _sqlExpressionFactory.Like(
                            translatedInstance,
                            _sqlExpressionFactory.Constant(
                                methodType switch
                                {
                                    StartsEndsWithContains.StartsWith => $"{EscapeLikePattern(s)}%",
                                    StartsEndsWithContains.EndsWith => $"%{EscapeLikePattern(s)}",
                                    StartsEndsWithContains.Contains => $"%{EscapeLikePattern(s)}%",

                                    _ => throw new ArgumentOutOfRangeException(nameof(methodType), methodType, null)
                                }),
                            _sqlExpressionFactory.Constant(LikeEscapeString)),

                        char s when !IsLikeWildChar(s)
                            => _sqlExpressionFactory.Like(
                                translatedInstance,
                                _sqlExpressionFactory.Constant(
                                    methodType switch
                                    {
                                        StartsEndsWithContains.StartsWith => $"{s}%",
                                        StartsEndsWithContains.EndsWith => $"%{s}",
                                        StartsEndsWithContains.Contains => $"%{s}%",

                                        _ => throw new ArgumentOutOfRangeException(nameof(methodType), methodType, null)
                                    })),

                        // Azure Synapse does not support ESCAPE clause in LIKE
                        // fallback to translation like with column/expression
                        char s when _sqlServerSingletonOptions.EngineType is SqlServerEngineType.AzureSynapse
                            => TranslateWithoutLike(
                                patternIsNonEmptyConstantString: true,
                                pattern: _sqlExpressionFactory.Constant(s.ToString(), stringTypeMapping)),

                        char s => _sqlExpressionFactory.Like(
                            translatedInstance,
                            _sqlExpressionFactory.Constant(
                                methodType switch
                                {
                                    StartsEndsWithContains.StartsWith => $"{LikeEscapeChar}{s}%",
                                    StartsEndsWithContains.EndsWith => $"%{LikeEscapeChar}{s}",
                                    StartsEndsWithContains.Contains => $"%{LikeEscapeChar}{s}%",

                                    _ => throw new ArgumentOutOfRangeException(nameof(methodType), methodType, null)
                                }),
                            _sqlExpressionFactory.Constant(LikeEscapeString)),

                        _ => throw new UnreachableException()
                    };
                }

                // Azure Synapse does not support ESCAPE clause in LIKE
                // fall through to translation like with column/expression
                case SqlParameterExpression patternParameter
                    when _sqlServerSingletonOptions.EngineType is not SqlServerEngineType.AzureSynapse:
                {
                    // The pattern is a parameter, register a runtime parameter that will contain the rewritten LIKE pattern, where
                    // all special characters have been escaped.
                    var lambda = Expression.Lambda(
                        Expression.Call(
                            EscapeLikePatternParameterMethod,
                            QueryCompilationContext.QueryContextParameter,
                            Expression.Constant(patternParameter.Name),
                            Expression.Constant(methodType)),
                        QueryCompilationContext.QueryContextParameter);

                    var escapedPatternParameter =
                        _queryCompilationContext.RegisterRuntimeParameter(
                            $"{patternParameter.Name}_{methodType.ToString().ToLower(CultureInfo.InvariantCulture)}", lambda);

                    return _sqlExpressionFactory.Like(
                        translatedInstance,
                        new SqlParameterExpression(escapedPatternParameter.Name!, escapedPatternParameter.Type, stringTypeMapping),
                        _sqlExpressionFactory.Constant(LikeEscapeString));
                }

                default:
                    // The pattern is a column or a complex expression; the possible special characters in the pattern cannot be escaped,
                    // preventing us from translating to LIKE.
                    return TranslateWithoutLike();
            }

            SqlExpression TranslateWithoutLike(bool patternIsNonEmptyConstantString = false, SqlExpression? pattern = null)
            {
                pattern ??= translatedPattern;

                return methodType switch
                {
                    // For StartsWith/EndsWith, use LEFT or RIGHT instead to extract substring and compare:
                    // WHERE instance IS NOT NULL AND pattern IS NOT NULL AND LEFT(instance, LEN(pattern)) = pattern
                    // This is less efficient than LIKE (i.e. StartsWith does an index scan instead of seek), but we have no choice.
                    // Note that we compensate for the case where both the instance and the pattern are null (null.StartsWith(null)); a
                    // simple equality would yield true in that case, but we want false. We technically
                    StartsEndsWithContains.StartsWith or StartsEndsWithContains.EndsWith
                        => _sqlExpressionFactory.AndAlso(
                            _sqlExpressionFactory.IsNotNull(translatedInstance),
                            _sqlExpressionFactory.AndAlso(
                                _sqlExpressionFactory.IsNotNull(pattern),
                                _sqlExpressionFactory.Equal(
                                    _sqlExpressionFactory.Function(
                                        methodType is StartsEndsWithContains.StartsWith ? "LEFT" : "RIGHT",
                                        [
                                            translatedInstance,
                                            _sqlExpressionFactory.Function(
                                                "LEN",
                                                [pattern],
                                                nullable: true,
                                                argumentsPropagateNullability: Statics.TrueArrays[1],
                                                typeof(int))
                                        ],
                                        nullable: true,
                                        argumentsPropagateNullability: Statics.TrueArrays[2],
                                        typeof(string),
                                        stringTypeMapping),
                                    pattern))),

                    // For Contains, just use CHARINDEX and check if the result is greater than 0.
                    StartsEndsWithContains.Contains when patternIsNonEmptyConstantString
                        => _sqlExpressionFactory.AndAlso(
                            _sqlExpressionFactory.IsNotNull(translatedInstance),
                            CharIndexGreaterThanZero()),

                    // For Contains, just use CHARINDEX and check if the result is greater than 0.
                    // Add a check to return null when the pattern is an empty string (and the string isn't null)
                    StartsEndsWithContains.Contains
                        => _sqlExpressionFactory.AndAlso(
                            _sqlExpressionFactory.IsNotNull(translatedInstance),
                            _sqlExpressionFactory.AndAlso(
                                _sqlExpressionFactory.IsNotNull(pattern),
                                _sqlExpressionFactory.OrElse(
                                    CharIndexGreaterThanZero(),
                                    _sqlExpressionFactory.Like(
                                        pattern,
                                        _sqlExpressionFactory.Constant(string.Empty, stringTypeMapping))))),

                    _ => throw new UnreachableException()
                };

                SqlExpression CharIndexGreaterThanZero()
                    => _sqlExpressionFactory.GreaterThan(
                        _sqlExpressionFactory.Function(
                            "CHARINDEX",
                            [pattern, translatedInstance],
                            nullable: true,
                            argumentsPropagateNullability: Statics.TrueArrays[2],
                            typeof(int)),
                        _sqlExpressionFactory.Constant(0));
            }
        }
    }

    /// <summary>
    ///     Translates a TimeSpan SQL expression (constant or parameter) to a varchar offset string expression (e.g. '+01:30').
    ///     SQL Server offset functions (SWITCHOFFSET, TODATETIMEOFFSET) expect varchar, but .NET uses TimeSpan.
    /// </summary>
    private SqlExpression? TranslateTimeSpanToOffsetExpression(SqlExpression translatedOffset)
    {
        var varcharTypeMapping = _typeMappingSource.FindMapping("varchar");

        return translatedOffset switch
        {
            SqlConstantExpression { Value: TimeSpan timeSpan }
                => _sqlExpressionFactory.Constant(TimeSpanToOffsetString(timeSpan), varcharTypeMapping),

            SqlParameterExpression offsetParameter => CreateRuntimeParameter(offsetParameter, varcharTypeMapping!),

            _ => null
        };

        SqlParameterExpression CreateRuntimeParameter(
            SqlParameterExpression offsetParameter,
            RelationalTypeMapping varcharTypeMapping)
        {
            var lambda = Expression.Lambda(
                Expression.Call(
                    TimeSpanToSwitchOffsetMethod,
                    QueryCompilationContext.QueryContextParameter,
                    Expression.Constant(offsetParameter.Name)),
                QueryCompilationContext.QueryContextParameter);

            var runtimeParameter =
                _queryCompilationContext.RegisterRuntimeParameter(
                    $"{offsetParameter.Name}_offset", lambda);

            return new SqlParameterExpression(runtimeParameter.Name!, runtimeParameter.Type, varcharTypeMapping);
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public static string? ConstructLikePatternParameter(
        QueryContext queryContext,
        string baseParameterName,
        StartsEndsWithContains methodType)
        => queryContext.Parameters[baseParameterName] switch
        {
            null => null,

            // In .NET, all strings start/end with the empty string, but SQL LIKE return false for empty patterns.
            // Return % which always matches instead.
            "" => "%",

            string s => methodType switch
            {
                StartsEndsWithContains.StartsWith => $"{EscapeLikePattern(s)}%",
                StartsEndsWithContains.EndsWith => $"%{EscapeLikePattern(s)}",
                StartsEndsWithContains.Contains => $"%{EscapeLikePattern(s)}%",
                _ => throw new ArgumentOutOfRangeException(nameof(methodType), methodType, null)
            },

            char s when !IsLikeWildChar(s) && s != LikeEscapeChar => methodType switch
            {
                StartsEndsWithContains.StartsWith => $"{s}%",
                StartsEndsWithContains.EndsWith => $"%{s}",
                StartsEndsWithContains.Contains => $"%{s}%",
                _ => throw new ArgumentOutOfRangeException(nameof(methodType), methodType, null)
            },

            char s => methodType switch
            {
                StartsEndsWithContains.StartsWith => $"{LikeEscapeChar}{s}%",
                StartsEndsWithContains.EndsWith => $"%{LikeEscapeChar}{s}",
                StartsEndsWithContains.Contains => $"%{LikeEscapeChar}{s}%",
                _ => throw new ArgumentOutOfRangeException(nameof(methodType), methodType, null)
            },

            _ => throw new UnreachableException()
        };

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public static string? ConstructSwitchOffsetParameter(
        QueryContext queryContext,
        string baseParameterName)
        => queryContext.Parameters[baseParameterName] switch
        {
            null => null,
            TimeSpan timeSpan => TimeSpanToOffsetString(timeSpan),
            _ => throw new UnreachableException()
        };

    private static string TimeSpanToOffsetString(TimeSpan timeSpan)
    {
        if (timeSpan.Ticks % TimeSpan.TicksPerMinute != 0)
        {
            throw new InvalidOperationException(SqlServerStrings.TimeSpanOffsetPrecisionNotSupported);
        }

        var totalMinutes = timeSpan.Ticks / TimeSpan.TicksPerMinute;
        if (totalMinutes is < -14 * 60 or > 14 * 60)
        {
            throw new InvalidOperationException(SqlServerStrings.TimeSpanOffsetOutOfRange(timeSpan));
        }

        var sign = totalMinutes >= 0 ? "+" : "-";
        var absoluteTotalMinutes = Math.Abs(totalMinutes);
        var hours = absoluteTotalMinutes / 60;
        var minutes = absoluteTotalMinutes % 60;

        return $"{sign}{hours:D2}:{minutes:D2}";
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public enum StartsEndsWithContains
    {
        /// <summary>
        ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
        ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
        ///     any release. You should only use it directly in your code with extreme caution and knowing that
        ///     doing so can result in application failures when updating to a new Entity Framework Core release.
        /// </summary>
        StartsWith,

        /// <summary>
        ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
        ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
        ///     any release. You should only use it directly in your code with extreme caution and knowing that
        ///     doing so can result in application failures when updating to a new Entity Framework Core release.
        /// </summary>
        EndsWith,

        /// <summary>
        ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
        ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
        ///     any release. You should only use it directly in your code with extreme caution and knowing that
        ///     doing so can result in application failures when updating to a new Entity Framework Core release.
        /// </summary>
        Contains
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    private static bool IsLikeWildChar(char c)
        => c is '%' or '_' or '['; // See https://docs.microsoft.com/en-us/sql/t-sql/language-elements/like-transact-sql

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    private static string EscapeLikePattern(string pattern)
    {
        int i;
        for (i = 0; i < pattern.Length; i++)
        {
            var c = pattern[i];
            if (IsLikeWildChar(c) || c == LikeEscapeChar)
            {
                break;
            }
        }

        if (i == pattern.Length) // No special characters were detected, just return the original pattern string
        {
            return pattern;
        }

        var builder = new StringBuilder(pattern, 0, i, pattern.Length + 10);

        for (; i < pattern.Length; i++)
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
    public override SqlExpression? GenerateGreatest(IReadOnlyList<SqlExpression> expressions, Type resultType)
    {
        // Docs: https://learn.microsoft.com/sql/t-sql/functions/logical-functions-greatest-transact-sql
        if (_sqlServerSingletonOptions.EngineType == SqlServerEngineType.SqlServer
            && _sqlServerSingletonOptions.SqlServerCompatibilityLevel < 160)
        {
            return null;
        }

        if (_sqlServerSingletonOptions.EngineType == SqlServerEngineType.AzureSql
            && _sqlServerSingletonOptions.AzureSqlCompatibilityLevel < 160)
        {
            return null;
        }

        var resultTypeMapping = ExpressionExtensions.InferTypeMapping(expressions);

        // If one or more arguments aren't NULL, then NULL arguments are ignored during comparison.
        // If all arguments are NULL, then GREATEST returns NULL.
        return _sqlExpressionFactory.Function(
            "GREATEST", expressions, nullable: true, Enumerable.Repeat(false, expressions.Count), resultType, resultTypeMapping);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public override SqlExpression? GenerateLeast(IReadOnlyList<SqlExpression> expressions, Type resultType)
    {
        // Docs: https://learn.microsoft.com/sql/t-sql/functions/logical-functions-least-transact-sql
        if (_sqlServerSingletonOptions.EngineType == SqlServerEngineType.SqlServer
            && _sqlServerSingletonOptions.SqlServerCompatibilityLevel < 160)
        {
            return null;
        }

        if (_sqlServerSingletonOptions.EngineType == SqlServerEngineType.AzureSql
            && _sqlServerSingletonOptions.AzureSqlCompatibilityLevel < 160)
        {
            return null;
        }

        var resultTypeMapping = ExpressionExtensions.InferTypeMapping(expressions);

        // If one or more arguments aren't NULL, then NULL arguments are ignored during comparison.
        // If all arguments are NULL, then LEAST returns NULL.
        return _sqlExpressionFactory.Function(
            "LEAST", expressions, nullable: true, Enumerable.Repeat(false, expressions.Count), resultType, resultTypeMapping);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override bool IsCountOverNullableColumnSupported(ColumnExpression column, Expression? selector)
        => base.IsCountOverNullableColumnSupported(column, selector)
            && !IsLargeObjectType(column.TypeMapping!.StoreTypeNameBase);

    // COUNT doesn't accept the legacy text, ntext and image types, but IS NOT NULL does. The store type keeps the spelling from
    // HasColumnType, which SQL Server matches regardless of case or brackets.
    private static bool IsLargeObjectType(string storeTypeNameBase)
    {
        var name = storeTypeNameBase.Trim();
        if (name.StartsWith('[') && name.EndsWith(']'))
        {
            name = name[1..^1];
        }

        return name.Equals("text", StringComparison.OrdinalIgnoreCase)
            || name.Equals("ntext", StringComparison.OrdinalIgnoreCase)
            || name.Equals("image", StringComparison.OrdinalIgnoreCase);
    }

    private Expression TranslateByteArrayElementAccess(Expression array, Expression index, Type resultType)
    {
        var visitedArray = Visit(array);
        var visitedIndex = Visit(index);

        return visitedArray is SqlExpression sqlArray
            && visitedIndex is SqlExpression sqlIndex
                ? Dependencies.SqlExpressionFactory.Convert(
                    Dependencies.SqlExpressionFactory.Function(
                        "SUBSTRING",
                        [
                            sqlArray,
                            Dependencies.SqlExpressionFactory.Add(
                                Dependencies.SqlExpressionFactory.ApplyDefaultTypeMapping(sqlIndex),
                                Dependencies.SqlExpressionFactory.Constant(1)),
                            Dependencies.SqlExpressionFactory.Constant(1)
                        ],
                        nullable: true,
                        argumentsPropagateNullability: Statics.TrueArrays[3],
                        typeof(byte[])),
                    resultType)
                : QueryCompilationContext.NotTranslatedExpression;
    }

    [DebuggerStepThrough]
    private static bool TranslationFailed(Expression? original, Expression? translation, out SqlExpression? castTranslation)
    {
        if (original != null
            && translation is not SqlExpression)
        {
            castTranslation = null;
            return true;
        }

        castTranslation = translation as SqlExpression;
        return false;
    }

    private static string? GetProviderType(SqlExpression expression)
        => expression.TypeMapping?.StoreType;
}
