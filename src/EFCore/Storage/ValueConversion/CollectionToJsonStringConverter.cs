// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Storage.Json;
using static System.Linq.Expressions.Expression;

namespace Microsoft.EntityFrameworkCore.Storage.ValueConversion;

/// <summary>
///     A value converter that converts a .NET primitive collection into a JSON string.
/// </summary>
public class CollectionToJsonStringConverter<TElement> : ValueConverter<IEnumerable<TElement>, string>
{
    private static readonly MethodInfo ToJsonStringMethod
        = typeof(JsonValueReaderWriter).GetMethod(nameof(JsonValueReaderWriter.ToJsonString), [typeof(object), typeof(DbContext)])!;

    private static readonly MethodInfo FromJsonStringMethod
        = typeof(JsonValueReaderWriter).GetMethod(
            nameof(JsonValueReaderWriter.FromJsonString), [typeof(string), typeof(DbContext), typeof(object)])!;

    /// <summary>
    ///     Creates a new instance of this converter.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
    /// </remarks>
    /// <param name="collectionJsonReaderWriter">The reader/writer to use.</param>
    public CollectionToJsonStringConverter(JsonValueReaderWriter collectionJsonReaderWriter)
        : base(
            ToJsonString(collectionJsonReaderWriter),
            FromJsonString(collectionJsonReaderWriter))
    {
        JsonReaderWriter = collectionJsonReaderWriter;
    }

    /// <inheritdoc />
    public override Expression ConstructorExpression
        => New(
            typeof(CollectionToJsonStringConverter<TElement>).GetConstructor([typeof(JsonValueReaderWriter)])!,
            JsonReaderWriter.ConstructorExpression);

    /// <inheritdoc />
    public override Expression ConstructorExpressionWithoutMappingHints
        => ConstructorExpression;

    private static Expression<Func<IEnumerable<TElement>, DbContext?, string>> ToJsonString(JsonValueReaderWriter jsonReaderWriter)
    {
        var value = Parameter(typeof(IEnumerable<TElement>), "v");
        var context = Parameter(typeof(DbContext), "context");
        return Lambda<Func<IEnumerable<TElement>, DbContext?, string>>(
            Call(jsonReaderWriter.ConstructorExpression, ToJsonStringMethod, value, context),
            value, context);
    }

    private static Expression<Func<string, DbContext?, IEnumerable<TElement>>> FromJsonString(JsonValueReaderWriter jsonReaderWriter)
    {
        var value = Parameter(typeof(string), "v");
        var context = Parameter(typeof(DbContext), "context");
        return Lambda<Func<string, DbContext?, IEnumerable<TElement>>>(
            Convert(
                Call(
                    jsonReaderWriter.ConstructorExpression,
                    FromJsonStringMethod,
                    value,
                    context,
                    Constant(null, typeof(object))),
                typeof(IEnumerable<TElement>)),
            value, context);
    }

    /// <summary>
    ///     The reader/writer to use.
    /// </summary>
    public virtual JsonValueReaderWriter JsonReaderWriter { get; }
}
