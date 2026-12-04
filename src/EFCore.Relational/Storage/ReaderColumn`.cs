// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Diagnostics.CodeAnalysis;

namespace Microsoft.EntityFrameworkCore.Storage;

/// <summary>
///     <para>
///         An expected column in the relational data reader.
///     </para>
///     <para>
///         This type is typically used by database providers (and other extensions). It is generally
///         not used in application code.
///     </para>
/// </summary>
/// <remarks>
///     See <see href="https://aka.ms/efcore-docs-providers">Implementation of database providers and extensions</see>
///     for more information and examples.
/// </remarks>
public class ReaderColumn<T> : ReaderColumn
{
    private readonly Lazy<Func<DbDataReader, int[], T>>? _getFieldValue;
    private readonly SharedGetterKind _sharedGetterKind;
    private readonly int _ordinal;

    /// <summary>
    ///     Creates a new instance of the <see cref="ReaderColumn{T}" /> class.
    /// </summary>
    /// <param name="nullable">A value indicating if the column is nullable.</param>
    /// <param name="name">The name of the column.</param>
    /// <param name="property">The property being read if any, null otherwise.</param>
    /// <param name="getFieldValueExpression">A lambda expression to get field value for the column from the reader.</param>
    [Experimental(EFDiagnostics.PrecompiledQueryExperimental)]
    public ReaderColumn(
        bool nullable,
        string? name,
        IPropertyBase? property,
        Expression<Func<DbDataReader, int[], T>> getFieldValueExpression)
        : base(typeof(T), nullable, name, property, getFieldValueExpression)
    {
        _getFieldValue = new Lazy<Func<DbDataReader, int[], T>>(getFieldValueExpression.Compile);
        _ = _getFieldValue.Value;
    }

    private ReaderColumn(
        bool nullable,
        string? name,
        IPropertyBase? property,
        Expression<Func<DbDataReader, int[], T>> expression,
        Lazy<Func<DbDataReader, int[], T>>? getFieldValue,
        SharedGetterKind sharedGetterKind,
        int ordinal)
        : base(typeof(T), nullable, name, property, sharedGetterKind == SharedGetterKind.None ? expression : null!)
    {
        _sharedGetterKind = sharedGetterKind;
        _ordinal = ordinal;
        _getFieldValue = getFieldValue;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public static ReaderColumn<T> CreateBuffered(
        bool nullable,
        string? name,
        IPropertyBase? property,
        Expression<Func<DbDataReader, int[], T>> getFieldValueExpression,
        Func<DbDataReader, int[], T>? compiledGetter)
    {
        var body = getFieldValueExpression.Body;
        if (body is UnaryExpression { NodeType: ExpressionType.Convert, Type: var convertedType } conversion
            && convertedType == typeof(object))
        {
            body = conversion.Operand;
        }

        if (name is null
            && body is MethodCallExpression { Object: var receiver, Arguments: [ConstantExpression { Value: int ordinal }] } call
            && receiver == getFieldValueExpression.Parameters[0]
            && call.Method.DeclaringType == typeof(DbDataReader)
            && GetSharedGetterKind(call.Method) is { } sharedGetterKind)
        {
            return new ReaderColumn<T>(nullable, name, property, getFieldValueExpression, null, sharedGetterKind, ordinal);
        }

        var getFieldValue = compiledGetter is null
            ? new Lazy<Func<DbDataReader, int[], T>>(getFieldValueExpression.Compile)
            : new Lazy<Func<DbDataReader, int[], T>>(() => compiledGetter);
        return new ReaderColumn<T>(nullable, name, property, getFieldValueExpression, getFieldValue, SharedGetterKind.None, 0);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public override bool HasSharedGetter
        => _sharedGetterKind != SharedGetterKind.None;

    /// <summary>
    ///     Gets the field value for this column from the reader.
    /// </summary>
    /// <param name="reader">The data reader.</param>
    /// <param name="ordinal">The ordinal of the column.</param>
    /// <param name="indexMap">The index map for the column.</param>
    /// <returns>The field value.</returns>
    public virtual T GetFieldValue(DbDataReader reader, int ordinal, int[] indexMap)
    {
        if (_sharedGetterKind != SharedGetterKind.None)
        {
            return GetSharedFieldValue(reader, ordinal, _sharedGetterKind);
        }

        return _getFieldValue!.Value(reader, indexMap);
    }

    /// <summary>
    ///     Gets the field value for this column from the reader.
    /// </summary>
    /// <param name="reader">The data reader.</param>
    /// <param name="indexMap">The index map for the column.</param>
    /// <returns>The field value.</returns>
    [Obsolete("Use GetFieldValue(DbDataReader, int, int[]) instead.")]
    public virtual T GetFieldValue(DbDataReader reader, int[] indexMap)
        => GetFieldValue(reader, _ordinal, indexMap);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    protected override LambdaExpression CreateGetFieldValueExpression()
    {
        var reader = Expression.Parameter(typeof(DbDataReader), "dataReader");
        var indexMap = Expression.Parameter(typeof(int[]), "indexMap");
        Expression body = Expression.Call(reader, GetReaderMethod(_sharedGetterKind), Expression.Constant(_ordinal));
        if (body.Type != typeof(T))
        {
            body = Expression.Convert(body, typeof(T));
        }

        return Expression.Lambda<Func<DbDataReader, int[], T>>(body, reader, indexMap);
    }

    private static T GetSharedFieldValue(DbDataReader reader, int ordinal, SharedGetterKind getterKind)
        => getterKind switch
        {
            SharedGetterKind.FieldValue => reader.GetFieldValue<T>(ordinal),
            SharedGetterKind.Boolean => (T)(object)reader.GetBoolean(ordinal),
            SharedGetterKind.Byte => (T)(object)reader.GetByte(ordinal),
            SharedGetterKind.Char => (T)(object)reader.GetChar(ordinal),
            SharedGetterKind.DateTime => (T)(object)reader.GetDateTime(ordinal),
            SharedGetterKind.Decimal => (T)(object)reader.GetDecimal(ordinal),
            SharedGetterKind.Double => (T)(object)reader.GetDouble(ordinal),
            SharedGetterKind.Float => (T)(object)reader.GetFloat(ordinal),
            SharedGetterKind.Guid => (T)(object)reader.GetGuid(ordinal),
            SharedGetterKind.Int16 => (T)(object)reader.GetInt16(ordinal),
            SharedGetterKind.Int32 => (T)(object)reader.GetInt32(ordinal),
            SharedGetterKind.Int64 => (T)(object)reader.GetInt64(ordinal),
            SharedGetterKind.String => (T)(object)reader.GetString(ordinal),
            SharedGetterKind.StringFieldValue => (T)(object)reader.GetFieldValue<string>(ordinal),
            SharedGetterKind.BytesFieldValue => (T)(object)reader.GetFieldValue<byte[]>(ordinal),
            _ => throw new InvalidOperationException()
        };

    private static MethodInfo GetReaderMethod(SharedGetterKind getterKind)
        => getterKind switch
        {
            SharedGetterKind.FieldValue => typeof(DbDataReader).GetMethod(nameof(DbDataReader.GetFieldValue))!.MakeGenericMethod(typeof(T)),
            SharedGetterKind.Boolean => typeof(DbDataReader).GetMethod(nameof(DbDataReader.GetBoolean), [typeof(int)])!,
            SharedGetterKind.Byte => typeof(DbDataReader).GetMethod(nameof(DbDataReader.GetByte), [typeof(int)])!,
            SharedGetterKind.Char => typeof(DbDataReader).GetMethod(nameof(DbDataReader.GetChar), [typeof(int)])!,
            SharedGetterKind.DateTime => typeof(DbDataReader).GetMethod(nameof(DbDataReader.GetDateTime), [typeof(int)])!,
            SharedGetterKind.Decimal => typeof(DbDataReader).GetMethod(nameof(DbDataReader.GetDecimal), [typeof(int)])!,
            SharedGetterKind.Double => typeof(DbDataReader).GetMethod(nameof(DbDataReader.GetDouble), [typeof(int)])!,
            SharedGetterKind.Float => typeof(DbDataReader).GetMethod(nameof(DbDataReader.GetFloat), [typeof(int)])!,
            SharedGetterKind.Guid => typeof(DbDataReader).GetMethod(nameof(DbDataReader.GetGuid), [typeof(int)])!,
            SharedGetterKind.Int16 => typeof(DbDataReader).GetMethod(nameof(DbDataReader.GetInt16), [typeof(int)])!,
            SharedGetterKind.Int32 => typeof(DbDataReader).GetMethod(nameof(DbDataReader.GetInt32), [typeof(int)])!,
            SharedGetterKind.Int64 => typeof(DbDataReader).GetMethod(nameof(DbDataReader.GetInt64), [typeof(int)])!,
            SharedGetterKind.String => typeof(DbDataReader).GetMethod(nameof(DbDataReader.GetString), [typeof(int)])!,
            SharedGetterKind.StringFieldValue => typeof(DbDataReader).GetMethod(nameof(DbDataReader.GetFieldValue))!.MakeGenericMethod(typeof(string)),
            SharedGetterKind.BytesFieldValue => typeof(DbDataReader).GetMethod(nameof(DbDataReader.GetFieldValue))!.MakeGenericMethod(typeof(byte[])),
            _ => throw new InvalidOperationException()
        };

    private static SharedGetterKind? GetSharedGetterKind(MethodInfo method)
    {
        if (method.IsGenericMethod
            && method.Name == nameof(DbDataReader.GetFieldValue))
        {
            if (method.ReturnType == typeof(T))
            {
                return SharedGetterKind.FieldValue;
            }

            if (typeof(T) == typeof(object) && method.ReturnType == typeof(string))
            {
                return SharedGetterKind.StringFieldValue;
            }

            if (typeof(T) == typeof(object) && method.ReturnType == typeof(byte[]))
            {
                return SharedGetterKind.BytesFieldValue;
            }

            return null;
        }

        if (method.ReturnType == typeof(T))
        {
            return method.Name switch
            {
                nameof(DbDataReader.GetBoolean) when typeof(T) == typeof(bool) => SharedGetterKind.Boolean,
                nameof(DbDataReader.GetByte) when typeof(T) == typeof(byte) => SharedGetterKind.Byte,
                nameof(DbDataReader.GetChar) when typeof(T) == typeof(char) => SharedGetterKind.Char,
                nameof(DbDataReader.GetDateTime) when typeof(T) == typeof(DateTime) => SharedGetterKind.DateTime,
                nameof(DbDataReader.GetDecimal) when typeof(T) == typeof(decimal) => SharedGetterKind.Decimal,
                nameof(DbDataReader.GetDouble) when typeof(T) == typeof(double) => SharedGetterKind.Double,
                nameof(DbDataReader.GetFloat) when typeof(T) == typeof(float) => SharedGetterKind.Float,
                nameof(DbDataReader.GetGuid) when typeof(T) == typeof(Guid) => SharedGetterKind.Guid,
                nameof(DbDataReader.GetInt16) when typeof(T) == typeof(short) => SharedGetterKind.Int16,
                nameof(DbDataReader.GetInt32) when typeof(T) == typeof(int) => SharedGetterKind.Int32,
                nameof(DbDataReader.GetInt64) when typeof(T) == typeof(long) => SharedGetterKind.Int64,
                _ => null
            };
        }

        return typeof(T) == typeof(object) && method.Name == nameof(DbDataReader.GetString) && method.ReturnType == typeof(string)
            ? SharedGetterKind.String
            : null;
    }

    private enum SharedGetterKind : byte
    {
        None,
        FieldValue,
        Boolean,
        Byte,
        Char,
        DateTime,
        Decimal,
        Double,
        Float,
        Guid,
        Int16,
        Int32,
        Int64,
        String,
        StringFieldValue,
        BytesFieldValue
    }
}
