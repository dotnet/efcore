// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Text.Json;

namespace Microsoft.EntityFrameworkCore.Storage.Json;

public class JsonCollectionReaderWriterTest
{
    public static TheoryData<JsonValueReaderWriter, string> CollectionReaderWriters
        => new()
        {
            { new JsonCollectionOfStructsReaderWriter<List<int>, int>(JsonInt32ReaderWriter.Instance), "int" },
            { new JsonCollectionOfNullableStructsReaderWriter<List<int?>, int>(JsonInt32ReaderWriter.Instance), "int" },
            { new JsonCollectionOfReferencesReaderWriter<List<string>, string>(JsonStringReaderWriter.Instance), "string" }
        };

    [Theory, MemberData(nameof(CollectionReaderWriters))]
    public void Reading_non_array_throws(JsonValueReaderWriter readerWriter, string elementType)
        => Assert.Equal(
            CoreStrings.JsonCollectionExpectedArray(elementType, nameof(JsonTokenType.StartObject)),
            Assert.Throws<InvalidOperationException>(() => readerWriter.FromJsonString("{}")).Message);

    [Fact]
    public void Reading_object_element_in_collection_of_structs_throws()
        => Assert.Equal(
            CoreStrings.JsonCollectionInvalidElement("int", nameof(JsonTokenType.StartObject)),
            Assert.Throws<InvalidOperationException>(
                () => new JsonCollectionOfStructsReaderWriter<List<int>, int>(JsonInt32ReaderWriter.Instance)
                    .FromJsonString("[1,{}]")).Message);

    [Fact]
    public void Reading_array_element_in_collection_of_nullable_structs_throws()
        => Assert.Equal(
            CoreStrings.JsonCollectionInvalidElement("int", nameof(JsonTokenType.StartArray)),
            Assert.Throws<InvalidOperationException>(
                () => new JsonCollectionOfNullableStructsReaderWriter<List<int?>, int>(JsonInt32ReaderWriter.Instance)
                    .FromJsonString("[null,[1]]")).Message);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Collection_uses_context_aware_typed_methods(bool useContext)
    {
        using var context = useContext ? InMemoryTestHelpers.Instance.CreateContext() : null;
        var elementReaderWriter = new ContextAwareIntReaderWriter();
        var readerWriter = new JsonCollectionOfStructsReaderWriter<List<int>, int>(elementReaderWriter);

        Assert.Equal("[123]", readerWriter.ToJsonString(new[] { 123 }, context));
        Assert.Same(context, elementReaderWriter.LastContext);
        Assert.Equal([123], (IEnumerable<int>)readerWriter.FromJsonString("[123]", context));
        Assert.Same(context, elementReaderWriter.LastContext);
        Assert.Equal(1, elementReaderWriter.ReadCount);
        Assert.Equal(1, elementReaderWriter.WriteCount);
    }

    [Fact]
    public void Reading_nullable_structs_does_not_allocate_per_element()
    {
        var readerWriter = new JsonCollectionOfNullableStructsReaderWriter<List<int?>, int>(JsonInt32ReaderWriter.Instance);
        var data = new JsonReaderData("[1,2,null,3,4,5,6,7,8,9,10]"u8.ToArray(), default);
        var values = new List<int?>(11);
        Read();

        var allocated = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++)
        {
            Read();
        }

        allocated = GC.GetAllocatedBytesForCurrentThread() - allocated;
        Assert.True(allocated < 1024, $"Allocated {allocated} bytes while reusing the collection.");
        Assert.Equal([1, 2, null, 3, 4, 5, 6, 7, 8, 9, 10], values);

        void Read()
        {
            var manager = new Utf8JsonReaderManager(data, null);
            readerWriter.FromJsonTyped(ref manager, context: null, existingObject: values);
        }
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Nullable_collection_uses_context_aware_typed_methods(bool castReader)
    {
        using var context = InMemoryTestHelpers.Instance.CreateContext();
        var elementReaderWriter = new ContextAwareIntReaderWriter();
        var readerWriter = new JsonCollectionOfNullableStructsReaderWriter<List<int?>, int>(
            castReader ? new JsonCastValueReaderWriter<int>(elementReaderWriter) : elementReaderWriter);

        Assert.Equal("[123,null]", readerWriter.ToJsonString(new int?[] { 123, null }, context));
        Assert.Same(context, elementReaderWriter.LastContext);
        Assert.Equal([123, null], (IEnumerable<int?>)readerWriter.FromJsonString("[123,null]", context));
        Assert.Same(context, elementReaderWriter.LastContext);
        Assert.Equal(1, elementReaderWriter.ReadCount);
        Assert.Equal(1, elementReaderWriter.WriteCount);
    }

    [Fact]
    public void Legacy_typed_methods_forward_to_context_aware_implementations()
    {
        var readerWriter = new ContextAwareIntReaderWriter();
        var manager = new Utf8JsonReaderManager(new JsonReaderData("123"u8.ToArray(), default), null);
        manager.MoveNext();

#pragma warning disable CS0618 // Verify compatibility with callers of the original API.
        Assert.Equal(123, readerWriter.FromJsonTyped(ref manager, (object?)null));
        using var stream = new MemoryStream();
        using var writer = new Utf8JsonWriter(stream);
        readerWriter.ToJsonTyped(writer, 123);
#pragma warning restore CS0618
        writer.Flush();

        Assert.Equal("123", System.Text.Encoding.UTF8.GetString(stream.ToArray()));
        Assert.Equal(1, readerWriter.ReadCount);
        Assert.Equal(1, readerWriter.WriteCount);
        Assert.Null(readerWriter.LastContext);
    }

    private sealed class ContextAwareIntReaderWriter : JsonValueReaderWriter<int>
    {
        public DbContext? LastContext { get; private set; }
        public int ReadCount { get; private set; }
        public int WriteCount { get; private set; }

        public override int FromJsonTyped(ref Utf8JsonReaderManager manager, DbContext? context = null, object? existingObject = null)
        {
            LastContext = context;
            ReadCount++;
            return manager.CurrentReader.GetInt32();
        }

        public override void ToJsonTyped(Utf8JsonWriter writer, int value, DbContext? context = null)
        {
            LastContext = context;
            WriteCount++;
            writer.WriteNumberValue(value);
        }

        public override Expression ConstructorExpression
            => Expression.Constant(this);
    }

}
