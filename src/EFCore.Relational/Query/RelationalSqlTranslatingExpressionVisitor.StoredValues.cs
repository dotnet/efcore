// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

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
    ///     Translates a value as the database would hold it with no value converter into the stored form that a value
    ///     converter gives it, using the format that the converter's <see cref="StoredValueSemantics" /> describe. This is
    ///     used where a value-converted column is compared with a value computed by the database, so that the column is
    ///     compared as it is stored and the comparison can use an index.
    /// </summary>
    /// <param name="nativeValue">The value, mapped with no value converter.</param>
    /// <param name="format">The format of the stored value.</param>
    /// <param name="storedTypeMapping">The type mapping of the value-converted value that the result is compared with.</param>
    /// <returns>
    ///     The translated value with <paramref name="storedTypeMapping" /> as its type mapping, or <see langword="null" /> if the
    ///     provider cannot translate this format.
    /// </returns>
    protected virtual SqlExpression? TranslateNativeValueToStored(
        SqlExpression nativeValue,
        StoredValueFormat format,
        RelationalTypeMapping storedTypeMapping)
        => null;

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

    private static readonly MethodInfo FindValuesSatisfyingMethod
        = typeof(RelationalSqlTranslatingExpressionVisitor).GetMethod(
            nameof(FindValuesSatisfying), BindingFlags.NonPublic | BindingFlags.Static)!;

    private int _storedValueListCount;

    private SqlExpression? MakeComparison(ExpressionType operatorType, SqlExpression left, SqlExpression right)
    {
        var ordering = operatorType is ExpressionType.LessThan or ExpressionType.LessThanOrEqual or ExpressionType.GreaterThan
            or ExpressionType.GreaterThanOrEqual;

        if (ordering || operatorType is ExpressionType.Equal or ExpressionType.NotEqual)
        {
            if (ordering
                && (TranslateToStoredValueList(operatorType, left, right)
                    ?? TranslateToStoredValueList(Flip(operatorType), right, left)) is { } valueList)
            {
                return valueList;
            }

            (left, right) = AlignStoredValues(left, right, ordering);
        }

        return _sqlExpressionFactory.MakeBinary(operatorType, left, right, typeMapping: null);

        static ExpressionType Flip(ExpressionType operatorType)
            => operatorType switch
            {
                ExpressionType.LessThan => ExpressionType.GreaterThan,
                ExpressionType.LessThanOrEqual => ExpressionType.GreaterThanOrEqual,
                ExpressionType.GreaterThan => ExpressionType.LessThan,
                _ => ExpressionType.LessThanOrEqual
            };
    }

    // An ordering comparison of a value whose stored forms are a known list with a constant or a parameter becomes a test for
    // the stored forms of the values that satisfy it. Unlike a conversion of the stored value, that can use an index.
    private SqlExpression? TranslateToStoredValueList(ExpressionType operatorType, SqlExpression storedSide, SqlExpression valueSide)
    {
        if (storedSide.TypeMapping is not { StoredValueSemantics.Format: StoredValueTable table, Converter: { } converter }
            || StoredFormCompares(storedSide, ordering: true))
        {
            return null;
        }

        var modelClrType = converter.ModelClrType.UnwrapNullableType();
        var modelValues = table.Entries.Select(e => e.Value).Distinct().ToList();

        switch (valueSide)
        {
            case SqlConstantExpression { Value: { } value }:
                value = ToModelValue(value, modelClrType);

                return _sqlExpressionFactory.In(
                    storedSide,
                    modelValues
                        .Where(v => Satisfies(operatorType, Comparer<object>.Default.Compare(v, value)))
                        .Select(v => _sqlExpressionFactory.Constant(v, modelClrType))
                        .ToList());

            case SqlParameterExpression parameter:
                // The values that satisfy the comparison depend on the parameter, so they are found when the query is executed.
                var valueExtractor = Expression.Lambda(
                    Expression.Call(
                        FindValuesSatisfyingMethod.MakeGenericMethod(modelClrType),
                        QueryCompilationContext.QueryContextParameter,
                        Expression.Constant(parameter.Name),
                        Expression.Constant(operatorType),
                        Expression.NewArrayInit(modelClrType, modelValues.Select(v => Expression.Constant(v, modelClrType)))),
                    QueryCompilationContext.QueryContextParameter);

                var queryParameter = _queryCompilationContext.RegisterRuntimeParameter(
                    $"{parameter.Name}_values{_storedValueListCount++}", valueExtractor);

                return Visit(queryParameter) is SqlParameterExpression listParameter
                    ? _sqlExpressionFactory.In(storedSide, listParameter)
                    : null;

            default:
                return null;
        }
    }

    private static List<T> FindValuesSatisfying<T>(QueryContext queryContext, string parameterName, ExpressionType operatorType, T[] values)
        => queryContext.Parameters[parameterName] is { } value
            ? values.Where(v => Satisfies(operatorType, Comparer<T>.Default.Compare(v, (T)ToModelValue(value, typeof(T))))).ToList()
            : [];

    private static object ToModelValue(object value, Type modelClrType)
        => modelClrType.IsInstanceOfType(value)
            ? value
            : modelClrType.IsEnum
                ? Enum.ToObject(modelClrType, value)
                : Convert.ChangeType(value, modelClrType, CultureInfo.InvariantCulture);

    private static bool Satisfies(ExpressionType operatorType, int comparison)
        => operatorType switch
        {
            ExpressionType.LessThan => comparison < 0,
            ExpressionType.LessThanOrEqual => comparison <= 0,
            ExpressionType.GreaterThan => comparison > 0,
            _ => comparison >= 0
        };

    /// <summary>
    ///     Makes two values that the database is to compare with each other comparable by their model values: a
    ///     value-converted side whose stored form does not compare like the model values becomes the value as the database
    ///     would hold it with no value converter.
    /// </summary>
    /// <param name="left">The left side.</param>
    /// <param name="right">The right side.</param>
    /// <param name="ordering">
    ///     <see langword="true" /> for an ordering comparison, <see langword="false" /> for a comparison for equality.
    /// </param>
    /// <returns>The two sides to compare.</returns>
    /// <exception cref="InvalidOperationException">A stored form compares differently and cannot be translated.</exception>
    public virtual (SqlExpression Left, SqlExpression Right) AlignStoredValues(SqlExpression left, SqlExpression right, bool ordering)
    {
        // A value computed by the database that has no type mapping yet would be given the other side's type mapping by
        // inference, as if it were a parameter to be converted. It is a native value.
        left = MapComputedValueNatively(left, right);
        right = MapComputedValueNatively(right, left);

        var leftCompares = StoredFormCompares(left, ordering);
        var rightCompares = StoredFormCompares(right, ordering);

        if (!leftCompares || !rightCompares)
        {
            // The other side has to be the native value too. Where it is a parameter or a constant it has no type mapping yet
            // and gets the native one by inference.
            return (leftCompares ? TryConvertStoredValueToNative(left) ?? left : ConvertStoredValueToNative(left, ordering),
                rightCompares ? TryConvertStoredValueToNative(right) ?? right : ConvertStoredValueToNative(right, ordering));
        }

        if (left.TypeMapping is null
            || right.TypeMapping is null
            || IsStoredLike(left, right))
        {
            return (left, right);
        }

        // Two numbers of different types are compared by value by the database. Keys and foreign keys are always compared for
        // equality as they are stored, also where a foreign key is stored differently from the key it references.
        if (StoredClrType(left).IsNumeric() && StoredClrType(right).IsNumeric()
            || !ordering && (IsKeyOrForeignKey(left) || IsKeyOrForeignKey(right)))
        {
            return (left, right);
        }

        // Both stored forms work for this comparison, but they differ. Where one side is a native value, such as another column
        // or the current time, convert it to the stored form of the other, which is then compared as it is.
        if (TryConvertNativeValueToStored(right, left) is { } storedRight)
        {
            return (left, storedRight);
        }

        if (TryConvertNativeValueToStored(left, right) is { } storedLeft)
        {
            return (storedLeft, right);
        }

        // Otherwise compare the native values, for example a column with the MAX of another that had to be converted.
        var nativeLeft = TryConvertStoredValueToNative(left);
        var nativeRight = TryConvertStoredValueToNative(right);

        if (nativeLeft is null && IsNativeValueOf(right, left)
            || nativeRight is null && IsNativeValueOf(left, right))
        {
            var converter = (nativeLeft is null && IsNativeValueOf(right, left) ? left : right).TypeMapping!.Converter!;

            throw new InvalidOperationException(
                RelationalStrings.StoredValueMixedComparisonNotSupported(
                    converter.ModelClrType.ShortDisplayName(), converter.GetType().ShortDisplayName()));
        }

        return (nativeLeft ?? left, nativeRight ?? right);
    }

    // COALESCE and CASE pass their operands through, so a parameter in them is still converted like the column it is compared
    // with. A function, arithmetic or a cast computes a new value.
    private SqlExpression MapComputedValueNatively(SqlExpression expression, SqlExpression other)
        => expression.TypeMapping is null
            && other.TypeMapping is { StoredValueSemantics: not null, Converter: { } converter }
            && !IsDefaultConversion(converter)
            && expression is SqlFunctionExpression { Name: not "COALESCE" }
                or SqlBinaryExpression { OperatorType: not ExpressionType.Coalesce }
                or SqlUnaryExpression { OperatorType: ExpressionType.Negate or ExpressionType.Convert }
                ? _sqlExpressionFactory.ApplyDefaultTypeMapping(expression)
                : expression;

    // Whether the value is one of the model type of the other side's value converter, mapped with no value converter.
    private bool IsNativeValueOf(SqlExpression value, SqlExpression converted)
        => converted.TypeMapping is { StoredValueSemantics: not null, Converter: { } converter }
            && !IsDefaultConversion(converter)
            && value.TypeMapping is { } valueTypeMapping
            && (valueTypeMapping.Converter is null || IsDefaultConversion(valueTypeMapping.Converter))
            && value.Type.UnwrapNullableType() == converter.ModelClrType.UnwrapNullableType();

    private SqlExpression? TryConvertNativeValueToStored(SqlExpression value, SqlExpression converted)
        => IsNativeValueOf(value, converted) && converted.TypeMapping is { StoredValueSemantics.Format: { } format } storedTypeMapping
            ? TranslateNativeValueToStored(value, format, storedTypeMapping)
            : null;

    /// <summary>
    ///     Makes a value that the database is to sort, or to take the minimum or maximum of, sort like the model values: where
    ///     it is value-converted and its stored form sorts differently, the result is the value as the database would hold it
    ///     with no value converter.
    /// </summary>
    /// <param name="expression">The value.</param>
    /// <returns>The value to sort by.</returns>
    /// <exception cref="InvalidOperationException">The stored form sorts differently and cannot be translated.</exception>
    public virtual SqlExpression ConvertToOrderable(SqlExpression expression)
        => StoredFormCompares(expression, ordering: true) ? expression : ConvertStoredValueToNative(expression, ordering: true);

    /// <summary>
    ///     Makes a value that the database is to group by or remove duplicates of equal where the model values are: where it is
    ///     value-converted and equal model values can have different stored forms, the result is the value as the database
    ///     would hold it with no value converter.
    /// </summary>
    /// <param name="expression">The value.</param>
    /// <returns>The value to compare.</returns>
    /// <exception cref="InvalidOperationException">The stored form compares differently and cannot be translated.</exception>
    public virtual SqlExpression ConvertToEquatable(SqlExpression expression)
        => StoredFormCompares(expression, ordering: false) ? expression : ConvertStoredValueToNative(expression, ordering: false);

    /// <summary>
    ///     Makes the values that two sides of a set operation supply for one column the same kind of value.
    /// </summary>
    /// <param name="first">The value from the first source.</param>
    /// <param name="second">The value from the second source.</param>
    /// <param name="distinct">Whether the set operation compares the values, as all but <c>Concat</c> do.</param>
    /// <returns>The two values to combine.</returns>
    public virtual (SqlExpression First, SqlExpression Second) AlignSetOperationValues(
        SqlExpression first,
        SqlExpression second,
        bool distinct)
    {
        if (first.TypeMapping is null
            || second.TypeMapping is null)
        {
            return (first, second);
        }

        // With one stored form on both sides only the comparison matters. Otherwise the rows would mix two forms in one column.
        var convert = IsStoredLike(first, second)
            ? distinct && (!StoredFormCompares(first, ordering: false) || !StoredFormCompares(second, ordering: false))
            : true;

        return convert
            ? (TryConvertStoredValueToNative(first) ?? first, TryConvertStoredValueToNative(second) ?? second)
            : (first, second);
    }

    private static bool IsKeyOrForeignKey(SqlExpression expression)
        => expression is ColumnExpression { Column: { } column }
            && column.PropertyMappings.Any(m => m.Property.IsKey() || m.Property.IsForeignKey());

    private static bool IsStoredLike(SqlExpression expression, SqlExpression other)
        => StoredClrType(expression) == StoredClrType(other);

    private static Type StoredClrType(SqlExpression expression)
        => (expression.TypeMapping!.Converter?.ProviderClrType ?? expression.TypeMapping.ClrType).UnwrapNullableType();

    // The stored form may be compared as it is where the converter says it compares like the model values, and where it is
    // what the provider stores for this type anyway, in which case there is no other form to compare.
    private bool StoredFormCompares(SqlExpression expression, bool ordering)
    {
        if (expression.TypeMapping is not { StoredValueSemantics: { } semantics, Converter: { } converter }
            || (ordering ? semantics.PreservesOrder : semantics.PreservesEquality))
        {
            return true;
        }

        // Keys and foreign keys are always compared for equality by their stored values: that is how the database itself
        // compares them in constraints and how joins use their indexes.
        if (!ordering && IsKeyOrForeignKey(expression))
        {
            return true;
        }

        return IsDefaultConversion(converter);
    }

    // Whether the conversion is what the provider does for the type anyway. This is not FindNativeTypeMapping, which finds
    // the mapping to convert to and can fail for want of facets.
    private bool IsDefaultConversion(ValueConverter converter)
        => Dependencies.TypeMappingSource.FindMapping(converter.ModelClrType.UnwrapNullableType()) is { Converter: { } nativeConverter }
            && nativeConverter.ProviderClrType == converter.ProviderClrType;

    private SqlExpression ConvertStoredValueToNative(SqlExpression expression, bool ordering)
    {
        if (TryConvertStoredValueToNative(expression) is { } native)
        {
            return native;
        }

        var converter = expression.TypeMapping!.Converter!;
        var modelType = converter.ModelClrType.ShortDisplayName();
        var converterType = converter.GetType().ShortDisplayName();

        throw new InvalidOperationException(
            ordering
                ? RelationalStrings.StoredValueOrderingNotSupported(modelType, converterType)
                : RelationalStrings.StoredValueEqualityNotSupported(modelType, converterType));
    }

    private SqlExpression? TryConvertStoredValueToNative(SqlExpression expression)
    {
        if (expression.TypeMapping is not { StoredValueSemantics.Format: { } format, Converter: { } converter } typeMapping
            || IsDefaultConversion(converter))
        {
            return null;
        }

        // The same expression, seen as what is stored.
        var storedTypeMapping = Dependencies.TypeMappingSource.FindMapping(
            converter.ProviderClrType, typeMapping.StoreType, unicode: typeMapping.IsUnicode, size: typeMapping.Size);
        var storedValue = new ClrTypeChangeExpression(expression, converter.ProviderClrType, storedTypeMapping);

        if (TranslateStoredValueToNative(storedValue, format, converter.ModelClrType.UnwrapNullableType(), expression) is not { } native)
        {
            return null;
        }

        if (FindConvertedProperty(expression) is not null)
        {
            _queryCompilationContext.Logger.StoredValueConvertedInQueryWarning(converter, expression);
        }

        return _sqlExpressionFactory.ApplyDefaultTypeMapping(native);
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
