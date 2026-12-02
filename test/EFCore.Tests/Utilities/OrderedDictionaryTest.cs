// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.CompilerServices;

namespace Microsoft.EntityFrameworkCore.Utilities;

public class OrderedDictionaryTest
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(17)]
    public void Clear_after_removals_preserves_capacity_and_allows_reuse(int remaining)
    {
        var dictionary = new OrderedDictionary<int, string>(4096, new CollidingComparer());
        for (var i = 0; i < 128; i++)
        {
            dictionary.Add(i, "original");
        }

        while (dictionary.Count > remaining)
        {
            dictionary.RemoveAt(dictionary.Count - 1);
        }

        var capacity = dictionary.EnsureCapacity(0);
        var enumerator = dictionary.GetEnumerator();

        dictionary.Clear();

        Assert.Empty(dictionary);
        Assert.Equal(capacity, dictionary.EnsureCapacity(0));
        if (remaining > 0)
        {
            Assert.Throws<InvalidOperationException>(() => enumerator.MoveNext());
        }
        else
        {
            Assert.False(enumerator.MoveNext());
        }

        dictionary.Add(0, "replacement");
        dictionary.Add(128, "new");

        Assert.True(dictionary.TryGetValue(0, out var replacement));
        Assert.Equal("replacement", replacement);
        Assert.True(dictionary.TryGetValue(128, out var added));
        Assert.Equal("new", added);
        Assert.Equal(
            [new KeyValuePair<int, string>(0, "replacement"), new KeyValuePair<int, string>(128, "new")],
            dictionary.ToArray());
    }

    [Fact]
    public void Clear_single_entry_releases_key_and_value()
    {
        var dictionary = new OrderedDictionary<object, object>(4096, ReferenceEqualityComparer.Instance);
        var (key, value) = AddEntry(dictionary);

        dictionary.Clear();

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.False(key.IsAlive);
        Assert.False(value.IsAlive);
        GC.KeepAlive(dictionary);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (WeakReference Key, WeakReference Value) AddEntry(OrderedDictionary<object, object> dictionary)
    {
        var key = new object();
        var value = new object();
        dictionary.Add(key, value);

        return (new WeakReference(key), new WeakReference(value));
    }

    private sealed class CollidingComparer : IEqualityComparer<int>
    {
        public bool Equals(int x, int y)
            => x == y;

        public int GetHashCode(int obj)
            => 0;
    }
}
