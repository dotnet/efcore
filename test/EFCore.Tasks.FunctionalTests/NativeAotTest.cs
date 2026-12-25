// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Tasks;

public class NativeAotTest(ToolingTestAssemblyFixture fixture) : PublishedDeploymentTestBase(fixture, native: true)
{
    protected override async Task RequirePrerequisitesAsync()
    {
        var reason = await Fixture.NativeAotUnsupportedReasonAsync();
        if (reason != null)
        {
            Assert.Fail(reason);
        }
    }
}
