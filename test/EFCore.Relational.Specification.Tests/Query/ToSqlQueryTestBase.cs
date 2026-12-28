// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Query;

public abstract class ToSqlQueryTestBase(NonSharedFixture fixture) : NonSharedModelTestBase(fixture), IClassFixture<NonSharedFixture>
{
    protected override string NonSharedStoreName
        => "ToSqlQueryTests";

    [Theory, MemberData(nameof(IsAsyncData))]
    // Issue #27629
    public virtual async Task Entity_type_with_navigation_mapped_to_SqlQuery(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<Context27629>(
            seed: async c =>
            {
                var author = new Author { Name = "Toast", Posts = { new Post { Title = "Sausages of the world!" } } };
                c.Add(author);
                await c.SaveChangesAsync();

                var postStat = new PostStat { Count = 10, Author = author };
                author.PostStat = postStat;
                c.Add(postStat);
                await c.SaveChangesAsync();
            });

        using var context = contextFactory.CreateDbContext();

        var authors = await
            (from o in context.Authors
             select new { Author = o, PostCount = o.PostStat!.Count }).ToListAsync();

        Assert.Single(authors);
        Assert.Equal("Toast", authors[0].Author.Name);
        Assert.Equal(10, authors[0].PostCount);
    }

    protected class Context27629(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Author> Authors
            => Set<Author>();

        public DbSet<Post> Posts
            => Set<Post>();

        public DbSet<PostStat> PostStats
            => Set<PostStat>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Author>(builder =>
            {
                builder.ToTable("Authors");
                builder.Property(o => o.Name).HasMaxLength(50);
            });

            modelBuilder.Entity<Post>(builder =>
            {
                builder.ToTable("Posts");
                builder.Property(o => o.Title).HasMaxLength(50);
                builder.Property(o => o.Content).HasMaxLength(500);

                builder
                    .HasOne(o => o.Author)
                    .WithMany(o => o.Posts)
                    .HasForeignKey(o => o.AuthorId)
                    .OnDelete(DeleteBehavior.ClientCascade);
            });

            modelBuilder.Entity<PostStat>(builder =>
            {
                builder
                    .ToSqlQuery("SELECT * FROM PostStats")
                    .HasKey(o => o.AuthorId);

                builder
                    .HasOne(o => o.Author)
                    .WithOne().HasForeignKey<PostStat>(o => o.AuthorId)
                    .OnDelete(DeleteBehavior.ClientCascade);
            });
        }
    }

    protected class Author
    {
        public long Id { get; set; }
        public string Name { get; set; } = null!;
        public List<Post> Posts { get; } = [];
        public PostStat? PostStat { get; set; }
    }

    protected class Post
    {
        public long Id { get; set; }
        public long AuthorId { get; set; }
        public Author Author { get; set; } = null!;
        public string? Title { get; set; }
        public string? Content { get; set; }
    }

    protected class PostStat
    {
        public long AuthorId { get; set; }
        public Author Author { get; set; } = null!;
        public long? Count { get; set; }
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task FromSql_uses_the_same_owner_key_for_projection_and_owned_navigation_join(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<OwnedRowWithDefiningQueryContext>(
            seed: async context =>
            {
                context.Add(new OwnedRowWithDefiningQueryContext.OwnedRow
                {
                    Details = new OwnedRowWithDefiningQueryContext.OwnedDetails { Value = "owned value" }
                });
                await context.SaveChangesAsync();
            });

        using var context = contextFactory.CreateDbContext();
        ClearLog();

        var query = context.Set<OwnedRowWithDefiningQueryContext.OwnedRow>()
            .FromSqlRaw("SELECT StoredId AS Id FROM OwnedRows")
            .AsNoTracking();
        var rows = async ? await query.ToListAsync() : query.ToList();

        Assert.Equal("owned value", Assert.Single(rows).Details.Value);
    }

    protected class OwnedRowWithDefiningQueryContext(DbContextOptions options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<OwnedRow>(b =>
            {
                b.ToTable("OwnedRows", t => t.Property(r => r.Id).HasColumnName("StoredId"));
                b.ToSqlQuery("SELECT StoredId AS Id FROM OwnedRows");
                b.OwnsOne(r => r.Details, o => o.ToTable("OwnedRows"));
                b.Navigation(r => r.Details).IsRequired();
            });

        public class OwnedRow
        {
            public int Id { get; set; }
            public OwnedDetails Details { get; set; } = null!;
        }

        public class OwnedDetails
        {
            public string Value { get; set; } = null!;
        }
    }

    public void UseTransaction(DatabaseFacade facade, IDbContextTransaction transaction)
        => facade.UseTransaction(transaction.GetDbTransaction());

    protected TestSqlLoggerFactory TestSqlLoggerFactory
        => (TestSqlLoggerFactory)ListLoggerFactory;

    protected void ClearLog()
        => TestSqlLoggerFactory.Clear();
}
