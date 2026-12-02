// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.TestModels.JsonQuery;

namespace Microsoft.EntityFrameworkCore.Query;

public class JsonQuerySqlServerFixture : JsonQueryRelationalFixture
{
    protected override ITestStoreFactory TestStoreFactory
        => SqlServerTestStoreFactory.Instance;

    protected override bool ShouldLogCategory(string logCategory)
        => logCategory == DbLoggerCategory.Query.Name;

    public override DbContextOptionsBuilder AddOptions(DbContextOptionsBuilder builder)
        => base.AddOptions(builder).UseJsonWriterOptions(new JsonWriterOptions { Encoder = JavaScriptEncoder.Default });

    protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
    {
        base.OnModelCreating(modelBuilder, context);

        modelBuilder.Entity<JsonEntityAllTypes>(b =>
        {
            b.Ignore(e => e.TestInt64CollectionCollection);
            b.Ignore(e => e.TestDoubleCollectionCollection);
            b.Ignore(e => e.TestSingleCollectionCollection);
            b.Ignore(e => e.TestBooleanCollectionCollection);
            b.Ignore(e => e.TestCharacterCollectionCollection);
            b.Ignore(e => e.TestDefaultStringCollectionCollection);
            b.Ignore(e => e.TestMaxLengthStringCollectionCollection);
            b.Ignore(e => e.TestInt16CollectionCollection);
            b.Ignore(e => e.TestInt32CollectionCollection);
            b.Ignore(e => e.TestNullableEnumWithIntConverterCollectionCollection);
            b.Ignore(e => e.TestNullableInt32CollectionCollection);
            b.Ignore(e => e.TestNullableEnumCollectionCollection);

            b.OwnsOne(
                e => e.Reference, b =>
                {
                    b.Ignore(e => e.TestInt64CollectionCollection);
                    b.Ignore(e => e.TestDoubleCollectionCollection);
                    b.Ignore(e => e.TestSingleCollectionCollection);
                    b.Ignore(e => e.TestBooleanCollectionCollection);
                    b.Ignore(e => e.TestCharacterCollectionCollection);
                    b.Ignore(e => e.TestDefaultStringCollectionCollection);
                    b.Ignore(e => e.TestMaxLengthStringCollectionCollection);
                    b.Ignore(e => e.TestInt16CollectionCollection);
                    b.Ignore(e => e.TestInt32CollectionCollection);
                    b.Ignore(e => e.TestNullableEnumWithIntConverterCollectionCollection);
                    b.Ignore(e => e.TestNullableInt32CollectionCollection);
                    b.Ignore(e => e.TestNullableEnumCollectionCollection);
                });
            b.OwnsMany(
                x => x.Collection, b =>
                {
                    b.Ignore(e => e.TestInt64CollectionCollection);
                    b.Ignore(e => e.TestDoubleCollectionCollection);
                    b.Ignore(e => e.TestSingleCollectionCollection);
                    b.Ignore(e => e.TestBooleanCollectionCollection);
                    b.Ignore(e => e.TestCharacterCollectionCollection);
                    b.Ignore(e => e.TestDefaultStringCollectionCollection);
                    b.Ignore(e => e.TestMaxLengthStringCollectionCollection);
                    b.Ignore(e => e.TestInt16CollectionCollection);
                    b.Ignore(e => e.TestInt32CollectionCollection);
                    b.Ignore(e => e.TestNullableEnumWithIntConverterCollectionCollection);
                    b.Ignore(e => e.TestNullableInt32CollectionCollection);
                    b.Ignore(e => e.TestNullableEnumCollectionCollection);
                });
        });
    }
}
