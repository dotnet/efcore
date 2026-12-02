// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore;

public class ComplexForeignKeyInMemoryTest
{
    [Fact]
    public void Setting_base_type_preserves_composite_foreign_key_using_nested_complex_properties()
    {
        using var context = new TestContext();

        var derivedType = context.Model.FindEntityType(typeof(Derived))!;
        var link = derivedType.FindComplexProperty(nameof(Base.Link))!.ComplexType;
        var foreignKey = Assert.Single(derivedType.GetForeignKeys());

        Assert.Collection(
            foreignKey.Properties,
            property => Assert.Same(link.FindProperty(nameof(Link.Value)), property),
            property => Assert.Same(
                link.FindComplexProperty(nameof(Link.Inner))!.ComplexType.FindProperty(nameof(Inner.Value)),
                property));
        Assert.All(foreignKey.Properties, property => Assert.False(property.IsShadowProperty()));
    }

    [Fact]
    public void Setting_base_type_restores_sibling_complex_properties_before_composite_foreign_key()
    {
        using var context = new TestContext();

        var derivedType = context.Model.FindEntityType(typeof(SiblingDerived))!;
        var a = derivedType.FindComplexProperty(nameof(SiblingBase.A))!.ComplexType;
        var b = derivedType.FindComplexProperty(nameof(SiblingBase.B))!.ComplexType;
        var foreignKey = Assert.Single(derivedType.GetForeignKeys());

        Assert.Collection(
            foreignKey.Properties,
            property => Assert.Same(a.FindProperty(nameof(A.Value)), property),
            property => Assert.Same(
                b.FindComplexProperty(nameof(B.Inner))!.ComplexType.FindProperty(nameof(Inner.Value)),
                property));
        Assert.All(foreignKey.Properties, property => Assert.False(property.IsShadowProperty()));
    }

    private class TestContext : DbContext
    {
        public TestContext()
            : base(new DbContextOptionsBuilder().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options)
        {
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Principal>().HasKey(e => new { e.Id, e.OtherId });

            modelBuilder.Entity<Base>(builder =>
            {
                builder.HasKey(e => e.Id);
                builder.ComplexProperty(
                    e => e.Link,
                    complexPropertyBuilder => complexPropertyBuilder.Ignore(e => e.Inner));
            });

            var derivedBuilder = modelBuilder.Entity<Derived>();
            derivedBuilder.HasBaseType((Type?)null);
            derivedBuilder.ComplexProperty(
                e => e.Link,
                complexPropertyBuilder => complexPropertyBuilder.ComplexProperty(e => e.Inner));
            derivedBuilder.HasOne<Principal>()
                .WithMany()
                .HasForeignKey("Link.Value", "Link.Inner.Value")
                .HasPrincipalKey(e => new { e.Id, e.OtherId });
            derivedBuilder.HasBaseType(typeof(Base));

            modelBuilder.Entity<SiblingBase>(builder =>
            {
                builder.HasKey(e => e.Id);
                builder.ComplexProperty(e => e.A);
                builder.ComplexProperty(e => e.B, complexPropertyBuilder => complexPropertyBuilder.Ignore(e => e.Inner));
            });

            var siblingDerivedBuilder = modelBuilder.Entity<SiblingDerived>();
            siblingDerivedBuilder.HasBaseType((Type?)null);
            siblingDerivedBuilder.ComplexProperty(e => e.A);
            siblingDerivedBuilder.ComplexProperty(
                e => e.B,
                complexPropertyBuilder => complexPropertyBuilder.ComplexProperty(e => e.Inner));
            siblingDerivedBuilder.HasOne<Principal>()
                .WithMany()
                .HasForeignKey("A.Value", "B.Inner.Value")
                .HasPrincipalKey(e => new { e.Id, e.OtherId });
            siblingDerivedBuilder.HasBaseType(typeof(SiblingBase));
        }
    }

    private class Principal
    {
        public int Id { get; set; }
        public int OtherId { get; set; }
    }

    private class Base
    {
        public int Id { get; set; }
        public Link Link { get; set; } = null!;
    }

    private class Derived : Base
    {
        public new Link Link { get; set; } = null!;
    }

    private class Link
    {
        public int? Value { get; set; }
        public Inner Inner { get; set; } = null!;
    }

    private class Inner
    {
        public int? Value { get; set; }
    }

    private class SiblingBase
    {
        public int Id { get; set; }
        public A A { get; set; } = null!;
        public B B { get; set; } = null!;
    }

    private class SiblingDerived : SiblingBase
    {
        public new A A { get; set; } = null!;
        public new B B { get; set; } = null!;
    }

    private class A
    {
        public int? Value { get; set; }
    }

    private class B
    {
        public Inner Inner { get; set; } = null!;
    }
}
