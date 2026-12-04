// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.TestUtilities.FakeProvider;

// ReSharper disable InconsistentNaming
namespace Microsoft.EntityFrameworkCore.Query.Internal;

public class BufferedDataReaderTest
{
    public static readonly IEnumerable<object[]> IsAsyncData = [[false], [true]];

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task Metadata_methods_return_expected_results(bool async)
    {
        var reader = new FakeDbDataReader(["columnName"], [[new object()], [new object()]]);
#pragma warning disable EF9100 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.
        var columns = new ReaderColumn[] { new ReaderColumn<object>(true, null, null, (r, _) => r.GetValue(0)) };
#pragma warning restore EF9100 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.
        var bufferedDataReader = new BufferedDataReader(reader, false);
        if (async)
        {
            await bufferedDataReader.InitializeAsync(columns, CancellationToken.None);
        }
        else
        {
            bufferedDataReader.Initialize(columns);
        }

        Assert.Equal(1, bufferedDataReader.FieldCount);
        Assert.Equal(0, bufferedDataReader.GetOrdinal("columnName"));
        Assert.Equal(typeof(object).Name, bufferedDataReader.GetDataTypeName(0));
        Assert.Equal(typeof(object), bufferedDataReader.GetFieldType(0));
        Assert.Equal("columnName", bufferedDataReader.GetName(0));
        Assert.Equal(2, bufferedDataReader.RecordsAffected);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task Manipulation_methods_perform_expected_actions(bool async)
    {
        var reader = new FakeDbDataReader(
            ["id", "name"],
            new List<IList<object[]>> { new[] { new object[] { 1, "a" } }, Array.Empty<object[]>() });
        var columns = new ReaderColumn[]
        {
#pragma warning disable EF9100 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.
            new ReaderColumn<int>(false, null, null, (r, _) => r.GetInt32(0)),
            new ReaderColumn<object>(true, null, null, (r, _) => r.GetValue(1))
#pragma warning restore EF9100 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.
        };

        var bufferedDataReader = new BufferedDataReader(reader, false);

        Assert.False(bufferedDataReader.IsClosed);
        if (async)
        {
            await bufferedDataReader.InitializeAsync(columns, CancellationToken.None);
        }
        else
        {
            bufferedDataReader.Initialize(columns);
        }

        Assert.False(bufferedDataReader.IsClosed);

        Assert.True(bufferedDataReader.HasRows);

        if (async)
        {
            Assert.True(await bufferedDataReader.ReadAsync());
            Assert.False(await bufferedDataReader.ReadAsync());
        }
        else
        {
            Assert.True(bufferedDataReader.Read());
            Assert.False(bufferedDataReader.Read());
        }

        Assert.True(bufferedDataReader.HasRows);

        if (async)
        {
            Assert.True(await bufferedDataReader.NextResultAsync());
        }
        else
        {
            Assert.True(bufferedDataReader.NextResult());
        }

        Assert.False(bufferedDataReader.HasRows);

        if (async)
        {
            Assert.False(await bufferedDataReader.ReadAsync());
            Assert.False(await bufferedDataReader.NextResultAsync());
        }
        else
        {
            Assert.False(bufferedDataReader.Read());
            Assert.False(bufferedDataReader.NextResult());
        }

        Assert.False(bufferedDataReader.IsClosed);
        bufferedDataReader.Close();
        Assert.True(bufferedDataReader.IsClosed);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task Initialize_is_idempotent(bool async)
    {
        var reader = new FakeDbDataReader(["name"], [[new object()]]);
#pragma warning disable EF9100 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.
        var columns = new ReaderColumn[] { new ReaderColumn<object>(true, null, null, (r, _) => r.GetValue(0)) };
#pragma warning restore EF9100 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.
        var bufferedReader = new BufferedDataReader(reader, false);

        Assert.False(reader.IsClosed);
        if (async)
        {
            await bufferedReader.InitializeAsync(columns, CancellationToken.None);
        }
        else
        {
            bufferedReader.Initialize(columns);
        }

        Assert.True(reader.IsClosed);

        if (async)
        {
            await bufferedReader.InitializeAsync(columns, CancellationToken.None);
        }
        else
        {
            bufferedReader.Initialize(columns);
        }
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task Data_methods_return_expected_results(bool async)
    {
        await Verify_get_method_returns_supplied_value(true, async);
        await Verify_get_method_returns_supplied_value((byte)1, async);
        await Verify_get_method_returns_supplied_value((short)1, async);
        await Verify_get_method_returns_supplied_value(1, async);
        await Verify_get_method_returns_supplied_value(1L, async);
        await Verify_get_method_returns_supplied_value(1F, async);
        await Verify_get_method_returns_supplied_value(1D, async);
        await Verify_get_method_returns_supplied_value(1M, async);
        await Verify_get_method_returns_supplied_value('a', async);
        await Verify_get_method_returns_supplied_value("a", async);
        await Verify_get_method_returns_supplied_value(DateTime.Now, async);
        await Verify_get_method_returns_supplied_value(Guid.NewGuid(), async);
        var obj = new object();
        await Verify_method_result(r => r.GetValue(0), async, obj, [obj]);
        await Verify_method_result(r => r.GetFieldValue<object>(0), async, obj, [obj]);
        await Verify_method_result(r => r.GetFieldValueAsync<object>(0).Result, async, obj, [obj]);
        await Verify_method_result(r => r.IsDBNull(0), async, true, [DBNull.Value]);
        await Verify_method_result(r => r.IsDBNull(0), async, false, [true]);
        await Verify_method_result(r => r.IsDBNullAsync(0).Result, async, true, [DBNull.Value]);
        await Verify_method_result(r => r.IsDBNullAsync(0).Result, async, false, [true]);

        await Assert.ThrowsAsync<NotSupportedException>(() => Verify_method_result(r => r.GetBytes(0, 0, [], 0, 0), async, 0, [1L]));
        await Assert.ThrowsAsync<NotSupportedException>(() => Verify_method_result(r => r.GetChars(0, 0, [], 0, 0), async, 0, [1L]));
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task Shared_getters_read_the_physical_ordinal_and_preserve_expressions(bool async)
    {
#pragma warning disable EF9100
        var first = ReaderColumn<int>.CreateBuffered(false, null, null, (reader, _) => reader.GetInt32(0), null);
        var text = ReaderColumn<object>.CreateBuffered(true, null, null, (reader, _) => reader.GetString(1), null);
        var third = ReaderColumn<int>.CreateBuffered(false, null, null, (reader, _) => reader.GetInt32(2), null);
        var nullable = ReaderColumn<object>.CreateBuffered(true, null, null, (reader, _) => reader.GetString(3), null);
#pragma warning restore EF9100
        Assert.True(first.HasSharedGetter);
        Assert.True(text.HasSharedGetter);
        Assert.True(third.HasSharedGetter);
        Assert.Equal(GetSharedGetterKind(first), GetSharedGetterKind(third));

        var source = new FakeDbDataReader(
            ["first", "text", "third", "nullable"],
            [[12, "blue", 34, DBNull.Value], [21, "red", 43, "present"]]);
        var reader = new BufferedDataReader(source, false);
        ReaderColumn[] columns = [first, text, third, nullable];
        if (async)
        {
            await reader.InitializeAsync(columns, CancellationToken.None);
        }
        else
        {
            reader.Initialize(columns);
        }

        Assert.True(reader.Read());
        Assert.Equal(12, reader.GetInt32(0));
        Assert.Equal("blue", reader.GetString(1));
        Assert.Equal(34, reader.GetInt32(2));
        Assert.True(reader.IsDBNull(3));
        Assert.True(reader.Read());
        Assert.Equal(21, reader.GetInt32(0));
        Assert.Equal("red", reader.GetString(1));
        Assert.Equal(43, reader.GetInt32(2));
        Assert.Equal("present", reader.GetString(3));
        Assert.False(reader.Read());

        var directReader = new FakeDbDataReader(["first", "text", "third"], [[12, "blue", 34]]);
        Assert.True(directReader.Read());
        Assert.Equal(34, third.GetFieldValue(directReader, 2, []));
#pragma warning disable EF9100
        var expression = (Expression<Func<DbDataReader, int[], int>>)third.GetFieldValueExpression;
#pragma warning restore EF9100
        Assert.Equal(34, expression.Compile()(directReader, []));
    }

    [Fact]
    public void Shared_getters_preserve_typed_reader_methods()
    {
        Verify(true, (reader, _) => reader.GetBoolean(1));
        Verify((byte)7, (reader, _) => reader.GetByte(1));
        Verify('a', (reader, _) => reader.GetChar(1));
        Verify(new DateTime(2026, 1, 2), (reader, _) => reader.GetDateTime(1));
        Verify(1.25m, (reader, _) => reader.GetDecimal(1));
        Verify(1.25d, (reader, _) => reader.GetDouble(1));
        Verify(1.25f, (reader, _) => reader.GetFloat(1));
        Verify(new Guid("00000000-0000-0000-0000-000000000001"), (reader, _) => reader.GetGuid(1));
        Verify((short)7, (reader, _) => reader.GetInt16(1));
        Verify(7, (reader, _) => reader.GetInt32(1));
        Verify(7L, (reader, _) => reader.GetInt64(1));
        Verify<object>("text", (reader, _) => reader.GetString(1));
        Verify<object>("text", (reader, _) => reader.GetFieldValue<string>(1));
        Verify<object>(new byte[] { 1, 2 }, (reader, _) => reader.GetFieldValue<byte[]>(1));
        Verify(new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero), (reader, _) => reader.GetFieldValue<DateTimeOffset>(1));

        static void Verify<T>(T value, Expression<Func<DbDataReader, int[], T>> getter)
        {
            var column = ReaderColumn<T>.CreateBuffered(false, null, null, getter, null);
            Assert.True(column.HasSharedGetter);
            using var reader = new FakeDbDataReader(["unused", "value"], [[DBNull.Value, value!]]);
            Assert.True(reader.Read());
            Assert.Equal(value, column.GetFieldValue(reader, 1, []));
#pragma warning disable EF9100
            var expression = (Expression<Func<DbDataReader, int[], T>>)column.GetFieldValueExpression;
#pragma warning restore EF9100
            Assert.Equal(value, expression.Compile()(reader, []));
        }
    }

    [Fact]
    public void Obsolete_get_field_value_overload_preserves_the_previous_delegate_signature()
    {
#pragma warning disable EF9100, CS0618
        var shared = ReaderColumn<int>.CreateBuffered(false, null, null, (reader, _) => reader.GetInt32(1), null);
        var mapped = ReaderColumn<int>.CreateBuffered(false, null, null, (reader, indexMap) => reader.GetInt32(indexMap[0]), null);
        Func<DbDataReader, int[], int> sharedGetter = shared.GetFieldValue;
        Func<DbDataReader, int[], int> mappedGetter = mapped.GetFieldValue;
#pragma warning restore EF9100, CS0618

        using var reader = new FakeDbDataReader(["first", "second", "third"], [[10, 21, 42]]);
        Assert.True(reader.Read());
        Assert.Equal(21, sharedGetter(reader, []));
        Assert.Equal(42, mappedGetter(reader, [2]));
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task Fallback_getters_compile_on_first_use_and_respect_index_map(bool async)
    {
#pragma warning disable EF9100
        var first = ReaderColumn<int>.CreateBuffered(false, "first", null, (reader, map) => reader.GetInt32(map[0]) + 5, null);
        var second = ReaderColumn<int>.CreateBuffered(false, "second", null, (reader, map) => reader.GetInt32(map[1]), null);
#pragma warning restore EF9100
        Assert.False(first.HasSharedGetter);
        var lazy = GetLazyGetter(first);
        Assert.False(lazy.IsValueCreated);

        var empty = new BufferedDataReader(new FakeDbDataReader(["second", "first"], Array.Empty<object[]>()), false);
        if (async)
        {
            await empty.InitializeAsync([first, second], CancellationToken.None);
        }
        else
        {
            empty.Initialize([first, second]);
        }

        Assert.False(lazy.IsValueCreated);

        var reader = new BufferedDataReader(
            new FakeDbDataReader(["second", "first"], [[20, 10], [40, 30]]), false);
        if (async)
        {
            await reader.InitializeAsync([first, second], CancellationToken.None);
        }
        else
        {
            reader.Initialize([first, second]);
        }

        Assert.True(lazy.IsValueCreated);
        Assert.True(reader.Read());
        Assert.Equal(20, reader.GetInt32(0));
        Assert.Equal(15, reader.GetInt32(1));
        Assert.True(reader.Read());
        Assert.Equal(40, reader.GetInt32(0));
        Assert.Equal(35, reader.GetInt32(1));

        var record = typeof(BufferedDataReader).GetField("_currentResultSet", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(reader)!;
        Assert.Null(record.GetType().GetField("_indexMap", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(record));
    }

    [Fact]
    public async Task Fallback_getter_is_compiled_once_with_concurrent_access()
    {
#pragma warning disable EF9100
        var column = ReaderColumn<int>.CreateBuffered(false, null, null, (reader, _) => reader.GetInt32(0) + 1, null);
#pragma warning restore EF9100
        var lazy = GetLazyGetter(column);
        Assert.False(lazy.IsValueCreated);

        var values = await Task.WhenAll(
            Enumerable.Range(0, 32).Select(_ => Task.Run(
                () =>
                {
                    var reader = new FakeDbDataReader(["value"], [[41]]);
                    reader.Read();
                    return column.GetFieldValue(reader, 0, []);
                })));

        Assert.True(lazy.IsValueCreated);
        Assert.All(values, value => Assert.Equal(42, value));
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task External_virtual_getter_is_used(bool async)
    {
        var reader = new BufferedDataReader(new FakeDbDataReader(["value"], [[21]]), false);
        if (async)
        {
            await reader.InitializeAsync([new OverridingReaderColumn()], CancellationToken.None);
        }
        else
        {
            reader.Initialize([new OverridingReaderColumn()]);
        }

        Assert.True(reader.Read());
        Assert.Equal(42, reader.GetInt32(0));
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task Shared_getter_preserves_detailed_errors(bool async)
    {
#pragma warning disable EF9100
        var column = ReaderColumn<int>.CreateBuffered(false, null, null, (reader, _) => reader.GetInt32(0), null);
#pragma warning restore EF9100
        var reader = new BufferedDataReader(new FakeDbDataReader(["value"], [["not an integer"]]), true);
        var exception = async
            ? await Assert.ThrowsAsync<InvalidOperationException>(() => reader.InitializeAsync([column], CancellationToken.None))
            : Assert.Throws<InvalidOperationException>(() => reader.Initialize([column]));

        Assert.IsType<InvalidCastException>(exception.InnerException);
        Assert.Equal(RelationalStrings.ErrorMaterializingValueInvalidCast(typeof(int), typeof(string)), exception.Message);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public async Task Completed_result_sets_are_released(bool async)
    {
#pragma warning disable EF9100
        var column = new ReaderColumn<int>(false, null, null, (reader, _) => reader.GetInt32(0));
#pragma warning restore EF9100
        var first = new System.Data.DataTable();
        first.Columns.Add("value", typeof(int));
        first.Rows.Add(1);
        var second = first.Clone();
        second.Rows.Add(2);
        var source = new System.Data.DataTableReader([first, second]);
        var reader = new BufferedDataReader(source, false);
        if (async)
        {
            await reader.InitializeAsync([column], CancellationToken.None);
        }
        else
        {
            reader.Initialize([column]);
        }

        Assert.True(reader.Read());
        Assert.Equal(1, reader.GetInt32(0));
        Assert.True(async ? await reader.NextResultAsync() : reader.NextResult());
        var records = (System.Collections.IList)typeof(BufferedDataReader)
            .GetField("_bufferedDataRecords", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(reader)!;
        Assert.Null(records[0]);
        Assert.NotNull(records[1]);
        Assert.True(reader.Read());
        Assert.Equal(2, reader.GetInt32(0));
        reader.Close();
        Assert.Null(typeof(BufferedDataReader).GetField("_currentResultSet", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(reader));
        Assert.True(reader.IsClosed);
        reader.Close();
    }

    private static object? GetSharedGetterKind<T>(ReaderColumn<T> column)
        => typeof(ReaderColumn<T>).GetField("_sharedGetterKind", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(column);

    private static Lazy<Func<DbDataReader, int[], T>> GetLazyGetter<T>(ReaderColumn<T> column)
        => (Lazy<Func<DbDataReader, int[], T>>)typeof(ReaderColumn<T>)
            .GetField("_getFieldValue", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(column)!;

#pragma warning disable EF9100
    private sealed class OverridingReaderColumn()
        : ReaderColumn<int>(false, null, null, (reader, _) => reader.GetInt32(0))
    {
        public override int GetFieldValue(DbDataReader reader, int ordinal, int[] indexMap)
            => reader.GetInt32(ordinal) * 2;
    }
#pragma warning restore EF9100

    private async Task Verify_method_result<T>(
        Func<BufferedDataReader, T> method,
        bool async,
        T expectedResult,
        params object[][] dataReaderContents)
    {
        var reader = new FakeDbDataReader(["name"], dataReaderContents);
        var columnType = typeof(T);
        if (!columnType.IsValueType)
        {
            columnType = typeof(object);
        }

        var getFieldValueMethod = typeof(DbDataReader).GetMethod(nameof(DbDataReader.GetFieldValue))!.MakeGenericMethod(columnType);
        var prm = Expression.Parameter(typeof(DbDataReader), "r");
        var getFieldValueLambda = Expression.Lambda(
            Expression.Call(prm, getFieldValueMethod, Expression.Constant(0)),
            prm,
            Expression.Parameter(typeof(int[]), "_"));

        var columns = new[]
        {
#pragma warning disable EF9100 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.
            ReaderColumn.Create(columnType, true, null, null, getFieldValueLambda)
#pragma warning restore EF9100 // Type is for evaluation purposes only and is subject to change or removal in future updates. Suppress this diagnostic to proceed.
        };

        var bufferedReader = new BufferedDataReader(reader, false);
        if (async)
        {
            await bufferedReader.InitializeAsync(columns, CancellationToken.None);

            Assert.True(await bufferedReader.ReadAsync());
        }
        else
        {
            bufferedReader.Initialize(columns);

            Assert.True(bufferedReader.Read());
        }

        Assert.Equal(expectedResult, method(bufferedReader));
    }

    private Task Verify_get_method_returns_supplied_value<T>(T value, bool async)
    {
        // use the specific reader.GetXXX method
        var readerMethod = GetReaderMethod(typeof(T));
        return Verify_method_result(
            r => (T)readerMethod.Invoke(r, [0])!, async, value, [value!]);
    }

    private static MethodInfo GetReaderMethod(Type type)
        => RelationalTypeMapping.GetDataReaderMethod(type);
}
