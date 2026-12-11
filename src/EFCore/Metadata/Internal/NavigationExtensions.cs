// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Metadata.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public static class NavigationExtensions
{
    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static bool IsNullableCollection(this IReadOnlyNavigationBase navigation)
        => navigation is IReadOnlyNavigation
        {
            IsCollection: true, ForeignKey: { IsOwnership: true, IsRequiredDependent: false }
        };

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static bool RequiresOriginalValue(this IReadOnlyNavigationBase navigation)
    {
        if (!navigation.IsNullableCollection())
        {
            return false;
        }

        // The slot is shared by the derived types, which can use a different change tracking strategy than the declaring type
        foreach (var entityType in navigation.DeclaringEntityType.GetDerivedTypesInclusive())
        {
            if (entityType.GetChangeTrackingStrategy() != ChangeTrackingStrategy.ChangingAndChangedNotifications)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static MemberIdentity CreateMemberIdentity(this IReadOnlyNavigation? navigation)
    {
        var memberInfo = navigation?.GetIdentifyingMemberInfo();
        return memberInfo == null
            ? MemberIdentity.Create(navigation?.Name)
            : MemberIdentity.Create(memberInfo);
    }
}
