// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.Storage.Json;

namespace Microsoft.EntityFrameworkCore.Cosmos.Storage.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public class CosmosTypeMapping : CoreTypeMapping
{
    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static CosmosTypeMapping Default { get; } = new(typeof(object));

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public CosmosTypeMapping(
        Type clrType,
        ValueComparer? comparer = null,
        ValueComparer? keyComparer = null,
        CoreTypeMapping? elementMapping = null,
        JsonValueReaderWriter? jsonValueReaderWriter = null)
        : base(
            new CoreTypeMappingParameters(
                clrType,
                converter: null,
                comparer,
                keyComparer,
                elementMapping: elementMapping,
                jsonValueReaderWriter: jsonValueReaderWriter))
    {
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected CosmosTypeMapping(CoreTypeMappingParameters parameters)
        : base(parameters)
    {
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public override CoreTypeMapping WithComposedConverter(
        ValueConverter? converter,
        ValueComparer? comparer = null,
        ValueComparer? keyComparer = null,
        CoreTypeMapping? elementMapping = null,
        JsonValueReaderWriter? jsonValueReaderWriter = null)
        => new CosmosTypeMapping(Parameters.WithComposedConverter(converter, comparer, keyComparer, elementMapping, jsonValueReaderWriter));

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override CoreTypeMapping Clone(CoreTypeMappingParameters parameters)
        => new CosmosTypeMapping(parameters);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual SqlParameter CreateParameter(string name, object? value)
        => CreateParameter(name, value, CosmosClientWrapper.JsonWriterOptions);

    /// <inheritdoc cref="CreateParameter(string, object)" />
    public virtual SqlParameter CreateParameter(string name, object? value, JsonWriterOptions writerOptions)
    {
        var normalized = NormalizeValue(value);

        // The reader/writer can only handle values of its own type. Collections of references report 'object' as their
        // value type, so they are not validated by this check either. Object-backed collections (e.g. a List<object> of
        // DateTimes) are serialized element by element through the element mapping, so that the elements get the same
        // representation as stored values. Anything else is left to the SDK serializer, as before.
        if (normalized is not null
            && (!JsonValueReaderWriter!.ValueType.IsInstanceOfType(normalized)
                || (JsonValueReaderWriter.ValueType == typeof(object) && ElementTypeMapping is not null)))
        {
            return TryCreateElementwiseParameter(name, normalized, writerOptions)
                ?? new SqlValueParameter(name, ConvertToProviderValue(value), writerOptions);
        }

        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, writerOptions))
        {
            if (normalized is not null || JsonValueReaderWriter!.HandlesNullWrites)
            {
                JsonValueReaderWriter!.ToJson(writer, normalized!);
            }
            else
            {
                writer.WriteNullValue();
            }
        }

        return new SqlRawJsonParameter(name, stream.ToArray());
    }

    private SqlParameter? TryCreateElementwiseParameter(string name, object value, JsonWriterOptions writerOptions)
    {
        var elementReaderWriter = ElementTypeMapping?.JsonValueReaderWriter;
        if (elementReaderWriter is null
            || value is string
            || value is not IEnumerable elements)
        {
            return null;
        }

        var elementType = elementReaderWriter.ValueType;

        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, writerOptions))
        {
            writer.WriteStartArray();
            foreach (var element in elements)
            {
                if (element is null)
                {
                    if (elementReaderWriter.HandlesNullWrites)
                    {
                        elementReaderWriter.ToJson(writer, null);
                    }
                    else
                    {
                        writer.WriteNullValue();
                    }
                }
                else if (elementType.IsInstanceOfType(element))
                {
                    elementReaderWriter.ToJson(writer, element);
                }
                else
                {
                    // The element isn't compatible with the element mapping, so serialize just this element as before.
                    JsonSerializer.Serialize(writer, element, element.GetType());
                }
            }

            writer.WriteEndArray();
        }

        return new SqlRawJsonParameter(name, stream.ToArray());
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual object? ConvertToProviderValue(object? value)
    {
        value = NormalizeValue(value);
        if (Converter != null && (value is not null || Converter.ConvertsNulls))
        {
            value = Converter.ConvertToProvider(value);
        }

        return value;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual string GenerateSqlLiteral(object? value)
        => GenerateSqlLiteral(value, CosmosClientWrapper.JsonWriterOptions);

    /// <inheritdoc cref="GenerateSqlLiteral(object)" />
    public virtual string GenerateSqlLiteral(object? value, JsonWriterOptions writerOptions)
    {
        value = NormalizeValue(value);
        return value is not null || JsonValueReaderWriter!.HandlesNullWrites
            ? ToCosmosJsonString(value, writerOptions)
            : "null";
    }

    private string ToCosmosJsonString(object? value, JsonWriterOptions writerOptions)
    {
        using var stream = new MemoryStream();
        using var writer = new Utf8JsonWriter(stream, writerOptions);

        JsonValueReaderWriter!.ToJson(writer, value);

        writer.Flush();

        return Encoding.UTF8.GetString(stream.GetBuffer(), 0, (int)stream.Length);
    }

    private object? NormalizeValue(object? value)
    {
        if (value is null)
        {
            return value;
        }

        var type = value.GetType();
        var unwrappedClrType = ClrType.UnwrapNullableType();

        // When Enum column is compared to constant the C# compiler put a constant of integer there
        // In some unknown cases for parameter we also see integer value.
        // So if CLR type is enum we need to convert integer value to enum value
        if (type.IsInteger()
            && unwrappedClrType.IsEnum)
        {
            return Enum.ToObject(unwrappedClrType, value);
        }

        // When Enum is cast manually our logic of removing implicit convert gives us enum value here
        // So if CLR type is integer we need to convert enum value to integer value
        if (type.IsEnum
            && unwrappedClrType.IsInteger())
        {
            return Convert.ChangeType(value, unwrappedClrType);
        }

        // Handle implicit conversions here to ensure the boxed value has the type expected by JsonValueReaderWriter. Otherwise, unboxing it will throw if the boxed type does not match (for example, value = (char)boxedInt).
        return type != unwrappedClrType && value is IConvertible ? Convert.ChangeType(value, unwrappedClrType) : value;
    }
}
