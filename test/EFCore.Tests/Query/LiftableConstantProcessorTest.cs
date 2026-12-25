// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Query;

public class LiftableConstantProcessorTest
{
    [Fact]
    public void LiftConstants_preserves_distinct_initializers_with_the_same_constructor()
    {
        var factory = new LiftableConstantFactory(new LiftableConstantExpressionDependencies());
        var constants = new Expression[]
        {
            factory.CreateLiftableConstant(
                new InitializerValue { Value = 1 }, _ => new InitializerValue { Value = 1 }, "first", typeof(object)),
            factory.CreateLiftableConstant(
                new InitializerValue { Value = 2 }, _ => new InitializerValue { Value = 2 }, "second", typeof(object)),
            factory.CreateLiftableConstant(
                new List<int>(3) { 1 }, _ => new List<int>(Math.Max(2, 3)) { 1 }, "third", typeof(object)),
            factory.CreateLiftableConstant(
                new List<int>(3) { 2, 3 }, _ => new List<int>(Math.Max(2, 3)) { 2, 3 }, "fourth", typeof(object)),
            factory.CreateLiftableConstant(new List<int>(3), _ => new List<int>(Math.Max(2, 3)), "fifth", typeof(object))
        };
        var processor = new LiftableConstantProcessor(null!);
        var lifted = processor.LiftConstants(
            Expression.NewArrayInit(typeof(object), constants),
            Expression.Parameter(typeof(MaterializerLiftableConstantContext), "context"),
            []);

        // The common constructor argument is still extracted
        Assert.Single(processor.LiftedConstants, c => c.Expression is MethodCallExpression { Method.Name: nameof(Math.Max) });

        var body = Expression.Block(
            processor.LiftedConstants.Select(c => c.Parameter),
            processor.LiftedConstants.Select(c => (Expression)Expression.Assign(c.Parameter, c.Expression)).Append(lifted));
        var values = Expression.Lambda<Func<object[]>>(body).Compile()();

        Assert.Collection(
            values,
            v => Assert.Equal(1, Assert.IsType<InitializerValue>(v).Value),
            v => Assert.Equal(2, Assert.IsType<InitializerValue>(v).Value),
            v => Assert.Equal([1], Assert.IsType<List<int>>(v)),
            v => Assert.Equal([2, 3], Assert.IsType<List<int>>(v)),
            v => Assert.Empty(Assert.IsType<List<int>>(v)));
    }

    private sealed class InitializerValue
    {
        public int Value { get; set; }
    }
}
