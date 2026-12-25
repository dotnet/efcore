// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Storage.Internal;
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

    /// <inheritdoc />
    public override Expression ConstructorExpressionForConversionOnly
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

    // This converter takes any IEnumerable<TElement>, so the first converter may produce a more specific type, like List<TElement>.
    // When reading, the collection that the JSON reader/writer creates is then cast to that type, so it must create that type. It
    // adds the elements through IList<TElement>, so it can't create other collections, such as HashSet<TElement>.
    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public override void ValidateComposedWithMismatchedType(ValueConverter firstConverter)
    {
        var collectionType = firstConverter.ProviderClrType;
        if (!ModelClrType.IsAssignableFrom(collectionType)
            || JsonReaderWriter is not IJsonCollectionReaderWriter collectionReaderWriter)
        {
            base.ValidateComposedWithMismatchedType(firstConverter);
            return;
        }

        var createdType = collectionReaderWriter.CollectionType;
        var canCreateList = typeof(IList<TElement>).IsAssignableFrom(createdType);
        if (!canCreateList
            || !collectionType.IsAssignableFrom(createdType))
        {
            throw new ArgumentException(
                CoreStrings.ConvertersCannotBeComposedForJsonCollection(
                    firstConverter.ModelClrType.ShortDisplayName(),
                    collectionType.ShortDisplayName(),
                    ModelClrType.ShortDisplayName(),
                    ProviderClrType.ShortDisplayName(),
                    (canCreateList ? createdType : typeof(List<TElement>)).ShortDisplayName()));
        }
    }
}
