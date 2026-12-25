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
    /// <param name="convertedTypeMapping">
    ///     The type mapping with the value converter, which is what <paramref name="providerValue" /> had before it was seen as
    ///     what is in the database.
    /// </param>
    /// <returns>The translated value, or <see langword="null" /> if the provider cannot translate this format.</returns>
    protected virtual SqlExpression? TranslateFromProviderValue(
        SqlExpression providerValue,
        ProviderValueFormat format,
        Type modelClrType,
        RelationalTypeMapping convertedTypeMapping)
    {
        if (FindUnconvertedTypeMapping(modelClrType, convertedTypeMapping) is not { } unconvertedTypeMapping)
        {
            return null;
        }

        switch (format)
        {
            case ProviderValueMapFormat map:
                // Whatever the converter reads that is not in the map is not to become a null. Where the provider cannot
                // translate what the map says about those values, it cannot translate the map.
                SqlExpression? elseResult = null;
                if (map.OtherValuesFormat is { } otherValuesFormat)
                {
                    elseResult = TranslateFromProviderValue(providerValue, otherValuesFormat, modelClrType, convertedTypeMapping);
                    if (elseResult is null)
                    {
                        return null;
                    }
                }
                else if (map.OtherValuesModelValue is { } otherValuesModelValue)
                {
                    // Every other value, but not null, which is no value.
                    elseResult = _sqlExpressionFactory.Case(
                        [
                            new CaseWhenClause(
                                _sqlExpressionFactory.IsNotNull(providerValue),
                                _sqlExpressionFactory.Constant(otherValuesModelValue, modelClrType, unconvertedTypeMapping))
                        ],
                        elseResult: null);
                }

                if (map.Entries.Count == 0)
                {
                    return elseResult;
                }

                var whenClauses = new List<CaseWhenClause>(map.Entries.Count);
                foreach (var (provider, model) in map.Entries)
                {
                    whenClauses.Add(
                        new CaseWhenClause(
                            _sqlExpressionFactory.Constant(provider, providerValue.Type, providerValue.TypeMapping),
                            _sqlExpressionFactory.Constant(model, modelClrType, unconvertedTypeMapping)));
                }

                return _sqlExpressionFactory.Case(providerValue, whenClauses, elseResult);

            // Another character could be a wildcard in the pattern.
            case ProviderValueFirstCharacterFormat { TrueCharacter: var character } when char.IsLetterOrDigit(character):
                // Whether the pattern matches text in the other case depends on the database and the collation.
                var upper = char.ToUpperInvariant(character);
                var lower = char.ToLowerInvariant(character);
                var isTrue = StartsWith(upper);
                if (lower != upper)
                {
                    isTrue = _sqlExpressionFactory.OrElse(isTrue, StartsWith(lower));
                }

                // Every other value is false, but not null, which is no value.
                return _sqlExpressionFactory.Case(
                    [
                        new CaseWhenClause(isTrue, _sqlExpressionFactory.Constant(true, modelClrType, unconvertedTypeMapping)),
                        new CaseWhenClause(
                            _sqlExpressionFactory.IsNotNull(providerValue),
                            _sqlExpressionFactory.Constant(false, modelClrType, unconvertedTypeMapping))
                    ],
                    elseResult: null);

                SqlExpression StartsWith(char start)
                    => _sqlExpressionFactory.Like(
                        providerValue, _sqlExpressionFactory.Constant(start + "%", providerValue.TypeMapping));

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
    /// <param name="convertedTypeMapping">
    ///     The type mapping with the value converter, which is that of the value-converted value that the result is compared with.
    /// </param>
    /// <returns>
    ///     The translated value with <paramref name="convertedTypeMapping" /> as its type mapping, or <see langword="null" /> if
    ///     the provider cannot translate this format.
    /// </returns>
    protected virtual SqlExpression? TranslateToProviderValue(
        SqlExpression unconvertedValue,
        ProviderValueFormat format,
        RelationalTypeMapping convertedTypeMapping)
        => null;

    /// <summary>
    ///     Finds the type mapping that a value of the given model type has when it is stored with no value converter.
    /// </summary>
    /// <param name="modelClrType">The type of the value in the model.</param>
    /// <param name="convertedTypeMapping">
    ///     The type mapping with the value converter, which has the facets configured for the value, such as its precision and
    ///     scale.
    /// </param>
    /// <returns>The type mapping, or <see langword="null" /> if the provider has no mapping for this type.</returns>
    protected virtual RelationalTypeMapping? FindUnconvertedTypeMapping(Type modelClrType, RelationalTypeMapping convertedTypeMapping)
        // The model is not consulted: a conversion configured for every property of this type is not the unconverted form.
        => Dependencies.TypeMappingSource.FindMapping(modelClrType);

    // The property behind the first column in the expression that has the expression's type mapping, for the warnings to name.
    // Many expressions have none: translation goes by the type mapping, never by the property.
    private static IProperty? FindConvertedProperty(SqlExpression convertedValue)
    {
        var finder = new ConvertedColumnFinder(convertedValue.TypeMapping);
        finder.Visit(convertedValue);
        return finder.Property;
    }

    private static readonly MethodInfo FindValuesSatisfyingMethod
        = typeof(RelationalSqlTranslatingExpressionVisitor).GetMethod(nameof(FindValuesSatisfying))!;

    private SqlExpression? MakeBinary(ExpressionType operatorType, SqlExpression left, SqlExpression right)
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
                ExpressionType.GreaterThanOrEqual => ExpressionType.LessThanOrEqual,
                _ => throw new UnreachableException()
            };
    }

    // An ordering comparison of a value whose provider values are a known map with a constant or a parameter becomes a test for
    // the provider values whose model values satisfy it. Unlike a conversion of the provider value, that can use an index.
    // A row whose provider value is not in the map, such as an enum value with no name that is stored as the text of its number,
    // is in none of these tests, whatever its value: finding it would take the conversion and so the index.
    private SqlExpression? TranslateToProviderValueList(ExpressionType operatorType, SqlExpression providerSide, SqlExpression valueSide)
    {
        if (providerSide.TypeMapping is not { ProviderValueSemantics.Format: ProviderValueMapFormat map, Converter: { } converter }
                typeMapping
            || ProviderValueCompares(providerSide, ordering: true))
        {
            return null;
        }

        var modelClrType = converter.ModelClrType.UnwrapNullableType();
        var providerClrType = converter.ProviderClrType.UnwrapNullableType();

        // A map whose model values cannot be ordered is not used here.
        if (!typeof(IComparable).IsAssignableFrom(modelClrType)
            || FindProviderTypeMapping(typeMapping) is not { } providerTypeMapping)
        {
            return null;
        }

        // The column as it is stored, tested for the provider values themselves: two names of one enum value are two of them.
        var storedSide = new ClrTypeChangeExpression(providerSide, providerClrType, providerTypeMapping);

        switch (valueSide)
        {
            case SqlConstantExpression { Value: { } value }:
                return _sqlExpressionFactory.In(
                    storedSide,
                    map.Entries
                        .Where(e => Satisfies(operatorType, CompareModelValues(e.Value, value, modelClrType)))
                        .Select(e => _sqlExpressionFactory.Constant(e.Key, providerClrType, providerTypeMapping))
                        .ToList());

            case SqlParameterExpression parameter:
                // The values that satisfy the comparison depend on the parameter, so they are found when the query is executed.
                var valueExtractor = Expression.Lambda(
                    Expression.Call(
                        FindValuesSatisfyingMethod.MakeGenericMethod(modelClrType, providerClrType),
                        QueryCompilationContext.QueryContextParameter,
                        Expression.Constant(parameter.Name),
                        Expression.Constant(operatorType),
                        Expression.NewArrayInit(modelClrType, map.Entries.Select(e => Expression.Constant(e.Value, modelClrType))),
                        Expression.NewArrayInit(providerClrType, map.Entries.Select(e => Expression.Constant(e.Key, providerClrType)))),
                    QueryCompilationContext.QueryContextParameter);

                var queryParameter = _queryCompilationContext.RegisterRuntimeParameter(
                    GetProviderValueListName(parameter.Name, operatorType, map), valueExtractor);

                return Visit(queryParameter) is SqlParameterExpression listParameter
                    ? _sqlExpressionFactory.In(storedSide, listParameter)
                    : null;

            default:
                return null;
        }
    }

    // The name says which values of which parameter these are, so that every use of the parameter with this operator and this map,
    // in whatever part of the query, shares one list. Another map compared with the same parameter gets a list of its own.
    private string GetProviderValueListName(string parameterName, ExpressionType operatorType, ProviderValueMapFormat map)
    {
        var baseName = parameterName
            + operatorType switch
            {
                ExpressionType.LessThan => "_lt",
                ExpressionType.LessThanOrEqual => "_le",
                ExpressionType.GreaterThan => "_gt",
                ExpressionType.GreaterThanOrEqual => "_ge",
                _ => throw new UnreachableException()
            };

        var lists = ((RelationalQueryCompilationContext)_queryCompilationContext).ProviderValueLists;
        var name = baseName;
        for (var i = 2; lists.TryGetValue(name, out var existingMap) && !HasSameEntries(existingMap, map); i++)
        {
            name = string.Create(CultureInfo.InvariantCulture, $"{baseName}_{i}");
        }

        lists[name] = map;
        return name;

        static bool HasSameEntries(ProviderValueMapFormat first, ProviderValueMapFormat second)
            => ReferenceEquals(first, second) || first.Entries.SequenceEqual(second.Entries);
    }

    // The type mapping of what a value-converted value is stored as, with no value converter.
    private RelationalTypeMapping? FindProviderTypeMapping(RelationalTypeMapping convertedTypeMapping)
        => Dependencies.TypeMappingSource.FindMapping(
            convertedTypeMapping.Converter!.ProviderClrType, convertedTypeMapping.StoreType, unicode: convertedTypeMapping.IsUnicode,
            size: convertedTypeMapping.Size);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public static List<TProvider> FindValuesSatisfying<TModel, TProvider>(
        QueryContext queryContext,
        string parameterName,
        ExpressionType operatorType,
        TModel[] modelValues,
        TProvider[] providerValues)
    {
        var result = new List<TProvider>();
        if (queryContext.Parameters[parameterName] is { } parameterValue)
        {
            for (var i = 0; i < modelValues.Length; i++)
            {
                if (Satisfies(operatorType, CompareModelValues(modelValues[i]!, parameterValue, typeof(TModel))))
                {
                    result.Add(providerValues[i]);
                }
            }
        }

        return result;
    }

    // The value compared with can be a number where the model value is an enum, after a cast in the query. Enum values are
    // compared as numbers: a number that is out of the range of the enum is not one of its values, but is still less or greater.
    private static int CompareModelValues(object modelValue, object value, Type modelClrType)
        => modelClrType.IsEnum
            ? Convert.ToDecimal(modelValue, CultureInfo.InvariantCulture)
                .CompareTo(Convert.ToDecimal(value, CultureInfo.InvariantCulture))
            : Comparer<object>.Default.Compare(
                modelValue,
                modelClrType.IsInstanceOfType(value) ? value : Convert.ChangeType(value, modelClrType, CultureInfo.InvariantCulture));

    private static bool Satisfies(ExpressionType operatorType, int comparison)
        => operatorType switch
        {
            ExpressionType.LessThan => comparison < 0,
            ExpressionType.LessThanOrEqual => comparison <= 0,
            ExpressionType.GreaterThan => comparison > 0,
            ExpressionType.GreaterThanOrEqual => comparison >= 0,
            _ => throw new UnreachableException()
        };

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public virtual (SqlExpression Left, SqlExpression Right) AlignProviderValues(SqlExpression left, SqlExpression right, bool ordering)
    {
        // Makes two values that the database is to compare with each other comparable by their model values: a value-converted side
        // whose provider value does not compare like the model values becomes the value as the database would hold it with no value
        // converter. Where the provider cannot convert a provider value they are compared as they are and
        // ProviderValueUsedInQueryWarning is logged.

        // A test for null needs no model value.
        if (left is SqlConstantExpression { Value: null }
            || right is SqlConstantExpression { Value: null })
        {
            return (left, right);
        }

        // A value computed by the database that has no type mapping yet would be given the other side's type mapping by
        // inference, as if it were a parameter to be converted. It is an unconverted value.
        var unconvertedLeft = MapComputedValueAsUnconverted(left, right);
        var unconvertedRight = MapComputedValueAsUnconverted(right, unconvertedLeft);

        var aligned = AlignMappedProviderValues(unconvertedLeft, unconvertedRight, ordering);

        // Where nothing was converted the two sides are returned as they came, so that a computed value still gets its type
        // mapping by inference.
        return ReferenceEquals(aligned.Left, unconvertedLeft) && ReferenceEquals(aligned.Right, unconvertedRight)
            ? (left, right)
            : aligned;
    }

    private (SqlExpression Left, SqlExpression Right) AlignMappedProviderValues(SqlExpression left, SqlExpression right, bool ordering)
    {
        var leftCompares = ProviderValueCompares(left, ordering);
        var rightCompares = ProviderValueCompares(right, ordering);

        if (!leftCompares || !rightCompares)
        {
            // The other side has to be the unconverted value too. Where it is a parameter or a constant it has no type mapping yet
            // and gets the unconverted one by inference.
            return ConvertBothFromProviderValues(left, right, logLeftAsStored: !leftCompares, logRightAsStored: !rightCompares);
        }

        if (left.TypeMapping is null
            || right.TypeMapping is null
            || HasSameProviderForm(left, right))
        {
            return (left, right);
        }

        // Two numbers of different types are compared by value by the database, where each is stored as the number it is. Keys
        // and foreign keys are always compared for equality as they are stored, also where a foreign key is stored differently
        // from the key it references.
        if ((IsStoredAsItsNumber(left) && IsStoredAsItsNumber(right))
            || (!ordering && (IsKeyOrForeignKey(left) || IsKeyOrForeignKey(right))))
        {
            return (left, right);
        }

        return AlignDifferentProviderForms(left, right);
    }

    // Makes two values comparable whose provider values would each do for the comparison, but are stored differently.
    private (SqlExpression Left, SqlExpression Right) AlignDifferentProviderForms(SqlExpression left, SqlExpression right)
    {
        // Where one side is an unconverted value, such as another column or the current time, convert it to the provider value of
        // the other, which is then compared as it is.
        if (TryConvertToProviderValue(right, left) is { } providerRight)
        {
            return (left, providerRight);
        }

        if (TryConvertToProviderValue(left, right) is { } providerLeft)
        {
            return (providerLeft, right);
        }

        // Otherwise compare the unconverted values, for example a column with the MAX of another that had to be converted.
        var unconvertedLeft = TranslateFromProviderValue(left);
        var unconvertedRight = TranslateFromProviderValue(right);

        // A value in a form that the provider cannot convert, next to one of the same type with no conversion, is compared as
        // it is, which the database can do for two values of one type.
        if (unconvertedLeft is null && IsUnconvertedValueOf(right, left))
        {
            LogProviderValueUsed(left);
            return (left, right);
        }

        if (unconvertedRight is null && IsUnconvertedValueOf(left, right))
        {
            LogProviderValueUsed(right);
            return (left, right);
        }

        return ConvertBothFromProviderValues(left, right, logLeftAsStored: true, logRightAsStored: true, unconvertedLeft, unconvertedRight);
    }

    // Converts each value-converted side to the value as the database would hold it with no value converter. Where one of them
    // cannot be converted, neither is: one converted side next to one as it is stored would be a comparison of two forms,
    // which the database may refuse.
    private (SqlExpression Left, SqlExpression Right) ConvertBothFromProviderValues(
        SqlExpression left,
        SqlExpression right,
        bool logLeftAsStored,
        bool logRightAsStored,
        SqlExpression? unconvertedLeft = null,
        SqlExpression? unconvertedRight = null)
    {
        unconvertedLeft ??= TranslateFromProviderValue(left);
        unconvertedRight ??= TranslateFromProviderValue(right);

        if ((unconvertedLeft is null && HasConversion(left))
            || (unconvertedRight is null && HasConversion(right)))
        {
            if (logLeftAsStored)
            {
                LogComparedAsStored(left);
            }

            if (logRightAsStored)
            {
                LogComparedAsStored(right);
            }

            return (left, right);
        }

        LogConverted(left, unconvertedLeft);
        LogConverted(right, unconvertedRight);

        return (unconvertedLeft ?? left, unconvertedRight ?? right);

        bool HasConversion(SqlExpression expression)
            => expression.TypeMapping is { Converter: { } converter } && !IsDefaultConversion(converter);

        void LogComparedAsStored(SqlExpression expression)
        {
            if (expression.TypeMapping is { ProviderValueSemantics: not null, Converter: { } converter }
                && !IsDefaultConversion(converter))
            {
                _queryCompilationContext.Logger.ProviderValueUsedInQueryWarning(
                    converter, expression, FindConvertedProperty(expression));
            }
        }

        void LogConverted(SqlExpression expression, SqlExpression? unconverted)
        {
            if (unconverted is not null)
            {
                LogProviderValueConverted(expression);
            }
        }
    }

    // Whether the result of the function or operator is one of its operands, as it is for COALESCE and NULLIF, as opposed to a
    // value that it computes. An operand that is passed through and compared with a value-converted value is converted like
    // that value, where a computed value is not.
    private static bool PassesOperandThrough(SqlExpression expression)
        => expression is SqlFunctionExpression { Name: "COALESCE" or "NULLIF" }
            or SqlBinaryExpression { OperatorType: ExpressionType.Coalesce };

    // A parameter in an expression that passes its operands through is still converted like the column it is compared with.
    // A function, arithmetic or a cast computes a new value.
    private SqlExpression MapComputedValueAsUnconverted(SqlExpression expression, SqlExpression other)
        => expression.TypeMapping is null
            && other.TypeMapping is { ProviderValueSemantics: not null, Converter: { } converter }
            && !IsDefaultConversion(converter)
            && expression
                is SqlFunctionExpression
                or SqlBinaryExpression
                or SqlUnaryExpression { OperatorType: ExpressionType.Negate or ExpressionType.Convert }
            && !PassesOperandThrough(expression)
                ? _sqlExpressionFactory.ApplyDefaultTypeMapping(expression)
                : expression;

    // Whether the value is one of the model type of the other side's value converter, mapped with no value converter.
    private bool IsUnconvertedValueOf(SqlExpression value, SqlExpression converted)
        => converted.TypeMapping is { ProviderValueSemantics: not null, Converter: { } converter }
            && !IsDefaultConversion(converter)
            && value.TypeMapping is { } valueTypeMapping
            && (valueTypeMapping.Converter is null || IsDefaultConversion(valueTypeMapping.Converter))
            && value.Type.UnwrapNullableType() == converter.ModelClrType.UnwrapNullableType();

    private SqlExpression? TryConvertToProviderValue(SqlExpression value, SqlExpression converted)
        => IsUnconvertedValueOf(value, converted)
            && converted.TypeMapping is { ProviderValueSemantics.Format: { } format } convertedTypeMapping
                ? TranslateToProviderValue(value, format, convertedTypeMapping)
                : null;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public virtual SqlExpression ConvertToOrderable(SqlExpression expression)
        // Makes a value that the database is to sort, or to take the minimum or maximum of, sort like the model values: where it is
        // value-converted and its provider value sorts differently, the result is the value as the database would hold it with no
        // value converter. Where the provider cannot convert the provider value it is returned as it is and
        // ProviderValueUsedInQueryWarning is logged.
        => ProviderValueCompares(expression, ordering: true) ? expression : ConvertFromProviderValue(expression);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public virtual SqlExpression ConvertToEquatable(SqlExpression expression)
        // Makes a value that the database is to group by or remove duplicates of equal where the model values are: where it is value-
        // converted and equal model values can have different provider values, the result is the value as the database would hold it
        // with no value converter. Where the provider cannot convert the provider value it is returned as it is and
        // ProviderValueUsedInQueryWarning is logged.
        => ProviderValueCompares(expression, ordering: false) ? expression : ConvertFromProviderValue(expression);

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
        // Makes the values that two sides of a set operation supply for one column the same kind of value.
        if (first.TypeMapping is null
            || second.TypeMapping is null)
        {
            return (first, second);
        }

        // With one provider value on both sides only the comparison matters. Otherwise the rows would mix two forms in one column.
        var convert = HasSameProviderForm(first, second)
            ? distinct && (!ProviderValueCompares(first, ordering: false) || !ProviderValueCompares(second, ordering: false))
            : true;

        if (!convert)
        {
            return (first, second);
        }

        var unconvertedFirst = TranslateFromProviderValue(first);
        var unconvertedSecond = TranslateFromProviderValue(second);

        // Two sides that are stored as one type stay so: where only one of them can be converted, neither is.
        if (HasSameProviderClrType(first, second)
            && (unconvertedFirst is null || unconvertedSecond is null))
        {
            unconvertedFirst = null;
            unconvertedSecond = null;
        }

        if (unconvertedFirst is not null)
        {
            LogProviderValueConverted(first);
        }

        if (unconvertedSecond is not null)
        {
            LogProviderValueConverted(second);
        }

        // A side that stays as it is stored is compared as it is with the rows of the other side.
        if (unconvertedFirst is null && first.TypeMapping is { ProviderValueSemantics: not null, Converter: { } firstConverter }
            && !IsDefaultConversion(firstConverter))
        {
            _queryCompilationContext.Logger.ProviderValueUsedInQueryWarning(firstConverter, first, FindConvertedProperty(first));
        }

        if (unconvertedSecond is null && second.TypeMapping is { ProviderValueSemantics: not null, Converter: { } secondConverter }
            && !IsDefaultConversion(secondConverter))
        {
            _queryCompilationContext.Logger.ProviderValueUsedInQueryWarning(
                secondConverter, second, FindConvertedProperty(second));
        }

        return (unconvertedFirst ?? first, unconvertedSecond ?? second);
    }

    private static bool IsKeyOrForeignKey(SqlExpression expression)
        => expression is ColumnExpression { Column: { } column }
            && column.PropertyMappings.Any(m => m.Property.IsKey() || m.Property.IsForeignKey());

    // Whether the two values are stored alike, so that comparing what is stored compares the values. Two values of one model
    // type are stored alike where they have the same conversion, or none. Values of different model types that are stored as
    // one type, such as an enum stored as a number and a number, are those that a cast in the query made comparable.
    private bool HasSameProviderForm(SqlExpression expression, SqlExpression other)
        => HasSameProviderClrType(expression, other)
            && (expression.Type.UnwrapNullableType() != other.Type.UnwrapNullableType()
                || (expression.TypeMapping?.Converter, other.TypeMapping?.Converter) switch
                {
                    (null, null) => true,
                    ({ } converter, null) => IsDefaultConversion(converter),
                    (null, { } converter) => IsDefaultConversion(converter),
                    ({ } converter, { } otherConverter) => ReferenceEquals(converter, otherConverter)
                        || ExpressionEqualityComparer.Instance.Equals(
                            converter.ConvertToProviderExpression, otherConverter.ConvertToProviderExpression)
                });

    private static bool HasSameProviderClrType(SqlExpression expression, SqlExpression other)
        => ProviderFormClrType(expression) == ProviderFormClrType(other);

    // A number with no value converter, or with one that only casts it to another type of number. A converter that computes
    // another number, such as a number of cents for an amount, stores a number that is not the value.
    private static bool IsStoredAsItsNumber(SqlExpression expression)
        => ProviderFormClrType(expression).IsNumeric()
            && (expression.TypeMapping?.Converter is not { } converter
                || converter.ConvertToProviderExpression is { Parameters: [var parameter, ..], Body: var body }
                && RemoveConverts(body) == parameter);

    private static Expression RemoveConverts(Expression expression)
    {
        while (expression is UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } unary)
        {
            expression = unary.Operand;
        }

        return expression;
    }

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

        // A collation is asked for the provider value, which is the text that it compares.
        if (expression is CollateExpression)
        {
            return true;
        }

        // Keys and foreign keys are always compared for equality by their provider values: that is how the database itself
        // compares them in constraints and how joins use their indexes.
        if (!ordering && IsKeyOrForeignKey(expression))
        {
            return true;
        }

        return IsDefaultConversion(converter);
    }

    // Whether the conversion is what the provider does for the type anyway, as opposed to one that the model asks for: the
    // provider's mapping for the type, with nothing configured, has the same conversion. Then there is no other form to compare.
    private bool IsDefaultConversion(ValueConverter converter)
        => Dependencies.TypeMappingSource.FindMapping(converter.ModelClrType.UnwrapNullableType())
                is { Converter: { } unconvertedConverter }
            && unconvertedConverter.ProviderClrType == converter.ProviderClrType
            // A compiled model has every converter as a plain ValueConverter<,>, with expressions that are not written as the
            // converter's own are. The one that says of its provider values what the default says is taken to be the default.
            && (unconvertedConverter.GetType() == converter.GetType()
                || converter.GetType().IsGenericType
                && converter.GetType().GetGenericTypeDefinition() == typeof(ValueConverter<,>)
                && unconvertedConverter.ProviderValueSemantics is { } defaultSemantics
                && converter.ProviderValueSemantics is { } semantics
                && semantics.PreservesEquality == defaultSemantics.PreservesEquality
                && semantics.PreservesOrder == defaultSemantics.PreservesOrder
                && semantics.Format is null
                && defaultSemantics.Format is null);

    private void LogProviderValueUsed(SqlExpression expression)
    {
        if (expression.TypeMapping?.Converter is { } converter)
        {
            _queryCompilationContext.Logger.ProviderValueUsedInQueryWarning(converter, expression, FindConvertedProperty(expression));
        }
    }

    private void LogProviderValueConverted(SqlExpression expression)
    {
        if (expression.TypeMapping?.Converter is { } converter)
        {
            _queryCompilationContext.Logger.ProviderValueConvertedInQuery(converter, expression, FindConvertedProperty(expression));
        }
    }

    // A provider value that does not compare like the model values and that the provider cannot convert is compared as it is.
    // The result can be wrong, hence the warning.
    private SqlExpression ConvertFromProviderValue(SqlExpression expression)
    {
        if (TryConvertFromProviderValue(expression) is { } unconverted)
        {
            return unconverted;
        }

        LogProviderValueUsed(expression);

        return expression;
    }

    private SqlExpression? TryConvertFromProviderValue(SqlExpression expression)
    {
        var unconverted = TranslateFromProviderValue(expression);
        if (unconverted is not null)
        {
            LogProviderValueConverted(expression);
        }

        return unconverted;
    }

    // The value as the database would hold it with no value converter, where the provider can translate that. Nothing is logged.
    private SqlExpression? TranslateFromProviderValue(SqlExpression expression)
    {
        if (expression.TypeMapping is not { ProviderValueSemantics.Format: { } format, Converter: { } converter } typeMapping
            || IsDefaultConversion(converter))
        {
            return null;
        }

        // The same expression, seen as what is stored.
        var providerValue = new ClrTypeChangeExpression(expression, converter.ProviderClrType, FindProviderTypeMapping(typeMapping));

        if (TranslateFromProviderValue(providerValue, format, converter.ModelClrType.UnwrapNullableType(), typeMapping)
            is not { } unconverted)
        {
            return null;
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
