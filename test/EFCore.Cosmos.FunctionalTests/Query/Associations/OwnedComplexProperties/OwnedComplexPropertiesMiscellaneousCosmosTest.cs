// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Query.Associations.OwnedComplexProperties;

public class OwnedComplexPropertiesMiscellaneousCosmosTest : OwnedComplexPropertiesMiscellaneousTestBase<OwnedComplexPropertiesCosmosFixture>
{
    public OwnedComplexPropertiesMiscellaneousCosmosTest(OwnedComplexPropertiesCosmosFixture fixture, ITestOutputHelper testOutputHelper)
        : base(fixture)
    {
        Fixture.TestSqlLoggerFactory.Clear();
        Fixture.TestSqlLoggerFactory.SetTestOutputHelper(testOutputHelper);
    }

    public override async Task Where_on_associate_scalar_property()
    {
        await base.Where_on_associate_scalar_property();

        AssertSql(
            """
SELECT VALUE c
FROM root c
WHERE (c["RequiredAssociate"]["Int"] = 8)
""");
    }

    public override async Task Where_on_optional_associate_scalar_property()
    {
        await base.Where_on_optional_associate_scalar_property();

        AssertSql(
            """
SELECT VALUE c
FROM root c
WHERE (c["OptionalAssociate"]["Int"] = 8)
""");
    }

    public override async Task Where_on_nested_associate_scalar_property()
    {
        await base.Where_on_nested_associate_scalar_property();

        AssertSql(
            """
SELECT VALUE c
FROM root c
WHERE (c["RequiredAssociate"]["RequiredNestedAssociate"]["Int"] = 8)
""");
    }

    private void AssertSql(params string[] expected)
        => Fixture.TestSqlLoggerFactory.AssertBaseline(expected);

    #region GroupBy

    // TODO: GroupBy, #17313
    public override Task GroupBy_OrderByDescending_First_on_associate_scalar_property()
        => AssertTranslationFailed(base.GroupBy_OrderByDescending_First_on_associate_scalar_property);

    // TODO: GroupBy, #17313
    public override Task GroupBy_MaxBy_on_associate_scalar_property()
        => AssertTranslationFailed(base.GroupBy_MaxBy_on_associate_scalar_property);

    // TODO: GroupBy, #17313
    public override Task GroupBy_Max_on_associate_scalar_property()
        => AssertTranslationFailed(base.GroupBy_Max_on_associate_scalar_property);

    // TODO: GroupBy, #17313
    public override Task GroupBy_Count_with_predicate_on_associate_scalar_property()
        => AssertTranslationFailed(base.GroupBy_Count_with_predicate_on_associate_scalar_property);

    #endregion GroupBy

    #region GroupBy element

    public override Task Where_on_root_property_on_GroupBy_First()
        => AssertTranslationFailed(base.Where_on_root_property_on_GroupBy_First);

    public override Task Where_on_associate_scalar_property_on_GroupBy_First()
        => AssertTranslationFailed(base.Where_on_associate_scalar_property_on_GroupBy_First);

    public override Task Where_on_nested_associate_scalar_property_on_GroupBy_First()
        => AssertTranslationFailed(base.Where_on_nested_associate_scalar_property_on_GroupBy_First);

    public override Task Select_multiple_associates_on_GroupBy_OrderByDescending_First()
        => AssertTranslationFailed(base.Select_multiple_associates_on_GroupBy_OrderByDescending_First);

    public override Task Select_multiple_associates_on_GroupBy_MaxBy()
        => AssertTranslationFailed(base.Select_multiple_associates_on_GroupBy_MaxBy);
    public override async Task Where_type_test_on_optional_associate()
    {
        await base.Where_type_test_on_optional_associate();

        AssertSql(
            """
SELECT VALUE c
FROM root c
WHERE ((c["OptionalAssociate"] != null) ?? false)
""");
    }

    public override Task Where_type_test_on_optional_associate_on_GroupBy_First()
        => AssertTranslationFailed(base.Where_type_test_on_optional_associate_on_GroupBy_First);

    public override Task Where_optional_associate_is_null_on_GroupBy_First()
        => AssertTranslationFailed(base.Where_optional_associate_is_null_on_GroupBy_First);

    public override Task OrderBy_associate_scalar_property_on_GroupBy_First()
        => AssertTranslationFailed(base.OrderBy_associate_scalar_property_on_GroupBy_First);

    #endregion GroupBy element

    [Fact]
    public virtual void Check_all_tests_overridden()
        => TestHelpers.AssertAllMethodsOverridden(GetType());
}
