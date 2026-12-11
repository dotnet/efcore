// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore.Infrastructure.Internal;
using Microsoft.EntityFrameworkCore.Query.Internal;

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
    public void RegisterRuntimeParameter_distinguishes_equal_constants_when_the_extractor_observes_identity()
    {
        var queryCompilationContext = CreateQueryCompilationContext();
        var reference = new string('x', 1);
        var other = new string('x', 1);
        var firstExtractor = CreateIdentityExtractor(reference);
        var secondExtractor = CreateIdentityExtractor(other);

        Assert.NotSame(reference, other);
        Assert.True(firstExtractor.Compile(preferInterpretation: true)(null!));
        Assert.False(secondExtractor.Compile(preferInterpretation: true)(null!));

        var first = queryCompilationContext.RegisterRuntimeParameter("p", firstExtractor);
        var second = queryCompilationContext.RegisterRuntimeParameter("p", secondExtractor);

        Assert.NotEqual(first.Name, second.Name);

        Expression<Func<QueryContext, bool>> CreateIdentityExtractor(string value)
            => Expression.Lambda<Func<QueryContext, bool>>(
                Expression.ReferenceEqual(Expression.Constant(value, typeof(object)), Expression.Constant(reference, typeof(object))),
                QueryCompilationContext.QueryContextParameter);
    }

    [Fact]
    public void RegisterRuntimeParameter_distinguishes_identity_of_a_constant_also_used_as_a_parameter_name()
    {
        using var context = new TestContext();
        var queryContext = context.GetService<IQueryContextFactory>().Create();
        queryContext.Parameters["p"] = 0;
        var queryCompilationContext = CreateQueryCompilationContext();
        var reference = new string('p', 1);
        var firstExtractor = CreateValueExtractor(reference);
        var secondExtractor = CreateValueExtractor(new string('p', 1));

        Assert.True(firstExtractor.Compile(preferInterpretation: true)(queryContext));
        Assert.False(secondExtractor.Compile(preferInterpretation: true)(queryContext));

        var first = queryCompilationContext.RegisterRuntimeParameter("p", firstExtractor);
        var second = queryCompilationContext.RegisterRuntimeParameter("p", secondExtractor);

        Assert.NotEqual(first.Name, second.Name);

        Expression<Func<QueryContext, bool>> CreateValueExtractor(string value)
        {
            var contextParameter = QueryCompilationContext.QueryContextParameter;
            var name = Expression.Constant(value);
            var parameters = Expression.Property(contextParameter, nameof(QueryContext.Parameters));
            return Expression.Lambda<Func<QueryContext, bool>>(
                Expression.Block(
                    Expression.Property(parameters, "Item", name),
                    Expression.ReferenceEqual(name, Expression.Constant(reference))),
                contextParameter);
        }
    }

    [Fact]
    public void RegisterRuntimeParameter_distinguishes_capacity_of_a_list_also_passed_to_an_EF_method()
    {
        var queryCompilationContext = CreateQueryCompilationContext();
        var firstExtractor = CreateValueExtractor(1);
        var secondExtractor = CreateValueExtractor(2);

        Assert.Equal(1, firstExtractor.Compile()(null!));
        Assert.Equal(2, secondExtractor.Compile()(null!));

        var first = queryCompilationContext.RegisterRuntimeParameter("p", firstExtractor);
        var second = queryCompilationContext.RegisterRuntimeParameter("p", secondExtractor);

        Assert.NotEqual(first.Name, second.Name);

        static Expression<Func<QueryContext, int>> CreateValueExtractor(int capacity)
        {
            var chain = Expression.Constant(new List<IComplexProperty>(capacity));
            return Expression.Lambda<Func<QueryContext, int>>(
                Expression.Block(
                    Expression.Call(
                        typeof(QueryCompilationContextTest).GetMethod(
                            nameof(ReadParameter), BindingFlags.NonPublic | BindingFlags.Static)!,
                        Expression.Default(typeof(object)),
                        Expression.Constant("p"),
                        chain),
                    Expression.Property(chain, nameof(List<>.Capacity))),
                QueryCompilationContext.QueryContextParameter);
        }
    }

    [Fact]
    public void RegisterRuntimeParameter_accepts_nested_lambdas_that_rebind_the_query_context_parameter()
    {
        var queryCompilationContext = CreateQueryCompilationContext();
        var queryContextParameter = QueryCompilationContext.QueryContextParameter;
        var firstExtractor = CreateValueExtractor(1);
        var secondExtractor = CreateValueExtractor(2);

        Assert.Equal(1, firstExtractor.Compile()(null!));
        Assert.Equal(2, secondExtractor.Compile()(null!));

        var first = queryCompilationContext.RegisterRuntimeParameter("p", firstExtractor);
        var second = queryCompilationContext.RegisterRuntimeParameter("p", secondExtractor);

        Assert.NotEqual(first.Name, second.Name);

        Expression<Func<QueryContext, int>> CreateValueExtractor(int value)
            => Expression.Lambda<Func<QueryContext, int>>(
                Expression.Invoke(Expression.Lambda(Expression.Constant(value), queryContextParameter), queryContextParameter),
                queryContextParameter);
    }

    [Fact]
    public void RegisterRuntimeParameter_distinguishes_complex_property_lists_with_different_capacity()
    {
        var queryCompilationContext = CreateQueryCompilationContext();
        var first = queryCompilationContext.RegisterRuntimeParameter("p", CreateCapacityExtractor(1));
        var second = queryCompilationContext.RegisterRuntimeParameter("p", CreateCapacityExtractor(2));

        Assert.NotEqual(first.Name, second.Name);

        static LambdaExpression CreateCapacityExtractor(int capacity)
            => Expression.Lambda(
                Expression.Property(Expression.Constant(new List<IComplexProperty>(capacity)), nameof(List<>.Capacity)),
                QueryCompilationContext.QueryContextParameter);
    }

    [Fact]
    public void RegisterRuntimeParameter_distinguishes_empty_sequence_constants_with_different_runtime_types()
    {
        var queryCompilationContext = CreateQueryCompilationContext();
        var first = queryCompilationContext.RegisterRuntimeParameter("p", CreateTypeCheckExtractor(string.Empty));
        var second = queryCompilationContext.RegisterRuntimeParameter("p", CreateTypeCheckExtractor(new List<IComplexProperty>()));

        Assert.NotEqual(first.Name, second.Name);

        static LambdaExpression CreateTypeCheckExtractor(object value)
            => Expression.Lambda(
                Expression.TypeIs(Expression.Constant(value, typeof(object)), typeof(string)),
                QueryCompilationContext.QueryContextParameter);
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
    public void RegisterRuntimeParameter_uniquifies_name_for_value_extractors_with_dynamic_nodes()
    {
        var queryCompilationContext = CreateQueryCompilationContext();
        var binder = new ConstantBinder();

        // ExpressionEqualityComparer can't compare Dynamic nodes
        var first = queryCompilationContext.RegisterRuntimeParameter("p", CreateValueExtractor());
        var second = queryCompilationContext.RegisterRuntimeParameter("p", CreateValueExtractor());

        Assert.NotEqual(first.Name, second.Name);

        LambdaExpression CreateValueExtractor()
            => Expression.Lambda(
                Expression.Dynamic(binder, typeof(object), Expression.Constant(1)),
                QueryCompilationContext.QueryContextParameter);
    }

    [Fact]
    public void RegisterRuntimeParameter_types_parameter_by_value_extractor_body()
    {
        var queryCompilationContext = CreateQueryCompilationContext();

        var parameter = queryCompilationContext.RegisterRuntimeParameter(
            "p",
            Expression.Lambda<Func<QueryContext, object>>(Expression.Constant("value"), QueryCompilationContext.QueryContextParameter));

        Assert.Equal(typeof(string), parameter.Type);
    }

    [Fact]
    public void Runtime_parameter_registered_before_query_compilation_does_not_replace_query_parameter_with_same_name()
    {
        using var context = new EarlyRuntimeParameterContext();
        var p = 1;

        // The query's parameter names aren't known yet when the runtime parameter is registered, so it's added to the parameter
        // dictionary and fails on the duplicate name, rather than replacing the value of the captured variable
        Assert.Throws<ArgumentException>(() => context.Set<IdEntity>().Where(e => e.Id == p).ToList());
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
    public void RegisterRuntimeParameter_reuses_name_for_value_extractors_passing_equal_names_and_complex_property_chains_to_EF()
    {
        var queryCompilationContext = CreateQueryCompilationContext();

        // A new chain is created each time the same complex property is accessed, and the parameter's name needn't be the same
        // string. The methods of this test assembly count as EF Core's, like those of its providers.
        var first = queryCompilationContext.RegisterRuntimeParameter("p", CreateValueExtractor());
        var second = queryCompilationContext.RegisterRuntimeParameter("p", CreateValueExtractor());

        Assert.Equal("p", first.Name);
        Assert.Equal("p", second.Name);

        static LambdaExpression CreateValueExtractor()
            => Expression.Lambda(
                Expression.Call(
                    typeof(QueryCompilationContextTest).GetMethod(nameof(ReadParameter), BindingFlags.NonPublic | BindingFlags.Static)!,
                    Expression.MakeIndex(
                        Expression.Property(QueryCompilationContext.QueryContextParameter, nameof(QueryContext.Parameters)),
                        typeof(Dictionary<string, object?>).GetProperty("Item", [typeof(string)]),
                        [Expression.Constant(new string('p', 1))]),
                    Expression.Constant(new string('p', 1)),
                    Expression.Constant(new List<IComplexProperty>(), typeof(List<IComplexProperty>))),
                QueryCompilationContext.QueryContextParameter);
    }

    private static object? ReadParameter(object? value, string name, List<IComplexProperty> complexPropertyChain)
        => value;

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

    private sealed class ConstantBinder : CallSiteBinder
    {
        public override Expression Bind(object[] args, ReadOnlyCollection<ParameterExpression> parameters, LabelTarget returnLabel)
            => Expression.Return(returnLabel, Expression.Constant(1, typeof(object)));
    }

    private class IdEntity
    {
        public int Id { get; set; }
    }

    private class EarlyRuntimeParameterContext : DbContext
    {
        protected internal override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder
                .UseInMemoryDatabase(nameof(EarlyRuntimeParameterContext))
                .ReplaceService<IQueryCompilationContextFactory, EarlyRuntimeParameterQueryCompilationContextFactory>();

        protected internal override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<IdEntity>();
    }

    private class EarlyRuntimeParameterQueryCompilationContextFactory(QueryCompilationContextDependencies dependencies)
        : QueryCompilationContextFactory(dependencies)
    {
        public override QueryCompilationContext Create(bool async)
            => new EarlyRuntimeParameterQueryCompilationContext(Dependencies, async);
    }

    // Registers a runtime parameter named like the query's captured variable before compiling the query
    private class EarlyRuntimeParameterQueryCompilationContext(QueryCompilationContextDependencies dependencies, bool async)
        : QueryCompilationContext(dependencies, async)
    {
        public override Expression<Func<QueryContext, TResult>> CreateQueryExecutorExpression<TResult>(Expression query)
        {
            RegisterRuntimeParameter("p", Expression.Lambda(Expression.Constant(2, typeof(object)), QueryContextParameter));

            return base.CreateQueryExecutorExpression<TResult>(query);
        }
    }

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
