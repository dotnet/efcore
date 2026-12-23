// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Query.Internal;
using static System.Linq.Expressions.Expression;

namespace Microsoft.EntityFrameworkCore.Cosmos.Query.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public class CosmosQueryTranslationPostprocessor(
    QueryTranslationPostprocessorDependencies dependencies,
    ISqlExpressionFactory sqlExpressionFactory,
    CosmosQueryCompilationContext queryCompilationContext)
    : QueryTranslationPostprocessor(dependencies, queryCompilationContext)
{
    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public override Expression Process(Expression query)
    {
        query = base.Process(query);

        if (query is ShapedQueryExpression { QueryExpression: SelectExpression selectExpression })
        {
            selectExpression.ApplyProjection();
        }

        var afterValueConverterCompensation = new CosmosValueConverterCompensatingExpressionVisitor(sqlExpressionFactory).Visit(query);
        var afterAliases = queryCompilationContext.AliasManager.PostprocessAliases(afterValueConverterCompensation);
        if (queryCompilationContext.QueryTrackingBehavior != QueryTrackingBehavior.NoTracking
            && afterAliases is ShapedQueryExpression { QueryExpression: SelectExpression select })
        {
            afterAliases = new OwnedProjectionRewritingExpressionVisitor(select).Rewrite(
                (ShapedQueryExpression)afterAliases,
                queryCompilationContext.QueryTrackingBehavior == QueryTrackingBehavior.NoTrackingWithIdentityResolution);
        }

        var afterExtraction = new CosmosReadItemAndPartitionKeysExtractor().ExtractPartitionKeysAndId(
            queryCompilationContext, sqlExpressionFactory, afterAliases);

        return afterExtraction;
    }

    private sealed class OwnedProjectionRewritingExpressionVisitor(SelectExpression selectExpression)
        : ExpressionVisitor
    {
        private readonly List<ProjectionExpression> _projections = [];
        private readonly Dictionary<ProjectionMember, Expression> _projectionMapping = [];
        private readonly Dictionary<Expression, StructuralTypeShaperExpression> _owners = [];
        private readonly HashSet<ProjectionBindingExpression> _scalarProjections = [];
        private SelectExpression _rewrittenSelectExpression = null!;
        private bool _collecting = true;

        public ShapedQueryExpression Rewrite(ShapedQueryExpression query, bool identityResolution)
        {
            Visit(query.ShaperExpression);
            if (_owners.Count == 0 && (!identityResolution || _scalarProjections.Count == 0))
            {
                return query;
            }

            _collecting = false;
            _rewrittenSelectExpression = selectExpression.Update(
                [.. selectExpression.Sources], selectExpression.Predicate, _projections,
                [.. selectExpression.Orderings], selectExpression.Offset, selectExpression.Limit);

            if (identityResolution)
            {
                foreach (var projection in _scalarProjections)
                {
                    Visit(projection);
                }
            }

            var shaper = Visit(query.ShaperExpression);
            _rewrittenSelectExpression.ReplaceProjectionMapping(_projectionMapping);
            return query.Update(_rewrittenSelectExpression, shaper);
        }

        protected override Expression VisitExtension(Expression node)
        {
            if (_collecting)
            {
                if (node is StructuralTypeShaperExpression { ValueBufferExpression: ProjectionBindingExpression binding } shaper
                    && binding.QueryExpression == selectExpression
                    && GetProjection(binding).Expression is StructuralTypeProjectionExpression projection)
                {
                    _owners.TryAdd(projection.Object, shaper);
                    return node;
                }

                if (node is ProjectionBindingExpression scalarBinding
                    && scalarBinding.QueryExpression == selectExpression
                    && GetProjection(scalarBinding).Expression is ScalarAccessExpression)
                {
                    _scalarProjections.Add(scalarBinding);
                }

                return node is CollectionShaperExpression or ShapedQueryExpression ? node : base.VisitExtension(node);
            }

            switch (node)
            {
                case ShapedQueryExpression:
                    return node;

                case StructuralTypeShaperExpression
                {
                    StructuralType: IEntityType entityType,
                    ValueBufferExpression: ProjectionBindingExpression binding
                } when entityType.IsOwned()
                    && binding.QueryExpression == selectExpression
                    && GetProjection(binding).Expression is StructuralTypeProjectionExpression projection
                    && ReadFromOwner(projection.Object) is { } ownedReference:
                    return ownedReference;

                case CollectionShaperExpression
                {
                    Projection: ProjectionBindingExpression binding,
                    InnerShaper: StructuralTypeShaperExpression
                } collection
                    when binding.QueryExpression == selectExpression
                    && ReadFromOwner(GetProjection(binding).Expression, collection.Type) is { } ownedCollection:
                    return ownedCollection;

                case ProjectionBindingExpression binding when binding.QueryExpression == selectExpression:
                    var boundProjection = GetProjection(binding);
                    var index = _projections.IndexOf(boundProjection);
                    if (index < 0)
                    {
                        index = _projections.Count;
                        _projections.Add(boundProjection);
                    }

                    if (binding.ProjectionMember is { } member)
                    {
                        _projectionMapping[member] = Constant(index);
                        return new ProjectionBindingExpression(_rewrittenSelectExpression, member, binding.Type);
                    }

                    return new ProjectionBindingExpression(_rewrittenSelectExpression, index, binding.Type);
            }

            return base.VisitExtension(node);
        }

        private Expression? ReadFromOwner(Expression projection, Type? projectedType = null)
        {
            if (projection is StructuralTypeProjectionExpression structuralProjection)
            {
                projection = structuralProjection.Object;
            }

            var (owner, property) = projection switch
            {
                ObjectAccessExpression access => (access.Object, access.StructuralProperty),
                ObjectArrayAccessExpression access => (access.Object, access.StructuralProperty),
                _ => (null, null)
            };

            if (owner == null || property is not INavigation { ForeignKey.IsOwnership: true })
            {
                return null;
            }

            var ownerExpression = _owners.TryGetValue(owner, out var ownerShaper) ? Visit(ownerShaper) : ReadFromOwner(owner);
            if (ownerExpression == null)
            {
                return null;
            }

            var declaringType = property.DeclaringType.ClrType;
            if (!declaringType.IsAssignableFrom(ownerExpression.Type))
            {
                ownerExpression = TypeAs(ownerExpression, declaringType);
            }

            var memberAccess = ownerExpression.MakeMemberAccess(property.GetMemberInfo(forMaterialization: true, forSet: false));
            if (projectedType != null && !projectedType.IsAssignableFrom(memberAccess.Type))
            {
                return null;
            }

            var resultType = projectedType ?? property.ClrType;
            return Condition(
                Equal(ownerExpression, Default(ownerExpression.Type)),
                Default(resultType),
                Convert(memberAccess, resultType));
        }

        private ProjectionExpression GetProjection(ProjectionBindingExpression binding)
            => selectExpression.Projection[binding.ProjectionMember is { } member
                ? selectExpression.GetMappedProjection(member).GetConstantValue<int>()
                : binding.Index!.Value];
    }
}
