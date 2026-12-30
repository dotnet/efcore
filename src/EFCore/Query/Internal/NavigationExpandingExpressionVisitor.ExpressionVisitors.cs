// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Internal;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using ExpressionExtensions = Microsoft.EntityFrameworkCore.Infrastructure.ExpressionExtensions;

namespace Microsoft.EntityFrameworkCore.Query.Internal;

public partial class NavigationExpandingExpressionVisitor
{
    /// <summary>
    ///     Expands navigations in the given tree for given source.
    ///     Optionally also expands navigations for includes.
    /// </summary>
    private class ExpandingExpressionVisitor(
        NavigationExpandingExpressionVisitor navigationExpandingExpressionVisitor,
        NavigationExpansionExpression source,
        INavigationExpansionExtensibilityHelper extensibilityHelper,
        // Non-null only for the aggregate selectors of a lifted GroupBy, where dropping a source row would
        // remove it - and possibly its whole group - from the grouping (#38965). Deliberately not carried
        // into the nested expansions this one triggers (a joined principal's own query filter, a subquery
        // in the selector): those keep the row-removing inner join they are defined with.
        FilteredPrincipalRelaxation? relaxation = null)
        : ExpressionVisitor
    {
        public Expression Expand(Expression expression, bool applyIncludes = false)
        {
            expression = Visit(expression);
            if (applyIncludes)
            {
                expression = new IncludeExpandingExpressionVisitor(navigationExpandingExpressionVisitor, source, extensibilityHelper)
                    .Visit(expression);
            }

            return expression;
        }

        protected IModel Model { get; } = navigationExpandingExpressionVisitor._queryCompilationContext.Model;

        protected override Expression VisitExtension(Expression node)
            => node switch
            {
                NavigationExpansionExpression or NavigationTreeExpression => node,
                _ => base.VisitExtension(node),
            };

        protected override Expression VisitMember(MemberExpression node)
        {
            var innerExpression = Visit(node.Expression);
            return TryExpandRelationship(innerExpression, MemberIdentity.Create(node.Member), node)
                ?? node.Update(innerExpression);
        }

        protected override Expression VisitMethodCall(MethodCallExpression node)
        {
            if (node.TryGetEFPropertyArguments(out var source, out var navigationName))
            {
                source = Visit(source);
                return TryExpandRelationship(source, MemberIdentity.Create(navigationName), node)
                    ?? node.Update(null, [source, node.Arguments[1]]);
            }

            if (node.TryGetIndexerArguments(Model, out source, out navigationName))
            {
                source = Visit(source);
                return TryExpandRelationship(source, MemberIdentity.Create(navigationName), node)
                    ?? node.Update(source, [node.Arguments[0]]);
            }

            return base.VisitMethodCall(node);
        }

        private Expression? TryExpandRelationship(Expression? root, MemberIdentity memberIdentity, Expression originalExpression)
        {
            if (root == null)
            {
                return null;
            }

            var innerExpression = root.UnwrapTypeConversion(out var convertedType);
            var structuralTypeReference = UnwrapStructuralTypeReference(innerExpression);

            ITypeBase structuralType;

            switch (structuralTypeReference)
            {
                case EntityReference { EntityType: var entityType } entityReference:
                    if (convertedType != null)
                    {
                        entityType = entityType.GetAllBaseTypes().Concat(entityType.GetDerivedTypesInclusive())
                            .FirstOrDefault(et => et.ClrType == convertedType);
                        if (entityType == null)
                        {
                            return null;
                        }
                    }

                    // Attempt to bind navigations; these are only relevant to entity types
                    var navigation = memberIdentity.MemberInfo is not null
                        ? entityType.FindNavigation(memberIdentity.MemberInfo)
                        : memberIdentity.Name is not null
                            ? entityType.FindNavigation(memberIdentity.Name)
                            : null;
                    if (navigation is not null)
                    {
                        return ExpandNavigation(root, entityReference, navigation, convertedType is not null);
                    }

                    var skipNavigation = memberIdentity.MemberInfo is not null
                        ? entityType.FindSkipNavigation(memberIdentity.MemberInfo)
                        : memberIdentity.Name is not null
                            ? entityType.FindSkipNavigation(memberIdentity.Name)
                            : null;
                    if (skipNavigation is not null)
                    {
                        return ExpandSkipNavigation(root, entityReference, skipNavigation, convertedType is not null);
                    }

                    structuralType = entityType;
                    break;

                case ComplexTypeReference { ComplexType: var complexType }:
                    structuralType = complexType;
                    break;

                default:
                    return null;
            }

            // Attempt to bind complex and primitive collection properties; these are common to both entity and complex types
            var complexProperty = memberIdentity.MemberInfo != null
                ? structuralType.FindComplexProperty(memberIdentity.MemberInfo)
                : memberIdentity.Name is not null
                    ? structuralType.FindComplexProperty(memberIdentity.Name)
                    : null;
            if (complexProperty is not null)
            {
                return new ComplexPropertyReference(root, complexProperty, originalExpression);
            }

            var property = memberIdentity.MemberInfo != null
                ? structuralType.FindProperty(memberIdentity.MemberInfo)
                : memberIdentity.Name is not null
                    ? structuralType.FindProperty(memberIdentity.Name)
                    : null;
            return property?.IsPrimitiveCollection == true ? new PrimitiveCollectionReference(root, property) : (Expression?)null;
        }

        protected Expression ExpandNavigation(
            Expression root,
            EntityReference entityReference,
            INavigation navigation,
            bool derivedTypeConversion)
        {
            var targetType = navigation.TargetEntityType;
            if (targetType.IsOwned())
            {
                if (entityReference.ForeignKeyExpansionMap.TryGetValue(
                        (navigation.ForeignKey, navigation.IsOnDependent), out var ownedExpansion))
                {
                    if (ownedExpansion is OwnedNavigationReference navigationReference && entityReference.IncludePaths.TryGetValue(navigation, out var entityReferenceIncludePath))
                    {
                        navigationReference.EntityReference.IncludePaths.Merge(entityReferenceIncludePath);
                    }
                    return ownedExpansion;
                }

                // make sure that we can actually expand this navigation (later)
                extensibilityHelper.ValidateQueryRootCreation(targetType, entityReference.EntityQueryRootExpression);

                var ownedEntityReference = new EntityReference(targetType, entityReference.EntityQueryRootExpression);
                navigationExpandingExpressionVisitor.PopulateEagerLoadedNavigations(ownedEntityReference.IncludePaths);
                ownedEntityReference.MarkAsOptional();
                if (entityReference.IncludePaths.TryGetValue(navigation, out var includePath))
                {
                    ownedEntityReference.IncludePaths.Merge(includePath);
                }

                ownedExpansion = new OwnedNavigationReference(root, navigation, ownedEntityReference);
                if (navigation.IsCollection)
                {
                    var elementType = ownedExpansion.Type.GetSequenceType();
                    var subquery = Expression.Call(
                        QueryableMethods.AsQueryable.MakeGenericMethod(elementType),
                        ownedExpansion);

                    return new MaterializeCollectionNavigationExpression(subquery, navigation);
                }

                entityReference.ForeignKeyExpansionMap[(navigation.ForeignKey, navigation.IsOnDependent)] = ownedExpansion;
                return ownedExpansion;
            }

            var expansion = ExpandForeignKey(
                root, entityReference, navigation.ForeignKey, navigation.IsOnDependent, derivedTypeConversion);

            return navigation.IsCollection
                ? new MaterializeCollectionNavigationExpression(expansion, navigation)
                : expansion;
        }

        protected Expression ExpandSkipNavigation(
            Expression root,
            EntityReference entityReference,
            ISkipNavigation navigation,
            bool derivedTypeConversion)
        {
            var inverseNavigation = navigation.Inverse;
            var includeTree = entityReference.IncludePaths.GetValueOrDefault(navigation);

            var primaryExpansion = ExpandForeignKey(
                root,
                entityReference,
                navigation.ForeignKey,
                navigation.IsOnDependent,
                derivedTypeConversion);
            Expression secondaryExpansion;

            if (navigation.ForeignKey.IsUnique
                || navigation.IsOnDependent)
            {
                // First pseudo-navigation is a reference
                // ExpandFK handles both collection & reference navigation for second pseudo-navigation
                // Value known to be non-null
                secondaryExpansion = ExpandForeignKey(
                    primaryExpansion, UnwrapEntityReference(primaryExpansion)!, inverseNavigation.ForeignKey,
                    !inverseNavigation.IsOnDependent, derivedTypeConversion: false);
            }
            else
            {
                var secondaryForeignKey = inverseNavigation.ForeignKey;
                // First pseudo-navigation is a collection
                if (secondaryForeignKey.IsUnique
                    || !inverseNavigation.IsOnDependent)
                {
                    // Second pseudo-navigation is a reference
                    var secondTargetType = navigation.TargetEntityType;
                    // we can use the entity reference here. If the join entity wasn't temporal,
                    // the query root creation validator would have thrown the exception when it was being created
                    extensibilityHelper.ValidateQueryRootCreation(secondTargetType, entityReference.EntityQueryRootExpression);
                    var innerQueryable = extensibilityHelper.CreateQueryRoot(secondTargetType, entityReference.EntityQueryRootExpression);
                    var innerSource = (NavigationExpansionExpression)navigationExpandingExpressionVisitor.Visit(innerQueryable);

                    if (includeTree != null)
                    {
                        // Value known to be non-null
                        UnwrapEntityReference(innerSource.PendingSelector)!.IncludePaths.Merge(includeTree);
                    }

                    var sourceElementType = primaryExpansion.Type.GetSequenceType();
                    var outerKeyParameter = Expression.Parameter(sourceElementType);
                    var outerKey = outerKeyParameter.CreateKeyValuesExpression(
                        !inverseNavigation.IsOnDependent
                            ? secondaryForeignKey.Properties
                            : secondaryForeignKey.PrincipalKey.Properties,
                        makeNullable: true);
                    var outerKeySelector = Expression.Lambda(outerKey, outerKeyParameter);

                    var innerSourceElementType = innerSource.Type.GetSequenceType();
                    var innerKeyParameter = Expression.Parameter(innerSourceElementType);
                    var innerKey = innerKeyParameter.CreateKeyValuesExpression(
                        !inverseNavigation.IsOnDependent
                            ? secondaryForeignKey.PrincipalKey.Properties
                            : secondaryForeignKey.Properties,
                        makeNullable: true);
                    var innerKeySelector = Expression.Lambda(innerKey, innerKeyParameter);

                    var resultSelector = Expression.Lambda(innerKeyParameter, outerKeyParameter, innerKeyParameter);

                    var innerJoin = !inverseNavigation.IsOnDependent
                        && secondaryForeignKey.IsEffectivelyRequired();

                    secondaryExpansion = Expression.Call(
                        (innerJoin
                            ? QueryableMethods.Join
                            : QueryableMethods.LeftJoin).MakeGenericMethod(
                            sourceElementType, innerSourceElementType,
                            outerKeySelector.ReturnType,
                            resultSelector.ReturnType),
                        primaryExpansion,
                        innerSource,
                        Expression.Quote(outerKeySelector),
                        Expression.Quote(innerKeySelector),
                        Expression.Quote(resultSelector));
                }
                else
                {
                    // Second pseudo-navigation is a collection
                    var secondTargetType = navigation.TargetEntityType;

                    extensibilityHelper.ValidateQueryRootCreation(secondTargetType, entityReference.EntityQueryRootExpression);
                    var innerQueryable = extensibilityHelper.CreateQueryRoot(secondTargetType, entityReference.EntityQueryRootExpression);
                    var innerSource = (NavigationExpansionExpression)navigationExpandingExpressionVisitor.Visit(innerQueryable);

                    if (includeTree != null)
                    {
                        // Value known to be non-null
                        UnwrapEntityReference(innerSource.PendingSelector)!.IncludePaths.Merge(includeTree);
                    }

                    var sourceElementType = primaryExpansion.Type.GetSequenceType();
                    var outerSourceParameter = Expression.Parameter(sourceElementType);
                    var outerKey = outerSourceParameter.CreateKeyValuesExpression(
                        !inverseNavigation.IsOnDependent
                            ? secondaryForeignKey.Properties
                            : secondaryForeignKey.PrincipalKey.Properties,
                        makeNullable: true);

                    var innerSourceElementType = innerSource.Type.GetSequenceType();
                    var innerSourceParameter = Expression.Parameter(innerSourceElementType);
                    var innerKey = innerSourceParameter.CreateKeyValuesExpression(
                        !inverseNavigation.IsOnDependent
                            ? secondaryForeignKey.PrincipalKey.Properties
                            : secondaryForeignKey.Properties,
                        makeNullable: true);

                    // Selector body is IQueryable, we need to adjust the type to IEnumerable, to match the SelectMany signature
                    // therefore the delegate type is specified explicitly
                    var selectorLambdaType = typeof(Func<,>).MakeGenericType(
                        sourceElementType,
                        typeof(IEnumerable<>).MakeGenericType(innerSourceElementType));

                    var selector = Expression.Lambda(
                        selectorLambdaType,
                        Expression.Call(
                            QueryableMethods.Where.MakeGenericMethod(innerSourceElementType),
                            innerSource,
                            Expression.Quote(
                                Expression.Lambda(
                                    ExpressionExtensions.CreateEqualsExpression(outerKey, innerKey), innerSourceParameter))),
                        outerSourceParameter);

                    secondaryExpansion = Expression.Call(
                        QueryableMethods.SelectManyWithoutCollectionSelector.MakeGenericMethod(
                            sourceElementType, innerSourceElementType),
                        primaryExpansion,
                        Expression.Quote(selector));
                }
            }

            return navigation.IsCollection
                ? new MaterializeCollectionNavigationExpression(secondaryExpansion, navigation)
                : secondaryExpansion;
        }

        private Expression ExpandForeignKey(
            Expression root,
            EntityReference entityReference,
            IForeignKey foreignKey,
            bool onDependent,
            bool derivedTypeConversion)
        {
            var navigation = onDependent ? foreignKey.DependentToPrincipal : foreignKey.PrincipalToDependent;
            if (entityReference.ForeignKeyExpansionMap.TryGetValue((foreignKey, onDependent), out var expansion))
            {
                if (navigation != null
                    && entityReference.IncludePaths.TryGetValue(navigation, out var pendingIncludeTree))
                {
                    var cachedEntityReference = UnwrapEntityReference(expansion);
                    cachedEntityReference?.IncludePaths.Merge(pendingIncludeTree);
                }

                // A join applied for an earlier aggregate is reused here. Only a join this handling relaxed
                // needs the guard: one that was already outer - because the model made it optional, or
                // because the GroupBy key expanded it first - exposes its nulls to every other translation
                // too, and guarding it here would answer differently from them.
                if (relaxation != null
                    && UnwrapEntityReference(expansion) is { } cachedReference
                    && relaxation.RelaxedReferences.Contains(cachedReference))
                {
                    relaxation.Recorded.Add(expansion);
                }

                return expansion;
            }

            var collection = !foreignKey.IsUnique && !onDependent;
            var targetType = onDependent ? foreignKey.PrincipalEntityType : foreignKey.DeclaringEntityType;

            Check.DebugAssert(!targetType.IsOwned(), "Owned entity expanding foreign key.");

            extensibilityHelper.ValidateQueryRootCreation(targetType, entityReference.EntityQueryRootExpression);
            var innerQueryable = extensibilityHelper.CreateQueryRoot(targetType, entityReference.EntityQueryRootExpression);
            var innerSource = (NavigationExpansionExpression)navigationExpandingExpressionVisitor.Visit(innerQueryable);

            // Value known to be non-null
            var innerEntityReference = UnwrapEntityReference(innerSource.PendingSelector)!;

            // We detect and copy over include for navigation being expanded automatically
            if (navigation != null
                && entityReference.IncludePaths.TryGetValue(navigation, out var includeTree))
            {
                innerEntityReference.IncludePaths.Merge(includeTree);
            }

            var innerSourceSequenceType = innerSource.Type.GetSequenceType();
            var innerParameter = Expression.Parameter(innerSourceSequenceType, "i");
            Expression outerKey;
            if (root is NavigationExpansionExpression innerNavigationExpansionExpression
                && innerNavigationExpansionExpression.CardinalityReducingGenericMethodInfo != null)
            {
                // This is FirstOrDefault ending so we need to push down properties.
                var temporaryParameter = Expression.Parameter(root.Type);
                var temporaryKey = temporaryParameter.CreateKeyValuesExpression(
                    onDependent
                        ? foreignKey.Properties
                        : foreignKey.PrincipalKey.Properties,
                    makeNullable: true);
                var newSelector = ReplacingExpressionVisitor.Replace(
                    temporaryParameter,
                    innerNavigationExpansionExpression.PendingSelector,
                    temporaryKey);
                innerNavigationExpansionExpression.ApplySelector(newSelector);
                outerKey = innerNavigationExpansionExpression;
            }
            else
            {
                outerKey = root.CreateKeyValuesExpression(
                    onDependent ? foreignKey.Properties : foreignKey.PrincipalKey.Properties, makeNullable: true);
            }

            var innerKey = innerParameter.CreateKeyValuesExpression(
                onDependent ? foreignKey.PrincipalKey.Properties : foreignKey.Properties, makeNullable: true);

            if (outerKey.Type != innerKey.Type)
            {
                if (!outerKey.Type.IsNullableType())
                {
                    outerKey = Expression.Convert(outerKey, outerKey.Type.MakeNullable());
                }

                if (!innerKey.Type.IsNullableType())
                {
                    innerKey = Expression.Convert(innerKey, innerKey.Type.MakeNullable());
                }
            }

            if (collection)
            {
                // This is intentionally deferred to be applied to innerSource.Source
                // Since outerKey's reference could change if a reference navigation is expanded afterwards
                var predicateBody = Expression.AndAlso(
                    outerKey is NewArrayExpression newArrayExpression
                        ? newArrayExpression.Expressions
                            .Select(e =>
                            {
                                var left = (e as UnaryExpression)?.Operand ?? e;

                                return Expression.NotEqual(left, Expression.Constant(null, left.Type));
                            })
                            .Aggregate(Expression.AndAlso)
                        : Expression.NotEqual(outerKey, Expression.Constant(null, outerKey.Type)),
                    ExpressionExtensions.CreateEqualsExpression(outerKey, innerKey));

                // Caller should take care of wrapping MaterializeCollectionNavigation
                return Expression.Call(
                    QueryableMethods.Where.MakeGenericMethod(innerSourceSequenceType),
                    innerSource,
                    Expression.Quote(
                        Expression.Lambda(
                            predicateBody, innerParameter)));
            }

            var outerKeySelector = navigationExpandingExpressionVisitor.GenerateLambda(
                outerKey, source.CurrentParameter);
            var innerKeySelector = navigationExpandingExpressionVisitor.ProcessLambdaExpression(
                innerSource, Expression.Lambda(innerKey, innerParameter));

            var resultSelectorOuterParameter = Expression.Parameter(source.SourceElementType, "o");
            var resultSelectorInnerParameter = Expression.Parameter(innerSource.SourceElementType, "i");
            var resultType = TransparentIdentifierFactory.Create(source.SourceElementType, innerSource.SourceElementType);

            var transparentIdentifierOuterMemberInfo = resultType.GetTypeInfo().GetDeclaredField("Outer")!;
            var transparentIdentifierInnerMemberInfo = resultType.GetTypeInfo().GetDeclaredField("Inner")!;

            var resultSelector = Expression.Lambda(
                Expression.New(
                    resultType.GetConstructors().Single(),
                    [resultSelectorOuterParameter, resultSelectorInnerParameter],
                    transparentIdentifierOuterMemberInfo,
                    transparentIdentifierInnerMemberInfo),
                resultSelectorOuterParameter,
                resultSelectorInnerParameter);

            // The join would remove rows unless something has already made it optional. A source this
            // handling relaxed counts as "not already optional": the nulls further along such a chain are
            // ones it introduced, so it owns them too.
            var sourceRelaxedHere = relaxation?.RelaxedReferences.Contains(entityReference) == true;
            var wouldRemoveRows = (!entityReference.IsOptional || sourceRelaxedHere)
                && !derivedTypeConversion
                && onDependent
                && foreignKey.IsEffectivelyRequired();

            // A required FK guarantees a matching principal row; it doesn't guarantee that row survives the
            // principal's query filter. Where dropping the dependent row would be wrong (a lifted GroupBy
            // aggregate, #38965), join as an outer join instead and record the principal so the aggregate
            // reading it can exclude the row the outer join keeps.
            var relaxed = relaxation != null
                && wouldRemoveRows
                && navigationExpandingExpressionVisitor.HasApplicableQueryFilters(foreignKey.PrincipalEntityType);

            var innerJoin = !entityReference.IsOptional
                && !derivedTypeConversion
                && onDependent
                && foreignKey.IsEffectivelyRequired()
                && !relaxed;

            if (relaxed)
            {
                relaxation!.Recorded.Add(innerSource.PendingSelector);
                relaxation.RelaxedReferences.Add(innerEntityReference);
            }

            if (!innerJoin)
            {
                innerEntityReference.MarkAsOptional();
            }

            source.UpdateSource(
                Expression.Call(
                    (innerJoin
                        ? QueryableMethods.Join
                        : QueryableMethods.LeftJoin).MakeGenericMethod(
                        source.SourceElementType,
                        innerSource.SourceElementType,
                        outerKeySelector.ReturnType,
                        resultSelector.ReturnType),
                    source.Source,
                    innerSource.Source,
                    Expression.Quote(outerKeySelector),
                    Expression.Quote(innerKeySelector),
                    Expression.Quote(resultSelector)));

            entityReference.ForeignKeyExpansionMap[(foreignKey, onDependent)] = innerSource.PendingSelector;

            source.UpdateCurrentTree(new NavigationTreeNode(source.CurrentTree, innerSource.CurrentTree));

            return innerSource.PendingSelector;
        }
    }

    /// <summary>
    ///     Expands an include tree. This is separate and needed because we may need to reconstruct parts of
    ///     <see cref="NewExpression" /> to apply includes.
    /// </summary>
    private sealed class IncludeExpandingExpressionVisitor(
        NavigationExpandingExpressionVisitor navigationExpandingExpressionVisitor,
        NavigationExpansionExpression source,
        INavigationExpansionExtensibilityHelper extensibilityHelper)
        : ExpandingExpressionVisitor(navigationExpandingExpressionVisitor, source, extensibilityHelper)
    {
        private static readonly MethodInfo FetchJoinEntityMethodInfo =
            typeof(NavigationExpandingExpressionVisitor).GetTypeInfo().GetDeclaredMethod(nameof(FetchJoinEntity))!;

        private readonly bool _queryStateManager = navigationExpandingExpressionVisitor._queryCompilationContext.QueryTrackingBehavior is
            QueryTrackingBehavior.TrackAll or QueryTrackingBehavior.NoTrackingWithIdentityResolution;

        private readonly bool _ignoreAutoIncludes = navigationExpandingExpressionVisitor._queryCompilationContext.IgnoreAutoIncludes;

        private readonly IDiagnosticsLogger<DbLoggerCategory.Query> _logger = navigationExpandingExpressionVisitor._queryCompilationContext
            .Logger;

        protected override Expression VisitBinary(BinaryExpression node)
        {
            if (node.NodeType is ExpressionType.Equal or ExpressionType.NotEqual)
            {
                // This could be entity equality. We don't want to expand include nodes over them
                // as either they translate or throw.
                var leftEntityReference = IsEntityReference(node.Left);
                var rightEntityReference = IsEntityReference(node.Right);
                if (leftEntityReference || rightEntityReference)
                {
                    return node;
                }
            }

            return base.VisitBinary(node);

            static bool IsEntityReference(Expression expression)
                => TryGetEntityType(expression) != null;
        }

        protected override Expression VisitExtension(Expression node)
        {
            switch (node)
            {
                case NavigationTreeExpression navigationTreeExpression:
                    if (navigationTreeExpression.Value is EntityReference entityReference)
                    {
                        return ExpandInclude(navigationTreeExpression, entityReference);
                    }

                    if (navigationTreeExpression.Value is NewExpression newExpression)
                    {
                        if (ReconstructAnonymousType(navigationTreeExpression, newExpression, out var replacement))
                        {
                            return replacement;
                        }
                    }

                    break;

                case OwnedNavigationReference ownedNavigationReference:
                    return ExpandInclude(ownedNavigationReference, ownedNavigationReference.EntityReference);

                case MaterializeCollectionNavigationExpression:
                case IncludeExpression:
                case PrimitiveCollectionReference:
                case ComplexPropertyReference:
                    return node;
            }

            return base.VisitExtension(node);
        }

        protected override Expression VisitMember(MemberExpression node)
        {
            if (node.Expression != null)
            {
                // If it is mapped property then, it would get converted to a column so we don't need to expand includes.
                var entityType = TryGetEntityType(node.Expression);
                var property = entityType?.FindProperty(node.Member);
                if (property != null)
                {
                    return node;
                }

                var complexProperty = entityType?.FindComplexProperty(node.Member);
                if (complexProperty != null)
                {
                    return node;
                }

                if (node.Expression is NavigationTreeExpression navigationTreeExpression
                    && navigationTreeExpression.Value is NewExpression newExpression
                    && newExpression.Members != null)
                {
                    for (var i = 0; i < newExpression.Members.Count; i++)
                    {
                        if (newExpression.Members[i] == node.Member)
                        {
                            var argument = newExpression.Arguments[i];
                            var newRoot = Expression.MakeMemberAccess(navigationTreeExpression, newExpression.Members[i]);

                            return argument is EntityReference entityReference
                                ? ExpandInclude(newRoot, entityReference)
                                : argument is NewExpression innerNewExpression
                                && ReconstructAnonymousType(newRoot, innerNewExpression, out var replacement)
                                    ? replacement
                                    : newRoot;
                        }
                    }
                }
            }

            return base.VisitMember(node);
        }

        protected override Expression VisitMethodCall(MethodCallExpression node)
        {
            if (node.TryGetEFPropertyArguments(out _, out _))
            {
                // If it is EF.Property then, it would get converted to a column or throw
                // so we don't need to expand includes.
                return node;
            }

            if (node.TryGetIndexerArguments(Model, out var source, out var propertyName))
            {
                // If it is mapped property then, it would get converted to a column so we don't need to expand includes.
                var entityType = TryGetEntityType(source);
                var property = entityType?.FindProperty(propertyName);
                if (property != null)
                {
                    return node;
                }
            }

            return base.VisitMethodCall(node);
        }

        protected override Expression VisitNew(NewExpression node)
        {
            var arguments = new Expression[node.Arguments.Count];
            for (var i = 0; i < node.Arguments.Count; i++)
            {
                var argument = node.Arguments[i];
                arguments[i] = argument is EntityReference entityReference
                    ? ExpandInclude(argument, entityReference)
                    : Visit(argument);
            }

            return node.Update(arguments);
        }

        protected override Expression VisitTypeBinary(TypeBinaryExpression node)
            => node;

        private static IEntityType? TryGetEntityType(Expression expression)
        {
            var innerExpression = expression.UnwrapTypeConversion(out var convertedType);
            if (UnwrapEntityReference(innerExpression) is { } entityReference)
            {
                var entityType = entityReference.EntityType;
                if (convertedType == null)
                {
                    return entityType;
                }

                entityType = entityType.GetAllBaseTypes().Concat(entityType.GetDerivedTypesInclusive())
                    .FirstOrDefault(et => et.ClrType == convertedType);
                return entityType;
            }

            return null;
        }

        private bool ReconstructAnonymousType(
            Expression currentRoot,
            NewExpression newExpression,
            [NotNullWhen(true)] out Expression? replacement)
        {
            replacement = null;
            var changed = false;
            if (newExpression.Arguments.Count > 0
                && newExpression.Members == null)
            {
                return changed;
            }

            var arguments = new Expression[newExpression.Arguments.Count];
            for (var i = 0; i < newExpression.Arguments.Count; i++)
            {
                var argument = newExpression.Arguments[i];
                var newRoot = Expression.MakeMemberAccess(currentRoot, newExpression.Members![i]);
                if (argument is EntityReference entityReference)
                {
                    changed = true;
                    arguments[i] = ExpandInclude(newRoot, entityReference);
                }
                else if (argument is NewExpression innerNewExpression)
                {
                    if (ReconstructAnonymousType(newRoot, innerNewExpression, out var innerReplacement))
                    {
                        changed = true;
                        arguments[i] = innerReplacement;
                    }
                    else
                    {
                        arguments[i] = newRoot;
                    }
                }
                else
                {
                    arguments[i] = newRoot;
                }
            }

            if (changed)
            {
                replacement = newExpression.Update(arguments);
            }

            return changed;
        }

        private Expression ExpandInclude(Expression root, EntityReference entityReference)
        {
            if (!_queryStateManager)
            {
                VerifyNoCycles(entityReference.IncludePaths);
            }

            return ExpandIncludesHelper(root, entityReference, previousNavigation: null);
        }

        private static void VerifyNoCycles(IncludeTreeNode includeTreeNode)
        {
            foreach (var (navigation, referenceIncludeTreeNode) in includeTreeNode)
            {
                var inverseNavigation = navigation.Inverse;
                if (inverseNavigation != null
                    && referenceIncludeTreeNode.ContainsKey(inverseNavigation))
                {
                    throw new InvalidOperationException(CoreStrings.IncludeWithCycle(navigation.Name, inverseNavigation.Name));
                }

                VerifyNoCycles(referenceIncludeTreeNode);
            }
        }

        private Expression ExpandIncludesHelper(Expression root, EntityReference entityReference, INavigationBase? previousNavigation)
        {
            var result = root;
            var convertedRoot = root;
            foreach (var (navigationBase, includeTreeNode) in entityReference.IncludePaths)
            {
                if (!navigationBase.IsCollection
                    && previousNavigation?.Inverse == navigationBase)
                {
                    // This skips one-to-one navigations which are pointing to each other.
                    if (!navigationBase.IsEagerLoaded)
                    {
                        _logger.NavigationBaseIncludeIgnored(navigationBase);
                    }

                    continue;
                }

                var converted = false;
                if (entityReference.EntityType != navigationBase.DeclaringEntityType
                    && entityReference.EntityType.IsAssignableFrom(navigationBase.DeclaringEntityType))
                {
                    converted = true;
                    convertedRoot = Expression.Convert(root, navigationBase.DeclaringEntityType.ClrType);
                }

                var included = navigationBase switch
                {
                    INavigation navigation => ExpandNavigation(convertedRoot, entityReference, navigation, converted),
                    ISkipNavigation skipNavigation => ExpandSkipNavigation(convertedRoot, entityReference, skipNavigation, converted),
                    _ => throw new InvalidOperationException(CoreStrings.UnhandledNavigationBase(navigationBase.GetType()))
                };

                _logger.NavigationBaseIncluded(navigationBase);

                // Collection will expand it's includes when reducing the navigationExpansionExpression
                if (!navigationBase.IsCollection)
                {
                    // Value known to be non-null
                    included = ExpandIncludesHelper(included, UnwrapEntityReference(included)!, navigationBase);
                }
                else
                {
                    var materializeCollectionNavigation = (MaterializeCollectionNavigationExpression)included;
                    var subquery = materializeCollectionNavigation.Subquery;
                    if (!_ignoreAutoIncludes
                        && navigationBase is INavigation
                        && navigationBase.Inverse is INavigation inverseNavigation
                        && subquery is MethodCallExpression { Method.IsGenericMethod: true } subqueryMethodCallExpression)
                    {
                        EntityReference? innerEntityReference = null;
                        if (subqueryMethodCallExpression.Method.GetGenericMethodDefinition() == QueryableMethods.Where
                            && subqueryMethodCallExpression.Arguments[0] is NavigationExpansionExpression navigationExpansionExpression)
                        {
                            innerEntityReference = UnwrapEntityReference(navigationExpansionExpression.CurrentTree);
                        }
                        else if (subqueryMethodCallExpression.Method.GetGenericMethodDefinition() == QueryableMethods.AsQueryable)
                        {
                            innerEntityReference = UnwrapEntityReference(subqueryMethodCallExpression.Arguments[0]);
                        }

                        if (innerEntityReference != null)
                        {
                            // This skips inverse navigation of a collection navigation if they are pointing to each other.
                            // Not a skip navigation
                            if (innerEntityReference.IncludePaths.ContainsKey(inverseNavigation)
                                && !inverseNavigation.IsEagerLoaded)
                            {
                                _logger.NavigationBaseIncludeIgnored(inverseNavigation);
                            }

                            innerEntityReference.IncludePaths.Remove(inverseNavigation);
                        }
                    }

                    var filterExpression = entityReference.IncludePaths[navigationBase].FilterExpression;
                    if (_queryStateManager
                        && navigationBase is ISkipNavigation skipNavigation
                        && subquery is MethodCallExpression { Method.IsGenericMethod: true } joinMethodCallExpression
                        && joinMethodCallExpression.Method.GetGenericMethodDefinition()
                        == (skipNavigation.Inverse.ForeignKey.IsEffectivelyRequired()
                            ? QueryableMethods.Join
                            : QueryableMethods.LeftJoin)
                        && joinMethodCallExpression.Arguments[4] is UnaryExpression
                        {
                            NodeType: ExpressionType.Quote,
                            Operand: LambdaExpression resultSelectorLambda
                        }
                        && resultSelectorLambda.Body == resultSelectorLambda.Parameters[1])
                    {
                        var joinParameter = resultSelectorLambda.Parameters[0];
                        var targetParameter = resultSelectorLambda.Parameters[1];
                        if (filterExpression == null)
                        {
                            var newResultSelector = Expression.Quote(
                                Expression.Lambda(
                                    Expression.Call(
                                        FetchJoinEntityMethodInfo.MakeGenericMethod(joinParameter.Type, targetParameter.Type),
                                        joinParameter,
                                        targetParameter),
                                    joinParameter,
                                    targetParameter));

                            subquery = joinMethodCallExpression.Update(
                                null, joinMethodCallExpression.Arguments.Take(4).Append(newResultSelector));
                        }
                        else
                        {
                            var resultType = TransparentIdentifierFactory.Create(joinParameter.Type, targetParameter.Type);

                            var transparentIdentifierOuterMemberInfo = resultType.GetTypeInfo().GetDeclaredField("Outer")!;
                            var transparentIdentifierInnerMemberInfo = resultType.GetTypeInfo().GetDeclaredField("Inner")!;

                            var newResultSelector = Expression.Quote(
                                Expression.Lambda(
                                    Expression.New(
                                        resultType.GetConstructors().Single(),
                                        [joinParameter, targetParameter],
                                        transparentIdentifierOuterMemberInfo,
                                        transparentIdentifierInnerMemberInfo),
                                    joinParameter,
                                    targetParameter));

                            var joinTypeParameters = joinMethodCallExpression.Method.GetGenericArguments();
                            joinTypeParameters[3] = resultType;
                            subquery = Expression.Call(
                                QueryableMethods.Join.MakeGenericMethod(joinTypeParameters),
                                joinMethodCallExpression.Arguments.Take(4).Append(newResultSelector));

                            var transparentIdentifierParameter = Expression.Parameter(resultType);
                            var transparentIdentifierInnerAccessor = Expression.MakeMemberAccess(
                                transparentIdentifierParameter, transparentIdentifierInnerMemberInfo);

                            subquery = RemapFilterExpressionForJoinEntity(
                                filterExpression.Parameters[0],
                                filterExpression.Body,
                                subquery,
                                transparentIdentifierParameter,
                                transparentIdentifierInnerAccessor);

                            var selector = Expression.Quote(
                                Expression.Lambda(
                                    Expression.Call(
                                        FetchJoinEntityMethodInfo.MakeGenericMethod(joinParameter.Type, targetParameter.Type),
                                        Expression.MakeMemberAccess(
                                            transparentIdentifierParameter, transparentIdentifierOuterMemberInfo),
                                        transparentIdentifierInnerAccessor),
                                    transparentIdentifierParameter));

                            subquery = Expression.Call(
                                QueryableMethods.Select.MakeGenericMethod(resultType, targetParameter.Type),
                                subquery,
                                selector);
                        }

                        included = materializeCollectionNavigation.Update(subquery);
                    }
                    else if (filterExpression != null)
                    {
                        subquery = ReplacingExpressionVisitor.Replace(filterExpression.Parameters[0], subquery, filterExpression.Body);
                        included = materializeCollectionNavigation.Update(subquery);
                    }
                }

                result = new IncludeExpression(result, included, navigationBase, includeTreeNode.SetLoaded);
            }

            return result;
        }

        private static Expression RemapFilterExpressionForJoinEntity(
            ParameterExpression filterParameter,
            Expression filterExpressionBody,
            Expression subquery,
            ParameterExpression transparentIdentifierParameter,
            Expression transparentIdentifierInnerAccessor)
        {
            if (filterExpressionBody == filterParameter)
            {
                return subquery;
            }

            var methodCallExpression = (MethodCallExpression)filterExpressionBody;
            var arguments = methodCallExpression.Arguments.ToArray();
            arguments[0] = RemapFilterExpressionForJoinEntity(
                filterParameter, arguments[0], subquery, transparentIdentifierParameter, transparentIdentifierInnerAccessor);
            var genericParameters = methodCallExpression.Method.GetGenericArguments();
            genericParameters[0] = transparentIdentifierParameter.Type;
            var method = methodCallExpression.Method.GetGenericMethodDefinition().MakeGenericMethod(genericParameters);

            if (arguments.Length == 2
                && arguments[1].GetLambdaOrNull() is { } lambdaExpression)
            {
                arguments[1] = Expression.Quote(
                    Expression.Lambda(
                        ReplacingExpressionVisitor.Replace(
                            lambdaExpression.Parameters[0], transparentIdentifierInnerAccessor, lambdaExpression.Body),
                        transparentIdentifierParameter));
            }

            return Expression.Call(method, arguments);
        }
    }

    /// <summary>
    ///     <see cref="NavigationExpansionExpression" /> remembers the pending selector so we don't expand
    ///     navigations unless we need to. This visitor applies them when we need to.
    /// </summary>
    private sealed class PendingSelectorExpandingExpressionVisitor(
        NavigationExpandingExpressionVisitor visitor,
        INavigationExpansionExtensibilityHelper extensibilityHelper,
        bool applyIncludes = false)
        : ExpressionVisitor
    {
        [return: NotNullIfNotNull(nameof(node))]
        public override Expression? Visit(Expression? node)
        {
            if (node is NavigationExpansionExpression navigationExpansionExpression)
            {
                visitor.ApplyPendingOrderings(navigationExpansionExpression);

                var pendingSelector = new ExpandingExpressionVisitor(visitor, navigationExpansionExpression, extensibilityHelper)
                    .Expand(navigationExpansionExpression.PendingSelector, applyIncludes);
                pendingSelector = visitor._subqueryMemberPushdownExpressionVisitor.Visit(pendingSelector);
                pendingSelector = visitor.Visit(pendingSelector);
                pendingSelector = Visit(pendingSelector);
                navigationExpansionExpression.ApplySelector(pendingSelector);

                return navigationExpansionExpression;
            }

            return base.Visit(node);
        }
    }

    /// <summary>
    ///     Removes custom expressions from tree and converts it to LINQ again.
    /// </summary>
    private sealed class ReducingExpressionVisitor(bool forPrinting = false) : ExpressionVisitor
    {
        [return: NotNullIfNotNull(nameof(node))]
        public override Expression? Visit(Expression? node)
        {
            switch (node)
            {
                case QueryableProjectionExpression { Operand: var clientValue } when IsClientValue(clientValue):
                    return Visit(clientValue);

                case QueryableProjectionExpression queryableProjectionExpression when !forPrinting:
                    throw queryableProjectionExpression.CreateInvalidMaterializationException();

                case MethodCallExpression { Arguments: [NavigationExpansionExpression singleResult] } materialization
                    when IsCollectionMaterialization(materialization.Method)
                    && FindSingleResultQueryable(singleResult) is { } queryableProjection:
                    // Select(x => queryable).First().ToList() -> Select(x => queryable.ToList()).First().ToList()
                    singleResult.ApplySelector(
                        Expression.Call(
                            EnumerableMethods.ToList.MakeGenericMethod(queryableProjection.Type.GetSequenceType()),
                            RemoveQueryableProjections(queryableProjection)));

                    return base.Visit(materialization);

                // The queryable is converted to something else, e.g. with a cast to IEnumerable<T>
                case UnaryExpression { NodeType: ExpressionType.Convert, Operand: QueryableProjectionExpression operand } convert
                    when convert.Type.TryGetElementType(typeof(IQueryable<>)) == null:
                    return convert.Update(VisitEnumerable(operand));

                // A query is never null. Compare the query itself, so that NullCheckRemovingExpressionVisitor removes the comparison.
                case BinaryExpression { NodeType: ExpressionType.Equal or ExpressionType.NotEqual } comparison
                    when (comparison.Right.IsNullConstantExpression() ? comparison.Left
                        : comparison.Left.IsNullConstantExpression() ? comparison.Right
                        : null) is { } compared
                    && RemoveQueryableProjections(compared) is var query
                    && query != compared:
                    query = Visit(query);
                    return Expression.MakeBinary(comparison.NodeType, query, Expression.Constant(null, query.Type));

                case NavigationTreeExpression navigationTreeExpression:
                    return navigationTreeExpression.GetExpression();

                case NavigationExpansionExpression navigationExpansionExpression:
                {
                    var pendingSelector = Visit(navigationExpansionExpression.PendingSelector);
                    Expression result;
                    var source = Visit(navigationExpansionExpression.Source);
                    if (pendingSelector == navigationExpansionExpression.CurrentParameter)
                    {
                        // identity projection
                        result = source;
                    }
                    else
                    {
                        var selectorLambda = Expression.Lambda(pendingSelector, navigationExpansionExpression.CurrentParameter);

                        result = Expression.Call(
                            QueryableMethods.Select.MakeGenericMethod(
                                navigationExpansionExpression.SourceElementType,
                                selectorLambda.ReturnType),
                            source,
                            Expression.Quote(selectorLambda));
                    }

                    if (navigationExpansionExpression.CardinalityReducingGenericMethodInfo != null)
                    {
                        var arguments =
                            new List<Expression>(navigationExpansionExpression.CardinalityReducingMethodArguments.Count + 1) { result };
                        arguments.AddRange(navigationExpansionExpression.CardinalityReducingMethodArguments.Select(x => Visit(x)));

                        result = Expression.Call(
                            navigationExpansionExpression.CardinalityReducingGenericMethodInfo.MakeGenericMethod(
                                result.Type.GetSequenceType()),
                            arguments.ToArray());
                    }

                    return result;
                }

                case OwnedNavigationReference ownedNavigationReference:
                    return Visit(ownedNavigationReference.Parent).CreateEFPropertyExpression(ownedNavigationReference.Navigation);

                case PrimitiveCollectionReference queryablePropertyReference:
                    return Visit(queryablePropertyReference.Parent).CreateEFPropertyExpression(queryablePropertyReference.Property);

                case ComplexPropertyReference complexPropertyReference:
                    return complexPropertyReference.OriginalExpression switch
                    {
                        MemberExpression e
                            => e.Update(Visit(complexPropertyReference.Parent)),
                        MethodCallExpression e when e.Method.IsEFPropertyMethod()
                            => e.Update(@object: null, [Visit(complexPropertyReference.Parent), e.Arguments[1]]),
                        _ => throw new UnreachableException()
                    };

                case IncludeExpression includeExpression:
                    var entityExpression = Visit(includeExpression.EntityExpression);
                    var navigationExpression = ReplacingExpressionVisitor.Replace(
                        includeExpression.EntityExpression,
                        entityExpression,
                        includeExpression.NavigationExpression);

                    navigationExpression = Visit(navigationExpression);

                    return includeExpression.Update(entityExpression, navigationExpression);

                default:
                    return base.Visit(node);
            }
        }

        // The queryable can be passed as an IEnumerable<T>, e.g. to ToHashSet()
        protected override Expression VisitMethodCall(MethodCallExpression node)
            => node.Update(Visit(node.Object), VisitArguments(node.Arguments, node.Method));

        private Expression VisitEnumerable(QueryableProjectionExpression queryableProjection)
        {
            var operand = RemoveQueryableProjections(queryableProjection);
            if (operand.UnwrapTypeConversion(out _) is MethodCallExpression methodCall
                && IsClientMethod(methodCall)
                && !IsClientValue(methodCall))
            {
                throw queryableProjection.CreateInvalidMaterializationException();
            }

            // The operand can be a conditional from an earlier projection, with a queryable in its branches
            var query = VisitAssigned(operand, typeof(IEnumerable<>).MakeGenericType(queryableProjection.Type.GetSequenceType()));

            // Only a method call is translated as a subquery, so a DbSet on its own needs a ToList()
            return query is QueryRootExpression
                ? Expression.Call(EnumerableMethods.ToList.MakeGenericMethod(query.Type.GetSequenceType()), query)
                : query;
        }

        protected override MemberAssignment VisitMemberAssignment(MemberAssignment node)
            => node.Update(VisitAssigned(node.Expression, node.Member.GetMemberType()));

        protected override Expression VisitNew(NewExpression node)
            => node.Arguments.Count == 0 ? node : node.Update(VisitArguments(node.Arguments, node.Constructor!));

        protected override ElementInit VisitElementInit(ElementInit node)
            => node.Update(VisitArguments(node.Arguments, node.AddMethod));

        protected override Expression VisitNewArray(NewArrayExpression node)
            => node.NodeType == ExpressionType.NewArrayInit
                ? node.Update(node.Expressions.Select(e => VisitAssigned(e, node.Type.GetElementType()!)))
                : base.VisitNewArray(node);

        private IEnumerable<Expression> VisitArguments(IReadOnlyList<Expression> arguments, MethodBase method)
            => method.GetParameters().Select((p, i) => VisitAssigned(arguments[i], p.ParameterType));

        private Expression VisitAssigned(Expression expression, Type targetType)
        {
            var visited = Visit(QueryableProjectionExpression.ConvertForAssignment(expression, targetType));

            // Assign a query without the conversion if possible: translators don't look through it, e.g. for string.Join().
            // A local collection with AsQueryable() needs the conversion, since it can't be read as an EnumerableQuery<T>.
            return visited is UnaryExpression { NodeType: ExpressionType.Convert, Operand: MethodCallExpression query }
                && expression.UnwrapTypeConversion(out _) is QueryableProjectionExpression
                && targetType.IsAssignableFrom(query.Type)
                    ? query
                    : visited;
        }

        // A captured variable or the result of a client method is already materialized, unlike a query, also when it's projected again.
        // It can't be materialized if it was inlined as a constant, e.g. for AsQueryable() over a local collection.
        private static bool IsClientValue(Expression expression)
            => RemoveQueryableProjections(expression).UnwrapTypeConversion(out _) switch
            {
                QueryParameterExpression or ConstantExpression { Value: null } or MemberExpression => true,
                // A query is materialized as a List<T>, which can't be passed to the method as an IQueryable<T>
                MethodCallExpression methodCall
                    => IsClientMethod(methodCall)
                    && methodCall.Method.GetParameters().Zip(methodCall.Arguments).All(
                        x => x.First.ParameterType.TryGetElementType(typeof(IQueryable<>)) == null || IsClientValue(x.Second)),
                ConditionalExpression conditional => IsClientValue(conditional.IfTrue) && IsClientValue(conditional.IfFalse),
                _ => false
            };

        private static bool IsClientMethod(MethodCallExpression methodCall)
            => methodCall.Method.DeclaringType != typeof(Queryable) && methodCall.Method.DeclaringType != typeof(Enumerable);
    }

    private sealed class NavigationTreeMemberPruningVisitor : ExpressionVisitor
    {
        private readonly Stack<Expression> _knownFalseTests = new();

        protected override Expression VisitConditional(ConditionalExpression node)
        {
            if (node.IfTrue is ConstantExpression { Value: null })
            {
                var test = Visit(node.Test);

                _knownFalseTests.Push(test);
                var ifFalse = Visit(node.IfFalse);
                _knownFalseTests.Pop();

                return node.Update(test, node.IfTrue, ifFalse);
            }

            return base.VisitConditional(node);
        }

        protected override Expression VisitMember(MemberExpression node)
        {
            var innerExpression = Visit(node.Expression);

            if (innerExpression is NewExpression { Members: not null } newExpression)
            {
                for (var i = 0; i < newExpression.Members.Count; i++)
                {
                    if (newExpression.Members[i] == node.Member)
                    {
                        return newExpression.Arguments[i];
                    }
                }
            }

            if (innerExpression is ConditionalExpression { IfTrue: ConstantExpression { Value: null } } conditional
                && node.Member.DeclaringType!.IsAssignableFrom(conditional.IfFalse.Type))
            {
                foreach (var knownFalseTest in _knownFalseTests)
                {
                    if (ExpressionEqualityComparer.Instance.Equals(knownFalseTest, conditional.Test))
                    {
                        return VisitMember(Expression.MakeMemberAccess(conditional.IfFalse, node.Member));
                    }
                }
            }

            return node.Update(innerExpression);
        }

        protected override Expression VisitBinary(BinaryExpression node)
        {
            if (node.NodeType is ExpressionType.Equal or ExpressionType.NotEqual)
            {
                var left = Visit(node.Left);
                var right = Visit(node.Right);

                Expression? conditionalTest = null;
                if (left is ConditionalExpression { IfTrue: ConstantExpression { Value: null }, IfFalse: NewExpression } leftCond
                    && right is ConstantExpression { Value: null })
                {
                    conditionalTest = leftCond.Test;
                }
                else if (right is ConditionalExpression { IfTrue: ConstantExpression { Value: null }, IfFalse: NewExpression } rightCond
                         && left is ConstantExpression { Value: null })
                {
                    conditionalTest = rightCond.Test;
                }

                return conditionalTest != null
                    ? node.NodeType == ExpressionType.Equal
                        ? conditionalTest
                        : Expression.Not(conditionalTest)
                    : node.Update(left, node.Conversion, right);
            }

            return base.VisitBinary(node);
        }
    }

    /// <summary>
    ///     Marks <see cref="EntityReference" /> as nullable when coming from a left join.
    ///     Nullability is required to figure out if the navigation from this entity should be a left join or
    ///     an inner join.
    /// </summary>
    private sealed class EntityReferenceOptionalMarkingExpressionVisitor : ExpressionVisitor
    {
        [return: NotNullIfNotNull(nameof(node))]
        public override Expression? Visit(Expression? node)
        {
            if (node is EntityReference entityReference)
            {
                entityReference.MarkAsOptional();

                return entityReference;
            }

            return base.Visit(node);
        }
    }

    /// <summary>
    ///     Allows self reference of query root inside query filters/defining queries.
    /// </summary>
    private sealed class SelfReferenceEntityQueryableRewritingExpressionVisitor(
        NavigationExpandingExpressionVisitor navigationExpandingExpressionVisitor,
        IEntityType entityType)
        : ExpressionVisitor
    {
        protected override Expression VisitExtension(Expression node)
            => node is EntityQueryRootExpression entityQueryRootExpression
                && entityQueryRootExpression.EntityType == entityType
                    ? navigationExpandingExpressionVisitor.CreateNavigationExpansionExpression(entityQueryRootExpression, entityType)
                    : base.VisitExtension(node);
    }

    private sealed class CloningExpressionVisitor : ExpressionVisitor
    {
        private readonly Dictionary<NavigationTreeNode, NavigationTreeNode> _clonedMap = [with(ReferenceEqualityComparer.Instance)];

        public NavigationTreeNode Clone(NavigationTreeNode navigationTreeNode)
        {
            _clonedMap.Clear();

            return (NavigationTreeNode)Visit(navigationTreeNode);
        }

        public IReadOnlyDictionary<NavigationTreeNode, NavigationTreeNode> ClonedNodesMap
            => _clonedMap;

        [return: NotNullIfNotNull(nameof(node))]
        public override Expression? Visit(Expression? node)
        {
            switch (node)
            {
                case EntityReference entityReference:
                    return entityReference.Snapshot();

                case ComplexTypeReference complexTypeReference:
                    return complexTypeReference;

                case NavigationTreeExpression navigationTreeExpression:
                    if (!_clonedMap.TryGetValue(navigationTreeExpression, out var clonedNavigationTreeExpression))
                    {
                        clonedNavigationTreeExpression = new NavigationTreeExpression(Visit(navigationTreeExpression.Value));
                        _clonedMap[navigationTreeExpression] = clonedNavigationTreeExpression;
                    }

                    return clonedNavigationTreeExpression;

                case NavigationTreeNode navigationTreeNode:
                    if (!_clonedMap.TryGetValue(navigationTreeNode, out var clonedNavigationTreeNode))
                    {
                        clonedNavigationTreeNode = new NavigationTreeNode(
                            (NavigationTreeNode)Visit(navigationTreeNode.Left!),
                            (NavigationTreeNode)Visit(navigationTreeNode.Right!));
                        _clonedMap[navigationTreeNode] = clonedNavigationTreeNode;
                    }

                    return clonedNavigationTreeNode;

                default:
                    return base.Visit(node);
            }
        }
    }

    private sealed class GroupingElementReplacingExpressionVisitor : ExpressionVisitor
    {
        private readonly CloningExpressionVisitor _cloningExpressionVisitor;
        private readonly ParameterExpression _parameterExpression;
        private readonly NavigationExpansionExpression _navigationExpansionExpression;
        private readonly Expression? _keyAccessExpression;
        private readonly MemberInfo? _keyMemberInfo;

        public GroupingElementReplacingExpressionVisitor(
            ParameterExpression parameterExpression,
            GroupByNavigationExpansionExpression groupByNavigationExpansionExpression)
        {
            _parameterExpression = parameterExpression;
            _navigationExpansionExpression = groupByNavigationExpansionExpression.GroupingEnumerable;
            _keyAccessExpression = Expression.MakeMemberAccess(
                groupByNavigationExpansionExpression.CurrentParameter,
                groupByNavigationExpansionExpression.CurrentParameter.Type.GetTypeInfo().GetDeclaredProperty(
                    nameof(IGrouping<,>.Key))!);
            _keyMemberInfo = parameterExpression.Type.GetTypeInfo().GetDeclaredProperty(nameof(IGrouping<,>.Key))!;
            _cloningExpressionVisitor = new CloningExpressionVisitor();
        }

        public GroupingElementReplacingExpressionVisitor(
            ParameterExpression parameterExpression,
            NavigationExpansionExpression navigationExpansionExpression)
        {
            _parameterExpression = parameterExpression;
            _navigationExpansionExpression = navigationExpansionExpression;
            _cloningExpressionVisitor = new CloningExpressionVisitor();
        }

        public bool ContainsGrouping { get; private set; }

        [return: NotNullIfNotNull(nameof(node))]
        public override Expression? Visit(Expression? node)
        {
            if (node == _parameterExpression)
            {
                ContainsGrouping = true;
            }

            return base.Visit(node);
        }

        protected override Expression VisitMethodCall(MethodCallExpression node)
        {
            if (node.Method.IsGenericMethod
                && (node.Method.GetGenericMethodDefinition() == QueryableMethods.AsQueryable
                    || node.Method.GetGenericMethodDefinition() == EnumerableMethods.ToList
                    || node.Method.GetGenericMethodDefinition() == EnumerableMethods.ToArray)
                && node.Arguments[0] == _parameterExpression)
            {
                var currentTree = _cloningExpressionVisitor.Clone(_navigationExpansionExpression.CurrentTree);

                var navigationExpansionExpression = new NavigationExpansionExpression(
                    _navigationExpansionExpression.Source,
                    currentTree,
                    new ReplacingExpressionVisitor(
                            _cloningExpressionVisitor.ClonedNodesMap.Keys.ToList(),
                            _cloningExpressionVisitor.ClonedNodesMap.Values.ToList())
                        .Visit(_navigationExpansionExpression.PendingSelector),
                    _navigationExpansionExpression.CurrentParameter.Name!);

                return node.Update(null, [navigationExpansionExpression]);
            }

            return base.VisitMethodCall(node);
        }

        protected override Expression VisitMember(MemberExpression node)
            => node.Member == _keyMemberInfo
                && node.Expression == _parameterExpression
                    ? _keyAccessExpression!
                    : base.VisitMember(node);
    }

    private sealed class RemoveRedundantNavigationComparisonExpressionVisitor(IDiagnosticsLogger<DbLoggerCategory.Query> logger)
        : ExpressionVisitor
    {
        protected override Expression VisitBinary(BinaryExpression node)
            => node.NodeType is ExpressionType.Equal or ExpressionType.NotEqual && TryRemoveNavigationComparison( node.NodeType, node.Left, node.Right, out var result) ? result : base.VisitBinary(node);

        protected override Expression VisitMethodCall(MethodCallExpression node)
        {
            var method = node.Method;
            return method.Name == nameof(object.Equals) && node is { Object: not null, Arguments.Count: 1 } && TryRemoveNavigationComparison( ExpressionType.Equal, node.Object, node.Arguments[0], out var result) ? result : method.Name == nameof(object.Equals) && node.Object == null && node.Arguments.Count == 2 && TryRemoveNavigationComparison( ExpressionType.Equal, node.Arguments[0], node.Arguments[1], out result) ? result : base.VisitMethodCall(node);
        }

        private bool TryRemoveNavigationComparison(
            ExpressionType nodeType,
            Expression left,
            Expression right,
            [NotNullWhen(true)] out Expression? result)
        {
            result = null;
            var leftNavigationData = ProcessNavigationPath(left) as NavigationDataExpression;
            var rightNavigationData = ProcessNavigationPath(right) as NavigationDataExpression;

            if (leftNavigationData == null
                && rightNavigationData == null)
            {
                return false;
            }

            if (left.IsNullConstantExpression()
                || right.IsNullConstantExpression())
            {
                var nonNullNavigationData = left.IsNullConstantExpression()
                    ? rightNavigationData!
                    : leftNavigationData!;

                // A nullable collection can be null when its parent isn't, so a comparison of it to null is not changed.
                if (nonNullNavigationData.Navigation is { IsCollection: true } navigation
                    && !navigation.IsNullableCollection())
                {
                    logger.PossibleUnintendedCollectionNavigationNullComparisonWarning(nonNullNavigationData.Navigation);

                    // Inner would be non-null when navigation is non-null
                    result = Expression.MakeBinary(
                        nodeType, nonNullNavigationData.Inner!.Current, Expression.Constant(null, nonNullNavigationData.Inner.Type));

                    return true;
                }
            }
            else if (leftNavigationData != null
                     && rightNavigationData != null)
            {
                if (leftNavigationData.Navigation?.IsCollection == true)
                {
                    if (leftNavigationData.Navigation == rightNavigationData.Navigation)
                    {
                        logger.PossibleUnintendedReferenceComparisonWarning(leftNavigationData.Current, rightNavigationData.Current);
                        // Inner would be non-null when navigation is non-null
                        result = Expression.MakeBinary(nodeType, leftNavigationData.Inner!.Current, rightNavigationData.Inner!.Current);
                    }
                    else
                    {
                        result = Expression.Constant(nodeType == ExpressionType.NotEqual);
                    }

                    return true;
                }
            }

            return false;
        }

        private static Expression ProcessNavigationPath(Expression expression)
        {
            switch (expression)
            {
                case MemberExpression { Expression: not null } memberExpression:
                    var innerExpression = ProcessNavigationPath(memberExpression.Expression);
                    if (innerExpression is NavigationDataExpression { EntityType: not null } navigationDataExpression)
                    {
                        var navigation = navigationDataExpression.EntityType.FindNavigation(memberExpression.Member);
                        if (navigation != null)
                        {
                            return new NavigationDataExpression(expression, navigationDataExpression, navigation);
                        }
                    }

                    return expression;

                case MethodCallExpression methodCallExpression
                    when methodCallExpression.TryGetEFPropertyArguments(out _, out _):
                    return expression;

                default:
                    var convertlessExpression = expression.UnwrapTypeConversion(out var convertedType);
                    if (UnwrapEntityReference(convertlessExpression) is { } entityReference)
                    {
                        var entityType = entityReference.EntityType;
                        if (convertedType != null)
                        {
                            entityType = entityType.GetAllBaseTypes().Concat(entityType.GetDerivedTypesInclusive())
                                .FirstOrDefault(et => et.ClrType == convertedType);
                            if (entityType == null)
                            {
                                return expression;
                            }
                        }

                        return new NavigationDataExpression(expression, entityType);
                    }

                    return expression;
            }
        }

        private sealed class NavigationDataExpression : Expression
        {
            public NavigationDataExpression(Expression current, IEntityType entityType)
            {
                Navigation = default;
                Current = current;
                EntityType = entityType;
            }

            public NavigationDataExpression(Expression current, NavigationDataExpression inner, INavigation navigation)
            {
                Current = current;
                Inner = inner;
                Navigation = navigation;
                if (!navigation.IsCollection)
                {
                    EntityType = navigation.TargetEntityType;
                }
            }

            public override Type Type
                => Current.Type;

            public override ExpressionType NodeType
                => ExpressionType.Extension;

            public INavigation? Navigation { get; }
            public Expression Current { get; }
            public NavigationDataExpression? Inner { get; }
            public IEntityType? EntityType { get; }
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public static TTarget FetchJoinEntity<TJoin, TTarget>(TJoin joinEntity, TTarget targetEntity)
        => targetEntity;
}
