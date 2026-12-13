// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Storage.ValueConversion;

/// <summary>
///     Describes the values a <see cref="ValueConverter" /> writes to the store in terms that a database provider can turn
///     back into the natively mapped value inside a query.
/// </summary>
/// <remarks>
///     See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
/// </remarks>
public abstract class StoredValueFormat
{
    private static readonly PropertyInfo InvariantTextProperty
        = typeof(StoredValueFormat).GetProperty(nameof(InvariantText))!;

    /// <summary>
    ///     The stored value is the invariant-culture text of the model value.
    /// </summary>
    public static StoredValueFormat InvariantText { get; } = new InvariantTextFormat();

    /// <summary>
    ///     An expression that creates an equal instance, for use in a compiled model.
    /// </summary>
    public abstract Expression ConstructorExpression { get; }

    private sealed class InvariantTextFormat : StoredValueFormat
    {
        public override Expression ConstructorExpression
            => Expression.Property(null, InvariantTextProperty);
    }
}

/// <summary>
///     The stored values are a known, finite list, each standing for one model value.
/// </summary>
/// <remarks>
///     See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
/// </remarks>
public class StoredValueTable : StoredValueFormat
{
    private static readonly ConstructorInfo Constructor
        = typeof(StoredValueTable).GetConstructor([typeof(KeyValuePair<object, object>[])])!;

    private static readonly ConstructorInfo EntryConstructor
        = typeof(KeyValuePair<object, object>).GetConstructor([typeof(object), typeof(object)])!;

    /// <summary>
    ///     Creates a new <see cref="StoredValueTable" /> instance.
    /// </summary>
    /// <param name="entries">Each stored value with the model value it stands for.</param>
    public StoredValueTable(params KeyValuePair<object, object>[] entries)
        => Entries = entries;

    /// <summary>
    ///     Each stored value with the model value it stands for. More than one stored value can stand for the same model value.
    /// </summary>
    public virtual IReadOnlyList<KeyValuePair<object, object>> Entries { get; }

    /// <inheritdoc />
    public override Expression ConstructorExpression
        => Expression.New(
            Constructor,
            Expression.NewArrayInit(
                typeof(KeyValuePair<object, object>),
                Entries.Select(
                    e => Expression.New(
                        EntryConstructor,
                        Box(e.Key),
                        Box(e.Value)))));

    // The inner conversion keeps the type of a literal such as a byte, which generated code would otherwise box as an int.
    private static Expression Box(object value)
        => Expression.Convert(Expression.Convert(Expression.Constant(value), value.GetType()), typeof(object));
}
