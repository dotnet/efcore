// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

// ReSharper disable once CheckNamespace
namespace Microsoft.EntityFrameworkCore.Sqlite.Query.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public class SqliteByteArrayMethodTranslator(ISqlExpressionFactory sqlExpressionFactory) : IMethodCallTranslator
{
    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual SqlExpression? Translate(
        SqlExpression? instance,
        MethodInfo method,
        IReadOnlyList<SqlExpression> arguments,
        IDiagnosticsLogger<DbLoggerCategory.Query> logger)
    {
        if (method.IsGenericMethod
            && method.DeclaringType == typeof(Enumerable)
            && method.Name == nameof(Enumerable.Contains)
            && arguments is [var source, var item]
            && source.Type == typeof(byte[]))
        {
            return sqlExpressionFactory.GreaterThan(
                sqlExpressionFactory.Function(
                    "instr",
                    [source, ToSingleByteBlob(item, source)],
                    nullable: true,
                    argumentsPropagateNullability: Statics.TrueArrays[2],
                    typeof(int)),
                sqlExpressionFactory.Constant(0));
        }

        if (method.IsGenericMethod
            && method.DeclaringType == typeof(Array)
            && method.Name == nameof(Array.IndexOf)
            && arguments is [var array, var indexOfItem]
            && array.Type == typeof(byte[]))
        {
            // instr is 1-based and returns 0 when the byte isn't found; subtracting 1 gives IndexOf's 0-based result
            // (and -1 when not found).
            return sqlExpressionFactory.Subtract(
                sqlExpressionFactory.Function(
                    "instr",
                    [array, ToSingleByteBlob(indexOfItem, array)],
                    nullable: true,
                    argumentsPropagateNullability: Statics.TrueArrays[2],
                    typeof(int)),
                sqlExpressionFactory.Constant(1));
        }

        return method.IsGenericMethod
            && method.DeclaringType == typeof(Enumerable)
            && method.Name == nameof(Enumerable.Any)
            && arguments is [var anySource]
            && anySource.Type == typeof(byte[])
                ? sqlExpressionFactory.GreaterThan(
                    sqlExpressionFactory.Function(
                        "length",
                        [anySource],
                        nullable: true,
                        argumentsPropagateNullability: Statics.TrueArrays[1],
                        typeof(int)),
                    sqlExpressionFactory.Constant(0))
                : null;
    }

    private SqlExpression ToSingleByteBlob(SqlExpression item, SqlExpression source)
        // A non-constant byte has to be turned into a one-byte BLOB. char() would produce TEXT (the UTF-8 encoding of
        // the code point), which makes instr() compare as text and gives wrong results for values above 0x7F.
        => item is SqlConstantExpression constantValue
            ? sqlExpressionFactory.Constant(new[] { (byte)constantValue.Value! }, source.TypeMapping)
            : sqlExpressionFactory.Function(
                "unhex",
                [
                    sqlExpressionFactory.Function(
                        "printf",
                        [sqlExpressionFactory.Constant("%02X"), item],
                        nullable: true,
                        argumentsPropagateNullability: Statics.FalseTrue,
                        typeof(string))
                ],
                nullable: true,
                argumentsPropagateNullability: Statics.TrueArrays[1],
                typeof(byte[]),
                source.TypeMapping);

    // See issue#16428
    //if (method.IsGenericMethod
    //    && method.GetGenericMethodDefinition().Equals(EnumerableMethods.FirstWithoutPredicate)
    //    && arguments[0].Type == typeof(byte[]))
    //{
    //    return _sqlExpressionFactory.Function(
    //        "unicode",
    //        new SqlExpression[]
    //        {
    //            _sqlExpressionFactory.Function(
    //                "substr",
    //                new SqlExpression[]
    //                {
    //                    arguments[0],
    //                    _sqlExpressionFactory.Constant(1),
    //                    _sqlExpressionFactory.Constant(1)
    //                },
    //                nullable: true,
    //                argumentsPropagateNullability: new[] { true, true, true },
    //                typeof(byte[]))
    //        },
    //        nullable: true,
    //        argumentsPropagateNullability: new[] { true },
    //        method.ReturnType);
    //}
}
