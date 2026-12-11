// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using Microsoft.EntityFrameworkCore.Infrastructure.Internal;

namespace Microsoft.EntityFrameworkCore.Query;

public class QueryCompilationContextTest
{
    [Fact]
    public void RegisterRuntimeParameter_reuses_name_for_equal_value_extractor()
    {
        var queryCompilationContext = CreateQueryCompilationContext();

        var first = queryCompilationContext.RegisterRuntimeParameter("p", CreateValueExtractor("value"));
        var second = queryCompilationContext.RegisterRuntimeParameter("p", CreateValueExtractor("value"));

        Assert.Equal("p", first.Name);
        Assert.Equal("p", second.Name);
    }

    [Fact]
    public void RegisterRuntimeParameter_uniquifies_name_for_different_value_extractor()
    {
        var queryCompilationContext = CreateQueryCompilationContext();

        var first = queryCompilationContext.RegisterRuntimeParameter("p", CreateValueExtractor("value1"));
        var second = queryCompilationContext.RegisterRuntimeParameter("p", CreateValueExtractor("value2"));
        var third = queryCompilationContext.RegisterRuntimeParameter("p", CreateValueExtractor("value3"));
        var secondAgain = queryCompilationContext.RegisterRuntimeParameter("p", CreateValueExtractor("value2"));

        Assert.Equal("p", first.Name);
        Assert.NotEqual(first.Name, second.Name);
        Assert.NotEqual(first.Name, third.Name);
        Assert.NotEqual(second.Name, third.Name);
        Assert.Equal(second.Name, secondAgain.Name);
    }

    [Fact]
    public void RegisterRuntimeParameter_uniquifies_name_for_value_extractors_with_different_collections_of_equal_elements()
    {
        var queryCompilationContext = CreateQueryCompilationContext();

        // The sets contain the same element, but Contains("a") is false for the first and true for the second
        var first = queryCompilationContext.RegisterRuntimeParameter("p", CreateContainsValueExtractor(StringComparer.Ordinal));
        var second = queryCompilationContext.RegisterRuntimeParameter("p", CreateContainsValueExtractor(StringComparer.OrdinalIgnoreCase));

        Assert.NotEqual(first.Name, second.Name);

        return;

        static LambdaExpression CreateContainsValueExtractor(StringComparer comparer)
            => Expression.Lambda(
                Expression.Call(
                    Expression.Constant(new HashSet<string>(comparer) { "A" }),
                    nameof(HashSet<>.Contains),
                    Type.EmptyTypes,
                    Expression.Constant("a")),
                QueryCompilationContext.QueryContextParameter);
    }

    [Theory]
    [InlineData(true), InlineData(false)]
    public void RegisterRuntimeParameter_uniquifies_name_for_value_extractors_with_collections_of_different_types(bool arrayFirst)
    {
        var queryCompilationContext = CreateQueryCompilationContext();

        // Both collections contain the same element, but Contains("a") is false for the array and true for the set
        var array = CreateContainsValueExtractor(["A"]);
        var set = CreateContainsValueExtractor(new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "A" });

        var first = queryCompilationContext.RegisterRuntimeParameter("p", arrayFirst ? array : set);
        var second = queryCompilationContext.RegisterRuntimeParameter("p", arrayFirst ? set : array);

        Assert.NotEqual(first.Name, second.Name);

        return;

        static LambdaExpression CreateContainsValueExtractor(IEnumerable<string> values)
            => Expression.Lambda(
                Expression.Call(
                    typeof(Enumerable), nameof(Enumerable.Contains), [typeof(string)],
                    Expression.Constant(values, typeof(IEnumerable<string>)),
                    Expression.Constant("a")),
                QueryCompilationContext.QueryContextParameter);
    }

    [Fact]
    public void RegisterRuntimeParameter_uniquifies_name_for_value_extractors_with_equal_constants_that_behave_differently()
    {
        var queryCompilationContext = CreateQueryCompilationContext();

        // The values are equal (the same instant), but their offsets differ
        var utc = DateTimeOffset.UnixEpoch;
        var utcPlus8 = utc.ToOffset(TimeSpan.FromHours(8));

        var first = queryCompilationContext.RegisterRuntimeParameter("p", CreateOffsetValueExtractor(utc));
        var second = queryCompilationContext.RegisterRuntimeParameter("p", CreateOffsetValueExtractor(utcPlus8));

        Assert.NotEqual(first.Name, second.Name);

        // The values are structurally equal, but their payloads differ
        var token1 = new StructuralToken(1);
        var token2 = new StructuralToken(2);

        var third = queryCompilationContext.RegisterRuntimeParameter("q", CreatePayloadValueExtractor(token1));
        var fourth = queryCompilationContext.RegisterRuntimeParameter("q", CreatePayloadValueExtractor(token2));

        Assert.NotEqual(third.Name, fourth.Name);
        Assert.Equal(0, token1.Comparisons + token2.Comparisons);

        // 0 and -0 are equal, but distinguishable (e.g. 1 / -0 is negative infinity), as are 1.0m and 1.00m (their scales differ)
        var fifth = queryCompilationContext.RegisterRuntimeParameter("r", CreateValueExtractor(0.0));
        var sixth = queryCompilationContext.RegisterRuntimeParameter("r", CreateValueExtractor(-0.0));
        var seventh = queryCompilationContext.RegisterRuntimeParameter("s", CreateValueExtractor(1.0m));
        var eighth = queryCompilationContext.RegisterRuntimeParameter("s", CreateValueExtractor(1.00m));

        Assert.NotEqual(fifth.Name, sixth.Name);
        Assert.NotEqual(seventh.Name, eighth.Name);

        static LambdaExpression CreateOffsetValueExtractor(DateTimeOffset value)
            => Expression.Lambda(
                Expression.Property(Expression.Constant(value), nameof(DateTimeOffset.Offset)),
                QueryCompilationContext.QueryContextParameter);

        static LambdaExpression CreatePayloadValueExtractor(StructuralToken value)
            => Expression.Lambda(
                Expression.Field(Expression.Constant(value), nameof(StructuralToken.Payload)),
                QueryCompilationContext.QueryContextParameter);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("x")]
    public void RegisterRuntimeParameter_uniquifies_name_for_value_extractors_with_lambdas_returning_different_parameters(
        string? parameterName)
    {
        var queryCompilationContext = CreateQueryCompilationContext();

        // The nested lambdas' parameters have the same name, but the first returns 1 and the second 2
        var first = queryCompilationContext.RegisterRuntimeParameter("p", CreateValueExtractor(returnFirst: true));
        var second = queryCompilationContext.RegisterRuntimeParameter("p", CreateValueExtractor(returnFirst: false));

        Assert.NotEqual(first.Name, second.Name);

        LambdaExpression CreateValueExtractor(bool returnFirst)
        {
            var x = Expression.Parameter(typeof(int), parameterName);
            var y = Expression.Parameter(typeof(int), parameterName);

            return Expression.Lambda(
                Expression.Invoke(Expression.Lambda(returnFirst ? x : y, x, y), Expression.Constant(1), Expression.Constant(2)),
                QueryCompilationContext.QueryContextParameter);
        }
    }

    [Fact]
    public void RegisterRuntimeParameter_uniquifies_name_for_value_extractors_with_debug_info()
    {
        var queryCompilationContext = CreateQueryCompilationContext();

        // ExpressionEqualityComparer can't compare DebugInfo nodes
        var first = queryCompilationContext.RegisterRuntimeParameter("p", CreateValueExtractor(1));
        var second = queryCompilationContext.RegisterRuntimeParameter("p", CreateValueExtractor(2));

        Assert.NotEqual(first.Name, second.Name);

        static LambdaExpression CreateValueExtractor(int value)
            => Expression.Lambda(
                Expression.Block(
                    Expression.DebugInfo(Expression.SymbolDocument("provider.cs"), 1, 1, 1, 3),
                    Expression.Constant(value)),
                QueryCompilationContext.QueryContextParameter);
    }

    [Fact]
    public void RegisterRuntimeParameter_does_not_enumerate_collections_of_value_extractors()
    {
        var queryCompilationContext = CreateQueryCompilationContext();
        var enumerations = 0;

        queryCompilationContext.RegisterRuntimeParameter("p", CreateFirstValueExtractor(GetValues()));
        queryCompilationContext.RegisterRuntimeParameter("p", CreateFirstValueExtractor(GetValues()));

        Assert.Equal(0, enumerations);

        IEnumerable<string> GetValues()
        {
            enumerations++;
            yield return "A";
        }

        static LambdaExpression CreateFirstValueExtractor(IEnumerable<string> values)
            => Expression.Lambda(
                Expression.Call(
                    typeof(Enumerable), nameof(Enumerable.First), [typeof(string)],
                    Expression.Constant(values, typeof(IEnumerable<string>))),
                QueryCompilationContext.QueryContextParameter);
    }

    [Fact]
    public void RegisterRuntimeParameter_reuses_name_for_value_extractors_with_equal_complex_property_chains()
    {
        var queryCompilationContext = CreateQueryCompilationContext();

        // A new chain is created each time the same complex property is accessed
        var first = queryCompilationContext.RegisterRuntimeParameter("p", CreateChainValueExtractor());
        var second = queryCompilationContext.RegisterRuntimeParameter("p", CreateChainValueExtractor());

        Assert.Equal("p", first.Name);
        Assert.Equal("p", second.Name);

        static LambdaExpression CreateChainValueExtractor()
            => Expression.Lambda(
                Expression.Constant(new List<IComplexProperty>(), typeof(List<IComplexProperty>)),
                QueryCompilationContext.QueryContextParameter);
    }

    private static LambdaExpression CreateValueExtractor(object value)
        => Expression.Lambda(Expression.Constant(value), QueryCompilationContext.QueryContextParameter);

    private static QueryCompilationContext CreateQueryCompilationContext()
        => new(
            new QueryCompilationContextDependencies(
                model: null!,
                queryTranslationPreprocessorFactory: null!,
                queryableMethodTranslatingExpressionVisitorFactory: null!,
                queryTranslationPostprocessorFactory: null!,
                shapedQueryCompilingExpressionVisitorFactory: null!,
                liftableConstantFactory: null!,
                liftableConstantProcessor: null!,
                new ExecutionStrategyTest.TestExecutionStrategy(new TestContext()),
                new CurrentDbContext(new TestContext()),
                contextOptions: null!,
                logger: null!,
                new TestInterceptors()),
            async: false);

    // Structurally equal to any other StructuralToken, whatever its payload
    private sealed class StructuralToken(int payload) : IStructuralEquatable
    {
        public readonly int Payload = payload;

        public int Comparisons { get; private set; }

        public bool Equals(object? other, IEqualityComparer comparer)
        {
            Comparisons++;
            return other is StructuralToken;
        }

        public int GetHashCode(IEqualityComparer comparer)
            => 0;
    }

    private class TestInterceptors : IInterceptors
    {
        public TInterceptor Aggregate<TInterceptor>()
            where TInterceptor : class, IInterceptor
            => null!;
    }

    private class TestContext : DbContext
    {
        protected internal override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder.UseInMemoryDatabase(databaseName: nameof(QueryCompilationContextTest));
    }
}
