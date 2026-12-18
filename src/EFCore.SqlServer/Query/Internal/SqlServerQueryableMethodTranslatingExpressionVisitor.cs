// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.SqlServer.Infrastructure.Internal;
using Microsoft.EntityFrameworkCore.SqlServer.Internal;
using Microsoft.EntityFrameworkCore.SqlServer.Metadata.Internal;
using Microsoft.EntityFrameworkCore.SqlServer.Query.Internal.SqlExpressions;
using Microsoft.EntityFrameworkCore.SqlServer.Storage.Internal;

namespace Microsoft.EntityFrameworkCore.SqlServer.Query.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public class SqlServerQueryableMethodTranslatingExpressionVisitor : RelationalQueryableMethodTranslatingExpressionVisitor
{
    private static readonly HashSet<string> JsonContainsSupportedStoreTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "bigint", "int", "smallint", "tinyint", "decimal", "numeric", "float", "real", "money", "smallmoney",
        "bit", "char", "varchar", "nchar", "nvarchar"
    };

    private readonly SqlServerQueryCompilationContext _queryCompilationContext;
    private readonly IRelationalTypeMappingSource _typeMappingSource;
    private readonly ISqlExpressionFactory _sqlExpressionFactory;
    private readonly ISqlServerSingletonOptions _sqlServerSingletonOptions;

    private HashSet<ColumnExpression>? _columnsWithMultipleSetters;
    private HashSet<ColumnExpression>? _columnsFilteredNotNull;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public SqlServerQueryableMethodTranslatingExpressionVisitor(
        QueryableMethodTranslatingExpressionVisitorDependencies dependencies,
        RelationalQueryableMethodTranslatingExpressionVisitorDependencies relationalDependencies,
        SqlServerQueryCompilationContext queryCompilationContext,
        ISqlServerSingletonOptions sqlServerSingletonOptions)
        : base(dependencies, relationalDependencies, queryCompilationContext)
    {
        _queryCompilationContext = queryCompilationContext;
        _typeMappingSource = relationalDependencies.TypeMappingSource;
        _sqlExpressionFactory = relationalDependencies.SqlExpressionFactory;
        _sqlServerSingletonOptions = sqlServerSingletonOptions;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected SqlServerQueryableMethodTranslatingExpressionVisitor(
        SqlServerQueryableMethodTranslatingExpressionVisitor parentVisitor)
        : base(parentVisitor)
    {
        _queryCompilationContext = parentVisitor._queryCompilationContext;
        _typeMappingSource = parentVisitor._typeMappingSource;
        _sqlExpressionFactory = parentVisitor._sqlExpressionFactory;
        _sqlServerSingletonOptions = parentVisitor._sqlServerSingletonOptions;
    }

    /// <inheritdoc />
    protected override bool SupportsGroupingSets
        => true;

    /// <inheritdoc />
    protected override bool EmptyGroupingSetReturnsRowForEmptySource
        => false;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override SqlExpression CreateGroupingId(IReadOnlyList<SqlExpression> columns)
        => _sqlExpressionFactory.Function("GROUPING_ID", columns, nullable: false, columns.Select(_ => false), typeof(int));

    /// <inheritdoc />
    protected override bool SupportsExtremalKeyLookup
        => true;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override QueryableMethodTranslatingExpressionVisitor CreateSubqueryVisitor()
        => new SqlServerQueryableMethodTranslatingExpressionVisitor(this);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitMethodCall(MethodCallExpression node)
    {
        var method = node.Method;

        // A temporal operator normally executes while the query is being built, returning a
        // temporal query root. Inside EF.CompileQuery/CompileAsyncQuery it is never executed -- the
        // lambda is only an expression tree -- so the call reaches translation intact. It cannot be
        // honoured here: the point-in-time is emitted into the SQL as a literal
        // (SqlServerQuerySqlGenerator, GenerateSqlLiteral), and a compiled query caches one SQL
        // string across invocations, so a value that varies per invocation has nowhere to go.
        // Report that rather than letting it fall through to a generic "could not be translated".
        if (method.DeclaringType == typeof(SqlServerDbSetExtensions))
        {
            throw new InvalidOperationException(
                SqlServerStrings.TemporalOperatorRequiresConstantArgumentInCompiledQuery(method.Name));
        }

        if (method.DeclaringType == typeof(SqlServerQueryableExtensions)
            && Visit(node.Arguments[0]) is ShapedQueryExpression source)
        {
            switch (method.Name)
            {
                case nameof(SqlServerQueryableExtensions.VectorSearch)
                    when node.Arguments is
                    [
                        _, // source, translated above
                        UnaryExpression { NodeType: ExpressionType.Quote, Operand: LambdaExpression vectorPropertySelector },
                        var similarTo,
                        var metric
                    ]
                    && source is
                    {
                        // Since EF.Functions.VectorSearch() is an extension over DbSet directly (not IQueryable<T>), we know the query
                        // expression is an empty SelectExpression
                        QueryExpression: SelectExpression { Tables: [TableExpression table] } select,
                        ShaperExpression: StructuralTypeShaperExpression
                        {
                            StructuralType: IEntityType entityType,
                            ValueBufferExpression: ProjectionBindingExpression projectionBinding,
                        } entityShaper
                    }:
                {
                    if (TranslateLambdaExpression(source, vectorPropertySelector) is not ColumnExpression vectorColumn)
                    {
                        throw new InvalidOperationException(SqlServerStrings.VectorSearchRequiresColumn);
                    }

                    if (TranslateExpression(similarTo) is not { } translatedSimilarTo
                        || TranslateExpression(metric, applyDefaultTypeMapping: false) is not { } translatedMetric)
                    {
                        return QueryCompilationContext.NotTranslatedExpression;
                    }

                    // Apply varchar instead of the default nvarchar to avoid the N'...' syntax
                    translatedMetric = _sqlExpressionFactory.ApplyTypeMapping(
                        translatedMetric, _typeMappingSource.FindMapping("varchar(max)"));

                    var vectorSearchFunction = new TableValuedFunctionExpression(
                        _queryCompilationContext.SqlAliasManager.GenerateTableAlias("vector_search"),
                        "VECTOR_SEARCH",
                        [
                            // Note that SQL Server VECTOR_SEARCH() really does accept a full table expression as its first
                            // argument, including a table alias which is then used to refer to the original table's columns:
                            // VECTOR_SEARCH([Blogs] AS b, ...)
                            table,
                            // We pass the column as a regular ColumnExpression (in SQL generation we'll only write out the name, without the table alias,
                            // as required by SQL Server)
                            vectorColumn,
                            translatedSimilarTo,
                            translatedMetric
                        ]);

                    // We have the VECTOR_SEARCH() function call. Modify the SelectExpression and shaper to use it and project
                    // the appropriate things.
#pragma warning disable EF1001 // Internal EF Core API usage.
                    select.SetTables([vectorSearchFunction]);
#pragma warning restore EF1001 // Internal EF Core API usage.

                    var resultType = node.Method.ReturnType.GetSequenceType();
                    var entityProjection = select.GetProjection(projectionBinding);
                    var valueProjectionMember = new ProjectionMember().Append(resultType.GetProperty(nameof(VectorSearchResult<>.Value))!);
                    var distanceProjectionMember =
                        new ProjectionMember().Append(resultType.GetProperty(nameof(VectorSearchResult<>.Distance))!);

                    select.ReplaceProjection(
                        new Dictionary<ProjectionMember, Expression>
                        {
                            [valueProjectionMember] = entityProjection,
                            [distanceProjectionMember] = new ColumnExpression(
                                "Distance", vectorSearchFunction.Alias, typeof(double), _typeMappingSource.FindMapping(typeof(double)),
                                nullable: false)
                        });

                    var shaper = Expression.New(
                        resultType.GetConstructors().Single(),
                        arguments:
                        [
                            entityShaper.Update(new ProjectionBindingExpression(select, valueProjectionMember, typeof(ValueBuffer))),
                            new ProjectionBindingExpression(select, distanceProjectionMember, typeof(double))
                        ],
                        members:
                        [
                            resultType.GetProperty(nameof(VectorSearchResult<>.Value))!,
                            resultType.GetProperty(nameof(VectorSearchResult<>.Distance))!
                        ]);
                    {
                        return new ShapedQueryExpression(select, shaper);
                    }
                }

                case nameof(SqlServerQueryableExtensions.WithApproximate):
                {
                    return TranslateWithApproximate(source);
                }

                case nameof(SqlServerQueryableExtensions.FreeTextTable) or nameof(SqlServerQueryableExtensions.ContainsTable)
                    when source is
                    {
                        QueryExpression: SelectExpression { Tables: [TableExpression table] } select,
                        ShaperExpression: StructuralTypeShaperExpression
                    }:
                {
                    return TranslateFullTextTableFunction(node, source, select, table);
                }
            }
        }

        return base.VisitMethodCall(node);
    }

    private Expression TranslateFullTextTableFunction(
        MethodCallExpression methodCallExpression,
        ShapedQueryExpression source,
        SelectExpression select,
        TableExpression table)
    {
        var method = methodCallExpression.Method;
        var functionName = method.Name switch
        {
            nameof(SqlServerQueryableExtensions.FreeTextTable) => "FREETEXTTABLE",
            nameof(SqlServerQueryableExtensions.ContainsTable) => "CONTAINSTABLE",
            _ => throw new UnreachableException($"Unexpected full-text method '{method.Name}'.")
        };

        var (columnsExpression, searchText, languageTerm, topN) = methodCallExpression.Arguments switch
        {
            // columnSelector overload: (source, columnSelector, searchText, languageTerm?, topN?)
            [_, UnaryExpression { NodeType: ExpressionType.Quote, Operand: LambdaExpression columnSelector }, var s, var l, var t]
                => (ExtractColumnsFromSelector(columnSelector, source)
                    ?? throw new InvalidOperationException(SqlServerStrings.InvalidColumnNameForFreeText), s, l, t),

            // No column selector (all-columns overload): (source, searchText, languageTerm?, topN?)
            // Use an empty array to signal "*" (all columns)
            [_, var s, var l, var t] => ((Expression)Expression.NewArrayInit(typeof(ColumnExpression)), s, l, t),

            _ => throw new UnreachableException("Unexpected argument shape for full-text table function.")
        };

        if (TranslateExpression(searchText) is not { } translatedSearchText
            || TranslateExpression(languageTerm) is not { } translatedLanguageTerm
            || TranslateExpression(topN) is not { } translatedTopN)
        {
            return QueryCompilationContext.NotTranslatedExpression;
        }

        // Get the key type from the method's return type: IQueryable<FullTextSearchResult<TKey>>
        var resultType = method.ReturnType.GetSequenceType();
        var keyType = resultType.GetGenericArguments()[0];

        List<Expression> arguments = [table, columnsExpression, translatedSearchText];
        if (translatedLanguageTerm is not SqlConstantExpression { Value: null })
        {
            arguments.Add(translatedLanguageTerm);
        }

        // See note in SqlServerSqlNullabilityProcessor, where we remove the topN argument if it's a NULL parameter.
        if (translatedTopN is not SqlConstantExpression { Value: null })
        {
            arguments.Add(translatedTopN);
        }

        var fullTextTableFunction = new TableValuedFunctionExpression(
            _queryCompilationContext.SqlAliasManager.GenerateTableAlias(functionName.ToLowerInvariant()),
            functionName,
            arguments);

#pragma warning disable EF1001 // Internal EF Core API usage.
        select.SetTables([fullTextTableFunction]);
#pragma warning restore EF1001 // Internal EF Core API usage.

        var keyProjectionMember = new ProjectionMember().Append(resultType.GetProperty(nameof(FullTextSearchResult<int>.Key))!);
        var rankProjectionMember = new ProjectionMember().Append(resultType.GetProperty(nameof(FullTextSearchResult<int>.Rank))!);

        select.ReplaceProjection(
            new Dictionary<ProjectionMember, Expression>
            {
                [keyProjectionMember] =
                    new ColumnExpression(
                        "KEY", fullTextTableFunction.Alias, keyType, _typeMappingSource.FindMapping(keyType), nullable: false),
                [rankProjectionMember] = new ColumnExpression(
                    "RANK", fullTextTableFunction.Alias, typeof(int), _typeMappingSource.FindMapping(typeof(int)), nullable: false)
            });

        var shaper = Expression.New(
            resultType.GetConstructors().Single(),
            arguments:
            [
                new ProjectionBindingExpression(select, keyProjectionMember, keyType),
                new ProjectionBindingExpression(select, rankProjectionMember, typeof(int))
            ],
            members:
            [
                resultType.GetProperty(nameof(FullTextSearchResult<>.Key))!,
                resultType.GetProperty(nameof(FullTextSearchResult<>.Rank))!
            ]);

        return new ShapedQueryExpression(select, shaper);
    }

    private NewArrayExpression? ExtractColumnsFromSelector(LambdaExpression columnSelector, ShapedQueryExpression source)
    {
        var body = columnSelector.Body;

        // Handle Convert node (when lambda returns object but property is a value type or different type)
        if (body is UnaryExpression { NodeType: ExpressionType.Convert } convert)
        {
            body = convert.Operand;
        }

        switch (body)
        {
            // Single column: e => e.Property
            case MemberExpression:
                // Translate and return the column expression wrapped in an array
                return TranslateLambdaExpression(source, columnSelector) is ColumnExpression column
                    ? Expression.NewArrayInit(typeof(string), column)
                    : null;

            // Multiple columns: e => new { e.Property1, e.Property2 }
            case NewExpression @new:
                var columns = new List<ColumnExpression>();
                foreach (var argument in @new.Arguments)
                {
                    var argBody = argument;
                    if (argBody is UnaryExpression { NodeType: ExpressionType.Convert } argConvert)
                    {
                        argBody = argConvert.Operand;
                    }

                    if (argBody is MemberExpression)
                    {
                        // Create a lambda for this single member to translate it
                        var param = columnSelector.Parameters[0];
                        var singleMemberLambda = Expression.Lambda(argBody, param);
                        if (TranslateLambdaExpression(source, singleMemberLambda) is ColumnExpression col)
                        {
                            columns.Add(col);
                        }
                        else
                        {
                            return null;
                        }
                    }
                    else
                    {
                        return null;
                    }
                }

                // Return a NewArrayExpression containing all the ColumnExpressions
                return columns.Count > 0
                    ? Expression.NewArrayInit(typeof(string), columns)
                    : null;

            default:
                return null;
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitExtension(Expression node)
    {
        if (node is TemporalQueryRootExpression queryRootExpression)
        {
            var selectExpression = CreateSelect(queryRootExpression.EntityType);
            Func<TableExpression, TableExpressionBase> annotationApplyingFunc = queryRootExpression switch
            {
                TemporalAllQueryRootExpression => te => te
                    .AddAnnotation(SqlServerAnnotationNames.TemporalOperationType, TemporalOperationType.All),
                TemporalAsOfQueryRootExpression asOf => te => te
                    .AddAnnotation(SqlServerAnnotationNames.TemporalOperationType, TemporalOperationType.AsOf)
                    .AddAnnotation(SqlServerAnnotationNames.TemporalAsOfPointInTime, asOf.PointInTime),
                TemporalBetweenQueryRootExpression between => te => te
                    .AddAnnotation(SqlServerAnnotationNames.TemporalOperationType, TemporalOperationType.Between)
                    .AddAnnotation(SqlServerAnnotationNames.TemporalRangeOperationFrom, between.From)
                    .AddAnnotation(SqlServerAnnotationNames.TemporalRangeOperationTo, between.To),
                TemporalContainedInQueryRootExpression containedIn => te => te
                    .AddAnnotation(SqlServerAnnotationNames.TemporalOperationType, TemporalOperationType.ContainedIn)
                    .AddAnnotation(SqlServerAnnotationNames.TemporalRangeOperationFrom, containedIn.From)
                    .AddAnnotation(SqlServerAnnotationNames.TemporalRangeOperationTo, containedIn.To),
                TemporalFromToQueryRootExpression fromTo => te => te
                    .AddAnnotation(SqlServerAnnotationNames.TemporalOperationType, TemporalOperationType.FromTo)
                    .AddAnnotation(SqlServerAnnotationNames.TemporalRangeOperationFrom, fromTo.From)
                    .AddAnnotation(SqlServerAnnotationNames.TemporalRangeOperationTo, fromTo.To),
                _ => throw new InvalidOperationException(queryRootExpression.Print()),
            };

            selectExpression = (SelectExpression)new TemporalAnnotationApplyingExpressionVisitor(annotationApplyingFunc)
                .Visit(selectExpression);

            var projectionBindingExpression = new ProjectionBindingExpression(
                selectExpression,
                new ProjectionMember(),
                typeof(ValueBuffer));

            // A range operation returns every version of a row, so the key alone no longer identifies a row; the period does.
            if (queryRootExpression is not TemporalAsOfQueryRootExpression)
            {
                var temporalEntityType = queryRootExpression.EntityType.GetRootType();
                var projection = (StructuralTypeProjectionExpression)selectExpression.GetProjection(projectionBindingExpression);
                foreach (var periodPropertyName in new[]
                         {
                             temporalEntityType.GetPeriodStartPropertyName()!, temporalEntityType.GetPeriodEndPropertyName()!
                         })
                {
                    var periodProperty = temporalEntityType.GetProperty(periodPropertyName);
#pragma warning disable EF1001 // AddToIdentifier() is pubternal
                    selectExpression.AddToIdentifier(
                        (ColumnExpression)projection.BindProperty(periodProperty), periodProperty.GetKeyValueComparer());
#pragma warning restore EF1001
                }
            }

            return new ShapedQueryExpression(
                selectExpression,
                new RelationalStructuralTypeShaperExpression(
                    queryRootExpression.EntityType,
                    projectionBindingExpression,
                    false));
        }

        return base.VisitExtension(node);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override ShapedQueryExpression? TranslatePrimitiveCollection(
        SqlExpression sqlExpression,
        IProperty? property,
        string tableAlias)
    {
        if (_sqlServerSingletonOptions.EngineType == SqlServerEngineType.SqlServer
            && _sqlServerSingletonOptions.SqlServerCompatibilityLevel < 130)
        {
            AddTranslationErrorDetails(
                SqlServerStrings.CompatibilityLevelTooLowForScalarCollections(_sqlServerSingletonOptions.SqlServerCompatibilityLevel));

            return null;
        }

        if (_sqlServerSingletonOptions.EngineType == SqlServerEngineType.AzureSql
            && _sqlServerSingletonOptions.AzureSqlCompatibilityLevel < 130)
        {
            AddTranslationErrorDetails(
                SqlServerStrings.CompatibilityLevelTooLowForScalarCollections(_sqlServerSingletonOptions.AzureSqlCompatibilityLevel));

            return null;
        }

        // Generate the OPENJSON function expression, and wrap it in a SelectExpression.

        // Note that where the elementTypeMapping is known (i.e. collection columns), we immediately generate OPENJSON with a WITH clause
        // (i.e. with a columnInfo), which determines the type conversion to apply to the JSON elements coming out.
        // For parameter collections, the element type mapping will only be inferred and applied later (see
        // SqlServerInferredTypeMappingApplier below), at which point the we'll apply it to add the WITH clause.
        var elementTypeMapping = (RelationalTypeMapping?)sqlExpression.TypeMapping?.ElementTypeMapping;

        var openJsonExpression = elementTypeMapping is null
            ? new SqlServerOpenJsonExpression(tableAlias, sqlExpression)
            : new SqlServerOpenJsonExpression(
                tableAlias, sqlExpression,
                columnInfos:
                [
                    new SqlServerOpenJsonExpression.ColumnInfo
                    {
                        Name = "value",
                        TypeMapping = elementTypeMapping,
                        Path = []
                    }
                ]);

        var elementClrType = sqlExpression.Type.GetSequenceType();

        // If this is a collection property, get the element's nullability out of metadata. Otherwise, this is a parameter property, in
        // which case we only have the CLR type (note that we cannot produce different SQLs based on the nullability of an *element* in
        // a parameter collection - our caching mechanism only supports varying by the nullability of the parameter itself (i.e. the
        // collection).
        var isElementNullable = property?.GetElementType()!.IsNullable;

        var keyColumnTypeMapping = _typeMappingSource.FindMapping("nvarchar(4000)")!;
#pragma warning disable EF1001 // Internal EF Core API usage.
        var selectExpression = new SelectExpression(
            [openJsonExpression],
            new ColumnExpression(
                "value",
                tableAlias,
                elementClrType.UnwrapNullableType(),
                elementTypeMapping,
                isElementNullable ?? elementClrType.IsNullableType()),
            identifier:
            [
                (new ColumnExpression("key", tableAlias, typeof(string), keyColumnTypeMapping, nullable: false),
                    keyColumnTypeMapping.Comparer)
            ],
            _queryCompilationContext.SqlAliasManager);
#pragma warning restore EF1001 // Internal EF Core API usage.

        // OPENJSON doesn't guarantee the ordering of the elements coming out; when using OPENJSON without WITH, a [key] column is returned
        // with the JSON array's ordering, which we can ORDER BY; this option doesn't exist with OPENJSON with WITH, unfortunately.
        // However, OPENJSON with WITH has better performance, and also applies JSON-specific conversions we cannot be done otherwise
        // (e.g. OPENJSON with WITH does base64 decoding for VARBINARY).
        // Here we generate OPENJSON with WITH, but also add an ordering by [key] - this is a temporary invalid representation.
        // In SqlServerQueryTranslationPostprocessor, we'll post-process the expression; if the ORDER BY was stripped (e.g. because of
        // IN, EXISTS or a set operation), we'll just leave the OPENJSON with WITH. If not, we'll convert the OPENJSON with WITH to an
        // OPENJSON without WITH.
        // Note that the OPENJSON 'key' column is an nvarchar - we convert it to an int before sorting.
        selectExpression.AppendOrdering(
            new OrderingExpression(
                _sqlExpressionFactory.Convert(
                    selectExpression.CreateColumnExpression(
                        openJsonExpression,
                        "key",
                        typeof(string),
                        typeMapping: _typeMappingSource.FindMapping("nvarchar(4000)"),
                        columnNullable: false),
                    typeof(int),
                    _typeMappingSource.FindMapping(typeof(int))),
                ascending: true));

        var shaperExpression = (Expression)new ProjectionBindingExpression(
            selectExpression, new ProjectionMember(), elementClrType.MakeNullable());
        if (shaperExpression.Type != elementClrType)
        {
            Check.DebugAssert(
                elementClrType.MakeNullable() == shaperExpression.Type,
                "expression.Type must be nullable of targetType");

            shaperExpression = Expression.Convert(shaperExpression, elementClrType);
        }

        return new ShapedQueryExpression(selectExpression, shaperExpression);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override ShapedQueryExpression TransformJsonQueryToTable(JsonQueryExpression jsonQueryExpression)
    {
        var structuralType = jsonQueryExpression.StructuralType;

        // Calculate the table alias for the OPENJSON expression based on the last named path segment
        // (or the JSON column name if there are none)
        var lastNamedPathSegment = jsonQueryExpression.Path.LastOrDefault(ps => ps.PropertyName is not null);
        var tableAlias =
            _queryCompilationContext.SqlAliasManager.GenerateTableAlias(
                lastNamedPathSegment.PropertyName ?? jsonQueryExpression.JsonColumn.Name);

        // We now add all of projected entity's the properties and navigations into the OPENJSON's WITH clause. Note that navigations
        // get AS JSON, which projects out the JSON sub-document for them as text, which can be further navigated into.
        var columnInfos = new List<SqlServerOpenJsonExpression.ColumnInfo>();

        // We're only interested in properties which actually exist in the JSON, filter out uninteresting shadow keys
        // (for owned JSON entities)
        foreach (var property in structuralType.GetPropertiesInHierarchy())
        {
            if (jsonQueryExpression.FindJsonElement(property) is { PropertyName: { } jsonPropertyName } element)
            {
                var typeMapping = element.StoreTypeMapping!;
                columnInfos.Add(
                    new SqlServerOpenJsonExpression.ColumnInfo
                    {
                        Name = jsonPropertyName,
                        TypeMapping = typeMapping,
                        Path = [new PathSegment(jsonPropertyName)],
                        AsJson = typeMapping.ElementTypeMapping is not null
                    });
            }
        }

        var nestedJsonPropertyNames = jsonQueryExpression.StructuralType switch
        {
            IEntityType entityType
                => entityType.GetNavigationsInHierarchy()
                    .Where(n => n.ForeignKey.IsOwnership
                        && n.TargetEntityType.IsMappedToJson()
                        && n.ForeignKey.PrincipalToDependent == n)
                    .Select(n => n.TargetEntityType.GetJsonPropertyName()
                        ?? throw new UnreachableException("JSON-mapped navigation without a JSON property name.")),

            IComplexType complexType
                => complexType.GetComplexProperties().Select(p => p.ComplexType.GetJsonPropertyName()
                    ?? throw new UnreachableException("JSON-mapped complex property without a JSON property name.")),

            _ => throw new UnreachableException("Unexpected structural type when transforming JSON query to table.")
        };

        foreach (var jsonPropertyName in nestedJsonPropertyNames)
        {
            columnInfos.Add(
                new SqlServerOpenJsonExpression.ColumnInfo
                {
                    Name = jsonPropertyName,
                    TypeMapping = jsonQueryExpression.JsonColumn.TypeMapping!,
                    Path = [new PathSegment(jsonPropertyName)],
                    AsJson = true
                });
        }

        // The [key] column of OPENJSON (the index of the element in the array, which orders the elements) is referenced by name next to
        // the WITH columns, so a JSON property named "key" needs another column name (see GetJsonElementColumnName).
        if (columnInfos.FindIndex(c => c.Name == "key") is var keyColumnIndex and >= 0)
        {
            var columnName = "key";
            for (var i = 0; columnInfos.Any(c => string.Equals(c.Name, columnName, StringComparison.OrdinalIgnoreCase)); i++)
            {
                columnName = "key" + i;
            }

            columnInfos[keyColumnIndex] = columnInfos[keyColumnIndex] with { Name = columnName };
        }

        var openJsonExpression = new SqlServerOpenJsonExpression(
            tableAlias, jsonQueryExpression.JsonColumn, jsonQueryExpression.Path, columnInfos);

#pragma warning disable EF1001 // Internal EF Core API usage.
        var selectExpression = CreateSelect(
            jsonQueryExpression,
            openJsonExpression,
            "key",
            typeof(string),
            _typeMappingSource.FindMapping("nvarchar(4000)")!);
#pragma warning restore EF1001 // Internal EF Core API usage.

        // See note on OPENJSON and ordering in TranslateCollection
        selectExpression.AppendOrdering(
            new OrderingExpression(
                _sqlExpressionFactory.Convert(
                    selectExpression.CreateColumnExpression(
                        openJsonExpression,
                        "key",
                        typeof(string),
                        typeMapping: _typeMappingSource.FindMapping("nvarchar(4000)"),
                        columnNullable: false),
                    typeof(int),
                    _typeMappingSource.FindMapping(typeof(int))),
                ascending: true));

        return new ShapedQueryExpression(
            selectExpression,
            new RelationalStructuralTypeShaperExpression(
                jsonQueryExpression.StructuralType,
                new ProjectionBindingExpression(
                    selectExpression,
                    new ProjectionMember(),
                    typeof(ValueBuffer)),
                false));
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override string GetJsonElementColumnName(TableExpressionBase tableExpressionBase, string jsonPropertyName)
        => tableExpressionBase is SqlServerOpenJsonExpression { ColumnInfos: { } columnInfos } && columnInfos.FirstOrDefault(c => c.Path is [{ PropertyName: var propertyName }] && propertyName == jsonPropertyName) is { Name: { } columnName } ? columnName : jsonPropertyName;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override ShapedQueryExpression? TranslateContains(ShapedQueryExpression source, Expression item)
    {
        // Attempt to translate to JSON_CONTAINS for SQL Server 2025+ (compatibility level 170+).
        // JSON_CONTAINS is more efficient than IN (SELECT ... FROM OPENJSON(...)) for primitive collections.
        if (_sqlServerSingletonOptions.SupportsJsonType
            && source.QueryExpression is SelectExpression
            {
                // Primitive collection over OPENJSON (e.g. [p].[Ints])
                Tables:
                [
                    SqlServerOpenJsonExpression
                {
                    // JSON_CONTAINS() is only supported over json, not nvarchar
                    Json: { TypeMapping: SqlServerJsonTypeMapping } json,
                    Path: null,
                    ColumnInfos: [{ Name: "value", TypeMapping: { Converter: null } elementTypeMapping }]
                }
                ],
                Predicate: null,
                GroupBy: [],
                Having: null,
                IsDistinct: false,
                Limit: null,
                Offset: null
            }
            && TranslateExpression(item, applyDefaultTypeMapping: false) is { } translatedItem
            // JSON_CONTAINS only accepts numeric, character and bit SQL values, and the item must use the same
            // representation as the collection elements.
            && _sqlExpressionFactory.ApplyDefaultTypeMapping(translatedItem) is
            { TypeMapping: { } itemTypeMapping } mappedItem
            && JsonContainsSupportedStoreTypes.Contains(itemTypeMapping.StoreTypeNameBase)
            && string.Equals(
                mappedItem.TypeMapping!.StoreTypeNameBase, elementTypeMapping.StoreTypeNameBase, StringComparison.OrdinalIgnoreCase)
            // Literal untyped NULL not supported as item by JSON_CONTAINS().
            // For any other nullable item, SqlServerNullabilityProcessor will add a null check around the JSON_CONTAINS call.
            // TODO: reverify this once JSON_CONTAINS comes out of preview, #37715
            && translatedItem is not SqlConstantExpression { Value: null }
            // Note: JSON_CONTAINS doesn't allow searching for null items within a JSON collection (returns 0)
            // As a result, we only translate to JSON_CONTAINS when we know that either the item is non-nullable or the collection's elements are.
            // TODO: reverify this once JSON_CONTAINS comes out of preview, #37715
            && (
                translatedItem is ColumnExpression { IsNullable: false } or SqlConstantExpression { Value: not null }
                || !translatedItem.Type.IsNullableType()
                || (json.Type.GetSequenceType() is var elementClrType && !elementClrType.IsNullableType())))
        {
            // JSON_CONTAINS returns 1 if found, 0 if not found. It's a search condition expression.
            var jsonContains = _sqlExpressionFactory.Equal(
                _sqlExpressionFactory.Function(
                    "JSON_CONTAINS",
                    [json, mappedItem],
                    nullable: true,
                    argumentsPropagateNullability: [true, false],
                    typeof(int)),
                _sqlExpressionFactory.Constant(1));

#pragma warning disable EF1001 // Internal EF Core API usage.
            var selectExpression = new SelectExpression(jsonContains, _queryCompilationContext.SqlAliasManager);
            return source.Update(
                selectExpression,
                Expression.Convert(
                    new ProjectionBindingExpression(selectExpression, new ProjectionMember(), typeof(bool?)),
                    typeof(bool)));
#pragma warning restore EF1001 // Internal EF Core API usage.
        }

        return base.TranslateContains(source, item);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override ShapedQueryExpression? TranslateElementAtOrDefault(
        ShapedQueryExpression source,
        Expression index,
        bool returnDefault)
    {
        if (!returnDefault)
        {
            switch (source.QueryExpression)
            {
                // Index on parameter using a column
                // Translate via JSON_VALUE() instead of via a VALUES subquery
                case SelectExpression
                {
                    Tables: [ValuesExpression { ValuesParameter: { } valuesParameter }],
                    Predicate: null,
                    GroupBy: [],
                    Having: null,
                    IsDistinct: false,
#pragma warning disable EF1001
                    Orderings: [{ Expression: ColumnExpression { Name: ValuesOrderingColumnName }, IsAscending: true }],
#pragma warning restore EF1001
                    Limit: null,
                    Offset: null
                } selectExpression
                    when TranslateExpression(index) is { } translatedIndex
                    && _sqlServerSingletonOptions.SupportsJsonFunctions
                    && TryTranslate(selectExpression, valuesParameter, path: null, translatedIndex, out var result):
                    return result;

                // Index on JSON array
                case SelectExpression
                {
                    Tables: [SqlServerOpenJsonExpression openJson],
                    Predicate: null,
                    GroupBy: [],
                    Having: null,
                    IsDistinct: false,
                    Limit: null,
                    Offset: null,
                    // We can only apply the indexing if the JSON array is ordered by its natural ordered, i.e. by the "key" column that
                    // we created in TranslateCollection. For example, if another ordering has been applied (e.g. by the JSON elements
                    // themselves), we can no longer simply index into the original array.
                    Orderings:
                        [
                        {
                            Expression: SqlUnaryExpression
                            {
                                OperatorType: ExpressionType.Convert,
                                Operand: ColumnExpression { Name: "key", TableAlias: var orderingTableAlias }
                            }
                        }
                        ]
                } selectExpression
                    when orderingTableAlias == openJson.Alias
                    && TranslateExpression(index) is { } translatedIndex
                    && TryTranslate(selectExpression, openJson.Json, openJson.Path, translatedIndex, out var result):
                    return result;
            }
        }

        return base.TranslateElementAtOrDefault(source, index, returnDefault);

        bool TryTranslate(
            SelectExpression selectExpression,
            SqlExpression jsonColumn,
            IReadOnlyList<PathSegment>? path,
            SqlExpression translatedIndex,
            [NotNullWhen(true)] out ShapedQueryExpression? result)
        {
            // Extract the column projected out of the source, and simplify the subquery to a simple JsonScalarExpression
            if (!TryGetProjection(source, selectExpression, out var projection))
            {
                result = null;
                return false;
            }

            // OPENJSON's value column is an nvarchar(max); if this is a collection column whose type mapping is know, the projection
            // contains a CAST node which we unwrap
            var projectionColumn = projection switch
            {
                ColumnExpression c => c,
                SqlUnaryExpression { OperatorType: ExpressionType.Convert, Operand: ColumnExpression c } => c,
                _ => null
            };

            if (projectionColumn is null)
            {
                result = null;
                return false;
            }

            // If the inner expression happens to itself be a JsonScalarExpression, simply append the paths to avoid creating
            // JSON_VALUE within JSON_VALUE.
            var (json, newPath) = jsonColumn is JsonScalarExpression innerJsonScalarExpression
                ? (innerJsonScalarExpression.Json, new List<PathSegment>(innerJsonScalarExpression.Path))
                : (jsonColumn, []);

            if (path is not null)
            {
                newPath.AddRange(path);
            }

            newPath.Add(new PathSegment(translatedIndex));

            var translation = new JsonScalarExpression(
                json,
                newPath,
                projection.Type,
                projection.TypeMapping,
                projectionColumn.IsNullable);

#pragma warning disable EF1001
            result = source.UpdateQueryExpression(new SelectExpression(translation, _queryCompilationContext.SqlAliasManager));
#pragma warning restore EF1001
            return true;
        }
    }

    private ShapedQueryExpression TranslateWithApproximate(ShapedQueryExpression source)
    {
        var selectExpression = (SelectExpression)source.QueryExpression;

        switch (selectExpression)
        {
            // WithApproximate() after Skip().Take() — not yet supported; SQL Server will add native OFFSET+FETCH
            // WITH APPROXIMATE support in the future.
            case { Limit: not null, Offset: not null }:
                throw new InvalidOperationException(SqlServerStrings.WithApproximateNotSupportedWithSkipAndTake);

            // Already wrapped — calling WithApproximate() twice is a no-op.
            case { Limit: WithApproximateExpression }:
                return source;

            // Normal case: WithApproximate() after Take() — wrap the Limit with WithApproximateExpression
            case { Limit: { } limit }:
#pragma warning disable EF1001 // Internal EF Core API usage.
                selectExpression.SetLimit(new WithApproximateExpression(limit));
#pragma warning restore EF1001 // Internal EF Core API usage.
                return source;

            // WithApproximate() without Take()
            default:
                throw new InvalidOperationException(SqlServerStrings.WithApproximateRequiresTake);
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override bool IsNaturallyOrdered(SelectExpression selectExpression)
        => selectExpression is
        {
            Tables: [SqlServerOpenJsonExpression openJsonExpression, ..],
            Orderings:
                [
                {
                    Expression: SqlUnaryExpression
                    {
                        OperatorType: ExpressionType.Convert,
                        Operand: ColumnExpression { Name: "key", TableAlias: var orderingTableAlias }
                    },
                    IsAscending: true
                }
                ]
        }
            && orderingTableAlias == openJsonExpression.Alias;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override bool IsValidSelectExpressionForExecuteDelete(SelectExpression selectExpression)
        => selectExpression.Offset == null
            && selectExpression.GroupBy.Count == 0
            && selectExpression.Having == null
            && selectExpression.Orderings.Count == 0;

    #region ExecuteUpdate

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override bool IsValidSelectExpressionForExecuteUpdate(
        SelectExpression selectExpression,
        TableExpressionBase targetTable,
        [NotNullWhen(true)] out TableExpression? tableExpression)
    {
        if (selectExpression is
            {
                Offset: null,
                IsDistinct: false,
                GroupBy: [],
                Having: null,
                Orderings: []
            })
        {
            if (selectExpression.Tables.Count > 1 && targetTable is JoinExpressionBase joinExpressionBase)
            {
                targetTable = joinExpressionBase.Table;
            }

            if (targetTable is TableExpression te)
            {
                tableExpression = te;
                return true;
            }
        }

        tableExpression = null;
        return false;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
#pragma warning disable EF1001 // Internal EF Core API usage.
    protected override IReadOnlyList<ColumnValueSetter> TranslateSetters(
        ShapedQueryExpression source,
        IReadOnlyList<ExecuteUpdateSetter> setters,
        out TableExpressionBase targetTable)
    {
        // SQL Server 2025 introduced the modify method (https://learn.microsoft.com/sql/t-sql/data-types/json-data-type#modify-method),
        // which works only with the JSON data type introduced in that same version.
        // As of now, modify is only usable if a single property is being modified in the JSON document - it's impossible to modify multiple properties.
        // To work around this limitation, we do a first translation pass which may generate multiple modify invocations on the same JSON column (and
        // which would fail if sent to SQL Server); we then detect this case, populate _columnsWithMultipleSetters with the problematic columns, and then
        // retranslate, using the less efficient JSON_MODIFY() instead for those columns.
        _columnsWithMultipleSetters = [];

        // modify() also fails on a NULL value, so it can only be used on a nullable column when the query's filter already rules out NULL
        // for it (e.g. Where(b => b.OptionalComplex != null)).
        _columnsFilteredNotNull = [];
        if (source.QueryExpression is SelectExpression { Predicate: { } predicate })
        {
            CollectColumnsFilteredNotNull(predicate, _columnsFilteredNotNull);
        }

        var translatedSetters = base.TranslateSetters(source, setters, out targetTable);

        _columnsWithMultipleSetters = [with(translatedSetters.GroupBy(s => s.Column).Where(g => g.Count() > 1).Select(g => g.Key))];
        if (_columnsWithMultipleSetters.Count > 0)
        {
            translatedSetters = base.TranslateSetters(source, setters, out targetTable);
        }

        return translatedSetters;

        static void CollectColumnsFilteredNotNull(SqlExpression predicate, HashSet<ColumnExpression> columns)
        {
            switch (predicate)
            {
                case SqlBinaryExpression { OperatorType: ExpressionType.AndAlso } andAlso:
                    CollectColumnsFilteredNotNull(andAlso.Left, columns);
                    CollectColumnsFilteredNotNull(andAlso.Right, columns);
                    break;

                // A non-NULL JSON value (at any path) implies that the JSON column itself isn't NULL.
                case SqlBinaryExpression { OperatorType: ExpressionType.NotEqual, Left: var left, Right: SqlConstantExpression { Value: null } }
                    when GetColumn(left) is { } column:
                    columns.Add(column);
                    break;

                case SqlBinaryExpression { OperatorType: ExpressionType.NotEqual, Left: SqlConstantExpression { Value: null }, Right: var right }
                    when GetColumn(right) is { } column:
                    columns.Add(column);
                    break;

                case SqlUnaryExpression { OperatorType: ExpressionType.NotEqual, Operand: var operand }
                    when GetColumn(operand) is { } column:
                    columns.Add(column);
                    break;
            }

            static ColumnExpression? GetColumn(SqlExpression expression)
                => expression switch
                {
                    ColumnExpression column => column,
                    JsonScalarExpression { Json: ColumnExpression column } => column,
                    _ => null
                };
        }
    }
#pragma warning restore EF1001 // Internal EF Core API usage.

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override bool TrySerializeScalarToJson(
        JsonScalarExpression target,
        SqlExpression value,
        [NotNullWhen(true)] out SqlExpression? jsonValue)
    {
#pragma warning disable EF9002 // TrySerializeScalarToJson is experimental
        // The base implementation handles the types natively supported in JSON (int, string, bool), as well
        // as constants/parameters.
        if (base.TrySerializeScalarToJson(target, value, out jsonValue))
        {
            return true;
        }
#pragma warning restore EF9002

#pragma warning disable EF1001 // Internal EF Core API usage.
        if (!HaveCompatibleJsonRepresentations(target.TypeMapping!, value))
        {
            return false;
        }
#pragma warning restore EF1001

        // geometry/geography are "user-defined types" and therefore not supported by JSON_OBJECT(), which we
        // use below for serializing arbitrary relational expressions to JSON. Special-case them and serialize
        // as WKT.
        if (value.TypeMapping?.StoreType is "geometry" or "geography")
        {
            jsonValue = _sqlExpressionFactory.Function(
                instance: value,
                "STAsText",
                arguments: [],
                nullable: true,
                instancePropagatesNullability: true,
                argumentsPropagateNullability: [],
                typeof(string),
                _typeMappingSource.FindMapping("nvarchar(max)"));
            return true;
        }

        // We have some arbitrary relational expression that isn't an int/string/bool; it needs to be converted
        // to JSON. Do this by generating JSON_VALUE(JSON_OBJECT('v': foo), '$.v') (supported since SQL Server 2022)
        if (_sqlServerSingletonOptions.SupportsJsonObjectArray)
        {
            jsonValue = new JsonScalarExpression(
                new SqlServerJsonObjectExpression(
                    propertyNames: ["v"],
                    propertyValues: [value],
                    SqlServerStructuralJsonTypeMapping.NvarcharMaxDefault),
                [new PathSegment("v")],
                typeof(string),
                _typeMappingSource.FindMapping("nvarchar(max)"),
                nullable: value is not ColumnExpression column || column.IsNullable);
            return true;
        }

        throw new InvalidOperationException(SqlServerStrings.ExecuteUpdateCannotSetJsonPropertyOnOldSqlServer);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override SqlExpression? GenerateJsonPartialUpdateSetter(
        Expression target,
        SqlExpression value,
        ref SqlExpression? existingSetterValue)
    {
        var (jsonColumn, path, isJsonScalar) = target switch
        {
            JsonScalarExpression { TypeMapping.ElementTypeMapping: null } j => ((ColumnExpression)j.Json, j.Path, true),
            JsonScalarExpression { TypeMapping.ElementTypeMapping: not null } j => ((ColumnExpression)j.Json, j.Path, false),
            JsonQueryExpression j => (j.JsonColumn, j.Path, false),

            _ => throw new UnreachableException("Unexpected target expression for JSON partial update setter."),
        };

        // SQL Server 2025 introduced the modify method (https://learn.microsoft.com/sql/t-sql/data-types/json-data-type#modify-method),
        // which works only with the JSON data type introduced in that same version.
        // As of now, modify is only usable if a single property is being modified in the JSON document - it's impossible to modify multiple properties.
        // To work around this limitation, we do a first translation pass which may generate multiple modify invocations on the same JSON column (and
        // which would fail if sent to SQL Server); we then detect this case in TranslateExecuteUpdate, populate _columnsWithMultipleSetters with the
        // problematic columns, and then retranslate, using the less efficient JSON_MODIFY() instead for those columns.
        // modify also fails on a NULL value, so nullable columns (e.g. optional complex properties) use JSON_MODIFY(), which returns NULL,
        // unless the query's filter already rules out NULL for the column.
        if (jsonColumn.TypeMapping!.StoreType.Equals("json", StringComparison.OrdinalIgnoreCase)
            && (!jsonColumn.IsNullable || _columnsFilteredNotNull?.Any(c => c.TableAlias == jsonColumn.TableAlias && c.Name == jsonColumn.Name) == true)
            && (_columnsWithMultipleSetters is null || !_columnsWithMultipleSetters.Contains(jsonColumn)))
        {
            // UPDATE ... SET [x].modify('$.a.b', 'foo')

            // Note that the actual SQL generated contains only the modify function: UPDATE ... SET [x].modify(...), but UpdateExpression's
            // ColumnValueSetter requires both column and value. The column will be ignored in SQL generation,
            // and only the function call will be rendered.
            var setterValue = _sqlExpressionFactory.Function(
                existingSetterValue ?? jsonColumn,
                "modify",
                [
                    // Hack: Rendering of JSONPATH strings happens in value generation. We can have a special expression for modify to hold the
                    // IReadOnlyList<PathSegment> (just like Json{Scalar,Query}Expression), but instead we do the slight hack of packaging it
                    // as a constant argument; it will be unpacked and handled in SQL generation.
                    _sqlExpressionFactory.Constant(path, RelationalTypeMapping.NullMapping),
                    value
                ],
                nullable: true,
                instancePropagatesNullability: true,
                argumentsPropagateNullability: [true, true],
                typeof(void),
                RelationalTypeMapping.NullMapping);

            return setterValue;
        }

        Check.DebugAssert(existingSetterValue is null or SqlFunctionExpression { Name: "JSON_MODIFY" });

        var jsonModify = _sqlExpressionFactory.Function(
            "JSON_MODIFY",
            arguments:
            [
                existingSetterValue ?? jsonColumn,
                // Hack: Rendering of JSONPATH strings happens in value generation. We can have a special expression for modify to hold the
                // IReadOnlyList<PathSegment> (just like Json{Scalar,Query}Expression), but instead we do the slight hack of packaging it
                // as a constant argument; it will be unpacked and handled in SQL generation.
                _sqlExpressionFactory.Constant(path, RelationalTypeMapping.NullMapping),
                // JSON_MODIFY by default assumes nvarchar(max) is text and escapes it.
                // In order to set a JSON fragment (for nested JSON objects, primitive collections), we need to wrap the JSON text with
                // JSON_QUERY(), which makes JSON_MODIFY understand that it's JSON content and prevents escaping.
                // If the value expression happens to be JsonScalarExpression (i.e. another JSON property), we don't need to do this.
                isJsonScalar || value is JsonScalarExpression
                    ? value
                    : _sqlExpressionFactory.Function(
                        "JSON_QUERY", [value], nullable: true, argumentsPropagateNullability: [true], typeof(string), value.TypeMapping)
            ],
            nullable: true,
            argumentsPropagateNullability: [true, true, true],
            typeof(string),
            jsonColumn.TypeMapping);

        if (existingSetterValue is null)
        {
            return jsonModify;
        }

        existingSetterValue = jsonModify;
        return null;
    }

    #endregion ExecuteUpdate

    private bool TryGetProjection(
        ShapedQueryExpression shapedQueryExpression,
        SelectExpression selectExpression,
        [NotNullWhen(true)] out SqlExpression? projection)
    {
        var shaperExpression = shapedQueryExpression.ShaperExpression;
        // No need to check ConvertChecked since this is convert node which we may have added during projection
        if (shaperExpression is UnaryExpression { NodeType: ExpressionType.Convert } unaryExpression
            && unaryExpression.Operand.Type.IsNullableType()
            && unaryExpression.Operand.Type.UnwrapNullableType() == unaryExpression.Type)
        {
            shaperExpression = unaryExpression.Operand;
        }

        if (shaperExpression is ProjectionBindingExpression projectionBindingExpression
            && selectExpression.GetProjection(projectionBindingExpression) is SqlExpression sqlExpression)
        {
            projection = sqlExpression;
            return true;
        }

        projection = null;
        return false;
    }

    private sealed class TemporalAnnotationApplyingExpressionVisitor(Func<TableExpression, TableExpressionBase> annotationApplyingFunc)
        : ExpressionVisitor
    {
        [return: NotNullIfNotNull(nameof(node))]
        public override Expression? Visit(Expression? node)
            => node is TableExpression tableExpression
                ? annotationApplyingFunc(tableExpression)
                : base.Visit(node);
    }
}
