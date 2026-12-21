// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Query;

/// <summary>
///     <para>
///         The primary data structure representing the state/components used during query compilation.
///     </para>
///     <para>
///         This type is typically used by database providers (and other extensions). It is generally
///         not used in application code.
///     </para>
/// </summary>
/// <remarks>
///     See <see href="https://aka.ms/efcore-docs-providers">Implementation of database providers and extensions</see>
///     and <see href="https://aka.ms/efcore-docs-how-query-works">How EF Core queries work</see> for more information and examples.
/// </remarks>
public class QueryCompilationContext
{
    /// <summary>
    ///     <para>
    ///         ParameterExpression representing <see cref="QueryContext" /> parameter in query expression.
    ///     </para>
    ///     <para>
    ///         This property is typically used by database providers (and other extensions). It is generally
    ///         not used in application code.
    ///     </para>
    /// </summary>
    public static readonly ParameterExpression QueryContextParameter = Expression.Parameter(typeof(QueryContext), "queryContext");

    /// <summary>
    ///     <para>
    ///         Expression representing a not translated expression in query tree during translation phase.
    ///     </para>
    ///     <para>
    ///         This property is typically used by database providers (and other extensions). It is generally
    ///         not used in application code.
    ///     </para>
    /// </summary>
    public static readonly Expression NotTranslatedExpression = new NotTranslatedExpressionType();

    private readonly IQueryTranslationPreprocessorFactory _queryTranslationPreprocessorFactory;
    private readonly IQueryableMethodTranslatingExpressionVisitorFactory _queryableMethodTranslatingExpressionVisitorFactory;
    private readonly IQueryTranslationPostprocessorFactory _queryTranslationPostprocessorFactory;
    private readonly IShapedQueryCompilingExpressionVisitorFactory _shapedQueryCompilingExpressionVisitorFactory;

    private readonly ExpressionPrinter _expressionPrinter = new();
    private readonly RuntimeParameterConstantLifter _runtimeParameterConstantLifter;

    // The value extractor of each runtime parameter, and the one it was registered with (before its constants are lifted for
    // precompiled queries) if it can be reused
    private Dictionary<string, (LambdaExpression ValueExtractor, LambdaExpression? ReusableValueExtractor)>? _runtimeParameters;

    // The names of the query's own parameters (e.g. captured variables), which runtime parameters must not take, since they're
    // added to the same parameter dictionary when the query is executed; null until the query being compiled is known
    private HashSet<string>? _queryParameterNames;

    /// <summary>
    ///     Creates a new instance of the <see cref="QueryCompilationContext" /> class.
    /// </summary>
    /// <param name="dependencies">Parameter object containing dependencies for this class.</param>
    /// <param name="async">A bool value indicating whether it is for async query.</param>
    public QueryCompilationContext(QueryCompilationContextDependencies dependencies, bool async)
        : this(dependencies, async, precompiling: false)
    {
    }

    /// <summary>
    ///     Creates a new instance of the <see cref="QueryCompilationContext" /> class.
    /// </summary>
    /// <param name="dependencies">Parameter object containing dependencies for this class.</param>
    /// <param name="async">A bool value indicating whether it is for async query.</param>
    /// <param name="precompiling">Indicates whether the query is being precompiled.</param>
    [Experimental(EFDiagnostics.PrecompiledQueryExperimental)]
    public QueryCompilationContext(QueryCompilationContextDependencies dependencies, bool async, bool precompiling)
    {
        Dependencies = dependencies;
        IsAsync = async;
        QueryTrackingBehavior = dependencies.QueryTrackingBehavior;
        IsBuffering = ExecutionStrategy.Current?.RetriesOnFailure ?? dependencies.IsRetryingExecutionStrategy;
        IsPrecompiling = precompiling;
        Model = dependencies.Model;
        ContextOptions = dependencies.ContextOptions;
        ContextType = dependencies.ContextType;
        Logger = dependencies.Logger;

        _queryTranslationPreprocessorFactory = dependencies.QueryTranslationPreprocessorFactory;
        _queryableMethodTranslatingExpressionVisitorFactory = dependencies.QueryableMethodTranslatingExpressionVisitorFactory;
        _queryTranslationPostprocessorFactory = dependencies.QueryTranslationPostprocessorFactory;
        _shapedQueryCompilingExpressionVisitorFactory = dependencies.ShapedQueryCompilingExpressionVisitorFactory;
        _runtimeParameterConstantLifter = new RuntimeParameterConstantLifter(dependencies.LiftableConstantFactory);
    }

    /// <summary>
    ///     Dependencies for this service.
    /// </summary>
    protected virtual QueryCompilationContextDependencies Dependencies { get; }

    /// <summary>
    ///     A value indicating whether it is async query.
    /// </summary>
    public virtual bool IsAsync { get; }

    /// <summary>
    ///     The model to use during query compilation.
    /// </summary>
    public virtual IModel Model { get; }

    /// <summary>
    ///     The ContextOptions to use during query compilation.
    /// </summary>
    public virtual IDbContextOptions ContextOptions { get; }

    /// <summary>
    ///     A value indicating <see cref="EntityFrameworkCore.QueryTrackingBehavior" /> of the query.
    /// </summary>
    public virtual QueryTrackingBehavior QueryTrackingBehavior { get; internal set; }

    /// <summary>
    ///     A value indicating whether the underlying server query needs to pre-buffer all data.
    /// </summary>
    public virtual bool IsBuffering { get; }

    /// <summary>
    ///     Indicates whether the query is being precompiled.
    /// </summary>
    public virtual bool IsPrecompiling { get; }

    /// <summary>
    ///     A value indicating whether query filters are ignored in this query.
    /// </summary>
    public virtual bool IgnoreQueryFilters { get; internal set; }

    /// <summary>
    ///     A collection of ignored query filters.
    /// </summary>
    public virtual HashSet<string>? IgnoredQueryFilters { get; internal set; }

    /// <summary>
    ///     A value indicating whether eager loaded navigations are ignored in this query.
    /// </summary>
    public virtual bool IgnoreAutoIncludes { get; internal set; }

    /// <summary>
    ///     The set of tags applied to this query.
    /// </summary>
    public virtual ISet<string> Tags { get; } = new HashSet<string>();

    /// <summary>
    ///     The query logger to use during query compilation.
    /// </summary>
    public virtual IDiagnosticsLogger<DbLoggerCategory.Query> Logger { get; }

    /// <summary>
    ///     The CLR type of derived DbContext to use during query compilation.
    /// </summary>
    public virtual Type ContextType { get; }

    /// <summary>
    ///     Adds a tag to <see cref="Tags" />.
    /// </summary>
    /// <param name="tag">The tag to add.</param>
    public virtual void AddTag(string tag)
        => Tags.Add(tag);

    /// <summary>
    ///     A value indicating whether the provider supports precompiled query. Default value is <see langword="false" />. Providers that do
    ///     support this feature should opt-in by setting this value to <see langword="true" />.
    /// </summary>
    [Experimental(EFDiagnostics.PrecompiledQueryExperimental)]
    public virtual bool SupportsPrecompiledQuery
        => false;

    /// <summary>
    ///     Creates the query executor func which gives results for this query.
    /// </summary>
    /// <typeparam name="TResult">The result type of this query.</typeparam>
    /// <param name="query">The query to generate executor for.</param>
    /// <returns>Returns <see cref="Func{QueryContext, TResult}" /> which can be invoked to get results of this query.</returns>
    public virtual Func<QueryContext, TResult> CreateQueryExecutor<TResult>(Expression query)
    {
        var queryExecutorExpression = CreateQueryExecutorExpression<TResult>(query);

        // The materializer expression tree has liftable constant nodes, pointing to various constants that should be the same instances
        // across invocations of the query.
        // In normal mode, these nodes should simply be evaluated, and a ConstantExpression to those instances embedded directly in the
        // tree (for precompiled queries we generate C# code for resolving those instances instead).
        var queryExecutorAfterLiftingExpression =
            (Expression<Func<QueryContext, TResult>>)Dependencies.LiftableConstantProcessor.InlineConstants(
                queryExecutorExpression, SupportsPrecompiledQuery);

        try
        {
            return queryExecutorAfterLiftingExpression.Compile();
        }
        finally
        {
            Logger.QueryExecutionPlanned(Dependencies.Context, _expressionPrinter, queryExecutorExpression);
        }
    }

    /// <summary>
    ///     Creates the query executor func which gives results for this query.
    /// </summary>
    /// <typeparam name="TResult">The result type of this query.</typeparam>
    /// <param name="query">The query to generate executor for.</param>
    /// <returns>Returns <see cref="Func{QueryContext, TResult}" /> which can be invoked to get results of this query.</returns>
    [Experimental(EFDiagnostics.PrecompiledQueryExperimental)]
    public virtual Expression<Func<QueryContext, TResult>> CreateQueryExecutorExpression<TResult>(Expression query)
    {
        var queryAndEventData = Logger.QueryCompilationStarting(Dependencies.Context, _expressionPrinter, query);
        var interceptedQuery = queryAndEventData.Query;

        // Runtime parameters registered before the query is known (e.g. by a provider before calling this method) can't avoid the
        // names of its parameters (see InsertRuntimeParameters)
        HashSet<string>? earlyRuntimeParameterNames = _runtimeParameters is null ? null : [.. _runtimeParameters.Keys];
        _queryParameterNames = [];
        new QueryParameterNameCollectingExpressionVisitor(_queryParameterNames).Visit(interceptedQuery);

        var preprocessedQuery = _queryTranslationPreprocessorFactory.Create(this).Process(interceptedQuery);
        var translatedQuery = _queryableMethodTranslatingExpressionVisitorFactory.Create(this).Translate(preprocessedQuery);
        var postprocessedQuery = _queryTranslationPostprocessorFactory.Create(this).Process(translatedQuery);

        var compiledQuery = _shapedQueryCompilingExpressionVisitorFactory.Create(this).Visit(postprocessedQuery);

        // If any additional parameters were added during the compilation phase (e.g. entity equality ID expression),
        // wrap the query with code adding those parameters to the query context
        var compiledQueryWithRuntimeParameters = InsertRuntimeParameters(compiledQuery, earlyRuntimeParameterNames);

        return Expression.Lambda<Func<QueryContext, TResult>>(
            compiledQueryWithRuntimeParameters,
            QueryContextParameter);
    }

    /// <summary>
    ///     Registers a runtime parameter that is being added at some point during the compilation phase.
    ///     A lambda must be provided, which will extract the parameter's value from the QueryContext every time
    ///     the query is executed.
    /// </summary>
    /// <param name="name">The name of the runtime parameter.</param>
    /// <param name="valueExtractor">A lambda which extracts the parameter's value from the QueryContext.</param>
    /// <returns>A <see cref="QueryParameterExpression" /> referencing the registered runtime parameter.</returns>
    /// <remarks>
    ///     <para>
    ///         If a runtime parameter with the same name and an equal value extractor has already been registered, it may be reused.
    ///         Value extractors are compared by their structure, and their constants by value, so an equal value extractor must
    ///         extract the same value (e.g. it mustn't depend on the identity of a constant, or on how many times it's evaluated).
    ///     </para>
    ///     <para>
    ///         Otherwise, if a runtime parameter with the same name has already been registered, or a parameter of the query has the
    ///         same name, the runtime parameter is registered under a unique name instead; use the name of the returned
    ///         <see cref="QueryParameterExpression" />.
    ///     </para>
    ///     <para>
    ///         The names of the query's parameters are only known once <see cref="CreateQueryExecutorExpression{TResult}" /> has
    ///         been called. A runtime parameter registered before that can get the name of one of the query's parameters, in which
    ///         case executing the query fails, since a parameter with that name already exists.
    ///     </para>
    /// </remarks>
    public virtual QueryParameterExpression RegisterRuntimeParameter(string name, LambdaExpression valueExtractor)
    {
        if (valueExtractor.Parameters.Count != 1
            || valueExtractor.Parameters[0] != QueryContextParameter)
        {
            throw new ArgumentException(CoreStrings.RuntimeParameterMissingParameter, nameof(valueExtractor));
        }

        // The type of the runtime parameter is that of the value extractor's body, whatever the type of the lambda passed in
        valueExtractor = Expression.Lambda(valueExtractor.Body, valueExtractor.Parameters);
        var reusableValueExtractor = ReusableValueExtractorChecker.IsReusable(valueExtractor.Body) ? valueExtractor : null;

        var runtimeParameters = _runtimeParameters ??= [];

        // A registered name is only returned for an equal value extractor, which is reused
        var uniqueName = Uniquify();
        if (runtimeParameters.TryGetValue(uniqueName, out var existing))
        {
            return new QueryParameterExpression(uniqueName, existing.ValueExtractor.ReturnType);
        }

        if (SupportsPrecompiledQuery)
        {
            valueExtractor = Expression.Lambda(
                _runtimeParameterConstantLifter.Visit(valueExtractor.Body), valueExtractor.Parameters);
        }

        runtimeParameters.Add(uniqueName, (valueExtractor, reusableValueExtractor));
        return new QueryParameterExpression(uniqueName, valueExtractor.ReturnType);

        // Returns the name of the runtime parameter to reuse, or else the first name that's neither registered nor a parameter of
        // the query.
        //
        // A different value can be extracted under the same name (e.g. a captured variable serialized to JSON for two complex
        // properties with different JSON property names), so never replace a runtime parameter, nor take the name of one of the
        // query's parameters. An equal value extractor (e.g. for the same captured variable compared twice) reuses the runtime
        // parameter if both can be compared reliably; value extractors are compared before their constants are lifted for
        // precompiled queries, since lifted constants are only equal by reference.
        string Uniquify()
        {
            var candidate = name;
            for (var uniquifier = 1;; candidate = name + uniquifier++)
            {
                if (runtimeParameters.TryGetValue(candidate, out var registered))
                {
                    if (reusableValueExtractor != null
                        && registered.ReusableValueExtractor != null
                        && ExpressionEqualityComparer.Instance.Equals(registered.ReusableValueExtractor, reusableValueExtractor))
                    {
                        return candidate;
                    }
                }
                else if (_queryParameterNames?.Contains(candidate) != true)
                {
                    return candidate;
                }
            }
        }
    }

    // A runtime parameter can have the name of a value already in the parameter dictionary, when no part of the query refers to
    // that value anymore (e.g. a captured variable in a comparison that was removed while parameters were extracted, or an
    // argument of a compiled query that isn't used), so assign it rather than add it. Runtime parameters never take the names of
    // values the query refers to, unless they were registered before the query was known; those are added, so that taking such
    // a name fails on the duplicate key rather than replacing the value.
    private Expression InsertRuntimeParameters(Expression query, IReadOnlySet<string>? earlyRuntimeParameterNames)
        => _runtimeParameters == null
            ? query
            : Expression.Block(
                _runtimeParameters
                    .Select(Expression (kv) =>
                    {
                        var parameters = Expression.Property(QueryContextParameter, QueryContextParametersProperty);
                        var key = Expression.Constant(kv.Key);
                        var value = Expression.Convert(kv.Value.ValueExtractor.Body, typeof(object));

                        return earlyRuntimeParameterNames?.Contains(kv.Key) == true
                            ? Expression.Call(parameters, ParameterDictionaryAddMethod, key, value)
                            : Expression.Assign(Expression.MakeIndex(parameters, ParameterDictionaryIndexer, [key]), value);
                    })
                    .Append(query));

    private static readonly PropertyInfo QueryContextParametersProperty
        = typeof(QueryContext).GetProperty(nameof(QueryContext.Parameters))!;

    private static readonly MethodInfo ParameterDictionaryAddMethod
        = typeof(Dictionary<string, object?>).GetMethod(nameof(Dictionary<,>.Add))!;

    private static readonly PropertyInfo ParameterDictionaryIndexer
        = typeof(Dictionary<string, object?>).GetProperty("Item", [typeof(string)])!;

    [DebuggerDisplay("{Microsoft.EntityFrameworkCore.Query.ExpressionPrinter.Print(this), nq}")]
    private sealed class NotTranslatedExpressionType : Expression, IPrintableExpression
    {
        public override Type Type
            => typeof(object);

        public override ExpressionType NodeType
            => ExpressionType.Extension;

        void IPrintableExpression.Print(ExpressionPrinter expressionPrinter)
            => expressionPrinter.Append("!!! NotTranslated !!!");
    }

    // Whether an equal value extractor (see ExpressionEqualityComparer) extracts the same value, so that it can be reused
    private sealed class ReusableValueExtractorChecker : ExpressionVisitor
    {
        private bool _reusable = true;

        public static bool IsReusable(Expression valueExtractorBody)
        {
            var checker = new ReusableValueExtractorChecker();
            checker.Visit(valueExtractorBody);
            return checker._reusable;
        }

        public override Expression? Visit(Expression? node)
        {
            // Runs before ExpressionEqualityComparer is called: if a single node can't be compared reliably, the value extractor
            // isn't reusable, so it gets a new runtime parameter without being compared, and the rest of the tree isn't visited.
            // Nodes accepted here are left to ExpressionEqualityComparer, which decides whether two value extractors are equal.
            _reusable &= node switch
            {
                // ExpressionEqualityComparer compares constants with Equals or structurally, which can ignore what
                // the value extractor observes (e.g. 0.0 and -0.0, the offset of a DateTimeOffset, or the type of a sequence).
                //
                // These are only equal if they're the same:
                // - null and metadata of the model (compared by reference, unlike e.g. relational columns, which are compared by name)
                // - strings, chains of complex properties, and value types whose equal values are indistinguishable (bool,
                //   char, integers and enums), unless they're boxed (e.g. a string typed as object can equal a char array)
                ConstantExpression { Value: null or IReadOnlyPropertyBase or IReadOnlyTypeBase } => true,
                ConstantExpression { Value: { } value, Type: var type } => type.UnwrapNullableType() == value.GetType()
                    && (value is string or List<IComplexProperty> or bool or char or Enum || type.IsInteger()),

                // ExpressionEqualityComparer throws for these, and compares extension nodes with their own Equals
                DebugInfoExpression or DynamicExpression or { NodeType: ExpressionType.Extension } => false,

                // Compare with ExpressionEqualityComparer instead
                _ => true
            };

            return _reusable ? base.Visit(node) : node;
        }
    }

    private sealed class QueryParameterNameCollectingExpressionVisitor(HashSet<string> parameterNames) : ExpressionVisitor
    {
        protected override Expression VisitExtension(Expression node)
        {
            if (node is QueryParameterExpression queryParameter)
            {
                parameterNames.Add(queryParameter.Name);
                return queryParameter;
            }

            return base.VisitExtension(node);
        }
    }

    private sealed class RuntimeParameterConstantLifter(ILiftableConstantFactory liftableConstantFactory) : ExpressionVisitor
    {
        private static readonly MethodInfo ComplexPropertyListElementAddMethod =
            typeof(List<IComplexProperty>).GetMethod(nameof(List<>.Add))!;

        protected override Expression VisitConstant(ConstantExpression node)
        {
            switch (node.Value)
            {
                case IProperty property:
                {
                    return liftableConstantFactory.CreateLiftableConstant(
                        node.Value,
                        LiftableConstantExpressionHelpers.BuildMemberAccessLambdaForProperty(property),
                        property.Name + "Property",
                        typeof(IProperty));
                }

                case List<IComplexProperty> complexPropertyChain:
                {
                    var elementInitExpressions = new ElementInit[complexPropertyChain.Count];
                    var prm = Expression.Parameter(typeof(MaterializerLiftableConstantContext));

                    for (var i = 0; i < complexPropertyChain.Count; i++)
                    {
                        var complexType = complexPropertyChain[i].ComplexType;
                        var complexTypeExpression =
                            LiftableConstantExpressionHelpers.BuildMemberAccessForEntityOrComplexType(complexType, prm);
                        elementInitExpressions[i] = Expression.ElementInit(
                            ComplexPropertyListElementAddMethod,
                            Expression.Property(complexTypeExpression, nameof(IComplexType.ComplexProperty)));
                    }

                    return liftableConstantFactory.CreateLiftableConstant(
                        node.Value,
                        Expression.Lambda<Func<MaterializerLiftableConstantContext, object>>(
                            Expression.ListInit(Expression.New(typeof(List<IComplexProperty>)), elementInitExpressions),
                            prm),
                        "ComplexPropertyChain",
                        node.Type);
                }

                default:
                    return base.VisitConstant(node);
            }
        }
    }
}
