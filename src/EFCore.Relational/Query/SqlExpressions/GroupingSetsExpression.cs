// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Query.SqlExpressions;

/// <summary>
///     <para>
///         An expression that represents a <c>GROUPING SETS</c> specification in the <c>GROUP BY</c> clause of a SQL SELECT.
///     </para>
///     <para>
///         This type is typically used by database providers (and other extensions). It is generally
///         not used in application code.
///     </para>
/// </summary>
public class GroupingSetsExpression : SqlExpression
{
    private static ConstructorInfo? _quotingConstructor;

    /// <summary>
    ///     Creates a new instance of the <see cref="GroupingSetsExpression" /> class.
    /// </summary>
    /// <param name="sets">The grouping sets; each one is the list of expressions that the set groups by, and can be empty.</param>
    public GroupingSetsExpression(IReadOnlyList<IReadOnlyList<SqlExpression>> sets)
        : base(typeof(object), GroupingSetsTypeMapping.Default)
    {
        Check.NotEmpty(sets);

        Sets = sets;
    }

    /// <summary>
    ///     The grouping sets. Each one is the list of expressions that the set groups by, and can be empty.
    /// </summary>
    public virtual IReadOnlyList<IReadOnlyList<SqlExpression>> Sets { get; }

    /// <inheritdoc />
    protected override Expression VisitChildren(ExpressionVisitor visitor)
    {
        IReadOnlyList<SqlExpression>[]? newSets = null;

        for (var i = 0; i < Sets.Count; i++)
        {
            var set = Sets[i];
            var newSet = visitor.VisitAndConvert(set);
            if (!ReferenceEquals(newSet, set) && newSets is null)
            {
                newSets = new IReadOnlyList<SqlExpression>[Sets.Count];
                for (var j = 0; j < i; j++)
                {
                    newSets[j] = Sets[j];
                }
            }

            newSets?[i] = newSet;
        }

        return newSets is null ? this : new GroupingSetsExpression(newSets);
    }

    /// <inheritdoc />
    public override Expression Quote()
        => New(
            _quotingConstructor ??= typeof(GroupingSetsExpression).GetConstructor([typeof(IReadOnlyList<IReadOnlyList<SqlExpression>>)])!,
            NewArrayInit(
                typeof(IReadOnlyList<SqlExpression>),
                Sets.Select(s => NewArrayInit(typeof(SqlExpression), s.Select(e => e.Quote())))));

    /// <inheritdoc />
    protected override void Print(ExpressionPrinter expressionPrinter)
    {
        expressionPrinter.Append("GROUPING SETS (");

        for (var i = 0; i < Sets.Count; i++)
        {
            if (i > 0)
            {
                expressionPrinter.Append(", ");
            }

            expressionPrinter.Append("(");
            expressionPrinter.VisitCollection(Sets[i]);
            expressionPrinter.Append(")");
        }

        expressionPrinter.Append(")");
    }

    /// <inheritdoc />
    public override bool Equals(object? obj)
        => obj is GroupingSetsExpression other
            && (ReferenceEquals(this, other)
                || (base.Equals(other)
                    && Sets.Count == other.Sets.Count
                    && Sets.Zip(other.Sets, (x, y) => x.SequenceEqual(y)).All(e => e)));

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hashCode = new HashCode();
        hashCode.Add(base.GetHashCode());

        foreach (var set in Sets)
        {
            hashCode.Add(set.Count);

            foreach (var expression in set)
            {
                hashCode.Add(expression);
            }
        }

        return hashCode.ToHashCode();
    }

    // A grouping specification has no value, but every node in the SQL tree is required to have a type mapping.
    private sealed class GroupingSetsTypeMapping : RelationalTypeMapping
    {
        public static GroupingSetsTypeMapping Default { get; } = new();

        private GroupingSetsTypeMapping()
            : base("", typeof(object))
        {
        }

        protected override RelationalTypeMapping Clone(RelationalTypeMappingParameters parameters)
            => this;
    }
}
