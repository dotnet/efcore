// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using Microsoft.EntityFrameworkCore.Query.Internal;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage.Internal;
using Microsoft.EntityFrameworkCore.Storage.Json;
using static System.Linq.Expressions.Expression;

namespace Microsoft.EntityFrameworkCore.Query;

/// <summary>
///     Utilities used for implementing <see cref="IRelationalQuotableExpression" />.
/// </summary>
[Experimental(EFDiagnostics.PrecompiledQueryExperimental)]
public static class RelationalExpressionQuotingUtilities
{
    private static readonly ParameterExpression RelationalModelParameter
        = Parameter(typeof(RelationalModel), "relationalModel");

    private static readonly ParameterExpression RelationalTypeMappingSourceParameter
        = Parameter(typeof(RelationalTypeMappingSource), "relationalTypeMappingSource");

    private static readonly MethodInfo RelationalModelFindTableMethod
        = typeof(RelationalModel).GetMethod(nameof(RelationalModel.FindTable), [typeof(string), typeof(string)])!;

    private static readonly MethodInfo RelationalModelFindDefaultTableMethod
        = typeof(RelationalModel).GetMethod(nameof(RelationalModel.FindDefaultTable), [typeof(string)])!;

    private static readonly MethodInfo RelationalModelFindViewMethod
        = typeof(RelationalModel).GetMethod(nameof(RelationalModel.FindView), [typeof(string), typeof(string)])!;

    private static readonly MethodInfo RelationalModelFindQueryMethod
        = typeof(RelationalModel).GetMethod(nameof(RelationalModel.FindQuery), [typeof(string)])!;

    private static readonly MethodInfo RelationalModelFindFunctionMethod
        = typeof(RelationalModel).GetMethod(
            nameof(RelationalModel.FindFunction), [typeof(string), typeof(string), typeof(IReadOnlyList<string>)])!;

    private static ConstructorInfo? _annotationConstructor;
    private static ConstructorInfo? _dictionaryConstructor;
    private static MethodInfo? _dictionaryAddMethod;
    private static MethodInfo? _hashSetAddMethod;

    private static readonly MethodInfo RelationalTypeMappingSourceFindMappingMethod
        = typeof(RelationalTypeMappingSource)
            .GetMethod(
                nameof(RelationalTypeMappingSource.FindMapping),
                [
                    typeof(Type), typeof(IModel), typeof(CoreTypeMapping), typeof(string), typeof(bool), typeof(bool?), typeof(int?),
                    typeof(bool?), typeof(bool?), typeof(int?), typeof(int?), typeof(bool?)
                ])!;

    private static readonly MethodInfo RelationalTypeMappingWithComposedConverterMethod
        = typeof(RelationalTypeMapping).GetMethod(
            nameof(RelationalTypeMapping.WithComposedConverter),
            [
                typeof(ValueConverter), typeof(ValueComparer), typeof(ValueComparer), typeof(CoreTypeMapping),
                typeof(JsonValueReaderWriter)
            ])!;

    private static readonly ConstructorInfo IncompatibleElementTypeMappingConstructor
        = typeof(IncompatibleElementTypeMapping).GetConstructor([typeof(RelationalTypeMapping), typeof(string), typeof(string)])!;

    private static readonly MethodInfo CoreTypeMappingWithJsonValueReaderWriterMethod
        = typeof(CoreTypeMapping).GetMethod(
            nameof(CoreTypeMapping.WithJsonValueReaderWriter), [typeof(JsonValueReaderWriter)])!;

    private static readonly MethodInfo RelationalTypeMappingWithTypeMappingInfoMethod
        = typeof(RelationalTypeMapping).GetMethod(
            nameof(RelationalTypeMapping.WithTypeMappingInfo), [typeof(RelationalTypeMappingInfo).MakeByRefType()])!;

    private static readonly PropertyInfo RelationalTypeMappingInfoIsJsonProperty
        = typeof(RelationalTypeMappingInfo).GetProperty(nameof(RelationalTypeMappingInfo.IsJson))!;

    /// <summary>
    ///     If <paramref name="expression" /> is <see langword="null" />, returns a <see cref="ConstantExpression" /> with a
    ///     <see langword="null" /> value. Otherwise, calls <see cref="IRelationalQuotableExpression.Quote" /> and returns the result.
    /// </summary>
    public static Expression QuoteOrNull<T>(T? expression)
        where T : IRelationalQuotableExpression
        => expression is null ? Constant(null, typeof(T)) : expression.Quote();

    /// <summary>
    ///     Quotes a relational type mapping.
    /// </summary>
    public static Expression QuoteTypeMapping(RelationalTypeMapping? typeMapping)
        => Constant(typeMapping, typeof(RelationalTypeMapping));

    /// <summary>
    ///     Quotes a type mapping after validating that it can be resolved from the mapping source.
    /// </summary>
    /// <param name="typeMapping">The mapping to resolve.</param>
    /// <param name="model">The model.</param>
    /// <param name="typeMappingSource">The mapping source.</param>
    /// <returns>An expression that resolves the mapping and any non-default element mapping.</returns>
    public static Expression QuoteTypeMapping(
        RelationalTypeMapping typeMapping,
        IModel model,
        IRelationalTypeMappingSource typeMappingSource)
    {
        if (ReferenceEquals(typeMapping, RelationalTypeMapping.NullMapping))
        {
            return Field(null, typeof(RelationalTypeMapping), nameof(RelationalTypeMapping.NullMapping));
        }

        // A collection produced by a set operation over collections whose elements are stored differently. It's read with the mapping
        // of the first collection, so quote that, and put back the element mapping which makes querying over the collection throw.
        if (typeMapping.ElementTypeMapping is IncompatibleElementTypeMapping incompatibleMapping)
        {
            return Convert(
                Call(
                    QuoteTypeMapping(
                        (RelationalTypeMapping)typeMapping.WithComposedConverter(
                            converter: null, elementMapping: incompatibleMapping.ReplacedMapping),
                        model,
                        typeMappingSource),
                    RelationalTypeMappingWithComposedConverterMethod,
                    Constant(null, typeof(ValueConverter)),
                    Constant(null, typeof(ValueComparer)),
                    Constant(null, typeof(ValueComparer)),
                    New(
                        IncompatibleElementTypeMappingConstructor,
                        QuoteTypeMapping(incompatibleMapping.ReplacedMapping, model, typeMappingSource),
                        Constant(incompatibleMapping.StoreType),
                        Constant(incompatibleMapping.OtherStoreType)),
                    Constant(null, typeof(JsonValueReaderWriter))),
                typeof(RelationalTypeMapping));
        }

        var defaultMapping = typeMappingSource.FindMapping(typeMapping, model);
        JsonValueReaderWriter? nativeJsonReaderWriter = null;
        if (defaultMapping is not null
            && typeMapping.ElementTypeMapping is null
            && !typeMapping.IsJson
            && !AreJsonReadersEquivalent(defaultMapping.JsonValueReaderWriter, typeMapping.JsonValueReaderWriter))
        {
            var nativeReaderWriter = typeMappingSource.FindMapping(typeMapping.Converter?.ProviderClrType ?? typeMapping.ClrType)
                ?.JsonValueReaderWriter;
            if (nativeReaderWriter is not null
                && AreJsonReadersEquivalent(nativeReaderWriter, typeMapping.JsonValueReaderWriter))
            {
                nativeJsonReaderWriter = nativeReaderWriter;
            }
        }

        if (defaultMapping is null
            || defaultMapping.GetType() != typeMapping.GetType()
            || defaultMapping.Converter?.GetType() != typeMapping.Converter?.GetType()
            || (typeMapping.ElementTypeMapping is null
                && defaultMapping.Converter is { } defaultConverter
                && typeMapping.Converter is { } converter
                && !ReferenceEquals(defaultConverter, converter)
                && (!ExpressionEqualityComparer.Instance.Equals(
                        defaultConverter.ConvertToProviderExpression, converter.ConvertToProviderExpression)
                    || !ExpressionEqualityComparer.Instance.Equals(
                        defaultConverter.ConvertFromProviderExpression, converter.ConvertFromProviderExpression)))
            || (typeMapping.ElementTypeMapping is null
                && nativeJsonReaderWriter is null
                && !AreJsonReadersEquivalent(defaultMapping.JsonValueReaderWriter, typeMapping.JsonValueReaderWriter)))
        {
            throw new NotSupportedException(
                RelationalStrings.NonDefaultTypeMappingInPrecompiledQuery(typeMapping.GetType().ShortDisplayName()));
        }

        var typeMappingExpression = CreateTypeMappingLookup(typeMapping, typeMapping.ClrType);
        if (ReferenceEquals(defaultMapping.ElementTypeMapping, typeMapping.ElementTypeMapping))
        {
            var mappingExpression = ApplyJsonStringFacet(typeMapping, typeMapping.ClrType, typeMappingExpression);
            return nativeJsonReaderWriter is null
                ? mappingExpression
                : Convert(
                    Call(mappingExpression, CoreTypeMappingWithJsonValueReaderWriterMethod, nativeJsonReaderWriter.ConstructorExpression),
                    typeof(RelationalTypeMapping));
        }

        if (typeMapping.ElementTypeMapping is not RelationalTypeMapping elementMapping
            || typeMappingSource.FindMapping(elementMapping, model)?.GetType() != elementMapping.GetType())
        {
            throw new NotSupportedException(
                RelationalStrings.NonDefaultTypeMappingInPrecompiledQuery(
                    (typeMapping.ElementTypeMapping ?? typeMapping).GetType().ShortDisplayName()));
        }

        var arguments = typeMappingExpression.Arguments.ToArray();
        arguments[2] = Convert(QuoteTypeMapping(elementMapping, model, typeMappingSource), typeof(CoreTypeMapping));
        return ApplyJsonStringFacet(
            typeMapping, typeMapping.ClrType, typeMappingExpression.Update(typeMappingExpression.Object, arguments));
    }

    private static bool AreJsonReadersEquivalent(JsonValueReaderWriter? first, JsonValueReaderWriter? second)
    {
#pragma warning disable EF1001 // Internal EF Core API usage.
        first = first is IJsonConvertedValueReaderWriter firstConverted ? firstConverted.InnerReaderWriter : first;
        second = second is IJsonConvertedValueReaderWriter secondConverted ? secondConverted.InnerReaderWriter : second;
#pragma warning restore EF1001
        return ReferenceEquals(first, second)
            || ExpressionEqualityComparer.Instance.Equals(first?.ConstructorExpression, second?.ConstructorExpression);
    }

    /// <summary>
    ///     Quotes a type mapping lookup using the given CLR type, the mapping's relational facets, and the runtime model.
    /// </summary>
    /// <param name="typeMapping">The mapping supplying the relational facets.</param>
    /// <param name="clrType">The CLR type to look up, such as a converted mapping's provider type.</param>
    /// <returns>An expression that looks up the type mapping.</returns>
    public static Expression QuoteTypeMapping(RelationalTypeMapping typeMapping, Type clrType)
        => ApplyJsonStringFacet(typeMapping, clrType, CreateTypeMappingLookup(typeMapping, clrType));

    private static Expression ApplyJsonStringFacet(RelationalTypeMapping typeMapping, Type clrType, Expression mappingExpression)
        => IsJsonStringValue(typeMapping, clrType)
            ? Call(
                mappingExpression,
                RelationalTypeMappingWithTypeMappingInfoMethod,
                MemberInit(
                    New(typeof(RelationalTypeMappingInfo)),
                    Bind(RelationalTypeMappingInfoIsJsonProperty, Constant(true, typeof(bool?)))))
            : mappingExpression;

    private static bool IsJsonStringValue(RelationalTypeMapping typeMapping, Type clrType)
        => typeMapping.IsJson && clrType == typeof(string) && typeMapping is not StructuralJsonTypeMapping;

    private static MethodCallExpression CreateTypeMappingLookup(RelationalTypeMapping typeMapping, Type clrType)
        => Call(
            RelationalTypeMappingSourceParameter,
            RelationalTypeMappingSourceFindMappingMethod,
            Constant(clrType, typeof(Type)),
            Property(RelationalModelParameter, nameof(RelationalModel.Model)),
            Constant(null, typeof(CoreTypeMapping)),
            Constant(typeMapping.StoreType, typeof(string)),
            Constant(false), // TODO: keyOrIndex not accessible
            Constant(typeMapping.IsUnicode, typeof(bool?)),
            Constant(typeMapping.Size, typeof(int?)),
            Constant(null, typeof(bool?)), // TODO: rowversion not accessible
            Constant(typeMapping.IsFixedLength, typeof(bool?)),
            Constant(typeMapping.Precision, typeof(int?)),
            Constant(typeMapping.Scale, typeof(int?)),
            Constant(typeMapping.IsJson && !IsJsonStringValue(typeMapping, clrType), typeof(bool?)));

    /// <summary>
    ///     Quotes an <see cref="ITableBase" />.
    /// </summary>
    public static Expression QuoteTableBase(ITableBase tableBase)
        => tableBase switch
        {
            ITable table
                => Call(
                    RelationalModelParameter,
                    RelationalModelFindTableMethod,
                    Constant(table.Name, typeof(string)),
                    Constant(table.Schema, typeof(string))),

            TableBase table
                => Call(
                    RelationalModelParameter,
                    RelationalModelFindDefaultTableMethod,
                    Constant(table.Name, typeof(string))),

            IView view
                => Call(
                    RelationalModelParameter,
                    RelationalModelFindViewMethod,
                    Constant(view.Name, typeof(string)),
                    Constant(view.Schema, typeof(string))),

            ISqlQuery query
                => Call(
                    RelationalModelParameter,
                    RelationalModelFindQueryMethod,
                    Constant(query.Name, typeof(string))),

            IStoreFunction function
                => Call(
                    RelationalModelParameter,
                    RelationalModelFindFunctionMethod,
                    Constant(function.Name, typeof(string)),
                    Constant(function.Schema, typeof(string)),
                    NewArrayInit(typeof(string), function.Parameters.Select(p => Constant(p.StoreType)))),

            IStoreStoredProcedure => throw new UnreachableException(),

            _ => throw new UnreachableException()
        };

    /// <summary>
    ///     Quotes a set of string tags.
    /// </summary>
    public static Expression QuoteTags(ISet<string> tags)
        => ListInit(
            New(typeof(HashSet<string>)),
            tags.Select(t => ElementInit(
                _hashSetAddMethod ??= typeof(HashSet<string>).GetMethod(nameof(HashSet<string>.Add))!,
                Constant(t))));

    /// <summary>
    ///     Quotes the annotations on a <see cref="TableExpressionBase" />.
    /// </summary>
    public static Expression QuoteAnnotations(IReadOnlyDictionary<string, IAnnotation>? annotations)
        => annotations is null or { Count: 0 }
            ? Constant(null, typeof(IReadOnlyDictionary<string, IAnnotation>))
            : ListInit(
                New(_dictionaryConstructor ??= typeof(IDictionary<string, IAnnotation>).GetConstructor([])!),
                annotations.Select(a => ElementInit(
                    _dictionaryAddMethod ??= typeof(Dictionary<string, IAnnotation>).GetMethod("Add")!,
                    Constant(a.Key),
                    New(
                        _annotationConstructor ??= typeof(Annotation).GetConstructor([typeof(string), typeof(object)])!,
                        Constant(a.Key),
                        Constant(a.Value)))));
}
