// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Text.Json;

namespace Microsoft.EntityFrameworkCore.Storage.Json;

/// <summary>
///     Contains state for use with a <see cref="Utf8JsonReaderManager" />, abstracting the reading from a <see cref="Stream" /> or a buffer.
/// </summary>
public class JsonReaderData
{
    private readonly Stream? _stream;
    private ReadOnlyMemory<byte> _buffer;
    private byte[]? _mutableBuffer;
    private int _positionInBuffer;
    private int _bytesAvailable;
    private int _bytesRead;
    private JsonReaderState _readerState;

    /// <summary>
    ///     Creates a new <see cref="JsonReaderData" /> object to read JSON from the given buffer.
    /// </summary>
    /// <param name="buffer">The buffer containing UTF8 JSON bytes.</param>
    [Obsolete("Use the overload that accepts a JsonReaderOptions parameter instead.")]
    public JsonReaderData(ReadOnlyMemory<byte> buffer)
        : this(buffer, default)
    {
    }

    /// <summary>
    ///     Creates a reader over the given buffer using the specified JSON reader options.
    /// </summary>
    /// <param name="buffer">The buffer containing UTF8 JSON bytes.</param>
    /// <param name="options">The JSON reader options.</param>
    public JsonReaderData(ReadOnlyMemory<byte> buffer, JsonReaderOptions options)
    {
        _buffer = buffer;
        _bytesAvailable = buffer.Length;
        _readerState = new JsonReaderState(options);
    }

    /// <summary>
    ///     Creates a new <see cref="JsonReaderData" /> object to read JSON from the given stream.
    /// </summary>
    /// <param name="stream">The stream providing UTF8 JSON bytes.</param>
    public JsonReaderData(Stream stream)
        : this(stream, default)
    {
    }

    /// <summary>
    ///     Creates a reader over the given stream using the specified JSON reader options.
    /// </summary>
    /// <param name="stream">The stream providing UTF8 JSON bytes.</param>
    /// <param name="options">The JSON reader options.</param>
    public JsonReaderData(Stream stream, JsonReaderOptions options)
    {
        _readerState = new JsonReaderState(options);
        if (stream is MemoryStream memoryStream && memoryStream.TryGetBuffer(out var segment))
        {
            _buffer = segment.AsMemory()[(int)memoryStream.Position..];
            _bytesAvailable = _buffer.Length;
        }
        else
        {
            _stream = stream;
            _mutableBuffer = new byte[256];
            _buffer = _mutableBuffer;
            ReadBytes(0, _readerState);
        }
    }

    /// <summary>
    ///     The number of bytes read from the JSON data at the last captured state.
    /// </summary>
    public virtual int BytesConsumed
        => _bytesRead + _positionInBuffer;

    /// <summary>
    ///     Called to capture the state of the given <see cref="Utf8JsonReaderManager" /> so that a new <see cref="Utf8JsonReaderManager" />
    ///     can later be created to pick up at the same position in the JSON document.
    /// </summary>
    /// <param name="manager">The manager.</param>
    public virtual void CaptureState(ref Utf8JsonReaderManager manager)
    {
        _positionInBuffer += (int)manager.CurrentReader.BytesConsumed;
        _readerState = manager.CurrentReader.CurrentState;
    }

    /// <summary>
    ///     Called to read bytes from the stream.
    /// </summary>
    /// <param name="bytesConsumed">The bytes consumed so far.</param>
    /// <param name="state">The current <see cref="JsonReaderState" />.</param>
    /// <returns>The new <see cref="Utf8JsonReader" />, having read my bytes from the stream.</returns>
    public virtual Utf8JsonReader ReadBytes(int bytesConsumed, JsonReaderState state)
    {
        if (_stream == null)
        {
            _bytesAvailable = 0;
        }
        else
        {
            var buffer = _mutableBuffer!;
            var totalConsumed = bytesConsumed + _positionInBuffer;
            _bytesRead += totalConsumed;
            if (totalConsumed < _bytesAvailable)
            {
                var leftover = buffer.AsSpan(totalConsumed, _bytesAvailable - totalConsumed);

                if (leftover.Length == buffer.Length)
                {
                    Array.Resize(ref buffer, buffer.Length * 2);
                }

                leftover.CopyTo(buffer);
                _bytesAvailable = _stream.ReadAtLeast(
                        buffer.AsSpan(leftover.Length), buffer.Length - leftover.Length, throwOnEndOfStream: false)
                    + leftover.Length;
            }
            else
            {
                _bytesAvailable = _stream.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
            }

            _mutableBuffer = buffer;
            _buffer = buffer;
        }

        _positionInBuffer = 0;
        _readerState = state;

        return CreateReader();
    }

    /// <summary>
    ///     Creates a <see cref="Utf8JsonReader" /> for the current captured state.
    /// </summary>
    /// <returns>The new reader.</returns>
    public virtual Utf8JsonReader CreateReader()
        => new(
            _buffer.Span[_positionInBuffer..],
            isFinalBlock: _stream is null || _bytesAvailable != _buffer.Length,
            _readerState);
}
