// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Query.Internal;
using Blog = Microsoft.EntityFrameworkCore.Query.PrecompiledSqlPregenerationQueryRelationalTestBase.Blog;
using Pet = Microsoft.EntityFrameworkCore.Query.PrecompiledSqlPregenerationQueryRelationalTestBase.Pet;
using PetTag = Microsoft.EntityFrameworkCore.Query.PrecompiledSqlPregenerationQueryRelationalTestBase.PetTag;

namespace Microsoft.EntityFrameworkCore.Query;

public abstract class PrecompiledSqlPregenerationQueryRelationalFixture
    : SharedStoreFixtureBase<PrecompiledSqlPregenerationQueryRelationalTestBase.PrecompiledQueryContext>, ITestSqlLoggerFactory
{
    protected override string StoreName
        => "PrecompiledSqlPregenerationQueryTest";

    public TestSqlLoggerFactory TestSqlLoggerFactory
        => (TestSqlLoggerFactory)ListLoggerFactory;

    protected override IServiceCollection AddServices(IServiceCollection serviceCollection)
        => base.AddServices(serviceCollection)
            // Bomb if any query is executed that wasn't precompiled
            .AddScoped<IQueryCompiler, PrecompiledQueryTestHelpers.NonCompilingQueryCompiler>();

    protected override async Task SeedAsync(PrecompiledSqlPregenerationQueryRelationalTestBase.PrecompiledQueryContext context)
    {
        context.Blogs.AddRange(
            new Blog { Id = 8, Name = "Blog1" },
            new Blog { Id = 9, Name = "Blog2" });
        context.Pets.AddRange(
            new Pet { Id = 1, Tag = new PetTag("") },
            new Pet { Id = 2, Tag = new PetTag("Collar") });
        await context.SaveChangesAsync();
    }

    public abstract PrecompiledQueryTestHelpers PrecompiledQueryTestHelpers { get; }
}
