// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Query.Associations.ComplexProperties;

namespace Microsoft.EntityFrameworkCore.Query.Associations.ComplexJson;

public abstract class ComplexJsonBulkUpdateRelationalTestBase<TFixture> : ComplexPropertiesBulkUpdateTestBase<TFixture>
    where TFixture : ComplexJsonRelationalFixtureBase, new()
{
    public ComplexJsonBulkUpdateRelationalTestBase(TFixture fixture, ITestOutputHelper testOutputHelper)
        : base(fixture)
    {
        fixture.TestSqlLoggerFactory.Clear();
        fixture.TestSqlLoggerFactory.SetTestOutputHelper(testOutputHelper);
    }

    // #36678 - ExecuteDelete on complex type
    public override Task Delete_required_associate()
        => AssertTranslationFailedWithDetails(RelationalStrings.ExecuteDeleteOnNonEntityType, base.Delete_required_associate);

    // #36678 - ExecuteDelete on complex type
    public override Task Delete_optional_associate()
        => Assert.ThrowsAsync<InvalidOperationException>(base.Delete_optional_associate);

    // #36336
    public override Task Update_property_on_projected_associate_with_OrderBy_Skip()
        => AssertTranslationFailedWithDetails(
            RelationalStrings.ExecuteUpdateSubqueryNotSupportedOverComplexTypes("RootEntity.RequiredAssociate#AssociateType"),
            base.Update_property_on_projected_associate_with_OrderBy_Skip);

    // #36679: non-constant inline array/list translation
    public override Task Update_collection_referencing_the_original_collection()
        => Assert.ThrowsAsync<InvalidOperationException>(base.Update_collection_referencing_the_original_collection);

    // #36722: support ExecuteUpdate inside structural collections mapped to JSON
    public override Task Update_inside_structural_collection()
        => Assert.ThrowsAsync<InvalidOperationException>(base.Update_inside_structural_collection);

    [Fact]
    public virtual Task Update_property_inside_optional_associate_with_null_rows()
        => AssertUpdate(
            ss => ss.Set<RootEntity>(),
            e => e,
            s => s.SetProperty(c => c.OptionalAssociate!.String, "foo_updated"),
            rowsAffectedCount: 7,
            (before, after) =>
            {
                Assert.Contains(before, e => e.OptionalAssociate is null);
                Assert.Equal(before.Count, after.Count);

                for (var i = 0; i < before.Count; i++)
                {
                    if (before[i].OptionalAssociate is null)
                    {
                        Assert.Null(after[i].OptionalAssociate);
                    }
                    else
                    {
                        Assert.Equal("foo_updated", after[i].OptionalAssociate!.String);
                    }
                }
            });

    [Fact]
    public virtual Task Update_property_inside_optional_associate_filtered_not_null()
        => AssertUpdate(
            ss => ss.Set<RootEntity>().Where(c => c.OptionalAssociate != null),
            e => e,
            s => s.SetProperty(c => c.OptionalAssociate!.String, "foo_updated"),
            rowsAffectedCount: 6,
            (_, after) => Assert.All(after, e => Assert.Equal("foo_updated", e.OptionalAssociate!.String)));

    [Fact]
    public virtual Task Update_property_inside_optional_associate_filtered_property_not_null()
        => AssertUpdate(
            ss => ss.Set<RootEntity>().Where(c => c.OptionalAssociate!.String != null),
            e => e,
            s => s.SetProperty(c => c.OptionalAssociate!.String, "foo_updated"),
            rowsAffectedCount: 6,
            (_, after) => Assert.All(after, e => Assert.Equal("foo_updated", e.OptionalAssociate!.String)));

    [Fact]
    public virtual Task Update_property_inside_optional_associate_filtered_null_not_equal_property()
        => AssertUpdate(
            ss => ss.Set<RootEntity>().Where(c => null != c.OptionalAssociate!.String),
            e => e,
            s => s.SetProperty(c => c.OptionalAssociate!.String, "foo_updated"),
            rowsAffectedCount: 6,
            (_, after) => Assert.All(after, e => Assert.Equal("foo_updated", e.OptionalAssociate!.String)));

    [Fact]
    public virtual Task Update_property_inside_optional_associate_filter_not_ruling_out_null()
        => AssertUpdate(
            ss => ss.Set<RootEntity>().Where(c => c.OptionalAssociate != null || c.Id > 0),
            e => e,
            s => s.SetProperty(c => c.OptionalAssociate!.String, "foo_updated"),
            rowsAffectedCount: 7,
            (before, after) =>
            {
                Assert.Contains(before, e => e.OptionalAssociate is null);

                for (var i = 0; i < before.Count; i++)
                {
                    if (before[i].OptionalAssociate is null)
                    {
                        Assert.Null(after[i].OptionalAssociate);
                    }
                    else
                    {
                        Assert.Equal("foo_updated", after[i].OptionalAssociate!.String);
                    }
                }
            });

    protected void AssertSql(params string[] expected)
        => Fixture.TestSqlLoggerFactory.AssertBaseline(expected);

    protected void AssertExecuteUpdateSql(params string[] expected)
        => Fixture.TestSqlLoggerFactory.AssertBaseline(expected, forUpdate: true);
}
