// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Query;

public class FullTextTableQueryTest
{
    private class Post
    {
        public int Id { get; set; }
        public string Text { get; set; } = "";
        public bool IsDeleted { get; set; }
    }

    private class BlogContext : DbContext
    {
        public DbSet<Post> Posts => Set<Post>();

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder.UseSqlServer("Server=localhost;Database=Test;Trusted_Connection=True;TrustServerCertificate=True");

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Post>().HasQueryFilter(p => !p.IsDeleted);
    }

    [Fact]
    public void FreeTextTable_with_query_filter_does_not_generate_filter_with_undeclared_alias()
    {
        using var ctx = new BlogContext();
        var hits = ctx.Posts.FreeTextTable<Post, int>("search");
        var sql = hits.ToQueryString();

        Assert.Contains("FREETEXTTABLE([Posts], *, @p)", sql);
        Assert.DoesNotContain("WHERE", sql);
    }

    [Fact]
    public void ContainsTable_with_query_filter_does_not_generate_filter_with_undeclared_alias()
    {
        using var ctx = new BlogContext();
        var hits = ctx.Posts.ContainsTable<Post, int>("search");
        var sql = hits.ToQueryString();

        Assert.Contains("CONTAINSTABLE([Posts], *, @p)", sql);
        Assert.DoesNotContain("WHERE", sql);
    }

    [Fact]
    public void FreeTextTable_joined_with_filtered_entity_retains_filter_only_on_entity()
    {
        using var ctx = new BlogContext();
        var query = from hit in ctx.Posts.FreeTextTable<Post, int>("search")
                    join post in ctx.Posts on hit.Key equals post.Id
                    select new { post.Id, hit.Rank };
        var sql = query.ToQueryString();

        Assert.Contains("FREETEXTTABLE([Posts], *, @p)", sql);
        Assert.DoesNotContain("WHERE [p].[IsDeleted]", sql);
        Assert.Contains("[IsDeleted] = CAST(0 AS bit)", sql);
    }

    private class SpecialPost : Post
    {
        public string? Extra { get; set; }
    }

    private class TphBlogContext : DbContext
    {
        public DbSet<Post> Posts => Set<Post>();
        public DbSet<SpecialPost> SpecialPosts => Set<SpecialPost>();

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder.UseSqlServer("Server=localhost;Database=Test;Trusted_Connection=True;TrustServerCertificate=True");
    }

    [Fact]
    public void FreeTextTable_on_tph_derived_type_is_not_translated()
    {
        using var ctx = new TphBlogContext();
        Assert.Throws<InvalidOperationException>(
            () => ctx.SpecialPosts.FreeTextTable<SpecialPost, int>("search").ToQueryString());
    }
}
