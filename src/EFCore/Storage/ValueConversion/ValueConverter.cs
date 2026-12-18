// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion.Internal;

namespace Microsoft.EntityFrameworkCore.Storage.ValueConversion;

/// <summary>
///     Defines conversions from an object of one type in a model to an object of the same or
///     different type in the store.
/// </summary>
/// <remarks>
///     See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
/// </remarks>
public abstract class ValueConverter
{
    internal static readonly ConstructorInfo MappingHintsCtor
        = typeof(ConverterMappingHints).GetConstructor(
            [typeof(int?), typeof(int?), typeof(int?), typeof(bool?)])!;

    /// <summary>
    ///     Initializes a new instance of the <see cref="ValueConverter" /> class.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
    /// </remarks>
    /// <param name="convertToProviderExpression">
    ///     The expression to convert objects when writing data to the store. It may not handle nulls, boxing,
    ///     and non-exact matches of simple types.
    /// </param>
    /// <param name="convertFromProviderExpression">
    ///     The expression to convert objects when reading data from the store. It may not handle nulls, boxing,
    ///     and non-exact matches of simple types.
    /// </param>
    /// <param name="mappingHints">
    ///     Hints that can be used by the <see cref="ITypeMappingSource" /> to create data types with appropriate
    ///     facets for the converted data.
    /// </param>
    protected ValueConverter(
        LambdaExpression convertToProviderExpression,
        LambdaExpression convertFromProviderExpression,
        ConverterMappingHints? mappingHints = null)
        : this(convertToProviderExpression, convertFromProviderExpression, false, mappingHints)
    {
    }

    /// <summary>
    ///     <para>
    ///         Initializes a new instance of the <see cref="ValueConverter" /> class, allowing conversion of
    ///         nulls.
    ///     </para>
    ///     <para>
    ///         Warning: this is currently an internal API since converting nulls to and from the database can lead to broken
    ///         queries and other issues. See <see href="https://github.com/dotnet/efcore/issues/26230">GitHub issue #26230</see>
    ///         for more information and examples.
    ///     </para>
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
    /// </remarks>
    /// <param name="convertToProviderExpression">
    ///     The expression to convert objects when writing data to the store. It may not handle nulls, boxing,
    ///     and non-exact matches of simple types.
    /// </param>
    /// <param name="convertFromProviderExpression">
    ///     The expression to convert objects when reading data from the store. It may not handle nulls, boxing,
    ///     and non-exact matches of simple types.
    /// </param>
    /// <param name="convertsNulls">
    ///     If <see langword="true" />, then the nulls will be passed to the converter for conversion. Otherwise null
    ///     values always remain null.
    /// </param>
    /// <param name="mappingHints">
    ///     Hints that can be used by the <see cref="ITypeMappingSource" /> to create data types with appropriate
    ///     facets for the converted data.
    /// </param>
    [EntityFrameworkInternal]
    protected ValueConverter(
        LambdaExpression convertToProviderExpression,
        LambdaExpression convertFromProviderExpression,
        bool convertsNulls,
        ConverterMappingHints? mappingHints = null)
        : this(convertToProviderExpression, convertFromProviderExpression, convertsNulls, mappingHints, providerValueSemantics: null)
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="ValueConverter" /> class.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
    /// </remarks>
    /// <param name="convertToProviderExpression">
    ///     The expression to convert objects when writing data to the store. It may not handle nulls, boxing,
    ///     and non-exact matches of simple types.
    /// </param>
    /// <param name="convertFromProviderExpression">
    ///     The expression to convert objects when reading data from the store. It may not handle nulls, boxing,
    ///     and non-exact matches of simple types.
    /// </param>
    /// <param name="mappingHints">
    ///     Hints that can be used by the <see cref="ITypeMappingSource" /> to create data types with appropriate
    ///     facets for the converted data.
    /// </param>
    /// <param name="providerValueSemantics">
    ///     How the provider values relate to the model values for equality and ordering, or <see langword="null" /> to have queries
    ///     compare and order by the provider values.
    /// </param>
    protected ValueConverter(
        LambdaExpression convertToProviderExpression,
        LambdaExpression convertFromProviderExpression,
        ConverterMappingHints? mappingHints,
        ProviderValueSemantics? providerValueSemantics)
        : this(convertToProviderExpression, convertFromProviderExpression, convertsNulls: false, mappingHints, providerValueSemantics)
    {
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    protected ValueConverter(
        LambdaExpression convertToProviderExpression,
        LambdaExpression convertFromProviderExpression,
        bool convertsNulls,
        ConverterMappingHints? mappingHints,
        ProviderValueSemantics? providerValueSemantics)
    {
        Check.NotNull(convertToProviderExpression);
        Check.NotNull(convertFromProviderExpression);

        ConvertToProviderExpression = EnsureContextParameter(convertToProviderExpression);
        ConvertFromProviderExpression = EnsureContextParameter(convertFromProviderExpression);
        ConvertsNulls = convertsNulls;
        MappingHints = mappingHints;

        if (providerValueSemantics?.Format is ProviderValueMapFormat map)
        {
            var modelClrType = convertToProviderExpression.Parameters[0].Type.UnwrapNullableType();
            var providerClrType = convertToProviderExpression.ReturnType.UnwrapNullableType();
            foreach (var (providerValue, modelValue) in map.Entries)
            {
                if (!providerClrType.IsInstanceOfType(providerValue)
                    || !modelClrType.IsInstanceOfType(modelValue))
                {
                    throw new ArgumentException(
                        CoreStrings.ProviderValueMapWrongType(
                            providerValue, modelValue, providerClrType.ShortDisplayName(), modelClrType.ShortDisplayName()),
                        nameof(providerValueSemantics));
                }
            }

            if (map.OtherValuesModelValue is { } otherValuesModelValue
                && !modelClrType.IsInstanceOfType(otherValuesModelValue))
            {
                throw new ArgumentException(
                    CoreStrings.ProviderValueMapWrongOtherValuesType(otherValuesModelValue, modelClrType.ShortDisplayName()),
                    nameof(providerValueSemantics));
            }
        }

        ProviderValueSemantics = providerValueSemantics;
    }

    private static LambdaExpression EnsureContextParameter(LambdaExpression expression)
    {
        if (expression.Parameters.Count == 2)
        {
            if (expression.Parameters[1].Type != typeof(DbContext))
            {
                throw new ArgumentException(CoreStrings.InvalidValueConverterExpression, nameof(expression));
            }

            return expression;
        }

        if (expression.Parameters.Count != 1)
        {
            throw new ArgumentException(CoreStrings.InvalidValueConverterExpression, nameof(expression));
        }

        var context = Expression.Parameter(typeof(DbContext), "context");
        var delegateType = typeof(Func<,,>).MakeGenericType(
            expression.Parameters[0].Type,
            typeof(DbContext),
            expression.ReturnType);

        return Expression.Lambda(delegateType, expression.Body, expression.Parameters[0], context);
    }

    /// <summary>
    ///     Gets the function to convert objects when writing data to the store,
    ///     setup to handle nulls, boxing, and non-exact matches of simple types.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
    /// </remarks>
    public abstract Func<object?, DbContext?, object?> ConvertToProvider { get; }

    /// <summary>
    ///     Gets the function to convert objects when reading data from the store,
    ///     setup to handle nulls, boxing, and non-exact matches of simple types.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
    /// </remarks>
    public abstract Func<object?, DbContext?, object?> ConvertFromProvider { get; }

    /// <summary>
    ///     Gets the expression to convert objects when writing data to the store. It may not handle nulls, boxing,
    ///     and non-exact matches of simple types.
    /// </summary>
    /// <remarks>
    ///     An unused <see cref="DbContext" /> parameter is added if the supplied expression does not have one.
    ///     See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
    /// </remarks>
    public virtual LambdaExpression ConvertToProviderExpression { get; }

    /// <summary>
    ///     Gets the expression to convert objects when reading data from the store. It may not handle nulls, boxing,
    ///     and non-exact matches of simple types.
    /// </summary>
    /// <remarks>
    ///     An unused <see cref="DbContext" /> parameter is added if the supplied expression does not have one.
    ///     See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
    /// </remarks>
    public virtual LambdaExpression ConvertFromProviderExpression { get; }

    /// <summary>
    ///     The CLR type used in the EF model.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
    /// </remarks>
    public abstract Type ModelClrType { get; }

    /// <summary>
    ///     The CLR type used when reading and writing from the store.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
    /// </remarks>
    public abstract Type ProviderClrType { get; }

    /// <summary>
    ///     Hints that can be used by the <see cref="ITypeMappingSource" /> to create data types with appropriate
    ///     facets for the converted data.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
    /// </remarks>
    public virtual ConverterMappingHints? MappingHints { get; }

    /// <summary>
    ///     How the provider values relate to the model values for equality and ordering, which query translation uses to compare
    ///     and order by the model values. <see langword="null" /> if the converter says nothing, in which case queries compare
    ///     and order by the provider values.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This describes values that are not <see langword="null" />. Query translation does not use it for a converter
    ///         that <see cref="ConvertsNulls" />, which decides what <see langword="null" /> is in the database.
    ///     </para>
    ///     <para>
    ///         See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information
    ///         and examples.
    ///     </para>
    /// </remarks>
    public virtual ProviderValueSemantics? ProviderValueSemantics { get; }

    /// <summary>
    ///     If <see langword="true" />, then the nulls will be passed to the converter for conversion. Otherwise null
    ///     values always remain null.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         By default, value converters do not handle nulls so that a value converter for a non-nullable property (such as
    ///         a primary key) can be used for correlated nullable properties, such as any corresponding foreign key properties.
    ///     </para>
    ///     <para>
    ///         See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
    ///     </para>
    /// </remarks>
    public virtual bool ConvertsNulls { get; }

    /// <summary>
    ///     Checks that the type used with a value converter is supported by that converter and throws if not.
    /// </summary>
    /// <param name="type">The type to check.</param>
    /// <param name="converterType">The value converter type.</param>
    /// <param name="supportedTypes">The types that are supported.</param>
    /// <returns>The given type.</returns>
    protected static Type CheckTypeSupported(
        Type type,
        Type converterType,
        params Type[] supportedTypes)
    {
        Check.NotNull(type);
        Check.NotNull(converterType);
        Check.NotEmpty(supportedTypes);

        return !supportedTypes.Contains(type)
            ? throw new InvalidOperationException(
                CoreStrings.ConverterBadType(
                    converterType.ShortDisplayName(),
                    type.ShortDisplayName(),
                    string.Join(", ", supportedTypes.Select(t => $"'{t.ShortDisplayName()}'"))))
            : type;
    }

    /// <summary>
    ///     Composes another <see cref="ValueConverter" /> instance with this one such that
    ///     the result of the first conversion is used as the input to the second conversion.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
    /// </remarks>
    /// <param name="secondConverter">The second converter.</param>
    /// <returns>The composed converter.</returns>
    public virtual ValueConverter ComposeWith(
        ValueConverter? secondConverter)
    {
        if (secondConverter == null)
        {
            return this;
        }

        var typesMatch = ProviderClrType.UnwrapNullableType() == secondConverter.ModelClrType.UnwrapNullableType();
        if (!typesMatch)
        {
            secondConverter.ValidateComposedWithMismatchedType(this);
        }

        if (!RuntimeFeature.IsDynamicCodeSupported)
        {
            throw new InvalidOperationException(CoreStrings.NativeAotNoCompiledModel);
        }

        var needsCast = !typesMatch
            || (ProviderClrType.IsNullableType()
                && !secondConverter.ModelClrType.IsNullableType());

        var firstConverter
            = needsCast
                ? ComposeWith(
                    (ValueConverter)Activator.CreateInstance(
                        typeof(CastingConverter<,>).MakeGenericType(
                            ProviderClrType,
                            secondConverter.ModelClrType),
                        MappingHints)!)
                : this;

        var mappingHints = secondConverter.MappingHints == null
            ? firstConverter.MappingHints
            : secondConverter.MappingHints.With(firstConverter.MappingHints);

        return (ValueConverter)Activator.CreateInstance(
            typeof(CompositeValueConverter<,,>).MakeGenericType(
                firstConverter.ModelClrType,
                firstConverter.ProviderClrType,
                secondConverter.ProviderClrType),
            firstConverter,
            secondConverter,
            mappingHints)!;
    }

    // Called when the provider type of the first converter is not the model type of this converter. Composing then needs a cast in
    // both directions, which this converter must be able to support, so by default the converters can't be composed.
    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public virtual void ValidateComposedWithMismatchedType(ValueConverter firstConverter)
        => throw new ArgumentException(
            CoreStrings.ConvertersCannotBeComposed(
                firstConverter.ModelClrType.ShortDisplayName(),
                firstConverter.ProviderClrType.ShortDisplayName(),
                ModelClrType.ShortDisplayName(),
                ProviderClrType.ShortDisplayName()));

    /// <summary>
    ///     The expression representing construction of this object.
    /// </summary>
    [Experimental(EFDiagnostics.PrecompiledQueryExperimental)]
    public abstract Expression ConstructorExpression { get; }

    /// <summary>
    ///     The expression representing construction of this object without <see cref="ConverterMappingHints" />, but with
    ///     <see cref="ProviderValueSemantics" />.
    /// </summary>
    [EntityFrameworkInternal, Experimental(EFDiagnostics.PrecompiledQueryExperimental)]
    public virtual Expression ConstructorExpressionWithoutMappingHints
        => ConstructorExpression;

    /// <summary>
    ///     The expression representing construction of this object without <see cref="ConverterMappingHints" /> and without
    ///     <see cref="ProviderValueSemantics" />, for where the object is only used to convert values.
    /// </summary>
    [EntityFrameworkInternal, Experimental(EFDiagnostics.PrecompiledQueryExperimental)]
    public virtual Expression ConstructorExpressionForConversionOnly
        => ConstructorExpressionWithoutMappingHints;
}
