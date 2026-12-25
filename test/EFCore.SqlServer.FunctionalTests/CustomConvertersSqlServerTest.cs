// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

// ReSharper disable InconsistentNaming

namespace Microsoft.EntityFrameworkCore;

[ConditionalClass(typeof(SqlServerTestEnvironment), nameof(SqlServerTestEnvironment.IsNotAzureSql))]
public class CustomConvertersSqlServerTest : CustomConvertersTestBase<CustomConvertersSqlServerTest.CustomConvertersSqlServerFixture>
{
    public CustomConvertersSqlServerTest(CustomConvertersSqlServerFixture fixture)
        : base(fixture)
        => Fixture.TestSqlLoggerFactory.Clear();

    [Fact]
    public override async Task Value_conversion_is_appropriately_used_for_join_condition()
    {
        await base.Value_conversion_is_appropriately_used_for_join_condition();

        AssertSql(
            """
@blogId='1'

SELECT [b].[Url]
FROM [Blog] AS [b]
INNER JOIN [Post] AS [p] ON [b].[BlogId] = [p].[BlogId] AND [b].[IsVisible] = N'Y' AND [b].[BlogId] = @blogId
WHERE [b].[IsVisible] = N'Y'
""");
    }

    [Fact]
    public override async Task Value_conversion_is_appropriately_used_for_left_join_condition()
    {
        await base.Value_conversion_is_appropriately_used_for_left_join_condition();

        AssertSql(
            """
@blogId='1'

SELECT [b].[Url]
FROM [Blog] AS [b]
LEFT JOIN [Post] AS [p] ON [b].[BlogId] = [p].[BlogId] AND [b].[IsVisible] = N'Y' AND [b].[BlogId] = @blogId
WHERE [b].[IsVisible] = N'Y'
""");
    }

    [Fact]
    public override async Task Where_bool_gets_converted_to_equality_when_value_conversion_is_used()
    {
        await base.Where_bool_gets_converted_to_equality_when_value_conversion_is_used();

        AssertSql(
            """
SELECT [b].[BlogId], [b].[Discriminator], [b].[IndexerVisible], [b].[IsVisible], [b].[Url], [b].[RssUrl]
FROM [Blog] AS [b]
WHERE [b].[IsVisible] = N'Y'
""");
    }

    [Fact]
    public override async Task Where_negated_bool_gets_converted_to_equality_when_value_conversion_is_used()
    {
        await base.Where_negated_bool_gets_converted_to_equality_when_value_conversion_is_used();

        AssertSql(
            """
SELECT [b].[BlogId], [b].[Discriminator], [b].[IndexerVisible], [b].[IsVisible], [b].[Url], [b].[RssUrl]
FROM [Blog] AS [b]
WHERE [b].[IsVisible] = N'N'
""");
    }

    public override async Task Where_bool_gets_converted_to_equality_when_value_conversion_is_used_using_EFProperty()
    {
        await base.Where_bool_gets_converted_to_equality_when_value_conversion_is_used_using_EFProperty();

        AssertSql(
            """
SELECT [b].[BlogId], [b].[Discriminator], [b].[IndexerVisible], [b].[IsVisible], [b].[Url], [b].[RssUrl]
FROM [Blog] AS [b]
WHERE [b].[IsVisible] = N'Y'
""");
    }

    public override async Task Where_bool_gets_converted_to_equality_when_value_conversion_is_used_using_indexer()
    {
        await base.Where_bool_gets_converted_to_equality_when_value_conversion_is_used_using_indexer();

        AssertSql(
            """
SELECT [b].[BlogId], [b].[Discriminator], [b].[IndexerVisible], [b].[IsVisible], [b].[Url], [b].[RssUrl]
FROM [Blog] AS [b]
WHERE [b].[IndexerVisible] = N'Nay'
""");
    }

    public override Task Object_to_string_conversion()
        // Return values are not string
        => Task.CompletedTask;

    public override async Task Id_object_as_entity_key()
    {
        await base.Id_object_as_entity_key();

        AssertSql(
            """
SELECT [b].[Id], [b].[Value]
FROM [Book] AS [b]
WHERE [b].[Id] = 1
""");
    }

    public override void Value_conversion_on_enum_collection_contains()
        => Assert.Contains(
            CoreStrings.TranslationFailed("")[47..],
            Assert.Throws<InvalidOperationException>(base.Value_conversion_on_enum_collection_contains).Message);

    [Theory(Skip = "Issue #33206"), InlineData(true), InlineData(false)]
    public virtual Task SqlQuery_with_converted_type_using_model_configuration_builder_works(bool async)
        => Task.CompletedTask;

    public override void Infer_type_mapping_from_in_subquery_to_item()
    {
        base.Infer_type_mapping_from_in_subquery_to_item();

        AssertSql(
            """
SELECT [b].[Id], [b].[Enum16], [b].[Enum32], [b].[Enum64], [b].[Enum8], [b].[EnumS8], [b].[EnumU16], [b].[EnumU32], [b].[EnumU64], [b].[PartitionId], [b].[TestBoolean], [b].[TestByte], [b].[TestCharacter], [b].[TestDateOnly], [b].[TestDateTime], [b].[TestDateTimeOffset], [b].[TestDecimal], [b].[TestDouble], [b].[TestInt16], [b].[TestInt32], [b].[TestInt64], [b].[TestSignedByte], [b].[TestSingle], [b].[TestTimeOnly], [b].[TestTimeSpan], [b].[TestUnsignedInt16], [b].[TestUnsignedInt32], [b].[TestUnsignedInt64]
FROM [BuiltInDataTypes] AS [b]
WHERE N'Yeps' IN (
    SELECT [b0].[TestBoolean]
    FROM [BuiltInDataTypes] AS [b0]
) AND [b].[Id] = 13
""");
    }

    public override async Task Value_converter_in_complex_type_on_owned_reference()
    {
        await base.Value_converter_in_complex_type_on_owned_reference();

        AssertSql(
            """
@p0='[{"Code":"A","Id":30,"Label":"Ten","RelatedIds":[]}]' (Nullable = false) (Size = 4000)
@p3='1'
@p1='3'
@p2='[5,6,7]' (Nullable = false) (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [OwnerWithConvertedTag] SET [Owned_Tags] = @p0, [Owned_Tag_Id] = @p1, [Owned_Tag_RelatedIds] = @p2
OUTPUT 1
WHERE [Id] = @p3;
""",
            //
            """
SELECT TOP(2) [o].[Id], [o].[Owned_Tag_Code], [o].[Owned_Tag_Id], [o].[Owned_Tag_Label], [o].[Owned_Tag_RelatedIds], [o].[Owned_Tags]
FROM [OwnerWithConvertedTag] AS [o]
WHERE [o].[Owned_Tag_Id] = 3
""");
    }

    public override async Task Value_comparer_in_complex_type_on_owned_reference()
    {
        await base.Value_comparer_in_complex_type_on_owned_reference();

        AssertSql(
            """
SELECT TOP(2) [o].[Id], [o].[Owned_Tag_Code], [o].[Owned_Tag_Id], [o].[Owned_Tag_Label], [o].[Owned_Tag_RelatedIds], [o].[Owned_Tags]
FROM [OwnerWithComparedTag] AS [o]
WHERE [o].[Id] = 1
""",
            //
            """
@p1='1'
@p0='5,6,7' (Nullable = false) (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [OwnerWithComparedTag] SET [Owned_Tag_RelatedIds] = @p0
OUTPUT 1
WHERE [Id] = @p1;
""",
            //
            """
SELECT TOP(2) [o].[Id], [o].[Owned_Tag_Code], [o].[Owned_Tag_Id], [o].[Owned_Tag_Label], [o].[Owned_Tag_RelatedIds], [o].[Owned_Tags]
FROM [OwnerWithComparedTag] AS [o]
WHERE [o].[Id] = 1
""");
    }

    [Fact]
    public virtual void Character_arithmetic_with_numeric_converter()
    {
        using var context = CreateContext();

        context.Add(
            new BuiltInDataTypes { Id = 292, TestCharacter = 'a' });

        context.SaveChanges();

        Fixture.TestSqlLoggerFactory.Clear();

        var query = context.Set<BuiltInDataTypes>()
            .Where(e => e.Id == 292 && e.TestCharacter + 1 == 98)
            .Select(b => new { Add = b.TestCharacter + 1, Subtract = b.TestCharacter - 'A' })
            .ToList();

        var actual = Assert.Single(query);
        Assert.Equal(98, actual.Add);
        Assert.Equal(32, actual.Subtract);

        AssertSql(
            """
SELECT [b].[TestCharacter] + 1 AS [Add], [b].[TestCharacter] - 65 AS [Subtract]
FROM [BuiltInDataTypes] AS [b]
WHERE [b].[Id] = 292 AND [b].[TestCharacter] + 1 = 98
""");
    }

    private void AssertSql(params string[] expected)
        => Fixture.TestSqlLoggerFactory.AssertBaseline(expected);

    public class CustomConvertersSqlServerFixture : CustomConvertersFixtureBase
    {
        public override bool StrictEquality
            => true;

        public override bool SupportsAnsi
            => true;

        public override bool SupportsUnicodeToAnsiConversion
            => true;

        public override bool SupportsLargeStringComparisons
            => true;

        protected override ITestStoreFactory TestStoreFactory
            => SqlServerTestStoreFactory.Instance;

        public TestSqlLoggerFactory TestSqlLoggerFactory
            => (TestSqlLoggerFactory)ListLoggerFactory;

        public override bool SupportsBinaryKeys
            => true;

        public override bool SupportsDecimalComparisons
            => true;

        public override DateTime DefaultDateTime
            => new();

        public override bool PreservesDateTimeKind
            => false;

        public override DbContextOptionsBuilder AddOptions(DbContextOptionsBuilder builder)
            => base
                .AddOptions(builder)
                .ConfigureWarnings(c => c.Log(SqlServerEventId.DecimalTypeDefaultWarning));

        protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
        {
            base.OnModelCreating(modelBuilder, context);

            modelBuilder.Entity<BuiltInDataTypes>().Property(e => e.TestBoolean).IsFixedLength();
        }

        // In relational, complex collections are only supported as JSON and must be explicitly configured as such
        protected override void ConfigureTagCollection(ComplexCollectionBuilder<Tag> builder)
            => builder.ToJson();
    }
}
