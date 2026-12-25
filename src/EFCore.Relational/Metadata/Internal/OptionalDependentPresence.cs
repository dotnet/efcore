// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Metadata.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
/// <remarks>
///     How the presence of an optional dependent sharing its principal's table is determined: its required properties must all have
///     values, and if all the properties identifying it are nullable, at least one of them must have a value.
/// </remarks>
/// <param name="Table">The table the dependent's presence is checked in.</param>
/// <param name="RequiredProperties">The required non-key properties, which must all have values.</param>
/// <param name="NullableIdentifyingProperties">The nullable properties identifying the dependent, of which at least one must have a value.</param>
public sealed record OptionalDependentPresence(
    ITableBase Table,
    IReadOnlyList<IPropertyBase> RequiredProperties,
    IReadOnlyList<IPropertyBase> NullableIdentifyingProperties)
{
    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    /// <remarks>
    ///     Creates the presence condition from a check that a property has a value, or null if there are no properties to check.
    ///     For the absence condition, pass a check that a property has no value and swap <paramref name="and" /> and
    ///     <paramref name="or" />.
    /// </remarks>
    public T? CreateCondition<T>(Func<IPropertyBase, T> hasValue, Func<T, T, T> and, Func<T, T, T> or)
        where T : class
    {
        var condition = RequiredProperties.Count > 0
            ? RequiredProperties.Select(hasValue).Aggregate(and)
            : null;

        if (NullableIdentifyingProperties.Count > 0)
        {
            var anyIdentifyingPropertyHasValue = NullableIdentifyingProperties.Select(hasValue).Aggregate(or);
            condition = condition == null
                ? anyIdentifyingPropertyHasValue
                : and(condition, anyIdentifyingPropertyHasValue);
        }

        return condition;
    }
}
