// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using JetBrains.Annotations;
using Microsoft.EntityFrameworkCore.ChangeTracking.Internal;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using static System.Linq.Expressions.Expression;

namespace Microsoft.EntityFrameworkCore.Query;

/// <summary>
///     <para>
///         A class that compiles the shaper expression for given shaped query expression.
///     </para>
///     <para>
///         This type is typically used by database providers (and other extensions). It is generally
///         not used in application code.
///     </para>
/// </summary>
/// <remarks>
///     <para>
///         Materializer is a code which creates entity instance from the given property values.
///         It takes into account constructor bindings, fields, property access mode configured in the model when creating the instance.
///     </para>
///     <para>
///         Shaper is a code which generate result for the query from given scalar values based on the structure of projection.
///         A shaper can contain zero or more materializers inside it.
///     </para>
///     <para>
///         See <see href="https://aka.ms/efcore-docs-providers">Implementation of database providers and extensions</see>
///         and <see href="https://aka.ms/efcore-docs-how-query-works">How EF Core queries work</see> for more information and examples.
///     </para>
/// </remarks>
public abstract class ShapedQueryCompilingExpressionVisitor : ExpressionVisitor
{
    private static readonly PropertyInfo CancellationTokenMemberInfo
        = typeof(QueryContext).GetTypeInfo().GetProperty(nameof(QueryContext.CancellationToken))!;

    private readonly Expression _cancellationTokenParameter;
    private readonly StructuralTypeMaterializerInjector _structuralTypeMaterializerInjector;
    private readonly ConstantVerifyingExpressionVisitor _constantVerifyingExpressionVisitor;
    private readonly MaterializationConditionConstantLifter _materializationConditionConstantLifter;
    private bool _ownedEntitiesWithoutOwnerWarningReported;

    /// <summary>
    ///     Logs the warning when a tracking query projects an owned entity without its owner.
    ///     The warning is logged at most once during query compilation.
    /// </summary>
    protected virtual void ReportOwnedEntitiesWithoutOwner()
    {
        if (!_ownedEntitiesWithoutOwnerWarningReported)
        {
            QueryCompilationContext.Logger.OwnedEntitiesWithoutOwnerWarning();
            _ownedEntitiesWithoutOwnerWarningReported = true;
        }
    }

    /// <summary>
    ///     Classifies owned entity types according to whether their owners are present in the complete shaper.
    /// </summary>
    /// <param name="shaperExpression">The complete shaper expression.</param>
    /// <param name="ownerlessEntitiesCanBeResolved">
    ///     Whether ownerless entities have usable keys for identity resolution in
    ///     <see cref="QueryTrackingBehavior.NoTrackingWithIdentityResolution" /> queries.
    /// </param>
    protected virtual void PrepareOwnedEntityTracking(
        Expression shaperExpression,
        bool ownerlessEntitiesCanBeResolved = true)
    {
        _structuralTypeMaterializerInjector.CanResolveOwnerlessEntities = ownerlessEntitiesCanBeResolved;
        _structuralTypeMaterializerInjector.PrepareOwnedEntityTracking(shaperExpression);
    }

    /// <summary>
    ///     Determines whether the entity type's ownership classification permits it to participate in state-manager processing.
    /// </summary>
    /// <param name="entityType">The entity type.</param>
    /// <returns>
    ///     <see langword="true" /> if the ownership classification does not mark the entity as ownerless, or
    ///     ownerless-entity identity resolution is enabled for this query.
    /// </returns>
    protected virtual bool ShouldTrackEntity(IEntityType entityType)
        => _structuralTypeMaterializerInjector.ShouldTrackEntity(entityType);

    /// <summary>
    ///     Determines whether owned entities reachable through the navigation are materialized when the owner is present.
    /// </summary>
    /// <param name="navigation">The owned navigation.</param>
    /// <returns><see langword="true" /> if the navigation is implicitly materialized.</returns>
    protected virtual bool ShouldExpandOwnedNavigation(INavigation navigation)
        => navigation.IsEagerLoaded;

    /// <summary>
    ///     Creates a new instance of the <see cref="ShapedQueryCompilingExpressionVisitor" /> class.
    /// </summary>
    /// <param name="dependencies">Parameter object containing dependencies for this class.</param>
    /// <param name="queryCompilationContext">The query compilation context object to use.</param>
    protected ShapedQueryCompilingExpressionVisitor(
        ShapedQueryCompilingExpressionVisitorDependencies dependencies,
        QueryCompilationContext queryCompilationContext)
    {
        Dependencies = dependencies;
        QueryCompilationContext = queryCompilationContext;

        _structuralTypeMaterializerInjector =
            new StructuralTypeMaterializerInjector(
                this,
                dependencies.EntityMaterializerSource,
                dependencies.LiftableConstantFactory,
                queryCompilationContext.QueryTrackingBehavior,
                queryCompilationContext.SupportsPrecompiledQuery);

        _constantVerifyingExpressionVisitor = new ConstantVerifyingExpressionVisitor(dependencies.TypeMappingSource);
        _materializationConditionConstantLifter = new MaterializationConditionConstantLifter(dependencies.LiftableConstantFactory);

        _cancellationTokenParameter = queryCompilationContext.IsAsync
            ? MakeMemberAccess(
                QueryCompilationContext.QueryContextParameter,
                CancellationTokenMemberInfo)
            : (Expression)null!;
    }

    /// <summary>
    ///     Dependencies for this service.
    /// </summary>
    protected virtual ShapedQueryCompilingExpressionVisitorDependencies Dependencies { get; }

    /// <summary>
    ///     The query compilation context object for current compilation.
    /// </summary>
    protected virtual QueryCompilationContext QueryCompilationContext { get; }

    /// <inheritdoc />
    protected override Expression VisitExtension(Expression node)
    {
        if (node is ShapedQueryExpression shapedQueryExpression)
        {
            var serverEnumerable = VisitShapedQuery(shapedQueryExpression);

            return shapedQueryExpression.ResultCardinality switch
            {
                ResultCardinality.Enumerable => serverEnumerable,

                ResultCardinality.Single => QueryCompilationContext.IsAsync
                    ? Call(
                        SingleAsyncMethodInfo.MakeGenericMethod(serverEnumerable.Type.GetSequenceType()),
                        serverEnumerable,
                        _cancellationTokenParameter)
                    : Call(
                        EnumerableMethods.SingleWithoutPredicate.MakeGenericMethod(serverEnumerable.Type.GetSequenceType()),
                        serverEnumerable),

                ResultCardinality.SingleOrDefault => QueryCompilationContext.IsAsync
                    ? Call(
                        SingleOrDefaultAsyncMethodInfo.MakeGenericMethod(serverEnumerable.Type.GetSequenceType()),
                        serverEnumerable,
                        _cancellationTokenParameter)
                    : Call(
                        EnumerableMethods.SingleOrDefaultWithoutPredicate.MakeGenericMethod(
                            serverEnumerable.Type.GetSequenceType()),
                        serverEnumerable),

                _ => base.VisitExtension(node)
            };
        }

        return base.VisitExtension(node);
    }

    private static readonly MethodInfo SingleAsyncMethodInfo
        = typeof(ShapedQueryCompilingExpressionVisitor)
            .GetMethods()
            .Single(mi => mi.Name == nameof(SingleAsync) && mi.GetParameters().Length == 2);

    private static readonly MethodInfo SingleOrDefaultAsyncMethodInfo
        = typeof(ShapedQueryCompilingExpressionVisitor)
            .GetMethods()
            .Single(mi => mi.Name == nameof(SingleOrDefaultAsync) && mi.GetParameters().Length == 2);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public static async Task<TSource> SingleAsync<TSource>(
        IAsyncEnumerable<TSource> asyncEnumerable,
        CancellationToken cancellationToken = default)
    {
        var enumerator = asyncEnumerable.GetAsyncEnumerator(cancellationToken);
        await using var _ = enumerator.ConfigureAwait(false);

        if (!await enumerator.MoveNextAsync().ConfigureAwait(false))
        {
            throw new InvalidOperationException(CoreStrings.SequenceContainsNoElements);
        }

        var result = enumerator.Current;

        return await enumerator.MoveNextAsync().ConfigureAwait(false)
            ? throw new InvalidOperationException(CoreStrings.SequenceContainsMoreThanOneElement)
            : result;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public static async Task<TSource?> SingleOrDefaultAsync<TSource>(
        IAsyncEnumerable<TSource> asyncEnumerable,
        CancellationToken cancellationToken = default)
    {
        var enumerator = asyncEnumerable.GetAsyncEnumerator(cancellationToken);
        await using var _ = enumerator.ConfigureAwait(false);

        if (!await enumerator.MoveNextAsync().ConfigureAwait(false))
        {
            return default;
        }

        var result = enumerator.Current;

        return await enumerator.MoveNextAsync().ConfigureAwait(false)
            ? throw new InvalidOperationException(CoreStrings.SequenceContainsMoreThanOneElement)
            : result;
    }

    /// <summary>
    ///     Visits given shaped query expression to create an expression of enumerable.
    /// </summary>
    /// <param name="shapedQueryExpression">The shaped query expression to compile.</param>
    /// <returns>An expression of enumerable.</returns>
    protected abstract Expression VisitShapedQuery(ShapedQueryExpression shapedQueryExpression);

    /// <summary>
    ///     This method has been obsoleted, see <see cref="InjectStructuralTypeMaterializers" />.
    /// </summary>
    [Obsolete("Use InjectStructuralTypeMaterializers instead.", error: true)]
    protected virtual Expression InjectEntityMaterializers(Expression expression)
        => throw new UnreachableException();

    /// <summary>
    ///     Inject entity materializers in given shaper expression. <see cref="StructuralTypeShaperExpression" /> is replaced with materializer
    ///     expression for given entity.
    /// </summary>
    /// <param name="expression">The expression to inject entity materializers.</param>
    /// <returns>A expression with entity materializers injected.</returns>
    protected virtual Expression InjectStructuralTypeMaterializers(Expression expression)
    {
        VerifyNoClientConstant(expression);

        var materializerExpression = _structuralTypeMaterializerInjector.Inject(expression);
        if (QueryCompilationContext.SupportsPrecompiledQuery)
        {
            materializerExpression = _materializationConditionConstantLifter.Visit(materializerExpression);
        }

        return materializerExpression;
    }

    private sealed class MaterializationConditionConstantLifter(ILiftableConstantFactory liftableConstantFactory) : ExpressionVisitor
    {
        private static readonly MethodInfo ServiceProviderGetService =
            typeof(IServiceProvider).GetMethod(nameof(IServiceProvider.GetService), [typeof(Type)])!;

        protected override Expression VisitConstant(ConstantExpression node)
            => node switch
            {
                { Value: IEntityType entityTypeValue } => liftableConstantFactory.CreateLiftableConstant(
                    node.Value,
                    LiftableConstantExpressionHelpers.BuildMemberAccessLambdaForStructuralType(entityTypeValue),
                    entityTypeValue.ShortName() + "EntityType",
                    node.Type),
                { Value: IComplexType complexTypeValue } => liftableConstantFactory.CreateLiftableConstant(
                    node.Value,
                    LiftableConstantExpressionHelpers.BuildMemberAccessLambdaForStructuralType(complexTypeValue),
                    complexTypeValue.ShortName() + "ComplexType",
                    node.Type),
                { Value: IProperty propertyValue } => liftableConstantFactory.CreateLiftableConstant(
                    node.Value,
                    LiftableConstantExpressionHelpers.BuildMemberAccessLambdaForProperty(propertyValue),
                    propertyValue.Name + "Property",
                    node.Type),
                _ => base.VisitConstant(node)
            };

        protected override Expression VisitBinary(BinaryExpression node)
        {
            var left = Visit(node.Left);
            var right = Visit(node.Right);
            var conversion = (LambdaExpression?)Visit(node.Conversion);

            return node.NodeType is ExpressionType.Assign
                && left is MemberExpression { Member: FieldInfo { IsInitOnly: true } } initFieldMember
                    ? initFieldMember.Assign(right)
                    : node.Update(left, conversion, right);
        }

        protected override Expression VisitExtension(Expression node)
            => node is LiftableConstantExpression ? node : base.VisitExtension(node);
    }

    /// <summary>
    ///     Verifies that the given shaper expression does not contain client side constant which could cause memory leak.
    /// </summary>
    /// <param name="expression">An expression to verify.</param>
    protected virtual void VerifyNoClientConstant(Expression expression)
        => _constantVerifyingExpressionVisitor.Visit(expression);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [UsedImplicitly, EntityFrameworkInternal]
    public static Exception CreateNullKeyValueInNoTrackingQuery(
        IEntityType entityType,
        IReadOnlyList<IProperty> properties,
        object?[] keyValues)
    {
        var index = -1;
        for (var i = 0; i < keyValues.Length; i++)
        {
            if (keyValues[i] == null)
            {
                index = i;
                break;
            }
        }

        var property = properties[index];

        throw new InvalidOperationException(
            CoreStrings.InvalidKeyValue(entityType.DisplayName(), property.Name));
    }

    private sealed class ConstantVerifyingExpressionVisitor(ITypeMappingSource typeMappingSource) : ExpressionVisitor
    {
        private bool ValidConstant(ConstantExpression constantExpression)
            => constantExpression.Value == null
                || typeMappingSource.FindMapping(constantExpression.Type) != null
                || constantExpression.Value is Array { Length: 0 };

        protected override Expression VisitConstant(ConstantExpression node)
            => !ValidConstant(node)
                ? throw new InvalidOperationException(
                    CoreStrings.ClientProjectionCapturingConstantInTree(node.Type.DisplayName()))
                : (Expression)node;

        protected override Expression VisitMethodCall(MethodCallExpression node)
        {
            if (RemoveConvert(node.Object) is ConstantExpression constantInstance
                && !ValidConstant(constantInstance))
            {
                throw new InvalidOperationException(
                    CoreStrings.ClientProjectionCapturingConstantInMethodInstance(
                        constantInstance.Type.DisplayName(),
                        node.Method.Name));
            }

            foreach (var argument in node.Arguments)
            {
                if (RemoveConvert(argument) is ConstantExpression constantArgument
                    && !ValidConstant(constantArgument))
                {
                    throw new InvalidOperationException(
                        CoreStrings.ClientProjectionCapturingConstantInMethodArgument(
                            constantArgument.Type.DisplayName(),
                            node.Method.Name));
                }
            }

            return base.VisitMethodCall(node);
        }

        protected override Expression VisitExtension(Expression node)
            => node is StructuralTypeShaperExpression or ProjectionBindingExpression
                ? node
                : base.VisitExtension(node);

        private static Expression? RemoveConvert(Expression? expression)
        {
            while (expression is { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked })
            {
                expression = RemoveConvert(((UnaryExpression)expression).Operand);
            }

            return expression;
        }
    }

    /// <summary>
    ///     Called after a structural type is materialized, but before it's handed off to the change tracker.
    /// </summary>
    public virtual void AddStructuralTypeInitialization(
        StructuralTypeShaperExpression shaper,
        ParameterExpression instanceVariable,
        List<ParameterExpression> variables,
        List<Expression> expressions)
    {
    }

    private sealed class StructuralTypeMaterializerInjector(
        ShapedQueryCompilingExpressionVisitor shapedQueryCompiler,
        IStructuralTypeMaterializerSource materializerSource,
        ILiftableConstantFactory liftableConstantFactory,
        QueryTrackingBehavior queryTrackingBehavior,
        bool supportsPrecompiledQuery)
        : ExpressionVisitor
    {
        private static readonly ConstructorInfo MaterializationContextConstructor
            = typeof(MaterializationContext).GetConstructors().Single(ci => ci.GetParameters().Length == 2);

        private static readonly PropertyInfo DbContextMemberInfo
            = typeof(QueryContext).GetProperty(nameof(QueryContext.Context))!;

        private static readonly PropertyInfo EntityMemberInfo
            = typeof(InternalEntityEntry).GetProperty(nameof(InternalEntityEntry.Entity))!;

        private static readonly PropertyInfo EntityTypeMemberInfo
            = typeof(InternalEntityEntry).GetProperty(nameof(InternalEntityEntry.EntityType))!;

        private static readonly MethodInfo TryGetEntryMethodInfo
            = typeof(QueryContext).GetMethods()
                .Single(mi => mi.GetParameters().Length == 4 && mi.Name == nameof(QueryContext.TryGetEntry));

        private static readonly MethodInfo StartTrackingMethodInfo
            = typeof(QueryContext).GetMethod(
                nameof(QueryContext.StartTracking), [typeof(IEntityType), typeof(object), typeof(ISnapshot).MakeByRefType()])!;

        private static readonly MethodInfo CreateNullKeyValueInNoTrackingQueryMethod
            = typeof(ShapedQueryCompilingExpressionVisitor)
                .GetMethod(nameof(CreateNullKeyValueInNoTrackingQuery))!;

        private static readonly MethodInfo EntityTypeFindPrimaryKeyMethod =
            typeof(IEntityType).GetMethod(nameof(IEntityType.FindPrimaryKey), [])!;

        private readonly bool _queryStateManager =
            queryTrackingBehavior is QueryTrackingBehavior.TrackAll or QueryTrackingBehavior.NoTrackingWithIdentityResolution;

        private readonly ISet<IEntityType> _visitedEntityTypes = new HashSet<IEntityType>();
        private readonly ISet<IEntityType> _ownedEntityTypesWithoutOwner = new HashSet<IEntityType>();
        private readonly MaterializationConditionConstantLifter _materializationConditionConstantLifter = new(liftableConstantFactory);
        private int _currentEntityIndex;

        public bool CanResolveOwnerlessEntities { get; set; } = true;

        public Expression Inject(Expression expression)
        {
            PrepareOwnedEntityTracking(expression);

            return Visit(expression);
        }

        public void PrepareOwnedEntityTracking(Expression expression)
        {
            var visitor = new StructuralTypeShaperFindingExpressionVisitor();
            visitor.Visit(expression);

            foreach (var entityType in visitor.EntityTypes)
            {
                foreach (var baseType in entityType.GetAllBaseTypesInclusive())
                {
                    _visitedEntityTypes.Add(baseType);
                }
            }

            // Owned navigations are materialized with their owner, even when the provider adds their shapers later.
            var entityTypesToExpand = _visitedEntityTypes.ToArray();
            var expandedEntityTypes = new HashSet<IEntityType>();
            foreach (var entityType in entityTypesToExpand)
            {
                if (HasTrackedOwner(entityType))
                {
                    AddOwnedEntityTypes(entityType);
                }
            }

            foreach (var entityType in _visitedEntityTypes)
            {
                if (entityType.FindOwnership() is { } ownership
                    && !HasTrackedOwner(ownership.PrincipalEntityType))
                {
                    _ownedEntityTypesWithoutOwner.Add(entityType);
                }
            }

            if (queryTrackingBehavior == QueryTrackingBehavior.TrackAll
                && _ownedEntityTypesWithoutOwner.Count > 0)
            {
                shapedQueryCompiler.ReportOwnedEntitiesWithoutOwner();
            }

            bool HasTrackedOwner(IEntityType? owner)
            {
                if (owner == null)
                {
                    return false;
                }

                if (!_visitedEntityTypes.Contains(owner))
                {
                    return HasTrackedOwner(owner.BaseType);
                }

                return owner.FindOwnership() is not { } ownerOwnership
                    || HasTrackedOwner(ownerOwnership.PrincipalEntityType);
            }

            void AddOwnedEntityTypes(IEntityType owner)
            {
                if (!expandedEntityTypes.Add(owner))
                {
                    return;
                }

                foreach (var ownerType in owner.GetDerivedTypesInclusive())
                {
                    foreach (var ownership in ownerType.GetReferencingForeignKeys()
                                 .Where(fk => fk.IsOwnership
                                     && fk.PrincipalEntityType == ownerType
                                     && fk.PrincipalToDependent is { } navigation
                                     && shapedQueryCompiler.ShouldExpandOwnedNavigation(navigation)))
                    {
                        var ownedEntityType = ownership.DeclaringEntityType;
                        foreach (var baseType in ownedEntityType.GetAllBaseTypesInclusive())
                        {
                            _visitedEntityTypes.Add(baseType);
                        }

                        AddOwnedEntityTypes(ownedEntityType);
                    }
                }
            }
        }

        public bool ShouldTrackEntity(IEntityType entityType)
            => (queryTrackingBehavior == QueryTrackingBehavior.NoTrackingWithIdentityResolution && CanResolveOwnerlessEntities)
                || !_ownedEntityTypesWithoutOwner.Contains(entityType);

        protected override Expression VisitExtension(Expression node)
            => node is StructuralTypeShaperExpression shaper
                ? ProcessStructuralTypeShaper(shaper)
                : base.VisitExtension(node);

        private Expression ProcessStructuralTypeShaper(StructuralTypeShaperExpression shaper)
        {
            _currentEntityIndex++;

            var expressions = new List<Expression>();
            var variables = new List<ParameterExpression>();

            var typeBase = shaper.StructuralType;
            var clrType = shaper.Type;

            var materializationContextVariable = Variable(
                typeof(MaterializationContext),
                "materializationContext" + _currentEntityIndex);
            variables.Add(materializationContextVariable);
            expressions.Add(
                Assign(
                    materializationContextVariable,
                    New(
                        MaterializationContextConstructor,
                        shaper.ValueBufferExpression,
                        MakeMemberAccess(QueryCompilationContext.QueryContextParameter, DbContextMemberInfo))));

            var valueBufferExpression = Call(materializationContextVariable, MaterializationContext.GetValueBufferMethod);

            var primaryKey = typeBase is IEntityType entityType ? entityType.FindPrimaryKey() : null;

            var concreteEntityTypeVariable = Variable(
                typeBase is IEntityType ? typeof(IEntityType) : typeof(IComplexType),
                "entityType" + _currentEntityIndex);
            variables.Add(concreteEntityTypeVariable);

            var instanceVariable = Variable(clrType, "instance" + _currentEntityIndex);
            variables.Add(instanceVariable);
            expressions.Add(Assign(instanceVariable, Default(clrType)));

            if (_queryStateManager
                && (typeBase is not IEntityType trackedEntityType || ShouldTrackEntity(trackedEntityType))
                && primaryKey != null)
            {
                var entryVariable = Variable(typeof(InternalEntityEntry), "entry" + _currentEntityIndex);
                var hasNullKeyVariable = Variable(typeof(bool), "hasNullKey" + _currentEntityIndex);
                variables.Add(entryVariable);
                variables.Add(hasNullKeyVariable);

                var resolverPrm = Parameter(typeof(MaterializerLiftableConstantContext), "c");
                expressions.Add(
                    Assign(
                        entryVariable,
                        Call(
                            QueryCompilationContext.QueryContextParameter,
                            TryGetEntryMethodInfo,
                            supportsPrecompiledQuery
                                ? liftableConstantFactory.CreateLiftableConstant(
                                    primaryKey,
                                    Lambda<Func<MaterializerLiftableConstantContext, object>>(
                                        Call(
                                            LiftableConstantExpressionHelpers.BuildMemberAccessForEntityOrComplexType(
                                                typeBase, resolverPrm),
                                            EntityTypeFindPrimaryKeyMethod),
                                        resolverPrm),
                                    typeBase.ShortName() + "Key",
                                    typeof(IKey))
                                : Constant(primaryKey),
                            NewArrayInit(
                                typeof(object),
                                primaryKey.Properties
                                    .Select(p => valueBufferExpression.CreateValueBufferReadValueExpression(
                                        typeof(object),
                                        p.GetIndex(),
                                        p))),
                            Constant(!shaper.IsNullable),
                            hasNullKeyVariable)));

                expressions.Add(
                    IfThen(
                        Not(hasNullKeyVariable),
                        IfThenElse(
                            NotEqual(entryVariable, Default(typeof(InternalEntityEntry))),
                            Block(
                                Assign(concreteEntityTypeVariable, MakeMemberAccess(entryVariable, EntityTypeMemberInfo)),
                                Assign(
                                    instanceVariable, Convert(
                                        MakeMemberAccess(entryVariable, EntityMemberInfo),
                                        clrType))),
                            MaterializeEntity(
                                shaper, materializationContextVariable, concreteEntityTypeVariable, instanceVariable,
                                entryVariable))));
            }
            else
            {
                if (primaryKey != null
                    && typeBase is IEntityType ownerlessEntityType
                    && !ShouldTrackEntity(ownerlessEntityType)
                    && !shaper.IsNullable)
                {
                    expressions.Add(
                        MaterializeEntity(
                            shaper, materializationContextVariable, concreteEntityTypeVariable, instanceVariable,
                            null));
                }
                else if (primaryKey != null)
                {
                    if (shaper.IsNullable)
                    {
                        expressions.Add(
                            IfThen(
                                primaryKey.Properties.Select(p => NotEqual(
                                        valueBufferExpression.CreateValueBufferReadValueExpression(typeof(object), p.GetIndex(), p),
                                        Constant(null)))
                                    .Aggregate(AndAlso),
                                MaterializeEntity(
                                    shaper, materializationContextVariable, concreteEntityTypeVariable,
                                    instanceVariable,
                                    null)));
                    }
                    else
                    {
                        var keyValuesVariable = Variable(typeof(object[]), "keyValues" + _currentEntityIndex);
                        var resolverPrm = Parameter(typeof(MaterializerLiftableConstantContext), "c");

                        expressions.Add(
                            IfThenElse(
                                primaryKey.Properties.Select(p => NotEqual(
                                        valueBufferExpression.CreateValueBufferReadValueExpression(typeof(object), p.GetIndex(), p),
                                        Constant(null)))
                                    .Aggregate(AndAlso),
                                MaterializeEntity(
                                    shaper, materializationContextVariable, concreteEntityTypeVariable,
                                    instanceVariable,
                                    null),
                                Block(
                                    [keyValuesVariable],
                                    Assign(
                                        keyValuesVariable,
                                        NewArrayInit(
                                            typeof(object),
                                            primaryKey.Properties.Select(p => valueBufferExpression.CreateValueBufferReadValueExpression(
                                                typeof(object), p.GetIndex(), p)))),
                                    Call(
                                        CreateNullKeyValueInNoTrackingQueryMethod,
                                        supportsPrecompiledQuery
                                            ? liftableConstantFactory.CreateLiftableConstant(
                                                typeBase,
                                                LiftableConstantExpressionHelpers.BuildMemberAccessLambdaForStructuralType(typeBase),
                                                typeBase.ShortName() + "EntityType",
                                                typeof(IEntityType))
                                            : Constant(typeBase),
                                        supportsPrecompiledQuery
                                            ? liftableConstantFactory.CreateLiftableConstant(
                                                primaryKey.Properties,
                                                Lambda<Func<MaterializerLiftableConstantContext, object>>(
                                                    Property(
                                                        Call(
                                                            LiftableConstantExpressionHelpers.BuildMemberAccessForEntityOrComplexType(
                                                                typeBase, resolverPrm),
                                                            EntityTypeFindPrimaryKeyMethod),
                                                        nameof(IKey.Properties)),
                                                    resolverPrm),
                                                typeBase.ShortName() + "PrimaryKeyProperties",
                                                typeof(IReadOnlyList<IProperty>))
                                            : Constant(primaryKey.Properties),
                                        keyValuesVariable))));
                    }
                }
                else
                {
                    expressions.Add(
                        MaterializeEntity(
                            shaper, materializationContextVariable, concreteEntityTypeVariable, instanceVariable,
                            null));
                }
            }

            expressions.Add(instanceVariable);
            return Block(variables, expressions);
        }

        private Expression MaterializeEntity(
            StructuralTypeShaperExpression shaper,
            ParameterExpression materializationContextVariable,
            ParameterExpression concreteEntityTypeVariable,
            ParameterExpression instanceVariable,
            ParameterExpression? entryVariable)
        {
            var structuralType = shaper.StructuralType;

            var expressions = new List<Expression>();
            var variables = new List<ParameterExpression>();

            var shadowValuesVariable = Variable(
                typeof(ISnapshot),
                "shadowSnapshot" + _currentEntityIndex);
            variables.Add(shadowValuesVariable);
            expressions.Add(
                Assign(
                    shadowValuesVariable,
                    supportsPrecompiledQuery
                        ? liftableConstantFactory.CreateLiftableConstant(
                            Snapshot.Empty,
                            static _ => Snapshot.Empty,
                            "emptySnapshot",
                            typeof(ISnapshot))
                        : Constant(Snapshot.Empty, typeof(ISnapshot))));

            var returnType = shaper.Type;
            var valueBufferExpression = Call(materializationContextVariable, MaterializationContext.GetValueBufferMethod);

            var materializationConditionBody = ReplacingExpressionVisitor.Replace(
                shaper.MaterializationCondition.Parameters[0],
                valueBufferExpression,
                shaper.MaterializationCondition.Body);

            var expressionContext = (returnType, shaper.IsNullable, materializationContextVariable, concreteEntityTypeVariable,
                shadowValuesVariable);
            expressions.Add(Assign(concreteEntityTypeVariable, materializationConditionBody));

            var (primaryKey, concreteStructuralTypes) = structuralType is IEntityType entityType
                ? (entityType.FindPrimaryKey(), entityType.GetConcreteDerivedTypesInclusive().Cast<ITypeBase>().ToArray())
                : (null, [structuralType]);

            var switchCases = new SwitchCase[concreteStructuralTypes.Length];
            for (var i = 0; i < concreteStructuralTypes.Length; i++)
            {
                var concreteStructuralType = concreteStructuralTypes[i];
                switchCases[i] = SwitchCase(
                    CreateFullMaterializeExpression(concreteStructuralTypes[i], expressionContext),
                    supportsPrecompiledQuery
                        ? liftableConstantFactory.CreateLiftableConstant(
                            concreteStructuralTypes[i],
                            LiftableConstantExpressionHelpers.BuildMemberAccessLambdaForStructuralType(concreteStructuralType),
                            concreteStructuralType.ShortName() + (structuralType is IEntityType ? "EntityType" : "ComplexType"),
                            structuralType is IEntityType ? typeof(IEntityType) : typeof(IComplexType))
                        : Constant(concreteStructuralTypes[i], structuralType is IEntityType ? typeof(IEntityType) : typeof(IComplexType)));
            }

            var materializationExpression = Switch(
                concreteEntityTypeVariable,
                Default(returnType),
                switchCases);

            expressions.Add(Assign(instanceVariable, materializationExpression));

            shapedQueryCompiler.AddStructuralTypeInitialization(shaper, instanceVariable, variables, expressions);

            if (_queryStateManager && entryVariable is not null && primaryKey is not null)
            {
                if (structuralType is IEntityType entityType2)
                {
                    foreach (var et in entityType2.GetAllBaseTypes().Concat(entityType2.GetDerivedTypesInclusive()))
                    {
                        _visitedEntityTypes.Add(et);
                    }
                }

                var shouldTrackEntity = structuralType is not IEntityType trackedEntityType
                    || trackedEntityType.GetConcreteDerivedTypesInclusive().All(ShouldTrackEntity);

                expressions.Add(
                    Assign(
                        entryVariable!,
                        Condition(
                            Equal(concreteEntityTypeVariable, Default(typeof(IEntityType))),
                            Default(typeof(InternalEntityEntry)),
                            shouldTrackEntity
                                ? Block(
                                    Assign(
                                        entryVariable!,
                                        Call(
                                            QueryCompilationContext.QueryContextParameter,
                                            StartTrackingMethodInfo,
                                            concreteEntityTypeVariable,
                                            instanceVariable,
                                            shadowValuesVariable)),
                                    Assign(instanceVariable, Convert(MakeMemberAccess(entryVariable!, EntityMemberInfo), returnType)),
                                    entryVariable!)
                                : Default(typeof(InternalEntityEntry)))));
            }

            expressions.Add(instanceVariable);

            return Block(
                returnType,
                variables,
                expressions);
        }

        private sealed class StructuralTypeShaperFindingExpressionVisitor : ExpressionVisitor
        {
            public HashSet<IEntityType> EntityTypes { get; } = [];

            protected override Expression VisitExtension(Expression node)
            {
                if (node is StructuralTypeShaperExpression { StructuralType: IEntityType entityType })
                {
                    EntityTypes.Add(entityType);
                }

                return base.VisitExtension(node);
            }
        }

        private BlockExpression CreateFullMaterializeExpression(
            ITypeBase concreteStructuralType,
            (Type ReturnType,
                bool IsNullable,
                ParameterExpression MaterializationContextVariable,
                ParameterExpression ConcreteEntityTypeVariable,
                ParameterExpression ShadowValuesVariable) materializeExpressionContext)
        {
            var (returnType,
                nullable,
                materializationContextVariable,
                _,
                shadowValuesVariable) = materializeExpressionContext;

            var blockExpressions = new List<Expression>(2);

            var materializerQueryTrackingBehavior = concreteStructuralType is IEntityType trackedEntityType
                && !ShouldTrackEntity(trackedEntityType)
                    ? QueryTrackingBehavior.NoTracking
                    : queryTrackingBehavior;

            var materializer = materializerSource
                .CreateMaterializeExpression(
                    new StructuralTypeMaterializerSourceParameters(
                        concreteStructuralType, "instance", returnType, nullable, materializerQueryTrackingBehavior), materializationContextVariable);

            if (_queryStateManager
                && concreteStructuralType is IRuntimeEntityType { ShadowPropertyCount: > 0 } runtimeEntityType)
            {
                var valueBufferExpression = Call(
                    materializationContextVariable, MaterializationContext.GetValueBufferMethod);

                var shadowProperties = ((IEnumerable<IPropertyBase>)runtimeEntityType.GetProperties())
                    .Concat(runtimeEntityType.GetNavigations())
                    .Concat(runtimeEntityType.GetSkipNavigations())
                    .Where(n => n.IsShadowProperty())
                    .OrderBy(e => e.GetShadowIndex());

                // When we have a discriminator on a (table splitting) complex type (for the null/empty distinction), the entity type
                // has ShadowPropertyCount > 0 so end up here, but we don't actually support materializing shadow properties on
                // complex types (the LINQ just above doesn't include them, #35613).
                // So make sure there really are shadow properties to be materialized.
                if (shadowProperties.Any())
                {
                    blockExpressions.Add(
                        Assign(
                            shadowValuesVariable,
                            ShadowValuesFactoryFactory.Instance.CreateConstructorExpression(
                                runtimeEntityType,
                                NewArrayInit(
                                    typeof(object),
                                    shadowProperties.Select(p =>
                                        Convert(
                                            p is IProperty { IsAutoLoaded: false }
                                                ? (p.Sentinel is null ? Default(p.ClrType) : Constant(p.Sentinel, p.ClrType))
                                                : valueBufferExpression.CreateValueBufferReadValueExpression(
                                                    p.ClrType, p.GetIndex(), p), typeof(object)))))));
                }
            }

            materializer = materializer.Type == returnType
                ? materializer
                : Convert(materializer, returnType);
            blockExpressions.Add(materializer);

            return Block(blockExpressions);
        }
    }
}
