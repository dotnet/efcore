// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Globalization;
using System.Text.Json;

namespace Microsoft.EntityFrameworkCore.Storage.Json;

/// <summary>
///     Reads and writes JSON for <see cref="DateOnly" /> values.
/// </summary>
public sealed class JsonDateOnlyReaderWriter : JsonValueReaderWriter<DateOnly>
{
    private static readonly PropertyInfo InstanceProperty = typeof(JsonDateOnlyReaderWriter).GetProperty(nameof(Instance))!;

    /// <summary>
    ///     The singleton instance of this stateless reader/writer.
    /// </summary>
    public static JsonDateOnlyReaderWriter Instance { get; } = new();

    private JsonDateOnlyReaderWriter()
    {
    }

    /// <inheritdoc />
    public override DateOnly FromJsonTyped(ref Utf8JsonReaderManager manager, DbContext? context = null, object? existingObject = null)
        => DateOnly.Parse(manager.CurrentReader.GetString()!, CultureInfo.InvariantCulture);

    /// <inheritdoc />
    public override void ToJsonTyped(Utf8JsonWriter writer, DateOnly value, DbContext? context = null)
        => writer.WriteStringValue(value.ToString("o", CultureInfo.InvariantCulture));

    /// <inheritdoc />
    public override Expression ConstructorExpression
        => Expression.Property(null, InstanceProperty);
}
