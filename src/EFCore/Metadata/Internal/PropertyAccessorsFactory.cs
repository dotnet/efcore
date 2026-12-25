// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.ExceptionServices;
using JetBrains.Annotations;
using Microsoft.EntityFrameworkCore.ChangeTracking.Internal;
using Microsoft.EntityFrameworkCore.Internal;

namespace Microsoft.EntityFrameworkCore.Metadata.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public class PropertyAccessorsFactory
{
    private PropertyAccessorsFactory()
    {
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static readonly PropertyAccessorsFactory Instance = new();

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual PropertyAccessors Create(IPropertyBase propertyBase)
        => (PropertyAccessors)GenericCreate
            .MakeGenericMethod(propertyBase.ClrType)
            .Invoke(null, [propertyBase])!;

    private static readonly MethodInfo GenericCreate
        = typeof(PropertyAccessorsFactory).GetMethod(nameof(CreateGeneric), BindingFlags.Static | BindingFlags.NonPublic)!;

    [UsedImplicitly]
    private static PropertyAccessors CreateGeneric<TProperty>(IPropertyBase propertyBase)
    {
        CreateExpressions<TProperty>(
            propertyBase,
            out var currentValueGetter,
            out var preStoreGeneratedCurrentValueGetter,
            out var originalValueGetter,
            out var relationshipSnapshotGetter);

        return new PropertyAccessors(
            propertyBase,
            currentValueGetter.Compile(),
            preStoreGeneratedCurrentValueGetter.Compile(),
            originalValueGetter?.Compile(),
            relationshipSnapshotGetter.Compile());
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual void Create(
        IPropertyBase propertyBase,
        out Expression currentValueGetter,
        out Expression preStoreGeneratedCurrentValueGetter,
        out Expression? originalValueGetter,
        out Expression relationshipSnapshotGetter)
    {
        var boundMethod = GenericCreateExpressions.MakeGenericMethod(propertyBase.ClrType);

        try
        {
            var parameters = new object?[] { propertyBase, null, null, null, null };
            boundMethod.Invoke(null, parameters);
            currentValueGetter = (Expression)parameters[1]!;
            preStoreGeneratedCurrentValueGetter = (Expression)parameters[2]!;
            originalValueGetter = (Expression?)parameters[3];
            relationshipSnapshotGetter = (Expression)parameters[4]!;
        }
        catch (TargetInvocationException e) when (e.InnerException != null)
        {
            ExceptionDispatchInfo.Capture(e.InnerException).Throw();
            throw;
        }
    }

    private static readonly MethodInfo GenericCreateExpressions
        = typeof(PropertyAccessorsFactory).GetMethod(nameof(CreateExpressions), BindingFlags.Static | BindingFlags.NonPublic)!;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static readonly MethodInfo GetOrdinalsMethod
        = typeof(IInternalEntry).GetMethod(nameof(IInternalEntry.GetOrdinals), Type.EmptyTypes)!;

    private static void CreateExpressions<TProperty>(
        IPropertyBase propertyBase,
        out Expression<Func<IInternalEntry, TProperty>> currentValueGetter,
        out Expression<Func<IInternalEntry, TProperty>> preStoreGeneratedCurrentValueGetter,
        out Expression<Func<IInternalEntry, TProperty>>? originalValueGetter,
        out Expression<Func<IInternalEntry, TProperty>> relationshipSnapshotGetter)
    {
        currentValueGetter = CreateCurrentValueGetter<TProperty>(propertyBase, useStoreGeneratedValues: true);
        preStoreGeneratedCurrentValueGetter = CreateCurrentValueGetter<TProperty>(propertyBase, useStoreGeneratedValues: false);
        originalValueGetter = propertyBase is not IProperty property ? null : CreateOriginalValueGetter<TProperty>(property);
        relationshipSnapshotGetter = CreateRelationshipSnapshotGetter<TProperty>(propertyBase);
    }

    private static Expression<Func<IInternalEntry, TProperty>> CreateCurrentValueGetter<TProperty>(
        IPropertyBase propertyBase,
        bool useStoreGeneratedValues)
    {
        var entityClrType = propertyBase.DeclaringType.ContainingEntityType.ClrType;
        var entryParameter = Expression.Parameter(typeof(IInternalEntry), "entry");
        var propertyIndex = propertyBase.GetIndex();
        var shadowIndex = propertyBase.GetShadowIndex();
        var storeGeneratedIndex = propertyBase.GetStoreGeneratedIndex();
        Expression currentValueExpression;
        Expression hasSentinelValueExpression;

        if (shadowIndex >= 0)
        {
            currentValueExpression = Expression.Call(
                entryParameter,
                InternalEntryBase.MakeReadShadowValueMethod(typeof(TProperty)),
                Expression.Constant(shadowIndex));
            hasSentinelValueExpression = currentValueExpression.MakeHasSentinel(propertyBase);
        }
        else
        {
            var convertedExpression = Expression.Convert(
                Expression.Property(entryParameter, nameof(IInternalEntry.Entity)),
                entityClrType);
            var indicesExpression = Expression.Call(entryParameter, GetOrdinalsMethod);
            var memberInfo = propertyBase.GetMemberInfo(forMaterialization: false, forSet: false);

            currentValueExpression = CreateMemberAccess(
                propertyBase, convertedExpression, indicesExpression, memberInfo, fromDeclaringType: false, fromEntity: true);
            hasSentinelValueExpression = currentValueExpression.MakeHasSentinel(propertyBase);

            if (currentValueExpression.Type != typeof(TProperty))
            {
                if (currentValueExpression.Type.IsNullableType()
                    && !typeof(TProperty).IsNullableType())
                {
                    var nullableValue = Expression.Variable(currentValueExpression.Type, "nullableValue");

                    currentValueExpression = Expression.Block(
                        [nullableValue],
                        new List<Expression>
                        {
                            Expression.Assign(
                                nullableValue,
                                currentValueExpression),
                            currentValueExpression.Type.IsValueType
                                ? Expression.Condition(
                                    Expression.MakeMemberAccess(
                                        nullableValue,
                                        nullableValue.Type.GetProperty("HasValue")!),
                                    Expression.Convert(nullableValue, typeof(TProperty)),
                                    Expression.Default(typeof(TProperty)))
                                : Expression.Condition(
                                    Expression.ReferenceEqual(nullableValue, Expression.Constant(null)),
                                    Expression.Default(typeof(TProperty)),
                                    Expression.Convert(nullableValue, typeof(TProperty)))
                        });
                }
                else
                {
                    currentValueExpression = Expression.Convert(currentValueExpression, typeof(TProperty));
                }
            }
        }

        if (useStoreGeneratedValues && storeGeneratedIndex >= 0)
        {
            currentValueExpression = Expression.Condition(
                Expression.Call(
                    entryParameter,
                    InternalEntryBase.FlaggedAsStoreGeneratedMethod,
                    Expression.Constant(propertyIndex)),
                Expression.Call(
                    entryParameter,
                    InternalEntryBase.MakeReadStoreGeneratedValueMethod(typeof(TProperty)),
                    Expression.Constant(storeGeneratedIndex)),
                Expression.Condition(
                    Expression.AndAlso(
                        Expression.Call(
                            entryParameter,
                            InternalEntryBase.FlaggedAsTemporaryMethod,
                            Expression.Constant(propertyIndex)),
                        hasSentinelValueExpression),
                    Expression.Call(
                        entryParameter,
                        InternalEntryBase.MakeReadTemporaryValueMethod(typeof(TProperty)),
                        Expression.Constant(storeGeneratedIndex)),
                    currentValueExpression));
        }

        return Expression.Lambda<Func<IInternalEntry, TProperty>>(
            currentValueExpression,
            entryParameter);
    }

    private static Expression<Func<IInternalEntry, TProperty>> CreateOriginalValueGetter<TProperty>(IProperty property)
    {
        var entryParameter = Expression.Parameter(typeof(IInternalEntry), "entry");
        var originalValuesIndex = property.GetOriginalValueIndex();

        return Expression.Lambda<Func<IInternalEntry, TProperty>>(
            originalValuesIndex >= 0
                ? Expression.Call(
                    entryParameter,
                    InternalEntryBase.MakeReadOriginalValueMethod(typeof(TProperty)),
                    Expression.Constant(property),
                    Expression.Constant(originalValuesIndex))
                : Expression.Block(
                    Expression.Throw(
                        Expression.Constant(
                            new InvalidOperationException(
                                CoreStrings.OriginalValueNotTracked(property.Name, property.DeclaringType.DisplayName())))),
                    Expression.Constant(default(TProperty), typeof(TProperty))),
            entryParameter);
    }

    private static Expression<Func<IInternalEntry, TProperty>> CreateRelationshipSnapshotGetter<TProperty>(IPropertyBase propertyBase)
    {
        var entryParameter = Expression.Parameter(typeof(IInternalEntry), "entry");
        var relationshipIndex = (propertyBase as IProperty)?.GetRelationshipIndex() ?? -1;

        return Expression.Lambda<Func<IInternalEntry, TProperty>>(
            relationshipIndex >= 0
                ? Expression.Call(
                    Expression.Convert(entryParameter, typeof(InternalEntityEntry)),
                    InternalEntityEntry.MakeReadRelationshipSnapshotValueMethod(typeof(TProperty)),
                    Expression.Constant(propertyBase),
                    Expression.Constant(relationshipIndex))
                : Expression.Call(
                    entryParameter,
                    InternalEntryBase.MakeGetCurrentValueMethod(typeof(TProperty)),
                    Expression.Constant(propertyBase)),
            entryParameter);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static readonly MethodInfo ContainsKeyMethod =
        typeof(IDictionary<string, object>).GetMethod(nameof(IDictionary<,>.ContainsKey), [typeof(string)])!;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static Expression CreateMemberAccess(
        IPropertyBase? property,
        Expression instanceExpression,
        Expression indicesExpression,
        MemberInfo memberInfo,
        bool fromDeclaringType,
        bool fromEntity,
        bool addNullCheck = true,
        bool shouldThrowIfMissing = true)
    {
        Check.DebugAssert(!fromEntity || !fromDeclaringType, "fromEntity and fromDeclaringType can't both be true");

        if (!fromDeclaringType
            && property?.DeclaringType is IRuntimeComplexType complexType)
        {
            switch (complexType.ComplexProperty)
            {
                case { IsCollection: true } complexProperty when fromEntity:
                    instanceExpression = CreateComplexCollectionElementAccess(
                        complexProperty, instanceExpression, indicesExpression, fromDeclaringType, fromEntity,
                        shouldThrowIfMissing, out var isMissingExpression);

                    if (isMissingExpression != null)
                    {
                        instanceExpression = Expression.Condition(
                            isMissingExpression,
                            Expression.Default(instanceExpression.Type),
                            instanceExpression);
                    }

                    break;
                case { IsCollection: false } complexProperty:
                    instanceExpression = CreateMemberAccess(
                        complexProperty,
                        instanceExpression,
                        indicesExpression,
                        complexProperty.GetMemberInfo(forMaterialization: false, forSet: false),
                        fromDeclaringType,
                        fromEntity,
                        addNullCheck);
                    break;
                default:
                    addNullCheck = false;
                    break;
            }
        }
        else
        {
            addNullCheck = false;
        }

        Expression? memberAccess;
        if (property?.IsIndexerProperty() == true)
        {
            memberAccess = Expression.MakeIndex(
                instanceExpression, (PropertyInfo)memberInfo, [Expression.Constant(property.Name)]);

            if (property.DeclaringType.IsPropertyBag)
            {
                memberAccess = Expression.Condition(
                    Expression.Call(
                        instanceExpression, ContainsKeyMethod, Expression.Constant(property.Name)),
                    memberAccess,
                    memberAccess.Type.GetDefaultValueConstant());
            }
        }
        else
        {
            memberAccess = instanceExpression.MakeMemberAccess(memberInfo);
        }

        return !addNullCheck || (instanceExpression.Type.IsValueType && !instanceExpression.Type.IsNullableValueType()) ? memberAccess : Expression.Condition( Expression.Equal(instanceExpression, Expression.Constant(null)), Expression.Default(memberInfo.GetMemberType()), memberAccess);
    }

    private static readonly MethodInfo ComplexCollectionNotInitializedMethod
        = typeof(CoreStrings).GetMethod(nameof(CoreStrings.ComplexCollectionNotInitialized), BindingFlags.Static | BindingFlags.Public)!;

    private static readonly MethodInfo ComplexCollectionOrdinalOutOfRangeMethod
        = typeof(CoreStrings).GetMethod(nameof(CoreStrings.ComplexCollectionOrdinalOutOfRange), BindingFlags.Static | BindingFlags.Public)!;

    private static readonly PropertyInfo ReadOnlyListIndexer
        = typeof(IReadOnlyList<int>).GetProperty("Item")!;

    private static PropertyInfo GetCollectionCountProperty(Type collectionType)
        => collectionType.GetGenericTypeImplementations(typeof(ICollection<>))
            .First()
            .GetProperty(nameof(ICollection<object>.Count))!;

    private static PropertyInfo GetListItemProperty(Type collectionType)
        => collectionType.GetGenericTypeImplementations(typeof(IList<>))
            .First()
            .GetProperty("Item")!;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static readonly ConstructorInfo
        InvalidOperationConstructor = typeof(InvalidOperationException).GetConstructor([typeof(string)])!;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static Expression CreateComplexCollectionElementAccess(
        IComplexProperty complexProperty,
        Expression instanceExpression,
        Expression indicesExpression,
        bool fromDeclaringType,
        bool fromEntity,
        bool shouldThrowIfMissing,
        out Expression? isMissingExpression)
    {
        instanceExpression = CreateMemberAccess(
            complexProperty,
            instanceExpression,
            indicesExpression,
            complexProperty.GetMemberInfo(forMaterialization: false, forSet: false),
            fromDeclaringType,
            fromEntity,
            shouldThrowIfMissing: shouldThrowIfMissing);

        var collectionDepth = ((IRuntimeComplexType)complexProperty.ComplexType).CollectionDepth - 1;
        var indexExpression = Expression.MakeIndex(
            indicesExpression,
            ReadOnlyListIndexer,
            [Expression.Constant(collectionDepth)]);

        var listCountProperty = GetCollectionCountProperty(instanceExpression.Type);

        if (shouldThrowIfMissing)
        {
            isMissingExpression = null;

            if (complexProperty.DeclaringType.Model
                .FindRuntimeAnnotationValue(CoreAnnotationNames.DetailedErrorsEnabled) is true)
            {
                var collectionVariable = Expression.Variable(instanceExpression.Type, "collection");
                var isNull = Expression.Equal(
                    collectionVariable, Expression.Constant(null, instanceExpression.Type));
                var isOutOfRange = Expression.OrElse(
                    Expression.LessThan(indexExpression, Expression.Constant(0)),
                    Expression.GreaterThanOrEqual(
                        indexExpression, Expression.Property(collectionVariable, listCountProperty)));

                instanceExpression = Expression.Block(
                    [collectionVariable],
                    Expression.Assign(collectionVariable, instanceExpression),
                    Expression.Condition(
                        isNull,
                        Expression.Throw(
                            Expression.New(
                                InvalidOperationConstructor,
                                Expression.Call(
                                    ComplexCollectionNotInitializedMethod,
                                    Expression.Constant(complexProperty.DeclaringType.ShortNameChain()),
                                    Expression.Constant(complexProperty.Name))),
                            instanceExpression.Type),
                        Expression.Condition(
                            isOutOfRange,
                            Expression.Throw(
                                Expression.New(
                                    InvalidOperationConstructor,
                                    Expression.Call(
                                        ComplexCollectionOrdinalOutOfRangeMethod,
                                        Expression.Convert(indexExpression, typeof(object)),
                                        Expression.Constant(complexProperty.DeclaringType.ShortNameChain()),
                                        Expression.Constant(complexProperty.Name),
                                        Expression.Convert(
                                            Expression.Property(collectionVariable, listCountProperty),
                                            typeof(object)))),
                                instanceExpression.Type),
                            collectionVariable)));
            }
        }
        else
        {
            var isNull = Expression.Equal(
                instanceExpression, Expression.Constant(null, instanceExpression.Type));
            var isOutOfRange = Expression.OrElse(
                Expression.LessThan(indexExpression, Expression.Constant(0)),
                Expression.GreaterThanOrEqual(
                    indexExpression, Expression.Property(instanceExpression, listCountProperty)));

            isMissingExpression = Expression.OrElse(isNull, isOutOfRange);
        }

        return Expression.MakeIndex(
            instanceExpression,
            GetListItemProperty(instanceExpression.Type),
            [indexExpression]);
    }
}
