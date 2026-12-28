// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace Microsoft.EntityFrameworkCore.Query.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public static class StructuralTypeProjectionExpressionExtensions
{
    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static ColumnExpression BindColumn(this StructuralTypeProjectionExpression projection, IPropertyBase property)
        => property switch
        {
            IProperty p => projection.BindProperty(p),
            IComplexProperty complexProperty => projection.BindJsonQuery(complexProperty).JsonColumn,
            _ => throw new UnreachableException()
        };

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    // A JSON complex property is bound to a shaper of its JSON query, or for a collection, to a collection result of it
    public static JsonQueryExpression BindJsonQuery(this StructuralTypeProjectionExpression projection, IComplexProperty complexProperty)
        => projection.BindComplexProperty(complexProperty) switch
        {
            StructuralTypeShaperExpression { ValueBufferExpression: JsonQueryExpression jsonQuery } => jsonQuery,
            CollectionResultExpression { QueryExpression: JsonQueryExpression jsonQuery } => jsonQuery,
            _ => throw new UnreachableException()
        };
}
