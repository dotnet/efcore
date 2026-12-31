// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore.Internal;

namespace Microsoft.EntityFrameworkCore.Design.Internal;

public class DbContextOperationsTest
{
    [Fact]
    public void CreateContext_gets_service()
        => CreateOperations(typeof(TestProgram), includeContext: false).CreateContext(typeof(TestContext).FullName!.ToLower());

    [Fact]
    public void CreateContext_gets_service_without_name()
        => CreateOperations(typeof(TestProgram), includeContext: false).CreateContext(null);

    [Fact]
    public void CreateContext_gets_service_without_AddDbContext()
        => CreateOperations(typeof(TestProgramWithoutAddDbContext)).CreateContext(typeof(TestContext).FullName);

    [Fact]
    public void CreateContext_gets_service_when_context_factory_used()
        => CreateOperations(typeof(TestProgramWithContextFactory), includeContext: false)
            .CreateContext(typeof(TestContextFromFactory).FullName);

    [Fact]
    public void CreateContext_gets_service_when_context_factory_used_without_name()
        => CreateOperations(typeof(TestProgramWithContextFactory), includeContext: false).CreateContext(null);

    [Fact]
    public void CreateContext_throws_if_context_type_not_found()
        => Assert.Equal(
            DesignStrings.NoContextWithName(typeof(TestContextFromFactory).FullName),
            Assert.Throws<OperationException>(()
                => CreateOperations(typeof(TestProgramRelationalBad)).CreateContext(typeof(TestContextFromFactory).FullName)).Message);

    [Fact]
    public void CreateContext_throws_if_ambiguous_context_type_by_case()
    {
        var assembly = MockAssembly.Create(typeof(TestContext), typeof(Testcontext));
        var reporter = new TestOperationReporter();
        var operations = new TestDbContextOperations(
            reporter,
            assembly,
            assembly,
            project: "",
            projectDir: "",
            rootNamespace: null,
            language: "C#",
            nullable: false,
            /* args: */ [],
            new TestAppServiceProviderFactory(assembly, reporter));

        Assert.Equal(
            DesignStrings.MultipleContextsWithName(typeof(TestContext).FullName!.ToLower()),
            Assert.Throws<OperationException>(() => operations.CreateContext(typeof(TestContext).FullName!.ToLower())).Message);

        Assert.DoesNotContain(reporter.Messages, m => m.Level == LogLevel.Critical);
        Assert.DoesNotContain(reporter.Messages, m => m.Level == LogLevel.Error);
        Assert.DoesNotContain(reporter.Messages, m => m.Level == LogLevel.Warning);
    }

    [Fact]
    public void CreateContext_throws_if_ambiguous_context_type_by_namespace()
    {
        var assembly = MockAssembly.Create(typeof(TestContext), typeof(DatabaseOperationsTest.TestContext));
        var reporter = new TestOperationReporter();
        var operations = new TestDbContextOperations(
            reporter,
            assembly,
            assembly,
            project: "",
            projectDir: "",
            rootNamespace: null,
            language: "C#",
            nullable: false,
            /* args: */ [],
            new TestAppServiceProviderFactory(assembly, reporter));

        Assert.Equal(
            DesignStrings.MultipleContextsWithQualifiedName(nameof(TestContext)),
            Assert.Throws<OperationException>(() => operations.CreateContext(nameof(TestContext))).Message);

        Assert.DoesNotContain(reporter.Messages, m => m.Level == LogLevel.Critical);
        Assert.DoesNotContain(reporter.Messages, m => m.Level == LogLevel.Error);
        Assert.DoesNotContain(reporter.Messages, m => m.Level == LogLevel.Warning);
    }

    [Fact]
    public void CreateContext_throws_if_ambiguous_context_type()
    {
        var assembly = MockAssembly.Create(typeof(TestContext), typeof(Testcontext));
        var reporter = new TestOperationReporter();
        var operations = new TestDbContextOperations(
            reporter,
            assembly,
            assembly,
            project: "",
            projectDir: "",
            rootNamespace: null,
            language: "C#",
            nullable: false,
            /* args: */ [],
            new TestAppServiceProviderFactory(assembly, reporter));

        Assert.Equal(
            DesignStrings.MultipleContexts,
            Assert.Throws<OperationException>(() => operations.CreateContext(null)).Message);

        Assert.DoesNotContain(reporter.Messages, m => m.Level == LogLevel.Critical);
        Assert.DoesNotContain(reporter.Messages, m => m.Level == LogLevel.Error);
        Assert.DoesNotContain(reporter.Messages, m => m.Level == LogLevel.Warning);
    }

    [Fact]
    public void CreateContext_throws_if_no_context_type()
    {
        var assembly = MockAssembly.Create();
        var reporter = new TestOperationReporter();
        var operations = new TestDbContextOperations(
            reporter,
            assembly,
            assembly,
            project: "",
            projectDir: "",
            rootNamespace: null,
            language: "C#",
            nullable: false,
            /* args: */ [],
            new TestAppServiceProviderFactory(assembly, reporter));

        Assert.Equal(
            DesignStrings.NoContext(nameof(MockAssembly)),
            Assert.Throws<OperationException>(() => operations.CreateContext(null)).Message);

        Assert.DoesNotContain(reporter.Messages, m => m.Level == LogLevel.Critical);
        Assert.DoesNotContain(reporter.Messages, m => m.Level == LogLevel.Error);
        Assert.DoesNotContain(reporter.Messages, m => m.Level == LogLevel.Warning);
    }

    [Fact]
    public void Can_pass_null_args()
    {
        // Even though newer versions of the tools will pass an empty array
        // older versions of the tools can pass null args.
        var assembly = MockAssembly.Create(typeof(TestContext));
        var reporter = new TestOperationReporter();
        var operations = new TestDbContextOperations(
            reporter,
            assembly,
            assembly,
            project: "",
            projectDir: "",
            rootNamespace: null,
            language: "C#",
            nullable: false,
            args: null,
            new TestAppServiceProviderFactory(assembly, reporter));

        Assert.DoesNotContain(reporter.Messages, m => m.Level == LogLevel.Critical);
        Assert.DoesNotContain(reporter.Messages, m => m.Level == LogLevel.Error);
        Assert.DoesNotContain(reporter.Messages, m => m.Level == LogLevel.Warning);
    }

    [Fact]
    public void CreateContext_uses_exact_factory_method()
    {
        var assembly = MockAssembly.Create(typeof(BaseContext), typeof(DerivedContext), typeof(HierarchyContextFactory));
        var reporter = new TestOperationReporter();
        var operations = new TestDbContextOperations(
            reporter,
            assembly,
            assembly,
            project: "",
            projectDir: "",
            rootNamespace: null,
            language: "C#",
            nullable: false,
            args: [],
            new TestAppServiceProviderFactory(assembly, reporter, throwOnCreate: true));

        var baseContext = Assert.IsType<BaseContext>(operations.CreateContext(nameof(BaseContext)));
        Assert.Equal(nameof(BaseContext), baseContext.FactoryUsed);

        var derivedContext = Assert.IsType<DerivedContext>(operations.CreateContext(nameof(DerivedContext)));
        Assert.Equal(nameof(DerivedContext), derivedContext.FactoryUsed);

        Assert.DoesNotContain(reporter.Messages, m => m.Level == LogLevel.Critical);
        Assert.DoesNotContain(reporter.Messages, m => m.Level == LogLevel.Error);
        Assert.DoesNotContain(reporter.Messages, m => m.Level == LogLevel.Warning);
    }

    [Fact]
    public void CreateAllContexts_creates_all_contexts()
    {
        var assembly = MockAssembly.Create(typeof(BaseContext), typeof(DerivedContext), typeof(HierarchyContextFactory));
        var reporter = new TestOperationReporter();
        var operations = new TestDbContextOperations(
            reporter,
            assembly,
            assembly,
            project: "",
            projectDir: "",
            rootNamespace: null,
            language: "C#",
            nullable: false,
            args: [],
            new TestAppServiceProviderFactory(assembly, reporter, throwOnCreate: true));

        var contexts = operations.CreateAllContexts().ToList();
        Assert.Collection(
            contexts,
            c => Assert.Equal(nameof(BaseContext), Assert.IsType<BaseContext>(c).FactoryUsed),
            c => Assert.Equal(nameof(DerivedContext), Assert.IsType<DerivedContext>(c).FactoryUsed));

        Assert.DoesNotContain(reporter.Messages, m => m.Level == LogLevel.Critical);
        Assert.DoesNotContain(reporter.Messages, m => m.Level == LogLevel.Error);
        Assert.DoesNotContain(reporter.Messages, m => m.Level == LogLevel.Warning);
    }

    [Fact]
    public void Optimize_throws_when_no_contexts()
    {
        var assembly = MockAssembly.Create();
        var reporter = new TestOperationReporter();
        var operations = new TestDbContextOperations(
            reporter,
            assembly,
            assembly,
            project: "",
            projectDir: "",
            rootNamespace: null,
            language: "C#",
            nullable: false,
            args: [],
            new TestAppServiceProviderFactory(assembly, reporter, throwOnCreate: true));

        Assert.Equal(
            DesignStrings.NoContextsToOptimize,
            Assert.Throws<OperationException>(() =>
                operations.Optimize(
                    null, null, contextTypeName: "*", null, scaffoldModel: true, precompileQueries: false, nativeAot: false)).Message);

        Assert.DoesNotContain(reporter.Messages, m => m.Level == LogLevel.Critical);
        Assert.DoesNotContain(reporter.Messages, m => m.Level == LogLevel.Error);
        Assert.DoesNotContain(reporter.Messages, m => m.Level == LogLevel.Warning);
    }

    [Fact]
    public void Optimize_shows_warning_when_nothing_was_generated()
    {
        var assembly = MockAssembly.Create(typeof(DerivedContext));
        var reporter = new TestOperationReporter();
        var operations = new TestDbContextOperations(
            reporter,
            assembly,
            assembly,
            project: "",
            projectDir: "",
            rootNamespace: null,
            language: "C#",
            nullable: false,
            args: [],
            new TestAppServiceProviderFactory(assembly, reporter, throwOnCreate: true));

        operations.Optimize(null, null, contextTypeName: "*", null, scaffoldModel: true, precompileQueries: false, nativeAot: false);

        Assert.DoesNotContain(reporter.Messages, m => m.Level == LogLevel.Critical);
        Assert.DoesNotContain(reporter.Messages, m => m.Level == LogLevel.Error);

        Assert.Equal(
            DesignStrings.OptimizeNoFilesGenerated,
            Assert.Single(reporter.Messages, m => m.Level == LogLevel.Warning).Message);
    }

    [Fact]
    public void Optimize_generates_valid_namespace_from_output_dir()
    {
        using var directory = new TempDirectory();
        var assembly = MockAssembly.Create(typeof(BlogContext));
        var reporter = new TestOperationReporter();
        var operations = new TestDbContextOperations(
            reporter,
            assembly,
            assembly,
            project: "",
            projectDir: directory.Path,
            rootNamespace: "RootNamespace",
            language: "C#",
            nullable: false,
            args: [],
            new TestAppServiceProviderFactory(assembly, reporter, throwOnCreate: true));

        var files = operations.Optimize(
            "Compiled Models", null, contextTypeName: typeof(BlogContext).FullName, null,
            scaffoldModel: true, precompileQueries: false, nativeAot: false);

        var code = string.Concat(files.Select(File.ReadAllText));
        Assert.Contains("namespace RootNamespace.CompiledModels", code);
        Assert.Contains("using RootNamespace.CompiledModels;", code);
        Assert.DoesNotContain("Compiled Models", code);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("net12.0", true)]
    public void CreateMSBuildWorkspaceProperties_includes_TargetFramework_when_specified(
        string? targetFramework,
        bool expectTargetFramework)
    {
        var properties = DbContextOperations.CreateMSBuildWorkspaceProperties(targetFramework);

        Assert.Equal("build", properties["_EFGenerationStage"]);
        if (expectTargetFramework)
        {
            Assert.Equal(targetFramework, properties["TargetFramework"]);
        }
        else
        {
            Assert.False(properties.ContainsKey("TargetFramework"));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Optimize_fully_qualifies_type_names_only_when_requested(bool fullyQualifyTypes)
    {
        using var directory = new TempDirectory();
        var assembly = MockAssembly.Create(typeof(BlogContext));
        var reporter = new TestOperationReporter();
        var operations = new TestDbContextOperations(
            reporter,
            assembly,
            assembly,
            project: "",
            projectDir: directory.Path,
            rootNamespace: "RootNamespace",
            language: "C#",
            nullable: false,
            args: [],
            new TestAppServiceProviderFactory(assembly, reporter, throwOnCreate: true));

        var files = operations.Optimize(
            null, null, contextTypeName: typeof(BlogContext).FullName, null,
            scaffoldModel: true, precompileQueries: false, nativeAot: false, fullyQualifyTypes: fullyQualifyTypes);

        var code = string.Concat(files.Select(File.ReadAllText));
        Assert.Equal(fullyQualifyTypes, code.Contains("global::Microsoft.EntityFrameworkCore.Metadata.RuntimeEntityType"));
    }

    [Fact]
    public void Optimize_fully_qualifies_type_names_with_custom_CSharpHelper()
    {
        using var directory = new TempDirectory();
        var assembly = MockAssembly.Create(typeof(CustomLiteralContext), typeof(CustomLiteralDesignTimeServices));
        var reporter = new TestOperationReporter();
        var operations = new TestDbContextOperations(
            reporter,
            assembly,
            assembly,
            project: "",
            projectDir: directory.Path,
            rootNamespace: "RootNamespace",
            language: "C#",
            nullable: false,
            args: [],
            new TestAppServiceProviderFactory(assembly, reporter, throwOnCreate: true));

        var files = operations.Optimize(
            null, null, contextTypeName: typeof(CustomLiteralContext).FullName, null,
            scaffoldModel: true, precompileQueries: false, nativeAot: false, fullyQualifyTypes: true);

        var code = string.Concat(files.Select(File.ReadAllText));
        Assert.Contains("global::Microsoft.EntityFrameworkCore.Metadata.RuntimeEntityType", code);
        Assert.Contains(
            "new global::Microsoft.EntityFrameworkCore.Design.Internal.DbContextOperationsTest.CustomAnnotationValue(\"Custom\")",
            code);
        Assert.Null(CSharpCodeGenerationOptions.Current);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HandlePrecompilationErrors_respects_allowPartial(bool allowPartial)
    {
        var assembly = MockAssembly.Create(typeof(DerivedContext));
        var reporter = new TestOperationReporter();
        var operations = new TestDbContextOperations(
            reporter,
            assembly,
            assembly,
            project: "",
            projectDir: "",
            rootNamespace: null,
            language: "C#",
            nullable: false,
            args: [],
            new TestAppServiceProviderFactory(assembly, reporter, throwOnCreate: true));
        var errors = new[]
        {
            new Microsoft.EntityFrameworkCore.Query.Internal.PrecompiledQueryCodeGenerator.QueryPrecompilationError(
                Microsoft.CodeAnalysis.CSharp.SyntaxFactory.ParseExpression("db.Blogs.ToList()"),
                new InvalidOperationException("Unsupported query"))
        };

        if (!allowPartial)
        {
            var ex = Assert.Throws<InvalidOperationException>(() => operations.HandlePrecompilationErrors(errors, allowPartial: false));
            Assert.Contains("Unsupported query", ex.Message);
            Assert.Empty(reporter.Messages);
        }
        else
        {
            operations.HandlePrecompilationErrors(errors, allowPartial: true);
            Assert.Contains(
                reporter.Messages,
                m => m.Level == LogLevel.Warning && m.Message.Contains("Unsupported query"));
        }
    }

    [Fact]
    public void GetContextInfo_returns_correct_info()
    {
        var info = CreateOperations(typeof(TestProgramRelational)).GetContextInfo(nameof(TestContext));

        Assert.Equal("Test", info.DatabaseName);
        Assert.Equal(@"(localdb)\mssqllocaldb", info.DataSource);
        Assert.Equal("EngineType=SqlServer", info.Options);
        Assert.Equal("Microsoft.EntityFrameworkCore.SqlServer", info.ProviderName);
    }

    [Fact]
    public void GetContextInfo_does_not_throw_if_DbConnection_cannot_be_created()
    {
        Exception? expected = null;
        try
        {
            new SqlConnection("Cake=None");
        }
        catch (Exception e)
        {
            expected = e;
        }

        Assert.NotNull(expected);

        var info = CreateOperations(typeof(TestProgramRelationalBad)).GetContextInfo(nameof(TestContext));

        Assert.Equal(DesignStrings.BadConnection(expected.Message), info.DatabaseName);
        Assert.Equal(DesignStrings.BadConnection(expected.Message), info.DataSource);
        Assert.Equal("EngineType=SqlServer", info.Options);
        Assert.Equal("Microsoft.EntityFrameworkCore.SqlServer", info.ProviderName);
    }

    [Fact]
    public void GetContextInfo_does_not_throw_if_provider_not_relational()
    {
        var info = CreateOperations(typeof(TestProgram)).GetContextInfo(nameof(TestContext));

        Assert.Equal(DesignStrings.NoRelationalConnection, info.DatabaseName);
        Assert.Equal(DesignStrings.NoRelationalConnection, info.DataSource);
        Assert.Equal("StoreName=In-memory test database NullabilityChecksEnabled", info.Options);
        Assert.Equal("Microsoft.EntityFrameworkCore.InMemory", info.ProviderName);
    }

    [Fact]
    public void Useful_exception_if_finding_context_types_throws()
        => Assert.Equal(
            DesignStrings.CannotFindDbContextTypes("Bang!"),
            Assert.Throws<OperationException>(()
                => CreateOperations(typeof(ThrowingTestProgram)).CreateContext(typeof(TestContext).FullName)).Message);

    // Guards for the single-factory early return (#34082): the service provider must not be consulted at all.
    [Fact]
    public void Factory_context_is_used_when_service_provider_throws_and_name_is_given()
    {
        var (operations, reporter) = CreateOperationsWithReporter(typeof(ThrowingTestProgram), typeof(BlogContext), typeof(BlogContextFactory));

        Assert.IsType<BlogContext>(operations.CreateContext(nameof(BlogContext)));

        Assert.DoesNotContain(reporter.Messages, m => m.Level == LogLevel.Warning);
    }

    [Fact]
    public void Factory_context_is_used_when_service_provider_throws_and_there_is_only_one_context()
    {
        var (operations, reporter) = CreateOperationsWithReporter(typeof(ThrowingTestProgram), typeof(BlogContext), typeof(BlogContextFactory));

        Assert.IsType<BlogContext>(operations.CreateContext(null));

        Assert.DoesNotContain(reporter.Messages, m => m.Level == LogLevel.Warning);
    }

    [Fact]
    public void Factory_contexts_are_listed_with_warning_when_service_provider_throws()
    {
        var (operations, reporter) = CreateOperationsWithReporter(
            typeof(ThrowingTestProgram), typeof(BaseContext), typeof(DerivedContext), typeof(HierarchyContextFactory));

        Assert.Equal([typeof(BaseContext), typeof(DerivedContext)], operations.GetContextTypes().OrderBy(t => t.Name));

        Assert.Equal(
            DesignStrings.ServiceProviderContextDiscoveryFailed("Bang!"),
            Assert.Single(reporter.Messages, m => m.Level == LogLevel.Warning).Message);
        Assert.DoesNotContain(reporter.Messages, m => m.Level is LogLevel.Critical or LogLevel.Error);
    }

    [Fact]
    public void Ambiguity_between_factory_contexts_is_reported_when_service_provider_throws()
    {
        var (operations, _) = CreateOperationsWithReporter(
            typeof(ThrowingTestProgram), typeof(BaseContext), typeof(DerivedContext), typeof(HierarchyContextFactory));

        Assert.Equal(
            DesignStrings.MultipleContexts,
            Assert.Throws<OperationException>(() => operations.CreateContext(null)).Message);
    }

    [Fact]
    public void Service_provider_failure_is_reported_when_a_context_has_no_factory()
    {
        var (operations, _) = CreateOperationsWithReporter(
            typeof(ThrowingTestProgram), typeof(BlogContext), typeof(BlogContextFactory), typeof(TestContext));

        Assert.Equal(
            DesignStrings.CannotFindDbContextTypes("Bang!"),
            Assert.Throws<OperationException>(() => operations.CreateContext(null)).Message);
    }

    [Fact]
    public void Service_provider_failure_is_reported_when_named_context_is_not_a_factory_context()
    {
        var (operations, _) = CreateOperationsWithReporter(typeof(ThrowingTestProgram), typeof(BlogContext), typeof(BlogContextFactory));

        Assert.Equal(
            DesignStrings.CannotFindDbContextTypes("Bang!"),
            Assert.Throws<OperationException>(() => operations.CreateContext(nameof(TestContext))).Message);
    }

    [Fact]
    public void Service_provider_failure_is_reported_when_no_contexts_found()
    {
        var (operations, _) = CreateOperationsWithReporter(typeof(ThrowingTestProgram));

        Assert.Equal(
            DesignStrings.CannotFindDbContextTypes("Bang!"),
            Assert.Throws<OperationException>(() => operations.CreateContext(null)).Message);
    }

    [Fact]
    public void Contexts_from_service_provider_are_found_in_addition_to_factory_contexts()
    {
        var (operations, reporter) = CreateOperationsWithReporter(
            typeof(TestProgram), typeof(BaseContext), typeof(DerivedContext), typeof(HierarchyContextFactory));

        Assert.Equal(
            [typeof(BaseContext), typeof(DerivedContext), typeof(TestContext)],
            operations.GetContextTypes().OrderBy(t => t.Name));

        Assert.DoesNotContain(reporter.Messages, m => m.Level is LogLevel.Warning or LogLevel.Error or LogLevel.Critical);
    }

    [Fact]
    public void Service_provider_only_context_can_be_created_alongside_factory_contexts()
    {
        var (operations, reporter) = CreateOperationsWithReporter(
            typeof(TestProgram), typeof(BaseContext), typeof(DerivedContext), typeof(HierarchyContextFactory));

        Assert.IsType<TestContext>(operations.CreateContext(nameof(TestContext)));
        Assert.Equal(nameof(BaseContext), Assert.IsType<BaseContext>(operations.CreateContext(nameof(BaseContext))).FactoryUsed);

        Assert.DoesNotContain(reporter.Messages, m => m.Level is LogLevel.Warning or LogLevel.Error or LogLevel.Critical);
    }

    [Fact]
    public void Factory_contexts_are_listed_when_building_the_host_throws()
    {
        var (operations, reporter) = CreateOperationsWithReporter(
            typeof(HostBuildThrowingTestProgram), typeof(BaseContext), typeof(DerivedContext), typeof(HierarchyContextFactory));

        Assert.Equal([typeof(BaseContext), typeof(DerivedContext)], operations.GetContextTypes().OrderBy(t => t.Name));

        Assert.Contains(
            reporter.Messages,
            m => m.Level == LogLevel.Warning && m.Message == DesignStrings.InvokeCreateHostBuilderFailed("Boom!"));
        Assert.DoesNotContain(reporter.Messages, m => m.Level is LogLevel.Error or LogLevel.Critical);
    }

    private static class HostBuildThrowingTestProgram
    {
        private static TestWebHost BuildWebHost(string[] args)
            => throw new Exception("Boom!");
    }

    [Fact]
    public void Factory_is_used_in_preference_to_service_provider_for_the_same_context()
    {
        var (operations, _) = CreateOperationsWithReporter(typeof(TestProgramWithBlogContext), typeof(BlogContext), typeof(BlogContextFactory));

        Assert.IsType<BlogContext>(operations.CreateContext(null));
    }

    private static class TestProgramWithBlogContext
    {
        private static TestWebHost BuildWebHost(string[] args)
            => new(
                new ServiceCollection()
                    .AddDbContext<BlogContext>(b => b.UseInMemoryDatabase("In-memory test database"))
                    .BuildServiceProvider(validateScopes: true));
    }

    private static (TestDbContextOperations Operations, TestOperationReporter Reporter) CreateOperationsWithReporter(
        Type testProgramType,
        params Type[] types)
    {
        var assembly = MockAssembly.Create([testProgramType, .. types]);
        var reporter = new TestOperationReporter();
        var operations = new TestDbContextOperations(
            reporter,
            assembly,
            assembly,
            project: "",
            projectDir: "",
            rootNamespace: null,
            language: "C#",
            nullable: false,
            /* args: */ [],
            new TestAppServiceProviderFactory(assembly, reporter));

        return (operations, reporter);
    }

    private static class ThrowingTestProgram
    {
        private static TestWebHost BuildWebHost(string[] args)
            => CreateWebHost(_ => throw new Exception("Bang!"));
    }

    private static class TestProgram
    {
        private static TestWebHost BuildWebHost(string[] args)
            => CreateWebHost(b => b.UseInMemoryDatabase("In-memory test database"));
    }

    private static class TestProgramWithoutAddDbContext
    {
        private static TestWebHost BuildWebHost(string[] args)
            => new(
                new ServiceCollection()
                    .AddSingleton(
                        new TestContext(
                            new DbContextOptionsBuilder<TestContext>()
                                .UseInMemoryDatabase("In-memory test database")
                                .EnableServiceProviderCaching(false)
                                .Options))
                    .BuildServiceProvider(validateScopes: true));
    }

    private static class TestProgramWithContextFactory
    {
        private static TestWebHost BuildWebHost(string[] args)
            => new(
                new ServiceCollection()
                    .AddDbContextFactory<TestContextFromFactory>(b => b.UseInMemoryDatabase("In-memory test database"))
                    .BuildServiceProvider(validateScopes: true));
    }

    private static class TestProgramRelational
    {
        private static TestWebHost BuildWebHost(string[] args)
            => CreateWebHost(b => b.UseSqlServer(@"Server=(localdb)\mssqllocaldb;Database=Test;ConnectRetryCount=0"));
    }

    private static class TestProgramRelationalBad
    {
        private static TestWebHost BuildWebHost(string[] args)
            => CreateWebHost(b => b.UseSqlServer(@"Cake=None"));
    }

    private static TestDbContextOperations CreateOperations(Type testProgramType, bool includeContext = true)
    {
        List<Type> types = [testProgramType];
        if (includeContext)
        {
            types.Add(typeof(TestContext));
        }

        var assembly = MockAssembly.Create([.. types]);
        var reporter = new TestOperationReporter();
        var operations = new TestDbContextOperations(
            reporter,
            assembly,
            assembly,
            project: "",
            projectDir: "",
            rootNamespace: null,
            language: "C#",
            nullable: false,
            /* args: */ [],
            new TestAppServiceProviderFactory(assembly, reporter));

        Assert.DoesNotContain(reporter.Messages, m => m.Level == LogLevel.Critical);
        Assert.DoesNotContain(reporter.Messages, m => m.Level == LogLevel.Error);
        Assert.DoesNotContain(reporter.Messages, m => m.Level == LogLevel.Warning);

        return operations;
    }

    private static TestWebHost CreateWebHost(Func<DbContextOptionsBuilder, DbContextOptionsBuilder> configureProvider)
        => new(
            new ServiceCollection()
                .AddDbContext<TestContext>(b => configureProvider(b.EnableServiceProviderCaching(false)))
                .BuildServiceProvider(validateScopes: true));

    private class TestContext : DbContext
    {
        public TestContext()
            => throw new Exception("This isn't the constructor you're looking for.");

        public TestContext(DbContextOptions<TestContext> options)
            : base(options)
        {
            Assert.Equal("Development", Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT"));
            Assert.Equal("Development", Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT"));
        }
    }

    private class TestContextFromFactory : DbContext
    {
        private TestContextFromFactory()
            => throw new Exception("This isn't the constructor you're looking for.");

        public TestContextFromFactory(DbContextOptions<TestContextFromFactory> options)
            : base(options)
        {
            Assert.Equal("Development", Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT"));
            Assert.Equal("Development", Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT"));
        }
    }

    private class Testcontext : DbContext
    {
        public Testcontext()
            => throw new Exception("This isn't the constructor you're looking for.");

        public Testcontext(DbContextOptions<TestContext> options)
            : base(options)
        {
        }
    }

    private class BaseContext(string factoryUsed) : DbContext
    {
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder.UseInMemoryDatabase(GetType().Name);

        public string FactoryUsed { get; } = factoryUsed;
    }

    private class DerivedContext(string factoryUsed) : BaseContext(factoryUsed);

    private class HierarchyContextFactory : IDesignTimeDbContextFactory<BaseContext>, IDesignTimeDbContextFactory<DerivedContext>
    {
        BaseContext IDesignTimeDbContextFactory<BaseContext>.CreateDbContext(string[] args)
            => new(nameof(BaseContext));

        DerivedContext IDesignTimeDbContextFactory<DerivedContext>.CreateDbContext(string[] args)
            => new(nameof(DerivedContext));
    }

    private class BlogContext(DbContextOptions<BlogContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Blog>();
    }

    private class BlogContextFactory : IDesignTimeDbContextFactory<BlogContext>
    {
        public BlogContext CreateDbContext(string[] args)
            => new(new DbContextOptionsBuilder<BlogContext>().UseSqlite("Data Source=:memory:").Options);
    }

    private class Blog
    {
        public int Id { get; set; }
    }

    private class CustomLiteralContext(DbContextOptions<CustomLiteralContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Blog>().HasAnnotation("Custom", new CustomAnnotationValue("Custom"));
    }

    private class CustomLiteralContextFactory : IDesignTimeDbContextFactory<CustomLiteralContext>
    {
        public CustomLiteralContext CreateDbContext(string[] args)
            => new(new DbContextOptionsBuilder<CustomLiteralContext>().UseSqlite("Data Source=:memory:").Options);
    }

    private class CustomAnnotationValue(string value)
    {
        public string Value { get; } = value;
    }

    private class CustomLiteralCSharpHelper(ITypeMappingSource typeMappingSource) : CSharpHelper(typeMappingSource)
    {
        public override string UnknownLiteral(object? value)
            => value is CustomAnnotationValue customValue
                ? "new " + Reference(typeof(CustomAnnotationValue)) + "(" + Literal(customValue.Value) + ")"
                : base.UnknownLiteral(value);
    }

    private class CustomLiteralDesignTimeServices : IDesignTimeServices
    {
        public void ConfigureDesignTimeServices(IServiceCollection services)
            => services.AddSingleton<ICSharpHelper, CustomLiteralCSharpHelper>();
    }
}
