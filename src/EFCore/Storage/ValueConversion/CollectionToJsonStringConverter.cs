// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.CompilerServices;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using Microsoft.EntityFrameworkCore.Storage.Json;
using static System.Linq.Expressions.Expression;

namespace Microsoft.EntityFrameworkCore.Storage.ValueConversion;

/// <summary>
///     A value converter that converts a .NET primitive collection into a JSON string.
/// </summary>
public class CollectionToJsonStringConverter<TElement> : ValueConverter<IEnumerable<TElement>, string>
{
    private readonly JsonReaderOptions _readerOptions;
    private readonly JsonWriterOptions _writerOptions;

    private static readonly ConditionalWeakTable<JavaScriptEncoder, (char Start, char End)[]> AllowedUnicodeRanges = new();

    private static readonly MethodInfo ToJsonStringMethod
        = typeof(JsonValueReaderWriter).GetMethod(nameof(JsonValueReaderWriter.ToJsonString), [typeof(object), typeof(JsonWriterOptions)])!;

    private static readonly MethodInfo FromJsonStringMethod
        = typeof(JsonValueReaderWriter).GetMethod(
            nameof(JsonValueReaderWriter.FromJsonString), [typeof(string), typeof(object), typeof(JsonReaderOptions)])!;

    /// <summary>
    ///     Creates a new instance of this converter.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
    /// </remarks>
    /// <param name="collectionJsonReaderWriter">The reader/writer to use.</param>
    public CollectionToJsonStringConverter(JsonValueReaderWriter collectionJsonReaderWriter)
        : this(collectionJsonReaderWriter, default, JsonValueReaderWriter.DefaultWriterOptions)
    {
    }

    /// <summary>
    ///     Creates a converter using the given JSON reader and writer options.
    /// </summary>
    /// <param name="collectionJsonReaderWriter">The reader/writer to use.</param>
    /// <param name="readerOptions">The JSON reader options.</param>
    /// <param name="writerOptions">The JSON writer options.</param>
    public CollectionToJsonStringConverter(
        JsonValueReaderWriter collectionJsonReaderWriter,
        JsonReaderOptions readerOptions,
        JsonWriterOptions writerOptions)
        : base(
            ToJsonString(collectionJsonReaderWriter, writerOptions),
            FromJsonString(collectionJsonReaderWriter, readerOptions))
    {
        JsonReaderWriter = collectionJsonReaderWriter;
        _readerOptions = readerOptions;
        _writerOptions = writerOptions;
    }

    private static Expression<Func<IEnumerable<TElement>, string>> ToJsonString(
        JsonValueReaderWriter collectionJsonReaderWriter, JsonWriterOptions options)
    {
        var prm = Parameter(typeof(IEnumerable<TElement>), "v");

        return Lambda<Func<IEnumerable<TElement>, string>>(
            Call(
                collectionJsonReaderWriter.ConstructorExpression,
                ToJsonStringMethod,
                prm,
                CreateWriterOptionsExpression(options)),
            prm);
    }

    private static Expression<Func<string, IEnumerable<TElement>>> FromJsonString(
        JsonValueReaderWriter collectionJsonReaderWriter, JsonReaderOptions options)
    {
        var prm = Parameter(typeof(string), "v");

        return Lambda<Func<string, IEnumerable<TElement>>>(
            Convert(
                Call(
                    collectionJsonReaderWriter.ConstructorExpression,
                    FromJsonStringMethod,
                    prm,
                    Constant(null, typeof(object)),
                    CreateReaderOptionsExpression(options)),
                typeof(IEnumerable<TElement>)),
            prm);
    }

    /// <summary>
    ///     The reader/writer to use.
    /// </summary>
    public virtual JsonValueReaderWriter JsonReaderWriter { get; }

    /// <inheritdoc />
    public override Expression ConstructorExpression
        => _readerOptions.Equals(default(JsonReaderOptions)) && _writerOptions.Equals(JsonValueReaderWriter.DefaultWriterOptions)
            ? New(
                typeof(CollectionToJsonStringConverter<TElement>).GetConstructor([typeof(JsonValueReaderWriter)])!,
                JsonReaderWriter.ConstructorExpression)
            : New(
                typeof(CollectionToJsonStringConverter<TElement>).GetConstructor(
                    [typeof(JsonValueReaderWriter), typeof(JsonReaderOptions), typeof(JsonWriterOptions)])!,
                JsonReaderWriter.ConstructorExpression,
                CreateReaderOptionsExpression(_readerOptions),
                CreateWriterOptionsExpression(_writerOptions, forCompiledModel: true));

    /// <inheritdoc />
    public override Expression ConstructorExpressionWithoutMappingHints
        => ConstructorExpression;

    private static Expression CreateReaderOptionsExpression(JsonReaderOptions options)
        => MemberInit(
            New(typeof(JsonReaderOptions)),
            Bind(typeof(JsonReaderOptions).GetProperty(nameof(JsonReaderOptions.AllowTrailingCommas))!, Constant(options.AllowTrailingCommas)),
            Bind(typeof(JsonReaderOptions).GetProperty(nameof(JsonReaderOptions.AllowMultipleValues))!, Constant(options.AllowMultipleValues)),
            Bind(typeof(JsonReaderOptions).GetProperty(nameof(JsonReaderOptions.CommentHandling))!, Constant(options.CommentHandling)),
            Bind(typeof(JsonReaderOptions).GetProperty(nameof(JsonReaderOptions.MaxDepth))!, Constant(options.MaxDepth)));

    private static Expression CreateWriterOptionsExpression(JsonWriterOptions options, bool forCompiledModel = false)
    {
        var encoder = ReferenceEquals(options.Encoder, JavaScriptEncoder.Default)
            ? Property(null, typeof(JavaScriptEncoder).GetProperty(nameof(JavaScriptEncoder.Default))!)
            : ReferenceEquals(options.Encoder, JavaScriptEncoder.UnsafeRelaxedJsonEscaping)
                ? (Expression)Property(null, typeof(JavaScriptEncoder).GetProperty(nameof(JavaScriptEncoder.UnsafeRelaxedJsonEscaping))!)
                : forCompiledModel && options.Encoder?.GetType().Assembly == typeof(JavaScriptEncoder).Assembly
                    ? Call(
                        typeof(JavaScriptEncoder).GetMethod(nameof(JavaScriptEncoder.Create), [typeof(UnicodeRange[])])!,
                        NewArrayInit(
                            typeof(UnicodeRange),
                            AllowedUnicodeRanges.GetValue(options.Encoder, GetAllowedUnicodeRanges).Select(
                                range => Call(
                                    typeof(UnicodeRange).GetMethod(nameof(UnicodeRange.Create), [typeof(char), typeof(char)])!,
                                    Constant(range.Start),
                                    Constant(range.End)))))
                    : Constant(options.Encoder, typeof(JavaScriptEncoder));

        return MemberInit(
            New(typeof(JsonWriterOptions)),
            Bind(typeof(JsonWriterOptions).GetProperty(nameof(JsonWriterOptions.Encoder))!, encoder),
            Bind(typeof(JsonWriterOptions).GetProperty(nameof(JsonWriterOptions.Indented))!, Constant(options.Indented)),
            Bind(typeof(JsonWriterOptions).GetProperty(nameof(JsonWriterOptions.IndentCharacter))!, Constant(options.IndentCharacter)),
            Bind(typeof(JsonWriterOptions).GetProperty(nameof(JsonWriterOptions.IndentSize))!, Constant(options.IndentSize)),
            Bind(typeof(JsonWriterOptions).GetProperty(nameof(JsonWriterOptions.NewLine))!, Constant(options.NewLine)),
            Bind(typeof(JsonWriterOptions).GetProperty(nameof(JsonWriterOptions.MaxDepth))!, Constant(options.MaxDepth)),
            Bind(typeof(JsonWriterOptions).GetProperty(nameof(JsonWriterOptions.SkipValidation))!, Constant(options.SkipValidation)));
    }

    private static (char Start, char End)[] GetAllowedUnicodeRanges(JavaScriptEncoder encoder)
    {
        var ranges = new List<(char Start, char End)>();
        var start = -1;
        var previous = -1;

        for (var scalar = 0; scalar <= char.MaxValue; scalar++)
        {
            if (scalar is >= 0xD800 and <= 0xDFFF)
            {
                if (start >= 0)
                {
                    ranges.Add(((char)start, (char)previous));
                    start = -1;
                }

                continue;
            }

            if (!encoder.WillEncode(scalar))
            {
                if (start < 0)
                {
                    start = scalar;
                }

                previous = scalar;
            }
            else if (start >= 0)
            {
                ranges.Add(((char)start, (char)previous));
                start = -1;
            }
        }

        if (start >= 0)
        {
            ranges.Add(((char)start, (char)previous));
        }

        return ranges.ToArray();
    }
}
