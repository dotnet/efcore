// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Metadata.Internal;

namespace Microsoft.EntityFrameworkCore.ChangeTracking.Internal;

public class SnapshotTest
{
    [Fact]
    public void SetValue_sets_value()
    {
        var snapshot = new Snapshot<int, string>(1, "A");

        snapshot.SetValue(0, 2);
        snapshot.SetValue(1, "B");

        Assert.Equal(2, snapshot.GetValue<int>(0));
        Assert.Equal("B", snapshot.GetValue<string>(1));
    }

    [Fact]
    public void SetValue_sets_value_on_multi_snapshot()
    {
        var snapshot = new MultiSnapshot(
        [
            new Snapshot<int>(1),
            new Snapshot<string>("A")
        ]);

        snapshot.SetValue(0, 2);
        snapshot.SetValue(Snapshot.MaxGenericTypes, "B");

        Assert.Equal(2, snapshot.GetValue<int>(0));
        Assert.Equal("B", snapshot.GetValue<string>(Snapshot.MaxGenericTypes));
    }

    [Fact]
    public void SetValue_throws_for_empty_snapshot()
        => Assert.Throws<IndexOutOfRangeException>(() => Snapshot.Empty.SetValue(0, "A"));

    [Theory]
    [InlineData(false, null, "sentinel")]
    [InlineData(true, null, null)]
    [InlineData(true, "value", "value")]
    public void Shadow_values_factory_looks_up_each_value_once(bool present, string? value, string? expected)
    {
        var modelBuilder = InMemoryTestHelpers.Instance.CreateConventionBuilder();
        modelBuilder.Entity<ShadowEntity>().Property<string?>("Value").HasSentinel("sentinel");
        var entityType = modelBuilder.FinalizeModel().FindEntityType(typeof(ShadowEntity))!;
        var values = new LookupCountingDictionary();
        if (present)
        {
            values["Value"] = value;
        }

        var snapshot = ShadowValuesFactoryFactory.Instance.Create((IRuntimeTypeBase)entityType)(values);

        Assert.Equal(expected, snapshot.GetValue<string?>(entityType.FindProperty("Value")!.GetShadowIndex()));
        Assert.Equal(1, values.LookupCount);
    }

    private class ShadowEntity
    {
        public int Id { get; set; }
    }

    private sealed class LookupCountingDictionary : Dictionary<string, object?>, IDictionary<string, object?>
    {
        public int LookupCount { get; private set; }

        bool IDictionary<string, object?>.ContainsKey(string key)
        {
            LookupCount++;
            return ContainsKey(key);
        }

        bool IDictionary<string, object?>.TryGetValue(string key, out object? value)
        {
            LookupCount++;
            return TryGetValue(key, out value);
        }

        object? IDictionary<string, object?>.this[string key]
        {
            get
            {
                LookupCount++;
                return this[key];
            }
            set => this[key] = value;
        }
    }
}
