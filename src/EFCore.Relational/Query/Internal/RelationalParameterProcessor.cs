// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Globalization;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage.Internal;

namespace Microsoft.EntityFrameworkCore.Query.Internal;

/// <summary>
///     This visitor processes the parameters of <see cref="FromSqlExpression" />, expanding them and creating the appropriate
///     <see cref="IRelationalParameter" /> for them, and ensures parameter names are unique across the SQL tree.
/// </summary>
/// <remarks>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </remarks>
public class RelationalParameterProcessor : ExpressionVisitor
{
    private readonly IDictionary<FromSqlExpression, Expression> _visitedFromSqlExpressions
        = new Dictionary<FromSqlExpression, Expression>(ReferenceEqualityComparer.Instance);

    private readonly ISqlExpressionFactory _sqlExpressionFactory;
    private readonly IRelationalTypeMappingSource _typeMappingSource;
    private readonly ISqlGenerationHelper _sqlGenerationHelper;
    private readonly IParameterNameGeneratorFactory _parameterNameGeneratorFactory;

    /// <summary>
    ///     Contains parameter names seen so far, for uniquification. These parameter names have already gone through
    ///     <see cref="ISqlGenerationHelper.GenerateParameterName(string)" /> (i.e. they're prefixed), since
    ///     <see cref="DbParameter.ParameterName" /> can be prefixed or not.
    /// </summary>
    private readonly HashSet<string> _prefixedParameterNames = [with(StringComparer.OrdinalIgnoreCase)];

    /// <summary>
    ///     Contains the (prefixed) names of the <see cref="DbParameter" />s whose names are written directly into the SQL passed to
    ///     FromSql/SqlQuery (as opposed to referenced positionally via {n}). These names can't be changed, so every other parameter,
    ///     whether it is visited before or after, has to avoid them. See #32932.
    /// </summary>
    private readonly HashSet<string> _hardCodedParameterNames = [with(StringComparer.OrdinalIgnoreCase)];

    private readonly Dictionary<string, SqlParameterExpression> _sqlParameters = [];

    private Dictionary<DbParameter, RawRelationalParameter>? _processedDbParameters;

    private ParametersCacheDecorator _parametersDecorator;
    private ParameterNameGenerator _parameterNameGenerator;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public RelationalParameterProcessor(
        RelationalParameterBasedSqlProcessorDependencies dependencies)
    {
        Dependencies = dependencies;

        _sqlExpressionFactory = dependencies.SqlExpressionFactory;
        _typeMappingSource = dependencies.TypeMappingSource;
        _parameterNameGeneratorFactory = dependencies.ParameterNameGeneratorFactory;
        _sqlGenerationHelper = dependencies.SqlGenerationHelper;
        _parametersDecorator = default!;
        _parameterNameGenerator = default!;
    }

    /// <summary>
    ///     Relational provider-specific dependencies for this service.
    /// </summary>
    protected virtual RelationalParameterBasedSqlProcessorDependencies Dependencies { get; }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual Expression Expand(Expression queryExpression, ParametersCacheDecorator parametersDecorator)
    {
        _visitedFromSqlExpressions.Clear();
        _prefixedParameterNames.Clear();
        _hardCodedParameterNames.Clear();
        _sqlParameters.Clear();
        _processedDbParameters?.Clear();
        _parameterNameGenerator = _parameterNameGeneratorFactory.Create();
        _parametersDecorator = parametersDecorator;

        // The names hard-coded in FromSql SQL have to be known before any other parameter is named, since EF-generated parameters (e.g.
        // for captured variables) may be visited first.
        new HardCodedParameterNameCollector(this).Visit(queryExpression);

        var result = Visit(queryExpression);

        return result;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override Expression VisitExtension(Expression node)
        => node switch
        {
            FromSqlExpression fromSql
                => _visitedFromSqlExpressions.TryGetValue(fromSql, out var visitedFromSql)
                    ? visitedFromSql
                    : _visitedFromSqlExpressions[fromSql] = VisitFromSql(fromSql),

            SqlParameterExpression parameter => VisitSqlParameter(parameter),

            _ => base.VisitExtension(node)
        };

    private SqlParameterExpression VisitSqlParameter(SqlParameterExpression parameter)
    {
        var typeMapping = parameter.TypeMapping!;

        // Try to see if a parameter already exists - if so, just integrate the same placeholder into the SQL instead of sending the same
        // data twice.
        // Note that if the type mapping differs, we do send the same data twice (e.g. the same string may be sent once as Unicode, once as
        // non-Unicode).
        // TODO: Note that we perform Equals comparison on the value converter. We should be able to do reference comparison, but for
        // that we need to ensure that there's only ever one type mapping instance (i.e. no type mappings are ever instantiated out of the
        // type mapping source). See #30677.
        if (_sqlParameters.TryGetValue(parameter.InvariantName, out var existingParameter)
            && existingParameter is { TypeMapping: { } existingTypeMapping }
            && string.Equals(existingTypeMapping.StoreType, typeMapping.StoreType, StringComparison.OrdinalIgnoreCase)
            && existingTypeMapping.GetType() == typeMapping.GetType()
            && existingTypeMapping.IsJson == typeMapping.IsJson
            && existingTypeMapping.DbType == typeMapping.DbType
            && ReferenceEquals(existingTypeMapping.JsonValueReaderWriter, typeMapping.JsonValueReaderWriter)
            && ((existingTypeMapping.Converter is null && typeMapping.Converter is null)
                || (existingTypeMapping.Converter is not null && existingTypeMapping.Converter.Equals(typeMapping.Converter))))
        {
            return existingParameter;
        }

        var uniquifiedName = UniquifyParameterName(parameter.Name);
        var newParameter = uniquifiedName == parameter.Name
            ? parameter
            : new SqlParameterExpression(
                parameter.InvariantName,
                uniquifiedName,
                parameter.Type,
                parameter.IsNullable,
                parameter.TranslationMode,
                parameter.TypeMapping);

        return _sqlParameters[newParameter.InvariantName] = newParameter;
    }

    private FromSqlExpression VisitFromSql(FromSqlExpression fromSql)
    {
        switch (fromSql.Arguments)
        {
            case QueryParameterExpression queryParameter:
                // parameter value will never be null. It could be empty object?[]
                var parameters = _parametersDecorator.GetAndDisableCaching();
                var parameterValues = (object?[])parameters[queryParameter.Name]!;

                var subParameters = new List<IRelationalParameter>(parameterValues.Length);
                // ReSharper disable once ForCanBeConvertedToForeach
                for (var i = 0; i < parameterValues.Length; i++)
                {
                    if (parameterValues[i] is DbParameter dbParameter)
                    {
                        subParameters.Add(ProcessDbParameter(dbParameter, i));
                    }
                    else
                    {
                        var parameterName = GenerateNewParameterName();
                        subParameters.Add(
                            new TypeMappedRelationalParameter(
                                parameterName,
                                parameterName,
                                _typeMappingSource.GetMappingForValue(parameterValues[i]),
                                parameterValues[i]?.GetType().IsNullableType()));
                    }
                }

                return fromSql.Update(Expression.Constant(new CompositeRelationalParameter(queryParameter.Name, subParameters)));

            case ConstantExpression { Value: object?[] existingValues }:
            {
                var constantValues = new object?[existingValues.Length];

                for (var i = 0; i < existingValues.Length; i++)
                {
                    constantValues[i] = ProcessConstantValue(existingValues[i], i);
                }

                return fromSql.Update(Expression.Constant(constantValues, typeof(object[])));
            }

            case NewArrayExpression { Expressions: var expressions }:
            {
                var constantValues = new object?[expressions.Count];
                for (var i = 0; i < constantValues.Length; i++)
                {
                    if (expressions[i] is not SqlConstantExpression { Value: var existingValue })
                    {
                        Check.DebugFail("FromSql.Arguments must be Constant/ParameterExpression");
                        throw new InvalidOperationException();
                    }

                    constantValues[i] = ProcessConstantValue(existingValue, i);
                }

                return fromSql.Update(Expression.Constant(constantValues, typeof(object[])));
            }

            default:
                throw new UnreachableException("FromSql.Arguments must be Constant/QueryParameterExpression");
        }

        object ProcessConstantValue(object? existingConstantValue, int index)
            => existingConstantValue is DbParameter dbParameter
                ? ProcessDbParameter(dbParameter, index)
                : _sqlExpressionFactory.Constant(
                    existingConstantValue,
                    existingConstantValue?.GetType() ?? typeof(object),
                    _typeMappingSource.GetMappingForValue(existingConstantValue));

        RawRelationalParameter ProcessDbParameter(DbParameter dbParameter, int index)
        {
            _processedDbParameters ??= [];

            // In some situations, we duplicate SQL tree fragments (e.g. in GroupBy translation).
            // If the duplicated SQL happens to contain a FromSqlExpression referencing a DbParameter, that means we have the same
            // DbParameter instance referenced multiple times in the tree, and should absolutely not uniquify its name multiple times
            // (since we'd modify its name multiple times). See #37409.
            if (_processedDbParameters.TryGetValue(dbParameter, out var existingParameter))
            {
                return existingParameter;
            }

            if (string.IsNullOrEmpty(dbParameter.ParameterName))
            {
                dbParameter.ParameterName = GenerateNewParameterName();
            }
            else
            {
                var originalName = dbParameter.ParameterName;

                // The name can only be changed if EF is the one writing the parameter's name into the SQL (i.e. the SQL references the
                // argument positionally via {n}). If the SQL hard-codes the name, renaming the DbParameter would silently leave the SQL
                // pointing at a different parameter with the same name. See #32932.
                // Note that this doesn't detect SQL which references the same argument both positionally and by name; the by-name
                // reference would still be left pointing at the other parameter.
                if (IsNameHardCoded(fromSql, index, originalName))
                {
                    // Other parameters avoid this name (see _hardCodedParameterNames), so it can only already be taken by another
                    // DbParameter which also hard-codes it.
                    if (!_prefixedParameterNames.Add(_sqlGenerationHelper.GenerateParameterName(originalName)))
                    {
                        throw new InvalidOperationException(RelationalStrings.FromSqlDuplicateParameterName(originalName));
                    }
                }
                else
                {
                    dbParameter.ParameterName = UniquifyParameterName(originalName);
                }
            }

            return _processedDbParameters[dbParameter] = new RawRelationalParameter(dbParameter.ParameterName, dbParameter);
        }
    }

    // A parameter that isn't referenced positionally only reserves its name if the SQL references that name. An unused parameter is
    // renamed like before. The match accepts any of the common parameter prefixes, in any case, so a real reference isn't missed
    // whichever prefix the provider uses; a false match (e.g. inside a string literal) only means the name is treated as hard-coded.
    private static bool IsNameHardCoded(FromSqlExpression fromSql, int index, string parameterName)
        => !ReferencesArgumentByPosition(fromSql.Sql, index)
            && ReferencesParameterByName(fromSql.Sql, parameterName.TrimStart(ParameterPrefixes));

    private static readonly char[] ParameterPrefixes = ['@', ':', '$', '?'];

    /// <summary>
    ///     Returns whether the given SQL contains a reference to a parameter with the given (unprefixed) name, ignoring case: the name
    ///     preceded by one of <c>@</c>, <c>:</c>, <c>$</c> or <c>?</c> and not followed by a letter, digit or underscore.
    /// </summary>
    internal static bool ReferencesParameterByName(string sql, string name)
    {
        if (name.Length == 0)
        {
            return false;
        }

        for (var start = 0;;)
        {
            var i = sql.IndexOf(name, start, StringComparison.OrdinalIgnoreCase);
            if (i < 0)
            {
                return false;
            }

            var end = i + name.Length;
            if (i > 0
                && ParameterPrefixes.Contains(sql[i - 1])
                && (end == sql.Length || !IsWordCharacter(sql[end])))
            {
                return true;
            }

            start = i + 1;
        }

        static bool IsWordCharacter(char c)
            => char.IsLetterOrDigit(c) || c == '_';
    }

    private void CollectHardCodedParameterNames(FromSqlExpression fromSql)
    {
        var arguments = fromSql.Arguments switch
        {
            QueryParameterExpression queryParameter => (object?[]?)_parametersDecorator.GetAndDisableCaching()[queryParameter.Name],
            ConstantExpression { Value: object?[] constantValues } => constantValues,
            NewArrayExpression { Expressions: var expressions }
                => expressions.Select(e => e is SqlConstantExpression constant ? constant.Value : null).ToArray(),
            _ => null
        };

        if (arguments is null)
        {
            return;
        }

        for (var i = 0; i < arguments.Length; i++)
        {
            if (arguments[i] is DbParameter { ParameterName: { Length: > 0 } name }
                && IsNameHardCoded(fromSql, i, name))
            {
                _hardCodedParameterNames.Add(_sqlGenerationHelper.GenerateParameterName(name));
            }
        }
    }

    private sealed class HardCodedParameterNameCollector(RelationalParameterProcessor processor) : ExpressionVisitor
    {
        protected override Expression VisitExtension(Expression node)
        {
            if (node is FromSqlExpression fromSql)
            {
                processor.CollectHardCodedParameterNames(fromSql);
            }

            return base.VisitExtension(node);
        }
    }

    /// <summary>
    ///     Returns whether the given composite format string (as passed to <see cref="string.Format(string, object[])" />) contains a
    ///     placeholder for the argument at the given index, e.g. <c>{0}</c>, <c>{0,5}</c> or <c>{0:x}</c>. Escaped braces
    ///     (<c>{{0}}</c>) are not placeholders.
    /// </summary>
    internal static bool ReferencesArgumentByPosition(string sql, int index)
    {
        for (var i = 0; i < sql.Length; i++)
        {
            if (sql[i] != '{')
            {
                continue;
            }

            // '{{' is an escaped brace
            if (i + 1 < sql.Length && sql[i + 1] == '{')
            {
                i++;
                continue;
            }

            var j = i + 1;
            var digitsStart = j;
            while (j < sql.Length && sql[j] is >= '0' and <= '9')
            {
                j++;
            }

            if (j == digitsStart
                || !int.TryParse(sql.AsSpan(digitsStart, j - digitsStart), NumberStyles.None, CultureInfo.InvariantCulture, out var value)
                || value != index)
            {
                continue;
            }

            while (j < sql.Length && char.IsWhiteSpace(sql[j]))
            {
                j++;
            }

            if (j < sql.Length && sql[j] is ',' or ':' or '}')
            {
                return true;
            }
        }

        return false;
    }

    private string GenerateNewParameterName()
    {
        string name, prefixedName;
        do
        {
            name = _parameterNameGenerator.GenerateNext();
            prefixedName = _sqlGenerationHelper.GenerateParameterName(name);
        }
        while (_prefixedParameterNames.Contains(prefixedName) || _hardCodedParameterNames.Contains(prefixedName));

        _prefixedParameterNames.Add(prefixedName);
        return name;
    }

    private string UniquifyParameterName(string originalName)
    {
        var parameterName = originalName;
        var prefixedName = _sqlGenerationHelper.GenerateParameterName(originalName);
        for (var j = 0; _prefixedParameterNames.Contains(prefixedName) || _hardCodedParameterNames.Contains(prefixedName); j++)
        {
            parameterName = originalName + j;
            prefixedName = _sqlGenerationHelper.GenerateParameterName(parameterName);
        }

        _prefixedParameterNames.Add(prefixedName);
        return parameterName;
    }
}
