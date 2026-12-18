// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.Infrastructure.Internal;

namespace Microsoft.EntityFrameworkCore.Storage.Json;

/// <summary>
///     Reads and writes the JSON value for a given model or provider value.
/// </summary>
/// <remarks>
///     <para>
///         Implementations of this type must inherit from the generic <see cref="JsonValueReaderWriter{TValue}" />.
///     </para>
///     <para>
///         A reader/writer formats values without changing their meaning. Changes to a value or its storage type must be
///         expressed using a value converter, with the reader/writer handling the converter's provider values. The formatter
///         must preserve the value read by the provider's normal scalar materialization. This cannot be validated; an
///         incompatible formatter can cause failures at runtime.
///     </para>
/// </remarks>
public abstract class JsonValueReaderWriter
{
    private static readonly ConditionalWeakTable<Type, JsonValueReaderWriter?> Instances = new();
    private static readonly ConcurrentDictionary<Type, MethodInfo> FromJsonTypedMethodCache = new();

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public static JsonWriterOptions DefaultWriterOptions { get; } = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public static JsonReaderOptions GetReaderOptions(DbContext? context)
        => context?.GetService<ICoreSingletonOptions>().JsonReaderOptions ?? default;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public static JsonWriterOptions GetWriterOptions(DbContext? context)
        => context?.GetService<ICoreSingletonOptions>().JsonWriterOptions ?? DefaultWriterOptions;

    /// <summary>
    ///     Ensures the external types extend from the generic <see cref="JsonValueReaderWriter{TValue}" />
    /// </summary>
    internal JsonValueReaderWriter()
    {
    }

    /// <summary>
    ///     If <see langword="true" />, then the nulls will be passed to the writer's
    ///     <see cref="ToJson(Utf8JsonWriter, object?, DbContext?)" /> method. Otherwise null
    ///     values will always be written as <see langword="null" />.
    /// </summary>
    /// <remarks>
    ///     The default is <see langword="false" />.
    /// </remarks>
    public virtual bool HandlesNullWrites { get; } = false;

    /// <summary>
    ///     Reads the value from a UTF8 JSON stream or buffer.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The <see cref="Utf8JsonReaderManager.CurrentReader" /> is at the node that contains the value to be read. The value should be read
    ///         as appropriate from the JSON, and then further converted as necessary.
    ///     </para>
    ///     <para>
    ///         Nulls are handled externally to this reader. That is, this method will never be called if the JSON value is "null".
    ///     </para>
    ///     <para>
    ///         In most cases, the value is represented in the JSON document as a simple property value--e.g. a number, boolean, or string.
    ///         However, it could be an array or sub-document. In this case, the <see cref="Utf8JsonReaderManager" /> should be used to parse
    ///         the JSON as appropriate.
    ///     </para>
    /// </remarks>
    /// <param name="manager">The <see cref="Utf8JsonReaderManager" /> for the JSON being read.</param>
    /// <param name="existingObject">Can be used to update an existing object, rather than create a new one.</param>
    /// <returns>The read value.</returns>
    [Obsolete("Use the overload that accepts a DbContext? context parameter.")]
    public abstract object FromJson(ref Utf8JsonReaderManager manager, object? existingObject);

    /// <summary>
    ///     Reads the value from JSON using the current context, when available.
    /// </summary>
    /// <param name="manager">The <see cref="Utf8JsonReaderManager" /> for the JSON being read.</param>
    /// <param name="context">The current context, or <see langword="null" />.</param>
    /// <param name="existingObject">Can be used to update an existing object, rather than create a new one.</param>
    /// <returns>The read value.</returns>
    public abstract object FromJson(
        ref Utf8JsonReaderManager manager, DbContext? context = null, object? existingObject = null);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public static MethodCallExpression CreateFromJsonExpression(
        Expression readerWriter, Expression readerManager, Expression context)
        => Expression.Call(
            readerWriter,
            FromJsonTypedMethodCache.GetOrAdd(
                readerWriter.Type,
                static type => type.GetMethod(
                    nameof(JsonValueReaderWriter<object>.FromJsonTyped),
                    [typeof(Utf8JsonReaderManager).MakeByRefType(), typeof(DbContext), typeof(object)])
                    ?? throw new UnreachableException()),
            readerManager,
            context,
            Expression.Default(typeof(object)));

    /// <summary>
    ///     Writes the value to JSON.
    /// </summary>
    /// <param name="writer">The <see cref="Utf8JsonWriter" /> into which the value should be written.</param>
    /// <param name="value">The value to write.</param>
    [Obsolete("Use the overload that accepts a DbContext? context parameter.")]
    public abstract void ToJson(Utf8JsonWriter writer, object? value);

    /// <summary>
    ///     Writes the value to JSON using the current context, when available.
    /// </summary>
    /// <param name="writer">The <see cref="Utf8JsonWriter" /> into which the value should be written.</param>
    /// <param name="value">The value to write.</param>
    /// <param name="context">The current context, or <see langword="null" />.</param>
    /// <remarks>
    ///     Query constants may be serialized and cached, so their serialized representation should be the same across contexts.
    /// </remarks>
    public abstract void ToJson(Utf8JsonWriter writer, object? value, DbContext? context = null);

    /// <summary>
    ///     The type of the value being read/written.
    /// </summary>
    public abstract Type ValueType { get; }

    /// <summary>
    ///     Reads the value from JSON in a string.
    /// </summary>
    /// <param name="json">The JSON to parse.</param>
    /// <param name="existingObject">Can be used to update an existing object, rather than create a new one.</param>
    /// <returns>The read value.</returns>
    [Obsolete("Use the overload that accepts a DbContext? context parameter.")]
    public object FromJsonString(string json, object? existingObject)
        => FromJsonString(json, null, existingObject);

    /// <summary>
    ///     Reads the value from JSON in a string using the current context, when available.
    /// </summary>
    /// <param name="json">The JSON to parse.</param>
    /// <param name="context">The current context, or <see langword="null" />.</param>
    /// <param name="existingObject">Can be used to update an existing object, rather than create a new one.</param>
    /// <returns>The read value.</returns>
    public object FromJsonString(string json, DbContext? context = null, object? existingObject = null)
        => FromJsonString(json, context, existingObject, GetReaderOptions(context));

    /// <summary>
    ///     Reads the value from JSON in a string using the given reader options.
    /// </summary>
    /// <param name="json">The JSON to parse.</param>
    /// <param name="context">The current context, or <see langword="null" />.</param>
    /// <param name="existingObject">Can be used to update an existing object, rather than create a new one.</param>
    /// <param name="options">The JSON reader options.</param>
    /// <returns>The read value.</returns>
    public object FromJsonString(string json, DbContext? context, object? existingObject, JsonReaderOptions options)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidOperationException(CoreStrings.EmptyJsonString);
        }

        var readerManager = new Utf8JsonReaderManager(new JsonReaderData(Encoding.UTF8.GetBytes(json), options), null);
        readerManager.MoveNext();
        return FromJson(ref readerManager, context, existingObject);
    }

    /// <summary>
    ///     Writes the value to a JSON string.
    /// </summary>
    /// <param name="value">The value to write.</param>
    /// <returns>The JSON representation of the given value.</returns>
    [Obsolete("Use the overload that accepts a DbContext? context parameter.")]
    public string ToJsonString(object? value)
        => ToJsonString(value, context: null);

    /// <summary>
    ///     Writes the value to a JSON string using the current context, when available.
    /// </summary>
    /// <remarks>
    ///     Uses relaxed JSON escaping by default. JSON produced with relaxed escaping should not be embedded directly in HTML.
    /// </remarks>
    /// <param name="value">The value to write.</param>
    /// <param name="context">The current context, or <see langword="null" />.</param>
    /// <returns>The JSON representation of the given value.</returns>
    public string ToJsonString(object? value, DbContext? context = null)
        => ToJsonString(value, context, GetWriterOptions(context));

    /// <summary>
    ///     Writes the value to a JSON string using the given writer options.
    /// </summary>
    /// <param name="value">The value to write.</param>
    /// <param name="context">The current context, or <see langword="null" />.</param>
    /// <param name="options">The JSON writer options.</param>
    /// <returns>The JSON representation of the given value.</returns>
    public string ToJsonString(object? value, DbContext? context, JsonWriterOptions options)
        => Encoding.UTF8.GetString(ToJsonBytes(value, options, context).Span);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public virtual ReadOnlyMemory<byte> ToJsonBytes(object? value, JsonWriterOptions options = default, DbContext? context = null)
    {
        using var stream = new MemoryStream();
        using var writer = new Utf8JsonWriter(stream, options);

        ToJson(writer, value, context);

        writer.Flush();
        return stream.GetBuffer().AsMemory(0, (int)stream.Length);
    }

    /// <summary>
    ///     Returns a string containg a JSON object whith the specified property and value.
    /// </summary>
    /// <param name="propertyName">The property name.</param>
    /// <param name="value">The value to write.</param>
    /// <returns>The JSON representation of a JSON object whith the specified property and value.</returns>
    [Obsolete("Use the overload that accepts a DbContext? context parameter.")]
    public virtual string ToJsonObjectString(string propertyName, object? value)
        => ToJsonObjectString(propertyName, value, context: null);

    /// <summary>
    ///     Returns a JSON object with the specified property and value using the current context, when available.
    /// </summary>
    /// <param name="propertyName">The property name.</param>
    /// <param name="value">The value to write.</param>
    /// <param name="context">The current context, or <see langword="null" />.</param>
    /// <returns>The JSON representation of a JSON object with the specified property and value.</returns>
    public virtual string ToJsonObjectString(string propertyName, object? value, DbContext? context = null)
        => ToJsonObjectString(propertyName, value, context, GetWriterOptions(context));

    /// <summary>
    ///     Writes a JSON object with the specified property and value using the given writer options.
    /// </summary>
    /// <param name="propertyName">The property name.</param>
    /// <param name="value">The value to write.</param>
    /// <param name="context">The current context, or <see langword="null" />.</param>
    /// <param name="options">The JSON writer options.</param>
    /// <returns>The JSON representation of the object.</returns>
    public virtual string ToJsonObjectString(string propertyName, object? value, DbContext? context, JsonWriterOptions options)
    {
        Check.NotNull(propertyName);

        using var stream = new MemoryStream();
        using var writer = new Utf8JsonWriter(stream, options);

        writer.WriteStartObject();
        writer.WritePropertyName(propertyName);
        if (value == null)
        {
            writer.WriteNullValue();
        }
        else
        {
            ToJson(writer, value, context);
        }

        writer.WriteEndObject();
        writer.Flush();

        return Encoding.UTF8.GetString(stream.GetBuffer(), 0, (int)stream.Length);
    }

    /// <summary>
    ///     Gets or creates a cached <see cref="JsonValueReaderWriter{TValue}" /> instance of the given type, using the <c>Instance</c>
    ///     property to get the singleton instance if possible.
    /// </summary>
    /// <remarks>
    ///     Reader/writer instances are shared and must be thread-safe.
    /// </remarks>
    /// <param name="readerWriterType">The type, which must inherit from <see cref="JsonValueReaderWriter{TValue}" />.</param>
    /// <returns>The reader/writer instance.</returns>
    /// <exception cref="InvalidOperationException">
    ///     if the type does not represent a
    ///     <see cref="JsonValueReaderWriter{TValue}" /> that can be instantiated.
    /// </exception>
    public static JsonValueReaderWriter? CreateFromType(Type? readerWriterType)
        => readerWriterType == null
            ? null
            : Instances.GetValue(
                readerWriterType,
                static type =>
                {
                    var instanceProperty = type.GetAnyProperty("Instance");
                    try
                    {
                        return instanceProperty != null
                            && instanceProperty.IsStatic()
                            && instanceProperty.GetMethod?.IsPublic == true
                            && type.IsAssignableFrom(instanceProperty.PropertyType)
                                ? (JsonValueReaderWriter?)instanceProperty.GetValue(null)
                                : (JsonValueReaderWriter?)Activator.CreateInstance(type);
                    }
                    catch (Exception e)
                    {
                        throw new InvalidOperationException(
                            CoreStrings.CannotCreateJsonValueReaderWriter(
                                type.ShortDisplayName()), e);
                    }
                });

    /// <summary>
    ///     The expression representing construction of this object.
    /// </summary>
    [Experimental(EFDiagnostics.PrecompiledQueryExperimental)]
    public abstract Expression ConstructorExpression { get; }
}
