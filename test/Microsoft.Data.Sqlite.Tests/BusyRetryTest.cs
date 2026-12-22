// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System;
using System.Collections.Generic;
using System.Threading;
using Microsoft.Data.Sqlite.Utilities;
using Xunit;
using static SQLitePCL.raw;

namespace Microsoft.Data.Sqlite;

public class BusyRetryTest
{
    [Theory]
    [InlineData(SQLITE_OK)]
    [InlineData(SQLITE_ROW)]
    [InlineData(SQLITE_DONE)]
    [InlineData(SQLITE_ERROR)]
    public void ShouldRetry_returns_false_for_non_busy_codes(int rc)
    {
        var sleeps = new List<int>();
        var retry = new BusyRetry(timeout: 30, sleep: sleeps.Add);

        Assert.False(retry.ShouldRetry(rc));
        Assert.Empty(sleeps);
    }

    [Theory]
    [InlineData(SQLITE_BUSY)]
    [InlineData(SQLITE_LOCKED)]
    [InlineData(SQLITE_LOCKED_SHAREDCACHE)]
    public void ShouldRetry_retries_immediately_first_then_uses_exponential_backoff(int rc)
    {
        var sleeps = new List<int>();
        var retry = new BusyRetry(timeout: 0, sleep: sleeps.Add);

        for (var i = 0; i < 7; i++)
        {
            Assert.True(retry.ShouldRetry(rc));
        }

        Assert.Equal([10, 20, 40, 80, 150, 150], sleeps);
    }

    [Fact]
    public void ShouldRetry_stops_when_timeout_exceeded()
    {
        var sleeps = new List<int>();
        var retry = new BusyRetry(timeout: 1, initialElapsed: TimeSpan.FromSeconds(1), sleep: sleeps.Add);

        Assert.False(retry.ShouldRetry(SQLITE_BUSY));
        Assert.Empty(sleeps);
    }

    [Fact]
    public void ShouldRetry_throws_when_cancelled()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var sleeps = new List<int>();
        var retry = new BusyRetry(timeout: 30, cancellationToken: cts.Token, sleep: sleeps.Add);

        Assert.Throws<OperationCanceledException>(() => retry.ShouldRetry(SQLITE_BUSY));
        Assert.Empty(sleeps);
    }

    [Fact]
    public void ShouldRetry_caps_final_sleep_to_remaining_timeout()
    {
        var sleeps = new List<int>();
        var retry = new BusyRetry(timeout: 1, initialElapsed: TimeSpan.FromMilliseconds(995), sleep: sleeps.Add);

        Assert.True(retry.ShouldRetry(SQLITE_BUSY));
        if (retry.ShouldRetry(SQLITE_BUSY))
        {
            Assert.Single(sleeps);
            Assert.InRange(sleeps[0], 1, 5);
        }
    }
}
