// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Microsoft.EntityFrameworkCore.Diagnostics;

/// <summary>
///     The <see cref="DiagnosticSource" /> event payload base class for events that
///     references two <see cref="ValueConverter" />.
/// </summary>
/// <remarks>
///     See <see href="https://aka.ms/efcore-docs-diagnostics">Logging, events, and diagnostics</see> for more information and examples.
/// </remarks>
public class TwoValueConvertersEventData : EventData
{
    /// <summary>
    ///     Constructs the event payload.
    /// </summary>
    /// <param name="eventDefinition">The event definition.</param>
    /// <param name="messageGenerator">A delegate that generates a log message for this event.</param>
    /// <param name="firstConverter">The first value converter.</param>
    /// <param name="secondConverter">The second value converter.</param>
    public TwoValueConvertersEventData(
        EventDefinitionBase eventDefinition,
        Func<EventDefinitionBase, EventData, string> messageGenerator,
        ValueConverter firstConverter,
        ValueConverter secondConverter)
        : base(eventDefinition, messageGenerator)
    {
        FirstConverter = firstConverter;
        SecondConverter = secondConverter;
    }

    /// <summary>
    ///     The first value converter.
    /// </summary>
    public virtual ValueConverter FirstConverter { get; }

    /// <summary>
    ///     The second value converter.
    /// </summary>
    public virtual ValueConverter SecondConverter { get; }
}
