// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Design;

public class AnnotationCodeGeneratorTest
{
    [Fact]
    public void IsTableExcludedFromMigrations_false_is_handled_by_convention()
    {
        var modelBuilder = CreateModelBuilder();
        modelBuilder.Entity("foo").ToTable("foo");
        var entityType = modelBuilder.Model.GetEntityTypes().Single();

        var annotations = entityType.GetAnnotations().ToDictionary(a => a.Name, a => a);
        CreateGenerator().RemoveAnnotationsHandledByConventions((IEntityType)entityType, annotations);

        Assert.DoesNotContain(RelationalAnnotationNames.IsTableExcludedFromMigrations, annotations.Keys);
    }

    [Fact]
    public void GenerateFluentApi_IModel_works_with_collation()
    {
        var modelBuilder = CreateModelBuilder();
        modelBuilder.UseCollation("foo");
        var annotations = modelBuilder.Model.GetAnnotations().ToDictionary(a => a.Name, a => a);
        var result = CreateGenerator().GenerateFluentApiCalls((IModel)modelBuilder.Model, annotations).Single();

        Assert.Equal("UseCollation", result.Method);
        Assert.Equal("foo", Assert.Single(result.Arguments));
    }

    [Fact]
    public void GenerateFluentApi_IProperty_works_with_collation()
    {
        var modelBuilder = CreateModelBuilder();
        modelBuilder.Entity("Blog", x => x.Property<string>("Name").UseCollation("foo"));
        var property = modelBuilder.Model.FindEntityType("Blog")!.FindProperty("Name")!;

        var annotations = property.GetAnnotations().ToDictionary(a => a.Name, a => a);
        var result = CreateGenerator().GenerateFluentApiCalls((IProperty)property, annotations).Single();

        Assert.Equal("UseCollation", result.Method);
        Assert.Equal("foo", Assert.Single(result.Arguments));
    }

    [Fact]
    public void IsForeignKeyExcludedFromMigrations_false_is_handled_by_convention()
    {
        var modelBuilder = CreateModelBuilder();
        modelBuilder.Entity(
            "Blog", x =>
            {
                x.Property<int>("Id");
                x.Property<int>("ParentId");
                x.HasOne("Blog").WithMany().HasForeignKey("ParentId");
            });
        var foreignKey = modelBuilder.Model.FindEntityType("Blog")!.GetForeignKeys().Single();

        var annotations = foreignKey.GetAnnotations().ToDictionary(a => a.Name, a => a);
        CreateGenerator().RemoveAnnotationsHandledByConventions((IForeignKey)foreignKey, annotations);

        Assert.DoesNotContain(RelationalAnnotationNames.IsForeignKeyExcludedFromMigrations, annotations.Keys);
    }

    [Fact]
    public void GenerateFluentApi_IForeignKey_works_with_ExcludeForeignKeyFromMigrations()
    {
        var modelBuilder = CreateModelBuilder();
        modelBuilder.Entity(
            "Blog", x =>
            {
                x.Property<int>("Id");
                x.Property<int>("ParentId");
                x.HasOne("Blog").WithMany().HasForeignKey("ParentId").ExcludeForeignKeyFromMigrations();
            });
        var foreignKey = modelBuilder.Model.FindEntityType("Blog")!.GetForeignKeys().Single();

        var annotations = foreignKey.GetAnnotations().ToDictionary(a => a.Name, a => a);
        var result = CreateGenerator().GenerateFluentApiCalls((IForeignKey)foreignKey, annotations).Single();

        Assert.Equal("ExcludeForeignKeyFromMigrations", result.Method);
        Assert.Equal(true, Assert.Single(result.Arguments));
    }

    [Fact]
    public void GenerateFluentApi_IForeignKey_works_with_HasDeferrability()
    {
        var modelBuilder = CreateModelBuilder();
        modelBuilder.Entity(
            "Blog", x =>
            {
                x.Property<int>("Id");
                x.Property<int>("ParentId");
                x.HasOne("Blog").WithMany().HasForeignKey("ParentId")
                    .HasDeferrability(ConstraintDeferrability.InitiallyDeferred);
            });
        var foreignKey = modelBuilder.Model.FindEntityType("Blog")!.GetForeignKeys().Single();

        var annotations = foreignKey.GetAnnotations().ToDictionary(a => a.Name, a => a);
        var result = CreateGenerator().GenerateFluentApiCalls((IForeignKey)foreignKey, annotations).Single();

        Assert.Equal("HasDeferrability", result.Method);
        Assert.Equal(ConstraintDeferrability.InitiallyDeferred, Assert.Single(result.Arguments));
    }

    [Fact]
    public void GenerateFluentApi_IForeignKey_works_with_OnUpdate()
    {
        var modelBuilder = CreateModelBuilder();
        modelBuilder.Entity(
            "Blog", x =>
            {
                x.Property<int>("Id");
                x.Property<int>("ParentId");
                x.HasOne("Blog").WithMany().HasForeignKey("ParentId")
                    .OnUpdate(ReferentialAction.Cascade);
            });
        var foreignKey = modelBuilder.Model.FindEntityType("Blog")!.GetForeignKeys().Single();

        var annotations = foreignKey.GetAnnotations().ToDictionary(a => a.Name, a => a);
        var result = CreateGenerator().GenerateFluentApiCalls((IForeignKey)foreignKey, annotations).Single();

        Assert.Equal("OnUpdate", result.Method);
        Assert.Equal(ReferentialAction.Cascade, Assert.Single(result.Arguments));
        Assert.Empty(annotations);
    }

    private ModelBuilder CreateModelBuilder()
        => FakeRelationalTestHelpers.Instance.CreateConventionBuilder();

    private AnnotationCodeGenerator CreateGenerator()
        => new(
            new AnnotationCodeGeneratorDependencies(
                new TestRelationalTypeMappingSource(
                    TestServiceFactory.Instance.Create<TypeMappingSourceDependencies>(),
                    TestServiceFactory.Instance.Create<RelationalTypeMappingSourceDependencies>())));
}
