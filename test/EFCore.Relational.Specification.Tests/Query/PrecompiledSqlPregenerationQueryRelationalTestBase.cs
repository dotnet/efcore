// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel.DataAnnotations.Schema;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore.Query.Internal;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Microsoft.EntityFrameworkCore.Query;

/// <summary>
///     Test suite for SQL pregeneration scenarios with precompiled queries.
///     See <see cref="PrecompiledQueryRelationalTestBase" /> for general precompiled query tests not related to
///     SQL pregeneration.
/// </summary>
[Collection("PrecompiledQuery")]
public abstract class PrecompiledSqlPregenerationQueryRelationalTestBase
{
    public PrecompiledSqlPregenerationQueryRelationalTestBase(
        PrecompiledSqlPregenerationQueryRelationalFixture fixture,
        ITestOutputHelper testOutputHelper)
    {
        Fixture = fixture;
        TestOutputHelper = testOutputHelper;

        Fixture.TestSqlLoggerFactory.Clear();
        Fixture.TestSqlLoggerFactory.SetTestOutputHelper(testOutputHelper);
    }

    protected virtual bool AlwaysPrintGeneratedSources
        => false;

    [Fact]
    public virtual Task No_parameters()
        => Test("""var blogs = await context.Blogs.Where(b => b.Name == "foo").ToListAsync();""");

    [Fact]
    public virtual Task Non_nullable_value_type()
        => Test(
            """
int id = 8;
var blogs = await context.Blogs.Where(b => b.Id == id).ToListAsync();
""");

    [Fact]
    public virtual Task Nullable_value_type()
        => Test(
            """
int? id = 8;
var blogs = await context.Blogs.Where(b => b.Id == id).ToListAsync();
""",
            interceptorCodeAsserter: code =>
            {
                Assert.DoesNotContain(nameof(RelationalCommandCache), code);

                AssertContains(
                    """
if (queryContext1.Parameters["id"] == null)
{
    result = relationalCommandTemplate;
}
else
{
    result = relationalCommandTemplate0;
}
""", code);
            });

    [Fact]
    public virtual Task Nullable_reference_type()
        => Test(
            """
string? name = "bar";
var blogs = await context.Blogs.Where(b => b.Name == name).ToListAsync();
""",
            interceptorCodeAsserter: code =>
            {
                Assert.DoesNotContain(nameof(RelationalCommandCache), code);

                AssertContains(
                    """
if (queryContext1.Parameters["name"] == null)
{
    result = relationalCommandTemplate;
}
else
{
    result = relationalCommandTemplate0;
}
""", code);
            });

    [Fact]
    public virtual Task Non_nullable_reference_type()
        => Test(
            """
string name = "bar";
var blogs = await context.Blogs.Where(b => b.Name == name).ToListAsync();
""");

    [Fact]
    public virtual Task Nullable_and_non_nullable_value_types()
        => Test(
            """
int? id1 = 8;
int id2 = 9;
var blogs = await context.Blogs.Where(b => b.Id == id1 || b.Id == id2).ToListAsync();
""",
            interceptorCodeAsserter: code =>
            {
                Assert.DoesNotContain(nameof(RelationalCommandCache), code);

                AssertContains(
                    """
if (queryContext1.Parameters["id1"] == null)
{
    result = relationalCommandTemplate;
}
else
{
    result = relationalCommandTemplate0;
}
""", code);
            });

    [Fact]
    public virtual Task Two_nullable_reference_types()
        => Test(
            """
string? name1 = "foo";
string? name2 = "bar";
var blogs = await context.Blogs.Where(b => b.Name == name1 || b.Name == name2).ToListAsync();
""",
            interceptorCodeAsserter: code =>
            {
                Assert.DoesNotContain(nameof(RelationalCommandCache), code);

                AssertContains(
                    """
if (queryContext1.Parameters["name1"] == null)
{
    if (queryContext1.Parameters["name2"] == null)
    {
        result = relationalCommandTemplate;
    }
    else
    {
        result = relationalCommandTemplate0;
    }
}
else
{
    if (queryContext1.Parameters["name2"] == null)
    {
        result = relationalCommandTemplate1;
    }
    else
    {
        result = relationalCommandTemplate2;
    }
}
""", code);
            });

    [Fact]
    public virtual Task Two_non_nullable_reference_types()
        => Test(
            """
string name1 = "foo";
string name2 = "bar";
var blogs = await context.Blogs.Where(b => b.Name == name1 || b.Name == name2).ToListAsync();
""");

    [Fact]
    public virtual Task Nullable_and_non_nullable_reference_types()
        => Test(
            """
string? name1 = "foo";
string name2 = "bar";
var blogs = await context.Blogs.Where(b => b.Name == name1 || b.Name == name2).ToListAsync();
""",
            interceptorCodeAsserter: code =>
            {
                Assert.DoesNotContain(nameof(RelationalCommandCache), code);

                AssertContains(
                    """
if (queryContext1.Parameters["name1"] == null)
{
    result = relationalCommandTemplate;
}
else
{
    result = relationalCommandTemplate0;
}
""", code);
            });

    [Fact]
    public virtual Task Too_many_nullable_parameters_prevent_pregeneration()
        => Test(
            """
string? name1 = "foo";
string? name2 = "bar";
string? name3 = "baz";
string? name4 = "baq";
var blogs = await context.Blogs.Where(b => b.Name == name1 || b.Name == name2 || b.Name == name3 || b.Name == name4).ToListAsync();
""",
            interceptorCodeAsserter: code => Assert.Contains(nameof(RelationalCommandCache), code));

    // The SQL depends on whether the value is stored as null, so the converter must not be called before there is a value.
    // The converter itself isn't supported yet: issue #33541.
    [Fact]
    public virtual Task Parameter_that_may_be_stored_as_null_is_not_converted_by_pregeneration()
        => Test(
            """
var tag = new Microsoft.EntityFrameworkCore.Query.PrecompiledSqlPregenerationQueryRelationalTestBase.PetTag("");
var pets = await context.Pets.Where(p => p.Tag == tag).ToListAsync();
""",
            errorAsserter: errors => Assert.IsType<NotSupportedException>(Assert.Single(errors).Exception));

    [Fact]
    public virtual Task Many_non_nullable_parameters_do_not_prevent_pregeneration()
        => Test(
            """
string name1 = "foo";
string name2 = "bar";
string name3 = "baz";
string name4 = "baq";
var blogs = await context.Blogs.Where(b => b.Name == name1 || b.Name == name2 || b.Name == name3 || b.Name == name4).ToListAsync();
""");

    [Fact]
    public virtual Task Contains_with_captured_array()
        => Test(
            """
string[][] values = [["Blog1"], ["Blog2", "missing"], [null!], []];
int[][] expected = [[8], [9], [], []];
string[] names = [];
for (var i = 0; i < values.Length; i++)
{
    names = values[i];
    var actual = await context.Blogs.Where(b => names.Contains(b.Name!)).Select(b => b.Id).ToListAsync();
    Assert.Equal(expected[i], actual);
}
""",
            interceptorCodeAsserter: code => Assert.Contains(nameof(RelationalCommandCache), code));

    [Fact]
    public virtual Task Contains_with_captured_array_static_invocation()
        => Test(
            """
int[][] values = [[8], [9]];
int[] ids = [];
for (var i = 0; i < values.Length; i++)
{
    ids = values[i];
    var actual = await context.Blogs.Where(b => MemoryExtensions.Contains<int>(ids, b.Id)).Select(b => b.Id).ToListAsync();
    Assert.Equal(values[i], actual);
}
""",
            interceptorCodeAsserter: code => Assert.Contains(nameof(RelationalCommandCache), code));

    [Fact]
    public virtual Task Any_with_captured_array()
        => Test(
            """
string[][] values = [["Blog1"], ["missing"], []];
bool[] expected = [true, false, false];
string[] names = [];
for (var i = 0; i < values.Length; i++)
{
    names = values[i];
    Assert.Equal(expected[i], await context.Blogs.AnyAsync(b => names.Contains(b.Name!)));
}
""",
            interceptorCodeAsserter: code => Assert.Contains(nameof(RelationalCommandCache), code));

    [Fact]
    public virtual Task Contains_with_captured_collection()
        => Test(
            """
IReadOnlyCollection<int>[] values = [new List<int> { 8 }, new List<int> { 9, 10 }, new List<int>()];
int[][] expected = [[8], [9], []];
IReadOnlyCollection<int> ids = [];
for (var i = 0; i < values.Length; i++)
{
    ids = values[i];
    var actual = await context.Blogs.Where(b => ids.Contains(b.Id)).Select(b => b.Id).ToListAsync();
    Assert.Equal(expected[i], actual);
}
""",
            interceptorCodeAsserter: code => Assert.Contains(nameof(RelationalCommandCache), code));

    #region Tests for the different querying enumerables

    [Fact]
    public virtual Task Include_single_query()
        => Test(
            """
var blogs = await context.Blogs
    .Include(b => b.Posts)
    .ToListAsync();
""");

    [Fact]
    public virtual Task Include_split_query()
        => Test(
            """
var blogs = await context.Blogs
    .Include(b => b.Posts)
    .AsSplitQuery()
    .ToListAsync();
""");

    [Fact]
    public virtual Task Final_GroupBy()
        => Test("var blogs = await context.Blogs.GroupBy(b => b.Name).ToListAsync();");

    #endregion Tests for the different querying enumerables

    public class PrecompiledQueryContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Blog> Blogs { get; set; } = null!;
        public DbSet<Pet> Pets { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Pet>().Property(p => p.Tag).HasConversion<PetTagConverter>();
    }

    protected PrecompiledSqlPregenerationQueryRelationalFixture Fixture { get; }
    protected ITestOutputHelper TestOutputHelper { get; }

    protected void AssertSql(params string[] expected)
        => Fixture.TestSqlLoggerFactory.AssertBaseline(expected);

    /// <summary>
    ///     Normalizes line endings and strips all leading whitespace before checking substring containment.
    /// </summary>
    private void AssertContains(string expected, string actual)
        => Assert.Contains(
            Regex.Replace(expected.ReplaceLineEndings(), @"^\s*", "", RegexOptions.Multiline),
            Regex.Replace(actual.ReplaceLineEndings(), @"^\s*", "", RegexOptions.Multiline));

    protected virtual async Task Test(
        string sourceCode,
        Action<string>? interceptorCodeAsserter = null,
        Action<List<PrecompiledQueryCodeGenerator.QueryPrecompilationError>>? errorAsserter = null,
        [CallerMemberName] string callerName = "")
    {
        // By default, make sure there's no mention of RelationalCommandCache in the generated interceptor code.
        // That means that SQL was pregenerated.
        interceptorCodeAsserter ??= code => Assert.DoesNotContain(nameof(RelationalCommandCache), code);

        await Fixture.PrecompiledQueryTestHelpers.Test(
            """
await using var context = new Microsoft.EntityFrameworkCore.Query.PrecompiledSqlPregenerationQueryRelationalTestBase.PrecompiledQueryContext(dbContextOptions);

"""
            + sourceCode,
            Fixture.ServiceProvider.GetRequiredService<DbContextOptions>(),
            typeof(PrecompiledQueryContext),
            interceptorCodeAsserter,
            errorAsserter,
            TestOutputHelper,
            AlwaysPrintGeneratedSources,
            callerName);
    }

    public class Blog
    {
        public Blog()
        {
        }

        public Blog(int id, string name)
        {
            Id = id;
            Name = name;
        }

        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        public int Id { get; set; }

        public string? Name { get; set; }

        public List<Post> Posts { get; set; } = [];
    }

    public class Pet
    {
        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        public int Id { get; set; }

        public PetTag Tag { get; set; } = null!;
    }

    public record PetTag(string Text);

    // An empty tag is stored as null.
#pragma warning disable EF1001 // Internal EF Core API usage.
    public class PetTagConverter() : ValueConverter<PetTag, string?>(
        v => v.Text == "" ? null : v.Text, v => new PetTag(v ?? ""), convertsNulls: true);
#pragma warning restore EF1001

    public class Post
    {
        public int Id { get; set; }
        public string? Title { get; set; }

        public Blog? Blog { get; set; }
    }
}
