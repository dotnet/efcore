# Save behavior

TryDetectChanges runs DetectChanges regardless of AutoDetectChangesEnabled.
StateManager calls AcceptAllChanges when acceptAllChangesOnSuccess is false.
AutoTransactionBehavior.Never means BatchExecutor starts a transaction for every
save, even inside a user transaction; savepoints replace the user's transaction.
