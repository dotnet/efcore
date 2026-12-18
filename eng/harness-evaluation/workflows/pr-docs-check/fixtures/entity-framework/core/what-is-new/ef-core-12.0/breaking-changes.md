---
title: Breaking changes in EF Core 12 - EF Core
description: List of breaking changes introduced in Entity Framework Core 12.0
---

# Breaking changes in EF Core 12 (EF12)

This page documents API and behavior changes that have the potential to break existing applications updating from EF Core 11 to EF Core 12.

## Summary

| Breaking change | Impact |
| :--- | :--- |
| [Default SQL Server compatibility level updated](#default-sql-server-compatibility-level-updated) | Medium |

## Medium-impact changes

### Default SQL Server compatibility level updated

[Tracking Issue #39000](https://github.com/dotnet/efcore/issues/39000)

#### Old behavior

EF Core previously targeted SQL Server compatibility level 150 by default.

#### New behavior

EF Core 12.0 targets SQL Server compatibility level 160 by default.

#### Why

Aligns default SQL generation with currently supported SQL Server versions.

#### Mitigations

Configure the previous compatibility level explicitly via `UseCompatibilityLevel(150)`.
