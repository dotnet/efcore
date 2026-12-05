// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore.Internal;

namespace Microsoft.EntityFrameworkCore.Infrastructure;

/// <summary>
///     <para>
///         Extension methods for <see cref="Expression" /> types.
///     </para>
///     <para>
///         This type is typically used by database providers (and other extensions). It is generally
///         not used in application code.
///     </para>
/// </summary>
/// <remarks>
///     See <see href="https://aka.ms/efcore-docs-providers">Implementation of database providers and extensions</see>
///     for more information and examples.
/// </remarks>
public static class ExpressionExtensions
{
    /// <summary>
    ///     Creates a printable string representation of the given expression.
    /// </summary>
    /// <param name="expression">The expression.</param>
    /// <param name="characterLimit">An optional limit to the number of characters included. Additional output will be truncated.</param>
    /// <returns>The printable representation.</returns>
    public static string Print(this Expression expression, int? characterLimit = null)
        => new ExpressionPrinter().PrintExpression(expression, characterLimit);

    /// <summary>
    ///     Creates a <see cref="MemberExpression"></see> that represents accessing either a field or a property.
    /// </summary>
    /// <param name="expression">An <see cref="Expression"></see> that represents the object that the member belongs to.</param>
    /// <param name="member">The <see cref="MemberInfo"></see> that describes the field or property to be accessed.</param>
    /// <returns>The <see cref="MemberExpression"></see> that results from calling the appropriate factory method.</returns>
    public static MemberExpression MakeMemberAccess(
        this Expression? expression,
        MemberInfo member)
    {
        var memberDeclaringClrType = member.DeclaringType;
        if (expression != null
            && memberDeclaringClrType != expression.Type
            && expression.Type.IsAssignableFrom(memberDeclaringClrType))
        {
            expression = Expression.Convert(expression, memberDeclaringClrType);
        }

        return Expression.MakeMemberAccess(expression, member);
    }

    /// <summary>
    ///     Creates a <see cref="BinaryExpression"></see> that represents an assignment operation.
    /// </summary>
    /// <param name="memberExpression">The member to which assignment will be made.</param>
    /// <param name="valueExpression">The value that will be assigned.</param>
    /// <returns>The <see cref="BinaryExpression" /> representing the assignment binding.</returns>
    [UnconditionalSuppressMessage(
         "ReflectionAnalysis", "IL2077",
         Justification = "AssignBinaryExpression is preserved via DynamicDependency below"),
     DynamicDependency(DynamicallyAccessedMemberTypes.All, "System.Linq.Expressions.AssignBinaryExpression", "System.Linq.Expressions")]
    public static Expression Assign(
        this MemberExpression memberExpression,
        Expression valueExpression)
    {
        return memberExpression.Member is FieldInfo { IsInitOnly: true }
            ? (BinaryExpression)Activator.CreateInstance(
                GetAssignBinaryExpressionType(),
                BindingFlags.NonPublic | BindingFlags.Instance,
                null,
                [memberExpression, valueExpression],
                null)!
            : Expression.Assign(memberExpression, valueExpression);

        [UnconditionalSuppressMessage(
            "ReflectionAnalysis", "IL2026",
            Justification = "DynamicDependency ensures AssignBinaryExpression isn't trimmed")]
        static Type GetAssignBinaryExpressionType()
            => typeof(Expression).Assembly.GetType("System.Linq.Expressions.AssignBinaryExpression", throwOnError: true)!;
    }

    /// <summary>
    ///     If the given a method-call expression represents a call to <see cref="EF.Property{TProperty}" />, then this
    ///     method extracts the entity expression and property name.
    /// </summary>
    /// <param name="methodCallExpression">The method-call expression for <see cref="EF.Property{TProperty}" /></param>
    /// <param name="entityExpression">The extracted entity access expression.</param>
    /// <param name="propertyName">The accessed property name.</param>
    /// <returns><see langword="true" /> if the method-call was for <see cref="EF.Property{TProperty}" />; <see langword="false" /> otherwise.</returns>
    public static bool TryGetEFPropertyArguments(
        this MethodCallExpression methodCallExpression,
        [NotNullWhen(true)] out Expression? entityExpression,
        [NotNullWhen(true)] out string? propertyName)
    {
        if (methodCallExpression.Method.IsEFPropertyMethod()
            && methodCallExpression.Arguments[1] is ConstantExpression propertyNameExpression)
        {
            entityExpression = methodCallExpression.Arguments[0];
            propertyName = (string)propertyNameExpression.Value!;
            return true;
        }

        (entityExpression, propertyName) = (null, null);
        return false;
    }

    /// <summary>
    ///     If the given a method-call expression represents a call to indexer on the entity, then this
    ///     method extracts the entity expression and property name.
    /// </summary>
    /// <param name="methodCallExpression">The method-call expression for indexer.</param>
    /// <param name="model">The model to use.</param>
    /// <param name="entityExpression">The extracted entity access expression.</param>
    /// <param name="propertyName">The accessed property name.</param>
    /// <returns><see langword="true" /> if the method-call was for indexer; <see langword="false" /> otherwise.</returns>
    public static bool TryGetIndexerArguments(
        this MethodCallExpression methodCallExpression,
        IModel model,
        [NotNullWhen(true)] out Expression? entityExpression,
        [NotNullWhen(true)] out string? propertyName)
    {
        if (model.IsIndexerMethod(methodCallExpression.Method)
            && methodCallExpression.Arguments[0] is ConstantExpression propertyNameExpression)
        {
            entityExpression = methodCallExpression.Object!;
            propertyName = (string)propertyNameExpression.Value!;

            return true;
        }

        (entityExpression, propertyName) = (null, null);
        return false;
    }

    /// <summary>
    ///     Gets the <see cref="PropertyInfo" /> represented by a simple property-access expression.
    /// </summary>
    /// <remarks>
    ///     This method is typically used to parse property access lambdas from fluent APIs.
    /// </remarks>
    /// <param name="propertyAccessExpression">The expression.</param>
    /// <returns>The <see cref="PropertyInfo" />.</returns>
    public static PropertyInfo GetPropertyAccess(this LambdaExpression propertyAccessExpression)
        => propertyAccessExpression.GetInternalMemberAccess<PropertyInfo>();

    /// <summary>
    ///     Gets the <see cref="MemberInfo" /> represented by a simple member-access expression.
    /// </summary>
    /// <remarks>
    ///     This method is typically used to parse member access lambdas from fluent APIs.
    /// </remarks>
    /// <param name="memberAccessExpression">The expression.</param>
    /// <returns>The <see cref="MemberInfo" />.</returns>
    public static MemberInfo GetMemberAccess(this LambdaExpression memberAccessExpression)
        => memberAccessExpression.GetInternalMemberAccess<MemberInfo>();

    private static TMemberInfo GetInternalMemberAccess<TMemberInfo>(this LambdaExpression memberAccessExpression)
        where TMemberInfo : MemberInfo
    {
        Check.DebugAssert(
            memberAccessExpression.Parameters.Count == 1,
            $"Parameters.Count is {memberAccessExpression.Parameters.Count}");

        var parameterExpression = memberAccessExpression.Parameters[0];
        var memberInfo = parameterExpression.MatchSimpleMemberAccess<TMemberInfo>(memberAccessExpression.Body);

        return memberInfo == null
            ? throw new ArgumentException(
                CoreStrings.InvalidMemberExpression(memberAccessExpression),
                nameof(memberAccessExpression))
            : (TMemberInfo)memberInfo.ResolveMemberForType(parameterExpression.Type);
    }

    /// <summary>
    ///     Returns a list of <see cref="PropertyInfo" /> extracted from the given simple
    ///     <see cref="LambdaExpression" />.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Only simple expressions are supported, such as those used to reference a property.
    ///     </para>
    ///     <para>
    ///         This method is typically used by database providers (and other extensions). It is generally
    ///         not used in application code.
    ///     </para>
    /// </remarks>
    /// <param name="propertyAccessExpression">The expression.</param>
    /// <returns>The list of referenced properties.</returns>
    public static IReadOnlyList<PropertyInfo> GetPropertyAccessList(this LambdaExpression propertyAccessExpression)
    {
        if (propertyAccessExpression.Parameters.Count != 1)
        {
            throw new ArgumentException(
                CoreStrings.InvalidMembersExpression(propertyAccessExpression),
                nameof(propertyAccessExpression));
        }

        var propertyPaths = propertyAccessExpression
            .MatchMemberAccessList((p, e) => e.MatchSimpleMemberAccess<PropertyInfo>(p));

        return propertyPaths
            ?? throw new ArgumentException(
                CoreStrings.InvalidMembersExpression(propertyAccessExpression),
                nameof(propertyAccessExpression));
    }

    /// <summary>
    ///     Returns a list of <see cref="MemberInfo" /> extracted from the given simple
    ///     <see cref="LambdaExpression" />.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Only simple expressions are supported, such as those used to reference a member.
    ///     </para>
    ///     <para>
    ///         This method is typically used by database providers (and other extensions). It is generally
    ///         not used in application code.
    ///     </para>
    /// </remarks>
    /// <param name="memberAccessExpression">The expression.</param>
    /// <returns>The list of referenced members.</returns>
    public static IReadOnlyList<MemberInfo> GetMemberAccessList(this LambdaExpression memberAccessExpression)
    {
        var memberPaths = memberAccessExpression
            .MatchMemberAccessList((p, e) => e.MatchSimpleMemberAccess<MemberInfo>(p));

        return memberPaths
            ?? throw new ArgumentException(
                CoreStrings.InvalidMembersExpression(memberAccessExpression),
                nameof(memberAccessExpression));
    }

    /// <summary>
    ///     <para>
    ///         Creates an <see cref="Expression" /> tree representing reading a value from a <see cref="ValueBuffer" />
    ///     </para>
    ///     <para>
    ///         This method is typically used by database providers (and other extensions). It is generally
    ///         not used in application code.
    ///     </para>
    /// </summary>
    /// <param name="valueBuffer">The expression that exposes the <see cref="ValueBuffer" />.</param>
    /// <param name="type">The type to read.</param>
    /// <param name="index">The index in the buffer to read from.</param>
    /// <param name="property">The IPropertyBase being read if any.</param>
    /// <returns>An expression to read the value.</returns>
    public static Expression CreateValueBufferReadValueExpression(
        this Expression valueBuffer,
        Type type,
        int index,
        IPropertyBase? property)
        => property is INavigationBase
            ? Expression.Constant(null, typeof(object))
            : Expression.Call(
                MakeValueBufferTryReadValueMethod(type),
                valueBuffer,
                Expression.Constant(index),
                Expression.Constant(property, typeof(IPropertyBase)));

    /// <summary>
    ///     <para>
    ///         MethodInfo which is used to generate an <see cref="Expression" /> tree representing reading a value from a
    ///         <see cref="ValueBuffer" />
    ///     </para>
    ///     <para>
    ///         This method is typically used by database providers (and other extensions). It is generally
    ///         not used in application code.
    ///     </para>
    /// </summary>
    public static readonly MethodInfo ValueBufferTryReadValueMethod
        = typeof(ExpressionExtensions).GetTypeInfo().GetDeclaredMethod(nameof(ValueBufferTryReadValue))!;

    [UnconditionalSuppressMessage(
        "ReflectionAnalysis", "IL2060",
        Justification = "ValueBufferTryReadValueMethod has no DynamicallyAccessedMembers annotations and is safe to construct.")]
    private static MethodInfo MakeValueBufferTryReadValueMethod(Type type)
        => ValueBufferTryReadValueMethod.MakeGenericMethod(type);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static TValue ValueBufferTryReadValue<TValue>(
#pragma warning disable IDE0060 // Remove unused parameter
        in ValueBuffer valueBuffer,
        int index,
        IPropertyBase property)
#pragma warning restore IDE0060 // Remove unused parameter
        => (TValue)valueBuffer[index]!;

    /// <summary>
    ///     <para>
    ///         Creates an <see cref="Expression" /> tree representing reading of a key values on given expression.
    ///     </para>
    ///     <para>
    ///         This method is typically used by database providers (and other extensions). It is generally
    ///         not used in application code.
    ///     </para>
    /// </summary>
    /// <param name="target">The expression that will be root for generated read operation.</param>
    /// <param name="properties">The list of properties to use to generate key values.</param>
    /// <param name="makeNullable">A value indicating if the key values should be read nullable.</param>
    /// <returns>An expression to read the key values.</returns>
    public static Expression CreateKeyValuesExpression(
        this Expression target,
        IReadOnlyList<IProperty> properties,
        bool makeNullable = false)
        => properties.Count == 1
            ? CreateEFPropertyExpression(target, (IReadOnlyProperty)properties[0], makeNullable)
            : Expression.NewArrayInit(
                typeof(object),
                properties
                    .Select(p => Expression.Convert(CreateEFPropertyExpression(target, (IReadOnlyProperty)p, makeNullable), typeof(object))));

    /// <summary>
    ///     Creates an expression tree representing access to the given property, including any containing complex properties.
    /// </summary>
    /// <param name="target">The expression for the containing entity or complex type where property access starts.</param>
    /// <param name="property">The property to access.</param>
    /// <param name="makeNullable">A value indicating whether the property value should be nullable.</param>
    /// <returns>An expression to access the property.</returns>
    public static Expression CreateEFPropertyExpression(this Expression target, IReadOnlyProperty property, bool makeNullable)
    {
        var targetType = target.Type.UnwrapNullableType();
        if (property.DeclaringType is not IReadOnlyComplexType
            || property.DeclaringType.ClrType.IsAssignableFrom(targetType))
        {
            return CreateEFPropertyExpression(
                target, property.DeclaringType.ClrType, property.ClrType, property.Name, makeNullable);
        }

        var complexProperties = new Stack<IReadOnlyComplexProperty>();
        var declaringType = property.DeclaringType;
        while (declaringType is IReadOnlyComplexType complexType
               && !complexType.ClrType.IsAssignableFrom(targetType))
        {
            complexProperties.Push(complexType.ComplexProperty);
            declaringType = complexType.ComplexProperty.DeclaringType;
        }

        foreach (var complexProperty in complexProperties)
        {
            target = CreateEFPropertyExpression(
                target, complexProperty.DeclaringType.ClrType, complexProperty.ClrType, complexProperty.Name, makeNullable: false);
        }

        return CreateEFPropertyExpression(
            target, property.DeclaringType.ClrType, property.ClrType, property.Name, makeNullable);
    }

    /// <inheritdoc cref="CreateEFPropertyExpression(Expression, IPropertyBase, bool)" />
    /// <remarks>
    ///     This overload accesses the property directly on <paramref name="target" />. To include containing complex properties,
    ///     use the overload accepting <see cref="IReadOnlyProperty" />.
    /// </remarks>
    public static Expression CreateEFPropertyExpression(this Expression target, IProperty property, bool makeNullable)
        => CreateEFPropertyExpression(target, (IPropertyBase)property, makeNullable);

    /// <summary>
    ///     <para>
    ///         Creates an <see cref="Expression" /> tree representing EF property access on given expression.
    ///     </para>
    ///     <para>
    ///         This method is typically used by database providers (and other extensions). It is generally
    ///         not used in application code.
    ///     </para>
    /// </summary>
    /// <param name="target">The expression that will be root for generated read operation.</param>
    /// <param name="property">The property to access.</param>
    /// <param name="makeNullable">A value indicating if the value can be nullable.</param>
    /// <returns>An expression to access EF property on given expression.</returns>
    public static Expression CreateEFPropertyExpression(
        this Expression target,
        IPropertyBase property,
        bool makeNullable = true) // No shadow entities in runtime
        => CreateEFPropertyExpression(target, property.DeclaringType.ClrType, property.ClrType, property.Name, makeNullable);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public static Expression CreateEFPropertyExpression(
        Expression target,
        Type propertyDeclaringType,
        Type propertyType,
        string propertyName,
        bool makeNullable)
    {
        if (propertyDeclaringType != target.Type
            && target.Type.IsAssignableFrom(propertyDeclaringType))
        {
            target = Expression.Convert(target, propertyDeclaringType);
        }

        if (makeNullable)
        {
            propertyType = propertyType.MakeNullable();
        }

        // EF.Property expects an object as its first argument. If the target is a struct (complex type), we need an explicit up-cast to
        // object.
        if (target.Type.IsValueType)
        {
            target = Expression.Convert(target, typeof(object));
        }

        return Expression.Call(
            EF.MakePropertyMethod(propertyType),
            target,
            Expression.Constant(propertyName));
    }

    private static readonly MethodInfo ObjectEqualsMethodInfo
        = typeof(object).GetRuntimeMethod(nameof(object.Equals), [typeof(object), typeof(object)])!;

    /// <summary>
    ///     <para>
    ///         Creates an <see cref="Expression" /> tree representing equality comparison between 2 expressions using
    ///         <see cref="object.Equals(object?, object?)" /> method.
    ///     </para>
    ///     <para>
    ///         This method is typically used by database providers (and other extensions). It is generally
    ///         not used in application code.
    ///     </para>
    /// </summary>
    /// <param name="left">The left expression in equality comparison.</param>
    /// <param name="right">The right expression in equality comparison.</param>
    /// <param name="negated">If the comparison is non-equality.</param>
    /// <returns>An expression to compare left and right expressions.</returns>
    public static Expression CreateEqualsExpression(
        Expression left,
        Expression right,
        bool negated = false)
    {
        var result = Expression.Call(ObjectEqualsMethodInfo, AddConvertToObject(left), AddConvertToObject(right));

        return negated
            ? Expression.Not(result)
            : result;

        static Expression AddConvertToObject(Expression expression)
            => expression.Type.IsValueType
                ? Expression.Convert(expression, typeof(object))
                : expression;
    }

    /// <summary>
    ///     Returns whether the given expression represents a member access and if so, returns the decomposed base expression and the member
    ///     identity.
    /// </summary>
    /// <param name="expression">The expression to check.</param>
    /// <param name="model">The model being used.</param>
    /// <param name="baseExpression">The given expression, with the top-level member access node removed.</param>
    /// <returns>
    ///     <see langword="true" /> if <paramref name="expression" /> represents a member access, <see langword="false" /> otherwise.
    /// </returns>
    public static bool IsMemberAccess(
        Expression expression,
        IModel model,
        [NotNullWhen(true)] out Expression? baseExpression)
        => IsMemberAccess(expression, model, out baseExpression, out _);

    /// <summary>
    ///     Returns whether the given expression represents a member access and if so, returns the decomposed base expression and the member
    ///     identity.
    /// </summary>
    /// <param name="expression">The expression to check.</param>
    /// <param name="model">The model being used.</param>
    /// <param name="baseExpression">The given expression, with the top-level member access node removed.</param>
    /// <param name="memberIdentity">A <see cref="MemberIdentity" /> representing the member being accessed.</param>
    /// <returns>
    ///     <see langword="true" /> if <paramref name="expression" /> represents a member access, <see langword="false" /> otherwise.
    /// </returns>
    public static bool IsMemberAccess(
        Expression expression,
        IModel model,
        [NotNullWhen(true)] out Expression? baseExpression,
        out MemberIdentity memberIdentity)
    {
        switch (expression)
        {
            case MemberExpression { Expression: not null } member:
                baseExpression = member.Expression;
                memberIdentity = MemberIdentity.Create(member.Member);
                return true;
            case MethodCallExpression methodCall
                when methodCall.TryGetEFPropertyArguments(out baseExpression, out var propertyName)
                || methodCall.TryGetIndexerArguments(model, out baseExpression, out propertyName):
                memberIdentity = MemberIdentity.Create(propertyName);
                return true;
            default:
                memberIdentity = MemberIdentity.None;
                baseExpression = null;
                return false;
        }
    }
}
