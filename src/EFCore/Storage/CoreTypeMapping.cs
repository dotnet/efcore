// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore.ChangeTracking.Internal;
using Microsoft.EntityFrameworkCore.Internal;
using Microsoft.EntityFrameworkCore.Storage.Internal;
using Microsoft.EntityFrameworkCore.Storage.Json;

namespace Microsoft.EntityFrameworkCore.Storage;

/// <summary>
///     <para>
///         Represents the mapping between a .NET type and a database type.
///     </para>
///     <para>
///         This type is typically used by database providers (and other extensions). It is generally
///         not used in application code.
///     </para>
/// </summary>
/// <remarks>
///     See <see href="https://aka.ms/efcore-docs-providers">Implementation of database providers and extensions</see>
///     for more information and examples.
/// </remarks>
public abstract class CoreTypeMapping
{
    /// <summary>
    ///     Parameter object for use in the <see cref="CoreTypeMapping" /> hierarchy.
    /// </summary>
    protected readonly record struct CoreTypeMappingParameters
    {
        /// <summary>
        ///     Creates a new <see cref="CoreTypeMappingParameters" /> parameter object.
        /// </summary>
        /// <param name="clrType">The .NET type used in the EF model.</param>
        /// <param name="converter">Converts types to and from the store whenever this mapping is used.</param>
        /// <param name="comparer">Supports custom value snapshotting and comparisons.</param>
        /// <param name="keyComparer">Supports custom comparisons between keys--e.g. PK to FK comparison.</param>
        /// <param name="providerValueComparer">Supports custom comparisons between converted provider values.</param>
        /// <param name="valueGeneratorFactory">An optional factory for creating a specific <see cref="ValueGenerator" />.</param>
        /// <param name="elementMapping">
        ///     If this type mapping represents a primitive collection, this holds the element's type mapping.
        /// </param>
        /// <param name="jsonValueReaderWriter">Handles reading and writing JSON values for instances of the mapped type.</param>
        public CoreTypeMappingParameters(
            [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicMethods)] Type clrType,
            ValueConverter? converter = null,
            ValueComparer? comparer = null,
            ValueComparer? keyComparer = null,
            ValueComparer? providerValueComparer = null,
            Func<IProperty, ITypeBase, ValueGenerator>? valueGeneratorFactory = null,
            CoreTypeMapping? elementMapping = null,
            JsonValueReaderWriter? jsonValueReaderWriter = null)
        {
            ClrType = clrType;
            Converter = converter;
            Comparer = comparer;
            KeyComparer = keyComparer;
            ProviderValueComparer = providerValueComparer;
            ValueGeneratorFactory = valueGeneratorFactory;
            ElementTypeMapping = elementMapping;
            JsonValueReaderWriter = jsonValueReaderWriter;
        }

        /// <summary>
        ///     The mapping CLR type.
        /// </summary>
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicMethods)]
        public Type ClrType { get; init; }

        /// <summary>
        ///     The mapping converter.
        /// </summary>
        public ValueConverter? Converter { get; init; }

        /// <summary>
        ///     The mapping comparer.
        /// </summary>
        public ValueComparer? Comparer { get; init; }

        /// <summary>
        ///     The mapping key comparer.
        /// </summary>
        public ValueComparer? KeyComparer { get; init; }

        /// <summary>
        ///     The provider comparer.
        /// </summary>
        public ValueComparer? ProviderValueComparer { get; init; }

        /// <summary>
        ///     An optional factory for creating a specific <see cref="ValueGenerator" /> to use with
        ///     this mapping.
        /// </summary>
        public Func<IProperty, ITypeBase, ValueGenerator>? ValueGeneratorFactory { get; }

        /// <summary>
        ///     If this type mapping represents a primitive collection, this holds the element's type mapping.
        /// </summary>
        public CoreTypeMapping? ElementTypeMapping { get; init; }

        /// <summary>
        ///     Handles reading and writing JSON values for instances of the mapped type.
        /// </summary>
        public JsonValueReaderWriter? JsonValueReaderWriter { get; init; }

        /// <summary>
        ///     Creates a new <see cref="CoreTypeMappingParameters" /> parameter object with the given
        ///     converter composed with any existing converter and set on the new parameter object.
        /// </summary>
        /// <param name="converter">The converter.</param>
        /// <param name="comparer">The comparer.</param>
        /// <param name="keyComparer">The key comparer.</param>
        /// <param name="elementMapping">The element mapping, or <see langword="null" /> for non-collection mappings.</param>
        /// <param name="jsonValueReaderWriter">The JSON reader/writer, or <see langword="null" /> to leave unchanged.</param>
        /// <returns>The new parameter object.</returns>
        public CoreTypeMappingParameters WithComposedConverter(
            ValueConverter? converter,
            ValueComparer? comparer,
            ValueComparer? keyComparer,
            CoreTypeMapping? elementMapping,
            JsonValueReaderWriter? jsonValueReaderWriter)
        {
            // The existing comparers are for values of the current model type, so they can't be used when the new converter's model
            // type isn't one. Their own type isn't enough to tell, since the comparer for a collection of references compares objects.
            var keepComparers = converter == null
                || (Converter?.ModelClrType ?? ClrType).IsAssignableFrom(converter.ModelClrType);

            // The comparer of a collection also snapshots into a specific collection type, e.g. an array for a collection converted
            // to an array, so it can't be used either if the new model type can't hold that collection. Each comparer is checked
            // on its own, since the comparer and the key comparer needn't snapshot into the same type.
            bool CanKeep(ValueComparer? existingComparer)
                => keepComparers
                    && (converter == null
                        || existingComparer is not IListComparer listComparer
                        || converter.ModelClrType.IsAssignableFrom(listComparer.SnapshotType));

            return new CoreTypeMappingParameters(
                ClrType,
                converter?.ComposeWith(Converter) ?? Converter,
                comparer ?? (CanKeep(Comparer) ? Comparer : null),
                keyComparer ?? (CanKeep(KeyComparer) ? KeyComparer : null),
                ProviderValueComparer,
                ValueGeneratorFactory,
                elementMapping ?? ElementTypeMapping,
                jsonValueReaderWriter ?? CreateReaderWriter(converter, JsonValueReaderWriter));

            static JsonValueReaderWriter? CreateReaderWriter(ValueConverter? converter, JsonValueReaderWriter? readerWriter)
            {
                if (converter == null || readerWriter == null)
                {
                    return readerWriter;
                }

                // The existing reader/writer handles the current model type, so only the new converter is applied on top of it.
                // The mapping's composed converter can't be used here since the reader/writer doesn't always handle its provider type.
                // For example, a collection's reader/writer handles the collection, not the JSON string stored for it, and a
                // HierarchyId's reader/writer handles the HierarchyId, not the SqlHierarchyId its converter produces.
                if (readerWriter is IJsonConvertedValueReaderWriter convertedValueReaderWriter)
                {
                    converter = converter.ComposeWith(convertedValueReaderWriter.Converter);
                    readerWriter = convertedValueReaderWriter.InnerReaderWriter;
                }

                return CreateJsonValueReaderWriter(converter, readerWriter);
            }
        }
    }

    private ValueComparer? _comparer;
    private ValueComparer? _keyComparer;
    private ValueComparer? _providerValueComparer;

    /// <summary>
    ///     Initializes a new instance of the <see cref="CoreTypeMapping" /> class.
    /// </summary>
    /// <param name="parameters">The parameters for this mapping.</param>
    protected CoreTypeMapping(CoreTypeMappingParameters parameters)
    {
        Parameters = parameters;

        var converter = parameters.Converter;

        var clrType = converter?.ModelClrType ?? parameters.ClrType;
        ClrType = clrType;

        Check.DebugAssert(
            parameters.Comparer == null
            || converter != null
            || parameters.Comparer.Type.IsAssignableFrom(clrType),
            $"Expected {clrType}, got {parameters.Comparer?.Type}");
        if (parameters.Comparer?.Type.IsAssignableFrom(clrType) == true)
        {
            _comparer = parameters.Comparer;
        }

        Check.DebugAssert(
            parameters.KeyComparer == null
            || converter != null
            || parameters.KeyComparer.Type.IsAssignableFrom(parameters.ClrType),
            $"Expected {parameters.ClrType}, got {parameters.KeyComparer?.Type}");
        if (parameters.KeyComparer?.Type.IsAssignableFrom(clrType) == true)
        {
            _keyComparer = parameters.KeyComparer;
        }

        Check.DebugAssert(
            parameters.ProviderValueComparer == null
            || parameters.ProviderValueComparer.Type.IsAssignableFrom(converter?.ProviderClrType ?? clrType),
            $"Expected {converter?.ProviderClrType ?? clrType}, got {parameters.ProviderValueComparer?.Type}");
        if (parameters.ProviderValueComparer?.Type.IsAssignableFrom(converter?.ProviderClrType ?? clrType) == true)
        {
            _providerValueComparer = parameters.ProviderValueComparer;
        }
    }

    /// <summary>
    ///     Returns the parameters used to create this type mapping.
    /// </summary>
    protected virtual CoreTypeMappingParameters Parameters { get; }

    /// <summary>
    ///     Gets the .NET type used in the EF model.
    /// </summary>
    [DynamicallyAccessedMembers(
        DynamicallyAccessedMemberTypes.PublicMethods
        | DynamicallyAccessedMemberTypes.NonPublicMethods
        | DynamicallyAccessedMemberTypes.PublicProperties)]
    public virtual Type ClrType { get; }

    /// <summary>
    ///     Converts types to and from the store whenever this mapping is used.
    ///     May be null if no conversion is needed.
    /// </summary>
    public virtual ValueConverter? Converter
        => Parameters.Converter;

    /// <summary>
    ///     How the values this mapping stores relate to the model values for equality and ordering, which query translation uses
    ///     to compare and order by the model values. <see langword="null" /> if nothing is known, in which case queries compare
    ///     and order by the provider values.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         By default this is what the <see cref="Converter" /> says, and nothing for a converter that converts nulls: what
    ///         a converter says is about values, and such a converter also decides what <see langword="null" /> is in the
    ///         database.
    ///     </para>
    ///     <para>
    ///         See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information
    ///         and examples.
    ///     </para>
    /// </remarks>
    public virtual ProviderValueSemantics? ProviderValueSemantics
        => Converter is { ConvertsNulls: false } converter ? converter.ProviderValueSemantics : null;

    /// <summary>
    ///     A <see cref="ValueComparer" /> adds custom value snapshotting and comparison for
    ///     CLR types that cannot be compared with <see cref="object.Equals(object, object)" />
    ///     and/or need a deep copy when taking a snapshot.
    /// </summary>
    public virtual ValueComparer Comparer
        => NonCapturingLazyInitializer.EnsureInitialized(
            ref _comparer,
            this,
            static c => c.CreateDefaultComparer(favorStructuralComparisons: false));

    /// <summary>
    ///     A <see cref="ValueComparer" /> adds custom value comparison for use when
    ///     comparing key values to each other. For example, when comparing a PK to and FK.
    /// </summary>
    public virtual ValueComparer KeyComparer
        => NonCapturingLazyInitializer.EnsureInitialized(
            ref _keyComparer,
            this,
            static c => c.CreateDefaultComparer(favorStructuralComparisons: true));

    /// <summary>
    ///     A <see cref="ValueComparer" /> for the provider CLR type values.
    /// </summary>
    public virtual ValueComparer ProviderValueComparer
        => NonCapturingLazyInitializer.EnsureInitialized(
            ref _providerValueComparer,
            this,
            static c => (c.Converter?.ProviderClrType ?? c.ClrType) == c.ClrType
                ? c.KeyComparer
                : c.CreateDefaultProviderComparer(c.Converter!.ProviderClrType));

    /// <summary>
    ///     Creates the default <see cref="ValueComparer" /> for the model CLR type of this mapping.
    /// </summary>
    /// <remarks>
    ///     The default implementation creates the comparer reflectively, which is not compatible with NativeAOT.
    ///     Generic type mappings (e.g. <see cref="CoreTypeMapping{T}" />) override this to create the comparer
    ///     without reflection.
    /// </remarks>
    /// <param name="favorStructuralComparisons">
    ///     If <see langword="true" />, then EF will use <see cref="System.Collections.IStructuralEquatable" /> if the type implements it.
    /// </param>
    /// <returns>The newly created <see cref="ValueComparer" />.</returns>
    [UnconditionalSuppressMessage(
        "AOT", "IL3050:Calling members annotated with 'RequiresDynamicCodeAttribute' may break functionality when AOT compiling.",
        Justification = "The base implementation is the reflective fallback for non-generic type mappings. Generic type mappings "
            + "and compiled models avoid this path by creating the default comparer without reflection.")]
    protected virtual ValueComparer CreateDefaultComparer(bool favorStructuralComparisons)
        => ValueComparer.CreateDefault(ClrType, favorStructuralComparisons);

    [UnconditionalSuppressMessage(
        "AOT", "IL3050:Calling members annotated with 'RequiresDynamicCodeAttribute' may break functionality when AOT compiling.",
        Justification = "The provider CLR type is not statically known, so the default provider value comparer is created "
            + "reflectively. This path is not reached by compiled models, which bake in the comparer.")]
    private ValueComparer CreateDefaultProviderComparer(
        [DynamicallyAccessedMembers(
            DynamicallyAccessedMemberTypes.PublicMethods
            | DynamicallyAccessedMemberTypes.PublicProperties)]
        Type providerClrType)
        => ValueComparer.CreateDefault(providerClrType, favorStructuralComparisons: true);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    /// <remarks>
    ///     Whether this mapping was created without an explicitly-specified value comparer or key comparer, meaning both are the
    ///     defaults for its CLR type. Used by compiled-model generation to omit redundant comparer code. The provider value comparer
    ///     is handled separately because its default is not NativeAOT-compatible when a converter is present.
    /// </remarks>
    [EntityFrameworkInternal]
    public virtual bool HasDefaultComparers
        => Parameters.Comparer is null
            && Parameters.KeyComparer is null;

    /// <summary>
    ///     Creates a copy of this mapping.
    /// </summary>
    /// <param name="parameters">The parameters for this mapping.</param>
    /// <returns>The newly created mapping.</returns>
    protected abstract CoreTypeMapping Clone(CoreTypeMappingParameters parameters);

    /// <summary>
    ///     Returns a new copy of this type mapping with the given <see cref="ValueConverter" />
    ///     added.
    /// </summary>
    /// <param name="converter">The converter to use.</param>
    /// <param name="comparer">The comparer to use, or <see langword="null" /> for to keep the default.</param>
    /// <param name="keyComparer">The comparer to use when the value is a key, or <see langword="null" /> for to keep the default.</param>
    /// <param name="elementMapping">The element mapping, or <see langword="null" /> for non-collection mappings.</param>
    /// <param name="jsonValueReaderWriter">The JSON reader/writer, or <see langword="null" /> to leave unchanged.</param>
    /// <returns>A new type mapping</returns>
    public abstract CoreTypeMapping WithComposedConverter(
        ValueConverter? converter,
        ValueComparer? comparer = null,
        ValueComparer? keyComparer = null,
        CoreTypeMapping? elementMapping = null,
        JsonValueReaderWriter? jsonValueReaderWriter = null);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public virtual CoreTypeMapping WithJsonValueReaderWriter(JsonValueReaderWriter jsonValueReaderWriter)
    {
        if (ReferenceEquals(JsonValueReaderWriter, jsonValueReaderWriter)
            && jsonValueReaderWriter.ValueType.IsAssignableFrom(ClrType))
        {
            return this;
        }

        return Clone(
            Parameters with
            {
                JsonValueReaderWriter = Converter is { } converter
                    ? CreateJsonValueReaderWriter(converter, jsonValueReaderWriter)
                    : jsonValueReaderWriter
            });
    }

    private static JsonValueReaderWriter CreateJsonValueReaderWriter(ValueConverter converter, JsonValueReaderWriter readerWriter)
    {
        if (!RuntimeFeature.IsDynamicCodeSupported)
        {
            throw new InvalidOperationException(CoreStrings.NativeAotNoCompiledModel);
        }

        return (JsonValueReaderWriter)Activator.CreateInstance(
            typeof(JsonConvertedValueReaderWriter<,>).MakeGenericType(converter.ModelClrType, readerWriter.ValueType),
            readerWriter, converter)!;
    }

    /// <summary>
    ///     Clones the type mapping to update any parameter if needed.
    /// </summary>
    /// <param name="mappingInfo">The mapping info containing the facets to use.</param>
    /// <param name="converter">The value converter, or <see langword="null" /> to leave unchanged.</param>
    /// <param name="comparer">The value comparer, or <see langword="null" /> to leave unchanged.</param>
    /// <param name="keyComparer">
    ///     The key value comparer, or <see langword="null" /> to use <paramref name="comparer" /> when supplied, otherwise leave
    ///     unchanged.
    /// </param>
    /// <param name="providerValueComparer">The provider value comparer, or <see langword="null" /> to leave unchanged.</param>
    /// <param name="elementMapping">The element mapping, or <see langword="null" /> to leave unchanged.</param>
    /// <param name="jsonValueReaderWriter">The JSON reader/writer, or <see langword="null" /> to leave unchanged.</param>
    /// <returns>The cloned mapping, or the original mapping if no clone was needed.</returns>
    public virtual CoreTypeMapping Clone(
        in TypeMappingInfo? mappingInfo = null,
        ValueConverter? converter = null,
        ValueComparer? comparer = null,
        ValueComparer? keyComparer = null,
        ValueComparer? providerValueComparer = null,
        CoreTypeMapping? elementMapping = null,
        JsonValueReaderWriter? jsonValueReaderWriter = null)
        => Clone(
            new CoreTypeMappingParameters(
                Parameters.ClrType,
                converter ?? Parameters.Converter,
                comparer ?? Parameters.Comparer,
                keyComparer ?? comparer ?? Parameters.KeyComparer,
                providerValueComparer ?? Parameters.ProviderValueComparer,
                Parameters.ValueGeneratorFactory,
                elementMapping ?? Parameters.ElementTypeMapping,
                jsonValueReaderWriter ?? Parameters.JsonValueReaderWriter));

    /// <summary>
    ///     Creates an expression tree that can be used to generate code for the literal value.
    ///     Currently, only very basic expressions such as constructor calls and factory methods taking
    ///     simple constants are supported.
    /// </summary>
    /// <param name="value">The value for which a literal is needed.</param>
    /// <returns>An expression tree that can be used to generate code for the literal value.</returns>
    public virtual Expression GenerateCodeLiteral(object value)
        => throw new NotSupportedException(CoreStrings.LiteralGenerationNotSupported(ClrType.ShortDisplayName()));

    /// <summary>
    ///     If this type mapping represents a primitive collection, this holds the element's type mapping.
    /// </summary>
    public virtual CoreTypeMapping? ElementTypeMapping
        => Parameters.ElementTypeMapping;

    /// <summary>
    ///     Handles reading and writing JSON values for instances of the mapped type.
    /// </summary>
    public virtual JsonValueReaderWriter? JsonValueReaderWriter
        => Parameters.JsonValueReaderWriter;
}
