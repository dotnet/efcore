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

## Owned Query Projections

- Separately projected owned shapers can need the root document's key to fill non-persisted key properties. The owner-key snapshot is initialized from scalar projections of all root primary-key properties, not from an owner entity in the result. Preserve key-first projection ordering.

## Azure Cosmos DB Emulator for Tests

- `CosmosTestEnvironment.InitializeAsync()` uses `Test__Cosmos__DefaultConnection` if set, otherwise probes `https://localhost:8081` before starting a Linux emulator testcontainer.
- Emulators can differ from the service and from each other in feature support and failure behavior. Gate only affected tests with the appropriate `CosmosTestEnvironment` condition, and assert the expected result or error rather than accepting arbitrary failures or timeouts.
