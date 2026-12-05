// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel.DataAnnotations.Schema;

namespace Microsoft.EntityFrameworkCore.BulkUpdates;

public abstract class NonSharedModelBulkUpdatesRelationalTestBase(NonSharedFixture fixture) : NonSharedModelBulkUpdatesTestBase(fixture)
{
    protected override string NonSharedStoreName
        => "NonSharedModelBulkUpdatesTests";

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Delete_aggregate_root_when_table_sharing_with_non_owned_throws(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<Context28671>(
            onModelCreating: mb =>
            {
                mb.Entity<Owner>().HasOne<OtherReference>().WithOne().HasForeignKey<OtherReference>(e => e.Id);
                mb.Entity<OtherReference>().ToTable(nameof(Owner));
            });

        await AssertTranslationFailedWithDetails(
            RelationalStrings.ExecuteDeleteOnTableSplitting(nameof(Owner)),
            () => AssertDelete(
                async, contextFactory.CreateDbContext,
                context => context.Set<Owner>(), rowsAffectedCount: 0));
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Update_main_table_in_entity_with_entity_splitting(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<DbContext>(
            onModelCreating: mb => mb.Entity<Blog>()
                .ToTable("Blogs")
                .SplitToTable(
                    "BlogsPart1", tb =>
                    {
                        tb.Property(b => b.Title);
                        tb.Property(b => b.Rating);
                    }),
            seed: async context =>
            {
                context.Set<Blog>().Add(new Blog { Title = "SomeBlog" });
                await context.SaveChangesAsync();
            });

        await AssertUpdate(
            async,
            contextFactory.CreateDbContext,
            ss => ss.Set<Blog>(),
            s => s.SetProperty(b => b.CreationTimestamp, b => new DateTime(2020, 1, 1)),
            rowsAffectedCount: 1);
    }

    [Theory, MemberData(nameof(IsAsyncData))]
    public virtual async Task Update_non_main_table_in_entity_with_entity_splitting(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<DbContext>(
            onModelCreating: mb => mb.Entity<Blog>()
                .ToTable("Blogs")
                .SplitToTable(
                    "BlogsPart1", tb =>
                    {
                        tb.Property(b => b.Title);
                        tb.Property(b => b.Rating);
                    }),
            seed: async context =>
            {
                context.Set<Blog>().Add(new Blog { Title = "SomeBlog" });
                await context.SaveChangesAsync();
            });

        await AssertUpdate(
            async,
            contextFactory.CreateDbContext,
            ss => ss.Set<Blog>(),
            s => s
                .SetProperty(b => b.Title, b => b.Rating.ToString())
                .SetProperty(b => b.Rating, b => b.Title!.Length),
            rowsAffectedCount: 1);
    }

    [Theory, MemberData(nameof(IsAsyncData))] // #34677
    public virtual async Task Delete_with_view_mapping(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<Context34677>(seed: async context => await context.Seed());

        await AssertDelete(
            async,
            contextFactory.CreateDbContext,
            ss => ss.Foos,
            rowsAffectedCount: 1);
    }

    [Theory, MemberData(nameof(IsAsyncData))] // #34677
    public virtual async Task Update_with_view_mapping(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<Context34677>(seed: async context => await context.Seed());

        await AssertUpdate(
            async,
            contextFactory.CreateDbContext,
            ss => ss.Foos,
            s => s.SetProperty(f => f.Data, "Updated"),
            rowsAffectedCount: 1);
    }

    [Theory, MemberData(nameof(IsAsyncData))] // #34677
    public virtual async Task Update_complex_type_with_view_mapping(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<Context34677>(seed: async context => await context.Seed());

        await AssertUpdate(
            async,
            contextFactory.CreateDbContext,
            ss => ss.Foos,
            s => s.SetProperty(f => f.ComplexThing, new Context34677.ComplexThing { Prop1 = 3, Prop2 = 4 }),
            rowsAffectedCount: 1);
    }

    [Theory, MemberData(nameof(IsAsyncData))] // #34677
    public virtual async Task Update_complex_type_property_with_view_mapping(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<Context34677>(seed: async context => await context.Seed());

        await AssertUpdate(
            async,
            contextFactory.CreateDbContext,
            ss => ss.Foos,
            s => s.SetProperty(f => f.ComplexThing.Prop1, 6),
            rowsAffectedCount: 1);
    }

    [Fact]
    public virtual async Task ExecuteUpdate_complex_property_of_json_owned_reference()
    {
        var contextFactory = await InitializeNonSharedTest<ContextOwnedComplexProperties>(
            onModelCreating: mb => mb.Entity<ContextOwnedComplexProperties.Owner>().OwnsOne(e => e.Owned, ob => ob.ToJson()),
            seed: c => c.SeedAsync());

        using var context = contextFactory.CreateDbContext();

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => context.Owners.ExecuteUpdateAsync(s => s.SetProperty(e => e.Owned.Address.City, "Melbourne")));

        Assert.Equal(
            RelationalStrings.ExecuteOperationOnOwnedJsonIsNotSupported("ExecuteUpdate", "Owned"),
            Assert.IsType<InvalidOperationException>(exception.InnerException).Message);
    }

    protected class Context34677(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Foo> Foos
            => Set<Foo>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Foo>(eb => eb
                .ToTable("Blogs")
                .ToView("BlogsView")
                .ComplexProperty(b => b.ComplexThing).IsRequired());

        public async Task Seed()
        {
            Add(
                new Foo
                {
                    Id = 1,
                    Data = "Data",
                    ComplexThing = new ComplexThing { Prop1 = 1, Prop2 = 2 }
                });
            await SaveChangesAsync();
        }

        public class Foo
        {
            [DatabaseGenerated(DatabaseGeneratedOption.None)]
            public int Id { get; set; }

            public string? Data { get; set; }
            public ComplexThing ComplexThing { get; set; } = null!;
        }

        public class ComplexThing
        {
            public int Prop1 { get; set; }
            public int Prop2 { get; set; }
        }
    }

    [Theory, MemberData(nameof(IsAsyncData))] // #39714
    public virtual async Task Update_with_left_join_to_group_by_projection(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<Context39714>(seed: async context => await context.Seed());

        await TestHelpers.ExecuteWithStrategyInTransactionAsync(
            contextFactory.CreateDbContext,
            UseTransaction,
            async context =>
            {
                var aggQ = from r in context.Records
                           group r by r.PartId into g
                           select new
                           {
                               PartId = g.Key,
                               NormalHours = (decimal?)g.Sum(r => r.Hours),
                               Count = g.Count()
                           };

                var query = from pe in context.Parts
                            join a in aggQ on pe.Id equals a.PartId into ljg
                            from lj in ljg.DefaultIfEmpty()
                            select new { Part = pe, Agg = lj };

                var rowsAffected = async
                    ? await query.ExecuteUpdateAsync(u => u
                        .SetProperty(x => x.Part.NormalHours, x => x.Agg.NormalHours.GetValueOrDefault()))
                    : query.ExecuteUpdate(u => u
                        .SetProperty(x => x.Part.NormalHours, x => x.Agg.NormalHours.GetValueOrDefault()));

                Assert.Equal(2, rowsAffected);

                var parts = await context.Parts.AsNoTracking().OrderBy(p => p.Id).ToListAsync();
                Assert.Equal(2, parts.Count);
                Assert.Equal(15m, parts[0].NormalHours);
                Assert.Equal(0m, parts[1].NormalHours);
            });
    }

    [Theory, MemberData(nameof(IsAsyncData))] // #39714
    public virtual async Task Update_with_left_join_to_group_by_dto_projection(bool async)
    {
        var contextFactory = await InitializeNonSharedTest<Context39714>(seed: async context => await context.Seed());

        await TestHelpers.ExecuteWithStrategyInTransactionAsync(
            contextFactory.CreateDbContext,
            UseTransaction,
            async context =>
            {
                var aggQ = from r in context.Records
                           group r by r.PartId into g
                           select new Context39714.AggDto
                           {
                               PartId = g.Key,
                               NormalHours = (decimal?)g.Sum(r => r.Hours),
                               Count = g.Count()
                           };

                var query = from pe in context.Parts
                            join a in aggQ on pe.Id equals a.PartId into ljg
                            from lj in ljg.DefaultIfEmpty()
                            select new { Part = pe, Agg = lj };

                var rowsAffected = async
                    ? await query.ExecuteUpdateAsync(u => u
                        .SetProperty(x => x.Part.RecordCount, x => (int?)x.Agg.Count))
                    : query.ExecuteUpdate(u => u
                        .SetProperty(x => x.Part.RecordCount, x => (int?)x.Agg.Count));

                Assert.Equal(2, rowsAffected);

                var parts = await context.Parts.AsNoTracking().OrderBy(p => p.Id).ToListAsync();
                Assert.Equal(2, parts.Count);
                Assert.Equal(2, parts[0].RecordCount);
                Assert.Null(parts[1].RecordCount);
            });
    }

    protected class Context39714(DbContextOptions options) : DbContext(options)
    {
        public DbSet<Part> Parts => Set<Part>();
        public DbSet<Record> Records => Set<Record>();

        public async Task Seed()
        {
            Parts.AddRange(
                new Part { Id = 1, NormalHours = 99m, RecordCount = 99 },
                new Part { Id = 2, NormalHours = 99m, RecordCount = 99 });
            Records.AddRange(
                new Record { Id = 1, PartId = 1, Hours = 10m },
                new Record { Id = 2, PartId = 1, Hours = 5m });
            await SaveChangesAsync();
        }

        public class Part
        {
            [DatabaseGenerated(DatabaseGeneratedOption.None)]
            public int Id { get; set; }

            [Precision(18, 2)]
            public decimal NormalHours { get; set; }
            public int? RecordCount { get; set; }
        }

        public class Record
        {
            [DatabaseGenerated(DatabaseGeneratedOption.None)]
            public int Id { get; set; }

            public int PartId { get; set; }

            [Precision(18, 2)]
            public decimal Hours { get; set; }
        }

        public class AggDto
        {
            public int PartId { get; set; }
            public decimal? NormalHours { get; set; }
            public int Count { get; set; }
        }
    }

    #region HelperMethods

    protected static async Task AssertTranslationFailedWithDetails(string details, Func<Task> query)
    {
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(query);
        Assert.StartsWith(CoreStrings.NonQueryTranslationFailed("")[..^1], exception.Message);
        var innerException = Assert.IsType<InvalidOperationException>(exception.InnerException);
        Assert.Equal(details, innerException.Message);
    }

    public override void UseTransaction(DatabaseFacade facade, IDbContextTransaction transaction)
        => facade.UseTransaction(transaction.GetDbTransaction());

    protected TestSqlLoggerFactory TestSqlLoggerFactory
        => (TestSqlLoggerFactory)ListLoggerFactory;

    #endregion
}
