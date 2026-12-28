// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.InMemory.Internal;

namespace Microsoft.EntityFrameworkCore.Query;

public class NorthwindWhereQueryInMemoryTest(NorthwindQueryInMemoryFixture<NoopModelCustomizer> fixture)
    : NorthwindWhereQueryTestBase<NorthwindQueryInMemoryFixture<NoopModelCustomizer>>(fixture)
{
    public override async Task<string> Where_simple_closure(bool async)
    {
        var queryString = await base.Where_simple_closure(async);

        Assert.Equal(InMemoryStrings.NoQueryStrings, queryString);

        return null!;
    }

    public override Task ElementAt_over_custom_projection_compared_to_not_null(bool async)
        => Task.CompletedTask;

    public override Task ElementAtOrDefault_over_custom_projection_compared_to_null(bool async)
        => Task.CompletedTask;

    // ElementAt/ElementAtOrDefault are not translated by the InMemory provider.
    public override Task ElementAtOrDefault_zero_over_queryable_projection_compared_to_null(bool async)
        => AssertTranslationFailed(() => base.ElementAtOrDefault_zero_over_queryable_projection_compared_to_null(async));

    public override Task ElementAtOrDefault_over_queryable_projection_compared_to_null(bool async)
        => AssertTranslationFailed(() => base.ElementAtOrDefault_over_queryable_projection_compared_to_null(async));

    public override Task Where_compare_constructed_equal(bool async)
        => Task.CompletedTask;

    public override Task Where_compare_constructed_multi_value_equal(bool async)
        => Task.CompletedTask;

    public override Task Where_compare_constructed_multi_value_not_equal(bool async)
        => Task.CompletedTask;

    public override Task Where_compare_tuple_constructed_equal(bool async)
        => Task.CompletedTask;

    public override Task Where_compare_tuple_constructed_multi_value_equal(bool async)
        => Task.CompletedTask;

    public override Task Where_compare_tuple_create_constructed_equal(bool async)
        => Task.CompletedTask;

    public override Task Where_compare_tuple_create_constructed_multi_value_equal(bool async)
        => Task.CompletedTask;

    public override Task Where_compare_tuple_constructed_multi_value_not_equal(bool async)
        => Task.CompletedTask;

    public override Task Where_compare_tuple_create_constructed_multi_value_not_equal(bool async)
        => Task.CompletedTask;
}
