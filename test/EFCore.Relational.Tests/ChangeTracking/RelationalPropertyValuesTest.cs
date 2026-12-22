// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.ChangeTracking;

public class RelationalPropertyValuesTest
{
    [Fact]
    public void ToObject_with_get_only_json_complex_collection_and_property_access_mode()
    {
        var modelBuilder = FakeRelationalTestHelpers.Instance.CreateConventionBuilder();
        modelBuilder.Entity<ReadOnlyOrder>().ComplexCollection(
            o => o.Lines,
            b =>
            {
                b.ToJson();
                b.UsePropertyAccessMode(PropertyAccessMode.Property);
            });

        var model = modelBuilder.FinalizeModel();
        using var context = new DbContext(
            FakeRelationalTestHelpers.Instance.UseProviderOptions(
                new DbContextOptionsBuilder()
                    .UseInternalServiceProvider(FakeRelationalTestHelpers.Instance.CreateServiceProvider())
                    .UseModel(model))
                .Options);

        var order = new ReadOnlyOrder { Id = 1, Lines = { new ReadOnlyOrderLine { Quantity = 42 } } };
        context.Attach(order);

        var copy = (ReadOnlyOrder)context.Entry(order).CurrentValues.ToObject();

        Assert.Equal(1, copy.Id);
        Assert.Equal(42, Assert.Single(copy.Lines).Quantity);
    }

    private sealed class ReadOnlyOrder
    {
        public int Id { get; set; }
        public List<ReadOnlyOrderLine> Lines { get; } = [];
    }

    private sealed class ReadOnlyOrderLine
    {
        public int Quantity { get; set; }
    }
}
