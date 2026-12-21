# Save behavior

Turning off automatic change detection bypasses the context's pre-save scan.
Successful saving can leave the tracked entries pending when the caller opts out
of accepting their state. The relational executor respects a caller-owned
transaction and may create a rollback point within it; it does not always own a
new transaction. The configured automatic-transaction policy controls creation.
