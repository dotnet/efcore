// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace Microsoft.EntityFrameworkCore.Query;

/// <summary>
///     <para>
///         The primary data structure representing the state/components used during relational query compilation.
///     </para>
///     <para>
///         This type is typically used by database providers (and other extensions). It is generally
///         not used in application code.
///     </para>
/// </summary>
public class RelationalQueryCompilationContext : QueryCompilationContext
{
    // The map behind each list of provider values that the query has as a runtime parameter, by the name of the parameter.
    internal Dictionary<string, ProviderValueMapFormat> ProviderValueLists { get; } = [];

    // The whole query as it is before translation.
    internal Expression? RootExpression { get; set; }

    // The names of the parameters of the whole query, including the parts that have not been translated yet. A runtime parameter
    // whose name is made from the name of another parameter must not get one of these.
    internal IReadOnlySet<string> QueryParameterNames
    {
        get
        {
            if (field is null)
            {
                var names = new HashSet<string>();
                new ParameterNameCollectingExpressionVisitor(names).Visit(RootExpression);
                field = names;
            }

            return field;
        }
    }

    /// <summary>
    ///     Creates a new instance of the <see cref="RelationalQueryCompilationContext" /> class.
    /// </summary>
    /// <param name="dependencies">Parameter object containing dependencies for this class.</param>
    /// <param name="relationalDependencies">Parameter object containing relational dependencies for this class.</param>
    /// <param name="async">A bool value indicating whether it is for async query.</param>
    public RelationalQueryCompilationContext(
        QueryCompilationContextDependencies dependencies,
        RelationalQueryCompilationContextDependencies relationalDependencies,
        bool async)
        : this(dependencies, relationalDependencies, async, precompiling: false)
    {
    }

    /// <summary>
    ///     Creates a new instance of the <see cref="RelationalQueryCompilationContext" /> class.
    /// </summary>
    /// <param name="dependencies">Parameter object containing dependencies for this class.</param>
    /// <param name="relationalDependencies">Parameter object containing relational dependencies for this class.</param>
    /// <param name="async">A bool value indicating whether it is for async query.</param>
    /// <param name="precompiling">Indicates whether the query is being precompiled.</param>
    [Experimental(EFDiagnostics.PrecompiledQueryExperimental)]
    public RelationalQueryCompilationContext(
        QueryCompilationContextDependencies dependencies,
        RelationalQueryCompilationContextDependencies relationalDependencies,
        bool async,
        bool precompiling)
        : base(dependencies, async, precompiling)
    {
        RelationalDependencies = relationalDependencies;

        var relationalOptions = RelationalOptionsExtension.Extract(ContextOptions);
        QuerySplittingBehavior = relationalOptions.QuerySplittingBehavior;
#pragma warning disable EF9001 // Window function support is experimental
        UseWindowFunctionAggregates = relationalOptions.UseWindowFunctionAggregates;
#pragma warning restore EF9001
        SqlAliasManager = relationalDependencies.SqlAliasManagerFactory.Create();
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public virtual bool? IsMinMaxBy { get; set; }

    /// <summary>
    ///     Relational provider-specific dependencies for this service.
    /// </summary>
    protected virtual RelationalQueryCompilationContextDependencies RelationalDependencies { get; }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public virtual DbContext Context
        => Dependencies.Context;

    /// <summary>
    ///     A value indicating the <see cref="EntityFrameworkCore.QuerySplittingBehavior" /> configured for the query.
    ///     If no value has been configured then <see cref="Microsoft.EntityFrameworkCore.QuerySplittingBehavior.SingleQuery" />
    ///     will be used.
    /// </summary>
    public virtual QuerySplittingBehavior? QuerySplittingBehavior { get; internal set; }

    /// <summary>
    ///     A value indicating whether aggregates projected alongside the elements of a grouping are translated as window functions.
    /// </summary>
    /// <remarks>
    ///     See <see cref="RelationalOptionsExtension.UseWindowFunctionAggregates" />.
    /// </remarks>
    [Experimental(EFDiagnostics.ExperimentalApi)]
    public virtual bool UseWindowFunctionAggregates { get; }

    /// <summary>
    ///     A manager for SQL aliases, capable of generate uniquified table aliases.
    /// </summary>
    public virtual SqlAliasManager SqlAliasManager { get; }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    /// <remarks>
    ///     The SelectExpressions that SQL currently being translated may be placed into, outermost first, or null where the caller
    ///     translating didn't say which query its result goes into. Shared by the SQL translators of the query and all its subqueries,
    ///     so that an aggregate over a grouping can tell which query SQL will evaluate it in (#27130).
    /// </remarks>
    [EntityFrameworkInternal]
    public virtual List<SelectExpression?> TranslationScopes { get; } = [];

    private sealed class ParameterNameCollectingExpressionVisitor(HashSet<string> parameterNames) : ExpressionVisitor
    {
        protected override Expression VisitExtension(Expression node)
        {
            if (node is QueryParameterExpression parameter)
            {
                parameterNames.Add(parameter.Name);
                return parameter;
            }

            return base.VisitExtension(node);
        }
    }
}
