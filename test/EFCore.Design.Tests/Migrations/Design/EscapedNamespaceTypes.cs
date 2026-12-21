// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

// The last identifier of the namespace is a C# keyword, which is escaped when the namespace is declared
namespace Microsoft.EntityFrameworkCore.Migrations.Design.@event;

internal class EscapedNamespaceContext : DbContext;

[DbContext(typeof(EscapedNamespaceContext))]
internal class EscapedNamespaceContextModelSnapshot : ModelSnapshot
{
    protected override void BuildModel(ModelBuilder modelBuilder)
    {
    }
}
