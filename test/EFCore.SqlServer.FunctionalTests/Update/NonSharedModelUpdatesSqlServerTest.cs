// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Update;

public class NonSharedModelUpdatesSqlServerTest(NonSharedFixture fixture) : NonSharedModelUpdatesTestBase(fixture)
{
    public override async Task Partial_json_update_uses_executing_context(string property, bool async)
    {
        await base.Partial_json_update_uses_executing_context(property, async);

        var parameter = property switch
        {
            "Text" => "@p0='updated:B' (Nullable = false) (Size = 4000)",
            "Flag" => "@p0='True'",
            "Identifier" => "@p0='00000000-0000-0000-0000-00000000000b' (Nullable = false) (Size = 4000)",
            "Values" => """@p0='["updated:B"]' (Nullable = false) (Size = 4000)""",
            _ => throw new ArgumentOutOfRangeException(nameof(property))
        };
        var valueSql = property == "Values" ? "JSON_QUERY(@p0)" : "@p0";

        AssertSql(
            $"""
{parameter}
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [JsonConverterEntity] SET [Document] = JSON_MODIFY([Document], 'strict $.{property}', {valueSql})
OUTPUT 1
WHERE [Id] = @p1;
""",
            //
            """
SELECT TOP(2) [j].[Id], [j].[Document]
FROM [JsonConverterEntity] AS [j]
""",
            //
            """
SELECT TOP(2) [s].[Value]
FROM (
    SELECT [Document] AS [Value] FROM [JsonConverterEntity]
) AS [s]
""");
    }

    public override async Task Custom_JSON_scalar_writer_is_preserved_on_single_property_update(bool async, bool typeMappingDefault)
    {
        await base.Custom_JSON_scalar_writer_is_preserved_on_single_property_update(async, typeMappingDefault);

        AssertSql(
            """
@p0='43' (Nullable = false) (Size = 4000)
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [JsonScalarOwners] SET [Data] = JSON_MODIFY([Data], 'strict $.Number', @p0)
OUTPUT 1
WHERE [Id] = @p1;
""",
            //
            """
@p0='yes' (Nullable = false) (Size = 4000)
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [JsonScalarOwners] SET [Data] = JSON_MODIFY([Data], 'strict $.Enabled', @p0)
OUTPUT 1
WHERE [Id] = @p1;
""",
            //
            """
@p0='1769904000000'
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [JsonScalarOwners] SET [Data] = JSON_MODIFY([Data], 'strict $.Timestamp', @p0)
OUTPUT 1
WHERE [Id] = @p1;
""",
            //
            """
@p0='a"b\c
' (Nullable = false) (Size = 4000)
@p1='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [JsonScalarOwners] SET [Data] = JSON_MODIFY([Data], 'strict $.EscapedText', @p0)
OUTPUT 1
WHERE [Id] = @p1;
""",
            //
            """
SELECT TOP(2) [j].[Id], [j].[Data]
FROM [JsonScalarOwners] AS [j]
""");
    }

    public override async Task Principal_and_dependent_roundtrips_with_cycle_breaking(bool async)
    {
        await base.Principal_and_dependent_roundtrips_with_cycle_breaking(async);

        AssertSql(
            """
@p0='AC South' (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [AuthorsClub] ([Name])
OUTPUT INSERTED.[Id]
VALUES (@p0);
""",
            //
            """
@p1='1'
@p2='Alice' (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [Author] ([AuthorsClubId], [Name])
OUTPUT INSERTED.[Id]
VALUES (@p1, @p2);
""",
            //
            """
@p3='1'
@p4=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [Book] ([AuthorId], [Title])
OUTPUT INSERTED.[Id]
VALUES (@p3, @p4);
""",
            //
            """
SELECT TOP(2) [b].[Id], [b].[AuthorId], [b].[Title], [a].[Id], [a].[AuthorsClubId], [a].[Name]
FROM [Book] AS [b]
INNER JOIN [Author] AS [a] ON [b].[AuthorId] = [a].[Id]
""",
            //
            """
@p0='AC North' (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [AuthorsClub] ([Name])
OUTPUT INSERTED.[Id]
VALUES (@p0);
""",
            //
            """
@p1='2'
@p2='Author of the year 2023' (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [Author] ([AuthorsClubId], [Name])
OUTPUT INSERTED.[Id]
VALUES (@p1, @p2);
""",
            //
            """
@p4='1'
@p3='2'
@p5='1'

SET NOCOUNT ON;
UPDATE [Book] SET [AuthorId] = @p3
OUTPUT 1
WHERE [Id] = @p4;
DELETE FROM [Author]
OUTPUT 1
WHERE [Id] = @p5;
""");
    }

    [Fact] // Issue #29502
    public virtual async Task Bulk_insert_result_set_mapping()
    {
        var contextFactory = await InitializeNonSharedTest<DbContext>(
            onModelCreating: mb =>
            {
                mb.Entity<User>().ToTable("Users");
                mb.Entity<DailyDigest>().ToTable("DailyDigests");
            },
            createTestStore: () => SqlServerTestStore.GetOrCreateWithScriptPath(
                "Issue29502",
                Path.Combine("Update", "Issue29502.sql"),
                shared: false));

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                var digests = await context.Set<User>()
                    .OrderBy(u => u.TimeCreatedUtc)
                    .Take(23)
                    .Select(u => new DailyDigest { User = u })
                    .ToListAsync();

                foreach (var digest in digests)
                {
                    context.Set<DailyDigest>().Add(digest);
                }

                await context.SaveChangesAsync();
            });
    }

    public class User
    {
        public string Id { get; set; } = null!;
        public DateTime TimeCreatedUtc { get; set; }
        public ICollection<DailyDigest> DailyDigests { get; set; } = null!;
    }

    public class DailyDigest
    {
        public int Id { get; set; }
        public User? User { get; set; }
    }

    public override async Task DbUpdateException_Entries_is_correct_with_multiple_inserts(bool async)
    {
        // SQL Server's bulk insert support makes it impossible to populate the entry which caused the exception, since the position
        // used to find the entry is returned as an output column, but the row is never received in case of an exception.
        // Instead we make sure Entries contains all entries.
        var contextFactory =
            await InitializeNonSharedTest<DbContext>(onModelCreating: mb => mb.Entity<Blog>().HasIndex(b => b.Name).IsUnique());

        await ExecuteWithStrategyInTransactionAsync(
            contextFactory,
            async context =>
            {
                context.Add(new Blog { Name = "Blog2" });
                await context.SaveChangesAsync();
            },
            async context =>
            {
                context.Add(new Blog { Name = "Blog1" });
                context.Add(new Blog { Name = "Blog2" });
                context.Add(new Blog { Name = "Blog3" });

                var exception = async
                    ? await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync())
                    : Assert.Throws<DbUpdateException>(() => context.SaveChanges());

                Assert.Collection(
                    exception.Entries.Select(e => (Blog)e.Entity).OrderBy(b => b.Name),
                    b => Assert.Equal("Blog1", b.Name),
                    b => Assert.Equal("Blog2", b.Name),
                    b => Assert.Equal("Blog3", b.Name));
            });

        AssertSql(
            """
@p0='Blog2' (Size = 450)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [Blog] ([Name])
OUTPUT INSERTED.[Id]
VALUES (@p0);
""",
            //
            """
@p0='Blog1' (Size = 450)
@p1='Blog2' (Size = 450)
@p2='Blog3' (Size = 450)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
MERGE [Blog] USING (
VALUES (@p0, 0),
(@p1, 1),
(@p2, 2)) AS i ([Name], _Position) ON 1=0
WHEN NOT MATCHED THEN
INSERT ([Name])
VALUES (i.[Name])
OUTPUT INSERTED.[Id], i._Position;
""");
    }

    private void AssertSql(params string[] expected)
        => TestSqlLoggerFactory.AssertBaseline(expected);

    public override async Task Update_entity_with_not_loaded_property_excludes_column_from_SQL(bool async)
    {
        await base.Update_entity_with_not_loaded_property_excludes_column_from_SQL(async);

        AssertSql(
            """
@p1='1'
@p0='Updated Blog' (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [BlogWithDescription] SET [Name] = @p0
OUTPUT 1
WHERE [Id] = @p1;
""",
            //
            """
SELECT TOP(2) [b].[Id], [b].[Name]
FROM [BlogWithDescription] AS [b]
""",
            //
            """
SELECT TOP(2) [b].[Description]
FROM [BlogWithDescription] AS [b]
WHERE [b].[Description] = N'Original description'
""");
    }

    public override async Task Save_and_query_with_partially_loaded_primitive_collection(bool async)
    {
        await base.Save_and_query_with_partially_loaded_primitive_collection(async);

        AssertSql(
            """
@p1='1'
@p0='Updated Blog' (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [BlogWithTags] SET [Name] = @p0
OUTPUT 1
WHERE [Id] = @p1;
""",
            //
            """
SELECT TOP(2) [b].[Id], [b].[Name]
FROM [BlogWithTags] AS [b]
""");
    }

    public override async Task Query_with_not_auto_loaded_property_tracked(bool async)
    {
        await base.Query_with_not_auto_loaded_property_tracked(async);

        AssertSql(
            """
SELECT TOP(2) [b].[Id], [b].[Name]
FROM [BlogWithDescription] AS [b]
""");
    }

    public override async Task Query_with_not_auto_loaded_property_no_tracking(bool async)
    {
        await base.Query_with_not_auto_loaded_property_no_tracking(async);

        AssertSql(
            """
SELECT TOP(2) [b].[Id], [b].[Name]
FROM [BlogWithDescription] AS [b]
""");
    }

    public override async Task Explicit_select_of_not_auto_loaded_property(bool async)
    {
        await base.Explicit_select_of_not_auto_loaded_property(async);

        AssertSql(
            """
SELECT TOP(2) [b].[Description]
FROM [BlogWithDescription] AS [b]
""");
    }

    public override async Task Where_on_not_auto_loaded_property(bool async)
    {
        await base.Where_on_not_auto_loaded_property(async);

        AssertSql(
            """
SELECT TOP(2) [b].[Id], [b].[Name]
FROM [BlogWithDescription] AS [b]
WHERE [b].[Description] = N'Some description'
""");
    }

    public override async Task Query_with_not_auto_loaded_primitive_collection(bool async)
    {
        await base.Query_with_not_auto_loaded_primitive_collection(async);

        AssertSql(
            """
SELECT TOP(2) [b].[Id], [b].[Name]
FROM [BlogWithTags] AS [b]
""");
    }

    public override async Task Nullable_json_collection_change_is_saved(
        bool async,
        NullableJsonCollectionValue from,
        NullableJsonCollectionValue to,
        bool alsoModifyName)
    {
        await base.Nullable_json_collection_change_is_saved(async, from, to, alsoModifyName);

        if (to == NullableJsonCollectionValue.WithElements)
        {
            AssertSql(
                """
@p0='[]' (Nullable = false) (Size = 4000)
@p1='NullableJsonParent' (Nullable = false) (Size = 34)
@p2='A' (Size = 4000)
@p3='T1' (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [NullableJsonParent] ([InitializedChildren], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1, @p2, @p3);
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""",
                //
                """
@p0='[{"Name":"C1"}]' (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='1'
@p3='T1' (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [NullableJsonParent] SET [Children] = @p0, [InitializedChildren] = @p1
OUTPUT 1
WHERE [Id] = @p2 AND [Token] = @p3;
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""");
        }
        else if (from == NullableJsonCollectionValue.Empty && !alsoModifyName)
        {
            AssertSql(
                """
@p0='[]' (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='NullableJsonParent' (Nullable = false) (Size = 34)
@p3='A' (Size = 4000)
@p4='T1' (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [NullableJsonParent] ([Children], [InitializedChildren], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1, @p2, @p3, @p4);
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""",
                //
                """
@p0=NULL (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='1'
@p3='T1' (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [NullableJsonParent] SET [Children] = @p0, [InitializedChildren] = @p1
OUTPUT 1
WHERE [Id] = @p2 AND [Token] = @p3;
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""");
        }
        else if (from == NullableJsonCollectionValue.Empty)
        {
            AssertSql(
                """
@p0='[]' (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='NullableJsonParent' (Nullable = false) (Size = 34)
@p3='A' (Size = 4000)
@p4='T1' (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [NullableJsonParent] ([Children], [InitializedChildren], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1, @p2, @p3, @p4);
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""",
                //
                """
@p0=NULL (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p3='1'
@p2='B' (Size = 4000)
@p4='T1' (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [NullableJsonParent] SET [Children] = @p0, [InitializedChildren] = @p1, [Name] = @p2
OUTPUT 1
WHERE [Id] = @p3 AND [Token] = @p4;
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""");
        }
        else if (from == NullableJsonCollectionValue.Null && !alsoModifyName)
        {
            AssertSql(
                """
@p0='[]' (Nullable = false) (Size = 4000)
@p1='NullableJsonParent' (Nullable = false) (Size = 34)
@p2='A' (Size = 4000)
@p3='T1' (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [NullableJsonParent] ([InitializedChildren], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1, @p2, @p3);
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""",
                //
                """
@p0='[]' (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='1'
@p3='T1' (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [NullableJsonParent] SET [Children] = @p0, [InitializedChildren] = @p1
OUTPUT 1
WHERE [Id] = @p2 AND [Token] = @p3;
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""");
        }
        else if (from == NullableJsonCollectionValue.Null)
        {
            AssertSql(
                """
@p0='[]' (Nullable = false) (Size = 4000)
@p1='NullableJsonParent' (Nullable = false) (Size = 34)
@p2='A' (Size = 4000)
@p3='T1' (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [NullableJsonParent] ([InitializedChildren], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1, @p2, @p3);
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""",
                //
                """
@p0='[]' (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p3='1'
@p2='B' (Size = 4000)
@p4='T1' (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [NullableJsonParent] SET [Children] = @p0, [InitializedChildren] = @p1, [Name] = @p2
OUTPUT 1
WHERE [Id] = @p3 AND [Token] = @p4;
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""");
        }
        else
        {
            AssertSql(
                """
@p0='[{"Name":"C1"}]' (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='NullableJsonParent' (Nullable = false) (Size = 34)
@p3='A' (Size = 4000)
@p4='T1' (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [NullableJsonParent] ([Children], [InitializedChildren], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1, @p2, @p3, @p4);
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""",
                //
                """
@p0=NULL (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='1'
@p3='T1' (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [NullableJsonParent] SET [Children] = @p0, [InitializedChildren] = @p1
OUTPUT 1
WHERE [Id] = @p2 AND [Token] = @p3;
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""");
        }
    }

    public override async Task Nullable_json_collection_nested_in_a_json_reference_changed_from_empty_to_null_is_saved(
        bool async,
        bool alsoModifyReference)
    {
        await base.Nullable_json_collection_nested_in_a_json_reference_changed_from_empty_to_null_is_saved(async, alsoModifyReference);

        if (alsoModifyReference)
        {
            AssertSql(
                """
@p0='{"Name":"R","Items":[]}' (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='NullableJsonParent' (Nullable = false) (Size = 34)
@p3='A' (Size = 4000)
@p4=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [NullableJsonParent] ([Reference], [InitializedChildren], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1, @p2, @p3, @p4);
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""",
                //
                """
@p0='{"Name":"R2","Items":null}' (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='1'
@p3=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [NullableJsonParent] SET [Reference] = @p0, [InitializedChildren] = @p1
OUTPUT 1
WHERE [Id] = @p2 AND [Token] IS NULL;
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""");
        }
        else
        {
            AssertSql(
                """
@p0='{"Name":"R","Items":[]}' (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='NullableJsonParent' (Nullable = false) (Size = 34)
@p3='A' (Size = 4000)
@p4=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [NullableJsonParent] ([Reference], [InitializedChildren], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1, @p2, @p3, @p4);
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""",
                //
                """
@p0='{"Name":"R","Items":null}' (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='1'
@p3=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [NullableJsonParent] SET [Reference] = @p0, [InitializedChildren] = @p1
OUTPUT 1
WHERE [Id] = @p2 AND [Token] IS NULL;
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""");
        }
    }

    public override async Task Nullable_json_collection_nested_in_a_json_reference_changed_from_null_is_saved(bool async, bool withElements)
    {
        await base.Nullable_json_collection_nested_in_a_json_reference_changed_from_null_is_saved(async, withElements);

        if (withElements)
        {
            AssertSql(
                """
@p0='{"Name":"R","Items":null}' (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='NullableJsonParent' (Nullable = false) (Size = 34)
@p3='A' (Size = 4000)
@p4=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [NullableJsonParent] ([Reference], [InitializedChildren], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1, @p2, @p3, @p4);
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""",
                //
                """
@p0='{"Name":"R","Items":[{"Name":"C1"}]}' (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='1'
@p3=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [NullableJsonParent] SET [Reference] = @p0, [InitializedChildren] = @p1
OUTPUT 1
WHERE [Id] = @p2 AND [Token] IS NULL;
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""");
        }
        else
        {
            AssertSql(
                """
@p0='{"Name":"R","Items":null}' (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='NullableJsonParent' (Nullable = false) (Size = 34)
@p3='A' (Size = 4000)
@p4=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [NullableJsonParent] ([Reference], [InitializedChildren], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1, @p2, @p3, @p4);
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""",
                //
                """
@p0='{"Name":"R","Items":[]}' (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='1'
@p3=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [NullableJsonParent] SET [Reference] = @p0, [InitializedChildren] = @p1
OUTPUT 1
WHERE [Id] = @p2 AND [Token] IS NULL;
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""");
        }
    }

    public override async Task Nullable_json_collection_nested_in_json_collection_elements_changed_from_empty_to_null_is_saved(bool async)
    {
        await base.Nullable_json_collection_nested_in_json_collection_elements_changed_from_empty_to_null_is_saved(async);

        AssertSql(
            """
@p0='[{"Name":"O1","Inner":[]},{"Name":"O2","Inner":[]}]' (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='NullableJsonParent' (Nullable = false) (Size = 34)
@p3='A' (Size = 4000)
@p4=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [NullableJsonParent] ([Outer], [InitializedChildren], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1, @p2, @p3, @p4);
""",
            //
            """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""",
            //
            """
@p0='{"Name":"O1","Inner":null}' (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='1'
@p3=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [NullableJsonParent] SET [Outer] = JSON_MODIFY([Outer], 'strict $[0]', JSON_QUERY(@p0)), [InitializedChildren] = @p1
OUTPUT 1
WHERE [Id] = @p2 AND [Token] IS NULL;
""",
            //
            """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""");
    }

    public override async Task Nullable_json_collection_nested_in_json_collection_elements_changed_from_null_is_saved(
        bool async,
        bool withElements)
    {
        await base.Nullable_json_collection_nested_in_json_collection_elements_changed_from_null_is_saved(async, withElements);

        if (withElements)
        {
            AssertSql(
                """
@p0='[{"Name":"O1","Inner":null},{"Name":"O2","Inner":null}]' (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='NullableJsonParent' (Nullable = false) (Size = 34)
@p3='A' (Size = 4000)
@p4=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [NullableJsonParent] ([Outer], [InitializedChildren], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1, @p2, @p3, @p4);
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""",
                //
                """
@p0='{"Name":"O1","Inner":[{"Name":"C1"}]}' (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='1'
@p3=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [NullableJsonParent] SET [Outer] = JSON_MODIFY([Outer], 'strict $[0]', JSON_QUERY(@p0)), [InitializedChildren] = @p1
OUTPUT 1
WHERE [Id] = @p2 AND [Token] IS NULL;
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""");
        }
        else
        {
            AssertSql(
                """
@p0='[{"Name":"O1","Inner":null},{"Name":"O2","Inner":null}]' (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='NullableJsonParent' (Nullable = false) (Size = 34)
@p3='A' (Size = 4000)
@p4=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [NullableJsonParent] ([Outer], [InitializedChildren], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1, @p2, @p3, @p4);
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""",
                //
                """
@p0='{"Name":"O1","Inner":[]}' (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='1'
@p3=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [NullableJsonParent] SET [Outer] = JSON_MODIFY([Outer], 'strict $[0]', JSON_QUERY(@p0)), [InitializedChildren] = @p1
OUTPUT 1
WHERE [Id] = @p2 AND [Token] IS NULL;
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""");
        }
    }

    public override async Task Nullable_json_collection_declared_on_a_derived_type_changed_to_null_is_saved(bool async)
    {
        await base.Nullable_json_collection_declared_on_a_derived_type_changed_to_null_is_saved(async);

        AssertSql(
            """
@p0='[]' (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='NullableJsonDerivedParent' (Nullable = false) (Size = 34)
@p3='Derived' (Size = 4000)
@p4=NULL (Size = 4000)
@p5='[]' (Nullable = false) (Size = 4000)
@p6='NullableJsonParent' (Nullable = false) (Size = 34)
@p7='Base' (Size = 4000)
@p8=NULL (Size = 4000)

SET NOCOUNT ON;
INSERT INTO [NullableJsonParent] ([InitializedChildren], [DerivedChildren], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1, @p2, @p3, @p4);
INSERT INTO [NullableJsonParent] ([InitializedChildren], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p5, @p6, @p7, @p8);
""",
            //
            """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
WHERE [n].[Discriminator] = N'NullableJsonDerivedParent'
""",
            //
            """
@p0='[]' (Nullable = false) (Size = 4000)
@p1=NULL (Nullable = false) (Size = 4000)
@p2='1'
@p3=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [NullableJsonParent] SET [InitializedChildren] = @p0, [DerivedChildren] = @p1
OUTPUT 1
WHERE [Id] = @p2 AND [Token] IS NULL;
""",
            //
            """
SELECT [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
ORDER BY [n].[Name]
""");
    }

    public override async Task Comparing_a_nullable_json_collection_to_null_compares_the_collection(bool async)
    {
        await base.Comparing_a_nullable_json_collection_to_null_compares_the_collection(async);

        AssertSql(
            """
@p0='[{"Name":null,"Inner":null}]' (Nullable = false) (Size = 4000)
@p1='{"Name":null,"Items":null}' (Nullable = false) (Size = 4000)
@p2='[]' (Nullable = false) (Size = 4000)
@p3='NullableJsonParent' (Nullable = false) (Size = 34)
@p4='Null' (Size = 4000)
@p5=NULL (Size = 4000)
@p6='[{"Name":null,"Inner":[]}]' (Nullable = false) (Size = 4000)
@p7='{"Name":null,"Items":[]}' (Nullable = false) (Size = 4000)
@p8='[]' (Nullable = false) (Size = 4000)
@p9='[]' (Nullable = false) (Size = 4000)
@p10='NullableJsonParent' (Nullable = false) (Size = 34)
@p11='Empty' (Size = 4000)
@p12=NULL (Size = 4000)

SET NOCOUNT ON;
INSERT INTO [NullableJsonParent] ([Outer], [Reference], [InitializedChildren], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1, @p2, @p3, @p4, @p5);
INSERT INTO [NullableJsonParent] ([Outer], [Reference], [Children], [InitializedChildren], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p6, @p7, @p8, @p9, @p10, @p11, @p12);
""",
            //
            """
SELECT [n].[Name]
FROM [NullableJsonParent] AS [n]
WHERE [n].[Children] IS NULL
""",
            //
            """
SELECT [n].[Name]
FROM [NullableJsonParent] AS [n]
WHERE [n].[Children] IS NOT NULL
""",
            //
            """
SELECT [n].[Name]
FROM [NullableJsonParent] AS [n]
WHERE JSON_QUERY([n].[Reference], '$.Items') IS NULL
""",
            //
            """
SELECT [n].[Name]
FROM [NullableJsonParent] AS [n]
WHERE JSON_QUERY([n].[Reference], '$.Items') IS NOT NULL
""",
            //
            """
SELECT [n].[Name]
FROM [NullableJsonParent] AS [n]
WHERE EXISTS (
    SELECT 1
    FROM OPENJSON([n].[Outer], '$') WITH ([Inner] nvarchar(max) '$.Inner' AS JSON) AS [o]
    WHERE [o].[Inner] IS NULL)
""",
            //
            """
SELECT [n].[Name]
FROM [NullableJsonParent] AS [n]
WHERE EXISTS (
    SELECT 1
    FROM OPENJSON([n].[Outer], '$') WITH ([Inner] nvarchar(max) '$.Inner' AS JSON) AS [o]
    WHERE [o].[Inner] IS NOT NULL)
""",
            //
            """
SELECT [n].[Name]
FROM [NullableJsonParent] AS [n]
WHERE [n].[Children] IS NULL
""",
            //
            """
SELECT [n].[Name]
FROM [NullableJsonParent] AS [n]
WHERE [n].[Children] IS NULL
""",
            //
            """
SELECT [n].[Name]
FROM [NullableJsonParent] AS [n]
WHERE [n].[Outer] IS NULL
""",
            //
            """
SELECT CASE
    WHEN [n].[Children] IS NULL THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END
FROM [NullableJsonParent] AS [n]
ORDER BY [n].[Name]
""");
    }

    public override async Task Nullable_json_collection_stored_as_null_or_empty_is_loaded_as_null_or_empty(
        bool async,
        NullableJsonCollectionQuery queryKind)
    {
        await base.Nullable_json_collection_stored_as_null_or_empty_is_loaded_as_null_or_empty(async, queryKind);

        if (queryKind == NullableJsonCollectionQuery.Tracking)
        {
            AssertSql(
                """
@p0='[{"Name":"O1","Inner":null},{"Name":"O2","Inner":[]}]' (Nullable = false) (Size = 4000)
@p1='{"Name":"R1","Items":null}' (Nullable = false) (Size = 4000)
@p2='NullableJsonParent' (Nullable = false) (Size = 34)
@p3='Null' (Size = 4000)
@p4=NULL (Size = 4000)
@p5='{"Name":"R2","Items":[]}' (Nullable = false) (Size = 4000)
@p6='[]' (Nullable = false) (Size = 4000)
@p7='[]' (Nullable = false) (Size = 4000)
@p8='[]' (Nullable = false) (Size = 4000)
@p9='NullableJsonParent' (Nullable = false) (Size = 34)
@p10='Empty' (Size = 4000)
@p11=NULL (Size = 4000)

SET NOCOUNT ON;
INSERT INTO [NullableJsonParent] ([Outer], [Reference], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1, @p2, @p3, @p4);
INSERT INTO [NullableJsonParent] ([Reference], [Children], [InitializedChildren], [Outer], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p5, @p6, @p7, @p8, @p9, @p10, @p11);
""",
                //
                """
SELECT [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
ORDER BY [n].[Name]
""",
                //
                """
SELECT [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
ORDER BY [n].[Name]
""");
        }
        else
        {
            AssertSql(
                """
@p0='[{"Name":"O1","Inner":null},{"Name":"O2","Inner":[]}]' (Nullable = false) (Size = 4000)
@p1='{"Name":"R1","Items":null}' (Nullable = false) (Size = 4000)
@p2='NullableJsonParent' (Nullable = false) (Size = 34)
@p3='Null' (Size = 4000)
@p4=NULL (Size = 4000)
@p5='{"Name":"R2","Items":[]}' (Nullable = false) (Size = 4000)
@p6='[]' (Nullable = false) (Size = 4000)
@p7='[]' (Nullable = false) (Size = 4000)
@p8='[]' (Nullable = false) (Size = 4000)
@p9='NullableJsonParent' (Nullable = false) (Size = 34)
@p10='Empty' (Size = 4000)
@p11=NULL (Size = 4000)

SET NOCOUNT ON;
INSERT INTO [NullableJsonParent] ([Outer], [Reference], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1, @p2, @p3, @p4);
INSERT INTO [NullableJsonParent] ([Reference], [Children], [InitializedChildren], [Outer], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p5, @p6, @p7, @p8, @p9, @p10, @p11);
""",
                //
                """
SELECT [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
ORDER BY [n].[Name]
""");
        }
    }

    // The collection is loaded as empty, but it can't be saved: JSON_MODIFY is used in strict mode, which throws when the property is missing
    // from the document. Issue #33565.
    public override Task Save_changes_after_loading_required_json_collection_missing_from_the_stored_json(bool async)
        => Assert.ThrowsAsync<DbUpdateException>(()
            => base.Save_changes_after_loading_required_json_collection_missing_from_the_stored_json(async));

    // See above. Issue #33565.
    public override Task Querying_again_keeps_items_added_to_required_json_collection_missing_from_the_stored_json(bool async)
        => Assert.ThrowsAsync<DbUpdateException>(()
            => base.Querying_again_keeps_items_added_to_required_json_collection_missing_from_the_stored_json(async));

    public override async Task Nullable_json_collection_missing_from_the_stored_json_is_loaded_as_null(bool async, bool tracking)
    {
        await base.Nullable_json_collection_missing_from_the_stored_json_is_loaded_as_null(async, tracking);

        if (tracking)
        {
            AssertSql(
                """
@p0='[{"Name":"O1","Inner":[]}]' (Nullable = false) (Size = 4000)
@p1='{"Name":"R","Items":[]}' (Nullable = false) (Size = 4000)
@p2='[]' (Nullable = false) (Size = 4000)
@p3='NullableJsonParent' (Nullable = false) (Size = 34)
@p4='A' (Size = 4000)
@p5=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [NullableJsonParent] ([Outer], [Reference], [InitializedChildren], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1, @p2, @p3, @p4, @p5);
""",
                //
                """
UPDATE [NullableJsonParent] SET [Reference] = '{"Name":"R"}'
""",
                //
                """
UPDATE [NullableJsonParent] SET [Outer] = '[{"Name":"O1"}]'
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""",
                //
                """
@p0='[]' (Nullable = false) (Size = 4000)
@p2='1'
@p1='B' (Size = 4000)
@p3=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [NullableJsonParent] SET [InitializedChildren] = @p0, [Name] = @p1
OUTPUT 1
WHERE [Id] = @p2 AND [Token] IS NULL;
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""");
        }
        else
        {
            AssertSql(
                """
@p0='[{"Name":"O1","Inner":[]}]' (Nullable = false) (Size = 4000)
@p1='{"Name":"R","Items":[]}' (Nullable = false) (Size = 4000)
@p2='[]' (Nullable = false) (Size = 4000)
@p3='NullableJsonParent' (Nullable = false) (Size = 34)
@p4='A' (Size = 4000)
@p5=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [NullableJsonParent] ([Outer], [Reference], [InitializedChildren], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1, @p2, @p3, @p4, @p5);
""",
                //
                """
UPDATE [NullableJsonParent] SET [Reference] = '{"Name":"R"}'
""",
                //
                """
UPDATE [NullableJsonParent] SET [Outer] = '[{"Name":"O1"}]'
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""");
        }
    }

    public override async Task Nullable_json_collection_projected_directly_is_loaded_as_null_or_empty(bool async, bool nested)
    {
        await base.Nullable_json_collection_projected_directly_is_loaded_as_null_or_empty(async, nested);

        if (nested)
        {
            AssertSql(
                """
@p0='{"Name":"R1","Items":null}' (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='NullableJsonParent' (Nullable = false) (Size = 34)
@p3='Null' (Size = 4000)
@p4=NULL (Size = 4000)
@p5='{"Name":"R2","Items":[]}' (Nullable = false) (Size = 4000)
@p6='[]' (Nullable = false) (Size = 4000)
@p7='[]' (Nullable = false) (Size = 4000)
@p8='NullableJsonParent' (Nullable = false) (Size = 34)
@p9='Empty' (Size = 4000)
@p10=NULL (Size = 4000)

SET NOCOUNT ON;
INSERT INTO [NullableJsonParent] ([Reference], [InitializedChildren], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1, @p2, @p3, @p4);
INSERT INTO [NullableJsonParent] ([Reference], [Children], [InitializedChildren], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p5, @p6, @p7, @p8, @p9, @p10);
""",
                //
                """
SELECT JSON_QUERY([n].[Reference], '$.Items'), [n].[Id]
FROM [NullableJsonParent] AS [n]
ORDER BY [n].[Name]
""");
        }
        else
        {
            AssertSql(
                """
@p0='{"Name":"R1","Items":null}' (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='NullableJsonParent' (Nullable = false) (Size = 34)
@p3='Null' (Size = 4000)
@p4=NULL (Size = 4000)
@p5='{"Name":"R2","Items":[]}' (Nullable = false) (Size = 4000)
@p6='[]' (Nullable = false) (Size = 4000)
@p7='[]' (Nullable = false) (Size = 4000)
@p8='NullableJsonParent' (Nullable = false) (Size = 34)
@p9='Empty' (Size = 4000)
@p10=NULL (Size = 4000)

SET NOCOUNT ON;
INSERT INTO [NullableJsonParent] ([Reference], [InitializedChildren], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1, @p2, @p3, @p4);
INSERT INTO [NullableJsonParent] ([Reference], [Children], [InitializedChildren], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p5, @p6, @p7, @p8, @p9, @p10);
""",
                //
                """
SELECT [n].[Children], [n].[Id]
FROM [NullableJsonParent] AS [n]
ORDER BY [n].[Name]
""");
        }
    }

    public override async Task Update_of_a_disconnected_entity_saves_the_nullness_of_a_nullable_json_collection(bool async, bool toNull)
    {
        await base.Update_of_a_disconnected_entity_saves_the_nullness_of_a_nullable_json_collection(async, toNull);

        if (toNull)
        {
            AssertSql(
                """
@p0='[]' (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='NullableJsonParent' (Nullable = false) (Size = 34)
@p3='A' (Size = 4000)
@p4=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [NullableJsonParent] ([Children], [InitializedChildren], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1, @p2, @p3, @p4);
""",
                //
                """
@p0=NULL (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2=NULL (Nullable = false) (Size = 4000)
@p5='1'
@p3='A' (Size = 4000)
@p4=NULL (Size = 4000)
@p6=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [NullableJsonParent] SET [Children] = @p0, [InitializedChildren] = @p1, [Outer] = @p2, [Name] = @p3, [Token] = @p4
OUTPUT 1
WHERE [Id] = @p5 AND [Token] IS NULL;
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""");
        }
        else
        {
            AssertSql(
                """
@p0='[]' (Nullable = false) (Size = 4000)
@p1='NullableJsonParent' (Nullable = false) (Size = 34)
@p2='A' (Size = 4000)
@p3=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [NullableJsonParent] ([InitializedChildren], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1, @p2, @p3);
""",
                //
                """
@p0='[]' (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2=NULL (Nullable = false) (Size = 4000)
@p5='1'
@p3='A' (Size = 4000)
@p4=NULL (Size = 4000)
@p6=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [NullableJsonParent] SET [Children] = @p0, [InitializedChildren] = @p1, [Outer] = @p2, [Name] = @p3, [Token] = @p4
OUTPUT 1
WHERE [Id] = @p5 AND [Token] IS NULL;
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""");
        }
    }

    public override async Task Replacing_an_owner_with_the_same_key_saves_the_nullness_of_a_nullable_json_collection(
        bool async,
        bool toNull)
    {
        await base.Replacing_an_owner_with_the_same_key_saves_the_nullness_of_a_nullable_json_collection(async, toNull);

        if (toNull)
        {
            AssertSql(
                """
@p0='[]' (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='NullableJsonParent' (Nullable = false) (Size = 34)
@p3='A' (Size = 4000)
@p4=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [NullableJsonParent] ([Children], [InitializedChildren], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1, @p2, @p3, @p4);
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""",
                //
                """
@p0=NULL (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2=NULL (Nullable = false) (Size = 4000)
@p4='1'
@p3='B' (Size = 4000)
@p5=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [NullableJsonParent] SET [Children] = @p0, [InitializedChildren] = @p1, [Outer] = @p2, [Name] = @p3
OUTPUT 1
WHERE [Id] = @p4 AND [Token] IS NULL;
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""");
        }
        else
        {
            AssertSql(
                """
@p0='[]' (Nullable = false) (Size = 4000)
@p1='NullableJsonParent' (Nullable = false) (Size = 34)
@p2='A' (Size = 4000)
@p3=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [NullableJsonParent] ([InitializedChildren], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1, @p2, @p3);
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""",
                //
                """
@p0='[]' (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2=NULL (Nullable = false) (Size = 4000)
@p4='1'
@p3='B' (Size = 4000)
@p5=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [NullableJsonParent] SET [Children] = @p0, [InitializedChildren] = @p1, [Outer] = @p2, [Name] = @p3
OUTPUT 1
WHERE [Id] = @p4 AND [Token] IS NULL;
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""");
        }
    }

    public override async Task Mixed_changes_of_nullable_json_collections_are_saved_in_one_batch(bool async)
    {
        await base.Mixed_changes_of_nullable_json_collections_are_saved_in_one_batch(async);

        AssertSql(
            """
@p0='[]' (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='NullableJsonParent' (Nullable = false) (Size = 34)
@p3='ToNull' (Size = 4000)
@p4=NULL (Size = 4000)
@p5='[]' (Nullable = false) (Size = 4000)
@p6='NullableJsonParent' (Nullable = false) (Size = 34)
@p7='ToEmpty' (Size = 4000)
@p8=NULL (Size = 4000)
@p9='[]' (Nullable = false) (Size = 4000)
@p10='[]' (Nullable = false) (Size = 4000)
@p11='NullableJsonParent' (Nullable = false) (Size = 34)
@p12='OnlyName' (Size = 4000)
@p13=NULL (Size = 4000)
@p14='[{"Name":"C1"}]' (Nullable = false) (Size = 4000)
@p15='[]' (Nullable = false) (Size = 4000)
@p16='NullableJsonParent' (Nullable = false) (Size = 34)
@p17='Elements' (Size = 4000)
@p18=NULL (Size = 4000)

SET NOCOUNT ON;
INSERT INTO [NullableJsonParent] ([Children], [InitializedChildren], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1, @p2, @p3, @p4);
INSERT INTO [NullableJsonParent] ([InitializedChildren], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p5, @p6, @p7, @p8);
MERGE [NullableJsonParent] USING (
VALUES (@p9, @p10, @p11, @p12, @p13, 0),
(@p14, @p15, @p16, @p17, @p18, 1)) AS i ([Children], [InitializedChildren], [Discriminator], [Name], [Token], _Position) ON 1=0
WHEN NOT MATCHED THEN
INSERT ([Children], [InitializedChildren], [Discriminator], [Name], [Token])
VALUES (i.[Children], i.[InitializedChildren], i.[Discriminator], i.[Name], i.[Token])
OUTPUT INSERTED.[Id], i._Position;
""",
            //
            """
SELECT [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""",
            //
            """
@p0=NULL (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='1'
@p3=NULL (Size = 4000)
@p4='[]' (Nullable = false) (Size = 4000)
@p5='[]' (Nullable = false) (Size = 4000)
@p6='2'
@p7=NULL (Size = 4000)
@p8='[]' (Nullable = false) (Size = 4000)
@p9='[]' (Nullable = false) (Size = 4000)
@p11='3'
@p10='OnlyNameChanged' (Size = 4000)
@p12=NULL (Size = 4000)
@p13='[{"Name":"C1"},{"Name":"C2"}]' (Nullable = false) (Size = 4000)
@p14='[]' (Nullable = false) (Size = 4000)
@p15='4'
@p16=NULL (Size = 4000)

SET NOCOUNT ON;
UPDATE [NullableJsonParent] SET [Children] = @p0, [InitializedChildren] = @p1
OUTPUT 1
WHERE [Id] = @p2 AND [Token] IS NULL;
UPDATE [NullableJsonParent] SET [Children] = @p4, [InitializedChildren] = @p5
OUTPUT 1
WHERE [Id] = @p6 AND [Token] IS NULL;
UPDATE [NullableJsonParent] SET [Children] = @p8, [InitializedChildren] = @p9, [Name] = @p10
OUTPUT 1
WHERE [Id] = @p11 AND [Token] IS NULL;
UPDATE [NullableJsonParent] SET [Children] = @p13, [InitializedChildren] = @p14
OUTPUT 1
WHERE [Id] = @p15 AND [Token] IS NULL;
""",
            //
            """
SELECT [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""");
    }

    public override async Task Querying_a_tracked_entity_does_not_overwrite_a_pending_change_of_a_nullable_json_collection(
        bool async,
        bool toNull,
        bool detectChanges)
    {
        await base.Querying_a_tracked_entity_does_not_overwrite_a_pending_change_of_a_nullable_json_collection(async, toNull, detectChanges);

        if (toNull)
        {
            AssertSql(
                """
@p0='[]' (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='NullableJsonParent' (Nullable = false) (Size = 34)
@p3='A' (Size = 4000)
@p4=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [NullableJsonParent] ([Children], [InitializedChildren], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1, @p2, @p3, @p4);
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""",
                //
                """
@p0=NULL (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='1'
@p3=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [NullableJsonParent] SET [Children] = @p0, [InitializedChildren] = @p1
OUTPUT 1
WHERE [Id] = @p2 AND [Token] IS NULL;
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""");
        }
        else
        {
            AssertSql(
                """
@p0='[]' (Nullable = false) (Size = 4000)
@p1='NullableJsonParent' (Nullable = false) (Size = 34)
@p2='A' (Size = 4000)
@p3=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [NullableJsonParent] ([InitializedChildren], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1, @p2, @p3);
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""",
                //
                """
@p0='[]' (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='1'
@p3=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [NullableJsonParent] SET [Children] = @p0, [InitializedChildren] = @p1
OUTPUT 1
WHERE [Id] = @p2 AND [Token] IS NULL;
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""");
        }
    }

    public override async Task Querying_a_tracked_entity_does_not_overwrite_a_pending_change_of_a_nested_nullable_json_collection(
        bool async,
        bool inReference)
    {
        await base.Querying_a_tracked_entity_does_not_overwrite_a_pending_change_of_a_nested_nullable_json_collection(async, inReference);

        if (inReference)
        {
            AssertSql(
                """
@p0='[{"Name":"O1","Inner":null}]' (Nullable = false) (Size = 4000)
@p1='{"Name":"R","Items":[]}' (Nullable = false) (Size = 4000)
@p2='[]' (Nullable = false) (Size = 4000)
@p3='NullableJsonParent' (Nullable = false) (Size = 34)
@p4='A' (Size = 4000)
@p5=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [NullableJsonParent] ([Outer], [Reference], [InitializedChildren], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1, @p2, @p3, @p4, @p5);
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""",
                //
                """
@p0='{"Name":"R","Items":null}' (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='1'
@p3=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [NullableJsonParent] SET [Reference] = @p0, [InitializedChildren] = @p1
OUTPUT 1
WHERE [Id] = @p2 AND [Token] IS NULL;
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""");
        }
        else
        {
            AssertSql(
                """
@p0='[{"Name":"O1","Inner":null}]' (Nullable = false) (Size = 4000)
@p1='{"Name":"R","Items":[]}' (Nullable = false) (Size = 4000)
@p2='[]' (Nullable = false) (Size = 4000)
@p3='NullableJsonParent' (Nullable = false) (Size = 34)
@p4='A' (Size = 4000)
@p5=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [NullableJsonParent] ([Outer], [Reference], [InitializedChildren], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1, @p2, @p3, @p4, @p5);
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""",
                //
                """
@p0='{"Name":"O1","Inner":[]}' (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='1'
@p3=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [NullableJsonParent] SET [Outer] = JSON_MODIFY([Outer], 'strict $[0]', JSON_QUERY(@p0)), [InitializedChildren] = @p1
OUTPUT 1
WHERE [Id] = @p2 AND [Token] IS NULL;
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""");
        }
    }

    public override async Task Streamed_duplicate_of_a_tracked_entity_does_not_overwrite_a_change_to_a_nullable_json_collection(bool async)
    {
        await base.Streamed_duplicate_of_a_tracked_entity_does_not_overwrite_a_change_to_a_nullable_json_collection(async);

        AssertSql(
            """
@p0='[]' (Nullable = false) (Size = 4000)
@p1='NullableJsonParent' (Nullable = false) (Size = 34)
@p2='A' (Size = 4000)
@p3=NULL (Size = 4000)
@p4='[]' (Nullable = false) (Size = 4000)
@p5='[]' (Nullable = false) (Size = 4000)
@p6='NullableJsonParent' (Nullable = false) (Size = 34)
@p7='B' (Size = 4000)
@p8=NULL (Size = 4000)

SET NOCOUNT ON;
INSERT INTO [NullableJsonParent] ([InitializedChildren], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1, @p2, @p3);
INSERT INTO [NullableJsonParent] ([Children], [InitializedChildren], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p4, @p5, @p6, @p7, @p8);
""",
            //
            """
SELECT [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
CROSS JOIN [NullableJsonParent] AS [n0]
WHERE [n].[Name] = N'A'
""",
            //
            """
@p0='[]' (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='1'
@p3=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [NullableJsonParent] SET [Children] = @p0, [InitializedChildren] = @p1
OUTPUT 1
WHERE [Id] = @p2 AND [Token] IS NULL;
""",
            //
            """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
WHERE [n].[Name] = N'A'
""");
    }

    public override async Task Compiled_query_enumerated_twice_does_not_overwrite_a_pending_change_of_a_nullable_json_collection(bool async)
    {
        await base.Compiled_query_enumerated_twice_does_not_overwrite_a_pending_change_of_a_nullable_json_collection(async);

        AssertSql(
            """
@p0='[]' (Nullable = false) (Size = 4000)
@p1='NullableJsonParent' (Nullable = false) (Size = 34)
@p2='A' (Size = 4000)
@p3=NULL (Size = 4000)
@p4='[]' (Nullable = false) (Size = 4000)
@p5='[]' (Nullable = false) (Size = 4000)
@p6='NullableJsonParent' (Nullable = false) (Size = 34)
@p7='B' (Size = 4000)
@p8=NULL (Size = 4000)

SET NOCOUNT ON;
INSERT INTO [NullableJsonParent] ([InitializedChildren], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1, @p2, @p3);
INSERT INTO [NullableJsonParent] ([Children], [InitializedChildren], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p4, @p5, @p6, @p7, @p8);
""",
            //
            """
SELECT [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
WHERE [n].[Name] = N'A'
""",
            //
            """
SELECT [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
WHERE [n].[Name] = N'A'
""",
            //
            """
@p0='[]' (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='1'
@p3=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [NullableJsonParent] SET [Children] = @p0, [InitializedChildren] = @p1
OUTPUT 1
WHERE [Id] = @p2 AND [Token] IS NULL;
""",
            //
            """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
WHERE [n].[Name] = N'A'
""");
    }

    public override async Task Querying_a_tracked_entity_keeps_a_pending_null_of_a_nullable_json_collection_that_is_stored_with_elements(
        bool async)
    {
        await base.Querying_a_tracked_entity_keeps_a_pending_null_of_a_nullable_json_collection_that_is_stored_with_elements(async);

        AssertSql(
            """
@p0='[{"Name":"C1"},{"Name":"C2"}]' (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='NullableJsonParent' (Nullable = false) (Size = 34)
@p3='A' (Size = 4000)
@p4=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [NullableJsonParent] ([Children], [InitializedChildren], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1, @p2, @p3, @p4);
""",
            //
            """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""",
            //
            """
@p0=NULL (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2=NULL (Nullable = false) (Size = 4000)
@p5='1'
@p3='A' (Size = 4000)
@p4=NULL (Size = 4000)
@p6=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [NullableJsonParent] SET [Children] = @p0, [InitializedChildren] = @p1, [Outer] = @p2, [Name] = @p3, [Token] = @p4
OUTPUT 1
WHERE [Id] = @p5 AND [Token] IS NULL;
""",
            //
            """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""");
    }

    public override async Task Querying_a_tracked_entity_keeps_the_in_memory_nullness_of_a_nullable_json_collection(
        bool async,
        bool inMemoryNull)
    {
        await base.Querying_a_tracked_entity_keeps_the_in_memory_nullness_of_a_nullable_json_collection(async, inMemoryNull);

        if (inMemoryNull)
        {
            AssertSql(
                """
@p0='[]' (Nullable = false) (Size = 4000)
@p1='NullableJsonParent' (Nullable = false) (Size = 34)
@p2='A' (Size = 4000)
@p3=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [NullableJsonParent] ([InitializedChildren], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1, @p2, @p3);
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""",
                //
                """
UPDATE [NullableJsonParent] SET [Children] = '[]'
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""");
        }
        else
        {
            AssertSql(
                """
@p0='[{"Name":"C1"}]' (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='NullableJsonParent' (Nullable = false) (Size = 34)
@p3='A' (Size = 4000)
@p4=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [NullableJsonParent] ([Children], [InitializedChildren], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1, @p2, @p3, @p4);
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""",
                //
                """
UPDATE [NullableJsonParent] SET [Children] = NULL
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""");
        }
    }

    public override async Task Reloading_an_entity_discards_a_pending_change_of_a_nullable_json_collection(bool async, bool toNull)
    {
        await base.Reloading_an_entity_discards_a_pending_change_of_a_nullable_json_collection(async, toNull);

        if (toNull)
        {
            AssertSql(
                """
@p0='[]' (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='NullableJsonParent' (Nullable = false) (Size = 34)
@p3='A' (Size = 4000)
@p4=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [NullableJsonParent] ([Children], [InitializedChildren], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1, @p2, @p3, @p4);
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""",
                //
                """
@p='1'

SELECT TOP(1) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token]
FROM [NullableJsonParent] AS [n]
WHERE [n].[Id] = @p
""");
        }
        else
        {
            AssertSql(
                """
@p0='[]' (Nullable = false) (Size = 4000)
@p1='NullableJsonParent' (Nullable = false) (Size = 34)
@p2='A' (Size = 4000)
@p3=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [NullableJsonParent] ([InitializedChildren], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1, @p2, @p3);
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""",
                //
                """
@p='1'

SELECT TOP(1) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token]
FROM [NullableJsonParent] AS [n]
WHERE [n].[Id] = @p
""");
        }
    }

    public override async Task Database_values_keep_the_nullness_of_an_optional_json_complex_property(bool async, JsonDocumentState state)
    {
        await base.Database_values_keep_the_nullness_of_an_optional_json_complex_property(async, state);

        AssertSql(
            """
@p='1'

SELECT TOP(1) [o].[Id], JSON_VALUE([o].[Document], '$.Title'), CASE
    WHEN [o].[Document] IS NULL THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END
FROM [OptionalJsonDocumentOwner] AS [o]
WHERE [o].[Id] = @p
""");
    }

    public override async Task Reloading_an_entity_keeps_the_nullness_of_an_optional_json_complex_property(
        bool async,
        JsonDocumentState state,
        bool removeDocument)
    {
        await base.Reloading_an_entity_keeps_the_nullness_of_an_optional_json_complex_property(async, state, removeDocument);

        AssertSql(
            """
@p='1'

SELECT TOP(1) [o].[Id], JSON_VALUE([o].[Document], '$.Title'), CASE
    WHEN [o].[Document] IS NULL THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END
FROM [OptionalJsonDocumentOwner] AS [o]
WHERE [o].[Id] = @p
""");
    }

    public override async Task Database_values_create_json_complex_objects_like_a_query(bool async, bool useDelegatingMaterializer)
    {
        await base.Database_values_create_json_complex_objects_like_a_query(async, useDelegatingMaterializer);

        AssertSql(
            """
@p='1'

SELECT TOP(1) [j].[Id], JSON_VALUE([j].[Document], '$.Title'), JSON_VALUE([j].[Payload], '$.Title'), CASE
    WHEN [j].[Document] IS NULL THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END
FROM [JsonComplexObjectsOwner] AS [j]
WHERE [j].[Id] = @p
""");
    }

    public override async Task Database_values_create_complex_objects_only_when_converted_to_an_object(bool async)
    {
        await base.Database_values_create_complex_objects_only_when_converted_to_an_object(async);

        AssertSql(
            """
@p='1'

SELECT TOP(1) [c].[Id], JSON_VALUE([c].[Document], '$.Title'), CASE
    WHEN [c].[Document] IS NULL THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END
FROM [CountedJsonDocumentOwner] AS [c]
WHERE [c].[Id] = @p
""");
    }

    public override async Task Tracking_query_loads_the_discriminators_of_optional_complex_properties(
        bool async,
        bool useDelegatingMaterializer)
    {
        await base.Tracking_query_loads_the_discriminators_of_optional_complex_properties(async, useDelegatingMaterializer);

        AssertSql(
            """
@p0='1'
@p1='TableSplitDetail' (Size = 4000)
@p2='Stored' (Size = 4000)
@p3='TableSplitDetail' (Size = 4000)
@p4='Stored payload' (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [DiscriminatedComplexOwner] ([Id], [OptionalDetail_Discriminator], [OptionalDetail_Value], [Payload_Detail_Discriminator], [Payload_Detail_Value])
VALUES (@p0, @p1, @p2, @p3, @p4);
""",
            //
            """
SELECT TOP(2) [d].[Id], [d].[OptionalDetail_Discriminator], [d].[OptionalDetail_Value], [d].[Payload_Detail_Discriminator], [d].[Payload_Detail_Value]
FROM [DiscriminatedComplexOwner] AS [d]
""",
            //
            """
@p2='1'
@p0=NULL (Size = 4000)
@p1=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [DiscriminatedComplexOwner] SET [OptionalDetail_Discriminator] = @p0, [OptionalDetail_Value] = @p1
OUTPUT 1
WHERE [Id] = @p2;
""",
            //
            """
SELECT TOP(2) [d].[Id], [d].[OptionalDetail_Discriminator], [d].[OptionalDetail_Value], [d].[Payload_Detail_Discriminator], [d].[Payload_Detail_Value]
FROM [DiscriminatedComplexOwner] AS [d]
""");
    }

    public override async Task Property_values_keep_the_complex_objects_created_by_the_materializer(bool async)
    {
        await base.Property_values_keep_the_complex_objects_created_by_the_materializer(async);

        AssertSql(TableSplitComplexOwnerDatabaseValuesSql);
    }

    private const string TableSplitComplexOwnerDatabaseValuesSql = """
@p='1'

SELECT TOP(1) [t].[Id], [t].[ClearedDetail_Discriminator], [t].[ClearedDetail_Value], [t].[Detail_Value], [t].[OptionalDetail_Discriminator], [t].[OptionalDetail_Value], [t].[Payload_Detail_Discriminator], [t].[Payload_Detail_Value], CASE
    WHEN [t].[ClearedDetail_Discriminator] IS NULL THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END, CASE
    WHEN [t].[OptionalDetail_Discriminator] IS NULL THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END, CASE
    WHEN [t].[Payload_Detail_Discriminator] IS NULL THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END
FROM [TableSplitComplexOwner] AS [t]
WHERE [t].[Id] = @p
""";

    public override async Task Reload_restores_json_complex_collections(bool async)
    {
        await base.Reload_restores_json_complex_collections(async);

        AssertSql(
            """
@p0='{"Title":"Document","Tags":[{"Value":"T"}]}' (Nullable = false) (Size = 4000)
@p1='[{"Value":"A"},{"Value":"B"}]' (Nullable = false) (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [JsonCollectionOwner] ([Document], [Items])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1);
""",
            //
            """
SELECT [j].[Id], [j].[Document], [j].[Items]
FROM [JsonCollectionOwner] AS [j]
""",
            //
            """
@p='1'

SELECT TOP(1) [j].[Id], JSON_VALUE([j].[Document], '$.Title'), CASE
    WHEN [j].[Document] IS NULL THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END, JSON_QUERY([j].[Document], '$.Tags'), [j].[Items]
FROM [JsonCollectionOwner] AS [j]
WHERE [j].[Id] = @p
""",
            //
            """
@p='1'

SELECT TOP(1) [j].[Id], JSON_VALUE([j].[Document], '$.Title'), CASE
    WHEN [j].[Document] IS NULL THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END, JSON_QUERY([j].[Document], '$.Tags'), [j].[Items]
FROM [JsonCollectionOwner] AS [j]
WHERE [j].[Id] = @p
""");
    }

    public override async Task Reload_clears_the_original_discriminator_when_an_optional_complex_property_is_removed(
        bool async, bool useValueTypeDiscriminator)
    {
        await base.Reload_clears_the_original_discriminator_when_an_optional_complex_property_is_removed(
            async, useValueTypeDiscriminator);

        AssertSql(
            """
@p='1'

SELECT TOP(1) [d].[Id], [d].[OptionalDetail_Discriminator], [d].[OptionalDetail_Value], CASE
    WHEN [d].[OptionalDetail_Discriminator] IS NULL THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END
FROM [DiscriminatedComplexOwner] AS [d]
WHERE [d].[Id] = @p
""",
            //
            """
SELECT TOP(2) [d].[Id], [d].[OptionalDetail_Discriminator], [d].[OptionalDetail_Value]
FROM [DiscriminatedComplexOwner] AS [d]
""");
    }

    public override async Task Database_values_keep_the_complex_objects_created_by_a_delegating_materializer_source(bool async)
    {
        await base.Database_values_keep_the_complex_objects_created_by_a_delegating_materializer_source(async);

        AssertSql(TableSplitComplexOwnerDatabaseValuesSql);
    }

    public override async Task Json_collection_that_is_not_nullable_or_opted_out_stored_as_null_is_loaded_as_empty_with_initializer(
        bool async)
    {
        await base.Json_collection_that_is_not_nullable_or_opted_out_stored_as_null_is_loaded_as_empty_with_initializer(async);

        AssertSql(
            """
SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [NotNullableJsonParent]
OUTPUT INSERTED.[Id]
DEFAULT VALUES;
""",
            //
            """
SELECT TOP(2) [n].[Id], [n].[Children], [n].[OptedOutChildren], [n].[RequiredChildren]
FROM [NotNullableJsonParent] AS [n]
""");
    }

    public override async Task Json_collection_that_is_opted_out_of_being_nullable_set_to_null_is_not_saved_as_null(bool async)
    {
        await base.Json_collection_that_is_opted_out_of_being_nullable_set_to_null_is_not_saved_as_null(async);

        AssertSql(
            """
@p0='[]' (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='[]' (Nullable = false) (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [NotNullableJsonParent] ([Children], [OptedOutChildren], [RequiredChildren])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1, @p2);
""",
            //
            """
SELECT TOP(2) [n].[Id], [n].[Children], [n].[OptedOutChildren], [n].[RequiredChildren]
FROM [NotNullableJsonParent] AS [n]
""",
            //
            """
SELECT TOP(2) [n].[Id], [n].[Children], [n].[OptedOutChildren], [n].[RequiredChildren]
FROM [NotNullableJsonParent] AS [n]
""");
    }

    public override async Task Nullable_json_collection_with_a_coercing_setter_loaded_as_null_has_no_changes(bool async)
    {
        await base.Nullable_json_collection_with_a_coercing_setter_loaded_as_null_has_no_changes(async);

        AssertSql(
            """
@p0='[]' (Nullable = false) (Size = 4000)
@p1='A' (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [CoercingNullableJsonParent] ([Children], [Name])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1);
""",
            //
            """
UPDATE [CoercingNullableJsonParent] SET [Children] = NULL
""",
            //
            """
SELECT TOP(2) [c].[Id], [c].[Name], [c].[Children]
FROM [CoercingNullableJsonParent] AS [c]
""");
    }

    public override async Task Nullable_json_collection_with_an_inverse_owner_navigation_stored_as_null_is_loaded_as_null(
        bool async,
        NullableJsonCollectionQuery queryKind)
    {
        await base.Nullable_json_collection_with_an_inverse_owner_navigation_stored_as_null_is_loaded_as_null(async, queryKind);

        AssertSql(
            """
@p0='[{"Name":"O2","Inner":[{"Name":"I1"}]}]' (Nullable = false) (Size = 4000)
@p1='[{"Name":"C1"}]' (Nullable = false) (Size = 4000)
@p2='Elements' (Size = 4000)
@p3='[{"Name":"O1","Inner":null}]' (Nullable = false) (Size = 4000)
@p4='Null' (Size = 4000)

SET NOCOUNT ON;
INSERT INTO [JsonOwnerParent] ([Outer], [Children], [Name])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1, @p2);
INSERT INTO [JsonOwnerParent] ([Outer], [Name])
OUTPUT INSERTED.[Id]
VALUES (@p3, @p4);
""",
            //
            """
SELECT [j].[Id], [j].[Name], [j].[Children], [j].[Outer]
FROM [JsonOwnerParent] AS [j]
ORDER BY [j].[Name]
""");
    }

    public override async Task Nullable_json_collection_of_an_owner_loaded_from_several_rows_is_not_changed_by_the_later_rows(
        bool async,
        bool splitQuery)
    {
        await base.Nullable_json_collection_of_an_owner_loaded_from_several_rows_is_not_changed_by_the_later_rows(async, splitQuery);

        if (splitQuery)
        {
            AssertSql(
                """
@p0='Null' (Size = 4000)
@p1='[{"Name":"C1"}]' (Nullable = false) (Size = 4000)
@p2='Elements' (Size = 4000)

SET NOCOUNT ON;
INSERT INTO [NullableJsonBlog] ([Name])
OUTPUT INSERTED.[Id]
VALUES (@p0);
INSERT INTO [NullableJsonBlog] ([Children], [Name])
OUTPUT INSERTED.[Id]
VALUES (@p1, @p2);
""",
                //
                """
@p3='1'
@p4='P1' (Size = 4000)
@p5='1'
@p6='P2' (Size = 4000)
@p7='2'
@p8='P3' (Size = 4000)
@p9='2'
@p10='P4' (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
MERGE [NullableJsonPost] USING (
VALUES (@p3, @p4, 0),
(@p5, @p6, 1),
(@p7, @p8, 2),
(@p9, @p10, 3)) AS i ([BlogId], [Title], _Position) ON 1=0
WHEN NOT MATCHED THEN
INSERT ([BlogId], [Title])
VALUES (i.[BlogId], i.[Title])
OUTPUT INSERTED.[Id], i._Position;
""",
                //
                """
SELECT [n].[Id], [n].[Name], [n].[Children]
FROM [NullableJsonBlog] AS [n]
ORDER BY [n].[Name], [n].[Id]
""",
                //
                """
SELECT [n0].[Id], [n0].[BlogId], [n0].[Title], [n].[Id]
FROM [NullableJsonBlog] AS [n]
INNER JOIN [NullableJsonPost] AS [n0] ON [n].[Id] = [n0].[BlogId]
ORDER BY [n].[Name], [n].[Id]
""");
        }
        else
        {
            AssertSql(
                """
@p0='Null' (Size = 4000)
@p1='[{"Name":"C1"}]' (Nullable = false) (Size = 4000)
@p2='Elements' (Size = 4000)

SET NOCOUNT ON;
INSERT INTO [NullableJsonBlog] ([Name])
OUTPUT INSERTED.[Id]
VALUES (@p0);
INSERT INTO [NullableJsonBlog] ([Children], [Name])
OUTPUT INSERTED.[Id]
VALUES (@p1, @p2);
""",
                //
                """
@p3='1'
@p4='P1' (Size = 4000)
@p5='1'
@p6='P2' (Size = 4000)
@p7='2'
@p8='P3' (Size = 4000)
@p9='2'
@p10='P4' (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
MERGE [NullableJsonPost] USING (
VALUES (@p3, @p4, 0),
(@p5, @p6, 1),
(@p7, @p8, 2),
(@p9, @p10, 3)) AS i ([BlogId], [Title], _Position) ON 1=0
WHEN NOT MATCHED THEN
INSERT ([BlogId], [Title])
VALUES (i.[BlogId], i.[Title])
OUTPUT INSERTED.[Id], i._Position;
""",
                //
                """
SELECT [n].[Id], [n].[Name], [n].[Children], [n0].[Id], [n0].[BlogId], [n0].[Title]
FROM [NullableJsonBlog] AS [n]
LEFT JOIN [NullableJsonPost] AS [n0] ON [n].[Id] = [n0].[BlogId]
ORDER BY [n].[Name], [n].[Id]
""");
        }
    }

    public override async Task Nullable_json_collection_with_elements_set_to_null_is_saved_when_orphans_are_deleted_on_SaveChanges(
        bool async)
    {
        await base.Nullable_json_collection_with_elements_set_to_null_is_saved_when_orphans_are_deleted_on_SaveChanges(async);

        AssertSql(
            """
@p0='[{"Name":"C1"},{"Name":"C2"}]' (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='NullableJsonParent' (Nullable = false) (Size = 34)
@p3='A' (Size = 4000)
@p4=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [NullableJsonParent] ([Children], [InitializedChildren], [Discriminator], [Name], [Token])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1, @p2, @p3, @p4);
""",
            //
            """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""",
            //
            """
@p0=NULL (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='1'
@p3=NULL (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [NullableJsonParent] SET [Children] = @p0, [InitializedChildren] = @p1
OUTPUT 1
WHERE [Id] = @p2 AND [Token] IS NULL;
""",
            //
            """
SELECT TOP(2) [n].[Id], [n].[Discriminator], [n].[Name], [n].[Token], [n].[Children], [n].[InitializedChildren], [n].[Outer], [n].[Reference], [n].[DerivedChildren]
FROM [NullableJsonParent] AS [n]
""");
    }

    public override async Task Nullable_json_collection_of_a_notifying_entity_changed_from_empty_to_null_is_saved(
        bool async,
        ChangeTrackingStrategy strategy)
    {
        await base.Nullable_json_collection_of_a_notifying_entity_changed_from_empty_to_null_is_saved(async, strategy);

        AssertSql(
            """
@p0='[]' (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='A' (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [NotifyingNullableJsonParent] ([Children], [InitializedChildren], [Name])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1, @p2);
""",
            //
            """
SELECT TOP(2) [n].[Id], [n].[Name], [n].[Children], [n].[InitializedChildren], [n].[Outer]
FROM [NotifyingNullableJsonParent] AS [n]
""",
            //
            """
@p0=NULL (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [NotifyingNullableJsonParent] SET [Children] = @p0, [InitializedChildren] = @p1
OUTPUT 1
WHERE [Id] = @p2;
""",
            //
            """
SELECT TOP(2) [n].[Id], [n].[Name], [n].[Children], [n].[InitializedChildren], [n].[Outer]
FROM [NotifyingNullableJsonParent] AS [n]
""");
    }

    public override async Task Nullable_json_collection_of_a_notifying_entity_replaced_between_null_and_populated_is_saved(
        bool async,
        ChangeTrackingStrategy strategy,
        bool toNull)
    {
        await base.Nullable_json_collection_of_a_notifying_entity_replaced_between_null_and_populated_is_saved(async, strategy, toNull);

        if (toNull)
        {
            AssertSql(
                """
@p0='[{"Name":"C1"},{"Name":"C2"}]' (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='A' (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [NotifyingNullableJsonParent] ([Children], [InitializedChildren], [Name])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1, @p2);
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Name], [n].[Children], [n].[InitializedChildren], [n].[Outer]
FROM [NotifyingNullableJsonParent] AS [n]
""",
                //
                """
@p0=NULL (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [NotifyingNullableJsonParent] SET [Children] = @p0, [InitializedChildren] = @p1
OUTPUT 1
WHERE [Id] = @p2;
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Name], [n].[Children], [n].[InitializedChildren], [n].[Outer]
FROM [NotifyingNullableJsonParent] AS [n]
""");
        }
        else
        {
            AssertSql(
                """
@p0='[]' (Nullable = false) (Size = 4000)
@p1='A' (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [NotifyingNullableJsonParent] ([InitializedChildren], [Name])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1);
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Name], [n].[Children], [n].[InitializedChildren], [n].[Outer]
FROM [NotifyingNullableJsonParent] AS [n]
""",
                //
                """
@p0='[{"Name":"C3"},{"Name":"C4"}]' (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='1'

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [NotifyingNullableJsonParent] SET [Children] = @p0, [InitializedChildren] = @p1
OUTPUT 1
WHERE [Id] = @p2;
""",
                //
                """
SELECT TOP(2) [n].[Id], [n].[Name], [n].[Children], [n].[InitializedChildren], [n].[Outer]
FROM [NotifyingNullableJsonParent] AS [n]
""");
        }
    }

    public override async Task Nullable_json_collection_of_a_notifying_entity_loaded_by_a_query_is_notified_of_added_and_removed_elements(
        bool async,
        ChangeTrackingStrategy strategy)
    {
        await base.Nullable_json_collection_of_a_notifying_entity_loaded_by_a_query_is_notified_of_added_and_removed_elements(async, strategy);

        AssertSql(
            """
@p0='[{"Name":"C1"},{"Name":"C2"}]' (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='A' (Size = 4000)
@p3='[]' (Nullable = false) (Size = 4000)
@p4='[]' (Nullable = false) (Size = 4000)
@p5='B' (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
MERGE [NotifyingNullableJsonParent] USING (
VALUES (@p0, @p1, @p2, 0),
(@p3, @p4, @p5, 1)) AS i ([Children], [InitializedChildren], [Name], _Position) ON 1=0
WHEN NOT MATCHED THEN
INSERT ([Children], [InitializedChildren], [Name])
VALUES (i.[Children], i.[InitializedChildren], i.[Name])
OUTPUT INSERTED.[Id], i._Position;
""",
            //
            """
SELECT [n].[Id], [n].[Name], [n].[Children], [n].[InitializedChildren], [n].[Outer]
FROM [NotifyingNullableJsonParent] AS [n]
ORDER BY [n].[Name]
""",
            //
            """
@p0='[{"Name":"C2"},{"Name":"C3"}]' (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='1'
@p3='[{"Name":"D1"}]' (Nullable = false) (Size = 4000)
@p4='[]' (Nullable = false) (Size = 4000)
@p5='2'

SET NOCOUNT ON;
UPDATE [NotifyingNullableJsonParent] SET [Children] = @p0, [InitializedChildren] = @p1
OUTPUT 1
WHERE [Id] = @p2;
UPDATE [NotifyingNullableJsonParent] SET [Children] = @p3, [InitializedChildren] = @p4
OUTPUT 1
WHERE [Id] = @p5;
""",
            //
            """
SELECT [n].[Id], [n].[Name], [n].[Children], [n].[InitializedChildren], [n].[Outer]
FROM [NotifyingNullableJsonParent] AS [n]
ORDER BY [n].[Name]
""");
    }

    public override async Task Nullable_json_collections_of_a_notifying_entity_stored_as_null_stay_null_when_tracked(
        bool async,
        ChangeTrackingStrategy strategy)
    {
        await base.Nullable_json_collections_of_a_notifying_entity_stored_as_null_stay_null_when_tracked(async, strategy);

        AssertSql(
            """
@p0='[{"Name":"I1","Inner":null},{"Name":"I2","Inner":[]}]' (Nullable = false) (Size = 4000)
@p1='[]' (Nullable = false) (Size = 4000)
@p2='A' (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [NotifyingNullableJsonParent] ([Outer], [InitializedChildren], [Name])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1, @p2);
""",
            //
            """
SELECT TOP(2) [n].[Id], [n].[Name], [n].[Children], [n].[InitializedChildren], [n].[Outer]
FROM [NotifyingNullableJsonParent] AS [n]
""",
            //
            """
@p0='[]' (Nullable = false) (Size = 4000)
@p2='1'
@p1='B' (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
UPDATE [NotifyingNullableJsonParent] SET [InitializedChildren] = @p0, [Name] = @p1
OUTPUT 1
WHERE [Id] = @p2;
""",
            //
            """
SELECT TOP(2) [n].[Id], [n].[Name], [n].[Children], [n].[InitializedChildren], [n].[Outer]
FROM [NotifyingNullableJsonParent] AS [n]
""");
    }

    public override async Task Nullable_json_collection_of_a_notifying_entity_with_an_initializer_loaded_as_null_has_no_changes(
        bool async,
        ChangeTrackingStrategy strategy)
    {
        await base.Nullable_json_collection_of_a_notifying_entity_with_an_initializer_loaded_as_null_has_no_changes(async, strategy);

        AssertSql(
            """
@p0='[]' (Nullable = false) (Size = 4000)
@p1='A' (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
INSERT INTO [NotifyingNullableJsonParent] ([InitializedChildren], [Name])
OUTPUT INSERTED.[Id]
VALUES (@p0, @p1);
""",
            //
            """
UPDATE [NotifyingNullableJsonParent] SET [InitializedChildren] = NULL
""",
            //
            """
SELECT TOP(2) [n].[Id], [n].[Name], [n].[Children], [n].[InitializedChildren], [n].[Outer]
FROM [NotifyingNullableJsonParent] AS [n]
""");
    }

    public override async Task Optional_json_complex_property_with_an_initializer_stored_as_null_is_loaded_as_null(bool async)
    {
        await base.Optional_json_complex_property_with_an_initializer_stored_as_null_is_loaded_as_null(async);

        AssertSql(
            """
@p0=NULL (Nullable = false) (Size = 4000)
@p1=NULL (Nullable = false) (Size = 4000)
@p2='Null' (Size = 4000)
@p3='{"Title":"Stored","Inner":null}' (Nullable = false) (Size = 4000)
@p4='{"Title":"Stored","Inner":null}' (Nullable = false) (Size = 4000)
@p5='Stored' (Size = 4000)
@p6='{"Title":"StoredInner","Inner":{"Value":"Stored"}}' (Nullable = false) (Size = 4000)
@p7='{"Title":"StoredInner","Inner":{"Value":"Stored"}}' (Nullable = false) (Size = 4000)
@p8='StoredInner' (Size = 4000)

SET IMPLICIT_TRANSACTIONS OFF;
SET NOCOUNT ON;
MERGE [InitializedJsonDocumentParent] USING (
VALUES (@p0, @p1, @p2, 0),
(@p3, @p4, @p5, 1),
(@p6, @p7, @p8, 2)) AS i ([Document], [StructDocument], [Name], _Position) ON 1=0
WHEN NOT MATCHED THEN
INSERT ([Document], [StructDocument], [Name])
VALUES (i.[Document], i.[StructDocument], i.[Name])
OUTPUT INSERTED.[Id], i._Position;
""",
            //
            """
SELECT [i].[Id], [i].[Name], [i].[Document], [i].[StructDocument]
FROM [InitializedJsonDocumentParent] AS [i]
ORDER BY [i].[Name]
""",
            //
            """
@p='1'

SELECT TOP(1) [i].[Id], [i].[Name], JSON_VALUE([i].[Document], '$.Title'), JSON_VALUE([i].[Document], '$.Inner.Value'), JSON_VALUE([i].[StructDocument], '$.Title'), JSON_VALUE([i].[StructDocument], '$.Inner.Value'), CASE
    WHEN [i].[Document] IS NULL THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END, CASE
    WHEN JSON_QUERY([i].[Document], '$.Inner') IS NULL THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END, CASE
    WHEN [i].[StructDocument] IS NULL THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END, CASE
    WHEN JSON_QUERY([i].[StructDocument], '$.Inner') IS NULL THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END
FROM [InitializedJsonDocumentParent] AS [i]
WHERE [i].[Id] = @p
""",
            //
            """
@p='2'

SELECT TOP(1) [i].[Id], [i].[Name], JSON_VALUE([i].[Document], '$.Title'), JSON_VALUE([i].[Document], '$.Inner.Value'), JSON_VALUE([i].[StructDocument], '$.Title'), JSON_VALUE([i].[StructDocument], '$.Inner.Value'), CASE
    WHEN [i].[Document] IS NULL THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END, CASE
    WHEN JSON_QUERY([i].[Document], '$.Inner') IS NULL THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END, CASE
    WHEN [i].[StructDocument] IS NULL THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END, CASE
    WHEN JSON_QUERY([i].[StructDocument], '$.Inner') IS NULL THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END
FROM [InitializedJsonDocumentParent] AS [i]
WHERE [i].[Id] = @p
""",
            //
            """
@p='3'

SELECT TOP(1) [i].[Id], [i].[Name], JSON_VALUE([i].[Document], '$.Title'), JSON_VALUE([i].[Document], '$.Inner.Value'), JSON_VALUE([i].[StructDocument], '$.Title'), JSON_VALUE([i].[StructDocument], '$.Inner.Value'), CASE
    WHEN [i].[Document] IS NULL THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END, CASE
    WHEN JSON_QUERY([i].[Document], '$.Inner') IS NULL THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END, CASE
    WHEN [i].[StructDocument] IS NULL THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END, CASE
    WHEN JSON_QUERY([i].[StructDocument], '$.Inner') IS NULL THEN CAST(1 AS bit)
    ELSE CAST(0 AS bit)
END
FROM [InitializedJsonDocumentParent] AS [i]
WHERE [i].[Id] = @p
""",
            //
            """
SELECT [i].[Id], [i].[Name], [i].[Document], [i].[StructDocument]
FROM [InitializedJsonDocumentParent] AS [i]
ORDER BY [i].[Name]
""");
    }

    protected override ITestStoreFactory NonSharedTestStoreFactory
        => SqlServerTestStoreFactory.Instance;
}
