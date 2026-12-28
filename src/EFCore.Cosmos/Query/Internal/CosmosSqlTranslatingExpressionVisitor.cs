// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore.Cosmos.Internal;
using Microsoft.EntityFrameworkCore.Cosmos.Storage.Internal;
using Microsoft.EntityFrameworkCore.Internal;
using static Microsoft.EntityFrameworkCore.Infrastructure.ExpressionExtensions;

namespace Microsoft.EntityFrameworkCore.Cosmos.Query.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public partial class CosmosSqlTranslatingExpressionVisitor(
    QueryCompilationContext queryCompilationContext,
    ISqlExpressionFactory sqlExpressionFactory,
    ITypeMappingSource typeMappingSource,
    IMemberTranslatorProvider memberTranslatorProvider,
    IMethodCallTranslatorProvider methodCallTranslatorProvider,
    ICosmosStructuralTypeSerializerProvider structuralTypeSerializerProvider,
    QueryableMethodTranslatingExpressionVisitor queryableMethodTranslatingExpressionVisitor)
    : ExpressionVisitor
{
    private static readonly MethodInfo StringEqualsWithStringComparison
        = typeof(string).GetRuntimeMethod(nameof(string.Equals), [typeof(string), typeof(StringComparison)])!;

    private static readonly MethodInfo StringEqualsWithStringComparisonStatic
        = typeof(string).GetRuntimeMethod(nameof(string.Equals), [typeof(string), typeof(string), typeof(StringComparison)])!;

    private static readonly MethodInfo GetTypeMethodInfo = typeof(object).GetTypeInfo().GetDeclaredMethod(nameof(GetType))!;

    private readonly IModel _model = queryCompilationContext.Model;
    private readonly SqlTypeMappingVerifyingExpressionVisitor _sqlVerifyingExpressionVisitor = new();

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual string? TranslationErrorDetails { get; private set; }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual void AddTranslationErrorDetails(string details)
    {
        if (TranslationErrorDetails == null)
        {
            TranslationErrorDetails = details;
        }
        else
        {
            TranslationErrorDetails += Environment.NewLine + details;
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual SqlExpression? Translate(Expression expression, bool applyDefaultTypeMapping = true)
    {
        TranslationErrorDetails = null;

        return TranslateInternal(expression, applyDefaultTypeMapping) as SqlExpression;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual SqlExpression? Translate(Expression expression, CoreTypeMapping typeMapping)
    {
        TranslationErrorDetails = null;

        return TranslateInternal(expression, expectedTypeMapping: typeMapping) as SqlExpression;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public virtual Expression? TranslateProjection(Expression expression, bool applyDefaultTypeMapping = true)
    {
        TranslationErrorDetails = null;

        return TranslateInternal(expression, applyDefaultTypeMapping, isProjection: true) switch
        {
            // This is the case of a structural type getting projected out via Select (possibly also an owned entity one day, if we stop
            // expanding them in pre-visitation)
            StructuralTypeReferenceExpression { Parameter: { } shaper }
                => shaper,

            StructuralTypeReferenceExpression { Subquery: not null }
                => null, // TODO: think about this - probably unsupported (if so, message)

            SqlExpression s => s,

            _ => null
        };
    }

    private Expression? TranslateInternal(
        Expression expression,
        bool applyDefaultTypeMapping = true,
        bool isProjection = false,
        CoreTypeMapping? expectedTypeMapping = null)
    {
        var result = Visit(expression);

        if (result is SqlExpression translation)
        {
            if (translation is SqlUnaryExpression { OperatorType: ExpressionType.Convert } sqlUnaryExpression
                && sqlUnaryExpression.Type == typeof(object))
            {
                translation = sqlUnaryExpression.Operand;
            }

            if (applyDefaultTypeMapping)
            {
                translation = expectedTypeMapping is null
                    ? sqlExpressionFactory.ApplyDefaultTypeMapping(translation)
                    : sqlExpressionFactory.ApplyTypeMapping(translation, expectedTypeMapping);

                if (translation.TypeMapping == null)
                {
                    // The return type is not-mappable hence return null
                    return null;
                }

                // If this is a projection of a non-constant non-direct member access -number, cosmos could return it as a double,
                // so we need to overwrite the type mapping with CosmosNumberProjectionTypeMapping to ensure it gets deserialized as a double and converted to the correct type.
                if (isProjection
                    && translation is not SqlConstantExpression
                    && translation is not ScalarAccessExpression
                    && CosmosNumberProjectionTypeMapping.IsRequiredForType(translation.Type.UnwrapNullableType()))
                {
                    var typeMapping = CosmosNumberProjectionTypeMapping.CreateFromType(translation.Type.UnwrapNullableType());
                    translation = sqlExpressionFactory.SetTypeMapping(translation, typeMapping);
                }

                _sqlVerifyingExpressionVisitor.Visit(translation);
            }

            return translation;
        }

        return result;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitBinary(BinaryExpression node)
    {
        switch (node.NodeType)
        {
            case ExpressionType.Coalesce:
                var ifTrue = node.Left;
                var ifFalse = node.Right;
                if (ifTrue.Type != ifFalse.Type)
                {
                    ifFalse = Expression.Convert(ifFalse, ifTrue.Type);
                }

                return Visit(
                    Expression.Condition(
                        Expression.NotEqual(ifTrue, Expression.Constant(null, ifTrue.Type)),
                        ifTrue,
                        ifFalse));

            case ExpressionType.Equal:
            case ExpressionType.NotEqual when node.Left.Type == typeof(Type):
                if (IsGetTypeMethodCall(node.Left, out var structuralTypeReference1)
                    && IsTypeConstant(node.Right, out var type1))
                {
                    return ProcessGetType(structuralTypeReference1!, type1!, node.NodeType == ExpressionType.Equal);
                }

                if (IsGetTypeMethodCall(node.Right, out var structuralTypeReference2)
                    && IsTypeConstant(node.Left, out var type2))
                {
                    return ProcessGetType(structuralTypeReference2!, type2!, node.NodeType == ExpressionType.Equal);
                }

                break;
        }

        var left = TryRemoveImplicitConvert(node.Left);
        var right = TryRemoveImplicitConvert(node.Right);

        // Remove convert-to-object nodes if both sides have them, or if the other side is null constant
        var isLeftConvertToObject = TryUnwrapConvertToObject(left, out var leftOperand);
        var isRightConvertToObject = TryUnwrapConvertToObject(right, out var rightOperand);
        if (isLeftConvertToObject && isRightConvertToObject)
        {
            left = leftOperand!;
            right = rightOperand!;
        }
        else if (isLeftConvertToObject && right.IsNullConstantExpression())
        {
            left = leftOperand!;
        }
        else if (isRightConvertToObject && left.IsNullConstantExpression())
        {
            right = rightOperand!;
        }

        var visitedLeft = Visit(left);
        var visitedRight = Visit(right);

        switch (node)
        {
            // Visited expression could be null, We need to pass MemberInitExpression
            case { NodeType: ExpressionType.Equal or ExpressionType.NotEqual }
                when TryRewriteStructuralTypeEquality(
                    node.NodeType,
                    visitedLeft == QueryCompilationContext.NotTranslatedExpression ? left : visitedLeft,
                    visitedRight == QueryCompilationContext.NotTranslatedExpression ? right : visitedRight,
                    equalsMethod: false,
                    out var result):
                return result;
            default:
                var uncheckedNodeTypeVariant = node.NodeType switch
                {
                    ExpressionType.AddChecked => ExpressionType.Add,
                    ExpressionType.SubtractChecked => ExpressionType.Subtract,
                    ExpressionType.MultiplyChecked => ExpressionType.Multiply,
                    _ => node.NodeType
                };

                return TranslationFailed(node.Left, visitedLeft, out var sqlLeft) || TranslationFailed(node.Right, visitedRight, out var sqlRight) ? QueryCompilationContext.NotTranslatedExpression : sqlExpressionFactory.MakeBinary( uncheckedNodeTypeVariant, sqlLeft!, sqlRight!, typeMapping: null) ?? QueryCompilationContext.NotTranslatedExpression;
        }

        Expression ProcessGetType(StructuralTypeReferenceExpression typeReference, Type comparisonType, bool match)
        {
            if (typeReference.StructuralType is not IEntityType entityType
                || (entityType.BaseType == null
                    && !entityType.GetDirectlyDerivedTypes().Any()))
            {
                // No hierarchy
                return sqlExpressionFactory.Constant(typeReference.StructuralType.ClrType == comparisonType == match);
            }

            if (entityType.GetAllBaseTypes().Any(e => e.ClrType == comparisonType))
            {
                // EntitySet will never contain a type of base type
                return sqlExpressionFactory.Constant(!match);
            }

            var derivedType = entityType.GetDerivedTypesInclusive().SingleOrDefault(et => et.ClrType == comparisonType);
            // If no derived type matches then fail the translation
            if (derivedType != null)
            {
                // If the derived type is abstract type then predicate will always be false
                if (derivedType.IsAbstract())
                {
                    return sqlExpressionFactory.Constant(!match);
                }

                // Or add predicate for matching that particular type discriminator value
                // All hierarchies have discriminator property
                if (TryBindMember(
                        typeReference,
                        MemberIdentity.Create(entityType.GetDiscriminatorPropertyName()),
                        out var discriminatorMember,
                        out _)
                    && discriminatorMember is SqlExpression discriminatorColumn)
                {
                    return match
                        ? sqlExpressionFactory.Equal(
                            discriminatorColumn,
                            sqlExpressionFactory.Constant(derivedType.GetDiscriminatorValue(), discriminatorColumn.Type))
                        : sqlExpressionFactory.NotEqual(
                            discriminatorColumn,
                            sqlExpressionFactory.Constant(derivedType.GetDiscriminatorValue(), discriminatorColumn.Type));
                }
            }

            return QueryCompilationContext.NotTranslatedExpression;
        }

        bool IsGetTypeMethodCall(Expression expression, [NotNullWhen(true)] out StructuralTypeReferenceExpression? typeReference)
        {
            typeReference = null;
            if (expression is not MethodCallExpression methodCallExpression
                || methodCallExpression.Method != GetTypeMethodInfo)
            {
                return false;
            }

            typeReference = Visit(methodCallExpression.Object) as StructuralTypeReferenceExpression;
            return typeReference != null;
        }

        static bool IsTypeConstant(Expression expression, [NotNullWhen(true)] out Type? type)
        {
            if (expression is UnaryExpression
                {
                    NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked,
                    Operand: ConstantExpression { Value: Type t }
                })
            {
                type = t;
                return true;
            }

            type = null;
            return false;
        }

        static bool TryUnwrapConvertToObject(Expression expression, [NotNullWhen(true)] out Expression? operand)
        {
            if (expression is UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } convertExpression
                && expression.Type == typeof(object))
            {
                operand = convertExpression.Operand;
                return true;
            }

            operand = null;
            return false;
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitConditional(ConditionalExpression node)
    {
        var test = Visit(node.Test);
        var ifTrue = Visit(node.IfTrue);
        var ifFalse = Visit(node.IfFalse);

        return TranslationFailed(node.Test, test, out var sqlTest)
            || TranslationFailed(node.IfTrue, ifTrue, out var sqlIfTrue)
            || TranslationFailed(node.IfFalse, ifFalse, out var sqlIfFalse)
                ? QueryCompilationContext.NotTranslatedExpression
                : sqlExpressionFactory.Condition(sqlTest!, sqlIfTrue!, sqlIfFalse!);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitConstant(ConstantExpression node)
        => new SqlConstantExpression(node.Value, node.Type, typeMapping: null);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitExtension(Expression node)
    {
        switch (node)
        {
            case ObjectAccessExpression:
            case ObjectArrayAccessExpression:
            case StructuralTypeProjectionExpression:
            case StructuralTypeReferenceExpression:
            case SqlExpression:
                return node;

            case QueryParameterExpression queryParameter:
                return new SqlParameterExpression(
                    name: queryParameter.Name,
                    queryParameter.Type.UnwrapNullableType(),
                    typeMapping: null);

            case StructuralTypeShaperExpression shaper:
                return new StructuralTypeReferenceExpression(shaper);

            // var result = Visit(entityShaperExpression.ValueBufferExpression);
            //
            // if (result is UnaryExpression
            //     {
            //         NodeType: ExpressionType.Convert,
            //         Operand.NodeType: ExpressionType.Convert
            //     } outerUnary
            //     && outerUnary.Type == typeof(ValueBuffer)
            //     && outerUnary.Operand.Type == typeof(object))
            // {
            //     result = ((UnaryExpression)outerUnary.Operand).Operand;
            // }
            //
            // return result is EntityProjectionExpression entityProjectionExpression
            //     ? new EntityReferenceExpression(entityProjectionExpression)
            //     : QueryCompilationContext.NotTranslatedExpression;

            case ProjectionBindingExpression projectionBindingExpression:
                return projectionBindingExpression.ProjectionMember != null ? ((SelectExpression)projectionBindingExpression.QueryExpression) .GetMappedProjection(projectionBindingExpression.ProjectionMember) : QueryCompilationContext.NotTranslatedExpression;

            // This case is for a subquery embedded in a lambda, returning a scalar, e.g. Where(b => b.Posts.Count() > 0).
            // For most cases, generate a scalar subquery (WHERE (SELECT COUNT(*) FROM Posts) > 0).
            case ShapedQueryExpression { ResultCardinality: not ResultCardinality.Enumerable } shapedQuery:
            {
                var shaperExpression = shapedQuery.ShaperExpression;
                ProjectionBindingExpression? mappedProjectionBindingExpression = null;

                var innerExpression = shaperExpression;
                Type? convertedType = null;
                if (shaperExpression is UnaryExpression { NodeType: ExpressionType.Convert } unaryExpression)
                {
                    convertedType = unaryExpression.Type;
                    innerExpression = unaryExpression.Operand;
                }

                if (innerExpression is StructuralTypeShaperExpression ese
                    && (convertedType == null
                        || convertedType.IsAssignableFrom(ese.Type)))
                {
                    return new StructuralTypeReferenceExpression(shapedQuery.UpdateShaperExpression(innerExpression));
                }

                if (innerExpression is ProjectionBindingExpression pbe
                    && (convertedType == null
                        || convertedType.MakeNullable() == innerExpression.Type))
                {
                    mappedProjectionBindingExpression = pbe;
                }

                if (mappedProjectionBindingExpression == null
                    && shaperExpression is BlockExpression
                    {
                        Expressions: [BinaryExpression { NodeType: ExpressionType.Assign, Right: ProjectionBindingExpression pbe2 }, _]
                    })
                {
                    mappedProjectionBindingExpression = pbe2;
                }

                if (mappedProjectionBindingExpression == null)
                {
                    return QueryCompilationContext.NotTranslatedExpression;
                }

                var subquery = (SelectExpression)shapedQuery.QueryExpression;

                var projection = mappedProjectionBindingExpression.ProjectionMember is { } projectionMember
                    ? subquery.GetMappedProjection(projectionMember)
                    : throw new NotImplementedException("Subquery with index projection binding");
                if (projection is not SqlExpression sqlExpression)
                {
                    return QueryCompilationContext.NotTranslatedExpression;
                }

                if (subquery.Sources.Count == 0)
                {
                    return sqlExpression;
                }

                // TODO TODO
                // subquery.ReplaceProjection(new List<Expression> { sqlExpression });
                subquery.ApplyProjection();

                // Add VALUE to the subquery's projection (SELECT VALUE x ...), to make it project that value rather than a JSON object
                // wrapping that value.
                subquery = subquery.WithSingleValueProjection();

                Check.DebugAssert(shapedQuery.ResultCardinality == ResultCardinality.Single, "SingleOrDefault not supported in subqueries");

                return new ScalarSubqueryExpression(subquery);
            }

            // This case is for a subquery embedded in a lambda, returning an array, e.g. Where(b => b.Ints == new[] { 1, 2, 3 }).
            // If the subquery represents a bare array (without any operators composed on top), simply extract and return that.
            // Otherwise, wrap the subquery with an ARRAY() operator, converting the subquery to an array first.
            case ShapedQueryExpression { ResultCardinality: ResultCardinality.Enumerable } shapedQuery
                when shapedQuery.TryConvertToArray(typeMappingSource, out var array):
                return array;

            default:
                return QueryCompilationContext.NotTranslatedExpression;
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitInvocation(InvocationExpression node)
        => QueryCompilationContext.NotTranslatedExpression;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitLambda<T>(Expression<T> node)
        => throw new InvalidOperationException(CoreStrings.TranslationFailed(node.Print()));

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitListInit(ListInitExpression node)
        => QueryCompilationContext.NotTranslatedExpression;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitMember(MemberExpression node)
    {
        var member = node.Member;
        var inner = Visit(node.Expression);

        // Try binding the member to a property on the structural type
        if (TryBindMember(inner, MemberIdentity.Create(node.Member), out var expression, out _))
        {
            return expression;
        }

        // We handle translations for Nullable<> members here.
        // These can't be handled in regular IMemberTranslators, since those only support scalars (SqlExpressions);
        // but we also need to handle nullable value complex types.
        if (member.DeclaringType?.IsGenericType == true
            && member.DeclaringType.GetGenericTypeDefinition() == typeof(Nullable<>)
            && inner is not null)
        {
            switch (member.Name)
            {
                case nameof(Nullable<>.Value):
                    return inner;
                case nameof(Nullable<>.HasValue) when inner is SqlExpression sqlInner:
                    return sqlExpressionFactory.IsNotNull(sqlInner);
                case nameof(Nullable<>.HasValue)
                    when inner is StructuralTypeReferenceExpression
                    && TryRewriteStructuralTypeEquality(
                        ExpressionType.NotEqual, inner, new SqlConstantExpression(null, node.Expression!.Type, null),
                        equalsMethod: false, out var result):
                    return result;
            }
        }

        return (TranslationFailed(node.Expression, inner, out var sqlInnerExpression)
                ? QueryCompilationContext.NotTranslatedExpression
                : memberTranslatorProvider.Translate(
                    sqlInnerExpression, node.Member, node.Type, queryCompilationContext.Logger))
            ?? QueryCompilationContext.NotTranslatedExpression;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitMemberInit(MemberInitExpression node)
        => TryEvaluateToConstant(node, out var sqlConstantExpression)
            ? sqlConstantExpression
            : QueryCompilationContext.NotTranslatedExpression;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitMethodCall(MethodCallExpression node)
    {
        if (IsMemberAccess(node, _model, out var source, out var memberIdentity))
        {
            return TryBindMember(Visit(source), memberIdentity, out var result, out _)
                ? result
                : QueryCompilationContext.NotTranslatedExpression;
        }

        SqlExpression? sqlObject = null;
        SqlExpression[] arguments;
        var method = node.Method;

        switch (node)
        {
            case
            {
                Method.Name: nameof(object.Equals),
                Object: not null,
                Arguments.Count: 1
            }:
            {
                var left = Visit(node.Object);
                var right = Visit(RemoveObjectConvert(node.Arguments[0]));

                if (TryRewriteStructuralTypeEquality(
                        ExpressionType.Equal,
                        left == QueryCompilationContext.NotTranslatedExpression ? node.Object : left,
                        right == QueryCompilationContext.NotTranslatedExpression ? node.Arguments[0] : right,
                        equalsMethod: true,
                        out var result))
                {
                    return result;
                }

                if (left is SqlExpression leftSql
                    && right is SqlExpression rightSql)
                {
                    sqlObject = leftSql;
                    arguments = [rightSql];
                }
                else
                {
                    return QueryCompilationContext.NotTranslatedExpression;
                }

                break;
            }

            case
            {
                Method.Name: nameof(object.Equals),
                Object: null,
                Arguments.Count: 2
            }:
            {
                var left = Visit(RemoveObjectConvert(node.Arguments[0]));
                var right = Visit(RemoveObjectConvert(node.Arguments[1]));

                if (TryRewriteStructuralTypeEquality(
                        ExpressionType.Equal,
                        left == QueryCompilationContext.NotTranslatedExpression ? node.Arguments[0] : left,
                        right == QueryCompilationContext.NotTranslatedExpression ? node.Arguments[1] : right,
                        equalsMethod: true,
                        out var result))
                {
                    return result;
                }

                if (left is SqlExpression leftSql
                    && right is SqlExpression rightSql)
                {
                    arguments = [leftSql, rightSql];
                }
                else
                {
                    return QueryCompilationContext.NotTranslatedExpression;
                }

                break;
            }

            case { Method: { Name: nameof(Enumerable.Contains), IsGenericMethod: true } }
                when method.GetGenericMethodDefinition().Equals(EnumerableMethods.Contains):
                return TranslateContains(node.Arguments[1], node.Arguments[0]);

            case { Arguments: [var argument] } when method.IsContainsMethod():
                return TranslateContains(argument, node.Object!);

            // For queryable methods, either we translate the whole aggregate or we go to subquery mode
            case { Method.IsStatic: true, Arguments.Count: > 0 }
                when method.DeclaringType == typeof(Queryable)
                || method.DeclaringType == typeof(EntityFrameworkQueryableExtensions)
                || method.DeclaringType == typeof(CosmosQueryableExtensions):
                return TranslateAsSubquery(node);

            default:
            {
                if (TranslationFailed(node.Object, Visit(node.Object), out sqlObject))
                {
                    return QueryCompilationContext.NotTranslatedExpression;
                }

                arguments = new SqlExpression[node.Arguments.Count];
                for (var i = 0; i < arguments.Length; i++)
                {
                    var argument = RemoveObjectConvert(node.Arguments[i]);
                    if (TranslationFailed(argument, Visit(argument), out var sqlArgument))
                    {
                        return TranslateAsSubquery(node);
                    }

                    arguments[i] = sqlArgument!;
                }

                break;
            }
        }

        Expression? translation = methodCallTranslatorProvider.Translate(
            _model, sqlObject, node.Method, arguments, queryCompilationContext.Logger);
        if (translation is not null)
        {
            return translation;
        }

        translation = TranslateAsSubquery(node);
        if (translation != QueryCompilationContext.NotTranslatedExpression)
        {
            return translation;
        }

        if (node.Method == StringEqualsWithStringComparison
            || node.Method == StringEqualsWithStringComparisonStatic)
        {
            AddTranslationErrorDetails(CoreStrings.QueryUnableToTranslateStringEqualsWithStringComparison);
        }
        else
        {
            AddTranslationErrorDetails(
                CoreStrings.QueryUnableToTranslateMethod(
                    node.Method.DeclaringType?.DisplayName(),
                    node.Method.Name));
        }

        return QueryCompilationContext.NotTranslatedExpression;

        Expression TranslateAsSubquery(Expression expression)
        {
            var subqueryTranslation = queryableMethodTranslatingExpressionVisitor.TranslateSubquery(expression);

            return subqueryTranslation == null
                ? QueryCompilationContext.NotTranslatedExpression
                : Visit(subqueryTranslation);
        }

        Expression TranslateContains(Expression untranslatedItem, Expression untranslatedCollection)
        {
            var collection = Visit(untranslatedCollection);
            var itemUnchecked = Visit(untranslatedItem);

            if (TryRewriteContainsEntity(
                    collection,
                    itemUnchecked == QueryCompilationContext.NotTranslatedExpression ? untranslatedItem : itemUnchecked,
                    out var result))
            {
                return result;
            }

            if (itemUnchecked is not SqlExpression translatedItem)
            {
                return QueryCompilationContext.NotTranslatedExpression;
            }

            switch (collection)
            {
                // If the collection was an inline NewArrayExpression with constants only, we get a single constant for that array.
                case SqlConstantExpression { Value: IEnumerable values, TypeMapping: var typeMapping }:
                {
                    var translatedValues = values is IList iList
                        ? new List<SqlExpression>(iList.Count)
                        : [];
                    foreach (var value in values)
                    {
                        translatedValues.Add(sqlExpressionFactory.Constant(value, typeMapping));
                    }

                    return sqlExpressionFactory.In(translatedItem, translatedValues);
                }

                // If the collection was an inline NewArrayExpression with at least one non-constant, the NewArrayExpression makes it
                // as-is to translation, where it (currently) cannot be translated. Identify this case and translate the elements.
                case not SqlExpression when untranslatedCollection is NewArrayExpression { Expressions: var values }:
                {
                    var translatedValues = new SqlExpression[values.Count];
                    for (var i = 0; i < values.Count; i++)
                    {
                        if (Visit(values[i]) is not SqlExpression value)
                        {
                            return QueryCompilationContext.NotTranslatedExpression;
                        }

                        translatedValues[i] = value;
                    }

                    return sqlExpressionFactory.In(translatedItem, translatedValues);
                }

                // If the collection was a captured variable (parameter), construct an InExpression over that;
                // InExpressionValuesExpandingExpressionVisitor will expand the values as constants later.
                case SqlParameterExpression sqlParameterExpression:
                    return sqlExpressionFactory.In(translatedItem, sqlParameterExpression);

                default:
                    return QueryCompilationContext.NotTranslatedExpression;
            }
        }

        static Expression RemoveObjectConvert(Expression expression)
            => expression is UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } unaryExpression
                && unaryExpression.Type == typeof(object)
                    ? unaryExpression.Operand
                    : expression;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitNew(NewExpression node)
        => TryEvaluateToConstant(node, out var sqlConstantExpression)
            ? sqlConstantExpression
            : QueryCompilationContext.NotTranslatedExpression;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitNewArray(NewArrayExpression node)
    {
        var expressions = node.Expressions;
        var translatedItems = new SqlExpression[expressions.Count];

        for (var i = 0; i < expressions.Count; i++)
        {
            if (Translate(expressions[i]) is not { } translatedItem)
            {
                return QueryCompilationContext.NotTranslatedExpression;
            }

            translatedItems[i] = translatedItem;
        }

        var arrayTypeMapping = typeMappingSource.FindMapping(node.Type);
        var elementClrType = node.Type.GetElementType()!;
        var inlineArray = new ArrayConstantExpression(elementClrType, translatedItems, arrayTypeMapping);

        return inlineArray;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitParameter(ParameterExpression node)
        => QueryCompilationContext.NotTranslatedExpression;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitUnary(UnaryExpression node)
    {
        var operand = Visit(node.Operand);

        if (operand is StructuralTypeReferenceExpression structuralTypeReferenceExpression
            && node.NodeType is ExpressionType.Convert or ExpressionType.ConvertChecked or ExpressionType.TypeAs)
        {
            return structuralTypeReferenceExpression.Convert(node.Type);
        }

        if (TranslationFailed(node.Operand, operand, out var sqlOperand))
        {
            return QueryCompilationContext.NotTranslatedExpression;
        }

        switch (node.NodeType)
        {
            case ExpressionType.Not when operand is SqlConstantExpression { Value: bool boolValue }:
                return sqlExpressionFactory.Constant(!boolValue);
            case ExpressionType.Not:
                return sqlExpressionFactory.Not(sqlOperand!);

            case ExpressionType.Negate:
            case ExpressionType.NegateChecked:
                return sqlExpressionFactory.Negate(sqlOperand!);

            case ExpressionType.Convert:
            case ExpressionType.ConvertChecked:
            case ExpressionType.TypeAs:
                // Object convert needs to be converted to explicit cast when mismatching types
                if ((operand.Type.IsInterface
                        && node.Type.GetInterfaces().Any(e => e == operand.Type))
                    // We strip out implicit conversions, e.g. float[] -> ReadOnlyMemory<float> (for vector search)
                    || (node.Method is { IsSpecialName: true, Name: "op_Implicit" }
                        && IsReadOnlyMemory(node.Type.UnwrapNullableType()))
                    || node.Type.UnwrapNullableType() == operand.Type.UnwrapNullableType()
                    || node.Type.UnwrapNullableType() == typeof(Enum))
                {
                    return sqlOperand!;
                }

                // Introduce explicit cast only if the target type is mapped else we need to client eval
                if (node.Type == typeof(object)
                    || typeMappingSource.FindMapping(node.Type, queryCompilationContext.Model) != null)
                {
                    sqlOperand = sqlExpressionFactory.ApplyDefaultTypeMapping(sqlOperand);
                    return sqlOperand?.TypeMapping is null
                        ? QueryCompilationContext.NotTranslatedExpression
                        : sqlExpressionFactory.Convert(sqlOperand!, node.Type);
                }

                break;

            case ExpressionType.Quote:
                return operand;
        }

        return QueryCompilationContext.NotTranslatedExpression;

        static bool IsReadOnlyMemory(Type type)
            => type is { IsGenericType: true, IsGenericTypeDefinition: false }
                && type.GetGenericTypeDefinition() == typeof(ReadOnlyMemory<>);
    }

    /// <inheritdoc />
    protected override Expression VisitTypeBinary(TypeBinaryExpression node)
    {
        var innerExpression = Visit(node.Expression);

        if (node.NodeType != ExpressionType.TypeIs
            || innerExpression is not StructuralTypeReferenceExpression typeReference)
        {
            return QueryCompilationContext.NotTranslatedExpression;
        }

        // A type test is false for a null reference, so a nullable reference (e.g. an optional owned navigation or complex property, or
        // the result of FirstOrDefault, which has no result when nothing matches) must be present. A non-nullable struct is never null:
        // FirstOrDefault over an empty source returns its default instead.
        var isNullable = node.Expression.IsNullableThroughConversions()
            && typeReference switch
            {
                { Parameter: { } shaper } => shaper.IsNullable,
                { Subquery: { } subquery } => subquery.ResultCardinality == ResultCardinality.SingleOrDefault
                    || subquery.ShaperExpression is StructuralTypeShaperExpression { IsNullable: true },
                _ => false
            };

        if (typeReference.StructuralType is not IEntityType entityType)
        {
            return typeReference.StructuralType.ClrType != node.TypeOperand
                ? sqlExpressionFactory.Constant(false)
                : isNullable
                    ? TranslatePresence()
                    : sqlExpressionFactory.Constant(true);
        }

        if (entityType.GetAllBaseTypesInclusive().Any(et => et.ClrType == node.TypeOperand))
        {
            // A keyless entity can't be compared to null, so its presence can't be checked
            return isNullable && entityType.FindPrimaryKey() is not null
                ? TranslatePresence()
                : sqlExpressionFactory.Constant(true);
        }

        var derivedType = entityType.GetDerivedTypes().SingleOrDefault(et => et.ClrType == node.TypeOperand);
        if (derivedType != null
            && TryBindMember(
                typeReference,
                MemberIdentity.Create(entityType.GetDiscriminatorPropertyName()),
                out var discriminatorMember,
                out _)
            && discriminatorMember is SqlExpression discriminatorColumn)
        {
            var concreteEntityTypes = derivedType.GetConcreteDerivedTypesInclusive().ToList();

            return concreteEntityTypes.Count == 1
                ? sqlExpressionFactory.Equal(
                    discriminatorColumn,
                    sqlExpressionFactory.Constant(concreteEntityTypes[0].GetDiscriminatorValue(), discriminatorColumn.Type))
                : sqlExpressionFactory.In(
                    discriminatorColumn,
                    concreteEntityTypes
                        .Select(et => sqlExpressionFactory.Constant(et.GetDiscriminatorValue(), discriminatorColumn.Type)).ToArray());
        }

        return QueryCompilationContext.NotTranslatedExpression;

        // Comparing a member missing from the document gives undefined rather than false, so coalesce it to false
        Expression TranslatePresence()
            => Visit(Expression.NotEqual(node.Expression, Expression.Constant(null, node.Expression.Type))) is SqlExpression presence
                ? sqlExpressionFactory.CoalesceUndefined(presence, sqlExpressionFactory.Constant(false, presence.TypeMapping))
                : QueryCompilationContext.NotTranslatedExpression;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public virtual bool TryBindMember(
        Expression? source,
        MemberIdentity member,
        [NotNullWhen(true)] out Expression? expression,
        [NotNullWhen(true)] out IPropertyBase? property,
        bool wrapResultExpressionInReferenceExpression = true)
    {
        if (source is not StructuralTypeReferenceExpression typeReference)
        {
            expression = null;
            property = null;
            return false;
        }

        switch (typeReference)
        {
            case { Parameter: { } shaper }:
                var valueBufferExpression = Visit(shaper.ValueBufferExpression);
                var structuralTypeProjection = (StructuralTypeProjectionExpression)valueBufferExpression;

                expression = member switch
                {
                    { MemberInfo: { } memberInfo }
                        => structuralTypeProjection.BindMember(
                            memberInfo, typeReference.Type, clientEval: false, out property),

                    { Name: { } name }
                        => structuralTypeProjection.BindMember(
                            name, typeReference.Type, clientEval: false, out property),

                    _ => throw new UnreachableException()
                };

                break;

            case { Subquery: not null }:
                throw new NotImplementedException("Bind property on structural type coming out of scalar subquery");

            default:
                throw new UnreachableException();
        }

        if (expression is null)
        {
            AddTranslationErrorDetails(
                CoreStrings.QueryUnableToTranslateMember(
                    member.Name,
                    typeReference.StructuralType.DisplayName()));
            return false;
        }

        Check.DebugAssert(property is not null, "Property cannot be null if binding result was non-null");

        switch (expression)
        {
            case StructuralTypeShaperExpression shaper when wrapResultExpressionInReferenceExpression:
                expression = new StructuralTypeReferenceExpression(shaper);
                return true;
            // case ObjectArrayAccessExpression objectArrayProjectionExpression:
            //     expression = objectArrayProjectionExpression;
            //     return true;
            default:
                return true;
        }

        // return true;
    }

    private static Expression TryRemoveImplicitConvert(Expression expression)
    {
        if (expression is UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } unaryExpression)
        {
            var innerType = unaryExpression.Operand.Type.UnwrapNullableType();
            if (innerType.IsEnum)
            {
                innerType = Enum.GetUnderlyingType(innerType);
            }

            var convertedType = unaryExpression.Type.UnwrapNullableType();

            if (innerType == convertedType
                || (convertedType == typeof(int)
                    && (innerType == typeof(byte)
                        || innerType == typeof(sbyte)
                        || innerType == typeof(char)
                        || innerType == typeof(short)
                        || innerType == typeof(ushort))))
            {
                return TryRemoveImplicitConvert(unaryExpression.Operand);
            }
        }

        return expression;
    }

    private static bool TryEvaluateToConstant(Expression expression, [NotNullWhen(true)] out SqlConstantExpression? sqlConstantExpression)
    {
        if (CanEvaluate(expression))
        {
            sqlConstantExpression = new SqlConstantExpression(
                Expression.Lambda<Func<object>>(Expression.Convert(expression, typeof(object)))
                    .Compile(preferInterpretation: true)
                    .Invoke(),
                expression.Type,
                null);
            return true;
        }

        sqlConstantExpression = null;
        return false;
    }

    private static bool CanEvaluate(Expression expression)
        => expression switch
        {
            ConstantExpression => true,
            UnaryExpression e => CanEvaluate(e.Operand),
            NewExpression e => e.Arguments.All(CanEvaluate),
            NewArrayExpression e => e.Expressions.All(CanEvaluate),
            MemberInitExpression e => CanEvaluate(e.NewExpression)
                && e.Bindings.All(mb => mb is MemberAssignment memberAssignment && CanEvaluate(memberAssignment.Expression)),
            _ => false
        };

    [DebuggerStepThrough]
    private static bool TranslationFailed(Expression? original, Expression? translation, out SqlExpression? castTranslation)
    {
        if (original != null
            && translation is not SqlExpression)
        {
            castTranslation = null;
            return true;
        }

        castTranslation = translation as SqlExpression;
        return false;
    }

    [DebuggerDisplay("{DebuggerDisplay(),nq}")]
    private sealed class StructuralTypeReferenceExpression : Expression
    {
        public StructuralTypeReferenceExpression(StructuralTypeShaperExpression parameter)
        {
            Parameter = parameter;
            StructuralType = parameter.StructuralType;
        }

        public StructuralTypeReferenceExpression(ShapedQueryExpression subquery)
        {
            Subquery = subquery;
            StructuralType = ((StructuralTypeShaperExpression)subquery.ShaperExpression).StructuralType;
        }

        private StructuralTypeReferenceExpression(StructuralTypeReferenceExpression typeReference, ITypeBase structuralType)
        {
            Parameter = typeReference.Parameter;
            Subquery = typeReference.Subquery;
            StructuralType = structuralType;
        }

        public new StructuralTypeShaperExpression? Parameter { get; }
        public ShapedQueryExpression? Subquery { get; }
        public ITypeBase StructuralType { get; }

        public override Type Type
            => StructuralType.ClrType;

        public override ExpressionType NodeType
            => ExpressionType.Extension;

        public Expression Convert(Type type)
            => type == typeof(object) // Ignore object conversion
                || type.IsAssignableFrom(Type)
                    ? this
                    : StructuralType is IEntityType entityType
                    && entityType.GetDerivedTypes().FirstOrDefault(et => et.ClrType == type) is { } derivedStructuralType
                        ? new StructuralTypeReferenceExpression(this, derivedStructuralType)
                        : QueryCompilationContext.NotTranslatedExpression;

        private string DebuggerDisplay()
            => this switch
            {
                { Parameter: not null } => Parameter.DebuggerDisplay(),
                { Subquery: not null } => ExpressionPrinter.Print(Subquery!),
                _ => throw new UnreachableException()
            };
    }

    // private sealed class EntityReferenceExpression : Expression
    // {
    //     public EntityReferenceExpression(EntityProjectionExpression parameter)
    //     {
    //         ParameterEntity = parameter;
    //         EntityType = parameter.EntityType;
    //         Type = EntityType.ClrType;
    //     }
    //
    //     private EntityReferenceExpression(EntityProjectionExpression parameter, Type type)
    //     {
    //         ParameterEntity = parameter;
    //         EntityType = parameter.EntityType;
    //         Type = type;
    //     }
    //
    //     public EntityProjectionExpression ParameterEntity { get; }
    //     public IEntityType EntityType { get; }
    //
    //     public override Type Type { get; }
    //
    //     public override ExpressionType NodeType
    //         => ExpressionType.Extension;
    //
    //     public Expression Convert(Type type)
    //         => type == typeof(object) // Ignore object conversion
    //             || type.IsAssignableFrom(Type) // Ignore conversion to base/interface
    //                 ? this
    //                 : new EntityReferenceExpression(ParameterEntity, type);
    // }

    private sealed class SqlTypeMappingVerifyingExpressionVisitor : ExpressionVisitor
    {
        protected override Expression VisitExtension(Expression node)
            => node is SqlExpression { TypeMapping: null } sqlExpression
                ? throw new InvalidOperationException(CosmosStrings.NullTypeMappingInSqlTree(sqlExpression.Print()))
                : base.VisitExtension(node);
    }
}
