// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Diagnostics.CodeAnalysis;

namespace Microsoft.EntityFrameworkCore.Storage.ValueConversion.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public static class ProviderValueSemanticsFactory
{
    // Each numeric type with the other numeric types that hold every one of its values exactly.
    private static readonly Dictionary<Type, Type[]> LosslessTargets = new()
    {
        [typeof(sbyte)] = [typeof(short), typeof(int), typeof(long), typeof(float), typeof(double), typeof(decimal)],
        [typeof(byte)] =
        [
            typeof(short), typeof(ushort), typeof(int), typeof(uint), typeof(long), typeof(ulong), typeof(float), typeof(double),
            typeof(decimal)
        ],
        [typeof(short)] = [typeof(int), typeof(long), typeof(float), typeof(double), typeof(decimal)],
        [typeof(ushort)] = [typeof(int), typeof(uint), typeof(long), typeof(ulong), typeof(float), typeof(double), typeof(decimal)],
        [typeof(int)] = [typeof(long), typeof(double), typeof(decimal)],
        [typeof(uint)] = [typeof(long), typeof(ulong), typeof(double), typeof(decimal)],
        [typeof(long)] = [typeof(decimal)],
        [typeof(ulong)] = [typeof(decimal)],
        [typeof(float)] = [typeof(double)]
    };

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static ProviderValueSemantics? Compose(ProviderValueSemantics? first, ProviderValueSemantics? second)
        // The semantics of two conversions applied one after the other. Nothing is known where either says nothing.
        => first is null || second is null
            ? null
            : new ProviderValueSemantics(
                first.PreservesEquality && second.PreservesEquality,
                first.PreservesOrder && second.PreservesOrder);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static ProviderValueSemantics? ForNumericCast(Type modelType, Type providerType)
    {
        modelType = modelType.UnwrapNullableType();
        modelType = modelType.IsEnum ? modelType.GetEnumUnderlyingType() : modelType;
        providerType = providerType.UnwrapNullableType();
        providerType = providerType.IsEnum ? providerType.GetEnumUnderlyingType() : providerType;

        // A cast that can lose or wrap values makes different values equal, or reorders them, so nothing is claimed for it.
        return (modelType == providerType && modelType.IsNumeric())
            || (LosslessTargets.TryGetValue(modelType, out var targets) && targets.Contains(providerType))
                ? new ProviderValueSemantics(preservesEquality: true, preservesOrder: true)
                : null;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static ProviderValueSemantics ForNumberAsString(Type numberType)
    {
        numberType = numberType.UnwrapNullableType();

        // Digits never sort like the number. A decimal keeps its scale, so 1.0 and 1.00 are stored differently. Equality of
        // floating-point numbers is taken as preserved, although a zero keeps its sign: a negative zero is rare, and every other
        // comparison would pay for it.
        return new ProviderValueSemantics(
            preservesEquality: numberType != typeof(decimal),
            preservesOrder: false,
            ProviderValueFormat.InvariantText);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static ProviderValueSemantics ForNumberAsBytes(Type numberType)
    {
        numberType = numberType.UnwrapNullableType();
        numberType = numberType.IsEnum ? numberType.GetEnumUnderlyingType() : numberType;

        // The bytes are big-endian, so they sort like the number only when it has no sign. The bits of a decimal include its
        // scale. Those of a floating-point zero include its sign, which is left out of account as it is for text.
        return new ProviderValueSemantics(
            preservesEquality: numberType != typeof(decimal),
            preservesOrder: numberType == typeof(byte)
            || numberType == typeof(ushort)
            || numberType == typeof(uint)
            || numberType == typeof(ulong)
            || numberType == typeof(char));
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static ProviderValueSemantics ForEnumAsString<TEnum>()
        where TEnum : struct, Enum
        => EnumAsString<TEnum>.Semantics;

    private static class EnumAsString<TEnum>
        where TEnum : struct, Enum
    {
        // A combination of flags is stored as a list of names, which no finite map covers.
        public static readonly ProviderValueSemantics Semantics = new EnumAsStringSemantics<TEnum>(
            typeof(TEnum).IsDefined(typeof(FlagsAttribute), inherit: false)
                ? null
                // A value with no name is stored as the text of its number.
                : new ProviderValueMapFormat(
                    Enum.GetNames<TEnum>().Select(n => new KeyValuePair<object, object>(n, Enum.Parse<TEnum>(n))),
                    otherValuesFormat: ProviderValueFormat.InvariantText));
    }

    private sealed class EnumAsStringSemantics<TEnum>(ProviderValueFormat? format)
        : ProviderValueSemantics(preservesEquality: true, preservesOrder: false, format)
        where TEnum : struct, Enum
    {
        // Generated code gets the map from the enum, since writing every member for every property makes a compiled model large.
        [Experimental(EFDiagnostics.PrecompiledQueryExperimental)]
        public override Expression ConstructorExpression
            => Expression.Call(typeof(ProviderValueSemanticsFactory), nameof(ForEnumAsString), [typeof(TEnum)]);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static ProviderValueSemantics? ForTwoValues<TProvider>(TProvider falseValue, TProvider trueValue)
    {
        if (falseValue is null
            || trueValue is null
            || EqualityComparer<TProvider>.Default.Equals(falseValue, trueValue))
        {
            return null;
        }

        // Text is sorted by a collation, most of which ignore case or put lower case first. Two strings are in order where
        // they are with and without their case.
        var comparison = falseValue is string falseString && trueValue is string trueString
            ? Math.Max(
                string.CompareOrdinal(falseString, trueString),
                string.Compare(falseString, trueString, StringComparison.OrdinalIgnoreCase))
            : falseValue is IComparable<TProvider> comparable
                ? comparable.CompareTo(trueValue)
                : 1;

        return new ProviderValueSemantics(
            preservesEquality: true,
            preservesOrder: comparison < 0,
            // Whatever is not the value for true is read as false.
            new ProviderValueMapFormat(
                [new KeyValuePair<object, object>(falseValue, false), new KeyValuePair<object, object>(trueValue, true)],
                otherValuesModelValue: false));
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static ProviderValueSemantics? ForBoolAsString(string falseValue, string trueValue)
    {
        var semantics = ForTwoValues(falseValue, trueValue);

        // The converter reads text by its first character only. A character that a database could give a meaning of its own when
        // it looks for text starting with it, such as a wildcard, keeps the map of the two values that the converter writes.
        return semantics is not null
            && trueValue.Length > 0
            && char.IsLetterOrDigit(trueValue[0])
                ? new ProviderValueSemantics(
                    semantics.PreservesEquality, semantics.PreservesOrder, new ProviderValueFirstCharacterFormat(trueValue[0]))
                : semantics;
    }
}
