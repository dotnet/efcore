// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Diagnostics.CodeAnalysis;

namespace Microsoft.EntityFrameworkCore.Storage.ValueConversion;

/// <summary>
///     Describes text that stands for a <see cref="bool" /> by its first character: text that starts with
///     <see cref="TrueCharacter" />, whatever its case, is <see langword="true" />, and any other text is
///     <see langword="false" />. This is how <see cref="BoolToStringConverter" /> reads text.
/// </summary>
/// <remarks>
///     See <see href="https://aka.ms/efcore-docs-value-converters">EF Core value converters</see> for more information and examples.
/// </remarks>
public class ProviderValueFirstCharacterFormat : ProviderValueFormat
{
    private static readonly ConstructorInfo Constructor
        = typeof(ProviderValueFirstCharacterFormat).GetConstructor([typeof(char)])!;

    /// <summary>
    ///     Creates a new <see cref="ProviderValueFirstCharacterFormat" /> instance.
    /// </summary>
    /// <param name="trueCharacter">The character that text standing for <see langword="true" /> starts with, in either case.</param>
    public ProviderValueFirstCharacterFormat(char trueCharacter)
        => TrueCharacter = trueCharacter;

    /// <summary>
    ///     The character that text standing for <see langword="true" /> starts with, in either case.
    /// </summary>
    public virtual char TrueCharacter { get; }

    /// <inheritdoc />
    [Experimental(EFDiagnostics.PrecompiledQueryExperimental)]
    public override Expression ConstructorExpression
        => Expression.New(Constructor, Expression.Constant(TrueCharacter));
}
