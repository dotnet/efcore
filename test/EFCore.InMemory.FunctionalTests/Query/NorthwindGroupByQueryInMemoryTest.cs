// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.InMemory.Internal;

namespace Microsoft.EntityFrameworkCore.Query;

public class NorthwindGroupByQueryInMemoryTest(NorthwindQueryInMemoryFixture<NoopModelCustomizer> fixture)
    : NorthwindGroupByQueryTestBase<NorthwindQueryInMemoryFixture<NoopModelCustomizer>>(fixture)
{
    public override Task Final_GroupBy_property_entity(bool async)
        => AssertTranslationFailedWithDetails(
            () => base.Final_GroupBy_property_entity(async),
            InMemoryStrings.NonComposedGroupByNotSupported);

    public override Task Final_GroupBy_entity(bool async)
        => AssertTranslationFailedWithDetails(
            () => base.Final_GroupBy_entity(async),
            InMemoryStrings.NonComposedGroupByNotSupported);

    public override Task Final_GroupBy_property_entity_non_nullable(bool async)
        => AssertTranslationFailedWithDetails(
            () => base.Final_GroupBy_property_entity_non_nullable(async),
            InMemoryStrings.NonComposedGroupByNotSupported);

    public override Task Final_GroupBy_property_entity_by_identifier(bool async)
        => AssertTranslationFailedWithDetails(
            () => base.Final_GroupBy_property_entity_by_identifier(async),
            InMemoryStrings.NonComposedGroupByNotSupported);

    public override Task Final_GroupBy_property_anonymous_type(bool async)
        => AssertTranslationFailedWithDetails(
            () => base.Final_GroupBy_property_anonymous_type(async),
            InMemoryStrings.NonComposedGroupByNotSupported);

    public override Task Final_GroupBy_multiple_properties_entity(bool async)
        => AssertTranslationFailedWithDetails(
            () => base.Final_GroupBy_multiple_properties_entity(async),
            InMemoryStrings.NonComposedGroupByNotSupported);

    public override Task Final_GroupBy_complex_key_entity(bool async)
        => AssertTranslationFailedWithDetails(
            () => base.Final_GroupBy_complex_key_entity(async),
            InMemoryStrings.NonComposedGroupByNotSupported);

    public override Task Final_GroupBy_nominal_type_entity(bool async)
        => AssertTranslationFailedWithDetails(
            () => base.Final_GroupBy_nominal_type_entity(async),
            InMemoryStrings.NonComposedGroupByNotSupported);

    public override Task Final_GroupBy_property_anonymous_type_element_selector(bool async)
        => AssertTranslationFailedWithDetails(
            () => base.Final_GroupBy_property_anonymous_type_element_selector(async),
            InMemoryStrings.NonComposedGroupByNotSupported);

    public override Task Final_GroupBy_property_entity_Include_collection(bool async)
        => AssertTranslationFailedWithDetails(
            () => base.Final_GroupBy_property_entity_Include_collection(async),
            InMemoryStrings.NonComposedGroupByNotSupported);

    public override Task Final_GroupBy_property_entity_projecting_collection(bool async)
        => AssertTranslationFailedWithDetails(
            () => base.Final_GroupBy_property_entity_projecting_collection(async),
            InMemoryStrings.NonComposedGroupByNotSupported);

    public override Task Final_GroupBy_property_entity_projecting_collection_composed(bool async)
        => AssertTranslationFailedWithDetails(
            () => base.Final_GroupBy_property_entity_projecting_collection_composed(async),
            InMemoryStrings.NonComposedGroupByNotSupported);

    public override Task Final_GroupBy_property_entity_projecting_collection_and_single_result(bool async)
        => AssertTranslationFailedWithDetails(
            () => base.Final_GroupBy_property_entity_projecting_collection_and_single_result(async),
            InMemoryStrings.NonComposedGroupByNotSupported);

    public override Task Final_GroupBy_TagWith(bool async)
        => AssertTranslationFailedWithDetails(
            () => base.Final_GroupBy_TagWith(async),
            InMemoryStrings.NonComposedGroupByNotSupported);

    public override Task Final_GroupBy_nullable_value_type_key(bool async)
        => AssertTranslationFailedWithDetails(
            () => base.Final_GroupBy_nullable_value_type_key(async),
            InMemoryStrings.NonComposedGroupByNotSupported);

    public override Task Final_GroupBy_nullable_cast_over_optional_navigation(bool async)
        => AssertTranslationFailedWithDetails(
            () => base.Final_GroupBy_nullable_cast_over_optional_navigation(async),
            InMemoryStrings.NonComposedGroupByNotSupported);

    public override Task Final_GroupBy_anonymous_key_with_nullable_value_type(bool async)
        => AssertTranslationFailedWithDetails(
            () => base.Final_GroupBy_anonymous_key_with_nullable_value_type(async),
            InMemoryStrings.NonComposedGroupByNotSupported);

    public override Task Final_GroupBy_composite_key_with_nullable_value_type(bool async)
        => AssertTranslationFailedWithDetails(
            () => base.Final_GroupBy_composite_key_with_nullable_value_type(async),
            InMemoryStrings.NonComposedGroupByNotSupported);

    public override Task Final_GroupBy_nullable_value_type_key_as_object(bool async)
        => AssertTranslationFailedWithDetails(
            () => base.Final_GroupBy_nullable_value_type_key_as_object(async),
            InMemoryStrings.NonComposedGroupByNotSupported);

    // The in-memory provider can't apply a set operation to groupings whose elements are still projected, as string.Join needs.
    [Theory(Skip = "Set operation over an unflattened GroupBy")]
    public override Task Concat_of_projected_groupings_with_different_aggregate_arguments(bool async)
        => base.Concat_of_projected_groupings_with_different_aggregate_arguments(async);

    [Theory(Skip = "Set operation over an unflattened GroupBy")]
    public override Task Concat_of_projected_groupings_with_string_aggregate(bool async)
        => base.Concat_of_projected_groupings_with_string_aggregate(async);

    // The in-memory provider doesn't implement joining on a client-evaluated GroupBy result
    // (InMemoryQueryExpression.AddJoin throws NotImplementedException); unrelated to the fold under test.
    [Theory(Skip = "Issue#31209")]
    public override Task GroupBy_ValueTuple_projection_joined_on_tuple_member(bool async)
        => base.GroupBy_ValueTuple_projection_joined_on_tuple_member(async);

    [Theory(Skip = "Issue#31209")]
    public override Task GroupBy_Select_Anonymous_Type_With_Entire_Entity(bool async)
        => base.GroupBy_Select_Anonymous_Type_With_Entire_Entity(async);

    [Theory(Skip = "Issue#31209")]
    public override Task GroupBy_Select_Entire_Entity_Order(bool async)
        => base.GroupBy_Select_Entire_Entity_Order(async);

    [Theory(Skip = "Issue#31209")]
    public override Task GroupBy_Select_Entire_Entity_Where(bool async)
        => base.GroupBy_Select_Entire_Entity_Where(async);

    [Theory(Skip = "Issue#31209")]
    public override Task GroupBy_Select_Entire_Entity_Select(bool async)
        => base.GroupBy_Select_Entire_Entity_Select(async);

    [Theory(Skip = "Issue#31209")]
    public override Task GroupBy_Select_Entire_Entity_Where_Select(bool async)
        => base.GroupBy_Select_Entire_Entity_Where_Select(async);

    [Theory(Skip = "Issue#31209")]
    public override Task GroupBy_Select_Entire_Entity_FirstOrDefault_Where(bool async)
        => base.GroupBy_Select_Entire_Entity_FirstOrDefault_Where(async);

    [Theory(Skip = "Issue#31209")]
    public override Task GroupBy_ResultSelector_Entire_Entity_Where(bool async)
        => base.GroupBy_ResultSelector_Entire_Entity_Where(async);

    [Theory(Skip = "Issue#31209")]
    public override Task GroupBy_Select_Entire_Entity_GroupBy(bool async)
        => base.GroupBy_Select_Entire_Entity_GroupBy(async);

    [Theory(Skip = "Issue#31209")]
    public override Task GroupBy_Select_Entire_Entity_composite_key_Select(bool async)
        => base.GroupBy_Select_Entire_Entity_composite_key_Select(async);

    [Theory(Skip = "Issue#31209")]
    public override Task GroupBy_Select_Entire_Entity_OrderBy_navigation(bool async)
        => base.GroupBy_Select_Entire_Entity_OrderBy_navigation(async);

    [Theory(Skip = "Issue#31209")]
    public override Task GroupBy_Select_Entire_Entity_Select_navigation_member(bool async)
        => base.GroupBy_Select_Entire_Entity_Select_navigation_member(async);

    [Theory(Skip = "Issue#31209")]
    public override Task GroupBy_Select_Entire_Entity_Where_navigation(bool async)
        => base.GroupBy_Select_Entire_Entity_Where_navigation(async);

    [Theory(Skip = "Issue#31209")]
    public override Task GroupBy_Select_Entire_Entity_Select_referenced_twice(bool async)
        => base.GroupBy_Select_Entire_Entity_Select_referenced_twice(async);

    [Theory(Skip = "Issue#31209")]
    public override Task GroupBy_Select_Entire_Entity_Join(bool async)
        => base.GroupBy_Select_Entire_Entity_Join(async);

    [Theory(Skip = "Issue#31209")]
    public override Task GroupBy_Select_First_ordered_composed(bool async)
        => base.GroupBy_Select_First_ordered_composed(async);

    // The in-memory provider doesn't support composing LINQ operators over an inline collection.
    public override Task GroupBy_aggregate_as_element_of_inline_collection_composed_over(bool async)
        => AssertTranslationFailed(() => base.GroupBy_aggregate_as_element_of_inline_collection_composed_over(async));

    // The in-memory provider doesn't translate string.Join.
    public override Task GroupBy_let_ordered_elements_with_string_Join(bool async)
        => AssertTranslationFailed(() => base.GroupBy_let_ordered_elements_with_string_Join(async));

    public override Task GroupBy_Select_ordered_elements_composed_over_after_Take(bool async)
        => AssertTranslationFailed(() => base.GroupBy_Select_ordered_elements_composed_over_after_Take(async));

    public override Task SelectMany_correlated_GroupBy_Select_First_ordered(bool async)
        => Assert.ThrowsAsync<NotImplementedException>(() => base.SelectMany_correlated_GroupBy_Select_First_ordered(async));

    // The in-memory provider can't translate a navigation on the result of a FirstOrDefault() subquery in a grouping's
    // projection.
    public override Task GroupBy_aggregate_through_navigation_in_subquery_then_navigation_on_result(bool async)
        => AssertUnableToTranslateEFProperty(
            () => base.GroupBy_aggregate_through_navigation_in_subquery_then_navigation_on_result(async));

    public override Task GroupBy_aggregate_through_navigation_in_FirstOrDefault_then_required_navigation_on_result(bool async)
        => AssertUnableToTranslateEFProperty(
            () => base.GroupBy_aggregate_through_navigation_in_FirstOrDefault_then_required_navigation_on_result(async));

    public override Task GroupBy_Select_filtered_FirstOrDefault_then_required_navigation_on_result(bool async)
        => AssertUnableToTranslateEFProperty(
            () => base.GroupBy_Select_filtered_FirstOrDefault_then_required_navigation_on_result(async));
}
