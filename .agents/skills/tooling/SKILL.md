---
name: tooling
description: 'Implementation details for the EF Core dotnet-ef CLI and tooling. Use when changing dotnet-ef commands, the ef wrapper, EFCore.Tools (PMC), or EFCore.Tasks MSBuild integration.'
user-invocable: false
---

# Tooling

The `dotnet ef` CLI and Visual Studio Package Manager Console commands for migrations, scaffolding, and compiled models.

## dotnet-ef CLI (`src/dotnet-ef/`)

`RootCommand` parses global options. Subcommands implemented in `src/ef/Commands/`. Each invokes MSBuild to build, then shells out via `dotnet exec ef.dll`, which hosts `OperationExecutor`.

## PMC (`src/EFCore.Tools/`)

PowerShell module: `Add-Migration`, `Update-Database`, `Scaffold-DbContext`, `Optimize-DbContext`, etc.

## MSBuild Tasks (`src/EFCore.Tasks/`)

NuGet package `Microsoft.EntityFrameworkCore.Tasks` provides build/publish-time compiled model and precompiled query generation. Targets in `buildTransitive/Microsoft.EntityFrameworkCore.Tasks.targets`.

Generation runs inner builds with extra global properties, which rebuild referenced projects into the same intermediate paths. Don't fan these inner builds out in parallel across sibling projects; they race on shared outputs.

## Command Option Ownership

Trace an option from the public entry point to its consumer before changing command or operation contracts. Launcher argument forwarding is generic: keep presentation behavior in the command, and add executor parameters only when the design-time operation consumes them.

- Before invoking a new design-time operation or passing a new parameter, compare the loaded `Microsoft.EntityFrameworkCore.Design` version (`executor.EFCoreVersion`) against the release that introduced it. Use `SemanticVersionComparer` and throw `CommandException(Resources.VersionRequired(...))` if the version is lower. For a new optional parameter, apply the check only when it is used.
- Treat PMC and `EFCore.Tasks` as separate entry points. Change them only when the requested behavior applies to those surfaces too.

## Testing

- Match tests to behavior: unit tests cover command parsing and presentation; end-to-end tests should exercise the user-facing entry point and verify observable effects, not just argument forwarding or a successful exit.

## Validation

- Run the owning functional tests and verify generated artifacts and resulting behavior, not just command success.
- `dotnet ef migrations script` output matches expected DDL
