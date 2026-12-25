// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Buffers;
using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using static System.Linq.Expressions.Expression;
using ElementInit = System.Linq.Expressions.ElementInit;

namespace Microsoft.EntityFrameworkCore.Query.Internal;

/// <summary>
///     This visitor identifies subtrees in the query which can be evaluated client-side (i.e. no reference to server-side resources),
///     and evaluates those subtrees, integrating the result either as a constant (if the subtree contained no captured closure variables),
///     or as parameters.
/// </summary>
/// <remarks>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </remarks>
public class ExpressionTreeFuncletizer : ExpressionVisitor
{
    // The general algorithm here is the following.
    // 1. First, for each node type, visit that node's children and get their states (evaluatable, contains evaluatable, no evaluatable).
    // 2. Calculate the parent node's aggregate state from its children; a container node whose children are all evaluatable is itself
    //    evaluatable, etc.
    // 3. If the parent node is evaluatable (because all its children are), simply bubble that up - nothing more to do
    // 4. If the parent node isn't evaluatable but contains an evaluatable child, that child is an evaluatable root for its fragment.
    //    Evaluate it, making it either into a parameter (if it contains any captured variables), or into a constant (if not).
    // 5. If we're in path extraction mode (precompiled queries), build a path back up from the evaluatable roots to the query root; this
    //    is what later gets used to generate code to evaluate and extract those fragments as parameters. If we're in regular parameter
    //    parameter extraction (not precompilation), don't do this (not needed) and just return "not evaluatable".

    /// <summary>
    ///     Indicates whether we're calculating the paths to all parameterized evaluatable roots (precompilation mode), or doing regular,
    ///     non-precompiled parameter extraction.
    /// </summary>
    private bool _calculatingPath;

    /// <summary>
    ///     Indicates whether performing parameter extraction on a precompiled query.
    /// </summary>
    private bool _precompiledQuery;

    /// <summary>
    ///     Indicates whether we should parameterize. Is false in compiled query mode, as well as when we're handling query filters from
    ///     NavigationExpandingExpressionVisitor.
    /// </summary>
    private bool _parameterize;

    /// <summary>
    ///     Indicates whether we're currently within a lambda. When not in a lambda, we evaluate evaluatables as constants even if they
    ///     don't contains a captured variable (Skip/Take case).
    /// </summary>
    private bool _inLambda;

    /// <summary>
    ///     A provider-facing extensibility hook to allow preventing certain expression nodes from being evaluated (typically specific
    ///     methods).
    /// </summary>
    private readonly IEvaluatableExpressionFilter _evaluatableExpressionFilter;

    /// <summary>
    ///     <see cref="ParameterExpression" /> is generally considered as non-evaluatable, since it represents a lambda parameter and we
    ///     don't evaluate lambdas. The one exception is a Select operator over something evaluatable (e.g. a parameterized list) - this
    ///     does need to get evaluated. This list contains <see cref="ParameterExpression" /> instances for that case, to allow
    ///     evaluatability.
    /// </summary>
    private readonly HashSet<ParameterExpression> _evaluatableParameters = [];

    /// <summary>
    ///     A cache of tree fragments that have already been parameterized, along with their parameter. This allows us to reuse the same
    ///     query parameter twice when the same captured variable is referenced in the query.
    /// </summary>
    private readonly Dictionary<Expression, QueryParameterExpression> _parameterizedValues = [with(ExpressionEqualityComparer.Instance)];

    /// <summary>
    ///     A set of the names of parameters that have already been created. Used to ensure different parameters have unique names.
    /// </summary>
    private readonly HashSet<string> _parameterNames = [];

    /// <summary>
    ///     Used only when evaluating arbitrary QueryRootExpressions (specifically SqlQueryRootExpression), to force any evaluatable nested
    ///     expressions to get evaluated as roots, since the query root itself is never evaluatable.
    /// </summary>
    private bool _evaluateRoot;

    /// <summary>
    ///     Enabled only when funcletization is invoked on query filters from within NavigationExpandingExpressionVisitor. Causes special
    ///     handling for DbContext when it's referenced from within the query filter (e.g. for the tenant ID).
    /// </summary>
    private readonly bool _generateContextAccessors;

    private IQueryProvider? _currentQueryProvider;
    private State _state;
    private Dictionary<string, object?> _parameters = null!;

    private readonly IModel _model;
    private readonly ContextParameterReplacer _contextParameterReplacer;
    private readonly IDiagnosticsLogger<DbLoggerCategory.Query> _logger;

    /// <summary>
    ///     Registers the parameter for a context accessor (e.g. in a query filter) with its proposed name and a lambda that extracts
    ///     its value from the context, and returns the name it was registered with.
    /// </summary>
    private readonly Func<string, LambdaExpression, string>? _registerContextAccessorParameter;

    private static readonly MethodInfo ReadOnlyCollectionIndexerGetter = typeof(ReadOnlyCollection<Expression>).GetProperties()
        .Single(p => p.GetIndexParameters() is { Length: 1 } indexParameters && indexParameters[0].ParameterType == typeof(int)).GetMethod!;

    private static readonly MethodInfo ReadOnlyElementInitCollectionIndexerGetter = typeof(ReadOnlyCollection<ElementInit>)
        .GetProperties()
        .Single(p => p.GetIndexParameters() is { Length: 1 } indexParameters && indexParameters[0].ParameterType == typeof(int)).GetMethod!;

    private static readonly MethodInfo ReadOnlyMemberBindingCollectionIndexerGetter = typeof(ReadOnlyCollection<MemberBinding>)
        .GetProperties()
        .Single(p => p.GetIndexParameters() is { Length: 1 } indexParameters && indexParameters[0].ParameterType == typeof(int)).GetMethod!;

    private static readonly PropertyInfo MemberAssignmentExpressionProperty =
        typeof(MemberAssignment).GetProperty(nameof(MemberAssignment.Expression))!;

    private static readonly ArrayPool<State> StateArrayPool = ArrayPool<State>.Shared;

    private const string QueryFilterPrefix = "ef_filter";

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public ExpressionTreeFuncletizer(
        IModel model,
        IEvaluatableExpressionFilter evaluatableExpressionFilter,
        Type contextType,
        bool generateContextAccessors,
        IDiagnosticsLogger<DbLoggerCategory.Query> logger)
        : this(model, evaluatableExpressionFilter, contextType, generateContextAccessors, logger, registerContextAccessorParameter: null)
    {
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="evaluatableExpressionFilter">The filter deciding which expressions can be evaluated.</param>
    /// <param name="contextType">The type of the context.</param>
    /// <param name="generateContextAccessors">Whether to generate parameters for context accessors (e.g. in a query filter).</param>
    /// <param name="logger">The query logger.</param>
    /// <param name="registerContextAccessorParameter">
    ///     Registers the parameter for a context accessor with its proposed name and a lambda that extracts its value from the
    ///     context, and returns the name to use for the parameter, instead of adding the lambda to the parameter dictionary.
    /// </param>
    [EntityFrameworkInternal]
    public ExpressionTreeFuncletizer(
        IModel model,
        IEvaluatableExpressionFilter evaluatableExpressionFilter,
        Type contextType,
        bool generateContextAccessors,
        IDiagnosticsLogger<DbLoggerCategory.Query> logger,
        Func<string, LambdaExpression, string>? registerContextAccessorParameter)
    {
        _model = model;
        _evaluatableExpressionFilter = evaluatableExpressionFilter;
        _generateContextAccessors = generateContextAccessors;
        _contextParameterReplacer = _generateContextAccessors
            ? new ContextParameterReplacer(contextType)
            : null!;
        _logger = logger;
        _registerContextAccessorParameter = registerContextAccessorParameter;
    }

    /// <summary>
    ///     Processes an expression tree, extracting parameters and evaluating evaluatable fragments as part of the pass.
    ///     Used for regular query execution (neither compiled nor pre-compiled).
    /// </summary>
    /// <remarks>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </remarks>
    public virtual Expression ExtractParameters(
        Expression expression,
        Dictionary<string, object?> parameters,
        bool parameterize,
        bool clearParameterizedValues)
        => ExtractParameters(expression, parameters, parameterize, clearParameterizedValues, precompiledQuery: false);

    /// <summary>
    ///     Processes an expression tree, extracting parameters and evaluating evaluatable fragments as part of the pass.
    ///     Used for regular query execution (neither compiled nor pre-compiled).
    /// </summary>
    /// <remarks>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </remarks>
    [Experimental(EFDiagnostics.PrecompiledQueryExperimental)]
    public virtual Expression ExtractParameters(
        Expression expression,
        Dictionary<string, object?> parameters,
        bool parameterize,
        bool clearParameterizedValues,
        bool precompiledQuery)
    {
        Reset(clearParameterizedValues);
        _parameters = parameters;
        _parameterize = parameterize;
        _calculatingPath = false;
        _precompiledQuery = precompiledQuery;

        var root = Visit(expression, out var state);

        Check.DebugAssert(!state.ContainsEvaluatable, "In parameter extraction mode, end state should not contain evaluatable");

        // If the top-most node in the tree is evaluatable, evaluate it.
        if (state.IsEvaluatable)
        {
            root = ProcessEvaluatableRoot(root, ref state);
        }

        return root;
    }

    /// <summary>
    ///     Resets the funcletizer in preparation for multiple path calculations (i.e. for the same query). After this is called,
    ///     <see cref="CalculatePathsToEvaluatableRoots(MethodCallExpression, int)" /> can be called multiple times, preserving state
    ///     between calls.
    /// </summary>
    [Experimental(EFDiagnostics.PrecompiledQueryExperimental)]
    public virtual void ResetPathCalculation()
    {
        Reset();
        _calculatingPath = true;
        _parameterize = true;

        // In precompilation mode we don't actually extract parameter values; but we do need to generate the parameter names, using the
        // same logic (and via the same code) used in parameter extraction, and that logic requires _parameterValues.
        _parameters = [];
    }

    /// <summary>
    ///     Processes an expression tree, locates references to captured variables and returns information on how to extract them from
    ///     expression trees with the same shape. Used to generate C# code for query precompilation.
    /// </summary>
    /// <returns>A tree representing the path to each evaluatable root node in the tree.</returns>
    /// <remarks>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </remarks>
    [Experimental(EFDiagnostics.PrecompiledQueryExperimental)]
    public virtual PathNode? CalculatePathsToEvaluatableRoots(MethodCallExpression linqOperatorMethodCall, int argumentIndex)
    {
        var argument = linqOperatorMethodCall.Arguments[argumentIndex];
        if (argument is UnaryExpression { NodeType: ExpressionType.Quote } quote)
        {
            argument = quote.Operand;
        }

        var root = Visit(argument, out var state);

        // If the top-most node in the tree is evaluatable, that means we have a non-lambda parameter to the LINQ operator (e.g. Skip/Take).
        // We make sure to return a path containing the argument; note that since we're not in a lambda, the argument will always be
        // parameterized since we're not inside a lambda (e.g. Skip/Take), except for [NotParameterized].
        if (state.IsEvaluatable
            && IsParameterParameterizable(linqOperatorMethodCall.Method, linqOperatorMethodCall.Method.GetParameters()[argumentIndex]))
        {
            _ = Evaluate(root, out var parameterName);

            state = new State
            {
                StateType = StateType.ContainsEvaluatable,
                Path = new PathNode
                {
                    ExpressionType = state.ExpressionType!,
                    ParameterName = parameterName,
                    Children = []
                }
            };
        }

        return state.Path;
    }

    /// <summary>
    ///     Processes an expression tree, locates references to captured variables and returns information on how to extract them from
    ///     expression trees with the same shape. Used to generate C# code for query precompilation.
    /// </summary>
    /// <returns>A tree representing the path to each evaluatable root node in the tree.</returns>
    /// <remarks>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </remarks>
    [Experimental(EFDiagnostics.PrecompiledQueryExperimental)]
    public virtual PathNode? CalculatePathsToEvaluatableRoots(Expression expression)
    {
        var root = Visit(expression, out var state);

        // If the top-most node in the tree is evaluatable, that means we have a non-lambda parameter to the LINQ operator (e.g. Skip/Take).
        // We make sure to return a path containing the argument; note that since we're not in a lambda, the argument will always be
        // parameterized since we're not inside a lambda (e.g. Skip/Take), except for [NotParameterized].
        if (state.IsEvaluatable)
        {
            _ = Evaluate(root, out var parameterName);

            state = new State
            {
                StateType = StateType.ContainsEvaluatable,
                Path = new PathNode
                {
                    ExpressionType = state.ExpressionType!,
                    ParameterName = parameterName,
                    Children = []
                }
            };
        }

        return state.Path;
    }

    private void Reset(bool clearParameterizedValues = true)
    {
        _inLambda = false;
        _currentQueryProvider = null;
        _evaluateRoot = false;
        _evaluatableParameters.Clear();

        if (clearParameterizedValues)
        {
            _parameterizedValues.Clear();
            _parameterNames.Clear();
        }
    }

    [return: NotNullIfNotNull(nameof(expression))]
    private Expression? Visit(Expression? expression, out State state)
    {
        _state = default;
        var result = base.Visit(expression);
        state = _state;
        return result;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [return: NotNullIfNotNull(nameof(node))]
    public override Expression? Visit(Expression? node)
    {
        _state = default;

        if (_evaluateRoot)
        {
            // This path is only called from VisitExtension for query roots, as a way of evaluating expressions inside query roots
            // (i.e. SqlQueryRootExpression.Arguments).
            _evaluateRoot = false;
            var result = base.Visit(node);
            _evaluateRoot = true;

            if (_state.IsEvaluatable)
            {
                result = ProcessEvaluatableRoot(result, ref _state);
                // TODO: Test this scenario in path calculation mode (probably need to handle children path?)
            }

            return result;
        }

        return base.Visit(node);
    }

    #region Visitation implementations

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitBinary(BinaryExpression node)
    {
        var left = Visit(node.Left, out var leftState);

        // Perform short-circuiting checks to avoid evaluating the right side if not necessary
        object? leftValue = null;
        if (IsEvaluatableForShortCircuiting(leftState))
        {
            switch (node.NodeType)
            {
                case ExpressionType.Coalesce:
                    var evaluateAsParameter = false;
                    leftValue = Evaluate(left, ref evaluateAsParameter, out _, out var isContextAccessor);

                    // A context accessor is only evaluated when the query is executed, so we can't know here which operand will be needed.
                    if (isContextAccessor)
                    {
                        break;
                    }

                    Expression returnValue;
                    switch (leftValue)
                    {
                        case null:
                            returnValue = Visit(node.Right, out _state);
                            break;
                        case bool b:
                            _state = leftState with { StateType = StateType.EvaluatableWithoutCapturedVariable };
                            returnValue = Constant(b);
                            break;
                        default:
                            returnValue = left;
                            break;
                    }

                    return ConvertIfNeeded(returnValue, node.Type);

                case ExpressionType.OrElse or ExpressionType.AndAlso when Evaluate(left) is bool leftBoolValue:
                {
                    left = Constant(leftBoolValue);
                    leftState = leftState with { StateType = StateType.EvaluatableWithoutCapturedVariable };

                    if ((leftBoolValue && node.NodeType is ExpressionType.OrElse)
                        || (!leftBoolValue && node.NodeType is ExpressionType.AndAlso))
                    {
                        _state = leftState;
                        return left;
                    }

                    node = node.Update(left, node.Conversion, node.Right);
                    break;
                }
            }
        }

        var right = Visit(node.Right, out var rightState);

        if (node.NodeType is ExpressionType.AndAlso or ExpressionType.OrElse)
        {
            if (leftState.IsEvaluatable && leftValue is bool leftBoolValue)
            {
                switch ((LeftConstant: leftBoolValue, node.NodeType))
                {
                    case (true, ExpressionType.AndAlso) or (false, ExpressionType.OrElse):
                        _state = rightState;
                        return right;
                    case (true, ExpressionType.OrElse) or (false, ExpressionType.AndAlso):
                        throw new UnreachableException(); // Already handled above before visiting the right side
                }
            }

            if (IsEvaluatableForShortCircuiting(rightState) && Evaluate(right) is bool rightBoolValue)
            {
                switch ((node.NodeType, RightConstant: rightBoolValue))
                {
                    case (ExpressionType.AndAlso, true) or (ExpressionType.OrElse, false):
                        _state = leftState;
                        return left;
                    case (ExpressionType.OrElse, true) or (ExpressionType.AndAlso, false):
                        _state = rightState with { StateType = StateType.EvaluatableWithoutCapturedVariable };
                        return Constant(rightBoolValue);
                }
            }
        }

        // We're done with simplification/short-circuiting checks specific to BinaryExpression.
        var state = CombineStateTypes(leftState.StateType, rightState.StateType);

        switch (state)
        {
            case StateType.NoEvaluatability:
                _state = State.NoEvaluatability;
                break;

            case StateType.EvaluatableWithCapturedVariable or StateType.EvaluatableWithoutCapturedVariable or StateType.Unknown:
                if (IsGenerallyEvaluatable(node))
                {
                    _state = State.CreateEvaluatable(typeof(BinaryExpression), state is StateType.EvaluatableWithCapturedVariable);
                    break;
                }

                goto case StateType.ContainsEvaluatable;

            case StateType.ContainsEvaluatable:
                if (leftState.IsEvaluatable)
                {
                    left = ProcessEvaluatableRoot(left, ref leftState);
                }

                if (rightState.IsEvaluatable)
                {
                    right = ProcessEvaluatableRoot(right, ref rightState);
                }

                List<PathNode>? children = null;

                if (_calculatingPath)
                {
                    if (leftState.ContainsEvaluatable)
                    {
                        children =
                        [
                            leftState.Path! with { PathFromParent = static e => Property(e, nameof(BinaryExpression.Left)) }
                        ];
                    }

                    if (rightState.ContainsEvaluatable)
                    {
                        children ??= [];
                        children.Add(rightState.Path! with { PathFromParent = static e => Property(e, nameof(BinaryExpression.Right)) });
                    }
                }

                _state = children is null
                    ? State.NoEvaluatability
                    : State.CreateContainsEvaluatable(typeof(BinaryExpression), children);
                break;

            default:
                throw new UnreachableException();
        }

        return node.Update(left, node.Conversion, right);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitConditional(ConditionalExpression node)
    {
        var test = Visit(node.Test, out var testState);

        // If the test evaluates, simplify the conditional away by bubbling up the leg that remains
        if (IsEvaluatableForShortCircuiting(testState) && Evaluate(test) is bool testBoolValue)
        {
            return ConvertIfNeeded(
                testBoolValue
                    ? Visit(node.IfTrue, out _state)
                    : Visit(node.IfFalse, out _state),
                node.Type);
        }

        var ifTrue = Visit(node.IfTrue, out var ifTrueState);
        var ifFalse = Visit(node.IfFalse, out var ifFalseState);

        var state = CombineStateTypes(testState.StateType, CombineStateTypes(ifTrueState.StateType, ifFalseState.StateType));

        switch (state)
        {
            case StateType.NoEvaluatability:
                _state = State.NoEvaluatability;
                break;

            // If all three children are evaluatable, so is this conditional expression; simply bubble up, we're part of an evaluatable
            // fragment that will get evaluated somewhere above.
            case StateType.EvaluatableWithCapturedVariable or StateType.EvaluatableWithoutCapturedVariable or StateType.Unknown:
                if (IsGenerallyEvaluatable(node))
                {
                    _state = State.CreateEvaluatable(typeof(ConditionalExpression), state is StateType.EvaluatableWithCapturedVariable);
                    break;
                }

                goto case StateType.ContainsEvaluatable;

            case StateType.ContainsEvaluatable:
                if (testState.IsEvaluatable)
                {
                    test = ProcessEvaluatableRoot(test, ref testState);
                }

                if (ifTrueState.IsEvaluatable)
                {
                    ifTrue = ProcessEvaluatableRoot(ifTrue, ref ifTrueState);
                }

                if (ifFalseState.IsEvaluatable)
                {
                    ifFalse = ProcessEvaluatableRoot(ifFalse, ref ifFalseState);
                }

                List<PathNode>? children = null;

                if (_calculatingPath)
                {
                    if (testState.ContainsEvaluatable)
                    {
                        children ??= [];
                        children.Add(
                            testState.Path! with { PathFromParent = static e => Property(e, nameof(ConditionalExpression.Test)) });
                    }

                    if (ifTrueState.ContainsEvaluatable)
                    {
                        children ??= [];
                        children.Add(
                            ifTrueState.Path! with { PathFromParent = static e => Property(e, nameof(ConditionalExpression.IfTrue)) });
                    }

                    if (ifFalseState.ContainsEvaluatable)
                    {
                        children ??= [];
                        children.Add(
                            ifFalseState.Path! with { PathFromParent = static e => Property(e, nameof(ConditionalExpression.IfFalse)) });
                    }
                }

                _state = children is null
                    ? State.NoEvaluatability
                    : State.CreateContainsEvaluatable(typeof(ConditionalExpression), children);
                break;

            default:
                throw new UnreachableException();
        }

        return node.Update(test, ifTrue, ifFalse);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitConstant(ConstantExpression node)
    {
        // Whether this constant represents a captured variable determines whether we'll evaluate it as a parameter (if yes) or as a
        // constant (if no).
        var isCapturedVariable =
            // This identifies compiler-generated closure types which contain captured variables.
            (node.Type.Attributes.HasFlag(TypeAttributes.NestedPrivate)
                && Attribute.IsDefined(node.Type, typeof(CompilerGeneratedAttribute), inherit: true))
            // The following is for supporting the Find method (we should look into this and possibly clean it up).
            || node.Type == typeof(ValueBuffer);

        _state = node.Value is IQueryable
            ? State.NoEvaluatability
            : State.CreateEvaluatable(typeof(ConstantExpression), isCapturedVariable);

        return node;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitDefault(DefaultExpression node)
    {
        _state = State.CreateEvaluatable(typeof(DefaultExpression), containsCapturedVariable: false);
        return node;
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
            case QueryRootExpression queryRoot:
            {
                var queryProvider = queryRoot.QueryProvider;
                if (_currentQueryProvider == null)
                {
                    _currentQueryProvider = queryProvider;
                }
                else if (!ReferenceEquals(queryProvider, _currentQueryProvider))
                {
                    throw new InvalidOperationException(CoreStrings.ErrorInvalidQueryable);
                }

                // Visit after detaching query provider since custom query roots can have additional components
                node = queryRoot.DetachQueryProvider();

                // The following is somewhat hacky. We're going to visit the query root's children via VisitChildren - this is primarily for
                // FromSqlQueryRootExpression. Since the query root itself is never evaluatable, its children should all be handled as
                // evaluatable roots - we set _evaluateRoot and do that in Visit.
                // In addition, FromSqlQueryRootExpression's Arguments need to be a parameter rather than constant, so we set _inLambda to
                // make that happen (quite hacky, but was done this way in the old ParameterExtractingEV as well). Think about a better way.
                _evaluateRoot = true;
                var parentInLambda = _inLambda;
                _inLambda = false;
                var visitedExtension = base.VisitExtension(node);
                _evaluateRoot = false;
                _inLambda = parentInLambda;
                _state = State.NoEvaluatability;
                return visitedExtension;
            }

            // In regular queries, query parameters are represented as captured variables, i.e. member accesses over a ConstantExpression
            // referencing the closure type (see VisitConstant).
            // However, compiled queries work differently, and their query parameters are actual ParameterExpressions that correspond to the
            // compiled query lambda parameters. These are replaced with QueryParameterExpression in CompiledQueryBase, so we need to handle
            // those here.
            case QueryParameterExpression queryParameter:
                _state = State.NoEvaluatability;
                return queryParameter;
        }

        return base.VisitExtension(node);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitInvocation(InvocationExpression node)
    {
        var expression = Visit(node.Expression, out var expressionState);
        var state = expressionState.StateType;
        var arguments = Visit(node.Arguments, ref state, out var argumentStates);

        switch (state)
        {
            case StateType.NoEvaluatability:
                _state = State.NoEvaluatability;
                break;

            case StateType.EvaluatableWithCapturedVariable or StateType.EvaluatableWithoutCapturedVariable or StateType.Unknown:
                if (IsGenerallyEvaluatable(node))
                {
                    _state = State.CreateEvaluatable(typeof(InvocationExpression), state is StateType.EvaluatableWithCapturedVariable);
                    break;
                }

                goto case StateType.ContainsEvaluatable;

            case StateType.ContainsEvaluatable:
                List<PathNode>? children = null;

                if (expressionState.IsEvaluatable)
                {
                    expression = ProcessEvaluatableRoot(expression, ref expressionState);
                }

                if (expressionState.ContainsEvaluatable && _calculatingPath)
                {
                    children =
                    [
                        expressionState.Path! with { PathFromParent = static e => Property(e, nameof(InvocationExpression.Expression)) }
                    ];
                }

                arguments = EvaluateList(
                    ((IReadOnlyList<Expression>?)arguments) ?? node.Arguments,
                    argumentStates,
                    ref children,
                    static i => e =>
                        Call(
                            Property(e, nameof(InvocationExpression.Arguments)),
                            ReadOnlyCollectionIndexerGetter,
                            arguments: [Constant(i)]));

                _state = children is null
                    ? State.NoEvaluatability
                    : State.CreateContainsEvaluatable(typeof(InvocationExpression), children);
                break;

            default:
                throw new UnreachableException();
        }

        StateArrayPool.Return(argumentStates);
        return node.Update(expression, ((IReadOnlyList<Expression>?)arguments) ?? node.Arguments);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitIndex(IndexExpression node)
    {
        var @object = Visit(node.Object, out var objectState);
        var state = objectState.StateType;
        var arguments = Visit(node.Arguments, ref state, out var argumentStates);

        switch (state)
        {
            case StateType.NoEvaluatability:
                _state = State.NoEvaluatability;
                break;

            case StateType.EvaluatableWithCapturedVariable or StateType.EvaluatableWithoutCapturedVariable or StateType.Unknown:
                if (IsGenerallyEvaluatable(node))
                {
                    _state = State.CreateEvaluatable(typeof(IndexExpression), state is StateType.EvaluatableWithCapturedVariable);
                    break;
                }

                goto case StateType.ContainsEvaluatable;

            case StateType.ContainsEvaluatable:
                List<PathNode>? children = null;

                if (objectState.IsEvaluatable)
                {
                    @object = ProcessEvaluatableRoot(@object, ref objectState);
                }

                if (objectState.ContainsEvaluatable && _calculatingPath)
                {
                    children = [objectState.Path! with { PathFromParent = static e => Property(e, nameof(IndexExpression.Object)) }];
                }

                arguments = EvaluateList(
                    ((IReadOnlyList<Expression>?)arguments) ?? node.Arguments,
                    argumentStates,
                    ref children,
                    static i => e =>
                        Call(
                            Property(e, nameof(IndexExpression.Arguments)),
                            ReadOnlyCollectionIndexerGetter,
                            arguments: [Constant(i)]));

                _state = children is null
                    ? State.NoEvaluatability
                    : State.CreateContainsEvaluatable(typeof(IndexExpression), children);
                break;

            default:
                throw new UnreachableException();
        }

        StateArrayPool.Return(argumentStates);

        // TODO: https://github.com/dotnet/runtime/issues/96626
        return node.Update(@object!, ((IReadOnlyList<Expression>?)arguments) ?? node.Arguments);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitLambda<T>(Expression<T> node)
    {
        var oldInLambda = _inLambda;
        _inLambda = true;

        var body = Visit(node.Body, out _state);
        node = node.Update(body, node.Parameters);

        if (_state.StateType is StateType.EvaluatableWithCapturedVariable or StateType.EvaluatableWithoutCapturedVariable)
        {
            // The lambda body is evaluatable. If all lambda parameters are also in the _allowedParameters set (this happens for
            // Select() over an evaluatable source, see VisitMethodCall()), then the whole lambda is evaluatable. Otherwise, evaluate
            // the body.
            if (node.Parameters.All(_evaluatableParameters.Contains))
            {
                _state = State.CreateEvaluatable(typeof(LambdaExpression), _state.ContainsCapturedVariable);
                return node;
            }

            node = node.Update(ProcessEvaluatableRoot(node.Body, ref _state), node.Parameters);
        }

        if (_state.ContainsEvaluatable)
        {
            _state = State.CreateContainsEvaluatable(
                typeof(LambdaExpression),
                [_state.Path! with { PathFromParent = static e => Property(e, nameof(Expression<>.Body)) }]);
        }

        _inLambda = oldInLambda;

        return node;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitMember(MemberExpression node)
    {
        // Static member access - notably required for EF.Functions, but also for various translations (DateTime.Now).
        // Note that this is treated as a captured variable (so will be parameterized), unless the captured variable is init-only.
        if (node.Expression is null)
        {
            _state = IsGenerallyEvaluatable(node)
                ? State.CreateEvaluatable(
                    typeof(MemberExpression),
                    containsCapturedVariable: node.Member is not FieldInfo { IsInitOnly: true })
                : State.NoEvaluatability;
            return node;
        }

        var expression = Visit(node.Expression, out _state);

        if (_state.IsEvaluatable)
        {
            // If the query contains a captured variable that's a nested IQueryable, inline it into the main query.
            // Note that we do this only for IQueryable; evaluation of a terminating operator up the call chain would cause us to execute
            // the query and do another roundtrip.
            // Note that we only do this when the MemberExpression is typed as IQueryable/IOrderedQueryable; this notably excludes
            // DbSet captured variables integrated directly into the query, as that also evaluates e.g. context.Order in
            // context.Order.FromSql(), which fails.
            if (node.Type.IsConstructedGenericType
                && node.Type.GetGenericTypeDefinition() is var genericTypeDefinition
                && (genericTypeDefinition == typeof(IQueryable<>) || genericTypeDefinition == typeof(IOrderedQueryable<>))
                && Evaluate(node) is IQueryable queryable)
            {
                return Visit(queryable.Expression);
            }

            if (IsGenerallyEvaluatable(node))
            {
                // Note that any evaluatable MemberExpression is treated as a captured variable.
                _state = State.CreateEvaluatable(typeof(MemberExpression), containsCapturedVariable: true);
                return node.Update(expression);
            }

            expression = ProcessEvaluatableRoot(expression, ref _state);
        }

        if (_state.ContainsEvaluatable && _calculatingPath)
        {
            _state = State.CreateContainsEvaluatable(
                typeof(MemberExpression),
                [_state.Path! with { PathFromParent = static e => Property(e, nameof(MemberExpression.Expression)) }]);
        }

        return node.Update(expression);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitMethodCall(MethodCallExpression node)
    {
        var method = node.Method;

        // Handle some special, well-known functions
        // If this is a call to EF.Constant(), or EF.Parameter(), then examine the operand; if it isn't evaluatable (i.e. contains a
        // reference to a database table), throw immediately. Otherwise, evaluate the operand (either as a constant or as a parameter) and
        // return that.
        if (method.DeclaringType == typeof(EF))
        {
            switch (method.Name)
            {
                case nameof(EF.Constant):
                {
                    if (_calculatingPath)
                    {
                        throw new InvalidOperationException(CoreStrings.EFConstantNotSupportedInPrecompiledQueries);
                    }

                    if (!_parameterize && !_generateContextAccessors)
                    {
                        throw new InvalidOperationException(CoreStrings.EFMethodNotSupportedInCompiledQueries("EF.Constant<T>"));
                    }

                    var argument = Visit(node.Arguments[0], out var argumentState);

                    if (!argumentState.IsEvaluatable)
                    {
                        throw new InvalidOperationException(CoreStrings.EFMethodWithNonEvaluatableArgument("EF.Constant<T>"));
                    }

                    // Even EF.Constant will be parameter here.
                    // To have a query cache hit, the constantization will happen later in pipeline.
                    argumentState = argumentState with { StateType = StateType.EvaluatableWithCapturedVariable };
                    var evaluatedArgument = ProcessEvaluatableRoot(argument, ref argumentState, forceEvaluation: true);
                    if (!_parameterize && evaluatedArgument is not QueryParameterExpression)
                    {
                        throw new InvalidOperationException(CoreStrings.EFMethodNotSupportedInCompiledQueries("EF.Constant<T>"));
                    }

                    _state = argumentState;
                    return Call(method, evaluatedArgument);
                }

                case nameof(EF.Parameter):
                {
                    return HandleParameter(node, "EF.Parameter<T>");
                }
            }
        }

        // EF.MultipleParameters is defined in Relational, hence the hardcoded values here.
        if (method is { Name: "MultipleParameters", DeclaringType.FullName: "Microsoft.EntityFrameworkCore.EFExtensions" })
        {
            return HandleParameter(node, "EF.MultipleParameters<T>");
        }

        // .NET 10 made changes to overload resolution to prefer Span-based overloads when those exist ("first-class spans").
        // Unfortunately, the LINQ interpreter does not support ref structs, so we rewrite e.g. MemoryExtensions.Contains to
        // Enumerable.Contains here. See https://github.com/dotnet/runtime/issues/109757,.
        if (method.DeclaringType == typeof(MemoryExtensions))
        {
            switch (method.Name)
            {
                // Note that MemoryExtensions.Contains has an optional 3rd ComparisonType parameter; we only match when
                // it's null.
                case nameof(MemoryExtensions.Contains)
                    when node.Arguments is [var spanArg, var valueArg, ..]
                    && (node.Arguments.Count is 2
                        || (node.Arguments.Count is 3 && node.Arguments[2] is ConstantExpression { Value: null }))
                    && TryUnwrapSpanImplicitCast(spanArg, out var unwrappedSpanArg):
                {
                    return VisitSpanRewrite(
                        Call(
                            EnumerableMethods.Contains.MakeGenericMethod(node.Method.GetGenericArguments()[0]),
                            unwrappedSpanArg, valueArg), 0);
                }

                // Note that MemoryExtensions.Min/Max have an overload taking an IComparer<T>; we only match the
                // overload taking just the span.
                case nameof(MemoryExtensions.Min)
                    when node.Arguments is [var spanArg]
                    && TryUnwrapSpanImplicitCast(spanArg, out var unwrappedSpanArg):
                {
                    var elementType = node.Method.GetGenericArguments()[0];
                    var enumerableMin = EnumerableMethods.GetMinWithoutSelector(elementType);
                    return VisitSpanRewrite(
                        Call(
                            enumerableMin.IsGenericMethodDefinition ? enumerableMin.MakeGenericMethod(elementType) : enumerableMin,
                            unwrappedSpanArg), 0);
                }

                case nameof(MemoryExtensions.Max)
                    when node.Arguments is [var spanArg]
                    && TryUnwrapSpanImplicitCast(spanArg, out var unwrappedSpanArg):
                {
                    var elementType = node.Method.GetGenericArguments()[0];
                    var enumerableMax = EnumerableMethods.GetMaxWithoutSelector(elementType);
                    return VisitSpanRewrite(
                        Call(
                            enumerableMax.IsGenericMethodDefinition ? enumerableMax.MakeGenericMethod(elementType) : enumerableMax,
                            unwrappedSpanArg), 0);
                }

                case nameof(MemoryExtensions.SequenceEqual)
                    when node.Arguments is [var spanArg, var otherArg]
                    && TryUnwrapSpanImplicitCast(spanArg, out var unwrappedSpanArg)
                    && TryUnwrapSpanImplicitCast(otherArg, out var unwrappedOtherArg):
                    return VisitSpanRewrite(
                        Call(
                            EnumerableMethods.SequenceEqual.MakeGenericMethod(node.Method.GetGenericArguments()[0]),
                            unwrappedSpanArg, unwrappedOtherArg), 0, 1);

                // .NET 11 added Min/Max Span overloads; rewrite to Enumerable.Min/Max.
                case "Min"
                    when node.Arguments is [var spanArg]
                    && TryUnwrapSpanImplicitCast(spanArg, out var unwrappedSpanArg):
                {
                    var elementType = node.Method.ReturnType;
                    var enumerableMin = EnumerableMethods.GetMinWithoutSelector(elementType);

                    if (enumerableMin.IsGenericMethodDefinition)
                    {
                        enumerableMin = enumerableMin.MakeGenericMethod(elementType);
                    }

                    return VisitSpanRewrite(Call(enumerableMin, unwrappedSpanArg), 0);
                }

                case "Max"
                    when node.Arguments is [var spanArg]
                    && TryUnwrapSpanImplicitCast(spanArg, out var unwrappedSpanArg):
                {
                    var elementType = node.Method.ReturnType;
                    var enumerableMax = EnumerableMethods.GetMaxWithoutSelector(elementType);

                    if (enumerableMax.IsGenericMethodDefinition)
                    {
                        enumerableMax = enumerableMax.MakeGenericMethod(elementType);
                    }

                    return VisitSpanRewrite(Call(enumerableMax, unwrappedSpanArg), 0);
                }
            }

            Expression VisitSpanRewrite(Expression rewritten, int spanArgumentIndex, int secondSpanArgumentIndex = -1)
            {
                var result = Visit(rewritten);
                if (_calculatingPath && _state.Path is { Children: { } children } path)
                {
                    var probe = Parameter(typeof(MethodCallExpression));
                    _state = _state with
                    {
                        Path = path with
                        {
                            Children = children.Select(
                                child => child.PathFromParent!(probe) is MethodCallExpression
                                    { Arguments: [ConstantExpression { Value: int index }] }
                                    && (index == spanArgumentIndex || index == secondSpanArgumentIndex)
                                        ? child with
                                        {
                                            PathFromParent = e => Call(
                                                Property(
                                                    Convert(child.PathFromParent!(e), typeof(MethodCallExpression)),
                                                    nameof(MethodCallExpression.Arguments)),
                                                ReadOnlyCollectionIndexerGetter,
                                                Constant(0))
                                        }
                                        : child).ToArray()
                        }
                    };
                }

                return result;
            }

            static bool TryUnwrapSpanImplicitCast(Expression expression, [NotNullWhen(true)] out Expression? result)
            {
                switch (expression)
                {
                    case MethodCallExpression
                    {
                        Method: { Name: "op_Implicit", DeclaringType: { IsGenericType: true } implicitCastDeclaringType },
                        Arguments: [var unwrapped]
                    } when implicitCastDeclaringType.GetGenericTypeDefinition() is var genericTypeDefinition
                        && (genericTypeDefinition == typeof(Span<>) || genericTypeDefinition == typeof(ReadOnlySpan<>)):
                    {
                        result = unwrapped;
                        return true;
                    }

                    default:
                        result = null;
                        return false;
                }
            }
        }

        // Regular/arbitrary method handling from here on

        // First, visit the object and all arguments, saving states as well
        var @object = Visit(node.Object, out var objectState);
        var state = objectState.StateType;
        var arguments = Visit(node.Arguments, ref state, out var argumentStates);

        // The following identifies Select(), and its lambda parameters in a special list which allows us to evaluate them.
        if (method.DeclaringType == typeof(Enumerable)
            && method.Name == nameof(Enumerable.Select)
            && argumentStates[0].IsEvaluatable
            && node.Arguments[1] is LambdaExpression lambda)
        {
            foreach (var parameter in lambda.Parameters)
            {
                _evaluatableParameters.Add(parameter);
            }

            // Revisit with the updated _evaluatableParameters.
            StateArrayPool.Return(argumentStates);
            state = objectState.StateType;
            arguments = Visit(node.Arguments, ref state, out argumentStates);
        }

        // We've visited everything and know all the states.
        switch (state)
        {
            case StateType.NoEvaluatability:
                _state = State.NoEvaluatability;
                break;

            case StateType.EvaluatableWithCapturedVariable or StateType.EvaluatableWithoutCapturedVariable or StateType.Unknown:
                if (IsGenerallyEvaluatable(node))
                {
                    _state = State.CreateEvaluatable(typeof(MethodCallExpression), state is StateType.EvaluatableWithCapturedVariable);
                    break;
                }

                goto case StateType.ContainsEvaluatable;

            case StateType.ContainsEvaluatable:
                List<PathNode>? children = null;

                if (objectState.IsEvaluatable)
                {
                    @object = ProcessEvaluatableRoot(@object, ref objectState);
                }

                if (objectState.ContainsEvaluatable && _calculatingPath)
                {
                    children = [objectState.Path! with { PathFromParent = static e => Property(e, nameof(MethodCallExpression.Object)) }];
                }

                // To support [NotParameterized] and indexer method arguments - which force evaluation as constant - go over the parameters
                // and modify the states as needed
                ParameterInfo[]? parameters = null;
                for (var i = 0; i < node.Arguments.Count; i++)
                {
                    var argumentState = argumentStates[i];

                    if (argumentState.IsEvaluatable)
                    {
                        parameters ??= node.Method.GetParameters();
                        if (!IsParameterParameterizable(node.Method, parameters[i]))
                        {
                            if (argumentState.StateType is StateType.EvaluatableWithCapturedVariable && _precompiledQuery)
                            {
                                throw new InvalidOperationException(
                                    CoreStrings.NotParameterizedAttributeWithNonConstantNotSupportedInPrecompiledQueries(
                                        parameters[i].Name,
                                        method.Name));
                            }

                            argumentStates[i] = argumentState with
                            {
                                StateType = StateType.EvaluatableWithoutCapturedVariable,
                                ForceConstantization = true
                            };
                        }
                    }
                }

                arguments = EvaluateList(
                    ((IReadOnlyList<Expression>?)arguments) ?? node.Arguments,
                    argumentStates,
                    ref children,
                    static i => e =>
                        Call(
                            Property(e, nameof(MethodCallExpression.Arguments)),
                            ReadOnlyCollectionIndexerGetter,
                            arguments: [Constant(i)]));

                _state = children is null
                    ? State.NoEvaluatability
                    : State.CreateContainsEvaluatable(typeof(MethodCallExpression), children);
                break;

            default:
                throw new UnreachableException();
        }

        StateArrayPool.Return(argumentStates);

        var finalArguments = ((IReadOnlyList<Expression>?)arguments) ?? node.Arguments;

        // Evaluating a DbSet-typed argument inlines its query root, which is typed IQueryable<T>
        // rather than DbSet<T> (see the IQueryable case in ProcessEvaluatableRoot). That is what we
        // want for e.g. Queryable.Count(IQueryable<T>), but it cannot be rebuilt into a method whose
        // parameter is declared DbSet<T> -- FromSql and the SQL Server temporal operators are the
        // notable cases -- and Update would throw ArgumentException. VisitMember already declines to
        // inline DbSet-typed members for this reason, but that guard is bypassed when the parent
        // processes the member as an evaluatable root instead. Keep the original argument in that
        // case: a query root needs no inlining, it already is the root.
        ParameterInfo[]? finalParameters = null;
        for (var i = 0; i < finalArguments.Count; i++)
        {
            if (!ReferenceEquals(finalArguments[i], node.Arguments[i]))
            {
                finalParameters ??= node.Method.GetParameters();
                var parameterType = finalParameters[i].ParameterType;
                if (parameterType.IsConstructedGenericType
                    && parameterType.GetGenericTypeDefinition() == typeof(DbSet<>)
                    && !parameterType.IsAssignableFrom(finalArguments[i].Type)
                    && parameterType.IsAssignableFrom(node.Arguments[i].Type))
                {
                    if (finalArguments is not List<Expression> mutableArguments)
                    {
                        mutableArguments = finalArguments.ToList();
                        finalArguments = mutableArguments;
                    }

                    mutableArguments[i] = node.Arguments[i];
                }
            }
        }

        return node.Update(@object, finalArguments);

        Expression HandleParameter(MethodCallExpression methodCall, string methodName)
        {
            if (!_parameterize && !_generateContextAccessors)
            {
                throw new InvalidOperationException(CoreStrings.EFMethodNotSupportedInCompiledQueries(methodName));
            }

            var argument = Visit(methodCall.Arguments[0], out var argumentState);

            if (!argumentState.IsEvaluatable)
            {
                throw new InvalidOperationException(CoreStrings.EFMethodWithNonEvaluatableArgument(methodName));
            }

            argumentState = argumentState with { StateType = StateType.EvaluatableWithCapturedVariable };
            var evaluatedArgument = ProcessEvaluatableRoot(argument, ref argumentState, forceEvaluation: true);
            if (!_parameterize && evaluatedArgument is not QueryParameterExpression)
            {
                throw new InvalidOperationException(CoreStrings.EFMethodNotSupportedInCompiledQueries(methodName));
            }

            _state = _calculatingPath && argumentState.Path is { } path
                ? State.CreateContainsEvaluatable(
                    typeof(MethodCallExpression),
                    [path with
                    {
                        PathFromParent = static e => Call(
                            Property(e, nameof(MethodCallExpression.Arguments)),
                            ReadOnlyCollectionIndexerGetter,
                            Constant(0))
                    }])
                : argumentState;
            return Call(methodCall.Method, evaluatedArgument);
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitNewArray(NewArrayExpression node)
    {
        StateType state = default;
        var expressions = Visit(node.Expressions, ref state, out var expressionStates, poolExpressionStates: false);

        switch (state)
        {
            case StateType.NoEvaluatability:
                _state = State.NoEvaluatability;
                break;

            case StateType.EvaluatableWithCapturedVariable or StateType.EvaluatableWithoutCapturedVariable or StateType.Unknown:
            {
                if (IsGenerallyEvaluatable(node))
                {
                    // Avoid allocating for the notEvaluatableAsRootHandler closure below unless we actually end up in the evaluatable case
                    var (newArray2, expressions2, expressionStates2) = (node, expressions, expressionStates);
                    _state = State.CreateEvaluatable(
                        typeof(NewExpression),
                        state is StateType.EvaluatableWithCapturedVariable,
                        // See note below on EvaluateChildren
                        notEvaluatableAsRootHandler: () => EvaluateChildren(newArray2, expressions2, expressionStates2));
                    break;
                }

                goto case StateType.ContainsEvaluatable;
            }

            case StateType.ContainsEvaluatable:
                return EvaluateChildren(node, expressions, expressionStates);

            default:
                throw new UnreachableException();
        }

        return node.Update(((IReadOnlyList<Expression>?)expressions) ?? node.Expressions);

        // We don't parameterize NewArrayExpression when its an evaluatable root, since we want to allow translating new[] { x, y } to
        // e.g. IN (x, y) rather than parameterizing the whole thing. But bubble up the evaluatable state so it may get evaluated at a
        // higher level.
        // To support that, when the NewArrayExpression is evaluatable, we include a nonEvaluatableAsRootHandler lambda in the returned
        // state, which gets invoked up the stack, calling this method. This evaluates the NewArrayExpression's children, but not the
        // NewArrayExpression.
        NewArrayExpression EvaluateChildren(NewArrayExpression newArray, Expression[]? expressions, State[] expressionStates)
        {
            List<PathNode>? children = null;

            expressions = EvaluateList(
                ((IReadOnlyList<Expression>?)expressions) ?? newArray.Expressions,
                expressionStates,
                ref children,
                i => e => Call(
                    Property(e, nameof(NewArrayExpression.Expressions)),
                    ReadOnlyCollectionIndexerGetter,
                    arguments: [Constant(i)]));

            _state = children is null
                ? State.NoEvaluatability
                : State.CreateContainsEvaluatable(typeof(NewArrayExpression), children);

            return newArray.Update(((IReadOnlyList<Expression>?)expressions) ?? newArray.Expressions);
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
        StateType state = default;
        var arguments = Visit(node.Arguments, ref state, out var argumentStates, poolExpressionStates: false);

        switch (state)
        {
            case StateType.NoEvaluatability:
                _state = State.NoEvaluatability;
                break;

            case StateType.EvaluatableWithCapturedVariable or StateType.EvaluatableWithoutCapturedVariable or StateType.Unknown:
            {
                if (IsGenerallyEvaluatable(node))
                {
                    // Avoid allocating for the notEvaluatableAsRootHandler closure below unless we actually end up in the evaluatable case
                    var (new2, arguments2, argumentStates2) = (node, arguments, argumentStates);
                    _state = State.CreateEvaluatable(
                        typeof(NewExpression),
                        state is StateType.EvaluatableWithCapturedVariable,
                        // See note below on EvaluateChildren
                        notEvaluatableAsRootHandler: () => EvaluateChildren(new2, arguments2, argumentStates2));
                    break;
                }

                goto case StateType.ContainsEvaluatable;
            }

            case StateType.ContainsEvaluatable:
                return EvaluateChildren(node, arguments, argumentStates);

            default:
                throw new UnreachableException();
        }

        return node.Update(((IReadOnlyList<Expression>?)arguments) ?? node.Arguments);

        // Although we allow NewExpression to be evaluated within larger tree fragments, we don't constantize them when they're the
        // evaluatable root, since that would embed arbitrary user type instances in our shaper.
        // To support that, when the NewExpression is evaluatable, we include a nonEvaluatableAsRootHandler lambda in the returned state,
        // which gets invoked up the stack, calling this method. This evaluates the NewExpression's children, but not the NewExpression.
        NewExpression EvaluateChildren(NewExpression @new, Expression[]? arguments, State[] argumentStates)
        {
            List<PathNode>? children = null;

            arguments = EvaluateList(
                ((IReadOnlyList<Expression>?)arguments) ?? @new.Arguments,
                argumentStates,
                ref children,
                i => e => Call(
                    Property(e, nameof(NewExpression.Arguments)),
                    ReadOnlyCollectionIndexerGetter,
                    arguments: [Constant(i)]));

            _state = children is null
                ? State.NoEvaluatability
                : State.CreateContainsEvaluatable(typeof(NewExpression), children);

            return @new.Update(((IReadOnlyList<Expression>?)arguments) ?? @new.Arguments);
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitParameter(ParameterExpression node)
    {
        // ParameterExpressions are lambda parameters, which are not evaluatable unless they are part of an evaluatable lambda;
        // see the Enumerable.Select handling in VisitMethodCall. Even then, a parameter can only be evaluated as part of that
        // larger lambda fragment, and never as an evaluatable root - see TryHandleNonEvaluatableAsRoot below.
        if (_evaluatableParameters.Contains(node))
        {
            var capturedParameterExpression = node;
            _state = State.CreateEvaluatable(
                typeof(ParameterExpression),
                containsCapturedVariable: false,
                notEvaluatableAsRootHandler: () =>
                {
                    _state = State.NoEvaluatability;
                    return capturedParameterExpression;
                });
        }
        else
        {
            _state = State.NoEvaluatability;
        }

        return node;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitTypeBinary(TypeBinaryExpression node)
    {
        var expression = Visit(node.Expression, out _state);

        if (_state.IsEvaluatable)
        {
            if (IsGenerallyEvaluatable(node))
            {
                _state = State.CreateEvaluatable(typeof(TypeBinaryExpression), _state.ContainsCapturedVariable);
                return node.Update(expression);
            }

            expression = ProcessEvaluatableRoot(expression, ref _state);
        }

        if (_state.ContainsEvaluatable && _calculatingPath)
        {
            _state = State.CreateContainsEvaluatable(
                typeof(TypeBinaryExpression),
                [_state.Path! with { PathFromParent = static e => Property(e, nameof(TypeBinaryExpression.Expression)) }]);
        }

        return node.Update(expression);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitMemberInit(MemberInitExpression node)
    {
        var @new = (NewExpression)Visit(node.NewExpression, out var newState);
        var state = newState.StateType;
        var bindings = Visit(node.Bindings, VisitMemberBinding, ref state, out var bindingStates, poolExpressionStates: false);

        switch (state)
        {
            case StateType.NoEvaluatability:
                _state = State.NoEvaluatability;
                break;

            case StateType.EvaluatableWithCapturedVariable or StateType.EvaluatableWithoutCapturedVariable or StateType.Unknown:
            {
                if (IsGenerallyEvaluatable(node))
                {
                    // Avoid allocating for the notEvaluatableAsRootHandler closure below unless we actually end up in the evaluatable case
                    var (memberInit2, new2, newState2, bindings2, bindingStates2) = (node, @new, newState, bindings, bindingStates);
                    _state = State.CreateEvaluatable(
                        typeof(MemberInitExpression),
                        state is StateType.EvaluatableWithCapturedVariable,
                        notEvaluatableAsRootHandler: () => EvaluateChildren(memberInit2, new2, newState2, bindings2, bindingStates2));
                    break;
                }

                goto case StateType.ContainsEvaluatable;
            }

            case StateType.ContainsEvaluatable:
                return EvaluateChildren(node, @new, newState, bindings, bindingStates);

            default:
                throw new UnreachableException();
        }

        return node.Update(@new, ((IReadOnlyList<MemberBinding>?)bindings) ?? node.Bindings);

        // Although we allow MemberInitExpression to be evaluated within larger tree fragments, we don't constantize them when they're the
        // evaluatable root, since that would embed arbitrary user type instances in our shaper.
        // To support that, when the MemberInitExpression is evaluatable, we include a nonEvaluatableAsRootHandler lambda in the returned
        // state, which gets invoked up the stack, calling this method. This evaluates the MemberInitExpression's children, but not the
        // MemberInitExpression.
        MemberInitExpression EvaluateChildren(
            MemberInitExpression memberInit,
            NewExpression @new,
            State newState,
            MemberBinding[]? bindings,
            State[] bindingStates)
        {
            // If the NewExpression is evaluatable but one of the bindings isn't, we can't evaluate only the NewExpression
            // (MemberInitExpression requires a NewExpression and doesn't accept ParameterException). However, we may still need to
            // evaluate constructor arguments in the NewExpression.
            if (newState.IsEvaluatable)
            {
                @new = (NewExpression)newState.NotEvaluatableAsRootHandler!();
            }

            List<PathNode>? children = null;

            if (newState.ContainsEvaluatable && _calculatingPath)
            {
                children =
                [
                    newState.Path! with { PathFromParent = static e => Property(e, nameof(MemberInitExpression.NewExpression)) }
                ];
            }

            for (var i = 0; i < memberInit.Bindings.Count; i++)
            {
                var bindingState = bindingStates[i];

                if (bindingState.IsEvaluatable)
                {
                    bindings ??= memberInit.Bindings.ToArray();
                    var binding = (MemberAssignment)bindings[i];
                    bindings[i] = binding.Update(ProcessEvaluatableRoot(binding.Expression, ref bindingState));
                    bindingStates[i] = bindingState;
                }

                if (bindingState.ContainsEvaluatable && _calculatingPath)
                {
                    children ??= [];
                    var index = i; // i gets mutated so make a copy for capturing below
                    children.Add(
                        bindingState.Path! with
                        {
                            PathFromParent = e =>
                                Property(
                                    Convert(
                                        Call(
                                            Property(e, nameof(MemberInitExpression.Bindings)),
                                            ReadOnlyMemberBindingCollectionIndexerGetter,
                                            arguments: [Constant(index)]), typeof(MemberAssignment)),
                                    MemberAssignmentExpressionProperty)
                        });
                }
            }

            _state = children is null
                ? State.NoEvaluatability
                : State.CreateContainsEvaluatable(typeof(MemberInitExpression), children);

            return memberInit.Update(@new, ((IReadOnlyList<MemberBinding>?)bindings) ?? memberInit.Bindings);
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitListInit(ListInitExpression node)
    {
        // First, visit the NewExpression and all initializers, saving states as well
        var @new = (NewExpression)Visit(node.NewExpression, out var newState);
        var state = newState.StateType;
        var initializers = node.Initializers;
        var initializerArgumentStates = new State[node.Initializers.Count][];

        IReadOnlyList<Expression>[]? visitedInitializersArguments = null;

        for (var i = 0; i < initializers.Count; i++)
        {
            var initializer = initializers[i];

            var visitedArguments = Visit(initializer.Arguments, ref state, out var argumentStates);
            if (visitedArguments is not null)
            {
                if (visitedInitializersArguments is null)
                {
                    visitedInitializersArguments = new IReadOnlyList<Expression>[initializers.Count];
                    for (var j = 0; j < i; j++)
                    {
                        visitedInitializersArguments[j] = initializers[j].Arguments;
                    }
                }
            }

            visitedInitializersArguments?[i] = (IReadOnlyList<Expression>?)visitedArguments ?? initializer.Arguments;

            initializerArgumentStates[i] = argumentStates;
        }

        // We've visited everything and have both our aggregate state, and the states of all initializer expressions.
        switch (state)
        {
            case StateType.NoEvaluatability:
                _state = State.NoEvaluatability;
                break;

            case StateType.EvaluatableWithCapturedVariable or StateType.EvaluatableWithoutCapturedVariable or StateType.Unknown:
                if (IsGenerallyEvaluatable(node))
                {
                    _state = State.CreateEvaluatable(typeof(ListInitExpression), state is StateType.EvaluatableWithCapturedVariable);
                    break;
                }

                goto case StateType.ContainsEvaluatable;

            case StateType.ContainsEvaluatable:
                // If the NewExpression is evaluatable but one of the bindings isn't, we can't evaluate only the NewExpression
                // (ListInitExpression requires a NewExpression and doesn't accept ParameterException). However, we may still need to
                // evaluate constructor arguments in the NewExpression.
                if (newState.IsEvaluatable)
                {
                    @new = (NewExpression)newState.NotEvaluatableAsRootHandler!();
                }

                List<PathNode>? children = null;

                if (newState.ContainsEvaluatable)
                {
                    children =
                    [
                        newState.Path! with { PathFromParent = static e => Property(e, nameof(ListInitExpression.NewExpression)) }
                    ];
                }

                for (var i = 0; i < initializers.Count; i++)
                {
                    var initializer = initializers[i];

                    // listInit.Initializers[0].Arguments[1]
                    var initializerIndex = i;
                    var visitedArguments = EvaluateList(
                        visitedInitializersArguments is null
                            ? initializer.Arguments
                            : visitedInitializersArguments[i],
                        initializerArgumentStates[i],
                        ref children,
                        j => e =>
                            Call(
                                Property(
                                    Call(
                                        Property(e, nameof(ListInitExpression.Initializers)),
                                        ReadOnlyElementInitCollectionIndexerGetter,
                                        arguments: [Constant(initializerIndex)]),
                                    nameof(ElementInit.Arguments)),
                                ReadOnlyCollectionIndexerGetter,
                                arguments: [Constant(j)]));

                    if (visitedArguments is not null && visitedInitializersArguments is null)
                    {
                        visitedInitializersArguments = new IReadOnlyList<Expression>[initializers.Count];
                        // we need to fill complete array - not only up to i
                        // because next iteration will access visitedInitializersArguments
                        for (var j = 0; j < initializers.Count; j++)
                        {
                            visitedInitializersArguments[j] = initializers[j].Arguments;
                        }
                    }

                    visitedInitializersArguments?[i] = (IReadOnlyList<Expression>?)visitedArguments ?? initializer.Arguments;
                }

                _state = children is null
                    ? State.NoEvaluatability
                    : State.CreateContainsEvaluatable(typeof(ListInitExpression), children);
                break;

            default:
                throw new UnreachableException();
        }

        foreach (var argumentState in initializerArgumentStates)
        {
            StateArrayPool.Return(argumentState);
        }

        if (visitedInitializersArguments is null)
        {
            return node.Update(@new, node.Initializers);
        }

        var visitedInitializers = new ElementInit[initializers.Count];
        for (var i = 0; i < visitedInitializersArguments.Length; i++)
        {
            visitedInitializers[i] = initializers[i].Update(visitedInitializersArguments[i]);
        }

        return node.Update(@new, visitedInitializers);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitUnary(UnaryExpression node)
    {
        var operand = Visit(node.Operand, out var operandState);

        switch (operandState.StateType)
        {
            case StateType.NoEvaluatability:
                _state = State.NoEvaluatability;
                break;

            case StateType.EvaluatableWithCapturedVariable or StateType.EvaluatableWithoutCapturedVariable or StateType.Unknown:
            {
                if (IsGenerallyEvaluatable(node))
                {
                    // Avoid allocating for the notEvaluatableAsRootHandler closure below unless we actually end up in the evaluatable case
                    var (unary2, operand2, operandState2) = (node, operand, operandState);
                    _state = State.CreateEvaluatable(
                        typeof(UnaryExpression),
                        _state.ContainsCapturedVariable,
                        // See note below on EvaluateChildren
                        notEvaluatableAsRootHandler: () => EvaluateOperand(unary2, operand2, operandState2));
                    break;
                }

                goto case StateType.ContainsEvaluatable;
            }

            case StateType.ContainsEvaluatable:
                return EvaluateOperand(node, operand, operandState);

            default:
                throw new UnreachableException();
        }

        return node.Update(operand);

        // There are some cases of Convert nodes which we shouldn't evaluate when they're at the top of an evaluatable root (but can
        // evaluate when they're part of a larger fragment).
        // To support that, when the UnaryExpression is evaluatable, we include a nonEvaluatableAsRootHandler lambda in the returned state,
        // which gets invoked up the stack, calling this method. This evaluates the UnaryExpression's operand, but not the UnaryExpression.
        UnaryExpression EvaluateOperand(UnaryExpression unary, Expression operand, State operandState)
        {
            if (operandState.IsEvaluatable)
            {
                operand = ProcessEvaluatableRoot(operand, ref operandState);
            }

            _state = operandState.ContainsEvaluatable && _calculatingPath
                ? State.CreateContainsEvaluatable(
                    typeof(UnaryExpression),
                    [operandState.Path! with { PathFromParent = static e => Property(e, nameof(UnaryExpression.Operand)) }])
                : State.NoEvaluatability;

            return unary.Update(operand);
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override ElementInit VisitElementInit(ElementInit node)
        => throw new UnreachableException(); // Handled in VisitListInit

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override MemberListBinding VisitMemberListBinding(MemberListBinding node)
        => throw new InvalidOperationException(CoreStrings.MemberListBindingNotSupported);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override MemberMemberBinding VisitMemberMemberBinding(MemberMemberBinding node)
        => throw new InvalidOperationException(CoreStrings.MemberMemberBindingNotSupported);

    #endregion Visitation implementations

    #region Unsupported node types

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitBlock(BlockExpression node)
        => throw new NotSupportedException();

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override CatchBlock VisitCatchBlock(CatchBlock node)
        => throw new NotSupportedException();

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitDebugInfo(DebugInfoExpression node)
        => throw new NotSupportedException();

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitDynamic(DynamicExpression node)
        => throw new NotSupportedException();

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitGoto(GotoExpression node)
        => throw new NotSupportedException();

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override LabelTarget VisitLabelTarget(LabelTarget? node)
        => throw new NotSupportedException();

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitLabel(LabelExpression node)
        => throw new NotSupportedException();

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitLoop(LoopExpression node)
        => throw new NotSupportedException();

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitRuntimeVariables(RuntimeVariablesExpression node)
        => throw new NotSupportedException();

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitSwitch(SwitchExpression node)
        => throw new NotSupportedException();

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override SwitchCase VisitSwitchCase(SwitchCase node)
        => throw new NotSupportedException();

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitTry(TryExpression node)
        => throw new NotSupportedException();

    #endregion Unsupported node types

    private static StateType CombineStateTypes(StateType stateType1, StateType stateType2)
        => (stateType1, stateType2) switch
        {
            (StateType.Unknown, var s) => s,
            (var s, StateType.Unknown) => s,

            (StateType.NoEvaluatability, StateType.NoEvaluatability) => StateType.NoEvaluatability,

            (StateType.EvaluatableWithoutCapturedVariable, StateType.EvaluatableWithoutCapturedVariable)
                => StateType.EvaluatableWithoutCapturedVariable,

            (StateType.EvaluatableWithCapturedVariable,
                StateType.EvaluatableWithCapturedVariable or StateType.EvaluatableWithoutCapturedVariable)
                or
                (StateType.EvaluatableWithCapturedVariable or StateType.EvaluatableWithoutCapturedVariable,
                StateType.EvaluatableWithCapturedVariable)
                => StateType.EvaluatableWithCapturedVariable,

            _ => StateType.ContainsEvaluatable
        };

    private Expression[]? Visit(
        ReadOnlyCollection<Expression> expressions,
        ref StateType aggregateStateType,
        out State[] expressionStates,
        bool poolExpressionStates = true)
        => Visit(expressions, Visit, ref aggregateStateType, out expressionStates, poolExpressionStates);

    // This follows the ExpressionVisitor.Visit(ReadOnlyCollection<T>) pattern.
    private T[]? Visit<T>(
        ReadOnlyCollection<T> expressions,
        Func<T, T> elementVisitor,
        ref StateType aggregateStateType,
        out State[] expressionStates,
        bool poolExpressionStates = true)
    {
        if (expressions.Count == 0)
        {
            aggregateStateType = CombineStateTypes(aggregateStateType, StateType.EvaluatableWithoutCapturedVariable);
            expressionStates = [];
            return null;
        }

        // In the normal case, the array for containing the expression states is pooled - we allocate it here and return it in the calling
        // function at the end of processing.
        // However, we have cases where a node is evaluatable, but not as an evaluatable root (e.g. NewExpression, NewArrayExpression - see
        // e.g. VisitNewExpression for more details). In these cases we return Evaluatable state, but with a "NotEvaluatableAsRootHandler"
        // that allows evaluating the node's children up the stack in case it's the root. The state array must continue living for that case
        // even once VisitNew returns, as the callback may be called later and needs to access the states. But the callback may also never
        // be called (if the NewExpression isn't a root, but rather part of a larger evaluatable fragment).
        // So we lack an easy place to return the array to the pool, and refrain from pooling it for that case (at least for now).
        expressionStates = poolExpressionStates ? StateArrayPool.Rent(expressions.Count) : new State[expressions.Count];

        T[]? newExpressions = null;
        for (var i = 0; i < expressions.Count; i++)
        {
            var oldExpression = expressions[i];
            var newExpression = elementVisitor(oldExpression);
            var expressionState = _state;

            if (!ReferenceEquals(newExpression, oldExpression) && newExpressions is null)
            {
                newExpressions = new T[expressions.Count];
                for (var j = 0; j < i; j++)
                {
                    newExpressions[j] = expressions[j];
                }
            }

            newExpressions?[i] = newExpression;

            expressionStates[i] = expressionState;

            aggregateStateType = CombineStateTypes(aggregateStateType, expressionState.StateType);
        }

        return newExpressions;
    }

    private Expression[]? EvaluateList(
        IReadOnlyList<Expression> expressions,
        State[] expressionStates,
        ref List<PathNode>? children,
        Func<int, Func<Expression, Expression>> pathFromParentGenerator)
    {
        // This allows us to make in-place changes in the expression array when the previous visitation pass made modifications (and so
        // returned a mutable array). This removes an additional copy that would be needed.
        var visitedExpressions = expressions as Expression[];

        for (var i = 0; i < expressions.Count; i++)
        {
            var argumentState = expressionStates[i];
            if (argumentState.IsEvaluatable)
            {
                if (visitedExpressions is null)
                {
                    visitedExpressions = new Expression[expressions.Count];
                    for (var j = 0; j < i; j++)
                    {
                        visitedExpressions[j] = expressions[j];
                    }
                }

                visitedExpressions[i] = ProcessEvaluatableRoot(expressions[i], ref argumentState);
                expressionStates[i] = argumentState;
            }
            else
            {
                visitedExpressions?[i] = expressions[i];
            }

            if (argumentState.ContainsEvaluatable && _calculatingPath)
            {
                children ??= [];
                children.Add(argumentState.Path! with { PathFromParent = pathFromParentGenerator(i) });
            }
        }

        return visitedExpressions;
    }

    [return: NotNullIfNotNull(nameof(evaluatableRoot))]
    private Expression? ProcessEvaluatableRoot(Expression? evaluatableRoot, ref State state, bool forceEvaluation = false)
    {
        if (evaluatableRoot is null)
        {
            return null;
        }

        var evaluateAsParameter =
            // In some cases, constantization is forced by the context ([NotParameterized], EF.Constant)
            !state.ForceConstantization
            && _parameterize
            && (
                // If the nodes contains a captured variable somewhere within it, we evaluate as a parameter.
                state.ContainsCapturedVariable
                // We don't evaluate as constant if we're not inside a lambda, i.e. in a top-level operator. This is to make sure that
                // non-lambda arguments to e.g. Skip/Take are parameterized rather than evaluated as constant, since that would produce
                // different SQLs for each value.
                || !_inLambda);

        // Some nodes are evaluatable only as part of a larger subtree, and must not be evaluated as roots by themselves.
        // For example, new[] { x, y } should generally be preserved as an inline list, and a ParameterExpression made
        // evaluatable for an Enumerable.Select lambda is only bound inside that lambda. For these cases, the node's state
        // has a notEvaluatableAsRootHandler lambda, which evaluates children as needed or otherwise preserves the node
        // while setting the appropriate state, but does not evaluate the root itself.
        if (!forceEvaluation && TryHandleNonEvaluatableAsRoot(evaluatableRoot, state, evaluateAsParameter, out var result))
        {
            state = _state;
            return result;
        }

        var value = Evaluate(evaluatableRoot, ref evaluateAsParameter, out var parameterName, out var isContextAccessor);

        switch (value)
        {
            // If the query contains a nested IQueryable, e.g. Where(b => context.Blogs.Count()...), the context.Blogs parts gets
            // evaluated as a parameter; visit its expression tree instead.
            case IQueryable { Expression: var innerExpression }:
                return Visit(innerExpression);

            case Expression innerExpression when !isContextAccessor:
                return Visit(innerExpression);
        }

        if (evaluateAsParameter)
        {
            // Non-lambda arguments have already been evaluated to dummy constants during precompilation.
            // Equal dummy values do not imply that the runtime arguments are equal.
            if (!((_calculatingPath || _precompiledQuery) && evaluatableRoot is ConstantExpression)
                && _parameterizedValues.TryGetValue(evaluatableRoot, out var cachedQueryParameter))
            {
                // We're here when the same captured variable (or other fragment) is referenced more than once in the query; we want to
                // use the same query parameter rather than sending it twice.
                // Note that in path calculation (precompiled query), we don't have to do anything, as the path only needs to be returned
                // once.
                state = State.NoEvaluatability;
                return cachedQueryParameter;
            }

            if (_calculatingPath)
            {
                state = new State
                {
                    StateType = StateType.ContainsEvaluatable,
                    Path = new PathNode
                    {
                        ExpressionType = state.ExpressionType!,
                        ParameterName = parameterName,
                        Children = []
                    }
                };

                // We still maintain _parameterValues since later parameter names are generated based on already-populated names.
                _parameters.Add(parameterName, null);

                return evaluatableRoot;
            }

            // Regular parameter extraction mode; client-evaluate the subtree and replace it with a query parameter.
            state = State.NoEvaluatability;

            // TODO: #33508
            // TODO: This currently only knows about the NRT status of a directly captured variable, but not the NRT status of any
            // TODO: larger expression composed on top of a captured variable (e.g. Where(b => b.Name == foo + "Bla"))
            // TODO: This would require bubbling nullability information up the tree via State.
            var isNonNullableReferenceType =
                _precompiledQuery
                && !evaluatableRoot.Type.IsValueType
                && evaluatableRoot is MemberExpression { Member: IParameterNullabilityInfo { IsNonNullableReferenceType: true } };

            if (isContextAccessor && _registerContextAccessorParameter is not null)
            {
                parameterName = _registerContextAccessorParameter(parameterName, (LambdaExpression)value!);
            }
            else
            {
                _parameters.Add(parameterName, value);
            }

            return _parameterizedValues[evaluatableRoot] = new QueryParameterExpression(
                parameterName,
                evaluatableRoot.Type,
                translationMode: null,
                isNonNullableReferenceType);
        }

        // Evaluate as constant
        state = State.NoEvaluatability;

        // In precompilation mode, we don't care about constant evaluation since the expression tree itself isn't going to get used.
        // We only care about generating code for extracting captured variables, so ignore.
        if (_calculatingPath)
        {
            // TODO: EF.Constant is probably incompatible with precompilation, may need to throw (but not here, only from EF.Constant)
            return evaluatableRoot;
        }

        var constantExpression = ConvertIfNeeded(
            Constant(value, value is null ? evaluatableRoot.Type : value.GetType()),
            evaluatableRoot.Type);

        // ConvertIfNeeded calls Visit which may have modified _state; reset it since we've already evaluated this root as a constant.
        state = State.NoEvaluatability;

        return constantExpression;

        static bool TryHandleNonEvaluatableAsRoot(
            Expression root,
            State state,
            bool asParameter,
            [NotNullWhen(true)] out Expression? result)
        {
            switch (root)
            {
                // We don't parameterize NewArrayExpression when its an evaluatable root, since we want to allow translating new[] { x, y }
                // to e.g. IN (x, y) rather than parameterizing the whole thing. But bubble up the evaluatable state so it may get evaluated
                // at a higher level.
                case NewArrayExpression when asParameter:
                // We don't constantize NewExpression/MemberInitExpression since that would embed arbitrary user type instances in our
                // shaper.
                case NewExpression or MemberInitExpression when !asParameter:
                // There are some cases of Convert nodes which we shouldn't evaluate when they're at the top of an evaluatable root (but can
                // evaluate when they're part of a larger fragment).
                case UnaryExpression unary when PreserveConvertNode(unary):
                // Parameters made evaluatable for an Enumerable.Select lambda are only evaluatable inside that lambda, and attempting to
                // evaluate them as roots produces an unbound parameter.
                case ParameterExpression:
                    result = state.NotEvaluatableAsRootHandler!();
                    return true;

                default:
                    result = null;
                    return false;
            }

            static bool PreserveConvertNode(Expression expression)
            {
                if (expression is UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } unaryExpression)
                {
                    if (unaryExpression.Type == typeof(object)
                        || unaryExpression.Type == typeof(Enum)
                        || unaryExpression.Operand.Type.UnwrapNullableType().IsEnum)
                    {
                        return true;
                    }

                    var innerType = unaryExpression.Operand.Type.UnwrapNullableType();
                    return (unaryExpression.Type.UnwrapNullableType() == typeof(int)
                            && (innerType == typeof(byte)
                                || innerType == typeof(sbyte)
                                || innerType == typeof(char)
                                || innerType == typeof(short)
                                || innerType == typeof(ushort)))
                        || PreserveConvertNode(unaryExpression.Operand);
                }

                return false;
            }
        }
    }

    private object? Evaluate(Expression? expression)
    {
        var evaluateAsParameter = false;
        return Evaluate(expression, ref evaluateAsParameter, out _, out _);
    }

    private object? Evaluate(Expression? expression, out string parameterName)
    {
        var evaluateAsParameter = true;
        return Evaluate(expression, ref evaluateAsParameter, out parameterName, out _);
    }

    private object? Evaluate(Expression? expression, ref bool evaluateAsParameter, out string parameterName, out bool isContextAccessor)
    {
        var value = EvaluateCore(expression, ref evaluateAsParameter, out var tempParameterName, out isContextAccessor);

        if (!evaluateAsParameter)
        {
            parameterName = string.Empty;
            return value;
        }

        if (tempParameterName is null)
        {
            parameterName = "p";
        }
        else
        {
            parameterName = tempParameterName;

            // The VB compiler prefixes closure member names with $VB$Local_, remove that (#33150)
            if (parameterName.StartsWith("$VB$Local_", StringComparison.Ordinal))
            {
                parameterName = parameterName["$VB$Local_".Length..];
            }

            // In many databases, parameter names must start with a letter or underscore.
            // The same is true for C# variable names, from which we derive the parameter name, so in principle we shouldn't see an issue;
            // but just in case, prepend an underscore if the parameter name doesn't start with a letter or underscore.
            if (parameterName.Length > 0 && !char.IsLetter(parameterName[0]) && parameterName[0] != '_')
            {
                parameterName = "_" + parameterName;
            }

            // Just as a safety guard, if there's any problematic character in the name for any reason, fall back to "p".
            foreach (var c in parameterName)
            {
                if (!char.IsLetterOrDigit(c) && c != '_')
                {
                    parameterName = "p";
                    break;
                }
            }
        }

        parameterName = Uniquifier.Uniquify(parameterName, _parameterNames, maxLength: int.MaxValue, uniquifier: _parameterNames.Count);

        _parameterNames.Add(parameterName);

        return value;

        object? EvaluateCore(Expression? expression, ref bool evaluateAsParameter, out string? parameterName, out bool isContextAccessor)
        {
            parameterName = null;
            isContextAccessor = false;

            if (expression == null)
            {
                return null;
            }

            if (_generateContextAccessors)
            {
                var visited = _contextParameterReplacer.Visit(expression);

                if (visited != expression)
                {
                    parameterName = QueryFilterPrefix
                        + (RemoveConvert(expression) is MemberExpression { Member.Name: var memberName }
                            ? "__" + SanitizeCompilerGeneratedName(memberName)
                            : "__p");
                    isContextAccessor = true;

                    // Context accessors (query filters accessing the context) never get constantized
                    evaluateAsParameter = true;

                    return Lambda(visited, _contextParameterReplacer.ContextParameterExpression);
                }

                static Expression RemoveConvert(Expression expression)
                    => expression is UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } unaryExpression
                        ? RemoveConvert(unaryExpression.Operand)
                        : expression;
            }

            switch (expression)
            {
                case MemberExpression memberExpression:
                    var instanceValue = EvaluateCore(
                        memberExpression.Expression, ref evaluateAsParameter, out parameterName, out isContextAccessor);
                    var name = SanitizeCompilerGeneratedName(memberExpression.Member.Name);
                    parameterName = parameterName is null ? name : $"{parameterName}_{name}";

                    // Captured reference types may have null placeholder values during precompilation.
                    // Only the parameter name is needed; the member is evaluated at runtime.
                    if (evaluateAsParameter
                        && (_precompiledQuery || _calculatingPath)
                        && instanceValue is null
                        && memberExpression.Expression is not null)
                    {
                        return null;
                    }

                    try
                    {
                        switch (memberExpression.Member)
                        {
                            case FieldInfo fieldInfo:
                                return fieldInfo.GetValue(instanceValue);

                            case PropertyInfo propertyInfo:
                                return propertyInfo.GetValue(instanceValue);
                        }
                    }
                    catch
                    {
                        // Try again when we compile the delegate
                    }

                    break;

                case ConstantExpression constantExpression:
                    return constantExpression.Value;

                case MethodCallExpression methodCallExpression:
                    parameterName = SanitizeCompilerGeneratedName(methodCallExpression.Method.Name);
                    break;

                case UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } unaryExpression
                    when unaryExpression.Type.UnwrapNullableType() == unaryExpression.Operand.Type:
                    return EvaluateCore(unaryExpression.Operand, ref evaluateAsParameter, out parameterName, out isContextAccessor);
            }

            try
            {
                return Lambda<Func<object>>(
                        Convert(expression, typeof(object)))
                    .Compile(preferInterpretation: true)
                    .Invoke();
            }
            catch (Exception exception)
            {
                throw new InvalidOperationException(
                    _logger.ShouldLogSensitiveData()
                        ? CoreStrings.ExpressionParameterizationExceptionSensitive(expression)
                        : CoreStrings.ExpressionParameterizationException,
                    exception);
            }
        }

        static string SanitizeCompilerGeneratedName(string s)
        {
            // Compiler-generated field names intentionally contain illegal characters, specifically angle brackets <>.
            // In cases where there's something within the angle brackets, that tends to be the original user-provided variable name
            // (e.g. <PropertyName>k__BackingField). If we see angle brackets, extract that out, or if the angle brackets contain no
            // content, strip them out entirely and take what comes after.
            var closingBracket = s.IndexOf('>');
            if (closingBracket == -1)
            {
                return s;
            }

            var openingBracket = s.IndexOf('<');

            return openingBracket != -1 && openingBracket < closingBracket - 1
                ? s[(openingBracket + 1)..closingBracket]
                : s[(closingBracket + 1)..];
        }
    }

    private Expression ConvertIfNeeded(Expression expression, Type type)
        => expression.Type == type ? expression : Visit(Convert(expression, type));

    // Captured values are placeholders during precompilation and cannot determine which branches to keep.
    private bool IsEvaluatableForShortCircuiting(State state)
        => state.IsEvaluatable
            && (!state.ContainsCapturedVariable || (!_calculatingPath && !_precompiledQuery));

    private bool IsGenerallyEvaluatable(Expression expression)
        => _evaluatableExpressionFilter.IsEvaluatableExpression(expression, _model)
            && (_parameterize
                // Don't evaluate QueryableMethods if in compiled query
                || !(expression is MethodCallExpression { Method: var method } && method.DeclaringType == typeof(Queryable)));

    private bool IsParameterParameterizable(MethodInfo method, ParameterInfo parameter)
        => parameter.GetCustomAttribute<NotParameterizedAttribute>() is null
            && !_model.IsIndexerMethod(method)
            // An equality comparer is structural rather than a value: it affects the query's translatability, so it must never be
            // parameterized (we always evaluate it as a constant, like a [NotParameterized]-annotated argument). This matters for operators
            // with a single overload taking an optional comparer (e.g. Queryable.FullJoin), where the compiler-supplied default null would
            // otherwise be parameterized, hiding from the translator whether a (non-translatable) custom comparer was supplied.
            && !(parameter.ParameterType.IsGenericType
                && parameter.ParameterType.GetGenericTypeDefinition() == typeof(IEqualityComparer<>));

    private enum StateType
    {
        /// <summary>
        ///     A temporary initial state, before any children have been examined.
        /// </summary>
        Unknown,

        /// <summary>
        ///     Means that the current node is neither evaluatable, nor does it contains an evaluatable node.
        /// </summary>
        NoEvaluatability,

        /// <summary>
        ///     Whether the current node is evaluatable, i.e. contains no references to server-side resources, and does not contain any
        ///     captured variables. Such nodes can be evaluated and the result integrated as constants in the tree.
        /// </summary>
        EvaluatableWithoutCapturedVariable,

        /// <summary>
        ///     Whether the current node is evaluatable, i.e. contains no references to server-side resources, but contains captured
        ///     variables. Such nodes can be parameterized.
        /// </summary>
        EvaluatableWithCapturedVariable,

        /// <summary>
        ///     Whether the current node contains (parameterizable) evaluatable nodes anywhere within its children.
        /// </summary>
        ContainsEvaluatable
    }

    private readonly record struct State
    {
        public static State CreateEvaluatable(
            Type expressionType,
            bool containsCapturedVariable,
            Func<Expression>? notEvaluatableAsRootHandler = null)
            => new()
            {
                StateType = containsCapturedVariable
                    ? StateType.EvaluatableWithCapturedVariable
                    : StateType.EvaluatableWithoutCapturedVariable,
                ExpressionType = expressionType,
                NotEvaluatableAsRootHandler = notEvaluatableAsRootHandler
            };

        public static State CreateContainsEvaluatable(Type expressionType, IReadOnlyList<PathNode> children)
            => new()
            {
                StateType = StateType.ContainsEvaluatable,
                Path = new PathNode { ExpressionType = expressionType, Children = children }
            };

        /// <summary>
        ///     Means that we're neither within an evaluatable subtree, nor on a node which contains one (and therefore needs to track the
        ///     path to it).
        /// </summary>
        public static readonly State NoEvaluatability = new() { StateType = StateType.NoEvaluatability };

        public StateType StateType { get; init; }

        public Type? ExpressionType { get; init; }

        /// <summary>
        ///     A tree containing information on reaching all evaluatable nodes contained within this node.
        /// </summary>
        public PathNode? Path { get; init; }

        public bool ForceConstantization { get; init; }

        public Func<Expression>? NotEvaluatableAsRootHandler { get; init; }

        public bool IsEvaluatable
            => StateType is StateType.EvaluatableWithoutCapturedVariable or StateType.EvaluatableWithCapturedVariable or StateType.Unknown;

        public bool ContainsCapturedVariable
            => StateType is StateType.EvaluatableWithCapturedVariable;

        public bool ContainsEvaluatable
            => StateType is StateType.ContainsEvaluatable;

        public override string ToString()
            => StateType switch
            {
                StateType.NoEvaluatability => "No evaluatability",
                StateType.EvaluatableWithoutCapturedVariable => "Evaluatable, no captured vars",
                StateType.EvaluatableWithCapturedVariable => "Evaluatable, captured vars",
                StateType.ContainsEvaluatable => "Contains evaluatable",

                _ => throw new UnreachableException()
            };
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public sealed record PathNode
    {
        /// <summary>
        ///     The type of the expression represented by this <see cref="PathNode" />.
        /// </summary>
        public required Type ExpressionType { get; init; }

        /// <summary>
        ///     Children of this node which contain parameterizable fragments.
        /// </summary>
        public required IReadOnlyList<PathNode>? Children { get; init; }

        /// <summary>
        ///     A function that accepts the parent node, and returns an expression representing the path to this node from that parent
        ///     node. The returned expression can then be used to generate C# code that traverses the expression tree.
        /// </summary>
        public Func<Expression, Expression>? PathFromParent { get; init; }

        /// <summary>
        ///     For nodes representing parameterizable roots, contains the preferred parameter name, generated based on the expression
        ///     node type/contents.
        /// </summary>
        public string? ParameterName { get; init; }
    }

    private sealed class ContextParameterReplacer(Type contextType) : ExpressionVisitor
    {
        public ParameterExpression ContextParameterExpression { get; } = Parameter(contextType, "context");

        [return: NotNullIfNotNull(nameof(node))]
        public override Expression? Visit(Expression? node)
            => node?.Type != typeof(object)
                && node?.Type.IsAssignableFrom(contextType) == true
                    ? ContextParameterExpression
                    : base.Visit(node);
    }
}
