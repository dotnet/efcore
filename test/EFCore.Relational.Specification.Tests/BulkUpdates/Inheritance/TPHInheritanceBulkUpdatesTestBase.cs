// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.TestModels.InheritanceModel;

namespace Microsoft.EntityFrameworkCore.BulkUpdates.Inheritance;

public abstract class TPHInheritanceBulkUpdatesTestBase<TFixture>(TFixture fixture, ITestOutputHelper testOutputHelper)
    : InheritanceBulkUpdatesRelationalTestBase<TFixture>(fixture, testOutputHelper)
    where TFixture : InheritanceBulkUpdatesRelationalFixtureBase, new()
{
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Update_with_interface_in_property_expression_and_pushdown(bool async)
        => AssertUpdate(
            async,
            ss => ss.Set<Coke>().OrderBy(c => c.Id).Skip(0),
            e => e,
            s => s.SetProperty(c => ((ISugary)c).SugarGrams, c => c.SugarGrams + 1),
            rowsAffectedCount: 1,
            (before, after) => Assert.Equal(before[0].SugarGrams + 1, after[0].SugarGrams));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Update_with_interface_in_first_property_expression_and_pushdown(bool async)
        => AssertUpdate(
            async,
            ss => ss.Set<Coke>().OrderBy(c => c.Id).Skip(0),
            e => e,
            s => s
                .SetProperty(c => ((ISugary)c).SugarGrams, c => c.SugarGrams + 1)
                .SetProperty(c => c.CaffeineGrams, c => c.CaffeineGrams + 1),
            rowsAffectedCount: 1,
            (before, after) =>
            {
                Assert.Equal(before[0].SugarGrams + 1, after[0].SugarGrams);
                Assert.Equal(before[0].CaffeineGrams + 1, after[0].CaffeineGrams);
            });
}
