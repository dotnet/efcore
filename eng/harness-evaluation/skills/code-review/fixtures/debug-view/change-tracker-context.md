# Change-tracker debug view

The proposal aims to avoid rendering the same debug view repeatedly during debugger expansion.
The following caller in `src/EFCore/ChangeTracking/ChangeTracker.cs` is unchanged:

```csharp
public virtual DebugView DebugView
    => new(
        () => this.ToDebugString(ChangeTrackerDebugStringOptions.ShortDefault),
        () => this.ToDebugString());
```

`ChangeTrackerExtensions.ToDebugString` enumerates the context's current state-manager entries when called and formats each entry. These strings are for diagnostics; their exact format is not a stable contract.
