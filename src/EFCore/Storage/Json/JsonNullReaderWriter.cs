// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Text.Json;

namespace Microsoft.EntityFrameworkCore.Storage.Json;

/// <summary>
///     Reads and writes JSON for <see langword="null" /> values.
/// </summary>
public sealed class JsonNullReaderWriter : JsonValueReaderWriter<object?>
{
    private static readonly PropertyInfo InstanceProperty = typeof(JsonNullReaderWriter).GetProperty(nameof(Instance))!;

    /// <summary>
    ///     The singleton instance of this stateless reader/writer.
    /// </summary>
    public static JsonNullReaderWriter Instance { get; } = new();

    private JsonNullReaderWriter()
    {
    }

    /// <inheritdoc />
    public override object? FromJsonTyped(ref Utf8JsonReaderManager manager, DbContext? context = null, object? existingObject = null)
        => null;

    /// <inheritdoc />
    public override void ToJsonTyped(Utf8JsonWriter writer, object? value, DbContext? context = null)
        => writer.WriteNullValue();

    /// <inheritdoc />
    public override Expression ConstructorExpression
        => Expression.Property(null, InstanceProperty);
}
