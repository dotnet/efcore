// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace Microsoft.EntityFrameworkCore.Diagnostics;

/// <summary>
///     A <see cref="DiagnosticSource" /> event payload class for events about a value-converted value whose provider value is
///     converted in a query.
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
    /// <param name="expression">The value-converted expression whose provider value is converted.</param>
    public ProviderValueConversionEventData(
        EventDefinitionBase eventDefinition,
        Func<EventDefinitionBase, EventData, string> messageGenerator,
        ValueConverter valueConverter,
        SqlExpression expression)
        : base(eventDefinition, messageGenerator)
    {
        ValueConverter = valueConverter;
        Expression = expression;
    }

    /// <summary>
    ///     The value converter.
    /// </summary>
    public virtual ValueConverter ValueConverter { get; }

    /// <summary>
    ///     The value-converted expression whose provider value is converted.
    /// </summary>
    public virtual SqlExpression Expression { get; }
}
