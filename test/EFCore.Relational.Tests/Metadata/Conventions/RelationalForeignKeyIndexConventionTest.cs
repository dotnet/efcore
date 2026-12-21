// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

// ReSharper disable ClassNeverInstantiated.Local
// ReSharper disable InconsistentNaming

namespace Microsoft.EntityFrameworkCore.Metadata.Conventions;

/// <summary>
///     Tests for how index filters affect the creation and removal of foreign key indexes. See #24237.
/// </summary>
public class RelationalForeignKeyIndexConventionTest
{
    [Fact]
    public void Unfiltered_index_covers_foreign_key_index()
    {
        var modelBuilder = CreateModelBuilder();
        modelBuilder.Entity<Invoice>().HasIndex(i => new { i.PeriodId, i.CompanyId });

        Assert.Equal(["PeriodId,CompanyId"], DescribeIndexes(modelBuilder));
    }

    [Fact]
    public void Filtered_index_does_not_cover_foreign_key_index()
    {
        var modelBuilder = CreateModelBuilder();
        modelBuilder.Entity<Invoice>().HasIndex(i => new { i.PeriodId, i.CompanyId }).HasFilter("x");

        Assert.Equal(["PeriodId", "PeriodId,CompanyId WHERE x"], DescribeIndexes(modelBuilder));
    }

    [Theory]
    [InlineData("Convention")]
    [InlineData("DataAnnotation")]
    [InlineData("Explicit")]
    public void Filtered_index_does_not_cover_foreign_key_index_whatever_set_the_filter(string source)
    {
        var modelBuilder = CreateModelBuilder();
        var indexBuilder = modelBuilder.Entity<Invoice>().HasIndex(i => new { i.PeriodId, i.CompanyId });
        var conventionBuilder = ((IConventionIndex)indexBuilder.Metadata).Builder;

        Assert.Equal(["PeriodId,CompanyId"], DescribeIndexes(modelBuilder));

        if (source == "Explicit")
        {
            indexBuilder.HasFilter("x");
        }
        else
        {
            conventionBuilder.HasFilter("x", fromDataAnnotation: source == "DataAnnotation");
        }

        Assert.Equal(["PeriodId", "PeriodId,CompanyId WHERE x"], DescribeIndexes(modelBuilder, finalize: true));
    }

    [Fact]
    public void Foreign_key_index_is_restored_when_filter_is_added_to_existing_index()
    {
        var modelBuilder = CreateModelBuilder();
        var indexBuilder = modelBuilder.Entity<Invoice>().HasIndex(i => new { i.PeriodId, i.CompanyId });

        Assert.Equal(["PeriodId,CompanyId"], DescribeIndexes(modelBuilder));

        indexBuilder.HasFilter("x");

        Assert.Equal(["PeriodId", "PeriodId,CompanyId WHERE x"], DescribeIndexes(modelBuilder));
    }

    [Fact]
    public void Foreign_key_index_is_removed_again_when_filter_is_removed()
    {
        var modelBuilder = CreateModelBuilder();
        var indexBuilder = modelBuilder.Entity<Invoice>().HasIndex(i => new { i.PeriodId, i.CompanyId }).HasFilter("x");

        indexBuilder.HasFilter(null);

        Assert.Equal(["PeriodId,CompanyId"], DescribeIndexes(modelBuilder));
    }

    [Fact]
    public void Filtered_index_declared_before_foreign_key_does_not_prevent_foreign_key_index()
    {
        var modelBuilder = FakeRelationalTestHelpers.Instance.CreateConventionBuilder();
        modelBuilder.Entity<Invoice>().HasIndex(i => new { i.PeriodId, i.CompanyId }).HasFilter("x");
        modelBuilder.Entity<Invoice>().HasOne(i => i.Period).WithMany().HasForeignKey(i => i.PeriodId);

        Assert.Equal(["PeriodId", "PeriodId,CompanyId WHERE x"], DescribeIndexes(modelBuilder));
    }

    [Fact]
    public void Changing_the_filter_value_does_not_duplicate_the_foreign_key_index()
    {
        var modelBuilder = CreateModelBuilder();
        var indexBuilder = modelBuilder.Entity<Invoice>().HasIndex(i => new { i.PeriodId, i.CompanyId }).HasFilter("x");

        indexBuilder.HasFilter("y");

        Assert.Equal(["PeriodId", "PeriodId,CompanyId WHERE y"], DescribeIndexes(modelBuilder));
    }

    [Fact]
    public void Foreign_key_index_is_not_created_when_another_unfiltered_index_covers_it()
    {
        var modelBuilder = CreateModelBuilder();
        var indexBuilder = modelBuilder.Entity<Invoice>().HasIndex(i => new { i.PeriodId, i.CompanyId });
        modelBuilder.Entity<Invoice>().HasIndex(i => new { i.PeriodId, i.Id });

        indexBuilder.HasFilter("x");

        Assert.Equal(["PeriodId,CompanyId WHERE x", "PeriodId,Id"], DescribeIndexes(modelBuilder));
    }

    [Fact]
    public void Removing_filter_does_not_remove_explicitly_configured_foreign_key_index()
    {
        var modelBuilder = CreateModelBuilder();
        var indexBuilder = modelBuilder.Entity<Invoice>().HasIndex(i => new { i.PeriodId, i.CompanyId }).HasFilter("x");
        modelBuilder.Entity<Invoice>().HasIndex(i => i.PeriodId);

        indexBuilder.HasFilter(null);

        Assert.Equal(["PeriodId", "PeriodId,CompanyId"], DescribeIndexes(modelBuilder));
    }

    // An unnamed index on the same properties is the same index in the model, so there can't be a second one. The convention
    // removes the filter from it instead, if the filter's configuration source allows that.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Unnamed_filtered_index_on_exactly_the_foreign_key_columns_keeps_only_an_explicit_filter(bool filterFirst)
    {
        var modelBuilder = FakeRelationalTestHelpers.Instance.CreateConventionBuilder();
        if (filterFirst)
        {
            modelBuilder.Entity<Invoice>().HasIndex(i => i.PeriodId).HasFilter("x");
            modelBuilder.Entity<Invoice>().HasOne(i => i.Period).WithMany().HasForeignKey(i => i.PeriodId);
        }
        else
        {
            modelBuilder.Entity<Invoice>().HasOne(i => i.Period).WithMany().HasForeignKey(i => i.PeriodId);
            modelBuilder.Entity<Invoice>().HasIndex(i => i.PeriodId).HasFilter("x");
        }

        Assert.Equal(["PeriodId WHERE x"], DescribeIndexes(modelBuilder, finalize: true));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Filter_set_by_convention_is_removed_from_the_unnamed_index_on_exactly_the_foreign_key_columns(bool filterFirst)
    {
        var modelBuilder = FakeRelationalTestHelpers.Instance.CreateConventionBuilder();
        if (filterFirst)
        {
            ((IConventionIndex)modelBuilder.Entity<Invoice>().HasIndex(i => i.PeriodId).Metadata).Builder.HasFilter("x");
            modelBuilder.Entity<Invoice>().HasOne(i => i.Period).WithMany().HasForeignKey(i => i.PeriodId);
        }
        else
        {
            modelBuilder.Entity<Invoice>().HasOne(i => i.Period).WithMany().HasForeignKey(i => i.PeriodId);
            ((IConventionIndex)modelBuilder.Entity<Invoice>().HasIndex(i => i.PeriodId).Metadata).Builder.HasFilter("x");
        }

        Assert.Equal(["PeriodId"], DescribeIndexes(modelBuilder, finalize: true));
    }

    // The model can hold a named and an unnamed index on the same properties, so the foreign key gets its own index.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Named_filtered_index_on_exactly_the_foreign_key_columns_does_not_cover_the_foreign_key_index(bool filterFirst)
    {
        var modelBuilder = FakeRelationalTestHelpers.Instance.CreateConventionBuilder();
        if (filterFirst)
        {
            modelBuilder.Entity<Invoice>().HasIndex(["PeriodId"], "Named").HasFilter("x");
            modelBuilder.Entity<Invoice>().HasOne(i => i.Period).WithMany().HasForeignKey(i => i.PeriodId);
        }
        else
        {
            modelBuilder.Entity<Invoice>().HasOne(i => i.Period).WithMany().HasForeignKey(i => i.PeriodId);
            modelBuilder.Entity<Invoice>().HasIndex(["PeriodId"], "Named").HasFilter("x");
        }

        var indexes = modelBuilder.FinalizeModel().FindEntityType(typeof(Invoice))!.GetIndexes().ToList();
        Assert.Equal(2, indexes.Count);
        var filtered = Assert.Single(indexes, i => i.Name == "Named");
        Assert.Equal("x", filtered.GetFilter());
        var foreignKeyIndex = Assert.Single(indexes, i => i.Name == null);
        Assert.Null(foreignKeyIndex.GetFilter());
        Assert.Equal(["PeriodId"], foreignKeyIndex.Properties.Select(p => p.Name));
    }

    [Fact]
    public void Named_unique_filtered_index_on_exactly_the_unique_foreign_key_columns_does_not_cover_the_foreign_key_index()
    {
        var modelBuilder = FakeRelationalTestHelpers.Instance.CreateConventionBuilder();
        modelBuilder.Entity<Invoice>().HasOne(i => i.Period).WithOne().HasForeignKey<Invoice>(i => i.PeriodId);
        modelBuilder.Entity<Invoice>().HasIndex(["PeriodId"], "Named").IsUnique().HasFilter("x");

        var indexes = modelBuilder.Model.FindEntityType(typeof(Invoice))!.GetIndexes().ToList();
        Assert.Equal(2, indexes.Count);
        Assert.Equal("x", Assert.Single(indexes, i => i.Name == "Named").GetFilter());
        Assert.True(Assert.Single(indexes, i => i.Name == null).IsUnique);
    }

    [Fact]
    public void Removing_the_filter_of_a_named_index_on_exactly_the_foreign_key_columns_removes_the_foreign_key_index()
    {
        var modelBuilder = CreateModelBuilder();
        var indexBuilder = modelBuilder.Entity<Invoice>().HasIndex(["PeriodId"], "Named").HasFilter("x");

        Assert.Equal(2, modelBuilder.Model.FindEntityType(typeof(Invoice))!.GetIndexes().Count());

        indexBuilder.HasFilter(null);

        var index = Assert.Single(modelBuilder.Model.FindEntityType(typeof(Invoice))!.GetIndexes());
        Assert.Equal("Named", index.Name);
    }

    [Fact]
    public void Filtered_unique_index_does_not_cover_foreign_key_index_when_uniqueness_changes()
    {
        var modelBuilder = CreateModelBuilder();
        modelBuilder.Entity<Invoice>().HasIndex(i => new { i.PeriodId, i.CompanyId }).HasFilter("x").IsUnique();

        Assert.Equal(["PeriodId", "PeriodId,CompanyId WHERE x"], DescribeIndexes(modelBuilder));
    }

    [Fact]
    public void Foreign_key_index_covered_only_by_filtered_index_is_kept_when_foreign_key_becomes_non_unique()
    {
        var modelBuilder = FakeRelationalTestHelpers.Instance.CreateConventionBuilder();
        modelBuilder.Entity<Invoice>().HasOne(i => i.Period).WithOne().HasForeignKey<Invoice>(i => i.PeriodId);
        modelBuilder.Entity<Invoice>().HasIndex(i => new { i.PeriodId, i.CompanyId }).HasFilter("x");

        modelBuilder.Entity<Invoice>().HasOne(i => i.Period).WithMany().HasForeignKey(i => i.PeriodId);

        Assert.Equal(["PeriodId", "PeriodId,CompanyId WHERE x"], DescribeIndexes(modelBuilder));

        var entityType = modelBuilder.Model.FindEntityType(typeof(Invoice))!;
        Assert.False(entityType.FindIndex(entityType.FindProperty(nameof(Invoice.PeriodId))!)!.IsUnique);
    }

    [Fact]
    public void Foreign_key_index_is_removed_when_foreign_key_covered_by_a_composite_key_becomes_non_unique()
    {
        var modelBuilder = FakeRelationalTestHelpers.Instance.CreateConventionBuilder();
        modelBuilder.Entity<Invoice>().HasKey(i => new { i.PeriodId, i.Id });
        modelBuilder.Entity<Invoice>().HasOne(i => i.Period).WithOne().HasForeignKey<Invoice>(i => i.PeriodId);

        // The key doesn't make PeriodId unique, so the unique foreign key needs its own index.
        Assert.Equal(["PeriodId"], DescribeIndexes(modelBuilder));

        modelBuilder.Entity<Invoice>().HasOne(i => i.Period).WithMany().HasForeignKey(i => i.PeriodId);

        Assert.Empty(DescribeIndexes(modelBuilder, finalize: true));
    }

    [Fact]
    public void Removing_filtered_index_does_not_duplicate_foreign_key_index()
    {
        var modelBuilder = CreateModelBuilder();
        var index = modelBuilder.Entity<Invoice>().HasIndex(i => new { i.PeriodId, i.CompanyId }).HasFilter("x").Metadata;

        modelBuilder.Entity<Invoice>().Metadata.RemoveIndex(index);

        Assert.Equal(["PeriodId"], DescribeIndexes(modelBuilder));
    }

    [Fact]
    public void Removing_unfiltered_index_restores_foreign_key_index()
    {
        var modelBuilder = CreateModelBuilder();
        var index = modelBuilder.Entity<Invoice>().HasIndex(i => new { i.PeriodId, i.CompanyId }).Metadata;

        modelBuilder.Entity<Invoice>().Metadata.RemoveIndex(index);

        Assert.Equal(["PeriodId"], DescribeIndexes(modelBuilder));
    }

    [Fact]
    public void Filtered_index_on_base_type_does_not_cover_foreign_key_index_on_derived_type()
    {
        var modelBuilder = FakeRelationalTestHelpers.Instance.CreateConventionBuilder();
        modelBuilder.Entity<BaseInvoice>();
        modelBuilder.Entity<DerivedInvoice>().HasOne(i => i.Period).WithMany().HasForeignKey(i => i.PeriodId);
        var indexBuilder = modelBuilder.Entity<BaseInvoice>().HasIndex(i => new { i.PeriodId, i.CompanyId });

        Assert.Empty(DerivedIndexes(modelBuilder));

        indexBuilder.HasFilter("x");

        Assert.Equal(["PeriodId"], DerivedIndexes(modelBuilder));

        indexBuilder.HasFilter(null);

        Assert.Empty(DerivedIndexes(modelBuilder));
    }

    [Fact]
    public void Foreign_key_index_is_kept_when_base_type_with_covering_filtered_index_is_set()
    {
        var modelBuilder = FakeRelationalTestHelpers.Instance.CreateConventionBuilder();
        modelBuilder.Entity<BaseInvoice>().HasIndex(i => new { i.PeriodId, i.CompanyId }).HasFilter("x");
        modelBuilder.Entity<DerivedInvoice>().HasBaseType((Type?)null);
        modelBuilder.Entity<DerivedInvoice>().HasOne(i => i.Period).WithMany().HasForeignKey(i => i.PeriodId);

        Assert.Equal(["PeriodId"], DerivedIndexes(modelBuilder));

        modelBuilder.Entity<DerivedInvoice>().HasBaseType<BaseInvoice>();

        Assert.Equal(["PeriodId"], DerivedIndexes(modelBuilder));
    }

    [Fact(Skip = "Issue #40013")]
    public void Removing_the_convention_stops_filter_changes_from_creating_foreign_key_indexes()
    {
        var modelBuilder = FakeRelationalTestHelpers.Instance.CreateConventionBuilder(
            configureConventions: c => c.Conventions.Remove<ForeignKeyIndexConvention>());
        modelBuilder.Entity<Invoice>().HasOne(i => i.Period).WithMany().HasForeignKey(i => i.PeriodId);
        modelBuilder.Entity<Invoice>().HasIndex(i => new { i.PeriodId, i.CompanyId }).HasFilter("x");

        Assert.Equal(["PeriodId,CompanyId WHERE x"], DescribeIndexes(modelBuilder, finalize: true));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Foreign_key_index_on_inherited_properties_is_kept_only_if_the_new_base_type_index_is_filtered(bool filtered)
    {
        var modelBuilder = FakeRelationalTestHelpers.Instance.CreateConventionBuilder();
        modelBuilder.Entity<BaseInvoice>();
        var indexBuilder = modelBuilder.Entity<MiddleInvoice>().HasIndex(i => new { i.PeriodId, i.CompanyId });
        if (filtered)
        {
            indexBuilder.HasFilter("x");
        }

        modelBuilder.Entity<LeafInvoice>().HasBaseType<BaseInvoice>();
        modelBuilder.Entity<LeafInvoice>().HasOne(i => i.Period).WithMany().HasForeignKey(i => i.PeriodId);

        Assert.Equal(["PeriodId"], DeclaredIndexes<LeafInvoice>(modelBuilder));

        modelBuilder.Entity<LeafInvoice>().HasBaseType<MiddleInvoice>();

        Assert.Equal(filtered ? ["PeriodId"] : [], DeclaredIndexes<LeafInvoice>(modelBuilder));
    }

    [Fact]
    public void Filtered_index_is_used_by_the_foreign_key_on_exactly_its_properties_but_not_by_the_one_on_a_prefix()
    {
        var modelBuilder = CreateModelBuilder();
        modelBuilder.Entity<Invoice>().HasOne<Company>().WithMany().HasForeignKey(i => new { i.PeriodId, i.CompanyId })
            .HasPrincipalKey(c => new { c.PeriodId, c.CompanyId });
        modelBuilder.Entity<Invoice>().HasIndex(i => new { i.PeriodId, i.CompanyId }).HasFilter("x");

        Assert.Equal(["PeriodId", "PeriodId,CompanyId WHERE x"], DescribeIndexes(modelBuilder, finalize: true));
    }

    [Fact]
    public void Changing_the_foreign_key_properties_replaces_the_foreign_key_index()
    {
        var modelBuilder = FakeRelationalTestHelpers.Instance.CreateConventionBuilder();
        modelBuilder.Entity<Invoice>().HasOne(i => i.Period).WithMany().HasForeignKey(i => i.CompanyId);
        modelBuilder.Entity<Invoice>().HasIndex(i => new { i.PeriodId, i.CompanyId }).HasFilter("x");

        Assert.Equal(["CompanyId", "PeriodId,CompanyId WHERE x"], DescribeIndexes(modelBuilder));

        modelBuilder.Entity<Invoice>().HasOne(i => i.Period).WithMany().HasForeignKey(i => i.PeriodId);

        Assert.Equal(["PeriodId", "PeriodId,CompanyId WHERE x"], DescribeIndexes(modelBuilder));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Filtered_unique_index_does_not_cover_unique_foreign_key_index(bool filterFirst)
    {
        var modelBuilder = FakeRelationalTestHelpers.Instance.CreateConventionBuilder();
        modelBuilder.Entity<Invoice>().HasOne(i => i.Period).WithOne().HasForeignKey<Invoice>(i => i.PeriodId);
        var indexBuilder = modelBuilder.Entity<Invoice>().HasIndex(i => new { i.PeriodId, i.CompanyId });
        if (filterFirst)
        {
            indexBuilder.HasFilter("x").IsUnique();
        }
        else
        {
            indexBuilder.IsUnique().HasFilter("x");
        }

        Assert.Equal(["PeriodId", "PeriodId,CompanyId WHERE x"], DescribeIndexes(modelBuilder));

        var entityType = modelBuilder.Model.FindEntityType(typeof(Invoice))!;
        Assert.True(entityType.FindIndex(entityType.FindProperty(nameof(Invoice.PeriodId))!)!.IsUnique);
    }

    [Fact]
    public void Redundant_index_is_not_logged_for_filtered_covering_index()
    {
        var logger = new TestLogger<DbLoggerCategory.Model, TestLoggingDefinitions> { EnabledFor = LogLevel.Debug };
        var modelBuilder = FakeRelationalTestHelpers.Instance.CreateConventionBuilder(modelLogger: logger);
        modelBuilder.Entity<Invoice>().HasOne(i => i.Period).WithMany().HasForeignKey(i => i.PeriodId);
        modelBuilder.Entity<Invoice>().HasIndex(i => new { i.PeriodId, i.CompanyId }).HasFilter("x");

        modelBuilder.FinalizeModel();

        Assert.Null(logger.LoggedAt);
    }

    [Fact]
    public void Redundant_index_is_logged_for_unfiltered_covering_index()
    {
        var logger = new TestLogger<DbLoggerCategory.Model, TestLoggingDefinitions> { EnabledFor = LogLevel.Debug };
        var modelBuilder = FakeRelationalTestHelpers.Instance.CreateConventionBuilder(modelLogger: logger);
        modelBuilder.Entity<Invoice>().HasOne(i => i.Period).WithMany().HasForeignKey(i => i.PeriodId);
        modelBuilder.Entity<Invoice>().HasIndex(i => new { i.PeriodId, i.CompanyId });

        modelBuilder.FinalizeModel();

        Assert.Equal(CoreEventId.RedundantIndexRemoved, logger.LoggedEvent);
    }

    private static ModelBuilder CreateModelBuilder()
    {
        var modelBuilder = FakeRelationalTestHelpers.Instance.CreateConventionBuilder();
        modelBuilder.Entity<Invoice>().HasOne(i => i.Period).WithMany().HasForeignKey(i => i.PeriodId);
        return modelBuilder;
    }

    private static string[] DescribeIndexes(ModelBuilder modelBuilder, bool finalize = false)
    {
        IReadOnlyModel model = finalize ? modelBuilder.FinalizeModel() : modelBuilder.Model;

        return model.FindEntityType(typeof(Invoice))!.GetIndexes().Select(Describe).Order(StringComparer.Ordinal).ToArray();
    }

    private static string[] DerivedIndexes(ModelBuilder modelBuilder)
        => DeclaredIndexes<DerivedInvoice>(modelBuilder);

    private static string[] DeclaredIndexes<TEntity>(ModelBuilder modelBuilder)
        => modelBuilder.Model.FindEntityType(typeof(TEntity))!.GetDeclaredIndexes().Select(Describe)
            .Order(StringComparer.Ordinal).ToArray();

    private static string Describe(IReadOnlyIndex index)
        => string.Join(",", index.Properties.Select(p => p.Name)) + (index.GetFilter() is { } filter ? " WHERE " + filter : "");

    private class Period
    {
        public int Id { get; set; }
    }

    private class Invoice
    {
        public int Id { get; set; }
        public int PeriodId { get; set; }
        public int CompanyId { get; set; }
        public Period? Period { get; set; }
    }

    private class BaseInvoice
    {
        public int Id { get; set; }
        public int PeriodId { get; set; }
        public int CompanyId { get; set; }
    }

    private class DerivedInvoice : BaseInvoice
    {
        public Period? Period { get; set; }
    }

    private class MiddleInvoice : BaseInvoice;

    private class LeafInvoice : MiddleInvoice
    {
        public Period? Period { get; set; }
    }

    private class Company
    {
        public int Id { get; set; }
        public int PeriodId { get; set; }
        public int CompanyId { get; set; }
    }
}
