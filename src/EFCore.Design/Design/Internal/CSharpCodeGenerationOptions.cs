// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Design.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
/// <remarks>
///     Settings that apply to all C# code generated in the current scope, independently of the services that generate it.
///     Use <see cref="BeginScope" /> to set them and <see cref="Current" /> to read them.
/// </remarks>
public class CSharpCodeGenerationOptions
{
    private static readonly AsyncLocal<CSharpCodeGenerationOptions?> CurrentOptions = new();

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static CSharpCodeGenerationOptions? Current
        => CurrentOptions.Value;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    /// <param name="options">The options to use until the returned object is disposed.</param>
    /// <returns>An object that restores the previous options when disposed.</returns>
    public static IDisposable BeginScope(CSharpCodeGenerationOptions? options)
    {
        var scope = new Scope(CurrentOptions.Value);
        CurrentOptions.Value = options;
        return scope;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    /// <remarks>
    ///     When <see langword="true" />, every type in the generated code is written as <c>global::Namespace.Type</c>.
    /// </remarks>
    public virtual bool FullyQualifyTypes { get; init; }

    private sealed class Scope(CSharpCodeGenerationOptions? previous) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            CurrentOptions.Value = previous;
        }
    }
}
