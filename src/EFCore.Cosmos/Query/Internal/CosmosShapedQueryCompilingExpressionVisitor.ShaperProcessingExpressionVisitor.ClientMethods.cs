// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.Storage.Json;

namespace Microsoft.EntityFrameworkCore.Cosmos.Query.Internal;

public partial class CosmosShapedQueryCompilingExpressionVisitor
{
    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public static JsonReaderData CreateJsonReaderData(ReadOnlyMemory<byte> data, DbContext context)
        => new(data, ShaperProcessingExpressionVisitor.GetJsonReaderOptions(context));

    private sealed partial class ShaperProcessingExpressionVisitor
    {
        private static readonly MethodInfo CreateUnableToDiscriminateExceptionMethod
            = typeof(StructuralTypeShaperExpression).GetMethod("CreateUnableToDiscriminateException") ?? throw new UnreachableException();

        private static readonly byte[] WhiteSpaceBytes = Encoding.UTF8.GetBytes(" \t\r\n");
        private static readonly byte EndArrayByte = Encoding.UTF8.GetBytes("]")[0];
        private static readonly byte NextItemByte = Encoding.UTF8.GetBytes(",")[0];

        public static JsonReaderOptions GetJsonReaderOptions(DbContext context)
            => context.GetService<ICoreSingletonOptions>().JsonReaderOptions;

        public static ReadOnlyMemory<byte> ExtractDocuments(ReadOnlyMemory<byte> data, JsonReaderOptions readerOptions)
        {
            var documentsReader = new Utf8JsonReader(data.Span, readerOptions);

            documentsReader.Read();
            Debug.Assert(documentsReader.TokenType == JsonTokenType.StartObject);

            documentsReader.Read();
            while (documentsReader.TokenType == JsonTokenType.PropertyName)
            {
                if (documentsReader.ValueTextEquals("Documents"))
                {
                    documentsReader.Read();
                    var token = documentsReader.TokenType;
                    return token != JsonTokenType.StartArray
                        ? throw new InvalidOperationException(CoreStrings.JsonReaderInvalidTokenType(token))
                        : data[(int)documentsReader.BytesConsumed..];
                }

                documentsReader.Skip();
                documentsReader.Read();
            }

            throw new InvalidOperationException(CoreStrings.JsonReaderInvalidTokenType(documentsReader.TokenType));
        }

        public static bool TryMaterializeNextJsonCollectionItem<T>(
            QueryContext queryContext,
            ReadOnlyMemory<byte> data,
            Shaper<T> shaper,
            int ordinal,
            out int bytesConsumed,
            [NotNullWhen(true)] out T? result)
        {
            var startLength = data.Length;

            // Don't use Utf8JsonReader, because it will read the whole next token, which could be a big string.
            data = data.TrimStart(WhiteSpaceBytes);
            if (data.Span[0] == EndArrayByte)
            {
                bytesConsumed = startLength - data.Length + 1;
                result = default;
                return false;
            }

            bytesConsumed = startLength - data.Length;

            result = shaper(queryContext, data, ordinal, out var shaperBytesConsumed)!;

            // The shaper might be a constant expression, in which case it won't consume any bytes. In that case, we need to skip the next token.
            if (shaperBytesConsumed == 0)
            {
                var reader = new Utf8JsonReader(data.Span, GetJsonReaderOptions(queryContext.Context));
                reader.Read();
                reader.Skip();
                shaperBytesConsumed = (int)reader.BytesConsumed;
            }

            data = data[shaperBytesConsumed..];
            bytesConsumed += shaperBytesConsumed;

            SliceNextItemToken(data, out var bytesConsumedNextItem);
            bytesConsumed += bytesConsumedNextItem;

            return true;
        }

        private static readonly MethodInfo ShapeCollectionMethodInfo
            = typeof(ShaperProcessingExpressionVisitor).GetMethod(nameof(ShapeCollection), BindingFlags.NonPublic | BindingFlags.Static)
            ?? throw new UnreachableException();

        private static TCollection ShapeCollection<TElement, TCollection>(
            QueryContext queryContext,
            ReadOnlyMemory<byte> data,
            Func<object> creator,
            Shaper<TElement> shaper,
            out int bytesConsumed)
        {
            // TODO: throw a better exception for non ICollection navigations
            var collection = (ICollection<TElement>)creator();

            var reader = new Utf8JsonReader(data.Span, GetJsonReaderOptions(queryContext.Context));
            reader.Read();
            data = data[(int)reader.BytesConsumed..];
            bytesConsumed = (int)reader.BytesConsumed;

            if (reader.TokenType == JsonTokenType.Null)
            {
                // #35916
                return (TCollection)collection;
            }

            if (reader.TokenType != JsonTokenType.StartArray)
            {
                throw new InvalidOperationException(CoreStrings.JsonReaderInvalidTokenType(reader.TokenType));
            }

            int itemBytesConsumed;
            while (TryMaterializeNextJsonCollectionItem(queryContext, data, shaper, collection.Count + 1, out itemBytesConsumed, out var item))
            {
                collection.Add(item);
                data = data[itemBytesConsumed..];
                bytesConsumed += itemBytesConsumed;
            }

            bytesConsumed += itemBytesConsumed; // ']'

            return (TCollection)collection;
        }

        private static readonly MethodInfo SliceNextItemTokenMethodInfo
            = typeof(ShaperProcessingExpressionVisitor).GetMethod(nameof(SliceNextItemToken), BindingFlags.NonPublic | BindingFlags.Static)
            ?? throw new UnreachableException();

        private static ReadOnlyMemory<byte> SliceNextItemToken(ReadOnlyMemory<byte> data, out int bytesConsumed)
        {
            var startLength = data.Length;

            data = data.TrimStart(WhiteSpaceBytes);
            if (data.Span[0] == NextItemByte)
            {
                bytesConsumed = startLength - data.Length + 1;
                return data[1..];
            }

            bytesConsumed = startLength - data.Length;
            return data;
        }

        private static readonly MethodInfo CreateJsonReaderInvalidTokenTypeMethodInfo
            = typeof(ShaperProcessingExpressionVisitor).GetMethod(
                nameof(CreateJsonReaderInvalidTokenType), BindingFlags.NonPublic | BindingFlags.Static)
            ?? throw new UnreachableException();

        private static InvalidOperationException CreateJsonReaderInvalidTokenType(JsonTokenType jsonTokenType)
            => new(CoreStrings.JsonReaderInvalidTokenType(jsonTokenType));

        private static readonly MethodInfo CreateInvalidKeyValueMethodInfo
            = typeof(ShaperProcessingExpressionVisitor).GetMethod(
                nameof(CreateInvalidKeyValue), BindingFlags.NonPublic | BindingFlags.Static)
            ?? throw new UnreachableException();

        private static InvalidOperationException CreateInvalidKeyValue(
            IEntityType entityType,
            IReadOnlyList<IProperty> properties,
            object?[] keyValues)
            => new(
                CoreStrings.InvalidKeyValue(
                    entityType.DisplayName(),
                    properties[keyValues.Select((x, i) => (x, i)).First(x => x.x == null).i].Name));
    }
}
