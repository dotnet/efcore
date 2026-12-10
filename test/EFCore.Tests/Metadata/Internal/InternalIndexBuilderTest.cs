// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

// ReSharper disable InconsistentNaming

namespace Microsoft.EntityFrameworkCore.Metadata.Internal;

public class InternalIndexBuilderTest
{
    [Theory]
    [InlineData(ConfigurationSource.Convention)]
    [InlineData(ConfigurationSource.DataAnnotation)]
    [InlineData(ConfigurationSource.Explicit)]
    public void Attach_preserves_non_convention_index_configuration(ConfigurationSource configurationSource)
    {
        var builder = CreateInternalIndexBuilder();
        builder.IsUnique(true, configurationSource);
        builder.IsDescending([true, false], configurationSource);
        var entityBuilder = builder.Metadata.DeclaringEntityType.Builder;

        var snapshot = InternalEntityTypeBuilder.DetachIndex(builder.Metadata);
        var index = Assert.IsType<InternalIndexBuilder>(snapshot.Attach(entityBuilder)).Metadata;

        Assert.Equal(configurationSource != ConfigurationSource.Convention, index.IsUnique);
        if (configurationSource == ConfigurationSource.Convention)
        {
            Assert.Null(index.IsDescending);
            Assert.Null(index.GetIsUniqueConfigurationSource());
            Assert.Null(index.GetIsDescendingConfigurationSource());
        }
        else
        {
            Assert.Equal(new[] { true, false }, index.IsDescending);
            Assert.Equal(configurationSource, index.GetIsUniqueConfigurationSource());
            Assert.Equal(configurationSource, index.GetIsDescendingConfigurationSource());
        }
    }

    [Fact]
    public void Can_only_override_lower_source_IsUnique()
    {
        var builder = CreateInternalIndexBuilder();
        var metadata = builder.Metadata;

        Assert.NotNull(builder.IsUnique(true, ConfigurationSource.Convention));
        Assert.NotNull(builder.IsUnique(false, ConfigurationSource.DataAnnotation));

        Assert.False(metadata.IsUnique);

        Assert.Null(builder.IsUnique(true, ConfigurationSource.Convention));

        Assert.False(metadata.IsUnique);
    }

    [Fact]
    public void Can_only_override_existing_IsUnique_value_explicitly()
    {
        var builder = CreateInternalIndexBuilder();
        var metadata = builder.Metadata;
        metadata.IsUnique = true;

        Assert.Equal(ConfigurationSource.Explicit, metadata.GetConfigurationSource());
        Assert.NotNull(builder.IsUnique(true, ConfigurationSource.DataAnnotation));
        Assert.Null(builder.IsUnique(false, ConfigurationSource.DataAnnotation));

        Assert.True(metadata.IsUnique);

        Assert.NotNull(builder.IsUnique(false, ConfigurationSource.Explicit));

        Assert.False(metadata.IsUnique);
    }

    private InternalIndexBuilder CreateInternalIndexBuilder()
    {
        var modelBuilder = new InternalModelBuilder(new Model());
        var entityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit)!;

        return entityBuilder.HasIndex([Customer.IdProperty, Customer.NameProperty], ConfigurationSource.Explicit)!;
    }

    private class Customer
    {
        public static readonly PropertyInfo IdProperty = typeof(Customer).GetProperty("Id")!;
        public static readonly PropertyInfo NameProperty = typeof(Customer).GetProperty("Name")!;

        public int Id { get; set; }
        public string Name { get; set; } = null!;
    }
}
