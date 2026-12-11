// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;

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

    private Dictionary<string, (LambdaExpression ValueExtractor, LambdaExpression OriginalValueExtractor)>? _runtimeParameters;
    // The query being compiled, after interceptors (see QueryParameterNames)
    private Expression? _query;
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
        _query = interceptedQuery;

        var preprocessedQuery = _queryTranslationPreprocessorFactory.Create(this).Process(interceptedQuery);
        var translatedQuery = _queryableMethodTranslatingExpressionVisitorFactory.Create(this).Translate(preprocessedQuery);
        var postprocessedQuery = _queryTranslationPostprocessorFactory.Create(this).Process(translatedQuery);

        var compiledQuery = _shapedQueryCompilingExpressionVisitorFactory.Create(this).Visit(postprocessedQuery);

        // If any additional parameters were added during the compilation phase (e.g. entity equality ID expression),
        // wrap the query with code adding those parameters to the query context
        var compiledQueryWithRuntimeParameters = InsertRuntimeParameters(compiledQuery);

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
    ///     If a runtime parameter with the same name and an equal value extractor has already been registered, it is reused.
    ///     If one with the same name but a different value extractor has been registered, or a parameter of the query has
    ///     the same name, the new runtime parameter is registered under a unique name instead; use the name of the returned
    ///     <see cref="QueryParameterExpression" />.
    /// </remarks>
    public virtual QueryParameterExpression RegisterRuntimeParameter(string name, LambdaExpression valueExtractor)
    {
        if (valueExtractor.Parameters.Count != 1
            || valueExtractor.Parameters[0] != QueryContextParameter)
        {
            throw new ArgumentException(CoreStrings.RuntimeParameterMissingParameter, nameof(valueExtractor));
        }

        _runtimeParameters ??= [];

        // The same runtime parameter can be registered more than once, e.g. when the same captured variable is compared more
        // than once in a query; reuse it if its value extractor is the same. Otherwise, a different value is extracted under
        // the same name (e.g. a captured variable serialized to JSON for two complex properties with different JSON property
        // names), so give the new runtime parameter a unique name instead of replacing the existing one.
        // Value extractors are compared before their constants are lifted for precompiled queries, since lifted constants
        // are only equal by reference.
        var uniqueName = name;
        for (var uniquifier = 1;; uniqueName = name + uniquifier++)
        {
            if (_runtimeParameters.TryGetValue(uniqueName, out var existing))
            {
                if (AreEquivalent(existing.OriginalValueExtractor, valueExtractor))
                {
                    return new QueryParameterExpression(uniqueName, existing.ValueExtractor.ReturnType);
                }
            }
            else if (!QueryParameterNames.Contains(uniqueName))
            {
                break;
            }
        }

        var originalValueExtractor = valueExtractor;
        if (SupportsPrecompiledQuery)
        {
            valueExtractor = Expression.Lambda(
                _runtimeParameterConstantLifter.Visit(valueExtractor.Body), valueExtractor.Parameters);
        }

        _runtimeParameters.Add(uniqueName, (valueExtractor, originalValueExtractor));
        return new QueryParameterExpression(uniqueName, valueExtractor.ReturnType);
    }

    /// <summary>
    ///     The names of the query's own parameters (e.g. captured variables). Parameters added while compiling the query, such as
    ///     runtime parameters and the parameters of query filters, are added to the same dictionary when the query is executed, so
    ///     they must not take these names.
    /// </summary>
    internal IReadOnlySet<string> QueryParameterNames
    {
        get
        {
            if (_queryParameterNames is null)
            {
                _queryParameterNames = [];
                new QueryParameterNameCollectingExpressionVisitor(_queryParameterNames).Visit(_query);
            }

            return _queryParameterNames;
        }
    }

    // A runtime parameter can have the name of a value already in the parameter dictionary, when no part of the query refers to
    // that value anymore (e.g. a captured variable in a comparison that was removed while parameters were extracted, or an
    // argument of a compiled query that isn't used), so assign it rather than add it. The names of values the query refers to
    // are never taken (see QueryParameterNames).
    private Expression InsertRuntimeParameters(Expression query)
        => _runtimeParameters == null
            ? query
            : Expression.Block(
                _runtimeParameters
                    .Select(kv =>
                        Expression.Assign(
                            Expression.MakeIndex(
                                Expression.Property(
                                    QueryContextParameter,
                                    QueryContextParametersProperty),
                                ParameterDictionaryIndexer,
                                [Expression.Constant(kv.Key)]),
                            Expression.Convert(Expression.Invoke(kv.Value.ValueExtractor, QueryContextParameter), typeof(object))))
                    .Append(query));

    private static readonly PropertyInfo QueryContextParametersProperty
        = typeof(QueryContext).GetProperty(nameof(QueryContext.Parameters))!;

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

    // ExpressionEqualityComparer compares constants with Equals or structurally, which can ignore part of what a value extractor
    // observes (e.g. the offset of a DateTimeOffset, or the comparer of a set), and compares collections by enumerating them, which
    // can run code. It also compares the parameters of nested lambdas by name, so different unnamed parameters are equal, and it
    // throws for DebugInfo and Dynamic nodes. So value extractors are only equivalent if all their constants have exact equality,
    // and they have no other parameters and no such nodes.
    private static bool AreEquivalent(LambdaExpression valueExtractor1, LambdaExpression valueExtractor2)
        => ExactlyComparableExpressionVisitor.IsExactlyComparable(valueExtractor1)
            && ExactlyComparableExpressionVisitor.IsExactlyComparable(valueExtractor2)
            && ExpressionEqualityComparer.Instance.Equals(valueExtractor1, valueExtractor2);

    private sealed class ExactlyComparableExpressionVisitor : ExpressionVisitor
    {
        private bool _comparable = true;

        public static bool IsExactlyComparable(LambdaExpression valueExtractor)
        {
            var visitor = new ExactlyComparableExpressionVisitor();
            visitor.Visit(valueExtractor);
            return visitor._comparable;
        }

        protected override Expression VisitConstant(ConstantExpression node)
        {
            _comparable &= HasExactEquality(node.Value);
            return node;
        }

        protected override Expression VisitParameter(ParameterExpression node)
        {
            _comparable &= node == QueryContextParameter;
            return node;
        }

        // ExpressionEqualityComparer throws for these
        protected override Expression VisitDebugInfo(DebugInfoExpression node)
        {
            _comparable = false;
            return node;
        }

        protected override Expression VisitDynamic(DynamicExpression node)
        {
            _comparable = false;
            return node;
        }

        /// <summary>
        ///     Whether <see cref="ExpressionEqualityComparer" /> can only find <paramref name="value" /> equal to values that a value
        ///     extractor can't tell apart from it, without running code to compare them (e.g. enumerating a collection). Equal value
        ///     extractors whose constants all pass this check always extract the same value. That's the case for values that are only
        ///     equal to themselves, and for values whose equal values have the same state (e.g. strings and integers).
        /// </summary>
        private static bool HasExactEquality(object? value)
            => value switch
            {
                // Primitive types
                null or string or bool or Enum or Type => true,
                _ when value.GetType().IsInteger() => true,

                // floating point equality: brittle, ignore
                float or double or Half or decimal => false,

                // A chain of complex properties is created for each value extractor, and its elements describe it
                List<IComplexProperty> => true,

                // Other collections aren't: ExpressionEqualityComparer compares them by enumerating them, which can run code (e.g. a
                // deferred sequence), and by their elements, which doesn't account for how they behave (e.g. the comparer of a set).
                // Structurally equatable values are compared by their own rules, which can likewise ignore part of the value.
                IEnumerable or IStructuralEquatable => false,

                // Model metadata is only equal to itself
                IReadOnlyPropertyBase or IReadOnlyTypeBase => true,

                // As are other objects that don't override Equals (e.g. a provider's serializer)
                _ => !value.GetType().IsValueType
                    && value.GetType().GetMethod(nameof(Equals), [typeof(object)])!.DeclaringType == typeof(object)
            };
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
