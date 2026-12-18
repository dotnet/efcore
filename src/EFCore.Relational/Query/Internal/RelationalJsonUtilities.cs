// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage.Internal;
using Microsoft.EntityFrameworkCore.Storage.Json;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Microsoft.EntityFrameworkCore.Query.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public static class RelationalJsonUtilities
{
    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static bool HaveCompatibleValueConverters(ValueConverter? left, ValueConverter? right)
        => ReferenceEquals(left, right)
            || (left is not null
                && right is not null
                && left.ConvertsNulls == right.ConvertsNulls
                && ExpressionEqualityComparer.Instance.Equals(left.ConvertToProviderExpression, right.ConvertToProviderExpression)
                && ExpressionEqualityComparer.Instance.Equals(left.ConvertFromProviderExpression, right.ConvertFromProviderExpression));

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [return: NotNullIfNotNull(nameof(translation))]
    public static Expression? ApplyJsonResultTypeMapping(
        Expression? source,
        Expression? translation,
        ISqlExpressionFactory sqlExpressionFactory,
        IRelationalTypeMappingSource typeMappingSource,
        Func<SqlFunctionExpression, bool> jsonFunction)
    {
        if (translation is not SqlExpression expression
            || expression is SqlConstantExpression or SqlParameterExpression or SqlFragmentExpression or ColumnExpression)
        {
            return translation;
        }

        // Binary operands have already been validated; don't rescan unchanged non-JSON subtrees.
        if (source is BinaryExpression binary
            && expression is SqlBinaryExpression sqlBinary
            && sqlBinary.OperatorType == binary.NodeType
            && sqlBinary.Left.Type == binary.Left.Type.UnwrapNullableType()
            && sqlBinary.Right.Type == binary.Right.Type.UnwrapNullableType()
            && sqlBinary.Left.TypeMapping?.IsJson != true
            && sqlBinary.Right.TypeMapping?.IsJson != true)
        {
            return expression;
        }

        var visitor = new JsonValueConverterFindingExpressionVisitor(expression, jsonFunction);
        visitor.Visit(expression);
        if (visitor.HasJsonResult && visitor.HasValueConverter)
        {
            return QueryCompilationContext.NotTranslatedExpression;
        }

        if (!visitor.HasJsonResult)
        {
            return expression;
        }

        var result = sqlExpressionFactory.ApplyTypeMapping(
            expression, typeMappingSource.FindMapping(expression.Type)
                ?.WithTypeMappingInfo(new RelationalTypeMappingInfo(json: true)));
        return result.TypeMapping is { IsJson: false } mapping && result.Type != typeof(bool)
            ? new ClrTypeChangeExpression(
                result, result.Type, mapping.WithTypeMappingInfo(new RelationalTypeMappingInfo(json: true)))
            : result;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static bool ContainsCustomValueConverter(
        SqlExpression expression,
        Func<SqlFunctionExpression, bool> jsonFunction)
    {
        var visitor = new JsonValueConverterFindingExpressionVisitor(expression, jsonFunction);
        visitor.Visit(expression);
        return visitor.HasValueConverter;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static SqlExpression? GetJsonExpression(Expression? projection)
        => projection switch
        {
            SqlExpression scalar => scalar,
            RelationalStructuralTypeShaperExpression { ValueBufferExpression: JsonQueryExpression json }
                => json.Path.Count == 0
                    ? json.JsonColumn
                    : new JsonScalarExpression(
                        json.JsonColumn, json.Path, json.JsonColumn.Type, json.JsonColumn.TypeMapping, json.IsNullable),
            _ => null
        };

    private sealed class JsonValueConverterFindingExpressionVisitor(
        SqlExpression root,
        Func<SqlFunctionExpression, bool> jsonFunction) : ExpressionVisitor
    {
        public bool HasJsonResult { get; private set; }
        public bool HasValueConverter { get; private set; }

        protected override Expression VisitExtension(Expression node)
        {
            if (node is ExistsExpression)
            {
                // The subquery's predicates have already been validated in their own translation scope.
                return node;
            }

            HasJsonResult |= node is SqlExpression
            {
                TypeMapping: { IsJson: true, ElementTypeMapping: null } mapping
            } && mapping is not StructuralJsonTypeMapping && !HasCustomConverter(mapping);

            if (IsNormalizedBoolean(node))
            {
                if (node is SqlBinaryExpression { OperatorType: ExpressionType.AndAlso or ExpressionType.OrElse } binary)
                {
                    ValidateBooleanOperand(binary.Left);
                    ValidateBooleanOperand(binary.Right);
                }
                else
                {
                    ValidateBooleanOperand((SqlExpression)node);
                }

                return node;
            }

            if (node is SqlExpression { TypeMapping: { ElementTypeMapping: null } typeMapping }
                && HasCustomConverter(typeMapping))
            {
                HasValueConverter = true;
            }

            if (node is SqlFunctionExpression function && jsonFunction(function))
            {
                return node;
            }

            if (node is ScalarSubqueryExpression subquery)
            {
                Visit(subquery.Subquery.Projection[0].Expression);
                return node;
            }

            if (node is CaseExpression caseExpression)
            {
                foreach (var clause in caseExpression.WhenClauses)
                {
                    var testVisitor = new JsonValueConverterFindingExpressionVisitor(clause.Test, jsonFunction);
                    testVisitor.Visit(clause.Test);
                    if (testVisitor.HasJsonResult && testVisitor.HasValueConverter)
                    {
                        HasJsonResult = HasValueConverter = true;
                        return node;
                    }

                    Visit(clause.Result);
                }

                Visit(caseExpression.ElseResult);
                return node;
            }

            return HasJsonResult && HasValueConverter ? node : base.VisitExtension(node);
        }

        private void ValidateBooleanOperand(SqlExpression operand)
        {
            var visitor = new JsonValueConverterFindingExpressionVisitor(operand, jsonFunction);
            visitor.Visit(operand);
            HasJsonResult |= visitor.HasJsonResult;
            HasValueConverter |= visitor.HasJsonResult && visitor.HasValueConverter;
        }

        private static bool HasCustomConverter(RelationalTypeMapping mapping)
            => mapping.Converter is { } converter
                && !(converter.GetType() is { IsGenericType: true } type
                    && type.GetGenericTypeDefinition() == typeof(EnumToNumberConverter<,>));

        private bool IsNormalizedBoolean(Expression node)
            => node is SqlExpression { TypeMapping.Converter: null, Type: var type }
                && type == typeof(bool)
                && (node is SqlBinaryExpression or SqlUnaryExpression)
                && (node != root || node is SqlBinaryExpression { OperatorType: ExpressionType.AndAlso or ExpressionType.OrElse });
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
#pragma warning disable EF1001 // Internal EF Core API usage.
    public static object? ReadJsonScalar(JsonElement element, object? value, JsonValueReaderWriter readerWriter, DbContext? context = null)
        => element.ValueKind switch
        {
            JsonValueKind.Null => null,
            JsonValueKind.String => element.GetString(),
            JsonValueKind.Number => (readerWriter is IJsonConvertedValueReaderWriter converted
                ? converted.Converter.ConvertToProvider(value, context)
                : value is Enum
                    ? Convert.ToDecimal(value, CultureInfo.InvariantCulture)
                    : value) ?? ReadNumber(element, readerWriter),
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => element.GetRawText()
        };

    private static object ReadNumber(JsonElement element, JsonValueReaderWriter readerWriter)
    {
        var providerType = readerWriter is IJsonConvertedValueReaderWriter converted
            ? converted.Converter.ProviderClrType
            : readerWriter.ValueType;
        return providerType.UnwrapNullableType() == typeof(decimal)
            ? element.GetDecimal()
            : element.TryGetInt64(out var number)
                ? number
                : (object)element.GetDouble();
    }
#pragma warning restore EF1001

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static readonly MethodInfo SerializeComplexTypeToJsonMethod =
        typeof(RelationalJsonUtilities).GetTypeInfo().GetDeclaredMethod(nameof(SerializeComplexTypeToJson))!;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static string? SerializeComplexTypeToJson(
        IComplexType complexType, object? value, bool collection, DbContext? context = null)
    {
        // Note that we treat toplevel null differently: we return a relational NULL for that case. For nested nulls,
        // we return JSON null string (so you get { "foo": null })
        if (value is null)
        {
            return null;
        }

        var stream = new MemoryStream();
        var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = false });

        WriteJson(writer, complexType, value, collection);

        writer.Flush();

        return Encoding.UTF8.GetString(stream.GetBuffer(), 0, (int)stream.Length);

        void WriteJson(Utf8JsonWriter writer, IComplexType complexType, object? value, bool collection)
        {
            if (collection)
            {
                if (value is null)
                {
                    writer.WriteNullValue();

                    return;
                }

                writer.WriteStartArray();

                foreach (var element in (IEnumerable)value)
                {
                    WriteJsonObject(writer, complexType, element);
                }

                writer.WriteEndArray();
                return;
            }

            WriteJsonObject(writer, complexType, value);
        }

        void WriteJsonObject(Utf8JsonWriter writer, IComplexType complexType, object? objectValue)
        {
            if (objectValue is null)
            {
                writer.WriteNullValue();
                return;
            }

            writer.WriteStartObject();

            foreach (var property in complexType.GetProperties())
            {
                var jsonPropertyName = property.GetJsonPropertyName();
                Check.DebugAssert(jsonPropertyName is not null);
                writer.WritePropertyName(jsonPropertyName);

                var jsonValueReaderWriter = property.GetTypeMapping().JsonValueReaderWriter;

                var propertyValue = property.GetGetter().GetClrValue(objectValue);
                if (propertyValue is null && jsonValueReaderWriter?.HandlesNullWrites != true)
                {
                    if (!property.IsNullable)
                    {
                        throw new InvalidOperationException(RelationalStrings.NullValueInRequiredJsonProperty(property.Name));
                    }

                    writer.WriteNullValue();
                }
                else
                {
                    Check.DebugAssert(jsonValueReaderWriter is not null, "Missing JsonValueReaderWriter on JSON property");
                    jsonValueReaderWriter.ToJson(writer, propertyValue, context);
                }
            }

            foreach (var complexProperty in complexType.GetComplexProperties())
            {
                var jsonPropertyName = complexProperty.GetJsonPropertyName();
                Check.DebugAssert(jsonPropertyName is not null);
                writer.WritePropertyName(jsonPropertyName);

                var propertyValue = complexProperty.GetGetter().GetClrValue(objectValue);

                if (propertyValue is null && !complexProperty.IsNullable)
                {
                    throw new InvalidOperationException(RelationalStrings.NullValueInRequiredJsonProperty(complexProperty.Name));
                }

                WriteJson(writer, complexProperty.ComplexType, propertyValue, complexProperty.IsCollection);
            }

            writer.WriteEndObject();
        }
    }

}
