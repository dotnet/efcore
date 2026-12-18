// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

// ReSharper disable InconsistentNaming

using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.ChangeTracking.Internal;
using Microsoft.EntityFrameworkCore.Design.Internal;
using Microsoft.EntityFrameworkCore.InMemory.Internal;
using Microsoft.EntityFrameworkCore.InMemory.Storage.Internal;
using Microsoft.EntityFrameworkCore.Internal;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using Microsoft.EntityFrameworkCore.Storage.Json;

public class GlobalNamespaceContext(DbContextOptions<GlobalNamespaceContext> options) : DbContext(options);

namespace Microsoft.EntityFrameworkCore.Scaffolding
{
    public class CompiledModelInMemoryTest(NonSharedFixture fixture) : CompiledModelTestBase(fixture)
    {
        [Fact]
        public virtual Task Context_value_converter_in_compiled_model()
            => Test(
                modelBuilder =>
                {
                    modelBuilder.Entity<ContextConvertedEntity>().Property(e => e.Id).ValueGeneratedNever();
                    modelBuilder.Entity<ContextConvertedEntity>().Property(e => e.Value)
                        .HasConversion<string>(
                            (value, context) => value + (context == null ? "-" : "+"),
                            (value, context) => value + (context == null ? "-" : "+"));
                },
                useContext: async context =>
                {
                    context.Add(new ContextConvertedEntity { Id = 1, Value = "x" });
                    await context.SaveChangesAsync();
                    Assert.Equal("x++", (await context.Set<ContextConvertedEntity>().AsNoTracking().SingleAsync()).Value);
                });

        public class ContextConvertedEntity
        {
            public int Id { get; set; }
            public string Value { get; set; } = "";
        }

        [Fact]
        public virtual Task Empty_model()
            => Test(
                modelBuilder => { },
                model =>
                {
                    Assert.Empty(model.GetEntityTypes());
                    Assert.Same(model, model.FindRuntimeAnnotationValue("ReadOnlyModel"));
                });

        [Fact]
        public virtual Task Global_namespace()
            => Test<GlobalNamespaceContext>(
                modelBuilder => modelBuilder.Entity(
                    "1", e =>
                    {
                        e.Property<int>("Id");
                        e.HasKey("Id");
                    }),
                model => Assert.NotNull(model.FindEntityType("1")),
                options: new CompiledModelCodeGenerationOptions { ModelNamespace = string.Empty, ForNativeAot = true });

        [Fact]
        public virtual Task Self_referential_property()
            => Test(
                modelBuilder =>
                    modelBuilder.Entity<SelfReferentialEntity<long>>(eb => eb.Property(e => e.Collection)
                        .HasConversion<SelfReferentialEntity<long>.NonGeneric.SelfReferentialPropertyValueConverter<string>>()),
                model => Assert.Single(model.GetEntityTypes()));

        public class SelfReferentialEntity<T>
            where T : struct
        {
            public T Id { get; set; }

            public SelfReferentialProperty? Collection { get; set; }

            public static class NonGeneric
            {
                public class SelfReferentialPropertyValueConverter<TTarget>(ConverterMappingHints hints)
                    : ValueConverter<SelfReferentialProperty?, TTarget?>(v => ToProvider(v), v => FromProvider(v), hints)
                {
                    public SelfReferentialPropertyValueConverter()
                        : this(new ConverterMappingHints())
                    {
                    }

                    public static TTarget? ToProvider(SelfReferentialProperty? v)
                        => default;

                    public static SelfReferentialProperty? FromProvider(TTarget? v)
                        => null;
                }
            }
        }

        public class SelfReferentialProperty : List<SelfReferentialProperty>;

        [Fact]
        public virtual Task Generic_unsafe_accessors_preserve_parameter_identity_and_constraints()
            => Test(
                modelBuilder =>
                {
                    modelBuilder.Entity<GenericOuter<int>.Entry<string>>();
                    modelBuilder.Entity<UnmanagedEntry<long>>();
                },
                useContext: async context =>
                {
                    context.Add(new GenericOuter<int>.Entry<string> { Id = 1, Value = "nested" });
                    context.Add(new UnmanagedEntry<long> { Id = 2, Value = 42 });
                    await context.SaveChangesAsync();

                    Assert.Equal("nested", (await context.Set<GenericOuter<int>.Entry<string>>().AsNoTracking().SingleAsync()).Value);
                    Assert.Equal(42L, (await context.Set<UnmanagedEntry<long>>().AsNoTracking().SingleAsync()).Value);
                });

#pragma warning disable CS0693
        public class GenericOuter<T>
        {
            public class Entry<T>
                where T : IComparable<T>
            {
                public int Id { get; set; }
                public T Value { get; set; } = default!;
            }
        }
#pragma warning restore CS0693

        public class UnmanagedEntry<T>
            where T : unmanaged
        {
            public int Id { get; set; }
            public T Value { get; set; }
        }

        [Fact]
        public virtual Task Throws_for_constructor_binding()
            => Test(
                modelBuilder => modelBuilder.Entity(
                    "Lazy", e =>
                    {
                        e.Property<int>("Id");
                        e.HasKey("Id");
                        ((EntityType)e.Metadata).ConstructorBinding = new ConstructorBinding(
                            typeof(object).GetConstructor(Type.EmptyTypes)!,
                            []);
                    }),
                expectedExceptionMessage: DesignStrings.CompiledModelConstructorBinding("Lazy", "Customize()", "LazyEntityType"));

        [Fact]
        public virtual Task Manual_lazy_loading()
            => Test(
                modelBuilder =>
                {
                    modelBuilder.Entity<LazyConstructorEntity>();

                    modelBuilder.Entity<LazyPropertyDelegateEntity>(b =>
                    {
                        var serviceProperty = (ServiceProperty)b.Metadata.AddServiceProperty(
                            typeof(LazyPropertyDelegateEntity).GetRuntimeProperties().Single(p => p.Name == "LoaderState"),
                            typeof(ILazyLoader));

                        serviceProperty.SetParameterBinding(
                            new DependencyInjectionParameterBinding(typeof(object), typeof(ILazyLoader), serviceProperty),
                            ConfigurationSource.Explicit);
                    });
                },
                model =>
                {
                    var lazyConstructorEntity = model.FindEntityType(typeof(LazyConstructorEntity));
                    var lazyParameterBinding = lazyConstructorEntity!.ConstructorBinding!.ParameterBindings.Single();
                    Assert.Equal(typeof(ILazyLoader), lazyParameterBinding.ParameterType);

                    var lazyPropertyEntity = model.FindEntityType(typeof(LazyPropertyEntity));
                    var lazyServiceProperty = lazyPropertyEntity!.GetServiceProperties().Single();
                    Assert.Equal(typeof(ILazyLoader), lazyServiceProperty.ClrType);

                    var lazyPropertyDelegateEntity = model.FindEntityType(typeof(LazyPropertyDelegateEntity));
                    Assert.Equal(2, lazyPropertyDelegateEntity!.GetServiceProperties().Count());
                    Assert.Contains(lazyPropertyDelegateEntity!.GetServiceProperties(), p => p.ClrType == typeof(ILazyLoader));
                    Assert.Contains(lazyPropertyDelegateEntity!.GetServiceProperties(), p => p.ClrType == typeof(Action<object, string>));
                });

        public class LazyConstructorEntity(ILazyLoader loader)
        {
            private readonly ILazyLoader _loader = loader;

            public int Id { get; set; }

            public LazyPropertyEntity? LazyPropertyEntity { get; set; }
            public LazyPropertyDelegateEntity? LazyPropertyDelegateEntity { get; set; }
        }

        public class LazyPropertyEntity
        {
            public ILazyLoader Loader { get; set; } = null!;

            public int Id { get; set; }
            public int LazyConstructorEntityId { get; set; }

            public LazyConstructorEntity? LazyConstructorEntity { get; set; }
        }

        public class LazyPropertyDelegateEntity
        {
            public object? LoaderState { get; set; }
            private Action<object, string> LazyLoader { get; set; } = null!;

            public int Id { get; set; }
            public int LazyConstructorEntityId { get; set; }

            public LazyConstructorEntity? LazyConstructorEntity { get; set; }
        }

        [Fact]
        public virtual Task Lazy_loading_proxies()
            => Test(
                modelBuilder => modelBuilder.Entity<LazyProxiesEntity1>(),
                model =>
                {
                    Assert.Equal(
                        typeof(ILazyLoader), model.FindEntityType(typeof(LazyProxiesEntity1))!.GetServiceProperties().Single().ClrType);
                    Assert.Equal(
                        typeof(ILazyLoader), model.FindEntityType(typeof(LazyProxiesEntity1))!.GetServiceProperties().Single().ClrType);
                },
                async c =>
                {
                    var principal = new LazyProxiesEntity2 { Id = 1, CollectionNavigation = [new() { Id = 1 }] };
                    c.Set<LazyProxiesEntity2>().Add(principal);

                    await c.SaveChangesAsync();

                    c.ChangeTracker.Clear();

                    principal = c.Set<LazyProxiesEntity2>().Single();

                    Assert.Same(principal, principal.CollectionNavigation!.Single().ReferenceNavigation);
                },
                options => options.UseLazyLoadingProxies(),
                new CompiledModelCodeGenerationOptions { UseNullableReferenceTypes = true, ForNativeAot = true },
                services => services.AddEntityFrameworkProxies());

        [Fact]
        public virtual Task Lazy_loading_manual()
            => Test(
                b =>
                {
                    b.Entity<LazyProxiesEntity3>().Property(b => b.Id).ValueGeneratedNever();
                    b.Entity<LazyProxiesEntity4>().Property(b => b.Id).ValueGeneratedNever();
                },
                m =>
                {
                    var blog = m.FindEntityType(typeof(LazyProxiesEntity3))!;
                    Assert.Equal(
                        blog.FindServiceProperty("LazyLoader")!,
                        blog.ConstructorBinding!.ParameterBindings.Single().ConsumedProperties.Single());
                },
                async c =>
                {
                    var principal = new LazyProxiesEntity3 { Id = 1, CollectionNavigation = [new() { Id = 1 }] };
                    c.Set<LazyProxiesEntity3>().Add(principal);

                    await c.SaveChangesAsync();

                    c.ChangeTracker.Clear();

                    principal = c.Set<LazyProxiesEntity3>().Single();

                    Assert.Same(principal, principal.CollectionNavigation.Single().ReferenceNavigation);
                });

        public class LazyProxiesEntity1
        {
            public int Id { get; set; }

            public virtual LazyProxiesEntity2? ReferenceNavigation { get; set; }
        }

        public class LazyProxiesEntity2
        {
            public ILazyLoader Loader { get; set; } = null!;

            public int Id { get; set; }
            public virtual ICollection<LazyProxiesEntity1>? CollectionNavigation { get; set; }
        }

        public class LazyProxiesEntity3
        {
            public LazyProxiesEntity3()
            {
            }

            protected LazyProxiesEntity3(ILazyLoader lazyLoader)
                => LazyLoader = lazyLoader;

            private ILazyLoader? LazyLoader { get; set; }

            public int Id { get; set; }
            public string? Name { get; set; }

            public ICollection<LazyProxiesEntity4> CollectionNavigation
            {
                get => LazyLoader.Load(this, ref field!)!;
                set;
            } = null!;
        }

        public class LazyProxiesEntity4
        {
            private LazyProxiesEntity3 _referenceNavigation = null!;

            public int Id { get; set; }
            public string? Title { get; set; }
            public string? Content { get; set; }

            public LazyProxiesEntity4()
            {
            }

            protected LazyProxiesEntity4(Action<object, string> lazyLoader)
                => LazyLoader = lazyLoader;

            private Action<object, string>? LazyLoader { get; set; }

            public virtual LazyProxiesEntity3 ReferenceNavigation
            {
                get => LazyLoader?.Load(this, ref _referenceNavigation)!;
                set => _referenceNavigation = value;
            }
        }

        [Fact]
        public virtual Task Throws_for_query_filter()
            => Test(
                modelBuilder => modelBuilder.Entity(
                    "QueryFilter", e =>
                    {
                        e.Property<int>("Id");
                        e.HasKey("Id");
                        e.HasQueryFilter((Expression<Func<Dictionary<string, object>, bool>>)(e => e != null));
                    }),
                expectedExceptionMessage: DesignStrings.CompiledModelQueryFilter("QueryFilter"));

        [Fact]
        public virtual Task Throws_for_defining_query()
            => Test<DefiningQueryContext>(
                expectedExceptionMessage: InMemoryStrings.CompiledModelDefiningQuery("object"));

        public class DefiningQueryContext(DbContextOptions<DefiningQueryContext> options) : DbContext(options)
        {
            protected override void OnModelCreating(ModelBuilder modelBuilder)
            {
                base.OnModelCreating(modelBuilder);

                modelBuilder.Entity<object>(e =>
                {
                    e.Property<int>("Id");
                    e.HasKey("Id");
                    e.Metadata.SetInMemoryQuery(() => (IQueryable<object>)Set<object>());
                });
            }
        }

        [Fact]
        public virtual Task Throws_for_value_generator()
            => Test(
                modelBuilder => modelBuilder.Entity(
                    "MyEntity", e =>
                    {
                        e.Property<int>("Id").HasValueGenerator((p, e) => null!);
                        e.HasKey("Id");
                    }),
                expectedExceptionMessage: DesignStrings.CompiledModelValueGenerator(
                    "MyEntity", "Id", nameof(PropertyBuilder.HasValueGeneratorFactory)));

        [Fact]
        public virtual Task Custom_value_converter()
            => Test(
                modelBuilder => modelBuilder.Entity(
                    "MyEntity", e =>
                    {
                        e.Property<int>("Id").HasConversion(
                            i => JsonSerializer.Serialize(i, (JsonSerializerOptions?)default),
                            i => JsonSerializer.Deserialize<int>(i, (JsonSerializerOptions?)null));
                        e.HasKey("Id");
                    }),
                model =>
                {
                    var entityType = model.GetEntityTypes().Single();

                    var converter = entityType.FindProperty("Id")!.GetTypeMapping().Converter!;
                    Assert.Equal("1", converter.ConvertToProvider(1, null));
                },
                options: new CompiledModelCodeGenerationOptions { UseNullableReferenceTypes = true, ForNativeAot = true });

        [Fact]
        public virtual Task Custom_value_comparer()
            => Test(
                modelBuilder => modelBuilder.Entity(
                    "MyEntity", e =>
                    {
                        e.Property<int>("Id").HasConversion(typeof(int), new FakeValueComparer());
                        e.Property<int>("Int").HasConversion<int, CustomValueComparer<int>>();
                        e.Property<int?>("NullableInt").HasConversion<int, CustomValueComparer<int>>();
                        e.Property<int?>("NullableIntWithNullableComparer").HasConversion<int, CustomValueComparer<int?>>();
                        e.HasKey("Id");
                    }),
                model =>
                {
                    var entityType = model.GetEntityTypes().Single();

                    Assert.True(
                        entityType.FindProperty("Id")!.GetValueComparer().SnapshotExpression
                            is Expression<Func<int, int>> lambda
                        && lambda.Body is ConstantExpression constant
                        && ((int)constant.Value!) == 1);

                    var intComparer = Assert.IsType<CustomValueComparer<int>>(entityType.FindProperty("Int")!.GetValueComparer());
                    Assert.True(intComparer.Equals(7, 7));
                    Assert.False(intComparer.Equals(7, 8));
                    Assert.Equal(7, intComparer.Snapshot(7));

                    var nullableComparer = Assert.IsType<NullableValueComparer<int>>(
                        entityType.FindProperty("NullableInt")!.GetValueComparer());
                    Assert.IsType<CustomValueComparer<int>>(((IInfrastructure<ValueComparer>)nullableComparer).Instance);
                    var explicitlyNullableComparer = Assert.IsType<CustomValueComparer<int?>>(
                        entityType.FindProperty("NullableIntWithNullableComparer")!.GetValueComparer());

                    foreach (var comparer in new ValueComparer<int?>[] { nullableComparer, explicitlyNullableComparer })
                    {
                        Assert.True(comparer.Equals(null, null));
                        Assert.False(comparer.Equals(null, 7));
                        Assert.False(comparer.Equals(7, null));
                        Assert.True(comparer.Equals(7, 7));
                        Assert.False(comparer.Equals(7, 8));
                        Assert.Null(comparer.Snapshot(null));
                        Assert.Equal(7, comparer.Snapshot(7));
                    }
                });

        private class FakeValueComparer() : ValueComparer<int>((l, r) => false, v => 0, v => 1)
        {
            public override Type Type { get; } = typeof(int);

            public override bool Equals(object? x, object? y)
                => throw new NotImplementedException();

            public override int GetHashCode(object? obj)
                => throw new NotImplementedException();

            public override object Snapshot(object? instance)
                => throw new NotImplementedException();
        }

        [Fact]
        public virtual Task Custom_provider_value_comparer()
            => Test(
                modelBuilder => modelBuilder.Entity(
                    "MyEntity", e =>
                    {
                        e.Property<int>("Id").HasConversion(typeof(int), null, new FakeValueComparer());
                        e.HasKey("Id");
                    }),
                model =>
                {
                    var entityType = model.GetEntityTypes().Single();

                    var providerValueComparer = entityType.FindProperty("Id")!.GetProviderValueComparer();
                    Assert.True(
                        providerValueComparer.SnapshotExpression
                            is Expression<Func<int, int>> lambda
                        && lambda.Body is ConstantExpression constant
                        && ((int)constant.Value!) == 1);
                });

        [Fact]
        public virtual Task Custom_type_mapping()
            => Test(
                modelBuilder => modelBuilder.Entity(
                    "MyEntity", e =>
                    {
                        e.Property<int>("Id").Metadata.SetTypeMapping(
                            new InMemoryTypeMapping<int>(jsonValueReaderWriter: JsonInt32ReaderWriter.Instance));
                        e.HasKey("Id");
                    }),
                model =>
                {
                    var entityType = model.GetEntityTypes().Single();

                    var typeMapping = entityType.FindProperty("Id")!.FindTypeMapping()!;
                    Assert.IsType<InMemoryTypeMapping<int>>(typeMapping);
                    Assert.IsType<JsonInt32ReaderWriter>(typeMapping.JsonValueReaderWriter);
                });

        [Fact]
        public virtual Task Fully_qualified_model()
            => Test<DbContext>(
                modelBuilder =>
                {
                    modelBuilder.Entity<Index>();
                    modelBuilder.Entity<TestModels.AspNetIdentity.IdentityUser>();
                    modelBuilder.Entity<IdentityUser>(eb => eb.HasDiscriminator().HasValue("DerivedIdentityUser"));
                    modelBuilder.Entity<Scaffolding>();
                },
                assertModel: model =>
                {
                    Assert.Equal(4, model.GetEntityTypes().Count());
                    Assert.Same(model, model.FindRuntimeAnnotationValue("ReadOnlyModel"));
                },
                options: new CompiledModelCodeGenerationOptions { ModelNamespace = "Scaffolding", ForNativeAot = true },
                addDesignTimeServices: services => services.AddSingleton<ICSharpHelper, FullyQualifiedCSharpHelper>());

        [Fact]
        public virtual async Task Globally_qualified_type_names()
        {
            using var _ = CSharpCodeGenerationOptions.BeginScope(new CSharpCodeGenerationOptions { FullyQualifyTypes = true });

            await Test(
                modelBuilder =>
                {
                    modelBuilder.Entity<TypeNameCollisions.Object>();
                    modelBuilder.Entity<TypeNameCollisions.Version>();
                    modelBuilder.Entity<TypeNameCollisions.Guid>();
                    modelBuilder.Entity<TypeNameCollisions.RuntimeEntityType>();
                },
                model => Assert.Equal(4, model.GetEntityTypes().Count()),
                options: new CompiledModelCodeGenerationOptions { ForNativeAot = true });
        }

        [Fact]
        public virtual Task RelationshipCycles()
            => Test(
                BuildCyclesModel,
                AssertCyclesModel,
                options: new CompiledModelCodeGenerationOptions { UseNullableReferenceTypes = true, ForNativeAot = true });

        protected virtual void BuildCyclesModel(ModelBuilder modelBuilder)
        {
            modelBuilder.Ignore<OwnedType>();

            modelBuilder.Entity<DependentBase<long?>>(eb =>
            {
                eb.Property<long?>("Id");

                eb.HasOne<PrincipalBase>().WithOne()
                    .HasPrincipalKey<DependentBase<long?>>("PrincipalId")
                    .HasForeignKey<PrincipalBase>(e => e.Id);
            });

            modelBuilder.Entity<PrincipalDerived<DependentBase<long?>>>(eb =>
            {
                eb.Ignore(d => d.Principals);
                eb.HasOne<PrincipalBase>()
                    .WithMany(e => (ICollection<PrincipalDerived<DependentBase<long?>>>)e.Deriveds)
                    .HasPrincipalKey(e => e.Id)
                    .HasForeignKey("PrincipalId");

                eb.HasOne(e => e.Dependent).WithOne(e => e.Principal)
                    .HasForeignKey<DependentBase<long?>>("PrincipalId")
                    .HasPrincipalKey<PrincipalDerived<DependentBase<long?>>>("PrincipalId");
            });
        }

        protected virtual void AssertCyclesModel(IModel model)
        {
            var dependentBase = model.FindEntityType(typeof(DependentBase<long?>))!;
            var dependentFk = dependentBase.GetForeignKeys().Single();

            var principalDerived = dependentFk.PrincipalEntityType;
            var principalFk = principalDerived.GetDeclaredForeignKeys().Single();
            TestHelpers.ModelAsserter.AssertEqual(dependentFk.PrincipalKey.Properties, principalFk.Properties);

            var principalBase = principalFk.PrincipalEntityType;
            var principalBaseFk = principalBase.GetForeignKeys().Single();
            TestHelpers.ModelAsserter.AssertEqual(principalFk.PrincipalKey.Properties, principalBaseFk.Properties);

            Assert.Same(dependentBase, principalBaseFk.PrincipalEntityType);
            TestHelpers.ModelAsserter.AssertEqual(principalBaseFk.PrincipalKey.Properties, dependentFk.Properties);
        }

        //[Fact(Skip = "Primitive collections not supported completely")]
        public override Task BigModel()
            => base.BigModel();

        public class Scaffolding
        {
            public long Id { get; set; }
        }

        public class Index
        {
            public Guid Id { get; set; }
        }

        public class IdentityUser : TestModels.AspNetIdentity.IdentityUser;

        private class FullyQualifiedCSharpHelper(ITypeMappingSource typeMappingSource) : CSharpHelper(typeMappingSource)
        {
            protected override bool ShouldUseFullName(string shortTypeName)
                => base.ShouldUseFullName(shortTypeName) || shortTypeName is nameof(System.Index) or nameof(Internal);
        }

        protected override TestHelpers TestHelpers
            => InMemoryTestHelpers.Instance;

        protected override ITestStoreFactory NonSharedTestStoreFactory
            => InMemoryTestStoreFactory.Instance;

        protected override DbContextOptionsBuilder AddNonSharedOptions(DbContextOptionsBuilder builder)
            => base.AddNonSharedOptions(builder)
                .ConfigureWarnings(w => w.Ignore(CoreEventId.CollectionWithoutComparer));

        protected override BuildSource AddReferences(BuildSource build, [CallerFilePath] string filePath = "")
        {
            base.AddReferences(build);
            build.References.Add(BuildReference.ByName("Microsoft.EntityFrameworkCore.InMemory"));
            return build;
        }
    }
}

namespace Microsoft.EntityFrameworkCore.Scaffolding.TypeNameCollisions
{
    public class Object
    {
        public System.Guid Id { get; set; }
        public System.DateTime Created { get; set; }
        public Version? Version { get; set; }
    }

    public class Version
    {
        public int Id { get; set; }
        public System.TimeSpan Duration { get; set; }
    }

    public class Guid
    {
        public int Id { get; set; }
        public System.Guid Value { get; set; }
    }

    public class RuntimeEntityType
    {
        public int Id { get; set; }
    }
}
