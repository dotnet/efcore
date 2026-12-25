// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System;
using System.Threading;
using SQLitePCL;
using static SQLitePCL.raw;

namespace Microsoft.Data.Sqlite.Utilities;

internal static class IsBusyHelper
{
    public static bool IsBusy(int rc)
        => rc is SQLITE_LOCKED or SQLITE_BUSY or SQLITE_LOCKED_SHAREDCACHE;

    // SQLITE_BUSY_SNAPSHOT means that a connection holding a read transaction tried to write after another connection
    // committed. The read snapshot stays stale until the reading transaction ends, so retrying cannot succeed.
    // Use this overload when stepping a statement, which is where a write can be refused because of a stale snapshot.
    // Preparing a statement doesn't start a write transaction, so the retry loops for preparing and for connection
    // setup don't need it.
    public static bool IsBusy(int rc, sqlite3? db)
        => IsBusy(rc)
            && !(rc == SQLITE_BUSY
                && db is { IsInvalid: false }
                && sqlite3_extended_errcode(db) == SQLITE_BUSY_SNAPSHOT);
}

internal struct BusyRetry(
    int timeout,
    TimeSpan initialElapsed = default,
    CancellationToken cancellationToken = default,
    Action<int>? sleep = null)
{
    private const int InitialDelayMs = 10;
    private const int MaxDelayMs = 150;

    private readonly Action<int> _sleep = sleep ?? Thread.Sleep;
    private SharedStopwatch _timer = SharedStopwatch.StartNew();
    private int _nextDelayMs;

    public readonly TimeSpan Elapsed => _timer.Elapsed;

    public bool ShouldRetry(int rc, sqlite3? db = null, Action? beforeSleep = null)
    {
        if (!IsBusyHelper.IsBusy(rc, db))
        {
            return false;
        }

        if (timeout != 0
            && (initialElapsed + _timer.Elapsed).TotalMilliseconds >= timeout * 1000L)
        {
            return false;
        }

        beforeSleep?.Invoke();

        if (_nextDelayMs == 0)
        {
            // Retry immediately on the first busy result; subsequent retries use exponential backoff.
            _nextDelayMs = InitialDelayMs;
        }
        else
        {
            var delayMs = _nextDelayMs;
            if (timeout != 0)
            {
                var remainingMs = (int)Math.Ceiling(timeout * 1000L - (initialElapsed + _timer.Elapsed).TotalMilliseconds);
                if (remainingMs <= 0)
                {
                    return false;
                }

                delayMs = Math.Min(delayMs, remainingMs);
            }

            _sleep(delayMs);
            _nextDelayMs = Math.Min(_nextDelayMs * 2, MaxDelayMs);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return true;
    }
}
