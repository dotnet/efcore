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
    ///     Translates the provider value of a value-converted value into the value as the database would hold it with no value
    ///     converter, using the format that the converter's <see cref="ProviderValueSemantics" /> describe.
    /// </summary>
    /// <param name="providerValue">The provider value, typed and mapped as what is in the database.</param>
    /// <param name="format">The format of the provider value.</param>
    /// <param name="modelClrType">The type of the value in the model.</param>
    /// <param name="convertedValue">The value-converted expression that <paramref name="providerValue" /> was made from.</param>
    /// <returns>The translated value, or <see langword="null" /> if the provider cannot translate this format.</returns>
    protected virtual SqlExpression? TranslateFromProviderValue(
        SqlExpression providerValue,
        ProviderValueFormat format,
        Type modelClrType,
        SqlExpression convertedValue)
    {
        if (FindUnconvertedTypeMapping(modelClrType, convertedValue) is not { } unconvertedTypeMapping)
        {
            return null;
        }

        switch (format)
        {
            case ProviderValueMapFormat table:
                var whenClauses = new List<CaseWhenClause>(table.Entries.Count);
                foreach (var (provider, model) in table.Entries)
                {
                    whenClauses.Add(
                        new CaseWhenClause(
                            _sqlExpressionFactory.Constant(provider, providerValue.Type, providerValue.TypeMapping),
                            _sqlExpressionFactory.Constant(model, modelClrType, unconvertedTypeMapping)));
                }

                // Whatever the converter reads that is not in the list is not to become a null.
                var elseResult = table.OtherValuesFormat is { } otherValuesFormat
                    ? TranslateFromProviderValue(providerValue, otherValuesFormat, modelClrType, convertedValue)
                    : table.OtherValuesModelValue is { } otherValuesModelValue
                        ? _sqlExpressionFactory.Constant(otherValuesModelValue, modelClrType, unconvertedTypeMapping)
                        : null;

                return _sqlExpressionFactory.Case(providerValue, whenClauses, elseResult);

            // What a cast makes of text differs from one database to another, so a provider that has checked that its cast
            // reads the invariant format translates it. Until it does, the provider value is compared as it is.
            default:
                return null;
        }
    }

    /// <summary>
    ///     Translates a value as the database would hold it with no value converter into the provider value that a value
    ///     converter gives it, using the format that the converter's <see cref="ProviderValueSemantics" /> describe. This is
    ///     used where a value-converted column is compared with a value computed by the database, so that the column is
    ///     compared as it is stored and the comparison can use an index.
    /// </summary>
    /// <param name="unconvertedValue">The value, mapped with no value converter.</param>
    /// <param name="format">The format of the provider value.</param>
    /// <param name="providerTypeMapping">The type mapping of the value-converted value that the result is compared with.</param>
    /// <returns>
    ///     The translated value with <paramref name="providerTypeMapping" /> as its type mapping, or <see langword="null" /> if the
    ///     provider cannot translate this format.
    /// </returns>
    protected virtual SqlExpression? TranslateToProviderValue(
        SqlExpression unconvertedValue,
        ProviderValueFormat format,
        RelationalTypeMapping providerTypeMapping)
        => null;

    /// <summary>
    ///     Finds the type mapping that a value of the given model type has when it is stored with no value converter.
    /// </summary>
    /// <param name="modelClrType">The type of the value in the model.</param>
    /// <param name="convertedValue">The value-converted expression that is being translated.</param>
    /// <returns>The type mapping, or <see langword="null" /> if the provider has no mapping for this type.</returns>
    protected virtual RelationalTypeMapping? FindUnconvertedTypeMapping(Type modelClrType, SqlExpression convertedValue)
        // The model is not consulted: a conversion configured for every property of this type is not the unconverted form.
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
        = typeof(RelationalSqlTranslatingExpressionVisitor).GetMethod(nameof(FindValuesSatisfying))!;

    private SqlExpression? MakeComparison(ExpressionType operatorType, SqlExpression left, SqlExpression right)
    {
        var ordering = operatorType is ExpressionType.LessThan or ExpressionType.LessThanOrEqual or ExpressionType.GreaterThan
            or ExpressionType.GreaterThanOrEqual;

        if (ordering || operatorType is ExpressionType.Equal or ExpressionType.NotEqual)
        {
            if (ordering
                && (TranslateToProviderValueList(operatorType, left, right)
                    ?? TranslateToProviderValueList(Flip(operatorType), right, left)) is { } valueList)
            {
                return valueList;
            }

            (left, right) = AlignProviderValues(left, right, ordering);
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

    // An ordering comparison of a value whose provider values are a known list with a constant or a parameter becomes a test for
    // the provider values of the values that satisfy it. Unlike a conversion of the provider value, that can use an index.
    // A row whose provider value is not in the list, such as an enum value with no name that is stored as the text of its number,
    // is in none of these tests, whatever its value: finding it would take the conversion and so the index.
    private SqlExpression? TranslateToProviderValueList(ExpressionType operatorType, SqlExpression providerSide, SqlExpression valueSide)
    {
        if (providerSide.TypeMapping is not { ProviderValueSemantics.Format: ProviderValueMapFormat table, Converter: { } converter }
            || ProviderValueCompares(providerSide, ordering: true))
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
                    providerSide,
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

                // The name says which values of which parameter these are, so that every use of the parameter with this
                // operator, in whatever part of the query, shares one list.
                var suffix = operatorType switch
                {
                    ExpressionType.LessThan => "lt",
                    ExpressionType.LessThanOrEqual => "le",
                    ExpressionType.GreaterThan => "gt",
                    _ => "ge"
                };

                var queryParameter = _queryCompilationContext.RegisterRuntimeParameter(
                    $"{parameter.Name}_{suffix}", valueExtractor);

                return Visit(queryParameter) is SqlParameterExpression listParameter
                    ? _sqlExpressionFactory.In(providerSide, listParameter)
                    : null;

            default:
                return null;
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public static List<T> FindValuesSatisfying<T>(QueryContext queryContext, string parameterName, ExpressionType operatorType, T[] values)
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

    // Makes two values that the database is to compare with each other comparable by their model values: a value-converted side
    // whose provider value does not compare like the model values becomes the value as the database would hold it with no value
    // converter. Where the provider cannot convert a provider value they are compared as they are and
    // ProviderValueComparedInQueryWarning is logged.
    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public virtual (SqlExpression Left, SqlExpression Right) AlignProviderValues(SqlExpression left, SqlExpression right, bool ordering)
    {
        // A test for null needs no model value.
        if (left is SqlConstantExpression { Value: null }
            || right is SqlConstantExpression { Value: null })
        {
            return (left, right);
        }

        // A value computed by the database that has no type mapping yet would be given the other side's type mapping by
        // inference, as if it were a parameter to be converted. It is an unconverted value.
        left = MapComputedValueAsUnconverted(left, right);
        right = MapComputedValueAsUnconverted(right, left);

        var leftCompares = ProviderValueCompares(left, ordering);
        var rightCompares = ProviderValueCompares(right, ordering);

        if (!leftCompares || !rightCompares)
        {
            // The other side has to be the unconverted value too. Where it is a parameter or a constant it has no type mapping yet
            // and gets the unconverted one by inference.
            return (leftCompares ? TryConvertFromProviderValue(left) ?? left : ConvertFromProviderValue(left),
                rightCompares ? TryConvertFromProviderValue(right) ?? right : ConvertFromProviderValue(right));
        }

        if (left.TypeMapping is null
            || right.TypeMapping is null
            || HasSameProviderForm(left, right))
        {
            return (left, right);
        }

        // Two numbers of different types are compared by value by the database. Keys and foreign keys are always compared for
        // equality as they are stored, also where a foreign key is stored differently from the key it references.
        if (ProviderFormClrType(left).IsNumeric() && ProviderFormClrType(right).IsNumeric()
            || !ordering && (IsKeyOrForeignKey(left) || IsKeyOrForeignKey(right)))
        {
            return (left, right);
        }

        // Both provider values work for this comparison, but they differ. Where one side is an unconverted value, such as another
        // column or the current time, convert it to the provider value of the other, which is then compared as it is.
        if (TryConvertToProviderValue(right, left) is { } providerRight)
        {
            return (left, providerRight);
        }

        if (TryConvertToProviderValue(left, right) is { } providerLeft)
        {
            return (providerLeft, right);
        }

        // Otherwise compare the unconverted values, for example a column with the MAX of another that had to be converted.
        var unconvertedLeft = TryConvertFromProviderValue(left);
        var unconvertedRight = TryConvertFromProviderValue(right);

        // A value in a form that the provider cannot convert, next to one of the same type with no conversion, is compared as
        // it is, which is what the database made of it before it knew anything about the conversion.
        if (unconvertedLeft is null && IsUnconvertedValueOf(right, left))
        {
            _queryCompilationContext.Logger.ProviderValueComparedInQueryWarning(
                left.TypeMapping.Converter!, left, FindConvertedProperty(left));
            return (left, right);
        }

        if (unconvertedRight is null && IsUnconvertedValueOf(left, right))
        {
            _queryCompilationContext.Logger.ProviderValueComparedInQueryWarning(
                right.TypeMapping.Converter!, right, FindConvertedProperty(right));
            return (left, right);
        }

        return (unconvertedLeft ?? left, unconvertedRight ?? right);
    }

    /// <summary>
    ///     Whether the result of the given function or operator is one of its operands, as it is for <c>COALESCE</c> and
    ///     <c>NULLIF</c>, as opposed to a value that it computes. An operand that is passed through and compared with a
    ///     value-converted value is converted like that value, where a computed value is not.
    /// </summary>
    /// <param name="expression">A function or operator with no type mapping yet.</param>
    /// <returns><see langword="true" /> if the result is one of the operands.</returns>
    protected virtual bool PassesOperandThrough(SqlExpression expression)
        => expression is SqlFunctionExpression { Name: "COALESCE" or "NULLIF" }
            or SqlBinaryExpression { OperatorType: ExpressionType.Coalesce };

    // A parameter in an expression that passes its operands through is still converted like the column it is compared with.
    // A function, arithmetic or a cast computes a new value.
    private SqlExpression MapComputedValueAsUnconverted(SqlExpression expression, SqlExpression other)
        => expression.TypeMapping is null
            && other.TypeMapping is { ProviderValueSemantics: not null, Converter: { } converter }
            && !IsDefaultConversion(other, converter)
            && expression is SqlFunctionExpression
                or SqlBinaryExpression
                or SqlUnaryExpression { OperatorType: ExpressionType.Negate or ExpressionType.Convert }
            && !PassesOperandThrough(expression)
                ? _sqlExpressionFactory.ApplyDefaultTypeMapping(expression)
                : expression;

    // Whether the value is one of the model type of the other side's value converter, mapped with no value converter.
    private bool IsUnconvertedValueOf(SqlExpression value, SqlExpression converted)
        => converted.TypeMapping is { ProviderValueSemantics: not null, Converter: { } converter }
            && !IsDefaultConversion(converted, converter)
            && value.TypeMapping is { } valueTypeMapping
            && (valueTypeMapping.Converter is null || IsDefaultConversion(value, valueTypeMapping.Converter))
            && value.Type.UnwrapNullableType() == converter.ModelClrType.UnwrapNullableType();

    private SqlExpression? TryConvertToProviderValue(SqlExpression value, SqlExpression converted)
        => IsUnconvertedValueOf(value, converted) && converted.TypeMapping is { ProviderValueSemantics.Format: { } format } providerTypeMapping
            ? TranslateToProviderValue(value, format, providerTypeMapping)
            : null;

    // Makes a value that the database is to sort, or to take the minimum or maximum of, sort like the model values: where it is
    // value-converted and its provider value sorts differently, the result is the value as the database would hold it with no
    // value converter. Where the provider cannot convert the provider value it is returned as it is and
    // ProviderValueComparedInQueryWarning is logged.
    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public virtual SqlExpression ConvertToOrderable(SqlExpression expression)
        => ProviderValueCompares(expression, ordering: true) ? expression : ConvertFromProviderValue(expression);

    // Makes a value that the database is to group by or remove duplicates of equal where the model values are: where it is value-
    // converted and equal model values can have different provider values, the result is the value as the database would hold it
    // with no value converter. Where the provider cannot convert the provider value it is returned as it is and
    // ProviderValueComparedInQueryWarning is logged.
    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public virtual SqlExpression ConvertToEquatable(SqlExpression expression)
        => ProviderValueCompares(expression, ordering: false) ? expression : ConvertFromProviderValue(expression);

    // Makes the values that two sides of a set operation supply for one column the same kind of value.
    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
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

        // With one provider value on both sides only the comparison matters. Otherwise the rows would mix two forms in one column.
        var convert = HasSameProviderForm(first, second)
            ? distinct && (!ProviderValueCompares(first, ordering: false) || !ProviderValueCompares(second, ordering: false))
            : true;

        return convert
            ? (TryConvertFromProviderValue(first) ?? first, TryConvertFromProviderValue(second) ?? second)
            : (first, second);
    }

    private static bool IsKeyOrForeignKey(SqlExpression expression)
        => expression is ColumnExpression { Column: { } column }
            && column.PropertyMappings.Any(m => m.Property.IsKey() || m.Property.IsForeignKey());

    private static bool HasSameProviderForm(SqlExpression expression, SqlExpression other)
        => ProviderFormClrType(expression) == ProviderFormClrType(other);

    private static Type ProviderFormClrType(SqlExpression expression)
        => (expression.TypeMapping!.Converter?.ProviderClrType ?? expression.TypeMapping.ClrType).UnwrapNullableType();

    // The provider value may be compared as it is where the converter says it compares like the model values, and where it is
    // what the provider stores for this type anyway, in which case there is no other form to compare.
    private bool ProviderValueCompares(SqlExpression expression, bool ordering)
    {
        if (expression.TypeMapping is not { ProviderValueSemantics: { } semantics, Converter: { } converter }
            || (ordering ? semantics.PreservesOrder : semantics.PreservesEquality))
        {
            return true;
        }

        // Keys and foreign keys are always compared for equality by their provider values: that is how the database itself
        // compares them in constraints and how joins use their indexes.
        if (!ordering && IsKeyOrForeignKey(expression))
        {
            return true;
        }

        return IsDefaultConversion(expression, converter);
    }

    // Whether the conversion is what the provider does for the type anyway, as opposed to one that the model asks for. A
    // property says which it is. Without a property the conversion is compared with the provider's for the type. A row version
    // mapped to a number is generated by the database in increasing order and compared as it is.
    private bool IsDefaultConversion(SqlExpression expression, ValueConverter converter)
        => FindConvertedProperty(expression) is { } property
            ? property.GetValueConverter() is null && property.GetProviderClrType() is null
            || property is { IsConcurrencyToken: true, ValueGenerated: ValueGenerated.OnAddOrUpdate }
            : Dependencies.TypeMappingSource.FindMapping(converter.ModelClrType.UnwrapNullableType())
                is { Converter: { } unconvertedConverter }
            && unconvertedConverter.ProviderClrType == converter.ProviderClrType;

    // A provider value that does not compare like the model values and that the provider cannot convert is compared as it is,
    // as it was before converters said anything about their provider values. The result can be wrong, hence the warning.
    private SqlExpression ConvertFromProviderValue(SqlExpression expression)
    {
        if (TryConvertFromProviderValue(expression) is { } unconverted)
        {
            return unconverted;
        }

        _queryCompilationContext.Logger.ProviderValueComparedInQueryWarning(
            expression.TypeMapping!.Converter!, expression, FindConvertedProperty(expression));

        return expression;
    }

    private SqlExpression? TryConvertFromProviderValue(SqlExpression expression)
    {
        if (expression.TypeMapping is not { ProviderValueSemantics.Format: { } format, Converter: { } converter } typeMapping
            || IsDefaultConversion(expression, converter))
        {
            return null;
        }

        // The same expression, seen as what is stored.
        var providerTypeMapping = Dependencies.TypeMappingSource.FindMapping(
            converter.ProviderClrType, typeMapping.StoreType, unicode: typeMapping.IsUnicode, size: typeMapping.Size);
        var providerValue = new ClrTypeChangeExpression(expression, converter.ProviderClrType, providerTypeMapping);

        if (TranslateFromProviderValue(providerValue, format, converter.ModelClrType.UnwrapNullableType(), expression) is not { } unconverted)
        {
            return null;
        }

        if (FindConvertedProperty(expression) is { } property)
        {
            _queryCompilationContext.Logger.ProviderValueConvertedInQueryWarning(converter, expression, property);
        }

        return _sqlExpressionFactory.ApplyDefaultTypeMapping(unconverted);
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
