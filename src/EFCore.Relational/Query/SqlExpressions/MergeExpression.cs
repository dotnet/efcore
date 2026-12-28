// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Diagnostics.CodeAnalysis;

namespace Microsoft.EntityFrameworkCore.Query.SqlExpressions;

/// <summary>
///     <para>
///         An expression that represents a MERGE (upsert) operation in a SQL tree: rows of a source table are matched against a target
///         table, updating the matched target rows and inserting the unmatched source rows.
///     </para>
///     <para>
///         This type is typically used by database providers (and other extensions). It is generally not used in application code.
///     </para>
/// </summary>
[DebuggerDisplay("{Microsoft.EntityFrameworkCore.Query.ExpressionPrinter.Print(this), nq}")]
[Experimental(EFDiagnostics.ExecuteMergeExperimental)]
public sealed class MergeExpression : Expression, IRelationalQuotableExpression, IPrintableExpression
{
    /// <summary>
    ///     Creates a new instance of the <see cref="MergeExpression" /> class.
    /// </summary>
    /// <param name="table">The target table being merged into.</param>
    /// <param name="source">The table of source rows to merge.</param>
    /// <param name="match">The target columns that determine whether a source row matches a target row, each with its source value.</param>
    /// <param name="whenMatched">The setters applied to matched rows, or <see langword="null" /> to leave matched rows unchanged.</param>
    /// <param name="whenNotMatched">The setters that produce the row inserted for each unmatched source row.</param>
    /// <param name="returning">A projection returned for each affected row, or <see langword="null" /> when no results are returned.</param>
    /// <param name="returningShaper">The shaper that materializes each returned row, or <see langword="null" /> when no results are returned.</param>
    public MergeExpression(
        TableExpression table,
        TableExpressionBase source,
        IReadOnlyList<ColumnValueSetter> match,
        IReadOnlyList<ColumnValueSetter>? whenMatched,
        IReadOnlyList<ColumnValueSetter> whenNotMatched,
        IReadOnlyList<ProjectionExpression>? returning,
        LambdaExpression? returningShaper = null)
        : this(table, source, match, whenMatched, whenNotMatched, returning, returningShaper, new HashSet<string>())
    {
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public MergeExpression(
        TableExpression table,
        TableExpressionBase source,
        IReadOnlyList<ColumnValueSetter> match,
        IReadOnlyList<ColumnValueSetter>? whenMatched,
        IReadOnlyList<ColumnValueSetter> whenNotMatched,
        IReadOnlyList<ProjectionExpression>? returning,
        LambdaExpression? returningShaper,
        ISet<string> tags)
    {
        Table = table;
        Source = source;
        Match = match;
        WhenMatched = whenMatched;
        WhenNotMatched = whenNotMatched;
        Returning = returning;
        ReturningShaper = returningShaper;
        Tags = tags;
    }

    /// <summary>
    ///     The list of tags applied to this <see cref="MergeExpression" />.
    /// </summary>
    public ISet<string> Tags { get; }

    /// <summary>
    ///     The target table being merged into.
    /// </summary>
    public TableExpression Table { get; }

    /// <summary>
    ///     The table of source rows to merge, whose columns are referenced by the source values of <see cref="Match" />,
    ///     <see cref="WhenMatched" /> and <see cref="WhenNotMatched" />.
    /// </summary>
    public TableExpressionBase Source { get; }

    /// <summary>
    ///     The target columns that determine whether a source row matches an existing target row, each with the source value it's
    ///     matched on.
    /// </summary>
    public IReadOnlyList<ColumnValueSetter> Match { get; }

    /// <summary>
    ///     The setters applied to matched rows, or <see langword="null" /> to leave matched rows unchanged.
    /// </summary>
    public IReadOnlyList<ColumnValueSetter>? WhenMatched { get; }

    /// <summary>
    ///     The setters that produce the row inserted for each unmatched source row.
    /// </summary>
    public IReadOnlyList<ColumnValueSetter> WhenNotMatched { get; }

    /// <summary>
    ///     A projection returned for each affected row, or <see langword="null" /> when no results are returned.
    /// </summary>
    public IReadOnlyList<ProjectionExpression>? Returning { get; }

    /// <summary>
    ///     The shaper that materializes each returned row into the result type, or <see langword="null" /> when no results are returned.
    ///     This is a CLR materialization concern carried on the expression for the shaped-query compiler; it is not part of the SQL tree
    ///     and is not visited.
    /// </summary>
    public LambdaExpression? ReturningShaper { get; }

    /// <summary>
    ///     Applies a given set of tags.
    /// </summary>
    /// <param name="tags">A list of tags to apply.</param>
    public MergeExpression ApplyTags(ISet<string> tags)
        => new(Table, Source, Match, WhenMatched, WhenNotMatched, Returning, ReturningShaper, tags);

    /// <summary>
    ///     Creates a new expression that is like this one, but using the supplied children. If all of the children are the same, it will
    ///     return this expression.
    /// </summary>
    public MergeExpression Update(
        TableExpression table,
        TableExpressionBase source,
        IReadOnlyList<ColumnValueSetter> match,
        IReadOnlyList<ColumnValueSetter>? whenMatched,
        IReadOnlyList<ColumnValueSetter> whenNotMatched,
        IReadOnlyList<ProjectionExpression>? returning)
        => table == Table
            && source == Source
            && SetterListEquals(match, Match)
            && SetterListEquals(whenMatched, WhenMatched)
            && SetterListEquals(whenNotMatched, WhenNotMatched)
            && (returning == Returning
                || (returning is not null && Returning is not null && returning.SequenceEqual(Returning, ReferenceEqualityComparer.Instance)))
                ? this
                : new MergeExpression(table, source, match, whenMatched, whenNotMatched, returning, ReturningShaper, Tags);

    private static bool SetterListEquals(IReadOnlyList<ColumnValueSetter>? x, IReadOnlyList<ColumnValueSetter>? y)
        => ReferenceEquals(x, y)
            || (x is not null
                && y is not null
                && x.Count == y.Count
                && x.Zip(y).All(t => ReferenceEquals(t.First.Column, t.Second.Column) && ReferenceEquals(t.First.Value, t.Second.Value)));

    /// <inheritdoc />
    public override Type Type
        => Returning is null ? typeof(void) : typeof(object);

    /// <inheritdoc />
    public override ExpressionType NodeType
        => ExpressionType.Extension;

    /// <inheritdoc />
    protected override Expression VisitChildren(ExpressionVisitor visitor)
    {
        var table = (TableExpression)visitor.Visit(Table);
        var source = (TableExpressionBase)visitor.Visit(Source);
        var match = VisitSetters(visitor, Match);
        var whenMatched = WhenMatched is null ? null : VisitSetters(visitor, WhenMatched);
        var whenNotMatched = VisitSetters(visitor, WhenNotMatched);
        var returning = Returning?.Select(p => (ProjectionExpression)visitor.Visit(p)).ToArray();

        return Update(table, source, match, whenMatched, whenNotMatched, returning);

        static IReadOnlyList<ColumnValueSetter> VisitSetters(ExpressionVisitor visitor, IReadOnlyList<ColumnValueSetter> setters)
        {
            var visited = new ColumnValueSetter[setters.Count];
            for (var i = 0; i < setters.Count; i++)
            {
                visited[i] = new ColumnValueSetter(
                    (ColumnExpression)visitor.Visit(setters[i].Column),
                    (SqlExpression)visitor.Visit(setters[i].Value));
            }

            return visited;
        }
    }

    /// <inheritdoc />
    public Expression Quote()
        => throw new NotSupportedException(RelationalStrings.ExecuteMergeNotSupportedInPrecompiledQueries);

    /// <inheritdoc />
    public void Print(ExpressionPrinter expressionPrinter)
    {
        foreach (var tag in Tags)
        {
            expressionPrinter.AppendLine($"-- {tag}");
        }

        expressionPrinter.AppendLine($"MERGE INTO {Table.Name} AS {Table.Alias}");
        expressionPrinter.Append("USING ");
        expressionPrinter.Visit(Source);
        expressionPrinter.AppendLine();
        PrintSetters("ON", Match, " AND ");
        if (WhenMatched is not null)
        {
            PrintSetters("WHEN MATCHED UPDATE SET", WhenMatched, ", ");
        }

        PrintSetters("WHEN NOT MATCHED INSERT", WhenNotMatched, ", ");

        void PrintSetters(string clause, IReadOnlyList<ColumnValueSetter> setters, string separator)
        {
            expressionPrinter.Append(clause).Append(" ");
            for (var i = 0; i < setters.Count; i++)
            {
                if (i > 0)
                {
                    expressionPrinter.Append(separator);
                }

                expressionPrinter.Visit(setters[i].Column);
                expressionPrinter.Append(" = ");
                expressionPrinter.Visit(setters[i].Value);
            }

            expressionPrinter.AppendLine();
        }
    }

    /// <inheritdoc />
    public override bool Equals(object? obj)
        => obj is MergeExpression merge
            && (ReferenceEquals(this, merge)
                || (Table.Equals(merge.Table)
                    && Source.Equals(merge.Source)
                    && Match.SequenceEqual(merge.Match)
                    && (WhenMatched is null
                        ? merge.WhenMatched is null
                        : merge.WhenMatched is not null && WhenMatched.SequenceEqual(merge.WhenMatched))
                    && WhenNotMatched.SequenceEqual(merge.WhenNotMatched)
                    && (Returning is null
                        ? merge.Returning is null
                        : merge.Returning is not null && Returning.SequenceEqual(merge.Returning))));

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Table);
        hash.Add(Source);
        foreach (var setter in Match)
        {
            hash.Add(setter);
        }

        foreach (var setter in WhenMatched ?? [])
        {
            hash.Add(setter);
        }

        foreach (var setter in WhenNotMatched)
        {
            hash.Add(setter);
        }

        foreach (var projection in Returning ?? [])
        {
            hash.Add(projection);
        }

        return hash.ToHashCode();
    }
}
