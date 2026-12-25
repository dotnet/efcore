// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.SqlServer.Storage.Internal;
using Microsoft.EntityFrameworkCore.SqlServer.Storage.Json;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Storage.Json;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Microsoft.SqlServer.Types;
using Xunit;

namespace Microsoft.EntityFrameworkCore.SqlServer;

public class TypeMappingTests
{
    [Fact]
    public void Maps_int_column()
    {
        var mapping = CreateMapper().FindMapping(
            new RelationalTypeMappingInfo(
                storeTypeName: "int",
                storeTypeNameBase: "int",
                unicode: null,
                size: null,
                precision: null,
                scale: null));

        Assert.Null(mapping);
    }

    [Fact]
    public void Maps_hierarchyid_column()
    {
        var mapping = Assert.IsAssignableFrom<RelationalTypeMapping>(
            CreateMapper().FindMapping(
                new RelationalTypeMappingInfo(
                    storeTypeName: "hierarchyid",
                    storeTypeNameBase: "hierarchyid",
                    unicode: null,
                    size: null,
                    precision: null,
                    scale: null)));

        AssertMapping<HierarchyId>(mapping);

        Assert.Same(SqlServerJsonHierarchyIdReaderWriter.Instance, mapping.JsonValueReaderWriter);
    }

    [Fact]
    public void Convert_HierarchyId_to_and_from_JSON()
        => Convert_to_and_from_JSON(
            SqlServerJsonHierarchyIdReaderWriter.Instance,
            HierarchyId.GetRoot(), new HierarchyId("/1/"), new HierarchyId("/1/3/"),
            """{"Prop1":"/","Prop2":"/1/","Prop3":"/1/3/"}""");

    [Fact]
    public void Convert_SqlHierarchyId_to_and_from_JSON()
        => Convert_to_and_from_JSON(
            SqlServerJsonSqlHierarchyIdReaderWriter.Instance,
            SqlHierarchyId.GetRoot(), SqlHierarchyId.Parse("/1/"), SqlHierarchyId.Parse("/1/3/"),
            """{"Prop1":"/","Prop2":"/1/","Prop3":"/1/3/"}""");

    [Fact]
    public void Convert_property_converted_to_HierarchyId_to_and_from_JSON()
    {
        // The mapping's own converter produces SqlHierarchyId, but its JSON reader/writer handles HierarchyId, so only the
        // property's converter can be applied on top of the reader/writer.
        var mapping = SqlServerHierarchyIdTypeMapping.Default.WithComposedConverter(
            new ValueConverter<string, HierarchyId>(v => HierarchyId.Parse(v), v => v.ToString()));

        var jsonReaderWriter = mapping.JsonValueReaderWriter!;

        Assert.Equal("\"/1/3/\"", jsonReaderWriter.ToJsonString("/1/3/", null));
        Assert.Equal("/1/3/", jsonReaderWriter.FromJsonString("\"/1/3/\""));
    }

    [Fact]
    public void Convert_property_converted_twice_to_HierarchyId_to_and_from_JSON()
    {
        // The second composition finds a JSON reader/writer that applies only the first property converter, not the mapping's
        // composed converter, so the new converter is composed with that one.
        var mapping = SqlServerHierarchyIdTypeMapping.Default
            .WithComposedConverter(new ValueConverter<string, HierarchyId>(v => HierarchyId.Parse(v), v => v.ToString()))
            .WithComposedConverter(new ValueConverter<HierarchyPath, string>(v => v.Path, v => new HierarchyPath(v)));

        var jsonReaderWriter = mapping.JsonValueReaderWriter!;

        Assert.Equal("\"/1/3/\"", jsonReaderWriter.ToJsonString(new HierarchyPath("/1/3/"), null));
        Assert.Equal(new HierarchyPath("/1/3/"), jsonReaderWriter.FromJsonString("\"/1/3/\""));
    }

    private record HierarchyPath(string Path);

    private void Convert_to_and_from_JSON<TValue>(
        JsonValueReaderWriter<TValue> jsonReaderWriter,
        TValue one,
        TValue two,
        TValue three,
        string json)
    {
        using var stream = new MemoryStream();
        using var writer = new Utf8JsonWriter(stream);

        writer.WriteStartObject();
        writer.WritePropertyName("Prop1");
        jsonReaderWriter.ToJson(writer, one, null);
        writer.WritePropertyName("Prop2");
        jsonReaderWriter.ToJson(writer, two, null);
        writer.WritePropertyName("Prop3");
        jsonReaderWriter.ToJson(writer, three, null);
        writer.WriteEndObject();
        writer.Flush();

        var actual = Encoding.UTF8.GetString(stream.GetBuffer(), 0, (int)stream.Length);

        Assert.Equal(json, actual);

        var readerManager = new Utf8JsonReaderManager(new JsonReaderData(stream.ToArray(), default), null);
        readerManager.MoveNext();
        readerManager.MoveNext();
        readerManager.MoveNext();
        Assert.Equal(one, jsonReaderWriter.FromJson(ref readerManager));
        readerManager.MoveNext();
        readerManager.MoveNext();
        Assert.Equal(two, jsonReaderWriter.FromJson(ref readerManager));
        readerManager.MoveNext();
        readerManager.MoveNext();
        Assert.Equal(three, jsonReaderWriter.FromJson(ref readerManager));
    }

    private static void AssertMapping<T>(
        RelationalTypeMapping mapping)
        => AssertMapping(typeof(T), mapping);

    private static void AssertMapping(
        Type type,
        RelationalTypeMapping mapping)
        => Assert.Same(type, mapping.ClrType);

    private static IRelationalTypeMappingSourcePlugin CreateMapper()
        => new SqlServerHierarchyIdTypeMappingSourcePlugin();
}
