// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Infrastructure.Internal;
using Microsoft.EntityFrameworkCore.Query.Internal;

namespace Microsoft.EntityFrameworkCore.Query;

public class QueryCompilationContextTest
{
    [Fact]
    public void RegisterRuntimeParameter_uniquifies_name_already_registered()
    {
        var queryCompilationContext = CreateQueryCompilationContext();

        var first = queryCompilationContext.RegisterRuntimeParameter("p", CreateValueExtractor("value1"));
        var second = queryCompilationContext.RegisterRuntimeParameter("p", CreateValueExtractor("value2"));
        var third = queryCompilationContext.RegisterRuntimeParameter("p", CreateValueExtractor("value1"));

        Assert.Equal("p", first.Name);
        Assert.Equal("p1", second.Name);
        Assert.Equal("p2", third.Name);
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
    public void RegisterRuntimeParameter_preserves_concrete_complex_type_in_value_extractor()
    {
        using var context = new ComplexParameterContext();
        var complexType = (RuntimeComplexType)context.Model.FindEntityType(typeof(ComplexEntity))!
            .FindComplexProperty(nameof(ComplexEntity.Details))!.ComplexType;
        var queryCompilationContext = new PrecompiledQueryCompilationContext(context.GetService<QueryCompilationContextDependencies>());

        // The constant is lifted, but keeps its type, since RuntimeComplexType.Name isn't defined for IComplexType
        var parameter = queryCompilationContext.RegisterRuntimeParameter(
            "complexTypeName",
            Expression.Lambda(
                Expression.Property(Expression.Constant(complexType), nameof(RuntimeComplexType.Name)),
                QueryCompilationContext.QueryContextParameter));

        Assert.Equal(typeof(string), parameter.Type);

        var executor = queryCompilationContext.CreateQueryExecutorExpression<IEnumerable<int>>(
            context.Set<ComplexEntity>().Select(e => e.Id).Expression);
        var processor = context.GetService<ILiftableConstantProcessor>();
        processor.LiftConstants(executor, Expression.Parameter(typeof(MaterializerLiftableConstantContext), "context"), []);

        Assert.Contains(processor.LiftedConstants, c => c.Parameter.Type == typeof(RuntimeComplexType));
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

    private class IdEntity
    {
        public int Id { get; set; }
    }

    private class ComplexEntity
    {
        public int Id { get; set; }
        public ComplexDetails Details { get; set; } = new();
    }

    private class ComplexDetails
    {
        public int Number { get; set; }
    }

    private class ComplexParameterContext : TestContext
    {
        protected internal override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<ComplexEntity>().ComplexProperty(e => e.Details);
    }

    private class PrecompiledQueryCompilationContext(QueryCompilationContextDependencies dependencies)
        : QueryCompilationContext(dependencies, async: false)
    {
        public override bool SupportsPrecompiledQuery
            => true;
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
