// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.EntityFrameworkCore.Query.Internal;
using static System.Linq.Expressions.Expression;

namespace Microsoft.EntityFrameworkCore.Query;

// ReSharper disable InconsistentNaming
// ReSharper disable RedundantCast
public class CSharpToLinqTranslatorTest
{
    [Fact]
    public void ArrayCreation()
        => AssertExpression(
            () => new int[3],
            "new int[3]");

    // ReSharper disable RedundantExplicitArrayCreation
    [Fact]
    public void ArrayCreation_with_initializer()
        => AssertExpression(
            () => new int[] { 1, 2 },
            "new int[] { 1, 2 }");
    // ReSharper restore RedundantExplicitArrayCreation

    // ReSharper disable BuiltInTypeReferenceStyle
    [Fact]
    public void As()
        => AssertExpression(
            () => "foo" as String,
            """ "foo" as String""");
    // ReSharper restore BuiltInTypeReferenceStyle

    [Fact]
    public void As_with_predefined_type()
        => AssertExpression(
            () => "foo" as string,
            """ "foo" as string""");

    [Theory, InlineData("1 + 2", ExpressionType.Add), InlineData("1 - 2", ExpressionType.Subtract),
     InlineData("1 * 2", ExpressionType.Multiply), InlineData("1 / 2", ExpressionType.Divide), InlineData("1 % 2", ExpressionType.Modulo),
     InlineData("1 & 2", ExpressionType.And), InlineData("1 | 2", ExpressionType.Or), InlineData("1 ^ 2", ExpressionType.ExclusiveOr),
     InlineData("1 >> 2", ExpressionType.RightShift), InlineData("1 << 2", ExpressionType.LeftShift),
     InlineData("1 < 2", ExpressionType.LessThan), InlineData("1 <= 2", ExpressionType.LessThanOrEqual),
     InlineData("1 > 2", ExpressionType.GreaterThan), InlineData("1 >= 2", ExpressionType.GreaterThanOrEqual),
     InlineData("1 == 2", ExpressionType.Equal), InlineData("1 != 2", ExpressionType.NotEqual)]
    public void Binary_int(string code, ExpressionType binaryType)
        => AssertExpression(
            MakeBinary(binaryType, Constant(1), Constant(2)),
            code);

    [Theory, InlineData("true && false", ExpressionType.AndAlso), InlineData("true || false", ExpressionType.OrElse),
     InlineData("true ^ false", ExpressionType.ExclusiveOr)]
    public void Binary_bool(string code, ExpressionType binaryType)
        => AssertExpression(
            Lambda<Func<bool>>(
                MakeBinary(binaryType, Constant(true), Constant(false))),
            code);

    [Fact]
    public void Binary_add_string()
        => AssertExpression(
            () => new[] { "foo", "bar" }.Select(s => s + "foo"),
            """new[] { "foo", "bar" }.Select(s => s + "foo")""");

    [Fact]
    public void Binary_equality_with_implicit_conversion()
        => AssertExpression(
            () => new[] { new ConvertibleName("foo") }.Where(name => (string)name == "foo"),
            """new[] { new CSharpToLinqTranslatorTest.ConvertibleName("foo") }.Where(name => name == "foo")""");

    [Fact]
    public void Binary_equality_with_implicit_conversion_on_right()
        => AssertExpression(
            () => new[] { new ConvertibleName("foo") }.Where(name => "foo" == (string)name),
            """new[] { new CSharpToLinqTranslatorTest.ConvertibleName("foo") }.Where(name => "foo" == name)""");

    [Fact]
    public void Binary_equality_with_implicit_conversion_and_explicit_conversion()
        => AssertExpression(
            () => new[] { new ConvertibleWithIntAndLong(1) }.Where(value => 1L == value),
            "new[] { new CSharpToLinqTranslatorTest.ConvertibleWithIntAndLong(1) }.Where(value => 1L == value)");

    [Fact]
    public void Binary_equality_with_implicit_conversion_to_int_and_numeric_widening()
        => AssertExpression(
            () => new[] { new ConvertibleInt(1) }.Where(value => 1L == value),
            "new[] { new CSharpToLinqTranslatorTest.ConvertibleInt(1) }.Where(value => 1L == value)");

    [Fact]
    public void Binary_equality_with_nullable_lifted_implicit_conversion()
        => AssertExpression(
            () => new[] { new NullableConversionPair(1L, new ConvertibleInt(1)) }
                .Where(pair => pair.LongValue == pair.Value),
            "new[] { new CSharpToLinqTranslatorTest.NullableConversionPair(1L, new CSharpToLinqTranslatorTest.ConvertibleInt(1)) }.Where(pair => pair.LongValue == pair.Value)");

    [Fact]
    public void Binary_inequality_with_implicit_conversion()
        => AssertExpression(
            () => new[] { new ConvertibleName("foo") }.Where(name => (string)name != "bar"),
            """new[] { new CSharpToLinqTranslatorTest.ConvertibleName("foo") }.Where(name => name != "bar")""");

    [Fact]
    public void Binary_equality_without_implicit_conversion()
        => AssertExpression(
            () => new[] { new ConvertibleName("foo") }.Where(name => name == new ConvertibleName("foo")),
            """
new[] { new CSharpToLinqTranslatorTest.ConvertibleName("foo") }
    .Where(name => name == new CSharpToLinqTranslatorTest.ConvertibleName("foo"))
""");

    [Fact]
    public void Cast()
        => AssertExpression(
            () => (object)1,
            "(object)1");

    [Fact]
    public void Coalesce()
        => AssertExpression(
            () => (object?)"foo" ?? (object)"bar",
            """(object?)"foo" ?? (object)"bar" """);

    [Theory]
    [InlineData("condition ? Math.Sqrt(4.0) : null")]
    [InlineData("condition ? (double?)Math.Sqrt(4.0) : null")]
    public void Conditional_with_nullable_true_branch(string conditional)
        => AssertExpression(
            () => new[] { true, false }.Select(condition => new NullableMetric(condition ? (double?)Math.Sqrt(4.0) : null)),
            $$"""
new[] { true, false }.Select(condition => new CSharpToLinqTranslatorTest.NullableMetric({{conditional}}))
""");

    [Theory]
    [InlineData("condition ? null : Math.Sqrt(4.0)")]
    [InlineData("condition ? null : (double?)Math.Sqrt(4.0)")]
    public void Conditional_with_nullable_false_branch(string conditional)
        => AssertExpression(
            () => new[] { true, false }.Select(condition => new NullableMetric(condition ? null : (double?)Math.Sqrt(4.0))),
            $$"""
new[] { true, false }.Select(condition => new CSharpToLinqTranslatorTest.NullableMetric({{conditional}}))
""");

    [Fact]
    public void Conditional_with_numeric_conversion()
        => AssertExpression(
            () => new[] { true, false }.Select(condition => condition ? Math.Abs(8) : Math.Sqrt(4.0)),
            "new[] { true, false }.Select(condition => condition ? Math.Abs(8) : Math.Sqrt(4.0))");

    [Fact]
    public void Coalesce_nullable_long_with_non_nullable_fallback()
        => AssertExpression(
            () => new long?[] { }.Select(value => value ?? 0L),
            "new long?[] { }.Select(value => value ?? 0L)");

    [Fact]
    public void Coalesce_nullable_long_with_nullable_fallback()
        => AssertExpression(
            () => new long?[] { }.Select(value => value ?? (long?)0L),
            "new long?[] { }.Select(value => value ?? (long?)0L)");

    [Fact]
    public void Coalesce_nullable_int_with_non_nullable_fallback()
        => AssertExpression(
            () => new int?[] { }.Select(value => value ?? 0),
            "new int?[] { }.Select(value => value ?? 0)");

    [Fact]
    public void ElementAccess_over_array()
        => AssertExpression(
            () => new[] { 1, 2, 3 }[1],
            "new[] { 1, 2, 3 } [1]");

    [Fact]
    public void ElementAccess_over_list()
        => AssertExpression(
            () => new List<int>
            {
                1,
                2,
                3
            }[1],
            "new List<int> { 1, 2, 3 }[1]");

    [Fact]
    public void IdentifierName_for_lambda_parameter()
        => AssertExpression(
            () => new[] { 1, 2, 3 }.Where(i => i == 2),
            "new[] { 1, 2, 3 }.Where(i => i == 2);");

    [Theory]
    [InlineData("int", "8", 8, typeof(int))]
    [InlineData("string", "\"Blog1\"", "Blog1", typeof(string))]
    [InlineData("string", "null", null, typeof(string))]
    [InlineData("object", "null", null, typeof(object))]
    [InlineData(
        "Microsoft.EntityFrameworkCore.Query.CSharpToLinqTranslatorTest.SomeEnum",
        "Microsoft.EntityFrameworkCore.Query.CSharpToLinqTranslatorTest.SomeEnum.One",
        SomeEnum.One, typeof(SomeEnum))]
    public void IdentifierName_for_class_constant(string typeName, string initializer, object? value, Type type)
    {
        var compilation = Compile(
            $$"""
_ = TestContainer.Test();

class TestContainer
{
    private const {{typeName}} Value = {{initializer}};
    public static {{typeName}} Test() => Value;
}
""");

        var expression = compilation.SyntaxTrees.Single().GetRoot().DescendantNodes()
            .OfType<ArrowExpressionClauseSyntax>().Single().Expression;

        Assert.Equal(Constant(value, type), Translate(expression, compilation), ExpressionEqualityComparer.Instance);
    }

    [Fact]
    public void ImplicitArrayCreation()
        => AssertExpression(
            () => new[] { 1, 2 },
            "new[] { 1, 2 }");

    [Fact]
    public void Interpolated_string()
        => AssertExpression(
            () => string.Format("Foo: {0}", new[] { (object)8 }),
            """$"Foo: {8}" """);

    [Fact]
    public void Interpolated_string_formattable()
        => AssertExpression(
            () => FormattableStringMethod(FormattableStringFactory.Create("Foo: {0}, {1}", 8, 9)),
            """CSharpToLinqTranslatorTest.FormattableStringMethod($"Foo: {8}, {9}")""");

    [Fact]
    public void Index_over_array()
        => AssertExpression(
            () => new[] { 1, 2 }[0],
            "new[] { 1, 2 }[0]");

    [Fact]
    public void Index_over_List()
        => AssertExpression(
            () => new List<int> { 1, 2 }[0],
            "new List<int> { 1, 2 }[0]");

    [Fact]
    public void Invocation_instance_method()
        => AssertExpression(
            () => "foo".Substring(2),
            """ "foo".Substring(2)""");

    [Fact]
    public void Invocation_method_with_optional_parameter()
        => AssertExpression(
            Call(
                typeof(CSharpToLinqTranslatorTest).GetMethod(nameof(ParamsAndOptionalMethod), [typeof(int), typeof(int), typeof(int[])])!,
                Constant(1),
                Constant(4),
                NewArrayInit(typeof(int))),
            "CSharpToLinqTranslatorTest.ParamsAndOptionalMethod(1, 4)");

    [Fact]
    public void Invocation_method_with_optional_parameter_missing_argument()
        => AssertExpression(
            Call(
                typeof(CSharpToLinqTranslatorTest).GetMethod(nameof(ParamsAndOptionalMethod), [typeof(int), typeof(int), typeof(int[])])!,
                Constant(1),
                Constant(3),
                NewArrayInit(typeof(int))),
            "CSharpToLinqTranslatorTest.ParamsAndOptionalMethod(1)");

    [Fact]
    public void Invocation_method_with_params_parameter_no_arguments()
        => AssertExpression(
            Call(
                typeof(CSharpToLinqTranslatorTest).GetMethod(nameof(ParamsAndOptionalMethod), [typeof(int), typeof(int), typeof(int[])])!,
                Constant(1),
                Constant(4),
                NewArrayInit(typeof(int))),
            "CSharpToLinqTranslatorTest.ParamsAndOptionalMethod(1, 4)");

    [Fact]
    public void Invocation_method_with_params_parameter_one_argument()
        => AssertExpression(
            Call(
                typeof(CSharpToLinqTranslatorTest).GetMethod(nameof(ParamsAndOptionalMethod), [typeof(int), typeof(int), typeof(int[])])!,
                Constant(1),
                Constant(4),
                NewArrayInit(typeof(int), Constant(5))),
            "CSharpToLinqTranslatorTest.ParamsAndOptionalMethod(1, 4, 5)");

    [Fact]
    public void Invocation_method_with_params_parameter_multiple_arguments()
        => AssertExpression(
            Call(
                typeof(CSharpToLinqTranslatorTest).GetMethod(nameof(ParamsAndOptionalMethod), [typeof(int), typeof(int), typeof(int[])])!,
                Constant(1),
                Constant(4),
                NewArrayInit(typeof(int), Constant(5), Constant(6))),
            "CSharpToLinqTranslatorTest.ParamsAndOptionalMethod(1, 4, 5, 6)");

    [Fact]
    public void Invocation_method_with_params_parameter_missing_argument()
        => AssertExpression(
            Call(
                typeof(CSharpToLinqTranslatorTest).GetMethod(nameof(ParamsAndOptionalMethod), [typeof(int), typeof(int), typeof(int[])])!,
                Constant(1),
                Constant(3),
                NewArrayInit(typeof(int))),
            "CSharpToLinqTranslatorTest.ParamsAndOptionalMethod(1)");

    [Fact]
    public void Invocation_method_with_argument_conversions()
        => AssertExpression(
            () => MethodWithConvertedParameters(ReturnInt(), ReturnInt(), ReturnInt(), ReturnString()),
            """
CSharpToLinqTranslatorTest.MethodWithConvertedParameters(
    CSharpToLinqTranslatorTest.ReturnInt(),
    CSharpToLinqTranslatorTest.ReturnInt(),
    CSharpToLinqTranslatorTest.ReturnInt(),
    CSharpToLinqTranslatorTest.ReturnString())
""");

    [Fact]
    public void Invocation_static_method()
        => AssertExpression(
            () => DateTime.Parse("2020-01-01"),
            """DateTime.Parse("2020-01-01")""");

    [Fact]
    public void Invocation_extension_method()
        => AssertExpression(
            () => typeof(string).GetTypeInfo(),
            "typeof(string).GetTypeInfo()");

    // ReSharper disable InvokeAsExtensionMethod
    [Fact]
    public void Invocation_extension_method_with_non_extension_syntax()
        => AssertExpression(
            () => IntrospectionExtensions.GetTypeInfo(typeof(string)),
            "typeof(string).GetTypeInfo()");
    // ReSharper restore InvokeAsExtensionMethod

    [Fact]
    public void Invocation_generic_method()
        => AssertExpression(
            () => Enumerable.Repeat("foo", 5),
            """Enumerable.Repeat("foo", 5)""");

    [Fact]
    public void Invocation_generic_extension_method()
        => AssertExpression(
            () => new[] { 1, 2, 3 }.Where(i => i > 1),
            "new[] { 1, 2, 3 }.Where(i => i > 1)");

    [Fact]
    public void Invocation_generic_queryable_extension_method()
        => AssertExpression(
            () => new[] { 1, 2, 3 }.AsQueryable().Where(i => i > 1),
            "new[] { 1, 2, 3 }.AsQueryable().Where(i => i > 1)");

    [Fact]
    public void Invocation_non_generic_method_on_generic_type()
        => AssertExpression(
            () => SomeGenericType<int>.SomeFunction(1),
            "CSharpToLinqTranslatorTest.SomeGenericType<int>.SomeFunction(1)");

    [Fact]
    public void Invocation_generic_method_on_generic_type()
        => AssertExpression(
            () => SomeGenericType<int>.SomeGenericFunction<string>(1, "foo"),
            """CSharpToLinqTranslatorTest.SomeGenericType<int>.SomeGenericFunction<string>(1, "foo")""");

    [Fact]
    public void Invocation_generic_method_with_array_parameter()
        => AssertExpression(
            () => SomeGenericType<int>.SomeGenericArrayFunction<string>(1, new[] { "foo" }),
            """CSharpToLinqTranslatorTest.SomeGenericType<int>.SomeGenericArrayFunction<string>(1, new[] { "foo" })""");

    [Theory, InlineData(
         """
        "hello"
        """, "hello"), InlineData("1", 1), InlineData("1L", 1L), InlineData("1U", 1U), InlineData("1UL", 1UL), InlineData("1.5D", 1.5),
     InlineData("1.5F", 1.5F), InlineData("true", true)]
    public void Literal(string csharpLiteral, object expectedValue)
        => AssertExpression(
            Constant(expectedValue),
            csharpLiteral);

    [Fact]
    public void Literal_decimal()
        => AssertExpression(
            () => 1.5m,
            "1.5m");

    [Theory]
    [InlineData("(decimal amount) => amount > 0 ? amount : 0")]
    [InlineData("(decimal amount) => amount > 0m ? amount : 0")]
    [InlineData("(decimal amount) => amount > 0m ? amount : 0m")]
    public void Literal_implicitly_converted_to_decimal(string code)
        => AssertExpression(
            () => new[] { 1m }.Select(amount => amount > 0m ? amount : 0m),
            $"new[] {{ 1m }}.Select({code})");

    [Fact]
    public void Literal_char_implicitly_converted_to_decimal()
        => AssertExpression(
            () => new decimal[] { 'a' },
            "new decimal[] { 'a' }");

    [Fact]
    public void Literal_implicitly_converted_to_byte()
        => AssertExpression(
            () => new byte[] { 255 },
            "new byte[] { 255 }");

    [Fact]
    public void Literal_implicitly_converted_to_long()
        => AssertExpression(
            () => new long[] { 1 },
            "new long[] { 1 }");

    [Fact]
    public void Literal_implicitly_converted_to_double()
        => AssertExpression(
            () => new double[] { 1 },
            "new double[] { 1 }");

    [Fact]
    public void Literal_null()
        => AssertExpression(
            Equal(Constant("foo"), Constant(null, typeof(string))),
            """ "foo" == null""");

    [Fact]
    public void Literal_enum()
        => AssertExpression(
            () => SomeEnum.Two,
            "CSharpToLinqTranslatorTest.SomeEnum.Two");

    [Fact]
    public void Literal_enum_with_multiple_values()
        => AssertExpression(
            Convert(
                Or(
                    Convert(Constant(SomeEnum.One), typeof(int)),
                    Convert(Constant(SomeEnum.Two), typeof(int))),
                typeof(SomeEnum)),
            "CSharpToLinqTranslatorTest.SomeEnum.One | CSharpToLinqTranslatorTest.SomeEnum.Two");

    [Fact]
    public void MemberAccess_array_length()
        => AssertExpression(
            () => new[] { 1, 2, 3 }.Length,
            "new[] { 1, 2, 3 }.Length");

    [Fact]
    public void MemberAccess_instance_property()
        => AssertExpression(
            () => "foo".Length,
            """ "foo".Length""");

    [Fact]
    public void MemberAccess_static_property()
        => AssertExpression(
            () => DateTime.Now,
            "DateTime.Now");

    // TODO: MemberAccess on fields

    [Fact]
    public void Nested_type()
        => AssertExpression(
            () => (object)new Blog(),
            "(object)new CSharpToLinqTranslatorTest.Blog()");

    [Fact]
    public void Not_boolean()
        => AssertExpression(
            Not(Constant(true)),
            "!true");

    [Fact]
    public void ObjectCreation()
        => AssertExpression(
            () => new List<int>(),
            "new List<int>()");

    [Fact]
    public void ObjectCreation_with_arguments()
        => AssertExpression(
            () => new List<int>(10),
            "new List<int>(10)");

    [Fact]
    public void ObjectCreation_with_initializers()
        => AssertExpression(
            () => new Blog(8) { Name = "foo" },
            """new CSharpToLinqTranslatorTest.Blog(8) { Name = "foo" }""");

    [Fact]
    public void ObjectCreation_with_collection_initializer()
        => AssertExpression(
            () => new List<int> { 1, 2 },
            "new List<int> { 1, 2 }");

    [Fact]
    public void ObjectCreation_with_dictionary_initializer()
        => AssertExpression(
            () => new Dictionary<string, int> { { "a", 1 }, { "b", 2 } },
            """new Dictionary<string, int> { { "a", 1 }, { "b", 2 } }""");

    [Fact]
    public void ObjectCreation_with_collection_initializer_and_overloaded_Add()
        => AssertExpression(
            () => new CollectionWithAddOverloads { 1, "a", { "b", 2 } },
            """new CSharpToLinqTranslatorTest.CollectionWithAddOverloads { 1, "a", { "b", 2 } }""");

    [Fact]
    public void ObjectCreation_with_collection_initializer_and_generic_Add()
        => AssertExpression(
            () => new CollectionWithGenericAdds<string> { 1, new[] { "a" }, { "b", 2 } },
            """new CSharpToLinqTranslatorTest.CollectionWithGenericAdds<string> { 1, new[] { "a" }, { "b", 2 } }""");

    [Fact]
    public void ObjectCreation_with_collection_initializer_and_inherited_Add()
        => AssertExpression(
            () => new DerivedCollectionWithGenericAdds { 1, { "b", 2 }, true },
            """new CSharpToLinqTranslatorTest.DerivedCollectionWithGenericAdds { 1, { "b", 2 }, true }""");

    [Fact]
    public void ObjectCreation_with_collection_initializer_and_params_or_optional_Add()
        => AssertExpression(
            () => new CollectionWithParamsAndOptionalAdd { 1, { "a", 1, 2 }, "b", { "c", new[] { 3 } } },
            """new CSharpToLinqTranslatorTest.CollectionWithParamsAndOptionalAdd { 1, { "a", 1, 2 }, "b", { "c", new[] { 3 } } }""");

    [Fact]
    public void ObjectCreation_with_collection_initializer_and_numeric_conversion()
        => AssertExpression(
            () => new List<long> { ReturnInt() },
            "new List<long> { CSharpToLinqTranslatorTest.ReturnInt() }");

    [Fact]
    public void ObjectCreation_with_collection_initializer_and_nullable_conversion()
        => AssertExpression(
            () => new List<int?> { ReturnInt() },
            "new List<int?> { CSharpToLinqTranslatorTest.ReturnInt() }");

    // The string isn't wrapped in a Convert node, the compiler leaves out reference conversions
    [Fact]
    public void ObjectCreation_with_dictionary_initializer_and_boxing()
        => AssertExpression(
            () => new Dictionary<string, object> { { "a", ReturnInt() }, { "b", ReturnString() } },
            """
new Dictionary<string, object>
{
    { "a", CSharpToLinqTranslatorTest.ReturnInt() },
    { "b", CSharpToLinqTranslatorTest.ReturnString() }
}
""");

    [Fact]
    public void ObjectCreation_with_collection_initializer_and_boxing_in_params_Add()
        => AssertExpression(
            () => new CollectionWithObjectParamsAdd { { "a", ReturnInt(), ReturnString() } },
            """
new CSharpToLinqTranslatorTest.CollectionWithObjectParamsAdd
{
    { "a", CSharpToLinqTranslatorTest.ReturnInt(), CSharpToLinqTranslatorTest.ReturnString() }
}
""");

    [Fact]
    public void ObjectCreation_with_parameterless_struct_constructor()
        => AssertExpression(
            () => new DateTime(),
            "new DateTime()");

    [Fact]
    public void Parenthesized()
        => AssertExpression(
            () => 1,
            "(1)");

    [Theory, InlineData("+8", 8, ExpressionType.UnaryPlus), InlineData("-8", 8, ExpressionType.Negate),
     InlineData("~8", 8, ExpressionType.Not)]
    public void PrefixUnary(string code, object operandValue, ExpressionType expectedNodeType)
        => AssertExpression(
            MakeUnary(expectedNodeType, Constant(8), typeof(int)),
            code);

    // ReSharper disable RedundantSuppressNullableWarningExpression
    [Fact]
    public void SuppressNullableWarningExpression()
        => AssertExpression(
            () => "foo"!,
            """ "foo"! """);
    // ReSharper restore RedundantSuppressNullableWarningExpression

    [Fact]
    public void Typeof()
        => AssertExpression(
            () => typeof(string),
            "typeof(string)");

    [Fact]
    public void Array_type()
        => AssertExpression(
            () => typeof(ParameterExpression[]),
            "typeof(ParameterExpression[])");

    protected virtual void AssertExpression<T>(Expression<Func<T>> expected, string code)
        => AssertExpression(
            expected.Body,
            code);

    protected virtual void AssertExpression(Expression expected, string code)
    {
        code = $"""
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using Microsoft.EntityFrameworkCore.Query;

_ = {code};
""";

        var compilation = Compile(code);

        var syntaxTree = compilation.SyntaxTrees.Single();

        if (syntaxTree.GetRoot() is CompilationUnitSyntax { Members: [GlobalStatementSyntax globalStatement, ..] })
        {
            var expression = globalStatement switch
            {
                { Statement: ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax { Right: var e } } } => e,
                { Statement: LocalDeclarationStatementSyntax e } => e.Declaration.Variables[0].Initializer!.Value,
                { Statement: ExpressionStatementSyntax { Expression: var e } } => e,

                _ => throw new InvalidOperationException("Could not find expression to assert on")
            };

            var actual = Translate(expression, compilation);

            Assert.Equal(expected, actual, ExpressionEqualityComparer.Instance);
        }
        else
        {
            Assert.Fail("Could not find expression to assert on");
        }
    }

    private Compilation Compile(string code)
    {
        var syntaxTree = CSharpSyntaxTree.ParseText(code);

        var compilation = CSharpCompilation.Create(
            "TestCompilation",
            syntaxTrees: [syntaxTree],
            references: MetadataReferences);

        var diagnostics = compilation.GetDiagnostics()
            .Where(d => d.Severity is DiagnosticSeverity.Error)
            .ToArray();

        if (diagnostics.Any())
        {
            var stringBuilder = new StringBuilder()
                .AppendLine("Compilation errors:");

            foreach (var diagnostic in diagnostics)
            {
                stringBuilder.AppendLine(diagnostic.ToString());
            }

            Assert.Fail(stringBuilder.ToString());
        }

        return compilation;
    }

    private Expression Translate(SyntaxNode node, Compilation compilation)
    {
        var blogContext = new BlogContext();
        var translator = new CSharpToLinqTranslator();
        translator.Load(compilation, blogContext);
        return translator.Translate(node, compilation.GetSemanticModel(node.SyntaxTree));
    }

    private static readonly MetadataReference[] MetadataReferences;

    static CSharpToLinqTranslatorTest()
    {
        var metadataReferences = new List<MetadataReference>
        {
            MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Enumerable).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Queryable).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(IQueryable).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(DbContext).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(BlogContext).Assembly.Location)
        };

        var netAssemblyPath = Path.GetDirectoryName(typeof(object).Assembly.Location)!;

        metadataReferences.Add(MetadataReference.CreateFromFile(Path.Combine(netAssemblyPath, "mscorlib.dll")));
        metadataReferences.Add(MetadataReference.CreateFromFile(Path.Combine(netAssemblyPath, "System.dll")));
        metadataReferences.Add(MetadataReference.CreateFromFile(Path.Combine(netAssemblyPath, "System.Core.dll")));
        metadataReferences.Add(MetadataReference.CreateFromFile(Path.Combine(netAssemblyPath, "System.Runtime.dll")));

        MetadataReferences = metadataReferences.ToArray();
    }

    [Flags]
    public enum SomeEnum
    {
        One = 1,
        Two = 2
    }

    private class BlogContext : DbContext;

    public sealed record NullableMetric(double? Value);

    public class ConvertibleName(string value)
    {
        private readonly string _value = value;

        public static implicit operator string(ConvertibleName name)
            => name._value;
    }

    public class ConvertibleWithIntAndLong(int value)
    {
        public int Value { get; } = value;

        public static implicit operator int(ConvertibleWithIntAndLong value)
            => value.Value;

        public static explicit operator long(ConvertibleWithIntAndLong value)
            => value.Value + 100;
    }

    public readonly struct ConvertibleInt(int value)
    {
        public int Value { get; } = value;

        public static implicit operator int(ConvertibleInt value)
            => value.Value;
    }

    public class NullableConversionPair(long longValue, ConvertibleInt value)
    {
        public long? LongValue { get; } = longValue;
        public ConvertibleInt? Value { get; } = value;
    }

    public class Blog
    {
        public Blog()
        {
        }

        public Blog(int id)
            => Id = id;

        public int Id { get; set; }
        public string? Name { get; set; }
    }

    public class CollectionWithAddOverloads : IEnumerable<object>
    {
        private readonly List<object> _items = [];

        public void Add(int item)
            => _items.Add(item);

        public void Add(string item)
            => _items.Add(item);

        public void Add(string key, int value)
            => _items.Add((key, value));

        public IEnumerator<object> GetEnumerator()
            => _items.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator()
            => GetEnumerator();
    }

    public class CollectionWithGenericAdds<TKey> : IEnumerable<object>
    {
        private readonly List<object> _items = [];

        // Same arity and parameter count, but each one's constraint rules out the other one's type argument
        public void Add<T>(T item)
            where T : struct
            => _items.Add(item);

        public void Add<T>(T[] items)
            where T : class
            => _items.Add(items);

        public void Add<T>(TKey key, T value)
            => _items.Add((key, value));

        public IEnumerator<object> GetEnumerator()
            => _items.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator()
            => GetEnumerator();
    }

    public class DerivedCollectionWithGenericAdds : CollectionWithGenericAdds<string>
    {
        public new void Add<T>(T item)
            where T : struct
            => base.Add(item);

        public void Add(bool item)
            => base.Add(item);
    }

    public class CollectionWithParamsAndOptionalAdd : IEnumerable<object>
    {
        private readonly List<object> _items = [];

        public void Add(int item, int other = 5)
            => _items.Add((item, other));

        public void Add(string key, params int[] values)
            => _items.Add((key, values));

        public IEnumerator<object> GetEnumerator()
            => _items.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator()
            => GetEnumerator();
    }

    public class CollectionWithObjectParamsAdd : IEnumerable<object>
    {
        private readonly List<object> _items = [];

        public void Add(string key, params object[] values)
            => _items.Add((key, values));

        public IEnumerator<object> GetEnumerator()
            => _items.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator()
            => GetEnumerator();
    }

    public class SomeGenericType<T1>
    {
        public static int SomeFunction(T1 t1)
            => 0;

        public static int SomeGenericFunction<T2>(T1 t1, T2 t2)
            => 0;

        public static int SomeGenericArrayFunction<T2>(T1 t1, T2[] t2s)
            => 0;
    }

    public static int ReturnInt()
        => 1;

    public static string ReturnString()
        => "a";

    public static int MethodWithConvertedParameters(object boxed, long widened, params object[] values)
        => 0;

    public static int ParamsAndOptionalMethod(int a, int b = 3, params int[] c)
        => throw new NotSupportedException();

    public static int FormattableStringMethod(FormattableString formattableString)
        => throw new NotSupportedException();
}
