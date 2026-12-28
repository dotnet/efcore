// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Internal;

namespace Microsoft.EntityFrameworkCore.Storage.ValueConversion;

/// <summary>
///     Defines conversions from an object of one type in a model to an object of the same or
///     different type in the store.
/// </summary>
/// <remarks>
///     See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
/// </remarks>
public class ValueConverter<TModel, TProvider> : ValueConverter
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="ValueConverter{TModel,TProvider}" /> class.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
    /// </remarks>
    /// <param name="convertToProviderExpression">An expression to convert objects when writing data to the store.</param>
    /// <param name="convertFromProviderExpression">An expression to convert objects when reading data from the store.</param>
    public ValueConverter(
        Expression<Func<TModel, TProvider>> convertToProviderExpression,
        Expression<Func<TProvider, TModel>> convertFromProviderExpression)
        : this(
            Check.NotNull(convertToProviderExpression),
            Check.NotNull(convertFromProviderExpression),
            null,
            convertsNulls: false)
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="ValueConverter{TModel,TProvider}" /> class.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
    /// </remarks>
    /// <param name="convertToProviderExpression">An expression to convert objects when writing data to the store.</param>
    /// <param name="convertFromProviderExpression">An expression to convert objects when reading data from the store.</param>
    /// <param name="mappingHints">
    ///     Hints that can be used by the <see cref="ITypeMappingSource" /> to create data types with appropriate
    ///     facets for the converted data.
    /// </param>
    public ValueConverter(
        Expression<Func<TModel, TProvider>> convertToProviderExpression,
        Expression<Func<TProvider, TModel>> convertFromProviderExpression,
        ConverterMappingHints? mappingHints)
        : this(
            Check.NotNull(convertToProviderExpression),
            Check.NotNull(convertFromProviderExpression),
            mappingHints,
            convertsNulls: false)
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="ValueConverter{TModel,TProvider}" /> class.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
    /// </remarks>
    /// <param name="convertToProviderExpression">An expression to convert objects when writing data to the store.</param>
    /// <param name="convertFromProviderExpression">An expression to convert objects when reading data from the store.</param>
    /// <param name="mappingHints">
    ///     Hints that can be used by the <see cref="ITypeMappingSource" /> to create data types with appropriate
    ///     facets for the converted data.
    /// </param>
    /// <param name="providerValueSemantics">
    ///     How the provider values relate to the model values for equality and ordering, or <see langword="null" /> to have queries
    ///     compare and order by the provider values.
    /// </param>
    public ValueConverter(
        Expression<Func<TModel, TProvider>> convertToProviderExpression,
        Expression<Func<TProvider, TModel>> convertFromProviderExpression,
        ConverterMappingHints? mappingHints,
        ProviderValueSemantics? providerValueSemantics)
        : this(
            Check.NotNull(convertToProviderExpression),
            Check.NotNull(convertFromProviderExpression),
            mappingHints,
            convertsNulls: false,
            providerValueSemantics)
    {
    }

    /// <summary>
    ///     <para>
    ///         Initializes a new instance of the <see cref="ValueConverter{TModel,TProvider}" /> class, allowing conversion of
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
    /// <param name="convertToProviderExpression">An expression to convert objects when writing data to the store.</param>
    /// <param name="convertFromProviderExpression">An expression to convert objects when reading data from the store.</param>
    /// <param name="convertsNulls">
    ///     If <see langword="true" />, then the nulls will be passed to the converter for conversion. Otherwise null
    ///     values always remain null.
    /// </param>
    [EntityFrameworkInternal]
    public ValueConverter(
        Expression<Func<TModel, TProvider>> convertToProviderExpression,
        Expression<Func<TProvider, TModel>> convertFromProviderExpression,
        bool convertsNulls)
        : this(
            Check.NotNull(convertToProviderExpression),
            Check.NotNull(convertFromProviderExpression),
            null,
            convertsNulls)
    {
    }

    /// <summary>
    ///     <para>
    ///         Initializes a new instance of the <see cref="ValueConverter{TModel,TProvider}" /> class, allowing conversion of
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
    /// <param name="convertToProviderExpression">An expression to convert objects when writing data to the store.</param>
    /// <param name="convertFromProviderExpression">An expression to convert objects when reading data from the store.</param>
    /// <param name="convertsNulls">
    ///     If <see langword="true" />, then the nulls will be passed to the converter for conversion. Otherwise null
    ///     values always remain null.
    /// </param>
    /// <param name="mappingHints">
    ///     Hints that can be used by the <see cref="ITypeMappingSource" /> to create data types with appropriate
    ///     facets for the converted data.
    /// </param>
    [EntityFrameworkInternal]
    public ValueConverter(
        Expression<Func<TModel, TProvider>> convertToProviderExpression,
        Expression<Func<TProvider, TModel>> convertFromProviderExpression,
        bool convertsNulls,
        ConverterMappingHints? mappingHints)
        : this(
            Check.NotNull(convertToProviderExpression),
            Check.NotNull(convertFromProviderExpression),
            mappingHints,
            convertsNulls)
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="ValueConverter{TModel,TProvider}" /> class with conversions
    ///     that receive the current context, when available.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Query constants may be converted and cached, so a constant's provider value should be the same across contexts.
    ///     </para>
    ///     <para>The context parameter may be <see langword="null" /> when no context is available.</para>
    /// </remarks>
    /// <param name="convertToProviderExpression">An expression to convert objects when writing data to the store.</param>
    /// <param name="convertFromProviderExpression">An expression to convert objects when reading data from the store.</param>
    public ValueConverter(
        Expression<Func<TModel, DbContext?, TProvider>> convertToProviderExpression,
        Expression<Func<TProvider, DbContext?, TModel>> convertFromProviderExpression)
        : this(
            Check.NotNull(convertToProviderExpression),
            Check.NotNull(convertFromProviderExpression),
            null,
            convertsNulls: false)
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="ValueConverter{TModel,TProvider}" /> class with conversions
    ///     that receive the current context, when available.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Query constants may be converted and cached, so a constant's provider value should be the same across contexts.
    ///     </para>
    ///     <para>The context parameter may be <see langword="null" /> when no context is available.</para>
    /// </remarks>
    /// <param name="convertToProviderExpression">An expression to convert objects when writing data to the store.</param>
    /// <param name="convertFromProviderExpression">An expression to convert objects when reading data from the store.</param>
    /// <param name="mappingHints">Hints for the provider type mapping.</param>
    public ValueConverter(
        Expression<Func<TModel, DbContext?, TProvider>> convertToProviderExpression,
        Expression<Func<TProvider, DbContext?, TModel>> convertFromProviderExpression,
        ConverterMappingHints? mappingHints)
        : this(
            Check.NotNull(convertToProviderExpression),
            Check.NotNull(convertFromProviderExpression),
            mappingHints,
            convertsNulls: false)
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="ValueConverter{TModel,TProvider}" /> class with conversions
    ///     that receive the current context, when available.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Query constants may be converted and cached, so a constant's provider value should be the same across contexts.
    ///     </para>
    ///     <para>The context parameter may be <see langword="null" /> when no context is available.</para>
    /// </remarks>
    /// <param name="convertToProviderExpression">An expression to convert objects when writing data to the store.</param>
    /// <param name="convertFromProviderExpression">An expression to convert objects when reading data from the store.</param>
    /// <param name="mappingHints">Hints for the provider type mapping.</param>
    /// <param name="providerValueSemantics">
    ///     How the provider values relate to the model values for equality and ordering, or <see langword="null" /> to have queries
    ///     compare and order by the provider values.
    /// </param>
    public ValueConverter(
        Expression<Func<TModel, DbContext?, TProvider>> convertToProviderExpression,
        Expression<Func<TProvider, DbContext?, TModel>> convertFromProviderExpression,
        ConverterMappingHints? mappingHints,
        ProviderValueSemantics? providerValueSemantics)
        : this(
            Check.NotNull(convertToProviderExpression),
            Check.NotNull(convertFromProviderExpression),
            mappingHints,
            convertsNulls: false,
            providerValueSemantics)
    {
    }

    /// <summary>
    ///     <para>
    ///         Initializes a new instance of the <see cref="ValueConverter{TModel,TProvider}" /> class, allowing conversion of
    ///         nulls and conversions that receive the current context, when available.
    ///     </para>
    ///     <para>
    ///         Warning: this is currently an internal API since converting nulls to and from the database can lead to broken
    ///         queries and other issues. See <see href="https://github.com/dotnet/efcore/issues/26230">GitHub issue #26230</see>
    ///         for more information and examples.
    ///     </para>
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Query constants may be converted and cached, so a constant's provider value should be the same across contexts.
    ///     </para>
    ///     <para>The context parameter may be <see langword="null" /> when no context is available.</para>
    /// </remarks>
    /// <param name="convertToProviderExpression">An expression to convert objects when writing data to the store.</param>
    /// <param name="convertFromProviderExpression">An expression to convert objects when reading data from the store.</param>
    /// <param name="convertsNulls">
    ///     If <see langword="true" />, then the nulls will be passed to the converter for conversion. Otherwise null
    ///     values always remain null.
    /// </param>
    [EntityFrameworkInternal]
    public ValueConverter(
        Expression<Func<TModel, DbContext?, TProvider>> convertToProviderExpression,
        Expression<Func<TProvider, DbContext?, TModel>> convertFromProviderExpression,
        bool convertsNulls)
        : this(
            Check.NotNull(convertToProviderExpression),
            Check.NotNull(convertFromProviderExpression),
            null,
            convertsNulls)
    {
    }

    /// <summary>
    ///     <para>
    ///         Initializes a new instance of the <see cref="ValueConverter{TModel,TProvider}" /> class, allowing conversion of
    ///         nulls and conversions that receive the current context, when available.
    ///     </para>
    ///     <para>
    ///         Warning: this is currently an internal API since converting nulls to and from the database can lead to broken
    ///         queries and other issues. See <see href="https://github.com/dotnet/efcore/issues/26230">GitHub issue #26230</see>
    ///         for more information and examples.
    ///     </para>
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Query constants may be converted and cached, so a constant's provider value should be the same across contexts.
    ///     </para>
    ///     <para>The context parameter may be <see langword="null" /> when no context is available.</para>
    /// </remarks>
    /// <param name="convertToProviderExpression">An expression to convert objects when writing data to the store.</param>
    /// <param name="convertFromProviderExpression">An expression to convert objects when reading data from the store.</param>
    /// <param name="convertsNulls">
    ///     If <see langword="true" />, then the nulls will be passed to the converter for conversion. Otherwise null
    ///     values always remain null.
    /// </param>
    /// <param name="mappingHints">Hints for the provider type mapping.</param>
    [EntityFrameworkInternal]
    public ValueConverter(
        Expression<Func<TModel, DbContext?, TProvider>> convertToProviderExpression,
        Expression<Func<TProvider, DbContext?, TModel>> convertFromProviderExpression,
        bool convertsNulls,
        ConverterMappingHints? mappingHints)
        : this(
            Check.NotNull(convertToProviderExpression),
            Check.NotNull(convertFromProviderExpression),
            mappingHints,
            convertsNulls)
    {
    }

    private ValueConverter(
        LambdaExpression convertToProviderExpression,
        LambdaExpression convertFromProviderExpression,
        ConverterMappingHints? mappingHints,
        bool convertsNulls,
        ProviderValueSemantics? providerValueSemantics = null)
        : base(
            convertToProviderExpression,
            convertFromProviderExpression,
            convertsNulls,
            mappingHints,
            providerValueSemantics)
    {
    }

    private static T Sanitize<T>(object value)
    {
        var unwrappedType = typeof(T).UnwrapNullableType();

        if (unwrappedType.IsInstanceOfType(value))
        {
            return (T)value;
        }

        // Convert.ChangeType cannot convert to enum types; use Enum.ToObject instead, which handles
        // conversion from different enum types (with the same underlying type) or from integral types.
        return unwrappedType.IsEnum ? (T)Enum.ToObject(unwrappedType, value) : (T)Convert.ChangeType(value, unwrappedType);
    }

    /// <summary>
    ///     Gets the function to convert objects when writing data to the store,
    ///     setup to handle nulls, boxing, and non-exact matches of simple types.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
    /// </remarks>
    [field: AllowNull, MaybeNull]
    public override Func<object?, DbContext?, object?> ConvertToProvider
        => NonCapturingLazyInitializer.EnsureInitialized(
            ref field, this, static c => SanitizeConverter(c.ConvertToProviderTyped, c.ConvertsNulls));

    /// <summary>
    ///     Gets the function to convert objects when reading data from the store,
    ///     setup to handle nulls, boxing, and non-exact matches of simple types.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
    /// </remarks>
    [field: AllowNull, MaybeNull]
    public override Func<object?, DbContext?, object?> ConvertFromProvider
        => NonCapturingLazyInitializer.EnsureInitialized(
            ref field, this, static c => SanitizeConverter(c.ConvertFromProviderTyped, c.ConvertsNulls));

    /// <summary>
    ///     Gets the function to convert objects when writing data to the store.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
    /// </remarks>
    [field: AllowNull, MaybeNull]
    public virtual Func<TModel, DbContext?, TProvider> ConvertToProviderTyped
        => NonCapturingLazyInitializer.EnsureInitialized(
            ref field, this, static c => c.ConvertToProviderExpression.Compile());

    /// <summary>
    ///     Gets the function to convert objects when reading data from the store.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
    /// </remarks>
    [field: AllowNull, MaybeNull]
    public virtual Func<TProvider, DbContext?, TModel> ConvertFromProviderTyped
        => NonCapturingLazyInitializer.EnsureInitialized(
            ref field, this, static c => c.ConvertFromProviderExpression.Compile());

    /// <summary>
    ///     Gets the expression to convert objects when writing data to the store. It may not handle nulls, boxing,
    ///     and non-exact matches of simple types.
    /// </summary>
    /// <remarks>
    ///     An unused <see cref="DbContext" /> parameter is added if the supplied expression does not have one.
    ///     See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
    /// </remarks>
    public new virtual Expression<Func<TModel, DbContext?, TProvider>> ConvertToProviderExpression
        => (Expression<Func<TModel, DbContext?, TProvider>>)base.ConvertToProviderExpression;

    /// <summary>
    ///     Gets the expression to convert objects when reading data from the store. It may not handle nulls, boxing,
    ///     and non-exact matches of simple types.
    /// </summary>
    /// <remarks>
    ///     An unused <see cref="DbContext" /> parameter is added if the supplied expression does not have one.
    ///     See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
    /// </remarks>
    public new virtual Expression<Func<TProvider, DbContext?, TModel>> ConvertFromProviderExpression
        => (Expression<Func<TProvider, DbContext?, TModel>>)base.ConvertFromProviderExpression;

    private static Func<object?, DbContext?, object?> SanitizeConverter<TIn, TOut>(
        Func<TIn, DbContext?, TOut> convertFunc,
        bool convertsNulls)
        => convertsNulls
            ? (value, context) => convertFunc((TIn)value!, context)
            : (value, context) => value == null
                ? null
                : convertFunc(Sanitize<TIn>(value), context);

    /// <summary>
    ///     The CLR type used in the EF model.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
    /// </remarks>
    public override Type ModelClrType
        => typeof(TModel);

    /// <summary>
    ///     The CLR type used when reading and writing from the store.
    /// </summary>
    /// <remarks>
    ///     See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
    /// </remarks>
    public override Type ProviderClrType
        => typeof(TProvider);

    private readonly ConstructorInfo _constructorInfo = typeof(ValueConverter<TModel, TProvider>).GetConstructor(
    [
        typeof(Expression<Func<TModel, DbContext?, TProvider>>),
        typeof(Expression<Func<TProvider, DbContext?, TModel>>),
        typeof(ConverterMappingHints)
    ])!;

    private readonly ConstructorInfo _constructorInfoWithoutMappingHints =
        typeof(ValueConverter<TModel, TProvider>).GetConstructor(
        [
            typeof(Expression<Func<TModel, DbContext?, TProvider>>),
            typeof(Expression<Func<TProvider, DbContext?, TModel>>)
        ])!;

    private readonly ConstructorInfo _constructorInfoWithConvertsNulls = typeof(ValueConverter<TModel, TProvider>).GetConstructor(
    [
        typeof(Expression<Func<TModel, DbContext?, TProvider>>),
        typeof(Expression<Func<TProvider, DbContext?, TModel>>),
        typeof(bool),
        typeof(ConverterMappingHints)
    ])!;

    private readonly ConstructorInfo _constructorInfoWithConvertsNullsWithoutMappingHints =
        typeof(ValueConverter<TModel, TProvider>).GetConstructor(
        [
            typeof(Expression<Func<TModel, DbContext?, TProvider>>),
            typeof(Expression<Func<TProvider, DbContext?, TModel>>),
            typeof(bool)
        ])!;

    private static readonly ConstructorInfo ConstructorInfoWithProviderValueSemantics
        = typeof(ValueConverter<TModel, TProvider>).GetConstructor(
    [
        typeof(Expression<Func<TModel, DbContext?, TProvider>>),
        typeof(Expression<Func<TProvider, DbContext?, TModel>>),
        typeof(ConverterMappingHints),
        typeof(ProviderValueSemantics)
    ])!;

    private Expression ConstructorExpressionCore(bool includeMappingHints, bool includeProviderValueSemantics = true)
    {
        if (!includeMappingHints)
        {
            // Nothing is claimed about a converter that converts nulls, so there are no semantics to carry.
            // The copy for conversion only carries nothing that describes the values.
            if (includeProviderValueSemantics
                && ProviderValueSemantics is { } semanticsWithoutHints
                && !ConvertsNulls)
            {
                return Expression.New(
                    ConstructorInfoWithProviderValueSemantics,
                    ConvertToProviderExpression,
                    ConvertFromProviderExpression,
                    Expression.Default(typeof(ConverterMappingHints)),
                    semanticsWithoutHints.ConstructorExpression);
            }

            return ConvertsNulls
                ? Expression.New(
                    _constructorInfoWithConvertsNullsWithoutMappingHints,
                    ConvertToProviderExpression,
                    ConvertFromProviderExpression,
                    Expression.Constant(true))
                : Expression.New(
                    _constructorInfoWithoutMappingHints,
                    ConvertToProviderExpression,
                    ConvertFromProviderExpression);
        }

        var mappingHintsExpression = MappingHints != null
            ? (Expression)Expression.New(
                MappingHintsCtor,
                Expression.Constant(MappingHints.Size, typeof(int?)),
                Expression.Constant(MappingHints.Precision, typeof(int?)),
                Expression.Constant(MappingHints.Scale, typeof(int?)),
                Expression.Constant(MappingHints.IsUnicode, typeof(bool?)))
            : Expression.Default(typeof(ConverterMappingHints));

        // Nothing is claimed about a converter that converts nulls, so there are no semantics to carry.
        if (ProviderValueSemantics is { } providerValueSemantics
            && !ConvertsNulls)
        {
            return Expression.New(
                ConstructorInfoWithProviderValueSemantics,
                ConvertToProviderExpression,
                ConvertFromProviderExpression,
                mappingHintsExpression,
                providerValueSemantics.ConstructorExpression);
        }

        return ConvertsNulls
            ? Expression.New(
                _constructorInfoWithConvertsNulls,
                ConvertToProviderExpression,
                ConvertFromProviderExpression,
                Expression.Constant(true),
                mappingHintsExpression)
            : Expression.New(
                _constructorInfo,
                ConvertToProviderExpression,
                ConvertFromProviderExpression,
                mappingHintsExpression);
    }

    /// <inheritdoc />
    public override Expression ConstructorExpression
        => ConstructorExpressionCore(includeMappingHints: true);

    /// <inheritdoc />
    public override Expression ConstructorExpressionWithoutMappingHints
        => ConstructorExpressionCore(includeMappingHints: false);

    /// <inheritdoc />
    public override Expression ConstructorExpressionForConversionOnly
        => ConstructorExpressionCore(includeMappingHints: false, includeProviderValueSemantics: false);
}
