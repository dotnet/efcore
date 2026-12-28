// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Diagnostics;

/// <summary>
///     A <see cref="DiagnosticSource" /> event payload class for events about a value-converted value whose provider value is
///     converted or used in a query.
/// </summary>
/// <remarks>
///     See <see href="https://aka.ms/efcore-docs-diagnostics">Logging, events, and diagnostics</see> for more information and examples.
/// </remarks>
public class ProviderValueConversionEventData : EventData
{
    /// <summary>
    ///     Constructs the event payload.
    /// </summary>
    /// <param name="eventDefinition">The event definition.</param>
    /// <param name="messageGenerator">A delegate that generates a log message for this event.</param>
    /// <param name="valueConverter">The value converter.</param>
    /// <param name="expression">The value-converted expression, as the database provider has translated it.</param>
    /// <param name="property">The property that the expression gets its value from, or <see langword="null" /> if there is none.</param>
    public ProviderValueConversionEventData(
        EventDefinitionBase eventDefinition,
        Func<EventDefinitionBase, EventData, string> messageGenerator,
        ValueConverter valueConverter,
        Expression expression,
        IProperty? property)
        : base(eventDefinition, messageGenerator)
    {
        ValueConverter = valueConverter;
        Expression = expression;
        Property = property;
    }

    /// <summary>
    ///     The value converter.
    /// </summary>
    public virtual ValueConverter ValueConverter { get; }

    /// <summary>
    ///     The value-converted expression, as the database provider has translated it.
    /// </summary>
    public virtual Expression Expression { get; }

    /// <summary>
    ///     The property that the expression gets its value from, or <see langword="null" /> if there is none.
    /// </summary>
    public virtual IProperty? Property { get; }
}
