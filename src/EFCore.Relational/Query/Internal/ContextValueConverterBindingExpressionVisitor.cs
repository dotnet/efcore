// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage.Internal;

namespace Microsoft.EntityFrameworkCore.Query.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public sealed class ContextValueConverterBindingExpressionVisitor(DbContext? context) : ExpressionVisitor
{
    /// <inheritdoc />
    protected override Expression VisitExtension(Expression node)
    {
        if (node is FromSqlExpression { Arguments: ConstantExpression { Value: object?[] values } } fromSql)
        {
            object?[]? newValues = null;
            for (var i = 0; i < values.Length; i++)
            {
                if (values[i] is SqlConstantExpression rawConstant)
                {
                    var newConstant = Visit(rawConstant);
                    if (!ReferenceEquals(newConstant, rawConstant))
                    {
                        newValues ??= (object?[])values.Clone();
                        newValues[i] = newConstant;
                    }
                }
            }

            return newValues is null ? fromSql : fromSql.Update(Expression.Constant(newValues, typeof(object[])));
        }

        if (node is SqlConstantExpression { TypeMapping.Converter: { } converter } constant
            && (constant.Value is not null || converter.ConvertsNulls))
        {
            return constant.ApplyTypeMapping(constant.TypeMapping.Clone(converter: new BoundContextValueConverter(converter, context)));
        }

        return base.VisitExtension(node);
    }
}
