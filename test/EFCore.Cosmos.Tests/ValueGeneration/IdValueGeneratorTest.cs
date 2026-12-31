// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Net.Http;
using Microsoft.EntityFrameworkCore.Cosmos.Extensions.Internal;
using Microsoft.EntityFrameworkCore.Cosmos.Internal;

namespace Microsoft.EntityFrameworkCore.Cosmos.ValueGeneration;

public class IdValueGeneratorTest
{
    [Fact]
    public void Generated_ids_do_not_clash()
    {
        var modelBuilder = CosmosTestHelpers.Instance.CreateConventionBuilder();

        modelBuilder.HasDiscriminatorInJsonIds();

        modelBuilder.Entity<Blog>().HasKey(p => new { p.OtherId, p.Id });
        modelBuilder.Entity<Post>().HasKey(p => new { p.OtherId, p.Id });

        modelBuilder.Entity<IntClassEntity>().Property(e => e.Id).HasConversion(IntClass.Converter);
        modelBuilder.Entity<IntStructEntity>().Property(e => e.Id).HasConversion(IntStruct.Converter);
        modelBuilder.Entity<BytesStructEntity>().Property(e => e.Id).HasConversion(BytesStruct.Converter);

        var model = modelBuilder.FinalizeModel();

        var ids = new List<string>
        {
            Create(new Blog { Id = 1, OtherId = 1 }),
            Create(new Post { Id = "1", OtherId = "1" }),
            Create(new Post { Id = "1", OtherId = "1|" }),
            Create(new Post { Id = "|1", OtherId = "1" }),
            Create(new IntClassEntity { Id = new IntClass(1) }),
            Create(new IntClassEntity { Id = new IntClass(2) }),
            Create(new IntStructEntity { Id = new IntStruct(1) }),
            Create(new IntStructEntity { Id = new IntStruct(2) }),
            Create(new BytesStructEntity { Id = new BytesStruct([]) }),
            Create(new BytesStructEntity { Id = new BytesStruct([1]) }),
            Create(new BytesStructEntity { Id = new BytesStruct([2, 2]) }),
        };

        Assert.Equal(ids.Count, new HashSet<string>(ids.Concat(ids)).Count);

        string Create<TEntity>(TEntity entity)
            where TEntity : class, new()
            => (string)CosmosTestHelpers.Instance.CreateInternalEntry(model, EntityState.Added, entity)
                [model.FindEntityType(typeof(TEntity))!.FindProperty(CosmosJsonIdConvention.DefaultIdPropertyName)!]!;
    }

    [Theory]
    [InlineData("/", "^2F")]
    [InlineData("\\", "^5C")]
    [InlineData("?", "^3F")]
    [InlineData("#", "^23")]
    public void Composite_id_preserves_legacy_escaping_when_enabled(string character, string escape)
    {
        var modelBuilder = CosmosTestHelpers.Instance.CreateConventionBuilder();
        modelBuilder.Entity<Post>().HasKey(p => new { p.OtherId, p.Id });
        var model = modelBuilder.FinalizeModel();

        var idProperty = model.FindEntityType(typeof(Post))!.FindProperty(CosmosJsonIdConvention.DefaultIdPropertyName)!;
        var id = (string)CosmosTestHelpers.Instance.CreateInternalEntry(
            model, EntityState.Added, new Post { Id = character, OtherId = "1" })[idProperty]!;

        var escapeEnabled = AppContext.TryGetSwitch("Microsoft.EntityFrameworkCore.EscapeIllegalCosmosIdCharacters", out var enabled)
            && enabled;
        if (escapeEnabled)
        {
            Assert.Equal($"1|{escape}", idProperty.SerializeJsonId(id));
        }
        else
        {
            Assert.Equal($"1|{character}", id);
            Assert.Equal(
                CosmosStrings.InvalidResourceIdCharacter,
                Assert.Throws<InvalidOperationException>(() => idProperty.SerializeJsonId(id)).Message);
        }
    }

    [Fact]
    public void Caret_is_allowed_in_single_value_id()
    {
        var modelBuilder = CosmosTestHelpers.Instance.CreateConventionBuilder();
        modelBuilder.Entity<Post>().HasShadowId();
        var model = modelBuilder.FinalizeModel();

        var post = new Post { Id = "example^key", OtherId = "1" };
        var entry = CosmosTestHelpers.Instance.CreateInternalEntry(model, EntityState.Added, post);
        Assert.Equal(post.Id, entry[model.FindEntityType(typeof(Post))!.FindProperty(CosmosJsonIdConvention.DefaultIdPropertyName)!]);
    }

    [Theory]
    [InlineData("^", true)]
    [InlineData("?", false)]
    [InlineData("#", false)]
    [InlineData("/", false)]
    [InlineData("\\", false)]
    public async Task Invalid_id_character_is_rejected_before_io(string character, bool composite)
    {
        var modelBuilder = CosmosTestHelpers.Instance.CreateConventionBuilder();
        if (composite)
        {
            modelBuilder.Entity<Post>().HasKey(p => new { p.Id, p.OtherId });
        }
        else
        {
            modelBuilder.Entity<Post>().Property(p => p.Id).ToJsonProperty("id");
        }

        using var context = CreateContext(modelBuilder.FinalizeModel());
        var id = $"example{character}key";
        var expected = composite ? CosmosStrings.InvalidCompositeIdCharacter : CosmosStrings.InvalidResourceIdCharacter;
        var posts = context.Set<Post>();

        Assert.Equal(
            expected,
            (await Assert.ThrowsAsync<InvalidOperationException>(async ()
                => await posts.FindAsync(composite ? [id, "1"] : [id]))).Message);
        var query = composite ? posts.Where(p => p.Id == id && p.OtherId == "1") : posts.Where(p => p.Id == id);
        Assert.Equal(expected, (await Assert.ThrowsAsync<InvalidOperationException>(() => query.ToListAsync())).Message);

        var post = new Post { Id = id, OtherId = "1" };
        if (composite)
        {
            Assert.Equal(expected, Assert.Throws<InvalidOperationException>(() => posts.Add(post)).Message);
        }
        else
        {
            posts.Add(post);
            Assert.Equal(expected, (await Assert.ThrowsAsync<InvalidOperationException>(() => context.SaveChangesAsync())).Message);
        }
    }

    [Fact]
    public void Percent_encoded_key_has_same_serialized_id_for_writes_and_point_reads()
    {
        var modelBuilder = CosmosTestHelpers.Instance.CreateConventionBuilder();
        modelBuilder.Entity<Post>().HasKey(p => new { p.OtherId, p.Id });
        modelBuilder.Entity<Post>().Property(p => p.Id)
            .HasConversion(v => Uri.EscapeDataString(v), v => Uri.UnescapeDataString(v));
        var model = modelBuilder.FinalizeModel();

        const string key = "example^?#/\\%";
        const string expected = "scope|example%5E%3F%23%2F%5C%25";
        using var context = CreateContext(model);
        var posts = context.Set<Post>();
        var entry = posts.Add(new Post { OtherId = "scope", Id = key });
        var id = entry.Property<string>(CosmosJsonIdConvention.DefaultIdPropertyName);
        Assert.Equal(expected, id.Metadata.SerializeJsonId(id.CurrentValue, context));
        Assert.Equal(
            CosmosStrings.NoReadItemQueryString(expected, "None"),
            posts.Where(p => p.OtherId == "scope" && p.Id == key).ToQueryString());
    }

    private static DbContext CreateContext(IModel model)
        => new(
            new DbContextOptionsBuilder()
                .UseCosmos(
                    CosmosTestEnvironment.DefaultConnection, CosmosTestEnvironment.AuthToken, "test",
                    o => o.HttpClientFactory(() => new HttpClient(new RejectRequestsHandler())))
                .ConfigureWarnings(w => w.Ignore(CosmosEventId.NoPartitionKeyDefined))
                .EnableServiceProviderCaching(false)
                .UseModel(model)
                .Options);

    private sealed class RejectRequestsHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => throw new NotSupportedException("No Cosmos request should be sent.");
    }

    [Fact]
    public void Generated_ids_for_complex_type_key_do_not_clash()
    {
        var modelBuilder = CosmosTestHelpers.Instance.CreateConventionBuilder();

        modelBuilder.Entity<ComplexKeyEntity>(b =>
        {
            b.ComplexProperty(e => e.Id);
            b.HasKey(e => e.Id.Value);
            b.Property(e => e.Id.Value).ValueGeneratedNever();
        });

        var model = modelBuilder.FinalizeModel();

        var id1 = Create(new ComplexKeyEntity { Id = new ComplexKey { Value = 1 } });
        var id2 = Create(new ComplexKeyEntity { Id = new ComplexKey { Value = 2 } });

        Assert.NotEqual(id1, id2);

        string Create(ComplexKeyEntity entity)
            => (string)CosmosTestHelpers.Instance.CreateInternalEntry(model, EntityState.Added, entity)
                [model.FindEntityType(typeof(ComplexKeyEntity))!.FindProperty(CosmosJsonIdConvention.DefaultIdPropertyName)!]!;
    }

    [Fact]
    public void Generated_ids_for_complex_type_key_with_discriminator_do_not_clash()
    {
        var modelBuilder = CosmosTestHelpers.Instance.CreateConventionBuilder();

        modelBuilder.Entity<ComplexKeyEntity>(b =>
        {
            b.ComplexProperty(e => e.Id);
            b.HasKey(e => e.Id.Value);
            b.Property(e => e.Id.Value).ValueGeneratedNever();
            b.HasDiscriminatorInJsonId();
        });

        var model = modelBuilder.FinalizeModel();

        var id1 = Create(new ComplexKeyEntity { Id = new ComplexKey { Value = 1 } });
        var id2 = Create(new ComplexKeyEntity { Id = new ComplexKey { Value = 2 } });

        Assert.NotEqual(id1, id2);

        string Create(ComplexKeyEntity entity)
            => (string)CosmosTestHelpers.Instance.CreateInternalEntry(model, EntityState.Added, entity)
                [model.FindEntityType(typeof(ComplexKeyEntity))!.FindProperty(CosmosJsonIdConvention.DefaultIdPropertyName)!]!;
    }

    [Fact]
    public void Generated_ids_for_record_struct_complex_type_key_with_discriminator_do_not_clash()
    {
        var modelBuilder = CosmosTestHelpers.Instance.CreateConventionBuilder();

        modelBuilder.Entity<Customer>(b =>
        {
            b.ComplexProperty(e => e.Id);
            b.HasKey(e => e.Id.Value);
            b.Property(e => e.Id.Value).ValueGeneratedNever();
            b.HasDiscriminatorInJsonId();
        });

        var model = modelBuilder.FinalizeModel();

        var id1 = Create(new Customer { Id = new CustomerId(1), Name = "Alice" });
        var id2 = Create(new Customer { Id = new CustomerId(2), Name = "Bob" });

        Assert.NotEqual(id1, id2);

        string Create(Customer entity)
            => (string)CosmosTestHelpers.Instance.CreateInternalEntry(model, EntityState.Added, entity)
                [model.FindEntityType(typeof(Customer))!.FindProperty(CosmosJsonIdConvention.DefaultIdPropertyName)!]!;
    }

    [Fact]
    public void Generated_ids_for_nested_complex_type_key_with_discriminator_do_not_clash()
    {
        var modelBuilder = CosmosTestHelpers.Instance.CreateConventionBuilder();

        modelBuilder.Entity<Order>(b =>
        {
            b.ComplexProperty(e => e.Key, kb => kb.ComplexProperty(k => k.Inner));
            b.HasKey(e => e.Key.Inner.Value);
            b.Property(e => e.Key.Inner.Value).ValueGeneratedNever();
            b.HasDiscriminatorInJsonId();
        });

        var model = modelBuilder.FinalizeModel();

        var id1 = Create(new Order { Key = new OrderKey { Inner = new InnerKey { Value = 1 } }, Description = "First" });
        var id2 = Create(new Order { Key = new OrderKey { Inner = new InnerKey { Value = 2 } }, Description = "Second" });

        Assert.NotEqual(id1, id2);

        string Create(Order entity)
            => (string)CosmosTestHelpers.Instance.CreateInternalEntry(model, EntityState.Added, entity)
                [model.FindEntityType(typeof(Order))!.FindProperty(CosmosJsonIdConvention.DefaultIdPropertyName)!]!;
    }

    private class ComplexKeyEntity
    {
        public ComplexKey Id { get; set; }
    }

    private struct ComplexKey
    {
        public int Value { get; set; }
    }

    private readonly record struct CustomerId(int Value);

    private class Customer
    {
        public CustomerId Id { get; set; }
        public string Name { get; set; } = null!;
    }

    private class Order
    {
        public OrderKey Key { get; set; } = null!;
        public string Description { get; set; } = null!;
    }

    private class OrderKey
    {
        public InnerKey Inner { get; set; } = null!;
    }

    private class InnerKey
    {
        public int Value { get; set; }
    }

    private class Blog
    {
        public int Id { get; set; }
        public int OtherId { get; set; }
    }

    private class Post
    {
        public string Id { get; set; } = null!;
        public string OtherId { get; set; } = null!;
    }

    private class IntClassEntity
    {
        public IntClass Id { get; set; } = null!;
    }

    private class IntClass(int value)
    {
        public static readonly ValueConverter<IntClass, int> Converter
            = new(v => v.Value, v => new IntClass(v));

        private bool Equals(IntClass other)
            => other != null && Value == other.Value;

        public override bool Equals(object? obj)
            => obj == this
                || (obj?.GetType() == GetType()
                    && Equals((IntClass)obj));

        public override int GetHashCode()
            => Value;

        public int Value { get; } = value;
    }

    private class IntStructEntity
    {
        public IntStruct Id { get; set; }
    }

    private readonly struct IntStruct(int value)
    {
        public static readonly ValueConverter<IntStruct, int> Converter
            = new(v => v.Value, v => new IntStruct(v));

        public int Value { get; } = value;
    }

    private class BytesStructEntity
    {
        public BytesStruct Id { get; set; }
    }

    private readonly struct BytesStruct(byte[] value)
    {
        public static readonly ValueConverter<BytesStruct, byte[]> Converter
            = new(v => v.Value, v => new BytesStruct(v));

        public byte[] Value { get; } = value;

        public bool Equals(BytesStruct other)
            => (Value == null
                    && other.Value == null)
                || (other.Value != null
                    && Value?.SequenceEqual(other.Value) == true);

        public override int GetHashCode()
        {
            var code = new HashCode();
            if (Value != null)
            {
                foreach (var b in Value)
                {
                    code.Add(b);
                }
            }

            return code.ToHashCode();
        }
    }
}
