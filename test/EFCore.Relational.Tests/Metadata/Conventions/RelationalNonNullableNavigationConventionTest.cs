// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

// ReSharper disable InconsistentNaming
namespace Microsoft.EntityFrameworkCore.Metadata.Conventions;

public class RelationalNonNullableNavigationConventionTest
{
    [Fact]
    public void Nullability_is_updated_when_JSON_mapping_changes()
    {
        var modelBuilder = FakeRelationalTestHelpers.Instance.CreateConventionBuilder();
        var owner = modelBuilder.Entity<Owner>();
        var items = owner.OwnsMany(e => e.Items);

        Assert.True(items.Metadata.IsRequiredDependent);

        items.ToJson();

        Assert.False(items.Metadata.IsRequiredDependent);

        items.ToJson(null);

        Assert.True(items.Metadata.IsRequiredDependent);

        items.ToJson();

        Assert.False(items.Metadata.IsRequiredDependent);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Nested_collection_nullability_is_updated_when_ancestor_JSON_mapping_changes(bool mapFirst)
    {
        var modelBuilder = FakeRelationalTestHelpers.Instance.CreateConventionBuilder();
        var container = modelBuilder.Entity<ContainerOwner>().OwnsOne(e => e.Container);
        if (mapFirst)
        {
            container.ToJson();
        }

        var items = container.OwnsMany(e => e.Items);

        Assert.Equal(!mapFirst, items.Metadata.IsRequiredDependent);

        container.ToJson();

        Assert.False(items.Metadata.IsRequiredDependent);

        container.ToJson(null);

        Assert.True(items.Metadata.IsRequiredDependent);

        container.ToJson();

        Assert.False(items.Metadata.IsRequiredDependent);
    }

    [Fact]
    public void Nullability_is_updated_when_ownership_changes()
    {
        var conventionSet = new ConventionSet();
        conventionSet.Add(
            new RelationalNonNullableNavigationConvention(
                FakeRelationalTestHelpers.Instance.CreateContextServices().GetRequiredService<ProviderConventionSetBuilderDependencies>()));
        var modelBuilder = new ModelBuilder(conventionSet);
        modelBuilder.Entity<Owner>().HasKey(e => e.Id);
        var items = modelBuilder.Entity<Owner>().OwnsMany(e => e.Items);

        items.Metadata.IsOwnership = false;
        items.ToJson();

        Assert.Null(((IConventionForeignKey)items.Metadata).GetIsRequiredDependentConfigurationSource());

        items.Metadata.IsOwnership = true;

        Assert.False(items.Metadata.IsRequiredDependent);
        Assert.Equal(
            ConfigurationSource.Convention,
            ((IConventionForeignKey)items.Metadata).GetIsRequiredDependentConfigurationSource());

        items.ToJson(null);

        Assert.True(items.Metadata.IsRequiredDependent);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Nullability_is_updated_when_backing_field_changes(bool delayConventions)
    {
        var modelBuilder = FakeRelationalTestHelpers.Instance.CreateConventionBuilder();
        var owner = modelBuilder.Entity<GetterOnlyOwner>();
        var items = owner.OwnsMany(e => e.Items);
        items.ToJson();
        var navigation = owner.Navigation(e => e.Items);

        Assert.True(items.Metadata.IsRequiredDependent);

        using (delayConventions ? modelBuilder.Model.DelayConventions() : null)
        {
            navigation.HasField("_storage");
            if (delayConventions)
            {
                Assert.True(items.Metadata.IsRequiredDependent);
            }
        }

        Assert.False(items.Metadata.IsRequiredDependent);

        navigation.Metadata.FieldInfo = null;

        Assert.True(items.Metadata.IsRequiredDependent);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Nullability_changes_do_not_override_explicit_or_data_annotation_configuration(bool required, bool fromDataAnnotation)
    {
        var modelBuilder = FakeRelationalTestHelpers.Instance.CreateConventionBuilder();
        var owner = modelBuilder.Entity<Owner>();
        var items = owner.OwnsMany(e => e.Items);
        if (fromDataAnnotation)
        {
            ((IConventionForeignKey)items.Metadata).Builder.IsRequiredDependent(required, fromDataAnnotation: true);
        }
        else
        {
            owner.Navigation(e => e.Items).IsRequired(required);
        }

        items.ToJson();

        Assert.Equal(required, items.Metadata.IsRequiredDependent);

        items.ToJson(null);

        Assert.Equal(required, items.Metadata.IsRequiredDependent);
    }

    private class Owner
    {
        public int Id { get; set; }
        public List<Item>? Items { get; set; }
    }

    private class ContainerOwner
    {
        public int Id { get; set; }
        public Container? Container { get; set; }
    }

    private class Container
    {
        public List<Item>? Items { get; set; }
    }

    private class GetterOnlyOwner
    {
        private readonly List<Item> _storage = [];

        public int Id { get; set; }
        public List<Item>? Items
            => _storage;
    }

    private class Item
    {
        public string? Name { get; set; }
    }
}
