// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore.Storage.Json;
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
    private static readonly Type[] JsonCollectionReaderWriterTypes =
    [
        typeof(JsonCollectionOfStructsReaderWriter<,>),
        typeof(JsonCollectionOfNullableStructsReaderWriter<,>),
        typeof(JsonCollectionOfReferencesReaderWriter<,>)
    ];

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
    {
        Check.NotNull(convertToProviderExpression);
        Check.NotNull(convertFromProviderExpression);

        ConvertToProviderExpression = EnsureContextParameter(convertToProviderExpression);
        ConvertFromProviderExpression = EnsureContextParameter(convertFromProviderExpression);
        ConvertsNulls = convertsNulls;
        MappingHints = mappingHints;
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

        if (!RuntimeFeature.IsDynamicCodeSupported)
        {
            throw new InvalidOperationException(CoreStrings.NativeAotNoCompiledModel);
        }

        var typesMatch = ProviderClrType.UnwrapNullableType() == secondConverter.ModelClrType.UnwrapNullableType();
        if (!typesMatch)
        {
            var jsonCollectionConverterType = secondConverter.GetType()
                .GetGenericTypeImplementations(typeof(CollectionToJsonStringConverter<>))
                .FirstOrDefault();

            if (jsonCollectionConverterType == null
                || !secondConverter.ModelClrType.IsAssignableFrom(ProviderClrType))
            {
                throw new ArgumentException(
                    CoreStrings.ConvertersCannotBeComposed(
                        ModelClrType.ShortDisplayName(),
                        ProviderClrType.ShortDisplayName(),
                        secondConverter.ModelClrType.ShortDisplayName(),
                        secondConverter.ProviderClrType.ShortDisplayName()));
            }

            if (!CanReadJsonCollectionAs(ProviderClrType, secondConverter, jsonCollectionConverterType))
            {
                throw new ArgumentException(
                    CoreStrings.ConvertersCannotBeComposedForJsonCollection(
                        ModelClrType.ShortDisplayName(),
                        ProviderClrType.ShortDisplayName(),
                        secondConverter.ModelClrType.ShortDisplayName(),
                        secondConverter.ProviderClrType.ShortDisplayName()));
            }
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

    // A collection-to-JSON converter takes any IEnumerable<T>, so the first converter may produce a more specific type, like List<T>.
    // When reading, the collection that the JSON reader/writer creates is then cast to that type, so the cast must always succeed.
    // The reader/writer adds the elements through IList<T>, so it can't create other collections, such as HashSet<T>.
    private static bool CanReadJsonCollectionAs(Type collectionType, ValueConverter jsonCollectionConverter, Type jsonCollectionConverterType)
    {
        var readerWriterType = ((JsonValueReaderWriter)jsonCollectionConverterType
                .GetProperty(nameof(CollectionToJsonStringConverter<object>.JsonReaderWriter))!
                .GetValue(jsonCollectionConverter)!)
            .GetType();

        var createdType = JsonCollectionReaderWriterTypes
            .SelectMany(readerWriterType.GetGenericTypeImplementations)
            .FirstOrDefault()?
            .GenericTypeArguments[0];

        return createdType != null
            && createdType.GetGenericTypeImplementations(typeof(IList<>)).Any()
            && collectionType.IsAssignableFrom(createdType);
    }

    /// <summary>
    ///     The expression representing construction of this object.
    /// </summary>
    [Experimental(EFDiagnostics.PrecompiledQueryExperimental)]
    public abstract Expression ConstructorExpression { get; }

    /// <summary>
    ///     The expression representing construction of this object without <see cref="ConverterMappingHints" />.
    /// </summary>
    [EntityFrameworkInternal, Experimental(EFDiagnostics.PrecompiledQueryExperimental)]
    public virtual Expression ConstructorExpressionWithoutMappingHints
        => ConstructorExpression;
}
