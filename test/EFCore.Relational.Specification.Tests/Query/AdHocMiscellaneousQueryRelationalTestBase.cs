// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json;
using NameSpace1;

namespace Microsoft.EntityFrameworkCore.Query
{
    public abstract class AdHocMiscellaneousQueryRelationalTestBase(NonSharedFixture fixture) : AdHocMiscellaneousQueryTestBase(fixture)
    {
        protected TestSqlLoggerFactory TestSqlLoggerFactory
            => (TestSqlLoggerFactory)ListLoggerFactory;

        protected void ClearLog()
            => TestSqlLoggerFactory.Clear();

        protected void AssertSql(params string[] expected)
            => TestSqlLoggerFactory.AssertBaseline(expected);

        protected abstract DbContextOptionsBuilder SetParameterizedCollectionMode(
            DbContextOptionsBuilder optionsBuilder,
            ParameterTranslationMode parameterizedCollectionMode);

        #region 39782

        [Theory, MemberData(nameof(IsAsyncData))]
        public virtual async Task Projection_cast_between_time_types_with_same_store_type(bool async)
        {
            var contextFactory = await InitializeNonSharedTest<TimeContext39782>(
                seed: async context =>
                {
                    context.Events.AddRange(
                        new TimeContext39782.Event { Time = new TimeOnly(1, 2, 3) },
                        new TimeContext39782.Event { Time = new TimeOnly(12, 34, 56) });
                    await context.SaveChangesAsync();
                });
            using var context = contextFactory.CreateDbContext();
            ClearLog();

            var query = context.Events.OrderBy(e => e.Id).Select(e => (TimeSpan)(object)e.Time);
            var results = async ? await query.ToListAsync() : query.ToList();
            Assert.Equal([new TimeSpan(1, 2, 3), new TimeSpan(12, 34, 56)], results);
        }

        protected class TimeContext39782(DbContextOptions options) : DbContext(options)
        {
            public DbSet<Event> Events => Set<Event>();

            public class Event
            {
                public int Id { get; set; }
                public TimeOnly Time { get; set; }
            }
        }

        #endregion

        #region Buffered queries

        [Theory, MemberData(nameof(IsAsyncData))]
        public virtual async Task Projection_with_nullable_and_converted_values(bool async)
        {
            var factory = await CreateBufferedFactory();
            await using var context = factory.CreateDbContext();
            var query = context.Rows.OrderBy(e => e.Id).Select(e => new { e.Id, e.Name, e.Number, e.Status });
            var rows = async ? await query.ToListAsync() : query.ToList();

            Assert.Collection(
                rows,
                row => { Assert.Equal(1, row.Id); Assert.Equal("one", row.Name); Assert.Null(row.Number); Assert.Equal(BufferedStatus.First, row.Status); },
                row => { Assert.Equal(2, row.Id); Assert.Equal("two", row.Name); Assert.Equal(42, row.Number); Assert.Equal(BufferedStatus.Second, row.Status); });
        }

        [Theory, MemberData(nameof(IsAsyncData))]
        public virtual async Task FromSql_with_reordered_columns(bool async)
        {
            var factory = await CreateBufferedFactory();
            await using var context = factory.CreateDbContext();
            var query = context.Rows.FromSqlRaw("""SELECT "Status", "Number", "Name", "Id" FROM "Rows" """).AsNoTracking();
            var rows = async ? await query.ToListAsync() : query.ToList();
            rows.Sort((left, right) => left.Id.CompareTo(right.Id));

            Assert.Collection(
                rows,
                row => { Assert.Equal(1, row.Id); Assert.Equal("one", row.Name); Assert.Null(row.Number); Assert.Equal(BufferedStatus.First, row.Status); },
                row => { Assert.Equal(2, row.Id); Assert.Equal("two", row.Name); Assert.Equal(42, row.Number); Assert.Equal(BufferedStatus.Second, row.Status); });
        }

        [Theory, MemberData(nameof(IsAsyncData))]
        public virtual async Task Split_query_with_collection(bool async)
        {
            var factory = await CreateBufferedFactory();
            await using var context = factory.CreateDbContext();
            var query = context.Rows.AsNoTracking().Include(e => e.Children).AsSplitQuery().OrderBy(e => e.Id);
            var rows = async ? await query.ToListAsync() : query.ToList();

            Assert.Collection(
                rows,
                row => { Assert.Equal(1, row.Id); Assert.Equal("child", Assert.Single(row.Children).Name); },
                row => { Assert.Equal(2, row.Id); Assert.Empty(row.Children); });
        }

        private Task<ContextFactory<BufferedContext>> CreateBufferedFactory()
            => InitializeNonSharedTest<BufferedContext>(
                addServices: services => services.AddScoped<IExecutionStrategyFactory, BufferingStrategyFactory>(),
                seed: async context =>
                {
                    context.Rows.AddRange(
                        new BufferedRow { Id = 1, Name = "one", Status = BufferedStatus.First, Children = [new BufferedChild { Id = 3, Name = "child" }] },
                        new BufferedRow { Id = 2, Name = "two", Number = 42, Status = BufferedStatus.Second });
                    await context.SaveChangesAsync();
                },
                createTestStore: () => NonSharedTestStoreFactory.Create("BufferedQuery"));

        public class BufferedContext(DbContextOptions options) : DbContext(options)
        {
            public DbSet<BufferedRow> Rows => Set<BufferedRow>();

            protected override void OnModelCreating(ModelBuilder modelBuilder)
            {
                modelBuilder.Entity<BufferedRow>().Property(e => e.Id).ValueGeneratedNever();
                modelBuilder.Entity<BufferedRow>().Property(e => e.Status).HasConversion<string>();
                modelBuilder.Entity<BufferedChild>().Property(e => e.Id).ValueGeneratedNever();
            }
        }

        public class BufferedRow
        {
            public int Id { get; set; }
            public string Name { get; set; } = null!;
            public int? Number { get; set; }
            public BufferedStatus Status { get; set; }
            public List<BufferedChild> Children { get; set; } = [];
        }

        public class BufferedChild
        {
            public int Id { get; set; }
            public int BufferedRowId { get; set; }
            public string Name { get; set; } = null!;
        }

        public enum BufferedStatus
        {
            First,
            Second
        }

        public class BufferingStrategyFactory(ExecutionStrategyDependencies dependencies) : IExecutionStrategyFactory
        {
            public IExecutionStrategy Create()
                => new BufferingStrategy(dependencies);
        }

        public class BufferingStrategy(ExecutionStrategyDependencies dependencies) : ExecutionStrategy(dependencies, 1, TimeSpan.Zero)
        {
            protected override bool ShouldRetryOn(Exception exception)
                => false;
        }

        #endregion

        #region 2951

        [Fact]
        public virtual async Task Query_when_null_key_in_database_should_throw()
        {
            var contextFactory = await InitializeNonSharedTest<Context2951>(
                onConfiguring: o => o.EnableDetailedErrors(),
                seed: Seed2951);

            using var context = contextFactory.CreateDbContext();

            Assert.Equal(
                RelationalStrings.ErrorMaterializingPropertyNullReference(nameof(Context2951.ZeroKey2951), "Id", typeof(int)),
                (await Assert.ThrowsAsync<InvalidOperationException>(() => context.ZeroKeys.ToListAsync())).Message);
        }

        protected abstract Task Seed2951(Context2951 context);

        protected class Context2951(DbContextOptions options) : DbContext(options)
        {
            protected override void OnModelCreating(ModelBuilder modelBuilder)
                => modelBuilder.Entity<ZeroKey2951>().ToTable("ZeroKey", t => t.ExcludeFromMigrations())
                    .Property(z => z.Id).ValueGeneratedNever();

            public DbSet<ZeroKey2951> ZeroKeys { get; set; } = null!;

            public class ZeroKey2951
            {
                public int Id { get; set; }
            }
        }

        #endregion

        #region 11818

        [Fact]
        public virtual async Task GroupJoin_Anonymous_projection_GroupBy_Aggregate_join_elimination()
        {
            var contextFactory = await InitializeNonSharedTest<Context11818>(
                onConfiguring:
                o => o.ConfigureWarnings(w => w.Log(CoreEventId.FirstWithoutOrderByAndFilterWarning)));

            using (var context = contextFactory.CreateDbContext())
            {
                var query = (from e in context.Set<Context11818.Entity11818>()
                             join a in context.Set<Context11818.AnotherEntity11818>()
                                 on e.Id equals a.Id into grouping
                             from a in grouping.DefaultIfEmpty()
                             select new { ename = e.Name, aname = a.Name })
                    .GroupBy(g => g.aname)
                    .Select(g => new { g.Key, cnt = g.Count() + 5 })
                    .ToList();

                Assert.Empty(query);
            }

            using (var context = contextFactory.CreateDbContext())
            {
                var query = (from e in context.Set<Context11818.Entity11818>()
                             join a in context.Set<Context11818.AnotherEntity11818>()
                                 on e.Id equals a.Id into grouping
                             from a in grouping.DefaultIfEmpty()
                             join m in context.Set<Context11818.MaumarEntity11818>()
                                 on e.Id equals m.Id into grouping2
                             from m in grouping2.DefaultIfEmpty()
                             select new { aname = a.Name, mname = m.Name })
                    .GroupBy(g => new { g.aname, g.mname })
                    .Select(g => new { MyKey = g.Key.aname, cnt = g.Count() + 5 })
                    .ToList();

                Assert.Empty(query);
            }

            using (var context = contextFactory.CreateDbContext())
            {
                var query = (from e in context.Set<Context11818.Entity11818>()
                             join a in context.Set<Context11818.AnotherEntity11818>()
                                 on e.Id equals a.Id into grouping
                             from a in grouping.DefaultIfEmpty()
                             join m in context.Set<Context11818.MaumarEntity11818>()
                                 on e.Id equals m.Id into grouping2
                             from m in grouping2.DefaultIfEmpty()
                             select new { aname = a.Name, mname = m.Name })
                    .OrderBy(g => g.aname)
                    .GroupBy(g => new { g.aname, g.mname })
                    .Select(g => new { MyKey = g.Key.aname, cnt = g.Key.mname }).FirstOrDefault();

                Assert.Null(query);
            }
        }

        protected class Context11818(DbContextOptions options) : DbContext(options)
        {
            protected override void OnModelCreating(ModelBuilder modelBuilder)
            {
                modelBuilder.Entity<Entity11818>().ToTable("Table");
                modelBuilder.Entity<AnotherEntity11818>().ToTable("Table");
                modelBuilder.Entity<MaumarEntity11818>().ToTable("Table");

                modelBuilder.Entity<Entity11818>()
                    .HasOne<AnotherEntity11818>()
                    .WithOne()
                    .HasForeignKey<AnotherEntity11818>(b => b.Id);

                modelBuilder.Entity<Entity11818>()
                    .HasOne<MaumarEntity11818>()
                    .WithOne()
                    .HasForeignKey<MaumarEntity11818>(b => b.Id);
            }

            public class Entity11818
            {
                public int Id { get; set; }
                public string? Name { get; set; }
            }

            public class AnotherEntity11818
            {
                public int Id { get; set; }
                public string? Name { get; set; }
                public bool Exists { get; set; }
            }

            public class MaumarEntity11818
            {
                public int Id { get; set; }
                public string? Name { get; set; }
                public bool Exists { get; set; }
            }
        }

        #endregion

        #region 23981

        [Theory, MemberData(nameof(IsAsyncData))]
        public virtual async Task Multiple_different_entity_type_from_different_namespaces(bool async)
        {
            var contextFactory = await InitializeNonSharedTest<Context23981>();
            using var context = contextFactory.CreateDbContext();
            //var good1 = context.Set<NameSpace1.TestQuery>().FromSqlRaw(@"SELECT 1 AS MyValue").ToList(); // OK
            //var good2 = context.Set<NameSpace2.TestQuery>().FromSqlRaw(@"SELECT 1 AS MyValue").ToList(); // OK
            var bad = context.Set<TestQuery>().FromSqlRaw(@"SELECT cast(null as int) AS MyValue").ToList(); // Exception
        }

        protected class Context23981(DbContextOptions options) : DbContext(options)
        {
            protected override void OnModelCreating(ModelBuilder modelBuilder)
            {
                var mb = modelBuilder.Entity(typeof(TestQuery));

                mb.HasBaseType((Type)null!);
                mb.HasNoKey();
                mb.ToTable((string)null!);

                mb = modelBuilder.Entity(typeof(NameSpace2.TestQuery));

                mb.HasBaseType((Type)null!);
                mb.HasNoKey();
                mb.ToTable((string)null!);
            }
        }

        #endregion

        #region 27954

        [Theory, MemberData(nameof(IsAsyncData))]
        public virtual async Task StoreType_for_UDF_used(bool async)
        {
            var contextFactory = await InitializeNonSharedTest<Context27954>();
            using var context = contextFactory.CreateDbContext();

            var date = new DateTime(2012, 12, 12);
            var query1 = context.Set<Context27954.MyEntity>().Where(x => x.SomeDate == date);
            var query2 = context.Set<Context27954.MyEntity>().Where(x => Context27954.MyEntity.Modify(x.SomeDate) == date);

            if (async)
            {
                await query1.ToListAsync();
                await Assert.ThrowsAnyAsync<Exception>(() => query2.ToListAsync());
            }
            else
            {
                query1.ToList();
                Assert.ThrowsAny<Exception>(() => query2.ToList());
            }
        }

        protected class Context27954(DbContextOptions options) : DbContext(options)
        {
            public DbSet<MyEntity> MyEntities { get; set; } = null!;

            protected override void OnModelCreating(ModelBuilder modelBuilder)
                => modelBuilder
                    .HasDbFunction(typeof(MyEntity).GetMethod(nameof(MyEntity.Modify))!)
                    .HasName("ModifyDate")
                    .HasStoreType("datetime")
                    .HasSchema("dbo");

            public class MyEntity
            {
                public int Id { get; set; }

                [Column(TypeName = "datetime")]
                public DateTime SomeDate { get; set; }

                public static DateTime Modify(DateTime date)
                    => throw new NotSupportedException();
            }
        }

        #endregion

        #region 34752

        [Fact]
        public virtual async Task Mapping_JsonElement_property_throws_a_meaningful_exception()
        {
            var message = (await Assert.ThrowsAsync<InvalidOperationException>(() => InitializeNonSharedTest<Context34752>())).Message;

            Assert.Equal(
                CoreStrings.PropertyNotAdded(nameof(Context34752.Entity), nameof(Context34752.Entity.Json), nameof(JsonElement)),
                message);
        }

        protected class Context34752(DbContextOptions options) : DbContext(options)
        {
            public DbSet<Entity> Entities { get; set; } = null!;

            public class Entity
            {
                public int Id { get; set; }
                public JsonElement Json { get; set; }
            }
        }

        #endregion

        #region Inlined redacting

        [Theory, MemberData(nameof(InlinedRedactingData))]
        public virtual async Task Check_inlined_constants_redacting(bool async, bool enableSensitiveDataLogging)
        {
            var contextFactory = await InitializeNonSharedTest<InlinedRedactingContext>(
                onConfiguring: o =>
                {
                    SetParameterizedCollectionMode(o, ParameterTranslationMode.Constant);
                    o.EnableSensitiveDataLogging(enableSensitiveDataLogging);
                });
            using var context = contextFactory.CreateDbContext();

            var id = 1;
            var ids = new[] { id, 2, 3 };
            var query1 = context.TestEntities.Where(x => ids.Contains(x.Id));
            var query2 = context.TestEntities.Where(x => ids.Where(y => y == x.Id).Any());
            var query3 = context.TestEntities.Where(x => EF.Constant(id) == x.Id);

            if (async)
            {
                await query1.ToListAsync();
                await query2.ToListAsync();
                await query3.ToListAsync();
            }
            else
            {
                query1.ToList();
                query2.ToList();
                query3.ToList();
            }
        }

        protected class InlinedRedactingContext(DbContextOptions options) : DbContext(options)
        {
            public DbSet<TestEntity> TestEntities { get; set; } = null!;

            public class TestEntity
            {
                public int Id { get; set; }
                public string Name { get; set; } = null!;
            }
        }

        public static readonly IEnumerable<object[]> InlinedRedactingData = [[true, true], [true, false], [false, true], [false, false]];

        #endregion

        #region 36311

        [Theory, MemberData(nameof(IsAsyncData))]
        public virtual async Task Entity_equality_with_Contains_and_Parameter(bool async)
        {
            var contextFactory = await InitializeNonSharedTest<Context36311>(
                onConfiguring: o => SetParameterizedCollectionMode(o, ParameterTranslationMode.Parameter));
            using var context = contextFactory.CreateDbContext();

            List<Context36311.BlogDetails> details = [new() { Id = 1 }, new() { Id = 2 }];
            var query = context.Blogs.Where(b => details.Contains(b.Details!));

            var result = async
                ? await query.ToListAsync()
                : query.ToList();
        }

        protected class Context36311(DbContextOptions options) : DbContext(options)
        {
            public DbSet<Blog> Blogs { get; set; } = null!;

            public class Blog
            {
                public int Id { get; set; }
                public string? Name { get; set; }

                public BlogDetails? Details { get; set; }
            }

            public class BlogDetails
            {
                public int Id { get; set; }
                public string? Name { get; set; }
            }
        }

        #endregion

        #region 32735

        [Theory]
        [InlineData(ParameterTranslationMode.Constant)]
        [InlineData(ParameterTranslationMode.Parameter)]
        [InlineData(ParameterTranslationMode.MultipleParameters)]
        public virtual async Task Contains_does_not_match_string_values_that_do_not_fit(ParameterTranslationMode mode)
        {
            var contextFactory = await InitializeNonSharedTest<Context32735>(
                onConfiguring: o => SetParameterizedCollectionMode(o, mode),
                seed: c => c.SeedAsync());
            using var context = contextFactory.CreateDbContext();

            var codes = new[] { "INVALID", "AB" };
            var items = await context.SampleItems.Where(x => codes.Contains(x.Code)).ToListAsync();

            Assert.Equal(2, Assert.Single(items).Id);
        }

        [Theory, MemberData(nameof(IsAsyncData))]
        public virtual async Task Contains_does_not_match_filtered_string_values_that_do_not_fit(bool async)
        {
            var contextFactory = await InitializeNonSharedTest<Context32735>(
                onConfiguring: o => SetParameterizedCollectionMode(o, ParameterTranslationMode.Parameter),
                seed: c => c.SeedAsync());
            using var context = contextFactory.CreateDbContext();

            var codes = new[] { "INVALID", "AB" };
            var query = context.SampleItems.Where(x => codes.Where(code => code == x.Code).Contains(x.Code));
            var items = async ? await query.ToListAsync() : query.ToList();

            Assert.Equal(2, Assert.Single(items).Id);
        }

        protected class Context32735(DbContextOptions options) : DbContext(options)
        {
            public DbSet<SampleItem> SampleItems { get; set; } = null!;

            protected override void OnModelCreating(ModelBuilder modelBuilder)
                => modelBuilder.Entity<SampleItem>(b =>
                {
                    b.Property(e => e.Id).ValueGeneratedNever();
                    b.Property(e => e.Code).HasMaxLength(2);
                    b.Property(e => e.Value).HasPrecision(10, 0);
                });

            public Task SeedAsync()
            {
                SampleItems.AddRange(
                    new SampleItem { Id = 1, Code = "IN", Value = 10m },
                    new SampleItem { Id = 2, Code = "AB", Value = 20m });
                return SaveChangesAsync();
            }

            public class SampleItem
            {
                public int Id { get; set; }
                public string Code { get; set; } = null!;
                public decimal Value { get; set; }
            }
        }

        #endregion

        #region 39146

        [Theory, MemberData(nameof(IsAsyncData))]
        public virtual async Task String_conversion_on_string_converted_enum_projection(bool async)
        {
            var contextFactory = await InitializeNonSharedTest<Context39146>(
                seed: async context =>
                {
                    context.Users.AddRange(
                        new Context39146.User { Role = Context39146.Role.Admin, NullableRole = Context39146.Role.User },
                        new Context39146.User { Role = Context39146.Role.User });
                    await context.SaveChangesAsync();
                });
            using var context = contextFactory.CreateDbContext();
            ClearLog();

            var users = context.Users.OrderBy(u => u.Id);
            var toStringQuery = users.Select(u => u.Role.ToString());
            Assert.Equal(["Admin", "User"], async ? await toStringQuery.ToListAsync() : toStringQuery.ToList());

            var nullableQuery = users.Where(u => u.NullableRole != null).Select(u => u.NullableRole.ToString());
            Assert.Equal(["User"], async ? await nullableQuery.ToListAsync() : nullableQuery.ToList());

            var convertQuery = users.Select(u => Convert.ToString(u.Role));
            Assert.Equal(["Admin", "User"], async ? await convertQuery.ToListAsync() : convertQuery.ToList());

            var castQuery = users.Select(u => (string)(object)u.Role);
            Assert.Equal(["Admin", "User"], async ? await castQuery.ToListAsync() : castQuery.ToList());

            var filteredQuery = users.Where(u => u.Role.ToString() == "Admin").Select(u => u.Role.ToString());
            Assert.Equal(["Admin"], async ? await filteredQuery.ToListAsync() : filteredQuery.ToList());

            var containsQuery = users.Where(u => u.Role.ToString().Contains("Adm")).Select(u => u.Role.ToString());
            Assert.Equal(["Admin"], async ? await containsQuery.ToListAsync() : containsQuery.ToList());
        }

        protected class Context39146(DbContextOptions options) : DbContext(options)
        {
            public DbSet<User> Users { get; set; } = null!;

            protected override void OnModelCreating(ModelBuilder modelBuilder)
            {
                modelBuilder.Entity<User>().Property(u => u.Role).HasConversion<string>();
                modelBuilder.Entity<User>().Property(u => u.NullableRole).HasConversion<string>();
            }

            public class User
            {
                public int Id { get; set; }
                public Role Role { get; set; }
                public Role? NullableRole { get; set; }
            }

            public enum Role
            {
                User,
                Admin
            }
        }

        #endregion

        #region 36247

        [Theory, MemberData(nameof(IsAsyncData))]
        public virtual async Task Like_on_value_converted_string_column_does_not_produce_cast(bool async)
        {
            var contextFactory = await InitializeNonSharedTest<Context36247>(
                seed: async ctx =>
                {
                    ctx.Users.AddRange(
                        new Context36247.User { Name = new Context36247.FullName("Name1") },
                        new Context36247.User { Name = new Context36247.FullName("Name2") });
                    await ctx.SaveChangesAsync();
                });
            using var context = contextFactory.CreateDbContext();

            var query = context.Users.Where(x => EF.Functions.Like(x.Name, "Name%"));

            var result = async
                ? await query.ToListAsync()
                : [.. query];

            Assert.Equal(2, result.Count);
        }

        protected class Context36247(DbContextOptions options) : DbContext(options)
        {
            public DbSet<User> Users { get; set; } = null!;

            protected override void OnModelCreating(ModelBuilder modelBuilder)
                => modelBuilder.Entity<User>().Property(e => e.Name)
                    .HasConversion(v => v.Value, v => new FullName(v));

            public class User
            {
                public int Id { get; set; }
                public FullName Name { get; set; }
            }

            public readonly record struct FullName(string Value)
            {
                public static implicit operator string(FullName fullName)
                    => fullName.Value;
            }
        }

        #endregion

        #region 30915

        // Characterization (golden-master) tests for LEFT JOIN / DefaultIfEmpty / LeftJoin-operator
        // shapes that project a NON-ENTITY (anon type / DTO / struct / GroupBy-aggregate) from the
        // nullable side. EVERY test asserts the ACTUAL behavior: if the query works, it asserts the
        // correct results; if it throws / fails to translate, it asserts that failure. Tests that
        // still fail are flagged with "#30915 TODO" so they can be flipped to assert results once the
        // underlying issue is fixed. Run on BOTH SQLite and SQL Server (identical behavior on both);
        // the passing whole-object shapes also assert provider SQL baselines in the derived classes.
        //
        // Coverage boundary of the #30915 fix
        // ------------------------------------
        // COVERED (these tests assert correct results): direct whole-object projection of a left-joined
        //   non-entity, via both GroupJoin+DefaultIfEmpty and the LeftJoin operator -- including
        //   member-init DTO, mutable struct / record struct (MemberInit-bound), constructor-bound
        //   ValueTuple/Tuple (folded via the closed ValueTuple/Tuple contract), nested anonymous wrapper,
        //   client-side null-checks of the projection, Distinct and Take after the join, and projections
        //   with nullable/string members. The whole non-entity object correctly materializes as null (or,
        //   for a MemberInit-bound value type, a zeroed default(T) -- matching LINQ-to-Objects
        //   DefaultIfEmpty semantics for a value-type sequence, which never yields a true null) on a
        //   no-match (a synthetic "marker" column is added inside the LEFT JOIN subquery so the shaper can
        //   distinguish a no-match row from a matched row whose members happen to be null). A second join
        //   after the DefaultIfEmpty, and GroupBy applied after the left join then reduced via a to-one
        //   subquery / FirstOrDefault, also correctly materialize the whole non-entity object as null on a
        //   no-match (the marker survives the shaper rebuild across the subsequent join / grouping).
        //   The same holds for RightJoin, where the OUTER side is the nullable one, when the outer is a GroupBy and/or
        //   Distinct (optionally with Take over the GroupBy); a MemberInit DTO outer and a subsequent LeftJoin are covered too.
        // DEFERRED (still failing, tracked as #30915 follow-ups; these tests assert the throw /
        //   translation failure): constructor-bound (read-only) reference-type DTO and positional record
        //   struct (fail to translate: ReplacingExpressionVisitor's constructor-parameter fold is
        //   deliberately restricted to ValueTuple/Tuple -- see ValueTuple_whole_object_from_nullable_side --
        //   since only those BCL types have a closed, guaranteed constructor-to-property contract; an
        //   arbitrary named type's "matching name" convention can't be verified and could silently fold to
        //   the wrong value for a transforming constructor); plain inner with no aggregate / no
        //   pushdown (including a plain RightJoin outer, one with only Where/Take over a plain Select, and one that is already a
        //   join result); and a GroupBy followed by a client-evaluated Select (a pre-existing limitation of
        //   LEFT JOIN as well); and server-side OrderBy/Where null-checks against the
        //   whole non-entity projection.

        #region Category A: whole non-entity object projected from the nullable side

        [Fact]
        public virtual async Task Anon_whole_object_GroupJoin_DefaultIfEmpty()
        {
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .GroupBy(r => r.PickupStatusId, (k, els) => new { pickupStatusId = k, Count = els.Count() });

            var query = from s in context.Statuses
                        join c in categories on s.PickupStatusId equals c.pickupStatusId into g
                        from countInfo in g.DefaultIfEmpty()
                        orderby s.PickupStatusId
                        select new { s.PickupStatusId, countInfo };

            var result = await query.ToListAsync();

            Assert.Equal(3, result.Count);

            // status 1 -> matched, Count 2
            Assert.Equal(1, result[0].PickupStatusId);
            Assert.NotNull(result[0].countInfo);
            Assert.Equal(1, result[0].countInfo!.pickupStatusId);
            Assert.Equal(2, result[0].countInfo!.Count);

            // status 2 -> no match, whole non-entity object is null
            Assert.Equal(2, result[1].PickupStatusId);
            Assert.Null(result[1].countInfo);

            // status 3 -> matched, Count 1
            Assert.Equal(3, result[2].PickupStatusId);
            Assert.NotNull(result[2].countInfo);
            Assert.Equal(3, result[2].countInfo!.pickupStatusId);
            Assert.Equal(1, result[2].countInfo!.Count);
        }

        [Fact]
        public virtual async Task Anon_whole_object_LeftJoin_operator()
        {
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .GroupBy(r => r.PickupStatusId, (k, els) => new { pickupStatusId = k, Count = els.Count() });

            var query = context.Statuses
                .LeftJoin(categories, s => s.PickupStatusId, c => c.pickupStatusId, (s, countInfo) => new { s.PickupStatusId, countInfo })
                .OrderBy(e => e.PickupStatusId);

            var result = await query.ToListAsync();

            Assert.Equal(3, result.Count);

            // status 1 -> matched, Count 2
            Assert.Equal(1, result[0].PickupStatusId);
            Assert.NotNull(result[0].countInfo);
            Assert.Equal(1, result[0].countInfo!.pickupStatusId);
            Assert.Equal(2, result[0].countInfo!.Count);

            // status 2 -> no match, whole non-entity object is null
            Assert.Equal(2, result[1].PickupStatusId);
            Assert.Null(result[1].countInfo);

            // status 3 -> matched, Count 1
            Assert.Equal(3, result[2].PickupStatusId);
            Assert.NotNull(result[2].countInfo);
            Assert.Equal(3, result[2].countInfo!.pickupStatusId);
            Assert.Equal(1, result[2].countInfo!.Count);
        }

        [Fact]
        public virtual async Task Anon_client_null_check_GroupJoin()
        {
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .GroupBy(r => r.PickupStatusId, (k, els) => new { pickupStatusId = k, Count = els.Count() });

            var query = from s in context.Statuses
                        join c in categories on s.PickupStatusId equals c.pickupStatusId into g
                        from countInfo in g.DefaultIfEmpty()
                        orderby s.PickupStatusId
                        select new { s.PickupStatusId, Count = countInfo == null ? 0 : countInfo.Count };

            var result = await query.ToListAsync();

            Assert.Equal(3, result.Count);
            // matched -> count; no-match (status 2) -> client null-check yields 0
            Assert.Equal((1, 2), (result[0].PickupStatusId, result[0].Count));
            Assert.Equal((2, 0), (result[1].PickupStatusId, result[1].Count));
            Assert.Equal((3, 1), (result[2].PickupStatusId, result[2].Count));
        }

        [Fact]
        public virtual async Task Anon_client_null_check_LeftJoin_operator()
        {
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .GroupBy(r => r.PickupStatusId, (k, els) => new { pickupStatusId = k, Count = els.Count() });

            var query = context.Statuses
                .LeftJoin(
                    categories, s => s.PickupStatusId, c => c.pickupStatusId,
                    (s, countInfo) => new { s.PickupStatusId, Count = countInfo == null ? 0 : countInfo.Count })
                .OrderBy(e => e.PickupStatusId);

            var result = await query.ToListAsync();

            Assert.Equal(3, result.Count);
            // matched -> count; no-match (status 2) -> client null-check yields 0
            Assert.Equal((1, 2), (result[0].PickupStatusId, result[0].Count));
            Assert.Equal((2, 0), (result[1].PickupStatusId, result[1].Count));
            Assert.Equal((3, 1), (result[2].PickupStatusId, result[2].Count));
        }

        [Fact] // CONTROL: member access with nullable cast, likely works
        public virtual async Task Anon_member_only_nullable_cast()
        {
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .GroupBy(r => r.PickupStatusId, (k, els) => new { pickupStatusId = k, Count = els.Count() });

            var query = from s in context.Statuses
                        join c in categories on s.PickupStatusId equals c.pickupStatusId into g
                        from countInfo in g.DefaultIfEmpty()
                        orderby s.PickupStatusId
                        select new { s.PickupStatusId, Count = (int?)countInfo.Count };

            var result = await query.ToListAsync();

            Assert.Equal(3, result.Count);
            Assert.Equal((1, (int?)2), (result[0].PickupStatusId, result[0].Count));
            Assert.Equal((2, (int?)null), (result[1].PickupStatusId, result[1].Count));
            Assert.Equal((3, (int?)1), (result[2].PickupStatusId, result[2].Count));
        }

        [Fact]
        public virtual async Task Dto_memberinit_whole_object_LeftJoin()
        {
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .GroupBy(r => r.PickupStatusId, (k, els) => new Context30915.CountDto30915 { PickupStatusId = k, Count = els.Count() });

            var query = context.Statuses
                .LeftJoin(categories, s => s.PickupStatusId, c => c.PickupStatusId, (s, countInfo) => new { s.PickupStatusId, countInfo })
                .OrderBy(e => e.PickupStatusId);

            var result = await query.ToListAsync();

            Assert.Equal(3, result.Count);

            // status 1 -> matched, Count 2
            Assert.Equal(1, result[0].PickupStatusId);
            Assert.NotNull(result[0].countInfo);
            Assert.Equal(1, result[0].countInfo!.PickupStatusId);
            Assert.Equal(2, result[0].countInfo!.Count);

            // status 2 -> no match, whole DTO object is null
            Assert.Equal(2, result[1].PickupStatusId);
            Assert.Null(result[1].countInfo);

            // status 3 -> matched, Count 1
            Assert.Equal(3, result[2].PickupStatusId);
            Assert.NotNull(result[2].countInfo);
            Assert.Equal(3, result[2].countInfo!.PickupStatusId);
            Assert.Equal(1, result[2].countInfo!.Count);
        }

        [Fact]
        public virtual async Task Dto_constructor_whole_object_LeftJoin()
        {
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .GroupBy(r => r.PickupStatusId, (k, els) => new Context30915.CountDtoCtor30915(k, els.Count()));

            var query = context.Statuses
                .LeftJoin(categories, s => s.PickupStatusId, c => c.PickupStatusId, (s, countInfo) => new { s.PickupStatusId, countInfo })
                .OrderBy(e => e.PickupStatusId);

            // Constructor-bound (read-only) DTO from the nullable side currently fails to translate
            // (rather than failing during materialization like the member-init / struct shapes).
            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => query.ToListAsync());
            Assert.Contains("could not be translated", ex.Message);
            // #30915 TODO: currently throws on base; flip to assert results if/when fixed.
        }

        [Fact]
        public virtual async Task Struct_whole_object_LeftJoin()
        {
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .GroupBy(r => r.PickupStatusId, (k, els) => new Context30915.CountStruct30915 { PickupStatusId = k, Count = els.Count() });

            var query = context.Statuses
                .LeftJoin(categories, s => s.PickupStatusId, c => c.PickupStatusId, (s, countInfo) => new { s.PickupStatusId, countInfo })
                .OrderBy(e => e.PickupStatusId);

            var result = await query.ToListAsync();

            Assert.Equal(3, result.Count);

            // status 1 -> matched, Count 2
            Assert.Equal(1, result[0].PickupStatusId);
            Assert.Equal(1, result[0].countInfo.PickupStatusId);
            Assert.Equal(2, result[0].countInfo.Count);

            // status 2 -> no match, whole struct defaults to zeroed fields (mirrors LINQ-to-Objects
            // DefaultIfEmpty semantics for a value-type sequence: default(CountStruct30915))
            Assert.Equal(2, result[1].PickupStatusId);
            Assert.Equal(0, result[1].countInfo.PickupStatusId);
            Assert.Equal(0, result[1].countInfo.Count);

            // status 3 -> matched, Count 1
            Assert.Equal(3, result[2].PickupStatusId);
            Assert.Equal(3, result[2].countInfo.PickupStatusId);
            Assert.Equal(1, result[2].countInfo.Count);
        }

        [Fact]
        public virtual async Task Struct_whole_object_GroupJoin_DefaultIfEmpty()
        {
            // Same struct whole-object shape as Struct_whole_object_LeftJoin, but lowered via the classic
            // GroupJoin + DefaultIfEmpty query syntax rather than the LeftJoin operator -- these go through
            // different AddJoin call sites, so exercise both.
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .GroupBy(r => r.PickupStatusId, (k, els) => new Context30915.CountStruct30915 { PickupStatusId = k, Count = els.Count() });

            var query = from s in context.Statuses
                        join c in categories on s.PickupStatusId equals c.PickupStatusId into g
                        from countInfo in g.DefaultIfEmpty()
                        orderby s.PickupStatusId
                        select new { s.PickupStatusId, countInfo };

            var result = await query.ToListAsync();

            Assert.Equal(3, result.Count);

            // status 1 -> matched, Count 2
            Assert.Equal(1, result[0].PickupStatusId);
            Assert.Equal(1, result[0].countInfo.PickupStatusId);
            Assert.Equal(2, result[0].countInfo.Count);

            // status 2 -> no match, whole struct defaults to zeroed fields
            Assert.Equal(2, result[1].PickupStatusId);
            Assert.Equal(0, result[1].countInfo.PickupStatusId);
            Assert.Equal(0, result[1].countInfo.Count);

            // status 3 -> matched, Count 1
            Assert.Equal(3, result[2].PickupStatusId);
            Assert.Equal(3, result[2].countInfo.PickupStatusId);
            Assert.Equal(1, result[2].countInfo.Count);
        }

        [Fact]
        public virtual async Task RecordStruct_whole_object_LeftJoin()
        {
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .GroupBy(r => r.PickupStatusId, (k, els) => new Context30915.CountRecordStruct30915(k, els.Count()));

            var query = context.Statuses
                .LeftJoin(categories, s => s.PickupStatusId, c => c.PickupStatusId, (s, countInfo) => new { s.PickupStatusId, countInfo })
                .OrderBy(e => e.PickupStatusId);

            // Positional record struct (constructor-bound) from the nullable side currently fails to
            // translate (rather than failing during materialization like the member-init shapes).
            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => query.ToListAsync());
            Assert.Contains("could not be translated", ex.Message);
            // #30915 TODO: currently throws on base; flip to assert results if/when fixed.
        }

        [Fact]
        public virtual async Task Nested_anon_whole_object()
        {
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .GroupBy(r => r.PickupStatusId, (k, els) => new { pickupStatusId = k, Count = els.Count() });

            var query = from s in context.Statuses
                        join c in categories on s.PickupStatusId equals c.pickupStatusId into g
                        from countInfo in g.DefaultIfEmpty()
                        orderby s.PickupStatusId
                        select new { s.PickupStatusId, Wrap = new { countInfo } };

            var result = await query.ToListAsync();

            Assert.Equal(3, result.Count);

            // status 1 -> matched: outer wrapper non-null, nested countInfo non-null
            Assert.Equal(1, result[0].PickupStatusId);
            Assert.NotNull(result[0].Wrap);
            Assert.NotNull(result[0].Wrap.countInfo);
            Assert.Equal(1, result[0].Wrap.countInfo.pickupStatusId);
            Assert.Equal(2, result[0].Wrap.countInfo.Count);

            // status 2 -> no match: outer wrapper still materializes, nested countInfo is null
            Assert.Equal(2, result[1].PickupStatusId);
            Assert.NotNull(result[1].Wrap);
            Assert.Null(result[1].Wrap.countInfo);

            // status 3 -> matched: outer wrapper non-null, nested countInfo non-null
            Assert.Equal(3, result[2].PickupStatusId);
            Assert.NotNull(result[2].Wrap);
            Assert.NotNull(result[2].Wrap.countInfo);
            Assert.Equal(3, result[2].Wrap.countInfo.pickupStatusId);
            Assert.Equal(1, result[2].Wrap.countInfo.Count);
        }

        #endregion

        #region Category B: post-join operators

        [Fact]
        public virtual async Task GroupBy_after_join_then_whole_object()
        {
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .GroupBy(r => r.PickupStatusId, (k, els) => new { pickupStatusId = k, Count = els.Count() });

            var query = (from s in context.Statuses
                         join c in categories on s.PickupStatusId equals c.pickupStatusId into g
                         from countInfo in g.DefaultIfEmpty()
                         select new { s, countInfo })
                .GroupBy(e => e.s.PickupStatusId, (key, els) => new { key, anyInfo = els.Select(e => e.countInfo).FirstOrDefault() })
                .OrderBy(e => e.key);

            var result = await query.ToListAsync();

            Assert.Equal(3, result.Count);

            // status 1 -> matched, Count 2
            Assert.Equal(1, result[0].key);
            Assert.NotNull(result[0].anyInfo);
            Assert.Equal(1, result[0].anyInfo!.pickupStatusId);
            Assert.Equal(2, result[0].anyInfo!.Count);

            // status 2 -> no match on the left join; whole non-entity object is null after grouping
            Assert.Equal(2, result[1].key);
            Assert.Null(result[1].anyInfo);

            // status 3 -> matched, Count 1
            Assert.Equal(3, result[2].key);
            Assert.NotNull(result[2].anyInfo);
            Assert.Equal(3, result[2].anyInfo!.pickupStatusId);
            Assert.Equal(1, result[2].anyInfo!.Count);
        }

        [Fact]
        public virtual async Task GroupBy_after_join_then_whole_object_nested_in_wrapper()
        {
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .GroupBy(r => r.PickupStatusId, (k, els) => new { pickupStatusId = k, Count = els.Count() });

            var query = (from s in context.Statuses
                         join c in categories on s.PickupStatusId equals c.pickupStatusId into g
                         from countInfo in g.DefaultIfEmpty()
                         select new { s, countInfo })
                .GroupBy(
                    e => e.s.PickupStatusId,
                    (key, els) => new { key, wrapper = new { anyInfo = els.Select(e => e.countInfo).FirstOrDefault() } })
                .OrderBy(e => e.key);

            var result = await query.ToListAsync();

            Assert.Equal(3, result.Count);

            Assert.Equal(1, result[0].key);
            Assert.NotNull(result[0].wrapper);
            Assert.NotNull(result[0].wrapper.anyInfo);
            Assert.Equal(2, result[0].wrapper.anyInfo!.Count);

            Assert.Equal(2, result[1].key);
            Assert.NotNull(result[1].wrapper);
            Assert.Null(result[1].wrapper.anyInfo);

            Assert.Equal(3, result[2].key);
            Assert.NotNull(result[2].wrapper);
            Assert.NotNull(result[2].wrapper.anyInfo);
            Assert.Equal(1, result[2].wrapper.anyInfo!.Count);
        }

        [Fact]
        public virtual async Task GroupBy_after_join_then_whole_object_dto_memberinit()
        {
            // Same GroupBy-after-join to-one lowering as GroupBy_after_join_then_whole_object, but the whole
            // object is a MemberInit-bound DTO (CountDto30915) rather than an anonymous New -- this exercises
            // the VisitMemberInit re-key path in GroupingElementShaperRemappingExpressionVisitor, which the
            // anonymous-type tests never reach (they are New-only).
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .GroupBy(r => r.PickupStatusId, (k, els) => new Context30915.CountDto30915 { PickupStatusId = k, Count = els.Count() });

            var query = (from s in context.Statuses
                         join c in categories on s.PickupStatusId equals c.PickupStatusId into g
                         from countInfo in g.DefaultIfEmpty()
                         select new { s, countInfo })
                .GroupBy(e => e.s.PickupStatusId, (key, els) => new { key, anyInfo = els.Select(e => e.countInfo).FirstOrDefault() })
                .OrderBy(e => e.key);

            var result = await query.ToListAsync();

            Assert.Equal(3, result.Count);

            // status 1 -> matched, Count 2
            Assert.Equal(1, result[0].key);
            Assert.NotNull(result[0].anyInfo);
            Assert.Equal(1, result[0].anyInfo!.PickupStatusId);
            Assert.Equal(2, result[0].anyInfo!.Count);

            // status 2 -> no match on the left join; whole DTO object is null after grouping
            Assert.Equal(2, result[1].key);
            Assert.Null(result[1].anyInfo);

            // status 3 -> matched, Count 1
            Assert.Equal(3, result[2].key);
            Assert.NotNull(result[2].anyInfo);
            Assert.Equal(3, result[2].anyInfo!.PickupStatusId);
            Assert.Equal(1, result[2].anyInfo!.Count);
        }

        [Fact]
        public virtual async Task GroupBy_after_join_then_whole_object_struct()
        {
            // MemberInit-bound value type (CountStruct30915) reduced through the GroupBy-after-join to-one
            // lowering. A value-type sequence's FirstOrDefault never yields a true null, so the no-match group
            // yields default(CountStruct30915) (zeroed fields), mirroring LINQ-to-Objects DefaultIfEmpty
            // semantics -- same as the direct Struct_whole_object_LeftJoin case.
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .GroupBy(r => r.PickupStatusId, (k, els) => new Context30915.CountStruct30915 { PickupStatusId = k, Count = els.Count() });

            var query = (from s in context.Statuses
                         join c in categories on s.PickupStatusId equals c.PickupStatusId into g
                         from countInfo in g.DefaultIfEmpty()
                         select new { s, countInfo })
                .GroupBy(e => e.s.PickupStatusId, (key, els) => new { key, anyInfo = els.Select(e => e.countInfo).FirstOrDefault() })
                .OrderBy(e => e.key);

            var result = await query.ToListAsync();

            Assert.Equal(3, result.Count);

            // status 1 -> matched, Count 2
            Assert.Equal(1, result[0].key);
            Assert.Equal(1, result[0].anyInfo.PickupStatusId);
            Assert.Equal(2, result[0].anyInfo.Count);

            // status 2 -> no match; whole struct defaults to zeroed fields (value-type DefaultIfEmpty semantics)
            Assert.Equal(2, result[1].key);
            Assert.Equal(0, result[1].anyInfo.PickupStatusId);
            Assert.Equal(0, result[1].anyInfo.Count);

            // status 3 -> matched, Count 1
            Assert.Equal(3, result[2].key);
            Assert.Equal(3, result[2].anyInfo.PickupStatusId);
            Assert.Equal(1, result[2].anyInfo.Count);
        }

        [Fact]
        public virtual async Task Second_join_after_then_whole_object()
        {
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .GroupBy(r => r.PickupStatusId, (k, els) => new { pickupStatusId = k, Count = els.Count() });

            var query = (from s in context.Statuses
                         join c in categories on s.PickupStatusId equals c.pickupStatusId into g
                         from countInfo in g.DefaultIfEmpty()
                         select new { s.PickupStatusId, countInfo })
                .Join(context.Statuses, e => e.PickupStatusId, s2 => s2.PickupStatusId, (e, s2) => new { s2.PickupStatusId, e.countInfo })
                .OrderBy(e => e.PickupStatusId);

            var result = await query.ToListAsync();

            Assert.Equal(3, result.Count);

            // status 1 -> matched, Count 2
            Assert.Equal(1, result[0].PickupStatusId);
            Assert.NotNull(result[0].countInfo);
            Assert.Equal(1, result[0].countInfo.pickupStatusId);
            Assert.Equal(2, result[0].countInfo.Count);

            // status 2 -> no match on the left join; whole non-entity object is null even after the second join
            Assert.Equal(2, result[1].PickupStatusId);
            Assert.Null(result[1].countInfo);

            // status 3 -> matched, Count 1
            Assert.Equal(3, result[2].PickupStatusId);
            Assert.NotNull(result[2].countInfo);
            Assert.Equal(3, result[2].countInfo.pickupStatusId);
            Assert.Equal(1, result[2].countInfo.Count);
        }

        [Fact] // plain inner with no aggregate -> no pushdown
        public virtual async Task Plain_inner_no_aggregate_LeftJoin_whole_object()
        {
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests.Select(r => new { r.PickupStatusId, Count = 1 });

            var query = context.Statuses
                .LeftJoin(categories, s => s.PickupStatusId, c => c.PickupStatusId, (s, countInfo) => new { s.PickupStatusId, countInfo })
                .OrderBy(e => e.PickupStatusId);

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => query.ToListAsync());
            Assert.Contains("Cannot read the Value property of a Nullable object that has no value", ex.Message);
            // #30915 TODO: currently throws on base; flip to assert results if/when fixed.
        }

        [Fact]
        public virtual async Task Distinct_after_join_member()
        {
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .GroupBy(r => r.PickupStatusId, (k, els) => new { pickupStatusId = k, Count = els.Count() });

            var query = (from s in context.Statuses
                         join c in categories on s.PickupStatusId equals c.pickupStatusId into g
                         from countInfo in g.DefaultIfEmpty()
                         select new { s.PickupStatusId, Count = countInfo == null ? 0 : countInfo.Count })
                .Distinct();

            var result = (await query.ToListAsync())
                .OrderBy(e => e.PickupStatusId)
                .ToList();

            Assert.Equal(3, result.Count);
            // matched -> count; no-match (status 2) -> client null-check yields 0
            Assert.Equal((1, 2), (result[0].PickupStatusId, result[0].Count));
            Assert.Equal((2, 0), (result[1].PickupStatusId, result[1].Count));
            Assert.Equal((3, 1), (result[2].PickupStatusId, result[2].Count));
        }

        [Fact]
        public virtual async Task Union_of_two_leftjoin_nonentity()
        {
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .GroupBy(
                    r => r.PickupStatusId,
                    (k, els) => new Context30915.CountDto30915
                    {
                        PickupStatusId = k,
                        Count = els.Count()
                    });

            var first = from s in context.Statuses
                        join c in categories on s.PickupStatusId equals c.PickupStatusId into g
                        from countInfo in g.DefaultIfEmpty()
                        select new { s.PickupStatusId, Count = countInfo == null ? 0 : countInfo.Count };

            var second = from s in context.Statuses
                         join c in categories on s.PickupStatusId equals c.PickupStatusId into g
                         from countInfo in g.DefaultIfEmpty()
                         select new { s.PickupStatusId, Count = countInfo == null ? 0 : countInfo.Count };

            var query = first.Union(second);

            var result = await query.OrderBy(e => e.PickupStatusId).ToListAsync();

            Assert.Equal(3, result.Count);
            Assert.Equal((1, 2), (result[0].PickupStatusId, result[0].Count));
            Assert.Equal((2, 0), (result[1].PickupStatusId, result[1].Count));
            Assert.Equal((3, 1), (result[2].PickupStatusId, result[2].Count));
        }

        [Fact]
        public virtual async Task OrderBy_member_of_nullable_projection()
        {
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .GroupBy(r => r.PickupStatusId, (k, els) => new { pickupStatusId = k, Count = els.Count() });

            var query = from s in context.Statuses
                        join c in categories on s.PickupStatusId equals c.pickupStatusId into g
                        from countInfo in g.DefaultIfEmpty()
                        orderby (countInfo == null ? 0 : countInfo.Count), s.PickupStatusId
                        select new { s.PickupStatusId, Count = countInfo == null ? 0 : countInfo.Count };

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => query.ToListAsync());
            Assert.Contains("could not be translated", ex.Message);
            // #30915 TODO: currently throws on base; flip to assert results if/when fixed.
        }

        [Fact]
        public virtual async Task Take_after_join_whole_object()
        {
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .GroupBy(r => r.PickupStatusId, (k, els) => new { pickupStatusId = k, Count = els.Count() });

            var query = (from s in context.Statuses
                         join c in categories on s.PickupStatusId equals c.pickupStatusId into g
                         from countInfo in g.DefaultIfEmpty()
                         orderby s.PickupStatusId
                         select new { s.PickupStatusId, countInfo })
                .Take(10);

            var result = await query.ToListAsync();

            Assert.Equal(3, result.Count);

            // status 1 -> matched, Count 2
            Assert.Equal(1, result[0].PickupStatusId);
            Assert.NotNull(result[0].countInfo);
            Assert.Equal(1, result[0].countInfo.pickupStatusId);
            Assert.Equal(2, result[0].countInfo.Count);

            // status 2 -> no match, whole non-entity object is null
            Assert.Equal(2, result[1].PickupStatusId);
            Assert.Null(result[1].countInfo);

            // status 3 -> matched, Count 1
            Assert.Equal(3, result[2].PickupStatusId);
            Assert.NotNull(result[2].countInfo);
            Assert.Equal(3, result[2].countInfo.pickupStatusId);
            Assert.Equal(1, result[2].countInfo.Count);
        }

        [Fact]
        public virtual async Task Where_nonentity_projection_not_null_serverside()
        {
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .GroupBy(r => r.PickupStatusId, (k, els) => new { pickupStatusId = k, Count = els.Count() });

            var query = from s in context.Statuses
                        join c in categories on s.PickupStatusId equals c.pickupStatusId into g
                        from countInfo in g.DefaultIfEmpty()
                        where countInfo != null
                        orderby s.PickupStatusId
                        select s.PickupStatusId;

            // Server-side null-check against a whole non-entity projection from the nullable side
            // currently cannot be translated.
            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => query.ToListAsync());
            Assert.Contains("could not be translated", ex.Message);
            // #30915 TODO: currently throws on base; flip to assert results if/when fixed.
        }

        [Fact]
        public virtual async Task Where_nonentity_projection_null_serverside()
        {
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .GroupBy(r => r.PickupStatusId, (k, els) => new { pickupStatusId = k, Count = els.Count() });

            var query = from s in context.Statuses
                        join c in categories on s.PickupStatusId equals c.pickupStatusId into g
                        from countInfo in g.DefaultIfEmpty()
                        where countInfo == null
                        orderby s.PickupStatusId
                        select s.PickupStatusId;

            // Server-side null-check against a whole non-entity projection from the nullable side
            // currently cannot be translated.
            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => query.ToListAsync());
            Assert.Contains("could not be translated", ex.Message);
            // #30915 TODO: currently throws on base; flip to assert results if/when fixed.
        }

        #endregion

        #region Category C: member kinds inside the projected object

        [Fact]
        public virtual async Task Projected_object_with_nullable_member()
        {
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .GroupBy(r => r.PickupStatusId, (k, els) => new { pickupStatusId = k, MaxPriority = els.Max(x => x.Priority) });

            var query = from s in context.Statuses
                        join c in categories on s.PickupStatusId equals c.pickupStatusId into g
                        from countInfo in g.DefaultIfEmpty()
                        orderby s.PickupStatusId
                        select new { s.PickupStatusId, countInfo };

            var result = await query.ToListAsync();

            Assert.Equal(3, result.Count);

            // status 1 -> matched, MaxPriority = Max(5, null) = 5
            Assert.Equal(1, result[0].PickupStatusId);
            Assert.NotNull(result[0].countInfo);
            Assert.Equal(1, result[0].countInfo.pickupStatusId);
            Assert.Equal(5, result[0].countInfo.MaxPriority);

            // status 2 -> no match, whole non-entity object is null
            Assert.Equal(2, result[1].PickupStatusId);
            Assert.Null(result[1].countInfo);

            // status 3 -> matched, MaxPriority = 7
            Assert.Equal(3, result[2].PickupStatusId);
            Assert.NotNull(result[2].countInfo);
            Assert.Equal(3, result[2].countInfo.pickupStatusId);
            Assert.Equal(7, result[2].countInfo.MaxPriority);
        }

        [Fact]
        public virtual async Task Projected_object_with_string_member()
        {
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .GroupBy(
                    r => r.PickupStatusId, (k, els) => new
                    {
                        pickupStatusId = k,
                        Count = els.Count(),
                        Name = "cat"
                    });

            var query = from s in context.Statuses
                        join c in categories on s.PickupStatusId equals c.pickupStatusId into g
                        from countInfo in g.DefaultIfEmpty()
                        orderby s.PickupStatusId
                        select new { s.PickupStatusId, countInfo };

            var result = await query.ToListAsync();

            Assert.Equal(3, result.Count);

            // status 1 -> matched, Count 2, Name "cat"
            Assert.Equal(1, result[0].PickupStatusId);
            Assert.NotNull(result[0].countInfo);
            Assert.Equal(1, result[0].countInfo.pickupStatusId);
            Assert.Equal(2, result[0].countInfo.Count);
            Assert.Equal("cat", result[0].countInfo.Name);

            // status 2 -> no match, whole non-entity object is null
            Assert.Equal(2, result[1].PickupStatusId);
            Assert.Null(result[1].countInfo);

            // status 3 -> matched, Count 1, Name "cat"
            Assert.Equal(3, result[2].PickupStatusId);
            Assert.NotNull(result[2].countInfo);
            Assert.Equal(3, result[2].countInfo.pickupStatusId);
            Assert.Equal(1, result[2].countInfo.Count);
            Assert.Equal("cat", result[2].countInfo.Name);
        }

        [Fact] // only nullable/reference members; all-null may be representable
        public virtual async Task Projected_object_all_nullable_members()
        {
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .GroupBy(
                    r => r.PickupStatusId,
                    (k, els) => new { pickupStatusId = (int?)k, MaxPriority = els.Max(x => x.Priority) });

            var query = from s in context.Statuses
                        join c in categories on s.PickupStatusId equals c.pickupStatusId into g
                        from countInfo in g.DefaultIfEmpty()
                        orderby s.PickupStatusId
                        select new { s.PickupStatusId, countInfo };

            // Even though every member is nullable (so an all-null object would be representable), the
            // fix makes DefaultIfEmpty produce default(T) == null for the WHOLE projected object on a
            // no-match, consistent with all the other whole-object shapes.
            var result = await query.ToListAsync();

            Assert.Equal(3, result.Count);

            Assert.Equal(1, result[0].PickupStatusId);
            Assert.NotNull(result[0].countInfo);
            Assert.Equal(1, result[0].countInfo.pickupStatusId);
            Assert.Equal(5, result[0].countInfo.MaxPriority);

            // status 2 -> no match: the whole non-entity object is null (default(T)), not a non-null
            // object with all-null members.
            Assert.Equal(2, result[1].PickupStatusId);
            Assert.Null(result[1].countInfo);

            Assert.Equal(3, result[2].PickupStatusId);
            Assert.NotNull(result[2].countInfo);
            Assert.Equal(3, result[2].countInfo.pickupStatusId);
            Assert.Equal(7, result[2].countInfo.MaxPriority);
        }

        #endregion

        #region Category D: reviewer-suggested hardening (matched-null invariant, bare-root projection, alias collision, and boundary cases)

        [Fact]
        public virtual async Task Matched_row_with_null_aggregate_keeps_object_non_null()
        {
            // A matched group whose aggregate is null must STILL materialize a non-null object: the
            // synthetic marker (constant 1, NULL only on no-match) must distinguish a matched-but-null
            // row from a genuine no-match. Status 4 matches (two requests) but Max(Priority) is null.
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915MatchedNullAggregate);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .GroupBy(r => r.PickupStatusId, (k, els) => new { pickupStatusId = k, MaxPriority = els.Max(x => x.Priority) });

            var query = from s in context.Statuses
                        join c in categories on s.PickupStatusId equals c.pickupStatusId into g
                        from countInfo in g.DefaultIfEmpty()
                        orderby s.PickupStatusId
                        select new { s.PickupStatusId, countInfo };

            var result = await query.ToListAsync();

            Assert.Equal(3, result.Count);

            // status 1 -> matched, MaxPriority = 5
            Assert.Equal(1, result[0].PickupStatusId);
            Assert.NotNull(result[0].countInfo);
            Assert.Equal(1, result[0].countInfo.pickupStatusId);
            Assert.Equal(5, result[0].countInfo.MaxPriority);

            // status 2 -> genuine no-match: whole object null
            Assert.Equal(2, result[1].PickupStatusId);
            Assert.Null(result[1].countInfo);

            // status 4 -> MATCHED but Max(Priority) is null: object MUST stay non-null with a null member
            Assert.Equal(4, result[2].PickupStatusId);
            Assert.NotNull(result[2].countInfo);
            Assert.Equal(4, result[2].countInfo.pickupStatusId);
            Assert.Null(result[2].countInfo.MaxPriority);
        }

        [Fact]
        public virtual async Task Matched_struct_row_with_zero_aggregate_keeps_real_key()
        {
            // Struct analog of Matched_row_with_null_aggregate_keeps_object_non_null: a struct is gated
            // SOLELY on the synthetic marker column, never on its own member values, so a matched group
            // whose aggregate happens to equal the CLR default (0) must still surface the real matched key
            // -- not the (0, 0) shape a genuine no-match would produce via Expression.Default(objectType).
            // Status 4 matches (one request) but the filtered Count aggregate is 0.
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915MatchedZeroAggregate);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .GroupBy(
                    r => r.PickupStatusId,
                    (k, els) => new Context30915.CountStruct30915 { PickupStatusId = k, Count = els.Count(x => x.Priority > 100) });

            var query = context.Statuses
                .LeftJoin(categories, s => s.PickupStatusId, c => c.PickupStatusId, (s, countInfo) => new { s.PickupStatusId, countInfo })
                .OrderBy(e => e.PickupStatusId);

            var result = await query.ToListAsync();

            Assert.Equal(3, result.Count);

            // status 1 -> matched, filtered Count = 1
            Assert.Equal(1, result[0].PickupStatusId);
            Assert.Equal(1, result[0].countInfo.PickupStatusId);
            Assert.Equal(1, result[0].countInfo.Count);

            // status 2 -> genuine no-match: default(CountStruct30915), i.e. (0, 0)
            Assert.Equal(2, result[1].PickupStatusId);
            Assert.Equal(0, result[1].countInfo.PickupStatusId);
            Assert.Equal(0, result[1].countInfo.Count);

            // status 4 -> MATCHED but filtered Count is 0: the struct MUST keep the real matched key (4),
            // not the CLR-default key (0) a genuine no-match would produce.
            Assert.Equal(4, result[2].PickupStatusId);
            Assert.Equal(4, result[2].countInfo.PickupStatusId);
            Assert.Equal(0, result[2].countInfo.Count);
        }

        [Fact]
        public virtual async Task Bare_whole_object_projection_is_null_on_no_match()
        {
            // The non-entity object is the ROOT of the projection (not nested in an anon wrapper).
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .GroupBy(r => r.PickupStatusId, (k, els) => new { pickupStatusId = k, Count = els.Count() });

            var query = from s in context.Statuses
                        join c in categories on s.PickupStatusId equals c.pickupStatusId into g
                        from countInfo in g.DefaultIfEmpty()
                        orderby s.PickupStatusId
                        select countInfo;

            var result = await query.ToListAsync();

            Assert.Equal(3, result.Count);

            // status 1 -> matched, Count 2
            Assert.NotNull(result[0]);
            Assert.Equal(1, result[0].pickupStatusId);
            Assert.Equal(2, result[0].Count);

            // status 2 -> no match: bare whole object is null
            Assert.Null(result[1]);

            // status 3 -> matched, Count 1
            Assert.NotNull(result[2]);
            Assert.Equal(3, result[2].pickupStatusId);
            Assert.Equal(1, result[2].Count);
        }

        [Fact]
        public virtual async Task User_member_named_marker_does_not_collide_with_synthetic_marker()
        {
            // A user member literally named "marker" must not collide with the synthetic nullability
            // marker column the fix injects (which is also aliased "marker"). The two columns must get
            // DISTINCT SQL aliases.
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .GroupBy(r => r.PickupStatusId, (k, els) => new { pickupStatusId = k, marker = els.Count() });

            var query = from s in context.Statuses
                        join c in categories on s.PickupStatusId equals c.pickupStatusId into g
                        from countInfo in g.DefaultIfEmpty()
                        orderby s.PickupStatusId
                        select new { s.PickupStatusId, countInfo };

            var result = await query.ToListAsync();

            Assert.Equal(3, result.Count);

            // status 1 -> matched, user marker = 2
            Assert.Equal(1, result[0].PickupStatusId);
            Assert.NotNull(result[0].countInfo);
            Assert.Equal(1, result[0].countInfo.pickupStatusId);
            Assert.Equal(2, result[0].countInfo.marker);

            // status 2 -> no match: whole object null
            Assert.Equal(2, result[1].PickupStatusId);
            Assert.Null(result[1].countInfo);

            // status 3 -> matched, user marker = 1
            Assert.Equal(3, result[2].PickupStatusId);
            Assert.NotNull(result[2].countInfo);
            Assert.Equal(3, result[2].countInfo.pickupStatusId);
            Assert.Equal(1, result[2].countInfo.marker);
        }

        [Fact]
        public virtual async Task RightJoin_whole_object_outer_nullable()
        {
            // Queryable.RightJoin makes the OUTER (the non-entity categories) the nullable side.
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .GroupBy(r => r.PickupStatusId, (k, els) => new { pickupStatusId = k, Count = els.Count() });

            var query = categories
                .RightJoin(
                    context.Statuses, c => c.pickupStatusId, s => s.PickupStatusId, (countInfo, s) => new { s.PickupStatusId, countInfo })
                .OrderBy(e => e.PickupStatusId);

            var result = await query.ToListAsync();

            Assert.Equal(3, result.Count);

            Assert.Equal(1, result[0].PickupStatusId);
            Assert.NotNull(result[0].countInfo);
            Assert.Equal(1, result[0].countInfo!.pickupStatusId);
            Assert.Equal(2, result[0].countInfo!.Count);

            // status 2 -> no match, the (outer) whole non-entity object is null
            Assert.Equal(2, result[1].PickupStatusId);
            Assert.Null(result[1].countInfo);

            Assert.Equal(3, result[2].PickupStatusId);
            Assert.NotNull(result[2].countInfo);
            Assert.Equal(3, result[2].countInfo!.pickupStatusId);
            Assert.Equal(1, result[2].countInfo!.Count);
        }

        private static void AssertRightJoinOuterNullable(
            IEnumerable<(int PickupStatusId, int? Count)> rows,
            int? count1 = 2)
            => Assert.Equal([(1, count1), (2, (int?)null), (3, (int?)1)], rows.ToArray());

        [Fact]
        public virtual async Task RightJoin_whole_object_outer_nullable_MemberInit_dto()
        {
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .GroupBy(r => r.PickupStatusId, (k, els) => new Context30915.CountDto30915 { PickupStatusId = k, Count = els.Count() });

            var query = categories
                .RightJoin(
                    context.Statuses, c => c.PickupStatusId, s => s.PickupStatusId, (countInfo, s) => new { s.PickupStatusId, countInfo })
                .OrderBy(e => e.PickupStatusId);

            var result = await query.ToListAsync();

            AssertRightJoinOuterNullable(result.Select(e => (e.PickupStatusId, e.countInfo?.Count)));
        }

        [Fact]
        public virtual async Task RightJoin_whole_object_outer_nullable_Distinct_outer()
        {
            // Distinct on the outer pushes it into a subquery, so the marker column is nulled by the RIGHT JOIN.
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .Select(r => new { r.PickupStatusId, Count = 1 })
                .Distinct();

            var query = categories
                .RightJoin(
                    context.Statuses, c => c.PickupStatusId, s => s.PickupStatusId, (countInfo, s) => new { s.PickupStatusId, countInfo })
                .OrderBy(e => e.PickupStatusId);

            var result = await query.ToListAsync();

            AssertRightJoinOuterNullable(result.Select(e => (e.PickupStatusId, e.countInfo?.Count)), count1: 1);
        }

        [Fact]
        public virtual async Task RightJoin_whole_object_outer_nullable_Take_outer()
        {
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .GroupBy(r => r.PickupStatusId, (k, els) => new { pickupStatusId = k, Count = els.Count() })
                .OrderBy(c => c.pickupStatusId)
                .Take(10);

            var query = categories
                .RightJoin(
                    context.Statuses, c => c.pickupStatusId, s => s.PickupStatusId, (countInfo, s) => new { s.PickupStatusId, countInfo })
                .OrderBy(e => e.PickupStatusId);

            var result = await query.ToListAsync();

            AssertRightJoinOuterNullable(result.Select(e => (e.PickupStatusId, e.countInfo?.Count)));
        }

        [Fact]
        public virtual async Task RightJoin_whole_object_outer_nullable_then_LeftJoin()
        {
            // A subsequent join rebuilds the shaper containing the right-joined object; the marker must survive.
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .GroupBy(r => r.PickupStatusId, (k, els) => new { pickupStatusId = k, Count = els.Count() });

            var query = categories
                .RightJoin(
                    context.Statuses, c => c.pickupStatusId, s => s.PickupStatusId, (countInfo, s) => new { s.PickupStatusId, countInfo })
                .LeftJoin(
                    context.Statuses, e => e.PickupStatusId, s2 => s2.PickupStatusId,
                    (e, s2) => new { e.PickupStatusId, e.countInfo, s2!.Name })
                .OrderBy(e => e.PickupStatusId);

            var result = await query.ToListAsync();

            AssertRightJoinOuterNullable(result.Select(e => (e.PickupStatusId, e.countInfo?.Count)));
        }

        [Fact]
        public virtual async Task RightJoin_whole_object_outer_nullable_plain_outer_no_pushdown()
        {
            // The outer needs no pushdown here, so (as for the plain-inner LEFT JOIN case) there is no subquery for the
            // marker to be nulled through. Characterization of the current behavior.
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests.Select(r => new { r.PickupStatusId, Count = 1 });

            var query = categories
                .RightJoin(
                    context.Statuses, c => c.PickupStatusId, s => s.PickupStatusId, (countInfo, s) => new { s.PickupStatusId, countInfo })
                .OrderBy(e => e.PickupStatusId);

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => query.ToListAsync());
            Assert.Contains("Cannot read the Value property of a Nullable object that has no value", ex.Message);
            // #30915 TODO: plain (no pushdown) outer not yet covered; flip to assert results if/when fixed.
        }

        private static string Format30915(int value)
            => $"#{value}";

        [Fact]
        public virtual async Task RightJoin_whole_object_outer_nullable_client_projection_outer()
        {
            // A client-evaluated member in the outer puts it in the client-projection representation, which takes a
            // different remapping path in AddJoin than the projection-mapping representation.
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .Select(r => new { r.PickupStatusId, Count = 1, Label = Format30915(r.PickupStatusId) })
                .Distinct();

            var query = categories
                .RightJoin(
                    context.Statuses, c => c.PickupStatusId, s => s.PickupStatusId, (countInfo, s) => new { s.PickupStatusId, countInfo })
                .OrderBy(e => e.PickupStatusId);

            var result = await query.ToListAsync();

            AssertRightJoinOuterNullable(result.Select(e => (e.PickupStatusId, e.countInfo?.Count)), count1: 1);
            Assert.Equal("#1", result[0].countInfo!.Label);
        }

        [Fact]
        public virtual async Task RightJoin_whole_object_outer_nullable_client_projection_both_sides()
        {
            // Client projections on both the outer and the inner.
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .Select(r => new { r.PickupStatusId, Count = 1, Label = Format30915(r.PickupStatusId) })
                .Distinct();

            var query = categories
                .RightJoin(
                    context.Statuses.Select(s => new { s.PickupStatusId, Label = Format30915(s.PickupStatusId) }),
                    c => c.PickupStatusId, s => s.PickupStatusId, (countInfo, s) => new { s.PickupStatusId, s.Label, countInfo })
                .OrderBy(e => e.PickupStatusId);

            var result = await query.ToListAsync();

            AssertRightJoinOuterNullable(result.Select(e => (e.PickupStatusId, e.countInfo?.Count)), count1: 1);
        }

        [Fact]
        public virtual async Task RightJoin_whole_object_outer_nullable_mapping_outer_client_projection_inner()
        {
            // Outer in the projection-mapping representation, inner in the client-projection representation.
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .GroupBy(r => r.PickupStatusId, (k, els) => new { pickupStatusId = k, Count = els.Count() });

            var query = categories
                .RightJoin(
                    context.Statuses.Select(s => new { s.PickupStatusId, Label = Format30915(s.PickupStatusId) }),
                    c => c.pickupStatusId, s => s.PickupStatusId, (countInfo, s) => new { s.PickupStatusId, s.Label, countInfo })
                .OrderBy(e => e.PickupStatusId);

            var result = await query.ToListAsync();

            AssertRightJoinOuterNullable(result.Select(e => (e.PickupStatusId, e.countInfo?.Count)));
            Assert.Equal("#2", result[1].Label);
        }

        [Fact]
        public virtual async Task FullJoin_whole_object_both_sides_nullable()
        {
            // Both sides of a FULL JOIN are nullable, so each gets its own marker.
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var left = context.Requests
                .GroupBy(r => r.PickupStatusId, (k, els) => new { pickupStatusId = k, Count = els.Count() });

            var right = context.Statuses
                .Where(s => s.PickupStatusId != 1)
                .Select(s => new { s.PickupStatusId, Name = s.Name })
                .Distinct();

            var query = left.FullJoin(right, l => l.pickupStatusId, r => r.PickupStatusId, (l, r) => new { l, r });

            var result = (await query.ToListAsync())
                .OrderBy(e => e.l?.pickupStatusId ?? e.r!.PickupStatusId)
                .ToList();

            Assert.Equal(3, result.Count);

            // status 1 -> only on the left
            Assert.Equal(2, result[0].l!.Count);
            Assert.Null(result[0].r);

            // status 2 -> only on the right
            Assert.Null(result[1].l);
            Assert.Equal(2, result[1].r!.PickupStatusId);

            // status 3 -> on both sides
            Assert.Equal(1, result[2].l!.Count);
            Assert.Equal(3, result[2].r!.PickupStatusId);
        }

        [Fact]
        public virtual async Task RightJoin_whole_object_outer_nullable_Where_over_plain_Select_outer()
        {
            // A Where over a plain Select outer pushes down, but the whole object is not gated on the marker (cause not diagnosed;
            // the LEFT JOIN analogue differs, since an inner Where is folded into the ON clause).
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests.Select(r => new { r.PickupStatusId, Count = 1 }).Where(c => c.PickupStatusId > 0);

            var query = categories
                .RightJoin(
                    context.Statuses, c => c.PickupStatusId, s => s.PickupStatusId, (countInfo, s) => new { s.PickupStatusId, countInfo })
                .OrderBy(e => e.PickupStatusId);

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => query.ToListAsync());
            Assert.Contains("Cannot read the Value property of a Nullable object that has no value", ex.Message);
            // #30915 TODO: not yet covered; flip to assert results if/when fixed.
        }

        [Fact]
        public virtual async Task RightJoin_whole_object_outer_nullable_Take_over_plain_Select_outer()
        {
            // A Take over a plain Select outer pushes down, but the whole object is not gated on the marker (cause not diagnosed).
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests.Select(r => new { r.PickupStatusId, Count = 1 }).OrderBy(c => c.PickupStatusId).Take(10);

            var query = categories
                .RightJoin(
                    context.Statuses, c => c.PickupStatusId, s => s.PickupStatusId, (countInfo, s) => new { s.PickupStatusId, countInfo })
                .OrderBy(e => e.PickupStatusId);

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => query.ToListAsync());
            Assert.Contains("Cannot read the Value property of a Nullable object that has no value", ex.Message);
            // #30915 TODO: not yet covered; flip to assert results if/when fixed.
        }

        [Fact]
        public virtual async Task RightJoin_whole_object_outer_nullable_outer_is_join_result()
        {
            // The outer is itself the result of a join, so it needs no pushdown and the marker is inlined as a constant.
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .GroupBy(r => r.PickupStatusId, (k, els) => new { pickupStatusId = k, Count = els.Count() });

            var first = categories
                .RightJoin(
                    context.Statuses, c => c.pickupStatusId, s => s.PickupStatusId, (countInfo, s) => new { s.PickupStatusId, countInfo });

            var query = first
                // No request id (+ 10) matches a status id, so the (outer) join result is unmatched on every row.
                .RightJoin(
                    context.Requests, f => f.PickupStatusId, r => r.Id + 10, (f, r) => new { r.Id, f })
                .OrderBy(e => e.Id);

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => query.ToListAsync());
            Assert.Contains("Cannot read the Value property of a Nullable object that has no value", ex.Message);
            // #30915 TODO: not yet covered; flip to assert results if/when fixed.
        }

        [Fact]
        public virtual async Task Correlated_SelectMany_DefaultIfEmpty_whole_object()
        {
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var query = from s in context.Statuses
                        from countInfo in context.Requests
                            .Where(r => r.PickupStatusId == s.PickupStatusId)
                            .GroupBy(r => r.PickupStatusId, (k, els) => new { pickupStatusId = k, Count = els.Count() })
                            .DefaultIfEmpty()
                        orderby s.PickupStatusId
                        select new { s.PickupStatusId, countInfo };

            // Correlated SelectMany over a grouped subquery needs the SQL APPLY operator. This base
            // assertion is the SQLite behavior (no APPLY support, so it cannot be translated). PROVIDER
            // DIVERGENCE: SQL Server supports OUTER APPLY, so there the fix actually materializes the
            // whole object correctly -- that case is asserted in the SQL Server override.
            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => query.ToListAsync());
            Assert.Contains("requires the SQL APPLY", ex.Message);
            // #30915 TODO: correlated APPLY whole-object shape not yet covered on providers without APPLY.
        }

        [Fact]
        public virtual async Task Two_left_joined_nonentity_objects_second_marker_orphaned()
        {
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .GroupBy(r => r.PickupStatusId, (k, els) => new { pickupStatusId = k, Count = els.Count() });

            var query = context.Statuses
                .LeftJoin(categories, s => s.PickupStatusId, c => c.pickupStatusId, (s, first) => new { s.PickupStatusId, first })
                .LeftJoin(
                    categories, e => e.PickupStatusId, c => c.pickupStatusId, (e, second) => new
                    {
                        e.PickupStatusId,
                        e.first,
                        second
                    })
                .OrderBy(e => e.PickupStatusId);

            var result = await query.ToListAsync();

            Assert.Equal(3, result.Count);

            // status 1 -> both joins matched, Count 2
            Assert.Equal(1, result[0].PickupStatusId);
            Assert.NotNull(result[0].first);
            Assert.Equal(1, result[0].first!.pickupStatusId);
            Assert.Equal(2, result[0].first!.Count);
            Assert.NotNull(result[0].second);
            Assert.Equal(1, result[0].second!.pickupStatusId);
            Assert.Equal(2, result[0].second!.Count);

            // status 2 -> neither join matched; both whole non-entity objects are null.
            // The first object's marker passes through the second join's outer-shaper remap,
            // and the second object carries its own marker — two distinct marker aliases in SQL.
            Assert.Equal(2, result[1].PickupStatusId);
            Assert.Null(result[1].first);
            Assert.Null(result[1].second);

            // status 3 -> both joins matched, Count 1
            Assert.Equal(3, result[2].PickupStatusId);
            Assert.NotNull(result[2].first);
            Assert.Equal(3, result[2].first!.pickupStatusId);
            Assert.Equal(1, result[2].first!.Count);
            Assert.NotNull(result[2].second);
            Assert.Equal(3, result[2].second!.pickupStatusId);
            Assert.Equal(1, result[2].second!.Count);
        }

        [Fact]
        public virtual async Task Three_sequential_joins_marker_survives_two_remaps()
        {
            // The marker, recorded on the non-entity inner-shaper node from the first DefaultIfEmpty, must
            // survive TWO subsequent AddJoin outer-shaper remaps (re-key composes): one when the second
            // .Join rebuilds the outer shaper and again when the third .Join does the same.
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .GroupBy(r => r.PickupStatusId, (k, els) => new { pickupStatusId = k, Count = els.Count() });

            var query = (from s in context.Statuses
                         join c in categories on s.PickupStatusId equals c.pickupStatusId into g
                         from countInfo in g.DefaultIfEmpty()
                         select new { s.PickupStatusId, countInfo })
                .Join(context.Statuses, e => e.PickupStatusId, s2 => s2.PickupStatusId, (e, s2) => new { s2.PickupStatusId, e.countInfo })
                .Join(context.Statuses, e => e.PickupStatusId, s3 => s3.PickupStatusId, (e, s3) => new { s3.PickupStatusId, e.countInfo })
                .OrderBy(e => e.PickupStatusId);

            var result = await query.ToListAsync();

            Assert.Equal(3, result.Count);

            // status 1 -> matched, Count 2
            Assert.Equal(1, result[0].PickupStatusId);
            Assert.NotNull(result[0].countInfo);
            Assert.Equal(1, result[0].countInfo.pickupStatusId);
            Assert.Equal(2, result[0].countInfo.Count);

            // status 2 -> no match on the left join; whole non-entity object is null even after TWO subsequent joins
            Assert.Equal(2, result[1].PickupStatusId);
            Assert.Null(result[1].countInfo);

            // status 3 -> matched, Count 1
            Assert.Equal(3, result[2].PickupStatusId);
            Assert.NotNull(result[2].countInfo);
            Assert.Equal(3, result[2].countInfo.pickupStatusId);
            Assert.Equal(1, result[2].countInfo.Count);
        }

        [Fact]
        public virtual async Task Marker_object_nested_in_outer_wrapper_across_second_join()
        {
            // The marker-carrying countInfo is nested inside an outer anonymous wrapper object constructed
            // by the second .Join. RebuiltNodes must capture the nested rebuild so the marker still gates
            // countInfo correctly after the join rebuilds the wrapping node.
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .GroupBy(r => r.PickupStatusId, (k, els) => new { pickupStatusId = k, Count = els.Count() });

            var query = (from s in context.Statuses
                         join c in categories on s.PickupStatusId equals c.pickupStatusId into g
                         from countInfo in g.DefaultIfEmpty()
                         select new { s.PickupStatusId, countInfo })
                .Join(
                    context.Statuses, e => e.PickupStatusId, s2 => s2.PickupStatusId,
                    (e, s2) => new { s2.PickupStatusId, wrapper = new { e.countInfo } })
                .OrderBy(e => e.PickupStatusId);

            var result = await query.ToListAsync();

            Assert.Equal(3, result.Count);

            // status 1 -> matched, wrapper is always non-null (constructed on match side), countInfo inside is non-null
            Assert.Equal(1, result[0].PickupStatusId);
            Assert.NotNull(result[0].wrapper);
            Assert.NotNull(result[0].wrapper.countInfo);
            Assert.Equal(1, result[0].wrapper.countInfo.pickupStatusId);
            Assert.Equal(2, result[0].wrapper.countInfo.Count);

            // status 2 -> no match on the left join; wrapper itself is non-null (it is always constructed),
            // but wrapper.countInfo is null because the marker gates the inner non-entity object to null
            Assert.Equal(2, result[1].PickupStatusId);
            Assert.NotNull(result[1].wrapper);
            Assert.Null(result[1].wrapper.countInfo);

            // status 3 -> matched, wrapper is non-null, countInfo inside is non-null
            Assert.Equal(3, result[2].PickupStatusId);
            Assert.NotNull(result[2].wrapper);
            Assert.NotNull(result[2].wrapper.countInfo);
            Assert.Equal(3, result[2].wrapper.countInfo.pickupStatusId);
            Assert.Equal(1, result[2].wrapper.countInfo.Count);
        }

        #endregion

        #region Category E: low-priority coverage (sync variant, non-int value-type member)

        [Fact]
        public virtual async Task Anon_whole_object_GroupJoin_DefaultIfEmpty_sync()
        {
            // Sync (ToList) variant of Anon_whole_object_GroupJoin_DefaultIfEmpty: the null-gate lives in the shared shaper, so both the
            // sync and async paths must behave identically.
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .GroupBy(r => r.PickupStatusId, (k, els) => new { pickupStatusId = k, Count = els.Count() });

            var query = from s in context.Statuses
                        join c in categories on s.PickupStatusId equals c.pickupStatusId into g
                        from countInfo in g.DefaultIfEmpty()
                        orderby s.PickupStatusId
                        select new { s.PickupStatusId, countInfo };

            var result = query.ToList();

            Assert.Equal(3, result.Count);

            Assert.Equal(1, result[0].PickupStatusId);
            Assert.NotNull(result[0].countInfo);
            Assert.Equal(1, result[0].countInfo.pickupStatusId);
            Assert.Equal(2, result[0].countInfo.Count);

            Assert.Equal(2, result[1].PickupStatusId);
            Assert.Null(result[1].countInfo);

            Assert.Equal(3, result[2].PickupStatusId);
            Assert.NotNull(result[2].countInfo);
            Assert.Equal(3, result[2].countInfo.pickupStatusId);
            Assert.Equal(1, result[2].countInfo.Count);
        }

        [Fact]
        public virtual async Task Projected_object_with_decimal_member()
        {
            // Exercises the gated branch with a non-int, non-nullable value-type member (decimal), so a
            // type-mapping read other than int flows through the null-gate.
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .GroupBy(r => r.PickupStatusId, (k, els) => new { pickupStatusId = k, Total = els.Sum(x => (decimal)x.PickupStatusId) });

            var query = from s in context.Statuses
                        join c in categories on s.PickupStatusId equals c.pickupStatusId into g
                        from countInfo in g.DefaultIfEmpty()
                        orderby s.PickupStatusId
                        select new { s.PickupStatusId, countInfo };

            var result = await query.ToListAsync();

            Assert.Equal(3, result.Count);

            // status 1 -> matched: two requests, Total = 1 + 1 = 2
            Assert.Equal(1, result[0].PickupStatusId);
            Assert.NotNull(result[0].countInfo);
            Assert.Equal(1, result[0].countInfo.pickupStatusId);
            Assert.Equal(2m, result[0].countInfo.Total);

            // status 2 -> no match: whole object null
            Assert.Equal(2, result[1].PickupStatusId);
            Assert.Null(result[1].countInfo);

            // status 3 -> matched: one request, Total = 3
            Assert.Equal(3, result[2].PickupStatusId);
            Assert.NotNull(result[2].countInfo);
            Assert.Equal(3, result[2].countInfo.pickupStatusId);
            Assert.Equal(3m, result[2].countInfo.Total);
        }

        [Fact]
        public virtual async Task Composed_user_marker_projection_into_subquery_self_heals()
        {
            // Test 25 leaves a cosmetic duplicate output alias at the OUTERMOST SELECT (a user member
            // named "marker" plus the synthetic marker, both surfacing as "marker"). That is harmless at
            // top level (EF binds by ordinal). This test pins that once the SAME projection is composed
            // into a subquery (forced here via Distinct), the duplicate alias SELF-HEALS: the inner level
            // must uniquify the columns to "marker"/"marker0" and produce valid SQL with correct results
            // (no ambiguous-column error).
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .GroupBy(r => r.PickupStatusId, (k, els) => new { pickupStatusId = k, marker = els.Count() });

            var query =
                (from s in context.Statuses
                 join c in categories on s.PickupStatusId equals c.pickupStatusId into g
                 from countInfo in g.DefaultIfEmpty()
                 select new { s.PickupStatusId, countInfo })
                .Distinct();

            var result = await query.OrderBy(x => x.PickupStatusId).ToListAsync();

            Assert.Equal(3, result.Count);

            // status 1 -> matched, user marker = 2
            Assert.Equal(1, result[0].PickupStatusId);
            Assert.NotNull(result[0].countInfo);
            Assert.Equal(2, result[0].countInfo.marker);

            // status 2 -> no match -> whole object null
            Assert.Equal(2, result[1].PickupStatusId);
            Assert.Null(result[1].countInfo);

            // status 3 -> matched, user marker = 1
            Assert.Equal(3, result[2].PickupStatusId);
            Assert.NotNull(result[2].countInfo);
            Assert.Equal(1, result[2].countInfo.marker);
        }

        [Fact]
        public virtual async Task Struct_composed_user_marker_projection_into_subquery_self_heals()
        {
            // Struct analog of Composed_user_marker_projection_into_subquery_self_heals: this fix enables
            // marker-column injection for value-type (MemberInit) inners too, so the same cosmetic
            // duplicate-alias risk (a user struct member named "marker" colliding with the synthetic
            // marker) now applies there as well. Pins that composing the projection into a subquery (forced
            // via Distinct) still self-heals with no ambiguous-column error.
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .GroupBy(
                    r => r.PickupStatusId,
                    (k, els) => new Context30915.CountStructWithMarker30915 { pickupStatusId = k, marker = els.Count() });

            var query =
                (from s in context.Statuses
                 join c in categories on s.PickupStatusId equals c.pickupStatusId into g
                 from countInfo in g.DefaultIfEmpty()
                 select new { s.PickupStatusId, countInfo })
                .Distinct();

            var result = await query.OrderBy(x => x.PickupStatusId).ToListAsync();

            Assert.Equal(3, result.Count);

            // status 1 -> matched, user marker = 2
            Assert.Equal(1, result[0].PickupStatusId);
            Assert.Equal(1, result[0].countInfo.pickupStatusId);
            Assert.Equal(2, result[0].countInfo.marker);

            // status 2 -> no match -> default(CountStructWithMarker30915), i.e. (0, 0)
            Assert.Equal(2, result[1].PickupStatusId);
            Assert.Equal(0, result[1].countInfo.pickupStatusId);
            Assert.Equal(0, result[1].countInfo.marker);

            // status 3 -> matched, user marker = 1
            Assert.Equal(3, result[2].PickupStatusId);
            Assert.Equal(3, result[2].countInfo.pickupStatusId);
            Assert.Equal(1, result[2].countInfo.marker);
        }

        #endregion

        #region Category F: hardening characterization (reachable structural edges of the marker mechanism)

        [Fact]
        public virtual async Task Nested_transparent_identifier_of_entities_as_leftjoin_inner()
        {
            // The only structurally-reachable untested edge: a join-of-entities used as the LEFT JOIN
            // inner. Its shaper is a transparent-identifier NewExpression, so a marker is injected -- but
            // the TI is decomposed before projection, so the marker is unconsumed and must be pruned. The
            // result is all-entity, so it works; the point is to pin that NO spurious marker column leaks.
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var entityPairs = context.Requests
                .Join(context.Statuses, r => r.PickupStatusId, s2 => s2.PickupStatusId, (r, s2) => new { r, s2 });

            var query = context.Statuses
                .LeftJoin(entityPairs, s => s.PickupStatusId, p => p.s2.PickupStatusId, (s, pair) => new { s.PickupStatusId, pair })
                .OrderBy(e => e.PickupStatusId);

            var result = await query.ToListAsync();

            // status 1 -> 2 requests (matched), status 2 -> no match, status 3 -> 1 request.
            // The LEFT JOIN multiplies rows by matches: status 1 yields two rows, status 3 one row, status 2 one (no-match) row.
            Assert.Equal(4, result.Count);

            // status 1 -> two matched rows, each with a pair whose entities reference status 1
            Assert.Equal(1, result[0].PickupStatusId);
            Assert.NotNull(result[0].pair);
            Assert.Equal(1, result[0].pair!.s2!.PickupStatusId);
            Assert.Equal(1, result[1].PickupStatusId);
            Assert.NotNull(result[1].pair);
            Assert.Equal(1, result[1].pair!.s2!.PickupStatusId);

            // status 2 -> no match. The inner shaper is a transparent-identifier { r, s2 } whose decomposed
            // members are entities; the wrapper itself materializes (non-null) with both entity members null,
            // rather than the whole pair being nulled (the pair is not a single user-projected non-entity object).
            Assert.Equal(2, result[2].PickupStatusId);
            Assert.NotNull(result[2].pair);
            Assert.Null(result[2].pair!.r);
            Assert.Null(result[2].pair!.s2);

            // status 3 -> matched
            Assert.Equal(3, result[3].PickupStatusId);
            Assert.NotNull(result[3].pair);
            Assert.Equal(3, result[3].pair!.s2!.PickupStatusId);
        }

        [Fact]
        public virtual async Task Distinct_with_unconsumed_marker_is_benign()
        {
            // A non-entity anon inner with MEMBER-ONLY access (so a marker is injected but unconsumed by
            // the projection) under Distinct. A constant 1 marker cannot change DISTINCT row identity, so
            // the results are correct regardless of whether the marker survives into the DISTINCT.
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .GroupBy(r => r.PickupStatusId, (k, els) => new { pickupStatusId = k, Count = els.Count() });

            var query = (from s in context.Statuses
                         join c in categories on s.PickupStatusId equals c.pickupStatusId into g
                         from countInfo in g.DefaultIfEmpty()
                         select new { s.PickupStatusId, Count = countInfo == null ? 0 : countInfo.Count }).Distinct();

            var result = await query.OrderBy(x => x.PickupStatusId).ToListAsync();

            Assert.Equal(3, result.Count);
            Assert.Equal((1, 2), (result[0].PickupStatusId, result[0].Count));
            Assert.Equal((2, 0), (result[1].PickupStatusId, result[1].Count));
            Assert.Equal((3, 1), (result[2].PickupStatusId, result[2].Count));
        }

        [Fact]
        public virtual async Task Nullable_struct_whole_object_from_nullable_side()
        {
            // Pins the Nullable<T> case: project a CountStruct30915? whole-object from the nullable side. The inner shaper
            // (CountStruct30915 via MemberInit) is what the marker mechanism records against and gates; the Nullable<T> wrapping
            // is a separate Convert applied afterward. A no-match row now gates the inner struct to default(CountStruct30915)
            // (zeroed fields) and THEN wraps it in Nullable<T> -- which correctly produces HasValue=true, not null: casting a
            // real (if zeroed) struct value to Nullable<T> can never itself yield null. This matches LINQ-to-Objects semantics
            // for DefaultIfEmpty() over a value-type sequence, which likewise never produces a true null for a struct.
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .GroupBy(r => r.PickupStatusId, (k, els) => new Context30915.CountStruct30915 { PickupStatusId = k, Count = els.Count() });

            var query = context.Statuses
                .LeftJoin(
                    categories, s => s.PickupStatusId, c => c.PickupStatusId,
                    (s, countInfo) => new { s.PickupStatusId, countInfo = (Context30915.CountStruct30915?)countInfo })
                .OrderBy(e => e.PickupStatusId);

            var result = await query.ToListAsync();

            Assert.Equal(3, result.Count);

            Assert.Equal(1, result[0].PickupStatusId);
            Assert.True(result[0].countInfo.HasValue);
            Assert.Equal(1, result[0].countInfo!.Value.PickupStatusId);
            Assert.Equal(2, result[0].countInfo!.Value.Count);

            // status 2 -> no match; HasValue is true with zeroed fields (see comment above), not null.
            Assert.Equal(2, result[1].PickupStatusId);
            Assert.True(result[1].countInfo.HasValue);
            Assert.Equal(0, result[1].countInfo!.Value.PickupStatusId);
            Assert.Equal(0, result[1].countInfo!.Value.Count);

            Assert.Equal(3, result[2].PickupStatusId);
            Assert.True(result[2].countInfo.HasValue);
            Assert.Equal(3, result[2].countInfo!.Value.PickupStatusId);
            Assert.Equal(1, result[2].countInfo!.Value.Count);
        }

        [Fact]
        public virtual async Task ValueTuple_whole_object_from_nullable_side()
        {
            // Pins that IsTransparentIdentifierType does NOT false-positive on a ValueTuple (it is not the
            // TransparentIdentifier<,> generic type) and that a ValueTuple constructed in a GroupBy projection is a
            // value type so the marker gate never applies. The constructor-bound ValueTuple projection now
            // TRANSLATES: ReplacingExpressionVisitor folds c.Item1 back to its constructor argument, but ONLY because
            // ValueTuple is one of the two BCL types (with Tuple) where the constructor-parameter-to-property mapping
            // is a closed, guaranteed contract rather than a mere convention -- this fold does NOT generalize to
            // arbitrary constructor-bound types (see Dto_constructor_whole_object_LeftJoin /
            // RecordStruct_whole_object_LeftJoin, which remain translation failures). On a no-match row the
            // value-type inner now correctly materializes as default(T) ((0, 0) here) -- matching LINQ-to-Objects
            // DefaultIfEmpty semantics for a value-type sequence -- via the value-type default gate (#38555).
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var tuples = context.Requests
                .GroupBy(r => r.PickupStatusId, (k, els) => new ValueTuple<int, int>(k, els.Count()));

            var query = from s in context.Statuses
                        join c in tuples on s.PickupStatusId equals c.Item1 into g
                        from countInfo in g.DefaultIfEmpty()
                        orderby s.PickupStatusId
                        select new { s.PickupStatusId, tuple = countInfo };

            var result = await query.ToListAsync();

            Assert.Equal(3, result.Count);
            Assert.Equal((1, (1, 2)), (result[0].PickupStatusId, result[0].tuple));
            Assert.Equal((2, (0, 0)), (result[1].PickupStatusId, result[1].tuple));
            Assert.Equal((3, (3, 1)), (result[2].PickupStatusId, result[2].tuple));
        }

        [Fact]
        public virtual async Task Member_only_access_nested_two_joins_deep()
        {
            // Extends the one-level self-heal (Composed_user_marker_projection_into_subquery_self_heals) to a deeper composition: a member-only access of a
            // non-entity inner composed through a SECOND join/subquery. Confirms an injected-but-unused
            // marker causes no ambiguous-column or alias issue two joins deep.
            var contextFactory = await InitializeNonSharedTest<Context30915>(seed: Seed30915);
            using var context = contextFactory.CreateDbContext();

            var categories = context.Requests
                .GroupBy(r => r.PickupStatusId, (k, els) => new { pickupStatusId = k, Count = els.Count() });

            var firstLevel = (from s in context.Statuses
                              join c in categories on s.PickupStatusId equals c.pickupStatusId into g
                              from countInfo in g.DefaultIfEmpty()
                              select new { s.PickupStatusId, Count = countInfo == null ? 0 : countInfo.Count }).Distinct();

            var query = from f in firstLevel
                        join s2 in context.Statuses on f.PickupStatusId equals s2.PickupStatusId
                        orderby s2.PickupStatusId
                        select new
                        {
                            s2.PickupStatusId,
                            s2.Name,
                            f.Count
                        };

            var result = await query.ToListAsync();

            Assert.Equal(3, result.Count);
            Assert.Equal((1, "Active", 2), (result[0].PickupStatusId, result[0].Name, result[0].Count));
            Assert.Equal((2, "NoRequests", 0), (result[1].PickupStatusId, result[1].Name, result[1].Count));
            Assert.Equal((3, "Busy", 1), (result[2].PickupStatusId, result[2].Name, result[2].Count));
        }

        #endregion

        protected abstract Task Seed30915(Context30915 context);

        // Provider-agnostic seed for the matched-null-aggregate invariant (Matched_row_with_null_aggregate_keeps_object_non_null): status 4 MATCHES
        // (two requests) but Max(Priority) over the matched group is null; status 2 is a genuine no-match.
        private static async Task Seed30915MatchedNullAggregate(Context30915 context)
        {
            context.Statuses.AddRange(
                new Context30915.PickupStatus30915 { PickupStatusId = 1, Name = "HasPriority" },
                new Context30915.PickupStatus30915 { PickupStatusId = 2, Name = "NoRequests" },
                new Context30915.PickupStatus30915 { PickupStatusId = 4, Name = "AllNullPriority" });

            context.Requests.AddRange(
                new Context30915.PickupRequest30915 { PickupStatusId = 1, Priority = 5 },
                new Context30915.PickupRequest30915 { PickupStatusId = 4, Priority = null },
                new Context30915.PickupRequest30915 { PickupStatusId = 4, Priority = null });

            await context.SaveChangesAsync();
        }

        // Provider-agnostic seed for the matched-zero-aggregate invariant (Matched_struct_row_with_zero_aggregate_keeps_real_key):
        // status 4 MATCHES (one request) but the filtered Count(x => x.Priority > 100) aggregate is 0; status 2 is a genuine
        // no-match.
        private static async Task Seed30915MatchedZeroAggregate(Context30915 context)
        {
            context.Statuses.AddRange(
                new Context30915.PickupStatus30915 { PickupStatusId = 1, Name = "HighPriority" },
                new Context30915.PickupStatus30915 { PickupStatusId = 2, Name = "NoRequests" },
                new Context30915.PickupStatus30915 { PickupStatusId = 4, Name = "ZeroFilteredCount" });

            context.Requests.AddRange(
                new Context30915.PickupRequest30915 { PickupStatusId = 1, Priority = 200 },
                new Context30915.PickupRequest30915 { PickupStatusId = 4, Priority = 5 });

            await context.SaveChangesAsync();
        }

        protected class Context30915(DbContextOptions options) : DbContext(options)
        {
            public DbSet<PickupStatus30915> Statuses { get; set; } = null!;
            public DbSet<PickupRequest30915> Requests { get; set; } = null!;

            protected override void OnModelCreating(ModelBuilder modelBuilder)
                => modelBuilder.Entity<PickupStatus30915>(b =>
                {
                    b.HasKey(e => e.PickupStatusId);
                    b.Property(e => e.PickupStatusId).ValueGeneratedNever();
                });

            public class PickupStatus30915
            {
                public int PickupStatusId { get; set; }
                public string Name { get; set; } = null!;
            }

            public class PickupRequest30915
            {
                public int Id { get; set; }
                public int PickupStatusId { get; set; }
                public int? Priority { get; set; }
            }

            public class CountDto30915
            {
                public int PickupStatusId { get; set; }
                public int Count { get; set; }
            }

            public class CountDtoCtor30915(int pickupStatusId, int count)
            {
                public int PickupStatusId { get; } = pickupStatusId;
                public int Count { get; } = count;
            }

            public struct CountStruct30915
            {
                public int PickupStatusId { get; set; }
                public int Count { get; set; }
            }

            public struct CountStructWithMarker30915
            {
                public int pickupStatusId { get; set; }
                public int marker { get; set; }
            }

            public record struct CountRecordStruct30915(int PickupStatusId, int Count);
        }

        #endregion

        #region 33663

        [Theory, MemberData(nameof(IsAsyncData))]
        public virtual async Task GroupBy_nullable_foreign_key_in_anonymous_key(bool async)
        {
            var contextFactory = await InitializeNonSharedTest<Context33663>(seed: async c =>
            {
                var country = new Context33663.Country();
                c.AddRange(
                    new Context33663.Company { Country = country },
                    new Context33663.Company { Country = country },
                    new Context33663.Company());
                await c.SaveChangesAsync();
            });
            using var context = contextFactory.CreateDbContext();

            var group = context.Companies.GroupBy(x => new { x.CountryId });
            var group1 = context.Companies.GroupBy(x => new { x.CountryId, x.Id });
            var select2 = group.Select(x => new { x.Key, C = x.ToArray() });
            var select4 = group1.Select(x => new { x.Key, C = x.ToArray() });

            var groupRes = async ? await group.ToListAsync() : group.ToList();
            var groupres1 = async ? await group1.ToListAsync() : group1.ToList();
            var select2Res = async ? await select2.ToListAsync() : select2.ToList();
            var select4Res = async ? await select4.ToListAsync() : select4.ToList();

            Assert.Equal([1, 2], groupRes.Select(g => g.Count()).Order());
            Assert.Single(groupRes, g => g.Key.CountryId == null);
            Assert.Equal([1, 1, 1], groupres1.Select(g => g.Count()));
            Assert.Equal([1, 2], select2Res.Select(g => g.C.Length).Order());
            Assert.Single(select2Res, g => g.Key.CountryId == null);
            Assert.Equal([1, 1, 1], select4Res.Select(g => g.C.Length));
        }

        // Protected so that it can be used by inheriting tests, and so that things like unused setters are not removed.
        protected class Context33663(DbContextOptions options) : DbContext(options)
        {
            public DbSet<Company> Companies
                => Set<Company>();

            public class Country
            {
                public int Id { get; set; }
            }

            public class Company
            {
                public int Id { get; set; }
                public int? CountryId { get; set; }
                public Country? Country { get; set; }
            }
        }

        #endregion

        #region 39241

        [Theory, MemberData(nameof(IsAsyncData))]
        public virtual async Task GroupBy_elements_with_keys_differing_only_in_case(bool async)
        {
            var contextFactory = await InitializeNonSharedTest<Context39241>(seed: async c =>
            {
                c.AddRange(
                    new Context39241.Employee { Name = "Alice", DepartmentName = "Engineering" },
                    new Context39241.Employee { Name = "Bob", DepartmentName = "Engineering" },
                    new Context39241.Employee { Name = "Cheng", DepartmentName = "Engineering" },
                    new Context39241.Employee { Name = "Fen", DepartmentName = "engineering" },
                    new Context39241.Employee { Name = "Dara", DepartmentName = "Sales" });
                await c.SaveChangesAsync();
            });
            using var context = contextFactory.CreateDbContext();

            // Whether keys differing only in case are one group depends on the database's collation; either way, the groupings have to
            // be the database's groups.
            var databaseGroups = context.Employees.GroupBy(e => e.DepartmentName).Select(g => g.Count());
            var groupings = context.Employees.GroupBy(e => e.DepartmentName).Select(g => g.Select(e => e.Name).ToList());

            var databaseGroupsRes = async ? await databaseGroups.ToListAsync() : databaseGroups.ToList();
            ClearLog();
            var groupingsRes = async ? await groupings.ToListAsync() : groupings.ToList();

            Assert.Equal(databaseGroupsRes.Order(), groupingsRes.Select(g => g.Count).Order());
            Assert.Equal(["Alice", "Bob", "Cheng", "Dara", "Fen"], groupingsRes.SelectMany(g => g).Order());
        }

        // Protected so that it can be used by inheriting tests, and so that things like unused setters are not removed.
        protected class Context39241(DbContextOptions options) : DbContext(options)
        {
            public DbSet<Employee> Employees
                => Set<Employee>();

            public class Employee
            {
                public int Id { get; set; }
                public string Name { get; set; } = null!;
                public string DepartmentName { get; set; } = null!;
            }
        }

        #endregion

        #region 31388

        // A keyless entity has no identifier, so the grouping terms have to stand in for it when a final GroupBy is shaped on the client.
        // Without one, the rows of every group looked like part of the first group (or, before that was guarded, the query threw).
        [Theory, MemberData(nameof(IsAsyncData))]
        public virtual async Task Keyless_entity_final_GroupBy_with_ToDictionary(bool async)
        {
            var contextFactory = await SeedKeyless31388();
            using var context = contextFactory.CreateDbContext();

            var query = context.Sales
                .Where(s => s.Amount > 0)
                .GroupBy(s => new { s.Region, s.Product });

            var result = async
                ? await query.ToDictionaryAsync(g => g.Key.Region, g => g.Key.Product)
                : query.ToDictionary(g => g.Key.Region, g => g.Key.Product);

            Assert.Equal(
                new Dictionary<string, string> { ["North"] = "Chair", ["South"] = "Desk" },
                result);
        }

        [Theory, MemberData(nameof(IsAsyncData))]
        public virtual async Task Keyless_entity_final_GroupBy_with_elements(bool async)
        {
            var contextFactory = await SeedKeyless31388();
            using var context = contextFactory.CreateDbContext();

            var query = context.Sales.GroupBy(s => s.Region);

            var result = async ? await query.ToListAsync() : query.ToList();

            Assert.Equal(["North", "South"], result.Select(g => g.Key).Order());
            Assert.Equal([1, 2, 3], result.Single(g => g.Key == "North").Select(s => s.Amount).Order());
            Assert.Equal([4], result.Single(g => g.Key == "South").Select(s => s.Amount));
        }

        // The grouping key can be null, and can be computed (which pushes the query down into a subquery).
        [Theory, MemberData(nameof(IsAsyncData))]
        public virtual async Task Keyless_entity_final_GroupBy_with_null_key(bool async)
        {
            var contextFactory = await SeedKeyless31388();
            using var context = contextFactory.CreateDbContext();

            var query = context.Sales.GroupBy(s => s.Category);

            var result = async ? await query.ToListAsync() : query.ToList();

            Assert.Equal([null, "A"], result.Select(g => g.Key).OrderBy(k => k));
            Assert.Equal([2, 3], result.Single(g => g.Key == null).Select(s => s.Amount).Order());
            Assert.Equal([1, 4], result.Single(g => g.Key == "A").Select(s => s.Amount).Order());
        }

        [Theory, MemberData(nameof(IsAsyncData))]
        public virtual async Task Keyless_entity_final_GroupBy_with_computed_key(bool async)
        {
            var contextFactory = await SeedKeyless31388();
            using var context = contextFactory.CreateDbContext();

            var query = context.Sales.GroupBy(s => s.Amount % 2);

            var result = async ? await query.ToListAsync() : query.ToList();

            Assert.Equal([0, 1], result.Select(g => g.Key).Order());
            Assert.Equal([2, 4], result.Single(g => g.Key == 0).Select(s => s.Amount).Order());
            Assert.Equal([1, 3], result.Single(g => g.Key == 1).Select(s => s.Amount).Order());
        }

        private async Task<ContextFactory<Context31388>> SeedKeyless31388()
            => await InitializeNonSharedTest<Context31388>(
                seed: c => c.Database.ExecuteSqlRawAsync(
                    """
INSERT INTO Sales (Region, Product, Amount, Category) VALUES ('North', 'Chair', 1, 'A'), ('North', 'Chair', 2, NULL), ('North', 'Chair', 3, NULL), ('South', 'Desk', 4, 'A')
"""));

        protected class Context31388(DbContextOptions options) : DbContext(options)
        {
            public DbSet<Sale> Sales
                => Set<Sale>();

            protected override void OnModelCreating(ModelBuilder modelBuilder)
                => modelBuilder.Entity<Sale>().HasNoKey().ToTable("Sales");

            public class Sale
            {
                public string Region { get; set; } = null!;
                public string Product { get; set; } = null!;
                public int Amount { get; set; }
                public string? Category { get; set; }
            }
        }

        #endregion

        #region 33494

        // A non-distinct set operation (UNION ALL) has no identifier, so a final GroupBy over it had the same problem as a keyless entity.
        [Theory, MemberData(nameof(IsAsyncData))]
        public virtual async Task Final_GroupBy_over_set_operation(bool async)
        {
            var contextFactory = await SeedSetOperations33494();
            using var context = contextFactory.CreateDbContext();

            var query = context.Managers.Where(m => m.Name != "Cheng")
                .Concat(context.Managers.Where(m => m.Name == "Cheng"))
                .GroupBy(m => m.Name);

            var result = async ? await query.ToListAsync() : query.ToList();

            Assert.Equal(["Alice", "Bob", "Cheng"], result.Select(g => g.Key).Order());
            Assert.Equal([2, 1, 1], result.OrderBy(g => g.Key).Select(g => g.Count()));
        }

        // A distinct set operation keeps the identifier, so the elements of each group can be told apart and projected as a collection.
        // This is the shape from the issue.
        [Theory, MemberData(nameof(IsAsyncData))]
        public virtual async Task Final_GroupBy_over_Except_with_collection(bool async)
        {
            var contextFactory = await SeedSetOperations33494();
            using var context = contextFactory.CreateDbContext();

            var query = context.Companies.Select(c => c.Manager)
                .Except(context.Managers.Where(m => m.Name == "Cheng"))
                .GroupBy(m => m.Name)
                .Select(g => new { g.Key, Count = g.Count(), Ids = g.Select(m => m.Id).ToList() });

            var result = async ? await query.ToListAsync() : query.ToList();

            Assert.Equal(["Alice", "Bob"], result.Select(g => g.Key).Order());
            Assert.Equal([2, 1], result.OrderBy(g => g.Key).Select(g => g.Count));
            Assert.Equal([1, 2], result.Single(g => g.Key == "Alice").Ids.Order());
            Assert.Equal([3], result.Single(g => g.Key == "Bob").Ids);
        }

        // UNION ALL has no identifier, so the elements of a group can't be told apart on the client. This is the same limitation as for
        // a collection projected from a Concat; see the *SetOperations* tests.
        [Theory, MemberData(nameof(IsAsyncData))]
        public virtual async Task Final_GroupBy_over_Concat_with_collection_throws(bool async)
        {
            var contextFactory = await SeedSetOperations33494();
            using var context = contextFactory.CreateDbContext();

            var query = context.Managers.Where(m => m.Name != "Cheng")
                .Concat(context.Managers.Where(m => m.Name == "Cheng"))
                .GroupBy(m => m.Name)
                .Select(g => new { g.Key, Count = g.Count(), Ids = g.Select(m => m.Id).ToList() });

            var message = (await Assert.ThrowsAsync<InvalidOperationException>(
                async () => _ = async ? await query.ToListAsync() : query.ToList())).Message;

            Assert.Equal(RelationalStrings.InsufficientInformationToIdentifyElementOfCollectionJoin, message);
        }

        private async Task<ContextFactory<Context33494>> SeedSetOperations33494()
            => await InitializeNonSharedTest<Context33494>(seed: async c =>
            {
                Context33494.Manager[] managers =
                [
                    new() { Name = "Alice" },
                    new() { Name = "Alice" },
                    new() { Name = "Bob" },
                    new() { Name = "Cheng" }
                ];
                c.AddRange(managers);
                c.AddRange(managers.Select(m => new Context33494.Company { Manager = m }));
                await c.SaveChangesAsync();
            });

        protected class Context33494(DbContextOptions options) : DbContext(options)
        {
            public DbSet<Manager> Managers
                => Set<Manager>();

            public DbSet<Company> Companies
                => Set<Company>();

            public class Manager
            {
                public int Id { get; set; }
                public string Name { get; set; } = null!;
            }

            public class Company
            {
                public int Id { get; set; }
                public Manager Manager { get; set; } = null!;
            }
        }

        #endregion

        #region 39366

        [Theory, MemberData(nameof(IsAsyncData))]
        public virtual async Task GroupBy_value_converted_reference_type_key_with_elements_and_aggregate(bool async)
        {
            var contextFactory = await InitializeNonSharedTest<ContextConvertedReferenceKey>(seed: c => c.SeedAsync());
            using var context = contextFactory.CreateDbContext();

            var query = context.Posts
                .GroupBy(p => p.Tag)
                .Select(g => new { g.Key, Ids = g.Select(p => p.Id).ToList(), Count = g.Count() });

            var result = async ? await query.ToListAsync() : query.ToList();

            Assert.Collection(
                result.OrderBy(g => g.Key.Name),
                efcore =>
                {
                    Assert.Equal("efcore", efcore.Key.Name);
                    Assert.Equal([1, 2], efcore.Ids.Order());
                    Assert.Equal(2, efcore.Count);
                },
                linq =>
                {
                    Assert.Equal("linq", linq.Key.Name);
                    Assert.Equal([3], linq.Ids);
                    Assert.Equal(1, linq.Count);
                });
        }

        [Theory, MemberData(nameof(IsAsyncData))]
        public virtual async Task Distinct_value_converted_reference_type_with_collection(bool async)
        {
            var contextFactory = await InitializeNonSharedTest<ContextConvertedReferenceKey>(seed: c => c.SeedAsync());
            using var context = contextFactory.CreateDbContext();

            var query = context.Posts
                .Select(p => p.Tag)
                .Distinct()
                .Select(t => new { Tag = t, Ids = context.Posts.Where(p => p.Tag == t).Select(p => p.Id).ToList() });

            var result = async ? await query.ToListAsync() : query.ToList();

            Assert.Collection(
                result.OrderBy(t => t.Tag.Name),
                efcore =>
                {
                    Assert.Equal("efcore", efcore.Tag.Name);
                    Assert.Equal([1, 2], efcore.Ids.Order());
                },
                linq =>
                {
                    Assert.Equal("linq", linq.Tag.Name);
                    Assert.Equal([3], linq.Ids);
                });
        }

        // A set operation's projected columns become its identifiers.
        [Theory, MemberData(nameof(IsAsyncData))]
        public virtual async Task Union_value_converted_reference_type_with_collection(bool async)
        {
            var contextFactory = await InitializeNonSharedTest<ContextConvertedReferenceKey>(seed: c => c.SeedAsync());
            using var context = contextFactory.CreateDbContext();

            var query = context.Posts.Where(p => p.Id < 3).Select(p => p.Tag)
                .Union(context.Posts.Where(p => p.Id > 1).Select(p => p.Tag))
                .Select(t => new { Tag = t, Ids = context.Posts.Where(p => p.Tag == t).Select(p => p.Id).ToList() });

            var result = async ? await query.ToListAsync() : query.ToList();

            Assert.Collection(
                result.OrderBy(t => t.Tag.Name),
                efcore =>
                {
                    Assert.Equal("efcore", efcore.Tag.Name);
                    Assert.Equal([1, 2], efcore.Ids.Order());
                },
                linq =>
                {
                    Assert.Equal("linq", linq.Tag.Name);
                    Assert.Equal([3], linq.Ids);
                });
        }

        // An entity's key becomes the identifier of a set operation over it.
        [Theory, MemberData(nameof(IsAsyncData))]
        public virtual Task Union_entity_with_value_converted_key_with_collection(bool async)
            => AssertUnionEntityWithConvertedKey(async, splitQuery: false);

        [Theory, MemberData(nameof(IsAsyncData))]
        public virtual Task Union_entity_with_value_converted_key_with_split_collection(bool async)
            => AssertUnionEntityWithConvertedKey(async, splitQuery: true);

        private async Task AssertUnionEntityWithConvertedKey(bool async, bool splitQuery)
        {
            var contextFactory = await InitializeNonSharedTest<ContextConvertedEntityKey>(seed: c => c.SeedAsync());
            using var context = contextFactory.CreateDbContext();

            var query = context.Blogs.Where(b => b.Name == "efcore")
                .Union(context.Blogs.Where(b => b.Name == "linq"))
                .Select(b => new { b.Name, PostIds = b.Posts.Select(p => p.Id).ToList() });
            if (splitQuery)
            {
                query = query.AsSplitQuery();
            }

            var result = async ? await query.ToListAsync() : query.ToList();

            Assert.Collection(
                result.OrderBy(b => b.Name),
                efcore =>
                {
                    Assert.Equal("efcore", efcore.Name);
                    Assert.Equal([1, 2], efcore.PostIds.Order());
                },
                linq =>
                {
                    Assert.Equal("linq", linq.Name);
                    Assert.Equal([3], linq.PostIds);
                });
        }

        // Protected so that it can be used by inheriting tests, and so that things like unused setters are not removed.
        protected class ContextConvertedEntityKey(DbContextOptions options) : DbContext(options)
        {
            public DbSet<Blog> Blogs
                => Set<Blog>();

            protected override void OnModelCreating(ModelBuilder modelBuilder)
            {
                modelBuilder.Entity<Blog>().Property(b => b.Id).HasConversion(k => k.Value, v => new BlogKey(v)).ValueGeneratedNever();
                modelBuilder.Entity<Post>().Property(p => p.Id).ValueGeneratedNever();
                modelBuilder.Entity<Post>().Property(p => p.BlogId).HasConversion(k => k.Value, v => new BlogKey(v));
            }

            public Task SeedAsync()
            {
                AddRange(
                    new Blog
                    {
                        Id = new BlogKey(10),
                        Name = "efcore",
                        Posts = [new Post { Id = 1 }, new Post { Id = 2 }]
                    },
                    new Blog
                    {
                        Id = new BlogKey(20),
                        Name = "linq",
                        Posts = [new Post { Id = 3 }]
                    });

                return SaveChangesAsync();
            }

            public class Blog
            {
                public BlogKey Id { get; set; } = null!;
                public string Name { get; set; } = null!;
                public List<Post> Posts { get; set; } = [];
            }

            public class Post
            {
                public int Id { get; set; }
                public BlogKey BlogId { get; set; } = null!;
            }

            // A strongly typed key, as commonly converted.
            public record BlogKey(int Value);
        }

        // Protected so that it can be used by inheriting tests, and so that things like unused setters are not removed.
        protected class ContextConvertedReferenceKey(DbContextOptions options) : DbContext(options)
        {
            public DbSet<Post> Posts
                => Set<Post>();

            protected override void OnModelCreating(ModelBuilder modelBuilder)
            {
                modelBuilder.Entity<Post>().Property(p => p.Id).ValueGeneratedNever();
                modelBuilder.Entity<Post>().Property(p => p.Tag).HasConversion(t => t.Name, n => new Tag { Name = n });
            }

            public Task SeedAsync()
            {
                AddRange(
                    new Post { Id = 1, Tag = new Tag { Name = "efcore" } },
                    new Post { Id = 2, Tag = new Tag { Name = "efcore" } },
                    new Post { Id = 3, Tag = new Tag { Name = "linq" } });

                return SaveChangesAsync();
            }

            public class Post
            {
                public int Id { get; set; }
                public Tag Tag { get; set; } = null!;
            }

            // Deliberately without Equals/GetHashCode overrides: two instances read from the same database value are distinct.
            public class Tag
            {
                public string Name { get; set; } = null!;
            }
        }

        // A final GroupBy's key is compared as LINQ would compare it, as the model value: database values that the converter reads as
        // the same one belong to the same grouping, unlike a collection's identifiers, which are compared as provider values.
        [Theory, MemberData(nameof(IsAsyncData))]
        public virtual async Task Final_GroupBy_value_converted_key_read_as_same_value_from_different_database_values(bool async)
        {
            var contextFactory = await InitializeNonSharedTest<ContextLossyConvertedKey>(seed: c => c.SeedAsync());
            using var context = contextFactory.CreateDbContext();

            var query = context.Items.GroupBy(i => i.Number);

            var result = async ? await query.ToListAsync() : query.ToList();

            Assert.Collection(
                result.OrderBy(g => g.Key),
                one =>
                {
                    Assert.Equal(1, one.Key);
                    Assert.Equal([1, 2, 4], one.Select(i => i.Id).Order());
                },
                two =>
                {
                    Assert.Equal(2, two.Key);
                    Assert.Equal([3], two.Select(i => i.Id));
                });
        }

        // Protected so that it can be used by inheriting tests, and so that things like unused setters are not removed.
        protected class ContextLossyConvertedKey(DbContextOptions options) : DbContext(options)
        {
            public DbSet<Item> Items
                => Set<Item>();

            protected override void OnModelCreating(ModelBuilder modelBuilder)
            {
                modelBuilder.Entity<Item>().Property(i => i.Id).ValueGeneratedNever();
                modelBuilder.Entity<Item>().Property(i => i.Number).HasConversion(n => n.ToString(), s => int.Parse(s));
            }

            // "1" and "01" are both read as 1; EF only writes the former, so the rows are inserted directly.
            public Task SeedAsync()
            {
                var sqlGenerationHelper = this.GetService<ISqlGenerationHelper>();
                var entityType = Model.FindEntityType(typeof(Item))!;
                var table = StoreObjectIdentifier.Table(entityType.GetTableName()!, entityType.GetSchema());
                var tableName = sqlGenerationHelper.DelimitIdentifier(table.Name, table.Schema);
                var idColumn = sqlGenerationHelper.DelimitIdentifier(entityType.FindProperty(nameof(Item.Id))!.GetColumnName(table)!);
                var numberColumn = sqlGenerationHelper.DelimitIdentifier(
                    entityType.FindProperty(nameof(Item.Number))!.GetColumnName(table)!);

                return Database.ExecuteSqlRawAsync(
                    $"INSERT INTO {tableName} ({idColumn}, {numberColumn}) VALUES (1, '1'), (2, '01'), (3, '2'), (4, '1')");
            }

            public class Item
            {
                public int Id { get; set; }
                public int Number { get; set; }
            }
        }

        // A distinct complex type is identified by all its columns, which include a converted property's.
        [Theory, MemberData(nameof(IsAsyncData))]
        public virtual async Task Distinct_complex_type_with_value_converted_reference_type_with_collection(bool async)
        {
            var contextFactory = await InitializeNonSharedTest<ContextConvertedReferenceInComplexType>(seed: c => c.SeedAsync());
            using var context = contextFactory.CreateDbContext();

            var query = context.Posts
                .Select(p => p.Details)
                .Distinct()
                .Select(d => new { Details = d, Ids = context.Posts.Where(p => p.Details.Tag == d.Tag).Select(p => p.Id).ToList() });

            var result = async ? await query.ToListAsync() : query.ToList();

            AssertDetails(result.Select(r => (r.Details, r.Ids)));
        }

        [Theory, MemberData(nameof(IsAsyncData))]
        public virtual async Task Distinct_complex_type_with_value_converted_reference_type_with_split_collection(bool async)
        {
            var contextFactory = await InitializeNonSharedTest<ContextConvertedReferenceInComplexType>(seed: c => c.SeedAsync());
            using var context = contextFactory.CreateDbContext();

            var query = context.Posts
                .Select(p => p.Details)
                .Distinct()
                .Select(d => new { Details = d, Ids = context.Posts.Where(p => p.Details.Tag == d.Tag).Select(p => p.Id).ToList() })
                .AsSplitQuery();

            var result = async ? await query.ToListAsync() : query.ToList();

            AssertDetails(result.Select(r => (r.Details, r.Ids)));
        }

        private static void AssertDetails(IEnumerable<(ContextConvertedReferenceInComplexType.Details Details, List<int> Ids)> result)
            => Assert.Collection(
                result.OrderBy(r => r.Details.Tag.Name).ThenBy(r => r.Details.Rating),
                efcore1 =>
                {
                    Assert.Equal(("efcore", 1), (efcore1.Details.Tag.Name, efcore1.Details.Rating));
                    Assert.Equal([1, 2, 3], efcore1.Ids.Order());
                },
                efcore2 =>
                {
                    Assert.Equal(("efcore", 2), (efcore2.Details.Tag.Name, efcore2.Details.Rating));
                    Assert.Equal([1, 2, 3], efcore2.Ids.Order());
                },
                linq =>
                {
                    Assert.Equal(("linq", 1), (linq.Details.Tag.Name, linq.Details.Rating));
                    Assert.Equal([4], linq.Ids);
                });

        // Protected so that it can be used by inheriting tests, and so that things like unused setters are not removed.
        protected class ContextConvertedReferenceInComplexType(DbContextOptions options) : DbContext(options)
        {
            public DbSet<Post> Posts
                => Set<Post>();

            protected override void OnModelCreating(ModelBuilder modelBuilder)
            {
                modelBuilder.Entity<Post>().Property(p => p.Id).ValueGeneratedNever();
                modelBuilder.Entity<Post>().ComplexProperty(
                    p => p.Details, d => d.Property(d => d.Tag).HasConversion(t => t.Name, n => new Tag { Name = n }));
            }

            public Task SeedAsync()
            {
                AddRange(
                    new Post { Id = 1, Details = new Details { Tag = new Tag { Name = "efcore" }, Rating = 1 } },
                    new Post { Id = 2, Details = new Details { Tag = new Tag { Name = "efcore" }, Rating = 1 } },
                    new Post { Id = 3, Details = new Details { Tag = new Tag { Name = "efcore" }, Rating = 2 } },
                    new Post { Id = 4, Details = new Details { Tag = new Tag { Name = "linq" }, Rating = 1 } });

                return SaveChangesAsync();
            }

            public class Post
            {
                public int Id { get; set; }
                public Details Details { get; set; } = null!;
            }

            public class Details
            {
                public Tag Tag { get; set; } = null!;
                public int Rating { get; set; }
            }

            // Deliberately without Equals/GetHashCode overrides: two instances read from the same database value are distinct.
            public class Tag
            {
                public string Name { get; set; } = null!;
            }
        }

        [Theory, MemberData(nameof(IsAsyncData))]
        public virtual async Task Distinct_value_converted_string_with_nondeterministic_write_with_collection(bool async)
        {
            var contextFactory = await InitializeNonSharedTest<ContextNondeterministicConvertedKey>(seed: c => c.SeedAsync());
            using var context = contextFactory.CreateDbContext();

            var query = context.Posts
                .Select(p => p.Tag)
                .Distinct()
                .Select(t => new { Tag = t, Ids = context.Posts.Where(p => p.Tag == t).Select(p => p.Id).ToList() });

            var result = async ? await query.ToListAsync() : query.ToList();

            // Every stored value is distinct, but the strings read back are compared as strings, as they always were: comparing them
            // by converting them back to provider values would never match even the row just read, and never finish.
            Assert.Equal([1, 2, 3], result.SelectMany(t => t.Ids).Order());
        }

        // Protected so that it can be used by inheriting tests, and so that things like unused setters are not removed.
        protected class ContextNondeterministicConvertedKey(DbContextOptions options) : DbContext(options)
        {
            public DbSet<Post> Posts
                => Set<Post>();

            protected override void OnModelCreating(ModelBuilder modelBuilder)
            {
                modelBuilder.Entity<Post>().Property(p => p.Id).ValueGeneratedNever();

                // Like randomized encryption, writing the same value twice stores two different values.
                modelBuilder.Entity<Post>().Property(p => p.Tag).HasConversion(
                    t => t + "#" + Guid.NewGuid(),
                    s => s.Substring(0, s.IndexOf('#')));
            }

            public Task SeedAsync()
            {
                AddRange(
                    new Post { Id = 1, Tag = "efcore" },
                    new Post { Id = 2, Tag = "efcore" },
                    new Post { Id = 3, Tag = "linq" });

                return SaveChangesAsync();
            }

            public class Post
            {
                public int Id { get; set; }
                public string Tag { get; set; } = null!;
            }
        }

        [Theory, MemberData(nameof(IsAsyncData))]
        public virtual async Task Distinct_value_converted_object_with_collection(bool async)
        {
            var contextFactory = await InitializeNonSharedTest<ContextConvertedObjectKey>(seed: c => c.SeedAsync());
            using var context = contextFactory.CreateDbContext();

            var query = context.Posts
                .Select(p => p.Tag)
                .Distinct()
                .Select(t => new { Tag = t, Ids = context.Posts.Where(p => p.Tag == t).Select(p => p.Id).ToList() });

            var result = async ? await query.ToListAsync() : query.ToList();

            Assert.Collection(
                result.OrderBy(t => ((ContextConvertedObjectKey.Tag)t.Tag).Name),
                efcore =>
                {
                    Assert.Equal("efcore", ((ContextConvertedObjectKey.Tag)efcore.Tag).Name);
                    Assert.Equal([1, 2], efcore.Ids.Order());
                },
                linq =>
                {
                    Assert.Equal("linq", ((ContextConvertedObjectKey.Tag)linq.Tag).Name);
                    Assert.Equal([3], linq.Ids);
                });
        }

        // Protected so that it can be used by inheriting tests, and so that things like unused setters are not removed.
        protected class ContextConvertedObjectKey(DbContextOptions options) : DbContext(options)
        {
            public DbSet<Post> Posts
                => Set<Post>();

            protected override void OnModelCreating(ModelBuilder modelBuilder)
            {
                modelBuilder.Entity<Post>().Property(p => p.Id).ValueGeneratedNever();
                modelBuilder.Entity<Post>().Property(p => p.Tag).HasConversion<string>(t => ((Tag)t).Name, n => new Tag { Name = n });
            }

            public Task SeedAsync()
            {
                AddRange(
                    new Post { Id = 1, Tag = new Tag { Name = "efcore" } },
                    new Post { Id = 2, Tag = new Tag { Name = "efcore" } },
                    new Post { Id = 3, Tag = new Tag { Name = "linq" } });

                return SaveChangesAsync();
            }

            public class Post
            {
                public int Id { get; set; }
                public object Tag { get; set; } = null!;
            }

            // The default comparer for object compares with ==, so even an Equals override doesn't make two reads equal.
            public class Tag
            {
                public string Name { get; set; } = null!;

                public override bool Equals(object? obj)
                    => obj is Tag other && other.Name == Name;

                public override int GetHashCode()
                    => Name.GetHashCode();
            }
        }

        [Theory, MemberData(nameof(IsAsyncData))]
        public virtual async Task Distinct_primitive_collection_with_collection(bool async)
        {
            var contextFactory = await InitializeNonSharedTest<ContextPrimitiveCollectionKey>(seed: c => c.SeedAsync());
            using var context = contextFactory.CreateDbContext();

            var query = context.Posts
                .Select(p => p.Tags)
                .Distinct()
                .Select(t => new { Tags = t, Ids = context.Posts.Where(p => p.Tags == t).Select(p => p.Id).ToList() });

            var result = async ? await query.ToListAsync() : query.ToList();

            // The mapping's own structural comparer is kept, rather than serializing both lists again to compare them.
            Assert.Collection(
                result.OrderBy(t => t.Tags[0]),
                efcore =>
                {
                    Assert.Equal(["efcore", "query"], efcore.Tags);
                    Assert.Equal([1, 2], efcore.Ids.Order());
                },
                linq =>
                {
                    Assert.Equal(["linq"], linq.Tags);
                    Assert.Equal([3], linq.Ids);
                });
        }

        // Protected so that it can be used by inheriting tests, and so that things like unused setters are not removed.
        protected class ContextPrimitiveCollectionKey(DbContextOptions options) : DbContext(options)
        {
            public DbSet<Post> Posts
                => Set<Post>();

            protected override void OnModelCreating(ModelBuilder modelBuilder)
                => modelBuilder.Entity<Post>().Property(p => p.Id).ValueGeneratedNever();

            public Task SeedAsync()
            {
                AddRange(
                    new Post { Id = 1, Tags = ["efcore", "query"] },
                    new Post { Id = 2, Tags = ["efcore", "query"] },
                    new Post { Id = 3, Tags = ["linq"] });

                return SaveChangesAsync();
            }

            public class Post
            {
                public int Id { get; set; }
                public List<string> Tags { get; set; } = null!;
            }
        }

        #endregion

        #region 30233

        [Theory, MemberData(nameof(IsAsyncData))]
        public virtual async Task Sum_over_property_with_value_converter_that_converts_nulls(bool async)
        {
            var contextFactory = await InitializeNonSharedTest<Context30233>(seed: async c =>
            {
                c.AddRange(
                    new Context30233.Entity { Id = 1, Group = 1, LongValue = 5, DecimalValue = 1.5m },
                    new Context30233.Entity { Id = 2, Group = 1 },
                    new Context30233.Entity { Id = 3, Group = 2, LongValue = 3, DecimalValue = 2.5m });
                await c.SaveChangesAsync();
            });
            using var context = contextFactory.CreateDbContext();

            var query = context.Set<Context30233.Entity>()
                .GroupBy(e => e.Group)
                .Select(g => new
                {
                    g.Key,
                    SumLong = g.Sum(e => e.LongValue),
                    SumDecimal = g.Sum(e => e.DecimalValue)
                })
                .OrderBy(x => x.Key);

            var result = async
                ? await query.ToListAsync()
                : query.ToList();

            Assert.Collection(
                result,
                r =>
                {
                    Assert.Equal(5, r.SumLong);
                    Assert.Equal(1.5m, r.SumDecimal);
                },
                r =>
                {
                    Assert.Equal(3, r.SumLong);
                    Assert.Equal(2.5m, r.SumDecimal);
                });
        }

        // Protected so that it can be used by inheriting tests, and so that things like unused setters are not removed.
        protected class Context30233(DbContextOptions options) : DbContext(options)
        {
            protected override void OnModelCreating(ModelBuilder modelBuilder)
                => modelBuilder.Entity<Entity>(b =>
                {
                    b.Property(e => e.Id).ValueGeneratedNever();
                    b.Property(e => e.LongValue).HasConversion<LongConverter>();
                    b.Property(e => e.DecimalValue).HasConversion<DecimalConverter>().HasPrecision(18, 2);
                });

            public class Entity
            {
                public int Id { get; set; }
                public int Group { get; set; }
                public long? LongValue { get; set; }
                public decimal? DecimalValue { get; set; }
            }

            public class LongConverter() : ValueConverter<long?, long>(v => v ?? 0L, v => v == 0L ? null : v, convertsNulls: true);

            public class DecimalConverter() : ValueConverter<decimal?, decimal>(v => v ?? 0m, v => v == 0m ? null : v, convertsNulls: true);
        }

        #endregion

        #region 29240

        [Theory, MemberData(nameof(IsAsyncData))]
        public virtual async Task GroupBy_nullable_key_Select_First_ordered_by_date(bool async)
        {
            var contextFactory = await InitializeNonSharedTest<Context29240>(seed: async c =>
            {
                c.AddRange(
                    new Context29240.Category { GroupId = 1, CreationDateTime = new DateTime(2022, 1, 1) },
                    new Context29240.Category { GroupId = 1, CreationDateTime = new DateTime(2022, 1, 2) },
                    new Context29240.Category { CreationDateTime = new DateTime(2022, 1, 3) },
                    new Context29240.Category { CreationDateTime = new DateTime(2022, 1, 4) });
                await c.SaveChangesAsync();
            });
            using var context = contextFactory.CreateDbContext();

            var query = context.Categories
                .GroupBy(c => c.GroupId)
                .Select(g => g.OrderByDescending(c => c.CreationDateTime).First());

            var result = async ? await query.ToListAsync() : query.ToList();

            Assert.All(result, Assert.NotNull);
            Assert.Equal([new DateTime(2022, 1, 2), new DateTime(2022, 1, 4)], result.Select(c => c.CreationDateTime).Order());
        }

        [Theory, MemberData(nameof(IsAsyncData))]
        public virtual async Task GroupBy_nullable_key_Select_First_ordered_with_owned_types(bool async)
        {
            var contextFactory = await InitializeNonSharedTest<Context29240>(seed: async c =>
            {
                c.AddRange(
                    new Context29240.Product
                    {
                        GroupId = 1, Rank = 1, Details = new() { Description = "a" }, Tags = [new() { Name = "x" }]
                    },
                    new Context29240.Product
                    {
                        GroupId = 1, Rank = 2, Details = new() { Description = "b" }, Tags = [new() { Name = "y" }, new() { Name = "z" }]
                    },
                    new Context29240.Product { Rank = 3, Details = new() { Description = "c" }, Tags = [] },
                    new Context29240.Product { Rank = 4, Details = new() { Description = "d" }, Tags = [new() { Name = "w" }] });
                await c.SaveChangesAsync();
            });
            using var context = contextFactory.CreateDbContext();

            var query = context.Products
                .GroupBy(p => p.GroupId)
                .Select(g => g.OrderByDescending(p => p.Rank).First());

            var result = async ? await query.ToListAsync() : query.ToList();

            Assert.Collection(
                result.OrderBy(p => p.Rank),
                p =>
                {
                    Assert.Equal(2, p.Rank);
                    Assert.Equal("b", p.Details.Description);
                    Assert.Equal(["y", "z"], p.Tags.Select(t => t.Name));
                },
                p =>
                {
                    Assert.Equal(4, p.Rank);
                    Assert.Equal("d", p.Details.Description);
                    Assert.Equal(["w"], p.Tags.Select(t => t.Name));
                });
        }

        [Theory, MemberData(nameof(IsAsyncData))]
        public virtual async Task GroupBy_Select_First_ordered_with_owned_types_then_DefaultIfEmpty(bool async)
        {
            var contextFactory = await InitializeNonSharedTest<Context29240>(seed: async c =>
            {
                c.Add(new Context29240.Product { GroupId = 1, Rank = 1, Details = new() { Description = "a" }, Tags = [] });
                await c.SaveChangesAsync();
            });
            using var context = contextFactory.CreateDbContext();

            var query = context.Products
                .Where(p => p.Rank > 1)
                .GroupBy(p => p.GroupId)
                .Select(g => g.OrderByDescending(p => p.Rank).First())
                .DefaultIfEmpty();

            var result = async ? await query.ToListAsync() : query.ToList();

            Assert.Null(Assert.Single(result));
        }

        // Protected so that it can be used by inheriting tests, and so that things like unused setters are not removed.
        protected class Context29240(DbContextOptions options) : DbContext(options)
        {
            public DbSet<Category> Categories
                => Set<Category>();

            public DbSet<Product> Products
                => Set<Product>();

            protected override void OnModelCreating(ModelBuilder modelBuilder)
                => modelBuilder.Entity<Product>(b =>
                {
                    b.OwnsOne(p => p.Details);
                    b.ComplexCollection(p => p.Tags, t => t.ToJson());
                });

            public class Category
            {
                public int Id { get; set; }
                public int? GroupId { get; set; }
                public DateTime CreationDateTime { get; set; }
            }

            public class Product
            {
                public int Id { get; set; }
                public int? GroupId { get; set; }
                public int Rank { get; set; }
                public ProductDetails Details { get; set; } = null!;
                public List<Tag> Tags { get; set; } = null!;
            }

            public class ProductDetails
            {
                public string? Description { get; set; }
            }

            public class Tag
            {
                public string? Name { get; set; }
            }
        }

        #endregion

        #region 39733

        [Theory, MemberData(nameof(IsAsyncData))]
        public virtual async Task Project_json_complex_collection_inside_collection_with_identity_resolution(bool async)
        {
            var contextFactory = await InitializeNonSharedTest<Context39733>();
            using var context = contextFactory.CreateDbContext();

            context.Parents.Add(
                new Context39733.Parent
                {
                    Children =
                    [
                        new Context39733.Child
                        {
                            Content = new Context39733.Content
                            {
                                Label = "home",
                                Addresses = [new Context39733.Address { City = "Paris" }]
                            }
                        }
                    ]
                });
            await context.SaveChangesAsync();
            context.ChangeTracker.Clear();
            ClearLog();

            var query = context.Parents.AsNoTrackingWithIdentityResolution()
                .Select(
                    parent => parent.Children.Select(
                        child => new
                        {
                            Details = child.Content.Label == null ? null : new { child.Content.Label },
                            child.Content.Addresses
                        }));

            var result = async ? await query.SingleAsync() : query.Single();
            var child = result.Single();

            Assert.Equal("home", child.Details!.Label);
            Assert.Equal("Paris", Assert.Single(child.Addresses).City);
        }

        protected class Context39733(DbContextOptions options) : DbContext(options)
        {
            public DbSet<Parent> Parents => Set<Parent>();

            protected override void OnModelCreating(ModelBuilder modelBuilder)
                => modelBuilder.Entity<Child>().ComplexProperty(
                    c => c.Content, b =>
                    {
                        b.ToJson();
                        b.ComplexCollection(x => x.Addresses);
                    });

            public class Parent
            {
                public int Id { get; set; }
                public List<Child> Children { get; set; } = [];
            }

            public class Child
            {
                public int Id { get; set; }
                public Content Content { get; set; } = new();
            }

            public class Content
            {
                public string? Label { get; set; }
                public List<Address> Addresses { get; set; } = [];
            }

            public class Address
            {
                public string City { get; set; } = "";
            }
        }

        #endregion

        #region 39980

        // SELECT the columns (or all of them) FROM the table
        private static string SelectFrom(DbContext context, string table, params string[] columns)
        {
            var sqlGenerationHelper = context.GetService<ISqlGenerationHelper>();
            var columnList = columns.Length == 0 ? "*" : string.Join(", ", columns.Select(c => sqlGenerationHelper.DelimitIdentifier(c)));
            return $"SELECT {columnList} FROM {sqlGenerationHelper.DelimitIdentifier(table)}";
        }

        // SELECT a row of SQL literals, each with the name of its column
        private static string SelectValues(DbContext context, params (string Value, string Column)[] columns)
        {
            var sqlGenerationHelper = context.GetService<ISqlGenerationHelper>();
            return "SELECT " + string.Join(", ", columns.Select(c => $"{c.Value} AS {sqlGenerationHelper.DelimitIdentifier(c.Column)}"));
        }

        [Theory, MemberData(nameof(IsAsyncData))]
        public virtual async Task FromSql_reads_complex_type_columns_with_the_table_column_names(bool async)
        {
            var contextFactory = await InitializeNonSharedTest<Context39980>();
            using var context = contextFactory.CreateDbContext();

            context.Shipments.Add(
                new Context39980.Shipment
                {
                    CustomerDetails = new Context39980.Details { Code = "customer code", Name = "customer name" },
                    ConfiguredDetails = new Context39980.Details { Code = "configured code", Name = "configured name" },
                    SerializedCustomerDetails = new Context39980.Details { Code = "json code", Name = "json name" }
                });
            await context.SaveChangesAsync();
            context.ChangeTracker.Clear();
            ClearLog();

            var query = context.Shipments.FromSqlRaw(SelectFrom(context, "Shipments"));

            var shipment = async ? await query.SingleAsync() : query.Single();

            Assert.Equal("customer code", shipment.CustomerDetails.Code);
            Assert.Equal("customer name", shipment.CustomerDetails.Name);
            Assert.Equal("configured code", shipment.ConfiguredDetails.Code);
            Assert.Equal("configured name", shipment.ConfiguredDetails.Name);
            Assert.Equal("json code", shipment.SerializedCustomerDetails.Code);
            Assert.Equal("json name", shipment.SerializedCustomerDetails.Name);
        }

        protected class Context39980(DbContextOptions options) : DbContext(options)
        {
            public DbSet<Shipment> Shipments => Set<Shipment>();

            // With this max identifier length the column names of CustomerDetails.Code and CustomerDetails.Name are truncated to
            // "CustomerDetails_C~" and "CustomerDetails_N~", and the JSON column name of SerializedCustomerDetails to
            // "SerializedCustome~". The configured column names of ConfiguredDetails, longer than it, aren't truncated.
            protected override void OnModelCreating(ModelBuilder modelBuilder)
            {
                modelBuilder.Model.SetMaxIdentifierLength(18);
                modelBuilder.Entity<Shipment>(b =>
                {
                    b.ComplexProperty(s => s.CustomerDetails);
                    b.ComplexProperty(
                        s => s.ConfiguredDetails, cb =>
                        {
                            cb.Property(d => d.Code).HasColumnName("ConfiguredDetails_Code");
                            cb.Property(d => d.Name).HasColumnName("ConfiguredDetails_Name");
                        });
                    b.ComplexProperty(s => s.SerializedCustomerDetails, cb => cb.ToJson());
                });
            }

            public class Shipment
            {
                public int Id { get; set; }
                public Details CustomerDetails { get; set; } = null!;
                public Details ConfiguredDetails { get; set; } = null!;
                public Details SerializedCustomerDetails { get; set; } = null!;
            }

            public class Details
            {
                public string Code { get; set; } = null!;
                public string Name { get; set; } = null!;
            }
        }

        [Theory, MemberData(nameof(IsAsyncData))]
        public virtual async Task FromSql_reads_properties_with_table_specific_column_names(bool async)
        {
            var contextFactory = await InitializeNonSharedTest<Context39980Swapped>();
            using var context = contextFactory.CreateDbContext();

            context.Rows.Add(
                new Context39980Swapped.Row
                {
                    Note = "flat", Details = new Context39980Swapped.Details { Value = "complex", Other = "separate" }
                });
            await context.SaveChangesAsync();
            context.ChangeTracker.Clear();
            ClearLog();

            // The table column of Note is OtherNote and the table column of Details.Value is Note. The query isn't composed over, so
            // the columns are read by name from the SQL's result, in another order than the table's.
            var sql = SelectFrom(context, "Rows", "Note", "Details_Other", "OtherNote", "Id");
            var query = context.Rows.FromSqlRaw(sql).AsNoTracking();

            var rows = async ? await query.ToListAsync() : query.ToList();

            var row = Assert.Single(rows);
            Assert.Equal(("flat", "complex", "separate"), (row.Note, row.Details.Value, row.Details.Other));
        }

        protected class Context39980Swapped(DbContextOptions options) : DbContext(options)
        {
            public DbSet<Row> Rows => Set<Row>();

            protected override void OnModelCreating(ModelBuilder modelBuilder)
                => modelBuilder.Entity<Row>(b =>
                {
                    b.ToTable("Rows", t => t.Property(r => r.Note).HasColumnName("OtherNote"));
                    b.ComplexProperty(r => r.Details).Property(d => d.Value).Metadata
                        .SetColumnName("Note", StoreObjectIdentifier.Table("Rows"));
                });

            public class Row
            {
                public int Id { get; set; }
                public string Note { get; set; } = null!;
                public Details Details { get; set; } = null!;
            }

            public class Details
            {
                public string Value { get; set; } = null!;
                public string Other { get; set; } = null!;
            }
        }

        [Theory, MemberData(nameof(IsAsyncData))]
        public virtual async Task FromSql_reads_complex_type_columns_of_a_derived_type_with_nested_owned_types_in_its_table(bool async)
        {
            var contextFactory = await InitializeNonSharedTest<Context39980Hierarchy>(
                seed: async c =>
                {
                    c.Add(
                        new Context39980Hierarchy.DerivedRow
                        {
                            Details = new Context39980Hierarchy.Details { Code = "derived" },
                            Outer = new Context39980Hierarchy.Outer
                            {
                                Value = "outer", Inner = new Context39980Hierarchy.Inner { Value = "inner" }
                            }
                        });
                    await c.SaveChangesAsync();
                });
            using var context = contextFactory.CreateDbContext();
            ClearLog();

            // The hierarchy and the owned types (including an owned type of an owned type) share the table, so the column of
            // Details.Code of the derived type is read with its table name, DerivedCode
            var query = context.Set<Context39980Hierarchy.BaseRow>().FromSqlRaw(SelectFrom(context, "Rows"));

            var row = Assert.IsType<Context39980Hierarchy.DerivedRow>(async ? await query.SingleAsync() : query.Single());

            Assert.Equal(("derived", "outer", "inner"), (row.Details.Code, row.Outer.Value, row.Outer.Inner.Value));
        }

        protected class Context39980Hierarchy(DbContextOptions options) : DbContext(options)
        {
            protected override void OnModelCreating(ModelBuilder modelBuilder)
            {
                modelBuilder.Entity<BaseRow>().ToTable("Rows");
                modelBuilder.Entity<DerivedRow>(b =>
                {
                    b.ComplexProperty(r => r.Details).Property(d => d.Code).HasColumnName("DerivedCode");
                    b.OwnsOne(r => r.Outer, ob => ob.OwnsOne(o => o.Inner));
                });
            }

            public class BaseRow
            {
                public int Id { get; set; }
            }

            public class DerivedRow : BaseRow
            {
                public Details Details { get; set; } = null!;
                public Outer Outer { get; set; } = null!;
            }

            public class Details
            {
                public string Code { get; set; } = null!;
            }

            public class Outer
            {
                public string? Value { get; set; }
                public Inner Inner { get; set; } = null!;
            }

            public class Inner
            {
                public string? Value { get; set; }
            }
        }

        [Theory, MemberData(nameof(IsAsyncData))]
        public virtual async Task FromSql_reads_properties_whose_table_column_names_differ_only_by_case(bool async)
        {
            var contextFactory = await InitializeNonSharedTest<Context39980CaseOnly>();
            using var context = contextFactory.CreateDbContext();
            ClearLog();

            // The table columns of Code and Details.Code differ only by case, and FromSql reads the columns by name ignoring case, so
            // they're read with the default mapping's names, Code and Details_Code
            var sql = SelectValues(context, ("1", "Id"), ("'scalar'", "Code"), ("'complex'", "Details_Code"));
            var query = context.Rows.FromSqlRaw(sql);

            var rows = async ? await query.ToListAsync() : query.ToList();

            var row = Assert.Single(rows);
            Assert.Equal(("scalar", "complex"), (row.Code, row.Details.Code));
        }

        protected class Context39980CaseOnly(DbContextOptions options) : DbContext(options)
        {
            public DbSet<Row> Rows => Set<Row>();

            // The table isn't created, as its columns differ only by case
            protected override void OnModelCreating(ModelBuilder modelBuilder)
                => modelBuilder.Entity<Row>(b =>
                {
                    b.ToTable("CaseRows", t => t.ExcludeFromMigrations());
                    b.ComplexProperty(r => r.Details).Property(d => d.Code).Metadata
                        .SetColumnName("code", StoreObjectIdentifier.Table("CaseRows"));
                });

            public class Row
            {
                public int Id { get; set; }
                public string Code { get; set; } = null!;
                public Details Details { get; set; } = null!;
            }

            public class Details
            {
                public string Code { get; set; } = null!;
            }
        }

        [Theory, MemberData(nameof(IsAsyncData))]
        public virtual async Task FromSql_reads_complex_type_columns_of_an_entity_type_mapped_to_a_view(bool async)
        {
            var contextFactory = await InitializeNonSharedTest<Context39980View>();
            using var context = contextFactory.CreateDbContext();
            ClearLog();

            // The view column of Details.Code is ViewCode
            var query = context.Rows.FromSqlRaw(SelectValues(context, ("1", "Id"), ("'view'", "ViewCode")));

            var row = async ? await query.SingleAsync() : query.Single();

            Assert.Equal("view", row.Details.Code);
        }

        protected class Context39980View(DbContextOptions options) : DbContext(options)
        {
            public DbSet<Row> Rows => Set<Row>();

            protected override void OnModelCreating(ModelBuilder modelBuilder)
                => modelBuilder.Entity<Row>(b =>
                {
                    b.ToView("RowsView");
                    b.ComplexProperty(r => r.Details).Property(d => d.Code).HasColumnName("ViewCode");
                });

            public class Row
            {
                public int Id { get; set; }
                public Details Details { get; set; } = null!;
            }

            public class Details
            {
                public string Code { get; set; } = null!;
            }
        }

        [Theory, MemberData(nameof(IsAsyncData))]
        public virtual async Task FromSql_reads_table_columns_when_the_entity_also_maps_to_a_view(bool async)
        {
            var contextFactory = await InitializeNonSharedTest<TableAndViewContext>();
            using var context = contextFactory.CreateDbContext();

            await context.Database.ExecuteSqlRawAsync("CREATE VIEW EntriesView AS SELECT Id, Note AS ViewNote FROM Entries");
            context.Rows.Add(new TableAndViewContext.Row { Note = "table value" });
            await context.SaveChangesAsync();
            context.ChangeTracker.Clear();

            var viewRows = async ? await context.Rows.ToListAsync() : context.Rows.ToList();
            Assert.Equal("table value", Assert.Single(viewRows).Note);

            ClearLog();
            var query = context.Rows.FromSqlRaw("SELECT Id, Note FROM Entries").AsNoTracking();
            var tableRows = async ? await query.ToListAsync() : query.ToList();
            Assert.Equal("table value", Assert.Single(tableRows).Note);
        }

        protected class TableAndViewContext(DbContextOptions options) : DbContext(options)
        {
            public DbSet<Row> Rows => Set<Row>();

            protected override void OnModelCreating(ModelBuilder modelBuilder)
                => modelBuilder.Entity<Row>().ToTable("Entries")
                    .ToView("EntriesView", v => v.Property(r => r.Note).HasColumnName("ViewNote"));

            public class Row
            {
                public int Id { get; set; }
                public string Note { get; set; } = null!;
            }
        }

        [Theory, MemberData(nameof(IsAsyncData))]
        public virtual async Task FromSql_reads_an_entity_type_split_across_tables_with_the_default_mapping_column_names(bool async)
        {
            var contextFactory = await InitializeNonSharedTest<Context39980Fragment>();
            using var context = contextFactory.CreateDbContext();
            ClearLog();

            // The entity type isn't mapped to a single table, so the columns are read with the names of the default mapping
            var sql = SelectValues(context, ("1", "Id"), ("'detail'", "Details_Value"), ("'note'", "Note"), ("'main'", "MainValue"));
            var query = context.Rows.FromSqlRaw(sql);

            var row = async ? await query.SingleAsync() : query.Single();

            Assert.Equal("detail", row.Details.Value);
            Assert.Equal("note", row.Note);
        }

        protected class Context39980Fragment(DbContextOptions options) : DbContext(options)
        {
            public DbSet<Row> Rows => Set<Row>();

            protected override void OnModelCreating(ModelBuilder modelBuilder)
                => modelBuilder.Entity<Row>(b =>
                {
                    b.ToTable("Rows");
                    b.SplitToTable("Extra", t => t.Property(r => r.Note));
                    b.Property<string>("MainValue");
                    b.ComplexProperty(r => r.Details).Property(d => d.Value).HasColumnName("base_value").Metadata
                        .SetColumnName("Details_Value", StoreObjectIdentifier.Table("Extra"));
                });

            public class Row
            {
                public int Id { get; set; }
                public string Note { get; set; } = null!;
                public Details Details { get; set; } = null!;
            }

            public class Details
            {
                public string Value { get; set; } = null!;
            }
        }

        [Theory, MemberData(nameof(IsAsyncData))]
        public virtual async Task FromSql_reads_null_of_a_column_shared_with_a_required_property(bool async)
        {
            var contextFactory = await InitializeNonSharedTest<Context39980SharedColumn>();
            using var context = contextFactory.CreateDbContext();
            ClearLog();

            // Details.Value shares its table column with a required property of the owned type, and its column in the default mapping
            // with another required property, so neither column is nullable. The SQL can still return null for Details.Value.
            var rows = context.Rows.FromSqlRaw(SelectValues(context, ("1", "Id"), ("NULL", "Shared"), ("2", "Other")));

            var query = rows.Where(r => r.Details.Value == null).Select(r => r.Details.Value);

            Assert.Null(Assert.Single(async ? await query.ToListAsync() : query.ToList()));
        }

        protected class Context39980SharedColumn(DbContextOptions options) : DbContext(options)
        {
            public DbSet<Row> Rows => Set<Row>();

            protected override void OnModelCreating(ModelBuilder modelBuilder)
                => modelBuilder.Entity<Row>(b =>
                {
                    b.ToTable("Rows", t => t.Property(r => r.Other).HasColumnName("Other"));
                    b.Property(r => r.Other).HasColumnName("Shared");
                    b.ComplexProperty(r => r.Details).Property(d => d.Value).HasColumnName("Shared");
                    b.OwnsOne(r => r.Owned, ob => ob.Property(o => o.Shared).HasColumnName("Shared"));
                    b.Navigation(r => r.Owned).IsRequired();
                });

            public class Row
            {
                public int Id { get; set; }
                public int Other { get; set; }
                public Details Details { get; set; } = null!;
                public Owned Owned { get; set; } = null!;
            }

            public class Details
            {
                public int? Value { get; set; }
            }

            public class Owned
            {
                public int Shared { get; set; }
            }
        }

        #endregion

        #region JsonWithoutTable

        [Theory, MemberData(nameof(IsAsyncData))]
        public virtual async Task FromSql_reads_json_complex_property_of_entity_type_without_a_table(bool async)
        {
            var contextFactory = await InitializeNonSharedTest<ContextJsonWithoutTable>();
            using var context = contextFactory.CreateDbContext();
            ClearLog();

            // FromSqlRaw formats the SQL, so the braces of the JSON are escaped
            var sql = SelectValues(context, ("1", "Id"), ("'{{\"Value\":\"json\"}}'", "Payload")) + " UNION ALL SELECT 2, NULL";
            var query = context.Rows.FromSqlRaw(sql);

            // The JSON is read with the type mapping of its projection, for the entity type, for the complex property projected
            // directly, and for the complex property projected out of a subquery or a set operation
            AssertPayloads((async ? await query.ToListAsync() : query.ToList()).Select(r => (r.Id, r.Payload)));

            var projected = query.Select(r => new { r.Id, r.Payload });
            AssertPayloads((async ? await projected.ToListAsync() : projected.ToList()).Select(r => (r.Id, r.Payload)));

            var pushedDown = query.OrderBy(r => r.Id).Take(2).Where(r => r.Id > 0).Select(r => new { r.Id, r.Payload });
            AssertPayloads((async ? await pushedDown.ToListAsync() : pushedDown.ToList()).Select(r => (r.Id, r.Payload)));

            var concatenated = query.Where(r => r.Id == 1).Concat(query.Where(r => r.Id == 2)).Select(r => new { r.Id, r.Payload });
            AssertPayloads((async ? await concatenated.ToListAsync() : concatenated.ToList()).Select(r => (r.Id, r.Payload)));

            static void AssertPayloads(IEnumerable<(int Id, ContextJsonWithoutTable.Details? Payload)> rows)
                => Assert.Collection(
                    rows.OrderBy(r => r.Id),
                    r => Assert.Equal((1, "json"), (r.Id, r.Payload!.Value)),
                    r =>
                    {
                        Assert.Equal(2, r.Id);
                        Assert.Null(r.Payload);
                    });
        }

        protected class ContextJsonWithoutTable(DbContextOptions options) : DbContext(options)
        {
            public DbSet<Row> Rows => Set<Row>();

            protected override void OnModelCreating(ModelBuilder modelBuilder)
                => modelBuilder.Entity<Row>(b =>
                {
                    b.ToTable((string?)null);
                    b.ComplexProperty(r => r.Payload, cb => cb.ToJson("Payload"));
                });

            public class Row
            {
                public int Id { get; set; }
                public Details? Payload { get; set; }
            }

            public class Details
            {
                public string Value { get; set; } = null!;
            }
        }

        #endregion
    }
}

namespace NameSpace1
{
    public class TestQuery
    {
        public int? MyValue { get; set; }
    }
}

namespace NameSpace2
{
    public class TestQuery
    {
        public int MyValue { get; set; }
    }
}
