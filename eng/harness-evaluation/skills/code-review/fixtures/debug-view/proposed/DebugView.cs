// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System;
using System.Diagnostics;

namespace Microsoft.EntityFrameworkCore.Infrastructure;

/// <summary>
///     A placeholder for lazily-generated debug strings that can be expanded in the debugger.
/// </summary>
public class DebugView
{
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private readonly Func<string> _toShortDebugString;

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private readonly Func<string> _toLongDebugString;

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private string? _shortView;

    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private string? _longView;

    /// <summary>
    ///     Constructs a debug view with delegates for short and long debug strings.
    /// </summary>
    public DebugView(Func<string> toShortDebugString, Func<string> toLongDebugString)
    {
        _toShortDebugString = toShortDebugString;
        _toLongDebugString = toLongDebugString;
    }

    /// <summary>
    ///     The long-form, detailed debug string.
    /// </summary>
    public virtual string LongView
        => _longView ??= _toLongDebugString();

    /// <summary>
    ///     The short-form, less-detailed debug string.
    /// </summary>
    public virtual string ShortView
        => _shortView ??= _toShortDebugString();
}
