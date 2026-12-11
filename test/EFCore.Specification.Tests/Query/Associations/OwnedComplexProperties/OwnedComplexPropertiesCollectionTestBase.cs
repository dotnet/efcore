// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Query.Associations.OwnedComplexProperties;

public abstract class OwnedComplexPropertiesCollectionTestBase<TFixture>(TFixture fixture)
    : AssociationsCollectionTestBase<TFixture>(fixture)
    where TFixture : OwnedComplexPropertiesFixtureBase, new()
{
    public override Task Distinct_projected(QueryTrackingBehavior queryTrackingBehavior)
        => Fixture.AssertOwnedTrackingQuery(queryTrackingBehavior, () => base.Distinct_projected(queryTrackingBehavior));
}
