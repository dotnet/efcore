// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Query.Associations.OwnedNavigations;

namespace Microsoft.EntityFrameworkCore.Query.Associations.OwnedJson;

public abstract class OwnedJsonProjectionRelationalTestBase<TFixture> : OwnedNavigationsProjectionTestBase<TFixture>
    where TFixture : OwnedJsonRelationalFixtureBase, new()
{
    public OwnedJsonProjectionRelationalTestBase(TFixture fixture, ITestOutputHelper testOutputHelper)
        : base(fixture)
    {
        fixture.TestSqlLoggerFactory.Clear();
        fixture.TestSqlLoggerFactory.SetTestOutputHelper(testOutputHelper);
    }

    public override Task Select_required_associate_via_optional_navigation(QueryTrackingBehavior queryTrackingBehavior)
        => AssertOwnedTrackingQuery(
            queryTrackingBehavior,
            () => base.Select_required_associate_via_optional_navigation(queryTrackingBehavior));

    public override Task SelectMany_associate_collection(QueryTrackingBehavior queryTrackingBehavior)
        => AssertFlattenedCollectionTrackingQuery(
            queryTrackingBehavior,
            "RootEntity.AssociateCollection#AssociateType",
            () => base.SelectMany_associate_collection(queryTrackingBehavior));

    public override Task SelectMany_nested_collection_on_required_associate(QueryTrackingBehavior queryTrackingBehavior)
        => AssertFlattenedCollectionTrackingQuery(
            queryTrackingBehavior,
            "RootEntity.RequiredAssociate#AssociateType.NestedCollection#NestedAssociateType",
            () => base.SelectMany_nested_collection_on_required_associate(queryTrackingBehavior));

    public override Task SelectMany_nested_collection_on_optional_associate(QueryTrackingBehavior queryTrackingBehavior)
        => AssertFlattenedCollectionTrackingQuery(
            queryTrackingBehavior,
            "RootEntity.OptionalAssociate#AssociateType.NestedCollection#NestedAssociateType",
            () => base.SelectMany_nested_collection_on_optional_associate(queryTrackingBehavior));

    private static async Task AssertFlattenedCollectionTrackingQuery(
        QueryTrackingBehavior queryTrackingBehavior,
        string entityType,
        Func<Task> test)
    {
        if (queryTrackingBehavior == QueryTrackingBehavior.TrackAll)
        {
            // Flattening the collection does not project the ordinal needed to track its elements.
            var exception = await Assert.ThrowsAsync<InvalidOperationException>(test);
            Assert.Equal(CoreStrings.InvalidKeyValue(entityType, "__synthesizedOrdinal"), exception.Message);
        }
        else
        {
            await test();
        }
    }

    protected void AssertSql(params string[] expected)
        => Fixture.TestSqlLoggerFactory.AssertBaseline(expected);
}
