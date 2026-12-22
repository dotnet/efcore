// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Xunit;

namespace Microsoft.EntityFrameworkCore.Infrastructure;

public class DebugViewTest
{
    [Fact]
    public void Debug_view_uses_the_requested_renderer()
    {
        var view = new DebugView(() => "Summary", () => "Detailed summary");

        Assert.Equal("Summary", view.ShortView);
        Assert.Equal("Detailed summary", view.LongView);
    }
}
