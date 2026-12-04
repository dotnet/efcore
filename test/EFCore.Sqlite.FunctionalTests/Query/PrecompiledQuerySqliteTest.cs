// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

// ReSharper disable InconsistentNaming

namespace Microsoft.EntityFrameworkCore.Query;

public class PrecompiledQuerySqliteTest(
    PrecompiledQuerySqliteTest.PrecompiledQuerySqliteFixture fixture,
    ITestOutputHelper testOutputHelper)
    : PrecompiledQueryRelationalTestBase(fixture, testOutputHelper),
        IClassFixture<PrecompiledQuerySqliteTest.PrecompiledQuerySqliteFixture>
{
    protected override bool AlwaysPrintGeneratedSources
        => false;

    public override Task Materialize_entity_with_primitive_collection_mapped_to_column()
        => Test(
            "_ = await context.EntitiesWithPrimitiveCollection.OrderBy(e => e.Id).ToListAsync();",
            errorAsserter: errors => Assert.Equal(
                RelationalStrings.NonDefaultTypeMappingInPrecompiledQuery("SqliteJsonScalarTypeMapping"),
                Assert.IsType<NotSupportedException>(Assert.Single(errors).Exception).Message));

    public override Task Project_primitive_collection_mapped_to_column()
        => Test(
            "_ = await context.EntitiesWithPrimitiveCollection.OrderBy(e => e.Id).Select(e => e.Tags).ToListAsync();",
            errorAsserter: errors => Assert.Equal(
                RelationalStrings.NonDefaultTypeMappingInPrecompiledQuery("SqliteJsonScalarTypeMapping"),
                Assert.IsType<NotSupportedException>(Assert.Single(errors).Exception).Message));

    public override async Task MemberInit_with_required_init_only_properties()
    {
        await base.MemberInit_with_required_init_only_properties();

        AssertSql(
            """
@id='8'

SELECT "b"."Id", "b"."Name"
FROM "Blogs" AS "b"
WHERE "b"."Id" = @id
LIMIT 1
""");
    }

    public override async Task Class_constant_in_predicate()
    {
        await base.Class_constant_in_predicate();

        AssertSql(
            """
SELECT "b"."Id", "b"."Name", "b"."Json"
FROM "Blogs" AS "b"
WHERE "b"."Id" = 8
LIMIT 2
""");
    }
    public override async Task Skip_Take_with_parameters()
    {
        await base.Skip_Take_with_parameters();

        AssertSql(
            """
@p1='3'
@p='0'

SELECT "p"."Id"
FROM "Posts" AS "p"
ORDER BY "p"."Id"
LIMIT @p1 OFFSET @p
""",
            """
@p1='2'
@p='1'

SELECT "p"."Id"
FROM "Posts" AS "p"
ORDER BY "p"."Id"
LIMIT @p1 OFFSET @p
""",
            """
@p1='1'
@p='1'

SELECT "p"."Id"
FROM "Posts" AS "p"
ORDER BY "p"."Id"
LIMIT @p1 OFFSET @p
""",
            """
@p1='1'
@p='5'

SELECT "p"."Id"
FROM "Posts" AS "p"
ORDER BY "p"."Id"
LIMIT @p1 OFFSET @p
""");
    }

    public override async Task Skip_Take_with_captured_parameters_in_local_function()
    {
        await base.Skip_Take_with_captured_parameters_in_local_function();

        AssertSql(
            """
@p1='2'
@p='1'

SELECT "p"."Id"
FROM "Posts" AS "p"
WHERE "p"."Id" > 10
ORDER BY "p"."Id"
LIMIT @p1 OFFSET @p
""");
    }

    [Fact]
    public virtual Task Glob()
        => Test("""_ = context.Blogs.Where(b => EF.Functions.Glob(b.Name, "*foo*")).ToList();""");

    [Fact]
    public virtual Task Regexp()
        => Test("""_ = context.Blogs.Where(b => Regex.IsMatch(b.Name, "^foo")).ToList();""");

    public class PrecompiledQuerySqliteFixture : PrecompiledQueryRelationalFixture
    {
        protected override ITestStoreFactory TestStoreFactory
            => SqliteTestStoreFactory.Instance;

        public override PrecompiledQueryTestHelpers PrecompiledQueryTestHelpers
            => SqlitePrecompiledQueryTestHelpers.Instance;
    }
}
