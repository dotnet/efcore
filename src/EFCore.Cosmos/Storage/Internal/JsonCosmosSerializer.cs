// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Text.Json;
using Microsoft.EntityFrameworkCore.Storage.Json;

namespace Microsoft.EntityFrameworkCore.Cosmos.Storage.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public class JsonCosmosSerializer : CosmosSerializer
{
    private readonly JsonReaderOptions _readerOptions;
    private readonly JsonWriterOptions _writerOptions;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public JsonCosmosSerializer()
#pragma warning disable EF1001 // Internal EF Core API usage.
        : this(default, JsonValueReaderWriter.DefaultWriterOptions)
#pragma warning restore EF1001
    {
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public JsonCosmosSerializer(JsonReaderOptions readerOptions, JsonWriterOptions writerOptions)
    {
        _readerOptions = readerOptions;
        _writerOptions = writerOptions;
    }

    /// <inheritdoc />
    public override T FromStream<T>(Stream stream)
    {
        using (stream)
        {
            if (typeof(Stream).IsAssignableFrom(typeof(T)))
            {
                return (T)(object)stream;
            }

            using var buffer = new MemoryStream();
            stream.CopyTo(buffer);
            var reader = new Utf8JsonReader(buffer.GetBuffer().AsSpan(0, (int)buffer.Length), _readerOptions);
            return JsonSerializer.Deserialize<T>(ref reader)!;
        }
    }

    /// <inheritdoc />
    public override Stream ToStream<T>(T input)
    {
        var stream = new MemoryStream();
        using var writer = new Utf8JsonWriter(stream, _writerOptions);
        JsonSerializer.Serialize(writer, input);
        writer.Flush();
        stream.Position = 0;
        return stream;
    }
}
