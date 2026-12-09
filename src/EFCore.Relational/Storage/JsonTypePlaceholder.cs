// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Storage;

/// <summary>
///     A compatibility placeholder for structural JSON mappings.
/// </summary>
[Obsolete("Use string with the JSON facet on RelationalTypeMappingInfo instead.")]
public sealed class JsonTypePlaceholder
{
    private JsonTypePlaceholder()
    {
    }
}
