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
    // Whether runtime parameters were named before the query was known, so without avoiding its parameter names
    private bool _queryParameterNamesUnchecked;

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

        // The type of the runtime parameter is that of the value extractor's body, whatever the type of the lambda passed in
        valueExtractor = Expression.Lambda(valueExtractor.Body, valueExtractor.Parameters);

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
                if (_query is null)
                {
                    // Not compiling a query yet, e.g. a provider registering a runtime parameter before calling
                    // CreateQueryExecutorExpression; the query's parameter names are unknown (see InsertRuntimeParameters)
                    _queryParameterNamesUnchecked = true;
                    return NoQueryParameterNames;
                }

                _queryParameterNames = [];
                new QueryParameterNameCollectingExpressionVisitor(_queryParameterNames).Visit(_query);
            }

            return _queryParameterNames;
        }
    }

    // A runtime parameter can have the name of a value already in the parameter dictionary, when no part of the query refers to
    // that value anymore (e.g. a captured variable in a comparison that was removed while parameters were extracted, or an
    // argument of a compiled query that isn't used), so assign it rather than add it. The names of values the query refers to
    // are never taken (see QueryParameterNames), unless runtime parameters were named before the query was known; then they're
    // added, so that taking such a name fails on the duplicate key rather than replacing the value.
    private Expression InsertRuntimeParameters(Expression query)
        => _runtimeParameters == null
            ? query
            : Expression.Block(
                _runtimeParameters
                    .Select(Expression (kv) =>
                    {
                        var parameters = Expression.Property(QueryContextParameter, QueryContextParametersProperty);
                        var key = Expression.Constant(kv.Key);
                        var value = Expression.Convert(kv.Value.ValueExtractor.Body, typeof(object));

                        return _queryParameterNamesUnchecked
                            ? Expression.Call(parameters, ParameterDictionaryAddMethod, key, value)
                            : Expression.Assign(Expression.MakeIndex(parameters, ParameterDictionaryIndexer, [key]), value);
                    })
                    .Append(query));

    private static readonly IReadOnlySet<string> NoQueryParameterNames = new HashSet<string>();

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

    // ExpressionEqualityComparer compares constants with Equals or structurally, which can ignore part of what a value extractor
    // observes (e.g. the offset of a DateTimeOffset, the comparer of a set, or which of two equal strings it is), and compares
    // collections by enumerating them, which can run code. It also compares the parameters of nested lambdas by name, so different
    // unnamed parameters are equal, and it throws for DebugInfo and Dynamic nodes. So value extractors are only equivalent if their
    // constants are the same (see ValueExtractorConstants.AreSame), and they have no other parameters and no such nodes. The
    // constants are compared first, so that ExpressionEqualityComparer only gets constants that are the same.
    private static bool AreEquivalent(LambdaExpression valueExtractor1, LambdaExpression valueExtractor2)
        => ValueExtractorConstants.Collect(valueExtractor1) is { } constants1
            && ValueExtractorConstants.Collect(valueExtractor2) is { } constants2
            && constants1.Count == constants2.Count
            && constants1.Zip(constants2).All(c => ValueExtractorConstants.AreSame(c.First, c.Second))
            && ExpressionEqualityComparer.Instance.Equals(valueExtractor1, valueExtractor2);

    // Collects the constants of a value extractor in the order they're visited, which is the same for value extractors of the same
    // shape, or returns null if the value extractor can't be compared
    private sealed class ValueExtractorConstants : ExpressionVisitor
    {
        private static readonly byte[]? EFCorePublicKeyToken = typeof(QueryCompilationContext).Assembly.GetName().GetPublicKeyToken();

        private readonly List<(ConstantExpression Constant, bool ComparedByValue)> _constants = [];
        private LambdaExpression? _valueExtractor;
        private bool _comparable = true;

        public static List<(ConstantExpression Constant, bool ComparedByValue)>? Collect(LambdaExpression valueExtractor)
        {
            var visitor = new ValueExtractorConstants { _valueExtractor = valueExtractor };
            visitor.Visit(valueExtractor);
            return visitor._comparable ? visitor._constants : null;
        }

        // A value extractor can tell two constants apart unless they're the same object, or equal values that it can only use as
        // values: value types that aren't boxed, whose equal values are indistinguishable (unlike e.g. 0.0 and -0.0), and the strings
        // and complex property chains EF passes to its own methods, which only read their contents (e.g. a parameter name, and the
        // chain of complex properties created for each value extractor).
        public static bool AreSame(
            (ConstantExpression Constant, bool ComparedByValue) constant1,
            (ConstantExpression Constant, bool ComparedByValue) constant2)
            => ReferenceEquals(constant1.Constant.Value, constant2.Constant.Value)
                || (constant1.ComparedByValue
                    && constant2.ComparedByValue
                    && constant1.Constant.Type == constant2.Constant.Type
                    && constant1.Constant.Value is { } value1
                    && constant2.Constant.Value is { } value2
                    && value1.GetType() == value2.GetType()
                    && (value1 is List<IComplexProperty> chain1
                        ? chain1.SequenceEqual((List<IComplexProperty>)value2, ReferenceEqualityComparer.Instance)
                        : value1.Equals(value2)));

        protected override Expression VisitConstant(ConstantExpression node)
        {
            _constants.Add((node, IsIndistinguishableValueType(node.Type)));
            return node;
        }

        // Whether a constant is compared by value is decided where it's used, not for the node: an expression tree can use the same
        // node in several places, and the value extractor can observe its identity or state in another one
        protected override Expression VisitMethodCall(MethodCallExpression node)
        {
            if (!node.Method.IsStatic || !IsEFCoreAssembly(node.Method.DeclaringType!.Assembly))
            {
                return base.VisitMethodCall(node);
            }

            foreach (var argument in node.Arguments)
            {
                if (argument is ConstantExpression constant
                    && (constant.Type == typeof(string) || constant.Type == typeof(List<IComplexProperty>)))
                {
                    _constants.Add((constant, true));
                }
                else
                {
                    Visit(argument);
                }
            }

            return node;
        }

        // The name of a query parameter, read from QueryContext.Parameters
        protected override Expression VisitIndex(IndexExpression node)
        {
            if (node is
                {
                    Object: MemberExpression { Expression: var instance, Member: var member } parameters,
                    Arguments: [ConstantExpression { Type: var keyType } key]
                }
                && instance == QueryContextParameter
                && member == QueryContextParametersProperty
                && keyType == typeof(string))
            {
                Visit(parameters);
                _constants.Add((key, true));
                return node;
            }

            return base.VisitIndex(node);
        }

        // The parameters of nested lambdas are compared by name, and a nested lambda can declare QueryContextParameter again, which
        // ExpressionEqualityComparer can't compare
        protected override Expression VisitLambda<T>(Expression<T> node)
        {
            if (node != _valueExtractor && node.Parameters.Count > 0)
            {
                _comparable = false;
                return node;
            }

            return base.VisitLambda(node);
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

        // Only a DynamicExpressionVisitor visits a DynamicExpression with VisitDynamic; other visitors get VisitExtension, which
        // would visit its reduced form instead
        protected override Expression VisitExtension(Expression node)
        {
            if (node is DynamicExpression)
            {
                _comparable = false;
                return node;
            }

            return base.VisitExtension(node);
        }

        // A value type constant can't be told apart from an equal one, as long as it isn't boxed (e.g. in a constant of type object)
        // and its equal values are indistinguishable (unlike floating point numbers, e.g. 0.0 and -0.0)
        private static bool IsIndistinguishableValueType(Type type)
            => type.IsValueType
                && type.UnwrapNullableType() is var underlyingType
                && (underlyingType == typeof(bool) || underlyingType == typeof(char) || underlyingType.IsInteger() || underlyingType.IsEnum);

        // EF Core and its providers, whose methods only read the contents of the strings and complex property chains passed to them
        private static bool IsEFCoreAssembly(Assembly assembly)
            => assembly == typeof(QueryCompilationContext).Assembly
                || (EFCorePublicKeyToken is { Length: > 0 }
                    && assembly.GetName() is { Name: { } name } assemblyName
                    && name.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal)
                    && assemblyName.GetPublicKeyToken().AsSpan().SequenceEqual(EFCorePublicKeyToken));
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

                case IComplexType complexType:
                {
                    return liftableConstantFactory.CreateLiftableConstant(
                        node.Value,
                        LiftableConstantExpressionHelpers.BuildMemberAccessLambdaForStructuralType(complexType),
                        complexType.ShortName() + "ComplexType",
                        typeof(IComplexType));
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
