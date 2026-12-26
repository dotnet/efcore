// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Sqlite.Storage.Internal;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Storage.Json;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Microsoft.EntityFrameworkCore;

public class ContextValueConverterSqliteTest
{
    [Theory, InlineData(false), InlineData(true)]
    public async Task Uses_current_context_for_writes_reads_and_query_values(bool async)
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        // The contexts must share a model, so use a model cache which other tests can't fill.
        using var serviceProvider = new ServiceCollection().AddEntityFrameworkSqlite().BuildServiceProvider(validateScopes: true);
        var options = new DbContextOptionsBuilder<ContextConverterContext>()
            .UseSqlite(connection)
            .UseInternalServiceProvider(serviceProvider)
            .LogTo(_ => { }, LogLevel.Debug)
            .Options;
        using var first = new ContextConverterContext(options, "A");
        using var second = new ContextConverterContext(options, "B");
        first.Database.EnsureCreated();

        Assert.Same(first.Model, second.Model);
        var firstEntity = new ContextConvertedEntity { Id = 1, Value = "x" };
        var secondEntity = new ContextConvertedEntity { Id = 2, Value = "x" };
        first.Add(firstEntity);
        second.Add(secondEntity);
        if (async)
        {
            await first.SaveChangesAsync();
            await second.SaveChangesAsync();
        }
        else
        {
            first.SaveChanges();
            second.SaveChanges();
        }

        Assert.Equal("generated:A", firstEntity.GeneratedValue);
        Assert.Equal("generated:B", secondEntity.GeneratedValue);

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT \"Value\" FROM \"ContextConvertedEntity\" ORDER BY \"Id\"";
        using var reader = command.ExecuteReader();
        Assert.True(reader.Read());
        Assert.Equal("x:A", reader.GetString(0));
        Assert.True(reader.Read());
        Assert.Equal("x:B", reader.GetString(0));
        Assert.False(reader.Read());
        reader.Close();

        var value = "x";
        var firstQuery = first.Set<ContextConvertedEntity>().Where(e => e.Value == value).Select(e => e.Value);
        var secondQuery = second.Set<ContextConvertedEntity>().Where(e => e.Value == value).Select(e => e.Value);
        Assert.Equal("x:A:A", async ? await firstQuery.SingleAsync() : firstQuery.Single());
        Assert.Equal("x:B:B", async ? await secondQuery.SingleAsync() : secondQuery.Single());

        static IQueryable<string> ConstantQuery(ContextConverterContext context, int id)
            => context.Set<ContextConvertedEntity>()
                .Where(e => e.Id == id && e.ConstantValue == "x")
                .Select(e => e.Value);

        var firstConversions = first.ConstantConversions;
        var constantQuery = ConstantQuery(first, 1);
        Assert.Equal("x:A:A", async ? await constantQuery.SingleAsync() : constantQuery.Single());
        Assert.True(first.ConstantConversions > firstConversions);

        var secondConversions = second.ConstantConversions;
        var secondConstantQuery = ConstantQuery(second, 2);
        Assert.Equal("x:B:B", async ? await secondConstantQuery.SingleAsync() : secondConstantQuery.Single());
        Assert.Equal(secondConversions, second.ConstantConversions);
        Assert.Contains("= 'x:shared'", constantQuery.ToQueryString());
        Assert.Contains("= 'x:shared'", secondConstantQuery.ToQueryString());

        var ef_context_converter = "x";
        var collisionQuery = first.Set<ContextConvertedEntity>()
            .Where(e => e.Id == 1 && (e.ConstantValue == "x" || e.Value == ef_context_converter))
            .Select(e => e.Value);
        Assert.Equal("x:A:A", async ? await collisionQuery.SingleAsync() : collisionQuery.Single());

        var compiledQuery = EF.CompileQuery(
            (ContextConverterContext context, string queryValue) => context.Set<ContextConvertedEntity>()
                .Where(e => e.Value == queryValue).Select(e => e.Value));
        Assert.Equal("x:A:A", compiledQuery(first, "x").Single());
        Assert.Equal("x:B:B", compiledQuery(second, "x").Single());
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task Uses_current_context_for_json_collection_elements(bool async)
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ContextConverterContext>().UseSqlite(connection).Options;
        using var first = new ContextConverterContext(options, "A");
        using var second = new ContextConverterContext(options, "B");
        first.Database.EnsureCreated();

        first.Add(new ContextConvertedEntity { Id = 1, Values = ["x", "y"] });
        second.Add(new ContextConvertedEntity { Id = 2, Values = ["x"] });
        if (async)
        {
            await first.SaveChangesAsync();
            await second.SaveChangesAsync();
        }
        else
        {
            first.SaveChanges();
            second.SaveChanges();
        }

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT \"Values\" FROM \"ContextConvertedEntity\" ORDER BY \"Id\"";
        using var reader = command.ExecuteReader();
        Assert.True(reader.Read());
        Assert.Equal("[\"x:A\",\"y:A\"]", reader.GetString(0));
        Assert.True(reader.Read());
        Assert.Equal("[\"x:B\"]", reader.GetString(0));
        Assert.False(reader.Read());
        reader.Close();

        var firstQuery = first.Set<ContextConvertedEntity>().AsNoTracking().Where(e => e.Id == 1).Select(e => e.Values);
        var secondQuery = second.Set<ContextConvertedEntity>().AsNoTracking().Where(e => e.Id == 2).Select(e => e.Values);
        Assert.Equal(["x:A:A", "y:A:A"], async ? await firstQuery.SingleAsync() : firstQuery.Single());
        Assert.Equal(["x:B:B"], async ? await secondQuery.SingleAsync() : secondQuery.Single());
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task Forced_constants_are_converted_with_context(bool async)
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<ContextConverterContext>().UseSqlite(connection).Options;
        using var first = new ContextConverterContext(options, "A");
        using var second = new ContextConverterContext(options, "B");
        first.Database.EnsureCreated();
        first.Add(new ContextConvertedEntity { Id = 1, Value = "x" });
        second.Add(new ContextConvertedEntity { Id = 2, Value = "x" });
        first.SaveChanges();
        second.SaveChanges();

        foreach (var context in new[] { first, second, first })
        {
            var value = "x";
            var id = context.Marker == "A" ? 1 : 2;
            var query = context.Set<ContextConvertedEntity>()
                .Where(e => e.Id == id && e.ConstantValue == EF.Constant(value)).Select(e => e.Value);
            Assert.Equal($"x:{context.Marker}:{context.Marker}", async ? await query.SingleAsync() : query.Single());
            Assert.Contains("= 'x:shared'", query.ToQueryString());
            value = "missing";
            Assert.Empty(async ? await query.ToListAsync() : query.ToList());
            Assert.Contains("= 'missing:shared'", query.ToQueryString());

            var values = new[] { "x", "missing" };
            query = context.Set<ContextConvertedEntity>()
                .Where(e => e.Id == id && EF.Constant(values).Contains(e.ConstantValue)).Select(e => e.Value);
            Assert.Equal($"x:{context.Marker}:{context.Marker}", async ? await query.SingleAsync() : query.Single());
            Assert.Contains("'x:shared'", query.ToQueryString());
            values = ["missing"];
            Assert.Empty(async ? await query.ToListAsync() : query.ToList());
            Assert.Contains("'missing:shared'", query.ToQueryString());
            Assert.DoesNotContain("'x:shared'", query.ToQueryString());
        }
    }

    [Fact]
    public void Compiled_query_constantized_collections_change_with_parameters()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var commands = new List<string>();
        // The contexts must share a model, so use a model cache which other tests can't fill.
        using var serviceProvider = new ServiceCollection().AddEntityFrameworkSqlite().BuildServiceProvider(validateScopes: true);
        var options = new DbContextOptionsBuilder<ContextConverterContext>()
            .UseSqlite(connection, o => o.UseParameterizedCollectionMode(ParameterTranslationMode.Constant))
            .UseInternalServiceProvider(serviceProvider)
            .EnableSensitiveDataLogging()
            .LogTo(commands.Add, [RelationalEventId.CommandExecuted])
            .Options;
        using var first = new ContextConverterContext(options, "A");
        using var second = new ContextConverterContext(options, "B");
        first.Database.EnsureCreated();
        first.Add(new ContextConvertedEntity { Id = 1, Value = "x" });
        first.SaveChanges();

        var collectionQuery = EF.CompileQuery(
            (ContextConverterContext context, string[] values) => context.Set<ContextConvertedEntity>()
                .Where(e => values.Contains(e.ConstantValue)).Select(e => e.Value));
        Assert.Equal("x:A:A", collectionQuery(first, ["x", "missing"]).Single());
        Assert.Contains("'x:shared'", commands[^1]);
        Assert.Contains("'missing:shared'", commands[^1]);
        Assert.Empty(collectionQuery(second, ["missing"]));
        Assert.Contains("'missing:shared'", commands[^1]);
        Assert.DoesNotContain("'x:shared'", commands[^1]);
        Assert.Equal("x:A:B", collectionQuery(second, ["x"]).Single());
        Assert.Contains("'x:shared'", commands[^1]);
        Assert.DoesNotContain("'missing:shared'", commands[^1]);
    }

    [Fact]
    public void Compiled_raw_sql_constant_is_converted_with_context()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<ContextConverterContext>()
            .UseSqlite(connection)
            .ReplaceService<IRelationalTypeMappingSource, ContextSqliteTypeMappingSource>()
            .Options;
        using var first = new ContextConverterContext(options, "A");
        using var second = new ContextConverterContext(options, "B");
        first.Database.EnsureCreated();
        first.Add(new ContextConvertedEntity { Id = 1, Value = "x" });
        first.SaveChanges();

        var query = EF.CompileQuery(
            (ContextConverterContext context) => context.Set<ContextConvertedEntity>().FromSqlRaw(
                """SELECT * FROM "ContextConvertedEntity" WHERE "ConstantValue" = {0}""", new RawSqlValue("x"))
                .Select(e => e.Value));

        var firstConversions = first.ConstantConversions;
        Assert.Equal("x:A:A", query(first).Single());
        Assert.True(first.ConstantConversions > firstConversions);

        var secondConversions = second.ConstantConversions;
        Assert.Equal("x:A:B", query(second).Single());
        Assert.Equal(secondConversions, second.ConstantConversions);
    }

    [Fact]
    public void Non_composed_raw_sql_to_query_string_uses_current_context()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<ContextConverterContext>()
            .UseSqlite(connection)
            .ReplaceService<IRelationalTypeMappingSource, ContextSqliteTypeMappingSource>()
            .Options;
        using var first = new ContextConverterContext(options, "A");
        using var second = new ContextConverterContext(options, "B");
        first.Database.EnsureCreated();
        first.Add(new ContextConvertedEntity { Id = 1, Value = "x" });
        second.Add(new ContextConvertedEntity { Id = 2, Value = "x" });
        first.SaveChanges();
        second.SaveChanges();

        foreach (var (context, id) in new[] { (first, 1), (second, 2) })
        {
            var query = context.Set<ContextConvertedEntity>().FromSqlRaw(
                """SELECT * FROM "ContextConvertedEntity" WHERE "Value" = {0}""",
                new ContextRawSqlValue("x"));

            Assert.Contains($"'x:{context.Marker}'", query.ToQueryString());
            Assert.Equal(id, query.Single().Id);
        }
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task Raw_sql_parameter_is_converted_with_executing_context(bool async)
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ContextConverterContext>()
            .UseSqlite(connection)
            .ReplaceService<IRelationalTypeMappingSource, ContextSqliteTypeMappingSource>()
            .Options;
        using var first = new ContextConverterContext(options, "A");
        using var second = new ContextConverterContext(options, "B");
        first.Database.EnsureCreated();
        first.Add(new ContextConvertedEntity { Id = 1, Value = "x" });
        first.SaveChanges();

        var value = new RawSqlValue("x");
        foreach (var context in new[] { first, second })
        {
            var query = context.Set<ContextConvertedEntity>().FromSqlRaw(
                    """SELECT * FROM "ContextConvertedEntity" WHERE "ConstantValue" = {0}""", value)
                .Select(e => e.Value);

            Assert.Contains(".param set ", query.ToQueryString());
            var conversions = context.ConstantConversions;
            Assert.Equal($"x:A:{context.Marker}", async ? await query.SingleAsync() : query.Single());
            Assert.True(context.ConstantConversions > conversions);
        }
    }

    [Fact]
    public void Split_query_to_query_string_uses_current_context()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<ContextConverterContext>().UseSqlite(connection).Options;
        using var first = new ContextConverterContext(options, "A");
        using var second = new ContextConverterContext(options, "B");
        first.Database.EnsureCreated();
        first.Add(new ContextConvertedEntity
        {
            Id = 1,
            Value = "x",
            Children = [new ContextConvertedChild { Id = 1, Value = "A child" }]
        });
        second.Add(new ContextConvertedEntity
        {
            Id = 2,
            Value = "x",
            Children = [new ContextConvertedChild { Id = 2, Value = "B child" }]
        });
        first.SaveChanges();
        second.SaveChanges();

        var value = "x";
        foreach (var (context, id, childValue) in new[] { (first, 1, "A child"), (second, 2, "B child") })
        {
            var query = context.Set<ContextConvertedEntity>()
                .Where(e => e.Value == value)
                .Include(e => e.Children)
                .AsSplitQuery();

            Assert.Contains($"'x:{context.Marker}'", query.ToQueryString());
            var entity = query.Single();
            Assert.Equal(id, entity.Id);
            Assert.Equal(childValue, entity.Children.Single().Value);
        }
    }

    [Fact]
    public void Cached_converted_constant_does_not_keep_context_alive()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<ContextConverterContext>()
            .UseSqlite(connection)
            .ReplaceService<IRelationalTypeMappingSource, ContextSqliteTypeMappingSource>()
            .Options;
        using (var seed = new ContextConverterContext(options, "A"))
        {
            seed.Database.EnsureCreated();
            seed.Add(new ContextConvertedEntity { Id = 1, Value = "x" });
            seed.SaveChanges();
        }

        var query = EF.CompileQuery(
            (ContextConverterContext context) => context.Set<ContextConvertedEntity>()
                .Where(e => e.ConstantValue == "x")
                .Select(e => e.Value));
        var reference = ExecuteAndDispose(options, query);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.False(reference.IsAlive);
        using var second = new ContextConverterContext(options, "B");
        Assert.Equal("x:A:B", query(second).Single());
        GC.KeepAlive(query);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference ExecuteAndDispose(
        DbContextOptions<ContextConverterContext> options,
        Func<ContextConverterContext, IEnumerable<string>> query)
    {
        using var context = new ContextConverterContext(options, "A");
        Assert.Equal("x:A:A", query(context).Single());
        return new WeakReference(context);
    }

    [Fact]
    public void Pooled_context_uses_current_state_after_reuse()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using var services = new ServiceCollection()
            .AddDbContextPool<PooledContext>(options => options.UseSqlite(connection), poolSize: 1)
            .BuildServiceProvider();

        PooledContext first;
        using (var scope = services.CreateScope())
        {
            first = scope.ServiceProvider.GetRequiredService<PooledContext>();
            first.Marker = "A";
            first.Database.EnsureCreated();
            first.Add(new ContextConvertedEntity { Id = 1, Value = "x" });
            first.SaveChanges();
        }

        using (var scope = services.CreateScope())
        {
            var second = scope.ServiceProvider.GetRequiredService<PooledContext>();
            Assert.Same(first, second);
            second.Marker = "B";
            second.Add(new ContextConvertedEntity { Id = 2, Value = "x" });
            second.SaveChanges();

            var value = "x";
            var query = second.Set<ContextConvertedEntity>().Where(e => e.Value == value).Select(e => e.Value);
            Assert.Equal("x:B:B", query.Single());
            Assert.Equal("x:A:B", second.Set<ContextConvertedEntity>().Where(e => e.Id == 1).Select(e => e.Value).Single());
        }
    }

    [Fact]
    public void Converted_keys_and_original_concurrency_values_use_context()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<ConcurrencyContext>().UseSqlite(connection).Options;
        using var first = new ConcurrencyContext(options);
        using var second = new ConcurrencyContext(options);
        first.Database.EnsureCreated();
        first.Add(new ConcurrencyEntity { Id = "key", Value = "old" });
        first.SaveChanges();

        var stale = second.Set<ConcurrencyEntity>().Single(e => e.Id == "key");
        var current = first.Set<ConcurrencyEntity>().Local.Single();
        current.Value = "new";
        first.SaveChanges();
        stale.Value = "stale";
        Assert.Throws<DbUpdateConcurrencyException>(() => second.SaveChanges());

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT \"Id\", \"Value\" FROM \"ConcurrencyEntity\"";
        using var reader = command.ExecuteReader();
        Assert.True(reader.Read());
        Assert.Equal("key:A", reader.GetString(0));
        Assert.Equal("new:A", reader.GetString(1));
        Assert.False(reader.Read());
    }

    [Fact]
    public void Merge_returning_uses_current_context()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<ContextConverterContext>().UseSqlite(connection).Options;
        using var context = new ContextConverterContext(options, "A");
        context.Database.EnsureCreated();

#pragma warning disable EF9107
        var result = context.Set<ContextConvertedEntity>().ExecuteMergeReturning(
            new[] { new ContextConvertedEntity { Id = 1, Value = "x" } }, _ => { }, e => e.Value).Single();
#pragma warning restore EF9107

        Assert.Equal("x:A:A", result);
    }

    [Theory, InlineData(false, false), InlineData(false, true), InlineData(true, false), InlineData(true, true)]
    public void Execute_update_json_values_use_current_context(bool constant, bool structural)
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<JsonContext>().UseSqlite(connection).Options;
        using var first = new JsonContext(options, "A");
        using var second = new JsonContext(options, "B");
        first.Database.EnsureCreated();
        first.Add(new JsonEntity { Id = 1, Document = new JsonDocument { Value = "initial" } });
        first.SaveChanges();

        foreach (var context in new[] { first, second, first })
        {
            var value = constant ? "constant" : "updated";
            var document = new JsonDocument { Value = value };
            if (structural)
            {
                if (constant)
                {
                    context.Set<JsonEntity>().ExecuteUpdate(s => s.SetProperty(e => e.Document, e => new JsonDocument { Value = "constant" }));
                }
                else
                {
                    context.Set<JsonEntity>().ExecuteUpdate(s => s.SetProperty(e => e.Document, document));
                }
            }
            else if (constant)
            {
                context.Set<JsonEntity>().ExecuteUpdate(s => s.SetProperty(e => e.Document.Value, e => "constant"));
            }
            else
            {
                context.Set<JsonEntity>().ExecuteUpdate(s => s.SetProperty(e => e.Document.Value, value));
            }

            var expected = constant || context.Marker == "A"
                ? "00000000-0000-0000-0000-00000000000a"
                : "00000000-0000-0000-0000-00000000000b";
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT \"Document\" FROM \"JsonEntity\"";
            Assert.Contains(expected, (string)command.ExecuteScalar()!, StringComparison.OrdinalIgnoreCase);

            Assert.True(context.Set<JsonEntity>().Any(e => e.Document == document));
            var query = context.Set<JsonEntity>().Where(e => e.Document == new JsonDocument { Value = "constant" });
            Assert.Equal(constant || context.Marker == "A", query.Any());
            Assert.Contains("00000000-0000-0000-0000-00000000000a", query.ToQueryString(), StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(".param", query.ToQueryString());
        }
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Json_predicates_use_the_current_context_without_a_value_converter(bool constant)
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<JsonWriterContext>().UseSqlite(connection).Options;
        using var first = new JsonWriterContext(options, uppercase: true);
        using var second = new JsonWriterContext(options, uppercase: constant);
        first.Database.EnsureCreated();
        var value = Guid.Parse("00000000-0000-0000-0000-00000000000a");
        first.Add(new JsonWriterEntity { Id = 1, Document = new() { Value = value } });
        first.SaveChanges();
        if (!constant)
        {
            second.Add(new JsonWriterEntity { Id = 2, Document = new() { Value = value } });
            second.SaveChanges();
        }

        foreach (var context in new[] { first, second, first })
        {
            var entities = context.Set<JsonWriterEntity>();
            var query = constant
                ? entities.Where(e => e.Document.Value == EF.Constant(value))
                : entities.Where(e => e.Document.Value == value);

            Assert.Equal(context.Uppercase ? 1 : 2, query.Select(e => e.Id).Single());
        }
    }

    [Fact]
    public void Partial_json_update_uses_current_context()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<JsonContext>().UseSqlite(connection).Options;
        using var first = new JsonContext(options, "A");
        using var second = new JsonContext(options, "B");
        first.Database.EnsureCreated();
        first.Add(new JsonEntity { Id = 1, Document = new JsonDocument { Value = "initial" } });
        first.SaveChanges();

        var entity = second.Set<JsonEntity>().Single();
        Assert.Equal("B", entity.Document.Value);
        entity.Document.Value = "updated";
        second.SaveChanges();

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT \"Document\" FROM \"JsonEntity\"";
        Assert.Contains("00000000-0000-0000-0000-00000000000b", (string)command.ExecuteScalar()!, StringComparison.OrdinalIgnoreCase);
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task Json_null_converters_use_current_context(bool async)
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<NullableJsonContext>().UseSqlite(connection).Options;
        using var first = new NullableJsonContext(options, "A");
        using var second = new NullableJsonContext(options, "B");
        first.Database.EnsureCreated();
        first.Database.ExecuteSqlRaw(
            """INSERT INTO "NullableJsonEntity" ("Id", "Document") VALUES (1, {0})""",
            """{"Typed":null,"Untyped":null}""");

        foreach (var context in new[] { first, second, first })
        {
            var query = context.Set<NullableJsonEntity>().AsNoTracking();
            var entity = async ? await query.SingleAsync() : query.Single();
            Assert.Equal(context.Marker, entity.Document.Typed);
            Assert.Equal(context.Marker, entity.Document.Untyped);
        }
    }

    private static string AppendContext(string value, DbContext? context)
        => value + ":" + ((context as ContextConverterContext)?.Marker ?? "null");

    private static string EncodeConstant(string value, DbContext? context)
    {
        ((ContextConverterContext)context!).ConstantConversions++;
        return value + ":shared";
    }

    private static string Encode(string value, DbContext? context)
        => value + ":" + ((context as ConcurrencyContext)?.Marker ?? "null");

    private static string Decode(string value, DbContext? context)
    {
        var suffix = ":" + ((context as ConcurrencyContext)?.Marker ?? "null");
        return value.EndsWith(suffix, StringComparison.Ordinal)
            ? value[..^suffix.Length]
            : throw new InvalidOperationException("The value has a different context marker.");
    }

    private sealed class ContextConverterContext(DbContextOptions<ContextConverterContext> options, string marker)
        : DbContext(options)
    {
        public string Marker { get; } = marker;
        public int ConstantConversions { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<ContextConvertedEntity>().Property(e => e.Value)
                .HasConversion<string>((v, c) => AppendContext(v, c), (v, c) => AppendContext(v, c));
            modelBuilder.Entity<ContextConvertedEntity>().Property(e => e.GeneratedValue)
                .HasConversion<string>((v, c) => AppendContext(v, c), (v, c) => AppendContext(v, c))
                .HasComputedColumnSql("'generated'");
            modelBuilder.Entity<ContextConvertedEntity>().Property(e => e.ConstantValue)
                .HasConversion<string>((v, c) => EncodeConstant(v, c), (v, c) => v);

            modelBuilder.Entity<ContextConvertedEntity>().PrimitiveCollection(e => e.Values).ElementType()
                .HasConversion(new ValueConverter<string, string>(
                    (v, c) => AppendContext(v, c), (v, c) => AppendContext(v, c)));

            modelBuilder.Entity<ContextConvertedEntity>()
                .HasMany(e => e.Children)
                .WithOne()
                .HasForeignKey(e => e.ContextConvertedEntityId);
        }
    }

    private sealed record RawSqlValue(string Value);
    private sealed record ContextRawSqlValue(string Value);

    private sealed class ContextSqliteTypeMappingSource(
        TypeMappingSourceDependencies dependencies,
        RelationalTypeMappingSourceDependencies relationalDependencies)
        : SqliteTypeMappingSource(dependencies, relationalDependencies)
    {
        protected override RelationalTypeMapping? FindMapping(in RelationalTypeMappingInfo mappingInfo)
            => mappingInfo.ClrType == typeof(RawSqlValue)
                ? SqliteStringTypeMapping.Default.Clone(
                    converter: new ValueConverter<RawSqlValue, string>(
                        (value, context) => EncodeConstant(value.Value, context),
                        (value, context) => new RawSqlValue(value)))
                : mappingInfo.ClrType == typeof(ContextRawSqlValue)
                    ? SqliteStringTypeMapping.Default.Clone(
                        converter: new ValueConverter<ContextRawSqlValue, string>(
                            (value, context) => AppendContext(value.Value, context),
                            (value, context) => new ContextRawSqlValue(value)))
                    : base.FindMapping(mappingInfo);
    }

    private sealed class PooledContext(DbContextOptions<PooledContext> options) : DbContext(options)
    {
        public string Marker { get; set; } = "";

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<ContextConvertedEntity>().Property(e => e.Value)
                .HasConversion<string>(
                    (value, context) => value + ":" + (context == null ? "null" : ((PooledContext)context).Marker),
                    (value, context) => value + ":" + (context == null ? "null" : ((PooledContext)context).Marker));
    }

    private sealed class ConcurrencyContext(DbContextOptions<ConcurrencyContext> options) : DbContext(options)
    {
        public string Marker => "A";

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<ConcurrencyEntity>().Property(e => e.Id)
                .HasConversion<string>((value, context) => Encode(value, context), (value, context) => Decode(value, context));
            modelBuilder.Entity<ConcurrencyEntity>().Property(e => e.Value)
                .HasConversion<string>((value, context) => Encode(value, context), (value, context) => Decode(value, context))
                .IsConcurrencyToken();
        }
    }

    private sealed class JsonContext(DbContextOptions<JsonContext> options, string marker) : DbContext(options)
    {
        public string Marker { get; } = marker;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<JsonEntity>().ComplexProperty(
                e => e.Document,
                b =>
                {
                    b.ToJson();
                    b.Property(e => e.Value).HasConversion(new ValueConverter<string, Guid>(
                        (value, context) => Guid.Parse(
                            context == null
                                ? "00000000-0000-0000-0000-00000000000c"
                                : value == "constant" || ((JsonContext)context).Marker == "A"
                                    ? "00000000-0000-0000-0000-00000000000a"
                                    : "00000000-0000-0000-0000-00000000000b"),
                        (value, context) => context == null ? "null" : ((JsonContext)context).Marker));
                });
    }

    private sealed class JsonWriterContext(DbContextOptions<JsonWriterContext> options, bool uppercase) : DbContext(options)
    {
        public bool Uppercase { get; } = uppercase;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<JsonWriterEntity>().ComplexProperty(e => e.Document).ToJson()
                .Property(e => e.Value).HasJsonValueReaderWriter<ContextGuidReaderWriter>();
    }

    public sealed class ContextGuidReaderWriter : JsonValueReaderWriter<Guid>
    {
        public override Guid FromJsonTyped(ref Utf8JsonReaderManager manager, DbContext? context = null, object? existingObject = null)
            => manager.CurrentReader.GetGuid();

        public override void ToJsonTyped(Utf8JsonWriter writer, Guid value, DbContext? context = null)
            => writer.WriteStringValue(context is JsonWriterContext { Uppercase: true } ? value.ToString().ToUpperInvariant() : value.ToString());

        public override Expression ConstructorExpression
            => Expression.New(typeof(ContextGuidReaderWriter));
    }

    private sealed class JsonWriterEntity
    {
        public int Id { get; set; }
        public JsonWriterDocument Document { get; set; } = null!;
    }

    private sealed class JsonWriterDocument
    {
        public Guid Value { get; set; }
    }

    private sealed class NullableJsonContext(DbContextOptions<NullableJsonContext> options, string marker) : DbContext(options)
    {
        public string Marker { get; } = marker;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<NullableJsonEntity>().ComplexProperty(
                e => e.Document,
                b =>
                {
                    b.ToJson();
                    b.Property(e => e.Typed).HasConversion(new ValueConverter<string?, string?>(
                        (value, context) => value,
                        (value, context) => value ?? (context == null ? "null" : ((NullableJsonContext)context).Marker),
                        convertsNulls: true));
                    b.Property(e => e.Untyped).HasConversion(new NonGenericNullConverter());
                });
    }

    private sealed class NonGenericNullConverter()
        : ValueConverter(
            (Expression<Func<string?, DbContext?, string?>>)((value, context) => value),
            (Expression<Func<string?, DbContext?, string?>>)(
                (value, context) => value ?? (context == null ? "null" : ((NullableJsonContext)context).Marker)),
            convertsNulls: true)
    {
        public override Func<object?, DbContext?, object?> ConvertToProvider
            => (value, _) => value;

        public override Func<object?, DbContext?, object?> ConvertFromProvider
            => (value, context) => value ?? (context == null ? "null" : ((NullableJsonContext)context).Marker);

        public override Type ModelClrType
            => typeof(string);

        public override Type ProviderClrType
            => typeof(string);

        public override Expression ConstructorExpression
            => Expression.New(typeof(NonGenericNullConverter));
    }

    private sealed class NullableJsonEntity
    {
        public int Id { get; set; }
        public NullableJsonDocument Document { get; set; } = null!;
    }

    private sealed class NullableJsonDocument
    {
        public string? Typed { get; set; }
        public string? Untyped { get; set; }
    }

    private sealed class JsonEntity
    {
        public int Id { get; set; }
        public JsonDocument Document { get; set; } = null!;
    }

    private sealed class JsonDocument
    {
        public string Value { get; set; } = "";
    }

    private sealed class ConcurrencyEntity
    {
        public string Id { get; set; } = "";
        public string Value { get; set; } = "";
    }

    private sealed class ContextConvertedEntity
    {
        public int Id { get; set; }
        public string Value { get; set; } = "";
        public string GeneratedValue { get; set; } = "";
        public string ConstantValue { get; set; } = "x";
        public List<string> Values { get; set; } = [];
        public List<ContextConvertedChild> Children { get; set; } = [];
    }

    private sealed class ContextConvertedChild
    {
        public int Id { get; set; }
        public int ContextConvertedEntityId { get; set; }
        public string Value { get; set; } = "";
    }
}
