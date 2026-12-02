// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Text.Json;

namespace Microsoft.EntityFrameworkCore.Storage.Json;

/// <summary>
///     Reads and writes JSON for <see langword="double" /> values.
/// </summary>
public sealed class JsonDoubleReaderWriter : JsonValueReaderWriter<double>
{
    private static readonly PropertyInfo InstanceProperty = typeof(JsonDoubleReaderWriter).GetProperty(nameof(Instance))!;

    /// <summary>
    ///     The singleton instance of this stateless reader/writer.
    /// </summary>
    public static JsonDoubleReaderWriter Instance { get; } = new();

    private JsonDoubleReaderWriter()
    {
    }

    /// <inheritdoc />
    public override double FromJsonTyped(ref Utf8JsonReaderManager manager, DbContext? context = null, object? existingObject = null)
        => manager.CurrentReader.GetDouble();

    /// <inheritdoc />
    public override void ToJsonTyped(Utf8JsonWriter writer, double value, DbContext? context = null)
        => writer.WriteNumberValue(value);

    /// <inheritdoc />
    public override Expression ConstructorExpression
        => Expression.Property(null, InstanceProperty);
}
