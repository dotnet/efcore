// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using CustomTestNamespace;
using Microsoft.EntityFrameworkCore.Internal;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using Microsoft.EntityFrameworkCore.Scaffolding.Metadata;
using Microsoft.EntityFrameworkCore.SqlServer.Design.Internal;
using Microsoft.EntityFrameworkCore.SqlServer.Metadata.Internal;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Microsoft.EntityFrameworkCore.Scaffolding.Internal
{
    public class CSharpDbContextGeneratorTest(ModelCodeGeneratorTestFixture fixture, ITestOutputHelper output)
        : ModelCodeGeneratorTestBase(fixture, output)
    {
        [Fact]
        public Task Primitive_collections_use_primitive_collection_configuration()
            => TestAsync(
                modelBuilder => modelBuilder.Entity("Entity", entity =>
                {
                    entity.PrimitiveCollection(typeof(List<int>), "Values")
                        .HasColumnName("values")
                        .HasComment("Collection comment")
                        .HasDefaultValueSql("N'[]'");
                    entity.Property<byte[]>("Binary").HasColumnName("binary");
                    entity.Property<string>("Text").HasColumnName("text");
                }),
                new ModelCodeGenerationOptions(),
                code =>
                {
                    Assert.Contains("entity.PrimitiveCollection(e => e.Values)", code.ContextFile.Code);
                    Assert.Contains(".HasColumnName(\"values\")", code.ContextFile.Code);
                    Assert.Contains("entity.Property(e => e.Binary).HasColumnName(\"binary\")", code.ContextFile.Code);
                    Assert.Contains(".HasComment(\"Collection comment\")", code.ContextFile.Code);
                    Assert.Contains(".HasDefaultValueSql(\"N'[]'\")", code.ContextFile.Code);
                    Assert.Contains("entity.Property(e => e.Text).HasColumnName(\"text\")", code.ContextFile.Code);
                },
                model =>
                {
                    var entity = Assert.Single(model.GetEntityTypes());
                    var values = entity.FindProperty("Values")!;
                    Assert.True(values.IsPrimitiveCollection);
                    Assert.Equal(typeof(int), values.GetElementType()!.ClrType);
                    Assert.Equal("values", values.GetColumnName());
                    Assert.Equal("Collection comment", values.GetComment());
                    Assert.Equal("N'[]'", values.GetDefaultValueSql());
                    Assert.False(entity.FindProperty("Binary")!.IsPrimitiveCollection);
                    Assert.False(entity.FindProperty("Text")!.IsPrimitiveCollection);
                });

        [Fact]
        public Task Empty_model()
            => TestAsync(
                modelBuilder => { },
                new ModelCodeGenerationOptions(),
                code =>
                {
                    AssertFileContents(
                        $$"""
using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;

namespace TestNamespace;

public partial class TestDbContext : DbContext
{
    public TestDbContext()
    {
    }

    public TestDbContext(DbContextOptions<TestDbContext> options)
        : base(options)
    {
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
#warning {{DesignStrings.SensitiveInformationWarning}}
        => optionsBuilder.UseSqlServer("Initial Catalog=TestDatabase");

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
""",
                        code.ContextFile);

                    Assert.Empty(code.AdditionalFiles);
                },
                model => Assert.Empty(model.GetEntityTypes()));

        [Fact]
        public Task SuppressConnectionStringWarning_works()
            => TestAsync(
                modelBuilder => { },
                new ModelCodeGenerationOptions { SuppressConnectionStringWarning = true },
                code =>
                {
                    AssertFileContents(
                        """
using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;

namespace TestNamespace;

public partial class TestDbContext : DbContext
{
    public TestDbContext()
    {
    }

    public TestDbContext(DbContextOptions<TestDbContext> options)
        : base(options)
    {
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        => optionsBuilder.UseSqlServer("Initial Catalog=TestDatabase");

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
""",
                        code.ContextFile);

                    Assert.Empty(code.AdditionalFiles);
                },
                model => Assert.Empty(model.GetEntityTypes()));

        [Fact]
        public Task SuppressOnConfiguring_works()
            => TestAsync(
                modelBuilder => { },
                new ModelCodeGenerationOptions { SuppressOnConfiguring = true },
                code =>
                {
                    AssertFileContents(
                        """
using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;

namespace TestNamespace;

public partial class TestDbContext : DbContext
{
    public TestDbContext(DbContextOptions<TestDbContext> options)
        : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
""",
                        code.ContextFile);

                    Assert.Empty(code.AdditionalFiles);
                },
                null);

        [Fact]
        public Task DbSets_without_nrt()
            => TestAsync(
                modelBuilder => modelBuilder.Entity("Entity"),
                new ModelCodeGenerationOptions
                {
                    UseNullableReferenceTypes = false,
                    SuppressConnectionStringWarning = true,
                    SuppressOnConfiguring = true
                },
                code =>
                {
                    Assert.Contains("DbSet<Entity> Entity { get; set; }", code.ContextFile.Code);
                    Assert.DoesNotContain("DbSet<Entity> Entity { get; set; } = null!;", code.ContextFile.Code);
                },
                null);

        [Fact]
        public Task DbSets_with_nrt()
            => TestAsync(
                modelBuilder => modelBuilder.Entity("Entity"),
                new ModelCodeGenerationOptions
                {
                    UseNullableReferenceTypes = true,
                    SuppressConnectionStringWarning = true,
                    SuppressOnConfiguring = true
                },
                code =>
                {
                    Assert.Contains("DbSet<Entity> Entity { get; set; }", code.ContextFile.Code);
                    Assert.DoesNotContain("DbSet<Entity> Entity { get; set; } = null!;", code.ContextFile.Code);
                },
                null);

        [Fact]
        public void Required_options_to_GenerateModel_are_not_null()
        {
            var generator = CreateServices()
                .AddSingleton<IProviderCodeGeneratorPlugin, TestCodeGeneratorPlugin>()
                .BuildServiceProvider(validateScopes: true)
                .GetServices<IModelCodeGenerator>()
                .Last(g => g is CSharpModelGenerator);

            Assert.StartsWith(
                CoreStrings.ArgumentPropertyNull(nameof(ModelCodeGenerationOptions.ContextName), "options"),
                Assert.Throws<ArgumentException>(() =>
                        generator.GenerateModel(
                            new Model(),
                            new ModelCodeGenerationOptions { ContextName = null, ConnectionString = "Initial Catalog=TestDatabase" }))
                    .Message);

            Assert.StartsWith(
                CoreStrings.ArgumentPropertyNull(nameof(ModelCodeGenerationOptions.ConnectionString), "options"),
                Assert.Throws<ArgumentException>(() =>
                    generator.GenerateModel(
                        new Model(),
                        new ModelCodeGenerationOptions { ContextName = "TestDbContext", ConnectionString = null })).Message);
        }

        [Fact]
        public void Plugins_work()
        {
            var generator = CreateServices()
                .AddSingleton<IProviderCodeGeneratorPlugin, TestCodeGeneratorPlugin>()
                .BuildServiceProvider(validateScopes: true)
                .GetServices<IModelCodeGenerator>()
                .Last(g => g is CSharpModelGenerator);

            var scaffoldedModel = generator.GenerateModel(
                new Model(),
                new ModelCodeGenerationOptions
                {
                    SuppressConnectionStringWarning = true,
                    ModelNamespace = "TestNamespace",
                    ContextName = "TestDbContext",
                    ConnectionString = "Initial Catalog=TestDatabase"
                });

            AssertContains(
                """
optionsBuilder
            .UseSqlServer("Initial Catalog=TestDatabase", x => x.SetProviderOption())
            .SetContextOption();
""",
                scaffoldedModel.ContextFile.Code);
        }

        [Fact]
        public Task IsRequired_is_generated_for_ref_property_without_nrt()
            => TestAsync(
                modelBuilder => modelBuilder.Entity(
                    "Entity", x =>
                    {
                        x.Property<string>("RequiredString").IsRequired();
                        x.Property<string>("NonRequiredString");
                        x.Property<int>("RequiredInt");
                        x.Property<int?>("NonRequiredInt");
                    }),
                new ModelCodeGenerationOptions { UseNullableReferenceTypes = false },
                code =>
                {
                    Assert.Contains("Property(e => e.RequiredString).IsRequired()", code.ContextFile.Code);
                    Assert.DoesNotContain("NotRequiredString", code.ContextFile.Code);
                    Assert.DoesNotContain("RequiredInt", code.ContextFile.Code);
                    Assert.DoesNotContain("NotRequiredInt", code.ContextFile.Code);
                },
                model =>
                {
                    var entityType = model.FindEntityType("TestNamespace.Entity")!;
                    Assert.False(entityType.GetProperty("RequiredString").IsNullable);
                    Assert.True(entityType.GetProperty("NonRequiredString").IsNullable);
                    Assert.False(entityType.GetProperty("RequiredInt").IsNullable);
                    Assert.True(entityType.GetProperty("NonRequiredInt").IsNullable);
                });

        [Fact]
        public Task IsRequired_is_not_generated_for_ref_property_with_nrt()
            => TestAsync(
                modelBuilder => modelBuilder.Entity(
                    "Entity", x =>
                    {
                        x.Property<string>("RequiredString").IsRequired();
                        x.Property<string>("NonRequiredString");
                        x.Property<int>("RequiredInt");
                        x.Property<int?>("NonRequiredInt");
                    }),
                new ModelCodeGenerationOptions { UseNullableReferenceTypes = true },
                code =>
                {
                    Assert.DoesNotContain("RequiredString", code.ContextFile.Code);
                    Assert.DoesNotContain("NotRequiredString", code.ContextFile.Code);
                    Assert.DoesNotContain("RequiredInt", code.ContextFile.Code);
                    Assert.DoesNotContain("NotRequiredInt", code.ContextFile.Code);
                },
                model =>
                {
                    var entityType = model.FindEntityType("TestNamespace.Entity")!;
                    Assert.False(entityType.GetProperty("RequiredString").IsNullable);
                    Assert.True(entityType.GetProperty("NonRequiredString").IsNullable);
                    Assert.False(entityType.GetProperty("RequiredInt").IsNullable);
                    Assert.True(entityType.GetProperty("NonRequiredInt").IsNullable);
                });

        [Fact]
        public Task Comments_use_fluent_api()
            => TestAsync(
                modelBuilder => modelBuilder.Entity(
                    "Entity",
                    x =>
                    {
                        x.Property<int>("Id");
                        x.Property<int>("Property")
                            .HasComment("An int property");
                    }),
                new ModelCodeGenerationOptions(),
                code => Assert.Contains(
                    ".HasComment(\"An int property\")",
                    code.ContextFile.Code),
                model => Assert.Equal(
                    "An int property",
                    model.FindEntityType("TestNamespace.Entity")!.GetProperty("Property").GetComment()));

        [Fact]
        public Task Entity_comments_use_fluent_api()
            => TestAsync(
                modelBuilder => modelBuilder.Entity(
                    "Entity",
                    x => x.ToTable(tb => tb.HasComment("An entity comment"))),
                new ModelCodeGenerationOptions(),
                code => Assert.Contains(
                    ".HasComment(\"An entity comment\")",
                    code.ContextFile.Code),
                model => Assert.Equal(
                    "An entity comment",
                    model.FindEntityType("TestNamespace.Entity")!.GetComment()));

        [Fact]
        public Task Views_work()
            => TestAsync(
                modelBuilder => modelBuilder.Entity("Vista").ToView("Vista"),
                new ModelCodeGenerationOptions { UseDataAnnotations = true },
                code => Assert.Contains(".ToView(\"Vista\")", code.ContextFile.Code),
                model =>
                {
                    var entityType = model.FindEntityType("TestNamespace.Vista")!;

                    Assert.NotNull(entityType.FindAnnotation(RelationalAnnotationNames.ViewDefinitionSql));
                    Assert.Equal("Vista", entityType.GetViewName());
                    Assert.Null(entityType.GetViewSchema());
                    Assert.Null(entityType.GetTableName());
                    Assert.Null(entityType.GetSchema());
                });

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public Task View_comments_are_preserved(bool useDataAnnotations)
            => TestAsync(
                serviceProvider =>
                {
                    var database = new DatabaseModel();
                    var view = new DatabaseView
                    {
                        Database = database,
                        Name = "TestView",
                        Schema = "dbo",
                        Comment = "A view comment"
                    };
                    view.Columns.Add(
                        new DatabaseColumn
                        {
                            Table = view,
                            Name = "Id",
                            StoreType = "int",
                            Comment = "A column comment"
                        });
                    database.Tables.Add(view);

                    var model = serviceProvider.GetRequiredService<IScaffoldingModelFactory>()
                        .Create(database, new ModelReverseEngineerOptions());
                    Assert.Equal("A view comment", model.FindEntityType("TestView")!.GetComment());

                    return model;
                },
                new ModelCodeGenerationOptions { UseDataAnnotations = useDataAnnotations },
                code =>
                {
                    Assert.Contains(
                        """
/// <summary>
/// A view comment
/// </summary>
""".ReplaceLineEndings(),
                        code.AdditionalFiles.Single().Code.ReplaceLineEndings());
                    Assert.Contains(".HasComment(\"A view comment\")", code.ContextFile.Code);
                    Assert.Contains(".HasComment(\"A column comment\")", code.ContextFile.Code);
                },
                model =>
                {
                    var entityType = model.FindEntityType("TestNamespace.TestView")!;
                    Assert.Equal("A view comment", entityType.GetComment());
                    Assert.Equal("A column comment", entityType.GetProperty("Id").GetComment());
                    Assert.Equal("TestView", entityType.GetViewName());
                    Assert.Equal("dbo", entityType.GetViewSchema());
                    Assert.Null(entityType.GetTableName());
                    Assert.Empty(entityType.GetKeys());
                });

        [Fact]
        public Task ModelInDifferentNamespaceDbContext_works()
        {
            var modelGenerationOptions = new ModelCodeGenerationOptions
            {
                ContextNamespace = "TestNamespace",
                ModelNamespace = "AnotherNamespaceOfModel"
            };

            const string entityInAnotherNamespaceTypeName = "EntityInAnotherNamespace";

            return TestAsync(
                modelBuilder => modelBuilder.Entity(entityInAnotherNamespaceTypeName)
                , modelGenerationOptions
                , code => Assert.Contains(string.Concat("using ", modelGenerationOptions.ModelNamespace, ";"), code.ContextFile.Code)
                , model => Assert.NotNull(model.FindEntityType(string.Concat(modelGenerationOptions.ModelNamespace, ".", entityInAnotherNamespaceTypeName)))
            );
        }

        [Fact]
        public Task ModelSameNamespaceDbContext_works()
        {
            var modelGenerationOptions = new ModelCodeGenerationOptions { ContextNamespace = "TestNamespace" };

            const string entityInAnotherNamespaceTypeName = "EntityInAnotherNamespace";

            return TestAsync(
                modelBuilder => modelBuilder.Entity(entityInAnotherNamespaceTypeName)
                , modelGenerationOptions
                , code => Assert.DoesNotContain(string.Concat("using ", modelGenerationOptions.ModelNamespace, ";"), code.ContextFile.Code)
                , model => Assert.NotNull(model.FindEntityType(string.Concat(modelGenerationOptions.ModelNamespace, ".", entityInAnotherNamespaceTypeName)))
            );
        }

        [Fact]
        public Task ValueGenerated_works()
            => TestAsync(
                modelBuilder => modelBuilder.Entity(
                    "Entity",
                    x =>
                    {
                        x.Property<int>("ValueGeneratedOnAdd").ValueGeneratedOnAdd();
                        x.Property<int>("ValueGeneratedOnAddOrUpdate").ValueGeneratedOnAddOrUpdate();
                        x.Property<int>("ConcurrencyToken").IsConcurrencyToken();
                        x.Property<int>("ValueGeneratedOnUpdate").ValueGeneratedOnUpdate();
                        x.Property<int>("ValueGeneratedNever").ValueGeneratedNever();
                    }),
                new ModelCodeGenerationOptions(),
                code =>
                {
                    Assert.Contains("Property(e => e.ValueGeneratedOnAdd).ValueGeneratedOnAdd()", code.ContextFile.Code);
                    Assert.Contains("Property(e => e.ValueGeneratedOnAddOrUpdate).ValueGeneratedOnAddOrUpdate()", code.ContextFile.Code);
                    Assert.Contains("Property(e => e.ConcurrencyToken).IsConcurrencyToken()", code.ContextFile.Code);
                    Assert.Contains("Property(e => e.ValueGeneratedOnUpdate).ValueGeneratedOnUpdate()", code.ContextFile.Code);
                    Assert.Contains("Property(e => e.ValueGeneratedNever).ValueGeneratedNever()", code.ContextFile.Code);
                },
                model =>
                {
                    var entity = model.FindEntityType("TestNamespace.Entity")!;
                    Assert.Equal(ValueGenerated.OnAdd, entity.GetProperty("ValueGeneratedOnAdd").ValueGenerated);
                    Assert.Equal(ValueGenerated.OnAddOrUpdate, entity.GetProperty("ValueGeneratedOnAddOrUpdate").ValueGenerated);
                    Assert.True(entity.GetProperty("ConcurrencyToken").IsConcurrencyToken);
                    Assert.Equal(ValueGenerated.OnUpdate, entity.GetProperty("ValueGeneratedOnUpdate").ValueGenerated);
                    Assert.Equal(ValueGenerated.Never, entity.GetProperty("ValueGeneratedNever").ValueGenerated);
                });

        [Fact]
        public Task IsRowVersion_is_still_generated_when_not_using_data_annotations()
            => TestAsync(
                modelBuilder => modelBuilder.Entity(
                    "Entity",
                    x =>
                    {
                        x.Property<int>("Id");
                        x.Property<byte[]>("Version").IsRowVersion();
                    }),
                new ModelCodeGenerationOptions(),
                code => Assert.Contains("IsRowVersion()", code.ContextFile.Code),
                model =>
                {
                    var property = model.FindEntityType("TestNamespace.Entity")!.GetProperty("Version");
                    Assert.True(property.IsConcurrencyToken);
                    Assert.Equal(ValueGenerated.OnAddOrUpdate, property.ValueGenerated);
                });

        [Fact]
        public Task IsConcurrencyToken_is_still_generated_for_non_row_version_property_using_data_annotations()
            => TestAsync(
                modelBuilder => modelBuilder.Entity(
                    "Entity",
                    x =>
                    {
                        x.Property<int>("Id");
                        x.Property<int>("Token").IsConcurrencyToken();
                    }),
                new ModelCodeGenerationOptions { UseDataAnnotations = true },
                code =>
                {
                    Assert.Contains("IsConcurrencyToken()", code.ContextFile.Code);
                    Assert.DoesNotContain("[Timestamp]", code.AdditionalFiles.Single(f => f.Path == "Entity.cs").Code);
                },
                model =>
                {
                    var property = model.FindEntityType("TestNamespace.Entity")!.GetProperty("Token");
                    Assert.True(property.IsConcurrencyToken);
                    Assert.NotEqual(ValueGenerated.OnAddOrUpdate, property.ValueGenerated);
                });

        [Fact]
        public Task HasPrecision_works()
            => TestAsync(
                modelBuilder => modelBuilder.Entity(
                    "Entity",
                    x =>
                    {
                        x.Property<decimal>("HasPrecision").HasPrecision(12);
                        x.Property<decimal>("HasPrecisionAndScale").HasPrecision(14, 7);
                    }),
                new ModelCodeGenerationOptions(),
                code =>
                {
                    Assert.Contains("Property(e => e.HasPrecision).HasPrecision(12)", code.ContextFile.Code);
                    Assert.Contains("Property(e => e.HasPrecisionAndScale).HasPrecision(14, 7)", code.ContextFile.Code);
                },
                model =>
                {
                    var entity = model.FindEntityType("TestNamespace.Entity")!;
                    Assert.Equal(12, entity.GetProperty("HasPrecision").GetPrecision());
                    Assert.Null(entity.GetProperty("HasPrecision").GetScale());
                    Assert.Equal(14, entity.GetProperty("HasPrecisionAndScale").GetPrecision());
                    Assert.Equal(7, entity.GetProperty("HasPrecisionAndScale").GetScale());
                });

        [Fact]
        public Task Collation_works()
            => TestAsync(
                modelBuilder => modelBuilder.Entity("Entity").Property<string>("UseCollation").UseCollation("Some Collation"),
                new ModelCodeGenerationOptions(),
                code => Assert.Contains("Property(e => e.UseCollation).UseCollation(\"Some Collation\")", code.ContextFile.Code),
                model =>
                {
                    var entity = model.FindEntityType("TestNamespace.Entity")!;
                    Assert.Equal("Some Collation", entity.GetProperty("UseCollation").GetCollation());
                });

        [Fact]
        public Task ComputedColumnSql_works()
            => TestAsync(
                modelBuilder => modelBuilder.Entity("Entity").Property<string>("ComputedColumn").HasComputedColumnSql("1 + 2"),
                new ModelCodeGenerationOptions(),
                code => Assert.Contains(".HasComputedColumnSql(\"1 + 2\")", code.ContextFile.Code),
                model =>
                {
                    var entity = model.FindEntityType("TestNamespace.Entity")!;
                    Assert.Equal("1 + 2", entity.GetProperty("ComputedColumn").GetComputedColumnSql());
                });

        [Fact]
        public Task Column_with_default_value_only_uses_default_value()
            => TestAsync(
                serviceProvider => serviceProvider.GetRequiredService<IScaffoldingModelFactory>().Create(
                    BuildModelWithColumn("nvarchar(max)", null, "Hot"), new ModelReverseEngineerOptions()),
                new ModelCodeGenerationOptions(),
                code => Assert.Contains(".HasDefaultValue(\"Hot\")", code.ContextFile.Code),
                model =>
                {
                    var property = model.FindEntityType("TestNamespace.Table")!.GetProperty("Column");
                    Assert.Equal("Hot", property.GetDefaultValue());
                    Assert.Null(property.FindAnnotation(RelationalAnnotationNames.DefaultValueSql));
                });

        [Fact]
        public Task Column_with_default_value_sql_only_uses_default_value_sql()
            => TestAsync(
                serviceProvider => serviceProvider.GetRequiredService<IScaffoldingModelFactory>().Create(
                    BuildModelWithColumn("nvarchar(max)", "('Hot')", null), new ModelReverseEngineerOptions()),
                new ModelCodeGenerationOptions(),
                code => Assert.Contains(".HasDefaultValueSql(\"('Hot')\")", code.ContextFile.Code),
                model =>
                {
                    var property = model.FindEntityType("TestNamespace.Table")!.GetProperty("Column");
                    Assert.Equal("('Hot')", property.GetDefaultValueSql());
                    Assert.Null(property.FindAnnotation(RelationalAnnotationNames.DefaultValue));
                });

        [Fact]
        public Task Column_with_default_value_sql_and_default_value_uses_default_value()
            => TestAsync(
                serviceProvider => serviceProvider.GetRequiredService<IScaffoldingModelFactory>().Create(
                    BuildModelWithColumn("nvarchar(max)", "('Hot')", "Hot"), new ModelReverseEngineerOptions()),
                new ModelCodeGenerationOptions(),
                code => Assert.Contains(".HasDefaultValue(\"Hot\")", code.ContextFile.Code),
                model =>
                {
                    var property = model.FindEntityType("TestNamespace.Table")!.GetProperty("Column");
                    Assert.Equal("Hot", property.GetDefaultValue());
                    Assert.Null(property.FindAnnotation(RelationalAnnotationNames.DefaultValueSql));
                });

        [Fact]
        public Task Column_with_default_value_sql_and_default_value_where_value_is_CLR_default_uses_neither()
            => TestAsync(
                serviceProvider => serviceProvider.GetRequiredService<IScaffoldingModelFactory>().Create(
                    BuildModelWithColumn("int", "((0))", 0), new ModelReverseEngineerOptions()),
                new ModelCodeGenerationOptions(),
                code => Assert.DoesNotContain("HasDefaultValue", code.ContextFile.Code),
                model =>
                {
                    var property = model.FindEntityType("TestNamespace.Table")!.GetProperty("Column");
                    Assert.Null(property.FindAnnotation(RelationalAnnotationNames.DefaultValue));
                    Assert.Null(property.FindAnnotation(RelationalAnnotationNames.DefaultValueSql));
                });

        [Fact]
        public Task Foreign_key_with_mismatched_types_uses_principal_clr_type_and_dependent_column_type()
            => TestAsync(
                serviceProvider => serviceProvider.GetRequiredService<IScaffoldingModelFactory>().Create(
                    BuildModelWithForeignKey(["int"], ["bigint"]), new ModelReverseEngineerOptions()),
                new ModelCodeGenerationOptions(),
                code =>
                {
                    Assert.Contains(".HasColumnType(\"bigint\")", code.ContextFile.Code);
                    Assert.Contains(".HasForeignKey(d => d.ParentId)", code.ContextFile.Code);
                    Assert.Contains("public int ParentId", GetChildCode(code));
                },
                model =>
                {
                    var child = model.FindEntityType("TestNamespace.Child")!;
                    var property = child.GetProperty("ParentId");
                    Assert.Equal(typeof(int), property.ClrType);
                    Assert.Equal("bigint", property.GetColumnType());
                    Assert.Equal(property, Assert.Single(Assert.Single(child.GetForeignKeys()).Properties));
                });

        [Fact]
        public Task Composite_foreign_key_with_mismatched_types_uses_principal_clr_types_and_dependent_column_types()
            => TestAsync(
                serviceProvider => serviceProvider.GetRequiredService<IScaffoldingModelFactory>().Create(
                    BuildModelWithForeignKey(["int", "int"], ["bigint", "int"]), new ModelReverseEngineerOptions()),
                new ModelCodeGenerationOptions(),
                code =>
                {
                    Assert.Contains(".HasColumnType(\"bigint\")", code.ContextFile.Code);
                    Assert.Contains(".HasForeignKey(d => new { d.ParentId1, d.ParentId2 })", code.ContextFile.Code);
                    Assert.Contains("public int ParentId1", GetChildCode(code));
                    Assert.Contains("public int ParentId2", GetChildCode(code));
                },
                model =>
                {
                    var child = model.FindEntityType("TestNamespace.Child")!;
                    var foreignKey = Assert.Single(child.GetForeignKeys());
                    Assert.Equal([typeof(int), typeof(int)], foreignKey.Properties.Select(p => p.ClrType));
                    Assert.Equal(["bigint", "int"], foreignKey.Properties.Select(p => p.GetColumnType()));
                });

        [Fact]
        public Task Foreign_key_on_update_action_uses_fluent_api()
            => TestAsync(
                serviceProvider =>
                {
                    var dbModel = BuildModelWithForeignKey(["int"], ["int"]);
                    var foreignKey = dbModel.Tables.Single(t => t.Name == "Child").ForeignKeys.Single();
                    foreignKey.OnDelete = ReferentialAction.Cascade;
                    foreignKey.OnUpdate = ReferentialAction.Cascade;

                    return serviceProvider.GetRequiredService<IScaffoldingModelFactory>()
                        .Create(dbModel, new ModelReverseEngineerOptions());
                },
                new ModelCodeGenerationOptions(),
                code =>
                {
                    Assert.Contains("using Microsoft.EntityFrameworkCore.Migrations;", code.ContextFile.Code);
                    Assert.Contains(
                        """
                .HasForeignKey(d => d.ParentId)
                .OnUpdate(ReferentialAction.Cascade)
                .HasConstraintName("FK_Child_Parent");
""",
                        code.ContextFile.Code);
                },
                model =>
                {
                    var foreignKey = Assert.Single(model.FindEntityType("TestNamespace.Child")!.GetForeignKeys());
                    Assert.Equal(DeleteBehavior.Cascade, foreignKey.DeleteBehavior);
                    Assert.Equal(ReferentialAction.Cascade, foreignKey.GetOnUpdateAction());
                });

        [Fact]
        public Task Foreign_key_deferrability_uses_fluent_api()
            => TestAsync(
                serviceProvider =>
                {
                    var dbModel = BuildModelWithForeignKey(["int"], ["int"]);
                    dbModel.Tables.Single(t => t.Name == "Child").ForeignKeys.Single().Deferrability =
                        ConstraintDeferrability.InitiallyDeferred;

                    return serviceProvider.GetRequiredService<IScaffoldingModelFactory>()
                        .Create(dbModel, new ModelReverseEngineerOptions());
                },
                new ModelCodeGenerationOptions(),
                code => Assert.Contains(".HasDeferrability(ConstraintDeferrability.InitiallyDeferred)", code.ContextFile.Code),
                // The SQL Server provider used to build the model doesn't support deferrable constraints
                assertModel: null);

        private static string GetChildCode(ScaffoldedModel code)
            => code.AdditionalFiles.Single(f => f.Path.EndsWith("Child.cs", StringComparison.Ordinal)).Code;

        // Parent(Id <principalStoreTypes>) and Child(Id int, ParentId <dependentStoreTypes>) with a foreign key between them.
        // The columns are numbered if there is more than one.
        private static DatabaseModel BuildModelWithForeignKey(string[] principalStoreTypes, string[] dependentStoreTypes)
        {
            var dbModel = new DatabaseModel();
            var parentTable = new DatabaseTable { Database = dbModel, Name = "Parent" };
            var childTable = new DatabaseTable { Database = dbModel, Name = "Child" };

            var childIdColumn = new DatabaseColumn { Name = "Id", StoreType = "int", Table = childTable };
            childTable.Columns.Add(childIdColumn);
            childTable.PrimaryKey = new DatabasePrimaryKey { Table = childTable, Name = "PK_Child", Columns = { childIdColumn } };

            var foreignKey = new DatabaseForeignKey
            {
                Table = childTable,
                Name = "FK_Child_Parent",
                PrincipalTable = parentTable
            };
            parentTable.PrimaryKey = new DatabasePrimaryKey { Table = parentTable, Name = "PK_Parent" };

            for (var i = 0; i < principalStoreTypes.Length; i++)
            {
                var suffix = principalStoreTypes.Length == 1 ? "" : (i + 1).ToString();
                var principalColumn = new DatabaseColumn
                {
                    Name = "Id" + suffix,
                    StoreType = principalStoreTypes[i],
                    Table = parentTable
                };
                parentTable.Columns.Add(principalColumn);
                parentTable.PrimaryKey.Columns.Add(principalColumn);
                foreignKey.PrincipalColumns.Add(principalColumn);

                var dependentColumn = new DatabaseColumn
                {
                    Name = "ParentId" + suffix,
                    StoreType = dependentStoreTypes[i],
                    Table = childTable
                };
                childTable.Columns.Add(dependentColumn);
                foreignKey.Columns.Add(dependentColumn);
            }

            childTable.ForeignKeys.Add(foreignKey);
            dbModel.Tables.Add(parentTable);
            dbModel.Tables.Add(childTable);

            return dbModel;
        }

        [Fact]
        public Task IsUnicode_works()
            => TestAsync(
                modelBuilder =>
                {
                    modelBuilder.Entity("Entity").Property<string>("UnicodeColumn").IsUnicode();
                    modelBuilder.Entity("Entity").Property<string>("NonUnicodeColumn").IsUnicode(false);
                },
                new ModelCodeGenerationOptions(),
                code =>
                {
                    Assert.Contains("Property(e => e.UnicodeColumn).IsUnicode()", code.ContextFile.Code);
                    Assert.Contains("Property(e => e.NonUnicodeColumn).IsUnicode(false)", code.ContextFile.Code);
                },
                model =>
                {
                    var entity = model.FindEntityType("TestNamespace.Entity")!;
                    Assert.True(entity.GetProperty("UnicodeColumn").IsUnicode());
                    Assert.False(entity.GetProperty("NonUnicodeColumn").IsUnicode());
                });

        [Fact]
        public Task ComputedColumnSql_works_stored()
            => TestAsync(
                modelBuilder => modelBuilder.Entity("Entity").Property<string>("ComputedColumn")
                    .HasComputedColumnSql("1 + 2", stored: true),
                new ModelCodeGenerationOptions(),
                code => Assert.Contains(".HasComputedColumnSql(\"1 + 2\", true)", code.ContextFile.Code),
                model =>
                {
                    var entity = model.FindEntityType("TestNamespace.Entity")!;
                    Assert.True(entity.GetProperty("ComputedColumn").GetIsStored());
                });

        [Fact]
        public Task ComputedColumnSql_works_unspecified()
            => TestAsync(
                modelBuilder => modelBuilder.Entity("Entity").Property<string>("ComputedColumn").HasComputedColumnSql(),
                new ModelCodeGenerationOptions(),
                code => Assert.Contains(".HasComputedColumnSql()", code.ContextFile.Code),
                model =>
                {
                    var entity = model.FindEntityType("TestNamespace.Entity")!;
                    Assert.Empty(entity.GetProperty("ComputedColumn").GetComputedColumnSql()!);
                });

        [Fact]
        public Task DefaultValue_works_unspecified()
            => TestAsync(
                modelBuilder => modelBuilder.Entity("Entity").Property<string>("DefaultedColumn").HasDefaultValue(),
                new ModelCodeGenerationOptions(),
                code => Assert.Contains(".HasDefaultValue()", code.ContextFile.Code),
                model =>
                {
                    var entity = model.FindEntityType("TestNamespace.Entity")!;
                    Assert.Equal(DBNull.Value, entity.GetProperty("DefaultedColumn").GetDefaultValue());
                });

        [Fact]
        public Task DefaultValueSql_works_unspecified()
            => TestAsync(
                modelBuilder => modelBuilder.Entity("Entity").Property<string>("DefaultedColumn").HasDefaultValueSql(),
                new ModelCodeGenerationOptions(),
                code => Assert.Contains(".HasDefaultValueSql()", code.ContextFile.Code),
                model =>
                {
                    var entity = model.FindEntityType("TestNamespace.Entity")!;
                    Assert.Empty(entity.GetProperty("DefaultedColumn").GetDefaultValueSql()!);
                });

        [Fact]
        public Task Entity_with_indexes_and_use_data_annotations_false_always_generates_fluent_API()
            => TestAsync(
                modelBuilder => modelBuilder
                    .Entity(
                        "EntityWithIndexes",
                        x =>
                        {
                            x.Property<int>("Id");
                            x.Property<int>("A");
                            x.Property<int>("B");
                            x.Property<int>("C");
                            x.HasKey("Id");
                            x.HasIndex(["A", "B"], "IndexOnAAndB")
                                .IsUnique()
                                .IsDescending(false, true);
                            x.HasIndex(["B", "C"], "IndexOnBAndC")
                                .HasFilter("Filter SQL")
                                .HasAnnotation("AnnotationName", "AnnotationValue");
                        }),
                new ModelCodeGenerationOptions { UseDataAnnotations = false },
                code => AssertFileContents(
                    $$"""
using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;

namespace TestNamespace;

public partial class TestDbContext : DbContext
{
    public TestDbContext()
    {
    }

    public TestDbContext(DbContextOptions<TestDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<EntityWithIndexes> EntityWithIndexes { get; set; }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
#warning {{DesignStrings.SensitiveInformationWarning}}
        => optionsBuilder.UseSqlServer("Initial Catalog=TestDatabase");

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<EntityWithIndexes>(entity =>
        {
            entity.HasIndex(e => new { e.A, e.B }, "IndexOnAAndB")
                .IsUnique()
                .IsDescending(false, true);

            entity.HasIndex(e => new { e.B, e.C }, "IndexOnBAndC")
                .HasFilter("Filter SQL")
                .HasAnnotation("AnnotationName", "AnnotationValue");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
""",
                    code.ContextFile),
                model =>
                    Assert.Equal(2, model.FindEntityType("TestNamespace.EntityWithIndexes")!.GetIndexes().Count()));

        [Fact]
        public Task Index_filter_with_quotes_line_breaks_and_braces_is_escaped()
            => TestAsync(
                modelBuilder => modelBuilder
                    .Entity(
                        "EntityWithFilteredIndex",
                        x =>
                        {
                            x.Property<int>("Id");
                            x.Property<string>("A");
                            x.HasKey("Id");
                            x.HasIndex(["A"], "IndexOnA")
                                .IsUnique()
                                .HasFilter("\"A\" = 'a\"b' -- {c}\r\n AND A <> '{'");
                        }),
                new ModelCodeGenerationOptions { UseDataAnnotations = false },
                code => AssertFileContents(
                    $$"""
using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;

namespace TestNamespace;

public partial class TestDbContext : DbContext
{
    public TestDbContext()
    {
    }

    public TestDbContext(DbContextOptions<TestDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<EntityWithFilteredIndex> EntityWithFilteredIndex { get; set; }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
#warning {{DesignStrings.SensitiveInformationWarning}}
        => optionsBuilder.UseSqlServer("Initial Catalog=TestDatabase");

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<EntityWithFilteredIndex>(entity =>
        {
            entity.HasIndex(e => e.A, "IndexOnA")
                .IsUnique()
                .HasFilter("\"A\" = 'a\"b' -- {c}\r\n AND A <> '{'");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
""",
                    code.ContextFile),
                model =>
                    Assert.Equal(
                        "\"A\" = 'a\"b' -- {c}\r\n AND A <> '{'",
                        model.FindEntityType("TestNamespace.EntityWithFilteredIndex")!.GetIndexes().Single().GetFilter()));

        [Fact]
        public Task Entity_with_indexes_and_use_data_annotations_true_generates_fluent_API_only_for_indexes_with_annotations()
            => TestAsync(
                modelBuilder => modelBuilder
                    .Entity(
                        "EntityWithIndexes",
                        x =>
                        {
                            x.Property<int>("Id");
                            x.Property<int>("A");
                            x.Property<int>("B");
                            x.Property<int>("C");
                            x.HasKey("Id");
                            x.HasIndex(["A", "B"], "IndexOnAAndB")
                                .IsUnique()
                                .IsDescending(false, true);
                            x.HasIndex(["B", "C"], "IndexOnBAndC")
                                .HasFilter("Filter SQL")
                                .HasAnnotation("AnnotationName", "AnnotationValue");
                        }),
                new ModelCodeGenerationOptions { UseDataAnnotations = true },
                code => AssertFileContents(
                    $$"""
using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;

namespace TestNamespace;

public partial class TestDbContext : DbContext
{
    public TestDbContext()
    {
    }

    public TestDbContext(DbContextOptions<TestDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<EntityWithIndexes> EntityWithIndexes { get; set; }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
#warning {{DesignStrings.SensitiveInformationWarning}}
        => optionsBuilder.UseSqlServer("Initial Catalog=TestDatabase");

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<EntityWithIndexes>(entity =>
        {
            entity.HasIndex(e => new { e.B, e.C }, "IndexOnBAndC")
                .HasFilter("Filter SQL")
                .HasAnnotation("AnnotationName", "AnnotationValue");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
""",
                    code.ContextFile),
                model =>
                    Assert.Equal(2, model.FindEntityType("TestNamespace.EntityWithIndexes")!.GetIndexes().Count()));

        [Fact]
        public Task Indexes_with_descending()
            => TestAsync(
                modelBuilder => modelBuilder
                    .Entity(
                        "EntityWithIndexes",
                        x =>
                        {
                            x.Property<int>("Id");
                            x.Property<int>("X");
                            x.Property<int>("Y");
                            x.Property<int>("Z");
                            x.HasKey("Id");
                            x.HasIndex(["X", "Y", "Z"], "IX_unspecified");
                            x.HasIndex(["X", "Y", "Z"], "IX_empty")
                                .IsDescending();
                            x.HasIndex(["X", "Y", "Z"], "IX_all_ascending")
                                .IsDescending(false, false, false);
                            x.HasIndex(["X", "Y", "Z"], "IX_all_descending")
                                .IsDescending(true, true, true);
                            x.HasIndex(["X", "Y", "Z"], "IX_mixed")
                                .IsDescending(false, true, false);
                        }),
                new ModelCodeGenerationOptions { UseDataAnnotations = false },
                code => AssertFileContents(
                    $$"""
using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;

namespace TestNamespace;

public partial class TestDbContext : DbContext
{
    public TestDbContext()
    {
    }

    public TestDbContext(DbContextOptions<TestDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<EntityWithIndexes> EntityWithIndexes { get; set; }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
#warning {{DesignStrings.SensitiveInformationWarning}}
        => optionsBuilder.UseSqlServer("Initial Catalog=TestDatabase");

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<EntityWithIndexes>(entity =>
        {
            entity.HasIndex(e => new { e.X, e.Y, e.Z }, "IX_all_ascending");

            entity.HasIndex(e => new { e.X, e.Y, e.Z }, "IX_all_descending").IsDescending();

            entity.HasIndex(e => new { e.X, e.Y, e.Z }, "IX_empty").IsDescending();

            entity.HasIndex(e => new { e.X, e.Y, e.Z }, "IX_mixed").IsDescending(false, true, false);

            entity.HasIndex(e => new { e.X, e.Y, e.Z }, "IX_unspecified");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
""",
                    code.ContextFile),
                model =>
                {
                    var entityType = model.FindEntityType("TestNamespace.EntityWithIndexes")!;
                    Assert.Equal(5, entityType.GetIndexes().Count());

                    var unspecifiedIndex = Assert.Single(entityType.GetIndexes(), i => i.Name == "IX_unspecified");
                    Assert.Null(unspecifiedIndex.IsDescending);

                    var emptyIndex = Assert.Single(entityType.GetIndexes(), i => i.Name == "IX_empty");
                    Assert.Equal([], emptyIndex.IsDescending);

                    var allAscendingIndex = Assert.Single(entityType.GetIndexes(), i => i.Name == "IX_all_ascending");
                    Assert.Null(allAscendingIndex.IsDescending);

                    var allDescendingIndex = Assert.Single(entityType.GetIndexes(), i => i.Name == "IX_all_descending");
                    Assert.Equal([], allDescendingIndex.IsDescending);

                    var mixedIndex = Assert.Single(entityType.GetIndexes(), i => i.Name == "IX_mixed");
                    Assert.Equal([false, true, false], mixedIndex.IsDescending);
                });

        [Theory]
        [InlineData(false, false)]
        [InlineData(false, true)]
        [InlineData(true, false)]
        [InlineData(true, true)]
        public Task Unconstrained_foreign_key(bool unique, bool useDataAnnotations)
            => TestAsync(
                modelBuilder =>
                {
                    modelBuilder.Entity("PrincipalEntity").Property<int>("Id");
                    var dependent = modelBuilder.Entity("DependentEntity");
                    dependent.Property<int>("Id");
                    dependent.Property<int>("PrincipalId");

                    if (unique)
                    {
                        dependent.HasOne("PrincipalEntity", "Principal").WithOne("Dependent")
                            .HasForeignKey("DependentEntity", "PrincipalId")
                            .IsConstrained(false);
                    }
                    else
                    {
                        dependent.HasOne("PrincipalEntity", "Principal").WithMany("Dependents")
                            .HasForeignKey("PrincipalId")
                            .IsConstrained(false);
                    }
                },
                new ModelCodeGenerationOptions { UseDataAnnotations = useDataAnnotations },
                code => Assert.Contains(".IsConstrained(false)", code.ContextFile.Code),
                model =>
                {
                    var foreignKey = Assert.Single(model.FindEntityType("TestNamespace.DependentEntity")!.GetForeignKeys());
                    Assert.False(foreignKey.IsConstrained);
                    Assert.True(foreignKey.IsRequired);
                    Assert.Equal(unique, foreignKey.IsUnique);
                });

        [Fact]
        public Task Unconstrained_many_to_many_foreign_key()
            => TestAsync(
                modelBuilder =>
                {
                    modelBuilder.Entity("Blog").Property<int>("Id");
                    modelBuilder.Entity("Post", b =>
                    {
                        b.Property<int>("Id");
                        b.HasMany("Blog", "Blogs").WithMany("Posts")
                            .UsingEntity(
                                "PostBlog",
                                r => r.HasOne("Blog", null).WithMany().HasForeignKey("BlogId").IsConstrained(false),
                                l => l.HasOne("Post", null).WithMany().HasForeignKey("PostId"));
                    });
                },
                new ModelCodeGenerationOptions(),
                code => Assert.Contains(".IsConstrained(false)", code.ContextFile.Code),
                model =>
                {
                    var joinEntityType = model.FindEntityType("PostBlog")!;
                    var foreignKeys = joinEntityType.GetForeignKeys().OrderBy(fk => fk.PrincipalEntityType.Name, StringComparer.Ordinal);
                    Assert.Collection(
                        foreignKeys,
                        fk => Assert.False(fk.IsConstrained),
                        fk => Assert.True(fk.IsConstrained));
                    Assert.All(foreignKeys, fk => Assert.Single(fk.GetReferencingSkipNavigations()));
                });

        [Fact]
        public Task Many_to_many_foreign_key_deferrability_uses_fluent_api()
            => TestAsync(
                modelBuilder =>
                {
                    modelBuilder.Entity("Blog").Property<int>("Id");
                    modelBuilder.Entity("Post", b =>
                    {
                        b.Property<int>("Id");
                        b.HasMany("Blog", "Blogs").WithMany("Posts")
                            .UsingEntity(
                                "PostBlog",
                                r => r.HasOne("Blog", null).WithMany().HasForeignKey("BlogId")
                                    .HasDeferrability(ConstraintDeferrability.InitiallyDeferred),
                                l => l.HasOne("Post", null).WithMany().HasForeignKey("PostId"));
                    });
                },
                new ModelCodeGenerationOptions(),
                code => Assert.Contains(".HasDeferrability(ConstraintDeferrability.InitiallyDeferred)", code.ContextFile.Code),
                // The SQL Server provider used to build the model doesn't support deferrable constraints
                assertModel: null);

        [Fact]
        public Task Entity_lambda_uses_correct_identifiers()
            => TestAsync(
                modelBuilder =>
                {
                    modelBuilder.Entity(
                        "PrincipalEntity", b =>
                        {
                            b.Property<int>("Id");
                            b.Property<int>("PrincipalId");
                            b.Property<int>("AlternateId");
                            b.HasKey("AlternateId");
                        });
                    modelBuilder.Entity(
                        "DependentEntity", b =>
                        {
                            b.Property<int>("Id");
                            b.Property<int>("DependentId");
                            b.HasOne("PrincipalEntity", "NavigationToPrincipal")
                                .WithOne("NavigationToDependent")
                                .HasForeignKey("DependentEntity", "DependentId")
                                .HasPrincipalKey("PrincipalEntity", "PrincipalId");
                        });
                },
                new ModelCodeGenerationOptions { UseDataAnnotations = false },
                code => AssertFileContents(
                    $$"""
using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;

namespace TestNamespace;

public partial class TestDbContext : DbContext
{
    public TestDbContext()
    {
    }

    public TestDbContext(DbContextOptions<TestDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<DependentEntity> DependentEntity { get; set; }

    public virtual DbSet<PrincipalEntity> PrincipalEntity { get; set; }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
#warning {{DesignStrings.SensitiveInformationWarning}}
        => optionsBuilder.UseSqlServer("Initial Catalog=TestDatabase");

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<DependentEntity>(entity =>
        {
            entity.HasIndex(e => e.DependentId, "IX_DependentEntity_DependentId").IsUnique();

            entity.HasOne(d => d.NavigationToPrincipal).WithOne(p => p.NavigationToDependent)
                .HasPrincipalKey<PrincipalEntity>(p => p.PrincipalId)
                .HasForeignKey<DependentEntity>(d => d.DependentId);
        });

        modelBuilder.Entity<PrincipalEntity>(entity =>
        {
            entity.HasKey(e => e.AlternateId);
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
""",
                    code.ContextFile),
                model => { });

        [Fact]
        public Task Column_type_is_not_scaffolded_as_annotation()
            => TestAsync(
                modelBuilder => modelBuilder
                    .Entity(
                        "Employee",
                        x =>
                        {
                            x.Property<int>("Id");
                            x.Property<DateTime>("HireDate").HasColumnType("date").HasColumnName("hiring_date");
                        }),
                new ModelCodeGenerationOptions { UseDataAnnotations = false },
                code => AssertFileContents(
                    $$"""
using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;

namespace TestNamespace;

public partial class TestDbContext : DbContext
{
    public TestDbContext()
    {
    }

    public TestDbContext(DbContextOptions<TestDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<Employee> Employee { get; set; }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
#warning {{DesignStrings.SensitiveInformationWarning}}
        => optionsBuilder.UseSqlServer("Initial Catalog=TestDatabase");

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Employee>(entity =>
        {
            entity.Property(e => e.HireDate)
                .HasColumnType("date")
                .HasColumnName("hiring_date");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
""",
                    code.ContextFile),
                model =>
                    Assert.Equal("date", model.FindEntityType("TestNamespace.Employee")!.GetProperty("HireDate").GetConfiguredColumnType()));

        [Fact]
        public Task Is_fixed_length_annotation_should_be_scaffolded_without_optional_parameter()
            => TestAsync(
                modelBuilder => modelBuilder
                    .Entity(
                        "Employee",
                        x =>
                        {
                            x.Property<int>("Id");
                            x.Property<string>("Name").HasMaxLength(5).IsFixedLength();
                        }),
                new ModelCodeGenerationOptions { UseDataAnnotations = false },
                code => Assert.Contains(".IsFixedLength()", code.ContextFile.Code),
                model =>
                    Assert.True(model.FindEntityType("TestNamespace.Employee")!.GetProperty("Name").IsFixedLength()));

        [Fact]
        public Task Global_namespace_works()
            => TestAsync(
                modelBuilder => modelBuilder.Entity("MyEntity"),
                new ModelCodeGenerationOptions { ModelNamespace = string.Empty },
                code =>
                {
                    AssertFileContents(
                        $$"""
using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;

public partial class TestDbContext : DbContext
{
    public TestDbContext()
    {
    }

    public TestDbContext(DbContextOptions<TestDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<MyEntity> MyEntity { get; set; }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
#warning {{DesignStrings.SensitiveInformationWarning}}
        => optionsBuilder.UseSqlServer("Initial Catalog=TestDatabase");

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<MyEntity>(entity =>
        {
            entity.HasNoKey();
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
""",
                        code.ContextFile);

                    Assert.DoesNotContain("namespace ", Assert.Single(code.AdditionalFiles).Code);
                },
                model => Assert.NotNull(model.FindEntityType("MyEntity")));

        [Fact]
        public Task Global_namespace_works_just_context()
            => TestAsync(
                modelBuilder => modelBuilder.Entity("MyEntity"),
                new ModelCodeGenerationOptions { ModelNamespace = "TestNamespace", ContextNamespace = string.Empty },
                code =>
                {
                    Assert.Contains("using TestNamespace;", code.ContextFile.Code);
                    Assert.DoesNotContain("namespace ", code.ContextFile.Code);
                    Assert.Contains("namespace TestNamespace", Assert.Single(code.AdditionalFiles).Code);
                },
                model => Assert.NotNull(model.FindEntityType("TestNamespace.MyEntity")));

        [Fact]
        public Task Global_namespace_works_just_model()
            => TestAsync(
                modelBuilder => modelBuilder.Entity("MyEntity"),
                new ModelCodeGenerationOptions { ModelNamespace = string.Empty, ContextNamespace = "TestNamespace" },
                code =>
                {
                    Assert.Contains("namespace TestNamespace", code.ContextFile.Code);
                    Assert.DoesNotContain("namespace ", Assert.Single(code.AdditionalFiles).Code);
                },
                model => Assert.NotNull(model.FindEntityType("MyEntity")));

        [Fact]
        public Task Fluent_calls_in_custom_namespaces_work()
            => TestAsync(
                modelBuilder => TestModelBuilderExtensions.TestFluentApiCall(modelBuilder),
                new ModelCodeGenerationOptions { SuppressOnConfiguring = true },
                code =>
                {
                    AssertFileContents(
                        """
using System;
using System.Collections.Generic;
using CustomTestNamespace;
using Microsoft.EntityFrameworkCore;

namespace TestNamespace;

public partial class TestDbContext : DbContext
{
    public TestDbContext(DbContextOptions<TestDbContext> options)
        : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.TestFluentApiCall();

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
""",
                        code.ContextFile);

                    Assert.Empty(code.AdditionalFiles);
                },
                model => Assert.Empty(model.GetEntityTypes()),
                skipBuild: true);

        [Fact]
        public Task Temporal_table_works()
            => TestAsync(
                modelBuilder => modelBuilder.Entity(
                    "Customer", e =>
                    {
                        e.Property<int>("Id");
                        e.Property<string>("Name");
                        e.HasKey("Id");
                        e.ToTable(tb => tb.IsTemporal());
                    }),
                new ModelCodeGenerationOptions { UseDataAnnotations = false },
                code => AssertFileContents(
                    $$"""
using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;

namespace TestNamespace;

public partial class TestDbContext : DbContext
{
    public TestDbContext()
    {
    }

    public TestDbContext(DbContextOptions<TestDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<Customer> Customer { get; set; }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
#warning {{DesignStrings.SensitiveInformationWarning}}
        => optionsBuilder.UseSqlServer("Initial Catalog=TestDatabase");

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Customer>(entity =>
        {
            entity.ToTable(tb => tb.IsTemporal(ttb =>
                    {
                        ttb.UseHistoryTable("CustomerHistory");
                        ttb
                            .HasPeriodStart("PeriodStart")
                            .HasColumnName("PeriodStart");
                        ttb
                            .HasPeriodEnd("PeriodEnd")
                            .HasColumnName("PeriodEnd");
                    }));
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
""",
                    code.ContextFile),
                model =>
                {
                    var entityType = model.FindEntityType("TestNamespace.Customer")!;
                    Assert.True(entityType.IsTemporal());
                    Assert.Equal("PeriodStart", entityType.GetPeriodStartPropertyName());
                    Assert.Equal("PeriodEnd", entityType.GetPeriodEndPropertyName());
                });

        [Fact]
        public Task Sequences_work()
            => TestAsync(
                modelBuilder => modelBuilder.HasSequence<int>("EvenNumbers", "dbo")
                    .StartsAt(2)
                    .IncrementsBy(2)
                    .HasMin(2)
                    .HasMax(100)
                    .IsCyclic(),
                new ModelCodeGenerationOptions(),
                code => AssertContains(
                    """
.HasSequence<int>("EvenNumbers", "dbo")
            .StartsAt(2L)
            .IncrementsBy(2)
            .HasMin(2L)
            .HasMax(100L)
            .IsCyclic();
""",
                    code.ContextFile.Code),
                model =>
                {
                    var sequence = model.FindSequence("EvenNumbers", "dbo");
                    Assert.NotNull(sequence);

                    Assert.Equal(typeof(int), sequence.Type);
                    Assert.Equal(2, sequence.StartValue);
                    Assert.Equal(2, sequence.IncrementBy);
                    Assert.Equal(2, sequence.MinValue);
                    Assert.Equal(100, sequence.MaxValue);
                    Assert.True(sequence.IsCyclic);
                });

        [Fact]
        public Task Trigger_works()
            => TestAsync(
                modelBuilder => modelBuilder
                    .Entity(
                        "Employee",
                        x =>
                        {
                            x.Property<int>("Id");
                            x.ToTable(tb =>
                            {
                                tb.HasTrigger("Trigger1");
                                tb.HasTrigger("Trigger2");
                            });
                        }),
                new ModelCodeGenerationOptions { UseDataAnnotations = false },
                code => AssertFileContents(
                    $$"""
using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;

namespace TestNamespace;

public partial class TestDbContext : DbContext
{
    public TestDbContext()
    {
    }

    public TestDbContext(DbContextOptions<TestDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<Employee> Employee { get; set; }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
#warning {{DesignStrings.SensitiveInformationWarning}}
        => optionsBuilder.UseSqlServer("Initial Catalog=TestDatabase");

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Employee>(entity =>
        {
            entity
                .ToTable(tb =>
                {
                    tb.HasTrigger("Trigger1");
                    tb.HasTrigger("Trigger2");
                })
                .HasAnnotation("SqlServer:UseSqlOutputClause", false);
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
""",
                    code.ContextFile),
                model =>
                {
                    var entityType = model.FindEntityType("TestNamespace.Employee")!;
                    var triggers = entityType.GetDeclaredTriggers();

                    Assert.Collection(
                        triggers,
                        t => Assert.Equal("Trigger1", t.GetDatabaseName()),
                        t => Assert.Equal("Trigger2", t.GetDatabaseName()));
                });

        [Fact]
        public Task ValueGenerationStrategy_works_when_none()
            => TestAsync(
                modelBuilder => modelBuilder.Entity(
                    "Channel",
                    x => x.Property<int>("Id")
                        .Metadata.SetValueGenerationStrategy(SqlServerValueGenerationStrategy.None)),
                new ModelCodeGenerationOptions(),
                code => AssertFileContents(
                    $$"""
using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace TestNamespace;

public partial class TestDbContext : DbContext
{
    public TestDbContext()
    {
    }

    public TestDbContext(DbContextOptions<TestDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<Channel> Channel { get; set; }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
#warning {{DesignStrings.SensitiveInformationWarning}}
        => optionsBuilder.UseSqlServer("Initial Catalog=TestDatabase");

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Channel>(entity =>
        {
            entity.Property(e => e.Id).HasAnnotation("SqlServer:ValueGenerationStrategy", SqlServerValueGenerationStrategy.None);
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
""",
                    code.ContextFile),
                model =>
                {
                    var entityType = Assert.Single(model.GetEntityTypes());
                    var property = Assert.Single(entityType.GetProperties());
                    Assert.Equal(SqlServerValueGenerationStrategy.None, SqlServerPropertyExtensions.GetValueGenerationStrategy(property));
                });

        [Theory, InlineData(false), InlineData(true)]
        public Task ColumnOrder_is_ignored(bool useDataAnnotations)
            => TestAsync(
                modelBuilder => modelBuilder.Entity("Entity").Property<string>("Property").HasColumnOrder(1),
                new ModelCodeGenerationOptions { UseDataAnnotations = useDataAnnotations },
                code =>
                {
                    Assert.DoesNotContain(".HasColumnOrder(1)", code.ContextFile.Code);
                    Assert.DoesNotContain("[Column(Order = 1)]", code.AdditionalFiles[0].Code);
                },
                model =>
                {
                    var entity = model.FindEntityType("TestNamespace.Entity")!;
                    Assert.Null(entity.GetProperty("Property").GetColumnOrder());
                });

        protected override IServiceCollection AddModelServices(IServiceCollection services)
            => services.Replace(ServiceDescriptor.Singleton<IRelationalAnnotationProvider, TestModelAnnotationProvider>());

        protected override IServiceCollection AddScaffoldingServices(IServiceCollection services)
            => services.Replace(ServiceDescriptor.Singleton<IAnnotationCodeGenerator, TestModelAnnotationCodeGenerator>());

        private class TestModelAnnotationProvider(RelationalAnnotationProviderDependencies dependencies)
            : SqlServerAnnotationProvider(dependencies)
        {
            public override IEnumerable<IAnnotation> For(IRelationalModel model, bool designTime)
            {
                foreach (var annotation in base.For(model, designTime))
                {
                    yield return annotation;
                }

                if (model["Test:TestModelAnnotation"] is string annotationValue)
                {
                    yield return new Annotation("Test:TestModelAnnotation", annotationValue);
                }
            }
        }

        private class TestModelAnnotationCodeGenerator(AnnotationCodeGeneratorDependencies dependencies)
            : SqlServerAnnotationCodeGenerator(dependencies)
        {
            private static readonly MethodInfo _testFluentApiCallMethodInfo
                = typeof(TestModelBuilderExtensions).GetRuntimeMethod(
                    nameof(TestModelBuilderExtensions.TestFluentApiCall), [typeof(ModelBuilder)])!;

            protected override MethodCallCodeFragment? GenerateFluentApi(IModel model, IAnnotation annotation)
                => annotation.Name switch
                {
                    "Test:TestModelAnnotation" => new MethodCallCodeFragment(_testFluentApiCallMethodInfo),
                    _ => base.GenerateFluentApi(model, annotation)
                };
        }

        private class TestCodeGeneratorPlugin : ProviderCodeGeneratorPlugin
        {
            private static readonly MethodInfo _setProviderOptionMethodInfo
                = typeof(TestCodeGeneratorPlugin).GetRuntimeMethod(
                    nameof(SetProviderOption), [typeof(SqlServerDbContextOptionsBuilder)])!;

            private static readonly MethodInfo _setContextOptionMethodInfo
                = typeof(TestCodeGeneratorPlugin).GetRuntimeMethod(
                    nameof(SetContextOption), [typeof(DbContextOptionsBuilder)])!;

            public override MethodCallCodeFragment GenerateProviderOptions()
                => new(_setProviderOptionMethodInfo);

            public override MethodCallCodeFragment GenerateContextOptions()
                => new(_setContextOptionMethodInfo);

            public static SqlServerDbContextOptionsBuilder SetProviderOption(SqlServerDbContextOptionsBuilder optionsBuilder)
                => throw new NotSupportedException();

            public static SqlServerDbContextOptionsBuilder SetContextOption(DbContextOptionsBuilder optionsBuilder)
                => throw new NotSupportedException();
        }
    }
}

namespace CustomTestNamespace
{
    internal static class TestModelBuilderExtensions
    {
        public static ModelBuilder TestFluentApiCall(ModelBuilder modelBuilder)
        {
            modelBuilder.Model.SetAnnotation("Test:TestModelAnnotation", "foo");

            return modelBuilder;
        }
    }
}
