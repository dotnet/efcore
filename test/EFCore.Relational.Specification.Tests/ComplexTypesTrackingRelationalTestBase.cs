// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore;

public abstract class ComplexTypesTrackingRelationalTestBase<TFixture> : ComplexTypesTrackingTestBase<TFixture>
    where TFixture : ComplexTypesTrackingRelationalTestBase<TFixture>.RelationalFixtureBase
{
    protected ComplexTypesTrackingRelationalTestBase(TFixture fixture, ITestOutputHelper testOutputHelper)
        : base(fixture)
    {
        fixture.TestSqlLoggerFactory.Clear();
        fixture.TestSqlLoggerFactory.SetTestOutputHelper(testOutputHelper);
    }

    protected override void UseTransaction(DatabaseFacade facade, IDbContextTransaction transaction)
        => facade.UseTransaction(transaction.GetDbTransaction());

    [ConditionalFact]
    public virtual async Task Reload_recreates_null_json_complex_property_with_required_nested_complex_properties()
    {
        await ExecuteWithStrategyInTransactionAsync(async context =>
        {
            var entity = new EntityWithJsonComplexProperty
            {
                Id = Guid.NewGuid(),
                Payload = new JsonComplexPayload
                {
                    Count = 1,
                    Name = "Payload",
                    Nested = new JsonNestedComplex
                    {
                        Count = 2,
                        Name = "Nested",
                        Deep = new JsonDeepComplex { Count = 3, Name = "Deep" }
                    }
                }
            };

            var entityWithOptionalNested = new EntityWithJsonComplexProperty
            {
                Id = Guid.NewGuid(),
                Payload = new JsonComplexPayload
                {
                    Count = 4,
                    Name = "Payload with optional nested",
                    Nested = new JsonNestedComplex
                    {
                        Count = 5,
                        Name = "Nested",
                        Deep = new JsonDeepComplex { Count = 6, Name = "Deep" }
                    },
                    OptionalNested = new JsonNestedComplex
                    {
                        Count = 7,
                        Name = "Optional nested",
                        Deep = new JsonDeepComplex { Count = 8, Name = "Optional deep" }
                    }
                }
            };

            context.AddRange(entity, entityWithOptionalNested);
            await context.SaveChangesAsync();

            entity.Payload = null;
            entityWithOptionalNested.Payload = null;

            await context.Entry(entity).ReloadAsync();
            await context.Entry(entityWithOptionalNested).ReloadAsync();

            Assert.NotNull(entity.Payload);
            Assert.Equal(1, entity.Payload.Count);
            Assert.Equal("Payload", entity.Payload.Name);
            Assert.NotNull(entity.Payload.Nested);
            Assert.Equal(2, entity.Payload.Nested.Count);
            Assert.Equal("Nested", entity.Payload.Nested.Name);
            Assert.NotNull(entity.Payload.Nested.Deep);
            Assert.Equal(3, entity.Payload.Nested.Deep.Count);
            Assert.Equal("Deep", entity.Payload.Nested.Deep.Name);
            Assert.Null(entity.Payload.OptionalNested);

            Assert.NotNull(entityWithOptionalNested.Payload);
            Assert.Equal(4, entityWithOptionalNested.Payload.Count);
            Assert.NotNull(entityWithOptionalNested.Payload.Nested.Deep);
            Assert.Equal(6, entityWithOptionalNested.Payload.Nested.Deep.Count);
            Assert.NotNull(entityWithOptionalNested.Payload.OptionalNested);
            Assert.Equal(7, entityWithOptionalNested.Payload.OptionalNested.Count);
            Assert.NotNull(entityWithOptionalNested.Payload.OptionalNested.Deep);
            Assert.Equal(8, entityWithOptionalNested.Payload.OptionalNested.Deep.Count);
            Assert.Equal("Optional deep", entityWithOptionalNested.Payload.OptionalNested.Deep.Name);
        });
    }

    public class EntityWithJsonComplexProperty
    {
        public virtual Guid Id { get; set; }

        public virtual JsonComplexPayload? Payload { get; set; }
    }

    public class JsonComplexPayload
    {
        public virtual int Count { get; set; }

        public virtual string? Name { get; set; }

        public virtual JsonNestedComplex Nested { get; set; } = null!;

        public virtual JsonNestedComplex? OptionalNested { get; set; }
    }

    public class JsonNestedComplex
    {
        public virtual int Count { get; set; }

        public virtual string? Name { get; set; }

        public virtual JsonDeepComplex Deep { get; set; } = null!;
    }

    public class JsonDeepComplex
    {
        public virtual int Count { get; set; }

        public virtual string? Name { get; set; }
    }

    public abstract class RelationalFixtureBase : FixtureBase
    {
        public TestSqlLoggerFactory TestSqlLoggerFactory
            => (TestSqlLoggerFactory)ListLoggerFactory;

        protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
        {
            base.OnModelCreating(modelBuilder, context);

            modelBuilder.Entity<PubWithCollections>(b => b.ComplexCollection(
                e => e.Activities, b => b.ToJson()));

            modelBuilder.Entity<PubWithRecordCollections>(b => b.ComplexCollection(
                e => e.Activities, b => b.ToJson()));

            modelBuilder.Entity<PubWithArrayCollections>(b => b.ComplexCollection(
                e => e.Activities, b => b.ToJson()));

            // TODO: Issue #31411
            //modelBuilder.Entity<PubWithStructArrayCollections>(
            //    b =>
            //    {
            //        b.ComplexCollection(
            //            e => e.Activities, b => b.ToJson());
            //    });

            //modelBuilder.Entity<PubWithReadonlyStructArrayCollections>(
            //    b =>
            //    {
            //        b.ComplexCollection(
            //            e => e.Activities, b => b.ToJson());
            //    });

            modelBuilder.Entity<PubWithRecordArrayCollections>(b => b.ComplexCollection(
                e => e.Activities, b => b.ToJson()));

            modelBuilder.Entity<PubWithPropertyBagCollections>(b => b.ComplexCollection(
                e => e.Activities, b => b.ToJson()));

            modelBuilder.Entity<EntityWithJsonComplexProperty>(b => b.ComplexProperty(
                e => e.Payload, p =>
                {
                    p.ToJson();
                    p.ComplexProperty(e => e.Nested, n => n.ComplexProperty(e => e.Deep));
                    p.ComplexProperty(e => e.OptionalNested);
                }));

            if (!UseProxies)
            {
                modelBuilder.Entity<FieldPubWithCollections>(b => b.ComplexCollection(
                    e => e.Activities, b => b.ToJson()));

                modelBuilder.Entity<FieldPubWithRecordCollections>(b => b.ComplexCollection(
                    e => e.Activities, b => b.ToJson()));
            }
        }
    }
}
