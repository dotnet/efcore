// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore.TestModels.ComplexTypeModel;

namespace Microsoft.EntityFrameworkCore.Query;

public class ComplexTypeQuerySqlServerTest : ComplexTypeQueryRelationalTestBase<
    ComplexTypeQuerySqlServerTest.ComplexTypeQuerySqlServerFixture>
{
    public ComplexTypeQuerySqlServerTest(ComplexTypeQuerySqlServerFixture fixture, ITestOutputHelper testOutputHelper)
        : base(fixture)
    {
        Fixture.TestSqlLoggerFactory.Clear();
        Fixture.TestSqlLoggerFactory.SetTestOutputHelper(testOutputHelper);
    }

    //     public override async Task Filter_on_property_inside_complex_type(bool async)
    //     {
    //         await base.Filter_on_property_inside_complex_type(async);

    //         AssertSql(
    //             """
    // SELECT [c].[Id], [c].[Name], [c].[BillingAddress_AddressLine1], [c].[BillingAddress_AddressLine2], [c].[BillingAddress_Tags], [c].[BillingAddress_ZipCode], [c].[BillingAddress_Country_Code], [c].[BillingAddress_Country_FullName], [c].[ShippingAddress_AddressLine1], [c].[ShippingAddress_AddressLine2], [c].[ShippingAddress_Tags], [c].[ShippingAddress_ZipCode], [c].[ShippingAddress_Country_Code], [c].[ShippingAddress_Country_FullName]
    // FROM [Customer] AS [c]
    // WHERE [c].[ShippingAddress_ZipCode] = 7728
    // """);
    //     }

    //     public override async Task Filter_on_property_inside_nested_complex_type(bool async)
    //     {
    //         await base.Filter_on_property_inside_nested_complex_type(async);

    //         AssertSql(
    //             """
    // SELECT [c].[Id], [c].[Name], [c].[BillingAddress_AddressLine1], [c].[BillingAddress_AddressLine2], [c].[BillingAddress_Tags], [c].[BillingAddress_ZipCode], [c].[BillingAddress_Country_Code], [c].[BillingAddress_Country_FullName], [c].[ShippingAddress_AddressLine1], [c].[ShippingAddress_AddressLine2], [c].[ShippingAddress_Tags], [c].[ShippingAddress_ZipCode], [c].[ShippingAddress_Country_Code], [c].[ShippingAddress_Country_FullName]
    // FROM [Customer] AS [c]
    // WHERE [c].[ShippingAddress_Country_Code] = N'DE'
    // """);
    //     }

    public override async Task Filter_on_property_inside_complex_type_after_subquery(bool async)
    {
        await base.Filter_on_property_inside_complex_type_after_subquery(async);

        AssertSql(
            """
@p='1'

SELECT DISTINCT [c0].[Id], [c0].[Name], [c0].[BillingAddress_AddressLine1], [c0].[BillingAddress_AddressLine2], [c0].[BillingAddress_Tags], [c0].[BillingAddress_ZipCode], [c0].[BillingAddress_Country_Code], [c0].[BillingAddress_Country_FullName], [c0].[OptionalAddress_AddressLine1], [c0].[OptionalAddress_AddressLine2], [c0].[OptionalAddress_Tags], [c0].[OptionalAddress_ZipCode], [c0].[OptionalAddress_Country_Code], [c0].[OptionalAddress_Country_FullName], [c0].[ShippingAddress_AddressLine1], [c0].[ShippingAddress_AddressLine2], [c0].[ShippingAddress_Tags], [c0].[ShippingAddress_ZipCode], [c0].[ShippingAddress_Country_Code], [c0].[ShippingAddress_Country_FullName]
FROM (
    SELECT [c].[Id], [c].[Name], [c].[BillingAddress_AddressLine1], [c].[BillingAddress_AddressLine2], [c].[BillingAddress_Tags], [c].[BillingAddress_ZipCode], [c].[BillingAddress_Country_Code], [c].[BillingAddress_Country_FullName], [c].[OptionalAddress_AddressLine1], [c].[OptionalAddress_AddressLine2], [c].[OptionalAddress_Tags], [c].[OptionalAddress_ZipCode], [c].[OptionalAddress_Country_Code], [c].[OptionalAddress_Country_FullName], [c].[ShippingAddress_AddressLine1], [c].[ShippingAddress_AddressLine2], [c].[ShippingAddress_Tags], [c].[ShippingAddress_ZipCode], [c].[ShippingAddress_Country_Code], [c].[ShippingAddress_Country_FullName]
    FROM [Customer] AS [c]
    ORDER BY [c].[Id]
    OFFSET @p ROWS
) AS [c0]
WHERE [c0].[ShippingAddress_ZipCode] = 7728
""");
    }

    public override async Task Filter_on_property_inside_nested_complex_type_after_subquery(bool async)
    {
        await base.Filter_on_property_inside_nested_complex_type_after_subquery(async);

        AssertSql(
            """
@p='1'

SELECT DISTINCT [c0].[Id], [c0].[Name], [c0].[BillingAddress_AddressLine1], [c0].[BillingAddress_AddressLine2], [c0].[BillingAddress_Tags], [c0].[BillingAddress_ZipCode], [c0].[BillingAddress_Country_Code], [c0].[BillingAddress_Country_FullName], [c0].[OptionalAddress_AddressLine1], [c0].[OptionalAddress_AddressLine2], [c0].[OptionalAddress_Tags], [c0].[OptionalAddress_ZipCode], [c0].[OptionalAddress_Country_Code], [c0].[OptionalAddress_Country_FullName], [c0].[ShippingAddress_AddressLine1], [c0].[ShippingAddress_AddressLine2], [c0].[ShippingAddress_Tags], [c0].[ShippingAddress_ZipCode], [c0].[ShippingAddress_Country_Code], [c0].[ShippingAddress_Country_FullName]
FROM (
    SELECT [c].[Id], [c].[Name], [c].[BillingAddress_AddressLine1], [c].[BillingAddress_AddressLine2], [c].[BillingAddress_Tags], [c].[BillingAddress_ZipCode], [c].[BillingAddress_Country_Code], [c].[BillingAddress_Country_FullName], [c].[OptionalAddress_AddressLine1], [c].[OptionalAddress_AddressLine2], [c].[OptionalAddress_Tags], [c].[OptionalAddress_ZipCode], [c].[OptionalAddress_Country_Code], [c].[OptionalAddress_Country_FullName], [c].[ShippingAddress_AddressLine1], [c].[ShippingAddress_AddressLine2], [c].[ShippingAddress_Tags], [c].[ShippingAddress_ZipCode], [c].[ShippingAddress_Country_Code], [c].[ShippingAddress_Country_FullName]
    FROM [Customer] AS [c]
    ORDER BY [c].[Id]
    OFFSET @p ROWS
) AS [c0]
WHERE [c0].[ShippingAddress_Country_Code] = N'DE'
""");
    }

    public override async Task Filter_on_required_property_inside_required_complex_type_on_optional_navigation(bool async)
    {
        await base.Filter_on_required_property_inside_required_complex_type_on_optional_navigation(async);

        AssertSql(
            """
SELECT [c].[Id], [c].[OptionalCustomerId], [c].[RequiredCustomerId], [c0].[Id], [c0].[Name], [c0].[BillingAddress_AddressLine1], [c0].[BillingAddress_AddressLine2], [c0].[BillingAddress_Tags], [c0].[BillingAddress_ZipCode], [c0].[BillingAddress_Country_Code], [c0].[BillingAddress_Country_FullName], [c0].[OptionalAddress_AddressLine1], [c0].[OptionalAddress_AddressLine2], [c0].[OptionalAddress_Tags], [c0].[OptionalAddress_ZipCode], [c0].[OptionalAddress_Country_Code], [c0].[OptionalAddress_Country_FullName], [c0].[ShippingAddress_AddressLine1], [c0].[ShippingAddress_AddressLine2], [c0].[ShippingAddress_Tags], [c0].[ShippingAddress_ZipCode], [c0].[ShippingAddress_Country_Code], [c0].[ShippingAddress_Country_FullName], [c1].[Id], [c1].[Name], [c1].[BillingAddress_AddressLine1], [c1].[BillingAddress_AddressLine2], [c1].[BillingAddress_Tags], [c1].[BillingAddress_ZipCode], [c1].[BillingAddress_Country_Code], [c1].[BillingAddress_Country_FullName], [c1].[OptionalAddress_AddressLine1], [c1].[OptionalAddress_AddressLine2], [c1].[OptionalAddress_Tags], [c1].[OptionalAddress_ZipCode], [c1].[OptionalAddress_Country_Code], [c1].[OptionalAddress_Country_FullName], [c1].[ShippingAddress_AddressLine1], [c1].[ShippingAddress_AddressLine2], [c1].[ShippingAddress_Tags], [c1].[ShippingAddress_ZipCode], [c1].[ShippingAddress_Country_Code], [c1].[ShippingAddress_Country_FullName]
FROM [CustomerGroup] AS [c]
LEFT JOIN [Customer] AS [c0] ON [c].[OptionalCustomerId] = [c0].[Id]
INNER JOIN [Customer] AS [c1] ON [c].[RequiredCustomerId] = [c1].[Id]
WHERE [c0].[ShippingAddress_ZipCode] <> 7728 OR [c0].[ShippingAddress_ZipCode] IS NULL
""");
    }

    public override async Task Filter_on_required_property_inside_required_complex_type_on_required_navigation(bool async)
    {
        await base.Filter_on_required_property_inside_required_complex_type_on_required_navigation(async);

        AssertSql(
            """
SELECT [c].[Id], [c].[OptionalCustomerId], [c].[RequiredCustomerId], [c1].[Id], [c1].[Name], [c1].[BillingAddress_AddressLine1], [c1].[BillingAddress_AddressLine2], [c1].[BillingAddress_Tags], [c1].[BillingAddress_ZipCode], [c1].[BillingAddress_Country_Code], [c1].[BillingAddress_Country_FullName], [c1].[OptionalAddress_AddressLine1], [c1].[OptionalAddress_AddressLine2], [c1].[OptionalAddress_Tags], [c1].[OptionalAddress_ZipCode], [c1].[OptionalAddress_Country_Code], [c1].[OptionalAddress_Country_FullName], [c1].[ShippingAddress_AddressLine1], [c1].[ShippingAddress_AddressLine2], [c1].[ShippingAddress_Tags], [c1].[ShippingAddress_ZipCode], [c1].[ShippingAddress_Country_Code], [c1].[ShippingAddress_Country_FullName], [c0].[Id], [c0].[Name], [c0].[BillingAddress_AddressLine1], [c0].[BillingAddress_AddressLine2], [c0].[BillingAddress_Tags], [c0].[BillingAddress_ZipCode], [c0].[BillingAddress_Country_Code], [c0].[BillingAddress_Country_FullName], [c0].[OptionalAddress_AddressLine1], [c0].[OptionalAddress_AddressLine2], [c0].[OptionalAddress_Tags], [c0].[OptionalAddress_ZipCode], [c0].[OptionalAddress_Country_Code], [c0].[OptionalAddress_Country_FullName], [c0].[ShippingAddress_AddressLine1], [c0].[ShippingAddress_AddressLine2], [c0].[ShippingAddress_Tags], [c0].[ShippingAddress_ZipCode], [c0].[ShippingAddress_Country_Code], [c0].[ShippingAddress_Country_FullName]
FROM [CustomerGroup] AS [c]
INNER JOIN [Customer] AS [c0] ON [c].[RequiredCustomerId] = [c0].[Id]
LEFT JOIN [Customer] AS [c1] ON [c].[OptionalCustomerId] = [c1].[Id]
WHERE [c0].[ShippingAddress_ZipCode] <> 7728
""");
    }

    public override async Task Project_complex_type_via_optional_navigation(bool async)
    {
        await base.Project_complex_type_via_optional_navigation(async);

        AssertSql(
            """
SELECT [c0].[ShippingAddress_AddressLine1], [c0].[ShippingAddress_AddressLine2], [c0].[ShippingAddress_Tags], [c0].[ShippingAddress_ZipCode], [c0].[ShippingAddress_Country_Code], [c0].[ShippingAddress_Country_FullName]
FROM [CustomerGroup] AS [c]
LEFT JOIN [Customer] AS [c0] ON [c].[OptionalCustomerId] = [c0].[Id]
""");
    }

    public override async Task Project_complex_type_via_required_navigation(bool async)
    {
        await base.Project_complex_type_via_required_navigation(async);

        AssertSql(
            """
SELECT [c0].[ShippingAddress_AddressLine1], [c0].[ShippingAddress_AddressLine2], [c0].[ShippingAddress_Tags], [c0].[ShippingAddress_ZipCode], [c0].[ShippingAddress_Country_Code], [c0].[ShippingAddress_Country_FullName]
FROM [CustomerGroup] AS [c]
INNER JOIN [Customer] AS [c0] ON [c].[RequiredCustomerId] = [c0].[Id]
""");
    }

    public override async Task Load_complex_type_after_subquery_on_entity_type(bool async)
    {
        await base.Load_complex_type_after_subquery_on_entity_type(async);

        AssertSql(
            """
@p='1'

SELECT DISTINCT [c0].[Id], [c0].[Name], [c0].[BillingAddress_AddressLine1], [c0].[BillingAddress_AddressLine2], [c0].[BillingAddress_Tags], [c0].[BillingAddress_ZipCode], [c0].[BillingAddress_Country_Code], [c0].[BillingAddress_Country_FullName], [c0].[OptionalAddress_AddressLine1], [c0].[OptionalAddress_AddressLine2], [c0].[OptionalAddress_Tags], [c0].[OptionalAddress_ZipCode], [c0].[OptionalAddress_Country_Code], [c0].[OptionalAddress_Country_FullName], [c0].[ShippingAddress_AddressLine1], [c0].[ShippingAddress_AddressLine2], [c0].[ShippingAddress_Tags], [c0].[ShippingAddress_ZipCode], [c0].[ShippingAddress_Country_Code], [c0].[ShippingAddress_Country_FullName]
FROM (
    SELECT [c].[Id], [c].[Name], [c].[BillingAddress_AddressLine1], [c].[BillingAddress_AddressLine2], [c].[BillingAddress_Tags], [c].[BillingAddress_ZipCode], [c].[BillingAddress_Country_Code], [c].[BillingAddress_Country_FullName], [c].[OptionalAddress_AddressLine1], [c].[OptionalAddress_AddressLine2], [c].[OptionalAddress_Tags], [c].[OptionalAddress_ZipCode], [c].[OptionalAddress_Country_Code], [c].[OptionalAddress_Country_FullName], [c].[ShippingAddress_AddressLine1], [c].[ShippingAddress_AddressLine2], [c].[ShippingAddress_Tags], [c].[ShippingAddress_ZipCode], [c].[ShippingAddress_Country_Code], [c].[ShippingAddress_Country_FullName]
    FROM [Customer] AS [c]
    ORDER BY [c].[Id]
    OFFSET @p ROWS
) AS [c0]
""");
    }

    public override async Task Select_complex_type(bool async)
    {
        await base.Select_complex_type(async);

        AssertSql(
            """
SELECT [c].[ShippingAddress_AddressLine1], [c].[ShippingAddress_AddressLine2], [c].[ShippingAddress_Tags], [c].[ShippingAddress_ZipCode], [c].[ShippingAddress_Country_Code], [c].[ShippingAddress_Country_FullName]
FROM [Customer] AS [c]
""");
    }

    public override async Task Select_nested_complex_type(bool async)
    {
        await base.Select_nested_complex_type(async);

        AssertSql(
            """
SELECT [c].[ShippingAddress_Country_Code], [c].[ShippingAddress_Country_FullName]
FROM [Customer] AS [c]
""");
    }

    public override async Task Select_single_property_on_nested_complex_type(bool async)
    {
        await base.Select_single_property_on_nested_complex_type(async);

        AssertSql(
            """
SELECT [c].[ShippingAddress_Country_FullName]
FROM [Customer] AS [c]
""");
    }

    public override async Task Select_complex_type_Where(bool async)
    {
        await base.Select_complex_type_Where(async);

        AssertSql(
            """
SELECT [c].[ShippingAddress_AddressLine1], [c].[ShippingAddress_AddressLine2], [c].[ShippingAddress_Tags], [c].[ShippingAddress_ZipCode], [c].[ShippingAddress_Country_Code], [c].[ShippingAddress_Country_FullName]
FROM [Customer] AS [c]
WHERE [c].[ShippingAddress_ZipCode] = 7728
""");
    }

    public override async Task Select_complex_type_Distinct(bool async)
    {
        await base.Select_complex_type_Distinct(async);

        AssertSql(
            """
SELECT DISTINCT [c].[ShippingAddress_AddressLine1], [c].[ShippingAddress_AddressLine2], [c].[ShippingAddress_Tags], [c].[ShippingAddress_ZipCode], [c].[ShippingAddress_Country_Code], [c].[ShippingAddress_Country_FullName]
FROM [Customer] AS [c]
""");
    }

    public override async Task Include_complex_property(bool async)
    {
        await base.Include_complex_property(async);

        AssertSql();
    }

    public override async Task Complex_type_equals_complex_type(bool async)
    {
        await base.Complex_type_equals_complex_type(async);

        AssertSql(
            """
SELECT [c].[Id], [c].[Name], [c].[BillingAddress_AddressLine1], [c].[BillingAddress_AddressLine2], [c].[BillingAddress_Tags], [c].[BillingAddress_ZipCode], [c].[BillingAddress_Country_Code], [c].[BillingAddress_Country_FullName], [c].[OptionalAddress_AddressLine1], [c].[OptionalAddress_AddressLine2], [c].[OptionalAddress_Tags], [c].[OptionalAddress_ZipCode], [c].[OptionalAddress_Country_Code], [c].[OptionalAddress_Country_FullName], [c].[ShippingAddress_AddressLine1], [c].[ShippingAddress_AddressLine2], [c].[ShippingAddress_Tags], [c].[ShippingAddress_ZipCode], [c].[ShippingAddress_Country_Code], [c].[ShippingAddress_Country_FullName]
FROM [Customer] AS [c]
WHERE [c].[ShippingAddress_AddressLine1] = [c].[BillingAddress_AddressLine1] AND ([c].[ShippingAddress_AddressLine2] = [c].[BillingAddress_AddressLine2] OR ([c].[ShippingAddress_AddressLine2] IS NULL AND [c].[BillingAddress_AddressLine2] IS NULL)) AND [c].[ShippingAddress_Tags] = [c].[BillingAddress_Tags] AND [c].[ShippingAddress_ZipCode] = [c].[BillingAddress_ZipCode] AND [c].[ShippingAddress_Country_Code] = [c].[BillingAddress_Country_Code] AND [c].[ShippingAddress_Country_FullName] = [c].[BillingAddress_Country_FullName]
""");
    }

    public override async Task Complex_type_equals_constant(bool async)
    {
        await base.Complex_type_equals_constant(async);

        AssertSql(
            """
SELECT [c].[Id], [c].[Name], [c].[BillingAddress_AddressLine1], [c].[BillingAddress_AddressLine2], [c].[BillingAddress_Tags], [c].[BillingAddress_ZipCode], [c].[BillingAddress_Country_Code], [c].[BillingAddress_Country_FullName], [c].[OptionalAddress_AddressLine1], [c].[OptionalAddress_AddressLine2], [c].[OptionalAddress_Tags], [c].[OptionalAddress_ZipCode], [c].[OptionalAddress_Country_Code], [c].[OptionalAddress_Country_FullName], [c].[ShippingAddress_AddressLine1], [c].[ShippingAddress_AddressLine2], [c].[ShippingAddress_Tags], [c].[ShippingAddress_ZipCode], [c].[ShippingAddress_Country_Code], [c].[ShippingAddress_Country_FullName]
FROM [Customer] AS [c]
WHERE [c].[ShippingAddress_AddressLine1] = N'804 S. Lakeshore Road' AND [c].[ShippingAddress_AddressLine2] IS NULL AND [c].[ShippingAddress_Tags] = N'["foo","bar"]' AND [c].[ShippingAddress_ZipCode] = 38654 AND [c].[ShippingAddress_Country_Code] = N'US' AND [c].[ShippingAddress_Country_FullName] = N'United States'
""");
    }

    public override async Task Complex_type_equals_parameter(bool async)
    {
        await base.Complex_type_equals_parameter(async);

        AssertSql(
            """
@entity_equality_address_AddressLine1='804 S. Lakeshore Road' (Size = 4000)
@entity_equality_address_Tags='["foo","bar"]' (Size = 4000)
@entity_equality_address_ZipCode='38654' (Nullable = true)
@entity_equality_address_Country_Code='US' (Size = 4000)
@entity_equality_address_Country_FullName='United States' (Size = 4000)

SELECT [c].[Id], [c].[Name], [c].[BillingAddress_AddressLine1], [c].[BillingAddress_AddressLine2], [c].[BillingAddress_Tags], [c].[BillingAddress_ZipCode], [c].[BillingAddress_Country_Code], [c].[BillingAddress_Country_FullName], [c].[OptionalAddress_AddressLine1], [c].[OptionalAddress_AddressLine2], [c].[OptionalAddress_Tags], [c].[OptionalAddress_ZipCode], [c].[OptionalAddress_Country_Code], [c].[OptionalAddress_Country_FullName], [c].[ShippingAddress_AddressLine1], [c].[ShippingAddress_AddressLine2], [c].[ShippingAddress_Tags], [c].[ShippingAddress_ZipCode], [c].[ShippingAddress_Country_Code], [c].[ShippingAddress_Country_FullName]
FROM [Customer] AS [c]
WHERE [c].[ShippingAddress_AddressLine1] = @entity_equality_address_AddressLine1 AND [c].[ShippingAddress_AddressLine2] IS NULL AND [c].[ShippingAddress_Tags] = @entity_equality_address_Tags AND [c].[ShippingAddress_ZipCode] = @entity_equality_address_ZipCode AND [c].[ShippingAddress_Country_Code] = @entity_equality_address_Country_Code AND [c].[ShippingAddress_Country_FullName] = @entity_equality_address_Country_FullName
""");
    }

    public override async Task Subquery_over_complex_type(bool async)
    {
        await base.Subquery_over_complex_type(async);

        AssertSql();
    }

    public override async Task Contains_over_complex_type(bool async)
    {
        await base.Contains_over_complex_type(async);

        AssertSql(
            """
@entity_equality_address_AddressLine1='804 S. Lakeshore Road' (Size = 4000)
@entity_equality_address_Tags='["foo","bar"]' (Size = 4000)
@entity_equality_address_ZipCode='38654' (Nullable = true)
@entity_equality_address_Country_Code='US' (Size = 4000)
@entity_equality_address_Country_FullName='United States' (Size = 4000)

SELECT [c].[Id], [c].[Name], [c].[BillingAddress_AddressLine1], [c].[BillingAddress_AddressLine2], [c].[BillingAddress_Tags], [c].[BillingAddress_ZipCode], [c].[BillingAddress_Country_Code], [c].[BillingAddress_Country_FullName], [c].[OptionalAddress_AddressLine1], [c].[OptionalAddress_AddressLine2], [c].[OptionalAddress_Tags], [c].[OptionalAddress_ZipCode], [c].[OptionalAddress_Country_Code], [c].[OptionalAddress_Country_FullName], [c].[ShippingAddress_AddressLine1], [c].[ShippingAddress_AddressLine2], [c].[ShippingAddress_Tags], [c].[ShippingAddress_ZipCode], [c].[ShippingAddress_Country_Code], [c].[ShippingAddress_Country_FullName]
FROM [Customer] AS [c]
WHERE EXISTS (
    SELECT 1
    FROM [Customer] AS [c0]
    WHERE [c0].[ShippingAddress_AddressLine1] = @entity_equality_address_AddressLine1 AND [c0].[ShippingAddress_AddressLine2] IS NULL AND [c0].[ShippingAddress_Tags] = @entity_equality_address_Tags AND [c0].[ShippingAddress_ZipCode] = @entity_equality_address_ZipCode AND [c0].[ShippingAddress_Country_Code] = @entity_equality_address_Country_Code AND [c0].[ShippingAddress_Country_FullName] = @entity_equality_address_Country_FullName)
""");
    }

    public override async Task Concat_complex_type(bool async)
    {
        await base.Concat_complex_type(async);

        AssertSql(
            """
SELECT [c].[ShippingAddress_AddressLine1], [c].[ShippingAddress_AddressLine2], [c].[ShippingAddress_Tags], [c].[ShippingAddress_ZipCode], [c].[ShippingAddress_Country_Code], [c].[ShippingAddress_Country_FullName]
FROM [Customer] AS [c]
WHERE [c].[Id] = 1
UNION ALL
SELECT [c0].[ShippingAddress_AddressLine1], [c0].[ShippingAddress_AddressLine2], [c0].[ShippingAddress_Tags], [c0].[ShippingAddress_ZipCode], [c0].[ShippingAddress_Country_Code], [c0].[ShippingAddress_Country_FullName]
FROM [Customer] AS [c0]
WHERE [c0].[Id] = 2
""");
    }

    public override async Task Concat_entity_type_containing_complex_property(bool async)
    {
        await base.Concat_entity_type_containing_complex_property(async);

        AssertSql(
            """
SELECT [c].[Id], [c].[Name], [c].[BillingAddress_AddressLine1], [c].[BillingAddress_AddressLine2], [c].[BillingAddress_Tags], [c].[BillingAddress_ZipCode], [c].[BillingAddress_Country_Code], [c].[BillingAddress_Country_FullName], [c].[OptionalAddress_AddressLine1], [c].[OptionalAddress_AddressLine2], [c].[OptionalAddress_Tags], [c].[OptionalAddress_ZipCode], [c].[OptionalAddress_Country_Code], [c].[OptionalAddress_Country_FullName], [c].[ShippingAddress_AddressLine1], [c].[ShippingAddress_AddressLine2], [c].[ShippingAddress_Tags], [c].[ShippingAddress_ZipCode], [c].[ShippingAddress_Country_Code], [c].[ShippingAddress_Country_FullName]
FROM [Customer] AS [c]
WHERE [c].[Id] = 1
UNION ALL
SELECT [c0].[Id], [c0].[Name], [c0].[BillingAddress_AddressLine1], [c0].[BillingAddress_AddressLine2], [c0].[BillingAddress_Tags], [c0].[BillingAddress_ZipCode], [c0].[BillingAddress_Country_Code], [c0].[BillingAddress_Country_FullName], [c0].[OptionalAddress_AddressLine1], [c0].[OptionalAddress_AddressLine2], [c0].[OptionalAddress_Tags], [c0].[OptionalAddress_ZipCode], [c0].[OptionalAddress_Country_Code], [c0].[OptionalAddress_Country_FullName], [c0].[ShippingAddress_AddressLine1], [c0].[ShippingAddress_AddressLine2], [c0].[ShippingAddress_Tags], [c0].[ShippingAddress_ZipCode], [c0].[ShippingAddress_Country_Code], [c0].[ShippingAddress_Country_FullName]
FROM [Customer] AS [c0]
WHERE [c0].[Id] = 2
""");
    }

    public override async Task Union_entity_type_containing_complex_property(bool async)
    {
        await base.Union_entity_type_containing_complex_property(async);

        AssertSql(
            """
SELECT [c].[Id], [c].[Name], [c].[BillingAddress_AddressLine1], [c].[BillingAddress_AddressLine2], [c].[BillingAddress_Tags], [c].[BillingAddress_ZipCode], [c].[BillingAddress_Country_Code], [c].[BillingAddress_Country_FullName], [c].[OptionalAddress_AddressLine1], [c].[OptionalAddress_AddressLine2], [c].[OptionalAddress_Tags], [c].[OptionalAddress_ZipCode], [c].[OptionalAddress_Country_Code], [c].[OptionalAddress_Country_FullName], [c].[ShippingAddress_AddressLine1], [c].[ShippingAddress_AddressLine2], [c].[ShippingAddress_Tags], [c].[ShippingAddress_ZipCode], [c].[ShippingAddress_Country_Code], [c].[ShippingAddress_Country_FullName]
FROM [Customer] AS [c]
WHERE [c].[Id] = 1
UNION
SELECT [c0].[Id], [c0].[Name], [c0].[BillingAddress_AddressLine1], [c0].[BillingAddress_AddressLine2], [c0].[BillingAddress_Tags], [c0].[BillingAddress_ZipCode], [c0].[BillingAddress_Country_Code], [c0].[BillingAddress_Country_FullName], [c0].[OptionalAddress_AddressLine1], [c0].[OptionalAddress_AddressLine2], [c0].[OptionalAddress_Tags], [c0].[OptionalAddress_ZipCode], [c0].[OptionalAddress_Country_Code], [c0].[OptionalAddress_Country_FullName], [c0].[ShippingAddress_AddressLine1], [c0].[ShippingAddress_AddressLine2], [c0].[ShippingAddress_Tags], [c0].[ShippingAddress_ZipCode], [c0].[ShippingAddress_Country_Code], [c0].[ShippingAddress_Country_FullName]
FROM [Customer] AS [c0]
WHERE [c0].[Id] = 2
""");
    }

    public override async Task Union_complex_type(bool async)
    {
        await base.Union_complex_type(async);

        AssertSql(
            """
SELECT [c].[ShippingAddress_AddressLine1], [c].[ShippingAddress_AddressLine2], [c].[ShippingAddress_Tags], [c].[ShippingAddress_ZipCode], [c].[ShippingAddress_Country_Code], [c].[ShippingAddress_Country_FullName]
FROM [Customer] AS [c]
WHERE [c].[Id] = 1
UNION
SELECT [c0].[ShippingAddress_AddressLine1], [c0].[ShippingAddress_AddressLine2], [c0].[ShippingAddress_Tags], [c0].[ShippingAddress_ZipCode], [c0].[ShippingAddress_Country_Code], [c0].[ShippingAddress_Country_FullName]
FROM [Customer] AS [c0]
WHERE [c0].[Id] = 2
""");
    }

    public override async Task Concat_property_in_complex_type(bool async)
    {
        await base.Concat_property_in_complex_type(async);

        AssertSql(
            """
SELECT [c].[ShippingAddress_AddressLine1]
FROM [Customer] AS [c]
UNION ALL
SELECT [c0].[BillingAddress_AddressLine1] AS [ShippingAddress_AddressLine1]
FROM [Customer] AS [c0]
""");
    }

    public override async Task Union_property_in_complex_type(bool async)
    {
        await base.Union_property_in_complex_type(async);

        AssertSql(
            """
SELECT [c].[ShippingAddress_AddressLine1]
FROM [Customer] AS [c]
UNION
SELECT [c0].[BillingAddress_AddressLine1] AS [ShippingAddress_AddressLine1]
FROM [Customer] AS [c0]
""");
    }

    public override async Task Concat_two_different_complex_type(bool async)
    {
        await base.Concat_two_different_complex_type(async);

        AssertSql();
    }

    public override async Task Union_complex_type_with_different_identifiers_in_collection_projection(bool async)
    {
        await base.Union_complex_type_with_different_identifiers_in_collection_projection(async);

        AssertSql(
            """
SELECT [c].[Id], [u].[ShippingAddress_AddressLine1], [u].[ShippingAddress_AddressLine2], [u].[ShippingAddress_Tags], [u].[ShippingAddress_ZipCode], [u].[ShippingAddress_Country_Code], [u].[ShippingAddress_Country_FullName]
FROM [CustomerGroup] AS [c]
OUTER APPLY (
    SELECT [c0].[ShippingAddress_AddressLine1], [c0].[ShippingAddress_AddressLine2], [c0].[ShippingAddress_Tags], [c0].[ShippingAddress_ZipCode], [c0].[ShippingAddress_Country_Code], [c0].[ShippingAddress_Country_FullName]
    FROM [Customer] AS [c0]
    UNION
    SELECT [c1].[ShippingAddress_AddressLine1], [c1].[ShippingAddress_AddressLine2], [c1].[ShippingAddress_Tags], [c1].[ShippingAddress_ZipCode], [c1].[ShippingAddress_Country_Code], [c1].[ShippingAddress_Country_FullName]
    FROM [Customer] AS [c1]
    WHERE [c1].[Id] > 1
) AS [u]
ORDER BY [c].[Id], [u].[ShippingAddress_AddressLine1], [u].[ShippingAddress_AddressLine2], [u].[ShippingAddress_Tags], [u].[ShippingAddress_ZipCode], [u].[ShippingAddress_Country_Code]
""");
    }

    public override async Task Union_two_different_complex_type(bool async)
    {
        await base.Union_two_different_complex_type(async);

        AssertSql();
    }

    public override async Task Filter_on_property_inside_struct_complex_type(bool async)
    {
        await base.Filter_on_property_inside_struct_complex_type(async);

        AssertSql(
            """
SELECT [v].[Id], [v].[Name], [v].[BillingAddress_AddressLine1], [v].[BillingAddress_AddressLine2], [v].[BillingAddress_ZipCode], [v].[BillingAddress_Country_Code], [v].[BillingAddress_Country_FullName], [v].[ShippingAddress_AddressLine1], [v].[ShippingAddress_AddressLine2], [v].[ShippingAddress_ZipCode], [v].[ShippingAddress_Country_Code], [v].[ShippingAddress_Country_FullName]
FROM [ValuedCustomer] AS [v]
WHERE [v].[ShippingAddress_ZipCode] = 7728
""");
    }

    public override async Task Filter_on_property_inside_nested_struct_complex_type(bool async)
    {
        await base.Filter_on_property_inside_nested_struct_complex_type(async);

        AssertSql(
            """
SELECT [v].[Id], [v].[Name], [v].[BillingAddress_AddressLine1], [v].[BillingAddress_AddressLine2], [v].[BillingAddress_ZipCode], [v].[BillingAddress_Country_Code], [v].[BillingAddress_Country_FullName], [v].[ShippingAddress_AddressLine1], [v].[ShippingAddress_AddressLine2], [v].[ShippingAddress_ZipCode], [v].[ShippingAddress_Country_Code], [v].[ShippingAddress_Country_FullName]
FROM [ValuedCustomer] AS [v]
WHERE [v].[ShippingAddress_Country_Code] = N'DE'
""");
    }

    public override async Task Filter_on_property_inside_struct_complex_type_after_subquery(bool async)
    {
        await base.Filter_on_property_inside_struct_complex_type_after_subquery(async);

        AssertSql(
            """
@p='1'

SELECT DISTINCT [v0].[Id], [v0].[Name], [v0].[BillingAddress_AddressLine1], [v0].[BillingAddress_AddressLine2], [v0].[BillingAddress_ZipCode], [v0].[BillingAddress_Country_Code], [v0].[BillingAddress_Country_FullName], [v0].[ShippingAddress_AddressLine1], [v0].[ShippingAddress_AddressLine2], [v0].[ShippingAddress_ZipCode], [v0].[ShippingAddress_Country_Code], [v0].[ShippingAddress_Country_FullName]
FROM (
    SELECT [v].[Id], [v].[Name], [v].[BillingAddress_AddressLine1], [v].[BillingAddress_AddressLine2], [v].[BillingAddress_ZipCode], [v].[BillingAddress_Country_Code], [v].[BillingAddress_Country_FullName], [v].[ShippingAddress_AddressLine1], [v].[ShippingAddress_AddressLine2], [v].[ShippingAddress_ZipCode], [v].[ShippingAddress_Country_Code], [v].[ShippingAddress_Country_FullName]
    FROM [ValuedCustomer] AS [v]
    ORDER BY [v].[Id]
    OFFSET @p ROWS
) AS [v0]
WHERE [v0].[ShippingAddress_ZipCode] = 7728
""");
    }

    public override async Task Filter_on_property_inside_nested_struct_complex_type_after_subquery(bool async)
    {
        await base.Filter_on_property_inside_nested_struct_complex_type_after_subquery(async);

        AssertSql(
            """
@p='1'

SELECT DISTINCT [v0].[Id], [v0].[Name], [v0].[BillingAddress_AddressLine1], [v0].[BillingAddress_AddressLine2], [v0].[BillingAddress_ZipCode], [v0].[BillingAddress_Country_Code], [v0].[BillingAddress_Country_FullName], [v0].[ShippingAddress_AddressLine1], [v0].[ShippingAddress_AddressLine2], [v0].[ShippingAddress_ZipCode], [v0].[ShippingAddress_Country_Code], [v0].[ShippingAddress_Country_FullName]
FROM (
    SELECT [v].[Id], [v].[Name], [v].[BillingAddress_AddressLine1], [v].[BillingAddress_AddressLine2], [v].[BillingAddress_ZipCode], [v].[BillingAddress_Country_Code], [v].[BillingAddress_Country_FullName], [v].[ShippingAddress_AddressLine1], [v].[ShippingAddress_AddressLine2], [v].[ShippingAddress_ZipCode], [v].[ShippingAddress_Country_Code], [v].[ShippingAddress_Country_FullName]
    FROM [ValuedCustomer] AS [v]
    ORDER BY [v].[Id]
    OFFSET @p ROWS
) AS [v0]
WHERE [v0].[ShippingAddress_Country_Code] = N'DE'
""");
    }

    public override async Task Filter_on_required_property_inside_required_struct_complex_type_on_optional_navigation(bool async)
    {
        await base.Filter_on_required_property_inside_required_struct_complex_type_on_optional_navigation(async);

        AssertSql(
            """
SELECT [v].[Id], [v].[OptionalCustomerId], [v].[RequiredCustomerId], [v0].[Id], [v0].[Name], [v0].[BillingAddress_AddressLine1], [v0].[BillingAddress_AddressLine2], [v0].[BillingAddress_ZipCode], [v0].[BillingAddress_Country_Code], [v0].[BillingAddress_Country_FullName], [v0].[ShippingAddress_AddressLine1], [v0].[ShippingAddress_AddressLine2], [v0].[ShippingAddress_ZipCode], [v0].[ShippingAddress_Country_Code], [v0].[ShippingAddress_Country_FullName], [v1].[Id], [v1].[Name], [v1].[BillingAddress_AddressLine1], [v1].[BillingAddress_AddressLine2], [v1].[BillingAddress_ZipCode], [v1].[BillingAddress_Country_Code], [v1].[BillingAddress_Country_FullName], [v1].[ShippingAddress_AddressLine1], [v1].[ShippingAddress_AddressLine2], [v1].[ShippingAddress_ZipCode], [v1].[ShippingAddress_Country_Code], [v1].[ShippingAddress_Country_FullName]
FROM [ValuedCustomerGroup] AS [v]
LEFT JOIN [ValuedCustomer] AS [v0] ON [v].[OptionalCustomerId] = [v0].[Id]
INNER JOIN [ValuedCustomer] AS [v1] ON [v].[RequiredCustomerId] = [v1].[Id]
WHERE [v0].[ShippingAddress_ZipCode] <> 7728 OR [v0].[ShippingAddress_ZipCode] IS NULL
""");
    }

    public override async Task Filter_on_required_property_inside_required_struct_complex_type_on_required_navigation(bool async)
    {
        await base.Filter_on_required_property_inside_required_struct_complex_type_on_required_navigation(async);

        AssertSql(
            """
SELECT [v].[Id], [v].[OptionalCustomerId], [v].[RequiredCustomerId], [v1].[Id], [v1].[Name], [v1].[BillingAddress_AddressLine1], [v1].[BillingAddress_AddressLine2], [v1].[BillingAddress_ZipCode], [v1].[BillingAddress_Country_Code], [v1].[BillingAddress_Country_FullName], [v1].[ShippingAddress_AddressLine1], [v1].[ShippingAddress_AddressLine2], [v1].[ShippingAddress_ZipCode], [v1].[ShippingAddress_Country_Code], [v1].[ShippingAddress_Country_FullName], [v0].[Id], [v0].[Name], [v0].[BillingAddress_AddressLine1], [v0].[BillingAddress_AddressLine2], [v0].[BillingAddress_ZipCode], [v0].[BillingAddress_Country_Code], [v0].[BillingAddress_Country_FullName], [v0].[ShippingAddress_AddressLine1], [v0].[ShippingAddress_AddressLine2], [v0].[ShippingAddress_ZipCode], [v0].[ShippingAddress_Country_Code], [v0].[ShippingAddress_Country_FullName]
FROM [ValuedCustomerGroup] AS [v]
INNER JOIN [ValuedCustomer] AS [v0] ON [v].[RequiredCustomerId] = [v0].[Id]
LEFT JOIN [ValuedCustomer] AS [v1] ON [v].[OptionalCustomerId] = [v1].[Id]
WHERE [v0].[ShippingAddress_ZipCode] <> 7728
""");
    }

    public override async Task Project_struct_complex_type_via_optional_navigation(bool async)
    {
        await base.Project_struct_complex_type_via_optional_navigation(async);

        AssertSql(
            """
SELECT [v0].[ShippingAddress_AddressLine1], [v0].[ShippingAddress_AddressLine2], [v0].[ShippingAddress_ZipCode], [v0].[ShippingAddress_Country_Code], [v0].[ShippingAddress_Country_FullName]
FROM [ValuedCustomerGroup] AS [v]
LEFT JOIN [ValuedCustomer] AS [v0] ON [v].[OptionalCustomerId] = [v0].[Id]
""");
    }

    public override async Task Project_nullable_struct_complex_type_via_optional_navigation(bool async)
    {
        await base.Project_nullable_struct_complex_type_via_optional_navigation(async);

        AssertSql(
            """
SELECT [v0].[ShippingAddress_AddressLine1], [v0].[ShippingAddress_AddressLine2], [v0].[ShippingAddress_ZipCode], [v0].[ShippingAddress_Country_Code], [v0].[ShippingAddress_Country_FullName]
FROM [ValuedCustomerGroup] AS [v]
LEFT JOIN [ValuedCustomer] AS [v0] ON [v].[OptionalCustomerId] = [v0].[Id]
""");
    }

    public override async Task Project_struct_complex_type_via_required_navigation(bool async)
    {
        await base.Project_struct_complex_type_via_required_navigation(async);

        AssertSql(
            """
SELECT [v0].[ShippingAddress_AddressLine1], [v0].[ShippingAddress_AddressLine2], [v0].[ShippingAddress_ZipCode], [v0].[ShippingAddress_Country_Code], [v0].[ShippingAddress_Country_FullName]
FROM [ValuedCustomerGroup] AS [v]
INNER JOIN [ValuedCustomer] AS [v0] ON [v].[RequiredCustomerId] = [v0].[Id]
""");
    }

    public override async Task Load_struct_complex_type_after_subquery_on_entity_type(bool async)
    {
        await base.Load_struct_complex_type_after_subquery_on_entity_type(async);

        AssertSql(
            """
@p='1'

SELECT DISTINCT [v0].[Id], [v0].[Name], [v0].[BillingAddress_AddressLine1], [v0].[BillingAddress_AddressLine2], [v0].[BillingAddress_ZipCode], [v0].[BillingAddress_Country_Code], [v0].[BillingAddress_Country_FullName], [v0].[ShippingAddress_AddressLine1], [v0].[ShippingAddress_AddressLine2], [v0].[ShippingAddress_ZipCode], [v0].[ShippingAddress_Country_Code], [v0].[ShippingAddress_Country_FullName]
FROM (
    SELECT [v].[Id], [v].[Name], [v].[BillingAddress_AddressLine1], [v].[BillingAddress_AddressLine2], [v].[BillingAddress_ZipCode], [v].[BillingAddress_Country_Code], [v].[BillingAddress_Country_FullName], [v].[ShippingAddress_AddressLine1], [v].[ShippingAddress_AddressLine2], [v].[ShippingAddress_ZipCode], [v].[ShippingAddress_Country_Code], [v].[ShippingAddress_Country_FullName]
    FROM [ValuedCustomer] AS [v]
    ORDER BY [v].[Id]
    OFFSET @p ROWS
) AS [v0]
""");
    }

    public override async Task Select_struct_complex_type(bool async)
    {
        await base.Select_struct_complex_type(async);

        AssertSql(
            """
SELECT [v].[ShippingAddress_AddressLine1], [v].[ShippingAddress_AddressLine2], [v].[ShippingAddress_ZipCode], [v].[ShippingAddress_Country_Code], [v].[ShippingAddress_Country_FullName]
FROM [ValuedCustomer] AS [v]
""");
    }

    public override async Task Select_nested_struct_complex_type(bool async)
    {
        await base.Select_nested_struct_complex_type(async);

        AssertSql(
            """
SELECT [v].[ShippingAddress_Country_Code], [v].[ShippingAddress_Country_FullName]
FROM [ValuedCustomer] AS [v]
""");
    }

    public override async Task Select_single_property_on_nested_struct_complex_type(bool async)
    {
        await base.Select_single_property_on_nested_struct_complex_type(async);

        AssertSql(
            """
SELECT [v].[ShippingAddress_Country_FullName]
FROM [ValuedCustomer] AS [v]
""");
    }

    public override async Task Select_struct_complex_type_Where(bool async)
    {
        await base.Select_struct_complex_type_Where(async);

        AssertSql(
            """
SELECT [v].[ShippingAddress_AddressLine1], [v].[ShippingAddress_AddressLine2], [v].[ShippingAddress_ZipCode], [v].[ShippingAddress_Country_Code], [v].[ShippingAddress_Country_FullName]
FROM [ValuedCustomer] AS [v]
WHERE [v].[ShippingAddress_ZipCode] = 7728
""");
    }

    public override async Task Select_struct_complex_type_Distinct(bool async)
    {
        await base.Select_struct_complex_type_Distinct(async);

        AssertSql(
            """
SELECT DISTINCT [v].[ShippingAddress_AddressLine1], [v].[ShippingAddress_AddressLine2], [v].[ShippingAddress_ZipCode], [v].[ShippingAddress_Country_Code], [v].[ShippingAddress_Country_FullName]
FROM [ValuedCustomer] AS [v]
""");
    }

    public override async Task Struct_complex_type_equals_struct_complex_type(bool async)
    {
        await base.Struct_complex_type_equals_struct_complex_type(async);

        AssertSql(
            """
SELECT [v].[Id], [v].[Name], [v].[BillingAddress_AddressLine1], [v].[BillingAddress_AddressLine2], [v].[BillingAddress_ZipCode], [v].[BillingAddress_Country_Code], [v].[BillingAddress_Country_FullName], [v].[ShippingAddress_AddressLine1], [v].[ShippingAddress_AddressLine2], [v].[ShippingAddress_ZipCode], [v].[ShippingAddress_Country_Code], [v].[ShippingAddress_Country_FullName]
FROM [ValuedCustomer] AS [v]
WHERE [v].[ShippingAddress_AddressLine1] = [v].[BillingAddress_AddressLine1] AND ([v].[ShippingAddress_AddressLine2] = [v].[BillingAddress_AddressLine2] OR ([v].[ShippingAddress_AddressLine2] IS NULL AND [v].[BillingAddress_AddressLine2] IS NULL)) AND [v].[ShippingAddress_ZipCode] = [v].[BillingAddress_ZipCode] AND [v].[ShippingAddress_Country_Code] = [v].[BillingAddress_Country_Code] AND [v].[ShippingAddress_Country_FullName] = [v].[BillingAddress_Country_FullName]
""");
    }

    public override async Task Struct_complex_type_equals_constant(bool async)
    {
        await base.Struct_complex_type_equals_constant(async);

        AssertSql(
            """
SELECT [v].[Id], [v].[Name], [v].[BillingAddress_AddressLine1], [v].[BillingAddress_AddressLine2], [v].[BillingAddress_ZipCode], [v].[BillingAddress_Country_Code], [v].[BillingAddress_Country_FullName], [v].[ShippingAddress_AddressLine1], [v].[ShippingAddress_AddressLine2], [v].[ShippingAddress_ZipCode], [v].[ShippingAddress_Country_Code], [v].[ShippingAddress_Country_FullName]
FROM [ValuedCustomer] AS [v]
WHERE [v].[ShippingAddress_AddressLine1] = N'804 S. Lakeshore Road' AND [v].[ShippingAddress_AddressLine2] IS NULL AND [v].[ShippingAddress_ZipCode] = 38654 AND [v].[ShippingAddress_Country_Code] = N'US' AND [v].[ShippingAddress_Country_FullName] = N'United States'
""");
    }

    public override async Task Struct_complex_type_equals_parameter(bool async)
    {
        await base.Struct_complex_type_equals_parameter(async);

        AssertSql(
            """
@entity_equality_address_AddressLine1='804 S. Lakeshore Road' (Size = 4000)
@entity_equality_address_ZipCode='38654' (Nullable = true)
@entity_equality_address_Country_Code='US' (Size = 4000)
@entity_equality_address_Country_FullName='United States' (Size = 4000)

SELECT [v].[Id], [v].[Name], [v].[BillingAddress_AddressLine1], [v].[BillingAddress_AddressLine2], [v].[BillingAddress_ZipCode], [v].[BillingAddress_Country_Code], [v].[BillingAddress_Country_FullName], [v].[ShippingAddress_AddressLine1], [v].[ShippingAddress_AddressLine2], [v].[ShippingAddress_ZipCode], [v].[ShippingAddress_Country_Code], [v].[ShippingAddress_Country_FullName]
FROM [ValuedCustomer] AS [v]
WHERE [v].[ShippingAddress_AddressLine1] = @entity_equality_address_AddressLine1 AND [v].[ShippingAddress_AddressLine2] IS NULL AND [v].[ShippingAddress_ZipCode] = @entity_equality_address_ZipCode AND [v].[ShippingAddress_Country_Code] = @entity_equality_address_Country_Code AND [v].[ShippingAddress_Country_FullName] = @entity_equality_address_Country_FullName
""");
    }

    public override async Task Subquery_over_struct_complex_type(bool async)
    {
        await base.Subquery_over_struct_complex_type(async);

        AssertSql();
    }

    public override async Task Contains_over_struct_complex_type(bool async)
    {
        await base.Contains_over_struct_complex_type(async);

        AssertSql(
            """
@entity_equality_address_AddressLine1='804 S. Lakeshore Road' (Size = 4000)
@entity_equality_address_ZipCode='38654' (Nullable = true)
@entity_equality_address_Country_Code='US' (Size = 4000)
@entity_equality_address_Country_FullName='United States' (Size = 4000)

SELECT [v].[Id], [v].[Name], [v].[BillingAddress_AddressLine1], [v].[BillingAddress_AddressLine2], [v].[BillingAddress_ZipCode], [v].[BillingAddress_Country_Code], [v].[BillingAddress_Country_FullName], [v].[ShippingAddress_AddressLine1], [v].[ShippingAddress_AddressLine2], [v].[ShippingAddress_ZipCode], [v].[ShippingAddress_Country_Code], [v].[ShippingAddress_Country_FullName]
FROM [ValuedCustomer] AS [v]
WHERE EXISTS (
    SELECT 1
    FROM [ValuedCustomer] AS [v0]
    WHERE [v0].[ShippingAddress_AddressLine1] = @entity_equality_address_AddressLine1 AND [v0].[ShippingAddress_AddressLine2] IS NULL AND [v0].[ShippingAddress_ZipCode] = @entity_equality_address_ZipCode AND [v0].[ShippingAddress_Country_Code] = @entity_equality_address_Country_Code AND [v0].[ShippingAddress_Country_FullName] = @entity_equality_address_Country_FullName)
""");
    }

    public override async Task Concat_struct_complex_type(bool async)
    {
        await base.Concat_struct_complex_type(async);

        AssertSql(
            """
SELECT [v].[ShippingAddress_AddressLine1], [v].[ShippingAddress_AddressLine2], [v].[ShippingAddress_ZipCode], [v].[ShippingAddress_Country_Code], [v].[ShippingAddress_Country_FullName]
FROM [ValuedCustomer] AS [v]
WHERE [v].[Id] = 1
UNION ALL
SELECT [v0].[ShippingAddress_AddressLine1], [v0].[ShippingAddress_AddressLine2], [v0].[ShippingAddress_ZipCode], [v0].[ShippingAddress_Country_Code], [v0].[ShippingAddress_Country_FullName]
FROM [ValuedCustomer] AS [v0]
WHERE [v0].[Id] = 2
""");
    }

    public override async Task Concat_entity_type_containing_struct_complex_property(bool async)
    {
        await base.Concat_entity_type_containing_struct_complex_property(async);

        AssertSql(
            """
SELECT [v].[Id], [v].[Name], [v].[BillingAddress_AddressLine1], [v].[BillingAddress_AddressLine2], [v].[BillingAddress_ZipCode], [v].[BillingAddress_Country_Code], [v].[BillingAddress_Country_FullName], [v].[ShippingAddress_AddressLine1], [v].[ShippingAddress_AddressLine2], [v].[ShippingAddress_ZipCode], [v].[ShippingAddress_Country_Code], [v].[ShippingAddress_Country_FullName]
FROM [ValuedCustomer] AS [v]
WHERE [v].[Id] = 1
UNION ALL
SELECT [v0].[Id], [v0].[Name], [v0].[BillingAddress_AddressLine1], [v0].[BillingAddress_AddressLine2], [v0].[BillingAddress_ZipCode], [v0].[BillingAddress_Country_Code], [v0].[BillingAddress_Country_FullName], [v0].[ShippingAddress_AddressLine1], [v0].[ShippingAddress_AddressLine2], [v0].[ShippingAddress_ZipCode], [v0].[ShippingAddress_Country_Code], [v0].[ShippingAddress_Country_FullName]
FROM [ValuedCustomer] AS [v0]
WHERE [v0].[Id] = 2
""");
    }

    public override async Task Union_entity_type_containing_struct_complex_property(bool async)
    {
        await base.Union_entity_type_containing_struct_complex_property(async);

        AssertSql(
            """
SELECT [v].[Id], [v].[Name], [v].[BillingAddress_AddressLine1], [v].[BillingAddress_AddressLine2], [v].[BillingAddress_ZipCode], [v].[BillingAddress_Country_Code], [v].[BillingAddress_Country_FullName], [v].[ShippingAddress_AddressLine1], [v].[ShippingAddress_AddressLine2], [v].[ShippingAddress_ZipCode], [v].[ShippingAddress_Country_Code], [v].[ShippingAddress_Country_FullName]
FROM [ValuedCustomer] AS [v]
WHERE [v].[Id] = 1
UNION
SELECT [v0].[Id], [v0].[Name], [v0].[BillingAddress_AddressLine1], [v0].[BillingAddress_AddressLine2], [v0].[BillingAddress_ZipCode], [v0].[BillingAddress_Country_Code], [v0].[BillingAddress_Country_FullName], [v0].[ShippingAddress_AddressLine1], [v0].[ShippingAddress_AddressLine2], [v0].[ShippingAddress_ZipCode], [v0].[ShippingAddress_Country_Code], [v0].[ShippingAddress_Country_FullName]
FROM [ValuedCustomer] AS [v0]
WHERE [v0].[Id] = 2
""");
    }

    public override async Task Union_struct_complex_type(bool async)
    {
        await base.Union_struct_complex_type(async);

        AssertSql(
            """
SELECT [v].[ShippingAddress_AddressLine1], [v].[ShippingAddress_AddressLine2], [v].[ShippingAddress_ZipCode], [v].[ShippingAddress_Country_Code], [v].[ShippingAddress_Country_FullName]
FROM [ValuedCustomer] AS [v]
WHERE [v].[Id] = 1
UNION
SELECT [v0].[ShippingAddress_AddressLine1], [v0].[ShippingAddress_AddressLine2], [v0].[ShippingAddress_ZipCode], [v0].[ShippingAddress_Country_Code], [v0].[ShippingAddress_Country_FullName]
FROM [ValuedCustomer] AS [v0]
WHERE [v0].[Id] = 2
""");
    }

    public override async Task Concat_property_in_struct_complex_type(bool async)
    {
        await base.Concat_property_in_struct_complex_type(async);

        AssertSql(
            """
SELECT [v].[ShippingAddress_AddressLine1]
FROM [ValuedCustomer] AS [v]
UNION ALL
SELECT [v0].[BillingAddress_AddressLine1] AS [ShippingAddress_AddressLine1]
FROM [ValuedCustomer] AS [v0]
""");
    }

    public override async Task Union_property_in_struct_complex_type(bool async)
    {
        await base.Union_property_in_struct_complex_type(async);

        AssertSql(
            """
SELECT [v].[ShippingAddress_AddressLine1]
FROM [ValuedCustomer] AS [v]
UNION
SELECT [v0].[BillingAddress_AddressLine1] AS [ShippingAddress_AddressLine1]
FROM [ValuedCustomer] AS [v0]
""");
    }

    public override async Task Concat_two_different_struct_complex_type(bool async)
    {
        await base.Concat_two_different_struct_complex_type(async);

        AssertSql();
    }

    public override async Task Union_two_different_struct_complex_type(bool async)
    {
        await base.Union_two_different_struct_complex_type(async);

        AssertSql();
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Filter_on_property_inside_complex_type_with_FromSql(bool async)
        => AssertQuery(
            async,
            ss => ((DbSet<Customer>)ss.Set<Customer>()).FromSqlRaw(
                """
SELECT [c].[Id], [c].[Name], [c].[BillingAddress_AddressLine1], [c].[BillingAddress_AddressLine2], [c].[BillingAddress_Tags], [c].[BillingAddress_ZipCode], [c].[BillingAddress_Country_Code], [c].[BillingAddress_Country_FullName], [c].[OptionalAddress_AddressLine1], [c].[OptionalAddress_AddressLine2], [c].[OptionalAddress_Tags], [c].[OptionalAddress_ZipCode], [c].[OptionalAddress_Country_Code], [c].[OptionalAddress_Country_FullName], [c].[ShippingAddress_AddressLine1], [c].[ShippingAddress_AddressLine2], [c].[ShippingAddress_Tags], [c].[ShippingAddress_ZipCode], [c].[ShippingAddress_Country_Code], [c].[ShippingAddress_Country_FullName]
FROM [Customer] AS [c]
WHERE [c].[ShippingAddress_ZipCode] = 7728
"""),
            ss => ss.Set<Customer>().Where(c => c.ShippingAddress.ZipCode == 07728));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Filter_on_property_inside_complex_type_after_subquery_with_FromSql(bool async)
        => AssertQuery(
            async,
            ss => ((DbSet<Customer>)ss.Set<Customer>()).FromSql(
                $"""
                SELECT DISTINCT [t].[Id], [t].[Name], [t].[BillingAddress_AddressLine1], [t].[BillingAddress_AddressLine2], [t].[BillingAddress_Tags], [t].[BillingAddress_ZipCode], [t].[BillingAddress_Country_Code], [t].[BillingAddress_Country_FullName], [t].[OptionalAddress_AddressLine1], [t].[OptionalAddress_AddressLine2], [t].[OptionalAddress_Tags], [t].[OptionalAddress_ZipCode], [t].[OptionalAddress_Country_Code], [t].[OptionalAddress_Country_FullName], [t].[ShippingAddress_AddressLine1], [t].[ShippingAddress_AddressLine2], [t].[ShippingAddress_Tags], [t].[ShippingAddress_ZipCode], [t].[ShippingAddress_Country_Code], [t].[ShippingAddress_Country_FullName]
                FROM (
                    SELECT [c].[Id], [c].[Name], [c].[BillingAddress_AddressLine1], [c].[BillingAddress_AddressLine2], [c].[BillingAddress_Tags], [c].[BillingAddress_ZipCode], [c].[BillingAddress_Country_Code], [c].[BillingAddress_Country_FullName], [c].[OptionalAddress_AddressLine1], [c].[OptionalAddress_AddressLine2], [c].[OptionalAddress_Tags], [c].[OptionalAddress_ZipCode], [c].[OptionalAddress_Country_Code], [c].[OptionalAddress_Country_FullName], [c].[ShippingAddress_AddressLine1], [c].[ShippingAddress_AddressLine2], [c].[ShippingAddress_Tags], [c].[ShippingAddress_ZipCode], [c].[ShippingAddress_Country_Code], [c].[ShippingAddress_Country_FullName]
                    FROM [Customer] AS [c]
                    ORDER BY [c].[Id]
                    OFFSET {1} ROWS
                ) AS [t]
                WHERE [t].[ShippingAddress_ZipCode] = 7728
                """),
            ss => ss.Set<Customer>()
                .OrderBy(c => c.Id)
                .Skip(1)
                .Distinct()
                .Where(c => c.ShippingAddress.ZipCode == 07728));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Load_complex_type_after_subquery_on_entity_type_with_FromSql(bool async)
        => AssertQuery(
            async,
            ss => ((DbSet<Customer>)ss.Set<Customer>()).FromSql(
                $"""
                SELECT DISTINCT [t].[Id], [t].[Name], [t].[BillingAddress_AddressLine1], [t].[BillingAddress_AddressLine2], [t].[BillingAddress_Tags], [t].[BillingAddress_ZipCode], [t].[BillingAddress_Country_Code], [t].[BillingAddress_Country_FullName], [t].[OptionalAddress_AddressLine1], [t].[OptionalAddress_AddressLine2], [t].[OptionalAddress_Tags], [t].[OptionalAddress_ZipCode], [t].[OptionalAddress_Country_Code], [t].[OptionalAddress_Country_FullName], [t].[ShippingAddress_AddressLine1], [t].[ShippingAddress_AddressLine2], [t].[ShippingAddress_Tags], [t].[ShippingAddress_ZipCode], [t].[ShippingAddress_Country_Code], [t].[ShippingAddress_Country_FullName]
                FROM (
                    SELECT [c].[Id], [c].[Name], [c].[BillingAddress_AddressLine1], [c].[BillingAddress_AddressLine2], [c].[BillingAddress_Tags], [c].[BillingAddress_ZipCode], [c].[BillingAddress_Country_Code], [c].[BillingAddress_Country_FullName], [c].[OptionalAddress_AddressLine1], [c].[OptionalAddress_AddressLine2], [c].[OptionalAddress_Tags], [c].[OptionalAddress_ZipCode], [c].[OptionalAddress_Country_Code], [c].[OptionalAddress_Country_FullName], [c].[ShippingAddress_AddressLine1], [c].[ShippingAddress_AddressLine2], [c].[ShippingAddress_Tags], [c].[ShippingAddress_ZipCode], [c].[ShippingAddress_Country_Code], [c].[ShippingAddress_Country_FullName]
                    FROM [Customer] AS [c]
                    ORDER BY [c].[Id]
                    OFFSET {1} ROWS
                ) AS [t]
                """),
            ss => ss.Set<Customer>()
                .OrderBy(c => c.Id)
                .Skip(1)
                .Distinct());

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Select_complex_type_with_FromSql(bool async)
        => AssertQuery(
            async,
            ss => ((DbSet<Customer>)ss.Set<Customer>()).FromSqlRaw(
                """
                SELECT [c].[ShippingAddress_AddressLine1], [c].[ShippingAddress_AddressLine2], [c].[ShippingAddress_Tags], [c].[ShippingAddress_ZipCode], [c].[ShippingAddress_Country_Code], [c].[ShippingAddress_Country_FullName]
                FROM [Customer] AS [c]
                """).Select(c => c.ShippingAddress),
            ss => ss.Set<Customer>().Select(c => c.ShippingAddress));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Select_nested_complex_type_with_FromSql(bool async)
        => AssertQuery(
            async,
            ss => ((DbSet<Customer>)ss.Set<Customer>()).FromSqlRaw(
                """
                SELECT [c].[ShippingAddress_Country_Code], [c].[ShippingAddress_Country_FullName]
                FROM [Customer] AS [c]
                """).Select(c => c.ShippingAddress.Country),
            ss => ss.Set<Customer>().Select(c => c.ShippingAddress.Country));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Select_single_property_on_nested_complex_type_with_FromSql(bool async)
        => AssertQuery(
            async,
            ss => ((DbSet<Customer>)ss.Set<Customer>()).FromSqlRaw(
                """
                SELECT [c].[ShippingAddress_Country_FullName]
                FROM [Customer] AS [c]
                """).Select(c => c.ShippingAddress.Country.FullName),
            ss => ss.Set<Customer>().Select(c => c.ShippingAddress.Country.FullName));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Select_complex_type_Where_with_FromSql(bool async)
        => AssertQuery(
            async,
            ss => ((DbSet<Customer>)ss.Set<Customer>()).FromSqlRaw(
                """
                SELECT [c].[ShippingAddress_AddressLine1], [c].[ShippingAddress_AddressLine2], [c].[ShippingAddress_Tags], [c].[ShippingAddress_ZipCode], [c].[ShippingAddress_Country_Code], [c].[ShippingAddress_Country_FullName]
                FROM [Customer] AS [c]
                """).Select(c => c.ShippingAddress).Where(a => a.ZipCode == 07728),
            ss => ss.Set<Customer>().Select(c => c.ShippingAddress).Where(a => a.ZipCode == 07728));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Select_complex_type_Distinct_with_FromSql(bool async)
        => AssertQuery(
            async,
            ss => ((DbSet<Customer>)ss.Set<Customer>()).FromSqlRaw(
                """
                SELECT [c].[ShippingAddress_AddressLine1], [c].[ShippingAddress_AddressLine2], [c].[ShippingAddress_Tags], [c].[ShippingAddress_ZipCode], [c].[ShippingAddress_Country_Code], [c].[ShippingAddress_Country_FullName]
                FROM [Customer] AS [c]
                """).Select(c => c.ShippingAddress).Distinct(),
            ss => ss.Set<Customer>().Select(c => c.ShippingAddress).Distinct());

    public override async Task Project_same_entity_with_nested_complex_type_twice_with_pushdown(bool async)
    {
        await base.Project_same_entity_with_nested_complex_type_twice_with_pushdown(async);

        AssertSql(
            """
SELECT [s].[Id], [s].[Name], [s].[BillingAddress_AddressLine1], [s].[BillingAddress_AddressLine2], [s].[BillingAddress_Tags], [s].[BillingAddress_ZipCode], [s].[BillingAddress_Country_Code], [s].[BillingAddress_Country_FullName], [s].[OptionalAddress_AddressLine1], [s].[OptionalAddress_AddressLine2], [s].[OptionalAddress_Tags], [s].[OptionalAddress_ZipCode], [s].[OptionalAddress_Country_Code], [s].[OptionalAddress_Country_FullName], [s].[ShippingAddress_AddressLine1], [s].[ShippingAddress_AddressLine2], [s].[ShippingAddress_Tags], [s].[ShippingAddress_ZipCode], [s].[ShippingAddress_Country_Code], [s].[ShippingAddress_Country_FullName], [s].[Id0], [s].[Name0], [s].[BillingAddress_AddressLine10], [s].[BillingAddress_AddressLine20], [s].[BillingAddress_Tags0], [s].[BillingAddress_ZipCode0], [s].[BillingAddress_Country_Code0], [s].[BillingAddress_Country_FullName0], [s].[OptionalAddress_AddressLine10], [s].[OptionalAddress_AddressLine20], [s].[OptionalAddress_Tags0], [s].[OptionalAddress_ZipCode0], [s].[OptionalAddress_Country_Code0], [s].[OptionalAddress_Country_FullName0], [s].[ShippingAddress_AddressLine10], [s].[ShippingAddress_AddressLine20], [s].[ShippingAddress_Tags0], [s].[ShippingAddress_ZipCode0], [s].[ShippingAddress_Country_Code0], [s].[ShippingAddress_Country_FullName0]
FROM (
    SELECT DISTINCT [c].[Id], [c].[Name], [c].[BillingAddress_AddressLine1], [c].[BillingAddress_AddressLine2], [c].[BillingAddress_Tags], [c].[BillingAddress_ZipCode], [c].[BillingAddress_Country_Code], [c].[BillingAddress_Country_FullName], [c].[OptionalAddress_AddressLine1], [c].[OptionalAddress_AddressLine2], [c].[OptionalAddress_Tags], [c].[OptionalAddress_ZipCode], [c].[OptionalAddress_Country_Code], [c].[OptionalAddress_Country_FullName], [c].[ShippingAddress_AddressLine1], [c].[ShippingAddress_AddressLine2], [c].[ShippingAddress_Tags], [c].[ShippingAddress_ZipCode], [c].[ShippingAddress_Country_Code], [c].[ShippingAddress_Country_FullName], [c0].[Id] AS [Id0], [c0].[Name] AS [Name0], [c0].[BillingAddress_AddressLine1] AS [BillingAddress_AddressLine10], [c0].[BillingAddress_AddressLine2] AS [BillingAddress_AddressLine20], [c0].[BillingAddress_Tags] AS [BillingAddress_Tags0], [c0].[BillingAddress_ZipCode] AS [BillingAddress_ZipCode0], [c0].[BillingAddress_Country_Code] AS [BillingAddress_Country_Code0], [c0].[BillingAddress_Country_FullName] AS [BillingAddress_Country_FullName0], [c0].[OptionalAddress_AddressLine1] AS [OptionalAddress_AddressLine10], [c0].[OptionalAddress_AddressLine2] AS [OptionalAddress_AddressLine20], [c0].[OptionalAddress_Tags] AS [OptionalAddress_Tags0], [c0].[OptionalAddress_ZipCode] AS [OptionalAddress_ZipCode0], [c0].[OptionalAddress_Country_Code] AS [OptionalAddress_Country_Code0], [c0].[OptionalAddress_Country_FullName] AS [OptionalAddress_Country_FullName0], [c0].[ShippingAddress_AddressLine1] AS [ShippingAddress_AddressLine10], [c0].[ShippingAddress_AddressLine2] AS [ShippingAddress_AddressLine20], [c0].[ShippingAddress_Tags] AS [ShippingAddress_Tags0], [c0].[ShippingAddress_ZipCode] AS [ShippingAddress_ZipCode0], [c0].[ShippingAddress_Country_Code] AS [ShippingAddress_Country_Code0], [c0].[ShippingAddress_Country_FullName] AS [ShippingAddress_Country_FullName0]
    FROM [Customer] AS [c]
    CROSS JOIN [Customer] AS [c0]
) AS [s]
""");
    }

    public override async Task Project_same_nested_complex_type_twice_with_pushdown(bool async)
    {
        await base.Project_same_nested_complex_type_twice_with_pushdown(async);

        AssertSql(
            """
SELECT [s].[BillingAddress_AddressLine1], [s].[BillingAddress_AddressLine2], [s].[BillingAddress_Tags], [s].[BillingAddress_ZipCode], [s].[BillingAddress_Country_Code], [s].[BillingAddress_Country_FullName], [s].[BillingAddress_AddressLine10], [s].[BillingAddress_AddressLine20], [s].[BillingAddress_Tags0], [s].[BillingAddress_ZipCode0], [s].[BillingAddress_Country_Code0], [s].[BillingAddress_Country_FullName0]
FROM (
    SELECT DISTINCT [c].[BillingAddress_AddressLine1], [c].[BillingAddress_AddressLine2], [c].[BillingAddress_Tags], [c].[BillingAddress_ZipCode], [c].[BillingAddress_Country_Code], [c].[BillingAddress_Country_FullName], [c0].[BillingAddress_AddressLine1] AS [BillingAddress_AddressLine10], [c0].[BillingAddress_AddressLine2] AS [BillingAddress_AddressLine20], [c0].[BillingAddress_Tags] AS [BillingAddress_Tags0], [c0].[BillingAddress_ZipCode] AS [BillingAddress_ZipCode0], [c0].[BillingAddress_Country_Code] AS [BillingAddress_Country_Code0], [c0].[BillingAddress_Country_FullName] AS [BillingAddress_Country_FullName0]
    FROM [Customer] AS [c]
    CROSS JOIN [Customer] AS [c0]
) AS [s]
""");
    }

    public override async Task Project_same_entity_with_nested_complex_type_twice_with_double_pushdown(bool async)
    {
        await base.Project_same_entity_with_nested_complex_type_twice_with_double_pushdown(async);

        AssertSql(
            """
@p='50'

SELECT [s0].[Id], [s0].[Name], [s0].[BillingAddress_AddressLine1], [s0].[BillingAddress_AddressLine2], [s0].[BillingAddress_Tags], [s0].[BillingAddress_ZipCode], [s0].[BillingAddress_Country_Code], [s0].[BillingAddress_Country_FullName], [s0].[OptionalAddress_AddressLine1], [s0].[OptionalAddress_AddressLine2], [s0].[OptionalAddress_Tags], [s0].[OptionalAddress_ZipCode], [s0].[OptionalAddress_Country_Code], [s0].[OptionalAddress_Country_FullName], [s0].[ShippingAddress_AddressLine1], [s0].[ShippingAddress_AddressLine2], [s0].[ShippingAddress_Tags], [s0].[ShippingAddress_ZipCode], [s0].[ShippingAddress_Country_Code], [s0].[ShippingAddress_Country_FullName], [s0].[Id0], [s0].[Name0], [s0].[BillingAddress_AddressLine10], [s0].[BillingAddress_AddressLine20], [s0].[BillingAddress_Tags0], [s0].[BillingAddress_ZipCode0], [s0].[BillingAddress_Country_Code0], [s0].[BillingAddress_Country_FullName0], [s0].[OptionalAddress_AddressLine10], [s0].[OptionalAddress_AddressLine20], [s0].[OptionalAddress_Tags0], [s0].[OptionalAddress_ZipCode0], [s0].[OptionalAddress_Country_Code0], [s0].[OptionalAddress_Country_FullName0], [s0].[ShippingAddress_AddressLine10], [s0].[ShippingAddress_AddressLine20], [s0].[ShippingAddress_Tags0], [s0].[ShippingAddress_ZipCode0], [s0].[ShippingAddress_Country_Code0], [s0].[ShippingAddress_Country_FullName0]
FROM (
    SELECT DISTINCT [s].[Id], [s].[Name], [s].[BillingAddress_AddressLine1], [s].[BillingAddress_AddressLine2], [s].[BillingAddress_Tags], [s].[BillingAddress_ZipCode], [s].[BillingAddress_Country_Code], [s].[BillingAddress_Country_FullName], [s].[OptionalAddress_AddressLine1], [s].[OptionalAddress_AddressLine2], [s].[OptionalAddress_Tags], [s].[OptionalAddress_ZipCode], [s].[OptionalAddress_Country_Code], [s].[OptionalAddress_Country_FullName], [s].[ShippingAddress_AddressLine1], [s].[ShippingAddress_AddressLine2], [s].[ShippingAddress_Tags], [s].[ShippingAddress_ZipCode], [s].[ShippingAddress_Country_Code], [s].[ShippingAddress_Country_FullName], [s].[Id0], [s].[Name0], [s].[BillingAddress_AddressLine10], [s].[BillingAddress_AddressLine20], [s].[BillingAddress_Tags0], [s].[BillingAddress_ZipCode0], [s].[BillingAddress_Country_Code0], [s].[BillingAddress_Country_FullName0], [s].[OptionalAddress_AddressLine10], [s].[OptionalAddress_AddressLine20], [s].[OptionalAddress_Tags0], [s].[OptionalAddress_ZipCode0], [s].[OptionalAddress_Country_Code0], [s].[OptionalAddress_Country_FullName0], [s].[ShippingAddress_AddressLine10], [s].[ShippingAddress_AddressLine20], [s].[ShippingAddress_Tags0], [s].[ShippingAddress_ZipCode0], [s].[ShippingAddress_Country_Code0], [s].[ShippingAddress_Country_FullName0]
    FROM (
        SELECT TOP(@p) [c].[Id], [c].[Name], [c].[BillingAddress_AddressLine1], [c].[BillingAddress_AddressLine2], [c].[BillingAddress_Tags], [c].[BillingAddress_ZipCode], [c].[BillingAddress_Country_Code], [c].[BillingAddress_Country_FullName], [c].[OptionalAddress_AddressLine1], [c].[OptionalAddress_AddressLine2], [c].[OptionalAddress_Tags], [c].[OptionalAddress_ZipCode], [c].[OptionalAddress_Country_Code], [c].[OptionalAddress_Country_FullName], [c].[ShippingAddress_AddressLine1], [c].[ShippingAddress_AddressLine2], [c].[ShippingAddress_Tags], [c].[ShippingAddress_ZipCode], [c].[ShippingAddress_Country_Code], [c].[ShippingAddress_Country_FullName], [c0].[Id] AS [Id0], [c0].[Name] AS [Name0], [c0].[BillingAddress_AddressLine1] AS [BillingAddress_AddressLine10], [c0].[BillingAddress_AddressLine2] AS [BillingAddress_AddressLine20], [c0].[BillingAddress_Tags] AS [BillingAddress_Tags0], [c0].[BillingAddress_ZipCode] AS [BillingAddress_ZipCode0], [c0].[BillingAddress_Country_Code] AS [BillingAddress_Country_Code0], [c0].[BillingAddress_Country_FullName] AS [BillingAddress_Country_FullName0], [c0].[OptionalAddress_AddressLine1] AS [OptionalAddress_AddressLine10], [c0].[OptionalAddress_AddressLine2] AS [OptionalAddress_AddressLine20], [c0].[OptionalAddress_Tags] AS [OptionalAddress_Tags0], [c0].[OptionalAddress_ZipCode] AS [OptionalAddress_ZipCode0], [c0].[OptionalAddress_Country_Code] AS [OptionalAddress_Country_Code0], [c0].[OptionalAddress_Country_FullName] AS [OptionalAddress_Country_FullName0], [c0].[ShippingAddress_AddressLine1] AS [ShippingAddress_AddressLine10], [c0].[ShippingAddress_AddressLine2] AS [ShippingAddress_AddressLine20], [c0].[ShippingAddress_Tags] AS [ShippingAddress_Tags0], [c0].[ShippingAddress_ZipCode] AS [ShippingAddress_ZipCode0], [c0].[ShippingAddress_Country_Code] AS [ShippingAddress_Country_Code0], [c0].[ShippingAddress_Country_FullName] AS [ShippingAddress_Country_FullName0]
        FROM [Customer] AS [c]
        CROSS JOIN [Customer] AS [c0]
        ORDER BY [c].[Id], [c0].[Id]
    ) AS [s]
) AS [s0]
""");
    }

    public override async Task Project_same_nested_complex_type_twice_with_double_pushdown(bool async)
    {
        await base.Project_same_nested_complex_type_twice_with_double_pushdown(async);

        AssertSql(
            """
@p='50'

SELECT [s0].[BillingAddress_AddressLine1], [s0].[BillingAddress_AddressLine2], [s0].[BillingAddress_Tags], [s0].[BillingAddress_ZipCode], [s0].[BillingAddress_Country_Code], [s0].[BillingAddress_Country_FullName], [s0].[BillingAddress_AddressLine10], [s0].[BillingAddress_AddressLine20], [s0].[BillingAddress_Tags0], [s0].[BillingAddress_ZipCode0], [s0].[BillingAddress_Country_Code0], [s0].[BillingAddress_Country_FullName0]
FROM (
    SELECT DISTINCT [s].[BillingAddress_AddressLine1], [s].[BillingAddress_AddressLine2], [s].[BillingAddress_Tags], [s].[BillingAddress_ZipCode], [s].[BillingAddress_Country_Code], [s].[BillingAddress_Country_FullName], [s].[BillingAddress_AddressLine10], [s].[BillingAddress_AddressLine20], [s].[BillingAddress_Tags0], [s].[BillingAddress_ZipCode0], [s].[BillingAddress_Country_Code0], [s].[BillingAddress_Country_FullName0]
    FROM (
        SELECT TOP(@p) [c].[BillingAddress_AddressLine1], [c].[BillingAddress_AddressLine2], [c].[BillingAddress_Tags], [c].[BillingAddress_ZipCode], [c].[BillingAddress_Country_Code], [c].[BillingAddress_Country_FullName], [c0].[BillingAddress_AddressLine1] AS [BillingAddress_AddressLine10], [c0].[BillingAddress_AddressLine2] AS [BillingAddress_AddressLine20], [c0].[BillingAddress_Tags] AS [BillingAddress_Tags0], [c0].[BillingAddress_ZipCode] AS [BillingAddress_ZipCode0], [c0].[BillingAddress_Country_Code] AS [BillingAddress_Country_Code0], [c0].[BillingAddress_Country_FullName] AS [BillingAddress_Country_FullName0]
        FROM [Customer] AS [c]
        CROSS JOIN [Customer] AS [c0]
        ORDER BY [c].[Id], [c0].[Id]
    ) AS [s]
) AS [s0]
""");
    }

    public override async Task Project_same_entity_with_struct_nested_complex_type_twice_with_pushdown(bool async)
    {
        await base.Project_same_entity_with_struct_nested_complex_type_twice_with_pushdown(async);

        AssertSql(
            """
SELECT [s].[Id], [s].[Name], [s].[BillingAddress_AddressLine1], [s].[BillingAddress_AddressLine2], [s].[BillingAddress_ZipCode], [s].[BillingAddress_Country_Code], [s].[BillingAddress_Country_FullName], [s].[ShippingAddress_AddressLine1], [s].[ShippingAddress_AddressLine2], [s].[ShippingAddress_ZipCode], [s].[ShippingAddress_Country_Code], [s].[ShippingAddress_Country_FullName], [s].[Id0], [s].[Name0], [s].[BillingAddress_AddressLine10], [s].[BillingAddress_AddressLine20], [s].[BillingAddress_ZipCode0], [s].[BillingAddress_Country_Code0], [s].[BillingAddress_Country_FullName0], [s].[ShippingAddress_AddressLine10], [s].[ShippingAddress_AddressLine20], [s].[ShippingAddress_ZipCode0], [s].[ShippingAddress_Country_Code0], [s].[ShippingAddress_Country_FullName0]
FROM (
    SELECT DISTINCT [v].[Id], [v].[Name], [v].[BillingAddress_AddressLine1], [v].[BillingAddress_AddressLine2], [v].[BillingAddress_ZipCode], [v].[BillingAddress_Country_Code], [v].[BillingAddress_Country_FullName], [v].[ShippingAddress_AddressLine1], [v].[ShippingAddress_AddressLine2], [v].[ShippingAddress_ZipCode], [v].[ShippingAddress_Country_Code], [v].[ShippingAddress_Country_FullName], [v0].[Id] AS [Id0], [v0].[Name] AS [Name0], [v0].[BillingAddress_AddressLine1] AS [BillingAddress_AddressLine10], [v0].[BillingAddress_AddressLine2] AS [BillingAddress_AddressLine20], [v0].[BillingAddress_ZipCode] AS [BillingAddress_ZipCode0], [v0].[BillingAddress_Country_Code] AS [BillingAddress_Country_Code0], [v0].[BillingAddress_Country_FullName] AS [BillingAddress_Country_FullName0], [v0].[ShippingAddress_AddressLine1] AS [ShippingAddress_AddressLine10], [v0].[ShippingAddress_AddressLine2] AS [ShippingAddress_AddressLine20], [v0].[ShippingAddress_ZipCode] AS [ShippingAddress_ZipCode0], [v0].[ShippingAddress_Country_Code] AS [ShippingAddress_Country_Code0], [v0].[ShippingAddress_Country_FullName] AS [ShippingAddress_Country_FullName0]
    FROM [ValuedCustomer] AS [v]
    CROSS JOIN [ValuedCustomer] AS [v0]
) AS [s]
""");
    }

    public override async Task Project_same_struct_nested_complex_type_twice_with_pushdown(bool async)
    {
        await base.Project_same_struct_nested_complex_type_twice_with_pushdown(async);

        AssertSql(
            """
SELECT [s].[BillingAddress_AddressLine1], [s].[BillingAddress_AddressLine2], [s].[BillingAddress_ZipCode], [s].[BillingAddress_Country_Code], [s].[BillingAddress_Country_FullName], [s].[BillingAddress_AddressLine10], [s].[BillingAddress_AddressLine20], [s].[BillingAddress_ZipCode0], [s].[BillingAddress_Country_Code0], [s].[BillingAddress_Country_FullName0]
FROM (
    SELECT DISTINCT [v].[BillingAddress_AddressLine1], [v].[BillingAddress_AddressLine2], [v].[BillingAddress_ZipCode], [v].[BillingAddress_Country_Code], [v].[BillingAddress_Country_FullName], [v0].[BillingAddress_AddressLine1] AS [BillingAddress_AddressLine10], [v0].[BillingAddress_AddressLine2] AS [BillingAddress_AddressLine20], [v0].[BillingAddress_ZipCode] AS [BillingAddress_ZipCode0], [v0].[BillingAddress_Country_Code] AS [BillingAddress_Country_Code0], [v0].[BillingAddress_Country_FullName] AS [BillingAddress_Country_FullName0]
    FROM [ValuedCustomer] AS [v]
    CROSS JOIN [ValuedCustomer] AS [v0]
) AS [s]
""");
    }

    public override async Task Project_same_entity_with_struct_nested_complex_type_twice_with_double_pushdown(bool async)
    {
        await base.Project_same_entity_with_struct_nested_complex_type_twice_with_double_pushdown(async);

        AssertSql(
            """
@p='50'

SELECT [s0].[Id], [s0].[Name], [s0].[BillingAddress_AddressLine1], [s0].[BillingAddress_AddressLine2], [s0].[BillingAddress_ZipCode], [s0].[BillingAddress_Country_Code], [s0].[BillingAddress_Country_FullName], [s0].[ShippingAddress_AddressLine1], [s0].[ShippingAddress_AddressLine2], [s0].[ShippingAddress_ZipCode], [s0].[ShippingAddress_Country_Code], [s0].[ShippingAddress_Country_FullName], [s0].[Id0], [s0].[Name0], [s0].[BillingAddress_AddressLine10], [s0].[BillingAddress_AddressLine20], [s0].[BillingAddress_ZipCode0], [s0].[BillingAddress_Country_Code0], [s0].[BillingAddress_Country_FullName0], [s0].[ShippingAddress_AddressLine10], [s0].[ShippingAddress_AddressLine20], [s0].[ShippingAddress_ZipCode0], [s0].[ShippingAddress_Country_Code0], [s0].[ShippingAddress_Country_FullName0]
FROM (
    SELECT DISTINCT [s].[Id], [s].[Name], [s].[BillingAddress_AddressLine1], [s].[BillingAddress_AddressLine2], [s].[BillingAddress_ZipCode], [s].[BillingAddress_Country_Code], [s].[BillingAddress_Country_FullName], [s].[ShippingAddress_AddressLine1], [s].[ShippingAddress_AddressLine2], [s].[ShippingAddress_ZipCode], [s].[ShippingAddress_Country_Code], [s].[ShippingAddress_Country_FullName], [s].[Id0], [s].[Name0], [s].[BillingAddress_AddressLine10], [s].[BillingAddress_AddressLine20], [s].[BillingAddress_ZipCode0], [s].[BillingAddress_Country_Code0], [s].[BillingAddress_Country_FullName0], [s].[ShippingAddress_AddressLine10], [s].[ShippingAddress_AddressLine20], [s].[ShippingAddress_ZipCode0], [s].[ShippingAddress_Country_Code0], [s].[ShippingAddress_Country_FullName0]
    FROM (
        SELECT TOP(@p) [v].[Id], [v].[Name], [v].[BillingAddress_AddressLine1], [v].[BillingAddress_AddressLine2], [v].[BillingAddress_ZipCode], [v].[BillingAddress_Country_Code], [v].[BillingAddress_Country_FullName], [v].[ShippingAddress_AddressLine1], [v].[ShippingAddress_AddressLine2], [v].[ShippingAddress_ZipCode], [v].[ShippingAddress_Country_Code], [v].[ShippingAddress_Country_FullName], [v0].[Id] AS [Id0], [v0].[Name] AS [Name0], [v0].[BillingAddress_AddressLine1] AS [BillingAddress_AddressLine10], [v0].[BillingAddress_AddressLine2] AS [BillingAddress_AddressLine20], [v0].[BillingAddress_ZipCode] AS [BillingAddress_ZipCode0], [v0].[BillingAddress_Country_Code] AS [BillingAddress_Country_Code0], [v0].[BillingAddress_Country_FullName] AS [BillingAddress_Country_FullName0], [v0].[ShippingAddress_AddressLine1] AS [ShippingAddress_AddressLine10], [v0].[ShippingAddress_AddressLine2] AS [ShippingAddress_AddressLine20], [v0].[ShippingAddress_ZipCode] AS [ShippingAddress_ZipCode0], [v0].[ShippingAddress_Country_Code] AS [ShippingAddress_Country_Code0], [v0].[ShippingAddress_Country_FullName] AS [ShippingAddress_Country_FullName0]
        FROM [ValuedCustomer] AS [v]
        CROSS JOIN [ValuedCustomer] AS [v0]
        ORDER BY [v].[Id], [v0].[Id]
    ) AS [s]
) AS [s0]
""");
    }

    public override async Task Project_same_struct_nested_complex_type_twice_with_double_pushdown(bool async)
    {
        await base.Project_same_struct_nested_complex_type_twice_with_double_pushdown(async);

        AssertSql(
            """
@p='50'

SELECT [s0].[BillingAddress_AddressLine1], [s0].[BillingAddress_AddressLine2], [s0].[BillingAddress_ZipCode], [s0].[BillingAddress_Country_Code], [s0].[BillingAddress_Country_FullName], [s0].[BillingAddress_AddressLine10], [s0].[BillingAddress_AddressLine20], [s0].[BillingAddress_ZipCode0], [s0].[BillingAddress_Country_Code0], [s0].[BillingAddress_Country_FullName0]
FROM (
    SELECT DISTINCT [s].[BillingAddress_AddressLine1], [s].[BillingAddress_AddressLine2], [s].[BillingAddress_ZipCode], [s].[BillingAddress_Country_Code], [s].[BillingAddress_Country_FullName], [s].[BillingAddress_AddressLine10], [s].[BillingAddress_AddressLine20], [s].[BillingAddress_ZipCode0], [s].[BillingAddress_Country_Code0], [s].[BillingAddress_Country_FullName0]
    FROM (
        SELECT TOP(@p) [v].[BillingAddress_AddressLine1], [v].[BillingAddress_AddressLine2], [v].[BillingAddress_ZipCode], [v].[BillingAddress_Country_Code], [v].[BillingAddress_Country_FullName], [v0].[BillingAddress_AddressLine1] AS [BillingAddress_AddressLine10], [v0].[BillingAddress_AddressLine2] AS [BillingAddress_AddressLine20], [v0].[BillingAddress_ZipCode] AS [BillingAddress_ZipCode0], [v0].[BillingAddress_Country_Code] AS [BillingAddress_Country_Code0], [v0].[BillingAddress_Country_FullName] AS [BillingAddress_Country_FullName0]
        FROM [ValuedCustomer] AS [v]
        CROSS JOIN [ValuedCustomer] AS [v0]
        ORDER BY [v].[Id], [v0].[Id]
    ) AS [s]
) AS [s0]
""");
    }

    public override async Task Union_of_same_entity_with_nested_complex_type_projected_twice_with_pushdown(bool async)
    {
        await base.Union_of_same_entity_with_nested_complex_type_projected_twice_with_pushdown(async);

        AssertSql(
            """
@p='50'

SELECT TOP(@p) [u].[Id], [u].[Name], [u].[BillingAddress_AddressLine1], [u].[BillingAddress_AddressLine2], [u].[BillingAddress_Tags], [u].[BillingAddress_ZipCode], [u].[BillingAddress_Country_Code], [u].[BillingAddress_Country_FullName], [u].[OptionalAddress_AddressLine1], [u].[OptionalAddress_AddressLine2], [u].[OptionalAddress_Tags], [u].[OptionalAddress_ZipCode], [u].[OptionalAddress_Country_Code], [u].[OptionalAddress_Country_FullName], [u].[ShippingAddress_AddressLine1], [u].[ShippingAddress_AddressLine2], [u].[ShippingAddress_Tags], [u].[ShippingAddress_ZipCode], [u].[ShippingAddress_Country_Code], [u].[ShippingAddress_Country_FullName], [u].[Id0], [u].[Name0], [u].[BillingAddress_AddressLine10], [u].[BillingAddress_AddressLine20], [u].[BillingAddress_Tags0], [u].[BillingAddress_ZipCode0], [u].[BillingAddress_Country_Code0], [u].[BillingAddress_Country_FullName0], [u].[OptionalAddress_AddressLine10], [u].[OptionalAddress_AddressLine20], [u].[OptionalAddress_Tags0], [u].[OptionalAddress_ZipCode0], [u].[OptionalAddress_Country_Code0], [u].[OptionalAddress_Country_FullName0], [u].[ShippingAddress_AddressLine10], [u].[ShippingAddress_AddressLine20], [u].[ShippingAddress_Tags0], [u].[ShippingAddress_ZipCode0], [u].[ShippingAddress_Country_Code0], [u].[ShippingAddress_Country_FullName0]
FROM (
    SELECT [c].[Id], [c].[Name], [c].[BillingAddress_AddressLine1], [c].[BillingAddress_AddressLine2], [c].[BillingAddress_Tags], [c].[BillingAddress_ZipCode], [c].[BillingAddress_Country_Code], [c].[BillingAddress_Country_FullName], [c].[OptionalAddress_AddressLine1], [c].[OptionalAddress_AddressLine2], [c].[OptionalAddress_Tags], [c].[OptionalAddress_ZipCode], [c].[OptionalAddress_Country_Code], [c].[OptionalAddress_Country_FullName], [c].[ShippingAddress_AddressLine1], [c].[ShippingAddress_AddressLine2], [c].[ShippingAddress_Tags], [c].[ShippingAddress_ZipCode], [c].[ShippingAddress_Country_Code], [c].[ShippingAddress_Country_FullName], [c0].[Id] AS [Id0], [c0].[Name] AS [Name0], [c0].[BillingAddress_AddressLine1] AS [BillingAddress_AddressLine10], [c0].[BillingAddress_AddressLine2] AS [BillingAddress_AddressLine20], [c0].[BillingAddress_Tags] AS [BillingAddress_Tags0], [c0].[BillingAddress_ZipCode] AS [BillingAddress_ZipCode0], [c0].[BillingAddress_Country_Code] AS [BillingAddress_Country_Code0], [c0].[BillingAddress_Country_FullName] AS [BillingAddress_Country_FullName0], [c0].[OptionalAddress_AddressLine1] AS [OptionalAddress_AddressLine10], [c0].[OptionalAddress_AddressLine2] AS [OptionalAddress_AddressLine20], [c0].[OptionalAddress_Tags] AS [OptionalAddress_Tags0], [c0].[OptionalAddress_ZipCode] AS [OptionalAddress_ZipCode0], [c0].[OptionalAddress_Country_Code] AS [OptionalAddress_Country_Code0], [c0].[OptionalAddress_Country_FullName] AS [OptionalAddress_Country_FullName0], [c0].[ShippingAddress_AddressLine1] AS [ShippingAddress_AddressLine10], [c0].[ShippingAddress_AddressLine2] AS [ShippingAddress_AddressLine20], [c0].[ShippingAddress_Tags] AS [ShippingAddress_Tags0], [c0].[ShippingAddress_ZipCode] AS [ShippingAddress_ZipCode0], [c0].[ShippingAddress_Country_Code] AS [ShippingAddress_Country_Code0], [c0].[ShippingAddress_Country_FullName] AS [ShippingAddress_Country_FullName0]
    FROM [Customer] AS [c]
    CROSS JOIN [Customer] AS [c0]
    UNION
    SELECT [c1].[Id], [c1].[Name], [c1].[BillingAddress_AddressLine1], [c1].[BillingAddress_AddressLine2], [c1].[BillingAddress_Tags], [c1].[BillingAddress_ZipCode], [c1].[BillingAddress_Country_Code], [c1].[BillingAddress_Country_FullName], [c1].[OptionalAddress_AddressLine1], [c1].[OptionalAddress_AddressLine2], [c1].[OptionalAddress_Tags], [c1].[OptionalAddress_ZipCode], [c1].[OptionalAddress_Country_Code], [c1].[OptionalAddress_Country_FullName], [c1].[ShippingAddress_AddressLine1], [c1].[ShippingAddress_AddressLine2], [c1].[ShippingAddress_Tags], [c1].[ShippingAddress_ZipCode], [c1].[ShippingAddress_Country_Code], [c1].[ShippingAddress_Country_FullName], [c2].[Id] AS [Id0], [c2].[Name] AS [Name0], [c2].[BillingAddress_AddressLine1] AS [BillingAddress_AddressLine10], [c2].[BillingAddress_AddressLine2] AS [BillingAddress_AddressLine20], [c2].[BillingAddress_Tags] AS [BillingAddress_Tags0], [c2].[BillingAddress_ZipCode] AS [BillingAddress_ZipCode0], [c2].[BillingAddress_Country_Code] AS [BillingAddress_Country_Code0], [c2].[BillingAddress_Country_FullName] AS [BillingAddress_Country_FullName0], [c2].[OptionalAddress_AddressLine1] AS [OptionalAddress_AddressLine10], [c2].[OptionalAddress_AddressLine2] AS [OptionalAddress_AddressLine20], [c2].[OptionalAddress_Tags] AS [OptionalAddress_Tags0], [c2].[OptionalAddress_ZipCode] AS [OptionalAddress_ZipCode0], [c2].[OptionalAddress_Country_Code] AS [OptionalAddress_Country_Code0], [c2].[OptionalAddress_Country_FullName] AS [OptionalAddress_Country_FullName0], [c2].[ShippingAddress_AddressLine1] AS [ShippingAddress_AddressLine10], [c2].[ShippingAddress_AddressLine2] AS [ShippingAddress_AddressLine20], [c2].[ShippingAddress_Tags] AS [ShippingAddress_Tags0], [c2].[ShippingAddress_ZipCode] AS [ShippingAddress_ZipCode0], [c2].[ShippingAddress_Country_Code] AS [ShippingAddress_Country_Code0], [c2].[ShippingAddress_Country_FullName] AS [ShippingAddress_Country_FullName0]
    FROM [Customer] AS [c1]
    CROSS JOIN [Customer] AS [c2]
) AS [u]
ORDER BY [u].[Id], [u].[Id0]
""");
    }

    public override async Task Union_of_same_entity_with_nested_complex_type_projected_twice_with_double_pushdown(bool async)
    {
        await base.Union_of_same_entity_with_nested_complex_type_projected_twice_with_double_pushdown(async);

        AssertSql(
            """
@p='50'

SELECT TOP(@p) [u1].[Id], [u1].[Name], [u1].[BillingAddress_AddressLine1], [u1].[BillingAddress_AddressLine2], [u1].[BillingAddress_Tags], [u1].[BillingAddress_ZipCode], [u1].[BillingAddress_Country_Code], [u1].[BillingAddress_Country_FullName], [u1].[OptionalAddress_AddressLine1], [u1].[OptionalAddress_AddressLine2], [u1].[OptionalAddress_Tags], [u1].[OptionalAddress_ZipCode], [u1].[OptionalAddress_Country_Code], [u1].[OptionalAddress_Country_FullName], [u1].[ShippingAddress_AddressLine1], [u1].[ShippingAddress_AddressLine2], [u1].[ShippingAddress_Tags], [u1].[ShippingAddress_ZipCode], [u1].[ShippingAddress_Country_Code], [u1].[ShippingAddress_Country_FullName], [u1].[Id0], [u1].[Name0], [u1].[BillingAddress_AddressLine10], [u1].[BillingAddress_AddressLine20], [u1].[BillingAddress_Tags0], [u1].[BillingAddress_ZipCode0], [u1].[BillingAddress_Country_Code0], [u1].[BillingAddress_Country_FullName0], [u1].[OptionalAddress_AddressLine10], [u1].[OptionalAddress_AddressLine20], [u1].[OptionalAddress_Tags0], [u1].[OptionalAddress_ZipCode0], [u1].[OptionalAddress_Country_Code0], [u1].[OptionalAddress_Country_FullName0], [u1].[ShippingAddress_AddressLine10], [u1].[ShippingAddress_AddressLine20], [u1].[ShippingAddress_Tags0], [u1].[ShippingAddress_ZipCode0], [u1].[ShippingAddress_Country_Code0], [u1].[ShippingAddress_Country_FullName0]
FROM (
    SELECT DISTINCT [u0].[Id], [u0].[Name], [u0].[BillingAddress_AddressLine1], [u0].[BillingAddress_AddressLine2], [u0].[BillingAddress_Tags], [u0].[BillingAddress_ZipCode], [u0].[BillingAddress_Country_Code], [u0].[BillingAddress_Country_FullName], [u0].[OptionalAddress_AddressLine1], [u0].[OptionalAddress_AddressLine2], [u0].[OptionalAddress_Tags], [u0].[OptionalAddress_ZipCode], [u0].[OptionalAddress_Country_Code], [u0].[OptionalAddress_Country_FullName], [u0].[ShippingAddress_AddressLine1], [u0].[ShippingAddress_AddressLine2], [u0].[ShippingAddress_Tags], [u0].[ShippingAddress_ZipCode], [u0].[ShippingAddress_Country_Code], [u0].[ShippingAddress_Country_FullName], [u0].[Id0], [u0].[Name0], [u0].[BillingAddress_AddressLine10], [u0].[BillingAddress_AddressLine20], [u0].[BillingAddress_Tags0], [u0].[BillingAddress_ZipCode0], [u0].[BillingAddress_Country_Code0], [u0].[BillingAddress_Country_FullName0], [u0].[OptionalAddress_AddressLine10], [u0].[OptionalAddress_AddressLine20], [u0].[OptionalAddress_Tags0], [u0].[OptionalAddress_ZipCode0], [u0].[OptionalAddress_Country_Code0], [u0].[OptionalAddress_Country_FullName0], [u0].[ShippingAddress_AddressLine10], [u0].[ShippingAddress_AddressLine20], [u0].[ShippingAddress_Tags0], [u0].[ShippingAddress_ZipCode0], [u0].[ShippingAddress_Country_Code0], [u0].[ShippingAddress_Country_FullName0]
    FROM (
        SELECT TOP(@p) [u].[Id], [u].[Name], [u].[BillingAddress_AddressLine1], [u].[BillingAddress_AddressLine2], [u].[BillingAddress_Tags], [u].[BillingAddress_ZipCode], [u].[BillingAddress_Country_Code], [u].[BillingAddress_Country_FullName], [u].[OptionalAddress_AddressLine1], [u].[OptionalAddress_AddressLine2], [u].[OptionalAddress_Tags], [u].[OptionalAddress_ZipCode], [u].[OptionalAddress_Country_Code], [u].[OptionalAddress_Country_FullName], [u].[ShippingAddress_AddressLine1], [u].[ShippingAddress_AddressLine2], [u].[ShippingAddress_Tags], [u].[ShippingAddress_ZipCode], [u].[ShippingAddress_Country_Code], [u].[ShippingAddress_Country_FullName], [u].[Id0], [u].[Name0], [u].[BillingAddress_AddressLine10], [u].[BillingAddress_AddressLine20], [u].[BillingAddress_Tags0], [u].[BillingAddress_ZipCode0], [u].[BillingAddress_Country_Code0], [u].[BillingAddress_Country_FullName0], [u].[OptionalAddress_AddressLine10], [u].[OptionalAddress_AddressLine20], [u].[OptionalAddress_Tags0], [u].[OptionalAddress_ZipCode0], [u].[OptionalAddress_Country_Code0], [u].[OptionalAddress_Country_FullName0], [u].[ShippingAddress_AddressLine10], [u].[ShippingAddress_AddressLine20], [u].[ShippingAddress_Tags0], [u].[ShippingAddress_ZipCode0], [u].[ShippingAddress_Country_Code0], [u].[ShippingAddress_Country_FullName0]
        FROM (
            SELECT [c].[Id], [c].[Name], [c].[BillingAddress_AddressLine1], [c].[BillingAddress_AddressLine2], [c].[BillingAddress_Tags], [c].[BillingAddress_ZipCode], [c].[BillingAddress_Country_Code], [c].[BillingAddress_Country_FullName], [c].[OptionalAddress_AddressLine1], [c].[OptionalAddress_AddressLine2], [c].[OptionalAddress_Tags], [c].[OptionalAddress_ZipCode], [c].[OptionalAddress_Country_Code], [c].[OptionalAddress_Country_FullName], [c].[ShippingAddress_AddressLine1], [c].[ShippingAddress_AddressLine2], [c].[ShippingAddress_Tags], [c].[ShippingAddress_ZipCode], [c].[ShippingAddress_Country_Code], [c].[ShippingAddress_Country_FullName], [c0].[Id] AS [Id0], [c0].[Name] AS [Name0], [c0].[BillingAddress_AddressLine1] AS [BillingAddress_AddressLine10], [c0].[BillingAddress_AddressLine2] AS [BillingAddress_AddressLine20], [c0].[BillingAddress_Tags] AS [BillingAddress_Tags0], [c0].[BillingAddress_ZipCode] AS [BillingAddress_ZipCode0], [c0].[BillingAddress_Country_Code] AS [BillingAddress_Country_Code0], [c0].[BillingAddress_Country_FullName] AS [BillingAddress_Country_FullName0], [c0].[OptionalAddress_AddressLine1] AS [OptionalAddress_AddressLine10], [c0].[OptionalAddress_AddressLine2] AS [OptionalAddress_AddressLine20], [c0].[OptionalAddress_Tags] AS [OptionalAddress_Tags0], [c0].[OptionalAddress_ZipCode] AS [OptionalAddress_ZipCode0], [c0].[OptionalAddress_Country_Code] AS [OptionalAddress_Country_Code0], [c0].[OptionalAddress_Country_FullName] AS [OptionalAddress_Country_FullName0], [c0].[ShippingAddress_AddressLine1] AS [ShippingAddress_AddressLine10], [c0].[ShippingAddress_AddressLine2] AS [ShippingAddress_AddressLine20], [c0].[ShippingAddress_Tags] AS [ShippingAddress_Tags0], [c0].[ShippingAddress_ZipCode] AS [ShippingAddress_ZipCode0], [c0].[ShippingAddress_Country_Code] AS [ShippingAddress_Country_Code0], [c0].[ShippingAddress_Country_FullName] AS [ShippingAddress_Country_FullName0]
            FROM [Customer] AS [c]
            CROSS JOIN [Customer] AS [c0]
            UNION
            SELECT [c1].[Id], [c1].[Name], [c1].[BillingAddress_AddressLine1], [c1].[BillingAddress_AddressLine2], [c1].[BillingAddress_Tags], [c1].[BillingAddress_ZipCode], [c1].[BillingAddress_Country_Code], [c1].[BillingAddress_Country_FullName], [c1].[OptionalAddress_AddressLine1], [c1].[OptionalAddress_AddressLine2], [c1].[OptionalAddress_Tags], [c1].[OptionalAddress_ZipCode], [c1].[OptionalAddress_Country_Code], [c1].[OptionalAddress_Country_FullName], [c1].[ShippingAddress_AddressLine1], [c1].[ShippingAddress_AddressLine2], [c1].[ShippingAddress_Tags], [c1].[ShippingAddress_ZipCode], [c1].[ShippingAddress_Country_Code], [c1].[ShippingAddress_Country_FullName], [c2].[Id] AS [Id0], [c2].[Name] AS [Name0], [c2].[BillingAddress_AddressLine1] AS [BillingAddress_AddressLine10], [c2].[BillingAddress_AddressLine2] AS [BillingAddress_AddressLine20], [c2].[BillingAddress_Tags] AS [BillingAddress_Tags0], [c2].[BillingAddress_ZipCode] AS [BillingAddress_ZipCode0], [c2].[BillingAddress_Country_Code] AS [BillingAddress_Country_Code0], [c2].[BillingAddress_Country_FullName] AS [BillingAddress_Country_FullName0], [c2].[OptionalAddress_AddressLine1] AS [OptionalAddress_AddressLine10], [c2].[OptionalAddress_AddressLine2] AS [OptionalAddress_AddressLine20], [c2].[OptionalAddress_Tags] AS [OptionalAddress_Tags0], [c2].[OptionalAddress_ZipCode] AS [OptionalAddress_ZipCode0], [c2].[OptionalAddress_Country_Code] AS [OptionalAddress_Country_Code0], [c2].[OptionalAddress_Country_FullName] AS [OptionalAddress_Country_FullName0], [c2].[ShippingAddress_AddressLine1] AS [ShippingAddress_AddressLine10], [c2].[ShippingAddress_AddressLine2] AS [ShippingAddress_AddressLine20], [c2].[ShippingAddress_Tags] AS [ShippingAddress_Tags0], [c2].[ShippingAddress_ZipCode] AS [ShippingAddress_ZipCode0], [c2].[ShippingAddress_Country_Code] AS [ShippingAddress_Country_Code0], [c2].[ShippingAddress_Country_FullName] AS [ShippingAddress_Country_FullName0]
            FROM [Customer] AS [c1]
            CROSS JOIN [Customer] AS [c2]
        ) AS [u]
        ORDER BY [u].[Id], [u].[Id0]
    ) AS [u0]
) AS [u1]
ORDER BY [u1].[Id], [u1].[Id0]
""");
    }

    public override async Task Union_of_same_nested_complex_type_projected_twice_with_pushdown(bool async)
    {
        await base.Union_of_same_nested_complex_type_projected_twice_with_pushdown(async);

        AssertSql(
            """
@p='50'

SELECT TOP(@p) [u].[BillingAddress_AddressLine1], [u].[BillingAddress_AddressLine2], [u].[BillingAddress_Tags], [u].[BillingAddress_ZipCode], [u].[BillingAddress_Country_Code], [u].[BillingAddress_Country_FullName], [u].[BillingAddress_AddressLine10], [u].[BillingAddress_AddressLine20], [u].[BillingAddress_Tags0], [u].[BillingAddress_ZipCode0], [u].[BillingAddress_Country_Code0], [u].[BillingAddress_Country_FullName0]
FROM (
    SELECT [c].[BillingAddress_AddressLine1], [c].[BillingAddress_AddressLine2], [c].[BillingAddress_Tags], [c].[BillingAddress_ZipCode], [c].[BillingAddress_Country_Code], [c].[BillingAddress_Country_FullName], [c0].[BillingAddress_AddressLine1] AS [BillingAddress_AddressLine10], [c0].[BillingAddress_AddressLine2] AS [BillingAddress_AddressLine20], [c0].[BillingAddress_Tags] AS [BillingAddress_Tags0], [c0].[BillingAddress_ZipCode] AS [BillingAddress_ZipCode0], [c0].[BillingAddress_Country_Code] AS [BillingAddress_Country_Code0], [c0].[BillingAddress_Country_FullName] AS [BillingAddress_Country_FullName0]
    FROM [Customer] AS [c]
    CROSS JOIN [Customer] AS [c0]
    UNION
    SELECT [c1].[BillingAddress_AddressLine1], [c1].[BillingAddress_AddressLine2], [c1].[BillingAddress_Tags], [c1].[BillingAddress_ZipCode], [c1].[BillingAddress_Country_Code], [c1].[BillingAddress_Country_FullName], [c2].[BillingAddress_AddressLine1] AS [BillingAddress_AddressLine10], [c2].[BillingAddress_AddressLine2] AS [BillingAddress_AddressLine20], [c2].[BillingAddress_Tags] AS [BillingAddress_Tags0], [c2].[BillingAddress_ZipCode] AS [BillingAddress_ZipCode0], [c2].[BillingAddress_Country_Code] AS [BillingAddress_Country_Code0], [c2].[BillingAddress_Country_FullName] AS [BillingAddress_Country_FullName0]
    FROM [Customer] AS [c1]
    CROSS JOIN [Customer] AS [c2]
) AS [u]
ORDER BY [u].[BillingAddress_ZipCode], [u].[BillingAddress_ZipCode0]
""");
    }

    public override async Task Union_of_same_nested_complex_type_projected_twice_with_double_pushdown(bool async)
    {
        await base.Union_of_same_nested_complex_type_projected_twice_with_double_pushdown(async);

        AssertSql(
            """
@p='50'

SELECT TOP(@p) [u1].[BillingAddress_AddressLine1], [u1].[BillingAddress_AddressLine2], [u1].[BillingAddress_Tags], [u1].[BillingAddress_ZipCode], [u1].[BillingAddress_Country_Code], [u1].[BillingAddress_Country_FullName], [u1].[BillingAddress_AddressLine10], [u1].[BillingAddress_AddressLine20], [u1].[BillingAddress_Tags0], [u1].[BillingAddress_ZipCode0], [u1].[BillingAddress_Country_Code0], [u1].[BillingAddress_Country_FullName0]
FROM (
    SELECT DISTINCT [u0].[BillingAddress_AddressLine1], [u0].[BillingAddress_AddressLine2], [u0].[BillingAddress_Tags], [u0].[BillingAddress_ZipCode], [u0].[BillingAddress_Country_Code], [u0].[BillingAddress_Country_FullName], [u0].[BillingAddress_AddressLine10], [u0].[BillingAddress_AddressLine20], [u0].[BillingAddress_Tags0], [u0].[BillingAddress_ZipCode0], [u0].[BillingAddress_Country_Code0], [u0].[BillingAddress_Country_FullName0]
    FROM (
        SELECT TOP(@p) [u].[BillingAddress_AddressLine1], [u].[BillingAddress_AddressLine2], [u].[BillingAddress_Tags], [u].[BillingAddress_ZipCode], [u].[BillingAddress_Country_Code], [u].[BillingAddress_Country_FullName], [u].[BillingAddress_AddressLine10], [u].[BillingAddress_AddressLine20], [u].[BillingAddress_Tags0], [u].[BillingAddress_ZipCode0], [u].[BillingAddress_Country_Code0], [u].[BillingAddress_Country_FullName0]
        FROM (
            SELECT [c].[BillingAddress_AddressLine1], [c].[BillingAddress_AddressLine2], [c].[BillingAddress_Tags], [c].[BillingAddress_ZipCode], [c].[BillingAddress_Country_Code], [c].[BillingAddress_Country_FullName], [c0].[BillingAddress_AddressLine1] AS [BillingAddress_AddressLine10], [c0].[BillingAddress_AddressLine2] AS [BillingAddress_AddressLine20], [c0].[BillingAddress_Tags] AS [BillingAddress_Tags0], [c0].[BillingAddress_ZipCode] AS [BillingAddress_ZipCode0], [c0].[BillingAddress_Country_Code] AS [BillingAddress_Country_Code0], [c0].[BillingAddress_Country_FullName] AS [BillingAddress_Country_FullName0]
            FROM [Customer] AS [c]
            CROSS JOIN [Customer] AS [c0]
            UNION
            SELECT [c1].[BillingAddress_AddressLine1], [c1].[BillingAddress_AddressLine2], [c1].[BillingAddress_Tags], [c1].[BillingAddress_ZipCode], [c1].[BillingAddress_Country_Code], [c1].[BillingAddress_Country_FullName], [c2].[BillingAddress_AddressLine1] AS [BillingAddress_AddressLine10], [c2].[BillingAddress_AddressLine2] AS [BillingAddress_AddressLine20], [c2].[BillingAddress_Tags] AS [BillingAddress_Tags0], [c2].[BillingAddress_ZipCode] AS [BillingAddress_ZipCode0], [c2].[BillingAddress_Country_Code] AS [BillingAddress_Country_Code0], [c2].[BillingAddress_Country_FullName] AS [BillingAddress_Country_FullName0]
            FROM [Customer] AS [c1]
            CROSS JOIN [Customer] AS [c2]
        ) AS [u]
        ORDER BY [u].[BillingAddress_ZipCode], [u].[BillingAddress_ZipCode0]
    ) AS [u0]
) AS [u1]
ORDER BY [u1].[BillingAddress_ZipCode], [u1].[BillingAddress_ZipCode0]
""");
    }

    public override async Task Same_entity_with_complex_type_projected_twice_with_pushdown_as_part_of_another_projection(bool async)
    {
        await base.Same_entity_with_complex_type_projected_twice_with_pushdown_as_part_of_another_projection(async);

        AssertSql(
            """
SELECT [c].[Id], [s].[Id], [s].[Name], [s].[BillingAddress_AddressLine1], [s].[BillingAddress_AddressLine2], [s].[BillingAddress_Tags], [s].[BillingAddress_ZipCode], [s].[BillingAddress_Country_Code], [s].[BillingAddress_Country_FullName], [s].[OptionalAddress_AddressLine1], [s].[OptionalAddress_AddressLine2], [s].[OptionalAddress_Tags], [s].[OptionalAddress_ZipCode], [s].[OptionalAddress_Country_Code], [s].[OptionalAddress_Country_FullName], [s].[ShippingAddress_AddressLine1], [s].[ShippingAddress_AddressLine2], [s].[ShippingAddress_Tags], [s].[ShippingAddress_ZipCode], [s].[ShippingAddress_Country_Code], [s].[ShippingAddress_Country_FullName], [s].[Id0], [s].[Name0], [s].[BillingAddress_AddressLine10], [s].[BillingAddress_AddressLine20], [s].[BillingAddress_Tags0], [s].[BillingAddress_ZipCode0], [s].[BillingAddress_Country_Code0], [s].[BillingAddress_Country_FullName0], [s].[OptionalAddress_AddressLine10], [s].[OptionalAddress_AddressLine20], [s].[OptionalAddress_Tags0], [s].[OptionalAddress_ZipCode0], [s].[OptionalAddress_Country_Code0], [s].[OptionalAddress_Country_FullName0], [s].[ShippingAddress_AddressLine10], [s].[ShippingAddress_AddressLine20], [s].[ShippingAddress_Tags0], [s].[ShippingAddress_ZipCode0], [s].[ShippingAddress_Country_Code0], [s].[ShippingAddress_Country_FullName0], [s].[c]
FROM [Customer] AS [c]
OUTER APPLY (
    SELECT TOP(1) [c0].[Id], [c0].[Name], [c0].[BillingAddress_AddressLine1], [c0].[BillingAddress_AddressLine2], [c0].[BillingAddress_Tags], [c0].[BillingAddress_ZipCode], [c0].[BillingAddress_Country_Code], [c0].[BillingAddress_Country_FullName], [c0].[OptionalAddress_AddressLine1], [c0].[OptionalAddress_AddressLine2], [c0].[OptionalAddress_Tags], [c0].[OptionalAddress_ZipCode], [c0].[OptionalAddress_Country_Code], [c0].[OptionalAddress_Country_FullName], [c0].[ShippingAddress_AddressLine1], [c0].[ShippingAddress_AddressLine2], [c0].[ShippingAddress_Tags], [c0].[ShippingAddress_ZipCode], [c0].[ShippingAddress_Country_Code], [c0].[ShippingAddress_Country_FullName], [c1].[Id] AS [Id0], [c1].[Name] AS [Name0], [c1].[BillingAddress_AddressLine1] AS [BillingAddress_AddressLine10], [c1].[BillingAddress_AddressLine2] AS [BillingAddress_AddressLine20], [c1].[BillingAddress_Tags] AS [BillingAddress_Tags0], [c1].[BillingAddress_ZipCode] AS [BillingAddress_ZipCode0], [c1].[BillingAddress_Country_Code] AS [BillingAddress_Country_Code0], [c1].[BillingAddress_Country_FullName] AS [BillingAddress_Country_FullName0], [c1].[OptionalAddress_AddressLine1] AS [OptionalAddress_AddressLine10], [c1].[OptionalAddress_AddressLine2] AS [OptionalAddress_AddressLine20], [c1].[OptionalAddress_Tags] AS [OptionalAddress_Tags0], [c1].[OptionalAddress_ZipCode] AS [OptionalAddress_ZipCode0], [c1].[OptionalAddress_Country_Code] AS [OptionalAddress_Country_Code0], [c1].[OptionalAddress_Country_FullName] AS [OptionalAddress_Country_FullName0], [c1].[ShippingAddress_AddressLine1] AS [ShippingAddress_AddressLine10], [c1].[ShippingAddress_AddressLine2] AS [ShippingAddress_AddressLine20], [c1].[ShippingAddress_Tags] AS [ShippingAddress_Tags0], [c1].[ShippingAddress_ZipCode] AS [ShippingAddress_ZipCode0], [c1].[ShippingAddress_Country_Code] AS [ShippingAddress_Country_Code0], [c1].[ShippingAddress_Country_FullName] AS [ShippingAddress_Country_FullName0], 1 AS [c]
    FROM [Customer] AS [c0]
    CROSS JOIN [Customer] AS [c1]
    ORDER BY [c0].[Id], [c1].[Id] DESC
) AS [s]
""");
    }

    public override async Task Same_complex_type_projected_twice_with_pushdown_as_part_of_another_projection(bool async)
    {
        await base.Same_complex_type_projected_twice_with_pushdown_as_part_of_another_projection(async);

        AssertSql(
            """
SELECT [c].[Id], [s].[BillingAddress_AddressLine1], [s].[BillingAddress_AddressLine2], [s].[BillingAddress_Tags], [s].[BillingAddress_ZipCode], [s].[BillingAddress_Country_Code], [s].[BillingAddress_Country_FullName], [s].[BillingAddress_AddressLine10], [s].[BillingAddress_AddressLine20], [s].[BillingAddress_Tags0], [s].[BillingAddress_ZipCode0], [s].[BillingAddress_Country_Code0], [s].[BillingAddress_Country_FullName0], [s].[c]
FROM [Customer] AS [c]
OUTER APPLY (
    SELECT TOP(1) [c0].[BillingAddress_AddressLine1], [c0].[BillingAddress_AddressLine2], [c0].[BillingAddress_Tags], [c0].[BillingAddress_ZipCode], [c0].[BillingAddress_Country_Code], [c0].[BillingAddress_Country_FullName], [c1].[BillingAddress_AddressLine1] AS [BillingAddress_AddressLine10], [c1].[BillingAddress_AddressLine2] AS [BillingAddress_AddressLine20], [c1].[BillingAddress_Tags] AS [BillingAddress_Tags0], [c1].[BillingAddress_ZipCode] AS [BillingAddress_ZipCode0], [c1].[BillingAddress_Country_Code] AS [BillingAddress_Country_Code0], [c1].[BillingAddress_Country_FullName] AS [BillingAddress_Country_FullName0], 1 AS [c]
    FROM [Customer] AS [c0]
    CROSS JOIN [Customer] AS [c1]
    ORDER BY [c0].[Id], [c1].[Id] DESC
) AS [s]
""");
    }

    #region GroupBy

    public override async Task GroupBy_over_property_in_nested_complex_type(bool async)
    {
        await base.GroupBy_over_property_in_nested_complex_type(async);

        AssertSql(
            """
SELECT [c].[ShippingAddress_Country_Code] AS [Code], COUNT(*) AS [Count]
FROM [Customer] AS [c]
GROUP BY [c].[ShippingAddress_Country_Code]
""");
    }

    public override async Task GroupBy_over_complex_type(bool async)
    {
        await base.GroupBy_over_complex_type(async);

        AssertSql(
            """
SELECT [c].[ShippingAddress_AddressLine1], [c].[ShippingAddress_AddressLine2], [c].[ShippingAddress_Tags], [c].[ShippingAddress_ZipCode], [c].[ShippingAddress_Country_Code], [c].[ShippingAddress_Country_FullName], COUNT(*) AS [Count]
FROM [Customer] AS [c]
GROUP BY [c].[ShippingAddress_AddressLine1], [c].[ShippingAddress_AddressLine2], [c].[ShippingAddress_Tags], [c].[ShippingAddress_ZipCode], [c].[ShippingAddress_Country_Code], [c].[ShippingAddress_Country_FullName]
""");
    }

    public override async Task GroupBy_over_nested_complex_type(bool async)
    {
        await base.GroupBy_over_nested_complex_type(async);

        AssertSql(
            """
SELECT [c].[ShippingAddress_Country_Code], [c].[ShippingAddress_Country_FullName], COUNT(*) AS [Count]
FROM [Customer] AS [c]
GROUP BY [c].[ShippingAddress_Country_Code], [c].[ShippingAddress_Country_FullName]
""");
    }

    public override async Task Entity_with_complex_type_with_group_by_and_first(bool async)
    {
        await base.Entity_with_complex_type_with_group_by_and_first(async);

        AssertSql(
            """
SELECT [c0].[Id], [c0].[Name], [c0].[BillingAddress_AddressLine1], [c0].[BillingAddress_AddressLine2], [c0].[BillingAddress_Tags], [c0].[BillingAddress_ZipCode], [c0].[BillingAddress_Country_Code], [c0].[BillingAddress_Country_FullName], [c0].[OptionalAddress_AddressLine1], [c0].[OptionalAddress_AddressLine2], [c0].[OptionalAddress_Tags], [c0].[OptionalAddress_ZipCode], [c0].[OptionalAddress_Country_Code], [c0].[OptionalAddress_Country_FullName], [c0].[ShippingAddress_AddressLine1], [c0].[ShippingAddress_AddressLine2], [c0].[ShippingAddress_Tags], [c0].[ShippingAddress_ZipCode], [c0].[ShippingAddress_Country_Code], [c0].[ShippingAddress_Country_FullName]
FROM (
    SELECT [c].[Id], [c].[Name], [c].[BillingAddress_AddressLine1], [c].[BillingAddress_AddressLine2], [c].[BillingAddress_Tags], [c].[BillingAddress_ZipCode], [c].[BillingAddress_Country_Code], [c].[BillingAddress_Country_FullName], [c].[OptionalAddress_AddressLine1], [c].[OptionalAddress_AddressLine2], [c].[OptionalAddress_Tags], [c].[OptionalAddress_ZipCode], [c].[OptionalAddress_Country_Code], [c].[OptionalAddress_Country_FullName], [c].[ShippingAddress_AddressLine1], [c].[ShippingAddress_AddressLine2], [c].[ShippingAddress_Tags], [c].[ShippingAddress_ZipCode], [c].[ShippingAddress_Country_Code], [c].[ShippingAddress_Country_FullName], ROW_NUMBER() OVER(PARTITION BY [c].[Id] ORDER BY [c].[Id]) AS [row]
    FROM [Customer] AS [c]
) AS [c0]
WHERE [c0].[row] <= 1
""");
    }

    #endregion GroupBy

    public override async Task Projecting_property_of_complex_type_using_left_join_with_pushdown(bool async)
    {
        await base.Projecting_property_of_complex_type_using_left_join_with_pushdown(async);

        AssertSql(
            """
SELECT [c1].[BillingAddress_ZipCode]
FROM [CustomerGroup] AS [c]
LEFT JOIN (
    SELECT [c0].[Id], [c0].[BillingAddress_ZipCode]
    FROM [Customer] AS [c0]
    WHERE [c0].[Id] > 5
) AS [c1] ON [c].[Id] = [c1].[Id]
""");
    }

    public override async Task Projecting_complex_from_optional_navigation_using_conditional(bool async)
    {
        await base.Projecting_complex_from_optional_navigation_using_conditional(async);

        AssertSql(
            """
@p='20'

SELECT [s0].[ShippingAddress_ZipCode]
FROM (
    SELECT DISTINCT [s].[ShippingAddress_AddressLine1], [s].[ShippingAddress_AddressLine2], [s].[ShippingAddress_Tags], [s].[ShippingAddress_ZipCode], [s].[ShippingAddress_Country_Code], [s].[ShippingAddress_Country_FullName]
    FROM (
        SELECT TOP(@p) [c0].[ShippingAddress_AddressLine1], [c0].[ShippingAddress_AddressLine2], [c0].[ShippingAddress_Tags], [c0].[ShippingAddress_ZipCode], [c0].[ShippingAddress_Country_Code], [c0].[ShippingAddress_Country_FullName]
        FROM [CustomerGroup] AS [c]
        LEFT JOIN [Customer] AS [c0] ON [c].[OptionalCustomerId] = [c0].[Id]
        ORDER BY [c0].[ShippingAddress_ZipCode]
    ) AS [s]
) AS [s0]
""");
    }

    public override async Task Project_entity_with_complex_type_pushdown_and_then_left_join(bool async)
    {
        await base.Project_entity_with_complex_type_pushdown_and_then_left_join(async);

        AssertSql(
            """
@p='20'
@p1='30'

SELECT [c3].[BillingAddress_ZipCode] AS [Zip1], [c4].[ShippingAddress_ZipCode] AS [Zip2]
FROM (
    SELECT DISTINCT [c0].[Id], [c0].[Name], [c0].[BillingAddress_AddressLine1], [c0].[BillingAddress_AddressLine2], [c0].[BillingAddress_Tags], [c0].[BillingAddress_ZipCode], [c0].[BillingAddress_Country_Code], [c0].[BillingAddress_Country_FullName], [c0].[OptionalAddress_AddressLine1], [c0].[OptionalAddress_AddressLine2], [c0].[OptionalAddress_Tags], [c0].[OptionalAddress_ZipCode], [c0].[OptionalAddress_Country_Code], [c0].[OptionalAddress_Country_FullName], [c0].[ShippingAddress_AddressLine1], [c0].[ShippingAddress_AddressLine2], [c0].[ShippingAddress_Tags], [c0].[ShippingAddress_ZipCode], [c0].[ShippingAddress_Country_Code], [c0].[ShippingAddress_Country_FullName]
    FROM (
        SELECT TOP(@p) [c].[Id], [c].[Name], [c].[BillingAddress_AddressLine1], [c].[BillingAddress_AddressLine2], [c].[BillingAddress_Tags], [c].[BillingAddress_ZipCode], [c].[BillingAddress_Country_Code], [c].[BillingAddress_Country_FullName], [c].[OptionalAddress_AddressLine1], [c].[OptionalAddress_AddressLine2], [c].[OptionalAddress_Tags], [c].[OptionalAddress_ZipCode], [c].[OptionalAddress_Country_Code], [c].[OptionalAddress_Country_FullName], [c].[ShippingAddress_AddressLine1], [c].[ShippingAddress_AddressLine2], [c].[ShippingAddress_Tags], [c].[ShippingAddress_ZipCode], [c].[ShippingAddress_Country_Code], [c].[ShippingAddress_Country_FullName]
        FROM [Customer] AS [c]
        ORDER BY [c].[Id]
    ) AS [c0]
) AS [c3]
LEFT JOIN (
    SELECT DISTINCT [c2].[Id], [c2].[Name], [c2].[BillingAddress_AddressLine1], [c2].[BillingAddress_AddressLine2], [c2].[BillingAddress_Tags], [c2].[BillingAddress_ZipCode], [c2].[BillingAddress_Country_Code], [c2].[BillingAddress_Country_FullName], [c2].[OptionalAddress_AddressLine1], [c2].[OptionalAddress_AddressLine2], [c2].[OptionalAddress_Tags], [c2].[OptionalAddress_ZipCode], [c2].[OptionalAddress_Country_Code], [c2].[OptionalAddress_Country_FullName], [c2].[ShippingAddress_AddressLine1], [c2].[ShippingAddress_AddressLine2], [c2].[ShippingAddress_Tags], [c2].[ShippingAddress_ZipCode], [c2].[ShippingAddress_Country_Code], [c2].[ShippingAddress_Country_FullName]
    FROM (
        SELECT TOP(@p1) [c1].[Id], [c1].[Name], [c1].[BillingAddress_AddressLine1], [c1].[BillingAddress_AddressLine2], [c1].[BillingAddress_Tags], [c1].[BillingAddress_ZipCode], [c1].[BillingAddress_Country_Code], [c1].[BillingAddress_Country_FullName], [c1].[OptionalAddress_AddressLine1], [c1].[OptionalAddress_AddressLine2], [c1].[OptionalAddress_Tags], [c1].[OptionalAddress_ZipCode], [c1].[OptionalAddress_Country_Code], [c1].[OptionalAddress_Country_FullName], [c1].[ShippingAddress_AddressLine1], [c1].[ShippingAddress_AddressLine2], [c1].[ShippingAddress_Tags], [c1].[ShippingAddress_ZipCode], [c1].[ShippingAddress_Country_Code], [c1].[ShippingAddress_Country_FullName]
        FROM [Customer] AS [c1]
        ORDER BY [c1].[Id] DESC
    ) AS [c2]
) AS [c4] ON [c3].[Id] = [c4].[Id]
""");
    }

    #region Non-shared test resources

    public override async Task Complex_type_equals_parameter_with_nested_types_with_property_of_same_name()
    {
        await base.Complex_type_equals_parameter_with_nested_types_with_property_of_same_name();

        AssertSql(
            """
@entity_equality_container_Id='1' (Nullable = true)
@entity_equality_container_Containee1_Id='2' (Nullable = true)
@entity_equality_container_Containee2_Id='3' (Nullable = true)

SELECT TOP(2) [e].[Id], [e].[ComplexContainer_Id], [e].[ComplexContainer_Containee1_Id], [e].[ComplexContainer_Containee2_Id]
FROM [EntityType] AS [e]
WHERE [e].[ComplexContainer_Id] = @entity_equality_container_Id AND [e].[ComplexContainer_Containee1_Id] = @entity_equality_container_Containee1_Id AND [e].[ComplexContainer_Containee2_Id] = @entity_equality_container_Containee2_Id
""");
    }

    public override async Task Projecting_complex_property_does_not_auto_include_owned_types()
    {
        await base.Projecting_complex_property_does_not_auto_include_owned_types();

        AssertSql(
            """
SELECT [e].[Complex_Name], [e].[Complex_Number]
FROM [EntityType] AS [e]
""");
    }

    #region 36837

    #region 35025

    public override async Task Select_TPC_base_with_ComplexType()
    {
        await base.Select_TPC_base_with_ComplexType();

        AssertSql(
            """
SELECT [t].[Id], [t].[ChildProperty], NULL AS [ChildProperty1], [t].[BaseComplexProperty_PropertyInsideComplexThing], [t].[ChildComplexProperty_PropertyInsideComplexThing], NULL AS [ChildComplexProperty_PropertyInsideComplexThing1], N'TpcChild1' AS [Discriminator]
FROM [TpcChild1] AS [t]
UNION ALL
SELECT [t0].[Id], NULL AS [ChildProperty], [t0].[ChildProperty] AS [ChildProperty1], [t0].[BaseComplexProperty_PropertyInsideComplexThing], NULL AS [ChildComplexProperty_PropertyInsideComplexThing], [t0].[ChildComplexProperty_PropertyInsideComplexThing] AS [ChildComplexProperty_PropertyInsideComplexThing1], N'TpcChild2' AS [Discriminator]
FROM [TpcChild2] AS [t0]
""");
    }

    #endregion 35025

    #region 39814

    public override async Task Select_TPC_base_with_json_complex_property()
    {
        await base.Select_TPC_base_with_json_complex_property();

        AssertSql(
            """
SELECT [u].[Id], [u].[Document], [u].[Documents], [u].[Discriminator]
FROM (
    SELECT [f].[Id], [f].[Document], [f].[Documents], N'First' AS [Discriminator]
    FROM [First] AS [f]
    UNION ALL
    SELECT [s].[Id], [s].[Document], [s].[Documents], N'Second' AS [Discriminator]
    FROM [Second] AS [s]
) AS [u]
ORDER BY [u].[Id]
""");
    }

    #endregion 39814

    #region 34706

    public override async Task Complex_type_on_an_entity_mapped_to_view_and_table()
    {
        await base.Complex_type_on_an_entity_mapped_to_view_and_table();

        AssertSql(
            """
SELECT TOP(2) [b].[Id], [b].[ComplexThing_Prop1], [b].[ComplexThing_Prop2]
FROM [BlogsView] AS [b]
""");
    }

    #endregion 34706

    #region 38077

    public override async Task Complex_property_on_split_entity()
    {
        await base.Complex_property_on_split_entity();

        AssertSql(
            """
SELECT [h].[Id], [h].[CreatedOn], [h0].[IsTestHook], [h0].[Weight], [h].[Number_Parsed], [h].[Number_Raw]
FROM [Hook] AS [h]
INNER JOIN [HookMetadata] AS [h0] ON [h].[Id] = [h0].[HookId]
""");
    }

    #endregion 38077

    [Fact]
    public virtual async Task Complex_type_equality_with_non_default_type_mapping()
    {
        var contextFactory = await InitializeNonSharedTest<Context36837>(
            seed: context =>
            {
                context.AddRange(
                    new Context36837.EntityType { ComplexThing = new Context36837.ComplexThing { DateTime = new DateTime(2020, 1, 1) } });
                return context.SaveChangesAsync();
            });

        await using var context = contextFactory.CreateDbContext();

        var count = await context.Set<Context36837.EntityType>()
            .CountAsync(b => b.ComplexThing == new Context36837.ComplexThing { DateTime = new DateTime(2020, 1, 1, 1, 1, 1, 999, 999) });
        Assert.Equal(0, count);

        AssertSql(
            """
SELECT COUNT(*)
FROM [EntityType] AS [e]
WHERE [e].[ComplexThing_DateTime] = '2020-01-01T01:01:01.999'
""");
    }

    private class Context36837(DbContextOptions options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<EntityType>().ComplexProperty(b => b.ComplexThing);

        public class EntityType
        {
            public int Id { get; set; }
            public ComplexThing ComplexThing { get; set; } = null!;
        }

        public class ComplexThing
        {
            [Column(TypeName = "datetime")] // Non-default type mapping
            public DateTime DateTime { get; set; }
        }
    }

    #endregion 36837


    public override async Task Optional_complex_type_with_discriminator()
    {
        await base.Optional_complex_type_with_discriminator();

        AssertSql(
            """
SELECT TOP(2) [e].[Id], [e].[AllOptionalsComplexType_Discriminator], [e].[AllOptionalsComplexType_OptionalProperty]
FROM [EntityType] AS [e]
WHERE [e].[AllOptionalsComplexType_Discriminator] IS NULL
""",
            //
            """
@p2='3'
@p0='AllOptionalsComplexType' (Size = 4000)
@p1='New thing' (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [EntityType] SET [AllOptionalsComplexType_Discriminator] = @p0, [AllOptionalsComplexType_OptionalProperty] = @p1
OUTPUT 1
WHERE [Id] = @p2;
""",
            //
            """
SELECT [e].[Id], [e].[AllOptionalsComplexType_Discriminator], [e].[AllOptionalsComplexType_OptionalProperty]
FROM [EntityType] AS [e]
""");
    }

    public override async Task Non_optional_complex_type_with_all_nullable_properties()
    {
        await base.Non_optional_complex_type_with_all_nullable_properties();

        AssertSql(
            """
SELECT TOP(2) [e].[Id], [e].[NonOptionalComplexType_NullableDateTime], [e].[NonOptionalComplexType_NullableString]
FROM [EntityType] AS [e]
""");
    }

    public override async Task Non_optional_complex_type_with_all_nullable_properties_via_left_join()
    {
        await base.Non_optional_complex_type_with_all_nullable_properties_via_left_join();

        AssertSql(
            """
SELECT [p0].[Id], [c].[Id], [c].[ParentId], [c].[ComplexType_NullableDateTime], [c].[ComplexType_NullableString]
FROM (
    SELECT TOP(2) [p].[Id]
    FROM [Parent] AS [p]
) AS [p0]
LEFT JOIN [Child] AS [c] ON [p0].[Id] = [c].[ParentId]
ORDER BY [p0].[Id]
""");
    }

    public override async Task Nullable_complex_type_with_discriminator_and_shadow_property()
    {
        await base.Nullable_complex_type_with_discriminator_and_shadow_property();

        AssertSql(
            """
SELECT [e].[Id], [e].[CreatedBy], [e].[Prop_Discriminator], [e].[Prop_OptionalValue]
FROM [EntityType] AS [e]
""");
    }

    public override async Task Nullable_complex_type_with_discriminator_null_to_non_null_roundtrip()
    {
        await base.Nullable_complex_type_with_discriminator_null_to_non_null_roundtrip();
    }

    public override async Task Nullable_complex_type_with_discriminator_non_null_to_null_roundtrip()
    {
        await base.Nullable_complex_type_with_discriminator_non_null_to_null_roundtrip();
    }

    public override async Task Nullable_complex_type_with_discriminator_update_non_null_entity_roundtrip()
    {
        await base.Nullable_complex_type_with_discriminator_update_non_null_entity_roundtrip();
    }

    public override async Task Nullable_complex_type_with_discriminator_set_to_different_value()
    {
        await base.Nullable_complex_type_with_discriminator_set_to_different_value();
    }

    public override async Task Nullable_complex_type_with_discriminator_set_to_null()
    {
        await base.Nullable_complex_type_with_discriminator_set_to_null();
    }

    public override async Task Nested_nullable_complex_type_with_discriminator_null_to_non_null_roundtrip()
    {
        await base.Nested_nullable_complex_type_with_discriminator_null_to_non_null_roundtrip();
    }

    public override async Task Update_entity_with_nullable_complex_type_and_discriminator_does_not_throw()
    {
        await base.Update_entity_with_nullable_complex_type_and_discriminator_does_not_throw();
    }

    public override async Task Can_query_by_complex_type_property_with_index()
    {
        await base.Can_query_by_complex_type_property_with_index();

        AssertSql(
            """
SELECT TOP(2) [p].[Id_Id], [p].[Address_City], [p].[Address_PostalCode]
FROM [Person] AS [p]
WHERE [p].[Address_City] = N'Seattle'
""");
    }

    public override async Task Can_update_entity_with_index_on_complex_type_property()
    {
        await base.Can_update_entity_with_index_on_complex_type_property();

        AssertSql(
            """
SELECT TOP(2) [p].[Id_Id], [p].[Address_City], [p].[Address_PostalCode]
FROM [Person] AS [p]
""",
            //
            """
@p1='1'
@p0='98102' (Nullable = false) (Size = 450)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [Person] SET [Address_PostalCode] = @p0
OUTPUT 1
WHERE [Id_Id] = @p1;
""",
            //
            """
SELECT TOP(2) [p].[Id_Id], [p].[Address_City], [p].[Address_PostalCode]
FROM [Person] AS [p]
""");
    }

    public override async Task Can_delete_entity_with_index_on_complex_type_property()
    {
        await base.Can_delete_entity_with_index_on_complex_type_property();

        AssertSql(
            """
SELECT TOP(2) [p].[Id_Id], [p].[Address_City], [p].[Address_PostalCode]
FROM [Person] AS [p]
""",
            //
            """
@p0='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
DELETE FROM [Person]
OUTPUT 1
WHERE [Id_Id] = @p0;
""",
            //
            """
SELECT COUNT(*)
FROM [Person] AS [p]
""");
    }

    public override async Task Can_query_by_alternate_key_on_complex_type_property()
    {
        await base.Can_query_by_alternate_key_on_complex_type_property();

        AssertSql(
            """
SELECT TOP(2) [p].[Id_Id], [p].[Address_City], [p].[Address_PostalCode]
FROM [Person] AS [p]
WHERE [p].[Address_City] = N'Redmond'
""");
    }

    public override async Task Can_save_batch_swapping_alternate_key_values_on_complex_type_property()
    {
        await base.Can_save_batch_swapping_alternate_key_values_on_complex_type_property();

        AssertSql(
            """
SELECT [p].[Id_Id], [p].[Address_City], [p].[Address_PostalCode]
FROM [Person] AS [p]
ORDER BY [p].[Id_Id]
""",
            //
            """
@p1='1'
@p0='98103' (Nullable = false) (Size = 450)
@p3='2'
@p2='98054' (Nullable = false) (Size = 450)

SET NOCOUNT ON;
UPDATE [Person] SET [Address_PostalCode] = @p0
OUTPUT 1
WHERE [Id_Id] = @p1;
UPDATE [Person] SET [Address_PostalCode] = @p2
OUTPUT 1
WHERE [Id_Id] = @p3;
""",
            //
            """
SELECT [p].[Id_Id], [p].[Address_City], [p].[Address_PostalCode]
FROM [Person] AS [p]
ORDER BY [p].[Id_Id]
""");
    }

    public override async Task Complex_json_collection_inside_left_join_subquery()
    {
        await base.Complex_json_collection_inside_left_join_subquery();

        AssertSql(
            """
SELECT [p].[Id], [p].[ChildId], [c0].[Id], [c0].[IsPublic], [c0].[c]
FROM [Parent] AS [p]
LEFT JOIN (
    SELECT [c].[Id], [c].[IsPublic], [c].[CareNeeds] AS [c]
    FROM [Child] AS [c]
    WHERE [c].[IsPublic] = CAST(1 AS bit)
) AS [c0] ON [p].[ChildId] = [c0].[Id]
""");
    }

    public override async Task Project_json_complex_collection_together_with_collection_navigation()
    {
        await base.Project_json_complex_collection_together_with_collection_navigation();

        AssertSql(
            """
            SELECT TOP(2) [p].[Id], [p].[Items]
            FROM [Parent] AS [p]
            ORDER BY [p].[Id]
            """,
            //
            """
            SELECT [s].[Id], [p3].[Id]
            FROM (
                SELECT TOP(1) [p].[Id]
                FROM [Parent] AS [p]
                ORDER BY [p].[Id]
            ) AS [p3]
            INNER JOIN (
                SELECT [l1].[Id], [p2].[ParentsId]
                FROM [ParentLinks] AS [p2]
                INNER JOIN [Link] AS [l1] ON [p2].[LinksId] = [l1].[Id]
            ) AS [s] ON [p3].[Id] = [s].[ParentsId]
            ORDER BY [p3].[Id]
            """);
    }

    public override async Task Json_complex_property_nested_in_table_split_complex_property()
    {
        await base.Json_complex_property_nested_in_table_split_complex_property();

        AssertSql(
            """
SELECT TOP(2) [o].[Id], [o].[Shipping_Carrier], [o].[Shipping_Address], [o].[Shipping_Customs_Code], [o].[Shipping_Customs_Declaration], [o].[Shipping_Parcels]
FROM [Order] AS [o]
""",
            //
            """
@p0='{"City":"Melbourne","PostCode":"2000"}' (Nullable = false) (Size = 4000)
@p1='{"Contents":"Toys"}' (Nullable = false) (Size = 4000)
@p2='[{"Weight":1.5},{"Weight":3},{"Weight":0.5}]' (Nullable = false) (Size = 4000)
@p4='1'
@p3='Courier' (Nullable = false) (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [Order] SET [Shipping_Address] = @p0, [Shipping_Customs_Declaration] = @p1, [Shipping_Parcels] = @p2, [Shipping_Carrier] = @p3
OUTPUT 1
WHERE [Id] = @p4;
""",
            //
            """
SELECT TOP(2) [o].[Id], [o].[Shipping_Carrier], [o].[Shipping_Address], [o].[Shipping_Customs_Code], [o].[Shipping_Customs_Declaration], [o].[Shipping_Parcels]
FROM [Order] AS [o]
WHERE JSON_VALUE([o].[Shipping_Address], '$.City') = N'Melbourne' AND CAST(JSON_VALUE([o].[Shipping_Parcels], '$[1].Weight') AS float) = 3.0E0 AND JSON_VALUE([o].[Shipping_Customs_Declaration], '$.Contents') = N'Toys'
""");
    }

    public override async Task ExecuteUpdate_json_complex_property_nested_in_table_split_complex_property()
    {
        await base.ExecuteUpdate_json_complex_property_nested_in_table_split_complex_property();

        AssertSql(
            """
@p='Perth' (Size = 4000)
@p1='{"Contents":"Toys"}' (Size = 4000)

SET NOCOUNT OFF;
UPDATE [o]
SET [o].[Shipping_Address] = JSON_MODIFY([o].[Shipping_Address], '$.City', @p),
    [o].[Shipping_Customs_Declaration] = @p1
FROM [Order] AS [o]
""",
            //
            """
SELECT TOP(2) [o].[Id], [o].[Shipping_Carrier], [o].[Shipping_Address], [o].[Shipping_Customs_Code], [o].[Shipping_Customs_Declaration], [o].[Shipping_Parcels]
FROM [Order] AS [o]
""");
    }

    public override async Task Json_complex_property_nested_in_table_split_complex_property_set_through_property()
    {
        await base.Json_complex_property_nested_in_table_split_complex_property_set_through_property();

        AssertSql(
            """
SELECT TOP(2) [o].[Id], [o].[Shipping_Carrier], [o].[Shipping_Address]
FROM [Order] AS [o]
""");
    }

    public override async Task Optional_owned_dependent_identified_by_json_complex_property_nested_in_table_split_complex_property()
    {
        await base.Optional_owned_dependent_identified_by_json_complex_property_nested_in_table_split_complex_property();

        AssertSql(
            """
SELECT [c].[Id], [c].[Billing_Contact_Phone], [c].[Billing_Contact_Address], [c].[Billing_Terms_Days]
FROM [Customer] AS [c]
ORDER BY [c].[Id]
""",
            //
            """
SELECT [c].[Id]
FROM [Customer] AS [c]
WHERE [c].[Billing_Contact_Address] IS NULL
""",
            //
            """
SELECT [c].[Id], [c].[Billing_Contact_Phone], [c].[Billing_Contact_Address], [c].[Billing_Terms_Days]
FROM [Customer] AS [c]
ORDER BY [c].[Id]
""");
    }

    public override async Task Json_complex_properties_nested_in_table_split_struct_complex_property()
    {
        await base.Json_complex_properties_nested_in_table_split_struct_complex_property();

        AssertSql(
            """
SELECT [r].[Id], [r].[Owner_Name], [r].[Owner_Document], [r].[Owner_Items]
FROM [Row] AS [r]
ORDER BY [r].[Id]
""",
            //
            """
SELECT [r].[Id], [r].[Owner_Name], [r].[Owner_Document], [r].[Owner_Items]
FROM [Row] AS [r]
ORDER BY [r].[Id]
""",
            //
            """
SELECT [r].[Owner_Name], [r].[Owner_Document], [r].[Owner_Items]
FROM [Row] AS [r]
ORDER BY [r].[Id]
""",
            //
            """
SELECT [r].[Id], [r].[Owner_Name], [r].[Owner_Document], [r].[Owner_Items]
FROM [Row] AS [r]
ORDER BY [r].[Id]
""",
            //
            """
@p='1'

SELECT TOP(1) [r].[Id], [r].[Owner_Name], JSON_VALUE([r].[Owner_Document], '$.Title'), JSON_VALUE([r].[Owner_Document], '$.Inner.Value')
FROM [Row] AS [r]
WHERE [r].[Id] = @p
""",
            //
            """
@p='2'

SELECT TOP(1) [r].[Id], [r].[Owner_Name], JSON_VALUE([r].[Owner_Document], '$.Title'), JSON_VALUE([r].[Owner_Document], '$.Inner.Value')
FROM [Row] AS [r]
WHERE [r].[Id] = @p
""");
    }

    public override async Task Json_complex_collection_without_setter()
    {
        await base.Json_complex_collection_without_setter();

        AssertSql(
            """
SELECT [r].[Items], [r].[Envelope_Items], [r].[StructEnvelope_Items]
FROM [Row] AS [r]
ORDER BY [r].[Id]
""",
            //
            """
SELECT [r].[Id], [r].[Envelope_Items], [r].[Items], [r].[StructEnvelope_Items]
FROM [Row] AS [r]
ORDER BY [r].[Id]
""",
            //
            """
SELECT [r].[Id], [r].[Envelope_Items], [r].[Items], [r].[StructEnvelope_Items]
FROM [Row] AS [r]
ORDER BY [r].[Id]
""");
    }

    public override async Task Json_struct_nested_in_optional_table_split_complex_property_is_stored_as_null_when_it_is_null()
    {
        await base.Json_struct_nested_in_optional_table_split_complex_property_is_stored_as_null_when_it_is_null();

        AssertSql(
            """
@p0=NULL (Nullable = false) (Size = 4000)
@p1='1'
@p2=NULL (Size = 4000)
@p3='{"Number":0}' (Nullable = false) (Size = 4000)
@p4='2'
@p5='m' (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [Row] ([PayloadJson], [Id], [Outer_Marker])
VALUES (@p0, @p1, @p2),
(@p3, @p4, @p5);
""",
            //
            """
SELECT CASE WHEN "PayloadJson" IS NULL THEN 1 ELSE 0 END AS "Value" FROM "Row" ORDER BY "Id"
""",
            //
            """
SELECT TOP(2) [r].[Id], [r].[Outer_Marker], [r].[PayloadJson]
FROM [Row] AS [r]
WHERE [r].[Id] = 2
""",
            //
            """
@p0=NULL (Nullable = false) (Size = 4000)
@p2='2'
@p1=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [Row] SET [PayloadJson] = @p0, [Outer_Marker] = @p1
OUTPUT 1
WHERE [Id] = @p2;
""",
            //
            """
SELECT CASE WHEN "PayloadJson" IS NULL THEN 1 ELSE 0 END AS "Value" FROM "Row" ORDER BY "Id"
""",
            //
            """
SELECT [r].[Id], [r].[Outer_Marker], [r].[PayloadJson]
FROM [Row] AS [r]
""");
    }

    public override async Task Json_complex_property_nested_in_table_split_complex_property_with_default_name_used_by_another_column()
    {
        await base.Json_complex_property_nested_in_table_split_complex_property_with_default_name_used_by_another_column();

        AssertSql(
            """
SELECT TOP(2) [o].[Id], [o].[Shipping_Address], [o].[Shipping_Address1]
FROM [Order] AS [o]
""");
    }

    public override async Task Table_split_complex_property_identified_by_nested_json_complex_property_projected_over_left_join()
    {
        await base.Table_split_complex_property_identified_by_nested_json_complex_property_projected_over_left_join();

        AssertSql(
            """
SELECT [o1].[c], [o1].[c0]
FROM [Order] AS [o]
LEFT JOIN (
    SELECT [o0].[Id], [o0].[Shipping_Address] AS [c], [o0].[Shipping_Parcels] AS [c0]
    FROM [Order] AS [o0]
    WHERE [o0].[Id] = 1
) AS [o1] ON [o].[Id] = [o1].[Id]
ORDER BY [o].[Id]
""");
    }

    public override async Task Table_split_complex_property_with_nested_json_complex_collection_compared_to_inline_instance()
    {
        await base.Table_split_complex_property_with_nested_json_complex_collection_compared_to_inline_instance();

        AssertSql(
            """
SELECT [o].[Id]
FROM [Order] AS [o]
WHERE [o].[Shipping_Address] = '{"City":"Sydney"}' AND [o].[Shipping_Parcels] = '[{"Weight":2}]'
""");
    }

    public override async Task Table_split_complex_property_with_nested_json_complex_property_with_context_converter_compared_to_inline_instance()
    {
        await base.Table_split_complex_property_with_nested_json_complex_property_with_context_converter_compared_to_inline_instance();

        AssertSql(
            """
SELECT [o].[Id]
FROM [Order] AS [o]
WHERE [o].[Shipping_Carrier] = N'Post' AND [o].[Shipping_Address] = '{"City":"City:Sydney"}'
""");
    }

    public override async Task ExecuteUpdate_json_complex_collection_nested_in_table_split_complex_property()
    {
        await base.ExecuteUpdate_json_complex_collection_nested_in_table_split_complex_property();

        AssertSql(
            """
@p='[]' (Size = 4000)

SET NOCOUNT OFF;
UPDATE [o]
SET [o].[Shipping_Parcels] = @p
FROM [Order] AS [o]
""",
            //
            """
SELECT TOP(2) [o].[Id], [o].[Shipping_Carrier], [o].[Shipping_Address], [o].[Shipping_Customs_Code], [o].[Shipping_Customs_Declaration], [o].[Shipping_Parcels]
FROM [Order] AS [o]
""",
            //
            """
@p='[{"Weight":2}]' (Size = 4000)

SET NOCOUNT OFF;
UPDATE [o]
SET [o].[Shipping_Parcels] = @p
FROM [Order] AS [o]
""",
            //
            """
SELECT TOP(2) [o].[Id], [o].[Shipping_Carrier], [o].[Shipping_Address], [o].[Shipping_Customs_Code], [o].[Shipping_Customs_Declaration], [o].[Shipping_Parcels]
FROM [Order] AS [o]
""");
    }

    public override async Task Change_in_optional_table_split_complex_property_doesnt_overwrite_its_nested_json_complex_property()
    {
        await base.Change_in_optional_table_split_complex_property_doesnt_overwrite_its_nested_json_complex_property();

        AssertSql(
            """
SELECT TOP(2) [r].[Id], [r].[Outer_Marker], [r].[Outer_Document]
FROM [Row] AS [r]
""",
            //
            """
@p='Perth' (Size = 4000)

SET NOCOUNT OFF;
UPDATE [r]
SET [r].[Outer_Document] = JSON_MODIFY([r].[Outer_Document], '$.Value', @p)
FROM [Row] AS [r]
""",
            //
            """
@p1='1'
@p0='Renamed' (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [Row] SET [Outer_Marker] = @p0
OUTPUT 1
WHERE [Id] = @p1;
""",
            //
            """
SELECT TOP(2) [r].[Id], [r].[Outer_Marker], [r].[Outer_Document]
FROM [Row] AS [r]
""");
    }

    public override async Task Optional_table_split_complex_property_identified_by_nested_json_complex_property()
    {
        await base.Optional_table_split_complex_property_identified_by_nested_json_complex_property();

        AssertSql(
            """
SELECT [r].[Id], [r].[Outer_Document]
FROM [Row] AS [r]
ORDER BY [r].[Id]
""",
            //
            """
SELECT [r].[Id]
FROM [Row] AS [r]
WHERE [r].[Outer_Document] IS NULL
""");
    }

    public override async Task Table_split_complex_property_with_optional_sibling_identified_by_nested_json_complex_property_over_left_join()
    {
        await base.Table_split_complex_property_with_optional_sibling_identified_by_nested_json_complex_property_over_left_join();

        AssertSql(
            """
SELECT [r1].[Outer_Annex_Marker], [r1].[c]
FROM [Row] AS [r]
LEFT JOIN (
    SELECT [r0].[Id], [r0].[Outer_Annex_Marker], [r0].[Outer_Document] AS [c]
    FROM [Row] AS [r0]
    WHERE [r0].[Id] = 1
) AS [r1] ON [r].[Id] = [r1].[Id]
ORDER BY [r].[Id]
""",
            //
            """
SELECT [r].[Id]
FROM [Row] AS [r]
LEFT JOIN (
    SELECT [r0].[Id], [r0].[Outer_Annex_Marker], [r0].[Outer_Document] AS [c]
    FROM [Row] AS [r0]
    WHERE [r0].[Id] = 1
) AS [r1] ON [r].[Id] = [r1].[Id]
WHERE [r1].[Outer_Annex_Marker] IS NULL AND [r1].[c] IS NULL
""");
    }

    public override async Task Current_values_of_json_complex_property_nested_in_table_split_complex_property_are_copied_to_object()
    {
        await base.Current_values_of_json_complex_property_nested_in_table_split_complex_property_are_copied_to_object();

        AssertSql();
    }

    public override async Task Optional_complex_property_identified_by_required_property_in_nested_complex_property()
    {
        await base.Optional_complex_property_identified_by_required_property_in_nested_complex_property();

        AssertSql(
            """
SELECT [r].[Id], [r].[Outer_Inner_Value]
FROM [Row] AS [r]
ORDER BY [r].[Id]
""",
            //
            """
SELECT [r].[Id]
FROM [Row] AS [r]
WHERE [r].[Outer_Inner_Payload] IS NULL
""");
    }

    public override async Task Database_values_of_optional_complex_property_identified_by_nested_json_complex_property_with_null_optional_sibling()
    {
        await base.Database_values_of_optional_complex_property_identified_by_nested_json_complex_property_with_null_optional_sibling();

        AssertSql(
            """
SELECT TOP(2) [r].[Id], [r].[Outer_Annex_Value], [r].[Outer_Document]
FROM [Row] AS [r]
""",
            //
            """
@p='1'

SELECT TOP(1) [r].[Id], [r].[Outer_Annex_Value], JSON_VALUE([r].[Outer_Document], '$.Value')
FROM [Row] AS [r]
WHERE [r].[Id] = @p
""",
            //
            """
@p='1'

SELECT TOP(1) [r].[Id], [r].[Outer_Annex_Value], JSON_VALUE([r].[Outer_Document], '$.Value')
FROM [Row] AS [r]
WHERE [r].[Id] = @p
""",
            //
            """
@p='1'

SELECT TOP(1) [r].[Id], [r].[Outer_Annex_Value], JSON_VALUE([r].[Outer_Document], '$.Value')
FROM [Row] AS [r]
WHERE [r].[Id] = @p
""",
            //
            """
@p='1'

SELECT TOP(1) [r].[Id], [r].[Outer_Annex_Value], JSON_VALUE([r].[Outer_Document], '$.Value')
FROM [Row] AS [r]
WHERE [r].[Id] = @p
""");
    }

    public override async Task Optional_dependent_identified_by_required_property_in_complex_property_with_null_nested_json_complex_property()
    {
        await base.Optional_dependent_identified_by_required_property_in_complex_property_with_null_nested_json_complex_property();

        AssertSql(
            """
SELECT [o].[Id], [o1].[Id], [o1].[Contact_Phone], [o1].[c]
FROM [Orders] AS [o]
LEFT JOIN (
    SELECT [o0].[Id], [o0].[Contact_Phone], [o0].[Contact_Address] AS [c]
    FROM [Orders] AS [o0]
    WHERE [o0].[Contact_Phone] IS NOT NULL
) AS [o1] ON [o].[Id] = CASE
    WHEN [o1].[Contact_Phone] IS NOT NULL THEN [o1].[Id]
END
ORDER BY [o].[Id]
""",
            //
            """
SELECT [o].[Id], [o].[Contact_Phone], [o].[Contact_Address]
FROM [Orders] AS [o]
WHERE [o].[Contact_Phone] IS NOT NULL
""",
            //
            """
SELECT [o].[Id]
FROM [Orders] AS [o]
LEFT JOIN (
    SELECT [o0].[Id], [o0].[Contact_Phone]
    FROM [Orders] AS [o0]
    WHERE [o0].[Contact_Phone] IS NOT NULL
) AS [o1] ON [o].[Id] = CASE
    WHEN [o1].[Contact_Phone] IS NOT NULL THEN [o1].[Id]
END
WHERE [o1].[Contact_Phone] IS NULL
""");
    }

    public override async Task Optional_dependent_with_optional_complex_property_containing_nested_json_complex_property()
    {
        await base.Optional_dependent_with_optional_complex_property_containing_nested_json_complex_property();

        AssertSql(
            """
SELECT [o].[Id], [o1].[Id], [o1].[Contact_Phone], [o1].[c]
FROM [Orders] AS [o]
LEFT JOIN (
    SELECT [o0].[Id], [o0].[Contact_Phone], [o0].[Contact_Address] AS [c], [o0].[Contact_Address]
    FROM [Orders] AS [o0]
    WHERE [o0].[Contact_Phone] IS NOT NULL OR [o0].[Contact_Address] IS NOT NULL
) AS [o1] ON [o].[Id] = CASE
    WHEN [o1].[Contact_Phone] IS NOT NULL OR [o1].[Contact_Address] IS NOT NULL THEN [o1].[Id]
END
ORDER BY [o].[Id]
""",
            //
            """
SELECT [o].[Id], [o].[Contact_Phone], [o].[Contact_Address]
FROM [Orders] AS [o]
WHERE [o].[Contact_Phone] IS NOT NULL OR [o].[Contact_Address] IS NOT NULL
""",
            //
            """
SELECT [o].[Id]
FROM [Orders] AS [o]
LEFT JOIN (
    SELECT [o0].[Id], [o0].[Contact_Phone], [o0].[Contact_Address] AS [c], [o0].[Contact_Address]
    FROM [Orders] AS [o0]
    WHERE [o0].[Contact_Phone] IS NOT NULL OR [o0].[Contact_Address] IS NOT NULL
) AS [o1] ON [o].[Id] = CASE
    WHEN [o1].[Contact_Phone] IS NOT NULL OR [o1].[Contact_Address] IS NOT NULL THEN [o1].[Id]
END
WHERE [o1].[Contact_Phone] IS NULL AND [o1].[c] IS NULL
""");
    }

    public override async Task FromSql_with_column_of_complex_property_renamed_for_nested_json_column()
    {
        await base.FromSql_with_column_of_complex_property_renamed_for_nested_json_column();

        AssertSql(
            """
SELECT TOP(2) [m].[Id], [m].[Shipping_Shipping_Carrier], [m].[Shipping_Carrier]
FROM (
    SELECT * FROM "Orders"
) AS [m]
""");
    }

    public override async Task Optional_dependent_sharing_complex_property_column_with_principal()
    {
        await base.Optional_dependent_sharing_complex_property_column_with_principal();

        AssertSql(
            """
SELECT CASE
    WHEN [r].[Note] IS NOT NULL THEN [r].[Id]
END
FROM [Rows] AS [r]
WHERE [r].[Note] IS NOT NULL
""",
            //
            """
SELECT [r].[Id], [r].[Code], [r1].[Id], [r1].[Note], [r1].[Code]
FROM [Rows] AS [r]
LEFT JOIN (
    SELECT [r0].[Id], [r0].[Note], [r0].[Code]
    FROM [Rows] AS [r0]
    WHERE [r0].[Note] IS NOT NULL
) AS [r1] ON [r].[Id] = CASE
    WHEN [r1].[Note] IS NOT NULL THEN [r1].[Id]
END
ORDER BY [r].[Id]
""",
            //
            """
SELECT [r].[Id]
FROM [Rows] AS [r]
LEFT JOIN (
    SELECT [r0].[Id], [r0].[Note], [r0].[Code]
    FROM [Rows] AS [r0]
    WHERE [r0].[Note] IS NOT NULL
) AS [r1] ON [r].[Id] = CASE
    WHEN [r1].[Note] IS NOT NULL THEN [r1].[Id]
END
WHERE [r1].[Code] IS NULL OR [r1].[Note] IS NULL
""",
            //
            """
SELECT [r].[Id]
FROM [Rows] AS [r]
WHERE (
    SELECT TOP(1) [r0].[Note]
    FROM [Rows] AS [r0]
    WHERE [r0].[Note] IS NOT NULL AND [r0].[Id] = [r].[Id]) IS NULL
""",
            //
            """
SELECT [r].[Id]
FROM [Rows] AS [r]
WHERE (
    SELECT TOP(1) [r0].[Note]
    FROM [Rows] AS [r0]
    WHERE [r0].[Note] IS NOT NULL AND [r0].[Id] = [r].[Id]) IS NOT NULL
""");
    }

    public override async Task Current_values_of_json_complex_property_in_optional_table_split_complex_property_are_copied_to_object()
    {
        await base.Current_values_of_json_complex_property_in_optional_table_split_complex_property_are_copied_to_object();

        AssertSql();
    }

    public override async Task Current_values_of_json_complex_collection_in_table_split_complex_property_are_copied_to_object()
    {
        await base.Current_values_of_json_complex_collection_in_table_split_complex_property_are_copied_to_object();

        AssertSql();
    }

    public override async Task Current_values_of_null_json_complex_collection_in_table_split_complex_property_are_copied_to_object()
    {
        await base.Current_values_of_null_json_complex_collection_in_table_split_complex_property_are_copied_to_object();

        AssertSql();
    }

    public override async Task Database_values_copied_with_SetValues_keep_json_complex_collection_they_dont_include()
    {
        await base.Database_values_copied_with_SetValues_keep_json_complex_collection_they_dont_include();

        AssertSql(
            """
SELECT TOP(2) [r].[Id], [r].[Envelope_Items]
FROM [Row] AS [r]
""",
            //
            """
@p='1'

SELECT TOP(1) [r].[Id]
FROM [Row] AS [r]
WHERE [r].[Id] = @p
""");
    }

    public override async Task Current_values_of_nullable_json_struct_in_table_split_complex_property_are_copied_to_object()
    {
        await base.Current_values_of_nullable_json_struct_in_table_split_complex_property_are_copied_to_object();

        AssertSql();
    }

    public override async Task Json_complex_property_nested_in_table_split_complex_property_with_readonly_backing_field()
    {
        await base.Json_complex_property_nested_in_table_split_complex_property_with_readonly_backing_field();

        AssertSql(
            """
SELECT TOP(2) [r].[Id], [r].[Envelope_Document]
FROM [Row] AS [r]
""");
    }

    public override async Task Nested_json_complex_property_with_json_property_names_compared_to_captured_instance()
    {
        await base.Nested_json_complex_property_with_json_property_names_compared_to_captured_instance();

        AssertSql(
            """
@entity_equality_location_Details='{"billingCity":"Kingstown"}' (Size = 4000)

SELECT [c].[Id]
FROM [Customer] AS [c]
WHERE [c].[Billing_Details] = @entity_equality_location_Details
""",
            //
            """
@entity_equality_location_Details='{"shippingCity":"Kingstown"}' (Size = 4000)

SELECT [c].[Id]
FROM [Customer] AS [c]
WHERE [c].[Shipping_Details] = @entity_equality_location_Details
""",
            //
            """
@entity_equality_details='{"billingCity":"Kingstown"}' (Size = 4000)

SELECT [c].[Id]
FROM [Customer] AS [c]
WHERE [c].[Billing_Details] = @entity_equality_details
""",
            //
            """
@entity_equality_details='{"shippingCity":"Kingstown"}' (Size = 4000)

SELECT [c].[Id]
FROM [Customer] AS [c]
WHERE [c].[Shipping_Details] = @entity_equality_details
""");
    }

    public override async Task Table_split_complex_property_with_nested_json_struct_compared_to_captured_instance()
    {
        await base.Table_split_complex_property_with_nested_json_struct_compared_to_captured_instance();

        AssertSql(
            """
SELECT [o].[Id]
FROM [Order] AS [o]
WHERE [o].[Shipping_Address] = '{"City":"Perth"}'
""",
            //
            """
@entity_equality_shipping_Address='{"City":"Perth"}' (Size = 4000)

SELECT [o].[Id]
FROM [Order] AS [o]
WHERE [o].[Shipping_Address] = @entity_equality_shipping_Address
""");
    }

    public override async Task Table_split_complex_property_with_readonly_backing_field_containing_json_complex_property()
    {
        await base.Table_split_complex_property_with_readonly_backing_field_containing_json_complex_property();

        AssertSql(
            """
SELECT TOP(2) [s].[Id], [s].[Shipping_Carrier], [s].[Shipping_Address]
FROM [Shipment] AS [s]
""");
    }

    public override async Task Select_TPC_base_with_json_complex_property_nested_in_table_split_complex_property()
    {
        await base.Select_TPC_base_with_json_complex_property_nested_in_table_split_complex_property();

        AssertSql(
            """
SELECT [u].[Id], [u].[Envelope_Marker], [u].[Envelope_Document], [u].[Envelope_Documents], [u].[Discriminator]
FROM (
    SELECT [f].[Id], [f].[Envelope_Marker], [f].[Envelope_Document], [f].[Envelope_Documents], N'First' AS [Discriminator]
    FROM [First] AS [f]
    UNION ALL
    SELECT [s].[Id], [s].[Envelope_Marker], [s].[Envelope_Document], [s].[Envelope_Documents], N'Second' AS [Discriminator]
    FROM [Second] AS [s]
) AS [u]
ORDER BY [u].[Id]
""");
    }

    public override async Task Json_complex_properties_on_sibling_types_mapped_to_same_column()
    {
        await base.Json_complex_properties_on_sibling_types_mapped_to_same_column();

        AssertSql(
            """
SELECT TOP(2) [a].[Id], [a].[Discriminator], [a].[Name], [a].[Details]
FROM [Animal] AS [a]
WHERE [a].[Discriminator] = N'Cat'
""",
            //
            """
@p0='{"Lives":8}' (Nullable = false) (Size = 4000)
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [Animal] SET [Details] = @p0
OUTPUT 1
WHERE [Id] = @p1;
""",
            //
            """
SELECT [a].[Id], [a].[Discriminator], [a].[Name], [a].[Details], [a].[Details]
FROM [Animal] AS [a]
ORDER BY [a].[Name]
""",
            //
            """
SELECT TOP(2) [a].[Id], [a].[Discriminator], [a].[Name], [a].[Details]
FROM [Animal] AS [a]
WHERE [a].[Discriminator] = N'Dog' AND JSON_VALUE([a].[Details], '$.Breed') = N'Collie'
""");
    }

    public override async Task Json_complex_properties_on_base_and_derived_types_mapped_to_same_column_with_TPT()
    {
        await base.Json_complex_properties_on_base_and_derived_types_mapped_to_same_column_with_TPT();

        AssertSql(
            """
SELECT TOP(2) [a].[Id], [a].[Name], [a].[Details], [d].[Details]
FROM [Animal] AS [a]
INNER JOIN [Dog] AS [d] ON [a].[Id] = [d].[Id]
""",
            //
            """
@p0='{"Weight":31}' (Nullable = false) (Size = 4000)
@p1='1'
@p2='{"Breed":"Border Collie"}' (Nullable = false) (Size = 4000)
@p3='1'

SET NOCOUNT ON;
UPDATE [Animal] SET [Details] = @p0
OUTPUT 1
WHERE [Id] = @p1;
UPDATE [Dog] SET [Details] = @p2
OUTPUT 1
WHERE [Id] = @p3;
""",
            //
            """
SELECT TOP(2) [a].[Id], [a].[Name], [a].[Details], [d].[Details]
FROM [Animal] AS [a]
INNER JOIN [Dog] AS [d] ON [a].[Id] = [d].[Id]
""");
    }

    #endregion Non-shared test resources

    public override async Task Distinct_over_entity_with_key_on_complex_property()
    {
        await base.Distinct_over_entity_with_key_on_complex_property();

        AssertSql(
            """
SELECT [p0].[Id_Id], [p0].[Address_City], [p0].[Address_PostalCode]
FROM (
    SELECT DISTINCT [p].[Id_Id], [p].[Address_City], [p].[Address_PostalCode]
    FROM [Person] AS [p]
) AS [p0]
ORDER BY [p0].[Id_Id]
""");
    }

    public override async Task Union_over_entity_with_key_on_complex_property()
    {
        await base.Union_over_entity_with_key_on_complex_property();

        AssertSql(
            """
SELECT [u].[Id_Id], [u].[Address_City], [u].[Address_PostalCode]
FROM (
    SELECT [p].[Id_Id], [p].[Address_City], [p].[Address_PostalCode]
    FROM [Person] AS [p]
    WHERE [p].[Address_City] = N'Seattle'
    UNION
    SELECT [p0].[Id_Id], [p0].[Address_City], [p0].[Address_PostalCode]
    FROM [Person] AS [p0]
    WHERE [p0].[Address_City] = N'Redmond'
) AS [u]
ORDER BY [u].[Id_Id]
""");
    }

    public override async Task Entity_with_key_on_complex_property_equals_parameter()
    {
        await base.Entity_with_key_on_complex_property_equals_parameter();

        AssertSql(
            """
@entity_equality_person_Id_Id='2' (Nullable = true)

SELECT TOP(2) [p].[Id_Id], [p].[Address_City], [p].[Address_PostalCode]
FROM [Person] AS [p]
WHERE [p].[Id_Id] = @entity_equality_person_Id_Id
""");
    }

    public override async Task Entity_with_key_on_complex_property_in_local_collection()
    {
        await base.Entity_with_key_on_complex_property_in_local_collection();

        AssertSql(
            """
@entity_equality_people_Id1='2'

SELECT TOP(2) [p].[Id_Id], [p].[Address_City], [p].[Address_PostalCode]
FROM [Person] AS [p]
WHERE [p].[Id_Id] = @entity_equality_people_Id1
""");
    }

    [Fact]
    public virtual void Check_all_tests_overridden()
        => TestHelpers.AssertAllMethodsOverridden(GetType());

    private void AssertSql(params string[] expected)
        => Fixture.TestSqlLoggerFactory.AssertBaseline(expected);

    public class ComplexTypeQuerySqlServerFixture : ComplexTypeQueryRelationalFixtureBase
    {
        protected override ITestStoreFactory TestStoreFactory
            => SqlServerTestStoreFactory.Instance;

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            base.ConfigureConventions(configurationBuilder);

            configurationBuilder.Properties<List<string>>().HaveColumnType("nvarchar(max)");
        }
    }
}
