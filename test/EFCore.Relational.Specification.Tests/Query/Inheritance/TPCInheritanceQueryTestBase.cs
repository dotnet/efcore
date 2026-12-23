// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Diagnostics.Internal;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.TestModels.InheritanceModel;

namespace Microsoft.EntityFrameworkCore.Query.Inheritance;

public abstract class TPCInheritanceQueryTestBase<TFixture> : InheritanceQueryTestBase<TFixture>
    where TFixture : TPCInheritanceQueryFixture, new()
{
    protected TPCInheritanceQueryTestBase(TFixture fixture, ITestOutputHelper testOutputHelper)
        : base(fixture)
    {
        Fixture.TestSqlLoggerFactory.Clear();
        Fixture.TestSqlLoggerFactory.SetTestOutputHelper(testOutputHelper);
    }

    // Keyless entities does not have TPC
    public override Task Can_query_all_animal_views(bool async)
        => Task.CompletedTask;

    // TPC does not have discriminator
    public override Task Discriminator_used_when_projection_over_derived_type(bool async)
        => Task.CompletedTask;

    // TPC does not have discriminator
    public override Task Discriminator_used_when_projection_over_derived_type2(bool async)
        => Task.CompletedTask;

    // TPC does not have discriminator
    public override Task Discriminator_used_when_projection_over_of_type(bool async)
        => Task.CompletedTask;

    // TPC does not have discriminator
    public override Task Discriminator_with_cast_in_shadow_property(bool async)
        => Task.CompletedTask;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public virtual async Task Can_query_all_types_with_buffering_execution_strategy(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<RetryingTpcContext>(
            onModelCreating: modelBuilder =>
            {
                modelBuilder.Entity<RetryingTpcItem>().UseTpcMappingStrategy();
                modelBuilder.Entity<RetryingTpcItem>().Property(item => item.Id).ValueGeneratedNever();
                modelBuilder.Entity<RetryingTpcBook>().ToTable("Books");
                modelBuilder.Entity<RetryingTpcRecording>().ToTable("Recordings");
            },
            // The strategy advertises RetriesOnFailure so EF buffers query results, but it never retries.
            addServices: services => services.AddScoped<IExecutionStrategyFactory, BufferingExecutionStrategyFactory>(),
            seed: async context =>
            {
                context.Add(new RetryingTpcRecording { Id = 1, DurationSeconds = 90 });
                await context.SaveChangesAsync();
            });

        using var context = contextFactory.CreateDbContext();
        Fixture.TestSqlLoggerFactory.Clear();

        var items = async
            ? await context.Set<RetryingTpcItem>().ToListAsync()
            : context.Set<RetryingTpcItem>().ToList();

        Assert.Equal(90, Assert.IsType<RetryingTpcRecording>(Assert.Single(items)).DurationSeconds);
    }

    [Fact]
    public virtual void Using_from_sql_throws()
    {
        using var context = CreateContext();

        var message = Assert.Throws<InvalidOperationException>(() => context.Set<Bird>().FromSqlRaw("Select * from Birds")).Message;

        Assert.Equal(RelationalStrings.MethodOnNonTphRootNotSupported("FromSqlRaw", typeof(Bird).Name), message);

#pragma warning disable CS0618 // FromSqlInterpolated is obsolete
        message = Assert.Throws<InvalidOperationException>(() => context.Set<Bird>().FromSqlInterpolated($"Select * from Birds"))
            .Message;

        Assert.Equal(RelationalStrings.MethodOnNonTphRootNotSupported("FromSqlInterpolated", typeof(Bird).Name), message);
#pragma warning restore CS0618

        message = Assert.Throws<InvalidOperationException>(() => context.Set<Bird>().FromSql($"Select * from Birds"))
            .Message;

        Assert.Equal(RelationalStrings.MethodOnNonTphRootNotSupported("FromSql", typeof(Bird).Name), message);
    }

    [Fact]
    public virtual void FirstOrDefault_without_orderby_and_filter_issues_warning_for_collection_navigation()
    {
        using var context = CreateContext();

        // The fixture is configured to throw on warnings
        AssertFirstWithoutOrderByAndFilterWarning(() => context.Set<Eagle>().Select(e => e.Prey.FirstOrDefault()!.Name).ToList());
        AssertFirstWithoutOrderByAndFilterWarning(() => context.Set<Eagle>().Select(e => e.Prey.Select(p => p.Name).First()).ToList());
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task FirstOrDefault_with_orderby_doesnt_issue_warning_for_collection_navigation(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Eagle>().Select(e => e.Prey.OrderBy(p => p.Id).Select(p => p.Name).FirstOrDefault()));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task FirstOrDefault_with_filter_doesnt_issue_warning_for_collection_navigation(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Eagle>().Select(e => e.Prey.Where(p => p.CountryId == 1).Select(p => p.Name).FirstOrDefault()));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task FirstOrDefault_with_unrelated_outer_null_check_doesnt_issue_warning_for_collection_navigation(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Eagle>().Select(e => e.Prey.Where(p => e.Name != null).Select(p => p.Name).FirstOrDefault()));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task FirstOrDefault_with_OfType_doesnt_issue_warning_for_collection_navigation(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Eagle>().Select(e => e.Prey.OfType<Kiwi>().Select(k => k.Name).FirstOrDefault()));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task FirstOrDefault_with_is_operator_doesnt_issue_warning_for_collection_navigation(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Eagle>().Select(e => e.Prey.Where(p => p is Kiwi).Select(p => p.Name).FirstOrDefault()));

    // The principal is projected through a UNION too, so the correlation can't be matched to the foreign key.
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task FirstOrDefault_on_collection_navigation_of_TPC_principal_doesnt_issue_warning(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Animal>().OfType<Eagle>().Select(e => e.Prey.Select(p => p.Name).FirstOrDefault()));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task FirstOrDefault_correlated_by_non_foreign_key_doesnt_issue_warning(bool async)
        => AssertQuery(
            async,
            ss => ss.Set<Eagle>().Select(e => ss.Set<Bird>()
                .Where(b => b.CountryId == e.CountryId)
                .Select(b => b.CountryId)
                .FirstOrDefault()));

    private static void AssertFirstWithoutOrderByAndFilterWarning(Action query)
        => Assert.Equal(
            CoreStrings.WarningAsErrorTemplate(
                CoreEventId.FirstWithoutOrderByAndFilterWarning,
                CoreResources.LogFirstWithoutOrderByAndFilter(new TestLogger<TestLoggingDefinitions>()).GenerateMessage(),
                "CoreEventId.FirstWithoutOrderByAndFilterWarning"),
            Assert.Throws<InvalidOperationException>(query).Message);

    protected override void UseTransaction(DatabaseFacade facade, IDbContextTransaction transaction)
        => facade.UseTransaction(transaction.GetDbTransaction());

    private sealed class BufferingExecutionStrategyFactory(ExecutionStrategyDependencies dependencies) : IExecutionStrategyFactory
    {
        public IExecutionStrategy Create()
            => new BufferingExecutionStrategy(dependencies);
    }

    private sealed class BufferingExecutionStrategy(ExecutionStrategyDependencies dependencies)
        : ExecutionStrategy(dependencies, maxRetryCount: 1, maxRetryDelay: TimeSpan.Zero)
    {
        protected override bool ShouldRetryOn(Exception exception)
            => false;
    }

    private sealed class RetryingTpcContext(DbContextOptions options) : DbContext(options);

    private abstract class RetryingTpcItem
    {
        public int Id { get; set; }
    }

    private sealed class RetryingTpcBook : RetryingTpcItem
    {
        public int PageCount { get; set; }
    }

    private sealed class RetryingTpcRecording : RetryingTpcItem
    {
        public int DurationSeconds { get; set; }
    }
}
