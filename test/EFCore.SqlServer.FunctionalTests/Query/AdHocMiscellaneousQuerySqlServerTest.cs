// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

// ReSharper disable InconsistentNaming

using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore.Diagnostics.Internal;
using Microsoft.EntityFrameworkCore.SqlServer.Infrastructure.Internal;
using Microsoft.EntityFrameworkCore.SqlServer.Query.Internal;
using NetTopologySuite.Geometries;

namespace Microsoft.EntityFrameworkCore.Query;

public class AdHocMiscellaneousQuerySqlServerTest(NonSharedFixture fixture) : AdHocMiscellaneousQueryRelationalTestBase(fixture)
{
    protected override ITestStoreFactory NonSharedTestStoreFactory
        => SqlServerTestStoreFactory.Instance;

    protected override DbContextOptionsBuilder AddNonSharedOptions(DbContextOptionsBuilder builder)
        => base.AddNonSharedOptions(builder)
            .ConfigureWarnings(w => w.Ignore(RelationalEventId.OwnedEntityMappedToJsonCollectionWarning));

    protected override DbContextOptionsBuilder SetParameterizedCollectionMode(
        DbContextOptionsBuilder optionsBuilder,
        ParameterTranslationMode parameterizedCollectionMode)
    {
        new SqlServerDbContextOptionsBuilder(optionsBuilder).UseParameterizedCollectionMode(parameterizedCollectionMode);

        return optionsBuilder;
    }

    protected override Task Seed2951(Context2951 context)
        => context.Database.ExecuteSqlRawAsync(
            """
CREATE TABLE ZeroKey (Id int);
INSERT ZeroKey VALUES (NULL)
""");

    protected override async Task Seed30915(Context30915 context)
    {
        context.Statuses.AddRange(
            new Context30915.PickupStatus30915 { PickupStatusId = 1, Name = "Active" },
            new Context30915.PickupStatus30915 { PickupStatusId = 2, Name = "NoRequests" },
            new Context30915.PickupStatus30915 { PickupStatusId = 3, Name = "Busy" });

        context.Requests.AddRange(
            new Context30915.PickupRequest30915 { PickupStatusId = 1, Priority = 5 },
            new Context30915.PickupRequest30915 { PickupStatusId = 1, Priority = null },
            new Context30915.PickupRequest30915 { PickupStatusId = 3, Priority = 7 });

        await context.SaveChangesAsync();
    }

    public override async Task Projection_cast_between_time_types_with_same_store_type(bool async)
    {
        await base.Projection_cast_between_time_types_with_same_store_type(async);

        AssertSql(
            """
SELECT [e].[Time]
FROM [Events] AS [e]
ORDER BY [e].[Id]
""");
    }

    public override async Task Projection_with_nullable_and_converted_values(bool async)
    {
        await base.Projection_with_nullable_and_converted_values(async);

        AssertSql(
            """
SELECT [r].[Id], [r].[Name], [r].[Number], [r].[Status]
FROM [Rows] AS [r]
ORDER BY [r].[Id]
""");
    }

    public override async Task FromSql_with_reordered_columns(bool async)
    {
        await base.FromSql_with_reordered_columns(async);

        AssertSql(
            """
SELECT "Status", "Number", "Name", "Id" FROM "Rows"
""");
    }

    public override async Task Split_query_with_collection(bool async)
    {
        await base.Split_query_with_collection(async);

        AssertSql(
            """
SELECT [r].[Id], [r].[Name], [r].[Number], [r].[Status]
FROM [Rows] AS [r]
ORDER BY [r].[Id]
""",
            //
            """
SELECT [b].[Id], [b].[BufferedRowId], [b].[Name], [r].[Id]
FROM [Rows] AS [r]
INNER JOIN [BufferedChild] AS [b] ON [r].[Id] = [b].[BufferedRowId]
ORDER BY [r].[Id]
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Coalesce_preserves_string_and_binary_sizes(bool async)
    {
        var binaryMax = Enumerable.Repeat((byte)7, 9000).ToArray();
        var contextFactory = await InitializeNonSharedTest<CoalesceSizeContext>(
            seed: async c =>
            {
                c.Entities.AddRange(
                    new CoalesceSizeEntity
                    {
                        Id = 1, BinaryFallback = [1, 2, 3, 4], BinaryMax = binaryMax,
                        LongText = new string('x', 5000), DecimalFallback = 1234.5678m
                    },
                    new CoalesceSizeEntity
                    {
                        Id = 2, Text = "abc", AnsiText = "abc", Binary = [5, 6], BinaryFallback = [1, 2, 3, 4], Decimal = 1.23m
                    });
                await c.SaveChangesAsync();
            });

        using var context = contextFactory.CreateDbContext();
        var query = context.Set<CoalesceSizeEntity>().OrderBy(e => e.Id).Select(
            e => new
            {
                Text = e.Text ?? "long fallback",
                ShortText = e.Text ?? "x",
                AnsiText = e.AnsiText ?? "long fallback",
                Binary = e.Binary ?? e.BinaryFallback,
                BinaryConstant = e.Binary ?? EF.Constant(new byte[] { 1, 2, 3, 4 }),
                BinaryMax = e.Binary ?? e.BinaryMax,
                Decimal = e.Decimal ?? e.DecimalFallback,
                MaxText = e.LongText ?? "fallback",
                LongText = (e.Id == 1 ? e.LongText : e.Text) ?? "fallback"
            });
        var result = async ? await query.ToListAsync() : query.ToList();

        Assert.Equal(2, result.Count);
        Assert.Equal("long fallback", result[0].Text);
        Assert.Equal("x", result[0].ShortText);
        Assert.Equal("long fallback", result[0].AnsiText);
        Assert.Equal(new byte[] { 1, 2, 3, 4 }, result[0].Binary);
        Assert.Equal(new byte[] { 1, 2, 3, 4 }, result[0].BinaryConstant);
        Assert.Equal(binaryMax, result[0].BinaryMax);
        Assert.Equal(1234.5678m, result[0].Decimal);
        Assert.Equal(new string('x', 5000), result[0].MaxText);
        Assert.Equal(new string('x', 5000), result[0].LongText);
        Assert.Equal("abc", result[1].Text);
        Assert.Equal("abc", result[1].ShortText);
        Assert.Equal("abc", result[1].AnsiText);
        Assert.Equal(new byte[] { 5, 6 }, result[1].Binary);
        Assert.Equal(new byte[] { 5, 6 }, result[1].BinaryConstant);
        Assert.Equal(new byte[] { 5, 6 }, result[1].BinaryMax);
        Assert.Equal(1.23m, result[1].Decimal);
        Assert.Equal("fallback", result[1].MaxText);
        Assert.Equal("abc", result[1].LongText);

        var subquery = context.Set<CoalesceSizeEntity>().OrderBy(e => e.Id)
            .Select(
                e => context.Set<CoalesceSizeEntity>()
                    .Where(other => other.Id == e.Id)
                    .Select(other => other.Text)
                    .FirstOrDefault() ?? "long fallback");
        var subqueryResult = async ? await subquery.ToListAsync() : subquery.ToList();
        Assert.Equal(["long fallback", "abc"], subqueryResult);

        AssertSql(
            """
SELECT ISNULL(CAST([e].[Text] AS nvarchar(13)), N'long fallback') AS [Text], ISNULL([e].[Text], N'x') AS [ShortText], ISNULL(CAST([e].[AnsiText] AS varchar(13)), 'long fallback') AS [AnsiText], ISNULL(CAST([e].[Binary] AS varbinary(8)), [e].[BinaryFallback]) AS [Binary], ISNULL(CAST([e].[Binary] AS varbinary(4)), 0x01020304) AS [BinaryConstant], ISNULL(CAST([e].[Binary] AS varbinary(max)), [e].[BinaryMax]) AS [BinaryMax], COALESCE([e].[Decimal], [e].[DecimalFallback]) AS [Decimal], ISNULL([e].[LongText], N'fallback') AS [MaxText], COALESCE(CASE
    WHEN [e].[Id] = 1 THEN [e].[LongText]
    ELSE [e].[Text]
END, N'fallback') AS [LongText]
FROM [Entities] AS [e]
ORDER BY [e].[Id]
""",
            //
            """
SELECT ISNULL(CAST((
    SELECT TOP(1) [e0].[Text]
    FROM [Entities] AS [e0]
    WHERE [e0].[Id] = [e].[Id]) AS nvarchar(13)), N'long fallback')
FROM [Entities] AS [e]
ORDER BY [e].[Id]
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Coalesce_in_delete_predicate_preserves_longer_fallback(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<CoalesceSizeContext>(
            seed: async c =>
            {
                c.Entities.AddRange(new CoalesceSizeEntity { Id = 1 }, new CoalesceSizeEntity { Id = 2, Text = "abc" });
                await c.SaveChangesAsync();
            });

        using var context = contextFactory.CreateDbContext();
        var query = context.Entities.Where(e => (e.Text ?? "long fallback") == "long fallback");
        Assert.Equal(1, async ? await query.ExecuteDeleteAsync() : query.ExecuteDelete());

        AssertSql(
            """
SET NOCOUNT OFF;
DELETE FROM [e]
FROM [Entities] AS [e]
WHERE ISNULL(CAST([e].[Text] AS nvarchar(13)), N'long fallback') = N'long fallback'
""");
        Assert.Equal(2, (await context.Entities.SingleAsync()).Id);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Coalesce_over_set_operation_preserves_actual_sql_type(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<CoalesceSizeContext>(
            seed: async c =>
            {
                c.Entities.Add(new CoalesceSizeEntity { Id = 1, LongText = new string('x', 5000) });
                await c.SaveChangesAsync();
            });

        using var context = contextFactory.CreateDbContext();
        var query = context.Entities.Select(e => e.Text)
            .Concat(context.Entities.Select(e => e.LongText))
            .Select(s => s ?? "fallback");

        var result = async ? await query.ToListAsync() : query.ToList();
        Assert.Equal(2, result.Count);
        Assert.Contains("fallback", result);
        Assert.Contains(new string('x', 5000), result);
        Assert.Contains("COALESCE(", query.ToQueryString());
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Coalesce_over_computed_columns_preserves_actual_sql_type(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<CoalesceComputedContext>(
            seed: async c =>
            {
                c.Entities.AddRange(
                    new CoalesceComputedEntity { Id = 1, BinarySource = [1, 2, 3, 4] },
                    new CoalesceComputedEntity { Id = 2, Value = "abcdefghijklmnopqrst" });
                await c.SaveChangesAsync();
            });

        using var context = contextFactory.CreateDbContext();
        var query = context.Entities.OrderBy(e => e.Id).Select(
            e => new
            {
                Small = e.Small ?? "long fallback",
                Large = e.Large ?? "long fallback",
                Binary = e.Binary ?? e.ComputedBinary
            });
        var result = async ? await query.ToListAsync() : query.ToList();

        Assert.Equal(2, result.Count);
        Assert.Equal("long fallback", result[0].Small);
        Assert.Equal("long fallback", result[0].Large);
        Assert.Equal(new byte[] { 1, 2, 3, 4 }, result[0].Binary);
        Assert.Equal("abc", result[1].Small);
        Assert.Equal("abcdefghijklmnopqrst", result[1].Large);
        Assert.Null(result[1].Binary);

        var subquery = context.Entities.OrderBy(e => e.Id)
            .Select(
                e => context.Entities.Where(other => other.Id == e.Id)
                    .Select(other => other.Small).FirstOrDefault() ?? "long fallback");
        var subqueryResult = async ? await subquery.ToListAsync() : subquery.ToList();
        Assert.Equal(["long fallback", "abc"], subqueryResult);

        AssertSql(
            """
SELECT COALESCE([e].[Small], N'long fallback') AS [Small], COALESCE([e].[Large], N'long fallback') AS [Large], COALESCE([e].[Binary], [e].[ComputedBinary]) AS [Binary]
FROM [Entities] AS [e]
ORDER BY [e].[Id]
""",
            //
            """
SELECT COALESCE((
    SELECT TOP(1) [e0].[Small]
    FROM [Entities] AS [e0]
    WHERE [e0].[Id] = [e].[Id]), N'long fallback')
FROM [Entities] AS [e]
ORDER BY [e].[Id]
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Coalesce_over_view_columns_preserves_actual_sql_type(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<CoalesceViewContext>(
            seed: async c =>
            {
                c.Entities.AddRange(
                    new CoalesceViewSource { Id = 1 },
                    new CoalesceViewSource { Id = 2, Value = "abcdefghijklmnopqrst" });
                await c.SaveChangesAsync();
                await c.Database.ExecuteSqlRawAsync(
                    """
CREATE VIEW [CoalesceView] AS
SELECT [Id], CAST([Value] AS nvarchar(3)) AS [Small], CAST([Value] AS nvarchar(100)) AS [Large]
FROM [Entities]
""");
            });

        using var context = contextFactory.CreateDbContext();
        ClearLog();
        var query = context.Rows.OrderBy(e => e.Id)
            .Select(e => new { Small = e.Small ?? "long fallback", Large = e.Large ?? "long fallback" });
        var result = async ? await query.ToListAsync() : query.ToList();

        Assert.Equal(2, result.Count);
        Assert.Equal("long fallback", result[0].Small);
        Assert.Equal("long fallback", result[0].Large);
        Assert.Equal("abc", result[1].Small);
        Assert.Equal("abcdefghijklmnopqrst", result[1].Large);

        AssertSql(
            """
SELECT COALESCE([c].[Small], N'long fallback') AS [Small], COALESCE([c].[Large], N'long fallback') AS [Large]
FROM [CoalesceView] AS [c]
ORDER BY [c].[Id]
""");
    }

    protected class CoalesceComputedContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<CoalesceComputedEntity> Entities => Set<CoalesceComputedEntity>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<CoalesceComputedEntity>(
                b =>
                {
                    b.Property(e => e.Id).ValueGeneratedNever();
                    b.Property(e => e.Small).HasMaxLength(100).HasComputedColumnSql("CAST([Value] AS nvarchar(3))");
                    b.Property(e => e.Large).HasMaxLength(3).HasComputedColumnSql("CAST([Value] AS nvarchar(100))");
                    b.Property(e => e.Binary).HasMaxLength(2);
                    b.Property(e => e.BinarySource).HasMaxLength(8);
                    b.Property(e => e.ComputedBinary).HasMaxLength(3).HasComputedColumnSql("CAST([BinarySource] AS varbinary(8))");
                });
    }

    protected class CoalesceComputedEntity
    {
        public int Id { get; set; }
        public string? Value { get; set; }
        public string? Small { get; set; }
        public string? Large { get; set; }
        public byte[]? Binary { get; set; }
        public byte[]? BinarySource { get; set; }
        public byte[]? ComputedBinary { get; set; }
    }

    protected class CoalesceViewContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<CoalesceViewSource> Entities => Set<CoalesceViewSource>();
        public DbSet<CoalesceViewRow> Rows => Set<CoalesceViewRow>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<CoalesceViewSource>().Property(e => e.Id).ValueGeneratedNever();
            modelBuilder.Entity<CoalesceViewRow>(
                b =>
                {
                    b.HasNoKey().ToView("CoalesceView");
                    b.Property(e => e.Small).HasMaxLength(100);
                    b.Property(e => e.Large).HasMaxLength(3);
                });
        }
    }

    protected class CoalesceViewSource
    {
        public int Id { get; set; }
        public string? Value { get; set; }
    }

    protected class CoalesceViewRow
    {
        public int Id { get; set; }
        public string? Small { get; set; }
        public string? Large { get; set; }
    }

    protected class CoalesceSizeContext(DbContextOptions options) : DbContext(options)
    {
        public DbSet<CoalesceSizeEntity> Entities => Set<CoalesceSizeEntity>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<CoalesceSizeEntity>(
                b =>
                {
                    b.Property(e => e.Id).ValueGeneratedNever();
                    b.Property(e => e.Text).HasMaxLength(3);
                    b.Property(e => e.AnsiText).HasMaxLength(3).IsUnicode(false);
                    b.Property(e => e.Binary).HasMaxLength(2);
                    b.Property(e => e.BinaryFallback).HasMaxLength(8);
                    b.Property(e => e.Decimal).HasColumnType("decimal(5,2)");
                    b.Property(e => e.DecimalFallback).HasColumnType("decimal(10,4)");
                });
    }

    protected class CoalesceSizeEntity
    {
        public int Id { get; set; }
        public string? Text { get; set; }
        public string? AnsiText { get; set; }
        public string? LongText { get; set; }
        public byte[]? Binary { get; set; }
        public byte[]? BinaryFallback { get; set; }
        public byte[]? BinaryMax { get; set; }
        public decimal? Decimal { get; set; }
        public decimal? DecimalFallback { get; set; }
    }

    #region 5456

    [Fact]
    public virtual async Task Include_group_join_is_per_query_context()
    {
        var contextFactory = await InitializeNonSharedTest<Context5456>(
            seed: c => c.SeedAsync(),
            createTestStore: () => SqlServerTestStore.Create(NonSharedStoreName, multipleActiveResultSets: true));

        Parallel.For(
            0, 10, i =>
            {
                using var ctx = contextFactory.CreateDbContext();
                var result = ctx.Posts.Where(x => x.Blog!.Id > 1).Include(x => x.Blog).ToList();

                Assert.Equal(198, result.Count);
            });

        Parallel.For(
            0, 10, i =>
            {
                using var ctx = contextFactory.CreateDbContext();
                var result = ctx.Posts.Where(x => x.Blog!.Id > 1).Include(x => x.Blog).Include(x => x.Comments).ToList();

                Assert.Equal(198, result.Count);
            });

        Parallel.For(
            0, 10, i =>
            {
                using var ctx = contextFactory.CreateDbContext();
                var result = ctx.Posts.Where(x => x.Blog!.Id > 1).Include(x => x.Blog).ThenInclude(b => b!.Author).ToList();

                Assert.Equal(198, result.Count);
            });
    }

    [Fact]
    public virtual async Task Include_group_join_is_per_query_context_async()
    {
        var contextFactory = await InitializeNonSharedTest<Context5456>(
            seed: c => c.SeedAsync(),
            createTestStore: () => SqlServerTestStore.Create(NonSharedStoreName, multipleActiveResultSets: true));

        await Parallel.ForAsync(
            0, 10, async (i, ct) =>
            {
                using var ctx = contextFactory.CreateDbContext();
                var result = await ctx.Posts.Where(x => x.Blog!.Id > 1).Include(x => x.Blog).ToListAsync();

                Assert.Equal(198, result.Count);
            });

        await Parallel.ForAsync(
            0, 10, async (i, ct) =>
            {
                using var ctx = contextFactory.CreateDbContext();
                var result = await ctx.Posts.Where(x => x.Blog!.Id > 1).Include(x => x.Blog).Include(x => x.Comments)
                    .ToListAsync();

                Assert.Equal(198, result.Count);
            });

        await Parallel.ForAsync(
            0, 10, async (i, ct) =>
            {
                using var ctx = contextFactory.CreateDbContext();
                var result = await ctx.Posts.Where(x => x.Blog!.Id > 1).Include(x => x.Blog).ThenInclude(b => b!.Author)
                    .ToListAsync();

                Assert.Equal(198, result.Count);
            });
    }

    // Protected so that it can be used by inheriting tests, and so that things like unused setters are not removed.
    protected class Context5456(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Blog> Blogs { get; set; } = null!;
        public DbSet<Post> Posts { get; set; } = null!;
        public DbSet<Comment> Comments { get; set; } = null!;
        public DbSet<Author> Authors { get; set; } = null!;

        public Task SeedAsync()
        {
            for (var i = 0; i < 100; i++)
            {
                Add(
                    new Blog { Posts = [new Post { Comments = [new Comment(), new Comment()] }, new Post()], Author = new Author() });
            }

            return SaveChangesAsync();
        }

        public class Blog
        {
            public int Id { get; set; }
            public List<Post> Posts { get; set; } = null!;
            public Author? Author { get; set; }
        }

        public class Author
        {
            public int Id { get; set; }
            public List<Blog> Blogs { get; set; } = null!;
        }

        public class Post
        {
            public int Id { get; set; }
            public Blog? Blog { get; set; }
            public List<Comment> Comments { get; set; } = null!;
        }

        public class Comment
        {
            public int Id { get; set; }
            public Post? Blog { get; set; }
        }
    }

    #endregion

    #region 8864

    [Fact]
    public virtual async Task Select_nested_projection()
    {
        var contextFactory = await InitializeNonSharedTest<Context8864>(seed: c => c.SeedAsync());

        using (var context = contextFactory.CreateDbContext())
        {
            var customers = context.Customers
                .Select(c => new { Customer = c, CustomerAgain = Context8864.Get(context, c.Id) })
                .ToList();

            Assert.Equal(2, customers.Count);

            foreach (var customer in customers)
            {
                Assert.Same(customer.Customer, customer.CustomerAgain);
            }
        }

        AssertSql(
            """
SELECT [c].[Id], [c].[Name]
FROM [Customers] AS [c]
""",
            //
            """
@id='1'

SELECT TOP(2) [c].[Id], [c].[Name]
FROM [Customers] AS [c]
WHERE [c].[Id] = @id
""",
            //
            """
@id='2'

SELECT TOP(2) [c].[Id], [c].[Name]
FROM [Customers] AS [c]
WHERE [c].[Id] = @id
""");
    }

    // Protected so that it can be used by inheriting tests, and so that things like unused setters are not removed.
    protected class Context8864(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Customer> Customers { get; set; } = null!;

        public Task SeedAsync()
        {
            AddRange(
                new Customer { Name = "Alan" },
                new Customer { Name = "Elon" });

            return SaveChangesAsync();
        }

        public static Customer Get(Context8864 context, int id)
            => context.Customers.Single(c => c.Id == id);

        public class Customer
        {
            public int Id { get; set; }
            public string? Name { get; set; }
        }
    }

    #endregion

    #region 9214

    [Fact]
    public async Task Default_schema_applied_when_no_function_schema()
    {
        var contextFactory = await InitializeNonSharedTest<Context9214>(seed: c => c.SeedAsync());

        using (var context = contextFactory.CreateDbContext())
        {
            var result = context.Widgets.Where(w => w.Val == 1).Select(w => Context9214.AddOne(w.Val)).Single();

            Assert.Equal(2, result);

            AssertSql(
                """
SELECT TOP(2) [foo].[AddOne]([w].[Val])
FROM [foo].[Widgets] AS [w]
WHERE [w].[Val] = 1
""");
        }

        using (var context = contextFactory.CreateDbContext())
        {
            ClearLog();
            var result = context.Widgets.Where(w => w.Val == 1).Select(w => Context9214.AddTwo(w.Val)).Single();

            Assert.Equal(3, result);

            AssertSql(
                """
SELECT TOP(2) [dbo].[AddTwo]([w].[Val])
FROM [foo].[Widgets] AS [w]
WHERE [w].[Val] = 1
""");
        }
    }

    protected class Context9214(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Widget9214> Widgets { get; set; } = null!;

#pragma warning disable IDE0060 // Remove unused parameter
        public static int AddOne(int num)
            => throw new Exception();

        public static int AddTwo(int num)
            => throw new Exception();

        public static int AddThree(int num)
            => throw new Exception();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.HasDefaultSchema("foo");

            modelBuilder.Entity<Widget9214>().ToTable("Widgets", "foo");

            modelBuilder.HasDbFunction(typeof(Context9214).GetMethod(nameof(AddOne))!);
            modelBuilder.HasDbFunction(typeof(Context9214).GetMethod(nameof(AddTwo))!).HasSchema("dbo");
        }

        public async Task SeedAsync()
        {
            var w1 = new Widget9214 { Val = 1 };
            var w2 = new Widget9214 { Val = 2 };
            var w3 = new Widget9214 { Val = 3 };
            Widgets.AddRange(w1, w2, w3);
            await SaveChangesAsync();

            await Database.ExecuteSqlRawAsync(
                """
CREATE FUNCTION foo.AddOne (@num int)
RETURNS int
    AS
BEGIN
    return @num + 1 ;
END
""");

            await Database.ExecuteSqlRawAsync(
                """
CREATE FUNCTION dbo.AddTwo (@num int)
RETURNS int
    AS
BEGIN
    return @num + 2 ;
END
""");
        }

        public class Widget9214
        {
            public int Id { get; set; }
            public int Val { get; set; }
        }
    }

    #endregion

    #region 9277

    [Fact]
    public virtual async Task From_sql_gets_value_of_out_parameter_in_stored_procedure()
    {
        var contextFactory = await InitializeNonSharedTest<Context9277>(seed: c => c.SeedAsync());

        using var context = contextFactory.CreateDbContext();
        var valueParam = new SqlParameter
        {
            ParameterName = "Value",
            Value = 0,
            Direction = ParameterDirection.Output,
            SqlDbType = SqlDbType.Int
        };

        Assert.Equal(0, valueParam.Value);

        var blogs = context.Blogs.FromSqlRaw(
                "[dbo].[GetPersonAndVoteCount]  @id, @Value out",
                new SqlParameter { ParameterName = "id", Value = 1 },
                valueParam)
            .ToList();

        Assert.Single(blogs);
        Assert.Equal(1, valueParam.Value);
    }

    protected class Context9277(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Blog9277> Blogs { get; set; } = null!;

        public async Task SeedAsync()
        {
            await Database.ExecuteSqlRawAsync(
                """
CREATE PROCEDURE [dbo].[GetPersonAndVoteCount]
 (
    @id int,
    @Value int OUTPUT
)
AS
BEGIN
    SELECT @Value = SomeValue
    FROM dbo.Blogs
    WHERE Id = @id;
    SELECT *
    FROM dbo.Blogs
    WHERE Id = @id;
    END
""");

            AddRange(
                new Blog9277 { SomeValue = 1 },
                new Blog9277 { SomeValue = 2 },
                new Blog9277 { SomeValue = 3 }
            );

            await SaveChangesAsync();
        }

        public class Blog9277
        {
            public int Id { get; set; }
            public int SomeValue { get; set; }
        }
    }

    #endregion

    #region 12482

    [Fact]
    public virtual async Task Batch_insert_with_sqlvariant_different_types()
    {
        var contextFactory = await InitializeNonSharedTest<Context12482>();

        using var context = contextFactory.CreateDbContext();
        context.AddRange(
            new Context12482.BaseEntity { Value = 10.0999 },
            new Context12482.BaseEntity { Value = -12345 },
            new Context12482.BaseEntity { Value = "String Value" },
            new Context12482.BaseEntity { Value = new DateTime(2020, 1, 1) });

        context.SaveChanges();

        AssertSql(
            """
@p0='10.0999' (Nullable = true) (DbType = Object)
@p1='-12345' (Nullable = true) (DbType = Object)
@p2='String Value' (Size = 12) (DbType = Object)
@p3='2020-01-01T00:00:00.0000000' (Nullable = true) (DbType = Object)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
MERGE [BaseEntities] USING (
VALUES (@p0, 0),
(@p1, 1),
(@p2, 2),
(@p3, 3)) AS i ([Value], _Position) ON 1=0
WHEN NOT MATCHED THEN
INSERT ([Value])
VALUES (i.[Value])
OUTPUT INSERTED.[Id], i._Position;
""");
    }

    // Protected so that it can be used by inheriting tests, and so that things like unused setters are not removed.
    protected class Context12482(DbContextOptions options) : DbContext(options)
    {
        public virtual DbSet<BaseEntity> BaseEntities { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<BaseEntity>();

        public class BaseEntity
        {
            public int Id { get; set; }

            [Column(TypeName = "sql_variant")]
            public object? Value { get; set; }
        }
    }

    #endregion

    #region 12518

    [Fact]
    public virtual async Task Projecting_entity_with_value_converter_and_include_works()
    {
        var contextFactory = await InitializeNonSharedTest<Context12518>(seed: c => c.SeedAsync());
        using var context = contextFactory.CreateDbContext();
        var result = context.Parents.Include(p => p.Child).OrderBy(e => e.Id).FirstOrDefault();

        AssertSql(
            """
SELECT TOP(1) [p].[Id], [p].[ChildId], [c].[Id], [c].[ParentId], [c].[ULongRowVersion]
FROM [Parents] AS [p]
LEFT JOIN [Children] AS [c] ON [p].[ChildId] = [c].[Id]
ORDER BY [p].[Id]
""");
    }

    [Fact]
    public virtual async Task Projecting_column_with_value_converter_of_ulong_byte_array()
    {
        var contextFactory = await InitializeNonSharedTest<Context12518>(seed: c => c.SeedAsync());
        using var context = contextFactory.CreateDbContext();
        var result = context.Parents.OrderBy(e => e.Id).Select(p => (ulong?)p.Child!.ULongRowVersion).FirstOrDefault();

        AssertSql(
            """
SELECT TOP(1) [c].[ULongRowVersion]
FROM [Parents] AS [p]
LEFT JOIN [Children] AS [c] ON [p].[ChildId] = [c].[Id]
ORDER BY [p].[Id]
""");
    }

    protected class Context12518(DbContextOptions options) : DbContext(options)
    {
        public virtual DbSet<Parent12518> Parents { get; set; } = null!;
        public virtual DbSet<Child12518> Children { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            var child = modelBuilder.Entity<Child12518>();
            child.HasOne(_ => _.Parent)
                .WithOne(_ => _.Child)
                .HasForeignKey<Parent12518>(_ => _.ChildId);
            child.Property(x => x.ULongRowVersion)
                .HasConversion(new NumberToBytesConverter<ulong>())
                .IsRowVersion()
                .IsRequired()
                .HasColumnType("RowVersion");

            modelBuilder.Entity<Parent12518>();
        }

        public Task SeedAsync()
        {
            Parents.Add(new Parent12518());
            return SaveChangesAsync();
        }

        public class Parent12518
        {
            public Guid Id { get; set; } = Guid.NewGuid();
            public Guid? ChildId { get; set; }
            public Child12518? Child { get; set; }
        }

        public class Child12518
        {
            public Guid Id { get; set; } = Guid.NewGuid();
            public ulong ULongRowVersion { get; set; }
            public Guid ParentId { get; set; }
            public Parent12518? Parent { get; set; }
        }
    }

    #endregion

    #region 13118

    [Fact]
    public virtual async Task DateTime_Contains_with_smalldatetime_generates_correct_literal()
    {
        var contextFactory = await InitializeNonSharedTest<Context13118>(seed: c => c.SeedAsync());
        using var context = contextFactory.CreateDbContext();
        var testDateList = new List<DateTime> { new(2018, 10, 07) };
        var findRecordsWithDateInList = context.ReproEntity
            .Where(a => testDateList.Contains(a.MyTime))
            .ToList();

        Assert.Single(findRecordsWithDateInList);

        AssertSql(
            """
@testDateList1='2018-10-07T00:00:00.0000000' (DbType = DateTime)

SELECT [r].[Id], [r].[MyTime]
FROM [ReproEntity] AS [r]
WHERE [r].[MyTime] = @testDateList1
""");
    }

    // Protected so that it can be used by inheriting tests, and so that things like unused setters are not removed.
    protected class Context13118(DbContextOptions options) : DbContext(options)
    {
        public virtual DbSet<ReproEntity13118> ReproEntity { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<ReproEntity13118>(e => e.Property("MyTime").HasColumnType("smalldatetime"));

        public Task SeedAsync()
        {
            AddRange(
                new ReproEntity13118 { MyTime = new DateTime(2018, 10, 07) },
                new ReproEntity13118 { MyTime = new DateTime(2018, 10, 08) });

            return SaveChangesAsync();
        }
    }

    protected class ReproEntity13118
    {
        public Guid Id { get; set; }
        public DateTime MyTime { get; set; }
    }

    #endregion

    #region 14095

    [Theory, InlineData(false), InlineData(true)]
    public async Task Where_equals_DateTime_Now(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<Context14095>(seed: c => c.SeedAsync());

        using var context = contextFactory.CreateDbContext();
        var query = context.Dates.Where(d => d.DateTime2_2 == DateTime.Now
            || d.DateTime2_7 == DateTime.Now
            || d.DateTime == DateTime.Now
            || d.SmallDateTime == DateTime.Now);

        var results = async
            ? await query.ToListAsync()
            : query.ToList();

        Assert.Empty(results);

        AssertSql(
            """
SELECT [d].[Id], [d].[DateTime], [d].[DateTime2], [d].[DateTime2_0], [d].[DateTime2_1], [d].[DateTime2_2], [d].[DateTime2_3], [d].[DateTime2_4], [d].[DateTime2_5], [d].[DateTime2_6], [d].[DateTime2_7], [d].[SmallDateTime]
FROM [Dates] AS [d]
WHERE [d].[DateTime2_2] = GETDATE() OR [d].[DateTime2_7] = GETDATE() OR [d].[DateTime] = GETDATE() OR [d].[SmallDateTime] = GETDATE()
""");
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task Where_not_equals_DateTime_Now(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<Context14095>(seed: c => c.SeedAsync());

        using var context = contextFactory.CreateDbContext();
        var query = context.Dates.Where(d => d.DateTime2_2 != DateTime.Now
            && d.DateTime2_7 != DateTime.Now
            && d.DateTime != DateTime.Now
            && d.SmallDateTime != DateTime.Now);

        var results = async
            ? await query.ToListAsync()
            : query.ToList();

        Assert.Single(results);

        AssertSql(
            """
SELECT [d].[Id], [d].[DateTime], [d].[DateTime2], [d].[DateTime2_0], [d].[DateTime2_1], [d].[DateTime2_2], [d].[DateTime2_3], [d].[DateTime2_4], [d].[DateTime2_5], [d].[DateTime2_6], [d].[DateTime2_7], [d].[SmallDateTime]
FROM [Dates] AS [d]
WHERE [d].[DateTime2_2] <> GETDATE() AND [d].[DateTime2_7] <> GETDATE() AND [d].[DateTime] <> GETDATE() AND [d].[SmallDateTime] <> GETDATE()
""");
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task Where_equals_new_DateTime(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<Context14095>(seed: c => c.SeedAsync());

        using var context = contextFactory.CreateDbContext();
        var query = context.Dates.Where(d => d.SmallDateTime == new DateTime(1970, 9, 3, 12, 0, 0)
            && d.DateTime == new DateTime(1971, 9, 3, 12, 0, 10, 220)
            && d.DateTime2 == new DateTime(1972, 9, 3, 12, 0, 10, 333)
            && d.DateTime2_0 == new DateTime(1973, 9, 3, 12, 0, 10)
            && d.DateTime2_1 == new DateTime(1974, 9, 3, 12, 0, 10, 500)
            && d.DateTime2_2 == new DateTime(1975, 9, 3, 12, 0, 10, 660)
            && d.DateTime2_3 == new DateTime(1976, 9, 3, 12, 0, 10, 777)
            && d.DateTime2_4 == new DateTime(1977, 9, 3, 12, 0, 10, 888)
            && d.DateTime2_5 == new DateTime(1978, 9, 3, 12, 0, 10, 999)
            && d.DateTime2_6 == new DateTime(1979, 9, 3, 12, 0, 10, 111)
            && d.DateTime2_7 == new DateTime(1980, 9, 3, 12, 0, 10, 222));

        var results = async
            ? await query.ToListAsync()
            : query.ToList();

        Assert.Single(results);

        AssertSql(
            """
SELECT [d].[Id], [d].[DateTime], [d].[DateTime2], [d].[DateTime2_0], [d].[DateTime2_1], [d].[DateTime2_2], [d].[DateTime2_3], [d].[DateTime2_4], [d].[DateTime2_5], [d].[DateTime2_6], [d].[DateTime2_7], [d].[SmallDateTime]
FROM [Dates] AS [d]
WHERE [d].[SmallDateTime] = '1970-09-03T12:00:00' AND [d].[DateTime] = '1971-09-03T12:00:10.220' AND [d].[DateTime2] = '1972-09-03T12:00:10.3330000' AND [d].[DateTime2_0] = '1973-09-03T12:00:10' AND [d].[DateTime2_1] = '1974-09-03T12:00:10.5' AND [d].[DateTime2_2] = '1975-09-03T12:00:10.66' AND [d].[DateTime2_3] = '1976-09-03T12:00:10.777' AND [d].[DateTime2_4] = '1977-09-03T12:00:10.8880' AND [d].[DateTime2_5] = '1978-09-03T12:00:10.99900' AND [d].[DateTime2_6] = '1979-09-03T12:00:10.111000' AND [d].[DateTime2_7] = '1980-09-03T12:00:10.2220000'
""");
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task Where_contains_DateTime_literals(bool async)
    {
        var dateTimes = new[]
        {
            new DateTime(1970, 9, 3, 12, 0, 0),
            new DateTime(1971, 9, 3, 12, 0, 10, 220),
            new DateTime(1972, 9, 3, 12, 0, 10, 333),
            new DateTime(1973, 9, 3, 12, 0, 10),
            new DateTime(1974, 9, 3, 12, 0, 10, 500),
            new DateTime(1975, 9, 3, 12, 0, 10, 660),
            new DateTime(1976, 9, 3, 12, 0, 10, 777),
            new DateTime(1977, 9, 3, 12, 0, 10, 888),
            new DateTime(1978, 9, 3, 12, 0, 10, 999),
            new DateTime(1979, 9, 3, 12, 0, 10, 111),
            new DateTime(1980, 9, 3, 12, 0, 10, 222)
        };

        var contextFactory = await InitializeNonSharedTest<Context14095>(seed: c => c.SeedAsync());

        using var context = contextFactory.CreateDbContext();
        var query = context.Dates.Where(d => dateTimes.Contains(d.SmallDateTime)
            && dateTimes.Contains(d.DateTime)
            && dateTimes.Contains(d.DateTime2)
            && dateTimes.Contains(d.DateTime2_0)
            && dateTimes.Contains(d.DateTime2_1)
            && dateTimes.Contains(d.DateTime2_2)
            && dateTimes.Contains(d.DateTime2_3)
            && dateTimes.Contains(d.DateTime2_4)
            && dateTimes.Contains(d.DateTime2_5)
            && dateTimes.Contains(d.DateTime2_6)
            && dateTimes.Contains(d.DateTime2_7));

        var results = async
            ? await query.ToListAsync()
            : query.ToList();

        Assert.Single(results);

        AssertSql(
            """
@dateTimes1='1970-09-03T12:00:00.0000000' (DbType = DateTime)
@dateTimes2='1971-09-03T12:00:10.2200000' (DbType = DateTime)
@dateTimes3='1972-09-03T12:00:10.3330000' (DbType = DateTime)
@dateTimes4='1973-09-03T12:00:10.0000000' (DbType = DateTime)
@dateTimes5='1974-09-03T12:00:10.5000000' (DbType = DateTime)
@dateTimes6='1975-09-03T12:00:10.6600000' (DbType = DateTime)
@dateTimes7='1976-09-03T12:00:10.7770000' (DbType = DateTime)
@dateTimes8='1977-09-03T12:00:10.8880000' (DbType = DateTime)
@dateTimes9='1978-09-03T12:00:10.9990000' (DbType = DateTime)
@dateTimes10='1979-09-03T12:00:10.1110000' (DbType = DateTime)
@dateTimes11='1980-09-03T12:00:10.2220000' (DbType = DateTime)
@dateTimes12='1980-09-03T12:00:10.2220000' (DbType = DateTime)
@dateTimes13='1980-09-03T12:00:10.2220000' (DbType = DateTime)
@dateTimes14='1980-09-03T12:00:10.2220000' (DbType = DateTime)
@dateTimes15='1980-09-03T12:00:10.2220000' (DbType = DateTime)
@dateTimes16='1980-09-03T12:00:10.2220000' (DbType = DateTime)
@dateTimes17='1980-09-03T12:00:10.2220000' (DbType = DateTime)
@dateTimes18='1980-09-03T12:00:10.2220000' (DbType = DateTime)
@dateTimes19='1980-09-03T12:00:10.2220000' (DbType = DateTime)
@dateTimes20='1980-09-03T12:00:10.2220000' (DbType = DateTime)
@dateTimes21='1970-09-03T12:00:00.0000000' (DbType = DateTime)
@dateTimes22='1971-09-03T12:00:10.2200000' (DbType = DateTime)
@dateTimes23='1972-09-03T12:00:10.3330000' (DbType = DateTime)
@dateTimes24='1973-09-03T12:00:10.0000000' (DbType = DateTime)
@dateTimes25='1974-09-03T12:00:10.5000000' (DbType = DateTime)
@dateTimes26='1975-09-03T12:00:10.6600000' (DbType = DateTime)
@dateTimes27='1976-09-03T12:00:10.7770000' (DbType = DateTime)
@dateTimes28='1977-09-03T12:00:10.8880000' (DbType = DateTime)
@dateTimes29='1978-09-03T12:00:10.9990000' (DbType = DateTime)
@dateTimes30='1979-09-03T12:00:10.1110000' (DbType = DateTime)
@dateTimes31='1980-09-03T12:00:10.2220000' (DbType = DateTime)
@dateTimes32='1980-09-03T12:00:10.2220000' (DbType = DateTime)
@dateTimes33='1980-09-03T12:00:10.2220000' (DbType = DateTime)
@dateTimes34='1980-09-03T12:00:10.2220000' (DbType = DateTime)
@dateTimes35='1980-09-03T12:00:10.2220000' (DbType = DateTime)
@dateTimes36='1980-09-03T12:00:10.2220000' (DbType = DateTime)
@dateTimes37='1980-09-03T12:00:10.2220000' (DbType = DateTime)
@dateTimes38='1980-09-03T12:00:10.2220000' (DbType = DateTime)
@dateTimes39='1980-09-03T12:00:10.2220000' (DbType = DateTime)
@dateTimes40='1980-09-03T12:00:10.2220000' (DbType = DateTime)
@dateTimes41='1970-09-03T12:00:00.0000000'
@dateTimes42='1971-09-03T12:00:10.2200000'
@dateTimes43='1972-09-03T12:00:10.3330000'
@dateTimes44='1973-09-03T12:00:10.0000000'
@dateTimes45='1974-09-03T12:00:10.5000000'
@dateTimes46='1975-09-03T12:00:10.6600000'
@dateTimes47='1976-09-03T12:00:10.7770000'
@dateTimes48='1977-09-03T12:00:10.8880000'
@dateTimes49='1978-09-03T12:00:10.9990000'
@dateTimes50='1979-09-03T12:00:10.1110000'
@dateTimes51='1980-09-03T12:00:10.2220000'
@dateTimes52='1980-09-03T12:00:10.2220000'
@dateTimes53='1980-09-03T12:00:10.2220000'
@dateTimes54='1980-09-03T12:00:10.2220000'
@dateTimes55='1980-09-03T12:00:10.2220000'
@dateTimes56='1980-09-03T12:00:10.2220000'
@dateTimes57='1980-09-03T12:00:10.2220000'
@dateTimes58='1980-09-03T12:00:10.2220000'
@dateTimes59='1980-09-03T12:00:10.2220000'
@dateTimes60='1980-09-03T12:00:10.2220000'
@dateTimes61='1970-09-03T12:00:00.0000000'
@dateTimes62='1971-09-03T12:00:10.2200000'
@dateTimes63='1972-09-03T12:00:10.3330000'
@dateTimes64='1973-09-03T12:00:10.0000000'
@dateTimes65='1974-09-03T12:00:10.5000000'
@dateTimes66='1975-09-03T12:00:10.6600000'
@dateTimes67='1976-09-03T12:00:10.7770000'
@dateTimes68='1977-09-03T12:00:10.8880000'
@dateTimes69='1978-09-03T12:00:10.9990000'
@dateTimes70='1979-09-03T12:00:10.1110000'
@dateTimes71='1980-09-03T12:00:10.2220000'
@dateTimes72='1980-09-03T12:00:10.2220000'
@dateTimes73='1980-09-03T12:00:10.2220000'
@dateTimes74='1980-09-03T12:00:10.2220000'
@dateTimes75='1980-09-03T12:00:10.2220000'
@dateTimes76='1980-09-03T12:00:10.2220000'
@dateTimes77='1980-09-03T12:00:10.2220000'
@dateTimes78='1980-09-03T12:00:10.2220000'
@dateTimes79='1980-09-03T12:00:10.2220000'
@dateTimes80='1980-09-03T12:00:10.2220000'
@dateTimes81='1970-09-03T12:00:00.0000000' (Scale = 1)
@dateTimes82='1971-09-03T12:00:10.2200000' (Scale = 1)
@dateTimes83='1972-09-03T12:00:10.3330000' (Scale = 1)
@dateTimes84='1973-09-03T12:00:10.0000000' (Scale = 1)
@dateTimes85='1974-09-03T12:00:10.5000000' (Scale = 1)
@dateTimes86='1975-09-03T12:00:10.6600000' (Scale = 1)
@dateTimes87='1976-09-03T12:00:10.7770000' (Scale = 1)
@dateTimes88='1977-09-03T12:00:10.8880000' (Scale = 1)
@dateTimes89='1978-09-03T12:00:10.9990000' (Scale = 1)
@dateTimes90='1979-09-03T12:00:10.1110000' (Scale = 1)
@dateTimes91='1980-09-03T12:00:10.2220000' (Scale = 1)
@dateTimes92='1980-09-03T12:00:10.2220000' (Scale = 1)
@dateTimes93='1980-09-03T12:00:10.2220000' (Scale = 1)
@dateTimes94='1980-09-03T12:00:10.2220000' (Scale = 1)
@dateTimes95='1980-09-03T12:00:10.2220000' (Scale = 1)
@dateTimes96='1980-09-03T12:00:10.2220000' (Scale = 1)
@dateTimes97='1980-09-03T12:00:10.2220000' (Scale = 1)
@dateTimes98='1980-09-03T12:00:10.2220000' (Scale = 1)
@dateTimes99='1980-09-03T12:00:10.2220000' (Scale = 1)
@dateTimes100='1980-09-03T12:00:10.2220000' (Scale = 1)
@dateTimes101='1970-09-03T12:00:00.0000000' (Scale = 2)
@dateTimes102='1971-09-03T12:00:10.2200000' (Scale = 2)
@dateTimes103='1972-09-03T12:00:10.3330000' (Scale = 2)
@dateTimes104='1973-09-03T12:00:10.0000000' (Scale = 2)
@dateTimes105='1974-09-03T12:00:10.5000000' (Scale = 2)
@dateTimes106='1975-09-03T12:00:10.6600000' (Scale = 2)
@dateTimes107='1976-09-03T12:00:10.7770000' (Scale = 2)
@dateTimes108='1977-09-03T12:00:10.8880000' (Scale = 2)
@dateTimes109='1978-09-03T12:00:10.9990000' (Scale = 2)
@dateTimes110='1979-09-03T12:00:10.1110000' (Scale = 2)
@dateTimes111='1980-09-03T12:00:10.2220000' (Scale = 2)
@dateTimes112='1980-09-03T12:00:10.2220000' (Scale = 2)
@dateTimes113='1980-09-03T12:00:10.2220000' (Scale = 2)
@dateTimes114='1980-09-03T12:00:10.2220000' (Scale = 2)
@dateTimes115='1980-09-03T12:00:10.2220000' (Scale = 2)
@dateTimes116='1980-09-03T12:00:10.2220000' (Scale = 2)
@dateTimes117='1980-09-03T12:00:10.2220000' (Scale = 2)
@dateTimes118='1980-09-03T12:00:10.2220000' (Scale = 2)
@dateTimes119='1980-09-03T12:00:10.2220000' (Scale = 2)
@dateTimes120='1980-09-03T12:00:10.2220000' (Scale = 2)
@dateTimes121='1970-09-03T12:00:00.0000000' (Scale = 3)
@dateTimes122='1971-09-03T12:00:10.2200000' (Scale = 3)
@dateTimes123='1972-09-03T12:00:10.3330000' (Scale = 3)
@dateTimes124='1973-09-03T12:00:10.0000000' (Scale = 3)
@dateTimes125='1974-09-03T12:00:10.5000000' (Scale = 3)
@dateTimes126='1975-09-03T12:00:10.6600000' (Scale = 3)
@dateTimes127='1976-09-03T12:00:10.7770000' (Scale = 3)
@dateTimes128='1977-09-03T12:00:10.8880000' (Scale = 3)
@dateTimes129='1978-09-03T12:00:10.9990000' (Scale = 3)
@dateTimes130='1979-09-03T12:00:10.1110000' (Scale = 3)
@dateTimes131='1980-09-03T12:00:10.2220000' (Scale = 3)
@dateTimes132='1980-09-03T12:00:10.2220000' (Scale = 3)
@dateTimes133='1980-09-03T12:00:10.2220000' (Scale = 3)
@dateTimes134='1980-09-03T12:00:10.2220000' (Scale = 3)
@dateTimes135='1980-09-03T12:00:10.2220000' (Scale = 3)
@dateTimes136='1980-09-03T12:00:10.2220000' (Scale = 3)
@dateTimes137='1980-09-03T12:00:10.2220000' (Scale = 3)
@dateTimes138='1980-09-03T12:00:10.2220000' (Scale = 3)
@dateTimes139='1980-09-03T12:00:10.2220000' (Scale = 3)
@dateTimes140='1980-09-03T12:00:10.2220000' (Scale = 3)
@dateTimes141='1970-09-03T12:00:00.0000000' (Scale = 4)
@dateTimes142='1971-09-03T12:00:10.2200000' (Scale = 4)
@dateTimes143='1972-09-03T12:00:10.3330000' (Scale = 4)
@dateTimes144='1973-09-03T12:00:10.0000000' (Scale = 4)
@dateTimes145='1974-09-03T12:00:10.5000000' (Scale = 4)
@dateTimes146='1975-09-03T12:00:10.6600000' (Scale = 4)
@dateTimes147='1976-09-03T12:00:10.7770000' (Scale = 4)
@dateTimes148='1977-09-03T12:00:10.8880000' (Scale = 4)
@dateTimes149='1978-09-03T12:00:10.9990000' (Scale = 4)
@dateTimes150='1979-09-03T12:00:10.1110000' (Scale = 4)
@dateTimes151='1980-09-03T12:00:10.2220000' (Scale = 4)
@dateTimes152='1980-09-03T12:00:10.2220000' (Scale = 4)
@dateTimes153='1980-09-03T12:00:10.2220000' (Scale = 4)
@dateTimes154='1980-09-03T12:00:10.2220000' (Scale = 4)
@dateTimes155='1980-09-03T12:00:10.2220000' (Scale = 4)
@dateTimes156='1980-09-03T12:00:10.2220000' (Scale = 4)
@dateTimes157='1980-09-03T12:00:10.2220000' (Scale = 4)
@dateTimes158='1980-09-03T12:00:10.2220000' (Scale = 4)
@dateTimes159='1980-09-03T12:00:10.2220000' (Scale = 4)
@dateTimes160='1980-09-03T12:00:10.2220000' (Scale = 4)
@dateTimes161='1970-09-03T12:00:00.0000000' (Scale = 5)
@dateTimes162='1971-09-03T12:00:10.2200000' (Scale = 5)
@dateTimes163='1972-09-03T12:00:10.3330000' (Scale = 5)
@dateTimes164='1973-09-03T12:00:10.0000000' (Scale = 5)
@dateTimes165='1974-09-03T12:00:10.5000000' (Scale = 5)
@dateTimes166='1975-09-03T12:00:10.6600000' (Scale = 5)
@dateTimes167='1976-09-03T12:00:10.7770000' (Scale = 5)
@dateTimes168='1977-09-03T12:00:10.8880000' (Scale = 5)
@dateTimes169='1978-09-03T12:00:10.9990000' (Scale = 5)
@dateTimes170='1979-09-03T12:00:10.1110000' (Scale = 5)
@dateTimes171='1980-09-03T12:00:10.2220000' (Scale = 5)
@dateTimes172='1980-09-03T12:00:10.2220000' (Scale = 5)
@dateTimes173='1980-09-03T12:00:10.2220000' (Scale = 5)
@dateTimes174='1980-09-03T12:00:10.2220000' (Scale = 5)
@dateTimes175='1980-09-03T12:00:10.2220000' (Scale = 5)
@dateTimes176='1980-09-03T12:00:10.2220000' (Scale = 5)
@dateTimes177='1980-09-03T12:00:10.2220000' (Scale = 5)
@dateTimes178='1980-09-03T12:00:10.2220000' (Scale = 5)
@dateTimes179='1980-09-03T12:00:10.2220000' (Scale = 5)
@dateTimes180='1980-09-03T12:00:10.2220000' (Scale = 5)
@dateTimes181='1970-09-03T12:00:00.0000000' (Scale = 6)
@dateTimes182='1971-09-03T12:00:10.2200000' (Scale = 6)
@dateTimes183='1972-09-03T12:00:10.3330000' (Scale = 6)
@dateTimes184='1973-09-03T12:00:10.0000000' (Scale = 6)
@dateTimes185='1974-09-03T12:00:10.5000000' (Scale = 6)
@dateTimes186='1975-09-03T12:00:10.6600000' (Scale = 6)
@dateTimes187='1976-09-03T12:00:10.7770000' (Scale = 6)
@dateTimes188='1977-09-03T12:00:10.8880000' (Scale = 6)
@dateTimes189='1978-09-03T12:00:10.9990000' (Scale = 6)
@dateTimes190='1979-09-03T12:00:10.1110000' (Scale = 6)
@dateTimes191='1980-09-03T12:00:10.2220000' (Scale = 6)
@dateTimes192='1980-09-03T12:00:10.2220000' (Scale = 6)
@dateTimes193='1980-09-03T12:00:10.2220000' (Scale = 6)
@dateTimes194='1980-09-03T12:00:10.2220000' (Scale = 6)
@dateTimes195='1980-09-03T12:00:10.2220000' (Scale = 6)
@dateTimes196='1980-09-03T12:00:10.2220000' (Scale = 6)
@dateTimes197='1980-09-03T12:00:10.2220000' (Scale = 6)
@dateTimes198='1980-09-03T12:00:10.2220000' (Scale = 6)
@dateTimes199='1980-09-03T12:00:10.2220000' (Scale = 6)
@dateTimes200='1980-09-03T12:00:10.2220000' (Scale = 6)
@dateTimes201='1970-09-03T12:00:00.0000000' (Scale = 7)
@dateTimes202='1971-09-03T12:00:10.2200000' (Scale = 7)
@dateTimes203='1972-09-03T12:00:10.3330000' (Scale = 7)
@dateTimes204='1973-09-03T12:00:10.0000000' (Scale = 7)
@dateTimes205='1974-09-03T12:00:10.5000000' (Scale = 7)
@dateTimes206='1975-09-03T12:00:10.6600000' (Scale = 7)
@dateTimes207='1976-09-03T12:00:10.7770000' (Scale = 7)
@dateTimes208='1977-09-03T12:00:10.8880000' (Scale = 7)
@dateTimes209='1978-09-03T12:00:10.9990000' (Scale = 7)
@dateTimes210='1979-09-03T12:00:10.1110000' (Scale = 7)
@dateTimes211='1980-09-03T12:00:10.2220000' (Scale = 7)
@dateTimes212='1980-09-03T12:00:10.2220000' (Scale = 7)
@dateTimes213='1980-09-03T12:00:10.2220000' (Scale = 7)
@dateTimes214='1980-09-03T12:00:10.2220000' (Scale = 7)
@dateTimes215='1980-09-03T12:00:10.2220000' (Scale = 7)
@dateTimes216='1980-09-03T12:00:10.2220000' (Scale = 7)
@dateTimes217='1980-09-03T12:00:10.2220000' (Scale = 7)
@dateTimes218='1980-09-03T12:00:10.2220000' (Scale = 7)
@dateTimes219='1980-09-03T12:00:10.2220000' (Scale = 7)
@dateTimes220='1980-09-03T12:00:10.2220000' (Scale = 7)

SELECT [d].[Id], [d].[DateTime], [d].[DateTime2], [d].[DateTime2_0], [d].[DateTime2_1], [d].[DateTime2_2], [d].[DateTime2_3], [d].[DateTime2_4], [d].[DateTime2_5], [d].[DateTime2_6], [d].[DateTime2_7], [d].[SmallDateTime]
FROM [Dates] AS [d]
WHERE [d].[SmallDateTime] IN (@dateTimes1, @dateTimes2, @dateTimes3, @dateTimes4, @dateTimes5, @dateTimes6, @dateTimes7, @dateTimes8, @dateTimes9, @dateTimes10, @dateTimes11, @dateTimes12, @dateTimes13, @dateTimes14, @dateTimes15, @dateTimes16, @dateTimes17, @dateTimes18, @dateTimes19, @dateTimes20) AND [d].[DateTime] IN (@dateTimes21, @dateTimes22, @dateTimes23, @dateTimes24, @dateTimes25, @dateTimes26, @dateTimes27, @dateTimes28, @dateTimes29, @dateTimes30, @dateTimes31, @dateTimes32, @dateTimes33, @dateTimes34, @dateTimes35, @dateTimes36, @dateTimes37, @dateTimes38, @dateTimes39, @dateTimes40) AND [d].[DateTime2] IN (@dateTimes41, @dateTimes42, @dateTimes43, @dateTimes44, @dateTimes45, @dateTimes46, @dateTimes47, @dateTimes48, @dateTimes49, @dateTimes50, @dateTimes51, @dateTimes52, @dateTimes53, @dateTimes54, @dateTimes55, @dateTimes56, @dateTimes57, @dateTimes58, @dateTimes59, @dateTimes60) AND [d].[DateTime2_0] IN (@dateTimes61, @dateTimes62, @dateTimes63, @dateTimes64, @dateTimes65, @dateTimes66, @dateTimes67, @dateTimes68, @dateTimes69, @dateTimes70, @dateTimes71, @dateTimes72, @dateTimes73, @dateTimes74, @dateTimes75, @dateTimes76, @dateTimes77, @dateTimes78, @dateTimes79, @dateTimes80) AND [d].[DateTime2_1] IN (@dateTimes81, @dateTimes82, @dateTimes83, @dateTimes84, @dateTimes85, @dateTimes86, @dateTimes87, @dateTimes88, @dateTimes89, @dateTimes90, @dateTimes91, @dateTimes92, @dateTimes93, @dateTimes94, @dateTimes95, @dateTimes96, @dateTimes97, @dateTimes98, @dateTimes99, @dateTimes100) AND [d].[DateTime2_2] IN (@dateTimes101, @dateTimes102, @dateTimes103, @dateTimes104, @dateTimes105, @dateTimes106, @dateTimes107, @dateTimes108, @dateTimes109, @dateTimes110, @dateTimes111, @dateTimes112, @dateTimes113, @dateTimes114, @dateTimes115, @dateTimes116, @dateTimes117, @dateTimes118, @dateTimes119, @dateTimes120) AND [d].[DateTime2_3] IN (@dateTimes121, @dateTimes122, @dateTimes123, @dateTimes124, @dateTimes125, @dateTimes126, @dateTimes127, @dateTimes128, @dateTimes129, @dateTimes130, @dateTimes131, @dateTimes132, @dateTimes133, @dateTimes134, @dateTimes135, @dateTimes136, @dateTimes137, @dateTimes138, @dateTimes139, @dateTimes140) AND [d].[DateTime2_4] IN (@dateTimes141, @dateTimes142, @dateTimes143, @dateTimes144, @dateTimes145, @dateTimes146, @dateTimes147, @dateTimes148, @dateTimes149, @dateTimes150, @dateTimes151, @dateTimes152, @dateTimes153, @dateTimes154, @dateTimes155, @dateTimes156, @dateTimes157, @dateTimes158, @dateTimes159, @dateTimes160) AND [d].[DateTime2_5] IN (@dateTimes161, @dateTimes162, @dateTimes163, @dateTimes164, @dateTimes165, @dateTimes166, @dateTimes167, @dateTimes168, @dateTimes169, @dateTimes170, @dateTimes171, @dateTimes172, @dateTimes173, @dateTimes174, @dateTimes175, @dateTimes176, @dateTimes177, @dateTimes178, @dateTimes179, @dateTimes180) AND [d].[DateTime2_6] IN (@dateTimes181, @dateTimes182, @dateTimes183, @dateTimes184, @dateTimes185, @dateTimes186, @dateTimes187, @dateTimes188, @dateTimes189, @dateTimes190, @dateTimes191, @dateTimes192, @dateTimes193, @dateTimes194, @dateTimes195, @dateTimes196, @dateTimes197, @dateTimes198, @dateTimes199, @dateTimes200) AND [d].[DateTime2_7] IN (@dateTimes201, @dateTimes202, @dateTimes203, @dateTimes204, @dateTimes205, @dateTimes206, @dateTimes207, @dateTimes208, @dateTimes209, @dateTimes210, @dateTimes211, @dateTimes212, @dateTimes213, @dateTimes214, @dateTimes215, @dateTimes216, @dateTimes217, @dateTimes218, @dateTimes219, @dateTimes220)
""");
    }

    protected class Context14095(DbContextOptions options) : DbContext(options)
    {
        public DbSet<DatesAndPrunes14095> Dates { get; set; } = null!;

        public Task SeedAsync()
        {
            Add(
                new DatesAndPrunes14095
                {
                    SmallDateTime = new DateTime(1970, 9, 3, 12, 0, 0),
                    DateTime = new DateTime(1971, 9, 3, 12, 0, 10, 220),
                    DateTime2 = new DateTime(1972, 9, 3, 12, 0, 10, 333),
                    DateTime2_0 = new DateTime(1973, 9, 3, 12, 0, 10),
                    DateTime2_1 = new DateTime(1974, 9, 3, 12, 0, 10, 500),
                    DateTime2_2 = new DateTime(1975, 9, 3, 12, 0, 10, 660),
                    DateTime2_3 = new DateTime(1976, 9, 3, 12, 0, 10, 777),
                    DateTime2_4 = new DateTime(1977, 9, 3, 12, 0, 10, 888),
                    DateTime2_5 = new DateTime(1978, 9, 3, 12, 0, 10, 999),
                    DateTime2_6 = new DateTime(1979, 9, 3, 12, 0, 10, 111),
                    DateTime2_7 = new DateTime(1980, 9, 3, 12, 0, 10, 222)
                });
            return SaveChangesAsync();
        }

        public class DatesAndPrunes14095
        {
            public int Id { get; set; }

            [Column(TypeName = "smalldatetime")]
            public DateTime SmallDateTime { get; set; }

            [Column(TypeName = "datetime")]
            public DateTime DateTime { get; set; }

            [Column(TypeName = "datetime2")]
            public DateTime DateTime2 { get; set; }

            [Column(TypeName = "datetime2(0)")]
            public DateTime DateTime2_0 { get; set; }

            [Column(TypeName = "datetime2(1)")]
            public DateTime DateTime2_1 { get; set; }

            [Column(TypeName = "datetime2(2)")]
            public DateTime DateTime2_2 { get; set; }

            [Column(TypeName = "datetime2(3)")]
            public DateTime DateTime2_3 { get; set; }

            [Column(TypeName = "datetime2(4)")]
            public DateTime DateTime2_4 { get; set; }

            [Column(TypeName = "datetime2(5)")]
            public DateTime DateTime2_5 { get; set; }

            [Column(TypeName = "datetime2(6)")]
            public DateTime DateTime2_6 { get; set; }

            [Column(TypeName = "datetime2(7)")]
            public DateTime DateTime2_7 { get; set; }
        }
    }

    #endregion

    #region 15518

    [Theory, InlineData(false), InlineData(true)]
    public virtual async Task Nested_queries_does_not_cause_concurrency_exception_sync(bool tracking)
    {
        var contextFactory = await InitializeNonSharedTest<Context15518>(seed: c => c.SeedAsync());

        using (var context = contextFactory.CreateDbContext())
        {
            var query = context.Repos.OrderBy(r => r.Id).Where(r => r.Id > 0);
            query = tracking ? query.AsTracking() : query.AsNoTracking();

            foreach (var a in query)
            {
                foreach (var b in query)
                {
                }
            }
        }

        using (var context = contextFactory.CreateDbContext())
        {
            var query = context.Repos.OrderBy(r => r.Id).Where(r => r.Id > 0);
            query = tracking ? query.AsTracking() : query.AsNoTracking();

            await foreach (var a in query.AsAsyncEnumerable())
            {
                await foreach (var b in query.AsAsyncEnumerable())
                {
                }
            }
        }

        AssertSql(
            """
SELECT [r].[Id], [r].[Name]
FROM [Repos] AS [r]
WHERE [r].[Id] > 0
ORDER BY [r].[Id]
""",
            //
            """
SELECT [r].[Id], [r].[Name]
FROM [Repos] AS [r]
WHERE [r].[Id] > 0
ORDER BY [r].[Id]
""",
            //
            """
SELECT [r].[Id], [r].[Name]
FROM [Repos] AS [r]
WHERE [r].[Id] > 0
ORDER BY [r].[Id]
""",
            //
            """
SELECT [r].[Id], [r].[Name]
FROM [Repos] AS [r]
WHERE [r].[Id] > 0
ORDER BY [r].[Id]
""",
            //
            """
SELECT [r].[Id], [r].[Name]
FROM [Repos] AS [r]
WHERE [r].[Id] > 0
ORDER BY [r].[Id]
""",
            //
            """
SELECT [r].[Id], [r].[Name]
FROM [Repos] AS [r]
WHERE [r].[Id] > 0
ORDER BY [r].[Id]
""");
    }

    // Protected so that it can be used by inheriting tests, and so that things like unused setters are not removed.
    protected class Context15518(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Repo> Repos { get; set; } = null!;

        public Task SeedAsync()
        {
            AddRange(
                new Repo { Name = "London" },
                new Repo { Name = "New York" });

            return SaveChangesAsync();
        }

        public class Repo
        {
            public int Id { get; set; }
            public string? Name { get; set; }
        }
    }

    #endregion

    #region 19206

    [Fact]
    public virtual async Task From_sql_expression_compares_correctly()
    {
        var contextFactory = await InitializeNonSharedTest<Context19206>(seed: c => c.SeedAsync());

        using var context = contextFactory.CreateDbContext();
        var query = from t1 in context.Tests.FromSql(
                        $"Select * from Tests Where Type = {Context19206.TestType19206.Unit}")
                    from t2 in context.Tests.FromSql(
                        $"Select * from Tests Where Type = {Context19206.TestType19206.Integration}")
                    select new { t1, t2 };

        var result = query.ToList();

        var item = Assert.Single(result);
        Assert.Equal(Context19206.TestType19206.Unit, item.t1.Type);
        Assert.Equal(Context19206.TestType19206.Integration, item.t2.Type);

        AssertSql(
            """
p0='0'
p1='1'

SELECT [m].[Id], [m].[Type], [m0].[Id], [m0].[Type]
FROM (
    Select * from Tests Where Type = @p0
) AS [m]
CROSS JOIN (
    Select * from Tests Where Type = @p1
) AS [m0]
""");
    }

    // Protected so that it can be used by inheriting tests, and so that things like unused setters are not removed.
    protected class Context19206(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Test> Tests { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
        }

        public Task SeedAsync()
        {
            Add(new Test { Type = TestType19206.Unit });
            Add(new Test { Type = TestType19206.Integration });
            return SaveChangesAsync();
        }

        public class Test
        {
            public int Id { get; set; }
            public TestType19206 Type { get; set; }
        }

        public enum TestType19206
        {
            Unit,
            Integration,
        }
    }

    #endregion

    #region 21666

    [Fact]
    public virtual async Task Thread_safety_in_relational_command_cache()
    {
        var contextFactory = await InitializeNonSharedTest<Context21666>(
            onConfiguring: options => ((IDbContextOptionsBuilderInfrastructure)options).AddOrUpdateExtension(
                options.Options.FindExtension<SqlServerOptionsExtension>()!
                    .WithConnection(null)
                    .WithConnectionString(SqlServerTestStore.CreateConnectionString(NonSharedStoreName))));

        var ids = new[] { 1, 2, 3 };

        Parallel.For(
            0, 100,
            i =>
            {
                using var context = contextFactory.CreateDbContext();
                var query = context.Lists.Where(l => !l.IsDeleted && ids.Contains(l.Id)).ToList();
            });
    }

    // Protected so that it can be used by inheriting tests, and so that things like unused setters are not removed.
    protected class Context21666(DbContextOptions options) : DbContext(options)
    {
        public DbSet<List> Lists { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
        }

        public class List
        {
            public int Id { get; set; }
            public bool IsDeleted { get; set; }
        }
    }

    #endregion

    #region 23282

    [ConditionalFact(typeof(SqlServerTestEnvironment), nameof(SqlServerTestEnvironment.IsSqlClrSupported))]
    public virtual async Task Can_query_point_with_buffered_data_reader()
    {
        var contextFactory = await InitializeNonSharedTest<Context23282>(
            seed: c => c.SeedAsync(),
            onConfiguring: o => new SqlServerDbContextOptionsBuilder(o).UseNetTopologySuite(),
            addServices: c => c.AddEntityFrameworkSqlServerNetTopologySuite());

        using var context = contextFactory.CreateDbContext();
        var testUser = context.Locations.FirstOrDefault(x => x.Name == "My Location");

        Assert.NotNull(testUser);

        AssertSql(
            """
SELECT TOP(1) [l].[Id], [l].[Name], [l].[Address_County], [l].[Address_Line1], [l].[Address_Line2], [l].[Address_Point], [l].[Address_Postcode], [l].[Address_Town], [l].[Address_Value]
FROM [Locations] AS [l]
WHERE [l].[Name] = N'My Location'
""");
    }

    // Protected so that it can be used by inheriting tests, and so that things like unused setters are not removed.
    protected class Context23282(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Location> Locations { get; set; } = null!;

        public Task SeedAsync()
        {
            Locations.Add(
                new Location
                {
                    Name = "My Location",
                    Address = new Address
                    {
                        Line1 = "1 Fake Street",
                        Town = "Fake Town",
                        County = "Fakeshire",
                        Postcode = "PO57 0DE",
                        Point = new Point(115.7930, 37.2431) { SRID = 4326 }
                    }
                });
            return SaveChangesAsync();
        }

        [Owned]
        public class Address
        {
            public string? Line1 { get; set; }
            public string? Line2 { get; set; }
            public string? Town { get; set; }
            public string? County { get; set; }
            public string? Postcode { get; set; }
            public int Value { get; set; }

            public Point? Point { get; set; }
        }

        public class Location
        {
            [Key, DatabaseGenerated(DatabaseGeneratedOption.Identity)]
            public Guid Id { get; set; }

            public string? Name { get; set; }
            public Address? Address { get; set; }
        }
    }

    #endregion

    #region 24216

    [Fact]
    public virtual async Task Subquery_take_SelectMany_with_TVF()
    {
        var contextFactory = await InitializeNonSharedTest<Context24216>();
        using var context = contextFactory.CreateDbContext();

        context.Database.ExecuteSqlRaw(
            """
create function [dbo].[GetPersonStatusAsOf] (@personId bigint, @timestamp datetime2)
returns @personStatus table
(
    Id bigint not null,
    PersonId bigint not null,
    GenderId bigint not null,
    StatusMessage nvarchar(max)
)
as
begin
    insert into @personStatus
    select [m].[Id], [m].[PersonId], [m].[PersonId], null
    from [Message] as [m]
    where [m].[PersonId] = @personId and [m].[TimeStamp] = @timestamp
    return
end
""");

        ClearLog();

        var q = from m in context.Message
                orderby m.Id
                select m;

        var q2 =
            from m in q.Take(10)
            from asof in context.GetPersonStatusAsOf(m.PersonId, m.Timestamp)
            select new { Gender = (from g in context.Gender where g.Id == asof.GenderId select g.Description).Single() };

        q2.ToList();

        AssertSql(
            """
@p='10'

SELECT (
    SELECT TOP(1) [g0].[Description]
    FROM [Gender] AS [g0]
    WHERE [g0].[Id] = [g].[GenderId]) AS [Gender]
FROM (
    SELECT TOP(@p) [m].[Id], [m].[PersonId], [m].[Timestamp]
    FROM [Message] AS [m]
    ORDER BY [m].[Id]
) AS [m0]
CROSS APPLY [dbo].[GetPersonStatusAsOf]([m0].[PersonId], [m0].[Timestamp]) AS [g]
ORDER BY [m0].[Id]
""");
    }

    protected class Gender24216
    {
        public long Id { get; set; }

        public string? Description { get; set; }
    }

    protected class Message24216
    {
        public long Id { get; set; }

        public long PersonId { get; set; }

        public DateTime Timestamp { get; set; }
    }

    protected class PersonStatus24216
    {
        public long Id { get; set; }

        public long PersonId { get; set; }

        public long GenderId { get; set; }

        public string? StatusMessage { get; set; }
    }

    // Protected so that it can be used by inheriting tests, and so that things like unused setters are not removed.
    protected class Context24216(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Gender24216> Gender { get; set; } = null!;
        public DbSet<Message24216> Message { get; set; } = null!;

        public IQueryable<PersonStatus24216> GetPersonStatusAsOf(long personId, DateTime asOf)
            => FromExpression(() => GetPersonStatusAsOf(personId, asOf));

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.HasDbFunction(
                typeof(Context24216).GetMethod(
                    nameof(GetPersonStatusAsOf),
                    [typeof(long), typeof(DateTime)])!);
        }
    }

    #endregion

    #region 27427

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Muliple_occurrences_of_FromSql_in_group_by_aggregate(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<Context27427>();
        using var context = contextFactory.CreateDbContext();
        var query = context.DemoEntities
            .FromSqlRaw("SELECT * FROM DemoEntities WHERE Id = {0}", new SqlParameter { Value = 1 })
            .Select(e => e.Id);

        var query2 = context.DemoEntities
            .Where(e => query.Contains(e.Id))
            .GroupBy(e => e.Id)
            .Select(g => new { g.Key, Aggregate = g.Count() });

        if (async)
        {
            await query2.ToListAsync();
        }
        else
        {
            query2.ToList();
        }

        AssertSql(
            """
p0='1'

SELECT [d].[Id] AS [Key], COUNT(*) AS [Aggregate]
FROM [DemoEntities] AS [d]
WHERE [d].[Id] IN (
    SELECT [m].[Id]
    FROM (
        SELECT * FROM DemoEntities WHERE Id = @p0
    ) AS [m]
)
GROUP BY [d].[Id]
""");
    }

    protected class Context27427(DbContextOptions options) : DbContext(options)
    {
        public DbSet<DemoEntity> DemoEntities { get; set; } = null!;
    }

    protected class DemoEntity
    {
        public int Id { get; set; }
    }

    #endregion

    #region 30478

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task TemporalAsOf_with_json_basic_query(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<Context30478>(seed: x => x.SeedAsync());
        using var context = contextFactory.CreateDbContext();
        var query = context.Entities.TemporalAsOf(new DateTime(2010, 1, 1));

        var result = async
            ? await query.ToListAsync()
            : query.ToList();

        Assert.Equal(2, result.Count);
        Assert.True(result.All(x => x.Reference != null));
        Assert.True(result.All(x => x.Collection.Count > 0));

        AssertSql(
            """
SELECT [e].[Id], [e].[Name], [e].[PeriodEnd], [e].[PeriodStart], [e].[Collection], [e].[Reference]
FROM [Entities] FOR SYSTEM_TIME AS OF '2010-01-01T00:00:00.0000000' AS [e]
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task TemporalAll_with_json_basic_query(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<Context30478>(seed: x => x.SeedAsync());
        using var context = contextFactory.CreateDbContext();
        var query = context.Entities.TemporalAll();

        var result = async
            ? await query.ToListAsync()
            : query.ToList();

        Assert.Equal(2, result.Count);
        Assert.True(result.All(x => x.Reference != null));
        Assert.True(result.All(x => x.Collection.Count > 0));

        AssertSql(
            """
SELECT [e].[Id], [e].[Name], [e].[PeriodEnd], [e].[PeriodStart], [e].[Collection], [e].[Reference]
FROM [Entities] FOR SYSTEM_TIME ALL AS [e]
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task TemporalAsOf_project_json_entity_reference(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<Context30478>(seed: x => x.SeedAsync());
        using var context = contextFactory.CreateDbContext();
        var query = context.Entities.TemporalAsOf(new DateTime(2010, 1, 1)).Select(x => x.Reference);

        var result = async
            ? await query.ToListAsync()
            : query.ToList();

        Assert.Equal(2, result.Count);
        Assert.True(result.All(x => x != null));

        AssertSql(
            """
SELECT [e].[Reference], [e].[Id]
FROM [Entities] FOR SYSTEM_TIME AS OF '2010-01-01T00:00:00.0000000' AS [e]
""");
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task TemporalAsOf_project_json_entity_collection(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<Context30478>(seed: x => x.SeedAsync());
        using var context = contextFactory.CreateDbContext();
        var query = context.Entities.TemporalAsOf(new DateTime(2010, 1, 1)).Select(x => x.Collection);

        var result = async
            ? await query.ToListAsync()
            : query.ToList();

        Assert.Equal(2, result.Count);
        Assert.True(result.All(x => x.Count > 0));

        AssertSql(
            """
SELECT [e].[Collection], [e].[Id]
FROM [Entities] FOR SYSTEM_TIME AS OF '2010-01-01T00:00:00.0000000' AS [e]
""");
    }

    protected class Context30478(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Entity30478> Entities { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Entity30478>().Property(x => x.Id).ValueGeneratedNever();
            modelBuilder.Entity<Entity30478>().ToTable("Entities", tb => tb.IsTemporal());
            modelBuilder.Entity<Entity30478>().OwnsOne(
                x => x.Reference, nb =>
                {
                    nb.ToJson();
                    nb.OwnsOne(x => x.Nested);
                });

            modelBuilder.Entity<Entity30478>().OwnsMany(
                x => x.Collection, nb =>
                {
                    nb.ToJson();
                    nb.OwnsOne(x => x.Nested);
                });
        }

        public async Task SeedAsync()
        {
            var e1 = new Entity30478
            {
                Id = 1,
                Name = "e1",
                Reference = new Json30478 { Name = "r1", Nested = new JsonNested30478 { Number = 1 } },
                Collection =
                [
                    new Json30478 { Name = "c11", Nested = new JsonNested30478 { Number = 11 } },

                    new Json30478 { Name = "c12", Nested = new JsonNested30478 { Number = 12 } },

                    new Json30478 { Name = "c13", Nested = new JsonNested30478 { Number = 12 } }
                ]
            };

            var e2 = new Entity30478
            {
                Id = 2,
                Name = "e2",
                Reference = new Json30478 { Name = "r2", Nested = new JsonNested30478 { Number = 2 } },
                Collection =
                [
                    new Json30478 { Name = "c21", Nested = new JsonNested30478 { Number = 21 } },

                    new Json30478 { Name = "c22", Nested = new JsonNested30478 { Number = 22 } }
                ]
            };

            AddRange(e1, e2);
            await SaveChangesAsync();

            RemoveRange(e1, e2);
            await SaveChangesAsync();

            await Database.ExecuteSqlRawAsync("ALTER TABLE [Entities] SET (SYSTEM_VERSIONING = OFF)");
            await Database.ExecuteSqlRawAsync("ALTER TABLE [Entities] DROP PERIOD FOR SYSTEM_TIME");

            await Database.ExecuteSqlRawAsync("UPDATE [EntitiesHistory] SET PeriodStart = '2000-01-01T01:00:00.0000000Z'");
            await Database.ExecuteSqlRawAsync("UPDATE [EntitiesHistory] SET PeriodEnd = '2020-07-01T07:00:00.0000000Z'");

            await Database.ExecuteSqlRawAsync("ALTER TABLE [Entities] ADD PERIOD FOR SYSTEM_TIME ([PeriodStart], [PeriodEnd])");
            await Database.ExecuteSqlRawAsync(
                "ALTER TABLE [Entities] SET (SYSTEM_VERSIONING = ON (HISTORY_TABLE = [dbo].[EntitiesHistory]))");
        }
    }

    protected class Entity30478
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public Json30478? Reference { get; set; }
        public List<Json30478> Collection { get; set; } = null!;
    }

    protected class Json30478
    {
        public string? Name { get; set; }
        public JsonNested30478? Nested { get; set; }
    }

    protected class JsonNested30478
    {
        public int Number { get; set; }
    }

    #endregion

    public override async Task First_FirstOrDefault_ix_async()
    {
        await base.First_FirstOrDefault_ix_async();

        AssertSql(
            """
SELECT TOP(1) [p].[Id], [p].[Name]
FROM [Products] AS [p]
ORDER BY [p].[Id]
""",
            //
            """
@p0='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
DELETE FROM [Products]
OUTPUT 1
WHERE [Id] = @p0;
""",
            //
            """
@p0='Product 1' (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [Products] ([Name])
OUTPUT INSERTED.[Id]
VALUES (@p0);
""",
            //
            """
SELECT TOP(1) [p].[Id], [p].[Name]
FROM [Products] AS [p]
ORDER BY [p].[Id]
""",
            //
            """
@p0='2'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
DELETE FROM [Products]
OUTPUT 1
WHERE [Id] = @p0;
""");
    }

    public override async Task Discriminator_type_is_handled_correctly()
    {
        await base.Discriminator_type_is_handled_correctly();

        AssertSql(
            """
SELECT [p].[Id], [p].[Discriminator], [p].[Name]
FROM [Products] AS [p]
WHERE [p].[Discriminator] = 1
""",
            //
            """
SELECT [p].[Id], [p].[Discriminator], [p].[Name]
FROM [Products] AS [p]
WHERE [p].[Discriminator] = 1
""");
    }

    public override async Task New_instances_in_projection_are_not_shared_across_results()
    {
        await base.New_instances_in_projection_are_not_shared_across_results();

        AssertSql(
            """
SELECT [p].[Id], [p].[BlogId], [p].[Title]
FROM [Posts] AS [p]
""");
    }

    public override async Task Enum_has_flag_applies_explicit_cast_for_constant()
    {
        await base.Enum_has_flag_applies_explicit_cast_for_constant();

        AssertSql(
            """
SELECT [e].[Id], [e].[Permission], [e].[PermissionByte], [e].[PermissionShort]
FROM [Entities] AS [e]
WHERE [e].[Permission] & CAST(17179869184 AS bigint) = CAST(17179869184 AS bigint)
""",
            //
            """
SELECT [e].[Id], [e].[Permission], [e].[PermissionByte], [e].[PermissionShort]
FROM [Entities] AS [e]
WHERE [e].[PermissionShort] & CAST(4 AS smallint) = CAST(4 AS smallint)
""");
    }

    public override async Task Enum_has_flag_does_not_apply_explicit_cast_for_non_constant()
    {
        await base.Enum_has_flag_does_not_apply_explicit_cast_for_non_constant();

        AssertSql(
            """
SELECT [e].[Id], [e].[Permission], [e].[PermissionByte], [e].[PermissionShort]
FROM [Entities] AS [e]
WHERE [e].[Permission] & [e].[Permission] = [e].[Permission]
""",
            //
            """
SELECT [e].[Id], [e].[Permission], [e].[PermissionByte], [e].[PermissionShort]
FROM [Entities] AS [e]
WHERE [e].[PermissionByte] & [e].[PermissionByte] = [e].[PermissionByte]
""");
    }

    public override async Task Variable_from_closure_is_parametrized()
    {
        await base.Variable_from_closure_is_parametrized();

        AssertSql(
            """
@id='1'

SELECT [e].[Id], [e].[Name]
FROM [Entities] AS [e]
WHERE [e].[Id] = @id
""",
            //
            """
@id='2'

SELECT [e].[Id], [e].[Name]
FROM [Entities] AS [e]
WHERE [e].[Id] = @id
""",
            //
            """
@id='1'

SELECT [e].[Id], [e].[Name]
FROM [Entities] AS [e]
WHERE [e].[Id] = @id
""",
            //
            """
@id='2'

SELECT [e].[Id], [e].[Name]
FROM [Entities] AS [e]
WHERE [e].[Id] = @id
""",
            //
            """
@id='1'

SELECT [e].[Id], [e].[Name]
FROM [Entities] AS [e]
WHERE [e].[Id] IN (
    SELECT [e0].[Id]
    FROM [Entities] AS [e0]
    WHERE [e0].[Id] = @id
)
""",
            //
            """
@id='2'

SELECT [e].[Id], [e].[Name]
FROM [Entities] AS [e]
WHERE [e].[Id] IN (
    SELECT [e0].[Id]
    FROM [Entities] AS [e0]
    WHERE [e0].[Id] = @id
)
""");
    }

    public override async Task Relational_command_cache_creates_new_entry_when_parameter_nullability_changes()
    {
        await base.Relational_command_cache_creates_new_entry_when_parameter_nullability_changes();

        AssertSql(
            """
@name='A' (Size = 4000)

SELECT [e].[Id], [e].[Name]
FROM [Entities] AS [e]
WHERE [e].[Name] = @name
""",
            //
            """
SELECT [e].[Id], [e].[Name]
FROM [Entities] AS [e]
WHERE [e].[Name] IS NULL
""");
    }

    public override async Task Query_cache_entries_are_evicted_as_necessary()
    {
        await base.Query_cache_entries_are_evicted_as_necessary();

        AssertSql();
    }

    public override async Task Explicitly_compiled_query_does_not_add_cache_entry()
    {
        await base.Explicitly_compiled_query_does_not_add_cache_entry();

        AssertSql(
            """
SELECT TOP(2) [e].[Id], [e].[Name]
FROM [Entities] AS [e]
WHERE [e].[Id] = 1
""");
    }

    public override async Task Conditional_expression_with_conditions_does_not_collapse_if_nullable_bool()
    {
        await base.Conditional_expression_with_conditions_does_not_collapse_if_nullable_bool();

        AssertSql(
            """
SELECT CASE
    WHEN [c0].[Id] IS NOT NULL THEN ~[c0].[Processed]
END AS [Processing]
FROM [Carts] AS [c]
LEFT JOIN [Configuration] AS [c0] ON [c].[ConfigurationId] = [c0].[Id]
""");
    }

    public override async Task QueryBuffer_requirement_is_computed_when_querying_base_type_while_derived_type_has_shadow_prop()
    {
        await base.QueryBuffer_requirement_is_computed_when_querying_base_type_while_derived_type_has_shadow_prop();

        AssertSql(
            """
SELECT [b].[Id], [b].[IsTwo], [b].[MoreStuffId]
FROM [Bases] AS [b]
""");
    }

    public override async Task Average_with_cast()
    {
        await base.Average_with_cast();

        AssertSql(
            """
SELECT [p].[Id], [p].[DecimalColumn], [p].[DoubleColumn], [p].[FloatColumn], [p].[IntColumn], [p].[LongColumn], [p].[NullableDecimalColumn], [p].[NullableDoubleColumn], [p].[NullableFloatColumn], [p].[NullableIntColumn], [p].[NullableLongColumn], [p].[Price]
FROM [Prices] AS [p]
""",
            //
            """
SELECT AVG([p].[Price])
FROM [Prices] AS [p]
""",
            //
            """
SELECT AVG(CAST([p].[IntColumn] AS float))
FROM [Prices] AS [p]
""",
            //
            """
SELECT AVG(CAST([p].[NullableIntColumn] AS float))
FROM [Prices] AS [p]
""",
            //
            """
SELECT AVG(CAST([p].[LongColumn] AS float))
FROM [Prices] AS [p]
""",
            //
            """
SELECT AVG(CAST([p].[NullableLongColumn] AS float))
FROM [Prices] AS [p]
""",
            //
            """
SELECT CAST(AVG([p].[FloatColumn]) AS real)
FROM [Prices] AS [p]
""",
            //
            """
SELECT CAST(AVG([p].[NullableFloatColumn]) AS real)
FROM [Prices] AS [p]
""",
            //
            """
SELECT AVG([p].[DoubleColumn])
FROM [Prices] AS [p]
""",
            //
            """
SELECT AVG([p].[NullableDoubleColumn])
FROM [Prices] AS [p]
""",
            //
            """
SELECT AVG([p].[DecimalColumn])
FROM [Prices] AS [p]
""",
            //
            """
SELECT AVG([p].[NullableDecimalColumn])
FROM [Prices] AS [p]
""");
    }

    public override async Task Parameterless_ctor_on_inner_DTO_gets_called_for_every_row()
    {
        await base.Parameterless_ctor_on_inner_DTO_gets_called_for_every_row();

        AssertSql(
            """
SELECT [e].[Id], [e].[Name]
FROM [Entities] AS [e]
""");
    }

    public override async Task Union_and_insert_works_correctly_together()
    {
        await base.Union_and_insert_works_correctly_together();

        AssertSql(
            """
@id1='1'
@id2='2'

SELECT [t].[Id]
FROM [Tables1] AS [t]
WHERE [t].[Id] = @id1
UNION
SELECT [t0].[Id]
FROM [Tables2] AS [t0]
WHERE [t0].[Id] = @id2
""",
            //
            """
SET NOCOUNT ON;
INSERT INTO [Tables1]
OUTPUT INSERTED.[Id]
DEFAULT VALUES;
INSERT INTO [Tables1]
OUTPUT INSERTED.[Id]
DEFAULT VALUES;
INSERT INTO [Tables2]
OUTPUT INSERTED.[Id]
DEFAULT VALUES;
INSERT INTO [Tables2]
OUTPUT INSERTED.[Id]
DEFAULT VALUES;
""");
    }

    public override async Task Repeated_parameters_in_generated_query_sql()
    {
        await base.Repeated_parameters_in_generated_query_sql();

        AssertSql(
            """
@k='1'

SELECT TOP(1) [a].[Id], [a].[Name]
FROM [Autos] AS [a]
WHERE [a].[Id] = @k
""",
            //
            """
@p='2'

SELECT TOP(1) [a].[Id], [a].[Name]
FROM [Autos] AS [a]
WHERE [a].[Id] = @p
""",
            //
            """
@entity_equality_a_Id='1' (Nullable = true)
@entity_equality_b_Id='2' (Nullable = true)

SELECT [e].[Id], [e].[AnotherAutoId], [e].[AutoId]
FROM [EqualAutos] AS [e]
LEFT JOIN [Autos] AS [a] ON [e].[AutoId] = [a].[Id]
LEFT JOIN [Autos] AS [a0] ON [e].[AnotherAutoId] = [a0].[Id]
WHERE ([a].[Id] = @entity_equality_a_Id AND [a0].[Id] = @entity_equality_b_Id) OR ([a].[Id] = @entity_equality_b_Id AND [a0].[Id] = @entity_equality_a_Id)
""");
    }

    public override async Task Operators_combine_nullability_of_entity_shapers()
    {
        await base.Operators_combine_nullability_of_entity_shapers();

        AssertSql(
            """
SELECT [a].[Id], [a].[a], [a].[a1], [a].[forkey], [b].[Id] AS [Id0], [b].[b], [b].[b1], [b].[forkey] AS [forkey0]
FROM [As] AS [a]
LEFT JOIN [Bs] AS [b] ON [a].[forkey] = [b].[forkey]
UNION ALL
SELECT [a0].[Id], [a0].[a], [a0].[a1], [a0].[forkey], [b0].[Id] AS [Id0], [b0].[b], [b0].[b1], [b0].[forkey] AS [forkey0]
FROM [Bs] AS [b0]
LEFT JOIN [As] AS [a0] ON [b0].[forkey] = [a0].[forkey]
WHERE [a0].[Id] IS NULL
""",
            //
            """
SELECT [a].[Id], [a].[a], [a].[a1], [a].[forkey], [b].[Id] AS [Id0], [b].[b], [b].[b1], [b].[forkey] AS [forkey0]
FROM [As] AS [a]
LEFT JOIN [Bs] AS [b] ON [a].[forkey] = [b].[forkey]
UNION
SELECT [a0].[Id], [a0].[a], [a0].[a1], [a0].[forkey], [b0].[Id] AS [Id0], [b0].[b], [b0].[b1], [b0].[forkey] AS [forkey0]
FROM [Bs] AS [b0]
LEFT JOIN [As] AS [a0] ON [b0].[forkey] = [a0].[forkey]
WHERE [a0].[Id] IS NULL
""",
            //
            """
SELECT [a].[Id], [a].[a], [a].[a1], [a].[forkey], [b].[Id] AS [Id0], [b].[b], [b].[b1], [b].[forkey] AS [forkey0]
FROM [As] AS [a]
LEFT JOIN [Bs] AS [b] ON [a].[forkey] = [b].[forkey]
EXCEPT
SELECT [a0].[Id], [a0].[a], [a0].[a1], [a0].[forkey], [b0].[Id] AS [Id0], [b0].[b], [b0].[b1], [b0].[forkey] AS [forkey0]
FROM [Bs] AS [b0]
LEFT JOIN [As] AS [a0] ON [b0].[forkey] = [a0].[forkey]
""",
            //
            """
SELECT [a].[Id], [a].[a], [a].[a1], [a].[forkey], [b].[Id] AS [Id0], [b].[b], [b].[b1], [b].[forkey] AS [forkey0]
FROM [As] AS [a]
LEFT JOIN [Bs] AS [b] ON [a].[forkey] = [b].[forkey]
INTERSECT
SELECT [a0].[Id], [a0].[a], [a0].[a1], [a0].[forkey], [b0].[Id] AS [Id0], [b0].[b], [b0].[b1], [b0].[forkey] AS [forkey0]
FROM [Bs] AS [b0]
LEFT JOIN [As] AS [a0] ON [b0].[forkey] = [a0].[forkey]
""");
    }

    public override async Task Shadow_property_with_inheritance()
    {
        await base.Shadow_property_with_inheritance();

        AssertSql(
            """
SELECT [c].[Id], [c].[Discriminator], [c].[IsPrimary], [c].[UserName], [c].[EmployerId], [c].[ServiceOperatorId]
FROM [Contacts] AS [c]
""",
            //
            """
SELECT [c].[Id], [c].[Discriminator], [c].[IsPrimary], [c].[UserName], [c].[ServiceOperatorId], [s].[Id]
FROM [Contacts] AS [c]
INNER JOIN [ServiceOperators] AS [s] ON [c].[ServiceOperatorId] = [s].[Id]
WHERE [c].[Discriminator] = N'ServiceOperatorContact'
""",
            //
            """
SELECT [c].[Id], [c].[Discriminator], [c].[IsPrimary], [c].[UserName], [c].[ServiceOperatorId]
FROM [Contacts] AS [c]
WHERE [c].[Discriminator] = N'ServiceOperatorContact'
""");
    }

    public override async Task Inlined_dbcontext_is_not_leaking()
    {
        await base.Inlined_dbcontext_is_not_leaking();

        AssertSql(
            """
SELECT [b].[Id]
FROM [Blogs] AS [b]
""");
    }

    public override async Task GroupJoin_Anonymous_projection_GroupBy_Aggregate_join_elimination()
    {
        await base.GroupJoin_Anonymous_projection_GroupBy_Aggregate_join_elimination();

        AssertSql(
            """
SELECT [t1].[AnotherEntity11818_Name] AS [Key], COUNT(*) + 5 AS [cnt]
FROM [Table] AS [t]
LEFT JOIN (
    SELECT [t0].[Id], [t0].[Exists], [t0].[AnotherEntity11818_Name]
    FROM [Table] AS [t0]
    WHERE [t0].[Exists] IS NOT NULL
) AS [t1] ON [t].[Id] = CASE
    WHEN [t1].[Exists] IS NOT NULL THEN [t1].[Id]
END
GROUP BY [t1].[AnotherEntity11818_Name]
""",
            //
            """
SELECT [t1].[AnotherEntity11818_Name] AS [MyKey], COUNT(*) + 5 AS [cnt]
FROM [Table] AS [t]
LEFT JOIN (
    SELECT [t0].[Id], [t0].[Exists], [t0].[AnotherEntity11818_Name]
    FROM [Table] AS [t0]
    WHERE [t0].[Exists] IS NOT NULL
) AS [t1] ON [t].[Id] = CASE
    WHEN [t1].[Exists] IS NOT NULL THEN [t1].[Id]
END
LEFT JOIN (
    SELECT [t2].[Id], [t2].[MaumarEntity11818_Exists], [t2].[MaumarEntity11818_Name]
    FROM [Table] AS [t2]
    WHERE [t2].[MaumarEntity11818_Exists] IS NOT NULL
) AS [t3] ON [t].[Id] = CASE
    WHEN [t3].[MaumarEntity11818_Exists] IS NOT NULL THEN [t3].[Id]
END
GROUP BY [t1].[AnotherEntity11818_Name], [t3].[MaumarEntity11818_Name]
""",
            //
            """
SELECT TOP(1) [t1].[AnotherEntity11818_Name] AS [MyKey], [t3].[MaumarEntity11818_Name] AS [cnt]
FROM [Table] AS [t]
LEFT JOIN (
    SELECT [t0].[Id], [t0].[Exists], [t0].[AnotherEntity11818_Name]
    FROM [Table] AS [t0]
    WHERE [t0].[Exists] IS NOT NULL
) AS [t1] ON [t].[Id] = CASE
    WHEN [t1].[Exists] IS NOT NULL THEN [t1].[Id]
END
LEFT JOIN (
    SELECT [t2].[Id], [t2].[MaumarEntity11818_Exists], [t2].[MaumarEntity11818_Name]
    FROM [Table] AS [t2]
    WHERE [t2].[MaumarEntity11818_Exists] IS NOT NULL
) AS [t3] ON [t].[Id] = CASE
    WHEN [t3].[MaumarEntity11818_Exists] IS NOT NULL THEN [t3].[Id]
END
GROUP BY [t1].[AnotherEntity11818_Name], [t3].[MaumarEntity11818_Name]
""");
    }

    public override async Task LeftJoin_with_missing_key_values_on_both_sides(bool async)
    {
        await base.LeftJoin_with_missing_key_values_on_both_sides(async);

        AssertSql(
            """
SELECT [c].[CustomerID], [c].[CustomerName], CASE
    WHEN [p].[PostcodeID] IS NULL THEN ''
    ELSE [p].[TownName]
END AS [TownName], CASE
    WHEN [p].[PostcodeID] IS NULL THEN ''
    ELSE [p].[PostcodeValue]
END AS [PostcodeValue]
FROM [Customers] AS [c]
LEFT JOIN [Postcodes] AS [p] ON [c].[PostcodeID] = [p].[PostcodeID]
""");
    }

    public override async Task Comparing_enum_casted_to_byte_with_int_parameter(bool async)
    {
        await base.Comparing_enum_casted_to_byte_with_int_parameter(async);

        AssertSql(
            """
@bitterTaste='1'

SELECT [i].[IceCreamId], [i].[Name], [i].[Taste]
FROM [IceCreams] AS [i]
WHERE [i].[Taste] = @bitterTaste
""");
    }

    public override async Task Comparing_enum_casted_to_byte_with_int_constant(bool async)
    {
        await base.Comparing_enum_casted_to_byte_with_int_constant(async);

        AssertSql(
            """
SELECT [i].[IceCreamId], [i].[Name], [i].[Taste]
FROM [IceCreams] AS [i]
WHERE [i].[Taste] = 1
""");
    }

    public override async Task Comparing_byte_column_to_enum_in_vb_creating_double_cast(bool async)
    {
        await base.Comparing_byte_column_to_enum_in_vb_creating_double_cast(async);

        AssertSql(
            """
SELECT [f].[Id], [f].[Taste]
FROM [Foods] AS [f]
WHERE [f].[Taste] = CAST(1 AS tinyint)
""");
    }

    public override async Task Null_check_removal_in_ternary_maintain_appropriate_cast(bool async)
    {
        await base.Null_check_removal_in_ternary_maintain_appropriate_cast(async);

        AssertSql(
            """
SELECT [f].[Taste] AS [Bar]
FROM [Foods] AS [f]
""");
    }

    public override async Task SaveChangesAsync_accepts_changes_with_ConfigureAwait_true()
    {
        await base.SaveChangesAsync_accepts_changes_with_ConfigureAwait_true();

        AssertSql(
            """
SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [ObservableThings]
OUTPUT INSERTED.[Id]
DEFAULT VALUES;
""");
    }

    public override async Task Bool_discriminator_column_works(bool async)
    {
        await base.Bool_discriminator_column_works(async);

        AssertSql(
            """
SELECT [a].[Id], [a].[BlogId], [b].[Id], [b].[IsPhotoBlog], [b].[Title], [b].[NumberOfPhotos]
FROM [Authors] AS [a]
LEFT JOIN [Blog] AS [b] ON [a].[BlogId] = [b].[Id]
""");
    }

    public override async Task Multiple_different_entity_type_from_different_namespaces(bool async)
    {
        await base.Multiple_different_entity_type_from_different_namespaces(async);

        AssertSql(
            """
SELECT cast(null as int) AS MyValue
""");
    }

    public override async Task Unwrap_convert_node_over_projection_when_translating_contains_over_subquery(bool async)
    {
        await base.Unwrap_convert_node_over_projection_when_translating_contains_over_subquery(async);

        AssertSql(
            """
@currentUserId='1'

SELECT CASE
    WHEN [u].[Id] IN (
        SELECT [u0].[Id]
        FROM [Memberships] AS [m]
        INNER JOIN [Users] AS [u0] ON [m].[UserId] = [u0].[Id]
        WHERE [m].[GroupId] IN (
            SELECT [m0].[GroupId]
            FROM [Memberships] AS [m0]
            WHERE [m0].[UserId] = @currentUserId
        )
    ) THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END AS [HasAccess]
FROM [Users] AS [u]
""");
    }

    public override async Task Unwrap_convert_node_over_projection_when_translating_contains_over_subquery_2(bool async)
    {
        await base.Unwrap_convert_node_over_projection_when_translating_contains_over_subquery_2(async);

        AssertSql(
            """
@currentUserId='1'

SELECT CASE
    WHEN [u].[Id] IN (
        SELECT [u0].[Id]
        FROM [Memberships] AS [m]
        INNER JOIN [Groups] AS [g] ON [m].[GroupId] = [g].[Id]
        INNER JOIN [Users] AS [u0] ON [m].[UserId] = [u0].[Id]
        WHERE [g].[Id] IN (
            SELECT [g0].[Id]
            FROM [Memberships] AS [m0]
            INNER JOIN [Groups] AS [g0] ON [m0].[GroupId] = [g0].[Id]
            WHERE [m0].[UserId] = @currentUserId
        )
    ) THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END AS [HasAccess]
FROM [Users] AS [u]
""");
    }

    public override async Task Unwrap_convert_node_over_projection_when_translating_contains_over_subquery_3(bool async)
    {
        await base.Unwrap_convert_node_over_projection_when_translating_contains_over_subquery_3(async);

        AssertSql(
            """
@currentUserId='1'

SELECT CASE
    WHEN EXISTS (
        SELECT 1
        FROM [Memberships] AS [m]
        INNER JOIN [Users] AS [u0] ON [m].[UserId] = [u0].[Id]
        WHERE [m].[GroupId] IN (
            SELECT [m0].[GroupId]
            FROM [Memberships] AS [m0]
            WHERE [m0].[UserId] = @currentUserId
        ) AND [u0].[Id] = [u].[Id]) THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END AS [HasAccess]
FROM [Users] AS [u]
""");
    }

    public override async Task GroupBy_aggregate_on_right_side_of_join(bool async)
    {
        await base.GroupBy_aggregate_on_right_side_of_join(async);

        AssertSql(
            """
@orderId='123456'

SELECT [o].[Id], [o].[CancellationDate], [o].[OrderId], [o].[ShippingDate]
FROM [OrderItems] AS [o]
INNER JOIN (
    SELECT [o0].[OrderId] AS [Key]
    FROM [OrderItems] AS [o0]
    WHERE [o0].[OrderId] = @orderId
    GROUP BY [o0].[OrderId]
) AS [o1] ON [o].[OrderId] = [o1].[Key]
WHERE [o].[OrderId] = @orderId
ORDER BY [o].[OrderId]
""");
    }

    public override async Task Enum_with_value_converter_matching_take_value(bool async)
    {
        await base.Enum_with_value_converter_matching_take_value(async);

        AssertSql(
            """
@orderItemType='MyType1' (Nullable = false) (Size = 4000)
@p='1'

SELECT [o1].[Id], ISNULL((
    SELECT TOP(1) [o3].[Price]
    FROM [OrderItems] AS [o3]
    WHERE [o1].[Id] = [o3].[OrderId] AND [o3].[Type] = @orderItemType), 0.0E0) AS [SpecialSum]
FROM (
    SELECT TOP(@p) [o].[Id]
    FROM [Orders] AS [o]
    WHERE EXISTS (
        SELECT 1
        FROM [OrderItems] AS [o0]
        WHERE [o].[Id] = [o0].[OrderId])
    ORDER BY [o].[Id]
) AS [o2]
INNER JOIN [Orders] AS [o1] ON [o2].[Id] = [o1].[Id]
ORDER BY [o2].[Id]
""");
    }

    public override async Task GroupBy_Aggregate_over_navigations_repeated(bool async)
    {
        await base.GroupBy_Aggregate_over_navigations_repeated(async);

        AssertSql(
            """
SELECT MIN([o].[HourlyRate]) AS [HourlyRate], MIN([c].[Id]) AS [CustomerId], MIN([c].[Name]) AS [CustomerName]
FROM [TimeSheets] AS [t]
LEFT JOIN [Order] AS [o] ON [t].[OrderId] = [o].[Id]
INNER JOIN [Project] AS [p] ON [t].[ProjectId] = [p].[Id]
INNER JOIN [Customers] AS [c] ON [p].[CustomerId] = [c].[Id]
WHERE [t].[OrderId] IS NOT NULL
GROUP BY [t].[OrderId]
""");
    }

    public override async Task Aggregate_over_subquery_in_group_by_projection(bool async)
    {
        await base.Aggregate_over_subquery_in_group_by_projection(async);

        AssertSql(
            """
SELECT [o].[CustomerId], (
    SELECT MIN([o0].[HourlyRate])
    FROM [Order] AS [o0]
    WHERE [o0].[CustomerId] = [o].[CustomerId]) AS [CustomerMinHourlyRate], MIN([o].[HourlyRate]) AS [HourlyRate], COUNT(*) AS [Count]
FROM [Order] AS [o]
WHERE [o].[Number] <> N'A1' OR [o].[Number] IS NULL
GROUP BY [o].[CustomerId], [o].[Number]
""");
    }

    public override async Task Aggregate_over_subquery_in_group_by_projection_2(bool async)
    {
        await base.Aggregate_over_subquery_in_group_by_projection_2(async);

        AssertSql(
            """
SELECT [t].[Value] AS [A], (
    SELECT MAX([t0].[Id])
    FROM [Tables] AS [t0]
    WHERE [t0].[Value] = MAX([t].[Id]) * 6 OR ([t0].[Value] IS NULL AND MAX([t].[Id]) IS NULL)) AS [B]
FROM [Tables] AS [t]
GROUP BY [t].[Value]
""");
    }

    public override async Task Group_by_aggregate_in_subquery_projection_after_group_by(bool async)
    {
        await base.Group_by_aggregate_in_subquery_projection_after_group_by(async);

        AssertSql(
            """
SELECT [t].[Value] AS [A], ISNULL(SUM([t].[Id]), 0) AS [B], ISNULL((
    SELECT TOP(1) ISNULL(SUM([t].[Id]), 0) + ISNULL(SUM([t0].[Id]), 0)
    FROM [Tables] AS [t0]
    GROUP BY [t0].[Value]
    ORDER BY (SELECT 1)), 0) AS [C]
FROM [Tables] AS [t]
GROUP BY [t].[Value]
""");
    }

    public override async Task Subquery_first_member_compared_to_null(bool async)
    {
        await base.Subquery_first_member_compared_to_null(async);

        AssertSql(
            """
SELECT (
    SELECT TOP(1) [c1].[SomeOtherNullableDateTime]
    FROM [Child] AS [c1]
    WHERE [p].[Id] = [c1].[ParentId] AND [c1].[SomeNullableDateTime] IS NULL
    ORDER BY [c1].[SomeInteger])
FROM [Parents] AS [p]
WHERE EXISTS (
    SELECT 1
    FROM [Child] AS [c]
    WHERE [p].[Id] = [c].[ParentId] AND [c].[SomeNullableDateTime] IS NULL) AND (
    SELECT TOP(1) [c0].[SomeOtherNullableDateTime]
    FROM [Child] AS [c0]
    WHERE [p].[Id] = [c0].[ParentId] AND [c0].[SomeNullableDateTime] IS NULL
    ORDER BY [c0].[SomeInteger]) IS NOT NULL
""");
    }

    public override async Task SelectMany_where_Select(bool async)
    {
        await base.SelectMany_where_Select(async);

        AssertSql(
            """
SELECT [c1].[SomeNullableDateTime]
FROM [Parents] AS [p]
INNER JOIN (
    SELECT [c0].[ParentId], [c0].[SomeNullableDateTime], [c0].[SomeOtherNullableDateTime]
    FROM (
        SELECT [c].[ParentId], [c].[SomeNullableDateTime], [c].[SomeOtherNullableDateTime], ROW_NUMBER() OVER(PARTITION BY [c].[ParentId] ORDER BY [c].[SomeInteger]) AS [row]
        FROM [Child] AS [c]
        WHERE [c].[SomeNullableDateTime] IS NULL
    ) AS [c0]
    WHERE [c0].[row] <= 1
) AS [c1] ON [p].[Id] = [c1].[ParentId]
WHERE [c1].[SomeOtherNullableDateTime] IS NOT NULL
""");
    }

    public override async Task Flattened_GroupJoin_on_interface_generic(bool async)
    {
        await base.Flattened_GroupJoin_on_interface_generic(async);

        AssertSql(
            """
SELECT [c].[Id], [c].[ParentId], [c].[SomeInteger], [c].[SomeNullableDateTime], [c].[SomeOtherNullableDateTime]
FROM [Parents] AS [p]
LEFT JOIN [Child] AS [c] ON [p].[Id] = [c].[Id]
""");
    }

    public override async Task StoreType_for_UDF_used(bool async)
    {
        await base.StoreType_for_UDF_used(async);

        AssertSql(
            """
@date='2012-12-12T00:00:00.0000000' (DbType = DateTime)

SELECT [m].[Id], [m].[SomeDate]
FROM [MyEntities] AS [m]
WHERE [m].[SomeDate] = @date
""",
            //
            """
@date='2012-12-12T00:00:00.0000000' (DbType = DateTime)

SELECT [m].[Id], [m].[SomeDate]
FROM [MyEntities] AS [m]
WHERE [dbo].[ModifyDate]([m].[SomeDate]) = @date
""");
    }

    public override async Task Pushdown_does_not_add_grouping_key_to_projection_when_distinct_is_applied(bool async)
    {
        await base.Pushdown_does_not_add_grouping_key_to_projection_when_distinct_is_applied(async);

        AssertSql(
            """
@p='123456'

SELECT TOP(@p) [t].[JSON]
FROM [TableDatas] AS [t]
INNER JOIN (
    SELECT DISTINCT [i].[Parcel]
    FROM [IndexDatas] AS [i]
    WHERE [i].[Parcel] = N'some condition'
    GROUP BY [i].[Parcel], [i].[RowId]
    HAVING COUNT(*) = 1
) AS [i0] ON [t].[ParcelNumber] = [i0].[Parcel]
WHERE [t].[TableId] = 123
ORDER BY [t].[ParcelNumber]
""");
    }

    public override async Task Filter_on_nested_DTO_with_interface_gets_simplified_correctly(bool async)
    {
        await base.Filter_on_nested_DTO_with_interface_gets_simplified_correctly(async);

        AssertSql(
            """
SELECT [c].[Id], [c].[CompanyId], CASE
    WHEN [c0].[Id] IS NOT NULL THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END, [c0].[Id], [c0].[CompanyName], [c0].[CountryId], [c1].[Id], [c1].[CountryName]
FROM [Customers] AS [c]
LEFT JOIN [Companies] AS [c0] ON [c].[CompanyId] = [c0].[Id]
LEFT JOIN [Countries] AS [c1] ON [c0].[CountryId] = [c1].[Id]
WHERE CASE
    WHEN [c0].[Id] IS NOT NULL THEN [c1].[CountryName]
END = N'COUNTRY'
""");
    }

    public override async Task Check_inlined_constants_redacting(bool async, bool enableSensitiveDataLogging)
    {
        await base.Check_inlined_constants_redacting(async, enableSensitiveDataLogging);

        if (!enableSensitiveDataLogging)
        {
            AssertSql(
                """
SELECT [t].[Id], [t].[Name]
FROM [TestEntities] AS [t]
WHERE [t].[Id] IN (?, ?, ?)
""",
                //
                """
SELECT [t].[Id], [t].[Name]
FROM [TestEntities] AS [t]
WHERE EXISTS (
    SELECT 1
    FROM (VALUES (CAST(? AS int)), (?), (?)) AS [i]([Value])
    WHERE [i].[Value] = [t].[Id])
""",
                //
                """
SELECT [t].[Id], [t].[Name]
FROM [TestEntities] AS [t]
WHERE ? = [t].[Id]
""");
        }
        else
        {
            AssertSql(
                """
SELECT [t].[Id], [t].[Name]
FROM [TestEntities] AS [t]
WHERE [t].[Id] IN (1, 2, 3)
""",
                //
                """
SELECT [t].[Id], [t].[Name]
FROM [TestEntities] AS [t]
WHERE EXISTS (
    SELECT 1
    FROM (VALUES (CAST(1 AS int)), (2), (3)) AS [i]([Value])
    WHERE [i].[Value] = [t].[Id])
""",
                //
                """
SELECT [t].[Id], [t].[Name]
FROM [TestEntities] AS [t]
WHERE 1 = [t].[Id]
""");
        }
    }

    #region 37327

    [Fact]
    public virtual async Task SqlFragment_within_GroupBy_subquery_pushdown()
    {
        var contextFactory = await InitializeNonSharedTest<Context37327>();

        using var context = contextFactory.CreateDbContext();

        _ = await context.WorkUnits
            .GroupBy(w => 1)
            .Select(g => g
                .Where(wCurrent =>
                    EF.Functions.DateDiffSecond(wCurrent.StartedAt, wCurrent.CompletedAt)
                    > EF.Functions.StandardDeviationSample(g.Select(w => EF.Functions.DateDiffSecond(w.StartedAt, w.CompletedAt))))
                .ToList())
            .ToListAsync();
    }

    protected class Context37327(DbContextOptions options) : DbContext(options)
    {
        public DbSet<WorkUnit> WorkUnits { get; set; } = null!;

        public class WorkUnit
        {
            public int Id { get; set; }
            public DateTime StartedAt { get; set; }
            public DateTime CompletedAt { get; set; }
        }
    }

    #endregion

    public override async Task Coalesce_in_conditional_with_value_conversion(bool async)
    {
        await base.Coalesce_in_conditional_with_value_conversion(async);

        AssertSql(
            """
SELECT [d].[Id], CASE
    WHEN COALESCE([d].[Foo], CAST(99 AS smallint)) = CAST(10 AS smallint) THEN N'A'
    ELSE N'B'
END AS [Foo]
FROM [Data] AS [d]
ORDER BY [d].[Id]
""");
    }

    public override async Task String_conversion_on_string_converted_enum_projection(bool async)
    {
        await base.String_conversion_on_string_converted_enum_projection(async);

        AssertSql(
            """
SELECT [u].[Role]
FROM [Users] AS [u]
ORDER BY [u].[Id]
""",
            //
            """
SELECT [u].[NullableRole]
FROM [Users] AS [u]
WHERE [u].[NullableRole] IS NOT NULL
ORDER BY [u].[Id]
""",
            //
            """
SELECT CONVERT(nvarchar(max), [u].[Role])
FROM [Users] AS [u]
ORDER BY [u].[Id]
""",
            //
            """
SELECT [u].[Role]
FROM [Users] AS [u]
ORDER BY [u].[Id]
""",
            //
            """
SELECT [u].[Role]
FROM [Users] AS [u]
WHERE [u].[Role] = N'Admin'
ORDER BY [u].[Id]
""",
            //
            """
SELECT [u].[Role]
FROM [Users] AS [u]
WHERE [u].[Role] LIKE N'%Adm%'
ORDER BY [u].[Id]
""");
    }

    #region 33733

    [Fact]
    public virtual async Task Concat_on_bounded_string_converted_enum_does_not_truncate()
    {
        var contextFactory = await InitializeNonSharedTest<Context33733>(
            seed: async context =>
            {
                context.Users.Add(new Context33733.User { Role = Context33733.Role.Admin });
                await context.SaveChangesAsync();
            });
        using var context = contextFactory.CreateDbContext();
        ClearLog();

        // The bounded nvarchar(20) input must be widened to nvarchar(max), otherwise the concatenation is truncated to 4,000 characters.
        var suffix = new string('x', 3998);
        var result = await context.Users.Select(u => u.Role.ToString() + suffix).SingleAsync();

        Assert.Equal(4003, result.Length);
        Assert.Contains("CAST([u].[Role] AS nvarchar(max))", TestSqlLoggerFactory.SqlStatements.Single());
    }

    [Fact]
    public virtual async Task String_join_on_bounded_string_converted_enum()
    {
        var contextFactory = await InitializeNonSharedTest<Context33733>(
            seed: async context =>
            {
                context.Users.AddRange(Enumerable.Range(0, 1000).Select(_ => new Context33733.User { Role = Context33733.Role.Admin }));
                await context.SaveChangesAsync();
            });
        using var context = contextFactory.CreateDbContext();
        ClearLog();

        // STRING_AGG over a bounded nvarchar(20) input fails with error 9829 once the result exceeds 8,000 bytes.
        var result = await context.Users
            .GroupBy(u => u.Group)
            .Select(g => string.Join("|", g.Select(u => u.Role.ToString())))
            .SingleAsync();

        Assert.Equal(1000 * 5 + 999, result.Length);
        Assert.Contains("STRING_AGG(CAST([u].[Role] AS nvarchar(max)), N'|')", TestSqlLoggerFactory.SqlStatements.Single());
    }

    [Theory]
    [InlineData(nameof(Context33733.User.Role), 5000)]
    [InlineData(nameof(Context33733.User.NCharRole), 5015)] // nchar(20) is padded with spaces, which survives the widening CAST
    [InlineData(nameof(Context33733.User.UppercaseRole), 5000)]
    public virtual async Task Replace_on_bounded_string_converted_enum_with_long_replacement(string propertyName, int expectedLength)
    {
        var contextFactory = await InitializeNonSharedTest<Context33733>(
            seed: async context =>
            {
                context.Users.Add(
                    new Context33733.User
                    {
                        Role = Context33733.Role.Admin,
                        NCharRole = Context33733.Role.Admin,
                        UppercaseRole = Context33733.Role.Admin
                    });
                await context.SaveChangesAsync();
            });
        using var context = contextFactory.CreateDbContext();
        ClearLog();

        // The result exceeds 4,000 characters, which a bounded nvarchar/nchar REPLACE would silently truncate.
        var replacement = new string('x', 5000);
        var result = propertyName switch
        {
            nameof(Context33733.User.Role)
                => await context.Users.Select(u => u.Role.ToString().Replace("Admin", replacement)).SingleAsync(),
            nameof(Context33733.User.NCharRole)
                => await context.Users.Select(u => u.NCharRole.ToString().Replace("Admin", replacement)).SingleAsync(),
            _ => await context.Users.Select(u => u.UppercaseRole.ToString().Replace("Admin", replacement)).SingleAsync()
        };

        Assert.Equal(expectedLength, result.Length);
        Assert.Contains($"REPLACE(CAST([u].[{propertyName}] AS nvarchar(max))", TestSqlLoggerFactory.SqlStatements.Single());
    }

    protected class Context33733(DbContextOptions options) : DbContext(options)
    {
        public DbSet<User> Users { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<User>(b =>
            {
                b.Property(u => u.Role).HasConversion<string>().HasColumnType("nvarchar(20)");
                b.Property(u => u.NCharRole).HasConversion<string>().HasColumnType("nchar(20)");
                b.Property(u => u.UppercaseRole).HasConversion<string>().HasColumnType("NVARCHAR(20)");
            });
        }

        public class User
        {
            public int Id { get; set; }
            public int Group { get; set; }
            public Role Role { get; set; }
            public Role NCharRole { get; set; }
            public Role UppercaseRole { get; set; }
        }

        public enum Role
        {
            User,
            Admin
        }
    }

    #endregion

    public override async Task Project_json_complex_collection_inside_collection_with_identity_resolution(bool async)
    {
        await base.Project_json_complex_collection_inside_collection_with_identity_resolution(async);

        AssertSql(
            """
SELECT [p0].[Id], CASE
    WHEN JSON_VALUE([c].[Content], '$.Label') IS NULL THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END, JSON_VALUE([c].[Content], '$.Label'), JSON_QUERY([c].[Content], '$.Addresses'), [c].[Id]
FROM (
    SELECT TOP(2) [p].[Id]
    FROM [Parents] AS [p]
) AS [p0]
LEFT JOIN [Child] AS [c] ON [p0].[Id] = [c].[ParentId]
ORDER BY [p0].[Id]
""");
    }

    public override async Task Like_on_value_converted_string_column_does_not_produce_cast(bool async)
    {
        await base.Like_on_value_converted_string_column_does_not_produce_cast(async);

        AssertSql(
            """
SELECT [u].[Id], [u].[Name]
FROM [Users] AS [u]
WHERE [u].[Name] LIKE N'Name%'
""");
    }

    public override async Task Entity_equality_with_Contains_and_Parameter(bool async)
    {
        await base.Entity_equality_with_Contains_and_Parameter(async);

        AssertSql(
            """
@entity_equality_details_Id1='1'
@entity_equality_details_Id2='2'

SELECT [b].[Id], [b].[DetailsId], [b].[Name]
FROM [Blogs] AS [b]
LEFT JOIN [BlogDetails] AS [b0] ON [b].[DetailsId] = [b0].[Id]
WHERE [b0].[Id] IN (@entity_equality_details_Id1, @entity_equality_details_Id2)
""");
    }

    #region 32735

    public override async Task Contains_does_not_match_string_values_that_do_not_fit(ParameterTranslationMode mode)
    {
        await base.Contains_does_not_match_string_values_that_do_not_fit(mode);

        if (mode == ParameterTranslationMode.Parameter)
        {
            AssertSql(
                """
@codes='["INVALID","AB"]' (Size = 4000)

SELECT [s].[Id], [s].[Code], [s].[Value]
FROM [SampleItems] AS [s]
WHERE [s].[Code] IN (
    SELECT [c].[value]
    FROM OPENJSON(@codes) WITH ([value] nvarchar(max) '$') AS [c]
)
""");
        }
    }

    public override async Task Contains_does_not_match_filtered_string_values_that_do_not_fit(bool async)
    {
        await base.Contains_does_not_match_filtered_string_values_that_do_not_fit(async);

        AssertSql(
            """
@codes='["INVALID","AB"]' (Size = 4000)

SELECT [s].[Id], [s].[Code], [s].[Value]
FROM [SampleItems] AS [s]
WHERE [s].[Code] IN (
    SELECT [c].[value]
    FROM OPENJSON(@codes) WITH ([value] nvarchar(max) '$') AS [c]
    WHERE [c].[value] = [s].[Code]
)
""");
    }

    [Fact]
    public async Task Contains_does_not_match_string_values_that_exceed_the_maximum_column_size()
    {
        var contextFactory = await InitializeNonSharedTest<Context32735Strings>(
            onConfiguring: o => SetParameterizedCollectionMode(o, ParameterTranslationMode.Parameter),
            seed: c => c.SeedAsync());
        using var context = contextFactory.CreateDbContext();

        var unicodeCodes = new[] { new string('a', 4001) };
        var unicodeItems = await context.SampleItems.Where(x => unicodeCodes.Contains(x.UnicodeCode)).ToListAsync();
        Assert.Empty(unicodeItems);

        var ansiCodes = new[] { new string('b', 8001) };
        var ansiItems = await context.SampleItems.Where(x => ansiCodes.Contains(x.AnsiCode)).ToListAsync();
        Assert.Empty(ansiItems);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task Parameter_collection_IndexOf_projection_preserves_int_result(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<Context32735>(
            onConfiguring: o => SetParameterizedCollectionMode(o, ParameterTranslationMode.Parameter),
            seed: c => c.SeedAsync());
        using var context = contextFactory.CreateDbContext();

        var codes = new[] { "INVALID" };
        var query = context.SampleItems
            .OrderBy(e => e.Id)
            .Select(e => EF.Parameter(codes).Select(v => v.IndexOf(e.Code)).First());
        var results = async ? await query.ToListAsync() : query.ToList();

        Assert.Equal([0, -1], results);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task Compiled_Contains_over_filtered_Take_keeps_extraction_consistent(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<Context32735>(
            onConfiguring: o => SetParameterizedCollectionMode(o, ParameterTranslationMode.Parameter),
            seed: c => c.SeedAsync());
        using var context = contextFactory.CreateDbContext();

        Expression<Func<Context32735, string[], IQueryable<int>>> query
            = (c, codes) => c.SampleItems.Where(x => codes.Where(code => code == x.Code).Take(1).Contains(x.Code))
                .OrderBy(x => x.Id).Select(x => x.Id);
        var compiledQuery = EF.CompileQuery(query);
        var compiledAsyncQuery = EF.CompileAsyncQuery(query);

        Assert.Equal([1], await Execute(["INVALID", "IN"]));
        Assert.Equal([1, 2], await Execute(["AB", "INVALID", "IN"]));
        Assert.Empty(await Execute(["ZZ"]));

        Assert.All(
            TestSqlLoggerFactory.SqlStatements,
            sql =>
            {
                Assert.Contains("SELECT TOP(1) CAST(", sql, StringComparison.OrdinalIgnoreCase);
                Assert.Contains("WHERE CAST(", sql, StringComparison.OrdinalIgnoreCase);
            });

        async Task<List<int>> Execute(string[] codes)
            => async
                ? await compiledAsyncQuery(context, codes).ToListAsync()
                : compiledQuery(context, codes).ToList();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Multiple_parameter_string_collection_does_not_match_values_that_do_not_fit_when_over_limit(bool filtered)
    {
        var contextFactory = await InitializeNonSharedTest<Context32735>(
            onConfiguring: o => SetParameterizedCollectionMode(o, ParameterTranslationMode.MultipleParameters),
            seed: c => c.SeedAsync());
        using var context = contextFactory.CreateDbContext();

        var codes = Enumerable.Repeat(string.Empty, 2097).Append("INVALID").Append("AB").ToArray();
        var query = filtered
            ? context.SampleItems.Where(x => codes.Where(code => code == x.Code).Contains(x.Code))
            : context.SampleItems.Where(x => codes.Contains(x.Code));
        var items = await query.Select(x => x.Id).ToListAsync();

        Assert.Equal([2], items);
        Assert.Contains(
            "WITH ([Value] nvarchar(max) '$')",
            TestSqlLoggerFactory.SqlStatements.Single(),
            StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("nvarchar(2)", "nvarchar(max)", ParameterTranslationMode.Parameter)]
    [InlineData("nvarchar(2)", "nvarchar(max)", ParameterTranslationMode.MultipleParameters)]
    [InlineData("varchar(2)", "varchar(max)", ParameterTranslationMode.Parameter)]
    [InlineData("varchar(2)", "varchar(max)", ParameterTranslationMode.MultipleParameters)]
    [InlineData("NVARCHAR(2)", "nvarchar(max)", ParameterTranslationMode.Parameter)]
    [InlineData("NVARCHAR(2)", "nvarchar(max)", ParameterTranslationMode.MultipleParameters)]
    [InlineData("VarCHaR(2)", "varchar(max)", ParameterTranslationMode.Parameter)]
    [InlineData("VarCHaR(2)", "varchar(max)", ParameterTranslationMode.MultipleParameters)]
    public async Task Contains_does_not_match_string_values_that_do_not_fit_sized_store_types(
        string storeType,
        string expectedStoreType,
        ParameterTranslationMode mode)
    {
        var contextFactory = await InitializeNonSharedTest<Context32735>(
            onModelCreating: b => b.Entity<Context32735.SampleItem>().Property(e => e.Code).HasColumnType(storeType),
            onConfiguring: o => SetParameterizedCollectionMode(o, mode),
            seed: c => c.SeedAsync());
        using var context = contextFactory.CreateDbContext();

        var codes = mode == ParameterTranslationMode.MultipleParameters
            ? Enumerable.Repeat(string.Empty, 2097).Append("INVALID").Append("AB").ToArray()
            : new[] { "INVALID", "AB" };
        var items = await context.SampleItems.Where(x => codes.Contains(x.Code)).Select(x => x.Id).ToListAsync();

        Assert.Equal([2], items);

        var sql = TestSqlLoggerFactory.SqlStatements.Single();
        Assert.Contains("FROM OPENJSON(@codes) WITH", sql, StringComparison.Ordinal);
        Assert.Contains($"{expectedStoreType} '$')", sql, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("char", "varchar(max)", ParameterTranslationMode.Parameter)]
    [InlineData("char", "varchar(max)", ParameterTranslationMode.MultipleParameters)]
    [InlineData("nchar", "nvarchar(max)", ParameterTranslationMode.Parameter)]
    [InlineData("nchar", "nvarchar(max)", ParameterTranslationMode.MultipleParameters)]
    [InlineData("varchar", "varchar(max)", ParameterTranslationMode.Parameter)]
    [InlineData("varchar", "varchar(max)", ParameterTranslationMode.MultipleParameters)]
    [InlineData("nvarchar", "nvarchar(max)", ParameterTranslationMode.Parameter)]
    [InlineData("nvarchar", "nvarchar(max)", ParameterTranslationMode.MultipleParameters)]
    [InlineData("NCHAR", "nvarchar(max)", ParameterTranslationMode.Parameter)]
    [InlineData("NCHAR", "nvarchar(max)", ParameterTranslationMode.MultipleParameters)]
    [InlineData("CHAR", "varchar(max)", ParameterTranslationMode.Parameter)]
    [InlineData("CHAR", "varchar(max)", ParameterTranslationMode.MultipleParameters)]
    public async Task Contains_does_not_match_string_values_that_do_not_fit_unsized_store_types(
        string storeType,
        string expectedStoreType,
        ParameterTranslationMode mode)
    {
        var contextFactory = await InitializeNonSharedTest<DbContext>(
            onModelCreating: b =>
            {
                var entity = b.Entity<Context32735.SampleItem>();
                entity.Ignore(e => e.Value);
                entity.Property(e => e.Code).HasColumnType(storeType);
            },
            onConfiguring: o => SetParameterizedCollectionMode(o, mode),
            seed: async c =>
            {
                c.AddRange(
                    new Context32735.SampleItem { Code = "I" },
                    new Context32735.SampleItem { Code = "A" });
                await c.SaveChangesAsync();
            });
        using var context = contextFactory.CreateDbContext();

        var codes = mode == ParameterTranslationMode.MultipleParameters
            ? Enumerable.Repeat(string.Empty, 2097).Append("INVALID").Append("A").ToArray()
            : new[] { "INVALID", "A" };
        var items = await context.Set<Context32735.SampleItem>()
            .Where(x => codes.Contains(x.Code))
            .Select(x => x.Code)
            .ToListAsync();

        Assert.Equal(["A"], items);

        var sql = TestSqlLoggerFactory.SqlStatements.Single();
        Assert.Contains("FROM OPENJSON(@codes) WITH", sql, StringComparison.Ordinal);
        Assert.Contains($"{expectedStoreType} '$')", sql, StringComparison.Ordinal);
    }

    protected class Context32735Strings(DbContextOptions options) : DbContext(options)
    {
        public DbSet<SampleItem> SampleItems { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<SampleItem>(b =>
            {
                b.Property(e => e.Id).ValueGeneratedNever();
                b.Property(e => e.UnicodeCode).HasMaxLength(4000);
                b.Property(e => e.AnsiCode).HasMaxLength(8000).IsUnicode(false);
            });

        public Task SeedAsync()
        {
            SampleItems.Add(
                new SampleItem
                {
                    Id = 1,
                    UnicodeCode = new string('a', 4000),
                    AnsiCode = new string('b', 8000)
                });
            return SaveChangesAsync();
        }

        public class SampleItem
        {
            public int Id { get; set; }
            public string UnicodeCode { get; set; } = null!;
            public string AnsiCode { get; set; } = null!;
        }
    }

    #endregion

    #region 30915

    public override async Task Anon_whole_object_GroupJoin_DefaultIfEmpty()
    {
        await base.Anon_whole_object_GroupJoin_DefaultIfEmpty();

        AssertSql(
            """
SELECT [s].[PickupStatusId], [r0].[pickupStatusId], [r0].[Count], [r0].[marker]
FROM [Statuses] AS [s]
LEFT JOIN (
    SELECT [r].[PickupStatusId] AS [pickupStatusId], COUNT(*) AS [Count], 1 AS [marker]
    FROM [Requests] AS [r]
    GROUP BY [r].[PickupStatusId]
) AS [r0] ON [s].[PickupStatusId] = [r0].[pickupStatusId]
ORDER BY [s].[PickupStatusId]
""");
    }

    public override async Task Anon_whole_object_LeftJoin_operator()
    {
        await base.Anon_whole_object_LeftJoin_operator();

        AssertSql(
            """
SELECT [s].[PickupStatusId], [r0].[pickupStatusId], [r0].[Count], [r0].[marker]
FROM [Statuses] AS [s]
LEFT JOIN (
    SELECT [r].[PickupStatusId] AS [pickupStatusId], COUNT(*) AS [Count], 1 AS [marker]
    FROM [Requests] AS [r]
    GROUP BY [r].[PickupStatusId]
) AS [r0] ON [s].[PickupStatusId] = [r0].[pickupStatusId]
ORDER BY [s].[PickupStatusId]
""");
    }

    public override async Task Anon_client_null_check_GroupJoin()
    {
        await base.Anon_client_null_check_GroupJoin();

        AssertSql(
            """
SELECT [s].[PickupStatusId], [r0].[pickupStatusId], [r0].[Count], [r0].[marker]
FROM [Statuses] AS [s]
LEFT JOIN (
    SELECT [r].[PickupStatusId] AS [pickupStatusId], COUNT(*) AS [Count], 1 AS [marker]
    FROM [Requests] AS [r]
    GROUP BY [r].[PickupStatusId]
) AS [r0] ON [s].[PickupStatusId] = [r0].[pickupStatusId]
ORDER BY [s].[PickupStatusId]
""");
    }

    public override async Task Anon_client_null_check_LeftJoin_operator()
    {
        await base.Anon_client_null_check_LeftJoin_operator();

        AssertSql(
            """
SELECT [s].[PickupStatusId], [r0].[pickupStatusId], [r0].[Count], [r0].[marker]
FROM [Statuses] AS [s]
LEFT JOIN (
    SELECT [r].[PickupStatusId] AS [pickupStatusId], COUNT(*) AS [Count], 1 AS [marker]
    FROM [Requests] AS [r]
    GROUP BY [r].[PickupStatusId]
) AS [r0] ON [s].[PickupStatusId] = [r0].[pickupStatusId]
ORDER BY [s].[PickupStatusId]
""");
    }

    public override async Task Anon_member_only_nullable_cast()
    {
        await base.Anon_member_only_nullable_cast();

        AssertSql(
            """
SELECT [s].[PickupStatusId], [r0].[Count]
FROM [Statuses] AS [s]
LEFT JOIN (
    SELECT [r].[PickupStatusId] AS [pickupStatusId], COUNT(*) AS [Count]
    FROM [Requests] AS [r]
    GROUP BY [r].[PickupStatusId]
) AS [r0] ON [s].[PickupStatusId] = [r0].[pickupStatusId]
ORDER BY [s].[PickupStatusId]
""");
    }

    public override async Task Dto_memberinit_whole_object_LeftJoin()
    {
        await base.Dto_memberinit_whole_object_LeftJoin();

        AssertSql(
            """
SELECT [s].[PickupStatusId], [r0].[PickupStatusId], [r0].[Count], [r0].[marker]
FROM [Statuses] AS [s]
LEFT JOIN (
    SELECT [r].[PickupStatusId], COUNT(*) AS [Count], 1 AS [marker]
    FROM [Requests] AS [r]
    GROUP BY [r].[PickupStatusId]
) AS [r0] ON [s].[PickupStatusId] = [r0].[PickupStatusId]
ORDER BY [s].[PickupStatusId]
""");
    }

    public override async Task Nested_anon_whole_object()
    {
        await base.Nested_anon_whole_object();

        AssertSql(
            """
SELECT [s].[PickupStatusId], [r0].[pickupStatusId], [r0].[Count], [r0].[marker]
FROM [Statuses] AS [s]
LEFT JOIN (
    SELECT [r].[PickupStatusId] AS [pickupStatusId], COUNT(*) AS [Count], 1 AS [marker]
    FROM [Requests] AS [r]
    GROUP BY [r].[PickupStatusId]
) AS [r0] ON [s].[PickupStatusId] = [r0].[pickupStatusId]
ORDER BY [s].[PickupStatusId]
""");
    }

    public override async Task Distinct_after_join_member()
    {
        await base.Distinct_after_join_member();

        AssertSql(
            """
SELECT DISTINCT [s].[PickupStatusId], [r0].[pickupStatusId], [r0].[Count], [r0].[marker]
FROM [Statuses] AS [s]
LEFT JOIN (
    SELECT [r].[PickupStatusId] AS [pickupStatusId], COUNT(*) AS [Count], 1 AS [marker]
    FROM [Requests] AS [r]
    GROUP BY [r].[PickupStatusId]
) AS [r0] ON [s].[PickupStatusId] = [r0].[pickupStatusId]
""");
    }

    public override async Task Take_after_join_whole_object()
    {
        await base.Take_after_join_whole_object();

        AssertSql(
            """
@p='10'

SELECT TOP(@p) [s].[PickupStatusId], [r0].[pickupStatusId], [r0].[Count], [r0].[marker]
FROM [Statuses] AS [s]
LEFT JOIN (
    SELECT [r].[PickupStatusId] AS [pickupStatusId], COUNT(*) AS [Count], 1 AS [marker]
    FROM [Requests] AS [r]
    GROUP BY [r].[PickupStatusId]
) AS [r0] ON [s].[PickupStatusId] = [r0].[pickupStatusId]
ORDER BY [s].[PickupStatusId]
""");
    }

    public override async Task Projected_object_with_nullable_member()
    {
        await base.Projected_object_with_nullable_member();

        AssertSql(
            """
SELECT [s].[PickupStatusId], [r0].[pickupStatusId], [r0].[MaxPriority], [r0].[marker]
FROM [Statuses] AS [s]
LEFT JOIN (
    SELECT [r].[PickupStatusId] AS [pickupStatusId], MAX([r].[Priority]) AS [MaxPriority], 1 AS [marker]
    FROM [Requests] AS [r]
    GROUP BY [r].[PickupStatusId]
) AS [r0] ON [s].[PickupStatusId] = [r0].[pickupStatusId]
ORDER BY [s].[PickupStatusId]
""");
    }

    public override async Task Projected_object_with_string_member()
    {
        await base.Projected_object_with_string_member();

        AssertSql(
            """
SELECT [s].[PickupStatusId], [r0].[pickupStatusId], [r0].[Count], [r0].[Name], [r0].[marker]
FROM [Statuses] AS [s]
LEFT JOIN (
    SELECT [r].[PickupStatusId] AS [pickupStatusId], COUNT(*) AS [Count], N'cat' AS [Name], 1 AS [marker]
    FROM [Requests] AS [r]
    GROUP BY [r].[PickupStatusId]
) AS [r0] ON [s].[PickupStatusId] = [r0].[pickupStatusId]
ORDER BY [s].[PickupStatusId]
""");
    }

    public override async Task Projected_object_all_nullable_members()
    {
        await base.Projected_object_all_nullable_members();

        AssertSql(
            """
SELECT [s].[PickupStatusId], [r0].[pickupStatusId], [r0].[MaxPriority], [r0].[marker]
FROM [Statuses] AS [s]
LEFT JOIN (
    SELECT [r].[PickupStatusId] AS [pickupStatusId], MAX([r].[Priority]) AS [MaxPriority], 1 AS [marker]
    FROM [Requests] AS [r]
    GROUP BY [r].[PickupStatusId]
) AS [r0] ON [s].[PickupStatusId] = [r0].[pickupStatusId]
ORDER BY [s].[PickupStatusId]
""");
    }

    public override async Task Matched_row_with_null_aggregate_keeps_object_non_null()
    {
        await base.Matched_row_with_null_aggregate_keeps_object_non_null();

        AssertSql(
            """
SELECT [s].[PickupStatusId], [r0].[pickupStatusId], [r0].[MaxPriority], [r0].[marker]
FROM [Statuses] AS [s]
LEFT JOIN (
    SELECT [r].[PickupStatusId] AS [pickupStatusId], MAX([r].[Priority]) AS [MaxPriority], 1 AS [marker]
    FROM [Requests] AS [r]
    GROUP BY [r].[PickupStatusId]
) AS [r0] ON [s].[PickupStatusId] = [r0].[pickupStatusId]
ORDER BY [s].[PickupStatusId]
""");
    }

    public override async Task Bare_whole_object_projection_is_null_on_no_match()
    {
        await base.Bare_whole_object_projection_is_null_on_no_match();

        AssertSql(
            """
SELECT [r0].[pickupStatusId], [r0].[Count], [r0].[marker]
FROM [Statuses] AS [s]
LEFT JOIN (
    SELECT [r].[PickupStatusId] AS [pickupStatusId], COUNT(*) AS [Count], 1 AS [marker]
    FROM [Requests] AS [r]
    GROUP BY [r].[PickupStatusId]
) AS [r0] ON [s].[PickupStatusId] = [r0].[pickupStatusId]
ORDER BY [s].[PickupStatusId]
""");
    }

    public override async Task User_member_named_marker_does_not_collide_with_synthetic_marker()
    {
        await base.User_member_named_marker_does_not_collide_with_synthetic_marker();

        AssertSql(
            """
SELECT [s].[PickupStatusId], [r0].[pickupStatusId], [r0].[marker], [r0].[marker0] AS [marker]
FROM [Statuses] AS [s]
LEFT JOIN (
    SELECT [r].[PickupStatusId] AS [pickupStatusId], COUNT(*) AS [marker], 1 AS [marker0]
    FROM [Requests] AS [r]
    GROUP BY [r].[PickupStatusId]
) AS [r0] ON [s].[PickupStatusId] = [r0].[pickupStatusId]
ORDER BY [s].[PickupStatusId]
""");
    }

    public override async Task Anon_whole_object_GroupJoin_DefaultIfEmpty_sync()
    {
        await base.Anon_whole_object_GroupJoin_DefaultIfEmpty_sync();

        AssertSql(
            """
SELECT [s].[PickupStatusId], [r0].[pickupStatusId], [r0].[Count], [r0].[marker]
FROM [Statuses] AS [s]
LEFT JOIN (
    SELECT [r].[PickupStatusId] AS [pickupStatusId], COUNT(*) AS [Count], 1 AS [marker]
    FROM [Requests] AS [r]
    GROUP BY [r].[PickupStatusId]
) AS [r0] ON [s].[PickupStatusId] = [r0].[pickupStatusId]
ORDER BY [s].[PickupStatusId]
""");
    }

    public override async Task Projected_object_with_decimal_member()
    {
        await base.Projected_object_with_decimal_member();

        AssertSql(
            """
SELECT [s].[PickupStatusId], [r0].[pickupStatusId], [r0].[Total], [r0].[marker]
FROM [Statuses] AS [s]
LEFT JOIN (
    SELECT [r].[PickupStatusId] AS [pickupStatusId], ISNULL(SUM(CAST([r].[PickupStatusId] AS decimal(18,2))), 0.0) AS [Total], 1 AS [marker]
    FROM [Requests] AS [r]
    GROUP BY [r].[PickupStatusId]
) AS [r0] ON [s].[PickupStatusId] = [r0].[pickupStatusId]
ORDER BY [s].[PickupStatusId]
""");
    }

    // PROVIDER DIVERGENCE: SQL Server supports OUTER APPLY, so unlike SQLite (which throws because it
    // has no APPLY) the correlated whole-object DefaultIfEmpty actually translates and materializes
    // correctly here. Override the base (SQLite-shaped) assert-throws with the real-results assertion.
    public override async Task Correlated_SelectMany_DefaultIfEmpty_whole_object()
    {
        var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
        using var context = contextFactory.CreateDbContext();

        var query = from s in context.Statuses
                    from countInfo in context.Requests
                        .Where(r => r.PickupStatusId == s.PickupStatusId)
                        .GroupBy(r => r.PickupStatusId, (k, els) => new { pickupStatusId = k, Count = els.Count() })
                        .DefaultIfEmpty()
                    orderby s.PickupStatusId
                    select new { s.PickupStatusId, countInfo };

        var result = await query.ToListAsync();

        Assert.Equal(3, result.Count);

        // status 1 -> matched, Count 2
        Assert.Equal(1, result[0].PickupStatusId);
        Assert.NotNull(result[0].countInfo);
        Assert.Equal(1, result[0].countInfo.pickupStatusId);
        Assert.Equal(2, result[0].countInfo.Count);

        // status 2 -> no match: whole non-entity object is null
        Assert.Equal(2, result[1].PickupStatusId);
        Assert.Null(result[1].countInfo);

        // status 3 -> matched, Count 1
        Assert.Equal(3, result[2].PickupStatusId);
        Assert.NotNull(result[2].countInfo);
        Assert.Equal(3, result[2].countInfo.pickupStatusId);
        Assert.Equal(1, result[2].countInfo.Count);

        AssertSql(
            """
SELECT [s].[PickupStatusId], [r0].[pickupStatusId], [r0].[Count], [r0].[marker]
FROM [Statuses] AS [s]
OUTER APPLY (
    SELECT [r].[PickupStatusId] AS [pickupStatusId], COUNT(*) AS [Count], 1 AS [marker]
    FROM [Requests] AS [r]
    WHERE [r].[PickupStatusId] = [s].[PickupStatusId]
    GROUP BY [r].[PickupStatusId]
) AS [r0]
ORDER BY [s].[PickupStatusId]
""");
    }

    public override async Task Composed_user_marker_projection_into_subquery_self_heals()
    {
        await base.Composed_user_marker_projection_into_subquery_self_heals();

        AssertSql(
            """
SELECT [s0].[PickupStatusId], [s0].[pickupStatusId0] AS [pickupStatusId], [s0].[marker], [s0].[marker0] AS [marker]
FROM (
    SELECT DISTINCT [s].[PickupStatusId], [r0].[pickupStatusId] AS [pickupStatusId0], [r0].[marker], [r0].[marker0]
    FROM [Statuses] AS [s]
    LEFT JOIN (
        SELECT [r].[PickupStatusId] AS [pickupStatusId], COUNT(*) AS [marker], 1 AS [marker0]
        FROM [Requests] AS [r]
        GROUP BY [r].[PickupStatusId]
    ) AS [r0] ON [s].[PickupStatusId] = [r0].[pickupStatusId]
) AS [s0]
ORDER BY [s0].[PickupStatusId]
""");
    }

    public override async Task Nested_transparent_identifier_of_entities_as_leftjoin_inner()
    {
        await base.Nested_transparent_identifier_of_entities_as_leftjoin_inner();

        AssertSql(
            """
SELECT [s].[PickupStatusId], [s1].[Id], [s1].[PickupStatusId], [s1].[Priority], [s1].[PickupStatusId0], [s1].[Name]
FROM [Statuses] AS [s]
LEFT JOIN (
    SELECT [r].[Id], [r].[PickupStatusId], [r].[Priority], [s0].[PickupStatusId] AS [PickupStatusId0], [s0].[Name]
    FROM [Requests] AS [r]
    INNER JOIN [Statuses] AS [s0] ON [r].[PickupStatusId] = [s0].[PickupStatusId]
) AS [s1] ON [s].[PickupStatusId] = [s1].[PickupStatusId0]
ORDER BY [s].[PickupStatusId]
""");
    }

    public override async Task Distinct_with_unconsumed_marker_is_benign()
    {
        await base.Distinct_with_unconsumed_marker_is_benign();

        AssertSql(
            """
SELECT [s0].[PickupStatusId], [s0].[pickupStatusId0], [s0].[Count], [s0].[marker]
FROM (
    SELECT DISTINCT [s].[PickupStatusId], [r0].[pickupStatusId] AS [pickupStatusId0], [r0].[Count], [r0].[marker]
    FROM [Statuses] AS [s]
    LEFT JOIN (
        SELECT [r].[PickupStatusId] AS [pickupStatusId], COUNT(*) AS [Count], 1 AS [marker]
        FROM [Requests] AS [r]
        GROUP BY [r].[PickupStatusId]
    ) AS [r0] ON [s].[PickupStatusId] = [r0].[pickupStatusId]
) AS [s0]
ORDER BY [s0].[PickupStatusId]
""");
    }

    public override async Task Member_only_access_nested_two_joins_deep()
    {
        await base.Member_only_access_nested_two_joins_deep();

        AssertSql(
            """
SELECT [s0].[PickupStatusId], [s0].[Name], CASE
    WHEN [s1].[marker] IS NULL THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END, [s1].[pickupStatusId0], [s1].[Count]
FROM (
    SELECT DISTINCT [s].[PickupStatusId], [r0].[pickupStatusId] AS [pickupStatusId0], [r0].[Count], [r0].[marker]
    FROM [Statuses] AS [s]
    LEFT JOIN (
        SELECT [r].[PickupStatusId] AS [pickupStatusId], COUNT(*) AS [Count], 1 AS [marker]
        FROM [Requests] AS [r]
        GROUP BY [r].[PickupStatusId]
    ) AS [r0] ON [s].[PickupStatusId] = [r0].[pickupStatusId]
) AS [s1]
INNER JOIN [Statuses] AS [s0] ON [s1].[PickupStatusId] = [s0].[PickupStatusId]
ORDER BY [s0].[PickupStatusId]
""");
    }

    public override async Task Dto_constructor_whole_object_LeftJoin()
    {
        await base.Dto_constructor_whole_object_LeftJoin();

        AssertSql();
    }

    public override async Task Struct_whole_object_LeftJoin()
    {
        await base.Struct_whole_object_LeftJoin();

        AssertSql(
            """
SELECT [s].[PickupStatusId], [r0].[PickupStatusId], [r0].[Count], [r0].[marker]
FROM [Statuses] AS [s]
LEFT JOIN (
    SELECT [r].[PickupStatusId], COUNT(*) AS [Count], 1 AS [marker]
    FROM [Requests] AS [r]
    GROUP BY [r].[PickupStatusId]
) AS [r0] ON [s].[PickupStatusId] = [r0].[PickupStatusId]
ORDER BY [s].[PickupStatusId]
""");
    }

    public override async Task Struct_whole_object_GroupJoin_DefaultIfEmpty()
    {
        await base.Struct_whole_object_GroupJoin_DefaultIfEmpty();

        AssertSql(
            """
SELECT [s].[PickupStatusId], [r0].[PickupStatusId], [r0].[Count], [r0].[marker]
FROM [Statuses] AS [s]
LEFT JOIN (
    SELECT [r].[PickupStatusId], COUNT(*) AS [Count], 1 AS [marker]
    FROM [Requests] AS [r]
    GROUP BY [r].[PickupStatusId]
) AS [r0] ON [s].[PickupStatusId] = [r0].[PickupStatusId]
ORDER BY [s].[PickupStatusId]
""");
    }

    public override async Task RecordStruct_whole_object_LeftJoin()
    {
        await base.RecordStruct_whole_object_LeftJoin();

        AssertSql();
    }

    public override async Task Nullable_struct_whole_object_from_nullable_side()
    {
        await base.Nullable_struct_whole_object_from_nullable_side();

        AssertSql(
            """
SELECT [s].[PickupStatusId], [r0].[PickupStatusId], [r0].[Count], [r0].[marker]
FROM [Statuses] AS [s]
LEFT JOIN (
    SELECT [r].[PickupStatusId], COUNT(*) AS [Count], 1 AS [marker]
    FROM [Requests] AS [r]
    GROUP BY [r].[PickupStatusId]
) AS [r0] ON [s].[PickupStatusId] = [r0].[PickupStatusId]
ORDER BY [s].[PickupStatusId]
""");
    }

    public override async Task ValueTuple_whole_object_from_nullable_side()
    {
        await base.ValueTuple_whole_object_from_nullable_side();

        AssertSql(
            """
SELECT [s].[PickupStatusId], [r0].[PickupStatusId], [r0].[c], [r0].[marker]
FROM [Statuses] AS [s]
LEFT JOIN (
    SELECT [r].[PickupStatusId], COUNT(*) AS [c], 1 AS [marker]
    FROM [Requests] AS [r]
    GROUP BY [r].[PickupStatusId]
) AS [r0] ON [s].[PickupStatusId] = [r0].[PickupStatusId]
ORDER BY [s].[PickupStatusId]
""");
    }

    public override async Task Second_join_after_then_whole_object()
    {
        await base.Second_join_after_then_whole_object();

        AssertSql(
            """
SELECT [s0].[PickupStatusId], [r0].[pickupStatusId], [r0].[Count], [r0].[marker]
FROM [Statuses] AS [s]
LEFT JOIN (
    SELECT [r].[PickupStatusId] AS [pickupStatusId], COUNT(*) AS [Count], 1 AS [marker]
    FROM [Requests] AS [r]
    GROUP BY [r].[PickupStatusId]
) AS [r0] ON [s].[PickupStatusId] = [r0].[pickupStatusId]
INNER JOIN [Statuses] AS [s0] ON [s].[PickupStatusId] = [s0].[PickupStatusId]
ORDER BY [s0].[PickupStatusId]
""");
    }

    public override async Task Plain_inner_no_aggregate_LeftJoin_whole_object()
    {
        await base.Plain_inner_no_aggregate_LeftJoin_whole_object();

        AssertSql(
            """
SELECT [s].[PickupStatusId], [r].[PickupStatusId], 1 AS [Count]
FROM [Statuses] AS [s]
LEFT JOIN [Requests] AS [r] ON [s].[PickupStatusId] = [r].[PickupStatusId]
ORDER BY [s].[PickupStatusId]
""");
    }

    public override async Task Union_of_two_leftjoin_nonentity()
    {
        await base.Union_of_two_leftjoin_nonentity();

        AssertSql(
            """
SELECT [u].[PickupStatusId], [u].[Count]
FROM (
    SELECT [s].[PickupStatusId], CASE
        WHEN [r0].[marker] IS NULL THEN 0
        ELSE [r0].[Count]
    END AS [Count]
    FROM [Statuses] AS [s]
    LEFT JOIN (
        SELECT [r].[PickupStatusId], COUNT(*) AS [Count], 1 AS [marker]
        FROM [Requests] AS [r]
        GROUP BY [r].[PickupStatusId]
    ) AS [r0] ON [s].[PickupStatusId] = [r0].[PickupStatusId]
    UNION
    SELECT [s0].[PickupStatusId], CASE
        WHEN [r2].[marker] IS NULL THEN 0
        ELSE [r2].[Count]
    END AS [Count]
    FROM [Statuses] AS [s0]
    LEFT JOIN (
        SELECT [r1].[PickupStatusId], COUNT(*) AS [Count], 1 AS [marker]
        FROM [Requests] AS [r1]
        GROUP BY [r1].[PickupStatusId]
    ) AS [r2] ON [s0].[PickupStatusId] = [r2].[PickupStatusId]
) AS [u]
ORDER BY [u].[PickupStatusId]
""");
    }

    public override async Task OrderBy_member_of_nullable_projection()
    {
        await base.OrderBy_member_of_nullable_projection();

        AssertSql();
    }

    public override async Task Where_nonentity_projection_not_null_serverside()
    {
        await base.Where_nonentity_projection_not_null_serverside();

        AssertSql();
    }

    public override async Task Where_nonentity_projection_null_serverside()
    {
        await base.Where_nonentity_projection_null_serverside();

        AssertSql();
    }

    public override async Task Matched_struct_row_with_zero_aggregate_keeps_real_key()
    {
        await base.Matched_struct_row_with_zero_aggregate_keeps_real_key();

        AssertSql(
            """
SELECT [s].[PickupStatusId], [r0].[PickupStatusId], [r0].[Count], [r0].[marker]
FROM [Statuses] AS [s]
LEFT JOIN (
    SELECT [r].[PickupStatusId], COUNT(CASE
        WHEN [r].[Priority] > 100 THEN 1
    END) AS [Count], 1 AS [marker]
    FROM [Requests] AS [r]
    GROUP BY [r].[PickupStatusId]
) AS [r0] ON [s].[PickupStatusId] = [r0].[PickupStatusId]
ORDER BY [s].[PickupStatusId]
""");
    }

    public override async Task RightJoin_whole_object_outer_nullable()
    {
        await base.RightJoin_whole_object_outer_nullable();

        AssertSql(
            """
SELECT [s].[PickupStatusId], [r0].[pickupStatusId], [r0].[Count], [r0].[marker]
FROM (
    SELECT [r].[PickupStatusId] AS [pickupStatusId], COUNT(*) AS [Count], 1 AS [marker]
    FROM [Requests] AS [r]
    GROUP BY [r].[PickupStatusId]
) AS [r0]
RIGHT JOIN [Statuses] AS [s] ON [r0].[pickupStatusId] = [s].[PickupStatusId]
ORDER BY [s].[PickupStatusId]
""");
    }

    public override async Task RightJoin_whole_object_outer_nullable_MemberInit_dto()
    {
        await base.RightJoin_whole_object_outer_nullable_MemberInit_dto();

        AssertSql(
            """
SELECT [s].[PickupStatusId], [r0].[PickupStatusId], [r0].[Count], [r0].[marker]
FROM (
    SELECT [r].[PickupStatusId], COUNT(*) AS [Count], 1 AS [marker]
    FROM [Requests] AS [r]
    GROUP BY [r].[PickupStatusId]
) AS [r0]
RIGHT JOIN [Statuses] AS [s] ON [r0].[PickupStatusId] = [s].[PickupStatusId]
ORDER BY [s].[PickupStatusId]
""");
    }

    public override async Task RightJoin_whole_object_outer_nullable_Distinct_outer()
    {
        await base.RightJoin_whole_object_outer_nullable_Distinct_outer();

        AssertSql(
            """
SELECT [s].[PickupStatusId], [r0].[PickupStatusId], [r0].[Count], [r0].[marker]
FROM (
    SELECT DISTINCT [r].[PickupStatusId], 1 AS [Count], 1 AS [marker]
    FROM [Requests] AS [r]
) AS [r0]
RIGHT JOIN [Statuses] AS [s] ON [r0].[PickupStatusId] = [s].[PickupStatusId]
ORDER BY [s].[PickupStatusId]
""");
    }

    public override async Task RightJoin_whole_object_outer_nullable_Take_outer()
    {
        await base.RightJoin_whole_object_outer_nullable_Take_outer();

        AssertSql(
            """
@p='10'

SELECT [s].[PickupStatusId], [r0].[pickupStatusId], [r0].[Count], [r0].[marker]
FROM (
    SELECT TOP(@p) [r].[PickupStatusId] AS [pickupStatusId], COUNT(*) AS [Count], 1 AS [marker]
    FROM [Requests] AS [r]
    GROUP BY [r].[PickupStatusId]
    ORDER BY [r].[PickupStatusId]
) AS [r0]
RIGHT JOIN [Statuses] AS [s] ON [r0].[pickupStatusId] = [s].[PickupStatusId]
ORDER BY [s].[PickupStatusId]
""");
    }

    public override async Task RightJoin_whole_object_outer_nullable_then_LeftJoin()
    {
        await base.RightJoin_whole_object_outer_nullable_then_LeftJoin();

        AssertSql(
            """
SELECT [s].[PickupStatusId], [r0].[pickupStatusId], [r0].[Count], [r0].[marker], [s0].[Name]
FROM (
    SELECT [r].[PickupStatusId] AS [pickupStatusId], COUNT(*) AS [Count], 1 AS [marker]
    FROM [Requests] AS [r]
    GROUP BY [r].[PickupStatusId]
) AS [r0]
RIGHT JOIN [Statuses] AS [s] ON [r0].[pickupStatusId] = [s].[PickupStatusId]
LEFT JOIN [Statuses] AS [s0] ON [s].[PickupStatusId] = [s0].[PickupStatusId]
ORDER BY [s].[PickupStatusId]
""");
    }

    public override async Task RightJoin_whole_object_outer_nullable_client_projection_outer()
    {
        await base.RightJoin_whole_object_outer_nullable_client_projection_outer();

        AssertSql(
            """
SELECT [s].[PickupStatusId], [r0].[PickupStatusId], [r0].[marker]
FROM (
    SELECT DISTINCT [r].[PickupStatusId], 1 AS [marker]
    FROM [Requests] AS [r]
) AS [r0]
RIGHT JOIN [Statuses] AS [s] ON [r0].[PickupStatusId] = [s].[PickupStatusId]
ORDER BY [s].[PickupStatusId]
""");
    }

    public override async Task RightJoin_whole_object_outer_nullable_client_projection_both_sides()
    {
        await base.RightJoin_whole_object_outer_nullable_client_projection_both_sides();

        AssertSql(
            """
SELECT [s].[PickupStatusId], [r0].[PickupStatusId], [r0].[marker]
FROM (
    SELECT DISTINCT [r].[PickupStatusId], 1 AS [marker]
    FROM [Requests] AS [r]
) AS [r0]
RIGHT JOIN [Statuses] AS [s] ON [r0].[PickupStatusId] = [s].[PickupStatusId]
ORDER BY [s].[PickupStatusId]
""");
    }

    public override async Task RightJoin_whole_object_outer_nullable_mapping_outer_client_projection_inner()
    {
        await base.RightJoin_whole_object_outer_nullable_mapping_outer_client_projection_inner();

        AssertSql(
            """
SELECT [s].[PickupStatusId], [r0].[pickupStatusId], [r0].[Count], [r0].[marker]
FROM (
    SELECT [r].[PickupStatusId] AS [pickupStatusId], COUNT(*) AS [Count], 1 AS [marker]
    FROM [Requests] AS [r]
    GROUP BY [r].[PickupStatusId]
) AS [r0]
RIGHT JOIN [Statuses] AS [s] ON [r0].[pickupStatusId] = [s].[PickupStatusId]
ORDER BY [s].[PickupStatusId]
""");
    }

    public override async Task FullJoin_whole_object_both_sides_nullable()
    {
        await base.FullJoin_whole_object_both_sides_nullable();

        AssertSql(
            """
SELECT [r0].[pickupStatusId], [r0].[Count], [r0].[marker], [s0].[PickupStatusId], [s0].[Name], [s0].[marker]
FROM (
    SELECT [r].[PickupStatusId] AS [pickupStatusId], COUNT(*) AS [Count], 1 AS [marker]
    FROM [Requests] AS [r]
    GROUP BY [r].[PickupStatusId]
) AS [r0]
FULL JOIN (
    SELECT DISTINCT [s].[PickupStatusId], [s].[Name], 1 AS [marker]
    FROM [Statuses] AS [s]
    WHERE [s].[PickupStatusId] <> 1
) AS [s0] ON [r0].[pickupStatusId] = [s0].[PickupStatusId]
""");
    }

    public override async Task RightJoin_whole_object_outer_nullable_Where_over_plain_Select_outer()
    {
        await base.RightJoin_whole_object_outer_nullable_Where_over_plain_Select_outer();

        AssertSql(
            """
SELECT [s].[PickupStatusId], [r0].[PickupStatusId], 1 AS [Count]
FROM (
    SELECT [r].[PickupStatusId]
    FROM [Requests] AS [r]
    WHERE [r].[PickupStatusId] > 0
) AS [r0]
RIGHT JOIN [Statuses] AS [s] ON [r0].[PickupStatusId] = [s].[PickupStatusId]
ORDER BY [s].[PickupStatusId]
""");
    }

    public override async Task RightJoin_whole_object_outer_nullable_Take_over_plain_Select_outer()
    {
        await base.RightJoin_whole_object_outer_nullable_Take_over_plain_Select_outer();

        AssertSql(
            """
@p='10'

SELECT [s].[PickupStatusId], [r0].[PickupStatusId], 1 AS [Count]
FROM (
    SELECT TOP(@p) [r].[PickupStatusId]
    FROM [Requests] AS [r]
    ORDER BY [r].[PickupStatusId]
) AS [r0]
RIGHT JOIN [Statuses] AS [s] ON [r0].[PickupStatusId] = [s].[PickupStatusId]
ORDER BY [s].[PickupStatusId]
""");
    }

    public override async Task RightJoin_whole_object_outer_nullable_plain_outer_no_pushdown()
    {
        await base.RightJoin_whole_object_outer_nullable_plain_outer_no_pushdown();

        AssertSql(
            """
SELECT [s].[PickupStatusId], [r].[PickupStatusId], 1 AS [Count]
FROM [Requests] AS [r]
RIGHT JOIN [Statuses] AS [s] ON [r].[PickupStatusId] = [s].[PickupStatusId]
ORDER BY [s].[PickupStatusId]
""");
    }

    public override async Task RightJoin_whole_object_outer_nullable_outer_is_join_result()
    {
        await base.RightJoin_whole_object_outer_nullable_outer_is_join_result();

        AssertSql(
            """
SELECT [r1].[Id], [s].[PickupStatusId], [r0].[pickupStatusId], [r0].[Count], [r0].[marker]
FROM (
    SELECT [r].[PickupStatusId] AS [pickupStatusId], COUNT(*) AS [Count], 1 AS [marker]
    FROM [Requests] AS [r]
    GROUP BY [r].[PickupStatusId]
) AS [r0]
RIGHT JOIN [Statuses] AS [s] ON [r0].[pickupStatusId] = [s].[PickupStatusId]
RIGHT JOIN [Requests] AS [r1] ON [s].[PickupStatusId] = [r1].[Id] + 10
ORDER BY [r1].[Id]
""");
    }

    public override async Task GroupBy_after_join_then_whole_object()
    {
        await base.GroupBy_after_join_then_whole_object();

        AssertSql(
            """
SELECT [s0].[PickupStatusId] AS [key], [s0].[pickupStatusId0] AS [pickupStatusId], [s0].[Count], [s0].[marker]
FROM (
    SELECT [s].[PickupStatusId], [r0].[pickupStatusId] AS [pickupStatusId0], [r0].[Count], [r0].[marker], ROW_NUMBER() OVER(PARTITION BY [s].[PickupStatusId] ORDER BY [s].[PickupStatusId], [r0].[pickupStatusId]) AS [row]
    FROM [Statuses] AS [s]
    LEFT JOIN (
        SELECT [r].[PickupStatusId] AS [pickupStatusId], COUNT(*) AS [Count], 1 AS [marker]
        FROM [Requests] AS [r]
        GROUP BY [r].[PickupStatusId]
    ) AS [r0] ON [s].[PickupStatusId] = [r0].[pickupStatusId]
) AS [s0]
WHERE [s0].[row] <= 1
ORDER BY [s0].[PickupStatusId]
""");
    }

    public override async Task GroupBy_after_join_then_whole_object_nested_in_wrapper()
    {
        await base.GroupBy_after_join_then_whole_object_nested_in_wrapper();

        // SQL is intentionally identical to the flat GroupBy_after_join_then_whole_object variant -- the wrapper is
        // client-side-only nesting, so it changes no SQL. This test exists to exercise the nested-node rekey path.
        AssertSql(
            """
SELECT [s0].[PickupStatusId] AS [key], [s0].[pickupStatusId0] AS [pickupStatusId], [s0].[Count], [s0].[marker]
FROM (
    SELECT [s].[PickupStatusId], [r0].[pickupStatusId] AS [pickupStatusId0], [r0].[Count], [r0].[marker], ROW_NUMBER() OVER(PARTITION BY [s].[PickupStatusId] ORDER BY [s].[PickupStatusId], [r0].[pickupStatusId]) AS [row]
    FROM [Statuses] AS [s]
    LEFT JOIN (
        SELECT [r].[PickupStatusId] AS [pickupStatusId], COUNT(*) AS [Count], 1 AS [marker]
        FROM [Requests] AS [r]
        GROUP BY [r].[PickupStatusId]
    ) AS [r0] ON [s].[PickupStatusId] = [r0].[pickupStatusId]
) AS [s0]
WHERE [s0].[row] <= 1
ORDER BY [s0].[PickupStatusId]
""");
    }

    public override async Task GroupBy_after_join_then_whole_object_dto_memberinit()
    {
        await base.GroupBy_after_join_then_whole_object_dto_memberinit();

        AssertSql(
            """
SELECT [s0].[PickupStatusId] AS [key], [s0].[PickupStatusId0] AS [PickupStatusId], [s0].[Count], [s0].[marker]
FROM (
    SELECT [s].[PickupStatusId], [r0].[PickupStatusId] AS [PickupStatusId0], [r0].[Count], [r0].[marker], ROW_NUMBER() OVER(PARTITION BY [s].[PickupStatusId] ORDER BY [s].[PickupStatusId], [r0].[PickupStatusId]) AS [row]
    FROM [Statuses] AS [s]
    LEFT JOIN (
        SELECT [r].[PickupStatusId], COUNT(*) AS [Count], 1 AS [marker]
        FROM [Requests] AS [r]
        GROUP BY [r].[PickupStatusId]
    ) AS [r0] ON [s].[PickupStatusId] = [r0].[PickupStatusId]
) AS [s0]
WHERE [s0].[row] <= 1
ORDER BY [s0].[PickupStatusId]
""");
    }

    public override async Task GroupBy_after_join_then_whole_object_struct()
    {
        await base.GroupBy_after_join_then_whole_object_struct();

        AssertSql(
            """
SELECT [s0].[PickupStatusId] AS [key], [s0].[PickupStatusId0] AS [PickupStatusId], [s0].[Count], [s0].[marker]
FROM (
    SELECT [s].[PickupStatusId], [r0].[PickupStatusId] AS [PickupStatusId0], [r0].[Count], [r0].[marker], ROW_NUMBER() OVER(PARTITION BY [s].[PickupStatusId] ORDER BY [s].[PickupStatusId], [r0].[PickupStatusId]) AS [row]
    FROM [Statuses] AS [s]
    LEFT JOIN (
        SELECT [r].[PickupStatusId], COUNT(*) AS [Count], 1 AS [marker]
        FROM [Requests] AS [r]
        GROUP BY [r].[PickupStatusId]
    ) AS [r0] ON [s].[PickupStatusId] = [r0].[PickupStatusId]
) AS [s0]
WHERE [s0].[row] <= 1
ORDER BY [s0].[PickupStatusId]
""");
    }

    public override async Task Two_left_joined_nonentity_objects_second_marker_orphaned()
    {
        await base.Two_left_joined_nonentity_objects_second_marker_orphaned();

        AssertSql(
            """
SELECT [s].[PickupStatusId], [r0].[pickupStatusId], [r0].[Count], [r0].[marker], [r2].[pickupStatusId], [r2].[Count], [r2].[marker]
FROM [Statuses] AS [s]
LEFT JOIN (
    SELECT [r].[PickupStatusId] AS [pickupStatusId], COUNT(*) AS [Count], 1 AS [marker]
    FROM [Requests] AS [r]
    GROUP BY [r].[PickupStatusId]
) AS [r0] ON [s].[PickupStatusId] = [r0].[pickupStatusId]
LEFT JOIN (
    SELECT [r1].[PickupStatusId] AS [pickupStatusId], COUNT(*) AS [Count], 1 AS [marker]
    FROM [Requests] AS [r1]
    GROUP BY [r1].[PickupStatusId]
) AS [r2] ON [s].[PickupStatusId] = [r2].[pickupStatusId]
ORDER BY [s].[PickupStatusId]
""");
    }

    public override async Task Three_sequential_joins_marker_survives_two_remaps()
    {
        await base.Three_sequential_joins_marker_survives_two_remaps();

        AssertSql(
            """
SELECT [s1].[PickupStatusId], [r0].[pickupStatusId], [r0].[Count], [r0].[marker]
FROM [Statuses] AS [s]
LEFT JOIN (
    SELECT [r].[PickupStatusId] AS [pickupStatusId], COUNT(*) AS [Count], 1 AS [marker]
    FROM [Requests] AS [r]
    GROUP BY [r].[PickupStatusId]
) AS [r0] ON [s].[PickupStatusId] = [r0].[pickupStatusId]
INNER JOIN [Statuses] AS [s0] ON [s].[PickupStatusId] = [s0].[PickupStatusId]
INNER JOIN [Statuses] AS [s1] ON [s0].[PickupStatusId] = [s1].[PickupStatusId]
ORDER BY [s1].[PickupStatusId]
""");
    }

    public override async Task Marker_object_nested_in_outer_wrapper_across_second_join()
    {
        await base.Marker_object_nested_in_outer_wrapper_across_second_join();

        AssertSql(
            """
SELECT [s0].[PickupStatusId], [r0].[pickupStatusId], [r0].[Count], [r0].[marker]
FROM [Statuses] AS [s]
LEFT JOIN (
    SELECT [r].[PickupStatusId] AS [pickupStatusId], COUNT(*) AS [Count], 1 AS [marker]
    FROM [Requests] AS [r]
    GROUP BY [r].[PickupStatusId]
) AS [r0] ON [s].[PickupStatusId] = [r0].[pickupStatusId]
INNER JOIN [Statuses] AS [s0] ON [s].[PickupStatusId] = [s0].[PickupStatusId]
ORDER BY [s0].[PickupStatusId]
""");
    }

    public override async Task Query_when_null_key_in_database_should_throw()
    {
        await base.Query_when_null_key_in_database_should_throw();

        AssertSql(
            """
SELECT [z].[Id]
FROM [ZeroKey] AS [z]
""");
    }

    public override async Task Mapping_JsonElement_property_throws_a_meaningful_exception()
    {
        await base.Mapping_JsonElement_property_throws_a_meaningful_exception();

        AssertSql();
    }

    public override async Task Struct_composed_user_marker_projection_into_subquery_self_heals()
    {
        await base.Struct_composed_user_marker_projection_into_subquery_self_heals();

        AssertSql(
            """
SELECT [s0].[PickupStatusId], [s0].[pickupStatusId0] AS [pickupStatusId], [s0].[marker], [s0].[marker0] AS [marker]
FROM (
    SELECT DISTINCT [s].[PickupStatusId], [r0].[pickupStatusId] AS [pickupStatusId0], [r0].[marker], [r0].[marker0]
    FROM [Statuses] AS [s]
    LEFT JOIN (
        SELECT [r].[PickupStatusId] AS [pickupStatusId], COUNT(*) AS [marker], 1 AS [marker0]
        FROM [Requests] AS [r]
        GROUP BY [r].[PickupStatusId]
    ) AS [r0] ON [s].[PickupStatusId] = [r0].[pickupStatusId]
) AS [s0]
ORDER BY [s0].[PickupStatusId]
""");
    }

    #endregion

    #region 33663

    public override async Task GroupBy_nullable_foreign_key_in_anonymous_key(bool async)
    {
        await base.GroupBy_nullable_foreign_key_in_anonymous_key(async);

        AssertSql(
            """
SELECT [c].[CountryId], [c].[Id]
FROM [Companies] AS [c]
ORDER BY [c].[CountryId]
""",
            //
            """
SELECT [c].[CountryId], [c].[Id]
FROM [Companies] AS [c]
ORDER BY [c].[CountryId], [c].[Id]
""",
            //
            """
SELECT [c].[CountryId], DENSE_RANK() OVER(ORDER BY [c].[CountryId]), [c].[Id]
FROM [Companies] AS [c]
ORDER BY [c].[CountryId]
""",
            //
            """
SELECT [c].[CountryId], [c].[Id], DENSE_RANK() OVER(ORDER BY [c].[CountryId], [c].[Id])
FROM [Companies] AS [c]
ORDER BY [c].[CountryId], [c].[Id]
""");
    }

    #endregion

    #region 39241

    public override async Task GroupBy_elements_with_keys_differing_only_in_case(bool async)
    {
        await base.GroupBy_elements_with_keys_differing_only_in_case(async);

        AssertSql(
            """
SELECT [e].[DepartmentName], DENSE_RANK() OVER(ORDER BY [e].[DepartmentName]), [e].[Name]
FROM [Employees] AS [e]
ORDER BY [e].[DepartmentName]
""");
    }

    #endregion

    #region 31388

    public override async Task Keyless_entity_final_GroupBy_with_ToDictionary(bool async)
    {
        await base.Keyless_entity_final_GroupBy_with_ToDictionary(async);

        AssertSql(
            """
SELECT [s].[Region], [s].[Product], [s].[Amount], [s].[Category]
FROM [Sales] AS [s]
WHERE [s].[Amount] > 0
ORDER BY [s].[Region], [s].[Product]
""");
    }

    public override async Task Keyless_entity_final_GroupBy_with_elements(bool async)
    {
        await base.Keyless_entity_final_GroupBy_with_elements(async);

        AssertSql(
            """
SELECT [s].[Region], [s].[Amount], [s].[Category], [s].[Product]
FROM [Sales] AS [s]
ORDER BY [s].[Region]
""");
    }

    public override async Task Keyless_entity_final_GroupBy_with_null_key(bool async)
    {
        await base.Keyless_entity_final_GroupBy_with_null_key(async);

        AssertSql(
            """
SELECT [s].[Category], [s].[Amount], [s].[Product], [s].[Region]
FROM [Sales] AS [s]
ORDER BY [s].[Category]
""");
    }

    public override async Task Keyless_entity_final_GroupBy_with_computed_key(bool async)
    {
        await base.Keyless_entity_final_GroupBy_with_computed_key(async);

        AssertSql(
            """
SELECT [s0].[Key], [s0].[Amount], [s0].[Category], [s0].[Product], [s0].[Region]
FROM (
    SELECT [s].[Amount], [s].[Category], [s].[Product], [s].[Region], [s].[Amount] % 2 AS [Key]
    FROM [Sales] AS [s]
) AS [s0]
ORDER BY [s0].[Key]
""");
    }

    #endregion

    #region 33494

    public override async Task Final_GroupBy_over_set_operation(bool async)
    {
        await base.Final_GroupBy_over_set_operation(async);

        AssertSql(
            """
SELECT [u].[Name], [u].[Id]
FROM (
    SELECT [m].[Id], [m].[Name]
    FROM [Managers] AS [m]
    WHERE [m].[Name] <> N'Cheng'
    UNION ALL
    SELECT [m0].[Id], [m0].[Name]
    FROM [Managers] AS [m0]
    WHERE [m0].[Name] = N'Cheng'
) AS [u]
ORDER BY [u].[Name]
""");
    }

    public override async Task Final_GroupBy_over_Except_with_collection(bool async)
    {
        await base.Final_GroupBy_over_Except_with_collection(async);

        AssertSql(
            """
SELECT [e1].[Name], [e1].[c], [e0].[Id]
FROM (
    SELECT [e].[Name], COUNT(*) AS [c]
    FROM (
        SELECT [m].[Id], [m].[Name]
        FROM [Companies] AS [c]
        INNER JOIN [Managers] AS [m] ON [c].[ManagerId] = [m].[Id]
        EXCEPT
        SELECT [m0].[Id], [m0].[Name]
        FROM [Managers] AS [m0]
        WHERE [m0].[Name] = N'Cheng'
    ) AS [e]
    GROUP BY [e].[Name]
) AS [e1]
LEFT JOIN (
    SELECT [m1].[Id], [m1].[Name]
    FROM [Companies] AS [c0]
    INNER JOIN [Managers] AS [m1] ON [c0].[ManagerId] = [m1].[Id]
    EXCEPT
    SELECT [m2].[Id], [m2].[Name]
    FROM [Managers] AS [m2]
    WHERE [m2].[Name] = N'Cheng'
) AS [e0] ON [e1].[Name] = [e0].[Name]
ORDER BY [e1].[Name]
""");
    }

    public override async Task Final_GroupBy_over_Concat_with_collection_throws(bool async)
    {
        await base.Final_GroupBy_over_Concat_with_collection_throws(async);

        AssertSql();
    }

    #endregion

    #region 39366

    public override async Task GroupBy_value_converted_reference_type_key_with_elements_and_aggregate(bool async)
    {
        await base.GroupBy_value_converted_reference_type_key_with_elements_and_aggregate(async);

        AssertSql(
            """
SELECT [p1].[Tag], [p0].[Id], [p1].[c]
FROM (
    SELECT [p].[Tag], COUNT(*) AS [c]
    FROM [Posts] AS [p]
    GROUP BY [p].[Tag]
) AS [p1]
LEFT JOIN [Posts] AS [p0] ON [p1].[Tag] = [p0].[Tag]
ORDER BY [p1].[Tag]
""");
    }

    public override async Task Union_value_converted_reference_type_with_collection(bool async)
    {
        await base.Union_value_converted_reference_type_with_collection(async);

        AssertSql(
            """
SELECT [u].[Tag], [p1].[Id]
FROM (
    SELECT [p].[Tag]
    FROM [Posts] AS [p]
    WHERE [p].[Id] < 3
    UNION
    SELECT [p0].[Tag]
    FROM [Posts] AS [p0]
    WHERE [p0].[Id] > 1
) AS [u]
LEFT JOIN [Posts] AS [p1] ON [u].[Tag] = [p1].[Tag]
ORDER BY [u].[Tag]
""");
    }

    public override async Task Union_entity_with_value_converted_key_with_collection(bool async)
    {
        await base.Union_entity_with_value_converted_key_with_collection(async);

        AssertSql(
            """
SELECT [u].[Name], [u].[Id], [p].[Id]
FROM (
    SELECT [b].[Id], [b].[Name]
    FROM [Blogs] AS [b]
    WHERE [b].[Name] = N'efcore'
    UNION
    SELECT [b0].[Id], [b0].[Name]
    FROM [Blogs] AS [b0]
    WHERE [b0].[Name] = N'linq'
) AS [u]
LEFT JOIN [Post] AS [p] ON [u].[Id] = [p].[BlogId]
ORDER BY [u].[Id]
""");
    }

    public override async Task Union_entity_with_value_converted_key_with_split_collection(bool async)
    {
        await base.Union_entity_with_value_converted_key_with_split_collection(async);

        AssertSql(
            """
SELECT [u].[Name], [u].[Id]
FROM (
    SELECT [b].[Id], [b].[Name]
    FROM [Blogs] AS [b]
    WHERE [b].[Name] = N'efcore'
    UNION
    SELECT [b0].[Id], [b0].[Name]
    FROM [Blogs] AS [b0]
    WHERE [b0].[Name] = N'linq'
) AS [u]
ORDER BY [u].[Id]
""",
            //
            """
SELECT [p1].[Id], [u].[Id]
FROM (
    SELECT [b].[Id], [b].[Name]
    FROM [Blogs] AS [b]
    WHERE [b].[Name] = N'efcore'
    UNION
    SELECT [b0].[Id], [b0].[Name]
    FROM [Blogs] AS [b0]
    WHERE [b0].[Name] = N'linq'
) AS [u]
INNER JOIN [Post] AS [p1] ON [u].[Id] = [p1].[BlogId]
ORDER BY [u].[Id]
""");
    }

    public override async Task Distinct_value_converted_reference_type_with_collection(bool async)
    {
        await base.Distinct_value_converted_reference_type_with_collection(async);

        AssertSql(
            """
SELECT [p0].[Tag], [p1].[Id]
FROM (
    SELECT DISTINCT [p].[Tag]
    FROM [Posts] AS [p]
) AS [p0]
LEFT JOIN [Posts] AS [p1] ON [p0].[Tag] = [p1].[Tag]
ORDER BY [p0].[Tag]
""");
    }

    public override async Task Distinct_value_converted_string_with_nondeterministic_write_with_collection(bool async)
    {
        await base.Distinct_value_converted_string_with_nondeterministic_write_with_collection(async);

        AssertSql(
            """
SELECT [p0].[Tag], [p1].[Id]
FROM (
    SELECT DISTINCT [p].[Tag]
    FROM [Posts] AS [p]
) AS [p0]
LEFT JOIN [Posts] AS [p1] ON [p0].[Tag] = [p1].[Tag]
ORDER BY [p0].[Tag]
""");
    }

    public override async Task Final_GroupBy_value_converted_key_read_as_same_value_from_different_database_values(bool async)
    {
        await base.Final_GroupBy_value_converted_key_read_as_same_value_from_different_database_values(async);

        AssertSql(
            """
SELECT [i].[Number], [i].[Id]
FROM [Items] AS [i]
ORDER BY [i].[Number]
""");
    }

    public override async Task Distinct_complex_type_with_value_converted_reference_type_with_collection(bool async)
    {
        await base.Distinct_complex_type_with_value_converted_reference_type_with_collection(async);

        AssertSql(
            """
SELECT [p0].[Details_Rating], [p0].[Details_Tag], [p1].[Id]
FROM (
    SELECT DISTINCT [p].[Details_Rating], [p].[Details_Tag]
    FROM [Posts] AS [p]
) AS [p0]
LEFT JOIN [Posts] AS [p1] ON [p0].[Details_Tag] = [p1].[Details_Tag]
ORDER BY [p0].[Details_Rating], [p0].[Details_Tag]
""");
    }

    public override async Task Distinct_complex_type_with_value_converted_reference_type_with_split_collection(bool async)
    {
        await base.Distinct_complex_type_with_value_converted_reference_type_with_split_collection(async);

        AssertSql(
            """
SELECT [p0].[Details_Rating], [p0].[Details_Tag]
FROM (
    SELECT DISTINCT [p].[Details_Rating], [p].[Details_Tag]
    FROM [Posts] AS [p]
) AS [p0]
ORDER BY [p0].[Details_Rating], [p0].[Details_Tag]
""",
            //
            """
SELECT [p3].[Id], [p0].[Details_Rating], [p0].[Details_Tag]
FROM (
    SELECT DISTINCT [p].[Details_Rating], [p].[Details_Tag]
    FROM [Posts] AS [p]
) AS [p0]
INNER JOIN [Posts] AS [p3] ON [p0].[Details_Tag] = [p3].[Details_Tag]
ORDER BY [p0].[Details_Rating], [p0].[Details_Tag]
""");
    }

    public override async Task Distinct_value_converted_object_with_collection(bool async)
    {
        await base.Distinct_value_converted_object_with_collection(async);

        AssertSql(
            """
SELECT [p0].[Tag], [p1].[Id]
FROM (
    SELECT DISTINCT [p].[Tag]
    FROM [Posts] AS [p]
) AS [p0]
LEFT JOIN [Posts] AS [p1] ON [p0].[Tag] = [p1].[Tag]
ORDER BY [p0].[Tag]
""");
    }

    public override async Task Distinct_primitive_collection_with_collection(bool async)
    {
        await base.Distinct_primitive_collection_with_collection(async);

        AssertSql(
            """
SELECT [p0].[Tags], [p1].[Id]
FROM (
    SELECT DISTINCT [p].[Tags]
    FROM [Posts] AS [p]
) AS [p0]
LEFT JOIN [Posts] AS [p1] ON [p0].[Tags] = [p1].[Tags]
ORDER BY [p0].[Tags]
""");
    }

    #endregion

    #region 30233

    public override async Task Sum_over_property_with_value_converter_that_converts_nulls(bool async)
    {
        await base.Sum_over_property_with_value_converter_that_converts_nulls(async);

        AssertSql(
            """
SELECT [e].[Group] AS [Key], COALESCE(SUM([e].[LongValue]), CAST(0 AS bigint)) AS [SumLong], COALESCE(SUM([e].[DecimalValue]), 0.0) AS [SumDecimal]
FROM [Entity] AS [e]
GROUP BY [e].[Group]
ORDER BY [e].[Group]
""");
    }

    #endregion

    #region 29240

    public override async Task GroupBy_nullable_key_Select_First_ordered_by_date(bool async)
    {
        await base.GroupBy_nullable_key_Select_First_ordered_by_date(async);

        AssertSql(
            """
SELECT [c0].[Id], [c0].[CreationDateTime], [c0].[GroupId]
FROM (
    SELECT [c].[Id], [c].[CreationDateTime], [c].[GroupId], ROW_NUMBER() OVER(PARTITION BY [c].[GroupId] ORDER BY [c].[CreationDateTime] DESC) AS [row]
    FROM [Categories] AS [c]
) AS [c0]
WHERE [c0].[row] <= 1
""");
    }

    public override async Task GroupBy_nullable_key_Select_First_ordered_with_owned_types(bool async)
    {
        await base.GroupBy_nullable_key_Select_First_ordered_with_owned_types(async);

        AssertSql(
            """
SELECT [p0].[Id], [p0].[GroupId], [p0].[Rank], [p0].[c], [p0].[Details_Description]
FROM (
    SELECT [p].[Id], [p].[GroupId], [p].[Rank], [p].[Tags] AS [c], ROW_NUMBER() OVER(PARTITION BY [p].[GroupId] ORDER BY [p].[Rank] DESC) AS [row], [p].[Details_Description]
    FROM [Products] AS [p]
) AS [p0]
WHERE [p0].[row] <= 1
""");
    }

    public override async Task GroupBy_Select_First_ordered_with_owned_types_then_DefaultIfEmpty(bool async)
    {
        await base.GroupBy_Select_First_ordered_with_owned_types_then_DefaultIfEmpty(async);

        AssertSql(
            """
SELECT [p3].[Id], [p3].[GroupId], [p3].[Rank], [p3].[c], [p3].[Details_Description]
FROM (
    SELECT 1 AS empty
) AS [e]
LEFT JOIN (
    SELECT [p].[GroupId]
    FROM [Products] AS [p]
    WHERE [p].[Rank] > 1
    GROUP BY [p].[GroupId]
) AS [p1] ON 1 = 1
LEFT JOIN (
    SELECT [p2].[Id], [p2].[GroupId], [p2].[Rank], [p2].[c] AS [c], [p2].[Details_Description]
    FROM (
        SELECT [p0].[Id], [p0].[GroupId], [p0].[Rank], [p0].[Tags] AS [c], [p0].[Details_Description], ROW_NUMBER() OVER(PARTITION BY [p0].[GroupId] ORDER BY [p0].[Rank] DESC) AS [row]
        FROM [Products] AS [p0]
        WHERE [p0].[Rank] > 1
    ) AS [p2]
    WHERE [p2].[row] <= 1
) AS [p3] ON [p1].[GroupId] = [p3].[GroupId] OR ([p1].[GroupId] IS NULL AND [p3].[GroupId] IS NULL)
""");
    }

    #endregion

    #region 33061

    public override async Task Select_concat_on_string()
    {
        await base.Select_concat_on_string();

        AssertSql(
            """
SELECT [c].[CityName]
FROM [Cities] AS [c]
ORDER BY [c].[CityId]
""",
            //
            """
SELECT [c].[CityName]
FROM [Cities] AS [c]
ORDER BY [c].[CityId]
""");
    }

    #endregion

    #region 33061

    public override async Task Primitive_collection_hashset_parameter_is_client_eval(bool async)
    {
        await base.Primitive_collection_hashset_parameter_is_client_eval(async);

        AssertSql(
            """
SELECT [e].[Id]
FROM [Entities] AS [e]
""",
            //
            """
SELECT [e].[Id]
FROM [Entities] AS [e]
""");
    }

    public override async Task Count_over_collection_of_nested_projection_with_conditional_null(bool async)
    {
        await base.Count_over_collection_of_nested_projection_with_conditional_null(async);

        AssertSql(
            """
SELECT CASE
    WHEN [e0].[ID] IS NULL THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END, [e].[ID], [t].[ID]
FROM [Entities] AS [e]
LEFT JOIN [EntityType] AS [e0] ON [e].[TypeID] = [e0].[ID]
LEFT JOIN [Tag] AS [t] ON [e0].[ID] = [t].[EntityTypeID]
ORDER BY [e].[ID]
""");
    }

    public override async Task Count_over_collection_of_nested_projection_with_conditional_null_on_false_side(bool async)
    {
        await base.Count_over_collection_of_nested_projection_with_conditional_null_on_false_side(async);

        AssertSql(
            """
SELECT CASE
    WHEN [e0].[ID] IS NOT NULL THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END, [e].[ID], [t].[ID]
FROM [Entities] AS [e]
LEFT JOIN [EntityType] AS [e0] ON [e].[TypeID] = [e0].[ID]
LEFT JOIN [Tag] AS [t] ON [e0].[ID] = [t].[EntityTypeID]
ORDER BY [e].[ID]
""");
    }

    #endregion

    #region 26940

    [Fact]
    public async Task Count_with_not_null_predicate_over_large_object_column_type_in_any_case()
    {
        var contextFactory = await InitializeNonSharedTest<Context26940>(seed: c => c.SeedAsync());

        using var context = contextFactory.CreateDbContext();
        var result = context.Entities
            .GroupBy(e => e.GroupKey)
            .Select(g => new
            {
                Text = g.Count(e => e.Text != null),
                Ntext = g.LongCount(e => e.Ntext != null),
                Image = g.Count(e => e.Image != null)
            })
            .Single();

        Assert.Equal(1, result.Text);
        Assert.Equal(1, result.Ntext);
        Assert.Equal(1, result.Image);

        AssertSql(
            """
SELECT TOP(2) COUNT(CASE
    WHEN [e].[Text] IS NOT NULL THEN 1
END) AS [Text], COUNT_BIG(CASE
    WHEN [e].[Ntext] IS NOT NULL THEN 1
END) AS [Ntext], COUNT(CASE
    WHEN [e].[Image] IS NOT NULL THEN 1
END) AS [Image]
FROM [Entities] AS [e]
GROUP BY [e].[GroupKey]
""");
    }

    protected class Context26940(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Entity26940> Entities { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Entity26940>(
                b =>
                {
                    b.Property(e => e.Text).HasColumnType("Text");
                    b.Property(e => e.Ntext).HasColumnType("NTEXT");
                    b.Property(e => e.Image).HasColumnType("[image]");
                });

        public Task SeedAsync()
        {
            AddRange(
                new Entity26940 { GroupKey = 1, Text = "A", Ntext = "B", Image = [1] },
                new Entity26940 { GroupKey = 1 });

            return SaveChangesAsync();
        }
    }

    protected class Entity26940
    {
        public int Id { get; set; }
        public int GroupKey { get; set; }
        public string? Text { get; set; }
        public string? Ntext { get; set; }
        public byte[]? Image { get; set; }
    }

    #endregion

    #region 35436

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public virtual async Task DateTime_Ticks_matches_client_for_all_store_types(bool upperCase)
    {
        var contextFactory = await InitializeNonSharedTest<Context35436>(
            onModelCreating: b =>
            {
                if (upperCase)
                {
                    foreach (var property in b.Entity<Dates35436>().Metadata.GetProperties())
                    {
                        if (property.GetColumnType() is { } storeType)
                        {
                            property.SetColumnType(storeType.ToUpperInvariant());
                        }
                    }
                }
            },
            seed: c => c.SeedAsync());
        using var context = contextFactory.CreateDbContext();

        var expected = context.Dates.AsNoTracking().OrderBy(d => d.Id).ToList()
            .Select(d => new
            {
                d.Id,
                DateTime2_7 = d.DateTime2_7.Ticks,
                DateTime2_3 = d.DateTime2_3.Ticks,
                DateTime2_0 = d.DateTime2_0.Ticks,
                DateTime = d.DateTime.Ticks,
                SmallDateTime = d.SmallDateTime.Ticks,
                Date = d.Date.Ticks
            })
            .ToList();

        ClearLog();

        var actual = await context.Dates.OrderBy(d => d.Id)
            .Select(d => new
            {
                d.Id,
                DateTime2_7 = d.DateTime2_7.Ticks,
                DateTime2_3 = d.DateTime2_3.Ticks,
                DateTime2_0 = d.DateTime2_0.Ticks,
                DateTime = d.DateTime.Ticks,
                SmallDateTime = d.SmallDateTime.Ticks,
                Date = d.Date.Ticks
            })
            .ToListAsync();

        Assert.Equal(expected, actual);

        AssertSql(
            """
SELECT [d].[Id], CAST(DATEDIFF(day, '0001-01-01T00:00:00.0000000', [d].[DateTime2_7]) AS bigint) * CAST(864000000000 AS bigint) + CAST(DATEDIFF(second, CONVERT(date, [d].[DateTime2_7]), [d].[DateTime2_7]) AS bigint) * CAST(10000000 AS bigint) + CAST(DATEPART(nanosecond, [d].[DateTime2_7]) / 100 AS bigint) AS [DateTime2_7], CAST(DATEDIFF(day, '0001-01-01T00:00:00.0000000', [d].[DateTime2_3]) AS bigint) * CAST(864000000000 AS bigint) + CAST(DATEDIFF(second, CONVERT(date, [d].[DateTime2_3]), [d].[DateTime2_3]) AS bigint) * CAST(10000000 AS bigint) + CAST(DATEPART(nanosecond, [d].[DateTime2_3]) / 100 AS bigint) AS [DateTime2_3], CAST(DATEDIFF(day, '0001-01-01T00:00:00.0000000', [d].[DateTime2_0]) AS bigint) * CAST(864000000000 AS bigint) + CAST(DATEDIFF(second, CONVERT(date, [d].[DateTime2_0]), [d].[DateTime2_0]) AS bigint) * CAST(10000000 AS bigint) + CAST(DATEPART(nanosecond, [d].[DateTime2_0]) / 100 AS bigint) AS [DateTime2_0], CAST(DATEDIFF(day, '0001-01-01T00:00:00.0000000', [d].[DateTime]) AS bigint) * CAST(864000000000 AS bigint) + CAST(DATEDIFF(second, CONVERT(date, [d].[DateTime]), [d].[DateTime]) AS bigint) * CAST(10000000 AS bigint) + CAST(((DATEPART(nanosecond, [d].[DateTime]) + 500000) / 1000000) * 10000 AS bigint) AS [DateTime], CAST(DATEDIFF(day, '0001-01-01T00:00:00.0000000', [d].[SmallDateTime]) AS bigint) * CAST(864000000000 AS bigint) + CAST(DATEDIFF(second, CONVERT(date, [d].[SmallDateTime]), [d].[SmallDateTime]) AS bigint) * CAST(10000000 AS bigint) AS [SmallDateTime], CAST(DATEDIFF(day, '0001-01-01T00:00:00.0000000', [d].[Date]) AS bigint) * CAST(864000000000 AS bigint) AS [Date]
FROM [Dates] AS [d]
ORDER BY [d].[Id]
""");
    }

    [Fact]
    public virtual async Task DateTime_Ticks_on_parameter()
    {
        var contextFactory = await InitializeNonSharedTest<Context35436>(seed: c => c.SeedAsync());
        using var context = contextFactory.CreateDbContext();
        var dateTime = new DateTime(1998, 5, 4, 15, 30, 10, 123, 456).AddTicks(4);

        var ids = await context.Dates
            .Where(d => EF.Parameter(dateTime).Ticks == d.DateTime2_7.Ticks)
            .Select(d => d.Id)
            .ToListAsync();

        Assert.Equal([3], ids);

        AssertSql(
            """
@dateTime='1998-05-04T15:30:10.1234564'

SELECT [d].[Id]
FROM [Dates] AS [d]
WHERE CAST(DATEDIFF(day, '0001-01-01T00:00:00.0000000', @dateTime) AS bigint) * CAST(864000000000 AS bigint) + CAST(DATEDIFF(second, CONVERT(date, @dateTime), @dateTime) AS bigint) * CAST(10000000 AS bigint) + CAST(DATEPART(nanosecond, @dateTime) / 100 AS bigint) = CAST(DATEDIFF(day, '0001-01-01T00:00:00.0000000', [d].[DateTime2_7]) AS bigint) * CAST(864000000000 AS bigint) + CAST(DATEDIFF(second, CONVERT(date, [d].[DateTime2_7]), [d].[DateTime2_7]) AS bigint) * CAST(10000000 AS bigint) + CAST(DATEPART(nanosecond, [d].[DateTime2_7]) / 100 AS bigint)
""");
    }

    [Fact]
    public virtual async Task DateTime_Ticks_on_nullable_column()
    {
        var contextFactory = await InitializeNonSharedTest<Context35436>(seed: c => c.SeedAsync());
        using var context = contextFactory.CreateDbContext();

        var expected = context.Dates.AsNoTracking().OrderBy(d => d.Id).ToList()
            .Select(d => d.Nullable.HasValue ? d.Nullable.Value.Ticks : (long?)null)
            .ToList();

        var ticks = expected[2];

        ClearLog();

        var actual = await context.Dates.OrderBy(d => d.Id)
            .Select(d => d.Nullable.HasValue ? d.Nullable.Value.Ticks : (long?)null)
            .ToListAsync();
        var filtered = await context.Dates
            .Where(d => d.Nullable!.Value.Ticks == ticks)
            .Select(d => d.Id)
            .ToListAsync();

        Assert.Equal(expected, actual);
        Assert.Equal([3], filtered);

        AssertSql(
            """
SELECT CAST(DATEDIFF(day, '0001-01-01T00:00:00.0000000', [d].[Nullable]) AS bigint) * CAST(864000000000 AS bigint) + CAST(DATEDIFF(second, CONVERT(date, [d].[Nullable]), [d].[Nullable]) AS bigint) * CAST(10000000 AS bigint) + CAST(DATEPART(nanosecond, [d].[Nullable]) / 100 AS bigint)
FROM [Dates] AS [d]
ORDER BY [d].[Id]
""",
            //
            """
@ticks='630298926101234564' (Nullable = true)

SELECT [d].[Id]
FROM [Dates] AS [d]
WHERE CAST(DATEDIFF(day, '0001-01-01T00:00:00.0000000', [d].[Nullable]) AS bigint) * CAST(864000000000 AS bigint) + CAST(DATEDIFF(second, CONVERT(date, [d].[Nullable]), [d].[Nullable]) AS bigint) * CAST(10000000 AS bigint) + CAST(DATEPART(nanosecond, [d].[Nullable]) / 100 AS bigint) = @ticks
""");
    }

    [Fact]
    public virtual async Task DateTime_Ticks_on_datetime_matches_client_for_every_millisecond()
    {
        var contextFactory = await InitializeNonSharedTest<Context35436>(seed: c => c.SeedEveryMillisecondAsync());
        using var context = contextFactory.CreateDbContext();

        var expected = context.Dates.AsNoTracking().OrderBy(d => d.Id).ToList()
            .Select(d => d.DateTime.Ticks)
            .ToList();
        var actual = await context.Dates.OrderBy(d => d.Id).Select(d => d.DateTime.Ticks).ToListAsync();

        Assert.Equal(1000, actual.Count);
        Assert.Equal(expected, actual);
    }

    [Fact]
    public virtual async Task DateTime_Ticks_is_not_translated_over_a_complex_expression()
    {
        var contextFactory = await InitializeNonSharedTest<Context35436>();
        using var context = contextFactory.CreateDbContext();

        var message = (await Assert.ThrowsAsync<InvalidOperationException>(
            () => context.Dates.Where(d => d.DateTime2_7.AddDays(1).Ticks > 0).ToListAsync())).Message;

        Assert.Equal(
            CoreStrings.TranslationFailed(
                @"DbSet<Dates35436>()    .Where(d => d.DateTime2_7.AddDays(1).Ticks > 0)"),
            message.Replace("\r", "").Replace("\n", ""));
    }

    protected class Context35436(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Dates35436> Dates { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Dates35436>(
                b =>
                {
                    b.Property(e => e.Id).ValueGeneratedNever();
                    b.Property(e => e.DateTime2_7).HasColumnType("datetime2(7)");
                    b.Property(e => e.DateTime2_3).HasColumnType("datetime2(3)");
                    b.Property(e => e.DateTime2_0).HasColumnType("datetime2(0)");
                    b.Property(e => e.DateTime).HasColumnType("datetime");
                    b.Property(e => e.SmallDateTime).HasColumnType("smalldatetime");
                    b.Property(e => e.Date).HasColumnType("date");
                });

        public Task SeedAsync()
        {
            AddRange(
                new Dates35436
                {
                    Id = 1,
                    DateTime2_7 = DateTime.MinValue,
                    DateTime2_3 = DateTime.MinValue,
                    DateTime2_0 = DateTime.MinValue,
                    DateTime = new DateTime(1753, 1, 1),
                    SmallDateTime = new DateTime(1900, 1, 1),
                    Date = DateTime.MinValue,
                    Nullable = null
                },
                new Dates35436
                {
                    Id = 2,
                    DateTime2_7 = DateTime.MaxValue,
                    DateTime2_3 = new DateTime(9999, 12, 31, 23, 59, 59, 999),
                    DateTime2_0 = new DateTime(9999, 12, 31, 23, 59, 59),
                    DateTime = new DateTime(9999, 12, 31, 23, 59, 59, 997),
                    SmallDateTime = new DateTime(2079, 6, 6, 23, 59, 0),
                    Date = new DateTime(9999, 12, 31),
                    Nullable = DateTime.MaxValue
                },
                new Dates35436
                {
                    Id = 3,
                    DateTime2_7 = new DateTime(1998, 5, 4, 15, 30, 10, 123, 456).AddTicks(4),
                    DateTime2_3 = new DateTime(1998, 5, 4, 15, 30, 10, 123),
                    DateTime2_0 = new DateTime(1998, 5, 4, 15, 30, 10),
                    // datetime stores 1/300 s: .007 is stored as 2/300 s, which SQL Server reports as 6666666 ns
                    DateTime = new DateTime(1998, 5, 4, 15, 30, 10, 7),
                    SmallDateTime = new DateTime(1998, 5, 4, 15, 30, 0),
                    Date = new DateTime(1998, 5, 4),
                    Nullable = new DateTime(1998, 5, 4, 15, 30, 10, 123, 456).AddTicks(4)
                },
                new Dates35436
                {
                    Id = 4,
                    DateTime2_7 = new DateTime(2000, 1, 1, 23, 59, 59).AddTicks(1),
                    DateTime2_3 = new DateTime(2000, 1, 1, 0, 0, 0, 1),
                    DateTime2_0 = new DateTime(2000, 1, 1, 23, 59, 59),
                    DateTime = new DateTime(2000, 1, 1, 23, 59, 59, 3),
                    SmallDateTime = new DateTime(2000, 1, 1, 23, 59, 0),
                    Date = new DateTime(2000, 1, 1)
                });

            return SaveChangesAsync();
        }

        // Every millisecond of the last second of a day, including those that datetime rounds to the next day.
        public Task SeedEveryMillisecondAsync()
        {
            for (var i = 0; i < 1000; i++)
            {
                Add(
                    new Dates35436
                    {
                        Id = i + 1,
                        DateTime = new DateTime(2000, 1, 1, 23, 59, 59).AddMilliseconds(i),
                        SmallDateTime = new DateTime(2000, 1, 1)
                    });
            }

            return SaveChangesAsync();
        }
    }

    protected class Dates35436
    {
        public int Id { get; set; }
        public DateTime DateTime2_7 { get; set; }
        public DateTime DateTime2_3 { get; set; }
        public DateTime DateTime2_0 { get; set; }
        public DateTime DateTime { get; set; }
        public DateTime SmallDateTime { get; set; }
        public DateTime Date { get; set; }
        public DateTime? Nullable { get; set; }
    }

    #endregion

    #region 37532

    [Theory, InlineData(false), InlineData(true)]
    public virtual async Task Empty_grouping_set_is_filtered_where_it_returns_row_for_empty_source(bool seeded)
    {
        var contextFactory = await InitializeNonSharedTest<Context37532>(
            addServices: s => s.AddScoped<IQueryableMethodTranslatingExpressionVisitorFactory, FilteringVisitorFactory37532>(),
            seed: c =>
            {
                if (seeded)
                {
                    c.AddRange(
                        new Sale37532 { Region = "A", Amount = 1 },
                        new Sale37532 { Region = "A", Amount = 2 },
                        new Sale37532 { Region = "B", Amount = 4 });
                }

                return c.SaveChangesAsync();
            });
        using var context = contextFactory.CreateDbContext();

        var totals = await context.Sales
            .GroupBy(s => new { Region = (string?)s.Region })
            .Concat(context.Sales.GroupBy(s => new { Region = (string?)null }))
            .Select(g => new { g.Key.Region, Total = g.Sum(s => s.Amount) })
            .ToListAsync();

        Assert.Equal(
            seeded ? [("A", 3), ("B", 4), (null, 7)] : [],
            totals.Select(t => (t.Region, t.Total)).OrderBy(t => t.Region == null).ThenBy(t => t.Region));

        var filteredTotals = await context.Sales
            .GroupBy(s => new { Region = (string?)s.Region })
            .Concat(context.Sales.GroupBy(s => new { Region = (string?)null }))
            .Where(g => g.Sum(s => s.Amount) != 3)
            .Select(g => new { g.Key.Region, Total = g.Sum(s => s.Amount) })
            .ToListAsync();

        Assert.Equal(
            seeded ? [("B", 4), (null, 7)] : [],
            filteredTotals.Select(t => (t.Region, t.Total)).OrderBy(t => t.Region == null).ThenBy(t => t.Region));

        AssertSql(
            """
SELECT [s].[Region], ISNULL(SUM([s].[Amount]), 0) AS [Total]
FROM [Sales] AS [s]
GROUP BY GROUPING SETS (([s].[Region]), ())
HAVING COUNT(*) > 0
""",
            //
            """
SELECT [s].[Region], ISNULL(SUM([s].[Amount]), 0) AS [Total]
FROM [Sales] AS [s]
GROUP BY GROUPING SETS (([s].[Region]), ())
HAVING COUNT(*) > 0 AND ISNULL(SUM([s].[Amount]), 0) <> 3
""");
    }

    protected class Context37532(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Sale37532> Sales { get; set; } = null!;
    }

    protected class Sale37532
    {
        public int Id { get; set; }
        public string Region { get; set; } = "";
        public int Amount { get; set; }
    }

    private sealed class FilteringVisitorFactory37532(
        QueryableMethodTranslatingExpressionVisitorDependencies dependencies,
        RelationalQueryableMethodTranslatingExpressionVisitorDependencies relationalDependencies,
        ISqlServerSingletonOptions sqlServerSingletonOptions,
        ISqlGenerationHelper sqlGenerationHelper) : IQueryableMethodTranslatingExpressionVisitorFactory
    {
        public QueryableMethodTranslatingExpressionVisitor Create(QueryCompilationContext queryCompilationContext)
            => new FilteringVisitor37532(
                dependencies, relationalDependencies, (SqlServerQueryCompilationContext)queryCompilationContext,
                sqlServerSingletonOptions, sqlGenerationHelper);
    }

    // SQL Server doesn't return the row, so this only shows that the filter is there and leaves the other rows alone.
    private sealed class FilteringVisitor37532(
        QueryableMethodTranslatingExpressionVisitorDependencies dependencies,
        RelationalQueryableMethodTranslatingExpressionVisitorDependencies relationalDependencies,
        SqlServerQueryCompilationContext queryCompilationContext,
        ISqlServerSingletonOptions sqlServerSingletonOptions,
        ISqlGenerationHelper sqlGenerationHelper)
        : SqlServerQueryableMethodTranslatingExpressionVisitor(
            dependencies, relationalDependencies, queryCompilationContext, sqlServerSingletonOptions, sqlGenerationHelper)
    {
        protected override bool EmptyGroupingSetReturnsRowForEmptySource
            => true;
    }

    #endregion

    #region 39310

    public override async Task FirstOrDefault_on_collection_navigation_with_filtered_unique_index_issues_warning()
    {
        await base.FirstOrDefault_on_collection_navigation_with_filtered_unique_index_issues_warning();

        AssertSql();
    }

    public override async Task FirstOrDefault_on_collection_navigation_with_composite_filtered_unique_index_issues_warning()
    {
        await base.FirstOrDefault_on_collection_navigation_with_composite_filtered_unique_index_issues_warning();

        AssertSql();
    }

    public override async Task FirstOrDefault_on_collection_navigation_with_unique_index_on_nullable_foreign_key_doesnt_issue_warning()
    {
        await base.FirstOrDefault_on_collection_navigation_with_unique_index_on_nullable_foreign_key_doesnt_issue_warning();

        AssertSql(
            """
SELECT (
    SELECT TOP(1) [o].[Name]
    FROM [Orders] AS [o]
    WHERE [c].[Id] = [o].[NullableCustomerId])
FROM [Customers] AS [c]
ORDER BY [c].[Id]
""",
            //
            """
SELECT (
    SELECT TOP(1) [c0].[Name]
    FROM [CompositeOrders] AS [c0]
    WHERE [c].[Key1] = [c0].[NullableCustomerKey1] AND [c].[Key2] = [c0].[nullable_customer_key_2])
FROM [CompositeCustomers] AS [c]
ORDER BY [c].[Key1]
""");
    }

    // SQL Server returns the filter of an existing index in parentheses, and that is what scaffolding generates.
    [Theory]
    [InlineData("[NullableCustomerId] IS NOT NULL")]
    [InlineData("([NullableCustomerId] IS NOT NULL)")]
    public virtual async Task FirstOrDefault_on_collection_navigation_with_null_excluding_filtered_unique_index_doesnt_issue_warning(
        string filter)
    {
        var contextFactory = await InitializeNonSharedTest<Context39310>(
            onModelCreating: mb => mb.Entity<Context39310.Order>().HasIndex(o => o.NullableCustomerId).IsUnique().HasFilter(filter),
            seed: Seed39310);
        using var context = contextFactory.CreateDbContext();
        ClearLog();

        Assert.Equal<string?>(
            ["Active", null],
            context.Customers.OrderBy(c => c.Id).Select(c => c.NullableOrders.FirstOrDefault()!.Name).ToList());

        AssertSql(
            """
SELECT (
    SELECT TOP(1) [o].[Name]
    FROM [Orders] AS [o]
    WHERE [c].[Id] = [o].[NullableCustomerId])
FROM [Customers] AS [c]
ORDER BY [c].[Id]
""");
    }

    [Fact]
    public virtual async Task FirstOrDefault_on_collection_navigation_with_composite_null_excluding_filtered_index_doesnt_issue_warning()
    {
        var contextFactory = await InitializeNonSharedTest<Context39310>(
            onModelCreating: mb => mb.Entity<Context39310.CompositeOrder>()
                .HasIndex(o => new { o.NullableCustomerKey1, o.NullableCustomerKey2 })
                .IsUnique()
                .HasFilter("[NullableCustomerKey1] IS NOT NULL AND [nullable_customer_key_2] IS NOT NULL"),
            seed: Seed39310);
        using var context = contextFactory.CreateDbContext();
        ClearLog();

        Assert.Equal(
            ["Active", null],
            context.CompositeCustomers
                .OrderBy(c => c.Key1)
                .Select(c => c.NullableOrders.Select(o => o.Name).FirstOrDefault())
                .ToList());

        AssertSql(
            """
SELECT (
    SELECT TOP(1) [c0].[Name]
    FROM [CompositeOrders] AS [c0]
    WHERE [c].[Key1] = [c0].[NullableCustomerKey1] AND [c].[Key2] = [c0].[nullable_customer_key_2])
FROM [CompositeCustomers] AS [c]
ORDER BY [c].[Key1]
""");
    }

    // The filter also excludes the inactive orders, which can match the correlation.
    [Fact]
    public virtual async Task FirstOrDefault_on_collection_navigation_with_filtered_unique_index_also_excluding_nulls_issues_warning()
    {
        var contextFactory = await InitializeNonSharedTest<Context39310>(
            onModelCreating: mb => mb.Entity<Context39310.Order>()
                .HasIndex(o => o.NullableCustomerId)
                .IsUnique()
                .HasFilter("[NullableCustomerId] IS NOT NULL AND [IsActive] = CAST(1 AS bit)"),
            seed: async context =>
            {
                await Seed39310(context);

                context.Orders.AddRange(
                    new Context39310.Order { Name = "Inactive3", CustomerId = 2, NullableCustomerId = 2 },
                    new Context39310.Order { Name = "Inactive4", CustomerId = 2, NullableCustomerId = 2 });
                await context.SaveChangesAsync();
            });
        using var context = contextFactory.CreateDbContext();

        Assert.Equal(
            ["Inactive3", "Inactive4"],
            context.Customers
                .Where(c => c.Id == 2)
                .SelectMany(c => c.NullableOrders.Where(o => !o.IsActive))
                .Select(o => o.Name)
                .OrderBy(n => n)
                .ToList());
        ClearLog();

        Assert.Equal(
            CoreStrings.WarningAsErrorTemplate(
                CoreEventId.FirstWithoutOrderByAndFilterWarning,
                CoreResources.LogFirstWithoutOrderByAndFilter(new TestLogger<TestLoggingDefinitions>()).GenerateMessage(),
                "CoreEventId.FirstWithoutOrderByAndFilterWarning"),
            Assert.Throws<InvalidOperationException>(
                () => context.Customers.Select(c => c.NullableOrders.FirstOrDefault()!.Name).ToList()).Message);

        AssertSql();
    }

    // The index is declared on the abstract TPC base type, which isn't mapped to a table, but it's created on the concrete table.
    [Fact]
    public virtual async Task FirstOrDefault_on_collection_navigation_with_null_excluding_filtered_index_on_TPC_base_doesnt_issue_warning()
    {
        var contextFactory = await InitializeNonSharedTest<Context39310Tpc>(
            seed: async context =>
            {
                context.Customers.AddRange(new Context39310Tpc.Customer { Id = 1 }, new Context39310Tpc.Customer { Id = 2 });
                context.Orders.AddRange(
                    new Context39310Tpc.ConcreteOrder { Id = 1, Name = "Assigned", CustomerId = 1 },
                    new Context39310Tpc.ConcreteOrder { Id = 2, Name = "Unassigned1" },
                    new Context39310Tpc.ConcreteOrder { Id = 3, Name = "Unassigned2" });
                await context.SaveChangesAsync();
            });
        using var context = contextFactory.CreateDbContext();
        ClearLog();

        Assert.Equal<string?>(
            ["Assigned", null],
            context.Customers.OrderBy(c => c.Id).Select(c => c.Orders.FirstOrDefault()!.Name).ToList());

        AssertSql(
            """
SELECT (
    SELECT TOP(1) [c0].[Name]
    FROM [ConcreteOrder] AS [c0]
    WHERE [c].[Id] = [c0].[CustomerId])
FROM [Customers] AS [c]
ORDER BY [c].[Id]
""");
    }

    protected class Context39310Tpc(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Customer> Customers
            => Set<Customer>();

        public DbSet<Order> Orders
            => Set<Order>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Customer>().Property(c => c.Id).ValueGeneratedNever();
            modelBuilder.Entity<Order>(
                b =>
                {
                    b.UseTpcMappingStrategy();
                    b.Property(o => o.Id).ValueGeneratedNever();
                    b.HasIndex(o => o.CustomerId).IsUnique().HasFilter("[CustomerId] IS NOT NULL");
                });
            modelBuilder.Entity<ConcreteOrder>();
        }

        public class Customer
        {
            public int Id { get; set; }
            public List<Order> Orders { get; set; } = [];
        }

        public abstract class Order
        {
            public int Id { get; set; }
            public string Name { get; set; } = "";
            public int? CustomerId { get; set; }
        }

        public class ConcreteOrder : Order;
    }

    // The column is shared with a required property, so it isn't nullable, but the filter is the one that the convention generates
    // for the nullable index property.
    [Fact]
    public virtual async Task FirstOrDefault_on_collection_navigation_with_null_excluding_index_on_shared_column_doesnt_issue_warning()
    {
        var contextFactory = await InitializeNonSharedTest<Context39310Sharing>(
            seed: async context =>
            {
                context.Customers.AddRange(new Context39310Sharing.Customer { Id = 1 }, new Context39310Sharing.Customer { Id = 2 });
                context.Rows.Add(
                    new Context39310Sharing.Row
                    {
                        Id = 1,
                        Order = new Context39310Sharing.Order { Name = "Order1", CustomerId = 1 },
                        Detail = new Context39310Sharing.Detail { CustomerNumber = 1 }
                    });
                await context.SaveChangesAsync();
            });
        using var context = contextFactory.CreateDbContext();
        ClearLog();

        Assert.Equal<string?>(
            ["Order1", null],
            context.Customers.OrderBy(c => c.Id).Select(c => c.Orders.FirstOrDefault()!.Name).ToList());

        AssertSql(
            """
SELECT (
    SELECT TOP(1) [r].[Name]
    FROM [Rows] AS [r]
    WHERE [c].[Id] = [r].[CustomerId])
FROM [Customers] AS [c]
ORDER BY [c].[Id]
""");
    }

    protected class Context39310Sharing(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Customer> Customers
            => Set<Customer>();

        public DbSet<Row> Rows
            => Set<Row>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Customer>(
                b =>
                {
                    b.Property(c => c.Id).ValueGeneratedNever();
                    b.HasMany(c => c.Orders).WithOne().HasForeignKey(o => o.CustomerId);
                });
            modelBuilder.Entity<Row>(
                b =>
                {
                    b.ToTable("Rows");
                    b.Property(r => r.Id).ValueGeneratedNever();
                    b.HasOne(r => r.Order).WithOne().HasForeignKey<Order>(o => o.Id);
                    b.Navigation(r => r.Order).IsRequired();
                    b.HasOne(r => r.Detail).WithOne().HasForeignKey<Detail>(d => d.Id);
                    b.Navigation(r => r.Detail).IsRequired();
                });
            modelBuilder.Entity<Order>(
                b =>
                {
                    b.ToTable("Rows");
                    b.Property(o => o.CustomerId).HasColumnName("CustomerId");
                    b.HasIndex(o => o.CustomerId).IsUnique().HasFilter("[CustomerId] IS NOT NULL");
                });
            modelBuilder.Entity<Detail>(
                b =>
                {
                    b.ToTable("Rows");
                    b.Property(d => d.CustomerNumber).HasColumnName("CustomerId");
                });
        }

        public class Customer
        {
            public int Id { get; set; }
            public List<Order> Orders { get; set; } = [];
        }

        public class Row
        {
            public int Id { get; set; }
            public Order Order { get; set; } = null!;
            public Detail Detail { get; set; } = null!;
        }

        public class Order
        {
            public int Id { get; set; }
            public string Name { get; set; } = "";
            public int? CustomerId { get; set; }
        }

        public class Detail
        {
            public int Id { get; set; }
            public int CustomerNumber { get; set; }
        }
    }

    #endregion

    [Fact]
    public virtual void Check_all_tests_overridden()
        => TestHelpers.AssertAllMethodsOverridden(GetType());
}
