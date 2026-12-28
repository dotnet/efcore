// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore.Infrastructure.Internal;
using Microsoft.EntityFrameworkCore.Query.Internal;

namespace Microsoft.EntityFrameworkCore.Query;

public class QueryCompilationContextTest
{
    [Fact]
    public void RegisterRuntimeParameter_reuses_name_only_for_equal_simple_value_extractor()
    {
        AssertNames(
            ["p", "p1", "p", "p1"],
            Expression.Constant("value1"), Expression.Constant("value2"), Expression.Constant("value1"), Expression.Constant("value2"));

        // Metadata of the model, and chains of complex properties
        var entityType = CreateComplexEntityType();
        var (first, second) = (entityType.FindComplexProperty("First")!, entityType.FindComplexProperty("Second")!);
        AssertNames(["p", "p1", "p", "p1"], Constant(first), Constant(second), Constant(first), Constant(second));
        AssertNames(["p", "p1", "p", "p1"], Chain(first), Chain(first, second), Chain(first), Chain(first, second));

        // Other metadata can be equal without being the same (e.g. columns of the same name in different models)
        AssertNames(["p", "p1"], Constant(new NamedAnnotatable("name")), Constant(new NamedAnnotatable("name")));

        // Equal floating point numbers can be told apart (e.g. 0.0 and -0.0)
        AssertNames(["p", "p1"], Expression.Constant(0.0), Expression.Constant(0.0));

        // A string typed as object is equal to a char array with the same characters
        var (chars, @string) = (Expression.Constant(new[] { 'x' }, typeof(object)), Expression.Constant("x", typeof(object)));
        AssertNames(["p", "p1"], chars, @string);
        AssertNames(["p", "p1"], @string, chars);

        // The comparer throws for debug info and dynamic nodes, and compares extension nodes with their own Equals
        var debugInfo = Expression.Block(
            Expression.DebugInfo(Expression.SymbolDocument("test.cs"), 1, 1, 1, 2), Expression.Constant("value"));
        var dynamic = Expression.MakeDynamic(
            typeof(Func<CallSite, string, object>), new ThrowingCallSiteBinder(), Expression.Constant("value"));
        var extension = new QueryParameterExpression("value", typeof(string));
        AssertNames(["p", "p1"], debugInfo, debugInfo);
        AssertNames(["p", "p1"], dynamic, dynamic);
        AssertNames(["p", "p1"], extension, extension);

        static Expression Constant(IReadOnlyAnnotatable metadata)
            => Expression.Constant(metadata, typeof(IReadOnlyAnnotatable));

        static Expression Chain(params List<IComplexProperty> complexProperties)
            => Expression.Constant(complexProperties);

        // Registers a runtime parameter named "p" for each value extractor
        static void AssertNames(string[] expected, params Expression[] valueExtractorBodies)
        {
            var queryCompilationContext = CreateQueryCompilationContext();

            Assert.Equal(
                expected,
                valueExtractorBodies.Select(b => queryCompilationContext.RegisterRuntimeParameter(
                    "p", Expression.Lambda(b, QueryCompilationContext.QueryContextParameter)).Name));
        }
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
    public void Runtime_parameter_registered_before_query_compilation_is_added_and_later_ones_assigned()
    {
        using var context = new EarlyRuntimeParameterContext();
        context.Add(new IdEntity { Id = 1 });
        context.SaveChanges();
        var p = 1;

        // The query's parameter names aren't known yet when the runtime parameter "p" is registered, so it's added to the
        // parameter dictionary and fails on the duplicate name, rather than replacing the value of the captured variable
        Assert.Throws<ArgumentException>(() => context.Set<IdEntity>().Where(e => e.Id == p).ToList());

        // Runtime parameters registered while compiling the query skip the names of the query's parameters, and are assigned, so
        // one can take the name of an unused argument of a compiled query
        var query = EF.CompileQuery(
            (EarlyRuntimeParameterContext ctx, IdEntity entity, int entity_equality_entity_Id, int entity_equality_entity_Id1)
                => ctx.Set<IdEntity>().Where(e => e == entity && e.Id >= entity_equality_entity_Id).Select(e => e.Id));

        Assert.Equal([1], query(context, new IdEntity { Id = 1 }, 1, 2).ToList());
        Assert.Empty(query(context, new IdEntity { Id = 1 }, 2, 2));
    }

    private static IEntityType CreateComplexEntityType()
    {
        var modelBuilder = InMemoryTestHelpers.Instance.CreateConventionBuilder();
        modelBuilder.Entity<ComplexEntity>(b =>
        {
            b.ComplexProperty(e => e.First);
            b.ComplexProperty(e => e.Second);
        });

        return modelBuilder.FinalizeModel().FindEntityType(typeof(ComplexEntity))!;
    }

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

    private class IdEntity
    {
        public int Id { get; set; }
    }

    private class ComplexEntity
    {
        public int Id { get; set; }
        public ComplexValue First { get; set; } = null!;
        public ComplexValue Second { get; set; } = null!;
    }

    private class ComplexValue
    {
        public string Value { get; set; } = null!;
    }

    private class NamedAnnotatable(string name) : Annotatable
    {
        private readonly string _name = name;

        public override bool Equals(object? obj)
            => obj is NamedAnnotatable other && other._name == _name;

        public override int GetHashCode()
            => _name.GetHashCode();
    }

    private class ThrowingCallSiteBinder : CallSiteBinder
    {
        public override Expression Bind(object[] args, ReadOnlyCollection<ParameterExpression> parameters, LabelTarget returnLabel)
            => throw new UnreachableException();
    }

    private class EarlyRuntimeParameterContext : DbContext
    {
        private static readonly IServiceProvider ServiceProvider = InMemoryTestHelpers.Instance.CreateServiceProvider(
            new ServiceCollection()
                .AddScoped<IQueryCompilationContextFactory, EarlyRuntimeParameterQueryCompilationContextFactory>());

        protected internal override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder
                .UseInternalServiceProvider(ServiceProvider)
                .UseInMemoryDatabase(nameof(EarlyRuntimeParameterContext));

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

    private class TestInterceptors : IInterceptors
    {
        public TInterceptor Aggregate<TInterceptor>()
            where TInterceptor : class, IInterceptor
            => null!;
    }

    private class TestContext : DbContext
    {
        protected internal override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder
                .UseInternalServiceProvider(InMemoryFixture.DefaultServiceProvider)
                .UseInMemoryDatabase(databaseName: nameof(QueryCompilationContextTest));
    }
}
