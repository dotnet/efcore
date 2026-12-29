// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel.DataAnnotations.Schema;

namespace Microsoft.EntityFrameworkCore.Metadata;

public class ForeignKeyConstraintBuilderTest
{
    [Theory, InlineData(false, false), InlineData(true, false), InlineData(false, true)]
    public void Can_configure_inherited_foreign_key_for_TPC_table(bool fromPrincipal, bool mergeForeignKeys)
    {
        var modelBuilder = CreateModelBuilder();
        modelBuilder.Entity<Animal>().UseTpcMappingStrategy();
        modelBuilder.Entity<Dog>().ToTable("Dogs");
        modelBuilder.Entity<Cat>().ToTable(
            "Cats", t => (fromPrincipal ? t.ForeignKey<Owner>(o => o.Animals) : t.ForeignKey(c => c.Owner))
                .HasConstraintName("FK_Custom")
                .OnDelete(ReferentialAction.NoAction)
                .OnUpdate(ReferentialAction.Cascade));

        if (mergeForeignKeys)
        {
            modelBuilder.Entity<Animal>().HasOne<Owner>().WithMany().HasForeignKey("OwnerKey");
        }

        // This recreates the foreign key, or merges it into the one above
        modelBuilder.Entity<Animal>().HasOne(a => a.Owner).WithMany(o => o.Animals).HasForeignKey("OwnerKey")
            .OnDelete(DeleteBehavior.Cascade);

        var model = modelBuilder.FinalizeModel(designTime: true);

        AssertConstraint(model, "Cats", "FK_Custom", ReferentialAction.NoAction, ReferentialAction.Cascade);
        AssertConstraint(model, "Dogs", "FK_Dogs_Owner_OwnerKey", ReferentialAction.Cascade, ReferentialAction.NoAction);

        var foreignKey = Assert.Single(model.FindEntityType(typeof(Animal))!.GetForeignKeys());
        Assert.Same(foreignKey, Assert.Single(foreignKey.GetOverrides()).ForeignKey);
    }

    [Fact]
    public void Keeps_configuration_of_TPC_tables_when_base_type_is_configured_later()
    {
        var modelBuilder = CreateModelBuilder();
        modelBuilder.Entity<Car>().HasOne<Manufacturer>().WithMany().HasForeignKey(c => c.SupplierId);
        modelBuilder.Entity<Car>().ToTable(
            "Cars", t =>
            {
                t.ForeignKey(c => c.Manufacturer).HasConstraintName("FK_Car");
                t.ForeignKey(c => c.SupplierId).HasConstraintName("FK_Car_Supplier");
            });
        modelBuilder.Entity<Truck>().HasOne<Manufacturer>().WithMany().HasForeignKey(c => c.SupplierId);
        modelBuilder.Entity<Truck>().ToTable(
            "Trucks", t =>
            {
                t.ForeignKey(c => c.Manufacturer).HasConstraintName("FK_Truck");
                t.ForeignKey(c => c.SupplierId).HasConstraintName("FK_Truck_Supplier");
            });

        // The foreign keys on the derived types are replaced with ones on the base type
        modelBuilder.Entity<Vehicle>().UseTpcMappingStrategy()
            .HasOne<Manufacturer>().WithMany().HasForeignKey(c => c.SupplierId);

        var model = modelBuilder.FinalizeModel(designTime: true);

        Assert.Equal(2, model.FindEntityType(typeof(Vehicle))!.GetDeclaredForeignKeys().Count());
        Assert.Equal(["FK_Car", "FK_Car_Supplier"], GetConstraintNames("Cars"));
        Assert.Equal(["FK_Truck", "FK_Truck_Supplier"], GetConstraintNames("Trucks"));

        IEnumerable<string> GetConstraintNames(string table)
            => model.GetRelationalModel().FindTable(table, null)!.ForeignKeyConstraints.Select(c => c.Name).Order(StringComparer.Ordinal);
    }

    [Fact]
    public void Keeps_configuration_of_all_tables_when_foreign_keys_are_merged()
    {
        var modelBuilder = CreateModelBuilder();
        modelBuilder.Entity<Animal>().UseTpcMappingStrategy();
        modelBuilder.Entity<Animal>().HasOne<Owner>().WithMany().HasForeignKey("OwnerKey");
        modelBuilder.Entity<Cat>().ToTable("Cats", t => t.ForeignKey("OwnerKey").HasConstraintName("FK_Cat"));
        modelBuilder.Entity<Dog>().ToTable("Dogs", t => t.ForeignKey(d => d.Owner).HasConstraintName("FK_Dog"));

        modelBuilder.Entity<Animal>().HasOne(a => a.Owner).WithMany(o => o.Animals).HasForeignKey("OwnerKey");

        var model = modelBuilder.FinalizeModel(designTime: true);

        AssertConstraint(model, "Cats", "FK_Cat", ReferentialAction.NoAction, ReferentialAction.NoAction);
        AssertConstraint(model, "Dogs", "FK_Dog", ReferentialAction.NoAction, ReferentialAction.NoAction);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Can_configure_linking_foreign_key_for_split_table(bool generic)
    {
        var modelBuilder = CreateModelBuilder();
        modelBuilder.Entity<Owner>().Ignore(o => o.Animals);
        if (generic)
        {
            modelBuilder.Entity<Owner>().SplitToTable(
                "OwnerDetails", t =>
                {
                    t.Property(o => o.Name);
                    t.ForeignKey<Owner>(o => o.Id).HasConstraintName("FK_Custom");
                });
        }
        else
        {
            modelBuilder.Entity(typeof(Owner)).SplitToTable(
                "OwnerDetails", t =>
                {
                    t.Property("Name");
                    t.ForeignKey(typeof(Owner).FullName!, ["Id"]).HasConstraintName("FK_Custom");
                });
        }

        modelBuilder.Entity<Owner>().SplitToTable("OwnerNotes", t => t.Property(o => o.Notes));

        var model = modelBuilder.FinalizeModel(designTime: true);

        var foreignKey = Assert.Single(model.FindEntityType(typeof(Owner))!.GetForeignKeys());
        Assert.True(foreignKey.IsUnique);
        Assert.True(foreignKey.IsRequiredDependent);
        AssertConstraint(model, "OwnerDetails", "FK_Custom", ReferentialAction.Cascade, ReferentialAction.NoAction);
        AssertConstraint(model, "OwnerNotes", "FK_OwnerNotes_Owner_Id", ReferentialAction.Cascade, ReferentialAction.NoAction);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Can_configure_linking_foreign_keys_for_TPT_tables_in_any_order(bool baseFirst)
    {
        var modelBuilder = CreateModelBuilder();
        modelBuilder.Entity<Animal>().ToTable("Animals").Ignore(a => a.Owner);
        modelBuilder.Entity<Dog>().ToTable("Dogs");

        if (baseFirst)
        {
            ConfigureCat();
            ConfigureKitten();
        }
        else
        {
            // Cat isn't in the model yet, so this initially refers to the foreign key to Animal
            ConfigureKitten();
            ConfigureCat();
        }

        modelBuilder.Entity<Animal>().HasKey(a => new { a.Id, a.Name });

        Assert.DoesNotContain(modelBuilder.Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()), fk => fk.IsBaseLinking());

        var model = modelBuilder.FinalizeModel(designTime: true);

        AssertConstraint(model, "Cats", "FK_Cat", ReferentialAction.Cascade, ReferentialAction.NoAction);
        AssertConstraint(model, "Kittens", "FK_Kitten", ReferentialAction.NoAction, ReferentialAction.NoAction);
        AssertConstraint(model, "Dogs", "FK_Dogs_Animals_Id_Name", ReferentialAction.Cascade, ReferentialAction.NoAction);
        Assert.Equal(
            "Cats", model.GetRelationalModel().FindTable("Kittens", null)!.ForeignKeyConstraints.Single().PrincipalTable.Name);

        void ConfigureCat()
            => modelBuilder.Entity<Cat>().ToTable("Cats", t => t.ForeignKey<Animal>(a => a.Id).HasConstraintName("FK_Cat"));

        void ConfigureKitten()
            => modelBuilder.Entity<Kitten>().ToTable(
                "Kittens", t =>
                {
                    t.ForeignKey(k => k.Id).HasConstraintName("FK_Kitten");
                    t.ForeignKey(k => k.Id).OnDelete(ReferentialAction.NoAction);
                });
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Inherited_foreign_keys_do_not_make_foreign_key_of_TPT_table_ambiguous(bool explicitStrategy)
    {
        var modelBuilder = CreateModelBuilder();
        modelBuilder.Entity<Animal>().ToTable("Animals").Ignore(a => a.Owner);
        if (explicitStrategy)
        {
            // With TPC, this foreign key would have a constraint on each of the tables
            modelBuilder.Entity<Animal>().UseTptMappingStrategy().HasOne<Manufacturer>().WithOne().HasForeignKey<Animal>(a => a.Id);
        }

        modelBuilder.Entity<Cat>().HasOne<Animal>().WithOne().HasForeignKey<Cat>(c => c.Id);
        modelBuilder.Entity<Cat>().ToTable("Cats", t => t.ForeignKey(c => c.Id).HasConstraintName("FK_Cat"));
        modelBuilder.Entity<Kitten>().ToTable("Kittens", t => t.ForeignKey(k => k.Id).HasConstraintName("FK_Kitten"));

        var model = modelBuilder.FinalizeModel(designTime: true);

        AssertConstraint(model, "Cats", "FK_Cat", ReferentialAction.Cascade, ReferentialAction.NoAction);
        AssertConstraint(model, "Kittens", "FK_Kitten", ReferentialAction.Cascade, ReferentialAction.NoAction);
    }

    [Fact]
    public void Last_configuration_of_linking_foreign_key_is_used_when_it_is_added_explicitly()
    {
        var modelBuilder = CreateModelBuilder();
        modelBuilder.Entity<Animal>().ToTable("Animals").Ignore(a => a.Owner);
        modelBuilder.Entity<Cat>().ToTable(
            "Cats", t => t.ForeignKey<Animal>(a => a.Id).HasConstraintName("FK_First").OnDelete(ReferentialAction.NoAction));
        modelBuilder.Entity<Cat>().HasOne<Animal>().WithOne().HasForeignKey<Cat>(c => c.Id);
        modelBuilder.Entity<Cat>().ToTable("Cats", t => t.ForeignKey<Animal>(a => a.Id).HasConstraintName("FK_Second"));

        AssertConstraint(
            modelBuilder.FinalizeModel(designTime: true), "Cats", "FK_Second", ReferentialAction.NoAction, ReferentialAction.NoAction);
    }

    [Fact]
    public void Can_configure_foreign_keys_for_owned_type_tables()
    {
        var modelBuilder = CreateModelBuilder();
        modelBuilder.Entity<Owner>().Ignore(o => o.Animals).OwnsOne(
            o => o.Address, a =>
            {
                a.ToTable("Addresses", t => t.ForeignKey<Owner>(o => o.Address).HasConstraintName("FK_Main"));
                a.SplitToTable(
                    "AddressDetails", t =>
                    {
                        t.Property(d => d.City);
                        t.ForeignKey(a.OwnedEntityType.Name, ["OwnerId"]).HasConstraintName("FK_Split");
                    });
            });

        var model = modelBuilder.FinalizeModel(designTime: true);

        AssertConstraint(model, "Addresses", "FK_Main", ReferentialAction.Cascade, ReferentialAction.NoAction);
        Assert.Equal(
            ["FK_AddressDetails_Owner_OwnerId", "FK_Split"],
            model.GetRelationalModel().FindTable("AddressDetails", null)!.ForeignKeyConstraints.Select(c => c.Name));
    }

    [Fact]
    public void Keeps_configuration_of_owned_type_tables_when_base_type_of_owner_is_configured_later()
    {
        var modelBuilder = CreateModelBuilder();
        modelBuilder.Ignore<Animal>();
        modelBuilder.Entity<SpecialOwner>()
            .OwnsOne(
                o => o.Address, a => a.ToTable(
                    "Addresses", t => t.ForeignKey<SpecialOwner>(o => o.Address)
                        .HasConstraintName("FK_Address").OnDelete(ReferentialAction.NoAction)))
            .OwnsMany(
                o => o.Contacts, a => a.ToTable(
                    "Contacts", t => t.ForeignKey<SpecialOwner>(o => o.Contacts)
                        .HasConstraintName("FK_Contact").OnDelete(ReferentialAction.NoAction)));

        // The ownerships are replaced with ones to the base type
        modelBuilder.Entity<Owner>().OwnsOne(o => o.Address);
        modelBuilder.Entity<Owner>().OwnsMany(o => o.Contacts);

        var model = modelBuilder.FinalizeModel(designTime: true);

        AssertConstraint(model, "Addresses", "FK_Address", ReferentialAction.NoAction, ReferentialAction.NoAction);
        AssertConstraint(model, "Contacts", "FK_Contact", ReferentialAction.NoAction, ReferentialAction.NoAction);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Shared_constraint_is_only_changed_when_all_foreign_keys_are_configured(bool configureAll)
    {
        var modelBuilder = CreateModelBuilder();
        modelBuilder.Entity<Owner>().Ignore(o => o.Animals);
        modelBuilder.Entity<Animal>().ToTable("Animals").Ignore(a => a.Owner);
        Configure<Cat>(noAction: true);
        Configure<Dog>(noAction: configureAll);

        var model = modelBuilder.FinalizeModel(designTime: true);

        Assert.Equal(
            configureAll ? [ReferentialAction.NoAction] : [ReferentialAction.NoAction, ReferentialAction.Cascade],
            model.GetRelationalModel().FindTable("Animals", null)!.ForeignKeyConstraints.Select(c => c.OnDeleteAction).Order());

        void Configure<TAnimal>(bool noAction)
            where TAnimal : Animal
        {
            modelBuilder.Entity<TAnimal>().Property<int>("OwnerKey").HasColumnName("OwnerKey");
            modelBuilder.Entity<TAnimal>().HasOne<Owner>().WithMany().HasForeignKey("OwnerKey").OnDelete(DeleteBehavior.Cascade);
            if (noAction)
            {
                modelBuilder.Entity<TAnimal>().ToTable("Animals", t => t.ForeignKey("OwnerKey").OnDelete(ReferentialAction.NoAction));
            }
        }
    }

    [Fact]
    public void Throws_when_there_is_not_a_single_matching_foreign_key_or_table()
    {
        var modelBuilder = CreateModelBuilder();
        modelBuilder.Entity<Cat>().HasOne<Owner>().WithMany().HasForeignKey("SharedKey");
        modelBuilder.Entity<Cat>().HasOne<Dog>().WithMany().HasForeignKey("SharedKey");

        Assert.Equal(
            RelationalStrings.TableForeignKeyNotFound("{'Name'}", nameof(Cat), "Cats"),
            Assert.Throws<InvalidOperationException>(
                () => modelBuilder.Entity<Cat>().ToTable("Cats", t => t.ForeignKey(c => c.Name))).Message);

        Assert.Equal(
            RelationalStrings.TableForeignKeyAmbiguous("{'SharedKey'}", nameof(Cat), "Cats"),
            Assert.Throws<InvalidOperationException>(
                () => modelBuilder.Entity<Cat>().ToTable("Cats", t => t.ForeignKey("SharedKey"))).Message);

        modelBuilder.Entity<Cat>().ToTable("Cats", t => t.ForeignKey(typeof(Dog).FullName!, ["SharedKey"]));

        Assert.Equal(
            RelationalStrings.MappingFragmentMissingName,
            Assert.Throws<InvalidOperationException>(
                () => modelBuilder.Entity<Dog>().ToTable(t => t.ForeignKey(d => d.Owner))).Message);
    }

    private static void AssertConstraint(
        IModel model,
        string table,
        string name,
        ReferentialAction onDelete,
        ReferentialAction onUpdate)
    {
        var constraint = Assert.Single(model.GetRelationalModel().FindTable(table, null)!.ForeignKeyConstraints);
        Assert.Equal(name, constraint.Name);
        Assert.Equal(onDelete, constraint.OnDeleteAction);
        Assert.Equal(onUpdate, constraint.OnUpdateAction);
    }

    private static TestHelpers.TestModelBuilder CreateModelBuilder()
        => FakeRelationalTestHelpers.Instance.CreateConventionBuilder();

    private abstract class Animal
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public Owner? Owner { get; set; }
    }

    private class Cat : Animal;

    private class Kitten : Cat;

    private class Dog : Animal;

    private class Owner
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public string? Notes { get; set; }
        public string? Phone { get; set; }

        [NotMapped]
        public Address? Address { get; set; }

        [NotMapped]
        public ICollection<Contact> Contacts { get; } = [];

        public ICollection<Animal> Animals { get; } = [];
    }

    private class SpecialOwner : Owner;

    private class Address
    {
        public string? Street { get; set; }
        public string? City { get; set; }
    }

    private class Contact
    {
        public string? Name { get; set; }
    }

    private abstract class Vehicle
    {
        public int Id { get; set; }
        public int SupplierId { get; set; }
        public Manufacturer Manufacturer { get; set; } = null!;
    }

    private class Car : Vehicle;

    private class Truck : Vehicle;

    private class Manufacturer
    {
        public int Id { get; set; }
    }
}
