// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Metadata.Builders;

public class SqliteBuilderExtensionsTest
{
    [Fact]
    public void Can_set_srid()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder
            .Entity<Customer>()
            .Property(e => e.Geometry)
            .HasSrid(1);

        var property = modelBuilder
            .Entity<Customer>()
            .Property(e => e.Geometry)
            .Metadata;

        Assert.Equal(1, property.GetSrid());
    }

    [Fact]
    public void Can_set_srid_non_generic()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder
            .Entity<Customer>()
            .Property<string>("Geometry")
            .HasSrid(1);

        var property = modelBuilder
            .Entity<Customer>()
            .Property<string>("Geometry")
            .Metadata;

        Assert.Equal(1, property.GetSrid());
    }

    [Fact]
    public void Can_set_srid_convention()
    {
        var modelBuilder = ((IConventionModel)CreateConventionModelBuilder().Model).Builder;

        modelBuilder
            .Entity(typeof(Customer))!
            .Property(typeof(string), "Geometry")!
            .HasSrid(1);

        var property = modelBuilder
            .Entity(typeof(Customer))!
            .Property(typeof(string), "Geometry")!
            .Metadata;

        Assert.Equal(1, property.GetSrid());
    }

    #region UseSqlReturningClause

    [Fact]
    public void Can_set_UseSqlReturningClause()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<Customer>();
        var entityType = modelBuilder.Model.FindEntityType(typeof(Customer))!;

        Assert.True(entityType.IsSqlReturningClauseUsed());

        modelBuilder
            .Entity<Customer>()
            .ToTable(tb => tb.UseSqlReturningClause(false));

        Assert.False(entityType.IsSqlReturningClauseUsed());

        modelBuilder
            .Entity<Customer>()
            .ToTable(tb => tb.UseSqlReturningClause());

        Assert.True(entityType.IsSqlReturningClauseUsed());
    }

    [Fact]
    public void Can_set_UseSqlReturningClause_with_table_name_and_one_table()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder
            .Entity<Customer>()
            .ToTable("foo");
        var entityType = modelBuilder.Model.FindEntityType(typeof(Customer))!;
        var tableIdentifier = StoreObjectIdentifier.Table("foo");

        Assert.True(entityType.IsSqlReturningClauseUsed(tableIdentifier));
        Assert.True(entityType.IsSqlReturningClauseUsed());

        modelBuilder
            .Entity<Customer>()
            .ToTable("foo", tb => tb.UseSqlReturningClause(false));

        Assert.False(entityType.IsSqlReturningClauseUsed(tableIdentifier));
        Assert.False(entityType.IsSqlReturningClauseUsed());

        modelBuilder
            .Entity<Customer>()
            .ToTable("foo", tb => tb.UseSqlReturningClause());

        Assert.True(entityType.IsSqlReturningClauseUsed(tableIdentifier));
        Assert.True(entityType.IsSqlReturningClauseUsed());
    }

    [Fact]
    public void Can_set_UseSqlReturningClause_with_table_name_and_two_tables()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder
            .Entity<Customer>()
            .ToTable("foo")
            .SplitToTable("bar", tb => tb.Property(c => c.Geometry));

        var entityType = modelBuilder.Model.FindEntityType(typeof(Customer))!;
        var fooTableIdentifier = StoreObjectIdentifier.Table("foo");
        var barTableIdentifier = StoreObjectIdentifier.Table("bar");

        Assert.True(entityType.IsSqlReturningClauseUsed(fooTableIdentifier));
        Assert.True(entityType.IsSqlReturningClauseUsed(barTableIdentifier));
        Assert.True(entityType.IsSqlReturningClauseUsed());

        modelBuilder
            .Entity<Customer>()
            .SplitToTable("bar", tb => tb.UseSqlReturningClause(false));

        Assert.False(entityType.IsSqlReturningClauseUsed(barTableIdentifier));
        Assert.True(entityType.IsSqlReturningClauseUsed(fooTableIdentifier));
        Assert.True(entityType.IsSqlReturningClauseUsed());

        modelBuilder
            .Entity<Customer>()
            .SplitToTable("bar", tb => tb.UseSqlReturningClause());

        Assert.True(entityType.IsSqlReturningClauseUsed(barTableIdentifier));
        Assert.True(entityType.IsSqlReturningClauseUsed(fooTableIdentifier));
        Assert.True(entityType.IsSqlReturningClauseUsed());
    }

    [Fact]
    public void Can_set_UseSqlReturningClause_non_generic()
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity(typeof(Customer));
        var entityType = modelBuilder.Model.FindEntityType(typeof(Customer))!;

        Assert.True(entityType.IsSqlReturningClauseUsed());

        modelBuilder
            .Entity(typeof(Customer))
            .ToTable(tb => tb.UseSqlReturningClause(false));

        Assert.False(entityType.IsSqlReturningClauseUsed());

        modelBuilder
            .Entity(typeof(Customer))
            .ToTable(tb => tb.UseSqlReturningClause());

        Assert.True(entityType.IsSqlReturningClauseUsed());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void IsSqlReturningClauseUsed_is_inherited_through_row_sharing_ownerships(bool leafUnconstrained, bool middleUnconstrained)
    {
        var modelBuilder = CreateConventionModelBuilder();

        modelBuilder.Entity<OwnershipRoot>(b =>
        {
            b.ToTable(tb => tb.UseSqlReturningClause(false));
            b.OwnsOne(
                r => r.Middle, middle =>
                {
                    middle.ToTable(tb => tb.UseSqlReturningClause(false));
                    middle.WithOwner().Metadata.IsConstrained = !middleUnconstrained;
                    middle.OwnsOne(m => m.Leaf, leaf => leaf.WithOwner().Metadata.IsConstrained = !leafUnconstrained);
                    middle.Navigation(m => m.Leaf).IsRequired();
                });
            b.Navigation(r => r.Middle).IsRequired();
        });

        var leafEntityType = modelBuilder.Model.FindEntityType(typeof(OwnershipRoot))!
            .FindNavigation(nameof(OwnershipRoot.Middle))!.TargetEntityType
            .FindNavigation(nameof(OwnershipMiddle.Leaf))!.TargetEntityType;
        var table = StoreObjectIdentifier.Table(nameof(OwnershipRoot));

        Assert.True(leafEntityType.FindOwnership()!.IsRowInternal(table));
        Assert.False(leafEntityType.IsSqlReturningClauseUsed());
    }

    #endregion UseSqlReturningClause

    protected virtual ModelBuilder CreateConventionModelBuilder()
        => SqliteTestHelpers.Instance.CreateConventionBuilder();

    private class Customer
    {
        public int Id { get; set; }
        public string? Geometry { get; set; }
    }

    private class OwnershipRoot
    {
        public int Id { get; set; }
        public OwnershipMiddle Middle { get; set; } = null!;
    }

    private class OwnershipMiddle
    {
        public string? Name { get; set; }
        public OwnershipLeaf Leaf { get; set; } = null!;
    }

    private class OwnershipLeaf
    {
        public string? Value { get; set; }
    }
}
