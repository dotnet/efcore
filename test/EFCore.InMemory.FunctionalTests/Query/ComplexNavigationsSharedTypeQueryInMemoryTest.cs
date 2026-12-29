// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Query;

public class ComplexNavigationsSharedTypeQueryInMemoryTest(ComplexNavigationsSharedTypeQueryInMemoryFixture fixture)
    : ComplexNavigationsSharedTypeQueryTestBase<ComplexNavigationsSharedTypeQueryInMemoryFixture>(fixture)
{
    public override Task Correlated_projection_with_first(bool async)
        => Task.CompletedTask;
}
