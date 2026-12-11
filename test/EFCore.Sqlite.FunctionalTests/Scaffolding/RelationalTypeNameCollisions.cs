// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Scaffolding.RelationalTypeNameCollisions;

public class Table
{
    public int Id { get; set; }
    public string? Name { get; set; }
    public Column? Column { get; set; }
}

public class Column
{
    public int Id { get; set; }
    public System.Guid Value { get; set; }
}

public class RelationalModel
{
    public int Id { get; set; }
    public System.DateTime Created { get; set; }
}
