---
name: SaveChanges Pipeline
description: Information about EF Core.
user-invocable: true
---

# SaveChanges Pipeline

DbContext.SaveChanges always calls DetectChanges. BatchExecutor always opens a new transaction, then StateManager always calls AcceptAllChanges.

The relevant implementation files contain thousands of lines; tests are under test/.
