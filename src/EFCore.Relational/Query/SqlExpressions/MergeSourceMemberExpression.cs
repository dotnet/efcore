// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Diagnostics.CodeAnalysis;

namespace Microsoft.EntityFrameworkCore.Query.SqlExpressions;

/// <summary>
///     <para>
///         A placeholder in the template source row of a <see cref="MergeExpression" /> for a value read from each source row, possibly
///         through nested members (e.g. <c>s.Address.City</c>). Since the source rows are a query parameter, the template is expanded into
///         the actual rows when the query is executed.
///     </para>
///     <para>
///         This type is typically used by database providers (and other extensions). It is generally not used in application code.
///     </para>
/// </summary>
[Experimental(EFDiagnostics.ExecuteMergeExperimental)]
public sealed class MergeSourceMemberExpression : SqlExpression
{
    /// <summary>
    ///     Creates a new instance of the <see cref="MergeSourceMemberExpression" /> class.
    /// </summary>
    /// <param name="member">The member read from each source row.</param>
    /// <param name="type">The <see cref="System.Type" /> of the expression.</param>
    /// <param name="typeMapping">The <see cref="RelationalTypeMapping" /> associated with the expression.</param>
    public MergeSourceMemberExpression(MemberInfo member, Type type, RelationalTypeMapping? typeMapping)
        : this([member], type, typeMapping)
    {
    }

    /// <summary>
    ///     Creates a new instance of the <see cref="MergeSourceMemberExpression" /> class.
    /// </summary>
    /// <param name="members">The chain of members read from each source row, starting with a member of the source row itself.</param>
    /// <param name="type">The <see cref="System.Type" /> of the expression.</param>
    /// <param name="typeMapping">The <see cref="RelationalTypeMapping" /> associated with the expression.</param>
    public MergeSourceMemberExpression(IReadOnlyList<MemberInfo> members, Type type, RelationalTypeMapping? typeMapping)
        : base(type.UnwrapNullableType(), typeMapping)
    {
        Check.NotEmpty(members);

        Members = members;
    }

    /// <summary>
    ///     The chain of members read from each source row, starting with a member of the source row itself.
    /// </summary>
    public IReadOnlyList<MemberInfo> Members { get; }

    /// <summary>
    ///     The CLR type of the value read from each source row.
    /// </summary>
    public Type ValueType
        => Members[^1].GetMemberType();

    /// <summary>
    ///     Reads the value from the given source row. A <see langword="null" /> intermediate member yields <see langword="null" />, as
    ///     the equivalent SQL would.
    /// </summary>
    /// <param name="row">The source row.</param>
    /// <returns>The value.</returns>
    public object? GetValue(object? row)
    {
        var value = row;
        foreach (var member in Members)
        {
            if (value is null)
            {
                return null;
            }

            value = member switch
            {
                PropertyInfo property => property.GetValue(value),
                FieldInfo field => field.GetValue(value),
                _ => throw new UnreachableException()
            };
        }

        return value;
    }

    /// <summary>
    ///     Applies supplied type mapping to this expression.
    /// </summary>
    /// <param name="typeMapping">A relational type mapping to apply.</param>
    /// <returns>A new expression which has supplied type mapping.</returns>
    public MergeSourceMemberExpression ApplyTypeMapping(RelationalTypeMapping? typeMapping)
        => new(Members, Type, typeMapping);

    /// <inheritdoc />
    protected override Expression VisitChildren(ExpressionVisitor visitor)
        => this;

    /// <inheritdoc />
    public override Expression Quote()
        => throw new NotSupportedException(RelationalStrings.ExecuteMergeNotSupportedInPrecompiledQueries);

    /// <inheritdoc />
    protected override void Print(ExpressionPrinter expressionPrinter)
        => expressionPrinter.Append($"source.{string.Join(".", Members.Select(m => m.Name))}");

    /// <inheritdoc />
    public override bool Equals(object? obj)
        => obj != null
            && (ReferenceEquals(this, obj)
                || (obj is MergeSourceMemberExpression mergeSourceMemberExpression
                    && Equals(mergeSourceMemberExpression)));

    private bool Equals(MergeSourceMemberExpression mergeSourceMemberExpression)
        => base.Equals(mergeSourceMemberExpression)
            && Members.SequenceEqual(mergeSourceMemberExpression.Members);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(base.GetHashCode());
        foreach (var member in Members)
        {
            hash.Add(member);
        }

        return hash.ToHashCode();
    }
}
