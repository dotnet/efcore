---
title: Split queries - EF Core
description: How to use single and split queries in Entity Framework Core
---

# Single vs. Split Queries

In relational databases, all related entities are loaded by introducing JOINs in a single query. EF Core allows you to specify that a given LINQ query should be split into multiple SQL queries using `AsSplitQuery()`.

## Enabling split queries globally

You can configure split queries as the default for your application's context:

```csharp
protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
{
    optionsBuilder.UseSqlServer(
        connectionString,
        o => o.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery));
}
```

When split queries are configured as the default, it's still possible to configure specific queries to execute as single queries using `AsSingleQuery()`.
