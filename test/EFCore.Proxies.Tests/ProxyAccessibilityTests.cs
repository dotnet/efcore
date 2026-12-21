// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore.Internal;

namespace Microsoft.EntityFrameworkCore;

/// <summary>
///     Tests for https://github.com/dotnet/efcore/issues/32352 (navigations) and https://github.com/dotnet/efcore/issues/39589
///     (properties and indexers). Proxies can only override members that are visible to the Castle proxy assembly
///     (DynamicProxyGenAssembly2). A navigation, property or indexer whose accessor is not visible is silently never
///     intercepted, so model validation should reject it instead.
///     The entity types are emitted at runtime so that each accessibility level can be tested with and without
///     <c>InternalsVisibleTo("DynamicProxyGenAssembly2")</c> on the declaring assembly.
/// </summary>
public class ProxyAccessibilityTests
{
    // Accessors that the proxy can always override.
    public static IEnumerable<object[]> AlwaysVisible()
    {
        foreach (var grant in new[] { false, true })
        {
            yield return [MethodAttributes.Public, grant];
            yield return [MethodAttributes.Family, grant];
            yield return [MethodAttributes.FamORAssem, grant];
        }
    }

    // Accessors that the proxy can only override when the assembly grants access to DynamicProxyGenAssembly2.
    public static IEnumerable<object[]> OnlyVisibleWithGrant()
    {
        yield return [MethodAttributes.Assembly];
        yield return [MethodAttributes.FamANDAssem];
    }

    // Accessors that can never be overridden, with or without a grant. C# cannot declare a private virtual accessor (a
    // "private set" on a virtual property is non-virtual and fails the earlier non-virtual check instead), so the entity
    // types are emitted as IL to exercise the visibility check itself.
    public static IEnumerable<object[]> NeverVisible()
    {
        foreach (var grant in new[] { false, true })
        {
            yield return [MethodAttributes.Private, grant];
        }
    }

    [Theory]
    [MemberData(nameof(AlwaysVisible))]
    public void Lazy_loading_accepts_navigation_whose_getter_is_always_visible(MethodAttributes getter, bool grant)
    {
        var types = EntityFactory.Create(getter, MethodAttributes.Public, grant);

        using var context = new AccessibilityContext(types, useLazyLoading: true);

        AssertNavigationMapped(context, types);
    }

    [Theory]
    [MemberData(nameof(OnlyVisibleWithGrant))]
    public void Lazy_loading_accepts_navigation_whose_getter_is_visible_through_InternalsVisibleTo(MethodAttributes getter)
    {
        var types = EntityFactory.Create(getter, MethodAttributes.Public, grantInternalsToProxies: true);

        using var context = new AccessibilityContext(types, useLazyLoading: true);

        AssertNavigationMapped(context, types);
    }

    [Theory]
    [MemberData(nameof(OnlyVisibleWithGrant))]
    public void Lazy_loading_throws_if_navigation_getter_is_not_visible_to_proxies(MethodAttributes getter)
    {
        var types = EntityFactory.Create(getter, MethodAttributes.Public, grantInternalsToProxies: false);

        using var context = new AccessibilityContext(types, useLazyLoading: true);

        AssertThrowsNotVisible(context, types, "getter");
    }

    [Theory]
    [MemberData(nameof(NeverVisible))]
    public void Lazy_loading_throws_if_navigation_getter_can_never_be_visible_to_proxies(MethodAttributes getter, bool grant)
    {
        var types = EntityFactory.Create(getter, MethodAttributes.Public, grant);

        using var context = new AccessibilityContext(types, useLazyLoading: true);

        AssertThrowsNotVisible(context, types, "getter");
    }

    [Theory]
    [MemberData(nameof(OnlyVisibleWithGrant))]
    public void Lazy_loading_throws_if_collection_navigation_getter_is_not_visible_to_proxies(MethodAttributes getter)
    {
        var types = EntityFactory.Create(getter, MethodAttributes.Public, grantInternalsToProxies: false, collection: true);

        using var context = new AccessibilityContext(types, useLazyLoading: true);

        AssertThrowsNotVisible(context, types, "getter");
    }

    [Theory]
    [MemberData(nameof(OnlyVisibleWithGrant))]
    public void Lazy_loading_accepts_collection_navigation_whose_getter_is_visible_through_InternalsVisibleTo(MethodAttributes getter)
    {
        var types = EntityFactory.Create(getter, MethodAttributes.Public, grantInternalsToProxies: true, collection: true);

        using var context = new AccessibilityContext(types, useLazyLoading: true);

        AssertNavigationMapped(context, types);
    }

    [Theory]
    [MemberData(nameof(OnlyVisibleWithGrant))]
    public void Lazy_loading_does_not_throw_for_invisible_navigation_getter_if_non_virtual_navigations_are_ignored(
        MethodAttributes getter)
    {
        var types = EntityFactory.Create(getter, MethodAttributes.Public, grantInternalsToProxies: false);

        using var context = new AccessibilityContext(types, useLazyLoading: true, ignoreNonVirtualNavigations: true);

        AssertNavigationMapped(context, types);
    }

    [Fact]
    public void Lazy_loading_does_not_throw_for_invisible_navigation_if_lazy_loading_is_disabled_for_it()
    {
        var types = EntityFactory.Create(MethodAttributes.Assembly, MethodAttributes.Public, grantInternalsToProxies: false);

        using var context = new AccessibilityContext(
            types, useLazyLoading: true,
            configure: b => b.Entity(types.Principal).Navigation(EntityFactory.NavigationName).EnableLazyLoading(false));

        AssertNavigationMapped(context, types);
    }

    // Only the getter needs to be overridden for lazy-loading, so a less visible setter must keep working. This is the common
    // "{ get; internal set; }" pattern, including for collections.
    [Theory]
    [InlineData(MethodAttributes.Assembly, false)]
    [InlineData(MethodAttributes.Private, false)]
    [InlineData(MethodAttributes.FamANDAssem, false)]
    [InlineData(MethodAttributes.Assembly, true)]
    public void Lazy_loading_accepts_navigation_with_public_getter_and_invisible_setter(MethodAttributes setter, bool collection)
    {
        var types = EntityFactory.Create(MethodAttributes.Public, setter, grantInternalsToProxies: false, collection);

        using var context = new AccessibilityContext(types, useLazyLoading: true);

        AssertNavigationMapped(context, types);
    }

    // Castle also requires the declaring type to be accessible, but an inaccessible entity type already fails when a proxy is
    // created, so model validation must not start rejecting it with a misleading message about the (public) property.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Does_not_throw_for_public_accessors_on_inaccessible_entity_types(bool lazyLoading)
    {
        var types = EntityFactory.Create(
            MethodAttributes.Public, MethodAttributes.Public, grantInternalsToProxies: false, publicTypes: false);

        using var context = new AccessibilityContext(types, useLazyLoading: lazyLoading, useChangeDetection: !lazyLoading);

        AssertNavigationMapped(context, types);
    }

    // The case that must keep working: an internal virtual navigation in an assembly that grants access to the proxy assembly.
    // Proves the navigation really is intercepted and lazily loaded, not just that the model builds.
    [Theory]
    [InlineData(MethodAttributes.Assembly)]
    [InlineData(MethodAttributes.FamANDAssem)]
    [InlineData(MethodAttributes.FamORAssem)]
    [InlineData(MethodAttributes.Public)]
    public void Lazy_loading_actually_loads_navigation_when_accessor_is_visible_to_proxies(MethodAttributes getter)
    {
        var types = EntityFactory.Create(getter, MethodAttributes.Public, grantInternalsToProxies: true);
        var databaseName = Guid.NewGuid().ToString();

        using (var context = new AccessibilityContext(types, useLazyLoading: true, databaseName: databaseName))
        {
            var principal = Activator.CreateInstance(types.Principal)!;
            var dependent = Activator.CreateInstance(types.Dependent)!;
            EntityFactory.SetNavigation(principal, dependent);

            context.Add(principal);
            context.SaveChanges();
        }

        using (var context = new AccessibilityContext(types, useLazyLoading: true, databaseName: databaseName))
        {
            var principal = context.Query(types.Principal).Single();

            Assert.Contains("Proxy", principal.GetType().Name);
            Assert.NotNull(EntityFactory.GetNavigation(principal));
        }
    }

    // Documents the symptom from the issue: without access for the proxy assembly the navigation is never intercepted, so it
    // is never loaded. Only reachable by opting out of validation.
    [Theory]
    [InlineData(MethodAttributes.Assembly)]
    [InlineData(MethodAttributes.FamANDAssem)]
    public void Navigation_is_never_loaded_when_getter_is_not_visible_to_proxies_and_validation_is_suppressed(MethodAttributes getter)
    {
        var types = EntityFactory.Create(getter, MethodAttributes.Public, grantInternalsToProxies: false);
        var databaseName = Guid.NewGuid().ToString();

        using (var context = new AccessibilityContext(
                   types, useLazyLoading: true, ignoreNonVirtualNavigations: true, databaseName: databaseName))
        {
            var principal = Activator.CreateInstance(types.Principal)!;
            EntityFactory.SetNavigation(principal, Activator.CreateInstance(types.Dependent)!);

            context.Add(principal);
            context.SaveChanges();
        }

        using (var context = new AccessibilityContext(
                   types, useLazyLoading: true, ignoreNonVirtualNavigations: true, databaseName: databaseName))
        {
            var principal = context.Query(types.Principal).Single();

            Assert.Null(EntityFactory.GetNavigation(principal));
        }
    }

    // Change-tracking proxies must override the setter, so it is the setter that must be visible.
    [Theory]
    [MemberData(nameof(AlwaysVisible))]
    public void Change_tracking_accepts_navigation_whose_setter_is_always_visible(MethodAttributes setter, bool grant)
    {
        var types = EntityFactory.Create(MethodAttributes.Public, setter, grant);

        using var context = new AccessibilityContext(types, useChangeDetection: true);

        AssertNavigationMapped(context, types);
    }

    [Theory]
    [MemberData(nameof(OnlyVisibleWithGrant))]
    public void Change_tracking_accepts_navigation_whose_setter_is_visible_through_InternalsVisibleTo(MethodAttributes setter)
    {
        var types = EntityFactory.Create(MethodAttributes.Public, setter, grantInternalsToProxies: true);

        using var context = new AccessibilityContext(types, useChangeDetection: true);

        AssertNavigationMapped(context, types);
    }

    [Theory]
    [MemberData(nameof(OnlyVisibleWithGrant))]
    public void Change_tracking_throws_if_navigation_setter_is_not_visible_to_proxies(MethodAttributes setter)
    {
        var types = EntityFactory.Create(MethodAttributes.Public, setter, grantInternalsToProxies: false);

        using var context = new AccessibilityContext(types, useChangeDetection: true);

        AssertThrowsNotVisible(context, types, "setter");
    }

    [Theory]
    [MemberData(nameof(NeverVisible))]
    public void Change_tracking_throws_if_navigation_setter_can_never_be_visible_to_proxies(MethodAttributes setter, bool grant)
    {
        var types = EntityFactory.Create(MethodAttributes.Public, setter, grant);

        using var context = new AccessibilityContext(types, useChangeDetection: true);

        AssertThrowsNotVisible(context, types, "setter");
    }

    // "{ get; internal set; }" on a collection used to build and silently not be tracked.
    [Theory]
    [MemberData(nameof(OnlyVisibleWithGrant))]
    public void Change_tracking_throws_if_collection_navigation_setter_is_not_visible_to_proxies(MethodAttributes setter)
    {
        var types = EntityFactory.Create(MethodAttributes.Public, setter, grantInternalsToProxies: false, collection: true);

        using var context = new AccessibilityContext(types, useChangeDetection: true);

        AssertThrowsNotVisible(context, types, "setter");
    }

    [Theory]
    [MemberData(nameof(OnlyVisibleWithGrant))]
    public void Change_tracking_accepts_collection_navigation_whose_setter_is_visible_through_InternalsVisibleTo(
        MethodAttributes setter)
    {
        var types = EntityFactory.Create(MethodAttributes.Public, setter, grantInternalsToProxies: true, collection: true);

        using var context = new AccessibilityContext(types, useChangeDetection: true);

        AssertNavigationMapped(context, types);
    }

    // Proves that the setter really is intercepted, and not only that the model builds.
    [Theory]
    [InlineData(MethodAttributes.Assembly)]
    [InlineData(MethodAttributes.FamANDAssem)]
    [InlineData(MethodAttributes.FamORAssem)]
    [InlineData(MethodAttributes.Public)]
    public void Change_tracking_detects_navigation_change_when_setter_is_visible_to_proxies(MethodAttributes setter)
    {
        var types = EntityFactory.Create(MethodAttributes.Public, setter, grantInternalsToProxies: true);
        var databaseName = Guid.NewGuid().ToString();

        using (var context = new AccessibilityContext(types, useChangeDetection: true, databaseName: databaseName))
        {
            var principal = context.CreateProxy(types.Principal);
            EntityFactory.SetNavigation(principal, context.CreateProxy(types.Dependent));

            context.Add(principal);
            context.SaveChanges();
        }

        using (var context = new AccessibilityContext(types, useChangeDetection: true, databaseName: databaseName))
        {
            var principal = context.Query(types.Principal).Single();
            var newDependent = context.CreateProxy(types.Dependent);
            context.Add(newDependent);

            Assert.Equal(EntityState.Unchanged, context.Entry(principal).State);

            EntityFactory.SetNavigation(principal, newDependent);

            // No call to DetectChanges: the change can only be known if the proxy intercepted the setter.
            Assert.Equal(EntityState.Modified, context.Entry(principal).State);
        }
    }

    // An entity type that raises both notifications itself gets no notification interceptors, so its setter is never
    // overridden and does not need to be visible.
    [Theory]
    [MemberData(nameof(OnlyVisibleWithGrant))]
    public void Change_tracking_accepts_invisible_navigation_setter_on_self_notifying_entity_type(MethodAttributes setter)
    {
        var types = EntityFactory.Create(
            MethodAttributes.Public, setter, grantInternalsToProxies: false, principalBase: typeof(SelfNotifyingBase));

        using var context = new AccessibilityContext(types, useChangeDetection: true);

        AssertNavigationMapped(context, types);
        Assert.IsType(types.Principal, context.CreateProxy(types.Principal), exactMatch: false);
    }

    // If the entity type raises only one of the notifications, the proxy adds an interceptor for the other one.
    [Theory]
    [InlineData(typeof(PropertyChangedOnlyBase))]
    [InlineData(typeof(PropertyChangingOnlyBase))]
    public void Change_tracking_throws_if_navigation_setter_is_not_visible_on_partially_notifying_entity_type(Type principalBase)
    {
        var types = EntityFactory.Create(
            MethodAttributes.Public, MethodAttributes.Assembly, grantInternalsToProxies: false, principalBase: principalBase);

        using var context = new AccessibilityContext(types, useChangeDetection: true);

        AssertThrowsNotVisible(context, types, "setter");
    }

    // With both kinds of proxy, the getter is validated for lazy-loading and the setter for change-tracking.
    [Fact]
    public void Lazy_loading_and_change_tracking_throw_for_the_setter_if_only_the_setter_is_not_visible()
    {
        var types = EntityFactory.Create(MethodAttributes.Public, MethodAttributes.Assembly, grantInternalsToProxies: false);

        using var context = new AccessibilityContext(types, useLazyLoading: true, useChangeDetection: true);

        AssertThrowsNotVisible(context, types, "setter");
    }

    [Fact]
    public void Lazy_loading_and_change_tracking_throw_for_the_getter_if_only_the_getter_is_not_visible()
    {
        var types = EntityFactory.Create(MethodAttributes.Assembly, MethodAttributes.Public, grantInternalsToProxies: false);

        using var context = new AccessibilityContext(types, useLazyLoading: true, useChangeDetection: true);

        AssertThrowsNotVisible(context, types, "getter");
    }

    [Fact]
    public void Lazy_loading_and_change_tracking_accept_visible_getter_and_setter()
    {
        var types = EntityFactory.Create(MethodAttributes.Assembly, MethodAttributes.Assembly, grantInternalsToProxies: true);

        using var context = new AccessibilityContext(types, useLazyLoading: true, useChangeDetection: true);

        AssertNavigationMapped(context, types);
    }

    // The exemption of self-notifying entity types is only for the setter, which is what the notification interceptors override.
    [Fact]
    public void Lazy_loading_throws_if_navigation_getter_is_not_visible_on_self_notifying_entity_type()
    {
        var types = EntityFactory.Create(
            MethodAttributes.Assembly, MethodAttributes.Assembly, grantInternalsToProxies: false, principalBase: typeof(SelfNotifyingBase));

        using var context = new AccessibilityContext(types, useLazyLoading: true, useChangeDetection: true);

        AssertThrowsNotVisible(context, types, "getter");
    }

    // Disabling lazy-loading for a navigation doesn't stop it from being change-tracked.
    [Fact]
    public void Change_tracking_throws_if_navigation_setter_is_not_visible_even_if_lazy_loading_is_disabled_for_it()
    {
        var types = EntityFactory.Create(MethodAttributes.Public, MethodAttributes.Assembly, grantInternalsToProxies: false);

        using var context = new AccessibilityContext(
            types,
            useLazyLoading: true,
            useChangeDetection: true,
            configure: b => b.Entity(types.Principal).Navigation(EntityFactory.NavigationName).EnableLazyLoading(false));

        AssertThrowsNotVisible(context, types, "setter");
    }

    // Entities of a keyless entity type are never tracked, so their setters are never intercepted for change tracking.
    [Fact]
    public void Change_tracking_does_not_validate_navigation_setter_visibility_of_keyless_entity_types()
    {
        var types = EntityFactory.Create(MethodAttributes.Public, MethodAttributes.Assembly, grantInternalsToProxies: false);

        using var context = new AccessibilityContext(
            types, useChangeDetection: true, configure: b => b.Entity(types.Principal).HasNoKey());

        AssertNavigationMapped(context, types);
    }

    // Owned navigations are never lazy-loaded, so their getter doesn't need to be overridden, but their setter is still intercepted.
    [Fact]
    public void Lazy_loading_does_not_validate_getter_of_owned_navigation()
    {
        var types = EntityFactory.Create(MethodAttributes.Assembly, MethodAttributes.Public, grantInternalsToProxies: false);

        using var context = new AccessibilityContext(types, useLazyLoading: true, ownedNavigation: true);

        AssertNavigationMapped(context, types);
    }

    [Fact]
    public void Change_tracking_throws_if_setter_of_owned_navigation_is_not_visible()
    {
        var types = EntityFactory.Create(MethodAttributes.Public, MethodAttributes.Assembly, grantInternalsToProxies: false);

        using var context = new AccessibilityContext(types, useChangeDetection: true, ownedNavigation: true);

        AssertThrowsNotVisible(context, types, "setter");
    }

    public abstract class SelfNotifyingBase : INotifyPropertyChanged, INotifyPropertyChanging
    {
        public event PropertyChangedEventHandler? PropertyChanged;
        public event PropertyChangingEventHandler? PropertyChanging;

        protected void OnPropertyChanged(string name)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

        protected void OnPropertyChanging(string name)
            => PropertyChanging?.Invoke(this, new PropertyChangingEventArgs(name));
    }

    public abstract class PropertyChangedOnlyBase : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        protected void OnPropertyChanged(string name)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    public abstract class PropertyChangingOnlyBase : INotifyPropertyChanging
    {
        public event PropertyChangingEventHandler? PropertyChanging;

        protected void OnPropertyChanging(string name)
            => PropertyChanging?.Invoke(this, new PropertyChangingEventArgs(name));
    }

    // Scalar properties: change-tracking proxies must override the setter of every mapped property.
    [Theory]
    [MemberData(nameof(AlwaysVisible))]
    public void Change_tracking_accepts_property_whose_setter_is_always_visible(MethodAttributes setter, bool grant)
    {
        var types = EntityFactory.Create(MethodAttributes.Public, MethodAttributes.Public, grant, scalarSetter: setter);

        using var context = new AccessibilityContext(types, useChangeDetection: true);

        AssertPropertyMapped(context, types);
    }

    [Theory]
    [MemberData(nameof(OnlyVisibleWithGrant))]
    public void Change_tracking_accepts_property_whose_setter_is_visible_through_InternalsVisibleTo(MethodAttributes setter)
    {
        var types = EntityFactory.Create(
            MethodAttributes.Public, MethodAttributes.Public, grantInternalsToProxies: true, scalarSetter: setter);

        using var context = new AccessibilityContext(types, useChangeDetection: true);

        AssertPropertyMapped(context, types);
    }

    [Theory]
    [MemberData(nameof(OnlyVisibleWithGrant))]
    public void Change_tracking_throws_if_property_setter_is_not_visible_to_proxies(MethodAttributes setter)
    {
        var types = EntityFactory.Create(
            MethodAttributes.Public, MethodAttributes.Public, grantInternalsToProxies: false, scalarSetter: setter);

        using var context = new AccessibilityContext(types, useChangeDetection: true);

        Assert.Equal(
            ProxiesStrings.NonVisibleSetter(EntityFactory.PropertyName, types.Principal.Name),
            Assert.Throws<InvalidOperationException>(() => context.Model).Message);
    }

    [Theory]
    [MemberData(nameof(NeverVisible))]
    public void Change_tracking_throws_if_property_setter_can_never_be_visible_to_proxies(MethodAttributes setter, bool grant)
    {
        var types = EntityFactory.Create(MethodAttributes.Public, MethodAttributes.Public, grant, scalarSetter: setter);

        using var context = new AccessibilityContext(types, useChangeDetection: true);

        Assert.Equal(
            ProxiesStrings.NonVisibleSetter(EntityFactory.PropertyName, types.Principal.Name),
            Assert.Throws<InvalidOperationException>(() => context.Model).Message);
    }

    // An entity type that raises both notifications itself gets no notification interceptors, so the setters of its properties are
    // never overridden and do not need to be visible.
    [Theory]
    [MemberData(nameof(OnlyVisibleWithGrant))]
    public void Change_tracking_accepts_invisible_property_setter_on_self_notifying_entity_type(MethodAttributes setter)
    {
        var types = EntityFactory.Create(
            MethodAttributes.Public, MethodAttributes.Public, grantInternalsToProxies: false, principalBase: typeof(SelfNotifyingBase),
            scalarSetter: setter);

        using var context = new AccessibilityContext(types, useChangeDetection: true);

        AssertPropertyMapped(context, types);
        Assert.IsType(types.Principal, context.CreateProxy(types.Principal), exactMatch: false);
    }

    // If the entity type raises only one of the notifications, the proxy adds an interceptor for the other one.
    [Theory]
    [InlineData(typeof(PropertyChangedOnlyBase))]
    [InlineData(typeof(PropertyChangingOnlyBase))]
    public void Change_tracking_throws_if_property_setter_is_not_visible_on_partially_notifying_entity_type(Type principalBase)
    {
        var types = EntityFactory.Create(
            MethodAttributes.Public, MethodAttributes.Public, grantInternalsToProxies: false, principalBase: principalBase,
            scalarSetter: MethodAttributes.Assembly);

        using var context = new AccessibilityContext(types, useChangeDetection: true);

        Assert.Equal(
            ProxiesStrings.NonVisibleSetter(EntityFactory.PropertyName, types.Principal.Name),
            Assert.Throws<InvalidOperationException>(() => context.Model).Message);
    }

    // Entities of a keyless entity type are never tracked, and a property that is never saved, like a computed column or a row
    // version, is never changed by the application, so the visibility of their setters doesn't matter.
    [Fact]
    public void Change_tracking_does_not_validate_property_setter_visibility_of_keyless_entity_types()
    {
        var types = EntityFactory.Create(
            MethodAttributes.Public, MethodAttributes.Public, grantInternalsToProxies: false, scalarSetter: MethodAttributes.Assembly);

        using var context = new AccessibilityContext(
            types, useChangeDetection: true, configure: b => b.Entity(types.Principal).HasNoKey());

        AssertPropertyMapped(context, types);
    }

    [Fact]
    public void Change_tracking_does_not_validate_indexer_setter_visibility_of_keyless_entity_types()
    {
        var types = EntityFactory.Create(
            MethodAttributes.Public, MethodAttributes.Public, grantInternalsToProxies: false, indexerSetter: MethodAttributes.Assembly);

        using var context = new AccessibilityContext(
            types, useChangeDetection: true, configure: b => b.Entity(types.Principal).HasNoKey());

        AssertIndexerMapped(context, types);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Change_tracking_does_not_validate_setter_visibility_of_properties_that_are_never_saved(bool computed)
    {
        var types = EntityFactory.Create(
            MethodAttributes.Public, MethodAttributes.Public, grantInternalsToProxies: false, scalarSetter: MethodAttributes.Assembly);

        using var context = new AccessibilityContext(
            types,
            useChangeDetection: true,
            configure: b =>
            {
                var property = b.Entity(types.Principal).Property(EntityFactory.PropertyName);
                if (computed)
                {
                    property.ValueGeneratedOnAddOrUpdate();
                }
                else
                {
                    property.IsRowVersion();
                }
            });

        AssertPropertyMapped(context, types);
    }

    [Fact]
    public void Change_tracking_does_not_validate_indexer_setter_visibility_if_no_indexer_property_is_saved()
    {
        var types = EntityFactory.Create(
            MethodAttributes.Public, MethodAttributes.Public, grantInternalsToProxies: false, indexerSetter: MethodAttributes.Assembly);

        using var context = new AccessibilityContext(
            types,
            useChangeDetection: true,
            configure: b =>
            {
                b.Entity(types.Principal).IndexerProperty(typeof(int), EntityFactory.IndexerPropertyName).ValueGeneratedOnAddOrUpdate();
                b.Entity(types.Principal).IndexerProperty(typeof(int), "Woodstock").ValueGeneratedOnAddOrUpdate();
            });

        AssertIndexerMapped(context, types);
    }

    // The indexer setter is shared, so it matters if any of the properties mapped to it is saved, whichever comes first.
    [Theory]
    [InlineData("Linus")]
    [InlineData("Woodstock")]
    public void Change_tracking_throws_if_indexer_setter_is_not_visible_and_some_indexer_property_is_saved(string computedProperty)
    {
        var types = EntityFactory.Create(
            MethodAttributes.Public, MethodAttributes.Public, grantInternalsToProxies: false, indexerSetter: MethodAttributes.Assembly);

        using var context = new AccessibilityContext(
            types,
            useChangeDetection: true,
            configure: b => b.Entity(types.Principal).IndexerProperty(typeof(int), computedProperty).ValueGeneratedOnAddOrUpdate());

        Assert.Equal(
            ProxiesStrings.NonVisibleIndexerProperty(types.Principal.Name),
            Assert.Throws<InvalidOperationException>(() => context.Model).Message);
    }

    // A property that is saved on update only, or on insert only, can still be changed by the application.
    [Theory]
    [InlineData(PropertySaveBehavior.Ignore, PropertySaveBehavior.Save)]
    [InlineData(PropertySaveBehavior.Save, PropertySaveBehavior.Ignore)]
    public void Change_tracking_throws_if_property_setter_is_not_visible_and_the_property_is_saved_at_some_point(
        PropertySaveBehavior beforeSave, PropertySaveBehavior afterSave)
    {
        var types = EntityFactory.Create(
            MethodAttributes.Public, MethodAttributes.Public, grantInternalsToProxies: false, scalarSetter: MethodAttributes.Assembly);

        using var context = new AccessibilityContext(
            types,
            useChangeDetection: true,
            configure: b =>
            {
                var property = b.Entity(types.Principal).Property(EntityFactory.PropertyName).Metadata;
                property.SetBeforeSaveBehavior(beforeSave);
                property.SetAfterSaveBehavior(afterSave);
            });

        Assert.Equal(
            ProxiesStrings.NonVisibleSetter(EntityFactory.PropertyName, types.Principal.Name),
            Assert.Throws<InvalidOperationException>(() => context.Model).Message);
    }

    // Both kinds of proxy together: lazy-loading does not intercept scalar properties, but change-tracking still does.
    [Fact]
    public void Lazy_loading_and_change_tracking_throw_if_property_setter_is_not_visible()
    {
        var types = EntityFactory.Create(
            MethodAttributes.Public, MethodAttributes.Public, grantInternalsToProxies: false, scalarSetter: MethodAttributes.Assembly);

        using var context = new AccessibilityContext(types, useLazyLoading: true, useChangeDetection: true);

        Assert.Equal(
            ProxiesStrings.NonVisibleSetter(EntityFactory.PropertyName, types.Principal.Name),
            Assert.Throws<InvalidOperationException>(() => context.Model).Message);
    }

    // The members of abstract entity types aren't validated yet. See https://github.com/dotnet/efcore/issues/39906
    [Fact]
    public void Change_tracking_does_not_yet_validate_property_setter_visibility_of_abstract_entity_types()
    {
        var types = EntityFactory.CreateWithBase(abstractBase: true, MethodAttributes.Assembly);

        using var context = new AccessibilityContext(types, useChangeDetection: true);

        Assert.NotNull(context.Model.FindEntityType(types.MappedBase!));
    }

    // The error for a property declared on a base entity type names the base entity type.
    [Fact]
    public void Change_tracking_throws_for_property_setter_declared_on_a_non_abstract_base_entity_type()
    {
        var types = EntityFactory.CreateWithBase(abstractBase: false, MethodAttributes.Assembly);

        using var context = new AccessibilityContext(types, useChangeDetection: true);

        Assert.Equal(
            ProxiesStrings.NonVisibleSetter(EntityFactory.PropertyName, types.MappedBase!.Name),
            Assert.Throws<InvalidOperationException>(() => context.Model).Message);
    }

    [Fact]
    public void Change_tracking_accepts_property_setter_declared_on_a_non_abstract_base_entity_type_if_visible()
    {
        var types = EntityFactory.CreateWithBase(abstractBase: false, MethodAttributes.Family);

        using var context = new AccessibilityContext(types, useChangeDetection: true);

        Assert.NotNull(context.Model.FindEntityType(types.Principal)!.FindProperty(EntityFactory.PropertyName));
    }

    // The same combination of options for the self-notifying entity types: only lazy-loading getters are checked for them.
    [Fact]
    public void Lazy_loading_and_change_tracking_accept_invisible_property_setter_on_self_notifying_entity_type()
    {
        var types = EntityFactory.Create(
            MethodAttributes.Public, MethodAttributes.Public, grantInternalsToProxies: false, principalBase: typeof(SelfNotifyingBase),
            scalarSetter: MethodAttributes.Assembly);

        using var context = new AccessibilityContext(types, useLazyLoading: true, useChangeDetection: true);

        AssertPropertyMapped(context, types);
    }

    // Lazy-loading proxies do not intercept scalar properties, so their visibility is irrelevant.
    [Theory]
    [InlineData(MethodAttributes.Assembly)]
    [InlineData(MethodAttributes.Private)]
    [InlineData(MethodAttributes.FamANDAssem)]
    public void Lazy_loading_does_not_validate_property_setter_visibility(MethodAttributes setter)
    {
        var types = EntityFactory.Create(
            MethodAttributes.Public, MethodAttributes.Public, grantInternalsToProxies: false, scalarSetter: setter);

        using var context = new AccessibilityContext(types, useLazyLoading: true);

        AssertPropertyMapped(context, types);
    }

    // Proves that the setter really is intercepted, and not only that the model builds. This is the silent data loss from
    // https://github.com/dotnet/efcore/issues/39589 when the setter is not visible.
    [Theory]
    [InlineData(MethodAttributes.Assembly)]
    [InlineData(MethodAttributes.FamANDAssem)]
    [InlineData(MethodAttributes.FamORAssem)]
    [InlineData(MethodAttributes.Family)]
    [InlineData(MethodAttributes.Public)]
    public void Change_tracking_detects_property_change_when_setter_is_visible_to_proxies(MethodAttributes setter)
    {
        var types = EntityFactory.Create(
            MethodAttributes.Public, MethodAttributes.Public, grantInternalsToProxies: true, scalarSetter: setter);
        var databaseName = Guid.NewGuid().ToString();

        using (var context = new AccessibilityContext(types, useChangeDetection: true, databaseName: databaseName))
        {
            var principal = context.CreateProxy(types.Principal);
            EntityFactory.SetProperty(principal, EntityFactory.PropertyName, "a");

            context.Add(principal);
            context.SaveChanges();
        }

        using (var context = new AccessibilityContext(types, useChangeDetection: true, databaseName: databaseName))
        {
            var principal = context.Query(types.Principal).Single();

            Assert.Equal(EntityState.Unchanged, context.Entry(principal).State);

            EntityFactory.SetProperty(principal, EntityFactory.PropertyName, "b");

            // Entry(...).State does not compare snapshots for change-tracking proxies: they use notifications only, so the
            // entity can only be Modified here if the proxy intercepted the setter and raised the notification.
            Assert.Equal(EntityState.Modified, context.Entry(principal).State);
        }
    }

    // Indexer properties: the indexer setter must be overridable too.
    [Theory]
    [MemberData(nameof(AlwaysVisible))]
    public void Change_tracking_accepts_indexer_whose_setter_is_always_visible(MethodAttributes setter, bool grant)
    {
        var types = EntityFactory.Create(MethodAttributes.Public, MethodAttributes.Public, grant, indexerSetter: setter);

        using var context = new AccessibilityContext(types, useChangeDetection: true);

        AssertIndexerMapped(context, types);
    }

    [Theory]
    [MemberData(nameof(OnlyVisibleWithGrant))]
    public void Change_tracking_accepts_indexer_whose_setter_is_visible_through_InternalsVisibleTo(MethodAttributes setter)
    {
        var types = EntityFactory.Create(
            MethodAttributes.Public, MethodAttributes.Public, grantInternalsToProxies: true, indexerSetter: setter);

        using var context = new AccessibilityContext(types, useChangeDetection: true);

        AssertIndexerMapped(context, types);
    }

    [Theory]
    [MemberData(nameof(OnlyVisibleWithGrant))]
    public void Change_tracking_throws_if_indexer_setter_is_not_visible_to_proxies(MethodAttributes setter)
    {
        var types = EntityFactory.Create(
            MethodAttributes.Public, MethodAttributes.Public, grantInternalsToProxies: false, indexerSetter: setter);

        using var context = new AccessibilityContext(types, useChangeDetection: true);

        Assert.Equal(
            ProxiesStrings.NonVisibleIndexerProperty(types.Principal.Name),
            Assert.Throws<InvalidOperationException>(() => context.Model).Message);
    }

    [Theory]
    [MemberData(nameof(NeverVisible))]
    public void Change_tracking_throws_if_indexer_setter_can_never_be_visible_to_proxies(MethodAttributes setter, bool grant)
    {
        var types = EntityFactory.Create(MethodAttributes.Public, MethodAttributes.Public, grant, indexerSetter: setter);

        using var context = new AccessibilityContext(types, useChangeDetection: true);

        Assert.Equal(
            ProxiesStrings.NonVisibleIndexerProperty(types.Principal.Name),
            Assert.Throws<InvalidOperationException>(() => context.Model).Message);
    }

    [Theory]
    [MemberData(nameof(OnlyVisibleWithGrant))]
    public void Change_tracking_accepts_invisible_indexer_setter_on_self_notifying_entity_type(MethodAttributes setter)
    {
        var types = EntityFactory.Create(
            MethodAttributes.Public, MethodAttributes.Public, grantInternalsToProxies: false, principalBase: typeof(SelfNotifyingBase),
            indexerSetter: setter);

        using var context = new AccessibilityContext(types, useChangeDetection: true);

        AssertIndexerMapped(context, types);
        Assert.IsType(types.Principal, context.CreateProxy(types.Principal), exactMatch: false);
    }

    [Theory]
    [InlineData(typeof(PropertyChangedOnlyBase))]
    [InlineData(typeof(PropertyChangingOnlyBase))]
    public void Change_tracking_throws_if_indexer_setter_is_not_visible_on_partially_notifying_entity_type(Type principalBase)
    {
        var types = EntityFactory.Create(
            MethodAttributes.Public, MethodAttributes.Public, grantInternalsToProxies: false, principalBase: principalBase,
            indexerSetter: MethodAttributes.Assembly);

        using var context = new AccessibilityContext(types, useChangeDetection: true);

        Assert.Equal(
            ProxiesStrings.NonVisibleIndexerProperty(types.Principal.Name),
            Assert.Throws<InvalidOperationException>(() => context.Model).Message);
    }

    [Theory]
    [InlineData(MethodAttributes.Assembly)]
    [InlineData(MethodAttributes.Public)]
    public void Lazy_loading_does_not_validate_indexer_setter_visibility(MethodAttributes setter)
    {
        var types = EntityFactory.Create(
            MethodAttributes.Public, MethodAttributes.Public, grantInternalsToProxies: false, indexerSetter: setter);

        using var context = new AccessibilityContext(types, useLazyLoading: true);

        AssertIndexerMapped(context, types);
    }

    private static void AssertPropertyMapped(DbContext context, EntityFactory.Types types)
        => Assert.NotNull(context.Model.FindEntityType(types.Principal)!.FindProperty(EntityFactory.PropertyName));

    private static void AssertIndexerMapped(DbContext context, EntityFactory.Types types)
        => Assert.NotNull(context.Model.FindEntityType(types.Principal)!.FindProperty(EntityFactory.IndexerPropertyName));

    // The assembly that must grant access is the one that declares the accessor, not the one declaring the entity type.
    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void Visibility_is_decided_by_the_assembly_that_declares_the_accessor(bool lazyLoading, bool baseAssemblyGrants)
    {
        var types = EntityFactory.CreateWithBaseInOtherAssembly(
            getter: lazyLoading ? MethodAttributes.Assembly : MethodAttributes.Public,
            setter: lazyLoading ? MethodAttributes.Public : MethodAttributes.Assembly,
            grantInternalsInBaseAssembly: baseAssemblyGrants,
            grantInternalsInDerivedAssembly: !baseAssemblyGrants);

        using var context = new AccessibilityContext(types, useLazyLoading: lazyLoading, useChangeDetection: !lazyLoading);

        if (baseAssemblyGrants)
        {
            AssertNavigationMapped(context, types);
        }
        else
        {
            AssertThrowsNotVisible(context, types, lazyLoading ? "getter" : "setter");
        }
    }

    // Skip navigations (many-to-many) are validated like regular navigations.
    [Theory]
    [MemberData(nameof(OnlyVisibleWithGrant))]
    public void Lazy_loading_throws_if_skip_navigation_getter_is_not_visible_to_proxies(MethodAttributes getter)
    {
        var types = EntityFactory.Create(getter, MethodAttributes.Public, grantInternalsToProxies: false, collection: true);

        using var context = new AccessibilityContext(types, useLazyLoading: true, skipNavigation: true);

        AssertThrowsNotVisible(context, types, "getter");
    }

    [Theory]
    [MemberData(nameof(OnlyVisibleWithGrant))]
    public void Change_tracking_throws_if_skip_navigation_setter_is_not_visible_to_proxies(MethodAttributes setter)
    {
        var types = EntityFactory.Create(MethodAttributes.Public, setter, grantInternalsToProxies: false, collection: true);

        using var context = new AccessibilityContext(types, useChangeDetection: true, skipNavigation: true);

        AssertThrowsNotVisible(context, types, "setter");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Skip_navigation_is_accepted_when_accessor_is_visible_through_InternalsVisibleTo(bool lazyLoading)
    {
        var types = EntityFactory.Create(
            lazyLoading ? MethodAttributes.Assembly : MethodAttributes.Public,
            lazyLoading ? MethodAttributes.Public : MethodAttributes.Assembly,
            grantInternalsToProxies: true,
            collection: true);

        using var context = new AccessibilityContext(
            types, useLazyLoading: lazyLoading, useChangeDetection: !lazyLoading, skipNavigation: true);

        Assert.NotNull(context.Model.FindEntityType(types.Principal)!.FindSkipNavigation(EntityFactory.NavigationName));
    }

    private static void AssertNavigationMapped(DbContext context, EntityFactory.Types types)
        => Assert.NotNull(context.Model.FindEntityType(types.Principal)!.FindNavigation(EntityFactory.NavigationName));

    private static void AssertThrowsNotVisible(DbContext context, EntityFactory.Types types, string accessor)
    {
        var message = Assert.Throws<InvalidOperationException>(() => context.Model).Message;

        var expected = accessor == "getter"
            ? ProxiesStrings.NonVisibleGetter(EntityFactory.NavigationName, types.Principal.Name)
            : ProxiesStrings.NonVisibleSetter(EntityFactory.NavigationName, types.Principal.Name);

        Assert.Equal(expected, message);

        // Guard the argument order against the generated resource: the expected text above is built by the same method.
        var action = accessor == "getter" ? "lazy-loaded" : "change-tracked";
        Assert.StartsWith(
            $"Property '{types.Principal.Name}.{EntityFactory.NavigationName}' cannot be {action} because its {accessor} cannot be overridden",
            message);
    }

    private sealed class AccessibilityContext(
        EntityFactory.Types types,
        bool useLazyLoading = false,
        bool useChangeDetection = false,
        bool ignoreNonVirtualNavigations = false,
        string? databaseName = null,
        Action<ModelBuilder>? configure = null,
        bool skipNavigation = false,
        bool ownedNavigation = false)
        : DbContext
    {
        private static readonly InMemoryDatabaseRoot _dbRoot = new();

        private readonly string _databaseName = databaseName ?? Guid.NewGuid().ToString();

        private readonly IServiceProvider _internalServiceProvider = new ServiceCollection()
            .AddEntityFrameworkInMemoryDatabase()
            .AddEntityFrameworkProxies()
            .BuildServiceProvider(validateScopes: true);

        public IQueryable<object> Query(Type entityType)
            => (IQueryable<object>)typeof(DbContext).GetMethods()
                .Single(m => m.Name == nameof(Set) && m.IsGenericMethodDefinition && m.GetParameters().Length == 0)
                .MakeGenericMethod(entityType)
                .Invoke(this, null)!;

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            if (useLazyLoading)
            {
                optionsBuilder.UseLazyLoadingProxies(b =>
                {
                    if (ignoreNonVirtualNavigations)
                    {
                        b.IgnoreNonVirtualNavigations();
                    }
                });
            }

            if (useChangeDetection)
            {
                optionsBuilder.UseChangeTrackingProxies();
            }

            optionsBuilder
                .UseInternalServiceProvider(_internalServiceProvider)
                .UseInMemoryDatabase(_databaseName, _dbRoot);
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            if (types.MappedBase != null)
            {
                modelBuilder.Entity(types.MappedBase);
            }

            // Non-public navigations are not found by convention, so they are always configured explicitly.
            var entityTypeBuilder = modelBuilder.Entity(types.Principal);

            // Properties are mapped explicitly so that the tests do not depend on which setter visibilities convention discovers.
            entityTypeBuilder.Property(EntityFactory.PropertyName);

            if (types.HasIndexer)
            {
                entityTypeBuilder.IndexerProperty(typeof(int), EntityFactory.IndexerPropertyName);
            }

            if (!types.HasNavigation)
            {
                // Only the properties are mapped
            }
            else if (ownedNavigation)
            {
                entityTypeBuilder.OwnsOne(types.Dependent, EntityFactory.NavigationName);
            }
            else if (skipNavigation)
            {
                entityTypeBuilder.HasMany(types.Dependent, EntityFactory.NavigationName).WithMany();
            }
            else if (types.IsCollection)
            {
                entityTypeBuilder.HasMany(types.Dependent, EntityFactory.NavigationName).WithOne();
            }
            else
            {
                entityTypeBuilder.HasOne(types.Dependent, EntityFactory.NavigationName).WithMany();
            }

            configure?.Invoke(modelBuilder);
        }
    }

    private static class EntityFactory
    {
        public const string NavigationName = "Nav";
        public const string PropertyName = "Name";
        public const string IndexerPropertyName = "Snoopy";

        public sealed record Types(
            Type Principal, Type Dependent, bool IsCollection, bool HasIndexer, Type? MappedBase = null, bool HasNavigation = true);

        // The property is declared on a mapped base entity type, in the same assembly as the entity type.
        public static Types CreateWithBase(bool abstractBase, MethodAttributes scalarSetter)
        {
            var module = DefineModule(grantInternalsToProxies: false);

            var dependent = module.DefineType("Dependent", TypeAttributes.Public | TypeAttributes.Class);
            dependent.DefineDefaultConstructor(MethodAttributes.Public);
            DefineProperty(dependent, "Id", typeof(int), MethodAttributes.Public, MethodAttributes.Public);
            var dependentType = dependent.CreateType();

            var baseAttributes = TypeAttributes.Public | TypeAttributes.Class | (abstractBase ? TypeAttributes.Abstract : 0);
            var principalBase = module.DefineType("PrincipalBase", baseAttributes);
            principalBase.DefineDefaultConstructor(MethodAttributes.Public);
            DefineProperty(principalBase, "Id", typeof(int), MethodAttributes.Public, MethodAttributes.Public);
            DefineProperty(principalBase, PropertyName, typeof(string), MethodAttributes.Public, scalarSetter);
            var principalBaseType = principalBase.CreateType();

            var principal = module.DefineType("Principal", TypeAttributes.Public | TypeAttributes.Class, principalBaseType);
            principal.DefineDefaultConstructor(MethodAttributes.Public);

            return new Types(
                principal.CreateType(), dependentType, IsCollection: false, HasIndexer: false, principalBaseType, HasNavigation: false);
        }

        public static Types Create(
            MethodAttributes getter,
            MethodAttributes setter,
            bool grantInternalsToProxies,
            bool collection = false,
            bool publicTypes = true,
            Type? principalBase = null,
            MethodAttributes scalarSetter = MethodAttributes.Public,
            MethodAttributes? indexerSetter = null)
        {
            var module = DefineModule(grantInternalsToProxies);
            var typeVisibility = (publicTypes ? TypeAttributes.Public : TypeAttributes.NotPublic) | TypeAttributes.Class;

            var dependent = module.DefineType("Dependent", typeVisibility);
            dependent.DefineDefaultConstructor(MethodAttributes.Public);
            DefineProperty(dependent, "Id", typeof(int), MethodAttributes.Public, MethodAttributes.Public);
            var dependentType = dependent.CreateType();

            var principal = module.DefineType("Principal", typeVisibility, principalBase);
            principal.DefineDefaultConstructor(MethodAttributes.Public);
            DefineProperty(principal, "Id", typeof(int), MethodAttributes.Public, MethodAttributes.Public);
            DefineProperty(principal, PropertyName, typeof(string), MethodAttributes.Public, scalarSetter);

            if (indexerSetter.HasValue)
            {
                DefineIndexer(principal, MethodAttributes.Public, indexerSetter.Value);
            }

            DefineProperty(
                principal,
                NavigationName,
                collection ? typeof(ICollection<>).MakeGenericType(dependentType) : dependentType,
                getter,
                setter);
            var principalType = principal.CreateType();

            return new Types(principalType, dependentType, collection, indexerSetter.HasValue);
        }

        // The navigation is declared on a public base class in one assembly, and the entity type derives from it in another.
        public static Types CreateWithBaseInOtherAssembly(
            MethodAttributes getter,
            MethodAttributes setter,
            bool grantInternalsInBaseAssembly,
            bool grantInternalsInDerivedAssembly)
        {
            var baseModule = DefineModule(grantInternalsInBaseAssembly);

            var dependent = baseModule.DefineType("Dependent", TypeAttributes.Public | TypeAttributes.Class);
            dependent.DefineDefaultConstructor(MethodAttributes.Public);
            DefineProperty(dependent, "Id", typeof(int), MethodAttributes.Public, MethodAttributes.Public);
            var dependentType = dependent.CreateType();

            var principalBase = baseModule.DefineType("PrincipalBase", TypeAttributes.Public | TypeAttributes.Class);
            principalBase.DefineDefaultConstructor(MethodAttributes.Public);
            DefineProperty(principalBase, "Id", typeof(int), MethodAttributes.Public, MethodAttributes.Public);
            DefineProperty(principalBase, PropertyName, typeof(string), MethodAttributes.Public, MethodAttributes.Public);
            DefineProperty(principalBase, NavigationName, dependentType, getter, setter);
            var principalBaseType = principalBase.CreateType();

            var derivedModule = DefineModule(grantInternalsInDerivedAssembly);
            var principal = derivedModule.DefineType("Principal", TypeAttributes.Public | TypeAttributes.Class, principalBaseType);
            principal.DefineDefaultConstructor(MethodAttributes.Public);

            return new Types(principal.CreateType(), dependentType, IsCollection: false, HasIndexer: false);
        }

        private static ModuleBuilder DefineModule(bool grantInternalsToProxies)
        {
            var assemblyName = "ProxyAccessibility_" + Guid.NewGuid().ToString("N");
            var assembly = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName(assemblyName), AssemblyBuilderAccess.Run);

            if (grantInternalsToProxies)
            {
                assembly.SetCustomAttribute(
                    new CustomAttributeBuilder(
                        typeof(InternalsVisibleToAttribute).GetConstructor([typeof(string)])!,
                        ["DynamicProxyGenAssembly2"]));
            }

            return assembly.DefineDynamicModule(assemblyName);
        }

        public static object? GetNavigation(object principal)
            => FindProperty(principal, NavigationName).GetValue(principal);

        public static void SetNavigation(object principal, object dependent)
            => FindProperty(principal, NavigationName).SetValue(principal, dependent);

        public static void SetProperty(object principal, string name, object? value)
            => FindProperty(principal, name).SetValue(principal, value);

        private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        // The instance may be a proxy subclass, which cannot see the non-public accessors declared on its base type.
        private static PropertyInfo FindProperty(object principal, string name)
        {
            for (var type = principal.GetType(); type != null; type = type.BaseType)
            {
                var property = type.GetProperty(name, AnyInstance | BindingFlags.DeclaredOnly);

                // A proxy redeclares the property with only the accessors it could override, so skip incomplete declarations.
                if (property?.GetGetMethod(nonPublic: true) != null
                    && property.GetSetMethod(nonPublic: true) != null)
                {
                    return property;
                }
            }

            throw new InvalidOperationException($"Property '{name}' not found.");
        }

        // An indexer of type "object this[string key]" with trivial accessors: it is only used to build models.
        private static void DefineIndexer(TypeBuilder type, MethodAttributes getterVisibility, MethodAttributes setterVisibility)
        {
            type.SetCustomAttribute(
                new CustomAttributeBuilder(typeof(DefaultMemberAttribute).GetConstructor([typeof(string)])!, ["Item"]));

            var property = type.DefineProperty("Item", PropertyAttributes.None, typeof(object), [typeof(string)]);

            const MethodAttributes common = MethodAttributes.Virtual | MethodAttributes.NewSlot | MethodAttributes.HideBySig
                | MethodAttributes.SpecialName;

            var get = type.DefineMethod("get_Item", getterVisibility | common, typeof(object), [typeof(string)]);
            var getIl = get.GetILGenerator();
            getIl.Emit(OpCodes.Ldnull);
            getIl.Emit(OpCodes.Ret);

            var set = type.DefineMethod("set_Item", setterVisibility | common, typeof(void), [typeof(string), typeof(object)]);
            set.GetILGenerator().Emit(OpCodes.Ret);

            property.SetGetMethod(get);
            property.SetSetMethod(set);
        }

        private static void DefineProperty(
            TypeBuilder type,
            string name,
            Type propertyType,
            MethodAttributes getterVisibility,
            MethodAttributes setterVisibility)
        {
            var field = type.DefineField("_" + name, propertyType, FieldAttributes.Private);
            var property = type.DefineProperty(name, PropertyAttributes.None, propertyType, null);

            const MethodAttributes common = MethodAttributes.Virtual | MethodAttributes.NewSlot | MethodAttributes.HideBySig
                | MethodAttributes.SpecialName;

            var get = type.DefineMethod("get_" + name, getterVisibility | common, propertyType, Type.EmptyTypes);
            var getIl = get.GetILGenerator();
            getIl.Emit(OpCodes.Ldarg_0);
            getIl.Emit(OpCodes.Ldfld, field);
            getIl.Emit(OpCodes.Ret);

            var set = type.DefineMethod("set_" + name, setterVisibility | common, typeof(void), [propertyType]);
            var setIl = set.GetILGenerator();
            setIl.Emit(OpCodes.Ldarg_0);
            setIl.Emit(OpCodes.Ldarg_1);
            setIl.Emit(OpCodes.Stfld, field);
            setIl.Emit(OpCodes.Ret);

            property.SetGetMethod(get);
            property.SetSetMethod(set);
        }
    }
}
