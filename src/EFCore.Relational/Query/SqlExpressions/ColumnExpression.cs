// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Query.SqlExpressions;

/// <summary>
///     <para>
///         An expression that represents a column in a SQL tree.
///     </para>
///     <para>
///         This type is typically used by database providers (and other extensions). It is generally
///         not used in application code.
///     </para>
/// </summary>
[DebuggerDisplay("{TableAlias}.{Name}")]
public class ColumnExpression : SqlExpression
{
    private static ConstructorInfo? _quotingConstructor;
    private static MethodInfo? _withJsonResultMethod;

    /// <summary>
    ///     Creates a new instance of the <see cref="ColumnExpression" /> class.
    /// </summary>
    /// <param name="name">The name of the column.</param>
    /// <param name="tableAlias">The alias of the table to which this column refers.</param>
    /// <param name="type">The <see cref="System.Type" /> of the expression.</param>
    /// <param name="typeMapping">The <see cref="RelationalTypeMapping" /> associated with the expression.</param>
    /// <param name="nullable">Whether this expression represents a nullable column.</param>
    public ColumnExpression(
        string name,
        string tableAlias,
        Type type,
        RelationalTypeMapping? typeMapping,
        bool nullable)
        : this(name, tableAlias, column: null, type, typeMapping, nullable)
    {
    }

    /// <summary>
    ///     Creates a new instance of the <see cref="ColumnExpression" /> class.
    /// </summary>
    /// <param name="name">The name of the column.</param>
    /// <param name="tableAlias">The alias of the table to which this column refers.</param>
    /// <param name="column">An optional <see cref="IColumnBase" /> associated with this column expression.</param>
    /// <param name="type">The <see cref="System.Type" /> of the expression.</param>
    /// <param name="typeMapping">The <see cref="RelationalTypeMapping" /> associated with the expression.</param>
    /// <param name="nullable">Whether this expression represents a nullable column.</param>
    public ColumnExpression(
        string name,
        string tableAlias,
        IColumnBase? column,
        Type type,
        RelationalTypeMapping? typeMapping,
        bool nullable)
        : this(name, tableAlias, column, type, typeMapping, nullable, jsonResult: false)
    {
    }

    private ColumnExpression(
        string name,
        string tableAlias,
        IColumnBase? column,
        Type type,
        RelationalTypeMapping? typeMapping,
        bool nullable,
        bool jsonResult)
        : base(type, typeMapping)
    {
        Name = name;
        TableAlias = tableAlias;
        Column = column;
        IsNullable = nullable;
        HasJsonResult = jsonResult;
    }

    /// <summary>
    ///     The name of the column.
    /// </summary>
    public virtual string Name { get; }

    /// <summary>
    ///     The alias of the table from which column is being referenced.
    /// </summary>
    public virtual string TableAlias { get; }

    /// <summary>
    ///     The bool value indicating if this column can have null values.
    /// </summary>
    public virtual bool IsNullable { get; }

    /// <summary>
    ///     The <see cref="IColumnBase" /> associated with this column expression.
    /// </summary>
    public virtual IColumnBase? Column { get; }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public virtual bool HasJsonResult { get; }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public virtual ColumnExpression WithJsonResult(bool jsonResult)
        => jsonResult == HasJsonResult
            ? this
            : new ColumnExpression(Name, TableAlias, Column, Type, TypeMapping, IsNullable, jsonResult);

    /// <inheritdoc />
    protected override Expression VisitChildren(ExpressionVisitor visitor)
        => this;

    /// <summary>
    ///     Makes this column nullable.
    /// </summary>
    /// <returns>A new expression which has <see cref="IsNullable" /> property set to true.</returns>
    public virtual ColumnExpression MakeNullable()
        => IsNullable ? this : new ColumnExpression(Name, TableAlias, Column, Type, TypeMapping, true, HasJsonResult);

    /// <summary>
    ///     Applies supplied type mapping to this expression.
    /// </summary>
    /// <param name="typeMapping">A relational type mapping to apply.</param>
    /// <returns>A new expression which has supplied type mapping.</returns>
    public virtual SqlExpression ApplyTypeMapping(RelationalTypeMapping? typeMapping)
        => new ColumnExpression(Name, TableAlias, Column, Type, typeMapping, IsNullable, HasJsonResult);

    /// <inheritdoc />
    public override Expression Quote()
    {
        var column = New(
            _quotingConstructor ??= typeof(ColumnExpression).GetConstructor(
                [typeof(string), typeof(string), typeof(Type), typeof(RelationalTypeMapping), typeof(bool)])!,
            Constant(Name),
            Constant(TableAlias),
            Constant(Type),
            RelationalExpressionQuotingUtilities.QuoteTypeMapping(TypeMapping),
            Constant(IsNullable));

        return HasJsonResult
            ? Call(
                column,
                _withJsonResultMethod ??= typeof(ColumnExpression).GetMethod(nameof(WithJsonResult), [typeof(bool)])!,
                Constant(true))
            : column;
    }

    /// <inheritdoc />
    protected override void Print(ExpressionPrinter expressionPrinter)
        => expressionPrinter.Append(TableAlias).Append(".").Append(Name);

    /// <inheritdoc />
    public override string ToString()
        => $"{TableAlias}.{Name}";

    /// <inheritdoc />
    public override bool Equals(object? obj)
        => obj != null
            && (ReferenceEquals(this, obj)
                || (obj is ColumnExpression columnExpression
                    && Equals(columnExpression)));

    private bool Equals(ColumnExpression columnExpression)
        => base.Equals(columnExpression)
            && Name == columnExpression.Name
            && TableAlias == columnExpression.TableAlias
            && IsNullable == columnExpression.IsNullable
            && HasJsonResult == columnExpression.HasJsonResult;

    /// <inheritdoc />
    public override int GetHashCode()
        => HashCode.Combine(base.GetHashCode(), Name, TableAlias, IsNullable, HasJsonResult);
}
