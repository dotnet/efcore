// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using JetBrains.Annotations;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using static System.Linq.Expressions.Expression;

// ReSharper disable AssignNullToNotNullAttribute

namespace Microsoft.EntityFrameworkCore.Query;

public class ExpressionEqualityComparerTest
{
    [Fact]
    public void Member_init_expressions_are_compared_correctly()
    {
        var expressionComparer = ExpressionEqualityComparer.Instance;

        var addMethod = typeof(List<string>).GetTypeInfo().GetDeclaredMethod("Add")!;

        var bindingMessages = ListBind(
            typeof(Node).GetProperty("Messages")!,
            ElementInit(addMethod, Constant("Constant1")));

        var bindingDescriptions = ListBind(
            typeof(Node).GetProperty("Descriptions")!,
            ElementInit(addMethod, Constant("Constant2")));

        Expression e1 = MemberInit(
            New(typeof(Node)),
            new List<MemberBinding> { bindingMessages });

        Expression e2 = MemberInit(
            New(typeof(Node)),
            new List<MemberBinding> { bindingMessages, bindingDescriptions });

        Assert.NotEqual(expressionComparer.GetHashCode(e1), expressionComparer.GetHashCode(e2));
        Assert.False(expressionComparer.Equals(e1, e2));
        Assert.Equal(expressionComparer.GetHashCode(e1), expressionComparer.GetHashCode(e1));
        Assert.True(expressionComparer.Equals(e1, e1));
    }

    [Fact]
    public void Default_expressions_are_compared_correctly()
    {
        var expressionComparer = ExpressionEqualityComparer.Instance;

        Expression e1 = Default(typeof(int));
        Expression e2 = Default(typeof(int));
        Expression e3 = Default(typeof(string));

        Assert.Equal(expressionComparer.GetHashCode(e1), expressionComparer.GetHashCode(e2));
        Assert.NotEqual(expressionComparer.GetHashCode(e1), expressionComparer.GetHashCode(e3));
        Assert.True(expressionComparer.Equals(e1, e2));
        Assert.False(expressionComparer.Equals(e1, e3));
        Assert.Equal(expressionComparer.GetHashCode(e1), expressionComparer.GetHashCode(e1));
        Assert.True(expressionComparer.Equals(e1, e1));
    }

    [Fact]
    public void Index_expressions_are_compared_correctly()
    {
        var expressionComparer = ExpressionEqualityComparer.Instance;

        var param = Parameter(typeof(Indexable));
        var prop = typeof(Indexable).GetProperty("Item");
        var e1 = MakeIndex(param, prop, [Constant(1)]);
        var e2 = MakeIndex(param, prop, [Constant(2)]);
        var e3 = MakeIndex(param, prop, [Constant(2)]);

        Assert.Equal(ExpressionType.Index, e1.NodeType);
        Assert.NotNull(e1.Indexer);
        Assert.Equal(expressionComparer.GetHashCode(e1), expressionComparer.GetHashCode(e1));
        Assert.True(expressionComparer.Equals(e1, e1));
        Assert.NotEqual(expressionComparer.GetHashCode(e1), expressionComparer.GetHashCode(e2));
        Assert.False(expressionComparer.Equals(e1, e2));
        Assert.Equal(expressionComparer.GetHashCode(e2), expressionComparer.GetHashCode(e3));
        Assert.True(expressionComparer.Equals(e2, e3));

        param = Parameter(typeof(int[]));
        e1 = ArrayAccess(param, Constant(1));
        e2 = ArrayAccess(param, Constant(2));
        e3 = ArrayAccess(param, Constant(2));

        Assert.Equal(ExpressionType.Index, e1.NodeType);
        Assert.Null(e1.Indexer);
        Assert.Equal(expressionComparer.GetHashCode(e1), expressionComparer.GetHashCode(e1));
        Assert.True(expressionComparer.Equals(e1, e1));
        Assert.NotEqual(expressionComparer.GetHashCode(e1), expressionComparer.GetHashCode(e2));
        Assert.False(expressionComparer.Equals(e1, e2));
        Assert.Equal(expressionComparer.GetHashCode(e2), expressionComparer.GetHashCode(e3));
        Assert.True(expressionComparer.Equals(e2, e3));
    }

    [Fact]
    public void Array_constant_expressions_are_compared_correctly()
    {
        var expressionComparer = ExpressionEqualityComparer.Instance;

        var e1 = Constant(new[] { 1, 2, 3 });
        var e2 = Constant(new[] { 1, 2, 3 });
        var e3 = Constant(new[] { 1, 2, 4 });

        Assert.True(expressionComparer.Equals(e1, e2));
        Assert.False(expressionComparer.Equals(e1, e3));

        Assert.Equal(expressionComparer.GetHashCode(e1), expressionComparer.GetHashCode(e2));
        Assert.NotEqual(expressionComparer.GetHashCode(e1), expressionComparer.GetHashCode(e3));
    }

    [Fact]
    public void Collection_constant_expressions_of_different_types_are_compared_symmetrically()
    {
        var expressionComparer = ExpressionEqualityComparer.Instance;

        var array = Constant(new[] { 1, 2, 3 }, typeof(IEnumerable<int>));
        var list = Constant(new List<int> { 1, 2, 3 }, typeof(IEnumerable<int>));

        Assert.True(expressionComparer.Equals(array, list));
        Assert.True(expressionComparer.Equals(list, array));

        Assert.Equal(expressionComparer.GetHashCode(array), expressionComparer.GetHashCode(list));
    }

    [Fact]
    public void Queryable_constant_expressions_are_not_compared_by_their_elements()
    {
        var expressionComparer = ExpressionEqualityComparer.Instance;

        var queryable = new[] { 1, 2, 3 }.AsQueryable();

        Assert.True(expressionComparer.Equals(Constant(queryable), Constant(queryable)));
        Assert.False(expressionComparer.Equals(Constant(queryable), Constant(new[] { 1, 2, 3 }.AsQueryable())));
    }

    [Fact] // #30697
    public void Lambda_parameters_names_are_taken_into_account()
    {
        var expressionComparer = ExpressionEqualityComparer.Instance;

        Expression<Func<int, int>> lambda1 = x => 1;
        Expression<Func<int, int>> lambda2 = x => 1;
        Expression<Func<int, int>> lambda3 = y => 1;

        Assert.True(expressionComparer.Equals(lambda1, lambda2));
        Assert.False(expressionComparer.Equals(lambda1, lambda3));

        Assert.Equal(expressionComparer.GetHashCode(lambda1), expressionComparer.GetHashCode(lambda2));
        Assert.NotEqual(expressionComparer.GetHashCode(lambda1), expressionComparer.GetHashCode(lambda3));
    }

    [Fact]
    public void Parameters_are_compared_by_their_declaration()
    {
        var (x1, x2) = (Parameter(typeof(int), "x"), Parameter(typeof(int), "x"));
        var (y1, y2) = (Parameter(typeof(int), "x"), Parameter(typeof(int), "x"));

        // Two parameters or variables with the same name, returning the first or the second
        AssertEquality(false, Lambda(x1, x1, x2), Lambda(y2, y1, y2));
        AssertEquality(false, Block([x1, x2], x1), Block([y1, y2], y2));

        // A parameter of the lambda and one of an outer lambda that isn't being compared
        AssertEquality(false, Lambda(x1, x2), Lambda(y1, y1));

        // The same body on both sides, x1 - x2 or x2 - x1
        var difference = Subtract(x1, x2);
        AssertEquality(true, Lambda(difference, x1, x2), Lambda(difference, x1, x2));
        AssertEquality(false, Lambda(difference, x1, x2), Lambda(difference, x2, x1));

        // Debug info can't be compared, except to itself. It has no hash code.
        var debugInfo = Block(DebugInfo(SymbolDocument("test.cs"), 1, 1, 1, 2), Empty());
        Assert.True(ExpressionEqualityComparer.Instance.Equals(Lambda(debugInfo, x1), Lambda(debugInfo, y1)));

        // A nested lambda declaring a parameter that's already in scope shadows it, on one side or both, until it ends
        AssertEquality(true, Lambda(Lambda(x1, x1), x1), Lambda(Lambda(y1, y1), y1));
        AssertEquality(true, Lambda(Lambda(x2, x2), x1), Lambda(Lambda(y1, y1), y1));
        AssertEquality(false, Lambda(Lambda(x1, x2), x1), Lambda(Lambda(y1, y1), y1));
        AssertEquality(true, Lambda(Block(Lambda(x1, x1), x1), x1), Lambda(Block(Lambda(y2, y2), y1), y1));
        AssertEquality(false, Lambda(Block(Lambda(x1, x1), x1), x1), Lambda(Block(Lambda(y2, y2), y2), y1));

        // Nested catch blocks returning the message of the outer or the inner exception
        var (e1, e2) = (Parameter(typeof(Exception), "e"), Parameter(typeof(Exception), "e"));
        AssertEquality(true, NestedCatch(e1, e2, e1), NestedCatch(e2, e1, e2));
        AssertEquality(false, NestedCatch(e1, e2, e1), NestedCatch(e1, e2, e2));

        static Expression NestedCatch(ParameterExpression outer, ParameterExpression inner, ParameterExpression returned)
            => TryCatch(
                Constant(""),
                Catch(outer, TryCatch(Constant(""), Catch(inner, Property(returned, nameof(Exception.Message))))));
    }

    [Fact]
    public void Entity_query_roots_of_different_types_are_not_equal()
    {
        var expressionComparer = ExpressionEqualityComparer.Instance;

        var entityType = new Model().AddEntityType(typeof(Node), owned: false, ConfigurationSource.Explicit)!;
        var root1 = new EntityQueryRootExpression(entityType);
        var root2 = new EntityQueryRootExpression(entityType);
        var derivedRoot = new DerivedEntityQueryRootExpression(entityType);

        Assert.True(expressionComparer.Equals(root1, root2));
        Assert.Equal(expressionComparer.GetHashCode(root1), expressionComparer.GetHashCode(root2));
        Assert.False(expressionComparer.Equals(root1, derivedRoot));
        Assert.False(expressionComparer.Equals(derivedRoot, root1));
    }

    // Compares in both directions, and checks that equal expressions have the same hash code
    private static void AssertEquality(bool expected, Expression a, Expression b)
    {
        var expressionComparer = ExpressionEqualityComparer.Instance;

        Assert.Equal(expected, expressionComparer.Equals(a, b));
        Assert.Equal(expected, expressionComparer.Equals(b, a));

        if (expected)
        {
            Assert.Equal(expressionComparer.GetHashCode(a), expressionComparer.GetHashCode(b));
        }
    }

    private class DerivedEntityQueryRootExpression(IEntityType entityType) : EntityQueryRootExpression(entityType);

    private class Node
    {
        [UsedImplicitly]
        public List<string> Messages { set; get; } = null!;

        [UsedImplicitly]
        public List<string> Descriptions { set; get; } = null!;
    }

    private class Indexable
    {
        public int this[int index]
            => 0;
    }
}
