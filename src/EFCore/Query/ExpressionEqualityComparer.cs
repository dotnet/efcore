// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

// ReSharper disable SwitchStatementMissingSomeCases
// ReSharper disable ForCanBeConvertedToForeach
// ReSharper disable LoopCanBeConvertedToQuery

using System.Collections;

namespace Microsoft.EntityFrameworkCore.Query;

/// <summary>
///     A comparer which implements <see cref="IEqualityComparer{T}" /> for <see cref="Expression" />.
/// </summary>
/// <remarks>
///     See <see href="https://aka.ms/efcore-docs-providers">Implementation of database providers and extensions</see>
///     and <see href="https://aka.ms/efcore-docs-how-query-works">How EF Core queries work</see> for more information and examples.
/// </remarks>
public sealed class ExpressionEqualityComparer : IEqualityComparer<Expression?>
{
    /// <summary>
    ///     Creates a new <see cref="ExpressionEqualityComparer" />.
    /// </summary>
    private ExpressionEqualityComparer()
    {
    }

    /// <summary>
    ///     Gets an instance of <see cref="ExpressionEqualityComparer" />.
    /// </summary>
    public static ExpressionEqualityComparer Instance { get; } = new();

    /// <inheritdoc />
    public int GetHashCode(Expression obj)
    {
        if (obj == null)
        {
            return 0;
        }

        unchecked
        {
            var hash = new HashCode();
            hash.Add(obj.NodeType);
            hash.Add(obj.Type);

            switch (obj)
            {
                case BinaryExpression binaryExpression:
                    hash.Add(binaryExpression.Left, this);
                    hash.Add(binaryExpression.Right, this);
                    AddExpressionToHashIfNotNull(binaryExpression.Conversion);
                    AddToHashIfNotNull(binaryExpression.Method);

                    break;

                case BlockExpression blockExpression:
                    AddListToHash(blockExpression.Variables);
                    AddListToHash(blockExpression.Expressions);
                    break;

                case ConditionalExpression conditionalExpression:
                    hash.Add(conditionalExpression.Test, this);
                    hash.Add(conditionalExpression.IfTrue, this);
                    hash.Add(conditionalExpression.IfFalse, this);
                    break;

                case ConstantExpression constantExpression:
                    switch (constantExpression.Value)
                    {
                        case IQueryable:
                        case null:
                            break;

                        // Enumerables are compared element-wise, so they must also be hashed element-wise, regardless
                        // of their concrete type (e.g. an array and a list containing the same elements).
                        case IEnumerable enumerable:
                            foreach (var item in enumerable)
                            {
                                hash.Add(item?.GetHashCode() ?? 0);
                            }

                            break;

                        case IStructuralEquatable structuralEquatable:
                            hash.Add(structuralEquatable.GetHashCode(StructuralComparisons.StructuralEqualityComparer));
                            break;

                        default:
                            hash.Add(constantExpression.Value);
                            break;
                    }

                    break;

                case DefaultExpression:
                    // Intentionally empty. No additional members
                    break;

                case GotoExpression gotoExpression:
                    hash.Add(gotoExpression.Value, this);
                    hash.Add(gotoExpression.Kind);
                    hash.Add(gotoExpression.Target);
                    break;

                case IndexExpression indexExpression:
                    hash.Add(indexExpression.Object, this);
                    AddListToHash(indexExpression.Arguments);
                    hash.Add(indexExpression.Indexer);
                    break;

                case InvocationExpression invocationExpression:
                    hash.Add(invocationExpression.Expression, this);
                    AddListToHash(invocationExpression.Arguments);
                    break;

                case LabelExpression labelExpression:
                    AddExpressionToHashIfNotNull(labelExpression.DefaultValue);
                    hash.Add(labelExpression.Target);
                    break;

                case LambdaExpression lambdaExpression:
                    hash.Add(lambdaExpression.Body, this);
                    AddListToHash(lambdaExpression.Parameters);
                    hash.Add(lambdaExpression.ReturnType);
                    break;

                case ListInitExpression listInitExpression:
                    hash.Add(listInitExpression.NewExpression, this);
                    AddInitializersToHash(listInitExpression.Initializers);
                    break;

                case LoopExpression loopExpression:
                    hash.Add(loopExpression.Body, this);
                    AddToHashIfNotNull(loopExpression.BreakLabel);
                    AddToHashIfNotNull(loopExpression.ContinueLabel);
                    break;

                case MemberExpression memberExpression:
                    hash.Add(memberExpression.Expression, this);
                    hash.Add(memberExpression.Member);
                    break;

                case MemberInitExpression memberInitExpression:
                    hash.Add(memberInitExpression.NewExpression, this);
                    AddMemberBindingsToHash(memberInitExpression.Bindings);
                    break;

                case MethodCallExpression methodCallExpression:
                    hash.Add(methodCallExpression.Object, this);
                    AddListToHash(methodCallExpression.Arguments);
                    hash.Add(methodCallExpression.Method);
                    break;

                case NewArrayExpression newArrayExpression:
                    AddListToHash(newArrayExpression.Expressions);
                    break;

                case NewExpression newExpression:
                    AddListToHash(newExpression.Arguments);
                    hash.Add(newExpression.Constructor);

                    if (newExpression.Members != null)
                    {
                        for (var i = 0; i < newExpression.Members.Count; i++)
                        {
                            hash.Add(newExpression.Members[i]);
                        }
                    }

                    break;

                case ParameterExpression parameterExpression:
                    AddToHashIfNotNull(parameterExpression.Name);
                    break;

                case RuntimeVariablesExpression runtimeVariablesExpression:
                    AddListToHash(runtimeVariablesExpression.Variables);
                    break;

                case SwitchExpression switchExpression:
                    hash.Add(switchExpression.SwitchValue, this);
                    AddExpressionToHashIfNotNull(switchExpression.DefaultBody);
                    AddToHashIfNotNull(switchExpression.Comparison);
                    for (var i = 0; i < switchExpression.Cases.Count; i++)
                    {
                        var @case = switchExpression.Cases[i];
                        hash.Add(@case.Body, this);
                        AddListToHash(@case.TestValues);
                    }

                    break;

                case TryExpression tryExpression:
                    hash.Add(tryExpression.Body, this);
                    AddExpressionToHashIfNotNull(tryExpression.Fault);
                    AddExpressionToHashIfNotNull(tryExpression.Finally);
                    if (tryExpression.Handlers != null)
                    {
                        for (var i = 0; i < tryExpression.Handlers.Count; i++)
                        {
                            var handler = tryExpression.Handlers[i];
                            hash.Add(handler.Body, this);
                            AddExpressionToHashIfNotNull(handler.Variable);
                            AddExpressionToHashIfNotNull(handler.Filter);
                            hash.Add(handler.Test);
                        }
                    }

                    break;

                case TypeBinaryExpression typeBinaryExpression:
                    hash.Add(typeBinaryExpression.Expression, this);
                    hash.Add(typeBinaryExpression.TypeOperand);
                    break;

                case UnaryExpression unaryExpression:
                    hash.Add(unaryExpression.Operand, this);
                    AddToHashIfNotNull(unaryExpression.Method);
                    break;

                default:
                    if (obj.NodeType == ExpressionType.Extension)
                    {
                        hash.Add(obj);
                        break;
                    }

                    throw new NotSupportedException(CoreStrings.UnhandledExpressionNode(obj.NodeType));
            }

            return hash.ToHashCode();

            void AddToHashIfNotNull(object? t)
            {
                if (t != null)
                {
                    hash.Add(t);
                }
            }

            void AddExpressionToHashIfNotNull(Expression? t)
            {
                if (t != null)
                {
                    hash.Add(t, this);
                }
            }

            void AddListToHash<T>(IReadOnlyList<T> expressions)
                where T : Expression
            {
                for (var i = 0; i < expressions.Count; i++)
                {
                    hash.Add(expressions[i], this);
                }
            }

            void AddInitializersToHash(IReadOnlyList<ElementInit> initializers)
            {
                for (var i = 0; i < initializers.Count; i++)
                {
                    AddListToHash(initializers[i].Arguments);
                    hash.Add(initializers[i].AddMethod);
                }
            }

            void AddMemberBindingsToHash(IReadOnlyList<MemberBinding> memberBindings)
            {
                for (var i = 0; i < memberBindings.Count; i++)
                {
                    var memberBinding = memberBindings[i];

                    hash.Add(memberBinding.Member);
                    hash.Add(memberBinding.BindingType);

                    switch (memberBinding)
                    {
                        case MemberAssignment memberAssignment:
                            hash.Add(memberAssignment.Expression, this);
                            break;

                        case MemberListBinding memberListBinding:
                            AddInitializersToHash(memberListBinding.Initializers);
                            break;

                        case MemberMemberBinding memberMemberBinding:
                            AddMemberBindingsToHash(memberMemberBinding.Bindings);
                            break;
                    }
                }
            }
        }
    }

    /// <inheritdoc />
    public bool Equals(Expression? x, Expression? y)
        => new ExpressionComparer().Compare(x, y);

    private struct ExpressionComparer
    {
        // The parameters (or variables) in scope on each side, innermost last. Declarations in the same position of the lambdas
        // (or blocks, or catch blocks) being compared are at the same index, so that a reference to a parameter is compared by
        // the declaration it refers to rather than by name. A parameter declared again (e.g. by a nested lambda) shadows the
        // outer declaration until the nested scope is left.
        private List<ParameterExpression>? _leftScope, _rightScope;

        // The number of declarations in scope that aren't the same parameter on both sides. While there are none, a parameter
        // refers to the corresponding declaration on both sides, so a node (or list) shared by both sides is equal to itself.
        private int _differentDeclarations;

        public bool Compare(Expression? left, Expression? right)
            => IsShared(left, right)
                || left != null
                && right != null
                && left.NodeType == right.NodeType
                && left.Type == right.Type
                && left switch
                {
                    BinaryExpression leftBinary => CompareBinary(leftBinary, (BinaryExpression)right),
                    BlockExpression leftBlock => CompareBlock(leftBlock, (BlockExpression)right),
                    ConditionalExpression leftConditional => CompareConditional(leftConditional, (ConditionalExpression)right),
                    ConstantExpression leftConstant => CompareConstant(leftConstant, (ConstantExpression)right),
                    DefaultExpression => true, // Intentionally empty. No additional members
                    GotoExpression leftGoto => CompareGoto(leftGoto, (GotoExpression)right),
                    IndexExpression leftIndex => CompareIndex(leftIndex, (IndexExpression)right),
                    InvocationExpression leftInvocation => CompareInvocation(leftInvocation, (InvocationExpression)right),
                    LabelExpression leftLabel => CompareLabel(leftLabel, (LabelExpression)right),
                    LambdaExpression leftLambda => CompareLambda(leftLambda, (LambdaExpression)right),
                    ListInitExpression leftListInit => CompareListInit(leftListInit, (ListInitExpression)right),
                    LoopExpression leftLoop => CompareLoop(leftLoop, (LoopExpression)right),
                    MemberExpression leftMember => CompareMember(leftMember, (MemberExpression)right),
                    MemberInitExpression leftMemberInit => CompareMemberInit(leftMemberInit, (MemberInitExpression)right),
                    MethodCallExpression leftMethodCall => CompareMethodCall(leftMethodCall, (MethodCallExpression)right),
                    NewArrayExpression leftNewArray => CompareNewArray(leftNewArray, (NewArrayExpression)right),
                    NewExpression leftNew => CompareNew(leftNew, (NewExpression)right),
                    ParameterExpression leftParameter => CompareParameter(leftParameter, (ParameterExpression)right),
                    RuntimeVariablesExpression leftRuntimeVariables => CompareRuntimeVariables(
                        leftRuntimeVariables, (RuntimeVariablesExpression)right),
                    SwitchExpression leftSwitch => CompareSwitch(leftSwitch, (SwitchExpression)right),
                    TryExpression leftTry => CompareTry(leftTry, (TryExpression)right),
                    TypeBinaryExpression leftTypeBinary => CompareTypeBinary(leftTypeBinary, (TypeBinaryExpression)right),
                    UnaryExpression leftUnary => CompareUnary(leftUnary, (UnaryExpression)right),

                    _ => left.NodeType == ExpressionType.Extension
                        ? left.Equals(right)
                        : throw new InvalidOperationException(CoreStrings.UnhandledExpressionNode(left.NodeType))
                };

        private bool CompareBinary(BinaryExpression a, BinaryExpression b)
            => Equals(a.Method, b.Method)
                && a.IsLifted == b.IsLifted
                && a.IsLiftedToNull == b.IsLiftedToNull
                && Compare(a.Left, b.Left)
                && Compare(a.Right, b.Right)
                && Compare(a.Conversion, b.Conversion);

        private bool CompareBlock(BlockExpression a, BlockExpression b)
        {
            if (!TryDeclare(a.Variables, b.Variables))
            {
                return false;
            }

            var result = CompareExpressionList(a.Expressions, b.Expressions);
            Undeclare(a.Variables.Count);
            return result;
        }

        private bool CompareConditional(ConditionalExpression a, ConditionalExpression b)
            => Compare(a.Test, b.Test)
                && Compare(a.IfTrue, b.IfTrue)
                && Compare(a.IfFalse, b.IfFalse);

        private static bool CompareConstant(ConstantExpression a, ConstantExpression b)
        {
            var (v1, v2) = (a.Value, b.Value);

            if (Equals(v1, v2))
            {
                return true;
            }

            // Queryables are excluded from the hash code, so they can only be equal by reference (checked above).
            // They must also not be compared element-wise here, since enumerating them can execute a query.
            if (v1 is IQueryable || v2 is IQueryable)
            {
                return false;
            }

            // Both values are dispatched on, so that the comparison stays symmetric for values of different types
            // (e.g. an array and a list containing the same elements).
            return (v1, v2) switch
            {
                (IEnumerable enumerable1, IEnumerable enumerable2)
                    => enumerable1.Cast<object?>().SequenceEqual(enumerable2.Cast<object?>()),

                (IStructuralEquatable structuralEquatable1, not null)
                    => structuralEquatable1.Equals(v2, StructuralComparisons.StructuralEqualityComparer),

                _ => false
            };
        }

        private bool CompareGoto(GotoExpression a, GotoExpression b)
            => a.Kind == b.Kind
                && Equals(a.Target, b.Target)
                && Compare(a.Value, b.Value);

        private bool CompareIndex(IndexExpression a, IndexExpression b)
            => Equals(a.Indexer, b.Indexer)
                && Compare(a.Object, b.Object)
                && CompareExpressionList(a.Arguments, b.Arguments);

        private bool CompareInvocation(InvocationExpression a, InvocationExpression b)
            => Compare(a.Expression, b.Expression)
                && CompareExpressionList(a.Arguments, b.Arguments);

        private bool CompareLabel(LabelExpression a, LabelExpression b)
            => Equals(a.Target, b.Target)
                && Compare(a.DefaultValue, b.DefaultValue);

        private bool CompareLambda(LambdaExpression a, LambdaExpression b)
        {
            if (!TryDeclare(a.Parameters, b.Parameters))
            {
                return false;
            }

            var result = Compare(a.Body, b.Body);
            Undeclare(a.Parameters.Count);
            return result;
        }

        // Brings the parameters (or variables) declared by a lambda (or block, or catch block) on each side into scope, if they
        // correspond. The comparer is discarded if comparing throws, so the scope only needs to be left when comparing returns.
        private bool TryDeclare(IReadOnlyList<ParameterExpression> a, IReadOnlyList<ParameterExpression> b)
        {
            if (a.Count != b.Count)
            {
                return false;
            }

            for (var i = 0; i < a.Count; i++)
            {
                if (a[i].Type != b[i].Type || a[i].Name != b[i].Name)
                {
                    return false;
                }
            }

            var (leftScope, rightScope) = (_leftScope ??= [], _rightScope ??= []);

            for (var i = 0; i < a.Count; i++)
            {
                leftScope.Add(a[i]);
                rightScope.Add(b[i]);

                if (a[i] != b[i])
                {
                    _differentDeclarations++;
                }
            }

            return true;
        }

        // Leaves the innermost scope, which declares the given number of parameters
        private void Undeclare(int count)
        {
            var (leftScope, rightScope) = (_leftScope ?? throw new UnreachableException(), _rightScope ?? throw new UnreachableException());
            var start = leftScope.Count - count;

            for (var i = start; i < leftScope.Count; i++)
            {
                if (leftScope[i] != rightScope[i])
                {
                    _differentDeclarations--;
                }
            }

            leftScope.RemoveRange(start, count);
            rightScope.RemoveRange(start, count);
        }

        // Whether both sides are the same node (or list), which is equal to itself without being compared. A node that can't refer to
        // a parameter always is (debug info can't be compared at all).
        private readonly bool IsShared(object? a, object? b)
            => ReferenceEquals(a, b) && (a is null or ConstantExpression or DebugInfoExpression || _differentDeclarations == 0);

        private bool CompareListInit(ListInitExpression a, ListInitExpression b)
            => Compare(a.NewExpression, b.NewExpression)
                && CompareElementInitList(a.Initializers, b.Initializers);

        private bool CompareLoop(LoopExpression a, LoopExpression b)
            => Equals(a.BreakLabel, b.BreakLabel)
                && Equals(a.ContinueLabel, b.ContinueLabel)
                && Compare(a.Body, b.Body);

        private bool CompareMember(MemberExpression a, MemberExpression b)
            => Equals(a.Member, b.Member)
                && Compare(a.Expression, b.Expression);

        private bool CompareMemberInit(MemberInitExpression a, MemberInitExpression b)
            => Compare(a.NewExpression, b.NewExpression)
                && CompareMemberBindingList(a.Bindings, b.Bindings);

        private bool CompareMethodCall(MethodCallExpression a, MethodCallExpression b)
            => Equals(a.Method, b.Method)
                && Compare(a.Object, b.Object)
                && CompareExpressionList(a.Arguments, b.Arguments);

        private bool CompareNewArray(NewArrayExpression a, NewArrayExpression b)
            => CompareExpressionList(a.Expressions, b.Expressions);

        private bool CompareNew(NewExpression a, NewExpression b)
            => Equals(a.Constructor, b.Constructor)
                && CompareExpressionList(a.Arguments, b.Arguments)
                && CompareMemberList(a.Members, b.Members);

        // A parameter declared within the expressions being compared must refer to the corresponding declaration on the other
        // side; others (e.g. the parameters of an outer lambda that isn't being compared) are compared by name
        private readonly bool CompareParameter(ParameterExpression a, ParameterExpression b)
        {
            var index = _leftScope?.LastIndexOf(a) ?? -1;
            return index == (_rightScope?.LastIndexOf(b) ?? -1) && (index >= 0 || a.Name == b.Name);
        }

        private bool CompareRuntimeVariables(RuntimeVariablesExpression a, RuntimeVariablesExpression b)
            => CompareExpressionList(a.Variables, b.Variables);

        private bool CompareSwitch(SwitchExpression a, SwitchExpression b)
            => Equals(a.Comparison, b.Comparison)
                && Compare(a.SwitchValue, b.SwitchValue)
                && Compare(a.DefaultBody, b.DefaultBody)
                && CompareSwitchCaseList(a.Cases, b.Cases);

        private bool CompareTry(TryExpression a, TryExpression b)
            => Compare(a.Body, b.Body)
                && Compare(a.Fault, b.Fault)
                && Compare(a.Finally, b.Finally)
                && CompareCatchBlockList(a.Handlers, b.Handlers);

        private bool CompareTypeBinary(TypeBinaryExpression a, TypeBinaryExpression b)
            => a.TypeOperand == b.TypeOperand
                && Compare(a.Expression, b.Expression);

        private bool CompareUnary(UnaryExpression a, UnaryExpression b)
            => Equals(a.Method, b.Method)
                && a.IsLifted == b.IsLifted
                && a.IsLiftedToNull == b.IsLiftedToNull
                && Compare(a.Operand, b.Operand);

        private bool CompareExpressionList(IReadOnlyList<Expression>? a, IReadOnlyList<Expression>? b)
            => CompareList(a, b, static (ref c, x, y) => c.Compare(x, y));

        private bool CompareMemberList(IReadOnlyList<MemberInfo>? a, IReadOnlyList<MemberInfo>? b)
            => CompareList(a, b, static (ref _, x, y) => Equals(x, y));

        private bool CompareMemberBindingList(IReadOnlyList<MemberBinding> a, IReadOnlyList<MemberBinding> b)
            => CompareList(a, b, static (ref c, x, y) => c.CompareBinding(x, y));

        private bool CompareElementInitList(IReadOnlyList<ElementInit> a, IReadOnlyList<ElementInit> b)
            => CompareList(a, b, static (ref c, x, y) => c.CompareElementInit(x, y));

        private bool CompareSwitchCaseList(IReadOnlyList<SwitchCase> a, IReadOnlyList<SwitchCase> b)
            => CompareList(a, b, static (ref c, x, y) => c.CompareSwitchCase(x, y));

        private bool CompareCatchBlockList(IReadOnlyList<CatchBlock> a, IReadOnlyList<CatchBlock> b)
            => CompareList(a, b, static (ref c, x, y) => c.CompareCatchBlock(x, y));

        private delegate bool ElementComparer<in T>(ref ExpressionComparer comparer, T a, T b);

        private bool CompareList<T>(IReadOnlyList<T>? a, IReadOnlyList<T>? b, ElementComparer<T> compareElement)
        {
            if (IsShared(a, b))
            {
                return true;
            }

            if (a == null
                || b == null
                || a.Count != b.Count)
            {
                return false;
            }

            for (int i = 0, n = a.Count; i < n; i++)
            {
                if (!compareElement(ref this, a[i], b[i]))
                {
                    return false;
                }
            }

            return true;
        }

        private bool CompareBinding(MemberBinding a, MemberBinding b)
        {
            if (IsShared(a, b))
            {
                return true;
            }

            return a != null
                && b != null
                && a.BindingType == b.BindingType
                && Equals(a.Member, b.Member)
                && a switch
                {
                    MemberAssignment aMemberAssignment => Compare(aMemberAssignment.Expression, ((MemberAssignment)b).Expression),
                    MemberListBinding aMemberListBinding => CompareElementInitList(
                        aMemberListBinding.Initializers, ((MemberListBinding)b).Initializers),
                    MemberMemberBinding aMemberMemberBinding => CompareMemberBindingList(
                        aMemberMemberBinding.Bindings, ((MemberMemberBinding)b).Bindings),
                    _ => throw new InvalidOperationException(CoreStrings.UnhandledMemberBinding(a.BindingType)),
                };
        }

        private bool CompareElementInit(ElementInit a, ElementInit b)
            => Equals(a.AddMethod, b.AddMethod)
                && CompareExpressionList(a.Arguments, b.Arguments);

        private bool CompareSwitchCase(SwitchCase a, SwitchCase b)
            => Compare(a.Body, b.Body)
                && CompareExpressionList(a.TestValues, b.TestValues);

        // The variable (if any) is in scope in the filter and the body
        private bool CompareCatchBlock(CatchBlock a, CatchBlock b)
        {
            ParameterExpression[] aVariables = a.Variable == null ? [] : [a.Variable];
            ParameterExpression[] bVariables = b.Variable == null ? [] : [b.Variable];

            if (!Equals(a.Test, b.Test)
                || !TryDeclare(aVariables, bVariables))
            {
                return false;
            }

            var result = Compare(a.Filter, b.Filter) && Compare(a.Body, b.Body);
            Undeclare(aVariables.Length);
            return result;
        }
    }
}
