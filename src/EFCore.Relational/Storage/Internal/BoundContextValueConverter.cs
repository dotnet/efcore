// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Storage.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs.
/// </summary>
public sealed class BoundContextValueConverter : ValueConverter
{
    private readonly ValueConverter _converter;
    private readonly DbContext? _context;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs.
    /// </summary>
    public BoundContextValueConverter(ValueConverter converter, DbContext? context)
        : base(converter.ConvertToProviderExpression, converter.ConvertFromProviderExpression, converter.MappingHints)
    {
        _converter = converter;
        _context = context;
    }

    internal DbContext? Context
        => _context;

    /// <inheritdoc />
    public override Func<object?, DbContext?, object?> ConvertToProvider
        => (value, _) => _converter.ConvertToProvider(value, _context);

    /// <inheritdoc />
    public override Func<object?, DbContext?, object?> ConvertFromProvider
        => (value, _) => _converter.ConvertFromProvider(value, _context);

    /// <inheritdoc />
    public override Type ModelClrType
        => _converter.ModelClrType;

    /// <inheritdoc />
    public override Type ProviderClrType
        => _converter.ProviderClrType;

    /// <inheritdoc />
    public override bool ConvertsNulls
        => _converter.ConvertsNulls;

    /// <inheritdoc />
    public override Expression ConstructorExpression
        => _converter.ConstructorExpression;
}
