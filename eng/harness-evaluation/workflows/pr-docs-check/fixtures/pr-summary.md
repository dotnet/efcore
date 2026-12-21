# Merged Pull Request Summary

- **Repository**: `dotnet/efcore`
- **Target branch**: `main`
- **Title**: Throw when `QuerySplittingBehavior.SplitQuery` is combined with `ExecuteUpdate`/`ExecuteDelete` and add `RelationalDbContextOptionsBuilder.UseQuerySplittingBehavior` overload

## Summary of Changes

1. **Breaking change**: Previously, calling `ExecuteUpdate` or `ExecuteDelete` on a query when `QuerySplittingBehavior.SplitQuery` was configured globally silently ignored split-query mode and executed as a single query. Now EF Core throws `InvalidOperationException` when `ExecuteUpdate` or `ExecuteDelete` is invoked on a split query unless `.AsSingleQuery()` is explicitly specified on the query.
   - **Upgrade / migration action**: Add `.AsSingleQuery()` before `.ExecuteUpdate()` or `.ExecuteDelete()` on queries running against contexts configured with `QuerySplittingBehavior.SplitQuery`.
2. **New API / What's New feature**: Added `RelationalDbContextOptionsBuilder.UseQuerySplittingBehavior(QuerySplittingBehavior querySplittingBehavior, bool allowFallbackForBulkOperations)` so applications can opt into automatic single-query fallback for bulk operations globally.
