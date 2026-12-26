// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Query.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
/// <remarks>
///     Reads a projected value as the database returned it, without the type mapping's value converter. Identifiers are compared on the
///     client to tell rows apart as the database did; through a converter, the same database value can materialize as instances that the
///     model type's comparer doesn't consider equal (a class without Equals compares by reference), or as different values altogether (a
///     write converter that isn't deterministic), so a converted identifier is read and compared as its provider value instead.
///     Never survives shaper processing.
/// </remarks>
public sealed class ProviderValueProjectionBindingExpression : Expression, IPrintableExpression
{
    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public ProviderValueProjectionBindingExpression(ProjectionBindingExpression projectionBinding, RelationalTypeMapping typeMapping)
    {
        ProjectionBinding = projectionBinding;
        TypeMapping = typeMapping;
        Type = typeMapping.Converter!.ProviderClrType.MakeNullable();
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    /// <remarks>
    ///     The binding to the projected column, read with its converter everywhere else.
    /// </remarks>
    public ProjectionBindingExpression ProjectionBinding { get; }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    /// <remarks>
    ///     The column's type mapping, whose converter the read skips.
    /// </remarks>
    public RelationalTypeMapping TypeMapping { get; }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public override Type Type { get; }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public override ExpressionType NodeType
        => ExpressionType.Extension;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitChildren(ExpressionVisitor visitor)
        => visitor.Visit(ProjectionBinding) is var projectionBinding && projectionBinding != ProjectionBinding
            ? new ProviderValueProjectionBindingExpression((ProjectionBindingExpression)projectionBinding, TypeMapping)
            : this;

    void IPrintableExpression.Print(ExpressionPrinter expressionPrinter)
    {
        expressionPrinter.Append("PROVIDER_VALUE(");
        expressionPrinter.Visit(ProjectionBinding);
        expressionPrinter.Append(")");
    }
}
