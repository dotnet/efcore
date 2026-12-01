// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Internal;
using Microsoft.EntityFrameworkCore.Query.Internal;

// ReSharper disable once CheckNamespace
namespace Microsoft.EntityFrameworkCore;

/// <summary>
///     Provides sequential access to the result sets produced by a query batch created with
///     <see cref="O:RelationalBatchQueryExtensions.Batch" /> or <see cref="O:RelationalBatchQueryExtensions.BatchAsync" />.
/// </summary>
/// <remarks>
///     <para>
///         All queries in the batch were sent to the database in a single command; the result sets must be consumed
///         in the order in which the queries were supplied to the batch. Requesting a result set invalidates any
///         lazily-consumed enumerable returned for an earlier result set.
///     </para>
///     <para>
///         The reader keeps the database connection busy until it is disposed; dispose it as soon as all required
///         results have been consumed.
///     </para>
/// </remarks>
public class BatchResultsReader : IDisposable, IAsyncDisposable
{
    private readonly IReadOnlyList<RelationalBatchElement> _elements;
    private readonly RelationalDataReader _dataReader;
    private readonly IConcurrencyDetector? _concurrencyDetector;
    private readonly CancellationToken _cancellationToken;

    private int _nextResultSet;
    private int _readerResultSet;
    private bool _disposed;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public BatchResultsReader(
        IReadOnlyList<RelationalBatchElement> elements,
        RelationalDataReader dataReader,
        IConcurrencyDetector? concurrencyDetector,
        CancellationToken cancellationToken = default)
    {
        _elements = elements;
        _dataReader = dataReader;
        _concurrencyDetector = concurrencyDetector;
        _cancellationToken = cancellationToken;
    }

    /// <summary>
    ///     Materializes the next result set of the batch into a <see cref="List{T}" />.
    /// </summary>
    /// <typeparam name="T">The element type of the query that produced the next result set.</typeparam>
    /// <returns>The materialized results.</returns>
    /// <exception cref="InvalidOperationException">All result sets have already been consumed.</exception>
    public virtual List<T> NextAsList<T>()
    {
        var list = new List<T>();
        using var enumerator = NextEnumerator<T>();
        while (enumerator.MoveNext())
        {
            list.Add(enumerator.Current);
        }

        return list;
    }

    /// <summary>
    ///     Asynchronously materializes the next result set of the batch into a <see cref="List{T}" />.
    /// </summary>
    /// <typeparam name="T">The element type of the query that produced the next result set.</typeparam>
    /// <param name="cancellationToken">A <see cref="CancellationToken" /> to observe while waiting for the task to complete.</param>
    /// <returns>A task containing the materialized results.</returns>
    /// <exception cref="InvalidOperationException">All result sets have already been consumed.</exception>
    /// <exception cref="OperationCanceledException">If the <see cref="CancellationToken" /> is canceled.</exception>
    public virtual async Task<List<T>> NextAsListAsync<T>(CancellationToken cancellationToken = default)
    {
        var list = new List<T>();
        var enumerator = await NextEnumeratorAsync<T>(cancellationToken).ConfigureAwait(false);
        await using var _ = enumerator.ConfigureAwait(false);
        while (await enumerator.MoveNextAsync().ConfigureAwait(false))
        {
            list.Add(enumerator.Current);
        }

        return list;
    }

    /// <summary>
    ///     Returns a lazily-evaluated enumerable that streams the rows of the next result set of the batch.
    /// </summary>
    /// <remarks>
    ///     The returned enumerable can only be enumerated once, and is invalidated as soon as a later result set
    ///     is requested from this reader.
    /// </remarks>
    /// <typeparam name="T">The element type of the query that produced the next result set.</typeparam>
    /// <returns>An enumerable streaming the results.</returns>
    /// <exception cref="InvalidOperationException">All result sets have already been consumed.</exception>
    public virtual IEnumerable<T> NextAsEnumerable<T>()
    {
        CheckDisposed();

        using var _ = _concurrencyDetector?.EnterCriticalSection();

        var index = ReserveNextResultSet();
        var element = _elements[index];

        return new SingleUseEnumerable<T>(this, element, index);
    }

    /// <summary>
    ///     Returns a lazily-evaluated async enumerable that streams the rows of the next result set of the batch.
    /// </summary>
    /// <remarks>
    ///     The returned enumerable can only be enumerated once, and is invalidated as soon as a later result set
    ///     is requested from this reader.
    /// </remarks>
    /// <typeparam name="T">The element type of the query that produced the next result set.</typeparam>
    /// <returns>An async enumerable streaming the results.</returns>
    /// <exception cref="InvalidOperationException">All result sets have already been consumed.</exception>
    public virtual IAsyncEnumerable<T> NextAsAsyncEnumerable<T>()
    {
        CheckDisposed();

        using var _ = _concurrencyDetector?.EnterCriticalSection();

        var index = ReserveNextResultSet();
        var element = _elements[index];

        return new SingleUseAsyncEnumerable<T>(this, element, index);
    }

    /// <summary>
    ///     Materializes the next result set of the batch into a <see cref="List{T}" />, inferring the element
    ///     type from the given <see cref="BatchQuery{TContext, TResult}" />.
    /// </summary>
    /// <remarks>
    ///     The query argument is used only to infer the element type; result sets are always consumed in the
    ///     order in which the queries were supplied to the batch. Pass the same instance that was supplied to
    ///     the batch at this position.
    /// </remarks>
    /// <typeparam name="TContext">The type of the context.</typeparam>
    /// <typeparam name="TResult">The element type of the query that produced the next result set.</typeparam>
    /// <param name="query">The wrapped query that produced the next result set.</param>
    /// <returns>The materialized results.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="query" /> is <see langword="null" />.</exception>
    /// <exception cref="InvalidOperationException">All result sets have already been consumed.</exception>
    public virtual List<TResult> NextAsList<TContext, TResult>(BatchQuery<TContext, TResult> query)
        where TContext : DbContext
    {
        Check.NotNull(query);

        return NextAsList<TResult>();
    }

    /// <summary>
    ///     Asynchronously materializes the next result set of the batch into a <see cref="List{T}" />, inferring
    ///     the element type from the given <see cref="BatchQuery{TContext, TResult}" />.
    /// </summary>
    /// <remarks>
    ///     The query argument is used only to infer the element type; result sets are always consumed in the
    ///     order in which the queries were supplied to the batch. Pass the same instance that was supplied to
    ///     the batch at this position.
    /// </remarks>
    /// <typeparam name="TContext">The type of the context.</typeparam>
    /// <typeparam name="TResult">The element type of the query that produced the next result set.</typeparam>
    /// <param name="query">The wrapped query that produced the next result set.</param>
    /// <param name="cancellationToken">A <see cref="CancellationToken" /> to observe while waiting for the task to complete.</param>
    /// <returns>A task containing the materialized results.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="query" /> is <see langword="null" />.</exception>
    /// <exception cref="InvalidOperationException">All result sets have already been consumed.</exception>
    /// <exception cref="OperationCanceledException">If the <see cref="CancellationToken" /> is canceled.</exception>
    public virtual Task<List<TResult>> NextAsListAsync<TContext, TResult>(
        BatchQuery<TContext, TResult> query,
        CancellationToken cancellationToken = default)
        where TContext : DbContext
    {
        Check.NotNull(query);

        return NextAsListAsync<TResult>(cancellationToken);
    }

    /// <summary>
    ///     Returns a lazily-evaluated enumerable that streams the rows of the next result set of the batch,
    ///     inferring the element type from the given <see cref="BatchQuery{TContext, TResult}" />.
    /// </summary>
    /// <remarks>
    ///     The query argument is used only to infer the element type; result sets are always consumed in the
    ///     order in which the queries were supplied to the batch. The returned enumerable can only be enumerated
    ///     once, and is invalidated as soon as a later result set is requested from this reader.
    /// </remarks>
    /// <typeparam name="TContext">The type of the context.</typeparam>
    /// <typeparam name="TResult">The element type of the query that produced the next result set.</typeparam>
    /// <param name="query">The wrapped query that produced the next result set.</param>
    /// <returns>An enumerable streaming the results.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="query" /> is <see langword="null" />.</exception>
    /// <exception cref="InvalidOperationException">All result sets have already been consumed.</exception>
    public virtual IEnumerable<TResult> NextAsEnumerable<TContext, TResult>(BatchQuery<TContext, TResult> query)
        where TContext : DbContext
    {
        Check.NotNull(query);

        return NextAsEnumerable<TResult>();
    }

    /// <summary>
    ///     Returns a lazily-evaluated async enumerable that streams the rows of the next result set of the batch,
    ///     inferring the element type from the given <see cref="BatchQuery{TContext, TResult}" />.
    /// </summary>
    /// <remarks>
    ///     The query argument is used only to infer the element type; result sets are always consumed in the
    ///     order in which the queries were supplied to the batch. The returned enumerable can only be enumerated
    ///     once, and is invalidated as soon as a later result set is requested from this reader.
    /// </remarks>
    /// <typeparam name="TContext">The type of the context.</typeparam>
    /// <typeparam name="TResult">The element type of the query that produced the next result set.</typeparam>
    /// <param name="query">The wrapped query that produced the next result set.</param>
    /// <returns>An async enumerable streaming the results.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="query" /> is <see langword="null" />.</exception>
    /// <exception cref="InvalidOperationException">All result sets have already been consumed.</exception>
    public virtual IAsyncEnumerable<TResult> NextAsAsyncEnumerable<TContext, TResult>(BatchQuery<TContext, TResult> query)
        where TContext : DbContext
    {
        Check.NotNull(query);

        return NextAsAsyncEnumerable<TResult>();
    }

    /// <summary>
    ///     Consumes the next result of the batch as the number of rows affected by an 'ExecuteDelete' or
    ///     'ExecuteUpdate' operation.
    /// </summary>
    /// <returns>The number of rows affected.</returns>
    /// <exception cref="InvalidOperationException">
    ///     The next result is a query result set, or all result sets have already been consumed.
    /// </exception>
    public virtual int NextAsRowsAffected()
    {
        CheckDisposed();

        using var _ = _concurrencyDetector?.EnterCriticalSection();

        var index = ReserveNextResultSet();
        if (!_elements[index].IsNonQuery)
        {
            throw new InvalidOperationException(RelationalStrings.BatchQueryExpectedQueryResults);
        }

        Position(index);

        var hasRow = _dataReader.Read();
        Check.DebugAssert(hasRow, "Rows-affected result set contained no rows");

        return hasRow ? _dataReader.DbDataReader.GetInt32(0) : -1;
    }

    /// <summary>
    ///     Asynchronously consumes the next result of the batch as the number of rows affected by an
    ///     'ExecuteDelete' or 'ExecuteUpdate' operation.
    /// </summary>
    /// <param name="cancellationToken">A <see cref="CancellationToken" /> to observe while waiting for the task to complete.</param>
    /// <returns>A task containing the number of rows affected.</returns>
    /// <exception cref="InvalidOperationException">
    ///     The next result is a query result set, or all result sets have already been consumed.
    /// </exception>
    /// <exception cref="OperationCanceledException">If the <see cref="CancellationToken" /> is canceled.</exception>
    public virtual async Task<int> NextAsRowsAffectedAsync(CancellationToken cancellationToken = default)
    {
        CheckDisposed();

        using var _ = _concurrencyDetector?.EnterCriticalSection();

        var index = ReserveNextResultSet();
        if (!_elements[index].IsNonQuery)
        {
            throw new InvalidOperationException(RelationalStrings.BatchQueryExpectedQueryResults);
        }

        var effectiveCancellationToken = cancellationToken == default ? _cancellationToken : cancellationToken;
        await PositionAsync(index, effectiveCancellationToken).ConfigureAwait(false);

        var hasRow = await _dataReader.ReadAsync(effectiveCancellationToken).ConfigureAwait(false);
        Check.DebugAssert(hasRow, "Rows-affected result set contained no rows");

        return hasRow ? _dataReader.DbDataReader.GetInt32(0) : -1;
    }

    private IEnumerator<T> NextEnumerator<T>()
    {
        CheckDisposed();

        using var _ = _concurrencyDetector?.EnterCriticalSection();

        var index = ReserveNextResultSet();

        return CreateEnumerator<T>(_elements[index], index);
    }

    private IEnumerator<T> CreateEnumerator<T>(RelationalBatchElement element, int index)
    {
        var enumerator = element.MaterializeResultSet<T>(_dataReader);

        Position(index);

        return new BoundEnumerator<T>(this, index, enumerator);
    }

    private async Task<IAsyncEnumerator<T>> NextEnumeratorAsync<T>(CancellationToken cancellationToken)
    {
        CheckDisposed();

        using var _ = _concurrencyDetector?.EnterCriticalSection();

        var index = ReserveNextResultSet();
        var effectiveCancellationToken = cancellationToken == default ? _cancellationToken : cancellationToken;
        var enumerator = _elements[index].MaterializeResultSetAsync<T>(_dataReader, effectiveCancellationToken);

        await PositionAsync(index, effectiveCancellationToken).ConfigureAwait(false);

        return new BoundAsyncEnumerator<T>(this, index, enumerator);
    }

    private int ReserveNextResultSet()
        => _nextResultSet < _elements.Count
            ? _nextResultSet++
            : throw new InvalidOperationException(RelationalStrings.BatchQueryNoMoreResultSets(_elements.Count));

    // Enumerators read from the data reader shared by all result sets of the batch; once the reader has been advanced
    // to a later result set, an enumerator bound to an earlier one must not keep reading (it would shape the rows of
    // the wrong result set). A later result set that has been requested but not read yet invalidates it just the same,
    // so that what an enumerator may do does not depend on when a lazy enumerable happens to be enumerated.
    private void EnsureCurrentResultSet(int index)
    {
        CheckDisposed();

        if (_readerResultSet != index || _nextResultSet != index + 1)
        {
            throw new InvalidOperationException(RelationalStrings.BatchQueryResultSetInvalidated);
        }
    }

    private void Position(int index)
    {
        if (_readerResultSet > index)
        {
            throw new InvalidOperationException(RelationalStrings.BatchQueryResultSetInvalidated);
        }

        while (_readerResultSet < index)
        {
            if (!_dataReader.NextResult())
            {
                throw new InvalidOperationException(RelationalStrings.BatchQueryNoMoreResultSets(_elements.Count));
            }

            _readerResultSet++;
        }
    }

    private async Task PositionAsync(int index, CancellationToken cancellationToken)
    {
        if (_readerResultSet > index)
        {
            throw new InvalidOperationException(RelationalStrings.BatchQueryResultSetInvalidated);
        }

        while (_readerResultSet < index)
        {
            if (!await _dataReader.NextResultAsync(cancellationToken).ConfigureAwait(false))
            {
                throw new InvalidOperationException(RelationalStrings.BatchQueryNoMoreResultSets(_elements.Count));
            }

            _readerResultSet++;
        }
    }

    private void CheckDisposed()
        => ObjectDisposedException.ThrowIf(_disposed, this);

    /// <summary>
    ///     Releases the underlying data reader and command, allowing the connection to be released.
    /// </summary>
    public virtual void Dispose()
    {
        if (!_disposed)
        {
            _disposed = true;
            _dataReader.Dispose();
        }

        GC.SuppressFinalize(this);
    }

    /// <summary>
    ///     Asynchronously releases the underlying data reader and command, allowing the connection to be released.
    /// </summary>
    /// <returns>A task that represents the asynchronous dispose operation.</returns>
    public virtual async ValueTask DisposeAsync()
    {
        if (!_disposed)
        {
            _disposed = true;
            await _dataReader.DisposeAsync().ConfigureAwait(false);
        }

        GC.SuppressFinalize(this);
    }

    private sealed class SingleUseEnumerable<T>(
        BatchResultsReader reader,
        RelationalBatchElement element,
        int index) : IEnumerable<T>
    {
        private bool _used;

        public IEnumerator<T> GetEnumerator()
        {
            if (_used)
            {
                throw new InvalidOperationException(CoreStrings.EnumerableResetNotSupported);
            }

            _used = true;

            reader.CheckDisposed();

            using var _ = reader._concurrencyDetector?.EnterCriticalSection();

            return reader.CreateEnumerator<T>(element, index);
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
            => GetEnumerator();
    }

    private sealed class BoundEnumerator<T>(BatchResultsReader reader, int index, IEnumerator<T> enumerator) : IEnumerator<T>
    {
        public T Current
            => enumerator.Current;

        object? System.Collections.IEnumerator.Current
            => Current;

        public bool MoveNext()
        {
            reader.EnsureCurrentResultSet(index);

            return enumerator.MoveNext();
        }

        public void Reset()
            => enumerator.Reset();

        public void Dispose()
            => enumerator.Dispose();
    }

    private sealed class BoundAsyncEnumerator<T>(BatchResultsReader reader, int index, IAsyncEnumerator<T> enumerator)
        : IAsyncEnumerator<T>
    {
        public T Current
            => enumerator.Current;

        public ValueTask<bool> MoveNextAsync()
        {
            reader.EnsureCurrentResultSet(index);

            return enumerator.MoveNextAsync();
        }

        public ValueTask DisposeAsync()
            => enumerator.DisposeAsync();
    }

    private sealed class SingleUseAsyncEnumerable<T>(
        BatchResultsReader reader,
        RelationalBatchElement element,
        int index) : IAsyncEnumerable<T>
    {
        private bool _used;

        public async IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default)
        {
            if (_used)
            {
                throw new InvalidOperationException(CoreStrings.EnumerableResetNotSupported);
            }

            _used = true;

            reader.CheckDisposed();

            var effectiveCancellationToken = cancellationToken == default ? reader._cancellationToken : cancellationToken;
            var enumerator = element.MaterializeResultSetAsync<T>(reader._dataReader, effectiveCancellationToken);
            await using var _ = enumerator.ConfigureAwait(false);

            using (reader._concurrencyDetector?.EnterCriticalSection())
            {
                await reader.PositionAsync(index, effectiveCancellationToken).ConfigureAwait(false);
            }

            while (true)
            {
                reader.EnsureCurrentResultSet(index);

                if (!await enumerator.MoveNextAsync().ConfigureAwait(false))
                {
                    yield break;
                }

                yield return enumerator.Current;
            }
        }
    }
}
