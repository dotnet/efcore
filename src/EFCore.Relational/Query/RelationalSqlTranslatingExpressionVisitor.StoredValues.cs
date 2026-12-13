// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace Microsoft.EntityFrameworkCore.Query;

public partial class RelationalSqlTranslatingExpressionVisitor
{
    /// <summary>
    ///     Translates the stored form of a value-converted value into the value as the database would hold it with no value
    ///     converter, using the format that the converter's <see cref="StoredValueSemantics" /> describe.
    /// </summary>
    /// <param name="storedValue">The stored value, typed and mapped as what is in the database.</param>
    /// <param name="format">The format of the stored value.</param>
    /// <param name="modelClrType">The type of the value in the model.</param>
    /// <param name="convertedValue">The value-converted expression that <paramref name="storedValue" /> was made from.</param>
    /// <returns>The translated value, or <see langword="null" /> if the provider cannot translate this format.</returns>
    protected virtual SqlExpression? TranslateStoredValueToNative(
        SqlExpression storedValue,
        StoredValueFormat format,
        Type modelClrType,
        SqlExpression convertedValue)
    {
        if (FindNativeTypeMapping(modelClrType, convertedValue) is not { } nativeTypeMapping)
        {
            return null;
        }

        switch (format)
        {
            case StoredValueTable table:
                var whenClauses = new List<CaseWhenClause>(table.Entries.Count);
                foreach (var (stored, model) in table.Entries)
                {
                    whenClauses.Add(
                        new CaseWhenClause(
                            _sqlExpressionFactory.Constant(stored, storedValue.Type, storedValue.TypeMapping),
                            _sqlExpressionFactory.Constant(model, modelClrType, nativeTypeMapping)));
                }

                return _sqlExpressionFactory.Case(storedValue, whenClauses, elseResult: null);

            case var _ when format == StoredValueFormat.InvariantText:
                return _sqlExpressionFactory.Convert(storedValue, modelClrType, nativeTypeMapping);

            default:
                return null;
        }
    }

    /// <summary>
    ///     Finds the type mapping that a value of the given model type has when it is stored with no value converter.
    /// </summary>
    /// <param name="modelClrType">The type of the value in the model.</param>
    /// <param name="convertedValue">The value-converted expression that is being translated.</param>
    /// <returns>The type mapping, or <see langword="null" /> if the provider does not store this type natively.</returns>
    protected virtual RelationalTypeMapping? FindNativeTypeMapping(Type modelClrType, SqlExpression convertedValue)
        // The model is not consulted: a conversion configured for every property of this type is not the native form.
        => Dependencies.TypeMappingSource.FindMapping(modelClrType);

    /// <summary>
    ///     Finds the property behind the first column in the given expression that has the expression's type mapping.
    /// </summary>
    /// <param name="convertedValue">A value-converted expression.</param>
    /// <returns>The property, or <see langword="null" /> if the expression is not made from a mapped column.</returns>
    protected static IProperty? FindConvertedProperty(SqlExpression convertedValue)
    {
        var finder = new ConvertedColumnFinder(convertedValue.TypeMapping);
        finder.Visit(convertedValue);
        return finder.Property;
    }

    private SqlExpression? MakeComparison(ExpressionType operatorType, SqlExpression left, SqlExpression right)
    {
        var ordering = operatorType is ExpressionType.LessThan or ExpressionType.LessThanOrEqual or ExpressionType.GreaterThan
            or ExpressionType.GreaterThanOrEqual;

        if (ordering || operatorType is ExpressionType.Equal or ExpressionType.NotEqual)
        {
            (left, right) = AlignStoredValues(left, right, ordering);
        }

        return _sqlExpressionFactory.MakeBinary(operatorType, left, right, typeMapping: null);
    }

    // Makes the two sides of a comparison comparable by value where their stored forms are not.
    private (SqlExpression Left, SqlExpression Right) AlignStoredValues(SqlExpression left, SqlExpression right, bool ordering)
    {
        var convertLeft = ordering && !PreservesOrder(left);
        var convertRight = ordering && !PreservesOrder(right);

        if (convertLeft || convertRight)
        {
            // The other side has to be the native value too. Where it is a parameter or a constant it has no type mapping yet
            // and gets the native one by inference.
            convertLeft |= HasFormat(left);
            convertRight |= HasFormat(right);
        }
        else
        {
            // Both stored forms work for this comparison, but they differ, for example a column compared with the MAX of
            // another that had to be converted. Compare the native values.
            convertLeft = HasFormat(left) && right.TypeMapping is not null && !IsStoredLike(left, right);
            convertRight = HasFormat(right) && left.TypeMapping is not null && !IsStoredLike(right, left);
        }

        return (convertLeft ? ConvertStoredValueToNative(left) : left, convertRight ? ConvertStoredValueToNative(right) : right);

        static bool HasFormat(SqlExpression expression)
            => expression.TypeMapping?.StoredValueSemantics?.Format is not null;

        static bool IsStoredLike(SqlExpression expression, SqlExpression other)
            => StoredClrType(expression) == StoredClrType(other);

        static Type StoredClrType(SqlExpression expression)
            => (expression.TypeMapping!.Converter?.ProviderClrType ?? expression.TypeMapping.ClrType).UnwrapNullableType();
    }

    /// <summary>
    ///     Makes a value that the database is to sort, or to take the minimum or maximum of, sort like the model values: where
    ///     it is value-converted and its stored form sorts differently, the result is the value as the database would hold it
    ///     with no value converter.
    /// </summary>
    /// <param name="expression">The value.</param>
    /// <returns>The value to sort by.</returns>
    /// <exception cref="InvalidOperationException">The stored form sorts differently and cannot be translated.</exception>
    public virtual SqlExpression ConvertToOrderable(SqlExpression expression)
        => PreservesOrder(expression) ? expression : ConvertStoredValueToNative(expression);

    // The stored form may be compared as it is where the converter says it sorts like the model values, and where it is what
    // the provider stores for this type anyway, in which case there is no other form to compare.
    private bool PreservesOrder(SqlExpression expression)
        => expression.TypeMapping is not { StoredValueSemantics.PreservesOrder: false, Converter: { } converter }
            || FindNativeTypeMapping(converter.ModelClrType.UnwrapNullableType(), expression) is { Converter: { } nativeConverter }
            && nativeConverter.ProviderClrType == converter.ProviderClrType;

    private SqlExpression ConvertStoredValueToNative(SqlExpression expression)
    {
        var typeMapping = expression.TypeMapping!;
        var converter = typeMapping.Converter!;

        if (typeMapping.StoredValueSemantics!.Format is { } format)
        {
            // The same expression, seen as what is stored.
            var storedTypeMapping = Dependencies.TypeMappingSource.FindMapping(
                converter.ProviderClrType, typeMapping.StoreType, unicode: typeMapping.IsUnicode, size: typeMapping.Size);
            var storedValue = new ClrTypeChangeExpression(expression, converter.ProviderClrType, storedTypeMapping);

            if (TranslateStoredValueToNative(storedValue, format, converter.ModelClrType.UnwrapNullableType(), expression) is { } native)
            {
                return _sqlExpressionFactory.ApplyDefaultTypeMapping(native);
            }
        }

        throw new InvalidOperationException(
            RelationalStrings.StoredValueOrderingNotSupported(
                converter.ModelClrType.ShortDisplayName(), converter.GetType().ShortDisplayName()));
    }

    private sealed class ConvertedColumnFinder(RelationalTypeMapping? typeMapping) : ExpressionVisitor
    {
        public IProperty? Property { get; private set; }

        [return: NotNullIfNotNull(nameof(node))]
        public override Expression? Visit(Expression? node)
        {
            if (Property is null
                && node is ColumnExpression { Column: { } column } columnExpression
                && Equals(columnExpression.TypeMapping, typeMapping))
            {
                Property = column.PropertyMappings.FirstOrDefault()?.Property;
            }

            return Property is null && node is not ShapedQueryExpression and not SelectExpression ? base.Visit(node) : node;
        }
    }
}
