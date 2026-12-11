// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Microsoft.EntityFrameworkCore.TestModels.ExecuteMergeModel;

namespace Microsoft.EntityFrameworkCore.BulkUpdates;

#pragma warning disable EF9107 // ExecuteMerge is experimental

public abstract class ExecuteMergeRelationalTestBase<TFixture>(TFixture fixture) : ExecuteMergeTestBase<TFixture>(fixture)
    where TFixture : ExecuteMergeRelationalFixtureBase, new()
{
    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Default_insert_skips_computed_columns(bool async)
        => AssertMerge(
            async context =>
            {
                context.Gadgets.Add(new Gadget { Id = 1, Price = 100 });
                await context.SaveChangesAsync();
                context.ChangeTracker.Clear();

                // The computed Tax column must be left out of the default insert, since it can't be written to.
                var affected = await Merge(
                    async, context.Gadgets,
                    [new Gadget { Id = 1, Price = 200 }, new Gadget { Id = 2, Price = 500 }],
                    merge => merge.WhenMatched(u => u.SetProperty(t => t.Price, (t, s) => s.Price)));

                Assert.Equal(2, affected);
                var gadgets = await context.Gadgets.OrderBy(g => g.Id).ToListAsync();
                Assert.Equal([200, 500], gadgets.Select(g => g.Price));
                Assert.Equal([20, 50], gadgets.Select(g => g.Tax));
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Match_on_computed_column_throws(bool async)
        => AssertMergeThrows(
            context => Merge(
                async, context.Gadgets,
                [new Gadget { Id = 1, Price = 200, Tax = 10 }],
                merge => merge.Match(t => t.Tax, s => s.Tax)),
            RelationalStrings.ExecuteMergeComputedMatchColumn(nameof(Gadget.Tax)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task When_not_matched_with_computed_values(bool async)
    {
        var prefix = "INS-";

        return AssertMerge(
            async context =>
            {
                var affected = await Merge(
                    async, context.Blogs,
                    [new Blog { Id = 3, Name = "Blog3" }, new Blog { Id = 4, Name = "Blog4", Note = "Note4" }],
                    merge => merge.WhenNotMatched(insert => insert
                        .SetProperty(t => t.Id, s => s.Id)
                        .SetProperty(t => t.Name, s => prefix + s.Name.ToUpper())
                        .SetProperty(t => t.Note, s => s.Note ?? "none")));

                Assert.Equal(2, affected);
                var blogs = await context.Blogs.Where(b => b.Id > 2).OrderBy(b => b.Id).ToListAsync();
                Assert.Equal(["INS-BLOG3", "INS-BLOG4"], blogs.Select(b => b.Name));
                Assert.Equal(["none", "Note4"], blogs.Select(b => b.Note));
            });
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Match_with_computed_source_key(bool async)
    {
        var offset = 100;

        return AssertMerge(
            async context =>
            {
                // -99 + 100 matches the existing account 1; 2 + 100 doesn't match, so it's inserted with Id 102.
                var affected = await Merge(
                    async, context.Accounts,
                    [new Account { Id = 50, ExternalId = -99, Balance = 7 }, new Account { Id = 60, ExternalId = 2, Balance = 8 }],
                    merge => merge.Match(t => t.Id, s => s.ExternalId + offset));

                Assert.Equal(1, affected);
                var accounts = await context.Accounts.OrderBy(a => a.Id).ToListAsync();
                Assert.Equal([1, 102], accounts.Select(a => a.Id));
                Assert.Equal([100, 8], accounts.Select(a => a.Balance));
            });
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task When_matched_with_function(bool async)
        => AssertMerge(
            async context =>
            {
                var affected = await Merge(
                    async, context.Blogs,
                    [new Blog { Id = 1, Name = "x" }],
                    merge => merge.WhenMatched(u => u.SetProperty(t => t.Name, (t, s) => t.Name.ToUpper())));

                Assert.Equal(1, affected);
                Assert.Equal("BLOG1", (await context.Blogs.SingleAsync(b => b.Id == 1)).Name);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task When_matched_with_operator(bool async)
        => AssertMerge(
            async context =>
            {
                var affected = await Merge(
                    async, context.Visits,
                    [new DailyVisit { UserId = 1, Day = "mon", Visits = 3 }, new DailyVisit { UserId = 2, Day = "tue", Visits = 7 }],
                    merge => merge
                        .Match(t => new { t.UserId, t.Day }, s => new { s.UserId, s.Day })
                        .WhenMatched(u => u.SetProperty(t => t.Visits, (t, s) => t.Visits + s.Visits)));

                Assert.Equal(2, affected);
                var visits = await context.Visits.OrderBy(v => v.UserId).ToListAsync();
                Assert.Equal([8, 7], visits.Select(v => v.Visits));
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task When_matched_with_captured_variable_in_computed_value(bool async)
    {
        var bonus = 5;

        return AssertMerge(
            async context =>
            {
                var affected = await Merge(
                    async, context.Accounts,
                    [new Account { Id = 1, ExternalId = 10, Balance = 20 }],
                    merge => merge.WhenMatched(u => u.SetProperty(t => t.Balance, (t, s) => t.Balance + s.Balance * 2 + bonus)));

                Assert.Equal(1, affected);
                Assert.Equal(145, (await context.Accounts.SingleAsync()).Balance);
            });
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Nested_source_members(bool async)
        => AssertMerge(
            async context =>
            {
                var affected = await Merge(
                    async, context.Accounts,
                    [
                        new Account { Id = 1, ExternalId = 10, Details = new AccountDetails { Balance = 5 } },
                        new Account { Id = 2, ExternalId = 20, Details = new AccountDetails { Balance = 7 } }
                    ],
                    merge => merge
                        .WhenMatched(u => u.SetProperty(t => t.Balance, (t, s) => t.Balance + s.Details.Balance))
                        .WhenNotMatched(insert => insert
                            .SetProperty(t => t.Id, s => s.Id)
                            .SetProperty(t => t.ExternalId, s => s.ExternalId)
                            .SetProperty(t => t.Balance, s => s.Details.Balance)));

                Assert.Equal(2, affected);
                var accounts = await context.Accounts.OrderBy(a => a.Id).ToListAsync();
                Assert.Equal([105, 7], accounts.Select(a => a.Balance));
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Nested_source_member_with_null_intermediate_inserts_null(bool async)
        => AssertMerge(
            async context =>
            {
                var affected = await Merge(
                    async, context.Blogs,
                    [
                        new BlogRowWithDetails { Id = 3, Name = "Blog3" },
                        new BlogRowWithDetails { Id = 4, Name = "Blog4", Details = new NoteDetails { Note = "n" } }
                    ],
                    merge => merge.WhenNotMatched(insert => insert
                        .SetProperty(t => t.Id, s => s.Id)
                        .SetProperty(t => t.Name, s => s.Name)
                        .SetProperty(t => t.Note, s => s.Details!.Note)));

                Assert.Equal(2, affected);
                var blogs = await context.Blogs.Where(b => b.Id > 2).OrderBy(b => b.Id).ToListAsync();
                Assert.Equal([null, "n"], blogs.Select(b => b.Note));
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Members_of_source_values(bool async)
        => AssertMerge(
            async context =>
            {
                var affected = await Merge(
                    async, context.Visits,
                    [new VisitRow { UserId = 1, Day = "mon", Visits = 3 }, new VisitRow { UserId = 2, Day = "tue", Visits = 7 }],
                    merge => merge
                        .Match(t => new { t.UserId, t.Day }, s => new { s.UserId, s.Day })
                        .WhenMatched(u => u.SetProperty(t => t.Visits, (t, s) => t.Visits + s.Day.Length))
                        .WhenNotMatched(insert => insert
                            .SetProperty(t => t.UserId, s => s.UserId)
                            .SetProperty(t => t.Day, s => s.Day)
                            .SetProperty(t => t.Visits, s => s.Visits!.Value)));

                Assert.Equal(2, affected);
                var visits = await context.Visits.OrderBy(v => v.UserId).ToListAsync();
                Assert.Equal([8, 7], visits.Select(v => v.Visits));
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Source_member_of_type_mapped_by_value_converter(bool async)
        => AssertMerge(
            async context =>
            {
                context.Shipments.Add(new Shipment { Id = 1, Code = new TrackingCode("A1"), Weight = 10 });
                await context.SaveChangesAsync();
                context.ChangeTracker.Clear();

                var affected = await Merge(
                    async, context.Shipments,
                    [
                        new Shipment { Id = 5, Code = new TrackingCode("A1"), Weight = 20 },
                        new Shipment { Id = 2, Code = new TrackingCode("B2"), Weight = 30 }
                    ],
                    merge => merge
                        .Match(t => t.Code, s => s.Code)
                        .WhenMatched(u => u.SetProperty(t => t.Weight, (t, s) => t.Weight + s.Weight))
                        .WhenNotMatched(insert => insert
                            .SetProperty(t => t.Id, s => s.Id)
                            .SetProperty(t => t.Code, s => s.Code)
                            .SetProperty(t => t.Weight, s => s.Weight)));

                Assert.Equal(2, affected);
                var shipments = await context.Shipments.OrderBy(s => s.Id).ToListAsync();
                Assert.Equal([(1, "A1", 30), (2, "B2", 30)], shipments.Select(s => (s.Id, s.Code.Value, s.Weight)));
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task When_matched_uses_csharp_null_semantics(bool async)
        => AssertMerge(
            async context =>
            {
                // Blog1's Note is null on both sides, which C# considers equal (while SQL's "Note" = NULL wouldn't be true).
                var affected = await Merge(
                    async, context.Blogs,
                    [new Blog { Id = 1, Name = "x" }, new Blog { Id = 2, Name = "y", Note = "Other" }],
                    merge => merge.WhenMatched(u => u.SetProperty(t => t.Note, (t, s) => t.Note == s.Note ? "same" : "different")));

                Assert.Equal(2, affected);
                var blogs = await context.Blogs.OrderBy(b => b.Id).ToListAsync();
                Assert.Equal(["same", "different"], blogs.Select(b => b.Note));
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task When_matched_equals_calls_compare_through_column_converter(bool async)
        => AssertMerge(
            async context =>
            {
                await Merge(
                    async, context.Measurements,
                    [new Measurement { Id = 1, Value = 1 }],
                    merge => merge
                        .WhenMatched(u => u
                            .SetProperty(t => t.Value, (t, s) => t.ConvertedValue.Equals(s.Value) ? 10 : 20)
                            .SetProperty(t => t.ConvertedValue, (t, s) => object.Equals(t.ConvertedValue, s.Value) ? 30 : 40))
                        .WhenNotMatched(insert => insert
                            .SetProperty(t => t.Id, s => s.Id)
                            .SetProperty(t => t.Value, s => s.Value)
                            .SetProperty(t => t.ConvertedValue, s => s.Value)));

                var measurement = await context.Measurements.SingleAsync();
                Assert.Equal((10, 30), (measurement.Value, measurement.ConvertedValue));
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task When_matched_compare_to_compares_through_column_converter(bool async)
        => AssertMerge(
            async context =>
            {
                await Merge(
                    async, context.Measurements,
                    [new Measurement { Id = 1, Value = 1 }],
                    merge => merge
                        .WhenMatched(u => u.SetProperty(t => t.Value, (t, s) => t.ConvertedValue.CompareTo(s.Value) == 0 ? 10 : 20))
                        .WhenNotMatched(insert => insert
                            .SetProperty(t => t.Id, s => s.Id)
                            .SetProperty(t => t.Value, s => s.Value)
                            .SetProperty(t => t.ConvertedValue, s => s.Value)));

                Assert.Equal(10, (await context.Measurements.SingleAsync()).Value);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task When_matched_value_with_other_converter_throws(bool async)
        => AssertMergeThrows(
            context => Merge(
                async, context.Measurements,
                [new Measurement { Id = 1, Value = 5 }],
                merge => merge.WhenMatched(u => u.SetProperty(t => t.ConvertedValue, (t, s) => t.Value + 1))),
            RelationalStrings.ExecuteMergeValueConverterMismatch("t.Value + 1", nameof(Measurement.ConvertedValue)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task When_matched_conditional_branch_with_other_converter_throws(bool async)
        => AssertMergeThrows(
            context => Merge(
                async, context.Measurements,
                [new Measurement { Id = 1, Value = 5 }],
                merge => merge.WhenMatched(u => u.SetProperty(
                    t => t.ConvertedValue, (t, s) => t.Id == 1 ? t.Value : t.ConvertedValue))),
            RelationalStrings.ExecuteMergeTargetPropertyConverterMismatch(nameof(Measurement.Value), nameof(Measurement.ConvertedValue)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task When_matched_conditional_branch_computed_from_source_with_other_converter_throws(bool async)
        => AssertMergeThrows(
            context => Merge(
                async, context.Measurements,
                [new Measurement { Id = 1, Value = 5 }],
                merge => merge.WhenMatched(u => u.SetProperty(
                    t => t.ConvertedValue, (t, s) => t.Id == 1 ? s.Value + 1 : t.ConvertedValue))),
            RelationalStrings.ExecuteMergeValueConverterMismatch(
                "t.Id == 1 ? s.Value + 1 : t.ConvertedValue", nameof(Measurement.ConvertedValue)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task When_matched_conditional_branch_with_nested_cast_and_other_converter_throws(bool async)
        => AssertMergeThrows(
            context => Merge(
                async, context.Measurements,
                [new Measurement { Id = 1, Value = 5 }],
                merge => merge.WhenMatched(u => u.SetProperty(
                    t => t.ConvertedValue, (t, s) => t.Id == 1 ? (int)(byte)s.Value : t.ConvertedValue))),
            RelationalStrings.ExecuteMergeValueConverterMismatch(
                "t.Id == 1 ? (int)(byte)s.Value : t.ConvertedValue", nameof(Measurement.ConvertedValue)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Source_values_in_functions_requiring_type_mapping(bool async)
        => AssertMerge(
            async context =>
            {
                var affected = await Merge(
                    async, context.Blogs,
                    [new Blog { Id = 1, Name = "Blog1", Note = " n1 " }, new Blog { Id = 3, Name = " Blog3 ", Note = " n3 " }],
                    merge => merge
                        .WhenMatched(u => u.SetProperty(t => t.Note, (t, s) => s.Note!.Trim()))
                        .WhenNotMatched(insert => insert
                            .SetProperty(t => t.Id, s => s.Id)
                            .SetProperty(t => t.Name, s => s.Name.Trim())
                            .SetProperty(t => t.Note, s => s.Note)));

                Assert.Equal(2, affected);
                var blogs = await context.Blogs.Where(b => b.Id != 2).OrderBy(b => b.Id).ToListAsync();
                Assert.Equal(["Blog1", "Blog3"], blogs.Select(b => b.Name));
                Assert.Equal(["n1", " n3 "], blogs.Select(b => b.Note));
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task When_matched_collated_conditional_branch_with_other_converter_throws(bool async)
        => AssertMergeThrows(
            context => Merge(
                async, context.Measurements,
                [new Measurement { Id = 1, Value = 5 }],
                merge => merge.WhenMatched(u => u.SetProperty(
                    t => t.ConvertedValue, (t, s) => EF.Functions.Collate(t.Id == 1 ? t.Value : t.ConvertedValue, "BINARY")))),
            RelationalStrings.ExecuteMergeTargetPropertyConverterMismatch(nameof(Measurement.Value), nameof(Measurement.ConvertedValue)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task When_matched_conditional_else_branch_with_other_converter_throws(bool async)
        => AssertMergeThrows(
            context => Merge(
                async, context.Measurements,
                [new Measurement { Id = 1, Value = 5 }],
                merge => merge.WhenMatched(u => u.SetProperty(
                    t => t.ConvertedValue, (t, s) => t.Id == 1 ? t.ConvertedValue : t.Value))),
            RelationalStrings.ExecuteMergeTargetPropertyConverterMismatch(nameof(Measurement.Value), nameof(Measurement.ConvertedValue)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task When_not_matched_computed_value_with_other_converter_throws(bool async)
        => AssertMergeThrows(
            // The converter would otherwise be applied to each operand, adding '#5' and '#1' in SQL.
            context => Merge(
                async, context.Measurements,
                [new Measurement { Id = 2, Value = 5 }],
                merge => merge.WhenNotMatched(insert => insert
                    .SetProperty(t => t.Id, s => s.Id)
                    .SetProperty(t => t.ConvertedValue, s => s.Value + 1))),
            RelationalStrings.ExecuteMergeValueConverterMismatch("s.Value + 1", nameof(Measurement.ConvertedValue)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task When_matched_source_member_in_computed_value_not_inserted_unchanged_throws(bool async)
        => AssertMergeThrows(
            // WhenMatched can only read source values through the inserted row, and s.Note isn't inserted.
            context => Merge(
                async, context.Blogs,
                [new Blog { Id = 1, Name = "x", Note = "n" }],
                merge => merge
                    .WhenMatched(u => u.SetProperty(t => t.Name, (t, s) => t.Name + s.Note))
                    .WhenNotMatched(insert => insert
                        .SetProperty(t => t.Id, s => s.Id)
                        .SetProperty(t => t.Name, s => s.Name))),
            RelationalStrings.ExecuteMergeSourceMemberNotInserted("s.Note"));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Shadow_and_indexer_properties(bool async)
        => AssertMerge(
            async context =>
            {
                var document = new Document { Id = 1, Title = "Doc1", Version = 1, ["Tag"] = "draft" };
                context.Documents.Add(document);
                context.Entry(document).Property("Revision").CurrentValue = 3;
                await context.SaveChangesAsync();
                context.ChangeTracker.Clear();

                var affected = await Merge(
                    async, context.Documents,
                    [new Document { Id = 1, Title = "Doc1" }, new Document { Id = 2, Title = "Doc2" }],
                    merge => merge
                        .WhenMatched(u => u
                            .SetProperty(t => EF.Property<int>(t, "Revision"), (t, s) => EF.Property<int>(t, "Revision") + 1)
                            .SetProperty(t => t["Tag"], (t, s) => (string)t["Tag"]! + "-updated"))
                        .WhenNotMatched(insert => insert
                            .SetProperty(t => t.Id, s => s.Id)
                            .SetProperty(t => t.Title, s => s.Title)
                            .SetProperty(t => t.Version, s => s.Version)
                            .SetProperty(t => EF.Property<int>(t, "Revision"), 1)
                            .SetProperty(t => t["Tag"], "new")));

                Assert.Equal(2, affected);
                var documents = await context.Documents.OrderBy(d => d.Id)
                    .Select(d => new { Revision = EF.Property<int>(d, "Revision"), Tag = (string?)d["Tag"] })
                    .ToListAsync();
                Assert.Equal([4, 1], documents.Select(d => d.Revision));
                Assert.Equal(["draft-updated", "new"], documents.Select(d => d.Tag));
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Concurrency_token_is_not_checked_and_can_be_set_explicitly(bool async)
        => AssertMerge(
            async context =>
            {
                context.Documents.Add(new Document { Id = 1, Title = "Doc1", Version = 5 });
                await context.SaveChangesAsync();
                context.ChangeTracker.Clear();

                // The source's stale Version doesn't prevent the update: concurrency tokens are only checked by explicit predicates.
                var affected = await Merge(
                    async, context.Documents,
                    [new Document { Id = 1, Title = "Doc1-updated", Version = 1 }],
                    merge => merge
                        .WhenMatched(u => u
                            .SetProperty(t => t.Title, (t, s) => s.Title)
                            .SetProperty(t => t.Version, (t, s) => t.Version + 1))
                        .WhenNotMatched(insert => insert
                            .SetProperty(t => t.Id, s => s.Id)
                            .SetProperty(t => t.Title, s => s.Title)
                            .SetProperty(t => t.Version, s => s.Version)
                            .SetProperty(t => EF.Property<int>(t, "Revision"), 0)));

                Assert.Equal(1, affected);
                var document = await context.Documents.SingleAsync();
                Assert.Equal("Doc1-updated", document.Title);
                Assert.Equal(6, document.Version);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task When_matched_constant_of_incompatible_type_is_not_inlined(bool async)
        => AssertMerge(
            async context =>
            {
                // The int mapping would emit the string unquoted, so inlining it would add another assignment to the UPDATE.
                await Assert.ThrowsAsync<InvalidOperationException>(
                    () => Merge(
                        async, context.Visits,
                        [new DailyVisit { UserId = 1, Day = "mon", Visits = 3 }],
                        merge => merge
                            .Match(t => new { t.UserId, t.Day }, s => new { s.UserId, s.Day })
                            .WhenMatched(u => u.SetProperty<object>(t => t.Visits, (t, s) => "1, \"Day\" = 'injected'"))));

                Assert.Equal("mon", (await context.Visits.SingleAsync()).Day);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task When_matched_source_member_of_incompatible_type_throws(bool async)
        => AssertMergeThrows(
            context => Merge(
                async, context.Visits,
                [new DailyVisit { UserId = 1, Day = "mon", Visits = 3 }],
                merge => merge
                    .Match(t => new { t.UserId, t.Day }, s => new { s.UserId, s.Day })
                    .WhenMatched(u => u.SetProperty<object>(t => t.Visits, (t, s) => s.Day))),
            RelationalStrings.ExecuteMergeUpdateValueTypeMismatch("s.Day", "string", nameof(DailyVisit.Visits), "int"));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task When_matched_target_member_of_incompatible_type_throws(bool async)
        => AssertMergeThrows(
            context => Merge(
                async, context.Visits,
                [new DailyVisit { UserId = 1, Day = "mon", Visits = 3 }],
                merge => merge
                    .Match(t => new { t.UserId, t.Day }, s => new { s.UserId, s.Day })
                    .WhenMatched(u => u.SetProperty<object>(t => t.Visits, (t, s) => t.Day))),
            RelationalStrings.ExecuteMergeUpdateValueTypeMismatch("t.Day", "string", nameof(DailyVisit.Visits), "int"));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task When_matched_parameter_of_incompatible_type_throws(bool async)
        => AssertMergeExecutionThrows(
            context => Merge(
                async, context.Visits,
                [new DailyVisit { UserId = 1, Day = "mon", Visits = 3 }],
                merge => merge
                    .Match(t => new { t.UserId, t.Day }, s => new { s.UserId, s.Day })
                    .WhenMatched(u => u.SetProperty<object>(t => t.Visits, "not-an-int"))),
            RelationalStrings.ExecuteMergeParameterTypeMismatch("string", nameof(DailyVisit.Visits), "int"));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task When_matched_captured_value_of_incompatible_type_throws(bool async)
    {
        object value = "not-an-int";

        return AssertMergeExecutionThrows(
            context => Merge(
                async, context.Visits,
                [new DailyVisit { UserId = 1, Day = "mon", Visits = 3 }],
                merge => merge
                    .Match(t => new { t.UserId, t.Day }, s => new { s.UserId, s.Day })
                    .WhenMatched(u => u.SetProperty<object>(t => t.Visits, (t, s) => value))),
            RelationalStrings.ExecuteMergeParameterTypeMismatch("string", nameof(DailyVisit.Visits), "int"));
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task When_not_matched_parameter_of_incompatible_type_throws(bool async)
        => AssertMergeExecutionThrows(
            context => Merge(
                async, context.Visits,
                [new DailyVisit { UserId = 2, Day = "tue", Visits = 3 }],
                merge => merge
                    .Match(t => new { t.UserId, t.Day }, s => new { s.UserId, s.Day })
                    .WhenNotMatched(insert => insert
                        .SetProperty(t => t.UserId, s => s.UserId)
                        .SetProperty(t => t.Day, s => s.Day)
                        .SetProperty<object>(t => t.Visits, "not-an-int"))),
            RelationalStrings.ExecuteMergeParameterTypeMismatch("string", nameof(DailyVisit.Visits), "int"));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Boxed_parameters_of_property_type(bool async)
        => AssertMerge(
            async context =>
            {
                var affected = await Merge(
                    async, context.Visits,
                    [new DailyVisit { UserId = 1, Day = "mon", Visits = 3 }, new DailyVisit { UserId = 2, Day = "tue", Visits = 3 }],
                    merge => merge
                        .Match(t => new { t.UserId, t.Day }, s => new { s.UserId, s.Day })
                        .WhenMatched(u => u.SetProperty<object>(t => t.Visits, 10))
                        .WhenNotMatched(insert => insert
                            .SetProperty(t => t.UserId, s => s.UserId)
                            .SetProperty(t => t.Day, s => s.Day)
                            .SetProperty<object>(t => t.Visits, 20)));

                Assert.Equal(2, affected);
                var visits = await context.Visits.OrderBy(v => v.UserId).ToListAsync();
                Assert.Equal([10, 20], visits.Select(v => v.Visits));
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task When_matched_with_narrowing_conversion_throws(bool async)
        => AssertMergeThrows(
            context => Merge(
                async, context.Visits,
                [new DailyVisit { UserId = 1, Day = "mon", Visits = 3 }],
                merge => merge
                    .Match(t => new { t.UserId, t.Day }, s => new { s.UserId, s.Day })
                    .WhenMatched(u => u.SetProperty(t => t.Visits, (t, s) => unchecked((byte)t.Visits)))),
            RelationalStrings.ExecuteMergeUnsupportedExpression("(int)(byte)t.Visits"));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task When_matched_with_checked_conversion_throws(bool async)
        => AssertMerge(
            async context =>
            {
                // The printed ConvertChecked node isn't stable enough to compare, so only check that translation rejects it.
                await Assert.ThrowsAsync<InvalidOperationException>(
                    () => Merge(
                        async, context.Visits,
                        [new DailyVisit { UserId = 1, Day = "mon", Visits = 3 }],
                        merge => merge
                            .Match(t => new { t.UserId, t.Day }, s => new { s.UserId, s.Day })
                            .WhenMatched(u => u.SetProperty(t => t.Visits, (t, s) => checked((byte)s.Visits)))));
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task When_matched_source_member_inserted_with_other_converter_throws(bool async)
        => AssertMergeThrows(
            // s.Value is only inserted through ConvertedValue's value converter, so it can't be read back as-is for Value.
            context => Merge(
                async, context.Measurements,
                [new Measurement { Id = 1, Value = 5 }],
                merge => merge
                    .WhenMatched(u => u.SetProperty(t => t.Value, (t, s) => s.Value))
                    .WhenNotMatched(insert => insert
                        .SetProperty(t => t.Id, s => s.Id)
                        .SetProperty(t => t.ConvertedValue, s => s.Value))),
            RelationalStrings.ExecuteMergeSourceMemberConverterMismatch("s.Value", nameof(Measurement.Value)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task When_matched_target_property_with_other_converter_throws(bool async)
        => AssertMergeThrows(
            // Value is stored as-is, while ConvertedValue goes through a value converter, so copying the raw column would corrupt it.
            context => Merge(
                async, context.Measurements,
                [new Measurement { Id = 1, Value = 5 }],
                merge => merge.WhenMatched(u => u.SetProperty(t => t.ConvertedValue, (t, s) => t.Value))),
            RelationalStrings.ExecuteMergeTargetPropertyConverterMismatch(nameof(Measurement.Value), nameof(Measurement.ConvertedValue)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task When_not_matched_with_narrowing_conversion_throws(bool async)
        => AssertMergeThrows(
            context => Merge(
                async, context.Measurements,
                [new Measurement { Id = 2, Value = 300 }],
                merge => merge.WhenNotMatched(insert => insert
                    .SetProperty(t => t.Id, s => s.Id)
                    .SetProperty(t => t.Value, s => unchecked((byte)s.Value)))),
            RelationalStrings.ExecuteMergeUnsupportedExpression("(int)(byte)s.Value"));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Match_with_narrowing_source_conversion_throws(bool async)
        => AssertMergeThrows(
            context => Merge(
                async, context.Accounts,
                [new Account { Id = 1, ExternalId = 300, Balance = 10 }],
                merge => merge.Match(t => t.Id, s => unchecked((byte)s.ExternalId))),
            RelationalStrings.ExecuteMergeUnsupportedExpression("(int)(byte)s.ExternalId"));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Match_with_narrowing_target_conversion_throws(bool async)
        => AssertMergeThrows(
            context => Merge(
                async, context.Accounts,
                [new Account { Id = 1, ExternalId = 300, Balance = 10 }],
                merge => merge.Match(t => unchecked((byte)t.ExternalId), s => unchecked((byte)s.ExternalId))),
            RelationalStrings.ExecuteMergeUnsupportedExpression("(byte)t.ExternalId"));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task When_not_matched_without_setters_throws(bool async)
        => AssertMergeThrows(
            context => Merge(async, context.Blogs, [new Blog { Id = 3, Name = "Blog3" }], merge => merge.WhenNotMatched(_ => { })),
            RelationalStrings.ExecuteMergeEmptyWhenNotMatched);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task When_not_matched_duplicate_property_throws(bool async)
        => AssertMergeThrows(
            context => Merge(
                async, context.Blogs,
                [new Blog { Id = 3, Name = "Blog3" }],
                merge => merge.WhenNotMatched(insert => insert
                    .SetProperty(t => t.Id, s => s.Id)
                    .SetProperty(t => t.Name, s => s.Name)
                    .SetProperty(t => t.Name, "Other"))),
            RelationalStrings.ExecuteMergeDuplicateInsertProperty(nameof(Blog.Name)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task When_matched_duplicate_property_throws(bool async)
        => AssertMergeThrows(
            context => Merge(
                async, context.Blogs,
                [new Blog { Id = 1, Name = "x" }],
                merge => merge.WhenMatched(u => u
                    .SetProperty(t => t.Name, (t, s) => s.Name)
                    .SetProperty(t => t.Name, "Other"))),
            RelationalStrings.ExecuteMergeDuplicateUpdateProperty(nameof(Blog.Name)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task When_not_matched_computed_property_throws(bool async)
        => AssertMergeThrows(
            context => Merge(
                async, context.Gadgets,
                [new Gadget { Id = 1, Price = 100, Tax = 10 }],
                merge => merge.WhenNotMatched(insert => insert
                    .SetProperty(t => t.Id, s => s.Id)
                    .SetProperty(t => t.Price, s => s.Price)
                    .SetProperty(t => t.Tax, s => s.Tax))),
            RelationalStrings.ExecuteMergeGeneratedInsertProperty(nameof(Gadget.Tax)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task When_not_matched_setters_omit_match_column_throws(bool async)
        => AssertMergeThrows(
            context => Merge(
                async, context.Accounts,
                [new Account { Id = 999, ExternalId = 777, Balance = 50 }],
                merge => merge
                    .Match(t => t.Id, s => s.ExternalId)
                    .WhenNotMatched(insert => insert
                        .SetProperty(t => t.ExternalId, s => s.ExternalId)
                        .SetProperty(t => t.Balance, s => s.Balance))),
            RelationalStrings.ExecuteMergeMatchColumnNotInserted(nameof(Account.Id)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task When_not_matched_match_column_from_other_source_member_throws(bool async)
        => AssertMergeThrows(
            // ON CONFLICT compares the inserted Id, so inserting s.Id would silently match on s.Id rather than s.ExternalId.
            context => Merge(
                async, context.Accounts,
                [new Account { Id = 999, ExternalId = 1, Balance = 50 }],
                merge => merge
                    .Match(t => t.Id, s => s.ExternalId)
                    .WhenNotMatched(insert => insert
                        .SetProperty(t => t.Id, s => s.Id)
                        .SetProperty(t => t.Balance, s => s.Balance))),
            RelationalStrings.ExecuteMergeMatchColumnInsertMismatch(nameof(Account.Id), nameof(Account.ExternalId)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task When_not_matched_primary_key_from_other_source_member_throws(bool async)
        => AssertMergeThrows(
            context => Merge(
                async, context.Accounts,
                [new Account { Id = 999, ExternalId = 1, Balance = 50 }],
                merge => merge.WhenNotMatched(insert => insert
                    .SetProperty(t => t.Id, s => s.ExternalId)
                    .SetProperty(t => t.Balance, s => s.Balance))),
            RelationalStrings.ExecuteMergeMatchColumnInsertMismatch(nameof(Account.Id), nameof(Account.Id)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task When_not_matched_match_column_from_constant_throws(bool async)
        => AssertMergeThrows(
            context => Merge(
                async, context.Accounts,
                [new Account { Id = 999, ExternalId = 1, Balance = 50 }],
                merge => merge.WhenNotMatched(insert => insert
                    .SetProperty(t => t.Id, 5)
                    .SetProperty(t => t.Balance, s => s.Balance))),
            RelationalStrings.ExecuteMergeMatchColumnInsertMismatch(nameof(Account.Id), nameof(Account.Id)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task When_matched_source_member_not_inserted_unchanged_throws(bool async)
        => AssertMergeThrows(
            // WhenMatched can only read source values through the inserted row, and s.Name isn't inserted.
            context => Merge(
                async, context.Blogs,
                [new Blog { Id = 1, Name = "x" }],
                merge => merge
                    .WhenMatched(u => u.SetProperty(t => t.Name, (t, s) => s.Name))
                    .WhenNotMatched(insert => insert
                        .SetProperty(t => t.Id, s => s.Id)
                        .SetProperty(t => t.Name, "INS"))),
            RelationalStrings.ExecuteMergeSourceMemberNotInserted("s.Name"));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task When_matched_nested_member_with_same_name_as_entity_property_throws(bool async)
        => AssertMergeThrows(
            context => Merge(
                async, context.Accounts,
                [new Account { Id = 1, ExternalId = 10, Balance = 50 }],
                merge => merge.WhenMatched(u => u.SetProperty(t => t.Details.Balance, (t, s) => s.Balance))),
            RelationalStrings.ExecuteMergeInvalidPropertySelector("t.Details.Balance"));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task When_not_matched_nested_member_with_same_name_as_entity_property_throws(bool async)
        => AssertMergeThrows(
            context => Merge(
                async, context.Accounts,
                [new Account { Id = 2, ExternalId = 20, Balance = 50 }],
                merge => merge.WhenNotMatched(insert => insert
                    .SetProperty(t => t.Id, s => s.Id)
                    .SetProperty(t => t.Details.Balance, s => s.Balance))),
            RelationalStrings.ExecuteMergeInvalidPropertySelector("t.Details.Balance"));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Duplicate_match_column_throws(bool async)
        => AssertMergeThrows(
            context => Merge(
                async, context.Accounts,
                [new Account { Id = 1, ExternalId = 1, Balance = 10 }],
                merge => merge
                    .Match(t => t.Id, s => s.Id)
                    .Match(t => t.Id, s => s.ExternalId)),
            RelationalStrings.ExecuteMergeDuplicateMatchColumn(nameof(Account.Id)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Returning_selector_without_target_columns_throws(bool async)
        => AssertMergeThrows(
            context => MergeReturning(async, context.Blogs, [new Blog { Id = 1, Name = "x" }], merge => { }, t => 1),
            RelationalStrings.ExecuteMergeReturningUnsupportedSelector("t => 1"));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Returning_selector_with_captured_variable(bool async)
    {
        var prefix = "Prefix-";

        return AssertMerge(
            async context =>
            {
                var results = await MergeReturning(
                    async, context.Blogs, [new Blog { Id = 3, Name = "Blog3" }], merge => { },
                    t => new { t.Id, Prefix = prefix, Label = prefix + t.Name });

                var result = Assert.Single(results);
                Assert.Equal(3, result.Id);
                Assert.Equal("Prefix-", result.Prefix);
                Assert.Equal("Prefix-Blog3", result.Label);
            });
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Returning_with_translated_and_client_evaluated_values(bool async)
        => AssertMerge(
            async context =>
            {
                var results = await MergeReturning(
                    async, context.Blogs,
                    [new Blog { Id = 3, Name = "Blog3" }, new Blog { Id = 4, Name = "Blog4", Note = "Note4" }],
                    merge => { },
                    t => new
                    {
                        t.Id,
                        Upper = t.Name.ToUpper(),
                        NextId = t.Id + 1,
                        HasNote = t.Note != null,
                        Display = FormatBlog(t.Id, t.Name)
                    });

                Assert.Equal(
                    [(3, "BLOG3", 4, false, "3: Blog3"), (4, "BLOG4", 5, true, "4: Blog4")],
                    results.OrderBy(r => r.Id).Select(r => (r.Id, r.Upper, r.NextId, r.HasNote, r.Display)));
            });

    private static string FormatBlog(int id, string name)
        => $"{id}: {name}";

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Returning_length_of_null_string_throws(bool async)
        => AssertMerge(
            async context =>
            {
                var lengths = await MergeReturning(
                    async, context.Blogs, [new Blog { Id = 3, Name = "Blog3", Note = "Note3" }], merge => { }, t => t.Note!.Length);
                Assert.Equal([5], lengths);

                await Assert.ThrowsAsync<InvalidOperationException>(
                    () => MergeReturning(
                        async, context.Blogs, [new Blog { Id = 4, Name = "Blog4" }], merge => { }, t => t.Note!.Length));
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Returning_shadow_and_indexer_properties(bool async)
        => AssertMerge(
            async context =>
            {
                var results = await MergeReturning(
                    async, context.Documents,
                    [new Document { Id = 1, Title = "Doc1", Version = 1 }],
                    merge => merge.WhenNotMatched(insert => insert
                        .SetProperty(t => t.Id, s => s.Id)
                        .SetProperty(t => t.Title, s => s.Title)
                        .SetProperty(t => t.Version, s => s.Version)
                        .SetProperty(t => EF.Property<int>(t, "Revision"), 7)
                        .SetProperty(t => t["Tag"], "tagged")),
                    t => new { t.Id, Revision = EF.Property<int>(t, "Revision"), Tag = (string?)t["Tag"] });

                var result = Assert.Single(results);
                Assert.Equal((1, 7, "tagged"), (result.Id, result.Revision, result.Tag));
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Returning_selector_capturing_instance_throws(bool async)
        => AssertMergeThrows(
            context => MergeReturning(
                async, context.Blogs, [new Blog { Id = 3, Name = "Blog3" }], merge => { }, t => new { t.Id, Owner = this }),
            CoreStrings.ClientProjectionCapturingConstantInTree(GetType().FullName!));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Null_source_throws(bool async)
        => AssertMerge(
            async context =>
            {
                var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                    () => Merge(async, context.Blogs, (IEnumerable<Blog>)null!, merge => { }));

                Assert.Equal(RelationalStrings.ExecuteMergeNullSource, exception.Message);
            });

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task On_filtered_target_throws(bool async)
        => AssertMergeThrows(
            context => Merge(async, context.Blogs.Where(b => b.Id > 0), [new Blog { Id = 1, Name = "x" }], merge => { }),
            RelationalStrings.ExecuteMergeOnComplexQuery);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task On_target_with_take_throws(bool async)
        => AssertMergeThrows(
            // The generated merge always targets the whole table, so Take() must be rejected rather than silently ignored.
            context => Merge(async, context.Blogs.OrderBy(b => b.Id).Take(1), [new Blog { Id = 1, Name = "x" }], merge => { }),
            RelationalStrings.ExecuteMergeOnComplexQuery);

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Without_primary_key_and_no_match_throws(bool async)
        => AssertMergeThrows(
            context => Merge(async, context.Keyless, [new Keyless { Value = 1 }], merge => { }),
            RelationalStrings.ExecuteMergeNoPrimaryKey(nameof(Keyless)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Property_not_found_throws(bool async)
        => AssertMergeThrows(
            context => Merge(
                async, context.Blogs,
                [new Blog { Id = 1, Name = "x" }],
                merge => merge.WhenMatched(u => u.SetProperty(t => EF.Property<int>(t, "Nonexistent"), (t, s) => 0))),
            RelationalStrings.ExecuteMergePropertyNotFound("Nonexistent", nameof(Blog)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Default_insert_missing_source_member_throws(bool async)
        => AssertMergeThrows(
            // The DTO has no Name member, so the default insert can't populate the Name column.
            context => Merge(async, context.Blogs, new BlogWithoutName[] { new() { Id = 3, Note = "x" } }, merge => { }),
            RelationalStrings.ExecuteMergePropertyNotFound(nameof(Blog.Name), nameof(BlogWithoutName)));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Default_insert_source_member_of_incompatible_type_throws(bool async)
        => AssertMergeThrows(
            context => Merge(
                async, context.Blogs,
                new BlogRowWithStringId[] { new() { Id = "3, 'x', NULL); DELETE FROM Blogs; --", Name = "x" } },
                merge => { }),
            RelationalStrings.ExecuteMergeSourceMemberTypeMismatch(nameof(Blog.Id), "string", nameof(Blog.Id), "int"));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Default_insert_nullable_source_member_for_non_nullable_property_throws(bool async)
        => AssertMergeThrows(
            context => Merge(
                async, context.Accounts,
                new AccountRowWithNullables[] { new() { Id = 2, ExternalId = null, Balance = null } },
                merge => { }),
            RelationalStrings.ExecuteMergeSourceMemberTypeMismatch(nameof(Account.Balance), "int?", nameof(Account.Balance), "int"));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task Match_with_nullable_to_non_nullable_source_conversion_throws(bool async)
        => AssertMergeThrows(
            // The cast throws for a null ExternalId, while SQL would match on NULL instead.
            context => Merge(
                async, context.Accounts,
                new AccountRowWithNullables[] { new() { Id = 1, ExternalId = null, Balance = 10 } },
                merge => merge.Match(t => t.Id, s => (int)s.ExternalId!)),
            RelationalStrings.ExecuteMergeUnsupportedExpression("(int)s.ExternalId"));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task When_not_matched_with_nullable_to_non_nullable_conversion_throws(bool async)
        => AssertMergeThrows(
            context => Merge(
                async, context.Accounts,
                new AccountRowWithNullables[] { new() { Id = 2, ExternalId = null, Balance = 10 } },
                merge => merge.WhenNotMatched(insert => insert
                    .SetProperty(t => t.Id, s => s.Id)
                    .SetProperty(t => t.ExternalId, s => (int)s.ExternalId!)
                    .SetProperty(t => t.Balance, 0))),
            RelationalStrings.ExecuteMergeUnsupportedExpression("(int)s.ExternalId"));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual Task When_matched_with_nullable_to_non_nullable_conversion_throws(bool async)
        => AssertMergeThrows(
            context => Merge(
                async, context.Accounts,
                new AccountRowWithNullables[] { new() { Id = 1, ExternalId = 10, Balance = null } },
                merge => merge
                    .WhenMatched(u => u.SetProperty(t => t.Balance, (t, s) => (int)s.Balance!))
                    .WhenNotMatched(insert => insert
                        .SetProperty(t => t.Id, s => s.Id)
                        .SetProperty(t => t.Balance, 0))),
            RelationalStrings.ExecuteMergeUnsupportedExpression("(int)s.Balance"));

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Default_insert_reads_non_public_property_of_entity_source(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<TokenContext>();
        await using var context = contextFactory.CreateDbContext();

        var affected = await Merge(async, context.Set<Token>(), [Token.Create(1, "a")], merge => { });

        Assert.Equal(1, affected);
        Assert.Equal("a", (await context.Set<Token>().SingleAsync()).GetSecret());
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Explicit_source_members_of_entity_source_read_backing_fields(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<TicketContext>(
            seed: context =>
            {
                context.Add(new Ticket { Id = 1, Name = "old" });
                return context.SaveChangesAsync();
            });
        await using var context = contextFactory.CreateDbContext();

        var affected = await Merge(
            async, context.Set<Ticket>(),
            [new Ticket { Id = 1, Name = "new" }, new Ticket { Id = 2, Name = "b" }],
            merge => merge
                .Match(t => t.Id, s => s.Id)
                .WhenMatched(u => u.SetProperty(t => t.Name, (t, s) => s.Name))
                .WhenNotMatched(insert => insert
                    .SetProperty(t => t.Id, s => s.Id)
                    .SetProperty(t => t.Name, s => s.Name)));

        Assert.Equal(2, affected);
        var tickets = await context.Set<Ticket>().OrderBy(t => t.Id).ToListAsync();
        Assert.Equal(["new", "b"], tickets.Select(t => t.Name));
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Nullable_value_type_property(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<StarredContext>(
            seed: context =>
            {
                context.Add(new Starred { Id = 1, Stars = 3 });
                return context.SaveChangesAsync();
            });
        await using var context = contextFactory.CreateDbContext();

        var stars = await MergeReturning(
            async, context.Set<Starred>(),
            [new Starred { Id = 1, Stars = null }, new Starred { Id = 2, Stars = 5 }],
            merge => merge.WhenMatched(u => u.SetProperty(t => t.Stars, (t, s) => s.Stars)),
            t => t.Stars);

        Assert.Equal(new int?[] { null, 5 }, stars.OrderBy(s => s));
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Returning_unwrapped_nullable_value(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<StarredContext>(
            seed: context =>
            {
                context.Add(new Starred { Id = 1, Stars = 3 });
                return context.SaveChangesAsync();
            });
        await using var context = contextFactory.CreateDbContext();

        var results = await MergeReturning(
            async, context.Set<Starred>(),
            [new Starred { Id = 1, Stars = 5 }],
            merge => merge.WhenMatched(u => u.SetProperty(t => t.Stars, (t, s) => s.Stars)),
            t => new
            {
                Unwrapped = (int)t.Stars!,
                Boxed = (object)(int)t.Stars!,
                Computed = (int)t.Stars! + 1,
                Value = t.Stars!.Value,
                Widened = (long)t.Stars!,
                IsInt = t.Stars is int
            });

        var result = Assert.Single(results);
        Assert.Equal(5, result.Unwrapped);
        Assert.Equal(5, result.Boxed);
        Assert.Equal(6, result.Computed);
        Assert.Equal(5, result.Value);
        Assert.Equal(5L, result.Widened);
        Assert.True(result.IsInt);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Returning_unwrapped_null_value_throws(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<StarredContext>(
            seed: context =>
            {
                context.Add(new Starred { Id = 1, Stars = 3 });
                return context.SaveChangesAsync();
            });
        await using var context = contextFactory.CreateDbContext();

        await AssertThrows(t => (int)t.Stars!);
        await AssertThrows(t => (object)(int)t.Stars!);
        await AssertThrows(t => (int)t.Stars! + 1);
        await AssertThrows(t => t.Stars!.Value);
        await AssertThrows(t => (long)t.Stars!);

        Task AssertThrows<TResult>(Expression<Func<Starred, TResult>> returning)
            => Assert.ThrowsAsync<InvalidOperationException>(
                () => MergeReturning(
                    async, context.Set<Starred>(),
                    [new Starred { Id = 1, Stars = null }],
                    merge => merge.WhenMatched(u => u.SetProperty(t => t.Stars, (t, s) => s.Stars)),
                    returning));
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task When_matched_on_table_named_excluded_reads_source_values(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<ExcludedWidgetContext>(
            seed: context =>
            {
                context.Add(new Widget { Id = 1, Name = "old" });
                return context.SaveChangesAsync();
            });
        await using var context = contextFactory.CreateDbContext();

        // The table shares its name with SQLite's excluded pseudo-row, which must still refer to the source row.
        var affected = await Merge(
            async, context.Set<Widget>(),
            [new Widget { Id = 1, Name = "new" }],
            merge => merge.WhenMatched(u => u.SetProperty(t => t.Name, (t, s) => s.Name)));

        Assert.Equal(1, affected);
        Assert.Equal("new", (await context.Set<Widget>().SingleAsync()).Name);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task On_entity_mapped_to_table_and_view_targets_table(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<WidgetContext>(
            seed: async context =>
            {
                var helper = context.GetService<ISqlGenerationHelper>();
                await context.Database.ExecuteSqlRawAsync(
                    $"CREATE VIEW {helper.DelimitIdentifier("WidgetsView")} AS SELECT * FROM {helper.DelimitIdentifier("Widgets")}");
            });
        await using var context = contextFactory.CreateDbContext();

        // Queries on Widget go through the view, but the merge must write to the table.
        var affected = await Merge(async, context.Set<Widget>(), [new Widget { Id = 1, Name = "a" }], merge => { });

        Assert.Equal(1, affected);
        Assert.Equal("a", (await context.Set<Widget>().SingleAsync()).Name);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task On_entity_mapped_to_view_with_other_column_names_reads_table_columns(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<RenamedViewWidgetContext>(
            seed: async context =>
            {
                var helper = context.GetService<ISqlGenerationHelper>();
                await context.Database.ExecuteSqlRawAsync(
                    $"CREATE VIEW {helper.DelimitIdentifier("WidgetsView")} AS SELECT {helper.DelimitIdentifier("Id")}, "
                    + $"{helper.DelimitIdentifier("Name")} AS {helper.DelimitIdentifier("ViewName")} FROM {helper.DelimitIdentifier("Widgets")}");
                context.Add(new Widget { Id = 1, Name = "old" });
                await context.SaveChangesAsync();
            });
        await using var context = contextFactory.CreateDbContext();

        // Target references are bound through the view, but must read the table's Name column, not the view's ViewName.
        var names = await MergeReturning(
            async, context.Set<Widget>(),
            [new Widget { Id = 1, Name = "x" }],
            merge => merge.WhenMatched(u => u.SetProperty(t => t.Name, (t, s) => t.Name + "!")),
            t => t.Name);

        Assert.Equal(["old!"], names);
        Assert.Equal("old!", (await context.Set<Widget>().SingleAsync()).Name);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task On_entity_sharing_view_with_entity_in_other_table_reads_own_table_columns(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<SharedViewContext>(
            seed: context =>
            {
                context.Add(new SharedViewOwner { Id = 1, Name = "owner", Detail = new SharedViewDetail { Label = "old" } });
                return context.SaveChangesAsync();
            });
        await using var context = contextFactory.CreateDbContext();

        // The view's Id column is shared with SharedViewOwner, whose Id isn't mapped to the merged table.
        var ids = await MergeReturning(
            async, context.Set<SharedViewDetail>(),
            [new SharedViewDetail { Id = 1, Label = "new" }],
            merge => merge.WhenMatched(u => u.SetProperty(t => t.Label, (t, s) => s.Label)),
            t => t.Id);

        Assert.Equal([1], ids);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Default_insert_skips_properties_generated_on_add_or_update(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<StampedContext>();
        await using var context = contextFactory.CreateDbContext();

        // Like SaveChanges, the default insert must leave Version to the database.
        var affected = await Merge(async, context.Set<Stamped>(), [new Stamped { Id = 1, Name = "a", Version = 7 }], merge => { });

        Assert.Equal(1, affected);
        Assert.Equal(42, (await context.Set<Stamped>().SingleAsync()).Version);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task When_not_matched_property_generated_on_add_or_update_throws(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<StampedContext>();
        await using var context = contextFactory.CreateDbContext();

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => Merge(
                async, context.Set<Stamped>(),
                [new Stamped { Id = 1, Name = "a", Version = 7 }],
                merge => merge.WhenNotMatched(insert => insert
                    .SetProperty(t => t.Id, s => s.Id)
                    .SetProperty(t => t.Version, s => s.Version))));

        Assert.Equal(RelationalStrings.ExecuteMergeGeneratedInsertProperty(nameof(Stamped.Version)), exception.InnerException!.Message);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Commands_report_ExecuteMerge_command_source(bool async)
    {
        var interceptor = new CommandSourceInterceptor();
        var contextFactory = await InitializeNonSharedTest<StampedContext>(onConfiguring: o => o.AddInterceptors(interceptor));
        await using var context = contextFactory.CreateDbContext();
        interceptor.CommandSources.Clear();

        await Merge(async, context.Set<Stamped>(), [new Stamped { Id = 1, Name = "a" }], merge => { });
        await MergeReturning(async, context.Set<Stamped>(), [new Stamped { Id = 2, Name = "b" }], merge => { }, t => t.Id);

        Assert.Equal([CommandSource.ExecuteMerge, CommandSource.ExecuteMerge], interceptor.CommandSources);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Returning_with_nullable_provider_type_converter(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<RatedContext>();
        await using var context = contextFactory.CreateDbContext();

        var unbuffered = await MergeReturning(
            async, context.Set<Rated>(), [new Rated { Id = 1, Score = new Score(5) }], merge => { }, t => t.Score);
        var buffered = await new BufferingExecutionStrategy(context).ExecuteAsync(
            () => MergeReturning(async, context.Set<Rated>(), [new Rated { Id = 2, Score = new Score(7) }], merge => { }, t => t.Score));

        Assert.Equal(5, Assert.Single(unbuffered).Points);
        Assert.Equal(7, Assert.Single(buffered).Points);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Returning_with_converter_that_converts_nulls(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<LabeledContext>();
        await using var context = contextFactory.CreateDbContext();

        // "<null>" is stored as SQL NULL, and the converter must turn it back into "<null>".
        var unbuffered = await MergeReturning(
            async, context.Set<Labeled>(), [new Labeled { Id = 1, Label = "<null>" }], merge => { }, t => t.Label);
        var buffered = await new BufferingExecutionStrategy(context).ExecuteAsync(
            () => MergeReturning(async, context.Set<Labeled>(), [new Labeled { Id = 2, Label = "<null>" }], merge => { }, t => t.Label));

        Assert.Equal("<null>", Assert.Single(unbuffered));
        Assert.Equal("<null>", Assert.Single(buffered));
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task On_entity_with_owned_type_throws(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<OrderContext>();
        await using var context = contextFactory.CreateDbContext();

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => Merge(async, context.Set<Order>(), [new Order { Id = 1, ShipTo = new OrderAddress { City = "x" } }], merge => { }));

        Assert.Equal(RelationalStrings.ExecuteMergeOnNonEntityType, exception.InnerException!.Message);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task On_entity_with_complex_property_throws(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<ParcelContext>();
        await using var context = contextFactory.CreateDbContext();

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => Merge(async, context.Set<Parcel>(), [new Parcel { Id = 1, Size = new ParcelSize { Weight = 5 } }], merge => { }));

        Assert.Equal(RelationalStrings.ExecuteMergeOnComplexProperties(nameof(Parcel)), exception.InnerException!.Message);
    }

    protected Task AssertMergeThrows(Func<ExecuteMergeContext, Task> merge, string expectedMessage)
        => AssertMerge(
            async context =>
            {
                var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => merge(context));
                Assert.Equal(expectedMessage, exception.InnerException!.Message);
            });

    protected class VisitRow
    {
        public int UserId { get; set; }
        public string Day { get; set; } = null!;
        public int? Visits { get; set; }
    }

    protected class BlogRowWithDetails
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public NoteDetails? Details { get; set; }
    }

    protected class NoteDetails
    {
        public string? Note { get; set; }
    }

    protected class BlogRowWithStringId
    {
        public string Id { get; set; } = null!;
        public string Name { get; set; } = null!;
        public string? Note { get; set; }
    }

    // Errors raised while binding the parameters at execution aren't wrapped in a translation exception.
    protected Task AssertMergeExecutionThrows(Func<ExecuteMergeContext, Task> merge, string expectedMessage)
        => AssertMerge(
            async context =>
            {
                var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => merge(context));
                Assert.Equal(expectedMessage, exception.Message);
            });

    protected class StarredContext(DbContextOptions options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Starred>(b => b.Property(e => e.Id).ValueGeneratedNever());
    }

    protected class Starred
    {
        public int Id { get; set; }
        public int? Stars { get; set; }
    }

    protected class AccountRowWithNullables
    {
        public int Id { get; set; }
        public int? ExternalId { get; set; }
        public int? Balance { get; set; }
    }

    protected class TicketContext(DbContextOptions options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Ticket>(
                b => b.Property(e => e.Id).HasField("_id").UsePropertyAccessMode(PropertyAccessMode.Field).ValueGeneratedNever());
    }

    // The getter doesn't return the stored key, so source rows must be read through the backing field.
    protected class Ticket
    {
        private int _id;

        public int Id
        {
            get => _id + 100;
            set => _id = value;
        }

        public string Name { get; set; } = null!;
    }

    protected class TokenContext(DbContextOptions options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Token>(
                b =>
                {
                    b.Property(e => e.Id).ValueGeneratedNever();
                    b.Property<string>("Secret");
                });
    }

    protected class Token
    {
        public int Id { get; set; }
        private string Secret { get; set; } = null!;

        public string GetSecret()
            => Secret;

        public static Token Create(int id, string secret)
            => new() { Id = id, Secret = secret };
    }

    protected class ExcludedWidgetContext(DbContextOptions options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Widget>(
                b =>
                {
                    b.Property(e => e.Id).ValueGeneratedNever();
                    b.ToTable("excluded");
                });
    }

    protected class WidgetContext(DbContextOptions options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Widget>(
                b =>
                {
                    b.Property(e => e.Id).ValueGeneratedNever();
                    b.ToTable("Widgets").ToView("WidgetsView");
                });
    }

    protected class RenamedViewWidgetContext(DbContextOptions options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Widget>(
                b =>
                {
                    b.Property(e => e.Id).ValueGeneratedNever();
                    b.ToTable("Widgets").ToView("WidgetsView", v => v.Property(e => e.Name).HasColumnName("ViewName"));
                });
    }

    protected class SharedViewContext(DbContextOptions options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<SharedViewOwner>(
                b =>
                {
                    b.Property(e => e.Id).ValueGeneratedNever();
                    b.ToTable("SharedViewOwners").ToView("SharedView");
                    b.HasOne(e => e.Detail).WithOne().HasForeignKey<SharedViewDetail>(e => e.Id);
                    b.Navigation(e => e.Detail).IsRequired();
                });
            modelBuilder.Entity<SharedViewDetail>(b => b.ToTable("SharedViewDetails").ToView("SharedView"));
        }
    }

    protected class SharedViewOwner
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public SharedViewDetail Detail { get; set; } = null!;
    }

    protected class SharedViewDetail
    {
        public int Id { get; set; }
        public string Label { get; set; } = null!;
    }

    protected class Widget
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
    }

    protected class CommandSourceInterceptor : DbCommandInterceptor
    {
        public List<CommandSource> CommandSources { get; } = [];

        public override DbCommand CommandInitialized(CommandEndEventData eventData, DbCommand result)
        {
            CommandSources.Add(eventData.CommandSource);
            return result;
        }
    }

    protected class StampedContext(DbContextOptions options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Stamped>(
                b =>
                {
                    b.Property(e => e.Id).ValueGeneratedNever();
                    b.Property(e => e.Version).HasDefaultValue(42).ValueGeneratedOnAddOrUpdate();
                });
    }

    protected class Stamped
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public int Version { get; set; }
    }

    protected class RatedContext(DbContextOptions options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Rated>(
                b =>
                {
                    b.Property(e => e.Id).ValueGeneratedNever();
                    b.Property(e => e.Score).HasConversion(new ValueConverter<Score, int?>(s => s.Points, v => new Score(v!.Value)));
                });
    }

    protected class Rated
    {
        public int Id { get; set; }
        public Score Score { get; set; } = null!;
    }

    protected class Score(int points)
    {
        public int Points { get; } = points;
    }

    protected class LabeledContext(DbContextOptions options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Labeled>(
                b =>
                {
                    b.Property(e => e.Id).ValueGeneratedNever();
                    b.Property(e => e.Label).HasConversion(
                        new ValueConverter<string?, string?>(
                            v => v == "<null>" ? null : v,
                            v => v ?? "<null>",
                            convertsNulls: true));
                });
    }

    protected class Labeled
    {
        public int Id { get; set; }
        public string? Label { get; set; }
    }

    protected class OrderContext(DbContextOptions options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Order>(
                b =>
                {
                    b.Property(e => e.Id).ValueGeneratedNever();
                    b.OwnsOne(e => e.ShipTo);
                });
    }

    protected class Order
    {
        public int Id { get; set; }
        public OrderAddress ShipTo { get; set; } = null!;
    }

    protected class OrderAddress
    {
        public string City { get; set; } = null!;
    }

    protected class ParcelContext(DbContextOptions options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Parcel>(
                b =>
                {
                    b.Property(e => e.Id).ValueGeneratedNever();
                    b.ComplexProperty(e => e.Size);
                });
    }

    protected class Parcel
    {
        public int Id { get; set; }
        public ParcelSize Size { get; set; } = null!;
    }

    protected class ParcelSize
    {
        public int Weight { get; set; }
    }
}
