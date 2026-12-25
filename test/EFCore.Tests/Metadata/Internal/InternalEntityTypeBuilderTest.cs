// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using Microsoft.EntityFrameworkCore.Diagnostics.Internal;
using Microsoft.EntityFrameworkCore.Internal;

// ReSharper disable UnusedMember.Global
// ReSharper disable InconsistentNaming
// ReSharper disable UnusedMember.Local
// ReSharper disable MemberCanBePrivate.Local
// ReSharper disable UnusedAutoPropertyAccessor.Local
namespace Microsoft.EntityFrameworkCore.Metadata.Internal;

public class InternalEntityTypeBuilderTest
{
    [Fact]
    public void Relationship_returns_same_instance_for_same_navigations()
    {
        var modelBuilder = CreateModelBuilder();
        var principalEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit);
        var dependentEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        var relationshipBuilder = dependentEntityBuilder.HasRelationship(principalEntityBuilder.Metadata, ConfigurationSource.Explicit)
            !.HasNavigation(
                Order.CustomerProperty.Name,
                pointsToPrincipal: true,
                ConfigurationSource.Explicit)!.HasNavigation(
                Customer.OrdersProperty.Name,
                pointsToPrincipal: false,
                ConfigurationSource.Explicit)!;

        Assert.NotNull(relationshipBuilder);
        Assert.Same(
            relationshipBuilder,
            dependentEntityBuilder.HasRelationship(principalEntityBuilder.Metadata, ConfigurationSource.Convention)!.HasNavigation(
                Order.CustomerProperty.Name,
                pointsToPrincipal: true,
                ConfigurationSource.Convention)!.HasNavigation(
                Customer.OrdersProperty.Name,
                pointsToPrincipal: false,
                ConfigurationSource.Convention));
    }

    [Fact]
    public void Can_add_relationship_if_principal_entity_has_no_PK()
    {
        var modelBuilder = CreateModelBuilder();
        var principalEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit);
        var dependentEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        var relationshipBuilder = dependentEntityBuilder.HasRelationship(
            principalEntityBuilder.Metadata,
            null,
            Customer.OrdersProperty.Name,
            ConfigurationSource.DataAnnotation)!;

        Assert.NotNull(relationshipBuilder);
        var pkProperty = relationshipBuilder.Metadata.PrincipalKey.Properties.Single();
        Assert.Equal("TempId", pkProperty.Name);
        Assert.True(pkProperty.IsShadowProperty());
        var fkProperty = relationshipBuilder.Metadata.Properties.Single();
        Assert.Equal(nameof(Customer) + pkProperty.Name, fkProperty.Name);
        Assert.True(fkProperty.IsShadowProperty());
    }

    [Fact]
    public void Collection_navigation_to_principal_throws()
    {
        var modelBuilder = CreateModelBuilder();
        var principalEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit);
        var dependentEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        Assert.Equal(
            CoreStrings.PrincipalEndIncompatibleNavigations(
                nameof(Customer) + "." + nameof(Customer.Orders), nameof(Order), nameof(Order)),
            Assert.Throws<InvalidOperationException>(() =>
                principalEntityBuilder.HasRelationship(
                    dependentEntityBuilder.Metadata,
                    Customer.OrdersProperty,
                    ConfigurationSource.DataAnnotation,
                    targetIsPrincipal: true)).Message);
    }

    [Fact]
    public void Can_add_relationship_if_principal_entity_PK_name_contains_principal_entity_name()
    {
        var modelBuilder = CreateModelBuilder();
        var principalEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit);
        principalEntityBuilder.Property(typeof(string), "CustomerId", ConfigurationSource.Explicit);
        principalEntityBuilder.PrimaryKey(["CustomerId"], ConfigurationSource.Explicit);
        var dependentEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        var relationshipBuilder = dependentEntityBuilder.HasRelationship(
            principalEntityBuilder.Metadata,
            (string?)null,
            null,
            ConfigurationSource.DataAnnotation)!;

        Assert.NotNull(relationshipBuilder);
        var pkProperty = relationshipBuilder.Metadata.PrincipalKey.Properties.Single();
        Assert.Equal("CustomerId", pkProperty.Name);
        Assert.True(pkProperty.IsShadowProperty());
        var fkProperty = relationshipBuilder.Metadata.Properties.Single();
        Assert.Equal("CustomerId1", fkProperty.Name);
        Assert.True(fkProperty.IsShadowProperty());
    }

    [Fact]
    public void Can_add_relationship_if_principal_entity_PK_name_contains_principal_navigation_name()
    {
        var modelBuilder = CreateModelBuilder();
        var principalEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit);
        principalEntityBuilder.Property(typeof(string), "CustomerId", ConfigurationSource.Explicit);
        principalEntityBuilder.PrimaryKey(["CustomerId"], ConfigurationSource.Explicit);
        var dependentEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        dependentEntityBuilder.Ignore("CustomerId", ConfigurationSource.Explicit);

        var relationshipBuilder = dependentEntityBuilder.HasRelationship(
            principalEntityBuilder.Metadata,
            nameof(Order.Customer),
            null,
            ConfigurationSource.DataAnnotation)!;

        Assert.NotNull(relationshipBuilder);
        var pkProperty = relationshipBuilder.Metadata.PrincipalKey.Properties.Single();
        Assert.Equal("CustomerId", pkProperty.Name);
        Assert.True(pkProperty.IsShadowProperty());
        var fkProperty = relationshipBuilder.Metadata.Properties.Single();
        Assert.Equal("CustomerId1", fkProperty.Name);
        Assert.True(fkProperty.IsShadowProperty());
    }

    [Fact]
    public void Can_add_relationship_if_navigation_to_dependent_ignored_at_lower_source()
    {
        var modelBuilder = CreateModelBuilder();
        var principalEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit);
        var dependentEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        Assert.NotNull(principalEntityBuilder.Ignore(Customer.OrdersProperty.Name, ConfigurationSource.Convention));

        Assert.NotNull(
            dependentEntityBuilder.HasRelationship(
                principalEntityBuilder.Metadata,
                null,
                Customer.OrdersProperty.Name,
                ConfigurationSource.DataAnnotation));
    }

    [Fact]
    public void Can_add_relationship_if_navigation_to_principal_ignored_at_lower_source()
    {
        var modelBuilder = CreateModelBuilder();
        var principalEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit);
        var dependentEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        Assert.NotNull(dependentEntityBuilder.Ignore(Order.CustomerProperty.Name, ConfigurationSource.Convention));

        Assert.NotNull(
            dependentEntityBuilder.HasRelationship(
                principalEntityBuilder.Metadata,
                Order.CustomerProperty.Name,
                null,
                ConfigurationSource.DataAnnotation));
    }

    [Fact]
    public void Can_add_relationship_on_property_bag()
    {
        var modelBuilder = CreateModelBuilder();
        var principalEntityBuilder = modelBuilder.Entity("Count", ConfigurationSource.Explicit);
        var dependentEntityBuilder = modelBuilder.Entity("Value", ConfigurationSource.Explicit);

        var relationshipBuilder = dependentEntityBuilder.HasRelationship(principalEntityBuilder.Metadata, ConfigurationSource.Explicit)
            !.HasNavigation(
                "Count",
                pointsToPrincipal: true,
                ConfigurationSource.Explicit)
            !.HasNavigation(
                "Values",
                pointsToPrincipal: false,
                ConfigurationSource.Explicit)!;

        var fk = relationshipBuilder.Metadata;
        Assert.Same(dependentEntityBuilder.Metadata.FindIndexerPropertyInfo(), fk.DependentToPrincipal!.PropertyInfo);
        Assert.Same(principalEntityBuilder.Metadata.FindIndexerPropertyInfo(), fk.PrincipalToDependent!.PropertyInfo);

        var skipNavigationBuilder = principalEntityBuilder.HasSkipNavigation(
            MemberIdentity.Create("Keys"),
            dependentEntityBuilder.Metadata,
            ConfigurationSource.Explicit)!;

        Assert.Same(dependentEntityBuilder.Metadata.FindIndexerPropertyInfo(), skipNavigationBuilder.Metadata.PropertyInfo);
    }

    [Fact]
    public void ForeignKey_creates_shadow_properties_if_corresponding_principal_key_property_is_non_shadow()
    {
        var modelBuilder = CreateModelBuilder();
        var customerEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit);
        customerEntityBuilder.PrimaryKey([Customer.IdProperty], ConfigurationSource.DataAnnotation);
        var orderEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        var relationshipBuilder = orderEntityBuilder.HasRelationship(
            customerEntityBuilder.Metadata.Name,
            ["ShadowCustomerId"],
            ConfigurationSource.Convention)!;

        var shadowProperty = orderEntityBuilder.Metadata.FindProperty("ShadowCustomerId")!;
        Assert.NotNull(shadowProperty);
        Assert.True(shadowProperty.IsShadowProperty());
        Assert.Equal(shadowProperty, relationshipBuilder.Metadata.Properties.First());
    }

    [Fact]
    public void ForeignKey_creates_shadow_properties_if_principal_type_does_not_have_primary_key()
    {
        var modelBuilder = CreateModelBuilder();
        var customerEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit);
        var orderEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        var relationshipBuilder = orderEntityBuilder.HasRelationship(
            customerEntityBuilder.Metadata.Name, ["ShadowCustomerId"], ConfigurationSource.Convention)!;

        var shadowProperty = orderEntityBuilder.Metadata.FindProperty("ShadowCustomerId")!;
        Assert.True(shadowProperty.IsShadowProperty());
        Assert.Equal(shadowProperty, relationshipBuilder.Metadata.Properties.First());

        Assert.Null(customerEntityBuilder.Metadata.FindPrimaryKey());
        Assert.Equal(1, relationshipBuilder.Metadata.PrincipalKey.Properties.Count);
    }

    [Fact]
    public void ForeignKey_does_not_create_shadow_properties_if_corresponding_principal_key_properties_has_different_count()
    {
        var modelBuilder = CreateModelBuilder();
        var customerEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit);
        customerEntityBuilder.Property(typeof(int), "ShadowPrimaryKey", ConfigurationSource.Explicit);
        customerEntityBuilder.PrimaryKey(
            new List<string> { "ShadowPrimaryKey" }, ConfigurationSource.Explicit);
        var orderEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        Assert.Equal(
            CoreStrings.NoPropertyType("ShadowCustomerId", nameof(Order)),
            Assert.Throws<InvalidOperationException>(() => orderEntityBuilder.HasRelationship(
                customerEntityBuilder.Metadata.Name,
                ["ShadowCustomerId", "ShadowCustomerUnique"],
                ConfigurationSource.Convention)).Message);
    }

    [Fact]
    public void ForeignKey_creates_shadow_properties_if_corresponding_principal_key_property_is_shadow()
    {
        var modelBuilder = CreateModelBuilder();
        var customerEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit);
        customerEntityBuilder.Property(typeof(int), "ShadowPrimaryKey", ConfigurationSource.Explicit);
        customerEntityBuilder.PrimaryKey(
            new List<string> { "ShadowPrimaryKey" }, ConfigurationSource.Explicit);
        var orderEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        var relationshipBuilder = orderEntityBuilder.HasRelationship(
            customerEntityBuilder.Metadata.Name,
            ["ShadowCustomerId"],
            ConfigurationSource.Convention)!;

        var shadowProperty = orderEntityBuilder.Metadata.FindProperty("ShadowCustomerId")!;
        Assert.NotNull(shadowProperty);
        Assert.True(shadowProperty.IsShadowProperty());
        Assert.Equal(shadowProperty, relationshipBuilder.Metadata.Properties.First());
    }

    [Fact]
    public void ForeignKey_promotes_derived_foreign_key_of_lower_or_equal_source()
    {
        var modelBuilder = CreateModelBuilder();
        var principalEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit);
        var primaryKey = principalEntityBuilder.PrimaryKey([nameof(Customer.Id)], ConfigurationSource.Convention)!.Metadata;
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        var derivedEntityBuilder = modelBuilder.Entity(typeof(SpecialOrder), ConfigurationSource.Convention);
        derivedEntityBuilder.HasBaseType(entityBuilder.Metadata, ConfigurationSource.Convention);
        derivedEntityBuilder.Property(Order.IdProperty, ConfigurationSource.Convention);
        Assert.NotNull(
            derivedEntityBuilder.HasRelationship(
                    principalEntityBuilder.Metadata.Name,
                    [Order.IdProperty.Name],
                    primaryKey,
                    ConfigurationSource.DataAnnotation)
                !.IsUnique(true, ConfigurationSource.DataAnnotation));

        entityBuilder.HasRelationship(
            principalEntityBuilder.Metadata.Name,
            [Order.IdProperty.Name],
            ConfigurationSource.Convention);

        Assert.Single(derivedEntityBuilder.Metadata.GetForeignKeys());
        Assert.Single(entityBuilder.Metadata.GetForeignKeys());

        var foreignKeyBuilder = entityBuilder.HasRelationship(
            principalEntityBuilder.Metadata.Name,
            [Order.IdProperty.Name],
            primaryKey,
            ConfigurationSource.Convention)!;

        Assert.Single(entityBuilder.Metadata.GetForeignKeys());
        Assert.Empty(derivedEntityBuilder.Metadata.GetDeclaredForeignKeys());
        Assert.Equal(ConfigurationSource.DataAnnotation, foreignKeyBuilder.Metadata.GetConfigurationSource());
        Assert.True(foreignKeyBuilder.Metadata.IsUnique);
    }

    [Fact]
    public void ForeignKey_returns_inherited_foreign_key_of_lower_or_equal_source()
    {
        var modelBuilder = CreateModelBuilder();
        var principalEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit);
        var principalKey = principalEntityBuilder.HasKey([Customer.IdProperty], ConfigurationSource.Explicit)!.Metadata;
        var dependentEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        dependentEntityBuilder.Property(typeof(int), Order.IdProperty.Name, ConfigurationSource.Convention);
        dependentEntityBuilder.HasRelationship(
            principalEntityBuilder.Metadata.Name,
            [Order.IdProperty.Name],
            principalKey,
            ConfigurationSource.Convention);

        var derivedDependentEntityBuilder = modelBuilder.Entity(typeof(SpecialOrder), ConfigurationSource.Convention);
        derivedDependentEntityBuilder.HasBaseType(dependentEntityBuilder.Metadata, ConfigurationSource.Convention);

        var relationshipBuilder = derivedDependentEntityBuilder.HasRelationship(
            principalEntityBuilder.Metadata.Name,
            [Order.IdProperty.Name],
            principalKey,
            ConfigurationSource.DataAnnotation)!;

        Assert.Same(derivedDependentEntityBuilder.Metadata.GetForeignKeys().Single(), relationshipBuilder.Metadata);
        Assert.Same(dependentEntityBuilder.Metadata, relationshipBuilder.Metadata.DeclaringEntityType);

        relationshipBuilder = relationshipBuilder.IsUnique(true, ConfigurationSource.Convention)!;
        Assert.True(relationshipBuilder.Metadata.IsUnique);
        Assert.Null(
            relationshipBuilder.HasForeignKey(
                [dependentEntityBuilder.Property(Order.CustomerIdProperty, ConfigurationSource.Convention)!.Metadata],
                ConfigurationSource.Convention));
    }

    [Fact]
    public void ForeignKey_matches_existing_foreign_key_if_same_or_no_principal_key_specified_or_lower_source()
    {
        var modelBuilder = CreateModelBuilder();
        var principalEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit);
        var primaryKey = principalEntityBuilder.PrimaryKey([Customer.IdProperty], ConfigurationSource.Convention)!.Metadata;
        var shadowKeyProperty = principalEntityBuilder.Property(typeof(int), "ShadowId", ConfigurationSource.Convention)!;
        var alternateKey = principalEntityBuilder.HasKey([shadowKeyProperty.Metadata.Name], ConfigurationSource.Convention)!
            .Metadata;
        var dependentEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        dependentEntityBuilder.Property(typeof(int), Order.IdProperty.Name, ConfigurationSource.Convention);

        var fk1 = dependentEntityBuilder.HasRelationship(
            principalEntityBuilder.Metadata.Name,
            [Order.IdProperty.Name],
            ConfigurationSource.DataAnnotation)!.Metadata;
        var newFk1 = dependentEntityBuilder.HasRelationship(
            principalEntityBuilder.Metadata.Name,
            [Order.IdProperty.Name],
            alternateKey,
            ConfigurationSource.Explicit)!.Metadata;

        var fk2 = dependentEntityBuilder.HasRelationship(
            principalEntityBuilder.Metadata.Name,
            [Order.IdProperty.Name],
            ConfigurationSource.DataAnnotation)!.Metadata;
        var newFk2 = dependentEntityBuilder.HasRelationship(
            principalEntityBuilder.Metadata.Name,
            [Order.IdProperty.Name],
            primaryKey,
            ConfigurationSource.Explicit)!.Metadata;

        Assert.NotSame(fk1, newFk1);
        Assert.Same(fk1, fk2);
        Assert.Same(fk1, newFk2);
        Assert.NotSame(newFk1, fk2);
        Assert.NotSame(newFk1, newFk2);
        Assert.Equal(2, dependentEntityBuilder.Metadata.GetForeignKeys().Count());
    }

    [Fact]
    public void Promotes_derived_relationship()
    {
        var modelBuilder = CreateModelBuilder();
        var principalEntityBuilder = modelBuilder.Entity(typeof(SpecialCustomer), ConfigurationSource.Explicit);
        var dependentEntityBuilder = modelBuilder.Entity(typeof(SpecialOrder), ConfigurationSource.Explicit);

        dependentEntityBuilder.HasRelationship(
            principalEntityBuilder.Metadata,
            Order.CustomerProperty.Name,
            Customer.OrdersProperty.Name,
            ConfigurationSource.DataAnnotation);

        var basePrincipalEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit);
        var baseDependentEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        principalEntityBuilder.HasBaseType(basePrincipalEntityBuilder.Metadata, ConfigurationSource.Explicit);
        dependentEntityBuilder.HasBaseType(baseDependentEntityBuilder.Metadata, ConfigurationSource.Explicit);

        Assert.Empty(baseDependentEntityBuilder.Metadata.GetForeignKeys());

        var relationship = baseDependentEntityBuilder.HasRelationship(
            basePrincipalEntityBuilder.Metadata,
            Order.CustomerProperty.Name,
            Customer.OrdersProperty.Name,
            ConfigurationSource.Convention)!;

        Assert.Same(relationship.Metadata, dependentEntityBuilder.Metadata.GetForeignKeys().Single());
        Assert.Same(relationship.Metadata, principalEntityBuilder.Metadata.GetNavigations().Single().ForeignKey);
        Assert.Same(relationship.Metadata, dependentEntityBuilder.Metadata.GetNavigations().Single().ForeignKey);
        Assert.Empty(dependentEntityBuilder.Metadata.GetDeclaredForeignKeys());
        Assert.Empty(dependentEntityBuilder.Metadata.GetKeys());
        Assert.Same(relationship.Metadata.PrincipalKey, principalEntityBuilder.Metadata.GetKeys().Single());
    }

    [Fact]
    public void Returns_inherited_relationship_of_lower_or_equal_source()
    {
        var modelBuilder = CreateModelBuilder();
        var principalEntityBuilder = modelBuilder.Entity(typeof(SpecialCustomer), ConfigurationSource.Explicit);
        var dependentEntityBuilder = modelBuilder.Entity(typeof(SpecialOrder), ConfigurationSource.Explicit);
        var basePrincipalEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit);
        var baseDependentEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        principalEntityBuilder.HasBaseType(basePrincipalEntityBuilder.Metadata, ConfigurationSource.Explicit);
        dependentEntityBuilder.HasBaseType(baseDependentEntityBuilder.Metadata, ConfigurationSource.Explicit);

        baseDependentEntityBuilder.HasRelationship(
            basePrincipalEntityBuilder.Metadata,
            Order.CustomerProperty.Name,
            Customer.OrdersProperty.Name,
            ConfigurationSource.DataAnnotation);

        Assert.Null(
            dependentEntityBuilder.HasRelationship(
                principalEntityBuilder.Metadata,
                Order.CustomerProperty.Name,
                null,
                ConfigurationSource.Convention));

        var relationshipBuilder = dependentEntityBuilder.HasRelationship(
            principalEntityBuilder.Metadata,
            Order.CustomerProperty.Name,
            null,
            ConfigurationSource.DataAnnotation)!;

        Assert.Same(baseDependentEntityBuilder.Metadata, relationshipBuilder.Metadata.DeclaringEntityType);
        Assert.Null(relationshipBuilder.Metadata.PrincipalToDependent);
        Assert.Equal(Order.CustomerProperty.Name, relationshipBuilder.Metadata.DependentToPrincipal!.Name);
        Assert.Empty(principalEntityBuilder.Metadata.GetNavigations());
        Assert.Same(relationshipBuilder.Metadata, dependentEntityBuilder.Metadata.GetForeignKeys().Single());
    }

    [Fact]
    public void Does_not_add_index_on_foreign_key_properties_by_convention()
    {
        var modelBuilder = CreateModelBuilder();
        var principalEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit);
        var dependentEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        var relationshipBuilder = dependentEntityBuilder.HasRelationship(
            principalEntityBuilder.Metadata,
            [dependentEntityBuilder.Property(Order.CustomerIdProperty, ConfigurationSource.Convention)!.Metadata],
            ConfigurationSource.Convention)!;
        Assert.NotNull(relationshipBuilder);

        Assert.Empty(dependentEntityBuilder.Metadata.GetIndexes());
    }

    [Fact]
    public void Can_create_foreign_key_on_mix_of_inherited_properties()
    {
        var modelBuilder = CreateModelBuilder();
        var customerEntityTypeBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit);
        customerEntityTypeBuilder.PrimaryKey(
            new List<PropertyInfo> { Customer.IdProperty }, ConfigurationSource.Explicit);

        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        entityBuilder.Property(Order.IdProperty, ConfigurationSource.Convention);

        var derivedEntityBuilder = modelBuilder.Entity(typeof(SpecialOrder), ConfigurationSource.Convention);
        derivedEntityBuilder.Property(SpecialOrder.SpecialtyProperty, ConfigurationSource.Convention);
        derivedEntityBuilder.HasBaseType(entityBuilder.Metadata, ConfigurationSource.Convention);

        var relationshipBuilder = derivedEntityBuilder
            .HasRelationship(
                customerEntityTypeBuilder.Metadata.Name,
                [Order.IdProperty.Name, SpecialOrder.SpecialtyProperty.Name],
                ConfigurationSource.DataAnnotation)!;

        Assert.Empty(entityBuilder.Metadata.GetForeignKeys());
        Assert.Same(derivedEntityBuilder.Metadata.GetDeclaredForeignKeys().Single(), relationshipBuilder.Metadata);
        Assert.Collection(
            relationshipBuilder.Metadata.Properties,
            t1 => Assert.Same(entityBuilder.Metadata, t1.DeclaringType),
            t2 => Assert.Same(derivedEntityBuilder.Metadata, t2.DeclaringType));
    }

    [Fact]
    public void Can_only_remove_lower_or_equal_source_relationship()
    {
        var modelBuilder = CreateModelBuilder();
        var principalEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit);
        var dependentEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        var relationshipBuilder = dependentEntityBuilder.HasRelationship(
            principalEntityBuilder.Metadata,
            [
                dependentEntityBuilder.Property(Order.CustomerIdProperty, ConfigurationSource.Convention)!.Metadata,
                dependentEntityBuilder.Property(Order.CustomerUniqueProperty, ConfigurationSource.Convention)!.Metadata
            ],
            ConfigurationSource.DataAnnotation)!;
        Assert.NotNull(relationshipBuilder);

        Assert.Null(dependentEntityBuilder.HasNoRelationship(relationshipBuilder.Metadata, ConfigurationSource.Convention));
        Assert.NotNull(dependentEntityBuilder.HasNoRelationship(relationshipBuilder.Metadata, ConfigurationSource.DataAnnotation));

        Assert.Equal(
            [Order.CustomerIdProperty.Name, Order.CustomerUniqueProperty.Name],
            dependentEntityBuilder.Metadata.GetProperties().Select(p => p.Name));
        Assert.Empty(dependentEntityBuilder.Metadata.GetForeignKeys());
    }

    [Fact]
    public void Removing_a_relationship_from_the_wrong_entity_type_throws()
    {
        var modelBuilder = CreateModelBuilder();
        var principalEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit);
        var dependentEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        var relationshipBuilder = dependentEntityBuilder.HasRelationship(
            principalEntityBuilder.Metadata,
            [dependentEntityBuilder.Property(Order.CustomerIdProperty, ConfigurationSource.Convention)!.Metadata],
            ConfigurationSource.DataAnnotation)!;
        Assert.NotNull(relationshipBuilder);

        Assert.Equal(
            CoreStrings.ForeignKeyWrongType(
                "{'" + Order.CustomerIdProperty.Name + "'}", "{'TempId'}", nameof(Customer), nameof(Customer), nameof(Order)),
            Assert.Throws<InvalidOperationException>(() =>
                    Assert.Null(
                        principalEntityBuilder.HasNoRelationship(relationshipBuilder.Metadata, ConfigurationSource.DataAnnotation)))
                .Message);
    }

    [Fact]
    public void Removing_relationship_removes_unused_contained_shadow_properties()
    {
        var modelBuilder = CreateModelBuilder();
        var principalEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit);
        var dependentEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        var shadowProperty = dependentEntityBuilder.Property(typeof(Guid), "Shadow", ConfigurationSource.Convention)!;

        var relationshipBuilder = dependentEntityBuilder.HasRelationship(
            principalEntityBuilder.Metadata,
            [
                dependentEntityBuilder.Property(Order.CustomerIdProperty, ConfigurationSource.Convention)!.Metadata,
                shadowProperty.Metadata
            ],
            ConfigurationSource.Convention)!;
        Assert.NotNull(relationshipBuilder);

        Assert.NotNull(dependentEntityBuilder.HasNoRelationship(relationshipBuilder.Metadata, ConfigurationSource.DataAnnotation));

        Assert.Same(Order.CustomerIdProperty.Name, dependentEntityBuilder.Metadata.GetProperties().Single().Name);
        Assert.Empty(dependentEntityBuilder.Metadata.GetForeignKeys());
    }

    [Fact]
    public void Removing_relationship_does_not_remove_contained_shadow_properties_if_referenced_elsewhere()
    {
        Test_removing_relationship_does_not_remove_contained_shadow_properties_if_referenced_elsewhere((entityBuilder, property)
            => entityBuilder.PrimaryKey([property.Name], ConfigurationSource.Convention));

        Test_removing_relationship_does_not_remove_contained_shadow_properties_if_referenced_elsewhere((entityBuilder, property)
            => entityBuilder.HasIndex([property.Name], ConfigurationSource.Convention));

        Test_removing_relationship_does_not_remove_contained_shadow_properties_if_referenced_elsewhere((entityBuilder, property)
            => entityBuilder.HasRelationship(
                typeof(Customer).FullName!,
                [entityBuilder.Property(typeof(int), "Shadow2", ConfigurationSource.Convention)!.Metadata.Name, property.Name],
                ConfigurationSource.Convention));

        Test_removing_relationship_does_not_remove_contained_shadow_properties_if_referenced_elsewhere((entityBuilder, property)
            => entityBuilder.Property(typeof(Guid), "Shadow", ConfigurationSource.Explicit));
    }

    private void Test_removing_relationship_does_not_remove_contained_shadow_properties_if_referenced_elsewhere(
        Func<InternalEntityTypeBuilder, Property, object?> shadowConfig)
    {
        var modelBuilder = CreateModelBuilder();
        var principalEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit);
        var dependentEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        var shadowProperty = dependentEntityBuilder.Property(typeof(Guid), "Shadow", ConfigurationSource.Convention)!;
        Assert.NotNull(shadowConfig(dependentEntityBuilder, shadowProperty.Metadata));

        var relationshipBuilder = dependentEntityBuilder.HasRelationship(
            principalEntityBuilder.Metadata,
            [
                dependentEntityBuilder.Property(Order.CustomerIdProperty, ConfigurationSource.Convention)!.Metadata,
                shadowProperty.Metadata
            ],
            ConfigurationSource.Convention);
        Assert.NotNull(relationshipBuilder);

        Assert.NotNull(dependentEntityBuilder.HasNoRelationship(relationshipBuilder.Metadata, ConfigurationSource.DataAnnotation));

        Assert.Equal(1, dependentEntityBuilder.Metadata.GetProperties().Count(p => p.Name == shadowProperty.Metadata.Name));
        Assert.DoesNotContain(
            dependentEntityBuilder.Metadata.GetForeignKeys(),
            foreignKey => foreignKey.Properties.SequenceEqual(relationshipBuilder.Metadata.Properties));
    }

    [Fact]
    public void Index_returns_same_instance_for_clr_properties()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        var indexBuilder = entityBuilder.HasIndex([Order.IdProperty, Order.CustomerIdProperty], ConfigurationSource.Explicit)!;

        Assert.NotNull(indexBuilder);
        Assert.Same(
            indexBuilder,
            entityBuilder.HasIndex([Order.IdProperty.Name, Order.CustomerIdProperty.Name], ConfigurationSource.DataAnnotation));
    }

    [Fact]
    public void Index_returns_same_instance_for_property_names()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        var indexBuilder = entityBuilder.HasIndex(
            [Order.IdProperty.Name, Order.CustomerIdProperty.Name], ConfigurationSource.Convention)!;

        Assert.NotNull(indexBuilder);
        Assert.Same(
            indexBuilder, entityBuilder.HasIndex([Order.IdProperty, Order.CustomerIdProperty], ConfigurationSource.Explicit));
    }

    [Fact]
    public void Index_returns_same_instance_if_asked_for_twice()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        var indexBuilder = entityBuilder.HasIndex(
            [Order.IdProperty.Name, Order.CustomerIdProperty.Name], ConfigurationSource.Convention)!;

        Assert.NotNull(indexBuilder);
        Assert.Same(
            indexBuilder,
            entityBuilder.HasIndex([Order.IdProperty, Order.CustomerIdProperty], ConfigurationSource.Explicit));
    }

    [Fact]
    public void Named_index_returns_same_instance_for_clr_properties()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        var indexBuilder = entityBuilder.HasIndex(
            [Order.IdProperty, Order.CustomerIdProperty], "TestIndex", ConfigurationSource.Explicit)!;

        Assert.NotNull(indexBuilder);
        Assert.Same(
            indexBuilder,
            entityBuilder.HasIndex(
                [Order.IdProperty.Name, Order.CustomerIdProperty.Name], "TestIndex", ConfigurationSource.DataAnnotation));
    }

    [Fact]
    public void Named_index_returns_same_instance_for_property_names()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        var indexBuilder = entityBuilder.HasIndex(
            [Order.IdProperty.Name, Order.CustomerIdProperty.Name], "TestIndex", ConfigurationSource.Convention)!;

        Assert.NotNull(indexBuilder);
        Assert.Same(
            indexBuilder,
            entityBuilder.HasIndex([Order.IdProperty, Order.CustomerIdProperty], "TestIndex", ConfigurationSource.Explicit));
    }

    [Fact]
    public void Named_index_returns_same_instance_if_asked_for_twice()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        var indexBuilder = entityBuilder.HasIndex(
            [Order.IdProperty.Name, Order.CustomerIdProperty.Name], "TestIndex", ConfigurationSource.Convention)!;

        Assert.NotNull(indexBuilder);
        Assert.Same(
            indexBuilder,
            entityBuilder.HasIndex([Order.IdProperty, Order.CustomerIdProperty], "TestIndex", ConfigurationSource.Explicit));
    }

    [Fact]
    public void Named_index_throws_if_try_to_create_a_new_different_index_with_same_name_on_same_type()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        var indexBuilder = entityBuilder.HasIndex(
            [Order.IdProperty.Name, Order.CustomerIdProperty.Name], "NamedIndex", ConfigurationSource.Convention)!;

        Assert.NotNull(indexBuilder);
        Assert.Equal(
            CoreStrings.DuplicateNamedIndex("NamedIndex", "{'CustomerId', 'Id'}", typeof(Order).Name, typeof(Order).Name),
            Assert.Throws<InvalidOperationException>(() => entityBuilder
                .HasIndex(
                    [Order.CustomerIdProperty, Order.IdProperty], "NamedIndex", ConfigurationSource.Explicit)).Message);
    }

    [Fact]
    public void Named_index_throws_if_try_to_create_a_new_different_index_with_same_name_on_derived_type()
    {
        var modelBuilder = CreateModelBuilder();
        var baseEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        var derivedEntityBuilder = modelBuilder.Entity(typeof(SpecialOrder), ConfigurationSource.Convention);
        derivedEntityBuilder.HasBaseType(baseEntityBuilder.Metadata, ConfigurationSource.Convention);
        derivedEntityBuilder.Property(Order.IdProperty, ConfigurationSource.Convention);
        derivedEntityBuilder.Property(Order.CustomerIdProperty, ConfigurationSource.Convention);

        var indexBuilder = baseEntityBuilder.HasIndex(
            [Order.IdProperty.Name, Order.CustomerIdProperty.Name], "NamedIndex", ConfigurationSource.Convention)!;

        Assert.NotNull(indexBuilder);
        Assert.Equal(
            CoreStrings.DuplicateNamedIndex("NamedIndex", "{'CustomerId', 'Id'}", typeof(SpecialOrder).Name, typeof(Order).Name),
            Assert.Throws<InvalidOperationException>(() => derivedEntityBuilder.HasIndex(
                [Order.CustomerIdProperty, Order.IdProperty], "NamedIndex", ConfigurationSource.Explicit)).Message);
    }

    [Fact]
    public void Named_index_throws_if_try_to_create_a_new_different_index_with_same_name_on_base_type()
    {
        var modelBuilder = CreateModelBuilder();
        var baseEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        var derivedEntityBuilder = modelBuilder.Entity(typeof(SpecialOrder), ConfigurationSource.Convention);
        derivedEntityBuilder.HasBaseType(baseEntityBuilder.Metadata, ConfigurationSource.Convention);
        derivedEntityBuilder.Property(Order.IdProperty, ConfigurationSource.Convention);
        derivedEntityBuilder.Property(Order.CustomerIdProperty, ConfigurationSource.Convention);

        var indexBuilder = derivedEntityBuilder.HasIndex(
            [Order.IdProperty.Name, Order.CustomerIdProperty.Name], "NamedIndex", ConfigurationSource.Convention)!;

        Assert.NotNull(indexBuilder);
        Assert.Equal(
            CoreStrings.DuplicateNamedIndex("NamedIndex", "{'CustomerId', 'Id'}", typeof(Order).Name, typeof(SpecialOrder).Name),
            Assert.Throws<InvalidOperationException>(() => baseEntityBuilder.HasIndex(
                [Order.CustomerIdProperty, Order.IdProperty], "NamedIndex", ConfigurationSource.Explicit)).Message);
    }

    [Fact]
    public void Can_promote_index_to_base()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        var derivedEntityBuilder = modelBuilder.Entity(typeof(SpecialOrder), ConfigurationSource.Convention);
        derivedEntityBuilder.HasBaseType(entityBuilder.Metadata, ConfigurationSource.Convention);
        derivedEntityBuilder.Property(Order.IdProperty, ConfigurationSource.Convention);
        derivedEntityBuilder.HasIndex([Order.IdProperty.Name], ConfigurationSource.DataAnnotation);

        var indexBuilder = entityBuilder.HasIndex([Order.IdProperty.Name], ConfigurationSource.Convention)!;
        Assert.Same(indexBuilder.Metadata.Properties.Single(), entityBuilder.Metadata.FindProperty(Order.IdProperty.Name));
        Assert.Same(indexBuilder.Metadata, entityBuilder.Metadata.FindIndex((IReadOnlyProperty)indexBuilder.Metadata.Properties.Single()));
        Assert.Empty(derivedEntityBuilder.Metadata.GetDeclaredIndexes());
    }

    [Fact]
    public void Can_promote_named_index_to_base()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        var derivedEntityBuilder = modelBuilder.Entity(typeof(SpecialOrder), ConfigurationSource.Convention);
        derivedEntityBuilder.HasBaseType(entityBuilder.Metadata, ConfigurationSource.Convention);
        derivedEntityBuilder.Property(Order.IdProperty, ConfigurationSource.Convention);
        derivedEntityBuilder.HasIndex([Order.IdProperty.Name], "IndexToPromote", ConfigurationSource.DataAnnotation);

        var indexBuilder = entityBuilder.HasIndex([Order.IdProperty.Name], "IndexToPromote", ConfigurationSource.Convention)!;
        Assert.Same(indexBuilder.Metadata.Properties.Single(), entityBuilder.Metadata.FindProperty(Order.IdProperty.Name));
        Assert.Same(indexBuilder.Metadata, entityBuilder.Metadata.FindIndex(indexBuilder.Metadata.Name!));
        Assert.Empty(derivedEntityBuilder.Metadata.GetDeclaredIndexes());
    }

    [Theory]
    [InlineData(ConfigurationSource.Convention)]
    [InlineData(ConfigurationSource.DataAnnotation)]
    [InlineData(ConfigurationSource.Explicit)]
    public void Can_promote_index_to_base_with_facets(ConfigurationSource configurationSource)
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        var derivedEntityBuilder = modelBuilder.Entity(typeof(SpecialOrder), ConfigurationSource.Convention);
        derivedEntityBuilder.HasBaseType(entityBuilder.Metadata, ConfigurationSource.Convention);
        derivedEntityBuilder.Property(Order.IdProperty, ConfigurationSource.Convention);
        derivedEntityBuilder.HasIndex([Order.IdProperty.Name], ConfigurationSource.DataAnnotation)
            !.IsUnique(true, configurationSource);

        var indexBuilder = entityBuilder.HasIndex([Order.IdProperty.Name], ConfigurationSource.Convention)!;
        Assert.Same(indexBuilder.Metadata.Properties.Single(), entityBuilder.Metadata.FindProperty(Order.IdProperty.Name));
        Assert.Same(indexBuilder.Metadata, entityBuilder.Metadata.FindIndex((IReadOnlyProperty)indexBuilder.Metadata.Properties.Single()));
        Assert.Equal(configurationSource == ConfigurationSource.Explicit, indexBuilder.Metadata.IsUnique);
        Assert.Empty(derivedEntityBuilder.Metadata.GetDeclaredIndexes());
    }

    [Theory]
    [InlineData(ConfigurationSource.Convention)]
    [InlineData(ConfigurationSource.DataAnnotation)]
    [InlineData(ConfigurationSource.Explicit)]
    public void Can_promote_named_index_to_base_with_facets(ConfigurationSource configurationSource)
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        var derivedEntityBuilder = modelBuilder.Entity(typeof(SpecialOrder), ConfigurationSource.Convention);
        derivedEntityBuilder.HasBaseType(entityBuilder.Metadata, ConfigurationSource.Convention);
        derivedEntityBuilder.Property(Order.IdProperty, ConfigurationSource.Convention);
        derivedEntityBuilder.HasIndex([Order.IdProperty.Name], "IndexToPromote", ConfigurationSource.DataAnnotation)
            !.IsUnique(true, configurationSource);

        var indexBuilder = entityBuilder.HasIndex([Order.IdProperty.Name], "IndexToPromote", ConfigurationSource.Convention)!;
        Assert.Same(indexBuilder.Metadata.Properties.Single(), entityBuilder.Metadata.FindProperty(Order.IdProperty.Name));
        Assert.Same(indexBuilder.Metadata, entityBuilder.Metadata.FindIndex(indexBuilder.Metadata.Name!));
        Assert.Equal(configurationSource == ConfigurationSource.Explicit, indexBuilder.Metadata.IsUnique);
        Assert.Empty(derivedEntityBuilder.Metadata.GetDeclaredIndexes());
    }

    [Fact]
    public void Can_configure_inherited_index()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        entityBuilder.Property(typeof(int), Order.IdProperty.Name, ConfigurationSource.Convention);
        entityBuilder.HasIndex([Order.IdProperty.Name], ConfigurationSource.Explicit);

        var derivedEntityBuilder = modelBuilder.Entity(typeof(SpecialOrder), ConfigurationSource.Convention);
        derivedEntityBuilder.HasBaseType(entityBuilder.Metadata, ConfigurationSource.Convention);

        var indexBuilder = derivedEntityBuilder.HasIndex([Order.IdProperty.Name], ConfigurationSource.DataAnnotation)!;

        Assert.Same(entityBuilder.Metadata.GetIndexes().Single(), indexBuilder.Metadata);
        Assert.NotNull(indexBuilder.IsUnique(true, ConfigurationSource.Convention));
        Assert.True(indexBuilder.Metadata.IsUnique);
    }

    [Fact]
    public void Can_create_index_on_inherited_property()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        entityBuilder.Property(typeof(int), Order.IdProperty.Name, ConfigurationSource.Convention);

        var derivedEntityBuilder = modelBuilder.Entity(typeof(SpecialOrder), ConfigurationSource.Convention);
        derivedEntityBuilder.HasBaseType(entityBuilder.Metadata, ConfigurationSource.Convention);

        var indexBuilder = derivedEntityBuilder.HasIndex([Order.IdProperty.Name], ConfigurationSource.DataAnnotation)!;

        Assert.Empty(entityBuilder.Metadata.GetIndexes());
        Assert.Same(derivedEntityBuilder.Metadata.GetDeclaredIndexes().Single(), indexBuilder.Metadata);
        Assert.Same(entityBuilder.Metadata, indexBuilder.Metadata.Properties.First().DeclaringType);
    }

    [Fact]
    public void Can_create_index_on_mix_of_inherited_properties()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        entityBuilder.Property(typeof(int), Order.IdProperty.Name, ConfigurationSource.Convention);

        var derivedEntityBuilder = modelBuilder.Entity(typeof(SpecialOrder), ConfigurationSource.Convention);
        derivedEntityBuilder.Property(typeof(string), SpecialOrder.SpecialtyProperty.Name, ConfigurationSource.Convention);
        derivedEntityBuilder.HasBaseType(entityBuilder.Metadata, ConfigurationSource.Convention);

        var indexBuilder = derivedEntityBuilder.HasIndex(
            [Order.IdProperty.Name, SpecialOrder.SpecialtyProperty.Name], ConfigurationSource.DataAnnotation)!;

        Assert.Empty(entityBuilder.Metadata.GetIndexes());
        Assert.Same(derivedEntityBuilder.Metadata.GetDeclaredIndexes().Single(), indexBuilder.Metadata);
        Assert.Collection(
            indexBuilder.Metadata.Properties,
            t1 => Assert.Same(entityBuilder.Metadata, t1.DeclaringType),
            t2 => Assert.Same(derivedEntityBuilder.Metadata, t2.DeclaringType));
    }

    [Fact]
    public void Index_returns_null_for_ignored_clr_properties()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        entityBuilder.Ignore(Order.CustomerIdProperty.Name, ConfigurationSource.Explicit);

        Assert.Null(entityBuilder.HasIndex([Order.IdProperty, Order.CustomerIdProperty], ConfigurationSource.DataAnnotation));
    }

    [Fact]
    public void Index_returns_null_for_ignored_property_names()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        entityBuilder.Ignore(Order.CustomerIdProperty.Name, ConfigurationSource.DataAnnotation);

        Assert.Null(
            entityBuilder.HasIndex([Order.IdProperty.Name, Order.CustomerIdProperty.Name], ConfigurationSource.Convention));
    }

    [Fact]
    public void Can_only_remove_lower_or_equal_source_index()
    {
        var modelBuilder = CreateModelBuilder();
        modelBuilder
            .Entity(typeof(Customer), ConfigurationSource.Explicit)
            .PrimaryKey([Customer.IdProperty, Customer.UniqueProperty], ConfigurationSource.Explicit);
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        var index = entityBuilder.HasIndex([Order.CustomerIdProperty.Name], ConfigurationSource.DataAnnotation)!;
        Assert.NotNull(index);

        Assert.Null(entityBuilder.HasNoIndex(index.Metadata, ConfigurationSource.Convention));
        Assert.NotNull(entityBuilder.HasNoIndex(index.Metadata, ConfigurationSource.DataAnnotation));

        Assert.Equal(Order.CustomerIdProperty.Name, entityBuilder.Metadata.GetProperties().Single().Name);
        Assert.Empty(entityBuilder.Metadata.GetIndexes());
    }

    [Fact]
    public void Removing_index_removes_unused_contained_shadow_properties()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        var shadowProperty = entityBuilder.Property(typeof(Guid), "Shadow", ConfigurationSource.Convention)!;

        var index = entityBuilder.HasIndex(
            [Order.CustomerIdProperty.Name, shadowProperty.Metadata.Name], ConfigurationSource.Convention)!;
        Assert.NotNull(index);

        Assert.NotNull(entityBuilder.HasNoIndex(index.Metadata, ConfigurationSource.DataAnnotation));

        Assert.Equal(Order.CustomerIdProperty.Name, entityBuilder.Metadata.GetProperties().Single().Name);
        Assert.Empty(entityBuilder.Metadata.GetIndexes());
    }

    [Fact]
    public void Removing_index_does_not_remove_contained_shadow_properties_if_referenced_elsewhere()
    {
        Test_removing_index_does_not_remove_contained_shadow_properties_if_referenced_elsewhere((entityBuilder, property)
            => entityBuilder.PrimaryKey([property.Name], ConfigurationSource.Convention));

        Test_removing_index_does_not_remove_contained_shadow_properties_if_referenced_elsewhere((entityBuilder, property)
            => entityBuilder.HasIndex([property.Name], ConfigurationSource.Convention));

        Test_removing_index_does_not_remove_contained_shadow_properties_if_referenced_elsewhere((entityBuilder, property)
            => entityBuilder.HasRelationship(
                typeof(Customer).FullName!,
                [Order.CustomerIdProperty.Name, property.Name],
                ConfigurationSource.Convention));

        Test_removing_index_does_not_remove_contained_shadow_properties_if_referenced_elsewhere((entityBuilder, property)
            => entityBuilder.Property(
                property.ClrType, ((IReadOnlyProperty)property).Name, ConfigurationSource.Explicit));
    }

    private void Test_removing_index_does_not_remove_contained_shadow_properties_if_referenced_elsewhere(
        Func<InternalEntityTypeBuilder, Property, object?> shadowConfig)
    {
        var modelBuilder = CreateModelBuilder();
        modelBuilder
            .Entity(typeof(Customer), ConfigurationSource.Explicit)
            .PrimaryKey([Customer.IdProperty, Customer.UniqueProperty], ConfigurationSource.Explicit);
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        var shadowProperty = entityBuilder.Property(typeof(Guid), "Shadow", ConfigurationSource.Convention)!;
        Assert.NotNull(shadowConfig(entityBuilder, shadowProperty.Metadata));

        var index = entityBuilder.HasIndex(
            [Order.CustomerIdProperty.Name, shadowProperty.Metadata.Name], ConfigurationSource.Convention)!;
        Assert.NotNull(index);

        Assert.NotNull(entityBuilder.HasNoIndex(index.Metadata, ConfigurationSource.DataAnnotation));

        Assert.Equal(1, entityBuilder.Metadata.GetProperties().Count(p => p.Name == shadowProperty.Metadata.Name));
        Assert.DoesNotContain(entityBuilder.Metadata.GetIndexes(), i => i.Properties.SequenceEqual(index.Metadata.Properties));
    }

    [Fact]
    public void Key_returns_same_instance_for_clr_properties()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        var keyBuilder = entityBuilder.HasKey([Order.IdProperty, Order.CustomerIdProperty], ConfigurationSource.DataAnnotation)!;

        Assert.NotNull(keyBuilder);
        Assert.Same(
            keyBuilder,
            entityBuilder.PrimaryKey([Order.IdProperty.Name, Order.CustomerIdProperty.Name], ConfigurationSource.Convention));
    }

    [Fact]
    public void Key_returns_same_instance_for_property_names()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        var keyBuilder = entityBuilder.PrimaryKey(
            [Order.IdProperty.Name, Order.CustomerIdProperty.Name], ConfigurationSource.Convention)!;

        Assert.NotNull(keyBuilder);
        Assert.Same(
            keyBuilder, entityBuilder.HasKey([Order.IdProperty, Order.CustomerIdProperty], ConfigurationSource.DataAnnotation));
    }

    [Fact]
    public void Key_sets_properties_to_required()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        entityBuilder.Property(Order.CustomerUniqueProperty, ConfigurationSource.Convention)!
            .IsRequired(false, ConfigurationSource.DataAnnotation);

        Assert.Null(entityBuilder.PrimaryKey([Order.IdProperty, Order.CustomerUniqueProperty], ConfigurationSource.Convention));

        Assert.NotNull(
            entityBuilder.PrimaryKey([Order.IdProperty, Order.CustomerUniqueProperty], ConfigurationSource.DataAnnotation));

        Assert.False(((IReadOnlyEntityType)entityBuilder.Metadata).FindProperty(Order.CustomerUniqueProperty)!.IsNullable);

        Assert.Null(
            entityBuilder.Property(Order.CustomerUniqueProperty, ConfigurationSource.Convention)!
                .IsRequired(false, ConfigurationSource.Convention));
        Assert.NotNull(
            entityBuilder.Property(Order.CustomerUniqueProperty, ConfigurationSource.Convention)!
                .IsRequired(false, ConfigurationSource.DataAnnotation));

        Assert.True(((IReadOnlyEntityType)entityBuilder.Metadata).FindProperty(Order.CustomerUniqueProperty)!.IsNullable);
        Assert.Null(entityBuilder.Metadata.FindPrimaryKey());
    }

    [Fact]
    public void Key_throws_for_property_names_if_they_do_not_exist()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        Assert.Equal(
            CoreStrings.NoPropertyType(Customer.UniqueProperty.Name, nameof(Order)),
            Assert.Throws<InvalidOperationException>(() =>
                entityBuilder.HasKey([Customer.UniqueProperty.Name], ConfigurationSource.Convention)).Message);
    }

    [Fact]
    public void Key_throws_for_derived_type()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        entityBuilder.HasKey([Order.IdProperty.Name, Order.CustomerIdProperty.Name], ConfigurationSource.Convention);

        var derivedEntityBuilder = modelBuilder.Entity(typeof(SpecialOrder), ConfigurationSource.Convention);
        derivedEntityBuilder.HasBaseType(entityBuilder.Metadata, ConfigurationSource.Convention);

        Assert.Equal(
            CoreStrings.DerivedEntityTypeKey(typeof(SpecialOrder).Name, typeof(Order).Name),
            Assert.Throws<InvalidOperationException>(() =>
                derivedEntityBuilder.HasKey(
                    [Order.IdProperty.Name, Order.CustomerIdProperty.Name], ConfigurationSource.DataAnnotation)).Message);
    }

    [Fact]
    public void Key_throws_for_derived_type_before_HasBase()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        entityBuilder.HasKey([Order.IdProperty.Name, Order.CustomerIdProperty.Name], ConfigurationSource.Convention);

        var derivedEntityBuilder = modelBuilder.Entity(typeof(SpecialOrder), ConfigurationSource.Convention);
        derivedEntityBuilder.HasKey([nameof(SpecialOrder.Specialty)], ConfigurationSource.Explicit);

        Assert.Equal(
            CoreStrings.DerivedEntityCannotHaveKeys(typeof(SpecialOrder).Name),
            Assert.Throws<InvalidOperationException>(() => derivedEntityBuilder.HasBaseType(
                entityBuilder.Metadata, ConfigurationSource.Explicit)).Message);
    }

    [Fact]
    public void Key_throws_for_property_names_for_shared_entity_type_if_they_do_not_exist()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order).Name, ConfigurationSource.Explicit);

        Assert.Equal(
            CoreStrings.NoPropertyType(Order.IdProperty.Name, nameof(Order) + " (Dictionary<string, object>)"),
            Assert.Throws<InvalidOperationException>(() => entityBuilder.HasKey(
                [Order.IdProperty.Name], ConfigurationSource.Convention)).Message);
    }

    [Fact]
    public void Key_works_for_property_names_for_shadow_entity_type()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        entityBuilder.Property(Order.CustomerIdProperty.PropertyType, Order.CustomerIdProperty.Name, ConfigurationSource.Convention);

        Assert.NotNull(entityBuilder.HasKey([Order.CustomerIdProperty.Name], ConfigurationSource.Convention));

        Assert.Equal(Order.CustomerIdProperty.Name, entityBuilder.Metadata.GetKeys().Single().Properties.Single().Name);
    }

    [Fact]
    public void Key_returns_null_for_ignored_clr_properties()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        entityBuilder.Ignore(Order.CustomerIdProperty.Name, ConfigurationSource.Explicit);

        Assert.Null(entityBuilder.HasKey([Order.IdProperty, Order.CustomerIdProperty], ConfigurationSource.DataAnnotation));
    }

    [Fact]
    public void Key_returns_null_for_ignored_property_names()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        entityBuilder.Ignore(Order.CustomerIdProperty.Name, ConfigurationSource.DataAnnotation);

        Assert.Null(
            entityBuilder.HasKey([Order.IdProperty.Name, Order.CustomerIdProperty.Name], ConfigurationSource.Convention));
    }

    [Fact]
    public void Can_only_remove_lower_or_equal_source_key()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        var key = entityBuilder.HasKey([Order.CustomerIdProperty.Name], ConfigurationSource.DataAnnotation)!;
        Assert.NotNull(key);

        Assert.Null(entityBuilder.HasNoKey(key.Metadata, ConfigurationSource.Convention));
        Assert.NotNull(entityBuilder.HasNoKey(key.Metadata, ConfigurationSource.DataAnnotation));

        Assert.Equal(Order.CustomerIdProperty.Name, entityBuilder.Metadata.GetProperties().Single().Name);
        Assert.Empty(entityBuilder.Metadata.GetKeys());
    }

    [Fact]
    public void Removing_key_removes_unused_contained_shadow_properties()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        var shadowProperty = entityBuilder.Property(typeof(Guid), "Shadow", ConfigurationSource.Convention)!;

        var key = entityBuilder.HasKey(
            [Order.CustomerIdProperty.Name, shadowProperty.Metadata.Name], ConfigurationSource.Convention)!;
        Assert.NotNull(key);

        Assert.NotNull(entityBuilder.HasNoKey(key.Metadata, ConfigurationSource.DataAnnotation));

        Assert.Equal(Order.CustomerIdProperty.Name, entityBuilder.Metadata.GetProperties().Single().Name);
        Assert.Empty(entityBuilder.Metadata.GetKeys());
    }

    [Fact]
    public void Removing_key_does_not_remove_contained_shadow_properties_if_referenced_elsewhere()
    {
        Test_removing_key_does_not_remove_contained_shadow_properties_if_referenced_elsewhere((entityBuilder, property)
            => entityBuilder.PrimaryKey(
                [entityBuilder.Property(typeof(int), "Shadow2", ConfigurationSource.Convention)!.Metadata.Name, property.Name],
                ConfigurationSource.Convention));

        Test_removing_key_does_not_remove_contained_shadow_properties_if_referenced_elsewhere((entityBuilder, property)
            => entityBuilder.HasIndex([property.Name], ConfigurationSource.Convention));

        Test_removing_key_does_not_remove_contained_shadow_properties_if_referenced_elsewhere((entityBuilder, property)
            => entityBuilder.HasRelationship(
                typeof(Customer).FullName!,
                [Order.CustomerIdProperty.Name, property.Name],
                ConfigurationSource.Convention));

        Test_removing_key_does_not_remove_contained_shadow_properties_if_referenced_elsewhere((entityBuilder, property)
            => entityBuilder.Property(typeof(Guid), "Shadow", ConfigurationSource.Explicit));
    }

    private void Test_removing_key_does_not_remove_contained_shadow_properties_if_referenced_elsewhere(
        Func<InternalEntityTypeBuilder, Property, object?> shadowConfig)
    {
        var modelBuilder = CreateModelBuilder();
        modelBuilder
            .Entity(typeof(Customer), ConfigurationSource.Explicit)
            .PrimaryKey([Customer.IdProperty, Customer.UniqueProperty], ConfigurationSource.Explicit);
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        var shadowProperty = entityBuilder.Property(typeof(Guid), "Shadow", ConfigurationSource.Convention)!;

        var key = entityBuilder.HasKey(
            [Order.CustomerIdProperty.Name, shadowProperty.Metadata.Name], ConfigurationSource.Convention)!;
        Assert.NotNull(key);

        Assert.NotNull(shadowConfig(entityBuilder, shadowProperty.Metadata));
        Assert.NotNull(entityBuilder.HasNoKey(key.Metadata, ConfigurationSource.DataAnnotation));

        Assert.Equal(1, entityBuilder.Metadata.GetProperties().Count(p => p.Name == shadowProperty.Metadata.Name));
        Assert.DoesNotContain(entityBuilder.Metadata.GetKeys(), foreignKey => foreignKey.Properties.SequenceEqual(key.Metadata.Properties));
    }

    [Fact]
    public void HasNoKey_can_override_lower_or_equal_source_key()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        var entityType = entityBuilder.Metadata;

        Assert.False(entityType.IsKeyless);

        Assert.NotNull(entityBuilder.HasKey([Order.CustomerIdProperty.Name], ConfigurationSource.Convention));
        Assert.False(entityType.IsKeyless);
        Assert.Equal(ConfigurationSource.Convention, entityType.GetIsKeylessConfigurationSource());

        Assert.NotNull(entityBuilder.HasKey([Order.CustomerIdProperty.Name], ConfigurationSource.DataAnnotation));
        Assert.False(entityType.IsKeyless);
        Assert.Equal(ConfigurationSource.DataAnnotation, entityType.GetIsKeylessConfigurationSource());

        Assert.NotNull(entityBuilder.HasNoKey(ConfigurationSource.DataAnnotation));
        Assert.True(entityType.IsKeyless);
        Assert.Equal(ConfigurationSource.DataAnnotation, entityType.GetIsKeylessConfigurationSource());
        Assert.Empty(entityType.GetKeys());

        Assert.Null(entityBuilder.HasKey([Order.CustomerIdProperty.Name], ConfigurationSource.Convention));
        Assert.Empty(entityType.GetKeys());

        Assert.NotNull(entityBuilder.HasKey([Order.CustomerIdProperty.Name], ConfigurationSource.Explicit));
        Assert.NotEmpty(entityType.GetKeys());

        Assert.Null(entityBuilder.HasNoKey(ConfigurationSource.DataAnnotation));
        Assert.False(entityType.IsKeyless);
        Assert.Equal(ConfigurationSource.Explicit, entityType.GetIsKeylessConfigurationSource());
        Assert.NotEmpty(entityType.GetKeys());

        Assert.Equal(
            CoreStrings.KeylessTypeExistingKey(nameof(Order), "{'CustomerId'}"),
            Assert.Throws<InvalidOperationException>(() => entityBuilder.HasNoKey(ConfigurationSource.Explicit)).Message);
        Assert.NotEmpty(entityType.GetKeys());
    }

    [Fact]
    public void HasKey_can_override_lower_or_equal_source_HasNoKey()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        var entityType = entityBuilder.Metadata;

        Assert.NotNull(entityBuilder.HasNoKey(ConfigurationSource.Convention));
        Assert.True(entityType.IsKeyless);
        Assert.Equal(ConfigurationSource.Convention, entityType.GetIsKeylessConfigurationSource());

        Assert.NotNull(entityBuilder.HasNoKey(ConfigurationSource.DataAnnotation));
        Assert.True(entityType.IsKeyless);
        Assert.Equal(ConfigurationSource.DataAnnotation, entityType.GetIsKeylessConfigurationSource());

        Assert.NotNull(entityBuilder.HasKey([Order.CustomerIdProperty.Name], ConfigurationSource.DataAnnotation));
        Assert.False(entityType.IsKeyless);
        Assert.Equal(ConfigurationSource.DataAnnotation, entityType.GetIsKeylessConfigurationSource());
        Assert.NotEmpty(entityType.GetKeys());

        var shadowProperty = entityBuilder.Property(typeof(Guid), "Shadow", ConfigurationSource.Convention)!;
        Assert.NotNull(entityBuilder.HasKey([shadowProperty.Metadata.Name], ConfigurationSource.Convention));

        Assert.Null(entityBuilder.HasNoKey(ConfigurationSource.Convention));
        Assert.Equal(2, entityType.GetKeys().Count());

        Assert.NotNull(entityBuilder.HasNoKey(ConfigurationSource.Explicit));
        Assert.Empty(entityType.GetKeys());

        Assert.Null(entityBuilder.HasKey([Order.CustomerIdProperty.Name], ConfigurationSource.DataAnnotation));
        Assert.True(entityType.IsKeyless);
        Assert.Equal(ConfigurationSource.Explicit, entityType.GetIsKeylessConfigurationSource());
        Assert.Empty(entityType.GetKeys());

        Assert.NotNull(entityBuilder.HasKey([Order.CustomerIdProperty.Name], ConfigurationSource.Explicit));
    }

    [Fact]
    public void PrimaryKey_returns_same_instance_for_clr_properties()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        var keyBuilder = entityBuilder.PrimaryKey(
            [Order.IdProperty, Order.CustomerIdProperty], ConfigurationSource.DataAnnotation)!;

        Assert.NotNull(keyBuilder);
        Assert.Same(
            keyBuilder,
            entityBuilder.HasKey([Order.IdProperty.Name, Order.CustomerIdProperty.Name], ConfigurationSource.Convention));

        Assert.Same(entityBuilder.Metadata.FindPrimaryKey(), entityBuilder.Metadata.GetKeys().Single());
    }

    [Fact]
    public void PrimaryKey_returns_same_instance_for_property_names()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        var keyBuilder = entityBuilder.HasKey(
            [Order.IdProperty.Name, Order.CustomerIdProperty.Name], ConfigurationSource.Convention)!;

        Assert.NotNull(keyBuilder);
        Assert.Same(
            keyBuilder,
            entityBuilder.PrimaryKey([Order.IdProperty, Order.CustomerIdProperty], ConfigurationSource.DataAnnotation));

        Assert.Same(entityBuilder.Metadata.FindPrimaryKey(), entityBuilder.Metadata.GetKeys().Single());
    }

    [Fact]
    public void PrimaryKey_throws_for_property_names_if_they_do_not_exist()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        Assert.Equal(
            CoreStrings.NoPropertyType(Customer.UniqueProperty.Name, nameof(Order)),
            Assert.Throws<InvalidOperationException>(() => entityBuilder.PrimaryKey(
                [Customer.UniqueProperty.Name], ConfigurationSource.Convention)).Message);
    }

    [Fact]
    public void PrimaryKey_throws_for_property_names_for_shared_entity_type_if_they_do_not_exist()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order).Name, ConfigurationSource.Explicit);

        Assert.Equal(
            CoreStrings.NoPropertyType(Order.IdProperty.Name, nameof(Order) + " (Dictionary<string, object>)"),
            Assert.Throws<InvalidOperationException>(() => entityBuilder.PrimaryKey(
                [Order.IdProperty.Name], ConfigurationSource.Convention)).Message);
    }

    [Fact]
    public void PrimaryKey_throws_for_derived_type()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        entityBuilder.PrimaryKey([Order.IdProperty.Name, Order.CustomerIdProperty.Name], ConfigurationSource.Convention);

        var derivedEntityBuilder = modelBuilder.Entity(typeof(SpecialOrder), ConfigurationSource.Convention);
        derivedEntityBuilder.HasBaseType(entityBuilder.Metadata, ConfigurationSource.Convention);

        Assert.Equal(
            CoreStrings.DerivedEntityTypeKey(typeof(SpecialOrder).Name, typeof(Order).Name),
            Assert.Throws<InvalidOperationException>(() =>
                derivedEntityBuilder.PrimaryKey(
                    [Order.IdProperty.Name, Order.CustomerIdProperty.Name], ConfigurationSource.DataAnnotation)).Message);
    }

    [Fact]
    public void PrimaryKey_works_for_property_names_for_shadow_entity_type()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        entityBuilder.Property(Order.CustomerIdProperty.PropertyType, Order.CustomerIdProperty.Name, ConfigurationSource.Convention);

        Assert.NotNull(entityBuilder.PrimaryKey([Order.CustomerIdProperty.Name], ConfigurationSource.Convention));

        Assert.Equal(Order.CustomerIdProperty.Name, entityBuilder.Metadata.FindPrimaryKey()!.Properties.Single().Name);
    }

    [Fact]
    public void PrimaryKey_returns_null_for_ignored_clr_properties()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        entityBuilder.Ignore(Order.CustomerIdProperty.Name, ConfigurationSource.Explicit);

        Assert.Null(entityBuilder.PrimaryKey([Order.IdProperty, Order.CustomerIdProperty], ConfigurationSource.DataAnnotation));
    }

    [Fact]
    public void PrimaryKey_returns_null_for_ignored_property_names()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        entityBuilder.Ignore(Order.CustomerIdProperty.Name, ConfigurationSource.DataAnnotation);

        Assert.Null(
            entityBuilder.PrimaryKey([Order.IdProperty.Name, Order.CustomerIdProperty.Name], ConfigurationSource.Convention));
    }

    [Fact]
    public void Can_only_override_lower_or_equal_source_primary_key()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        var entityType = entityBuilder.Metadata;

        var compositeKeyBuilder = entityBuilder.PrimaryKey(
            [Order.IdProperty, Order.CustomerIdProperty], ConfigurationSource.Convention)!;
        var simpleKeyBuilder = entityBuilder.PrimaryKey([Order.IdProperty], ConfigurationSource.Convention)!;

        Assert.NotNull(simpleKeyBuilder);
        Assert.NotEqual(compositeKeyBuilder, simpleKeyBuilder);
        Assert.Equal(Order.IdProperty.Name, entityType.GetKeys().Single().Properties.Single().Name);

        var simpleKeyBuilder2 = entityBuilder.HasKey([Order.IdProperty], ConfigurationSource.Explicit)!;
        Assert.Same(simpleKeyBuilder, simpleKeyBuilder2);

        var compositeKeyBuilder2 = entityBuilder.PrimaryKey(
            [Order.IdProperty, Order.CustomerIdProperty], ConfigurationSource.Convention)!;
        Assert.NotNull(compositeKeyBuilder2);
        Assert.NotEqual(compositeKeyBuilder, compositeKeyBuilder2);
        Assert.Same(compositeKeyBuilder2.Metadata, entityBuilder.Metadata.FindPrimaryKey());
        Assert.Equal(2, entityType.GetKeys().Count());

        Assert.NotNull(entityBuilder.PrimaryKey([Order.IdProperty, Order.CustomerIdProperty], ConfigurationSource.Explicit));

        Assert.Null(entityBuilder.PrimaryKey([Order.IdProperty], ConfigurationSource.DataAnnotation));
        Assert.Same(compositeKeyBuilder2.Metadata, entityBuilder.Metadata.FindPrimaryKey());
        Assert.Equal(2, entityType.GetKeys().Count());
    }

    [Fact]
    public void Can_only_override_existing_primary_key_explicitly()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        var entityType = entityBuilder.Metadata;

        Assert.Null(entityType.GetPrimaryKeyConfigurationSource());

        entityType.SetPrimaryKey(
            [
                entityType.AddProperty(Order.IdProperty, ConfigurationSource.Explicit)!,
                entityType.AddProperty(Order.CustomerIdProperty, ConfigurationSource.Explicit)!
            ],
            ConfigurationSource.Explicit);

        Assert.Equal(ConfigurationSource.Explicit, entityType.GetPrimaryKeyConfigurationSource());

        Assert.Null(entityBuilder.PrimaryKey([Order.IdProperty], ConfigurationSource.DataAnnotation));

        Assert.Equal(
            new[] { Order.IdProperty.Name, Order.CustomerIdProperty.Name },
            entityType.FindPrimaryKey()!.Properties.Select(p => p.Name).ToArray());

        Assert.NotNull(entityBuilder.PrimaryKey([Order.IdProperty], ConfigurationSource.Explicit));

        Assert.Equal(Order.IdProperty.Name, entityType.FindPrimaryKey()!.Properties.Single().Name);
    }

    [Fact]
    public void Changing_primary_key_removes_previously_referenced_primary_key_of_lower_or_equal_source()
    {
        var modelBuilder = CreateModelBuilder();
        var dependentEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        var principalEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit);
        var keyBuilder = principalEntityBuilder.PrimaryKey(
            [Customer.IdProperty, Customer.UniqueProperty], ConfigurationSource.Convention)!;
        var fkProperty1 = dependentEntityBuilder.Property(Order.CustomerIdProperty, ConfigurationSource.Convention)!.Metadata;
        var fkProperty2 = dependentEntityBuilder.Property(Order.CustomerUniqueProperty, ConfigurationSource.Convention)!.Metadata;

        dependentEntityBuilder.HasRelationship(principalEntityBuilder.Metadata, ConfigurationSource.DataAnnotation)!
            .HasPrincipalKey(keyBuilder.Metadata.Properties, ConfigurationSource.DataAnnotation)!
            .HasForeignKey([fkProperty1, fkProperty2], ConfigurationSource.Explicit);

        keyBuilder = principalEntityBuilder.PrimaryKey([Customer.IdProperty], ConfigurationSource.DataAnnotation)!;

        Assert.Same(keyBuilder.Metadata, principalEntityBuilder.Metadata.FindPrimaryKey());
        var fk = dependentEntityBuilder.Metadata.GetForeignKeys().Single();
        Assert.Equal([fkProperty1, fkProperty2], fk.Properties);
    }

    [Fact]
    public void Changing_primary_key_removes_previously_referenced_key_of_lower_or_equal_source()
    {
        var modelBuilder = CreateModelBuilder();
        var dependentEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        var principalEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit);
        dependentEntityBuilder.HasRelationship(principalEntityBuilder.Metadata, ConfigurationSource.DataAnnotation)!
            .HasForeignKey([Order.CustomerIdProperty, Order.CustomerUniqueProperty], ConfigurationSource.DataAnnotation);

        Assert.Null(principalEntityBuilder.Metadata.FindPrimaryKey());
        Assert.NotEqual(
            nameof(Customer.Id), dependentEntityBuilder.Metadata.GetForeignKeys().Single().PrincipalKey.Properties.First().Name);

        var keyBuilder = principalEntityBuilder.PrimaryKey(
            [Customer.IdProperty, Customer.UniqueProperty], ConfigurationSource.Convention)!;

        Assert.Same(keyBuilder.Metadata, dependentEntityBuilder.Metadata.GetForeignKeys().Single().PrincipalKey);
        Assert.Same(keyBuilder.Metadata, principalEntityBuilder.Metadata.GetKeys().Single());
    }

    [Fact]
    public void Changing_primary_key_does_not_remove_previously_explicitly_referenced_key()
    {
        var modelBuilder = CreateModelBuilder();
        var dependentEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        var principalEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit);
        var existingKeyBuilder = principalEntityBuilder.HasKey(
            [Customer.IdProperty, Customer.UniqueProperty], ConfigurationSource.Convention)!;
        dependentEntityBuilder.HasRelationship(principalEntityBuilder.Metadata, ConfigurationSource.Explicit)!
            .HasPrincipalKey(existingKeyBuilder.Metadata.Properties, ConfigurationSource.Explicit);

        var keyBuilder = principalEntityBuilder.PrimaryKey([Customer.IdProperty], ConfigurationSource.Explicit)!;

        Assert.Same(existingKeyBuilder.Metadata, dependentEntityBuilder.Metadata.GetForeignKeys().Single().PrincipalKey);
        Assert.Equal(2, principalEntityBuilder.Metadata.GetKeys().Count());
        Assert.Contains(keyBuilder.Metadata, principalEntityBuilder.Metadata.GetKeys());
    }

    [Fact]
    public void Property_returns_same_instance_for_clr_properties()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        var propertyBuilder = entityBuilder.Property(Order.IdProperty, ConfigurationSource.Explicit)!;

        Assert.NotNull(propertyBuilder);
        Assert.Same(propertyBuilder, entityBuilder.Property(typeof(int), Order.IdProperty.Name, ConfigurationSource.Explicit));
    }

    [Fact]
    public void Property_returns_same_instance_for_property_names()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        var propertyBuilder = entityBuilder.Property(Order.IdProperty.Name, ConfigurationSource.DataAnnotation)!;

        Assert.NotNull(propertyBuilder);
        Assert.Same(propertyBuilder, entityBuilder.Property(Order.IdProperty, ConfigurationSource.DataAnnotation));
    }

    [Fact]
    public void Property_returns_same_instance_if_type_matches()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        var propertyBuilder = entityBuilder.Property(Order.IdProperty, ConfigurationSource.DataAnnotation)!;
        Assert.NotNull(propertyBuilder);

        Assert.Same(
            propertyBuilder,
            entityBuilder.Property(
                typeof(int), Order.IdProperty.Name, typeConfigurationSource: ConfigurationSource.DataAnnotation,
                configurationSource: ConfigurationSource.DataAnnotation));

        Assert.Same(
            propertyBuilder,
            entityBuilder.Property(
                typeof(int), Order.IdProperty.Name, typeConfigurationSource: null,
                configurationSource: ConfigurationSource.Convention));

        Assert.Same(
            propertyBuilder,
            entityBuilder.Property(
                Order.IdProperty.Name, ConfigurationSource.Convention));

        Assert.Null(
            entityBuilder.Property(
                typeof(string), Order.IdProperty.Name, typeConfigurationSource: ConfigurationSource.Convention,
                configurationSource: ConfigurationSource.Convention));

        Assert.Equal([propertyBuilder.Metadata], entityBuilder.GetActualProperties([propertyBuilder.Metadata], null));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Property_returns_null_for_CLR_property_with_different_type_unless_explicit(bool alreadyMapped)
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        var existingBuilder = alreadyMapped ? entityBuilder.Property(Order.IdProperty, ConfigurationSource.Convention)! : null;
        Assert.Equal(alreadyMapped, entityBuilder.Metadata.FindProperty(Order.IdProperty.Name) != null);

        Assert.False(
            entityBuilder.CanHaveProperty(
                typeof(string), Order.IdProperty.Name, memberInfo: null, ConfigurationSource.Convention, ConfigurationSource.Convention));
        Assert.True(
            entityBuilder.CanHaveProperty(
                typeof(string), Order.IdProperty.Name, memberInfo: null, ConfigurationSource.Explicit, ConfigurationSource.Explicit));
        Assert.True(
            entityBuilder.CanHaveProperty(
                typeof(int), Order.IdProperty.Name, memberInfo: null, ConfigurationSource.Convention, ConfigurationSource.Convention));
        Assert.Null(entityBuilder.Property(typeof(string), Order.IdProperty.Name, ConfigurationSource.Convention));
        Assert.Null(entityBuilder.Property(typeof(string), Order.IdProperty.Name, ConfigurationSource.DataAnnotation));

        Assert.Same(existingBuilder?.Metadata, entityBuilder.Metadata.FindProperty(Order.IdProperty.Name));

        Assert.Equal(
            CoreStrings.PropertyWrongClrType(Order.IdProperty.Name, nameof(Order), "int", "string"),
            Assert.Throws<InvalidOperationException>(
                () => entityBuilder.Property(typeof(string), Order.IdProperty.Name, ConfigurationSource.Explicit)).Message);

        Assert.Equal(
            CoreStrings.PropertyWrongClrType(Order.IdProperty.Name, nameof(Order), "int", "string"),
            Assert.Throws<InvalidOperationException>(
                () => entityBuilder.Property(
                    typeof(string), Order.IdProperty.Name, typeConfigurationSource: ConfigurationSource.Convention,
                    configurationSource: ConfigurationSource.Explicit)).Message);

        Assert.Equal(
            CoreStrings.PropertyWrongClrType(Order.IdProperty.Name, nameof(Order), "int", "string"),
            Assert.Throws<InvalidOperationException>(
                () => entityBuilder.Property(
                    typeof(string), Order.IdProperty.Name, typeConfigurationSource: ConfigurationSource.Explicit,
                    configurationSource: ConfigurationSource.Convention)).Message);

        // Without a type configuration source the type of the CLR member is used
        var propertyBuilder = entityBuilder.Property(
            typeof(string), Order.IdProperty.Name, typeConfigurationSource: null, configurationSource: ConfigurationSource.Convention)!;
        Assert.Equal(typeof(int), propertyBuilder.Metadata.ClrType);
    }

    [Fact]
    public void CanHaveProperty_agrees_with_Property()
    {
        // Existing CLR property, same type
        AssertCanHavePropertyAgrees(
            typeof(Order), b => b.Property(Order.IdProperty, ConfigurationSource.Convention),
            typeof(int), Order.IdProperty.Name, ConfigurationSource.Convention, ConfigurationSource.Convention, expected: true);

        // Existing CLR property, other type
        AssertCanHavePropertyAgrees(
            typeof(Order), b => b.Property(Order.IdProperty, ConfigurationSource.Convention),
            typeof(string), Order.IdProperty.Name, ConfigurationSource.DataAnnotation, ConfigurationSource.DataAnnotation,
            expected: false);

        // CLR member not in the model, other type
        AssertCanHavePropertyAgrees(
            typeof(Order), _ => { },
            typeof(string), Order.IdProperty.Name, ConfigurationSource.DataAnnotation, ConfigurationSource.DataAnnotation,
            expected: false);

        // Existing shadow property, other type with a type configuration source that overrides
        AssertCanHavePropertyAgrees(
            typeof(Order), b => b.Property(typeof(int), "Shadow", ConfigurationSource.Convention),
            typeof(string), "Shadow", ConfigurationSource.Convention, ConfigurationSource.Convention, expected: true);

        // Existing shadow property, other type with a type configuration source that doesn't override
        AssertCanHavePropertyAgrees(
            typeof(Order), b => b.Property(typeof(int), "Shadow", ConfigurationSource.Explicit),
            typeof(string), "Shadow", ConfigurationSource.Convention, ConfigurationSource.Convention, expected: false);

        // New shadow property without a configuration source
        AssertCanHavePropertyAgrees(
            typeof(Order), _ => { },
            typeof(string), "Shadow", typeConfigurationSource: null, configurationSource: null, expected: false);

        // New shadow property
        AssertCanHavePropertyAgrees(
            typeof(Order), _ => { },
            typeof(string), "Shadow", ConfigurationSource.Convention, ConfigurationSource.Convention, expected: true);

        // Existing shadow property replaced by an indexer property
        var entityBuilder = CreateModelBuilder().Entity(typeof(IndexedClass), ConfigurationSource.Explicit)!;
        entityBuilder.Property(typeof(int), IndexedClass.IndexerPropertyName, ConfigurationSource.Convention);
        Assert.True(
            entityBuilder.CanHaveProperty(
                typeof(string), IndexedClass.IndexerPropertyName, entityBuilder.Metadata.FindIndexerPropertyInfo(),
                ConfigurationSource.DataAnnotation, ConfigurationSource.DataAnnotation));
        Assert.NotNull(
            entityBuilder.IndexerProperty(typeof(string), IndexedClass.IndexerPropertyName, ConfigurationSource.DataAnnotation));
    }

    private void AssertCanHavePropertyAgrees(
        Type entityType,
        Action<InternalEntityTypeBuilder> setup,
        Type propertyType,
        string propertyName,
        ConfigurationSource? typeConfigurationSource,
        ConfigurationSource? configurationSource,
        bool expected)
    {
        var entityBuilder = CreateModelBuilder().Entity(entityType, ConfigurationSource.Explicit)!;
        setup(entityBuilder);

        Assert.Equal(
            expected,
            entityBuilder.CanHaveProperty(
                propertyType, propertyName, memberInfo: null, typeConfigurationSource, configurationSource));
        Assert.Equal(
            expected,
            entityBuilder.Property(propertyType, propertyName, typeConfigurationSource, configurationSource) != null);
    }

    [Fact]
    public void GetActualProperties_resolves_complex_property_no_longer_in_model()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(EntityWithComplexProperty), ConfigurationSource.Explicit);

        var originalComplexBuilder = entityBuilder.ComplexProperty(
            EntityWithComplexProperty.DetailsProperty, complexTypeName: null, collection: false, ConfigurationSource.Explicit)!;
        Assert.NotNull(originalComplexBuilder);
        var stale = originalComplexBuilder.Metadata;

        Assert.NotNull(entityBuilder.HasNoComplexProperty(stale, ConfigurationSource.Explicit));
        Assert.False(stale.IsInModel);

        var newComplexBuilder = entityBuilder.ComplexProperty(
            EntityWithComplexProperty.DetailsProperty, complexTypeName: null, collection: false, ConfigurationSource.Explicit)!;
        Assert.NotNull(newComplexBuilder);
        Assert.NotSame(stale, newComplexBuilder.Metadata);

        var resolved = entityBuilder.GetActualProperties([stale], null);
        Assert.NotNull(resolved);
        Assert.Same(newComplexBuilder.Metadata, resolved[0]);
    }

    [Fact]
    public void Property_returns_null_for_complex_type_CLR_property_with_different_type_unless_explicit()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(EntityWithComplexProperty), ConfigurationSource.Explicit);
        var complexTypeBuilder = entityBuilder.ComplexProperty(
            EntityWithComplexProperty.DetailsProperty, complexTypeName: null, collection: false, ConfigurationSource.Explicit)!
            .Metadata.ComplexType.Builder;

        var nameProperty = typeof(ComplexDetails).GetProperty(nameof(ComplexDetails.Name))!;
        Assert.False(
            complexTypeBuilder.CanHaveProperty(
                typeof(int), nameProperty.Name, memberInfo: null, ConfigurationSource.Convention, ConfigurationSource.Convention));
        Assert.Null(complexTypeBuilder.Property(typeof(int), nameProperty.Name, ConfigurationSource.Convention));
        Assert.Null(complexTypeBuilder.Metadata.FindProperty(nameProperty.Name));

        var propertyBuilder = complexTypeBuilder.Property(nameProperty, ConfigurationSource.Convention)!;

        Assert.False(
            complexTypeBuilder.CanHaveProperty(
                typeof(int), nameProperty.Name, memberInfo: null, ConfigurationSource.Convention, ConfigurationSource.Convention));
        Assert.Null(complexTypeBuilder.Property(typeof(int), nameProperty.Name, ConfigurationSource.Convention));
        Assert.Same(propertyBuilder.Metadata, complexTypeBuilder.Metadata.FindProperty(nameProperty.Name));
        Assert.Equal(typeof(string), propertyBuilder.Metadata.ClrType);

        Assert.Equal(
            CoreStrings.PropertyWrongClrType(
                nameProperty.Name, complexTypeBuilder.Metadata.DisplayName(), "string", "int"),
            Assert.Throws<InvalidOperationException>(
                () => complexTypeBuilder.Property(typeof(int), nameProperty.Name, ConfigurationSource.Explicit)).Message);
    }

    private class EntityWithIntDiscriminator
    {
        public static readonly PropertyInfo DiscriminatorProperty =
            typeof(EntityWithIntDiscriminator).GetProperty(nameof(Discriminator))!;

        public int Id { get; set; }
        public int Discriminator { get; set; }
    }

    private class EntityWithComplexProperty
    {
        public static readonly PropertyInfo DetailsProperty =
            typeof(EntityWithComplexProperty).GetProperty(nameof(Details))!;

        public int Id { get; set; }
        public ComplexDetails Details { get; set; } = null!;
    }

    private class ComplexDetails
    {
        public string Name { get; set; } = null!;
        public int Rank { get; set; }
    }

    [Fact]
    public void Can_add_indexed_property()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(IndexedClass), ConfigurationSource.Explicit);

        var propertyBuilder = entityBuilder.IndexerProperty(
            typeof(string), IndexedClass.IndexerPropertyName, ConfigurationSource.DataAnnotation)!;

        Assert.NotNull(propertyBuilder);
    }

    [Fact]
    public void Property_returns_same_instance_for_existing_index_property()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(IndexedClass), ConfigurationSource.Explicit);

        var propertyBuilder = entityBuilder.IndexerProperty(
            typeof(string), IndexedClass.IndexerPropertyName, ConfigurationSource.DataAnnotation)!;

        Assert.NotNull(propertyBuilder);
        Assert.Same(
            propertyBuilder,
            entityBuilder.Property(typeof(string), IndexedClass.IndexerPropertyName, ConfigurationSource.Convention));

        Assert.Same(
            propertyBuilder,
            entityBuilder.Property(IndexedClass.IndexerPropertyName, ConfigurationSource.Convention));

        Assert.Null(entityBuilder.Property(typeof(int), IndexedClass.IndexerPropertyName, ConfigurationSource.Convention));
    }

    [Fact]
    public void Property_removes_existing_index_property_for_higher_source_if_type_mismatch()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(IndexedClass), ConfigurationSource.Explicit);

        var propertyBuilder = entityBuilder.IndexerProperty(
            typeof(string), IndexedClass.IndexerPropertyName, ConfigurationSource.Convention)!;

        Assert.NotNull(propertyBuilder);
        Assert.True(propertyBuilder.Metadata.IsIndexerProperty());
        Assert.False(propertyBuilder.Metadata.IsShadowProperty());

        var replacedPropertyBuilder = entityBuilder.Property(
            typeof(int), IndexedClass.IndexerPropertyName, ConfigurationSource.DataAnnotation)!;

        Assert.NotNull(replacedPropertyBuilder);
        Assert.NotSame(propertyBuilder, replacedPropertyBuilder);
        Assert.True(replacedPropertyBuilder.Metadata.IsIndexerProperty());
        Assert.False(replacedPropertyBuilder.Metadata.IsShadowProperty());
    }

    [Fact]
    public void Indexer_property_removes_existing_shadow_property_for_higher_source()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(IndexedClass), ConfigurationSource.Explicit);

        var shadowPropertyBuilder = entityBuilder.Property(
            typeof(int), IndexedClass.IndexerPropertyName, ConfigurationSource.Convention)!;

        Assert.NotNull(shadowPropertyBuilder);
        Assert.True(shadowPropertyBuilder.Metadata.IsShadowProperty());

        var replacedPropertyBuilder = entityBuilder.IndexerProperty(
            typeof(string), IndexedClass.IndexerPropertyName, ConfigurationSource.DataAnnotation)!;

        Assert.NotNull(replacedPropertyBuilder);
        Assert.NotSame(shadowPropertyBuilder, replacedPropertyBuilder);
        Assert.True(replacedPropertyBuilder.Metadata.IsIndexerProperty());
        Assert.False(replacedPropertyBuilder.Metadata.IsShadowProperty());
    }

    [Fact]
    public void Indexer_property_throws_when_entityType_is_not_indexer()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        Assert.Equal(
            CoreStrings.NonIndexerEntityType(IndexedClass.IndexerPropertyName, nameof(Order), typeof(string).ShortDisplayName()),
            Assert.Throws<InvalidOperationException>(() => entityBuilder.IndexerProperty(
                typeof(string), IndexedClass.IndexerPropertyName, ConfigurationSource.Convention)).Message);
    }

    [Fact]
    public void Property_throws_for_navigation()
    {
        var modelBuilder = CreateModelBuilder();
        var principalEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit);
        var dependentEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        dependentEntityBuilder.HasRelationship(principalEntityBuilder.Metadata, ConfigurationSource.Explicit)!.HasNavigation(
            Order.CustomerProperty.Name,
            pointsToPrincipal: true,
            ConfigurationSource.Explicit)!.HasNavigation(
            Customer.OrdersProperty.Name,
            pointsToPrincipal: false,
            ConfigurationSource.Explicit);

        Assert.Equal(
            CoreStrings.ConflictingPropertyOrNavigationWithKind(
                nameof(Order.Customer), nameof(Order), "navigation"),
            Assert.Throws<InvalidOperationException>(() => dependentEntityBuilder
                .Property(Order.CustomerProperty, ConfigurationSource.Explicit)).Message);
    }

    [Fact]
    public void Property_returns_null_for_convention_navigation_with_different_type()
    {
        var modelBuilder = CreateModelBuilder();
        var principalEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit);
        var dependentEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        dependentEntityBuilder.HasRelationship(principalEntityBuilder.Metadata, ConfigurationSource.Convention)!.HasNavigation(
            Order.CustomerProperty.Name,
            pointsToPrincipal: true,
            ConfigurationSource.Convention);

        Assert.False(
            dependentEntityBuilder.CanHaveProperty(
                typeof(string), Order.CustomerProperty.Name, memberInfo: null, ConfigurationSource.Convention,
                ConfigurationSource.Convention));
        Assert.Null(dependentEntityBuilder.Property(typeof(string), Order.CustomerProperty.Name, ConfigurationSource.Convention));

        Assert.NotNull(dependentEntityBuilder.Metadata.FindNavigation(Order.CustomerProperty.Name));
        Assert.Null(dependentEntityBuilder.Metadata.FindProperty(Order.CustomerProperty.Name));
    }

    [Fact]
    public void Cannot_add_shadow_property_without_type()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        Assert.Equal(
            CoreStrings.NoPropertyType("Shadow", nameof(Order)),
            Assert.Throws<InvalidOperationException>(() => entityBuilder.Property("Shadow", ConfigurationSource.DataAnnotation))
                .Message);
    }

    [Theory]
    [InlineData(ConfigurationSource.Convention)]
    [InlineData(ConfigurationSource.DataAnnotation)]
    [InlineData(ConfigurationSource.Explicit)]
    public void Can_promote_property_to_base(ConfigurationSource configurationSource)
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        var derivedEntityBuilder = modelBuilder.Entity(typeof(SpecialOrder), ConfigurationSource.Convention);
        derivedEntityBuilder.HasBaseType(entityBuilder.Metadata, ConfigurationSource.Convention);
        var derivedProperty = derivedEntityBuilder.Property(typeof(int), "byte", ConfigurationSource.DataAnnotation)!;
        derivedProperty.IsConcurrencyToken(true, configurationSource);
        derivedProperty.HasMaxLength(1, ConfigurationSource.Explicit);
        var derivedEntityBuilder2 = modelBuilder.Entity(typeof(BackOrder), ConfigurationSource.Convention);
        derivedEntityBuilder2.HasBaseType(entityBuilder.Metadata, ConfigurationSource.Convention);
        var derivedProperty2 = derivedEntityBuilder2.Property(typeof(byte), "byte", ConfigurationSource.Convention)!;
        derivedProperty2.HasMaxLength(2, ConfigurationSource.Convention);

        var propertyBuilder = entityBuilder.Property(typeof(int), "byte", ConfigurationSource.Convention)!;
        Assert.Same(propertyBuilder.Metadata, entityBuilder.Metadata.FindProperty("byte"));
        Assert.Null(entityBuilder.Ignore("byte", ConfigurationSource.Convention));
        Assert.Empty(derivedEntityBuilder.Metadata.GetDeclaredProperties());
        Assert.Empty(derivedEntityBuilder2.Metadata.GetDeclaredProperties());
        Assert.Equal(typeof(int), propertyBuilder.Metadata.ClrType);
        Assert.Equal(configurationSource == ConfigurationSource.Explicit, propertyBuilder.Metadata.IsConcurrencyToken);
        Assert.Equal(1, propertyBuilder.Metadata.GetMaxLength());
    }

    [Fact]
    public void Can_configure_inherited_property()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        entityBuilder.Property(typeof(int), nameof(SpecialOrder.Specialty), ConfigurationSource.Explicit)!
            .IsConcurrencyToken(false, ConfigurationSource.Convention);

        var derivedEntityBuilder = modelBuilder.Entity(typeof(SpecialOrder), ConfigurationSource.Convention);
        derivedEntityBuilder.HasBaseType(entityBuilder.Metadata, ConfigurationSource.Convention);

        var propertyBuilder = derivedEntityBuilder.Property(
            typeof(int), nameof(SpecialOrder.Specialty), ConfigurationSource.DataAnnotation)!;

        Assert.Same(entityBuilder.Metadata.FindProperty(nameof(SpecialOrder.Specialty)), propertyBuilder.Metadata);
        Assert.NotNull(propertyBuilder.IsConcurrencyToken(true, ConfigurationSource.Convention));
        Assert.True(propertyBuilder.Metadata.IsConcurrencyToken);
        Assert.Same(typeof(int), propertyBuilder.Metadata.ClrType);

        Assert.Null(derivedEntityBuilder.Property(typeof(string), nameof(SpecialOrder.Specialty), ConfigurationSource.DataAnnotation));

        Assert.Null(entityBuilder.Metadata.FindPrimaryKey());
        Assert.NotNull(entityBuilder.PrimaryKey([propertyBuilder.Metadata.Name], ConfigurationSource.Explicit));
        propertyBuilder = derivedEntityBuilder.Property(typeof(string), nameof(SpecialOrder.Specialty), ConfigurationSource.Explicit)!;

        Assert.Same(typeof(string), propertyBuilder.Metadata.ClrType);
        Assert.Same(entityBuilder.Metadata, propertyBuilder.Metadata.DeclaringType);
        Assert.NotNull(entityBuilder.Metadata.FindPrimaryKey());
    }

    [Fact]
    public void Can_reuniquify_temporary_properties_with_same_names()
    {
        var modelBuilder = CreateModelBuilder();
        var principalEntityBuilder = modelBuilder.Entity(nameof(Customer), ConfigurationSource.Explicit);
        var principalKey = principalEntityBuilder.HasKey(
        [
            principalEntityBuilder.Property(typeof(int), "Id", ConfigurationSource.Explicit)!.Metadata,
            principalEntityBuilder.Property(typeof(int), "AlternateId", ConfigurationSource.Explicit)!.Metadata
        ], ConfigurationSource.Explicit)!.Metadata;
        var dependentEntityBuilder = modelBuilder.Entity(nameof(Order), ConfigurationSource.Explicit);
        var foreignKey = dependentEntityBuilder.HasRelationship(
            principalEntityBuilder.Metadata,
            [
                dependentEntityBuilder.Property(typeof(int), "AlternateId", ConfigurationSource.Convention)!.Metadata,
                dependentEntityBuilder.Property(typeof(int), "AlternateId1", ConfigurationSource.Convention)!.Metadata
            ],
            principalKey, ConfigurationSource.Convention)!.Metadata;

        Assert.True(dependentEntityBuilder.ShouldReuniquifyTemporaryProperties(foreignKey));

        var newFkProperties = foreignKey.Builder.HasForeignKey((IReadOnlyList<Property>?)null, ConfigurationSource.Convention)!
            .Metadata.Properties;

        Assert.Equal("CustomerId", newFkProperties[0].Name);
        Assert.Equal("CustomerAlternateId", newFkProperties[1].Name);
        Assert.Equal(2, dependentEntityBuilder.Metadata.GetProperties().Count());
    }

    [Fact]
    public void Can_reuniquify_temporary_properties_with_same_names_different_types_in_two_passes()
    {
        var modelBuilder = CreateModelBuilder();
        var principalEntityBuilder = modelBuilder.Entity(nameof(Customer), ConfigurationSource.Explicit);
        var principalKey = principalEntityBuilder.HasKey(
        [
            principalEntityBuilder.Property(typeof(int), "Id", ConfigurationSource.Explicit)!.Metadata,
            principalEntityBuilder.Property(typeof(Guid), "AlternateId", ConfigurationSource.Explicit)!.Metadata
        ], ConfigurationSource.Explicit)!.Metadata;
        var dependentEntityBuilder = modelBuilder.Entity(nameof(Order), ConfigurationSource.Explicit);
        var foreignKey = dependentEntityBuilder.HasRelationship(
            principalEntityBuilder.Metadata,
            [
                dependentEntityBuilder.Property(typeof(int), "AlternateId", ConfigurationSource.Convention)!.Metadata,
                dependentEntityBuilder.Property(typeof(Guid), "Id", ConfigurationSource.Convention)!.Metadata
            ],
            principalKey, ConfigurationSource.Convention)!.Metadata;

        Assert.True(dependentEntityBuilder.ShouldReuniquifyTemporaryProperties(foreignKey));

        var newFkProperties = foreignKey.Builder.HasForeignKey((IReadOnlyList<Property>?)null, ConfigurationSource.Convention)!
            .Metadata.Properties;

        Assert.Equal("CustomerId", newFkProperties[0].Name);
        Assert.Equal("CustomerAlternateId", newFkProperties[1].Name);
        Assert.Equal(2, dependentEntityBuilder.Metadata.GetProperties().Count());
    }

    [Fact]
    public void Can_reuniquify_temporary_properties_avoiding_unmapped_clr_properties()
    {
        var modelBuilder = CreateModelBuilder();
        var principalEntityBuilder = modelBuilder.Entity(nameof(Customer), ConfigurationSource.Explicit);
        var principalKey = principalEntityBuilder.HasKey(
        [
            principalEntityBuilder.Property(typeof(int), "Id", ConfigurationSource.Explicit)!.Metadata,
            principalEntityBuilder.Property(typeof(int), "Unique", ConfigurationSource.Explicit)!.Metadata
        ], ConfigurationSource.Explicit)!.Metadata;
        var dependentEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        var foreignKey = dependentEntityBuilder.HasRelationship(
            principalEntityBuilder.Metadata,
            [
                dependentEntityBuilder.Property(typeof(int), "Id1", ConfigurationSource.Convention)!.Metadata,
                dependentEntityBuilder.Property(typeof(int), "Id2", ConfigurationSource.Convention)!.Metadata
            ],
            principalKey, ConfigurationSource.Convention)!.Metadata;

        Assert.True(dependentEntityBuilder.ShouldReuniquifyTemporaryProperties(foreignKey));

        var newFkProperties = foreignKey.Builder.HasForeignKey((IReadOnlyList<Property>?)null, ConfigurationSource.Convention)!
            .Metadata.Properties;

        Assert.Equal("CustomerId1", newFkProperties[0].Name);
        Assert.Equal("CustomerUnique1", newFkProperties[1].Name);
        Assert.Equal(2, dependentEntityBuilder.Metadata.GetProperties().Count());
    }

    [Theory, MemberData(
         nameof(DataGenerator.GetCombinations),
         [new[] { typeof(ConfigurationSource), typeof(ConfigurationSource) }],
         MemberType = typeof(DataGenerator))]
    public void Can_ignore_property_in_hierarchy(ConfigurationSource ignoreSource, ConfigurationSource addSource)
    {
        VerifyIgnoreProperty(typeof(Order), ignoreSource, addSource, ignoredFirst: true, setBaseFirst: true);
        VerifyIgnoreProperty(typeof(SpecialOrder), ignoreSource, addSource, ignoredFirst: true, setBaseFirst: true);
        VerifyIgnoreProperty(typeof(ExtraSpecialOrder), ignoreSource, addSource, ignoredFirst: true, setBaseFirst: true);
        VerifyIgnoreProperty(typeof(Order), ignoreSource, addSource, ignoredFirst: false, setBaseFirst: true);
        VerifyIgnoreProperty(typeof(SpecialOrder), ignoreSource, addSource, ignoredFirst: false, setBaseFirst: true);
        VerifyIgnoreProperty(typeof(ExtraSpecialOrder), ignoreSource, addSource, ignoredFirst: false, setBaseFirst: true);

        VerifyIgnoreProperty(typeof(Order), ignoreSource, addSource, ignoredFirst: true, setBaseFirst: false);
        VerifyIgnoreProperty(typeof(SpecialOrder), ignoreSource, addSource, ignoredFirst: true, setBaseFirst: false);
        VerifyIgnoreProperty(typeof(ExtraSpecialOrder), ignoreSource, addSource, ignoredFirst: true, setBaseFirst: false);
        VerifyIgnoreProperty(typeof(Order), ignoreSource, addSource, ignoredFirst: false, setBaseFirst: false);
        VerifyIgnoreProperty(typeof(SpecialOrder), ignoreSource, addSource, ignoredFirst: false, setBaseFirst: false);
        VerifyIgnoreProperty(typeof(ExtraSpecialOrder), ignoreSource, addSource, ignoredFirst: false, setBaseFirst: false);
    }

    private void VerifyIgnoreProperty(
        Type ignoredOnType,
        ConfigurationSource ignoreConfigurationSource,
        ConfigurationSource addConfigurationSource,
        bool ignoredFirst,
        bool setBaseFirst)
        => VerifyIgnoreMember(
            ignoredOnType, ignoreConfigurationSource, addConfigurationSource, ignoredFirst, setBaseFirst,
            et => et.Metadata.FindProperty(Order.CustomerIdProperty.Name) != null,
            et => et.Property(Order.CustomerIdProperty, addConfigurationSource) != null,
            modelBuilder => modelBuilder.Entity(typeof(Order), ConfigurationSource.Convention)!.HasRelationship(
                modelBuilder.Entity(typeof(Customer), ConfigurationSource.Convention)!.Metadata,
                Order.CustomerProperty,
                Customer.OrdersProperty,
                ConfigurationSource.Convention),
            Order.CustomerIdProperty.Name);

    private void VerifyIgnoreMember(
        Type ignoredOnType,
        ConfigurationSource ignoreConfigurationSource,
        ConfigurationSource addConfigurationSource,
        bool ignoredFirst,
        bool setBaseFirst,
        Func<InternalEntityTypeBuilder, bool> findMember,
        Func<InternalEntityTypeBuilder, bool> addMember,
        Action<InternalModelBuilder> configureModel,
        string memberToIgnore)
    {
        var testModelBuilder = CreateConventionlessModelBuilder();
        var modelBuilder = (InternalModelBuilder)testModelBuilder.GetInfrastructure();
        configureModel(modelBuilder);
        var customerTypeBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Convention)!;
        customerTypeBuilder.PrimaryKey([Customer.IdProperty], ConfigurationSource.Convention);
        var productTypeBuilder = modelBuilder.Entity(typeof(Product), ConfigurationSource.Convention)!;
        productTypeBuilder.PrimaryKey([Product.IdProperty], ConfigurationSource.Convention);
        customerTypeBuilder.Ignore(Customer.NotCollectionOrdersProperty.Name, ConfigurationSource.Convention);
        customerTypeBuilder.Ignore(Customer.SpecialOrdersProperty.Name, ConfigurationSource.Convention);
        customerTypeBuilder.Ignore(Customer.UniqueProperty.Name, ConfigurationSource.Convention);

        if (setBaseFirst)
        {
            ConfigureOrdersHierarchy(modelBuilder);
        }

        var ignoredEntityTypeBuilder = modelBuilder.Entity(ignoredOnType, ConfigurationSource.Convention)!;
        var addedEntityTypeBuilder = modelBuilder.Entity(typeof(SpecialOrder), ConfigurationSource.Convention)!;

        var exceptionExpected = ignoredOnType == typeof(ExtraSpecialOrder)
            && (ignoreConfigurationSource == ConfigurationSource.Explicit
                || (!ignoredFirst && setBaseFirst));

        var expectedAdded = ignoredOnType == typeof(ExtraSpecialOrder)
            || (addConfigurationSource.Overrides(ignoreConfigurationSource)
                && (ignoreConfigurationSource != addConfigurationSource
                    || (ignoreConfigurationSource == ConfigurationSource.Explicit
                        && (ignoredFirst || ignoredOnType != typeof(SpecialOrder)))));

        var expectedIgnored = (ignoredOnType != typeof(SpecialOrder)
                || !expectedAdded)
            && !exceptionExpected;

        if (ignoredFirst)
        {
            Assert.NotNull(ignoredEntityTypeBuilder.Ignore(memberToIgnore, ignoreConfigurationSource));
            Assert.Equal(
                expectedAdded || (!setBaseFirst && ignoredOnType != typeof(SpecialOrder)), addMember(addedEntityTypeBuilder));
        }
        else
        {
            Assert.True(addMember(addedEntityTypeBuilder));
            if (exceptionExpected
                && setBaseFirst)
            {
                Assert.Equal(
                    CoreStrings.InheritedPropertyCannotBeIgnored(
                        memberToIgnore, typeof(ExtraSpecialOrder).ShortDisplayName(),
                        typeof(SpecialOrder).ShortDisplayName()),
                    Assert.Throws<InvalidOperationException>(() => ignoredEntityTypeBuilder.Ignore(
                        memberToIgnore, ignoreConfigurationSource)).Message);
                return;
            }

            Assert.Equal(
                expectedIgnored
                || (!setBaseFirst
                    && (ignoreConfigurationSource == ConfigurationSource.Explicit || ignoredOnType != typeof(SpecialOrder))),
                ignoredEntityTypeBuilder.Ignore(memberToIgnore, ignoreConfigurationSource) != null);
        }

        if (!setBaseFirst)
        {
            ConfigureOrdersHierarchy(modelBuilder);
        }

        if (exceptionExpected)
        {
            Assert.Equal(
                CoreStrings.InheritedPropertyCannotBeIgnored(
                    memberToIgnore,
                    typeof(ExtraSpecialOrder).ShortDisplayName(),
                    typeof(SpecialOrder).ShortDisplayName()),
                Assert.Throws<InvalidOperationException>(() => testModelBuilder.FinalizeModel(designTime: true)).Message);
        }
        else
        {
            Assert.Equal(expectedAdded, findMember(addedEntityTypeBuilder));
            Assert.Equal(
                expectedIgnored,
                ignoredEntityTypeBuilder.Metadata.FindDeclaredIgnoredConfigurationSource(memberToIgnore)
                == ignoreConfigurationSource);
        }
    }

    private void ConfigureOrdersHierarchy(InternalModelBuilder modelBuilder)
    {
        modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit)!
            .PrimaryKey([Order.IdProperty], ConfigurationSource.Explicit);
        var entityBuilder = modelBuilder.Entity(typeof(SpecialOrder), ConfigurationSource.Explicit)!;
        entityBuilder.HasBaseType(typeof(Order), ConfigurationSource.Explicit);
        var derivedEntityBuilder = modelBuilder.Entity(typeof(ExtraSpecialOrder), ConfigurationSource.Explicit)!;
        derivedEntityBuilder.HasBaseType(typeof(SpecialOrder), ConfigurationSource.Explicit);
    }

    [Fact]
    public void Can_ignore_service_property()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        entityBuilder.ServiceProperty(Order.ContextProperty, ConfigurationSource.Explicit);

        Assert.Null(entityBuilder.Ignore(nameof(Order.Context), ConfigurationSource.DataAnnotation));

        Assert.NotNull(entityBuilder.Ignore(nameof(Order.Context), ConfigurationSource.Explicit));
        Assert.Empty(entityBuilder.Metadata.GetServiceProperties());
    }

    [Fact]
    public void Can_ignore_property_that_is_part_of_lower_source_foreign_key_preserving_the_relationship()
    {
        var modelBuilder = CreateModelBuilder();
        var principalEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit);
        var key = principalEntityBuilder.PrimaryKey(
            [Customer.IdProperty, Customer.UniqueProperty], ConfigurationSource.Explicit)!;
        var dependentEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        var relationshipBuilder =
            dependentEntityBuilder.HasRelationship(
                    principalEntityBuilder.Metadata, (string?)null, null, ConfigurationSource.DataAnnotation)!
                .HasForeignKey(
                [
                    dependentEntityBuilder.Property(Order.CustomerIdProperty, ConfigurationSource.Convention)!.Metadata,
                    dependentEntityBuilder.Property(Order.CustomerUniqueProperty, ConfigurationSource.Convention)!.Metadata
                ], ConfigurationSource.DataAnnotation)!
                .HasPrincipalKey(key.Metadata.Properties, ConfigurationSource.DataAnnotation)!
                .IsUnique(true, ConfigurationSource.DataAnnotation)!
                .IsRequired(true, ConfigurationSource.DataAnnotation)!
                .OnDelete(DeleteBehavior.Cascade, ConfigurationSource.DataAnnotation)!;
        var fk = relationshipBuilder.Metadata;

        Assert.NotNull(dependentEntityBuilder.Ignore(Order.CustomerIdProperty.Name, ConfigurationSource.Explicit));

        Assert.DoesNotContain(dependentEntityBuilder.Metadata.GetProperties(), p => p.Name == Order.CustomerIdProperty.Name);
        var newFk = dependentEntityBuilder.Metadata.GetForeignKeys().Single();
        Assert.Same(fk.DeclaringEntityType, newFk.DeclaringEntityType);
        Assert.Same(fk.PrincipalEntityType, newFk.PrincipalEntityType);
        Assert.Null(newFk.PrincipalToDependent);
        Assert.Null(newFk.DependentToPrincipal);
        Assert.NotEqual(fk.Properties, newFk.DeclaringEntityType.GetProperties());
        Assert.Same(fk.PrincipalKey, newFk.PrincipalKey);
        Assert.True(newFk.IsUnique);
        Assert.True(newFk.IsRequired);
        Assert.Equal(DeleteBehavior.Cascade, newFk.DeleteBehavior);

        Assert.NotNull(
            dependentEntityBuilder.HasRelationship(principalEntityBuilder.Metadata, newFk.Properties, ConfigurationSource.Convention));

        Assert.NotNull(dependentEntityBuilder.Metadata.GetForeignKeys().Where(foreignKey => foreignKey != newFk));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Can_remove_complex_property_used_by_foreign_key_preserving_the_relationship(bool nested, bool useBuilder)
    {
        var modelBuilder = InMemoryTestHelpers.Instance.CreateConventionBuilder();
        modelBuilder.Entity<ComplexForeignKeyPrincipal>().HasKey(e => e.Id);
        var dependent = modelBuilder.Entity<ComplexForeignKeyDependent>();
        dependent.ComplexProperty(e => e.Link, b => b.ComplexProperty(e => e.Inner));
        dependent.HasOne(e => e.Principal)
            .WithMany()
            .HasForeignKey(nested ? "Link.Inner.Value" : "Link.Value")
            .OnDelete(DeleteBehavior.Restrict);

        if (useBuilder)
        {
            InternalTypeBaseBuilder builder = nested
                ? ((ComplexType)dependent.Metadata.FindComplexProperty(nameof(ComplexForeignKeyDependent.Link))!.ComplexType).Builder
                : ((EntityType)dependent.Metadata).Builder;
            var property = builder.Metadata.FindComplexProperty(
                nested ? nameof(ComplexForeignKeyLink.Inner) : nameof(ComplexForeignKeyDependent.Link))!;
            Assert.NotNull(builder.HasNoComplexProperty(property, ConfigurationSource.Explicit));
            Assert.Null(builder.Metadata.FindComplexProperty(property.Name));
            Assert.NotNull(builder.Ignore(property.Name, ConfigurationSource.Explicit));
        }
        else if (nested)
        {
            dependent.ComplexProperty(e => e.Link).Ignore(e => e.Inner);
        }
        else
        {
            dependent.Ignore(e => e.Link);
        }

        var model = modelBuilder.FinalizeModel();
        var dependentType = model.FindEntityType(typeof(ComplexForeignKeyDependent))!;
        if (nested)
        {
            Assert.Null(dependentType.FindComplexProperty(nameof(ComplexForeignKeyDependent.Link))!
                .ComplexType.FindComplexProperty(nameof(ComplexForeignKeyLink.Inner)));
        }
        else
        {
            Assert.Null(dependentType.FindComplexProperty(nameof(ComplexForeignKeyDependent.Link)));
        }

        var foreignKey = Assert.Single(dependentType.GetForeignKeys());
        Assert.Equal(nameof(ComplexForeignKeyDependent.Principal), foreignKey.DependentToPrincipal!.Name);
        Assert.Equal(DeleteBehavior.Restrict, foreignKey.DeleteBehavior);
        Assert.Same(model.FindEntityType(typeof(ComplexForeignKeyPrincipal)), foreignKey.PrincipalEntityType);
        Assert.True(Assert.Single(foreignKey.Properties).IsShadowProperty());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Can_configure_complex_foreign_and_principal_keys_with_expressions(bool unique, bool composite)
    {
        var modelBuilder = InMemoryTestHelpers.Instance.CreateConventionBuilder();
        var principal = modelBuilder.Entity<ComplexForeignKeyIdBase>();
        principal.ComplexProperty(e => e.Link, b => b.ComplexProperty(e => e.Inner));
        var dependent = modelBuilder.Entity<ComplexForeignKeyDependent>();
        dependent.Ignore(e => e.Principal);
        dependent.ComplexProperty(e => e.Link, b => b.ComplexProperty(e => e.Inner));

        Expression<Func<ComplexForeignKeyDependent, object?>> foreignKeyExpression = composite
            ? e => new { e.Id, e.Link.Inner.Value }
            : e => e.Link.Inner.Value;
        Expression<Func<ComplexForeignKeyIdBase, object?>> principalKeyExpression = composite
            ? e => new { e.Id, NestedId = e.Link.Inner.Id }
            : e => e.Link.Inner.Id;

        if (unique)
        {
            dependent.HasOne<ComplexForeignKeyIdBase>().WithOne()
                .HasPrincipalKey<ComplexForeignKeyIdBase>(principalKeyExpression)
                .HasForeignKey<ComplexForeignKeyDependent>(foreignKeyExpression);
        }
        else
        {
            dependent.HasOne<ComplexForeignKeyIdBase>().WithMany()
                .HasForeignKey(foreignKeyExpression)
                .HasPrincipalKey(principalKeyExpression);
        }

        var model = modelBuilder.FinalizeModel(designTime: true);
        var dependentType = model.FindEntityType(typeof(ComplexForeignKeyDependent))!;
        var principalType = model.FindEntityType(typeof(ComplexForeignKeyIdBase))!;
        var foreignKey = Assert.Single(dependentType.GetForeignKeys());
        var nestedForeignKey = dependentType.FindComplexProperty(nameof(ComplexForeignKeyDependent.Link))!.ComplexType
            .FindComplexProperty(nameof(ComplexForeignKeyLink.Inner))!.ComplexType
            .FindProperty(nameof(ComplexForeignKeyValue.Value))!;
        var nestedPrincipalKey = principalType.FindComplexProperty(nameof(ComplexForeignKeyIdBase.Link))!.ComplexType
            .FindComplexProperty(nameof(ComplexForeignKeyIdLink.Inner))!.ComplexType
            .FindProperty(nameof(ComplexForeignKeyPrincipal.Id))!;

        Assert.Equal(unique, foreignKey.IsUnique);
        Assert.Same(principalType, foreignKey.PrincipalEntityType);
        Assert.Equal(
            composite ? [dependentType.FindProperty(nameof(ComplexForeignKeyDependent.Id))!, nestedForeignKey] : [nestedForeignKey],
            foreignKey.Properties);
        Assert.Equal(
            composite ? [principalType.FindProperty(nameof(ComplexForeignKeyIdBase.Id))!, nestedPrincipalKey] : [nestedPrincipalKey],
            foreignKey.PrincipalKey.Properties);
        Assert.Equal(ConfigurationSource.Explicit, ((ForeignKey)foreignKey).GetPropertiesConfigurationSource());
        Assert.Equal(ConfigurationSource.Explicit, ((ForeignKey)foreignKey).GetPrincipalKeyConfigurationSource());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Cannot_ignore_complex_property_containing_higher_source_foreign_key(bool nested)
    {
        var modelBuilder = InMemoryTestHelpers.Instance.CreateConventionBuilder();
        modelBuilder.Entity<ComplexForeignKeyPrincipal>().HasKey(e => e.Id);
        var dependent = modelBuilder.Entity<ComplexForeignKeyDependent>();
        var builder = ((EntityType)dependent.Metadata).Builder;
        var complexProperty = builder.ComplexProperty(
            typeof(ComplexForeignKeyDependent).GetProperty(nameof(ComplexForeignKeyDependent.Link))!,
            complexTypeName: null,
            collection: false,
            ConfigurationSource.Convention)!.Metadata;
        if (nested)
        {
            complexProperty.ComplexType.Builder.ComplexProperty(
                typeof(ComplexForeignKeyLink).GetProperty(nameof(ComplexForeignKeyLink.Inner))!,
                complexTypeName: null,
                collection: false,
                ConfigurationSource.Convention);
        }

        var relationship = dependent.HasOne(e => e.Principal).WithMany();
        var property = nested
            ? complexProperty.ComplexType.FindComplexProperty(nameof(ComplexForeignKeyLink.Inner))!
                .ComplexType.FindProperty(nameof(ComplexForeignKeyValue.Value))!
            : complexProperty.ComplexType.FindProperty(nameof(ComplexForeignKeyLink.Value))!;
        Assert.NotNull(((ForeignKey)relationship.Metadata).Builder.HasForeignKey([property], ConfigurationSource.Explicit));

        Assert.Equal(ConfigurationSource.Explicit, complexProperty.GetConfigurationSource());
        if (nested)
        {
            Assert.Equal(
                ConfigurationSource.Explicit,
                complexProperty.ComplexType.FindComplexProperty(nameof(ComplexForeignKeyLink.Inner))!.GetConfigurationSource());
        }

        Assert.False(builder.CanIgnore(nameof(ComplexForeignKeyDependent.Link), ConfigurationSource.Convention));
        Assert.Null(builder.Ignore(nameof(ComplexForeignKeyDependent.Link), ConfigurationSource.Convention));
        var member = typeof(ComplexForeignKeyDependent).GetProperty(nameof(ComplexForeignKeyDependent.Link))!;
        Assert.False(
            builder.CanHaveProperty(
                member.PropertyType, member.Name, member, ConfigurationSource.Convention, ConfigurationSource.Convention));
        Assert.Null(builder.Property(member, ConfigurationSource.Convention));
        Assert.Same(complexProperty, builder.Metadata.FindComplexProperty(nameof(ComplexForeignKeyDependent.Link)));

        var model = modelBuilder.FinalizeModel();
        var foreignKey = Assert.Single(model.FindEntityType(typeof(ComplexForeignKeyDependent))!.GetForeignKeys());
        Assert.Equal(
            nested ? nameof(ComplexForeignKeyValue.Value) : nameof(ComplexForeignKeyLink.Value),
            Assert.Single(foreignKey.Properties).Name);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Cannot_ignore_complex_property_containing_higher_source_key_or_index(bool index)
    {
        var modelBuilder = InMemoryTestHelpers.Instance.CreateConventionBuilder();
        var dependent = modelBuilder.Entity<ComplexForeignKeyDependent>();
        dependent.Ignore(e => e.Principal);
        var entityType = (EntityType)dependent.Metadata;
        var builder = entityType.Builder;
        var complexProperty = builder.ComplexProperty(
            typeof(ComplexForeignKeyDependent).GetProperty(nameof(ComplexForeignKeyDependent.Link))!,
            complexTypeName: null,
            collection: false,
            ConfigurationSource.Convention)!.Metadata;
        var property = complexProperty.ComplexType.FindProperty(nameof(ComplexForeignKeyLink.Value))!;
        if (index)
        {
            entityType.AddIndex([property], ConfigurationSource.Explicit);
        }
        else
        {
            property.Builder.IsRequired(true, ConfigurationSource.Convention);
            entityType.AddKey([property], ConfigurationSource.Explicit);
        }

        Assert.Equal(ConfigurationSource.Explicit, complexProperty.GetConfigurationSource());
        Assert.False(builder.CanIgnore(nameof(ComplexForeignKeyDependent.Link), ConfigurationSource.Convention));
        Assert.Null(builder.Ignore(nameof(ComplexForeignKeyDependent.Link), ConfigurationSource.Convention));
        Assert.Same(complexProperty, builder.Metadata.FindComplexProperty(nameof(ComplexForeignKeyDependent.Link)));
        modelBuilder.FinalizeModel();
    }

    [Fact]
    public void Replacing_complex_property_used_by_foreign_key_preserves_relationship()
    {
        var modelBuilder = InMemoryTestHelpers.Instance.CreateConventionBuilder();
        modelBuilder.Entity<ComplexForeignKeyPrincipal>().HasKey(e => e.Id);
        var dependent = modelBuilder.Entity<ComplexForeignKeyDependent>();
        var builder = ((EntityType)dependent.Metadata).Builder;
        var complexProperty = builder.ComplexProperty(
            typeof(ComplexForeignKeyDependent).GetProperty(nameof(ComplexForeignKeyDependent.Link))!,
            complexTypeName: null,
            collection: false,
            ConfigurationSource.Convention)!.Metadata;
        var relationship = dependent.HasOne(e => e.Principal).WithMany();
        var property = complexProperty.ComplexType.FindProperty(nameof(ComplexForeignKeyLink.Value))!;
        Assert.NotNull(((ForeignKey)relationship.Metadata).Builder.HasForeignKey([property], ConfigurationSource.Convention));

        dependent.Property(e => e.Link).HasConversion(
            value => value.Value.GetValueOrDefault(),
            value => new ComplexForeignKeyLink { Value = value });

        var model = modelBuilder.FinalizeModel();
        var dependentType = model.FindEntityType(typeof(ComplexForeignKeyDependent))!;
        Assert.Null(dependentType.FindComplexProperty(nameof(ComplexForeignKeyDependent.Link)));
        Assert.NotNull(dependentType.FindProperty(nameof(ComplexForeignKeyDependent.Link)));
        var foreignKey = Assert.Single(dependentType.GetForeignKeys());
        Assert.Equal(nameof(ComplexForeignKeyDependent.Principal), foreignKey.DependentToPrincipal!.Name);
        Assert.True(Assert.Single(foreignKey.Properties).IsShadowProperty());
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Replacing_complex_property_with_collection_preserves_nested_relationships(bool principal)
    {
        var modelBuilder = InMemoryTestHelpers.Instance.CreateConventionBuilder();
        var dependent = modelBuilder.Entity<ComplexForeignKeyCollectionDependent>();
        dependent.ComplexProperty(e => e.Link, b => b.ComplexProperty(e => e.Inner));
        if (principal)
        {
            modelBuilder.Entity("Reference").Property<int>("Id");
        }

        var relationship = principal
            ? modelBuilder.Entity("Reference").HasOne(typeof(ComplexForeignKeyCollectionDependent))
                .WithMany().HasForeignKey("ForeignId").HasPrincipalKey("Link.Inner.Value")
            : dependent.HasOne<ComplexForeignKeyPrincipal>().WithMany().HasForeignKey("Link.Inner.Value");
        relationship.OnDelete(DeleteBehavior.Restrict).HasAnnotation("Test:Snapshot", "relationship");

        dependent.ComplexCollection(e => e.Link, b => b.ComplexProperty(e => e.Inner));

        var model = modelBuilder.FinalizeModel(designTime: true);
        var dependentType = model.FindEntityType(typeof(ComplexForeignKeyCollectionDependent))!;
        Assert.True(dependentType.FindComplexProperty(nameof(ComplexForeignKeyCollectionDependent.Link))!.IsCollection);
        var foreignKey = Assert.Single((principal ? model.FindEntityType("Reference")! : dependentType).GetForeignKeys());
        Assert.Equal(DeleteBehavior.Restrict, foreignKey.DeleteBehavior);
        Assert.Equal("relationship", foreignKey["Test:Snapshot"]);
        Assert.Equal(ConfigurationSource.Explicit, ((ForeignKey)foreignKey).GetConfigurationSource());
        var principalType = principal ? dependentType : model.FindEntityType(typeof(ComplexForeignKeyPrincipal))!;
        Assert.Same(principalType.FindPrimaryKey(), foreignKey.PrincipalKey);
        Assert.Same(foreignKey.DeclaringEntityType, Assert.Single(foreignKey.Properties).DeclaringType);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Setting_base_type_removes_conflicting_complex_property_and_preserves_relationship(bool ignoredOnBase)
    {
        var modelBuilder = CreateModelBuilder();
        var principal = modelBuilder.Entity(typeof(ComplexForeignKeyPrincipal), ConfigurationSource.Explicit);
        principal.PrimaryKey(
            [typeof(ComplexForeignKeyPrincipal).GetProperty(nameof(ComplexForeignKeyPrincipal.Id))!], ConfigurationSource.Explicit);
        var baseType = modelBuilder.Entity(typeof(ComplexForeignKeyBase), ConfigurationSource.Explicit);
        if (ignoredOnBase)
        {
            baseType.Ignore(nameof(ComplexForeignKeyBase.Link), ConfigurationSource.Explicit);
        }
        else
        {
            baseType.Property(
                typeof(ComplexForeignKeyBase).GetProperty(nameof(ComplexForeignKeyBase.Link))!, ConfigurationSource.Explicit);
        }
        var dependent = modelBuilder.Entity(typeof(ComplexForeignKeyDerived), ConfigurationSource.Explicit);
        var complexProperty = dependent.ComplexProperty(
            typeof(ComplexForeignKeyDerived).GetProperty(
                nameof(ComplexForeignKeyDerived.Link), BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)!,
            complexTypeName: null,
            collection: false,
            ConfigurationSource.Convention)!.Metadata;
        var property = complexProperty.ComplexType.Builder.Property(
            typeof(ComplexForeignKeyLink).GetProperty(nameof(ComplexForeignKeyLink.Value))!, ConfigurationSource.Convention)!.Metadata;
        Assert.NotNull(dependent.HasRelationship(principal.Metadata, [property], ConfigurationSource.Explicit));
        Assert.Equal(ConfigurationSource.Explicit, complexProperty.GetConfigurationSource());

        if (ignoredOnBase)
        {
            Assert.True(dependent.CanSetBaseType(baseType.Metadata, ConfigurationSource.Convention));
            Assert.NotNull(dependent.HasBaseType(baseType.Metadata, ConfigurationSource.Convention));
            Assert.Same(complexProperty, dependent.Metadata.FindDeclaredComplexProperty(nameof(ComplexForeignKeyDerived.Link)));
        }
        else
        {
            Assert.False(dependent.CanSetBaseType(baseType.Metadata, ConfigurationSource.Convention));
            Assert.Null(dependent.HasBaseType(baseType.Metadata, ConfigurationSource.Convention));
            Assert.Same(complexProperty, dependent.Metadata.FindDeclaredComplexProperty(nameof(ComplexForeignKeyDerived.Link)));
            Assert.Throws<InvalidOperationException>(() => dependent.HasBaseType(baseType.Metadata, ConfigurationSource.Explicit));
        }

        var foreignKey = Assert.Single(dependent.Metadata.GetDeclaredForeignKeys());
        Assert.Same(principal.Metadata, foreignKey.PrincipalEntityType);
        Assert.Same(property, Assert.Single(foreignKey.Properties));
    }

    [Theory]
    [InlineData(false, false, ConfigurationSource.Convention)]
    [InlineData(false, false, ConfigurationSource.Explicit)]
    [InlineData(true, false, ConfigurationSource.Convention)]
    [InlineData(true, false, ConfigurationSource.Explicit)]
    [InlineData(false, true, ConfigurationSource.Convention)]
    [InlineData(true, true, ConfigurationSource.Convention)]
    public void Setting_base_type_checks_complete_complex_foreign_key_property_paths(
        bool nested,
        bool baseKeyOnComplexProperty,
        ConfigurationSource configurationSource)
    {
        var modelBuilder = CreateModelBuilder();
        var principal = modelBuilder.Entity(typeof(ComplexForeignKeyPrincipal), ConfigurationSource.Explicit);
        principal.PrimaryKey(
            [typeof(ComplexForeignKeyPrincipal).GetProperty(nameof(ComplexForeignKeyPrincipal.Id))!], ConfigurationSource.Explicit);
        var baseType = modelBuilder.Entity(typeof(ComplexForeignKeyIdBase), ConfigurationSource.Explicit);
        if (baseKeyOnComplexProperty)
        {
            baseType.PrimaryKey([AddComplexId(baseType)], ConfigurationSource.Explicit);
        }
        else
        {
            baseType.PrimaryKey(
                [typeof(ComplexForeignKeyIdBase).GetProperty(nameof(ComplexForeignKeyIdBase.Id))!], ConfigurationSource.Explicit);
        }

        var dependent = modelBuilder.Entity(typeof(ComplexForeignKeyIdDerived), ConfigurationSource.Explicit);
        var property = AddComplexId(dependent);
        Assert.NotNull(dependent.HasRelationship(principal.Metadata, [property], ConfigurationSource.Explicit));

        Assert.Equal(!baseKeyOnComplexProperty, dependent.CanSetBaseType(baseType.Metadata, configurationSource));
        if (baseKeyOnComplexProperty)
        {
            Assert.Null(dependent.HasBaseType(baseType.Metadata, configurationSource));
            Assert.Null(dependent.Metadata.BaseType);
        }
        else
        {
            Assert.Same(dependent, dependent.HasBaseType(baseType.Metadata, configurationSource));
            Assert.Same(baseType.Metadata, dependent.Metadata.BaseType);
        }

        var foreignKey = Assert.Single(dependent.Metadata.GetDeclaredForeignKeys());
        Assert.Same(property, Assert.Single(foreignKey.Properties));
        Assert.Equal(ConfigurationSource.Explicit, foreignKey.GetPropertiesConfigurationSource());
        Assert.Same(principal.Metadata, foreignKey.PrincipalEntityType);

        Property AddComplexId(InternalEntityTypeBuilder builder)
        {
            var complexTypeBuilder = builder.ComplexProperty(
                typeof(ComplexForeignKeyIdBase).GetProperty(nameof(ComplexForeignKeyIdBase.Link))!,
                complexTypeName: null,
                collection: false,
                ConfigurationSource.Explicit)!.ComplexTypeBuilder;
            if (nested)
            {
                complexTypeBuilder = complexTypeBuilder.ComplexProperty(
                    typeof(ComplexForeignKeyIdLink).GetProperty(nameof(ComplexForeignKeyIdLink.Inner))!,
                    complexTypeName: null,
                    collection: false,
                    ConfigurationSource.Explicit)!.ComplexTypeBuilder;
            }

            return complexTypeBuilder.Property(
                nested
                    ? typeof(ComplexForeignKeyPrincipal).GetProperty(nameof(ComplexForeignKeyPrincipal.Id))!
                    : typeof(ComplexForeignKeyIdLink).GetProperty(nameof(ComplexForeignKeyIdLink.Id))!,
                ConfigurationSource.Explicit)!.Metadata;
        }
    }

    [Fact]
    public void Ignoring_derived_complex_property_from_base_preserves_relationship()
    {
        var modelBuilder = CreateModelBuilder();
        var principal = modelBuilder.Entity(typeof(ComplexForeignKeyPrincipal), ConfigurationSource.Explicit);
        principal.PrimaryKey(
            [typeof(ComplexForeignKeyPrincipal).GetProperty(nameof(ComplexForeignKeyPrincipal.Id))!], ConfigurationSource.Explicit);
        var baseType = modelBuilder.Entity(typeof(ComplexForeignKeyOwnerBase), ConfigurationSource.Explicit);
        var dependent = modelBuilder.Entity(typeof(ComplexForeignKeyOwnerDerived), ConfigurationSource.Explicit);
        dependent.HasBaseType(baseType.Metadata, ConfigurationSource.Explicit);
        var complexProperty = dependent.ComplexProperty(
            typeof(ComplexForeignKeyOwnerDerived).GetProperty(nameof(ComplexForeignKeyOwnerDerived.Link))!,
            complexTypeName: null,
            collection: false,
            ConfigurationSource.Convention)!.Metadata;
        var property = complexProperty.ComplexType.Builder.Property(
            typeof(ComplexForeignKeyLink).GetProperty(nameof(ComplexForeignKeyLink.Value))!, ConfigurationSource.Convention)!.Metadata;
        Assert.NotNull(dependent.HasRelationship(principal.Metadata, [property], ConfigurationSource.Explicit));
        Assert.Equal(ConfigurationSource.Explicit, complexProperty.GetConfigurationSource());

        Assert.NotNull(baseType.Ignore(nameof(ComplexForeignKeyOwnerDerived.Link), ConfigurationSource.Explicit));

        Assert.Same(complexProperty, dependent.Metadata.FindDeclaredComplexProperty(nameof(ComplexForeignKeyOwnerDerived.Link)));
        var foreignKey = Assert.Single(dependent.Metadata.GetDeclaredForeignKeys());
        Assert.Same(principal.Metadata, foreignKey.PrincipalEntityType);
        Assert.Same(property, Assert.Single(foreignKey.Properties));
    }

    [Fact]
    public void Removing_base_type_duplicates_inherited_complex_property_and_rebinds_foreign_key()
    {
        var modelBuilder = InMemoryTestHelpers.Instance.CreateConventionBuilder();
        var principal = modelBuilder.Entity<ComplexForeignKeyPrincipal>();
        principal.HasKey(e => e.Id);
        var baseEntityType = modelBuilder.Entity<ComplexForeignKeyInheritedBase>();
        baseEntityType.HasKey(e => e.Id);
        baseEntityType.ComplexProperty(e => e.Link);
        var derivedEntityType = modelBuilder.Entity<ComplexForeignKeyInheritedDerived>();
        ((EntityType)derivedEntityType.Metadata).Builder.HasBaseType(
            (EntityType)baseEntityType.Metadata, ConfigurationSource.Explicit);

        var oldProperty = ((EntityType)baseEntityType.Metadata)
            .FindComplexProperty(nameof(ComplexForeignKeyInheritedBase.Link))!
            .ComplexType.FindProperty(nameof(ComplexForeignKeyLink.Value))!;
        var derivedBuilder = ((EntityType)derivedEntityType.Metadata).Builder;
        Assert.NotNull(
            derivedBuilder.HasRelationship(
                (EntityType)principal.Metadata, [(Property)oldProperty], ConfigurationSource.Explicit));

        Assert.NotNull(derivedBuilder.HasBaseType((Type?)null, ConfigurationSource.Explicit));
        Assert.NotNull(derivedBuilder.HasKey([nameof(ComplexForeignKeyInheritedBase.Id)], ConfigurationSource.Explicit));

        var newProperty = derivedBuilder.Metadata
            .FindComplexProperty(nameof(ComplexForeignKeyInheritedBase.Link))!
            .ComplexType.FindProperty(nameof(ComplexForeignKeyLink.Value))!;
        Assert.NotSame(oldProperty, newProperty);
        var foreignKey = Assert.Single(derivedBuilder.Metadata.GetDeclaredForeignKeys());
        Assert.Same(newProperty, Assert.Single(foreignKey.Properties));
        modelBuilder.FinalizeModel();
    }

    [Theory]
    [InlineData(ConfigurationSource.Convention)]
    [InlineData(ConfigurationSource.DataAnnotation)]
    [InlineData(ConfigurationSource.Explicit)]
    public void Removing_base_type_rebinds_index_on_inherited_complex_property(ConfigurationSource configurationSource)
    {
        var modelBuilder = InMemoryTestHelpers.Instance.CreateConventionBuilder();
        var baseEntityType = modelBuilder.Entity<ComplexForeignKeyInheritedBase>();
        baseEntityType.HasKey(e => e.Id);
        baseEntityType.ComplexProperty(e => e.Link);
        var derivedEntityType = modelBuilder.Entity<ComplexForeignKeyInheritedDerived>();
        ((EntityType)derivedEntityType.Metadata).Builder.HasBaseType(
            (EntityType)baseEntityType.Metadata, ConfigurationSource.Explicit);

        var oldComplexProperty = ((EntityType)baseEntityType.Metadata)
            .FindComplexProperty(nameof(ComplexForeignKeyInheritedBase.Link))!;
        var derivedBuilder = ((EntityType)derivedEntityType.Metadata).Builder;
        var oldIndex = derivedBuilder.HasIndex([oldComplexProperty], ConfigurationSource.Explicit)!;
        oldIndex.IsDescending([], configurationSource);
        oldIndex.IsUnique(true, configurationSource);

        Assert.NotNull(derivedBuilder.HasBaseType((Type?)null, ConfigurationSource.Explicit));
        Assert.NotNull(derivedBuilder.HasKey([nameof(ComplexForeignKeyInheritedBase.Id)], ConfigurationSource.Explicit));

        var newComplexProperty = derivedBuilder.Metadata
            .FindComplexProperty(nameof(ComplexForeignKeyInheritedBase.Link))!;
        Assert.NotSame(oldComplexProperty, newComplexProperty);
        var index = Assert.Single(derivedBuilder.Metadata.GetDeclaredIndexes());
        Assert.Same(newComplexProperty, Assert.Single(index.Properties));
        Assert.Equal(configurationSource == ConfigurationSource.Explicit, index.IsUnique);
        if (configurationSource == ConfigurationSource.Explicit)
        {
            Assert.NotNull(index.IsDescending);
            Assert.Empty(index.IsDescending);
            Assert.Equal(ConfigurationSource.Explicit, index.GetIsDescendingConfigurationSource());
            Assert.Equal(ConfigurationSource.Explicit, index.GetIsUniqueConfigurationSource());
        }
        else
        {
            Assert.Null(index.IsDescending);
            Assert.Null(index.GetIsDescendingConfigurationSource());
            Assert.Null(index.GetIsUniqueConfigurationSource());
        }

        Assert.NotNull(derivedBuilder.Ignore(nameof(ComplexForeignKeyInheritedBase.Link), ConfigurationSource.Explicit));
        Assert.Empty(derivedBuilder.Metadata.GetDeclaredIndexes());
        modelBuilder.FinalizeModel();
    }

    [Theory]
    [InlineData(ConfigurationSource.Convention)]
    [InlineData(ConfigurationSource.DataAnnotation)]
    [InlineData(ConfigurationSource.Explicit)]
    public void Removing_base_type_copies_only_explicit_value_generation_to_non_key_complex_property(
        ConfigurationSource configurationSource)
    {
        var modelBuilder = InMemoryTestHelpers.Instance.CreateConventionBuilder();
        var baseEntityType = modelBuilder.Entity<ComplexForeignKeyInheritedBase>();
        baseEntityType.ComplexProperty(e => e.Link, b => b.ComplexProperty(e => e.Inner));
        baseEntityType.HasKey("Link.Value");
        var derivedEntityType = modelBuilder.Entity<ComplexForeignKeyInheritedDerived>();
        var baseProperty = (Property)baseEntityType.Metadata.FindComplexProperty(nameof(ComplexForeignKeyInheritedBase.Link))!
            .ComplexType.FindProperty(nameof(ComplexForeignKeyLink.Value))!;
        Assert.Equal(ValueGenerated.OnAdd, baseProperty.ValueGenerated);
        baseProperty.Builder.ValueGenerated(ValueGenerated.OnAdd, configurationSource);

        derivedEntityType.HasBaseType((Type?)null);
        derivedEntityType.HasKey(e => e.Id);

        var derivedType = (EntityType)derivedEntityType.Metadata;
        var derivedProperty = (Property)derivedType.FindComplexProperty(nameof(ComplexForeignKeyInheritedBase.Link))!
            .ComplexType.FindProperty(nameof(ComplexForeignKeyLink.Value))!;
        modelBuilder.FinalizeModel();
        Assert.NotSame(baseProperty, derivedProperty);
        Assert.Equal(
            configurationSource == ConfigurationSource.Explicit ? ValueGenerated.OnAdd : ValueGenerated.Never,
            derivedProperty.ValueGenerated);
        if (configurationSource == ConfigurationSource.Explicit)
        {
            Assert.Equal(configurationSource, derivedProperty.GetValueGeneratedConfigurationSource());
        }

        Assert.Equal(ValueGenerated.OnAdd, baseProperty.ValueGenerated);
        Assert.Equal(configurationSource, baseProperty.GetValueGeneratedConfigurationSource());
        Assert.Same(baseProperty, Assert.Single(baseEntityType.Metadata.FindPrimaryKey()!.Properties));
        Assert.Equal(nameof(ComplexForeignKeyInheritedBase.Id), Assert.Single(derivedType.FindPrimaryKey()!.Properties).Name);
    }

    [Fact]
    public void Removing_base_type_rebinds_incoming_foreign_key_to_inherited_complex_key()
    {
        var modelBuilder = InMemoryTestHelpers.Instance.CreateConventionBuilder();
        var baseEntityType = modelBuilder.Entity<ComplexForeignKeyInheritedBase>();
        baseEntityType.ComplexProperty(e => e.Link);
        baseEntityType.HasKey("Link.Value");
        var derivedEntityType = modelBuilder.Entity<ComplexForeignKeyInheritedDerived>();
        var derivedBuilder = ((EntityType)derivedEntityType.Metadata).Builder;
        var dependent = modelBuilder.Entity<ComplexForeignKeyInheritedReference>();
        dependent.HasOne(e => e.Principal)
            .WithMany()
            .HasForeignKey(e => e.ForeignId)
            .HasPrincipalKey("Link.Value");

        var oldProperty = ((EntityType)baseEntityType.Metadata)
            .FindComplexProperty(nameof(ComplexForeignKeyInheritedBase.Link))!
            .ComplexType.FindProperty(nameof(ComplexForeignKeyLink.Value))!;
        var foreignKey = Assert.Single(dependent.Metadata.GetDeclaredForeignKeys());
        Assert.Same(derivedEntityType.Metadata, foreignKey.PrincipalEntityType);
        Assert.Same(oldProperty, Assert.Single(foreignKey.PrincipalKey.Properties));

        Assert.NotNull(derivedBuilder.HasBaseType((Type?)null, ConfigurationSource.Explicit));
        Assert.NotNull(derivedEntityType.HasKey(nameof(ComplexForeignKeyInheritedBase.Id)));

        var model = modelBuilder.FinalizeModel();
        var finalizedDerivedType = model.FindEntityType(typeof(ComplexForeignKeyInheritedDerived))!;
        var finalizedForeignKey = Assert.Single(
            model.FindEntityType(typeof(ComplexForeignKeyInheritedReference))!.GetForeignKeys());
        Assert.Same(finalizedDerivedType, finalizedForeignKey.PrincipalEntityType);
        Assert.NotSame(finalizedDerivedType.FindPrimaryKey(), finalizedForeignKey.PrincipalKey);
        var newProperty = finalizedDerivedType
            .FindComplexProperty(nameof(ComplexForeignKeyInheritedBase.Link))!
            .ComplexType.FindProperty(nameof(ComplexForeignKeyLink.Value))!;
        Assert.Same(newProperty, Assert.Single(finalizedForeignKey.PrincipalKey.Properties));
    }

    [Fact]
    public void Removing_base_type_rebinds_self_referencing_foreign_key_on_inherited_complex_properties()
    {
        var modelBuilder = InMemoryTestHelpers.Instance.CreateConventionBuilder();
        var baseEntityType = modelBuilder.Entity<ComplexForeignKeyInheritedBase>();
        baseEntityType.HasKey(e => e.Id);
        baseEntityType.ComplexProperty(e => e.Link, b => b.ComplexProperty(e => e.Inner));
        var derivedEntityType = modelBuilder.Entity<ComplexForeignKeyInheritedDerived>();
        derivedEntityType.HasOne<ComplexForeignKeyInheritedDerived>()
            .WithMany()
            .HasForeignKey("Link.Value")
            .HasPrincipalKey("Link.Inner.Value");

        var foreignKey = Assert.Single(derivedEntityType.Metadata.GetDeclaredForeignKeys());
        Assert.Same(derivedEntityType.Metadata, foreignKey.PrincipalEntityType);

        var derivedBuilder = ((EntityType)derivedEntityType.Metadata).Builder;
        Assert.NotNull(derivedBuilder.HasBaseType((Type?)null, ConfigurationSource.Explicit));
        Assert.NotNull(derivedEntityType.HasKey(nameof(ComplexForeignKeyInheritedBase.Id)));

        var model = modelBuilder.FinalizeModel();
        var finalizedDerivedType = model.FindEntityType(typeof(ComplexForeignKeyInheritedDerived))!;
        var finalizedForeignKey = Assert.Single(finalizedDerivedType.GetForeignKeys());
        Assert.Same(finalizedDerivedType, finalizedForeignKey.PrincipalEntityType);
        var link = finalizedDerivedType.FindComplexProperty(nameof(ComplexForeignKeyInheritedBase.Link))!.ComplexType;
        Assert.Same(link.FindProperty(nameof(ComplexForeignKeyLink.Value)), Assert.Single(finalizedForeignKey.Properties));
        Assert.Same(
            link.FindComplexProperty(nameof(ComplexForeignKeyLink.Inner))!.ComplexType.FindProperty(nameof(ComplexForeignKeyValue.Value)),
            Assert.Single(finalizedForeignKey.PrincipalKey.Properties));
    }

    [Fact]
    public void Removing_base_type_duplicates_inherited_complex_property_with_explicit_type_name()
    {
        var modelBuilder = InMemoryTestHelpers.Instance.CreateConventionBuilder();
        var principal = modelBuilder.Entity<ComplexForeignKeyPrincipal>();
        principal.HasKey(e => e.Id);
        var baseEntityType = modelBuilder.Entity<ComplexForeignKeyInheritedBase>();
        baseEntityType.HasKey(e => e.Id);
        baseEntityType.ComplexProperty(
            e => e.Link, "NamedLink", b =>
            {
                b.Ignore(e => e.Inner);
                b.ComplexProperty(e => e.Inner, "NamedInner");
            });
        var derivedEntityType = modelBuilder.Entity<ComplexForeignKeyInheritedDerived>();
        derivedEntityType.HasOne<ComplexForeignKeyPrincipal>().WithMany().HasForeignKey("Link.Inner.Value");

        var oldComplexProperty = baseEntityType.Metadata.FindComplexProperty(nameof(ComplexForeignKeyInheritedBase.Link))!;
        Assert.Equal("NamedLink", oldComplexProperty.ComplexType.Name);
        Assert.Equal(
            "NamedInner",
            oldComplexProperty.ComplexType.FindComplexProperty(nameof(ComplexForeignKeyLink.Inner))!.ComplexType.Name);

        var derivedBuilder = ((EntityType)derivedEntityType.Metadata).Builder;
        Assert.NotNull(derivedBuilder.HasBaseType((Type?)null, ConfigurationSource.Explicit));
        Assert.NotNull(derivedEntityType.HasKey(nameof(ComplexForeignKeyInheritedBase.Id)));

        var model = modelBuilder.FinalizeModel();
        var finalizedBaseType = model.FindEntityType(typeof(ComplexForeignKeyInheritedBase))!;
        var finalizedDerivedType = model.FindEntityType(typeof(ComplexForeignKeyInheritedDerived))!;
        Assert.Null(finalizedDerivedType.BaseType);
        var baseLink = finalizedBaseType.FindComplexProperty(nameof(ComplexForeignKeyInheritedBase.Link))!;
        var derivedLink = finalizedDerivedType.FindComplexProperty(nameof(ComplexForeignKeyInheritedBase.Link))!;
        Assert.NotSame(baseLink, derivedLink);
        Assert.Equal("NamedLink", baseLink.ComplexType.Name);
        Assert.NotEqual(baseLink.ComplexType.Name, derivedLink.ComplexType.Name);
        var baseInner = baseLink.ComplexType.FindComplexProperty(nameof(ComplexForeignKeyLink.Inner))!;
        var derivedInner = derivedLink.ComplexType.FindComplexProperty(nameof(ComplexForeignKeyLink.Inner))!;
        Assert.Equal("NamedInner", baseInner.ComplexType.Name);
        Assert.NotEqual(baseInner.ComplexType.Name, derivedInner.ComplexType.Name);

        var foreignKey = Assert.Single(finalizedDerivedType.GetForeignKeys());
        Assert.Same(
            derivedInner.ComplexType.FindProperty(nameof(ComplexForeignKeyValue.Value)),
            Assert.Single(foreignKey.Properties));
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Cannot_remove_complex_property_used_by_foreign_key_via_metadata(bool nested)
    {
        var modelBuilder = InMemoryTestHelpers.Instance.CreateConventionBuilder();
        modelBuilder.Entity<ComplexForeignKeyPrincipal>().HasKey(e => e.Id);
        var dependent = modelBuilder.Entity<ComplexForeignKeyDependent>();
        dependent.ComplexProperty(e => e.Link, b => b.ComplexProperty(e => e.Inner));
        dependent.HasOne(e => e.Principal).WithMany().HasForeignKey(nested ? "Link.Inner.Value" : "Link.Value");

        IMutableTypeBase declaringType = nested
            ? dependent.Metadata.FindComplexProperty(nameof(ComplexForeignKeyDependent.Link))!.ComplexType
            : dependent.Metadata;
        var name = nested ? nameof(ComplexForeignKeyLink.Inner) : nameof(ComplexForeignKeyDependent.Link);
        var complexProperty = declaringType.FindComplexProperty(name)!;
        var foreignKey = Assert.Single(dependent.Metadata.GetForeignKeys());
        var foreignKeyProperty = Assert.Single(foreignKey.Properties);

        var exception = Assert.Throws<InvalidOperationException>(() => declaringType.RemoveComplexProperty(name));
        Assert.Equal(
            CoreStrings.PropertyInUseForeignKey(
                foreignKeyProperty.Name, foreignKeyProperty.DeclaringType.DisplayName(),
                foreignKey.Properties.Format(), foreignKey.DeclaringEntityType.DisplayName()),
            exception.Message);
        Assert.Same(complexProperty, declaringType.FindComplexProperty(name));
        Assert.Single(modelBuilder.FinalizeModel().FindEntityType(typeof(ComplexForeignKeyDependent))!.GetForeignKeys());
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Cannot_remove_complex_property_used_by_key_or_index_via_metadata(bool index)
    {
        var modelBuilder = InMemoryTestHelpers.Instance.CreateConventionBuilder();
        var dependent = modelBuilder.Entity<ComplexForeignKeyDependent>();
        dependent.Ignore(e => e.Principal);
        dependent.ComplexProperty(e => e.Link, b => b.ComplexProperty(e => e.Inner));
        if (index)
        {
            dependent.HasIndex("Link.Inner.Value");
        }
        else
        {
            dependent.HasAlternateKey("Link.Inner.Value");
        }

        var complexProperty = dependent.Metadata.FindComplexProperty(nameof(ComplexForeignKeyDependent.Link))!;
        Assert.Throws<InvalidOperationException>(() => dependent.Metadata.RemoveComplexProperty(complexProperty));
        Assert.Same(complexProperty, dependent.Metadata.FindComplexProperty(nameof(ComplexForeignKeyDependent.Link)));
        modelBuilder.FinalizeModel();
    }

    [Fact]
    public void Ignoring_complex_property_used_by_composite_foreign_key_preserves_relationship()
    {
        var modelBuilder = InMemoryTestHelpers.Instance.CreateConventionBuilder();
        var principal = modelBuilder.Entity<ComplexForeignKeyPrincipal>();
        principal.Property<int>("OtherId");
        principal.HasKey(nameof(ComplexForeignKeyPrincipal.Id), "OtherId");
        var dependent = modelBuilder.Entity<ComplexForeignKeyDependent>();
        dependent.ComplexProperty(e => e.Link, b => b.ComplexProperty(e => e.Inner));
        dependent.HasOne(e => e.Principal).WithMany().HasForeignKey("Link.Value", "Link.Inner.Value");

        dependent.Ignore(e => e.Link);

        var model = modelBuilder.FinalizeModel();
        var foreignKey = Assert.Single(model.FindEntityType(typeof(ComplexForeignKeyDependent))!.GetForeignKeys());
        Assert.Equal(nameof(ComplexForeignKeyDependent.Principal), foreignKey.DependentToPrincipal!.Name);
        Assert.Collection(
            foreignKey.Properties,
            property => Assert.True(property.IsShadowProperty()),
            property => Assert.True(property.IsShadowProperty()));
    }

    [Fact]
    public void Ignoring_complex_property_containing_collection_foreign_key_preserves_relationship()
    {
        var modelBuilder = InMemoryTestHelpers.Instance.CreateConventionBuilder();
        var dependent = modelBuilder.Entity<ComplexCollectionForeignKeyDependent>();
        dependent.HasKey(e => e.Id);
        dependent.ComplexProperty(e => e.Link, b => b.ComplexCollection(e => e.Items));
        var entityType = (EntityType)dependent.Metadata;
        var property = entityType.FindComplexProperty(nameof(ComplexCollectionForeignKeyDependent.Link))!.ComplexType
            .FindComplexProperty(nameof(ComplexCollectionForeignKeyLink.Items))!.ComplexType
            .FindProperty(nameof(ComplexForeignKeyValue.Value))!;
        entityType.AddForeignKey(
            [property], entityType.FindPrimaryKey()!, entityType, ConfigurationSource.Explicit, ConfigurationSource.Explicit);

        dependent.Ignore(e => e.Link);

        var model = modelBuilder.FinalizeModel();
        var foreignKey = Assert.Single(model.FindEntityType(typeof(ComplexCollectionForeignKeyDependent))!.GetForeignKeys());
        Assert.True(Assert.Single(foreignKey.Properties).IsShadowProperty());
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Ignoring_complex_property_used_by_foreign_and_principal_keys_rebinds_relationships(bool nested)
    {
        var modelBuilder = InMemoryTestHelpers.Instance.CreateConventionBuilder();
        modelBuilder.Entity<ComplexForeignKeyPrincipal>().HasKey(e => e.Id);
        var dependent = modelBuilder.Entity<ComplexForeignKeyDependent>();
        dependent.ComplexProperty(e => e.Link, b => b.ComplexProperty(e => e.Inner));
        var path = nested ? "Link.Inner.Value" : "Link.Value";
        dependent.HasOne(e => e.Principal).WithMany().HasForeignKey(path);
        dependent.HasAlternateKey(path);
        modelBuilder.Entity<ComplexForeignKeyReference>()
            .HasOne(e => e.Principal)
            .WithMany()
            .HasForeignKey(e => e.ForeignId)
            .HasPrincipalKey(path);

        if (nested)
        {
            dependent.ComplexProperty(e => e.Link).Ignore(e => e.Inner);
        }
        else
        {
            dependent.Ignore(e => e.Link);
        }

        var model = modelBuilder.FinalizeModel();
        var dependentType = model.FindEntityType(typeof(ComplexForeignKeyDependent))!;
        var outbound = Assert.Single(dependentType.GetForeignKeys());
        Assert.Equal(nameof(ComplexForeignKeyDependent.Principal), outbound.DependentToPrincipal!.Name);
        Assert.True(Assert.Single(outbound.Properties).IsShadowProperty());
        var inbound = Assert.Single(model.FindEntityType(typeof(ComplexForeignKeyReference))!.GetForeignKeys());
        Assert.Same(dependentType.FindPrimaryKey(), inbound.PrincipalKey);
        Assert.Equal(nameof(ComplexForeignKeyReference.Principal), inbound.DependentToPrincipal!.Name);
    }

    [Fact]
    public void Ignoring_complex_property_used_by_primary_key_rebinds_referencing_relationship()
    {
        var modelBuilder = InMemoryTestHelpers.Instance.CreateConventionBuilder();
        var principal = modelBuilder.Entity<ComplexForeignKeyDependent>();
        principal.Ignore(e => e.Principal);
        principal.ComplexProperty(e => e.Link, b => b.ComplexProperty(e => e.Inner));
        principal.HasKey("Link.Value");
        modelBuilder.Entity<ComplexForeignKeyReference>()
            .HasOne(e => e.Principal)
            .WithMany()
            .HasForeignKey(e => e.ForeignId);

        principal.Ignore(e => e.Link);

        var model = modelBuilder.FinalizeModel();
        var principalType = model.FindEntityType(typeof(ComplexForeignKeyDependent))!;
        var foreignKey = Assert.Single(model.FindEntityType(typeof(ComplexForeignKeyReference))!.GetForeignKeys());
        Assert.Same(principalType.FindPrimaryKey(), foreignKey.PrincipalKey);
        Assert.Equal(nameof(ComplexForeignKeyDependent.Id), Assert.Single(foreignKey.PrincipalKey.Properties).Name);
        Assert.Equal(nameof(ComplexForeignKeyReference.Principal), foreignKey.DependentToPrincipal!.Name);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Complex_property_snapshot_restores_composite_key_and_index_after_nested_members(bool batch)
    {
        var modelBuilder = InMemoryTestHelpers.Instance.CreateConventionBuilder();
        var dependent = modelBuilder.Entity<ComplexForeignKeyDependent>();
        dependent.Ignore(e => e.Principal);
        dependent.ComplexProperty(e => e.Link, b => b.ComplexProperty(e => e.Inner));
        dependent.HasAlternateKey("Link.Value", "Link.Inner.Value").HasAnnotation("Test:Snapshot", "key");
        dependent.HasIndex("Link.Value", "Link.Inner.Value").HasAnnotation("Test:Snapshot", "index");
        var entityType = (EntityType)dependent.Metadata;
        var complexProperty = entityType.FindComplexProperty(nameof(ComplexForeignKeyDependent.Link))!;
        entityType.Builder.HasIndex([complexProperty], "Container", ConfigurationSource.Explicit)!
            .IsDescending([], ConfigurationSource.Explicit);

        using (((Model)modelBuilder.Model).DelayConventions())
        {
            var snapshot = Assert.IsType<ComplexPropertySnapshot>(InternalComplexPropertyBuilder.Detach(complexProperty));
            if (batch)
            {
                var propertiesSnapshot = new PropertiesSnapshot(null, null, null, null);
                propertiesSnapshot.Add([snapshot]);
                propertiesSnapshot.Attach(entityType.Builder);
            }
            else
            {
                Assert.NotNull(snapshot.Attach(entityType.Builder));
            }
        }

        var link = entityType.FindComplexProperty(nameof(ComplexForeignKeyDependent.Link))!.ComplexType;
        var inner = link.FindComplexProperty(nameof(ComplexForeignKeyLink.Inner))!.ComplexType;
        var key = Assert.Single(entityType.GetDeclaredKeys(), k => k != entityType.FindPrimaryKey());
        Assert.Collection(
            key.Properties,
            property => Assert.Same(link.FindProperty(nameof(ComplexForeignKeyLink.Value)), property),
            property => Assert.Same(inner.FindProperty(nameof(ComplexForeignKeyValue.Value)), property));
        Assert.Equal("key", key["Test:Snapshot"]);
        var index = Assert.Single(entityType.GetDeclaredIndexes(), i => i.Name == null);
        Assert.Collection(
            index.Properties,
            property => Assert.Same(link.FindProperty(nameof(ComplexForeignKeyLink.Value)), property),
            property => Assert.Same(inner.FindProperty(nameof(ComplexForeignKeyValue.Value)), property));
        Assert.Equal("index", index["Test:Snapshot"]);
        var containerIndex = Assert.Single(entityType.GetDeclaredIndexes(), i => i.Name == "Container");
        Assert.Same(
            entityType.FindComplexProperty(nameof(ComplexForeignKeyDependent.Link)),
            Assert.Single(containerIndex.Properties));
        Assert.NotNull(containerIndex.IsDescending);
        Assert.Empty(containerIndex.IsDescending);
        Assert.Equal(ConfigurationSource.Explicit, containerIndex.GetIsDescendingConfigurationSource());
        Assert.NotNull(entityType.Builder.HasNoIndex(containerIndex, ConfigurationSource.Explicit));
        modelBuilder.FinalizeModel();
    }

    [Fact]
    public void Complex_property_snapshot_can_attach_to_multiple_targets()
    {
        var modelBuilder = InMemoryTestHelpers.Instance.CreateConventionBuilder();
        foreach (var name in new[] { "Source", "First", "Second" })
        {
            var entity = modelBuilder.SharedTypeEntity<ComplexForeignKeyDependent>(name);
            entity.Ignore(e => e.Principal);
            entity.ComplexProperty(e => e.Link, b => b.ComplexProperty(e => e.Inner));
        }

        var source = (EntityType)modelBuilder.Model.FindEntityType("Source")!;
        var complexProperty = source.FindComplexProperty(nameof(ComplexForeignKeyDependent.Link))!;
        complexProperty.Builder.HasAnnotation("Test:Snapshot", "root", ConfigurationSource.Explicit);
        complexProperty.ComplexType.FindComplexProperty(nameof(ComplexForeignKeyLink.Inner))!.ComplexType
            .FindProperty(nameof(ComplexForeignKeyValue.Value))!.Builder
            .HasAnnotation("Test:Snapshot", "nested", ConfigurationSource.Explicit);

        using (((Model)modelBuilder.Model).DelayConventions())
        {
            var snapshot = Assert.IsType<ComplexPropertySnapshot>(InternalComplexPropertyBuilder.Detach(complexProperty));
            source.Builder.Ignore(nameof(ComplexForeignKeyDependent.Link), ConfigurationSource.Explicit);
            foreach (var name in new[] { "First", "Second" })
            {
                Assert.NotNull(snapshot.Attach(((EntityType)modelBuilder.Model.FindEntityType(name)!).Builder));
            }
        }

        var model = modelBuilder.FinalizeModel();
        foreach (var name in new[] { "First", "Second" })
        {
            var link = model.FindEntityType(name)!.FindComplexProperty(nameof(ComplexForeignKeyDependent.Link))!;
            Assert.Equal("root", link["Test:Snapshot"]);
            Assert.Equal(
                "nested",
                link.ComplexType.FindComplexProperty(nameof(ComplexForeignKeyLink.Inner))!.ComplexType
                    .FindProperty(nameof(ComplexForeignKeyValue.Value))!["Test:Snapshot"]);
        }
    }

    private class ComplexForeignKeyPrincipal
    {
        public int Id { get; set; }
    }

    private class ComplexForeignKeyIdBase
    {
        public int Id { get; set; }
        public ComplexForeignKeyIdLink Link { get; set; } = null!;
    }

    private class ComplexForeignKeyIdDerived : ComplexForeignKeyIdBase;

    private class ComplexForeignKeyIdLink
    {
        public int Id { get; set; }
        public ComplexForeignKeyPrincipal Inner { get; set; } = null!;
    }

    private class ComplexForeignKeyBase
    {
        public int Id { get; set; }
        public string Link { get; set; } = null!;
    }

    private class ComplexForeignKeyDerived : ComplexForeignKeyBase
    {
        public new ComplexForeignKeyLink Link { get; set; } = null!;
    }

    private class ComplexForeignKeyOwnerBase
    {
        public int Id { get; set; }
    }

    private class ComplexForeignKeyOwnerDerived : ComplexForeignKeyOwnerBase
    {
        public ComplexForeignKeyLink Link { get; set; } = null!;
    }

    private class ComplexForeignKeyInheritedBase
    {
        public int Id { get; set; }
        public ComplexForeignKeyLink Link { get; set; } = null!;
    }

    private class ComplexForeignKeyInheritedDerived : ComplexForeignKeyInheritedBase
    {
    }

    private class ComplexForeignKeyInheritedReference
    {
        public int Id { get; set; }
        public int? ForeignId { get; set; }
        public ComplexForeignKeyInheritedDerived? Principal { get; set; }
    }

    private class ComplexForeignKeyDependent
    {
        public int Id { get; set; }
        public ComplexForeignKeyLink Link { get; set; } = null!;
        public ComplexForeignKeyPrincipal? Principal { get; set; }
    }

    private class ComplexForeignKeyReference
    {
        public int Id { get; set; }
        public int? ForeignId { get; set; }
        public ComplexForeignKeyDependent? Principal { get; set; }
    }

    private class ComplexForeignKeyLink
    {
        public int? Value { get; set; }
        public ComplexForeignKeyValue Inner { get; set; } = null!;
    }

    private class ComplexForeignKeyValue
    {
        public int? Value { get; set; }
    }

    private class ComplexCollectionForeignKeyDependent
    {
        public int Id { get; set; }
        public ComplexCollectionForeignKeyLink Link { get; set; } = null!;
    }

    private class ComplexCollectionForeignKeyLink
    {
        public List<ComplexForeignKeyValue> Items { get; set; } = [];
    }

    private class ComplexForeignKeyCollectionDependent
    {
        public int Id { get; set; }
        public ComplexForeignKeyCollection Link { get; set; } = [];
    }

    private class ComplexForeignKeyCollection : List<ComplexForeignKeyLink>
    {
        public ComplexForeignKeyValue Inner { get; set; } = null!;
    }

    [Fact]
    public void Cannot_ignore_property_that_is_part_of_higher_source_foreign_key()
    {
        var modelBuilder = CreateModelBuilder();
        var principalEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit);
        var dependentEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        dependentEntityBuilder.HasRelationship(
            principalEntityBuilder.Metadata,
            [
                dependentEntityBuilder.Property(Order.CustomerIdProperty, ConfigurationSource.Convention)!.Metadata,
                dependentEntityBuilder.Property(Order.CustomerUniqueProperty, ConfigurationSource.Convention)!.Metadata
            ],
            ConfigurationSource.DataAnnotation);

        Assert.Null(dependentEntityBuilder.Ignore(Order.CustomerIdProperty.Name, ConfigurationSource.Convention));

        Assert.Contains(dependentEntityBuilder.Metadata.GetProperties(), p => p.Name == Order.CustomerIdProperty.Name);
        Assert.NotEmpty(dependentEntityBuilder.Metadata.GetForeignKeys());
    }

    [Fact]
    public void Can_ignore_property_that_is_part_of_lower_source_index()
    {
        var logger = CreateTestLogger();
        var model = new Model(new ConventionSet(), new ModelDependencies(logger));
        var modelBuilder = CreateModelBuilder(model);
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        Assert.NotNull(
            entityBuilder.HasIndex([Order.IdProperty, Order.CustomerIdProperty], ConfigurationSource.DataAnnotation));

        Assert.NotNull(entityBuilder.Ignore(nameof(Order.CustomerId), ConfigurationSource.Explicit));

        Assert.DoesNotContain(entityBuilder.Metadata.GetProperties(), p => p.Name == nameof(Order.CustomerId));
        Assert.Empty(entityBuilder.Metadata.GetIndexes());
        Assert.Null(logger.Message);
    }

    [Fact]
    public void Can_ignore_property_that_was_explicitly_mapped()
    {
        var logger = CreateTestLogger();
        var model = new Model(new ConventionSet(), new ModelDependencies(logger));
        var modelBuilder = CreateModelBuilder(model);
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit)!;

        Assert.NotNull(entityBuilder.Property(nameof(Order.CustomerId), ConfigurationSource.Explicit));
        Assert.NotNull(entityBuilder.Ignore(nameof(Order.CustomerId), ConfigurationSource.Explicit));

        Assert.DoesNotContain(entityBuilder.Metadata.GetProperties(), p => p.Name == nameof(Order.CustomerId));

        Assert.Equal(
            CoreResources.LogMappedPropertyIgnored(logger).GenerateMessage(nameof(Order), nameof(Order.CustomerId)),
            logger.Message);
    }

    [Fact]
    public void Can_ignore_navigation_that_is_part_of_lower_source_index()
    {
        var logger = CreateTestLogger();
        var model = new Model(new ConventionSet(), new ModelDependencies(logger));
        var modelBuilder = CreateModelBuilder(model);
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit)!;

        entityBuilder.HasRelationship(
            entityBuilder.ModelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit)!.Metadata,
            Order.CustomerProperty,
            Customer.OrdersProperty,
            ConfigurationSource.DataAnnotation);

        Assert.NotNull(entityBuilder.Navigation(nameof(Order.Customer)));
        Assert.NotNull(entityBuilder.Ignore(nameof(Order.Customer), ConfigurationSource.Explicit));

        Assert.DoesNotContain(entityBuilder.Metadata.GetNavigations(), p => p.Name == nameof(Order.Customer));

        Assert.Null(logger.Message);
    }

    [Fact]
    public void Can_ignore_navigation_that_was_explicitly_mapped()
    {
        var logger = CreateTestLogger();
        var model = new Model(new ConventionSet(), new ModelDependencies(logger));
        var modelBuilder = CreateModelBuilder(model);
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit)!;

        entityBuilder.HasRelationship(
            entityBuilder.ModelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit)!.Metadata,
            Order.CustomerProperty,
            Customer.OrdersProperty,
            ConfigurationSource.Explicit);

        Assert.NotNull(entityBuilder.Navigation(nameof(Order.Customer)));
        Assert.NotNull(entityBuilder.Ignore(nameof(Order.Customer), ConfigurationSource.Explicit));

        Assert.DoesNotContain(entityBuilder.Metadata.GetNavigations(), p => p.Name == nameof(Order.Customer));

        Assert.Equal(
            CoreResources.LogMappedNavigationIgnored(logger).GenerateMessage(nameof(Order), nameof(Order.Customer)),
            logger.Message);
    }

    [Fact]
    public void Can_ignore_skip_navigation_that_is_part_of_lower_source_index()
    {
        var logger = CreateTestLogger();
        var model = new Model(new ConventionSet(), new ModelDependencies(logger));
        var modelBuilder = CreateModelBuilder(model);
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit)!;

        entityBuilder.HasSkipNavigation(
            MemberIdentity.Create(Order.ProductsProperty),
            entityBuilder.ModelBuilder.Entity(typeof(Product), ConfigurationSource.Explicit)!.Metadata,
            ConfigurationSource.DataAnnotation);

        Assert.NotNull(entityBuilder.Navigation(nameof(Order.Products)));
        Assert.NotNull(entityBuilder.Ignore(nameof(Order.Products), ConfigurationSource.Explicit));

        Assert.DoesNotContain(entityBuilder.Metadata.GetSkipNavigations(), p => p.Name == nameof(Order.Products));

        Assert.Null(logger.Message);
    }

    [Fact]
    public void Can_ignore_skip_navigation_that_was_explicitly_mapped()
    {
        var logger = CreateTestLogger();
        var model = new Model(new ConventionSet(), new ModelDependencies(logger));
        var modelBuilder = CreateModelBuilder(model);
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit)!;

        entityBuilder.HasSkipNavigation(
            MemberIdentity.Create(Order.ProductsProperty),
            entityBuilder.ModelBuilder.Entity(typeof(Product), ConfigurationSource.Explicit)!.Metadata,
            ConfigurationSource.Explicit);

        Assert.NotNull(entityBuilder.Navigation(nameof(Order.Products)));
        Assert.NotNull(entityBuilder.Ignore(nameof(Order.Products), ConfigurationSource.Explicit));

        Assert.DoesNotContain(entityBuilder.Metadata.GetSkipNavigations(), p => p.Name == nameof(Order.Products));

        Assert.Equal(
            CoreResources.LogMappedNavigationIgnored(logger).GenerateMessage(nameof(Order), nameof(Order.Products)),
            logger.Message);
    }

    [Fact]
    public void Cannot_ignore_property_that_is_part_of_same_or_higher_source_index()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        Assert.NotNull(entityBuilder.HasIndex([Order.IdProperty, Order.CustomerIdProperty], ConfigurationSource.Explicit));

        Assert.Null(entityBuilder.Ignore(Order.CustomerIdProperty.Name, ConfigurationSource.DataAnnotation));

        Assert.Contains(entityBuilder.Metadata.GetProperties(), p => p.Name == Order.CustomerIdProperty.Name);
        Assert.NotEmpty(entityBuilder.Metadata.GetIndexes());
    }

    [Fact]
    public void Can_ignore_property_that_is_part_of_lower_source_key()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        Assert.NotNull(
            entityBuilder.PrimaryKey([Order.IdProperty, Order.CustomerIdProperty], ConfigurationSource.DataAnnotation));

        Assert.NotNull(entityBuilder.Ignore(Order.CustomerIdProperty.Name, ConfigurationSource.Explicit));

        Assert.DoesNotContain(entityBuilder.Metadata.GetProperties(), p => p.Name == Order.CustomerIdProperty.Name);
        Assert.Empty(entityBuilder.Metadata.GetKeys());
    }

    [Theory]
    [InlineData(ConfigurationSource.Explicit, false)]
    [InlineData(ConfigurationSource.DataAnnotation, false)]
    [InlineData(ConfigurationSource.Convention, false)]
    [InlineData(ConfigurationSource.Explicit, true)]
    [InlineData(ConfigurationSource.DataAnnotation, true)]
    [InlineData(ConfigurationSource.Convention, true)]
    public void Collection_navigation_requiredness_is_preserved_when_relationship_is_rebuilt(
        ConfigurationSource configurationSource,
        bool required)
    {
        var modelBuilder = CreateModelBuilder();
        var principalEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit)!;
        var key = principalEntityBuilder.PrimaryKey(
            [Customer.IdProperty, Customer.UniqueProperty], ConfigurationSource.Convention)!;
        var dependentEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Convention)!;

        var fk = dependentEntityBuilder.HasRelationship(
                principalEntityBuilder.Metadata,
                Order.CustomerProperty.Name,
                Customer.OrdersProperty.Name,
                ConfigurationSource.Convention)!
            .HasForeignKey(
            [
                dependentEntityBuilder.Property(Order.CustomerIdProperty, ConfigurationSource.Convention)!.Metadata,
                dependentEntityBuilder.Property(Order.CustomerUniqueProperty, ConfigurationSource.Convention)!.Metadata
            ], ConfigurationSource.Convention)!
            .HasPrincipalKey(key.Metadata.Properties, ConfigurationSource.Convention)!
            // Only owned collections can be configured by conventions or data annotations
            .IsOwnership(true, ConfigurationSource.Explicit)!
            .Metadata;
        var oldNavigation = fk.PrincipalToDependent!;
        Assert.NotNull(oldNavigation.Builder.IsRequired(required, configurationSource));

        // Removing part of the principal key replaces the foreign key and its navigations
        Assert.NotNull(principalEntityBuilder.Ignore(Customer.UniqueProperty.Name, ConfigurationSource.DataAnnotation));

        IConventionNavigation newNavigation = dependentEntityBuilder.Metadata.GetForeignKeys().Single().PrincipalToDependent!;
        Assert.NotSame(oldNavigation, newNavigation);
        Assert.Equal(required, newNavigation.ForeignKey.IsRequiredDependent);
        Assert.Equal(configurationSource, newNavigation.ForeignKey.GetIsRequiredDependentConfigurationSource());
    }

    [Fact]
    public void Can_ignore_property_that_is_part_of_lower_source_principal_key_preserving_the_relationship()
    {
        var modelBuilder = CreateModelBuilder();
        var principalEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit);
        var key = principalEntityBuilder.PrimaryKey(
            [Customer.IdProperty, Customer.UniqueProperty], ConfigurationSource.Convention)!;
        var dependentEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        var principalType = principalEntityBuilder.Metadata;
        var dependentType = dependentEntityBuilder.Metadata;

        var fk = dependentEntityBuilder.HasRelationship(
                principalEntityBuilder.Metadata,
                Order.CustomerProperty.Name,
                Customer.OrdersProperty.Name,
                ConfigurationSource.Convention)!
            .HasForeignKey(
            [
                dependentEntityBuilder.Property(Order.CustomerIdProperty, ConfigurationSource.Convention)!.Metadata,
                dependentEntityBuilder.Property(Order.CustomerUniqueProperty, ConfigurationSource.Convention)!.Metadata
            ], ConfigurationSource.Convention)!
            .HasPrincipalKey(key.Metadata.Properties, ConfigurationSource.Convention)!
            .Metadata;

        Assert.NotNull(principalEntityBuilder.Ignore(Customer.UniqueProperty.Name, ConfigurationSource.DataAnnotation));

        Assert.DoesNotContain(principalEntityBuilder.Metadata.GetProperties(), p => p.Name == Customer.UniqueProperty.Name);
        var newFk = dependentEntityBuilder.Metadata.GetForeignKeys().Single();
        Assert.Same(fk.DeclaringEntityType, newFk.DeclaringEntityType);
        Assert.Same(fk.PrincipalEntityType, newFk.PrincipalEntityType);
        Assert.Same(principalType.GetKeys().Single(), newFk.PrincipalKey);
        Assert.Equal(
            [Order.CustomerIdProperty.Name, newFk.Properties.Single().Name, Order.CustomerUniqueProperty.Name],
            dependentType.GetProperties().Select(p => p.Name));
        Assert.Equal(
            [Customer.IdProperty.Name, newFk.PrincipalKey.Properties.Single().Name],
            principalType.GetProperties().Select(p => p.Name));
        Assert.Equal(Order.CustomerProperty.Name, newFk.DependentToPrincipal!.Name);
        Assert.Equal(Customer.OrdersProperty.Name, newFk.PrincipalToDependent!.Name);
    }

    [Fact]
    public void Cannot_ignore_property_that_is_part_of_same_or_higher_source_key()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        Assert.NotNull(entityBuilder.PrimaryKey([Order.IdProperty, Order.CustomerIdProperty], ConfigurationSource.Explicit));

        Assert.Null(entityBuilder.Ignore(Order.CustomerIdProperty.Name, ConfigurationSource.DataAnnotation));

        Assert.Contains(entityBuilder.Metadata.GetProperties(), p => p.Name == Order.CustomerIdProperty.Name);
        Assert.NotEmpty(entityBuilder.Metadata.GetKeys());
    }

    [Fact]
    public void Navigation_returns_same_value()
    {
        var modelBuilder = CreateModelBuilder();
        var principalEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit);
        var dependentEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        var foreignKeyBuilder = dependentEntityBuilder.HasRelationship(
            principalEntityBuilder.Metadata, ConfigurationSource.DataAnnotation)!;

        Assert.True(
            dependentEntityBuilder.CanHaveNavigation(
                Order.CustomerProperty.Name, Order.CustomerProperty.GetMemberType(), ConfigurationSource.Convention));

        foreignKeyBuilder = foreignKeyBuilder.HasNavigation(
            Order.CustomerProperty.Name,
            pointsToPrincipal: true,
            ConfigurationSource.DataAnnotation)!;

        Assert.True(
            dependentEntityBuilder.CanHaveNavigation(
                Order.CustomerProperty.Name, Order.CustomerProperty.GetMemberType(), ConfigurationSource.Explicit));
        Assert.True(
            principalEntityBuilder.CanHaveNavigation(
                Customer.OrdersProperty.Name, Customer.OrdersProperty.GetMemberType(), ConfigurationSource.Convention));

        foreignKeyBuilder = foreignKeyBuilder.HasNavigation(
            Customer.OrdersProperty.Name,
            pointsToPrincipal: false,
            ConfigurationSource.DataAnnotation)!;

        Assert.True(
            principalEntityBuilder.CanHaveNavigation(
                Customer.OrdersProperty.Name, Customer.OrdersProperty.GetMemberType(), ConfigurationSource.Explicit));

        var newForeignKeyBuilder = dependentEntityBuilder
            .HasRelationship(principalEntityBuilder.Metadata, ConfigurationSource.Convention)!.HasNavigation(
                Customer.OrdersProperty.Name,
                pointsToPrincipal: false,
                ConfigurationSource.Convention)!;
        Assert.Same(foreignKeyBuilder, newForeignKeyBuilder);
        newForeignKeyBuilder = principalEntityBuilder.HasRelationship(dependentEntityBuilder.Metadata, ConfigurationSource.Convention)!
            .HasNavigation(
                Order.CustomerProperty.Name,
                pointsToPrincipal: false,
            ConfigurationSource.Convention)!;
        Assert.Same(foreignKeyBuilder, newForeignKeyBuilder);

        Assert.Same(foreignKeyBuilder.Metadata, dependentEntityBuilder.Metadata.GetForeignKeys().Single());
        Assert.Empty(principalEntityBuilder.Metadata.GetForeignKeys());
        Assert.Empty(dependentEntityBuilder.Metadata.GetKeys());
        Assert.Same(foreignKeyBuilder.Metadata.PrincipalKey, principalEntityBuilder.Metadata.GetKeys().Single());
    }

    [Theory, MemberData(
         nameof(DataGenerator.GetCombinations),
         [new[] { typeof(ConfigurationSource), typeof(ConfigurationSource) }],
         MemberType = typeof(DataGenerator))]
    public void Can_ignore_navigation_in_hierarchy(ConfigurationSource ignoreSource, ConfigurationSource addSource)
    {
        VerifyIgnoreNavigation(typeof(Order), ignoreSource, addSource, ignoredFirst: true, setBaseFirst: true);
        VerifyIgnoreNavigation(typeof(SpecialOrder), ignoreSource, addSource, ignoredFirst: true, setBaseFirst: true);
        VerifyIgnoreNavigation(typeof(ExtraSpecialOrder), ignoreSource, addSource, ignoredFirst: true, setBaseFirst: true);
        VerifyIgnoreNavigation(typeof(Order), ignoreSource, addSource, ignoredFirst: false, setBaseFirst: true);
        VerifyIgnoreNavigation(typeof(SpecialOrder), ignoreSource, addSource, ignoredFirst: false, setBaseFirst: true);
        VerifyIgnoreNavigation(typeof(ExtraSpecialOrder), ignoreSource, addSource, ignoredFirst: false, setBaseFirst: true);

        VerifyIgnoreNavigation(typeof(Order), ignoreSource, addSource, ignoredFirst: true, setBaseFirst: false);
        VerifyIgnoreNavigation(typeof(SpecialOrder), ignoreSource, addSource, ignoredFirst: true, setBaseFirst: false);
        VerifyIgnoreNavigation(typeof(ExtraSpecialOrder), ignoreSource, addSource, ignoredFirst: true, setBaseFirst: false);
        VerifyIgnoreNavigation(typeof(Order), ignoreSource, addSource, ignoredFirst: false, setBaseFirst: false);
        VerifyIgnoreNavigation(typeof(SpecialOrder), ignoreSource, addSource, ignoredFirst: false, setBaseFirst: false);
        VerifyIgnoreNavigation(typeof(ExtraSpecialOrder), ignoreSource, addSource, ignoredFirst: false, setBaseFirst: false);
    }

    private void VerifyIgnoreNavigation(
        Type ignoredOnType,
        ConfigurationSource ignoreConfigurationSource,
        ConfigurationSource addConfigurationSource,
        bool ignoredFirst,
        bool setBaseFirst)
        => VerifyIgnoreMember(
            ignoredOnType, ignoreConfigurationSource, addConfigurationSource, ignoredFirst, setBaseFirst,
            et => et.Metadata.FindNavigation(Order.CustomerProperty.Name) != null,
            et => et.HasRelationship(
                    et.ModelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit)!.Metadata,
                    Order.CustomerProperty,
                    Customer.OrdersProperty,
                    addConfigurationSource)
                != null,
            modelBuilder => { },
            Order.CustomerProperty.Name);

    [Fact]
    public void Can_merge_with_intrahierarchical_relationship_of_higher_source()
    {
        var modelBuilder = CreateModelBuilder();
        var baseEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit);
        var derivedEntityBuilder = modelBuilder.Entity(typeof(SpecialCustomer), ConfigurationSource.Explicit);
        derivedEntityBuilder.HasBaseType(baseEntityBuilder.Metadata, ConfigurationSource.Convention);

        baseEntityBuilder.HasRelationship(derivedEntityBuilder.Metadata, ConfigurationSource.Explicit)!.HasNavigation(
            nameof(Customer.SpecialCustomer),
            pointsToPrincipal: true,
            ConfigurationSource.Explicit);

        var derivedRelationship = derivedEntityBuilder.HasRelationship(
            baseEntityBuilder.Metadata,
            nameof(SpecialCustomer.Customer),
            nameof(Customer.SpecialCustomer),
            ConfigurationSource.Convention)!;

        Assert.NotNull(derivedRelationship);

        var baseNavigation = baseEntityBuilder.Metadata.GetNavigations().Single();
        Assert.Equal(nameof(Customer.SpecialCustomer), baseNavigation.Name);
        Assert.Equal(nameof(SpecialCustomer.Customer), baseNavigation.Inverse?.Name);
    }

    [Fact]
    public void Relationship_does_not_return_same_instance_if_no_navigations()
    {
        var modelBuilder = CreateModelBuilder();
        var customerEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit);
        var orderEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        var relationshipBuilder = orderEntityBuilder.HasRelationship(customerEntityBuilder.Metadata, ConfigurationSource.Convention)!;

        Assert.NotNull(relationshipBuilder);
        Assert.NotSame(
            relationshipBuilder, orderEntityBuilder.HasRelationship(customerEntityBuilder.Metadata, ConfigurationSource.Convention));
        Assert.Equal(2, orderEntityBuilder.Metadata.GetForeignKeys().Count());
    }

    [Theory, MemberData(
         nameof(DataGenerator.GetCombinations),
         [new[] { typeof(ConfigurationSource), typeof(ConfigurationSource) }],
         MemberType = typeof(DataGenerator))]
    public void Can_ignore_skip_navigation_in_hierarchy(ConfigurationSource ignoreSource, ConfigurationSource addSource)
    {
        VerifyIgnoreSkipNavigation(typeof(Order), ignoreSource, addSource, ignoredFirst: true, setBaseFirst: true);
        VerifyIgnoreSkipNavigation(typeof(SpecialOrder), ignoreSource, addSource, ignoredFirst: true, setBaseFirst: true);
        VerifyIgnoreSkipNavigation(typeof(ExtraSpecialOrder), ignoreSource, addSource, ignoredFirst: true, setBaseFirst: true);
        VerifyIgnoreSkipNavigation(typeof(Order), ignoreSource, addSource, ignoredFirst: false, setBaseFirst: true);
        VerifyIgnoreSkipNavigation(typeof(SpecialOrder), ignoreSource, addSource, ignoredFirst: false, setBaseFirst: true);
        VerifyIgnoreSkipNavigation(typeof(ExtraSpecialOrder), ignoreSource, addSource, ignoredFirst: false, setBaseFirst: true);

        VerifyIgnoreSkipNavigation(typeof(Order), ignoreSource, addSource, ignoredFirst: true, setBaseFirst: false);
        VerifyIgnoreSkipNavigation(typeof(SpecialOrder), ignoreSource, addSource, ignoredFirst: true, setBaseFirst: false);
        VerifyIgnoreSkipNavigation(typeof(ExtraSpecialOrder), ignoreSource, addSource, ignoredFirst: true, setBaseFirst: false);
        VerifyIgnoreSkipNavigation(typeof(Order), ignoreSource, addSource, ignoredFirst: false, setBaseFirst: false);
        VerifyIgnoreSkipNavigation(typeof(SpecialOrder), ignoreSource, addSource, ignoredFirst: false, setBaseFirst: false);
        VerifyIgnoreSkipNavigation(typeof(ExtraSpecialOrder), ignoreSource, addSource, ignoredFirst: false, setBaseFirst: false);
    }

    private void VerifyIgnoreSkipNavigation(
        Type ignoredOnType,
        ConfigurationSource ignoreConfigurationSource,
        ConfigurationSource addConfigurationSource,
        bool ignoredFirst,
        bool setBaseFirst)
        => VerifyIgnoreMember(
            ignoredOnType, ignoreConfigurationSource, addConfigurationSource, ignoredFirst, setBaseFirst,
            et => et.Metadata.FindSkipNavigation(nameof(Order.Products)) != null,
            et => et.HasSkipNavigation(
                    MemberIdentity.Create(Order.ProductsProperty),
                    et.ModelBuilder.Entity(typeof(Product), ConfigurationSource.Explicit)!.Metadata,
                    addConfigurationSource)
                != null,
            modelBuilder => modelBuilder.Entity(typeof(Order), ConfigurationSource.Convention)!.HasRelationship(
                modelBuilder.Entity(typeof(Customer), ConfigurationSource.Convention)!.Metadata,
                Order.CustomerProperty,
                Customer.OrdersProperty,
                ConfigurationSource.Convention),
            nameof(Order.Products));

    [Theory, MemberData(
         nameof(DataGenerator.GetCombinations),
         [
             new[] { typeof(ConfigurationSource), typeof(ConfigurationSource), typeof(MemberType), typeof(MemberType), typeof(bool) }
         ],
         MemberType = typeof(DataGenerator))]
    public void Can_override_members_in_hierarchy(
        ConfigurationSource firstSource,
        ConfigurationSource secondSource,
        MemberType firstMemberType,
        MemberType secondMemberType,
        bool setBaseFirst)
    {
        VerifyOverrideMembers(typeof(Order), firstSource, secondSource, firstMemberType, secondMemberType, setBaseFirst);
        VerifyOverrideMembers(typeof(SpecialOrder), firstSource, secondSource, firstMemberType, secondMemberType, setBaseFirst);
        VerifyOverrideMembers(typeof(ExtraSpecialOrder), firstSource, secondSource, firstMemberType, secondMemberType, setBaseFirst);
    }

    private void VerifyOverrideMembers(
        Type firstType,
        ConfigurationSource firstSource,
        ConfigurationSource secondSource,
        MemberType firstMemberType,
        MemberType secondMemberType,
        bool setBaseFirst)
    {
        var modelBuilder = CreateModelBuilder();
        var productTypeBuilder = modelBuilder.Entity(typeof(Product), ConfigurationSource.Convention);
        productTypeBuilder.PrimaryKey([Product.IdProperty], ConfigurationSource.Convention);

        if (setBaseFirst)
        {
            ConfigureOrdersHierarchy(modelBuilder);
        }

        var firstEntityTypeBuilder = modelBuilder.Entity(firstType, ConfigurationSource.Convention);
        var secondEntityTypeBuilder = modelBuilder.Entity(typeof(SpecialOrder), ConfigurationSource.Convention);

        Assert.True(ConfigureMember(firstEntityTypeBuilder, firstMemberType, firstSource));

        if ((!setBaseFirst && firstEntityTypeBuilder != secondEntityTypeBuilder)
            || firstSource != ConfigurationSource.Explicit
            || secondSource != ConfigurationSource.Explicit
            || firstMemberType == secondMemberType)
        {
            Assert.Equal(
                (!setBaseFirst && firstEntityTypeBuilder != secondEntityTypeBuilder)
                || firstMemberType == secondMemberType
                || secondSource.Overrides(firstSource),
                ConfigureMember(secondEntityTypeBuilder, secondMemberType, secondSource));
        }
        else
        {
            var conflictingKind = firstMemberType switch
            {
                MemberType.Property => "property",
                MemberType.ComplexProperty => "complex property",
                MemberType.ServiceProperty => "service property",
                MemberType.Navigation => "navigation",
                MemberType.SkipNavigation => "skip navigation",
                _ => throw new InvalidOperationException()
            };
            var declaringTypeName = firstEntityTypeBuilder.Metadata.DisplayName();

            Assert.Equal(
                declaringTypeName == nameof(SpecialOrder)
                    ? CoreStrings.ConflictingPropertyOrNavigationWithKind(
                        nameof(Order.Products), nameof(SpecialOrder), conflictingKind)
                    : CoreStrings.ConflictingPropertyOrNavigationOnBaseType(
                        nameof(Order.Products), nameof(SpecialOrder), conflictingKind, declaringTypeName),
                Assert.Throws<InvalidOperationException>(() => ConfigureMember(secondEntityTypeBuilder, secondMemberType, secondSource))
                    .Message);

            return;
        }

        if (!setBaseFirst)
        {
            if (firstEntityTypeBuilder == secondEntityTypeBuilder
                || firstSource != ConfigurationSource.Explicit
                || secondSource != ConfigurationSource.Explicit
                || firstMemberType == secondMemberType)
            {
                ConfigureOrdersHierarchy(modelBuilder);
            }
            else
            {
                if (firstType == typeof(Order))
                {
                    Assert.Equal(
                        CoreStrings.DuplicatePropertiesOnBase(
                            nameof(SpecialOrder), nameof(Order),
                            nameof(SpecialOrder), nameof(Order.Products), nameof(Order), nameof(Order.Products)),
                        Assert.Throws<InvalidOperationException>(() => ConfigureOrdersHierarchy(modelBuilder)).Message);
                }
                else
                {
                    Assert.Equal(
                        CoreStrings.DuplicatePropertiesOnBase(
                            nameof(ExtraSpecialOrder), nameof(SpecialOrder),
                            nameof(ExtraSpecialOrder), nameof(Order.Products), nameof(SpecialOrder), nameof(Order.Products)),
                        Assert.Throws<InvalidOperationException>(() => ConfigureOrdersHierarchy(modelBuilder)).Message);
                }

                return;
            }
        }

        var leastDerivedType = firstEntityTypeBuilder.Metadata.LeastDerivedType(secondEntityTypeBuilder.Metadata);
        var shouldSecondWin = secondSource.Overrides(firstSource)
            && (secondSource != firstSource
                || setBaseFirst
                || secondEntityTypeBuilder.Metadata == leastDerivedType);

        var expectedDeclaringType = firstMemberType == secondMemberType
            ? leastDerivedType
            : shouldSecondWin
                ? secondEntityTypeBuilder.Metadata
                : firstEntityTypeBuilder.Metadata;

        var expectedMemberType = shouldSecondWin
            ? secondMemberType
            : firstMemberType;

        AssertDeclaringType(
            modelBuilder.Entity(typeof(ExtraSpecialOrder), ConfigurationSource.Convention),
            expectedDeclaringType!,
            expectedMemberType);
    }

    private bool ConfigureMember(
        InternalEntityTypeBuilder entityTypeBuilder,
        MemberType memberType,
        ConfigurationSource configurationSource)
    {
        switch (memberType)
        {
            case MemberType.Property:
                return entityTypeBuilder.Property(Order.ProductsProperty, configurationSource) != null;
            case MemberType.ComplexProperty:
                return entityTypeBuilder.ComplexProperty(
                        Order.ProductsProperty, complexTypeName: null, collection: true, configurationSource)
                    != null;
            case MemberType.ServiceProperty:
                return entityTypeBuilder.ServiceProperty(Order.ProductsProperty, configurationSource) != null;
            case MemberType.Navigation:
                return entityTypeBuilder.HasRelationship(
                        entityTypeBuilder.ModelBuilder.Entity(typeof(Product), ConfigurationSource.Explicit)!.Metadata,
                        Order.ProductsProperty,
                        null,
                        configurationSource)
                    != null;
            case MemberType.SkipNavigation:
                return entityTypeBuilder.HasSkipNavigation(
                        MemberIdentity.Create(Order.ProductsProperty),
                        entityTypeBuilder.ModelBuilder.Entity(typeof(Product), ConfigurationSource.Explicit)!.Metadata,
                        configurationSource)
                    != null;
        }

        return false;
    }

    private void AssertDeclaringType(
        InternalEntityTypeBuilder entityTypeBuilder,
        EntityType expectedDeclaringType,
        MemberType memberType)
    {
        Assert.Same(
            memberType == MemberType.Property ? expectedDeclaringType : null,
            GetDeclaringType(entityTypeBuilder, MemberType.Property));
        Assert.Same(
            memberType == MemberType.ComplexProperty ? expectedDeclaringType : null,
            GetDeclaringType(entityTypeBuilder, MemberType.ComplexProperty));
        Assert.Same(
            memberType == MemberType.ServiceProperty ? expectedDeclaringType : null,
            GetDeclaringType(entityTypeBuilder, MemberType.ServiceProperty));
        Assert.Same(
            memberType == MemberType.Navigation ? expectedDeclaringType : null,
            GetDeclaringType(entityTypeBuilder, MemberType.Navigation));
        Assert.Same(
            memberType == MemberType.SkipNavigation ? expectedDeclaringType : null,
            GetDeclaringType(entityTypeBuilder, MemberType.SkipNavigation));
    }

    private EntityType? GetDeclaringType(
        InternalEntityTypeBuilder entityTypeBuilder,
        MemberType memberType)
    {
        switch (memberType)
        {
            case MemberType.Property:
                return (EntityType?)entityTypeBuilder.Metadata.FindProperty(nameof(Order.Products))?.DeclaringType;
            case MemberType.ComplexProperty:
                return (EntityType?)entityTypeBuilder.Metadata.FindComplexProperty(nameof(Order.Products))?.DeclaringType;
            case MemberType.ServiceProperty:
                return entityTypeBuilder.Metadata.FindServiceProperty(nameof(Order.Products))?.DeclaringEntityType;
            case MemberType.Navigation:
                return entityTypeBuilder.Metadata.FindNavigation(nameof(Order.Products))?.DeclaringEntityType;
            case MemberType.SkipNavigation:
                return entityTypeBuilder.Metadata.FindSkipNavigation(nameof(Order.Products))?.DeclaringEntityType;
        }

        return null;
    }

    [Fact]
    public void Can_ignore_lower_source_weak_entity_type()
    {
        var modelBuilder = CreateModelBuilder();
        var principalEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit);
        var dependentEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        Assert.NotNull(dependentEntityBuilder.HasRelationship(principalEntityBuilder.Metadata, ConfigurationSource.Convention));

        Assert.NotNull(modelBuilder.Ignore(typeof(Order), ConfigurationSource.Explicit));

        Assert.Equal(typeof(Customer).FullName, modelBuilder.Metadata.GetEntityTypes().Single().Name);
    }

    [Fact]
    public void Can_ignore_lower_source_principal_entity_type()
    {
        var modelBuilder = CreateModelBuilder();
        var principalEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Convention);
        var dependentEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        Assert.NotNull(dependentEntityBuilder.HasRelationship(principalEntityBuilder.Metadata, ConfigurationSource.Convention));

        Assert.NotNull(modelBuilder.Ignore(typeof(Customer), ConfigurationSource.Explicit));

        Assert.Equal(typeof(Order).FullName, modelBuilder.Metadata.GetEntityTypes().Single().Name);
    }

    [Fact]
    public void Can_ignore_lower_source_navigation_to_dependent()
    {
        var modelBuilder = CreateModelBuilder();
        var principalEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit);
        var dependentEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        Assert.NotNull(
            dependentEntityBuilder.HasRelationship(
                principalEntityBuilder.Metadata, null, Customer.OrdersProperty.Name, ConfigurationSource.Convention));

        Assert.NotNull(principalEntityBuilder.Ignore(Customer.OrdersProperty.Name, ConfigurationSource.Explicit));

        Assert.Empty(dependentEntityBuilder.Metadata.GetForeignKeys());
        Assert.Empty(principalEntityBuilder.Metadata.GetForeignKeys());
        Assert.NotNull(principalEntityBuilder.Ignore(Customer.OrdersProperty.Name, ConfigurationSource.Convention));
        Assert.Null(
            dependentEntityBuilder.HasRelationship(
                principalEntityBuilder.Metadata, null, Customer.OrdersProperty.Name, ConfigurationSource.Convention));
    }

    [Fact]
    public void Can_ignore_lower_source_navigation_to_principal()
    {
        var modelBuilder = CreateModelBuilder();
        var principalEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit);
        var dependentEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        Assert.NotNull(
            dependentEntityBuilder.HasRelationship(
                principalEntityBuilder.Metadata, Order.CustomerProperty, null, ConfigurationSource.Convention));

        Assert.NotNull(dependentEntityBuilder.Ignore(Order.CustomerProperty.Name, ConfigurationSource.Explicit));

        Assert.Empty(dependentEntityBuilder.Metadata.GetForeignKeys());
        Assert.Empty(principalEntityBuilder.Metadata.GetForeignKeys());
        Assert.NotNull(dependentEntityBuilder.Ignore(Order.CustomerProperty.Name, ConfigurationSource.Convention));
        Assert.Null(
            dependentEntityBuilder.HasRelationship(
                principalEntityBuilder.Metadata, Order.CustomerProperty, null, ConfigurationSource.Convention));
    }

    [Fact]
    public void Cannot_add_navigation_to_principal_if_null_navigation_is_higher_source()
    {
        var modelBuilder = CreateModelBuilder();
        var principalEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit);
        var dependentEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        dependentEntityBuilder.HasRelationship(
            principalEntityBuilder.Metadata, null, Customer.OrdersProperty.Name, ConfigurationSource.Explicit);

        Assert.Null(
            dependentEntityBuilder.HasRelationship(
                principalEntityBuilder.Metadata, Order.CustomerProperty.Name, Customer.OrdersProperty.Name,
                ConfigurationSource.Convention));

        Assert.Empty(principalEntityBuilder.Metadata.GetForeignKeys());
        var fk = dependentEntityBuilder.Metadata.GetForeignKeys().Single();
        Assert.Null(fk.DependentToPrincipal?.Name);
        Assert.Equal(Customer.OrdersProperty.Name, fk.PrincipalToDependent!.Name);
    }

    [Fact]
    public void Cannot_add_navigation_to_dependent_if_null_navigation_is_higher_source()
    {
        var modelBuilder = CreateModelBuilder();
        var principalEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit);
        var dependentEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        dependentEntityBuilder.HasRelationship(
            principalEntityBuilder.Metadata, Order.CustomerProperty.Name, null, ConfigurationSource.Explicit);

        Assert.Null(
            dependentEntityBuilder.HasRelationship(
                principalEntityBuilder.Metadata, Order.CustomerProperty, Customer.OrdersProperty, ConfigurationSource.Convention));

        Assert.Empty(principalEntityBuilder.Metadata.GetForeignKeys());
        var fk = dependentEntityBuilder.Metadata.GetForeignKeys().Single();
        Assert.Null(fk.PrincipalToDependent?.Name);
        Assert.Equal(Order.CustomerProperty.Name, fk.DependentToPrincipal!.Name);
    }

    [Fact]
    public void Dependent_conflicting_relationship_is_not_removed_if_principal_conflicting_relationship_cannot_be_removed()
    {
        var modelBuilder = CreateModelBuilder();
        var principalEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit);
        var dependentEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        var orderRelationship = dependentEntityBuilder.HasRelationship(
            principalEntityBuilder.Metadata, Order.CustomerProperty.Name, null, ConfigurationSource.DataAnnotation)!;
        Assert.NotNull(orderRelationship);
        var customerRelationship = dependentEntityBuilder.HasRelationship(
                principalEntityBuilder.Metadata, null, Customer.NotCollectionOrdersProperty.Name, ConfigurationSource.Convention)
            !.HasEntityTypes(principalEntityBuilder.Metadata, dependentEntityBuilder.Metadata, ConfigurationSource.Convention)!;
        Assert.NotNull(customerRelationship);

        Assert.Null(
            principalEntityBuilder.HasRelationship(
                dependentEntityBuilder.Metadata, Customer.NotCollectionOrdersProperty.Name, Order.CustomerProperty.Name,
                ConfigurationSource.Convention));

        var orderFk = dependentEntityBuilder.Metadata.GetNavigations().Single().ForeignKey;
        var customerFk = principalEntityBuilder.Metadata.GetNavigations().Single().ForeignKey;
        Assert.Null(orderFk.PrincipalToDependent);
        Assert.Equal(Order.CustomerProperty.Name, orderFk.DependentToPrincipal!.Name);
        Assert.Equal(Customer.NotCollectionOrdersProperty.Name, customerFk.PrincipalToDependent!.Name);
        Assert.Null(customerFk.DependentToPrincipal);
    }

    [Fact]
    public void Principal_conflicting_relationship_is_not_removed_if_dependent_conflicting_relationship_cannot_be_removed()
    {
        var modelBuilder = CreateModelBuilder();
        var principalEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit);
        var dependentEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        var orderRelationship = dependentEntityBuilder.HasRelationship(
            principalEntityBuilder.Metadata, Order.CustomerProperty, null, ConfigurationSource.Convention)!;
        Assert.NotNull(orderRelationship);
        var customerRelationship = dependentEntityBuilder.HasRelationship(
                principalEntityBuilder.Metadata, null, Customer.NotCollectionOrdersProperty, ConfigurationSource.DataAnnotation)
            !.HasEntityTypes(principalEntityBuilder.Metadata, dependentEntityBuilder.Metadata, ConfigurationSource.DataAnnotation)!;
        Assert.NotNull(customerRelationship);

        Assert.Null(
            dependentEntityBuilder.HasRelationship(
                principalEntityBuilder.Metadata, Customer.NotCollectionOrdersProperty, Order.CustomerProperty,
                ConfigurationSource.Convention));

        Assert.Null(orderRelationship.Metadata.PrincipalToDependent);
        Assert.Equal(Order.CustomerProperty.Name, orderRelationship.Metadata.DependentToPrincipal!.Name);
        Assert.Equal(Customer.NotCollectionOrdersProperty.Name, customerRelationship.Metadata.PrincipalToDependent!.Name);
        Assert.Null(customerRelationship.Metadata.DependentToPrincipal);
    }

    [Fact]
    public void Conflicting_navigations_are_not_removed_if_conflicting_fk_cannot_be_removed()
    {
        var modelBuilder = CreateModelBuilder();
        var customerEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit);
        var orderEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        var fkProperty = orderEntityBuilder.Property(Order.IdProperty, ConfigurationSource.Explicit)!.Metadata;
        var key = customerEntityBuilder.PrimaryKey([Customer.IdProperty], ConfigurationSource.Explicit)!.Metadata;

        var orderRelationship = orderEntityBuilder.HasRelationship(
            customerEntityBuilder.Metadata, Order.CustomerProperty.Name, null, ConfigurationSource.Convention)!;
        Assert.NotNull(orderRelationship);
        var customerRelationship = orderEntityBuilder.HasRelationship(
            customerEntityBuilder.Metadata, null, Customer.NotCollectionOrdersProperty.Name, ConfigurationSource.Convention)!;
        Assert.NotNull(customerRelationship);
        var fkRelationship = orderEntityBuilder.HasRelationship(
                customerEntityBuilder.Metadata, [fkProperty], key, ConfigurationSource.DataAnnotation)
            !.IsUnique(false, ConfigurationSource.DataAnnotation)!;
        Assert.NotNull(fkRelationship);
        Assert.Same(
            fkRelationship.Metadata, orderEntityBuilder.Metadata.GetForeignKeys()
                .Single(fk => fk.DependentToPrincipal == null && fk.PrincipalToDependent == null));
        var fk1 = orderEntityBuilder.Metadata.FindNavigation(Order.CustomerProperty.Name)!.ForeignKey;
        Assert.NotSame(fkRelationship.Metadata, fk1);
        var fk2 = customerEntityBuilder.Metadata.FindNavigation(Customer.NotCollectionOrdersProperty.Name)!.ForeignKey;
        Assert.NotSame(fkRelationship.Metadata, fk2);
        Assert.NotSame(fk1, fk2);

        orderEntityBuilder.HasRelationship(customerEntityBuilder.Metadata, ConfigurationSource.Convention)!.HasNavigation(
                Order.CustomerProperty.Name,
                pointsToPrincipal: true,
                ConfigurationSource.Convention)!.HasNavigation(
                Customer.NotCollectionOrdersProperty.Name,
                pointsToPrincipal: false,
                ConfigurationSource.Convention)!
            .HasForeignKey([fkProperty], ConfigurationSource.Convention)
            ?.HasPrincipalKey(key.Properties, ConfigurationSource.Convention);

        var navigationFk = customerEntityBuilder.Metadata.GetNavigations().Single().ForeignKey;
        Assert.Same(navigationFk, orderEntityBuilder.Metadata.GetNavigations().Single().ForeignKey);
        Assert.NotSame(navigationFk, fkRelationship.Metadata);
        Assert.NotNull(fkRelationship.Metadata.Builder);
    }

    [Fact]
    public void Can_only_override_lower_or_equal_source_base_type()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Convention);
        var derivedEntityBuilder = modelBuilder.Entity(typeof(SpecialOrder), ConfigurationSource.Convention);

        Assert.Same(
            derivedEntityBuilder,
            derivedEntityBuilder.HasBaseType(entityBuilder.Metadata, ConfigurationSource.DataAnnotation));
        Assert.Null(modelBuilder.Ignore(entityBuilder.Metadata.Name, ConfigurationSource.Convention));
        Assert.Same(
            derivedEntityBuilder,
            derivedEntityBuilder.HasBaseType((Type?)null, ConfigurationSource.DataAnnotation));
        Assert.Same(
            derivedEntityBuilder,
            derivedEntityBuilder.HasBaseType(entityBuilder.Metadata, ConfigurationSource.Explicit));
        Assert.Null(derivedEntityBuilder.HasBaseType((string?)null, ConfigurationSource.Convention));
        Assert.Same(entityBuilder.Metadata, derivedEntityBuilder.Metadata.BaseType);
    }

    [Fact]
    public void Can_only_override_existing_base_type_explicitly()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        var derivedEntityBuilder = modelBuilder.Entity(typeof(SpecialOrder), ConfigurationSource.Convention);
        derivedEntityBuilder.Metadata.SetBaseType(entityBuilder.Metadata, ConfigurationSource.Explicit);

        Assert.Same(derivedEntityBuilder, derivedEntityBuilder.HasBaseType(entityBuilder.Metadata, ConfigurationSource.Convention));
        Assert.Null(derivedEntityBuilder.HasBaseType((EntityType?)null, ConfigurationSource.Convention));
        Assert.Same(derivedEntityBuilder, derivedEntityBuilder.HasBaseType((EntityType?)null, ConfigurationSource.Explicit));
        Assert.Null(derivedEntityBuilder.Metadata.BaseType);
    }

    [Fact]
    public void Can_set_base_type_if_duplicate_properties_of_higher_source()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        entityBuilder.Property(Order.IdProperty, ConfigurationSource.Convention);
        var derivedEntityBuilder = modelBuilder.Entity(typeof(SpecialOrder), ConfigurationSource.Convention);
        derivedEntityBuilder.Property(Order.IdProperty, ConfigurationSource.DataAnnotation);

        Assert.Same(
            derivedEntityBuilder,
            derivedEntityBuilder.HasBaseType(entityBuilder.Metadata.Name, ConfigurationSource.Convention));
        Assert.Same(entityBuilder.Metadata, derivedEntityBuilder.Metadata.BaseType);
        Assert.Single(entityBuilder.Metadata.GetDeclaredProperties());
        Assert.Empty(derivedEntityBuilder.Metadata.GetDeclaredProperties());
    }

    [Fact]
    public void Can_only_set_base_type_if_keys_of_data_annotation_or_lower_source()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        var derivedEntityBuilder = modelBuilder.Entity(typeof(SpecialOrder), ConfigurationSource.Convention);
        derivedEntityBuilder.HasKey([Order.IdProperty], ConfigurationSource.Explicit);

        Assert.Null(derivedEntityBuilder.HasBaseType(entityBuilder.Metadata, ConfigurationSource.Convention));
        Assert.Null(derivedEntityBuilder.Metadata.BaseType);
        Assert.Single(derivedEntityBuilder.Metadata.GetDeclaredKeys());

        entityBuilder.HasKey([Order.IdProperty], ConfigurationSource.DataAnnotation);
        Assert.Same(
            derivedEntityBuilder,
            derivedEntityBuilder.HasBaseType(typeof(Order), ConfigurationSource.Explicit));
        Assert.Same(entityBuilder.Metadata, derivedEntityBuilder.Metadata.BaseType);
        Assert.Empty(derivedEntityBuilder.Metadata.GetDeclaredKeys());
    }

    [Fact]
    public void Cannot_set_base_type_for_relationship_with_explicit_conflicting_incompatible_navigations()
    {
        var modelBuilder = CreateModelBuilder();
        var principalEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit);
        var dependentEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        Assert.NotNull(
            dependentEntityBuilder.HasRelationship(
                principalEntityBuilder.Metadata, Order.CustomerProperty.Name, null, ConfigurationSource.Explicit));

        var derivedPrincipalEntityBuilder = modelBuilder.Entity(typeof(SpecialCustomer), ConfigurationSource.Explicit)
            .HasBaseType((string?)null, ConfigurationSource.Explicit)!;
        var derivedDependentEntityBuilder = modelBuilder.Entity(typeof(SpecialOrder), ConfigurationSource.Convention);
        Assert.NotNull(
            derivedDependentEntityBuilder.HasRelationship(
                derivedPrincipalEntityBuilder.Metadata, Order.CustomerProperty.Name, null, ConfigurationSource.Explicit));

        Assert.Null(derivedDependentEntityBuilder.HasBaseType(dependentEntityBuilder.Metadata, ConfigurationSource.Convention));
        Assert.Null(derivedDependentEntityBuilder.Metadata.BaseType);
        Assert.Single(derivedDependentEntityBuilder.Metadata.GetDeclaredNavigations());

        Assert.Equal(
            CoreStrings.DuplicatePropertiesOnBase(
                nameof(SpecialOrder), nameof(Order),
                nameof(SpecialOrder), nameof(Order.Customer), nameof(Order), nameof(Order.Customer)),
            Assert.Throws<InvalidOperationException>(()
                    => derivedDependentEntityBuilder.HasBaseType(dependentEntityBuilder.Metadata, ConfigurationSource.Explicit))
                .Message);
    }

    [Fact]
    public void Can_set_base_type_for_relationship_with_explicit_conflicting_foreign_key()
    {
        var modelBuilder = CreateModelBuilder();
        var dependentEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        dependentEntityBuilder.HasRelationship(
            typeof(Customer).FullName!, [Order.CustomerIdProperty.Name], ConfigurationSource.Explicit);

        var derivedDependentEntityBuilder = modelBuilder.Entity(typeof(SpecialOrder), ConfigurationSource.Convention);
        derivedDependentEntityBuilder.HasRelationship(
            typeof(Customer).FullName!, [Order.CustomerIdProperty.Name], ConfigurationSource.Explicit);

        Assert.Same(
            derivedDependentEntityBuilder,
            derivedDependentEntityBuilder.HasBaseType(dependentEntityBuilder.Metadata, ConfigurationSource.Convention));
        Assert.Same(dependentEntityBuilder.Metadata, derivedDependentEntityBuilder.Metadata.BaseType);
        Assert.Single(dependentEntityBuilder.Metadata.GetDeclaredForeignKeys());
        Assert.Empty(derivedDependentEntityBuilder.Metadata.GetDeclaredForeignKeys());
    }

    [Fact]
    public void Setting_base_type_preserves_index()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        var derivedEntityBuilder = modelBuilder.Entity(typeof(SpecialOrder), ConfigurationSource.Convention);
        derivedEntityBuilder.Property(Order.IdProperty, ConfigurationSource.Convention);
        derivedEntityBuilder.HasIndex([Order.IdProperty.Name], ConfigurationSource.DataAnnotation)
            !.IsUnique(true, ConfigurationSource.Convention);
        Assert.Single(derivedEntityBuilder.Metadata.GetDeclaredIndexes());

        Assert.Same(
            derivedEntityBuilder,
            derivedEntityBuilder.HasBaseType(entityBuilder.Metadata, ConfigurationSource.Convention));

        Assert.Single(derivedEntityBuilder.Metadata.GetDeclaredIndexes());
        Assert.True(derivedEntityBuilder.Metadata.GetDeclaredIndexes().First().IsUnique);
    }

    [Fact]
    public void Setting_base_type_preserves_non_conflicting_referencing_relationship()
    {
        var modelBuilder = CreateModelBuilder();
        var principalEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit);
        principalEntityBuilder.PrimaryKey([Customer.IdProperty], ConfigurationSource.Explicit);
        var dependentEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        var derivedPrincipalEntityBuilder = modelBuilder.Entity(typeof(SpecialCustomer), ConfigurationSource.Convention);
        var derivedIdProperty = derivedPrincipalEntityBuilder.Property(Customer.IdProperty, ConfigurationSource.Convention)!.Metadata;

        dependentEntityBuilder.HasRelationship(
                derivedPrincipalEntityBuilder.Metadata,
                Order.CustomerProperty.Name,
                Customer.OrdersProperty.Name,
                ConfigurationSource.Convention)!
            .HasPrincipalKey([derivedIdProperty], ConfigurationSource.Convention);
        Assert.Single(derivedPrincipalEntityBuilder.Metadata.GetDeclaredKeys());

        Assert.Same(
            derivedPrincipalEntityBuilder,
            derivedPrincipalEntityBuilder.HasBaseType(principalEntityBuilder.Metadata, ConfigurationSource.Convention));

        Assert.Single(principalEntityBuilder.Metadata.GetDeclaredKeys());
        Assert.Empty(derivedPrincipalEntityBuilder.Metadata.GetDeclaredKeys());
        Assert.Empty(derivedPrincipalEntityBuilder.Metadata.GetForeignKeys());
        Assert.Empty(principalEntityBuilder.Metadata.GetReferencingForeignKeys());
        var fk = derivedPrincipalEntityBuilder.Metadata.GetReferencingForeignKeys().Single();
        Assert.Equal(Order.CustomerProperty.Name, fk.DependentToPrincipal!.Name);
        Assert.Equal(Customer.OrdersProperty.Name, fk.PrincipalToDependent!.Name);
    }

    [Fact]
    public void Setting_base_type_preserves_non_conflicting_relationship_on_duplicate_foreign_key_properties()
    {
        var modelBuilder = CreateModelBuilder();
        var principalEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit);
        principalEntityBuilder.PrimaryKey([Customer.IdProperty, Customer.UniqueProperty], ConfigurationSource.Explicit);
        var dependentEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        var derivedDependentEntityBuilder = modelBuilder.Entity(typeof(SpecialOrder), ConfigurationSource.Convention);
        var derivedIdProperty = derivedDependentEntityBuilder.Property(Order.IdProperty, ConfigurationSource.Convention)!.Metadata;

        derivedDependentEntityBuilder.HasRelationship(
                principalEntityBuilder.Metadata,
                Order.CustomerProperty.Name,
                Customer.SpecialOrdersProperty.Name,
                ConfigurationSource.DataAnnotation)!
            .HasForeignKey([derivedIdProperty], ConfigurationSource.DataAnnotation);

        Assert.Same(
            derivedDependentEntityBuilder,
            derivedDependentEntityBuilder.HasBaseType(dependentEntityBuilder.Metadata, ConfigurationSource.Convention));
        Assert.Empty(dependentEntityBuilder.Metadata.GetForeignKeys());
        Assert.Empty(dependentEntityBuilder.Metadata.GetDeclaredProperties());
        var fk = derivedDependentEntityBuilder.Metadata.GetForeignKeys().Single();
        Assert.Equal(Order.CustomerProperty.Name, fk.DependentToPrincipal!.Name);
        Assert.Equal(Customer.SpecialOrdersProperty.Name, fk.PrincipalToDependent!.Name);
        Assert.Equal(Order.IdProperty.Name, fk.Properties.Single().Name);
    }

    [Fact]
    public void Setting_base_type_fixes_relationship_conflicting_with_PK()
    {
        var modelBuilder = CreateModelBuilder();
        var principalEntityBuilder = modelBuilder.Entity(typeof(Customer), ConfigurationSource.Explicit);
        principalEntityBuilder.PrimaryKey([Customer.IdProperty], ConfigurationSource.Explicit);
        var dependentEntityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        dependentEntityBuilder.PrimaryKey([Order.IdProperty], ConfigurationSource.Explicit);
        var derivedDependentEntityBuilder = modelBuilder.Entity(typeof(SpecialOrder), ConfigurationSource.Convention);
        derivedDependentEntityBuilder.PrimaryKey([Order.IdProperty], ConfigurationSource.Convention);
        var derivedIdProperty = derivedDependentEntityBuilder.Property(Order.IdProperty, ConfigurationSource.Convention)!.Metadata;

        derivedDependentEntityBuilder.HasRelationship(
                principalEntityBuilder.Metadata,
                Order.CustomerProperty.Name,
                Customer.SpecialOrdersProperty.Name,
                ConfigurationSource.Explicit)!
            .HasForeignKey([derivedIdProperty], ConfigurationSource.Convention);

        Assert.Same(
            derivedDependentEntityBuilder,
            derivedDependentEntityBuilder.HasBaseType(dependentEntityBuilder.Metadata, ConfigurationSource.DataAnnotation));
        Assert.Empty(dependentEntityBuilder.Metadata.GetForeignKeys());
        var fk = derivedDependentEntityBuilder.Metadata.GetForeignKeys().Single();
        Assert.Equal(Order.CustomerProperty.Name, fk.DependentToPrincipal!.Name);
        Assert.Equal(Customer.SpecialOrdersProperty.Name, fk.PrincipalToDependent!.Name);
        Assert.NotEqual(Order.IdProperty.Name, fk.Properties.Single().Name);
        Assert.Single(dependentEntityBuilder.Metadata.GetDeclaredProperties());
    }

    [Fact]
    public void Setting_base_type_removes_duplicate_derived_service_properties()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        entityBuilder.PrimaryKey([Order.IdProperty], ConfigurationSource.Explicit);
        entityBuilder.ServiceProperty(Order.ContextProperty, ConfigurationSource.Explicit);
        var derivedEntityBuilder = modelBuilder.Entity(typeof(SpecialOrder), ConfigurationSource.Convention);
        derivedEntityBuilder.PrimaryKey([Order.IdProperty], ConfigurationSource.Convention);
        derivedEntityBuilder.ServiceProperty(Order.ContextProperty, ConfigurationSource.Convention);

        Assert.Same(
            derivedEntityBuilder,
            derivedEntityBuilder.HasBaseType(entityBuilder.Metadata, ConfigurationSource.Convention));

        Assert.Single(entityBuilder.Metadata.GetServiceProperties());
        Assert.Empty(derivedEntityBuilder.Metadata.GetDeclaredServiceProperties());
    }

    [Fact]
    public void Setting_base_type_preserves_duplicate_base_service_properties()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);
        entityBuilder.PrimaryKey([Order.IdProperty], ConfigurationSource.Explicit);
        entityBuilder.ServiceProperty(Order.ContextProperty, ConfigurationSource.Explicit);
        var derivedEntityBuilder = modelBuilder.Entity(typeof(SpecialOrder), ConfigurationSource.Convention);
        derivedEntityBuilder.PrimaryKey([Order.IdProperty], ConfigurationSource.Convention);
        derivedEntityBuilder.ServiceProperty(Order.ContextProperty, ConfigurationSource.Explicit);

        Assert.Same(
            derivedEntityBuilder,
            derivedEntityBuilder.HasBaseType(entityBuilder.Metadata, ConfigurationSource.DataAnnotation));

        Assert.Single(entityBuilder.Metadata.GetServiceProperties());
        Assert.Empty(derivedEntityBuilder.Metadata.GetDeclaredServiceProperties());
    }

    [Fact]
    public void Can_add_primitive_collection_property_with_element_type()
    {
        IConventionEntityType entityType = CreateModelBuilder().Entity(typeof(Order), ConfigurationSource.Convention).Metadata;

        var shadowProperty = entityType.AddPrimitiveCollection("Shadow", typeof(List<int>), typeof(int));
        Assert.NotNull(shadowProperty);
        Assert.Equal(typeof(int), shadowProperty.GetElementType()!.ClrType);
        Assert.True(shadowProperty.IsPrimitiveCollection);

        var memberProperty = entityType.AddPrimitiveCollection(
            nameof(Order.Numbers), typeof(List<int>), Order.NumbersProperty, typeof(int));
        Assert.NotNull(memberProperty);
        Assert.Equal(typeof(int), memberProperty.GetElementType()!.ClrType);
        Assert.True(memberProperty.IsPrimitiveCollection);
        Assert.Same(Order.NumbersProperty, memberProperty.GetIdentifyingMemberInfo());
    }

    [Fact]
    public void CanHavePrimitiveCollection_compares_element_type_with_the_configured_one()
    {
        IConventionEntityTypeBuilder typeBuilder = CreateModelBuilder().Entity(typeof(Order), ConfigurationSource.Convention);

        Assert.NotNull(typeBuilder.PrimitiveCollection(Order.NumbersProperty, typeof(int), fromDataAnnotation: true));

        // A matching element type is compatible, and a null element type reuses the configured one.
        Assert.True(typeBuilder.CanHavePrimitiveCollection(Order.NumbersProperty, typeof(int)));
        Assert.True(typeBuilder.CanHavePrimitiveCollection(Order.NumbersProperty, elementType: null));
        Assert.True(typeBuilder.CanHavePrimitiveCollection(typeof(List<int>), nameof(Order.Numbers), typeof(int)));
        Assert.True(typeBuilder.CanHavePrimitiveCollection(typeof(List<int>), nameof(Order.Numbers), elementType: null));

        // A different element type cannot override the configured one from a lower configuration source.
        Assert.False(typeBuilder.CanHavePrimitiveCollection(Order.NumbersProperty, typeof(long)));
        Assert.False(typeBuilder.CanHavePrimitiveCollection(typeof(List<int>), nameof(Order.Numbers), typeof(long)));

        // A different element type can override the configured one from an equal/higher configuration source.
        Assert.True(typeBuilder.CanHavePrimitiveCollection(Order.NumbersProperty, typeof(long), fromDataAnnotation: true));
        Assert.True(
            typeBuilder.CanHavePrimitiveCollection(typeof(List<int>), nameof(Order.Numbers), typeof(long), fromDataAnnotation: true));

        // Without a configured element type a non-collection type with no requested element type cannot be a collection.
        Assert.False(typeBuilder.CanHavePrimitiveCollection(typeof(int), "Scalar", elementType: null));
        Assert.False(typeBuilder.CanHavePrimitiveCollection(propertyType: null, nameof(Order.Id), elementType: null));
        Assert.True(typeBuilder.CanHavePrimitiveCollection(typeof(List<int>), "Other", elementType: null));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Can_reapply_explicit_discriminator_completeness(bool complete)
    {
        var entityType = CreateModelBuilder().Entity(typeof(Order), ConfigurationSource.Explicit).Metadata;
        var builder = new DiscriminatorBuilder(entityType);
        builder.IsComplete(complete);

        var conventionBuilder = (IConventionDiscriminatorBuilder)builder;
        Assert.True(conventionBuilder.CanSetIsComplete(complete));
        Assert.False(conventionBuilder.CanSetIsComplete(!complete));
    }

    [Fact]
    public void Can_access_discriminator()
    {
        IConventionEntityTypeBuilder typeBuilder = CreateModelBuilder().Entity(typeof(Order), ConfigurationSource.Convention);
        Assert.NotNull(typeBuilder.HasDiscriminator());
        Assert.Equal("Discriminator", typeBuilder.Metadata.FindDiscriminatorProperty()!.Name);
        Assert.Equal(typeof(string), typeBuilder.Metadata.FindDiscriminatorProperty()!.ClrType);

        Assert.NotNull(typeBuilder.HasNoDiscriminator());
        Assert.Null(typeBuilder.Metadata.FindDiscriminatorProperty());
        Assert.Empty(typeBuilder.Metadata.GetProperties());

        Assert.NotNull(typeBuilder.HasDiscriminator("Splod", typeof(int?)));
        Assert.Equal("Splod", typeBuilder.Metadata.FindDiscriminatorProperty()!.Name);
        Assert.Equal(typeof(int?), typeBuilder.Metadata.FindDiscriminatorProperty()!.ClrType);
        Assert.Equal("Splod", typeBuilder.Metadata.GetProperties().Single().Name);

        Assert.NotNull(typeBuilder.HasDiscriminator(Order.CustomerUniqueProperty, fromDataAnnotation: true));
        Assert.Equal(Order.CustomerUniqueProperty.Name, typeBuilder.Metadata.FindDiscriminatorProperty()!.Name);
        Assert.Equal(typeof(Guid?), typeBuilder.Metadata.FindDiscriminatorProperty()!.ClrType);
        Assert.Equal(Order.CustomerUniqueProperty.Name, typeBuilder.Metadata.GetProperties().Single().Name);

        Assert.Null(typeBuilder.HasDiscriminator("Splew", typeof(int?)));
        Assert.Equal(Order.CustomerUniqueProperty.Name, typeBuilder.Metadata.FindDiscriminatorProperty()!.Name);
        Assert.Equal(typeof(Guid?), typeBuilder.Metadata.FindDiscriminatorProperty()!.ClrType);
        Assert.Equal(Order.CustomerUniqueProperty.Name, typeBuilder.Metadata.GetProperties().Single().Name);

        Assert.NotNull(typeBuilder.HasDiscriminator(typeof(int), fromDataAnnotation: true));
        Assert.Null(typeBuilder.HasDiscriminator(typeof(long)));
        Assert.Equal("Discriminator", typeBuilder.Metadata.FindDiscriminatorProperty()!.Name);
        Assert.Equal(typeof(int), typeBuilder.Metadata.FindDiscriminatorProperty()!.ClrType);

        Assert.Null(typeBuilder.HasNoDiscriminator());
    }

    [Fact]
    public void Discriminator_with_type_different_from_CLR_property_throws_only_if_explicit()
    {
        var entityBuilder = CreateModelBuilder().Entity(typeof(Order), ConfigurationSource.Explicit)!;
        var propertyBuilder = entityBuilder.Property(Order.IdProperty, ConfigurationSource.Explicit)!;

        Assert.False(entityBuilder.CanSetDiscriminator(Order.IdProperty.Name, typeof(string), ConfigurationSource.Convention));
        Assert.False(entityBuilder.CanSetDiscriminator(Order.IdProperty.Name, typeof(string), ConfigurationSource.DataAnnotation));
        Assert.True(entityBuilder.CanSetDiscriminator(Order.IdProperty.Name, typeof(string), ConfigurationSource.Explicit));

        Assert.Null(entityBuilder.HasDiscriminator(Order.IdProperty.Name, typeof(string), ConfigurationSource.Convention));
        Assert.Null(entityBuilder.HasDiscriminator(Order.IdProperty.Name, typeof(string), ConfigurationSource.DataAnnotation));

        Assert.Equal(
            CoreStrings.PropertyWrongClrType(Order.IdProperty.Name, nameof(Order), "int", "string"),
            Assert.Throws<InvalidOperationException>(
                () => entityBuilder.HasDiscriminator(Order.IdProperty.Name, typeof(string), ConfigurationSource.Explicit)).Message);

        Assert.Same(propertyBuilder.Metadata, entityBuilder.Metadata.FindProperty(Order.IdProperty.Name));
        Assert.Null(((IReadOnlyEntityType)entityBuilder.Metadata).FindDiscriminatorProperty());
    }

    // Checks that the explicit retry in GetOrCreateDiscriminatorProperty throws when the CLR member isn't in the model
    [Fact]
    public void Discriminator_with_type_different_from_CLR_property_not_in_model_throws_only_if_explicit()
    {
        var entityBuilder = CreateModelBuilder().Entity(typeof(Order), ConfigurationSource.Explicit)!;
        Assert.Null(entityBuilder.Metadata.FindProperty(Order.IdProperty.Name));

        Assert.False(entityBuilder.CanSetDiscriminator(Order.IdProperty.Name, typeof(string), ConfigurationSource.Convention));
        Assert.False(entityBuilder.CanSetDiscriminator(Order.IdProperty.Name, typeof(string), ConfigurationSource.DataAnnotation));
        Assert.True(entityBuilder.CanSetDiscriminator(Order.IdProperty.Name, typeof(string), ConfigurationSource.Explicit));

        Assert.Null(entityBuilder.HasDiscriminator(Order.IdProperty.Name, typeof(string), ConfigurationSource.Convention));

        Assert.Equal(
            CoreStrings.PropertyWrongClrType(Order.IdProperty.Name, nameof(Order), "int", "string"),
            Assert.Throws<InvalidOperationException>(
                () => entityBuilder.HasDiscriminator(Order.IdProperty.Name, typeof(string), ConfigurationSource.Explicit)).Message);

        Assert.Null(entityBuilder.Metadata.FindProperty(Order.IdProperty.Name));
        Assert.Null(((IReadOnlyEntityType)entityBuilder.Metadata).FindDiscriminatorProperty());
    }

    [Fact]
    public void Complex_type_discriminator_with_type_different_from_CLR_property_throws_only_if_explicit()
    {
        var entityBuilder = CreateModelBuilder().Entity(typeof(EntityWithComplexProperty), ConfigurationSource.Explicit)!;
        var complexTypeBuilder = entityBuilder.ComplexProperty(
                EntityWithComplexProperty.DetailsProperty, complexTypeName: null, collection: false, ConfigurationSource.Explicit)!
            .Metadata.ComplexType.Builder;
        var propertyBuilder = complexTypeBuilder.Property(
            typeof(ComplexDetails).GetProperty(nameof(ComplexDetails.Name))!, ConfigurationSource.Explicit)!;

        Assert.Null(complexTypeBuilder.HasDiscriminator(nameof(ComplexDetails.Name), typeof(int), ConfigurationSource.Convention));

        // Without a type the discriminator is a string, which doesn't match the int CLR property
        var rank = nameof(ComplexDetails.Rank);
        Assert.False(complexTypeBuilder.CanSetDiscriminator(rank, type: null, ConfigurationSource.Convention));
        Assert.False(complexTypeBuilder.CanSetDiscriminator(rank, type: null, ConfigurationSource.DataAnnotation));
        Assert.True(complexTypeBuilder.CanSetDiscriminator(rank, type: null, ConfigurationSource.Explicit));
        Assert.Null(complexTypeBuilder.HasDiscriminator(rank, type: null, ConfigurationSource.DataAnnotation));

        Assert.Equal(
            CoreStrings.PropertyWrongClrType(
                nameof(ComplexDetails.Name), complexTypeBuilder.Metadata.DisplayName(), "string", "int"),
            Assert.Throws<InvalidOperationException>(
                () => complexTypeBuilder.HasDiscriminator(
                    nameof(ComplexDetails.Name), typeof(int), ConfigurationSource.Explicit)).Message);

        Assert.Same(propertyBuilder.Metadata, complexTypeBuilder.Metadata.FindProperty(nameof(ComplexDetails.Name)));
        Assert.Null(((IReadOnlyComplexType)complexTypeBuilder.Metadata).FindDiscriminatorProperty());
    }

    [Fact]
    public void Default_discriminator_with_type_different_from_CLR_property_throws_only_if_explicit()
    {
        var entityBuilder = CreateModelBuilder().Entity(typeof(EntityWithIntDiscriminator), ConfigurationSource.Explicit)!;
        var propertyBuilder = entityBuilder.Property(
            EntityWithIntDiscriminator.DiscriminatorProperty, ConfigurationSource.Explicit)!;
        var name = nameof(EntityWithIntDiscriminator.Discriminator);

        Assert.False(entityBuilder.CanSetDiscriminator(name, type: null, ConfigurationSource.Convention));
        Assert.False(entityBuilder.CanSetDiscriminator(name, type: null, ConfigurationSource.DataAnnotation));
        Assert.True(entityBuilder.CanSetDiscriminator(name, type: null, ConfigurationSource.Explicit));
        Assert.True(entityBuilder.CanSetDiscriminator(name, typeof(int), ConfigurationSource.Convention));

        Assert.Null(entityBuilder.HasDiscriminator(ConfigurationSource.Convention));
        Assert.Null(entityBuilder.HasDiscriminator(ConfigurationSource.DataAnnotation));
        Assert.Null(
            entityBuilder.HasDiscriminator(
                nameof(EntityWithIntDiscriminator.Discriminator), type: null, ConfigurationSource.DataAnnotation));

        Assert.Equal(
            CoreStrings.PropertyWrongClrType(
                nameof(EntityWithIntDiscriminator.Discriminator), nameof(EntityWithIntDiscriminator), "int", "string"),
            Assert.Throws<InvalidOperationException>(
                () => entityBuilder.HasDiscriminator(ConfigurationSource.Explicit)).Message);

        Assert.Same(
            propertyBuilder.Metadata, entityBuilder.Metadata.FindProperty(nameof(EntityWithIntDiscriminator.Discriminator)));
        Assert.Null(((IReadOnlyEntityType)entityBuilder.Metadata).FindDiscriminatorProperty());
    }

    [Fact]
    public void Discriminator_without_type_replaces_shadow_property_with_different_type_only_if_source_overrides()
    {
        var entityBuilder = CreateModelBuilder().Entity(typeof(Order), ConfigurationSource.Explicit)!;
        Assert.NotNull(entityBuilder.Property(typeof(int), "Discriminator", ConfigurationSource.Explicit));

        Assert.False(entityBuilder.CanSetDiscriminator("Discriminator", type: null, ConfigurationSource.Convention));
        Assert.False(entityBuilder.CanSetDiscriminator("Discriminator", type: null, ConfigurationSource.DataAnnotation));
        Assert.Null(entityBuilder.HasDiscriminator("Discriminator", type: null, ConfigurationSource.DataAnnotation));
        Assert.Equal(typeof(int), entityBuilder.Metadata.FindProperty("Discriminator")!.ClrType);

        Assert.True(entityBuilder.CanSetDiscriminator("Discriminator", type: null, ConfigurationSource.Explicit));
        Assert.NotNull(entityBuilder.HasDiscriminator("Discriminator", type: null, ConfigurationSource.Explicit));
        Assert.Equal(typeof(string), ((IReadOnlyEntityType)entityBuilder.Metadata).FindDiscriminatorProperty()!.ClrType);
    }

    // Checks that the explicit retry in GetOrCreateDiscriminatorProperty replaces a shadow property of another type
    [Fact]
    public void Explicit_discriminator_replaces_shadow_property_with_different_type()
    {
        var entityBuilder = CreateModelBuilder().Entity(typeof(Order), ConfigurationSource.Explicit)!;
        Assert.NotNull(entityBuilder.Property(typeof(int), "Shadow", ConfigurationSource.Explicit));

        Assert.Null(entityBuilder.HasDiscriminator("Shadow", typeof(string), ConfigurationSource.DataAnnotation));
        Assert.Equal(typeof(int), entityBuilder.Metadata.FindProperty("Shadow")!.ClrType);

        Assert.NotNull(entityBuilder.HasDiscriminator("Shadow", typeof(string), ConfigurationSource.Explicit));

        var discriminator = ((IReadOnlyEntityType)entityBuilder.Metadata).FindDiscriminatorProperty()!;
        Assert.Equal("Shadow", discriminator.Name);
        Assert.Equal(typeof(string), discriminator.ClrType);
        Assert.Same(discriminator, entityBuilder.Metadata.FindProperty("Shadow"));
    }

    [Fact]
    public void Discriminator_on_ignored_CLR_property_is_set_if_the_source_overrides_the_ignore()
    {
        var entityBuilder = CreateModelBuilder().Entity(typeof(Order), ConfigurationSource.Explicit)!;
        Assert.NotNull(entityBuilder.Ignore(Order.CustomerIdProperty.Name, ConfigurationSource.Explicit));

        Assert.Null(entityBuilder.HasDiscriminator(Order.CustomerIdProperty.Name, typeof(int), ConfigurationSource.Convention));
        Assert.Null(
            entityBuilder.HasDiscriminator(Order.CustomerIdProperty.Name, typeof(int), ConfigurationSource.DataAnnotation));
        Assert.Null(((IReadOnlyEntityType)entityBuilder.Metadata).FindDiscriminatorProperty());
        Assert.Equal(
            ConfigurationSource.Explicit,
            entityBuilder.Metadata.FindIgnoredConfigurationSource(Order.CustomerIdProperty.Name));

        Assert.NotNull(
            entityBuilder.HasDiscriminator(Order.CustomerIdProperty.Name, typeof(int), ConfigurationSource.Explicit));

        var discriminator = ((IReadOnlyEntityType)entityBuilder.Metadata).FindDiscriminatorProperty()!;
        Assert.Equal(Order.CustomerIdProperty.Name, discriminator.Name);
        Assert.Same(Order.CustomerIdProperty, discriminator.PropertyInfo);
        Assert.Null(entityBuilder.Metadata.FindIgnoredConfigurationSource(Order.CustomerIdProperty.Name));
    }

    [Fact]
    public void Discriminator_on_ignored_CLR_property_does_not_remove_an_ignore_of_the_same_source()
    {
        var entityBuilder = CreateModelBuilder().Entity(typeof(Order), ConfigurationSource.Explicit)!;
        Assert.NotNull(entityBuilder.Ignore(Order.CustomerIdProperty.Name, ConfigurationSource.DataAnnotation));

        Assert.False(
            entityBuilder.CanSetDiscriminator(Order.CustomerIdProperty.Name, typeof(int), ConfigurationSource.DataAnnotation));
        Assert.Null(
            entityBuilder.HasDiscriminator(Order.CustomerIdProperty.Name, typeof(int), ConfigurationSource.DataAnnotation));
        Assert.Null(((IReadOnlyEntityType)entityBuilder.Metadata).FindDiscriminatorProperty());
        Assert.Equal(
            ConfigurationSource.DataAnnotation,
            entityBuilder.Metadata.FindIgnoredConfigurationSource(Order.CustomerIdProperty.Name));

        Assert.True(entityBuilder.CanSetDiscriminator(Order.CustomerIdProperty.Name, typeof(int), ConfigurationSource.Explicit));
        Assert.NotNull(
            entityBuilder.HasDiscriminator(Order.CustomerIdProperty.Name, typeof(int), ConfigurationSource.Explicit));
    }

    [Fact]
    public void Discriminator_is_not_set_if_ignored()
    {
        IConventionEntityTypeBuilder typeBuilder = CreateModelBuilder().Entity(typeof(Order), ConfigurationSource.Convention);
        typeBuilder.Ignore("Splod", true);

        Assert.NotNull(typeBuilder.HasDiscriminator("Splew", typeof(string)));
        Assert.Equal("Splew", typeBuilder.Metadata.FindDiscriminatorProperty()!.Name);
        Assert.Equal(typeof(string), typeBuilder.Metadata.FindDiscriminatorProperty()!.ClrType);

        Assert.Null(typeBuilder.HasDiscriminator("Splod", typeof(int?)));
        Assert.Equal("Splew", typeBuilder.Metadata.FindDiscriminatorProperty()!.Name);
        Assert.Equal(typeof(string), typeBuilder.Metadata.FindDiscriminatorProperty()!.ClrType);
    }

    [Fact]
    public void Discriminator_is_not_set_if_default_ignored()
    {
        IConventionEntityTypeBuilder typeBuilder = CreateModelBuilder().Entity(typeof(Order), ConfigurationSource.Convention);
        typeBuilder.Ignore("Discriminator", true);

        Assert.Null(typeBuilder.HasDiscriminator());
        Assert.Empty(typeBuilder.Metadata.GetProperties());
    }

    [Fact]
    public void Can_access_discriminator_value()
    {
        IConventionEntityTypeBuilder typeBuilder = CreateModelBuilder().Entity("Splot", ConfigurationSource.Convention);
        var derivedTypeBuilder = typeBuilder.ModelBuilder.Entity("Splod")!;
        derivedTypeBuilder.HasBaseType(typeBuilder.Metadata, fromDataAnnotation: true);
        var otherDerivedTypeBuilder = typeBuilder.ModelBuilder.Entity("Splow")!;

        Assert.NotNull(typeBuilder.HasDiscriminator());
        Assert.Single(typeBuilder.Metadata.GetDeclaredProperties());
        Assert.Empty(derivedTypeBuilder.Metadata.GetDeclaredProperties());

        var discriminatorBuilder = typeBuilder.HasDiscriminator("Splowed", typeof(int?))!;
        Assert.NotNull(discriminatorBuilder.HasValue(typeBuilder.Metadata, 1));
        Assert.NotNull(discriminatorBuilder.HasValue(otherDerivedTypeBuilder.Metadata, 2));
        Assert.NotNull(discriminatorBuilder.HasValue(derivedTypeBuilder.Metadata, 3));

        Assert.Same(typeBuilder.Metadata, otherDerivedTypeBuilder.Metadata.BaseType);
        Assert.Equal(1, typeBuilder.Metadata.GetDiscriminatorValue());
        Assert.Equal(
            2, typeBuilder.ModelBuilder.Entity("Splow")!
                .Metadata.GetDiscriminatorValue());
        Assert.Equal(
            3, typeBuilder.ModelBuilder.Entity("Splod")!
                .Metadata.GetDiscriminatorValue());
        Assert.Same(typeBuilder.Metadata, typeBuilder.ModelBuilder.Metadata.FindEntityType("Splow")!.BaseType);

        discriminatorBuilder = typeBuilder.HasDiscriminator(fromDataAnnotation: true)!;
        Assert.NotNull(discriminatorBuilder.HasValue(typeBuilder.Metadata, 4, fromDataAnnotation: true));
        Assert.NotNull(discriminatorBuilder.HasValue(otherDerivedTypeBuilder.Metadata, 5, fromDataAnnotation: true));
        Assert.NotNull(discriminatorBuilder.HasValue(derivedTypeBuilder.Metadata, 6, fromDataAnnotation: true));
        Assert.Equal(4, typeBuilder.Metadata.GetDiscriminatorValue());
        Assert.Equal(
            5, typeBuilder.ModelBuilder.Entity("Splow")!
                .Metadata.GetDiscriminatorValue());
        Assert.Equal(
            6, typeBuilder.ModelBuilder.Entity("Splod")!
                .Metadata.GetDiscriminatorValue());

        discriminatorBuilder = typeBuilder.HasDiscriminator()!;
        Assert.Null(discriminatorBuilder.HasValue(typeBuilder.Metadata, 1));
        Assert.Null(discriminatorBuilder.HasValue(otherDerivedTypeBuilder.Metadata, 2));
        Assert.Null(discriminatorBuilder.HasValue(derivedTypeBuilder.Metadata, 3));
        Assert.Equal(4, typeBuilder.Metadata.GetDiscriminatorValue());
        Assert.Equal(
            5, typeBuilder.ModelBuilder.Entity("Splow")!
                .Metadata.GetDiscriminatorValue());
        Assert.Equal(
            6, typeBuilder.ModelBuilder.Entity("Splod")!
                .Metadata.GetDiscriminatorValue());

        Assert.NotNull(typeBuilder.HasNoDiscriminator(fromDataAnnotation: true));
        Assert.Null(typeBuilder.Metadata.FindDiscriminatorProperty());
        Assert.Null(typeBuilder.Metadata[CoreAnnotationNames.DiscriminatorValue]);
        Assert.Empty(typeBuilder.Metadata.GetProperties());
    }

    [Fact]
    public void Changing_discriminator_type_removes_values()
    {
        IConventionEntityTypeBuilder typeBuilder = CreateModelBuilder().Entity("Splot", ConfigurationSource.Convention);
        var derivedTypeBuilder = typeBuilder.ModelBuilder.Entity("Splod")!;
        derivedTypeBuilder.HasBaseType(typeBuilder.Metadata, fromDataAnnotation: true);
        var otherDerivedTypeBuilder = typeBuilder.ModelBuilder.Entity("Splow")!;

        Assert.NotNull(typeBuilder.HasDiscriminator());
        Assert.Single(typeBuilder.Metadata.GetDeclaredProperties());
        Assert.Empty(derivedTypeBuilder.Metadata.GetDeclaredProperties());

        var discriminatorBuilder = typeBuilder.HasDiscriminator("Splowed", typeof(int))!;
        Assert.NotNull(discriminatorBuilder.HasValue(typeBuilder.Metadata, 1));
        Assert.NotNull(discriminatorBuilder.HasValue(otherDerivedTypeBuilder.Metadata, 2));
        Assert.NotNull(discriminatorBuilder.HasValue(derivedTypeBuilder.Metadata, 3));

        discriminatorBuilder = typeBuilder.HasDiscriminator("Splowed", typeof(string))!;
        Assert.Null(typeBuilder.Metadata[CoreAnnotationNames.DiscriminatorValue]);
        Assert.Null(
            typeBuilder.ModelBuilder.Entity("Splow")!
                .Metadata[CoreAnnotationNames.DiscriminatorValue]);
        Assert.Null(
            typeBuilder.ModelBuilder.Entity("Splod")!
                .Metadata[CoreAnnotationNames.DiscriminatorValue]);
        Assert.NotNull(discriminatorBuilder.HasValue(typeBuilder.Metadata, "4"));
        Assert.NotNull(discriminatorBuilder.HasValue(otherDerivedTypeBuilder.Metadata, "5"));
        Assert.NotNull(discriminatorBuilder.HasValue(derivedTypeBuilder.Metadata, "6"));

        discriminatorBuilder = typeBuilder.HasDiscriminator("Splotted", typeof(string))!;

        Assert.NotNull(discriminatorBuilder);
        Assert.Equal("4", typeBuilder.Metadata.GetDiscriminatorValue());
        Assert.Equal(
            "5", typeBuilder.ModelBuilder.Entity("Splow")!
                .Metadata.GetDiscriminatorValue());
        Assert.Equal(
            "6", typeBuilder.ModelBuilder.Entity("Splod")!
                .Metadata.GetDiscriminatorValue());

        discriminatorBuilder = typeBuilder.HasDiscriminator(typeof(int))!;

        Assert.NotNull(discriminatorBuilder);
        Assert.Null(typeBuilder.Metadata[CoreAnnotationNames.DiscriminatorValue]);
        Assert.Null(
            typeBuilder.ModelBuilder.Entity("Splow")!
                .Metadata[CoreAnnotationNames.DiscriminatorValue]);
        Assert.Null(
            typeBuilder.ModelBuilder.Entity("Splod")!
                .Metadata[CoreAnnotationNames.DiscriminatorValue]);
    }

    [Fact]
    public void Can_access_discriminator_value_generic()
    {
        IConventionEntityTypeBuilder typeBuilder = CreateModelBuilder().Entity(typeof(Splot), ConfigurationSource.Convention);

        var discriminatorBuilder = new DiscriminatorBuilder<int?>(
            (DiscriminatorBuilder)typeBuilder.HasDiscriminator(Splot.SplowedProperty)!);
        Assert.NotNull(discriminatorBuilder.HasValue(typeof(Splot), 1));
        Assert.NotNull(discriminatorBuilder.HasValue(typeof(Splow), 2));
        Assert.NotNull(discriminatorBuilder.HasValue(typeof(Splod), 3));

        var splow = typeBuilder.ModelBuilder.Entity(typeof(Splow))!.Metadata;
        var splod = typeBuilder.ModelBuilder.Entity(typeof(Splod))!.Metadata;
        Assert.Equal(1, typeBuilder.Metadata.GetDiscriminatorValue());
        Assert.Equal(2, splow.GetDiscriminatorValue());
        Assert.Equal(
            3, typeBuilder.ModelBuilder.Entity(typeof(Splod))!
                .Metadata.GetDiscriminatorValue());

        discriminatorBuilder = new DiscriminatorBuilder<int?>(
            (DiscriminatorBuilder)typeBuilder.HasDiscriminator(fromDataAnnotation: true)!);
        Assert.NotNull(discriminatorBuilder.HasValue(typeof(Splot), 4));
        Assert.NotNull(discriminatorBuilder.HasValue(typeof(Splow), 5));
        Assert.NotNull(discriminatorBuilder.HasValue(typeof(Splod), 6));
        Assert.Equal(4, typeBuilder.Metadata.GetDiscriminatorValue());
        Assert.Equal(5, splow.GetDiscriminatorValue());
        Assert.Equal(6, splod.GetDiscriminatorValue());

        var conventionDiscriminatorBuilder = typeBuilder.HasDiscriminator()!;
        Assert.Null(conventionDiscriminatorBuilder.HasValue(typeBuilder.Metadata, 1));
        Assert.Null(conventionDiscriminatorBuilder.HasValue(splow, 2));
        Assert.Null(conventionDiscriminatorBuilder.HasValue(splod, 3));
        Assert.Equal(4, typeBuilder.Metadata.GetDiscriminatorValue());
        Assert.Equal(5, splow.GetDiscriminatorValue());
        Assert.Equal(6, splod.GetDiscriminatorValue());
    }

    [Fact]
    public void DiscriminatorValue_throws_if_base_cannot_be_set()
    {
        IConventionModelBuilder modelBuilder = CreateModelBuilder();
        var typeBuilder = modelBuilder.Entity("Splot")!;
        var nonDerivedTypeBuilder = modelBuilder.Entity("Splow")!;
        nonDerivedTypeBuilder.HasBaseType(modelBuilder.Entity("Splod")!.Metadata, true);

        var discriminatorBuilder = typeBuilder.HasDiscriminator()!;
        Assert.Equal(
            CoreStrings.DiscriminatorEntityTypeNotDerived("Splow (Dictionary<string, object>)", "Splot (Dictionary<string, object>)"),
            Assert.Throws<InvalidOperationException>(() => discriminatorBuilder.HasValue(nonDerivedTypeBuilder.Metadata, "1")).Message);
    }

    [Fact]
    public void Can_replace_query_filter_only_with_lower_or_equal_source()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        LambdaExpression filterExpression = (Order o) => o.Id == 1;
        LambdaExpression filterExpression2 = (Order o) => o.Id == 2;
        LambdaExpression filterExpression3 = (Order o) => o.Id == 3;
        LambdaExpression filterExpression4 = (Order o) => o.Id == 4;

        entityBuilder.HasQueryFilter(new QueryFilter(filterExpression, ConfigurationSource.Explicit));
        entityBuilder.HasQueryFilter(new QueryFilter(filterExpression2, ConfigurationSource.Explicit));
        Assert.NotEqual(filterExpression, entityBuilder.Metadata.FindDeclaredQueryFilter(null)!.Expression);

        entityBuilder.HasQueryFilter(new QueryFilter(filterExpression3, ConfigurationSource.DataAnnotation));
        Assert.Same(filterExpression2, entityBuilder.Metadata.FindDeclaredQueryFilter(null)!.Expression);

        entityBuilder.HasQueryFilter(new QueryFilter(filterExpression4, ConfigurationSource.Convention));
        Assert.Same(filterExpression2, entityBuilder.Metadata.FindDeclaredQueryFilter(null)!.Expression);

        modelBuilder = CreateModelBuilder();
        entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Convention);
        entityBuilder.HasQueryFilter(new QueryFilter(filterExpression4, ConfigurationSource.Convention));
        entityBuilder.HasQueryFilter(new QueryFilter(filterExpression3, ConfigurationSource.Convention));
        Assert.NotEqual(filterExpression4, entityBuilder.Metadata.FindDeclaredQueryFilter(null)!.Expression);

        entityBuilder.HasQueryFilter(new QueryFilter(filterExpression2, ConfigurationSource.DataAnnotation));
        Assert.NotEqual(filterExpression3, entityBuilder.Metadata.FindDeclaredQueryFilter(null)!.Expression);

        entityBuilder.HasQueryFilter(new QueryFilter(filterExpression, ConfigurationSource.Explicit));
        Assert.NotEqual(filterExpression2, entityBuilder.Metadata.FindDeclaredQueryFilter(null)!.Expression);
    }

    [Fact]
    public void Can_replace_named_query_filter_only_with_lower_or_equal_source()
    {
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        LambdaExpression filterExpression = (Order o) => o.Id == 1;
        LambdaExpression filterExpression2 = (Order o) => o.Id == 2;
        LambdaExpression filterExpression3 = (Order o) => o.Id == 3;
        LambdaExpression filterExpression4 = (Order o) => o.Id == 4;
        const string filterKey = "idFilter";

        entityBuilder.HasQueryFilter(new QueryFilter(filterKey, filterExpression, ConfigurationSource.Explicit));
        entityBuilder.HasQueryFilter(new QueryFilter(filterKey, filterExpression2, ConfigurationSource.Explicit));
        Assert.NotEqual(filterExpression, entityBuilder.Metadata.FindDeclaredQueryFilter(filterKey)!.Expression);

        entityBuilder.HasQueryFilter(new QueryFilter(filterKey, filterExpression3, ConfigurationSource.DataAnnotation));
        Assert.Same(filterExpression2, entityBuilder.Metadata.FindDeclaredQueryFilter(filterKey)!.Expression);

        entityBuilder.HasQueryFilter(new QueryFilter(filterKey, filterExpression4, ConfigurationSource.Convention));
        Assert.Same(filterExpression2, entityBuilder.Metadata.FindDeclaredQueryFilter(filterKey)!.Expression);

        modelBuilder = CreateModelBuilder();
        entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Convention);
        entityBuilder.HasQueryFilter(new QueryFilter(filterKey, filterExpression4, ConfigurationSource.Convention));
        entityBuilder.HasQueryFilter(new QueryFilter(filterKey, filterExpression3, ConfigurationSource.Convention));
        Assert.NotEqual(filterExpression4, entityBuilder.Metadata.FindDeclaredQueryFilter(filterKey)!.Expression);

        entityBuilder.HasQueryFilter(new QueryFilter(filterKey, filterExpression2, ConfigurationSource.DataAnnotation));
        Assert.NotEqual(filterExpression3, entityBuilder.Metadata.FindDeclaredQueryFilter(filterKey)!.Expression);

        entityBuilder.HasQueryFilter(new QueryFilter(filterKey, filterExpression, ConfigurationSource.Explicit));
        Assert.NotEqual(filterExpression2, entityBuilder.Metadata.FindDeclaredQueryFilter(filterKey)!.Expression);
    }

    [Fact]
    public void Can_override_named_query_filter_from_convention_with_explicit_configuration()
    {
        // This test verifies that named query filters set by conventions can be overridden by explicit configuration
        var modelBuilder = CreateModelBuilder();
        var entityBuilder = modelBuilder.Entity(typeof(Order), ConfigurationSource.Explicit);

        LambdaExpression conventionFilter = (Order o) => o.Id == 1;
        LambdaExpression explicitFilter = (Order o) => o.Id == 2;
        const string filterKey = "testFilter";

        // Convention sets a named query filter
        entityBuilder.HasQueryFilter(new QueryFilter(filterKey, conventionFilter, ConfigurationSource.Convention));
        Assert.Same(conventionFilter, entityBuilder.Metadata.FindDeclaredQueryFilter(filterKey)!.Expression);
        Assert.Equal(ConfigurationSource.Convention, entityBuilder.Metadata.GetQueryFilterConfigurationSource(filterKey));

        // Public API should be able to override it
        var publicBuilder = new EntityTypeBuilder(entityBuilder.Metadata);
        publicBuilder.HasQueryFilter(filterKey, explicitFilter);

        // Verify the filter was replaced with the explicit one
        Assert.Same(explicitFilter, entityBuilder.Metadata.FindDeclaredQueryFilter(filterKey)!.Expression);
        Assert.Equal(ConfigurationSource.Explicit, entityBuilder.Metadata.GetQueryFilterConfigurationSource(filterKey));
    }

    private static TestLogger<DbLoggerCategory.Model, TestLoggingDefinitions> CreateTestLogger()
        => new() { EnabledFor = LogLevel.Warning };

    private NonNullableInternalModelBuilder CreateModelBuilder(Model? model = null)
        => new(model ?? new Model());

    private sealed class NonNullableInternalModelBuilder(Model model) : InternalModelBuilder(model)
    {
        public override InternalEntityTypeBuilder Entity(
            string name,
            ConfigurationSource configurationSource,
            bool? shouldBeOwned = false)
            => base.Entity(name, configurationSource, shouldBeOwned)!;

        public override InternalEntityTypeBuilder Entity(
            Type type,
            ConfigurationSource configurationSource,
            bool? shouldBeOwned = null)
            => base.Entity(type, configurationSource, shouldBeOwned)!;
    }

    protected virtual TestHelpers.TestModelBuilder CreateConventionlessModelBuilder(
        Action<ModelConfigurationBuilder>? configure = null,
        bool sensitiveDataLoggingEnabled = false)
        => InMemoryTestHelpers.Instance.CreateConventionBuilder(
            configureConventions: configurationBuilder =>
            {
                configure?.Invoke(configurationBuilder);
                configurationBuilder.RemoveAllConventions();
            });

    private InternalModelBuilder CreateConventionalModelBuilder()
        => (InternalModelBuilder)InMemoryTestHelpers.Instance.CreateConventionBuilder().GetInfrastructure();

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
        public static readonly PropertyInfo NumbersProperty = typeof(Order).GetProperty(nameof(Numbers))!;

        public int Id { get; set; }
        public int CustomerId { get; set; }
        public Guid? CustomerUnique { get; set; }
        public Customer Customer { get; set; } = null!;
        public DbContext Context { get; set; } = null!;
        public ICollection<Product> Products { get; set; } = null!;
        public List<int> Numbers { get; set; } = null!;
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

        public object this[string name]
        {
            get => null!;
            set { }
        }
    }
}
