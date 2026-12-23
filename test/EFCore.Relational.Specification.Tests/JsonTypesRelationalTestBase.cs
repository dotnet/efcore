// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using Microsoft.EntityFrameworkCore.Metadata.Internal;

namespace Microsoft.EntityFrameworkCore;

public abstract class JsonTypesRelationalTestBase(NonSharedFixture fixture) : JsonTypesTestBase(fixture)
{
    public override Task Can_read_write_array_of_array_of_array_of_int_JSON_values()
        => NoNestedCollections(
            "int[][][]", nameof(Int32ArrayArrayArrayType),
            base.Can_read_write_array_of_array_of_array_of_int_JSON_values);

    public override Task Can_read_write_array_of_list_of_array_of_IPAddress_JSON_values()
        => NoNestedCollections(
            "List<IPAddress[]>[]", nameof(IpAddressArrayListArrayType),
            base.Can_read_write_array_of_list_of_array_of_IPAddress_JSON_values);

    public override Task Can_read_write_array_of_list_of_array_of_string_JSON_values()
        => NoNestedCollections(
            "List<string[]>[]", nameof(StringArrayListArrayType),
            base.Can_read_write_array_of_list_of_array_of_string_JSON_values);

    public override Task Can_read_write_array_of_list_of_binary_JSON_values(string expected)
        => NoNestedCollections(
            "List<byte[]>[]", nameof(BinaryListArrayType),
            () => base.Can_read_write_array_of_list_of_binary_JSON_values(expected));

    public override Task Can_read_write_array_of_list_of_GUID_JSON_values(string expected)
        => NoNestedCollections(
            "ICollection<Guid>[]", nameof(GuidListArrayType),
            () => base.Can_read_write_array_of_list_of_GUID_JSON_values(expected));

    public override Task Can_read_write_array_of_list_of_int_JSON_values()
        => NoNestedCollections(
            "IList<int>[]", nameof(Int32ListArrayType),
            base.Can_read_write_array_of_list_of_int_JSON_values);

    public override Task Can_read_write_array_of_list_of_IPAddress_JSON_values()
        => NoNestedCollections(
            "Collection<IPAddress>[]", nameof(IpAddressListArrayType),
            base.Can_read_write_array_of_list_of_IPAddress_JSON_values);

    public override Task Can_read_write_array_of_list_of_string_JSON_values()
        => NoNestedCollections(
            "List<string>[]", nameof(StringListArrayType),
            base.Can_read_write_array_of_list_of_string_JSON_values);

    public override Task Can_read_write_array_of_list_of_ulong_JSON_values()
        => NoNestedCollections(
            "List<ulong>[]", nameof(ULongListArrayType),
            base.Can_read_write_array_of_list_of_ulong_JSON_values);

    public override Task Can_read_write_list_of_array_of_int_JSON_values()
        => NoNestedCollections(
            "List<int[]>", nameof(Int32ArrayListType),
            base.Can_read_write_list_of_array_of_int_JSON_values);

    public override Task Can_read_write_list_of_array_of_IPAddress_JSON_values()
        => NoNestedCollections(
            "ObservableCollection<IPAddress[]>", nameof(IpAddressArrayListType),
            base.Can_read_write_list_of_array_of_IPAddress_JSON_values);

    public override Task Can_read_write_list_of_array_of_list_of_IPAddress_JSON_values()
        => NoNestedCollections(
            "List<List<IPAddress>[]>", nameof(IpAddressListArrayListType),
            base.Can_read_write_list_of_array_of_list_of_IPAddress_JSON_values);

    public override Task Can_read_write_list_of_array_of_list_of_string_JSON_values()
        => NoNestedCollections(
            "List<List<string>[]>", nameof(StringListArrayListType),
            base.Can_read_write_list_of_array_of_list_of_string_JSON_values);

    public override Task Can_read_write_list_of_array_of_list_of_ulong_JSON_values()
        => NoNestedCollections(
            "List<List<ulong[]>>", nameof(ULongListArrayListType),
            base.Can_read_write_list_of_array_of_list_of_ulong_JSON_values);

    public override Task Can_read_write_list_of_array_of_nullable_int_JSON_values()
        => NoNestedCollections(
            "List<int?[]>", nameof(NullableInt32ArrayListType),
            base.Can_read_write_list_of_array_of_nullable_int_JSON_values);

    public override Task Can_read_write_list_of_array_of_nullable_ulong_JSON_values()
        => NoNestedCollections(
            "List<ulong?[]>", nameof(NullableULongArrayListType),
            base.Can_read_write_list_of_array_of_nullable_ulong_JSON_values);

    public override Task Can_read_write_list_of_array_of_string_JSON_values()
        => NoNestedCollections(
            "List<string[]>", nameof(StringArrayListType),
            base.Can_read_write_list_of_array_of_string_JSON_values);

    public override Task Can_read_write_list_of_array_of_ulong_JSON_values()
        => NoNestedCollections(
            "List<ulong[]>", nameof(ULongArrayListType),
            base.Can_read_write_list_of_array_of_ulong_JSON_values);

    public override Task Can_read_write_list_of_list_of_list_of_int_JSON_values()
        => NoNestedCollections(
            "List<List<List<int>>>", nameof(Int32ListListListType),
            base.Can_read_write_list_of_list_of_list_of_int_JSON_values);

    public override Task Can_read_write_list_of_array_of_binary_JSON_values(string expected)
        => NoNestedCollections(
            "IEnumerable<byte[][]>", nameof(BinaryArrayListType),
            () => base.Can_read_write_list_of_array_of_binary_JSON_values(expected));

    public override Task Can_read_write_list_of_array_of_GUID_JSON_values(string expected)
        => NoNestedCollections(
            "List<Guid[]>", nameof(GuidArrayListType),
            () => base.Can_read_write_list_of_array_of_GUID_JSON_values(expected));

    public override Task Can_read_write_list_of_array_of_list_of_array_of_binary_JSON_values(string expected)
        => NoNestedCollections(
            "List<List<byte[][]>[]>", nameof(BinaryListArrayArrayListType),
            () => base.Can_read_write_list_of_array_of_list_of_array_of_binary_JSON_values(expected));

    public override Task Can_read_write_list_of_array_of_nullable_GUID_JSON_values(string expected)
        => NoNestedCollections(
            "List<Guid?[]>", nameof(NullableGuidArrayListType),
            () => base.Can_read_write_list_of_array_of_nullable_GUID_JSON_values(expected));

    [Fact]
    public virtual void Cannot_convert_to_collection_that_cannot_be_read_from_JSON()
    {
        var contextFactory = CreateContextFactory<DbContext>(
            b => b.Entity<Enum32CollectionType>().HasNoKey().Property(e => e.Enum32).HasConversion(
                new ValueConverter<List<Enum32>, HashSet<int>>(
                    v => v.Select(e => (int)e).ToHashSet(),
                    v => v.Select(e => (Enum32)e).ToList())));

        Assert.Equal(
            CoreStrings.ConvertersCannotBeComposedForJsonCollection(
                "List<Enum32>", "HashSet<int>", "IEnumerable<int>", "string", "List<int>"),
            Assert.Throws<ArgumentException>(() => contextFactory.CreateDbContext().Model).Message);
    }

    // A converter to a primitive collection is composed with the converter that stores the collection as JSON. The comparer of that
    // collection snapshots into the collection type that the JSON is read into, so it's only kept if the property can hold it.
    [Theory, MemberData(nameof(CollectionConvertedToPrimitiveCollectionData))]
    public virtual void Comparer_of_collection_converted_to_primitive_collection_snapshots_the_property_type(
        ValueConverter converter,
        object value,
        bool keepsCollectionComparer)
    {
        var contextFactory = CreateContextFactory<DbContext>(
            b => b.Entity("Owner").HasNoKey().Property(converter.ModelClrType, "Numbers").HasConversion(converter),
            o => o.ConfigureWarnings(w => w.Ignore(CoreEventId.CollectionWithoutComparer)));
        var comparer = contextFactory.CreateDbContext().Model.FindEntityType("Owner")!.FindProperty("Numbers")!.GetValueComparer();

        var snapshot = comparer.Snapshot(value);

        Assert.IsAssignableFrom(converter.ModelClrType, snapshot);
        Assert.Equal((IEnumerable)value, (IEnumerable)snapshot!);
        Assert.Equal(keepsCollectionComparer, !ReferenceEquals(value, snapshot));
    }

    public static TheoryData<ValueConverter, object, bool> CollectionConvertedToPrimitiveCollectionData
        => new()
        {
            { new ValueConverter<List<int>, int[]>(v => v.ToArray(), v => v.ToList()), new List<int> { 1, 2 }, false },
            { new ValueConverter<int[], List<int>>(v => v.ToList(), v => v.ToArray()), new[] { 1, 2 }, false },
            { new ValueConverter<int[], IEnumerable<int>>(v => v, v => v.ToArray()), new[] { 1, 2 }, false },
            { new ValueConverter<List<int?>, int?[]>(v => v.ToArray(), v => v.ToList()), new List<int?> { 1, null }, false },
            { new ValueConverter<List<string>, string[]>(v => v.ToArray(), v => v.ToList()), new List<string> { "a", "b" }, false },
            { new ValueConverter<IList<int>, int[]>(v => v.ToArray(), v => v), new List<int> { 1, 2 }, true },
            { new ValueConverter<List<int>, IList<int>>(v => v, v => v.ToList()), new List<int> { 1, 2 }, true },
            { new ValueConverter<List<int>, IEnumerable<int>>(v => v, v => v.ToList()), new List<int> { 1, 2 }, true },
            { new ValueConverter<List<string>, IEnumerable<string>>(v => v, v => v.ToList()), new List<string> { "a", "b" }, true }
        };

    private async Task NoNestedCollections(string propertyType, string entityType, Func<Task> testCode)
        => Assert.Equal(
            RelationalStrings.NestedCollectionsNotSupported(propertyType, entityType, "Prop"),
            (await Assert.ThrowsAsync<InvalidOperationException>(testCode)).Message);

    [Theory, InlineData(null)]
    public virtual Task Can_read_write_collection_of_fixed_length_string_JSON_values(object? storeType)
        => Can_read_and_write_JSON_collection_value<StringCollectionType, List<string>>(
            b => b.ElementType().IsFixedLength().HasMaxLength(32),
            nameof(StringCollectionType.String),
            [
                "MinValue",
                "Value",
                "MaxValue"
            ],
            """{"Prop":["MinValue","Value","MaxValue"]}""",
            facets: new Dictionary<string, object?>
            {
                { RelationalAnnotationNames.IsFixedLength, true },
                { RelationalAnnotationNames.StoreType, storeType },
                { CoreAnnotationNames.MaxLength, 32 }
            });

    [Theory, InlineData(null)]
    public virtual Task Can_read_write_collection_of_ASCII_string_JSON_values(object? storeType)
        => Can_read_and_write_JSON_collection_value<StringCollectionType, List<string>>(
            b => b.ElementType().IsUnicode(false),
            nameof(StringCollectionType.String),
            [
                "MinValue",
                "Value",
                "MaxValue"
            ],
            """{"Prop":["MinValue","Value","MaxValue"]}""",
            facets: new Dictionary<string, object?>
            {
                { RelationalAnnotationNames.StoreType, storeType }, { CoreAnnotationNames.Unicode, false }
            });

    protected override void AssertElementFacets(IElementType element, Dictionary<string, object?>? facets)
    {
        base.AssertElementFacets(element, facets);

        Assert.Same(element.FindTypeMapping(), element.FindRelationalTypeMapping());
        Assert.Equal(FacetValue(RelationalAnnotationNames.IsFixedLength), element.IsFixedLength());

        var expectedStoreType = FacetValue(RelationalAnnotationNames.StoreType)
            ?? element.FindRelationalTypeMapping()!.StoreType;

        Assert.Equal(expectedStoreType, element.GetStoreType());

        object? FacetValue(string facetName)
            => facets?.TryGetValue(facetName, out var facet) == true ? facet : null;
    }
}
