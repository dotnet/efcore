// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using Microsoft.EntityFrameworkCore.Metadata.Internal;

namespace Microsoft.EntityFrameworkCore.Metadata.Conventions;

public class RelationalForeignKeyIndexConventionTest
{
    [Fact]
    public void Removing_relationship_removes_unused_conventional_index()
    {
        var modelBuilder = CreateConventionalModelBuilder();
        modelBuilder.Ignore(typeof(SpecialOrder), ConfigurationSource.Explicit);
        var principalEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit)!;
        var derivedPrincipalEntityBuilder = modelBuilder.Entity(typeof(SpecialCustomer), ConfigurationSource.Explicit)!;
        var dependentEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit)!;

        var relationshipBuilder = dependentEntityBuilder.HasRelationship(
            principalEntityBuilder.Metadata,
            [dependentEntityBuilder.Property(Order.CustomerIdProperty, ConfigurationSource.Convention)!.Metadata],
            ConfigurationSource.DataAnnotation)!;
        Assert.NotNull(relationshipBuilder);

        var relationshipBuilder2 = dependentEntityBuilder.HasRelationship(
            derivedPrincipalEntityBuilder.Metadata,
            [dependentEntityBuilder.Property(Order.CustomerIdProperty, ConfigurationSource.Convention)!.Metadata],
            ConfigurationSource.DataAnnotation)!;
        Assert.NotNull(relationshipBuilder2);
        Assert.NotSame(relationshipBuilder, relationshipBuilder2);
        Assert.Single(dependentEntityBuilder.Metadata.GetIndexes());

        Assert.NotNull(
            dependentEntityBuilder.HasNoRelationship(relationshipBuilder.Metadata, ConfigurationSource.DataAnnotation));

        Assert.Single(dependentEntityBuilder.Metadata.GetIndexes());
        Assert.Single(dependentEntityBuilder.Metadata.GetForeignKeys());

        Assert.NotNull(
            dependentEntityBuilder.HasNoRelationship(relationshipBuilder2.Metadata, ConfigurationSource.DataAnnotation));

        Assert.Empty(dependentEntityBuilder.Metadata.GetIndexes());
        Assert.Empty(dependentEntityBuilder.Metadata.GetForeignKeys());
    }

    [Fact]
    public void Removing_relationship_does_not_remove_conventional_index_if_in_use()
    {
        var modelBuilder = CreateConventionalModelBuilder();
        var principalEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit)!;
        var dependentEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit)!;

        var relationshipBuilder = dependentEntityBuilder.HasRelationship(
            principalEntityBuilder.Metadata,
            [dependentEntityBuilder.Property(Order.CustomerIdProperty, ConfigurationSource.Convention)!.Metadata],
            ConfigurationSource.Convention)!;
        Assert.NotNull(relationshipBuilder);
        dependentEntityBuilder.HasIndex([Order.CustomerIdProperty], ConfigurationSource.Explicit);

        Assert.NotNull(dependentEntityBuilder.HasNoRelationship(relationshipBuilder.Metadata, ConfigurationSource.DataAnnotation));

        Assert.Single(dependentEntityBuilder.Metadata.GetIndexes());
        Assert.Equal(Order.CustomerIdProperty.Name, dependentEntityBuilder.Metadata.GetIndexes().First().Properties.First().Name);
        Assert.Empty(dependentEntityBuilder.Metadata.GetForeignKeys());
    }

    // The filter that SQL Server adds excludes the rows where PeriodId is null, which a lookup on PeriodId doesn't need.
    [Fact]
    public void Filter_added_by_SQL_Server_convention_still_covers_foreign_key_index_if_only_foreign_key_columns_are_nullable()
    {
        var modelBuilder = SqlServerTestHelpers.Instance.CreateConventionBuilder();
        modelBuilder.Entity<FilteredIndexInvoice>().HasOne(i => i.Period).WithMany().HasForeignKey(i => i.PeriodId);
        modelBuilder.Entity<FilteredIndexInvoice>().HasIndex(i => new { i.PeriodId, i.RequiredId }).IsUnique();

        var index = Assert.Single(modelBuilder.Model.FindEntityType(typeof(FilteredIndexInvoice))!.GetIndexes());
        Assert.Equal("[PeriodId] IS NOT NULL", index.GetFilter());
        Assert.Equal(["PeriodId", "RequiredId"], index.Properties.Select(p => p.Name));
    }

    // Without the SQL Server filter, the unique index would allow only one row with a null PeriodId.
    [Theory, InlineData(false), InlineData(true)]
    public void SQL_Server_filter_is_restored_after_another_convention_filter_is_removed_from_the_foreign_key_index(bool delayed)
    {
        var modelBuilder = SqlServerTestHelpers.Instance.CreateConventionBuilder();
        modelBuilder.Entity<FilteredIndexInvoice>().HasOne(i => i.Period).WithOne()
            .HasForeignKey<FilteredIndexInvoice>(i => i.PeriodId);
        var index = (IConventionIndex)Assert.Single(
            modelBuilder.Model.FindEntityType(typeof(FilteredIndexInvoice))!.GetIndexes());

        using (delayed ? ((Model)modelBuilder.Model).DelayConventions() : null)
        {
            index.Builder.HasFilter("[RequiredId] > 0");
        }

        var finalIndex = Assert.Single(
            modelBuilder.FinalizeModel().FindEntityType(typeof(FilteredIndexInvoice))!.GetIndexes());
        Assert.True(finalIndex.IsUnique);
        Assert.Equal("[PeriodId] IS NOT NULL", finalIndex.GetFilter());
    }

    // The index on PeriodId alone is only needed while the other filter is on the composite index.
    [Fact]
    public void Restored_SQL_Server_filter_leaves_no_extra_foreign_key_index()
    {
        var modelBuilder = SqlServerTestHelpers.Instance.CreateConventionBuilder();
        modelBuilder.Entity<FilteredIndexPeriod>().Property<int>("Year");
        modelBuilder.Entity<FilteredIndexInvoice>().HasOne(i => i.Period).WithOne()
            .HasForeignKey<FilteredIndexInvoice>("PeriodId", "RequiredId")
            .HasPrincipalKey<FilteredIndexPeriod>("Id", "Year");
        modelBuilder.Entity<FilteredIndexInvoice>().HasOne<FilteredIndexPeriod>().WithMany().HasForeignKey(i => i.PeriodId);

        var index = (IConventionIndex)Assert.Single(
            modelBuilder.Model.FindEntityType(typeof(FilteredIndexInvoice))!.GetIndexes());

        index.Builder.HasFilter("[RequiredId] > 0");

        var finalIndex = Assert.Single(
            modelBuilder.FinalizeModel().FindEntityType(typeof(FilteredIndexInvoice))!.GetIndexes());
        Assert.Equal(["PeriodId", "RequiredId"], finalIndex.Properties.Select(p => p.Name));
        Assert.Equal("[PeriodId] IS NOT NULL", finalIndex.GetFilter());
    }

    [Fact]
    public void Explicit_null_filter_is_not_replaced_by_the_SQL_Server_filter_on_the_foreign_key_index()
    {
        var modelBuilder = SqlServerTestHelpers.Instance.CreateConventionBuilder();
        modelBuilder.Entity<FilteredIndexInvoice>().HasOne(i => i.Period).WithOne()
            .HasForeignKey<FilteredIndexInvoice>(i => i.PeriodId);
        modelBuilder.Entity<FilteredIndexInvoice>().HasIndex(i => i.PeriodId).HasFilter(null);

        var index = Assert.Single(
            modelBuilder.FinalizeModel().FindEntityType(typeof(FilteredIndexInvoice))!.GetIndexes());
        Assert.True(index.IsUnique);
        Assert.Null(index.GetFilter());
    }

    [Fact]
    public void Explicit_filter_with_the_same_value_as_the_SQL_Server_convention_filter_covers_foreign_key_index()
    {
        var modelBuilder = SqlServerTestHelpers.Instance.CreateConventionBuilder();
        modelBuilder.Entity<FilteredIndexInvoice>().HasOne(i => i.Period).WithMany().HasForeignKey(i => i.PeriodId);
        modelBuilder.Entity<FilteredIndexInvoice>().HasIndex(i => new { i.PeriodId, i.RequiredId }).IsUnique()
            .HasFilter("[PeriodId] IS NOT NULL");

        var model = modelBuilder.FinalizeModel();

        Assert.Single(model.FindEntityType(typeof(FilteredIndexInvoice))!.GetIndexes());
    }

    [Fact]
    public void Filter_with_the_same_value_as_the_SQL_Server_convention_filter_does_not_cover_foreign_key_index_if_not_unique()
    {
        var modelBuilder = SqlServerTestHelpers.Instance.CreateConventionBuilder();
        modelBuilder.Entity<FilteredIndexInvoice>().HasOne(i => i.Period).WithMany().HasForeignKey(i => i.PeriodId);
        modelBuilder.Entity<FilteredIndexInvoice>().HasIndex(i => new { i.PeriodId, i.RequiredId })
            .HasFilter("[PeriodId] IS NOT NULL");

        var model = modelBuilder.FinalizeModel();

        Assert.Equal(2, model.FindEntityType(typeof(FilteredIndexInvoice))!.GetIndexes().Count());
    }

    [Fact]
    public void Required_property_of_derived_type_with_nullable_column_makes_the_convention_filtered_index_partial()
    {
        var modelBuilder = SqlServerTestHelpers.Instance.CreateConventionBuilder();
        modelBuilder.Entity<FilteredIndexBase>();
        modelBuilder.Entity<FilteredIndexDerived>().HasOne(i => i.Period).WithMany().HasForeignKey(i => i.PeriodId);
        modelBuilder.Entity<FilteredIndexDerived>().HasIndex(i => new { i.PeriodId, i.RequiredId }).IsUnique();

        var model = modelBuilder.FinalizeModel();

        var entityType = model.FindEntityType(typeof(FilteredIndexDerived))!;
        Assert.Equal(2, entityType.GetIndexes().Count());
        Assert.Equal(
            "[PeriodId] IS NOT NULL AND [RequiredId] IS NOT NULL",
            Assert.Single(entityType.GetIndexes(), i => i.Properties.Count == 2).GetFilter());
    }

    // The filter that SQL Server adds also excludes the rows where CompanyId is null, which a lookup on PeriodId needs.
    [Fact]
    public void Filter_added_by_SQL_Server_convention_to_unique_index_does_not_cover_foreign_key_index_if_another_column_is_nullable()
    {
        var modelBuilder = SqlServerTestHelpers.Instance.CreateConventionBuilder();
        modelBuilder.Entity<FilteredIndexInvoice>().HasOne(i => i.Period).WithMany().HasForeignKey(i => i.PeriodId);
        modelBuilder.Entity<FilteredIndexInvoice>().HasIndex(i => new { i.PeriodId, i.CompanyId }).IsUnique();

        var indexes = modelBuilder.Model.FindEntityType(typeof(FilteredIndexInvoice))!.GetIndexes().ToList();
        Assert.Equal(2, indexes.Count);

        var foreignKeyIndex = Assert.Single(indexes, i => i.Properties.Count == 1);
        Assert.Equal(["PeriodId"], foreignKeyIndex.Properties.Select(p => p.Name));

        var compositeIndex = Assert.Single(indexes, i => i.Properties.Count == 2);
        Assert.Equal("[PeriodId] IS NOT NULL AND [CompanyId] IS NOT NULL", compositeIndex.GetFilter());
    }

    // Making CompanyId required regenerates the convention filter without it. The remaining filter doesn't exclude any rows that
    // a lookup on PeriodId needs.
    [Fact]
    public void Making_the_other_nullable_column_required_makes_the_convention_filtered_index_cover_the_foreign_key_index()
    {
        var modelBuilder = SqlServerTestHelpers.Instance.CreateConventionBuilder();
        modelBuilder.Entity<FilteredIndexInvoice>().HasOne(i => i.Period).WithMany().HasForeignKey(i => i.PeriodId);
        modelBuilder.Entity<FilteredIndexInvoice>().HasIndex(i => new { i.PeriodId, i.CompanyId }).IsUnique();

        Assert.Equal(2, modelBuilder.Model.FindEntityType(typeof(FilteredIndexInvoice))!.GetIndexes().Count());

        modelBuilder.Entity<FilteredIndexInvoice>().Property(i => i.CompanyId).IsRequired();

        var model = modelBuilder.FinalizeModel();

        var index = Assert.Single(model.FindEntityType(typeof(FilteredIndexInvoice))!.GetIndexes());
        Assert.Equal(["PeriodId", "CompanyId"], index.Properties.Select(p => p.Name));
        Assert.Equal("[PeriodId] IS NOT NULL", index.GetFilter());
    }

    // The filter of a SQL Server index is returned from the database, and so scaffolded, with parentheses around it.
    [Fact]
    public void Scaffolded_form_of_the_SQL_Server_convention_filter_covers_foreign_key_index_if_only_foreign_key_columns_are_nullable()
    {
        var modelBuilder = SqlServerTestHelpers.Instance.CreateConventionBuilder();
        modelBuilder.Entity<FilteredIndexInvoice>().HasOne(i => i.Period).WithMany().HasForeignKey(i => i.PeriodId);
        modelBuilder.Entity<FilteredIndexInvoice>().HasIndex(i => new { i.PeriodId, i.RequiredId }).IsUnique()
            .HasFilter("([PeriodId] IS NOT NULL)");

        var model = modelBuilder.FinalizeModel();

        Assert.Single(model.FindEntityType(typeof(FilteredIndexInvoice))!.GetIndexes());
    }

    [Fact]
    public void Scaffolded_form_of_the_SQL_Server_convention_filter_does_not_cover_foreign_key_index_if_another_column_is_nullable()
    {
        var modelBuilder = SqlServerTestHelpers.Instance.CreateConventionBuilder();
        modelBuilder.Entity<FilteredIndexInvoice>().HasOne(i => i.Period).WithMany().HasForeignKey(i => i.PeriodId);
        modelBuilder.Entity<FilteredIndexInvoice>().HasIndex(i => new { i.PeriodId, i.CompanyId }).IsUnique()
            .HasFilter("([PeriodId] IS NOT NULL AND [CompanyId] IS NOT NULL)");

        var model = modelBuilder.FinalizeModel();

        Assert.Equal(2, model.FindEntityType(typeof(FilteredIndexInvoice))!.GetIndexes().Count());
    }

    [Fact]
    public void Making_the_other_column_nullable_after_configuring_the_index_creates_the_foreign_key_index()
    {
        var modelBuilder = SqlServerTestHelpers.Instance.CreateConventionBuilder();
        modelBuilder.Entity<FilteredIndexInvoice>().HasOne(i => i.Period).WithMany().HasForeignKey(i => i.PeriodId);
        modelBuilder.Entity<FilteredIndexInvoice>().Property(i => i.CompanyId).IsRequired();
        modelBuilder.Entity<FilteredIndexInvoice>().HasIndex(i => new { i.PeriodId, i.CompanyId }).IsUnique();

        var entityType = modelBuilder.Model.FindEntityType(typeof(FilteredIndexInvoice))!;
        var index = Assert.Single(entityType.GetIndexes());
        Assert.Equal("[PeriodId] IS NOT NULL", index.GetFilter());

        modelBuilder.Entity<FilteredIndexInvoice>().Property(i => i.CompanyId).IsRequired(false);

        var model = modelBuilder.FinalizeModel();

        Assert.Equal(2, model.FindEntityType(typeof(FilteredIndexInvoice))!.GetIndexes().Count());
    }

    [Fact(Skip = "Issue #40013")]
    public void Removing_the_convention_stops_the_filter_added_by_SQL_Server_convention_from_creating_foreign_key_indexes()
    {
        var modelBuilder = SqlServerTestHelpers.Instance.CreateConventionBuilder(
            configureConventions: c => c.Conventions.Remove<ForeignKeyIndexConvention>());
        modelBuilder.Entity<FilteredIndexInvoice>().HasOne(i => i.Period).WithMany().HasForeignKey(i => i.PeriodId);
        modelBuilder.Entity<FilteredIndexInvoice>().HasIndex(i => new { i.PeriodId, i.CompanyId }).IsUnique();

        var model = modelBuilder.FinalizeModel();

        var index = Assert.Single(model.FindEntityType(typeof(FilteredIndexInvoice))!.GetIndexes());
        Assert.Equal(["PeriodId", "CompanyId"], index.Properties.Select(p => p.Name));
    }

    // What `dotnet ef dbcontext scaffold` generates for the index that migrations create for an optional one-to-one relationship.
    [Fact]
    public void Named_explicitly_filtered_unique_index_on_the_foreign_key_columns_is_not_duplicated_and_keeps_its_name()
    {
        var modelBuilder = SqlServerTestHelpers.Instance.CreateConventionBuilder();
        modelBuilder.Entity<FilteredIndexInvoice>()
            .HasIndex(i => i.PeriodId, "IX_FilteredIndexInvoice_PeriodId").IsUnique().HasFilter("([PeriodId] IS NOT NULL)");
        modelBuilder.Entity<FilteredIndexInvoice>().HasOne(i => i.Period).WithOne().HasForeignKey<FilteredIndexInvoice>(i => i.PeriodId);

        var model = modelBuilder.FinalizeModel();

        var index = Assert.Single(model.FindEntityType(typeof(FilteredIndexInvoice))!.GetIndexes());
        Assert.Equal("IX_FilteredIndexInvoice_PeriodId", index.GetDatabaseName());
        Assert.Equal("([PeriodId] IS NOT NULL)", index.GetFilter());
    }

    // The filter excludes rows that a lookup on PeriodId needs, so the index isn't the foreign key's index even though it has the same
    // columns. The model can hold both because one of them is named.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Named_index_on_the_foreign_key_columns_with_a_filter_that_excludes_other_rows_does_not_cover_foreign_key_index(
        bool filterFirst)
    {
        var modelBuilder = SqlServerTestHelpers.Instance.CreateConventionBuilder();
        if (filterFirst)
        {
            modelBuilder.Entity<FilteredIndexInvoice>().HasIndex(i => i.PeriodId, "IX_Active").HasFilter("[CompanyId] > 0");
            modelBuilder.Entity<FilteredIndexInvoice>().HasOne(i => i.Period).WithMany().HasForeignKey(i => i.PeriodId);
        }
        else
        {
            modelBuilder.Entity<FilteredIndexInvoice>().HasOne(i => i.Period).WithMany().HasForeignKey(i => i.PeriodId);
            modelBuilder.Entity<FilteredIndexInvoice>().HasIndex(i => i.PeriodId, "IX_Active").HasFilter("[CompanyId] > 0");
        }

        var model = modelBuilder.FinalizeModel();

        var indexes = model.FindEntityType(typeof(FilteredIndexInvoice))!.GetIndexes().ToList();
        Assert.Equal(2, indexes.Count);
        Assert.Equal("[CompanyId] > 0", Assert.Single(indexes, i => i.Name == "IX_Active").GetFilter());
        var foreignKeyIndex = Assert.Single(indexes, i => i.Name == null);
        Assert.Null(foreignKeyIndex.GetFilter());
        Assert.NotEqual("IX_Active", foreignKeyIndex.GetDatabaseName());
    }

    // A filter that only excludes the rows where the foreign key is null doesn't exclude any that a lookup needs.
    [Theory]
    [InlineData("[PeriodId] IS NOT NULL")]
    [InlineData("([PeriodId] IS NOT NULL)")]
    public void Named_unique_index_on_the_foreign_key_columns_that_only_excludes_null_foreign_keys_is_the_foreign_key_index(
        string filter)
    {
        var modelBuilder = SqlServerTestHelpers.Instance.CreateConventionBuilder();
        modelBuilder.Entity<FilteredIndexInvoice>().HasIndex(i => i.PeriodId, "IX_Named").IsUnique().HasFilter(filter);
        modelBuilder.Entity<FilteredIndexInvoice>().HasOne(i => i.Period).WithOne().HasForeignKey<FilteredIndexInvoice>(i => i.PeriodId);

        var model = modelBuilder.FinalizeModel();

        var index = Assert.Single(model.FindEntityType(typeof(FilteredIndexInvoice))!.GetIndexes());
        Assert.Equal("IX_Named", index.GetDatabaseName());
    }

    // While the named index is unique, its convention filter only excludes null foreign keys, so it is the foreign key's index.
    [Fact]
    public void Unique_foreign_key_gets_its_own_index_when_the_named_index_that_covered_it_becomes_non_unique()
    {
        var modelBuilder = SqlServerTestHelpers.Instance.CreateConventionBuilder();
        var indexBuilder = modelBuilder.Entity<FilteredIndexInvoice>().HasIndex(i => i.PeriodId, "IX_Named").IsUnique();
        modelBuilder.Entity<FilteredIndexInvoice>().HasOne(i => i.Period).WithOne().HasForeignKey<FilteredIndexInvoice>(i => i.PeriodId);

        Assert.Equal("IX_Named", Assert.Single(modelBuilder.Model.FindEntityType(typeof(FilteredIndexInvoice))!.GetIndexes()).Name);

        indexBuilder.IsUnique(false);

        var model = modelBuilder.FinalizeModel();

        var indexes = model.FindEntityType(typeof(FilteredIndexInvoice))!.GetIndexes().ToList();
        Assert.Equal(2, indexes.Count);
        var named = Assert.Single(indexes, i => i.Name == "IX_Named");
        Assert.False(named.IsUnique);
        Assert.Null(named.GetFilter());
        var foreignKeyIndex = Assert.Single(indexes, i => i.Name == null);
        Assert.True(foreignKeyIndex.IsUnique);
        Assert.Equal("[PeriodId] IS NOT NULL", foreignKeyIndex.GetFilter());
    }

    [Fact]
    public void Filter_explicitly_set_on_unique_index_does_not_cover_foreign_key_index()
    {
        var modelBuilder = SqlServerTestHelpers.Instance.CreateConventionBuilder();
        modelBuilder.Entity<FilteredIndexInvoice>().HasOne(i => i.Period).WithMany().HasForeignKey(i => i.PeriodId);
        modelBuilder.Entity<FilteredIndexInvoice>().HasIndex(i => new { i.PeriodId, i.CompanyId }).IsUnique().HasFilter("[CompanyId] > 0");

        var indexes = modelBuilder.Model.FindEntityType(typeof(FilteredIndexInvoice))!.GetIndexes();

        Assert.Equal([["PeriodId"], ["PeriodId", "CompanyId"]], indexes.Select(i => i.Properties.Select(p => p.Name).ToArray()));
    }

    private class FilteredIndexPeriod
    {
        public int Id { get; set; }
    }

    private class FilteredIndexBase
    {
        public int Id { get; set; }
        public int? PeriodId { get; set; }
    }

    private class FilteredIndexDerived : FilteredIndexBase
    {
        public int RequiredId { get; set; }
        public FilteredIndexPeriod? Period { get; set; }
    }

    private class FilteredIndexInvoice
    {
        public int Id { get; set; }
        public int? PeriodId { get; set; }
        public int? CompanyId { get; set; }
        public int RequiredId { get; set; }
        public FilteredIndexPeriod? Period { get; set; }
    }

    private static TestLogger<DbLoggerCategory.Model, TestLoggingDefinitions> CreateTestLogger()
        => new() { EnabledFor = LogLevel.Warning };

    private InternalModelBuilder CreateModelBuilder(Model? model = null)
        => new(model ?? new Model());

    private InternalModelBuilder CreateConventionalModelBuilder()
        => (InternalModelBuilder)SqlServerTestHelpers.Instance.CreateConventionBuilder().GetInfrastructure();

    public enum MemberType
    {
        Property,
        ComplexProperty,
        ServiceProperty,
        Navigation,
        SkipNavigation
    }

    private class Order
    {
        public static readonly PropertyInfo IdProperty = typeof(Order).GetProperty(nameof(Id))!;
        public static readonly PropertyInfo CustomerIdProperty = typeof(Order).GetProperty(nameof(CustomerId))!;
        public static readonly PropertyInfo CustomerUniqueProperty = typeof(Order).GetProperty(nameof(CustomerUnique))!;
        public static readonly PropertyInfo CustomerProperty = typeof(Order).GetProperty(nameof(Customer))!;
        public static readonly PropertyInfo ContextProperty = typeof(Order).GetProperty(nameof(Context))!;
        public static readonly PropertyInfo ProductsProperty = typeof(Order).GetProperty(nameof(Products))!;

        public int Id { get; set; }
        public int CustomerId { get; set; }
        public Guid? CustomerUnique { get; set; }
        public Customer Customer { get; set; } = null!;
        public DbContext Context { get; set; } = null!;
        public ICollection<Product> Products { get; set; } = null!;
    }

    private class SpecialOrder : Order, IEnumerable<Order>
    {
        public static readonly PropertyInfo SpecialtyProperty = typeof(SpecialOrder).GetProperty("Specialty")!;

        public IEnumerator<Order> GetEnumerator()
        {
            yield return this;
        }

        IEnumerator IEnumerable.GetEnumerator()
            => GetEnumerator();

        public string Specialty { get; set; } = null!;
    }

    private class ExtraSpecialOrder : SpecialOrder;

    private class BackOrder : Order;

    private class Customer
    {
        public static readonly PropertyInfo IdProperty = typeof(Customer).GetProperty(nameof(Id))!;
        public static readonly PropertyInfo UniqueProperty = typeof(Customer).GetProperty(nameof(Unique))!;
        public static readonly PropertyInfo OrdersProperty = typeof(Customer).GetProperty(nameof(Orders))!;
        public static readonly PropertyInfo NotCollectionOrdersProperty = typeof(Customer).GetProperty(nameof(NotCollectionOrders))!;
        public static readonly PropertyInfo SpecialOrdersProperty = typeof(Customer).GetProperty(nameof(SpecialOrders))!;

        public int Id { get; set; }
        public Guid Unique { get; set; }
        public ICollection<Order> Orders { get; set; } = null!;
        public Order NotCollectionOrders { get; set; } = null!;
        public ICollection<SpecialOrder> SpecialOrders { get; set; } = null!;
        internal SpecialCustomer SpecialCustomer { get; set; } = null!;
    }

    private class SpecialCustomer : Customer
    {
        internal Customer Customer { get; set; } = null!;
    }

    private class OrderProduct
    {
        public static readonly PropertyInfo OrderIdProperty = typeof(OrderProduct).GetProperty(nameof(OrderId))!;
        public static readonly PropertyInfo ProductIdProperty = typeof(OrderProduct).GetProperty(nameof(ProductId))!;

        public int OrderId { get; set; }
        public int ProductId { get; set; }
        public virtual Order Order { get; set; } = null!;
        public virtual Product Product { get; set; } = null!;
    }

    private class Product
    {
        public static readonly PropertyInfo IdProperty = typeof(Product).GetProperty(nameof(Id))!;

        public int Id { get; set; }

        public virtual ICollection<Order> Orders { get; set; } = null!;
    }

    private class SpecialProduct : Product;

    private class ExtraSpecialProduct : SpecialProduct;

    private class Splot
    {
        public static readonly PropertyInfo SplowedProperty = typeof(Splot).GetProperty("Splowed")!;

        public int? Splowed { get; set; }
    }

    private class Splow : Splot;

    private class Splod : Splow;

    private class IndexedClass
    {
        public static readonly string IndexerPropertyName = "Indexer";

        public object? this[string name]
        {
            get => null;
            set { }
        }
    }
}
