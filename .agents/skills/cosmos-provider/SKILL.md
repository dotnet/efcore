---
name: cosmos-provider
description: 'Implementation details for the EF Core Azure Cosmos DB provider. Use when changing Cosmos-specific code.'
user-invocable: false
---

# Cosmos DB Provider

Non-relational provider with its own parallel query pipeline. Uses JSON for document materialization.

## Key Differences from Relational

- No migrations — use `EnsureCreated()`
- Documents as JSON — owned and complex types become embedded objects
- Partition key configuration required for performance
- `ETag` for optimistic concurrency
- No cross-container joins

## Query Materialization

- Standalone owned projections require complete usable keys before state-manager lookup. Use untracked materializers for unsupported projected subgraphs without disabling tracking of the document's own graph or guessing independent or ancestor-ordinal keys.

## Azure Cosmos DB Emulator for Tests

- `CosmosTestEnvironment.InitializeAsync()` uses `Test__Cosmos__DefaultConnection` if set, otherwise probes `https://localhost:8081` before starting a Linux emulator testcontainer.
- Emulators can differ from the service and from each other in feature support and failure behavior. Gate only affected tests with the appropriate `CosmosTestEnvironment` condition, and assert the expected result or error rather than accepting arbitrary failures or timeouts.
