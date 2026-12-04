---
name: query-pipeline
description: 'Implementation details for EF Core LINQ query translation, SQL generation, and bulk operations (ExecuteUpdate/ExecuteDelete). Use when changing expression visitors, SqlExpressions, QuerySqlGenerator, ShaperProcessingExpressionVisitor, UpdateExpression, DeleteExpression, or related classes.'
user-invocable: false
---

# Query Pipeline

## Stages

1. **Preprocessing**
2. **Translation**
3. **Postprocessing**
4. **Compilation**
5. **SQL Generation**

## Validation

- `ToQueryString()` shows generated SQL without executing
- `ExpressionPrinter` dumps expression trees at any pipeline stage
- SQL baselines verified via `AssertSql()` in provider functional tests and the generated SQL corresponds to the LINQ query in the base method
- SQL Server `JSON_CONTAINS` requires a numeric, character, or bit search value; fall back to `OPENJSON` for other SQL types or converted collection elements.
- A JSON type mapping does not guarantee a native JSON document: Azure SQL projects `OPENJSON ... AS JSON` as `nvarchar(max)`, and removing `WITH` also produces text. Reconcile the actual document type before using `JSON_CONTAINS` or `JSON_VALUE ... RETURNING`.
