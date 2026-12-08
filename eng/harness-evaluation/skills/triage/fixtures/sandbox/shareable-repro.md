# Offline issue #41236: Filter using a helper does not translate

Issue type: unset. Labels: none. No comments or maintainer decisions.

I am using Microsoft.EntityFrameworkCore.Sqlite 10.0.0 on .NET 10 on Windows.
I expected the following query to return the blog named "example", but it throws
an InvalidOperationException saying the expression could not be translated.
I have not compared other versions. Is this a bug?

This is the source I copied from my console application:

```csharp
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

await using var connection = new SqliteConnection("Data Source=:memory:");
await connection.OpenAsync();
await using var context = new BlogContext(connection);
await context.Database.EnsureCreatedAsync();
context.Blogs.Add(new Blog { Name = "example" });
await context.SaveChangesAsync();

var blogs = await context.Blogs.Where(b => Blog.Matches(b.Name)).ToListAsync();

public class BlogContext(SqliteConnection connection) : DbContext
{
    public DbSet<Blog> Blogs => Set<Blog>();

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        => optionsBuilder.UseSqlite(connection);
}

public class Blog
{
    public int Id { get; set; }
    public string Name { get; set; } = "";

    public static bool Matches(string name) => name == "example";
}
```
