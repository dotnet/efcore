// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Metadata.Internal;

namespace Microsoft.EntityFrameworkCore.Query;

public class QueryCompilationContextTest
{
    [Fact]
    public void RegisterRuntimeParameter_preserves_constant_type_for_RuntimeProperty()
    {
        using var context = new TestContext();
        var property = (RuntimeProperty)context.Model.FindEntityType(typeof(TestEntity))!.FindProperty(nameof(TestEntity.Id))!;
        var compilationContext = new PrecompiledQueryCompilationContext(
            context.GetService<QueryCompilationContextDependencies>(),
            async: false);

        var parameter = compilationContext.RegisterRuntimeParameter(
            "propertyName",
            Expression.Lambda(
                Expression.Property(Expression.Constant(property), nameof(RuntimeProperty.Name)),
                QueryCompilationContext.QueryContextParameter));

        Assert.Equal("propertyName", parameter.Name);
        Assert.Equal(typeof(string), parameter.Type);
    }

    private sealed class PrecompiledQueryCompilationContext(
        QueryCompilationContextDependencies dependencies,
        bool async)
        : QueryCompilationContext(dependencies, async)
    {
        public override bool SupportsPrecompiledQuery
            => true;
    }

    private sealed class TestEntity
    {
        public int Id { get; set; }
    }

    private sealed class TestContext : DbContext
    {
        public DbSet<TestEntity> TestEntities { get; set; } = null!;

        protected internal override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder
                .UseInternalServiceProvider(InMemoryFixture.DefaultServiceProvider)
                .UseInMemoryDatabase(Guid.NewGuid().ToString());
    }
}
