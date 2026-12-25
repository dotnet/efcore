// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.EntityFrameworkCore.Internal;
using static System.Linq.Expressions.Expression;

namespace Microsoft.EntityFrameworkCore.Query.Internal;

/// <summary>
///     Translates a Roslyn syntax tree into a LINQ expression tree.
/// </summary>
/// <remarks>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </remarks>
public class CSharpToLinqTranslator : CSharpSyntaxVisitor<Expression>
{
    private static readonly SymbolDisplayFormat QualifiedTypeNameSymbolDisplayFormat = new(
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces);

    private Compilation? _compilation;

#pragma warning disable CS8618 // Uninitialized non-nullable fields. We check _compilation to make sure LoadCompilation was invoked.
    private DbContext _userDbContext;
    private Assembly? _additionalAssembly;
    private INamedTypeSymbol _userDbContextSymbol;
    private INamedTypeSymbol _formattableStringSymbol;
#pragma warning restore CS8618

    private SemanticModel _semanticModel = null!;

    private static MethodInfo? _stringConcatMethod;
    private static MethodInfo? _stringFormatMethod;
    private static MethodInfo? _formattableStringFactoryCreateMethod;

    /// <summary>
    ///     Loads the given <see cref="Compilation" /> and prepares to translate queries using the given <see cref="DbContext" />.
    /// </summary>
    /// <param name="compilation">A <see cref="Compilation" /> containing the syntax nodes to be translated.</param>
    /// <param name="userDbContext">An instance of the user's <see cref="DbContext" />.</param>
    /// <param name="additionalAssembly">An optional additional assemblies to resolve CLR types from.</param>
    /// <remarks>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </remarks>
    public virtual void Load(Compilation compilation, DbContext userDbContext, Assembly? additionalAssembly = null)
    {
        _compilation = compilation;
        _userDbContext = userDbContext;
        _additionalAssembly = additionalAssembly;
        _userDbContextSymbol = GetTypeSymbolOrThrow(userDbContext.GetType().FullName!);
        _formattableStringSymbol = GetTypeSymbolOrThrow("System.FormattableString");

        INamedTypeSymbol GetTypeSymbolOrThrow(string fullyQualifiedMetadataName)
            => _compilation.GetTypeByMetadataName(fullyQualifiedMetadataName)
                ?? throw new InvalidOperationException("Could not find type symbol for: " + fullyQualifiedMetadataName);
    }

    private readonly Stack<ImmutableDictionary<string, ParameterExpression>> _parameterStack
        = new([ImmutableDictionary<string, ParameterExpression>.Empty]);

    private readonly Dictionary<ISymbol, MemberExpression?> _dataFlowsIn = [with(SymbolEqualityComparer.Default)];

    /// <summary>
    ///     Translates a Roslyn syntax tree into a LINQ expression tree.
    /// </summary>
    /// <param name="node">The Roslyn syntax node to be translated.</param>
    /// <param name="semanticModel">
    ///     The <see cref="SemanticModel" /> for the Roslyn <see cref="SyntaxTree" /> of which <paramref name="node" /> is a part.
    /// </param>
    /// <returns>A LINQ expression tree translated from the provided <paramref name="node" />.</returns>
    /// <remarks>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </remarks>
    public virtual Expression Translate(SyntaxNode node, SemanticModel semanticModel)
    {
        if (_compilation is null)
        {
            throw new InvalidOperationException(DesignStrings.CompilationMustBeLoaded);
        }

        Check.DebugAssert(
            ReferenceEquals(semanticModel.SyntaxTree, node.SyntaxTree),
            "Provided semantic model doesn't match the provided syntax node");

        _semanticModel = semanticModel;

        // Perform data flow analysis to detect all variables flowing into the query (e.g. captured variables)
        _dataFlowsIn.Clear();
        var dataFlow = _semanticModel.AnalyzeDataFlow(node);

        // Analysis fails when the query is the receiver of an instance call (dotnet/roslyn#86099)
        for (var parent = node.Parent; !dataFlow.Succeeded && parent is ExpressionSyntax; parent = parent.Parent)
        {
            dataFlow = _semanticModel.AnalyzeDataFlow(parent);
        }

        // Include variables captured by an enclosing local function, which may not appear in DataFlowsIn.
        foreach (var flowsIn in dataFlow.DataFlowsIn.Concat(dataFlow.Captured))
        {
            _dataFlowsIn[flowsIn] = null;
        }

        var result = Visit(node);

        Debug.Assert(_parameterStack.Count == 1);
        return result;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [return: NotNullIfNotNull("node")]
    public override Expression? Visit(SyntaxNode? node)
        => base.Visit(node);

    /// <summary>
    ///     This method gets called when the expression context provides an expected CLR type. For example, in <c>Foo(x)</c>, x gets visited
    ///     with an expected type based on <c>Foo</c>'s parameter; this may determine how x gets translated, require a LINQ Convert node, or
    ///     similar. In contrast, in <c>var y = x</c>, there is no context providing an expected type, and the type of <c>x</c> simply
    ///     bubbles out.
    /// </summary>
    [return: NotNullIfNotNull("node")]
    private Expression? Visit(SyntaxNode? node, Type? expectedType)
    {
        if (expectedType is null)
        {
            return Visit(node);
        }

        return node switch
        {
            ArgumentSyntax s => VisitArgument(s, expectedType),

            // For lambdas, we generate a different node based on the expected type (e.g. an Action<T> rather than a Func<T, T2>, even if
            // the lambda body does return a T2).
            SimpleLambdaExpressionSyntax s => VisitLambdaExpression(s, expectedType),
            ParenthesizedLambdaExpressionSyntax s => VisitLambdaExpression(s, expectedType),

            ExpressionSyntax s => VisitWithExpectedType(s, expectedType),

            _ => Visit(node),
        };
    }

    private Expression VisitWithExpectedType(ExpressionSyntax node, Type expectedType)
    {
        var result = ApplyImplicitSpanConversion(Visit(node), expectedType);

        // Like the compiler, only add Convert nodes for conversions which aren't reference conversions (boxing, numeric, nullable...)
        return result.Type != expectedType
            && _semanticModel.GetConversion(node) is { IsIdentity: false, IsReference: false } conversion
                ? ApplyConversion(result, expectedType, conversion)
                : result;
    }

    private static Expression ApplyImplicitSpanConversion(Expression result, Type expectedType)
    {
        if (expectedType.IsGenericType
            && (expectedType.GetGenericTypeDefinition() == typeof(ReadOnlySpan<>)
                || expectedType.GetGenericTypeDefinition() == typeof(Span<>))
            && expectedType.GetGenericArguments()[0].MakeArrayType() is var arrayType
            && arrayType.IsAssignableFrom(result.Type))
        {
            return Call(expectedType.GetMethod("op_Implicit", [arrayType])!, result);
        }

        return result;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public override Expression VisitAnonymousObjectCreationExpression(AnonymousObjectCreationExpressionSyntax node)
    {
        // Creating an actual anonymous object means creating a new type, which can only be done with Reflection.Emit.
        // At least for EF's purposes, it doesn't matter, so we build a placeholder.
        if (_semanticModel.GetSymbolInfo(node).Symbol is not IMethodSymbol constructorSymbol)
        {
            throw new InvalidOperationException(DesignStrings.NoAnonymousSymbol + " " + node);
        }

        var anonymousType = ResolveType(constructorSymbol.ContainingType);

        var parameters = constructorSymbol.Parameters;

        var parameterInfos = new ParameterInfo[parameters.Length];
        var memberInfos = new MemberInfo[parameters.Length];
        var arguments = new Expression[parameters.Length];

        // The anonymous type's constructor parameters are in the same order as the initializers, and are named after its members,
        // whether the name is explicit (Foo = b.Name) or inferred by the compiler (b.Name, b, a captured variable...).
        Check.DebugAssert(parameters.Length == node.Initializers.Count);

        for (var i = 0; i < parameters.Length; i++)
        {
            var parameter = parameters[i];
            var parameterType = ResolveType(parameter.Type)
                ?? throw new InvalidOperationException(
                    "Could not resolve type symbol for: " + parameter.Type);

            parameterInfos[i] = new FakeParameterInfo(parameter.Name, parameterType, i);
            arguments[i] = Visit(node.Initializers[i].Expression);
            memberInfos[i] = anonymousType.GetProperty(parameter.Name)!;
        }

        return New(
            new FakeConstructorInfo(anonymousType, parameterInfos),
            arguments: arguments,
            memberInfos);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public override Expression VisitArgument(ArgumentSyntax node)
        => VisitArgument(node, expectedType: null);

    private Expression VisitArgument(ArgumentSyntax argument, Type? expectedType)
        => !argument.RefKindKeyword.IsKind(SyntaxKind.None)
            ? throw new InvalidOperationException($"Argument with ref/out: {argument}")
            : Visit(argument.Expression, expectedType);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public override Expression VisitArrayCreationExpression(ArrayCreationExpressionSyntax node)
    {
        if (_semanticModel.GetTypeInfo(node).Type is not IArrayTypeSymbol arrayTypeSymbol)
        {
            throw new InvalidOperationException($"ArrayCreation: non-array type symbol: {node}");
        }

        if (arrayTypeSymbol.Rank > 1)
        {
            throw new NotImplementedException($"ArrayCreation: multi-dimensional array: {node}");
        }

        var elementType = ResolveType(arrayTypeSymbol.ElementType);
        Check.DebugAssert(elementType is not null);

        return node.Initializer is null
            ? NewArrayBounds(elementType, Visit(node.Type.RankSpecifiers[0].Sizes[0]))
            : NewArrayInit(elementType, node.Initializer.Expressions.Select(e => Visit(e)));
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public override Expression VisitBinaryExpression(BinaryExpressionSyntax node)
    {
        // The compiler omits implicit reference conversions in binary expression trees.
        var typeOperator = node.Kind() is SyntaxKind.IsExpression or SyntaxKind.AsExpression;
        var left = typeOperator
            ? Visit(node.Left)
            : VisitWithConversion(node.Left, convertReferenceTypes: false);
        var right = typeOperator
            ? Visit(node.Right)
            : VisitWithConversion(node.Right, convertReferenceTypes: false);

        if (node.IsKind(SyntaxKind.CoalesceExpression))
        {
            return Coalesce(left, right);
        }

        if (Nullable.GetUnderlyingType(left.Type) == right.Type)
        {
            right = Convert(right, left.Type);
        }
        else if (Nullable.GetUnderlyingType(right.Type) == left.Type)
        {
            left = Convert(left, right.Type);
        }

        // https://learn.microsoft.com/dotnet/api/Microsoft.CodeAnalysis.CSharp.Syntax.BinaryExpressionSyntax
        return node.Kind() switch
        {
            // String concatenation
            SyntaxKind.AddExpression
                when left.Type == typeof(string) && right.Type == typeof(string)
                => Add(
                    left, right,
                    _stringConcatMethod ??=
                        typeof(string).GetMethod(nameof(string.Concat), [typeof(string), typeof(string)])),

            SyntaxKind.AddExpression => Add(left, right),
            SyntaxKind.SubtractExpression => Subtract(left, right),
            SyntaxKind.MultiplyExpression => Multiply(left, right),
            SyntaxKind.DivideExpression => Divide(left, right),
            SyntaxKind.ModuloExpression => Modulo(left, right),
            SyntaxKind.LeftShiftExpression => LeftShift(left, right),
            SyntaxKind.RightShiftExpression => RightShift(left, right),
            // TODO UnsignedRightShiftExpression
            SyntaxKind.LogicalOrExpression => OrElse(left, right),
            SyntaxKind.LogicalAndExpression => AndAlso(left, right),

            // For bitwise operations over enums, we cast the enum to its underlying type before the bitwise operation, and then back to the
            // enum afterwards (this is corresponds to the LINQ expression tree that the compiler generates)
            SyntaxKind.BitwiseOrExpression when left.Type.IsEnum || right.Type.IsEnum
                => Convert(
                    Or(Convert(left, left.Type.GetEnumUnderlyingType()), Convert(right, right.Type.GetEnumUnderlyingType())), left.Type),
            SyntaxKind.BitwiseAndExpression when left.Type.IsEnum || right.Type.IsEnum
                => Convert(
                    And(Convert(left, left.Type.GetEnumUnderlyingType()), Convert(right, right.Type.GetEnumUnderlyingType())), left.Type),
            SyntaxKind.ExclusiveOrExpression when left.Type.IsEnum || right.Type.IsEnum
                => Convert(
                    ExclusiveOr(Convert(left, left.Type.GetEnumUnderlyingType()), Convert(right, right.Type.GetEnumUnderlyingType())),
                    left.Type),

            SyntaxKind.BitwiseOrExpression => Or(left, right),
            SyntaxKind.BitwiseAndExpression => And(left, right),
            SyntaxKind.ExclusiveOrExpression => ExclusiveOr(left, right),

            SyntaxKind.EqualsExpression => Equal(left, right),
            SyntaxKind.NotEqualsExpression => NotEqual(left, right),
            SyntaxKind.LessThanExpression => LessThan(left, right),
            SyntaxKind.LessThanOrEqualExpression => LessThanOrEqual(left, right),
            SyntaxKind.GreaterThanExpression => GreaterThan(left, right),
            SyntaxKind.GreaterThanOrEqualExpression => GreaterThanOrEqual(left, right),
            SyntaxKind.IsExpression => TypeIs(
                left, right is ConstantExpression { Value: Type type }
                    ? type
                    : throw new InvalidOperationException(
                        $"Encountered {SyntaxKind.IsExpression} with non-constant type right argument: {right}")),
            SyntaxKind.AsExpression => TypeAs(
                left, right is ConstantExpression { Value: Type type }
                    ? type
                    : throw new InvalidOperationException(
                        $"Encountered {SyntaxKind.AsExpression} with non-constant type right argument: {right}")),
            _ => throw new ArgumentOutOfRangeException($"BinaryExpressionSyntax with {node.Kind()}")
        };
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public override Expression VisitCastExpression(CastExpressionSyntax node)
        => Convert(Visit(node.Expression), ResolveType(node.Type));

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public override Expression VisitConditionalExpression(ConditionalExpressionSyntax node)
        => Condition(
            Visit(node.Condition),
            VisitWithConversion(node.WhenTrue),
            VisitWithConversion(node.WhenFalse));

    private Expression VisitWithConversion(ExpressionSyntax node, bool convertReferenceTypes = true)
    {
        var expression = Visit(node);
        var conversion = _semanticModel.GetConversion(node);

        if (_semanticModel.GetTypeInfo(node).ConvertedType is { } typeSymbol)
        {
            var convertedType = ResolveType(typeSymbol);
            if (expression.Type != convertedType
                && (convertReferenceTypes || !conversion.IsReference))
            {
                return ApplyConversion(expression, convertedType, conversion);
            }
        }

        return expression;
    }

    private Expression ApplyConversion(Expression expression, Type convertedType, Conversion conversion)
    {
        if (!conversion.IsUserDefined)
        {
            return Convert(expression, convertedType);
        }

        var methodSymbol = conversion.MethodSymbol
            ?? throw new InvalidOperationException($"Could not find method for user-defined conversion: {expression}");
        var declaringType = ResolveType(methodSymbol.ContainingType);
        var methodInfo = declaringType.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
            .SingleOrDefault(
                method => method.Name == methodSymbol.Name
                    && method.ReturnType == ResolveType(methodSymbol.ReturnType)
                    && method.GetParameters() is [var parameter]
                    && parameter.ParameterType == ResolveType(methodSymbol.Parameters[0].Type))
            ?? throw new InvalidOperationException(
                $"Could not find method '{methodSymbol.Name}' on type '{declaringType.Name}' for user-defined conversion: {expression}");

        var parameterType = methodInfo.GetParameters()[0].ParameterType;
        var returnType = methodInfo.ReturnType;
        if (Nullable.GetUnderlyingType(expression.Type) is not null
            && parameterType.IsValueType
            && returnType.IsValueType
            && Nullable.GetUnderlyingType(parameterType) is null
            && Nullable.GetUnderlyingType(returnType) is null)
        {
            parameterType = typeof(Nullable<>).MakeGenericType(parameterType);
            returnType = typeof(Nullable<>).MakeGenericType(returnType);
        }

        if (expression.Type != parameterType)
        {
            expression = Convert(expression, parameterType);
        }

        expression = Convert(expression, returnType, methodInfo);
        return expression.Type == convertedType
            ? expression
            : Convert(expression, convertedType);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public override Expression VisitElementAccessExpression(ElementAccessExpressionSyntax node)
    {
        var arguments = node.ArgumentList.Arguments;
        var visitedExpression = Visit(node.Expression);

        switch (_semanticModel.GetTypeInfo(node.Expression).ConvertedType)
        {
            case IArrayTypeSymbol:
                Check.DebugAssert(
                    node.ArgumentList.Arguments.Count == 1,
                    $"ElementAccessExpressionSyntax over array with {arguments.Count} arguments");
                return ArrayIndex(visitedExpression, Visit(arguments[0].Expression));

            case INamedTypeSymbol:
                var property = visitedExpression.Type
                    .GetProperties()
                    .Select(p => new { Property = p, IndexParameters = p.GetIndexParameters() })
                    .Where(t => t.IndexParameters.Length == arguments.Count
                        && t.IndexParameters
                            .Select(p => p.ParameterType)
                            .SequenceEqual(arguments.Select(a => ResolveType(a.Expression))))
                    .Select(t => t.Property)
                    .FirstOrDefault();

                Check.DebugAssert(property?.GetMethod is not null, "No matching property found for ElementAccessExpressionSyntax");

                return Call(visitedExpression, property.GetMethod, arguments.Select(a => Visit(a.Expression)));

            case null:
                throw new InvalidOperationException(
                    $"No type for expression {node.Expression} in {nameof(ElementAccessExpressionSyntax)}");

            default:
                throw new NotImplementedException($"{nameof(ElementAccessExpressionSyntax)} over non-array");
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public override Expression VisitIdentifierName(IdentifierNameSyntax node)
    {
        if (_parameterStack.Peek().TryGetValue(node.Identifier.Text, out var parameter))
        {
            return parameter;
        }

        var symbol = _semanticModel.GetSymbolInfo(node).Symbol;

        ITypeSymbol typeSymbol;
        switch (symbol)
        {
            case INamedTypeSymbol s:
                return Constant(ResolveType(s));
            case ILocalSymbol s:
                typeSymbol = s.Type;
                break;
            case IFieldSymbol { HasConstantValue: true } s:
                var type = ResolveType(s.Type);
                return Constant(type.IsEnum ? Enum.ToObject(type, s.ConstantValue!) : s.ConstantValue, type);
            case IFieldSymbol s:
                typeSymbol = s.Type;
                break;
            case IPropertySymbol s:
                typeSymbol = s.Type;
                break;
            case IParameterSymbol s:
                typeSymbol = s.Type;
                break;
            case null:
                throw new InvalidOperationException($"Identifier without symbol: {node}");
            default:
                throw new UnreachableException($"IdentifierName of type {symbol.GetType().Name}: {node}");
        }

        // TODO: Separate out EF Core-specific logic (EF Core would extend this visitor)
        if (typeSymbol.Name.Contains("DbSet"))
        {
            throw new NotImplementedException("DbSet local symbol");
        }

        // We have an identifier which isn't in our parameters stack.

        // First, if the identifier type is the user's DbContext type (e.g. DbContext local variable, or field/property),
        // return a constant over that.
        if (typeSymbol.Equals(_userDbContextSymbol, SymbolEqualityComparer.Default))
        {
            return Constant(_userDbContext);
        }

        // The Translate entry point into the translator uses Roslyn's data flow analysis to locate all local variables flowing in
        // (e.g. captured variables), and populates the _dataFlowsIn dictionary with them (with null values).
        if (symbol is ILocalSymbol localSymbol && _dataFlowsIn.TryGetValue(localSymbol, out var memberExpression))
        {
            // The first time we see a flowing-in variable, we create MemberExpression for it and cache it in _dataFlowsIn.
            return memberExpression
                ?? (_dataFlowsIn[localSymbol] =
                    Field(
                        Constant(new FakeClosureFrameClass()),
                        new FakeFieldInfo(
                            typeof(FakeClosureFrameClass),
                            ResolveType(localSymbol.Type),
                            localSymbol.Name,
                            localSymbol.NullableAnnotation is NullableAnnotation.NotAnnotated)));
        }

        if (symbol is IParameterSymbol parameterSymbol && _dataFlowsIn.TryGetValue(parameterSymbol, out memberExpression))
        {
            return memberExpression
                ?? (_dataFlowsIn[parameterSymbol] =
                    Field(
                        Constant(new FakeClosureFrameClass()),
                        new FakeFieldInfo(
                            typeof(FakeClosureFrameClass),
                            ResolveType(parameterSymbol.Type),
                            parameterSymbol.Name,
                            parameterSymbol.NullableAnnotation is NullableAnnotation.NotAnnotated)));
        }

        throw new InvalidOperationException(
            $"Encountered unknown identifier name '{node}', which doesn't correspond to a lambda parameter or captured variable");
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public override Expression VisitImplicitArrayCreationExpression(ImplicitArrayCreationExpressionSyntax node)
    {
        if (_semanticModel.GetTypeInfo(node).Type is not IArrayTypeSymbol arrayTypeSymbol)
        {
            throw new InvalidOperationException($"ArrayCreation: non-array type symbol: {node}");
        }

        if (arrayTypeSymbol.Rank > 1)
        {
            throw new NotImplementedException($"ArrayCreation: multi-dimensional array: {node}");
        }

        var elementType = ResolveType(arrayTypeSymbol.ElementType);
        Check.DebugAssert(elementType is not null);

        var initializers = node.Initializer.Expressions.Select(e => Visit(e));

        return NewArrayInit(elementType, initializers);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public override Expression VisitInterpolatedStringExpression(InterpolatedStringExpressionSyntax node)
    {
        var formatBuilder = new StringBuilder();
        var arguments = new List<Expression>();
        foreach (var fragment in node.Contents)
        {
            switch (fragment)
            {
                case InterpolatedStringTextSyntax text:
                    formatBuilder.Append(text);
                    break;
                case InterpolationSyntax interpolation:
                    var interpolationExpression = Visit(interpolation.Expression);
                    if (interpolationExpression.Type != typeof(object))
                    {
                        interpolationExpression = Convert(interpolationExpression, typeof(object));
                    }

                    arguments.Add(interpolationExpression);
                    formatBuilder.Append('{').Append(arguments.Count - 1).Append('}');
                    break;
                default:
                    throw new UnreachableException();
            }
        }

        // Return a call to string.Format(), unless we have an implicit conversion to FormattableString, in which case return a call to
        // FormattableStringFactory.Create().
        return Call(
            _semanticModel.GetTypeInfo(node).ConvertedType switch
            {
                { } t when t.Equals(_formattableStringSymbol, SymbolEqualityComparer.Default)
                    => _formattableStringFactoryCreateMethod ??= typeof(FormattableStringFactory).GetMethod(
                        nameof(FormattableStringFactory.Create), [typeof(string), typeof(object[])])!,

                _ => _stringFormatMethod ??= typeof(string).GetMethod(nameof(string.Format), [typeof(string), typeof(object[])])!
            },
            Constant(formatBuilder.ToString()),
            NewArrayInit(typeof(object), arguments));
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public override Expression VisitInvocationExpression(InvocationExpressionSyntax node)
    {
        if (_semanticModel.GetSymbolInfo(node).Symbol is not IMethodSymbol methodSymbol)
        {
            throw new InvalidOperationException("Could not find symbol for method invocation: " + node);
        }

        // First, if the method return type is the user's DbContext type (e.g. DbContext local variable, or field/property), return a
        // constant over that DbContext type; the invocation can serve as the root for a LINQ query we can precompile.
        if (methodSymbol.ReturnType.Equals(_userDbContextSymbol, SymbolEqualityComparer.Default))
        {
            return Constant(_userDbContext);
        }

        var declaringType = ResolveType(methodSymbol.ContainingType);

        Expression? instance = null;
        if (!methodSymbol.IsStatic || methodSymbol.ReducedFrom is not null)
        {
            // In normal method calls (the ones we support), the invocation node is composed on top of a member access
            if (node.Expression is not MemberAccessExpressionSyntax { Expression: var receiver })
            {
                throw new NotSupportedException($"Invocation over non-member access: {node}");
            }

            instance = Visit(receiver);
        }

        MethodInfo? methodInfo;

        if (methodSymbol.IsGenericMethod)
        {
            var originalDefinition = methodSymbol.OriginalDefinition;
            if (originalDefinition.ReducedFrom is not null)
            {
                originalDefinition = originalDefinition.ReducedFrom;
            }

            // To accurately find the right open generic method definition based on the Roslyn symbol, we need to create a mapping between
            // generic type parameter names (based on the Roslyn side) and .NET reflection Types representing those type parameters.
            // This includes both type parameters immediately on the generic method, as well as type parameters from the method's
            // containing type (and recursively, its containing types)
            var typeTypeParameterMap = new Dictionary<string, Type>(GetTypeTypeParameters(methodSymbol.ContainingType));

            var definitionMethodInfos = declaringType.GetMethods()
                .Where(m =>
                {
                    if (m.Name == methodSymbol.Name
                        && m.IsGenericMethodDefinition
                        && m.GetGenericArguments() is var candidateGenericArguments
                        && candidateGenericArguments.Length == originalDefinition.TypeParameters.Length
                        && m.GetParameters() is var candidateParams
                        && candidateParams.Length == originalDefinition.Parameters.Length)
                    {
                        var methodTypeParameterMap = new Dictionary<string, Type>(typeTypeParameterMap);

                        // Prepare a dictionary that will be used to resolve generic type parameters (ITypeParameterSymbol) to the
                        // corresponding reflection Type. This is needed to correctly (and recursively) resolve the type of parameters
                        // below.
                        foreach (var (symbol, type) in methodSymbol.TypeParameters.Zip(candidateGenericArguments))
                        {
                            if (symbol.Name != type.Name)
                            {
                                return false;
                            }

                            methodTypeParameterMap[symbol.Name] = type;
                        }

                        for (var i = 0; i < candidateParams.Length; i++)
                        {
                            var translatedParamType = ResolveType(originalDefinition.Parameters[i].Type, methodTypeParameterMap);
                            if (translatedParamType != candidateParams[i].ParameterType)
                            {
                                return false;
                            }
                        }

                        return true;
                    }

                    return false;
                }).ToArray();

            if (definitionMethodInfos.Length != 1)
            {
                throw new InvalidOperationException(
                    $"Invocation: Found {definitionMethodInfos.Length} matches for generic method: {node}");
            }

            var definitionMethodInfo = definitionMethodInfos[0];
            var typeParams = methodSymbol.TypeArguments.Select(a => ResolveType(a)).ToArray();
            methodInfo = definitionMethodInfo.MakeGenericMethod(typeParams);
        }
        else
        {
            // Non-generic method
            var reducedMethodSymbol = methodSymbol.ReducedFrom ?? methodSymbol;

            methodInfo = declaringType.GetMethod(
                methodSymbol.Name,
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static,
                reducedMethodSymbol.Parameters.Select(p => ResolveType(p.Type)).ToArray());

            if (methodInfo is null)
            {
                throw new InvalidOperationException(
                    $"Invocation: couldn't find method '{methodSymbol.Name}' on type '{declaringType.Name}': {node}");
            }
        }

        // We have the reflection MethodInfo for the method, prepare the arguments.

        // We can have less arguments than parameters when the method has optional parameters; fill in the missing ones with the default
        // value.
        // If the method also has a "params" parameter, we also need to take care of that - the syntactic arguments will need to be packed
        // into the "params" array etc.
        var parameters = methodInfo.GetParameters();
        var sourceArguments = node.ArgumentList.Arguments;
        var destArguments = new Expression?[parameters.Length];
        var paramIndex = 0;

        // At the syntactic level, an extension method invocation looks like a normal instance's.
        // Prepend the instance to the argument list.
        if (methodSymbol.ReducedFrom is not null)
        {
            destArguments[0] = ApplyImplicitSpanConversion(instance!, parameters[0].ParameterType);
            paramIndex = 1;
            instance = null;
        }

        for (var sourceArgIndex = 0; paramIndex < parameters.Length; paramIndex++)
        {
            var parameter = parameters[paramIndex];
            if (parameter.IsDefined(typeof(ParamArrayAttribute)))
            {
                // We've reached a "params" parameter; pack all the remaining args (possibly zero) into a NewArrayExpression
                var elementType = parameter.ParameterType.GetElementType()!;
                var paramsArguments = new Expression[sourceArguments.Count - sourceArgIndex];
                for (var paramsArgIndex = 0; sourceArgIndex < sourceArguments.Count; sourceArgIndex++, paramsArgIndex++)
                {
                    var arg = node.ArgumentList.Arguments[sourceArgIndex];
                    Check.DebugAssert(arg.NameColon is null, "Named argument in params");

                    paramsArguments[paramsArgIndex] = Visit(arg, elementType);
                }

                destArguments[paramIndex] = NewArrayInit(elementType, paramsArguments);
                Check.DebugAssert(paramIndex == parameters.Length - 1, "Parameters after params");
                break;
            }

            if (sourceArgIndex >= sourceArguments.Count)
            {
                // Fewer arguments than there are parameters - we have optional parameters.
                Check.DebugAssert(parameter.IsOptional, "Missing non-optional argument");

                destArguments[paramIndex] = DefaultValueConstant(parameter);
                continue;
            }

            var argument = node.ArgumentList.Arguments[sourceArgIndex++];

            // Positional argument
            if (argument.NameColon is null)
            {
                destArguments[paramIndex] = Visit(argument, parameter.ParameterType);
                continue;
            }

            // Named argument
            throw new NotImplementedException("Named argument");
        }

        Check.DebugAssert(destArguments.All(a => a is not null), "arguments.All(a => a is not null)");

        return Call(instance, methodInfo, destArguments!);

        IEnumerable<KeyValuePair<string, Type>> GetTypeTypeParameters(INamedTypeSymbol typeSymbol)
        {
            // TODO: We match Roslyn type parameters by name, not sure that's right; also for the method's generic type parameters

            if (typeSymbol.ContainingType is { } containingTypeSymbol)
            {
                foreach (var kvp in GetTypeTypeParameters(containingTypeSymbol))
                {
                    yield return kvp;
                }
            }

            var type = ResolveType(typeSymbol);
            var genericArguments = type.GetGenericArguments();

            Check.DebugAssert(
                genericArguments.Length == typeSymbol.TypeParameters.Length);

            foreach (var (typeParamSymbol, typeParamType) in typeSymbol.TypeParameters.Zip(genericArguments))
            {
                yield return new KeyValuePair<string, Type>(typeParamSymbol.Name, typeParamType);
            }
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public override Expression VisitLiteralExpression(LiteralExpressionSyntax node)
    {
        var value = node.Token.Value;
        if (_semanticModel.GetTypeInfo(node) is not { ConvertedType: { } type })
        {
            return Constant(value);
        }

        var clrType = ResolveType(type);
        if (value is not null
            && value.GetType() != clrType.UnwrapNullableType()
            && value.GetType().IsNumeric()
            && clrType.IsNumeric())
        {
            value = System.Convert.ChangeType(
                value is char c ? (int)c : value, clrType.UnwrapNullableType(), CultureInfo.InvariantCulture);
        }

        return Constant(value, clrType);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public override Expression VisitMemberAccessExpression(MemberAccessExpressionSyntax node)
    {
        var expression = Visit(node.Expression);

        if (_semanticModel.GetSymbolInfo(node).Symbol is not { } memberSymbol)
        {
            throw new InvalidOperationException($"MemberAccess: Couldn't find symbol for member: {node}");
        }

        var containingType = ResolveType(memberSymbol.ContainingType);
        var memberInfo = memberSymbol switch
        {
            IPropertySymbol p => (MemberInfo?)containingType.GetProperty(p.Name),
            IFieldSymbol f => containingType.GetField(f.Name),
            INamedTypeSymbol t => containingType.GetNestedType(t.Name),

            null => throw new InvalidOperationException($"MemberAccess: Couldn't find symbol for member: {node}"),
            _ => throw new NotSupportedException($"MemberAccess: unsupported member symbol '{memberSymbol.GetType().Name}': {node}")
        };

        switch (memberInfo)
        {
            case Type nestedType:
                return Constant(nestedType);

            case null:
                throw new InvalidOperationException($"MemberAccess: couldn't find member '{memberSymbol.Name}': {node}");
        }

        // Enum field constant
        if (containingType.IsEnum)
        {
            return Constant(Enum.Parse(containingType, memberInfo.Name), containingType);
        }

        // array.Length
        return expression.Type.IsArray && memberInfo.Name == "Length"
            ? expression.Type.GetArrayRank() != 1
                ? throw new NotImplementedException("MemberAccess on multi-dimensional array")
                : (Expression)ArrayLength(expression)
            : MakeMemberAccess(
                expression is ConstantExpression { Value: Type } ? null : expression,
                memberInfo);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public override Expression VisitObjectCreationExpression(ObjectCreationExpressionSyntax node)
    {
        if (_semanticModel.GetSymbolInfo(node).Symbol is not IMethodSymbol constructorSymbol)
        {
            throw new InvalidOperationException($"ObjectCreation: couldn't find IMethodSymbol for constructor: {node}");
        }

        Check.DebugAssert(constructorSymbol.MethodKind == MethodKind.Constructor);

        var type = ResolveType(constructorSymbol.ContainingType);

        // Find the reflection constructor that matches the constructor symbol's signature
        var parameterTypes = constructorSymbol.Parameters.Select(ps => ResolveType(ps.Type)).ToArray();
        var constructor = type.GetConstructor(parameterTypes);

        var newExpression = constructor is not null
            ? New(
                constructor,
                node.ArgumentList?.Arguments.Select(a => Visit(a)) ?? [])
            : parameterTypes.Length == 0 // For structs, there's no actual parameterless constructor
                ? New(type)
                : throw new InvalidOperationException($"ObjectCreation: Missing constructor: {node}");

        switch (node.Initializer)
        {
            // No initializers, just return the NewExpression
            case null or { Expressions: [] }:
                return newExpression;

            // Assignment initializer (new Blog { Name = "foo" })
            case { Expressions: [AssignmentExpressionSyntax, ..] }:
                return MemberInit(
                    newExpression,
                    node.Initializer.Expressions.Select(e =>
                    {
                        if (e is not AssignmentExpressionSyntax { Left: var lValue, Right: var value })
                        {
                            throw new NotSupportedException(
                                $"ObjectCreation: non-assignment initializer expression of type '{e.GetType().Name}': {node}");
                        }

                        var lValueSymbol = _semanticModel.GetSymbolInfo(lValue).Symbol;
                        var memberInfo = lValueSymbol switch
                        {
                            IPropertySymbol p => (MemberInfo?)type.GetProperty(p.Name),
                            IFieldSymbol f => type.GetField(f.Name),

                            _ => throw new InvalidOperationException(
                                $"ObjectCreation: unsupported initializer for member of type '{lValueSymbol?.GetType().Name}': {e}")
                        };

                        return memberInfo is null
                            ? throw new InvalidOperationException(
                                $"ObjectCreation: couldn't find initialized member '{lValueSymbol.Name}': {e}")
                            : Bind(memberInfo, Visit(value));
                    }));

            // Non-assignment initializer => collection initializer (new List<int> { 1, 2 }, new Dictionary<string, int> { { "a", 1 } })
            default:
                // Roslyn already did overload resolution for each element's Add, take it from there instead of looking it up ourselves
                if (_semanticModel.GetOperation(node.Initializer) is not IObjectOrCollectionInitializerOperation initializerOperation)
                {
                    throw new UnreachableException($"ObjectCreation: couldn't find operation for collection initializer: {node}");
                }

                return ListInit(
                    newExpression,
                    node.Initializer.Expressions.Zip(initializerOperation.Initializers, TranslateElementInit));
        }
    }

    private ElementInit TranslateElementInit(ExpressionSyntax element, IOperation elementOperation)
    {
        if (elementOperation is not IInvocationOperation { TargetMethod: var addMethodSymbol } invocation)
        {
            throw new UnreachableException($"ObjectCreation: couldn't find Add method for collection initializer element: {element}");
        }

        // Look on the type that declares Add, like the compiler does: on the collection type itself we'd get a MethodInfo with a
        // different ReflectedType for an inherited Add, and both methods when one hides the other
        const BindingFlags bindingFlags =
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly;
        var declaringType = ResolveType(addMethodSymbol.ContainingType);
        var addMethod = addMethodSymbol.IsGenericMethod
            ? FindGenericAddMethod()
            : declaringType.GetMethod(
                addMethodSymbol.Name, bindingFlags, addMethodSymbol.Parameters.Select(p => ResolveType(p.Type)).ToArray());

        if (addMethod is null)
        {
            throw new UnreachableException(
                $"ObjectCreation: couldn't find method '{addMethodSymbol.Name}' on type '{declaringType.Name}': {element}");
        }

        IReadOnlyList<ExpressionSyntax> sourceArguments = element is InitializerExpressionSyntax complexElement
            && complexElement.IsKind(SyntaxKind.ComplexElementInitializerExpression)
                ? complexElement.Expressions
                : [element];

        // Roslyn tells us how each parameter got its value: from the element, from the expanded params form or from its default
        var parameters = addMethod.GetParameters();
        var arguments = new Expression[parameters.Length];
        var sourceIndex = 0;
        foreach (var argument in invocation.Arguments)
        {
            var position = argument.Parameter!.Ordinal;
            var parameter = parameters[position];
            switch (argument.ArgumentKind)
            {
                case ArgumentKind.Explicit:
                    arguments[position] = Visit(sourceArguments[sourceIndex++], parameter.ParameterType);
                    break;

                case ArgumentKind.ParamArray:
                    var elementType = parameter.ParameterType.GetElementType()!;
                    arguments[position] = NewArrayInit(
                        elementType, sourceArguments.Skip(sourceIndex).Select(a => Visit(a, elementType)).ToArray());
                    sourceIndex = sourceArguments.Count;
                    break;

                case ArgumentKind.DefaultValue:
                    arguments[position] = DefaultValueConstant(parameter);
                    break;

                default:
                    throw new UnreachableException($"ObjectCreation: unexpected argument kind {argument.ArgumentKind}: {element}");
            }
        }

        return ElementInit(addMethod, arguments);

        // E.g. Add<T>(T item): reflection only has the open method. Match it against Roslyn's open method (ConstructedFrom keeps the
        // containing type closed) and only then close it, closing a wrong candidate could violate its constraints
        MethodInfo? FindGenericAddMethod()
        {
            var openMethodSymbol = addMethodSymbol.ConstructedFrom;

            var candidates = declaringType.GetMethods(bindingFlags)
                .Where(m =>
                {
                    if (m.Name == openMethodSymbol.Name
                        && m.IsGenericMethodDefinition
                        && m.GetGenericArguments() is var genericArguments
                        && genericArguments.Length == openMethodSymbol.TypeParameters.Length
                        && m.GetParameters() is var candidateParameters
                        && candidateParameters.Length == openMethodSymbol.Parameters.Length)
                    {
                        var genericParameterMap = new Dictionary<string, Type>();
                        foreach (var (symbol, type) in openMethodSymbol.TypeParameters.Zip(genericArguments))
                        {
                            if (symbol.Name != type.Name)
                            {
                                return false;
                            }

                            genericParameterMap[symbol.Name] = type;
                        }

                        return candidateParameters.Select(p => p.ParameterType)
                            .SequenceEqual(openMethodSymbol.Parameters.Select(p => ResolveType(p.Type, genericParameterMap)));
                    }

                    return false;
                })
                .ToArray();

            return candidates is [var candidate]
                ? candidate.MakeGenericMethod(addMethodSymbol.TypeArguments.Select(a => ResolveType(a)).ToArray())
                : null;
        }
    }

    private static ConstantExpression DefaultValueConstant(ParameterInfo parameter)
        => Constant(
            parameter.DefaultValue is null && parameter.ParameterType.IsValueType
                ? Activator.CreateInstance(parameter.ParameterType)
                : parameter.DefaultValue,
            parameter.ParameterType);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public override Expression VisitParenthesizedExpression(ParenthesizedExpressionSyntax node)
        => Visit(node.Expression);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public override Expression VisitParenthesizedLambdaExpression(ParenthesizedLambdaExpressionSyntax node)
        => VisitLambdaExpression(node);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public override Expression VisitPredefinedType(PredefinedTypeSyntax node)
        => Constant(ResolveType(node), typeof(Type));

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public override Expression VisitPrefixUnaryExpression(PrefixUnaryExpressionSyntax node)
    {
        var operand = Visit(node.Operand);

        // https://learn.microsoft.com/dotnet/api/Microsoft.CodeAnalysis.CSharp.Syntax.PrefixUnaryExpressionSyntax

        return node.Kind() switch
        {
            SyntaxKind.UnaryPlusExpression => UnaryPlus(operand),
            SyntaxKind.UnaryMinusExpression => Negate(operand),
            SyntaxKind.BitwiseNotExpression => Not(operand),
            SyntaxKind.LogicalNotExpression => Not(operand),

            SyntaxKind.AddressOfExpression => throw NotSupportedInExpressionTrees(),
            SyntaxKind.IndexExpression => throw NotSupportedInExpressionTrees(),
            SyntaxKind.PointerIndirectionExpression => throw NotSupportedInExpressionTrees(),
            SyntaxKind.PreDecrementExpression => throw NotSupportedInExpressionTrees(),
            SyntaxKind.PreIncrementExpression => throw NotSupportedInExpressionTrees(),

            _ => throw new UnreachableException(
                $"Unexpected syntax kind '{node.Kind()}' when visiting a {nameof(PrefixUnaryExpressionSyntax)}")
        };

        NotSupportedException NotSupportedInExpressionTrees()
            => throw new UnreachableException(
                $"Unary expression of type {node.Kind()} is not supported in expression trees");
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public override Expression VisitPostfixUnaryExpression(PostfixUnaryExpressionSyntax node)
    {
        var operand = Visit(node.Operand);

        // https://learn.microsoft.com/dotnet/api/Microsoft.CodeAnalysis.CSharp.Syntax.PostfixUnaryExpressionSyntax

        return node.Kind() switch
        {
            SyntaxKind.SuppressNullableWarningExpression => operand,

            SyntaxKind.PostIncrementExpression => throw NotSupportedInExpressionTrees(),
            SyntaxKind.PostDecrementExpression => throw NotSupportedInExpressionTrees(),

            _ => throw new UnreachableException(
                $"Unexpected syntax kind '{node.Kind()}' when visiting a {nameof(PostfixUnaryExpressionSyntax)}")
        };

        NotSupportedException NotSupportedInExpressionTrees()
            => throw new UnreachableException(
                $"Unary expression of type {node.Kind()} is not supported in expression trees");
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public override Expression VisitQueryExpression(QueryExpressionSyntax node)
        => throw new NotSupportedException(DesignStrings.QueryComprehensionSyntaxNotSupportedInPrecompiledQueries);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public override Expression VisitSimpleLambdaExpression(SimpleLambdaExpressionSyntax node)
        => VisitLambdaExpression(node);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public override Expression VisitTypeOfExpression(TypeOfExpressionSyntax node)
    {
        if (_semanticModel.GetSymbolInfo(node.Type).Symbol is not ITypeSymbol typeSymbol)
        {
            throw new InvalidOperationException(
                "Could not find symbol for typeof() expression: " + node);
        }

        var type = ResolveType(typeSymbol);
        return Constant(type, typeof(Type));
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public override Expression DefaultVisit(SyntaxNode node)
        => throw new NotSupportedException($"Unsupported syntax node of type '{node.GetType()}': {node}");

    private Expression VisitLambdaExpression(AnonymousFunctionExpressionSyntax lambda, Type? expectedType = null)
    {
        if (lambda.ExpressionBody is null)
        {
            throw new NotSupportedException("Lambda with null expression body");
        }

        if (lambda.Modifiers.Any())
        {
            throw new NotSupportedException("Lambda with modifiers not supported: " + lambda.Modifiers);
        }

        if (!lambda.AsyncKeyword.IsKind(SyntaxKind.None))
        {
            throw new NotSupportedException("Async lambdas are not supported");
        }

        var lambdaParameters = lambda switch
        {
            SimpleLambdaExpressionSyntax simpleLambda => SyntaxFactory.SingletonSeparatedList(simpleLambda.Parameter),
            ParenthesizedLambdaExpressionSyntax parenthesizedLambda => parenthesizedLambda.ParameterList.Parameters,

            _ => throw new UnreachableException()
        };

        var translatedParameters = new List<ParameterExpression>();
        foreach (var parameter in lambdaParameters)
        {
            if (_semanticModel.GetDeclaredSymbol(parameter) is not { } parameterSymbol
                || ResolveType(parameterSymbol.Type) is not { } parameterType)
            {
                throw new InvalidOperationException("Could not found symbol for parameter lambda: " + parameter);
            }

            translatedParameters.Add(Parameter(parameterType, parameter.Identifier.Text));
        }

        _parameterStack.Push(
            _parameterStack.Peek()
                .AddRange(
                    translatedParameters.Select(p
                        => new KeyValuePair<string, ParameterExpression>(p.Name ?? throw new NotImplementedException(), p))));

        try
        {
            var body = Visit(lambda.ExpressionBody);

            return expectedType switch
            {
                // If there's no contextual expected type, we allow the lambda's type to be inferred from its parameters and the body's
                // return type.
                null => Lambda(body, translatedParameters),

                // This is for the case where the expected type is Action<T>, but the lambda body does return something, which needs to get
                // ignored; for example, the ExecuteUpdateAsync setter parameter is Action<UpdateSettersBuilder>, but the function is
                // invoked with ExecuteUpdateAsync(s => s.SetProperty(...)), and SetProperty() returns UpdateSettersBuilder for further
                // chaining. In this case, the body's return type is an UpdateSettersBuilder, meaning that the type of the constructed
                // lambda here would be Func<UpdateSettersBuilder, UpdateSettersBuilder>, and not Action<UpdateSettersBuilder> as
                // ExecuteUpdateAsync's signature requires.
                // Identify this case, and explicitly type the returned lambda as an Action when necessary.
                _ when expectedType.IsGenericType && expectedType.IsAssignableTo(typeof(MulticastDelegate))
                    => Lambda(expectedType, body, translatedParameters),

                _ when expectedType.IsGenericType && expectedType.GetGenericTypeDefinition() == typeof(Expression<>)
                    => Lambda(expectedType.GetGenericArguments()[0], body, translatedParameters),

                _ => throw new UnreachableException()
            };
        }
        finally
        {
            _parameterStack.Pop();
        }
    }

    /// <summary>
    ///     Given a Roslyn type symbol, returns a .NET reflection <see cref="Type" />.
    /// </summary>
    /// <param name="typeSymbol">The type symbol to be translated.</param>
    /// <returns>A .NET reflection <see cref="Type" /> that corresponds to <paramref name="typeSymbol" />.</returns>
    /// <remarks>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </remarks>
    public virtual Type TranslateType(ITypeSymbol typeSymbol)
        => ResolveType(typeSymbol);

    private Type ResolveType(SyntaxNode node)
        => _semanticModel.GetTypeInfo(node).Type is { } typeSymbol
            ? ResolveType(typeSymbol)
            : throw new InvalidOperationException("Could not find type symbol for: " + node);

    private Type ResolveType(ITypeSymbol typeSymbol, Dictionary<string, Type>? genericParameterMap = null)
    {
        switch (typeSymbol)
        {
            case INamedTypeSymbol { IsAnonymousType: true } anonymousTypeSymbol:
                _anonymousTypeDefinitions ??= LoadAnonymousTypes(anonymousTypeSymbol.ContainingAssembly);
                var properties = anonymousTypeSymbol.GetMembers().OfType<IPropertySymbol>().ToArray();
                var found = _anonymousTypeDefinitions.TryGetValue(
                    properties.Select(p => p.Name).ToArray(),
                    out var anonymousTypeGenericDefinition);
                Check.DebugAssert(found, "Anonymous type not found");

                var constructorParameters = anonymousTypeGenericDefinition!.GetConstructors()[0].GetParameters();
                var genericTypeArguments = new Type[constructorParameters.Length];

                for (var i = 0; i < constructorParameters.Length; i++)
                {
                    genericTypeArguments[i] =
                        ResolveType(properties.FirstOrDefault(p => p.Name == constructorParameters[i].Name)!.Type);
                }

                // TODO: Cache closed anonymous types

                return anonymousTypeGenericDefinition.MakeGenericType(genericTypeArguments);

            case INamedTypeSymbol { IsDefinition: true } genericTypeSymbol:
                return GetClrType(genericTypeSymbol);

            case INamedTypeSymbol { IsGenericType: true } genericTypeSymbol:
            {
                var definition = GetClrType(genericTypeSymbol.OriginalDefinition);
                var typeArguments = genericTypeSymbol.TypeArguments.Select(a => ResolveType(a, genericParameterMap)).ToArray();
                return definition.MakeGenericType(typeArguments);
            }

            case ITypeParameterSymbol typeParameterSymbol:
                return genericParameterMap?.TryGetValue(typeParameterSymbol.Name, out var type) == true
                    ? type
                    : throw new InvalidOperationException($"Unknown generic type parameter symbol {typeParameterSymbol}");

            case INamedTypeSymbol namedTypeSymbol:
                return GetClrType(namedTypeSymbol);

            // The element type can be a generic type parameter (T[]), which only the map can resolve
            case IArrayTypeSymbol arrayTypeSymbol when genericParameterMap is not null:
                var elementType = ResolveType(arrayTypeSymbol.ElementType, genericParameterMap);
                return arrayTypeSymbol.IsSZArray ? elementType.MakeArrayType() : elementType.MakeArrayType(arrayTypeSymbol.Rank);

            case IArrayTypeSymbol arrayTypeSymbol:
                // The ContainingAssembly of array type symbols can be null; recurse down the element types (down to the non-array element
                // type) to get the assembly.
                var containingAssembly = arrayTypeSymbol.ContainingAssembly;
                ITypeSymbol currentSymbol = arrayTypeSymbol;
                while (containingAssembly is null && currentSymbol is IArrayTypeSymbol { ElementType: var nestedTypeSymbol })
                {
                    currentSymbol = nestedTypeSymbol;
                    containingAssembly = currentSymbol.ContainingAssembly;
                }

                return GetClrTypeFromAssembly(
                    containingAssembly,
                    typeSymbol.ToDisplayString(QualifiedTypeNameSymbolDisplayFormat));

            default:
                return GetClrTypeFromAssembly(
                    typeSymbol.ContainingAssembly,
                    typeSymbol.ToDisplayString(QualifiedTypeNameSymbolDisplayFormat));
        }

        Type GetClrType(INamedTypeSymbol symbol)
        {
            if (symbol.SpecialType == SpecialType.System_Nullable_T)
            {
                return typeof(Nullable<>);
            }

            var name = symbol.ContainingType is null
                ? typeSymbol.ToDisplayString(QualifiedTypeNameSymbolDisplayFormat)
                : typeSymbol.Name;

            if (symbol.IsGenericType)
            {
                name += '`' + symbol.Arity.ToString();
            }

            if (symbol.ContainingType is not null)
            {
                var containingType = ResolveType(symbol.ContainingType);

                return containingType.GetNestedType(name)
                    ?? throw new InvalidOperationException(
                        $"Couldn't find nested type '{name}' on containing type '{containingType.Name}'");
            }

            return GetClrTypeFromAssembly(typeSymbol.ContainingAssembly, name);
        }

        Type GetClrTypeFromAssembly(IAssemblySymbol? assemblySymbol, string name)
            => (assemblySymbol is null
                    ? Type.GetType(name)!
                    : Type.GetType($"{name}, {assemblySymbol.Name}"))
                // If we can't find the Type, check the assembly where the user's DbContext type lives; this is primarily to support
                // testing, where user code is in an assembly that's built as part of the the test and loaded into a specific
                // AssemblyLoadContext (which gets unloaded later).
                ?? _additionalAssembly?.GetType(name)
                ?? throw new InvalidOperationException(
                    $"Couldn't resolve CLR type '{name}' in assembly '{assemblySymbol?.Name}'");

        Dictionary<string[], Type> LoadAnonymousTypes(IAssemblySymbol assemblySymbol)
        {
            Assembly? assembly;
            try
            {
                assembly = Assembly.Load(assemblySymbol.Name);
            }
            catch (FileNotFoundException)
            {
                // If we can't find the assembly, use the assembly where the user's DbContext type lives; this is primarily to support
                // testing, where user code is in an assembly that's built as part of the the test and loaded into a specific
                // AssemblyLoadContext (which gets unloaded later).
                assembly = _additionalAssembly
                    ?? throw new InvalidOperationException($"Could not load assembly for IAssemblySymbol '{assemblySymbol.Name}'");
            }

            // Get all the anonymous type in the assembly, and index them by the ordered names of their properties.
            // Note that anonymous types are generic, so we don't have property types in the key.

            // TODO: An alternative strategy would be to just generate the types as we need them (with ref.emit) - that's probably safer.
            // TODO: Though it may mean that the resulting CLR Type can't be anonymous (Type.IsAnonymousType()) - not sure that matters.
            return assembly.GetTypes()
                .Where(t => t.IsAnonymousType())
                .ToDictionary(t => t.GetProperties().Select(x => x.Name).ToArray(), t => t, new ArrayStructuralComparer<string>());
        }
    }

    private sealed class ArrayStructuralComparer<T> : IEqualityComparer<T[]>
    {
        public bool Equals(T[]? x, T[]? y)
            => x is null ? y is null : y is not null && x.SequenceEqual(y);

        public int GetHashCode(T[] obj)
        {
            var hashcode = new HashCode();

            foreach (var value in obj)
            {
                hashcode.Add(value);
            }

            return hashcode.ToHashCode();
        }
    }

    private Dictionary<string[], Type>? _anonymousTypeDefinitions;

    [CompilerGenerated]
    private sealed class FakeClosureFrameClass;

    private sealed class FakeFieldInfo(
        Type declaringType,
        Type fieldType,
        string name,
        bool isNonNullableReferenceType)
        : FieldInfo, IParameterNullabilityInfo
    {
        public bool IsNonNullableReferenceType { get; } = isNonNullableReferenceType;

        public override object[] GetCustomAttributes(bool inherit)
            => [];

        public override object[] GetCustomAttributes(Type attributeType, bool inherit)
            => [];

        public override bool IsDefined(Type attributeType, bool inherit)
            => false;

        public override Type DeclaringType { get; } = declaringType;

        public override string Name { get; } = name;

        public override Type? ReflectedType
            => null;

        // We implement GetValue since ExpressionTreeFuncletizer calls it to get the parameter value. In AOT generation time, we obviously
        // have no parameter values, nor do we need them for the first part of the query pipeline.
        public override object? GetValue(object? obj)
            => FieldType.IsValueType
                ? Activator.CreateInstance(FieldType)
                : FieldType == typeof(string)
                    ? "<dummy>"
                    : null;

        public override void SetValue(
            object? obj,
            object? value,
            BindingFlags invokeAttr,
            Binder? binder,
            CultureInfo? culture)
            => throw new NotSupportedException();

        public override FieldAttributes Attributes
            => FieldAttributes.Public;

        public override RuntimeFieldHandle FieldHandle
            => throw new NotSupportedException();

        public override Type FieldType { get; } = fieldType;
    }

    private sealed class FakeConstructorInfo(Type type, ParameterInfo[] parameters) : ConstructorInfo
    {
        public override object[] GetCustomAttributes(bool inherit)
            => [];

        public override object[] GetCustomAttributes(Type attributeType, bool inherit)
            => [];

        public override bool IsDefined(Type attributeType, bool inherit)
            => false;

        public override Type DeclaringType { get; } = type;

        public override string Name
            => ".ctor";

        public override Type ReflectedType
            => DeclaringType;

        public override MethodImplAttributes GetMethodImplementationFlags()
            => MethodImplAttributes.Managed;

        public override ParameterInfo[] GetParameters()
            => parameters;

        public override MethodAttributes Attributes
            => MethodAttributes.Public;

        public override RuntimeMethodHandle MethodHandle
            => throw new NotSupportedException();

        public override object Invoke(
            object? obj,
            BindingFlags invokeAttr,
            Binder? binder,
            object?[]? parameters,
            CultureInfo? culture)
            => throw new NotSupportedException();

        public override object Invoke(
            BindingFlags invokeAttr,
            Binder? binder,
            object?[]? parameters,
            CultureInfo? culture)
            => throw new NotSupportedException();
    }

    private sealed class FakeParameterInfo(string name, Type parameterType, int position) : ParameterInfo
    {
        public override ParameterAttributes Attributes
            => ParameterAttributes.In;

        public override string? Name { get; } = name;
        public override Type ParameterType { get; } = parameterType;
        public override int Position { get; } = position;

        public override MemberInfo Member
            => throw new NotSupportedException();
    }
}
