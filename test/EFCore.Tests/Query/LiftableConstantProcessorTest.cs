// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Query;

public class LiftableConstantProcessorTest
{
    [Fact]
    public void LiftConstants_preserves_distinct_member_initializers_with_the_same_constructor()
    {
        var factory = new LiftableConstantFactory(new LiftableConstantExpressionDependencies());
        var first = factory.CreateLiftableConstant(
            new InitializerValue { Value = 1 }, _ => new InitializerValue { Value = 1 }, "first", typeof(InitializerValue));
        var second = factory.CreateLiftableConstant(
            new InitializerValue { Value = 2 }, _ => new InitializerValue { Value = 2 }, "second", typeof(InitializerValue));
        var processor = new LiftableConstantProcessor(null!);
        var lifted = processor.LiftConstants(
            Expression.NewArrayInit(typeof(InitializerValue), first, second),
            Expression.Parameter(typeof(MaterializerLiftableConstantContext), "context"),
            []);

        var body = Expression.Block(
            processor.LiftedConstants.Select(c => c.Parameter),
            processor.LiftedConstants.Select(c => (Expression)Expression.Assign(c.Parameter, c.Expression)).Append(lifted));
        var values = Expression.Lambda<Func<InitializerValue[]>>(body).Compile()();

        Assert.Collection(values, firstValue => Assert.Equal(1, firstValue.Value), secondValue => Assert.Equal(2, secondValue.Value));
    }

    private sealed class InitializerValue
    {
        public int Value { get; set; }
    }
}
