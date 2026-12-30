// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Query.Associations.ComplexProperties;

namespace Microsoft.EntityFrameworkCore.Query.Associations.ComplexTableSplittingNestedJson;

public abstract class ComplexTableSplittingNestedJsonBulkUpdateRelationalTestBase<TFixture> : ComplexPropertiesBulkUpdateTestBase<TFixture>
    where TFixture : ComplexTableSplittingNestedJsonRelationalFixtureBase, new()
{
    public ComplexTableSplittingNestedJsonBulkUpdateRelationalTestBase(TFixture fixture, ITestOutputHelper testOutputHelper)
        : base(fixture)
    {
        Fixture.TestSqlLoggerFactory.Clear();
        Fixture.TestSqlLoggerFactory.SetTestOutputHelper(testOutputHelper);
    }

    // #36678 - ExecuteDelete on complex type
    public override Task Delete_required_associate()
        => AssertTranslationFailedWithDetails(RelationalStrings.ExecuteDeleteOnNonEntityType, base.Delete_required_associate);

    // #36678 - ExecuteDelete on complex type
    public override Task Delete_optional_associate()
        => AssertTranslationFailedWithDetails(RelationalStrings.ExecuteDeleteOnNonEntityType, base.Delete_optional_associate);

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

    #region Update a whole complex property that contains complex properties mapped to JSON, which isn't supported

    public override Task Update_associate_to_parameter()
        => AssertUpdateOverJsonNotSupported(nameof(RootEntity.RequiredAssociate), base.Update_associate_to_parameter);

    public override Task Update_associate_to_inline()
        => AssertUpdateOverJsonNotSupported(nameof(RootEntity.RequiredAssociate), base.Update_associate_to_inline);

    public override Task Update_associate_to_inline_with_lambda()
        => AssertUpdateOverJsonNotSupported(nameof(RootEntity.RequiredAssociate), base.Update_associate_to_inline_with_lambda);

    public override Task Update_associate_to_another_associate()
        => AssertUpdateOverJsonNotSupported(nameof(RootEntity.OptionalAssociate), base.Update_associate_to_another_associate);

    public override Task Update_associate_to_null()
        => AssertUpdateOverJsonNotSupported(nameof(RootEntity.OptionalAssociate), base.Update_associate_to_null);

    public override Task Update_associate_to_null_with_lambda()
        => AssertUpdateOverJsonNotSupported(nameof(RootEntity.OptionalAssociate), base.Update_associate_to_null_with_lambda);

    public override Task Update_associate_to_null_parameter()
        => AssertUpdateOverJsonNotSupported(nameof(RootEntity.OptionalAssociate), base.Update_associate_to_null_parameter);

    private static Task AssertUpdateOverJsonNotSupported(string associate, Func<Task> update)
        => AssertTranslationFailedWithDetails(
            RelationalStrings.ExecuteUpdateOverJsonIsNotSupported(
                $"RootEntity.{associate}#AssociateType.NestedCollection#NestedAssociateType"),
            update);

    #endregion

    protected void AssertSql(params string[] expected)
        => Fixture.TestSqlLoggerFactory.AssertBaseline(expected);

    protected void AssertExecuteUpdateSql(params string[] expected)
        => Fixture.TestSqlLoggerFactory.AssertBaseline(expected, forUpdate: true);
}
