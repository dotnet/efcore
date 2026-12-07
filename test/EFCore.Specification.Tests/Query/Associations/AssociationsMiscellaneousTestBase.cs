// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Query.Associations;

public abstract class AssociationsMiscellaneousTestBase<TFixture>(TFixture fixture) : QueryTestBase<TFixture>(fixture)
    where TFixture : AssociationsQueryFixtureBase, new()
{
    #region Simple filters

    [Fact]
    public virtual Task Where_on_associate_scalar_property()
        => AssertQuery(ss => ss.Set<RootEntity>().Where(e => e.RequiredAssociate.Int == 8));

    [Fact]
    public virtual Task Where_on_optional_associate_scalar_property()
        => AssertQuery(ss => ss.Set<RootEntity>().Where(e => e.OptionalAssociate!.Int == 8));

    [Fact]
    public virtual Task Where_on_nested_associate_scalar_property()
        => AssertQuery(ss => ss.Set<RootEntity>().Where(e => e.RequiredAssociate.RequiredNestedAssociate.Int == 8));

    #endregion Simple filters

    #region GroupBy

    [Fact]
    public virtual Task GroupBy_OrderByDescending_First_on_associate_scalar_property()
        => AssertQuery(ss => ss.Set<RootEntity>()
            .GroupBy(e => e.Id % 2)
            .Select(g => g.OrderByDescending(e => e.RequiredAssociate.Int).First()));

    [Fact]
    public virtual Task GroupBy_MaxBy_on_associate_scalar_property()
        => AssertQuery(ss => ss.Set<RootEntity>()
            .GroupBy(e => e.Id % 2)
            .Select(g => g.MaxBy(e => e.RequiredAssociate.Int)!));

    [Fact]
    public virtual Task GroupBy_Max_on_associate_scalar_property()
        => AssertQuery(
            ss => ss.Set<RootEntity>()
                .GroupBy(e => e.Id % 2)
                .Select(g => new { g.Key, Max = g.Max(e => e.RequiredAssociate.Int) }),
            elementSorter: e => e.Key);

    [Fact]
    public virtual Task GroupBy_Count_with_predicate_on_associate_scalar_property()
        => AssertQuery(
            ss => ss.Set<RootEntity>()
                .GroupBy(e => e.Id % 2)
                .Select(g => new { g.Key, Count = g.Count(e => e.RequiredAssociate.Int == 8) }),
            elementSorter: e => e.Key);

    #endregion GroupBy

    #region GroupBy element

    [Fact]
    public virtual Task Where_on_root_property_on_GroupBy_First()
        => AssertQuery(ss => ss.Set<RootEntity>()
            .GroupBy(e => e.Id % 2)
            .Select(g => g.OrderBy(e => e.Id).First(e => e.Id > 0))
            .Where(e => e.Id > 1));

    [Fact]
    public virtual Task Where_on_associate_scalar_property_on_GroupBy_First()
        => AssertQuery(ss => ss.Set<RootEntity>()
            .GroupBy(e => e.Id % 2)
            .Select(g => g.OrderBy(e => e.Id).First(e => e.Id > 0))
            .Where(e => e.RequiredAssociate.Int == 8));

    [Fact]
    public virtual Task Where_on_nested_associate_scalar_property_on_GroupBy_First()
        => AssertQuery(ss => ss.Set<RootEntity>()
            .GroupBy(e => e.Id % 2)
            .Select(g => g.OrderBy(e => e.Id).First(e => e.Id > 0))
            .Where(e => e.RequiredAssociate.RequiredNestedAssociate.Int == 8));

    // A type test is false for a null reference, so it must check that the optional associate is present
    [Fact]
    public virtual Task Where_type_test_on_optional_associate()
        => AssertQuery(ss => ss.Set<RootEntity>().Where(e => e.OptionalAssociate is AssociateType));

    // The first element of one of the groups has no associate while a later one does, so the presence must be checked after the element is
    // selected
    [Fact]
    public virtual Task Where_type_test_on_optional_associate_on_GroupBy_First()
        => AssertQuery(ss => ss.Set<RootEntity>()
            .GroupBy(e => e.Id % 2)
            .Select(g => g.OrderBy(e => e.Id).First(e => e.Id >= 4))
            .Where(e => e.OptionalAssociate is AssociateType));

    [Fact]
    public virtual Task Where_optional_associate_is_null_on_GroupBy_First()
        => AssertQuery(ss => ss.Set<RootEntity>()
            .GroupBy(e => e.Id % 2)
            .Select(g => g.OrderBy(e => e.Id).First(e => e.Id >= 4))
            .Where(e => e.OptionalAssociate == null));

    [Fact]
    public virtual Task OrderBy_associate_scalar_property_on_GroupBy_First()
        => AssertQuery(
            ss => ss.Set<RootEntity>()
                .GroupBy(e => e.Id % 2)
                .Select(g => g.OrderByDescending(e => e.Id).First())
                .OrderBy(e => e.RequiredAssociate.Int)
                .ThenBy(e => e.Id),
            assertOrder: true);

    [Fact]
    public virtual Task Select_multiple_associates_on_GroupBy_OrderByDescending_First()
        => AssertQuery(
            ss => ss.Set<RootEntity>()
                .GroupBy(e => e.Id % 2)
                .Select(g => g.OrderByDescending(e => e.Id).First())
                .OrderByDescending(e => e.RequiredAssociate.Int)
                .ThenBy(e => e.Id)
                .Select(e => new { e.Id, e.RequiredAssociate, e.RequiredAssociate.RequiredNestedAssociate }),
            assertOrder: true,
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.Id, a.Id);
                AssertEqual(e.RequiredAssociate, a.RequiredAssociate);
                AssertEqual(e.RequiredNestedAssociate, a.RequiredNestedAssociate);
            });

    [Fact]
    public virtual Task Select_multiple_associates_on_GroupBy_MaxBy()
        => AssertQuery(
            ss => ss.Set<RootEntity>()
                .GroupBy(e => e.Id % 2)
                .Select(g => g.MaxBy(e => e.Id)!)
                .OrderByDescending(e => e.RequiredAssociate.Int)
                .ThenBy(e => e.Id)
                .Select(e => new { e.Id, e.RequiredAssociate, e.RequiredAssociate.RequiredNestedAssociate }),
            assertOrder: true,
            elementAsserter: (e, a) =>
            {
                Assert.Equal(e.Id, a.Id);
                AssertEqual(e.RequiredAssociate, a.RequiredAssociate);
                AssertEqual(e.RequiredNestedAssociate, a.RequiredNestedAssociate);
            });

    #endregion GroupBy element
}
