// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Query.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public static class DefaultIfEmptyValueSplitter
{
    private const string RuntimeParameterPrefix = "default_";

    private static readonly PropertyInfo QueryContextParametersProperty
        = typeof(QueryContext).GetProperty(nameof(QueryContext.Parameters))!;

    private static readonly MethodInfo CastByExampleMethod
        = typeof(DefaultIfEmptyValueSplitter).GetMethod(nameof(CastByExample))!;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static IReadOnlyDictionary<ProjectionMember, Expression>? TrySplit(
        Expression shaperExpression,
        Expression defaultValue,
        QueryCompilationContext queryCompilationContext)
    {
        var values = new Dictionary<ProjectionMember, Expression>();

        return Split(shaperExpression, defaultValue) ? values : null;

        bool Split(Expression shaper, Expression? value)
        {
            // A value which can't be null is read as a nullable one and converted.
            switch (shaper is UnaryExpression { NodeType: ExpressionType.Convert } convert ? convert.Operand : shaper)
            {
                case ProjectionBindingExpression { ProjectionMember: { } projectionMember }
                    when value is not null && value.Type == shaper.Type:
                    return values.TryAdd(projectionMember, value is MemberExpression member ? RegisterParameter(member) : value);

                case NewExpression { Members: not null } @new:
                    for (var i = 0; i < @new.Arguments.Count; i++)
                    {
                        if (!Split(@new.Arguments[i], GetMember(value, @new, i)))
                        {
                            return false;
                        }
                    }

                    return true;

                default:
                    return false;
            }
        }

        Expression? GetMember(Expression? value, NewExpression shaper, int index)
            => value switch
            {
                NewExpression { Members: not null } @new when @new.Constructor == shaper.Constructor
                    => @new.Arguments[index],

                ConstantExpression { Value: { } constant } when shaper.Members![index] is PropertyInfo property
                    => Expression.Constant(property.GetValue(constant), property.PropertyType),

                QueryParameterExpression or MemberExpression
                    when shaper.Members![index] is PropertyInfo property && value.Type == shaper.Type
                    => Expression.Property(value, property),

                _ => null
            };

        // The members of a parameter can't be read in the database, so each of them becomes a parameter of its own.
        Expression RegisterParameter(MemberExpression member)
        {
            var path = new Stack<PropertyInfo>();
            Expression current = member;
            while (current is MemberExpression { Member: PropertyInfo property, Expression: { } inner })
            {
                path.Push(property);
                current = inner;
            }

            if (current is not QueryParameterExpression parameter)
            {
                return member;
            }

            var name = RuntimeParameterPrefix + parameter.Name;
            Expression value = Expression.Property(
                Expression.Property(QueryCompilationContext.QueryContextParameter, QueryContextParametersProperty),
                "Item",
                Expression.Constant(parameter.Name));

            // An anonymous type can't be named in the code generated for a precompiled query, so there it has to be inferred.
            value = parameter.Type.IsAnonymousType()
                ? Expression.Call(CastByExampleMethod.MakeGenericMethod(parameter.Type), value, CreateExample(parameter.Type))
                : Expression.Convert(value, parameter.Type);

            foreach (var property in path)
            {
                name += "_" + property.Name;
                value = Expression.Property(value, property);
            }

            // Members on different paths can end up with the same name, as A.B and A_B do.
            return queryCompilationContext.RegisterUniqueRuntimeParameter(
                name, Expression.Lambda(value, QueryCompilationContext.QueryContextParameter));
        }

        static Expression CreateExample(Type type)
        {
            if (!type.IsAnonymousType())
            {
                return Expression.Default(type);
            }

            var constructor = type.GetConstructors().Single();
            var parameters = constructor.GetParameters();

            return Expression.New(
                constructor,
                parameters.Select(p => CreateExample(p.ParameterType)),
                parameters.Select(p => type.GetProperty(p.Name!)!));
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static T CastByExample<T>(object? value, T example)
        => (T)value!;
}
